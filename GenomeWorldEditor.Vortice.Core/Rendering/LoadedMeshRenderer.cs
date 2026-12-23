using System.Diagnostics;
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
    /// <summary>Wire overlay for every visible mesh, including terrain and water. ShowWireframe stays selection-only.</summary>
    public static bool ShowWireframeAll { get; set; } = false;
    public static bool SectorVisible { get; set; }
    public static float SectorMinX, SectorMaxX, SectorMinZ, SectorMaxZ, SectorY;
    /// <summary>Column altitudes, render Z. SectorBase is below the ground, SectorTop is above it.</summary>
    public static float SectorBase, SectorTop;
    /// <summary>Dashed ContextBox from a .lrgeodat. Not the 100 m compiler cell.</summary>
    public static bool FootVisible { get; set; }
    public static float FootMinX, FootMaxX, FootMinZ, FootMaxZ, FootY;
    /// <summary>One geometry-layer door. East and north are the ground axes. Up is file altitude. HasUp is false for a flat floor.</summary>
    public readonly struct SectorVolume
    {
        public readonly float MinEast, MaxEast, MinNorth, MaxNorth, MinUp, MaxUp;
        public readonly bool HasUp;
        public SectorVolume(float minEast, float maxEast, float minNorth, float maxNorth, float minUp, float maxUp, bool hasUp)
        {
            MinEast = minEast; MaxEast = maxEast; MinNorth = minNorth; MaxNorth = maxNorth;
            MinUp = minUp; MaxUp = maxUp; HasUp = hasUp;
        }
    }
    static SectorVolume[] _volumes = Array.Empty<SectorVolume>();
    /// <summary>Gray dashed doors of one sector, or the single door of one .lrgeodat. Not the orange 100 m column.</summary>
    public static SectorVolume[] Volumes => _volumes;
    public static int VolumeEpoch { get; private set; }
    public static void SetVolumes(SectorVolume[]? boxes)
    {
        _volumes = boxes ?? Array.Empty<SectorVolume>();
        VolumeEpoch++;
    }
    public static void ClearVolumes()
    {
        if (_volumes.Length == 0) return;
        _volumes = Array.Empty<SectorVolume>();
        VolumeEpoch++;
    }
    static SectorVolume[] _worldVolumes = Array.Empty<SectorVolume>();
    /// <summary>Every ContextBox of the open world. Independent of the one-sector door list and the 100 m column.</summary>
    public static SectorVolume[] WorldVolumes => _worldVolumes;
    public static void SetWorldVolumes(SectorVolume[]? boxes)
    {
        _worldVolumes = boxes ?? Array.Empty<SectorVolume>();
        VolumeEpoch++;
    }
    public static void ClearWorldVolumes()
    {
        if (_worldVolumes.Length == 0) return;
        _worldVolumes = Array.Empty<SectorVolume>();
        VolumeEpoch++;
    }
    /// <summary>Create-sector cube. Face arrows draw and pick only while this is set. The box is Volumes[0].</summary>
    public static bool DoorEdit { get; set; }
    /// <summary>Sector-face arrows only. The object gizmo stays hidden when the world gizmo was off.</summary>
    public static bool SectorGizmoOnly { get; set; }
    /// <summary>0 west, 1 east, 2 south, 3 north, 4 bottom, 5 top.</summary>
    public static int ActiveDoorFace { get; set; } = -1;
    /// <summary>Outward axis of one face of the create-sector cube. Render X is east, Y is north, Z is altitude.</summary>
    public static bool DoorFace(int face, out Vector3 origin, out Vector3 axis)
    {
        origin = Vector3.Zero;
        axis = Vector3.UnitX;
        if ((uint)face > 5 || _volumes.Length == 0) return false;
        var v = _volumes[0];
        float mx = (v.MinEast + v.MaxEast) * 0.5f;
        float mn = (v.MinNorth + v.MaxNorth) * 0.5f;
        float mu = (v.MinUp + v.MaxUp) * 0.5f;
        switch (face)
        {
            case 0: origin = new Vector3(v.MinEast, mn, mu); axis = -Vector3.UnitX; break;
            case 1: origin = new Vector3(v.MaxEast, mn, mu); axis = Vector3.UnitX; break;
            case 2: origin = new Vector3(mx, v.MinNorth, mu); axis = -Vector3.UnitY; break;
            case 3: origin = new Vector3(mx, v.MaxNorth, mu); axis = Vector3.UnitY; break;
            case 4: origin = new Vector3(mx, mn, v.MinUp); axis = -Vector3.UnitZ; break;
            default: origin = new Vector3(mx, mn, v.MaxUp); axis = Vector3.UnitZ; break;
        }
        return true;
    }
    /// <summary>Nav zone fill, path lines, and yellow column freepoints. Not the 100 m cell and not the lrgeo footprint.</summary>
    public static bool NavVisible { get; set; }
    public static bool NavReady { get; private set; }
    public static int NavEpoch { get; private set; }
    public static Vector3[] NavFill { get; private set; } = Array.Empty<Vector3>();
    public static Vector3[] NavEdges { get; private set; } = Array.Empty<Vector3>();
    public static Vector3[] NavPaths { get; private set; } = Array.Empty<Vector3>();
    public static Vector3[] NavMarks { get; private set; } = Array.Empty<Vector3>();
    public static Vector3[] NavSelectedEdges { get; private set; } = Array.Empty<Vector3>();

    public static void SetNavSelection(Vector3[]? polygon)
    {
        if (polygon == null || polygon.Length < 3)
        {
            NavSelectedEdges = Array.Empty<Vector3>();
        }
        else
        {
            var edges = new Vector3[polygon.Length * 2];
            for (int i = 0; i < polygon.Length; i++)
            {
                edges[i * 2] = polygon[i];
                edges[i * 2 + 1] = polygon[(i + 1) % polygon.Length];
            }
            NavSelectedEdges = edges;
        }
        NavReady = true;
        NavEpoch++;
    }

    public static void SetNav(Vector3[]? fill, Vector3[]? edges, Vector3[]? paths, Vector3[]? marks)
    {
        NavFill = fill ?? Array.Empty<Vector3>();
        NavEdges = edges ?? Array.Empty<Vector3>();
        NavPaths = paths ?? Array.Empty<Vector3>();
        NavMarks = marks ?? Array.Empty<Vector3>();
        NavReady = true;
        NavEpoch++;
    }
    public static bool ShowBBox { get; set; } = false;
    /// <summary>Bodies and heads draw as orange capsules. Their meshes are not uploaded.</summary>
    public static bool ShowActorColliders { get; set; } = false;
    public const int ColliderCap = 8192;
    public static readonly int[] ColliderItems = new int[ColliderCap];
    public static int ColliderCount { get; set; }
    public static bool ShowGizmo { get; set; } = false;
    /// <summary>World-tab pictograms. Terrain and water ignore these. Tree and grass stay on until those buttons work.</summary>
    public static bool ShowActors { get; set; } = true;
    public static bool ShowNodes { get; set; } = true;
    public static bool ShowEntities { get; set; } = true;
    public static bool ShowTrees { get; set; } = true;
    public static bool ShowGrass { get; set; } = true;
    /// <summary>Proxy Level data may pick landscapes. Water stays out. Level data does not set this.</summary>
    public static bool AllowTerrainPick { get; set; }
    /// <summary>Last Pick hit, render space: X east, Y north, Z altitude.</summary>
    public static Vector3 PickPoint { get; private set; }
    public static bool PickPointValid { get; private set; }
    public static void NotePickPoint(Vector3 point)
    {
        PickPoint = point;
        PickPointValid = true;
    }
    public static void ClearPickPoint() => PickPointValid = false;
    public static float GroundY(float x, float z, float fallback = 0f) => LoadedMeshRenderer.GroundY(x, z, fallback);
    /// <summary>Altitude (render Z) of the ground under a foot. The search is not limited to a short gap.</summary>
    public static bool SupportZ(float x, float y, float footZ, float topZ, int skipIndex, out float surfaceZ) =>
        LoadedMeshRenderer.SupportZ(x, y, footZ, topZ, skipIndex, out surfaceZ);
    public static float SectorPlaneY() => LoadedMeshRenderer.SectorPlaneY();
    /// <summary>Altitude range of landscape chunks whose east/north box meets the 100 m cell.</summary>
    public static bool TerrainOverlapZ(float minX, float maxX, float minNorth, float maxNorth, out float lo, out float hi) =>
        LoadedMeshRenderer.TerrainOverlapZ(minX, maxX, minNorth, maxNorth, out lo, out hi);
    public static bool MarqueeActive { get; set; }
    public static float MarqueeX0, MarqueeY0, MarqueeX1, MarqueeY1, MarqueeW, MarqueeH;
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

    /// <summary>Bits of StreamKind that the world-tab pictograms still draw. Hidden kinds are not walked or kept on the GPU.</summary>
    public static int LiveKindMask()
    {
        int m = 1 << (int)LoadedScene.StreamKind.Other;
        if (ShowActors) m |= 1 << (int)LoadedScene.StreamKind.Actor;
        if (ShowNodes) m |= 1 << (int)LoadedScene.StreamKind.Node;
        if (ShowEntities) m |= 1 << (int)LoadedScene.StreamKind.Entity;
        if (ShowTrees) m |= 1 << (int)LoadedScene.StreamKind.Tree;
        if (ShowGrass) m |= 1 << (int)LoadedScene.StreamKind.Grass;
        return m;
    }
    public static int ActiveGizmoAxis { get; set; } = -1;
    public static int SceneVertexCount { get; internal set; }
    public static int SceneTriangleCount { get; internal set; }
    public static ViewportContext ActiveContext { get; set; } = new();

    public static void SetMesh(LoadedMeshData? data) => LoadedMeshRenderer.SetMesh(data);
    public static void InvalidateItemVertices(int itemIndex) => LoadedMeshRenderer.InvalidateItemVertices(itemIndex);
    public static void SetTextureDds(byte[]? ddsBytes) => LoadedMeshRenderer.SetTextureDds(ddsBytes);
    public static void SetScene(LoadedScene? scene) => LoadedMeshRenderer.SetScene(scene);
    public static void NoteSceneGrew() => LoadedMeshRenderer.NoteSceneGrew();
    public static void NotePickDirty() => LoadedMeshRenderer.NotePickDirty();
    public static void NoteItemRemoved(int index) => LoadedMeshRenderer.NoteStructure(index, false);
    public static void NoteItemInserted(int index) => LoadedMeshRenderer.NoteStructure(index, true);
    public static bool ViewRay(float sx, float sy, float width, float height, CameraSettings cam, out Vector3 origin, out Vector3 dir)
        => LoadedMeshRenderer.ViewRay(sx, sy, width, height, cam, out origin, out dir);
    public static LoadedScene? CurrentScene => LoadedMeshRenderer.CurrentScene;
    public static int Pick(float sx, float sy, float width, float height, CameraSettings cam, bool preferFree = false) => LoadedMeshRenderer.Pick(sx, sy, width, height, cam, preferFree);
    public static void Select(int index) => LoadedMeshRenderer.Select(index);
    public static void ToggleSelect(int index) => LoadedMeshRenderer.ToggleSelect(index);
    public static void SelectSet(System.Collections.Generic.IReadOnlyList<int> indices) => LoadedMeshRenderer.SelectSet(indices);
    public static int[] PickRect(float x0, float y0, float x1, float y1, float width, float height, CameraSettings cam) => LoadedMeshRenderer.PickRect(x0, y0, x1, y1, width, height, cam);
    public static System.Numerics.Vector3 SelectionAnchor()
    {
        var s = CurrentScene;
        return s == null ? System.Numerics.Vector3.Zero : LoadedMeshRenderer.SelectionAnchor(s);
    }
    public static int[] SelectedIndices() => LoadedMeshRenderer.SelectedIndices();
    public static bool CanGroupSelect(LoadedScene.Item it) => LoadedMeshRenderer.CanGroupSelect(it);
    public static float DragEyeDistance(CameraSettings cam)
    {
        var s = CurrentScene;
        return s == null ? 50f : LoadedMeshRenderer.DragEyeDistance(cam, s);
    }
    public static bool DrawsCollider(LoadedScene.Item it) => LoadedMeshRenderer.DrawsCollider(it);
    public static void FocusSelected(CameraSettings cam) => LoadedMeshRenderer.FocusSelected(cam);
    public static void MoveSelected(System.Numerics.Vector3 delta) => LoadedMeshRenderer.MoveSelected(delta);
    public static void RotateSelected(int axis, float radians) => LoadedMeshRenderer.RotateSelected(axis, radians);
    public static void ScaleSelected(int axis, float factor) => LoadedMeshRenderer.ScaleSelected(axis, factor);
    public static int PickGizmoAxis(float sx, float sy, float width, float height, CameraSettings cam) => LoadedMeshRenderer.PickGizmoAxis(sx, sy, width, height, cam);
    public static int PickDoorFace(float sx, float sy, float width, float height, CameraSettings cam) => LoadedMeshRenderer.PickDoorFace(sx, sy, width, height, cam);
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
        public float[]? BlendNormals;
        public byte[]? BlendWeights;
        public float[][]? BlendUvs;
        public TerrainBlendData? TerrainBlend;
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
        /// <summary>Replacement gCNavigation_PS point GUIDs. Empty leaves the file value. Save writes them onto this item's entity.</summary>
        public string BindWork = string.Empty;
        public string BindRelax = string.Empty;
        public string BindSleep = string.Empty;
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
        /// <summary>Copied or placed in this session. Save Sector writes a new entity into the sector file.</summary>
        public bool Inserted;
        /// <summary>Sector entity this paste was copied from. Save clones that entity, collision included.</summary>
        public string DonorGuid = string.Empty;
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

    private Dictionary<string, List<int>>? _sourceIndex;
    private int _sourceIndexCount = -1;

    public void InvalidateSourceIndex()
    {
        _sourceIndex = null;
        _sourceIndexCount = -1;
    }

    public void BuildSourceIndex()
    {
        var index = new Dictionary<string, List<int>>(
            StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < Items.Count; i++)
        {
            var item = Items[i];

            if (item == null ||
                string.IsNullOrEmpty(item.SourceFile))
                continue;

            if (!index.TryGetValue(item.SourceFile, out var indices))
            {
                indices = new List<int>();
                index.Add(item.SourceFile, indices);
            }

            indices.Add(i);
        }

        _sourceIndex = index;
        _sourceIndexCount = Items.Count;
    }

    public IReadOnlyList<int> GetSourceIndices(string sourceFile)
    {
        if (string.IsNullOrEmpty(sourceFile))
            return Array.Empty<int>();

        if (_sourceIndex == null ||
            _sourceIndexCount != Items.Count)
        {
            BuildSourceIndex();
        }

        if (_sourceIndex!.TryGetValue(sourceFile, out var indices))
            return indices;

        return Array.Empty<int>();
    }

    public Vector3 Center;
    public float Radius = 1f;
    public int SelectedIndex = -1;
    /// <summary>Multi-selection. SelectedIndex is the last item in this list, or -1 when it is empty.</summary>
    public readonly List<int> Selected = new List<int>();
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
        var vctx = Ctx;

        lock (vctx.Sync)
        {
            scene?.InvalidateSourceIndex();

            vctx.PendingScene = scene;
            vctx.PendingMesh = null;
            vctx.Scene = scene;
            vctx.PendingClear = scene == null;
            vctx.PendingVertexItem = -1;
        }
    }

    /// <summary>The scene list grew by append. Rebuild the spatial grid without dropping GPU buffers.</summary>
    public static void NoteSceneGrew()
    {
        var perf = Stopwatch.StartNew();
        var vctx = Ctx;

        lock (vctx.Sync)
        {
            vctx.Scene?.InvalidateSourceIndex();
            vctx.PendingGrid = true;
            if (vctx.Scene != null) AppendPickItems(vctx.Scene);
        }
        RenderPerf.Note("NoteSceneGrew", perf);
    }

    public static void NotePickDirty()
    {
        var perf = Stopwatch.StartNew();
        _pickEpoch++;
        RenderPerf.Note("NotePickDirty", perf);
    }

    public static void NoteStructure(int index, bool insert)
    {
        var perf = Stopwatch.StartNew();
        var vctx = Ctx;

        lock (vctx.Sync)
        {
            vctx.Scene?.InvalidateSourceIndex();

            var edit = new ViewportContext.StructureEdit
            {
                Index = index,
                Insert = insert
            };
            if (insert && vctx.Scene != null && (uint)index < (uint)vctx.Scene.Items.Count)
            {
                var item = vctx.Scene.Items[index];
                edit.Terrain = item.Terrain;
                edit.Water = item.Water;
                edit.Center = item.WorldCenter;
                edit.Radius = item.WorldRadius;
                edit.Kind = (byte)item.Kind;
                edit.Captured = true;
            }
            vctx.PendingStructure.Add(edit);
            vctx.PendingGrid = true;
            if (insert)
            {
                for (int m = 0; m < vctx.PendingMoved.Count; m++)
                    if (vctx.PendingMoved[m] >= index) vctx.PendingMoved[m]++;
            }
            else
            {
                for (int m = vctx.PendingMoved.Count - 1; m >= 0; m--)
                {
                    if (vctx.PendingMoved[m] == index) vctx.PendingMoved.RemoveAt(m);
                    else if (vctx.PendingMoved[m] > index) vctx.PendingMoved[m]--;
                }
            }
            if (vctx.Scene != null) ApplyPickStructure(vctx.Scene, edit);
        }

        _pickEpoch++;
        if (_pickScene != null) _pickBuiltEpoch = _pickEpoch;
        RenderPerf.Note("NoteStructure index=" + index + " insert=" + insert, perf);
    }

    public static bool ViewRay(float sx, float sy, float width, float height, CameraSettings cam, out Vector3 origin, out Vector3 dir)
    {
        origin = default;
        dir = default;
        if (width <= 1f || height <= 1f) return false;
        float x = 2f * sx / width - 1f;
        float y = 1f - 2f * sy / height;
        var vp = cam.RelativeViewProjection(width / height, out Vector3 eye);
        if (!Matrix4x4.Invert(vp, out var inv)) return false;
        var near = Vector4.Transform(new Vector4(x, y, 0f, 1f), inv);
        var far = Vector4.Transform(new Vector4(x, y, 1f, 1f), inv);
        if (MathF.Abs(near.W) < 1e-8f || MathF.Abs(far.W) < 1e-8f) return false;
        Vector3 nRel = new Vector3(near.X / near.W, near.Y / near.W, near.Z / near.W);
        Vector3 fRel = new Vector3(far.X / far.W, far.Y / far.W, far.Z / far.W);
        origin = eye + nRel;
        dir = fRel - nRel;
        if (dir.LengthSquared() < 1e-8f) return false;
        dir = Vector3.Normalize(dir);
        return true;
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
        var vctx = Ctx;
        lock (vctx.Sync)
        {
            if (vctx.Scene == null) return;
            vctx.Scene.Selected.Clear();
            vctx.Scene.SelectedIndex = index;
            if (index >= 0) vctx.Scene.Selected.Add(index);
        }
    }

    public static void ToggleSelect(int index)
    {
        var vctx = Ctx;
        lock (vctx.Sync)
        {
            var s = vctx.Scene;
            if (s == null || index < 0 || index >= s.Items.Count) return;
            if (!CanGroupSelect(s.Items[index])) return;
            int at = s.Selected.IndexOf(index);
            if (at >= 0) s.Selected.RemoveAt(at);
            else s.Selected.Add(index);
            s.SelectedIndex = s.Selected.Count == 0 ? -1 : s.Selected[s.Selected.Count - 1];
        }
    }

    public static void SelectSet(IReadOnlyList<int> indices)
    {
        var vctx = Ctx;
        lock (vctx.Sync)
        {
            var s = vctx.Scene;
            if (s == null) return;
            s.Selected.Clear();
            if (indices != null)
            {
                for (int n = 0; n < indices.Count; n++)
                {
                    int i = indices[n];
                    if ((uint)i >= (uint)s.Items.Count) continue;
                    if (!CanGroupSelect(s.Items[i])) continue;
                    if (!s.Selected.Contains(i)) s.Selected.Add(i);
                }
            }
            s.SelectedIndex = s.Selected.Count == 0 ? -1 : s.Selected[s.Selected.Count - 1];
        }
    }

    public static bool CanGroupSelect(LoadedScene.Item it)
    {
        if (it == null || it.Hidden || !MeshViewport.CategoryVisible(it)) return false;
        if (IsGroundItem(it) && !MeshViewport.AllowTerrainPick) return false;
        return true;
    }

    static bool IsGroundItem(LoadedScene.Item it) =>
        it.Terrain || it.Water || it.Kind == LoadedScene.StreamKind.Grass;

    public static float DragEyeDistance(CameraSettings cam, LoadedScene s)
    {
        Vector3 eye = cam.GetEye();
        float best = float.MaxValue;
        int n = 0;
        void Take(int i)
        {
            if ((uint)i >= (uint)s.Items.Count) return;
            float d = Vector3.Distance(eye, ItemCenter(s.Items[i]));
            if (d < best) best = d;
            n++;
        }
        if (s.Selected.Count == 0)
        {
            if ((uint)s.SelectedIndex < (uint)s.Items.Count) Take(s.SelectedIndex);
        }
        else
        {
            for (int k = 0; k < s.Selected.Count; k++) Take(s.Selected[k]);
        }
        if (n == 0) best = Vector3.Distance(eye, SelectionAnchor(s));
        if (best < 50f || float.IsNaN(best) || float.IsInfinity(best)) best = 50f;
        return best;
    }

    public static bool DrawsCollider(LoadedScene.Item it)
    {
        if (it == null || it.Kind != LoadedScene.StreamKind.Actor || it.Hidden) return false;
        string file = it.SourceFile ?? "";
        if (file.EndsWith(".node", StringComparison.OrdinalIgnoreCase)) return false;
        if (DecorName(it.Name) || DecorName(file)) return false;
        return true;
    }

    static bool DecorName(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        return value.Contains("trophy", StringComparison.OrdinalIgnoreCase)
            || value.Contains("decor", StringComparison.OrdinalIgnoreCase)
            || value.Contains("pelt", StringComparison.OrdinalIgnoreCase)
            || value.Contains("mounted", StringComparison.OrdinalIgnoreCase)
            || value.Contains("taxidermy", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Average of the selected mesh centers. The gizmo length stays the eye-distance formula.</summary>
    public static Vector3 SelectionAnchor(LoadedScene s)
    {
        int n = 0;
        Vector3 a = Vector3.Zero;
        if (s.Selected.Count == 0)
        {
            if ((uint)s.SelectedIndex < (uint)s.Items.Count) return ItemCenter(s.Items[s.SelectedIndex]);
            return s.Center;
        }
        for (int k = 0; k < s.Selected.Count; k++)
        {
            int i = s.Selected[k];
            if ((uint)i >= (uint)s.Items.Count) continue;
            var it = s.Items[i];
            if (!CanGroupSelect(it)) continue;
            a += ItemCenter(it);
            n++;
        }
        if (n == 0)
        {
            if ((uint)s.SelectedIndex < (uint)s.Items.Count) return ItemCenter(s.Items[s.SelectedIndex]);
            return s.Center;
        }
        return a / n;
    }

    public static int[] SelectedIndices()
    {
        var vctx = Ctx; LoadedScene? s; lock (vctx.Sync) s = vctx.Scene;
        if (s == null) return Array.Empty<int>();
        if (s.Selected.Count == 0)
            return (uint)s.SelectedIndex < (uint)s.Items.Count ? new[] { s.SelectedIndex } : Array.Empty<int>();
        var ids = new List<int>(s.Selected.Count);
        for (int k = 0; k < s.Selected.Count; k++)
        {
            int i = s.Selected[k];
            if ((uint)i < (uint)s.Items.Count) ids.Add(i);
        }
        return ids.ToArray();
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
                float r = it.WorldRadius;
                if (!(r > 0f) || float.IsNaN(r) || r > 50000f) r = 1500f;
                cam.Distance = Math.Clamp(r * 2.2f, 200f, 40000f);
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
        Vector3 c = SelectionAnchor(s);
        float size = GizmoLength(cam, c);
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

    /// <summary>Nearest create-sector face arrow, in the same screen space as the object gizmo. -1 misses.</summary>
    public static int PickDoorFace(float sx, float sy, float width, float height, CameraSettings cam)
    {
        if (!MeshViewport.DoorEdit || MeshViewport.Volumes.Length == 0) return -1;
        int best = -1;
        float bestDist = 16f;
        for (int i = 0; i < 6; i++)
        {
            if (!MeshViewport.DoorFace(i, out Vector3 origin, out Vector3 axis)) continue;
            float size = GizmoLength(cam, origin);
            var p0 = Project(origin, width, height, cam);
            var p1 = Project(origin + axis * size, width, height, cam);
            if (p0 == null || p1 == null) continue;
            float d = DistanceToSegment(new Vector2(sx, sy), p0.Value, p1.Value);
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best;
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
        Vector3 c = SelectionAnchor(s);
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
        var vp = cam.RelativeViewProjection(aspect, out Vector3 eye);
        var clip = Vector4.Transform(new Vector4(world - eye, 1f), vp);
        if (clip.W <= 1e-4f) return null;
        var ndc = new Vector3(clip.X / clip.W, clip.Y / clip.W, clip.Z / clip.W);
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
        // Row-vector: post-multiply so delta is world space and every selected mesh follows the gizmo.
        var shift = Matrix4x4.CreateTranslation(delta);
        ApplyToSelection(s, it =>
        {
            it.Transform = it.Transform * shift;
            it.WorldCenter = ItemCenter(it);
        });
        NoteMovedSelection(s);
        _pickEpoch++;
    }

    public static void RotateSelected(int axis, float radians)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return;
        Vector3 c = SelectionAnchor(s);
        Matrix4x4 rot = axis switch {
            0 => Matrix4x4.CreateRotationX(radians),
            1 => Matrix4x4.CreateRotationY(radians),
            2 => Matrix4x4.CreateRotationZ(radians),
            _ => Matrix4x4.Identity
        };
        // Spin the whole selection around the shared center. That center itself does not move.
        var spin = Matrix4x4.CreateTranslation(-c) * rot * Matrix4x4.CreateTranslation(c);
        ApplyToSelection(s, it =>
        {
            it.Transform = it.Transform * spin;
            it.WorldCenter = ItemCenter(it);
        });
        NoteMovedSelection(s);
    }

    public static void ScaleSelected(int axis, float factor)
    {
        var vctx = Ctx; LoadedScene? s; lock(vctx.Sync) s = vctx.Scene;
        if (s == null || s.SelectedIndex < 0 || s.SelectedIndex >= s.Items.Count) return;
        if (factor < 0.01f) factor = 0.01f;
        Vector3 c = SelectionAnchor(s);
        Vector3 scale = axis switch {
            0 => new Vector3(factor, 1, 1),
            1 => new Vector3(1, factor, 1),
            2 => new Vector3(1, 1, factor),
            _ => new Vector3(factor, factor, factor)
        };
        var spin = Matrix4x4.CreateTranslation(-c) * Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(c);
        ApplyToSelection(s, it =>
        {
            it.Transform = it.Transform * spin;
            it.WorldCenter = ItemCenter(it);
        });
        NoteMovedSelection(s);
    }

    static void NoteMovedSelection(LoadedScene s)
    {
        var vctx = Ctx;
        lock (vctx.Sync)
        {
            if (s.Selected.Count == 0)
            {
                if ((uint)s.SelectedIndex < (uint)s.Items.Count) vctx.PendingMoved.Add(s.SelectedIndex);
                return;
            }
            for (int k = 0; k < s.Selected.Count; k++)
            {
                int i = s.Selected[k];
                if ((uint)i < (uint)s.Items.Count) vctx.PendingMoved.Add(i);
            }
        }
    }

    static void ApplyToSelection(LoadedScene s, Action<LoadedScene.Item> body)
    {
        if (s.Selected.Count == 0)
        {
            if ((uint)s.SelectedIndex < (uint)s.Items.Count) body(s.Items[s.SelectedIndex]);
            return;
        }
        for (int k = 0; k < s.Selected.Count; k++)
        {
            int i = s.Selected[k];
            if ((uint)i >= (uint)s.Items.Count) continue;
            body(s.Items[i]);
        }
    }

    /// <summary>Items whose centers project inside the rectangle and inside the view. Landscape, water and grass are included only while Proxy Level data picking is on.</summary>
    public static int[] PickRect(float x0, float y0, float x1, float y1, float width, float height, CameraSettings cam)
    {
        var vctx = Ctx; LoadedScene? s; lock (vctx.Sync) s = vctx.Scene;
        if (s == null || width <= 1f || height <= 1f) return Array.Empty<int>();
        float left = MathF.Min(x0, x1), right = MathF.Max(x0, x1);
        float top = MathF.Min(y0, y1), bottom = MathF.Max(y0, y1);
        if (right - left < 3f && bottom - top < 3f) return Array.Empty<int>();
        EnsurePickGrid(s);
        if (!MarqueeFootprint(left, right, top, bottom, width, height, cam, out float minX, out float maxX, out float minZ, out float maxZ))
            return Array.Empty<int>();
        const float cell = 8000f;
        int gx0 = (int)MathF.Floor(minX / cell);
        int gx1 = (int)MathF.Floor(maxX / cell);
        int gz0 = (int)MathF.Floor(minZ / cell);
        int gz1 = (int)MathF.Floor(maxZ / cell);
        const int spanCap = 64;
        if (gx1 - gx0 > spanCap) { int mid = (gx0 + gx1) / 2; gx0 = mid - spanCap / 2; gx1 = mid + spanCap / 2; }
        if (gz1 - gz0 > spanCap) { int mid = (gz0 + gz1) / 2; gz0 = mid - spanCap / 2; gz1 = mid + spanCap / 2; }
        var candidates = new List<int>();
        if (_pickStamp.Length < s.Items.Count) _pickStamp = new int[s.Items.Count];
        if (++_pickStampId == int.MaxValue) { Array.Clear(_pickStamp); _pickStampId = 1; }
        int stamp = _pickStampId;
        void Offer(int i, bool groundList)
        {
            if (candidates.Count >= 600) return;
            if ((uint)i >= (uint)s.Items.Count) return;
            if (_pickStamp[i] == stamp) return;
            _pickStamp[i] = stamp;
            var it = s.Items[i];
            if (!CanGroupSelect(it)) return;
            if (!groundList && it.WorldRadius > 80000f) return;
            if (!MarqueeOverlaps(it, left, right, top, bottom, width, height, cam)) return;
            candidates.Add(i);
        }
        for (int gx = gx0; gx <= gx1; gx++)
        {
            for (int gz = gz0; gz <= gz1; gz++)
            {
                if (!_pickGrid.TryGetValue(((long)gx << 32) ^ (uint)gz, out var bucket)) continue;
                for (int b = 0; b < bucket.Count; b++) Offer(bucket[b], false);
            }
        }
        for (int i = 0; i < _pickLoose.Count; i++)
        {
            int idx = _pickLoose[i];
            if ((uint)idx >= (uint)s.Items.Count) continue;
            var c = s.Items[idx].WorldCenter;
            float r = s.Items[idx].WorldRadius;
            if (c.X + r < minX || c.X - r > maxX || c.Z + r < minZ || c.Z - r > maxZ) continue;
            Offer(idx, false);
        }
        if (MeshViewport.AllowTerrainPick)
        {
            for (int g = 0; g < _pickGround.Count; g++) Offer(_pickGround[g], true);
        }
        // The rectangle test is the selection. A terrain-triangle occlusion pass
        // walked the landscape on the UI thread and froze the marquee.
        int take = candidates.Count < 400 ? candidates.Count : 400;
        var hits = new int[take];
        for (int n = 0; n < take; n++) hits[n] = candidates[n];
        return hits;
    }

    static bool MarqueeFootprint(float left, float right, float top, float bottom, float width, float height, CameraSettings cam, out float minX, out float maxX, out float minZ, out float maxZ)
    {
        Vector3 eye = cam.GetEye();
        float x0 = eye.X, x1 = eye.X, z0 = eye.Z, z1 = eye.Z;
        float reach = MathF.Min(MathF.Max(SceneCulling.Radius, 20000f), 180000f);
        bool any = false;
        void Take(float sx, float sy)
        {
            if (!Unproject(sx, sy, 0.05f, width, height, cam, out Vector3 near)) return;
            if (!Unproject(sx, sy, 0.85f, width, height, cam, out Vector3 far)) return;
            Vector3 dir = far - near;
            float len = dir.Length();
            if (len < 1f) return;
            dir /= len;
            Vector3 tip = near + dir * reach;
            any = true;
            if (near.X < x0) x0 = near.X; if (near.X > x1) x1 = near.X;
            if (near.Z < z0) z0 = near.Z; if (near.Z > z1) z1 = near.Z;
            if (tip.X < x0) x0 = tip.X; if (tip.X > x1) x1 = tip.X;
            if (tip.Z < z0) z0 = tip.Z; if (tip.Z > z1) z1 = tip.Z;
        }
        Take(left, top); Take(right, top); Take(left, bottom); Take(right, bottom);
        minX = x0; maxX = x1; minZ = z0; maxZ = z1;
        if (!any) return false;
        minX = x0 - 4000f; maxX = x1 + 4000f; minZ = z0 - 4000f; maxZ = z1 + 4000f;
        return true;
    }

    static bool Unproject(float sx, float sy, float depth, float width, float height, CameraSettings cam, out Vector3 world)
    {
        world = default;
        float aspect = width / MathF.Max(height, 1f);
        var vp = cam.RelativeViewProjection(aspect, out Vector3 eye);
        if (!Matrix4x4.Invert(vp, out var inv)) return false;
        float x = 2f * sx / width - 1f;
        float y = 1f - 2f * sy / height;
        var p = Vector4.Transform(new Vector4(x, y, depth, 1f), inv);
        if (MathF.Abs(p.W) < 1e-6f) return false;
        world = eye + new Vector3(p.X / p.W, p.Y / p.W, p.Z / p.W);
        return true;
    }

    static bool Occluded(LoadedScene s, Vector3 eye, Vector3 center)
    {
        Vector3 delta = center - eye;
        float dist = delta.Length();
        if (dist < 80f) return false;
        Vector3 dir = delta / dist;
        // Mesh boxes stick out past the triangles. Treating a box as a wall
        // dropped every object behind it, including ones sitting in the rectangle.
        // The landscape is still tested as triangles.
        return TerrainBlocks(s, eye, dir, dist);
    }

    // Landscape AABBs are huge, so the surface is tested as triangles on the ground
    // plane (X east, Z north). Y is up and is not a grid axis. Hits in the last
    // 150 cm belong to the object standing on the ground. A camera under the shell (a cave)
    // still selects what is on its side of the surface; a ray that crosses the shell does not.
    static bool TerrainBlocks(LoadedScene s, Vector3 eye, Vector3 dir, float dist)
    {
        const float tMin = 40f;
        float tMax = dist - 150f;
        if (tMax <= tMin) return false;
        EnsureTerrainGrid(s, eye);
        if (_terrN <= 0) return false;
        const float cell = 4000f;
        int ix = (int)MathF.Floor(eye.X / cell);
        int iz = (int)MathF.Floor(eye.Z / cell);
        int stepX = dir.X >= 0f ? 1 : -1;
        int stepZ = dir.Z >= 0f ? 1 : -1;
        float tDeltaX = MathF.Abs(dir.X) < 1e-8f ? float.MaxValue : cell / MathF.Abs(dir.X);
        float tDeltaZ = MathF.Abs(dir.Z) < 1e-8f ? float.MaxValue : cell / MathF.Abs(dir.Z);
        float nextBorderX = (dir.X >= 0f ? (ix + 1) : ix) * cell;
        float nextBorderZ = (dir.Z >= 0f ? (iz + 1) : iz) * cell;
        float tMaxX = MathF.Abs(dir.X) < 1e-8f ? float.MaxValue : (nextBorderX - eye.X) / dir.X;
        float tMaxZ = MathF.Abs(dir.Z) < 1e-8f ? float.MaxValue : (nextBorderZ - eye.Z) / dir.Z;
        float traveled = 0f;
        for (int steps = 0; steps < 96 && traveled <= tMax; steps++)
        {
            float leave = tMaxX < tMaxZ ? tMaxX : tMaxZ;
            if (leave < tMin) leave = tMin;
            long key = ((long)ix << 32) ^ (uint)iz;
            if (_terrGrid.TryGetValue(key, out var bucket) && bucket.Count > 0)
            {
                float y0 = eye.Y + dir.Y * MathF.Max(traveled, tMin);
                float y1 = eye.Y + dir.Y * MathF.Min(leave, tMax);
                float yLo = y0 < y1 ? y0 : y1;
                float yHi = y0 < y1 ? y1 : y0;
                if (yHi >= _terrMinY[key] && yLo <= _terrMaxY[key])
                {
                    for (int b = 0; b < bucket.Count; b++)
                    {
                        int ti = bucket[b];
                        if (RayTri(eye, dir, _terrA[ti], _terrB[ti], _terrC[ti], tMin, tMax, out _)) return true;
                    }
                }
            }
            if (tMaxX < tMaxZ)
            {
                ix += stepX;
                traveled = tMaxX;
                tMaxX += tDeltaX;
            }
            else
            {
                iz += stepZ;
                traveled = tMaxZ;
                tMaxZ += tDeltaZ;
            }
        }
        return false;
    }

    static bool RayTri(Vector3 origin, Vector3 dir, Vector3 v0, Vector3 v1, Vector3 v2, float tMin, float tMax, out float t)
    {
        t = 0f;
        Vector3 e1 = v1 - v0;
        Vector3 e2 = v2 - v0;
        Vector3 pvec = Vector3.Cross(dir, e2);
        float det = Vector3.Dot(e1, pvec);
        if (det > -1e-6f && det < 1e-6f) return false;
        float inv = 1f / det;
        Vector3 tvec = origin - v0;
        float u = inv * Vector3.Dot(tvec, pvec);
        if (u < 0f || u > 1f) return false;
        Vector3 qvec = Vector3.Cross(tvec, e1);
        float v = inv * Vector3.Dot(dir, qvec);
        if (v < 0f || u + v > 1f) return false;
        t = inv * Vector3.Dot(e2, qvec);
        return t >= tMin && t <= tMax;
    }

    /// <summary>Height of the landscape under a world x/z. Fallback when no triangle is hit.</summary>
    public static float GroundY(float x, float z, float fallback = 0f)
    {
        var vctx = Ctx; LoadedScene? s; lock (vctx.Sync) s = vctx.Scene;
        if (s == null) return fallback;
        Vector3 origin = new Vector3(x, 1000000f, z);
        Vector3 dir = -Vector3.UnitY;
        float best = float.NegativeInfinity;
        bool hit = false;
        int tested = 0;
        const int cap = 400000;
        for (int i = 0; i < s.Items.Count && tested < cap; i++)
        {
            var it = s.Items[i];
            if (!it.Terrain || it.Hidden || it.Mesh == null) continue;
            Vector3 c = it.WorldCenter;
            float lim = it.WorldRadius + 100f;
            if (MathF.Abs(c.X - x) > lim || MathF.Abs(c.Z - z) > lim) continue;
            var subs = it.Mesh.SubMeshes;
            if (subs == null) continue;
            for (int si = 0; si < subs.Length && tested < cap; si++)
            {
                var sm = subs[si];
                if (sm == null || sm.Vertices == null || sm.Indices == null) continue;
                var verts = sm.Vertices;
                var idx = sm.Indices;
                int ntri = idx.Length / 3;
                for (int t = 0; t < ntri && tested < cap; t++)
                {
                    tested++;
                    int i0 = (int)idx[t * 3];
                    int i1 = (int)idx[t * 3 + 1];
                    int i2 = (int)idx[t * 3 + 2];
                    if ((uint)i0 >= (uint)verts.Length || (uint)i1 >= (uint)verts.Length || (uint)i2 >= (uint)verts.Length) continue;
                    Vector3 a = Vector3.Transform(verts[i0].Position, it.Transform);
                    Vector3 b = Vector3.Transform(verts[i1].Position, it.Transform);
                    Vector3 c3 = Vector3.Transform(verts[i2].Position, it.Transform);
                    if (RayTri(origin, dir, a, b, c3, 0f, 2000000f, out float th))
                    {
                        float y = origin.Y - th;
                        if (y > best) { best = y; hit = true; }
                    }
                }
            }
        }
        return hit ? best : fallback;
    }

    /// <summary>
    /// Ground altitude under (x, y). Render Z is up. The ray covers 5 km above and below the foot,
    /// so a floating object still finds the surface. A surface in the lower half of the body is
    /// ground the foot has sunk through; a higher surface is a ceiling and is not the ground.
    /// skipIndex is the object being landed, so its own triangles are not the ground.
    /// </summary>
    public static bool SupportZ(float x, float y, float footZ, float topZ, int skipIndex, out float surfaceZ)
    {
        surfaceZ = footZ;
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(footZ)) return false;
        if (!float.IsFinite(topZ) || topZ < footZ) topZ = footZ;
        const float span = 500000f;
        var vctx = Ctx; LoadedScene? s; lock (vctx.Sync) s = vctx.Scene;
        if (s == null) return false;
        Vector3 origin = new Vector3(x, y, footZ + span);
        Vector3 dir = -Vector3.UnitZ;
        float bestBelow = float.NegativeInfinity;
        float bestAbove = float.PositiveInfinity;
        bool below = false, above = false;
        int tested = 0;
        const int cap = 250000;
        for (int i = 0; i < s.Items.Count && tested < cap; i++)
        {
            if (i == skipIndex) continue;
            var it = s.Items[i];
            if (it == null || it.Hidden || it.Water || it.Mesh == null) continue;
            if (it.Kind == LoadedScene.StreamKind.Grass || it.Template == "FreePoint") continue;
            Vector3 c = it.WorldCenter;
            float lim = it.WorldRadius + 200f;
            if (MathF.Abs(c.X - x) > lim || MathF.Abs(c.Y - y) > lim) continue;
            var subs = it.Mesh.SubMeshes;
            if (subs == null) continue;
            for (int si = 0; si < subs.Length && tested < cap; si++)
            {
                var sm = subs[si];
                if (sm == null || sm.Vertices == null || sm.Indices == null) continue;
                var verts = sm.Vertices;
                var idx = sm.Indices;
                int ntri = idx.Length / 3;
                for (int t = 0; t < ntri && tested < cap; t++)
                {
                    tested++;
                    int i0 = (int)idx[t * 3];
                    int i1 = (int)idx[t * 3 + 1];
                    int i2 = (int)idx[t * 3 + 2];
                    if ((uint)i0 >= (uint)verts.Length || (uint)i1 >= (uint)verts.Length || (uint)i2 >= (uint)verts.Length) continue;
                    Vector3 a = Vector3.Transform(verts[i0].Position, it.Transform);
                    Vector3 b = Vector3.Transform(verts[i1].Position, it.Transform);
                    Vector3 c3 = Vector3.Transform(verts[i2].Position, it.Transform);
                    if (!RayTri(origin, dir, a, b, c3, 0f, span * 2f, out float th)) continue;
                    float z = origin.Z - th;
                    if (!float.IsFinite(z) || MathF.Abs(z - footZ) > span) continue;
                    if (z <= footZ)
                    {
                        if (z > bestBelow) { bestBelow = z; below = true; }
                    }
                    else if (z < bestAbove)
                    {
                        bestAbove = z;
                        above = true;
                    }
                }
            }
        }
        float half = MathF.Max((topZ - footZ) * 0.5f, 1f);
        bool sunk = above && (bestAbove - footZ) <= half && (!below || (bestAbove - footZ) < (footZ - bestBelow));
        if (sunk) { surfaceZ = bestAbove; return true; }
        if (below) { surfaceZ = bestBelow; return true; }
        return false;
    }

    static LoadedScene? _planeScene;
    static int _planeCount;
    static float _planeY = 400f;

    /// <summary>One shared altitude for every sector column: the median landscape-chunk midpoint, plus 8 m. Render Z is up.</summary>
    public static float SectorPlaneY()
    {
        var vctx = Ctx; LoadedScene? s; lock (vctx.Sync) s = vctx.Scene;
        if (s == null) return 400f;
        if (ReferenceEquals(_planeScene, s) && _planeCount == s.Items.Count) return _planeY;
        var ys = new List<float>();
        for (int i = 0; i < s.Items.Count; i++)
        {
            var it = s.Items[i];
            if (!it.Terrain || it.Hidden) continue;
            if (!TerrainMidZ(it, out float mid)) continue;
            ys.Add(mid);
        }
        float y = 400f;
        if (ys.Count > 0)
        {
            ys.Sort();
            y = ys[ys.Count / 2] + 800f;
        }
        _planeScene = s;
        _planeCount = s.Items.Count;
        _planeY = y;
        return y;
    }

    static bool TerrainMidZ(LoadedScene.Item it, out float mid)
    {
        mid = it.WorldCenter.Z;
        if (!TerrainBounds(it, out _, out _, out _, out _, out float z0, out float z1)) return true;
        mid = (z0 + z1) * 0.5f;
        return true;
    }

    /// <summary>Render X east, Y north, Z altitude. True when the chunk box meets the cell.</summary>
    public static bool TerrainOverlapZ(float minX, float maxX, float minNorth, float maxNorth, out float lo, out float hi)
    {
        lo = 0f;
        hi = 0f;
        var vctx = Ctx; LoadedScene? s; lock (vctx.Sync) s = vctx.Scene;
        if (s == null) return false;
        float z0 = float.MaxValue, z1 = float.MinValue;
        bool any = false;
        for (int i = 0; i < s.Items.Count; i++)
        {
            var it = s.Items[i];
            if (it == null || !it.Terrain || it.Hidden) continue;
            if (!TerrainBounds(it, out float x0, out float x1, out float y0, out float y1, out float a0, out float a1)) continue;
            if (x1 < minX || x0 > maxX || y1 < minNorth || y0 > maxNorth) continue;
            if (a0 < z0) z0 = a0;
            if (a1 > z1) z1 = a1;
            any = true;
        }
        if (!any) return false;
        lo = z0;
        hi = z1;
        return true;
    }

    static bool TerrainBounds(LoadedScene.Item it, out float x0, out float x1, out float y0, out float y1, out float z0, out float z1)
    {
        var c = it.WorldCenter;
        x0 = x1 = c.X;
        y0 = y1 = c.Y;
        z0 = z1 = c.Z;
        var lo = it.LocalMin;
        var hi = it.LocalMax;
        if ((hi - lo).LengthSquared() <= 1f) return true;
        var m = it.Transform;
        bool any = false;
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(new Vector3((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z), m);
            if (!any)
            {
                x0 = x1 = p.X; y0 = y1 = p.Y; z0 = z1 = p.Z;
                any = true;
                continue;
            }
            if (p.X < x0) x0 = p.X; if (p.X > x1) x1 = p.X;
            if (p.Y < y0) y0 = p.Y; if (p.Y > y1) y1 = p.Y;
            if (p.Z < z0) z0 = p.Z; if (p.Z > z1) z1 = p.Z;
        }
        return true;
    }

    static void EnsureTerrainGrid(LoadedScene s, Vector3 eye)
    {
        const float cache = 8000f;
        const float reach = 120000f;
        const float window = reach + cache;
        const float cell = 4000f;
        int cx = (int)MathF.Floor(eye.X / cache);
        int cz = (int)MathF.Floor(eye.Z / cache);
        int ground = _pickGround.Count;
        if (ReferenceEquals(_terrScene, s) && _terrCount == s.Items.Count && _terrGround == ground && _terrCx == cx && _terrCz == cz)
            return;
        _terrScene = s;
        _terrCount = s.Items.Count;
        _terrGround = ground;
        _terrCx = cx;
        _terrCz = cz;
        _terrN = 0;
        _terrGrid.Clear();
        _terrMinY.Clear();
        _terrMaxY.Clear();
        float x0 = eye.X - window, x1 = eye.X + window, z0 = eye.Z - window, z1 = eye.Z + window;
        const int cap = 300000;
        var order = new List<(int idx, float d2)>(_pickGround.Count);
        for (int g = 0; g < _pickGround.Count; g++)
        {
            int ii = _pickGround[g];
            if ((uint)ii >= (uint)s.Items.Count) continue;
            var it = s.Items[ii];
            if (!it.Terrain || it.Hidden || it.Mesh == null) continue;
            Vector3 c = it.WorldCenter;
            float lim = window + it.WorldRadius;
            float dx = c.X - eye.X, dz = c.Z - eye.Z;
            float d2 = dx * dx + dz * dz;
            if (d2 > lim * lim) continue;
            order.Add((ii, d2));
        }
        order.Sort((a, b) => a.d2.CompareTo(b.d2));
        for (int g = 0; g < order.Count && _terrN < cap; g++)
        {
            var it = s.Items[order[g].idx];
            var subs = it.Mesh?.SubMeshes;
            if (subs == null) continue;
            for (int si = 0; si < subs.Length && _terrN < cap; si++)
            {
                var sm = subs[si];
                if (sm == null || sm.Vertices == null || sm.Indices == null) continue;
                var verts = sm.Vertices;
                var idx = sm.Indices;
                int ntri = idx.Length / 3;
                for (int t = 0; t < ntri && _terrN < cap; t++)
                {
                    int i0 = (int)idx[t * 3];
                    int i1 = (int)idx[t * 3 + 1];
                    int i2 = (int)idx[t * 3 + 2];
                    if ((uint)i0 >= (uint)verts.Length || (uint)i1 >= (uint)verts.Length || (uint)i2 >= (uint)verts.Length) continue;
                    Vector3 a = Vector3.Transform(verts[i0].Position, it.Transform);
                    Vector3 b = Vector3.Transform(verts[i1].Position, it.Transform);
                    Vector3 c3 = Vector3.Transform(verts[i2].Position, it.Transform);
                    float minX = a.X < b.X ? a.X : b.X; if (c3.X < minX) minX = c3.X;
                    float maxX = a.X > b.X ? a.X : b.X; if (c3.X > maxX) maxX = c3.X;
                    float minZ = a.Z < b.Z ? a.Z : b.Z; if (c3.Z < minZ) minZ = c3.Z;
                    float maxZ = a.Z > b.Z ? a.Z : b.Z; if (c3.Z > maxZ) maxZ = c3.Z;
                    if (maxX < x0 || minX > x1 || maxZ < z0 || minZ > z1) continue;
                    Vector3 e1 = b - a, e2 = c3 - a;
                    if (Vector3.Cross(e1, e2).LengthSquared() < 1e-4f) continue;
                    if (_terrN >= _terrA.Length)
                    {
                        int ncap = _terrA.Length == 0 ? 4096 : _terrA.Length * 2;
                        if (ncap > cap) ncap = cap;
                        if (ncap <= _terrN) return;
                        Array.Resize(ref _terrA, ncap);
                        Array.Resize(ref _terrB, ncap);
                        Array.Resize(ref _terrC, ncap);
                    }
                    int slot = _terrN++;
                    _terrA[slot] = a;
                    _terrB[slot] = b;
                    _terrC[slot] = c3;
                    int gx0 = (int)MathF.Floor(minX / cell);
                    int gx1 = (int)MathF.Floor(maxX / cell);
                    int gz0 = (int)MathF.Floor(minZ / cell);
                    int gz1 = (int)MathF.Floor(maxZ / cell);
                    if (gx1 - gx0 > 2 || gz1 - gz0 > 2)
                    {
                        gx0 = gx1 = (int)MathF.Floor((a.X + b.X + c3.X) / (3f * cell));
                        gz0 = gz1 = (int)MathF.Floor((a.Z + b.Z + c3.Z) / (3f * cell));
                    }
                    float yLo = a.Y < b.Y ? a.Y : b.Y; if (c3.Y < yLo) yLo = c3.Y;
                    float yHi = a.Y > b.Y ? a.Y : b.Y; if (c3.Y > yHi) yHi = c3.Y;
                    for (int gx = gx0; gx <= gx1; gx++)
                    {
                        for (int gz = gz0; gz <= gz1; gz++)
                        {
                            long key = ((long)gx << 32) ^ (uint)gz;
                            if (!_terrGrid.TryGetValue(key, out var list))
                            {
                                list = new List<int>();
                                _terrGrid[key] = list;
                                _terrMinY[key] = yLo;
                                _terrMaxY[key] = yHi;
                            }
                            else
                            {
                                if (yLo < _terrMinY[key]) _terrMinY[key] = yLo;
                                if (yHi > _terrMaxY[key]) _terrMaxY[key] = yHi;
                            }
                            list.Add(slot);
                        }
                    }
                }
            }
        }
    }

    static bool MarqueeOverlaps(LoadedScene.Item it, float left, float right, float top, float bottom, float width, float height, CameraSettings cam)
    {
        Vector3 world = ItemCenter(it);
        float aspect = width / MathF.Max(height, 1f);
        var vp = cam.RelativeViewProjection(aspect, out Vector3 eye);
        var clip = Vector4.Transform(new Vector4(world - eye, 1f), vp);
        if (clip.W <= 0.05f) return false;
        float inv = 1f / clip.W;
        float ndcX = clip.X * inv;
        float ndcY = clip.Y * inv;
        float ndcZ = clip.Z * inv;
        if (!float.IsFinite(ndcX) || !float.IsFinite(ndcY) || !float.IsFinite(ndcZ)) return false;
        // Outside the view, or past the far plane. A pad used to pull those centers into the rectangle.
        if (ndcZ < 0f || ndcZ > 1f) return false;
        if (MathF.Abs(ndcX) > 1f || MathF.Abs(ndcY) > 1f) return false;
        float x = (ndcX + 1f) * 0.5f * width;
        float y = (1f - ndcY) * 0.5f * height;
        return x >= left && x <= right && y >= top && y <= bottom;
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

    public static int Pick(float sx, float sy, float width, float height, CameraSettings cam, bool preferFree = false)
    {
        MeshViewport.ClearPickPoint();
        var vctx = Ctx; LoadedScene? s; LoadedMeshData? m;
        lock(vctx.Sync) { s = vctx.Scene; m = vctx.CurrentMesh; }
        if (width <= 0 || height <= 0) return -1;
        // Same camera-relative projection the renderer uses. An absolute LookAt at
        // Gothic coordinates (hundreds of thousands of cm) unprojects into the wrong cell.
        float x = (2f * sx / width - 1f);
        float y = (1f - 2f * sy / height);
        float aspect = width / height;
        var vp = cam.RelativeViewProjection(aspect, out Vector3 eye);
        if (!Matrix4x4.Invert(vp, out var inv)) return -1;
        var near = Vector4.Transform(new Vector4(x, y, 0f, 1f), inv);
        var far = Vector4.Transform(new Vector4(x, y, 1f, 1f), inv);
        Vector3 nRel = new Vector3(near.X / near.W, near.Y / near.W, near.Z / near.W);
        Vector3 fRel = new Vector3(far.X / far.W, far.Y / far.W, far.Z / far.W);
        Vector3 n = eye + nRel;
        Vector3 dir = fRel - nRel;
        float dirLen = dir.Length();
        if (dirLen < 1e-8f) return -1;
        dir /= dirLen;

        // single mesh mode: hit-test bounding sphere
        if (s == null)
        {
            if (m == null) return -1;
            float tHit;
            return RayHitsSphere(n, dir, m.Center, m.Radius, out tHit) ? 0 : -1;
        }

        EnsurePickGrid(s);
        int best = -1; float bestT = float.MaxValue;
        int bestFree = -1; float bestFreeT = float.MaxValue;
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
            bool groundPick = MeshViewport.AllowTerrainPick && IsGroundItem(it);
            if (it.Hidden || (IsGroundItem(it) && !MeshViewport.AllowTerrainPick) || !MeshViewport.CategoryVisible(it)) return;
            Vector3 bmin = it.LocalMin;
            Vector3 bmax = it.LocalMax;
            if (it.Mesh != null)
            {
                if ((bmax - bmin).LengthSquared() <= 1f)
                {
                    bmin = it.Mesh.LocalMin;
                    bmax = it.Mesh.LocalMax;
                }
            }
            if ((bmax - bmin).LengthSquared() <= 1f)
            {
                float r = it.WorldRadius > 1f ? it.WorldRadius : 1f;
                Vector3 c = it.Mesh != null ? it.Mesh.Center : Vector3.Zero;
                bmin = c - new Vector3(r);
                bmax = c + new Vector3(r);
            }
            if (!groundPick)
            {
                if (it.WorldRadius > 50000f) return;
                Vector3 ext = bmax - bmin;
                if (ext.X > 100000f || ext.Y > 100000f || ext.Z > 100000f) return;
            }
            bool free = it.Template == "FreePoint";
            float limit = free ? bestFreeT : bestT;
            if (RayHitsLocalBox(n, dir, it.Transform, bmin, bmax, out float tHit) && tHit < limit)
            {
                // The box is only a broad phase. Empty space above a tree still
                // lies inside the box and used to steal the click from the object behind it.
                bool insideBox = tHit <= 1e-4f;
                if (RayHitsSurface(n, dir, it, limit, out float tSurf, insideBox))
                {
                    if (free) { bestFreeT = tSurf; bestFree = i; }
                    else { bestT = tSurf; best = i; }
                }
                else if (!insideBox && !HasSurfaceTriangles(it))
                {
                    if (free) { bestFreeT = tHit; bestFree = i; }
                    else { bestT = tHit; best = i; }
                }
            }
        }

        const float cell = 8000f;
        const float maxTravel = 8000000f;
        int ix = (int)MathF.Floor(n.X / cell);
        int iz = (int)MathF.Floor(n.Z / cell);
        int stepX = dir.X >= 0f ? 1 : -1;
        int stepZ = dir.Z >= 0f ? 1 : -1;
        float tDeltaX = MathF.Abs(dir.X) < 1e-8f ? float.MaxValue : cell / MathF.Abs(dir.X);
        float tDeltaZ = MathF.Abs(dir.Z) < 1e-8f ? float.MaxValue : cell / MathF.Abs(dir.Z);
        float nextBorderX = (dir.X >= 0f ? (ix + 1) : ix) * cell;
        float nextBorderZ = (dir.Z >= 0f ? (iz + 1) : iz) * cell;
        float tMaxX = MathF.Abs(dir.X) < 1e-8f ? float.MaxValue : (nextBorderX - n.X) / dir.X;
        float tMaxZ = MathF.Abs(dir.Z) < 1e-8f ? float.MaxValue : (nextBorderZ - n.Z) / dir.Z;
        float traveled = 0f;
        for (int steps = 0; steps < 4096 && traveled <= maxTravel; steps++)
        {
            if (_pickGrid.TryGetValue(((long)ix << 32) ^ (uint)iz, out var bucket))
            {
                for (int b = 0; b < bucket.Count; b++) Consider(bucket[b]);
            }
            if (steps > 0 && tMaxX > maxTravel && tMaxZ > maxTravel) break;
            if (tMaxX < tMaxZ)
            {
                ix += stepX;
                traveled = tMaxX;
                tMaxX += tDeltaX;
            }
            else
            {
                iz += stepZ;
                traveled = tMaxZ;
                tMaxZ += tDeltaZ;
            }
        }
        for (int i = 0; i < _pickLoose.Count; i++) Consider(_pickLoose[i]);
        if (MeshViewport.AllowTerrainPick)
        {
            for (int g = 0; g < _pickGround.Count; g++) Consider(_pickGround[g]);
        }
        // Armed FP pick wants the column even when the actor stands on it.
        if (preferFree && bestFree >= 0)
        {
            MeshViewport.NotePickPoint(n + dir * bestFreeT);
            return bestFree;
        }
        // A yellow column stands on the NPC. Its name is the routine point (Smalltalk, Guard, Pace).
        // Prefer the actor when it is under the same click, so that name does not become the selection.
        if (best >= 0 && (bestFree < 0 || bestT <= bestFreeT + 200f))
        {
            MeshViewport.NotePickPoint(n + dir * bestT);
            return best;
        }
        if (bestFree >= 0) MeshViewport.NotePickPoint(n + dir * bestFreeT);
        return bestFree >= 0 ? bestFree : best;
    }

    static bool RayHitsLocalBox(Vector3 origin, Vector3 dir, Matrix4x4 world, Vector3 bmin, Vector3 bmax, out float worldT)
    {
        worldT = 0f;
        if (!Matrix4x4.Invert(world, out var inv)) return false;
        Vector3 o = Vector3.Transform(origin, inv);
        Vector3 d = Vector3.TransformNormal(dir, inv);
        float tmin = 0f;
        float tmax = 1e12f;
        if (!PickSlab(o.X, d.X, bmin.X, bmax.X, ref tmin, ref tmax)) return false;
        if (!PickSlab(o.Y, d.Y, bmin.Y, bmax.Y, ref tmin, ref tmax)) return false;
        if (!PickSlab(o.Z, d.Z, bmin.Z, bmax.Z, ref tmin, ref tmax)) return false;
        // The inverse-transformed direction is not normalized, so slab t is
        // already in world-ray units. Zero is a valid broad-phase entry when
        // the ray starts inside the box; only a real surface may win that pick.
        worldT = tmin;
        return float.IsFinite(tmin) && tmax >= tmin;
    }

    static bool HasSurfaceTriangles(LoadedScene.Item it, bool ignoreTriangleLimit = false)
    {
        var subs = it.Mesh?.SubMeshes;
        if (subs == null) return false;
        int tris = 0;
        for (int s = 0; s < subs.Length; s++)
        {
            var idx = subs[s]?.Indices;
            if (idx != null) tris += idx.Length / 3;
        }
        return tris > 0 && (ignoreTriangleLimit || tris <= 80000);
    }

    static bool RayHitsSurface(Vector3 origin, Vector3 dir, LoadedScene.Item it, float maxWorldT, out float worldT, bool insideBox = false)
    {
        worldT = 0f;
        if (!HasSurfaceTriangles(it, insideBox)) return false;
        if (!Matrix4x4.Invert(it.Transform, out var inv)) return false;
        Vector3 o = Vector3.Transform(origin, inv);
        Vector3 d = Vector3.TransformNormal(dir, inv);
        var subs = it.Mesh.SubMeshes;
        bool hit = false;
        float best = maxWorldT;
        for (int s = 0; s < subs.Length; s++)
        {
            var sm = subs[s];
            if (sm == null || sm.Vertices == null || sm.Indices == null) continue;
            var verts = sm.Vertices;
            var idx = sm.Indices;
            int ntri = idx.Length / 3;
            for (int t = 0; t < ntri; t++)
            {
                int i0 = (int)idx[t * 3];
                int i1 = (int)idx[t * 3 + 1];
                int i2 = (int)idx[t * 3 + 2];
                if ((uint)i0 >= (uint)verts.Length || (uint)i1 >= (uint)verts.Length || (uint)i2 >= (uint)verts.Length) continue;
                if (!RayTri(o, d, verts[i0].Position, verts[i1].Position, verts[i2].Position, 1e-4f, 1e8f, out float tl)) continue;
                Vector3 hitW = Vector3.Transform(o + d * tl, it.Transform);
                float wt = Vector3.Dot(hitW - origin, dir);
                if (wt >= 1e-4f && wt < best) { best = wt; hit = true; }
            }
        }
        if (!hit) return false;
        worldT = best;
        return true;
    }

    static bool PickSlab(float origin, float dir, float min, float max, ref float tmin, ref float tmax)
    {
        if (MathF.Abs(dir) < 1e-8f)
            return origin >= min && origin <= max;
        float inv = 1f / dir;
        float t0 = (min - origin) * inv;
        float t1 = (max - origin) * inv;
        if (t0 > t1) { float s = t0; t0 = t1; t1 = s; }
        if (t0 > tmin) tmin = t0;
        if (t1 < tmax) tmax = t1;
        return tmin <= tmax;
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
    private static LoadedScene? _terrScene;
    private static int _terrCount = -1;
    private static int _terrGround = -1;
    private static int _terrCx, _terrCz;
    private static int _terrN;
    private static Vector3[] _terrA = Array.Empty<Vector3>();
    private static Vector3[] _terrB = Array.Empty<Vector3>();
    private static Vector3[] _terrC = Array.Empty<Vector3>();
    private static readonly Dictionary<long, List<int>> _terrGrid = new();
    private static readonly Dictionary<long, float> _terrMinY = new();
    private static readonly Dictionary<long, float> _terrMaxY = new();

    private static void EnsurePickGrid(LoadedScene s)
    {
        if (ReferenceEquals(_pickScene, s) && _pickCount == s.Items.Count && _pickBuiltEpoch == _pickEpoch) return;
        var perf = Stopwatch.StartNew();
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
            int z0 = (int)MathF.Floor((c.Z - r) / cell);
            int z1 = (int)MathF.Floor((c.Z + r) / cell);
            for (int gx = x0; gx <= x1; gx++)
            {
                for (int gz = z0; gz <= z1; gz++)
                {
                    long key = ((long)gx << 32) ^ (uint)gz;
                    if (!_pickGrid.TryGetValue(key, out var list))
                    {
                        list = new List<int>(4);
                        _pickGrid[key] = list;
                    }
                    list.Add(i);
                }
            }
        }
        RenderPerf.Write("EnsurePickGrid items=" + s.Items.Count
            + " cells=" + _pickGrid.Count
            + " loose=" + _pickLoose.Count
            + " ground=" + _pickGround.Count
            + " ms=" + perf.ElapsedMilliseconds);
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
    private ShaderPipeline? _terrainPipeline;
    private ShaderPipeline? _contactPipeline;
    private bool _contactUnavailable;
    private static readonly uint ContactStride = (uint)System.Runtime.InteropServices.Marshal.SizeOf<TerrainContactSample>();
    private bool _terrainUnavailable;
    private static readonly uint TerrainStride = (uint)System.Runtime.InteropServices.Marshal.SizeOf<TerrainSample>();
    private readonly MatrixBuffer _transform = null!;
    private readonly ID3D11Buffer _materialCb = null!;
    private readonly ID3D11SamplerState _sampler = null!;
    private readonly ID3D11SamplerState _terrainSampler = null!;
    private readonly ID3D11BlendState _alphaBlend = null!;
    private readonly ID3D11RasterizerState _rsSolid = null!;
    private readonly ID3D11RasterizerState _rsWater = null!;
    private readonly ID3D11RasterizerState _rsWire = null!;
    private readonly ID3D11RasterizerState _rsTint = null!;
    private readonly ID3D11DepthStencilState _depthRead = null!;
    private ID3D11Texture2D _tex = null!;
    private ID3D11ShaderResourceView _srv = null!;
    private ID3D11Texture2D _whiteTex = null!;
    private ID3D11ShaderResourceView _whiteSrv = null!;
    private readonly List<GpuSub> _gpu = new();
    private readonly Dictionary<int, GpuItem> _sceneGpu = new();
    private readonly Dictionary<(int verts, int indices), GpuSub> _sharedGeom = new();
    private int _gpuFrameUploads;
    private int _gpuFrameNewGeom;
    private int _gpuFrameSharedHit;
    private int _gpuFrameNewSrv;
    private readonly Dictionary<int, (ID3D11Texture2D tex, ID3D11ShaderResourceView srv)> _srvCache = new();
    private LoadedMeshData? _current;
    private LoadedScene? _currentScene;
    private long _frameNo;
    private const float GridCell = 8000f;
    private const int UploadBudget = 48;
    private const int SmallUploadBudget = 16;
    private const int TerrainUploadBudget = 24;
    private const int MaxResidentGpuItems = 1000;
    private sealed class StreamCell
    {
        public readonly List<int> Items = new(8);
        public byte Band;
        public int KindBits;
    }

    private readonly Dictionary<long, StreamCell> _grid = new();
    // Number of scene items already represented by the spatial grid.
    private int _gridItemCount = -1;
    private readonly HashSet<long> _seenCell = new();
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
            _terrainSampler = device.CreateSamplerState(new SamplerDescription
            {
                Filter = Filter.Anisotropic,
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                MaxAnisotropy = 16,
                ComparisonFunc = ComparisonFunction.Never,
                MinLOD = 0,
                MaxLOD = float.MaxValue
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
            _rsTint = device.CreateRasterizerState(new RasterizerDescription { CullMode = CullMode.None, FillMode = FillMode.Solid, DepthClipEnable = true, DepthBias = -1000, DepthBiasClamp = 0.0f, SlopeScaledDepthBias = -1.0f });
            _depthRead = device.CreateDepthStencilState(new DepthStencilDescription { DepthEnable = true, DepthWriteMask = DepthWriteMask.Zero, DepthFunc = ComparisonFunction.LessEqual });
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
        var drawPerf = Stopwatch.StartNew();
        long pendingMs = 0;
        long collectMs = 0;
        long vertexMs = 0;
        int drawn = 0;
        int draws = 0;
        long mapTicks = 0;
        _gpuFrameUploads = 0;
        _gpuFrameNewGeom = 0;
        _gpuFrameSharedHit = 0;
        _gpuFrameNewSrv = 0;
        bool pendingWork = false;
        var sceneCtx = (visibility as SceneState)?.Context ?? MeshViewport.ActiveContext;
        LoadedMeshData? pendingMesh;
        LoadedScene? pendingScene;
        byte[]? pendingDds;
        bool pendingClear;
        int dirtyItem;
        bool pendingGrid;
        List<ViewportContext.StructureEdit>? structure = null;
        List<int>? moved = null;
        lock (sceneCtx.Sync)
        {
            pendingMesh = sceneCtx.PendingMesh; sceneCtx.PendingMesh = null;
            pendingScene = sceneCtx.PendingScene; sceneCtx.PendingScene = null;
            pendingDds = sceneCtx.PendingDds; sceneCtx.PendingDds = null;
            pendingClear = sceneCtx.PendingClear; sceneCtx.PendingClear = false;
            dirtyItem = sceneCtx.PendingVertexItem; sceneCtx.PendingVertexItem = -1;
            pendingGrid = sceneCtx.PendingGrid; sceneCtx.PendingGrid = false;
            if (sceneCtx.PendingStructure.Count > 0)
            {
                structure = new List<ViewportContext.StructureEdit>(sceneCtx.PendingStructure);
                sceneCtx.PendingStructure.Clear();
            }
            if (sceneCtx.PendingMoved.Count > 0)
            {
                moved = new List<int>(sceneCtx.PendingMoved);
                sceneCtx.PendingMoved.Clear();
            }
        }
        var pendingPerf = Stopwatch.StartNew();
        if (pendingClear) { ClearGpu(); ClearScene(); _current = null; _currentScene = null; pendingWork = true; }
        if (pendingScene != null) { UploadScene(pendingScene); _currentScene = pendingScene; _current = null; pendingWork = true; }
        else if (pendingMesh != null) { Upload(pendingMesh); _current = pendingMesh; _currentScene = null; pendingWork = true; }
        else
        {
            bool gridFresh = false;
            if (structure != null && _currentScene != null)
            {
                for (int s = 0; s < structure.Count; s++)
                {
                    if (structure[s].Insert) ShiftGpuUp(structure[s].Index);
                    else ShiftGpuDown(structure[s].Index);
                }
                pendingWork = true;
                bool local = ApplyStructureGrid(_currentScene, structure);
                if (!local) { BuildGrid(_currentScene); gridFresh = true; }
                RenderPerf.Write("PendingGrid items=" + _currentScene.Items.Count
                    + " structure=True"
                    + " edits=" + structure.Count
                    + " append=False"
                    + " local=" + local
                    + " gpu=" + _sceneGpu.Count);
                pendingGrid = false;
            }
            if (pendingGrid && _currentScene != null)
            {
                // Appends do not change existing item indices. Add only the new items.
                bool append = AppendGridItems(_currentScene);
                if (!append) { BuildGrid(_currentScene); gridFresh = true; }
                pendingWork = true;
                RenderPerf.Write("PendingGrid items=" + _currentScene.Items.Count
                    + " structure=False"
                    + " edits=0"
                    + " append=" + append
                    + " gpu=" + _sceneGpu.Count);
            }
            if (moved != null && _currentScene != null && !gridFresh)
            {
                for (int m = 0; m < moved.Count; m++)
                    RebinStreamItem(_currentScene, moved[m]);
                pendingWork = true;
            }
            if (_currentScene != null && (structure != null || pendingGrid || moved != null))
            {
                bool streamOk = StreamGridCoversScene(_currentScene);
                if (streamOk && moved != null)
                {
                    for (int m = 0; m < moved.Count; m++)
                    {
                        if (!StreamItemPlaced(_currentScene, moved[m])) { streamOk = false; break; }
                    }
                }
                if (!streamOk)
                {
                    BuildGrid(_currentScene);
                    RenderPerf.Write("StreamGrid fallback=index-mismatch items=" + _currentScene.Items.Count);
                }
            }
            if (dirtyItem >= 0)
            {
                var vertexPerf = Stopwatch.StartNew();
                UpdateItemVertices(frame.Context, dirtyItem);
                vertexMs = vertexPerf.ElapsedMilliseconds;
                pendingWork = true;
            }
        }
        if (pendingDds != null) { UploadTexture(pendingDds); pendingWork = true; }
        pendingMs = pendingPerf.ElapsedMilliseconds;

        var ctx = frame.Context;
        var cam = frame.Camera;
        float surfaceTime = frame.Time;
        float aspect = frame.Aspect;
        _frameNo++;

        _pipeline.Bind(ctx);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.VSSetConstantBuffer(0, _transform.Buffer);
        ctx.PSSetSampler(0, _sampler);

        Matrix4x4 relVp = cam.RelativeViewProjection(aspect, out Vector3 eye);
        Matrix4x4 eyeShift = Matrix4x4.CreateTranslation(-eye);
        MeshViewport.ColliderCount = 0;
        if (_currentScene != null && _currentScene.Items.Count > 0)
        {
            var collectPerf = Stopwatch.StartNew();
            CollectVisible(cam);
            collectMs = collectPerf.ElapsedMilliseconds;
        }

        void DrawGpuItem(int index, GpuItem gi, bool wireOverlay)
        {
            var item = _currentScene!.Items[index];
            if (item.Hidden || !MeshViewport.CategoryVisible(item)) return;
            if (MeshViewport.ShowActorColliders && MeshViewport.DrawsCollider(item)) return;
            gi.LastUsedFrame = _frameNo;
            if (gi.BornFrame == 0) gi.BornFrame = _frameNo;
            float fade = wireOverlay ? 1f : PropFade(item, gi, eye);
            drawn++;
            long mapStart = Stopwatch.GetTimestamp();
            _transform.Write(ctx, item.Transform * eyeShift * relVp);
            mapTicks += Stopwatch.GetTimestamp() - mapStart;
            for (int j = 0; j < gi.Subs.Count; j++)
            {
                var g = gi.Subs[j];
                bool soft = fade < 0.98f;
                ctx.OMSetBlendState(g.Alpha || soft ? _alphaBlend : null);
                if (!wireOverlay)
                {
                    mapStart = Stopwatch.GetTimestamp();
                    WriteMaterial(ctx, Vector4.Zero, g.Cutoff, g.Alpha, g.Web, fade, g, surfaceTime);
                    mapTicks += Stopwatch.GetTimestamp() - mapStart;
                }
                var srv = MeshViewport.ShowTextures ? (g.Srv ?? gi.Srv ?? _srv) : _srv;
                ctx.PSSetShaderResource(0, srv);
                ctx.PSSetShaderResource(1, MeshViewport.ShowTextures ? (g.SpecSrv ?? _whiteSrv) : _whiteSrv);
                ctx.IASetVertexBuffer(0, g.VB, (uint)VertexPositionNormalTexture.SizeInBytes);
                ctx.IASetIndexBuffer(g.IB, Format.R32_UInt, 0);
                DrawSurface(ctx, g, wireOverlay);
                draws++;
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
                    if (wireOverlay && !MeshViewport.ShowWireframeAll)
                    {
                        if (!IsSceneSelected(_currentScene, i)) continue;
                        var wired = _currentScene.Items[i];
                        if (wired.Water) continue;
                    }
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
                        _gpuFrameUploads++;
                        bool water = _currentScene.Items[idx].Water;
                        if (water != waterState) { ctx.RSSetState(water ? _rsWater : _rsSolid); waterState = water; }
                        DrawGpuItem(idx, gi, wireOverlay);
                    }
                }
                var uploadPerf = Stopwatch.StartNew();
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
                        _gpuFrameUploads++;
                        bool waterItem = _currentScene.Items[idx].Water;
                        if (waterItem != waterState) { ctx.RSSetState(waterItem ? _rsWater : _rsSolid); waterState = waterItem; }
                        DrawGpuItem(idx, uploaded, false);
                    }
                }
                long uploadMs = uploadPerf.ElapsedMilliseconds;
                int evicted = 0;
                long evictMs = 0;
                if (!wireOverlay)
                {
                    var evictPerf = Stopwatch.StartNew();
                    evicted = EvictHidden();
                    evictMs = evictPerf.ElapsedMilliseconds;
                }
                if (!wireOverlay && (uploadMs >= 1 || evictMs >= 1 || _gpuFrameUploads > 0 || evicted > 0))
                    RenderPerf.Write("Gpu upload=" + _gpuFrameUploads
                        + " newGeom=" + _gpuFrameNewGeom
                        + " sharedHit=" + _gpuFrameSharedHit
                        + " newSrv=" + _gpuFrameNewSrv
                        + " uploadMs=" + uploadMs
                        + " evict=" + evicted
                        + " evictMs=" + evictMs
                        + " resident=" + _sceneGpu.Count
                        + " shared=" + _sharedGeom.Count
                        + " srv=" + _srvCache.Count);
            }
            else if (_gpu.Count > 0)
            {
                _transform.Write(ctx, eyeShift * relVp);
                for (int i = 0; i < _gpu.Count; i++)
                {
                    var g = _gpu[i];
                    ctx.OMSetBlendState(g.Alpha ? _alphaBlend : null);
                    if (!wireOverlay)
                        WriteMaterial(ctx, Vector4.Zero, g.Cutoff, g.Alpha, g.Web, 1f, g, surfaceTime);
                    ctx.PSSetShaderResource(0, MeshViewport.ShowTextures ? (g.Srv ?? _srv) : _srv);
                    ctx.PSSetShaderResource(1, MeshViewport.ShowTextures ? (g.SpecSrv ?? _whiteSrv) : _whiteSrv);
                    ctx.IASetVertexBuffer(0, g.VB, (uint)VertexPositionNormalTexture.SizeInBytes);
                    ctx.IASetIndexBuffer(g.IB, Format.R32_UInt, 0);
                    DrawSurface(ctx, g, wireOverlay);
                }
            }
            ctx.OMSetBlendState(null);
        }

        var passPerf = Stopwatch.StartNew();
        DrawPass(false);
        if (MeshViewport.ShowWireframe || MeshViewport.ShowWireframeAll)
            DrawPass(true);
        long passMs = passPerf.ElapsedMilliseconds;
        var tintPerf = Stopwatch.StartNew();
        DrawSelectionTint(ctx, eyeShift, relVp);
        long tintMs = tintPerf.ElapsedMilliseconds;
        long drawMs = drawPerf.ElapsedMilliseconds;
        if (vertexMs >= 1)
            RenderPerf.Write("Gpu vertexMs=" + vertexMs + " resident=" + _sceneGpu.Count);
        if (pendingWork || drawMs >= 16 || collectMs >= 8)
            RenderPerf.Write("Draw ms=" + drawMs
                + " pending=" + pendingMs
                + " collect=" + collectMs
                + " pass=" + passMs
                + " tint=" + tintMs
                + " drawn=" + drawn
                + " draws=" + draws
                + " mapMs=" + (mapTicks * 1000 / Stopwatch.Frequency)
                + " items=" + (_currentScene?.Items.Count ?? 0)
                + " gpu=" + _sceneGpu.Count
                + " visible=" + _visibleIdx.Count
                + " shared=" + _sharedGeom.Count);
    }

    static bool IsSceneSelected(LoadedScene scene, int index)
    {
        if (scene.SelectedIndex == index) return true;
        var sel = scene.Selected;
        for (int k = 0; k < sel.Count; k++)
            if (sel[k] == index) return true;
        return false;
    }

    void DrawSelectionTint(ID3D11DeviceContext1 ctx, Matrix4x4 eyeShift, Matrix4x4 relVp)
    {
        var scene = _currentScene;
        if (scene == null || _depthRead == null) return;
        int nsel = scene.Selected.Count;
        bool one = nsel == 0 && (uint)scene.SelectedIndex < (uint)scene.Items.Count;
        if (!one && nsel == 0) return;
        ctx.RSSetState(_rsTint);
        ctx.OMGetDepthStencilState(out var oldDepth, out var oldStencil);
        ctx.OMSetDepthStencilState(_depthRead, 0);
        var tint = new Vector4(0.773f, 0.416f, 0.133f, 0.28f);
        void One(int index)
        {
            if ((uint)index >= (uint)scene.Items.Count) return;
            if (!_sceneGpu.TryGetValue(index, out var gi)) return;
            var item = scene.Items[index];
            if (item.Hidden || item.Water || !MeshViewport.CategoryVisible(item)) return;
            _transform.Write(ctx, item.Transform * eyeShift * relVp);
            for (int j = 0; j < gi.Subs.Count; j++)
            {
                var g = gi.Subs[j];
                ctx.OMSetBlendState(_alphaBlend);
                WriteMaterial(ctx, tint, g.Cutoff, g.Alpha, g.Web);
                ctx.PSSetShaderResource(0, MeshViewport.ShowTextures ? (g.Srv ?? gi.Srv ?? _srv) : _srv);
                ctx.PSSetShaderResource(1, MeshViewport.ShowTextures ? (g.SpecSrv ?? _whiteSrv) : _whiteSrv);
                ctx.IASetVertexBuffer(0, g.VB, (uint)VertexPositionNormalTexture.SizeInBytes);
                ctx.IASetIndexBuffer(g.IB, Format.R32_UInt, 0);
                ctx.DrawIndexed(g.IndexCount, 0, 0);
            }
        }
        if (one) One(scene.SelectedIndex);
        else
        {
            for (int k = 0; k < nsel; k++) One(scene.Selected[k]);
        }
        ctx.OMSetBlendState(null);
        ctx.OMSetDepthStencilState(oldDepth, oldStencil);
        oldDepth?.Dispose();
        ctx.RSSetState(_rsSolid);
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
        {
            int terrainIndex = _terrain[i];
            if ((uint)terrainIndex >= (uint)scene.Items.Count) continue;
            if (!GroundCovers(scene.Items[terrainIndex], eye, _streamRadius)) continue;
            ConsiderTerrain(scene, terrainIndex, eye);
        }
        for (int i = 0; i < _water.Count; i++)
        {
            int waterIndex = _water[i];
            if ((uint)waterIndex >= (uint)scene.Items.Count) continue;
            if (!GroundCovers(scene.Items[waterIndex], eye, _streamRadius)) continue;
            QueuePinned(scene, waterIndex);
        }
        CollectView(scene, eye, look, _streamRadius);
    }

    /// <summary>Chunk overlaps the slider disk on the ground. Radius is the mesh sphere, so a cell under the camera stays even when its center is outside the disk.</summary>
    private static bool GroundCovers(LoadedScene.Item it, Vector3 eye, float reach)
    {
        float dx = it.WorldCenter.X - eye.X;
        float dz = it.WorldCenter.Z - eye.Z;
        float rad = it.WorldRadius > 1f ? it.WorldRadius : GridCell;
        float lim = reach + rad;
        return dx * dx + dz * dz <= lim * lim;
    }

    /// <summary>
    /// Sector objects in front of the camera. The grid is on the ground (X east, Z north).
    /// Y is up and is not a grid axis. Cells open in the near bubble and along the view wedge,
    /// not in the whole square out to the slider. A cell of only clutter is skipped past
    /// SmallObjectReach. A cell with no large mesh is skipped past MediumObjectReach.
    /// </summary>
    private void CollectView(LoadedScene scene, Vector3 eye, Vector3 look, float radius)
    {
        _seenCell.Clear();
        int gx = (int)MathF.Floor(eye.X / GridCell);
        int gz = (int)MathF.Floor(eye.Z / GridCell);
        int bubble = (int)MathF.Ceiling((SceneCulling.NearBubble + GridCell) / GridCell);
        int bubble2 = bubble * bubble;
        for (int x = gx - bubble; x <= gx + bubble; x++)
        {
            int dx = x - gx;
            for (int z = gz - bubble; z <= gz + bubble; z++)
            {
                int dz = z - gz;
                if (dx * dx + dz * dz > bubble2) continue;
                VisitCell(scene, x, z, eye, radius);
            }
        }

        float lh = MathF.Sqrt(look.X * look.X + look.Z * look.Z);
        if (lh >= 0.2f)
        {
            float inv = 1f / lh;
            float lx = look.X * inv;
            float lz = look.Z * inv;
            float px = -lz;
            float pz = lx;
            float coneTan = MathF.Tan(SceneCulling.ViewHalfAngle);
            float pad = SceneCulling.ExtentSlack + GridCell;
            int steps = (int)MathF.Ceiling(radius / GridCell);
            if (steps > 160) steps = 160;
            for (int s = 0; s <= steps; s++)
            {
                float dist = s * GridCell;
                int lateral = (int)MathF.Ceiling((dist * coneTan + pad) / GridCell);
                float ox = eye.X + lx * dist;
                float oz = eye.Z + lz * dist;
                for (int side = -lateral; side <= lateral; side++)
                {
                    float wx = ox + px * (side * GridCell);
                    float wz = oz + pz * (side * GridCell);
                    VisitCell(scene, (int)MathF.Floor(wx / GridCell), (int)MathF.Floor(wz / GridCell), eye, radius);
                }
            }
        }
        for (int i = 0; i < _oversized.Count; i++)
            ConsiderView(scene, _oversized[i], eye, radius);
    }

    private void VisitCell(LoadedScene scene, int x, int z, Vector3 eye, float radius)
    {
        long key = GridKey(x, z);
        if (!_seenCell.Add(key)) return;
        if (!_grid.TryGetValue(key, out var cell)) return;
        float dx = (x + 0.5f) * GridCell - eye.X;
        float dz = (z + 0.5f) * GridCell - eye.Z;
        float dist = MathF.Sqrt(dx * dx + dz * dz) - GridCell;
        if (dist < 0f) dist = 0f;
        float limit = cell.Band switch
        {
            0 => MathF.Min(radius, SceneCulling.SmallObjectReach),
            1 => MathF.Min(radius, SceneCulling.MediumObjectReach),
            _ => radius
        };
        if (dist > limit + GridCell) return;
        int live = MeshViewport.LiveKindMask();
        if ((cell.KindBits & live) == 0) return;
        bool mixed = (cell.KindBits & ~live) != 0;
        var items = cell.Items;
        for (int i = 0; i < items.Count; i++)
        {
            int itemIndex = items[i];
            if ((uint)itemIndex >= (uint)scene.Items.Count) continue;
            if (mixed)
            {
                int kind = (int)scene.Items[itemIndex].Kind;
                if ((live & (1 << kind)) == 0) continue;
            }
            ConsiderView(scene, itemIndex, eye, radius);
        }
    }

    private void ConsiderView(LoadedScene scene, int idx, Vector3 eye, float radius)
    {
        if ((uint)idx >= (uint)scene.Items.Count) return;
        var item = scene.Items[idx];
        if (item.Hidden || item.Mesh == null || item.Terrain || item.Water) return;
        if (!MeshViewport.CategoryVisible(item)) return;
        Vector3 d = item.WorldCenter - eye;
        float dist2 = d.X * d.X + d.Y * d.Y + d.Z * d.Z;
        float reach = SceneCulling.ReachFor(item.WorldRadius, radius);
        bool small = reach <= SceneCulling.SmallObjectReach && SceneCulling.IsSmallMesh(item.WorldRadius);
        if (!SceneCulling.InView(eye, _streamLook, item.WorldCenter, reach, SceneCulling.NearBubble, SceneCulling.ViewHalfAngle)) return;
        if (MeshViewport.ShowActorColliders && MeshViewport.DrawsCollider(item))
        {
            if (MeshViewport.ColliderCount < MeshViewport.ColliderCap)
                MeshViewport.ColliderItems[MeshViewport.ColliderCount++] = idx;
            return;
        }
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

    private int EvictHidden()
    {
        if (_sceneGpu.Count == 0 || _currentScene == null) return 0;
        _evict.Clear();
        foreach (var kv in _sceneGpu)
        {
            int idx = kv.Key;
            bool inRange = (uint)idx < (uint)_currentScene.Items.Count;
            var item = inRange ? _currentScene.Items[idx] : null;
            if (item == null || item.Hidden || !MeshViewport.CategoryVisible(item) || (MeshViewport.ShowActorColliders && MeshViewport.DrawsCollider(item)))
            {
                _evict.Add(idx);
                continue;
            }
            if (item.Terrain || item.Water)
            {
                if (!GroundCovers(item, _streamEye, _streamRadius + 8000f))
                    _evict.Add(idx);
                continue;
            }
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
            float keepReach = SceneCulling.ReachFor(item.WorldRadius, _streamRadius) + 8000f;
            if (SceneCulling.InView(_streamEye, _streamLook, item.WorldCenter, keepReach, SceneCulling.NearBubble + 5000f, SceneCulling.ViewHalfAngle + 8f * MathF.PI / 180f))
                continue;
            _evict.Add(idx);
        }
        int n = _evict.Count;
        if (n > 96) n = 96;
        for (int i = 0; i < n; i++) ReleaseItem(_evict[i]);
        return n;
    }


    private static void ShiftIndexList(List<int> list, int index, bool insert)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            int value = list[i];
            if (insert)
            {
                if (value >= index) list[i] = value + 1;
            }
            else if (value == index) list.RemoveAt(i);
            else if (value > index) list[i] = value - 1;
        }
    }

    private static void RemoveIndexOnly(List<int> list, int index)
    {
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i] == index) list.RemoveAt(i);
    }

    private static bool IndexListValid(List<int> list, int count)
    {
        for (int i = 0; i < list.Count; i++)
            if ((uint)list[i] >= (uint)count) return false;
        return true;
    }

    private static bool PickGridReady(LoadedScene scene)
        => ReferenceEquals(_pickScene, scene) && _pickBuiltEpoch == _pickEpoch;

    private static void DropPickGrid()
    {
        _pickScene = null;
        _pickCount = -1;
        _pickBuiltEpoch = -1;
    }

    private static void AppendPickItems(LoadedScene scene)
    {
        if (!PickGridReady(scene) || _pickCount < 0 || _pickCount > scene.Items.Count) { DropPickGrid(); return; }
        for (int i = _pickCount; i < scene.Items.Count; i++)
        {
            if (scene.Items[i].Terrain) { DropPickGrid(); return; }
            AddPickItem(scene, i);
        }
        _pickCount = scene.Items.Count;
        _terrCount = -1;
        if (!PickGridCoversScene(scene.Items.Count)) DropPickGrid();
    }

    private static void ApplyPickStructure(LoadedScene scene, ViewportContext.StructureEdit edit)
    {
        if (!PickGridReady(scene)) { DropPickGrid(); return; }
        if (edit.Insert)
        {
            if (_pickCount != scene.Items.Count - 1 || (uint)edit.Index > (uint)_pickCount) { DropPickGrid(); return; }
            if (edit.Terrain) { DropPickGrid(); return; }
            ShiftPickIndices(edit.Index, true);
            AddPickItem(scene, edit.Index);
        }
        else
        {
            if (_pickCount != scene.Items.Count + 1 || (uint)edit.Index >= (uint)_pickCount) { DropPickGrid(); return; }
            if (_pickGround.Contains(edit.Index)) { DropPickGrid(); return; }
            RemovePickIndex(edit.Index);
            ShiftPickIndices(edit.Index, false);
        }
        _pickCount = scene.Items.Count;
        if (_pickStamp.Length < scene.Items.Count) _pickStamp = new int[scene.Items.Count];
        _terrCount = -1;
        var cover = Stopwatch.StartNew();
        bool placed = !edit.Insert || PickItemPlaced(scene, edit.Index);
        bool coverOk = placed && PickGridCoversScene(scene.Items.Count);
        if (!coverOk) DropPickGrid();
        if (cover.ElapsedMilliseconds >= 1)
            RenderPerf.Write("PickCover insert=" + edit.Insert + " ok=" + coverOk + " ms=" + cover.ElapsedMilliseconds);
    }

    private static void ShiftPickIndices(int index, bool insert)
    {
        foreach (var bucket in _pickGrid.Values) ShiftIndexList(bucket, index, insert);
        ShiftIndexList(_pickLoose, index, insert);
        ShiftIndexList(_pickGround, index, insert);
    }

    private static void RemovePickIndex(int index)
    {
        foreach (var bucket in _pickGrid.Values) RemoveIndexOnly(bucket, index);
        RemoveIndexOnly(_pickLoose, index);
        RemoveIndexOnly(_pickGround, index);
    }

    private static void AddPickItem(LoadedScene scene, int index)
    {
        var it = scene.Items[index];
        if (it.Terrain || it.Water) { _pickGround.Add(index); return; }
        const float cell = 8000f;
        float r = it.WorldRadius;
        if (r > cell) { _pickLoose.Add(index); return; }
        var c = it.WorldCenter;
        int x0 = (int)MathF.Floor((c.X - r) / cell);
        int x1 = (int)MathF.Floor((c.X + r) / cell);
        int z0 = (int)MathF.Floor((c.Z - r) / cell);
        int z1 = (int)MathF.Floor((c.Z + r) / cell);
        for (int gx = x0; gx <= x1; gx++)
        {
            for (int gz = z0; gz <= z1; gz++)
            {
                long key = ((long)gx << 32) ^ (uint)gz;
                if (!_pickGrid.TryGetValue(key, out var list))
                {
                    list = new List<int>(4);
                    _pickGrid[key] = list;
                }
                list.Add(index);
            }
        }
    }

    private static bool PickIndicesValid(int count)
    {
        if (!IndexListValid(_pickLoose, count) || !IndexListValid(_pickGround, count)) return false;
        foreach (var bucket in _pickGrid.Values)
            if (!IndexListValid(bucket, count)) return false;
        return true;
    }

    private bool ApplyStructureGrid(LoadedScene scene, List<ViewportContext.StructureEdit> structure)
    {
        var perf = Stopwatch.StartNew();
        if (_gridItemCount < 0 || StructureTouchesTerrain(structure))
        {
            RenderPerf.Write("ApplyStructureGrid fallback=terrain-or-stale edits=" + structure.Count + " ms=" + perf.ElapsedMilliseconds);
            return false;
        }
        int expect = _gridItemCount;
        for (int s = 0; s < structure.Count; s++)
        {
            var edit = structure[s];
            if (edit.Insert)
            {
                if (!edit.Captured || (uint)edit.Index > (uint)expect) return false;
                ShiftStreamIndices(edit.Index, true);
                BinStreamItem(edit);
                expect++;
            }
            else
            {
                if ((uint)edit.Index >= (uint)expect) return false;
                RemoveStreamIndex(edit.Index);
                ShiftStreamIndices(edit.Index, false);
                expect--;
            }
            _gridItemCount = expect;
        }
        bool ok = expect == scene.Items.Count && StreamGridCoversScene(scene);
        RenderPerf.Write("ApplyStructureGrid edits=" + structure.Count
            + " items=" + scene.Items.Count
            + " ok=" + ok
            + " ms=" + perf.ElapsedMilliseconds);
        return ok;
    }

    private bool StructureTouchesTerrain(List<ViewportContext.StructureEdit> structure)
    {
        var terrain = new List<int>(_terrain);
        for (int s = 0; s < structure.Count; s++)
        {
            var edit = structure[s];
            if (edit.Insert)
            {
                if (edit.Terrain) return true;
                ShiftIndexList(terrain, edit.Index, true);
            }
            else
            {
                if (terrain.Contains(edit.Index)) return true;
                ShiftIndexList(terrain, edit.Index, false);
            }
        }
        return false;
    }

    private void ShiftStreamIndices(int index, bool insert)
    {
        foreach (var bucket in _grid.Values) ShiftIndexList(bucket.Items, index, insert);
        ShiftIndexList(_oversized, index, insert);
        ShiftIndexList(_terrain, index, insert);
        ShiftIndexList(_water, index, insert);
        ShiftIndexList(_loose, index, insert);
    }

    private void RemoveStreamIndex(int index)
    {
        foreach (var bucket in _grid.Values) RemoveIndexOnly(bucket.Items, index);
        RemoveIndexOnly(_oversized, index);
        RemoveIndexOnly(_terrain, index);
        RemoveIndexOnly(_water, index);
        RemoveIndexOnly(_loose, index);
    }

    private void BinStreamItem(ViewportContext.StructureEdit edit)
    {
        if (edit.Water) { _water.Add(edit.Index); return; }
        bool inside = false;
        var center = edit.Center;
        for (int t = 0; t < _terrain.Count; t++)
        {
            var min = _terrainMin[t];
            var max = _terrainMax[t];
            if (center.X >= min.X && center.X <= max.X
                && center.Y >= min.Y && center.Y <= max.Y
                && center.Z >= min.Z - 8000f && center.Z <= max.Z + 8000f)
            {
                inside = true;
                break;
            }
        }
        if (!inside) _loose.Add(edit.Index);
        int ix = (int)MathF.Floor(center.X / GridCell);
        int iz = (int)MathF.Floor(center.Z / GridCell);
        long key = GridKey(ix, iz);
        if (!_grid.TryGetValue(key, out var bucket))
        {
            bucket = new StreamCell();
            _grid[key] = bucket;
        }
        byte band = edit.Radius >= SceneCulling.MediumObjectRadius ? (byte)2 : edit.Radius >= SceneCulling.SmallObjectRadius ? (byte)1 : (byte)0;
        if (band > bucket.Band) bucket.Band = band;
        bucket.KindBits |= 1 << edit.Kind;
        bucket.Items.Add(edit.Index);
    }

    private void RebinStreamItem(LoadedScene scene, int index)
    {
        if ((uint)index >= (uint)scene.Items.Count || _gridItemCount != scene.Items.Count) return;
        var item = scene.Items[index];
        if (item.Terrain) { BuildGrid(scene); return; }
        RemoveStreamIndex(index);
        BinStreamItem(new ViewportContext.StructureEdit
        {
            Index = index,
            Insert = true,
            Terrain = item.Terrain,
            Water = item.Water,
            Center = item.WorldCenter,
            Radius = item.WorldRadius,
            Kind = (byte)item.Kind
        });
    }

    private bool StreamIndicesValid(int count)
    {
        if (!IndexListValid(_oversized, count) || !IndexListValid(_terrain, count) || !IndexListValid(_water, count) || !IndexListValid(_loose, count))
            return false;
        foreach (var bucket in _grid.Values)
            if (!IndexListValid(bucket.Items, count)) return false;
        return true;
    }
    private static bool MarkIndexList(List<int> list, byte[] seen, int count, bool unique)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int idx = list[i];
            if ((uint)idx >= (uint)count) return false;
            if (unique)
            {
                if (seen[idx] != 0) return false;
                seen[idx] = 1;
            }
            else seen[idx] = 1;
        }
        return true;
    }

    private static bool PickGridCoversScene(int count)
    {
        if (_pickCount != count || count < 0) return false;
        var seen = new byte[count];
        if (!MarkIndexList(_pickLoose, seen, count, false) || !MarkIndexList(_pickGround, seen, count, false)) return false;
        foreach (var pair in _pickGrid)
            if (!MarkIndexList(pair.Value, seen, count, false)) return false;
        for (int i = 0; i < count; i++)
            if (seen[i] == 0) return false;
        return true;
    }

    private static bool PickItemPlaced(LoadedScene scene, int index)
    {
        if ((uint)index >= (uint)scene.Items.Count) return false;
        var it = scene.Items[index];
        if (it.Terrain || it.Water)
            return _pickGround.Contains(index) && !_pickLoose.Contains(index);
        const float cell = 8000f;
        float r = it.WorldRadius;
        if (r > cell)
            return _pickLoose.Contains(index) && !_pickGround.Contains(index);
        if (_pickGround.Contains(index) || _pickLoose.Contains(index)) return false;
        var c = it.WorldCenter;
        int x0 = (int)MathF.Floor((c.X - r) / cell);
        int x1 = (int)MathF.Floor((c.X + r) / cell);
        int z0 = (int)MathF.Floor((c.Z - r) / cell);
        int z1 = (int)MathF.Floor((c.Z + r) / cell);
        for (int gx = x0; gx <= x1; gx++)
        {
            for (int gz = z0; gz <= z1; gz++)
            {
                long key = ((long)gx << 32) ^ (uint)gz;
                if (!_pickGrid.TryGetValue(key, out var list) || !list.Contains(index)) return false;
            }
        }
        return true;
    }

    private bool StreamGridCoversScene(LoadedScene scene)
    {
        int count = scene.Items.Count;
        if (_gridItemCount != count) return false;
        if (_terrain.Count != _terrainMin.Count || _terrain.Count != _terrainMax.Count) return false;
        var seen = new byte[count];
        if (!MarkIndexList(_terrain, seen, count, true) || !MarkIndexList(_water, seen, count, true)) return false;
        foreach (var pair in _grid)
            if (!MarkIndexList(pair.Value.Items, seen, count, true)) return false;
        for (int i = 0; i < count; i++)
            if (seen[i] == 0) return false;
        return IndexListValid(_loose, count) && IndexListValid(_oversized, count);
    }

    private bool StreamItemPlaced(LoadedScene scene, int index)
    {
        if ((uint)index >= (uint)scene.Items.Count) return false;
        var item = scene.Items[index];
        if (item.Terrain) return _terrain.Contains(index);
        if (item.Water) return _water.Contains(index);
        int ix = (int)MathF.Floor(item.WorldCenter.X / GridCell);
        int iz = (int)MathF.Floor(item.WorldCenter.Z / GridCell);
        return _grid.TryGetValue(GridKey(ix, iz), out var bucket) && bucket.Items.Contains(index);
    }
    private static bool PickGridMatchesScene(LoadedScene scene)
    {
        int count = scene.Items.Count;
        if (_pickCount != count) return false;
        var ground = new HashSet<int>(_pickGround);
        var loose = new HashSet<int>(_pickLoose);
        if (ground.Count != _pickGround.Count || loose.Count != _pickLoose.Count) return false;
        const float cell = 8000f;
        var hits = new int[count];
        var need = new int[count];
        for (int i = 0; i < count; i++)
        {
            var it = scene.Items[i];
            if (it.Terrain || it.Water)
            {
                if (!ground.Contains(i) || loose.Contains(i)) return false;
                continue;
            }
            if (ground.Contains(i)) return false;
            float r = it.WorldRadius;
            if (r > cell)
            {
                if (!loose.Contains(i)) return false;
                continue;
            }
            if (loose.Contains(i)) return false;
            var c = it.WorldCenter;
            int x0 = (int)MathF.Floor((c.X - r) / cell);
            int x1 = (int)MathF.Floor((c.X + r) / cell);
            int z0 = (int)MathF.Floor((c.Z - r) / cell);
            int z1 = (int)MathF.Floor((c.Z + r) / cell);
            need[i] = (x1 - x0 + 1) * (z1 - z0 + 1);
        }
        foreach (var pair in _pickGrid)
        {
            int gx = (int)(pair.Key >> 32);
            int gz = (int)(pair.Key & 0xffffffff);
            var bucket = pair.Value;
            for (int b = 0; b < bucket.Count; b++)
            {
                int idx = bucket[b];
                if ((uint)idx >= (uint)count) return false;
                var it = scene.Items[idx];
                if (it.Terrain || it.Water || it.WorldRadius > cell) return false;
                var c = it.WorldCenter;
                float r = it.WorldRadius;
                int x0 = (int)MathF.Floor((c.X - r) / cell);
                int x1 = (int)MathF.Floor((c.X + r) / cell);
                int z0 = (int)MathF.Floor((c.Z - r) / cell);
                int z1 = (int)MathF.Floor((c.Z + r) / cell);
                if (gx < x0 || gx > x1 || gz < z0 || gz > z1) return false;
                hits[idx]++;
            }
        }
        for (int i = 0; i < count; i++)
            if (hits[i] != need[i]) return false;
        return true;
    }

    private bool StreamGridMatchesScene(LoadedScene scene)
    {
        int count = scene.Items.Count;
        if (_gridItemCount != count) return false;
        if (_terrain.Count != _terrainMin.Count || _terrain.Count != _terrainMax.Count) return false;
        var seen = new byte[count];
        for (int i = 0; i < _terrain.Count; i++)
        {
            int idx = _terrain[i];
            if ((uint)idx >= (uint)count || seen[idx] != 0 || !scene.Items[idx].Terrain) return false;
            seen[idx] = 1;
        }
        for (int i = 0; i < _water.Count; i++)
        {
            int idx = _water[i];
            if ((uint)idx >= (uint)count || seen[idx] != 0 || !scene.Items[idx].Water || scene.Items[idx].Terrain) return false;
            seen[idx] = 1;
        }
        foreach (var pair in _grid)
        {
            var items = pair.Value.Items;
            for (int i = 0; i < items.Count; i++)
            {
                int idx = items[i];
                if ((uint)idx >= (uint)count || seen[idx] != 0) return false;
                var item = scene.Items[idx];
                if (item.Terrain || item.Water) return false;
                int ix = (int)MathF.Floor(item.WorldCenter.X / GridCell);
                int iz = (int)MathF.Floor(item.WorldCenter.Z / GridCell);
                if (pair.Key != GridKey(ix, iz)) return false;
                seen[idx] = 1;
            }
        }
        for (int i = 0; i < count; i++)
            if (seen[i] == 0) return false;
        for (int i = 0; i < _loose.Count; i++)
        {
            int idx = _loose[i];
            if ((uint)idx >= (uint)count || scene.Items[idx].Terrain || scene.Items[idx].Water) return false;
        }
        for (int i = 0; i < _oversized.Count; i++)
            if ((uint)_oversized[i] >= (uint)count) return false;
        return true;
    }
    private void BuildGrid(LoadedScene scene)
    {
        var perf = Stopwatch.StartNew();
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
            int iz = (int)MathF.Floor(c.Z / GridCell);
            long key = GridKey(ix, iz);
            if (!_grid.TryGetValue(key, out var bucket))
            {
                bucket = new StreamCell();
                _grid[key] = bucket;
            }
            float wr = item.WorldRadius;
            byte band = wr >= SceneCulling.MediumObjectRadius ? (byte)2 : wr >= SceneCulling.SmallObjectRadius ? (byte)1 : (byte)0;
            if (band > bucket.Band) bucket.Band = band;
            bucket.KindBits |= 1 << (int)item.Kind;
            bucket.Items.Add(i);
        }
        _gridItemCount = scene.Items.Count;
        RenderPerf.Write("BuildGrid items=" + scene.Items.Count
            + " cells=" + _grid.Count
            + " terrain=" + _terrain.Count
            + " water=" + _water.Count
            + " loose=" + _loose.Count
            + " ms=" + perf.ElapsedMilliseconds);
    }

    private bool AppendGridItems(LoadedScene scene)
    {
        var perf = Stopwatch.StartNew();
        int from = _gridItemCount;
        if (_gridItemCount < 0 || _gridItemCount > scene.Items.Count)
        {
            RenderPerf.Write("AppendGridItems fallback=stale from=" + from + " items=" + scene.Items.Count + " ms=" + perf.ElapsedMilliseconds);
            return false;
        }
        if (_gridItemCount == scene.Items.Count)
            return true;

        // A newly appended terrain cell changes the terrain coverage classification
        // of existing objects, so keep the conservative full rebuild for that rare case.
        for (int i = _gridItemCount; i < scene.Items.Count; i++)
            if (scene.Items[i].Terrain)
            {
                RenderPerf.Write("AppendGridItems fallback=terrain from=" + from + " items=" + scene.Items.Count + " ms=" + perf.ElapsedMilliseconds);
                return false;
            }

        for (int i = _gridItemCount; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (item.Water)
            {
                _water.Add(i);
                continue;
            }

            bool inside = false;
            var center = item.WorldCenter;
            for (int t = 0; t < _terrain.Count; t++)
            {
                var min = _terrainMin[t];
                var max = _terrainMax[t];
                if (center.X >= min.X && center.X <= max.X
                    && center.Y >= min.Y && center.Y <= max.Y
                    && center.Z >= min.Z - 8000f && center.Z <= max.Z + 8000f)
                {
                    inside = true;
                    break;
                }
            }
            if (!inside) _loose.Add(i);

            int ix = (int)MathF.Floor(center.X / GridCell);
            int iz = (int)MathF.Floor(center.Z / GridCell);
            long key = GridKey(ix, iz);
            if (!_grid.TryGetValue(key, out var bucket))
            {
                bucket = new StreamCell();
                _grid[key] = bucket;
            }

            float radius = item.WorldRadius;
            byte band = radius >= SceneCulling.MediumObjectRadius
                ? (byte)2
                : radius >= SceneCulling.SmallObjectRadius ? (byte)1 : (byte)0;
            if (band > bucket.Band) bucket.Band = band;
            bucket.KindBits |= 1 << (int)item.Kind;
            bucket.Items.Add(i);
        }

        _gridItemCount = scene.Items.Count;
        RenderPerf.Write("AppendGridItems from=" + from
            + " added=" + (scene.Items.Count - from)
            + " items=" + scene.Items.Count
            + " terrain=" + _terrain.Count
            + " ms=" + perf.ElapsedMilliseconds);
        return true;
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

    private static InputElementDescription[] TerrainLayout() =>
    [
        new("POSITION", 0, Format.R32G32B32_Float, 0, 0),
        new("NORMAL", 0, Format.R32G32B32_Float, 52, 1),
        new("TEXCOORD", 0, Format.R32G32B32A32_Float, 0, 1),
        new("TEXCOORD", 1, Format.R32G32B32A32_Float, 16, 1),
        new("TEXCOORD", 2, Format.R32G32B32A32_Float, 32, 1),
        new("TEXCOORD", 3, Format.R32_Float, 48, 1)
    ];

    private void UploadContact(GpuSub g, TerrainContact contact)
    {
        if (_contactUnavailable) return;
        try
        {
            _contactPipeline ??= ShaderPipeline.Create(_device, "TerrainBlend.hlsl",
            [
                .. TerrainLayout(),
                new("TEXCOORD", 5, Format.R32G32B32A32_Float, 0, 2),
                new("TEXCOORD", 6, Format.R32G32B32A32_Float, 16, 2),
                new("TEXCOORD", 7, Format.R32G32B32A32_Float, 32, 2),
                new("TEXCOORD", 8, Format.R32G32_Float, 48, 2)
            ], "VSContact", "PSContact");
        }
        catch (Exception ex)
        {
            _contactUnavailable = true;
            System.Diagnostics.Trace.TraceError($"Terrain contact shader unavailable: {ex}");
            return;
        }
        var a = GetOrCreateSrv(contact.First);
        var b = GetOrCreateSrv(contact.Second);
        if (a == null || b == null) return;
        ID3D11ShaderResourceView? Optional(byte[]? bytes) => bytes == null ? null : GetOrCreateSrv(bytes);
        g.ContactMaps = [a, b, Optional(contact.FirstDetail) ?? _whiteSrv,
            Optional(contact.SecondDetail) ?? _whiteSrv, Optional(contact.FirstNormal), Optional(contact.SecondNormal)];
        g.ContactBuffer = _device.CreateBuffer(contact.Samples, BindFlags.VertexBuffer);
    }

    private void UploadBlend(GpuSub g, LoadedMeshData.Sub sm)
    {
        if (sm.TerrainBlend is not { } blend || blend.Samples.Length != sm.Vertices.Length ||
            g.Srv == null || _terrainUnavailable) return;

        if (_terrainPipeline == null)
        {
            try
            {
                _terrainPipeline = ShaderPipeline.Create(_device, "TerrainBlend.hlsl", TerrainLayout());
            }
            catch (Exception ex)
            {
                _terrainUnavailable = true;
                System.Diagnostics.Trace.TraceError($"Terrain shader unavailable: {ex}");
                return;
            }
        }
        g.ColorVelocity = blend.ColorVelocity;
        g.NormalVelocity = blend.NormalVelocity;
        g.Second = GetOrCreateSrv(blend.Second);
        if (g.Second == null) return;
        if (blend.FirstDetail != null) g.DetailA = GetOrCreateSrv(blend.FirstDetail);
        if (blend.SecondDetail != null) g.DetailB = GetOrCreateSrv(blend.SecondDetail);
        if (blend.FirstNormal != null) g.NormalA = GetOrCreateSrv(blend.FirstNormal);
        if (blend.SecondNormal != null) g.NormalB = GetOrCreateSrv(blend.SecondNormal);
        g.Samples = _device.CreateBuffer(blend.Samples, BindFlags.VertexBuffer);
        if (blend.Contact is { } contact && contact.Samples.Length == blend.Samples.Length)
            UploadContact(g, contact);
    }

    private void DrawSurface(ID3D11DeviceContext1 ctx, GpuSub g, bool wire)
    {
        bool terrain = !wire && MeshViewport.ShowTextures && g.Samples != null && _terrainPipeline != null;
        if (terrain)
        {
            if (g.ContactBuffer != null && g.ContactMaps is { } maps)
            {
                _contactPipeline!.Bind(ctx);
                ctx.IASetVertexBuffer(2, g.ContactBuffer, ContactStride);
                ctx.PSSetShaderResource(7, maps[0]!);
                ctx.PSSetShaderResource(8, maps[1]!);
                ctx.PSSetShaderResource(9, maps[2]!);
                ctx.PSSetShaderResource(10, maps[3]!);
                ctx.PSSetShaderResource(11, maps[4]!);
                ctx.PSSetShaderResource(12, maps[5]!);
            }
            else _terrainPipeline!.Bind(ctx);
            ctx.IASetVertexBuffer(1, g.Samples!, TerrainStride);
            ctx.PSSetShaderResource(2, g.Second!);
            ctx.PSSetShaderResource(3, g.DetailA ?? _whiteSrv);
            ctx.PSSetShaderResource(4, g.DetailB ?? _whiteSrv);
            ctx.PSSetShaderResource(5, g.NormalA!);
            ctx.PSSetShaderResource(6, g.NormalB!);
            ctx.PSSetSampler(0, _terrainSampler);
        }
        ctx.DrawIndexed(g.IndexCount, 0, 0);
        if (terrain)
        {
            _pipeline.Bind(ctx);
            if (g.ContactBuffer != null)
            {
                ctx.IASetVertexBuffer(2, null!, 0);
                ctx.PSSetShaderResource(7, null!);
                ctx.PSSetShaderResource(8, null!);
                ctx.PSSetShaderResource(9, null!);
                ctx.PSSetShaderResource(10, null!);
                ctx.PSSetShaderResource(11, null!);
                ctx.PSSetShaderResource(12, null!);
            }
            ctx.IASetVertexBuffer(1, null!, 0);
            ctx.PSSetShaderResource(2, null!);
            ctx.PSSetShaderResource(3, null!);
            ctx.PSSetShaderResource(4, null!);
            ctx.PSSetShaderResource(5, null!);
            ctx.PSSetShaderResource(6, null!);
            ctx.PSSetSampler(0, _sampler);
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
            UploadBlend(g, sm);
            _gpu.Add(g);
            v += sm.Vertices.Length;
            t += sm.Indices.Length / 3;
        }
        MeshViewport.SceneVertexCount = v;
        MeshViewport.SceneTriangleCount = t;
    }

    private void UploadScene(LoadedScene scene)
    {
        var perf = Stopwatch.StartNew();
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
        RenderPerf.Write("UploadScene items=" + scene.Items.Count
            + " verts=" + v
            + " tris=" + t
            + " ms=" + perf.ElapsedMilliseconds);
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
            _gpuFrameSharedHit++;
            return existing;
        }
        _gpuFrameNewGeom++;
        var g = new GpuSub { Refs = 1 };
        g.VB = _device.CreateBuffer(sm.Vertices, BindFlags.VertexBuffer);
        g.IB = _device.CreateBuffer(sm.Indices, BindFlags.IndexBuffer);
        g.IndexCount = (uint)sm.Indices.Length;
        ApplySurface(g, sm);
        if (sm.TextureDds != null && sm.TextureDds.Length > 0)
            g.Srv = GetOrCreateSrv(sm.TextureDds);
        if (sm.SpecularDds != null && sm.SpecularDds.Length > 0) g.SpecSrv = GetOrCreateSrv(sm.SpecularDds);
        UploadBlend(g, sm);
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

    private void ShiftGpuDown(int removed)
    {
        var perf = Stopwatch.StartNew();
        ReleaseItem(removed);
        if (_sceneGpu.Count == 0)
        {
            RenderPerf.Write("ShiftGpuDown removed=" + removed + " moved=0 ms=" + perf.ElapsedMilliseconds);
            return;
        }
        var keys = new List<int>();
        foreach (var k in _sceneGpu.Keys)
            if (k > removed) keys.Add(k);
        keys.Sort();
        var moved = new GpuItem[keys.Count];
        for (int i = 0; i < keys.Count; i++)
        {
            moved[i] = _sceneGpu[keys[i]];
            _sceneGpu.Remove(keys[i]);
        }
        for (int i = 0; i < keys.Count; i++)
            _sceneGpu[keys[i] - 1] = moved[i];
        RenderPerf.Write("ShiftGpuDown removed=" + removed + " moved=" + keys.Count + " gpu=" + _sceneGpu.Count + " ms=" + perf.ElapsedMilliseconds);
    }

    private void ShiftGpuUp(int inserted)
    {
        var perf = Stopwatch.StartNew();
        var keys = new List<int>();
        foreach (var k in _sceneGpu.Keys)
            if (k >= inserted) keys.Add(k);
        if (keys.Count == 0)
        {
            RenderPerf.Write("ShiftGpuUp inserted=" + inserted + " moved=0 ms=" + perf.ElapsedMilliseconds);
            return;
        }
        keys.Sort();
        for (int i = keys.Count - 1; i >= 0; i--)
        {
            var gi = _sceneGpu[keys[i]];
            _sceneGpu.Remove(keys[i]);
            _sceneGpu[keys[i] + 1] = gi;
        }
        RenderPerf.Write("ShiftGpuUp inserted=" + inserted + " moved=" + keys.Count + " gpu=" + _sceneGpu.Count + " ms=" + perf.ElapsedMilliseconds);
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
        var gi = new GpuItem { Transform = item.Transform, BornFrame = _frameNo };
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
            _gpuFrameNewSrv++;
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
        _gridItemCount = -1;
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
        public Vector4 ColorShift;
        public Vector4 NormalShift;
    }

    // Alpha cards blend. Everything else stays opaque diffuse, even if the DDS has an alpha channel.
    private static void ApplySurface(GpuSub g, LoadedMeshData.Sub sm)
    {
        g.Unlit = false;
        g.Cutoff = 0f;
        // Ground with grass in its name is a solid surface, not a cutout plant card.
        if (sm.TerrainBlend != null || (sm.BlendWeights != null &&
            (sm.MaterialName.StartsWith("G3_Nature_Ground_", StringComparison.OrdinalIgnoreCase) ||
             sm.MaterialName.StartsWith("G3_Nature_Trans_", StringComparison.OrdinalIgnoreCase))))
        {
            g.Alpha = g.Web = false;
            return;
        }
        g.Web = IsWeb(sm.MaterialName) || IsWeb(sm.DiffuseTextureName);
        g.Alpha = g.Web || sm.AlphaBlend || IsAlphaCard(sm.MaterialName) || IsAlphaCard(sm.DiffuseTextureName);
    }

    private static bool IsWeb(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.ToLowerInvariant();
        if (n.Contains("cobweb") || n.Contains("spiderweb") || n.Contains("spider_web") || n.Contains("spinnweb")) return true;
        return n.Contains("spider") && (n.Contains("web") || n.Contains("netz"));
    }

    private static bool IsAlphaCard(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.ToLowerInvariant();
        return n.Contains("spider") || n.Contains("decal") || n.Contains("plant")
            || n.Contains("grass") || n.Contains("fern") || n.Contains("reed")
            || n.Contains("wheat") || n.Contains("leaf") || n.Contains("flower")
            || n.Contains("ivy") || n.Contains("vine") || n.Contains("moss")
            || n.Contains("weed") || n.Contains("herb") || n.Contains("bush")
            || n.Contains("shrub") || n.Contains("billboard")
            || n.Contains("frond") || n.Contains("needle") || n.Contains("foliage")
            || n.Contains("sprite") || n.Contains("imposter") || n.Contains("lilypad")
            || n.Contains("lily_pad") || n.Contains("seaweed") || n.Contains("hanging")
            || n.Contains("underbrush") || n.Contains("vegetation") || n.Contains("cobweb")
            || n.Contains("spiderweb") || n.Contains("banner") || n.Contains("curtain")
            || n.Contains("feather") || n.Contains("roots") || n.Contains("_root")
            || n.Contains("hair") || n.Contains("lash") || n.Contains("beard")
            || n.Contains("brow") || n.Contains("mustache") || n.Contains("moustache")
            || n.Contains("hay") || n.Contains("straw") || n.Contains("thatch")
            || n.Contains("bed")
            || n.Contains("stubble") || n.Contains("driedgrass") || n.Contains("dry_grass")
            || n.Contains("heu") || n.Contains("stroh");
    }

    /// <summary>New props fade in, and the far edge of the slider fades out, so a chunk does not pop.</summary>
    private float PropFade(LoadedScene.Item item, GpuItem gi, Vector3 eye)
    {
        if (item.Terrain || item.Water) return 1f;
        float birth = Math.Clamp((_frameNo - gi.BornFrame) / 18f, 0.08f, 1f);
        float reach = SceneCulling.ReachFor(item.WorldRadius, _streamRadius);
        Vector3 d = item.WorldCenter - eye;
        float dist = MathF.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
        float start = reach * 0.72f;
        float edge = 1f;
        if (dist > start && reach > start + 1f)
            edge = Math.Clamp((reach - dist) / (reach - start), 0f, 1f);
        return MathF.Min(birth, edge);
    }

    private unsafe void WriteMaterial(ID3D11DeviceContext1 context, Vector4 overlay, float alphaCut, bool alphaCard = false, bool web = false, float fade = 1f, GpuSub? surface = null, float time = 0f)
    {
        float w = fade < 0.98f ? Math.Clamp(fade, 0.05f, 0.98f) : 0f;
        var mapped = context.Map(_materialCb, 0, MapMode.WriteDiscard);
        *(MaterialCb*)mapped.DataPointer.ToPointer() = new MaterialCb
        {
            Overlay = overlay,
            Extra = new Vector4(alphaCut, alphaCard ? 1f : 0f, web ? 1f : 0f, w),
            ColorShift = surface?.ColorVelocity * time ?? Vector4.Zero,
            NormalShift = surface?.NormalVelocity * time ?? Vector4.Zero
        };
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
        _rsTint?.Dispose();
        _depthRead?.Dispose();
        _rsWater?.Dispose();
        _rsSolid?.Dispose();
        _alphaBlend?.Dispose();
        _terrainSampler?.Dispose();
        _sampler?.Dispose();
        _materialCb?.Dispose();
        _transform?.Dispose();
        _contactPipeline?.Dispose();
        _terrainPipeline?.Dispose();
        _pipeline?.Dispose();
    }

    private sealed class GpuSub : IDisposable
    {
        public ID3D11Buffer VB = null!;
        public ID3D11Buffer IB = null!;
        public uint IndexCount;
        public ID3D11ShaderResourceView? Srv; // may be cached (not owned)
        public ID3D11ShaderResourceView? SpecSrv; // cached
        public ID3D11ShaderResourceView? Second, DetailA, DetailB, NormalA, NormalB; // owned by _srvCache
        public Vector4 ColorVelocity, NormalVelocity;
        public ID3D11Buffer? Samples, ContactBuffer;
        public ID3D11ShaderResourceView?[]? ContactMaps; // owned by _srvCache
        public bool Alpha;
        public bool Web;
        public bool Unlit;
        public float Cutoff;
        public int Refs;
        public void Dispose() { ContactBuffer?.Dispose(); ContactBuffer = null; Samples?.Dispose(); Samples = null; IB?.Dispose(); IB = null!; VB?.Dispose(); VB = null!; }
    }
    private sealed class GpuItem : IDisposable
    {
        public Matrix4x4 Transform = Matrix4x4.Identity;
        public readonly List<GpuSub> Subs = new List<GpuSub>();
        public ID3D11ShaderResourceView? Srv; // cached, not owned
        public long LastUsedFrame;
        public long BornFrame;
        public void Dispose() => Subs.Clear();
    }
}
