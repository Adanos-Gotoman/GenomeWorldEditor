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
    private static readonly string[] DockEdges = { "left", "right", "top", "bottom", "outertop", "outerbottom" };

    private int _dockGen;
    private readonly System.Collections.Generic.Dictionary<string, string> _savedDocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, string> _savedLayouts = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, string> _uiPrefs = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, DockNode> _dockRoot = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, DockLeaf> _dockPrimary = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, DockLeaf> _dockLeaves = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<TabItem, string> _dockHome = new();

    private abstract class DockNode { }

    private sealed class DockLeaf : DockNode
    {
        public TabControl Tabs = null!;
        public string Key = "p";
        public string Edge = "right";
        public bool Primary;
    }

    private sealed class DockSplit : DockNode
    {
        public bool Horizontal;
        public readonly List<DockNode> Children = new();
    }

    private sealed class DockTarget
    {
        public string Edge = "right";
        public string Place = "fill";
        public TabControl? Group;
    }

    private static bool DockHorizontalOk(string edge) => edge is "top" or "bottom" or "outertop" or "outerbottom";

    private void InitDockRoots()
    {
        AddPrimary("left", DockTabsLeft);
        AddPrimary("right", WorldAdminTabs);
        AddPrimary("top", DockTabsTop);
        AddPrimary("bottom", DockTabsBottom);
        AddPrimary("outertop", DockTabsOuterTop);
        AddPrimary("outerbottom", DockTabsOuterBottom);
    }

    private void AddPrimary(string edge, TabControl tabs)
    {
        var leaf = new DockLeaf { Tabs = tabs, Key = "p", Edge = edge, Primary = true };
        _dockPrimary[edge] = leaf;
        _dockRoot[edge] = leaf;
        _dockLeaves[edge + ":p"] = leaf;
    }

    private Grid HostGrid(string edge) => edge switch
    {
        "left" => DockHostLeft,
        "right" => WorldAdminHost,
        "top" => DockHostTop,
        "bottom" => DockHostBottom,
        "outertop" => DockHostOuterTop,
        "outerbottom" => DockHostOuterBottom,
        _ => WorldAdminHost
    };

    private TabControl CreateDockTabs()
    {
        var tabs = new TabControl
        {
            Background = UiTheme.Window,
            BorderThickness = new Thickness(0),
            TabStripPlacement = Dock.Top
        };
        if (TryFindResource("DockTabItem") is Style style) tabs.ItemContainerStyle = style;
        if (TryFindResource("DockTabTemplate") is ControlTemplate template) tabs.Template = template;
        tabs.PreviewMouseLeftButtonDown += WorldAdminTabs_HeaderDown;
        tabs.PreviewMouseMove += WorldAdminTabs_HeaderMove;
        tabs.PreviewMouseRightButtonUp += WorldAdminTabs_HeaderRight;
        return tabs;
    }

    private DockLeaf NewLeaf(string edge)
    {
        int n = ++_dockGen;
        string key = "g" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var leaf = new DockLeaf { Tabs = CreateDockTabs(), Key = key, Edge = edge, Primary = false };
        _dockLeaves[edge + ":" + key] = leaf;
        return leaf;
    }

    private IEnumerable<DockLeaf> Enumerate(DockNode node)
    {
        if (node is DockLeaf leaf)
        {
            yield return leaf;
            yield break;
        }
        if (node is DockSplit split)
        {
            foreach (var child in split.Children)
                foreach (var item in Enumerate(child))
                    yield return item;
        }
    }

    private bool ContainsLeaf(DockNode node, DockLeaf leaf)
    {
        foreach (var item in Enumerate(node))
            if (ReferenceEquals(item, leaf)) return true;
        return false;
    }

    private DockLeaf? FirstOccupied(string edge)
    {
        if (!_dockRoot.TryGetValue(edge, out var root)) return null;
        foreach (var leaf in Enumerate(root))
            if (leaf.Tabs.Items.Count > 0) return leaf;
        return null;
    }

    private bool RegionOccupied(string edge)
    {
        if (_dockRoot.Count == 0)
        {
            return edge switch
            {
                "left" => DockTabsLeft.Items.Count > 0,
                "right" => WorldAdminTabs.Items.Count > 0,
                "top" => DockTabsTop.Items.Count > 0,
                "bottom" => DockTabsBottom.Items.Count > 0,
                _ => false
            };
        }
        return FirstOccupied(edge) != null;
    }

    private DockLeaf? LeafOf(TabControl? tabs)
    {
        if (tabs == null) return null;
        foreach (var edge in DockEdges)
        {
            if (!_dockRoot.TryGetValue(edge, out var root)) continue;
            foreach (var leaf in Enumerate(root))
                if (ReferenceEquals(leaf.Tabs, tabs)) return leaf;
        }
        foreach (var kv in _dockLeaves)
            if (ReferenceEquals(kv.Value.Tabs, tabs)) return kv.Value;
        return null;
    }

    private DockLeaf? FindInTree(string edge, string key)
    {
        if (!_dockRoot.TryGetValue(edge, out var root)) return null;
        foreach (var leaf in Enumerate(root))
            if (string.Equals(leaf.Key, key, StringComparison.OrdinalIgnoreCase)) return leaf;
        return null;
    }

    private TabControl? HostOf(TabItem tab)
    {
        foreach (var edge in DockEdges)
        {
            if (_dockRoot.TryGetValue(edge, out var root))
            {
                foreach (var leaf in Enumerate(root))
                    if (leaf.Tabs.Items.Contains(tab)) return leaf.Tabs;
            }
            if (_dockPrimary.TryGetValue(edge, out var primary) && primary.Tabs.Items.Contains(tab))
                return primary.Tabs;
        }
        foreach (var kv in _dockLeaves)
            if (kv.Value.Tabs.Items.Contains(tab)) return kv.Value.Tabs;
        return null;
    }

    private void MoveTab(TabControl dest, TabItem tab)
    {
        if (dest == null || tab == null) return;
        var src = tab.Parent as ItemsControl ?? HostOf(tab);
        if (ReferenceEquals(src, dest))
        {
            dest.SelectedItem = tab;
            return;
        }
        try
        {
            src?.Items.Remove(tab);
            if (tab.Parent is ItemsControl leftover && !ReferenceEquals(leftover, dest))
                leftover.Items.Remove(tab);
            if (tab.Parent != null)
            {
                Log("MoveTab: tab is still parented, skipped");
                return;
            }
            dest.Items.Add(tab);
            dest.SelectedItem = tab;
        }
        catch (Exception ex)
        {
            Log("MoveTab: " + ex.Message);
        }
    }

    private void UndockTab(TabItem tab)
    {
        var host = HostOf(tab);
        if (host == null) return;
        var leaf = LeafOf(host);
        host.Items.Remove(tab);
        if (leaf == null) return;
        PruneEdge(leaf.Edge);
        RealizeIfNeeded(leaf.Edge);
    }

    private DockSplit Pair(DockNode keep, DockNode neu, bool horiz, bool neuFirst)
    {
        var split = new DockSplit { Horizontal = horiz };
        if (neuFirst) { split.Children.Add(neu); split.Children.Add(keep); }
        else { split.Children.Add(keep); split.Children.Add(neu); }
        return split;
    }

    private void SplitBeside(string edge, DockLeaf onto, DockLeaf neu, string place)
    {
        bool horiz = place == "left" || place == "right";
        bool neuFirst = place == "above" || place == "left";
        var root = _dockRoot[edge];
        if (ReferenceEquals(root, onto))
        {
            _dockRoot[edge] = Pair(onto, neu, horiz, neuFirst);
            return;
        }
        if (!InsertBeside(root, onto, neu, horiz, neuFirst))
            _dockRoot[edge] = Pair(root, neu, horiz, neuFirst);
    }

    private bool InsertBeside(DockNode node, DockLeaf onto, DockLeaf neu, bool horiz, bool neuFirst)
    {
        if (node is not DockSplit split) return false;
        for (int i = 0; i < split.Children.Count; i++)
        {
            if (ReferenceEquals(split.Children[i], onto))
            {
                if (split.Horizontal == horiz)
                    split.Children.Insert(neuFirst ? i : i + 1, neu);
                else
                    split.Children[i] = Pair(onto, neu, horiz, neuFirst);
                return true;
            }
            if (InsertBeside(split.Children[i], onto, neu, horiz, neuFirst)) return true;
        }
        return false;
    }

    private void InsertAtEdge(string edge, DockLeaf neu, string place)
    {
        bool horiz = place == "left" || place == "right";
        bool neuFirst = place == "above" || place == "left";
        var root = _dockRoot[edge];
        if (root is DockSplit split && split.Horizontal == horiz)
        {
            if (neuFirst) split.Children.Insert(0, neu);
            else split.Children.Add(neu);
            return;
        }
        _dockRoot[edge] = Pair(root, neu, horiz, neuFirst);
    }

    private DockNode? PruneNode(DockNode node)
    {
        if (node is DockLeaf leaf)
            return leaf.Tabs.Items.Count == 0 ? null : leaf;
        var split = (DockSplit)node;
        for (int i = split.Children.Count - 1; i >= 0; i--)
        {
            var child = PruneNode(split.Children[i]);
            if (child == null) split.Children.RemoveAt(i);
            else split.Children[i] = child;
        }
        if (split.Children.Count == 0) return null;
        if (split.Children.Count == 1) return split.Children[0];
        return split;
    }

    private void PruneEdge(string edge)
    {
        if (!_dockRoot.TryGetValue(edge, out var root) || !_dockPrimary.TryGetValue(edge, out var primary)) return;
        _dockRoot[edge] = PruneNode(root) ?? primary;
    }

    private void Realize(string edge)
    {
        var host = HostGrid(edge);
        var root = _dockRoot[edge];
        foreach (var leaf in Enumerate(root))
        {
            if (leaf.Tabs.Parent is Panel panel)
                panel.Children.Remove(leaf.Tabs);
        }
        host.Children.Clear();
        host.Children.Add(BuildVisual(root));
    }

    private void RealizeIfNeeded(string edge)
    {
        if (!_dockRoot.TryGetValue(edge, out var root)) return;
        var host = HostGrid(edge);
        if (host.Children.Count == 1 && MatchesDockVisual(root, host.Children[0])) return;
        Realize(edge);
    }

    // Tab changes do not require new grids. Compare the actual visual tree because
    // DockSplit.Children is edited in place. Preserve user-resized star widths.
    private static bool MatchesDockVisual(DockNode node, UIElement element)
    {
        if (node is DockLeaf leaf) return ReferenceEquals(element, leaf.Tabs);
        if (node is not DockSplit split || element is not Grid grid) return false;
        int slots = 2 * split.Children.Count - 1;
        if (grid.Children.Count != slots ||
            grid.ColumnDefinitions.Count != (split.Horizontal ? slots : 0) ||
            grid.RowDefinitions.Count != (split.Horizontal ? 0 : slots)) return false;
        for (int i = 0; i < slots; i++)
        {
            var child = grid.Children[i];
            if ((split.Horizontal ? Grid.GetColumn(child) : Grid.GetRow(child)) != i) return false;
            if ((i & 1) == 0)
            {
                if (!MatchesDockVisual(split.Children[i / 2], child)) return false;
            }
            else if (child is not GridSplitter) return false;
        }
        return true;
    }

    private UIElement BuildVisual(DockNode node)
    {
        if (node is DockLeaf leaf)
        {
            ClearGrid(leaf.Tabs);
            return leaf.Tabs;
        }
        var split = (DockSplit)node;
        var grid = new Grid { Background = UiTheme.Window };
        int n = split.Children.Count;
        for (int i = 0; i < n; i++)
        {
            if (split.Horizontal)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            else
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            if (i + 1 < n)
            {
                if (split.Horizontal)
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                else
                    grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            }
        }
        for (int i = 0; i < n; i++)
        {
            var child = BuildVisual(split.Children[i]);
            ClearGrid(child);
            int slot = i * 2;
            if (split.Horizontal) Grid.SetColumn(child, slot);
            else Grid.SetRow(child, slot);
            grid.Children.Add(child);
            if (i + 1 >= n) continue;
            var splitter = new GridSplitter
            {
                Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3A)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                ShowsPreview = false,
                ResizeDirection = split.Horizontal ? GridResizeDirection.Columns : GridResizeDirection.Rows
            };
            if (split.Horizontal)
            {
                splitter.Width = 6;
                Grid.SetColumn(splitter, slot + 1);
            }
            else
            {
                splitter.Height = 6;
                Grid.SetRow(splitter, slot + 1);
            }
            grid.Children.Add(splitter);
        }
        return grid;
    }

    private static void ClearGrid(UIElement el)
    {
        Grid.SetRow(el, 0);
        Grid.SetColumn(el, 0);
        Grid.SetRowSpan(el, 1);
        Grid.SetColumnSpan(el, 1);
    }
}
