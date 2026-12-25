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

    internal sealed record Property(string Set, string Name, string Type, string Value, string Raw = "");
    internal sealed record Card(string[] Classes, Property[] Fields, float[]? Matrix);
    internal readonly List<Row> Rows = new();
    internal readonly string PathName;
    internal readonly List<string> Issues = new();

    internal sealed record Sector(ProjectChain.Sector Entry)
    {
        public string Label => (Entry.Enabled ? "" : "[off] ") + Entry.Name +
            (Entry.SecDatPath.Length == 0
                ? $"  ({(string.IsNullOrWhiteSpace(Entry.Note) ? "missing" : Entry.Note)})"
                : $"  ({Entry.NodeCount} + {Entry.LrentCount})");
    }

    internal sealed class Project
    {
        public readonly string PathName;
        public readonly Sector[] Sectors;
        private readonly ILookup<string, string> _files;

        public Project(string path, ProjectContext context)
        {
            var chain = context.Chain is { } current &&
                string.Equals(current.ProjectPath, path, StringComparison.OrdinalIgnoreCase)
                ? current : ProjectChain.Open(path);
            PathName = path;
            Sectors = chain.Sectors.Select(x => new Sector(x)).ToArray();
            _files = (ReferenceEquals(chain, context.Chain) ? context.Files : null)
                ?? Directory.EnumerateFiles(chain.WorldDirectory, "*", SearchOption.AllDirectories)
                .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".node" or ".lrentdat" or ".secdat")
                .ToLookup(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
        }

        public string? Unique(string leaf)
        {
            var matches = _files[leaf].Take(2).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        // Resolve a manifest sibling in its owning sector directory first.
        // Only use the project-wide leaf index when the exact sibling is absent;
        // duplicate names elsewhere must not make a valid local sector file ambiguous.
        private string? ResolveSectorLayer(ProjectChain.Sector sector, string stem, string extension)
        {
            string leaf = stem + extension;
            if (!string.IsNullOrEmpty(sector.SecDatPath))
            {
                string? directory = Path.GetDirectoryName(sector.SecDatPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    string local = Path.Combine(directory, leaf);
                    if (File.Exists(local)) return local;
                }
            }
            return Unique(leaf);
        }

        // All entity payload files referenced by the project's .secdat manifests.
        // The second SECDAT list is a retail geometry-layer stem; its same-stem
        // .node sibling is the spatial-entity payload indexed by Entity Admin.
        internal string[] EnumerateLayerPaths()
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var sector in Sectors)
            {
                foreach (string name in sector.Entry.NodeFiles)
                {
                    string? path = ResolveSectorLayer(sector.Entry, SecDat.Stem(name), ".node");
                    if (path != null) paths.Add(path);
                }
                foreach (string name in sector.Entry.LrentdatFiles)
                {
                    string? path = ResolveSectorLayer(sector.Entry, SecDat.Stem(name), ".lrentdat");
                    if (path != null) paths.Add(path);
                }
            }
            return paths.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    private readonly ProjectContext _context;

    internal EntityAdminSource(string path, ProjectContext context, Project? project = null)
    {
        _context = context;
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
        var layer = _context.Get(path);
        for (int i = 0; i < layer.File.Ents.Count; i++)
            Rows.Add(CreateRow(layer, i));
    }

    internal static Row CreateRow(ProjectContext.Layer layer, int i)
    {
        var file = layer.File;
        string path = layer.SourcePath;
        var entity = file.Ents[i];
        var head = new Head
        {
            Guid = EntityCatalog.Hex(entity.Guid), Name = entity.Name ?? "",
            Home = path, Sector = Path.GetFileNameWithoutExtension(path),
            Classes = string.Join("; ", entity.Classes),
            HasCreator = entity.HasCreatorGuid,
            Creator = entity.HasCreatorGuid ? EntityCatalog.Hex(entity.CreatorGuid) : ""
        };
        int index = layer.Parent[i];
        if (index >= 0)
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
                label = layer.ChildCount[i] > 0 ? $"Group ({layer.ChildCount[i]})" : head.Guid;
        }
        return new Row(head, file, i, label);
    }

    internal static Card Read(Row row, EntityProxyResolver? proxyResolver = null)
    {
        var classes = row.Owner.BodyOf(row.Index).Classes;
        var fields = new List<Property>();
        foreach (var set in classes)
        {
            if (set.Fields.Count == 0) fields.Add(new Property(set.Name, "—", "", ""));
            foreach (var field in set.Fields)
                fields.Add(new Property(set.Name, field.Name, field.Type, DisplayValue(row, field, proxyResolver), RawPreview(field.RawData)));
        }
        return new Card(classes.Select(c => c.Name).ToArray(), fields.ToArray(),
            row.Owner.Ents[row.Index].World);
    }

    private static string RawPreview(byte[]? raw)
    {
        if (raw == null || raw.Length == 0) return "(empty)";
        int count = Math.Min(raw.Length, 64);
        string hex = Convert.ToHexString(raw, 0, count);
        return raw.Length > count ? hex + $" … ({raw.Length} bytes total)" : hex;
    }

    // Resolve only the measured proxy forms. The exact payload remains available in Property.Raw.
    private static string DisplayValue(Row row, WorldFile.Field field, EntityProxyResolver? proxyResolver)
    {
        if (field.ValueKind == WorldFile.FieldValueKind.EntityProxy ||
            field.ValueKind == WorldFile.FieldValueKind.TemplateEntityProxy)
        {
            if (field.ProxyReference != null)
                return DisplayProxy(field.ProxyReference, proxyResolver);
            if (field.ProxyArray != null)
            {
                return $"[{field.ProxyArray.Items.Length}] " +
                    string.Join("; ", field.ProxyArray.Items.Select(x => DisplayProxy(x, proxyResolver)));
            }
            return "RAW (unrecognized proxy layout): " + field.Text;
        }

        if (field.ValueKind == WorldFile.FieldValueKind.PropertyId ||
            field.ValueKind == WorldFile.FieldValueKind.PropertyIdArray ||
            field.ValueKind == WorldFile.FieldValueKind.VectorArray)
            return field.Text;

        var source = row.Owner.Raw[row.Index];
        int offset = field.DataOffset;
        if (offset < 0 || field.DataSize < 0 || offset > source.Length - field.DataSize)
            return field.Text;

        int stride = field.Type switch
        {
            "bTObjArray<class bCString>" => 2,
            _ => 0
        };
        if (stride == 0 || field.DataSize < 5 || source[offset] != 1) return field.Text;
        int n = BitConverter.ToInt32(source, offset + 1);
        if (n < 0 || n > 1_000_000 || n * (long)stride != field.DataSize - 5) return field.Text;
        var values = new List<string>();
        int p = offset + 5;
        for (int i = 0; i < Math.Min(n, 128); i++, p += stride)
        {
            if (stride == 20)
            {
                string id = Convert.ToHexString(source, p, 16);
                string tail = Convert.ToHexString(source, p + 16, 4);
                values.Add(id + " [tail " + tail + "]");
            }
            else if (stride == 12)
            {
                float x = BitConverter.ToSingle(source, p);
                float y = BitConverter.ToSingle(source, p + 4);
                float z = BitConverter.ToSingle(source, p + 8);
                values.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"({x:G9}, {y:G9}, {z:G9})"));
            }
            else
            {
                int index = BitConverter.ToUInt16(source, p);
                if (index >= row.Owner.Table.Count) return field.Text;
                values.Add(row.Owner.Table[index]);
            }
        }
        if (n > values.Count) values.Add("…");
        return $"[{n}] " + string.Join(", ", values);
    }

    private static string DisplayProxy(EntityProxyReference reference, EntityProxyResolver? resolver)
    {
        var status = resolver?.Resolve(reference) ?? reference.ResolutionStatus;
        if (reference.IsNull) return "NULL";
        string target = status == EntityProxyResolutionStatus.Unique
            ? $" → {reference.ResolvedName} [{reference.ResolvedPath}]"
            : "";
        return $"{reference.GuidHex} — {status}{target}";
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
