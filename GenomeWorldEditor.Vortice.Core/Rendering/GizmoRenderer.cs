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
    private readonly ID3D11DepthStencilState? _depthRead;
    private readonly ID3D11RasterizerState? _rsNav;
    private ID3D11Buffer? _lineVb;
    private uint _lineCount;
    private ID3D11Buffer? _triVb;
    private uint _triCount;
    private ID3D11Buffer? _navTriVb;
    private ID3D11Buffer? _navLineVb;
    private ID3D11Buffer? _navMarkVb;
    private ID3D11Buffer? _navSelectedVb;
    private uint _navSelectedCount;
    private uint _navTriCount;
    private uint _navLineCount;
    private uint _navMarkCount;
    private int _navEpoch = -1;
    private int _doorEpoch = -1;
    private ID3D11Buffer? _doorTriVb;
    private ID3D11Buffer? _doorLineVb;
    private uint _doorTriCount;
    private uint _doorLineCount;

    public GizmoRenderer(ID3D11Device1 device)
    {
        _device = device;
        try
        {
            _pipeline = ShaderPipeline.Create(device, "PositionColor.hlsl", VertexPositionColor.InputElements);
            _transform = new MatrixBuffer(device);
            _noDepth = device.CreateDepthStencilState(new DepthStencilDescription { DepthEnable = false, DepthWriteMask = DepthWriteMask.Zero });
            _depthRead = device.CreateDepthStencilState(new DepthStencilDescription { DepthEnable = true, DepthWriteMask = DepthWriteMask.Zero, DepthFunc = ComparisonFunction.LessEqual });
            _rsNav = device.CreateRasterizerState(new RasterizerDescription
            {
                CullMode = CullMode.None,
                FillMode = FillMode.Solid,
                DepthClipEnable = true,
                DepthBias = -2000,
                SlopeScaledDepthBias = -2f
            });
        }
        catch { Dispose(); throw; }
    }

    public void Draw(in SceneFrame frame, ISceneVisibility visibility)
    {
        var scene = MeshViewport.CurrentScene;
        bool drawFoot = MeshViewport.FootVisible;
        bool drawDoors = MeshViewport.Volumes.Length > 0 || MeshViewport.WorldVolumes.Length > 0;
        bool drawNav = MeshViewport.NavVisible && MeshViewport.NavReady;
        if (scene == null)
        {
            if (drawDoors) DrawSectorDoors(frame);
            if (MeshViewport.DoorEdit) DrawDoorFaceGizmo(frame);
            if (drawFoot)
            {
                var only = new List<VertexPositionColor>(64);
                AddFootprint(only);
                DrawColorLines(frame, only);
            }
            if (drawNav) DrawCachedNav(frame);
            return;
        }

        bool selected = scene.SelectedIndex >= 0 && scene.SelectedIndex < scene.Items.Count;
        bool drawGizmo = visibility.IsVisible(Cmd) && MeshViewport.ShowGizmo && !MeshViewport.SectorGizmoOnly && selected
            && MeshViewport.CategoryVisible(scene.Items[scene.SelectedIndex]);
        bool drawBBox = MeshViewport.ShowBBox && (selected || scene.Selected.Count > 0);
        bool drawMarquee = MeshViewport.MarqueeActive && MeshViewport.MarqueeW > 1f && MeshViewport.MarqueeH > 1f;
        bool drawSector = MeshViewport.SectorVisible;
        int colliderCount = MeshViewport.ShowActorColliders ? MeshViewport.ColliderCount : 0;
        if (!drawGizmo && !drawBBox && colliderCount <= 0 && !drawMarquee && !drawSector && !drawFoot && !drawDoors)
        {
            if (drawNav) DrawCachedNav(frame);
            return;
        }

        var colliderLines = new List<VertexPositionColor>(colliderCount > 0 ? colliderCount * 24 : 0);
        if (colliderCount > 0)
        {
            var orange = new Vortice.Mathematics.Color4(0.773f, 0.416f, 0.133f, 1f);
            int n = colliderCount;
            if (n > MeshViewport.ColliderCap) n = MeshViewport.ColliderCap;
            for (int i = 0; i < n; i++)
            {
                int idx = MeshViewport.ColliderItems[i];
                if ((uint)idx >= (uint)scene.Items.Count) continue;
                var it = scene.Items[idx];
                if (!MeshViewport.DrawsCollider(it)) continue;
                AddCapsule(colliderLines, it, orange);
            }
        }

        var lines = new List<VertexPositionColor>(256);
        var tris = new List<VertexPositionColor>(1024);

        if (drawBBox)
        {
            var col = new Vortice.Mathematics.Color4(1f, 0.85f, 0.2f, 1f);
            int drawn = 0;
            if (scene.Selected.Count == 0)
            {
                if (selected)
                {
                    var it = scene.Items[scene.SelectedIndex];
                    if (!it.Hidden && !it.ViewportOnly && MeshViewport.CategoryVisible(it)) AddBox(lines, it, col);
                }
            }
            else
            {
                for (int k = 0; k < scene.Selected.Count && drawn < 64; k++)
                {
                    int i = scene.Selected[k];
                    if ((uint)i >= (uint)scene.Items.Count) continue;
                    var it = scene.Items[i];
                    if (it.Hidden || it.ViewportOnly || !MeshViewport.CategoryVisible(it)) continue;
                    AddBox(lines, it, col);
                    drawn++;
                }
            }
        }

        if (drawGizmo)
        {
            Vector3 c = LoadedMeshRenderer.SelectionAnchor(scene);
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

        var sectorTris = new List<VertexPositionColor>(12);
        var sectorLines = new List<VertexPositionColor>(8);
        if (drawSector)
        {
            // Render axes are east, north, altitude. The 100 m cell is a column so its walls cross the ground.
            float x0 = MeshViewport.SectorMinX, x1 = MeshViewport.SectorMaxX;
            float n0 = MeshViewport.SectorMinZ, n1 = MeshViewport.SectorMaxZ;
            float z0 = MeshViewport.SectorBase, z1 = MeshViewport.SectorTop;
            if (z1 < z0 + 1f) { z0 = MeshViewport.SectorY; z1 = z0; }
            var wash = new Vortice.Mathematics.Color4(0.773f, 0.416f, 0.133f, 0.28f);
            var edge = new Vortice.Mathematics.Color4(0.773f, 0.416f, 0.133f, 1f);
            Vector3 C(float x, float n, float z) => new Vector3(x, n, z);
            var a = C(x0, n0, z0); var b = C(x1, n0, z0); var c = C(x1, n1, z0); var d = C(x0, n1, z0);
            var e = C(x0, n0, z1); var f = C(x1, n0, z1); var g = C(x1, n1, z1); var h = C(x0, n1, z1);
            void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                sectorTris.Add(new(p0, wash)); sectorTris.Add(new(p1, wash)); sectorTris.Add(new(p2, wash));
                sectorTris.Add(new(p0, wash)); sectorTris.Add(new(p2, wash)); sectorTris.Add(new(p3, wash));
                sectorTris.Add(new(p0, wash)); sectorTris.Add(new(p2, wash)); sectorTris.Add(new(p1, wash));
                sectorTris.Add(new(p0, wash)); sectorTris.Add(new(p3, wash)); sectorTris.Add(new(p2, wash));
            }
            Face(a, b, c, d);
            if (z1 > z0 + 1f)
            {
                Face(e, f, g, h);
                Face(a, b, f, e);
                Face(b, c, g, f);
                Face(c, d, h, g);
                Face(d, a, e, h);
            }
            void SectorEdge(Vector3 p0, Vector3 p1) { sectorLines.Add(new VertexPositionColor(p0, edge)); sectorLines.Add(new VertexPositionColor(p1, edge)); }
            SectorEdge(a, b); SectorEdge(b, c); SectorEdge(c, d); SectorEdge(d, a);
            if (z1 > z0 + 1f)
            {
                SectorEdge(e, f); SectorEdge(f, g); SectorEdge(g, h); SectorEdge(h, e);
                SectorEdge(a, e); SectorEdge(b, f); SectorEdge(c, g); SectorEdge(d, h);
            }
        }

        _pipeline.Bind(frame.Context);
        Matrix4x4 relVp = frame.Camera.RelativeViewProjection(frame.Aspect, out Vector3 eye);
        _transform.Write(frame.Context, Matrix4x4.CreateTranslation(-eye) * relVp);
        frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
        frame.Context.OMGetDepthStencilState(out var oldDepth, out var oldStencil);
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

        if (sectorTris.Count > 0)
        {
            // Faces stop at the terrain, so the column reads as a cut through the ground. Edges stay visible.
            frame.Context.OMSetDepthStencilState(_depthRead, 0);
            _triVb?.Dispose();
            _triVb = _device.CreateBuffer(sectorTris.ToArray(), BindFlags.VertexBuffer);
            _triCount = (uint)sectorTris.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            frame.Context.IASetVertexBuffer(0, _triVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_triCount, 0);
            frame.Context.OMSetDepthStencilState(_noDepth, 0);
            _lineVb?.Dispose();
            _lineVb = _device.CreateBuffer(sectorLines.ToArray(), BindFlags.VertexBuffer);
            _lineCount = (uint)sectorLines.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            frame.Context.IASetVertexBuffer(0, _lineVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_lineCount, 0);
        }

        if (drawDoors) EmitSectorDoors(frame.Context);

        if (colliderLines.Count > 0)
        {
            frame.Context.OMSetDepthStencilState(_depthRead, 0);
            _lineVb?.Dispose();
            _lineVb = _device.CreateBuffer(colliderLines.ToArray(), BindFlags.VertexBuffer);
            _lineCount = (uint)colliderLines.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            frame.Context.IASetVertexBuffer(0, _lineVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_lineCount, 0);
        }
        frame.Context.OMSetDepthStencilState(_noDepth, 0);

        if (drawFoot) AddFootprint(lines);

        if (lines.Count > 0)
        {
            _lineVb?.Dispose();
            _lineVb = _device.CreateBuffer(lines.ToArray(), BindFlags.VertexBuffer);
            _lineCount = (uint)lines.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            frame.Context.IASetVertexBuffer(0, _lineVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_lineCount, 0);
        }

        if (drawMarquee)
        {
            var rect = new List<VertexPositionColor>(8);
            float w = MeshViewport.MarqueeW;
            float h = MeshViewport.MarqueeH;
            float x0 = MathF.Min(MeshViewport.MarqueeX0, MeshViewport.MarqueeX1);
            float x1 = MathF.Max(MeshViewport.MarqueeX0, MeshViewport.MarqueeX1);
            float y0 = MathF.Min(MeshViewport.MarqueeY0, MeshViewport.MarqueeY1);
            float y1 = MathF.Max(MeshViewport.MarqueeY0, MeshViewport.MarqueeY1);
            var col = new Vortice.Mathematics.Color4(0.773f, 0.416f, 0.133f, 1f);
            var wash = new Vortice.Mathematics.Color4(0.773f, 0.416f, 0.133f, 0.28f);
            Vector3 Ndc(float px, float py) => new Vector3(px / w * 2f - 1f, 1f - py / h * 2f, 0f);
            void Edge(Vector3 p0, Vector3 p1) { rect.Add(new VertexPositionColor(p0, col)); rect.Add(new VertexPositionColor(p1, col)); }
            var ra = Ndc(x0, y0);
            var rb = Ndc(x1, y0);
            var rc = Ndc(x1, y1);
            var rd = Ndc(x0, y1);
            Edge(ra, rb); Edge(rb, rc); Edge(rc, rd); Edge(rd, ra);
            var fill = new List<VertexPositionColor>(6)
            {
                new(ra, wash), new(rb, wash), new(rc, wash),
                new(ra, wash), new(rc, wash), new(rd, wash)
            };
            _transform.Write(frame.Context, Matrix4x4.Identity);
            frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
            _triVb?.Dispose();
            _triVb = _device.CreateBuffer(fill.ToArray(), BindFlags.VertexBuffer);
            _triCount = (uint)fill.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            frame.Context.IASetVertexBuffer(0, _triVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_triCount, 0);
            _lineVb?.Dispose();
            _lineVb = _device.CreateBuffer(rect.ToArray(), BindFlags.VertexBuffer);
            _lineCount = (uint)rect.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            frame.Context.IASetVertexBuffer(0, _lineVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_lineCount, 0);
        }

        if (MeshViewport.DoorEdit)
            AddDoorFaceArrows(tris, frame.Camera);
        if (tris.Count > 0)
        {
            if (drawMarquee)
            {
                _transform.Write(frame.Context, Matrix4x4.CreateTranslation(-eye) * relVp);
                frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
            }
            _triVb?.Dispose();
            _triVb = _device.CreateBuffer(tris.ToArray(), BindFlags.VertexBuffer);
            _triCount = (uint)tris.Count;
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            frame.Context.IASetVertexBuffer(0, _triVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_triCount, 0);
        }
        if (drawNav) DrawCachedNav(frame);
        frame.Context.OMSetBlendState(oldBlend, oldBlendFactor, oldSampleMask);
        oldBlend?.Dispose();
        frame.Context.OMSetDepthStencilState(oldDepth, oldStencil);
        oldDepth?.Dispose();
    }

    private void DrawCachedNav(in SceneFrame frame)
    {
        var fill = MeshViewport.NavFill;
        var edges = MeshViewport.NavEdges;
        var paths = MeshViewport.NavPaths;
        var marks = MeshViewport.NavMarks;
        var selectedEdges = MeshViewport.NavSelectedEdges;
        if (fill.Length < 3 && edges.Length < 2 && paths.Length < 2 && marks.Length < 3 && selectedEdges.Length < 2) return;
        if (_navEpoch != MeshViewport.NavEpoch || _navTriVb == null && fill.Length >= 3)
        {
            _navEpoch = MeshViewport.NavEpoch;
            _navTriVb?.Dispose();
            _navTriVb = null;
            _navTriCount = 0;
            _navLineVb?.Dispose();
            _navLineVb = null;
            _navLineCount = 0;
            _navMarkVb?.Dispose();
            _navMarkVb = null;
            _navMarkCount = 0;
            _navSelectedVb?.Dispose();
            _navSelectedVb = null;
            _navSelectedCount = 0;
            if (fill.Length >= 3)
            {
                var wash = new Vortice.Mathematics.Color4(0.20f, 0.62f, 0.55f, 0.38f);
                var tris = new VertexPositionColor[fill.Length];
                for (int i = 0; i < fill.Length; i++) tris[i] = new VertexPositionColor(fill[i], wash);
                _navTriVb = _device.CreateBuffer(tris, BindFlags.VertexBuffer);
                _navTriCount = (uint)tris.Length;
            }
            int lineN = edges.Length + paths.Length;
            if (lineN >= 2)
            {
                var edgeCol = new Vortice.Mathematics.Color4(0.45f, 0.90f, 0.78f, 1f);
                var pathCol = new Vortice.Mathematics.Color4(0.95f, 0.78f, 0.25f, 1f);
                var lines = new VertexPositionColor[lineN];
                int w = 0;
                for (int i = 0; i < edges.Length; i++) lines[w++] = new VertexPositionColor(edges[i], edgeCol);
                for (int i = 0; i < paths.Length; i++) lines[w++] = new VertexPositionColor(paths[i], pathCol);
                _navLineVb = _device.CreateBuffer(lines, BindFlags.VertexBuffer);
                _navLineCount = (uint)lines.Length;
            }
            int markN = marks.Length - marks.Length % 3;
            if (markN >= 3)
            {
                var markCol = new Vortice.Mathematics.Color4(0.95f, 0.78f, 0.15f, 1f);
                var markTris = new VertexPositionColor[markN];
                for (int i = 0; i < markN; i++) markTris[i] = new VertexPositionColor(marks[i], markCol);
                _navMarkVb = _device.CreateBuffer(markTris, BindFlags.VertexBuffer);
                _navMarkCount = (uint)markN;
            }
            var selected = selectedEdges;
            if (selected.Length >= 2)
            {
                var selectedColor = new Vortice.Mathematics.Color4(1f, 0.18f, 0.12f, 1f);
                var selectedLines = new VertexPositionColor[selected.Length];
                for (int i = 0; i < selected.Length; i++)
                    selectedLines[i] = new VertexPositionColor(selected[i], selectedColor);
                _navSelectedVb = _device.CreateBuffer(selectedLines, BindFlags.VertexBuffer);
                _navSelectedCount = (uint)selectedLines.Length;
            }
        }
        _pipeline.Bind(frame.Context);
        Matrix4x4 relVp = frame.Camera.RelativeViewProjection(frame.Aspect, out Vector3 eye);
        _transform.Write(frame.Context, Matrix4x4.CreateTranslation(-eye) * relVp);
        frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
        frame.Context.OMGetDepthStencilState(out var oldDepth, out var oldStencil);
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
        frame.Context.OMSetBlendState(blendState, new Vortice.Mathematics.Color4(0, 0, 0, 0), 0xffffffff);
        ID3D11RasterizerState? oldRs = frame.Context.RSGetState();
        frame.Context.RSSetState(_rsNav);
        frame.Context.OMSetDepthStencilState(_depthRead, 0);
        if (_navTriVb != null && _navTriCount >= 3)
        {
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            frame.Context.IASetVertexBuffer(0, _navTriVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_navTriCount, 0);
        }
        if (_navMarkVb != null && _navMarkCount >= 3)
        {
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            frame.Context.IASetVertexBuffer(0, _navMarkVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_navMarkCount, 0);
        }
        if (_navLineVb != null && _navLineCount >= 2)
        {
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            frame.Context.IASetVertexBuffer(0, _navLineVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_navLineCount, 0);
        }
        if (_navSelectedVb != null && _navSelectedCount >= 2)
        {
            frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            frame.Context.IASetVertexBuffer(0, _navSelectedVb, (uint)VertexPositionColor.SizeInBytes);
            frame.Context.Draw(_navSelectedCount, 0);
        }
        frame.Context.RSSetState(oldRs);
        oldRs?.Dispose();
        frame.Context.OMSetBlendState(oldBlend, oldBlendFactor, oldSampleMask);
        oldBlend?.Dispose();
        frame.Context.OMSetDepthStencilState(oldDepth, oldStencil);
        oldDepth?.Dispose();
    }

    private void DrawColorLines(in SceneFrame frame, List<VertexPositionColor> lines)
    {
        if (lines.Count == 0) return;
        _pipeline.Bind(frame.Context);
        Matrix4x4 relVp = frame.Camera.RelativeViewProjection(frame.Aspect, out Vector3 eye);
        _transform.Write(frame.Context, Matrix4x4.CreateTranslation(-eye) * relVp);
        frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
        frame.Context.OMSetDepthStencilState(_noDepth, 0);
        _lineVb?.Dispose();
        _lineVb = _device.CreateBuffer(lines.ToArray(), BindFlags.VertexBuffer);
        _lineCount = (uint)lines.Count;
        frame.Context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
        frame.Context.IASetVertexBuffer(0, _lineVb, (uint)VertexPositionColor.SizeInBytes);
        frame.Context.Draw(_lineCount, 0);
    }

    private void DrawSectorDoors(in SceneFrame frame)
    {
        EnsureSectorDoors();
        if (_doorTriCount == 0 && _doorLineCount == 0) return;
        _pipeline.Bind(frame.Context);
        Matrix4x4 relVp = frame.Camera.RelativeViewProjection(frame.Aspect, out Vector3 eye);
        _transform.Write(frame.Context, Matrix4x4.CreateTranslation(-eye) * relVp);
        frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
        frame.Context.OMGetDepthStencilState(out var oldDepth, out var oldStencil);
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
        frame.Context.OMSetBlendState(blendState, new Vortice.Mathematics.Color4(0, 0, 0, 0), 0xffffffff);
        EmitSectorDoors(frame.Context);
        frame.Context.OMSetBlendState(oldBlend, oldBlendFactor, oldSampleMask);
        oldBlend?.Dispose();
        frame.Context.OMSetDepthStencilState(oldDepth, oldStencil);
        oldDepth?.Dispose();
    }

    /// <summary>Faces are depth-tested so the land cuts the box. Dashes stay readable through the ground.</summary>
    private void EmitSectorDoors(ID3D11DeviceContext1 ctx)
    {
        EnsureSectorDoors();
        if (_doorTriVb != null && _doorTriCount >= 3)
        {
            ctx.OMSetDepthStencilState(_depthRead, 0);
            ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            ctx.IASetVertexBuffer(0, _doorTriVb, (uint)VertexPositionColor.SizeInBytes);
            ctx.Draw(_doorTriCount, 0);
        }
        if (_doorLineVb != null && _doorLineCount >= 2)
        {
            ctx.OMSetDepthStencilState(_noDepth, 0);
            ctx.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            ctx.IASetVertexBuffer(0, _doorLineVb, (uint)VertexPositionColor.SizeInBytes);
            ctx.Draw(_doorLineCount, 0);
        }
    }

    private void EnsureSectorDoors()
    {
        int epoch = MeshViewport.VolumeEpoch;
        if (epoch == _doorEpoch) return;
        _doorEpoch = epoch;
        _doorTriVb?.Dispose();
        _doorTriVb = null;
        _doorTriCount = 0;
        _doorLineVb?.Dispose();
        _doorLineVb = null;
        _doorLineCount = 0;
        var vols = MeshViewport.Volumes;
        var world = MeshViewport.WorldVolumes;
        int n = vols.Length + world.Length;
        if (n == 0) return;
        var tris = new List<VertexPositionColor>(n * 72);
        var lines = new List<VertexPositionColor>(n * 288);
        for (int i = 0; i < vols.Length; i++)
            AddDoorVolume(lines, tris, vols[i]);
        for (int i = 0; i < world.Length; i++)
            AddDoorVolume(lines, tris, world[i]);
        if (tris.Count > 0)
        {
            _doorTriVb = _device.CreateBuffer(tris.ToArray(), BindFlags.VertexBuffer);
            _doorTriCount = (uint)tris.Count;
        }
        if (lines.Count > 0)
        {
            _doorLineVb = _device.CreateBuffer(lines.ToArray(), BindFlags.VertexBuffer);
            _doorLineCount = (uint)lines.Count;
        }
    }

    private static void AddDoorVolume(List<VertexPositionColor> lines, List<VertexPositionColor> tris, MeshViewport.SectorVolume v)
    {
        var edge = new Vortice.Mathematics.Color4(0.84f, 0.84f, 0.84f, 1f);
        var wash = new Vortice.Mathematics.Color4(0.84f, 0.84f, 0.84f, 0.16f);
        float x0 = v.MinEast, x1 = v.MaxEast, n0 = v.MinNorth, n1 = v.MaxNorth;
        Vector3 P(float x, float n, float z) => new Vector3(x, n, z);
        void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            tris.Add(new(p0, wash)); tris.Add(new(p1, wash)); tris.Add(new(p2, wash));
            tris.Add(new(p0, wash)); tris.Add(new(p2, wash)); tris.Add(new(p3, wash));
            tris.Add(new(p0, wash)); tris.Add(new(p2, wash)); tris.Add(new(p1, wash));
            tris.Add(new(p0, wash)); tris.Add(new(p3, wash)); tris.Add(new(p2, wash));
        }
        if (!v.HasUp || v.MaxUp <= v.MinUp + 1f)
        {
            var a = P(x0, n0, v.MinUp);
            var b = P(x1, n0, v.MinUp);
            var c = P(x1, n1, v.MinUp);
            var d = P(x0, n1, v.MinUp);
            Dash(lines, a, b, edge);
            Dash(lines, b, c, edge);
            Dash(lines, c, d, edge);
            Dash(lines, d, a, edge);
            Face(a, b, c, d);
            return;
        }
        float z0 = v.MinUp, z1 = v.MaxUp;
        var f0 = P(x0, n0, z0); var f1 = P(x1, n0, z0); var f2 = P(x1, n1, z0); var f3 = P(x0, n1, z0);
        var c0 = P(x0, n0, z1); var c1 = P(x1, n0, z1); var c2 = P(x1, n1, z1); var c3 = P(x0, n1, z1);
        Face(f0, f1, f2, f3);
        Face(c0, c1, c2, c3);
        Face(f0, f1, c1, c0);
        Face(f1, f2, c2, c1);
        Face(f2, f3, c3, c2);
        Face(f3, f0, c0, c3);
        Dash(lines, f0, f1, edge); Dash(lines, f1, f2, edge); Dash(lines, f2, f3, edge); Dash(lines, f3, f0, edge);
        Dash(lines, c0, c1, edge); Dash(lines, c1, c2, edge); Dash(lines, c2, c3, edge); Dash(lines, c3, c0, edge);
        Dash(lines, f0, c0, edge); Dash(lines, f1, c1, edge); Dash(lines, f2, c2, edge); Dash(lines, f3, c3, edge);
    }

    private static void AddFootprint(List<VertexPositionColor> lines)
    {
        float h = MeshViewport.FootY;
        var col = new Vortice.Mathematics.Color4(0.84f, 0.84f, 0.84f, 1f);
        var a = new Vector3(MeshViewport.FootMinX, MeshViewport.FootMinZ, h);
        var b = new Vector3(MeshViewport.FootMaxX, MeshViewport.FootMinZ, h);
        var c = new Vector3(MeshViewport.FootMaxX, MeshViewport.FootMaxZ, h);
        var d = new Vector3(MeshViewport.FootMinX, MeshViewport.FootMaxZ, h);
        Dash(lines, a, b, col);
        Dash(lines, b, c, col);
        Dash(lines, c, d, col);
        Dash(lines, d, a, col);
    }

    private static void Dash(List<VertexPositionColor> lines, Vector3 a, Vector3 b, Vortice.Mathematics.Color4 col)
    {
        Vector3 delta = b - a;
        float len = delta.Length();
        if (len < 1f) return;
        Vector3 dir = delta / len;
        float on = 800f;
        float off = 500f;
        float step = on + off;
        int n = (int)(len / step) + 1;
        if (n > 400)
        {
            float piece = len / 400f;
            on = piece * 0.62f;
            off = piece * 0.38f;
            step = on + off;
            n = 400;
        }
        for (int i = 0; i < n; i++)
        {
            float t0 = i * step;
            if (t0 >= len) break;
            float t1 = MathF.Min(len, t0 + on);
            lines.Add(new VertexPositionColor(a + dir * t0, col));
            lines.Add(new VertexPositionColor(a + dir * t1, col));
        }
    }

    private void DrawDoorFaceGizmo(in SceneFrame frame)
    {
        var tris = new List<VertexPositionColor>(256);
        AddDoorFaceArrows(tris, frame.Camera);
        if (tris.Count == 0) return;
        _pipeline.Bind(frame.Context);
        Matrix4x4 relVp = frame.Camera.RelativeViewProjection(frame.Aspect, out Vector3 eye);
        _transform.Write(frame.Context, Matrix4x4.CreateTranslation(-eye) * relVp);
        frame.Context.VSSetConstantBuffer(1, _transform.Buffer);
        frame.Context.OMGetDepthStencilState(out var oldDepth, out var oldStencil);
        frame.Context.OMSetDepthStencilState(_noDepth, 0);
        _triVb?.Dispose();
        _triVb = _device.CreateBuffer(tris.ToArray(), BindFlags.VertexBuffer);
        _triCount = (uint)tris.Count;
        frame.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        frame.Context.IASetVertexBuffer(0, _triVb, (uint)VertexPositionColor.SizeInBytes);
        frame.Context.Draw(_triCount, 0);
        frame.Context.OMSetDepthStencilState(oldDepth, oldStencil);
        oldDepth?.Dispose();
    }

    /// <summary>One outward arrow on each face of the create-sector cube. Object gizmo arrows are a different draw.</summary>
    private static void AddDoorFaceArrows(List<VertexPositionColor> tris, CameraSettings cam)
    {
        var vols = MeshViewport.Volumes;
        if (!MeshViewport.DoorEdit || vols.Length == 0 || !vols[0].HasUp) return;
        var colX = new Vortice.Mathematics.Color4(0.9f, 0.2f, 0.2f, 1);
        var colY = new Vortice.Mathematics.Color4(0.2f, 0.9f, 0.2f, 1);
        var colZ = new Vortice.Mathematics.Color4(0.2f, 0.4f, 1f, 1);
        var colA = new Vortice.Mathematics.Color4(1f, 1f, 0.2f, 1);
        int active = MeshViewport.ActiveDoorFace;
        for (int i = 0; i < 6; i++)
        {
            if (!MeshViewport.DoorFace(i, out Vector3 origin, out Vector3 axis)) continue;
            float len = LoadedMeshRenderer.GizmoLength(cam, origin);
            float shaftR = Math.Max(0.01f, len * 0.03f);
            float headLen = len * 0.25f;
            float headR = len * 0.08f;
            var col = i < 2 ? colX : i < 4 ? colY : colZ;
            if (i == active) col = colA;
            AddArrow(tris, origin, axis, len, shaftR, headLen, headR, col);
        }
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

    private static void AddCapsule(List<VertexPositionColor> verts, LoadedScene.Item it, Vortice.Mathematics.Color4 col)
    {
        WorldAabb(it, out var wmin, out var wmax);
        Vector3 c = (wmin + wmax) * 0.5f;
        float hx = (wmax.X - wmin.X) * 0.5f;
        float hy = (wmax.Y - wmin.Y) * 0.5f;
        float hz = (wmax.Z - wmin.Z) * 0.5f;
        float radius = MathF.Min(hx, hy);
        if (radius < 8f) radius = 8f;
        float halfH = hz;
        if (halfH < radius) halfH = radius;
        float cyl = halfH - radius;
        if (cyl < 0f) cyl = 0f;
        void L(Vector3 p1, Vector3 p2) { verts.Add(new(p1, col)); verts.Add(new(p2, col)); }
        void Ring(float z)
        {
            const int seg = 16;
            Vector3 prev = new(c.X + radius, c.Y, z);
            for (int i = 1; i <= seg; i++)
            {
                float a = i * (MathF.PI * 2f) / seg;
                var p = new Vector3(c.X + MathF.Cos(a) * radius, c.Y + MathF.Sin(a) * radius, z);
                L(prev, p);
                prev = p;
            }
        }
        Ring(c.Z + cyl);
        Ring(c.Z - cyl);
        if (cyl > radius * 0.25f) Ring(c.Z);
        for (int m = 0; m < 4; m++)
        {
            float ang = m * (MathF.PI * 0.5f);
            float cx = MathF.Cos(ang);
            float sy = MathF.Sin(ang);
            if (cyl > 1f)
                L(new Vector3(c.X + cx * radius, c.Y + sy * radius, c.Z + cyl),
                  new Vector3(c.X + cx * radius, c.Y + sy * radius, c.Z - cyl));
            Vector3 prev = new(c.X + cx * radius, c.Y + sy * radius, c.Z + cyl);
            for (int i = 1; i <= 6; i++)
            {
                float a = i * (MathF.PI * 0.5f) / 6f;
                float rr = MathF.Cos(a) * radius;
                float z = c.Z + cyl + MathF.Sin(a) * radius;
                var p = new Vector3(c.X + cx * rr, c.Y + sy * rr, z);
                L(prev, p);
                prev = p;
            }
            prev = new Vector3(c.X + cx * radius, c.Y + sy * radius, c.Z - cyl);
            for (int i = 1; i <= 6; i++)
            {
                float a = i * (MathF.PI * 0.5f) / 6f;
                float rr = MathF.Cos(a) * radius;
                float z = c.Z - cyl - MathF.Sin(a) * radius;
                var p = new Vector3(c.X + cx * rr, c.Y + sy * rr, z);
                L(prev, p);
                prev = p;
            }
        }
    }

    private static void WorldAabb(LoadedScene.Item it, out Vector3 wmin, out Vector3 wmax)
    {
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
            Vector3 center = it.Mesh != null ? it.Mesh.Center : Vector3.Zero;
            lmin = center - new Vector3(r);
            lmax = center + new Vector3(r);
        }
        Span<Vector3> corners = stackalloc Vector3[8];
        corners[0] = new(lmin.X, lmin.Y, lmin.Z); corners[1] = new(lmax.X, lmin.Y, lmin.Z);
        corners[2] = new(lmax.X, lmin.Y, lmax.Z); corners[3] = new(lmin.X, lmin.Y, lmax.Z);
        corners[4] = new(lmin.X, lmax.Y, lmin.Z); corners[5] = new(lmax.X, lmax.Y, lmin.Z);
        corners[6] = new(lmax.X, lmax.Y, lmax.Z); corners[7] = new(lmin.X, lmax.Y, lmax.Z);
        wmin = new Vector3(float.MaxValue);
        wmax = new Vector3(float.MinValue);
        for (int k = 0; k < 8; k++)
        {
            var w = Vector3.Transform(corners[k], it.Transform);
            wmin = Vector3.Min(wmin, w);
            wmax = Vector3.Max(wmax, w);
        }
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
        _doorLineVb?.Dispose();
        _doorTriVb?.Dispose();
        _navLineVb?.Dispose();
        _navTriVb?.Dispose();
        _navMarkVb?.Dispose();
        _navSelectedVb?.Dispose();
        _depthRead?.Dispose();
        _rsNav?.Dispose();
        _noDepth?.Dispose();
        _transform?.Dispose();
        _pipeline?.Dispose();
    }
}
