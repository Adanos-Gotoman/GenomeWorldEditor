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
    private sealed class LandSector
    {
        public readonly System.Collections.Generic.List<LoadedScene.Item> Items = new();
        public readonly System.Collections.Generic.List<string> Files = new();
    }

    // --- Proxy Level data ---
    private readonly System.Collections.Generic.List<string> _proxyLandscapePaths = new();
    private readonly System.Collections.Generic.Dictionary<string, LandSector> _landSectors = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.HashSet<string> _mergedLands = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.HashSet<string> _landSectorBusy = new(System.StringComparer.OrdinalIgnoreCase);
    private System.Collections.Generic.List<SectorCell> _sectorCells = new();
    private bool _sectorMapSync;

    private void ProxyImportWorldLandscape_Click(object sender, RoutedEventArgs e) => ImportProxyLandscapes(null, loadIntoScene: true, clearScene: false);

    private async void ProxyNewLandscapePlane_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = NewLandscapePlanePath();
            LandscapePlane.Write(path);
            Log("Landscape plane: " + path);
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var loaded = await System.Threading.Tasks.Task.Run(() => svc.LoadLandscapeMeshes(new System.Collections.Generic.List<string> { path }));
            if (loaded.Count == 0)
            {
                Log("Landscape plane was written, but the mesh did not load.");
                return;
            }
            var mesh = loaded[0].mesh;
            var scene = MeshViewport.CurrentScene ?? new LoadedScene();
            var basis = System.Numerics.Matrix4x4.Identity;
            var c = mesh.Center;
            string fn = System.IO.Path.GetFileName(path) ?? path;
            scene.Items.Add(new LoadedScene.Item
            {
                Mesh = mesh,
                Transform = basis,
                OriginalTransform = basis,
                WorldCenter = c,
                OriginalWorldCenter = c,
                WorldRadius = mesh.Radius,
                LocalMin = mesh.LocalMin,
                LocalMax = mesh.LocalMax,
                Name = fn,
                SourceFile = path,
                Terrain = true
            });
            int index = scene.Items.Count - 1;
            var min = new System.Numerics.Vector3(float.MaxValue);
            var max = new System.Numerics.Vector3(float.MinValue);
            foreach (var it in scene.Items)
            {
                var r = new System.Numerics.Vector3(it.WorldRadius);
                min = System.Numerics.Vector3.Min(min, it.WorldCenter - r);
                max = System.Numerics.Vector3.Max(max, it.WorldCenter + r);
            }
            scene.Center = (min + max) * 0.5f;
            scene.Radius = (max - min).Length() * 0.5f;
            if (scene.Radius < 1f) scene.Radius = 1f;
            MeshViewport.SetScene(scene);
            RefreshScenePanels();
            _proxyLandscapePaths.Add(path);
            ProxyLandscapesList.Items.Add(new EyeRow(fn, fn, -1, EyeRow.Kind.LandscapeFile, false));
            MeshViewport.Select(index);
            _camera.Target = c;
            _camera.Distance = CameraSettings.FitDistance(mesh.Radius < 50f ? 50f : mesh.Radius);
            Log("Landscape plane in the scene: " + fn + " radius " + mesh.Radius.ToString("0") + " cm");
        }
        catch (Exception ex) { Log("Landscape plane error: " + ex.Message); }
    }

    /// <summary>Open world folder, never the game tree. A library world is left untouched.</summary>
    private string NewLandscapePlanePath()
    {
        string world = OpenWorldDirectory();
        string dir;
        if (world.Length > 0 && !SectorStamp.IsLibrary(world))
            dir = System.IO.Path.Combine(world, "Landscape");
        else
        {
            dir = @"D:\Data\NewWorld\Landscape";
            if (world.Length > 0)
                Log("Landscape plane stays out of the game folder. Written under D:\\Data\\NewWorld\\Landscape.");
        }
        System.IO.Directory.CreateDirectory(dir);
        for (int i = 0; i < 1000; i++)
        {
            string path = System.IO.Path.Combine(dir, "New_Landscape_Cell_" + i.ToString("00") + ".xcmsh");
            if (!System.IO.File.Exists(path)) return path;
        }
        throw new System.IO.IOException("Too many landscape planes in " + dir);
    }

    private async void NewWorld_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "New world folder" };
        if (dlg.ShowDialog(this) != true) return;
        string folder = dlg.FolderName ?? "";
        if (!System.IO.Directory.Exists(folder)) return;
        if (SectorStamp.IsLibrary(folder))
        {
            Log("New world: the game folder is not written.");
            MessageBox.Show(this, "Choose a folder outside the game. The game Data folder is not written.", "New world");
            return;
        }
        try
        {
            Log("New world: writing " + folder);
            string prj = await System.Threading.Tasks.Task.Run(() => PlaneWorld.Write(folder));
            Log("New world: " + prj);
            Log("New world sector: " + PlaneWorld.SectorName);
            Log("New world landscape: " + System.IO.Path.Combine(folder, "_compiledMesh", "G3_New_Landscape_01", "lod", PlaneWorld.MeshLeaf));
            Log("New world collision: " + System.IO.Path.Combine(folder, "_compiledPhysic", PlaneWorld.CollisionLeaf));
            _resolver.AddRoot(folder);
            _resolver.IndexRoots();
            LoadWorldFile(prj);
        }
        catch (Exception ex)
        {
            Log("New world error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "New world");
        }
    }
    private void ProxyImportMyrtana_Click(object sender, RoutedEventArgs e) { WipeActiveScene(); ImportProxyLandscapes("Myrtana", loadIntoScene: true, clearScene: false); }
    private void ProxyImportNordmar_Click(object sender, RoutedEventArgs e) { WipeActiveScene(); ImportProxyLandscapes("Nordmar", loadIntoScene: true, clearScene: false); }
    private void ProxyImportVarant_Click(object sender, RoutedEventArgs e) { WipeActiveScene(); ImportProxyLandscapes("Varant", loadIntoScene: true, clearScene: false); }

    private void ProxyImportMyrtana_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e) { ShowProxyRegionMergeMenu("Myrtana", (FrameworkElement)sender); e.Handled = true; }
    private void ProxyImportNordmar_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e) { ShowProxyRegionMergeMenu("Nordmar", (FrameworkElement)sender); e.Handled = true; }
    private void ProxyImportVarant_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e) { ShowProxyRegionMergeMenu("Varant", (FrameworkElement)sender); e.Handled = true; }

    private void ShowProxyRegionMergeMenu(string region, FrameworkElement placement)
    {
        var menu = new System.Windows.Controls.ContextMenu();
        var mi = new System.Windows.Controls.MenuItem { Header = "Merge to scene" };
        mi.Click += (_, __) => ImportProxyLandscapes(region, loadIntoScene: true, clearScene: false);
        menu.Items.Add(mi);
        menu.PlacementTarget = placement;
        menu.IsOpen = true;
    }

    private async void ImportProxyLandscapes(string? region, bool loadIntoScene = false, bool clearScene = false)
    {
        WorldProgressWindow? win = null;
        try
        {
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var locals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var hits = svc.FindLandscapePaths(region, locals);
            _proxyLandscapePaths.Clear();
            ProxyLandscapesList.Items.Clear();
            foreach (var p in hits)
            {
                _proxyLandscapePaths.Add(p);
                string fn = System.IO.Path.GetFileName(p);
                ProxyLandscapesList.Items.Add(new EyeRow(fn, fn, -1, EyeRow.Kind.LandscapeFile, false));
            }
            string label = string.IsNullOrEmpty(region) ? "World" : region;
            Log($"Proxy landscapes ({label}): {hits.Count}");
            if (hits.Count == 0) Log($"  No landscape .xcmsh found for {label} under configured roots.");
            if (loadIntoScene && (hits.Count > 0 || locals.Count > 0))
            {
                win = new WorldProgressWindow($"Import landscapes ({label})") { Owner = this };
                win.Show();
                var paths = hits.ToList();
                var prog = new Progress<(double v,double m,string status,string line)>(p =>
                {
                    if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                    if (p.m > 0) win.SetProgress(p.v, p.m);
                    if (!string.IsNullOrEmpty(p.line)) win.AddLine(p.line);
                });
                var loaded = await System.Threading.Tasks.Task.Run(() => svc.LoadLandscapeMeshes(paths, p => ((IProgress<(double,double,string,string)>)prog).Report(p)));
                var cached = _worldIndex;
                if (locals.Count > 0) win.SetStatus("Resolving landscape objects from .node files...");
                var objects = await System.Threading.Tasks.Task.Run(() => svc.LoadLandscapeObjects(locals, cached));
                // Landscape vertices are already in render space. Identity keeps them there.
                // Sector matrices are swapped in WorldImportService; landscape refs are not.
                var scene = (clearScene ? null : MeshViewport.CurrentScene) ?? new LoadedScene();
                var basis = System.Numerics.Matrix4x4.Identity;
                var have = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                foreach (var it in scene.Items)
                {
                    string already = System.IO.Path.GetFileName(it.SourceFile ?? it.Name ?? "");
                    if (!string.IsNullOrEmpty(already)) have.Add(already);
                }
                int dupChunks = 0;
                foreach (var (p, mesh) in loaded)
                {
                    string fn = System.IO.Path.GetFileName(p) ?? p;
                    if (!have.Add(fn)) { dupChunks++; continue; }
                    var c = System.Numerics.Vector3.Transform(mesh.Center, basis);
                    scene.Items.Add(new LoadedScene.Item { Mesh = mesh, Transform = basis, OriginalTransform = basis, WorldCenter = c, OriginalWorldCenter = c, WorldRadius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax, Name = fn, SourceFile = p, Terrain = true });
                }
                int placed = WorldProxyImportService.MergeLandscapeObjects(scene, objects);
                Log($"Proxy landscape objects: added={placed} duplicate={objects.Items.Count - placed} duplicateCells={dupChunks}");
                if (scene.Items.Count > 0)
                {
                    var min = new System.Numerics.Vector3(float.MaxValue); var max = new System.Numerics.Vector3(float.MinValue);
                    foreach (var it in scene.Items) { min = System.Numerics.Vector3.Min(min, it.WorldCenter - new System.Numerics.Vector3(it.WorldRadius)); max = System.Numerics.Vector3.Max(max, it.WorldCenter + new System.Numerics.Vector3(it.WorldRadius)); }
                    scene.Center = (min + max) * 0.5f; scene.Radius = (max - min).Length() * 0.5f; if (scene.Radius < 1f) scene.Radius = 1f;
                }
                MeshViewport.SetScene(scene);
                RefreshScenePanels();
                RefreshNavClip();
                if (scene.Items.Count > 0)
                {
                    FrameScene(scene, keepUserZoom: true);
                }
                Log($"Proxy landscapes loaded into scene: {loaded.Count}/{paths.Count}");
            }
        }
        catch (Exception ex) { Log("ProxyImportLandscapes error: " + ex.Message); }
        finally { win?.Close(); }
    }

    private void ProxyLandscapesList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null && dep is not System.Windows.Controls.ListBoxItem) dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
            if (dep is System.Windows.Controls.ListBoxItem lbi) lbi.IsSelected = true;
            int idx = ProxyLandscapesList.SelectedIndex;
            if (idx < 0 || idx >= _proxyLandscapePaths.Count) return;
            string landKey = System.IO.Path.GetFileName(_proxyLandscapePaths[idx]);
            var menu = new System.Windows.Controls.ContextMenu();
            var mi = new System.Windows.Controls.MenuItem { Header = "Import sector data" };
            mi.Click += (_, __) => ImportProxyLandscapeSectors(idx, replaceExisting: true);
            menu.Items.Add(mi);
            var merge = new System.Windows.Controls.MenuItem { Header = "Merge sector data" };
            merge.Click += (_, __) =>
            {
                ProxyLandscapesList.SelectedIndex = idx;
                MergeSectorData_Click(ProxyLandscapesList, new RoutedEventArgs());
            };
            menu.Items.Add(merge);
            if (LandSectorLoaded(landKey))
            {
                var del = new System.Windows.Controls.MenuItem { Header = "Delete sector data" };
                del.Click += (_, __) => DeleteLandSector(landKey);
                menu.Items.Add(del);
                bool hidden = LandSectorAllHidden(landKey);
                var hide = new System.Windows.Controls.MenuItem { Header = hidden ? "Show sector data" : "Hide sector data" };
                hide.Click += (_, __) => ToggleLandSectorHidden(landKey);
                menu.Items.Add(hide);
            }
            ProxyLandscapesList.ContextMenu = menu;
            menu.IsOpen = true;
            e.Handled = true;
        }
        catch (Exception ex) { Log("Landscape list RMB error: " + ex.Message); }
    }

    private void ProxyLandscapesList_Clear(object sender, RoutedEventArgs e)
    {
        _proxyLandscapePaths.Clear();
        ProxyLandscapesList.Items.Clear();
        Log("Proxy landscapes cleared");
    }

    bool _worldSectorsOn;
    bool _worldSectorsBusy;
    int _worldSectorGen;
}
