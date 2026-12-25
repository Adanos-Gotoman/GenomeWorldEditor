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
    private System.Windows.Point _dataPress;
    private string? _dragPlacePath;
    private bool _dataDragLive;

    private void DataList_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _dragPlacePath = null;
        _dataDragLive = false;
        var it = DataItemAt(e.GetPosition(DataList));
        if (it == null || it.IsFolder || it.IsBack) return;
        string? path = ResolveDataPath(it);
        if (path != null && IsPlaceableMesh(path))
        {
            _dataPress = e.GetPosition(DataList);
            _dragPlacePath = path;
        }
    }

    private void DataList_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_dataDragLive || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        if (string.IsNullOrEmpty(_dragPlacePath)) return;
        var d = e.GetPosition(DataList) - _dataPress;
        if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
        _dataDragLive = true;
    }

    private void PollDataDrag()
    {
        if (!_dataDragLive) return;
        bool escape = (GetAsyncKeyState(0x1B) & 0x8000) != 0;
        bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
        bool over = CursorInViewport(ViewportHost) || CursorInViewport(ViewportPanel);
        if (!_flyMode)
            System.Windows.Input.Mouse.OverrideCursor = over ? System.Windows.Input.Cursors.Cross : null;
        if (escape)
        {
            EndDataDrag(false);
            return;
        }
        if (down) return;
        EndDataDrag(over && _activeTab == "world");
    }

    private void EndDataDrag(bool place)
    {
        string? path = _dragPlacePath;
        _dragPlacePath = null;
        _dataDragLive = false;
        if (!_flyMode) System.Windows.Input.Mouse.OverrideCursor = null;
        if (!place || string.IsNullOrEmpty(path)) return;
        PlaceMeshInFront(path);
    }

    private bool CursorInViewport(System.Windows.FrameworkElement host)
    {
        if (!TryHostPoint(host, out var p)) return false;
        return p.X >= 0 && p.Y >= 0 && p.X <= host.ActualWidth && p.Y <= host.ActualHeight;
    }

    private bool TryHostPoint(System.Windows.FrameworkElement host, out System.Windows.Point local)
    {
        local = default;
        try
        {
            if (host == null || host.ActualWidth <= 1 || host.ActualHeight <= 1) return false;
            if (PresentationSource.FromVisual(host) == null) return false;
            if (!GetCursorPos(out var pt)) return false;
            local = host.PointFromScreen(new System.Windows.Point(pt.X, pt.Y));
            return true;
        }
        catch { return false; }
    }

    private DataListItem? DataItemAt(System.Windows.Point p)
    {
        DependencyObject? hit = DataList.InputHitTest(p) as DependencyObject;
        while (hit != null && hit is not System.Windows.Controls.ListBoxItem)
            hit = System.Windows.Media.VisualTreeHelper.GetParent(hit);
        if (hit is not System.Windows.Controls.ListBoxItem row) return null;
        return row.Content as DataListItem ?? DataList.ItemContainerGenerator.ItemFromContainer(row) as DataListItem;
    }

    private string? ResolveDataPath(DataListItem it)
    {
        string? path = it.FullPath;
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
            path = _resolver.ResolveByName(it.Name);
        return string.IsNullOrEmpty(path) ? null : path;
    }

    private static bool IsStubWorldFile(string? name)
    {
        string ext = System.IO.Path.GetExtension(name ?? "").ToLowerInvariant();
        return ext == ".sec" || ext == ".lrent";
    }

    private static bool IsPlaceableMesh(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext == ".xcmsh" || ext == ".xact" || ext == ".xmac" || ext == "._xmac" || ext == ".xnvmsh" || ext == ".spt";
    }

    private void DataList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataList.SelectedItem is not DataListItem it) return;
        try
        {
            if (it.IsFolder && !string.IsNullOrEmpty(it.FullPath))
            {
                _dataCurrentDir = it.FullPath;
                // keep search when going back; clear when entering normal folder? user asked keep until cleared
                // but entering a folder with active global search is confusing; keep it.
                DataBrowserRefresh_Click(sender, e);
                try { if (DataList.Items.Count > 0) DataList.ScrollIntoView(DataList.Items[0]); } catch { }
                return;
            }
            string? path = it.FullPath;
            if (!string.IsNullOrEmpty(path) && (!File.Exists(path) || _browserRoot == null ||
                !BrowserFolders.Contains(_browserRoot, path)))
            {
                Log($"Data file unavailable: {path}");
                return;
            }
            if (string.IsNullOrEmpty(path)) path = _resolver.ResolveByName(it.Name);
            if (string.IsNullOrEmpty(path))
            {
                Log($"Data: cannot resolve path for {it.Name} ({it.Location})");
                return;
            }
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            Log($"Data open: {path}");
            if (ext == ".xcmsh" || ext == ".xact" || ext == ".xmac" || ext == "._xmac" || ext == ".xnvmsh" || ext == ".spt")
            {
                if (_activeTab == "world") PlaceMeshInFront(path);
                else LoadMeshFile(path);
            }
            else if (ext == ".xmot" || ext == "._xmot")
                ImportAniPath(path);
            else if (ext == ".prj")
                OpenProject(path);
            else if (ext == ".node" || ext == ".secdat" || ext == ".lrentdat" || ext == ".sec" || ext == ".lrent")
                LoadWorldFile(path);
            else if (ext == ".lrgeo" || ext == ".lrgeodat")
                ShowGeometryFile(path);
            else
                Log($"Data: no handler for extension '{ext}' ({path})");
        }
        catch (Exception ex) { Log("Data open error: " + ex.Message); }
    }

    private void CreateStaticEntity_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab != "world" || string.IsNullOrWhiteSpace(_projectDir) ||
            string.IsNullOrWhiteSpace(_openWorldDir) || !Directory.Exists(_openWorldDir) ||
            SectorStamp.IsLibrary(_projectDir))
        {
            MessageBox.Show(this, "Open a writable GWE world project before placing a static object.",
                "Create Static Entity", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (DataList.SelectedItem is not DataListItem selected || selected.IsFolder || selected.IsBack)
        {
            MessageBox.Show(this,
                "In Data Browser, select a compiled static mesh (.xcmsh, .xmsh or .xnvmsh), then choose Create Entity → Static in the viewport.",
                "Create Static Entity", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string? path = ResolveDataPath(selected);
        string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) ||
            ext is not (".xcmsh" or ".xmsh" or ".xnvmsh"))
        {
            MessageBox.Show(this,
                "The selected Data Browser item is not an available compiled static mesh. Actors, NPC templates, animations and .spt resources are not accepted by this static placement command.",
                "Create Static Entity", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_browserRoot != null && !BrowserFolders.Contains(_browserRoot, path))
        {
            MessageBox.Show(this, "The selected resource is outside the active Data Browser root.",
                "Create Static Entity", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Log("Create Static Entity: " + path);
        PlaceMeshInFront(path);
    }

    private void DataList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            var it = DataItemAt(e.GetPosition(DataList));
            if (it == null || it.IsFolder || it.IsBack) return;
            string? path = ResolveDataPath(it);
            if (string.IsNullOrEmpty(path)) return;
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".node" && ext != ".lrentdat") return;
            DataList.SelectedItem = it;
            var menu = new ContextMenu();
            var merge = new MenuItem { Header = "Merge to scene" };
            string file = path;
            merge.Click += (_, _) => MergeDataFileToScene(file);
            menu.Items.Add(merge);
            menu.PlacementTarget = DataList;
            menu.IsOpen = true;
            e.Handled = true;
        }
        catch (Exception ex) { Log("Data menu: " + ex.Message); }
    }

    private async void MergeDataFileToScene(string path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
        {
            Log("Merge to scene: missing " + path);
            return;
        }
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext != ".node" && ext != ".lrentdat") return;
        var win = new WorldProgressWindow("Merge to scene") { Owner = this };
        win.Show();
        try
        {
            Log("Merge to scene: " + path);
            win.SetStatus("Reading " + System.IO.Path.GetFileName(path) + "...");
            _resolver.Paks = _paks;
            var built = await System.Threading.Tasks.Task.Run(() =>
            {
                byte[] data = System.IO.File.ReadAllBytes(path);
                var index = new WorldIndex();
                int added = WorldImport.LoadWorldIndexFromBytes(index, path, data, s => { });
                var scene = WorldImport.BuildSceneFromIndex(index, s => { }, (v, m, st) => { });
                return (added, scene);
            });
            var current = MeshViewport.CurrentScene ?? new LoadedScene();
            var mergedFile = WorldImportService.MergeLoadedFile(current, built.scene, path);
            int added = mergedFile.Added;
            int updated = mergedFile.Updated;
            var touched = mergedFile.Touched;
            if (added > 0)
            {
                FitSceneBounds(current);
                MeshViewport.SetScene(current);
                RefreshScenePanels();
            }
            else if (updated > 0)
            {
                MeshViewport.NoteSceneGrew();
                MeshViewport.NotePickDirty();
            }
            if (added > 0 || updated > 0)
            {
                if (_activeTab != "world") SetMainTab("world");
                if (_flyMode) SetFlyMode(false);
                FrameMerged(touched);
            }
            Log("Merge to scene: " + System.IO.Path.GetFileName(path) + " instances=" + built.added + " added=" + added + " updated=" + updated + " scene=" + current.Items.Count);
            win.SetStatus("added=" + added + " updated=" + updated);
            try { win.Close(); } catch { }
        }
        catch (Exception ex)
        {
            Log("Merge to scene error: " + ex.Message);
            try { win.AddLine(ex.Message); } catch { }
        }
    }

    private void FrameMerged(System.Collections.Generic.List<LoadedScene.Item> items)
    {
        if (items.Count == 0) return;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            float r = it.WorldRadius > 1f ? it.WorldRadius : 1f;
            var rr = new Vector3(r);
            min = Vector3.Min(min, it.WorldCenter - rr);
            max = Vector3.Max(max, it.WorldCenter + rr);
        }
        _camera.Target = (min + max) * 0.5f;
        float radius = (max - min).Length() * 0.5f;
        _camera.Distance = CameraSettings.FitDistance(radius < 50f ? 50f : radius);
    }
}
