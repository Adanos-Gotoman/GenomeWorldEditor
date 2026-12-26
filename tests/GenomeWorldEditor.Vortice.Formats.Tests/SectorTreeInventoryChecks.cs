using System.Text;
using GenomeWorldEditor.Dx11.Formats.World;

internal static class SectorTreeInventoryChecks
{
    internal static void Run()
    {
        string temp = Path.Combine(Path.GetTempPath(), "gwe-sector-tree-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string project = Path.Combine(temp, "Projects.prj");
            WriteWrapped(project, new[] { "gCProject", "ActiveWorld", "bCString", "World" }, w =>
            {
                w.Write((ushort)1); w.Write((byte)1); w.Write((ushort)1); w.Write((byte)1);
                w.Write((ushort)0); w.Write((ushort)1); w.Write((byte)0);
                w.Write((ushort)0x53); w.Write((ushort)0x53);
                w.Write((uint)20); // version/count + one 12-byte property + tail
                w.Write((ushort)0x1E); w.Write((uint)1);
                w.Write((ushort)1); w.Write((ushort)2); w.Write((ushort)0x1E);
                w.Write((uint)2); w.Write((ushort)3); w.Write((ushort)1);
            });
            WriteWrapped(Path.ChangeExtension(project, ".prjdat"), new[] { "World", "Other" }, w =>
            {
                w.Write((ushort)1); w.Write((uint)2); w.Write((ushort)0); w.Write((ushort)1);
            });
            string world = Path.Combine(temp, "World");
            Directory.CreateDirectory(world);
            File.WriteAllText(Path.Combine(world, "World.wrldatasc"),
                "[Sector.List]\nRegistered=true\nDisabled=false\nMissing=true\nAmbiguous=true\nDuplicate=true\nDuplicate=false\n");
            string registered = Directory.CreateDirectory(Path.Combine(world, "Region", "Registered")).FullName;
            string manifest = Path.Combine(registered, "Registered.secdat");
            SecDat.Write(manifest, new[] { "Npc", "../invalid", "Repeated", "Repeated" }, new[] { "Scenery" });
            File.WriteAllBytes(Path.Combine(registered, "Registered.sec"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(registered, "Npc.lrentdat"), new byte[] { 2 });
            File.WriteAllBytes(Path.Combine(registered, "Scenery.node"), new byte[] { 3 });
            File.WriteAllBytes(Path.Combine(registered, "Scenery.lrgeodat"), new byte[] { 4 });
            File.WriteAllBytes(Path.Combine(registered, "Unregistered.lrentdat"), new byte[] { 5 });
            // A same-named header elsewhere must not resolve the missing exact sibling.
            File.WriteAllBytes(Path.Combine(world, "Npc.lrent"), new byte[] { 6 });
            foreach (string name in new[] { "Disabled", "UnregisteredSector", "Duplicate" })
            {
                string dir = Directory.CreateDirectory(Path.Combine(world, name)).FullName;
                SecDat.Write(Path.Combine(dir, name + ".secdat"), Array.Empty<string>(), Array.Empty<string>());
            }
            foreach (string sub in new[] { "A", "B" })
            {
                string dir = Directory.CreateDirectory(Path.Combine(world, sub)).FullName;
                SecDat.Write(Path.Combine(dir, "Ambiguous.secdat"), Array.Empty<string>(), Array.Empty<string>());
            }

            var before = File.ReadAllBytes(manifest);
            var chain = ProjectChain.Open(project);
            Require(chain.ActiveWorld == "World" && chain.Worlds.SequenceEqual(new[] { "World", "Other" }),
                "PRJ/PRJDAT world links");
            var inventory = SectorTreeInventory.Build(chain);
            Require(inventory.Sectors.Count == 6 && !inventory.Sectors.Any(s => s.Name == "UnregisteredSector"),
                "only WRLDATASC registrations");
            var sector = inventory.Sectors.Single(s => s.Name == "Registered");
            var artifacts = sector.Artifacts;
            Require(sector.Enabled && sector.Manifest == manifest && sector.Note.Length == 0,
                "sector identity from exact registered SECDAT");
            Require(artifacts.Any(a => a.Extension == ".sec" && a.Status == SectorTreeInventory.Resolution.Resolved),
                "SEC is a header");
            Require(artifacts.Any(a => a.Extension == ".lrentdat" && a.Stem == "Npc" &&
                a.Status == SectorTreeInventory.Resolution.Resolved), "dynamic payload");
            Require(artifacts.Any(a => a.Extension == ".lrent" && a.Stem == "Npc" &&
                a.Status == SectorTreeInventory.Resolution.Missing), "missing sibling, no world fallback");
            Require(artifacts.Any(a => a.Extension == ".node" && a.Stem == "Scenery" &&
                a.Status == SectorTreeInventory.Resolution.Resolved), "same-stem spatial payload");
            Require(artifacts.Any(a => a.Extension == ".lrgeodat" && a.Stem == "Scenery" &&
                a.Status == SectorTreeInventory.Resolution.Resolved), "geometry bounds retained");
            Require(artifacts.All(a => a.Extension != ".secdat" && a.Stem != "Unregistered"), "no manifest or loose file row");
            Require(artifacts.Where(a => a.Stem == "../invalid").All(a =>
                a.Path.Length == 0 && a.Status == SectorTreeInventory.Resolution.Invalid), "traversal rejected");
            Require(artifacts.Where(a => a.Stem == "Repeated").All(a =>
                a.Status == SectorTreeInventory.Resolution.Ambiguous), "duplicate layer registrations rejected");
            Require(!inventory.Sectors.Single(s => s.Name == "Disabled").Enabled, "disabled sector retained");
            Require(inventory.Sectors.Single(s => s.Name == "Missing").Note.Length != 0, "missing SECDAT reported");
            Require(inventory.Sectors.Single(s => s.Name == "Ambiguous").Note.Contains("ambiguous"), "ambiguous manifest reported");
            Require(inventory.Sectors.Where(s => s.Name == "Duplicate").All(s =>
                s.Note.Contains("ambiguous") && s.Artifacts.Count == 0), "duplicate sector names rejected");
            Require(File.ReadAllBytes(manifest).SequenceEqual(before), "inventory never rewrites original files");

            // Folder groups are ordinary directories, even before a sector is
            // registered inside one. Creation must leave the original links alone.
            string list = Path.Combine(world, "World.wrldatasc");
            byte[] listBytes = File.ReadAllBytes(list);
            byte[] projectBytes = File.ReadAllBytes(project);
            string group = WorldFolderGroups.Create(world, world, "My Cities");
            string nested = WorldFolderGroups.Create(world, group, "My City");
            var groups = WorldFolderGroups.Enumerate(world).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Require(Directory.Exists(group) && Directory.Exists(nested)
                && groups.Contains(group) && groups.Contains(nested), "empty and nested folders are discoverable");
            Require(!Directory.EnumerateFileSystemEntries(nested).Any(), "folder creation writes no metadata");
            Require(SectorTreeInventory.Build(ProjectChain.Open(project)).Sectors.Count == 6,
                "group creation does not register a sector");
            Require(File.ReadAllBytes(manifest).SequenceEqual(before)
                && File.ReadAllBytes(list).SequenceEqual(listBytes)
                && File.ReadAllBytes(project).SequenceEqual(projectBytes), "original link bytes unchanged");
            RejectFolder(() => WorldFolderGroups.Create(world, world, "My Cities"), "duplicate folder");
            RejectFolder(() => WorldFolderGroups.Create(world, world, "../Escape"), "path traversal");
            RejectFolder(() => WorldFolderGroups.Create(world, temp, "Outside"), "outside the world");
            RejectFolder(() => WorldFolderGroups.Create(world, registered, "Nested"), "inside a sector");
            RejectFolder(() => WorldFolderGroups.Create(world, world, "CON"), "reserved Windows device");

        }
        finally { Directory.Delete(temp, true); }
        Console.WriteLine("Sector Tree inventory tests passed.");
    }

    private static void RejectFolder(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Sector Tree: expected rejection of " + message);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Sector Tree: " + message);
    }

    private static void WriteWrapped(string path, string[] strings, Action<BinaryWriter> body)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.Latin1, true)) body(writer);
        using var output = new BinaryWriter(File.Create(path), Encoding.Latin1);
        output.Write(Encoding.ASCII.GetBytes("GENOMFLE"));
        output.Write((ushort)1);
        output.Write((uint)(14 + buffer.Length));
        output.Write(buffer.ToArray());
        output.Write(0xDEADBEEFu);
        output.Write((byte)1);
        output.Write((uint)strings.Length);
        foreach (string value in strings)
        {
            byte[] data = Encoding.Latin1.GetBytes(value);
            output.Write((ushort)data.Length);
            output.Write(data);
        }
    }
}
