using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.Rendering;
using Microsoft.Win32;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow : Window
{
    private readonly IDrawTarget drawTarget;
    private readonly IRenderer renderer;
    private readonly CameraSettings _camera;
    private readonly DispatcherTimer frameTimer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
    private XmotData? _currentMotion;
    private float _animTime;
    private bool _animPlaying;
    private DateTime _animLastTick = DateTime.UtcNow;
    private System.Numerics.Matrix4x4 _animBaseTransform = System.Numerics.Matrix4x4.Identity;
    private int _animItemIndex = -1;
    // skeletal animation (ported from Android)
    private XactActor? _currentActor;
    private System.Numerics.Matrix4x4[] _restGlobals = Array.Empty<System.Numerics.Matrix4x4>();
    private System.Numerics.Matrix4x4[] _invBind = Array.Empty<System.Numerics.Matrix4x4>();
    private VertexPositionNormalTexture[][] _bindPoseVerts = Array.Empty<VertexPositionNormalTexture[]>(); // per submesh
    private int[][] _submeshVertToOrg = Array.Empty<int[]>(); // per submesh: vertex index -> original org vertex index
    private bool initialized;
    private readonly PakStore _paks = new();
    private readonly WpfResourceResolver _resolver = new();
    private readonly string _logFile = ResolveLogFilePath();
    private string? _dataCurrentDir;
    private readonly System.Collections.Generic.Stack<(int index, System.Numerics.Matrix4x4 before, System.Numerics.Matrix4x4 after, System.Numerics.Vector3 centerBefore, System.Numerics.Vector3 centerAfter)> _undo = new();
    private readonly System.Collections.Generic.Stack<(int index, System.Numerics.Matrix4x4 before, System.Numerics.Matrix4x4 after, System.Numerics.Vector3 centerBefore, System.Numerics.Vector3 centerAfter)> _redo = new();
    private System.Numerics.Matrix4x4 _dragStartTransform = System.Numerics.Matrix4x4.Identity;
    private System.Numerics.Vector3 _dragStartCenter;
    private int _dragItemIndex = -1;
    private bool _dragChanged = false;
    private string SettingsFilePath => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gwe_settings.txt");

    private void LoadSettings()
    {
        try
        {
            string[] candidates = new[]
            {
                SettingsFilePath,
                System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_logFile) ?? AppDomain.CurrentDomain.BaseDirectory, "gwe_settings.txt"),
                System.IO.Path.Combine(Environment.CurrentDirectory, "gwe_settings.txt"),
            };
            string? found = candidates.FirstOrDefault(System.IO.File.Exists);
            if (found == null) return;
            foreach (var line in System.IO.File.ReadAllLines(found))
            {
                if (line.StartsWith("root=", StringComparison.OrdinalIgnoreCase))
                {
                    var p = line.Substring(5).Trim();
                    if (Directory.Exists(p)) _resolver.AddRoot(p);
                }
            }
            Log($"Settings loaded: {found} roots={_resolver.Roots.Count}");
        }
        catch { }
    }

    private void SaveSettings()
    {
        try
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var r in _resolver.Roots.Distinct(StringComparer.OrdinalIgnoreCase))
                lines.Add("root=" + r);
            System.IO.File.WriteAllLines(SettingsFilePath, lines);
        }
        catch { }
    }

    private static string ResolveLogFilePath()
    {
        // prefer repo root (so user can push log to git), fallback to exe dir
        try
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(System.IO.Path.Combine(dir, "GenomeWorldEditor.Vortice.sln")) ||
                    Directory.Exists(System.IO.Path.Combine(dir, ".git")))
                    return System.IO.Path.Combine(dir, "gwe_runtime.log");
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
        }
        catch { }
        return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gwe_runtime.log");
    }

    private bool IsOverViewport(System.Windows.Input.MouseEventArgs e)
    {
        try
        {
            var pos = e.GetPosition(ViewportHost);
            return pos.X >= 0 && pos.Y >= 0 && pos.X <= ViewportHost.ActualWidth && pos.Y <= ViewportHost.ActualHeight;
        }
        catch { return false; }
    }

    private static bool IsMenuSource(System.Windows.RoutedEventArgs e)
    {
        DependencyObject? obj = e.OriginalSource as DependencyObject;
        while (obj != null)
        {
            if (obj is System.Windows.Controls.Primitives.MenuBase || obj is System.Windows.Controls.MenuItem) return true;
            obj = System.Windows.Media.VisualTreeHelper.GetParent(obj);
        }
        return false;
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox) return;
        if (e.Key == System.Windows.Input.Key.Z && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0)
                RedoTransform();
            else
                UndoTransform();
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.Y && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0)
        {
            RedoTransform();
            e.Handled = true;
        }
    }

    private void UndoTransform()
    {
        if (_undo.Count == 0) return;
        var (index, before, after, cBefore, cAfter) = _undo.Pop();
        var sc = MeshViewport.CurrentScene;
        if (sc != null && index >= 0 && index < sc.Items.Count)
        {
            sc.Items[index].Transform = before;
            sc.Items[index].WorldCenter = cBefore;
            Log("Undo");
            _redo.Push((index, before, after, cBefore, cAfter));
        }
    }

    private void RedoTransform()
    {
        if (_redo.Count == 0) return;
        var (index, before, after, cBefore, cAfter) = _redo.Pop();
        var sc = MeshViewport.CurrentScene;
        if (sc != null && index >= 0 && index < sc.Items.Count)
        {
            sc.Items[index].Transform = after;
            sc.Items[index].WorldCenter = cAfter;
            Log("Redo");
            _undo.Push((index, before, after, cBefore, cAfter));
        }
    }

    private void Log(string msg)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
        try
        {
            LogList.Items.Insert(0, line);
            while (LogList.Items.Count > 500) LogList.Items.RemoveAt(LogList.Items.Count - 1);
        }
        catch { }
        try { System.IO.File.AppendAllText(_logFile, line + Environment.NewLine); } catch { }
    }
    private System.Windows.Point _lastMouse;
    private bool _mouseDown;
    private System.Windows.Point _mouseDownPos;
    private bool _lmbDown;
    private bool _dragged;
    private int _dragAxis = -1;

    public MainWindow()
    {
        InitializeComponent();
        try { System.IO.File.WriteAllText(_logFile, ""); } catch { }
        Log($"GWE started. Log file: {_logFile}");
        LoadSettings();
        try { BtnGizmo.Content = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Move), Width=22, Height=22 }; } catch { }
        try { BtnGizmoMove.Content = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Move), Width=22, Height=22 }; } catch { }
        try { BtnGizmoRot.Content  = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Rotate), Width=22, Height=22 }; } catch { }
        try { BtnGizmoScale.Content= new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Scale), Width=22, Height=22 }; } catch { }
        try { BtnGizmoResetTransform.Content = new System.Windows.Controls.Image { Source = MakeCrossIcon(), Width=18, Height=18 }; } catch { }
        try { if (_resolver.Roots.Count > 0) DataBrowserRefresh_Click(this, new RoutedEventArgs()); } catch { }
        var scene = new DemoScene();
        _camera = scene.Camera;
        drawTarget = scene.DrawTarget;
        renderer = scene.CreateRenderer(waitForVBlank: false);
        frameTimer.Tick += RenderFrame;
        this.KeyDown += (_, e) => {
            if (e.Key == System.Windows.Input.Key.F) MeshViewport.FocusSelected(_camera);
            float step = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0 ? 10f : 1f;
            if (e.Key == System.Windows.Input.Key.Left) MeshViewport.MoveSelected(new System.Numerics.Vector3(-step,0,0));
            if (e.Key == System.Windows.Input.Key.Right) MeshViewport.MoveSelected(new System.Numerics.Vector3(step,0,0));
            if (e.Key == System.Windows.Input.Key.Up) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,0,-step));
            if (e.Key == System.Windows.Input.Key.Down) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,0,step));
            if (e.Key == System.Windows.Input.Key.PageUp) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,step,0));
            if (e.Key == System.Windows.Input.Key.PageDown) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,-step,0));
        };

        ViewportHost.MouseWheel += Viewport_MouseWheel;
        ViewportHost.MouseDown += Viewport_MouseDown;
        ViewportHost.MouseUp += Viewport_MouseUp;
        ViewportHost.MouseMove += Viewport_MouseMove;
        // also window-level previews (HwndHost can swallow events)
        this.PreviewMouseWheel += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseWheel(ViewportHost, e); } };
        this.PreviewMouseDown += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseDown(ViewportHost, e); } };
        this.PreviewMouseUp += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseUp(ViewportHost, e); } };
        this.PreviewMouseMove += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseMove(ViewportHost, e); } };
        this.PreviewKeyDown += Window_PreviewKeyDown;
        try { DataFilterBox.KeyDown += (s,e) => { if (e.Key == System.Windows.Input.Key.Enter) { DataBrowserRefresh_Click(s,e); e.Handled = true; } }; } catch { }
        this.StateChanged += (_, _) => UpdateViewportOverlaysVisibility();
        this.Activated += (_, _) => UpdateViewportOverlaysVisibility();
        this.Deactivated += (_, _) => UpdateViewportOverlaysVisibility();
        this.IsVisibleChanged += (_, _) => UpdateViewportOverlaysVisibility();

        var cm = new ContextMenu();
        var focusSel = new MenuItem { Header = "Focus Selected" };
        focusSel.Click += (_, _) => MeshViewport.FocusSelected(_camera);
        var focus = new MenuItem { Header = "Focus / Reset Camera" };
        focus.Click += (_, _) => { _camera.Target = System.Numerics.Vector3.Zero; _camera.Distance = 25f; _camera.Yaw = 0.6f; _camera.Pitch = 0.4f; };
        var reset = new MenuItem { Header = "Reset Camera Distance" };
        reset.Click += (_, _) => { _camera.Distance = 25f; };
        var status = new MenuItem { Header = "Viewport Status" };
        status.Click += (_, _) => MessageBox.Show(this, $"Target={_camera.Target}\nDistance={_camera.Distance}\nYaw={_camera.Yaw}\nPitch={_camera.Pitch}", "Viewport");
        var gm = new MenuItem { Header = "Gizmo: Move" }; gm.Click += (_,_) => { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Move; Log("Gizmo mode: Move"); };
        var gr = new MenuItem { Header = "Gizmo: Rotate" }; gr.Click += (_,_) => { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Rotate; Log("Gizmo mode: Rotate"); };
        var gs = new MenuItem { Header = "Gizmo: Scale" }; gs.Click += (_,_) => { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Scale; Log("Gizmo mode: Scale"); };
        cm.Items.Add(focusSel); cm.Items.Add(focus); cm.Items.Add(reset); cm.Items.Add(status);
        cm.Items.Add(new Separator()); cm.Items.Add(gm); cm.Items.Add(gr); cm.Items.Add(gs);
        ViewportHost.ContextMenu = cm;
        ViewportHost.SizeChanged += (_, _) => PositionOverlay();
        this.LocationChanged += (_, _) => PositionOverlay();
        this.SizeChanged += (_, _) => PositionOverlay();
        this.StateChanged += (_, _) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(PositionOverlay));
        ViewportHost.LayoutUpdated += (_, _) => PositionOverlay();
    }

    private void UpdateViewportOverlaysVisibility()
    {
        try
        {
            bool show = IsVisible && WindowState != WindowState.Minimized && IsActive;
            if (ViewportOverlay != null) ViewportOverlay.IsOpen = show;
            if (ViewportOverlayLeft != null) ViewportOverlayLeft.IsOpen = show;
            if (ViewportOverlayBottomLeft != null) ViewportOverlayBottomLeft.IsOpen = show;
            if (show) PositionOverlay();
        }
        catch { }
    }

    private void PositionOverlay()
    {
        try
        {
            if (ViewportHost == null) return;
            double w = ViewportHost.ActualWidth;
            if (w <= 0) return;
            if (ViewportOverlay != null)
            {
                ViewportOverlay.PlacementTarget = ViewportHost;
                ViewportOverlay.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative;
                ViewportOverlay.HorizontalOffset = Math.Max(0, w - 160);
                ViewportOverlay.VerticalOffset = 8;
                if (ViewportOverlay.IsOpen)
                {
                    var ho = ViewportOverlay.HorizontalOffset;
                    ViewportOverlay.HorizontalOffset = ho + 0.1;
                    ViewportOverlay.HorizontalOffset = ho;
                }
            }
            if (ViewportOverlayLeft != null)
            {
                ViewportOverlayLeft.PlacementTarget = ViewportHost;
                ViewportOverlayLeft.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative;
                ViewportOverlayLeft.HorizontalOffset = 8;
                ViewportOverlayLeft.VerticalOffset = 8;
                if (ViewportOverlayLeft.IsOpen)
                {
                    var ho = ViewportOverlayLeft.HorizontalOffset;
                    ViewportOverlayLeft.HorizontalOffset = ho + 0.1;
                    ViewportOverlayLeft.HorizontalOffset = ho;
                }
            }
            if (ViewportOverlayBottomLeft != null)
            {
                ViewportOverlayBottomLeft.PlacementTarget = ViewportHost;
                ViewportOverlayBottomLeft.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative;
                ViewportOverlayBottomLeft.HorizontalOffset = 8;
                ViewportOverlayBottomLeft.VerticalOffset = Math.Max(0, ViewportHost.ActualHeight - 28);
                if (ViewportOverlayBottomLeft.IsOpen)
                {
                    var ho = ViewportOverlayBottomLeft.HorizontalOffset;
                    ViewportOverlayBottomLeft.HorizontalOffset = ho + 0.1;
                    ViewportOverlayBottomLeft.HorizontalOffset = ho;
                }
            }
            if (ViewportOverlayBottomRight != null)
            {
                ViewportOverlayBottomRight.PlacementTarget = ViewportHost;
                ViewportOverlayBottomRight.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative;
                double bw = 90, bh = 30;
                if (ViewportOverlayBottomRight.Child is FrameworkElement fe)
                {
                    fe.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                    if (fe.DesiredSize.Width > 0) bw = fe.DesiredSize.Width;
                    if (fe.DesiredSize.Height > 0) bh = fe.DesiredSize.Height;
                }
                ViewportOverlayBottomRight.HorizontalOffset = Math.Max(0, ViewportHost.ActualWidth - bw - 8);
                ViewportOverlayBottomRight.VerticalOffset = Math.Max(0, ViewportHost.ActualHeight - bh - 8);
                if (ViewportOverlayBottomRight.IsOpen)
                {
                    var ho = ViewportOverlayBottomRight.HorizontalOffset;
                    ViewportOverlayBottomRight.HorizontalOffset = ho + 0.1;
                    ViewportOverlayBottomRight.HorizontalOffset = ho;
                }
            }
        }
        catch { }
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (initialized) return;
        try
        {
            var info = renderer.OnInit(ViewportHost, ViewportHost);
            DeviceInfo.Text = $"Device: {info.AdapterName}  |  Feature level: {info.FeatureLevel}  |  Resolution: {info.Resolution}";
            initialized = true;
            frameTimer.Start();
        }
        catch
        {
            renderer.Dispose();
            throw;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        frameTimer.Stop();
        frameTimer.Tick -= RenderFrame;
        renderer.Dispose();
        ViewportHost.Dispose();
        base.OnClosed(e);
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (_animPlaying && _currentMotion != null)
        {
            var now = DateTime.UtcNow;
            float dt = (float)(now - _animLastTick).TotalSeconds;
            _animLastTick = now;
            if (dt > 0 && dt < 0.5f)
            {
                _animTime += dt;
                float dur = _currentMotion.Duration > 0.001f ? _currentMotion.Duration : 1f;
                if (_animTime > dur) _animTime = _animTime % dur; // loop

                try
                {
                    if (_actorSkin != null)
                    {
                        ApplyActorSkinning();
                    }
                    else
                    {
                        // fallback: move whole model by first track
                        var sc = MeshViewport.CurrentScene;
                        if (sc != null && _animItemIndex >= 0 && _animItemIndex < sc.Items.Count)
                        {
                            XmotData.Joint? root = null;
                            foreach (var j in _currentMotion.Joints)
                            {
                                if (j.PositionKeys.Count > 0 || j.RotationKeys.Count > 0) { root = j; break; }
                            }
                            if (root != null)
                            {
                                var pos = root.SamplePosition(_animTime);
                                var rot = root.SampleRotation(_animTime);
                                var scl = root.SampleScale(_animTime);
                                var m = System.Numerics.Matrix4x4.CreateScale(scl)
                                      * System.Numerics.Matrix4x4.CreateFromQuaternion(rot)
                                      * System.Numerics.Matrix4x4.CreateTranslation(pos);
                                sc.Items[_animItemIndex].Transform = m * _animBaseTransform;
                            }
                        }
                    }
                }
                catch (Exception exAnim) { Log("ANI tick error: " + exAnim.Message); _animPlaying = false; }
            }
        }
        if (WindowState != WindowState.Minimized) renderer.OnRender();
        try
        {
            string anim = (_currentMotion != null && _animPlaying) ? $"  ANI: {_animTime:0.00}/{Math.Max(0.001f,_currentMotion.Duration):0.00}s" : "";
            SceneStatsText.Text = $"V: {MeshViewport.SceneVertexCount:N0}  T: {MeshViewport.SceneTriangleCount:N0}{anim}";
        } catch { }
    }

    private void DrawCommand_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string command }) drawTarget.SetDrawObject(command);
    }

    private void Viewport_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try { ViewportHost.Focus(); } catch { }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Middle)
        {
            _mouseDown = true;
            _lastMouse = e.GetPosition(this);
            ((System.Windows.UIElement)sender).CaptureMouse();
            e.Handled = true;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
        {
            _lmbDown = true;
            _dragged = false;
            _dragAxis = -1;
            _mouseDownPos = e.GetPosition((IInputElement)sender);
            if (sender is FrameworkElement vp)
            {
                var p = e.GetPosition(vp);
                _dragAxis = MeshViewport.ShowGizmo ? MeshViewport.PickGizmoAxis((float)p.X, (float)p.Y, (float)vp.ActualWidth, (float)vp.ActualHeight, _camera) : -1;
                MeshViewport.ActiveGizmoAxis = _dragAxis;
                if (_dragAxis >= 0)
                {
                    var sc = MeshViewport.CurrentScene;
                    _dragItemIndex = sc?.SelectedIndex ?? -1;
                    if (sc != null && _dragItemIndex >= 0 && _dragItemIndex < sc.Items.Count)
                    { _dragStartTransform = sc.Items[_dragItemIndex].Transform; _dragStartCenter = sc.Items[_dragItemIndex].WorldCenter; }
                }
            }
        }
        // RMB reserved for context menu in future
    }
    private void Viewport_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton == System.Windows.Input.MouseButton.Middle)
        {
            _mouseDown = false;
            ((System.Windows.UIElement)sender).ReleaseMouseCapture();
            e.Handled = true;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left && _lmbDown)
        {
            _lmbDown = false;
            var p = e.GetPosition((IInputElement)sender);
            bool wasAxis = _dragAxis >= 0;
            if (_dragAxis >= 0 && _dragged && _dragItemIndex >= 0)
            {
                var sc = MeshViewport.CurrentScene;
                if (sc != null && _dragItemIndex < sc.Items.Count)
                {
                    var after = sc.Items[_dragItemIndex].Transform;
                    var afterCenter = sc.Items[_dragItemIndex].WorldCenter;
                    if (after != _dragStartTransform)
                    {
                        _undo.Push((_dragItemIndex, _dragStartTransform, after, _dragStartCenter, afterCenter));
                        _redo.Clear();
                    }
                }
            }
            _dragAxis = -1;
            MeshViewport.ActiveGizmoAxis = -1;
            if (!_dragged && Math.Abs(p.X - _mouseDownPos.X) < 3 && Math.Abs(p.Y - _mouseDownPos.Y) < 3)
            {
                if (!wasAxis)
                {
                    if (MeshViewport.ShowGizmo && MeshViewport.CurrentScene != null && MeshViewport.CurrentScene.SelectedIndex >= 0)
                    {
                        // any click outside gizmo axis clears selection (even bbox hit)
                        MeshViewport.Select(-1);
                        DeviceInfo.Text = "No selection";
                        Log("Pick: cleared (click outside gizmo axis)");
                    }
                    else
                    {
                        TryPick(sender as FrameworkElement, p);
                    }
                }
            }
        }
    }
    private void Viewport_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_mouseDown && e.MiddleButton == System.Windows.Input.MouseButtonState.Pressed)
        {
            var p = e.GetPosition(this);
            var dx = (float)(p.X - _lastMouse.X);
            var dy = (float)(p.Y - _lastMouse.Y);
            _lastMouse = p;
            if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0)
                _camera.Pan(dx, dy);
            else
                _camera.Orbit(-dx * 0.01f, dy * 0.01f);
            return;
        }
        // LMB drag: gizmo axis drag or XZ move
        if (_lmbDown && e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
        {
            var scene = MeshViewport.CurrentScene;
            if (scene != null && scene.SelectedIndex >= 0)
            {
                var p = e.GetPosition(this);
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
                    float s = _camera.Distance * 0.002f;
                    if (_dragAxis >= 0)
                    {
                        var axis = MeshViewport.AxisVector(_dragAxis);
                        var scene2 = MeshViewport.CurrentScene;
                        if (scene2 != null && scene2.SelectedIndex >= 0 && sender is FrameworkElement vp2)
                        {
                            var it = scene2.Items[scene2.SelectedIndex];
                            var p0 = MeshViewport.ProjectWorld(it.WorldCenter, (float)vp2.ActualWidth, (float)vp2.ActualHeight, _camera);
                            var p1 = MeshViewport.ProjectWorld(it.WorldCenter + axis, (float)vp2.ActualWidth, (float)vp2.ActualHeight, _camera);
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
                                            MeshViewport.MoveSelected(axis * amount);
                                            break;
                                        case MeshViewport.GizmoModeKind.Rotate:
                                            {
                                                // screen-relative rotation: drag follows mouse direction on screen.
                                                var tangent = new System.Numerics.Vector2(-scr.Y, scr.X);
                                                float rotAmount = dx * tangent.X + dy * tangent.Y;
                                                // X/Y axes have inverted convention in this coordinate setup
                                                if (_dragAxis == 0 || _dragAxis == 1) rotAmount = -rotAmount;
                                                MeshViewport.RotateSelected(_dragAxis, rotAmount * 0.01f);
                                            }
                                            break;
                                        case MeshViewport.GizmoModeKind.Scale:
                                            {
                                                float factor = 1.0f + screenAmount * 0.01f;
                                                if (factor < 0.1f) factor = 0.1f;
                                                if (factor > 10f) factor = 10f;
                                                MeshViewport.ScaleSelected(_dragAxis, factor);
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
    private void Viewport_MouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        _camera.Zoom(e.Delta);
    }

    private void TryPick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (viewport == null) return;
        int idx = MeshViewport.Pick((float)p.X, (float)p.Y, (float)viewport.ActualWidth, (float)viewport.ActualHeight, _camera);
        MeshViewport.Select(idx);
        var scene = MeshViewport.CurrentScene;
        if (scene != null && idx >= 0 && idx < scene.Items.Count)
        {
            var it = scene.Items[idx];
            DeviceInfo.Text = $"Selected [{idx}] {it.Name} center={it.WorldCenter} r={it.WorldRadius:0.##}";
        }
        else
        {
            DeviceInfo.Text = "No selection";
            Log("Pick: no selection");
        }
    }

    private sealed class ActorSkinData
    {
        public XactActor Actor = null!;
        public Matrix4x4[] RestGlobals = Array.Empty<Matrix4x4>();
        public Matrix4x4[] InvBind = Array.Empty<Matrix4x4>();
        public VertexPositionNormalTexture[][] BindPose = Array.Empty<VertexPositionNormalTexture[]>();
        public int[][] VertToOrg = Array.Empty<int[]>();
        public int[] SubMeshToActorMesh = Array.Empty<int>();
    }
    private ActorSkinData? _actorSkin;

    private static (LoadedMeshData mesh, ActorSkinData? skin) BuildActorMeshData(XactActor a, string sourceName)
    {
        var mesh = new LoadedMeshData { SourceName = sourceName };
        var subs = new System.Collections.Generic.List<LoadedMeshData.Sub>();
        var bindPose = new System.Collections.Generic.List<VertexPositionNormalTexture[]>();
        var vertToOrg = new System.Collections.Generic.List<int[]>();
        var subMeshToActorMesh = new System.Collections.Generic.List<int>();

        for (int mi = 0; mi < a.Meshes.Count; mi++)
        {
            var m = a.Meshes[mi];
            if (m.SubMeshes.Count == 0)
            {
                var (sub, bp, v2o) = BuildActorBatch(m, 0, m.Faces.Length, a, mi);
                if (sub != null) { subs.Add(sub); bindPose.Add(bp); vertToOrg.Add(v2o); subMeshToActorMesh.Add(mi); }
            }
            else
            {
                foreach (var sm in m.SubMeshes)
                {
                    var (sub, bp, v2o) = BuildActorBatch(m, sm.IndexStart, sm.IndexCount, a, mi);
                    if (sub != null)
                    {
                        if (sm.MaterialId >= 0 && sm.MaterialId < a.Materials.Count)
                            sub.MaterialName = a.Materials[sm.MaterialId].Name ?? "";
                        subs.Add(sub); bindPose.Add(bp); vertToOrg.Add(v2o); subMeshToActorMesh.Add(mi);
                    }
                }
            }
        }

        mesh.SubMeshes = subs.ToArray();
        var min = new System.Numerics.Vector3(float.MaxValue); var max = new System.Numerics.Vector3(float.MinValue);
        foreach (var s in mesh.SubMeshes)
            for (int vi = 0; vi < s.Vertices.Length; vi++)
            { var p = s.Vertices[vi].Position; min = System.Numerics.Vector3.Min(min, p); max = System.Numerics.Vector3.Max(max, p); }
        if (max.X < min.X) { min = new System.Numerics.Vector3(-1); max = new System.Numerics.Vector3(1); }
        mesh.LocalMin = min; mesh.LocalMax = max; mesh.Center = (min + max) * 0.5f; mesh.Radius = Math.Max(0.001f, (max - min).Length() * 0.5f);

        var skin = new ActorSkinData { Actor = a, BindPose = bindPose.ToArray(), VertToOrg = vertToOrg.ToArray(), SubMeshToActorMesh = subMeshToActorMesh.ToArray() };
        skin.RestGlobals = AnimationRuntime.ComputeGlobals(a, null, 0);
        skin.InvBind = new Matrix4x4[skin.RestGlobals.Length];
        for (int i = 0; i < skin.RestGlobals.Length; i++) { Matrix4x4.Invert(skin.RestGlobals[i], out skin.InvBind[i]); }
        return (mesh, skin);
    }

    private static (LoadedMeshData.Sub? sub, VertexPositionNormalTexture[] bindPose, int[] vertToOrg) BuildActorBatch(XactActor.Mesh m, int indexStart, int indexCount, XactActor a, int meshIndex)
    {
        if (indexCount <= 0 || indexStart < 0 || indexStart + indexCount > m.Faces.Length)
            return (null, Array.Empty<VertexPositionNormalTexture>(), Array.Empty<int>());
        int triCount = indexCount / 3;
        var verts = new VertexPositionNormalTexture[triCount * 3];
        var idx = new uint[triCount * 3];
        var v2o = new int[triCount * 3];
        for (int t = 0; t < triCount; t++)
        {
            for (int c = 0; c < 3; c++)
            {
                int fi = indexStart + t * 3 + c;
                int org = m.Faces[fi];
                int split = m.VNFaces[fi];
                int vi = t * 3 + c;
                Vector3 pos = org * 3 + 2 < m.OrgVerts.Length ? new Vector3(m.OrgVerts[org * 3], m.OrgVerts[org * 3 + 1], m.OrgVerts[org * 3 + 2]) : Vector3.Zero;
                Vector3 nrm = split * 3 + 2 < m.VNormals.Length ? new Vector3(m.VNormals[split * 3], m.VNormals[split * 3 + 1], m.VNormals[split * 3 + 2]) : Vector3.UnitZ;
                Vector2 uv = split * 2 + 1 < m.TVerts.Length ? new Vector2(m.TVerts[split * 2], m.TVerts[split * 2 + 1]) : Vector2.Zero;
                verts[vi] = new VertexPositionNormalTexture(pos, nrm, uv);
                idx[vi] = (uint)vi;
                v2o[vi] = org;
            }
        }
        var sub = new LoadedMeshData.Sub { Vertices = verts, Indices = idx };
        return (sub, (VertexPositionNormalTexture[])verts.Clone(), v2o);
    }

    private void ApplyActorSkinning()
    {
        if (_actorSkin == null || _currentMotion == null) return;
        var scene = MeshViewport.CurrentScene;
        if (scene == null || _animItemIndex < 0 || _animItemIndex >= scene.Items.Count) return;
        var item = scene.Items[_animItemIndex];
        var actor = _actorSkin.Actor;
        var globals = AnimationRuntime.ComputeGlobals(actor, _currentMotion, _animTime);

        for (int si = 0; si < item.Mesh.SubMeshes.Length && si < _actorSkin.BindPose.Length; si++)
        {
            var sub = item.Mesh.SubMeshes[si];
            var bind = _actorSkin.BindPose[si];
            var v2o = _actorSkin.VertToOrg[si];
            int mi = si < _actorSkin.SubMeshToActorMesh.Length ? _actorSkin.SubMeshToActorMesh[si] : 0;
            if (mi < 0 || mi >= actor.Meshes.Count) continue;
            var am = actor.Meshes[mi];

            for (int vi = 0; vi < sub.Vertices.Length && vi < bind.Length; vi++)
            {
                int org = vi < v2o.Length ? v2o[vi] : -1;
                var bp = bind[vi];
                if (org < 0 || org >= am.FirstWeightIndexPerVertex.Length || am.SkinBoneIds.Length == 0)
                {
                    sub.Vertices[vi] = bp;
                    continue;
                }
                int start = am.FirstWeightIndexPerVertex[org];
                int end = (org + 1 < am.FirstWeightIndexPerVertex.Length) ? am.FirstWeightIndexPerVertex[org + 1] : am.SkinWeightCount;
                if (end > am.SkinWeights.Length) end = am.SkinWeights.Length;

                Matrix4x4 skin = Matrix4x4.Identity;
                bool hasSkin = false;
                float sum = 0f;
                // collect up to 4 strongest
                Span<int> bIdx = stackalloc int[4];
                Span<float> bW = stackalloc float[4];
                int count = 0; float minW = float.MaxValue; int minI = 0;
                for (int wi = start; wi < end && wi < am.SkinWeights.Length; wi++)
                {
                    int remappedBone = wi < am.SkinBoneIndices.Length ? am.SkinBoneIndices[wi] : -1;
                    int bone = remappedBone >= 0 && remappedBone < am.SkinBoneIds.Length ? am.SkinBoneIds[remappedBone] : remappedBone;
                    float w = am.SkinWeights[wi];
                    if (bone < 0 || bone >= globals.Length || w <= 1e-6f) continue;
                    if (count < 4) { bIdx[count] = bone; bW[count] = w; if (w < minW) { minW = w; minI = count; } count++; }
                    else if (w > minW) { bIdx[minI] = bone; bW[minI] = w; minW = bW[0]; minI = 0; for (int j = 1; j < 4; j++) if (bW[j] < minW) { minW = bW[j]; minI = j; } }
                }
                if (count > 0)
                {
                    for (int j = 0; j < count; j++) sum += bW[j];
                    if (sum > 1e-6f)
                    {
                        skin = default;
                        for (int j = 0; j < count; j++)
                        {
                            float w = bW[j] / sum;
                            var smat = _actorSkin.InvBind[bIdx[j]] * globals[bIdx[j]];
                            skin = Matrix4x4AddWeighted(skin, smat, w);
                        }
                        hasSkin = true;
                    }
                }
                if (!hasSkin)
                {
                    int node = Math.Min(am.Node, globals.Length - 1);
                    if (node >= 0 && node < _actorSkin.InvBind.Length) skin = _actorSkin.InvBind[node] * globals[node];
                    else skin = Matrix4x4.Identity;
                    hasSkin = true;
                }

                Vector3 sp = Vector3.Transform(bp.Position, skin);
                Vector3 sn = Vector3.TransformNormal(bp.Normal, skin);
                float nl = sn.Length();
                if (nl > 1e-6f) sn /= nl; else sn = Vector3.UnitZ;
                sub.Vertices[vi] = new VertexPositionNormalTexture(sp, sn, bp.TextureCoordinate);
            }
        }

        // reupload scene to GPU
        MeshViewport.SetScene(scene);
    }

    private static Matrix4x4 Matrix4x4AddWeighted(Matrix4x4 acc, Matrix4x4 m, float w)
    {
        acc.M11 += m.M11 * w; acc.M12 += m.M12 * w; acc.M13 += m.M13 * w; acc.M14 += m.M14 * w;
        acc.M21 += m.M21 * w; acc.M22 += m.M22 * w; acc.M23 += m.M23 * w; acc.M24 += m.M24 * w;
        acc.M31 += m.M31 * w; acc.M32 += m.M32 * w; acc.M33 += m.M33 * w; acc.M34 += m.M34 * w;
        acc.M41 += m.M41 * w; acc.M42 += m.M42 * w; acc.M43 += m.M43 * w; acc.M44 += m.M44 * w;
        return acc;
    }

    private void AniPlay_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMotion == null) { Log("ANI: no animation loaded"); return; }
        _animPlaying = true;
        _animLastTick = DateTime.UtcNow;
        Log($"ANI play (t={_animTime:0.###}s)");
    }

    private void AniPause_Click(object sender, RoutedEventArgs e)
    {
        _animPlaying = false;
        Log($"ANI pause (t={_animTime:0.###}s)");
    }

    private void AniStop_Click(object sender, RoutedEventArgs e)
    {
        _animPlaying = false;
        _animTime = 0f;
        try
        {
            var sc = MeshViewport.CurrentScene;
            if (sc != null && _animItemIndex >= 0 && _animItemIndex < sc.Items.Count)
                sc.Items[_animItemIndex].Transform = _animBaseTransform;
        }
        catch { }
        Log("ANI stop/reset");
    }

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

    private void OpenWorld_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "World files (*.node;*.secdat;*.lrentdat)|*.node;*.secdat;*.lrentdat|All files (*.*)|*.*", Title = "Open world file" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            string path = dlg.FileName;
            Log($"Open world: {path}");
            string ext = Path.GetExtension(path).ToLowerInvariant();
            byte[] data = File.ReadAllBytes(path);
            _resolver.Paks = _paks;
            _resolver.IndexRoots();

            // build index and load into viewport
            var index = new GenomeWorldEditor.Dx11.Formats.World.WorldIndex();
            int added = LoadWorldIndexFromBytes(index, path, data);
            // if secdat, resolve siblings on disk too
            if (ext == ".secdat" || ext == ".sec")
            {
                var sec = GenomeWorldEditor.Dx11.Formats.World.SecDat.Read(data);
                string dir = Path.GetDirectoryName(path) ?? "";
                foreach (var nf in sec.NodeFiles) { string p2 = Path.Combine(dir, Path.GetFileName(nf) ?? nf); if (File.Exists(p2)) { added += LoadWorldIndexFromBytes(index, p2, File.ReadAllBytes(p2)); Log($"  loaded sibling: {p2}"); } }
                foreach (var lf in sec.LrentdatFiles) { string p2 = Path.Combine(dir, Path.GetFileName(lf) ?? lf); if (File.Exists(p2)) { added += LoadWorldIndexFromBytes(index, p2, File.ReadAllBytes(p2)); Log($"  loaded sibling: {p2}"); } }
            }

            Log($"World parsed: {Path.GetFileName(path) ?? path} instances={index.Instances.Count} (+{added})");
            if (index.Instances.Count > 0)
            {
                var scene = BuildSceneFromIndex(index);
                MeshViewport.SetScene(scene);
                _camera.Target = scene.Center;
                _camera.Distance = Math.Max(2f, scene.Radius * 2.2f);
                Log($"World scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
            }
            else
            {
                // show summary for debugging
                var sb = new StringBuilder();
                sb.AppendLine($"File: {path}");
                if (ext == ".node")
                {
                    NodeFile node = NodeFile.Read(data);
                    sb.AppendLine($"MeshRefs: {node.MeshRefs.Count}");
                    sb.AppendLine($"SptRefs: {node.SptRefs.Count}");
                }
                else if (ext == ".secdat")
                {
                    SecDat sec = SecDat.Read(data);
                    sb.AppendLine($"NodeFiles: {sec.NodeFiles.Count}");
                    sb.AppendLine($"LrentdatFiles: {sec.LrentdatFiles.Count}");
                }
                Log("World has no renderable instances. " + sb.ToString().Replace("\n", " "));
                ShowTextWindow("World: " + (Path.GetFileName(path) ?? string.Empty), sb.ToString());
            }
        }
        catch (Exception ex) { Log("World open error: " + ex); MessageBox.Show(this, ex.ToString(), "World open error"); }
    }

    private void ImportMesh_Click(object sender, RoutedEventArgs e)
    {
        Log("Import Mesh: open dialog");
        var dlg = new OpenFileDialog { Filter = "Mesh (*.xcmsh;*.xmsh;*.xnvmsh)|*.xcmsh;*.xmsh;*.xnvmsh|All files (*.*)|*.*", Title = "Import Mesh" };
        if (dlg.ShowDialog(this) != true) { Log("Import Mesh: canceled"); return; }
        LoadMeshFile(dlg.FileName);
    }

    private void ImportActor_Click(object sender, RoutedEventArgs e)
    {
        Log("Import Actor: open dialog");
        var dlg = new OpenFileDialog { Filter = "Actor (*.xact;*.xmac;*._xmac)|*.xact;*.xmac;*._xmac|All files (*.*)|*.*", Title = "Import Actor" };
        if (dlg.ShowDialog(this) != true) { Log("Import Actor: canceled"); return; }
        LoadMeshFile(dlg.FileName);
    }

    private void ImportAni_Click(object sender, RoutedEventArgs e)
    {
        Log("Import ANI: open dialog");
        var dlg = new OpenFileDialog { Filter = "Animation (*.xmot;*._xmot)|*.xmot;*._xmot|All files (*.*)|*.*", Title = "Import ANI" };
        if (dlg.ShowDialog(this) != true) { Log("Import ANI: canceled"); return; }
        try
        {
            Log($"Import ANI: {dlg.FileName}");
            var mot = XmotParser.Parse(dlg.FileName);
            foreach (var line in mot.Log) Log($"  [xmot] {line}");
            Log($"ANI loaded: {Path.GetFileName(dlg.FileName) ?? dlg.FileName} class={mot.MotionClass} joints={mot.Joints.Count} duration={mot.Duration:0.###}s");
            _currentMotion = mot;
            _animTime = 0f;
            _animPlaying = mot.Joints.Count > 0;
            _animLastTick = DateTime.UtcNow;
            try {
                var sc = MeshViewport.CurrentScene;
                _animItemIndex = sc?.SelectedIndex ?? -1;
                if (sc != null && _animItemIndex >= 0 && _animItemIndex < sc.Items.Count)
                    _animBaseTransform = sc.Items[_animItemIndex].Transform;
                else _animBaseTransform = System.Numerics.Matrix4x4.Identity;
            } catch { _animItemIndex = -1; _animBaseTransform = System.Numerics.Matrix4x4.Identity; }
            Log($"ANI playback: {(_animPlaying ? "started" : "no joints")} (duration={mot.Duration:0.###}s) item={_animItemIndex}");
            var sb = new StringBuilder();
            sb.AppendLine($"File: {dlg.FileName}");
            sb.AppendLine($"MotionClass: {mot.MotionClass}");
            sb.AppendLine($"Duration: {mot.Duration:0.###}s  KeyStep: {mot.KeyStep:0.###}");
            sb.AppendLine($"Joints: {mot.Joints.Count}");
            foreach (var j in mot.Joints.Take(120)) sb.AppendLine($"  {j.Name} p={j.ParentKeys.Count} c={j.ChildKeys.Count} k03={j.Keys03.Count} k04={j.Keys04.Count}");
            ShowTextWindow("ANI: " + (Path.GetFileName(dlg.FileName) ?? string.Empty), sb.ToString());
        }
        catch (Exception ex)
        {
            try { if (ex.Data != null && ex.Data.Contains("xmotLog") && ex.Data["xmotLog"] is string[] lines) foreach (var line in lines) Log($"  [xmot] {line}"); } catch { }
            Log("ANI import error: " + ex);
            MessageBox.Show(this, ex.ToString(), "ANI import error");
        }
    }

    private void LoadMeshFile(string path)
    {
        try
        {
            Log($"Import mesh: {path}");
            string ext = Path.GetExtension(path).ToLowerInvariant();
            byte[] raw = File.ReadAllBytes(path);
            Log($"  size={raw.Length} header={BitConverter.ToString(raw.Take(Math.Min(16, raw.Length)).ToArray())}");

            LoadedMeshData loaded;
            _actorSkin = null;
            _currentMotion = null;
            _animPlaying = false;
            _animTime = 0f;
            if (ext == ".xact" || ext == "._xmac" || ext == ".xmac")
            {
                // Prefer full actor parse (skeleton + skinning) for animation playback
                try
                {
                    var actor = XactActor.Read(raw, Path.GetFileName(path) ?? path);
                    Log($"  XactActor: nodes={actor.Nodes.Count} meshes={actor.Meshes.Count} materials={actor.Materials.Count}");
                    var built = BuildActorMeshData(actor, Path.GetFileName(path) ?? path);
                    loaded = built.mesh;
                    _actorSkin = built.skin;
                    Log($"  ActorMesh: subs={loaded.SubMeshes.Length} skinned={_actorSkin != null}");
                }
                catch (Exception exActor)
                {
                    Log("  XactActor parse failed, fallback to old parser: " + exActor.Message);
                    XmshData mesh = new XmshData();
                    bool needsZUp = false;
                    try { mesh = XactParser.Parse(path); Log($"  XactParser(FXA): subs={mesh.SubMeshes.Count}"); needsZUp = mesh.SubMeshes.Count > 0; }
                    catch (Exception ex0) { Log("  XactParser(FXA): " + ex0.Message); mesh = new XmshData(); }
                    if (mesh.SubMeshes.Count == 0)
                    {
                        try { mesh = XmshParser.Parse(path); Log($"  XmshParser: subs={mesh.SubMeshes.Count}"); needsZUp = false; }
                        catch (Exception ex1) { Log("  XmshParser(xact): " + ex1.Message); mesh = new XmshData(); }
                    }
                    if (mesh.SubMeshes.Count == 0)
                    {
                        Log("  trying XactGeometryParser...");
                        try { mesh = ToXmshData(XactGeometryParser.Parse(path)); Log($"  XactGeometryParser: subs={mesh.SubMeshes.Count}"); needsZUp = mesh.SubMeshes.Count > 0; }
                        catch (Exception ex2) { Log("  XactGeometryParser failed: " + ex2.Message); mesh = new XmshData(); }
                    }
                    if (needsZUp) { XmshParser.ApplyZUpTransform(mesh); Log("  applied G3 Z-up transform"); }
                    if (mesh.SubMeshes.Count == 0)
                    {
                        Log("  WARNING: no submeshes parsed. File format may not be supported by current parser.");
                        MessageBox.Show(this, $"Mesh parsed but no submeshes found.\nFile: {path}\nSize: {raw.Length}\nHeader: {BitConverter.ToString(raw.Take(Math.Min(16, raw.Length)).ToArray())}", "Mesh import");
                        return;
                    }
                    loaded = BuildLoadedMesh(mesh);
                }
            }
            else
            {
                XmshData mesh = new XmshData();
                try { mesh = XmshParser.Parse(path); }
                catch (Exception ex1)
                {
                    Log("  XmshParser failed: " + ex1.Message);
                    mesh = new XmshData();
                }
                if (mesh.SubMeshes.Count == 0)
                {
                    Log("  XmshParser returned 0 submeshes, trying XactGeometryParser fallback...");
                    try
                    {
                        var act = XactGeometryParser.Parse(path);
                        var m2 = ToXmshData(act);
                        if (m2.SubMeshes.Count > 0) { mesh = m2; Log($"  fallback XactGeometryParser: subs={mesh.SubMeshes.Count}"); }
                    }
                    catch (Exception ex2) { Log("  fallback failed: " + ex2.Message); }
                }
                Log($"  parsed: subs={mesh.SubMeshes.Count}");
                if (mesh.SubMeshes.Count == 0)
                {
                    Log("  WARNING: no submeshes parsed. File format may not be supported by current parser.");
                    MessageBox.Show(this, $"Mesh parsed but no submeshes found.\nFile: {path}\nSize: {raw.Length}\nHeader: {BitConverter.ToString(raw.Take(Math.Min(16, raw.Length)).ToArray())}", "Mesh import");
                    return;
                }
                loaded = BuildLoadedMesh(mesh);
            }
            BindTextures(path, loaded);
            var scene = new LoadedScene();
            scene.Items.Add(new LoadedScene.Item { Mesh = loaded, Transform = System.Numerics.Matrix4x4.Identity, WorldCenter = loaded.Center, WorldRadius = loaded.Radius, LocalMin = loaded.LocalMin, LocalMax = loaded.LocalMax, Name = Path.GetFileName(path) ?? path });
            scene.Center = loaded.Center;
            scene.Radius = loaded.Radius;
            MeshViewport.SetScene(scene);
            MeshViewport.Select(0);
            _camera.Target = loaded.Center;
            _camera.Distance = Math.Max(2f, loaded.Radius * 2.5f);
            if (ext == ".xact" || ext == ".xmac" || ext == "._xmac")
            {
                try { MenuImportAni.IsEnabled = true; } catch { }
                Log("Actor loaded - Import ANI enabled.");
            }
            Log($"Mesh loaded: {Path.GetFileName(path) ?? path} subs={loaded.SubMeshes.Length} center={loaded.Center} radius={loaded.Radius:0.##}");
        }
        catch (Exception ex) { Log("Mesh import error: " + ex); MessageBox.Show(this, ex.ToString(), "Mesh import error"); }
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
                int added = LoadWorldIndexFromBytes(index, name, data);
                Log($"World indexed (PAK): {name} instances={index.Instances.Count} (+{added})");
                var scene = BuildSceneFromIndex(index);
                MeshViewport.SetScene(scene);
                _camera.Target = scene.Center;
                _camera.Distance = Math.Max(2f, scene.Radius * 2.2f);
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
        SaveSettings();
        Log($"Data folder indexed: {dlg.FolderName} (disk={_resolver.IndexedDiskFiles}, pak={_resolver.IndexedPakEntries})");
        try { DataBrowserRefresh_Click(sender, e); } catch { }
        MessageBox.Show(this, "Data folder indexed: " + dlg.FolderName, "Data folder");
    }

    private void Vfs_Click(object sender, RoutedEventArgs e)
    {
        _resolver.Paks = _paks;
        _resolver.IndexRoots();
        Log($"VFS open (disk={_resolver.IndexedDiskFiles}, pak={_resolver.IndexedPakEntries})");
        var w = new VfsWindow(_resolver, _paks) { Owner = this };
        w.Show();
    }

    private void BuildWorld_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Log("Build World: start");
            _resolver.Paks = _paks;
            _resolver.IndexRoots();
            var index = new GenomeWorldEditor.Dx11.Formats.World.WorldIndex();
            int added = 0;
            int files = 0;
            var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Android-like: index world from loaded PAKs
            if (_paks.Paks.Count > 0)
            {
                var entries = new List<(PakStore.PakItem pak, GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Entry entry, string name, string ext)>();
                foreach (var pak in _paks.Paks)
                    foreach (var entry in pak.Archive.Entries)
                    {
                        string name = (entry.Name ?? "").Replace('\\','/');
                        string ext = Path.GetExtension(name).ToLowerInvariant();
                        if (ext == ".secdat" || ext == ".sec" || ext == ".node" || ext == ".lrentdat")
                            entries.Add((pak, entry, name, ext));
                    }
                foreach (var it in entries.Where(x => x.ext == ".secdat" || x.ext == ".sec"))
                {
                    string key = Path.GetFileName(it.name) ?? it.name;
                    if (!loaded.Add(key)) continue;
                    try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data); files++; Log($"  indexed {it.name}"); }
                    catch (Exception ex) { Log($"World index skip {it.name}: {ex.Message}"); }
                }
                foreach (var it in entries.Where(x => x.ext == ".node" || x.ext == ".lrentdat"))
                {
                    string key = Path.GetFileName(it.name) ?? it.name;
                    if (!loaded.Add(key)) continue;
                    try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data); files++; Log($"  indexed {it.name}"); }
                    catch (Exception ex) { Log($"World index skip {it.name}: {ex.Message}"); }
                }
                Log($"World indexed from PAKs: files={files} instances={index.Instances.Count} (+{added})");
            }

            // also scan data roots for world files
            foreach (var root in _resolver.Roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext != ".secdat" && ext != ".sec" && ext != ".node" && ext != ".lrentdat") continue;
                    string key = Path.GetFileName(path) ?? path;
                    if (!loaded.Add(key)) continue;
                    try { byte[] data = File.ReadAllBytes(path); added += LoadWorldIndexFromBytes(index, path, data); files++; Log($"  indexed {path}"); }
                    catch (Exception ex) { Log($"World index skip {path}: {ex.Message}"); }
                }
            }

            if (index.Instances.Count == 0)
            {
                Log("Build World: no world instances found. Load PAK or add data folder first.");
                MessageBox.Show(this, "No world instances found. Load PAK or add data folder first.", "Build World");
                return;
            }

            Log($"Build World: building scene from {index.Instances.Count} instances...");
            var scene = BuildSceneFromIndex(index);
            MeshViewport.SetScene(scene);
            _camera.Target = scene.Center;
            _camera.Distance = Math.Max(2f, scene.Radius * 2.2f);
            Log($"Scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
        }
        catch (Exception ex) { Log("BuildWorld error: " + ex); MessageBox.Show(this, ex.ToString(), "Build World error"); }
    }

    private int LoadWorldIndexFromBytes(GenomeWorldEditor.Dx11.Formats.World.WorldIndex index, string name, byte[] data)
    {
        string ext = Path.GetExtension(name).ToLowerInvariant();
        int before = index.Instances.Count;
        if (ext == ".node")
        {
            var nf = GenomeWorldEditor.Dx11.Formats.World.NodeFile.Read(data);
            foreach (var m in nf.MeshRefs) index.Add(new GenomeWorldEditor.Dx11.Formats.World.WorldIndex.Inst(name, m.MeshFileName, m.WorldMatrix, false, m.EntityName, Path.GetFileName(name) ?? ""));
            foreach (var s in nf.SptRefs) index.Add(new GenomeWorldEditor.Dx11.Formats.World.WorldIndex.Inst(name, s.SptFileName, s.WorldMatrix, false, true, s.EntityName, Path.GetFileName(name) ?? "", ""));
        }
        else if (ext == ".lrentdat")
        {
            var wf = GenomeWorldEditor.Dx11.Formats.World.WorldFile.Open(data, name);
            foreach (var ent in wf.Ents) { if (!string.IsNullOrEmpty(ent.Mesh)) index.Add(new GenomeWorldEditor.Dx11.Formats.World.WorldIndex.Inst(name, ent.Mesh, ent.World, false, ent.Name ?? "", Path.GetFileName(name) ?? "")); }
        }
        else if (ext == ".secdat" || ext == ".sec")
        {
            var sec = GenomeWorldEditor.Dx11.Formats.World.SecDat.Read(data);
            if (_paks != null)
            {
                foreach (string nf in sec.NodeFiles) { var b = _paks.ReadByName(nf); if (b != null) LoadWorldIndexFromBytes(index, nf, b); }
                foreach (string lf in sec.LrentdatFiles) { var b = _paks.ReadByName(lf); if (b != null) LoadWorldIndexFromBytes(index, lf, b); }
            }
        }
        return index.Instances.Count - before;
    }

    private LoadedScene BuildSceneFromIndex(GenomeWorldEditor.Dx11.Formats.World.WorldIndex index)
    {
        var scene = new LoadedScene();
        var meshCache = new Dictionary<string, LoadedMeshData?>(StringComparer.OrdinalIgnoreCase);
        var texCache = new Dictionary<string, WpfResourceResolver.MaterialTexInfo?>(StringComparer.OrdinalIgnoreCase);
        int max = Math.Min(index.Instances.Count, 5000);
        for (int i = 0; i < max; i++)
        {
            var inst = index.Instances[i];
            string key = inst.Ref ?? "";
            if (!meshCache.TryGetValue(key, out var mesh)) { try { mesh = _resolver.LoadMeshByName(inst.Ref); } catch { mesh = null; } meshCache[key] = mesh; }
            if (mesh == null) continue;
            var meshCopy = new LoadedMeshData { SourceName = mesh.SourceName, Center = mesh.Center, Radius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax };
            var subs = new LoadedMeshData.Sub[mesh.SubMeshes.Length];
            for (int si = 0; si < mesh.SubMeshes.Length; si++)
            {
                var src = mesh.SubMeshes[si];
                WpfResourceResolver.MaterialTexInfo? matInfo = null;
                if (!string.IsNullOrWhiteSpace(src.MaterialName))
                {
                    if (!texCache.TryGetValue(src.MaterialName, out matInfo)) { try { matInfo = _resolver.TryLoadMaterialTextures(src.MaterialName); } catch { matInfo = null; } texCache[src.MaterialName] = matInfo; }
                }
                subs[si] = new LoadedMeshData.Sub { Vertices = src.Vertices, Indices = src.Indices, MaterialName = src.MaterialName, TextureDds = matInfo?.DiffuseDds, SpecularDds = matInfo?.SpecularDds, NormalDds = matInfo?.NormalDds, AlphaBlend = matInfo?.HasAlpha ?? false };
            }
            meshCopy.SubMeshes = subs;
            Matrix4x4 transform = Matrix4x4.Identity;
            if (inst.WorldMatrix != null && inst.WorldMatrix.Length >= 16)
            {
                var m = inst.WorldMatrix;
                transform = new Matrix4x4(m[0],m[1],m[2],m[3],m[4],m[5],m[6],m[7],m[8],m[9],m[10],m[11],m[12],m[13],m[14],m[15]);
            }
            var c = System.Numerics.Vector3.Transform(meshCopy.Center, transform);
            scene.Items.Add(new LoadedScene.Item { Mesh = meshCopy, Transform = transform, WorldCenter = c, WorldRadius = meshCopy.Radius, LocalMin = meshCopy.LocalMin, LocalMax = meshCopy.LocalMax, Name = inst.EntityName });
        }
        if (scene.Items.Count > 0)
        {
            var min = new System.Numerics.Vector3(float.MaxValue); var maxv = new System.Numerics.Vector3(float.MinValue);
            foreach (var it in scene.Items) { min = System.Numerics.Vector3.Min(min, it.WorldCenter - new System.Numerics.Vector3(it.WorldRadius)); maxv = System.Numerics.Vector3.Max(maxv, it.WorldCenter + new System.Numerics.Vector3(it.WorldRadius)); }
            scene.Center = (min + maxv) * 0.5f;
            scene.Radius = (maxv - min).Length() * 0.5f;
            if (scene.Radius < 1f) scene.Radius = 1f;
        }
        return scene;
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void ClearScene_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ClearScene();
        try { MenuImportAni.IsEnabled = false; } catch { }
        Log("Scene cleared.");
    }

    private void ClearWorld_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ClearScene();
        _camera.Target = System.Numerics.Vector3.Zero;
        _camera.Distance = 25f;
        _camera.Yaw = 0.6f;
        _camera.Pitch = 0.4f;
        try { MenuImportAni.IsEnabled = false; } catch { }
        Log("World cleared.");
    }

    private void GizmoMove_Click(object sender, RoutedEventArgs e) { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Move; Log("Gizmo mode: Move"); }
    private void GizmoRotate_Click(object sender, RoutedEventArgs e) { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Rotate; Log("Gizmo mode: Rotate"); }
    private void GizmoScale_Click(object sender, RoutedEventArgs e) { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Scale; Log("Gizmo mode: Scale"); }

    private void ResetView_Click(object sender, RoutedEventArgs e)
    {
        Log("Reset view");
        var scene = MeshViewport.CurrentScene;
        if (scene != null)
        {
            _camera.Target = scene.Center;
            _camera.Distance = Math.Max(2f, scene.Radius * 2.2f);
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

    private void ShowLog_Click(object sender, RoutedEventArgs e) { LogPanel.Visibility = Visibility.Visible; DataPanel.Visibility = Visibility.Collapsed; }
    private void ShowData_Click(object sender, RoutedEventArgs e) { LogPanel.Visibility = Visibility.Collapsed; DataPanel.Visibility = Visibility.Visible; if (DataList.Items.Count == 0) DataBrowserRefresh_Click(sender, e); }

    private string? DataRootBoundary => _resolver.Roots.FirstOrDefault();

    private bool IsAtOrAboveDataRoot(string? path)
    {
        var root = DataRootBoundary;
        if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path)) return true;
        string p = System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar);
        string r = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar);
        return string.Equals(p, r, StringComparison.OrdinalIgnoreCase);
    }

    private void DataClearSearch_Click(object sender, RoutedEventArgs e)
    {
        DataFilterBox.Text = "";
        DataBrowserRefresh_Click(sender, e);
    }

    private void DataUp_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrEmpty(_dataCurrentDir)) return;
            if (IsAtOrAboveDataRoot(_dataCurrentDir)) return; // do not go above configured Data root
            var parent = System.IO.Directory.GetParent(_dataCurrentDir);
            if (parent == null) return;
            string parentPath = parent.FullName;
            var root = DataRootBoundary;
            if (!string.IsNullOrEmpty(root))
            {
                string p = System.IO.Path.GetFullPath(parentPath).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                string r = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                // block going above root
                if (!p.StartsWith(r, StringComparison.OrdinalIgnoreCase)) return;
            }
            _dataCurrentDir = parentPath;
            // keep search text (user asked to continue searching)
            DataBrowserRefresh_Click(sender, e);
        }
        catch (Exception ex) { Log("Data up error: " + ex.Message); }
    }

    private void DataBrowserRefresh_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _resolver.Paks = _paks;
            // ensure common sibling roots (compiledimage/material/mesh) are indexed
            try
            {
                foreach (var root in _resolver.Roots.ToList())
                {
                    var cur = new System.IO.DirectoryInfo(root);
                    for (int i = 0; i < 4 && cur != null; i++)
                    {
                        try
                        {
                            foreach (var sib in cur.GetDirectories())
                            {
                                string sn = sib.Name.ToLowerInvariant();
                                if (sn.Contains("material") || sn.Contains("image") || sn.Contains("texture") || sn.Contains("mesh") || sn.Contains("compiled") || sn.Contains("animation"))
                                    _resolver.AddRoot(sib.FullName);
                            }
                        } catch { }
                        cur = cur.Parent;
                    }
                }
            } catch { }
            _resolver.IndexRoots();
            string filter = (DataFilterBox.Text ?? "").Trim();
            DataList.Items.Clear();

            if (string.IsNullOrEmpty(_dataCurrentDir))
            {
                // start at configured data root(s)
                string? root = _resolver.Roots.FirstOrDefault();
                if (root != null && System.IO.Directory.Exists(root)) _dataCurrentDir = root;
            }

            if (string.IsNullOrEmpty(_dataCurrentDir) || !System.IO.Directory.Exists(_dataCurrentDir))
            {
                // fallback: show roots
                foreach (var r in _resolver.Roots)
                    DataList.Items.Add(new DataListItem { Name = System.IO.Path.GetFileName(r.TrimEnd(System.IO.Path.DirectorySeparatorChar)), Location = r, FullPath = r, IsFolder = true, Thumbnail = MakeTypeThumb("DIR") });
                DataPathText.Text = "(no data root)";
                Log("Data browser: no data root. Use Settings -> Add Data Folder...");
                return;
            }

            DataPathText.Text = _dataCurrentDir;
            int n = 0;
            // Back entry
            if (!IsAtOrAboveDataRoot(_dataCurrentDir))
            {
                var parent = System.IO.Directory.GetParent(_dataCurrentDir);
                if (parent != null)
                    DataList.Items.Add(new DataListItem { Name = "Back", Location = "UP", FullPath = parent.FullName, IsFolder = true, IsBack = true, Thumbnail = MakeBackThumb() });
            }

            // Global search mode: when filter is set, search whole catalog
            if (filter.Length > 0)
            {
                var roots = _resolver.Roots.ToList();
                if (roots.Count == 0 && !string.IsNullOrEmpty(_dataCurrentDir)) roots.Add(_dataCurrentDir);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var root in roots)
                {
                    if (!System.IO.Directory.Exists(root)) continue;
                    foreach (var file in System.IO.Directory.EnumerateFiles(root, "*.*", System.IO.SearchOption.AllDirectories))
                    {
                        string name = System.IO.Path.GetFileName(file);
                        if (name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!seen.Add(file)) continue;
                        var item = new DataListItem { Name = name, Location = System.IO.Path.GetExtension(name), FullPath = file, IsFolder = false };
                        item.Thumbnail = (n < 300) ? TryMakeThumbnail(name) : MakeTypeThumb(extLabel(name));
                        DataList.Items.Add(item);
                        n++; if (n > 3000) break;
                    }
                    if (n > 3000) break;
                }
                Log($"Data browser search: {n} items (filter='{filter}')");
                return;
            }

            Func<string,string> key = x => System.IO.Path.GetFileName(x) ?? "";
            Func<string,(int,int,int)> sortKey = x => {
                var nm = key(x);
                var ext = System.IO.Path.GetExtension(nm).ToLowerInvariant();
                bool isAnim = _dataCurrentDir != null && _dataCurrentDir.IndexOf("compiledanimation", StringComparison.OrdinalIgnoreCase) >= 0;
                int extOrder = 0;
                if (isAnim) extOrder = ext == ".xact" ? 0 : ext == ".xmot" ? 1 : 2;
                return (nm.StartsWith("_") ? 0 : 1, extOrder, 0);
            };
            // folders
            foreach (var dir in System.IO.Directory.EnumerateDirectories(_dataCurrentDir).OrderBy(x => { var nm = System.IO.Path.GetFileName(x) ?? ""; return (nm.StartsWith("_") ? 0 : 1, nm.ToLowerInvariant()); }))
            {
                string name = System.IO.Path.GetFileName(dir);
                DataList.Items.Add(new DataListItem { Name = name, Location = "DIR", FullPath = dir, IsFolder = true, Thumbnail = MakeTypeThumb("DIR") });
                n++; if (n > 5000) break;
            }
            // files
            bool animFolder = _dataCurrentDir.IndexOf("compiledanimation", StringComparison.OrdinalIgnoreCase) >= 0;
            var allFiles = System.IO.Directory.EnumerateFiles(_dataCurrentDir)
                .Select(x => {
                    var nm = System.IO.Path.GetFileName(x) ?? "";
                    var ext = System.IO.Path.GetExtension(nm).ToLowerInvariant();
                    int extOrder = animFolder ? (ext == ".xact" ? 0 : ext == ".xmot" ? 1 : 2) : 0;
                    return (path: x, nm: nm, ext: ext, sort: (pfx: nm.StartsWith("_") ? 0 : 1, extOrder, low: nm.ToLowerInvariant()));
                })
                .OrderBy(x => x.sort)
                .Take(animFolder ? 20000 : 8000)
                .ToList();

            if (animFolder)
            {
                // show xact first immediately, load xmot in background batches
                var xacts = allFiles.Where(f => f.ext == ".xact").ToList();
                var rest = allFiles.Where(f => f.ext != ".xact").ToList();
                foreach (var f in xacts)
                {
                    var item = new DataListItem { Name = f.nm, Location = f.ext, FullPath = f.path, IsFolder = false };
                    item.Thumbnail = (n < 300) ? TryMakeThumbnail(f.nm) : MakeTypeThumb(extLabel(f.nm));
                    DataList.Items.Add(item);
                    n++; if (n > 8000) break;
                }
                Log($"Data browser: {xacts.Count} xact shown, loading {rest.Count} more in background ({_dataCurrentDir})");
                var capturedDir = _dataCurrentDir;
                var capturedFilter = filter;
                int added = 0;
                void AddRestBatch(int start)
                {
                    try
                    {
                        if (!string.Equals(_dataCurrentDir, capturedDir, StringComparison.OrdinalIgnoreCase)) return;
                        if (!string.Equals((DataFilterBox.Text ?? "").Trim(), capturedFilter, StringComparison.OrdinalIgnoreCase)) return;
                        int batch = 0;
                        for (int i = start; i < rest.Count && batch < 250; i++, batch++)
                        {
                            var f = rest[i];
                            var item = new DataListItem { Name = f.nm, Location = f.ext, FullPath = f.path, IsFolder = false };
                            item.Thumbnail = (n < 300) ? TryMakeThumbnail(f.nm) : MakeTypeThumb(extLabel(f.nm));
                            DataList.Items.Add(item);
                            n++; added++;
                        }
                        if (start + batch < rest.Count)
                            Dispatcher.BeginInvoke(new Action(() => AddRestBatch(start + batch)), System.Windows.Threading.DispatcherPriority.Background);
                        else
                            Log($"Data browser: background load complete (+{added} items) in {capturedDir}");
                    }
                    catch (Exception ex) { Log("Data browser bg load error: " + ex.Message); }
                }
                Dispatcher.BeginInvoke(new Action(() => AddRestBatch(0)), System.Windows.Threading.DispatcherPriority.Background);
            }
            else
            {
                foreach (var f in allFiles)
                {
                    var item = new DataListItem { Name = f.nm, Location = f.ext, FullPath = f.path, IsFolder = false };
                    item.Thumbnail = (n < 300) ? TryMakeThumbnail(f.nm) : MakeTypeThumb(extLabel(f.nm));
                    DataList.Items.Add(item);
                    n++; if (n > 8000) break;
                }
                Log($"Data browser: {n} items in {_dataCurrentDir} (filter='{filter}')");
            }
        }
        catch (Exception ex) { Log("Data browser error: " + ex.Message); }
    }

    private void DataList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataList.SelectedItem is not DataListItem it) return;
        try
        {
            if (it.IsFolder && !string.IsNullOrEmpty(it.FullPath))
            {
                _dataCurrentDir = it.FullPath;
                // keep search when going back; clear when entering normal folder? user asked keep until cleared
                // but entering a folder with active global search is confusing; keep it.
                DataBrowserRefresh_Click(sender, e);
                return;
            }
            string? path = it.FullPath;
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
                path = _resolver.ResolveByName(it.Name);
            if (string.IsNullOrEmpty(path))
            {
                Log($"Data: cannot resolve path for {it.Name} ({it.Location})");
                return;
            }
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            Log($"Data open: {path}");
            if (ext == ".xcmsh" || ext == ".xact" || ext == ".xmac" || ext == "._xmac" || ext == ".xnvmsh")
                LoadMeshFile(path);
            else if (ext == ".xmot" || ext == "._xmot")
                ImportAniPath(path);
            else
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { Log("Data open error: " + ex.Message); }
    }

    private void ImportAniPath(string path)
    {
        try
        {
            Log($"Import ANI: {path}");
            var mot = XmotParser.Parse(path);
            Log($"ANI loaded: {System.IO.Path.GetFileName(path) ?? path} class={mot.MotionClass} joints={mot.Joints.Count}");
            var sb = new StringBuilder();
            sb.AppendLine($"File: {path}");
            sb.AppendLine($"MotionClass: {mot.MotionClass}");
            sb.AppendLine($"Joints: {mot.Joints.Count}");
            foreach (var j in mot.Joints.Take(60)) sb.AppendLine($"  {j.Name} p={j.ParentKeys.Count} c={j.ChildKeys.Count}");
            ShowTextWindow("ANI: " + (System.IO.Path.GetFileName(path) ?? string.Empty), sb.ToString());
        }
        catch (Exception ex) { Log("ANI import error: " + ex); MessageBox.Show(this, ex.ToString(), "ANI import error"); }
    }

    private sealed class DataListItem
    {
        public string Name { get; set; } = "";
        public string Location { get; set; } = "";
        public string? FullPath { get; set; }
        public bool IsFolder { get; set; }
        public bool IsBack { get; set; }
        public ImageSource? Thumbnail { get; set; }
        public override string ToString() => $"{Name}  [{Location}]";
    }

    private static ImageSource MakeBackThumb()
    {
        try
        {
            int w=64,h=64;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(50,50,55)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h), 6, 6);
                var geo = new StreamGeometry();
                using (var gc = geo.Open())
                {
                    gc.BeginFigure(new Point(42,18), false, false);
                    gc.LineTo(new Point(22,32), true, false);
                    gc.LineTo(new Point(42,46), true, false);
                }
                geo.Freeze();
                dc.DrawGeometry(null, new Pen(Brushes.LightGray, 3), geo);
                dc.DrawLine(new Pen(Brushes.LightGray, 3), new Point(22,32), new Point(46,32));
            }
            var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        catch { return MakeTypeThumb(".."); }
    }

    private ImageSource? TryMakeThumbnail(string name)
    {
        try
        {
            string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
            // texture/image preview (real)
            if (ext == ".ximg" || ext == "._ximg" || ext == ".dds")
            {
                byte[]? data = _resolver.ReadBytesByName(name);
                if (data == null) return MakeTypeThumb("IMG");
                byte[] dds = (ext == ".dds") ? data : XimgParser.Parse(data).Payload;
                return TryDecodeDdsThumb(dds) ?? MakeTypeThumb("IMG");
            }
            if (ext == ".tga" || ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp")
            {
                byte[]? data = _resolver.ReadBytesByName(name);
                if (data == null) return MakeTypeThumb("IMG");
                using var ms = new System.IO.MemoryStream(data);
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = ms; bmp.DecodePixelWidth = 96; bmp.EndInit(); bmp.Freeze();
                return bmp;
            }
            // materials - try to show diffuse texture thumbnail
            if (ext == ".xshmat" || ext == "._xmat" || ext == ".xmat")
            {
                var mat = _resolver.TryLoadMaterialTextures(name);
                if (mat?.DiffuseDds != null) return TryDecodeDdsThumb(mat.DiffuseDds) ?? MakeTypeThumb("MAT");
                return MakeTypeThumb("MAT");
            }
            // 3D previews are expensive; render only in Icons mode to avoid UI freeze on large folders
            bool iconsMode = false;
            try { iconsMode = BtnDataIcons.IsChecked == true; } catch { }
            if (ext == ".xcmsh" || ext == ".xnvmsh") return iconsMode ? (TryMakeMeshThumb(name) ?? MakeTypeThumb("MSH")) : MakeTypeThumb("MSH");
            if (ext == ".xact" || ext == ".xmac" || ext == "._xmac") return iconsMode ? (TryMakeMeshThumb(name) ?? MakeTypeThumb("ACT")) : MakeTypeThumb("ACT");
            if (ext == ".xmot" || ext == "._xmot") return MakePlayThumb();
            if (ext == ".pak") return MakeTypeThumb("PAK");
            return null;
        }
        catch { return MakeTypeThumb(extLabel(name)); }
    }

    private static string extLabel(string name)
    {
        var e = System.IO.Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
        return e.Length == 0 ? "?" : (e.Length > 3 ? e.Substring(0,3) : e);
    }

    private ImageSource? TryMakeMeshThumb(string name)
    {
        try
        {
            byte[]? bytes = _resolver.ReadBytesByName(name);
            if (bytes == null) return null;
            string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
            XmshData? mesh = null;
            bool thumbNeedsZUp = false;
            if (ext == ".xact" || ext == ".xmac" || ext == "._xmac")
            {
                try { mesh = XactParser.Parse(bytes, name); thumbNeedsZUp = mesh != null && mesh.SubMeshes.Count > 0; } catch { }
            }
            if (mesh == null || mesh.SubMeshes.Count == 0)
            {
                try { mesh = XmshParser.Parse(bytes); thumbNeedsZUp = false; } catch { }
            }
            if ((mesh == null || mesh.SubMeshes.Count == 0) && (ext == ".xact" || ext == ".xmac" || ext == "._xmac"))
            {
                try { mesh = ToXmshData(XactGeometryParser.Parse(bytes, name)); thumbNeedsZUp = mesh != null && mesh.SubMeshes.Count > 0; } catch { }
            }
            if (mesh == null || mesh.SubMeshes.Count == 0) return null;
            if (thumbNeedsZUp) { try { XmshParser.ApplyZUpTransform(mesh); } catch { } }


            // bounds
            var min = new System.Numerics.Vector3(float.MaxValue); var max = new System.Numerics.Vector3(float.MinValue);
            int totalTris = 0;
            foreach (var sm in mesh.SubMeshes)
            {
                for (int i=0; i+2 < sm.Positions.Count; i+=3)
                {
                    var v = new System.Numerics.Vector3(sm.Positions[i], sm.Positions[i+1], sm.Positions[i+2]);
                    min = System.Numerics.Vector3.Min(min, v); max = System.Numerics.Vector3.Max(max, v);
                }
                totalTris += sm.Indices.Count / 3;
            }
            if (totalTris == 0) return null;
            var center = (min+max)*0.5f; float radius = Math.Max(0.001f, (max-min).Length()*0.5f);
            try { if (DataList.Items.Count < 60) Log($"Thumb: {name} min={min} max={max} radius={radius:0.##} tris={totalTris}"); } catch { }

            // camera like reset focus: look at center, fit whole mesh (orthographic fit)
            float yaw = 0.6f, pitch = 0.4f;
            float cp = (float)Math.Cos(pitch), sp = (float)Math.Sin(pitch);
            float cy = (float)Math.Cos(yaw), sy = (float)Math.Sin(yaw);
            var forward = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(-cp*cy, -cp*sy, -sp));
            // same as camera: eye = center + dir*dist, forward = center-eye
            var dir = new System.Numerics.Vector3(cp*cy, cp*sy, sp);
            var eyeDir = System.Numerics.Vector3.Normalize(dir);
            var right = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(-eyeDir, new System.Numerics.Vector3(0,0,1)));
            var up = System.Numerics.Vector3.Cross(right, -eyeDir);

            int W=128,H=128;
            var buf = new byte[W*H*4];
            var zbuf = new float[W*H];
            for(int i=0;i<zbuf.Length;i++) zbuf[i]=float.MaxValue;
            for(int y=0;y<H;y++) for(int x=0;x<W;x++){ int o=(y*W+x)*4; buf[o]=45; buf[o+1]=45; buf[o+2]=48; buf[o+3]=255; }

            // compute fit scale from projected bounds
            float minX=float.MaxValue,maxX=float.MinValue,minY=float.MaxValue,maxY=float.MinValue;
            foreach (var sm in mesh.SubMeshes)
            {
                var pos=sm.Positions;
                for(int i=0;i+2<pos.Count;i+=3)
                {
                    var p = new System.Numerics.Vector3(pos[i],pos[i+1],pos[i+2]) - center;
                    float x = System.Numerics.Vector3.Dot(p,right);
                    float y = System.Numerics.Vector3.Dot(p,up);
                    if (x<minX) minX=x; if (x>maxX) maxX=x;
                    if (y<minY) minY=y; if (y>maxY) maxY=y;
                }
            }
            float extX = Math.Max(0.001f, maxX-minX);
            float extY = Math.Max(0.001f, maxY-minY);
            float scale = Math.Min((W*0.82f)/extX, (H*0.82f)/extY);
            float midX = (minX+maxX)*0.5f;
            float midY = (minY+maxY)*0.5f;

            System.Numerics.Vector2 Project(System.Numerics.Vector3 p, out float z)
            {
                var d = p - center;
                float x = System.Numerics.Vector3.Dot(d,right) - midX;
                float y = System.Numerics.Vector3.Dot(d,up) - midY;
                z = System.Numerics.Vector3.Dot(d, -eyeDir) + radius * 4f; // depth bias so whole mesh is in front
                return new System.Numerics.Vector2(W*0.5f + x*scale, H*0.5f - y*scale);
            }

            foreach (var sm in mesh.SubMeshes)
            {
                // try load texture (same logic as scene import)
                byte[]? texPixels = null; int tw=0, th=0;
                try
                {
                    string matName = (sm.MaterialName ?? "").Trim().TrimEnd('_');
                    var texDds = _resolver.TryLoadTextureDdsForMaterial(sm.MaterialName);
                    if ((texDds == null || texDds.Length == 0) && matName != (sm.MaterialName ?? ""))
                        texDds = _resolver.TryLoadTextureDdsForMaterial(matName);
                    if (texDds == null || texDds.Length == 0)
                    {
                        string baseName = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(matName));
                        if (string.IsNullOrWhiteSpace(baseName)) baseName = System.IO.Path.GetFileNameWithoutExtension(matName);
                        texDds = _resolver.TryLoadTextureByBaseName(baseName);
                    }
                    if (texDds == null || texDds.Length == 0)
                    {
                        var fuzzy = _resolver.ResolveByNameContains(matName);
                        if (fuzzy != null)
                        {
                            var mat2 = _resolver.TryLoadMaterialTextures(System.IO.Path.GetFileName(fuzzy));
                            texDds = mat2?.DiffuseDds;
                            if (texDds == null) texDds = _resolver.TryLoadTextureDdsForMaterial(System.IO.Path.GetFileName(fuzzy));
                        }
                    }
                    if ((texDds == null || texDds.Length == 0) && !string.IsNullOrWhiteSpace(name))
                    {
                        string meshBase = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(name));
                        texDds = _resolver.TryLoadTextureByBaseName(meshBase);
                    }
                    if (texDds != null && texDds.Length > 0)
                        TryDecodeDdsPixels(texDds, out texPixels, out tw, out th);
                } catch { texPixels = null; }

                var pos = sm.Positions;
                var uvs = sm.Uvws;
                var idx = sm.Indices;
                for (int i=0; i+2 < idx.Count; i+=3)
                {
                    int ia=(int)idx[i], ib=(int)idx[i+1], ic=(int)idx[i+2];
                    if ((ia*3+2)>=pos.Count || (ib*3+2)>=pos.Count || (ic*3+2)>=pos.Count) continue;
                    var a = new System.Numerics.Vector3(pos[ia*3],pos[ia*3+1],pos[ia*3+2]);
                    var b = new System.Numerics.Vector3(pos[ib*3],pos[ib*3+1],pos[ib*3+2]);
                    var c = new System.Numerics.Vector3(pos[ic*3],pos[ic*3+1],pos[ic*3+2]);
                    var n = System.Numerics.Vector3.Cross(b-a, c-a);
                    float nl = n.Length(); if (nl < 1e-6f) continue; n/=nl;
                    float shade = Math.Abs(System.Numerics.Vector3.Dot(n, System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0.4f,0.3f,1f))));
                    shade = 0.35f + 0.65f*shade;
                    var p0 = Project(a, out float z0);
                    var p1 = Project(b, out float z1);
                    var p2 = Project(c, out float z2);
                    if (z0<=0.0001f||z1<=0.0001f||z2<=0.0001f) continue;
                    int minx = Math.Max(0, (int)MathF.Floor(Math.Min(p0.X, Math.Min(p1.X, p2.X))));
                    int maxx = Math.Min(W-1, (int)MathF.Ceiling(Math.Max(p0.X, Math.Max(p1.X, p2.X))));
                    int miny = Math.Max(0, (int)MathF.Floor(Math.Min(p0.Y, Math.Min(p1.Y, p2.Y))));
                    int maxy = Math.Min(H-1, (int)MathF.Ceiling(Math.Max(p0.Y, Math.Max(p1.Y, p2.Y))));
                    float denom = (p1.Y-p2.Y)*(p0.X-p2.X) + (p2.X-p1.X)*(p0.Y-p2.Y);
                    if (Math.Abs(denom) < 1e-5f) continue;
                    float ua=0,va=0,ub=0,vb=0,uc=0,vc=0;
                    if (uvs != null && (ia*3+1) < uvs.Count && (ib*3+1) < uvs.Count && (ic*3+1) < uvs.Count)
                    { ua=uvs[ia*3]; va=uvs[ia*3+1]; ub=uvs[ib*3]; vb=uvs[ib*3+1]; uc=uvs[ic*3]; vc=uvs[ic*3+1]; }
                    for (int py=miny;py<=maxy;py++)
                    for (int px=minx;px<=maxx;px++)
                    {
                        float pxx=px+0.5f, pyy=py+0.5f;
                        float w0=((p1.Y-p2.Y)*(pxx-p2.X) + (p2.X-p1.X)*(pyy-p2.Y))/denom;
                        float w1=((p2.Y-p0.Y)*(pxx-p2.X) + (p0.X-p2.X)*(pyy-p2.Y))/denom;
                        float w2=1f-w0-w1;
                        if (w0<0||w1<0||w2<0) continue;
                        float z = 1f/(w0/Math.Max(0.01f,z0)+w1/Math.Max(0.01f,z1)+w2/Math.Max(0.01f,z2));
                        int idxx=py*W+px;
                        if (z >= zbuf[idxx]) continue;
                        zbuf[idxx]=z;
                        byte rr=(byte)(140*shade), gg=(byte)(155*shade), bb=(byte)(170*shade);
                        if (texPixels != null && tw > 0 && th > 0)
                        {
                            float uu = ua*w0 + ub*w1 + uc*w2;
                            float vv = va*w0 + vb*w1 + vc*w2;
                            int tx = ((int)(uu*tw) % tw + tw) % tw;
                            int ty = ((int)(vv*th) % th + th) % th;
                            int to = (ty*tw + tx)*4;
                            if (to+3 < texPixels.Length)
                            { bb = (byte)(texPixels[to+0]*shade); gg = (byte)(texPixels[to+1]*shade); rr = (byte)(texPixels[to+2]*shade); }
                        }
                        int o=idxx*4; buf[o]=bb; buf[o+1]=gg; buf[o+2]=rr; buf[o+3]=255;
                    }
                }
            }
            var bmp = BitmapSource.Create(W,H,96,96, PixelFormats.Bgra32, null, buf, W*4);
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private static bool TryDecodeDdsPixels(byte[] dds, out byte[]? pixels, out int width, out int height)
    {
        pixels = null; width = height = 0;
        try
        {
            if (dds == null || dds.Length < 128) return false;
            if (dds[0] != 'D' || dds[1] != 'D' || dds[2] != 'S' || dds[3] != ' ') return false;
            height = BitConverter.ToInt32(dds, 12);
            width = BitConverter.ToInt32(dds, 16);
            int mipMapCount = BitConverter.ToInt32(dds, 28);
            int pfFlags = BitConverter.ToInt32(dds, 80);
            uint fourCC = BitConverter.ToUInt32(dds, 84);
            int rgbBitCount = BitConverter.ToInt32(dds, 88);
            int rMask = BitConverter.ToInt32(dds, 92);
            int gMask = BitConverter.ToInt32(dds, 96);
            int bMask = BitConverter.ToInt32(dds, 100);
            int aMask = BitConverter.ToInt32(dds, 104);
            int headerSize = 128;
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096) return false;

            // DX10 extended header
            uint dxgiFormat = 0;
            if ((pfFlags & 0x4) != 0 && fourCC == 0x30315844) // 'DX10'
            {
                if (dds.Length < 148) return false;
                dxgiFormat = BitConverter.ToUInt32(dds, 128);
                headerSize = 148;
            }

            bool isUncompressed = (pfFlags & 0x40) != 0;
            pixels = new byte[width * height * 4];

            if (isUncompressed && rgbBitCount == 32)
            {
                int stride = width * 4;
                int needed = headerSize + stride * height;
                if (dds.Length < needed) return false;
                Buffer.BlockCopy(dds, headerSize, pixels, 0, stride * height);
                // convert to BGRA if needed
                if (rMask == 0x000000FF && gMask == 0x0000FF00 && bMask == 0x00FF0000)
                    for (int i = 0; i < pixels.Length; i += 4) { byte r = pixels[i]; pixels[i] = pixels[i+2]; pixels[i+2] = r; }
                return true;
            }

            // compressed formats
            bool isDxt1 = ((pfFlags & 0x4) != 0 && (fourCC == 0x31545844)) || dxgiFormat == 71 || dxgiFormat == 72; // DXT1 / BC1
            bool isDxt3 = ((pfFlags & 0x4) != 0 && (fourCC == 0x33545844)) || dxgiFormat == 74; // DXT3 / BC2
            bool isDxt5 = ((pfFlags & 0x4) != 0 && (fourCC == 0x35545844)) || dxgiFormat == 77 || dxgiFormat == 78; // DXT5 / BC3

            if (isDxt1 || isDxt3 || isDxt5)
            {
                int blockSize = isDxt1 ? 8 : 16;
                int blocksWide = Math.Max(1, (width + 3) / 4);
                int blocksHigh = Math.Max(1, (height + 3) / 4);
                int needed = headerSize + blocksWide * blocksHigh * blockSize;
                if (dds.Length < needed) return false;
                int p = headerSize;
                for (int by = 0; by < blocksHigh; by++)
                for (int bx = 0; bx < blocksWide; bx++)
                {
                    int blockOff = p; p += blockSize;
                    byte[] colors = new byte[16]; // 4 colors * 4 bytes BGRA
                    int cOff = blockOff;
                    if (isDxt3 || isDxt5) cOff += 8; // skip alpha block for color decode position
                    ushort c0 = BitConverter.ToUInt16(dds, cOff);
                    ushort c1 = BitConverter.ToUInt16(dds, cOff + 2);
                    Decode565(c0, colors, 0);
                    Decode565(c1, colors, 4);
                    if (isDxt1 && c0 <= c1)
                    {
                        colors[8] = (byte)((colors[0]+colors[4])/2); colors[9] = (byte)((colors[1]+colors[5])/2); colors[10] = (byte)((colors[2]+colors[6])/2); colors[11] = 255;
                        colors[12] = 0; colors[13] = 0; colors[14] = 0; colors[15] = 0;
                    }
                    else
                    {
                        colors[8] = (byte)((2*colors[0]+colors[4])/3); colors[9] = (byte)((2*colors[1]+colors[5])/3); colors[10] = (byte)((2*colors[2]+colors[6])/3); colors[11] = 255;
                        colors[12] = (byte)((colors[0]+2*colors[4])/3); colors[13] = (byte)((colors[1]+2*colors[5])/3); colors[14] = (byte)((colors[2]+2*colors[6])/3); colors[15] = 255;
                    }
                    uint code = BitConverter.ToUInt32(dds, cOff + 4);

                    // alpha
                    byte[] alpha = new byte[16];
                    for (int i=0;i<16;i++) alpha[i]=255;
                    if (isDxt3)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            byte ab = dds[blockOff + i];
                            alpha[i*2] = (byte)((ab & 0x0F) * 17);
                            alpha[i*2+1] = (byte)(((ab >> 4) & 0x0F) * 17);
                        }
                    }
                    else if (isDxt5)
                    {
                        byte a0 = dds[blockOff]; byte a1 = dds[blockOff+1];
                        byte[] at = new byte[8];
                        at[0]=a0; at[1]=a1;
                        if (a0 > a1) { for(int i=2;i<8;i++) at[i]=(byte)(((8-i)*a0 + (i-1)*a1)/7); }
                        else { for(int i=2;i<6;i++) at[i]=(byte)(((6-i)*a0 + (i-1)*a1)/5); at[6]=0; at[7]=255; }
                        ulong aidx = 0;
                        for (int i=0;i<6;i++) aidx |= ((ulong)dds[blockOff+2+i]) << (8*i);
                        for (int i=0;i<16;i++) alpha[i] = at[(int)((aidx >> (3*i)) & 7)];
                    }

                    for (int py = 0; py < 4; py++)
                    for (int px = 0; px < 4; px++)
                    {
                        int x = bx*4+px; int y = by*4+py;
                        if (x >= width || y >= height) continue;
                        int ci = (int)((code >> (2*(4*py+px))) & 3);
                        int dst = (y*width + x)*4;
                        pixels[dst+0] = colors[ci*4+0];
                        pixels[dst+1] = colors[ci*4+1];
                        pixels[dst+2] = colors[ci*4+2];
                        pixels[dst+3] = isDxt1 ? colors[ci*4+3] : alpha[py*4+px];
                    }
                }
                return true;
            }

            return false;
        }
        catch { pixels = null; width = height = 0; return false; }
    }

    private static void Decode565(ushort c, byte[] dst, int o)
    {
        int r = (c >> 11) & 31;
        int g = (c >> 5) & 63;
        int b = c & 31;
        dst[o+2] = (byte)((r<<3)|(r>>2));
        dst[o+1] = (byte)((g<<2)|(g>>4));
        dst[o+0] = (byte)((b<<3)|(b>>2));
        dst[o+3] = 255;
    }

    private static ImageSource? TryDecodeDdsThumb(byte[] dds)
    {
        try
        {
            if (!TryDecodeDdsPixels(dds, out var pixels, out int width, out int height) || pixels == null) return null;
            int stride = width * 4;
            var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            bmp.Freeze();
            double scale = 96.0 / Math.Max(width, height);
            var scaled = new TransformedBitmap(bmp, new ScaleTransform(scale, scale));
            scaled.Freeze();
            return scaled;
        }
        catch { return null; }
    }

    private static ImageSource MakeAxisIcon(MeshViewport.GizmoModeKind mode)
    {
        int w=24,h=24;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(35,35,35)), null, new Rect(0,0,w,h), 3,3);
            var p0 = new Point(5,18);
            var px = new Point(20,18);
            var py = new Point(5,4);
            var pz = new Point(13,12);
            Pen rx = new Pen(Brushes.IndianRed, 2.0);
            Pen gy = new Pen(Brushes.MediumSeaGreen, 2.0);
            Pen bz = new Pen(Brushes.CornflowerBlue, 2.0);
            dc.DrawLine(rx, p0, px); dc.DrawLine(gy, p0, py); dc.DrawLine(bz, p0, pz);
            void Arrow(Point tip, System.Windows.Vector dir, Brush b)
            {
                double len=Math.Sqrt(dir.X*dir.X+dir.Y*dir.Y); if(len<0.001) return;
                dir/=len; var n=new System.Windows.Vector(-dir.Y,dir.X);
                var a=tip-dir*4+n*2.2; var c=tip-dir*4-n*2.2;
                var geo=new StreamGeometry(); using(var gc=geo.Open()){ gc.BeginFigure(tip,true,true); gc.LineTo(a,true,false); gc.LineTo(c,true,false);} geo.Freeze(); dc.DrawGeometry(b,null,geo);
            }
            if (mode == MeshViewport.GizmoModeKind.Move)
            {
                Arrow(px, new System.Windows.Vector(1,0), Brushes.IndianRed);
                Arrow(py, new System.Windows.Vector(0,-1), Brushes.MediumSeaGreen);
                Arrow(pz, new System.Windows.Vector(1,-1), Brushes.CornflowerBlue);
            }
            else if (mode == MeshViewport.GizmoModeKind.Scale)
            {
                dc.DrawRectangle(Brushes.IndianRed,null,new Rect(px.X-2,px.Y-2,4,4));
                dc.DrawRectangle(Brushes.MediumSeaGreen,null,new Rect(py.X-2,py.Y-2,4,4));
                dc.DrawRectangle(Brushes.CornflowerBlue,null,new Rect(pz.X-2,pz.Y-2,4,4));
            }
            else
            {
                dc.DrawEllipse(null, new Pen(Brushes.IndianRed,1.6), new Point(12,12), 7,4);
                dc.DrawEllipse(null, new Pen(Brushes.MediumSeaGreen,1.2), new Point(12,12), 4,7);
            }
        }
        var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
        rtb.Render(dv); rtb.Freeze(); return rtb;
    }

    private void GizmoResetTransform_Click(object sender, RoutedEventArgs e)
    {
        var sc = MeshViewport.CurrentScene;
        if (sc == null || sc.SelectedIndex < 0 || sc.SelectedIndex >= sc.Items.Count) return;
        var it = sc.Items[sc.SelectedIndex];
        _undo.Push((sc.SelectedIndex, it.Transform, System.Numerics.Matrix4x4.Identity, it.WorldCenter, it.Mesh.Center));
        _redo.Clear();
        it.Transform = System.Numerics.Matrix4x4.Identity;
        it.WorldCenter = it.Mesh.Center;
        Log("Transform reset to identity");
    }

    private static ImageSource MakeCrossIcon()
    {
        int w=20,h=20;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(180,40,40)), null, new Rect(0,0,w,h), 3,3);
            var pen = new Pen(Brushes.White, 2.2);
            dc.DrawLine(pen, new Point(5,5), new Point(15,15));
            dc.DrawLine(pen, new Point(15,5), new Point(5,15));
        }
        var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
        rtb.Render(dv); rtb.Freeze(); return rtb;
    }

    private static ImageSource MakePlayThumb()
    {
        try
        {
            int w=64,h=64;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h), 6, 6);
                var tri = new StreamGeometry();
                using (var gc = tri.Open())
                {
                    gc.BeginFigure(new Point(22,18), true, true);
                    gc.LineTo(new Point(46,32), true, false);
                    gc.LineTo(new Point(22,46), true, false);
                }
                tri.Freeze();
                dc.DrawGeometry(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,200,120)), null, tri);
            }
            var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        catch { return MakeTypeThumb("ANI"); }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource> _typeThumbCache = new();
    private static ImageSource MakeTypeThumb(string label)
    {
        if (_typeThumbCache.TryGetValue(label, out var cached)) return cached;
        var img = MakeTypeThumbCore(label);
        _typeThumbCache[label] = img;
        return img;
    }
    private static ImageSource MakeTypeThumbCore(string label)
    {
        try
        {
            int w=64,h=64;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(55,55,60)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h), 6, 6);
                var ft = new FormattedText(label, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 14, Brushes.White, 1.0);
                dc.DrawText(ft, new Point((w-ft.Width)/2, (h-ft.Height)/2));
            }
            var rtb = new RenderTargetBitmap(w,h,96,96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze(); return rtb;
        }
        catch { return null; }
    }

    private void DataViewMode_Click(object sender, RoutedEventArgs e)
    {
        bool icons = BtnDataIcons.IsChecked == true;
        if (icons)
        {
            DataList.ItemsPanel = CreateItemsPanelTemplate("WrapPanel");
            DataList.ItemTemplate = CreateIconTemplate();
        }
        else
        {
            var sp = new FrameworkElementFactory(typeof(VirtualizingStackPanel));
            DataList.ItemsPanel = new ItemsPanelTemplate(sp);
            DataList.ItemTemplate = CreateListTemplate();
        }
        // auto refresh when switching view
        try { DataBrowserRefresh_Click(sender, e); } catch { }
    }

    private static ItemsPanelTemplate CreateItemsPanelTemplate(string type)
    {
        var t = new ItemsPanelTemplate();
        if (type == "WrapPanel")
        {
            var f = new FrameworkElementFactory(typeof(WrapPanel));
            f.SetValue(WrapPanel.IsItemsHostProperty, true);
            t.VisualTree = f;
        }
        return t;
    }

    private static DataTemplate CreateListTemplate()
    {
        var sp = new FrameworkElementFactory(typeof(StackPanel));
        sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        sp.SetValue(StackPanel.MarginProperty, new Thickness(2));
        var img = new FrameworkElementFactory(typeof(System.Windows.Controls.Image));
        img.SetBinding(System.Windows.Controls.Image.SourceProperty, new System.Windows.Data.Binding("Thumbnail"));
        img.SetValue(System.Windows.Controls.Image.WidthProperty, 32.0);
        img.SetValue(System.Windows.Controls.Image.HeightProperty, 32.0);
        img.SetValue(System.Windows.Controls.Image.MarginProperty, new Thickness(0,0,6,0));
        img.SetValue(System.Windows.Controls.Image.StretchProperty, Stretch.Uniform);
        sp.AppendChild(img);
        var tb = new FrameworkElementFactory(typeof(TextBlock));
        tb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
        tb.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        tb.SetValue(TextBlock.ForegroundProperty, Brushes.LightGray);
        sp.AppendChild(tb);
        return new DataTemplate { VisualTree = sp };
    }

    private static DataTemplate CreateIconTemplate()
    {
        var sp = new FrameworkElementFactory(typeof(StackPanel));
        sp.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);
        sp.SetValue(StackPanel.MarginProperty, new Thickness(4));
        sp.SetValue(StackPanel.WidthProperty, 96.0);
        var img = new FrameworkElementFactory(typeof(System.Windows.Controls.Image));
        img.SetBinding(System.Windows.Controls.Image.SourceProperty, new System.Windows.Data.Binding("Thumbnail"));
        img.SetValue(System.Windows.Controls.Image.WidthProperty, 80.0);
        img.SetValue(System.Windows.Controls.Image.HeightProperty, 80.0);
        img.SetValue(System.Windows.Controls.Image.StretchProperty, Stretch.Uniform);
        sp.AppendChild(img);
        var tb = new FrameworkElementFactory(typeof(TextBlock));
        tb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
        tb.SetValue(TextBlock.ForegroundProperty, Brushes.LightGray);
        tb.SetValue(TextBlock.FontSizeProperty, 10.0);
        tb.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        tb.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
        sp.AppendChild(tb);
        return new DataTemplate { VisualTree = sp };
    }

    private void ToggleTextures_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowTextures = BtnTex.IsChecked == true;
        Log("Textures: " + (MeshViewport.ShowTextures ? "ON" : "OFF"));
    }
    private void ToggleBBox_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowBBox = BtnBBox.IsChecked == true;
        Log("BBox: " + (MeshViewport.ShowBBox ? "ON" : "OFF"));
    }
    private void ToggleWireframe_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowWireframe = BtnWire.IsChecked == true;
        Log("Wireframe: " + (MeshViewport.ShowWireframe ? "ON" : "OFF"));
    }
    private void ToggleGizmo_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowGizmo = BtnGizmo.IsChecked == true;
        try { GizmoModePanel.Visibility = MeshViewport.ShowGizmo ? Visibility.Visible : Visibility.Collapsed; } catch { }
        Log("Gizmo: " + (MeshViewport.ShowGizmo ? "ON" : "OFF"));
    }

    private static XmshData ToXmshData(XactMeshData act)
    {
        var mesh = new XmshData();
        foreach (var s in act.SubMeshes)
        {
            var sm = new XmshData.SubMesh();
            sm.MaterialName = s.MaterialName; sm.Positions.AddRange(s.Positions); sm.Uvws.AddRange(s.Uvws); sm.Indices.AddRange(s.Indices);
            mesh.SubMeshes.Add(sm);
        }
        return mesh;
    }

    private static LoadedMeshData BuildLoadedMesh(XmshData mesh)
    {
        var data = new LoadedMeshData();
        var subs = new List<LoadedMeshData.Sub>(mesh.SubMeshes.Count);
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        bool hasPos = false;
        foreach (var sm in mesh.SubMeshes)
        {
            int vcount = sm.Positions.Count / 3;
            if (vcount == 0 || sm.Indices.Count == 0) continue;
            var verts = new VertexPositionNormalTexture[vcount];
            for (int i = 0; i < vcount; i++)
            {
                int o = i * 3;
                var p = new Vector3(sm.Positions[o], sm.Positions[o + 1], sm.Positions[o + 2]);
                var uv = i * 3 < sm.Uvws.Count ? new Vector2(sm.Uvws[i * 3], sm.Uvws[i * 3 + 1]) : Vector2.Zero;
                verts[i] = new VertexPositionNormalTexture(p, Vector3.UnitY, uv);
                min = Vector3.Min(min, p); max = Vector3.Max(max, p); hasPos = true;
            }
            var normals = new Vector3[vcount];
            for (int i = 0; i + 2 < sm.Indices.Count; i += 3)
            {
                int ia = (int)sm.Indices[i]; int ib = (int)sm.Indices[i + 1]; int ic = (int)sm.Indices[i + 2];
                if ((uint)ia >= (uint)vcount || (uint)ib >= (uint)vcount || (uint)ic >= (uint)vcount) continue;
                Vector3 a = verts[ia].Position; Vector3 b = verts[ib].Position; Vector3 c = verts[ic].Position;
                Vector3 n = Vector3.Cross(b - a, c - a); float len = n.Length(); if (len > 1e-8f) n /= len; else n = Vector3.UnitY;
                normals[ia] += n; normals[ib] += n; normals[ic] += n;
            }
            for (int i = 0; i < vcount; i++) { var n = normals[i]; float len = n.Length(); n = len > 1e-8f ? n / len : Vector3.UnitY; verts[i] = new VertexPositionNormalTexture(verts[i].Position, n, verts[i].TextureCoordinate); }
            subs.Add(new LoadedMeshData.Sub { Vertices = verts, Indices = sm.Indices.ToArray(), MaterialName = sm.MaterialName });
        }
        data.SubMeshes = subs.ToArray();
        if (hasPos) { data.LocalMin = min; data.LocalMax = max; data.Center = (min + max) * 0.5f; var extv = max - min; data.Radius = Math.Max(extv.X, Math.Max(extv.Y, extv.Z)) * 0.5f; if (data.Radius < 0.0001f) data.Radius = 1f; }
        return data;
    }

    private void BindTextures(string meshPath, LoadedMeshData mesh)
    {
        try
        {
            _resolver.Paks = _paks;
            string? dir = Path.GetDirectoryName(meshPath);
            if (dir != null)
            {
                _resolver.AddRoot(dir);
                var cur = new DirectoryInfo(dir);
                for (int i = 0; i < 6 && cur != null; i++)
                {
                    bool isDriveRoot = cur.Parent == null;
                    if (!isDriveRoot) _resolver.AddRoot(cur.FullName);
                    try
                    {
                        foreach (var sib in cur.GetDirectories())
                        {
                            string n = sib.Name.ToLowerInvariant();
                            if (n.Contains("material") || n.Contains("image") || n.Contains("texture") || n.Contains("mesh") || n.Contains("compiled") || n.Equals("data", StringComparison.OrdinalIgnoreCase))
                                _resolver.AddRoot(sib.FullName);
                        }
                    }
                    catch { /* access denied etc */ }
                    cur = isDriveRoot ? null : cur.Parent;
                }
            }
            _resolver.IndexRoots();
            int bound = 0;
            string meshBase = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(Path.GetFileName(meshPath) ?? ""));
            foreach (var sm in mesh.SubMeshes)
            {
                string matName = (sm.MaterialName ?? "").Trim().TrimEnd('_');
                var tex = _resolver.TryLoadTextureDdsForMaterial(sm.MaterialName);
                if ((tex == null || tex.Length == 0) && matName != (sm.MaterialName ?? "")) tex = _resolver.TryLoadTextureDdsForMaterial(matName);
                if (tex == null || tex.Length == 0)
                {
                    string baseName = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(matName));
                    if (string.IsNullOrWhiteSpace(baseName)) baseName = Path.GetFileNameWithoutExtension(matName);
                    tex = _resolver.TryLoadTextureByBaseName(baseName);
                    if (tex != null && tex.Length > 0) Log($"  texture fallback by basename: {baseName}");
                }
                if (tex == null || tex.Length == 0)
                {
                    var fuzzy = _resolver.ResolveByNameContains(matName);
                    if (fuzzy != null)
                    {
                        Log($"  fuzzy material match: {matName} -> {fuzzy}");
                        var mat2 = _resolver.TryLoadMaterialTextures(System.IO.Path.GetFileName(fuzzy));
                        tex = mat2?.DiffuseDds;
                        if (tex == null) tex = _resolver.TryLoadTextureDdsForMaterial(System.IO.Path.GetFileName(fuzzy));
                    }
                }
                if ((tex == null || tex.Length == 0) && !string.IsNullOrWhiteSpace(meshBase))
                {
                    tex = _resolver.TryLoadTextureByBaseName(meshBase);
                    if (tex != null && tex.Length > 0) Log($"  texture fallback by mesh basename: {meshBase}");
                }
                if (tex != null && tex.Length > 0) { sm.TextureDds = tex; bound++; Log($"  texture bound: {sm.MaterialName}"); }
                else
                {
                    string? matPath = _resolver.ResolveByName(sm.MaterialName);
                    string hints = "";
                    try
                    {
                        var matBytes = _resolver.ReadBytesByName(sm.MaterialName);
                        if (matBytes != null)
                        {
                            var md = GenomeWorldEditor.Dx11.Formats.Mesh.XshmatParser.Parse(matBytes);
                            hints = $" diff='{md.DiffuseTexture}' hints={md.TextureHints.Count} strings={md.Strings.Count}";
                            if (md.TextureHints.Count > 0) hints += " first='" + md.TextureHints[0] + "'";
                        }
                    }
                    catch { }
                    Log($"  texture not found for material: {sm.MaterialName} (matResolved={(matPath ?? "null")}){hints}");
                }
            }
            Log($"Textures bound: {bound}/{mesh.SubMeshes.Length} (roots={_resolver.Roots.Count} paks={_paks.Paks.Count})");
        }
        catch (Exception ex) { Log("BindTextures error: " + ex.Message); }
    }

    private static void ShowTextWindow(string title, string text)
    {
        var w = new Window { Title = title, Width = 1000, Height = 700, Owner = Application.Current?.MainWindow };
        w.Content = new TextBox { Text = text, IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas"), TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(8) };
        w.Show();
    }
}
