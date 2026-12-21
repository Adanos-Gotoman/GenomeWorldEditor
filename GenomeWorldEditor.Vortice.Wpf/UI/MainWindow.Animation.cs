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
    private XmotData? _currentMotion;
    private float _animTime;
    private float _animSpeed = 1f;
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
                _animItemIndex = _activeTab == "anim" ? (sc != null && sc.Items.Count > 0 ? 0 : -1) : (sc?.SelectedIndex ?? -1);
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
}
