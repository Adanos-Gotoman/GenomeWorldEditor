using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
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
                try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data, report); files++; _log($"  indexed {it.name}"); report?.Invoke($"indexed: {it.name}"); progress?.Invoke(files, 0, $"Indexing PAK world files... {files}"); }
                catch (Exception ex) { _log($"World index skip {it.name}: {ex.Message}"); report?.Invoke($"skip: {it.name} ({ex.Message})"); }
            }
            foreach (var it in entries.Where(x => x.ext == ".node" || x.ext == ".lrentdat" || x.ext == ".lrent"))
            {
                string key = Path.GetFileName(it.name) ?? it.name;
                if (!loaded.Add(key)) continue;
                try { byte[] data = it.pak.VolumePaths.Length > 1 ? it.pak.Archive.ReadEntry(it.entry, it.pak.VolumePaths) : it.pak.Archive.ReadEntry(it.entry, it.pak.PakPath); added += LoadWorldIndexFromBytes(index, it.name, data, report); files++; _log($"  indexed {it.name}"); report?.Invoke($"indexed: {it.name}"); progress?.Invoke(files, 0, $"Indexing PAK world files... {files}"); }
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
                try { byte[] data = File.ReadAllBytes(path); added += LoadWorldIndexFromBytes(index, path, data, report); files++; _log($"  indexed {path}"); report?.Invoke($"indexed: {path}"); progress?.Invoke(files, 0, $"Indexing world files... {files}"); }
                catch (Exception ex) { _log($"World index skip {path}: {ex.Message}"); report?.Invoke($"skip: {path} ({ex.Message})"); }
            }
        }

        return (index, files, added);
    }

    public int LoadWorldIndexFromBytes(WorldIndex index, string name, byte[] data, Action<string>? report = null)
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
                            if (b != null) { resolvedNodes++; LoadWorldIndexFromBytes(index, nf, b, report); }
                            else { missingNodes++; if (missingNodes <= 30) report?.Invoke($"missing child node: {nf}"); }
                        }
                        foreach (string lf in sec.LrentdatFiles)
                        {
                            var b = _resolver.ReadBytesByName(lf) ?? _paks.ReadByName(lf);
                            if (b == null && !string.IsNullOrEmpty(srcDir)) { try { string p = Path.Combine(srcDir, Path.GetFileName(lf)); if (File.Exists(p)) b = File.ReadAllBytes(p); } catch { } }
                            if (b != null) { resolvedLrents++; LoadWorldIndexFromBytes(index, lf, b, report); }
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
                    if (b != null) { resolvedNodes++; LoadWorldIndexFromBytes(index, nf, b, report); }
                    else { missingNodes++; if (missingNodes <= 30) report?.Invoke($"missing child node: {nf} (srcDir={srcDir})"); }
                }
                foreach (string lf in sec.LrentdatFiles)
                {
                    var b = _resolver.ReadBytesByName(lf) ?? _paks.ReadByName(lf);
                    if (b == null && !string.IsNullOrEmpty(srcDir))
                    {
                        try { string p = Path.Combine(srcDir, Path.GetFileName(lf)); if (File.Exists(p)) b = File.ReadAllBytes(p); } catch { }
                    }
                    if (b != null) { resolvedLrents++; LoadWorldIndexFromBytes(index, lf, b, report); }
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
                                if (b != null) LoadWorldIndexFromBytes(index, nf, b, report);
                            }
                            foreach (string lf in sec2.LrentdatFiles)
                            {
                                var b = _resolver.ReadBytesByName(lf) ?? _paks.ReadByName(lf);
                                if (b != null) LoadWorldIndexFromBytes(index, lf, b, report);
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
        int max = index.Instances.Count; // load all (was capped at 5000)
        int skipped = 0, sptSkipped = 0;
        for (int i = 0; i < max; i++)
        {
            var inst = index.Instances[i];
            string key = inst.Ref ?? "";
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

            if (builtCache.TryGetValue(key, out var meshCopy) && meshCopy != null)
            {
                Matrix4x4 transform = Matrix4x4.Identity;
                if (inst.WorldMatrix != null && inst.WorldMatrix.Length >= 16)
                {
                    var m = (float[])inst.WorldMatrix.Clone();
                    ShiftMatrixCoordsG3(m);
                    transform = new Matrix4x4(m[0],m[4],m[8],m[12], m[1],m[5],m[9],m[13], m[2],m[6],m[10],m[14], m[3],m[7],m[11],m[15]);
                }
                var c2 = Vector3.Transform(meshCopy.Center, transform);
                scene.Items.Add(new LoadedScene.Item { Mesh = meshCopy, Transform = transform, OriginalTransform = transform, WorldCenter = c2, OriginalWorldCenter = c2, WorldRadius = meshCopy.Radius, LocalMin = meshCopy.LocalMin, LocalMax = meshCopy.LocalMax, Name = inst.EntityName, SourceFile = inst.FileUri ?? "", Guid = inst.Guid ?? "", Template = "" });
                continue;
            }

            meshCopy = new LoadedMeshData { SourceName = mesh.SourceName, Center = mesh.Center, Radius = mesh.Radius, LocalMin = mesh.LocalMin, LocalMax = mesh.LocalMax };
            var subs = new LoadedMeshData.Sub[mesh.SubMeshes.Length];
            for (int si = 0; si < mesh.SubMeshes.Length; si++)
            {
                var src = mesh.SubMeshes[si];
                WpfResourceResolver.MaterialTexInfo? matInfo = null;
                if (!string.IsNullOrWhiteSpace(src.MaterialName))
                {
                    if (!texCache.TryGetValue(src.MaterialName, out matInfo))
                    {
                        try { matInfo = _resolver.TryLoadMaterialTextures(src.MaterialName); } catch { matInfo = null; }
                        if (matInfo == null || (matInfo.DiffuseDds == null && matInfo.NormalDds == null && matInfo.SpecularDds == null))
                        {
                            // Fallback for actors/world refs: material name may be a direct texture or basename.
                            try
                            {
                                byte[]? direct = _resolver.TryLoadTextureByNameDirect(src.MaterialName);
                                if (direct == null || direct.Length == 0)
                                {
                                    string baseName = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(src.MaterialName));
                                    if (string.IsNullOrWhiteSpace(baseName)) baseName = Path.GetFileNameWithoutExtension(src.MaterialName);
                                    direct = _resolver.TryLoadTextureByBaseName(baseName);
                                }
                                if (direct != null && direct.Length > 0)
                                    matInfo = new WpfResourceResolver.MaterialTexInfo { DiffuseDds = direct };
                            }
                            catch { }
                        }
                        else if (matInfo.DiffuseDds == null)
                        {
                            // got normal/spec from xshmat but diffuse missing - try harder
                            try
                            {
                                string baseName = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(src.MaterialName));
                                if (string.IsNullOrWhiteSpace(baseName)) baseName = Path.GetFileNameWithoutExtension(src.MaterialName);
                                var direct = _resolver.TryLoadTextureByBaseName(baseName) ?? _resolver.TryLoadTextureByNameDirect(src.MaterialName);
                                if (direct != null && direct.Length > 0) matInfo.DiffuseDds = direct;
                            }
                            catch { }
                        }
                        // Last resort: try loading the xshmat and taking any non-normal/spec hint as diffuse
                        if (matInfo != null && matInfo.DiffuseDds == null && !string.IsNullOrWhiteSpace(src.MaterialName))
                        {
                            try
                            {
                                byte[]? matBytes = _resolver.ReadBytesByName(src.MaterialName);
                                if (matBytes != null)
                                {
                                    var md = GenomeWorldEditor.Dx11.Formats.Mesh.XshmatParser.Parse(matBytes);
                                    foreach (var hint in md.TextureHints)
                                    {
                                        var l = (hint ?? string.Empty).ToLowerInvariant();
                                        if (l.Contains("norm") || l.Contains("_nm") || l.Contains("nrm") || l.Contains("spec") || l.Contains("_sp")) continue;
                                        var dds = _resolver.TryLoadTextureByNameDirect(hint) ?? _resolver.TryLoadTextureByBaseName(Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(hint)));
                                        if (dds != null && dds.Length > 0) { matInfo.DiffuseDds = dds; break; }
                                    }
                                }
                            }
                            catch { }
                        }
                        texCache[src.MaterialName] = matInfo;
                    }
                }
                if (matInfo?.DiffuseDds == null && !string.IsNullOrWhiteSpace(src.MaterialName))
                {
                    // log once per material
                    if (texCache.TryGetValue("__log__" + src.MaterialName, out _)) { }
                    else { texCache["__log__" + src.MaterialName] = null; report?.Invoke($"tex miss: mat='{src.MaterialName}'"); }
                }
                subs[si] = new LoadedMeshData.Sub { Vertices = src.Vertices, Indices = src.Indices, MaterialName = src.MaterialName, TextureDds = matInfo?.DiffuseDds, SpecularDds = matInfo?.SpecularDds, NormalDds = matInfo?.NormalDds, AlphaBlend = matInfo?.HasAlpha ?? false };
            }
            meshCopy.SubMeshes = subs;
            builtCache[key] = meshCopy;
            Matrix4x4 transform = Matrix4x4.Identity;
            if (inst.WorldMatrix != null && inst.WorldMatrix.Length >= 16)
            {
                var m = (float[])inst.WorldMatrix.Clone();
                ShiftMatrixCoordsG3(m); // G3-style basis like actor/mesh imports (column-major)
                // Convert G3 column-major float[16] to .NET row-major Matrix4x4
                transform = new Matrix4x4(
                    m[0], m[4], m[8],  m[12],
                    m[1], m[5], m[9],  m[13],
                    m[2], m[6], m[10], m[14],
                    m[3], m[7], m[11], m[15]);
            }
            var c = Vector3.Transform(meshCopy.Center, transform);
            scene.Items.Add(new LoadedScene.Item { Mesh = meshCopy, Transform = transform, OriginalTransform = transform, WorldCenter = c, OriginalWorldCenter = c, WorldRadius = meshCopy.Radius, LocalMin = meshCopy.LocalMin, LocalMax = meshCopy.LocalMax, Name = inst.EntityName, SourceFile = inst.FileUri ?? "", Guid = inst.Guid ?? "", Template = "" });
        }
        if (scene.Items.Count > 0)
        {
            var min = new Vector3(float.MaxValue); var maxv = new Vector3(float.MinValue);
            foreach (var it in scene.Items) { min = Vector3.Min(min, it.WorldCenter - new Vector3(it.WorldRadius)); maxv = Vector3.Max(maxv, it.WorldCenter + new Vector3(it.WorldRadius)); }
            scene.Center = (min + maxv) * 0.5f;
            scene.Radius = (maxv - min).Length() * 0.5f;
            if (scene.Radius < 1f) scene.Radius = 1f;
        }
        _log($"World scene build: placed={scene.Items.Count} skipped={skipped} sptSkipped={sptSkipped} (max={max}/{index.Instances.Count})");
        return scene;
    }

    // Port of Android Xact.Mat.shiftMatrixCoords: converts G3 matrix basis to viewer basis.
    internal static void ShiftMatrixCoordsG3(float[] a)
    {
        if (a == null || a.Length < 16) return;
        static void Swap(float[] arr, int i, int j) { (arr[i], arr[j]) = (arr[j], arr[i]); }
        Swap(a, 1, 2); Swap(a, 4, 8); Swap(a, 5, 10); Swap(a, 6, 9); Swap(a, 7, 11); Swap(a, 13, 14);
    }
}
