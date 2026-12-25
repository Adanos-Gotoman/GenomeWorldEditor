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
    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        bool ctrl = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0;
        bool plain = System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None;
        if (ctrl && key == System.Windows.Input.Key.S && !e.IsRepeat)
        {
            SaveSector_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }
        if (_activeTab == "entity") return;
        if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox) return;
        var focus = System.Windows.Input.Keyboard.FocusedElement as System.Windows.DependencyObject;
        if (ctrl && key == System.Windows.Input.Key.C && !e.IsRepeat)
        {
            if (IsInList(focus, ObjectParamsList))
            {
                CopyObjectParamLines();
                e.Handled = true;
                return;
            }
            if (!IsInList(focus, DataList))
            {
                CopySceneSelection();
                e.Handled = true;
            }
            return;
        }
        if (ctrl && key == System.Windows.Input.Key.V && !e.IsRepeat)
        {
            if (IsInList(focus, ObjectParamsList) || IsInList(focus, DataList)) return;
            PasteSceneClip();
            e.Handled = true;
            return;
        }
        if (plain && key == System.Windows.Input.Key.A && !e.IsRepeat && !_flyMode && _activeTab == "world" && !IsInList(focus, DataList))
        {
            MeshViewport.Select(-1);
            SyncSelectionPanels(-1);
            e.Handled = true;
            return;
        }
        if (key == System.Windows.Input.Key.G && !e.IsRepeat && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None)
        {
            if (_doorEdit)
            {
                e.Handled = true;
                return;
            }
            if (_activeTab == "world")
            {
                SetGizmoWanted(!_worldGizmoWanted);
                e.Handled = true;
            }
            return;
        }
        if (_worldGizmoWanted && _activeTab == "world" && !e.IsRepeat && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None)
        {
            if (key == System.Windows.Input.Key.T)
            {
                GizmoMove_Click(this, e);
                e.Handled = true;
                return;
            }
            if (key == System.Windows.Input.Key.R)
            {
                GizmoRotate_Click(this, e);
                e.Handled = true;
                return;
            }
            // S is also fly-backward. Scale only while the camera is not flying.
            if (key == System.Windows.Input.Key.S && !_flyMode)
            {
                GizmoScale_Click(this, e);
                e.Handled = true;
                return;
            }
        }
        if (key == System.Windows.Input.Key.W && !e.IsRepeat && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Alt) != 0)
        {
            SetFlyMode(!_flyMode);
            e.Handled = true;
            return;
        }
        if (!e.IsRepeat && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None
            && (key == System.Windows.Input.Key.Delete || key == System.Windows.Input.Key.X)
            && _activeTab == "world"
            && !ReferenceEquals(System.Windows.Input.Keyboard.FocusedElement, DataList))
        {
            if (IsInList(System.Windows.Input.Keyboard.FocusedElement as System.Windows.DependencyObject, SectorDataList)
                && TryDeleteSelectedSectorEntity())
            {
                e.Handled = true;
                return;
            }
            DeleteSelected();
            e.Handled = true;
            return;
        }
        if (e.Key == System.Windows.Input.Key.Z && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0)
                RedoScene();
            else
                UndoScene();
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.Y && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            RedoScene();
            e.Handled = true;
        }
    }

    private void RegisterInputHandlers()
    {
        this.KeyDown += (_, e) => {
            if (_activeTab == "entity") return;
            if (e.Key == System.Windows.Input.Key.F && !_flyMode) MeshViewport.FocusSelected(_camera);
            float step = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0 ? 10f : 1f;
            var nudge = System.Numerics.Vector3.Zero;
            if (e.Key == System.Windows.Input.Key.Left) nudge.X -= step;
            if (e.Key == System.Windows.Input.Key.Right) nudge.X += step;
            if (e.Key == System.Windows.Input.Key.Up) nudge.Z -= step;
            if (e.Key == System.Windows.Input.Key.Down) nudge.Z += step;
            if (e.Key == System.Windows.Input.Key.PageUp) nudge.Y += step;
            if (e.Key == System.Windows.Input.Key.PageDown) nudge.Y -= step;
            if (nudge != System.Numerics.Vector3.Zero)
            {
                MeshViewport.MoveSelected(nudge);
                NudgeActorFamily(nudge);
                CarrySelection();
            }
        };

        void HookHost(System.Windows.FrameworkElement host)
        {
            host.MouseWheel += Viewport_MouseWheel;
            host.MouseDown += Viewport_MouseDown;
            host.MouseUp += Viewport_MouseUp;
            host.MouseMove += Viewport_MouseMove;
            host.LostMouseCapture += (_, _) =>
            {
                if (ReferenceEquals(host, _gizmoCapture)) FinishGizmoDrag();
            };
            if (host is GenomeWorldEditor.Dx11.Wpf.Interop.WpfSwapChainHost swap)
                swap.WheelDelta += ApplyViewportWheel;
        }
        HookHost(ViewportHost);
        HookHost(ViewportHostAnim);
        HookHost(ViewportHostViewer);
        try
        {
            FlySpeedSlider.PreviewMouseWheel += (_, ev) =>
            {
                ApplyFlySpeed(ev.Delta);
                ev.Handled = true;
            };
        }
        catch { }
        this.SourceInitialized += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            var src = System.Windows.Interop.HwndSource.FromHwnd(hwnd);
            src?.AddHook(FlyWheelHook);
        };
        // also window-level previews (HwndHost can swallow events)
        this.PreviewMouseWheel += (s, e) =>
        {
            if (IsMenuSource(e)) return;
            if (_flyMode || IsOverViewport(e)) Viewport_MouseWheel(ActiveViewportHostElement, e);
        };
        this.PreviewMouseDown += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseDown(ActiveViewportHostElement, e); } };
        this.PreviewMouseUp += (s, e) => { if (!IsMenuSource(e) && (_lmbDown || IsOverViewport(e))) Viewport_MouseUp(ActiveViewportHostElement, e); };
        this.PreviewMouseMove += (s, e) => { if (!IsMenuSource(e) && (_lmbDown || IsOverViewport(e))) Viewport_MouseMove(ActiveViewportHostElement, e); };
        this.PreviewKeyDown += Window_PreviewKeyDown;
        try { DataFilterBox.KeyDown += (s,e) => { if (e.Key == System.Windows.Input.Key.Enter) { DataBrowserRefresh_Click(s,e); e.Handled = true; } }; } catch { }
        Deactivated += (_, _) => { FinishGizmoDrag(); if (_flyMode) SetFlyMode(false); };
    }
}
