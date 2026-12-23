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
    private void RenderFrame(object? sender, EventArgs e)
    {
        if (_activeTab == "entity") return;
        var tickPerf = System.Diagnostics.Stopwatch.StartNew();
        long renderMs = 0;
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
                var framePerf = System.Diagnostics.Stopwatch.StartNew();
                if (_activeTab == "anim") _rendererAnim.OnRender();
                else if (_activeTab == "viewer") _rendererViewer.OnRender();
                else _rendererWorld.OnRender();
                renderMs = framePerf.ElapsedMilliseconds;
                if (renderMs >= 20)
                    Log("[PERF] Frame ms=" + renderMs + " tab=" + _activeTab);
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
        long tickMs = tickPerf.ElapsedMilliseconds;
        if (tickMs - renderMs >= 8)
            Log("[PERF] Tick ms=" + tickMs + " render=" + renderMs + " tab=" + _activeTab);
    }

    private int _statVerts, _statTris, _statItems = -1;
    private LoadedScene? _statScene;
    private readonly Dictionary<LoadedScene.Item, (int verts, int tris)> _statCache = new();

    private static (int verts, int tris) MeshStat(LoadedScene.Item item)
    {
        int verts = 0, tris = 0;
        var mesh = item.Mesh;
        if (mesh?.SubMeshes != null)
        {
            foreach (var sm in mesh.SubMeshes)
            {
                verts += sm.Vertices?.Length ?? 0;
                tris += (sm.Indices?.Length ?? 0) / 3;
            }
        }
        return (verts, tris);
    }

    private bool ViewportStatsLive()
    {
        var sc = MeshViewport.CurrentScene;
        return sc != null && ReferenceEquals(sc, _statScene) && _statItems >= 0;
    }

    private void NoteViewportStatAdded(LoadedScene.Item item)
    {
        if (item == null || !ViewportStatsLive() || _statCache.ContainsKey(item)) return;
        var cached = MeshStat(item);
        _statCache[item] = cached;
        _statVerts += cached.verts;
        _statTris += cached.tris;
        _statItems++;
    }

    private void NoteViewportStatRemoved(LoadedScene.Item item)
    {
        if (item == null || !ViewportStatsLive()) return;
        if (!_statCache.TryGetValue(item, out var cached)) return;
        _statCache.Remove(item);
        _statVerts -= cached.verts;
        _statTris -= cached.tris;
        if (_statItems > 0) _statItems--;
    }

    private void UpdateViewportStats()
    {
        try
        {
            var sc = MeshViewport.CurrentScene;
            int count = sc?.Items.Count ?? 0;
            // Insert, delete, and Undo already move the totals. Walk the scene only when the scene itself changes,
            // or when the count no longer matches because some other path added or removed items.
            if (!ReferenceEquals(sc, _statScene) || count != _statItems)
            {
                if (!ReferenceEquals(sc, _statScene)) _statCache.Clear();
                _statScene = sc;
                _statItems = count;
                _statVerts = 0;
                _statTris = 0;
                if (sc != null)
                {
                    var statPerf = System.Diagnostics.Stopwatch.StartNew();
                    foreach (var it in sc.Items)
                    {
                        if (it == null) continue;
                        if (!_statCache.TryGetValue(it, out var cached))
                        {
                            cached = MeshStat(it);
                            _statCache[it] = cached;
                        }
                        _statVerts += cached.verts;
                        _statTris += cached.tris;
                    }
                    if (statPerf.ElapsedMilliseconds >= 1)
                        Log("[PERF] ViewportStats items=" + sc.Items.Count + " ms=" + statPerf.ElapsedMilliseconds);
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
}
