using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>Copies a sector file and patches entity matrices by GUID. The window only chooses the path.</summary>
internal static class SectorSaveService
{
    public readonly struct Dest
    {
        public readonly bool Ok;
        public readonly string FullDest;
        public readonly string Log;
        public readonly string? Dialog;
        public Dest(bool ok, string fullDest, string log, string? dialog)
        {
            Ok = ok;
            FullDest = fullDest;
            Log = log;
            Dialog = dialog;
        }
    }

    public static List<string> Sources(LoadedScene? scene, IEnumerable<int> selected, string? sectorRowKey, Action<string> log)
    {
        var list = new List<string>();
        if (scene != null)
        {
            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                if (it == null || it.ViewportOnly || it.Water) continue;
                if (!TransformMoved(it) && !HasBind(it) && !it.Inserted) continue;
                if (it.Inserted && !IsSectorFile(it.SourceFile)) continue;
                Add(list, it.SourceFile);
            }
        }
        foreach (string removed in RemovedSources())
            Add(list, removed);
        if (list.Count > 0)
        {
            log("Save sector: " + list.Count + " file(s) with edits.");
            return list;
        }
        if (scene != null)
        {
            foreach (int i in selected)
            {
                if ((uint)i >= (uint)scene.Items.Count) continue;
                Add(list, scene.Items[i].SourceFile);
            }
        }
        if (list.Count >= 2) return list;
        if (IsSectorFile(sectorRowKey))
        {
            list.Clear();
            Add(list, sectorRowKey);
        }
        return list;
    }

    public static int Rank(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".node") return 0;
        if (ext == ".lrentdat") return 1;
        return 2;
    }

    public static Dest Accept(string source, string dest, IEnumerable<string> dataRoots)
    {
        string fullDest = dest;
        string fullSrc;
        try
        {
            fullDest = Path.GetFullPath(dest);
            fullSrc = Path.GetFullPath(source);
        }
        catch (Exception ex)
        {
            return new Dest(false, dest, "Save sector refused: " + ex.Message, null);
        }
        if (string.Equals(fullDest, fullSrc, StringComparison.OrdinalIgnoreCase))
            return new Dest(false, fullDest, "Save sector refused: destination is the file the scene was loaded from. " + fullSrc,
                "This is the file the scene was loaded from. It was not overwritten.\n" + fullSrc);
        if (File.Exists(fullDest) && UnderRoot(fullDest, dataRoots))
            return new Dest(false, fullDest, "Save sector refused: another copy under Data already has this name. " + fullDest,
                "Data already has another file with this name. It was not overwritten.\n" + fullDest);
        return new Dest(true, fullDest, "", null);
    }

    /// <summary>Returns how many new objects had no donor, or -1 when the file was not written. replaceChosen overwrites a file inside the folder the user picked in Settings.</summary>
    public static int Write(string source, string dest, IEnumerable<string> dataRoots, LoadedScene? scene, IEnumerable<int> selected, bool includeLoose, Action<string> log, bool replaceChosen = false)
    {
        try
        {
            string fullSrc = Path.GetFullPath(source);
            string fullDest = Path.GetFullPath(dest);
            if (!replaceChosen && (string.Equals(fullSrc, fullDest, StringComparison.OrdinalIgnoreCase)
                || (File.Exists(fullDest) && UnderRoot(fullDest, dataRoots))))
            {
                log("Save sector refused before write: " + fullDest);
                return -1;
            }
            dest = fullDest;
            byte[] data = File.ReadAllBytes(source);
            int inserted = 0, noDonor = 0;
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (ext == ".lrent")
                log("Save sector: .lrent is a stub. Dynamic entities are written to the sibling .lrentdat.");
            if ((ext == ".node" || ext == ".lrentdat") && scene != null)
            {
                if (data.Length <= 1000)
                    data = SeedEmpty(source, data, scene, includeLoose, dataRoots, log, out inserted, out noDonor);
                else
                    data = InsertMissing(source, data, scene, selected, includeLoose, dataRoots, log, dest, out inserted, out noDonor);
            }
            var offsets = LoadMatrixOffsets(source, data);
            var chains = ParentMatrices(data, source);
            int patched = 0, skipped = 0, missing = 0, clash = 0, boxes = 0, boxLeft = 0, locals = 0, localBoxes = 0;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var used = new HashSet<int>();
            var planned = new Dictionary<int, float[]>();
            var work = new List<(LoadedScene.Item it, int off, string g, float[] neu)>();
            if (scene != null)
            {
                for (int i = 0; i < scene.Items.Count; i++)
                {
                    var it = scene.Items[i];
                    if (!SameFile(it.SourceFile, source)) continue;
                    if (it.ViewportOnly || it.Water) { skipped++; continue; }
                    string g = SceneIds.Norm(it.Guid);
                    if (g.Length == 0) { skipped++; continue; }
                    if (!seen.Add(g)) clash++;
                    if (!offsets.TryGetValue(g, out var slots)) { missing++; continue; }
                    for (int s = 0; s < slots.Count; s++)
                    {
                        int off = slots[s];
                        if (!used.Add(off) || off < 0 || off + 64 > data.Length) { clash++; continue; }
                        float tail = BitConverter.ToSingle(data, off + 60);
                        if (Math.Abs(tail - 1f) > 0.05f)
                        {
                            missing++;
                            log("Save sector skip " + g + " tail=" + tail.ToString("0.###") + " at " + off);
                            continue;
                        }
                        float[] neu = FileMatrix(it.Transform);
                        planned[off] = neu;
                        work.Add((it, off, g, neu));
                    }
                }
                for (int w = 0; w < work.Count; w++)
                {
                    var job = work[w];
                    bool found = chains.TryGetValue(job.g, out var chain);
                    bool fitted = FitMeshLocal(data, job.off, job.it);
                    if (fitted) localBoxes++;
                    if (WriteFileMatrix(data, job.off, job.it.Transform, out Vector3 bmin, out Vector3 bmax))
                    {
                        boxes++;
                        if (found && chain.Self == job.off && chain.Parents != null)
                        {
                            for (int p = 0; p < chain.Parents.Length; p++)
                                ExpandTree(data, chain.Parents[p], bmin, bmax);
                        }
                    }
                    else boxLeft++;
                    if (fitted && RebuildFromLocal(data, job.off, job.neu, out bmin, out bmax))
                    {
                        if (found && chain.Self == job.off && chain.Parents != null)
                        {
                            for (int p = 0; p < chain.Parents.Length; p++)
                                ExpandTree(data, chain.Parents[p], bmin, bmax);
                        }
                    }
                    patched++;
                    bool hasParent = found && chain.Parents != null && chain.Parents.Length > 0 && chain.Parents[0] != job.off;
                    float[]? parent = null;
                    if (hasParent)
                    {
                        int po = chain.Parents![0];
                        if (!planned.TryGetValue(po, out parent))
                            parent = Read16(data, po);
                    }
                    if (WriteLocal(data, job.off, job.neu, hasParent, parent)) locals++;
                }
            }
            int points = scene == null ? 0 : PatchBinds(data, source, scene);
            data = DropRemoved(source, data, scene, log);
            if (ext == ".node")
                data = LinkNodeTree(source, data, dataRoots, log);
            if (ext == ".node")
                data = MatchNodeCollision(source, data, dataRoots, dest, log);
            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                log("Save sector replaces the original file.");
            File.WriteAllBytes(dest, data);
            ForgetRemovedSource(source);
            if (!SameFile(source, dest)) ForgetRemovedSource(dest);
            if (ext == ".node" || ext == ".lrentdat") CoverContext(source, dest, data, log);
            if (ext == ".node") BakeNodeCollision(dest, data, dataRoots, scene, log);
            log("Sector " + Describe(source) + ": patched " + patched + " by GUID, inserted " + inserted + ", no donor " + noDonor + ", skipped " + skipped + ", not in file " + missing + ", clashes " + clash + ". Wrote " + dest);
            if (patched > 0)
                log("Save sector: bounding boxes moved with " + boxes + " matrices, left " + boxLeft + ".");
            if (localBoxes > 0)
                log("Save sector: local box rewritten " + localBoxes + ".");
            if (locals > 0)
                log("Save sector: local matrix rewritten " + locals + ". The game rebuilds the world matrix from it.");
            if (points > 0)
                log("Save sector: navigation points rewritten " + points + ".");
            if (inserted > 0)
                log("Save sector: new entities have their own GUID, local matrix and cull spheres. The retail game reads this copy.");
            return noDonor;
        }
        catch (Exception ex) { log("Save sector failed for " + source + ": " + ex.Message); return -1; }
    }

    /// <summary>Same relative path under the chosen Data folder. Does not create directories.</summary>
    public static string? DestInFolder(string source, string saveRoot, IEnumerable<string> dataRoots)
    {
        string fullSrc;
        string root;
        try
        {
            fullSrc = Path.GetFullPath(source);
            root = Path.GetFullPath(saveRoot);
        }
        catch { return null; }
        if (!Directory.Exists(root)) return null;
        string rel = RelativeUnder(fullSrc, dataRoots);
        if (rel.Length == 0 || rel.Contains("..", StringComparison.Ordinal)) return null;
        string dest;
        try { dest = Path.GetFullPath(Path.Combine(root, rel)); }
        catch { return null; }
        string guard = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!dest.StartsWith(guard, StringComparison.OrdinalIgnoreCase)) return null;
        return dest;
    }

    /// <summary>
    /// Saves a sector created in the open project back into that same folder and turns its name on
    /// in that project's world list. Does not write the game Data tree.
    /// </summary>
    public static bool TrySaveInProject(string source, string projectDir, LoadedScene? scene, IEnumerable<int> selected, bool includeLoose, IEnumerable<string> dataRoots, Action<string> log, out int report)
    {
        report = 0;
        if (!IsProjectSector(source, projectDir)) return false;
        string full;
        try { full = Path.GetFullPath(source); }
        catch (Exception ex)
        {
            log("Save sector: " + ex.Message);
            report = -1;
            return true;
        }
        string sectorDir = Path.GetDirectoryName(full) ?? "";
        string name = Path.GetFileName(sectorDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string worldDir = SectorStamp.WorldAbove(sectorDir);
        if (worldDir.Length == 0 || SectorStamp.IsLibrary(worldDir) || !Inside(worldDir, projectDir))
        {
            log("Save sector: " + name + " has no world list inside the open project.");
            report = -1;
            return true;
        }
        report = Write(full, full, dataRoots, scene, selected, includeLoose, log, replaceChosen: true);
        if (report < 0) return true;
        string listPath = Path.Combine(worldDir, Path.GetFileName(worldDir) + ".wrldatasc");
        if (!Inside(listPath, projectDir) || !SectorStamp.Include(listPath, name))
        {
            log("Save sector: " + name + " was not turned on in " + listPath);
            report = -1;
            return true;
        }
        log("Sector on: " + name + "=true in " + listPath);
        log("Sector files stay in " + sectorDir);
        return true;
    }

    static bool IsProjectSector(string source, string projectDir)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(projectDir)) return false;
        if (SectorStamp.IsLibrary(source) || SectorStamp.IsLibrary(projectDir)) return false;
        string full;
        try { full = Path.GetFullPath(source); }
        catch { return false; }
        if (!File.Exists(full) || !Inside(full, projectDir)) return false;
        string? dir = Path.GetDirectoryName(full);
        if (string.IsNullOrEmpty(dir)) return false;
        string folder = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return folder.Length > 0 && File.Exists(Path.Combine(dir, folder + ".secdat"));
    }

    static bool Inside(string path, string root)
    {
        try
        {
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string baseDir = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full.Equals(baseDir, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(baseDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    static string RelativeUnder(string fullSrc, IEnumerable<string> dataRoots)
    {
        string best = "";
        string rel = "";
        foreach (var root in dataRoots)
        {
            if (string.IsNullOrWhiteSpace(root)) continue;
            string r;
            try { r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
            catch { continue; }
            string prefix = r + Path.DirectorySeparatorChar;
            if (!fullSrc.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (r.Length <= best.Length) continue;
            best = r;
            rel = fullSrc.Substring(prefix.Length);
        }
        if (rel.Length > 0) return rel;
        int at = fullSrc.IndexOf("Projects_compiled", StringComparison.OrdinalIgnoreCase);
        if (at < 0) return "";
        return fullSrc.Substring(at);
    }

    /// <summary>Exact file name, extension included, anywhere under the chosen Projects_compiled.</summary>
    public static Dictionary<string, List<string>> IndexLeaves(string root)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return map;
        var opt = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        string[] patterns = { "*.node", "*.lrentdat", "*.lrent" };
        for (int p = 0; p < patterns.Length; p++)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, patterns[p], opt); }
            catch { continue; }
            foreach (string file in files)
            {
                string leaf = Path.GetFileName(file);
                if (leaf.Length == 0) continue;
                if (!map.TryGetValue(leaf, out var list))
                    map[leaf] = list = new List<string>();
                list.Add(file);
            }
        }
        return map;
    }

    public static List<string> Matches(Dictionary<string, List<string>> index, string source)
    {
        var found = new List<string>();
        if (index == null || string.IsNullOrWhiteSpace(source)) return found;
        string leaf = Path.GetFileName(source);
        if (leaf.Length == 0 || !index.TryGetValue(leaf, out var hits) || hits == null) return found;
        var scored = new List<(string path, int score, int depth)>();
        for (int i = 0; i < hits.Count; i++)
            scored.Add((hits[i], CommonTail(source, hits[i]), DepthOf(hits[i])));
        scored.Sort((a, b) =>
        {
            int c = b.score.CompareTo(a.score);
            if (c != 0) return c;
            return b.depth.CompareTo(a.depth);
        });
        for (int i = 0; i < scored.Count; i++) found.Add(scored[i].path);
        return found;
    }

    /// <summary>0 when one folder is clearly the source's own path. -1 when the user has to choose.</summary>
    public static int Preferred(string root, string source, IReadOnlyList<string> ordered)
    {
        if (ordered == null || ordered.Count == 0) return -1;
        if (ordered.Count == 1) return 0;
        int best = CommonTail(source, ordered[0]);
        for (int i = 1; i < ordered.Count; i++)
            if (CommonTail(source, ordered[i]) == best) return -1;
        int depth = DepthBelow(root, ordered[0]);
        for (int i = 1; i < ordered.Count; i++)
            if (DepthBelow(root, ordered[i]) > depth) return -1;
        return 0;
    }

    public static string FolderLabel(string root, string full)
    {
        string dir = Path.GetDirectoryName(full) ?? "";
        if (dir.Length == 0) return full;
        string r;
        try { r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
        catch { return dir; }
        string prefix = r + Path.DirectorySeparatorChar;
        string fullDir;
        try { fullDir = Path.GetFullPath(dir); }
        catch { return dir; }
        if (string.Equals(fullDir, r, StringComparison.OrdinalIgnoreCase)) return "(root)";
        if (fullDir.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return fullDir.Substring(prefix.Length);
        return fullDir;
    }

    static int CommonTail(string a, string b)
    {
        var sa = SplitPath(a);
        var sb = SplitPath(b);
        int n = 0;
        int ia = sa.Count - 1, ib = sb.Count - 1;
        while (ia >= 0 && ib >= 0 && string.Equals(sa[ia], sb[ib], StringComparison.OrdinalIgnoreCase))
        {
            n++;
            ia--;
            ib--;
        }
        return n;
    }

    static int DepthOf(string path) => SplitPath(path).Count;

    static int DepthBelow(string root, string full)
    {
        string label = FolderLabel(root, full);
        if (label == "(root)") return 0;
        return SplitPath(label).Count;
    }

    static List<string> SplitPath(string path)
    {
        var parts = new List<string>();
        string[] bits = (path ?? "").Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (int i = 0; i < bits.Length; i++)
            if (bits[i].Length > 0) parts.Add(bits[i]);
        return parts;
    }

    static void Add(List<string> list, string? path)
    {
        if (!IsSectorFile(path)) return;
        for (int i = 0; i < list.Count; i++)
            if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase)) return;
        list.Add(path!);
    }

    static bool HasBind(LoadedScene.Item it)
    {
        return SceneIds.Norm(it.BindWork).Length == 32
            || SceneIds.Norm(it.BindRelax).Length == 32
            || SceneIds.Norm(it.BindSleep).Length == 32;
    }

    static int PatchBinds(byte[] data, string source, LoadedScene scene)
    {
        int n = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it == null || it.ViewportOnly || !SameFile(it.SourceFile, source) || !HasBind(it)) continue;
            string g = SceneIds.Norm(it.Guid);
            if (g.Length != 32 || !seen.Add(g)) continue;
            n += NavExtract.ApplyPointBinds(data, g, it.BindWork, it.BindRelax, it.BindSleep);
        }
        return n;
    }

    static bool TransformMoved(LoadedScene.Item it)
    {
        var a = it.Transform;
        var b = it.OriginalTransform;
        if (MathF.Abs(a.M41 - b.M41) > 0.05f || MathF.Abs(a.M42 - b.M42) > 0.05f || MathF.Abs(a.M43 - b.M43) > 0.05f)
            return true;
        return MathF.Abs(a.M11 - b.M11) > 0.0001f || MathF.Abs(a.M12 - b.M12) > 0.0001f || MathF.Abs(a.M13 - b.M13) > 0.0001f
            || MathF.Abs(a.M21 - b.M21) > 0.0001f || MathF.Abs(a.M22 - b.M22) > 0.0001f || MathF.Abs(a.M23 - b.M23) > 0.0001f
            || MathF.Abs(a.M31 - b.M31) > 0.0001f || MathF.Abs(a.M32 - b.M32) > 0.0001f || MathF.Abs(a.M33 - b.M33) > 0.0001f;
    }

    public static bool IsSectorFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".node" || ext == ".lrent" || ext == ".lrentdat";
    }

    static bool UnderRoot(string fullPath, IEnumerable<string> dataRoots)
    {
        foreach (var root in dataRoots)
        {
            if (string.IsNullOrWhiteSpace(root)) continue;
            string r;
            try { r = Path.GetFullPath(root); }
            catch { continue; }
            if (!r.EndsWith(Path.DirectorySeparatorChar)) r += Path.DirectorySeparatorChar;
            if (fullPath.StartsWith(r, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>An empty created node has no class to copy. The first mesh is cloned from a retail file that already contains that mesh, together with that file's string table.</summary>
    static byte[] SeedEmpty(string source, byte[] data, LoadedScene scene, bool includeLoose, IEnumerable<string> dataRoots, Action<string> log, out int inserted, out int noDonor)
    {
        inserted = 0;
        noDonor = 0;
        var pending = new List<LoadedScene.Item>();
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it.ViewportOnly || it.Water || !it.Inserted) continue;
            bool mine = SameFile(it.SourceFile, source);
            bool loose = includeLoose && !IsSectorFile(it.SourceFile);
            if (mine || loose) pending.Add(it);
        }
        if (pending.Count == 0) return data;
        WorldFile wf;
        try { wf = WorldFile.Open(data, source); }
        catch (Exception ex)
        {
            noDonor = pending.Count;
            log("Insert: the empty sector file did not parse. " + ex.Message);
            return data;
        }
        string donorPath = "";
        WorldFile? donorFile = null;
        bool node = source.EndsWith(".node", StringComparison.OrdinalIgnoreCase);
        for (int i = 0; i < pending.Count; i++)
        {
            var it = pending[i];
            string leaf = MeshLeaf(it);
            string game = GameLeaf(leaf, dataRoots);
            bool locked = donorPath.Length > 0;
            if (!locked)
                log("Insert: looking for an existing " + (game.Length == 0 ? leaf : game) + " to clone into the empty " + Path.GetFileName(source) + ".");
            bool tree = Path.GetExtension(leaf).Equals(".spt", StringComparison.OrdinalIgnoreCase);
            bool adopted = false;
            if (FindDonor(node, leaf, game, dataRoots, source, ref donorPath, ref donorFile, out int donor))
            {
                float[] fm = FileMatrix(it.Transform);
                float[]? bmin = null, bmax = null;
                if (FileBox(it, out float[] lo, out float[] hi)) { bmin = lo; bmax = hi; }
                adopted = donorFile != null && wf.AdoptRoot(donorFile, donor, GuidToBytes(SceneIds.Norm(it.Guid)), fm, bmin, bmax);
            }
            if (!adopted && tree && node && InsertForeignTree(wf, leaf, game, dataRoots, source, it, log))
                adopted = true;
            if (!adopted)
            {
                noDonor++;
                if (locked && !tree)
                    log("Insert: " + game + " is not in " + Path.GetFileName(donorPath) + ". This new node keeps that file's string table, so another file's class cannot be mixed in.");
                else if (!tree)
                    log("Insert: " + (game.Length == 0 ? leaf : game) + " has no existing copy to clone into " + Path.GetFileName(source) + ". The class block cannot be invented.");
                continue;
            }
            it.SourceFile = source;
            inserted++;
            if (donorFile != null && donor >= 0 && donor < donorFile.Ents.Count)
            {
                string who = donorFile.Ents[donor].Name ?? "";
                if (who.Length == 0) who = "the existing entity";
                log("Insert: " + game + " is the one mesh in " + Path.GetFileName(source) + ", cloned from " + who + " in " + Path.GetFileName(donorPath) + ".");
            }
        }
        return inserted == 0 ? data : wf.Bytes();
    }

    static bool InsertForeignTree(WorldFile wf, string leaf, string game, IEnumerable<string> dataRoots, string skip, LoadedScene.Item it, Action<string> log)
    {
        string donorPath = "";
        WorldFile? donorFile = null;
        if (!FindDonor(true, leaf, game, dataRoots, skip, ref donorPath, ref donorFile, out int donor) || donorFile == null)
        {
            log("Insert: " + (game.Length == 0 ? leaf : game) + " has no existing SpeedTree copy to clone.");
            return false;
        }
        float[] fm = FileMatrix(it.Transform);
        float[]? bmin = null, bmax = null;
        if (FileBox(it, out float[] lo, out float[] hi)) { bmin = lo; bmax = hi; }
        if (!wf.AdoptForeign(donorFile, donor, GuidToBytes(SceneIds.Norm(it.Guid)), fm, bmin, bmax))
        {
            log("Insert: " + game + " was found in " + Path.GetFileName(donorPath) + ", but its SpeedTree strings could not be remapped.");
            return false;
        }
        int born = wf.Ents.Count - 1;
        string have = Path.GetFileName(wf.PictureOf(born).Tree ?? "");
        if (game.Length > 0 && !string.Equals(have, game, StringComparison.OrdinalIgnoreCase) && !wf.RetargetVisual(born, game))
        {
            wf.Deleted[born] = true;
            log("Insert: " + leaf + " was copied from " + Path.GetFileName(donorPath) + ", but its tree name could not be rewritten.");
            return false;
        }
        string who = donorFile.Ents[donor].Name ?? "";
        if (who.Length == 0) who = "the existing tree";
        log("Insert: " + game + " is written as eCSpeedTree_PS, cloned from " + who + " in " + Path.GetFileName(donorPath) + ".");
        return true;
    }

    static bool FindDonor(bool node, string leaf, string game, IEnumerable<string> roots, string skip, ref string donorPath, ref WorldFile? donorFile, out int donor)
    {
        donor = -1;
        if (donorFile != null && donorPath.Length > 0)
        {
            var have = DonorByMesh(donorPath, donorFile.Src);
            var byGuid = DonorIndex(donorFile);
            if (TryDonor(have, byGuid, game, out donor) || TryDonor(have, byGuid, leaf, out donor)) return true;
            return false;
        }
        string pat = node ? "*.node" : "*.lrentdat";
        string needle = game.Length > 0 ? game : leaf;
        if (needle.Length < 3 || roots == null) return false;
        byte[] ascii = System.Text.Encoding.ASCII.GetBytes(needle);
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, pat, SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var file in files)
            {
                if (SameFile(file, skip)) continue;
                try
                {
                    var info = new FileInfo(file);
                    if (info.Length < 1000 || info.Length > 4L * 1024 * 1024) continue;
                    byte[] bytes = File.ReadAllBytes(file);
                    if (IndexOfAscii(bytes, ascii) < 0) continue;
                    var opened = WorldFile.Open(bytes, file);
                    var map = DonorByMesh(file, bytes);
                    var index = DonorIndex(opened);
                    if (!TryDonor(map, index, game, out donor) && !TryDonor(map, index, leaf, out donor)) continue;
                    donorPath = file;
                    donorFile = opened;
                    return true;
                }
                catch { }
            }
        }
        return false;
    }

    static Dictionary<string, int> DonorIndex(WorldFile wf)
    {
        var byGuid = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < wf.Ents.Count; i++)
        {
            string hex = HexGuid(wf.Ents[i].Guid);
            if (hex.Length == 32 && !byGuid.ContainsKey(hex)) byGuid[hex] = i;
        }
        return byGuid;
    }

    static byte[] InsertMissing(string source, byte[] data, LoadedScene scene, IEnumerable<int> selected, bool includeLoose, IEnumerable<string> dataRoots, Action<string> log, string dest, out int inserted, out int noDonor)
    {
        inserted = 0;
        noDonor = 0;
        _ = selected;
        var offsets = LoadMatrixOffsets(source, data);
        var pending = new List<LoadedScene.Item>();
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it.ViewportOnly || it.Water) continue;
            string g = SceneIds.Norm(it.Guid);
            if (g.Length == 0 || offsets.ContainsKey(g)) continue;
            bool mine = SameFile(it.SourceFile, source);
            bool loose = includeLoose && it.Inserted && !IsSectorFile(it.SourceFile);
            if (mine || loose) pending.Add(it);
        }
        bool node = source.EndsWith(".node", StringComparison.OrdinalIgnoreCase);
        if (pending.Count == 0 && !node) return data;
        WorldFile wf;
        try { wf = WorldFile.Open(data, source); }
        catch (Exception ex)
        {
            noDonor = pending.Count;
            log("Insert: the sector did not parse, so nothing was added. " + ex.Message);
            return data;
        }
        var byGuid = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < wf.Ents.Count; i++)
        {
            string hex = HexGuid(wf.Ents[i].Guid);
            if (hex.Length == 32 && !byGuid.ContainsKey(hex)) byGuid[hex] = i;
        }
        var donors = DonorByMesh(source, data);
        var fresh = new HashSet<int>();
        var localBoxes = new Dictionary<int, float[]>();
        var shapeBoxes = new Dictionary<int, float[][]>();
        var boxCache = new Dictionary<string, float[][]>(StringComparer.OrdinalIgnoreCase);
        var cookFrom = new Dictionary<string, LoadedScene.Item>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < pending.Count; i++)
        {
            var it = pending[i];
            string leaf = MeshLeaf(it);
            string game = GameLeaf(leaf, dataRoots);
            int donor = -1;
            bool exact = false;
            string copied = SceneIds.Norm(it.DonorGuid);
            if (copied.Length == 32 && byGuid.TryGetValue(copied, out int copiedDonor))
            {
                donor = copiedDonor;
                exact = true;
            }
            else if (TryDonor(donors, byGuid, leaf, out int foundDonor) || TryDonor(donors, byGuid, game, out foundDonor))
            {
                donor = foundDonor;
                exact = true;
            }
            else if (TryStemDonor(donors, leaf, out string stemGuid) && byGuid.TryGetValue(stemGuid, out int stemDonor))
            {
                donor = stemDonor;
                exact = true;
            }
            bool retarget = false;
            if (!exact)
            {
                if (!IsResourceLeaf(leaf))
                {
                    noDonor++;
                    log("Insert: " + (leaf.Length == 0 ? it.Name : leaf) + " has no twin in " + Path.GetFileName(source) + ". The class block cannot be invented, so the game would not load it.");
                    continue;
                }
                donor = wf.FindVisualDonor(Path.GetExtension(leaf));
                if (donor < 0 && node && Path.GetExtension(leaf).Equals(".spt", StringComparison.OrdinalIgnoreCase))
                {
                    if (!InsertForeignTree(wf, leaf, game, dataRoots, source, it, log))
                    {
                        noDonor++;
                        continue;
                    }
                    it.SourceFile = source;
                    inserted++;
                    continue;
                }
                if (donor < 0)
                {
                    noDonor++;
                    log("Insert: " + leaf + " has no visual class to copy in " + Path.GetFileName(source) + ". Select a sector that already contains a mesh of that kind.");
                    continue;
                }
                retarget = true;
            }
            float[] fm = FileMatrix(it.Transform);
            float[]? bmin = null, bmax = null;
            bool turned = exact && LinearChanged(fm, wf.Ents[donor].World);
            if ((!exact || turned) && FileBox(it, out float[] lo, out float[] hi)) { bmin = lo; bmax = hi; }
            if (!wf.CloneLike(donor, GuidToBytes(SceneIds.Norm(it.Guid)), fm, bmin, bmax))
            {
                noDonor++;
                continue;
            }
            int born = wf.Ents.Count - 1;
            bool aimed = false;
            if (retarget)
            {
                try { aimed = wf.RetargetVisual(born, game); }
                catch { aimed = false; }
            }
            if (retarget && !aimed)
            {
                wf.Deleted[born] = true;
                noDonor++;
                log("Insert: " + leaf + " was copied from " + wf.Ents[donor].Name + ", but its mesh name could not be rewritten. Nothing was added.");
                continue;
            }
            if (retarget && leaf.IndexOf("Landscape_Cell", StringComparison.OrdinalIgnoreCase) >= 0)
                ClearVisualPath(wf, born);
            it.SourceFile = source;
            inserted++;
            if (retarget) fresh.Add(born);
            if (retarget && MeshLocalBox(it, out float[] localBox)) localBoxes[born] = localBox;
            if (retarget)
            {
                string colLeaf = MeshStem(game) + "_COL.xnvmsh";
                if (!boxCache.TryGetValue(colLeaf, out float[][]? known) || known == null)
                {
                    known = FindRetailBoxes(colLeaf, dataRoots, log);
                    boxCache[colLeaf] = known;
                }
                if (known.Length > 0) shapeBoxes[born] = known;
            }
            if (retarget)
            {
                string cls = DonorClass(wf.Ents[donor], Path.GetExtension(game));
                string col = MeshStem(game) + "_COL.xnvmsh";
                cookFrom[col] = it;
                bool hasCol = MeshNames(dataRoots).ContainsKey(col);
                bool colClass = false;
                var donorClasses = wf.Ents[donor].Classes;
                if (donorClasses != null)
                    for (int c = 0; c < donorClasses.Count; c++)
                        if (donorClasses[c] == "eCCollisionShape_PS") colClass = true;
                string who = wf.Ents[donor].Name ?? "";
                if (who.Length == 0) who = "entity #" + donor;
                log("Insert: " + leaf + " is written as " + game + " in " + Path.GetFileName(source)
                    + " using " + (cls.Length == 0 ? "the visual class" : cls) + " of " + who + ". "
                    + (colClass
                        ? "Collision is aimed at " + col + " when this cell is saved."
                        : "The copied entity has no eCCollisionShape_PS, so the game will not use " + col + "."));
            }
            else
            {
                string who = wf.Ents[donor].Name ?? "";
                if (who.Length == 0) who = "the existing entity";
                log("Insert: " + leaf + " copies " + who + " in " + Path.GetFileName(source) + ". Collision and the cull sphere come from that entity.");
            }
        }
        var cols = new List<string>();
        if (node) wf.AimStaticCollision(cols, fresh, localBoxes, shapeBoxes);
        if (node) MatchWorldCollision(wf, dataRoots, dest, log);
        var seenCol = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < cols.Count; i++)
        {
            if (!seenCol.Add(cols[i])) continue;
            log("Collision: " + cols[i] + " is the solid for this mesh.");
            cookFrom.TryGetValue(cols[i], out LoadedScene.Item sourceMesh);
            PlaceCook(cols[i], dataRoots, dest, log, sourceMesh);
        }
        return inserted == 0 && cols.Count == 0 ? data : wf.Bytes();
    }

    static float[][] FindRetailBoxes(string col, IEnumerable<string> roots, Action<string> log)
    {
        if (string.IsNullOrEmpty(col) || roots == null) return Array.Empty<float[]>();
        byte[] pat = System.Text.Encoding.ASCII.GetBytes(col);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*.node", SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var file in files)
            {
                if (!seen.Add(file)) continue;
                try
                {
                    var info = new FileInfo(file);
                    if (info.Length < 1000 || info.Length > 32L * 1024 * 1024) continue;
                    byte[] data = File.ReadAllBytes(file);
                    if (IndexOfAscii(data, pat) < 0) continue;
                    var donor = WorldFile.Open(data, file);
                    float[][] boxes = donor.ShapeBoxesFor(col);
                    if (boxes == null || boxes.Length == 0) continue;
                    log("Collision boxes: " + col + " copied from " + Path.GetFileName(file) + ".");
                    return boxes;
                }
                catch { }
            }
        }
        log("Collision boxes: " + col + " has no existing shape. The visible mesh box is used.");
        return Array.Empty<float[]>();
    }

    static int IndexOfAscii(byte[] data, byte[] pat)
    {
        if (pat.Length == 0 || data.Length < pat.Length) return -1;
        for (int i = 0; i <= data.Length - pat.Length; i++)
        {
            int k = 0;
            for (; k < pat.Length; k++) if (data[i + k] != pat[k]) break;
            if (k == pat.Length) return i;
        }
        return -1;
    }

    static readonly List<(string Guid, string Source)> Removed = new();

    public static void NoteRemoved(LoadedScene.Item? item)
    {
        if (item == null || item.ViewportOnly || item.Water) return;
        NoteRemovedGuid(item.Guid, item.SourceFile);
    }

    public static void NoteRemovedGuid(string? guidHex, string? source)
    {
        string guid = SceneIds.Norm(guidHex);
        if (guid.Length != 32 || !IsSectorFile(source)) return;
        for (int i = 0; i < Removed.Count; i++)
            if (Removed[i].Guid == guid && SameFile(Removed[i].Source, source)) return;
        Removed.Add((guid, source ?? ""));
    }

    public static void ForgetRemoved(LoadedScene.Item? item)
    {
        if (item == null) return;
        ForgetRemovedGuid(item.Guid);
    }

    public static void ForgetRemovedGuid(string? guidHex)
    {
        string guid = SceneIds.Norm(guidHex);
        if (guid.Length != 32) return;
        for (int i = Removed.Count - 1; i >= 0; i--)
            if (Removed[i].Guid == guid) Removed.RemoveAt(i);
    }

    public static void ClearRemoved() => Removed.Clear();

    static IEnumerable<string> RemovedSources()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Removed.Count; i++)
        {
            string source = Removed[i].Source;
            if (!IsSectorFile(source) || !seen.Add(source)) continue;
            yield return source;
        }
    }

    static void ForgetRemovedSource(string source)
    {
        for (int i = Removed.Count - 1; i >= 0; i--)
            if (SameFile(Removed[i].Source, source)) Removed.RemoveAt(i);
    }

    static byte[] DropRemoved(string source, byte[] data, LoadedScene? scene, Action<string> log)
    {
        _ = scene;
        var drop = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Removed.Count; i++)
            if (SameFile(Removed[i].Source, source)) drop.Add(Removed[i].Guid);
        if (drop.Count == 0) return data;
        WorldFile wf;
        try { wf = WorldFile.Open(data, source); }
        catch (Exception ex)
        {
            log("Save sector: deleted objects were not removed. " + ex.Message);
            return data;
        }
        int n = 0;
        for (int i = 0; i < wf.Ents.Count; i++)
        {
            string guid = HexGuid(wf.Ents[i].Guid);
            if (!drop.Contains(guid)) continue;
            wf.Deleted[i] = true;
            n++;
        }
        if (n == 0) return data;
        log("Save sector: removed " + n + " deleted object(s) from " + Path.GetFileName(source) + ".");
        return wf.Bytes();
    }

    // Retail static nodes keep Root, an empty helper, and a parent link on every mesh.
    // Save used to leave a new sector as unparented roots, and the game drew only entity 0.
    static byte[] LinkNodeTree(string source, byte[] data, IEnumerable<string> dataRoots, Action<string> log)
    {
        WorldFile wf;
        try { wf = WorldFile.Open(data, source); }
        catch (Exception ex)
        {
            log("Save sector: node tree was not read. " + ex.Message);
            return data;
        }
        if (wf.IsLrent || wf.Ents.Count == 0 || wf.HasRetailNodeTree()) return data;
        WorldFile? donor = FindRootDonor(dataRoots, source);
        if (donor == null)
        {
            log("Save sector: no retail Root donor, so " + Path.GetFileName(source) + " stays without parent links.");
            return data;
        }
        if (!wf.EnsureRetailNodeTree(donor))
        {
            log("Save sector: Root and parent links were not written into " + Path.GetFileName(source) + ".");
            return data;
        }
        log("Save sector: " + Path.GetFileName(source) + " now has Root, the empty helper, and parent links.");
        return wf.Bytes();
    }

    static WorldFile? FindRootDonor(IEnumerable<string> dataRoots, string skip)
    {
        const string leaf = "G3_World_01_x-225000y0z-265000_CStat.node";
        if (dataRoots == null) return null;
        foreach (var root in dataRoots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, leaf, SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var file in files)
            {
                if (SameFile(file, skip)) continue;
                try
                {
                    WorldFile donor = WorldFile.Open(File.ReadAllBytes(file), file);
                    if (!donor.IsLrent && donor.Ents.Count >= 2
                        && string.Equals(donor.Ents[0].Name, "Root", StringComparison.Ordinal)
                        && donor.Ents[0].Classes.Count == 0 && donor.Ents[1].Classes.Count == 0)
                        return donor;
                }
                catch { }
            }
        }
        return null;
    }

    // A mesh cloned from a building keeps that building's shape count.
    // The game then asks the cook for mesh slots the file does not have, and the placed mesh has no solid.
    static byte[] MatchNodeCollision(string source, byte[] data, IEnumerable<string> dataRoots, string dest, Action<string> log)
    {
        WorldFile wf;
        try { wf = WorldFile.Open(data, source); }
        catch (Exception ex)
        {
            log("Collision: " + Path.GetFileName(source) + " shapes were not read. " + ex.Message);
            return data;
        }
        if (wf.IsLrent) return data;
        int changed = MatchWorldCollision(wf, dataRoots, dest, log);
        return changed == 0 ? data : wf.Bytes();
    }

    static int MatchWorldCollision(WorldFile wf, IEnumerable<string> dataRoots, string dest, Action<string> log)
    {
        if (wf == null || wf.IsLrent) return 0;
        var roots = CollisionRoots(dataRoots, dest);
        var donors = new Dictionary<string, KeyValuePair<WorldFile, int>>(StringComparer.OrdinalIgnoreCase);
        int changed = 0;
        for (int i = 0; i < wf.Ents.Count; i++)
        {
            if (wf.Deleted[i]) continue;
            string leaf = wf.CollisionMeshLeaf(i);
            int shapes = wf.CollisionShapeCount(i);
            if (leaf.Length == 0 || shapes <= 0) continue;
            string colPath = CollisionBake.FindLeaf(leaf, roots);
            int meshes = CountCookMeshes(colPath);
            if (meshes <= 0 || shapes == meshes) continue;
            if (!donors.TryGetValue(leaf, out var donor))
            {
                donor = FindCollisionDonor(leaf, meshes, roots, wf.Path);
                donors[leaf] = donor;
            }
            if (donor.Key == null || donor.Value < 0)
            {
                log("Collision: " + leaf + " has " + shapes + " shapes and " + meshes + " meshes, and no retail donor with that shape count.");
                continue;
            }
            if (!wf.ReplaceCollisionFrom(i, donor.Key, donor.Value))
            {
                log("Collision: " + (wf.Ents[i].Name ?? leaf) + " kept " + shapes + " shapes. The retail collision class was not copied.");
                continue;
            }
            changed++;
            log("Collision: " + (wf.Ents[i].Name ?? leaf) + " now has " + meshes + " shapes, matching " + leaf + ".");
        }
        return changed;
    }

    static List<string> CollisionRoots(IEnumerable<string> dataRoots, string dest)
    {
        var roots = new List<string>();
        if (dataRoots != null)
            foreach (string root in dataRoots)
                if (!string.IsNullOrWhiteSpace(root)) roots.Add(root);
        string project = ProjectHome(dest ?? "");
        if (project.Length > 0) roots.Add(project);
        return roots;
    }

    static KeyValuePair<WorldFile, int> FindCollisionDonor(string leaf, int meshes, List<string> roots, string skip)
    {
        byte[] pat = System.Text.Encoding.ASCII.GetBytes(leaf);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*.node", SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var file in files)
            {
                if (!seen.Add(file)) continue;
                if (skip != null && skip.Length > 0 && SameFile(file, skip)) continue;
                try
                {
                    var info = new FileInfo(file);
                    if (info.Length < 1000 || info.Length > 32L * 1024 * 1024) continue;
                    byte[] data = File.ReadAllBytes(file);
                    if (IndexOfAscii(data, pat) < 0) continue;
                    var donor = WorldFile.Open(data, file);
                    int at = donor.FindCollisionEntity(leaf, meshes);
                    if (at >= 0) return new KeyValuePair<WorldFile, int>(donor, at);
                }
                catch { }
            }
        }
        return new KeyValuePair<WorldFile, int>(null, -1);
    }

    static int CountCookMeshes(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return 0;
        byte[] data;
        try { data = File.ReadAllBytes(path); }
        catch { return 0; }
        int meshes = 0;
        for (int i = 0; i <= data.Length - 8; i++)
        {
            if (data[i] == (byte)'N' && data[i + 1] == (byte)'X' && data[i + 2] == (byte)'S' && data[i + 3] == 1
                && data[i + 4] == (byte)'M' && data[i + 5] == (byte)'E' && data[i + 6] == (byte)'S' && data[i + 7] == (byte)'H')
                meshes++;
        }
        return meshes;
    }

    static void BakeNodeCollision(string dest, byte[] data, IEnumerable<string> dataRoots, LoadedScene? scene, Action<string> log)
    {
        if (SectorStamp.IsLibrary(dest))
        {
            log("Collision: the game folder is not written.");
            return;
        }
        string home = CollisionBake.PhysicDir(ProjectHome(dest));
        if (SectorStamp.IsLibrary(home))
        {
            log("Collision: the game folder is not written.");
            return;
        }
        NodeFile nf;
        try { nf = NodeFile.Read(data); }
        catch (Exception ex)
        {
            log("Collision: " + Path.GetFileName(dest) + " did not parse. " + ex.Message);
            return;
        }
        var roots = new List<string>();
        if (dataRoots != null)
            foreach (string root in dataRoots)
                if (!string.IsNullOrWhiteSpace(root)) roots.Add(root);
        string project = ProjectHome(dest);
        if (project.Length > 0) roots.Add(project);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < nf.MeshRefs.Count; i++)
        {
            string leaf = Path.GetFileName(nf.MeshRefs[i].MeshFileName ?? "");
            if (leaf.Length == 0) continue;
            string ext = Path.GetExtension(leaf).ToLowerInvariant();
            if (ext != ".xcmsh" && ext != ".xlmsh") continue;
            if (!seen.Add(leaf)) continue;
            LoadedScene.Item? item = FindSceneMesh(scene, dest, leaf);
            string meshPath = MeshPathOf(item, leaf, roots);
            if (leaf.IndexOf("Landscape_Cell", StringComparison.OrdinalIgnoreCase) >= 0)
                PlaceLandscapeMesh(meshPath, leaf, project, log);
            string col = MeshStem(leaf) + "_COL.xnvmsh";
            PlaceCook(col, roots, dest, log, item, meshPath);
        }
    }

    static void PlaceCook(string col, IEnumerable<string> roots, string dest, Action<string> log, LoadedScene.Item sourceMesh)
    {
        PlaceCook(col, roots, dest, log, sourceMesh, "");
    }

    static void PlaceCook(string col, IEnumerable<string> roots, string dest, Action<string> log, LoadedScene.Item? sourceMesh, string meshPath)
    {
        if (col.Length == 0 || SectorStamp.IsLibrary(dest)) return;
        string project = ProjectHome(dest);
        string physic = CollisionBake.PhysicDir(project.Length > 0 ? project : Path.GetDirectoryName(dest) ?? "");
        if (physic.Length == 0 || SectorStamp.IsLibrary(physic)) return;
        string to = Path.Combine(physic, col);
        if (meshPath.Length == 0) meshPath = MeshPathOf(sourceMesh, Path.GetFileNameWithoutExtension(col).Replace("_COL", "") + ".xcmsh", roots);
        if (CollisionBake.Fresh(meshPath, to)) return;
        string existing = CollisionBake.FindLeaf(col, roots);
        bool projectMesh = meshPath.Length > 0 && project.Length > 0 && Inside(meshPath, project);
        if (existing.Length > 0 && CollisionBake.Fresh(meshPath, existing) && !projectMesh)
        {
            log("Collision: " + col + " stays with the existing cook.");
            return;
        }
        if (meshPath.Length > 0 && File.Exists(meshPath) && CollisionBake.CookMeshFile(meshPath, to, log)) return;
        BakeSceneCook(sourceMesh, to, log);
    }

    static void BakeSceneCook(LoadedScene.Item? item, string to, Action<string> log)
    {
        if (item == null || item.Mesh == null || item.Mesh.SubMeshes == null)
        {
            log("Collision: no mesh triangles to cook for " + Path.GetFileName(to) + ".");
            return;
        }
        var verts = new List<float>();
        var inds = new List<uint>();
        var subs = item.Mesh.SubMeshes;
        for (int s = 0; s < subs.Length; s++)
        {
            var sub = subs[s];
            if (sub == null || sub.Vertices == null || sub.Indices == null || sub.Indices.Length < 3) continue;
            uint b = (uint)(verts.Count / 3);
            for (int v = 0; v < sub.Vertices.Length; v++)
            {
                Vector3 p = sub.Vertices[v].Position;
                verts.Add(p.X);
                verts.Add(p.Z);
                verts.Add(p.Y);
            }
            for (int k = 0; k < sub.Indices.Length; k++) inds.Add(sub.Indices[k] + b);
        }
        CollisionBake.CookTriangles(verts, inds, to, log);
    }

    static string ProjectHome(string dest)
    {
        string game = GameDataOf(dest);
        if (game.Length > 0) return game;
        try { return Path.GetDirectoryName(Path.GetFullPath(dest)) ?? ""; }
        catch { return ""; }
    }

    static LoadedScene.Item? FindSceneMesh(LoadedScene? scene, string source, string leaf)
    {
        if (scene == null) return null;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it == null || it.Water) continue;
            string named = Path.GetFileName(it.Mesh?.SourceName ?? "");
            if (named.Length == 0) named = Path.GetFileName(it.Name ?? "");
            if (!named.Equals(leaf, StringComparison.OrdinalIgnoreCase)) continue;
            if (SameFile(it.SourceFile, source) || it.Inserted) return it;
        }
        return null;
    }

    static string MeshPathOf(LoadedScene.Item? item, string leaf, IEnumerable<string> roots)
    {
        if (item != null)
        {
            string src = item.SourceFile ?? "";
            if (File.Exists(src) && Path.GetFileName(src).Equals(leaf, StringComparison.OrdinalIgnoreCase)) return src;
            string named = item.Mesh?.SourceName ?? "";
            if (File.Exists(named)) return named;
        }
        return CollisionBake.FindLeaf(leaf, roots);
    }

    static void PlaceLandscapeMesh(string meshPath, string leaf, string project, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(meshPath) || !File.Exists(meshPath) || string.IsNullOrWhiteSpace(project)) return;
        if (SectorStamp.IsLibrary(project)) return;
        string folder = LandscapeFolder(leaf);
        string dest = Path.Combine(project, "_compiledMesh", folder, "lod", leaf);
        try
        {
            if (string.Equals(Path.GetFullPath(meshPath), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? project);
            File.Copy(meshPath, dest, true);
            log("Landscape mesh: " + dest);
        }
        catch (Exception ex) { log("Landscape mesh was not copied: " + ex.Message); }
    }

    static string LandscapeFolder(string leaf)
    {
        string stem = Path.GetFileNameWithoutExtension(leaf ?? "");
        int at = stem.LastIndexOf("_Cell_", StringComparison.OrdinalIgnoreCase);
        string folder = at > 0 ? stem.Substring(0, at) + "_01" : stem;
        if (!folder.StartsWith("G3_", StringComparison.OrdinalIgnoreCase)) folder = "G3_" + folder;
        return folder;
    }

    static bool ClearVisualPath(WorldFile wf, int index)
    {
        if (index < 0 || index >= wf.Raw.Count || wf.Deleted[index]) return false;
        WorldFile.Entity e = wf.Ents[index];
        if (!e.Span.Valid) return false;
        byte[] raw = wf.Raw[index];
        int mOff = e.Span.Matrix - e.Span.Start;
        int p = mOff + 251;
        if (mOff < 2 || p < 0 || p + 4 > raw.Length) return false;
        int n = BitConverter.ToInt32(raw, p);
        p += 4;
        if (n < 0 || n > 2000) return false;
        int empty = wf.Intern("");
        if (empty < 0) return false;
        bool wrote = false;
        for (int ci = 0; ci < n; ci++)
        {
            if (p + 10 > raw.Length) return wrote;
            p += 8;
            string cn = TableName(wf, raw, ref p);
            if (p + 11 > raw.Length) return wrote;
            p += 7;
            if (p + 4 > raw.Length) return wrote;
            int size = BitConverter.ToInt32(raw, p);
            p += 4;
            int end = p + size;
            if (size < 0 || end < p || end > raw.Length) return wrote;
            if (p + 6 > raw.Length) return wrote;
            p += 2;
            int np = BitConverter.ToInt32(raw, p);
            p += 4;
            if (np < 0 || np > 4000) return wrote;
            bool visual = cn.IndexOf("Visual", StringComparison.OrdinalIgnoreCase) >= 0;
            for (int pi = 0; pi < np; pi++)
            {
                if (p + 10 > raw.Length || p > end) return wrote;
                string pn = TableName(wf, raw, ref p);
                TableName(wf, raw, ref p);
                if (p + 6 > raw.Length) return wrote;
                p += 2;
                int sz = BitConverter.ToInt32(raw, p);
                p += 4;
                if (sz < 0 || p + sz > raw.Length) return wrote;
                if (visual && sz == 2 && (pn == "ResourceFilePath" || pn == "MeshFilePath"))
                {
                    raw[p] = (byte)empty;
                    raw[p + 1] = (byte)(empty >> 8);
                    wrote = true;
                }
                p += sz;
            }
            p = end;
            if (p + 4 > raw.Length || BitConverter.ToUInt32(raw, p) != 0xDEADC0DEu) return wrote;
            p += 4;
        }
        return wrote;
    }

    static string TableName(WorldFile wf, byte[] raw, ref int p)
    {
        if (p + 2 > raw.Length) return "";
        int id = raw[p] | (raw[p + 1] << 8);
        p += 2;
        if ((uint)id < (uint)wf.Table.Count) return wf.Table[id] ?? "";
        return "";
    }

    static string GameDataOf(string dest)
    {
        DirectoryInfo dir;
        try { dir = new DirectoryInfo(Path.GetDirectoryName(dest) ?? ""); }
        catch { return ""; }
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "_compiledPhysic.pak"))
                || Directory.Exists(Path.Combine(dir.FullName, "Projects_compiled")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return "";
    }

    static Dictionary<string, string> DonorByMesh(string path, byte[] data)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void AddMesh(string? mesh, string? guid)
        {
            string leaf = Path.GetFileName(mesh ?? "");
            string g = SceneIds.Norm(guid);
            if (leaf.Length == 0 || g.Length == 0 || map.ContainsKey(leaf)) return;
            map[leaf] = g;
        }
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".node")
        {
            var nf = NodeFile.Read(data);
            for (int i = 0; i < nf.MeshRefs.Count; i++) AddMesh(nf.MeshRefs[i].MeshFileName, nf.MeshRefs[i].Guid);
            for (int i = 0; i < nf.SptRefs.Count; i++) AddMesh(nf.SptRefs[i].SptFileName, nf.SptRefs[i].Guid);
        }
        else
        {
            var meshes = LrentdatExtractor.Extract(data);
            for (int i = 0; i < meshes.Count; i++)
            {
                var refs = meshes[i].MeshRefs;
                for (int r = 0; r < refs.Count; r++) AddMesh(refs[r], meshes[i].Guid);
            }
        }
        return map;
    }

    static bool TryDonor(Dictionary<string, string> donors, Dictionary<string, int> byGuid, string leaf, out int donor)
    {
        donor = -1;
        if (leaf.Length == 0 || !donors.TryGetValue(leaf, out string? guid) || guid == null) return false;
        return byGuid.TryGetValue(guid, out donor);
    }

    static string GameLeaf(string leaf, IEnumerable<string> roots)
    {
        string file = Path.GetFileName(leaf ?? "");
        if (file.EndsWith(".spt", StringComparison.OrdinalIgnoreCase)) return file;
        if (file.IndexOf("Landscape_Cell", StringComparison.OrdinalIgnoreCase) >= 0) return file;
        string stem = MeshStem(file);
        if (stem.EndsWith("_LOWPOLY", StringComparison.OrdinalIgnoreCase) && stem.Length > 8)
            stem = stem.Substring(0, stem.Length - 8);
        if (stem.Length < 3) return file;
        var names = MeshNames(roots);
        string xl = stem + ".xlmsh";
        string xc = stem + ".xcmsh";
        if (names.ContainsKey(xl)) return xl;
        if (names.ContainsKey(xc)) return xc;
        return file;
    }

    static Dictionary<string, byte> _meshNames = new(StringComparer.OrdinalIgnoreCase);
    static string _meshNameKey = "";

    static Dictionary<string, byte> MeshNames(IEnumerable<string> roots)
    {
        string sig = "";
        if (roots != null)
            foreach (var root in roots)
                sig += (root ?? "") + "|";
        if (_meshNameKey == sig) return _meshNames;
        var map = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var opt = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        if (roots != null)
        {
            foreach (var root in roots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                AddMeshNames(map, Path.Combine(root, "_compiledMesh"), opt, false);
                AddMeshNames(map, Path.Combine(root, "_compiledPhysic"), opt, true);
                string named = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (named.Equals("_compiledMesh", StringComparison.OrdinalIgnoreCase))
                    AddMeshNames(map, root, opt, false);
                if (named.Equals("_compiledPhysic", StringComparison.OrdinalIgnoreCase))
                    AddMeshNames(map, root, opt, true);
            }
        }
        _meshNameKey = sig;
        _meshNames = map;
        return map;
    }

    static void AddMeshNames(Dictionary<string, byte> map, string dir, EnumerationOptions opt, bool collision)
    {
        if (!Directory.Exists(dir)) return;
        string pattern = collision ? "*.xnvmsh" : "*.*";
        IEnumerable<string> files;
        try { files = Directory.EnumerateFiles(dir, pattern, opt); }
        catch { return; }
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            if (name.Length == 0) continue;
            if (collision)
            {
                if (!name.EndsWith("_COL.xnvmsh", StringComparison.OrdinalIgnoreCase)) continue;
            }
            else
            {
                string ext = Path.GetExtension(name).ToLowerInvariant();
                if (ext != ".xlmsh" && ext != ".xcmsh") continue;
            }
            map[name] = 1;
        }
    }

    static bool TryStemDonor(Dictionary<string, string> donors, string leaf, out string guid)
    {
        guid = "";
        string stem = MeshStem(leaf);
        if (stem.Length < 8) return false;
        string compiled = "";
        string any = "";
        foreach (var kv in donors)
        {
            if (!string.Equals(MeshStem(kv.Key), stem, StringComparison.OrdinalIgnoreCase)) continue;
            if (compiled.Length == 0 && kv.Key.EndsWith(".xlmsh", StringComparison.OrdinalIgnoreCase))
                compiled = kv.Value ?? "";
            if (any.Length == 0) any = kv.Value ?? "";
        }
        guid = compiled.Length > 0 ? compiled : any;
        return guid.Length == 32;
    }

    static string MeshStem(string? leaf)
    {
        string name = Path.GetFileNameWithoutExtension(leaf ?? "");
        for (int n = 0; n <= 3; n++)
        {
            string tag = "_LOD" + n;
            if (name.EndsWith(tag, StringComparison.OrdinalIgnoreCase))
                return name.Substring(0, name.Length - tag.Length);
        }
        return name;
    }

    static bool LinearChanged(float[] fileMatrix, float[]? world)
    {
        if (world == null || world.Length < 12 || fileMatrix == null || fileMatrix.Length < 12) return true;
        for (int i = 0; i < 12; i++)
            if (Math.Abs(fileMatrix[i] - world[i]) > 0.0001f) return true;
        return false;
    }

    public static bool HasLooseInsert(LoadedScene? scene)
    {
        if (scene == null) return false;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it == null || !it.Inserted || it.ViewportOnly || it.Water) continue;
            if (!IsSectorFile(it.SourceFile)) return true;
        }
        return false;
    }

    static string MeshLeaf(LoadedScene.Item it)
    {
        string leaf = Path.GetFileName(it.Mesh?.SourceName ?? "");
        if (!IsResourceLeaf(leaf))
        {
            string named = Path.GetFileName((it.Name ?? "").Replace('/', '\\'));
            if (IsResourceLeaf(named)) leaf = named;
        }
        if (!IsResourceLeaf(leaf))
        {
            string src = Path.GetFileName(it.SourceFile ?? "");
            if (IsResourceLeaf(src)) leaf = src;
        }
        return leaf ?? "";
    }

    static bool IsResourceLeaf(string? leaf)
    {
        string ext = Path.GetExtension(leaf ?? "").ToLowerInvariant();
        return ext == ".xcmsh" || ext == "._xcmsh" || ext == ".xlmsh" || ext == "._xlmsh" || ext == ".xnvmsh"
            || ext == ".spt" || ext == ".xact" || ext == "._xact" || ext == ".xmac" || ext == "._xmac" || ext == ".fxa";
    }

    static string DonorClass(WorldFile.Entity e, string ext)
    {
        ext = (ext ?? "").ToLowerInvariant();
        if (e.Classes == null) return "";
        for (int i = 0; i < e.Classes.Count; i++)
        {
            string cn = e.Classes[i] ?? "";
            if (ext == ".spt" && cn == "eCSpeedTree_PS") return cn;
            if (cn == "eCVisualMeshStatic_PS" || cn == "eCVisualMeshDynamic_PS" || cn == "eCVisualMeshBase_PS") return cn;
            if (cn.IndexOf("Visual", StringComparison.OrdinalIgnoreCase) >= 0 && cn.IndexOf("Animation", StringComparison.OrdinalIgnoreCase) >= 0) return cn;
        }
        return "";
    }

    /// <summary>Mesh-local box in file axes. Editor LocalMin is (x, z, y).</summary>
    static bool MeshLocalBox(LoadedScene.Item it, out float[] box)
    {
        box = Array.Empty<float>();
        Vector3 lo = it.LocalMin;
        Vector3 hi = it.LocalMax;
        if ((hi - lo).LengthSquared() < 1f && it.Mesh != null)
        {
            lo = it.Mesh.LocalMin;
            hi = it.Mesh.LocalMax;
        }
        if ((hi - lo).LengthSquared() < 1f) return false;
        float x0 = Math.Min(lo.X, hi.X), x1 = Math.Max(lo.X, hi.X);
        float y0 = Math.Min(lo.Z, hi.Z), y1 = Math.Max(lo.Z, hi.Z);
        float z0 = Math.Min(lo.Y, hi.Y), z1 = Math.Max(lo.Y, hi.Y);
        if (!float.IsFinite(x0) || !float.IsFinite(y0) || !float.IsFinite(z0)) return false;
        if (x1 - x0 > 4000000f || y1 - y0 > 4000000f || z1 - z0 > 4000000f) return false;
        box = new float[] { x0, y0, z0, x1, y1, z1 };
        return true;
    }

    static bool FileBox(LoadedScene.Item it, out float[] min, out float[] max)
    {
        min = Array.Empty<float>();
        max = Array.Empty<float>();
        Vector3 lo = it.LocalMin;
        Vector3 hi = it.LocalMax;
        if ((hi - lo).LengthSquared() < 1f && it.Mesh != null)
        {
            lo = it.Mesh.LocalMin;
            hi = it.Mesh.LocalMax;
        }
        if ((hi - lo).LengthSquared() < 1f) return false;
        float lx = float.MaxValue, ly = float.MaxValue, lz = float.MaxValue;
        float hx = float.MinValue, hy = float.MinValue, hz = float.MinValue;
        Matrix4x4 tr = it.Transform;
        for (int c = 0; c < 8; c++)
        {
            var p = Vector3.Transform(new Vector3((c & 1) == 0 ? lo.X : hi.X, (c & 2) == 0 ? lo.Y : hi.Y, (c & 4) == 0 ? lo.Z : hi.Z), tr);
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) return false;
            float fx = p.X, fy = p.Z, fz = p.Y;
            if (fx < lx) lx = fx;
            if (fy < ly) ly = fy;
            if (fz < lz) lz = fz;
            if (fx > hx) hx = fx;
            if (fy > hy) hy = fy;
            if (fz > hz) hz = fz;
        }
        if (!(hx > lx && hy > ly && hz > lz)) return false;
        if (hx - lx > 4000000f || hy - ly > 4000000f || hz - lz > 4000000f) return false;
        min = new float[] { lx, ly, lz };
        max = new float[] { hx, hy, hz };
        return true;
    }

    static bool SameFile(string? item, string source)
    {
        if (string.IsNullOrWhiteSpace(item)) return false;
        if (string.Equals(item, source, StringComparison.OrdinalIgnoreCase)) return true;
        return string.Equals(Path.GetFileName(item), Path.GetFileName(source), StringComparison.OrdinalIgnoreCase);
    }

    static byte[] GuidToBytes(string hex)
    {
        var b = new byte[16];
        for (int i = 0; i < 16; i++) b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        return b;
    }

    static string HexGuid(byte[]? guid)
    {
        if (guid == null || guid.Length < 16) return "";
        var sb = new System.Text.StringBuilder(32);
        for (int i = 0; i < 16; i++) sb.Append(guid[i].ToString("X2"));
        return sb.ToString();
    }

    static float[] FileMatrix(Matrix4x4 render)
    {
        float[] m = new float[16]
        {
            render.M11, render.M12, render.M13, render.M14,
            render.M21, render.M22, render.M23, render.M24,
            render.M31, render.M32, render.M33, render.M34,
            render.M41, render.M42, render.M43, render.M44
        };
        GenomeCoords.ShiftMatrix(m);
        return m;
    }

    static Dictionary<string, List<int>> LoadMatrixOffsets(string path, byte[] data)
    {
        var map = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        void AddOff(string guid, int off)
        {
            string key = SceneIds.Norm(guid);
            if (key.Length == 0 || off < 0) return;
            if (!map.TryGetValue(key, out var list))
                map[key] = list = new List<int>();
            if (!list.Contains(off)) list.Add(off);
        }
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".node")
        {
            var nf = NodeFile.Read(data);
            for (int i = 0; i < nf.EntityPoses.Count; i++)
                AddOff(nf.EntityPoses[i].Guid, nf.EntityPoses[i].MatrixOffset);
        }
        else
        {
            var meshes = LrentdatExtractor.Extract(data);
            for (int i = 0; i < meshes.Count; i++)
                AddOff(meshes[i].Guid, meshes[i].WorldMatrixOffset);
        }
        return map;
    }

    readonly struct BoxChain
    {
        public readonly int Self;
        public readonly int[] Parents;
        public BoxChain(int self, int[] parents) { Self = self; Parents = parents; }
    }

    // World matrix, then local matrix, then WorldTreeBoundary, LocalNodeBoundary, WorldNodeBoundary,
    // then two spheres (radius, center) at +200. The game frustum-tests the sphere. A box that
    // moved without its sphere hides the mesh once the camera leaves the old ball.
    const int TreeAt = 128;
    const int LocalAt = 152;
    const int NodeAt = 176;

    static Dictionary<string, BoxChain> ParentMatrices(byte[] data, string source)
    {
        var map = new Dictionary<string, BoxChain>(StringComparer.Ordinal);
        WorldFile wf;
        try { wf = WorldFile.Open(data, source); }
        catch { return map; }
        var parent = new int[wf.Ents.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = -1;
        for (int i = 0; i < wf.Links.Count; i++)
        {
            int[] l = wf.Links[i];
            if (l == null || l.Length < 2) continue;
            int p = l[0], c = l[1];
            if ((uint)c >= (uint)parent.Length || (uint)p >= (uint)parent.Length || p == c) continue;
            if (parent[c] < 0) parent[c] = p;
        }
        for (int i = 0; i < wf.Ents.Count; i++)
        {
            string g = HexGuid(wf.Ents[i].Guid);
            if (g.Length != 32 || map.ContainsKey(g)) continue;
            var chain = new List<int>();
            int guard = 0;
            for (int c = parent[i]; c >= 0 && guard < 64; guard++)
            {
                int m = wf.Ents[c].Span.Matrix;
                if (m > 0) chain.Add(m);
                int up = parent[c];
                if (up == c) break;
                c = up;
            }
            map[g] = new BoxChain(wf.Ents[i].Span.Matrix, chain.ToArray());
        }
        return map;
    }

    static bool WriteFileMatrix(byte[] data, int offset, Matrix4x4 render, out Vector3 bmin, out Vector3 bmax)
    {
        bmin = default;
        bmax = default;
        float[] neu = FileMatrix(render);
        if (offset < 0 || offset + 64 > data.Length) return false;
        float ox = BitConverter.ToSingle(data, offset + 48);
        float oy = BitConverter.ToSingle(data, offset + 52);
        float oz = BitConverter.ToSingle(data, offset + 56);
        bool turned = false;
        for (int i = 0; i < 12; i++)
        {
            if (MathF.Abs(BitConverter.ToSingle(data, offset + i * 4) - neu[i]) > 0.0001f) { turned = true; break; }
        }
        float nx = 0, ny = 0, nz = 0, nX = 0, nY = 0, nZ = 0, tx = 0, ty = 0, tz = 0, tX = 0, tY = 0, tZ = 0;
        bool haveOldNode = Read3(data, offset + NodeAt, out nx, out ny, out nz)
            && Read3(data, offset + NodeAt + 12, out nX, out nY, out nZ);
        bool haveOldTree = Read3(data, offset + TreeAt, out tx, out ty, out tz)
            && Read3(data, offset + TreeAt + 12, out tX, out tY, out tZ);
        bool leaf = haveOldNode && haveOldTree
            && MathF.Abs(tx - nx) <= 1f && MathF.Abs(ty - ny) <= 1f && MathF.Abs(tz - nz) <= 1f
            && MathF.Abs(tX - nX) <= 1f && MathF.Abs(tY - nY) <= 1f && MathF.Abs(tZ - nZ) <= 1f;
        for (int i = 0; i < 16; i++)
        {
            byte[] b = BitConverter.GetBytes(neu[i]);
            System.Buffer.BlockCopy(b, 0, data, offset + i * 4, 4);
        }
        float dx = neu[12] - ox, dy = neu[13] - oy, dz = neu[14] - oz;
        bool got = turned && TransformLocal(data, offset, neu, out bmin, out bmax);
        if (!got)
        {
            if (!haveOldNode || !Near(nx, ny, nz, ox, oy, oz) || !Near(nX, nY, nZ, ox, oy, oz)) return false;
            bmin = new Vector3(nx + dx, ny + dy, nz + dz);
            bmax = new Vector3(nX + dx, nY + dy, nZ + dz);
        }
        Write3(data, offset + NodeAt, bmin.X, bmin.Y, bmin.Z);
        Write3(data, offset + NodeAt + 12, bmax.X, bmax.Y, bmax.Z);
        if (!haveOldTree)
        {
            MoveSpheres(data, offset, dx, dy, dz, turned, bmin, bmax, bmin, bmax);
            return true;
        }
        if (leaf)
        {
            Write3(data, offset + TreeAt, bmin.X, bmin.Y, bmin.Z);
            Write3(data, offset + TreeAt + 12, bmax.X, bmax.Y, bmax.Z);
            MoveSpheres(data, offset, dx, dy, dz, turned, bmin, bmax, bmin, bmax);
            return true;
        }
        float ux = MathF.Min(tx, bmin.X), uy = MathF.Min(ty, bmin.Y), uz = MathF.Min(tz, bmin.Z);
        float uX = MathF.Max(tX, bmax.X), uY = MathF.Max(tY, bmax.Y), uZ = MathF.Max(tZ, bmax.Z);
        var tmin = new Vector3(ux, uy, uz);
        var tmax = new Vector3(uX, uY, uZ);
        Write3(data, offset + TreeAt, ux, uy, uz);
        Write3(data, offset + TreeAt + 12, uX, uY, uZ);
        MoveSpheres(data, offset, dx, dy, dz, turned, bmin, bmax, tmin, tmax);
        return true;
    }

    // Two spheres sit right after WorldNodeBoundary: radius, then center, twice.
    // The box follows the matrix, but the game frustum-tests the sphere. A center
    // left on the old spot hides the mesh once the camera leaves that old ball,
    // including from inside the house.
    const int SphereAt = 200;

    static void MoveSpheres(byte[] data, int offset, float dx, float dy, float dz, bool turned, Vector3 nodeMin, Vector3 nodeMax, Vector3 treeMin, Vector3 treeMax)
    {
        FitSphere(data, offset + SphereAt, dx, dy, dz, turned, nodeMin, nodeMax);
        FitSphere(data, offset + SphereAt + 16, dx, dy, dz, turned, treeMin, treeMax);
    }

    static void FitSphere(byte[] data, int at, float dx, float dy, float dz, bool turned, Vector3 min, Vector3 max)
    {
        if (at < 0 || at + 16 > data.Length) return;
        float r = BitConverter.ToSingle(data, at);
        float x = BitConverter.ToSingle(data, at + 4);
        float y = BitConverter.ToSingle(data, at + 8);
        float z = BitConverter.ToSingle(data, at + 12);
        if (!float.IsFinite(r) || r <= 1f || r > 4000000f) return;
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) return;
        if (MathF.Abs(x) > 2000000f || MathF.Abs(y) > 2000000f || MathF.Abs(z) > 2000000f) return;
        float nx, ny, nz, nr;
        if (!turned)
        {
            nx = x + dx;
            ny = y + dy;
            nz = z + dz;
            nr = r;
        }
        else
        {
            float ex = max.X - min.X, ey = max.Y - min.Y, ez = max.Z - min.Z;
            if (!(ex > 0f && ey > 0f && ez > 0f) || ex > 4000000f || ey > 4000000f || ez > 4000000f) return;
            nx = (min.X + max.X) * 0.5f;
            ny = (min.Y + max.Y) * 0.5f;
            nz = (min.Z + max.Z) * 0.5f;
            nr = 0.5f * MathF.Sqrt(ex * ex + ey * ey + ez * ez);
            if (!float.IsFinite(nr) || nr <= 1f) return;
        }
        if (MathF.Abs(nx - x) < 0.01f && MathF.Abs(ny - y) < 0.01f && MathF.Abs(nz - z) < 0.01f && MathF.Abs(nr - r) < 0.01f) return;
        System.Buffer.BlockCopy(BitConverter.GetBytes(nr), 0, data, at, 4);
        Write3(data, at + 4, nx, ny, nz);
    }

    // g3dit eCEntity.setToWorldMatrix stores the pose in the local matrix:
    // local = world * inverse(parent). On load the engine sets world = local * parent
    // and discards the world matrix that was written beside it. RootEntity is identity,
    // so an NPC's local translation is the position the game keeps.
    static bool WriteLocal(byte[] data, int offset, float[] world, bool hasParent, float[]? parent)
    {
        if (offset < 0 || offset + 128 > data.Length || world == null || world.Length < 16) return false;
        if (hasParent && parent == null) return false;
        float[] local = world;
        if (hasParent)
        {
            if (!Matrix4x4.Invert(AsMat(parent!), out var inv)) return false;
            local = FromMat(AsMat(world) * inv);
            if (!float.IsFinite(local[12]) || !float.IsFinite(local[13]) || !float.IsFinite(local[14])) return false;
            if (MathF.Abs(local[15] - 1f) > 0.05f) return false;
        }
        int at = offset + 64;
        bool diff = false;
        for (int i = 0; i < 16; i++)
        {
            if (MathF.Abs(BitConverter.ToSingle(data, at + i * 4) - local[i]) > 0.01f) { diff = true; break; }
        }
        if (!diff) return false;
        for (int i = 0; i < 16; i++)
            System.Buffer.BlockCopy(BitConverter.GetBytes(local[i]), 0, data, at + i * 4, 4);
        return true;
    }

    static float[]? Read16(byte[] data, int offset)
    {
        if (offset < 0 || offset + 64 > data.Length) return null;
        var a = new float[16];
        for (int i = 0; i < 16; i++)
        {
            float v = BitConverter.ToSingle(data, offset + i * 4);
            if (!float.IsFinite(v)) return null;
            a[i] = v;
        }
        if (MathF.Abs(a[15] - 1f) > 0.05f) return null;
        return a;
    }

    static Matrix4x4 AsMat(float[] a) => new Matrix4x4(
        a[0], a[1], a[2], a[3],
        a[4], a[5], a[6], a[7],
        a[8], a[9], a[10], a[11],
        a[12], a[13], a[14], a[15]);

    static float[] FromMat(Matrix4x4 m) => new float[]
    {
        m.M11, m.M12, m.M13, m.M14,
        m.M21, m.M22, m.M23, m.M24,
        m.M31, m.M32, m.M33, m.M34,
        m.M41, m.M42, m.M43, m.M44
    };

    // A mesh cloned from another building keeps the donor LocalNodeBoundary.
    // The game builds the cull box from that local frame and the matrix, so the
    // placed mesh vanishes even when WorldNodeBoundary already matches the mesh.
    static bool FitMeshLocal(byte[] data, int offset, LoadedScene.Item it)
    {
        if (it == null || !MeshLocalBox(it, out float[] box)) return false;
        if (offset < 0 || offset + LocalAt + 24 > data.Length) return false;
        if (!Read3(data, offset + LocalAt, out float x0, out float y0, out float z0)) return false;
        if (!Read3(data, offset + LocalAt + 12, out float x1, out float y1, out float z1)) return false;
        if (MathF.Abs(x0 - box[0]) <= 1f && MathF.Abs(y0 - box[1]) <= 1f && MathF.Abs(z0 - box[2]) <= 1f
            && MathF.Abs(x1 - box[3]) <= 1f && MathF.Abs(y1 - box[4]) <= 1f && MathF.Abs(z1 - box[5]) <= 1f)
            return false;
        Write3(data, offset + LocalAt, box[0], box[1], box[2]);
        Write3(data, offset + LocalAt + 12, box[3], box[4], box[5]);
        return true;
    }

    static bool RebuildFromLocal(byte[] data, int offset, float[] neu, out Vector3 bmin, out Vector3 bmax)
    {
        bmin = default;
        bmax = default;
        if (neu == null || neu.Length < 16) return false;
        if (!TransformLocal(data, offset, neu, out bmin, out bmax)) return false;
        bool leaf = Read3(data, offset + TreeAt, out float tx, out float ty, out float tz)
            && Read3(data, offset + TreeAt + 12, out float tX, out float tY, out float tZ)
            && Read3(data, offset + NodeAt, out float nx, out float ny, out float nz)
            && Read3(data, offset + NodeAt + 12, out float nX, out float nY, out float nZ)
            && MathF.Abs(tx - nx) <= 1f && MathF.Abs(ty - ny) <= 1f && MathF.Abs(tz - nz) <= 1f
            && MathF.Abs(tX - nX) <= 1f && MathF.Abs(tY - nY) <= 1f && MathF.Abs(tZ - nZ) <= 1f;
        Write3(data, offset + NodeAt, bmin.X, bmin.Y, bmin.Z);
        Write3(data, offset + NodeAt + 12, bmax.X, bmax.Y, bmax.Z);
        Vector3 treeMin = bmin, treeMax = bmax;
        if (leaf || !Read3(data, offset + TreeAt, out tx, out ty, out tz) || !Read3(data, offset + TreeAt + 12, out tX, out tY, out tZ))
        {
            Write3(data, offset + TreeAt, bmin.X, bmin.Y, bmin.Z);
            Write3(data, offset + TreeAt + 12, bmax.X, bmax.Y, bmax.Z);
        }
        else
        {
            treeMin = new Vector3(MathF.Min(tx, bmin.X), MathF.Min(ty, bmin.Y), MathF.Min(tz, bmin.Z));
            treeMax = new Vector3(MathF.Max(tX, bmax.X), MathF.Max(tY, bmax.Y), MathF.Max(tZ, bmax.Z));
            Write3(data, offset + TreeAt, treeMin.X, treeMin.Y, treeMin.Z);
            Write3(data, offset + TreeAt + 12, treeMax.X, treeMax.Y, treeMax.Z);
        }
        FitSphere(data, offset + SphereAt, 0f, 0f, 0f, true, bmin, bmax);
        FitSphere(data, offset + SphereAt + 16, 0f, 0f, 0f, true, treeMin, treeMax);
        return true;
    }

    static bool TransformLocal(byte[] data, int offset, float[] neu, out Vector3 min, out Vector3 max)
    {
        min = default;
        max = default;
        if (!Read3(data, offset + LocalAt, out float x0, out float y0, out float z0)) return false;
        if (!Read3(data, offset + LocalAt + 12, out float x1, out float y1, out float z1)) return false;
        float span = MathF.Max(MathF.Abs(x1 - x0), MathF.Max(MathF.Abs(y1 - y0), MathF.Abs(z1 - z0)));
        if (span < 1f || span > 200000f) return false;
        var m = new Matrix4x4(
            neu[0], neu[1], neu[2], neu[3],
            neu[4], neu[5], neu[6], neu[7],
            neu[8], neu[9], neu[10], neu[11],
            neu[12], neu[13], neu[14], neu[15]);
        float lx = float.MaxValue, ly = float.MaxValue, lz = float.MaxValue;
        float hx = float.MinValue, hy = float.MinValue, hz = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(new Vector3((i & 1) == 0 ? x0 : x1, (i & 2) == 0 ? y0 : y1, (i & 4) == 0 ? z0 : z1), m);
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) return false;
            if (p.X < lx) lx = p.X; if (p.Y < ly) ly = p.Y; if (p.Z < lz) lz = p.Z;
            if (p.X > hx) hx = p.X; if (p.Y > hy) hy = p.Y; if (p.Z > hz) hz = p.Z;
        }
        min = new Vector3(lx, ly, lz);
        max = new Vector3(hx, hy, hz);
        return true;
    }

    static void ExpandTree(byte[] data, int matrix, Vector3 min, Vector3 max)
    {
        int o = matrix + TreeAt;
        if (!Read3(data, o, out float x0, out float y0, out float z0)) return;
        if (!Read3(data, o + 12, out float x1, out float y1, out float z1)) return;
        float nx0 = MathF.Min(x0, min.X), ny0 = MathF.Min(y0, min.Y), nz0 = MathF.Min(z0, min.Z);
        float nx1 = MathF.Max(x1, max.X), ny1 = MathF.Max(y1, max.Y), nz1 = MathF.Max(z1, max.Z);
        if (nx0 == x0 && ny0 == y0 && nz0 == z0 && nx1 == x1 && ny1 == y1 && nz1 == z1) return;
        Write3(data, o, nx0, ny0, nz0);
        Write3(data, o + 12, nx1, ny1, nz1);
    }

    static bool Near(float x, float y, float z, float cx, float cy, float cz)
    {
        const float lim = 500000f;
        return MathF.Abs(x - cx) <= lim && MathF.Abs(y - cy) <= lim && MathF.Abs(z - cz) <= lim;
    }

    static bool Read3(byte[] d, int o, out float x, out float y, out float z)
    {
        x = y = z = 0;
        if (o < 0 || o + 12 > d.Length) return false;
        x = BitConverter.ToSingle(d, o);
        y = BitConverter.ToSingle(d, o + 4);
        z = BitConverter.ToSingle(d, o + 8);
        return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);
    }

    static void Write3(byte[] d, int o, float x, float y, float z)
    {
        System.Buffer.BlockCopy(BitConverter.GetBytes(x), 0, d, o, 4);
        System.Buffer.BlockCopy(BitConverter.GetBytes(y), 0, d, o + 4, 4);
        System.Buffer.BlockCopy(BitConverter.GetBytes(z), 0, d, o + 8, 4);
    }

    // The game frustum-tests the sibling .lrgeodat ContextBox. A mesh whose node box
    // leaves that 2010 box vanishes while the camera still looks at it. A static
    // sector keeps the box in the same-stem .lrgeodat. A dynamic layer keeps it in
    // the sibling *_SHyb.lrgeodat, which a .lrentdat save used to leave untouched.
    static void CoverContext(string source, string dest, byte[] nodeData, Action<string> log)
    {
        if (!TryNodeExtent(nodeData, source, out Vector3 bmin, out Vector3 bmax)) return;
        string? geoDest = ContextGeo(dest);
        string? geoSrc = ContextGeo(source);
        if (geoDest == null)
        {
            if (geoSrc == null)
            {
                log("Save sector: no ContextBox beside " + Path.GetFileName(dest));
                return;
            }
            string dir = Path.GetDirectoryName(dest) ?? "";
            geoDest = Path.Combine(dir, Path.GetFileName(geoSrc));
            File.Copy(geoSrc, geoDest);
        }
        byte[] geo = File.ReadAllBytes(geoDest);
        if (!TryContextBox(geo, out int at, out Vector3 cmin, out Vector3 cmax))
        {
            log("Save sector: ContextBox was not found in " + Path.GetFileName(geoDest));
            return;
        }
        var nmin = new Vector3(MathF.Min(cmin.X, bmin.X), MathF.Min(cmin.Y, bmin.Y), MathF.Min(cmin.Z, bmin.Z));
        var nmax = new Vector3(MathF.Max(cmax.X, bmax.X), MathF.Max(cmax.Y, bmax.Y), MathF.Max(cmax.Z, bmax.Z));
        bool firstSame = MathF.Abs(nmin.X - cmin.X) < 1f && MathF.Abs(nmin.Y - cmin.Y) < 1f && MathF.Abs(nmin.Z - cmin.Z) < 1f
            && MathF.Abs(nmax.X - cmax.X) < 1f && MathF.Abs(nmax.Y - cmax.Y) < 1f && MathF.Abs(nmax.Z - cmax.Z) < 1f;
        bool secondSame = true;
        if (SectorStamp.TryDoorCopies(geo, out _, out float[] second))
        {
            secondSame = MathF.Abs(second[0] - nmin.X) < 1f && MathF.Abs(second[1] - nmin.Y) < 1f && MathF.Abs(second[2] - nmin.Z) < 1f
                && MathF.Abs(second[3] - nmax.X) < 1f && MathF.Abs(second[4] - nmax.Y) < 1f && MathF.Abs(second[5] - nmax.Z) < 1f;
        }
        if (firstSame && secondSame) return;
        try
        {
            geo = SectorStamp.PatchDoor(geo, nmin.X, nmin.Y, nmin.Z, nmax.X, nmax.Y, nmax.Z);
        }
        catch (Exception ex)
        {
            log("Save sector: ContextBox was not rewritten. " + ex.Message);
            return;
        }
        File.WriteAllBytes(geoDest, geo);
        log("Save sector: ContextBox expanded to " + nmin.X.ToString("0") + "," + nmin.Y.ToString("0") + "," + nmin.Z.ToString("0")
            + " .. " + nmax.X.ToString("0") + "," + nmax.Y.ToString("0") + "," + nmax.Z.ToString("0") + ". Wrote " + geoDest);
    }

    static string? ContextGeo(string path)
    {
        string same = Path.ChangeExtension(path, ".lrgeodat");
        if (File.Exists(same)) return same;
        string? dir = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(dir)) return null;
        string shyb = Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + "_SHyb.lrgeodat");
        return File.Exists(shyb) ? shyb : null;
    }

    static bool TryNodeExtent(byte[] data, string source, out Vector3 min, out Vector3 max)
    {
        min = default;
        max = default;
        WorldFile wf;
        try { wf = WorldFile.Open(data, source); }
        catch { return false; }
        bool any = false;
        float lx = 0, ly = 0, lz = 0, hx = 0, hy = 0, hz = 0;
        for (int i = 0; i < wf.Ents.Count; i++)
        {
            var e = wf.Ents[i];
            if (!FiniteBox(e.NodeMin, e.NodeMax)) continue;
            if (!any)
            {
                lx = e.NodeMin[0]; ly = e.NodeMin[1]; lz = e.NodeMin[2];
                hx = e.NodeMax[0]; hy = e.NodeMax[1]; hz = e.NodeMax[2];
                any = true;
            }
            else
            {
                lx = MathF.Min(lx, e.NodeMin[0]); ly = MathF.Min(ly, e.NodeMin[1]); lz = MathF.Min(lz, e.NodeMin[2]);
                hx = MathF.Max(hx, e.NodeMax[0]); hy = MathF.Max(hy, e.NodeMax[1]); hz = MathF.Max(hz, e.NodeMax[2]);
            }
        }
        if (!any) return false;
        min = new Vector3(lx, ly, lz);
        max = new Vector3(hx, hy, hz);
        return true;
    }

    static bool FiniteBox(float[] a, float[] b)
    {
        if (a == null || b == null || a.Length < 3 || b.Length < 3) return false;
        const float lim = 2_000_000f;
        for (int i = 0; i < 3; i++)
        {
            if (!float.IsFinite(a[i]) || !float.IsFinite(b[i])) return false;
            if (MathF.Abs(a[i]) >= lim || MathF.Abs(b[i]) >= lim) return false;
            if (b[i] < a[i] || b[i] - a[i] > 4000000f) return false;
        }
        return true;
    }

    /// <summary>Six ContextBox floats of one .lrgeodat. East, altitude, north, centimeters.</summary>
    public static bool TryReadDoor(string path, out float minEast, out float minUp, out float minNorth, out float maxEast, out float maxUp, out float maxNorth)
    {
        minEast = minUp = minNorth = maxEast = maxUp = maxNorth = 0f;
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            byte[] data = File.ReadAllBytes(path);
            if (!FindContextBox(data, out _, out Vector3 min, out Vector3 max)) return false;
            if (max.X < min.X) (min.X, max.X) = (max.X, min.X);
            if (max.Y < min.Y) (min.Y, max.Y) = (max.Y, min.Y);
            if (max.Z < min.Z) (min.Z, max.Z) = (max.Z, min.Z);
            if (!float.IsFinite(min.X) || !float.IsFinite(min.Y) || !float.IsFinite(min.Z)) return false;
            if (!float.IsFinite(max.X) || !float.IsFinite(max.Y) || !float.IsFinite(max.Z)) return false;
            if (max.X <= min.X || max.Y <= min.Y || max.Z <= min.Z) return false;
            minEast = min.X; minUp = min.Y; minNorth = min.Z;
            maxEast = max.X; maxUp = max.Y; maxNorth = max.Z;
            return true;
        }
        catch { return false; }
    }

    /// <summary>Sector files of the open world that Save world rewrites. The game folder is left out.</summary>
    public static List<string> WorldSaveFiles(string worldDir, string projectDir)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(worldDir) || string.IsNullOrWhiteSpace(projectDir)) return list;
        if (SectorStamp.IsLibrary(worldDir) || SectorStamp.IsLibrary(projectDir)) return list;
        if (!Directory.Exists(worldDir) || !Inside(worldDir, projectDir)) return list;
        foreach (string path in Directory.EnumerateFiles(worldDir, "*.*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".node" && ext != ".lrent" && ext != ".lrentdat" && ext != ".lrgeodat"
                && ext != ".lrgeo" && ext != ".sec" && ext != ".secdat") continue;
            if (!Inside(path, projectDir) || SectorStamp.IsLibrary(path)) continue;
            list.Add(Path.GetFullPath(path));
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    /// <summary>Rewrites a sector stub in place. .lrent is not a node archive.</summary>
    public static bool RewriteBytes(string path, string projectDir, Action<string> log)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            if (SectorStamp.IsLibrary(path) || SectorStamp.IsLibrary(projectDir) || !Inside(path, projectDir))
            {
                log("Save world: " + Path.GetFileName(path) + " is outside the open project.");
                return false;
            }
            byte[] data = File.ReadAllBytes(path);
            File.WriteAllBytes(path, data);
            log("Save world: wrote " + path);
            return true;
        }
        catch (Exception ex)
        {
            log("Save world: " + Path.GetFileName(path) + " was not written. " + ex.Message);
            return false;
        }
    }

    /// <summary>Rewrites both ContextBox copies from the first finite box already in the file.</summary>
    public static bool SyncDoor(string path, Action<string> log)
    {
        try
        {
            if (!TryReadDoor(path, out float minE, out float minU, out float minN, out float maxE, out float maxU, out float maxN))
            {
                log("Save world: " + Path.GetFileName(path) + " has no finite ContextBox.");
                return true;
            }
            WriteDoor(path, minE, minU, minN, maxE, maxU, maxN);
            log("Save world: door " + path);
            return true;
        }
        catch (Exception ex)
        {
            log("Save world: door " + Path.GetFileName(path) + " was not written. " + ex.Message);
            return false;
        }
    }

    /// <summary>Writes the six ContextBox floats back into an existing .lrgeodat. The game folder is refused.</summary>
    public static void WriteDoor(string path, float minEast, float minUp, float minNorth, float maxEast, float maxUp, float maxNorth)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new InvalidOperationException("The sector bounds file is missing.");
        if (SectorStamp.IsLibrary(path))
            throw new InvalidOperationException("The game folder is not written.");
        float[] v = { minEast, minUp, minNorth, maxEast, maxUp, maxNorth };
        for (int i = 0; i < v.Length; i++)
        {
            if (!float.IsFinite(v[i]) || MathF.Abs(v[i]) >= 2000000f)
                throw new InvalidOperationException("The door is too thin, too large, or outside the world.");
        }
        if (maxEast - minEast <= 1f || maxUp - minUp <= 1f || maxNorth - minNorth <= 1f)
            throw new InvalidOperationException("The door is too thin, too large, or outside the world.");
        byte[] data = File.ReadAllBytes(path);
        data = SectorStamp.PatchDoor(data, minEast, minUp, minNorth, maxEast, maxUp, maxNorth);
        File.WriteAllBytes(path, data);
    }

    static bool TryContextBox(byte[] data, out int at, out Vector3 min, out Vector3 max)
    {
        if (!FindContextBox(data, out at, out min, out max)) return false;
        return FiniteBox(new[] { min.X, min.Y, min.Z }, new[] { max.X, max.Y, max.Z });
    }

    static bool FindContextBox(byte[] data, out int at, out Vector3 min, out Vector3 max)
    {
        at = -1;
        min = default;
        max = default;
        try
        {
            if (data.Length < 40 || System.Text.Encoding.ASCII.GetString(data, 0, 8) != "GENOMFLE") return false;
            int tableOff = BitConverter.ToInt32(data, 10);
            if (tableOff < 14 || tableOff > data.Length - 8) return false;
            var table = ReadGeoTable(data, tableOff);
            if (table == null) return false;
            int pos = 14;
            if (!GeoSkip(data, ref pos, 2) || data[pos++] == 0) return false;
            if (!GeoSkip(data, ref pos, 3) || !GeoString(data, table, ref pos)) return false;
            if (!GeoSkip(data, ref pos, 3) || !GeoU16(data, ref pos, out _)) return false;
            if (!GeoU16(data, ref pos, out int propSys)) return false;
            if (!GeoI32(data, ref pos, out int size)) return false;
            int sizeStart = pos;
            if (propSys < 81 && !GeoString(data, table, ref pos)) return false;
            if (propSys < 82) pos += 20;
            int end = sizeStart + size;
            if (end > tableOff) end = tableOff;
            if (end > data.Length) end = data.Length;
            if (!GeoU16(data, ref pos, out _) || !GeoI32(data, ref pos, out int count) || count < 0 || count > 64) return false;
            for (int i = 0; i < count; i++)
            {
                if (!GeoName(data, table, ref pos, out string name)) return false;
                if (!GeoName(data, table, ref pos, out string type)) return false;
                if (!GeoU16(data, ref pos, out _)) return false;
                if (!GeoI32(data, ref pos, out int psz) || psz < 0 || pos + psz > data.Length) return false;
                if (name == "ContextBox" && type == "bCBox" && psz >= 24)
                {
                    at = pos;
                    min = new Vector3(BitConverter.ToSingle(data, pos), BitConverter.ToSingle(data, pos + 4), BitConverter.ToSingle(data, pos + 8));
                    max = new Vector3(BitConverter.ToSingle(data, pos + 12), BitConverter.ToSingle(data, pos + 16), BitConverter.ToSingle(data, pos + 20));
                    return true;
                }
                pos += psz;
            }
        }
        catch { }
        return false;
    }

    static List<string>? ReadGeoTable(byte[] data, int tableOff)
    {
        int p = tableOff;
        if (p + 5 > data.Length || BitConverter.ToInt32(data, p) != unchecked((int)0xDEADBEEF)) return null;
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
            table.Add(System.Text.Encoding.Latin1.GetString(data, p, len));
            p += len;
        }
        return table;
    }

    static bool GeoSkip(byte[] data, ref int pos, int n) { if (n < 0 || pos + n > data.Length) return false; pos += n; return true; }
    static bool GeoU16(byte[] data, ref int pos, out int v)
    {
        v = 0;
        if (pos + 2 > data.Length) return false;
        v = data[pos] | (data[pos + 1] << 8);
        pos += 2;
        return true;
    }
    static bool GeoI32(byte[] data, ref int pos, out int v)
    {
        v = 0;
        if (pos + 4 > data.Length) return false;
        v = BitConverter.ToInt32(data, pos);
        pos += 4;
        return true;
    }
    static bool GeoString(byte[] data, List<string> table, ref int pos) => GeoName(data, table, ref pos, out _);
    static bool GeoName(byte[] data, List<string> table, ref int pos, out string s)
    {
        s = "";
        if (!GeoU16(data, ref pos, out int idx)) return false;
        if ((uint)idx < (uint)table.Count) s = table[idx];
        return true;
    }

    static string Describe(string path)
    {
        string name = Path.GetFileName(path);
        string ext = Path.GetExtension(name).ToLowerInvariant();
        string kind = ext == ".node" ? "node" : "lrent";
        var match = System.Text.RegularExpressions.Regex.Match(name, @"x(-?\d+)y(-?\d+)z(-?\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        string cell = match.Success ? " x=" + match.Groups[1].Value + " y=" + match.Groups[2].Value + " z=" + match.Groups[3].Value : "";
        return name + " [" + kind + cell + "]";
    }
}
