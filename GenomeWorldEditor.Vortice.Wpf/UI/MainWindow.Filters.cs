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
    private bool _syncingFilters;
    private int _filterHave;

    private void SyncFilterChecks()
    {
        _syncingFilters = true;
        try { SyncFilterHost(FilterHostWorld); }
        finally { _syncingFilters = false; }
    }

    private static int FilterKindBit(LoadedScene.StreamKind kind) => kind switch
    {
        LoadedScene.StreamKind.Actor => 1,
        LoadedScene.StreamKind.Node => 2,
        LoadedScene.StreamKind.Entity => 4,
        LoadedScene.StreamKind.Tree => 8,
        LoadedScene.StreamKind.Grass => 16,
        _ => 0
    };

    private static int FilterTagBit(string tag) => tag switch
    {
        "actor" => 1,
        "node" => 2,
        "entity" => 4,
        "tree" => 8,
        "grass" => 16,
        _ => 0
    };

    private static string FilterTipOn(string tag) => tag switch
    {
        "actor" => "Bodies and heads",
        "node" => "Static meshes (.node)",
        "entity" => "Dynamic objects except bodies and heads",
        "tree" => "Trees (.spt)",
        "grass" => "Grass and other vegetation from the vegetation node",
        _ => ""
    };

    private static string FilterTipOff(string tag) => tag switch
    {
        "actor" => "Bodies and heads — none in the scene",
        "node" => "Static meshes — none in the scene",
        "entity" => "Dynamic objects — none in the scene",
        "tree" => "Trees — none in the scene",
        "grass" => "Grass — none in the scene",
        _ => ""
    };

    private void ApplyHideAllEye(System.Windows.Controls.Primitives.ToggleButton tb)
    {
        bool any = _filterHave != 0;
        bool allHidden = !MeshViewport.ShowActors && !MeshViewport.ShowNodes
            && !MeshViewport.ShowEntities && !MeshViewport.ShowTrees && !MeshViewport.ShowGrass;
        bool open = any && allHidden;
        tb.IsEnabled = any;
        tb.Opacity = any ? 1.0 : 0.4;
        tb.ToolTip = open ? "Show all entities" : "Hide all entities";
        if (tb.IsChecked != open) tb.IsChecked = open;
        if (tb.Content is not System.Windows.Controls.Grid grid) return;
        foreach (var child in grid.Children)
        {
            if (child is not System.Windows.FrameworkElement fe) continue;
            string eye = fe.Tag as string ?? "";
            if (eye == "eye-open") fe.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            else if (eye == "eye-closed") fe.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void SyncFilterHost(System.Windows.DependencyObject root)
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root) > i ? System.Windows.Media.VisualTreeHelper.GetChild(root, i) : null;
            if (child == null) continue;
            if (child is System.Windows.Controls.Primitives.ToggleButton tb)
            {
                if ((tb.Tag as string) == "hideall")
                {
                    ApplyHideAllEye(tb);
                    SyncFilterHost(child);
                    continue;
                }
                bool? on = (tb.Tag as string) switch
                {
                    "actor" => MeshViewport.ShowActors,
                    "node" => MeshViewport.ShowNodes,
                    "entity" => MeshViewport.ShowEntities,
                    "tree" => MeshViewport.ShowTrees,
                    "grass" => MeshViewport.ShowGrass,
                    _ => null
                };
                string tag = tb.Tag as string ?? "";
                int bit = FilterTagBit(tag);
                if (bit != 0)
                {
                    bool present = (_filterHave & bit) != 0;
                    tb.IsEnabled = present;
                    tb.Opacity = present ? 1.0 : 0.4;
                    tb.ToolTip = present ? FilterTipOn(tag) : FilterTipOff(tag);
                    if (on.HasValue)
                    {
                        bool show = present && on.Value;
                        if (tb.IsChecked != show) tb.IsChecked = show;
                    }
                }
                else if (on.HasValue && tb.IsChecked != on) tb.IsChecked = on;
            }
            SyncFilterHost(child);
        }
    }
}
