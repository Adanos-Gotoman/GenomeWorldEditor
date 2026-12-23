using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.Pak;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Rendering;
using System.IO;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal sealed class WpfResourceResolver
{
    private readonly List<string> _roots = new();
    private readonly Dictionary<string, string> _fileIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _fileIndexFull = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]?> _texCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (PakStore.PakItem pak, G3PakArchive.Entry entry)> _pakIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (PakStore.PakItem pak, G3PakArchive.Entry entry)> _pakIndexFull = new(StringComparer.OrdinalIgnoreCase);
    public PakStore? Paks { get; set; }
    public int IndexedDiskFiles => _fileIndex.Count;
    public int IndexedPakEntries => _pakIndex.Count;
    public IReadOnlyList<string> Roots => _roots;
    public IEnumerable<(string name, string source, string location)> EnumerateEntries()
    {
        foreach (var kv in _fileIndexFull) yield return (kv.Key, "disk", kv.Value);
        foreach (var kv in _pakIndexFull) yield return (kv.Key, "pak", kv.Value.pak.PakPath + " :: " + (kv.Value.entry.Name ?? ""));
    }

    public IEnumerable<(string name, string source)> EnumerateVfs(string? filter = null, int max = 2000)
    {
        int n = 0;
        foreach (var kv in _fileIndexFull)
        {
            if (filter != null && kv.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            yield return (kv.Key, "disk");
            if (++n >= max) yield break;
        }
        foreach (var kv in _pakIndexFull)
        {
            if (_fileIndexFull.ContainsKey(kv.Key)) continue;
            if (filter != null && kv.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            yield return (kv.Key, "pak:" + Path.GetFileName(kv.Value.pak.PakPath));
            if (++n >= max) yield break;
        }
    }

    public void AddRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string full = Path.GetFullPath(path);
        if (!_roots.Contains(full, StringComparer.OrdinalIgnoreCase)) _roots.Add(full);
    }

    public void IndexRoots()
    {
        _fileIndex.Clear();
        _fileIndexFull.Clear();
        _pakIndex.Clear();
        _pakIndexFull.Clear();
        foreach (var root in _roots)
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                var stack = new Stack<string>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var cur = stack.Pop();
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(cur, "*.*", SearchOption.TopDirectoryOnly))
                        {
                            string name = Path.GetFileName(file);
                            if (!_fileIndex.ContainsKey(name)) _fileIndex[name] = file;
                            string rel = file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\','/');
                            if (!_fileIndexFull.ContainsKey(rel)) _fileIndexFull[rel] = file;
                        }
                        foreach (var d in Directory.EnumerateDirectories(cur)) stack.Push(d);
                    }
                    catch { /* skip inaccessible dirs */ }
                }
            }
            catch { }
        }
        if (Paks != null)
        {
            foreach (var pak in Paks.Paks)
            {
                foreach (var e in pak.Archive.Entries)
                {
                    string full = (e.Name ?? "").Replace('\\','/').TrimStart('/');
                    string leaf = Path.GetFileName(full) ?? string.Empty;
                    if (leaf.Length == 0) continue;
                    if (!_pakIndex.ContainsKey(leaf)) _pakIndex[leaf] = (pak, e); // disk has priority via ResolveByName
                    if (full.Length > 0 && !_pakIndexFull.ContainsKey(full)) _pakIndexFull[full] = (pak, e);
                }
            }
        }
    }

    public string? ResolveByNameContains(string? namePart)
    {
        if (string.IsNullOrWhiteSpace(namePart)) return null;
        string needle = Path.GetFileNameWithoutExtension(namePart).Trim().TrimEnd('_');
        if (needle.Length < 4) return null;
        foreach (var kv in _fileIndex)
        {
            var fn = Path.GetFileNameWithoutExtension(kv.Key);
            if (fn.Contains(needle, StringComparison.OrdinalIgnoreCase) || needle.Contains(fn, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        }
        return null;
    }

    public string? ResolveByName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string norm = name.Replace('\\', '/').TrimStart('/');
        if (_fileIndexFull.TryGetValue(norm, out var pfull)) return pfull;
        string leaf = Path.GetFileName(norm) ?? string.Empty;
        if (_fileIndex.TryGetValue(leaf, out var p)) return p;
        foreach (var root in _roots)
        {
            string c = Path.Combine(root, leaf);
            if (File.Exists(c)) return c;
        }
        return null;
    }

    public sealed class MaterialTexInfo
    {
        public byte[]? DiffuseDds;
        public byte[]? NormalDds;
        public byte[]? SpecularDds;
        public VertexBlend? Blend;
        public bool HasAlpha;
    }

    public MaterialTexInfo? TryLoadMaterialTextures(string? materialName)
    {
        if (string.IsNullOrWhiteSpace(materialName)) return null;
        string matLeaf = Path.GetFileName(materialName.Replace('\\', '/'));
        string baseName = Path.GetFileNameWithoutExtension(matLeaf);
        if (baseName.EndsWith("_mat", StringComparison.OrdinalIgnoreCase)) baseName = baseName.Substring(0, baseName.Length - 4);
        string[] matNames = { matLeaf, baseName + ".xshmat", baseName + "._xmat", baseName + ".xmat", Path.ChangeExtension(matLeaf, ".xshmat"), Path.ChangeExtension(matLeaf, "._xmat") };
        foreach (var mn in matNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                XshmatData? mat = null;
                string? matPath = ResolveByName(mn);
                if (matPath != null) mat = XshmatParser.Parse(matPath);
                else { byte[]? matBytes = ReadBytesByName(mn); if (matBytes != null) mat = XshmatParser.Parse(matBytes); }
                if (mat == null) continue;
                var info = new MaterialTexInfo { HasAlpha = mat.HasAlphaHint, Blend = mat.Blend };
                string? diff = mat.Blend?.First.Color.Image ?? mat.DiffuseTexture;
                if (!TextureRoles.IsColor(diff))
                {
                    var better = mat.TextureHints.FirstOrDefault(TextureRoles.IsColor);
                    if (!string.IsNullOrWhiteSpace(better)) diff = better;
                    else diff = null;
                }
                if (!string.IsNullOrWhiteSpace(diff))
                    info.DiffuseDds = TryLoadTextureByName(diff) ?? TryLoadTextureByName(Path.ChangeExtension(Path.GetFileName(diff), ".ximg")) ?? TryLoadTextureByName(Path.ChangeExtension(Path.GetFileName(diff), "._ximg"));
                if (!string.IsNullOrWhiteSpace(mat.NormalTexture))
                    info.NormalDds = TryLoadTextureByName(mat.NormalTexture) ?? TryLoadTextureByName(Path.ChangeExtension(Path.GetFileName(mat.NormalTexture), ".ximg"));
                if (!string.IsNullOrWhiteSpace(mat.SpecularTexture))
                    info.SpecularDds = TryLoadTextureByName(mat.SpecularTexture) ?? TryLoadTextureByName(Path.ChangeExtension(Path.GetFileName(mat.SpecularTexture), ".ximg"));
                if (info.DiffuseDds != null || info.NormalDds != null || info.SpecularDds != null) return info;
                foreach (var hint in mat.TextureHints)
                {
                    if (!TextureRoles.IsColor(hint)) continue;
                    var tex = TryLoadTextureByName(hint) ?? TryLoadTextureByName(Path.ChangeExtension(Path.GetFileName(hint), ".ximg")) ?? TryLoadTextureByName(Path.ChangeExtension(Path.GetFileName(hint), "._ximg"));
                    if (tex != null && tex.Length > 0) { info.DiffuseDds = tex; return info; }
                }
            }
            catch { }
        }
        // direct texture-name fallbacks (material name may map to image name)
        string[] texFallbacks = {
            baseName + "._ximg", baseName + ".ximg", baseName + ".dds",
            baseName + "_DIFF._ximg", baseName + "_DIFF.ximg",
            baseName + "_D._ximg", baseName + "_D.ximg",
            baseName + "_C._ximg", baseName + "_C.ximg",
        };
        foreach (var tf in texFallbacks.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var fb = TryLoadTextureByName(tf);
            if (fb != null && fb.Length > 0) return new MaterialTexInfo { DiffuseDds = fb };
        }
        return null;
    }

    public byte[]? TryLoadTextureDdsForMaterial(string? materialName)
    {
        return TryLoadMaterialTextures(materialName)?.DiffuseDds;
    }

    public byte[]? TryLoadTextureByNameDirect(string? name) => TryLoadTextureByName(name);

    public byte[]? TryLoadTextureByBaseName(string? baseName)
    {
        if (string.IsNullOrWhiteSpace(baseName)) return null;
        string b = baseName.ToLowerInvariant();
        // exact common G3 patterns
        string[] exts = { "._ximg", ".ximg", ".dds" };
        string[] suffixes = { "", "_diff", "_dif", "_d", "_c", "_col", "_color", "_diffuse", "_albedo" };
        foreach (var suf in suffixes)
            foreach (var ext in exts)
            {
                var t = TryLoadTextureByName(b + suf + ext);
                if (t != null && t.Length > 0) return t;
            }
        foreach (var kv in _fileIndex)
        {
            if (!IsColorTextureKey(kv.Key, b)) continue;
            var t = TryLoadTextureByName(kv.Key);
            if (t != null && t.Length > 0) return t;
        }
        foreach (var kv in _pakIndex)
        {
            if (!IsColorTextureKey(kv.Key, b)) continue;
            var t = TryLoadTextureByName(kv.Key);
            if (t != null && t.Length > 0) return t;
        }
        return null;
    }

    private readonly Dictionary<string, byte[]?> _colorAlias = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Compiled actor images are named Diffuse_S1 while many .xact paths still say Diffuse_01.
    /// Resolve the color map: exact, then _NN to _SN, then the nearest color sheet in that diffuse family.
    /// </summary>
    public byte[]? TryLoadCompiledColor(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string stem = ColorStem(name);
        if (stem.Length == 0 || !TextureRoles.IsColor(stem)) return null;
        if (_colorAlias.TryGetValue(stem, out var cached)) return cached;
        if (_fileIndex.Count == 0 && _pakIndex.Count == 0) return null;
        byte[]? hit = LoadColorStem(stem);
        if (hit == null)
        {
            string aliased = AliasDiffuseSlot(stem);
            if (!stem.Equals(aliased, StringComparison.OrdinalIgnoreCase)) hit = LoadColorStem(aliased);
        }
        if (hit == null) hit = BestFamilyColor(DiffuseFamily(stem), SlotIndex(stem));
        if (hit == null) hit = BestTokenColor(stem);
        _colorAlias[stem] = hit;
        return hit;
    }

    private byte[]? LoadColorStem(string stem)
    {
        if (!TextureRoles.IsColor(stem)) return null;
        return TryLoadTextureByName(stem);
    }

    private byte[]? BestFamilyColor(string family, int preferred)
    {
        if (string.IsNullOrWhiteSpace(family) || family.Length < 8) return null;
        string? bestKey = null;
        int bestScore = int.MaxValue;
        void Consider(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!key.EndsWith(".dds", StringComparison.OrdinalIgnoreCase)
                && !key.EndsWith(".ximg", StringComparison.OrdinalIgnoreCase)
                && !key.EndsWith("._ximg", StringComparison.OrdinalIgnoreCase)) return;
            string k = Path.GetFileNameWithoutExtension(key);
            if (k.EndsWith("._ximg", StringComparison.OrdinalIgnoreCase)) k = Path.GetFileNameWithoutExtension(k);
            if (!k.StartsWith(family, StringComparison.OrdinalIgnoreCase)) return;
            if (!TextureRoles.IsColor(k)) return;
            int idx = SlotIndex(k);
            int score = idx == preferred ? 0 : (idx == 1 ? 2 : 20 + idx);
            if (k.IndexOf("_S", StringComparison.OrdinalIgnoreCase) < 0) score += 8;
            if (score < bestScore) { bestScore = score; bestKey = key; }
        }
        foreach (var kv in _fileIndex) Consider(kv.Key);
        foreach (var kv in _pakIndex) Consider(kv.Key);
        return bestKey == null ? null : TryLoadTextureByName(bestKey);
    }

    private byte[]? BestTokenColor(string stem)
    {
        string token = DistinctiveToken(stem);
        if (token.Length < 4) return null;
        string? bestKey = null;
        int bestScore = int.MaxValue;
        void Consider(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!key.EndsWith(".dds", StringComparison.OrdinalIgnoreCase)
                && !key.EndsWith(".ximg", StringComparison.OrdinalIgnoreCase)
                && !key.EndsWith("._ximg", StringComparison.OrdinalIgnoreCase)) return;
            string k = Path.GetFileNameWithoutExtension(key);
            if (k.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0) return;
            if (!TextureRoles.IsColor(k)) return;
            if (k.IndexOf("diffuse", StringComparison.OrdinalIgnoreCase) < 0 && k.IndexOf("_S", StringComparison.OrdinalIgnoreCase) < 0) return;
            int idx = SlotIndex(k);
            int score = idx == 1 ? 0 : 10 + idx;
            if (k.IndexOf("diffuse", StringComparison.OrdinalIgnoreCase) >= 0) score -= 3;
            if (score < bestScore) { bestScore = score; bestKey = key; }
        }
        foreach (var kv in _fileIndex) Consider(kv.Key);
        foreach (var kv in _pakIndex) Consider(kv.Key);
        return bestKey == null ? null : TryLoadTextureByName(bestKey);
    }

    private static string ColorStem(string name)
    {
        string leaf = Path.GetFileName(name.Replace('\\', '/'));
        string stem = Path.GetFileNameWithoutExtension(leaf);
        if (stem.EndsWith(".dds", StringComparison.OrdinalIgnoreCase) || stem.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)
            || stem.EndsWith(".ximg", StringComparison.OrdinalIgnoreCase))
            stem = Path.GetFileNameWithoutExtension(stem);
        return stem;
    }

    private static string AliasDiffuseSlot(string stem)
    {
        int us = stem.LastIndexOf('_');
        if (us < 0 || us + 1 >= stem.Length) return stem;
        for (int i = us + 1; i < stem.Length; i++)
            if (stem[i] < '0' || stem[i] > '9') return stem;
        if (us > 0 && (stem[us - 1] == 'S' || stem[us - 1] == 's')) return stem;
        return stem.Substring(0, us) + "_S" + stem.Substring(us + 1);
    }

    private static string DiffuseFamily(string stem)
    {
        int d = stem.LastIndexOf("_Diffuse", StringComparison.OrdinalIgnoreCase);
        if (d >= 0) return stem.Substring(0, d + 8);
        int us = stem.LastIndexOf('_');
        if (us > 0)
        {
            bool digits = true;
            for (int i = us + 1; i < stem.Length; i++)
                if (stem[i] < '0' || stem[i] > '9') { digits = false; break; }
            if (digits && us > 0 && (stem[us - 1] == 'S' || stem[us - 1] == 's'))
            {
                int s = stem.LastIndexOf('_', us - 1);
                if (s > 0) return stem.Substring(0, s);
            }
            if (digits) return stem.Substring(0, us);
        }
        return stem;
    }

    private static int SlotIndex(string stem)
    {
        int us = stem.LastIndexOf('_');
        if (us < 0 || us + 1 >= stem.Length) return 1;
        int start = us + 1;
        if (stem[start] == 'S' || stem[start] == 's') start++;
        if (start >= stem.Length) return 1;
        int n = 0;
        for (int i = start; i < stem.Length; i++)
        {
            if (stem[i] < '0' || stem[i] > '9') return 1;
            n = n * 10 + (stem[i] - '0');
        }
        return n <= 0 ? 1 : n;
    }

    private static string DistinctiveToken(string stem)
    {
        string best = "";
        int i = 0;
        while (i < stem.Length)
        {
            int j = stem.IndexOf('_', i);
            if (j < 0) j = stem.Length;
            string part = stem.Substring(i, j - i);
            i = j + 1;
            if (part.Length < 4 || part.Length <= best.Length) continue;
            if (IsGenericToken(part)) continue;
            bool digit = true;
            for (int c = 0; c < part.Length; c++) if (part[c] < '0' || part[c] > '9') { digit = false; break; }
            if (digit) continue;
            best = part;
        }
        return best;
    }

    private static bool IsGenericToken(string part)
    {
        return part.Equals("Human", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Animation", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Diffuse", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Normal", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Bump", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Specular", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Body", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Head", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Face", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Hair", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Neck", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Skin", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Myrtana", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Nordmar", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Varant", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Color", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Main", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsColorTextureKey(string key, string basename)
    {
        string k = key.ToLowerInvariant();
        if (!k.StartsWith(basename, StringComparison.OrdinalIgnoreCase)) return false;
        if (!(k.EndsWith("._ximg") || k.EndsWith(".ximg") || k.EndsWith(".dds"))) return false;
        return TextureRoles.IsColor(k);
    }

    private byte[]? TryLoadTextureByName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string key = Path.GetFileName(name.Replace('\\','/'));
        if (_texCache.TryGetValue(key, out var cached)) return cached;
        byte[]? result = null;

        // build candidate names: original + compiled G3 variants (._ximg/.ximg/.dds)
        var candidates = new List<string>();
        candidates.Add(name);
        string leaf = Path.GetFileName(name.Replace('\\','/'));
        string baseNoExt = Path.GetFileNameWithoutExtension(leaf);
        // G3 compiled textures are usually ._ximg; also try .ximg/.dds
        foreach (var ext in new[] { "._ximg", ".ximg", ".dds" })
        {
            candidates.Add(baseNoExt + ext);
            candidates.Add(Path.ChangeExtension(leaf, ext));
        }
        // also try without any extension weirdness
        candidates.Add(baseNoExt);

        foreach (var cand in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            // try disk path
            string? texPath = ResolveByName(cand);
            if (texPath != null)
            {
                result = LoadTextureBytesFromPath(texPath);
                if (result != null && result.Length > 0) break;
            }
            // try pak bytes
            byte[]? data = ReadBytesByName(cand);
            if (data != null)
            {
                string ext = Path.GetExtension(cand).ToLowerInvariant();
                result = DecodeTextureBytes(data, ext);
                if (result != null && result.Length > 0) break;
            }
        }

        _texCache[key] = result;
        return result;
    }

    private static byte[]? LoadTextureBytesFromPath(string texPath)
    {
        try
        {
            string texExt = Path.GetExtension(texPath).ToLowerInvariant();
            if (texExt == ".ximg" || texExt == "._ximg") return XimgParser.Parse(texPath).Payload;
            if (texExt == ".dds") return File.ReadAllBytes(texPath);
            // try as ximg anyway (some G3 files have odd naming)
            if (texExt == ".tga" || texExt == ".png" || texExt == ".jpg") return null;
        }
        catch { }
        return null;
    }

    private static byte[]? DecodeTextureBytes(byte[] data, string ext)
    {
        try
        {
            if (ext == ".ximg" || ext == "._ximg") return XimgParser.Parse(data).Payload;
            if (ext == ".dds") return data;
        }
        catch { }
        return null;
    }

    public LoadedMeshData? LoadMeshByName(string? meshName)
    {
        string extIn = Path.GetExtension(meshName ?? string.Empty).ToLowerInvariant();
        if (extIn == ".spt")
        {
            var spt = LoadSptAsMesh(meshName ?? string.Empty);
            if (spt != null) return spt;
        }
        // .xlmsh is eCResourceMeshLoD_PS: a few hundred bytes that name the real .xcmsh.
        // Houses are referenced this way. Parsing the xlmsh as a mesh drops the building.
        if (extIn == ".xlmsh" || extIn == "._xlmsh")
        {
            string? real = ResolveRenderMeshName(meshName);
            if (string.IsNullOrEmpty(real)) return null;
            return LoadMeshByName(real);
        }
        string? path = ResolveByName(meshName);
        if (path != null) return LoadMeshFromPath(path);
        byte[]? data = ReadBytesByName(meshName);
        if (data == null)
        {
            // Try common G3 extension variants (lrent refs may omit or use different extensions).
            string leaf = Path.GetFileName((meshName ?? string.Empty).Replace('\\', '/'));
            string baseNoExt = Path.GetFileNameWithoutExtension(leaf);
            if (!string.IsNullOrWhiteSpace(baseNoExt))
            {
                string[] exts = { ".xact", "._xact", ".xmac", "._xmac", ".xcmsh", "._xcmsh", ".xlmsh", "._xlmsh", ".xnvmsh", ".spt" };
                foreach (var extTry in exts)
                {
                    string cand = baseNoExt + extTry;
                    if (extTry == ".spt")
                    {
                        var spt2 = LoadSptAsMesh(cand);
                        if (spt2 != null) return spt2;
                    }
                    if (extTry == ".xlmsh" || extTry == "._xlmsh")
                    {
                        if (ReadBytesByName(cand) != null || ResolveByName(cand) != null)
                            return LoadMeshByName(cand);
                        continue;
                    }
                    path = ResolveByName(cand);
                    if (path != null) return LoadMeshFromPath(path);
                    data = ReadBytesByName(cand);
                    if (data != null) return LoadMeshFromBytes(data, extTry, cand);
                }
            }
            return null;
        }
        string ext = Path.GetExtension(meshName ?? string.Empty).ToLowerInvariant();
        return LoadMeshFromBytes(data, ext, meshName ?? string.Empty);
    }

    // Resolve a container without loading geometry for every object in the world.
    internal string? ResolveRenderMeshName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string ext = Path.GetExtension(name).ToLowerInvariant();
        if (ext != ".xlmsh" && ext != "._xlmsh") return name;
        string? real = FirstLoDRenderMesh(ReadBytesByName(name));
        if (!string.IsNullOrEmpty(real)) return real;
        string stem = Path.GetFileNameWithoutExtension(name.Replace('\\', '/'));
        return string.IsNullOrEmpty(stem) ? null : stem + ".xcmsh";
    }

    /// <summary>First .xcmsh named inside an xlmsh. The high mesh comes before the _LOD stage.</summary>
    private static string? FirstLoDRenderMesh(byte[]? data)
    {
        if (data == null || data.Length < 8) return null;
        string? lod = null;
        int i = 0;
        while (i < data.Length)
        {
            if (data[i] < 32 || data[i] > 126) { i++; continue; }
            int start = i;
            while (i < data.Length && data[i] >= 32 && data[i] < 127) i++;
            int len = i - start;
            if (len < 7 || len > 240) continue;
            string str = System.Text.Encoding.ASCII.GetString(data, start, len);
            if (!str.EndsWith(".xcmsh", StringComparison.OrdinalIgnoreCase)) continue;
            string file = Path.GetFileName(str);
            if (IsLodMeshFile(file)) lod ??= file;
            else return file;
        }
        return lod;
    }

    private static bool IsLodMeshFile(string file)
    {
        int at = file.IndexOf("LOD", StringComparison.OrdinalIgnoreCase);
        if (at < 0) return false;
        int j = at + 3;
        if (j < file.Length && file[j] == '_') j++;
        return j < file.Length && char.IsDigit(file[j]);
    }

    private LoadedMeshData? LoadMeshFromBytes(byte[] data, string ext, string name)
    {
        if (ext == ".spt")
        {
            return LoadSptFromBytes(data, name);
        }
        if (ext == ".obj")
        {
            try
            {
                var m = ObjMeshLoader.Parse(new StringReader(System.Text.Encoding.UTF8.GetString(data)), name);
                if (m.SubMeshes.Count > 0) return BuildMesh(m, name);
            }
            catch { }
            return null;
        }
        if (ext == ".xact" || ext == "._xact" || ext == "._xmac" || ext == ".xmac" || ext == ".fxa")
        {
            // try actor parser first (G3 FXA)
            try
            {
                var m = XactParser.Parse(data, name);
                if (m.SubMeshes.Count > 0) { XmshParser.ApplyZUpTransform(m); return BuildMesh(m, name); }
            }
            catch { }
            try
            {
                var m = XmshParser.Parse(data);
                if (m.SubMeshes.Count > 0) return BuildMesh(m, name);
            }
            catch { }
            try
            {
                var m = ToXmshData(XactGeometryParser.Parse(data, name));
                if (m.SubMeshes.Count > 0) { XmshParser.ApplyZUpTransform(m); return BuildMesh(m, name); }
            }
            catch { }
            return null;
        }
        try
        {
            var mesh = XmshParser.Parse(data);
            return BuildMesh(mesh, name);
        }
        catch
        {
            try { var m = ToXmshData(XactGeometryParser.Parse(data, name)); return BuildMesh(m, name); } catch { }
        }
        return null;
    }

    // Read one exact VFS entry without falling back to a same-leaf resource from another folder.
    // Proxy indexing must preserve source identity when duplicate filenames exist.
    public byte[]? ReadEntryBytes(string name, string source)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string norm = name.Replace('\\', '/').TrimStart('/');
        if (source == "disk")
        {
            if (!_fileIndexFull.TryGetValue(norm, out var path)) return null;
            try { return File.ReadAllBytes(path); } catch { return null; }
        }
        if (source == "pak" && _pakIndexFull.TryGetValue(norm, out var found))
        {
            try
            {
                return found.pak.VolumePaths.Length > 1
                    ? found.pak.Archive.ReadEntry(found.entry, found.pak.VolumePaths)
                    : found.pak.Archive.ReadEntry(found.entry, found.pak.PakPath);
            }
            catch { return null; }
        }
        return null;
    }

    public byte[]? ReadBytesByName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string? path = ResolveByName(name);
        if (path != null) { try { return File.ReadAllBytes(path); } catch { } }
        string norm = name.Replace('\\','/').TrimStart('/');
        string leaf = Path.GetFileName(norm) ?? string.Empty;
        if (_pakIndexFull.TryGetValue(norm, out var foundFull))
        {
            if (foundFull.pak.VolumePaths.Length > 1) return foundFull.pak.Archive.ReadEntry(foundFull.entry, foundFull.pak.VolumePaths);
            return foundFull.pak.Archive.ReadEntry(foundFull.entry, foundFull.pak.PakPath);
        }
        if (_pakIndex.TryGetValue(leaf, out var found))
        {
            if (found.pak.VolumePaths.Length > 1) return found.pak.Archive.ReadEntry(found.entry, found.pak.VolumePaths);
            return found.pak.Archive.ReadEntry(found.entry, found.pak.PakPath);
        }
        return Paks?.ReadByName(name);
    }

    public LoadedMeshData? LoadMeshFromPath(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".spt")
        {
            var spt = LoadSptAsMesh(path);
            if (spt != null) return spt;
        }
        if (ext == ".obj")
        {
            try { var m = ObjMeshLoader.Parse(path); FixSptMeshCoords(m); return BuildMesh(m, path); } catch { }
        }
        byte[] data = File.ReadAllBytes(path);
        return LoadMeshFromBytes(data, ext, path);
    }

    private readonly Dictionary<string, LoadedMeshData?> _sptCache = new(StringComparer.OrdinalIgnoreCase);

    private LoadedMeshData? LoadSptAsMesh(string sptName)
    {
        string key = (sptName ?? "").Trim().Replace('\\', '/');
        string baseName = System.IO.Path.GetFileName(key);
        if (string.IsNullOrEmpty(baseName)) return null;
        if (_sptCache.TryGetValue(baseName, out var cached)) return cached;

        string? sptPath = ResolveByName(sptName) ?? ResolveByName(baseName);
        var native = TryNativeSptMesh(sptPath, sptName ?? "", baseName);
        if (native != null)
        {
            _sptCache[baseName] = native;
            return native;
        }

        // Sibling OBJ only if the SpeedTree runtime is not available.
        string? objPath = null;
        if (!string.IsNullOrEmpty(sptPath))
        {
            string cand = System.IO.Path.ChangeExtension(sptPath, ".obj");
            if (File.Exists(cand)) objPath = cand;
        }
        if (objPath == null)
        {
            // search for .obj by basename in roots
            string objName = System.IO.Path.ChangeExtension(baseName, ".obj");
            objPath = ResolveByName(objName);
        }
        if (objPath != null && File.Exists(objPath))
        {
            try
            {
                var m = ObjMeshLoader.Parse(objPath);
                SplitSptMaterials(m);
                FlipSptLeafV(m);
                FixSptMeshCoords(m);
                var built = BuildMesh(m, sptName);
                _sptCache[baseName] = built;
                return built;
            }
            catch { }
        }

        // 2) Try to export SPT -> OBJ via spt_export tool (like Android's native export).
        try
        {
            byte[]? sptBytes = null;
            if (!string.IsNullOrEmpty(sptPath) && File.Exists(sptPath)) sptBytes = File.ReadAllBytes(sptPath);
            if (sptBytes == null) sptBytes = ReadBytesByName(sptName) ?? ReadBytesByName(baseName);
            if (sptBytes != null && sptBytes.Length > 0)
            {
                var preview = BuildSptPreview(sptBytes, sptName);
                if (preview != null)
                {
                    _sptCache[baseName] = preview;
                    return preview;
                }
                string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gwe_spt");
                Directory.CreateDirectory(tempDir);
                string safe = SanitizeFileName(baseName);
                string sptTmp = System.IO.Path.Combine(tempDir, safe);
                string objTmp = System.IO.Path.Combine(tempDir, safe + ".obj");
                File.WriteAllBytes(sptTmp, sptBytes);
                if (TryExportSptToObj(sptTmp, objTmp))
                {
                    var m = ObjMeshLoader.Parse(objTmp);
                    SplitSptMaterials(m);
                    FlipSptLeafV(m);
                    FixSptMeshCoords(m);
                    var built = BuildMesh(m, sptName);
                    _sptCache[baseName] = built;
                    return built;
                }
            }
        }
        catch { }

        _sptCache[baseName] = null;
        return null;
    }

    private LoadedMeshData? TryNativeSptMesh(string? sptPath, string sptName, string baseName)
    {
        try
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gwe_spt");
            Directory.CreateDirectory(tempDir);
            string safe = SanitizeFileName(baseName);
            string src = sptPath ?? "";
            if (string.IsNullOrEmpty(src) || !File.Exists(src))
            {
                byte[]? bytes = ReadBytesByName(sptName) ?? ReadBytesByName(baseName);
                if (bytes == null || bytes.Length == 0) return null;
                src = System.IO.Path.Combine(tempDir, safe);
                File.WriteAllBytes(src, bytes);
            }
            string obj = System.IO.Path.Combine(tempDir, safe + ".sdk.obj");
            if (!TryNativeSptExport(src, obj)) return null;
            var mesh = ObjMeshLoader.Parse(obj);
            SplitSptMaterials(mesh);
            FlipSptLeafV(mesh);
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
            FixSptMeshCoords(mesh, extent < 400f ? 100f : 1f);
            return BuildMesh(mesh, sptName);
        }
        catch { return null; }
    }

    private static void SplitSptMaterials(XmshData mesh)
    {
        for (int i = 0; i < mesh.SubMeshes.Count; i++)
        {
            string n = mesh.SubMeshes[i].MaterialName ?? "";
            int bar = n.IndexOf('|');
            if (bar <= 0 || bar >= n.Length - 1) continue;
            mesh.SubMeshes[i].MaterialName = n.Substring(0, bar);
            mesh.SubMeshes[i].DiffuseTexture = n.Substring(bar + 1);
        }
    }

    // SpeedTree leaf V uses OpenGL origin. DirectX V=0 is the top DDS row. Frond V already matches.
    private static void FlipSptLeafV(XmshData mesh)
    {
        if (mesh == null) return;
        for (int si = 0; si < mesh.SubMeshes.Count; si++)
        {
            var sm = mesh.SubMeshes[si];
            string n = (sm.MaterialName ?? "").ToLowerInvariant();
            if (!n.Contains("leaf")) continue;
            for (int i = 1; i < sm.Uvws.Count; i += 3)
                sm.Uvws[i] = 1f - sm.Uvws[i];
        }
    }

    private static string ResolveSptDll()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string native = @"D:\GWE\RisenEditor\GenomeWorldEditor.Vortice.Wpf\Native";
        string[] candidates =
        {
            System.IO.Path.Combine(baseDir, "gwe_spt_leaf.dll"),
            System.IO.Path.Combine(native, "gwe_spt_leaf.dll"),
            System.IO.Path.Combine(baseDir, "gwe_spt.dll"),
            System.IO.Path.Combine(native, "gwe_spt.dll"),
        };
        for (int i = 0; i < candidates.Length; i++)
            if (File.Exists(candidates[i])) return candidates[i];
        return "";
    }

    private delegate int SptExportFn(IntPtr sptPath, IntPtr objPath);
    private static SptExportFn? _sptExport;
    private static bool _sptDllMissing;

    private static bool TryNativeSptExport(string sptPath, string objPath)
    {
        if (_sptDllMissing) return false;
        try
        {
            if (_sptExport == null)
            {
                string dll = ResolveSptDll();
                if (dll.Length == 0 || !System.Runtime.InteropServices.NativeLibrary.TryLoad(dll, out var handle))
                {
                    _sptDllMissing = true;
                    return false;
                }
                var proc = System.Runtime.InteropServices.NativeLibrary.GetExport(handle, "GweExportSpt");
                _sptExport = System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer<SptExportFn>(proc);
            }
            IntPtr a = System.Runtime.InteropServices.Marshal.StringToHGlobalUni(sptPath);
            IntPtr b = System.Runtime.InteropServices.Marshal.StringToHGlobalUni(objPath);
            try { return _sptExport(a, b) == 0 && File.Exists(objPath); }
            finally
            {
                System.Runtime.InteropServices.Marshal.FreeHGlobal(a);
                System.Runtime.InteropServices.Marshal.FreeHGlobal(b);
            }
        }
        catch { return false; }
    }

    private LoadedMeshData? LoadSptFromBytes(byte[] sptBytes, string name)
    {
        try
        {
            string baseName = System.IO.Path.GetFileName(name.Replace('\\', '/'));
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gwe_spt");
            Directory.CreateDirectory(tempDir);
            string safe = SanitizeFileName(string.IsNullOrEmpty(baseName) ? "tree.spt" : baseName);
            string src = System.IO.Path.Combine(tempDir, safe);
            File.WriteAllBytes(src, sptBytes);
            var native = TryNativeSptMesh(src, name, safe);
            if (native != null) return native;
        }
        catch { }
        var preview = BuildSptPreview(sptBytes, name);
        if (preview != null) return preview;
        try
        {
            string baseName = System.IO.Path.GetFileName(name.Replace('\\','/'));
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gwe_spt");
            Directory.CreateDirectory(tempDir);
            string safe = SanitizeFileName(baseName);
            string sptTmp = System.IO.Path.Combine(tempDir, safe);
            string objTmp = System.IO.Path.Combine(tempDir, safe + ".obj");
            File.WriteAllBytes(sptTmp, sptBytes);
            if (TryExportSptToObj(sptTmp, objTmp))
            {
                var m = ObjMeshLoader.Parse(objTmp);
                SplitSptMaterials(m);
                FlipSptLeafV(m);
                FixSptMeshCoords(m);
                return BuildMesh(m, name);
            }
        }
        catch { }
        return null;
    }

    private static string SanitizeFileName(string name)
    {
        var chars = name.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.';
            if (!ok) chars[i] = '_';
        }
        return new string(chars);
    }

    private static bool TryExportSptToObj(string sptPath, string objPath)
    {
        // Try to find spt_export tool (desktop-cs native or alongside exe).
        string[] candidates = { "spt_export.exe", "spt_export", "spt_export_obj.exe", "spt_export_obj" };
        string? exeDir = null;
        try { exeDir = AppDomain.CurrentDomain.BaseDirectory; } catch { }
        foreach (var cand in candidates)
        {
            // local / exe dir
            string p = cand;
            if (!string.IsNullOrEmpty(exeDir))
            {
                string p2 = System.IO.Path.Combine(exeDir, cand);
                if (File.Exists(p2)) { if (RunSptExport(p2, sptPath, objPath)) return File.Exists(objPath); }
            }
            if (File.Exists(p)) { if (RunSptExport(p, sptPath, objPath)) return File.Exists(objPath); }
            // PATH
            if (RunSptExport(cand, sptPath, objPath)) return File.Exists(objPath);
        }
        return false;
    }

    private static bool RunSptExport(string tool, string sptPath, string objPath)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = tool,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            // support both arg styles: (spt obj) and (spt obj 0)
            psi.ArgumentList.Add(sptPath);
            psi.ArgumentList.Add(objPath);
            psi.ArgumentList.Add("0");
            using (var proc = System.Diagnostics.Process.Start(psi))
            {
                if (proc == null) return false;
                if (!proc.WaitForExit(15000))
                {
                    try { proc.Kill(true); } catch { }
                    return false;
                }
                return proc.ExitCode == 0 && File.Exists(objPath);
            }
        }
        catch { return false; }
    }

    private static LoadedMeshData? BuildSptPreview(byte[] sptBytes, string name)
    {
        var mesh = SptFile.BuildPreview(sptBytes);
        if (mesh == null || mesh.SubMeshes.Count == 0) return null;
        FlipSptLeafV(mesh);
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
        // Spline sizes in these files are meters. A coordinate already in the hundreds is centimeters.
        FixSptMeshCoords(mesh, extent < 400f ? 100f : 1f);
        return BuildMesh(mesh, name);
    }

    private static void FixSptMeshCoords(XmshData mesh)
    {
        FixSptMeshCoords(mesh, 100f);
    }

    private static void FixSptMeshCoords(XmshData mesh, float s)
    {
        if (mesh == null) return;
        // Preview and OBJ exports are Y-up. The renderer is Z-up. Meters become centimeters when s is 100.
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
            for (int i = 0; i + 2 < sm.Normals.Count; i += 3)
            {
                float x = sm.Normals[i];
                float y = sm.Normals[i + 1];
                float z = sm.Normals[i + 2];
                sm.Normals[i] = x;
                sm.Normals[i + 1] = z;
                sm.Normals[i + 2] = y;
                float l = (float)Math.Sqrt(sm.Normals[i]*sm.Normals[i] + sm.Normals[i+1]*sm.Normals[i+1] + sm.Normals[i+2]*sm.Normals[i+2]);
                if (l > 1e-6f) { sm.Normals[i]/=l; sm.Normals[i+1]/=l; sm.Normals[i+2]/=l; }
            }
        }
    }

    private static LoadedMeshData BuildMesh(XmshData mesh, string sourceName)
    {
        var data = new LoadedMeshData { SourceName = sourceName };
        var subs = new List<LoadedMeshData.Sub>(mesh.SubMeshes.Count);
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        bool hasPos = false;
        for (int si = 0; si < mesh.SubMeshes.Count; si++)
        {
            var sm = mesh.SubMeshes[si];
            int vcount = sm.Positions.Count / 3;
            if (vcount == 0 || sm.Indices.Count == 0) continue;
            var verts = new VertexPositionNormalTexture[vcount];
            for (int i = 0; i < vcount; i++)
            {
                int o = i * 3;
                var p = new Vector3(sm.Positions[o], sm.Positions[o + 1], sm.Positions[o + 2]);
                var uv = i * 3 < sm.Uvws.Count ? new Vector2(sm.Uvws[i * 3], sm.Uvws[i * 3 + 1]) : Vector2.Zero;
                var n = i * 3 + 2 < sm.Normals.Count
                    ? new Vector3(sm.Normals[o], sm.Normals[o + 1], sm.Normals[o + 2])
                    : Vector3.UnitY;
                verts[i] = new VertexPositionNormalTexture(p, n, uv);
                min = Vector3.Min(min, p); max = Vector3.Max(max, p); hasPos = true;
            }
            if (sm.Normals.Count < sm.Positions.Count) ComputeNormals(verts, sm.Indices);
            subs.Add(new LoadedMeshData.Sub { Vertices = verts, Indices = sm.Indices.ToArray(), MaterialName = sm.MaterialName,
                DiffuseTextureName = sm.DiffuseTexture ?? "", BlendWeights = sm.BlendWeights,
                BlendNormals = sm.BlendNormals, BlendUvs = sm.BlendUvs });
        }
        data.SubMeshes = subs.ToArray();
        if (subs.Count == 0) return null;
        if (hasPos)
        {
            data.LocalMin = min;
            data.LocalMax = max;
            data.Center = (min + max) * 0.5f;
            Vector3 ext2 = max - min;
            data.Radius = Math.Max(ext2.X, Math.Max(ext2.Y, ext2.Z)) * 0.5f;
            if (data.Radius < 0.0001f) data.Radius = 1f;
        }
        return data;
    }

    private static void ComputeNormals(VertexPositionNormalTexture[] verts, List<uint> indices)
    {
        var normals = new Vector3[verts.Length];
        for (int i = 0; i + 2 < indices.Count; i += 3)
        {
            int ia = (int)indices[i]; int ib = (int)indices[i + 1]; int ic = (int)indices[i + 2];
            if ((uint)ia >= (uint)verts.Length || (uint)ib >= (uint)verts.Length || (uint)ic >= (uint)verts.Length) continue;
            Vector3 a = verts[ia].Position; Vector3 b = verts[ib].Position; Vector3 c = verts[ic].Position;
            Vector3 n = Vector3.Cross(b - a, c - a);
            float len = n.Length();
            if (len > 1e-8f) n /= len; else n = Vector3.UnitY;
            normals[ia] += n; normals[ib] += n; normals[ic] += n;
        }
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 n = normals[i]; float len = n.Length();
            n = len > 1e-8f ? n / len : Vector3.UnitY;
            verts[i] = new VertexPositionNormalTexture(verts[i].Position, n, verts[i].TextureCoordinate);
        }
    }

    private static XmshData ToXmshData(XactMeshData act)
    {
        var mesh = new XmshData();
        for (int i = 0; i < act.SubMeshes.Count; i++)
        {
            var s = act.SubMeshes[i];
            var sm = new XmshData.SubMesh();
            sm.MaterialName = s.MaterialName;
            sm.Positions.AddRange(s.Positions);
            sm.Uvws.AddRange(s.Uvws);
            sm.Indices.AddRange(s.Indices);
            mesh.SubMeshes.Add(sm);
        }
        return mesh;
    }
}
