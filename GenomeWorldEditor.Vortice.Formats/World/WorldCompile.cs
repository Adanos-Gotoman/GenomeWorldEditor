using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace GenomeWorldEditor.Dx11.Formats.World
{
/// <summary>
/// Writes a partial decompile back into sector files.
/// Existing sector payloads stay. Grid mode writes one node file for the static meshes in a 300 m cell
/// and one dynamic file for the entities in that cell. Pack mode keeps each source document.
/// </summary>
public static class WorldCompile
{
    public const float CellCm = 30000f;

    static readonly HashSet<string> Story = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Milten", "Diego", "Gorn", "Lester",
        "Xardas", "Rhobar", "Zuben",
        "Nefarius", "Saturas", "Myxir", "Riordian", "Vatras", "Cronos"
    };

    public sealed class Report
    {
        public bool PackDoors;
        public bool DynamicsCopiedWhole;
        public int SectorsCreated;
        public int NodesWritten;
        public int DynamicFiles;
        public int StaticEntities;
        public int PlacedDynamics;
        public int KeptInSys;
        public int StoryKept;
        public int OutsideOrBusy;
        public string Dest = "";
        public string GamePath = "";
    }

    sealed class Shelf
    {
        public string Key = "";
        public string Folder = "";
        public string Stem = "";
        public string SecdatPath = "";
        public bool BrandNew;
        public bool IsSys;
        public bool HasLrent;
        public bool HasBox;
        public bool HasUp;
        public float MinEast, MinUp, MinNorth, MaxEast, MaxUp, MaxNorth;
        public readonly List<string> Nodes = new List<string>();
        public string DynStem = "";
        public int Extra;
    }

    sealed class StaticPart
    {
        public string File = "";
        public List<int> Ids = new List<int>();
    }

    sealed class DoorHit
    {
        public Shelf Shelf;
        public float MinEast, MinUp, MinNorth, MaxEast, MaxUp, MaxNorth;
        public bool HasUp;
        public double Area;
    }

    public static Report Run(string projectDir, string destDir, bool packDoors, Action<string> log, Action<int, int, string> progress, CancellationToken cancel)
    {
        if (log == null) log = _ => { };
        if (progress == null) progress = (_, _, _) => { };
        if (string.IsNullOrWhiteSpace(projectDir) || !Directory.Exists(projectDir))
            throw new DirectoryNotFoundException("Open a partial decompile first.");
        if (SectorStamp.IsLibrary(projectDir))
            throw new InvalidOperationException("Build World does not write into the game folder.");
        string manifestPath = Path.Combine(projectDir, "decompile.txt");
        if (!File.Exists(manifestPath))
            throw new InvalidOperationException("Open a partial decompile first. Build World compiles that project and does not load the world.");

        var man = ReadManifest(manifestPath);
        string mode = Value(man, "mode");
        if (!mode.Equals("partial", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Build World compiles a partial decompile, where the existing sectors were kept.");
        string world = Value(man, "world");
        string sourceWorld = Value(man, "sourceWorld");
        if (world.Length == 0 || sourceWorld.Length == 0 || !Directory.Exists(sourceWorld))
            throw new DirectoryNotFoundException("The decompile does not name a source world that is still on disk.");
        string sourceProject = Path.GetFullPath(projectDir);
        string gamePath = Prepare(sourceProject, destDir, world, sourceWorld, log);
        projectDir = Path.GetFullPath(destDir);
        string worldDir = Path.Combine(projectDir, world);
        if (!Directory.Exists(worldDir))
            throw new DirectoryNotFoundException("The compiled project has no world folder.");
        if (SectorStamp.IsLibrary(worldDir))
            throw new InvalidOperationException("Build World does not write into the game folder.");

        string dynSource = LargestDynamic(sourceWorld);
        string sysStem = Path.GetFileNameWithoutExtension(dynSource);
        string relDir = Path.GetRelativePath(sourceWorld, Path.GetDirectoryName(dynSource) ?? sourceWorld);
        string sysFolder = Path.GetFullPath(Path.Combine(worldDir, relDir));
        Own(projectDir, sysFolder);
        string sysSec = Path.Combine(sysFolder, sysStem + ".secdat");
        if (!File.Exists(sysSec))
            throw new FileNotFoundException("The shared dynamic sector list is missing.", sysSec);

        var report = new Report { PackDoors = packDoors, Dest = projectDir, GamePath = gamePath };
        var shelves = new Dictionary<string, Shelf>(StringComparer.OrdinalIgnoreCase);
        var doors = new List<DoorHit>();
        if (packDoors)
        {
            LoadDoors(worldDir, shelves, doors, log);
            log("Existing doors: " + doors.Count + ".");
            log("Story NPCs stay in SysDyn: Milten, Diego, Gorn, Lester, Xardas, Rhobar, Zuben, Nefarius, Saturas, Myxir, Riordian, Vatras, Cronos.");
        }

        var sys = new Shelf { Key = "sys", Folder = sysFolder, Stem = sysStem, SecdatPath = sysSec, IsSys = true };
        shelves["sys"] = sys;

        List<string> statics = StaticSources(sourceWorld);
        int steps = statics.Count + 1;
        log((packDoors ? "Pack into existing doors. " : "Cut statics into 300 m sectors. ") + statics.Count + " static files.");
        if (!packDoors)
            log("Static meshes in one 300 m cell are written into one node.");
        progress(0, steps, "");
        var staticBuckets = packDoors ? null : new Dictionary<string, List<StaticPart>>(StringComparer.OrdinalIgnoreCase);

        for (int f = 0; f < statics.Count; f++)
        {
            cancel.ThrowIfCancellationRequested();
            string file = statics[f];
            progress(f + 1, steps, Path.GetFileName(file));
            try
            {
                WorldFile wf = WorldFile.Open(File.ReadAllBytes(file), file);
                if (wf.Ents.Count == 0) continue;
                if (packDoors)
                {
                    var groups = Group(wf, true, doors, shelves, false, report);
                    WriteGroups(projectDir, worldDir, wf, groups, shelves, false, report, log);
                }
                else
                {
                    FileCell(file, out float fileX, out float fileZ);
                    string fileKey = CellKey(fileX, fileZ);
                    var groups = GridStaticGroups(wf, fileKey);
                    int fileCovered = Covered(groups, wf.Ents.Count);
                    if (fileCovered != wf.Ents.Count)
                        throw new InvalidOperationException("Static compile grouped " + fileCovered + " of " + wf.Ents.Count + " entities in " + Path.GetFileName(file) + ".");
                    foreach (KeyValuePair<string, List<int>> kv in groups)
                    {
                        if (!staticBuckets.TryGetValue(kv.Key, out List<StaticPart> parts))
                        {
                            parts = new List<StaticPart>();
                            staticBuckets[kv.Key] = parts;
                        }
                        parts.Add(new StaticPart { File = file, Ids = kv.Value });
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (InvalidOperationException) { throw; }
            catch (InvalidDataException) { throw; }
            catch (Exception ex)
            {
                log("Compile skip: " + Path.GetFileName(file) + " (" + ex.Message + ")");
            }
            if (f % 40 == 0) log("Compile static " + (f + 1) + "/" + statics.Count);
        }
        if (!packDoors)
        {
            log("Writing " + staticBuckets.Count + " static node files.");
            var keys = new List<string>(staticBuckets.Keys);
            keys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                WriteMergedStatic(projectDir, worldDir, keys[i], staticBuckets[keys[i]], shelves, report);
            }
        }

        cancel.ThrowIfCancellationRequested();
        progress(steps, steps, Path.GetFileName(dynSource));
        log("Reading the shared dynamic file.");
        WorldFile dyn = WorldFile.Open(File.ReadAllBytes(dynSource), dynSource);
        if (!packDoors)
        {
            string oldDyn = Path.Combine(sysFolder, sysStem + ".lrentdat");
            Own(projectDir, oldDyn);
            TryDelete(oldDyn);
            log("Compiling dynamics into the 300 m sector that contains each one.");
        }
        var dynGroups = packDoors
            ? Group(dyn, true, doors, shelves, true, report)
            : GridDynamicGroups(dyn, report);
        WriteGroups(projectDir, worldDir, dyn, dynGroups, shelves, true, report, log);
        int covered = Covered(dynGroups, dyn.Ents.Count);
        if (covered != dyn.Ents.Count)
            throw new InvalidOperationException("Dynamic compile grouped " + covered + " of " + dyn.Ents.Count + " entities.");
        if (!packDoors)
        {
            if (!File.Exists(Path.Combine(sysFolder, sysStem + ".lrentdat")))
                DropLrent(sysSec, sysStem);
            log("Dynamics compiled: " + report.PlacedDynamics + " in 300 m sectors, " + report.KeptInSys + " story entities in a new SysDyn file.");
        }

        Finish(shelves, sys, report, log);
        DateTime packed = DateTime.Now;
        WriteMarker(projectDir, report, packed);
        StampPacked(projectDir, packed);
        log("Pack time: " + packed.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        log("Compile done: " + report.SectorsCreated + " new sectors, " + report.NodesWritten + " node files.");
        return report;
    }

    static void WriteMergedStatic(string projectDir, string worldDir, string key, List<StaticPart> parts, Dictionary<string, Shelf> shelves, Report report)
    {
        if (parts == null || parts.Count == 0 || string.IsNullOrEmpty(key)) return;
        WorldFile shell = null;
        int written = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            StaticPart part = parts[i];
            WorldFile wf = WorldFile.Open(File.ReadAllBytes(part.File), part.File);
            if (shell == null) shell = WorldFile.NewNodeShell(wf);
            int n = shell.TakeNodeEntities(wf, part.Ids);
            if (n < 0)
                throw new InvalidDataException("Could not join static meshes from " + Path.GetFileName(part.File) + ".");
            written += n;
        }
        if (shell == null || written <= 0) return;
        shell.SealSingleRoot();
        Shelf shelf = Resolve(projectDir, worldDir, shelves, key, report);
        if (shelf.IsSys)
            throw new InvalidOperationException("Static geometry is not written into SysDyn.");
        if (shelf.Nodes.Count > 0)
            throw new InvalidOperationException("A 300 m cell already has a node file: " + shelf.Stem);
        string path = Path.Combine(shelf.Folder, shelf.Stem + ".node");
        Own(projectDir, path);
        File.WriteAllBytes(path, shell.Bytes());
        shelf.Nodes.Add(shelf.Stem);
        report.NodesWritten++;
        report.StaticEntities += written;
    }

    static Dictionary<string, List<int>> GridStaticGroups(WorldFile wf, string fileKey)
    {
        int n = wf.Ents.Count;
        int[] parent = Parents(wf);
        var own = new string[n];
        for (int i = 0; i < n; i++)
        {
            Pos(wf, i, out float x, out _, out float z);
            if (!float.IsFinite(x) || !float.IsFinite(z) || Math.Abs(x) >= 2000000f || Math.Abs(z) >= 2000000f)
            {
                if (fileKey.Length > 0) own[i] = fileKey;
                continue;
            }
            if (Math.Abs(x) > 1f || Math.Abs(z) > 1f) own[i] = CellKey(x, z);
        }
        var kids = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            int p = parent[i];
            if (p < 0 || p >= n || p == i) continue;
            if (kids[p] == null) kids[p] = new List<int>();
            kids[p].Add(i);
        }
        var groups = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < n; i++)
            if (own[i] != null) AddGroup(groups, own[i], i);
        var dest = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < n; i++)
        {
            if (own[i] != null) continue;
            dest.Clear();
            CollectCells(i, kids, own, dest, 0);
            if (dest.Count == 0)
            {
                if (fileKey.Length > 0) AddGroup(groups, fileKey, i);
            }
            else foreach (string cell in dest) AddGroup(groups, cell, i);
        }
        return groups;
    }

    static Dictionary<string, List<int>> GridDynamicGroups(WorldFile wf, Report report)
    {
        int n = wf.Ents.Count;
        int[] parent = Parents(wf);
        var own = new string[n];
        for (int i = 0; i < n; i++)
        {
            if (StoryOf(wf, parent, i))
            {
                own[i] = "sys";
                report.StoryKept++;
                continue;
            }
            Pos(wf, i, out float x, out _, out float z);
            if (!float.IsFinite(x) || !float.IsFinite(z) || Math.Abs(x) >= 2000000f || Math.Abs(z) >= 2000000f)
            {
                own[i] = "sys";
                continue;
            }
            if (Math.Abs(x) > 1f || Math.Abs(z) > 1f) own[i] = CellKey(x, z);
        }
        var kids = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            int p = parent[i];
            if (p < 0 || p >= n || p == i) continue;
            if (kids[p] == null) kids[p] = new List<int>();
            kids[p].Add(i);
        }
        var groups = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < n; i++)
            if (own[i] != null) AddGroup(groups, own[i], i);
        var dest = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < n; i++)
        {
            if (own[i] != null) continue;
            dest.Clear();
            CollectCells(i, kids, own, dest, 0);
            if (dest.Count == 0) AddGroup(groups, "sys", i);
            else foreach (string key in dest) AddGroup(groups, key, i);
        }
        return groups;
    }

    static void AddGroup(Dictionary<string, List<int>> groups, string key, int id)
    {
        if (!groups.TryGetValue(key, out List<int> ids))
        {
            ids = new List<int>();
            groups[key] = ids;
        }
        ids.Add(id);
    }

    static void CollectCells(int i, List<int>[] kids, string[] own, HashSet<string> dest, int depth)
    {
        if (depth > 16) return;
        if (own[i] != null) dest.Add(own[i]);
        List<int> ch = kids[i];
        if (ch == null) return;
        for (int c = 0; c < ch.Count; c++) CollectCells(ch[c], kids, own, dest, depth + 1);
    }

    static int Covered(Dictionary<string, List<int>> groups, int count)
    {
        var seen = new bool[count];
        int n = 0;
        foreach (List<int> ids in groups.Values)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                if (id < 0 || id >= count || seen[id]) continue;
                seen[id] = true;
                n++;
            }
        }
        return n;
    }

    static Dictionary<string, List<int>> Group(WorldFile wf, bool packDoors, List<DoorHit> doors, Dictionary<string, Shelf> shelves, bool dynamicFile, Report report)
    {
        int[] parent = Parents(wf);
        float fileX = 0f, fileZ = 0f;
        bool named = !dynamicFile && FileCell(wf.Path, out fileX, out fileZ);
        string fileKey = named ? CellKey(fileX, fileZ) : "";
        float[] sx = null, sy = null, sz = null;
        if (packDoors || fileKey.Length == 0)
            ChainSpot(wf, parent, out sx, out sy, out sz);
        var groups = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < wf.Ents.Count; i++)
        {
            string key;
            if (dynamicFile && StoryOf(wf, parent, i))
            {
                key = "sys";
                report.StoryKept++;
            }
            else if (!packDoors)
            {
                if (fileKey.Length > 0) key = fileKey;
                else key = CellKey(sx[i], sz[i]);
            }
            else
            {
                Shelf hit = Pick(doors, sx[i], sy[i], sz[i], dynamicFile);
                if (hit != null) key = hit.Key;
                else if (dynamicFile)
                {
                    key = "sys";
                    report.OutsideOrBusy++;
                }
                else key = CellKey(sx[i], sz[i]);
            }
            if (!groups.TryGetValue(key, out List<int> ids))
            {
                ids = new List<int>();
                groups[key] = ids;
            }
            ids.Add(i);
        }
        return groups;
    }

    static void WriteGroups(string projectDir, string worldDir, WorldFile wf, Dictionary<string, List<int>> groups, Dictionary<string, Shelf> shelves, bool dynamicFile, Report report, Action<string> log)
    {
        var keys = new List<string>(groups.Keys);
        keys.Sort(StringComparer.Ordinal);
        foreach (string key in keys)
        {
            List<int> ids = groups[key];
            if (ids.Count == 0) continue;
            Shelf shelf = Resolve(projectDir, worldDir, shelves, key, report);
            if (dynamicFile) WriteDynamic(projectDir, wf, shelf, ids, report, log);
            else WriteNode(projectDir, wf, shelf, ids, report);
        }
    }

    static Shelf Resolve(string projectDir, string worldDir, Dictionary<string, Shelf> shelves, string key, Report report)
    {
        if (shelves.TryGetValue(key, out Shelf have)) return have;
        if (!ParseCell(key, out int ix, out int iz))
            throw new InvalidOperationException("Unknown compile bucket " + key + ".");
        int cx = ix * 30000 + 15000;
        int cz = iz * 30000 + 15000;
        string stem = "C300_x" + cx.ToString(CultureInfo.InvariantCulture) + "_z" + cz.ToString(CultureInfo.InvariantCulture);
        string parent = Path.Combine(worldDir, "Compile_300");
        Own(projectDir, parent);
        Directory.CreateDirectory(parent);
        float minE = ix * CellCm;
        float minN = iz * CellCm;
        string folder = SectorStamp.Create(parent, stem, worldDir, minE, -8000f, minN, minE + CellCm, 120000f, minN + CellCm);
        Own(projectDir, folder);
        var shelf = new Shelf
        {
            Key = key,
            Folder = folder,
            Stem = stem,
            SecdatPath = Path.Combine(folder, stem + ".secdat"),
            BrandNew = true,
            HasBox = true,
            HasUp = true,
            MinEast = minE,
            MaxEast = minE + CellCm,
            MinNorth = minN,
            MaxNorth = minN + CellCm,
            MinUp = -8000f,
            MaxUp = 120000f
        };
        shelves[key] = shelf;
        report.SectorsCreated++;
        return shelf;
    }

    static void WriteNode(string projectDir, WorldFile wf, Shelf shelf, List<int> ids, Report report)
    {
        if (shelf.IsSys) throw new InvalidOperationException("Static geometry is not written into SysDyn.");
        string stem = shelf.BrandNew && shelf.Nodes.Count == 0
            ? shelf.Stem
            : shelf.Stem + (shelf.BrandNew ? "_" : "_S") + (++shelf.Extra).ToString(CultureInfo.InvariantCulture);
        string path = Path.Combine(shelf.Folder, stem + ".node");
        Own(projectDir, path);
        if (!(shelf.BrandNew && shelf.Nodes.Count == 0))
        {
            Fit(shelf);
            SectorStamp.WriteGeometryLayer(shelf.Folder, stem, shelf.MinEast, shelf.MinUp, shelf.MinNorth, shelf.MaxEast, shelf.MaxUp, shelf.MaxNorth);
        }
        int n = WritePiece(wf, ids, path, true);
        if (n <= 0) return;
        shelf.Nodes.Add(stem);
        report.NodesWritten++;
        report.StaticEntities += n;
    }

    static void WriteDynamic(string projectDir, WorldFile wf, Shelf shelf, List<int> ids, Report report, Action<string> log)
    {
        if (shelf.IsSys)
        {
            string path = Path.Combine(shelf.Folder, shelf.Stem + ".lrentdat");
            Own(projectDir, path);
            if (File.Exists(path))
                throw new InvalidOperationException("The shared dynamic file is already in the project.");
            int n = WritePiece(wf, ids, path, false);
            EnsureStub(projectDir, wf.Path, shelf.Folder, shelf.Stem);
            shelf.DynStem = shelf.Stem;
            report.DynamicFiles++;
            report.KeptInSys += n;
            log("SysDyn compiled " + n + " entities.");
            return;
        }
        if (shelf.HasLrent || shelf.DynStem.Length > 0)
            throw new InvalidOperationException("A sector cannot take a second dynamic file: " + shelf.Stem);
        string stem = shelf.Stem + "_Dyn";
        string path2 = Path.Combine(shelf.Folder, stem + ".lrentdat");
        Own(projectDir, path2);
        Fit(shelf);
        SectorStamp.WriteEntityStub(shelf.Folder, stem);
        SectorStamp.WriteGeometryLayer(shelf.Folder, stem, shelf.MinEast, shelf.MinUp, shelf.MinNorth, shelf.MaxEast, shelf.MaxUp, shelf.MaxNorth);
        int written = WritePiece(wf, ids, path2, false);
        if (written <= 0) return;
        shelf.DynStem = stem;
        report.DynamicFiles++;
        report.PlacedDynamics += written;
        log("Dynamic file " + stem + " +" + written);
    }

    static void EnsureStub(string projectDir, string sourceFile, string folder, string stem)
    {
        string dest = Path.Combine(folder, stem + ".lrent");
        Own(projectDir, dest);
        if (File.Exists(dest)) return;
        string src = Path.Combine(Path.GetDirectoryName(sourceFile) ?? "", stem + ".lrent");
        if (File.Exists(src)) File.Copy(src, dest, false);
        else SectorStamp.WriteEntityStub(folder, stem);
    }

    static void Finish(Dictionary<string, Shelf> shelves, Shelf sys, Report report, Action<string> log)
    {
        foreach (Shelf shelf in shelves.Values)
        {
            if (shelf.IsSys) continue;
            if (shelf.BrandNew)
            {
                if (shelf.Nodes.Count == 0 && shelf.DynStem.Length == 0) continue;
                var lrents = new List<string>();
                if (shelf.DynStem.Length > 0) lrents.Add(shelf.DynStem);
                SecDat.Write(shelf.SecdatPath, lrents, shelf.Nodes);
                if (!Listed(lrents, shelf.Stem))
                {
                    TryDelete(Path.Combine(shelf.Folder, shelf.Stem + ".lrentdat"));
                    TryDelete(Path.Combine(shelf.Folder, shelf.Stem + ".lrent"));
                }
                continue;
            }
            if (shelf.Nodes.Count == 0 && shelf.DynStem.Length == 0) continue;
            var addL = new List<string>();
            if (shelf.DynStem.Length > 0) addL.Add(shelf.DynStem);
            AppendNames(shelf.SecdatPath, addL, shelf.Nodes);
            log("Sector list " + shelf.Stem + " +" + shelf.Nodes.Count + " nodes" + (addL.Count == 0 ? "" : " +dynamic"));
        }
        if (report.DynamicsCopiedWhole) sys.DynStem = sys.Stem;
        if (sys.DynStem.Length > 0)
            AppendNames(sys.SecdatPath, new[] { sys.Stem }, new string[0]);
    }

    static void AppendNames(string secdat, IList<string> lrents, IList<string> nodes)
    {
        SecDat dat = SecDat.Read(File.ReadAllBytes(secdat));
        if (lrents != null)
        {
            foreach (string name in lrents)
            {
                if (name == null || name.Length == 0 || Listed(dat.LrentdatFiles, name)) continue;
                dat.LrentdatFiles.Add(name);
            }
        }
        if (nodes != null)
        {
            foreach (string name in nodes)
            {
                if (name == null || name.Length == 0 || Listed(dat.NodeFiles, name)) continue;
                dat.NodeFiles.Add(name);
            }
        }
        if (dat.LrentdatFiles.Count > 1)
            throw new InvalidOperationException("A sector cannot list two dynamic files.");
        SecDat.Write(secdat, dat.LrentdatFiles, dat.NodeFiles);
    }

    static bool Listed(List<string> names, string stem)
    {
        for (int i = 0; i < names.Count; i++)
            if (string.Equals(SecDat.Stem(names[i]), stem, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static int WritePiece(WorldFile wf, List<int> ids, string path, bool copyWhole)
    {
        var keep = new bool[wf.Ents.Count];
        int n = 0;
        for (int i = 0; i < ids.Count; i++)
        {
            int id = ids[i];
            if (id < 0 || id >= keep.Length || keep[id]) continue;
            keep[id] = true;
            n++;
        }
        if (n <= 0) return 0;
        byte[] bytes;
        if (copyWhole && n == wf.Ents.Count) bytes = wf.Src;
        else
        {
            for (int i = 0; i < wf.Ents.Count; i++) wf.Deleted[i] = !keep[i];
            bytes = wf.Bytes();
            for (int i = 0; i < wf.Ents.Count; i++) wf.Deleted[i] = false;
        }
        File.WriteAllBytes(path, bytes);
        return n;
    }

    static void LoadDoors(string worldDir, Dictionary<string, Shelf> shelves, List<DoorHit> doors, Action<string> log)
    {
        foreach (string file in Directory.EnumerateFiles(worldDir, "*.lrgeodat", SearchOption.AllDirectories))
        {
            if (file.IndexOf(Path.DirectorySeparatorChar + "Compile_300" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            SectorDoor box = SectorDoor.TryRead(file);
            if (box == null) continue;
            string dir = Path.GetDirectoryName(file) ?? "";
            string[] secs;
            try { secs = Directory.GetFiles(dir, "*.secdat"); }
            catch { continue; }
            if (secs.Length != 1) continue;
            string secdat = Path.GetFullPath(secs[0]);
            string key = "s:" + secdat;
            if (!shelves.TryGetValue(key, out Shelf shelf))
            {
                shelf = new Shelf
                {
                    Key = key,
                    Folder = dir,
                    Stem = Path.GetFileNameWithoutExtension(secdat),
                    SecdatPath = secdat,
                    HasLrent = ReadsLrent(secdat)
                };
                shelves[key] = shelf;
            }
            Expand(shelf, box);
            doors.Add(new DoorHit
            {
                Shelf = shelf,
                MinEast = box.MinEast,
                MinUp = box.MinUp,
                MinNorth = box.MinNorth,
                MaxEast = box.MaxEast,
                MaxUp = box.MaxUp,
                MaxNorth = box.MaxNorth,
                HasUp = box.HasUp,
                Area = box.Area
            });
        }
        log("Sector doors kept: " + doors.Count + ".");
    }

    static bool ReadsLrent(string secdat)
    {
        try
        {
            SecDat dat = SecDat.Read(File.ReadAllBytes(secdat));
            return dat.LrentdatFiles.Count > 0;
        }
        catch { return true; }
    }

    static void Expand(Shelf shelf, SectorDoor box)
    {
        if (!shelf.HasBox)
        {
            shelf.MinEast = box.MinEast;
            shelf.MaxEast = box.MaxEast;
            shelf.MinNorth = box.MinNorth;
            shelf.MaxNorth = box.MaxNorth;
            if (box.HasUp)
            {
                shelf.MinUp = box.MinUp;
                shelf.MaxUp = box.MaxUp;
                shelf.HasUp = true;
            }
            else
            {
                shelf.MinUp = -8000f;
                shelf.MaxUp = 120000f;
            }
            shelf.HasBox = true;
            return;
        }
        if (box.MinEast < shelf.MinEast) shelf.MinEast = box.MinEast;
        if (box.MaxEast > shelf.MaxEast) shelf.MaxEast = box.MaxEast;
        if (box.MinNorth < shelf.MinNorth) shelf.MinNorth = box.MinNorth;
        if (box.MaxNorth > shelf.MaxNorth) shelf.MaxNorth = box.MaxNorth;
        if (!box.HasUp) return;
        if (!shelf.HasUp)
        {
            shelf.MinUp = box.MinUp;
            shelf.MaxUp = box.MaxUp;
            shelf.HasUp = true;
            return;
        }
        if (box.MinUp < shelf.MinUp) shelf.MinUp = box.MinUp;
        if (box.MaxUp > shelf.MaxUp) shelf.MaxUp = box.MaxUp;
    }

    static void Fit(Shelf shelf)
    {
        if (shelf.MaxUp - shelf.MinUp < 2f)
        {
            shelf.MinUp = -8000f;
            shelf.MaxUp = 120000f;
        }
        if (shelf.MaxUp - shelf.MinUp > 400000f)
        {
            float mid = (shelf.MaxUp + shelf.MinUp) * 0.5f;
            shelf.MinUp = mid - 200000f;
            shelf.MaxUp = mid + 200000f;
        }
    }

    static Shelf Pick(List<DoorHit> doors, float x, float y, float z, bool needFree)
    {
        DoorHit best = null;
        for (int i = 0; i < doors.Count; i++)
        {
            DoorHit d = doors[i];
            if (x < d.MinEast || x > d.MaxEast || z < d.MinNorth || z > d.MaxNorth) continue;
            if (d.HasUp && (y < d.MinUp || y > d.MaxUp)) continue;
            if (needFree && d.Shelf.HasLrent) continue;
            if (best == null || d.Area < best.Area) best = d;
        }
        return best == null ? null : best.Shelf;
    }

    static int[] Parents(WorldFile wf)
    {
        int n = wf.Ents.Count;
        var parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = -1;
        foreach (int[] link in wf.Links)
        {
            if (link == null || link.Length < 2) continue;
            int a = link[0], b = link[1];
            if (a >= 0 && a < n && b >= 0 && b < n && a != b && parent[b] < 0) parent[b] = a;
        }
        return parent;
    }

    static int Root(int[] parent, int i)
    {
        int p = i;
        int guard = 0;
        while (p >= 0 && p < parent.Length && parent[p] >= 0 && guard++ < 64) p = parent[p];
        return p < 0 || p >= parent.Length ? i : p;
    }

    static bool StoryOf(WorldFile wf, int[] parent, int i)
    {
        int p = i;
        int guard = 0;
        while (p >= 0 && p < wf.Ents.Count && guard++ < 64)
        {
            string name = wf.Ents[p].Name ?? "";
            if (Story.Contains(name)) return true;
            if (parent[p] < 0) break;
            p = parent[p];
        }
        return false;
    }

    static bool FileCell(string path, out float x, out float z)
    {
        x = z = 0f;
        string leaf = Path.GetFileNameWithoutExtension(path ?? "");
        for (int i = 0; i < leaf.Length; i++)
        {
            if (leaf[i] != 'x' && leaf[i] != 'X') continue;
            if (!TakeNum(leaf, i + 1, out int yAt, out int xv)) continue;
            if (yAt >= leaf.Length || (leaf[yAt] != 'y' && leaf[yAt] != 'Y')) continue;
            if (!TakeNum(leaf, yAt + 1, out int zAt, out _)) continue;
            if (zAt >= leaf.Length || (leaf[zAt] != 'z' && leaf[zAt] != 'Z')) continue;
            if (!TakeNum(leaf, zAt + 1, out _, out int zv)) continue;
            x = xv;
            z = zv;
            return true;
        }
        return false;
    }

    static bool TakeNum(string text, int at, out int end, out int value)
    {
        end = at;
        value = 0;
        if (at >= text.Length) return false;
        int i = at;
        int sign = 1;
        if (text[i] == '-') { sign = -1; i++; }
        if (i >= text.Length || text[i] < '0' || text[i] > '9') return false;
        int n = 0;
        while (i < text.Length && text[i] >= '0' && text[i] <= '9')
        {
            n = n * 10 + (text[i] - '0');
            i++;
        }
        end = i;
        value = sign * n;
        return true;
    }

    static void ChainSpot(WorldFile wf, int[] parent, out float[] xs, out float[] ys, out float[] zs)
    {
        int n = wf.Ents.Count;
        xs = new float[n];
        ys = new float[n];
        zs = new float[n];
        var got = new bool[n];
        for (int i = 0; i < n; i++)
        {
            int root = Root(parent, i);
            if (root < 0 || root >= n || got[root]) continue;
            Pos(wf, i, out float x, out float y, out float z);
            if (Math.Abs(x) <= 1f && Math.Abs(z) <= 1f) continue;
            xs[root] = x;
            ys[root] = y;
            zs[root] = z;
            got[root] = true;
        }
        for (int i = 0; i < n; i++)
        {
            int root = Root(parent, i);
            if (root < 0 || root >= n || root == i || !got[root]) continue;
            xs[i] = xs[root];
            ys[i] = ys[root];
            zs[i] = zs[root];
        }
    }

    static void Pos(WorldFile wf, int i, out float x, out float y, out float z)
    {
        x = y = z = 0f;
        if (i < 0 || i >= wf.Ents.Count) return;
        float[] w = wf.Ents[i].World;
        if (w == null || w.Length < 15) return;
        if (!float.IsFinite(w[12]) || !float.IsFinite(w[13]) || !float.IsFinite(w[14])) return;
        x = w[12];
        y = w[13];
        z = w[14];
    }

    static string CellKey(float x, float z)
    {
        int ix = (int)Math.Floor(x / (double)CellCm);
        int iz = (int)Math.Floor(z / (double)CellCm);
        return "c:" + ix.ToString(CultureInfo.InvariantCulture) + ":" + iz.ToString(CultureInfo.InvariantCulture);
    }

    static bool ParseCell(string key, out int ix, out int iz)
    {
        ix = iz = 0;
        if (key == null || !key.StartsWith("c:", StringComparison.Ordinal)) return false;
        string[] p = key.Split(':');
        if (p.Length != 3) return false;
        return int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ix)
            && int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out iz);
    }

    static List<string> StaticSources(string worldDir)
    {
        var chosen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.EnumerateFiles(worldDir, "*_CStat.node", SearchOption.AllDirectories))
        {
            string leaf = Path.GetFileName(file);
            if (!chosen.TryGetValue(leaf, out string have))
            {
                chosen[leaf] = file;
                continue;
            }
            bool deeper = file.Length > have.Length;
            bool sameBigger = file.Length == have.Length && new FileInfo(file).Length > new FileInfo(have).Length;
            if (deeper || sameBigger) chosen[leaf] = file;
        }
        var list = new List<string>(chosen.Values);
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    static string LargestDynamic(string worldDir)
    {
        string best = null;
        long bestLen = -1;
        foreach (string file in Directory.EnumerateFiles(worldDir, "*.lrentdat", SearchOption.AllDirectories))
        {
            long n = new FileInfo(file).Length;
            if (n <= bestLen) continue;
            bestLen = n;
            best = file;
        }
        if (best == null || bestLen < 20L * 1024L * 1024L)
            throw new InvalidOperationException("The source world has no large dynamic file to compile.");
        return best;
    }

    static Dictionary<string, string> ReadManifest(string path)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in File.ReadAllLines(path))
        {
            int eq = raw.IndexOf('=');
            if (eq <= 0) continue;
            map[raw.Substring(0, eq).Trim()] = raw.Substring(eq + 1).Trim();
        }
        return map;
    }

    static string Value(Dictionary<string, string> map, string key)
    {
        return map.TryGetValue(key, out string v) && v != null ? v : "";
    }

    static string Prepare(string sourceProject, string destDir, string world, string sourceWorld, Action<string> log)
    {
        if (string.IsNullOrWhiteSpace(destDir))
            throw new InvalidOperationException("Choose a folder for the compiled project.");
        string dest = Path.GetFullPath(destDir.Trim());
        string source = Path.GetFullPath(sourceWorld);
        if (SectorStamp.IsLibrary(dest) || Inside(dest, @"D:\Data\Data") || Inside(dest, source) || Inside(source, dest))
            throw new InvalidOperationException("That folder is the game or the source data. Pick a new folder inside a Data directory.");
        if (Inside(dest, sourceProject) || Inside(sourceProject, dest))
            throw new InvalidOperationException("Choose a new folder. The partial decompile stays unchanged.");
        if (File.Exists(Path.Combine(dest, "compile.txt")))
            throw new InvalidOperationException("That folder is already compiled. Choose another folder.");
        if (Directory.Exists(dest))
        {
            foreach (string _ in Directory.EnumerateFileSystemEntries(dest))
                throw new InvalidOperationException("The compiled project folder must be empty.");
        }
        string gamePath = GamePath(dest, world);
        log("Copying the partial project into " + dest);
        Directory.CreateDirectory(dest);
        foreach (string pattern in new[] { "*.prj", "*.prjdat" })
        {
            foreach (string file in Directory.GetFiles(sourceProject, pattern))
                File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), false);
        }
        string srcWorld = Path.Combine(sourceProject, world);
        if (!Directory.Exists(srcWorld)) srcWorld = SectorStamp.WorldDirectory(sourceProject);
        if (string.IsNullOrEmpty(srcWorld) || !Directory.Exists(srcWorld))
            throw new DirectoryNotFoundException("The partial decompile has no world folder.");
        string dstWorld = Path.Combine(dest, world);
        CopyTree(srcWorld, dstWorld);
        WriteWrldat(Path.Combine(dstWorld, world + ".wrldat"), gamePath);
        StripGridLines(Path.Combine(dstWorld, world + ".wrldatasc"));
        log("Compiled project: " + dest);
        log("Game path: " + gamePath);
        return gamePath;
    }

    static string GamePath(string destDir, string world)
    {
        string full = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string marker = Path.DirectorySeparatorChar + "Data" + Path.DirectorySeparatorChar;
        int data = full.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (data < 0)
            throw new InvalidOperationException("Put the compiled project inside a Data folder, for example D:\\Data\\Projects_compiled.");
        string tail = full.Substring(data).Replace('\\', '/');
        if (!tail.StartsWith("/")) tail = "/" + tail;
        return tail + "/" + world + "/" + world + ".wrldatasc";
    }

    static void CopyTree(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (string file in Directory.GetFiles(src))
            File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), false);
        foreach (string dir in Directory.GetDirectories(src))
        {
            if (Path.GetFileName(dir).Equals("Compile_300", StringComparison.OrdinalIgnoreCase)) continue;
            CopyTree(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }
    }

    static void StripGridLines(string path)
    {
        if (!File.Exists(path)) return;
        string text = File.ReadAllText(path, Encoding.UTF8);
        string nl = text.Contains("\r\n") ? "\r\n" : "\n";
        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var keep = new List<string>(lines.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            int eq = line.IndexOf('=');
            string name = eq > 0 ? line.Substring(0, eq).Trim() : "";
            if (name.StartsWith("C300_", StringComparison.OrdinalIgnoreCase)) continue;
            keep.Add(lines[i]);
        }
        File.WriteAllText(path, string.Join(nl, keep), new UTF8Encoding(false));
    }

    static void WriteWrldat(string path, string virt)
    {
        byte[] text = Encoding.ASCII.GetBytes(virt ?? "");
        if (text.Length == 0 || text.Length > 65535)
            throw new InvalidOperationException("The game path does not fit in the world file.");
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

    static bool Inside(string path, string root)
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

    static void Own(string projectDir, string path)
    {
        string root = Path.GetFullPath(projectDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!full.Equals(root, StringComparison.OrdinalIgnoreCase)
            && !full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Build World only writes inside the compiled project folder.");
    }

    static void WriteMarker(string projectDir, Report report, DateTime packed)
    {
        var sb = new StringBuilder();
        sb.AppendLine("gwe-compile 1");
        sb.AppendLine("mode=" + (report.PackDoors ? "pack" : "grid300"));
        sb.AppendLine("packed=" + packed.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine("dest=" + report.Dest);
        sb.AppendLine("gamePath=" + report.GamePath);
        sb.AppendLine("sectors=" + report.SectorsCreated);
        sb.AppendLine("nodes=" + report.NodesWritten);
        sb.AppendLine("dynamicFiles=" + report.DynamicFiles);
        sb.AppendLine("staticEntities=" + report.StaticEntities);
        sb.AppendLine("placedDynamics=" + report.PlacedDynamics);
        sb.AppendLine("keptInSys=" + report.KeptInSys);
        sb.AppendLine("storyKept=" + report.StoryKept);
        File.WriteAllText(Path.Combine(projectDir, "compile.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    static void StampPacked(string dest, DateTime packed)
    {
        foreach (string file in Directory.EnumerateFiles(dest, "*", SearchOption.AllDirectories))
        {
            var info = new FileInfo(file);
            if (info.IsReadOnly) info.IsReadOnly = false;
            info.CreationTime = packed;
            info.LastWriteTime = packed;
        }
        foreach (string dir in Directory.EnumerateDirectories(dest, "*", SearchOption.AllDirectories))
        {
            var info = new DirectoryInfo(dir);
            info.CreationTime = packed;
            info.LastWriteTime = packed;
        }
        var root = new DirectoryInfo(dest);
        root.CreationTime = packed;
        root.LastWriteTime = packed;
    }

    static void DropLrent(string secdat, string stem)
    {
        if (!File.Exists(secdat)) return;
        SecDat dat = SecDat.Read(File.ReadAllBytes(secdat));
        int before = dat.LrentdatFiles.Count;
        dat.LrentdatFiles.RemoveAll(name => string.Equals(SecDat.Stem(name), stem, StringComparison.OrdinalIgnoreCase));
        if (dat.LrentdatFiles.Count == before) return;
        SecDat.Write(secdat, dat.LrentdatFiles, dat.NodeFiles);
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }
}
}
