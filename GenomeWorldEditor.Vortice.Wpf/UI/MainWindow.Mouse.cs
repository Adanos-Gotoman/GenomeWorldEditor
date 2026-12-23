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
    private System.Windows.FrameworkElement ActiveViewportHostElement => _activeTab == "anim" ? (System.Windows.FrameworkElement)ViewportHostAnim : _activeTab == "viewer" ? (System.Windows.FrameworkElement)ViewportHostViewer : (System.Windows.FrameworkElement)ViewportHost;

    private bool IsOverViewport(System.Windows.Input.MouseEventArgs e)
    {
        try
        {
            if (_activeTab == "entity") return false;
            var host = ActiveViewportHostElement;
            var pos = e.GetPosition(host);
            return pos.X >= 0 && pos.Y >= 0 && pos.X <= host.ActualWidth && pos.Y <= host.ActualHeight;
        }
        catch { return false; }
    }

    private static bool IsMenuSource(System.Windows.RoutedEventArgs e)
    {
        DependencyObject? obj = e.OriginalSource as DependencyObject;
        int guard = 0;
        while (obj != null && guard++ < 48)
        {
            if (obj is System.Windows.Controls.Primitives.MenuBase || obj is System.Windows.Controls.MenuItem) return true;
            obj = ParentOf(obj);
        }
        return false;
    }

    private bool _orbiting;
    private System.Windows.Point _orbitLast;
    private float _orbitYawPending;
    private float _orbitPitchPending;
    private float _panPendingX;
    private float _panPendingY;

    private System.Windows.Point _mouseDownPos;
    private bool _lmbDown;
    private bool _dragged;
    private int _dragAxis = -1;
    private bool _marquee;
    private System.Windows.Point _marqueeStart;

    private FrameworkElement? _gizmoCapture;

    // MouseUp, capture loss and shortcuts can all end the same gesture.
    // Disarm before releasing capture because LostMouseCapture is synchronous.
    private bool FinishGizmoDrag()
    {
        if (!_lmbDown || _dragAxis < 0) return false;
        _lmbDown = false;
        _dragAxis = -1;
        _dragged = false;
        MeshViewport.ActiveGizmoAxis = -1;
        var host = _gizmoCapture;
        _gizmoCapture = null;
        try
        {
            PushDragUndo(); // Compares actual transforms, including click-without-motion.
        }
        finally
        {
            _dragGroup = null;
            _dragBeforeM = null;
            _dragBeforeC = null;
            _partFollow = null;
            _partBeforeM = null;
            _partBeforeC = null;
            if (host != null && host.IsMouseCaptured) host.ReleaseMouseCapture();
        }
        return true;
    }

    private void Viewport_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton == System.Windows.Input.MouseButton.Right && FinishGizmoDrag())
        {
            _viewportMenuOpened = true;
            e.Handled = true;
            return;
        }
        try { ViewportHost.Focus(); } catch { }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Middle && !_flyMode)
        {
            if (!_orbiting)
            {
                _orbiting = true;
                _orbitLast = e.GetPosition((IInputElement)sender);
                ((System.Windows.UIElement)sender).CaptureMouse();
            }
            e.Handled = true;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
        {
            // Fly look owns the mouse. A left click must not pick or drag the scene.
            if (_flyMode)
            {
                _lmbDown = false;
                _marquee = false;
                _dragAxis = -1;
                MeshViewport.ActiveGizmoAxis = -1;
                e.Handled = true;
                return;
            }
            // Disable object selection in Animation Admin.
            if (_activeTab == "anim" || _activeTab == "viewer")
            {
                _lmbDown = false;
                e.Handled = true;
                return;
            }

            _lmbDown = true;
            _dragged = false;
            _dragAxis = -1;
            _marquee = false;
            _mouseDownPos = e.GetPosition((IInputElement)sender);
            var mods = System.Windows.Input.Keyboard.Modifiers;
            bool shift = (mods & System.Windows.Input.ModifierKeys.Shift) != 0;

            if (_doorEdit && sender is FrameworkElement doorVp)
            {
                var p = e.GetPosition(doorVp);
                _doorFace = MeshViewport.PickDoorFace((float)p.X, (float)p.Y, (float)doorVp.ActualWidth, (float)doorVp.ActualHeight, _camera);
                MeshViewport.ActiveDoorFace = _doorFace;
                _dragAxis = -1;
                MeshViewport.ActiveGizmoAxis = -1;
            }
            else if (!shift && sender is FrameworkElement vp)
            {
                var p = e.GetPosition(vp);
                _dragAxis = MeshViewport.ShowGizmo ? MeshViewport.PickGizmoAxis((float)p.X, (float)p.Y, (float)vp.ActualWidth, (float)vp.ActualHeight, _camera) : -1;
                MeshViewport.ActiveGizmoAxis = _dragAxis;
                if (_dragAxis >= 0)
                {
                    SnapshotDragGroup();
                    if (vp.CaptureMouse()) _gizmoCapture = vp;
                    // The window preview and host share this handler.
                    e.Handled = true;
                }
            }
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Right)
        {
            _fpClickHost = sender as System.Windows.FrameworkElement;
            if (_fpClickHost != null) _fpClickPos = e.GetPosition(_fpClickHost);
            _viewportMenuOpened = false;
            e.Handled = true;
        }
    }
    private void Viewport_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton == System.Windows.Input.MouseButton.Middle)
        {
            _orbiting = false;
            try { ((System.Windows.UIElement)sender).ReleaseMouseCapture(); } catch { }
            e.Handled = true;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Right)
        {
            if (FinishGizmoDrag()) _viewportMenuOpened = true;
            if (!_viewportMenuOpened && sender is FrameworkElement host)
            {
                _viewportMenuOpened = true;
                OpenViewportMenu(host);
            }
            e.Handled = true;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left && _flyMode)
        {
            _lmbDown = false;
            _marquee = false;
            _dragAxis = -1;
            MeshViewport.ActiveGizmoAxis = -1;
            HideMarquee();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left && _lmbDown)
        {
            if (FinishGizmoDrag())
            {
                e.Handled = true;
                return;
            }
            _lmbDown = false;
            if (_doorEdit)
            {
                _doorFace = -1;
                MeshViewport.ActiveDoorFace = -1;
                _dragAxis = -1;
                MeshViewport.ActiveGizmoAxis = -1;
                _marquee = false;
                HideMarquee();
                e.Handled = true;
                return;
            }
            var p = e.GetPosition((IInputElement)sender);
            bool wasMarquee = _marquee;
            if (wasMarquee && sender is FrameworkElement vpBox)
            {
                var end = e.GetPosition(vpBox);
                HideMarquee();
                try { ((System.Windows.UIElement)sender).ReleaseMouseCapture(); } catch { }
                double mw = Math.Abs(end.X - _marqueeStart.X);
                double mh = Math.Abs(end.Y - _marqueeStart.Y);
                if (mw >= 3 || mh >= 3)
                {
                    SyncProxyPick();
                    var hits = MeshViewport.PickRect((float)_marqueeStart.X, (float)_marqueeStart.Y, (float)end.X, (float)end.Y, (float)vpBox.ActualWidth, (float)vpBox.ActualHeight, _camera);
                    MeshViewport.SelectSet(hits);
                    SyncSelectionPanels(MeshViewport.CurrentScene?.SelectedIndex ?? -1);
                    RefreshSelectedGroups();
                    Log(hits.Length == 0 ? "Marquee: nothing" : $"Marquee: {hits.Length}");
                }
                _marquee = false;
                _dragAxis = -1;
                MeshViewport.ActiveGizmoAxis = -1;
                e.Handled = true;
                return;
            }
            _dragAxis = -1;
            MeshViewport.ActiveGizmoAxis = -1;
            _marquee = false;
            HideMarquee();
            if (!_dragged && Math.Abs(p.X - _mouseDownPos.X) < 3 && Math.Abs(p.Y - _mouseDownPos.Y) < 3)
            {
                var mods = System.Windows.Input.Keyboard.Modifiers;
                bool shift = (mods & System.Windows.Input.ModifierKeys.Shift) != 0;
                if (shift) TogglePick(sender as FrameworkElement, p);
                else TryPick(sender as FrameworkElement, p);
            }
        }
    }

    private void Viewport_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_doorEdit && _lmbDown && _doorFace >= 0 && e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
        {
            DragDoorFace(sender, e);
            e.Handled = true;
            return;
        }
        if (_flyMode)
        {
            e.Handled = true;
            return;
        }
        if (_orbiting && e.MiddleButton == System.Windows.Input.MouseButtonState.Pressed)
        {
            var p = e.GetPosition((IInputElement)sender);
            float dx = (float)(p.X - _orbitLast.X);
            float dy = (float)(p.Y - _orbitLast.Y);
            if (dx * dx + dy * dy >= 0.25f)
            {
                _orbitLast = p;
                bool pan = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0;
                if (pan)
                {
                    _panPendingX += dx;
                    _panPendingY += dy;
                }
                else
                {
                    _orbitYawPending += -dx * 0.01f;
                    _orbitPitchPending += dy * 0.01f;
                }
            }
            e.Handled = true;
            return;
        }
        if (_lmbDown && _marquee && e.LeftButton == System.Windows.Input.MouseButtonState.Pressed && sender is FrameworkElement marqueeHost)
        {
            ShowMarquee(marqueeHost, _marqueeStart, e.GetPosition(marqueeHost));
            e.Handled = true;
            return;
        }
        if (!_doorEdit && _lmbDown && !_marquee && _dragAxis < 0 && e.LeftButton == System.Windows.Input.MouseButtonState.Pressed && sender is FrameworkElement dragHost)
        {
            bool shift = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0;
            if (!shift)
            {
                var mp = e.GetPosition(dragHost);
                if (Math.Abs(mp.X - _mouseDownPos.X) >= 3 || Math.Abs(mp.Y - _mouseDownPos.Y) >= 3)
                {
                    _marquee = true;
                    _marqueeStart = _mouseDownPos;
                    _dragged = true;
                    ShowMarquee(dragHost, _marqueeStart, mp);
                    MeshViewport.ActiveGizmoAxis = -1;
                    try { ((System.Windows.UIElement)sender).CaptureMouse(); } catch { }
                    e.Handled = true;
                    return;
                }
            }
        }
        // LMB drag on a gizmo axis. A drag that misses the axis is the marquee above.
        if (_lmbDown && _dragAxis >= 0 && e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
        {
            var scene = MeshViewport.CurrentScene;
            if (scene != null && scene.SelectedIndex >= 0)
            {
                var p = e.GetPosition((IInputElement)sender);
                var dx = (float)(p.X - _mouseDownPos.X);
                var dy = (float)(p.Y - _mouseDownPos.Y);
                if (Math.Abs(dx) > 2 || Math.Abs(dy) > 2)
                {
                    if (!_dragged)
                    {
                        // start drag without jumping: reset anchor to current position
                        _dragged = true;
                        _mouseDownPos = p;
                        return;
                    }
                    _dragged = true;
                    _mouseDownPos = p;
                    var anchor = MeshViewport.SelectionAnchor();
                    float eyeDist = MeshViewport.DragEyeDistance(_camera);
                    float s = eyeDist * 0.002f;
                    if (_dragAxis >= 0)
                    {
                        var axis = MeshViewport.AxisVector(_dragAxis);
                        if (sender is FrameworkElement vp2)
                        {
                            var p0 = MeshViewport.ProjectWorld(anchor, (float)vp2.ActualWidth, (float)vp2.ActualHeight, _camera);
                            var p1 = MeshViewport.ProjectWorld(anchor + axis, (float)vp2.ActualWidth, (float)vp2.ActualHeight, _camera);
                            if (p0 != null && p1 != null)
                            {
                                var scr = p1.Value - p0.Value;
                                if (scr.LengthSquared() > 0.0001f)
                                {
                                    scr = System.Numerics.Vector2.Normalize(scr);
                                    float amount = (dx * scr.X + dy * scr.Y) * s;
                                    float screenAmount = dx * scr.X + dy * scr.Y;
                                    switch (MeshViewport.GizmoMode)
                                    {
                                        case MeshViewport.GizmoModeKind.Move:
                                            {
                                                var delta = axis * amount;
                                                MeshViewport.MoveSelected(delta);
                                                ApplyDragParts(System.Numerics.Matrix4x4.CreateTranslation(delta));
                                            }
                                            break;
                                        case MeshViewport.GizmoModeKind.Rotate:
                                            {
                                                // screen-relative rotation: drag follows mouse direction on screen.
                                                var tangent = new System.Numerics.Vector2(-scr.Y, scr.X);
                                                float rotAmount = dx * tangent.X + dy * tangent.Y;
                                                float anchorDist = System.Numerics.Vector3.Distance(_camera.GetEye(), anchor);
                                                if (anchorDist > eyeDist * 1.5f && anchorDist > 1f) rotAmount *= eyeDist / anchorDist;
                                                float radians = rotAmount * 0.01f;
                                                MeshViewport.RotateSelected(_dragAxis, radians);
                                                var rot = _dragAxis switch
                                                {
                                                    0 => System.Numerics.Matrix4x4.CreateRotationX(radians),
                                                    1 => System.Numerics.Matrix4x4.CreateRotationY(radians),
                                                    2 => System.Numerics.Matrix4x4.CreateRotationZ(radians),
                                                    _ => System.Numerics.Matrix4x4.Identity
                                                };
                                                ApplyDragParts(System.Numerics.Matrix4x4.CreateTranslation(-anchor) * rot * System.Numerics.Matrix4x4.CreateTranslation(anchor));
                                            }
                                            break;
                                        case MeshViewport.GizmoModeKind.Scale:
                                            {
                                                float factor = 1.0f + screenAmount * 0.01f;
                                                if (factor < 0.1f) factor = 0.1f;
                                                if (factor > 10f) factor = 10f;
                                                MeshViewport.ScaleSelected(_dragAxis, factor);
                                                var scale = _dragAxis switch
                                                {
                                                    0 => new System.Numerics.Vector3(factor, 1, 1),
                                                    1 => new System.Numerics.Vector3(1, factor, 1),
                                                    2 => new System.Numerics.Vector3(1, 1, factor),
                                                    _ => new System.Numerics.Vector3(factor, factor, factor)
                                                };
                                                ApplyDragParts(System.Numerics.Matrix4x4.CreateTranslation(-anchor) * System.Numerics.Matrix4x4.CreateScale(scale) * System.Numerics.Matrix4x4.CreateTranslation(anchor));
                                            }
                                            break;
                                    }
                                }
                            }
                        }
                    }
                    // no free-move on LMB (only gizmo axis)
                }
            }
        }
    }
    private int _wheelTick;
    private int _wheelLast;

    private void Viewport_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if (e.Handled) return;
        ApplyViewportWheel(e.Delta);
        e.Handled = true;
    }

    private void ApplyViewportWheel(int delta)
    {
        if (delta == 0) return;
        int now = Environment.TickCount;
        if (delta == _wheelLast && unchecked(now - _wheelTick) < 8) return;
        _wheelTick = now;
        _wheelLast = delta;
        if (_flyMode)
        {
            ApplyFlySpeed(delta);
            return;
        }
        _camera.Zoom(delta);
    }

    private void ApplyFlySpeed(int delta)
    {
        if (delta == 0 || FlySpeedSlider == null) return;
        try
        {
            double notches = delta / 120.0;
            double v = FlySpeedSlider.Value * Math.Pow(1.12, notches);
            if (v < FlySpeedSlider.Minimum) v = FlySpeedSlider.Minimum;
            if (v > FlySpeedSlider.Maximum) v = FlySpeedSlider.Maximum;
            FlySpeedSlider.Value = v;
        }
        catch { }
    }

    private IntPtr FlyWheelHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0x020A || !_flyMode) return IntPtr.Zero;
        int delta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
        if (delta == 0) return IntPtr.Zero;
        ApplyViewportWheel(delta);
        handled = true;
        return IntPtr.Zero;
    }
}
