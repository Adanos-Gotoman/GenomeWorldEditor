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
    private void OpenPak_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "G3 PAK (*.pak;*.p00;*.p01;*.p02;*.p03;*.mod)|*.pak;*.p00;*.p01;*.p02;*.p03;*.mod|All files (*.*)|*.*", Title = "Open G3V0 PAK" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _paks.Add(dlg.FileName);
            var pak = _paks.Paks[_paks.Paks.Count - 1].Archive;
            var sb = new StringBuilder();
            sb.AppendLine($"File: {dlg.FileName}");
            sb.AppendLine($"Entries: {pak.Entries.Count}");
            int show = Math.Min(pak.Entries.Count, 200);
            for (int i = 0; i < show; i++) { var en = pak.Entries[i]; sb.AppendLine($"{en.Name}  size={en.Size}  packed={en.PackedSize}  comp={en.Compression}"); }
            if (pak.Entries.Count > show) sb.AppendLine($"... ({pak.Entries.Count - show} more)");
            ShowTextWindow("PAK: " + Path.GetFileName(dlg.FileName) ?? string.Empty, sb.ToString());
        }
        catch (Exception ex) { Log("PAK open error: " + ex); MessageBox.Show(this, ex.ToString(), "PAK open error"); }
    }

    private void PakBrowser_Click(object sender, RoutedEventArgs e)
    {
        var w = new PakBrowserWindow(_paks) { Owner = this };
        w.BuildWorldAction = (name, data) =>
        {
            try
            {
                _resolver.Paks = _paks;
                _resolver.IndexRoots();
                var index = new GenomeWorldEditor.Dx11.Formats.World.WorldIndex();
                int added = WorldImport.LoadWorldIndexFromBytes(index, name, data);
                Log($"World indexed (PAK): {name} instances={index.Instances.Count} (+{added})");
                var scene = WorldImport.BuildSceneFromIndex(index);
                MeshViewport.SetScene(scene); RefreshScenePanels();
                FrameScene(scene, keepUserZoom: true);
                Log($"Scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
            }
            catch (Exception ex) { Log("Build world from PAK error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "Build World error"); }
        };
        w.Show();
    }

    private void AddDataFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select data folder (loose files)" };
        if (dlg.ShowDialog(this) != true) return;
        Log($"Indexing data folder: {dlg.FolderName}");
        _resolver.Paks = _paks;
        _resolver.AddRoot(dlg.FolderName);
        _resolver.IndexRoots();
        _indexedBrowserRoots = string.Join("|", _resolver.Roots);
        SelectBrowserRoot(dlg.FolderName);
        SaveSettings();
        Log($"Data folder indexed: {dlg.FolderName} (disk={_resolver.IndexedDiskFiles}, pak={_resolver.IndexedPakEntries})");
        try { DataBrowserRefresh_Click(sender, e); } catch { }
        MessageBox.Show(this, "Data folder indexed: " + dlg.FolderName, "Data folder");
    }

    private void UnpackPak_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new OpenFileDialog { Filter = "G3 PAK (*.pak;*.p00)|*.pak;*.p00|All files (*.*)|*.*", Title = "Open PAK to unpack" };
            if (dlg.ShowDialog(this) != true) return;
            var outDlg = new OpenFolderDialog { Title = "Select output folder" };
            if (outDlg.ShowDialog(this) != true) return;
            var arch = GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Open(dlg.FileName);
            arch.Unpack(outDlg.FolderName, dlg.FileName);
            Log($"PAK unpacked: {dlg.FileName} -> {outDlg.FolderName} ({arch.Entries.Count} entries)");
            MessageBox.Show(this, $"Unpacked {arch.Entries.Count} entries to\n{outDlg.FolderName}", "PAK Unpack");
        }
        catch (Exception ex) { Log("PAK unpack error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "PAK Unpack"); }
    }

    private void PackPak_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var inDlg = new OpenFolderDialog { Title = "Select folder to pack" };
            if (inDlg.ShowDialog(this) != true) return;
            var dlg = new SaveFileDialog { Filter = "G3 PAK (*.pak)|*.pak|All files (*.*)|*.*", Title = "Save PAK" };
            if (dlg.ShowDialog(this) != true) return;
            GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Pack(inDlg.FolderName, dlg.FileName);
            Log($"PAK packed: {inDlg.FolderName} -> {dlg.FileName}");
            MessageBox.Show(this, $"Packed to\n{dlg.FileName}", "PAK Pack");
        }
        catch (Exception ex) { Log("PAK pack error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "PAK Pack"); }
    }
}
