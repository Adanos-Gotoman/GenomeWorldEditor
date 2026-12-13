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

    public WorldImportService(WpfResourceResolver resolver, PakStore paks, Action<string> log)
    {
        _resolver = resolver;
        _paks = paks;
        _log = log;
    }

    public (WorldIndex index, int files, int added) BuildIndexFromPaksAndRoots(Action<string>? report = null, Action<double,double,string>? progress = null)
    {
        _resolver.Paks = _paks;
        _resolver.IndexRoots();
        var index = new WorldIndex();
        int added = 0;
        int files = 0;
        var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (_paks.Paks.Count > 0)
        {
            var entries = new List<(PakStore.PakItem pak, GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Entry entry, string name, string ext)>();
            foreach (var pak in _paks.Paks)
                foreach (var entry in pak.Archive.Entries)
                {
                    string name = (entry.Name ?? "").Replace('\\','/');
                    string ext = Path.GetExtension(name).ToLowerInvariant();
                    if (ext == ".secdat" || ext == ".sec" || ext == ".node" || ext == ".lrentdat" || ext == ".lrent")
                        entries.Add((pak, entry, name, ext));
                }
            foreach (var it in entries.Where(x => x.ext == ".secdat" || x.ext == ".sec"))
            {
                string key = Path.GetFileName(it.name) ?? it.name;
                if (!loaded.Add(key)) continue;
                try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data, report, loaded); files++; _log($"  indexed {it.name}"); report?.Invoke($"indexed: {it.name}"); progress?.Invoke(files, 0, $"Indexing PAK world files... {files}"); }
                catch (Exception ex) { _log($"World index skip {it.name}: {ex.Message}"); report?.Invoke($"skip: {it.name} ({ex.Message})"); }
            }
            foreach (var it in entries.Where(x => x.ext == ".node" || x.ext == ".lrentdat" || x.ext == ".lrent"))
            {
                string key = Path.GetFileName(it.name) ?? it.name;
                if (!loaded.Add(key)) continue;
                try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data, report, loaded); files++; _log($"  indexed {it.name}"); report?.Invoke($"indexed: {it.name}"); progress?.Invoke(files, 0, $"Indexing PAK world files... {files}"); }
                catch (Exception ex) { _log($"World index skip {it.name}: {ex.Message}"); report?.Invoke($"skip: {it.name} ({ex.Message})"); }
            }
            _log($"World indexed from PAKs: files={files} instances={index.Instances.Count} (+{added})");
        }

        foreach (var root in _resolver.Roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var path in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".secdat" && ext != ".sec" && ext != ".node" && ext != ".lrentdat" && ext != ".lrent") continue;
                string key = Path.GetFileName(path) ?? path;
                if (!loaded.Add(key)) continue;
                try { byte[] data = File.ReadAllBytes(path); added += LoadWorldIndexFromBytes(index, path, data, report, loaded); files++; _log($"  indexed {path}"); report?.Invoke($"indexed: {path}"); progress?.Invoke(files, 0, $"Indexing world files... {files}"); }
                catch (Exception ex) { _log($"World index skip {path}: {ex.Message}"); report?.Invoke($"skip: {path} ({ex.Message})"); }
            }
        }

        return (index, files, added);
    }

    public int LoadWorldIndexFromBytes(WorldIndex index, string name, byte[] data, Action<string>? report = null, HashSet<string>? indexed = null)
    {
        string ext = Path.GetExtension(name).ToLowerInvariant();
        int before = index.Instances.Count;
        if (ext == ".node")
        {
            var nf = NodeFile.Read(data);
            foreach (var m in nf.MeshRefs) index.Add(new WorldIndex.Inst(name, m.MeshFileName, m.WorldMatrix, false, m.EntityName, Path.GetFileName(name) ?? ""));
            foreach (var s in nf.SptRefs) index.Add(new WorldIndex.Inst(name, s.SptFileName, s.WorldMatrix, false, true, s.EntityName, Path.GetFileName(name) ?? "", ""));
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
                        index.Add(new WorldIndex.Inst(name, ent.MeshFile, ent.WorldMatrix, false, ent.EntityName ?? "", Path.GetFileName(name) ?? ""));
                        meshRefs++;
                    }
                    if (!string.IsNullOrEmpty(ent.ActorFile))
                    {
                        index.Add(new WorldIndex.Inst(name, ent.ActorFile, ent.WorldMatrix, true, ent.EntityName ?? "", Path.GetFileName(name) ?? ""));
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
                            var b = _resolver.ReadBytesByName(nf) ?? _paks.ReadByName(nf);
                            if (b == null && !string.IsNullOrEmpty(srcDir)) { try { string p = Path.Combine(srcDir, Path.GetFileName(nf)); if (File.Exists(p)) b = File.ReadAllBytes(p); } catch { } }
                            if (b != null && ClaimChild(nf, indexed)) { resolvedNodes++; LoadWorldIndexFromBytes(index, nf, b, report, indexed); }
                            else { missingNodes++; if (missingNodes <= 30) report?.Invoke($"missing child node: {nf}"); }
                        }
                        foreach (string lf in sec.LrentdatFiles)
                        {
                            var b = _resolver.ReadBytesByName(lf) ?? _paks.ReadByName(lf);
                            if (b == null && !string.IsNullOrEmpty(srcDir)) { try { string p = Path.Combine(srcDir, Path.GetFileName(lf)); if (File.Exists(p)) b = File.ReadAllBytes(p); } catch { } }
                            if (b != null && ClaimChild(lf, indexed)) { resolvedLrents++; LoadWorldIndexFromBytes(index, lf, b, report, indexed); }
                            else { missingLrents++; if (missingLrents <= 30) report?.Invoke($"missing child lrent: {lf}"); }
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
                    var b = _resolver.ReadBytesByName(nf) ?? _paks.ReadByName(nf);
                    if (b == null && !string.IsNullOrEmpty(srcDir))
                    {
                        try { string p = Path.Combine(srcDir, Path.GetFileName(nf)); if (File.Exists(p)) b = File.ReadAllBytes(p); } catch { }
                    }
                    if (b != null && ClaimChild(nf, indexed)) { resolvedNodes++; LoadWorldIndexFromBytes(index, nf, b, report, indexed); }
                    else { missingNodes++; if (missingNodes <= 30) report?.Invoke($"missing child node: {nf} (srcDir={srcDir})"); }
                }
                foreach (string lf in sec.LrentdatFiles)
                {
                    var b = _resolver.ReadBytesByName(lf) ?? _paks.ReadByName(lf);
                    if (b == null && !string.IsNullOrEmpty(srcDir))
                    {
                        try { string p = Path.Combine(srcDir, Path.GetFileName(lf)); if (File.Exists(p)) b = File.ReadAllBytes(p); } catch { }
                    }
                    if (b != null && ClaimChild(lf, indexed)) { resolvedLrents++; LoadWorldIndexFromBytes(index, lf, b, report, indexed); }
                    else { missingLrents++; if (missingLrents <= 30) report?.Invoke($"missing child lrent: {lf} (srcDir={srcDir})"); }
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
                            foreach (string nf in sec2.NodeFiles)
                            {
                                var b = _resolver.ReadBytesByName(nf) ?? _paks.ReadByName(nf);
                                if (b != null && ClaimChild(nf, indexed)) LoadWorldIndexFromBytes(index, nf, b, report, indexed);
                            }
                            foreach (string lf in sec2.LrentdatFiles)
                            {
                                var b = _resolver.ReadBytesByName(lf) ?? _paks.ReadByName(lf);
                                if (b != null && ClaimChild(lf, indexed)) LoadWorldIndexFromBytes(index, lf, b, report, indexed);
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
        int skipped = 0, sptSkipped = 0, waterProxy = 0, depthSkipped = 0, dupSkipped = 0, lodSkipped = 0, xardas = 0, terrainPlaced = 0;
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
            if (!water && MeshIsWaterMaterial(mesh)) water = true;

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
                if (IsXardas(key) || IsXardas(inst.EntityName)) xardas++;
                continue;
            }

            meshCopy = new LoadedMeshData { SourceName = mesh.SourceName, Center = mesh.Center, Radius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax };
            var subs = new LoadedMeshData.Sub[mesh.SubMeshes.Length];
            for (int si = 0; si < mesh.SubMeshes.Length; si++)
            {
                var src = mesh.SubMeshes[si];
                subs[si] = new LoadedMeshData.Sub { Vertices = src.Vertices, Indices = src.Indices, MaterialName = src.MaterialName, DiffuseTextureName = src.DiffuseTextureName };
            }
            meshCopy.SubMeshes = subs;
            try { assetImport.BindTextures(inst.Ref ?? key, meshCopy, indexRoots: false); } catch { }
            if (water) EnsureWaterColor(meshCopy);
            builtCache[key] = meshCopy;
            Place(scene, meshCopy, inst, shiftMatrix, water, terrain);
            if (water) waterProxy++;
            if (terrain) terrainPlaced++;
            if (IsXardas(key) || IsXardas(inst.EntityName)) xardas++;
        }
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
        _log($"World scene build: placed={scene.Items.Count} terrain={terrainPlaced} water={waterProxy} depthSkipped={depthSkipped} lodSkipped={lodSkipped} xardas={xardas} dupSkipped={dupSkipped} skipped={skipped} sptSkipped={sptSkipped} (max={max}/{index.Instances.Count})");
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
    static bool IsLandscapeLod(string? name)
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

    static bool IsXardas(string? name) =>
        !string.IsNullOrEmpty(name) && name.Contains("Xardas", StringComparison.OrdinalIgnoreCase);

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
        if (subs == null) return false;
        for (int i = 0; i < subs.Length; i++)
            if (IsWaterSurface(subs[i].MaterialName)) return true;
        return false;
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

    static void Place(LoadedScene scene, LoadedMeshData mesh, WorldIndex.Inst inst, bool shiftMatrix, bool water, bool terrain)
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
        if (inst.Actor || EndsWith(refName, ".xact") || EndsWith(refName, ".xmac") || EndsWith(file, ".xact"))
            return LoadedScene.StreamKind.Actor;
        if (inst.SpeedTree || EndsWith(refName, ".spt") || EndsWith(file, ".spt"))
            return LoadedScene.StreamKind.Tree;
        if (HasToken(entity, "grass") || HasToken(refName, "grass") || HasToken(file, "grass"))
            return LoadedScene.StreamKind.Grass;
        if (EndsWith(file, ".lrent") || EndsWith(file, ".lrentdat"))
        {
            // Interaction props stay on the entity toggle. Bodies, heads and creatures
            // follow the actor toggle, so hiding beds and fires does not hide them.
            if (IsInteraction(entity) || IsInteraction(refName) || IsInteraction(file))
                return LoadedScene.StreamKind.Entity;
            if (IsLiving(entity) || IsLiving(refName) || IsLiving(file))
                return LoadedScene.StreamKind.Actor;
            return LoadedScene.StreamKind.Entity;
        }
        if (EndsWith(file, ".node"))
            return LoadedScene.StreamKind.Node;
        return LoadedScene.StreamKind.Other;
    }

    static readonly string[] InteractionWords =
    {
        "bed", "bench", "campfire", "bonfire", "fireplace", "firepit", "chair", "stool", "seat",
        "table", "chest", "door", "ladder", "torch", "barrel", "anvil", "cauldron", "shelf", "rack",
        "crate", "sack", "tent", "signpost", "lever", "coffin", "altar", "candle", "lamp", "lantern",
        "forge", "oven", "grill", "hammock", "throne", "cupboard", "wagon", "cart", "fence", "gate",
        "well", "dummy", "trap", "pillar", "column", "statue", "carpet", "rug"
    };

    static readonly string[] LivingWords =
    {
        "body", "head", "face", "npc", "hero", "human", "character", "creature", "monster",
        "guard", "citizen", "warrior", "bandit", "slave", "trader", "smith", "hunter", "mage",
        "priest", "farmer", "beggar", "paladin", "orc", "goblin", "wolf", "scavenger", "lurker",
        "crawler", "skeleton", "zombie", "troll", "razor", "bloodfly", "snapper", "lizard", "bison",
        "boar", "beast", "demon", "golem", "molerat", "alligator", "vulture", "varan", "ripper",
        "harpy", "meatbug", "nautilus", "shark", "turtle", "chicken", "dog", "pig", "cow", "rat",
        "warg", "rhino", "mammoth", "tiger", "lion", "jackal", "bear", "fox", "deer", "horse",
        "spider", "scorpion", "snake", "dragon", "drake", "ghoul", "undead"
    };

    static bool IsInteraction(string value) => HasAnyWord(value, InteractionWords);

    static bool IsLiving(string value) => HasAnyWord(value, LivingWords);

    static bool HasAnyWord(string value, string[] words)
    {
        for (int i = 0; i < words.Length; i++)
            if (HasWord(value, words[i])) return true;
        return false;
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
                byte[]? bytes = File.Exists(beside) ? File.ReadAllBytes(beside) : _paks.ReadByName(leaf);
                if (bytes == null)
                {
                    string? resolved = _resolver.ResolveByName(leaf);
                    if (resolved != null && File.Exists(resolved)) bytes = File.ReadAllBytes(resolved);
                }
                if (bytes != null)
                {
                    added += LoadWorldIndexFromBytes(index, leaf, bytes, report);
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
}
