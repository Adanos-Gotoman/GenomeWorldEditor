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
    private bool _viewportMenuOpened;
    private MenuItem? _showFpItem;
    private System.Windows.FrameworkElement? _fpClickHost;
    private System.Windows.Point _fpClickPos;
    private LoadedScene.Item? _fpClick;

    private void OpenViewportMenu(FrameworkElement host)
    {
        var menu = ViewportHost.ContextMenu;
        if (menu == null) return;
        _fpClickHost = host;
        _fpClick = FreePointTarget();
        if (_showFpItem != null)
            _showFpItem.Visibility = _fpClick != null ? Visibility.Visible : Visibility.Collapsed;
        menu.PlacementTarget = ViewportHost;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private void InitializeViewportMenu()
    {
        var cm = new ContextMenu();
        var showFp = new MenuItem { Header = "Show FP", Visibility = Visibility.Collapsed };
        showFp.Click += (_, _) => ShowActorFreePoint();
        _showFpItem = showFp;
        var focusSel = new MenuItem { Header = "Focus Selected" };
        focusSel.Click += (_, _) => MeshViewport.FocusSelected(_camera);
        var focus = new MenuItem { Header = "Focus / Reset Camera" };
        focus.Click += (_, _) => { _camera.Target = System.Numerics.Vector3.Zero; _camera.Distance = 25f; _camera.Yaw = 0.6f; _camera.Pitch = 0.4f; };
        var reset = new MenuItem { Header = "Reset Camera Distance" };
        reset.Click += (_, _) => { _camera.Distance = 25f; };
        var status = new MenuItem { Header = "Viewport Status" };
        status.Click += (_, _) => MessageBox.Show(this, $"Target={_camera.Target}\nDistance={_camera.Distance}\nYaw={_camera.Yaw}\nPitch={_camera.Pitch}", "Viewport");
        var gm = new MenuItem { Header = "Gizmo: Move" }; gm.Click += (_,_) => { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Move; MarkGizmoMode(); Log("Gizmo mode: Move"); };
        var gr = new MenuItem { Header = "Gizmo: Rotate" }; gr.Click += (_,_) => { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Rotate; MarkGizmoMode(); Log("Gizmo mode: Rotate"); };
        var gs = new MenuItem { Header = "Gizmo: Scale" }; gs.Click += (_,_) => { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Scale; MarkGizmoMode(); Log("Gizmo mode: Scale"); };
        var importLandscapeSectors = new MenuItem { Header = "Import sector data" };
        importLandscapeSectors.Click += (_, _) => {
            var sc = MeshViewport.CurrentScene;
            if (sc == null || sc.SelectedIndex < 0 || sc.SelectedIndex >= sc.Items.Count) { Log("No landscape selected."); return; }
            var it = sc.Items[sc.SelectedIndex];
            string nm = ((it.Name ?? "") + " " + (it.SourceFile ?? "")).ToLowerInvariant();
            if (nm.Contains("landscape") || nm.Contains("levelmesh") || nm.Contains("terrain"))
                ImportSectorsForLandscape(it, replaceExisting: true);
            else
                Log("Selected object is not recognized as landscape. Use Proxy Level data tab.");
        };
        var linkGround = new MenuItem { Header = "Link to ground" };
        linkGround.Click += (_, _) => LinkSelectionToGround();
        var assignSector = new MenuItem { Header = "Assign to sector" };
        assignSector.Click += (_, _) => BeginAssignToSector();
        cm.Items.Add(showFp); cm.Items.Add(linkGround); cm.Items.Add(assignSector); cm.Items.Add(focusSel); cm.Items.Add(focus); cm.Items.Add(reset); cm.Items.Add(status);
        cm.Items.Add(new Separator()); cm.Items.Add(gm); cm.Items.Add(gr); cm.Items.Add(gs);
        cm.Items.Add(new Separator()); cm.Items.Add(importLandscapeSectors);
        ViewportHost.ContextMenu = cm;
        ViewportHost.ContextMenuOpening += (_, _) =>
        {
            _fpClick = FreePointTarget();
            if (_showFpItem != null)
                _showFpItem.Visibility = _fpClick != null ? Visibility.Visible : Visibility.Collapsed;
        };
    }
}
