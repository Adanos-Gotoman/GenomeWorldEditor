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
    private WorldIndex? _worldIndex;
    private bool _sceneBuiltFromIndex;

    private string? _rawProjectDir;
    private GenomeWorldEditor.Dx11.Formats.World.EntityCatalog.Book? _entityBook;
    private string? _projectDir;
    private string _openWorldDir = "";

    private void DecompileWorld_Click(object sender, RoutedEventArgs e)
    {
        var win = new DecompileWindow();
        win.Owner = this;
        win.LogLine = Log;
        win.ShowDialog();
        if (!string.IsNullOrEmpty(win.ProjectToOpen))
            OpenRawProject(win.ProjectToOpen);
    }

    private void FindEntity_Click(object sender, RoutedEventArgs e)
    {
        if (_entityBook == null || _entityBook.Count == 0)
        {
            MessageBox.Show(this, "Open a project decompiled with this build. Parents and property sets are stored beside that prj.", "Find entity");
            return;
        }
        var win = new EntityFindWindow(_entityBook) { Owner = this };
        win.ShowDialog();
    }

    private void OpenWorld_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Genome project (*.prj)|*.prj|All files (*.*)|*.*", Title = "Open project" };
        if (dlg.ShowDialog(this) != true) return;
        LoadWorldFile(dlg.FileName);
    }

    private void FrameScene(LoadedScene scene, bool keepUserZoom)
    {
        _camera.Target = scene.Center;
        if (keepUserZoom && Math.Abs(_camera.Distance - 25f) > 0.01f) return;
        _camera.Distance = CameraSettings.FitDistance(scene.Radius);
    }

    private void OpenProject(string path)
    {
        SectorSaveService.ClearRemoved();
        if (IsDecompiledPack(path))
        {
            OpenRawProject(path);
            return;
        }
        OpenOriginalProject(path);
    }

    private static bool IsDecompiledPack(string prjPath)
    {
        string bin = Path.Combine(Path.GetDirectoryName(prjPath) ?? "", "entities.bin");
        if (!File.Exists(bin)) return false;
        try
        {
            using var fs = File.OpenRead(bin);
            var magic = new byte[4];
            if (fs.Read(magic, 0, 4) != 4) return false;
            return magic[0] == (byte)'G' && magic[1] == (byte)'W' && magic[2] == (byte)'E' && magic[3] == (byte)'U';
        }
        catch { return false; }
    }

    private async void OpenOriginalProject(string path)
    {
        ProjectChain chain;
        try { chain = ProjectChain.Open(path); }
        catch (Exception ex)
        {
            Log("Project error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Open project");
            return;
        }
        var context = new ProjectContext(chain);
        void ActivateProject()
        {
            ClearSectorViewer();
            _rawProjectDir = null;
            _entityBook = null;
            _projectDir = Path.GetDirectoryName(path) ?? "";
            UseProjectContext(context);
            _openWorldDir = chain.WorldDirectory ?? "";
            _listsHeld = false;
            _sectorTreeReady = false;
            _sectorRootOpened = false;
            _sectorStemsReady = false;
            _sectorStemFolder.Clear();
            _sectorExpanded.Clear();
            _payloadCache.Clear();
            _payloadLoading.Clear();
            _payloadReadGen.Clear();
        }
        int on = 0;
        for (int i = 0; i < chain.Sectors.Count; i++) if (chain.Sectors[i].Enabled) on++;
        Log("Project: " + path + " world=" + chain.ActiveWorld + " sectors=" + chain.Sectors.Count + " on=" + on);
        var win = new WorldProgressWindow("Open World") { Owner = this };
        win.Show();
        try
        {
            win.SetStatus("Reading sectors...");
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            void Note(double v, double m, string st)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (m > 0) win.SetProgress(v, m);
                    if (string.IsNullOrEmpty(st)) return;
                    if (st.StartsWith("Reading", StringComparison.Ordinal)) win.SetStatus("Reading sectors...");
                    else if (st.StartsWith("Building", StringComparison.Ordinal)) win.SetStatus("Building scene...");
                    uiLines++;
                    var now = DateTime.UtcNow;
                    if (uiLines < 200 || (now - uiLast).TotalMilliseconds > 250)
                    {
                        uiLast = now;
                        win.AddLine(st);
                    }
                }));
            }
            string worldDir = chain.WorldDirectory ?? "";
            var index = new GenomeWorldEditor.Dx11.Formats.World.WorldIndex();
            await System.Threading.Tasks.Task.Run(() =>
                WorldImport.IndexFolder(index, worldDir,
                    line => Note(0, 0, line),
                    (done, total, name) => Note(done, total, "Reading sectors " + done + " / " + total + "  " + name), context));
            if (index.Instances.Count == 0)
            {
                ActivateProject();
                _worldIndex = index;
                _sceneBuiltFromIndex = false;
                MeshViewport.ClearScene();
                MeshViewport.ClearVolumes();
                _sectorTreeReady = false;
                RebuildSectorTree();
                Log("Project scene: no pictures in " + worldDir);
                string revealEmpty = _sectorRevealAfterOpen;
                _sectorRevealAfterOpen = "";
                if (revealEmpty.Length > 0)
                    Dispatcher.BeginInvoke(new Action(() => RefreshSectorPayload(revealEmpty)));
                try { win.Close(); } catch { }
                return;
            }
            Note(0, index.Instances.Count, "Building scene (" + index.Instances.Count + " pictures)...");
            var scene = await System.Threading.Tasks.Task.Run(() =>
                WorldImport.BuildSceneFromIndex(index,
                    report: s => Note(0, 0, s),
                    progress: (v, m, st) => Note(v, m, st)));
            ActivateProject();
            _worldIndex = index;
            _sceneBuiltFromIndex = true;
            MeshViewport.SetScene(scene);
            _sectorTreeReady = false;
            RefreshScenePanels();
            FrameScene(scene, keepUserZoom: false);
            Log($"Project scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
            string reveal = _sectorRevealAfterOpen;
            _sectorRevealAfterOpen = "";
            if (reveal.Length > 0)
                Dispatcher.BeginInvoke(new Action(() => RefreshSectorPayload(reveal)));
            try { win.Close(); } catch { }
        }
        catch (Exception ex)
        {
            Log("Project error: " + ex.Message);
            _sectorTreeReady = false;
            try { RebuildSectorTree(); } catch { }
            try { win.AddLine("ERROR: " + ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "Open project");
        }
    }

    private async void OpenRawProject(string path)
    {
        ClearSectorViewer();
        var win = new WorldProgressWindow("Open World") { Owner = this };
        win.Show();
        try
        {
            win.SetStatus("Reading entities...");
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            await LoadRawScene(path, (v, m, st) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (m > 0) win.SetProgress(v, m);
                if (string.IsNullOrEmpty(st)) return;
                if (m > 0)
                {
                    if (st.StartsWith("Reading", StringComparison.Ordinal)) win.SetStatus("Reading entities...");
                    else if (st.StartsWith("Building", StringComparison.Ordinal)) win.SetStatus("Building scene...");
                    else if (st.StartsWith("Done", StringComparison.Ordinal)) win.SetStatus(st);
                }
                uiLines++;
                var now = DateTime.UtcNow;
                if (uiLines < 200 || (now - uiLast).TotalMilliseconds > 250)
                {
                    uiLast = now;
                    win.AddLine(st);
                }
            })));
            try { win.Close(); } catch { }
        }
        catch (Exception ex)
        {
            Log("Raw project error: " + ex.Message);
            try { win.AddLine("ERROR: " + ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "Open project");
        }
    }

    private async System.Threading.Tasks.Task LoadRawScene(string path, Action<double, double, string> report)
    {
        if (report == null) report = (_, _, _) => { };
        string dir = Path.GetDirectoryName(path) ?? "";
        string blob = Path.Combine(dir, "entities.bin");
        bool compiled = File.Exists(Path.Combine(dir, "compile.txt"));
        if (!compiled && !File.Exists(blob))
            throw new FileNotFoundException("This prj is only the project header. It has no entities.", blob);
        WorldIndex index;
        string worldDir = GenomeWorldEditor.Dx11.Formats.World.SectorStamp.WorldDirectory(dir);
        if (compiled)
        {
            Log("Compiled project: " + path + ". Sector files are loaded. The ownerless list is not.");
            if (string.IsNullOrEmpty(worldDir))
                throw new DirectoryNotFoundException("The compiled project has no world folder.");
            report(0, 0, "Reading sector files...");
            index = new WorldIndex();
            await System.Threading.Tasks.Task.Run(() =>
                WorldImport.IndexFolder(index, worldDir,
                    line => report(0, 0, line),
                    (done, total, name) => report(done, total, "Reading sector files " + done + " / " + total + "  " + name)));
            if (index.Instances.Count == 0)
                throw new InvalidDataException("The compiled project has no sector entities.");
        }
        else
        {
            Log("Raw project: " + path + " owner=recorded blob=" + blob);
            report(0, 0, "Reading entities...");
            index = await System.Threading.Tasks.Task.Run(() =>
                UncompiledProject.LoadPictures(blob,
                    line => report(0, 0, line),
                    (done, total) => report(done, total, "Reading entities " + done + " / " + total)));
            if (index.Instances.Count == 0)
                throw new InvalidDataException("This decompile has positions only. Decompile the world again with this build.");
            if (!string.IsNullOrEmpty(worldDir))
            {
                report(0, 0, "Reading sector files...");
                await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.IndexFolder(index, worldDir,
                        line => report(0, 0, line),
                        (done, total, name) => report(done, total, "Reading sector files " + done + " / " + total + "  " + name)));
            }
        }
        report(0, index.Instances.Count, "Building scene (" + index.Instances.Count + " pictures)...");
        var scene = await System.Threading.Tasks.Task.Run(() =>
            WorldImport.BuildSceneFromIndex(index,
                report: s => report(0, 0, s),
                progress: (v, m, st) => report(v, m, st)));
        _worldIndex = index;
        UseProjectContext(new());
        _openWorldDir = worldDir ?? "";
        _rawSectorProjectPath = path;
        UseRawProject(dir);
        MeshViewport.SetScene(scene);
        RefreshScenePanels();
        FrameScene(scene, keepUserZoom: false);
        Log($"Raw scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
    }

    private void UseRawProject(string dir)
    {
        _rawProjectDir = dir ?? "";
        _projectDir = _rawProjectDir;
        try
        {
            _entityBook = GenomeWorldEditor.Dx11.Formats.World.EntityCatalog.Open(_rawProjectDir);
            if (_entityBook != null) Log("Entity catalog: " + _entityBook.Count + " entities");
        }
        catch (Exception ex)
        {
            _entityBook = null;
            Log("Entity catalog: " + ex.Message);
        }
        _listsHeld = false;
        _sectorTreeReady = false;
        _sectorRootOpened = false;
        _sectorStemsReady = false;
        _sectorStemFolder.Clear();
        _sectorExpanded.Clear();
    }

    private static string ShownSource(string? path)
    {
        string name = System.IO.Path.GetFileName(path ?? "");
        if (name.Length == 0) return "none";
        if (name.Equals("unassigned.node", StringComparison.OrdinalIgnoreCase)
            || name.Equals("unassigned.lrentdat", StringComparison.OrdinalIgnoreCase))
            return "none";
        return name;
    }

    private async void LoadWorldFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".prj")
        {
            OpenProject(path);
            return;
        }

        var win = new WorldProgressWindow("Open World") { Owner = this };
        win.Show();
        try
        {
            Log($"Open world: {path}");
            win.SetStatus($"Reading {System.IO.Path.GetFileName(path)}...");
            int _uiLines = 0; DateTime _uiLast = DateTime.UtcNow;
            var progress = new Progress<(double v,double m,string status,string line)>(p =>
            {
                if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                if (p.m > 0) win.SetProgress(p.v, p.m);
                if (!string.IsNullOrEmpty(p.line))
                {
                    _uiLines++;
                    var now = DateTime.UtcNow;
                    if (_uiLines < 200 || (now - _uiLast).TotalMilliseconds > 250)
                    {
                        _uiLast = now;
                        win.AddLine(p.line);
                    }
                }
            });

            var result = await System.Threading.Tasks.Task.Run(() =>
            {
                ((IProgress<(double,double,string,string)>)progress).Report((0, 0, "Indexing world file...", $"index: {path}"));
                var indexed = WorldImport.IndexOpenedFile(path, s => ((IProgress<(double,double,string,string)>)progress).Report((0, 0, "", s)));
                return (index: indexed.index, added: indexed.added, data: indexed.data, ext);
            });

            Log($"World parsed: {Path.GetFileName(path) ?? path} instances={result.index.Instances.Count} (+{result.added})");
            if (result.index.Instances.Count > 0)
            {
                win.SetStatus($"Building scene ({result.index.Instances.Count} instances)...");
                var scene = await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.BuildSceneFromIndex(result.index,
                        report: s => ((IProgress<(double,double,string,string)>)progress).Report((0,0,"",s)),
                        progress: (v,m,st) => ((IProgress<(double,double,string,string)>)progress).Report((v,m,st,""))));
                UseProjectContext(new());
                MeshViewport.SetScene(scene); RefreshScenePanels();
                FrameScene(scene, keepUserZoom: true);
                Log($"World scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
                win.SetStatus($"Done. items={scene.Items.Count}");
                win.AddLine($"DONE: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
                try { win.Close(); } catch { }
            }
            else
            {
                var sb = new StringBuilder();
                sb.AppendLine($"File: {path}");
                if (result.ext == ".node")
                {
                    NodeFile node = NodeFile.Read(result.data);
                    sb.AppendLine($"MeshRefs: {node.MeshRefs.Count}");
                    sb.AppendLine($"SptRefs: {node.SptRefs.Count}");
                }
                else if (result.ext == ".secdat")
                {
                    SecDat sec = SecDat.Read(result.data);
                    sb.AppendLine($"NodeFiles: {sec.NodeFiles.Count}");
                    sb.AppendLine($"LrentdatFiles: {sec.LrentdatFiles.Count}");
                }
                Log("World has no renderable instances. " + sb.ToString().Replace("\n", " "));
                win.AddLine("No renderable instances.");
                try { win.Close(); } catch { }
            }
        }
        catch (Exception ex) { Log("World open error: " + ex); try { win.AddLine("ERROR: " + ex.Message); } catch { } MessageBox.Show(this, ex.ToString(), "World open error"); }
    }
}
