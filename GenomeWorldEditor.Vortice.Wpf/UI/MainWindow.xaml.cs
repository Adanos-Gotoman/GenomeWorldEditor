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

    private bool initialized;
    private readonly PakStore _paks = new();
    private readonly WpfResourceResolver _resolver = new();
    private AssetImportService? _assetImport;
    private AssetImportService AssetImport => _assetImport ??= new AssetImportService(_resolver, _paks, Log);
    private WorldImportService? _worldImport;
    private WorldImportService WorldImport => _worldImport ??= new WorldImportService(_resolver, _paks, Log);

    private readonly BrowserThumbnails _thumbnails;

    public MainWindow()
    {
        _thumbnails = new BrowserThumbnails(_resolver, message =>
        {
            if (DataList.Items.Count < 60) Log(message);
        });
        InitializeComponent();
        SceneMeshesList.ItemsSource = CurrentTabState.SceneRows;
        SectorMap.CellChosen += SectorMap_CellChosen;
        try { System.IO.File.WriteAllText(_logFile, ""); } catch { }
        Log($"GWE started. Log file: {_logFile}");
        LoadSettings();
        ApplyUiChrome();
        InitDockRoots();
        if (_savedDocks.Count > 0 || _savedLayouts.Count > 0) ApplySavedDocks();
        RefreshDockChrome(save: false);
        Closing += (_, _) => { if (!_dockApplying) SaveSettings(); };
        InitializeGizmoIcons();
        try { if (_resolver.Roots.Count > 0) DataBrowserRefresh_Click(this, new RoutedEventArgs()); } catch { }
        try { RebuildSectorTree(); } catch { }
        _camera = _demoWorld.Camera;
        _rendererWorld = _demoWorld.CreateRenderer(waitForVBlank: false);
        _rendererAnim = _demoAnim.CreateRenderer(waitForVBlank: false);
        _rendererViewer = _demoViewer.CreateRenderer(waitForVBlank: false);
        MeshViewport.ActiveContext = _demoWorld.Context;
        frameTimer.Tick += RenderFrame;
        RegisterInputHandlers();
        InitializeViewportMenu();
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
        _previewLoad?.Cancel();
        _previewLoad?.Dispose();
        _previewLoad = null;
        _dataLoadGen++;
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

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
