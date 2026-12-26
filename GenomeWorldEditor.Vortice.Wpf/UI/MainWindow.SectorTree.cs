using System.IO;
using System.Linq;
using System.Windows;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    // Physical folders are presentation groups. Only WRLDATASC registrations
    // and SECDAT stems determine the sector/layer membership.
    private sealed class LogicalSectorFolder
    {
        public string Key = "", Label = "", Parent = "", Detail = "";
        public bool Sector;
        public bool EditableFolder;
        public readonly List<LogicalSectorFolder> Children = new();
        public readonly List<SectorTreeInventory.Artifact> Artifacts = new();
        public readonly HashSet<string> MemberPaths = new(StringComparer.OrdinalIgnoreCase);
        public string Note = "";
    }

    private readonly Dictionary<string, LogicalSectorFolder> _logicalSectorFolders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LogicalSectorFolder> _logicalLayerParents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LogicalSectorFolder> _logicalLayerOwners = new(StringComparer.OrdinalIgnoreCase);
    private bool _logicalSectorTree;
    private string _rawSectorProjectPath = "";

    private bool TryBuildLogicalSectorTree()
    {
        _logicalSectorFolders.Clear();
        _logicalLayerParents.Clear();
        _logicalLayerOwners.Clear();
        _logicalSectorTree = false;
        string? prj = _projectContext.Chain?.ProjectPath;
        if (string.IsNullOrEmpty(prj) && !string.IsNullOrEmpty(_rawProjectDir)
            && PathsEqual(Path.GetDirectoryName(_rawSectorProjectPath), _rawProjectDir)
            && File.Exists(Path.ChangeExtension(_rawSectorProjectPath, ".prjdat"))
            && !string.IsNullOrEmpty(SectorStamp.WorldDirectory(_rawProjectDir)))
            prj = _rawSectorProjectPath;
        if (string.IsNullOrEmpty(prj)) return false;

        _logicalSectorTree = true;
        try
        {
            // Re-read the authoritative links so Create/Rename/Delete/Save changes
            // are visible without reopening the large viewport scene.
            var chain = ProjectChain.Open(prj);
            var inventory = SectorTreeInventory.Build(chain);
            string world = NormPath(chain.WorldDirectory);
            var root = new LogicalSectorFolder
            {
                Key = world, Label = chain.ActiveWorld, EditableFolder = true,
                Detail = chain.ProjectPath + "\n" + chain.ProjectDataPath + "\n" + chain.SectorListPath
            };
            _logicalSectorFolders.Add(root.Key, root);
            var directoryCounts = inventory.Sectors.Where(s => s.Manifest.Length != 0)
                .GroupBy(s => NormPath(Path.GetDirectoryName(s.Manifest)), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

            LogicalSectorFolder Group(string directory)
            {
                directory = NormPath(directory);
                if (_logicalSectorFolders.TryGetValue(directory, out var existing)) return existing;
                if (!IsUnderPath(directory, world)) return root;
                var parent = Group(Path.GetDirectoryName(directory) ?? world);
                var group = new LogicalSectorFolder
                {
                    Key = directory, Label = Path.GetFileName(directory), Parent = parent.Key,
                    Detail = directory, EditableFolder = true
                };
                _logicalSectorFolders.Add(directory, group);
                parent.Children.Add(group);
                return group;
            }

            for (int i = 0; i < inventory.Sectors.Count; i++)
            {
                var sector = inventory.Sectors[i];
                string directory = NormPath(Path.GetDirectoryName(sector.Manifest));
                bool inside = IsUnderPath(directory, world) || PathsEqual(directory, world);
                bool ownedFolder = inside && !PathsEqual(directory, world)
                    && directoryCounts.TryGetValue(directory, out int count) && count == 1
                    && PathsEqual(Path.GetFileName(directory), sector.Name)
                    && !sector.Note.StartsWith("ambiguous", StringComparison.OrdinalIgnoreCase);
                LogicalSectorFolder node;
                if (ownedFolder)
                    node = Group(directory);
                else
                {
                    var parent = inside ? Group(directory) : root;
                    node = new LogicalSectorFolder
                    {
                        Key = "logical-sector:" + i, Parent = parent.Key
                    };
                    _logicalSectorFolders.Add(node.Key, node);
                    parent.Children.Add(node);
                }
                node.Sector = true;
                node.EditableFolder = ownedFolder;
                node.Label = sector.Name + (sector.Enabled ? "" : " [Disabled]");
                node.Detail = "Sector: " + sector.Name + "\n" + chain.SectorListPath
                    + "\n" + sector.Manifest;
                node.Note = sector.Note;
                foreach (var artifact in sector.Artifacts)
                {
                    LogicalSectorFolder parent = node;
                    if (artifact.Role.StartsWith("Geometry", StringComparison.Ordinal)
                        || artifact.Role == "Spatial entities")
                    {
                        string key = "logical-geometry:" + i + ":" + artifact.Ordinal;
                        if (!_logicalSectorFolders.TryGetValue(key, out var geometry))
                        {
                            geometry = new LogicalSectorFolder
                            {
                                Key = key, Parent = node.Key, Label = artifact.Stem + " (Geometry)",
                                Detail = "Geometry layer\n" + sector.Manifest + "\nOriginal stem: " + artifact.Stem
                            };
                            _logicalSectorFolders.Add(key, geometry);
                            node.Children.Add(geometry);
                        }
                        parent = geometry;
                    }
                    parent.Artifacts.Add(artifact);
                    if (artifact.Status != SectorTreeInventory.Resolution.Resolved) continue;
                    string path = NormPath(artifact.Path);
                    _logicalLayerParents.Add(path, parent);
                    _logicalLayerOwners.Add(path, node);
                    parent.MemberPaths.Add(path);
                }
            }

            // Add physical grouping directories even when they have no sector yet.
            // These are presentation-only: never add their unregistered files to inventory.
            try
            {
                foreach (string directory in WorldFolderGroups.Enumerate(world)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                    Group(directory);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log("Sector Data: some folder groups could not be enumerated: " + ex.Message);
            }

            void Aggregate(LogicalSectorFolder folder)
            {
                foreach (var child in folder.Children)
                {
                    Aggregate(child);
                    folder.MemberPaths.UnionWith(child.MemberPaths);
                }
            }
            Aggregate(root);
            _sectorExpanded.Add(root.Key);
            _sectorRootOpened = true;
            AppendLogicalSectorFolder(root, 0);
            ReindexSectorRows();
            ResumeOpenPayloads();
            return true;
        }
        catch (Exception ex)
        {
            _logicalSectorFolders.Clear();
            _logicalLayerParents.Clear();
            _logicalLayerOwners.Clear();
            SectorDataList.Items.Clear();
            _sectorRowByKey.Clear();
            SectorDataList.Items.Add(new EyeRow("[Project links unavailable]", "logical-error", -1,
                EyeRow.Kind.Entity, false, tag: "manifest-invalid", detail: ex.Message));
            Log("Sector Data: " + ex.Message);
            return true;
        }
    }

    private void AppendLogicalSectorFolder(LogicalSectorFolder folder, int depth, int insertAt = -1)
    {
        bool open = _sectorExpanded.Contains(folder.Key);
        var row = new EyeRow(folder.Label, folder.Key, -1, EyeRow.Kind.Folder,
            false, depth, folder.Label, open, detail: folder.Detail);
        StampSectorRow(row);
        if (insertAt < 0) SectorDataList.Items.Add(row);
        else SectorDataList.Items.Insert(insertAt, row);
        if (open) InsertLogicalSectorChildren(folder, depth + 1,
            insertAt < 0 ? SectorDataList.Items.Count : insertAt + 1);
    }

    private int InsertLogicalSectorChildren(LogicalSectorFolder folder, int depth, int at)
    {
        int start = at;
        if (folder.Note.Length != 0)
            SectorDataList.Items.Insert(at++, new EyeRow("[Sector unavailable] " + folder.Note,
                folder.Key + ":diagnostic", -1, EyeRow.Kind.Entity, false, depth,
                tag: "manifest-invalid", detail: folder.Detail + "\n" + folder.Note));
        foreach (var child in folder.Children)
        {
            int before = SectorDataList.Items.Count;
            AppendLogicalSectorFolder(child, depth, at);
            at += SectorDataList.Items.Count - before;
        }
        int ordinal = 0;
        foreach (var artifact in folder.Artifacts)
        {
            int index = ordinal++;
            if (_hideSectorPassports && artifact.Header && artifact.Status == SectorTreeInventory.Resolution.Resolved)
                continue;
            string detail = artifact.Role + "\nOriginal stem: " + artifact.Stem
                + "\n" + artifact.Path + "\nResolution: " + artifact.Status;
            if (artifact.Status != SectorTreeInventory.Resolution.Resolved)
            {
                SectorDataList.Items.Insert(at++, new EyeRow("[" + artifact.Status + "] "
                    + artifact.Stem + artifact.Extension, folder.Key + ":artifact:" + index,
                    -1, EyeRow.Kind.Entity, false, depth, tag: "manifest-invalid", detail: detail));
                continue;
            }
            string file = NormPath(artifact.Path);
            bool twist = CanExpandSectorFile(file);
            string label = artifact.Role switch
            {
                "Dynamic entities" => artifact.Stem + " (Dynamic)",
                "Spatial entities" => "Entities",
                "Geometry bounds" => "Bounds",
                "Geometry header" => "Header (.lrgeo)",
                _ => Path.GetFileName(file)
            };
            var row = new EyeRow(label, file, -1, EyeRow.Kind.SourceFile,
                false, depth, label, twist && _sectorExpanded.Contains(file), twist,
                detail: detail);
            StampSectorRow(row);
            SectorDataList.Items.Insert(at++, row);
        }
        return at - start;
    }

    private bool RevealLogicalSectorFile(string path, bool select)
    {
        if (!_logicalSectorTree) return false;
        if (!_logicalLayerParents.TryGetValue(path, out var parent))
        {
            if (PathsEqual(_sectorFocusFile, path)) { _sectorFocusFile = ""; _sectorFocusGuid = ""; }
            return true; // An unregistered file must not masquerade as a registered layer.
        }
        var ancestors = new List<LogicalSectorFolder>();
        for (var node = parent; node != null;)
        {
            ancestors.Add(node);
            node = _logicalSectorFolders.TryGetValue(node.Parent, out var above) ? above : null;
        }
        ancestors.Reverse();
        foreach (var folder in ancestors)
        {
            if (!_sectorRowByKey.TryGetValue(folder.Key, out int at)) continue;
            if (SectorDataList.Items[at] is EyeRow row && !row.Open)
            {
                _sectorExpanded.Add(folder.Key);
                row.SetOpen(true);
                ExpandSectorChildren(folder.Key, at);
            }
        }
        if (select) SelectSectorKey(path);
        return true;
    }

    private bool CanCreateWorldFolderHere(EyeRow row, out string world, out string parent)
    {
        world = NormPath(SectorWorldDirectory());
        parent = row.Key.StartsWith("loose:", StringComparison.OrdinalIgnoreCase) ? world : NormPath(row.Key);
        if (row.Mode != EyeRow.Kind.Folder || string.IsNullOrEmpty(_sectorTreeRoot)
            || !Directory.Exists(world) || !Directory.Exists(parent)) return false;
        if (!PathsEqual(parent, world) && !IsUnderPath(parent, world)) return false;
        if (SectorStamp.IsLibrary(_sectorTreeRoot) || SectorStamp.IsLibrary(parent)) return false;
        // The resolver's configured game/resource Data roots are not working projects.
        foreach (string dataRoot in _resolver.Roots)
            if (PathsEqual(parent, dataRoot) || IsUnderPath(parent, dataRoot)) return false;
        if (SectorOwns(parent)) return false;
        if (_logicalSectorTree && _logicalSectorFolders.TryGetValue(parent, out var group)
            && (group.Sector || !group.EditableFolder)) return false;
        return true;
    }

    private void CreateWorldFolder(EyeRow row)
    {
        try
        {
            if (!CanCreateWorldFolderHere(row, out string world, out string parent)) return;
            string? name = AskSectorName("New folder", "Create folder", "Create");
            if (name == null) return;
            // Revalidate after the modal dialog and create only a directory.
            if (!CanCreateWorldFolderHere(row, out world, out parent)) return;
            string folder = NormPath(WorldFolderGroups.Create(world, parent, name));
            _sectorExpanded.Add(parent);
            _sectorTreeReady = false;
            RebuildSectorTree();
            SelectSectorKey(folder);
            Log("Created world folder: " + folder);
        }
        catch (Exception ex)
        {
            Log("Create folder: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Create folder");
        }
    }

    private string? RouteRegisteredLayer(EyeRow row, bool dynamic)
    {
        string want = dynamic ? ".lrentdat" : ".node";
        LogicalSectorFolder? owner;
        if (row.Mode == EyeRow.Kind.SourceFile)
        {
            if (!_logicalLayerOwners.TryGetValue(row.Key, out owner)) return null;
            if (row.Key.EndsWith(want, StringComparison.OrdinalIgnoreCase) && File.Exists(row.Key))
                return row.Key;
        }
        else if (!_logicalSectorFolders.TryGetValue(row.Key, out owner) || !owner.Sector) return null;
        // Only direct registered layer records, not arbitrary children or physical neighbours.
        var candidates = _logicalLayerOwners.Where(kv => ReferenceEquals(kv.Value, owner)
            && kv.Key.EndsWith(want, StringComparison.OrdinalIgnoreCase) && File.Exists(kv.Key))
            .Select(kv => kv.Key).ToArray();
        if (row.Mode == EyeRow.Kind.SourceFile)
        {
            var sameStem = candidates.Where(p => PathsEqual(SourceStem(p), SourceStem(row.Key))).ToArray();
            if (sameStem.Length == 1) return sameStem[0];
        }
        if (candidates.Length == 1) return candidates[0];
        Log("Assign: choose an explicit registered " + want + " layer.");
        return null;
    }
}
