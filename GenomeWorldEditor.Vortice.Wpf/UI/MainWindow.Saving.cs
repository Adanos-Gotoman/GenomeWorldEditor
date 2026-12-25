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
    private string _saveDataFolder = "";
    private bool _saveOverwrite;
    private bool _saveBusy;

    private void SaveSector_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (SaveOpenProject()) return;
            string? rowKey = SectorDataList.SelectedItem is EyeRow row ? row.Key : null;
            var sources = SectorSaveService.Sources(MeshViewport.CurrentScene, MeshViewport.SelectedIndices(), rowKey, Log);
            if (sources.Count == 0)
            {
                if (SectorSaveService.HasLooseInsert(MeshViewport.CurrentScene))
                    Log("Save sector: the new mesh is not in a sector yet. Right-click it, Assign to sector, then the green plus.");
                else
                    Log("Save sector: nothing moved, and no .node or .lrentdat is selected.");
                return;
            }
            if (sources.Count != 1 && SectorSaveService.HasLooseInsert(MeshViewport.CurrentScene))
                Log("Save sector: a new mesh stays in the editor until a single .node or .lrentdat is saved. Select that sector in Sector Data.");
            sources.Sort((a, b) => SectorSaveService.Rank(a).CompareTo(SectorSaveService.Rank(b)));
            var roots = _resolver.Roots;
            bool only = sources.Count == 1;
            var sceneNow = MeshViewport.CurrentScene;
            var selectedNow = MeshViewport.SelectedIndices();
            string projectDir = _projectDir ?? "";
            var rest = new System.Collections.Generic.List<string>();
            int pubOk = 0, pubMiss = 0, pubFail = 0;
            for (int p = 0; p < sources.Count; p++)
            {
                int report;
                bool handled;

                try
                {
                    handled = SectorSaveService.TrySaveInProject(
                        sources[p], projectDir, sceneNow,
                        selectedNow, only, roots, Log, out report);
                }
                finally
                {
                    sceneNow?.InvalidateSourceIndex();
                }

                if (!handled)
                {
                    rest.Add(sources[p]);
                    continue;
                }
                if (report < 0) pubFail++;
                else { InvalidateLayer(sources[p]); pubOk++; pubMiss += report; }
            }
            RefreshSavedSectorPayloads(sources);
            if (rest.Count == 0)
            {
                if (pubFail == 0 && pubMiss == 0 && pubOk > 0)
                    MessageBox.Show(this, "All files saved successfully.", "Save world", MessageBoxButton.OK, MessageBoxImage.Information);
                else if (pubFail == 0 && pubOk > 0)
                    MessageBox.Show(this, "Files were written, but not every object landed in a sector. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                else if (pubOk + pubFail > 0)
                    MessageBox.Show(this, "Not every file was saved. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            sources = rest;
            if (_saveOverwrite)
            {
                BeginSaveChosenFolder(sources, only);
                return;
            }
            string? batchDir = null;
            for (int i = 0; i < sources.Count; i++)
            {
                string source = sources[i];
                string ext = System.IO.Path.GetExtension(source).ToLowerInvariant();
                string kind = ext == ".node" ? "static .node" : ext == ".lrent" ? "dynamic .lrent" : "dynamic .lrentdat";
                string startDir = !string.IsNullOrEmpty(batchDir) ? batchDir! : (System.IO.Path.GetDirectoryName(source) ?? "");
                if (string.IsNullOrEmpty(batchDir) && _saveDataFolder.Length > 0)
                {
                    string? hinted = SectorSaveService.DestInFolder(source, _saveDataFolder, roots);
                    string? hintedDir = string.IsNullOrEmpty(hinted) ? null : System.IO.Path.GetDirectoryName(hinted);
                    if (!string.IsNullOrEmpty(hintedDir)) startDir = hintedDir;
                }
                var dlg = new SaveFileDialog
                {
                    Title = sources.Count == 1 ? "Save " + kind : "Save " + kind + " (" + (i + 1) + " of " + sources.Count + ")",
                    FileName = System.IO.Path.GetFileName(source),
                    InitialDirectory = startDir,
                    DefaultExt = ext.TrimStart('.'),
                    AddExtension = true,
                    OverwritePrompt = true,
                    Filter = ext == ".node"
                        ? "Static sector (*.node)|*.node|All files (*.*)|*.*"
                        : ext == ".lrent"
                            ? "Dynamic sector (*.lrent)|*.lrent|All files (*.*)|*.*"
                            : "Dynamic sector (*.lrentdat)|*.lrentdat|All files (*.*)|*.*"
                };
                if (dlg.ShowDialog(this) != true)
                {
                    Log("Save sector skipped: " + System.IO.Path.GetFileName(source));
                    continue;
                }
                string dest = dlg.FileName ?? "";
                if (!System.IO.Path.IsPathRooted(dest) && startDir.Length > 0)
                    dest = System.IO.Path.Combine(startDir, dest);
                var choice = SectorSaveService.Accept(source, dest, roots);
                if (!choice.Ok)
                {
                    if (choice.Log.Length > 0) Log(choice.Log);
                    if (choice.Dialog != null)
                        MessageBox.Show(this, choice.Dialog, "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                    continue;
                }
                string? dir = System.IO.Path.GetDirectoryName(choice.FullDest);
                if (!string.IsNullOrEmpty(dir)) batchDir = dir;
                var saveScene = MeshViewport.CurrentScene;

                try
                {
                    if (SectorSaveService.Write(
                        source, choice.FullDest, roots,
                        saveScene, MeshViewport.SelectedIndices(),
                        only, Log) >= 0)
                    {
                        InvalidateLayer(choice.FullDest);
                    }
                }
                finally
                {
                    saveScene?.InvalidateSourceIndex();
                }
            }
        }
        catch (Exception ex) { Log("Save sector error: " + ex.Message); }
    }

    /// <summary>Rewrites the open project's world files, including sector doors, even when the scene did not move.</summary>
    private bool SaveOpenProject()
    {
        string projectDir = _projectDir ?? "";
        string worldDir = _openWorldDir ?? "";
        if (projectDir.Length == 0 || worldDir.Length == 0) return false;
        if (SectorStamp.IsLibrary(projectDir) || SectorStamp.IsLibrary(worldDir))
        {
            Log("Save world: the game folder is not written.");
            MessageBox.Show(this, "The game folder is not written. Save the open project.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
            return true;
        }
        var files = SectorSaveService.WorldSaveFiles(worldDir, projectDir);
        if (files.Count == 0) return false;

        if (_doorEdit && _doorPath.Length > 0)
        {
            if (!TakeDoorNumbers(out string bad))
            {
                Log("Save world: " + bad);
                MessageBox.Show(this, bad, "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                return true;
            }
            try
            {
                SectorSaveService.WriteDoor(_doorPath, _doorMinE, _doorMinU, _doorMinN, _doorMaxE, _doorMaxU, _doorMaxN);
                Log("Save world: door " + _doorPath
                    + "  east " + _doorMinE.ToString("0.#") + ".." + _doorMaxE.ToString("0.#")
                    + " cm, height " + _doorMinU.ToString("0.#") + ".." + _doorMaxU.ToString("0.#")
                    + " cm, north " + _doorMinN.ToString("0.#") + ".." + _doorMaxN.ToString("0.#") + " cm");
            }
            catch (Exception ex)
            {
                Log("Save world: door was not written. " + ex.Message);
                MessageBox.Show(this, ex.Message, "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                return true;
            }
        }

        if (SectorSaveService.HasLooseInsert(MeshViewport.CurrentScene))
            Log("Save sector: the new mesh is not in a sector yet. Right-click it, Assign to sector, then the green plus.");

        var sceneNow = MeshViewport.CurrentScene;
        var selectedNow = MeshViewport.SelectedIndices();
        var roots = _resolver.Roots;
        int ok = 0, fail = 0, miss = 0;
        Log("Save world: rewriting " + files.Count + " file(s) in " + worldDir);
        for (int i = 0; i < files.Count; i++)
        {
            string path = files[i];
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".lrgeodat") continue;
            if (ext != ".node" && ext != ".lrentdat")
            {
                if (SectorSaveService.RewriteBytes(path, projectDir, Log)) ok++;
                else fail++;
                continue;
            }
            int report;
            try
            {
                bool handled = SectorSaveService.TrySaveInProject(
                    path, projectDir, sceneNow, selectedNow, false, roots, Log, out report);
                if (!handled)
                {
                    Log("Save world: " + path + " is outside the open project.");
                    fail++;
                    continue;
                }
            }
            finally
            {
                sceneNow?.InvalidateSourceIndex();
            }
            if (report < 0) fail++;
            else { InvalidateLayer(path); ok++; miss += report; }
        }
        RefreshSavedSectorPayloads(files);
        for (int i = 0; i < files.Count; i++)
        {
            string path = files[i];
            if (!path.EndsWith(".lrgeodat", StringComparison.OrdinalIgnoreCase)) continue;
            if (SectorSaveService.SyncDoor(path, Log)) ok++;
            else fail++;
        }
        string worldName = System.IO.Path.GetFileName(worldDir.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
        string[] worldFiles = { worldName + ".wrl", worldName + ".wrldat", worldName + ".wrldatasc" };
        for (int i = 0; i < worldFiles.Length; i++)
        {
            string path = System.IO.Path.Combine(worldDir, worldFiles[i]);
            if (!System.IO.File.Exists(path)) continue;
            if (SectorSaveService.RewriteBytes(path, projectDir, Log)) ok++;
            else fail++;
        }
        if (fail == 0 && miss == 0 && ok > 0)
            MessageBox.Show(this, "All files saved successfully.", "Save world", MessageBoxButton.OK, MessageBoxImage.Information);
        else if (fail == 0 && ok > 0)
            MessageBox.Show(this, "Files were written, but not every object landed in a sector. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show(this, "Not every file was saved. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
        return true;
    }

    private async void BeginSaveChosenFolder(System.Collections.Generic.List<string> sources, bool includeLoose)
    {
        if (_saveBusy) return;
        _saveBusy = true;
        try
        {
            if (string.IsNullOrWhiteSpace(_saveDataFolder) || !System.IO.Directory.Exists(_saveDataFolder))
            {
                MessageBox.Show(this, "Choose a folder in Settings → Set game Data folder first.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Log("Save sector: looking up exact names in " + _saveDataFolder);
            var cursor = System.Windows.Input.Mouse.OverrideCursor;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>> index;
            try
            {
                string root = _saveDataFolder;
                index = await System.Threading.Tasks.Task.Run(() => SectorSaveService.IndexLeaves(root));
            }
            finally { System.Windows.Input.Mouse.OverrideCursor = cursor; }
            var win = new SavePlaceWindow(_saveDataFolder, sources, index) { Owner = this };
            if (win.ShowDialog() != true || win.Chosen == null)
            {
                Log("Save sector skipped.");
                return;
            }
            int ok = 0, missed = 0;
            var scene = MeshViewport.CurrentScene;
            var selected = MeshViewport.SelectedIndices();
            var roots = _resolver.Roots;
            for (int i = 0; i < sources.Count; i++)
            {
                string source = sources[i];
                string dest = win.Chosen[i] ?? "";
                if (dest.Length == 0)
                {
                    Log("Save sector: " + System.IO.Path.GetFileName(source) + " has no folder.");
                    continue;
                }
                Log("Save sector: " + System.IO.Path.GetFileName(source) + " → " + dest);
                try
                {
                    string? dir = System.IO.Path.GetDirectoryName(dest);
                    if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
                }
                catch (Exception ex)
                {
                    Log("Save sector: cannot create " + dest + ". " + ex.Message);
                    continue;
                }
                int report;

                try
                {
                    report = SectorSaveService.Write(
                        source, dest, roots, scene, selected,
                        includeLoose, Log, replaceChosen: true);
                }
                finally
                {
                    scene?.InvalidateSourceIndex();
                }

                if (report < 0) continue;

                InvalidateLayer(dest);
                ok++;
                missed += report;
            }
            if (ok == sources.Count && missed == 0)
                MessageBox.Show(this, "All files saved successfully.", "Save world", MessageBoxButton.OK, MessageBoxImage.Information);
            else if (ok == sources.Count)
                MessageBox.Show(this, "Files were written, but not every object landed in a sector. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
            else
                MessageBox.Show(this, "Not every file was saved. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex) { Log("Save sector error: " + ex.Message); }
        finally { _saveBusy = false; }
    }
}
