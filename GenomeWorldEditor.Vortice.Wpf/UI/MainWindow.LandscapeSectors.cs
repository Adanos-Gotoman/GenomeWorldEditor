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
    private void ProxySectorList_Clear(object sender, RoutedEventArgs e)
    {
        ProxySectorList.Items.Clear();
        Log("Proxy sector list cleared");
    }

    private void ProxyLandscapesList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            int idx = ProxyLandscapesList.SelectedIndex;
            if (idx < 0 || idx >= _proxyLandscapePaths.Count) return;
            string path = _proxyLandscapePaths[idx];
            // If already loaded in scene, focus it; otherwise load it.
            var sc = MeshViewport.CurrentScene;
            if (sc != null)
            {
                string fn = System.IO.Path.GetFileName(path);
                for (int i = 0; i < sc.Items.Count; i++)
                {
                    if (string.Equals(System.IO.Path.GetFileName(sc.Items[i].Name), fn, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(sc.Items[i].Name, fn, StringComparison.OrdinalIgnoreCase))
                    {
                        MeshViewport.Select(i);
                        RefreshScenePanels();
                        MeshViewport.FocusSelected(_camera);
                        Log($"Focus landscape: {fn}");
                        return;
                    }
                }
            }
            LoadMeshFile(path);
        }
        catch (Exception ex) { Log("Proxy landscape open error: " + ex.Message); }
    }

    private void ProxySectorList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (ProxySectorList.SelectedItem is not EyeRow sectorRow || string.IsNullOrEmpty(sectorRow.Key)) return;
            string name = sectorRow.Key;
            string? path = _resolver.ResolveByName(name);
            if (string.IsNullOrEmpty(path))
            {
                // try roots
                foreach (var root in _resolver.Roots)
                {
                    var cand = Directory.EnumerateFiles(root, name, SearchOption.AllDirectories).FirstOrDefault();
                    if (cand != null) { path = cand; break; }
                }
            }
            if (string.IsNullOrEmpty(path)) { Log($"Proxy sector not found: {name}"); return; }
            LoadWorldFile(path);
        }
        catch (Exception ex) { Log("Proxy sector open error: " + ex.Message); }
    }

    private void ShowLandscapeContextMenu(LoadedScene.Item item)
    {
        try
        {
            var menu = new System.Windows.Controls.ContextMenu();
            var mi = new System.Windows.Controls.MenuItem { Header = "Import sector data" };
            mi.Click += (_, __) => ImportSectorsForLandscape(item, replaceExisting: true);
            menu.Items.Add(mi);
            menu.IsOpen = true;
        }
        catch (Exception ex) { Log("Landscape menu error: " + ex.Message); }
    }

    private void MergeSectorData_Click(object sender, RoutedEventArgs e)
    {
        int idx = ProxyLandscapesList.SelectedIndex;
        if (idx < 0 || idx >= _proxyLandscapePaths.Count)
        {
            Log("Merge sector data: select a landscape in the list.");
            return;
        }
        ImportProxyLandscapeSectors(idx, replaceExisting: false);
    }

    private void ImportProxyLandscapeSectors(int idx, bool replaceExisting)
    {
        if (idx < 0 || idx >= _proxyLandscapePaths.Count) return;
        string fn = System.IO.Path.GetFileName(_proxyLandscapePaths[idx]);
        var sc = MeshViewport.CurrentScene;
        LoadedScene.Item? found = null;
        if (sc != null)
        {
            foreach (var it in sc.Items)
            {
                var nm = (it.Name ?? "") + " " + (it.SourceFile ?? "");
                if (nm.IndexOf(fn, StringComparison.OrdinalIgnoreCase) >= 0) { found = it; break; }
            }
        }
        ImportSectorsForLandscape(found ?? new LoadedScene.Item { Name = fn, SourceFile = _proxyLandscapePaths[idx] }, replaceExisting);
    }

    private async void ImportSectorsForLandscape(LoadedScene.Item landscape, bool replaceExisting)
    {
        string landKey = LandFileName(landscape);
        bool tracked = false;
        try
        {
            if (landKey.Length > 0 && (_landSectorBusy.Contains(landKey) || LandSectorLoaded(landKey)))
            {
                Log("Sector data already exist: " + landKey);
                MessageBox.Show(this, "Sector data already exist.", "Import sector data");
                return;
            }
            if (landKey.Length > 0)
            {
                _landSectorBusy.Add(landKey);
                tracked = true;
            }
            Log($"Import sectors for landscape (bbox): {landscape?.Name}");
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var current = MeshViewport.CurrentScene;
            if (_sceneBuiltFromIndex && current != null && current.Items.Count > 0)
            {
                Log("Import sectors: using objects already in the scene");
                var memory = await System.Threading.Tasks.Task.Run(() => svc.TakeItemsInsideLandscape(current, landscape));
                if (memory.filteredCount >= 0)
                {
                    ApplyImportedSectorScene(memory.scene, memory.filteredCount, memory.files, replaceExisting, landKey);
                    return;
                }
                Log("Import sectors: landscape bounds missing on the scene item, using the cached index");
            }
            if (_worldIndex != null && _worldIndex.Instances.Count > 0)
                Log($"Import sectors: using cached world index ({_worldIndex.Instances.Count} instances)");
            else
                Log("Import sectors: no world index yet, indexing from disk");
            var cached = _worldIndex;
            WorldProgressWindow? win = null;
            void EnsureWin(string title)
            {
                if (win == null)
                {
                    win = new WorldProgressWindow(title) { Owner = this };
                    win.Show();
                }
            }
            var prog = new Progress<(double v, double m, string status, string line)>(p =>
            {
                if (!string.IsNullOrEmpty(p.status)) { EnsureWin("Import sectors (bbox)"); win!.SetStatus(p.status); }
                if (p.m > 0) { EnsureWin("Import sectors (bbox)"); win!.SetProgress(p.v, p.m); }
                if (!string.IsNullOrEmpty(p.line)) { EnsureWin("Import sectors (bbox)"); win!.AddLine(p.line); Log(p.line); }
            });
            var (scene, filteredCount, files) = await System.Threading.Tasks.Task.Run(() => svc.ImportSectorsByLandscape(landscape, null,
                report: s => ((IProgress<(double,double,string,string)>)prog).Report((0, 0, "", s)),
                progress: (v, m, s) => ((IProgress<(double,double,string,string)>)prog).Report((v, m, s, "")),
                cachedIndex: cached));
            ApplyImportedSectorScene(scene, filteredCount, files, replaceExisting, landKey);
            try { win?.Close(); } catch { }
        }
        catch (Exception ex) { Log("ImportSectorsForLandscape error: " + ex.Message); }
        finally
        {
            if (tracked) _landSectorBusy.Remove(landKey);
        }
    }

    private void ApplyImportedSectorScene(LoadedScene scene, int filteredCount, List<string> files, bool replaceExisting, string? landKey = null)
    {
        if (replaceExisting)
        {
            try { ProxySectorList.Items.Clear(); } catch { }
            _mergedLands.Clear();
        }
        RememberSectorFiles(files);
        var current = MeshViewport.CurrentScene;
        bool hadItems = current != null && current.Items.Count > 0;
        if (!hadItems)
        {
            if (scene.Items.Count > 0)
            {
                MeshViewport.SetScene(scene);
                PruneLandSectors(scene);
                var tracked = new System.Collections.Generic.List<LoadedScene.Item>();
                for (int i = 0; i < scene.Items.Count; i++)
                {
                    var it = scene.Items[i];
                    if (it == null || it.Terrain || it.Mesh == null) continue;
                    tracked.Add(it);
                }
                RememberLandSector(landKey, tracked, files);
                NoteSectorMerge(replaceExisting, landKey);
                RefreshScenePanels();
                FrameScene(scene, keepUserZoom: true);
            }
            Log($"Proxy sectors imported: instances={filteredCount} files={files.Count} sceneItems={scene.Items.Count}");
            RefreshNavClip();
            return;
        }

        int removed = 0;
        if (replaceExisting)
            removed = current!.Items.RemoveAll(it => it != null && !it.Terrain);
        PruneLandSectors(current);
        var mergedItems = WorldProxyImportService.AppendNewSectorItems(current!, scene);
        int added = mergedItems.added;
        RememberLandSector(landKey, mergedItems.tracked, files);
        NoteSectorMerge(replaceExisting, landKey);
        if (added > 0 || removed > 0)
        {
            FitSceneBounds(current);
            MeshViewport.SetScene(current);
            RefreshScenePanels();
        }
        if (replaceExisting)
            Log($"Proxy sectors replaced: removed={removed} added={added} instances={filteredCount} files={files.Count} sceneItems={current.Items.Count} (landscape kept)");
        else
            Log($"Proxy sectors appended: added={added} instances={filteredCount} files={files.Count} sceneItems={current.Items.Count} (landscape kept)");
        RefreshNavClip();
    }

    private void RememberSectorFiles(List<string> files)
    {
        if (files == null || files.Count == 0) return;
        var have = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var item in ProxySectorList.Items)
        {
            if (item is EyeRow row && !string.IsNullOrEmpty(row.Key)) have.Add(row.Key);
        }
        foreach (var f in files)
        {
            if (ProxySectorList.Items.Count >= 500) break;
            if (string.IsNullOrEmpty(f) || IsStubWorldFile(f) || !have.Add(f)) continue;
            ProxySectorList.Items.Add(new EyeRow(SectorShownName(f), f, -1, EyeRow.Kind.SectorFile, false));
        }
    }

    private static string LandFileName(LoadedScene.Item? landscape)
    {
        if (landscape == null) return "";
        string file = System.IO.Path.GetFileName(landscape.SourceFile ?? "");
        if (!string.IsNullOrEmpty(file)) return file;
        return System.IO.Path.GetFileName(landscape.Name ?? "") ?? "";
    }

    private bool LandSectorLoaded(string landKey)
    {
        if (string.IsNullOrEmpty(landKey) || !_landSectors.ContainsKey(landKey)) return false;
        PruneLandSectors(MeshViewport.CurrentScene);
        return _landSectors.TryGetValue(landKey, out var pack) && pack.Items.Count > 0;
    }

    private bool LandSectorAllHidden(string landKey)
    {
        if (!_landSectors.TryGetValue(landKey, out var pack) || pack.Items.Count == 0) return false;
        for (int i = 0; i < pack.Items.Count; i++)
            if (pack.Items[i] != null && !pack.Items[i].Hidden) return false;
        return true;
    }

    private void PruneLandSectors(LoadedScene? scene)
    {
        if (_landSectors.Count == 0) return;
        System.Collections.Generic.HashSet<LoadedScene.Item>? live = null;
        if (scene != null)
        {
            live = new System.Collections.Generic.HashSet<LoadedScene.Item>();
            for (int i = 0; i < scene.Items.Count; i++)
                if (scene.Items[i] != null) live.Add(scene.Items[i]);
        }
        var dead = new System.Collections.Generic.List<string>();
        foreach (var kv in _landSectors)
        {
            if (live == null)
            {
                dead.Add(kv.Key);
                continue;
            }
            kv.Value.Items.RemoveAll(it => it == null || !live.Contains(it));
            if (kv.Value.Items.Count == 0) dead.Add(kv.Key);
        }
        for (int i = 0; i < dead.Count; i++) _landSectors.Remove(dead[i]);
        SyncSeamCheck();
    }

    private void NoteSectorMerge(bool replaceExisting, string? landKey)
    {
        if (!replaceExisting && !string.IsNullOrEmpty(landKey) && _landSectors.ContainsKey(landKey))
            _mergedLands.Add(landKey);
        SyncSeamCheck();
    }

    private void SyncSeamCheck()
    {
        if (_mergedLands.Count > 0)
        {
            var drop = new System.Collections.Generic.List<string>();
            foreach (var key in _mergedLands)
                if (!_landSectors.ContainsKey(key)) drop.Add(key);
            for (int i = 0; i < drop.Count; i++) _mergedLands.Remove(drop[i]);
        }
        try { MenuSeamCheck.IsEnabled = _mergedLands.Count > 0; } catch { }
    }

    private void RememberLandSector(string? landKey, System.Collections.Generic.List<LoadedScene.Item> items, List<string>? files)
    {
        if (string.IsNullOrEmpty(landKey) || items.Count == 0) return;
        if (!_landSectors.TryGetValue(landKey, out var pack))
        {
            pack = new LandSector();
            _landSectors[landKey] = pack;
        }
        for (int i = 0; i < items.Count; i++)
            if (items[i] != null) pack.Items.Add(items[i]);
        if (files != null)
        {
            for (int i = 0; i < files.Count; i++)
            {
                string f = files[i];
                if (string.IsNullOrEmpty(f)) continue;
                bool have = false;
                for (int k = 0; k < pack.Files.Count; k++)
                    if (string.Equals(pack.Files[k], f, StringComparison.OrdinalIgnoreCase)) { have = true; break; }
                if (!have) pack.Files.Add(f);
            }
        }
        if (pack.Items.Count == 0) _landSectors.Remove(landKey);
    }

    private void ForgetLandSectorFiles(LandSector pack)
    {
        var still = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _landSectors)
        {
            if (ReferenceEquals(kv.Value, pack)) continue;
            for (int i = 0; i < kv.Value.Files.Count; i++) still.Add(kv.Value.Files[i]);
        }
        for (int i = ProxySectorList.Items.Count - 1; i >= 0; i--)
        {
            if (ProxySectorList.Items[i] is not EyeRow row || string.IsNullOrEmpty(row.Key)) continue;
            bool mine = false;
            for (int f = 0; f < pack.Files.Count; f++)
                if (string.Equals(pack.Files[f], row.Key, StringComparison.OrdinalIgnoreCase)) { mine = true; break; }
            if (mine && !still.Contains(row.Key)) ProxySectorList.Items.RemoveAt(i);
        }
    }

    private void DeleteLandSector(string landKey)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || !_landSectors.TryGetValue(landKey, out var pack))
        {
            Log("Delete sector data: nothing loaded for " + landKey);
            return;
        }
        var drop = new System.Collections.Generic.HashSet<LoadedScene.Item>(pack.Items);
        int removed = scene.Items.RemoveAll(it => it != null && drop.Contains(it));
        ForgetLandSectorFiles(pack);
        _landSectors.Remove(landKey);
        SyncSeamCheck();
        if (scene.Items.Count > 0) FitSceneBounds(scene);
        MeshViewport.Select(-1);
        MeshViewport.SetScene(scene.Items.Count > 0 ? scene : null);
        RefreshScenePanels();
        Log("Delete sector data: " + landKey + " removed=" + removed);
    }

    private void ToggleLandSectorHidden(string landKey)
    {
        PruneLandSectors(MeshViewport.CurrentScene);
        if (!_landSectors.TryGetValue(landKey, out var pack) || pack.Items.Count == 0)
        {
            Log("Hide sector data: nothing loaded for " + landKey);
            return;
        }
        bool show = LandSectorAllHidden(landKey);
        for (int i = 0; i < pack.Items.Count; i++)
            if (pack.Items[i] != null) pack.Items[i].Hidden = !show;
        RefreshScenePanels();
        Log((show ? "Show sector data: " : "Hide sector data: ") + landKey);
    }

    private static void FitSceneBounds(LoadedScene scene)
    {
        if (scene.Items.Count == 0) return;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            var r = new Vector3(it.WorldRadius);
            min = Vector3.Min(min, it.WorldCenter - r);
            max = Vector3.Max(max, it.WorldCenter + r);
        }
        scene.Center = (min + max) * 0.5f;
        scene.Radius = (max - min).Length() * 0.5f;
        if (scene.Radius < 1f) scene.Radius = 1f;
    }
}
