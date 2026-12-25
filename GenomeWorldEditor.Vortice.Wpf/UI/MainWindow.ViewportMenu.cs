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

    private static bool IsViewportLandscape(LoadedScene.Item item)
    {
        // Direct Data Browser imports may have no Terrain flag. A prop in a
        // Landscape directory is still a prop, so check only the leaf name.
        static bool Cell(string? name) =>
            Path.GetFileName(name ?? "").Contains("Landscape_Cell", StringComparison.OrdinalIgnoreCase);
        return item.Terrain || Cell(item.Mesh?.SourceName) || Cell(item.SourceFile) || Cell(item.Name);
    }

    private bool PrepareViewportMenu(FrameworkElement host, bool keyboard)
    {
        if (_dragAxis >= 0) return false;
        var scene = MeshViewport.CurrentScene;
        bool worldProject = _activeTab == "world" && !string.IsNullOrEmpty(_projectDir) && !SectorStamp.IsLibrary(_projectDir);
        if (scene != null && !worldProject)
        {
            foreach (int i in MeshViewport.SelectedIndices())
                if ((uint)i < (uint)scene.Items.Count && IsViewportLandscape(scene.Items[i])) return false;
        }

        int hit = -1;
        if (!keyboard && scene != null && host.ActualWidth >= 2 && host.ActualHeight >= 2)
        {
            // A context hit must not change the last LMB hit used by sector tools.
            bool allow = MeshViewport.AllowTerrainPick;
            bool valid = MeshViewport.PickPointValid;
            var point = MeshViewport.PickPoint;
            try
            {
                MeshViewport.AllowTerrainPick = true;
                hit = MeshViewport.Pick((float)_fpClickPos.X, (float)_fpClickPos.Y,
                    (float)host.ActualWidth, (float)host.ActualHeight, _camera);
            }
            finally
            {
                MeshViewport.AllowTerrainPick = allow;
                if (valid) MeshViewport.NotePickPoint(point);
                else MeshViewport.ClearPickPoint();
            }
            if (!worldProject && (uint)hit < (uint)scene.Items.Count && IsViewportLandscape(scene.Items[hit])) return false;
        }
        _fpClick = FreePointTarget(hit);
        if (_showFpItem != null)
            _showFpItem.Visibility = _fpClick != null ? Visibility.Visible : Visibility.Collapsed;
        return true;
    }

    private void OpenViewportMenu(FrameworkElement host)
    {
        var menu = ViewportHost.ContextMenu;
        if (menu == null || !PrepareViewportMenu(host, keyboard: false)) return;
        _fpClickHost = host;
        menu.PlacementTarget = ViewportHost;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private void InitializeViewportMenu()
    {
        var cm = new ContextMenu();
        var createEntity = new MenuItem { Header = "Create Entity" };
        var dynamic = new MenuItem { Header = "Dynamic" };
        var createNpc = new MenuItem { Header = "Новый NPC..." };
        createNpc.Click += (_, _) =>
        {
            var creator = new NpcCreatorWindow { Owner = this };
            creator.ShowDialog();
        };
        dynamic.Items.Add(createNpc);
        dynamic.Items.Add(new Separator());
        var createDiego = new MenuItem { Header = "Тестовый персонаж: Diego" };
        createDiego.Click += CreateDiego_Click;
        dynamic.Items.Add(createDiego);
        var statik = new MenuItem { Header = "Static", IsEnabled = false, ToolTip = "Static placement is the next step." };
        createEntity.Items.Add(dynamic);
        createEntity.Items.Add(statik);
        cm.Items.Add(createEntity);
        cm.Items.Add(new Separator());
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
        var linkGround = new MenuItem { Header = "Link to ground" };
        linkGround.Click += (_, _) => LinkSelectionToGround();
        var assignSector = new MenuItem { Header = "Assign to sector" };
        assignSector.Click += (_, _) => BeginAssignToSector();
        cm.Items.Add(showFp); cm.Items.Add(linkGround); cm.Items.Add(assignSector); cm.Items.Add(focusSel); cm.Items.Add(focus); cm.Items.Add(reset); cm.Items.Add(status);
        cm.Items.Add(new Separator()); cm.Items.Add(gm); cm.Items.Add(gr); cm.Items.Add(gs);
        ViewportHost.ContextMenu = cm;
        ViewportHost.ContextMenuOpening += (_, e) =>
        {
            // Mouse openings are handled explicitly in Viewport_MouseUp.
            if (e.CursorLeft >= 0 || !PrepareViewportMenu(ViewportHost, keyboard: true))
                e.Handled = true;
        };
    }
}
