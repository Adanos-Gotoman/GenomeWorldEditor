using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>One compiler sector cell. The square is 100 m, centered on the filename.</summary>
public sealed class SectorCell
{
    public string Title { get; init; } = "";
    public string FileName { get; init; } = "";
    public string Path { get; init; } = "";
    public float X { get; init; }
    public float Z { get; init; }
    public float MinX { get; init; }
    public float MaxX { get; init; }
    public float MinZ { get; init; }
    public float MaxZ { get; init; }
    public override string ToString() => Title.Length > 0 ? Title : FileName;
}

/// <summary>ContextBox of one sector file. X/Z are the filename axes. Up is file altitude when HasUp is set.</summary>
public readonly struct SectorFootprint
{
    public readonly float MinX, MinZ, MaxX, MaxZ, MinUp, MaxUp;
    public readonly bool HasUp;
    public SectorFootprint(float minX, float minZ, float maxX, float maxZ, float minUp, float maxUp, bool hasUp)
    {
        MinX = minX; MinZ = minZ; MaxX = maxX; MaxZ = maxZ;
        MinUp = minUp; MaxUp = maxUp; HasUp = hasUp;
    }
}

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

    const float BBoxPad = 2000f;

    // Same test Import sectors uses: render-space landscape box, file (X, north, up) = (Cx, Cy, Cz).
    private static bool FilePointInRenderBox(Vector3 min, Vector3 max, float cx, float cy, float cz)
    {
        float[] box =
        {
            min.X - BBoxPad, min.Y - BBoxPad, min.Z - BBoxPad,
            max.X + BBoxPad, max.Y + BBoxPad, max.Z + BBoxPad
        };
        return AabbContains(box, cx, cy, cz, 0f);
    }

    private static bool IsBBoxCandidate(WorldIndex.Inst inst)
    {
        if (inst == null || inst.Ref == null || inst.Ref.Length == 0) return false;
        if (IsLandMeshName(inst.Ref)) return false;
        return inst.WorldMatrix != null && inst.WorldMatrix.Length >= 16;
    }

    // Check the leaf only: the full-resolution cells also live in a folder named LOD.
    private static bool IsProxyLod(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (WorldImportService.IsLandscapeLod(name)) return true;
        // An unnumbered _LOD.xlmsh is a container. Inspect its actual render mesh.
        if (name.EndsWith(".xlmsh", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("._xlmsh", StringComparison.OrdinalIgnoreCase)) return false;
        string stem = Path.GetFileNameWithoutExtension(name.Replace('\\', '/'));
        return stem.EndsWith("_LOD", StringComparison.OrdinalIgnoreCase);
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
                if (IsProxyLod(file)) continue;
                string n = p.Replace('\\', '/');
                if (!string.IsNullOrEmpty(region) && n.IndexOf(region, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!seen.Add(file)) continue;
                hits.Add(p);
            }
        }
        return hits.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Names are G3_World_01_x{X}y0z{Z}_CStat. Every X and Z is 5000 mod 10000.
    // The compiler cell is the 10000 cm square centered on that point. A 20000 step
    // on the axis is a missing neighbor, not a wider cell. ContextBox in the
    // sibling .lrgeodat is the geometry footprint (X, up, filename z), not this square.
    const float SectorCellHalf = 5000f;
    static readonly Regex SectorNameRx = new(
        @"_x(-?\d+)y(-?\d+)z(-?\d+)_CStat\.(lrgeodat|node|lrentdat|lrent)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static readonly Regex GridNameRx = new(
        @"^C(\d+)_x(-?\d+)_z(-?\d+)\.lrgeodat$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Cell center from a compiler file name. X and Z are east and north, in centimeters. Y in the name is 0.</summary>
    public static bool TryCellFromFileName(string? path, out float x, out float z)
    {
        x = z = 0f;
        if (string.IsNullOrEmpty(path)) return false;
        var m = SectorNameRx.Match(System.IO.Path.GetFileName(path));
        if (!m.Success) return false;
        if (!int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ix)) return false;
        if (!int.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iz)) return false;
        x = ix;
        z = iz;
        return true;
    }

    /// <summary>Cells of one open world. Original shelves are *_CStat, 100 m. A grid compile is C{meters}_x_z, and _Dyn is not a second cell.</summary>
    public List<SectorCell> FindWorldCells(string worldDir)
    {
        var hits = new List<SectorCell>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(worldDir) || !Directory.Exists(worldDir)) return hits;
        IEnumerable<string> files;
        try { files = Directory.EnumerateFiles(worldDir, "*.lrgeodat", SearchOption.AllDirectories); }
        catch { return hits; }
        foreach (string p in files)
        {
            string file = Path.GetFileName(p);
            if (!seen.Add(file)) continue;
            if (!TryWorldCell(file, out int x, out int z, out float half, out int meters)) continue;
            hits.Add(new SectorCell
            {
                Title = string.Format(CultureInfo.InvariantCulture, "x {0,8}   z {1,8}   {2,3} m", x, z, meters),
                FileName = file,
                Path = p,
                X = x,
                Z = z,
                MinX = x - half,
                MaxX = x + half,
                MinZ = z - half,
                MaxZ = z + half
            });
        }
        hits.Sort((a, b) =>
        {
            int c = a.Z.CompareTo(b.Z);
            if (c != 0) return c;
            c = a.X.CompareTo(b.X);
            return c != 0 ? c : string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase);
        });
        return hits;
    }

    static bool TryWorldCell(string file, out int x, out int z, out float half, out int meters)
    {
        x = z = meters = 0;
        half = 0f;
        var grid = GridNameRx.Match(file);
        if (grid.Success
            && int.TryParse(grid.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out meters)
            && meters > 0 && meters <= 10000
            && int.TryParse(grid.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
            && int.TryParse(grid.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out z))
        {
            half = meters * 50f;
            return true;
        }
        var stat = SectorNameRx.Match(file);
        if (!stat.Success) return false;
        if (!file.EndsWith(".lrgeodat", StringComparison.OrdinalIgnoreCase)) return false;
        if (!int.TryParse(stat.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out x)) return false;
        if (!int.TryParse(stat.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out z)) return false;
        half = SectorCellHalf;
        meters = 100;
        return true;
    }

    /// <summary>Geometry footprint from ContextBox. Null when the box is missing or infinite.</summary>
    public static SectorFootprint? TryReadContextBox(string path)
    {
        try
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 40 || Encoding.ASCII.GetString(data, 0, 8) != "GENOMFLE") return null;
            int tableOff = BitConverter.ToInt32(data, 10);
            if (tableOff < 14 || tableOff > data.Length - 8) return null;
            var table = ReadStringTable(data, tableOff);
            if (table == null) return null;
            int pos = 14;
            if (!Skip(data, ref pos, 2) || data[pos++] == 0) return null;
            if (!Skip(data, ref pos, 3) || !TakeString(data, table, ref pos, out _)) return null;
            if (!Skip(data, ref pos, 3)) return null;
            if (!TakeU16(data, ref pos, out _)) return null;
            if (!TakeU16(data, ref pos, out int propSys)) return null;
            if (!TakeI32(data, ref pos, out int size)) return null;
            int sizeStart = pos;
            if (propSys < 81 && !TakeString(data, table, ref pos, out _)) return null;
            if (propSys < 82) pos += 20;
            int end = sizeStart + size;
            if (end > tableOff) end = tableOff;
            if (end > data.Length) end = data.Length;
            if (!TakeU16(data, ref pos, out _)) return null;
            if (!TakeI32(data, ref pos, out int count) || count < 0 || count > 64) return null;
            for (int i = 0; i < count; i++)
            {
                if (!TakeString(data, table, ref pos, out string name)) return null;
                if (!TakeString(data, table, ref pos, out string type)) return null;
                if (!TakeU16(data, ref pos, out _)) return null;
                if (!TakeI32(data, ref pos, out int psz) || psz < 0 || pos + psz > data.Length) return null;
                if (name == "ContextBox" && type == "bCBox" && psz >= 24)
                {
                    float minX = BitConverter.ToSingle(data, pos);
                    float minUp = BitConverter.ToSingle(data, pos + 4);
                    float minZ = BitConverter.ToSingle(data, pos + 8);
                    float maxX = BitConverter.ToSingle(data, pos + 12);
                    float maxUp = BitConverter.ToSingle(data, pos + 16);
                    float maxZ = BitConverter.ToSingle(data, pos + 20);
                    if (maxX < minX) (minX, maxX) = (maxX, minX);
                    if (maxZ < minZ) (minZ, maxZ) = (maxZ, minZ);
                    if (maxUp < minUp) (minUp, maxUp) = (maxUp, minUp);
                    const float lim = 2_000_000f;
                    if (!float.IsFinite(minX) || !float.IsFinite(minZ) || !float.IsFinite(maxX) || !float.IsFinite(maxZ)) return null;
                    if (MathF.Abs(minX) >= lim || MathF.Abs(minZ) >= lim || MathF.Abs(maxX) >= lim || MathF.Abs(maxZ) >= lim) return null;
                    if (maxX - minX <= 1f || maxZ - minZ <= 1f) return null;
                    bool hasUp = float.IsFinite(minUp) && float.IsFinite(maxUp)
                        && MathF.Abs(minUp) < lim && MathF.Abs(maxUp) < lim
                        && maxUp - minUp > 1f && maxUp - minUp < 500000f;
                    return new SectorFootprint(minX, minZ, maxX, maxZ, minUp, maxUp, hasUp);
                }
                pos += psz;
            }
        }
        catch { }
        return null;
    }

    static List<string>? ReadStringTable(byte[] data, int tableOff)
    {
        int p = tableOff;
        if (p + 5 > data.Length) return null;
        if (BitConverter.ToInt32(data, p) != unchecked((int)0xDEADBEEF)) return null;
        p += 4;
        int flag = data[p++];
        var table = new List<string>();
        if (flag == 0) return table;
        if (p + 4 > data.Length) return null;
        int count = BitConverter.ToInt32(data, p);
        p += 4;
        if (count < 0 || count > 10000) return null;
        for (int i = 0; i < count; i++)
        {
            if (p + 2 > data.Length) return null;
            int len = BitConverter.ToUInt16(data, p);
            p += 2;
            if (len < 0 || p + len > data.Length) return null;
            table.Add(Encoding.Latin1.GetString(data, p, len));
            p += len;
        }
        return table;
    }

    static bool Skip(byte[] data, ref int pos, int n) { if (n < 0 || pos + n > data.Length) return false; pos += n; return true; }
    static bool TakeU16(byte[] data, ref int pos, out int v)
    {
        v = 0;
        if (pos + 2 > data.Length) return false;
        v = data[pos] | (data[pos + 1] << 8);
        pos += 2;
        return true;
    }
    static bool TakeI32(byte[] data, ref int pos, out int v)
    {
        v = 0;
        if (pos + 4 > data.Length) return false;
        v = BitConverter.ToInt32(data, pos);
        pos += 4;
        return true;
    }
    static bool TakeString(byte[] data, List<string> table, ref int pos, out string s)
    {
        s = "";
        if (!TakeU16(data, ref pos, out int idx)) return false;
        if (idx >= 0 && idx < table.Count) s = table[idx];
        return true;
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
            if (blob.IndexOf("Xardas_Tower", StringComparison.OrdinalIgnoreCase) >= 0 &&
                !IsProxyLod(it.Mesh?.SourceName) && !IsProxyLod(it.Name))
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
            if (fileName.Length == 0) continue;
            LoadedMeshData? mesh = null;
            try { mesh = _resolver.LoadMeshByName(inst.Ref); } catch { mesh = null; }
            if (mesh == null) { _log($"Xardas tower mesh missing: {inst.Ref}"); continue; }
            // An xlmsh can resolve to the same xcmsh as a direct reference,
            // or fall back to a numbered LOD when the primary mesh is missing.
            string resolved = Path.GetFileName(mesh.SourceName ?? "");
            if (IsProxyLod(resolved))
            {
                _log($"Xardas tower LOD skipped: {fileName} -> {resolved} ({inst.FileUri})");
                continue;
            }
            if (SceneHasFile(scene, string.IsNullOrEmpty(resolved) ? fileName : resolved))
            {
                _log($"Xardas tower duplicate skipped: {fileName} -> {resolved} ({inst.FileUri})");
                continue;
            }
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
                Name = name, SourceFile = inst.FileUri ?? inst.Ref ?? "", Guid = inst.Guid ?? "",
                Kind = LoadedScene.StreamKind.Node
            });
            added++;
            _log($"Xardas tower placed: {fileName} -> {resolved} ({inst.FileUri}) at ({tr.M41:0.#}, {tr.M42:0.#}, {tr.M43:0.#})");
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
                        string leaf = Path.GetFileName(meshName);
                        if (!leaf.Contains("Xardas_Tower", StringComparison.OrdinalIgnoreCase)) continue;
                        string ext = Path.GetExtension(leaf).TrimStart('.', '_');
                        if (!ext.Equals("xcmsh", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals("xlmsh", StringComparison.OrdinalIgnoreCase)) continue;
                        if (IsProxyLod(leaf) || IsProxyLod(meshRef.EntityName))
                        {
                            _log($"Xardas tower LOD skipped: {leaf} entity={meshRef.EntityName} ({path})");
                            continue;
                        }
                        float x = 0, y = 0, z = 0;
                        if (meshRef.WorldMatrix != null && meshRef.WorldMatrix.Length >= 16)
                        {
                            x = meshRef.WorldMatrix[12]; y = meshRef.WorldMatrix[13]; z = meshRef.WorldMatrix[14];
                        }
                        string sig = meshName + "|" + MathF.Round(x) + "|" + MathF.Round(y) + "|" + MathF.Round(z);
                        if (!seen.Add(sig)) continue;
                        list.Add(new WorldIndex.Inst(path, meshName, meshRef.WorldMatrix, false, false,
                            meshRef.EntityName ?? "", Path.GetFileName(path) ?? "", meshRef.Guid ?? ""));
                    }
                }
                catch (Exception ex) { _log($"xardas node skip {Path.GetFileName(path)}: {ex.Message}"); }
            }
        }
        return list;
    }

    private static bool SceneHasFile(LoadedScene scene, string fileName)
    {
        bool Same(string? value) => string.Equals(Path.GetFileName(value), fileName, StringComparison.OrdinalIgnoreCase);
        foreach (var it in scene.Items)
            if (Same(it.Mesh?.SourceName) || Same(it.Name) || Same(it.SourceFile)) return true;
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
            if (!IsBBoxCandidate(inst)) continue;
            if (min.HasValue && max.HasValue && !FilePointInRenderBox(min.Value, max.Value, inst.Cx, inst.Cy, inst.Cz)) continue;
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
    public static bool TryLandscapeRenderAabb(LoadedScene.Item? landscape, out Vector3 min, out Vector3 max)
        => TryLandscapeAabb(landscape, out min, out max);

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

    public sealed class BBoxAuditHit
    {
        public string Title = "";
        public string Name = "";
        public string File = "";
        public string Guid = "";
        public Vector3 Render;
    }

    public sealed class BBoxAuditResult
    {
        public int Landscapes;
        public int FromScene;
        public int FromDisk;
        public int Eligible;
        public int Single;
        public int Outside;
        public int Overlap;
        public int Gap;
        public int Missing;
        public int BorderOverlap;
        public int BorderGap;
        public int GuidFar;
        public long SumInBoxes;
        public WorldIndex ImportIndex = new WorldIndex();
        public int EmptyBoxes;
        public string Error = "";
        public readonly List<BBoxAuditHit> Problems = new List<BBoxAuditHit>();
        public int ProblemTotal;
    }

    /// <summary>
    /// Every indexed object against every Landscape_Cell box, using the same padded test as Import sectors.
    /// Identity is the entity GUID at one place. The same GUID at the other end of the map is another placement.
    /// A duplicate is one placement inside two landscape boxes. Border scan reports box overlap and gaps between cells.
    /// </summary>
    public BBoxAuditResult AuditLandscapeCoverage(WorldIndex index, LoadedScene? scene, Action<string> report, int[]? selected = null)
    {
        var result = new BBoxAuditResult();
        if (index == null || index.Instances.Count == 0)
        {
            result.Error = "The index is empty.";
            return result;
        }
        var paths = FindLandscapePaths(null);
        var boxes = new List<(string name, Vector3 min, Vector3 max)>();
        var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (scene != null)
        {
            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                if (it == null || !it.Terrain) continue;
                string fn = LandscapeFileName(it);
                if (fn.Length == 0 || fn.IndexOf("Landscape_Cell", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (IsProxyLod(fn)) continue;
                if (!TryLandscapeAabb(it, out var min, out var max)) continue;
                if (!have.Add(fn)) continue;
                boxes.Add((fn, min, max));
            }
        }
        result.FromScene = boxes.Count;
        for (int i = 0; i < paths.Count; i++)
        {
            string fn = Path.GetFileName(paths[i]) ?? "";
            if (fn.Length == 0 || !have.Add(fn)) continue;
            if ((i % 25) == 0)
                report?.Invoke("Landscape bounds " + (i + 1) + "/" + paths.Count);
            LoadedMeshData mesh = null;
            try { mesh = _resolver.LoadMeshFromPath(paths[i]); } catch { mesh = null; }
            if (mesh == null || !TryMeshAabb(mesh, Matrix4x4.Identity, out var min, out var max)) continue;
            boxes.Add((fn, min, max));
            result.FromDisk++;
        }
        result.Landscapes = boxes.Count;
        if (boxes.Count == 0)
        {
            result.Error = "There are no Landscape_Cell boxes.";
            return result;
        }

        const float cell = 20000f;
        var grid = new Dictionary<long, List<int>>();
        var broad = new List<int>();
        for (int b = 0; b < boxes.Count; b++)
        {
            float minX = boxes[b].min.X - BBoxPad, maxX = boxes[b].max.X + BBoxPad;
            float minZ = boxes[b].min.Z - BBoxPad, maxZ = boxes[b].max.Z + BBoxPad;
            int x0 = (int)Math.Floor(minX / cell);
            int x1 = (int)Math.Floor(maxX / cell);
            int z0 = (int)Math.Floor(minZ / cell);
            int z1 = (int)Math.Floor(maxZ / cell);
            if (x1 - x0 > 48 || z1 - z0 > 48) { broad.Add(b); continue; }
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    long key = ((long)x << 32) ^ (uint)z;
                    List<int> list;
                    if (!grid.TryGetValue(key, out list)) { list = new List<int>(); grid[key] = list; }
                    list.Add(b);
                }
            }
        }

        var counts = new int[boxes.Count];
        const int capEach = 1200;
        const float gapReach = 5000f;
        var dups = new List<BBoxAuditHit>();
        var gaps = new List<BBoxAuditHit>();
        var lost = new List<BBoxAuditHit>();
        bool selection = selected != null;
        var focus = selection ? new bool[boxes.Count] : null;
        var probes = new List<(string name, string file, string guid, float cx, float cy, float cz, Vector3 render)>();
        if (selected != null && scene != null)
        {
            for (int s = 0; s < selected.Length; s++)
            {
                int si = selected[s];
                if ((uint)si >= (uint)scene.Items.Count) continue;
                var it = scene.Items[si];
                if (it == null) continue;
                string fn = LandscapeFileName(it);
                bool land = it.Terrain || fn.IndexOf("Landscape_Cell", StringComparison.OrdinalIgnoreCase) >= 0;
                int boxAt = -1;
                if (land && fn.Length > 0)
                {
                    for (int b = 0; b < boxes.Count; b++)
                    {
                        if (string.Equals(boxes[b].name, fn, StringComparison.OrdinalIgnoreCase)) { boxAt = b; break; }
                    }
                }
                if (boxAt >= 0 && focus != null) focus[boxAt] = true;
                else
                {
                    var c = it.WorldCenter;
                    probes.Add((it.Name ?? fn, it.SourceFile ?? "", it.Guid ?? "", c.X, c.Z, c.Y, c));
                }
            }
        }
        bool anyFocus = false;
        if (focus != null)
        {
            for (int b = 0; b < focus.Length; b++) if (focus[b]) anyFocus = true;
        }
        if (selection && !anyFocus && probes.Count == 0)
        {
            result.Error = "Select an object. The bbox check runs only for that object.";
            return result;
        }
        if (!selection)
            ClassifyCoverageByGuid(index, boxes, grid, broad, cell, counts, result, dups, gaps, lost, capEach, gapReach);
        else if (anyFocus)
        {
            for (int i = 0; i < index.Instances.Count; i++)
            {
                var inst = index.Instances[i];
                if (!IsBBoxCandidate(inst)) continue;
                int nbox = 0;
                bool hitFocus = false;
                string first = "";
                string second = "";
                int gx = (int)Math.Floor(inst.Cx / cell);
                int gz = (int)Math.Floor(inst.Cy / cell);
                long key = ((long)gx << 32) ^ (uint)gz;
                List<int> bucket;
                if (grid.TryGetValue(key, out bucket))
                {
                    for (int k = 0; k < bucket.Count; k++)
                        NoteBox(boxes, counts, bucket[k], inst, focus, ref hitFocus, ref nbox, ref first, ref second, ref result.SumInBoxes);
                }
                for (int k = 0; k < broad.Count; k++)
                    NoteBox(boxes, counts, broad[k], inst, focus, ref hitFocus, ref nbox, ref first, ref second, ref result.SumInBoxes);
                if (!hitFocus) continue;
                result.Eligible++;
                string leaf = Path.GetFileName(inst.Ref ?? "");
                var render = GenomeCoords.FileToRender(inst.Cx, inst.Cy, inst.Cz);
                if (nbox == 0)
                {
                    result.Outside++;
                    float dist = NearestOutside(boxes, grid, broad, cell, inst.Cx, inst.Cy, inst.Cz, out string nearName);
                    if (dist <= gapReach)
                    {
                        result.Gap++;
                        if (gaps.Count < capEach)
                            AddAuditHit(gaps, "Gap: " + (dist / 100f).ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                                + " m past the edge of " + nearName + ". A box import does not take it",
                                leaf, inst.FileUri ?? "", inst.Guid ?? "", inst.Cx, inst.Cy, inst.Cz, render);
                    }
                    else
                    {
                        result.Missing++;
                        if (lost.Count < capEach)
                            AddAuditHit(lost, "Missing: no landscape covers it",
                                leaf, inst.FileUri ?? "", inst.Guid ?? "", inst.Cx, inst.Cy, inst.Cz, render);
                    }
                }
                else if (nbox == 1) result.Single++;
                else
                {
                    result.Overlap++;
                    if (dups.Count < capEach)
                        AddAuditHit(dups, "Duplicate: one object is in " + nbox + " landscapes (" + first
                            + (second.Length > 0 ? ", " + second : "") + "). The scene keeps one copy. Importing each cell on its own would add another",
                            leaf, inst.FileUri ?? "", inst.Guid ?? "", inst.Cx, inst.Cy, inst.Cz, render);
                }
            }
        }
        for (int p = 0; p < probes.Count; p++)
        {
            var probe = probes[p];
            int nbox = 0;
            string first = "";
            string second = "";
            CountProbe(boxes, grid, broad, cell, probe.cx, probe.cy, probe.cz, ref nbox, ref first, ref second);
            result.Eligible++;
            if (nbox == 0) result.Outside++;
            else if (nbox == 1) result.Single++;
            else result.Overlap++;
            if (nbox == 1) continue;
            string why = nbox == 0
                ? "Missing: no landscape covers it"
                : "Duplicate: one object is in " + nbox + " landscapes (" + first + (second.Length > 0 ? ", " + second : "") + ")";
            AddAuditHit(result.Problems, why, Path.GetFileName(probe.name), probe.file, probe.guid, probe.cx, probe.cy, probe.cz, probe.render);
        }
        if (!selection)
        {
            var borderOverlap = new List<BBoxAuditHit>();
            var borderGap = new List<BBoxAuditHit>();
            ScanLandscapeBorders(boxes, result, borderOverlap, borderGap, capEach, gapReach);
            result.Problems.AddRange(borderOverlap);
            result.Problems.AddRange(borderGap);
            result.Problems.AddRange(dups);
            result.Problems.AddRange(gaps);
            result.Problems.AddRange(lost);
            result.ProblemTotal = result.BorderOverlap + result.BorderGap + result.Overlap + result.Gap + result.Missing;
        }
        else
            result.ProblemTotal = result.Outside + result.Overlap;
        if (anyFocus && focus != null)
        {
            for (int b = 0; b < counts.Length; b++) if (focus[b] && counts[b] == 0) result.EmptyBoxes++;
        }
        else if (!selection)
        {
            for (int b = 0; b < counts.Length; b++) if (counts[b] == 0) result.EmptyBoxes++;
        }
        report?.Invoke("bbox audit: landscapes=" + result.Landscapes + " eligible=" + result.Eligible
            + " single=" + result.Single + " gap=" + result.Gap + " missing=" + result.Missing
            + " overlap=" + result.Overlap + " borderOverlap=" + result.BorderOverlap
            + " borderGap=" + result.BorderGap + " guidFar=" + result.GuidFar
            + " import=" + result.ImportIndex.Instances.Count
            + " emptyBoxes=" + result.EmptyBoxes);
        return result;
    }

    sealed class GuidAgg
    {
        public WorldIndex.Inst Inst;
        public List<int>? Boxes;
        public bool InBox;
        public float OutsideDist = float.MaxValue;
        public string Near = "";

        public GuidAgg(WorldIndex.Inst inst) { Inst = inst; }
    }

    static string AuditNormGuid(string guid)
    {
        if (string.IsNullOrEmpty(guid)) return "";
        var sb = new StringBuilder(32);
        for (int i = 0; i < guid.Length; i++)
        {
            char c = guid[i];
            if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
                sb.Append(char.ToUpperInvariant(c));
        }
        if (sb.Length != 32) return "";
        for (int i = 0; i < sb.Length; i++) if (sb[i] != '0') return sb.ToString();
        return "";
    }

    static string AuditObjectKey(WorldIndex.Inst inst)
    {
        string g = AuditNormGuid(inst.Guid);
        if (g.Length == 32) return g;
        return "noguid:" + (inst.FileUri ?? "") + "|" + (inst.Ref ?? "") + "|"
            + inst.Cx.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ","
            + inst.Cy.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ","
            + inst.Cz.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    }

    static void CollectBoxHits(List<(string name, Vector3 min, Vector3 max)> boxes, Dictionary<long, List<int>> grid, List<int> broad, float cell, float cx, float cy, float cz, List<int> dest)
    {
        dest.Clear();
        int gx = (int)Math.Floor(cx / cell);
        int gz = (int)Math.Floor(cy / cell);
        long key = ((long)gx << 32) ^ (uint)gz;
        List<int> bucket;
        if (grid.TryGetValue(key, out bucket))
        {
            for (int k = 0; k < bucket.Count; k++)
            {
                int b = bucket[k];
                if (FilePointInRenderBox(boxes[b].min, boxes[b].max, cx, cy, cz)) dest.Add(b);
            }
        }
        for (int k = 0; k < broad.Count; k++)
        {
            int b = broad[k];
            if (FilePointInRenderBox(boxes[b].min, boxes[b].max, cx, cy, cz)) dest.Add(b);
        }
    }

    static float PlacementDist2(GuidAgg agg, WorldIndex.Inst inst)
    {
        float dx = agg.Inst.Cx - inst.Cx;
        float dy = agg.Inst.Cy - inst.Cy;
        float dz = agg.Inst.Cz - inst.Cz;
        return dx * dx + dy * dy + dz * dz;
    }

    static void ScanLandscapeBorders(
        List<(string name, Vector3 min, Vector3 max)> boxes,
        BBoxAuditResult result,
        List<BBoxAuditHit> overlaps,
        List<BBoxAuditHit> gaps,
        int capEach,
        float gapReach)
    {
        const float minReport = 100f;
        for (int i = 0; i < boxes.Count; i++)
        {
            for (int j = i + 1; j < boxes.Count; j++)
            {
                var a = boxes[i];
                var b = boxes[j];
                float gx = AxisGap(a.min.X, a.max.X, b.min.X, b.max.X, out float ox);
                float gz = AxisGap(a.min.Z, a.max.Z, b.min.Z, b.max.Z, out float oz);
                float overlap = gx <= 0f && gz <= 0f ? MathF.Min(ox, oz) : 0f;
                float gap = MathF.Sqrt(gx * gx + gz * gz);
                bool hitOverlap = overlap >= minReport;
                bool hitGap = !hitOverlap && gap >= minReport && gap <= gapReach;
                if (!hitOverlap && !hitGap) continue;
                Vector3 at = BorderPoint(a.min, a.max, b.min, b.max, gx, gz);
                string meters = ((hitOverlap ? overlap : gap) / 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                string why = hitOverlap
                    ? "Border overlap: " + a.name + " and " + b.name + " overlap by " + meters + " m"
                    : "No join: " + a.name + " and " + b.name + " have a " + meters + " m gap";
                var dest = hitOverlap ? overlaps : gaps;
                if (hitOverlap) result.BorderOverlap++;
                else result.BorderGap++;
                if (dest.Count < capEach)
                    AddAuditHit(dest, why, "", "", "", at.X, at.Z, at.Y, at);
            }
        }
    }

    static float AxisGap(float a0, float a1, float b0, float b1, out float overlap)
    {
        overlap = MathF.Min(a1, b1) - MathF.Max(a0, b0);
        if (overlap > 0f) return 0f;
        return -overlap;
    }

    static Vector3 BorderPoint(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax, float gx, float gz)
    {
        float x = gx <= 0f
            ? (MathF.Max(aMin.X, bMin.X) + MathF.Min(aMax.X, bMax.X)) * 0.5f
            : (aMax.X < bMin.X ? (aMax.X + bMin.X) : (bMax.X + aMin.X)) * 0.5f;
        float z = gz <= 0f
            ? (MathF.Max(aMin.Z, bMin.Z) + MathF.Min(aMax.Z, bMax.Z)) * 0.5f
            : (aMax.Z < bMin.Z ? (aMax.Z + bMin.Z) : (bMax.Z + aMin.Z)) * 0.5f;
        float y = (aMin.Y + aMax.Y + bMin.Y + bMax.Y) * 0.25f;
        return new Vector3(x, y, z);
    }

    static void ClassifyCoverageByGuid(
        WorldIndex index,
        List<(string name, Vector3 min, Vector3 max)> boxes,
        Dictionary<long, List<int>> grid,
        List<int> broad,
        float cell,
        int[] counts,
        BBoxAuditResult result,
        List<BBoxAuditHit> dups,
        List<BBoxAuditHit> gaps,
        List<BBoxAuditHit> lost,
        int capEach,
        float gapReach)
    {
        var groups = new Dictionary<string, GuidAgg>(StringComparer.Ordinal);
        var extra = new Dictionary<string, List<GuidAgg>>(StringComparer.Ordinal);
        var all = new List<GuidAgg>();
        var hits = new List<int>(8);
        var importSeen = new HashSet<string>(StringComparer.Ordinal);
        const float mergeRadius = 1000f;
        float merge2 = mergeRadius * mergeRadius;
        for (int i = 0; i < index.Instances.Count; i++)
        {
            var inst = index.Instances[i];
            if (!IsBBoxCandidate(inst)) continue;
            string key = AuditObjectKey(inst);
            GuidAgg? agg = null;
            if (!groups.TryGetValue(key, out GuidAgg? first) || first == null)
            {
                agg = new GuidAgg(inst);
                groups[key] = agg;
                all.Add(agg);
            }
            else if (PlacementDist2(first, inst) <= merge2)
                agg = first;
            else
            {
                if (!extra.TryGetValue(key, out List<GuidAgg>? list))
                {
                    list = new List<GuidAgg>();
                    extra[key] = list;
                }
                for (int t = 0; t < list.Count; t++)
                {
                    if (PlacementDist2(list[t], inst) > merge2) continue;
                    agg = list[t];
                    break;
                }
                if (agg == null)
                {
                    agg = new GuidAgg(inst);
                    list.Add(agg);
                    all.Add(agg);
                    result.GuidFar++;
                }
            }
            if (agg == null) continue;
            CollectBoxHits(boxes, grid, broad, cell, inst.Cx, inst.Cy, inst.Cz, hits);
            if (hits.Count == 0)
            {
                float dist = NearestOutside(boxes, grid, broad, cell, inst.Cx, inst.Cy, inst.Cz, out string nearName);
                if (dist < agg.OutsideDist) { agg.OutsideDist = dist; agg.Near = nearName; }
                continue;
            }
            if (!agg.InBox) { agg.Inst = inst; agg.InBox = true; }
            string ik = key + "|" + agg.Inst.Cx.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                + "," + agg.Inst.Cy.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                + "," + agg.Inst.Cz.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                + "|" + (inst.Ref ?? "");
            if (importSeen.Add(ik)) result.ImportIndex.Add(inst);
            List<int>? owned = agg.Boxes;
            if (owned == null)
            {
                owned = new List<int>(2);
                agg.Boxes = owned;
            }
            for (int h = 0; h < hits.Count; h++)
            {
                int b = hits[h];
                bool known = false;
                for (int t = 0; t < owned.Count; t++) if (owned[t] == b) { known = true; break; }
                if (known) continue;
                owned.Add(b);
                counts[b]++;
                result.SumInBoxes++;
            }
        }
        for (int g = 0; g < all.Count; g++)
        {
            GuidAgg agg = all[g];
            var inst = agg.Inst;
            List<int>? boxList = agg.Boxes;
            int n = boxList == null ? 0 : boxList.Count;
            result.Eligible++;
            string leaf = Path.GetFileName(inst.Ref ?? "");
            var render = GenomeCoords.FileToRender(inst.Cx, inst.Cy, inst.Cz);
            string shown = AuditNormGuid(inst.Guid);
            if (boxList == null || boxList.Count == 0)
            {
                result.Outside++;
                float dist = agg.OutsideDist;
                if (dist <= gapReach)
                {
                    result.Gap++;
                    if (gaps.Count < capEach)
                        AddAuditHit(gaps, "Gap: " + (dist / 100f).ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                            + " m past the edge of " + agg.Near + ". A box import does not take it",
                            leaf, inst.FileUri ?? "", shown, inst.Cx, inst.Cy, inst.Cz, render);
                }
                else
                {
                    result.Missing++;
                    if (lost.Count < capEach)
                        AddAuditHit(lost, "Missing: no landscape covers it",
                            leaf, inst.FileUri ?? "", shown, inst.Cx, inst.Cy, inst.Cz, render);
                }
            }
            else if (boxList.Count == 1) result.Single++;
            else
            {
                result.Overlap++;
                if (dups.Count < capEach)
                {
                    string first = boxes[boxList[0]].name;
                    string second = boxes[boxList[1]].name;
                    AddAuditHit(dups, "Overlap: this GUID point lies in " + n + " landscapes (" + first
                        + (second.Length > 0 ? ", " + second : "") + "). The same GUID at the other end of the map is not included",
                        leaf, inst.FileUri ?? "", shown, inst.Cx, inst.Cy, inst.Cz, render);
                }
            }
        }
    }

    static void NoteBox(List<(string name, Vector3 min, Vector3 max)> boxes, int[] counts, int b, WorldIndex.Inst inst, bool[]? focus, ref bool hitFocus, ref int nbox, ref string first, ref string second, ref long sum)
    {
        if (!FilePointInRenderBox(boxes[b].min, boxes[b].max, inst.Cx, inst.Cy, inst.Cz)) return;
        bool isFocus = focus != null && focus[b];
        if (isFocus) hitFocus = true;
        if (focus == null || isFocus)
        {
            counts[b]++;
            sum++;
        }
        nbox++;
        if (nbox == 1) first = boxes[b].name;
        else if (nbox == 2) second = boxes[b].name;
    }

    static void CountProbe(List<(string name, Vector3 min, Vector3 max)> boxes, Dictionary<long, List<int>> grid, List<int> broad, float cell, float cx, float cy, float cz, ref int nbox, ref string first, ref string second)
    {
        int gx = (int)Math.Floor(cx / cell);
        int gz = (int)Math.Floor(cy / cell);
        long key = ((long)gx << 32) ^ (uint)gz;
        List<int> bucket;
        if (grid.TryGetValue(key, out bucket))
        {
            for (int k = 0; k < bucket.Count; k++)
            {
                int b = bucket[k];
                if (!FilePointInRenderBox(boxes[b].min, boxes[b].max, cx, cy, cz)) continue;
                nbox++;
                if (nbox == 1) first = boxes[b].name;
                else if (nbox == 2) second = boxes[b].name;
            }
        }
        for (int k = 0; k < broad.Count; k++)
        {
            int b = broad[k];
            if (!FilePointInRenderBox(boxes[b].min, boxes[b].max, cx, cy, cz)) continue;
            nbox++;
            if (nbox == 1) first = boxes[b].name;
            else if (nbox == 2) second = boxes[b].name;
        }
    }

    static float NearestOutside(List<(string name, Vector3 min, Vector3 max)> boxes, Dictionary<long, List<int>> grid, List<int> broad, float cell, float cx, float cy, float cz, out string name)
    {
        float best = float.MaxValue;
        name = "";
        int gx = (int)Math.Floor(cx / cell);
        int gz = (int)Math.Floor(cy / cell);
        for (int ox = -1; ox <= 1; ox++)
        {
            for (int oz = -1; oz <= 1; oz++)
            {
                long key = ((long)(gx + ox) << 32) ^ (uint)(gz + oz);
                List<int> bucket;
                if (!grid.TryGetValue(key, out bucket)) continue;
                for (int k = 0; k < bucket.Count; k++)
                {
                    int b = bucket[k];
                    float d = OutsideRenderDistance(boxes[b].min, boxes[b].max, cx, cy, cz);
                    if (d < best) { best = d; name = boxes[b].name; }
                }
            }
        }
        for (int k = 0; k < broad.Count; k++)
        {
            int b = broad[k];
            float d = OutsideRenderDistance(boxes[b].min, boxes[b].max, cx, cy, cz);
            if (d < best) { best = d; name = boxes[b].name; }
        }
        return best;
    }

    static float OutsideRenderDistance(Vector3 min, Vector3 max, float cx, float cy, float cz)
    {
        float minX = min.X - BBoxPad, maxX = max.X + BBoxPad;
        float minY = min.Y - BBoxPad, maxY = max.Y + BBoxPad;
        float minZ = min.Z - BBoxPad, maxZ = max.Z + BBoxPad;
        float x = cx, y = cz, z = cy;
        float dx = x < minX ? minX - x : (x > maxX ? x - maxX : 0f);
        float dy = y < minY ? minY - y : (y > maxY ? y - maxY : 0f);
        float dz = z < minZ ? minZ - z : (z > maxZ ? z - maxZ : 0f);
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    static void AddAuditHit(List<BBoxAuditHit> dest, string why, string leaf, string file, string guid, float cx, float cy, float cz, Vector3 render)
    {
        string id = string.IsNullOrEmpty(guid) ? "no GUID" : guid;
        dest.Add(new BBoxAuditHit
        {
            Title = why + "   " + id + "   " + leaf + "   " + Path.GetFileName(file)
                + "   " + cx.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                + " " + cy.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                + " " + cz.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
            Name = leaf,
            File = file,
            Guid = guid,
            Render = render
        });
    }

    static string LandscapeFileName(LoadedScene.Item it)
    {
        string fn = Path.GetFileName(it.SourceFile ?? "");
        if (string.IsNullOrEmpty(fn)) fn = Path.GetFileName(it.Name ?? "");
        return fn ?? "";
    }

    public static string SectorItemKey(LoadedScene.Item it)
    {
        var c = it.WorldCenter;
        string pos = (int)MathF.Round(c.X) + "," + (int)MathF.Round(c.Y) + "," + (int)MathF.Round(c.Z);
        if (!string.IsNullOrEmpty(it.Guid)) return it.Guid + "|" + pos;
        return (it.Name ?? "") + "|" + (it.SourceFile ?? "") + "|" + pos;
    }

    public static (int added, List<LoadedScene.Item> tracked) AppendNewSectorItems(LoadedScene current, LoadedScene incoming)
    {
        var have = new Dictionary<string, LoadedScene.Item>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < current.Items.Count; i++)
        {
            var live = current.Items[i];
            if (live == null) continue;
            string liveKey = SectorItemKey(live);
            if (!have.ContainsKey(liveKey)) have[liveKey] = live;
        }
        int added = 0;
        var addedItems = new List<LoadedScene.Item>();
        var trackedSet = new HashSet<LoadedScene.Item>();
        for (int i = 0; i < incoming.Items.Count; i++)
        {
            var it = incoming.Items[i];
            if (it == null || it.Terrain || it.Mesh == null) continue;
            if (IsLandMeshName(it.Name) || IsLandMeshName(Path.GetFileName(it.SourceFile ?? ""))) continue;
            string key = SectorItemKey(it);
            if (have.TryGetValue(key, out var live))
            {
                if (!live.Terrain && live.Mesh != null && trackedSet.Add(live)) addedItems.Add(live);
                continue;
            }
            have[key] = it;
            current.Items.Add(it);
            if (trackedSet.Add(it)) addedItems.Add(it);
            added++;
        }
        return (added, addedItems);
    }
}
