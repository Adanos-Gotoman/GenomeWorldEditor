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
    private System.Numerics.Matrix4x4 _dragStartTransform = System.Numerics.Matrix4x4.Identity;
    private System.Numerics.Vector3 _dragStartCenter;
    private int _dragItemIndex = -1;
    private bool _dragChanged = false;

    private LoadedScene.Item[]? _dragGroup;
    private System.Numerics.Matrix4x4[]? _dragBeforeM;
    private System.Numerics.Vector3[]? _dragBeforeC;
    private LoadedScene.Item[]? _partFollow;
    private System.Numerics.Matrix4x4[]? _partBeforeM;
    private System.Numerics.Vector3[]? _partBeforeC;
    private bool _partLogged;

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
        var born = new System.Collections.Generic.List<LoadedScene.Item>();
        var bornIndex = new System.Collections.Generic.List<int>();
        CarryNpcRoots(_dragGroup, extra, extraM, extraC, born, bornIndex);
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
            AfterC = afterAllC,
            Born = born.Count == 0 ? null : born.ToArray(),
            BornIndex = bornIndex.Count == 0 ? null : bornIndex.ToArray()
        });
        _redo.Clear();
        RefreshTransformState();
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

    private void InitializeGizmoIcons()
    {
        try { BtnGizmo.Content = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Move), Width=22, Height=22 }; } catch { }
        try { BtnGizmoMove.Content = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Move), Width=22, Height=22 }; } catch { }
        try { BtnGizmoRot.Content  = new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Rotate), Width=22, Height=22 }; } catch { }
        try { BtnGizmoScale.Content= new System.Windows.Controls.Image { Source = MakeAxisIcon(MeshViewport.GizmoModeKind.Scale), Width=22, Height=22 }; } catch { }
        try { BtnGizmoResetTransform.Content = new System.Windows.Controls.Image { Source = MakeCrossIcon(), Width=18, Height=18 }; } catch { }
    }
}
