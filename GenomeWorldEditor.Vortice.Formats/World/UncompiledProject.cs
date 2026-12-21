using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace GenomeWorldEditor.Dx11.Formats.World
{
/// <summary>
/// Reads every .node and .lrentdat of one world into a folder the game does not use.
/// Each entity keeps its link parent, or the sector folder when it is a root, and its property sets.
/// The picture list stays one shelf so those sector files are not loaded a second time.
/// Source files are not moved or deleted.
/// </summary>
public static class UncompiledProject
{
    public sealed class Result
    {
        public string World = "";
        public string ManifestPath = "";
        public string ProjectPath = "";
        public int Files;
        public int Entities;
        public int Pictures;
        public int Skipped;
        public long BlobBytes;
        public string Mode = "full";
        public int Dissolved;
        public int Catalog;
        public int WithParent;
    }

    public static Result Write(string prjPath, string destDir, Action<string> log, Action<int, int, string> progress = null, CancellationToken cancel = default, bool partial = false)
    {
        if (log == null) log = _ => { };
        if (progress == null) progress = (_, _, _) => { };
        ProjectChain chain = ProjectChain.Open(prjPath);
        string worldDir = chain.WorldDirectory;
        if (!Directory.Exists(worldDir)) throw new DirectoryNotFoundException(worldDir);
        RefuseDestination(destDir, worldDir, Path.GetDirectoryName(prjPath));
        Directory.CreateDirectory(destDir);

        var chosen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string ext in new[] { "*.node", "*.lrentdat" })
        {
            foreach (string file in Directory.EnumerateFiles(worldDir, ext, SearchOption.AllDirectories))
            {
                string leaf = Path.GetFileName(file);
                if (!chosen.TryGetValue(leaf, out string have))
                {
                    chosen[leaf] = file;
                    continue;
                }
                bool deeper = file.Length > have.Length;
                bool sameDepthBigger = file.Length == have.Length && new FileInfo(file).Length > new FileInfo(have).Length;
                if (deeper || sameDepthBigger) chosen[leaf] = file;
            }
        }

        var files = new List<string>(chosen.Values);
        files.Sort(StringComparer.OrdinalIgnoreCase);
        HashSet<string> dissolve = partial ? DissolveSet(files, log) : null;
        var extract = new List<string>();
        if (dissolve == null) extract.AddRange(files);
        else
        {
            foreach (string file in files)
            {
                if (dissolve.Contains(Path.GetFileNameWithoutExtension(file))) extract.Add(file);
            }
        }
        string binPath = Path.Combine(destDir, "entities.bin");
        string tsvPath = Path.Combine(destDir, "entities.tsv");
        string manPath = Path.Combine(destDir, "decompile.txt");
        var result = new Result { World = chain.ActiveWorld, ManifestPath = manPath };
        var utf8 = new UTF8Encoding(false);
        var extractSet = new HashSet<string>(extract, StringComparer.OrdinalIgnoreCase);
        try
        {
            using var bin = new FileStream(binPath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var bw = new BinaryWriter(bin, utf8, leaveOpen: true);
            using var tsv = new StreamWriter(tsvPath, false, utf8);
            using var catalog = new EntityCatalog.Writer(destDir);
            bw.Write(Encoding.ASCII.GetBytes("GWEU"));
            bw.Write(2);
            bw.Write(0);
            tsv.WriteLine("guid\tname\tparent\tparentName\tsector\tx\ty\tz\tmesh\tactor\ttree\tclasses\ttakenFrom");
            var emptyParent = new byte[16];
            progress(0, files.Count, "");
            for (int f = 0; f < files.Count; f++)
            {
                cancel.ThrowIfCancellationRequested();
                string file = files[f];
                string rel = Path.GetRelativePath(worldDir, file);
                bool intoBlob = extractSet.Contains(file);
                try
                {
                    int pics = 0;
                    int parents = 0;
                    int n = WriteFile(file, rel, bw, tsv, emptyParent, catalog, intoBlob, ref pics, ref parents);
                    result.Files++;
                    result.Catalog += n;
                    result.WithParent += parents;
                    if (intoBlob)
                    {
                        result.Entities += n;
                        result.Pictures += pics;
                    }
                    if (n > 0 && (f % 40 == 0 || new FileInfo(file).Length > 20L * 1024L * 1024L))
                        log("Decompile: " + (f + 1) + "/" + files.Count + " " + rel + " +" + n + "  catalog " + result.Catalog);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    result.Skipped++;
                    log("Decompile skip: " + rel + " (" + ex.Message + ")");
                }
                progress(f + 1, files.Count, rel);
            }
            long countAt = 8;
            bin.Position = countAt;
            bw.Write(result.Entities);
            bin.Flush();
            result.BlobBytes = bin.Length;
        }
        catch
        {
            TryDelete(binPath);
            TryDelete(tsvPath);
            TryDelete(Path.Combine(destDir, EntityCatalog.EntName));
            TryDelete(Path.Combine(destDir, EntityCatalog.IndexName));
            throw;
        }

        string projectFile;
        try
        {
            projectFile = WriteProjectDoor(prjPath, destDir, chain.ActiveWorld, worldDir);
            if (partial)
            {
                string dstWorld = Path.Combine(destDir, chain.ActiveWorld);
                CopyKept(worldDir, dstWorld, dissolve, log, progress, extract.Count, cancel);
                int dropped = RewriteSecdats(dstWorld, dissolve, log);
                log("Decompile partial: updated " + dropped + " secdat files, dissolved " + dissolve.Count + " stems.");
            }
        }
        catch
        {
            TryDelete(binPath);
            TryDelete(tsvPath);
            TryDelete(Path.Combine(destDir, EntityCatalog.EntName));
            TryDelete(Path.Combine(destDir, EntityCatalog.IndexName));
            throw;
        }
        result.ProjectPath = projectFile;
        result.Mode = partial ? "partial" : "full";
        result.Dissolved = dissolve == null ? 0 : dissolve.Count;
        var man = new StringBuilder();
        man.AppendLine("gwe-uncompiled 3");
        man.AppendLine("mode=" + result.Mode);
        man.AppendLine("world=" + chain.ActiveWorld);
        man.AppendLine("sourcePrj=" + prjPath);
        man.AppendLine("sourceWorld=" + worldDir);
        man.AppendLine("owner=recorded");
        man.AppendLine("parent=link inside the file, or the sector folder when the entity is a root");
        man.AppendLine("classes=property sets on eCEntity, in file order");
        if (partial) man.AppendLine("dissolved=" + result.Dissolved);
        man.AppendLine("project=" + projectFile);
        man.AppendLine("files=" + result.Files);
        man.AppendLine("entities=" + result.Entities);
        man.AppendLine("catalog=" + result.Catalog);
        man.AppendLine("withParent=" + result.WithParent);
        man.AppendLine("pictures=" + result.Pictures);
        man.AppendLine("skipped=" + result.Skipped);
        man.AppendLine("blob=entities.bin");
        man.AppendLine("blobVersion=2");
        man.AppendLine("index=entities.tsv");
        man.AppendLine("entityIndex=entities.idx");
        man.AppendLine("properties=entities.ent");
        man.AppendLine("createEntity=later");
        File.WriteAllText(manPath, man.ToString(), utf8);
        log("Decompile project: " + projectFile);
        log("Decompile done: " + result.Catalog + " entities, " + result.WithParent + " with a parent, " + result.Pictures + " with a picture, from " + result.Files + " files, skipped " + result.Skipped);
        return result;
    }

    static string WriteProjectDoor(string prjPath, string destDir, string world, string worldDir)
    {
        string prjName = Path.GetFileName(prjPath);
        if (string.IsNullOrEmpty(prjName)) throw new InvalidOperationException("prj name");
        string destPrj = Path.Combine(destDir, prjName);
        File.Copy(prjPath, destPrj, true);
        string prjDir = Path.GetDirectoryName(prjPath) ?? "";
        string stem = Path.GetFileNameWithoutExtension(prjPath);
        string prjdat = Path.Combine(prjDir, stem + ".prjdat");
        if (File.Exists(prjdat)) File.Copy(prjdat, Path.Combine(destDir, stem + ".prjdat"), true);
        string dstWorld = Path.Combine(destDir, world);
        Directory.CreateDirectory(dstWorld);
        string wrl = Path.Combine(worldDir, world + ".wrl");
        if (File.Exists(wrl)) File.Copy(wrl, Path.Combine(dstWorld, world + ".wrl"), true);
        WriteWrldat(Path.Combine(dstWorld, world + ".wrldat"), VirtualSectorList(destDir, world));
        File.WriteAllText(
            Path.Combine(dstWorld, world + ".wrldatasc"),
            "[Common]\r\nSaveGameName\r\n;Insert here all available sectors\r\n[Sector.List]\r\n",
            new UTF8Encoding(false));
        return destPrj;
    }

    static string VirtualSectorList(string destDir, string world)
    {
        string full = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string marker = Path.DirectorySeparatorChar + "Data" + Path.DirectorySeparatorChar;
        int data = full.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        string tail = data >= 0 ? full.Substring(data).Replace('\\', '/') : "/" + new DirectoryInfo(full).Name;
        if (!tail.StartsWith("/")) tail = "/" + tail.TrimStart('/');
        return tail + "/" + world + "/" + world + ".wrldatasc";
    }

    static void WriteWrldat(string path, string virt)
    {
        byte[] text = Encoding.ASCII.GetBytes(virt);
        if (text.Length > 65535) throw new InvalidOperationException("sector list path is too long");
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("GENOMFLE"));
        bw.Write((ushort)1);
        bw.Write(0x12);
        bw.Write(0x24);
        bw.Write(unchecked((int)0xDEADBEEF));
        bw.Write((byte)1);
        bw.Write(1);
        bw.Write((ushort)text.Length);
        bw.Write(text);
        File.WriteAllBytes(path, ms.ToArray());
    }

    public static WorldIndex LoadPictures(string binPath, Action<string> log, Action<int, int> progress = null)
    {
        if (log == null) log = _ => { };
        if (progress == null) progress = (_, _) => { };
        var index = new WorldIndex();
        using var fs = new FileStream(binPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: true);
        byte[] magic = br.ReadBytes(4);
        if (magic.Length != 4 || magic[0] != (byte)'G' || magic[1] != (byte)'W' || magic[2] != (byte)'E' || magic[3] != (byte)'U')
            throw new InvalidDataException("entities.bin is not a decompiled world");
        int ver = br.ReadInt32();
        int count = br.ReadInt32();
        if (ver < 2) throw new InvalidDataException("This decompile has positions only. Decompile the world again with this build.");
        if (count < 0) throw new InvalidDataException("bad entity count");
        int pictures = 0;
        for (int i = 0; i < count; i++)
        {
            string name = ReadUtf8(br);
            string rel = ReadUtf8(br);
            byte[] guid = br.ReadBytes(16);
            br.ReadBytes(16);
            var w = new float[16];
            for (int k = 0; k < 16; k++) w[k] = br.ReadSingle();
            int classes = br.ReadUInt16();
            for (int c = 0; c < classes; c++) ReadUtf8(br);
            string mesh = ReadUtf8(br);
            string actor = ReadUtf8(br);
            string tree = ReadUtf8(br);
            int rawLen = br.ReadInt32();
            if (rawLen < 0) throw new InvalidDataException("bad raw length");
            if (rawLen > 0) br.ReadBytes(rawLen);
            string g = Hex(guid);
            string shelf = ShelfToken(rel);
            if (mesh.Length > 0) { index.Add(new WorldIndex.Inst(shelf, mesh, w, false, false, name, "", g)); pictures++; }
            if (actor.Length > 0) { index.Add(new WorldIndex.Inst(shelf, actor, w, true, false, name, "", g)); pictures++; }
            if (tree.Length > 0) { index.Add(new WorldIndex.Inst(shelf, tree, w, false, true, name, "", g)); pictures++; }
            if (i % 2000 == 0) progress(i + 1, count);
            if (i > 0 && i % 40000 == 0) log("Raw project: " + i + "/" + count + " pictures " + pictures);
        }
        progress(count, count);
        log("Raw project: " + count + " entities, " + index.Instances.Count + " pictures");
        return index;
    }

    static string ShelfToken(string rel)
    {
        string ext = Path.GetExtension(rel ?? "");
        if (ext.Equals(".lrentdat", StringComparison.OrdinalIgnoreCase) || ext.Equals(".lrent", StringComparison.OrdinalIgnoreCase))
            return "unassigned.lrentdat";
        return "unassigned.node";
    }

    static string ReadUtf8(BinaryReader br)
    {
        int n = br.ReadUInt16();
        if (n == 0) return "";
        byte[] b = br.ReadBytes(n);
        if (b.Length != n) throw new EndOfStreamException("entities.bin ended early");
        return Encoding.UTF8.GetString(b);
    }

    static int WriteFile(string file, string rel, BinaryWriter bw, StreamWriter tsv, byte[] emptyParent, EntityCatalog.Writer catalog, bool intoBlob, ref int pictures, ref int parents)
    {
        WorldFile wf = WorldFile.Open(File.ReadAllBytes(file), file);
        int n = wf.Ents.Count;
        if (n == 0) return 0;
        string sector = EntityCatalog.SectorOf(rel);
        var rawRel = Encoding.UTF8.GetBytes(rel);
        for (int i = 0; i < n; i++)
        {
            WorldFile.Entity e = wf.Ents[i];
            WorldFile.EntityBody body = wf.BodyOf(i);
            if (body.HasEntityParent) parents++;
            catalog.Add(body, rel, sector);
            WorldFile.Picture pic = wf.PictureOf(i);
            float[] w = e.World;
            float x = w != null && w.Length > 12 ? w[12] : 0f;
            float y = w != null && w.Length > 13 ? w[13] : 0f;
            float z = w != null && w.Length > 14 ? w[14] : 0f;
            string classList = ClassList(body);
            string parentHex = body.HasEntityParent ? Hex(body.ParentGuid) : "";
            string parentName = body.HasEntityParent ? body.ParentName : sector;
            tsv.Write(Hex(e.Guid));
            tsv.Write('\t');
            tsv.Write(Safe(e.Name));
            tsv.Write('\t');
            tsv.Write(parentHex);
            tsv.Write('\t');
            tsv.Write(Safe(parentName));
            tsv.Write('\t');
            tsv.Write(Safe(sector));
            tsv.Write('\t');
            tsv.Write(x.ToString("0.###", CultureInfo.InvariantCulture));
            tsv.Write('\t');
            tsv.Write(y.ToString("0.###", CultureInfo.InvariantCulture));
            tsv.Write('\t');
            tsv.Write(z.ToString("0.###", CultureInfo.InvariantCulture));
            tsv.Write('\t');
            tsv.Write(Safe(pic.Mesh));
            tsv.Write('\t');
            tsv.Write(Safe(pic.Actor));
            tsv.Write('\t');
            tsv.Write(Safe(pic.Tree));
            tsv.Write('\t');
            tsv.Write(Safe(classList));
            tsv.Write('\t');
            tsv.WriteLine(Safe(rel));
            if (!intoBlob) continue;
            if (pic.Any) pictures++;
            byte[] parent = body.HasEntityParent ? body.ParentGuid : emptyParent;
            WriteUtf8(bw, e.Name ?? "");
            WriteBytes(bw, rawRel);
            bw.Write(e.Guid ?? emptyParent);
            bw.Write(parent ?? emptyParent);
            for (int k = 0; k < 16; k++) bw.Write(w != null && k < w.Length ? w[k] : 0f);
            var classes = e.Classes;
            bw.Write((ushort)(classes == null ? 0 : Math.Min(classes.Count, 65535)));
            if (classes != null)
            {
                int limit = Math.Min(classes.Count, 65535);
                for (int c = 0; c < limit; c++) WriteUtf8(bw, classes[c] ?? "");
            }
            WriteUtf8(bw, pic.Mesh);
            WriteUtf8(bw, pic.Actor);
            WriteUtf8(bw, pic.Tree);
            byte[] raw = i < wf.Raw.Count ? wf.Raw[i] : Array.Empty<byte>();
            bw.Write(raw.Length);
            if (raw.Length > 0) bw.Write(raw);
        }
        return n;
    }

    static string ClassList(WorldFile.EntityBody body)
    {
        if (body == null || body.Classes.Count == 0) return "";
        var sb = new StringBuilder();
        for (int i = 0; i < body.Classes.Count; i++)
        {
            if (i > 0) sb.Append(';');
            sb.Append(body.Classes[i].Name ?? "");
        }
        return sb.ToString();
    }

    static void WriteUtf8(BinaryWriter bw, string text)
    {
        byte[] b = Encoding.UTF8.GetBytes(text ?? "");
        if (b.Length > 65535) Array.Resize(ref b, 65535);
        bw.Write((ushort)b.Length);
        if (b.Length > 0) bw.Write(b);
    }

    static void WriteBytes(BinaryWriter bw, byte[] b)
    {
        if (b.Length > 65535) Array.Resize(ref b, 65535);
        bw.Write((ushort)b.Length);
        if (b.Length > 0) bw.Write(b);
    }

    static string Hex(byte[] g)
    {
        if (g == null || g.Length == 0) return "";
        var sb = new StringBuilder(g.Length * 2);
        for (int i = 0; i < g.Length; i++) sb.Append(g[i].ToString("X2"));
        return sb.ToString();
    }

    static string Safe(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }

    static HashSet<string> DissolveSet(List<string> files, Action<string> log)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string biggest = null;
        long biggestLen = -1;
        foreach (string file in files)
        {
            string leaf = Path.GetFileName(file);
            string ext = Path.GetExtension(leaf);
            if (ext.Equals(".node", StringComparison.OrdinalIgnoreCase)
                && leaf.IndexOf("_CStat", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                set.Add(Path.GetFileNameWithoutExtension(leaf));
                continue;
            }
            if (!ext.Equals(".lrentdat", StringComparison.OrdinalIgnoreCase)) continue;
            long len = new FileInfo(file).Length;
            if (len <= biggestLen) continue;
            biggestLen = len;
            biggest = file;
        }
        const long floor = 20L * 1024L * 1024L;
        if (biggest != null && biggestLen >= floor)
        {
            set.Add(Path.GetFileNameWithoutExtension(biggest));
            log("Decompile partial: large lrentdat " + Path.GetFileName(biggest) + " " + biggestLen + " bytes");
        }
        else log("Decompile partial: no lrentdat is 20 MB or larger.");
        return set;
    }

    static void CopyKept(string worldDir, string destWorld, HashSet<string> dissolve, Action<string> log, Action<int, int, string> progress, int done, CancellationToken cancel)
    {
        int copied = 0;
        int skipped = 0;
        log("Decompile partial: copying sector files.");
        foreach (string file in Directory.EnumerateFiles(worldDir, "*", SearchOption.AllDirectories))
        {
            cancel.ThrowIfCancellationRequested();
            string ext = Path.GetExtension(file);
            if (ext.Equals(".wrldat", StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                continue;
            }
            string stem = Path.GetFileNameWithoutExtension(file);
            if (dissolve.Contains(stem) && IsShelf(ext))
            {
                skipped++;
                continue;
            }
            string rel = Path.GetRelativePath(worldDir, file);
            string dest = Path.Combine(destWorld, rel);
            string parent = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            File.Copy(file, dest, true);
            copied++;
            if (copied % 200 == 0)
            {
                progress(done, Math.Max(1, done), "Copying sectors " + copied);
                log("Decompile partial: copied " + copied);
            }
        }
        progress(done, Math.Max(1, done), "Sector files copied");
        log("Decompile partial: copied " + copied + ", left out " + skipped);
    }

    static int RewriteSecdats(string destWorld, HashSet<string> stems, Action<string> log)
    {
        int dropped = 0;
        foreach (string secdat in Directory.EnumerateFiles(destWorld, "*.secdat", SearchOption.AllDirectories))
        {
            try
            {
                if (!SecDat.DropStems(secdat, stems)) continue;
                dropped++;
                log("Decompile partial: secdat updated " + Path.GetRelativePath(destWorld, secdat));
            }
            catch (Exception ex)
            {
                log("Decompile secdat: " + Path.GetRelativePath(destWorld, secdat) + " (" + ex.Message + ")");
            }
        }
        return dropped;
    }

    static bool IsShelf(string ext)
    {
        return ext.Equals(".node", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".lrgeo", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".lrgeodat", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".lrent", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".lrentdat", StringComparison.OrdinalIgnoreCase);
    }

    static void RefuseDestination(string destDir, string worldDir, string prjDir)
    {
        if (string.IsNullOrWhiteSpace(destDir)) throw new InvalidOperationException("Pick a folder for the decompiled world.");
        string dest = Path.GetFullPath(destDir);
        if (IsInside(dest, worldDir) || IsInside(dest, prjDir ?? "") || IsInside(dest, @"D:\Gothic 3") || IsInside(dest, @"D:\Data\Data"))
            throw new InvalidOperationException("That folder is the game or the source data. Pick an empty working folder outside both.");
    }

    static bool IsInside(string path, string root)
    {
        if (string.IsNullOrEmpty(root)) return false;
        try
        {
            path = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch { return false; }
        if (string.Equals(path, root, StringComparison.OrdinalIgnoreCase)) return true;
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
}
