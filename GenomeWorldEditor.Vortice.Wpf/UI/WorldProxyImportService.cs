using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>
/// World proxy import service: landscape discovery/loading and the Android port
/// of the "load sector by node bbox" selection (GenomeDataViewer.loadWholeSectorForNode).
/// UI (MainWindow) only calls into this service and updates lists/scene.
/// </summary>
internal sealed class WorldProxyImportService
{
    private readonly WpfResourceResolver _resolver;
    private readonly PakStore _paks;
    private readonly Action<string> _log;

    public WorldProxyImportService(WpfResourceResolver resolver, PakStore paks, Action<string> log)
    {
        _resolver = resolver;
        _paks = paks;
        _log = log;
    }

    // ===== Android port: isLandMeshName =====
    public static bool IsLandMeshName(string? name)
    {
        if (name == null) return false;
        string n = name.ToLowerInvariant();
        return n.Contains("land") || n.Contains("levelmesh") || n.Contains("terrain") || n.Contains("_lm") || n.Contains("ground");
    }

    // ===== Android port: aabbContains =====
    // b = [minG3X, minG3Zup, minG3Ynorth, maxG3X, maxG3Zup, maxG3Ynorth]
    private static bool AabbContains(float[] b, float gx, float gyNorth, float gzUp, float pad)
    {
        if (b == null || b.Length < 6) return false;
        return gx >= b[0] - pad && gx <= b[3] + pad
            && gzUp >= b[1] - pad && gzUp <= b[4] + pad
            && gyNorth >= b[2] - pad && gyNorth <= b[5] + pad;
    }

    // ===== Landscape discovery (proxy landscapes list) =====
    public List<string> FindLandscapePaths(string? region)
    {
        var hits = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in _resolver.Roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var p in Directory.EnumerateFiles(root, "*.xcmsh", SearchOption.AllDirectories))
            {
                string file = Path.GetFileName(p);
                // Cells are the world-space terrain. A parent folder named Landscape also
                // holds local props (Xardas tower, dungeon kits) and the lowpoly world,
                // which stacked on the cells or landed at the origin in Myrtana.
                if (file.IndexOf("Landscape_Cell", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (file.IndexOf("Lowpoly", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string n = p.Replace('\\', '/');
                if (!string.IsNullOrEmpty(region) && n.IndexOf(region, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!seen.Add(file)) continue;
                hits.Add(p);
            }
        }
        return hits.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // ===== Landscape mesh loading (background friendly, one IndexRoots per batch) =====
    public System.Collections.Generic.List<(string path, LoadedMeshData mesh)> LoadLandscapeMeshes(List<string> paths, Action<(double v, double m, string status, string line)>? prog = null)
    {
        _resolver.Paks = _paks;
        _resolver.IndexRoots();
        var list = new System.Collections.Generic.List<(string, LoadedMeshData)>();
        int total = paths.Count;
        for (int i = 0; i < total; i++)
        {
            string p = paths[i];
            try
            {
                var mesh = _resolver.LoadMeshFromPath(p);
                if (mesh != null)
                {
                    try
                    {
                        var assetImport = new AssetImportService(_resolver, _paks, s => { });
                        assetImport.BindTextures(p, mesh, indexRoots: false);
                    }
                    catch { }
                    list.Add((p, mesh));
                }
                else
                {
                    prog?.Invoke(((double)(i + 1), (double)total, $"Loading landscapes {i + 1}/{total}...", $"skip {Path.GetFileName(p)}: mesh null"));
                }
                prog?.Invoke(((double)(i + 1), (double)total, $"Loading landscapes {i + 1}/{total}...", Path.GetFileName(p) ?? p));
            }
            catch (Exception ex)
            {
                prog?.Invoke(((double)(i + 1), (double)total, $"Loading landscapes {i + 1}/{total}...", $"skip {Path.GetFileName(p)}: {ex.Message}"));
            }
        }
        return list;
    }

    /// <summary>World and Nordmar landscape import. The tower is a local mesh; its matrix is in the CStat node, not identity.</summary>
    public int AppendXardasTower(LoadedScene scene, string? region)
    {
        if (scene == null) return 0;
        if (!string.IsNullOrEmpty(region) && region.IndexOf("Nordmar", StringComparison.OrdinalIgnoreCase) < 0)
            return 0;
        foreach (var it in scene.Items)
        {
            string blob = (it.Name ?? "") + " " + (it.Mesh?.SourceName ?? "");
            if (blob.IndexOf("Xardas", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _log("Xardas tower already in the scene");
                return 0;
            }
        }
        _resolver.Paks = _paks;
        _resolver.IndexRoots();
        var insts = FindXardasInstances();
        if (insts.Count == 0)
        {
            _log("Xardas tower: no node placement found");
            return 0;
        }
        int added = 0;
        foreach (var inst in insts)
        {
            string fileName = Path.GetFileName(inst.Ref ?? "") ?? "";
            if (fileName.Length == 0 || SceneHasFile(scene, fileName)) continue;
            LoadedMeshData? mesh = null;
            try { mesh = _resolver.LoadMeshByName(inst.Ref); } catch { mesh = null; }
            if (mesh == null) { _log($"Xardas tower mesh missing: {inst.Ref}"); continue; }
            try
            {
                var assetImport = new AssetImportService(_resolver, _paks, s => { });
                assetImport.BindTextures(inst.Ref ?? fileName, mesh, indexRoots: false);
            }
            catch { }
            var m = inst.WorldMatrix != null && inst.WorldMatrix.Length >= 16 ? (float[])inst.WorldMatrix.Clone() : null;
            Matrix4x4 tr = Matrix4x4.Identity;
            if (m != null)
            {
                GenomeCoords.ShiftMatrix(m);
                tr = new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
            }
            var c = Vector3.Transform(mesh.Center, tr);
            string name = string.IsNullOrEmpty(inst.EntityName) ? fileName : inst.EntityName;
            scene.Items.Add(new LoadedScene.Item
            {
                Mesh = mesh, Transform = tr, OriginalTransform = tr, WorldCenter = c, OriginalWorldCenter = c,
                WorldRadius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax,
                Name = name, SourceFile = inst.FileUri ?? inst.Ref ?? "",
                Kind = LoadedScene.StreamKind.Node
            });
            added++;
            _log($"Xardas tower placed: {fileName} at ({tr.M41:0.#}, {tr.M42:0.#}, {tr.M43:0.#})");
        }
        return added;
    }

    private List<WorldIndex.Inst> FindXardasInstances()
    {
        var list = new List<WorldIndex.Inst>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        byte[] needle = Encoding.ASCII.GetBytes("Xardas_Tower");
        foreach (var root in _resolver.Roots)
        {
            if (!Directory.Exists(root)) continue;
            IEnumerable<string> nodes;
            try { nodes = Directory.EnumerateFiles(root, "*.node", SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var path in nodes)
            {
                try
                {
                    if (!ContainsBytes(path, needle)) continue;
                    var nf = NodeFile.Read(File.ReadAllBytes(path));
                    foreach (var meshRef in nf.MeshRefs)
                    {
                        string meshName = meshRef.MeshFileName ?? "";
                        if (meshName.IndexOf("Xardas", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        float x = 0, y = 0, z = 0;
                        if (meshRef.WorldMatrix != null && meshRef.WorldMatrix.Length >= 16)
                        {
                            x = meshRef.WorldMatrix[12]; y = meshRef.WorldMatrix[13]; z = meshRef.WorldMatrix[14];
                        }
                        string sig = meshName + "|" + MathF.Round(x) + "|" + MathF.Round(y) + "|" + MathF.Round(z);
                        if (!seen.Add(sig)) continue;
                        list.Add(new WorldIndex.Inst(path, meshName, meshRef.WorldMatrix, false, meshRef.EntityName ?? "", Path.GetFileName(path) ?? ""));
                    }
                }
                catch (Exception ex) { _log($"xardas node skip {Path.GetFileName(path)}: {ex.Message}"); }
            }
        }
        return list;
    }

    private static bool SceneHasFile(LoadedScene scene, string fileName)
    {
        foreach (var it in scene.Items)
        {
            if ((it.Mesh?.SourceName ?? "").IndexOf(fileName, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if ((it.Name ?? "").IndexOf(fileName, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if ((it.SourceFile ?? "").IndexOf(fileName, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    private static bool ContainsBytes(string path, byte[] needle)
    {
        var window = new byte[1 << 20];
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        int filled = 0;
        while (true)
        {
            int n = fs.Read(window, filled, window.Length - filled);
            filled += n;
            if (window.AsSpan(0, filled).IndexOf(needle) >= 0) return true;
            if (n == 0) return false;
            int keep = needle.Length - 1;
            if (filled > keep)
            {
                Buffer.BlockCopy(window, filled - keep, window, 0, keep);
                filled = keep;
            }
        }
    }

    // ===== secdat resolution for a landscape (best effort) =====
    public List<string> ResolveSecdats(LoadedScene.Item landscape)
    {
        var list = new List<string>();
        if (landscape == null || string.IsNullOrEmpty(landscape.SourceFile)) return list;
        string baseName = Path.GetFileNameWithoutExtension(landscape.SourceFile) ?? landscape.SourceFile;
        string? dir = null;
        try { dir = Path.GetDirectoryName(landscape.SourceFile); } catch { dir = null; }
        if (dir != null && Directory.Exists(dir))
        {
            foreach (var f in Directory.EnumerateFiles(dir, baseName + ".secdat"))
            {
                if (!list.Contains(f)) list.Add(f);
            }
        }
        foreach (var root in _resolver.Roots)
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                foreach (var h in Directory.EnumerateFiles(root, baseName + ".secdat", SearchOption.AllDirectories))
                {
                    if (!list.Contains(h)) list.Add(h);
                }
            }
            catch { }
        }
        return list;
    }

    private string? ResolveFileByName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        try
        {
            if (_resolver.ReadBytesByName(name) != null) return name;
        }
        catch { }
        try
        {
            string fn = Path.GetFileName(name ?? "");
            if (string.IsNullOrEmpty(fn)) return null;
            foreach (var root in _resolver.Roots)
            {
                if (!Directory.Exists(root)) continue;
                try
                {
                    var hits = Directory.EnumerateFiles(root, fn, SearchOption.AllDirectories).Take(1).ToList();
                    if (hits.Count > 0) return hits[0];
                }
                catch { }
            }
        }
        catch { }
        return null;
    }

    // ===== Android port: filter world index instances by node bbox =====
    // Android (loadWholeSectorForNode): box = nb +/- 2000; skip land meshes; aabbContains(box, cx, cy, cz, 0);
    // optional allowedSources filter (from secdat lrent/node refs); dedup by fileUri|ref|cx,cy,cz.
    public (WorldIndex index, List<WorldIndex.Inst> inside, List<string> usedFiles) FilterSectorsByNodeBBox(Vector3? min, Vector3? max, List<string>? secdatFiles, Action<string>? report = null, WorldIndex? cachedIndex = null)
    {
        float[] box = null;
        if (min.HasValue && max.HasValue)
        {
            box = new float[] { min.Value.X - 2000f, min.Value.Y - 2000f, min.Value.Z - 2000f, max.Value.X + 2000f, max.Value.Y + 2000f, max.Value.Z + 2000f };
        }

        var allowedSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (secdatFiles != null)
        {
            foreach (var su in secdatFiles)
            {
                byte[]? sb = null;
                try { sb = _resolver.ReadBytesByName(su); } catch { }
                if (sb == null)
                {
                    try { if (File.Exists(su)) sb = File.ReadAllBytes(su); } catch { }
                }
                if (sb == null) continue;
                try
                {
                    var sec = SecDat.Read(sb);
                    foreach (var lr in sec.LrentdatFiles)
                    {
                        string? u = ResolveFileByName(lr);
                        if (u != null) allowedSources.Add(u.ToLowerInvariant());
                    }
                    foreach (var nr in sec.NodeFiles)
                    {
                        string? u = ResolveFileByName(nr);
                        if (u != null) allowedSources.Add(u.ToLowerInvariant());
                    }
                }
                catch { }
            }
        }

        WorldIndex index;
        int files;
        int added;
        if (cachedIndex != null && cachedIndex.Instances.Count > 0)
        {
            index = cachedIndex;
            files = cachedIndex.IndexedFiles.Count;
            added = 0;
            report?.Invoke($"Using world index already in memory: instances={index.Instances.Count}");
        }
        else
        {
            var wsvc = new WorldImportService(_resolver, _paks, s => report?.Invoke(s));
            (index, files, added) = wsvc.BuildIndexFromPaksAndRoots(report: report, progress: null);
        }
        report?.Invoke($"Filtering sectors by landscape bbox... index instances={index.Instances.Count} files={files} added={added}");
        if (box != null)
        {
            _log($"BBox filter: box=[{box[0]},{box[1]},{box[2]} -> {box[3]},{box[4]},{box[5]}]");
        }

        var inside = new List<WorldIndex.Inst>();
        var seen = new HashSet<string>();
        for (int i = 0; i < index.Instances.Count; i++)
        {
            var inst = index.Instances[i];
            if (inst == null || inst.Ref == null || inst.Ref.Length == 0) continue;
            if (IsLandMeshName(inst.Ref)) continue;
            if (inst.WorldMatrix == null || inst.WorldMatrix.Length < 16) continue;
            // Box is render-space (X, up, north). AabbContains compares file (X, north, up)
            // against that box: up lands on Y, north lands on Z. Same swap as GenomeCoords.
            if (box != null && !AabbContains(box, inst.Cx, inst.Cy, inst.Cz, 0f)) continue;
            if (allowedSources.Count > 0)
            {
                string fu = inst.FileUri ?? "";
                if (!allowedSources.Contains(fu.ToLowerInvariant())) continue;
            }
            string k = (inst.FileUri ?? "") + "|" + (inst.Ref ?? "") + "|" + inst.Cx + "," + inst.Cy + "," + inst.Cz;
            if (!seen.Add(k)) continue;
            inside.Add(inst);
        }
        var idx = new WorldIndex();
        foreach (var inst in inside) idx.Add(inst);
        var usedFiles = new List<string>();
        var usedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var inst in inside)
        {
            if (!string.IsNullOrEmpty(inst.FileUri) && usedSet.Add(inst.FileUri)) usedFiles.Add(inst.FileUri);
        }
        report?.Invoke($"bbox hits={inside.Count} files={usedFiles.Count}");
        _log($"BBox filter done: inside={inside.Count} (index instances={index.Instances.Count})");
        return (idx, inside, usedFiles);
    }

    // ===== Import sectors by landscape bbox (Android loadWholeSectorForNode selection) =====
    public (LoadedScene scene, int filteredCount, List<string> files) ImportSectorsByLandscape(LoadedScene.Item? landscape, List<string>? secdatFiles, Action<string>? report = null, Action<double,double,string>? progress = null, WorldIndex? cachedIndex = null)
    {
        if (!TryResolveLandscapeAabb(landscape, out var min, out var max))
        {
            report?.Invoke("Import sectors (bbox): no landscape bounds");
            return (new LoadedScene(), 0, new List<string>());
        }
        if (secdatFiles == null && cachedIndex == null && landscape != null) secdatFiles = ResolveSecdats(landscape);
        var ext = max - min;
        _log($"Import sectors by bbox: min={min} max={max} ext={ext} secdatFiles={secdatFiles?.Count ?? 0} cached={cachedIndex != null}");
        var (index, inside, usedFiles) = FilterSectorsByNodeBBox(min, max, secdatFiles, report, cachedIndex);
        var wsvc = new WorldImportService(_resolver, _paks, s => report?.Invoke(s));
        var scene = wsvc.BuildSceneFromIndex(index, report, progress);
        return (scene, inside.Count, usedFiles);
    }

    /// <summary>
    /// Sector objects already placed by Build World. Centers are render-space, same as the landscape AABB.
    /// Meshes are shared. The landscape cell itself is left out.
    /// </summary>
    public (LoadedScene scene, int filteredCount, List<string> files) TakeItemsInsideLandscape(LoadedScene source, LoadedScene.Item? landscape)
    {
        var files = new List<string>();
        var scene = new LoadedScene();
        if (source == null || !TryResolveLandscapeAabb(landscape, out var min, out var max))
            return (scene, -1, files);
        const float pad = 2000f;
        float minX = min.X - pad, maxX = max.X + pad;
        float minY = min.Y - pad, maxY = max.Y + pad;
        float minZ = min.Z - pad, maxZ = max.Z + pad;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < source.Items.Count; i++)
        {
            var it = source.Items[i];
            if (it.Terrain || it.Mesh == null) continue;
            if (IsLandMeshName(it.Name) || IsLandMeshName(Path.GetFileName(it.SourceFile ?? ""))) continue;
            var c = it.WorldCenter;
            if (c.X < minX || c.X > maxX || c.Y < minY || c.Y > maxY || c.Z < minZ || c.Z > maxZ) continue;
            scene.Items.Add(new LoadedScene.Item
            {
                Mesh = it.Mesh,
                Transform = it.Transform,
                OriginalTransform = it.OriginalTransform,
                TextureDds = it.TextureDds,
                WorldCenter = it.WorldCenter,
                OriginalWorldCenter = it.OriginalWorldCenter,
                WorldRadius = it.WorldRadius,
                LocalMin = it.LocalMin,
                LocalMax = it.LocalMax,
                Name = it.Name ?? "",
                SourceFile = it.SourceFile ?? "",
                Guid = it.Guid ?? "",
                Template = it.Template ?? "",
                ViewportOnly = it.ViewportOnly,
                Water = it.Water,
                Kind = it.Kind
            });
            string src = it.SourceFile ?? "";
            if (src.Length > 0 && seen.Add(src)) files.Add(src);
        }
        FitScene(scene);
        _log($"BBox filter from scene: inside={scene.Items.Count} files={files.Count} (scene items={source.Items.Count})");
        return (scene, scene.Items.Count, files);
    }

    private bool TryResolveLandscapeAabb(LoadedScene.Item? landscape, out Vector3 min, out Vector3 max)
    {
        if (TryLandscapeAabb(landscape, out min, out max)) return true;
        if (landscape != null && !string.IsNullOrEmpty(landscape.SourceFile))
        {
            try
            {
                var mesh = _resolver.LoadMeshFromPath(landscape.SourceFile);
                if (mesh != null && TryMeshAabb(mesh, Matrix4x4.Identity, out min, out max)) return true;
            }
            catch { }
        }
        min = default;
        max = default;
        return false;
    }

    private static void FitScene(LoadedScene scene)
    {
        if (scene.Items.Count == 0) return;
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            var r = new Vector3(it.WorldRadius);
            lo = Vector3.Min(lo, it.WorldCenter - r);
            hi = Vector3.Max(hi, it.WorldCenter + r);
        }
        scene.Center = (lo + hi) * 0.5f;
        scene.Radius = (hi - lo).Length() * 0.5f;
        if (scene.Radius < 1f) scene.Radius = 1f;
    }

    // Chunk AABB in render space (X, up, north). The old center±radius cube covered a sphere
    // around the cell and, with a default radius, the origin. Android keeps objects inside the node box.
    private static bool TryLandscapeAabb(LoadedScene.Item? landscape, out Vector3 min, out Vector3 max)
    {
        min = default;
        max = default;
        if (landscape == null) return false;
        if (HasExtent(landscape.LocalMin, landscape.LocalMax))
            return TransformAabb(landscape.LocalMin, landscape.LocalMax, landscape.Transform, out min, out max);
        return TryMeshAabb(landscape.Mesh, landscape.Transform, out min, out max);
    }

    private static bool TryMeshAabb(LoadedMeshData mesh, Matrix4x4 transform, out Vector3 min, out Vector3 max)
    {
        min = default;
        max = default;
        if (mesh == null) return false;
        if (HasExtent(mesh.LocalMin, mesh.LocalMax))
            return TransformAabb(mesh.LocalMin, mesh.LocalMax, transform, out min, out max);
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        bool any = false;
        if (mesh.SubMeshes != null)
        {
            foreach (var sm in mesh.SubMeshes)
            {
                if (sm?.Vertices == null) continue;
                for (int i = 0; i < sm.Vertices.Length; i++)
                {
                    var p = sm.Vertices[i].Position;
                    lo = Vector3.Min(lo, p);
                    hi = Vector3.Max(hi, p);
                    any = true;
                }
            }
        }
        if (!any || !HasExtent(lo, hi)) return false;
        return TransformAabb(lo, hi, transform, out min, out max);
    }

    private static bool TransformAabb(Vector3 lmin, Vector3 lmax, Matrix4x4 tr, out Vector3 min, out Vector3 max)
    {
        min = new Vector3(float.MaxValue);
        max = new Vector3(float.MinValue);
        var corners = new[]
        {
            new Vector3(lmin.X, lmin.Y, lmin.Z), new Vector3(lmax.X, lmin.Y, lmin.Z),
            new Vector3(lmax.X, lmin.Y, lmax.Z), new Vector3(lmin.X, lmin.Y, lmax.Z),
            new Vector3(lmin.X, lmax.Y, lmin.Z), new Vector3(lmax.X, lmax.Y, lmin.Z),
            new Vector3(lmax.X, lmax.Y, lmax.Z), new Vector3(lmin.X, lmax.Y, lmax.Z)
        };
        for (int i = 0; i < corners.Length; i++)
        {
            var w = Vector3.Transform(corners[i], tr);
            min = Vector3.Min(min, w);
            max = Vector3.Max(max, w);
        }
        return HasExtent(min, max);
    }

    private static bool HasExtent(Vector3 min, Vector3 max) => (max - min).LengthSquared() > 1f;
}
