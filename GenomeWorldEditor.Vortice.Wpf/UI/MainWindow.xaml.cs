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
    private bool _bboxAuditRunning;
    private bool _syncingListSelection;
    private int _dataLoadGen;
    private readonly System.Collections.Generic.List<DataListItem> _meshThumbQueue = new();
    private int _meshThumbCursor;
    private int _meshThumbsBudget;
    private string _indexedBrowserRoots = "";
    private readonly System.Collections.Generic.Dictionary<string, int> _sectorRowByKey = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.HashSet<string> _sectorExpanded = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.List<LoadedScene.Item> _sceneClip = new();
    private int _pasteGen;
    private bool _sectorTreeReady;
    private bool _listsHeld;
    private bool _sectorTouchHold;
    private readonly System.Collections.Generic.HashSet<string> _sectorTouched = new(System.StringComparer.OrdinalIgnoreCase);
    private bool _sectorRootOpened;
    private string? _sectorTreeRoot;
    private string? _rawProjectDir;
    private GenomeWorldEditor.Dx11.Formats.World.EntityCatalog.Book? _entityBook;
    private string? _projectDir;
    private string _openWorldDir = "";
    private int _sectorFillGen;
    private readonly System.Collections.Generic.Dictionary<string, int> _sectorFillToken = new(System.StringComparer.OrdinalIgnoreCase);
    private System.Collections.Generic.Dictionary<string, (int count, int hidden)>? _sectorStatFiles;
    private System.Collections.Generic.Dictionary<string, (int count, int hidden)>? _sectorStatDirs;
    private readonly System.Collections.Generic.Dictionary<string, PayloadRow[]> _payloadCache = new(System.StringComparer.OrdinalIgnoreCase);
    private string _sectorFocusFile = "";
    private string _sectorFocusGuid = "";
    private readonly System.Collections.Generic.HashSet<string> _payloadLoading = new(System.StringComparer.OrdinalIgnoreCase);
    private bool _syncNav;
    private bool _sectorStemsReady;
    private readonly System.Collections.Generic.Dictionary<string, string> _sectorStemFolder = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>> _secNameCache = new(System.StringComparer.OrdinalIgnoreCase);
    private string? _soloSectorKey;
    private System.Collections.Generic.Dictionary<LoadedScene.Item, bool>? _soloPrevHidden;
    private bool _assignArmed;
    private readonly System.Collections.Generic.List<LoadedScene.Item> _assignItems = new();
    private string _saveDataFolder = "";
    private bool _saveOverwrite;
    private bool _saveBusy;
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
        try { if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = _actorSkin != null; } catch { }
        SetAnimTransportVisible(_currentMotion != null);
        RefreshScenePanels();
    }
    private enum SceneOpKind { Transform, Insert, Remove }
    private sealed class SceneOp
    {
        public SceneOpKind Kind;
        public LoadedScene.Item Item = null!;
        public int Index;
        public System.Numerics.Matrix4x4 Before;
        public System.Numerics.Matrix4x4 After;
        public System.Numerics.Vector3 CBefore;
        public System.Numerics.Vector3 CAfter;
        public LoadedScene.Item[]? Group;
        public int[]? GroupIndex;
        public System.Numerics.Matrix4x4[]? BeforeM;
        public System.Numerics.Matrix4x4[]? AfterM;
        public System.Numerics.Vector3[]? BeforeC;
        public System.Numerics.Vector3[]? AfterC;
    }
    private readonly System.Collections.Generic.Stack<SceneOp> _undo = new();
    private readonly System.Collections.Generic.Stack<SceneOp> _redo = new();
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
            _savedDocks.Clear();
            _savedLayouts.Clear();
            _uiPrefs.Clear();
            foreach (var line in System.IO.File.ReadAllLines(found))
            {
                if (line.StartsWith("root=", StringComparison.OrdinalIgnoreCase))
                {
                    var p = line.Substring(5).Trim();
                    if (Directory.Exists(p)) _resolver.AddRoot(p);
                }
                else if (line.StartsWith("docklayout=", StringComparison.OrdinalIgnoreCase))
                {
                    var body = line.Substring(11).Trim();
                    int colon = body.IndexOf(':');
                    if (colon > 0) _savedLayouts[body.Substring(0, colon)] = body.Substring(colon + 1);
                }
                else if (line.StartsWith("dock=", StringComparison.OrdinalIgnoreCase))
                {
                    var body = line.Substring(5).Trim();
                    int colon = body.IndexOf(':');
                    if (colon > 0) _savedDocks[body.Substring(0, colon)] = body.Substring(colon + 1);
                }
                else
                    TakeUiPref(line);
            }
            Log($"Settings loaded: {found} roots={_resolver.Roots.Count} docks={_savedDocks.Count}");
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
            AppendDockLines(lines);
            AppendUiLines(lines);
            System.IO.File.WriteAllLines(SettingsFilePath, lines);
        }
        catch { }
    }

    private static readonly string[] UiPrefKeys = { "win", "datasort", "dataicons", "hidelrgeo", "secfocus", "navmesh", "camdst", "camspd", "tex", "collider", "bbox", "wire", "wireall", "gizmo", "gizmode", "show", "savedata", "saveover", "theme" };

    private void TakeUiPref(string line)
    {
        int eq = line.IndexOf('=');
        if (eq <= 0) return;
        string key = line.Substring(0, eq).Trim();
        string val = line.Substring(eq + 1).Trim();
        if (key.Equals("docksize", StringComparison.OrdinalIgnoreCase))
        {
            int colon = val.IndexOf(':');
            if (colon > 0) _uiPrefs["docksize:" + val.Substring(0, colon).Trim().ToLowerInvariant()] = val.Substring(colon + 1).Trim();
            return;
        }
        for (int i = 0; i < UiPrefKeys.Length; i++)
        {
            if (key.Equals(UiPrefKeys[i], StringComparison.OrdinalIgnoreCase))
            {
                _uiPrefs[UiPrefKeys[i]] = val;
                return;
            }
        }
    }

    private void ApplyUiChrome()
    {
        ApplySavePrefs();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            if (_uiPrefs.TryGetValue("win", out var win))
            {
                var p = win.Split(',');
                if (p.Length >= 4
                    && double.TryParse(p[0], System.Globalization.NumberStyles.Float, inv, out double x)
                    && double.TryParse(p[1], System.Globalization.NumberStyles.Float, inv, out double y)
                    && double.TryParse(p[2], System.Globalization.NumberStyles.Float, inv, out double w)
                    && double.TryParse(p[3], System.Globalization.NumberStyles.Float, inv, out double h)
                    && w >= 640 && h >= 480)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Left = x;
                    Top = y;
                    Width = w;
                    Height = h;
                    if (p.Length >= 5 && p[4].Trim().Equals("Maximized", StringComparison.OrdinalIgnoreCase))
                        WindowState = WindowState.Maximized;
                }
            }
        }
        catch { }
        try
        {
            ApplyDockPref("left", ColDockLeft, null, 40);
            ApplyDockPref("right", ColDockRight, null, 40);
            ApplyDockPref("top", null, RowDockTop, 24);
            ApplyDockPref("bottom", null, RowDockBottom, 24);
            ApplyDockPref("outertop", null, RowDockOuterTop, 24);
            ApplyDockPref("outerbottom", null, RowDockOuterBottom, 24);
        }
        catch { }
        try
        {
            if (_uiPrefs.TryGetValue("datasort", out var sort) && (sort == "name" || sort == "size" || sort == "format"))
            {
                _dataSortMode = sort;
                BtnDataSort.Content = sort switch { "size" => "⇅ Size", "format" => "⇅ Format", _ => "⇅ Name" };
            }
            if (_uiPrefs.TryGetValue("dataicons", out var icons) && PrefOn(icons))
            {
                BtnDataIcons.IsChecked = true;
                DataList.ItemsPanel = CreateItemsPanelTemplate("WrapPanel");
                DataList.ItemTemplate = CreateIconTemplate();
            }
            if (_uiPrefs.TryGetValue("hidelrgeo", out var hide))
                ChkHideLrgeo.IsChecked = PrefOn(hide);
            if (_uiPrefs.TryGetValue("secfocus", out var secFocus))
                ChkSectorAutofocus.IsChecked = PrefOn(secFocus);
            bool navOn = _uiPrefs.TryGetValue("navmesh", out var nav) && PrefOn(nav);
            _uiPrefs.TryGetValue("navpart", out var navPart);
            _navMode = !navOn ? NavMode.Off : navPart == "sheet" ? NavMode.Sheet : navPart == "points" ? NavMode.Points : NavMode.All;
            _syncNav = true;
            BtnNavMap.IsChecked = _navMode != NavMode.Off;
            MeshViewport.NavVisible = false;
            _syncNav = false;
            if (_uiPrefs.TryGetValue("camdst", out var dst) && double.TryParse(dst, System.Globalization.NumberStyles.Float, inv, out double cam))
                CullRadiusSlider.Value = Math.Clamp(cam, CullRadiusSlider.Minimum, CullRadiusSlider.Maximum);
            if (_uiPrefs.TryGetValue("camspd", out var spd) && double.TryParse(spd, System.Globalization.NumberStyles.Float, inv, out double fly))
                FlySpeedSlider.Value = Math.Clamp(fly, FlySpeedSlider.Minimum, FlySpeedSlider.Maximum);
            ApplyTogglePref("tex", BtnTex, v => MeshViewport.ShowTextures = v);
            ApplyTogglePref("collider", BtnCollider, v => MeshViewport.ShowActorColliders = v);
            ApplyTogglePref("bbox", BtnBBox, v => MeshViewport.ShowBBox = v);
            ApplyTogglePref("wire", BtnWire, v => MeshViewport.ShowWireframe = v);
            ApplyTogglePref("wireall", BtnWireAll, v => MeshViewport.ShowWireframeAll = v);
            if (_uiPrefs.TryGetValue("gizmo", out var gizmo))
            {
                _worldGizmoWanted = PrefOn(gizmo);
                bool show = _worldGizmoWanted && _activeTab == "world";
                MeshViewport.ShowGizmo = show;
                BtnGizmo.IsChecked = show;
                GizmoModePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_uiPrefs.TryGetValue("gizmode", out var mode))
            {
                MeshViewport.GizmoMode = mode switch
                {
                    "rotate" => MeshViewport.GizmoModeKind.Rotate,
                    "scale" => MeshViewport.GizmoModeKind.Scale,
                    _ => MeshViewport.GizmoModeKind.Move
                };
                if (MeshViewport.ShowGizmo) MarkGizmoMode();
            }
            if (_uiPrefs.TryGetValue("show", out var showFlags))
            {
                var set = new System.Collections.Generic.HashSet<string>(showFlags.Split(','), StringComparer.OrdinalIgnoreCase);
                MeshViewport.ShowActors = set.Contains("actor");
                MeshViewport.ShowNodes = set.Contains("node");
                MeshViewport.ShowEntities = set.Contains("entity");
                MeshViewport.ShowTrees = set.Contains("tree");
                MeshViewport.ShowGrass = set.Contains("grass");
            }
            bool light = _uiPrefs.TryGetValue("theme", out var theme) && theme.Equals("light", StringComparison.OrdinalIgnoreCase);
            UiTheme.SetLight(light);
            if (MenuLightTheme != null) MenuLightTheme.IsChecked = light;
            SetMainTab(_activeTab);
        }
        catch { }
    }

    private void ApplyDockPref(string edge, ColumnDefinition? col, RowDefinition? row, double min)
    {
        if (!_uiPrefs.TryGetValue("docksize:" + edge, out var text)) return;
        if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double px) || px < min) return;
        if (col != null) col.Width = new GridLength(px);
        if (row != null) row.Height = new GridLength(px);
    }

    private void ApplyTogglePref(string key, System.Windows.Controls.Primitives.ToggleButton button, Action<bool> apply)
    {
        if (!_uiPrefs.TryGetValue(key, out var text)) return;
        bool on = PrefOn(text);
        button.IsChecked = on;
        apply(on);
    }

    private static bool PrefOn(string text) => text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase);

    private void AppendUiLines(System.Collections.Generic.List<string> lines)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            Rect b = WindowState == WindowState.Minimized ? RestoreBounds : new Rect(Left, Top, Width, Height);
            string state = WindowState == WindowState.Maximized ? "Maximized" : "Normal";
            if (b.Width >= 640 && b.Height >= 480)
                lines.Add(string.Format(inv, "win={0:0},{1:0},{2:0},{3:0},{4}", b.Left, b.Top, b.Width, b.Height, state));
            void Dock(string edge, GridLength len, double min)
            {
                if (len.GridUnitType == GridUnitType.Pixel && len.Value >= min)
                    lines.Add(string.Format(inv, "docksize={0}:{1:0.#}", edge, len.Value));
            }
            Dock("left", ColDockLeft.Width, 40);
            Dock("right", ColDockRight.Width, 40);
            Dock("top", RowDockTop.Height, 24);
            Dock("bottom", RowDockBottom.Height, 24);
            Dock("outertop", RowDockOuterTop.Height, 24);
            Dock("outerbottom", RowDockOuterBottom.Height, 24);
            lines.Add("datasort=" + _dataSortMode);
            lines.Add("dataicons=" + (BtnDataIcons.IsChecked == true ? "1" : "0"));
            lines.Add("hidelrgeo=" + (ChkHideLrgeo.IsChecked == true ? "1" : "0"));
            lines.Add("secfocus=" + (ChkSectorAutofocus.IsChecked == true ? "1" : "0"));
            lines.Add("navmesh=" + (_navMode != NavMode.Off ? "1" : "0"));
            lines.Add("navpart=" + (_navMode == NavMode.Sheet ? "sheet" : _navMode == NavMode.Points ? "points" : "all"));
            lines.Add(string.Format(inv, "camdst={0:0}", CullRadiusSlider.Value));
            lines.Add(string.Format(inv, "camspd={0:0}", FlySpeedSlider.Value));
            lines.Add("tex=" + (BtnTex.IsChecked == true ? "1" : "0"));
            lines.Add("collider=" + (BtnCollider.IsChecked == true ? "1" : "0"));
            lines.Add("bbox=" + (BtnBBox.IsChecked == true ? "1" : "0"));
            lines.Add("wire=" + (BtnWire.IsChecked == true ? "1" : "0"));
            lines.Add("wireall=" + (BtnWireAll.IsChecked == true ? "1" : "0"));
            lines.Add("gizmo=" + (_worldGizmoWanted ? "1" : "0"));
            string gizmode = MeshViewport.GizmoMode switch
            {
                MeshViewport.GizmoModeKind.Rotate => "rotate",
                MeshViewport.GizmoModeKind.Scale => "scale",
                _ => "move"
            };
            lines.Add("gizmode=" + gizmode);
            var shown = new System.Collections.Generic.List<string>();
            if (MeshViewport.ShowActors) shown.Add("actor");
            if (MeshViewport.ShowNodes) shown.Add("node");
            if (MeshViewport.ShowEntities) shown.Add("entity");
            if (MeshViewport.ShowTrees) shown.Add("tree");
            if (MeshViewport.ShowGrass) shown.Add("grass");
            lines.Add("show=" + string.Join(",", shown));
            if (!string.IsNullOrWhiteSpace(_saveDataFolder))
                lines.Add("savedata=" + _saveDataFolder);
            lines.Add("saveover=" + (_saveOverwrite ? "1" : "0"));
            lines.Add("theme=" + (UiTheme.Light ? "light" : "dark"));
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
        int guard = 0;
        while (obj != null && guard++ < 48)
        {
            if (obj is System.Windows.Controls.Primitives.MenuBase || obj is System.Windows.Controls.MenuItem) return true;
            obj = ParentOf(obj);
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

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.TextBox) return;
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        bool ctrl = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0;
        bool plain = System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None;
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

    private void UndoScene()
    {
        if (_undo.Count == 0) return;
        var op = _undo.Pop();
        ApplySceneOp(op, forward: false);
        _redo.Push(op);
        Log("Undo");
    }

    private void RedoScene()
    {
        if (_redo.Count == 0) return;
        var op = _redo.Pop();
        ApplySceneOp(op, forward: true);
        _undo.Push(op);
        Log("Redo");
    }

    private void ApplySceneOp(SceneOp op, bool forward)
    {
        if (op.Kind == SceneOpKind.Transform)
        {
            if (op.Group != null && op.BeforeM != null && op.AfterM != null && op.BeforeC != null && op.AfterC != null)
            {
                for (int i = 0; i < op.Group.Length; i++)
                {
                    op.Group[i].Transform = forward ? op.AfterM[i] : op.BeforeM[i];
                    op.Group[i].WorldCenter = forward ? op.AfterC[i] : op.BeforeC[i];
                }
                return;
            }
            op.Item.Transform = forward ? op.After : op.Before;
            op.Item.WorldCenter = forward ? op.CAfter : op.CBefore;
            return;
        }
        bool insert = op.Kind == SceneOpKind.Insert ? forward : !forward;
        HoldSectorTouch();
        try
        {
        if (op.Group != null && op.GroupIndex != null)
        {
            if (insert)
            {
                var order = Enumerable.Range(0, op.Group.Length).OrderBy(i => op.GroupIndex[i]).ToArray();
                for (int k = 0; k < order.Length; k++)
                {
                    int i = order[k];
                    AttachItem(op.Group[i], op.GroupIndex[i], refreshLists: false);
                }
            }
            else
            {
                var order = Enumerable.Range(0, op.Group.Length).OrderByDescending(i => op.GroupIndex[i]).ToArray();
                for (int k = 0; k < order.Length; k++)
                    DetachItem(op.Group[order[k]], refreshLists: false);
            }
            RefreshObjectParams();
            RefreshSelectedGroups();
            var sc = MeshViewport.CurrentScene;
            SyncSelectionPanels(sc?.SelectedIndex ?? -1);
            return;
        }
        if (insert) AttachItem(op.Item, op.Index, refreshLists: false);
        else DetachItem(op.Item, refreshLists: false);
        RefreshObjectParams();
        RefreshSelectedGroups();
        }
        finally { ReleaseSectorTouch(); }
    }

    private void DeleteSelected()
    {
        if (_activeTab != "world") return;
        var sc = MeshViewport.CurrentScene;
        if (sc == null) return;
        int[] ids = MeshViewport.SelectedIndices();
        if (ids.Length == 0) return;
        Array.Sort(ids);
        var items = new LoadedScene.Item[ids.Length];
        for (int i = 0; i < ids.Length; i++) items[i] = sc.Items[ids[i]];
        HoldSectorTouch();
        try
        {
        for (int i = ids.Length - 1; i >= 0; i--) DetachItem(items[i], refreshLists: false);
        MeshViewport.Select(-1);
        SyncSelectionPanels(-1);
        _undo.Push(new SceneOp { Kind = SceneOpKind.Remove, Item = items[0], Index = ids[0], Group = items, GroupIndex = ids });
        _redo.Clear();
        RefreshObjectParams();
        RefreshSelectedGroups();
        Log(ids.Length == 1 ? $"Deleted {items[0].Name}" : $"Deleted {ids.Length}");
        }
        finally { ReleaseSectorTouch(); }
    }

    private static bool IsInList(System.Windows.DependencyObject? el, System.Windows.Controls.ListBox list)
    {
        while (el != null)
        {
            if (ReferenceEquals(el, list)) return true;
            if (el is System.Windows.Media.Visual || el is System.Windows.Media.Media3D.Visual3D)
                el = System.Windows.Media.VisualTreeHelper.GetParent(el);
            else
                el = System.Windows.LogicalTreeHelper.GetParent(el);
        }
        return false;
    }

    private static bool IsEyeSource(System.Windows.DependencyObject? el)
    {
        while (el != null)
        {
            if (el is System.Windows.Controls.Button) return true;
            if (el is System.Windows.Media.Visual || el is System.Windows.Media.Media3D.Visual3D)
                el = System.Windows.Media.VisualTreeHelper.GetParent(el);
            else
                break;
        }
        return false;
    }


    private void DetachItem(LoadedScene.Item item, bool refreshLists = true)
    {
        var sc = MeshViewport.CurrentScene;
        if (sc == null) return;
        int i = sc.Items.IndexOf(item);
        if (i < 0) return;
        bool listSynced = SceneMeshesList.Items.Count == sc.Items.Count;
        sc.Items.RemoveAt(i);
        MeshViewport.NoteItemRemoved(i);
        ShiftSelectionAfterRemove(sc, i);
        if (!refreshLists && listSynced && i < SceneMeshesList.Items.Count)
        {
            _syncingListSelection = true;
            try
            {
                SceneMeshesList.Items.RemoveAt(i);
                for (int k = i; k < SceneMeshesList.Items.Count; k++)
                    if (SceneMeshesList.Items[k] is EyeRow row) row.SceneIndex = k;
                AdjustSectorRow(item.SourceFile, -1);
            }
            finally { _syncingListSelection = false; }
            if (sc.SelectedIndex < 0) MeshViewport.Select(-1);
            SyncSelectionPanels(sc.SelectedIndex);
            return;
        }
        NoteSectorTouch(item.SourceFile);
        if (sc.SelectedIndex < 0) MeshViewport.Select(-1);
        RefreshScenePanels();
        SyncSelectionPanels(sc.SelectedIndex);
    }

    private void AttachItem(LoadedScene.Item item, int index, bool refreshLists = true)
    {
        var sc = MeshViewport.CurrentScene ?? new LoadedScene();
        bool fresh = MeshViewport.CurrentScene == null;
        if (index < 0) index = 0;
        if (index > sc.Items.Count) index = sc.Items.Count;
        bool listSynced = !fresh && SceneMeshesList.Items.Count == sc.Items.Count;
        sc.Items.Insert(index, item);
        if (fresh) MeshViewport.SetScene(sc);
        else MeshViewport.NoteItemInserted(index);
        ShiftSelectionAfterInsert(sc, index);
        MeshViewport.Select(index);
        if (!refreshLists && listSynced)
        {
            for (int k = index; k < SceneMeshesList.Items.Count; k++)
                if (SceneMeshesList.Items[k] is EyeRow row) row.SceneIndex = k + 1;
            SceneMeshesList.Items.Insert(index, new EyeRow(SceneRowLabel(index, item), item.SourceFile ?? "", index, EyeRow.Kind.SceneItem, item.Hidden));
            AdjustSectorRow(item.SourceFile, 1);
            SyncSelectionPanels(index);
            return;
        }
        NoteSectorTouch(item.SourceFile);
        RefreshScenePanels();
        SyncSelectionPanels(index);
    }

    private static void ShiftSelectionAfterRemove(LoadedScene sc, int removed)
    {
        for (int i = sc.Selected.Count - 1; i >= 0; i--)
        {
            if (sc.Selected[i] == removed) sc.Selected.RemoveAt(i);
            else if (sc.Selected[i] > removed) sc.Selected[i]--;
        }
        if (sc.SelectedIndex == removed) sc.SelectedIndex = sc.Selected.Count == 0 ? -1 : sc.Selected[sc.Selected.Count - 1];
        else if (sc.SelectedIndex > removed) sc.SelectedIndex--;
    }

    private static void ShiftSelectionAfterInsert(LoadedScene sc, int index)
    {
        for (int i = 0; i < sc.Selected.Count; i++)
            if (sc.Selected[i] >= index) sc.Selected[i]++;
        if (sc.SelectedIndex >= index) sc.SelectedIndex++;
    }

    private void AdjustSectorRow(string? source, int delta)
    {
        _ = delta;
        NoteSectorTouch(source);
    }

    private readonly object _logGate = new();
    private readonly List<string> _logPending = new();
    private bool _logFlushPosted;

    private void Log(string msg)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
        try { System.IO.File.AppendAllText(_logFile, line + Environment.NewLine); } catch { }
        var disp = Dispatcher;
        if (disp.HasShutdownStarted || disp.HasShutdownFinished) return;
        bool post;
        lock (_logGate)
        {
            _logPending.Insert(0, line);
            if (_logPending.Count > 500) _logPending.RemoveRange(500, _logPending.Count - 500);
            post = !_logFlushPosted;
            if (post) _logFlushPosted = true;
        }
        if (!post) return;
        // Apply on idle so the list is not mutated during layout or container generation.
        disp.BeginInvoke(DispatcherPriority.ContextIdle, new Action(FlushLogList));
    }

    private void FlushLogList()
    {
        if (Dispatcher.HasShutdownStarted || LogList == null)
        {
            lock (_logGate) _logFlushPosted = false;
            return;
        }
        string[] lines;
        lock (_logGate)
        {
            _logFlushPosted = false;
            lines = _logPending.ToArray();
        }
        LogList.ItemsSource = lines;
    }
    private bool _orbiting;
    private System.Windows.Point _orbitLast;
    private float _orbitYawPending;
    private float _orbitPitchPending;
    private float _panPendingX;
    private float _panPendingY;
    private bool _viewportMenuOpened;
    private MenuItem? _showFpItem;
    private System.Windows.FrameworkElement? _fpClickHost;
    private System.Windows.Point _fpClickPos;
    private LoadedScene.Item? _fpClick;
    private System.Windows.Point _mouseDownPos;
    private bool _lmbDown;
    private bool _dragged;
    private int _dragAxis = -1;
    private bool _marquee;
    private System.Windows.Point _marqueeStart;
    private LoadedScene.Item[]? _dragGroup;
    private System.Numerics.Matrix4x4[]? _dragBeforeM;
    private System.Numerics.Vector3[]? _dragBeforeC;
    private LoadedScene.Item[]? _partFollow;
    private System.Numerics.Matrix4x4[]? _partBeforeM;
    private System.Numerics.Vector3[]? _partBeforeC;
    private bool _partLogged;
    private readonly System.Collections.Generic.Dictionary<Window, TabItem> _floatTabs = new();
    private readonly System.Collections.Generic.Dictionary<IntPtr, Window> _floatHwnd = new();
    private bool _closingDock;
    private bool _dockApplying;
    private bool _syncingFilters;
    private int _filterHave;
    private static readonly string[] DockEdges = { "left", "right", "top", "bottom", "outertop", "outerbottom" };
    private DockTarget? _dockTarget;
    private Window? _dockPreviewWin;
    private const double DockSideBand = 168;
    private const double DockBarBand = 120;
    private const double DockEdgeSlim = 24;
    private const double DockViewportBand = 120;
    private int _dockGen;
    private readonly System.Collections.Generic.Dictionary<string, string> _savedDocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, string> _savedLayouts = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, string> _uiPrefs = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, DockNode> _dockRoot = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, DockLeaf> _dockPrimary = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, DockLeaf> _dockLeaves = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<TabItem, string> _dockHome = new();
    private TabItem? _headerDragTab;
    private System.Windows.Point _headerDragStart;
    private bool _headerDragArmed;

    public MainWindow()
    {
        InitializeComponent();
        SectorMap.CellChosen += SectorMap_CellChosen;
        try { System.IO.File.WriteAllText(_logFile, ""); } catch { }
        Log($"GWE started. Log file: {_logFile}");
        LoadSettings();
        ApplyUiChrome();
        InitDockRoots();
        if (_savedDocks.Count > 0 || _savedLayouts.Count > 0) ApplySavedDocks();
        RefreshDockChrome(save: false);
        Closing += (_, _) => { if (!_dockApplying) SaveSettings(); };
        try { BtnGizmo.Content = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Move), Width=22, Height=22 }; } catch { }
        try { BtnGizmoMove.Content = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Move), Width=22, Height=22 }; } catch { }
        try { BtnGizmoRot.Content  = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Rotate), Width=22, Height=22 }; } catch { }
        try { BtnGizmoScale.Content= new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Scale), Width=22, Height=22 }; } catch { }
        try { BtnGizmoResetTransform.Content = new System.Windows.Controls.Image { Source = MakeCrossIcon(), Width=18, Height=18 }; } catch { }
        try { if (_resolver.Roots.Count > 0) DataBrowserRefresh_Click(this, new RoutedEventArgs()); } catch { }
        try { RebuildSectorTree(); } catch { }
        _camera = _demoWorld.Camera;
        _rendererWorld = _demoWorld.CreateRenderer(waitForVBlank: false);
        _rendererAnim = _demoAnim.CreateRenderer(waitForVBlank: false);
        _rendererViewer = _demoViewer.CreateRenderer(waitForVBlank: false);
        MeshViewport.ActiveContext = _demoWorld.Context;
        frameTimer.Tick += RenderFrame;
        this.KeyDown += (_, e) => {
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
        this.StateChanged += (_, _) => UpdateViewportOverlaysVisibility();
        this.Activated += (_, _) => UpdateViewportOverlaysVisibility();
        this.Deactivated += (_, _) => { UpdateViewportOverlaysVisibility(); if (_flyMode) SetFlyMode(false); };
        this.IsVisibleChanged += (_, _) => UpdateViewportOverlaysVisibility();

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
        PollDataDrag();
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
            try
            {
                if (_activeTab == "anim") _rendererAnim.OnRender();
                else if (_activeTab == "viewer") _rendererViewer.OnRender();
                else _rendererWorld.OnRender();
            }
            catch { }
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

    private int _statVerts, _statTris, _statItems = -1;
    private DateTime _statTick = DateTime.MinValue;
    private LoadedScene? _statScene;

    private void UpdateViewportStats()
    {
        try
        {
            var sc = MeshViewport.CurrentScene;
            var now = DateTime.UtcNow;
            if (!ReferenceEquals(sc, _statScene) || (now - _statTick).TotalSeconds > 0.5)
            {
                _statScene = sc;
                _statTick = now;
                _statItems = sc?.Items.Count ?? 0;
                _statVerts = 0;
                _statTris = 0;
                if (sc != null)
                {
                    foreach (var it in sc.Items)
                    {
                        var mesh = it.Mesh;
                        if (mesh?.SubMeshes == null) continue;
                        foreach (var sm in mesh.SubMeshes)
                        {
                            _statVerts += sm.Vertices?.Length ?? 0;
                            _statTris += (sm.Indices?.Length ?? 0) / 3;
                        }
                    }
                }
            }
            if (ViewportOverlayLeft != null)
                ViewportOverlayLeft.Text = $"Verts: {_statVerts}  Tris: {_statTris}  Items: {_statItems}";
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
                if (_dragAxis >= 0) SnapshotDragGroup();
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
            if (!_viewportMenuOpened && sender is FrameworkElement host)
            {
                _viewportMenuOpened = true;
                OpenViewportMenu(host);
            }
            e.Handled = true;
        }
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left && _lmbDown)
        {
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
            bool wasAxis = _dragAxis >= 0;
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
            if (_dragAxis >= 0 && _dragged) PushDragUndo();
            _dragAxis = -1;
            MeshViewport.ActiveGizmoAxis = -1;
            _marquee = false;
            HideMarquee();
            if (!_dragged && Math.Abs(p.X - _mouseDownPos.X) < 3 && Math.Abs(p.Y - _mouseDownPos.Y) < 3 && !wasAxis)
            {
                var mods = System.Windows.Input.Keyboard.Modifiers;
                bool shift = (mods & System.Windows.Input.ModifierKeys.Shift) != 0;
                if (shift) TogglePick(sender as FrameworkElement, p);
                else TryPick(sender as FrameworkElement, p);
            }
        }
    }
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

    private void SyncProxyPick()
    {
        bool on = false;
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, TabProxyLevel)) continue;
            if (kv.Key.IsActive) { on = true; break; }
        }
        if (!on && TabProxyLevel.IsSelected)
        {
            var host = System.Windows.Controls.ItemsControl.ItemsControlFromItemContainer(TabProxyLevel) as System.Windows.Controls.TabControl;
            if (host != null && host.IsVisible && host.ActualWidth > 2 && host.ActualHeight > 2) on = true;
        }
        MeshViewport.AllowTerrainPick = on;
    }

    private void TryPick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (viewport == null) return;
        SyncProxyPick();
        bool arm = _armFp;
        int idx = MeshViewport.Pick((float)p.X, (float)p.Y, (float)viewport.ActualWidth, (float)viewport.ActualHeight, _camera, arm);
        if (arm && TakeArmedFreePoint(idx))
        {
            ClearSectorCellSelection();
            return;
        }
        var scene = MeshViewport.CurrentScene;
        if (MeshViewport.AllowTerrainPick && _sectorCells.Count > 0
            && scene != null && (uint)idx < (uint)scene.Items.Count && scene.Items[idx].Terrain)
            HighlightSectorUnderLand();
        else
            ClearSectorCellSelection();
        MeshViewport.Select(idx);
        SyncSelectionPanels(idx);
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

    private void TogglePick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (viewport == null) return;
        ClearSectorCellSelection();
        SyncProxyPick();
        int idx = MeshViewport.Pick((float)p.X, (float)p.Y, (float)viewport.ActualWidth, (float)viewport.ActualHeight, _camera);
        var scene = MeshViewport.CurrentScene;
        if (scene == null || idx < 0 || idx >= scene.Items.Count)
        {
            Log("Pick: no selection");
            return;
        }
        if (!MeshViewport.CanGroupSelect(scene.Items[idx]))
        {
            Log("Pick: skipped");
            return;
        }
        MeshViewport.ToggleSelect(idx);
        SyncSelectionPanels(scene.SelectedIndex);
        Log($"Toggle [{idx}] {scene.Items[idx].Name}  group={scene.Selected.Count}");
    }

    private void ShowMarquee(FrameworkElement target, System.Windows.Point a, System.Windows.Point b)
    {
        MeshViewport.MarqueeActive = true;
        MeshViewport.MarqueeX0 = (float)a.X;
        MeshViewport.MarqueeY0 = (float)a.Y;
        MeshViewport.MarqueeX1 = (float)b.X;
        MeshViewport.MarqueeY1 = (float)b.Y;
        MeshViewport.MarqueeW = (float)Math.Max(1.0, target.ActualWidth);
        MeshViewport.MarqueeH = (float)Math.Max(1.0, target.ActualHeight);
    }

    private void HideMarquee()
    {
        MeshViewport.MarqueeActive = false;
        try { MarqueePopup.IsOpen = false; } catch { }
    }

    private void SnapshotDragGroup()
    {
        var sc = MeshViewport.CurrentScene;
        int[] ids = MeshViewport.SelectedIndices();
        if (sc == null || ids.Length == 0)
        {
            _dragGroup = null;
            _dragBeforeM = null;
            _dragBeforeC = null;
            return;
        }
        _dragGroup = new LoadedScene.Item[ids.Length];
        _dragBeforeM = new System.Numerics.Matrix4x4[ids.Length];
        _dragBeforeC = new System.Numerics.Vector3[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            var it = sc.Items[ids[i]];
            _dragGroup[i] = it;
            _dragBeforeM[i] = it.Transform;
            _dragBeforeC[i] = it.WorldCenter;
        }
        var parts = GatherActorParts(sc, _dragGroup, true);
        _partFollow = parts.Count == 0 ? null : parts.ToArray();
        _partBeforeM = _partFollow == null ? null : new System.Numerics.Matrix4x4[_partFollow.Length];
        _partBeforeC = _partFollow == null ? null : new System.Numerics.Vector3[_partFollow.Length];
        _partLogged = false;
        if (_partFollow != null && _partBeforeM != null && _partBeforeC != null)
        {
            for (int i = 0; i < _partFollow.Length; i++)
            {
                _partBeforeM[i] = _partFollow[i].Transform;
                _partBeforeC[i] = _partFollow[i].WorldCenter;
            }
        }
    }

    private void ApplyDragParts(System.Numerics.Matrix4x4 op)
    {
        if (_partFollow == null) return;
        for (int i = 0; i < _partFollow.Length; i++)
        {
            var it = _partFollow[i];
            if (it == null) continue;
            it.Transform = it.Transform * op;
            System.Numerics.Vector3 local = it.Mesh != null ? it.Mesh.Center : System.Numerics.Vector3.Zero;
            it.WorldCenter = System.Numerics.Vector3.Transform(local, it.Transform);
        }
        if (_partLogged || _partFollow.Length == 0) return;
        _partLogged = true;
        Log("The actor moves as one piece: " + ActorPartNames(_partFollow));
    }

    private void NudgeActorFamily(System.Numerics.Vector3 delta)
    {
        var scene = MeshViewport.CurrentScene;
        int[] ids = MeshViewport.SelectedIndices();
        if (scene == null || ids.Length == 0 || delta == System.Numerics.Vector3.Zero) return;
        var seeds = new LoadedScene.Item[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            if ((uint)ids[i] >= (uint)scene.Items.Count) return;
            seeds[i] = scene.Items[ids[i]];
        }
        var parts = GatherActorParts(scene, seeds, true);
        if (parts.Count == 0) return;
        SayOnce("fam|" + SceneIds.Norm(seeds[0].Guid), "The actor moves as one piece: " + ActorPartNames(parts));
        var shift = System.Numerics.Matrix4x4.CreateTranslation(delta);
        for (int i = 0; i < parts.Count; i++)
        {
            var it = parts[i];
            it.Transform = it.Transform * shift;
            System.Numerics.Vector3 local = it.Mesh != null ? it.Mesh.Center : System.Numerics.Vector3.Zero;
            it.WorldCenter = System.Numerics.Vector3.Transform(local, it.Transform);
        }
    }

    private void PushDragUndo()
    {
        if (_dragGroup == null || _dragBeforeM == null || _dragBeforeC == null || _dragGroup.Length == 0) return;
        var afterM = new System.Numerics.Matrix4x4[_dragGroup.Length];
        var afterC = new System.Numerics.Vector3[_dragGroup.Length];
        bool changed = false;
        for (int i = 0; i < _dragGroup.Length; i++)
        {
            afterM[i] = _dragGroup[i].Transform;
            afterC[i] = _dragGroup[i].WorldCenter;
            if (!afterM[i].Equals(_dragBeforeM[i]) || !afterC[i].Equals(_dragBeforeC[i])) changed = true;
        }
        if (!changed)
        {
            _partFollow = null;
            _partBeforeM = null;
            _partBeforeC = null;
            return;
        }
        var extra = new System.Collections.Generic.List<LoadedScene.Item>();
        var extraM = new System.Collections.Generic.List<System.Numerics.Matrix4x4>();
        var extraC = new System.Collections.Generic.List<System.Numerics.Vector3>();
        CarryNpcRoots(_dragGroup, extra, extraM, extraC);
        if (_partFollow != null && _partBeforeM != null && _partBeforeC != null)
        {
            for (int i = 0; i < _partFollow.Length; i++)
            {
                var it = _partFollow[i];
                if (it == null || InMoved(it, _dragGroup)) continue;
                bool listed = false;
                for (int k = 0; k < extra.Count; k++)
                    if (object.ReferenceEquals(extra[k], it)) { listed = true; break; }
                if (listed) continue;
                extra.Add(it);
                extraM.Add(_partBeforeM[i]);
                extraC.Add(_partBeforeC[i]);
            }
        }
        int n = _dragGroup.Length;
        int m = extra.Count;
        var group = new LoadedScene.Item[n + m];
        var beforeM = new System.Numerics.Matrix4x4[n + m];
        var afterAll = new System.Numerics.Matrix4x4[n + m];
        var beforeC = new System.Numerics.Vector3[n + m];
        var afterAllC = new System.Numerics.Vector3[n + m];
        for (int i = 0; i < n; i++)
        {
            group[i] = _dragGroup[i];
            beforeM[i] = _dragBeforeM[i];
            afterAll[i] = _dragGroup[i].Transform;
            beforeC[i] = _dragBeforeC[i];
            afterAllC[i] = _dragGroup[i].WorldCenter;
        }
        for (int i = 0; i < m; i++)
        {
            group[n + i] = extra[i];
            beforeM[n + i] = extraM[i];
            afterAll[n + i] = extra[i].Transform;
            beforeC[n + i] = extraC[i];
            afterAllC[n + i] = extra[i].WorldCenter;
        }
        _undo.Push(new SceneOp
        {
            Kind = SceneOpKind.Transform,
            Item = group[0],
            Group = group,
            BeforeM = beforeM,
            AfterM = afterAll,
            BeforeC = beforeC,
            AfterC = afterAllC
        });
        _redo.Clear();
        _dragGroup = null;
        _partFollow = null;
        _partBeforeM = null;
        _partBeforeC = null;
    }

    private sealed class GroupRow
    {
        public int SceneIndex;
        public string Label = "";
        public override string ToString() => Label;
    }

    private void RefreshSelectedGroups()
    {
        try
        {
            if (SelectedGroupsList == null) return;
            SelectedGroupsList.Items.Clear();
            var scene = MeshViewport.CurrentScene;
            if (scene == null) return;
            int[] ids = MeshViewport.SelectedIndices();
            for (int n = 0; n < ids.Length; n++)
            {
                int i = ids[n];
                if ((uint)i >= (uint)scene.Items.Count) continue;
                var it = scene.Items[i];
                if (it.Template == "FreePoint") continue;
                SelectedGroupsList.Items.Add(new GroupRow { SceneIndex = i, Label = $"[{i}] {SceneItemCaption(it)}" });
            }
        }
        catch (Exception ex) { Log("Selected groups: " + ex.Message); }
    }

    private void SelectedGroupsList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && d is not ListBoxItem)
                d = ParentOf(d);
            if (d is not ListBoxItem lbi || lbi.DataContext is not GroupRow row) return;
            lbi.IsSelected = true;
            var scene = MeshViewport.CurrentScene;
            if (scene == null || (uint)row.SceneIndex >= (uint)scene.Items.Count) return;
            var it = scene.Items[row.SceneIndex];
            string asset = it.Mesh?.SourceName ?? "";
            bool dyn = it.Kind == LoadedScene.StreamKind.Actor || it.Kind == LoadedScene.StreamKind.Entity;
            SelectionDetailText.Text =
                "Name: " + it.Name + "\nGUID: " + it.Guid
                + "\nCoords: " + it.WorldCenter.X.ToString("0.###") + ", " + it.WorldCenter.Y.ToString("0.###") + ", " + it.WorldCenter.Z.ToString("0.###")
                + "\n" + (dyn ? "xact: " : "mesh: ") + asset;
            SelectionDetailPopup.IsOpen = true;
            e.Handled = true;
        }
        catch (Exception ex) { Log("Selected groups: " + ex.Message); }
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
                _animLibEmpty = dir == null ? "The _compiledAnimation folder was not found" : "No .xact files";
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

    private void DecompileWorld_Click(object sender, RoutedEventArgs e)
    {
        var win = new DecompileWindow();
        win.Owner = this;
        win.LogLine = Log;
        win.ShowDialog();
        if (!string.IsNullOrEmpty(win.ProjectToOpen))
            OpenRawProject(win.ProjectToOpen);
    }

    private void FindEntity_Click(object sender, RoutedEventArgs e)
    {
        if (_entityBook == null || _entityBook.Count == 0)
        {
            MessageBox.Show(this, "Open a project decompiled with this build. Parents and property sets are stored beside that prj.", "Find entity");
            return;
        }
        var win = new EntityFindWindow(_entityBook) { Owner = this };
        win.ShowDialog();
    }

    private void OpenWorld_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Genome project (*.prj)|*.prj|All files (*.*)|*.*", Title = "Open project" };
        if (dlg.ShowDialog(this) != true) return;
        LoadWorldFile(dlg.FileName);
    }

    private void FrameScene(LoadedScene scene, bool keepUserZoom)
    {
        _camera.Target = scene.Center;
        if (keepUserZoom && Math.Abs(_camera.Distance - 25f) > 0.01f) return;
        _camera.Distance = CameraSettings.FitDistance(scene.Radius);
    }

    private void OpenProject(string path)
    {
        if (IsDecompiledPack(path))
        {
            OpenRawProject(path);
            return;
        }
        OpenOriginalProject(path);
    }

    private static bool IsDecompiledPack(string prjPath)
    {
        string bin = Path.Combine(Path.GetDirectoryName(prjPath) ?? "", "entities.bin");
        if (!File.Exists(bin)) return false;
        try
        {
            using var fs = File.OpenRead(bin);
            var magic = new byte[4];
            if (fs.Read(magic, 0, 4) != 4) return false;
            return magic[0] == (byte)'G' && magic[1] == (byte)'W' && magic[2] == (byte)'E' && magic[3] == (byte)'U';
        }
        catch { return false; }
    }

    private async void OpenOriginalProject(string path)
    {
        ProjectChain chain;
        try { chain = ProjectChain.Open(path); }
        catch (Exception ex)
        {
            Log("Project error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Open project");
            return;
        }
        ClearSectorViewer();
        _rawProjectDir = null;
        _entityBook = null;
        _projectDir = Path.GetDirectoryName(path) ?? "";
        _openWorldDir = chain.WorldDirectory ?? "";
        _listsHeld = false;
        _sectorTreeReady = false;
        _sectorRootOpened = false;
        _sectorStemsReady = false;
        _sectorStemFolder.Clear();
        _sectorExpanded.Clear();
        int on = 0;
        for (int i = 0; i < chain.Sectors.Count; i++) if (chain.Sectors[i].Enabled) on++;
        Log("Project: " + path + " world=" + chain.ActiveWorld + " sectors=" + chain.Sectors.Count + " on=" + on);
        var win = new WorldProgressWindow("Open World") { Owner = this };
        win.Show();
        try
        {
            win.SetStatus("Reading sectors...");
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            void Note(double v, double m, string st)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (m > 0) win.SetProgress(v, m);
                    if (string.IsNullOrEmpty(st)) return;
                    if (st.StartsWith("Reading", StringComparison.Ordinal)) win.SetStatus("Reading sectors...");
                    else if (st.StartsWith("Building", StringComparison.Ordinal)) win.SetStatus("Building scene...");
                    uiLines++;
                    var now = DateTime.UtcNow;
                    if (uiLines < 200 || (now - uiLast).TotalMilliseconds > 250)
                    {
                        uiLast = now;
                        win.AddLine(st);
                    }
                }));
            }
            string worldDir = chain.WorldDirectory ?? "";
            var index = new GenomeWorldEditor.Dx11.Formats.World.WorldIndex();
            await System.Threading.Tasks.Task.Run(() =>
                WorldImport.IndexFolder(index, worldDir,
                    line => Note(0, 0, line),
                    (done, total, name) => Note(done, total, "Reading sectors " + done + " / " + total + "  " + name)));
            if (index.Instances.Count == 0)
            {
                MeshViewport.ClearScene();
                MeshViewport.ClearVolumes();
                _sectorTreeReady = false;
                RebuildSectorTree();
                Log("Project scene: no pictures in " + worldDir);
                try { win.Close(); } catch { }
                return;
            }
            Note(0, index.Instances.Count, "Building scene (" + index.Instances.Count + " pictures)...");
            var scene = await System.Threading.Tasks.Task.Run(() =>
                WorldImport.BuildSceneFromIndex(index,
                    report: s => Note(0, 0, s),
                    progress: (v, m, st) => Note(v, m, st)));
            _worldIndex = index;
            _sceneBuiltFromIndex = true;
            MeshViewport.SetScene(scene);
            _sectorTreeReady = false;
            RefreshScenePanels();
            FrameScene(scene, keepUserZoom: false);
            Log($"Project scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
            try { win.Close(); } catch { }
        }
        catch (Exception ex)
        {
            Log("Project error: " + ex.Message);
            _sectorTreeReady = false;
            try { RebuildSectorTree(); } catch { }
            try { win.AddLine("ERROR: " + ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "Open project");
        }
    }

    private async void OpenRawProject(string path)
    {
        ClearSectorViewer();
        var win = new WorldProgressWindow("Open World") { Owner = this };
        win.Show();
        try
        {
            win.SetStatus("Reading entities...");
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            await LoadRawScene(path, (v, m, st) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (m > 0) win.SetProgress(v, m);
                if (string.IsNullOrEmpty(st)) return;
                if (m > 0)
                {
                    if (st.StartsWith("Reading", StringComparison.Ordinal)) win.SetStatus("Reading entities...");
                    else if (st.StartsWith("Building", StringComparison.Ordinal)) win.SetStatus("Building scene...");
                    else if (st.StartsWith("Done", StringComparison.Ordinal)) win.SetStatus(st);
                }
                uiLines++;
                var now = DateTime.UtcNow;
                if (uiLines < 200 || (now - uiLast).TotalMilliseconds > 250)
                {
                    uiLast = now;
                    win.AddLine(st);
                }
            })));
            try { win.Close(); } catch { }
        }
        catch (Exception ex)
        {
            Log("Raw project error: " + ex.Message);
            try { win.AddLine("ERROR: " + ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "Open project");
        }
    }

    private async System.Threading.Tasks.Task LoadRawScene(string path, Action<double, double, string> report)
    {
        if (report == null) report = (_, _, _) => { };
        string dir = Path.GetDirectoryName(path) ?? "";
        string blob = Path.Combine(dir, "entities.bin");
        bool compiled = File.Exists(Path.Combine(dir, "compile.txt"));
        if (!compiled && !File.Exists(blob))
            throw new FileNotFoundException("This prj is only the project header. It has no entities.", blob);
        WorldIndex index;
        string worldDir = GenomeWorldEditor.Dx11.Formats.World.SectorStamp.WorldDirectory(dir);
        if (compiled)
        {
            Log("Compiled project: " + path + ". Sector files are loaded. The ownerless list is not.");
            if (string.IsNullOrEmpty(worldDir))
                throw new DirectoryNotFoundException("The compiled project has no world folder.");
            report(0, 0, "Reading sector files...");
            index = new WorldIndex();
            await System.Threading.Tasks.Task.Run(() =>
                WorldImport.IndexFolder(index, worldDir,
                    line => report(0, 0, line),
                    (done, total, name) => report(done, total, "Reading sector files " + done + " / " + total + "  " + name)));
            if (index.Instances.Count == 0)
                throw new InvalidDataException("The compiled project has no sector entities.");
        }
        else
        {
            Log("Raw project: " + path + " owner=recorded blob=" + blob);
            report(0, 0, "Reading entities...");
            index = await System.Threading.Tasks.Task.Run(() =>
                UncompiledProject.LoadPictures(blob,
                    line => report(0, 0, line),
                    (done, total) => report(done, total, "Reading entities " + done + " / " + total)));
            if (index.Instances.Count == 0)
                throw new InvalidDataException("This decompile has positions only. Decompile the world again with this build.");
            if (!string.IsNullOrEmpty(worldDir))
            {
                report(0, 0, "Reading sector files...");
                await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.IndexFolder(index, worldDir,
                        line => report(0, 0, line),
                        (done, total, name) => report(done, total, "Reading sector files " + done + " / " + total + "  " + name)));
            }
        }
        report(0, index.Instances.Count, "Building scene (" + index.Instances.Count + " pictures)...");
        var scene = await System.Threading.Tasks.Task.Run(() =>
            WorldImport.BuildSceneFromIndex(index,
                report: s => report(0, 0, s),
                progress: (v, m, st) => report(v, m, st)));
        _worldIndex = index;
        _openWorldDir = worldDir ?? "";
        UseRawProject(dir);
        MeshViewport.SetScene(scene);
        RefreshScenePanels();
        FrameScene(scene, keepUserZoom: false);
        Log($"Raw scene built: items={scene.Items.Count} center={scene.Center} radius={scene.Radius:0.##}");
    }

    private void UseRawProject(string dir)
    {
        _rawProjectDir = dir ?? "";
        _projectDir = _rawProjectDir;
        try
        {
            _entityBook = GenomeWorldEditor.Dx11.Formats.World.EntityCatalog.Open(_rawProjectDir);
            if (_entityBook != null) Log("Entity catalog: " + _entityBook.Count + " entities");
        }
        catch (Exception ex)
        {
            _entityBook = null;
            Log("Entity catalog: " + ex.Message);
        }
        _listsHeld = false;
        _sectorTreeReady = false;
        _sectorRootOpened = false;
        _sectorStemsReady = false;
        _sectorStemFolder.Clear();
        _sectorExpanded.Clear();
    }

    private static string ShownSource(string? path)
    {
        string name = System.IO.Path.GetFileName(path ?? "");
        if (name.Length == 0) return "none";
        if (name.Equals("unassigned.node", StringComparison.OrdinalIgnoreCase)
            || name.Equals("unassigned.lrentdat", StringComparison.OrdinalIgnoreCase))
            return "none";
        return name;
    }

    private async void LoadWorldFile(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".prj")
        {
            OpenProject(path);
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
            var result = AssetImport.LoadMeshFile(path);
            var loaded = result.Mesh;
            string name = Path.GetFileName(path) ?? path;
            bool merge = _activeTab == "viewer" && ChkViewerMerge.IsChecked == true;
            var existing = MeshViewport.CurrentScene;
            if (merge && existing != null && existing.Items.Count > 0)
            {
                var item = new LoadedScene.Item
                {
                    Mesh = loaded,
                    Transform = System.Numerics.Matrix4x4.Identity,
                    OriginalTransform = System.Numerics.Matrix4x4.Identity,
                    WorldCenter = loaded.Center,
                    OriginalWorldCenter = loaded.Center,
                    WorldRadius = loaded.Radius,
                    LocalMin = loaded.LocalMin,
                    LocalMax = loaded.LocalMax,
                    Name = name,
                    SourceFile = path
                };
                existing.Items.Add(item);
                int index = existing.Items.Count - 1;
                FrameSceneItems(existing);
                MeshViewport.NoteSceneGrew();
                MeshViewport.Select(index);
                RefreshScenePanels();
                Log($"Mesh merged: {name} subs={loaded.SubMeshes.Length} center={loaded.Center} radius={loaded.Radius:0.##}");
                return;
            }

            _actorSkin = null;
            _currentMotion = null;
            _animPlaying = false;
            _animTime = 0f;
            SetAnimTransportVisible(false);
            _actorSkin = result.Skin;

            _sceneBuiltFromIndex = false;
            var scene = new LoadedScene();
            scene.Items.Add(new LoadedScene.Item { Mesh = loaded, Transform = System.Numerics.Matrix4x4.Identity, OriginalTransform = System.Numerics.Matrix4x4.Identity, WorldCenter = loaded.Center, OriginalWorldCenter = loaded.Center, WorldRadius = loaded.Radius, LocalMin = loaded.LocalMin, LocalMax = loaded.LocalMax, Name = name, SourceFile = path });
            scene.Center = loaded.Center;
            scene.Radius = loaded.Radius;
            MeshViewport.SetScene(scene); RefreshScenePanels();
            MeshViewport.Select(0);
            _camera.Target = loaded.Center;
            RefreshScenePanels();
            if (Math.Abs(_camera.Distance - 25f) < 0.01f) _camera.Distance = CameraSettings.FitDistance(loaded.Radius);
            try { if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = result.IsActor && _actorSkin != null; } catch { }
            if (result.IsActor)
            {
                Log("Actor loaded - Import ANI enabled.");
            }
            Log($"Mesh loaded: {name} subs={loaded.SubMeshes.Length} center={loaded.Center} radius={loaded.Radius:0.##}");
        }
        catch (Exception ex) { Log("Mesh import error: " + ex); MessageBox.Show(this, ex.ToString(), "Mesh import error"); }
    }

    private void FrameSceneItems(LoadedScene scene)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        bool any = false;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it.LocalMax.X < it.LocalMin.X && it.WorldRadius <= 0f) continue;
            any = true;
            min = Vector3.Min(min, it.LocalMin);
            max = Vector3.Max(max, it.LocalMax);
        }
        if (!any) return;
        var center = (min + max) * 0.5f;
        var ext = max - min;
        float radius = Math.Max(ext.X, Math.Max(ext.Y, ext.Z)) * 0.5f;
        if (radius < 1f) radius = 1f;
        scene.Center = center;
        scene.Radius = radius;
        _camera.Target = center;
        _camera.Distance = CameraSettings.FitDistance(radius);
    }

    private void PlaceMeshInFront(string path)
    {
        try
        {
            var result = AssetImport.LoadMeshFile(path);
            var loaded = result.Mesh;
            var eye = _camera.GetEye();
            var look = _camera.Target - eye;
            if (look.LengthSquared() < 1e-8f) look = new System.Numerics.Vector3(-1f, 0f, 0f);
            else look = System.Numerics.Vector3.Normalize(look);
            float dist = MathF.Max(600f, loaded.Radius * 2.8f);
            var center = eye + look * dist;
            var tr = System.Numerics.Matrix4x4.CreateTranslation(center - loaded.Center);
            var scene = MeshViewport.CurrentScene ?? new LoadedScene();
            bool fresh = MeshViewport.CurrentScene == null;
            if (fresh) _sceneBuiltFromIndex = false;
            string guid = NewSceneGuid(scene);
            var item = new LoadedScene.Item
            {
                Mesh = loaded,
                Transform = tr,
                OriginalTransform = tr,
                WorldCenter = center,
                OriginalWorldCenter = center,
                WorldRadius = loaded.Radius,
                LocalMin = loaded.LocalMin,
                LocalMax = loaded.LocalMax,
                Name = System.IO.Path.GetFileName(path) ?? path,
                SourceFile = path,
                Guid = guid,
                Kind = KindForPlaced(path),
                Inserted = true
            };
            bool appendRow = SceneMeshesList.Items.Count == scene.Items.Count;
            scene.Items.Add(item);
            int index = scene.Items.Count - 1;
            if (fresh) MeshViewport.SetScene(scene);
            else MeshViewport.NoteSceneGrew();
            if (appendRow)
                SceneMeshesList.Items.Add(new EyeRow(SceneRowLabel(index, item), item.SourceFile ?? "", index, EyeRow.Kind.SceneItem, false));
            else RefreshScenePanels();
            MeshViewport.Select(index);
            _syncingListSelection = true;
            try
            {
                if (index >= 0 && index < SceneMeshesList.Items.Count)
                {
                    SceneMeshesList.SelectedIndex = index;
                    SceneMeshesList.ScrollIntoView(SceneMeshesList.Items[index]);
                }
            }
            finally { _syncingListSelection = false; }
            RefreshObjectParams();
            _listsHeld = false;
            AnnotateSectorRows();
            _undo.Push(new SceneOp { Kind = SceneOpKind.Insert, Item = item, Index = index });
            _redo.Clear();
            FocusPlaced(item);
            Log($"Placed in front of camera: {item.Name} guid={guid}. Select one sector in Sector Data and Save world. The mesh is registered in that file, including when the sector has never used it.");
        }
        catch (Exception ex) { Log("Place mesh error: " + ex); MessageBox.Show(this, ex.ToString(), "Mesh import error"); }
    }

    private void FocusPlaced(LoadedScene.Item item)
    {
        _camera.Target = item.WorldCenter;
        float r = item.WorldRadius;
        if (!(r > 1f) || float.IsNaN(r)) r = 400f;
        if (r > 8000f) r = 8000f;
        float dist = r * 2.8f;
        if (dist < 400f) dist = 400f;
        if (dist > 20000f) dist = 20000f;
        _camera.Distance = dist;
    }

    private static LoadedScene.StreamKind KindForPlaced(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".spt") return LoadedScene.StreamKind.Tree;
        if (ext == ".xact" || ext == ".xmac" || ext == "._xmac") return LoadedScene.StreamKind.Actor;
        return LoadedScene.StreamKind.Node;
    }

    private static string NewSceneGuid(LoadedScene scene)
    {
        for (int n = 0; n < 6; n++)
        {
            string g = Guid.NewGuid().ToString("N").ToUpperInvariant();
            bool hit = false;
            for (int i = 0; i < scene.Items.Count; i++)
            {
                if (string.Equals(scene.Items[i].Guid, g, StringComparison.OrdinalIgnoreCase)) { hit = true; break; }
            }
            if (!hit) return g;
        }
        return Guid.NewGuid().ToString("N").ToUpperInvariant();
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

    private void ApplySavePrefs()
    {
        if (_uiPrefs.TryGetValue("savedata", out var folder) && System.IO.Directory.Exists(folder))
            _saveDataFolder = folder;
        _saveOverwrite = _uiPrefs.TryGetValue("saveover", out var over) && PrefOn(over);
        try
        {
            if (MenuSaveOverwrite != null) MenuSaveOverwrite.IsChecked = _saveOverwrite;
            RefreshSaveFolderHeader();
        }
        catch { }
    }

    private void RefreshSaveFolderHeader()
    {
        if (MenuSaveDataFolder == null) return;
        MenuSaveDataFolder.Header = "Set game Data folder";
    }

    private void ChooseSaveDataFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Set game Data folder" };
        if (System.IO.Directory.Exists(_saveDataFolder)) dlg.InitialDirectory = _saveDataFolder;
        if (dlg.ShowDialog(this) != true) return;
        string folder = dlg.FolderName ?? "";
        if (!System.IO.Directory.Exists(folder)) return;
        _saveDataFolder = folder;
        RefreshSaveFolderHeader();
        SaveSettings();
        Log("Set game Data folder: " + folder);
        ShowGameDataFolder();
    }

    private void ShowGameDataFolder()
    {
        if (string.IsNullOrWhiteSpace(_saveDataFolder) || !System.IO.Directory.Exists(_saveDataFolder)) return;
        _dataCurrentDir = _saveDataFolder;
        try { if (DataFilterBox != null) DataFilterBox.Text = ""; } catch { }
        try { FocusDockTab(TabData); } catch { }
        try { DataBrowserRefresh_Click(this, new RoutedEventArgs()); } catch { }
    }

    private void LightTheme_Click(object sender, RoutedEventArgs e)
    {
        UiTheme.SetLight(MenuLightTheme.IsChecked == true);
        SetMainTab(_activeTab);
        SaveSettings();
    }

    private void SaveOverwrite_Click(object sender, RoutedEventArgs e)
    {
        _saveOverwrite = MenuSaveOverwrite.IsChecked == true;
        SaveSettings();
        Log(_saveOverwrite
            ? "Allow autosave data: Save world looks up each file name and shows the folder before it writes."
            : "Allow autosave data is off. Save world asks for a path again.");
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
        string dir = _projectDir ?? "";
        if (string.IsNullOrWhiteSpace(dir) || !File.Exists(Path.Combine(dir, "decompile.txt")))
        {
            MessageBox.Show(this,
                "Open a partial decompile first. Build World compiles that project and does not load the world.",
                "Build World");
            return;
        }
        var choice = new CompileChoiceWindow { Owner = this };
        if (choice.ShowDialog() != true) return;
        BuildWorldButton.IsEnabled = false;
        var win = new WorldProgressWindow("Build World") { Owner = this };
        win.Show();
        win.SetStatus("Compiling into " + choice.DestDir + ". This does not load the world.");
        try
        {
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            WorldCompile.Report report = await System.Threading.Tasks.Task.Run(() =>
                WorldCompile.Run(dir, choice.DestDir, choice.PackDoors,
                    line => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        Log(line);
                        uiLines++;
                        var now = DateTime.UtcNow;
                        if (uiLines < 80 || (now - uiLast).TotalMilliseconds > 250)
                        {
                            uiLast = now;
                            win.AddLine(line);
                        }
                    })),
                    (done, total, name) => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (total > 0) win.SetProgress(done, total);
                        if (!string.IsNullOrEmpty(name)) win.SetStatus(name);
                    })),
                    System.Threading.CancellationToken.None));
            string dyn = report.DynamicsCopiedWhole
                ? "Dynamics stay in the shared SysDyn file."
                : "Dynamics placed in sectors: " + report.PlacedDynamics
                    + ". Left in SysDyn: " + report.KeptInSys
                    + " (story travelers " + report.StoryKept + ", no free door " + report.OutsideOrBusy + ").";
            string text = "Compiled " + report.SectorsCreated + " new sectors and " + report.NodesWritten
                + " node files. Static entities: " + report.StaticEntities + ".\n" + dyn
                + "\nFolder: " + report.Dest
                + "\nGame path: " + report.GamePath
                + "\nThe partial decompile was not changed. The open scene was not reloaded.";
            Log(text.Replace("\n", " "));
            try { win.Close(); } catch { }
            MessageBox.Show(this, text, "Build World");
        }
        catch (Exception ex)
        {
            Log("Build World error: " + ex.Message);
            try { win.AddLine("ERROR: " + ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "Build World");
        }
        finally
        {
            BuildWorldButton.IsEnabled = true;
        }
    }

    private async void TestIndex_Click(object sender, RoutedEventArgs e)
    {
        var win = new WorldProgressWindow("Index game Data") { Owner = this };
        win.Show();
        try
        {
            Log("Index game Data: start");
            win.SetStatus("Indexing world files...");
            int uiLines = 0;
            DateTime uiLast = DateTime.UtcNow;
            var progress = new Progress<(double v, double m, string status, string line)>(p =>
            {
                if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                if (p.m > 0) win.SetProgress(p.v, p.m);
                if (!string.IsNullOrEmpty(p.line))
                {
                    uiLines++;
                    var now = DateTime.UtcNow;
                    if (uiLines < 40 || (now - uiLast).TotalMilliseconds > 250)
                    {
                        uiLast = now;
                        win.AddLine(p.line);
                    }
                }
            });
            var result = await System.Threading.Tasks.Task.Run(() =>
                WorldImport.BuildIndexFromPaksAndRoots(
                    report: s => ((IProgress<(double, double, string, string)>)progress).Report((0, 0, "", s)),
                    progress: (v, m, st) => ((IProgress<(double, double, string, string)>)progress).Report((v, m, st, ""))));
            if (result.index.Instances.Count > 0) _worldIndex = result.index;
            if (result.index.Instances.Count > 0)
                await LoadNavFromIndexedFiles(true);
            try { win.Close(); } catch { }
            if (result.index.Instances.Count == 0)
            {
                Log("Index game Data: no instances");
                MessageBox.Show(this, "The index is empty. Load a PAK or a data folder first.", "Index game Data");
                return;
            }
            Log($"Index game Data: files={result.files} instances={result.index.Instances.Count} (+{result.added}). Scene not changed.");
            MessageBox.Show(this,
                "Index ready. Nothing was imported into the scene.\n\nObjects: " + result.index.Instances.Count + "\nFiles: " + result.files,
                "Index game Data");
        }
        catch (Exception ex)
        {
            Log("Index game Data error: " + ex.Message);
            try { win.Close(); } catch { }
            MessageBox.Show(this, ex.Message, "Index game Data");
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void WipeActiveScene()
    {
        DisarmAssign();
        _sceneBuiltFromIndex = false;
        _landSectors.Clear();
        _mergedLands.Clear();
        SyncSeamCheck();
        _soloPrevHidden = null;
        _soloSectorKey = null;
        MeshViewport.ClearScene();
        MeshViewport.ClearVolumes();
        try { if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = false; } catch { }
        SetAnimTransportVisible(false);
        _currentMotion = null; _animPlaying = false;
        RefreshScenePanels();
    }

    private void ClearScene_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab != "world")
        {
            WipeActiveScene();
            Log("Scene cleared.");
            return;
        }
        var scene = MeshViewport.CurrentScene;
        if (scene == null || scene.Items.Count == 0)
        {
            Log("Scene is already empty.");
            return;
        }
        MeshViewport.ShowActors = false;
        MeshViewport.ShowNodes = false;
        MeshViewport.ShowEntities = false;
        MeshViewport.ShowTrees = false;
        MeshViewport.ShowGrass = false;
        SyncFilterChecks();
        Log("Scene categories hidden. A pictogram shows that category again. Clear World removes the scene.");
    }

    private void ClearWorld_Click(object sender, RoutedEventArgs e)
    {
        _listsHeld = true;
        _undo.Clear();
        _redo.Clear();
        _navClipProxy = false;
        _navBoxes.Clear();
        _navMode = NavMode.Off;
        _syncNav = true;
        BtnNavMap.IsChecked = false;
        _syncNav = false;
        DropNav();
        WipeActiveScene();
        _proxyLandscapePaths.Clear();
        ProxyLandscapesList.Items.Clear();
        ProxySectorList.Items.Clear();
        SectorDataList.Items.Clear();
        _sectorRowByKey.Clear();
        _payloadCache.Clear();
        _payloadLoading.Clear();
        _sectorExpanded.Clear();
        _sectorFocusFile = "";
        _sectorFocusGuid = "";
        _sectorTreeReady = false;
        if (ChkSectorBox.IsChecked == true) ChkSectorBox.IsChecked = false;
        if (SectorMapAllBounds.IsChecked == true) SectorMapAllBounds.IsChecked = false;
        ClearSectorViewer();
        _camera.Target = System.Numerics.Vector3.Zero;
        _camera.Distance = 25f;
        _camera.Yaw = 0.6f;
        _camera.Pitch = 0.4f;
        MeshViewport.ShowActors = true;
        MeshViewport.ShowNodes = true;
        MeshViewport.ShowEntities = true;
        MeshViewport.ShowTrees = true;
        MeshViewport.ShowGrass = true;
        SyncFilterChecks();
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
        b.Background = active ? UiTheme.Selected : UiTheme.Window;
        b.Foreground = active ? UiTheme.Text : UiTheme.Ink;
        b.BorderBrush = active ? UiTheme.Accent : UiTheme.BorderSoft;
        b.BorderThickness = new Thickness(0,0,0, active ? 2 : 0);
    }
    private void ShowLog_Click(object sender, RoutedEventArgs e) => FocusDockTab(TabLog);
    private void ShowData_Click(object sender, RoutedEventArgs e)
    {
        FocusDockTab(TabData);
        if (DataList.Items.Count == 0) DataBrowserRefresh_Click(sender, e);
    }

    private string? DataRootBoundary => SaveFolderOwns(_dataCurrentDir) ? _saveDataFolder : _resolver.Roots.FirstOrDefault();

    private bool SaveFolderOwns(string? path)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrWhiteSpace(_saveDataFolder)) return false;
        return PathsEqual(path, _saveDataFolder) || IsUnderPath(path, _saveDataFolder);
    }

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
                if (SaveFolderOwns(_dataCurrentDir))
                {
                    roots.Clear();
                    roots.Add(_saveDataFolder);
                }
                else if (roots.Count == 0) roots.Add(_dataCurrentDir);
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
                        var real = TryMakeThumbnail(f.name, f.path);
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

    private System.Windows.Point _dataPress;
    private string? _dragPlacePath;
    private bool _dataDragLive;

    private void DataList_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _dragPlacePath = null;
        _dataDragLive = false;
        var it = DataItemAt(e.GetPosition(DataList));
        if (it == null || it.IsFolder || it.IsBack) return;
        string? path = ResolveDataPath(it);
        if (path != null && IsPlaceableMesh(path))
        {
            _dataPress = e.GetPosition(DataList);
            _dragPlacePath = path;
        }
    }

    private void DataList_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_dataDragLive || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
        if (string.IsNullOrEmpty(_dragPlacePath)) return;
        var d = e.GetPosition(DataList) - _dataPress;
        if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
        _dataDragLive = true;
    }

    private void PollDataDrag()
    {
        if (!_dataDragLive) return;
        bool escape = (GetAsyncKeyState(0x1B) & 0x8000) != 0;
        bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
        bool over = CursorInViewport(ViewportHost) || CursorInViewport(ViewportPanel);
        if (!_flyMode)
            System.Windows.Input.Mouse.OverrideCursor = over ? System.Windows.Input.Cursors.Cross : null;
        if (escape)
        {
            EndDataDrag(false);
            return;
        }
        if (down) return;
        EndDataDrag(over && _activeTab == "world");
    }

    private void EndDataDrag(bool place)
    {
        string? path = _dragPlacePath;
        _dragPlacePath = null;
        _dataDragLive = false;
        if (!_flyMode) System.Windows.Input.Mouse.OverrideCursor = null;
        if (!place || string.IsNullOrEmpty(path)) return;
        PlaceMeshInFront(path);
    }

    private bool CursorInViewport(System.Windows.FrameworkElement host)
    {
        if (!TryHostPoint(host, out var p)) return false;
        return p.X >= 0 && p.Y >= 0 && p.X <= host.ActualWidth && p.Y <= host.ActualHeight;
    }

    private bool TryHostPoint(System.Windows.FrameworkElement host, out System.Windows.Point local)
    {
        local = default;
        try
        {
            if (host == null || host.ActualWidth <= 1 || host.ActualHeight <= 1) return false;
            if (PresentationSource.FromVisual(host) == null) return false;
            if (!GetCursorPos(out var pt)) return false;
            local = host.PointFromScreen(new System.Windows.Point(pt.X, pt.Y));
            return true;
        }
        catch { return false; }
    }

    private DataListItem? DataItemAt(System.Windows.Point p)
    {
        DependencyObject? hit = DataList.InputHitTest(p) as DependencyObject;
        while (hit != null && hit is not System.Windows.Controls.ListBoxItem)
            hit = System.Windows.Media.VisualTreeHelper.GetParent(hit);
        if (hit is not System.Windows.Controls.ListBoxItem row) return null;
        return row.Content as DataListItem ?? DataList.ItemContainerGenerator.ItemFromContainer(row) as DataListItem;
    }

    private string? ResolveDataPath(DataListItem it)
    {
        string? path = it.FullPath;
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
            path = _resolver.ResolveByName(it.Name);
        return string.IsNullOrEmpty(path) ? null : path;
    }

    private static bool IsStubWorldFile(string? name)
    {
        string ext = System.IO.Path.GetExtension(name ?? "").ToLowerInvariant();
        return ext == ".sec" || ext == ".lrent";
    }

    private static bool IsPlaceableMesh(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext == ".xcmsh" || ext == ".xact" || ext == ".xmac" || ext == "._xmac" || ext == ".xnvmsh" || ext == ".spt";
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
            if (ext == ".xcmsh" || ext == ".xact" || ext == ".xmac" || ext == "._xmac" || ext == ".xnvmsh" || ext == ".spt")
            {
                if (_activeTab == "world") PlaceMeshInFront(path);
                else LoadMeshFile(path);
            }
            else if (ext == ".xmot" || ext == "._xmot")
                ImportAniPath(path);
            else if (ext == ".prj")
                OpenProject(path);
            else if (ext == ".node" || ext == ".secdat" || ext == ".lrentdat" || ext == ".sec" || ext == ".lrent")
                LoadWorldFile(path);
            else if (ext == ".lrgeo" || ext == ".lrgeodat")
                ShowGeometryFile(path);
            else
                Log($"Data: no handler for extension '{ext}' ({path})");
        }
        catch (Exception ex) { Log("Data open error: " + ex.Message); }
    }

    private void DataList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            var it = DataItemAt(e.GetPosition(DataList));
            if (it == null || it.IsFolder || it.IsBack) return;
            string? path = ResolveDataPath(it);
            if (string.IsNullOrEmpty(path)) return;
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".node" && ext != ".lrentdat") return;
            DataList.SelectedItem = it;
            var menu = new ContextMenu();
            var merge = new MenuItem { Header = "Merge to scene" };
            string file = path;
            merge.Click += (_, _) => MergeDataFileToScene(file);
            menu.Items.Add(merge);
            menu.PlacementTarget = DataList;
            menu.IsOpen = true;
            e.Handled = true;
        }
        catch (Exception ex) { Log("Data menu: " + ex.Message); }
    }

    private async void MergeDataFileToScene(string path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
        {
            Log("Merge to scene: missing " + path);
            return;
        }
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext != ".node" && ext != ".lrentdat") return;
        var win = new WorldProgressWindow("Merge to scene") { Owner = this };
        win.Show();
        try
        {
            Log("Merge to scene: " + path);
            win.SetStatus("Reading " + System.IO.Path.GetFileName(path) + "...");
            _resolver.Paks = _paks;
            var built = await System.Threading.Tasks.Task.Run(() =>
            {
                byte[] data = System.IO.File.ReadAllBytes(path);
                var index = new WorldIndex();
                int added = WorldImport.LoadWorldIndexFromBytes(index, path, data, s => { });
                var scene = WorldImport.BuildSceneFromIndex(index, s => { }, (v, m, st) => { });
                return (added, scene);
            });
            var current = MeshViewport.CurrentScene ?? new LoadedScene();
            var mergedFile = WorldImportService.MergeLoadedFile(current, built.scene, path);
            int added = mergedFile.Added;
            int updated = mergedFile.Updated;
            var touched = mergedFile.Touched;
            if (added > 0)
            {
                FitSceneBounds(current);
                MeshViewport.SetScene(current);
                RefreshScenePanels();
            }
            else if (updated > 0)
            {
                MeshViewport.NoteSceneGrew();
                MeshViewport.NotePickDirty();
            }
            if (added > 0 || updated > 0)
            {
                if (_activeTab != "world") SetMainTab("world");
                if (_flyMode) SetFlyMode(false);
                FrameMerged(touched);
            }
            Log("Merge to scene: " + System.IO.Path.GetFileName(path) + " instances=" + built.added + " added=" + added + " updated=" + updated + " scene=" + current.Items.Count);
            win.SetStatus("added=" + added + " updated=" + updated);
            try { win.Close(); } catch { }
        }
        catch (Exception ex)
        {
            Log("Merge to scene error: " + ex.Message);
            try { win.AddLine(ex.Message); } catch { }
        }
    }

    private void FrameMerged(System.Collections.Generic.List<LoadedScene.Item> items)
    {
        if (items.Count == 0) return;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            float r = it.WorldRadius > 1f ? it.WorldRadius : 1f;
            var rr = new Vector3(r);
            min = Vector3.Min(min, it.WorldCenter - rr);
            max = Vector3.Max(max, it.WorldCenter + rr);
        }
        _camera.Target = (min + max) * 0.5f;
        float radius = (max - min).Length() * 0.5f;
        _camera.Distance = CameraSettings.FitDistance(radius < 50f ? 50f : radius);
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
            var thumb = TryMakeMeshThumb(item.Name, item.FullPath);
            if (gen == _dataLoadGen && thumb != null)
                item.Thumbnail = thumb;
        }
        catch { }
        if (_meshThumbCursor < _meshThumbQueue.Count && _meshThumbsBudget > 0)
            Dispatcher.BeginInvoke(new Action(() => PumpMeshThumbs(gen)), System.Windows.Threading.DispatcherPriority.Background);
    }

    private sealed class EyeRow : System.ComponentModel.INotifyPropertyChanged
    {
        public enum Kind { SceneItem, SourceFile, LandscapeFile, SectorFile, Folder, Entity }
        public string Label { get; private set; }
        public string Key { get; }
        public string Leaf { get; }
        public string Tag { get; }
        public int Depth { get; }
        public System.Windows.Thickness Indent => new(Depth * 14, 0, 0, 0);
        public int SceneIndex { get; set; }
        public Kind Mode { get; }
        public bool Hidden { get; private set; }
        public string EyeGlyph => Hidden ? "\uED1A" : "\uE890";
        public bool Open { get; private set; }
        public bool Twist { get; }
        public bool Assign { get; private set; }
        public System.Windows.Visibility TwistVisibility => Twist ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        public System.Windows.Visibility AssignVisibility => Assign ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        public string TwistGlyph => Open ? "\u25BC" : "\u25B6";
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public EyeRow(string label, string key, int sceneIndex, Kind mode, bool hidden, int depth = 0, string? leaf = null, bool open = false, bool twist = false, string? tag = null)
        {
            Label = label ?? "";
            Key = key ?? "";
            SceneIndex = sceneIndex;
            Mode = mode;
            Hidden = hidden;
            Depth = depth;
            Leaf = leaf ?? "";
            Tag = tag ?? "";
            Open = open;
            Twist = twist || mode == Kind.Folder;
        }

        public void SetOpen(bool open)
        {
            if (Open == open) return;
            Open = open;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(TwistGlyph)));
        }

        public void SetLabel(string label)
        {
            label ??= "";
            if (Label == label) return;
            Label = label;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Label)));
        }

        public void SetHidden(bool hidden)
        {
            if (Hidden == hidden) return;
            Hidden = hidden;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(EyeGlyph)));
        }

        public void SetAssign(bool on)
        {
            if (Assign == on) return;
            Assign = on;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(AssignVisibility)));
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

    private ImageSource? TryMakeThumbnail(string name) => TryMakeThumbnail(name, null);

    private ImageSource? TryMakeThumbnail(string name, string? fullPath)
    {
        try
        {
            string ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
            byte[]? ReadNamed()
            {
                if (!string.IsNullOrEmpty(fullPath) && System.IO.File.Exists(fullPath))
                {
                    try { return System.IO.File.ReadAllBytes(fullPath); } catch { }
                }
                return _resolver.ReadBytesByName(name);
            }
            // texture/image preview (real)
            if (ext == ".ximg" || ext == "._ximg" || ext == ".dds")
            {
                byte[]? data = ReadNamed();
                if (data == null) return MakeTypeThumb("IMG");
                byte[] dds = (ext == ".dds") ? data : XimgParser.Parse(data).Payload;
                return TryDecodeDdsThumb(dds) ?? MakeTypeThumb("IMG");
            }
            if (ext == ".tga" || ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp")
            {
                byte[]? data = ReadNamed();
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

    internal static string extLabel(string name)
    {
        var e = System.IO.Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
        return e.Length == 0 ? "?" : (e.Length > 3 ? e.Substring(0,3) : e);
    }

    private ImageSource? TryMakeMeshThumb(string name) => TryMakeMeshThumb(name, null);

    private ImageSource? TryMakeMeshThumb(string name, string? fullPath)
    {
        try
        {
            byte[]? bytes = null;
            if (!string.IsNullOrEmpty(fullPath) && System.IO.File.Exists(fullPath))
            {
                try { bytes = System.IO.File.ReadAllBytes(fullPath); } catch { }
            }
            if (bytes == null) bytes = _resolver.ReadBytesByName(name);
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
        _undo.Push(new SceneOp
        {
            Kind = SceneOpKind.Transform,
            Item = it,
            Index = sc.SelectedIndex,
            Before = beforeT,
            After = it.Transform,
            CBefore = beforeC,
            CAfter = it.WorldCenter
        });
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

    private sealed class LandSector
    {
        public readonly System.Collections.Generic.List<LoadedScene.Item> Items = new();
        public readonly System.Collections.Generic.List<string> Files = new();
    }

    // --- Proxy Level data ---
    private readonly System.Collections.Generic.List<string> _proxyLandscapePaths = new();
    private readonly System.Collections.Generic.Dictionary<string, LandSector> _landSectors = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.HashSet<string> _mergedLands = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.HashSet<string> _landSectorBusy = new(System.StringComparer.OrdinalIgnoreCase);
    private System.Collections.Generic.List<SectorCell> _sectorCells = new();
    private bool _sectorMapSync;

    private void ProxyImportWorldLandscape_Click(object sender, RoutedEventArgs e) => ImportProxyLandscapes(null, loadIntoScene: true, clearScene: false);

    private async void ProxyNewLandscapePlane_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = NewLandscapePlanePath();
            LandscapePlane.Write(path);
            Log("Landscape plane: " + path);
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var loaded = await System.Threading.Tasks.Task.Run(() => svc.LoadLandscapeMeshes(new System.Collections.Generic.List<string> { path }));
            if (loaded.Count == 0)
            {
                Log("Landscape plane was written, but the mesh did not load.");
                return;
            }
            var mesh = loaded[0].mesh;
            var scene = MeshViewport.CurrentScene ?? new LoadedScene();
            var basis = System.Numerics.Matrix4x4.Identity;
            var c = mesh.Center;
            string fn = System.IO.Path.GetFileName(path) ?? path;
            scene.Items.Add(new LoadedScene.Item
            {
                Mesh = mesh,
                Transform = basis,
                OriginalTransform = basis,
                WorldCenter = c,
                OriginalWorldCenter = c,
                WorldRadius = mesh.Radius,
                LocalMin = mesh.LocalMin,
                LocalMax = mesh.LocalMax,
                Name = fn,
                SourceFile = path,
                Terrain = true
            });
            int index = scene.Items.Count - 1;
            var min = new System.Numerics.Vector3(float.MaxValue);
            var max = new System.Numerics.Vector3(float.MinValue);
            foreach (var it in scene.Items)
            {
                var r = new System.Numerics.Vector3(it.WorldRadius);
                min = System.Numerics.Vector3.Min(min, it.WorldCenter - r);
                max = System.Numerics.Vector3.Max(max, it.WorldCenter + r);
            }
            scene.Center = (min + max) * 0.5f;
            scene.Radius = (max - min).Length() * 0.5f;
            if (scene.Radius < 1f) scene.Radius = 1f;
            MeshViewport.SetScene(scene);
            RefreshScenePanels();
            _proxyLandscapePaths.Add(path);
            ProxyLandscapesList.Items.Add(new EyeRow(fn, fn, -1, EyeRow.Kind.LandscapeFile, false));
            MeshViewport.Select(index);
            _camera.Target = c;
            _camera.Distance = CameraSettings.FitDistance(mesh.Radius < 50f ? 50f : mesh.Radius);
            Log("Landscape plane in the scene: " + fn + " radius " + mesh.Radius.ToString("0") + " cm");
        }
        catch (Exception ex) { Log("Landscape plane error: " + ex.Message); }
    }

    /// <summary>Open world folder, never the game tree. A library world is left untouched.</summary>
    private string NewLandscapePlanePath()
    {
        string world = OpenWorldDirectory();
        string dir;
        if (world.Length > 0 && !SectorStamp.IsLibrary(world))
            dir = System.IO.Path.Combine(world, "Landscape");
        else
        {
            dir = @"D:\Data\NewWorld\Landscape";
            if (world.Length > 0)
                Log("Landscape plane stays out of the game folder. Written under D:\\Data\\NewWorld\\Landscape.");
        }
        System.IO.Directory.CreateDirectory(dir);
        for (int i = 0; i < 1000; i++)
        {
            string path = System.IO.Path.Combine(dir, "New_Landscape_Cell_" + i.ToString("00") + ".xcmsh");
            if (!System.IO.File.Exists(path)) return path;
        }
        throw new System.IO.IOException("Too many landscape planes in " + dir);
    }

    private async void ProxyNewEmptyWorld_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Log("Empty world: writing D:\\Data\\NewWorld");
            string prj = await System.Threading.Tasks.Task.Run(() => PlaneWorld.Write(@"D:\Data\NewWorld"));
            Log("Empty world: " + prj);
        }
        catch (Exception ex) { Log("Empty world error: " + ex.Message); }
    }
    private void ProxyImportMyrtana_Click(object sender, RoutedEventArgs e) { WipeActiveScene(); ImportProxyLandscapes("Myrtana", loadIntoScene: true, clearScene: false); }
    private void ProxyImportNordmar_Click(object sender, RoutedEventArgs e) { WipeActiveScene(); ImportProxyLandscapes("Nordmar", loadIntoScene: true, clearScene: false); }
    private void ProxyImportVarant_Click(object sender, RoutedEventArgs e) { WipeActiveScene(); ImportProxyLandscapes("Varant", loadIntoScene: true, clearScene: false); }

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
                RefreshNavClip();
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
            string landKey = System.IO.Path.GetFileName(_proxyLandscapePaths[idx]);
            var menu = new System.Windows.Controls.ContextMenu();
            var mi = new System.Windows.Controls.MenuItem { Header = "Import sector data" };
            mi.Click += (_, __) => ImportProxyLandscapeSectors(idx, replaceExisting: true);
            menu.Items.Add(mi);
            var merge = new System.Windows.Controls.MenuItem { Header = "Merge sector data" };
            merge.Click += (_, __) =>
            {
                ProxyLandscapesList.SelectedIndex = idx;
                MergeSectorData_Click(ProxyLandscapesList, new RoutedEventArgs());
            };
            menu.Items.Add(merge);
            if (LandSectorLoaded(landKey))
            {
                var del = new System.Windows.Controls.MenuItem { Header = "Delete sector data" };
                del.Click += (_, __) => DeleteLandSector(landKey);
                menu.Items.Add(del);
                bool hidden = LandSectorAllHidden(landKey);
                var hide = new System.Windows.Controls.MenuItem { Header = hidden ? "Show sector data" : "Hide sector data" };
                hide.Click += (_, __) => ToggleLandSectorHidden(landKey);
                menu.Items.Add(hide);
            }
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

    bool _worldSectorsOn;
    bool _worldSectorsBusy;
    int _worldSectorGen;

    private void ClearSectorViewer()
    {
        _sectorCells.Clear();
        _sectorMapSync = true;
        SectorCellList.ItemsSource = null;
        SectorCellList.SelectedIndex = -1;
        _sectorMapSync = false;
        SectorMap.SetCells(_sectorCells, false);
        SectorMapStatus.Text = "";
        HideWorldSectors();
        MeshViewport.SectorVisible = false;
        MeshViewport.FootVisible = false;
    }

    static string CellSpanLabel(System.Collections.Generic.List<SectorCell> cells)
    {
        var sizes = new System.Collections.Generic.SortedSet<int>();
        foreach (var c in cells)
            sizes.Add((int)MathF.Round((c.MaxX - c.MinX) / 100f));
        if (sizes.Count == 0) return "";
        if (sizes.Count == 1) return sizes.Min + " m";
        return string.Join(", ", sizes) + " m";
    }

    private void HideWorldSectors()
    {
        _worldSectorGen++;
        _worldSectorsOn = false;
        MeshViewport.ClearWorldVolumes();
        if (BtnWorldSectors == null) return;
        BtnWorldSectors.ClearValue(System.Windows.Controls.Control.BackgroundProperty);
        BtnWorldSectors.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
    }

    private async void ShowWorldSectors_Click(object sender, RoutedEventArgs e)
    {
        if (_worldSectorsBusy) return;
        if (_worldSectorsOn)
        {
            HideWorldSectors();
            Log("World sectors hidden.");
            return;
        }
        string world = OpenWorldDirectory();
        if (world.Length == 0)
        {
            Log("World sectors: open a project first.");
            return;
        }
        _worldSectorsBusy = true;
        BtnWorldSectors.IsEnabled = false;
        try
        {
            if (_activeTab != "world") SetMainTab("world");
            int gen = _worldSectorGen;
            float ground = MeshViewport.SectorPlaneY();
            Log("World sectors: reading ContextBox files in " + world);
            var boxes = await System.Threading.Tasks.Task.Run(() => CollectWorldDoors(world, ground));
            if (gen != _worldSectorGen) return;
            MeshViewport.SetWorldVolumes(boxes);
            _worldSectorsOn = true;
            BtnWorldSectors.Background = UiTheme.Accent;
            BtnWorldSectors.Foreground = UiTheme.OnAccent;
            Log(boxes.Length == 0
                ? "World sectors: no finite ContextBox in " + world
                : "World sectors: " + boxes.Length + " ContextBox doors. Camera stays.");
        }
        catch (Exception ex)
        {
            HideWorldSectors();
            Log("World sectors: " + ex.Message);
        }
        finally
        {
            _worldSectorsBusy = false;
            BtnWorldSectors.IsEnabled = true;
        }
    }

    private string OpenWorldDirectory()
    {
        string world = _openWorldDir ?? "";
        return world.Length > 0 && System.IO.Directory.Exists(world) ? world : "";
    }

    static MeshViewport.SectorVolume[] CollectWorldDoors(string worldDir, float ground)
    {
        var list = new System.Collections.Generic.List<MeshViewport.SectorVolume>(512);
        var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        foreach (string path in System.IO.Directory.EnumerateFiles(worldDir, "*.lrgeodat", System.IO.SearchOption.AllDirectories))
        {
            var foot = WorldProxyImportService.TryReadContextBox(path);
            if (foot == null) continue;
            var f = foot.Value;
            string key = MathF.Round(f.MinX) + "\t" + MathF.Round(f.MaxX) + "\t" + MathF.Round(f.MinZ) + "\t" + MathF.Round(f.MaxZ) + "\t" + MathF.Round(f.MinUp) + "\t" + MathF.Round(f.MaxUp);
            if (!seen.Add(key)) continue;
            float floor = f.HasUp ? f.MinUp : ground;
            float ceil = f.HasUp ? f.MaxUp : floor;
            list.Add(new MeshViewport.SectorVolume(f.MinX, f.MaxX, f.MinZ, f.MaxZ, floor, ceil, f.HasUp));
        }
        return list.ToArray();
    }

    private async void ProxySectorCells_Load(object sender, RoutedEventArgs e)
    {
        try
        {
            string world = OpenWorldDirectory();
            if (world.Length == 0)
            {
                SectorMapStatus.Text = "";
                Log("Sector map: open a project first.");
                return;
            }
            SectorMapStatus.Text = "Loading...";
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var cells = await System.Threading.Tasks.Task.Run(() => svc.FindWorldCells(world));
            _sectorCells = cells;
            _sectorMapSync = true;
            SectorCellList.ItemsSource = cells;
            SectorCellList.SelectedIndex = -1;
            _sectorMapSync = false;
            SectorMap.SetCells(cells, SectorMapAllBounds.IsChecked == true);
            string size = CellSpanLabel(cells);
            SectorMapStatus.Text = cells.Count == 0 ? "No cells" : cells.Count + " cells, " + size;
            Log(cells.Count == 0
                ? "Sector map: no cells in " + world
                : "Sector map: " + cells.Count + " cells, " + size + ", " + world);
        }
        catch (Exception ex) { Log("Sector map error: " + ex.Message); }
    }

    private void SectorMapAll_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        SectorMap.ShowAll = SectorMapAllBounds.IsChecked == true;
    }

    private void SectorBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        if (ChkSectorBox.IsChecked == true)
            FocusSectorCell(SectorCellList.SelectedIndex);
        else
            HideSectorBox();
    }

    private void HideSectorBox()
    {
        MeshViewport.SectorVisible = false;
        MeshViewport.FootVisible = false;
        MeshViewport.ClearVolumes();
        if (_doorEdit) ShowDoorCube();
    }

    private void SectorCellList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_sectorMapSync) return;
        int idx = SectorCellList.SelectedIndex;
        SectorFootprint? foot = null;
        if (idx >= 0 && idx < _sectorCells.Count)
            foot = WorldProxyImportService.TryReadContextBox(_sectorCells[idx].Path);
        SectorMap.Select(idx, foot);
        FocusSectorCell(idx);
    }

    private void SectorCellList_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        FocusSectorCell(SectorCellList.SelectedIndex);
    }

    private void SectorMap_CellChosen(int index)
    {
        if (index < 0 || index >= _sectorCells.Count) return;
        _sectorMapSync = true;
        SectorCellList.SelectedIndex = index;
        SectorCellList.ScrollIntoView(_sectorCells[index]);
        _sectorMapSync = false;
        SectorMap.Select(index, WorldProxyImportService.TryReadContextBox(_sectorCells[index].Path));
        FocusSectorCell(index);
    }

    /// <summary>Viewport click while a sector cell is shown. Drops the list row, the map highlight, and the square. The object pick still runs.</summary>
    private void ClearSectorCellSelection()
    {
        bool listed = SectorCellList.SelectedIndex >= 0;
        if (!listed && !MeshViewport.SectorVisible) return;
        if (listed)
        {
            _sectorMapSync = true;
            SectorCellList.SelectedIndex = -1;
            _sectorMapSync = false;
        }
        SectorMap.Select(-1, null);
        HideSectorBox();
    }

    /// <summary>Top-down on the 100 m cell. Orbit and pan stay available; another click frames it again.</summary>
    private void FocusSectorCell(int idx)
    {
        if (_doorEdit) return;
        if (ChkSectorBox.IsChecked != true) return;
        if (idx < 0 || idx >= _sectorCells.Count) return;
        var cell = _sectorCells[idx];
        var foot = WorldProxyImportService.TryReadContextBox(cell.Path);
        PlaceSectorVolume(cell.MinX, cell.MaxX, cell.MinZ, cell.MaxZ, cell.X, cell.Z, foot, cell.FileName);
    }

    /// <summary>100 m compiler square under a landscape click. The camera stays. A gap stays empty.</summary>
    private void HighlightSectorUnderLand()
    {
        if (!MeshViewport.PickPointValid)
        {
            ClearSectorCellSelection();
            return;
        }
        var hit = MeshViewport.PickPoint;
        int idx = SectorCellAt(hit.X, hit.Y);
        if (idx < 0)
        {
            ClearSectorCellSelection();
            return;
        }
        _sectorMapSync = true;
        SectorCellList.SelectedIndex = idx;
        SectorCellList.ScrollIntoView(_sectorCells[idx]);
        _sectorMapSync = false;
        var cell = _sectorCells[idx];
        var foot = WorldProxyImportService.TryReadContextBox(cell.Path);
        SectorMap.Select(idx, foot);
        if (ChkSectorBox.IsChecked == true)
            PlaceSectorVolume(cell.MinX, cell.MaxX, cell.MinZ, cell.MaxZ, cell.X, cell.Z, foot, cell.FileName, false);
    }

    /// <summary>Filename square that contains this point. East is render X, north is render Y. A shared edge goes to the nearer center.</summary>
    private int SectorCellAt(float east, float north)
    {
        int found = -1;
        float best = float.MaxValue;
        for (int i = 0; i < _sectorCells.Count; i++)
        {
            var c = _sectorCells[i];
            if (east < c.MinX || east > c.MaxX || north < c.MinZ || north > c.MaxZ) continue;
            float dx = east - c.X;
            float dy = north - c.Z;
            float d = dx * dx + dy * dy;
            if (d >= best) continue;
            best = d;
            found = i;
        }
        return found;
    }

    /// <summary>100 m cell as a column. Altitude is render Z. The gray dashes are this file's ContextBox.</summary>
    private void PlaceSectorVolume(float minX, float maxX, float minNorth, float maxNorth, float east, float north, SectorFootprint? foot, string? label, bool frame = true)
    {
        if (_doorEdit) return;
        float plane = MeshViewport.SectorPlaneY();
        bool terrain = MeshViewport.TerrainOverlapZ(minX, maxX, minNorth, maxNorth, out float tLo, out float tHi);
        float upLo = 0f, upHi = 0f;
        bool box = false;
        if (foot is SectorFootprint found && found.HasUp)
        {
            box = true;
            upLo = found.MinUp;
            upHi = found.MaxUp;
        }
        float ground, lo, hi;
        if (terrain)
        {
            ground = (tLo + tHi) * 0.5f;
            lo = tLo - 2000f;
            hi = tHi + 6000f;
            if (hi - lo < 10000f) hi = lo + 10000f;
            if (box && upHi + 2000f > hi) hi = upHi + 2000f;
        }
        else if (box)
        {
            ground = upLo;
            lo = upLo - 3000f;
            hi = MathF.Max(upHi + 4000f, upLo + 10000f);
        }
        else
        {
            ground = plane;
            lo = plane - 3000f;
            hi = plane + 10000f;
        }
        if (hi - lo > 80000f) { lo = ground - 3000f; hi = ground + 14000f; }
        MeshViewport.SectorVisible = true;
        MeshViewport.SectorMinX = minX;
        MeshViewport.SectorMaxX = maxX;
        MeshViewport.SectorMinZ = minNorth;
        MeshViewport.SectorMaxZ = maxNorth;
        MeshViewport.SectorY = ground;
        MeshViewport.SectorBase = lo;
        MeshViewport.SectorTop = hi;
        if (foot is SectorFootprint fp)
        {
            MeshViewport.FootVisible = true;
            MeshViewport.FootMinX = fp.MinX;
            MeshViewport.FootMaxX = fp.MaxX;
            MeshViewport.FootMinZ = fp.MinZ;
            MeshViewport.FootMaxZ = fp.MaxZ;
            MeshViewport.FootY = fp.HasUp ? fp.MinUp : ground;
        }
        else
            MeshViewport.FootVisible = false;
        if (frame) FrameSectorSquare(east, ground, north);
        if (string.IsNullOrEmpty(label)) return;
        float eastM = (maxX - minX) / 100f;
        float northM = (maxNorth - minNorth) / 100f;
        string dash = foot is SectorFootprint shown
            ? " Dashed ContextBox " + ((shown.MaxX - shown.MinX) / 100f).ToString("0.#") + " m east by " + ((shown.MaxZ - shown.MinZ) / 100f).ToString("0.#") + " m north."
            : " This file has no ContextBox, so there is no dashed outline.";
        string how = terrain ? "Column crosses the loaded landscape." : box ? "No landscape on this square. Column uses the file altitude." : "No landscape and no file altitude. Column uses the shared ground.";
        Log("Cell " + label + ": " + eastM.ToString("0") + " m by " + northM.ToString("0") + " m, column " + (lo / 100f).ToString("0.#") + " m to " + (hi / 100f).ToString("0.#") + " m. " + how + dash + (frame ? "" : " Camera stays."));
    }

    /// <summary>Oblique view onto the cell. x is east, y is altitude, z is north. Render keeps altitude in Z. Fly is left first, otherwise leaving fly would pull the orbit target into the sky.</summary>
    private void FrameSectorSquare(float x, float y, float z)
    {
        if (_flyMode) SetFlyMode(false);
        _camera.Target = new System.Numerics.Vector3(x, z, y);
        _camera.Distance = 42000f;
        _camera.Yaw = MathF.PI * 0.5f + 0.55f;
        _camera.Pitch = 0.38f;
    }

    private void ShowSectorSquare(float x, float z)
    {
        PlaceSectorVolume(x - 5000f, x + 5000f, z - 5000f, z + 5000f, x, z, null, null);
    }

    /// <summary>.lrgeo has no mesh. The sibling .lrgeodat ContextBox is the dashed footprint.</summary>
    private void ShowGeometryFile(string path)
    {
        try
        {
            if (_doorEdit) return;
            if (_activeTab != "world") SetMainTab("world");
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            string dat = path;
            if (ext == ".lrgeo")
            {
                string sibling = System.IO.Path.ChangeExtension(path, ".lrgeodat");
                if (!System.IO.File.Exists(sibling))
                {
                    MeshViewport.FootVisible = false;
                    MeshViewport.ClearVolumes();
                    Log("lrgeo: " + System.IO.Path.GetFileName(path) + " is a 264-byte layer record. It has no mesh and no box, and the sibling lrgeodat is missing.");
                    return;
                }
                dat = sibling;
            }
            var foot = WorldProxyImportService.TryReadContextBox(dat);
            if (foot == null)
            {
                MeshViewport.FootVisible = false;
                MeshViewport.ClearVolumes();
                Log("lrgeodat: " + System.IO.Path.GetFileName(dat) + " has no finite ContextBox. There is no mesh in this file.");
                return;
            }
            var box = foot.Value;
            float y = box.HasUp ? (box.MinUp + box.MaxUp) * 0.5f : MeshViewport.SectorPlaneY();
            float floor = box.HasUp ? box.MinUp : y;
            float ceil = box.HasUp ? box.MaxUp : y;
            MeshViewport.SectorVisible = false;
            MeshViewport.FootVisible = false;
            MeshViewport.SetVolumes(new[]
            {
                new MeshViewport.SectorVolume(box.MinX, box.MaxX, box.MinZ, box.MaxZ, floor, ceil, box.HasUp)
            });
            float cx = (foot.Value.MinX + foot.Value.MaxX) * 0.5f;
            float cz = (foot.Value.MinZ + foot.Value.MaxZ) * 0.5f;
            float span = MathF.Max(foot.Value.MaxX - foot.Value.MinX, foot.Value.MaxZ - foot.Value.MinZ);
            float dist = MathF.Max(8000f, span * 1.6f);
            if (dist > 120000f) dist = 120000f;
            if (_flyMode) SetFlyMode(false);
            _camera.Target = new System.Numerics.Vector3(cx, cz, y);
            _camera.Distance = dist;
            _camera.Yaw = MathF.PI * 0.5f + 0.55f;
            _camera.Pitch = 0.38f;
            float east = (box.MaxX - box.MinX) / 100f;
            float north = (box.MaxZ - box.MinZ) / 100f;
            string up = box.HasUp ? ", " + ((box.MaxUp - box.MinUp) / 100f).ToString("0.#") + " m up" : ", flat";
            Log("ContextBox " + System.IO.Path.GetFileName(dat) + ": " + east.ToString("0.#") + " m east by " + north.ToString("0.#") + " m north" + up + ". Dashed volume, not the 100 m cell. lrgeo itself stores no geometry.");
        }
        catch (Exception ex) { Log("Geometry file error: " + ex.Message); }
    }


    private async void ProxyBBoxAudit_Click(object sender, RoutedEventArgs e)
    {
        if (_bboxAuditRunning) return;
        _bboxAuditRunning = true;
        WorldProgressWindow? win = null;
        try
        {
            var index = _worldIndex;
            if (index == null || index.Instances.Count == 0)
            {
                win = new WorldProgressWindow("Test bbox") { Owner = this };
                win.Show();
                win.SetStatus("Indexing...");
                Log("Test bbox: no index yet, building it once");
                var progress = new Progress<(double v, double m, string status, string line)>(p =>
                {
                    if (win == null) return;
                    if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                    if (p.m > 0) win.SetProgress(p.v, p.m);
                    if (!string.IsNullOrEmpty(p.line)) win.AddLine(p.line);
                });
                var built = await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.BuildIndexFromPaksAndRoots(
                        report: s => ((IProgress<(double, double, string, string)>)progress).Report((0, 0, "", s)),
                        progress: (v, m, st) => ((IProgress<(double, double, string, string)>)progress).Report((v, m, st, ""))));
                index = built.index;
                if (index.Instances.Count > 0) _worldIndex = index;
            }
            else
                Log($"Test bbox: index already exists ({index.Instances.Count}), not rebuilding");

            if (index == null || index.Instances.Count == 0)
            {
                MessageBox.Show(this, "The index is empty. Load a PAK or a data folder first.", "Test bbox");
                return;
            }

            if (win == null)
            {
                win = new WorldProgressWindow("Test bbox") { Owner = this };
                win.Show();
            }
            win.SetStatus("Measuring landscape boxes...");
            var scene = _activeTab == "world" ? MeshViewport.CurrentScene : _worldTabState.Scene;
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var lines = new Progress<string>(s =>
            {
                if (win == null || string.IsNullOrEmpty(s)) return;
                win.SetStatus(s);
                win.AddLine(s);
            });
            WorldIndex held = index;
            var result = await System.Threading.Tasks.Task.Run(() =>
                svc.AuditLandscapeCoverage(held, scene, s => ((IProgress<string>)lines).Report(s), null));

            if (!string.IsNullOrEmpty(result.Error))
            {
                try { win.Close(); } catch { }
                win = null;
                MessageBox.Show(this, result.Error, "Test bbox");
                return;
            }

            int placed = 0;
            if (result.ImportIndex.Instances.Count > 0)
            {
                int total = result.ImportIndex.Instances.Count;
                win.SetStatus("Importing sector objects: " + total);
                win.AddLine(total + " objects are inside the boxes. Loading meshes...");
                int uiLines = 0;
                DateTime uiLast = DateTime.UtcNow;
                var buildProg = new Progress<(double v, double m, string status, string line)>(p =>
                {
                    if (win == null) return;
                    if (!string.IsNullOrEmpty(p.status)) win.SetStatus(p.status);
                    if (p.m > 0) win.SetProgress(p.v, p.m);
                    if (!string.IsNullOrEmpty(p.line))
                    {
                        uiLines++;
                        var now = DateTime.UtcNow;
                        if (uiLines < 40 || (now - uiLast).TotalMilliseconds > 250)
                        {
                            uiLast = now;
                            win.AddLine(p.line);
                        }
                    }
                });
                WorldIndex importIndex = result.ImportIndex;
                var imported = await System.Threading.Tasks.Task.Run(() =>
                    WorldImport.BuildSceneFromIndex(importIndex,
                        report: s => ((IProgress<(double, double, string, string)>)buildProg).Report((0, 0, "", s)),
                        progress: (v, m, st) => ((IProgress<(double, double, string, string)>)buildProg).Report((v, m, st, ""))));
                var files = new List<string>();
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var insts = importIndex.Instances;
                for (int i = 0; i < insts.Count; i++)
                {
                    string fu = insts[i].FileUri ?? "";
                    if (fu.Length > 0 && used.Add(fu)) files.Add(fu);
                }
                if (_activeTab != "world") SetMainTab("world");
                ApplyImportedSectorScene(imported, total, files, replaceExisting: true);
                placed = total;
            }

            try { win.Close(); } catch { }
            win = null;

            Log("Test bbox: landscapes=" + result.Landscapes + " placed=" + placed
                + " single=" + result.Single + " dups=" + result.Overlap
                + " gaps=" + result.Gap + " missing=" + result.Missing
                + " borderOverlap=" + result.BorderOverlap + " borderGap=" + result.BorderGap
                + " guidFar=" + result.GuidFar
                + " empty=" + result.EmptyBoxes);

            if (result.Overlap == 0 && result.Gap == 0 && result.Missing == 0
                && result.BorderOverlap == 0 && result.BorderGap == 0)
            {
                MessageBox.Show(this,
                    "The box edges meet.\n\n"
                    + placed + " sector objects were placed in the scene.\n"
                    + "No box overlaps, gaps, border duplicates, or missing objects.\n"
                    + "Distant copies of one GUID: " + result.GuidFar + ". That is not a box edge.\n\n"
                    + "Landscapes: " + result.Landscapes + " (in the scene " + result.FromScene + ", from disk " + result.FromDisk + ")\n"
                    + "Empty boxes: " + result.EmptyBoxes + ". That is not an error.",
                    "Test bbox");
                return;
            }
            ShowBBoxAuditWindow(result);
        }
        catch (Exception ex)
        {
            Log("Test bbox error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Test bbox");
        }
        finally
        {
            _bboxAuditRunning = false;
            try { win?.Close(); } catch { }
        }
    }

    private void ShowBBoxAuditWindow(WorldProxyImportService.BBoxAuditResult result)
    {
        var win = new Window
        {
            Title = "Test bbox — differences",
            Width = 980,
            Height = 640,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = UiTheme.Window
        };
        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        string shown = result.Problems.Count < result.ProblemTotal
            ? "Showing " + result.Problems.Count + " of " + result.ProblemTotal + "."
            : "Showing all " + result.ProblemTotal + ".";
        var header = new TextBlock
        {
            Foreground = UiTheme.Ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
            Text = "Imported into the scene: " + result.ImportIndex.Instances.Count + ".\n"
                + "Box overlaps: " + result.BorderOverlap + " — two Landscape_Cell boxes overlap.\n"
                + "No join: " + result.BorderGap + " — a hole of up to 50 m between neighboring boxes.\n"
                + "Point in two boxes: " + result.Overlap + " — one GUID position on a shared edge. The same GUID at the other end of the map is not included (" + result.GuidFar + " such copies).\n"
                + "Object gaps: " + result.Gap + " — an object is near a box but outside it.\n"
                + "Missing: " + result.Missing + " — an object is far from every landscape.\n"
                + "Landscapes: " + result.Landscapes + " (scene " + result.FromScene + ", disk " + result.FromDisk + ")"
                + "    In exactly one: " + result.Single
                + "    Empty boxes (not an error): " + result.EmptyBoxes + "\n"
                + shown + " A click moves the camera."
        };

        var list = new ListBox
        {
            Background = UiTheme.Panel,
            Foreground = UiTheme.Ink,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x44)),
            FontFamily = new FontFamily("Consolas")
        };
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, UiTheme.Ink.Clone()));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4, 2, 4, 2)));
        list.ItemContainerStyle = itemStyle;
        for (int i = 0; i < result.Problems.Count; i++)
            list.Items.Add(result.Problems[i].Title);
        list.PreviewMouseLeftButtonUp += (_, ev) =>
        {
            var dep = ev.OriginalSource as DependencyObject;
            while (dep != null && dep is not ListBoxItem)
                dep = VisualTreeHelper.GetParent(dep);
            if (dep is not ListBoxItem row) return;
            int i = list.ItemContainerGenerator.IndexFromContainer(row);
            if (i < 0 || i >= result.Problems.Count) return;
            FocusBBoxHit(result.Problems[i]);
        };

        var close = new Button
        {
            Content = "Close",
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Padding = new Thickness(14, 4, 14, 4)
        };
        close.Click += (_, __) => win.Close();

        Grid.SetRow(header, 0);
        Grid.SetRow(list, 1);
        Grid.SetRow(close, 2);
        root.Children.Add(header);
        root.Children.Add(list);
        root.Children.Add(close);
        win.Content = root;
        win.Show();
    }

    private void FocusBBoxHit(WorldProxyImportService.BBoxAuditHit hit)
    {
        if (_activeTab != "world") SetMainTab("world");
        var sc = MeshViewport.CurrentScene;
        int best = -1;
        if (sc != null)
        {
            float bestD = 300f * 300f;
            for (int i = 0; i < sc.Items.Count; i++)
            {
                var it = sc.Items[i];
                if (it == null) continue;
                if (!string.IsNullOrEmpty(hit.Guid) && string.Equals(it.Guid, hit.Guid, StringComparison.OrdinalIgnoreCase))
                {
                    best = i;
                    break;
                }
                float d2 = (it.WorldCenter - hit.Render).LengthSquared();
                if (d2 < bestD) { bestD = d2; best = i; }
            }
        }
        if (best >= 0)
        {
            MeshViewport.Select(best);
            SyncSelectionPanels(best);
            MeshViewport.FocusSelected(_camera);
            Log("Test bbox: camera on " + hit.Name);
            return;
        }
        _camera.Target = hit.Render;
        _camera.Distance = 4000f;
        Log("Test bbox: the object is not in the scene, camera on "
            + hit.Render.X.ToString("0") + " " + hit.Render.Y.ToString("0") + " " + hit.Render.Z.ToString("0"));
    }

    private sealed class SeamHit
    {
        public string Title = "";
        public readonly System.Collections.Generic.List<LoadedScene.Item> Copies = new();
    }

    private void SeamCheck_Click(object sender, RoutedEventArgs e)
    {
        var scene = MeshViewport.CurrentScene;
        PruneLandSectors(scene);
        if (scene == null || _landSectors.Count < 2)
        {
            MessageBox.Show(this,
                "Sector objects from two landscapes are required.\nImport replaces the previous set. Use Merge sector data for the second landscape.",
                "Seams 20 m");
            return;
        }

        const float pad = 2000f;
        var boxes = new System.Collections.Generic.List<(string name, Vector3 min, Vector3 max)>();
        var missing = new System.Collections.Generic.List<string>();
        foreach (var kv in _landSectors)
        {
            LoadedScene.Item? land = null;
            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                if (it == null || !it.Terrain) continue;
                if (string.Equals(LandFileName(it), kv.Key, StringComparison.OrdinalIgnoreCase)) { land = it; break; }
            }
            if (land != null && WorldProxyImportService.TryLandscapeRenderAabb(land, out var min, out var max))
                boxes.Add((kv.Key, min, max));
            else
                missing.Add(kv.Key);
        }
        if (boxes.Count < 2)
        {
            MessageBox.Show(this,
                "Fewer than two imports have a landscape box. Import the Landscape_Cell meshes first.",
                "Seams 20 m");
            return;
        }

        var owner = new System.Collections.Generic.Dictionary<LoadedScene.Item, System.Collections.Generic.List<string>>();
        foreach (var kv in _landSectors)
        {
            var pack = kv.Value.Items;
            for (int i = 0; i < pack.Count; i++)
            {
                var it = pack[i];
                if (it == null || it.Terrain || it.Mesh == null) continue;
                if (!owner.TryGetValue(it, out var names))
                {
                    names = new System.Collections.Generic.List<string>();
                    owner[it] = names;
                }
                if (!names.Contains(kv.Key)) names.Add(kv.Key);
            }
        }

        var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<LoadedScene.Item>>(StringComparer.Ordinal);
        foreach (var it in owner.Keys)
        {
            string key = ExactSeamKey(it.WorldCenter);
            if (!groups.TryGetValue(key, out var list))
            {
                list = new System.Collections.Generic.List<LoadedScene.Item>();
                groups[key] = list;
            }
            list.Add(it);
        }

        var hits = new System.Collections.Generic.List<SeamHit>();
        int grassPairs = 0;
        foreach (var group in groups.Values)
        {
            if (group.Count < 2) continue;
            var p = group[0].WorldCenter;
            var claim = new System.Collections.Generic.List<string>();
            bool inPad = false;
            for (int b = 0; b < boxes.Count; b++)
            {
                bool raw = InLandscapeBox(p, boxes[b].min, boxes[b].max, 0f);
                bool padded = InLandscapeBox(p, boxes[b].min, boxes[b].max, pad);
                if (!padded) continue;
                if (!raw)
                {
                    inPad = true;
                    claim.Add(boxes[b].name + " 20 m margin");
                }
                else
                    claim.Add(boxes[b].name + " inside");
            }
            if (!inPad) continue;

            var marked = new bool[group.Count];
            bool same = false;
            bool grass = false;
            for (int i = 0; i < group.Count; i++)
            {
                for (int j = i + 1; j < group.Count; j++)
                {
                    if (!SameSeamName(group[i], group[j])) continue;
                    if (Vector3.Distance(group[i].WorldCenter, group[j].WorldCenter) > 0.1f) continue;
                    bool pairGrass = IsSeamGrass(group[i]) || IsSeamGrass(group[j]);
                    if (pairGrass && !SameSeamPose(group[i], group[j])) continue;
                    marked[i] = marked[j] = true;
                    same = true;
                    if (pairGrass) grass = true;
                }
            }
            if (grass) grassPairs++;
            if (!same) continue;

            var files = new System.Collections.Generic.List<string>();
            int copies = 0;
            for (int i = 0; i < group.Count; i++)
            {
                if (!marked[i]) continue;
                copies++;
                string file = System.IO.Path.GetFileName(group[i].SourceFile ?? "");
                if (file.Length > 0 && !files.Contains(file)) files.Add(file);
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string coord = p.X.ToString("0.###", inv) + ", " + p.Y.ToString("0.###", inv) + ", " + p.Z.ToString("0.###", inv);
            string namesLine = "";
            for (int i = 0; i < group.Count && namesLine.Length < 180; i++)
            {
                if (!marked[i]) continue;
                if (namesLine.Length > 0) namesLine += " | ";
                string guid = group[i].Guid ?? "";
                if (guid.Length > 8) guid = guid.Substring(0, 8);
                namesLine += SeamMeshName(group[i]) + (guid.Length > 0 ? " " + guid : "");
            }
            var hit = new SeamHit
            {
                Title = (grass ? "grass 1:1  " : "") + copies + " with one name  " + coord
                    + (grass ? "  rotation matched" : "") + "  —  " + string.Join("; ", claim)
                    + (namesLine.Length > 0 ? "  —  " + namesLine : "")
                    + (files.Count > 0 ? "  —  " + string.Join(", ", files) : "")
            };
            for (int i = 0; i < group.Count; i++)
                if (marked[i]) hit.Copies.Add(group[i]);
            hits.Add(hit);
        }
        hits.Sort((a, b) =>
        {
            int c = b.Copies.Count.CompareTo(a.Copies.Count);
            if (c != 0) return c;
            bool ap = a.Title.IndexOf("20 m margin", StringComparison.Ordinal) >= 0;
            bool bp = b.Title.IndexOf("20 m margin", StringComparison.Ordinal) >= 0;
            if (ap != bp) return bp ? 1 : -1;
            return string.Compare(a.Title, b.Title, StringComparison.Ordinal);
        });

        Log("Seam 20 m: lands=" + boxes.Count + " objects=" + owner.Count + " same=" + hits.Count + " grassPairs=" + grassPairs
            + (missing.Count > 0 ? " noBox=" + missing.Count : ""));
        if (hits.Count == 0)
        {
            MessageBox.Show(this,
                "No duplicates. The 20 m strip has no two objects with the same name and the same point.\n"
                + "Grass was checked too: a 1:1 copy is the same name, the same point, and the same rotation. Such pairs: 0.",
                "Seams 20 m");
            return;
        }
        ShowSeamWindow(hits, boxes.Count, owner.Count, grassPairs, missing);
    }

    private static bool IsSeamGrass(LoadedScene.Item it)
    {
        if (it.Kind == LoadedScene.StreamKind.Grass) return true;
        string n = SeamMeshName(it);
        return n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string ExactSeamKey(Vector3 t)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        return ((int)MathF.Round(t.X * 10f)).ToString(inv)
            + "|" + ((int)MathF.Round(t.Y * 10f)).ToString(inv)
            + "|" + ((int)MathF.Round(t.Z * 10f)).ToString(inv);
    }

    private static string SeamMeshName(LoadedScene.Item it)
    {
        string src = it.Mesh?.SourceName ?? "";
        if (src.Length > 0) return System.IO.Path.GetFileName(src);
        return it.Name ?? "";
    }

    private static bool SameSeamName(LoadedScene.Item a, LoadedScene.Item b)
    {
        string na = SeamMeshName(a);
        string nb = SeamMeshName(b);
        if (na.Length == 0 || nb.Length == 0) return false;
        if (na.Equals("eCEntityDynamicContext", StringComparison.OrdinalIgnoreCase)) return false;
        return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameSeamPose(LoadedScene.Item a, LoadedScene.Item b)
    {
        var ma = a.Transform;
        var mb = b.Transform;
        return Near(ma.M11, mb.M11) && Near(ma.M12, mb.M12) && Near(ma.M13, mb.M13)
            && Near(ma.M21, mb.M21) && Near(ma.M22, mb.M22) && Near(ma.M23, mb.M23)
            && Near(ma.M31, mb.M31) && Near(ma.M32, mb.M32) && Near(ma.M33, mb.M33)
            && NearPos(ma.M41, mb.M41) && NearPos(ma.M42, mb.M42) && NearPos(ma.M43, mb.M43);
    }

    private static bool Near(float x, float y) => MathF.Abs(x - y) <= 0.0001f;
    private static bool NearPos(float x, float y) => MathF.Abs(x - y) <= 0.1f;

    private static bool InLandscapeBox(Vector3 p, Vector3 min, Vector3 max, float pad)
    {
        return p.X >= min.X - pad && p.X <= max.X + pad
            && p.Y >= min.Y - pad && p.Y <= max.Y + pad
            && p.Z >= min.Z - pad && p.Z <= max.Z + pad;
    }

    private void ShowSeamWindow(System.Collections.Generic.List<SeamHit> hits, int lands, int objects, int grassPairs, System.Collections.Generic.List<string> missing)
    {
        const int cap = 1200;
        int shown = hits.Count < cap ? hits.Count : cap;
        var win = new Window
        {
            Title = "Seams 20 m",
            Width = 1100,
            Height = 640,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = UiTheme.Window
        };
        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        string miss = missing.Count == 0 ? "" : "\nNo box: " + string.Join(", ", missing) + ".";
        var header = new TextBlock
        {
            Foreground = UiTheme.Ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
            Text = "Lands: " + lands + ". Imported objects: " + objects + ". Pairs in the 20 m strip: " + hits.Count
                + ". Grass 1:1 among them: " + grassPairs + ".\n"
                + "The strip is outside the box and no farther than 20 m from the edge. Same name and a point within 1 mm. Grass also needs the same rotation and matrix translation, or it is not a 1:1 copy.\n"
                + "Double-click selects one copy. Move the gizmo: the second copy stays if the neighboring sector inserted it."
                + (shown < hits.Count ? "\nShowing " + shown + " of " + hits.Count + "." : "")
                + miss
        };
        var list = new ListBox
        {
            Background = UiTheme.Panel,
            Foreground = UiTheme.Ink,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x44)),
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11
        };
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, UiTheme.Ink.Clone()));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4, 2, 4, 2)));
        list.ItemContainerStyle = itemStyle;
        for (int i = 0; i < shown; i++) list.Items.Add(hits[i].Title);
        list.MouseDoubleClick += (_, _) =>
        {
            int i = list.SelectedIndex;
            if (i < 0 || i >= shown) return;
            FocusSeamHit(hits[i]);
        };
        var close = new Button
        {
            Content = "Close",
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Padding = new Thickness(14, 4, 14, 4)
        };
        close.Click += (_, _) => win.Close();
        Grid.SetRow(header, 0);
        Grid.SetRow(list, 1);
        Grid.SetRow(close, 2);
        root.Children.Add(header);
        root.Children.Add(list);
        root.Children.Add(close);
        win.Content = root;
        win.Show();
    }

    private void FocusSeamHit(SeamHit hit)
    {
        if (_activeTab != "world") SetMainTab("world");
        if (_flyMode) SetFlyMode(false);
        var sc = MeshViewport.CurrentScene;
        int best = -1;
        if (sc != null)
        {
            for (int c = 0; c < hit.Copies.Count; c++)
            {
                var copy = hit.Copies[c];
                for (int i = 0; i < sc.Items.Count; i++)
                {
                    if (!ReferenceEquals(sc.Items[i], copy)) continue;
                    if (copy.Hidden)
                    {
                        copy.Hidden = false;
                        for (int r = 0; r < SceneMeshesList.Items.Count; r++)
                            if (SceneMeshesList.Items[r] is EyeRow row && row.SceneIndex == i) row.SetHidden(false);
                    }
                    if (best < 0) best = i;
                    break;
                }
            }
        }
        if (best >= 0)
        {
            MeshViewport.Select(best);
            SyncSelectionPanels(best);
            MeshViewport.FocusSelected(_camera);
            Log("Seam 20 m: camera on " + SeamMeshName(hit.Copies[0]));
            return;
        }
        if (hit.Copies.Count > 0)
        {
            _camera.Target = hit.Copies[0].Transform.Translation;
            _camera.Distance = 4000f;
        }
        Log("Seam 20 m: the object is no longer in the scene");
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
        string landKey = LandFileName(landscape);
        bool tracked = false;
        try
        {
            if (landKey.Length > 0 && (_landSectorBusy.Contains(landKey) || LandSectorLoaded(landKey)))
            {
                Log("Sector data already exist: " + landKey);
                MessageBox.Show(this, "Sector data already exist.", "Import sector data");
                return;
            }
            if (landKey.Length > 0)
            {
                _landSectorBusy.Add(landKey);
                tracked = true;
            }
            Log($"Import sectors for landscape (bbox): {landscape?.Name}");
            var svc = new WorldProxyImportService(_resolver, _paks, Log);
            var current = MeshViewport.CurrentScene;
            if (_sceneBuiltFromIndex && current != null && current.Items.Count > 0)
            {
                Log("Import sectors: using objects already in the scene");
                var memory = await System.Threading.Tasks.Task.Run(() => svc.TakeItemsInsideLandscape(current, landscape));
                if (memory.filteredCount >= 0)
                {
                    ApplyImportedSectorScene(memory.scene, memory.filteredCount, memory.files, replaceExisting, landKey);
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
            ApplyImportedSectorScene(scene, filteredCount, files, replaceExisting, landKey);
            try { win?.Close(); } catch { }
        }
        catch (Exception ex) { Log("ImportSectorsForLandscape error: " + ex.Message); }
        finally
        {
            if (tracked) _landSectorBusy.Remove(landKey);
        }
    }

    private void ApplyImportedSectorScene(LoadedScene scene, int filteredCount, List<string> files, bool replaceExisting, string? landKey = null)
    {
        if (replaceExisting)
        {
            try { ProxySectorList.Items.Clear(); } catch { }
            _mergedLands.Clear();
        }
        RememberSectorFiles(files);
        var current = MeshViewport.CurrentScene;
        bool hadItems = current != null && current.Items.Count > 0;
        if (!hadItems)
        {
            if (scene.Items.Count > 0)
            {
                MeshViewport.SetScene(scene);
                PruneLandSectors(scene);
                var tracked = new System.Collections.Generic.List<LoadedScene.Item>();
                for (int i = 0; i < scene.Items.Count; i++)
                {
                    var it = scene.Items[i];
                    if (it == null || it.Terrain || it.Mesh == null) continue;
                    tracked.Add(it);
                }
                RememberLandSector(landKey, tracked, files);
                NoteSectorMerge(replaceExisting, landKey);
                RefreshScenePanels();
                FrameScene(scene, keepUserZoom: true);
            }
            Log($"Proxy sectors imported: instances={filteredCount} files={files.Count} sceneItems={scene.Items.Count}");
            RefreshNavClip();
            return;
        }

        int removed = 0;
        if (replaceExisting)
            removed = current!.Items.RemoveAll(it => it != null && !it.Terrain);
        PruneLandSectors(current);
        var mergedItems = WorldProxyImportService.AppendNewSectorItems(current!, scene);
        int added = mergedItems.added;
        RememberLandSector(landKey, mergedItems.tracked, files);
        NoteSectorMerge(replaceExisting, landKey);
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
        RefreshNavClip();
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
            if (string.IsNullOrEmpty(f) || IsStubWorldFile(f) || !have.Add(f)) continue;
            ProxySectorList.Items.Add(new EyeRow(SectorShownName(f), f, -1, EyeRow.Kind.SectorFile, false));
        }
    }

    private static string LandFileName(LoadedScene.Item? landscape)
    {
        if (landscape == null) return "";
        string file = System.IO.Path.GetFileName(landscape.SourceFile ?? "");
        if (!string.IsNullOrEmpty(file)) return file;
        return System.IO.Path.GetFileName(landscape.Name ?? "") ?? "";
    }

    private bool LandSectorLoaded(string landKey)
    {
        if (string.IsNullOrEmpty(landKey) || !_landSectors.ContainsKey(landKey)) return false;
        PruneLandSectors(MeshViewport.CurrentScene);
        return _landSectors.TryGetValue(landKey, out var pack) && pack.Items.Count > 0;
    }

    private bool LandSectorAllHidden(string landKey)
    {
        if (!_landSectors.TryGetValue(landKey, out var pack) || pack.Items.Count == 0) return false;
        for (int i = 0; i < pack.Items.Count; i++)
            if (pack.Items[i] != null && !pack.Items[i].Hidden) return false;
        return true;
    }

    private void PruneLandSectors(LoadedScene? scene)
    {
        if (_landSectors.Count == 0) return;
        System.Collections.Generic.HashSet<LoadedScene.Item>? live = null;
        if (scene != null)
        {
            live = new System.Collections.Generic.HashSet<LoadedScene.Item>();
            for (int i = 0; i < scene.Items.Count; i++)
                if (scene.Items[i] != null) live.Add(scene.Items[i]);
        }
        var dead = new System.Collections.Generic.List<string>();
        foreach (var kv in _landSectors)
        {
            if (live == null)
            {
                dead.Add(kv.Key);
                continue;
            }
            kv.Value.Items.RemoveAll(it => it == null || !live.Contains(it));
            if (kv.Value.Items.Count == 0) dead.Add(kv.Key);
        }
        for (int i = 0; i < dead.Count; i++) _landSectors.Remove(dead[i]);
        SyncSeamCheck();
    }

    private void NoteSectorMerge(bool replaceExisting, string? landKey)
    {
        if (!replaceExisting && !string.IsNullOrEmpty(landKey) && _landSectors.ContainsKey(landKey))
            _mergedLands.Add(landKey);
        SyncSeamCheck();
    }

    private void SyncSeamCheck()
    {
        if (_mergedLands.Count > 0)
        {
            var drop = new System.Collections.Generic.List<string>();
            foreach (var key in _mergedLands)
                if (!_landSectors.ContainsKey(key)) drop.Add(key);
            for (int i = 0; i < drop.Count; i++) _mergedLands.Remove(drop[i]);
        }
        try { MenuSeamCheck.IsEnabled = _mergedLands.Count > 0; } catch { }
    }

    private void RememberLandSector(string? landKey, System.Collections.Generic.List<LoadedScene.Item> items, List<string>? files)
    {
        if (string.IsNullOrEmpty(landKey) || items.Count == 0) return;
        if (!_landSectors.TryGetValue(landKey, out var pack))
        {
            pack = new LandSector();
            _landSectors[landKey] = pack;
        }
        for (int i = 0; i < items.Count; i++)
            if (items[i] != null) pack.Items.Add(items[i]);
        if (files != null)
        {
            for (int i = 0; i < files.Count; i++)
            {
                string f = files[i];
                if (string.IsNullOrEmpty(f)) continue;
                bool have = false;
                for (int k = 0; k < pack.Files.Count; k++)
                    if (string.Equals(pack.Files[k], f, StringComparison.OrdinalIgnoreCase)) { have = true; break; }
                if (!have) pack.Files.Add(f);
            }
        }
        if (pack.Items.Count == 0) _landSectors.Remove(landKey);
    }

    private void ForgetLandSectorFiles(LandSector pack)
    {
        var still = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var kv in _landSectors)
        {
            if (ReferenceEquals(kv.Value, pack)) continue;
            for (int i = 0; i < kv.Value.Files.Count; i++) still.Add(kv.Value.Files[i]);
        }
        for (int i = ProxySectorList.Items.Count - 1; i >= 0; i--)
        {
            if (ProxySectorList.Items[i] is not EyeRow row || string.IsNullOrEmpty(row.Key)) continue;
            bool mine = false;
            for (int f = 0; f < pack.Files.Count; f++)
                if (string.Equals(pack.Files[f], row.Key, StringComparison.OrdinalIgnoreCase)) { mine = true; break; }
            if (mine && !still.Contains(row.Key)) ProxySectorList.Items.RemoveAt(i);
        }
    }

    private void DeleteLandSector(string landKey)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || !_landSectors.TryGetValue(landKey, out var pack))
        {
            Log("Delete sector data: nothing loaded for " + landKey);
            return;
        }
        var drop = new System.Collections.Generic.HashSet<LoadedScene.Item>(pack.Items);
        int removed = scene.Items.RemoveAll(it => it != null && drop.Contains(it));
        ForgetLandSectorFiles(pack);
        _landSectors.Remove(landKey);
        SyncSeamCheck();
        if (scene.Items.Count > 0) FitSceneBounds(scene);
        MeshViewport.Select(-1);
        MeshViewport.SetScene(scene.Items.Count > 0 ? scene : null);
        RefreshScenePanels();
        Log("Delete sector data: " + landKey + " removed=" + removed);
    }

    private void ToggleLandSectorHidden(string landKey)
    {
        PruneLandSectors(MeshViewport.CurrentScene);
        if (!_landSectors.TryGetValue(landKey, out var pack) || pack.Items.Count == 0)
        {
            Log("Hide sector data: nothing loaded for " + landKey);
            return;
        }
        bool show = LandSectorAllHidden(landKey);
        for (int i = 0; i < pack.Items.Count; i++)
            if (pack.Items[i] != null) pack.Items[i].Hidden = !show;
        RefreshScenePanels();
        Log((show ? "Show sector data: " : "Hide sector data: ") + landKey);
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
    internal static ImageSource MakeTypeThumb(string label)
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
        tb.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(System.Windows.Controls.ListBoxItem), 1) });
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
        tb.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(System.Windows.Controls.ListBoxItem), 1) });
        tb.SetValue(TextBlock.FontSizeProperty, 10.0);
        tb.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        tb.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
        sp.AppendChild(tb);
        return new DataTemplate { VisualTree = sp };
    }

    private void ToggleStreamKind_Click(object sender, RoutedEventArgs e)
    {
        if (_syncingFilters) return;
        if (sender is not System.Windows.Controls.Primitives.ToggleButton tb) return;
        bool on = tb.IsChecked == true;
        switch (tb.Tag as string)
        {
            case "actor": MeshViewport.ShowActors = on; Log(on ? "Actors: ON" : "Actors: OFF"); break;
            case "node": MeshViewport.ShowNodes = on; Log(on ? "Nodes: ON" : "Nodes: OFF"); break;
            case "entity": MeshViewport.ShowEntities = on; Log(on ? "Entities: ON" : "Entities: OFF"); break;
            case "tree": MeshViewport.ShowTrees = on; Log(on ? "Trees: ON" : "Trees: OFF"); break;
            case "grass": MeshViewport.ShowGrass = on; Log(on ? "Grass: ON" : "Grass: OFF"); break;
            case "hideall":
                MeshViewport.ShowActors = !on;
                MeshViewport.ShowNodes = !on;
                MeshViewport.ShowEntities = !on;
                MeshViewport.ShowTrees = !on;
                MeshViewport.ShowGrass = !on;
                Log(on ? "Hide all entities" : "Show all entities");
                break;
        }
        SyncFilterChecks();
    }

    private void ToggleTextures_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowTextures = BtnTex.IsChecked == true;
        Log("Textures: " + (MeshViewport.ShowTextures ? "ON" : "OFF"));
    }
    private void ToggleColliders_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowActorColliders = BtnCollider.IsChecked == true;
        Log(MeshViewport.ShowActorColliders ? "Actor colliders: ON (bodies and heads are capsules)" : "Actor colliders: OFF");
    }
    private void ToggleBBox_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowBBox = BtnBBox.IsChecked == true;
        Log("BBox: " + (MeshViewport.ShowBBox ? "ON" : "OFF"));
    }
    private void ToggleWireframe_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowWireframe = BtnWire.IsChecked == true;
        Log("Wireframe: " + (MeshViewport.ShowWireframe ? "selection" : "OFF"));
    }
    private void ToggleWireframeAll_Click(object sender, RoutedEventArgs e)
    {
        MeshViewport.ShowWireframeAll = BtnWireAll.IsChecked == true;
        Log("Wireframe world: " + (MeshViewport.ShowWireframeAll ? "ON" : "OFF"));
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
        if (_doorEdit)
        {
            try { BtnGizmo.IsChecked = true; } catch { }
            MeshViewport.ShowGizmo = _activeTab == "world";
            return;
        }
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
            if (ChkSectorAutofocus.IsChecked == true)
                HighlightSectorRow(SceneMeshesList.SelectedIndex);
            RefreshObjectParams();
        }
        catch (Exception ex) { Log("SceneMeshesList select error: " + ex.Message); }
    }

    private void SyncSelectionPanels(int idx)
    {
        _syncingListSelection = true;
        try
        {
            var scene = MeshViewport.CurrentScene;
            if (scene != null && SceneMeshesList.Items.Count != scene.Items.Count)
                RefreshScenePanels();
            if (idx >= 0 && idx < SceneMeshesList.Items.Count)
            {
                SceneMeshesList.SelectedIndex = idx;
                SceneMeshesList.ScrollIntoView(SceneMeshesList.SelectedItem);
                if (ChkSectorAutofocus.IsChecked == true)
                    HighlightSectorRow(idx);
                FocusProxyLandscape(idx);
            }
            else
            {
                SceneMeshesList.SelectedIndex = -1;
                if (ChkSectorAutofocus.IsChecked == true)
                    SectorDataList.SelectedIndex = -1;
            }
        }
        finally { _syncingListSelection = false; }
        RefreshObjectParams();
    }

    private void HighlightSectorRow(int sceneIndex)
    {
        FocusPickedEntity(sceneIndex);
    }

    private static void CenterListIndex(System.Windows.Controls.ListBox list, int index)
    {
        if (index < 0 || index >= list.Items.Count) return;
        list.UpdateLayout();
        var sv = FindScrollViewer(list);
        if (sv == null)
        {
            list.ScrollIntoView(list.Items[index]);
            return;
        }
        double view = sv.ViewportHeight;
        if (double.IsNaN(view) || view < 1)
        {
            list.ScrollIntoView(list.Items[index]);
            list.UpdateLayout();
            view = sv.ViewportHeight;
        }
        double offset = index - Math.Max(0, view - 1) * 0.5;
        if (offset < 0) offset = 0;
        sv.ScrollToVerticalOffset(offset);
    }

    private static System.Windows.Controls.ScrollViewer? FindScrollViewer(System.Windows.DependencyObject root)
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is System.Windows.Controls.ScrollViewer sv) return sv;
            var deep = FindScrollViewer(child);
            if (deep != null) return deep;
        }
        return null;
    }

    private void FocusProxyLandscape(int sceneIndex)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || (uint)sceneIndex >= (uint)scene.Items.Count) return;
        var it = scene.Items[sceneIndex];
        if (!it.Terrain) return;
        string fn = System.IO.Path.GetFileName(string.IsNullOrEmpty(it.SourceFile) ? (it.Name ?? "") : it.SourceFile);
        if (string.IsNullOrEmpty(fn)) return;
        int n = Math.Min(_proxyLandscapePaths.Count, ProxyLandscapesList.Items.Count);
        for (int i = 0; i < n; i++)
        {
            string row = System.IO.Path.GetFileName(_proxyLandscapePaths[i]);
            if (!string.Equals(row, fn, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(it.Name, row, StringComparison.OrdinalIgnoreCase))
                continue;
            ProxyLandscapesList.SelectedIndex = i;
            CenterListIndex(ProxyLandscapesList, i);
            return;
        }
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
            int n = SetRowHidden(scene, row, hidden);
            if (row.Mode == EyeRow.Kind.SceneItem)
            {
                row.SetHidden(hidden);
                if (!hidden) MarkFileEyesShown(scene, row.SceneIndex);
            }
            else
                PaintMatchingEyes(scene, row, hidden);
            Log(hidden ? $"Hidden: {row.Label} ({n})" : $"Shown: {row.Label} ({n})");
        }
        catch (Exception ex) { Log("Eye toggle error: " + ex.Message); }
    }

    private bool RowIsHidden(LoadedScene scene, EyeRow row)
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

    private int SetRowHidden(LoadedScene scene, EyeRow row, bool hidden)
    {
        if (row.Mode == EyeRow.Kind.SceneItem)
        {
            if (row.SceneIndex >= 0 && row.SceneIndex < scene.Items.Count)
            {
                scene.Items[row.SceneIndex].Hidden = hidden;
                return 1;
            }
            return 0;
        }
        int n = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            if (!EyeMatches(scene.Items[i], row)) continue;
            scene.Items[i].Hidden = hidden;
            n++;
        }
        return n;
    }

    private bool EyeMatches(LoadedScene.Item it, EyeRow row)
    {
        switch (row.Mode)
        {
            case EyeRow.Kind.Folder:
                return ItemInFolder(it, row.Key);
            case EyeRow.Kind.SourceFile:
                return ItemMatchesFile(it, row.Key);
            case EyeRow.Kind.LandscapeFile:
                return string.Equals(System.IO.Path.GetFileName(it.SourceFile ?? ""), row.Key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(it.Name ?? "", row.Key, StringComparison.OrdinalIgnoreCase);
            case EyeRow.Kind.SectorFile:
                string leaf = System.IO.Path.GetFileName(row.Key) ?? row.Key;
                string src = it.SourceFile ?? "";
                return string.Equals(src, row.Key, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(leaf) && src.IndexOf(leaf, StringComparison.OrdinalIgnoreCase) >= 0);
            case EyeRow.Kind.Entity:
                return row.Tag.Length == 32 && string.Equals(it.Guid, row.Tag, StringComparison.OrdinalIgnoreCase);
            default:
                return false;
        }
    }

    private void PaintMatchingEyes(LoadedScene scene, EyeRow source, bool hidden)
    {
        source.SetHidden(hidden);
        foreach (var obj in SceneMeshesList.Items)
        {
            if (obj is not EyeRow row || row.Mode != EyeRow.Kind.SceneItem) continue;
            if (row.SceneIndex < 0 || row.SceneIndex >= scene.Items.Count) continue;
            if (EyeMatches(scene.Items[row.SceneIndex], source))
                row.SetHidden(hidden);
        }
    }

    private void MarkFileEyesShown(LoadedScene scene, int index)
    {
        if (index < 0 || index >= scene.Items.Count) return;
        var it = scene.Items[index];
        void Show(System.Windows.Controls.ListBox box)
        {
            foreach (var obj in box.Items)
            {
                if (obj is EyeRow row && row.Mode != EyeRow.Kind.SceneItem && EyeMatches(it, row))
                    row.SetHidden(false);
            }
        }
        Show(SectorDataList);
        Show(ProxyLandscapesList);
        Show(ProxySectorList);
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
        Sync(ProxyLandscapesList);
        Sync(ProxySectorList);
    }

    private void RefreshScenePanels()
    {
        try
        {
            EnsureFreePoints();
            SceneMeshesList.Items.Clear();
            ObjectParamsList.Items.Clear();
            var scene = MeshViewport.CurrentScene;
            int have = 0;
            if (scene == null)
            {
                if (!_listsHeld)
                {
                    if (!_sectorTreeReady) RebuildSectorTree();
                    else AnnotateSectorRows();
                }
                RefreshSelectedGroups();
                if (have != _filterHave) { _filterHave = have; SyncFilterChecks(); }
                return;
            }

            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                have |= FilterKindBit(it.Kind);
                SceneMeshesList.Items.Add(new EyeRow(SceneRowLabel(i, it), it.SourceFile ?? "", i, EyeRow.Kind.SceneItem, it.Hidden));
            }

            if (!_listsHeld)
            {
                if (!_sectorTreeReady) RebuildSectorTree();
                else AnnotateSectorRows();
            }

            SyncEyeGlyphs(scene);
            RefreshObjectParams();
            RefreshSelectedGroups();
            if (have != _filterHave)
            {
                _filterHave = have;
                SyncFilterChecks();
            }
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
            ObjectParamsList.Items.Add($"Name: {ObjectFileName(it)}");
            ObjectParamsList.Items.Add($"SourceFile: {ShownSource(it.SourceFile)}");
            ObjectParamsList.Items.Add($"GUID: {it.Guid}");
            ObjectParamsList.Items.Add($"Template: {it.Template}");
            AppendEntityCard(it.Guid);
            AppendNpcPoints(it);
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
        finally { RefreshSelectedGroups(); }
    }

    private void AppendEntityCard(string guid)
    {
        if (_entityBook != null)
        {
            string card = _entityBook.Card(guid);
            if (card.Length == 0)
            {
                ObjectParamsList.Items.Add("Parent: this picture has no entity record");
                return;
            }
            string[] lines = card.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length > 0) ObjectParamsList.Items.Add(line);
            }
            return;
        }
        if (!string.IsNullOrEmpty(_rawProjectDir))
            ObjectParamsList.Items.Add("Parent: decompile this world again to read parents and property sets");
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
                b.Background = active ? UiTheme.Selected : UiTheme.Window;
                b.Foreground = active ? UiTheme.Text : UiTheme.Ink;
                b.BorderBrush = active ? UiTheme.Accent : UiTheme.BorderSoft;
                b.BorderThickness = new Thickness(0,0,0, active ? 2 : 0);
            }
            StyleTab(TabWorldBtn, tab=="world");
            StyleTab(TabAnimBtn, tab=="anim");
            StyleTab(TabViewerBtn, tab=="viewer");
            StyleTab(TabScriptsBtn, tab=="scripts");
            StyleTab(TabPakBtn, tab=="pak");

            if (_activeTab == "world" && !_doorEdit) _worldGizmoWanted = BtnGizmo.IsChecked == true;
            bool gizmoOn = (tab == "world") && (_worldGizmoWanted || _doorEdit);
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

    private void ShowTextWindow(string title, string text)
    {
        var box = new TextBox
        {
            Text = text, IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            TextWrapping = TextWrapping.NoWrap,
            Margin = new Thickness(8),
            Background = UiTheme.Panel,
            Foreground = UiTheme.Ink,
            BorderThickness = new Thickness(0)
        };
        FloatTab(new TabItem { Header = title, Tag = "tool", Content = box }, center: true, followMouse: false, width: 1000, height: 700);
    }

    private void ToolsButton_Click(object sender, RoutedEventArgs e)
    {
        SetMainTab("world");
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (TabWorldBtn?.ContextMenu == null) return;
            TabWorldBtn.ContextMenu.PlacementTarget = TabWorldBtn;
            TabWorldBtn.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            TabWorldBtn.ContextMenu.IsOpen = true;
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void ToolsOpen_Click(object sender, RoutedEventArgs e)
    {
        SetMainTab("world");
        string tag = (sender as FrameworkElement)?.Tag as string ?? "";
        TabItem? tab = TabById(tag);
        if (tab == null) return;
        FloatTab(tab, center: true, followMouse: false);
        if (tag == "data" && DataList.Items.Count == 0) DataBrowserRefresh_Click(sender, e);
    }

    private void FocusDockTab(TabItem tab)
    {
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, tab)) continue;
            if (kv.Key.WindowState == WindowState.Minimized) kv.Key.WindowState = WindowState.Normal;
            kv.Key.Activate();
            return;
        }
        var host = HostOf(tab);
        if (host == null) { FloatTab(tab, center: true, followMouse: false); return; }
        SetMainTab("world");
        host.SelectedItem = tab;
    }

    private void WorldAdminTabs_HeaderDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _headerDragArmed = false;
        _headerDragTab = null;
        if (e.ChangedButton != System.Windows.Input.MouseButton.Left) return;
        if (sender is not IInputElement host) return;
        if (!TryAdminTabHeader(e.OriginalSource as DependencyObject, out var tab)) return;
        _headerDragTab = tab;
        _headerDragStart = e.GetPosition(host);
        _headerDragArmed = true;
    }

    private void WorldAdminTabs_HeaderMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_headerDragArmed || _headerDragTab == null) return;
        if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { _headerDragArmed = false; return; }
        if (sender is not IInputElement host) return;
        var p = e.GetPosition(host);
        if (Math.Abs(p.X - _headerDragStart.X) < 8 && Math.Abs(p.Y - _headerDragStart.Y) < 8) return;
        var tab = _headerDragTab;
        _headerDragArmed = false;
        _headerDragTab = null;
        FloatTab(tab, center: false, followMouse: true);
    }

    private void WorldAdminTabs_HeaderRight(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!TryAdminTabHeader(e.OriginalSource as DependencyObject, out var tab)) return;
        e.Handled = true;
        var menu = new ContextMenu { Background = UiTheme.Button, Foreground = UiTheme.Ink };
        var fl = new MenuItem { Header = "Float", Background = UiTheme.Button, Foreground = UiTheme.Ink };
        fl.Click += (_, _) => FloatTab(tab, center: true, followMouse: false);
        menu.Items.Add(fl);
        var cl = new MenuItem { Header = "Close", Background = UiTheme.Button, Foreground = UiTheme.Ink };
        cl.Click += (_, _) => HideDockTab(tab);
        menu.Items.Add(cl);
        menu.PlacementTarget = HostOf(tab) ?? WorldAdminTabs;
        menu.IsOpen = true;
    }

    private bool TryAdminTabHeader(DependencyObject? src, out TabItem tab)
    {
        tab = null!;
        if (src == null) return false;
        var found = new System.Collections.Generic.List<TabItem>();
        for (DependencyObject? d = src; d != null; d = ParentOf(d))
            if (d is TabItem ti) found.Add(ti);
        for (int i = found.Count - 1; i >= 0; i--)
        {
            if (HostOf(found[i]) == null) continue;
            if (found[i].Content is DependencyObject content && IsDescendant(content, src)) return false;
            tab = found[i];
            return true;
        }
        return false;
    }

    private static DependencyObject? ParentOf(DependencyObject d)
    {
        if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
            return VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d);
        return LogicalTreeHelper.GetParent(d);
    }

    private static bool IsDescendant(DependencyObject root, DependencyObject node)
    {
        for (DependencyObject? d = node; d != null; d = ParentOf(d))
            if (ReferenceEquals(d, root)) return true;
        return false;
    }

    private void FloatTab(TabItem tab, bool center, bool followMouse, double width = 440, double height = 680)
    {
        if (tab == null) return;
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, tab)) continue;
            if (kv.Key.WindowState == WindowState.Minimized) kv.Key.WindowState = WindowState.Normal;
            if (center && !followMouse) CenterOnMain(kv.Key);
            kv.Key.Activate();
            return;
        }
        if (tab.Content is not UIElement content) return;
        tab.Content = null;
        UndockTab(tab);
        var win = new Window
        {
            Title = tab.Header?.ToString() ?? "Panel",
            Width = width,
            Height = height,
            MinWidth = 280,
            MinHeight = 180,
            WindowStyle = WindowStyle.SingleBorderWindow,
            ResizeMode = ResizeMode.CanResize,
            ShowInTaskbar = true,
            Background = UiTheme.Window,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Content = content,
            Owner = this
        };
        _floatTabs[win] = tab;
        win.SourceInitialized += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            _floatHwnd[hwnd] = win;
            System.Windows.Interop.HwndSource.FromHwnd(hwnd)?.AddHook(DockMoveHook);
        };
        win.Closing += (_, ev) =>
        {
            if (_closingDock) return;
            if ((tab.Tag as string) == "tool")
            {
                _floatTabs.Remove(win);
                HideDockPreview();
                return;
            }
            if (win.Content is UIElement content)
            {
                win.Content = null;
                tab.Content = content;
            }
            _floatTabs.Remove(win);
            HideDockPreview();
        };
        win.Closed += (_, _) =>
        {
            HideDockPreview();
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            _floatHwnd.Remove(hwnd);
            _floatTabs.Remove(win);
            if (!_closingDock && !_dockApplying) RefreshDockChrome();
        };
        CenterOnMain(win);
        if (followMouse || !center) PlaceAtCursor(win);
        win.Show();
        PrepareDockPreview();
        RefreshDockChrome();
        win.Activate();
        if (!followMouse)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (win.IsVisible) win.Activate();
            }));
            return;
        }
        try { System.Windows.Input.Mouse.Capture(null); } catch { }
        var handle = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
        SendMessage(handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
    }

    private void CenterOnMain(Window win)
    {
        win.Left = this.Left + Math.Max(0, (this.ActualWidth - win.Width) / 2);
        win.Top = this.Top + Math.Max(0, (this.ActualHeight - win.Height) / 2);
    }

    private void PlaceAtCursor(Window win)
    {
        if (!GetCursorPos(out var wp)) return;
        var src = PresentationSource.FromVisual(this);
        Point dip = src?.CompositionTarget != null
            ? src.CompositionTarget.TransformFromDevice.Transform(new Point(wp.X, wp.Y))
            : new Point(wp.X, wp.Y);
        win.Left = dip.X - 48;
        win.Top = dip.Y - 16;
    }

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
        if (root is DockLeaf leaf && host.Children.Count == 1 && ReferenceEquals(host.Children[0], leaf.Tabs))
            return;
        Realize(edge);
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

    private void DockFloat(Window win, DockTarget target)
    {
        if (!_floatTabs.TryGetValue(win, out var tab)) return;
        if (win.Content is not UIElement content) return;
        HideDockPreview();
        win.Content = null;
        tab.Content = content;
        string edge = _dockPrimary.ContainsKey(target.Edge) ? target.Edge : "right";
        string place = target.Place;
        if (!DockHorizontalOk(edge) && (place == "left" || place == "right")) place = "tab";
        DockLeaf? leaf = null;
        if (place is "above" or "below" or "left" or "right")
        {
            var onto = LeafOf(target.Group);
            if (onto != null && onto.Tabs.Items.Count > 0 && ContainsLeaf(_dockRoot[edge], onto))
            {
                leaf = NewLeaf(edge);
                SplitBeside(edge, onto, leaf, place);
            }
            else if (target.Group == null && RegionOccupied(edge))
            {
                leaf = NewLeaf(edge);
                InsertAtEdge(edge, leaf, place);
            }
            else
            {
                leaf = FirstOccupied(edge) ?? _dockPrimary[edge];
                if (!ContainsLeaf(_dockRoot[edge], leaf)) _dockRoot[edge] = leaf;
            }
        }
        else
        {
            leaf = LeafOf(target.Group);
            if (leaf == null || !ContainsLeaf(_dockRoot[edge], leaf) || leaf.Tabs.Items.Count == 0)
                leaf = FirstOccupied(edge) ?? _dockPrimary[edge];
            if (!ContainsLeaf(_dockRoot[edge], leaf)) _dockRoot[edge] = leaf;
        }
        leaf ??= _dockPrimary[edge];
        MoveTab(leaf.Tabs, tab);
        _dockHome[tab] = edge;
        SetMainTab("world");
        _closingDock = true;
        try { win.Close(); }
        finally { _closingDock = false; }
        PruneEdge(edge);
        RealizeIfNeeded(edge);
        RefreshDockChrome();
    }

    private IntPtr DockMoveHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0x0216 && msg != 0x0232) return IntPtr.Zero;
        _dockTarget = DockTargetUnderCursor();
        ShowDockPreview(_dockTarget);
        RedrawWindow(hwnd, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0100 | 0x0080);
        if (msg == 0x0232 && _dockTarget != null && _floatHwnd.TryGetValue(hwnd, out var win))
        {
            var target = _dockTarget;
            Dispatcher.BeginInvoke(new Action(() => DockFloat(win, target)));
        }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    private void HideDockTab(TabItem tab)
    {
        Window? floating = null;
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, tab)) continue;
            floating = kv.Key;
            break;
        }
        if (floating != null)
        {
            if (floating.Content is UIElement content)
            {
                floating.Content = null;
                tab.Content = content;
            }
            _floatTabs.Remove(floating);
            _closingDock = true;
            try { floating.Close(); }
            finally { _closingDock = false; }
            RefreshDockChrome();
            return;
        }
        UndockTab(tab);
        RefreshDockChrome();
    }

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

    private DockTarget? DockTargetUnderCursor()
    {
        if (!TryHostPoint(WorldViewPanel, out var local)) return null;
        double w = WorldViewPanel.ActualWidth;
        double h = WorldViewPanel.ActualHeight;
        if (w < 10 || h < 10) return null;
        const double slack = 28;
        if (local.X < -slack || local.Y < -slack || local.X > w + slack || local.Y > h + slack) return null;

        double leftW = ColDockLeft.ActualWidth + SplitColLeft.ActualWidth;
        double rightW = ColDockRight.ActualWidth + SplitColRight.ActualWidth;
        bool inCenter = local.X >= leftW && local.X <= w - rightW;
        double distL = local.X;
        double distR = w - local.X;
        double distT = local.Y;
        double distB = h - local.Y;
        double slimT = RegionOccupied("outertop") ? DockEdgeSlim : 32;
        double slimB = RegionOccupied("outerbottom") ? DockEdgeSlim : 32;
        double bandT = RegionOccupied("top") ? DockEdgeSlim : DockBarBand;
        double bandB = RegionOccupied("bottom") ? DockEdgeSlim : DockBarBand;
        double bandL = RegionOccupied("left") ? DockEdgeSlim : DockSideBand;
        double bandR = RegionOccupied("right") ? DockEdgeSlim : DockSideBand;

        if (distB <= slimB && distB <= distL && distB <= distR) return EdgeSlot("outerbottom");
        if (distT <= slimT && distT <= distL && distT <= distR) return EdgeSlot("outertop");

        if (TryGroup(local, out var edgeHit, out var tabs, out var grect) && tabs != null)
            return new DockTarget { Edge = edgeHit, Place = Zone(edgeHit, grect, local), Group = tabs };

        if (inCenter && distB <= bandB && distB <= distL && distB <= distR) return EdgeSlot("bottom");
        if (inCenter && distT <= bandT && distT <= distL && distT <= distR) return EdgeSlot("top");
        if (distL <= bandL && distL <= distR && distL <= distT && distL <= distB) return EdgeSlot("left");
        if (distR <= bandR && distR <= distT && distR <= distB) return EdgeSlot("right");
        return null;
    }

    private DockTarget EdgeSlot(string edge)
    {
        if (!RegionOccupied(edge)) return new DockTarget { Edge = edge, Place = "fill" };
        string place = edge switch
        {
            "top" or "outertop" => "below",
            "bottom" or "outerbottom" => "above",
            _ => "tab"
        };
        return new DockTarget { Edge = edge, Place = place };
    }

    private DockTarget ViewportEdge(string edge)
    {
        if (!RegionOccupied(edge)) return new DockTarget { Edge = edge, Place = "fill" };
        if (edge == "left" || edge == "right") return new DockTarget { Edge = edge, Place = "tab" };
        return new DockTarget { Edge = edge, Place = edge == "top" ? "below" : "above" };
    }

    private static string Zone(string edge, Rect group, Point p)
    {
        double x = group.Width < 1 ? 0.5 : (p.X - group.X) / group.Width;
        double y = group.Height < 1 ? 0.5 : (p.Y - group.Y) / group.Height;
        const double band = 0.26;
        if (edge == "left" || edge == "right")
        {
            if (y < band) return "above";
            if (y > 1 - band) return "below";
            return "tab";
        }
        double best = band;
        string place = "tab";
        void Take(double dist, string name)
        {
            if (dist < best) { best = dist; place = name; }
        }
        Take(y, "above");
        Take(1 - y, "below");
        Take(x, "left");
        Take(1 - x, "right");
        return place;
    }

    private bool TryGroup(Point local, out string edge, out TabControl? tabs, out Rect rect)
    {
        edge = "";
        tabs = null;
        rect = Rect.Empty;
        double bestArea = double.MaxValue;
        foreach (var name in DockEdges)
        {
            if (!_dockRoot.TryGetValue(name, out var root)) continue;
            foreach (var leaf in Enumerate(root))
            {
                if (leaf.Tabs.Items.Count == 0) continue;
                if (!TryPanelRect(leaf.Tabs, out var r) || !r.Contains(local)) continue;
                double area = r.Width * r.Height;
                if (area >= bestArea) continue;
                bestArea = area;
                edge = name;
                tabs = leaf.Tabs;
                rect = r;
            }
        }
        if (tabs != null) return true;
        double bestDist = 10;
        foreach (var name in DockEdges)
        {
            if (!_dockRoot.TryGetValue(name, out var root)) continue;
            if (!TryPanelRect(HostGrid(name), out var host) || !host.Contains(local)) continue;
            foreach (var leaf in Enumerate(root))
            {
                if (leaf.Tabs.Items.Count == 0) continue;
                if (!TryPanelRect(leaf.Tabs, out var r)) continue;
                double dist = DistToRect(r, local);
                if (dist >= bestDist) continue;
                bestDist = dist;
                edge = name;
                tabs = leaf.Tabs;
                rect = r;
            }
        }
        return tabs != null;
    }

    private static double DistToRect(Rect r, Point p)
    {
        double dx = p.X < r.Left ? r.Left - p.X : p.X > r.Right ? p.X - r.Right : 0;
        double dy = p.Y < r.Top ? r.Top - p.Y : p.Y > r.Bottom ? p.Y - r.Bottom : 0;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private bool TryPanelRect(FrameworkElement el, out Rect rect)
    {
        rect = Rect.Empty;
        try
        {
            if (el == null || !el.IsVisible || el.ActualWidth < 2 || el.ActualHeight < 2) return false;
            if (PresentationSource.FromVisual(el) == null) return false;
            var origin = el.TranslatePoint(new Point(0, 0), WorldViewPanel);
            rect = new Rect(origin, new Size(el.ActualWidth, el.ActualHeight));
            return true;
        }
        catch { return false; }
    }

    private void HideDockPreview()
    {
        try { DockPreview.Visibility = Visibility.Collapsed; } catch { }
        try { _dockPreviewWin?.Hide(); } catch { }
    }

    private void PrepareDockPreview()
    {
        try
        {
            var win = EnsureDockPreviewWin();
            ParkDockPreview(win);
            if (!win.IsVisible) win.Show();
        }
        catch { }
    }

    private static void ParkDockPreview(Window win)
    {
        win.Left = -20000;
        win.Top = -20000;
        win.Width = 8;
        win.Height = 8;
    }

    private void ShowDockPreview(DockTarget? target)
    {
        var win = _dockPreviewWin;
        if (win == null) return;
        if (target == null || !TryPreviewRect(target, out var r))
        {
            try { ParkDockPreview(win); } catch { }
            return;
        }
        try
        {
            DockPreview.Visibility = Visibility.Collapsed;
            var tl = DipFromScreen(WorldViewPanel.PointToScreen(new Point(r.X, r.Y)));
            var br = DipFromScreen(WorldViewPanel.PointToScreen(new Point(r.Right, r.Bottom)));
            win.Left = tl.X;
            win.Top = tl.Y;
            win.Width = Math.Max(8, br.X - tl.X);
            win.Height = Math.Max(8, br.Y - tl.Y);
        }
        catch { try { ParkDockPreview(win); } catch { } }
    }

    private Window EnsureDockPreviewWin()
    {
        if (_dockPreviewWin != null) return _dockPreviewWin;
        var win = new Window
        {
            Owner = this,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            ShowActivated = false,
            ResizeMode = ResizeMode.NoResize,
            Topmost = true,
            Focusable = false,
            IsHitTestVisible = false,
            Content = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xC5, 0x6A, 0x22)),
                BorderThickness = new Thickness(3),
                Background = new SolidColorBrush(Color.FromArgb(0x66, 0xC5, 0x6A, 0x22)),
                IsHitTestVisible = false
            }
        };
        win.SourceInitialized += (_, _) => MakeClickThrough(win);
        _dockPreviewWin = win;
        return win;
    }

    private static void MakeClickThrough(Window win)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
        if (hwnd == IntPtr.Zero) return;
        const int GWL_EXSTYLE = -20;
        const long WS_EX_TRANSPARENT = 0x20;
        const long WS_EX_NOACTIVATE = 0x08000000;
        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE));
    }

    private Point DipFromScreen(Point screenPx)
    {
        var src = PresentationSource.FromVisual(this);
        if (src?.CompositionTarget == null) return screenPx;
        return src.CompositionTarget.TransformFromDevice.Transform(screenPx);
    }

    private bool TryPreviewRect(DockTarget target, out Rect rect)
    {
        rect = Rect.Empty;
        double w = WorldViewPanel.ActualWidth;
        double h = WorldViewPanel.ActualHeight;
        if (w < 10 || h < 10) return false;
        if (target.Group != null && TryPanelRect(target.Group, out var group))
        {
            rect = target.Place switch
            {
                "above" => new Rect(group.X, group.Y, group.Width, Math.Max(28, group.Height * 0.5)),
                "below" => new Rect(group.X, group.Y + group.Height * 0.5, group.Width, Math.Max(28, group.Height * 0.5)),
                "left" => new Rect(group.X, group.Y, Math.Max(28, group.Width * 0.5), group.Height),
                "right" => new Rect(group.X + group.Width * 0.5, group.Y, Math.Max(28, group.Width * 0.5), group.Height),
                _ => Inset(group, 8)
            };
            return Clamp(ref rect, w, h);
        }
        if ((target.Place == "above" || target.Place == "below" || target.Place == "left" || target.Place == "right")
            && TryPanelRect(HostGrid(target.Edge), out var host) && host.Width > 20 && host.Height > 20)
        {
            double bandH = Math.Max(36, host.Height * 0.45);
            double bandW = Math.Max(36, host.Width * 0.45);
            rect = target.Place switch
            {
                "above" => new Rect(host.X, host.Y, host.Width, bandH),
                "below" => new Rect(host.X, host.Bottom - bandH, host.Width, bandH),
                "left" => new Rect(host.X, host.Y, bandW, host.Height),
                _ => new Rect(host.Right - bandW, host.Y, bandW, host.Height)
            };
            return Clamp(ref rect, w, h);
        }
        if (RegionOccupied(target.Edge))
        {
            var leaf = FirstOccupied(target.Edge);
            if (leaf != null && TryPanelRect(leaf.Tabs, out var taken))
            {
                rect = Inset(taken, 8);
                return Clamp(ref rect, w, h);
            }
        }
        rect = EmptyStrip(target.Edge, w, h);
        return Clamp(ref rect, w, h);
    }

    private Rect EmptyStrip(string edge, double w, double h)
    {
        double topOut = RowDockOuterTop.ActualHeight + SplitRowOuterTop.ActualHeight;
        double botOut = RowDockOuterBottom.ActualHeight + SplitRowOuterBottom.ActualHeight;
        double leftW = ColDockLeft.ActualWidth + SplitColLeft.ActualWidth;
        double rightW = ColDockRight.ActualWidth + SplitColRight.ActualWidth;
        double midY = topOut;
        double midH = Math.Max(8, h - topOut - botOut);
        double centerW = Math.Max(8, w - leftW - rightW);
        return edge switch
        {
            "left" => new Rect(0, midY, Math.Min(DockSideBand, w), midH),
            "right" => new Rect(Math.Max(0, w - DockSideBand), midY, Math.Min(DockSideBand, w), midH),
            "outertop" => new Rect(0, 0, w, Math.Min(DockBarBand, h)),
            "outerbottom" => new Rect(0, Math.Max(0, h - DockBarBand), w, Math.Min(DockBarBand, h)),
            "top" => new Rect(leftW, midY, centerW, Math.Min(DockBarBand, midH)),
            _ => new Rect(leftW, Math.Max(0, h - botOut - DockBarBand), centerW, Math.Min(DockBarBand, midH))
        };
    }

    private static Rect Inset(Rect r, double m)
    {
        if (r.Width < m * 3 || r.Height < m * 3) return r;
        return new Rect(r.X + m, r.Y + m, r.Width - m * 2, r.Height - m * 2);
    }

    private static bool Clamp(ref Rect r, double w, double h)
    {
        r = Rect.Intersect(r, new Rect(0, 0, w, h));
        return !r.IsEmpty && r.Width >= 4 && r.Height >= 4;
    }

    private void SaveSector_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string? rowKey = SectorDataList.SelectedItem is EyeRow row ? row.Key : null;
            var sources = SectorSaveService.Sources(MeshViewport.CurrentScene, MeshViewport.SelectedIndices(), rowKey, Log);
            if (sources.Count == 0)
            {
                if (SectorSaveService.HasLooseInsert(MeshViewport.CurrentScene))
                    Log("Save sector: the new mesh is not in a sector yet. Right-click it, Assign to sector, then the green plus.");
                else
                    Log("Save sector: nothing moved, and no .node or .lrentdat is selected.");
                return;
            }
            if (sources.Count != 1 && SectorSaveService.HasLooseInsert(MeshViewport.CurrentScene))
                Log("Save sector: a new mesh stays in the editor until a single .node or .lrentdat is saved. Select that sector in Sector Data.");
            sources.Sort((a, b) => SectorSaveService.Rank(a).CompareTo(SectorSaveService.Rank(b)));
            var roots = _resolver.Roots;
            bool only = sources.Count == 1;
            var sceneNow = MeshViewport.CurrentScene;
            var selectedNow = MeshViewport.SelectedIndices();
            string projectDir = _projectDir ?? "";
            var rest = new System.Collections.Generic.List<string>();
            int pubOk = 0, pubMiss = 0, pubFail = 0;
            for (int p = 0; p < sources.Count; p++)
            {
                if (!SectorSaveService.TrySaveInProject(sources[p], projectDir, sceneNow, selectedNow, only, roots, Log, out int report))
                {
                    rest.Add(sources[p]);
                    continue;
                }
                if (report < 0) pubFail++;
                else { pubOk++; pubMiss += report; }
            }
            if (rest.Count == 0)
            {
                if (pubFail == 0 && pubMiss == 0 && pubOk > 0)
                    MessageBox.Show(this, "All files saved successfully.", "Save world", MessageBoxButton.OK, MessageBoxImage.Information);
                else if (pubFail == 0 && pubOk > 0)
                    MessageBox.Show(this, "Files were written, but not every object landed in a sector. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                else if (pubOk + pubFail > 0)
                    MessageBox.Show(this, "Not every file was saved. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            sources = rest;
            if (_saveOverwrite)
            {
                BeginSaveChosenFolder(sources, only);
                return;
            }
            string? batchDir = null;
            for (int i = 0; i < sources.Count; i++)
            {
                string source = sources[i];
                string ext = System.IO.Path.GetExtension(source).ToLowerInvariant();
                string kind = ext == ".node" ? "static .node" : ext == ".lrent" ? "dynamic .lrent" : "dynamic .lrentdat";
                string startDir = !string.IsNullOrEmpty(batchDir) ? batchDir! : (System.IO.Path.GetDirectoryName(source) ?? "");
                if (string.IsNullOrEmpty(batchDir) && _saveDataFolder.Length > 0)
                {
                    string? hinted = SectorSaveService.DestInFolder(source, _saveDataFolder, roots);
                    string? hintedDir = string.IsNullOrEmpty(hinted) ? null : System.IO.Path.GetDirectoryName(hinted);
                    if (!string.IsNullOrEmpty(hintedDir)) startDir = hintedDir;
                }
                var dlg = new SaveFileDialog
                {
                    Title = sources.Count == 1 ? "Save " + kind : "Save " + kind + " (" + (i + 1) + " of " + sources.Count + ")",
                    FileName = System.IO.Path.GetFileName(source),
                    InitialDirectory = startDir,
                    DefaultExt = ext.TrimStart('.'),
                    AddExtension = true,
                    OverwritePrompt = true,
                    Filter = ext == ".node"
                        ? "Static sector (*.node)|*.node|All files (*.*)|*.*"
                        : ext == ".lrent"
                            ? "Dynamic sector (*.lrent)|*.lrent|All files (*.*)|*.*"
                            : "Dynamic sector (*.lrentdat)|*.lrentdat|All files (*.*)|*.*"
                };
                if (dlg.ShowDialog(this) != true)
                {
                    Log("Save sector skipped: " + System.IO.Path.GetFileName(source));
                    continue;
                }
                string dest = dlg.FileName ?? "";
                if (!System.IO.Path.IsPathRooted(dest) && startDir.Length > 0)
                    dest = System.IO.Path.Combine(startDir, dest);
                var choice = SectorSaveService.Accept(source, dest, roots);
                if (!choice.Ok)
                {
                    if (choice.Log.Length > 0) Log(choice.Log);
                    if (choice.Dialog != null)
                        MessageBox.Show(this, choice.Dialog, "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                    continue;
                }
                string? dir = System.IO.Path.GetDirectoryName(choice.FullDest);
                if (!string.IsNullOrEmpty(dir)) batchDir = dir;
                SectorSaveService.Write(source, choice.FullDest, roots, MeshViewport.CurrentScene, MeshViewport.SelectedIndices(), only, Log);
            }
        }
        catch (Exception ex) { Log("Save sector error: " + ex.Message); }
    }

    private async void BeginSaveChosenFolder(System.Collections.Generic.List<string> sources, bool includeLoose)
    {
        if (_saveBusy) return;
        _saveBusy = true;
        try
        {
            if (string.IsNullOrWhiteSpace(_saveDataFolder) || !System.IO.Directory.Exists(_saveDataFolder))
            {
                MessageBox.Show(this, "Choose a folder in Settings → Set game Data folder first.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Log("Save sector: looking up exact names in " + _saveDataFolder);
            var cursor = System.Windows.Input.Mouse.OverrideCursor;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>> index;
            try
            {
                string root = _saveDataFolder;
                index = await System.Threading.Tasks.Task.Run(() => SectorSaveService.IndexLeaves(root));
            }
            finally { System.Windows.Input.Mouse.OverrideCursor = cursor; }
            var win = new SavePlaceWindow(_saveDataFolder, sources, index) { Owner = this };
            if (win.ShowDialog() != true || win.Chosen == null)
            {
                Log("Save sector skipped.");
                return;
            }
            int ok = 0, missed = 0;
            var scene = MeshViewport.CurrentScene;
            var selected = MeshViewport.SelectedIndices();
            var roots = _resolver.Roots;
            for (int i = 0; i < sources.Count; i++)
            {
                string source = sources[i];
                string dest = win.Chosen[i] ?? "";
                if (dest.Length == 0)
                {
                    Log("Save sector: " + System.IO.Path.GetFileName(source) + " has no folder.");
                    continue;
                }
                Log("Save sector: " + System.IO.Path.GetFileName(source) + " → " + dest);
                try
                {
                    string? dir = System.IO.Path.GetDirectoryName(dest);
                    if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
                }
                catch (Exception ex)
                {
                    Log("Save sector: cannot create " + dest + ". " + ex.Message);
                    continue;
                }
                int report = SectorSaveService.Write(source, dest, roots, scene, selected, includeLoose, Log, replaceChosen: true);
                if (report < 0) continue;
                ok++;
                missed += report;
            }
            if (ok == sources.Count && missed == 0)
                MessageBox.Show(this, "All files saved successfully.", "Save world", MessageBoxButton.OK, MessageBoxImage.Information);
            else if (ok == sources.Count)
                MessageBox.Show(this, "Files were written, but not every object landed in a sector. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
            else
                MessageBox.Show(this, "Not every file was saved. See the log.", "Save world", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex) { Log("Save sector error: " + ex.Message); }
        finally { _saveBusy = false; }
    }

}
