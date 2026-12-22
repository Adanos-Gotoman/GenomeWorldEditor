using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal sealed class ActorSkinData
{
    public XactActor Actor = null!;
    public Matrix4x4[] RestGlobals = Array.Empty<Matrix4x4>();
    public Matrix4x4[] InvBind = Array.Empty<Matrix4x4>();
    public VertexPositionNormalTexture[][] BindPose = Array.Empty<VertexPositionNormalTexture[]>();
    public int[][] VertToOrg = Array.Empty<int[]>();
    public int[] SubMeshToActorMesh = Array.Empty<int>();
}

internal sealed class MeshImportResult
{
    public LoadedMeshData Mesh = new();
    public ActorSkinData? Skin;
    public bool IsActor;
}

internal sealed class AssetImportService
{
    private readonly WpfResourceResolver _resolver;
    private readonly PakStore _paks;
    private readonly Action<string> _log;

    // Cool gray shared by the viewport and browser previews.
    internal const byte CollisionRed = 178, CollisionGreen = 184, CollisionBlue = 190;
    private static readonly byte[] CollisionTintDds = MakeCollisionTint();

    public AssetImportService(WpfResourceResolver resolver, PakStore paks, Action<string> log)
    {
        _resolver = resolver;
        _paks = paks;
        _log = log;
    }

    private static byte[] MakeCollisionTint()
    {
        const int w = 4;
        const int h = 4;
        var dds = new byte[128 + w * h * 4];
        dds[0] = (byte)'D'; dds[1] = (byte)'D'; dds[2] = (byte)'S'; dds[3] = (byte)' ';
        WriteU32(dds, 4, 124);
        WriteU32(dds, 8, 0x100F);
        WriteU32(dds, 12, h);
        WriteU32(dds, 16, w);
        WriteU32(dds, 20, w * 4);
        WriteU32(dds, 28, 1);
        WriteU32(dds, 76, 32);
        WriteU32(dds, 80, 0x40);
        WriteU32(dds, 88, 32);
        WriteU32(dds, 92, 0x00ff0000);
        WriteU32(dds, 96, 0x0000ff00);
        WriteU32(dds, 100, 0x000000ff);
        WriteU32(dds, 104, 0xff000000);
        WriteU32(dds, 108, 0x1000);
        for (int i = 0; i < w * h; i++)
        {
            int o = 128 + i * 4;
            dds[o] = CollisionBlue;
            dds[o + 1] = CollisionGreen;
            dds[o + 2] = CollisionRed;
            dds[o + 3] = 0xFF;
        }
        return dds;
    }

    private static void WriteU32(byte[] dst, int offset, long value)
    {
        dst[offset] = (byte)value;
        dst[offset + 1] = (byte)(value >> 8);
        dst[offset + 2] = (byte)(value >> 16);
        dst[offset + 3] = (byte)(value >> 24);
    }

    public MeshImportResult LoadMeshFile(string path)
    {
        _log($"Import mesh: {path}");
        string ext = Path.GetExtension(path).ToLowerInvariant();
        byte[] raw = File.ReadAllBytes(path);
        _log($"  size={raw.Length} header={BitConverter.ToString(raw.Take(Math.Min(16, raw.Length)).ToArray())}");

        LoadedMeshData loaded;
        ActorSkinData? actorSkin = null;
        if (ext == ".spt")
        {
            LoadedMeshData? tree = _resolver.LoadMeshFromPath(path);
            if (tree == null || tree.SubMeshes == null || tree.SubMeshes.Length == 0)
                throw new InvalidOperationException("SpeedTree mesh was not built.\nFile: " + path);
            tree.SourceName = Path.GetFileName(path) ?? path;
            BindTextures(path, tree);
            _log($"  spt: subs={tree.SubMeshes.Length}");
            return new MeshImportResult { Mesh = tree, Skin = null, IsActor = false };
        }
        if (ext == ".xnvmsh")
        {
            XmshData cooked = XnvmshParser.Parse(raw);
            int verts = cooked.SubMeshes.Count > 0 ? cooked.SubMeshes[0].Positions.Count / 3 : 0;
            int tris = cooked.SubMeshes.Count > 0 ? cooked.SubMeshes[0].Indices.Count / 3 : 0;
            _log($"  xnvmsh: verts={verts} tris={tris} (cook x100 cm)");
            loaded = BuildLoadedMesh(cooked);
            loaded.SourceName = Path.GetFileName(path) ?? path;
            for (int si = 0; si < loaded.SubMeshes.Length; si++)
                loaded.SubMeshes[si].TextureDds = CollisionTintDds;
            return new MeshImportResult { Mesh = loaded, Skin = null, IsActor = false };
        }
        if (ext == ".xact" || ext == "._xmac" || ext == ".xmac")
        {
            try
            {
                var actor = XactActor.Read(raw, Path.GetFileName(path) ?? path);
                _log($"  XactActor: nodes={actor.Nodes.Count} meshes={actor.Meshes.Count} materials={actor.Materials.Count}");
                var built = BuildActorMeshData(actor, Path.GetFileName(path) ?? path);
                loaded = built.mesh;
                actorSkin = built.skin;
                _log($"  ActorMesh: subs={loaded.SubMeshes.Length} skinned={actorSkin != null}");
            }
            catch (Exception exActor)
            {
                _log("  XactActor parse failed, fallback to old parser: " + exActor.Message);
                XmshData mesh = new XmshData();
                bool needsZUp = false;
                try { mesh = XactParser.Parse(path); _log($"  XactParser(FXA): subs={mesh.SubMeshes.Count}"); needsZUp = mesh.SubMeshes.Count > 0; }
                catch (Exception ex0) { _log("  XactParser(FXA): " + ex0.Message); mesh = new XmshData(); }
                if (mesh.SubMeshes.Count == 0)
                {
                    try { mesh = XmshParser.Parse(path); _log($"  XmshParser: subs={mesh.SubMeshes.Count}"); needsZUp = false; }
                    catch (Exception ex1) { _log("  XmshParser(xact): " + ex1.Message); mesh = new XmshData(); }
                }
                if (mesh.SubMeshes.Count == 0)
                {
                    _log("  trying XactGeometryParser...");
                    try { mesh = ToXmshData(XactGeometryParser.Parse(path)); _log($"  XactGeometryParser: subs={mesh.SubMeshes.Count}"); needsZUp = mesh.SubMeshes.Count > 0; }
                    catch (Exception ex2) { _log("  XactGeometryParser failed: " + ex2.Message); mesh = new XmshData(); }
                }
                if (needsZUp) { XmshParser.ApplyZUpTransform(mesh); _log("  applied G3 Z-up transform"); }
                if (mesh.SubMeshes.Count == 0)
                    throw new InvalidOperationException($"Mesh parsed but no submeshes found.\nFile: {path}\nSize: {raw.Length}\nHeader: {BitConverter.ToString(raw.Take(Math.Min(16, raw.Length)).ToArray())}");
                loaded = BuildLoadedMesh(mesh);
            }
        }
        else
        {
            XmshData mesh = new XmshData();
            try { mesh = XmshParser.Parse(path); }
            catch (Exception ex1)
            {
                _log("  XmshParser failed: " + ex1.Message);
                mesh = new XmshData();
            }
            if (mesh.SubMeshes.Count == 0)
            {
                _log("  XmshParser returned 0 submeshes, trying XactGeometryParser fallback...");
                try
                {
                    var act = XactGeometryParser.Parse(path);
                    var m2 = ToXmshData(act);
                    if (m2.SubMeshes.Count > 0) { mesh = m2; _log($"  fallback XactGeometryParser: subs={mesh.SubMeshes.Count}"); }
                }
                catch (Exception ex2) { _log("  fallback failed: " + ex2.Message); }
            }
            _log($"  parsed: subs={mesh.SubMeshes.Count}");
            if (mesh.SubMeshes.Count == 0)
                throw new InvalidOperationException($"Mesh parsed but no submeshes found.\nFile: {path}\nSize: {raw.Length}\nHeader: {BitConverter.ToString(raw.Take(Math.Min(16, raw.Length)).ToArray())}");
            loaded = BuildLoadedMesh(mesh);
        }

        BindTextures(path, loaded);
        return new MeshImportResult { Mesh = loaded, Skin = actorSkin, IsActor = ext == ".xact" || ext == ".xmac" || ext == "._xmac" };
    }

    public static (LoadedMeshData mesh, ActorSkinData? skin) BuildActorMeshData(XactActor a, string sourceName)
    {
        var mesh = new LoadedMeshData { SourceName = sourceName };
        var subs = new List<LoadedMeshData.Sub>();
        var bindPose = new List<VertexPositionNormalTexture[]>();
        var vertToOrg = new List<int[]>();
        var subMeshToActorMesh = new List<int>();

        for (int mi = 0; mi < a.Meshes.Count; mi++)
        {
            var m = a.Meshes[mi];
            if (m.SubMeshes.Count == 0)
            {
                var (sub, bp, v2o) = BuildActorBatch(m, 0, m.Faces.Length, a, mi);
                if (sub != null)
                {
                    if (a.Materials.Count > 0)
                    {
                        int matId = Math.Min(mi, a.Materials.Count - 1);
                        var mat = a.Materials[matId];
                        sub.MaterialName = !string.IsNullOrWhiteSpace(mat.Name) ? mat.Name : (mat.DiffusePath ?? "");
                        sub.DiffuseTextureName = mat.DiffusePath ?? "";
                    }
                    subs.Add(sub); bindPose.Add(bp); vertToOrg.Add(v2o); subMeshToActorMesh.Add(mi);
                }
            }
            else
            {
                foreach (var sm in m.SubMeshes)
                {
                    var (sub, bp, v2o) = BuildActorBatch(m, sm.IndexStart, sm.IndexCount, a, mi);
                    if (sub != null)
                    {
                        if (sm.MaterialId >= 0 && sm.MaterialId < a.Materials.Count)
                        {
                            var mat = a.Materials[sm.MaterialId];
                            sub.MaterialName = !string.IsNullOrWhiteSpace(mat.Name) ? mat.Name : (mat.DiffusePath ?? "");
                        sub.DiffuseTextureName = mat.DiffusePath ?? "";
                        }
                        subs.Add(sub); bindPose.Add(bp); vertToOrg.Add(v2o); subMeshToActorMesh.Add(mi);
                    }
                }
            }
        }

        mesh.SubMeshes = subs.ToArray();
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        foreach (var s in mesh.SubMeshes)
            for (int vi = 0; vi < s.Vertices.Length; vi++)
            { var p = s.Vertices[vi].Position; min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        if (max.X < min.X) { min = new Vector3(-1); max = new Vector3(1); }
        mesh.LocalMin = min; mesh.LocalMax = max; mesh.Center = (min + max) * 0.5f; mesh.Radius = Math.Max(0.001f, (max - min).Length() * 0.5f);

        var skin = new ActorSkinData { Actor = a, BindPose = bindPose.ToArray(), VertToOrg = vertToOrg.ToArray(), SubMeshToActorMesh = subMeshToActorMesh.ToArray() };
        skin.RestGlobals = AnimationRuntime.ComputeGlobals(a, null, 0);
        skin.InvBind = new Matrix4x4[skin.RestGlobals.Length];
        for (int i = 0; i < skin.RestGlobals.Length; i++) { Matrix4x4.Invert(skin.RestGlobals[i], out skin.InvBind[i]); }
        return (mesh, skin);
    }

    private static (LoadedMeshData.Sub? sub, VertexPositionNormalTexture[] bindPose, int[] vertToOrg) BuildActorBatch(XactActor.Mesh m, int indexStart, int indexCount, XactActor a, int meshIndex)
    {
        if (indexCount <= 0 || indexStart < 0 || indexStart + indexCount > m.Faces.Length)
            return (null, Array.Empty<VertexPositionNormalTexture>(), Array.Empty<int>());
        int triCount = indexCount / 3;
        var verts = new VertexPositionNormalTexture[triCount * 3];
        var idx = new uint[triCount * 3];
        var v2o = new int[triCount * 3];
        for (int t = 0; t < triCount; t++)
        {
            for (int c = 0; c < 3; c++)
            {
                int fi = indexStart + t * 3 + c;
                int org = m.Faces[fi];
                int split = m.VNFaces[fi];
                int vi = t * 3 + c;
                Vector3 pos = org * 3 + 2 < m.OrgVerts.Length ? new Vector3(m.OrgVerts[org * 3], m.OrgVerts[org * 3 + 1], m.OrgVerts[org * 3 + 2]) : Vector3.Zero;
                Vector3 nrm = split * 3 + 2 < m.VNormals.Length ? new Vector3(m.VNormals[split * 3], m.VNormals[split * 3 + 1], m.VNormals[split * 3 + 2]) : Vector3.UnitZ;
                Vector2 uv = split * 2 + 1 < m.TVerts.Length ? new Vector2(m.TVerts[split * 2], m.TVerts[split * 2 + 1]) : Vector2.Zero;
                verts[vi] = new VertexPositionNormalTexture(pos, nrm, uv);
                idx[vi] = (uint)vi;
                v2o[vi] = org;
            }
        }
        var sub = new LoadedMeshData.Sub { Vertices = verts, Indices = idx };
        return (sub, (VertexPositionNormalTexture[])verts.Clone(), v2o);
    }

    public static XmshData ToXmshData(XactMeshData act)
    {
        var mesh = new XmshData();
        foreach (var s in act.SubMeshes)
        {
            var sm = new XmshData.SubMesh();
            sm.MaterialName = s.MaterialName; sm.Positions.AddRange(s.Positions); sm.Uvws.AddRange(s.Uvws); sm.Indices.AddRange(s.Indices);
            mesh.SubMeshes.Add(sm);
        }
        return mesh;
    }

    public static XmshData? TryParseMeshForPreview(byte[] bytes, string ext, string name)
    {
        XmshData? mesh = null;
        bool needsZUp = false;
        if (ext == ".spt")
        {
            try { mesh = SptFile.BuildPreview(bytes); } catch { mesh = null; }
            if (mesh == null || mesh.SubMeshes.Count == 0) return null;
            FitSptPreview(mesh);
            FlipSptPreviewV(mesh);
            return mesh;
        }
        if (ext == ".xnvmsh")
        {
            try { mesh = XnvmshParser.Parse(bytes); } catch { mesh = null; }
            return mesh != null && mesh.SubMeshes.Count > 0 ? mesh : null;
        }
        if (ext == ".xact" || ext == ".xmac" || ext == "._xmac")
        {
            try { mesh = XactParser.Parse(bytes, name); needsZUp = mesh != null && mesh.SubMeshes.Count > 0; } catch { }
        }
        if (mesh == null || mesh.SubMeshes.Count == 0)
        {
            try { mesh = XmshParser.Parse(bytes); needsZUp = false; } catch { }
        }
        if ((mesh == null || mesh.SubMeshes.Count == 0) && (ext == ".xact" || ext == ".xmac" || ext == "._xmac"))
        {
            try { mesh = ToXmshData(XactGeometryParser.Parse(bytes, name)); needsZUp = mesh != null && mesh.SubMeshes.Count > 0; } catch { }
        }
        if (mesh == null || mesh.SubMeshes.Count == 0) return null;
        if (needsZUp) { try { XmshParser.ApplyZUpTransform(mesh); } catch { } }
        return mesh;
    }

    static void FlipSptPreviewV(XmshData mesh)
    {
        for (int si = 0; si < mesh.SubMeshes.Count; si++)
        {
            var sm = mesh.SubMeshes[si];
            string n = (sm.MaterialName ?? "").ToLowerInvariant();
            if (!n.Contains("leaf")) continue;
            for (int i = 1; i < sm.Uvws.Count; i += 3)
                sm.Uvws[i] = 1f - sm.Uvws[i];
        }
    }

    static void FitSptPreview(XmshData mesh)
    {
        float extent = 0f;
        for (int si = 0; si < mesh.SubMeshes.Count; si++)
        {
            var sm = mesh.SubMeshes[si];
            for (int i = 0; i < sm.Positions.Count; i++)
            {
                float a = sm.Positions[i];
                if (a < 0f) a = -a;
                if (a > extent) extent = a;
            }
        }
        float s = extent < 400f ? 100f : 1f;
        for (int si = 0; si < mesh.SubMeshes.Count; si++)
        {
            var sm = mesh.SubMeshes[si];
            for (int i = 0; i + 2 < sm.Positions.Count; i += 3)
            {
                float x = sm.Positions[i] * s;
                float y = sm.Positions[i + 1] * s;
                float z = sm.Positions[i + 2] * s;
                sm.Positions[i] = x;
                sm.Positions[i + 1] = z;
                sm.Positions[i + 2] = y;
            }
        }
    }

    public static LoadedMeshData BuildLoadedMesh(XmshData mesh)
    {
        var data = new LoadedMeshData();
        var subs = new List<LoadedMeshData.Sub>(mesh.SubMeshes.Count);
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        bool hasPos = false;
        foreach (var sm in mesh.SubMeshes)
        {
            int vcount = sm.Positions.Count / 3;
            if (vcount == 0 || sm.Indices.Count == 0) continue;
            var verts = new VertexPositionNormalTexture[vcount];
            for (int i = 0; i < vcount; i++)
            {
                int o = i * 3;
                var p = new Vector3(sm.Positions[o], sm.Positions[o + 1], sm.Positions[o + 2]);
                var uv = i * 3 < sm.Uvws.Count ? new Vector2(sm.Uvws[i * 3], sm.Uvws[i * 3 + 1]) : Vector2.Zero;
                verts[i] = new VertexPositionNormalTexture(p, Vector3.UnitY, uv);
                min = Vector3.Min(min, p); max = Vector3.Max(max, p); hasPos = true;
            }
            var normals = new Vector3[vcount];
            for (int i = 0; i + 2 < sm.Indices.Count; i += 3)
            {
                int ia = (int)sm.Indices[i]; int ib = (int)sm.Indices[i + 1]; int ic = (int)sm.Indices[i + 2];
                if ((uint)ia >= (uint)vcount || (uint)ib >= (uint)vcount || (uint)ic >= (uint)vcount) continue;
                Vector3 a = verts[ia].Position; Vector3 b = verts[ib].Position; Vector3 c = verts[ic].Position;
                Vector3 n = Vector3.Cross(b - a, c - a); float len = n.Length(); if (len > 1e-8f) n /= len; else n = Vector3.UnitY;
                normals[ia] += n; normals[ib] += n; normals[ic] += n;
            }
            for (int i = 0; i < vcount; i++) { var n = normals[i]; float len = n.Length(); n = len > 1e-8f ? n / len : Vector3.UnitY; verts[i] = new VertexPositionNormalTexture(verts[i].Position, n, verts[i].TextureCoordinate); }
            subs.Add(new LoadedMeshData.Sub { Vertices = verts, Indices = sm.Indices.ToArray(), MaterialName = sm.MaterialName,
                DiffuseTextureName = sm.DiffuseTexture ?? "", BlendWeights = sm.BlendWeights,
                BlendNormals = sm.BlendNormals, BlendUvs = sm.BlendUvs });
        }
        data.SubMeshes = subs.ToArray();
        if (hasPos) { data.LocalMin = min; data.LocalMax = max; data.Center = (min + max) * 0.5f; var extv = max - min; data.Radius = Math.Max(extv.X, Math.Max(extv.Y, extv.Z)) * 0.5f; if (data.Radius < 0.0001f) data.Radius = 1f; }
        return data;
    }

    public void BindTextures(string meshPath, LoadedMeshData mesh, bool indexRoots = true)
    {
        try
        {
            _resolver.Paks = _paks;
            if (indexRoots)
            {
                string? dir = Path.GetDirectoryName(meshPath);
                if (dir != null)
                {
                    _resolver.AddRoot(dir);
                    var cur = new DirectoryInfo(dir);
                    for (int i = 0; i < 6 && cur != null; i++)
                    {
                        bool isDriveRoot = cur.Parent == null;
                        if (!isDriveRoot) _resolver.AddRoot(cur.FullName);
                        try
                        {
                            foreach (var sib in cur.GetDirectories())
                            {
                                string n = sib.Name.ToLowerInvariant();
                                if (n.Contains("material") || n.Contains("image") || n.Contains("texture") || n.Contains("mesh") || n.Contains("compiled") || n.Equals("data", StringComparison.OrdinalIgnoreCase))
                                    _resolver.AddRoot(sib.FullName);
                            }
                        }
                        catch { /* access denied etc */ }
                        cur = isDriveRoot ? null : cur.Parent;
                    }
                }
                _resolver.IndexRoots();
            }
            int bound = 0;
            string meshBase = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(Path.GetFileName(meshPath) ?? ""));
            var terrain = meshBase.Contains("Landscape", StringComparison.OrdinalIgnoreCase)
                ? new Dictionary<LoadedMeshData.Sub, VertexBlend>() : null;
            foreach (var sm in mesh.SubMeshes)
            {
                sm.TerrainBlend = null;
                string matName = (sm.MaterialName ?? "").Trim().TrimEnd('_');
                // Image files are looked up by name. Parsing a multi-megabyte composite DDS as an
                // .xshmat walks the whole file and was stalling world indexing for every tree.
                byte[]? tex = TryDirectImage(sm.DiffuseTextureName);
                if (tex == null || tex.Length == 0) tex = TryDirectImage(sm.MaterialName);
                bool namedImage = IsImageFileName(sm.DiffuseTextureName) || IsImageFileName(sm.MaterialName);
                if ((tex == null || tex.Length == 0) && !namedImage)
                {
                var material = _resolver.TryLoadMaterialTextures(sm.MaterialName);
                tex = material?.DiffuseDds;
                if (material?.Blend is { } graph && sm.BlendWeights != null)
                {
                    try
                    {
                        sm.TerrainBlend = TerrainBinding.Create(sm, graph, _resolver.TryLoadTextureByNameDirect);
                        if (sm.TerrainBlend != null)
                        {
                            tex = sm.TerrainBlend.First;
                            terrain?.Add(sm, graph);
                            _log($"  Terrain blend: {matName} | {graph.First.Color.Image} -> {graph.Second.Color.Image}");
                        }
                        else _log($"  Terrain fallback: {matName} (check images and UV channels)");
                    }
                    catch (Exception ex) { _log($"  Terrain fallback: {matName}: {ex.Message}"); }
                }
                if ((tex == null || tex.Length == 0) && matName != (sm.MaterialName ?? "")) tex = _resolver.TryLoadTextureDdsForMaterial(matName);
                if (tex == null || tex.Length == 0) tex = _resolver.TryLoadTextureByNameDirect(sm.MaterialName);
                if ((tex == null || tex.Length == 0) && !string.IsNullOrWhiteSpace(sm.DiffuseTextureName))
                {
                    tex = _resolver.TryLoadTextureDdsForMaterial(sm.DiffuseTextureName);
                    if (tex == null || tex.Length == 0) tex = _resolver.TryLoadTextureByNameDirect(sm.DiffuseTextureName);
                    if (tex == null || tex.Length == 0)
                    {
                        string diffBase = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(sm.DiffuseTextureName));
                        if (string.IsNullOrWhiteSpace(diffBase)) diffBase = Path.GetFileNameWithoutExtension(sm.DiffuseTextureName);
                        tex = _resolver.TryLoadTextureByBaseName(diffBase);
                    }
                    if (tex == null || tex.Length == 0) tex = _resolver.TryLoadCompiledColor(sm.DiffuseTextureName);
                    if (tex != null && tex.Length > 0) _log($"  texture fallback by diffusePath: {sm.DiffuseTextureName}");
                }
                if (tex == null || tex.Length == 0)
                {
                    string baseName = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(matName));
                    if (string.IsNullOrWhiteSpace(baseName)) baseName = Path.GetFileNameWithoutExtension(matName);
                    tex = _resolver.TryLoadTextureByBaseName(baseName);
                    if (tex != null && tex.Length > 0) _log($"  texture fallback by basename: {baseName}");
                }
                if (tex == null || tex.Length == 0)
                    tex = ActorSheetFallback(meshBase, matName, sm.DiffuseTextureName);
                if (IsCard(matName) || IsCard(sm.DiffuseTextureName)) sm.AlphaBlend = true;
                if ((tex == null || tex.Length == 0) && AllowFuzzyMaterial(matName))
                {
                    var fuzzy = _resolver.ResolveByNameContains(matName);
                    if (fuzzy != null)
                    {
                        _log($"  fuzzy material match: {matName} -> {fuzzy}");
                        var mat2 = _resolver.TryLoadMaterialTextures(System.IO.Path.GetFileName(fuzzy));
                        tex = mat2?.DiffuseDds;
                        if (tex == null) tex = _resolver.TryLoadTextureDdsForMaterial(System.IO.Path.GetFileName(fuzzy));
                    }
                }
                if ((tex == null || tex.Length == 0) && !string.IsNullOrWhiteSpace(meshBase))
                {
                    tex = _resolver.TryLoadTextureByBaseName(meshBase);
                    if (tex != null && tex.Length > 0) _log($"  texture fallback by mesh basename: {meshBase}");
                }
                if (IsBarrier(matName) || IsBarrier(sm.MaterialName))
                {
                    var barrier = _resolver.TryLoadTextureByNameDirect("G3_Special_Magic_Barrier_05.dds")
                        ?? _resolver.TryLoadTextureByNameDirect("G3_Special_Magic_Barrier_05");
                    if (barrier != null && barrier.Length > 0) tex = barrier;
                }
                else if ((tex == null || tex.Length == 0) && (IsWaterfall(matName) || IsWaterfall(sm.MaterialName)))
                {
                    tex = _resolver.TryLoadTextureByNameDirect("G3_Special_Waterfall_01_Diffuse_01.dds")
                        ?? _resolver.TryLoadTextureByNameDirect("G3_Special_Waterfall_01_Diffuse_01")
                        ?? _resolver.TryLoadTextureByBaseName("G3_Special_Waterfall_01_Diffuse_01");
                }
                }
                if (tex != null && tex.Length > 0) { sm.TextureDds = tex; bound++; _log($"  texture bound: {sm.MaterialName}"); }
                else
                {
                    string? matPath = _resolver.ResolveByName(sm.MaterialName);
                    string hints = "";
                    try
                    {
                        var matBytes = _resolver.ReadBytesByName(sm.MaterialName);
                        if (matBytes != null)
                        {
                            var md = XshmatParser.Parse(matBytes);
                            hints = $" diff='{md.DiffuseTexture}' hints={md.TextureHints.Count} strings={md.Strings.Count}";
                            if (md.TextureHints.Count > 0) hints += " first='" + md.TextureHints[0] + "'";
                        }
                    }
                    catch { }
                    _log($"  texture not found for material: {sm.MaterialName} (matResolved={(matPath ?? "null")}){hints}");
                }
            }
            if (terrain is { Count: > 1 })
                TerrainBoundaries.Apply(mesh, terrain, _resolver.TryLoadTextureByNameDirect, _log);
            _log($"Textures bound: {bound}/{mesh.SubMeshes.Length} (roots={_resolver.Roots.Count} paks={_paks.Paks.Count})");
        }
        catch (Exception ex) { _log("BindTextures error: " + ex.Message); }
    }

    byte[]? ActorSheetFallback(string meshBase, string matName, string diffuse)
    {
        string blob = ((meshBase ?? "") + " " + (matName ?? "") + " " + (diffuse ?? "")).ToLowerInvariant();
        bool actor = blob.Contains("head") || blob.Contains("body") || blob.Contains("fat")
            || blob.Contains("hero") || blob.Contains("face") || blob.Contains("hair");
        if (!actor) return null;
        bool lash = blob.Contains("lash");
        bool hair = blob.Contains("hair") || blob.Contains("beard") || blob.Contains("brow") || blob.Contains("mustache") || blob.Contains("moustache");
        bool face = blob.Contains("face") || blob.Contains("neck");
        bool fatHead = (meshBase ?? "").Contains("Fat", StringComparison.OrdinalIgnoreCase)
            && (meshBase ?? "").Contains("Head", StringComparison.OrdinalIgnoreCase);
        if (lash) return null;
        if (hair)
            return _resolver.TryLoadCompiledColor("G3_Animation_Head_Hair_Myrtana_01_S1");
        if (fatHead && face)
            return _resolver.TryLoadCompiledColor("G3_Animation_Head_Main_01_S1");
        if ((meshBase ?? "").Contains("Smith", StringComparison.OrdinalIgnoreCase))
            return _resolver.TryLoadTextureDdsForMaterial("G3_Animation_Body_FatSmith_01_A");
        if ((meshBase ?? "").Contains("Fat", StringComparison.OrdinalIgnoreCase)
            && (meshBase ?? "").Contains("Trader", StringComparison.OrdinalIgnoreCase))
            return _resolver.TryLoadTextureDdsForMaterial("G3_Animation_Body_FatAssTrader_01_A");
        if ((meshBase ?? "").Contains("Slave", StringComparison.OrdinalIgnoreCase) && (meshBase ?? "").Contains("Fat", StringComparison.OrdinalIgnoreCase))
            return _resolver.TryLoadCompiledColor("G3_Human_FattSlave_Body_Diffuse_S1")
                ?? _resolver.TryLoadTextureDdsForMaterial("G3_Animation_Body_FatSlave");
        return null;
    }

    byte[]? TryDirectImage(string? name)
    {
        if (!IsImageFileName(name)) return null;
        return _resolver.TryLoadTextureByNameDirect(name);
    }

    static bool IsImageFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string leaf = name.Replace('\\', '/');
        int slash = leaf.LastIndexOf('/');
        if (slash >= 0) leaf = leaf.Substring(slash + 1);
        return leaf.EndsWith(".dds", StringComparison.OrdinalIgnoreCase)
            || leaf.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)
            || leaf.EndsWith(".ximg", StringComparison.OrdinalIgnoreCase)
            || leaf.EndsWith("._ximg", StringComparison.OrdinalIgnoreCase)
            || leaf.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || leaf.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
            || leaf.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsCard(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.ToLowerInvariant();
        return n.Contains("hair") || n.Contains("lash") || n.Contains("beard")
            || n.Contains("brow") || n.Contains("mustache") || n.Contains("moustache");
    }

    static bool AllowFuzzyMaterial(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length < 8) return false;
        if (name.IndexOf('_') < 0) return false;
        string n = name.Trim().ToLowerInvariant();
        if (n is "default standard" or "face" or "hair" or "eye" or "eyes" or "skin" or "neck") return false;
        return true;
    }

    static bool IsBarrier(string? name) =>
        !string.IsNullOrEmpty(name) && name.Contains("barrier", StringComparison.OrdinalIgnoreCase);

    static bool IsWaterfall(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.Contains("waterfall", StringComparison.OrdinalIgnoreCase)
            || name.Contains("falls", StringComparison.OrdinalIgnoreCase)
            || name.Contains("water_fall", StringComparison.OrdinalIgnoreCase);
    }
}
