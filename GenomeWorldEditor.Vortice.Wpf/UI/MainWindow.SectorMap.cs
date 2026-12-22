using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.Rendering;
using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private void ClearSectorViewer()
    {
        _sectorCells.Clear();
        _sectorMapSync = true;
        SectorCellList.ItemsSource = null;
        SectorCellList.SelectedIndex = -1;
        _sectorMapSync = false;
        SectorMap.SetCells(_sectorCells, false);
        SectorMapStatus.Text = "";
        HideWorldSectors();
        MeshViewport.SectorVisible = false;
        MeshViewport.FootVisible = false;
    }

    static string CellSpanLabel(System.Collections.Generic.List<SectorCell> cells)
    {
        var sizes = new System.Collections.Generic.SortedSet<int>();
        foreach (var c in cells)
            sizes.Add((int)MathF.Round((c.MaxX - c.MinX) / 100f));
        if (sizes.Count == 0) return "";
        if (sizes.Count == 1) return sizes.Min + " m";
        return string.Join(", ", sizes) + " m";
    }

    private void HideWorldSectors()
    {
        _worldSectorGen++;
        _worldSectorsOn = false;
        MeshViewport.ClearWorldVolumes();
        if (BtnWorldSectors == null) return;
        BtnWorldSectors.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
        BtnWorldSectors.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
    }

    private async void ShowWorldSectors_Click(object sender, RoutedEventArgs e)
    {
        if (_worldSectorsBusy) return;
        if (_worldSectorsOn)
        {
            HideWorldSectors();
            Log("World sectors hidden.");
            return;
        }
        string world = OpenWorldDirectory();
        if (world.Length == 0)
        {
            Log("World sectors: open a project first.");
            return;
        }
        _worldSectorsBusy = true;
        BtnWorldSectors.IsEnabled = false;
        try
        {
            if (_activeTab != "world") SetMainTab("world");
            int gen = _worldSectorGen;
            float ground = MeshViewport.SectorPlaneY();
            Log("World sectors: reading ContextBox files in " + world);
            var boxes = await System.Threading.Tasks.Task.Run(() => CollectWorldDoors(world, ground));
            if (gen != _worldSectorGen) return;
            MeshViewport.SetWorldVolumes(boxes);
            _worldSectorsOn = true;
            BtnWorldSectors.Background = UiTheme.Accent;
            BtnWorldSectors.Foreground = UiTheme.OnAccent;
            Log(boxes.Length == 0
                ? "World sectors: no finite ContextBox in " + world
                : "World sectors: " + boxes.Length + " ContextBox doors. Camera stays.");
        }
        catch (Exception ex)
        {
            HideWorldSectors();
            Log("World sectors: " + ex.Message);
        }
        finally
        {
            _worldSectorsBusy = false;
            BtnWorldSectors.IsEnabled = true;
        }
    }

    private string OpenWorldDirectory()
    {
        string world = _openWorldDir ?? "";
        return world.Length > 0 && System.IO.Directory.Exists(world) ? world : "";
    }

    static MeshViewport.SectorVolume[] CollectWorldDoors(string worldDir, float ground)
    {
        var list = new System.Collections.Generic.List<MeshViewport.SectorVolume>(512);
        var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        foreach (string path in System.IO.Directory.EnumerateFiles(worldDir, "*.lrgeodat", System.IO.SearchOption.AllDirectories))
        {
            var foot = WorldProxyImportService.TryReadContextBox(path);
            if (foot == null) continue;
            var f = foot.Value;
            string key = MathF.Round(f.MinX) + "\t" + MathF.Round(f.MaxX) + "\t" + MathF.Round(f.MinZ) + "\t" + MathF.Round(f.MaxZ) + "\t" + MathF.Round(f.MinUp) + "\t" + MathF.Round(f.MaxUp);
            if (!seen.Add(key)) continue;
            float floor = f.HasUp ? f.MinUp : ground;
            float ceil = f.HasUp ? f.MaxUp : floor;
            list.Add(new MeshViewport.SectorVolume(f.MinX, f.MaxX, f.MinZ, f.MaxZ, floor, ceil, f.HasUp));
        }
        return list.ToArray();
    }

    private async void ProxySectorCells_Load(object sender, RoutedEventArgs e)
    {
        try
        {
            string world = OpenWorldDirectory();
            if (world.Length == 0)
            {
                SectorMapStatus.Text = "";
                Log("Sector map: open a project first.");
                return;
            }
            SectorMapStatus.Text = "Loading...";
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var cells = await System.Threading.Tasks.Task.Run(() => svc.FindWorldCells(world));
            _sectorCells = cells;
            _sectorMapSync = true;
            SectorCellList.ItemsSource = cells;
            SectorCellList.SelectedIndex = -1;
            _sectorMapSync = false;
            SectorMap.SetCells(cells, SectorMapAllBounds.IsChecked == true);
            string size = CellSpanLabel(cells);
            SectorMapStatus.Text = cells.Count == 0 ? "No cells" : cells.Count + " cells, " + size;
            Log(cells.Count == 0
                ? "Sector map: no cells in " + world
                : "Sector map: " + cells.Count + " cells, " + size + ", " + world);
        }
        catch (Exception ex) { Log("Sector map error: " + ex.Message); }
    }

    private void SectorMapAll_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        SectorMap.ShowAll = SectorMapAllBounds.IsChecked == true;
    }

    private void SectorBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        if (ChkSectorBox.IsChecked == true)
            FocusSectorCell(SectorCellList.SelectedIndex);
        else
            HideSectorBox();
    }

    private void HideSectorBox()
    {
        MeshViewport.SectorVisible = false;
        MeshViewport.FootVisible = false;
        MeshViewport.ClearVolumes();
        if (_doorEdit) ShowDoorCube();
    }

    private void SectorCellList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_sectorMapSync) return;
        int idx = SectorCellList.SelectedIndex;
        SectorFootprint? foot = null;
        if (idx >= 0 && idx < _sectorCells.Count)
            foot = WorldProxyImportService.TryReadContextBox(_sectorCells[idx].Path);
        SectorMap.Select(idx, foot);
        FocusSectorCell(idx);
    }

    private void SectorCellList_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        FocusSectorCell(SectorCellList.SelectedIndex);
    }

    private void SectorMap_CellChosen(int index)
    {
        if (index < 0 || index >= _sectorCells.Count) return;
        _sectorMapSync = true;
        SectorCellList.SelectedIndex = index;
        SectorCellList.ScrollIntoView(_sectorCells[index]);
        _sectorMapSync = false;
        SectorMap.Select(index, WorldProxyImportService.TryReadContextBox(_sectorCells[index].Path));
        FocusSectorCell(index);
    }

    /// <summary>Viewport click while a sector cell is shown. Drops the list row, the map highlight, and the square. The object pick still runs.</summary>
    private void ClearSectorCellSelection()
    {
        bool listed = SectorCellList.SelectedIndex >= 0;
        if (!listed && !MeshViewport.SectorVisible) return;
        if (listed)
        {
            _sectorMapSync = true;
            SectorCellList.SelectedIndex = -1;
            _sectorMapSync = false;
        }
        SectorMap.Select(-1, null);
        HideSectorBox();
    }

    /// <summary>Top-down on the 100 m cell. Orbit and pan stay available; another click frames it again.</summary>
    private void FocusSectorCell(int idx)
    {
        if (_doorEdit) return;
        if (ChkSectorBox.IsChecked != true) return;
        if (idx < 0 || idx >= _sectorCells.Count) return;
        var cell = _sectorCells[idx];
        var foot = WorldProxyImportService.TryReadContextBox(cell.Path);
        PlaceSectorVolume(cell.MinX, cell.MaxX, cell.MinZ, cell.MaxZ, cell.X, cell.Z, foot, cell.FileName);
    }

    /// <summary>100 m compiler square under a landscape click. The camera stays. A gap stays empty.</summary>
    private void HighlightSectorUnderLand()
    {
        if (!MeshViewport.PickPointValid)
        {
            ClearSectorCellSelection();
            return;
        }
        var hit = MeshViewport.PickPoint;
        int idx = SectorCellAt(hit.X, hit.Y);
        if (idx < 0)
        {
            ClearSectorCellSelection();
            return;
        }
        _sectorMapSync = true;
        SectorCellList.SelectedIndex = idx;
        SectorCellList.ScrollIntoView(_sectorCells[idx]);
        _sectorMapSync = false;
        var cell = _sectorCells[idx];
        var foot = WorldProxyImportService.TryReadContextBox(cell.Path);
        SectorMap.Select(idx, foot);
        if (ChkSectorBox.IsChecked == true)
            PlaceSectorVolume(cell.MinX, cell.MaxX, cell.MinZ, cell.MaxZ, cell.X, cell.Z, foot, cell.FileName, false);
    }

    /// <summary>Filename square that contains this point. East is render X, north is render Y. A shared edge goes to the nearer center.</summary>
    private int SectorCellAt(float east, float north)
    {
        int found = -1;
        float best = float.MaxValue;
        for (int i = 0; i < _sectorCells.Count; i++)
        {
            var c = _sectorCells[i];
            if (east < c.MinX || east > c.MaxX || north < c.MinZ || north > c.MaxZ) continue;
            float dx = east - c.X;
            float dy = north - c.Z;
            float d = dx * dx + dy * dy;
            if (d >= best) continue;
            best = d;
            found = i;
        }
        return found;
    }

    /// <summary>100 m cell as a column. Altitude is render Z. The gray dashes are this file's ContextBox.</summary>
    private void PlaceSectorVolume(float minX, float maxX, float minNorth, float maxNorth, float east, float north, SectorFootprint? foot, string? label, bool frame = true)
    {
        if (_doorEdit) return;
        float plane = MeshViewport.SectorPlaneY();
        bool terrain = MeshViewport.TerrainOverlapZ(minX, maxX, minNorth, maxNorth, out float tLo, out float tHi);
        float upLo = 0f, upHi = 0f;
        bool box = false;
        if (foot is SectorFootprint found && found.HasUp)
        {
            box = true;
            upLo = found.MinUp;
            upHi = found.MaxUp;
        }
        float ground, lo, hi;
        if (terrain)
        {
            ground = (tLo + tHi) * 0.5f;
            lo = tLo - 2000f;
            hi = tHi + 6000f;
            if (hi - lo < 10000f) hi = lo + 10000f;
            if (box && upHi + 2000f > hi) hi = upHi + 2000f;
        }
        else if (box)
        {
            ground = upLo;
            lo = upLo - 3000f;
            hi = MathF.Max(upHi + 4000f, upLo + 10000f);
        }
        else
        {
            ground = plane;
            lo = plane - 3000f;
            hi = plane + 10000f;
        }
        if (hi - lo > 80000f) { lo = ground - 3000f; hi = ground + 14000f; }
        MeshViewport.SectorVisible = true;
        MeshViewport.SectorMinX = minX;
        MeshViewport.SectorMaxX = maxX;
        MeshViewport.SectorMinZ = minNorth;
        MeshViewport.SectorMaxZ = maxNorth;
        MeshViewport.SectorY = ground;
        MeshViewport.SectorBase = lo;
        MeshViewport.SectorTop = hi;
        if (foot is SectorFootprint fp)
        {
            MeshViewport.FootVisible = true;
            MeshViewport.FootMinX = fp.MinX;
            MeshViewport.FootMaxX = fp.MaxX;
            MeshViewport.FootMinZ = fp.MinZ;
            MeshViewport.FootMaxZ = fp.MaxZ;
            MeshViewport.FootY = fp.HasUp ? fp.MinUp : ground;
        }
        else
            MeshViewport.FootVisible = false;
        if (frame) FrameSectorSquare(east, ground, north);
        if (string.IsNullOrEmpty(label)) return;
        float eastM = (maxX - minX) / 100f;
        float northM = (maxNorth - minNorth) / 100f;
        string dash = foot is SectorFootprint shown
            ? " Dashed ContextBox " + ((shown.MaxX - shown.MinX) / 100f).ToString("0.#") + " m east by " + ((shown.MaxZ - shown.MinZ) / 100f).ToString("0.#") + " m north."
            : " This file has no ContextBox, so there is no dashed outline.";
        string how = terrain ? "Column crosses the loaded landscape." : box ? "No landscape on this square. Column uses the file altitude." : "No landscape and no file altitude. Column uses the shared ground.";
        Log("Cell " + label + ": " + eastM.ToString("0") + " m by " + northM.ToString("0") + " m, column " + (lo / 100f).ToString("0.#") + " m to " + (hi / 100f).ToString("0.#") + " m. " + how + dash + (frame ? "" : " Camera stays."));
    }

    /// <summary>Oblique view onto the cell. x is east, y is altitude, z is north. Render keeps altitude in Z. Fly is left first, otherwise leaving fly would pull the orbit target into the sky.</summary>
    private void FrameSectorSquare(float x, float y, float z)
    {
        if (_flyMode) SetFlyMode(false);
        _camera.Target = new System.Numerics.Vector3(x, z, y);
        _camera.Distance = 42000f;
        _camera.Yaw = MathF.PI * 0.5f + 0.55f;
        _camera.Pitch = 0.38f;
    }

    private void ShowSectorSquare(float x, float z)
    {
        PlaceSectorVolume(x - 5000f, x + 5000f, z - 5000f, z + 5000f, x, z, null, null);
    }

    /// <summary>.lrgeo has no mesh. The sibling .lrgeodat ContextBox is the dashed footprint.</summary>
    private void ShowGeometryFile(string path, bool frame = true)
    {
        try
        {
            if (_doorEdit) return;
            if (_activeTab != "world") SetMainTab("world");
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            string dat = path;
            if (ext == ".lrgeo")
            {
                string sibling = System.IO.Path.ChangeExtension(path, ".lrgeodat");
                if (!System.IO.File.Exists(sibling))
                {
                    MeshViewport.FootVisible = false;
                    MeshViewport.ClearVolumes();
                    Log("lrgeo: " + System.IO.Path.GetFileName(path) + " is a 264-byte layer record. It has no mesh and no box, and the sibling lrgeodat is missing.");
                    return;
                }
                dat = sibling;
            }
            var foot = WorldProxyImportService.TryReadContextBox(dat);
            if (foot == null)
            {
                MeshViewport.FootVisible = false;
                MeshViewport.ClearVolumes();
                Log("lrgeodat: " + System.IO.Path.GetFileName(dat) + " has no finite ContextBox. There is no mesh in this file.");
                return;
            }
            var box = foot.Value;
            float y = box.HasUp ? (box.MinUp + box.MaxUp) * 0.5f : MeshViewport.SectorPlaneY();
            float floor = box.HasUp ? box.MinUp : y;
            float ceil = box.HasUp ? box.MaxUp : y;
            MeshViewport.SectorVisible = false;
            MeshViewport.FootVisible = false;
            MeshViewport.SetVolumes(new[]
            {
                new MeshViewport.SectorVolume(box.MinX, box.MaxX, box.MinZ, box.MaxZ, floor, ceil, box.HasUp)
            });
            if (frame)
            {
                float cx = (foot.Value.MinX + foot.Value.MaxX) * 0.5f;
                float cz = (foot.Value.MinZ + foot.Value.MaxZ) * 0.5f;
                float span = MathF.Max(foot.Value.MaxX - foot.Value.MinX, foot.Value.MaxZ - foot.Value.MinZ);
                float dist = MathF.Max(8000f, span * 1.6f);
                if (dist > 120000f) dist = 120000f;
                if (_flyMode) SetFlyMode(false);
                _camera.Target = new System.Numerics.Vector3(cx, cz, y);
                _camera.Distance = dist;
                _camera.Yaw = MathF.PI * 0.5f + 0.55f;
                _camera.Pitch = 0.38f;
            }
            float east = (box.MaxX - box.MinX) / 100f;
            float north = (box.MaxZ - box.MinZ) / 100f;
            string up = box.HasUp ? ", " + ((box.MaxUp - box.MinUp) / 100f).ToString("0.#") + " m up" : ", flat";
            Log("ContextBox " + System.IO.Path.GetFileName(dat) + ": " + east.ToString("0.#") + " m east by " + north.ToString("0.#") + " m north" + up + ". Dashed volume, not the 100 m cell. lrgeo itself stores no geometry.");
        }
        catch (Exception ex) { Log("Geometry file error: " + ex.Message); }
    }
}
