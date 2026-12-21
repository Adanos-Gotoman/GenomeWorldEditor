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
    private bool _flyMode;
    private bool _flyIgnoreHeldW;
    private int _flyWarmup;
    private DateTime _flyTick = DateTime.UtcNow;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetCursorPos(out WinPoint pt);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct WinPoint { public int X; public int Y; }

    private void SetFlyMode(bool on)
    {
        _flyMode = on;
        _flyYawPending = 0f;
        _flyPitchPending = 0f;
        _orbitYawPending = 0f;
        _orbitPitchPending = 0f;
        _panPendingX = 0f;
        _panPendingY = 0f;
        _orbiting = false;
        _flyIgnoreHeldW = on && System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.W);
        System.Windows.Input.Mouse.OverrideCursor = on ? System.Windows.Input.Cursors.None : null;
        if (on)
        {
            try { ActiveViewportHostElement.Focus(); } catch { }
            _flyWarmup = 3;
            _flyTick = DateTime.UtcNow;
            CenterFlyCursor();
        }
        else
        {
            // Orbit after fly used the world-scale arm, so a middle-drag swung like a zoom.
            // Keep the same eye and shorten the arm so the picture does not jump.
            var eye = _camera.GetEye();
            if (_camera.Distance > 2500f) _camera.Distance = 2500f;
            _camera.AnchorEye(eye);
        }
        Log(on ? "Fly camera: on (WASD, mouse look). Alt+W turns it off. Shift is faster. Wheel changes speed." : "Fly camera: off.");
    }

    private float _flyYawPending;
    private float _flyPitchPending;
    private float _flyDt = 0.016f;

    private void CenterFlyCursor()
    {
        try
        {
            var host = ActiveViewportHostElement;
            double cx = host.ActualWidth * 0.5;
            double cy = host.ActualHeight * 0.5;
            if (cx < 1 || cy < 1) return;
            var screen = host.PointToScreen(new System.Windows.Point(cx, cy));
            SetCursorPos((int)Math.Round(screen.X), (int)Math.Round(screen.Y));
        }
        catch { }
    }

    private void PollFlyLook()
    {
        var host = ActiveViewportHostElement;
        double cx = host.ActualWidth * 0.5;
        double cy = host.ActualHeight * 0.5;
        if (cx < 1 || cy < 1) return;
        var screen = host.PointToScreen(new System.Windows.Point(cx, cy));
        if (!GetCursorPos(out var pt)) return;
        float dx = pt.X - (float)screen.X;
        float dy = pt.Y - (float)screen.Y;
        SetCursorPos((int)Math.Round(screen.X), (int)Math.Round(screen.Y));
        if (_flyWarmup > 0)
        {
            _flyWarmup--;
            return;
        }
        float len2 = dx * dx + dy * dy;
        if (len2 < 0.25f || len2 > 140f * 140f) return;
        _flyYawPending += -dx * 0.01f;
        _flyPitchPending += dy * 0.01f;
    }

    private void TickFlyCamera()
    {
        PollFlyLook();
        var now = DateTime.UtcNow;
        float raw = (float)(now - _flyTick).TotalSeconds;
        _flyTick = now;
        if (raw < 0.001f) raw = 0.001f;
        if (raw > 0.05f) raw = 0.05f;
        _flyDt += (raw - _flyDt) * 0.35f;
        if (_flyDt < 0.008f) _flyDt = 0.008f;
        if (_flyDt > 0.04f) _flyDt = 0.04f;
        float dt = _flyDt;
        if (_flyYawPending != 0f || _flyPitchPending != 0f)
        {
            _camera.LookFromEye(_flyYawPending, _flyPitchPending);
            _flyYawPending = 0f;
            _flyPitchPending = 0f;
        }
        if (_flyIgnoreHeldW && !System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.W))
            _flyIgnoreHeldW = false;
        if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox) return;
        var keys = System.Windows.Input.Keyboard.Modifiers;
        bool shift = (keys & System.Windows.Input.ModifierKeys.Shift) != 0;
        float forward = 0f, strafe = 0f;
        if (!_flyIgnoreHeldW && System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.W)) forward += 1f;
        if (System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.S)) forward -= 1f;
        if (System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.D)) strafe += 1f;
        if (System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.A)) strafe -= 1f;
        if (forward == 0f && strafe == 0f) return;
        float speed = 8000f;
        try { if (FlySpeedSlider != null) speed = MathF.Max(100f, (float)FlySpeedSlider.Value); } catch { }
        if (shift) speed *= 4f;
        _camera.MoveFly(forward, strafe, dt, speed);
    }

    private void ApplyOrbitCamera()
    {
        if (_orbitYawPending != 0f || _orbitPitchPending != 0f)
        {
            _camera.Orbit(_orbitYawPending, _orbitPitchPending);
            _orbitYawPending = 0f;
            _orbitPitchPending = 0f;
        }
        if (_panPendingX != 0f || _panPendingY != 0f)
        {
            _camera.Pan(_panPendingX, _panPendingY);
            _panPendingX = 0f;
            _panPendingY = 0f;
        }
    }

    private void ResetView_Click(object sender, RoutedEventArgs e)
    {
        Log("Reset view");
        var scene = MeshViewport.CurrentScene;
        if (scene != null)
        {
            FrameScene(scene, keepUserZoom: false);
        }
        else
        {
            _camera.Target = System.Numerics.Vector3.Zero;
            _camera.Distance = 25f;
        }
        _camera.Yaw = 0.6f;
        _camera.Pitch = 0.4f;
        Log($"  camera: target={_camera.Target} dist={_camera.Distance:0.##}");
    }
}
