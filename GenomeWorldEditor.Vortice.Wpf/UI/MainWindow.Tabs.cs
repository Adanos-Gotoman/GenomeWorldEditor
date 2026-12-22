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
        bool syncing = _syncingListSelection;
        _syncingListSelection = true;
        try { SceneMeshesList.ItemsSource = s.SceneRows; }
        finally { _syncingListSelection = syncing; }
        _camera.Target = s.CamTarget; _camera.Distance = s.CamDistance; _camera.Yaw = s.CamYaw; _camera.Pitch = s.CamPitch;
        _currentMotion = s.Motion; _animTime = s.AnimTime; _animPlaying = s.AnimPlaying; _animLastTick = s.AnimLastTick;
        _animBaseTransform = s.AnimBaseTransform; _animItemIndex = s.AnimItemIndex;
        _currentActor = s.Actor; _actorSkin = s.ActorSkin; _restGlobals = s.RestGlobals; _invBind = s.InvBind; _bindPoseVerts = s.BindPoseVerts; _submeshVertToOrg = s.SubmeshVertToOrg;
        try { if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = _actorSkin != null; } catch { }
        SetAnimTransportVisible(_currentMotion != null);
        RefreshScenePanels();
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
                if (_activeTab == "world" && !_doorEdit) _worldGizmoWanted = BtnGizmo.IsChecked == true;
                if (_activeTab != "entity") SaveCurrentTabState();
                _activeTab = tab;
                _camera = ActiveCamera;
                MeshViewport.ActiveContext = ActiveContext;
                if (tab == "world" || tab == "anim" || tab == "viewer")
                {
                    LoadTabState(CurrentTabState);
                }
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
            StyleTab(TabEntityBtn, tab=="entity");
            EntityPanel.Visibility = tab == "entity" ? Visibility.Visible : Visibility.Collapsed;
            StyleTab(TabWorldBtn, tab=="world");
            StyleTab(TabAnimBtn, tab=="anim");
            StyleTab(TabViewerBtn, tab=="viewer");
            StyleTab(TabScriptsBtn, tab=="scripts");
            StyleTab(TabPakBtn, tab=="pak");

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
            if (tab == "viewer") EnsureViewerBrowser();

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
}
