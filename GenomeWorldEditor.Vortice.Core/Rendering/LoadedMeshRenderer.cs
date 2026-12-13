using System.Numerics;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.TextureLoading;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Color = Vortice.Mathematics.Color;

namespace GenomeWorldEditor.Dx11.Rendering;

public static class MeshViewport
{
    public enum GizmoModeKind { Move, Rotate, Scale }
    public static GizmoModeKind GizmoMode { get; set; } = GizmoModeKind.Move;
    public static bool ShowTextures { get; set; } = true;
    public static bool ShowWireframe { get; set; } = false;
    public static bool ShowBBox { get; set; } = false;
    public static bool ShowGizmo { get; set; } = false;
    /// <summary>World-tab pictograms. Terrain and water ignore these. Tree and grass stay on until those buttons work.</summary>
    public static bool ShowActors { get; set; } = true;
    public static bool ShowNodes { get; set; } = true;
    public static bool ShowEntities { get; set; } = true;
    public static bool ShowTrees { get; set; } = true;
    public static bool ShowGrass { get; set; } = true;
    /// <summary>Rotation rings are drawn a half-turn from the basis start. Picking uses the same angle. Drag math does not.</summary>
    public const float RotateRingAngle = MathF.PI;

    public static bool CategoryVisible(LoadedScene.Item item)
    {
        if (item.Terrain || item.Water) return true;
        return item.Kind switch
        {
            LoadedScene.StreamKind.Actor => ShowActors,
            LoadedScene.StreamKind.Node => ShowNodes,
            LoadedScene.StreamKind.Entity => ShowEntities,
            LoadedScene.StreamKind.Tree => ShowTrees,
            LoadedScene.StreamKind.Grass => ShowGrass,
            _ => true
        };
    }
    public static int ActiveGizmoAxis { get; set; } = -1;
    public static int SceneVertexCount { get; internal set; }
    public static int SceneTriangleCount { get; internal set; }
    public static ViewportContext ActiveContext { get; set; } = new();

    public static void SetMesh(LoadedMeshData? data) => LoadedMeshRenderer.SetMesh(data);
    public static void InvalidateItemVertices(int itemIndex) => LoadedMeshRenderer.InvalidateItemVertices(itemIndex);
    public static void SetTextureDds(byte[]? ddsBytes) => LoadedMeshRenderer.SetTextureDds(ddsBytes);
    public static void SetScene(LoadedScene? scene) => LoadedMeshRenderer.SetScene(scene);
    public static LoadedScene? CurrentScene => LoadedMeshRenderer.CurrentScene;
    public static int Pick(float sx, float sy, float width, float height, CameraSettings cam) => LoadedMeshRenderer.Pick(sx, sy, width, height, cam);
    public static void Select(int index) => LoadedMeshRenderer.Select(index);
    public static void FocusSelected(CameraSettings cam) => LoadedMeshRenderer.FocusSelected(cam);
    public static void MoveSelected(System.Numerics.Vector3 delta) => LoadedMeshRenderer.MoveSelected(delta);
    public static void RotateSelected(int axis, float radians) => LoadedMeshRenderer.RotateSelected(axis, radians);
    public static void ScaleSelected(int axis, float factor) => LoadedMeshRenderer.ScaleSelected(axis, factor);
    public static int PickGizmoAxis(float sx, float sy, float width, float height, CameraSettings cam) => LoadedMeshRenderer.PickGizmoAxis(sx, sy, width, height, cam);
    public static bool IsNearSelected(float sx, float sy, float width, float height, CameraSettings cam, float marginPx = 30f) => LoadedMeshRenderer.IsNearSelected(sx, sy, width, height, cam, marginPx);
    public static System.Numerics.Vector3 AxisVector(int axis) => LoadedMeshRenderer.AxisVector(axis);
    public static System.Numerics.Vector2? ProjectWorld(System.Numerics.Vector3 world, float width, float height, CameraSettings cam) => LoadedMeshRenderer.ProjectWorld(world, width, height, cam);
    public static float AxisDragAmount(int axis, float mouseDx, float mouseDy, float width, float height, CameraSettings cam) => LoadedMeshRenderer.AxisDragAmount(axis, mouseDx, mouseDy, width, height, cam);
    public static void ClearScene() { LoadedMeshRenderer.ClearAll(); }
}

public sealed class LoadedMeshData
{
    public sealed class Sub
    {
        public VertexPositionNormalTexture[] Vertices = Array.Empty<VertexPositionNormalTexture>();
        public uint[] Indices = Array.Empty<uint>();
        public string MaterialName = string.Empty;
        public string DiffuseTextureName = string.Empty;
        public byte[]? TextureDds;
        public byte[]? SpecularDds;
        public byte[]? NormalDds;
        public bool Alpha;
        public bool AlphaBlend;
    }
    public Sub[] SubMeshes = Array.Empty<Sub>();
    public Vector3 Center;
    public float Radius = 1f;
    public Vector3 LocalMin;
    public Vector3 LocalMax;
    public string SourceName = string.Empty;
}

public sealed class LoadedScene
{
    public sealed class Item
    {
        public LoadedMeshData Mesh = new LoadedMeshData();
        public Matrix4x4 Transform = Matrix4x4.Identity;
        public Matrix4x4 OriginalTransform = Matrix4x4.Identity;
        public byte[]? TextureDds;
        public Vector3 WorldCenter;
        public Vector3 OriginalWorldCenter;
        public float WorldRadius = 1f;
        public Vector3 LocalMin;
        public Vector3 LocalMax;
        public string Name = string.Empty;
        public string SourceFile = string.Empty;
        public string Guid = string.Empty;
        public string Template = string.Empty;
        /// <summary>Viewport stand-in. Must not be written when the world is saved.</summary>
        public bool ViewportOnly;
        /// <summary>Hidden from the viewport by the eye toggle. Still in the scene.</summary>
        public bool Hidden;
        /// <summary>Landscape cell. Stays on screen; only sector data is frustum-culled.</summary>
        public bool Terrain;
        /// <summary>Water surface drawn with its texture and a small depth bias.</summary>
        public bool Water;
        /// <summary>Which world-tab pictogram hides this item. Terrain and water stay Other and are not filtered.</summary>
        public StreamKind Kind;
    }

    public enum StreamKind : byte
    {
        Other = 0,
        Actor = 1,
        Node = 2,
        Entity = 3,
        Tree = 4,
        Grass = 5
    }
    public readonly List<Item> Items = new List<Item>();
    public Vector3 Center;
    public float Radius = 1f;
    public int SelectedIndex = -1;
}

internal sealed class LoadedMeshRenderer : ISceneLayer
{
    private const string Cmd = "drawLoadedMesh";
    internal static SceneLayer Registration { get; } = new(
        [new DrawCommand(Cmd, "Draw loaded mesh")], device => new LoadedMeshRenderer(device));

    private static ViewportContext Ctx => MeshViewport.ActiveContext;

    public static LoadedScene? CurrentScene { get { var vctx = Ctx; lock(vctx.Sync) return vctx.Scene; } }

    public static void SetMesh(LoadedMeshData? data)
    {
        var vctx = Ctx; lock (vctx.Sync) { vctx.PendingMesh = data; vctx.PendingScene = null; vctx.Scene = null; vctx.CurrentMesh = null; vctx.PendingClear = data == null; }
    }
    public static void SetScene(LoadedScene? scene)
    {
        var vctx = Ctx; lock (vctx.Sync) { vctx.PendingScene = scene; vctx.PendingMesh = null; vctx.Scene = scene; vctx.PendingClear = scene == null; vctx.PendingVertexItem = -1; }
    }

    public static void InvalidateItemVertices(int itemIndex)
    {
        var vctx = Ctx; lock (vctx.Sync) { if (itemIndex >= 0) vctx.PendingVertexItem = itemIndex; }
    }
    public static void SetTextureDds(byte[]? ddsBytes)
    {
        var vctx = Ctx; lock (vctx.Sync) vctx.PendingDds = ddsBytes;
    }
    public static void ClearAll()
    {
        var vctx = Ctx; lock (vctx.Sync) { vctx.PendingClear = true; vctx.PendingMesh = null; vctx.PendingScene = null; vctx.PendingDds = null; vctx.Scene = null; vctx.CurrentMesh = null; }
    }
    public static void Select(int index)
    {
        var vctx = Ctx; lock (vctx.Sync) { if (vctx.Scene != null) vctx.Scene.SelectedIndex = index; }
    }
    public static void FocusSelected(CameraSettings cam)
    {
        LoadedScene? s; LoadedMeshData? m;
        var vctx = Ctx; lock(vctx.Sync) { s = vctx.Scene; m = vctx.CurrentMesh; }
        if (s != null)
        {
            if (s.SelectedIndex >= 0 && s.SelectedIndex < s.Items.Count)
            {
                var it = s.Items[s.SelectedIndex];
                cam.Target = it.WorldCenter;
                cam.Distance = Math.Max(2f, it.WorldRadius * 3f);
                return;
            }
            cam.Target = s.Center;
            cam.Distance = CameraSettings.FitDistance(s.Radius);
            return;
        }
        if (m != null)
        {
            cam.Target = m.Center;
            cam.Distance = Math.Max(2f, m.Radius * 2.5f);
        }
    }

    public static int PickGizmoAxis(float sx, float sy, float width, float height, CameraSettings cam)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return -1;
        var it = s.Items[s.SelectedIndex];
        it.WorldCenter = ItemCenter(it);
        float size = GizmoLength(cam, it.WorldCenter);
        Vector3 c = it.WorldCenter;
        Vector3[] dirs = { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };
        int best = -1; float bestDist = 7f; // pixels (tight to avoid wrong axis)

        if (MeshViewport.GizmoMode == MeshViewport.GizmoModeKind.Rotate)
        {
            // pick near ring (same as draw) - all quarters
            for (int i = 0; i < 3; i++)
            {
                GetBasis(dirs[i], out var u, out var v);
                bool isZ = MathF.Abs(dirs[i].Z) > 0.9f;
                bool isX = MathF.Abs(dirs[i].X) > 0.9f;
                if (isZ) { u = -Vector3.UnitX; v = -Vector3.UnitY; } // opposite diagonal
                else if (Vector3.Dot(v, Vector3.UnitZ) < 0) { v = -v; u = -u; }
                if (isX) { u = -u; } // mirror X vertically (keep logic)
                float angleStart = MeshViewport.RotateRingAngle;
                float angleEnd = angleStart + MathF.PI * 0.5f;
                int segCount = 12;
                for (int k = 0; k < segCount; k++)
                {
                    float a0 = angleStart + (k / (float)segCount) * (angleEnd - angleStart);
                    float a1 = angleStart + ((k + 1) / (float)segCount) * (angleEnd - angleStart);
                    var w0 = c + (u * MathF.Cos(a0) + v * MathF.Sin(a0)) * size;
                    var w1 = c + (u * MathF.Cos(a1) + v * MathF.Sin(a1)) * size;
                    var p0 = Project(w0, width, height, cam);
                    var p1 = Project(w1, width, height, cam);
                    if (p0 == null || p1 == null) continue;
                    float d = DistanceToSegment(new Vector2(sx, sy), p0.Value, p1.Value);
                    if (d < bestDist) { bestDist = d; best = i; }
                }
            }
            return best;
        }

        for (int i=0;i<3;i++)
        {
            var p0 = Project(c, width, height, cam);
            var p1 = Project(c + dirs[i]*size, width, height, cam);
            if (p0 == null || p1 == null) continue;
            float d = DistanceToSegment(new Vector2(sx,sy), p0.Value, p1.Value);
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best; // 0=X,1=Y,2=Z
    }

    /// <summary>Gizmo length from the eye to the mesh center, so a flown-in camera does not keep the old orbit radius.</summary>
    public static float GizmoLength(CameraSettings cam, Vector3 center)
    {
        float d = Vector3.Distance(cam.GetEye(), center);
        if (d < 50f) d = 50f;
        return Math.Max(0.1f, d * 0.12f);
    }

    private static void GetBasis(Vector3 axis, out Vector3 u, out Vector3 v)
    {
        Vector3 t = MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        u = Vector3.Normalize(Vector3.Cross(axis, t));
        v = Vector3.Normalize(Vector3.Cross(axis, u));
    }

    public static Vector3 AxisVector(int axis) => axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, 2 => Vector3.UnitZ, _ => Vector3.Zero };

    /// <summary>World position of the mesh bounds center. The gizmo is drawn here, and rotate/scale pivot here.</summary>
    public static Vector3 ItemCenter(LoadedScene.Item it)
    {
        Vector3 local = it.Mesh != null ? it.Mesh.Center : Vector3.Zero;
        return Vector3.Transform(local, it.Transform);
    }

    public static float AxisDragAmount(int axis, float mouseDx, float mouseDy, float width, float height, CameraSettings cam)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return 0;
        var it = s.Items[s.SelectedIndex];
        Vector3 c = ItemCenter(it);
        var p0 = Project(c, width, height, cam);
        var p1 = Project(c + AxisVector(axis), width, height, cam);
        if (p0 == null || p1 == null) return 0;
        Vector2 axis2 = p1.Value - p0.Value;
        if (axis2.LengthSquared() < 0.0001f) return 0;
        axis2 = Vector2.Normalize(axis2);
        float pixels = Vector2.Dot(new Vector2(mouseDx, mouseDy), axis2);
        // convert pixels to world-ish using distance
        return pixels * cam.Distance * 0.002f;
    }

    public static Vector2? ProjectWorld(Vector3 world, float width, float height, CameraSettings cam) => Project(world, width, height, cam);

    private static Vector2? Project(Vector3 world, float width, float height, CameraSettings cam)
    {
        float aspect = width / height;
        var proj = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 4, aspect, 0.1f, 100000f);
        var view = Matrix4x4.CreateLookAt(cam.GetEye(), cam.Target, new Vector3(cam.UpX, cam.UpY, cam.UpZ));
        var clip = Vector4.Transform(new Vector4(world, 1f), view * proj);
        if (clip.W == 0) return null;
        var ndc = new Vector3(clip.X/clip.W, clip.Y/clip.W, clip.Z/clip.W);
        return new Vector2((ndc.X + 1f) * 0.5f * width, (1f - ndc.Y) * 0.5f * height);
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.LengthSquared();
        t = t <= 0 ? 0 : Math.Clamp(Vector2.Dot(p-a, ab) / t, 0, 1);
        Vector2 proj = a + ab * t;
        return (p - proj).Length();
    }
    public static void MoveSelected(Vector3 delta)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return;
        var it = s.Items[s.SelectedIndex];
        // Row-vector: post-multiply so delta is world space and the mesh follows the gizmo.
        it.Transform = it.Transform * Matrix4x4.CreateTranslation(delta);
        it.WorldCenter = ItemCenter(it);
        _pickEpoch++;
    }

    public static void RotateSelected(int axis, float radians)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return;
        var it = s.Items[s.SelectedIndex];
        Vector3 c = ItemCenter(it);
        Matrix4x4 rot = axis switch {
            0 => Matrix4x4.CreateRotationX(radians),
            1 => Matrix4x4.CreateRotationY(radians),
            2 => Matrix4x4.CreateRotationZ(radians),
            _ => Matrix4x4.Identity
        };
        // Spin around the current world center. The center itself does not move.
        it.Transform = it.Transform * Matrix4x4.CreateTranslation(-c) * rot * Matrix4x4.CreateTranslation(c);
        it.WorldCenter = ItemCenter(it);
    }

    public static void ScaleSelected(int axis, float factor)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return;
        var it = s.Items[s.SelectedIndex];
        if (factor < 0.01f) factor = 0.01f;
        Vector3 c = ItemCenter(it);
        Vector3 scale = axis switch {
            0 => new Vector3(factor, 1, 1),
            1 => new Vector3(1, factor, 1),
            2 => new Vector3(1, 1, factor),
            _ => new Vector3(factor, factor, factor)
        };
        it.Transform = it.Transform * Matrix4x4.CreateTranslation(-c) * Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(c);
        it.WorldCenter = ItemCenter(it);
    }
    public static bool IsNearSelected(float sx, float sy, float width, float height, CameraSettings cam, float marginPx = 30f)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return false;
        var it = s.Items[s.SelectedIndex];
        var p0 = Project(it.WorldCenter, width, height, cam);
        if (p0 == null) return false;
        // also consider bbox radius in screen space
        var p1 = Project(it.WorldCenter + new Vector3(it.WorldRadius, 0, 0), width, height, cam);
        float rPx = 40f;
        if (p1 != null) rPx = Math.Max(40f, (p1.Value - p0.Value).Length());
        float dx = sx - p0.Value.X;
        float dy = sy - p0.Value.Y;
        return (dx*dx + dy*dy) <= (rPx + marginPx) * (rPx + marginPx);
    }

    public static int Pick(float sx, float sy, float width, float height, CameraSettings cam)
    {
        var vctx = Ctx; LoadedScene? s; LoadedMeshData? m;
        lock(vctx.Sync) { s = vctx.Scene; m = vctx.CurrentMesh; }
        if (width <= 0 || height <= 0) return -1;
        // build ray in world space
        float x = (2f * sx / width - 1f);
        float y = (1f - 2f * sy / height);
        float aspect = width / height;
        var proj = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 4, aspect, 0.1f, 100000f);
        var view = Matrix4x4.CreateLookAt(cam.GetEye(), cam.Target, new Vector3(cam.UpX, cam.UpY, cam.UpZ));
        if (!Matrix4x4.Invert(view * proj, out var inv)) return -1;
        var near = Vector4.Transform(new Vector4(x, y, 0f, 1f), inv);
        var far = Vector4.Transform(new Vector4(x, y, 1f, 1f), inv);
        Vector3 n = new Vector3(near.X/near.W, near.Y/near.W, near.Z/near.W);
        Vector3 f = new Vector3(far.X/far.W, far.Y/far.W, far.Z/far.W);
        Vector3 dir = Vector3.Normalize(f - n);

        // single mesh mode: hit-test bounding sphere
        if (s == null)
        {
            if (m == null) return -1;
            float tHit;
            return RayHitsSphere(n, dir, m.Center, m.Radius, out tHit) ? 0 : -1;
        }

        EnsurePickGrid(s);
        int best = -1; float bestT = float.MaxValue;
        if (_pickStamp.Length < s.Items.Count) _pickStamp = new int[s.Items.Count];
        if (++_pickStampId == int.MaxValue)
        {
            Array.Clear(_pickStamp);
            _pickStampId = 1;
        }
        int stamp = _pickStampId;

        void Consider(int i)
        {
            if ((uint)i >= (uint)s.Items.Count) return;
            if (_pickStamp[i] == stamp) return;
            _pickStamp[i] = stamp;
            var it = s.Items[i];
            if (it.Hidden || !MeshViewport.CategoryVisible(it)) return;
            if (RayHitsSphere(n, dir, it.WorldCenter, it.WorldRadius, out float tHit) && tHit < bestT)
            {
                bestT = tHit;
                best = i;
            }
        }

        const float cell = 8000f;
        const float maxTravel = 8000000f;
        int ix = (int)MathF.Floor(n.X / cell);
        int iy = (int)MathF.Floor(n.Y / cell);
        int stepX = dir.X >= 0f ? 1 : -1;
        int stepY = dir.Y >= 0f ? 1 : -1;
        float tDeltaX = MathF.Abs(dir.X) < 1e-8f ? float.MaxValue : cell / MathF.Abs(dir.X);
        float tDeltaY = MathF.Abs(dir.Y) < 1e-8f ? float.MaxValue : cell / MathF.Abs(dir.Y);
        float nextBorderX = (dir.X >= 0f ? (ix + 1) : ix) * cell;
        float nextBorderY = (dir.Y >= 0f ? (iy + 1) : iy) * cell;
        float tMaxX = MathF.Abs(dir.X) < 1e-8f ? float.MaxValue : (nextBorderX - n.X) / dir.X;
        float tMaxY = MathF.Abs(dir.Y) < 1e-8f ? float.MaxValue : (nextBorderY - n.Y) / dir.Y;
        float traveled = 0f;
        for (int steps = 0; steps < 4096 && traveled <= maxTravel; steps++)
        {
            if (_pickGrid.TryGetValue(((long)ix << 32) ^ (uint)iy, out var bucket))
            {
                for (int b = 0; b < bucket.Count; b++) Consider(bucket[b]);
            }
            if (steps > 0 && tMaxX > maxTravel && tMaxY > maxTravel) break;
            if (tMaxX < tMaxY)
            {
                ix += stepX;
                traveled = tMaxX;
                tMaxX += tDeltaX;
            }
            else
            {
                iy += stepY;
                traveled = tMaxY;
                tMaxY += tDeltaY;
            }
        }
        for (int i = 0; i < _pickLoose.Count; i++) Consider(_pickLoose[i]);
        if (best < 0)
        {
            for (int i = 0; i < _pickGround.Count; i++) Consider(_pickGround[i]);
        }
        return best;
    }

    private static int _pickEpoch = -1;
    private static int _pickBuiltEpoch;
    private static LoadedScene? _pickScene;
    private static int _pickCount;
    private static readonly Dictionary<long, List<int>> _pickGrid = new();
    private static readonly List<int> _pickLoose = new();
    private static readonly List<int> _pickGround = new();
    private static int[] _pickStamp = Array.Empty<int>();
    private static int _pickStampId;

    private static void EnsurePickGrid(LoadedScene s)
    {
        if (ReferenceEquals(_pickScene, s) && _pickCount == s.Items.Count && _pickBuiltEpoch == _pickEpoch) return;
        _pickGrid.Clear();
        _pickLoose.Clear();
        _pickGround.Clear();
        _pickScene = s;
        _pickCount = s.Items.Count;
        _pickBuiltEpoch = _pickEpoch;
        const float cell = 8000f;
        for (int i = 0; i < s.Items.Count; i++)
        {
            var it = s.Items[i];
            if (it.Terrain || it.Water)
            {
                _pickGround.Add(i);
                continue;
            }
            float r = it.WorldRadius;
            if (r > cell)
            {
                _pickLoose.Add(i);
                continue;
            }
            var c = it.WorldCenter;
            int x0 = (int)MathF.Floor((c.X - r) / cell);
            int x1 = (int)MathF.Floor((c.X + r) / cell);
            int y0 = (int)MathF.Floor((c.Y - r) / cell);
            int y1 = (int)MathF.Floor((c.Y + r) / cell);
            for (int gx = x0; gx <= x1; gx++)
            {
                for (int gy = y0; gy <= y1; gy++)
                {
                    long key = ((long)gx << 32) ^ (uint)gy;
                    if (!_pickGrid.TryGetValue(key, out var list))
                    {
                        list = new List<int>(4);
                        _pickGrid[key] = list;
                    }
                    list.Add(i);
                }
            }
        }
    }

    private static bool RayHitsSphere(Vector3 origin, Vector3 dir, Vector3 center, float radius, out float tHit)
    {
        tHit = 0;
        Vector3 oc = origin - center;
        float b = Vector3.Dot(oc, dir);
        float c = Vector3.Dot(oc, oc) - radius * radius;
        float h = b*b - c;
        if (h < 0) return false;
        float t = -b - MathF.Sqrt(h);
        if (t < 0) t = -b + MathF.Sqrt(h);
        if (t < 0) return false;
        tHit = t;
        return true;
    }

    private readonly ID3D11Device1 _device;
    private readonly ShaderPipeline _pipeline = null!;
    private readonly MatrixBuffer _transform = null!;
    private readonly ID3D11Buffer _materialCb = null!;
    private readonly ID3D11SamplerState _sampler = null!;
    private readonly ID3D11BlendState _alphaBlend = null!;
    private readonly ID3D11RasterizerState _rsSolid = null!;
    private readonly ID3D11RasterizerState _rsWater = null!;
    private readonly ID3D11RasterizerState _rsWire = null!;
    private ID3D11Texture2D _tex = null!;
    private ID3D11ShaderResourceView _srv = null!;
    private ID3D11Texture2D _whiteTex = null!;
    private ID3D11ShaderResourceView _whiteSrv = null!;
    private readonly List<GpuSub> _gpu = new();
    private readonly Dictionary<int, GpuItem> _sceneGpu = new();
    private readonly Dictionary<(int verts, int indices), GpuSub> _sharedGeom = new();
    private readonly Dictionary<int, (ID3D11Texture2D tex, ID3D11ShaderResourceView srv)> _srvCache = new();
    private LoadedMeshData? _current;
    private LoadedScene? _currentScene;
    private long _frameNo;
    private const float GridCell = 8000f;
    private const int UploadBudget = 48;
    private const int SmallUploadBudget = 16;
    private const int TerrainUploadBudget = 24;
    private const int MaxResidentGpuItems = 1000;
    private readonly Dictionary<long, List<int>> _grid = new();
    private readonly List<int> _oversized = new();
    private readonly List<int> _terrain = new();
    private readonly List<Vector3> _terrainMin = new();
    private readonly List<Vector3> _terrainMax = new();
    private readonly List<int> _water = new();
    private readonly List<int> _loose = new();
    private readonly List<int> _cellPending = new();
    private Vector3 _streamEye;
    private Vector3 _streamLook = new Vector3(-1f, 0f, 0f);
    private float _streamRadius = SceneCulling.Radius;
    private readonly List<int> _visibleIdx = new();
    private readonly List<int> _evict = new();
    private readonly (int idx, float dist)[] _uploadBest = new (int, float)[UploadBudget];
    private readonly (int idx, float dist)[] _smallBest = new (int, float)[SmallUploadBudget];
    private readonly (int idx, float dist)[] _terrainBest = new (int, float)[TerrainUploadBudget];
    private int _bestCount;
    private int _smallCount;
    private int _terrainBestCount;
    public LoadedMeshRenderer(ID3D11Device1 device)
    {
        _device = device;
        try
        {
            _pipeline = ShaderPipeline.Create(device, "Cube.hlsl", VertexPositionNormalTexture.InputElements);
            _transform = new MatrixBuffer(device);
            _materialCb = device.CreateConstantBuffer<MaterialCb>();
            _sampler = device.CreateSamplerState(new SamplerDescription
            {
                Filter = Filter.Anisotropic,
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                MaxAnisotropy = 16,
                MipLODBias = 0f,
                ComparisonFunc = ComparisonFunction.Never,
                MinLOD = 0,
                // Lower mips blur the picture and turn alpha cards into white blobs.
                MaxLOD = 0f
            });
            var bd = new BlendDescription();
            bd.RenderTarget[0] = new RenderTargetBlendDescription
            {
                BlendEnable = true,
                SourceBlend = Blend.SourceAlpha,
                DestinationBlend = Blend.InverseSourceAlpha,
                BlendOperation = BlendOperation.Add,
                SourceBlendAlpha = Blend.One,
                DestinationBlendAlpha = Blend.InverseSourceAlpha,
                BlendOperationAlpha = BlendOperation.Add,
                RenderTargetWriteMask = ColorWriteEnable.All
            };
            _alphaBlend = device.CreateBlendState(bd);
            _rsSolid = device.CreateRasterizerState(new RasterizerDescription { CullMode = CullMode.None, FillMode = FillMode.Solid, DepthClipEnable = true });
            _rsWater = device.CreateRasterizerState(new RasterizerDescription { CullMode = CullMode.None, FillMode = FillMode.Solid, DepthClipEnable = true, DepthBias = -8, SlopeScaledDepthBias = -1f });
            _rsWire = device.CreateRasterizerState(new RasterizerDescription { CullMode = CullMode.None, FillMode = FillMode.Wireframe, DepthClipEnable = true, DepthBias = -1000, DepthBiasClamp = 0.0f, SlopeScaledDepthBias = -1.0f });
            _tex = CreateCheckerboard(device);
            _srv = device.CreateShaderResourceView(_tex);
            _whiteTex = CreateSolid(device, new Color(0xFFFFFFFF));
            _whiteSrv = device.CreateShaderResourceView(_whiteTex);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Draw(in SceneFrame frame, ISceneVisibility visibility)
    {
        if (!visibility.IsVisible(Cmd)) return;
        var sceneCtx = (visibility as SceneState)?.Context ?? MeshViewport.ActiveContext;
        LoadedMeshData? pendingMesh;
        LoadedScene? pendingScene;
        byte[]? pendingDds;
        bool pendingClear;
        int dirtyItem;
        lock (sceneCtx.Sync) { pendingMesh = sceneCtx.PendingMesh; sceneCtx.PendingMesh = null; pendingScene = sceneCtx.PendingScene; sceneCtx.PendingScene = null; pendingDds = sceneCtx.PendingDds; sceneCtx.PendingDds = null; pendingClear = sceneCtx.PendingClear; sceneCtx.PendingClear = false; dirtyItem = sceneCtx.PendingVertexItem; sceneCtx.PendingVertexItem = -1; }
        if (pendingClear) { ClearGpu(); ClearScene(); _current = null; _currentScene = null; }
        if (pendingScene != null) { UploadScene(pendingScene); _currentScene = pendingScene; _current = null; }
        else if (pendingMesh != null) { Upload(pendingMesh); _current = pendingMesh; _currentScene = null; }
        else if (dirtyItem >= 0) UpdateItemVertices(frame.Context, dirtyItem);
        if (pendingDds != null) UploadTexture(pendingDds);

        var ctx = frame.Context;
        var cam = frame.Camera;
        float aspect = frame.Aspect;
        _frameNo++;

        _pipeline.Bind(ctx);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.VSSetConstantBuffer(0, _transform.Buffer);
        ctx.PSSetSampler(0, _sampler);

        Matrix4x4 relVp = cam.RelativeViewProjection(aspect, out Vector3 eye);
        Matrix4x4 eyeShift = Matrix4x4.CreateTranslation(-eye);
        if (_currentScene != null && _currentScene.Items.Count > 0)
            CollectVisible(cam);

        void DrawGpuItem(int index, GpuItem gi, bool wireOverlay)
        {
            var item = _currentScene!.Items[index];
            if (item.Hidden || !MeshViewport.CategoryVisible(item)) return;
            gi.LastUsedFrame = _frameNo;
            _transform.Write(ctx, item.Transform * eyeShift * relVp);
            for (int j = 0; j < gi.Subs.Count; j++)
            {
                var g = gi.Subs[j];
                ctx.OMSetBlendState(g.Alpha ? _alphaBlend : null);
                if (!wireOverlay)
                    WriteMaterial(ctx, Vector4.Zero, g.Cutoff, g.Alpha);
                var srv = MeshViewport.ShowTextures ? (g.Srv ?? gi.Srv ?? _srv) : _srv;
                ctx.PSSetShaderResource(0, srv);
                ctx.PSSetShaderResource(1, MeshViewport.ShowTextures ? (g.SpecSrv ?? _whiteSrv) : _whiteSrv);
                ctx.IASetVertexBuffer(0, g.VB, (uint)VertexPositionNormalTexture.SizeInBytes);
                ctx.IASetIndexBuffer(g.IB, Format.R32_UInt, 0);
                ctx.DrawIndexed(g.IndexCount, 0, 0);
            }
        }

        void DrawPass(bool wireOverlay)
        {
            ctx.RSSetState(wireOverlay ? _rsWire : _rsSolid);
            bool waterState = false;
            WriteMaterial(ctx, wireOverlay ? new Vector4(1f, 0.15f, 0.15f, 1f) : Vector4.Zero, 0.02f);
            if (_currentScene != null && _currentScene.Items.Count > 0)
            {
                for (int n = 0; n < _visibleIdx.Count; n++)
                {
                    int i = _visibleIdx[n];
                    if (_sceneGpu.TryGetValue(i, out var gi))
                    {
                        bool water = !wireOverlay && _currentScene.Items[i].Water;
                        if (water != waterState) { ctx.RSSetState(water ? _rsWater : _rsSolid); waterState = water; }
                        DrawGpuItem(i, gi, wireOverlay);
                    }
                }

                void DrawPending((int idx, float dist)[] best, int count)
                {
                    if (wireOverlay || count <= 0) return;
                    Array.Sort(best, 0, count, Comparer<(int idx, float dist)>.Create((a, b) => a.dist.CompareTo(b.dist)));
                    for (int k = 0; k < count; k++)
                    {
                        int idx = best[k].idx;
                        if (_sceneGpu.ContainsKey(idx)) continue;
                        var gi = EnsureSceneGpuItem(_currentScene, idx);
                        if (gi == null) continue;
                        bool water = _currentScene.Items[idx].Water;
                        if (water != waterState) { ctx.RSSetState(water ? _rsWater : _rsSolid); waterState = water; }
                        DrawGpuItem(idx, gi, wireOverlay);
                    }
                }
                DrawPending(_uploadBest, _bestCount);
                DrawPending(_smallBest, _smallCount);
                DrawPending(_terrainBest, _terrainBestCount);
                if (!wireOverlay)
                {
                    for (int k = 0; k < _cellPending.Count; k++)
                    {
                        int idx = _cellPending[k];
                        if (_sceneGpu.ContainsKey(idx)) continue;
                        var uploaded = EnsureSceneGpuItem(_currentScene, idx);
                        if (uploaded == null) continue;
                        bool waterItem = _currentScene.Items[idx].Water;
                        if (waterItem != waterState) { ctx.RSSetState(waterItem ? _rsWater : _rsSolid); waterState = waterItem; }
                        DrawGpuItem(idx, uploaded, false);
                    }
                }
                if (!wireOverlay) EvictHidden();
            }
            else if (_gpu.Count > 0)
            {
                _transform.Write(ctx, eyeShift * relVp);
                for (int i = 0; i < _gpu.Count; i++)
                {
                    var g = _gpu[i];
                    ctx.OMSetBlendState(g.Alpha ? _alphaBlend : null);
                    if (!wireOverlay)
                        WriteMaterial(ctx, Vector4.Zero, g.Cutoff, g.Alpha);
                    ctx.PSSetShaderResource(0, MeshViewport.ShowTextures ? (g.Srv ?? _srv) : _srv);
                    ctx.PSSetShaderResource(1, MeshViewport.ShowTextures ? (g.SpecSrv ?? _whiteSrv) : _whiteSrv);
                    ctx.IASetVertexBuffer(0, g.VB, (uint)VertexPositionNormalTexture.SizeInBytes);
                    ctx.IASetIndexBuffer(g.IB, Format.R32_UInt, 0);
                    ctx.DrawIndexed(g.IndexCount, 0, 0);
                }
            }
            ctx.OMSetBlendState(null);
        }

        DrawPass(false);
        if (MeshViewport.ShowWireframe)
            DrawPass(true);
    }

    private void CollectVisible(CameraSettings cam)
    {
        _visibleIdx.Clear();
        _cellPending.Clear();
        _bestCount = 0;
        _smallCount = 0;
        _terrainBestCount = 0;
        var scene = _currentScene;
        if (scene == null) return;
        if (_grid.Count == 0 && _oversized.Count == 0 && _terrain.Count == 0 && _loose.Count == 0 && _water.Count == 0)
            BuildGrid(scene);
        Vector3 eye = cam.GetEye();
        Vector3 look = SceneCulling.Look(cam, eye);
        _streamEye = eye;
        _streamLook = look;
        _streamRadius = SceneCulling.Radius;
        for (int i = 0; i < _terrain.Count; i++)
            ConsiderTerrain(scene, _terrain[i], eye);
        for (int i = 0; i < _water.Count; i++)
            QueuePinned(scene, _water[i]);
        CollectView(scene, eye, look, _streamRadius);
    }

    /// <summary>
    /// Sector objects in front of the camera. The grid is still a disk, but a cell is opened
    /// only when it sits in the view wedge or the near bubble, so the back of the disk is not walked.
    /// Small meshes stop at SmallObjectReach. A house uses the slider distance.
    /// </summary>
    private void CollectView(LoadedScene scene, Vector3 eye, Vector3 look, float radius)
    {
        float reach = radius + GridCell;
        int x0 = (int)MathF.Floor((eye.X - reach) / GridCell);
        int x1 = (int)MathF.Floor((eye.X + reach) / GridCell);
        int y0 = (int)MathF.Floor((eye.Y - reach) / GridCell);
        int y1 = (int)MathF.Floor((eye.Y + reach) / GridCell);
        const int spanCap = 512;
        if (x1 - x0 > spanCap) { int mid = (int)MathF.Floor(eye.X / GridCell); x0 = mid - spanCap / 2; x1 = mid + spanCap / 2; }
        if (y1 - y0 > spanCap) { int mid = (int)MathF.Floor(eye.Y / GridCell); y0 = mid - spanCap / 2; y1 = mid + spanCap / 2; }
        float lh = MathF.Sqrt(look.X * look.X + look.Y * look.Y);
        bool flat = lh >= 0.2f;
        float inv = flat ? 1f / lh : 0f;
        float lx = look.X * inv;
        float ly = look.Y * inv;
        float coneTan = MathF.Tan(SceneCulling.ViewHalfAngle);
        float bubble = SceneCulling.NearBubble + GridCell;
        float bubble2 = bubble * bubble;
        float pad = SceneCulling.ExtentSlack + GridCell;
        for (int x = x0; x <= x1; x++)
        {
            float cx = (x + 0.5f) * GridCell;
            float dx = cx - eye.X;
            for (int y = y0; y <= y1; y++)
            {
                float cy = (y + 0.5f) * GridCell;
                float dy = cy - eye.Y;
                float dist2 = dx * dx + dy * dy;
                if (dist2 > bubble2)
                {
                    if (!flat) continue;
                    float forward = dx * lx + dy * ly;
                    if (forward <= 0f) continue;
                    float lat2 = dist2 - forward * forward;
                    if (lat2 < 0f) lat2 = 0f;
                    float allow = forward * coneTan + pad;
                    if (lat2 > allow * allow) continue;
                }
                if (!_grid.TryGetValue(GridKey(x, y), out var bucket)) continue;
                for (int i = 0; i < bucket.Count; i++)
                    ConsiderView(scene, bucket[i], eye, look, radius);
            }
        }
        for (int i = 0; i < _oversized.Count; i++)
            ConsiderView(scene, _oversized[i], eye, look, radius);
    }

    private void ConsiderView(LoadedScene scene, int idx, Vector3 eye, Vector3 look, float radius)
    {
        if ((uint)idx >= (uint)scene.Items.Count) return;
        var item = scene.Items[idx];
        if (item.Hidden || item.Mesh == null || item.Terrain || item.Water) return;
        if (!MeshViewport.CategoryVisible(item)) return;
        Vector3 d = item.WorldCenter - eye;
        float dist2 = d.X * d.X + d.Y * d.Y + d.Z * d.Z;
        bool small = SceneCulling.IsSmallMesh(item.WorldRadius);
        if (small && dist2 > SceneCulling.SmallObjectReach * SceneCulling.SmallObjectReach) return;
        if (!SceneCulling.InView(eye, look, item.WorldCenter, radius, SceneCulling.NearBubble, SceneCulling.ViewHalfAngle)) return;
        _visibleIdx.Add(idx);
        if (_sceneGpu.ContainsKey(idx)) return;
        if (small)
            OfferUpload(idx, dist2, _smallBest, ref _smallCount, SmallUploadBudget);
        else
            OfferUpload(idx, dist2, _uploadBest, ref _bestCount, UploadBudget);
    }

    private void QueuePinned(LoadedScene scene, int idx)
    {
        if ((uint)idx >= (uint)scene.Items.Count) return;
        var item = scene.Items[idx];
        if (item.Hidden || item.Mesh == null) return;
        _visibleIdx.Add(idx);
        if (_sceneGpu.ContainsKey(idx)) return;
        _cellPending.Add(idx);
    }

    private void ConsiderTerrain(LoadedScene scene, int idx, Vector3 eye)
    {
        if ((uint)idx >= (uint)scene.Items.Count) return;
        var item = scene.Items[idx];
        if (item.Hidden || item.Mesh == null) return;
        _visibleIdx.Add(idx);
        if (_sceneGpu.ContainsKey(idx)) return;
        OfferUpload(idx, Vector3.DistanceSquared(eye, item.WorldCenter), _terrainBest, ref _terrainBestCount, TerrainUploadBudget);
    }

    private static void OfferUpload(int idx, float dist, (int idx, float dist)[] best, ref int count, int budget)
    {
        if (count < budget)
        {
            best[count++] = (idx, dist);
            return;
        }
        int worst = 0;
        for (int k = 1; k < budget; k++)
            if (best[k].dist > best[worst].dist) worst = k;
        if (dist < best[worst].dist) best[worst] = (idx, dist);
    }

    private void EvictHidden()
    {
        if (_sceneGpu.Count == 0 || _currentScene == null) return;
        _evict.Clear();
        foreach (var kv in _sceneGpu)
        {
            int idx = kv.Key;
            bool inRange = (uint)idx < (uint)_currentScene.Items.Count;
            var item = inRange ? _currentScene.Items[idx] : null;
            if (item == null || item.Hidden)
            {
                _evict.Add(idx);
                continue;
            }
            if (item.Terrain || item.Water) continue;
            if (SceneCulling.IsSmallMesh(item.WorldRadius))
            {
                Vector3 sd = item.WorldCenter - _streamEye;
                float far = SceneCulling.SmallObjectReach + 4000f;
                if (sd.X * sd.X + sd.Y * sd.Y + sd.Z * sd.Z > far * far)
                {
                    _evict.Add(idx);
                    continue;
                }
            }
            if (SceneCulling.InView(_streamEye, _streamLook, item.WorldCenter, _streamRadius + 8000f, SceneCulling.NearBubble + 5000f, SceneCulling.ViewHalfAngle + 8f * MathF.PI / 180f))
                continue;
            _evict.Add(idx);
        }
        for (int i = 0; i < _evict.Count; i++) ReleaseItem(_evict[i]);
    }

    private void BuildGrid(LoadedScene scene)
    {
        _grid.Clear();
        _oversized.Clear();
        _terrain.Clear();
        _terrainMin.Clear();
        _terrainMax.Clear();
        _water.Clear();
        _loose.Clear();
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (!item.Terrain) continue;
            _terrain.Add(i);
            WorldAabb(item, out var mn, out var mx);
            _terrainMin.Add(mn);
            _terrainMax.Add(mx);
        }
        var bins = new Dictionary<long, List<int>>();
        const float bin = 20000f;
        for (int t = 0; t < _terrain.Count; t++)
        {
            int x0 = (int)MathF.Floor(_terrainMin[t].X / bin);
            int x1 = (int)MathF.Floor(_terrainMax[t].X / bin);
            int y0 = (int)MathF.Floor(_terrainMin[t].Y / bin);
            int y1 = (int)MathF.Floor(_terrainMax[t].Y / bin);
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    long key = GridKey(x, y);
                    if (!bins.TryGetValue(key, out var list))
                    {
                        list = new List<int>(4);
                        bins[key] = list;
                    }
                    list.Add(t);
                }
            }
        }
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (item.Terrain) continue;
            if (item.Water) { _water.Add(i); continue; }
            bool inside = false;
            var c = item.WorldCenter;
            long bkey = GridKey((int)MathF.Floor(c.X / bin), (int)MathF.Floor(c.Y / bin));
            if (bins.TryGetValue(bkey, out var hits))
            {
                for (int h = 0; h < hits.Count; h++)
                {
                    int t = hits[h];
                    var mn = _terrainMin[t];
                    var mx = _terrainMax[t];
                    if (c.X >= mn.X && c.X <= mx.X && c.Y >= mn.Y && c.Y <= mx.Y && c.Z >= mn.Z - 8000f && c.Z <= mx.Z + 8000f)
                    {
                        inside = true;
                        break;
                    }
                }
            }
            if (!inside) _loose.Add(i);
            int ix = (int)MathF.Floor(c.X / GridCell);
            int iy = (int)MathF.Floor(c.Y / GridCell);
            long key = GridKey(ix, iy);
            if (!_grid.TryGetValue(key, out var bucket))
            {
                bucket = new List<int>(8);
                _grid[key] = bucket;
            }
            bucket.Add(i);
        }
    }

    private static long GridKey(int x, int y) => ((long)x << 32) ^ (uint)y;

    private static float DistToAabb(Vector3 p, Vector3 min, Vector3 max)
    {
        float dx = p.X < min.X ? min.X - p.X : (p.X > max.X ? p.X - max.X : 0f);
        float dy = p.Y < min.Y ? min.Y - p.Y : (p.Y > max.Y ? p.Y - max.Y : 0f);
        float dz = p.Z < min.Z ? min.Z - p.Z : (p.Z > max.Z ? p.Z - max.Z : 0f);
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static void WorldAabb(LoadedScene.Item it, out Vector3 min, out Vector3 max)
    {
        var lo = it.LocalMin;
        var hi = it.LocalMax;
        if ((hi - lo).LengthSquared() <= 1f)
        {
            var r = new Vector3(it.WorldRadius);
            min = it.WorldCenter - r;
            max = it.WorldCenter + r;
            return;
        }
        min = new Vector3(float.MaxValue);
        max = new Vector3(float.MinValue);
        var m = it.Transform;
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(new Vector3((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z), m);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
    }

    private void Upload(LoadedMeshData data)
    {
        ClearScene();
        ClearGpu();
        _current = data;
        int v = 0, t = 0;
        for (int i = 0; i < data.SubMeshes.Length; i++)
        {
            var sm = data.SubMeshes[i];
            if (sm.Vertices.Length == 0 || sm.Indices.Length == 0) continue;
            var g = new GpuSub();
            g.VB = _device.CreateBuffer(sm.Vertices, BindFlags.VertexBuffer);
            g.IB = _device.CreateBuffer(sm.Indices, BindFlags.IndexBuffer);
            g.IndexCount = (uint)sm.Indices.Length;
            ApplySurface(g, sm);
            if (sm.TextureDds != null && sm.TextureDds.Length > 0)
                g.Srv = GetOrCreateSrv(sm.TextureDds);
            if (sm.SpecularDds != null && sm.SpecularDds.Length > 0) g.SpecSrv = GetOrCreateSrv(sm.SpecularDds);
            _gpu.Add(g);
            v += sm.Vertices.Length;
            t += sm.Indices.Length / 3;
        }
        MeshViewport.SceneVertexCount = v;
        MeshViewport.SceneTriangleCount = t;
    }

    private void UploadScene(LoadedScene scene)
    {
        ClearGpu();
        ClearScene();
        _currentScene = scene;
        BuildGrid(scene);
        // Lazy upload: do not create GPU buffers for all items at once.
        int v = 0, t = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var mesh = scene.Items[i].Mesh;
            if (mesh == null) continue;
            for (int s = 0; s < mesh.SubMeshes.Length; s++)
            {
                var sm = mesh.SubMeshes[s];
                v += sm.Vertices.Length;
                t += sm.Indices.Length / 3;
            }
        }
        MeshViewport.SceneVertexCount = v;
        MeshViewport.SceneTriangleCount = t;
    }

    private static (int verts, int indices) GeomKey(LoadedMeshData.Sub sm) =>
        (System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(sm.Vertices),
         System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(sm.Indices));

    private GpuSub AcquireSharedGeom(LoadedMeshData.Sub sm)
    {
        var id = GeomKey(sm);
        if (_sharedGeom.TryGetValue(id, out var existing))
        {
            existing.Refs++;
            return existing;
        }
        var g = new GpuSub { Refs = 1 };
        g.VB = _device.CreateBuffer(sm.Vertices, BindFlags.VertexBuffer);
        g.IB = _device.CreateBuffer(sm.Indices, BindFlags.IndexBuffer);
        g.IndexCount = (uint)sm.Indices.Length;
        ApplySurface(g, sm);
        if (sm.TextureDds != null && sm.TextureDds.Length > 0)
            g.Srv = GetOrCreateSrv(sm.TextureDds);
        if (sm.SpecularDds != null && sm.SpecularDds.Length > 0) g.SpecSrv = GetOrCreateSrv(sm.SpecularDds);
        _sharedGeom[id] = g;
        return g;
    }

    private void ReleaseSharedGeom(GpuSub g)
    {
        if (--g.Refs > 0) return;
        (int verts, int indices)? remove = null;
        foreach (var kv in _sharedGeom)
        {
            if (ReferenceEquals(kv.Value, g)) { remove = kv.Key; break; }
        }
        if (remove != null) _sharedGeom.Remove(remove.Value);
        g.Dispose();
    }

    private void ReleaseItem(int idx)
    {
        if (!_sceneGpu.TryGetValue(idx, out var old)) return;
        for (int s = 0; s < old.Subs.Count; s++) ReleaseSharedGeom(old.Subs[s]);
        old.Subs.Clear();
        _sceneGpu.Remove(idx);
    }

    private void UpdateItemVertices(ID3D11DeviceContext1 ctx, int item)
    {
        if (_currentScene == null || item < 0 || item >= _currentScene.Items.Count) return;
        var mesh = _currentScene.Items[item].Mesh;
        if (mesh == null) return;
        for (int s = 0; s < mesh.SubMeshes.Length; s++)
        {
            var sm = mesh.SubMeshes[s];
            if (sm.Vertices.Length == 0) continue;
            if (_sharedGeom.TryGetValue(GeomKey(sm), out var g))
                ctx.UpdateSubresource(sm.Vertices, g.VB);
        }
    }

    private GpuItem? EnsureSceneGpuItem(LoadedScene scene, int i)
    {
        if (i < 0 || i >= scene.Items.Count) return null;
        if (_sceneGpu.TryGetValue(i, out var existing)) return existing;
        var item = scene.Items[i];
        if (item.Mesh == null) return null;
        var gi = new GpuItem { Transform = item.Transform };
        if (item.TextureDds != null && item.TextureDds.Length > 0)
            gi.Srv = GetOrCreateSrv(item.TextureDds);
        for (int s = 0; s < item.Mesh.SubMeshes.Length; s++)
        {
            var sm = item.Mesh.SubMeshes[s];
            if (sm.Vertices.Length == 0 || sm.Indices.Length == 0) continue;
            gi.Subs.Add(AcquireSharedGeom(sm));
        }
        _sceneGpu[i] = gi;
        return gi;
    }

    private ID3D11ShaderResourceView? GetOrCreateSrv(byte[] ddsBytes)
    {
        int key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(ddsBytes);
        if (_srvCache.TryGetValue(key, out var cached)) return cached.srv;
        try
        {
            var tex = DdsTextureLoader.LoadTexture(_device, ddsBytes);
            var srv = _device.CreateShaderResourceView(tex);
            _srvCache[key] = (tex, srv);
            return srv;
        }
        catch { return null; }
    }

    private void UploadTexture(byte[] ddsBytes)
    {
        var srv = GetOrCreateSrv(ddsBytes);
        if (srv != null) { _srv = srv; }
    }

    private void ClearGpu()
    {
        for (int i = 0; i < _gpu.Count; i++) _gpu[i].Dispose();
        _gpu.Clear();
        _current = null;
    }
    private void ClearScene()
    {
        _sceneGpu.Clear();
        foreach (var g in _sharedGeom.Values) g.Dispose();
        _sharedGeom.Clear();
        _grid.Clear();
        _oversized.Clear();
        _terrain.Clear();
        _terrainMin.Clear();
        _terrainMax.Clear();
        _water.Clear();
        _loose.Clear();
        _cellPending.Clear();
        _visibleIdx.Clear();
        _currentScene = null;
        MeshViewport.SceneVertexCount = 0;
        MeshViewport.SceneTriangleCount = 0;
    }

    private static ID3D11Texture2D CreateCheckerboard(ID3D11Device1 device)
    {
        ReadOnlySpan<Color> pixels = stackalloc Color[16]
        {
            new(0xFFCCCCCC), new(0xFF666666), new(0xFFCCCCCC), new(0xFF666666),
            new(0xFF666666), new(0xFFCCCCCC), new(0xFF666666), new(0xFFCCCCCC),
            new(0xFFCCCCCC), new(0xFF666666), new(0xFFCCCCCC), new(0xFF666666),
            new(0xFF666666), new(0xFFCCCCCC), new(0xFF666666), new(0xFFCCCCCC),
        };
        return device.CreateTexture2D(pixels, Format.R8G8B8A8_UNorm, 4, 4);
    }
    private static ID3D11Texture2D CreateSolid(ID3D11Device1 device, Color c)
    {
        ReadOnlySpan<Color> pixels = stackalloc Color[4] { c, c, c, c };
        return device.CreateTexture2D(pixels, Format.R8G8B8A8_UNorm, 2, 2);
    }

    private struct MaterialCb
    {
        public Vector4 Overlay;
        public Vector4 Extra;
    }

    // Alpha cards blend. Everything else stays opaque diffuse, even if the DDS has an alpha channel.
    private static void ApplySurface(GpuSub g, LoadedMeshData.Sub sm)
    {
        g.Unlit = false;
        g.Cutoff = 0f;
        g.Alpha = sm.AlphaBlend || IsAlphaCard(sm.MaterialName) || IsAlphaCard(sm.DiffuseTextureName);
    }

    private static bool IsAlphaCard(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.ToLowerInvariant();
        return n.Contains("spider") || n.Contains("decal") || n.Contains("plant_root")
            || n.Contains("grass") || n.Contains("fern") || n.Contains("reed")
            || n.Contains("wheat") || n.Contains("leaf") || n.Contains("flower")
            || n.Contains("ivy") || n.Contains("vine") || n.Contains("moss")
            || n.Contains("weed") || n.Contains("herb") || n.Contains("bush")
            || n.Contains("shrub") || n.Contains("billboard")
            || n.Contains("hair") || n.Contains("lash") || n.Contains("beard")
            || n.Contains("brow") || n.Contains("mustache") || n.Contains("moustache");
    }

    private unsafe void WriteMaterial(ID3D11DeviceContext1 context, Vector4 overlay, float alphaCut, bool unlit = false)
    {
        var mapped = context.Map(_materialCb, 0, MapMode.WriteDiscard);
        *(MaterialCb*)mapped.DataPointer.ToPointer() = new MaterialCb { Overlay = overlay, Extra = new Vector4(alphaCut, unlit ? 1f : 0f, 0f, 0f) };
        context.Unmap(_materialCb, 0);
        context.PSSetConstantBuffer(1, _materialCb);
    }

    public void Dispose()
    {
        ClearGpu();
        ClearScene();
        foreach (var kv in _srvCache.Values) { kv.srv.Dispose(); kv.tex.Dispose(); }
        _srvCache.Clear();
        _whiteSrv?.Dispose();
        _whiteTex?.Dispose();
        _srv?.Dispose();
        _tex?.Dispose();
        _rsWire?.Dispose();
        _rsWater?.Dispose();
        _rsSolid?.Dispose();
        _alphaBlend?.Dispose();
        _sampler?.Dispose();
        _materialCb?.Dispose();
        _transform?.Dispose();
        _pipeline?.Dispose();
    }

    private sealed class GpuSub : IDisposable
    {
        public ID3D11Buffer VB = null!;
        public ID3D11Buffer IB = null!;
        public uint IndexCount;
        public ID3D11ShaderResourceView? Srv; // may be cached (not owned)
        public ID3D11ShaderResourceView? SpecSrv; // cached
        public bool Alpha;
        public bool Unlit;
        public float Cutoff;
        public int Refs;
        public void Dispose() { IB?.Dispose(); IB = null!; VB?.Dispose(); VB = null!; }
    }
    private sealed class GpuItem : IDisposable
    {
        public Matrix4x4 Transform = Matrix4x4.Identity;
        public readonly List<GpuSub> Subs = new List<GpuSub>();
        public ID3D11ShaderResourceView? Srv; // cached, not owned
        public long LastUsedFrame;
        public void Dispose() => Subs.Clear();
    }
}
