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
    private readonly DemoScene _demoWorld = new();
    private readonly DemoScene _demoAnim = new();
    private readonly DemoScene _demoViewer = new();
    private IRenderer _rendererWorld = null!;
    private IRenderer _rendererAnim = null!;
    private IRenderer _rendererViewer = null!;
    private IDrawTarget drawTarget => ActiveDrawTarget;
    private IRenderer renderer => ActiveRenderer;
    private CameraSettings _camera;

    private IDrawTarget ActiveDrawTarget => _activeTab == "anim" ? _demoAnim.DrawTarget : _activeTab == "viewer" ? _demoViewer.DrawTarget : _demoWorld.DrawTarget;
    private IRenderer ActiveRenderer => _activeTab == "anim" ? _rendererAnim : _activeTab == "viewer" ? _rendererViewer : _rendererWorld;
    private CameraSettings ActiveCamera => _activeTab == "anim" ? _demoAnim.Camera : _activeTab == "viewer" ? _demoViewer.Camera : _demoWorld.Camera;
    private ViewportContext ActiveContext => _activeTab == "anim" ? _demoAnim.Context : _activeTab == "viewer" ? _demoViewer.Context : _demoWorld.Context;
    private readonly DispatcherTimer frameTimer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
    private XmotData? _currentMotion;
    private float _animTime;
    private float _animSpeed = 1f;
    private bool _animPlaying;
    private bool _animBrowserReady;
    private int _animBrowserGen;
    private string _animLibEmpty = "";
    private List<string> _animActorFiles = new();
    private readonly System.Collections.Generic.HashSet<string> _animExpanded = new(System.StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<string>> _animClipsBySpecies = new(System.StringComparer.OrdinalIgnoreCase);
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
    private AssetImportService? _assetImport;
    private AssetImportService AssetImport => _assetImport ??= new AssetImportService(_resolver, _paks, Log);
    private WorldImportService? _worldImport;
    private WorldImportService WorldImport => _worldImport ??= new WorldImportService(_resolver, _paks, Log);
    private WorldIndex? _worldIndex;
    private bool _sceneBuiltFromIndex;
    private bool _syncingListSelection;
    private int _dataLoadGen;
    private readonly System.Collections.Generic.List<DataListItem> _meshThumbQueue = new();
    private int _meshThumbCursor;
    private int _meshThumbsBudget;
    private string _indexedBrowserRoots = "";
    private readonly System.Collections.Generic.Dictionary<string, int> _sectorRowByKey = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly string _logFile = ResolveLogFilePath();
    private string? _dataCurrentDir;

    private sealed class ViewTabState
    {
        public LoadedScene? Scene;
        public Vector3 CamTarget = Vector3.Zero;
        public float CamDistance = 25f;
        public float CamYaw = 0.6f;
        public float CamPitch = 0.4f;
        public XmotData? Motion;
        public float AnimTime;
        public bool AnimPlaying;
        public DateTime AnimLastTick = DateTime.UtcNow;
        public Matrix4x4 AnimBaseTransform = Matrix4x4.Identity;
        public int AnimItemIndex = -1;
        public XactActor? Actor;
        public object? ActorSkin; // ActorSkinData
        public Matrix4x4[] RestGlobals = Array.Empty<Matrix4x4>();
        public Matrix4x4[] InvBind = Array.Empty<Matrix4x4>();
        public VertexPositionNormalTexture[][] BindPoseVerts = Array.Empty<VertexPositionNormalTexture[]>();
        public int[][] SubmeshVertToOrg = Array.Empty<int[]>();
    }
    private readonly ViewTabState _worldTabState = new();
    private readonly ViewTabState _animTabState = new();
    private readonly ViewTabState _viewerTabState = new();
    private string _activeTab = "world";
    private bool _worldGizmoWanted = false;
    private ViewTabState CurrentTabState => _activeTab == "anim" ? _animTabState : _activeTab == "viewer" ? _viewerTabState : _worldTabState;

    private void SaveCurrentTabState()
    {
        var s = CurrentTabState;
        s.Scene = MeshViewport.CurrentScene;
        s.CamTarget = _camera.Target; s.CamDistance = _camera.Distance; s.CamYaw = _camera.Yaw; s.CamPitch = _camera.Pitch;
        s.Motion = _currentMotion; s.AnimTime = _animTime; s.AnimPlaying = _animPlaying; s.AnimLastTick = _animLastTick;
        s.AnimBaseTransform = _animBaseTransform; s.AnimItemIndex = _animItemIndex;
        s.Actor = _currentActor; s.ActorSkin = _actorSkin; s.RestGlobals = _restGlobals; s.InvBind = _invBind; s.BindPoseVerts = _bindPoseVerts; s.SubmeshVertToOrg = _submeshVertToOrg;
    }

    private void LoadTabState(ViewTabState s)
    {
        MeshViewport.SetScene(s.Scene);
        _camera.Target = s.CamTarget; _camera.Distance = s.CamDistance; _camera.Yaw = s.CamYaw; _camera.Pitch = s.CamPitch;
        _currentMotion = s.Motion; _animTime = s.AnimTime; _animPlaying = s.AnimPlaying; _animLastTick = s.AnimLastTick;
        _animBaseTransform = s.AnimBaseTransform; _animItemIndex = s.AnimItemIndex;
        _currentActor = s.Actor; _actorSkin = s.ActorSkin as ActorSkinData; _restGlobals = s.RestGlobals; _invBind = s.InvBind; _bindPoseVerts = s.BindPoseVerts; _submeshVertToOrg = s.SubmeshVertToOrg;
        try { MenuImportAni.IsEnabled = _actorSkin != null; if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = MenuImportAni.IsEnabled; } catch { }
        SetAnimTransportVisible(_currentMotion != null);
        RefreshScenePanels();
    }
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

    private System.Windows.FrameworkElement ActiveViewportHostElement => _activeTab == "anim" ? (System.Windows.FrameworkElement)ViewportHostAnim : _activeTab == "viewer" ? (System.Windows.FrameworkElement)ViewportHostViewer : (System.Windows.FrameworkElement)ViewportHost;

    private bool IsOverViewport(System.Windows.Input.MouseEventArgs e)
    {
        try
        {
            var host = ActiveViewportHostElement;
            var pos = e.GetPosition(host);
            return pos.X >= 0 && pos.Y >= 0 && pos.X <= host.ActualWidth && pos.Y <= host.ActualHeight;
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

    private bool _flyMode;
    private bool _flyIgnoreHeldW;
    private int _flyWarmup;
    private DateTime _flyTick = DateTime.UtcNow;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetCursorPos(out WinPoint pt);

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
        float dt = (float)(now - _flyTick).TotalSeconds;
        _flyTick = now;
        if (dt <= 0f || dt > 0.1f) dt = 0.015f;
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

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox) return;
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        if (key == System.Windows.Input.Key.G && !e.IsRepeat && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None)
        {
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
            if (key == System.Windows.Input.Key.X)
            {
                GizmoResetTransform_Click(this, e);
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
    private bool _orbiting;
    private bool _orbitDragged;
    private float _orbitTravel;
    private System.Windows.Point _orbitLast;
    private float _orbitYawPending;
    private float _orbitPitchPending;
    private float _panPendingX;
    private float _panPendingY;
    private bool _suppressViewportMenu;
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
        _camera = _demoWorld.Camera;
        _rendererWorld = _demoWorld.CreateRenderer(waitForVBlank: false);
        _rendererAnim = _demoAnim.CreateRenderer(waitForVBlank: false);
        _rendererViewer = _demoViewer.CreateRenderer(waitForVBlank: false);
        MeshViewport.ActiveContext = _demoWorld.Context;
        frameTimer.Tick += RenderFrame;
        this.KeyDown += (_, e) => {
            if (e.Key == System.Windows.Input.Key.F && !_flyMode) MeshViewport.FocusSelected(_camera);
            float step = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0 ? 10f : 1f;
            if (e.Key == System.Windows.Input.Key.Left) MeshViewport.MoveSelected(new System.Numerics.Vector3(-step,0,0));
            if (e.Key == System.Windows.Input.Key.Right) MeshViewport.MoveSelected(new System.Numerics.Vector3(step,0,0));
            if (e.Key == System.Windows.Input.Key.Up) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,0,-step));
            if (e.Key == System.Windows.Input.Key.Down) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,0,step));
            if (e.Key == System.Windows.Input.Key.PageUp) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,step,0));
            if (e.Key == System.Windows.Input.Key.PageDown) MeshViewport.MoveSelected(new System.Numerics.Vector3(0,-step,0));
        };

        void HookHost(System.Windows.FrameworkElement host)
        {
            host.MouseWheel += Viewport_MouseWheel;
            host.MouseDown += Viewport_MouseDown;
            host.MouseUp += Viewport_MouseUp;
            host.MouseMove += Viewport_MouseMove;
        }
        HookHost(ViewportHost);
        HookHost(ViewportHostAnim);
        HookHost(ViewportHostViewer);
        // also window-level previews (HwndHost can swallow events)
        this.PreviewMouseWheel += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseWheel(ActiveViewportHostElement, e); } };
        this.PreviewMouseDown += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseDown(ActiveViewportHostElement, e); } };
        this.PreviewMouseUp += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseUp(ActiveViewportHostElement, e); } };
        this.PreviewMouseMove += (s, e) => { if (IsOverViewport(e) && !IsMenuSource(e)) { Viewport_MouseMove(ActiveViewportHostElement, e); } };
        this.PreviewKeyDown += Window_PreviewKeyDown;
        try { DataFilterBox.KeyDown += (s,e) => { if (e.Key == System.Windows.Input.Key.Enter) { DataBrowserRefresh_Click(s,e); e.Handled = true; } }; } catch { }
        this.StateChanged += (_, _) => UpdateViewportOverlaysVisibility();
        this.Activated += (_, _) => UpdateViewportOverlaysVisibility();
        this.Deactivated += (_, _) => { UpdateViewportOverlaysVisibility(); if (_flyMode) SetFlyMode(false); };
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
        cm.Items.Add(focusSel); cm.Items.Add(focus); cm.Items.Add(reset); cm.Items.Add(status);
        cm.Items.Add(new Separator()); cm.Items.Add(gm); cm.Items.Add(gr); cm.Items.Add(gs);
        cm.Items.Add(new Separator()); cm.Items.Add(importLandscapeSectors);
        ViewportHost.ContextMenu = cm;
        ViewportHost.ContextMenuOpening += (_, e) =>
        {
            if (!_orbitDragged && !_suppressViewportMenu) return;
            e.Handled = true;
            _suppressViewportMenu = false;
        };
        ViewportHost.SizeChanged += (_, _) => PositionOverlay();
        this.LocationChanged += (_, _) => PositionOverlay();
        this.SizeChanged += (_, _) => PositionOverlay();
        this.StateChanged += (_, _) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(PositionOverlay));
        ViewportHost.LayoutUpdated += (_, _) => PositionOverlay();
    }

    private void UpdateViewportOverlaysVisibility()
    {
        // Overlays are in-layout elements now (not Popups), so they do not float over other windows.
    }

    private void PositionOverlay()
    {
        // No-op: overlays are laid out by WPF.
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (initialized) return;
        try
        {
            var infoW = _rendererWorld.OnInit(ViewportHost, ViewportHost);
            Log($"Device(world): {infoW.AdapterName}  |  Feature level: {infoW.FeatureLevel}");
            try { _rendererAnim.OnInit(ViewportHostAnim, ViewportHostAnim); Log("Renderer(anim): OK"); } catch (Exception ex) { Log("Renderer(anim) init failed: " + ex.Message); }
            try { _rendererViewer.OnInit(ViewportHostViewer, ViewportHostViewer); Log("Renderer(viewer): OK"); } catch (Exception ex) { Log("Renderer(viewer) init failed: " + ex.Message); }
            try { ViewportOverlayBottomLeft.Text = $"Device: {infoW.AdapterName}  |  FL: {infoW.FeatureLevel}"; } catch { }
            initialized = true;
            frameTimer.Start();
        }
        catch
        {
            try { _rendererWorld.Dispose(); } catch { }
            try { _rendererAnim.Dispose(); } catch { }
            try { _rendererViewer.Dispose(); } catch { }
            throw;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        frameTimer.Stop();
        frameTimer.Tick -= RenderFrame;
        try { _rendererWorld.Dispose(); } catch { }
        try { _rendererAnim.Dispose(); } catch { }
        try { _rendererViewer.Dispose(); } catch { }
        try { ViewportHost.Dispose(); } catch { }
        try { ViewportHostAnim.Dispose(); } catch { }
        try { ViewportHostViewer.Dispose(); } catch { }
        base.OnClosed(e);
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        try { if (CullRadiusSlider != null) SceneCulling.Radius = (float)CullRadiusSlider.Value; } catch { }
        if (_flyMode) TickFlyCamera();
        else ApplyOrbitCamera();

        if (_animPlaying && _currentMotion != null)
        {
            var now = DateTime.UtcNow;
            float dt = (float)(now - _animLastTick).TotalSeconds;
            _animLastTick = now;
            if (dt > 0 && dt < 0.5f)
            {
                _animTime += dt * _animSpeed;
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
        if (WindowState != WindowState.Minimized)
        {
            try { _rendererWorld.OnRender(); } catch { }
            try { _rendererAnim.OnRender(); } catch { }
            try { _rendererViewer.OnRender(); } catch { }
        }
        try
        {
            if (_currentMotion != null)
            {
                AniTimeline.IsEnabled = true;
                AniTimeline.Maximum = Math.Max(0.001, _currentMotion.Duration);
                if (!_aniScrubbing) AniTimeline.Value = Math.Min(AniTimeline.Maximum, _animTime);
            }
            else
            {
                AniTimeline.IsEnabled = false;
                AniTimeline.Maximum = 1;
                if (!_aniScrubbing) AniTimeline.Value = 0;
            }
        } catch { }
        UpdateViewportStats();
    }

    private void UpdateViewportStats()
    {
        try
        {
            var sc = MeshViewport.CurrentScene;
            int verts = 0, tris = 0, items = sc?.Items.Count ?? 0;
            if (sc != null)
            {
                foreach (var it in sc.Items)
                {
                    var mesh = it.Mesh;
                    if (mesh?.SubMeshes == null) continue;
                    foreach (var sm in mesh.SubMeshes)
                    {
                        verts += sm.Vertices?.Length ?? 0;
                        tris += (sm.Indices?.Length ?? 0) / 3;
                    }
                }
            }
            if (ViewportOverlayLeft != null)
                ViewportOverlayLeft.Text = $"Verts: {verts}  Tris: {tris}  Items: {items}";
        }
        catch { }
    }

    private void DrawCommand_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string command }) drawTarget.SetDrawObject(command);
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

    private void Viewport_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try { ViewportHost.Focus(); } catch { }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Middle && !_flyMode)
        {
            if (!_orbiting)
            {
                _orbiting = true;
                _orbitDragged = false;
                _orbitTravel = 0f;
                _orbitLast = e.GetPosition((IInputElement)sender);
                ((System.Windows.UIElement)sender).CaptureMouse();
            }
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
        if (e.ChangedButton == System.Windows.Input.MouseButton.Right)
        {
            if (_flyMode)
            {
                if (sender is FrameworkElement vpR)
                {
                    var p = e.GetPosition(vpR);
                    int hit = MeshViewport.Pick((float)p.X, (float)p.Y, (float)vpR.ActualWidth, (float)vpR.ActualHeight, _camera);
                    if (hit >= 0) { MeshViewport.Select(hit); SyncSelectionPanels(hit); }
                }
            }
            else if (!_orbiting)
            {
                _suppressViewportMenu = false;
                _orbiting = true;
                _orbitDragged = false;
                _orbitTravel = 0f;
                _orbitLast = e.GetPosition((IInputElement)sender);
                ((System.Windows.UIElement)sender).CaptureMouse();
            }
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
        if (e.ChangedButton == System.Windows.Input.MouseButton.Right && !_flyMode && _orbiting)
        {
            bool dragged = _orbitDragged;
            _orbiting = false;
            _orbitDragged = false;
            try { ((System.Windows.UIElement)sender).ReleaseMouseCapture(); } catch { }
            if (dragged)
            {
                _suppressViewportMenu = true;
                e.Handled = true;
            }
            else if (sender is FrameworkElement vpR)
            {
                var p = e.GetPosition(vpR);
                int hit = MeshViewport.Pick((float)p.X, (float)p.Y, (float)vpR.ActualWidth, (float)vpR.ActualHeight, _camera);
                if (hit >= 0) { MeshViewport.Select(hit); SyncSelectionPanels(hit); }
            }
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
                        // no-op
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
        if (_flyMode)
        {
            e.Handled = true;
            return;
        }
        if (_orbiting && (e.RightButton == System.Windows.Input.MouseButtonState.Pressed || e.MiddleButton == System.Windows.Input.MouseButtonState.Pressed))
        {
            var p = e.GetPosition((IInputElement)sender);
            float dx = (float)(p.X - _orbitLast.X);
            float dy = (float)(p.Y - _orbitLast.Y);
            if (dx * dx + dy * dy >= 0.25f)
            {
                _orbitLast = p;
                _orbitTravel += MathF.Abs(dx) + MathF.Abs(dy);
                if (_orbitTravel > 3f) _orbitDragged = true;
                bool pan = e.MiddleButton == System.Windows.Input.MouseButtonState.Pressed
                    && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0;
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
                    var dragItem = scene.Items[scene.SelectedIndex];
                    float eyeDist = System.Numerics.Vector3.Distance(_camera.GetEye(), dragItem.WorldCenter);
                    if (eyeDist < 50f) eyeDist = 50f;
                    float s = eyeDist * 0.002f;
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
        if (e.Handled) return;
        if (_flyMode)
        {
            if (e.Handled) return;
            try
            {
                if (FlySpeedSlider != null)
                {
                    double notches = e.Delta / 120.0;
                    double v = FlySpeedSlider.Value * Math.Pow(1.12, notches);
                    if (v < FlySpeedSlider.Minimum) v = FlySpeedSlider.Minimum;
                    if (v > FlySpeedSlider.Maximum) v = FlySpeedSlider.Maximum;
                    FlySpeedSlider.Value = v;
                }
            }
            catch { }
            e.Handled = true;
            return;
        }
        _camera.Zoom(e.Delta);
        e.Handled = true;
    }

    private void TryPick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (viewport == null) return;
        int idx = MeshViewport.Pick((float)p.X, (float)p.Y, (float)viewport.ActualWidth, (float)viewport.ActualHeight, _camera);
        MeshViewport.Select(idx);
        SyncSelectionPanels(idx);
        var scene = MeshViewport.CurrentScene;
        if (scene != null && idx >= 0 && idx < scene.Items.Count)
        {
            var it = scene.Items[idx];
            Log($"Selected [{idx}] {it.Name} center={it.WorldCenter} r={it.WorldRadius:0.##}");
        }
        else
        {
            // no-op
            Log("Pick: no selection");
        }
    }

    private ActorSkinData? _actorSkin;

    private void ApplyActorSkinning()
    {
        if (_actorSkin == null || _currentMotion == null) return;
        ActorSkinning.Apply(_actorSkin, _currentMotion, _animTime, _animItemIndex);
    }

    private void LogAniBoneMatch(XmotData mot)
    {
        try
        {
            if (_actorSkin == null)
            {
                Log($"ANI bone match: no actor skin loaded (motion joints={mot.Joints.Count})");
                return;
            }
            var actor = _actorSkin.Actor;
            int matchedNodes = 0;
            int matchedByName = 0;
            int matchedBySuffix = 0;
            var unmatchedMotion = new System.Collections.Generic.List<string>();
            var matchedSamples = new System.Collections.Generic.List<string>();

            // actor nodes driven by motion
            for (int i = 0; i < actor.Nodes.Count; i++)
            {
                var node = actor.Nodes[i];
                var t = AnimationRuntime.FindTrack(mot, node.Name);
                if (t != null)
                {
                    matchedNodes++;
                    if (string.Equals(t.Name, node.Name, StringComparison.OrdinalIgnoreCase)) matchedByName++; else matchedBySuffix++;
                    if (matchedSamples.Count < 12) matchedSamples.Add($"{node.Name}<={t.Name}");
                }
            }

            // motion joints that match any actor node
            int matchedMotion = 0;
            for (int j = 0; j < mot.Joints.Count; j++)
            {
                var jt = mot.Joints[j];
                bool found = false;
                for (int i = 0; i < actor.Nodes.Count; i++)
                {
                    if (string.Equals(actor.Nodes[i].Name, jt.Name, StringComparison.OrdinalIgnoreCase)) { found = true; break; }
                }
                if (!found)
                {
                    // suffix check
                    int us = jt.Name.IndexOf('_');
                    string suf = us > 0 ? jt.Name.Substring(us + 1) : jt.Name;
                    if (suf != jt.Name)
                    {
                        for (int i = 0; i < actor.Nodes.Count; i++)
                        {
                            string nn = actor.Nodes[i].Name;
                            int us2 = nn.IndexOf('_');
                            string suf2 = us2 > 0 ? nn.Substring(us2 + 1) : nn;
                            if (string.Equals(suf2, suf, StringComparison.OrdinalIgnoreCase)) { found = true; break; }
                        }
                    }
                }
                if (found) matchedMotion++; else if (unmatchedMotion.Count < 12) unmatchedMotion.Add(jt.Name);
            }

            Log($"ANI bone match: actorNodes={actor.Nodes.Count} motionJoints={mot.Joints.Count} actorNodesDriven={matchedNodes} (name={matchedByName}, suffix={matchedBySuffix}) motionJointsMatched={matchedMotion}");
            if (matchedSamples.Count > 0) Log($"  matched samples: {string.Join(", ", matchedSamples)}");
            if (unmatchedMotion.Count > 0) Log($"  unmatched motion samples: {string.Join(", ", unmatchedMotion)}");
        }
        catch (Exception ex) { Log("ANI bone match log error: " + ex.Message); }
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
            if (_actorSkin != null && _currentMotion != null)
            {
                ApplyActorSkinning(); // apply pose at t=0
            }
            else
            {
                var sc = MeshViewport.CurrentScene;
                if (sc != null && _animItemIndex >= 0 && _animItemIndex < sc.Items.Count)
                    sc.Items[_animItemIndex].Transform = _animBaseTransform;
            }
        }
        catch (Exception ex) { Log("ANI stop/reset error: " + ex.Message); }
        Log("ANI stop/reset");
    }

    private void AniSpeedList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AniSpeedList?.SelectedItem is not ListBoxItem item) return;
        if (item.Tag is string tag &&
            float.TryParse(tag, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sp) &&
            sp > 0f)
            _animSpeed = sp;
    }

    private void SetAnimTransportVisible(bool enabled)
    {
        try
        {
            double fade = enabled ? 1.0 : 0.4;
            BtnAniPlay.IsEnabled = enabled;
            BtnAniPause.IsEnabled = enabled;
            BtnAniStop.IsEnabled = enabled;
            BtnAniPlay.Opacity = fade;
            BtnAniPause.Opacity = fade;
            BtnAniStop.Opacity = fade;
            if (AniSpeedList != null)
            {
                AniSpeedList.IsEnabled = enabled;
                AniSpeedList.Opacity = fade;
            }
        }
        catch { }
    }

    private sealed class AnimLibRow
    {
        public bool Clip { get; init; }
        public string Label { get; init; } = "";
        public string FullPath { get; init; } = "";
    }

    private void EnsureAnimBrowser()
    {
        if (_animBrowserReady) return;
        _animBrowserReady = true;
        if (AnimActorList == null) return;
        AnimActorList.Items.Clear();
        AnimActorList.Items.Add(new AnimLibRow { Label = "..." });
        int gen = ++_animBrowserGen;
        string? dir = FindCompiledAnimationDir();
        System.Threading.Tasks.Task.Run(() => ScanAnimLib(dir)).ContinueWith(t =>
        {
            List<string> actors;
            Dictionary<string, List<string>> clips;
            if (t.IsFaulted)
            {
                actors = new List<string>();
                clips = new Dictionary<string, List<string>>(System.StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                actors = t.Result.actors;
                clips = t.Result.clips;
            }
            Dispatcher.BeginInvoke(() =>
            {
                if (gen != _animBrowserGen) return;
                _animActorFiles = actors;
                _animClipsBySpecies = clips;
                _animLibEmpty = dir == null ? "Папка _compiledAnimation не найдена" : "Нет файлов .xact";
                RebuildAnimActorList();
                Log($"Animation library: actors={_animActorFiles.Count} species={_animClipsBySpecies.Count} dir={dir ?? "(missing)"}");
            });
        });
    }

    private string? FindCompiledAnimationDir()
    {
        foreach (var root in _resolver.Roots)
        {
            if (string.IsNullOrEmpty(root)) continue;
            string direct = System.IO.Path.Combine(root, "_compiledAnimation");
            if (Directory.Exists(direct)) return direct;
            if (root.EndsWith("_compiledAnimation", StringComparison.OrdinalIgnoreCase) && Directory.Exists(root))
                return root;
        }
        const string fallback = @"D:\Data\Data\_compiledAnimation";
        return Directory.Exists(fallback) ? fallback : null;
    }

    private static (List<string> actors, Dictionary<string, List<string>> clips) ScanAnimLib(string? dir)
    {
        var actors = new List<string>();
        var clips = new Dictionary<string, List<string>>(System.StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return (actors, clips);
        try
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*.xact", SearchOption.TopDirectoryOnly))
                actors.Add(f);
            actors.Sort(System.StringComparer.OrdinalIgnoreCase);
            foreach (var pattern in new[] { "*.xmot", "*._xmot" })
            {
                foreach (var f in Directory.EnumerateFiles(dir, pattern, SearchOption.TopDirectoryOnly))
                {
                    string fn = System.IO.Path.GetFileName(f);
                    int us = fn.IndexOf('_');
                    if (us <= 0) continue;
                    string species = fn.Substring(0, us);
                    if (!clips.TryGetValue(species, out var list))
                    {
                        list = new List<string>();
                        clips[species] = list;
                    }
                    list.Add(f);
                }
            }
            foreach (var list in clips.Values)
                list.Sort(System.StringComparer.OrdinalIgnoreCase);
        }
        catch { }
        return (actors, clips);
    }

    private static string ActorSpecies(string path)
    {
        string n = System.IO.Path.GetFileNameWithoutExtension(path);
        if (n.StartsWith("G3_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(3);
        else if (n.StartsWith("GFG_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(4);
        int body = n.IndexOf("_Body", StringComparison.OrdinalIgnoreCase);
        int head = n.IndexOf("_Head", StringComparison.OrdinalIgnoreCase);
        int cut = -1;
        if (body >= 0 && head >= 0) cut = Math.Min(body, head);
        else if (body >= 0) cut = body;
        else if (head >= 0) cut = head;
        if (cut > 0) n = n.Substring(0, cut);
        if (n.StartsWith("Head_", StringComparison.OrdinalIgnoreCase))
        {
            n = n.Substring(5);
            int us = n.IndexOf('_');
            if (us > 0) n = n.Substring(0, us);
            return n;
        }
        int us2 = n.IndexOf('_');
        if (us2 > 0) n = n.Substring(0, us2);
        return n;
    }

    private void RebuildAnimActorList()
    {
        if (AnimActorList == null) return;
        AnimActorList.Items.Clear();
        if (_animActorFiles.Count == 0)
        {
            AnimActorList.Items.Add(new AnimLibRow { Label = string.IsNullOrEmpty(_animLibEmpty) ? "..." : _animLibEmpty });
            return;
        }
        for (int a = 0; a < _animActorFiles.Count; a++)
        {
            string path = _animActorFiles[a];
            AnimActorList.Items.Add(new AnimLibRow { Label = System.IO.Path.GetFileName(path), FullPath = path });
            if (!_animExpanded.Contains(path)) continue;
            string species = ActorSpecies(path);
            if (species.Length == 0 || !_animClipsBySpecies.TryGetValue(species, out var clips)) continue;
            for (int i = 0; i < clips.Count; i++)
                AnimActorList.Items.Add(new AnimLibRow { Clip = true, Label = System.IO.Path.GetFileName(clips[i]), FullPath = clips[i] });
        }
    }

    private void AnimActorList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource as DependencyObject;
        while (dep != null && dep is not ListBoxItem) dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
        if (dep is not ListBoxItem lbi) return;
        var data = lbi.Content as AnimLibRow ?? AnimActorList.ItemContainerGenerator.ItemFromContainer(lbi) as AnimLibRow;
        if (data == null || data.Clip || string.IsNullOrEmpty(data.FullPath)) return;
        var row = data;
        lbi.IsSelected = true;
        string path = row.FullPath;
        bool open = _animExpanded.Contains(path);
        var menu = new ContextMenu();
        var mi = new MenuItem { Header = open ? "Hide actor ANI" : "Show actor ANI" };
        mi.Click += (_, __) =>
        {
            if (!_animExpanded.Add(path)) _animExpanded.Remove(path);
            RebuildAnimActorList();
            for (int i = 0; i < AnimActorList.Items.Count; i++)
            {
                if (AnimActorList.Items[i] is AnimLibRow r && !r.Clip && string.Equals(r.FullPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    AnimActorList.SelectedIndex = i;
                    AnimActorList.ScrollIntoView(AnimActorList.Items[i]);
                    break;
                }
            }
        };
        menu.Items.Add(mi);
        menu.PlacementTarget = lbi;
        lbi.ContextMenu = menu;
        e.Handled = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
        {
            try { menu.IsOpen = true; } catch { }
        }));
    }

    private void AnimActorList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource as DependencyObject;
        while (dep != null && dep is not ListBoxItem) dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
        if (dep is not ListBoxItem hit) return;
        var row = hit.Content as AnimLibRow ?? AnimActorList.ItemContainerGenerator.ItemFromContainer(hit) as AnimLibRow;
        if (row == null || string.IsNullOrEmpty(row.FullPath)) return;
        if (row.Clip) PlayImportedAni(row.FullPath);
        else LoadMeshFile(row.FullPath);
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
        var dlg = new OpenFileDialog { Filter = "World files (*.node;*.secdat;*.sec;*.lrentdat;*.lrent)|*.node;*.secdat;*.sec;*.lrentdat;*.lrent|All files (*.*)|*.*", Title = "Open world file" };
        if (dlg.ShowDialog(this) != true) return;
        LoadWorldFile(dlg.FileName);
    }

    private void FrameScene(LoadedScene scene, bool keepUserZoom)
    {
        _camera.Target = scene.Center;
        if (keepUserZoom && Math.Abs(_camera.Distance - 25f) > 0.01f) return;
        _camera.Distance = CameraSettings.FitDistance(scene.Radius);
    }

    private async void LoadWorldFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        string leafName = System.IO.Path.GetFileName(path) ?? string.Empty;
        if (ext == ".node" && leafName.IndexOf("sysdyn", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            Log($"Open world: {path} -> SysDyn detected, auto-loading full world");
            BuildWorld_Click(this, new RoutedEventArgs());
            return;
        }

        var win = new WorldProgressWindow("Open World") { Owner = this };
        win.Show();
        try
        {
            Log($"Open world: {path}");
            win.SetStatus($"Reading {System.IO.Path.GetFileName(path)}...");
            int _uiLines = 0; DateTime _uiLast = DateTime.UtcNow;
            var progress = new Progress<(double v,double m,string status,string line)>(p =>
            {
                if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                if (p.m > 0) win.SetProgress(p.v, p.m);
                if (!string.IsNullOrEmpty(p.line))
                {
                    _uiLines++;
                    var now = DateTime.UtcNow;
                    if (_uiLines < 200 || (now - _uiLast).TotalMilliseconds > 250)
                    {
                        _uiLast = now;
                        win.AddLine(p.line);
                    }
                }
            });

            var result = await System.Threading.Tasks.Task.Run(() =>
            {
                ((IProgress<(double,double,string,string)>)progress).Report((0, 0, "Indexing world file...", $"index: {path}"));
                var indexed = WorldImport.IndexOpenedFile(path, s => ((IProgress<(double,double,string,string)>)progress).Report((0, 0, "", s)));
                return (index: indexed.index, added: indexed.added, data: indexed.data, ext);
            });

            Log($"World parsed: {Path.GetFileName(path) ?? path} instances={result.index.Instances.Count} (+{result.added})");
            if (result.index.Instances.Count > 0)
            {
                win.SetStatus($"Building scene ({result.index.Instances.Count} instances)...");
                var scene = await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.BuildSceneFromIndex(result.index,
                        report: s => ((IProgress<(double,double,string,string)>)progress).Report((0,0,"",s)),
                        progress: (v,m,st) => ((IProgress<(double,double,string,string)>)progress).Report((v,m,st,""))));
                MeshViewport.SetScene(scene); RefreshScenePanels();
                FrameScene(scene, keepUserZoom: true);
                Log($"World scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
                win.SetStatus($"Done. items={scene.Items.Count}");
                win.AddLine($"DONE: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
                try { win.Close(); } catch { }
            }
            else
            {
                var sb = new StringBuilder();
                sb.AppendLine($"File: {path}");
                if (result.ext == ".node")
                {
                    NodeFile node = NodeFile.Read(result.data);
                    sb.AppendLine($"MeshRefs: {node.MeshRefs.Count}");
                    sb.AppendLine($"SptRefs: {node.SptRefs.Count}");
                }
                else if (result.ext == ".secdat")
                {
                    SecDat sec = SecDat.Read(result.data);
                    sb.AppendLine($"NodeFiles: {sec.NodeFiles.Count}");
                    sb.AppendLine($"LrentdatFiles: {sec.LrentdatFiles.Count}");
                }
                Log("World has no renderable instances. " + sb.ToString().Replace("\n", " "));
                win.AddLine("No renderable instances.");
                try { win.Close(); } catch { }
            }
        }
        catch (Exception ex) { Log("World open error: " + ex); try { win.AddLine("ERROR: " + ex.Message); } catch { } MessageBox.Show(this, ex.ToString(), "World open error"); }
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
        PlayImportedAni(dlg.FileName);
    }

    private void PlayImportedAni(string path)
    {
        try
        {
            Log($"Import ANI: {path}");
            var mot = XmotParser.Parse(path);
            foreach (var line in mot.Log) Log($"  [xmot] {line}");
            Log($"ANI loaded: {Path.GetFileName(path) ?? path} class={mot.MotionClass} joints={mot.Joints.Count} duration={mot.Duration:0.###}s");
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
            LogAniBoneMatch(mot);
            Log($"ANI playback: {(_animPlaying ? "started" : "no joints")} (duration={mot.Duration:0.###}s) speed={_animSpeed:0.##} item={_animItemIndex}");
            SetAnimTransportVisible(true);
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
            _actorSkin = null;
            _currentMotion = null;
            _animPlaying = false;
            _animTime = 0f;
            SetAnimTransportVisible(false);
            var result = AssetImport.LoadMeshFile(path);
            var loaded = result.Mesh;
            _actorSkin = result.Skin;

            _sceneBuiltFromIndex = false;
            var scene = new LoadedScene();
            scene.Items.Add(new LoadedScene.Item { Mesh = loaded, Transform = System.Numerics.Matrix4x4.Identity, OriginalTransform = System.Numerics.Matrix4x4.Identity, WorldCenter = loaded.Center, OriginalWorldCenter = loaded.Center, WorldRadius = loaded.Radius, LocalMin = loaded.LocalMin, LocalMax = loaded.LocalMax, Name = Path.GetFileName(path) ?? path });
            scene.Center = loaded.Center;
            scene.Radius = loaded.Radius;
            MeshViewport.SetScene(scene); RefreshScenePanels();
            MeshViewport.Select(0);
            _camera.Target = loaded.Center;
            RefreshScenePanels();
            if (Math.Abs(_camera.Distance - 25f) < 0.01f) _camera.Distance = CameraSettings.FitDistance(loaded.Radius);
            try { MenuImportAni.IsEnabled = result.IsActor && _actorSkin != null; if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = MenuImportAni.IsEnabled; } catch { }
            if (result.IsActor)
            {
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
                int added = WorldImport.LoadWorldIndexFromBytes(index, name, data);
                Log($"World indexed (PAK): {name} instances={index.Instances.Count} (+{added})");
                var scene = WorldImport.BuildSceneFromIndex(index);
                MeshViewport.SetScene(scene); RefreshScenePanels();
                FrameScene(scene, keepUserZoom: true);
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

    private async void BuildWorld_Click(object sender, RoutedEventArgs e)
    {
        var win = new WorldProgressWindow("Build World") { Owner = this };
        win.Show();
        try
        {
            Log("Build World: start");
            win.SetStatus("Indexing world files...");
            int _uiLines = 0; DateTime _uiLast = DateTime.UtcNow;
            var progress = new Progress<(double v,double m,string status,string line)>(p =>
            {
                if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                if (p.m > 0) win.SetProgress(p.v, p.m);
                if (!string.IsNullOrEmpty(p.line))
                {
                    _uiLines++;
                    var now = DateTime.UtcNow;
                    if (_uiLines < 200 || (now - _uiLast).TotalMilliseconds > 250)
                    {
                        _uiLast = now;
                        win.AddLine(p.line);
                    }
                }
            });
            var result = await System.Threading.Tasks.Task.Run(() =>
            {
                var (index, files, added) = WorldImport.BuildIndexFromPaksAndRoots(
                    report: s => ((IProgress<(double,double,string,string)>)progress).Report((0,0,"",s)),
                    progress: (v,m,st) => ((IProgress<(double,double,string,string)>)progress).Report((v,m,st,"")));
                return (index, files, added);
            });

            var index = result.index;
            if (index.Instances.Count > 0) _worldIndex = index;
            if (index.Instances.Count == 0)
            {
                Log("Build World: no world instances found. Load PAK or add data folder first.");
                win.AddLine("No world instances found.");
                MessageBox.Show(this, "No world instances found. Load PAK or add data folder first.", "Build World");
                return;
            }

            win.SetStatus($"Building scene from {index.Instances.Count} instances...");
            win.AddLine($"Index done: files={result.files} instances={index.Instances.Count} (+{result.added})");
            Log($"Build World: building scene from {index.Instances.Count} instances... (files={result.files}, +{result.added})");

            var scene = await System.Threading.Tasks.Task.Run(() =>
                WorldImport.BuildSceneFromIndex(index,
                    report: s => ((IProgress<(double,double,string,string)>)progress).Report((0,0,"",s)),
                    progress: (v,m,st) => ((IProgress<(double,double,string,string)>)progress).Report((v,m,st,""))));

            _sceneBuiltFromIndex = true;
            MeshViewport.SetScene(scene); RefreshScenePanels();
            FrameScene(scene, keepUserZoom: false);
            Log($"Scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
            win.SetStatus($"Done. items={scene.Items.Count} radius={scene.Radius:0.##}");
            win.AddLine($"DONE: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
            try { win.Close(); } catch { }
        }
        catch (Exception ex)
        {
            Log("BuildWorld error: " + ex);
            try { win.AddLine("ERROR: " + ex.Message); } catch { }
            MessageBox.Show(this, ex.ToString(), "Build World error");
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void ClearScene_Click(object sender, RoutedEventArgs e)
    {
        _sceneBuiltFromIndex = false;
        MeshViewport.ClearScene();
        try { MenuImportAni.IsEnabled = false; if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = false; } catch { }
        SetAnimTransportVisible(false);
        _currentMotion = null; _animPlaying = false;
        RefreshScenePanels();
        Log("Scene cleared.");
    }

    private void ClearWorld_Click(object sender, RoutedEventArgs e)
    {
        _sceneBuiltFromIndex = false;
        MeshViewport.ClearScene();
        _camera.Target = System.Numerics.Vector3.Zero;
        _camera.Distance = 25f;
        _camera.Yaw = 0.6f;
        _camera.Pitch = 0.4f;
        try { MenuImportAni.IsEnabled = false; if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = false; } catch { }
        SetAnimTransportVisible(false);
        _currentMotion = null; _animPlaying = false;
        RefreshScenePanels();
        Log("World cleared.");
    }

    private void GizmoMove_Click(object sender, RoutedEventArgs e) { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Move; MarkGizmoMode(); Log("Gizmo mode: Move"); }
    private void GizmoRotate_Click(object sender, RoutedEventArgs e) { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Rotate; MarkGizmoMode(); Log("Gizmo mode: Rotate"); }
    private void GizmoScale_Click(object sender, RoutedEventArgs e) { MeshViewport.GizmoMode = MeshViewport.GizmoModeKind.Scale; MarkGizmoMode(); Log("Gizmo mode: Scale"); }

    private void MarkGizmoMode()
    {
        void Mark(System.Windows.Controls.Button? b, bool on)
        {
            if (b == null) return;
            b.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xC5, 0x6A, 0x22));
            b.BorderThickness = new Thickness(0, 0, 0, on ? 2 : 0);
        }
        Mark(BtnGizmoMove, MeshViewport.GizmoMode == MeshViewport.GizmoModeKind.Move);
        Mark(BtnGizmoRot, MeshViewport.GizmoMode == MeshViewport.GizmoModeKind.Rotate);
        Mark(BtnGizmoScale, MeshViewport.GizmoMode == MeshViewport.GizmoModeKind.Scale);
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

    private void StyleDataTab(Button? b, bool active)
    {
        if (b == null) return;
        b.Background = new SolidColorBrush(active ? Color.FromRgb(0x2D,0x2D,0x30) : Color.FromRgb(0x1E,0x1E,0x1E));
        b.Foreground = new SolidColorBrush(active ? Colors.White : Color.FromRgb(0xCC,0xCC,0xCC));
        b.BorderBrush = new SolidColorBrush(active ? Color.FromRgb(0xC5,0x6A,0x22) : Color.FromRgb(0x44,0x44,0x44));
        b.BorderThickness = new Thickness(0,0,0, active ? 2 : 0);
    }
    private void ShowLog_Click(object sender, RoutedEventArgs e)
    {
        LogPanel.Visibility = Visibility.Visible; DataPanel.Visibility = Visibility.Collapsed;
        StyleDataTab(BtnShowLog, true); StyleDataTab(BtnShowData, false);
    }
    private void ShowData_Click(object sender, RoutedEventArgs e)
    {
        LogPanel.Visibility = Visibility.Collapsed; DataPanel.Visibility = Visibility.Visible;
        StyleDataTab(BtnShowLog, false); StyleDataTab(BtnShowData, true);
        if (DataList.Items.Count == 0) DataBrowserRefresh_Click(sender, e);
    }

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
            try { if (DataList.Items.Count > 0) DataList.ScrollIntoView(DataList.Items[0]); } catch { }
        }
        catch (Exception ex) { Log("Data up error: " + ex.Message); }
    }

    private string _dataSortMode = "name"; // name|size|format

    private void DataSort_Click(object sender, RoutedEventArgs e)
    {
        _dataSortMode = _dataSortMode switch { "name" => "size", "size" => "format", _ => "name" };
        try { BtnDataSort.Content = _dataSortMode switch { "name" => "⇅ Name", "size" => "⇅ Size", "format" => "⇅ Format", _ => "⇅ Name" }; } catch { }
        ApplyDataSortFilter();
    }

    private void DataSortFilter_Changed(object sender, RoutedEventArgs e)
    {
        ApplyDataSortFilter();
    }

    private void ApplyDataSortFilter()
    {
        try
        {
            var items = DataList.Items.OfType<DataListItem>().ToList();
            if (items.Count == 0) return;
            bool hideLrgeo = ChkHideLrgeo?.IsChecked == true;
            IEnumerable<DataListItem> q = items;
            if (hideLrgeo)
                q = q.Where(it => !it.Name.EndsWith(".lrgeo", StringComparison.OrdinalIgnoreCase) && !it.Name.EndsWith(".lrgeodat", StringComparison.OrdinalIgnoreCase));
            // keep Back/roots/folders stable at top when sorting by name? we'll sort within groups
            var back = q.Where(x => x.IsBack).ToList();
            var dirs = q.Where(x => !x.IsBack && x.IsFolder).ToList();
            var files = q.Where(x => !x.IsBack && !x.IsFolder).ToList();

            System.Func<DataListItem, object> key = _dataSortMode switch
            {
                "size" => it => GetDataItemSize(it),
                "format" => it => (object)(System.IO.Path.GetExtension(it.Name) ?? "").ToLowerInvariant(),
                _ => it => (object)(it.Name ?? "").ToLowerInvariant()
            };
            dirs = dirs.OrderBy(key).ThenBy(x => (x.Name ?? "").ToLowerInvariant()).ToList();
            files = files.OrderBy(key).ThenBy(x => (x.Name ?? "").ToLowerInvariant()).ToList();

            DataList.Items.Clear();
            foreach (var it in back) DataList.Items.Add(it);
            foreach (var it in dirs) DataList.Items.Add(it);
            foreach (var it in files) DataList.Items.Add(it);
        }
        catch { }
    }

    private long GetDataItemSize(DataListItem it)
    {
        try
        {
            if (!string.IsNullOrEmpty(it.FullPath) && System.IO.File.Exists(it.FullPath)) return new System.IO.FileInfo(it.FullPath).Length;
        }
        catch { }
        return 0;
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
            string rootSig = string.Join("|", _resolver.Roots);
            if (!string.Equals(rootSig, _indexedBrowserRoots, StringComparison.Ordinal))
            {
                _indexedBrowserRoots = rootSig;
                _resolver.IndexRoots();
            }
            string filter = (DataFilterBox.Text ?? "").Trim();
            DataList.Items.Clear();
            _meshThumbQueue.Clear();
            _meshThumbCursor = 0;
            _meshThumbsBudget = 200;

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
            int gen = ++_dataLoadGen;
            string capturedDir = _dataCurrentDir;
            string capturedFilter = filter;
            if (!IsAtOrAboveDataRoot(_dataCurrentDir))
            {
                var parent = System.IO.Directory.GetParent(_dataCurrentDir);
                if (parent != null)
                    DataList.Items.Add(new DataListItem { Name = "Back", Location = "UP", FullPath = parent.FullName, IsFolder = true, IsBack = true, Thumbnail = MakeBackThumb() });
            }

            if (filter.Length > 0)
            {
                var roots = _resolver.Roots.ToList();
                if (roots.Count == 0) roots.Add(_dataCurrentDir);
                Log($"Data browser search started (filter='{filter}')");
                System.Threading.Tasks.Task.Run(() => CollectDataSearch(roots, filter)).ContinueWith(t =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (t.IsFaulted)
                        {
                            Log("Data browser search error: " + t.Exception?.GetBaseException().Message);
                            return;
                        }
                        BeginDataBatches(t.Result, gen, capturedDir, capturedFilter, 0, sortWhenDone: true);
                    }), System.Windows.Threading.DispatcherPriority.Background);
                });
                return;
            }

            var folderRows = new System.Collections.Generic.List<(string name, string loc, string path, bool folder)>();
            foreach (var dir in System.IO.Directory.EnumerateDirectories(_dataCurrentDir).OrderBy(x => { var nm = System.IO.Path.GetFileName(x) ?? ""; return (nm.StartsWith("_") ? 0 : 1, nm.ToLowerInvariant()); }).Take(5000))
            {
                string name = System.IO.Path.GetFileName(dir) ?? dir;
                folderRows.Add((name, "DIR", dir, true));
            }
            bool animFolder = _dataCurrentDir.IndexOf("compiledanimation", StringComparison.OrdinalIgnoreCase) >= 0;
            void QueueFiles()
            {
                System.Threading.Tasks.Task.Run(() => CollectDataFiles(capturedDir, animFolder)).ContinueWith(t =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (t.IsFaulted)
                        {
                            Log("Data browser file list error: " + t.Exception?.GetBaseException().Message);
                            return;
                        }
                        BeginDataBatches(t.Result, gen, capturedDir, capturedFilter, 0, sortWhenDone: true);
                    }), System.Windows.Threading.DispatcherPriority.Background);
                });
            }
            if (folderRows.Count <= 80)
            {
                for (int i = 0; i < folderRows.Count; i++)
                {
                    var f = folderRows[i];
                    DataList.Items.Add(new DataListItem { Name = f.name, Location = "DIR", FullPath = f.path, IsFolder = true, Thumbnail = MakeTypeThumb("DIR") });
                }
                QueueFiles();
            }
            else
            {
                BeginDataBatches(folderRows, gen, capturedDir, capturedFilter, 0, sortWhenDone: false, onDone: QueueFiles);
            }
        }
        catch (Exception ex) { Log("Data browser error: " + ex.Message); }
    }

    private void BeginDataBatches(System.Collections.Generic.List<(string name, string loc, string path, bool folder)> rows, int gen, string dir, string filter, int start, bool sortWhenDone, Action? onDone = null)
    {
        try
        {
            if (gen != _dataLoadGen) return;
            if (!string.Equals(_dataCurrentDir, dir, StringComparison.OrdinalIgnoreCase)) return;
            if (!string.Equals((DataFilterBox.Text ?? "").Trim(), filter, StringComparison.OrdinalIgnoreCase)) return;
            const int batch = 150;
            int end = Math.Min(rows.Count, start + batch);
            for (int i = start; i < end; i++)
            {
                var f = rows[i];
                var item = new DataListItem
                {
                    Name = f.name,
                    Location = f.folder ? "DIR" : f.loc,
                    FullPath = f.path,
                    IsFolder = f.folder,
                    Thumbnail = MakeTypeThumb(f.folder ? "DIR" : extLabel(f.name))
                };
                if (!f.folder)
                {
                    string ext = System.IO.Path.GetExtension(f.name).ToLowerInvariant();
                    if (IsBrowserImage(ext))
                    {
                        var real = TryMakeThumbnail(f.name);
                        if (real != null) item.Thumbnail = real;
                    }
                    else if (IsBrowserMesh(ext) && _meshThumbQueue.Count < 200)
                        _meshThumbQueue.Add(item);
                }
                DataList.Items.Add(item);
            }
            if (end < rows.Count)
            {
                Dispatcher.BeginInvoke(new Action(() => BeginDataBatches(rows, gen, dir, filter, end, sortWhenDone, onDone)), System.Windows.Threading.DispatcherPriority.Background);
                return;
            }
            onDone?.Invoke();
            if (!sortWhenDone) return;
            if (_dataSortMode != "name" || ChkHideLrgeo?.IsChecked == true)
                ApplyDataSortFilter();
            Log($"Data browser: {DataList.Items.Count} items in {dir} (filter='{filter}', sort={_dataSortMode})");
            PumpMeshThumbs(gen);
        }
        catch (Exception ex) { Log("Data browser batch error: " + ex.Message); }
    }

    private static System.Collections.Generic.List<(string name, string loc, string path, bool folder)> CollectDataFiles(string dir, bool animFolder)
    {
        var raw = new System.Collections.Generic.List<(string name, string loc, string path, int pfx, int extOrder)>();
        foreach (var x in System.IO.Directory.EnumerateFiles(dir))
        {
            string nm = System.IO.Path.GetFileName(x) ?? "";
            string ext = System.IO.Path.GetExtension(nm).ToLowerInvariant();
            int extOrder = 0;
            if (animFolder) extOrder = ext == ".xact" ? 0 : ext == ".xmot" ? 1 : 2;
            raw.Add((nm, ext, x, nm.StartsWith("_") ? 0 : 1, extOrder));
        }
        raw.Sort((a, b) =>
        {
            int c = a.pfx.CompareTo(b.pfx);
            if (c != 0) return c;
            c = a.extOrder.CompareTo(b.extOrder);
            if (c != 0) return c;
            return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        });
        int cap = animFolder ? 20000 : 8000;
        if (raw.Count > cap) raw.RemoveRange(cap, raw.Count - cap);
        var rows = new System.Collections.Generic.List<(string name, string loc, string path, bool folder)>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
            rows.Add((raw[i].name, raw[i].loc, raw[i].path, false));
        return rows;
    }

    private static System.Collections.Generic.List<(string name, string loc, string path, bool folder)> CollectDataSearch(System.Collections.Generic.List<string> roots, string filter)
    {
        var rows = new System.Collections.Generic.List<(string name, string loc, string path, bool folder)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (!System.IO.Directory.Exists(root)) continue;
            foreach (var file in System.IO.Directory.EnumerateFiles(root, "*.*", System.IO.SearchOption.AllDirectories))
            {
                string name = System.IO.Path.GetFileName(file);
                if (name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!seen.Add(file)) continue;
                rows.Add((name, System.IO.Path.GetExtension(name), file, false));
                if (rows.Count > 3000) return rows;
            }
        }
        return rows;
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
                try { if (DataList.Items.Count > 0) DataList.ScrollIntoView(DataList.Items[0]); } catch { }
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
            else if (ext == ".node" || ext == ".secdat" || ext == ".sec" || ext == ".lrentdat" || ext == ".lrent")
                LoadWorldFile(path);
            else
                Log($"Data: no handler for extension '{ext}' ({path})");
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
        }
        catch (Exception ex) { Log("ANI import error: " + ex); MessageBox.Show(this, ex.ToString(), "ANI import error"); }
    }

    private sealed class DataListItem : System.ComponentModel.INotifyPropertyChanged
    {
        public string Name { get; set; } = "";
        public string Location { get; set; } = "";
        public string? FullPath { get; set; }
        public bool IsFolder { get; set; }
        public bool IsBack { get; set; }
        private ImageSource? _thumb;
        public ImageSource? Thumbnail
        {
            get => _thumb;
            set
            {
                if (ReferenceEquals(_thumb, value)) return;
                _thumb = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Thumbnail)));
            }
        }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public override string ToString() => $"{Name}  [{Location}]";
    }

    private static bool IsBrowserImage(string ext) =>
        ext == ".ximg" || ext == "._ximg" || ext == ".dds" || ext == ".tga" || ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp"
        || ext == ".xshmat" || ext == "._xmat" || ext == ".xmat";

    private static bool IsBrowserMesh(string ext) =>
        ext == ".xcmsh" || ext == ".xnvmsh" || ext == ".xact" || ext == ".xmac" || ext == "._xmac";

    private void PumpMeshThumbs(int gen)
    {
        if (gen != _dataLoadGen)
        {
            _meshThumbQueue.Clear();
            return;
        }
        if (_meshThumbCursor >= _meshThumbQueue.Count || _meshThumbsBudget <= 0) return;
        var item = _meshThumbQueue[_meshThumbCursor++];
        _meshThumbsBudget--;
        try
        {
            var thumb = TryMakeMeshThumb(item.Name);
            if (gen == _dataLoadGen && thumb != null)
                item.Thumbnail = thumb;
        }
        catch { }
        if (_meshThumbCursor < _meshThumbQueue.Count && _meshThumbsBudget > 0)
            Dispatcher.BeginInvoke(new Action(() => PumpMeshThumbs(gen)), System.Windows.Threading.DispatcherPriority.Background);
    }

    private sealed class EyeRow : System.ComponentModel.INotifyPropertyChanged
    {
        public enum Kind { SceneItem, SourceFile, LandscapeFile, SectorFile }
        public string Label { get; }
        public string Key { get; }
        public int SceneIndex { get; }
        public Kind Mode { get; }
        public bool Hidden { get; private set; }
        public string EyeGlyph => Hidden ? "\uED1A" : "\uE890";
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public EyeRow(string label, string key, int sceneIndex, Kind mode, bool hidden)
        {
            Label = label ?? "";
            Key = key ?? "";
            SceneIndex = sceneIndex;
            Mode = mode;
            Hidden = hidden;
        }

        public void SetHidden(bool hidden)
        {
            if (Hidden == hidden) return;
            Hidden = hidden;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(EyeGlyph)));
        }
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
            // Mesh rasters are queued one per frame from the folder batch. A sync raster here freezes the list.
            if (ext == ".xcmsh" || ext == ".xnvmsh") return MakeTypeThumb("MSH");
            if (ext == ".xact" || ext == ".xmac" || ext == "._xmac") return MakeTypeThumb("ACT");
            if (ext == ".xmot" || ext == "._xmot") return MakePlayThumb();
            if (ext == ".pak") return MakeTypeThumb("PAK");
            if (ext == ".node") return MakeNodeThumb();
            if (ext == ".lrentdat") return MakeLrentdatThumb();
            if (ext == ".lrent") return MakeLrentThumb();
            if (ext == ".secdat") return MakeSecdatThumb();
            if (ext == ".sec") return MakeSecThumb();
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
            XmshData? mesh = AssetImportService.TryParseMeshForPreview(bytes, ext, name);
            if (mesh == null || mesh.SubMeshes.Count == 0) return null;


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
        var beforeT = it.Transform;
        var beforeC = it.WorldCenter;
        // Reset to original local transform (as imported/placed in world).
        it.Transform = it.OriginalTransform;
        it.WorldCenter = it.OriginalWorldCenter;
        _undo.Push((sc.SelectedIndex, beforeT, it.Transform, beforeC, it.WorldCenter));
        _redo.Clear();
        Log("Transform reset to original");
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

    // --- Proxy Level data ---
    private readonly System.Collections.Generic.List<string> _proxyLandscapePaths = new();

    private void ProxyImportWorldLandscape_Click(object sender, RoutedEventArgs e) => ImportProxyLandscapes(null, loadIntoScene: true, clearScene: false);
    private void ProxyImportMyrtana_Click(object sender, RoutedEventArgs e) { ClearScene_Click(sender, e); ImportProxyLandscapes("Myrtana", loadIntoScene: true, clearScene: false); }
    private void ProxyImportNordmar_Click(object sender, RoutedEventArgs e) { ClearScene_Click(sender, e); ImportProxyLandscapes("Nordmar", loadIntoScene: true, clearScene: false); }
    private void ProxyImportVarant_Click(object sender, RoutedEventArgs e) { ClearScene_Click(sender, e); ImportProxyLandscapes("Varant", loadIntoScene: true, clearScene: false); }

    private void ProxyImportMyrtana_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e) { ShowProxyRegionMergeMenu("Myrtana", (FrameworkElement)sender); e.Handled = true; }
    private void ProxyImportNordmar_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e) { ShowProxyRegionMergeMenu("Nordmar", (FrameworkElement)sender); e.Handled = true; }
    private void ProxyImportVarant_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e) { ShowProxyRegionMergeMenu("Varant", (FrameworkElement)sender); e.Handled = true; }

    private void ShowProxyRegionMergeMenu(string region, FrameworkElement placement)
    {
        var menu = new System.Windows.Controls.ContextMenu();
        var mi = new System.Windows.Controls.MenuItem { Header = "Merge to scene" };
        mi.Click += (_, __) => ImportProxyLandscapes(region, loadIntoScene: true, clearScene: false);
        menu.Items.Add(mi);
        menu.PlacementTarget = placement;
        menu.IsOpen = true;
    }

    /// <summary>Terrain cells are huge or far from the origin. A local prop (the tower) is neither, and identity would drop it on Myrtana.</summary>
    private static bool IsWorldTerrainMesh(LoadedMeshData mesh)
    {
        if (mesh == null) return false;
        var lo = mesh.LocalMin;
        var hi = mesh.LocalMax;
        if ((hi - lo).LengthSquared() <= 1f) return false;
        float cx = (lo.X + hi.X) * 0.5f;
        float cy = (lo.Y + hi.Y) * 0.5f;
        float ext = MathF.Max(hi.X - lo.X, hi.Y - lo.Y);
        float horiz = MathF.Sqrt(cx * cx + cy * cy);
        return ext > 8000f || horiz > 20000f;
    }

    private async void ImportProxyLandscapes(string? region, bool loadIntoScene = false, bool clearScene = false)
    {
        try
        {
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var hits = svc.FindLandscapePaths(region);
            _proxyLandscapePaths.Clear();
            ProxyLandscapesList.Items.Clear();
            foreach (var p in hits)
            {
                _proxyLandscapePaths.Add(p);
                string fn = System.IO.Path.GetFileName(p);
                ProxyLandscapesList.Items.Add(new EyeRow(fn, fn, -1, EyeRow.Kind.LandscapeFile, false));
            }
            string label = string.IsNullOrEmpty(region) ? "World" : region;
            Log($"Proxy landscapes ({label}): {hits.Count}");
            if (hits.Count == 0) Log($"  No landscape .xcmsh found for {label} under configured roots.");
            bool wantTower = string.IsNullOrEmpty(region) || region.IndexOf("Nordmar", StringComparison.OrdinalIgnoreCase) >= 0;
            if (loadIntoScene && (hits.Count > 0 || wantTower))
            {
                var win = new WorldProgressWindow($"Import landscapes ({label})") { Owner = this };
                win.Show();
                var paths = hits.ToList();
                var prog = new Progress<(double v,double m,string status,string line)>(p =>
                {
                    if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                    if (p.m > 0) win.SetProgress(p.v, p.m);
                    if (!string.IsNullOrEmpty(p.line)) win.AddLine(p.line);
                });
                var loaded = await System.Threading.Tasks.Task.Run(() => svc.LoadLandscapeMeshes(paths, p => ((IProgress<(double,double,string,string)>)prog).Report(p)));
                // Landscape vertices are already in render space. Identity keeps them there.
                // Sector matrices are swapped in WorldImportService; landscape refs are not.
                var scene = (clearScene ? null : MeshViewport.CurrentScene) ?? new LoadedScene();
                var basis = System.Numerics.Matrix4x4.Identity;
                var have = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                foreach (var it in scene.Items)
                {
                    string already = System.IO.Path.GetFileName(it.SourceFile ?? it.Name ?? "");
                    if (!string.IsNullOrEmpty(already)) have.Add(already);
                }
                int localSkipped = 0, dupChunks = 0;
                foreach (var (p, mesh) in loaded)
                {
                    string fn = System.IO.Path.GetFileName(p) ?? p;
                    if (!have.Add(fn)) { dupChunks++; continue; }
                    if (!IsWorldTerrainMesh(mesh)) { localSkipped++; continue; }
                    var c = System.Numerics.Vector3.Transform(mesh.Center, basis);
                    scene.Items.Add(new LoadedScene.Item { Mesh = mesh, Transform = basis, OriginalTransform = basis, WorldCenter = c, OriginalWorldCenter = c, WorldRadius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax, Name = fn, SourceFile = p, Terrain = true });
                }
                win.SetStatus("Looking for Xardas tower...");
                int towers = await System.Threading.Tasks.Task.Run(() => svc.AppendXardasTower(scene, region));
                if (towers > 0) Log($"Xardas tower placed into scene: {towers}");
                if (localSkipped > 0 || dupChunks > 0)
                    Log($"Proxy landscapes skipped: local={localSkipped} duplicate={dupChunks}");
                if (scene.Items.Count > 0)
                {
                    var min = new System.Numerics.Vector3(float.MaxValue); var max = new System.Numerics.Vector3(float.MinValue);
                    foreach (var it in scene.Items) { min = System.Numerics.Vector3.Min(min, it.WorldCenter - new System.Numerics.Vector3(it.WorldRadius)); max = System.Numerics.Vector3.Max(max, it.WorldCenter + new System.Numerics.Vector3(it.WorldRadius)); }
                    scene.Center = (min + max) * 0.5f; scene.Radius = (max - min).Length() * 0.5f; if (scene.Radius < 1f) scene.Radius = 1f;
                }
                MeshViewport.SetScene(scene);
                RefreshScenePanels();
                if (scene.Items.Count > 0)
                {
                    FrameScene(scene, keepUserZoom: true);
                }
                Log($"Proxy landscapes loaded into scene: {loaded.Count}/{paths.Count}");
                try { win.Close(); } catch { }
            }
        }
        catch (Exception ex) { Log("ProxyImportLandscapes error: " + ex.Message); }
    }

    private void ProxyLandscapesList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            var dep = e.OriginalSource as DependencyObject;
            while (dep != null && dep is not System.Windows.Controls.ListBoxItem) dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
            if (dep is System.Windows.Controls.ListBoxItem lbi) lbi.IsSelected = true;
            int idx = ProxyLandscapesList.SelectedIndex;
            if (idx < 0 || idx >= _proxyLandscapePaths.Count) return;
            var menu = new System.Windows.Controls.ContextMenu();
            var mi = new System.Windows.Controls.MenuItem { Header = "Import sector data" };
            mi.Click += (_, __) => ImportProxyLandscapeSectors(idx, replaceExisting: true);
            menu.Items.Add(mi);
            ProxyLandscapesList.ContextMenu = menu;
            menu.IsOpen = true;
            e.Handled = true;
        }
        catch (Exception ex) { Log("Landscape list RMB error: " + ex.Message); }
    }

    private void ProxyLandscapesList_Clear(object sender, RoutedEventArgs e)
    {
        _proxyLandscapePaths.Clear();
        ProxyLandscapesList.Items.Clear();
        Log("Proxy landscapes cleared");
    }

    private void ProxySectorList_Clear(object sender, RoutedEventArgs e)
    {
        ProxySectorList.Items.Clear();
        Log("Proxy sector list cleared");
    }

    private void ProxyLandscapesList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            int idx = ProxyLandscapesList.SelectedIndex;
            if (idx < 0 || idx >= _proxyLandscapePaths.Count) return;
            string path = _proxyLandscapePaths[idx];
            // If already loaded in scene, focus it; otherwise load it.
            var sc = MeshViewport.CurrentScene;
            if (sc != null)
            {
                string fn = System.IO.Path.GetFileName(path);
                for (int i = 0; i < sc.Items.Count; i++)
                {
                    if (string.Equals(System.IO.Path.GetFileName(sc.Items[i].Name), fn, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(sc.Items[i].Name, fn, StringComparison.OrdinalIgnoreCase))
                    {
                        MeshViewport.Select(i);
                        RefreshScenePanels();
                        MeshViewport.FocusSelected(_camera);
                        Log($"Focus landscape: {fn}");
                        return;
                    }
                }
            }
            LoadMeshFile(path);
        }
        catch (Exception ex) { Log("Proxy landscape open error: " + ex.Message); }
    }

    private void ProxySectorList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (ProxySectorList.SelectedItem is not EyeRow sectorRow || string.IsNullOrEmpty(sectorRow.Key)) return;
            string name = sectorRow.Key;
            string? path = _resolver.ResolveByName(name);
            if (string.IsNullOrEmpty(path))
            {
                // try roots
                foreach (var root in _resolver.Roots)
                {
                    var cand = Directory.EnumerateFiles(root, name, SearchOption.AllDirectories).FirstOrDefault();
                    if (cand != null) { path = cand; break; }
                }
            }
            if (string.IsNullOrEmpty(path)) { Log($"Proxy sector not found: {name}"); return; }
            LoadWorldFile(path);
        }
        catch (Exception ex) { Log("Proxy sector open error: " + ex.Message); }
    }

    private void ShowLandscapeContextMenu(LoadedScene.Item item)
    {
        try
        {
            var menu = new System.Windows.Controls.ContextMenu();
            var mi = new System.Windows.Controls.MenuItem { Header = "Import sector data" };
            mi.Click += (_, __) => ImportSectorsForLandscape(item, replaceExisting: true);
            menu.Items.Add(mi);
            menu.IsOpen = true;
        }
        catch (Exception ex) { Log("Landscape menu error: " + ex.Message); }
    }

    private void MergeSectorData_Click(object sender, RoutedEventArgs e)
    {
        int idx = ProxyLandscapesList.SelectedIndex;
        if (idx < 0 || idx >= _proxyLandscapePaths.Count)
        {
            Log("Merge sector data: select a landscape in the list.");
            return;
        }
        ImportProxyLandscapeSectors(idx, replaceExisting: false);
    }

    private void ImportProxyLandscapeSectors(int idx, bool replaceExisting)
    {
        if (idx < 0 || idx >= _proxyLandscapePaths.Count) return;
        string fn = System.IO.Path.GetFileName(_proxyLandscapePaths[idx]);
        var sc = MeshViewport.CurrentScene;
        LoadedScene.Item? found = null;
        if (sc != null)
        {
            foreach (var it in sc.Items)
            {
                var nm = (it.Name ?? "") + " " + (it.SourceFile ?? "");
                if (nm.IndexOf(fn, StringComparison.OrdinalIgnoreCase) >= 0) { found = it; break; }
            }
        }
        ImportSectorsForLandscape(found ?? new LoadedScene.Item { Name = fn, SourceFile = _proxyLandscapePaths[idx] }, replaceExisting);
    }

    private async void ImportSectorsForLandscape(LoadedScene.Item landscape, bool replaceExisting)
    {
        try
        {
            Log($"Import sectors for landscape (bbox): {landscape?.Name}");
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var current = MeshViewport.CurrentScene;
            if (_sceneBuiltFromIndex && current != null && current.Items.Count > 0)
            {
                Log("Import sectors: using objects already in the scene");
                var memory = await System.Threading.Tasks.Task.Run(() => svc.TakeItemsInsideLandscape(current, landscape));
                if (memory.filteredCount >= 0)
                {
                    ApplyImportedSectorScene(memory.scene, memory.filteredCount, memory.files, replaceExisting);
                    return;
                }
                Log("Import sectors: landscape bounds missing on the scene item, using the cached index");
            }
            if (_worldIndex != null && _worldIndex.Instances.Count > 0)
                Log($"Import sectors: using cached world index ({_worldIndex.Instances.Count} instances)");
            else
                Log("Import sectors: no world index yet, indexing from disk");
            var cached = _worldIndex;
            WorldProgressWindow? win = null;
            void EnsureWin(string title)
            {
                if (win == null)
                {
                    win = new WorldProgressWindow(title) { Owner = this };
                    win.Show();
                }
            }
            var prog = new Progress<(double v, double m, string status, string line)>(p =>
            {
                if (!string.IsNullOrEmpty(p.status)) { EnsureWin("Import sectors (bbox)"); win!.SetStatus(p.status); }
                if (p.m > 0) { EnsureWin("Import sectors (bbox)"); win!.SetProgress(p.v, p.m); }
                if (!string.IsNullOrEmpty(p.line)) { EnsureWin("Import sectors (bbox)"); win!.AddLine(p.line); Log(p.line); }
            });
            var (scene, filteredCount, files) = await System.Threading.Tasks.Task.Run(() => svc.ImportSectorsByLandscape(landscape, null,
                report: s => ((IProgress<(double,double,string,string)>)prog).Report((0, 0, "", s)),
                progress: (v, m, s) => ((IProgress<(double,double,string,string)>)prog).Report((v, m, s, "")),
                cachedIndex: cached));
            ApplyImportedSectorScene(scene, filteredCount, files, replaceExisting);
            try { win?.Close(); } catch { }
        }
        catch (Exception ex) { Log("ImportSectorsForLandscape error: " + ex.Message); }
    }

    private void ApplyImportedSectorScene(LoadedScene scene, int filteredCount, List<string> files, bool replaceExisting)
    {
        if (replaceExisting)
        {
            try { ProxySectorList.Items.Clear(); } catch { }
        }
        RememberSectorFiles(files);
        var current = MeshViewport.CurrentScene;
        bool hadItems = current != null && current.Items.Count > 0;
        if (!hadItems)
        {
            if (scene.Items.Count > 0)
            {
                MeshViewport.SetScene(scene);
                RefreshScenePanels();
                FrameScene(scene, keepUserZoom: true);
            }
            Log($"Proxy sectors imported: instances={filteredCount} files={files.Count} sceneItems={scene.Items.Count}");
            return;
        }

        int removed = 0;
        if (replaceExisting)
            removed = current!.Items.RemoveAll(it => it != null && !it.Terrain);
        var have = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < current!.Items.Count; i++)
            have.Add(SectorItemKey(current.Items[i]));
        int added = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it == null || it.Terrain || it.Mesh == null) continue;
            if (WorldProxyImportService.IsLandMeshName(it.Name) || WorldProxyImportService.IsLandMeshName(System.IO.Path.GetFileName(it.SourceFile ?? ""))) continue;
            if (!have.Add(SectorItemKey(it))) continue;
            current.Items.Add(it);
            added++;
        }
        if (added > 0 || removed > 0)
        {
            FitSceneBounds(current);
            MeshViewport.SetScene(current);
            RefreshScenePanels();
        }
        if (replaceExisting)
            Log($"Proxy sectors replaced: removed={removed} added={added} instances={filteredCount} files={files.Count} sceneItems={current.Items.Count} (landscape kept)");
        else
            Log($"Proxy sectors appended: added={added} instances={filteredCount} files={files.Count} sceneItems={current.Items.Count} (landscape kept)");
    }

    private void RememberSectorFiles(List<string> files)
    {
        if (files == null || files.Count == 0) return;
        var have = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var item in ProxySectorList.Items)
        {
            if (item is EyeRow row && !string.IsNullOrEmpty(row.Key)) have.Add(row.Key);
        }
        foreach (var f in files)
        {
            if (ProxySectorList.Items.Count >= 500) break;
            if (string.IsNullOrEmpty(f) || !have.Add(f)) continue;
            ProxySectorList.Items.Add(new EyeRow(System.IO.Path.GetFileName(f), f, -1, EyeRow.Kind.SectorFile, false));
        }
    }

    private static string SectorItemKey(LoadedScene.Item it)
    {
        var c = it.WorldCenter;
        string pos = (int)MathF.Round(c.X) + "," + (int)MathF.Round(c.Y) + "," + (int)MathF.Round(c.Z);
        if (!string.IsNullOrEmpty(it.Guid)) return it.Guid + "|" + pos;
        return (it.Name ?? "") + "|" + (it.SourceFile ?? "") + "|" + pos;
    }

    private static void FitSceneBounds(LoadedScene scene)
    {
        if (scene.Items.Count == 0) return;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            var r = new Vector3(it.WorldRadius);
            min = Vector3.Min(min, it.WorldCenter - r);
            max = Vector3.Max(max, it.WorldCenter + r);
        }
        scene.Center = (min + max) * 0.5f;
        scene.Radius = (max - min).Length() * 0.5f;
        if (scene.Radius < 1f) scene.Radius = 1f;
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

    private static ImageSource MakeNodeThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                Brush b = new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,170,220));
                Pen p = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(70,100,140)),1);
                void Cube(double x,double y,double s){ dc.DrawRectangle(b,p,new Rect(x,y,s,s)); dc.DrawLine(p,new Point(x,y),new Point(x+s*0.4,y-s*0.4)); dc.DrawLine(p,new Point(x+s,y),new Point(x+s+s*0.4,y-s*0.4)); dc.DrawLine(p,new Point(x+s*0.4,y-s*0.4),new Point(x+s+s*0.4,y-s*0.4)); dc.DrawLine(p,new Point(x+s+s*0.4,y-s*0.4),new Point(x+s+s*0.4,y+s-s*0.4)); dc.DrawLine(p,new Point(x+s,y+s),new Point(x+s+s*0.4,y+s-s*0.4)); }
                Cube(14,30,14); Cube(32,22,12); Cube(28,38,10);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("NOD"); }
    }

    private static void DrawHuman(DrawingContext dc, double cx, double cy, double s, Brush brush, Pen pen)
    {
        dc.DrawEllipse(brush, pen, new Point(cx, cy- s*0.55), s*0.18, s*0.18); // head
        dc.DrawLine(pen, new Point(cx, cy-s*0.35), new Point(cx, cy+s*0.2)); // body
        dc.DrawLine(pen, new Point(cx-s*0.35, cy-s*0.1), new Point(cx+s*0.35, cy-s*0.1)); // arms
        dc.DrawLine(pen, new Point(cx, cy+s*0.2), new Point(cx-s*0.25, cy+s*0.7)); // leg
        dc.DrawLine(pen, new Point(cx, cy+s*0.2), new Point(cx+s*0.25, cy+s*0.7)); // leg
    }

    private static ImageSource MakeLrentdatThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                Pen pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120)),1.6);
                Brush head = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120));
                DrawHuman(dc, 22, 38, 18, head, pen);
                DrawHuman(dc, 38, 34, 16, head, pen);
                DrawHuman(dc, 48, 42, 14, head, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("LRT"); }
    }

    private static void DrawLeaf(DrawingContext dc, double x, double y, double w, double h)
    {
        var fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,140,90));
        var stroke = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(170,210,170)),1);
        dc.DrawRectangle(fill, stroke, new Rect(x,y,w,h));
        dc.DrawLine(stroke, new Point(x+w*0.65,y), new Point(x+w*0.65,y+h*0.35));
        dc.DrawLine(stroke, new Point(x+w*0.65,y+h*0.35), new Point(x+w,y+h*0.35));
    }

    private static ImageSource MakeLrentThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                DrawLeaf(dc, 5,5,14,18);
                Pen pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120)),1.5);
                Brush head = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220,190,120));
                DrawHuman(dc, 28, 40, 16, head, pen);
                DrawHuman(dc, 44, 36, 14, head, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("LR"); }
    }

    private static void DrawSecdatShape(DrawingContext dc, double ox, double oy, double scale, Brush fill, Pen pen)
    {
        var geo = new StreamGeometry();
        using (var gc=geo.Open())
        {
            gc.BeginFigure(new Point(ox + 10*scale, oy + 22*scale), true, true);
            gc.LineTo(new Point(ox + 30*scale, oy + 10*scale), true, false);
            gc.LineTo(new Point(ox + 54*scale, oy + 20*scale), true, false);
            gc.LineTo(new Point(ox + 50*scale, oy + 46*scale), true, false);
            gc.LineTo(new Point(ox + 26*scale, oy + 54*scale), true, false);
            gc.LineTo(new Point(ox + 8*scale,  oy + 42*scale), true, false);
        }
        geo.Freeze();
        dc.DrawGeometry(fill, pen, geo);
    }

    private static ImageSource MakeSecdatThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                var pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,200,140)),1.8);
                var fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30,120,200,140));
                DrawSecdatShape(dc, 0, 0, 1.0, fill, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("SEC"); }
    }

    private static ImageSource MakeSecThumb()
    {
        try
        {
            int w=64,h=64; var dv=new DrawingVisual();
            using (var dc=dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(45,45,50)), new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(90,90,95)),1), new Rect(0,0,w,h),6,6);
                DrawLeaf(dc, 5,5,14,18);
                var fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30,120,200,140));
                var pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(120,200,140)),1.2);
                DrawSecdatShape(dc, 14, 18, 0.35, fill, pen);
                DrawSecdatShape(dc, 28, 26, 0.35, fill, pen);
                DrawSecdatShape(dc, 18, 34, 0.35, fill, pen);
            }
            var rtb=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        } catch { return MakeTypeThumb("SEC"); }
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

    private void ToggleStreamKind_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Primitives.ToggleButton tb) return;
        bool on = tb.IsChecked == true;
        switch (tb.Tag as string)
        {
            case "actor": MeshViewport.ShowActors = on; Log(on ? "Actors: ON" : "Actors: OFF"); break;
            case "node": MeshViewport.ShowNodes = on; Log(on ? "Nodes: ON" : "Nodes: OFF"); break;
            case "entity": MeshViewport.ShowEntities = on; Log(on ? "Entities: ON" : "Entities: OFF"); break;
            case "tree": MeshViewport.ShowTrees = on; Log(on ? "Trees: ON" : "Trees: OFF"); break;
            case "grass": MeshViewport.ShowGrass = on; Log(on ? "Grass: ON" : "Grass: OFF"); break;
        }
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
    private void SetGizmoWanted(bool on)
    {
        _worldGizmoWanted = on;
        bool show = _activeTab == "world" && on;
        MeshViewport.ShowGizmo = show;
        try { BtnGizmo.IsChecked = show; } catch { }
        try { GizmoModePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed; } catch { }
        if (show) MarkGizmoMode();
        Log("Gizmo: " + (show ? "ON" : "OFF"));
    }

    private void ToggleGizmo_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab != "world")
        {
            BtnGizmo.IsChecked = false;
            MeshViewport.ShowGizmo = false;
            try { GizmoModePanel.Visibility = Visibility.Collapsed; } catch { }
            return;
        }
        SetGizmoWanted(BtnGizmo.IsChecked == true);
    }

    private void SceneMeshesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        try
        {
            if (_syncingListSelection) return;
            if (SceneMeshesList.SelectedIndex < 0) return;
            MeshViewport.Select(SceneMeshesList.SelectedIndex);
            HighlightSectorRow(SceneMeshesList.SelectedIndex);
            RefreshObjectParams();
        }
        catch (Exception ex) { Log("SceneMeshesList select error: " + ex.Message); }
    }

    private void SyncSelectionPanels(int idx)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene != null && SceneMeshesList.Items.Count != scene.Items.Count)
            RefreshScenePanels();
        _syncingListSelection = true;
        try
        {
            if (idx >= 0 && idx < SceneMeshesList.Items.Count)
            {
                SceneMeshesList.SelectedIndex = idx;
                SceneMeshesList.ScrollIntoView(SceneMeshesList.SelectedItem);
                HighlightSectorRow(idx);
            }
            else
            {
                SceneMeshesList.SelectedIndex = -1;
                SectorDataList.SelectedIndex = -1;
            }
        }
        finally { _syncingListSelection = false; }
        RefreshObjectParams();
    }

    private void HighlightSectorRow(int sceneIndex)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || sceneIndex < 0 || sceneIndex >= scene.Items.Count) return;
        string key = string.IsNullOrWhiteSpace(scene.Items[sceneIndex].SourceFile) ? "(no source)" : scene.Items[sceneIndex].SourceFile;
        if (!_sectorRowByKey.TryGetValue(key, out int row) || row < 0 || row >= SectorDataList.Items.Count) return;
        SectorDataList.SelectedIndex = row;
        SectorDataList.ScrollIntoView(SectorDataList.SelectedItem);
    }

    private void SceneMeshesList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (SceneMeshesList.SelectedIndex < 0) return;
            MeshViewport.Select(SceneMeshesList.SelectedIndex);
            RefreshObjectParams();
            MeshViewport.FocusSelected(_camera);
            Log($"Focus scene item #{SceneMeshesList.SelectedIndex}");
        }
        catch (Exception ex) { Log("SceneMeshesList focus error: " + ex.Message); }
    }

    private void EyeToggle_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (sender is not System.Windows.Controls.Button btn || btn.DataContext is not EyeRow row) return;
            e.Handled = true;
            var scene = _demoWorld.Context.Scene ?? MeshViewport.CurrentScene;
            if (scene == null) { Log("Eye toggle: no scene"); return; }
            bool hidden = !RowIsHidden(scene, row);
            SetRowHidden(scene, row, hidden);
            SyncEyeGlyphs(scene);
            Log(hidden ? $"Hidden: {row.Label}" : $"Shown: {row.Label}");
        }
        catch (Exception ex) { Log("Eye toggle error: " + ex.Message); }
    }

    private static bool RowIsHidden(LoadedScene scene, EyeRow row)
    {
        if (row.Mode == EyeRow.Kind.SceneItem)
            return row.SceneIndex >= 0 && row.SceneIndex < scene.Items.Count && scene.Items[row.SceneIndex].Hidden;
        bool any = false;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            if (!EyeMatches(scene.Items[i], row)) continue;
            any = true;
            if (!scene.Items[i].Hidden) return false;
        }
        return any;
    }

    private static void SetRowHidden(LoadedScene scene, EyeRow row, bool hidden)
    {
        if (row.Mode == EyeRow.Kind.SceneItem)
        {
            if (row.SceneIndex >= 0 && row.SceneIndex < scene.Items.Count)
                scene.Items[row.SceneIndex].Hidden = hidden;
            return;
        }
        for (int i = 0; i < scene.Items.Count; i++)
            if (EyeMatches(scene.Items[i], row)) scene.Items[i].Hidden = hidden;
    }

    private static bool EyeMatches(LoadedScene.Item it, EyeRow row)
    {
        switch (row.Mode)
        {
            case EyeRow.Kind.SourceFile:
                string key = string.IsNullOrWhiteSpace(it.SourceFile) ? "(no source)" : it.SourceFile;
                return string.Equals(key, row.Key, StringComparison.OrdinalIgnoreCase);
            case EyeRow.Kind.LandscapeFile:
                return string.Equals(System.IO.Path.GetFileName(it.SourceFile ?? ""), row.Key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(it.Name ?? "", row.Key, StringComparison.OrdinalIgnoreCase);
            case EyeRow.Kind.SectorFile:
                string leaf = System.IO.Path.GetFileName(row.Key) ?? row.Key;
                string src = it.SourceFile ?? "";
                return string.Equals(src, row.Key, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(leaf) && src.IndexOf(leaf, StringComparison.OrdinalIgnoreCase) >= 0);
            default:
                return false;
        }
    }

    private void SyncEyeGlyphs(LoadedScene? scene)
    {
        void Sync(System.Windows.Controls.ListBox box)
        {
            foreach (var obj in box.Items)
            {
                if (obj is not EyeRow row) continue;
                row.SetHidden(scene != null && RowIsHidden(scene, row));
            }
        }
        Sync(SceneMeshesList);
        Sync(SectorDataList);
        Sync(ProxyLandscapesList);
        Sync(ProxySectorList);
    }

    private void RefreshScenePanels()
    {
        try
        {
            SceneMeshesList.Items.Clear();
            SectorDataList.Items.Clear();
            ObjectParamsList.Items.Clear();
            _sectorRowByKey.Clear();
            var scene = MeshViewport.CurrentScene;
            if (scene == null) return;

            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                SceneMeshesList.Items.Add(new EyeRow($"[{i}] {it.Name}", it.SourceFile ?? "", i, EyeRow.Kind.SceneItem, it.Hidden));
            }

            var byFile = new System.Collections.Generic.Dictionary<string, (int count, int hidden)>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                string key = string.IsNullOrWhiteSpace(it.SourceFile) ? "(no source)" : it.SourceFile;
                byFile.TryGetValue(key, out var prev);
                byFile[key] = (prev.count + 1, prev.hidden + (it.Hidden ? 1 : 0));
            }
            int sectorRow = 0;
            foreach (var kv in byFile.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                bool hidden = kv.Value.count > 0 && kv.Value.hidden == kv.Value.count;
                SectorDataList.Items.Add(new EyeRow($"{System.IO.Path.GetFileName(kv.Key)}  ({kv.Value.count})  |  {kv.Key}", kv.Key, -1, EyeRow.Kind.SourceFile, hidden));
                _sectorRowByKey[kv.Key] = sectorRow++;
            }

            SyncEyeGlyphs(scene);
            RefreshObjectParams();
        }
        catch (Exception ex) { Log("RefreshScenePanels error: " + ex.Message); }
    }

    private void RefreshObjectParams()
    {
        try
        {
            ObjectParamsList.Items.Clear();
            var scene = MeshViewport.CurrentScene;
            if (scene == null) return;
            int idx = scene.SelectedIndex;
            if (idx < 0 || idx >= scene.Items.Count) { ObjectParamsList.Items.Add("No selection"); return; }
            var it = scene.Items[idx];
            ObjectParamsList.Items.Add($"Name: {it.Name}");
            ObjectParamsList.Items.Add($"SourceFile: {it.SourceFile}");
            ObjectParamsList.Items.Add($"GUID: {it.Guid}");
            ObjectParamsList.Items.Add($"Template: {it.Template}");
            ObjectParamsList.Items.Add($"WorldCenter: {it.WorldCenter.X:0.###}, {it.WorldCenter.Y:0.###}, {it.WorldCenter.Z:0.###}");
            ObjectParamsList.Items.Add($"Radius: {it.WorldRadius:0.###}");
            ObjectParamsList.Items.Add($"LocalMin: {it.LocalMin.X:0.###}, {it.LocalMin.Y:0.###}, {it.LocalMin.Z:0.###}");
            ObjectParamsList.Items.Add($"LocalMax: {it.LocalMax.X:0.###}, {it.LocalMax.Y:0.###}, {it.LocalMax.Z:0.###}");
            if (it.Mesh?.SubMeshes != null)
            {
                ObjectParamsList.Items.Add($"Submeshes: {it.Mesh.SubMeshes.Length}");
                for (int si = 0; si < it.Mesh.SubMeshes.Length; si++)
                {
                    var sm = it.Mesh.SubMeshes[si];
                    ObjectParamsList.Items.Add($"  [{si}] mat={sm.MaterialName} verts={sm.Vertices?.Length ?? 0} tris={(sm.Indices?.Length ?? 0)/3} tex={(sm.TextureDds != null ? "yes" : "no")}");
                }
            }
        }
        catch (Exception ex) { Log("RefreshObjectParams error: " + ex.Message); }
    }

    private void SceneMeshes_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var scene = MeshViewport.CurrentScene;
            var sb = new StringBuilder();
            if (scene == null || scene.Items.Count == 0)
            {
                sb.AppendLine("Scene is empty.");
            }
            else
            {
                sb.AppendLine($"Items: {scene.Items.Count}");
                sb.AppendLine($"Center: {scene.Center}");
                sb.AppendLine($"Radius: {scene.Radius:0.##}");
                sb.AppendLine();
                for (int i = 0; i < scene.Items.Count; i++)
                {
                    var it = scene.Items[i];
                    int subs = it.Mesh?.SubMeshes?.Length ?? 0;
                    int verts = 0; int tris = 0;
                    if (it.Mesh?.SubMeshes != null)
                    {
                        foreach (var sm in it.Mesh.SubMeshes) { verts += sm.Vertices?.Length ?? 0; tris += (sm.Indices?.Length ?? 0) / 3; }
                    }
                    sb.AppendLine($"[{i}] {it.Name}");
                    sb.AppendLine($"    center={it.WorldCenter} radius={it.WorldRadius:0.##} subs={subs} verts={verts} tris={tris}");
                }
            }
            ShowTextWindow("Scene Meshes", sb.ToString());
        }
        catch (Exception ex) { Log("SceneMeshes error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "Scene Meshes"); }
    }

    private void LandscapeList_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Log("Landscape list: scanning...");
            _resolver.Paks = _paks;
            _resolver.IndexRoots();
            var sb = new StringBuilder();
            int found = 0;

            // scan loose world files
            foreach (var root in _resolver.Roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
                    if (ext != ".node" && ext != ".lrentdat") continue;
                    try
                    {
                        byte[] data = File.ReadAllBytes(path);
                        if (ext == ".node")
                        {
                            var nf = NodeFile.Read(data);
                            int lc = nf.MeshRefs.Count(m => (m.MeshFileName ?? "").IndexOf("landscape", StringComparison.OrdinalIgnoreCase) >= 0);
                            if (lc > 0) { sb.AppendLine($"[NODE] {path}  landscapeRefs={lc} meshRefs={nf.MeshRefs.Count}"); found++; }
                        }
                        else
                        {
                            var refs = LrentdatExtractor.ExtractRefs(data);
                            int lc = refs.Count(r => (r.MeshFile ?? "").IndexOf("landscape", StringComparison.OrdinalIgnoreCase) >= 0);
                            if (lc > 0) { sb.AppendLine($"[LRENT] {path}  landscapeRefs={lc} totalRefs={refs.Count}"); found++; }
                        }
                    }
                    catch { }
                }
            }

            // scan PAK entries
            foreach (var pak in _paks.Paks)
            {
                foreach (var entry in pak.Archive.Entries)
                {
                    string name = (entry.Name ?? "").Replace('\\','/');
                    string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
                    if (ext != ".node" && ext != ".lrentdat") continue;
                    try
                    {
                        byte[] data = pak.VolumePaths.Length > 1 ? pak.Archive.ReadEntry(entry, pak.VolumePaths) : pak.Archive.ReadEntry(entry, pak.PakPath);
                        if (ext == ".node")
                        {
                            var nf = NodeFile.Read(data);
                            int lc = nf.MeshRefs.Count(m => (m.MeshFileName ?? "").IndexOf("landscape", StringComparison.OrdinalIgnoreCase) >= 0);
                            if (lc > 0) { sb.AppendLine($"[PAK NODE] {name}  landscapeRefs={lc} meshRefs={nf.MeshRefs.Count}"); found++; }
                        }
                        else
                        {
                            var refs = LrentdatExtractor.ExtractRefs(data);
                            int lc = refs.Count(r => (r.MeshFile ?? "").IndexOf("landscape", StringComparison.OrdinalIgnoreCase) >= 0);
                            if (lc > 0) { sb.AppendLine($"[PAK LRENT] {name}  landscapeRefs={lc} totalRefs={refs.Count}"); found++; }
                        }
                    }
                    catch { }
                }
            }

            if (found == 0) sb.AppendLine("No landscape refs found. Load PAK or add data folder first.");
            sb.Insert(0, $"Landscape list: {found} files\n\n");
            Log($"Landscape list: {found} files");
            ShowTextWindow("Landscape List", sb.ToString());
        }
        catch (Exception ex) { Log("LandscapeList error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "Landscape List"); }
    }

    private void ProxySectorList_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Log("Proxy sector list: scanning...");
            _resolver.Paks = _paks;
            _resolver.IndexRoots();
            var sb = new StringBuilder();
            int secCount = 0, nodeCount = 0, lrentCount = 0;

            void AddLine(string tag, string name)
            {
                sb.AppendLine($"[{tag}] {name}");
            }

            foreach (var root in _resolver.Roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
                    if (ext == ".secdat" || ext == ".sec") { AddLine("SEC", path); secCount++; }
                    else if (ext == ".node") { AddLine("NODE", path); nodeCount++; }
                    else if (ext == ".lrentdat" || ext == ".lrent") { AddLine("LRENT", path); lrentCount++; }
                }
            }

            foreach (var pak in _paks.Paks)
            {
                foreach (var entry in pak.Archive.Entries)
                {
                    string name = (entry.Name ?? "").Replace('\\','/');
                    string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
                    if (ext == ".secdat" || ext == ".sec") { AddLine("PAK SEC", name); secCount++; }
                    else if (ext == ".node") { AddLine("PAK NODE", name); nodeCount++; }
                    else if (ext == ".lrentdat" || ext == ".lrent") { AddLine("PAK LRENT", name); lrentCount++; }
                }
            }

            sb.Insert(0, $"Proxy/sector files: sec={secCount} node={nodeCount} lrent={lrentCount}\n\n");
            Log($"Proxy sector list: sec={secCount} node={nodeCount} lrent={lrentCount}");
            ShowTextWindow("Proxy Sector List", sb.ToString());
        }
        catch (Exception ex) { Log("ProxySectorList error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "Proxy Sector List"); }
    }

    private void MoveViewportTo(Grid? target)
    {
        try
        {
            if (ViewportPanel == null || target == null) return;
            if (ReferenceEquals(ViewportPanel.Parent, target)) return;
            if (ViewportPanel.Parent is Panel oldParent) oldParent.Children.Remove(ViewportPanel);
            Grid.SetRow(ViewportPanel, 0);
            Grid.SetColumn(ViewportPanel, 0);
            Grid.SetRowSpan(ViewportPanel, 1);
            Grid.SetColumnSpan(ViewportPanel, 1);
            ViewportPanel.Margin = new Thickness(0);
            target.Children.Insert(0, ViewportPanel);
        }
        catch (Exception ex) { try { Log("Viewport move error: " + ex.Message); } catch { } }
    }

    private void SetMainTab(string tab)
    {
        try
        {
            if (tab != _activeTab)
            {
                SaveCurrentTabState();
                _activeTab = tab;
                _camera = ActiveCamera;
                MeshViewport.ActiveContext = ActiveContext;
                if (tab == "world" || tab == "anim" || tab == "viewer")
                    LoadTabState(CurrentTabState);
            }
            else
            {
                _camera = ActiveCamera;
                MeshViewport.ActiveContext = ActiveContext;
            }

            void StyleTab(Button? b, bool active)
            {
                if (b == null) return;
                b.Background = new SolidColorBrush(active ? Color.FromRgb(0x2D,0x2D,0x30) : Color.FromRgb(0x1E,0x1E,0x1E));
                b.Foreground = new SolidColorBrush(active ? Colors.White : Color.FromRgb(0xCC,0xCC,0xCC));
                b.BorderBrush = new SolidColorBrush(active ? Color.FromRgb(0xC5,0x6A,0x22) : Color.FromRgb(0x44,0x44,0x44));
                b.BorderThickness = new Thickness(0,0,0, active ? 2 : 0);
            }
            StyleTab(TabWorldBtn, tab=="world");
            StyleTab(TabAnimBtn, tab=="anim");
            StyleTab(TabViewerBtn, tab=="viewer");
            StyleTab(TabScriptsBtn, tab=="scripts");
            StyleTab(TabPakBtn, tab=="pak");

            if (_activeTab == "world") _worldGizmoWanted = BtnGizmo.IsChecked == true;
            bool gizmoOn = (tab == "world") && _worldGizmoWanted;
            MeshViewport.ShowGizmo = gizmoOn;
            try { BtnGizmo.IsChecked = gizmoOn; } catch { }
            try { GizmoModePanel.Visibility = gizmoOn ? Visibility.Visible : Visibility.Collapsed; } catch { }

            if (WorldViewPanel != null) WorldViewPanel.Visibility = tab == "world" ? Visibility.Visible : Visibility.Collapsed;
            if (ScriptsViewPanel != null) ScriptsViewPanel.Visibility = tab == "scripts" ? Visibility.Visible : Visibility.Collapsed;
            if (PakViewPanel != null) PakViewPanel.Visibility = tab == "pak" ? Visibility.Visible : Visibility.Collapsed;
            if (AnimAdminViewPanel != null) AnimAdminViewPanel.Visibility = tab == "anim" ? Visibility.Visible : Visibility.Collapsed;
            if (Viewer3DViewPanel != null) Viewer3DViewPanel.Visibility = tab == "viewer" ? Visibility.Visible : Visibility.Collapsed;
            if (WorldActionsPanel != null) WorldActionsPanel.Visibility = tab == "world" ? Visibility.Visible : Visibility.Collapsed;
            if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = _actorSkin != null;
            if (tab == "anim") EnsureAnimBrowser();

            // Viewport overlay pictograms stay always visible (no other window may hide them).
            if (ViewportOverlay != null) ViewportOverlay.Visibility = Visibility.Visible;
            if (ViewportOverlayLeft != null) ViewportOverlayLeft.Visibility = Visibility.Visible;
            if (ViewportOverlayBottomLeft != null) ViewportOverlayBottomLeft.Visibility = Visibility.Visible;
            if (BtnResetView != null) BtnResetView.Visibility = Visibility.Visible;
        }
        catch { }
    }

    private void WorldTab_Click(object sender, RoutedEventArgs e) => SetMainTab("world");
    private void AnimationAdminTab_Click(object sender, RoutedEventArgs e) => SetMainTab("anim");
    private void Viewer3DTab_Click(object sender, RoutedEventArgs e) => SetMainTab("viewer");
    private void ScriptsTab_Click(object sender, RoutedEventArgs e) => SetMainTab("scripts");
    private void PakTab_Click(object sender, RoutedEventArgs e) => SetMainTab("pak");

    private void UnpackPak_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dlg = new OpenFileDialog { Filter = "G3 PAK (*.pak;*.p00)|*.pak;*.p00|All files (*.*)|*.*", Title = "Open PAK to unpack" };
            if (dlg.ShowDialog(this) != true) return;
            var outDlg = new OpenFolderDialog { Title = "Select output folder" };
            if (outDlg.ShowDialog(this) != true) return;
            var arch = GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Open(dlg.FileName);
            arch.Unpack(outDlg.FolderName, dlg.FileName);
            Log($"PAK unpacked: {dlg.FileName} -> {outDlg.FolderName} ({arch.Entries.Count} entries)");
            MessageBox.Show(this, $"Unpacked {arch.Entries.Count} entries to\n{outDlg.FolderName}", "PAK Unpack");
        }
        catch (Exception ex) { Log("PAK unpack error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "PAK Unpack"); }
    }

    private void PackPak_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var inDlg = new OpenFolderDialog { Title = "Select folder to pack" };
            if (inDlg.ShowDialog(this) != true) return;
            var dlg = new SaveFileDialog { Filter = "G3 PAK (*.pak)|*.pak|All files (*.*)|*.*", Title = "Save PAK" };
            if (dlg.ShowDialog(this) != true) return;
            GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Pack(inDlg.FolderName, dlg.FileName);
            Log($"PAK packed: {inDlg.FolderName} -> {dlg.FileName}");
            MessageBox.Show(this, $"Packed to\n{dlg.FileName}", "PAK Pack");
        }
        catch (Exception ex) { Log("PAK pack error: " + ex.Message); MessageBox.Show(this, ex.ToString(), "PAK Pack"); }
    }

    private bool _aniScrubbing;
    private void AniTimeline_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e) { _aniScrubbing = true; }
    private void AniTimeline_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e) { _aniScrubbing = false; }
    private void AniTimeline_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        try
        {
            if (!_aniScrubbing || _currentMotion == null) return;
            _animTime = (float)AniTimeline.Value;
            if (_animTime < 0) _animTime = 0;
            if (_actorSkin != null) ApplyActorSkinning();
            else
            {
                var sc = MeshViewport.CurrentScene;
                if (sc != null && _animItemIndex >= 0 && _animItemIndex < sc.Items.Count)
                {
                    // fallback handled by render tick; just update time
                }
            }
        }
        catch { }
    }

    private static void ShowTextWindow(string title, string text)
    {
        var w = new Window { Title = title, Width = 1000, Height = 700, Owner = Application.Current?.MainWindow };
        w.Content = new TextBox { Text = text, IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas"), TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(8) };
        w.Show();
    }
}
