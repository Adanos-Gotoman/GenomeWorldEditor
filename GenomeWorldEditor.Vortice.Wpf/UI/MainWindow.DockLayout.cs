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
    private string HomeEdge(TabItem tab)
    {
        if (_dockHome.TryGetValue(tab, out var h) && h != "float" && h != "closed") return h;
        if (ReferenceEquals(tab, TabLog) || ReferenceEquals(tab, TabData)) return "bottom";
        return "right";
    }

    private void AppendDockLines(System.Collections.Generic.List<string> lines)
    {
        void One(string id, TabItem tab)
        {
            foreach (var kv in _floatTabs)
            {
                if (!ReferenceEquals(kv.Value, tab)) continue;
                var win = kv.Key;
                lines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "dock={0}:float:{1:0},{2:0},{3:0},{4:0}", id, win.Left, win.Top, win.Width, win.Height));
                return;
            }
            var host = HostOf(tab);
            if (host == null)
            {
                lines.Add("dock=" + id + ":closed");
                return;
            }
            var leaf = LeafOf(host);
            string edge = leaf?.Edge ?? "right";
            string key = leaf?.Key ?? "p";
            lines.Add(key == "p" ? "dock=" + id + ":" + edge : "dock=" + id + ":" + edge + ":" + key);
        }
        One("scenemeshes", TabSceneMeshes);
        One("sectordata", TabSectorData);
        One("objectparams", TabObjectParams);
        One("selectedgroups", TabSelectedGroups);
        One("proxy", TabProxyLevel);
        One("loadsectors", TabLoadSectors);
        One("proxysectors", TabProxySectors);
        One("log", TabLog);
        One("data", TabData);
        foreach (var edge in DockEdges)
        {
            if (!_dockRoot.TryGetValue(edge, out var root) || root is not DockSplit)
                continue;
            lines.Add("docklayout=" + edge + ":" + Spec(root));
        }
    }

    private static string Spec(DockNode node)
    {
        if (node is DockLeaf leaf) return leaf.Key;
        var split = (DockSplit)node;
        var parts = new List<string>();
        foreach (var child in split.Children) parts.Add(Spec(child));
        return (split.Horizontal ? "h(" : "v(") + string.Join(",", parts) + ")";
    }

    private TabItem? TabById(string id) => id switch
    {
        "level" or "scenemeshes" => TabSceneMeshes,
        "sectordata" => TabSectorData,
        "objectparams" => TabObjectParams,
        "selectedgroups" => TabSelectedGroups,
        "proxy" => TabProxyLevel,
        "loadsectors" => TabLoadSectors,
        "proxysectors" => TabProxySectors,
        "log" => TabLog,
        "data" => TabData,
        _ => null
    };

    private void ApplySavedDocks()
    {
        _dockApplying = true;
        try
        {
            if (_savedDocks.TryGetValue("level", out var legacy) && !_savedDocks.ContainsKey("scenemeshes"))
            {
                _savedDocks["scenemeshes"] = legacy;
                _savedDocks["sectordata"] = legacy;
                _savedDocks["objectparams"] = legacy;
                _savedDocks["selectedgroups"] = legacy;
            }
            foreach (var edge in DockEdges)
            {
                if (!_savedLayouts.TryGetValue(edge, out var spec) || string.IsNullOrWhiteSpace(spec)) continue;
                try { _dockRoot[edge] = ParseLayout(edge, spec); }
                catch { _dockRoot[edge] = _dockPrimary[edge]; }
            }
            foreach (var kv in _savedDocks)
            {
                var tab = TabById(kv.Key);
                if (tab == null || kv.Key == "level") continue;
                string rest = kv.Value;
                string edge = rest;
                string extra = "";
                int colon = rest.IndexOf(':');
                if (colon > 0) { edge = rest.Substring(0, colon); extra = rest.Substring(colon + 1); }
                if (edge == "closed")
                {
                    HostOf(tab)?.Items.Remove(tab);
                    _dockHome[tab] = "closed";
                }
                else if (edge == "float")
                {
                    double x = double.NaN, y = double.NaN, w = 440, h = 680;
                    var nums = extra.Split(',');
                    if (nums.Length >= 4)
                    {
                        double.TryParse(nums[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x);
                        double.TryParse(nums[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y);
                        double.TryParse(nums[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out w);
                        double.TryParse(nums[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out h);
                    }
                    if (w < 200) w = 440;
                    if (h < 120) h = 680;
                    FloatTab(tab, center: true, followMouse: false, width: w, height: h);
                    if (!double.IsNaN(x) && !double.IsNaN(y))
                    {
                        foreach (var fl in _floatTabs)
                        {
                            if (!ReferenceEquals(fl.Value, tab)) continue;
                            fl.Key.Left = x;
                            fl.Key.Top = y;
                        }
                    }
                }
                else
                {
                    if (edge is not ("left" or "right" or "top" or "bottom" or "outertop" or "outerbottom"))
                        edge = "right";
                    string key = extra;
                    if (key.Contains(',') || key.Contains('(')) key = "p";
                    PlaceDockTab(edge, key.Length == 0 ? "p" : key, tab);
                }
            }
            foreach (var edge in DockEdges)
            {
                PruneEdge(edge);
                RealizeIfNeeded(edge);
            }
        }
        finally { _dockApplying = false; }
    }

    private void PlaceDockTab(string edge, string key, TabItem tab)
    {
        if (!_dockPrimary.ContainsKey(edge)) edge = "right";
        DockLeaf? leaf = string.Equals(key, "p", StringComparison.OrdinalIgnoreCase) ? _dockPrimary[edge] : FindInTree(edge, key);
        if (leaf == null && _dockLeaves.TryGetValue(edge + ":" + key, out var known)) leaf = known;
        leaf ??= _dockPrimary[edge];
        if (!ContainsLeaf(_dockRoot[edge], leaf))
        {
            var anchor = FirstOccupied(edge);
            if (anchor == null) _dockRoot[edge] = leaf;
            else SplitBeside(edge, anchor, leaf, DockHorizontalOk(edge) ? "right" : "below");
        }
        MoveTab(leaf.Tabs, tab);
        _dockHome[tab] = edge;
    }

    private DockNode ParseLayout(string edge, string spec)
    {
        spec = spec.Trim();
        if ((spec.StartsWith("v(") || spec.StartsWith("h(")) && spec.EndsWith(")") && spec.Length > 3)
        {
            bool horiz = spec[0] == 'h' && DockHorizontalOk(edge);
            var split = new DockSplit { Horizontal = horiz };
            foreach (var part in SplitArgs(spec.Substring(2, spec.Length - 3)))
            {
                if (part.Length == 0) continue;
                var child = ParseLayout(edge, part);
                bool dup = false;
                foreach (var have in split.Children)
                    if (ReferenceEquals(have, child)) dup = true;
                if (!dup) split.Children.Add(child);
            }
            if (split.Children.Count == 0) return _dockPrimary[edge];
            if (split.Children.Count == 1) return split.Children[0];
            return split;
        }
        return LeafForKey(edge, spec);
    }

    private DockLeaf LeafForKey(string edge, string key)
    {
        if (string.IsNullOrEmpty(key) || string.Equals(key, "p", StringComparison.OrdinalIgnoreCase))
            return _dockPrimary[edge];
        if (_dockLeaves.TryGetValue(edge + ":" + key, out var had)) return had;
        if (key.Length > 1 && (key[0] == 'g' || key[0] == 'G') && int.TryParse(key.Substring(1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) && n > _dockGen)
            _dockGen = n;
        var leaf = new DockLeaf { Tabs = CreateDockTabs(), Key = key, Edge = edge, Primary = false };
        _dockLeaves[edge + ":" + key] = leaf;
        return leaf;
    }

    private static List<string> SplitArgs(string inner)
    {
        var list = new List<string>();
        int depth = 0;
        int start = 0;
        for (int i = 0; i < inner.Length; i++)
        {
            char c = inner[i];
            if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ',' && depth == 0)
            {
                list.Add(inner.Substring(start, i - start).Trim());
                start = i + 1;
            }
        }
        if (start < inner.Length) list.Add(inner.Substring(start).Trim());
        return list;
    }

    private void RefreshDockChrome(bool save = true)
    {
        SetDockCol(ColDockLeft, SplitColLeft, SplitLeft, RegionOccupied("left"), 320);
        SetDockCol(ColDockRight, SplitColRight, SplitRight, RegionOccupied("right"), 380);
        SetDockRow(RowDockTop, SplitRowTop, SplitTop, RegionOccupied("top"), 220);
        SetDockRow(RowDockBottom, SplitRowBottom, SplitBottom, RegionOccupied("bottom"), 180);
        SetDockRow(RowDockOuterTop, SplitRowOuterTop, SplitOuterTop, RegionOccupied("outertop"), 220);
        SetDockRow(RowDockOuterBottom, SplitRowOuterBottom, SplitOuterBottom, RegionOccupied("outerbottom"), 180);
        SyncFilterHost(FilterHostWorld);
        if (save && !_dockApplying) SaveSettings();
    }

    private static void SetDockCol(ColumnDefinition col, ColumnDefinition splitCol, UIElement split, bool open, double size)
    {
        if (open)
        {
            if (col.Width.GridUnitType != GridUnitType.Pixel || col.Width.Value < 40) col.Width = new GridLength(size);
            splitCol.Width = new GridLength(6);
            split.Visibility = Visibility.Visible;
        }
        else
        {
            col.Width = new GridLength(0);
            splitCol.Width = new GridLength(0);
            split.Visibility = Visibility.Collapsed;
        }
    }

    private static void SetDockRow(RowDefinition row, RowDefinition splitRow, UIElement split, bool open, double size)
    {
        if (open)
        {
            if (row.Height.GridUnitType != GridUnitType.Pixel || row.Height.Value < 24) row.Height = new GridLength(size);
            splitRow.Height = new GridLength(6);
            split.Visibility = Visibility.Visible;
        }
        else
        {
            row.Height = new GridLength(0);
            splitRow.Height = new GridLength(0);
            split.Visibility = Visibility.Collapsed;
        }
    }

    private void DockSplit_Drag(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        switch (fe.Tag as string)
        {
            case "bottom": ResizeDockRow(RowDockBottom, -e.VerticalChange, BottomHeaderHeight()); break;
            case "top": ResizeDockRow(RowDockTop, e.VerticalChange); break;
            case "left": ResizeDockCol(ColDockLeft, e.HorizontalChange); break;
            case "right": ResizeDockCol(ColDockRight, -e.HorizontalChange); break;
        }
    }

    private void ResizeDockRow(RowDefinition row, double delta, double min = 72)
    {
        double chrome = WorldViewPanel.ActualHeight - RowViewport.ActualHeight - row.ActualHeight;
        double max = WorldViewPanel.ActualHeight - chrome - RowViewport.MinHeight;
        if (max < min) return;
        double next = row.ActualHeight + delta;
        if (next < min) next = min;
        if (next > max) next = max;
        row.Height = new GridLength(next);
    }

    private double BottomHeaderHeight()
    {
        double h = TabHeaderHeight(DockHostBottom);
        if (h < 24) h = 32;
        return h;
    }

    private static double TabHeaderHeight(System.Windows.DependencyObject root)
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is System.Windows.Controls.Primitives.TabPanel panel && panel.ActualHeight > 8)
                return Math.Ceiling(panel.ActualHeight + panel.Margin.Top + panel.Margin.Bottom + 2);
            double nested = TabHeaderHeight(child);
            if (nested > 0) return nested;
        }
        return 0;
    }

    private void ResizeDockCol(ColumnDefinition col, double delta)
    {
        double chrome = WorldViewPanel.ActualWidth - ColViewport.ActualWidth - col.ActualWidth;
        double max = WorldViewPanel.ActualWidth - chrome - ColViewport.MinWidth;
        if (max < 72) return;
        double next = col.ActualWidth + delta;
        if (next < 72) next = 72;
        if (next > max) next = max;
        col.Width = new GridLength(next);
    }
}
