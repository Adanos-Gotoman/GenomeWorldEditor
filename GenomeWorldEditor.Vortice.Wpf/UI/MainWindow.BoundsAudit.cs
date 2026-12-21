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
    private bool _bboxAuditRunning;

    private async void ProxyBBoxAudit_Click(object sender, RoutedEventArgs e)
    {
        if (_bboxAuditRunning) return;
        _bboxAuditRunning = true;
        WorldProgressWindow? win = null;
        try
        {
            var index = _worldIndex;
            if (index == null || index.Instances.Count == 0)
            {
                win = new WorldProgressWindow("Test bbox") { Owner = this };
                win.Show();
                win.SetStatus("Indexing...");
                Log("Test bbox: no index yet, building it once");
                var progress = new Progress<(double v, double m, string status, string line)>(p =>
                {
                    if (win == null) return;
                    if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                    if (p.m > 0) win.SetProgress(p.v, p.m);
                    if (!string.IsNullOrEmpty(p.line)) win.AddLine(p.line);
                });
                var built = await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.BuildIndexFromPaksAndRoots(
                        report: s => ((IProgress<(double, double, string, string)>)progress).Report((0, 0, "", s)),
                        progress: (v, m, st) => ((IProgress<(double, double, string, string)>)progress).Report((v, m, st, ""))));
                index = built.index;
                if (index.Instances.Count > 0) _worldIndex = index;
            }
            else
                Log($"Test bbox: index already exists ({index.Instances.Count}), not rebuilding");

            if (index == null || index.Instances.Count == 0)
            {
                MessageBox.Show(this, "The index is empty. Load a PAK or a data folder first.", "Test bbox");
                return;
            }

            if (win == null)
            {
                win = new WorldProgressWindow("Test bbox") { Owner = this };
                win.Show();
            }
            win.SetStatus("Measuring landscape boxes...");
            var scene = _activeTab == "world" ? MeshViewport.CurrentScene : _worldTabState.Scene;
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var lines = new Progress<string>(s =>
            {
                if (win == null || string.IsNullOrEmpty(s)) return;
                win.SetStatus(s);
                win.AddLine(s);
            });
            WorldIndex held = index;
            var result = await System.Threading.Tasks.Task.Run(() =>
                svc.AuditLandscapeCoverage(held, scene, s => ((IProgress<string>)lines).Report(s), null));

            if (!string.IsNullOrEmpty(result.Error))
            {
                try { win.Close(); } catch { }
                win = null;
                MessageBox.Show(this, result.Error, "Test bbox");
                return;
            }

            int placed = 0;
            if (result.ImportIndex.Instances.Count > 0)
            {
                int total = result.ImportIndex.Instances.Count;
                win.SetStatus("Importing sector objects: " + total);
                win.AddLine(total + " objects are inside the boxes. Loading meshes...");
                int uiLines = 0;
                DateTime uiLast = DateTime.UtcNow;
                var buildProg = new Progress<(double v, double m, string status, string line)>(p =>
                {
                    if (win == null) return;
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
                WorldIndex importIndex = result.ImportIndex;
                var imported = await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.BuildSceneFromIndex(importIndex,
                        report: s => ((IProgress<(double, double, string, string)>)buildProg).Report((0, 0, "", s)),
                        progress: (v, m, st) => ((IProgress<(double, double, string, string)>)buildProg).Report((v, m, st, ""))));
                var files = new List<string>();
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var insts = importIndex.Instances;
                for (int i = 0; i < insts.Count; i++)
                {
                    string fu = insts[i].FileUri ?? "";
                    if (fu.Length > 0 && used.Add(fu)) files.Add(fu);
                }
                if (_activeTab != "world") SetMainTab("world");
                ApplyImportedSectorScene(imported, total, files, replaceExisting: true);
                placed = total;
            }

            try { win.Close(); } catch { }
            win = null;

            Log("Test bbox: landscapes=" + result.Landscapes + " placed=" + placed
                + " single=" + result.Single + " dups=" + result.Overlap
                + " gaps=" + result.Gap + " missing=" + result.Missing
                + " borderOverlap=" + result.BorderOverlap + " borderGap=" + result.BorderGap
                + " guidFar=" + result.GuidFar
                + " empty=" + result.EmptyBoxes);

            if (result.Overlap == 0 && result.Gap == 0 && result.Missing == 0
                && result.BorderOverlap == 0 && result.BorderGap == 0)
            {
                MessageBox.Show(this,
                    "The box edges meet.\n\n"
                    + placed + " sector objects were placed in the scene.\n"
                    + "No box overlaps, gaps, border duplicates, or missing objects.\n"
                    + "Distant copies of one GUID: " + result.GuidFar + ". That is not a box edge.\n\n"
                    + "Landscapes: " + result.Landscapes + " (in the scene " + result.FromScene + ", from disk " + result.FromDisk + ")\n"
                    + "Empty boxes: " + result.EmptyBoxes + ". That is not an error.",
                    "Test bbox");
                return;
            }
            ShowBBoxAuditWindow(result);
        }
        catch (Exception ex)
        {
            Log("Test bbox error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Test bbox");
        }
        finally
        {
            _bboxAuditRunning = false;
            try { win?.Close(); } catch { }
        }
    }

    private void ShowBBoxAuditWindow(WorldProxyImportService.BBoxAuditResult result)
    {
        var win = new Window
        {
            Title = "Test bbox — differences",
            Width = 980,
            Height = 640,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = UiTheme.Window
        };
        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        string shown = result.Problems.Count < result.ProblemTotal
            ? "Showing " + result.Problems.Count + " of " + result.ProblemTotal + "."
            : "Showing all " + result.ProblemTotal + ".";
        var header = new TextBlock
        {
            Foreground = UiTheme.Ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
            Text = "Imported into the scene: " + result.ImportIndex.Instances.Count + ".\n"
                + "Box overlaps: " + result.BorderOverlap + " — two Landscape_Cell boxes overlap.\n"
                + "No join: " + result.BorderGap + " — a hole of up to 50 m between neighboring boxes.\n"
                + "Point in two boxes: " + result.Overlap + " — one GUID position on a shared edge. The same GUID at the other end of the map is not included (" + result.GuidFar + " such copies).\n"
                + "Object gaps: " + result.Gap + " — an object is near a box but outside it.\n"
                + "Missing: " + result.Missing + " — an object is far from every landscape.\n"
                + "Landscapes: " + result.Landscapes + " (scene " + result.FromScene + ", disk " + result.FromDisk + ")"
                + "    In exactly one: " + result.Single
                + "    Empty boxes (not an error): " + result.EmptyBoxes + "\n"
                + shown + " A click moves the camera."
        };

        var list = new ListBox
        {
            Background = UiTheme.Panel,
            Foreground = UiTheme.Ink,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x44)),
            FontFamily = new FontFamily("Consolas")
        };
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, UiTheme.Ink.Clone()));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4, 2, 4, 2)));
        list.ItemContainerStyle = itemStyle;
        for (int i = 0; i < result.Problems.Count; i++)
            list.Items.Add(result.Problems[i].Title);
        list.PreviewMouseLeftButtonUp += (_, ev) =>
        {
            var dep = ev.OriginalSource as DependencyObject;
            while (dep != null && dep is not ListBoxItem)
                dep = VisualTreeHelper.GetParent(dep);
            if (dep is not ListBoxItem row) return;
            int i = list.ItemContainerGenerator.IndexFromContainer(row);
            if (i < 0 || i >= result.Problems.Count) return;
            FocusBBoxHit(result.Problems[i]);
        };

        var close = new Button
        {
            Content = "Close",
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Padding = new Thickness(14, 4, 14, 4)
        };
        close.Click += (_, __) => win.Close();

        Grid.SetRow(header, 0);
        Grid.SetRow(list, 1);
        Grid.SetRow(close, 2);
        root.Children.Add(header);
        root.Children.Add(list);
        root.Children.Add(close);
        win.Content = root;
        win.Show();
    }

    private void FocusBBoxHit(WorldProxyImportService.BBoxAuditHit hit)
    {
        if (_activeTab != "world") SetMainTab("world");
        var sc = MeshViewport.CurrentScene;
        int best = -1;
        if (sc != null)
        {
            float bestD = 300f * 300f;
            for (int i = 0; i < sc.Items.Count; i++)
            {
                var it = sc.Items[i];
                if (it == null) continue;
                if (!string.IsNullOrEmpty(hit.Guid) && string.Equals(it.Guid, hit.Guid, StringComparison.OrdinalIgnoreCase))
                {
                    best = i;
                    break;
                }
                float d2 = (it.WorldCenter - hit.Render).LengthSquared();
                if (d2 < bestD) { bestD = d2; best = i; }
            }
        }
        if (best >= 0)
        {
            MeshViewport.Select(best);
            SyncSelectionPanels(best);
            MeshViewport.FocusSelected(_camera);
            Log("Test bbox: camera on " + hit.Name);
            return;
        }
        _camera.Target = hit.Render;
        _camera.Distance = 4000f;
        Log("Test bbox: the object is not in the scene, camera on "
            + hit.Render.X.ToString("0") + " " + hit.Render.Y.ToString("0") + " " + hit.Render.Z.ToString("0"));
    }
}
