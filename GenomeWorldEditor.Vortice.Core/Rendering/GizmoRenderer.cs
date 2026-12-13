using System.Numerics;
using System.Collections.Generic;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using Vortice.Direct3D;
using Vortice.Direct3D11;

namespace GenomeWorldEditor.Dx11.Rendering;

internal sealed class GizmoRenderer : ISceneLayer
{
    private const string Cmd = "drawGizmo";
    internal static SceneLayer Registration { get; } = new([new DrawCommand(Cmd, "Draw gizmo")], d => new GizmoRenderer(d));

    private readonly ID3D11Device1 _device;
    private readonly ShaderPipeline _pipeline = null!;
    private readonly MatrixBuffer _transform = null!;
    private readonly ID3D11DepthStencilState? _noDepth;
    private ID3D11Buffer? _lineVb;
    private uint _lineCount;
    private ID3D11Buffer? _triVb;
    private uint _triCount;

    public GizmoRenderer(ID3D11Device1 device)
    {
        _device = device;
        try
        {
            _pipeline = ShaderPipeline.Create(device, "PositionColor.hlsl", VertexPositionColor.InputElements);
            _transform = new MatrixBuffer(device);
            _noDepth = device.CreateDepthStencilState(new DepthStencilDescription { DepthEnable = false, DepthWriteMask = DepthWriteMask.Zero });
        }
        catch { Dispose(); throw; }
    }

    public void Draw(in SceneFrame frame, ISceneVisibility visibility)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return;

        bool drawGizmo = visibility.IsVisible(Cmd) && MeshViewport.ShowGizmo && scene.SelectedIndex >= 0 && scene.SelectedIndex < scene.Items.Count
            && MeshViewport.CategoryVisible(scene.Items[scene.SelectedIndex]);
        bool drawBBox = MeshViewport.ShowBBox && scene.Items.Count > 0;
        if (!drawGizmo && !drawBBox) return;

        var lines = new List<VertexPositionColor>(256);
        var tris = new List<VertexPositionColor>(1024);

        if (drawBBox)
        {
            var col = new Vortice.Mathematics.Color4(1f, 1f, 0.2f, 1f);
            var selCol = new Vortice.Mathematics.Color4(1f, 0.5f, 0.1f, 1f);
            int sel = scene.SelectedIndex;
            bool onlySelected = sel >= 0 && sel < scene.Items.Count;
            if (onlySelected)
            {
                var it = scene.Items[sel];
                if (!it.Hidden && !it.ViewportOnly && MeshViewport.CategoryVisible(it)) AddBox(lines, it, selCol);
            }
            else
            {
                int max = scene.Items.Count;
                for (int i = 0; i < max; i++)
                {
                    var it = scene.Items[i];
                    if (it.Hidden || it.ViewportOnly || !MeshViewport.CategoryVisible(it)) continue;
                    if (!SceneCulling.IsVisible(it, frame.Camera)) continue;
                    AddBox(lines, it, col);
                }
            }
        }

        if (drawGizmo)
        {
            var it = scene.Items[scene.SelectedIndex];
            Vector3 c = LoadedMeshRenderer.ItemCenter(it);
            float len = LoadedMeshRenderer.GizmoLength(frame.Camera, c);
            float shaftR = Math.Max(0.01f, len * 0.03f);
            float headLen = len * 0.25f;
            float headR = len * 0.08f;
            var colX = new Vortice.Mathematics.Color4(0.9f,0.2f,0.2f,1);
            var colY = new Vortice.Mathematics.Color4(0.2f,0.9f,0.2f,1);
            var colZ = new Vortice.Mathematics.Color4(0.2f,0.4f,1f,1);
            var colA = new Vortice.Mathematics.Color4(1f,1f,0.2f,1); // active highlight
            int active = MeshViewport.ActiveGizmoAxis;
            var dirs = new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };
            var cols = new[] { active==0?colA:colX, active==1?colA:colY, active==2?colA:colZ };

            if (MeshViewport.GizmoMode == MeshViewport.GizmoModeKind.Rotate)
            {
                // rotation rings (thick)
                AddRing(tris, c, dirs[0], len, cols[0], 48);
                AddRing(tris, c, dirs[1], len, cols[1], 48);
                AddRing(tris, c, dirs[2], len, cols[2], 48);
            }
            else
            {
                for (int i=0;i<3;i++)
                {
                    if (MeshViewport.GizmoMode == MeshViewport.GizmoModeKind.Scale)
                        AddScaleAxis(tris, c, dirs[i], len, shaftR, headR, cols[i]);
                    else
                        AddArrow(tris, c, dirs[i], len, shaftR, headLen, headR, cols[i]);
                }
            }
        }

        _pipeline.Bind(frame.Context);
        Matrix4x4 relVp = frame.Camera.RelativeViewProjection(frame.Aspect, out Vector3 eye);
        _transform.Write(frame.Context, Matrix4x4.CreateTranslation(-eye) * relVp);
        frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
        frame.Context.OMGetDepthStencilState(out var oldDepth, out var oldStencil);
        frame.Context.OMSetDepthStencilState(_noDepth, 0);
        var oldBlend = frame.Context.OMGetBlendState(out var oldBlendFactor, out var oldSampleMask);
        var blendDesc = new Vortice.Direct3D11.BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        blendDesc.RenderTarget[0] = new Vortice.Direct3D11.RenderTargetBlendDescription
        {
            BlendEnable = true,
            SourceBlend = Vortice.Direct3D11.Blend.SourceAlpha,
            DestinationBlend = Vortice.Direct3D11.Blend.InverseSourceAlpha,
            BlendOperation = Vortice.Direct3D11.BlendOperation.Add,
            SourceBlendAlpha = Vortice.Direct3D11.Blend.One,
            DestinationBlendAlpha = Vortice.Direct3D11.Blend.InverseSourceAlpha,
            BlendOperationAlpha = Vortice.Direct3D11.BlendOperation.Add,
            RenderTargetWriteMask = Vortice.Direct3D11.ColorWriteEnable.All
        };
        using var blendState = _device.CreateBlendState(blendDesc);
        frame.Context.OMSetBlendState(blendState, new Vortice.Mathematics.Color4(0,0,0,0), 0xffffffff);

        if (lines.Count > 0)
        {
            _lineVb?.Dispose();
            _lineVb = _device.CreateBuffer(lines.ToArray(), BindFlags.VertexBuffer);
            _lineCount = (uint)lines.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            frame.Context.IASetVertexBuffer(0, _lineVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_lineCount, 0);
        }

        if (tris.Count > 0)
        {
            _triVb?.Dispose();
            _triVb = _device.CreateBuffer(tris.ToArray(), BindFlags.VertexBuffer);
            _triCount = (uint)tris.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            frame.Context.IASetVertexBuffer(0, _triVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_triCount, 0);
        }
        frame.Context.OMSetBlendState(oldBlend, oldBlendFactor, oldSampleMask);
        oldBlend?.Dispose();
        frame.Context.OMSetDepthStencilState(oldDepth, oldStencil);
        oldDepth?.Dispose();
    }

    private static void AddArrow(List<VertexPositionColor> tris, Vector3 origin, Vector3 axis, float length, float shaftR, float headLen, float headR, Vortice.Mathematics.Color4 col)
    {
        Vector3 tip = origin + axis * length;
        Vector3 basePos = origin + axis * Math.Max(0.01f, length - headLen);
        GetBasis(axis, out var u, out var v);
        AddCylinder(tris, origin, basePos, shaftR, u, v, col, 8);
        AddCone(tris, basePos, tip, headR, u, v, col, 12);
    }

    private static void GetBasis(Vector3 axis, out Vector3 u, out Vector3 v)
    {
        Vector3 t = MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        u = Vector3.Normalize(Vector3.Cross(axis, t));
        v = Vector3.Normalize(Vector3.Cross(axis, u));
    }

    private static void AddCylinder(List<VertexPositionColor> tris, Vector3 a, Vector3 b, float r, Vector3 u, Vector3 v, Vortice.Mathematics.Color4 col, int seg)
    {
        for (int i = 0; i < seg; i++)
        {
            float a0 = (i / (float)seg) * MathF.PI * 2f;
            float a1 = ((i + 1) / (float)seg) * MathF.PI * 2f;
            Vector3 p0 = u * MathF.Cos(a0) * r + v * MathF.Sin(a0) * r;
            Vector3 p1 = u * MathF.Cos(a1) * r + v * MathF.Sin(a1) * r;
            Vector3 a0p = a + p0; Vector3 a1p = a + p1;
            Vector3 b0p = b + p0; Vector3 b1p = b + p1;
            tris.Add(new(a0p, col)); tris.Add(new(b0p, col)); tris.Add(new(b1p, col));
            tris.Add(new(a0p, col)); tris.Add(new(b1p, col)); tris.Add(new(a1p, col));
        }
    }

    private static void AddCone(List<VertexPositionColor> tris, Vector3 basePos, Vector3 tip, float r, Vector3 u, Vector3 v, Vortice.Mathematics.Color4 col, int seg)
    {
        for (int i = 0; i < seg; i++)
        {
            float a0 = (i / (float)seg) * MathF.PI * 2f;
            float a1 = ((i + 1) / (float)seg) * MathF.PI * 2f;
            Vector3 p0 = basePos + u * MathF.Cos(a0) * r + v * MathF.Sin(a0) * r;
            Vector3 p1 = basePos + u * MathF.Cos(a1) * r + v * MathF.Sin(a1) * r;
            tris.Add(new(p0, col)); tris.Add(new(tip, col)); tris.Add(new(p1, col));
            tris.Add(new(p1, col)); tris.Add(new(basePos, col)); tris.Add(new(p0, col));
        }
    }

    private static void AddScaleAxis(List<VertexPositionColor> tris, Vector3 origin, Vector3 axis, float length, float shaftR, float cubeR, Vortice.Mathematics.Color4 col)
    {
        Vector3 end = origin + axis * length;
        GetBasis(axis, out var u, out var v);
        AddCylinder(tris, origin, end, shaftR, u, v, col, 8);
        AddCube(tris, end, cubeR * 1.2f, col);
    }

    private static void AddCube(List<VertexPositionColor> tris, Vector3 c, float s, Vortice.Mathematics.Color4 col)
    {
        Vector3 min = c - new Vector3(s);
        Vector3 max = c + new Vector3(s);
        Vector3 p000 = new(min.X,min.Y,min.Z); Vector3 p100 = new(max.X,min.Y,min.Z);
        Vector3 p110 = new(max.X,max.Y,min.Z); Vector3 p010 = new(min.X,max.Y,min.Z);
        Vector3 p001 = new(min.X,min.Y,max.Z); Vector3 p101 = new(max.X,min.Y,max.Z);
        Vector3 p111 = new(max.X,max.Y,max.Z); Vector3 p011 = new(min.X,max.Y,max.Z);
        void Q(Vector3 a, Vector3 b, Vector3 d, Vector3 e2) { tris.Add(new(a,col)); tris.Add(new(b,col)); tris.Add(new(d,col)); tris.Add(new(a,col)); tris.Add(new(d,col)); tris.Add(new(e2,col)); }
        Q(p000,p100,p110,p010);
        Q(p101,p001,p011,p111);
        Q(p001,p101,p100,p000);
        Q(p010,p110,p111,p011);
        Q(p000,p010,p011,p001);
        Q(p100,p101,p111,p110);
    }

    private static void AddRing(List<VertexPositionColor> tris, Vector3 center, Vector3 axis, float radius, Vortice.Mathematics.Color4 col, int seg)
    {
        GetBasis(axis, out var u, out var v);
        bool isZ = MathF.Abs(axis.Z) > 0.9f;
        bool isX = MathF.Abs(axis.X) > 0.9f;
        if (isZ) { u = -Vector3.UnitX; v = -Vector3.UnitY; } // Z: opposite diagonal
        else if (Vector3.Dot(v, Vector3.UnitZ) < 0) { v = -v; u = -u; }
        if (isX) { u = -u; } // mirror X vertically (keep logic)
        int halfSeg = Math.Max(8, seg / 2);
        float tubeR = Math.Max(0.01f, radius * 0.03f);
        var fill = new Vortice.Mathematics.Color4(0.75f, 0.75f, 0.75f, 0.15f);
        // Quarter arc, turned 180 degrees from the original upper side. Hit testing uses the same angle.
        float angleStart = MeshViewport.RotateRingAngle;
        float angleEnd = angleStart + MathF.PI * 0.5f;
        int arcSeg = Math.Max(6, halfSeg / 2);
        for (int i = 0; i < arcSeg; i++)
        {
            float a0 = angleStart + (i / (float)arcSeg) * (angleEnd - angleStart);
            float a1 = angleStart + ((i + 1) / (float)arcSeg) * (angleEnd - angleStart);
            Vector3 p0 = center + (u * MathF.Cos(a0) + v * MathF.Sin(a0)) * radius;
            Vector3 p1 = center + (u * MathF.Cos(a1) + v * MathF.Sin(a1)) * radius;
            tris.Add(new VertexPositionColor(center, fill));
            tris.Add(new VertexPositionColor(p0, fill));
            tris.Add(new VertexPositionColor(p1, fill));
            tris.Add(new VertexPositionColor(center, fill));
            tris.Add(new VertexPositionColor(p1, fill));
            tris.Add(new VertexPositionColor(p0, fill));

            Vector3 dir = Vector3.Normalize(p1 - p0);
            GetBasis(dir, out var tu, out var tv);
            AddCylinder(tris, p0, p1, tubeR, tu, tv, col, 6);
        }
        // close arc
        Vector3 d0 = center + (u * MathF.Cos(angleStart) + v * MathF.Sin(angleStart)) * radius;
        Vector3 d1 = center + (u * MathF.Cos(angleEnd) + v * MathF.Sin(angleEnd)) * radius;
        GetBasis(Vector3.Normalize(d0 - center), out var du, out var dv);
        AddCylinder(tris, center, d0, tubeR * 0.7f, du, dv, col, 6);
        GetBasis(Vector3.Normalize(d1 - center), out var du2, out var dv2);
        AddCylinder(tris, center, d1, tubeR * 0.7f, du2, dv2, col, 6);
    }

    private static bool HasExtent(Vector3 min, Vector3 max)
    {
        Vector3 e = max - min;
        return e.LengthSquared() > 1f;
    }

    private static void AddBox(List<VertexPositionColor> verts, LoadedScene.Item it, Vortice.Mathematics.Color4 col)
    {
        // compute world AABB from local bounds transformed
        Vector3 lmin = it.LocalMin;
        Vector3 lmax = it.LocalMax;
        if (!HasExtent(lmin, lmax) && it.Mesh != null && HasExtent(it.Mesh.LocalMin, it.Mesh.LocalMax))
        {
            lmin = it.Mesh.LocalMin;
            lmax = it.Mesh.LocalMax;
        }
        if (!HasExtent(lmin, lmax))
        {
            float r = it.WorldRadius > 1f ? it.WorldRadius : 1f;
            Vector3 c = it.Mesh != null ? it.Mesh.Center : Vector3.Zero;
            lmin = c - new Vector3(r);
            lmax = c + new Vector3(r);
        }
        Span<Vector3> corners = stackalloc Vector3[8];
        corners[0] = new(lmin.X,lmin.Y,lmin.Z); corners[1] = new(lmax.X,lmin.Y,lmin.Z);
        corners[2] = new(lmax.X,lmin.Y,lmax.Z); corners[3] = new(lmin.X,lmin.Y,lmax.Z);
        corners[4] = new(lmin.X,lmax.Y,lmin.Z); corners[5] = new(lmax.X,lmax.Y,lmin.Z);
        corners[6] = new(lmax.X,lmax.Y,lmax.Z); corners[7] = new(lmin.X,lmax.Y,lmax.Z);
        Vector3 wmin = new(float.MaxValue); Vector3 wmax = new(float.MinValue);
        for (int k=0;k<8;k++) { var w = Vector3.Transform(corners[k], it.Transform); wmin = Vector3.Min(wmin,w); wmax = Vector3.Max(wmax,w); }
        Vector3 a = new(wmin.X, wmin.Y, wmin.Z);
        Vector3 b = new(wmax.X, wmin.Y, wmin.Z);
        Vector3 c2= new(wmax.X, wmin.Y, wmax.Z);
        Vector3 d = new(wmin.X, wmin.Y, wmax.Z);
        Vector3 e = new(wmin.X, wmax.Y, wmin.Z);
        Vector3 f = new(wmax.X, wmax.Y, wmin.Z);
        Vector3 g = new(wmax.X, wmax.Y, wmax.Z);
        Vector3 h = new(wmin.X, wmax.Y, wmax.Z);
        void L(Vector3 p1, Vector3 p2) { verts.Add(new(p1, col)); verts.Add(new(p2, col)); }
        L(a,b); L(b,c2); L(c2,d); L(d,a);
        L(e,f); L(f,g); L(g,h); L(h,e);
        L(a,e); L(b,f); L(c2,g); L(d,h);
    }

    public void Dispose()
    {
        _lineVb?.Dispose();
        _triVb?.Dispose();
        _noDepth?.Dispose();
        _transform?.Dispose();
        _pipeline?.Dispose();
    }
}
