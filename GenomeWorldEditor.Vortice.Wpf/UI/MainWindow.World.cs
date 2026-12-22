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
    private void Vfs_Click(object sender, RoutedEventArgs e)
    {
        _resolver.Paks = _paks;
        _resolver.IndexRoots();
        Log($"VFS open (disk={_resolver.IndexedDiskFiles}, pak={_resolver.IndexedPakEntries})");
        var w = new VfsWindow(_resolver, _paks) { Owner = this };
        w.Show();
    }

    private async void BuildWorld_Click(object sender, RoutedEventArgs e)
    {
        string dir = _projectDir ?? "";
        if (string.IsNullOrWhiteSpace(dir) || !File.Exists(Path.Combine(dir, "decompile.txt")))
        {
            MessageBox.Show(this,
                "Open a partial decompile first. Build World compiles that project and does not load the world.",
                "Build World");
            return;
        }
        var choice = new CompileChoiceWindow { Owner = this };
        if (choice.ShowDialog() != true) return;
        BuildWorldButton.IsEnabled = false;
        var win = new WorldProgressWindow("Build World") { Owner = this };
        win.Show();
        win.SetStatus("Compiling into " + choice.DestDir + ". This does not load the world.");
        try
        {
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            WorldCompile.Report report = await System.Threading.Tasks.Task.Run(() =>
                WorldCompile.Run(dir, choice.DestDir, choice.PackDoors,
                    line => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        Log(line);
                        uiLines++;
                        var now = DateTime.UtcNow;
                        if (uiLines < 80 || (now - uiLast).TotalMilliseconds > 250)
                        {
                            uiLast = now;
                            win.AddLine(line);
                        }
                    })),
                    (done, total, name) => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (total > 0) win.SetProgress(done, total);
                        if (!string.IsNullOrEmpty(name)) win.SetStatus(name);
                    })),
                    System.Threading.CancellationToken.None));
            var bakeRoots = new System.Collections.Generic.List<string>(_resolver.Roots);
            bakeRoots.Add(report.Dest);
            string bakeParent = System.IO.Path.GetDirectoryName(report.Dest) ?? "";
            if (bakeParent.Length > 0) bakeRoots.Add(bakeParent);
            CollisionBake.BakeCompiled(report.Dest, bakeRoots, Log);
            string dyn = report.DynamicsCopiedWhole
                ? "Dynamics stay in the shared SysDyn file."
                : "Dynamics placed in sectors: " + report.PlacedDynamics
                    + ". Left in SysDyn: " + report.KeptInSys
                    + " (story travelers " + report.StoryKept + ", no free door " + report.OutsideOrBusy + ").";
            string text = "Compiled " + report.SectorsCreated + " new sectors and " + report.NodesWritten
                + " node files. Static entities: " + report.StaticEntities + ".\n" + dyn
                + "\nFolder: " + report.Dest
                + "\nGame path: " + report.GamePath
                + "\nThe partial decompile was not changed. The open scene was not reloaded.";
            Log(text.Replace("\n", " "));
            try { win.Close(); } catch { }
            MessageBox.Show(this, text, "Build World");
        }
        catch (Exception ex)
        {
            Log("Build World error: " + ex.Message);
            try { win.AddLine("ERROR: " + ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "Build World");
        }
        finally
        {
            BuildWorldButton.IsEnabled = true;
        }
    }

    private async void TestIndex_Click(object sender, RoutedEventArgs e)
    {
        var win = new WorldProgressWindow("Index game Data") { Owner = this };
        win.Show();
        try
        {
            Log("Index game Data: start");
            win.SetStatus("Indexing world files...");
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            var progress = new Progress<(double v, double m, string status, string line)>(p =>
            {
                if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                if (p.m > 0) win.SetProgress(p.v, p.m);
                if (!string.IsNullOrEmpty(p.line))
                {
                    uiLines++;
                    var now = DateTime.UtcNow;
                    if (uiLines < 40 || (now - uiLast).TotalMilliseconds > 250)
                    {
                        uiLast = now;
                        win.AddLine(p.line);
                    }
                }
            });
            var result = await System.Threading.Tasks.Task.Run(() =>
                WorldImport.BuildIndexFromPaksAndRoots(
                    report: s => ((IProgress<(double, double, string, string)>)progress).Report((0, 0, "", s)),
                    progress: (v, m, st) => ((IProgress<(double, double, string, string)>)progress).Report((v, m, st, ""))));
            if (result.index.Instances.Count > 0) _worldIndex = result.index;
            if (result.index.Instances.Count > 0)
                await LoadNavFromIndexedFiles(true);
            try { win.Close(); } catch { }
            if (result.index.Instances.Count == 0)
            {
                Log("Index game Data: no instances");
                MessageBox.Show(this, "The index is empty. Load a PAK or a data folder first.", "Index game Data");
                return;
            }
            Log($"Index game Data: files={result.files} instances={result.index.Instances.Count} (+{result.added}). Scene not changed.");
            MessageBox.Show(this,
                "Index ready. Nothing was imported into the scene.\n\nObjects: " + result.index.Instances.Count + "\nFiles: " + result.files,
                "Index game Data");
        }
        catch (Exception ex)
        {
            Log("Index game Data error: " + ex.Message);
            try { win.Close(); } catch { }
            MessageBox.Show(this, ex.Message, "Index game Data");
        }
    }

    private void WipeActiveScene()
    {
        DisarmAssign();
        _sceneBuiltFromIndex = false;
        _landSectors.Clear();
        _mergedLands.Clear();
        SyncSeamCheck();
        _soloPrevHidden = null;
        _soloSectorKey = null;
        MeshViewport.ClearScene();
        MeshViewport.ClearVolumes();
        try { if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = false; } catch { }
        SetAnimTransportVisible(false);
        _currentMotion = null; _animPlaying = false;
        RefreshScenePanels();
    }

    private void ClearScene_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab != "world")
        {
            WipeActiveScene();
            Log("Scene cleared.");
            return;
        }
        var scene = MeshViewport.CurrentScene;
        if (scene == null || scene.Items.Count == 0)
        {
            Log("Scene is already empty.");
            return;
        }
        MeshViewport.ShowActors = false;
        MeshViewport.ShowNodes = false;
        MeshViewport.ShowEntities = false;
        MeshViewport.ShowTrees = false;
        MeshViewport.ShowGrass = false;
        SyncFilterChecks();
        Log("Scene categories hidden. A pictogram shows that category again. Clear World removes the scene.");
    }

    private void ClearWorld_Click(object sender, RoutedEventArgs e)
    {
        _listsHeld = true;
        _undo.Clear();
        _redo.Clear();
        _navClipProxy = false;
        _navBoxes.Clear();
        _navMode = NavMode.Off;
        _syncNav = true;
        BtnNavMap.IsChecked = false;
        _syncNav = false;
        DropNav();
        WipeActiveScene();
        _proxyLandscapePaths.Clear();
        ProxyLandscapesList.Items.Clear();
        ProxySectorList.Items.Clear();
        SectorDataList.Items.Clear();
        _sectorRowByKey.Clear();
        _payloadCache.Clear();
        _payloadLoading.Clear();
        _sectorExpanded.Clear();
        _sectorFocusFile = "";
        _sectorFocusGuid = "";
        _sectorTreeReady = false;
        if (ChkSectorBox.IsChecked == true) ChkSectorBox.IsChecked = false;
        if (SectorMapAllBounds.IsChecked == true) SectorMapAllBounds.IsChecked = false;
        ClearSectorViewer();
        _camera.Target = System.Numerics.Vector3.Zero;
        _camera.Distance = 25f;
        _camera.Yaw = 0.6f;
        _camera.Pitch = 0.4f;
        MeshViewport.ShowActors = true;
        MeshViewport.ShowNodes = true;
        MeshViewport.ShowEntities = true;
        MeshViewport.ShowTrees = true;
        MeshViewport.ShowGrass = true;
        SyncFilterChecks();
        Log("World cleared.");
    }
}
