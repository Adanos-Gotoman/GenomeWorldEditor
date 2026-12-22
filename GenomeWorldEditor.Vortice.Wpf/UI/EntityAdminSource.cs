using System.IO;
using GenomeWorldEditor.Dx11.Formats.World;
using Head = GenomeWorldEditor.Dx11.Formats.World.EntityCatalog.Head;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

// One source per open sector or project. An index is kept for file records
// because two entities with a missing GUID must still be independently inspectable.
internal sealed class EntityAdminSource
{
    internal sealed record Row(Head Head, WorldFile Owner, int Index, string Label)
    {
        public string Caption => Head.Guid.Length >= 8 ? Head.Guid[..8] + "  ·  " + File : File;
        public string File => Path.GetFileName(Head.Home);
        public bool Dynamic => Head.Home.EndsWith(".lrentdat", StringComparison.OrdinalIgnoreCase);
    }

    internal sealed record Property(string Set, string Name, string Type, string Value);
    internal sealed record Card(string[] Classes, Property[] Fields, float[]? Matrix);
    internal readonly List<Row> Rows = new();
    internal readonly string PathName;
    internal readonly List<string> Issues = new();

    internal sealed record Sector(ProjectChain.Sector Entry)
    {
        public string Label => (Entry.Enabled ? "" : "[off] ") + Entry.Name +
            (Entry.SecDatPath.Length == 0 ? "  (missing)" : $"  ({Entry.NodeCount} + {Entry.LrentCount})");
    }

    internal sealed class Project
    {
        public readonly string PathName;
        public readonly Sector[] Sectors;
        private readonly ILookup<string, string> _files;

        public Project(string path)
        {
            var chain = ProjectChain.Open(path);
            PathName = path;
            Sectors = chain.Sectors.Select(x => new Sector(x)).ToArray();
            _files = Directory.EnumerateFiles(chain.WorldDirectory, "*", SearchOption.AllDirectories)
                .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".node" or ".lrentdat" or ".secdat")
                .ToLookup(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
        }

        public string? Unique(string leaf)
        {
            var matches = _files[leaf].Take(2).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }
    }

    internal EntityAdminSource(string path, Project? project = null)
    {
        PathName = path;
        if (!path.EndsWith(".secdat", StringComparison.OrdinalIgnoreCase))
        {
            Add(path);
            return;
        }
        var dat = SecDat.Read(File.ReadAllBytes(path));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Include(string entry, string extension)
        {
            string leaf = SecDat.Stem(entry) + extension;
            string local = Path.Combine(Path.GetDirectoryName(path)!, leaf);
            string? file = File.Exists(local) ? local : project?.Unique(leaf);
            if (file == null) { Issues.Add("Missing or ambiguous file — " + leaf); return; }
            if (!seen.Add(file)) return;
            int start = Rows.Count;
            try { Add(file); }
            catch (Exception ex)
            {
                Rows.RemoveRange(start, Rows.Count - start);
                Issues.Add(leaf + " — " + ex.Message);
            }
        }
        foreach (var name in dat.NodeFiles) Include(name, ".node");
        foreach (var name in dat.LrentdatFiles) Include(name, ".lrentdat");
    }

    private void Add(string path)
    {
        var file = WorldFile.Open(File.ReadAllBytes(path), path);
        var parents = new Dictionary<int, int>();
        foreach (var link in file.Links)
            if (link.Length >= 2 && link[0] != link[1] && (uint)link[0] < (uint)file.Ents.Count)
                parents.TryAdd(link[1], link[0]);
        var counts = parents.Values.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        for (int i = 0; i < file.Ents.Count; i++)
        {
            var entity = file.Ents[i];
            var head = new Head
            {
                Guid = EntityCatalog.Hex(entity.Guid), Name = entity.Name ?? "",
                Home = path, Sector = Path.GetFileNameWithoutExtension(path),
                Classes = string.Join("; ", entity.Classes),
                HasCreator = entity.HasCreatorGuid,
                Creator = entity.HasCreatorGuid ? EntityCatalog.Hex(entity.CreatorGuid) : ""
            };
            if (parents.TryGetValue(i, out int index))
            {
                var parent = file.Ents[index];
                head.EntityParent = true;
                head.ParentName = parent.Name ?? "";
                head.ParentGuid = EntityCatalog.Hex(parent.Guid);
            }
            string label = head.Name;
            if (string.IsNullOrWhiteSpace(label))
            {
                var pic = file.PictureOf(i);
                label = Path.GetFileName(pic.Mesh.Length > 0 ? pic.Mesh : pic.Actor.Length > 0 ? pic.Actor : pic.Tree);
                if (string.IsNullOrEmpty(label))
                    label = counts.TryGetValue(i, out int n) ? $"Group ({n})" : head.Guid;
            }
            Rows.Add(new Row(head, file, i, label));
        }
    }

    internal Card Read(Row row)
    {
        var classes = row.Owner.BodyOf(row.Index).Classes;
        var fields = new List<Property>();
        foreach (var set in classes)
        {
            if (set.Fields.Count == 0) fields.Add(new Property(set.Name, "—", "", ""));
            foreach (var field in set.Fields)
                fields.Add(new Property(set.Name, field.Name, field.Type, DisplayValue(row, field)));
        }
        return new Card(classes.Select(c => c.Name).ToArray(), fields.ToArray(),
            row.Owner.Ents[row.Index].World);
    }

    // Decode only complete arrays for display. Keep the native field text for other layouts.
    private static string DisplayValue(Row row, WorldFile.Field field)
    {
        int stride = field.Type switch
        {
            "bTValArray<class bCPropertyID>" => 20,
            "bTObjArray<class bCString>" => 2,
            _ => 0
        };
        if (stride == 0 || field.DataSize < 5) return field.Text;
        var raw = row.Owner.Raw[row.Index];
        int p = field.DataOffset;
        if (p < 0 || p > raw.Length - field.DataSize || raw[p] != 1) return field.Text;
        int n = BitConverter.ToInt32(raw, p + 1);
        if (n < 0 || n * (long)stride != field.DataSize - 5) return field.Text;
        var values = new List<string>();
        p += 5;
        for (int i = 0; i < Math.Min(n, 128); i++, p += stride)
        {
            if (stride == 20) values.Add(Convert.ToHexString(raw, p, stride));
            else
            {
                int index = BitConverter.ToUInt16(raw, p);
                if (index >= row.Owner.Table.Count) return field.Text;
                values.Add(row.Owner.Table[index]);
            }
        }
        if (n > values.Count) values.Add("…");
        return $"[{n}] " + string.Join(", ", values);
    }

    internal static bool Has(string value, string term) => value.Contains(term, StringComparison.OrdinalIgnoreCase);

    internal List<Row> Filter(string term, int layer, CancellationToken token)
    {
        var matches = new List<Row>();
        foreach (var row in Rows)
        {
            token.ThrowIfCancellationRequested();
            if ((layer == 1 && row.Dynamic) || (layer == 2 && !row.Dynamic)) continue;
            var h = row.Head;
            if (term.Length == 0 || Has(row.Label, term) || Has(h.Guid, term) || Has(h.Home, term)
                || Has(h.Sector, term) || Has(h.ParentName, term) || Has(h.Classes, term)
                || Has(h.Creator, term)) matches.Add(row);
        }
        return matches;
    }
}
