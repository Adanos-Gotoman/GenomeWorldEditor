using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal sealed class WorldImportService
{
    private readonly WpfResourceResolver _resolver;
    private readonly PakStore _paks;
    private readonly Action<string> _log;
    private int _indexDupLogs;
    private int _indexDupHidden;
    private readonly Dictionary<string, string> _indexKept = new(StringComparer.OrdinalIgnoreCase);

    public WorldImportService(WpfResourceResolver resolver, PakStore paks, Action<string> log)
    {
        _resolver = resolver;
        _paks = paks;
        _log = log;
    }

    public (WorldIndex index, int files, int added) BuildIndexFromPaksAndRoots(Action<string>? report = null, Action<double,double,string>? progress = null)
        => BuildIndexFromPaksAndRoots(report, progress, false);

    internal WorldIndex BuildNodeIndex() => BuildIndexFromPaksAndRoots(null, null, true).index;

    private (WorldIndex index, int files, int added) BuildIndexFromPaksAndRoots(Action<string>? report, Action<double,double,string>? progress, bool nodesOnly)
    {
        _resolver.Paks = _paks;
        _resolver.IndexRoots();
        var index = new WorldIndex();
        int added = 0;
        int files = 0;
        var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _indexDupLogs = 0;
        _indexDupHidden = 0;
        _indexKept.Clear();

        if (_paks.Paks.Count > 0)
        {
            var entries = new List<(PakStore.PakItem pak, GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Entry entry, string name, string ext)>();
            foreach (var pak in _paks.Paks)
                foreach (var entry in pak.Archive.Entries)
                {
                    string name = (entry.Name ?? "").Replace('\\','/');
                    string ext = Path.GetExtension(name).ToLowerInvariant();
                    if (nodesOnly && ext != ".node") continue;
                    if (ext == ".secdat" || ext == ".node" || ext == ".lrentdat")
                        entries.Add((pak, entry, name, ext));
                }
            foreach (var it in entries.Where(x => x.ext == ".secdat"))
            {
                string key = Path.GetFileName(it.name) ?? it.name;
                if (!loaded.Add(key)) continue;
                _indexKept[key] = it.name;
                try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data, report, loaded); files++; _log($"  indexed {it.name}"); report?.Invoke($"indexed: {it.name}"); progress?.Invoke(files, 0, $"Indexing PAK world files... {files}"); }
                catch (Exception ex) { _log($"World index skip {it.name}: {ex.Message}"); report?.Invoke($"skip: {it.name} ({ex.Message})"); }
            }
            foreach (var it in entries.Where(x => x.ext == ".node" || x.ext == ".lrentdat"))
            {
                string key = Path.GetFileName(it.name) ?? it.name;
                if (!loaded.Add(key)) continue;
                _indexKept[key] = it.name;
                try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data, report, loaded); files++; _log($"  indexed {it.name}"); report?.Invoke($"indexed: {it.name}"); progress?.Invoke(files, 0, $"Indexing PAK world files... {files}"); }
                catch (Exception ex) { _log($"World index skip {it.name}: {ex.Message}"); report?.Invoke($"skip: {it.name} ({ex.Message})"); }
            }
            _log($"World indexed from PAKs: files={files} instances={index.Instances.Count} (+{added})");
        }

        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in _resolver.Roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (nodesOnly && ext != ".node") continue;
                if (ext != ".secdat" && ext != ".node" && ext != ".lrentdat") continue;
                string key = Path.GetFileName(path) ?? path;
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<string>();
                    groups[key] = list;
                }
                bool seen = false;
                for (int i = 0; i < list.Count; i++)
                    if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase)) { seen = true; break; }
                if (!seen) list.Add(path);
            }
        }
        foreach (var kv in groups)
        {
            string key = kv.Key;
            var list = kv.Value;
            int best = 0;
            int bestDepth = PathDepth(list[0]);
            for (int i = 1; i < list.Count; i++)
            {
                int d = PathDepth(list[i]);
                if (d > bestDepth || (d == bestDepth && string.Compare(list[i], list[best], StringComparison.OrdinalIgnoreCase) < 0))
                {
                    best = i;
                    bestDepth = d;
                }
            }
            string path = list[best];
            if (loaded.Contains(key))
            {
                _indexKept.TryGetValue(key, out var kept);
                for (int i = 0; i < list.Count; i++) LogIndexDup(kept ?? key, list[i]);
                continue;
            }
            _indexKept[key] = path;
            for (int i = 0; i < list.Count; i++)
                if (i != best) LogIndexDup(path, list[i]);
        }
        foreach (var kv in groups)
        {
            string key = kv.Key;
            if (!loaded.Add(key)) continue;
            if (!_indexKept.TryGetValue(key, out string? path) || string.IsNullOrEmpty(path)) continue;
            try { byte[] data = File.ReadAllBytes(path); added += LoadWorldIndexFromBytes(index, path, data, report, loaded); files++; _log($"  indexed {path}"); report?.Invoke($"indexed: {path}"); progress?.Invoke(files, 0, $"Indexing world files... {files}"); }
            catch (Exception ex) { _log($"World index skip {path}: {ex.Message}"); report?.Invoke($"skip: {path} ({ex.Message})"); }
        }
        if (_indexDupHidden > 0)
            _log($"World index: {_indexDupHidden} more duplicate names skipped. The deeper folder is kept. A newer time does not win.");

        return (index, files, added);
    }

    /// <summary>Pictures from the .node and .lrentdat files of one project world. The file path stays on the instance, so Sector Data can match it.</summary>
    public int IndexFolder(WorldIndex index, string root, Action<string>? report = null, Action<int, int, string>? progress = null, ProjectContext? context = null)
    {
        if (index == null) throw new ArgumentNullException(nameof(index));
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return 0;
        var paths = new List<string>();
        var sectors = new List<string>();
        foreach (string path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".node" || ext == ".lrentdat") paths.Add(path);
            else if (context != null && ext == ".secdat") sectors.Add(path);
        }
        context?.RegisterFiles(paths.Concat(sectors));
        var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int added = 0;
        for (int i = 0; i < paths.Count; i++)
        {
            string path = paths[i];
            string key = Path.GetFileName(path) ?? path;
            if (!loaded.Add(key))
            {
                report?.Invoke("skip duplicate " + key);
                continue;
            }
            try
            {
                byte[] data = File.ReadAllBytes(path);
                added += LoadWorldIndexFromBytes(index, path, data, report, loaded);
            }
            catch (Exception ex)
            {
                _log("World index skip " + path + ": " + ex.Message);
                report?.Invoke("skip: " + Path.GetFileName(path) + " (" + ex.Message + ")");
            }
            if ((i % 25) == 0 || i + 1 == paths.Count)
                progress?.Invoke(i + 1, paths.Count, Path.GetFileName(path) ?? "");
        }
        _log("Project files: " + paths.Count + " shelves, " + added + " pictures");
        return added;
    }

    public int LoadWorldIndexFromBytes(WorldIndex index, string name, byte[] data, Action<string>? report = null, HashSet<string>? indexed = null)
    {
        string ext = Path.GetExtension(name).ToLowerInvariant();
        int before = index.Instances.Count;
        if (ext == ".node")
        {
            var nf = NodeFile.Read(data);
            foreach (var m in nf.MeshRefs) index.Add(new WorldIndex.Inst(name, m.MeshFileName, m.WorldMatrix, false, false, m.EntityName, Path.GetFileName(name) ?? "", m.Guid ?? ""));
            foreach (var s in nf.SptRefs) index.Add(new WorldIndex.Inst(name, s.SptFileName, s.WorldMatrix, false, true, s.EntityName, Path.GetFileName(name) ?? "", s.Guid ?? ""));
            int vegPlaced = 0, vegRejected = 0;
            for (int vi = 0; vi < nf.Vegetation.Count; vi++)
            {
                var v = nf.Vegetation[vi];
                var inst = new WorldIndex.Inst(name, v.MeshFileName, v.WorldMatrix, false, false, v.MeshFileName, Path.GetFileName(name) ?? "", "");
                inst.Vegetation = true;
                int vegBefore = index.TotalInst;
                index.Add(inst);
                if (index.TotalInst > vegBefore) vegPlaced++; else vegRejected++;
            }
            if (vegPlaced > 0 || vegRejected > 0)
                _log($"Vegetation {Path.GetFileName(name)}: placed {vegPlaced}, rejected {vegRejected}, meshes {nf.VegetationMeshes.Count}.");
            else if (nf.VegetationMeshes.Count > 0)
                _log(nf.VegetationRaw > 0
                    ? $"Vegetation {Path.GetFileName(name)}: {nf.VegetationRaw} positions failed the extent check — nothing placed."
                    : $"Vegetation {Path.GetFileName(name)}: {nf.VegetationMeshes.Count} mesh names, the placement grid is empty — nothing placed.");
        }
        else if (ext == ".lrentdat" || ext == ".lrent")
        {
            try
            {
                var refs = LrentdatExtractor.ExtractRefs(data);
                int meshRefs = 0, actorRefs = 0;
                foreach (var ent in refs)
                {
                    if (!string.IsNullOrEmpty(ent.MeshFile))
                    {
                        index.Add(new WorldIndex.Inst(name, ent.MeshFile, ent.WorldMatrix, false, false, ent.EntityName ?? "", Path.GetFileName(name) ?? "", ent.Guid ?? ""));
                        meshRefs++;
                    }
                    if (!string.IsNullOrEmpty(ent.ActorFile))
                    {
                        index.Add(new WorldIndex.Inst(name, ent.ActorFile, ent.WorldMatrix, true, false, ent.EntityName ?? "", Path.GetFileName(name) ?? "", ent.Guid ?? ""));
                        actorRefs++;
                    }
                }
                if (refs.Count == 0)
                {
                    try
                    {
                        var wf = WorldFile.Open(data, name);
                        foreach (var ent in wf.Ents)
                        {
                            if (!string.IsNullOrEmpty(ent.Mesh))
                            {
                                index.Add(new WorldIndex.Inst(name, ent.Mesh, ent.World, false, ent.Name ?? "", Path.GetFileName(name) ?? ""));
                                meshRefs++;
                            }
                        }
                        report?.Invoke($"lrentdat fallback WorldFile: {name} ents={wf.Ents.Count} meshRefs={meshRefs}");
                    }
                    catch (Exception wfEx) { report?.Invoke($"lrentdat fallback WorldFile failed {name}: {wfEx.Message}"); }
                }
                // Some .lrent files are actually sector containers; try secdat if no refs were extracted.
                if (refs.Count == 0 && meshRefs == 0 && actorRefs == 0 && ext == ".lrent")
                {
                    try
                    {
                        var sec = SecDat.Read(data);
                        string? srcDir = null;
                        try { srcDir = Path.GetDirectoryName(name); } catch { srcDir = null; }
                        int resolvedNodes = 0, missingNodes = 0, resolvedLrents = 0, missingLrents = 0;
                        foreach (string nf in sec.NodeFiles)
                        {
                            if (TryReadListed(nf, srcDir, indexed, out var b, out string uri, out bool dup))
                            { resolvedNodes++; LoadWorldIndexFromBytes(index, uri, b, report, indexed); }
                            else if (!dup) { missingNodes++; if (missingNodes <= 30) report?.Invoke($"missing child node: {nf}"); }
                        }
                        foreach (string lf in sec.LrentdatFiles)
                        {
                            if (TryReadListed(lf, srcDir, indexed, out var b, out string uri, out bool dup))
                            { resolvedLrents++; LoadWorldIndexFromBytes(index, uri, b, report, indexed); }
                            else if (!dup) { missingLrents++; if (missingLrents <= 30) report?.Invoke($"missing child lrent: {lf}"); }
                        }
                        report?.Invoke($"lrent parsed as sec container: nodes={sec.NodeFiles.Count} lrents={sec.LrentdatFiles.Count} okNodes={resolvedNodes} missNodes={missingNodes}");
                    }
                    catch { }
                }
                report?.Invoke($"lrentdat: {System.IO.Path.GetFileName(name)} refs={refs.Count} mesh={meshRefs} actor={actorRefs} (+{index.Instances.Count - before})");
            }
            catch (Exception ex)
            {
                report?.Invoke($"lrent parse warning {name}: {ex.Message}");
            }
        }
        else if (ext == ".secdat" || ext == ".sec")
        {
            try
            {
                var sec = SecDat.Read(data);
                report?.Invoke($"secdat: {System.IO.Path.GetFileName(name)} nodes={sec.NodeFiles.Count} lrents={sec.LrentdatFiles.Count}");
                int resolvedNodes = 0, missingNodes = 0, resolvedLrents = 0, missingLrents = 0;
                string? srcDir = null;
                try { srcDir = Path.GetDirectoryName(name); } catch { srcDir = null; }
                foreach (string nf in sec.NodeFiles)
                {
                    if (TryReadListed(nf, srcDir, indexed, out var b, out string uri, out bool dup))
                    { resolvedNodes++; LoadWorldIndexFromBytes(index, uri, b, report, indexed); }
                    else if (!dup) { missingNodes++; if (missingNodes <= 30) report?.Invoke($"missing child node: {nf} (srcDir={srcDir})"); }
                }
                foreach (string lf in sec.LrentdatFiles)
                {
                    if (TryReadListed(lf, srcDir, indexed, out var b, out string uri, out bool dup))
                    { resolvedLrents++; LoadWorldIndexFromBytes(index, uri, b, report, indexed); }
                    else if (!dup) { missingLrents++; if (missingLrents <= 30) report?.Invoke($"missing child lrent: {lf} (srcDir={srcDir})"); }
                }
                report?.Invoke($"secdat children: nodes ok={resolvedNodes} miss={missingNodes} lrents ok={resolvedLrents} miss={missingLrents}");
            }
            catch (Exception ex)
            {
                bool recovered = false;
                if (ext == ".sec")
                {
                    try
                    {
                        string baseName = Path.GetFileNameWithoutExtension(name) ?? name;
                        byte[]? secdatBytes = _resolver.ReadBytesByName(baseName + ".secdat") ?? _paks.ReadByName(baseName + ".secdat");
                        if (secdatBytes != null)
                        {
                            report?.Invoke($"companion .secdat used for {name}");
                            var sec2 = SecDat.Read(secdatBytes);
                            string? srcDir = null;
                            try { srcDir = Path.GetDirectoryName(name); } catch { srcDir = null; }
                            foreach (string nf in sec2.NodeFiles)
                            {
                                if (TryReadListed(nf, srcDir, indexed, out var b, out string uri, out _))
                                    LoadWorldIndexFromBytes(index, uri, b, report, indexed);
                            }
                            foreach (string lf in sec2.LrentdatFiles)
                            {
                                if (TryReadListed(lf, srcDir, indexed, out var b, out string uri, out _))
                                    LoadWorldIndexFromBytes(index, uri, b, report, indexed);
                            }
                            recovered = true;
                        }
                    }
                    catch { }
                }
                if (!recovered) report?.Invoke($"secdat parse warning {name}: {ex.Message}");
            }
        }
        return index.Instances.Count - before;
    }

    public LoadedScene BuildSceneFromIndex(WorldIndex index, Action<string>? report = null, Action<double,double,string>? progress = null)
    {
        var scene = new LoadedScene();
        var meshCache = new Dictionary<string, LoadedMeshData?>(StringComparer.OrdinalIgnoreCase);
        var builtCache = new Dictionary<string, LoadedMeshData?>(StringComparer.OrdinalIgnoreCase);
        var texCache = new Dictionary<string, WpfResourceResolver.MaterialTexInfo?>(StringComparer.OrdinalIgnoreCase);
        var assetImport = new AssetImportService(_resolver, _paks, s => report?.Invoke(s));
        var placedSig = new HashSet<string>(StringComparer.Ordinal);
        var waterCells = new HashSet<long>();
        int max = index.Instances.Count; // load all (was capped at 5000)
        int skipped = 0, sptSkipped = 0, waterProxy = 0, depthSkipped = 0, dupSkipped = 0, lodSkipped = 0, terrainPlaced = 0;
        byte[]? waterFallback = null;
        for (int i = 0; i < max; i++)
        {
            var inst = index.Instances[i];
            string key = inst.Ref ?? "";
            if (IsWaterVolume(key) || IsWaterVolume(inst.EntityName)) { depthSkipped++; continue; }
            if (IsLandscapeLod(key) || IsLandscapeLod(inst.EntityName)) { lodSkipped++; continue; }
            if (!placedSig.Add(InstanceSig(inst))) { dupSkipped++; continue; }
            bool water = IsWaterSurface(key) || IsWaterSurface(inst.EntityName);
            if (!meshCache.TryGetValue(key, out var mesh))
            {
                try { mesh = _resolver.LoadMeshByName(inst.Ref); }
                catch { mesh = null; }
                meshCache[key] = mesh;
            }
            if (mesh == null)
            {
                skipped++; if (inst.SpeedTree) sptSkipped++;
                if (skipped <= 30) report?.Invoke($"missing ref: {(inst.Actor ? "actor" : "mesh")} '{inst.Ref}' file={inst.FileUri}");
                continue;
            }
            if ((i % 200) == 0) { progress?.Invoke(i, max, $"Building scene {i}/{max}..."); report?.Invoke($"scene: {i}/{max} placed={scene.Items.Count}"); }

            // A depth volume sits a meter under the surface. Its material is a water shader
            // with no diffuse, so leaving it in the scene draws a white sheet under the blue proxy.
            if (MeshIsDepth(mesh)) { depthSkipped++; continue; }
            // A drink barrel carries a water material on the liquid. That must not
            // turn the whole lrentdat prop into a water sheet: those stay visible
            // when every category is hidden, and pick skips them.
            if (!water && !HasToken(key, "barrel") && !HasToken(inst.EntityName ?? "", "barrel") && MeshIsWaterMaterial(mesh))
                water = true;

            // Terrain cells are authored in world space and their instance matrix is identity.
            // A water plane whose name contains "landscape" is a local mesh and must be shifted,
            // otherwise it hangs over the map at the northing used as height.
            bool namedTerrain = IsNamedTerrain(inst.Ref) || IsNamedTerrain(inst.EntityName);
            bool shiftMatrix = !(namedTerrain && IsIdentityPlacement(inst.WorldMatrix));
            if (water && !waterCells.Add(WaterCell(inst.WorldMatrix, shiftMatrix))) { dupSkipped++; continue; }
            bool terrain = IsLandscapeCell(key) || IsLandscapeCell(inst.EntityName);
            if (builtCache.TryGetValue(key, out var meshCopy) && meshCopy != null)
            {
                Place(scene, meshCopy, inst, shiftMatrix, water, terrain);
                if (water) waterProxy++;
                if (terrain) terrainPlaced++;
                continue;
            }

            meshCopy = new LoadedMeshData { SourceName = mesh.SourceName, Center = mesh.Center, Radius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax };
            var subs = new LoadedMeshData.Sub[mesh.SubMeshes.Length];
            for (int si = 0; si < mesh.SubMeshes.Length; si++)
            {
                var src = mesh.SubMeshes[si];
                subs[si] = new LoadedMeshData.Sub { Vertices = src.Vertices, Indices = src.Indices, MaterialName = src.MaterialName, DiffuseTextureName = src.DiffuseTextureName,
                    BlendWeights = src.BlendWeights, BlendNormals = src.BlendNormals, BlendUvs = src.BlendUvs };
            }
            meshCopy.SubMeshes = subs;
            try { assetImport.BindTextures(inst.Ref ?? key, meshCopy, indexRoots: false); } catch { }
            if (water) EnsureWaterColor(meshCopy);
            builtCache[key] = meshCopy;
            Place(scene, meshCopy, inst, shiftMatrix, water, terrain);
            if (water) waterProxy++;
            if (terrain) terrainPlaced++;
        }
        int seated = SeatFacialAttachments(scene);
        if (scene.Items.Count > 0)
        {
            var min = new Vector3(float.MaxValue); var maxv = new Vector3(float.MinValue);
            bool anySolid = false;
            foreach (var it in scene.Items)
            {
                if (it.ViewportOnly) continue;
                anySolid = true;
                min = Vector3.Min(min, it.WorldCenter - new Vector3(it.WorldRadius));
                maxv = Vector3.Max(maxv, it.WorldCenter + new Vector3(it.WorldRadius));
            }
            if (!anySolid)
            {
                foreach (var it in scene.Items)
                {
                    min = Vector3.Min(min, it.WorldCenter - new Vector3(it.WorldRadius));
                    maxv = Vector3.Max(maxv, it.WorldCenter + new Vector3(it.WorldRadius));
                }
            }
            scene.Center = (min + maxv) * 0.5f;
            scene.Radius = (maxv - min).Length() * 0.5f;
            if (scene.Radius < 1f) scene.Radius = 1f;
        }
        _log($"World scene build: placed={scene.Items.Count} terrain={terrainPlaced} water={waterProxy} depthSkipped={depthSkipped} lodSkipped={lodSkipped} dupSkipped={dupSkipped} skipped={skipped} sptSkipped={sptSkipped} facial={seated} (max={max}/{index.Instances.Count})");
        return scene;

        void EnsureWaterColor(LoadedMeshData mesh)
        {
            var subs = mesh.SubMeshes;
            if (subs == null || subs.Length == 0) return;
            bool missing = false;
            for (int s = 0; s < subs.Length; s++)
            {
                var sm = subs[s];
                if (sm == null || sm.TextureDds == null || sm.TextureDds.Length == 0) { missing = true; break; }
            }
            if (!missing) return;
            waterFallback ??= _resolver.TryLoadTextureByNameDirect("G3_Nature_Water_River_01_Diffuse_01.dds")
                ?? _resolver.TryLoadTextureByNameDirect("G3_Nature_Water_River_01_Diffuse_01")
                ?? _resolver.TryLoadTextureByBaseName("G3_Nature_Water_River_01_Diffuse_01");
            if (waterFallback == null || waterFallback.Length == 0) return;
            for (int s = 0; s < subs.Length; s++)
            {
                var sm = subs[s];
                if (sm != null && (sm.TextureDds == null || sm.TextureDds.Length == 0))
                    sm.TextureDds = waterFallback;
            }
        }
    }

    bool TryReadListed(string listed, string? srcDir, HashSet<string>? indexed, out byte[] bytes, out string uri, out bool duplicate)
    {
        duplicate = false;
        bytes = Array.Empty<byte>();
        string leaf = Path.GetFileName(listed) ?? listed;
        uri = listed;
        string? disk = null;
        if (indexed != null && _indexKept.TryGetValue(leaf, out var kept) && File.Exists(kept))
            disk = kept;
        else if (!string.IsNullOrEmpty(srcDir))
        {
            try
            {
                string beside = Path.Combine(srcDir, leaf);
                if (File.Exists(beside)) disk = beside;
            }
            catch { }
        }
        if (disk != null) uri = disk;
        if (indexed != null && !indexed.Add(leaf))
        {
            duplicate = true;
            return false;
        }
        if (disk != null)
        {
            try
            {
                bytes = File.ReadAllBytes(disk);
                return true;
            }
            catch { return false; }
        }
        byte[]? resolved = _resolver.ReadBytesByName(listed) ?? _paks.ReadByName(listed);
        if (resolved == null && !string.Equals(leaf, listed, StringComparison.OrdinalIgnoreCase))
            resolved = _resolver.ReadBytesByName(leaf) ?? _paks.ReadByName(leaf);
        if (resolved == null) return false;
        bytes = resolved;
        return true;
    }

    void LogIndexDup(string kept, string skipped)
    {
        if (string.IsNullOrEmpty(skipped)) return;
        if (_indexDupLogs >= 24) { _indexDupHidden++; return; }
        _indexDupLogs++;
        _log("World index keeps " + kept + " (" + FileStamp(kept) + "), skips " + skipped + " (" + FileStamp(skipped) + "). Same file name. The deeper folder is kept. A newer time does not win.");
    }

    static string FileStamp(string path)
    {
        try
        {
            if (File.Exists(path)) return File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm:ss");
        }
        catch { }
        return "not a disk file";
    }

    static int PathDepth(string path)
    {
        int n = 0;
        for (int i = 0; i < path.Length; i++)
            if (path[i] == '\\' || path[i] == '/') n++;
        return n;
    }

    static bool ClaimChild(string listed, HashSet<string>? indexed)
    {
        if (indexed == null) return true;
        string leaf = Path.GetFileName(listed) ?? listed;
        return indexed.Add(leaf);
    }

    static bool IsNamedTerrain(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.Contains("landscape", StringComparison.OrdinalIgnoreCase)
            || name.Contains("levelmesh", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Lowpoly world and explicit LOD1/LOD2 meshes. Landscape_Cell is the real ground, even though the files sit in a folder named lod.</summary>
    internal static bool IsLandscapeLod(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.Replace('\\', '/');
        int slash = n.LastIndexOf('/');
        string file = slash >= 0 ? n[(slash + 1)..] : n;
        if (file.Contains("Lowpoly", StringComparison.OrdinalIgnoreCase)) return true;
        return IsExplicitLod(file);
    }

    static bool IsLandscapeCell(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.Replace('\\', '/');
        int slash = n.LastIndexOf('/');
        string file = slash >= 0 ? n[(slash + 1)..] : n;
        return file.Contains("Landscape_Cell", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsExplicitLod(string file)
    {
        for (int i = 0; i + 3 < file.Length; i++)
        {
            char c0 = file[i], c1 = file[i + 1], c2 = file[i + 2];
            bool lod = (c0 == 'L' || c0 == 'l') && (c1 == 'O' || c1 == 'o') && (c2 == 'D' || c2 == 'd');
            if (!lod) continue;
            int j = i + 3;
            if (j < file.Length && file[j] == '_') j++;
            if (j < file.Length && char.IsDigit(file[j])) return true;
        }
        return false;
    }

    static bool IsIdentityPlacement(float[]? m)
    {
        if (m == null || m.Length < 16) return true;
        return MathF.Abs(m[0] - 1f) < 0.001f && MathF.Abs(m[5] - 1f) < 0.001f && MathF.Abs(m[10] - 1f) < 0.001f
            && MathF.Abs(m[12]) < 0.01f && MathF.Abs(m[13]) < 0.01f && MathF.Abs(m[14]) < 0.01f;
    }

    /// <summary>Underwater depth volumes. They are a second sheet and are not a surface to preview.</summary>
    static bool IsWaterVolume(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        string n = name.ToLowerInvariant();
        if (n.Contains("fall")) return false;
        return n.Contains("depth");
    }

    static bool MeshIsDepth(LoadedMeshData mesh)
    {
        var subs = mesh.SubMeshes;
        if (subs == null) return false;
        for (int i = 0; i < subs.Length; i++)
            if (IsWaterVolume(subs[i].MaterialName)) return true;
        return false;
    }

    static bool MeshIsWaterMaterial(LoadedMeshData mesh)
    {
        var subs = mesh.SubMeshes;
        if (subs == null || subs.Length == 0) return false;
        bool any = false;
        for (int i = 0; i < subs.Length; i++)
        {
            string mat = subs[i].MaterialName ?? "";
            if (mat.Length == 0 || !IsWaterSurface(mat)) return false;
            any = true;
        }
        return any;
    }

    /// <summary>One water sheet per 4 m. A second surface at the same spot is the white duplicate.</summary>
    static long WaterCell(float[]? m, bool shift)
    {
        float x = 0f, y = 0f, z = 0f;
        if (m != null && m.Length >= 16) { x = m[12]; y = m[13]; z = m[14]; }
        if (shift) { float t = y; y = z; z = t; }
        const float g = 400f;
        int ix = (int)MathF.Round(x / g);
        int iy = (int)MathF.Round(y / g);
        return ((long)ix << 32) ^ (uint)iy;
    }

    /// <summary>Flat water. One mesh, the game diffuse, depth volumes already skipped.</summary>
    static bool IsWaterSurface(string? name)
    {
        if (string.IsNullOrEmpty(name) || IsWaterVolume(name)) return false;
        string n = name.ToLowerInvariant();
        if (n.Contains("waterlily") || n.Contains("watermage") || n.Contains("waterwheel") || n.Contains("watermill")) return false;
        if (n.Contains("fall")) return false;
        return n.Contains("watermesh") || n.Contains("rivermesh") || n.Contains("oceanmesh") || n.Contains("lakemesh")
            || n.Contains("water_river") || n.Contains("water_ocean") || n.Contains("water_sea") || n.Contains("water_oasis")
            || n.Contains("landscape_lake");
    }

    static string InstanceSig(WorldIndex.Inst inst)
    {
        var m = inst.WorldMatrix;
        if (m == null || m.Length < 16) return (inst.Ref ?? "") + "|id";
        return string.Concat(inst.Ref, "|",
            MathF.Round(m[12]).ToString(System.Globalization.CultureInfo.InvariantCulture), "|",
            MathF.Round(m[13]).ToString(System.Globalization.CultureInfo.InvariantCulture), "|",
            MathF.Round(m[14]).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Hair and beards are separate meshes whose instance matrix sits on the actor origin.
    /// The skeleton keeps them on Slot_Hair and Slot_Beard, so a wig that is still at the feet is moved onto that slot.
    /// </summary>
    int SeatFacialAttachments(LoadedScene scene)
    {
        var actors = new List<LoadedScene.Item>();
        var facial = new List<LoadedScene.Item>();
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            string who = (it.Name ?? "") + " " + (it.Mesh?.SourceName ?? "");
            if (HasWord(who, "hair") || HasWord(who, "beard")) facial.Add(it);
            else if (it.Kind == LoadedScene.StreamKind.Actor) actors.Add(it);
        }
        if (facial.Count == 0 || actors.Count == 0) return 0;
        var slots = new Dictionary<string, (Matrix4x4 hair, Matrix4x4 beard, bool ok)>(StringComparer.OrdinalIgnoreCase);
        int moved = 0;
        for (int f = 0; f < facial.Count; f++)
        {
            var hair = facial[f];
            Vector3 hp = hair.Transform.Translation;
            LoadedScene.Item? best = null;
            float bestD = 400f * 400f;
            for (int a = 0; a < actors.Count; a++)
            {
                Vector3 feet = actors[a].Transform.Translation;
                float dx = hp.X - feet.X;
                float dy = hp.Y - feet.Y;
                float d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = actors[a]; }
            }
            if (best == null) continue;
            string src = best.Mesh?.SourceName ?? "";
            if (src.Length == 0) continue;
            if (!slots.TryGetValue(src, out var slot))
            {
                slot = LoadFacialSlots(src);
                slots[src] = slot;
            }
            if (!slot.ok) continue;
            bool beard = HasWord((hair.Name ?? "") + " " + (hair.Mesh?.SourceName ?? ""), "beard");
            Matrix4x4 lifted = (beard ? slot.beard : slot.hair) * best.Transform;
            Vector3 expect = lifted.Translation;
            Vector3 feetNow = best.Transform.Translation;
            float toFeet = Vector3.Distance(hp, feetNow);
            float toSlot = Vector3.Distance(hp, expect);
            if (toSlot + 30f < toFeet) continue;
            if (toFeet > 400f) continue;
            hair.Transform = lifted;
            hair.OriginalTransform = lifted;
            Vector3 local = hair.Mesh != null ? hair.Mesh.Center : Vector3.Zero;
            hair.WorldCenter = Vector3.Transform(local, lifted);
            hair.OriginalWorldCenter = hair.WorldCenter;
            moved++;
        }
        return moved;
    }

    (Matrix4x4 hair, Matrix4x4 beard, bool ok) LoadFacialSlots(string actorName)
    {
        try
        {
            string? path = _resolver.ResolveByName(actorName);
            byte[]? bytes = path != null && File.Exists(path) ? File.ReadAllBytes(path) : _resolver.ReadBytesByName(actorName);
            if (bytes == null || bytes.Length == 0) return (Matrix4x4.Identity, Matrix4x4.Identity, false);
            var actor = XactActor.Read(bytes, actorName);
            var g = AnimationRuntime.ComputeGlobals(actor, null, 0);
            Matrix4x4 hair = Matrix4x4.Identity, beard = Matrix4x4.Identity;
            bool hairOk = false, beardOk = false;
            for (int i = 0; i < actor.Nodes.Count && i < g.Length; i++)
            {
                string n = actor.Nodes[i].Name ?? "";
                if (!hairOk && n.Contains("Slot_Hair", StringComparison.OrdinalIgnoreCase)) { hair = g[i]; hairOk = true; }
                if (!beardOk && n.Contains("Slot_Beard", StringComparison.OrdinalIgnoreCase)) { beard = g[i]; beardOk = true; }
            }
            if (!hairOk) hair = beardOk ? beard : Matrix4x4.Identity;
            if (!beardOk) beard = hair;
            return (hair, beard, hairOk || beardOk);
        }
        catch { return (Matrix4x4.Identity, Matrix4x4.Identity, false); }
    }

    internal static void Place(LoadedScene scene, LoadedMeshData mesh, WorldIndex.Inst inst, bool shiftMatrix, bool water, bool terrain)
    {
        Matrix4x4 tr = Matrix4x4.Identity;
        if (inst.WorldMatrix != null && inst.WorldMatrix.Length >= 16)
        {
            var m = (float[])inst.WorldMatrix.Clone();
            // Landscape vertices are already in render space. Swapping their instance matrix
            // puts the terrain in a different basis than the sectors.
            if (shiftMatrix) GenomeCoords.ShiftMatrix(m);
            tr = new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
        }
        var c = Vector3.Transform(mesh.Center, tr);
        scene.Items.Add(new LoadedScene.Item
        {
            Mesh = mesh, Transform = tr, OriginalTransform = tr, WorldCenter = c, OriginalWorldCenter = c,
            WorldRadius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax,
            Name = inst.EntityName, SourceFile = inst.FileUri ?? "", Guid = inst.Guid ?? "", Template = "",
            Water = water, Terrain = terrain,
            Kind = water || terrain ? LoadedScene.StreamKind.Other : Classify(inst)
        });
    }

    static LoadedScene.StreamKind Classify(WorldIndex.Inst inst)
    {
        string file = inst.FileUri ?? "";
        string refName = inst.Ref ?? "";
        string entity = inst.EntityName ?? "";
        if (inst.SpeedTree || EndsWith(refName, ".spt") || EndsWith(file, ".spt"))
            return LoadedScene.StreamKind.Tree;
        if (inst.Vegetation || HasToken(entity, "grass") || HasToken(refName, "grass"))
            return LoadedScene.StreamKind.Grass;
        // Chests, grindstones, barbecues and chest pods are dynamic even when the mesh
        // name also contains Body or Head. A static barrel in a .node stays a node.
        if (IsDynamicProp(entity) || IsDynamicProp(refName))
            return LoadedScene.StreamKind.Entity;
        bool node = EndsWith(file, ".node");
        if (node && (HasToken(entity, "barrel") || HasToken(refName, "barrel")))
            return LoadedScene.StreamKind.Node;
        if (IsDecoration(entity) || IsDecoration(refName) || IsDecoration(file))
        {
            if (EndsWith(file, ".lrent") || EndsWith(file, ".lrentdat"))
                return LoadedScene.StreamKind.Entity;
            return LoadedScene.StreamKind.Node;
        }
        string who = string.IsNullOrEmpty(refName) ? entity : refName;
        // A static .node trophy, including an animal head on a wall, stays a node.
        // Living creatures in .xact / .lrent keep the capsule.
        if (!node && (HasWord(who, "body") || HasWord(who, "head") || IsCreature(who) || IsCreature(entity)))
            return LoadedScene.StreamKind.Actor;
        if (EndsWith(file, ".lrent") || EndsWith(file, ".lrentdat"))
            return LoadedScene.StreamKind.Entity;
        if (node)
            return LoadedScene.StreamKind.Node;
        if (inst.Actor || EndsWith(refName, ".xact") || EndsWith(refName, ".xmac") || EndsWith(file, ".xact"))
            return LoadedScene.StreamKind.Actor;
        return LoadedScene.StreamKind.Other;
    }

    static bool IsDynamicProp(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        return HasToken(value, "chest") || HasToken(value, "chestpod")
            || HasToken(value, "whet") || HasToken(value, "grind") || HasToken(value, "grindstone")
            || HasToken(value, "sharpen") || HasToken(value, "anvil") || HasToken(value, "campfire")
            || HasToken(value, "barbecue") || HasToken(value, "barbeque") || HasToken(value, "grill")
            || HasToken(value, "bench") || HasToken(value, "stool")
            || HasToken(value, "crate") || HasToken(value, "torch")
            || HasWord(value, "bed") || HasToken(value, "interact");
    }

    static bool IsDecoration(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        return HasToken(value, "trophy") || HasToken(value, "decor") || HasToken(value, "pelt")
            || HasToken(value, "mounted") || HasToken(value, "taxidermy");
    }

    static bool IsCreature(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        return HasWord(value, "wolf") || HasWord(value, "boar") || HasWord(value, "scavenger")
            || HasWord(value, "lizard") || HasWord(value, "snapper") || HasWord(value, "bison")
            || HasWord(value, "buffalo") || HasWord(value, "shadowbeast") || HasWord(value, "minecrawler")
            || HasWord(value, "vulture") || HasWord(value, "bloodfly") || HasWord(value, "ripper")
            || HasWord(value, "razor") || HasWord(value, "troll") || HasWord(value, "goblin")
            || HasWord(value, "zombie") || HasWord(value, "skeleton") || HasWord(value, "swampshark")
            || HasWord(value, "firevaran") || HasWord(value, "varan") || HasWord(value, "alligator")
            || HasWord(value, "mole") || HasWord(value, "orc");
    }

    static bool EndsWith(string value, string ext) =>
        value.EndsWith(ext, StringComparison.OrdinalIgnoreCase);

    static bool HasToken(string value, string token) =>
        !string.IsNullOrEmpty(value) && value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;

    static bool HasWord(string value, string token)
    {
        if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(token)) return false;
        int from = 0;
        while (from <= value.Length - token.Length)
        {
            int hit = value.IndexOf(token, from, StringComparison.OrdinalIgnoreCase);
            if (hit < 0) return false;
            bool left = hit == 0 || !char.IsLetter(value[hit - 1]);
            int end = hit + token.Length;
            bool right = end >= value.Length || !char.IsLetter(value[end]);
            if (left && right) return true;
            from = hit + 1;
        }
        return false;
    }

    public (WorldIndex index, int added, byte[] data) IndexOpenedFile(string path, Action<string>? report = null)
    {
        byte[] data = File.ReadAllBytes(path);
        string ext = Path.GetExtension(path).ToLowerInvariant();
        _resolver.Paks = _paks;
        _resolver.IndexRoots();
        var index = new WorldIndex();
        int added = LoadWorldIndexFromBytes(index, path, data, report);
        if (ext != ".secdat" && ext != ".sec") return (index, added, data);

        void Pull(SecDat sec)
        {
            string dir = Path.GetDirectoryName(path) ?? "";
            int pulled = 0;
            void Take(string listed, string label)
            {
                string leaf = Path.GetFileName(listed) ?? listed;
                string beside = Path.Combine(dir, leaf);
                bool besideHit = File.Exists(beside);
                byte[]? bytes = besideHit ? File.ReadAllBytes(beside) : _paks.ReadByName(leaf);
                string used = besideHit ? beside : leaf;
                if (bytes == null)
                {
                    string? resolved = _resolver.ResolveByName(leaf);
                    if (resolved != null && File.Exists(resolved)) { bytes = File.ReadAllBytes(resolved); used = resolved; }
                }
                if (bytes != null)
                {
                    added += LoadWorldIndexFromBytes(index, used, bytes, report);
                    pulled++;
                    report?.Invoke($"child {label}: {leaf}");
                }
                else report?.Invoke($"child {label} missing: {leaf}");
            }
            foreach (var nf in sec.NodeFiles) Take(nf, "node");
            foreach (var lf in sec.LrentdatFiles) Take(lf, "lrent");
            report?.Invoke($"sector children pulled: {pulled} (nodes={sec.NodeFiles.Count} lrents={sec.LrentdatFiles.Count})");
        }

        try { Pull(SecDat.Read(data)); }
        catch (Exception secEx)
        {
            bool recovered = false;
            if (ext == ".sec")
            {
                try
                {
                    string dir = Path.GetDirectoryName(path) ?? "";
                    string baseName = Path.GetFileNameWithoutExtension(path) ?? "";
                    string secdatPath = Path.Combine(dir, baseName + ".secdat");
                    byte[]? secdatBytes = File.Exists(secdatPath) ? File.ReadAllBytes(secdatPath) : _paks.ReadByName(baseName + ".secdat");
                    if (secdatBytes == null)
                    {
                        string? resolved = _resolver.ResolveByName(baseName + ".secdat");
                        if (resolved != null && File.Exists(resolved)) secdatBytes = File.ReadAllBytes(resolved);
                    }
                    if (secdatBytes != null)
                    {
                        report?.Invoke($"companion .secdat loaded: {baseName}.secdat");
                        Pull(SecDat.Read(secdatBytes));
                        recovered = true;
                    }
                }
                catch { }
            }
            if (!recovered) report?.Invoke($"sector parse warning: {secEx.Message}");
        }

        if (added == 0)
        {
            try
            {
                int extra = LoadWorldIndexFromBytes(index, path, data, report);
                added += extra;
                report?.Invoke($"fallback world parse: +{extra}");
            }
            catch (Exception fex) { report?.Invoke($"fallback parse failed: {fex.Message}"); }
        }
        if (added == 0 && ext == ".sec")
        {
            try
            {
                string dir = Path.GetDirectoryName(path) ?? "";
                string baseName = Path.GetFileNameWithoutExtension(path) ?? "";
                foreach (var candExt in new[] { ".lrentdat", ".node" })
                {
                    string beside = Path.Combine(dir, baseName + candExt);
                    if (!File.Exists(beside)) continue;
                    added += LoadWorldIndexFromBytes(index, beside, File.ReadAllBytes(beside), report);
                    report?.Invoke($"sibling by basename: {beside}");
                }
            }
            catch { }
        }
        return (index, added, data);
    }

    public readonly struct FileMerge
    {
        public readonly int Added;
        public readonly int Updated;
        public readonly List<LoadedScene.Item> Touched;
        public FileMerge(int added, int updated, List<LoadedScene.Item> touched)
        {
            Added = added;
            Updated = updated;
            Touched = touched;
        }
    }

    public static FileMerge MergeLoadedFile(LoadedScene current, LoadedScene incoming, string path)
    {
        int added = 0, updated = 0;
        var touched = new List<LoadedScene.Item>();
        var byGuid = new Dictionary<string, LoadedScene.Item>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < current.Items.Count; i++)
        {
            var live = current.Items[i];
            if (live == null) continue;
            string g = SceneIds.Norm(live.Guid);
            if (g.Length == 32 && !byGuid.ContainsKey(g)) byGuid[g] = live;
        }
        var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < current.Items.Count; i++)
        {
            var live = current.Items[i];
            if (live != null) have.Add(WorldProxyImportService.SectorItemKey(live));
        }
        for (int i = 0; i < incoming.Items.Count; i++)
        {
            var it = incoming.Items[i];
            if (it == null || it.Terrain || it.ViewportOnly || it.Mesh == null) continue;
            string g = SceneIds.Norm(it.Guid);
            if (g.Length == 32 && byGuid.TryGetValue(g, out var live))
            {
                live.Transform = it.Transform;
                live.OriginalTransform = it.Transform;
                live.WorldCenter = it.WorldCenter;
                live.OriginalWorldCenter = it.WorldCenter;
                string newSource = string.IsNullOrEmpty(it.SourceFile) ? path : it.SourceFile;

                if (!string.Equals(live.SourceFile, newSource, StringComparison.OrdinalIgnoreCase))
                {
                    live.SourceFile = newSource;
                    current.InvalidateSourceIndex();
                }
                updated++;
                touched.Add(live);
                continue;
            }
            string key = WorldProxyImportService.SectorItemKey(it);
            if (!have.Add(key)) continue;
            if (string.IsNullOrEmpty(it.SourceFile)) it.SourceFile = path;
            current.Items.Add(it);
            if (g.Length == 32) byGuid[g] = it;
            added++;
            touched.Add(it);
        }
        return new FileMerge(added, updated, touched);
    }
}
