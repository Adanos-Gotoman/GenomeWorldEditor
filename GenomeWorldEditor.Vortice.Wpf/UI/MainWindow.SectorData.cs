using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private bool _hideSectorPassports = true;

    private void SectorPassportVisibility_Changed(object sender, RoutedEventArgs e)
    {
        _hideSectorPassports = ChkHideSectorPassports.IsChecked == true;
        RebuildSectorTree();
    }

    private static bool IsSectorPassport(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext == ".sec" || ext == ".lrent" || ext == ".lrgeo";
    }

    private void SectorDataList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (IsEyeSource(e.OriginalSource as System.Windows.DependencyObject)) return;
            var row = SectorRowAt(e.GetPosition(SectorDataList));
            if (row == null) row = SectorDataList.SelectedItem as EyeRow;
            if (row == null) return;
            if (!ReferenceEquals(SectorDataList.SelectedItem, row))
                SectorDataList.SelectedItem = row;
            if (string.Equals(row.Tag, "manifest-artifact", StringComparison.Ordinal))
            {
                string artifact = row.Leaf;
                string artifactExt = System.IO.Path.GetExtension(artifact).ToLowerInvariant();
                if (artifactExt == ".lrgeo" || artifactExt == ".lrgeodat")
                {
                    ShowGeometryFile(artifact);
                }
                else
                {
                    RevealSectorFile(artifact, false);
                    if ((artifactExt == ".lrentdat" || artifactExt == ".node")
                        && !_sectorExpanded.Contains(NormPath(artifact)))
                        ToggleSectorPayload(artifact);
                    SelectSectorKey(artifact);
                }
                return;
            }
            if (row.Mode == EyeRow.Kind.Folder)
            {
                ToggleSectorFolder(row.Key);
                return;
            }
            if (row.Mode == EyeRow.Kind.Entity)
            {
                if (string.Equals(row.Tag, "manifest-invalid", StringComparison.Ordinal))
                {
                    Log("Sector manifest: invalid layer stem; no filesystem path was resolved.");
                    return;
                }
                if (string.Equals(row.Tag, "manifest-missing", StringComparison.Ordinal))
                {
                    Log("Sector manifest: exact sibling is missing; no fallback path was selected.");
                    return;
                }
                if (SelectNavZone(row)) return;
                if (row.Tag.Length == 32) FocusPayloadEntity(row);
                else RevealPayloadName(row);
                return;
            }
            string geoExt = System.IO.Path.GetExtension(row.Key).ToLowerInvariant();
            if (row.Mode == EyeRow.Kind.SourceFile && (geoExt == ".lrgeodat" || geoExt == ".lrgeo"))
            {
                ShowGeometryFile(row.Key);
                return;
            }
            if (row.Twist && !_sectorExpanded.Contains(NormPath(row.Key)))
                ToggleSectorPayload(row.Key);
            FocusSectorScope(row);
        }
        catch (Exception ex) { Log("Sector bounds error: " + ex.Message); }
    }

    private void SectorDataList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            var row = SectorRowAt(e.GetPosition(SectorDataList));
            if (row != null) SectorDataList.SelectedItem = row;
            var menu = new ContextMenu();
            if (row != null && (row.Mode == EyeRow.Kind.Folder || IsSectorPayload(row.Key)))
            {
                bool same = _soloSectorKey != null && PathsEqual(_soloSectorKey, row.Key);
                var show = new MenuItem { Header = same ? "Show all world" : "Show only this" };
                show.Click += (_, _) =>
                {
                    if (same) ShowAllWorld();
                    else ShowOnlySector(row);
                };
                menu.Items.Add(show);
            }
            if (row != null && CanCreateSectorHere(row))
            {
                var sector = new MenuItem { Header = "Create sector" };
                string parent = row.Key.StartsWith("loose:", StringComparison.OrdinalIgnoreCase) ? "" : NormPath(row.Key);
                sector.Click += (_, _) => CreateSector(parent);
                menu.Items.Add(sector);
            }
            if (row != null && IsDeletableSector(row.Key))
            {
                var rename = new MenuItem { Header = "Rename sector" };
                string folder = NormPath(row.Key);
                rename.Click += (_, _) => RenameSector(folder);
                menu.Items.Add(rename);
                var del = new MenuItem { Header = "Delete sector" };
                del.Click += (_, _) => DeleteSector(folder);
                menu.Items.Add(del);
            }
            if (row != null && row.Mode == EyeRow.Kind.SourceFile
                && row.Key.EndsWith(".lrgeodat", StringComparison.OrdinalIgnoreCase))
            {
                var bounds = new MenuItem { Header = "Edit sector bounds" };
                string dat = row.Key;
                bounds.Click += (_, _) => EditSectorBounds(dat);
                menu.Items.Add(bounds);
            }
            if (row != null && IsSectorPayloadEntityRow(row))
            {
                var delEnt = new MenuItem { Header = "Delete entity" };
                EyeRow target = row;
                delEnt.Click += (_, _) => DeleteSectorPayloadEntity(target);
                menu.Items.Add(delEnt);
            }
            if (menu.Items.Count == 0) return;
            menu.PlacementTarget = SectorDataList;
            menu.IsOpen = true;
            e.Handled = true;
        }
        catch (Exception ex) { Log("Sector folder menu: " + ex.Message); }
    }

    private void BeginAssignToSector()
    {
        var scene = MeshViewport.CurrentScene;
        _assignItems.Clear();
        if (scene != null)
        {
            var picked = new System.Collections.Generic.HashSet<int>();
            foreach (int i in MeshViewport.SelectedIndices()) picked.Add(i);
            if (picked.Count == 0 && scene.SelectedIndex >= 0) picked.Add(scene.SelectedIndex);
            foreach (int i in picked)
            {
                if ((uint)i >= (uint)scene.Items.Count) continue;
                var it = scene.Items[i];
                if (it == null || !it.Inserted || it.ViewportOnly || it.Water) continue;
                _assignItems.Add(it);
            }
        }
        if (_assignItems.Count == 0)
        {
            DisarmAssign();
            MessageBox.Show(this, "Select a placed object first.", "Assign to sector", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _assignArmed = true;
        PaintAssignMarks();
    }

    private void DisarmAssign()
    {
        _assignArmed = false;
        _assignItems.Clear();
        PaintAssignMarks();
    }

    private void PaintAssignMarks()
    {
        if (SectorDataList == null) return;
        for (int i = 0; i < SectorDataList.Items.Count; i++)
            if (SectorDataList.Items[i] is EyeRow row) MarkAssign(row);
    }

    private void MarkAssign(EyeRow row)
    {
        row.SetAssign(_assignArmed && CanTakeAssign(row));
    }

    private static bool CanTakeAssign(EyeRow row)
    {
        if (row.Mode == EyeRow.Kind.Folder) return row.Key.Length > 0;
        if (row.Mode != EyeRow.Kind.SourceFile) return false;
        string ext = System.IO.Path.GetExtension(row.Key).ToLowerInvariant();
        return ext == ".node" || ext == ".lrentdat";
    }

    private void SectorAssign_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (sender is not System.Windows.Controls.Button btn || btn.DataContext is not EyeRow row) return;
            e.Handled = true;
            if (!_assignArmed || _assignItems.Count == 0) return;
            var scene = MeshViewport.CurrentScene;
            if (scene == null) return;
            var opened = new System.Collections.Generic.List<string>();
            int n = 0;
            HoldSectorTouch();
            try
            {
                for (int i = 0; i < _assignItems.Count; i++)
                {
                    var it = _assignItems[i];
                    if (it == null || !scene.Items.Contains(it) || !it.Inserted) continue;
                    string? file = RouteLayer(row, it);
                    if (string.IsNullOrEmpty(file)) continue;
                    string previous = it.SourceFile ?? "";
                    if (!PathsEqual(previous, file))
                    {
                        NoteSectorTouch(previous);
                        it.SourceFile = file;
                        scene.InvalidateSourceIndex();
                        UpdateSectorStatItem(it);
                        NoteSectorTouch(file);
                    }
                    n++;
                    if (!opened.Exists(p => PathsEqual(p, file))) opened.Add(file);
                    string leaf = System.IO.Path.GetFileName(it.Mesh?.SourceName ?? it.Name ?? "object");
                    string layer = ItemIsDynamic(it) ? "lrentdat" : "node";
                    Log("Assign: " + leaf + " → " + System.IO.Path.GetFileName(file) + " (" + layer + ")");
                }
            }
            finally { ReleaseSectorTouch(); }
            if (n == 0)
            {
                Log("Assign: the inserted object is no longer in the scene, or this sector has no file for its layer.");
                DisarmAssign();
                return;
            }
            DisarmAssign();
            for (int i = 0; i < opened.Count; i++) RevealAssigned(opened[i]);
            Log("Assign: " + n + " linked to the sector in this session. Sector Data marks each unsaved object as [Pending save]; Save world writes the NODE/LRENTDAT record.");
        }
        catch (Exception ex) { Log("Assign error: " + ex.Message); }
    }

    private string? RouteLayer(EyeRow row, LoadedScene.Item it)
    {
        bool dyn = ItemIsDynamic(it);
        string want = dyn ? ".lrentdat" : ".node";
        string ext = System.IO.Path.GetExtension(row.Key).ToLowerInvariant();
        if (ext == ".node" || ext == ".lrentdat")
        {
            string dir = System.IO.Path.GetDirectoryName(row.Key) ?? "";
            if (ext == want && System.IO.File.Exists(row.Key)) return NormPath(row.Key);
            string? sibling = LayerFile(dir, dyn, SourceStem(row.Key));
            if (sibling != null) return sibling;
            Log("Assign: " + System.IO.Path.GetFileName(row.Key) + " is the other layer. No " + want + " beside it.");
            return null;
        }
        if (row.Mode != EyeRow.Kind.Folder || !System.IO.Directory.Exists(row.Key))
        {
            Log("Assign: this row is not a sector folder, a .node, or a .lrentdat.");
            return null;
        }
        string? picked = LayerFile(row.Key, dyn, null);
        if (picked != null) return picked;
        string folder = System.IO.Path.GetFileName(row.Key);
        Log("Assign: " + folder + " has no single " + want + ". Use the plus on the file.");
        return null;
    }

    private string? LayerFile(string folder, bool dynamic, string? preferStem)
    {
        if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder)) return null;
        string ext = dynamic ? ".lrentdat" : ".node";
        if (!string.IsNullOrEmpty(preferStem))
        {
            string sibling = System.IO.Path.Combine(folder, preferStem + ext);
            if (System.IO.File.Exists(sibling)) return NormPath(sibling);
        }
        string named = System.IO.Path.Combine(folder, System.IO.Path.GetFileName(folder) + ext);
        if (System.IO.File.Exists(named)) return NormPath(named);
        var all = new System.Collections.Generic.List<string>();
        var big = new System.Collections.Generic.List<string>();
        try
        {
            foreach (var file in System.IO.Directory.EnumerateFiles(folder, "*" + ext))
            {
                all.Add(file);
                try { if (new System.IO.FileInfo(file).Length > 1000) big.Add(file); } catch { }
            }
        }
        catch { return null; }
        if (all.Count == 1) return NormPath(all[0]);
        if (big.Count == 1) return NormPath(big[0]);
        return null;
    }

    private static bool ItemIsDynamic(LoadedScene.Item it)
    {
        if (it.Kind == LoadedScene.StreamKind.Actor || it.Kind == LoadedScene.StreamKind.Entity) return true;
        if (it.Kind == LoadedScene.StreamKind.Node || it.Kind == LoadedScene.StreamKind.Tree || it.Kind == LoadedScene.StreamKind.Grass)
            return false;
        string ext = AssignExt(it.Mesh?.SourceName);
        if (ext.Length == 0) ext = AssignExt(it.Name);
        if (ext == ".xact" || ext == "._xact" || ext == ".xmac" || ext == "._xmac" || ext == ".fxa") return true;
        if (ext == ".xcmsh" || ext == ".spt" || ext == ".xnvmsh" || ext == ".xcom") return false;
        string src = AssignExt(it.SourceFile);
        return src == ".lrentdat" || src == ".lrent";
    }

    private static string AssignExt(string? path)
    {
        return System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
    }

    private EyeRow? SectorRowAt(System.Windows.Point p)
    {
        System.Windows.DependencyObject? hit = SectorDataList.InputHitTest(p) as System.Windows.DependencyObject;
        while (hit != null && hit is not System.Windows.Controls.ListBoxItem)
            hit = System.Windows.Media.VisualTreeHelper.GetParent(hit);
        if (hit is not System.Windows.Controls.ListBoxItem box) return null;
        return box.Content as EyeRow ?? SectorDataList.ItemContainerGenerator.ItemFromContainer(box) as EyeRow;
    }

    private bool _doorEdit;
    private bool _doorGizmoWasOn;
    private bool _doorCommit;
    private bool _doorSync;
    private int _doorFace = -1;
    private string _doorParent = "";
    private string _doorWorld = "";
    private string _doorPath = "";
    private float _doorMinE, _doorMaxE, _doorMinN, _doorMaxN, _doorMinU, _doorMaxU;
    private Window? _doorWindow;
    private TextBox? _doorName;
    private TextBox? _doorWest, _doorEast, _doorSouth, _doorNorth, _doorBottom, _doorTop;

    private void CreateSector(string parent)
    {
        try
        {
            string project = _sectorTreeRoot ?? "";
            if (project.Length == 0)
            {
                Log("Create sector: no open project");
                return;
            }
            if (SectorStamp.IsLibrary(project))
            {
                Log("Create sector: the game Data is not a working project");
                MessageBox.Show(this, "Game Data is not a working project. Create the sector in the open project.", "Create sector");
                return;
            }
            string world = SectorWorldDirectory();
            if (string.IsNullOrEmpty(world) || !System.IO.Directory.Exists(world))
            {
                Log("Create sector: this project has no world folder");
                MessageBox.Show(this, "This project has no world folder.", "Create sector");
                return;
            }
            world = NormPath(world);
            if (string.IsNullOrEmpty(parent)) parent = world;
            else parent = NormPath(parent);
            if (!PathsEqual(parent, world) && !IsUnderPath(parent, world))
            {
                Log("Create sector: pick the world folder or a folder inside it");
                MessageBox.Show(this, "A sector is created in the world folder or in a folder inside it.", "Create sector");
                return;
            }
            if (SectorOwns(parent))
            {
                Log("Create sector: a sector cannot contain another sector");
                MessageBox.Show(this, "A sector cannot contain another sector.", "Create sector");
                return;
            }
            BeginDoorEdit(parent, world);
        }
        catch (Exception ex)
        {
            Log("Create sector error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Create sector");
        }
    }

    private bool CanCreateSectorHere(EyeRow row)
    {
        if (string.IsNullOrEmpty(_sectorTreeRoot)) return false;
        if (row.Key.StartsWith("loose:", StringComparison.OrdinalIgnoreCase)) return true;
        if (row.Mode != EyeRow.Kind.Folder || !System.IO.Directory.Exists(row.Key)) return false;
        string key = NormPath(row.Key);
        if (SectorOwns(key)) return false;
        string root = NormPath(_sectorTreeRoot);
        return PathsEqual(key, root) || IsUnderPath(key, root);
    }

    private static bool IsSectorFolder(string folder)
    {
        folder = NormPath(folder);
        if (folder.Length == 0 || !System.IO.Directory.Exists(folder)) return false;
        string name = System.IO.Path.GetFileName(folder);
        return name.Length > 0 && System.IO.File.Exists(System.IO.Path.Combine(folder, name + ".secdat"));
    }

    private string SectorWorldDirectory()
    {
        string open = OpenWorldDirectory();
        if (open.Length > 0) return open;
        return SectorStamp.WorldDirectory(_sectorTreeRoot ?? "");
    }

    private bool SectorOwns(string folder)
    {
        string world = SectorWorldDirectory();
        if (string.IsNullOrEmpty(world)) world = _sectorTreeRoot ?? "";
        world = NormPath(world);
        string cur = NormPath(folder);
        while (cur.Length > 0 && !PathsEqual(cur, world))
        {
            if (IsSectorFolder(cur)) return true;
            string? parent = System.IO.Path.GetDirectoryName(cur);
            if (string.IsNullOrEmpty(parent) || PathsEqual(parent, cur)) break;
            cur = NormPath(parent);
        }
        return false;
    }

    private bool IsDeletableSector(string key)
    {
        if (string.IsNullOrEmpty(key) || key.StartsWith("loose:", StringComparison.OrdinalIgnoreCase)) return false;
        string folder = NormPath(key);
        string root = NormPath(_sectorTreeRoot ?? "");
        if (folder.Length == 0 || root.Length == 0 || !System.IO.Directory.Exists(folder)) return false;
        if (PathsEqual(folder, root) || SectorStamp.IsLibrary(folder)) return false;
        if (!IsUnderPath(folder, root)) return false;
        string name = System.IO.Path.GetFileName(folder);
        return name.Length > 0 && System.IO.File.Exists(System.IO.Path.Combine(folder, name + ".secdat"));
    }

    private void RenameSector(string folder)
    {
        try
        {
            folder = NormPath(folder);
            if (!IsDeletableSector(folder))
            {
                Log("Rename sector: this folder is not a sector in the open project");
                return;
            }
            string oldName = System.IO.Path.GetFileName(folder);
            string? typed = AskSectorName(oldName);
            if (typed == null) return;
            string dest = SectorStamp.Rename(folder, typed);
            Log("Rename sector: " + oldName + " -> " + System.IO.Path.GetFileName(dest));
            var scene = MeshViewport.CurrentScene;
            if (scene != null)
            {
                for (int i = 0; i < scene.Items.Count; i++)
                {
                    var it = scene.Items[i];
                    if (it == null || string.IsNullOrEmpty(it.SourceFile)) continue;
                    string src = NormPath(it.SourceFile);
                    if (!PathsEqual(src, folder) && !IsUnderPath(src, folder)) continue;
                    string rel = src.Substring(folder.Length).TrimStart(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
                    string leaf = System.IO.Path.GetFileName(rel);
                    if (leaf.StartsWith(oldName, StringComparison.OrdinalIgnoreCase))
                        leaf = System.IO.Path.GetFileName(dest) + leaf.Substring(oldName.Length);
                    string dir = System.IO.Path.GetDirectoryName(rel) ?? "";
                    it.SourceFile = dir.Length == 0 ? System.IO.Path.Combine(dest, leaf) : System.IO.Path.Combine(dest, dir, leaf);
                    scene.InvalidateSourceIndex();
                    UpdateSectorStatItem(it);
                }
            }
            _sectorStemsReady = false;
            _sectorStemFolder.Clear();
            _secNameCache.Clear();
            _sectorTreeReady = false;
            RebuildSectorTree();
        }
        catch (Exception ex)
        {
            Log("Rename sector error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Rename sector");
        }
    }

    private string? AskSectorName(string current)
    {
        var win = new Window
        {
            Title = "Rename sector",
            Owner = this,
            Width = 420,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = Background
        };
        var box = new TextBox { Text = current, Margin = new Thickness(12, 12, 12, 8) };
        var ok = new Button { Content = "Rename", Width = 88, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = "Cancel", Width = 88, IsCancel = true };
        string? result = null;
        ok.Click += (_, _) => { result = box.Text; win.DialogResult = true; };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 0, 12, 12) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(box);
        win.Content = root;
        box.SelectAll();
        box.Focus();
        return win.ShowDialog() == true ? result : null;
    }

    private void DeleteSector(string folder)
    {
        try
        {
            folder = NormPath(folder);
            if (!IsDeletableSector(folder))
            {
                Log("Delete sector: this folder is not a sector in the open project");
                return;
            }
            string name = System.IO.Path.GetFileName(folder);
            int choice = AskDeleteSector(name);
            if (choice == 0) return;
            var scene = MeshViewport.CurrentScene;
            var owned = new System.Collections.Generic.List<LoadedScene.Item>();
            if (scene != null)
            {
                for (int i = 0; i < scene.Items.Count; i++)
                    if (ItemInFolder(scene.Items[i], folder)) owned.Add(scene.Items[i]);
            }
            if (choice == 1 && scene != null)
            {
                var ids = new System.Collections.Generic.List<int>();
                for (int i = 0; i < owned.Count; i++)
                {
                    int at = scene.Items.IndexOf(owned[i]);
                    if (at >= 0) ids.Add(at);
                }
                ids.Sort();
                if (ids.Count > 0)
                {
                    var items = new LoadedScene.Item[ids.Count];
                    var idArr = ids.ToArray();
                    for (int i = 0; i < ids.Count; i++) items[i] = scene.Items[idArr[i]];
                    HoldSectorTouch();
                    try
                    {
                        for (int i = ids.Count - 1; i >= 0; i--) DetachItem(items[i], refreshLists: false);
                    }
                    finally { ReleaseSectorTouch(); }
                    _undo.Push(new SceneOp { Kind = SceneOpKind.Remove, Item = items[0], Index = idArr[0], Group = items, GroupIndex = idArr });
                    _redo.Clear();
                    MeshViewport.Select(-1);
                    SyncSelectionPanels(-1);
                    RefreshObjectParams();
                    RefreshSelectedGroups();
                }
            }
            else
            {
                HoldSectorTouch();
                try
                {
                    for (int i = 0; i < owned.Count; i++)
                    {
                        var it = owned[i];
                        NoteSectorTouch(it.SourceFile);
                        it.SourceFile = ItemIsDynamic(it) ? "unassigned.lrentdat" : "unassigned.node";
                        scene?.InvalidateSourceIndex();
                        UpdateSectorStatItem(it);
                        NoteSectorTouch(it.SourceFile);
                    }
                }
                finally { ReleaseSectorTouch(); }
            }
            int failed = RemoveSectorFiles(folder, name);
            string world = SectorStamp.WorldAbove(folder);
            if (world.Length > 0 && !SectorStamp.IsLibrary(world))
            {
                string list = System.IO.Path.Combine(world, System.IO.Path.GetFileName(world) + ".wrldatasc");
                string listDir = NormPath(System.IO.Path.GetDirectoryName(list));
                string project = NormPath(_projectDir ?? _sectorTreeRoot ?? "");
                if (listDir.Length > 0 && project.Length > 0 && (PathsEqual(listDir, project) || IsUnderPath(listDir, project))
                    && SectorStamp.Exclude(list, name))
                    Log("Sector off: " + name + " removed from " + list);
            }
            _sectorExpanded.RemoveWhere(p => PathsEqual(p, folder) || IsUnderPath(p, folder));
            _payloadCache.Clear();
            _payloadLoading.Clear();
            _secNameCache.Clear();
            _sectorStemsReady = false;
            _sectorStemFolder.Clear();
            _listsHeld = false;
            RebuildSectorTree();
            if (failed > 0)
                MessageBox.Show(this, "Could not delete " + failed + " files. They may be open.", "Delete sector");
            Log(choice == 1
                ? "Deleted sector " + name + " and " + owned.Count + " objects"
                : "Deleted sector " + name + ", left " + owned.Count + " objects without a sector");
        }
        catch (Exception ex)
        {
            Log("Delete sector error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Delete sector");
        }
    }

    private static int RemoveSectorFiles(string folder, string name)
    {
        var doomed = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string sec = System.IO.Path.Combine(folder, name + ".secdat");
        if (System.IO.File.Exists(sec))
        {
            try
            {
                var dat = SecDat.Read(System.IO.File.ReadAllBytes(sec));
                for (int i = 0; i < dat.NodeFiles.Count; i++) RememberSectorFile(folder, dat.NodeFiles[i], doomed);
                for (int i = 0; i < dat.LrentdatFiles.Count; i++) RememberSectorFile(folder, dat.LrentdatFiles[i], doomed);
            }
            catch { }
        }
        string[] ext = { ".sec", ".secdat", ".node", ".lrent", ".lrentdat", ".lrgeo", ".lrgeodat" };
        for (int i = 0; i < ext.Length; i++) doomed.Add(System.IO.Path.Combine(folder, name + ext[i]));
        int failed = 0;
        foreach (string path in doomed)
        {
            if (!System.IO.File.Exists(path)) continue;
            string? dir = System.IO.Path.GetDirectoryName(path);
            if (!PathsEqual(dir, folder)) continue;
            try { System.IO.File.Delete(path); }
            catch { failed++; }
        }
        try
        {
            if (System.IO.Directory.Exists(folder) && !System.IO.Directory.EnumerateFileSystemEntries(folder).Any())
                System.IO.Directory.Delete(folder);
        }
        catch { failed++; }
        return failed;
    }

    private static void RememberSectorFile(string folder, string entry, System.Collections.Generic.HashSet<string> doomed)
    {
        string leaf = System.IO.Path.GetFileName(entry ?? "");
        if (leaf.Length == 0) return;
        doomed.Add(System.IO.Path.Combine(folder, leaf));
        string stem = System.IO.Path.GetFileNameWithoutExtension(leaf);
        if (stem.Length == 0) return;
        string[] ext = { ".node", ".lrentdat", ".lrent", ".lrgeo", ".lrgeodat" };
        for (int i = 0; i < ext.Length; i++) doomed.Add(System.IO.Path.Combine(folder, stem + ext[i]));
    }

    private int AskDeleteSector(string name)
    {
        int choice = 0;
        var text = new TextBlock
        {
            Text = "Delete sector \"" + name + "\"?\n\n\"Sector and all data\" removes the sector folder and its objects from the scene.\n\"Sector only\" removes the folder. The objects stay in the scene with no sector.",
            Foreground = UiTheme.Ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14)
        };
        var all = new Button { Content = "Sector and all data", MinWidth = 260, Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Stretch };
        var keep = new Button { Content = "Sector only, objects left unassigned", MinWidth = 260, Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Stretch };
        var cancel = new Button { Content = "Cancel", MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Stretch };
        var stack = new StackPanel { Margin = new Thickness(16) };
        stack.Children.Add(text);
        stack.Children.Add(all);
        stack.Children.Add(keep);
        stack.Children.Add(cancel);
        var w = new Window
        {
            Title = "Delete sector",
            Content = stack,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = UiTheme.Window,
            ShowInTaskbar = false
        };
        all.Click += (_, _) => { choice = 1; w.Close(); };
        keep.Click += (_, _) => { choice = 2; w.Close(); };
        cancel.Click += (_, _) => { choice = 0; w.Close(); };
        w.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Escape) return;
            choice = 0;
            e.Handled = true;
            w.Close();
        };
        w.ShowDialog();
        return choice;
    }

    private void EditSectorBounds(string path)
    {
        try
        {
            path = NormPath(path);
            if (_doorEdit && _doorWindow != null)
            {
                try { _doorWindow.Activate(); } catch { }
                return;
            }
            string project = _sectorTreeRoot ?? "";
            if (project.Length == 0)
            {
                Log("Edit sector bounds: no open project");
                return;
            }
            if (SectorStamp.IsLibrary(path) || SectorStamp.IsLibrary(project))
            {
                Log("Edit sector bounds: the game Data is not a working project");
                MessageBox.Show(this, "Game Data is not a working project. Edit the sector bounds in the open project.", "Edit sector bounds");
                return;
            }
            if (!IsUnderPath(path, project))
            {
                Log("Edit sector bounds: the file is outside the open project");
                MessageBox.Show(this, "Sector bounds are edited in the open project.", "Edit sector bounds");
                return;
            }
            if (!SectorSaveService.TryReadDoor(path, out float minE, out float minU, out float minN, out float maxE, out float maxU, out float maxN))
            {
                Log("Edit sector bounds: " + System.IO.Path.GetFileName(path) + " has no finite ContextBox");
                MessageBox.Show(this, "This lrgeodat has no finite ContextBox.", "Edit sector bounds");
                return;
            }
            _doorMinE = minE; _doorMaxE = maxE;
            _doorMinN = minN; _doorMaxN = maxN;
            _doorMinU = minU; _doorMaxU = maxU;
            _doorParent = "";
            _doorWorld = "";
            _doorPath = path;
            _doorCommit = false;
            _doorFace = -1;
            _doorEdit = true;
            MeshViewport.ActiveDoorFace = -1;
            MeshViewport.DoorEdit = true;
            ShowDoorCube();
            if (_activeTab != "world") SetMainTab("world");
            float cx = (minE + maxE) * 0.5f;
            float cz = (minN + maxN) * 0.5f;
            float cy = (minU + maxU) * 0.5f;
            float span = MathF.Max(maxE - minE, maxN - minN);
            float dist = MathF.Max(8000f, span * 1.6f);
            if (dist > 120000f) dist = 120000f;
            if (_flyMode) SetFlyMode(false);
            _camera.Target = new Vector3(cx, cz, cy);
            _camera.Distance = dist;
            _camera.Yaw = MathF.PI * 0.5f + 0.55f;
            _camera.Pitch = 0.38f;
            HoldSectorGizmo();
            try { ShowDoorWindow(); }
            catch
            {
                EndDoorEdit();
                throw;
            }
            Log("Edit sector bounds: " + System.IO.Path.GetFileName(path)
                + "  east " + minE.ToString("0.#") + ".." + maxE.ToString("0.#")
                + " cm, height " + minU.ToString("0.#") + ".." + maxU.ToString("0.#")
                + " cm, north " + minN.ToString("0.#") + ".." + maxN.ToString("0.#") + " cm");
        }
        catch (Exception ex)
        {
            Log("Edit sector bounds error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Edit sector bounds");
        }
    }

    private void BeginDoorEdit(string parent, string world)
    {
        if (_doorEdit && _doorWindow != null)
        {
            try { _doorWindow.Activate(); } catch { }
            return;
        }
        float east = _camera.Target.X;
        float north = _camera.Target.Y;
        float up = _camera.Target.Z;
        const float half = 5000f;
        _doorMinE = east - half;
        _doorMaxE = east + half;
        _doorMinN = north - half;
        _doorMaxN = north + half;
        _doorMinU = up - half;
        _doorMaxU = up + half;
        _doorParent = parent;
        _doorWorld = world;
        _doorPath = "";
        _doorCommit = false;
        _doorFace = -1;
        _doorEdit = true;
        MeshViewport.ActiveDoorFace = -1;
        MeshViewport.DoorEdit = true;
        ShowDoorCube();
        if (_activeTab != "world") SetMainTab("world");
        HoldSectorGizmo();
        try { ShowDoorWindow(); }
        catch
        {
            EndDoorEdit();
            throw;
        }
    }

    private void ShowDoorCube()
    {
        MeshViewport.DoorEdit = _doorEdit;
        MeshViewport.SetVolumes(new[]
        {
            new MeshViewport.SectorVolume(_doorMinE, _doorMaxE, _doorMinN, _doorMaxN, _doorMinU, _doorMaxU, true)
        });
        SyncDoorNumbers();
    }

    private void ShowDoorWindow()
    {
        var grid = new Grid { Margin = new Thickness(12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < 6; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        void Label(string text, int col, int row)
        {
            var block = new TextBlock { Text = text, Foreground = UiTheme.Ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(col == 0 ? 0 : 10, 6, 6, 0) };
            Grid.SetColumn(block, col);
            Grid.SetRow(block, row);
            grid.Children.Add(block);
        }
        TextBox Input(int col, int row)
        {
            var box = new TextBox { Margin = new Thickness(0, 6, 0, 0), MinWidth = 90 };
            Grid.SetColumn(box, col);
            Grid.SetRow(box, row);
            grid.Children.Add(box);
            return box;
        }
        Label("Name", 0, 0);
        var nameBox = Input(1, 0);
        Grid.SetColumnSpan(nameBox, 3);
        _doorName = nameBox;
        Label("West, cm", 0, 1);
        _doorWest = Input(1, 1);
        Label("East, cm", 2, 1);
        _doorEast = Input(3, 1);
        Label("Bottom, cm", 0, 2);
        _doorBottom = Input(1, 2);
        Label("Top, cm", 2, 2);
        _doorTop = Input(3, 2);
        Label("South, cm", 0, 3);
        _doorSouth = Input(1, 3);
        Label("North, cm", 2, 3);
        _doorNorth = Input(3, 3);
        bool editing = _doorPath.Length > 0;
        var hint = new TextBlock
        {
            Text = editing
                ? "An arrow pulls one face. Save world writes this ContextBox."
                : "The cube sits where the camera looks. An arrow pulls one face.",
            Foreground = UiTheme.Dim,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(0, 10, 0, 0)
        };
        Grid.SetRow(hint, 4);
        Grid.SetColumnSpan(hint, 4);
        grid.Children.Add(hint);
        var create = new Button { Content = editing ? "Save" : "Create", Width = 90, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", Width = 90 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(create);
        buttons.Children.Add(cancel);
        Grid.SetRow(buttons, 5);
        Grid.SetColumnSpan(buttons, 4);
        grid.Children.Add(buttons);
        _doorWest.LostFocus += (_, _) => ApplyDoorNumber(0);
        _doorEast.LostFocus += (_, _) => ApplyDoorNumber(1);
        _doorSouth.LostFocus += (_, _) => ApplyDoorNumber(2);
        _doorNorth.LostFocus += (_, _) => ApplyDoorNumber(3);
        _doorBottom.LostFocus += (_, _) => ApplyDoorNumber(4);
        _doorTop.LostFocus += (_, _) => ApplyDoorNumber(5);
        var w = new Window
        {
            Title = _doorPath.Length > 0 ? "Edit sector bounds" : "Create sector",
            Content = grid,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = UiTheme.Window,
            ShowInTaskbar = false
        };
        create.Click += (_, _) => CommitDoorEdit();
        cancel.Click += (_, _) => { try { w.Close(); } catch { } };
        w.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
            bool ctrl = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0;
            if (ctrl && key == System.Windows.Input.Key.S && !e.IsRepeat)
            {
                SaveSector_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }
            if (e.Key != System.Windows.Input.Key.Escape) return;
            e.Handled = true;
            try { w.Close(); } catch { }
        };
        w.Closed += (_, _) => EndDoorEdit();
        _doorWindow = w;
        if (_doorPath.Length > 0)
        {
            nameBox.Text = System.IO.Path.GetFileNameWithoutExtension(_doorPath);
            nameBox.IsReadOnly = true;
        }
        SyncDoorNumbers();
        w.Show();
        try { if (_doorPath.Length > 0) _doorWest?.Focus(); else nameBox.Focus(); } catch { }
    }

    private void CommitDoorEdit()
    {
        Window owner = _doorWindow ?? this;
        try
        {
            if (_doorCommit) return;
            if (!TakeDoorNumbers(out string bad))
            {
                SyncDoorNumbers();
                MessageBox.Show(owner, bad, _doorPath.Length > 0 ? "Edit sector bounds" : "Create sector");
                return;
            }
            if (_doorPath.Length > 0)
            {
                string saved = _doorPath;
                SectorSaveService.WriteDoor(saved, _doorMinE, _doorMinU, _doorMinN, _doorMaxE, _doorMaxU, _doorMaxN);
                _doorCommit = true;
                try { _doorWindow?.Close(); } catch { }
                ShowGeometryFile(saved, false);
                Log("Saved sector bounds: " + saved
                    + "  east " + _doorMinE.ToString("0.#") + ".." + _doorMaxE.ToString("0.#")
                    + " cm, height " + _doorMinU.ToString("0.#") + ".." + _doorMaxU.ToString("0.#")
                    + " cm, north " + _doorMinN.ToString("0.#") + ".." + _doorMaxN.ToString("0.#") + " cm");
                return;
            }
            string name = (_doorName?.Text ?? "").Trim();
            if (name.Length == 0 || name == "." || name == ".." || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
            {
                MessageBox.Show(owner, "The sector name contains characters that are not allowed.", "Create sector");
                return;
            }
            string dir = SectorStamp.Create(_doorParent, name, _doorWorld, _doorMinE, _doorMinU, _doorMinN, _doorMaxE, _doorMaxU, _doorMaxN);
            _doorCommit = true;
            try { _doorWindow?.Close(); } catch { }
            dir = NormPath(dir);
            _sectorExpanded.Add(_doorWorld);
            _sectorExpanded.Add(_doorParent);
            _sectorStemsReady = false;
            _sectorStemFolder.Clear();
            _listsHeld = false;
            RebuildSectorTree();
            SelectSectorKey(dir);
            Log("Created sector: " + dir
                + "  east " + _doorMinE.ToString("0.#") + ".." + _doorMaxE.ToString("0.#")
                + " cm, height " + _doorMinU.ToString("0.#") + ".." + _doorMaxU.ToString("0.#")
                + " cm, north " + _doorMinN.ToString("0.#") + ".." + _doorMaxN.ToString("0.#")
                + " cm. wrldatasc=true");
        }
        catch (Exception ex)
        {
            _doorCommit = false;
            string title = _doorPath.Length > 0 ? "Edit sector bounds" : "Create sector";
            Log(title + " error: " + ex.Message);
            MessageBox.Show(owner, ex.Message, title);
        }
    }

    private void EndDoorEdit()
    {
        _doorWindow = null;
        _doorName = null;
        _doorWest = _doorEast = _doorSouth = _doorNorth = _doorBottom = _doorTop = null;
        _doorPath = "";
        _doorEdit = false;
        _doorFace = -1;
        _doorSync = false;
        MeshViewport.DoorEdit = false;
        MeshViewport.ActiveDoorFace = -1;
        MeshViewport.ClearVolumes();
        ReleaseSectorGizmo();
        _doorCommit = false;
    }

    private void HoldSectorGizmo()
    {
        _doorGizmoWasOn = _worldGizmoWanted;
        MeshViewport.SectorGizmoOnly = !_doorGizmoWasOn;
        if (_doorGizmoWasOn) return;
        MeshViewport.ShowGizmo = _activeTab == "world";
        try { BtnGizmo.IsChecked = true; } catch { }
        try { GizmoModePanel.Visibility = Visibility.Visible; } catch { }
        try { MarkGizmoMode(); } catch { }
    }

    private void ReleaseSectorGizmo()
    {
        MeshViewport.SectorGizmoOnly = false;
        _worldGizmoWanted = _doorGizmoWasOn;
        bool show = _activeTab == "world" && _doorGizmoWasOn;
        MeshViewport.ShowGizmo = show;
        try { BtnGizmo.IsChecked = show; } catch { }
        try { GizmoModePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed; } catch { }
    }

    private void DragDoorFace(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_doorEdit || _doorFace < 0) return;
        if (sender is not FrameworkElement vp) return;
        var p = e.GetPosition(vp);
        float dx = (float)(p.X - _mouseDownPos.X);
        float dy = (float)(p.Y - _mouseDownPos.Y);
        if (!_dragged)
        {
            if (Math.Abs(dx) <= 2f && Math.Abs(dy) <= 2f) return;
            _dragged = true;
            _mouseDownPos = p;
            return;
        }
        _mouseDownPos = p;
        if (!MeshViewport.DoorFace(_doorFace, out Vector3 origin, out Vector3 axis)) return;
        float w = (float)vp.ActualWidth;
        float h = (float)vp.ActualHeight;
        var p0 = MeshViewport.ProjectWorld(origin, w, h, _camera);
        var p1 = MeshViewport.ProjectWorld(origin + axis, w, h, _camera);
        if (p0 == null || p1 == null) return;
        Vector2 scr = p1.Value - p0.Value;
        if (scr.LengthSquared() < 0.0001f) return;
        scr = Vector2.Normalize(scr);
        float eye = Vector3.Distance(_camera.GetEye(), origin);
        if (eye < 50f) eye = 50f;
        float amount = (dx * scr.X + dy * scr.Y) * eye * 0.002f;
        MoveDoorFace(_doorFace, axis, amount);
    }

    private void MoveDoorFace(int face, Vector3 axis, float amount)
    {
        float minE = _doorMinE, maxE = _doorMaxE, minN = _doorMinN, maxN = _doorMaxN, minU = _doorMinU, maxU = _doorMaxU;
        switch (face)
        {
            case 0: minE += axis.X * amount; break;
            case 1: maxE += axis.X * amount; break;
            case 2: minN += axis.Y * amount; break;
            case 3: maxN += axis.Y * amount; break;
            case 4: minU += axis.Z * amount; break;
            case 5: maxU += axis.Z * amount; break;
            default: return;
        }
        bool minSide = face % 2 == 0;
        if (face <= 1) ClampDoorAxis(ref minE, ref maxE, minSide);
        else if (face <= 3) ClampDoorAxis(ref minN, ref maxN, minSide);
        else ClampDoorAxis(ref minU, ref maxU, minSide);
        _doorMinE = minE; _doorMaxE = maxE; _doorMinN = minN; _doorMaxN = maxN; _doorMinU = minU; _doorMaxU = maxU;
        ShowDoorCube();
    }

    private void ApplyDoorNumber(int face)
    {
        if (_doorSync || !_doorEdit) return;
        TextBox? box = face switch
        {
            0 => _doorWest,
            1 => _doorEast,
            2 => _doorSouth,
            3 => _doorNorth,
            4 => _doorBottom,
            5 => _doorTop,
            _ => null
        };
        if (box == null || !ReadMeasure(box.Text, out float v))
        {
            SyncDoorNumbers();
            return;
        }
        float minE = _doorMinE, maxE = _doorMaxE, minN = _doorMinN, maxN = _doorMaxN, minU = _doorMinU, maxU = _doorMaxU;
        switch (face)
        {
            case 0: minE = v; break;
            case 1: maxE = v; break;
            case 2: minN = v; break;
            case 3: maxN = v; break;
            case 4: minU = v; break;
            case 5: maxU = v; break;
        }
        bool minSide = face % 2 == 0;
        if (face <= 1) ClampDoorAxis(ref minE, ref maxE, minSide);
        else if (face <= 3) ClampDoorAxis(ref minN, ref maxN, minSide);
        else ClampDoorAxis(ref minU, ref maxU, minSide);
        _doorMinE = minE; _doorMaxE = maxE; _doorMinN = minN; _doorMaxN = maxN; _doorMinU = minU; _doorMaxU = maxU;
        ShowDoorCube();
    }

    private bool TakeDoorNumbers(out string error)
    {
        error = "";
        if (!ReadMeasure(_doorWest?.Text ?? "", out float minE)
            || !ReadMeasure(_doorEast?.Text ?? "", out float maxE)
            || !ReadMeasure(_doorSouth?.Text ?? "", out float minN)
            || !ReadMeasure(_doorNorth?.Text ?? "", out float maxN)
            || !ReadMeasure(_doorBottom?.Text ?? "", out float minU)
            || !ReadMeasure(_doorTop?.Text ?? "", out float maxU))
        {
            error = "Coordinates must be numbers.";
            return false;
        }
        ClampDoorAxis(ref minE, ref maxE, true);
        ClampDoorAxis(ref minN, ref maxN, true);
        ClampDoorAxis(ref minU, ref maxU, true);
        if (!DoorPairOk(minE, maxE) || !DoorPairOk(minN, maxN) || !DoorPairOk(minU, maxU))
        {
            error = "The door is too thin, too large, or outside the world.";
            return false;
        }
        _doorMinE = minE; _doorMaxE = maxE; _doorMinN = minN; _doorMaxN = maxN; _doorMinU = minU; _doorMaxU = maxU;
        ShowDoorCube();
        return true;
    }

    private void SyncDoorNumbers()
    {
        if (_doorSync) return;
        _doorSync = true;
        try
        {
            void Put(TextBox? box, float v)
            {
                if (box == null) return;
                string t = v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                if (box.Text != t) box.Text = t;
            }
            Put(_doorWest, _doorMinE);
            Put(_doorEast, _doorMaxE);
            Put(_doorSouth, _doorMinN);
            Put(_doorNorth, _doorMaxN);
            Put(_doorBottom, _doorMinU);
            Put(_doorTop, _doorMaxU);
        }
        finally { _doorSync = false; }
    }

    private static void ClampDoorAxis(ref float min, ref float max, bool movingMin)
    {
        const float gap = 1.01f;
        const float lim = 1999990f;
        if (min < -lim) min = -lim;
        if (max > lim) max = lim;
        if (max - min < gap)
        {
            if (movingMin) min = max - gap;
            else max = min + gap;
        }
        if (min < -lim) min = -lim;
        if (max > lim) max = lim;
    }

    private static bool DoorPairOk(float min, float max)
    {
        if (!float.IsFinite(min) || !float.IsFinite(max)) return false;
        if (MathF.Abs(min) >= 2000000f || MathF.Abs(max) >= 2000000f) return false;
        float span = max - min;
        return span > 1f;
    }

    private static bool ReadMeasure(string text, out float value)
    {
        text = (text ?? "").Trim().Replace(',', '.');
        return float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
    }

    private void SectorTwist_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (sender is not System.Windows.Controls.Button btn || btn.DataContext is not EyeRow row) return;
            if (!row.Twist) return;
            e.Handled = true;
            if (row.Mode == EyeRow.Kind.Folder) ToggleSectorFolder(row.Key);
            else if (row.Mode == EyeRow.Kind.Entity) TogglePayloadEntityGroup(row);
            else ToggleSectorPayload(row.Key);
        }
        catch (Exception ex) { Log("Sector twist error: " + ex.Message); }
    }

    private void ToggleSectorFolder(string key)
    {
        string n = NormPath(key);
        if (n.Length == 0 || n.StartsWith("loose:", StringComparison.OrdinalIgnoreCase)) return;
        bool opening = _sectorExpanded.Add(n);
        if (!opening) _sectorExpanded.Remove(n);
        if (!_sectorRowByKey.TryGetValue(n, out int at) || at < 0 || at >= SectorDataList.Items.Count)
        {
            RebuildSectorTree();
            return;
        }
        if (SectorDataList.Items[at] is EyeRow row) row.SetOpen(opening);
        if (opening) ExpandSectorChildren(n, at);
        else CollapseSectorChildren(at);
        SectorDataList.SelectedIndex = at;
        try { SectorDataList.ScrollIntoView(SectorDataList.Items[at]); } catch { }
    }

    private void RefreshOpenFolder(string folder)
    {
        string n = NormPath(folder);
        if (!_sectorTreeReady || !_sectorRowByKey.TryGetValue(n, out int at))
        {
            RebuildSectorTree();
            return;
        }
        _sectorExpanded.Add(n);
        if (SectorDataList.Items[at] is EyeRow row) row.SetOpen(true);
        CollapseSectorChildren(at);
        ExpandSectorChildren(n, at);
    }

    private void CollapseSectorChildren(int at)
    {
        _sectorFillGen++;
        if (SectorDataList.Items[at] is not EyeRow folder) return;
        _sectorFillToken[NormPath(folder.Key)] = 0;
        int depth = folder.Depth;
        int i = at + 1;
        while (i < SectorDataList.Items.Count && SectorDataList.Items[i] is EyeRow child && child.Depth > depth)
            SectorDataList.Items.RemoveAt(i);
        ReindexSectorRows();
    }

    private void ExpandSectorChildren(string dir, int at)
    {
        if (SectorDataList.Items[at] is not EyeRow folder) return;
        int token = ++_sectorFillGen;
        string norm = NormPath(dir);
        _sectorFillToken[norm] = token;
        int depth = folder.Depth + 1;
        foreach (var sub in ReadSubdirs(dir))
        {
            string leaf = System.IO.Path.GetFileName(sub);
            if (string.IsNullOrEmpty(leaf)) leaf = sub;
            var child = new EyeRow(leaf, sub, -1, EyeRow.Kind.Folder, false, depth, leaf, false);
            string manifestSummary = SectorManifestSummary(sub);
            if (manifestSummary.Length > 0) child.SetManifestSummary(manifestSummary);
            StampSectorRow(child);
            SectorDataList.Items.Insert(++at, child);
        }
        ReindexSectorRows();
        System.Threading.Tasks.Task.Run(() => ListSectorFiles(norm)).ContinueWith(t =>
        {
            var listed = t.Status != System.Threading.Tasks.TaskStatus.RanToCompletion
                ? (files: new System.Collections.Generic.List<string>(), capped: false)
                : t.Result;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_sectorFillToken.TryGetValue(norm, out int live) || live != token) return;
                if (!_sectorExpanded.Contains(norm)) return;
                if (listed.capped)
                    Log("Sector tree: showing 12000 files in " + System.IO.Path.GetFileName(norm));
                PinSectorFocusFile(norm, depth, listed.files);
                int take = Math.Min(200, listed.files.Count);
                InsertSectorFiles(norm, depth, listed.files, 0, take);
                ReindexSectorRows();
                ResumeOpenPayloads();
                SettleSectorFocus();
                if (take < listed.files.Count)
                    PumpSectorFiles(token, norm, depth, listed.files, take);
            }), System.Windows.Threading.DispatcherPriority.Background);
        });
    }

    private static (System.Collections.Generic.List<string> files, bool capped) ListSectorFiles(string dir)
    {
        var files = new System.Collections.Generic.List<string>();
        try
        {
            foreach (var file in System.IO.Directory.EnumerateFiles(dir))
            {
                if (ShowInSectorTree(file)) files.Add(file);
            }
            files.Sort((a, b) => string.Compare(System.IO.Path.GetFileName(a), System.IO.Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));
            bool capped = files.Count > 12000;
            if (capped) files.RemoveRange(12000, files.Count - 12000);
            for (int i = 0; i < files.Count; i++) files[i] = NormPath(files[i]);
            return (files, capped);
        }
        catch { return (files, false); }
    }

    private void PumpSectorFiles(int token, string dir, int depth, System.Collections.Generic.List<string> files, int cursor)
    {
        if (cursor >= files.Count) return;
        if (!_sectorFillToken.TryGetValue(dir, out int live) || live != token) return;
        if (!_sectorExpanded.Contains(dir) || !_sectorRowByKey.ContainsKey(dir)) return;
        int take = Math.Min(200, files.Count - cursor);
        InsertSectorFiles(dir, depth, files, cursor, take);
        ReindexSectorRows();
        ResumeOpenPayloads();
        SettleSectorFocus();
        int next = cursor + take;
        if (next < files.Count)
            Dispatcher.BeginInvoke(new Action(() => PumpSectorFiles(token, dir, depth, files, next)), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void InsertSectorFiles(string dir, int depth, System.Collections.Generic.List<string> files, int from, int count)
    {
        int at = FolderRowIndex(dir);
        if (at < 0) return;
        for (int i = 0; i < count; i++)
        {
            string file = files[from + i];
            if (_sectorRowByKey.ContainsKey(file)) continue;
            SectorDataList.Items.Insert(SectorFileInsertAt(at, file), FileRow(file, depth));
        }
    }

    /// <summary>Puts the pending autofocus file in the folder immediately, before the rest of a large dump arrives.</summary>
    private void PinSectorFocusFile(string dir, int depth, System.Collections.Generic.List<string> files)
    {
        string focus = NormPath(_sectorFocusFile);
        if (focus.Length == 0 || _sectorRowByKey.ContainsKey(focus)) return;
        string parent = NormPath(System.IO.Path.GetDirectoryName(focus) ?? "");
        if (!PathsEqual(parent, dir)) return;
        bool found = false;
        for (int i = 0; i < files.Count; i++)
            if (PathsEqual(files[i], focus)) { found = true; break; }
        if (!found) return;
        int at = FolderRowIndex(dir);
        if (at < 0) return;
        SectorDataList.Items.Insert(SectorFileInsertAt(at, focus), FileRow(focus, depth));
        ReindexSectorRows();
    }

    private int FolderRowIndex(string dir)
    {
        if (_sectorRowByKey.TryGetValue(NormPath(dir), out int at)) return at;
        for (int i = 0; i < SectorDataList.Items.Count; i++)
            if (SectorDataList.Items[i] is EyeRow row && PathsEqual(row.Key, dir)) return i;
        return -1;
    }

    private int SectorFileInsertAt(int folderAt, string file)
    {
        int depth = SectorDataList.Items[folderAt] is EyeRow folder ? folder.Depth : 0;
        string name = System.IO.Path.GetFileName(file);
        int i = folderAt + 1;
        while (i < SectorDataList.Items.Count && SectorDataList.Items[i] is EyeRow child && child.Depth > depth)
        {
            if (child.Depth == depth + 1 && child.Mode == EyeRow.Kind.SourceFile
                && string.Compare(System.IO.Path.GetFileName(child.Key), name, StringComparison.OrdinalIgnoreCase) > 0)
                return i;
            i++;
        }
        return i;
    }

    private int FolderChildEnd(int at)
    {
        int depth = SectorDataList.Items[at] is EyeRow folder ? folder.Depth : 0;
        int i = at + 1;
        while (i < SectorDataList.Items.Count && SectorDataList.Items[i] is EyeRow child && child.Depth > depth)
            i++;
        return i;
    }

    private EyeRow FileRow(string file, int depth)
    {
        string name = System.IO.Path.GetFileName(file);
        string shown = SectorShownName(file);
        bool twist = CanExpandSectorFile(file);
        bool open = twist && _sectorExpanded.Contains(file);
        var row = new EyeRow(shown, file, -1, EyeRow.Kind.SourceFile, false, depth, name, open, twist);
        StampSectorRow(row);
        return row;
    }

    private void ReindexSectorRows()
    {
        _sectorRowByKey.Clear();
        for (int i = 0; i < SectorDataList.Items.Count; i++)
            if (SectorDataList.Items[i] is EyeRow row && row.Key.Length > 0)
                _sectorRowByKey[row.Key] = i;
    }

    private System.Collections.Generic.List<string> ReadSubdirs(string dir)
    {
        try
        {
            return System.IO.Directory.EnumerateDirectories(dir)
                .Select(NormPath)
                .OrderBy(x => System.IO.Path.GetFileName(x), StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch { return new System.Collections.Generic.List<string>(); }
    }

    /// <summary>Opens every folder above a file, including a flat SysDyn dump, so the file row can be focused.</summary>
    private void RevealSectorFile(string file, bool select = true)
    {
        string? root = _sectorTreeRoot;
        string norm = NormPath(file);
        if (string.IsNullOrEmpty(root) || norm.Length == 0) return;
        if (!IsUnderPath(norm, root) && !PathsEqual(norm, root))
        {
            EnsureStemMap();
            if (_sectorStemFolder.TryGetValue(SourceStem(file), out var home) && home.Length > 0)
            {
                string joined = NormPath(System.IO.Path.Combine(home, System.IO.Path.GetFileName(norm.Length > 0 ? norm : file)));
                if (!PathsEqual(joined, norm)) RevealSectorFile(joined, select);
                else if (select) SelectSectorKey(home);
            }
            return;
        }
        var chain = new System.Collections.Generic.List<string>();
        string? dir = System.IO.Path.GetDirectoryName(norm);
        int guard = 0;
        while (!string.IsNullOrEmpty(dir) && guard++ < 16)
        {
            string n = NormPath(dir);
            if (!PathsEqual(n, root) && !IsUnderPath(n, root)) break;
            chain.Add(n);
            if (PathsEqual(n, root)) break;
            dir = System.IO.Path.GetDirectoryName(n);
        }
        chain.Reverse();
        for (int i = 0; i < chain.Count; i++)
        {
            string folder = chain[i];
            if (_sectorExpanded.Contains(folder)) continue;
            _sectorExpanded.Add(folder);
            if (!_sectorRowByKey.TryGetValue(folder, out int at)) continue;
            if (SectorDataList.Items[at] is EyeRow row) row.SetOpen(true);
            ExpandSectorChildren(folder, at);
            try { SectorDataList.ScrollIntoView(SectorDataList.Items[at]); } catch { }
        }
        if (!select) return;
        if (SelectSectorKey(norm)) return;
        if (_sectorFocusGuid.Length != 32) _sectorFocusFile = norm;
        SelectSectorKey(System.IO.Path.GetDirectoryName(norm) ?? "");
    }

    /// <summary>Selects the file once its row exists. An entity focus waits until that file's payload lists the guid.</summary>
    private void SettleSectorFocus()
    {
        if (_sectorFocusGuid.Length == 32)
        {
            TryFocusSectorEntity();
            return;
        }
        string file = _sectorFocusFile;
        if (file.Length == 0) return;
        if (!SelectSectorKey(file)) return;
        _sectorFocusFile = "";
        _sectorFocusGuid = "";
    }

    private int LooseSceneCount()
    {
        if (SectorStatsCacheMatchesCurrentScene()) return _sectorLooseCountCache;
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return 0;
        int n = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            string name = System.IO.Path.GetFileName(scene.Items[i].SourceFile ?? "");
            if (name.Length == 0
                || name.Equals("unassigned.node", StringComparison.OrdinalIgnoreCase)
                || name.Equals("unassigned.lrentdat", StringComparison.OrdinalIgnoreCase))
                n++;
        }
        return n;
    }

    private void FocusPickedEntity(int sceneIndex)
    {
        if (!_sectorTreeReady) RebuildSectorTree();
        var scene = MeshViewport.CurrentScene;
        if (scene == null || sceneIndex < 0 || sceneIndex >= scene.Items.Count) return;
        var it = scene.Items[sceneIndex];
        string raw = it.SourceFile ?? "";
        if (string.IsNullOrWhiteSpace(raw)) return;
        string leaf = System.IO.Path.GetFileName(raw);
        if (leaf.Equals("unassigned.node", StringComparison.OrdinalIgnoreCase)
            || leaf.Equals("unassigned.lrentdat", StringComparison.OrdinalIgnoreCase))
            return;
        if (!System.IO.Path.IsPathRooted(raw)) return;
        string file = SectorTreeFile(raw);
        if (file.Length == 0) return;
        _sectorFocusFile = file;
        _sectorFocusGuid = SceneIds.Norm(it.Guid);
        bool componentMode = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Alt) != 0;
        if (!componentMode && IsActorFamily(it) && _sectorFocusGuid.Length == 32)
        {
            var layer = OpenNpcFile(raw);
            if (layer != null && layer.Index.TryGetValue(_sectorFocusGuid, out int at) && at >= 0)
            {
                int owner = layer.LogicalIndex(at);
                if (layer.IsNpc(owner))
                    _sectorFocusGuid = SceneIds.Norm(Hex16(layer.File.Ents[owner].Guid));
            }
        }
        ShowSectorDataTab();
        bool entity = _sectorFocusGuid.Length == 32 && CanExpandSectorFile(file);
        RevealSectorFile(file, select: !entity);
        if (entity) TryFocusSectorEntity();
    }

    private void ShowSectorDataTab()
    {
        try
        {
            if (TabSectorData.Parent is System.Windows.Controls.TabControl host && !ReferenceEquals(host.SelectedItem, TabSectorData))
                host.SelectedItem = TabSectorData;
        }
        catch { }
    }

    private string SectorTreeFile(string file)
    {
        string norm = NormPath(file);
        string root = _sectorTreeRoot ?? "";
        if (norm.Length == 0) return "";
        if (root.Length == 0 || IsUnderPath(norm, root) || PathsEqual(norm, root)) return norm;
        EnsureStemMap();
        if (_sectorStemFolder.TryGetValue(SourceStem(file), out var home) && home.Length > 0)
        {
            string joined = NormPath(System.IO.Path.Combine(home, System.IO.Path.GetFileName(norm)));
            if (joined.Length > 0 && System.IO.File.Exists(joined)) return joined;
        }
        return norm;
    }

    private void TryFocusSectorEntity()
    {
        string file = _sectorFocusFile;
        string guid = _sectorFocusGuid;
        if (file.Length == 0 || guid.Length != 32) return;
        if (!_sectorRowByKey.TryGetValue(file, out int fileRow) || fileRow < 0 || fileRow >= SectorDataList.Items.Count)
            return;
        if (!_sectorExpanded.Contains(file))
        {
            _sectorExpanded.Add(file);
            if (SectorDataList.Items[fileRow] is EyeRow parent) parent.SetOpen(true);
            BeginPayload(file);
        }
        if (!_payloadCache.TryGetValue(file, out var rows) || rows == null) return;

        // Payload entities can be nested under logical parent entities. Resolve
        // the complete path, expand each ancestor, then select the actual record.
        var entityPath = new System.Collections.Generic.List<PayloadRow>();
        if (!TryFindPayloadPath(rows, guid, entityPath) || entityPath.Count == 0)
        {
            SelectSectorKey(file);
            _sectorFocusFile = "";
            _sectorFocusGuid = "";
            return;
        }

        for (int depth = 0; depth < entityPath.Count - 1; depth++)
        {
            int sourceIndex = entityPath[depth].SourceIndex;
            string ancestorKey = file + "\u001f" + sourceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!_sectorRowByKey.TryGetValue(ancestorKey, out int ancestorAt)
                || ancestorAt < 0 || ancestorAt >= SectorDataList.Items.Count
                || SectorDataList.Items[ancestorAt] is not EyeRow ancestor)
                return;
            if (!ancestor.Open) TogglePayloadEntityGroup(ancestor);
        }

        int targetSourceIndex = entityPath[^1].SourceIndex;
        string rowKey = file + "\u001f" + targetSourceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!_sectorRowByKey.TryGetValue(rowKey, out int row) || row < 0 || row >= SectorDataList.Items.Count)
            return;
        _sectorFocusFile = "";
        _sectorFocusGuid = "";
        if (SectorDataList.SelectedIndex != row) SectorDataList.SelectedIndex = row;
        CenterListIndex(SectorDataList, row);
    }

    private static bool TryFindPayloadPath(
        IEnumerable<PayloadRow> rows, string guid, List<PayloadRow> path)
    {
        foreach (PayloadRow rec in rows)
        {
            if (rec == null) continue;
            string g = SceneIds.Norm(rec.Guid);
            string alt = SceneIds.Norm(rec.AltGuid);
            if ((g.Length == 32 && string.Equals(g, guid, StringComparison.OrdinalIgnoreCase))
                || (alt.Length == 32 && string.Equals(alt, guid, StringComparison.OrdinalIgnoreCase)))
            {
                path.Add(rec);
                return true;
            }

            if (rec.Children.Count == 0) continue;
            path.Add(rec);
            if (TryFindPayloadPath(rec.Children, guid, path)) return true;
            path.RemoveAt(path.Count - 1);
        }
        return false;
    }

    private bool SelectSectorKey(string key)
    {
        key = NormPath(key);
        if (key.Length == 0 || !_sectorRowByKey.TryGetValue(key, out int row)) return false;
        if (row < 0 || row >= SectorDataList.Items.Count) return false;
        SectorDataList.SelectedIndex = row;
        try { SectorDataList.ScrollIntoView(SectorDataList.SelectedItem); } catch { }
        return true;
    }

    private void RebuildSectorTree()
    {
        if (_listsHeld) return;
        string? keep = (SectorDataList.SelectedItem as EyeRow)?.Key;
        if (!string.IsNullOrEmpty(_rawProjectDir))
        {
            _sectorTreeRoot = NormPath(_rawProjectDir);
            SectorDataList.Items.Clear();
            _sectorRowByKey.Clear();
            _sectorTreeReady = true;
            string world = SectorStamp.WorldDirectory(_sectorTreeRoot ?? "");
            bool listed = world.Length > 0 && SectorStamp.ListsSectors(world);
            if (listed)
            {
                string worldKey = NormPath(world);
                _sectorExpanded.Add(worldKey);
                var rawStats = CollectSectorStats();
                AppendSectorDir(worldKey, 0, rawStats.files, rawStats.dirs);
            }
            int loose = LooseSceneCount();
            if (!listed || loose > 0)
            {
                string looseKey = "loose:" + (_sectorTreeRoot ?? "");
                SectorDataList.Items.Add(new EyeRow("unassigned (viewport: " + loose + ")", looseKey, -1, EyeRow.Kind.Folder, false, 0, "unassigned (viewport)", false));
                if (looseKey.Length > 0) _sectorRowByKey[looseKey] = SectorDataList.Items.Count - 1;
            }
            if (!string.IsNullOrEmpty(keep))
            {
                string keepKey = keep.StartsWith("loose:", StringComparison.OrdinalIgnoreCase) ? keep : NormPath(keep);
                if (_sectorRowByKey.TryGetValue(keepKey, out int kept))
                {
                    SectorDataList.SelectedIndex = kept;
                    try { SectorDataList.ScrollIntoView(SectorDataList.SelectedItem); } catch { }
                }
            }
            return;
        }
        string? root = string.IsNullOrEmpty(_projectDir) ? null : _projectDir;
        _sectorTreeRoot = string.IsNullOrEmpty(root) ? null : NormPath(root);
        SectorDataList.Items.Clear();
        _sectorRowByKey.Clear();
        if (string.IsNullOrEmpty(_sectorTreeRoot) || !System.IO.Directory.Exists(_sectorTreeRoot))
        {
            _sectorTreeReady = true;
            SectorDataList.Items.Add(new EyeRow("No project", "", -1, EyeRow.Kind.Folder, false));
            return;
        }
        if (!_sectorRootOpened)
        {
            _sectorExpanded.Add(_sectorTreeRoot);
            _sectorRootOpened = true;
        }
        var stats = CollectSectorStats();
        _sectorTreeReady = true;
        AppendSectorDir(_sectorTreeRoot, 0, stats.files, stats.dirs);
        if (!string.IsNullOrEmpty(keep) && _sectorRowByKey.TryGetValue(NormPath(keep), out int at))
        {
            SectorDataList.SelectedIndex = at;
            try { SectorDataList.ScrollIntoView(SectorDataList.SelectedItem); } catch { }
        }
    }

    private void AnnotateSectorRows()
    {
        if (_listsHeld) return;
        if (!_sectorTreeReady)
        {
            RebuildSectorTree();
            return;
        }
        var stats = CollectSectorStats();
        _sectorStatFiles = stats.files;
        _sectorStatDirs = stats.dirs;
        foreach (var obj in SectorDataList.Items)
            if (obj is EyeRow row) StampSectorRow(row);
    }

    private void AnnotateSectorRowsForSources(System.Collections.Generic.IEnumerable<string?> sources)
    {
        if (_listsHeld) return;
        if (!_sectorTreeReady)
        {
            RebuildSectorTree();
            return;
        }

        EnsureSectorStatsCache();
        var rows = new System.Collections.Generic.HashSet<int>();
        foreach (string? source in sources)
        {
            string key = NormPath(source);
            if (key.Length == 0) continue;

            if (_sectorRowByKey.TryGetValue(key, out int fileRow))
                rows.Add(fileRow);

            string? parent = System.IO.Path.GetDirectoryName(key);
            int guard = 0;
            while (!string.IsNullOrEmpty(parent) && guard++ < 16)
            {
                string dir = NormPath(parent);
                if (_sectorRowByKey.TryGetValue(dir, out int dirRow))
                    rows.Add(dirRow);
                if (PathsEqual(dir, _sectorTreeRoot)) break;
                parent = System.IO.Path.GetDirectoryName(dir);
            }
        }

        if (_sectorRowByKey.TryGetValue("loose:" + (_sectorTreeRoot ?? ""), out int looseRow))
            rows.Add(looseRow);

        foreach (int index in rows)
            if ((uint)index < (uint)SectorDataList.Items.Count && SectorDataList.Items[index] is EyeRow row)
                StampSectorRow(row);
    }

    private void StampSectorRow(EyeRow row)
    {
        if (string.IsNullOrEmpty(row.Key)) return;
        if (row.Key.StartsWith("loose:", StringComparison.OrdinalIgnoreCase))
        {
            row.SetLabel("unassigned (viewport: " + LooseSceneCount() + ")");
            MarkAssign(row);
            return;
        }
        if (row.Tag.StartsWith("manifest-", StringComparison.Ordinal))
        {
            // Manifest artifact rows are navigation metadata, not viewport entities.
            row.SetAssign(false);
            return;
        }
        if (row.Mode == EyeRow.Kind.Entity)
        {
            row.SetLabel(string.IsNullOrEmpty(row.Leaf) ? row.Label : row.Leaf);
            MarkAssign(row);
            return;
        }
        var files = _sectorStatFiles;
        var dirs = _sectorStatDirs;
        (int count, int hidden) st = default;
        if (files != null && dirs != null)
        {
            if (row.Mode == EyeRow.Kind.Folder) dirs.TryGetValue(row.Key, out st);
            else
            {
                files.TryGetValue(row.Key, out st);
            }
        }
        string leaf = row.Mode == EyeRow.Kind.Folder
            ? (string.IsNullOrEmpty(row.Leaf) ? System.IO.Path.GetFileName(row.Key) : row.Leaf)
            : SectorShownName(row.Key);
        if (row.Twist) row.SetOpen(_sectorExpanded.Contains(row.Key));
        // The label is disk identity only. Hidden state remains an optional viewport overlay.
        row.SetLabel(leaf);
        row.SetHidden(st.count > 0 && st.hidden == st.count);
        MarkAssign(row);
    }

    private sealed class SectorStatEntry
    {
        public string FileKey = "";
        public string CellKey = "";
        public string[] DirectoryKeys = System.Array.Empty<string>();
        public bool Hidden;
        public bool IsLoose;
    }

    private LoadedScene? _sectorStatsScene;
    private string _sectorStatsRoot = "";
    private bool _sectorStatsReady;
    private int _sectorLooseCountCache;
    private readonly System.Collections.Generic.Dictionary<LoadedScene.Item, SectorStatEntry> _sectorStatsByItem = new();
    private readonly System.Collections.Generic.Dictionary<string, (int count, int hidden)> _sectorStatsFilesCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, (int count, int hidden)> _sectorStatsDirsCache = new(StringComparer.OrdinalIgnoreCase);

    private void InvalidateSectorStatsCache()
    {
        _sectorStatsReady = false;
        _sectorLooseCountCache = 0;
        _sectorStatsScene = null;
        _sectorStatsRoot = "";
        _sectorStatsByItem.Clear();
        _sectorStatsFilesCache.Clear();
        _sectorStatsDirsCache.Clear();
        _sectorStatFiles = null;
        _sectorStatDirs = null;
    }

    private bool SectorStatsCacheMatchesCurrentScene()
        => _sectorStatsReady
            && ReferenceEquals(_sectorStatsScene, MeshViewport.CurrentScene)
            && string.Equals(_sectorStatsRoot, NormPath(_sectorTreeRoot), StringComparison.OrdinalIgnoreCase);

    private void EnsureSectorStatsCache()
    {
        var scene = MeshViewport.CurrentScene;
        string root = NormPath(_sectorTreeRoot);
        if (_sectorStatsReady && ReferenceEquals(_sectorStatsScene, scene)
            && string.Equals(_sectorStatsRoot, root, StringComparison.OrdinalIgnoreCase))
            return;

        _sectorStatsByItem.Clear();
        _sectorStatsFilesCache.Clear();
        _sectorStatsDirsCache.Clear();
        _sectorLooseCountCache = 0;
        _sectorStatsScene = scene;
        _sectorStatsRoot = root;
        _sectorStatsReady = true;
        _sectorStatFiles = _sectorStatsFilesCache;
        _sectorStatDirs = _sectorStatsDirsCache;
        if (scene == null) return;

        EnsureStemMap();
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (item != null) AddSectorStatItemCore(item);
        }
    }

    private SectorStatEntry BuildSectorStatEntry(LoadedScene.Item item)
    {
        var entry = new SectorStatEntry { Hidden = item.Hidden };
        string file = NormPath(item.SourceFile);
        string sourceLeaf = System.IO.Path.GetFileName(item.SourceFile ?? "");
        entry.IsLoose = sourceLeaf.Length == 0
            || sourceLeaf.Equals("unassigned.node", StringComparison.OrdinalIgnoreCase)
            || sourceLeaf.Equals("unassigned.lrentdat", StringComparison.OrdinalIgnoreCase);
        if (file.Length == 0) return entry;

        string? walk = null;
        if (System.IO.Path.IsPathRooted(file))
        {
            entry.FileKey = file;
            walk = System.IO.Path.GetDirectoryName(file);
        }
        if (walk == null)
        {
            string stem = SourceStem(item.SourceFile);
            if (stem.Length > 0 && _sectorStemFolder.TryGetValue(stem, out var home)) walk = home;
        }

        string cell = CellKey(item.SourceFile);
        if (cell.Length > 0) entry.CellKey = "cell:" + cell;
        string root = _sectorStatsRoot;
        if (root.Length == 0 || string.IsNullOrEmpty(walk)) return entry;

        var dirs = new List<string>(8);
        int guard = 0;
        while (!string.IsNullOrEmpty(walk) && guard++ < 16)
        {
            string key = NormPath(walk);
            if (!PathsEqual(key, root) && !IsUnderPath(key, root)) break;
            dirs.Add(key);
            if (PathsEqual(key, root)) break;
            walk = System.IO.Path.GetDirectoryName(key);
        }
        entry.DirectoryKeys = dirs.ToArray();
        return entry;
    }

    private static void ChangeSectorStatCount(
        Dictionary<string, (int count, int hidden)> target, string key, bool hidden, int delta)
    {
        if (string.IsNullOrEmpty(key)) return;
        target.TryGetValue(key, out var current);
        int count = current.count + delta;
        int hiddenCount = current.hidden + (hidden ? delta : 0);
        if (count <= 0) { target.Remove(key); return; }
        target[key] = (count, Math.Clamp(hiddenCount, 0, count));
    }

    private void ApplySectorStatEntry(LoadedScene.Item item, SectorStatEntry entry, int delta)
    {
        if (entry.IsLoose) _sectorLooseCountCache = System.Math.Max(0, _sectorLooseCountCache + delta);
        ChangeSectorStatCount(_sectorStatsFilesCache, entry.FileKey, entry.Hidden, delta);
        ChangeSectorStatCount(_sectorStatsFilesCache, entry.CellKey, entry.Hidden, delta);
        foreach (string key in entry.DirectoryKeys)
            ChangeSectorStatCount(_sectorStatsDirsCache, key, entry.Hidden, delta);

    }

    private void AddSectorStatItemCore(LoadedScene.Item item)
    {
        if (_sectorStatsByItem.ContainsKey(item)) RemoveSectorStatItemCore(item);
        var entry = BuildSectorStatEntry(item);
        _sectorStatsByItem[item] = entry;
        ApplySectorStatEntry(item, entry, 1);
    }

    private void RemoveSectorStatItemCore(LoadedScene.Item item)
    {
        if (!_sectorStatsByItem.TryGetValue(item, out var entry)) return;
        _sectorStatsByItem.Remove(item);
        ApplySectorStatEntry(item, entry, -1);
    }

    private void AddSectorStatItem(LoadedScene.Item item)
    {
        NoteViewportStatAdded(item);
        if (SectorStatsCacheMatchesCurrentScene()) AddSectorStatItemCore(item);
    }

    private void RemoveSectorStatItem(LoadedScene.Item item)
    {
        NoteViewportStatRemoved(item);
        if (SectorStatsCacheMatchesCurrentScene()) RemoveSectorStatItemCore(item);
    }

    private void UpdateSectorStatItem(LoadedScene.Item item)
    {
        if (!SectorStatsCacheMatchesCurrentScene()) return;
        RemoveSectorStatItemCore(item);
        AddSectorStatItemCore(item);
    }

    private (Dictionary<string, (int count, int hidden)> files, Dictionary<string, (int count, int hidden)> dirs) CollectSectorStats()
    {
        EnsureSectorStatsCache();
        return (_sectorStatsFilesCache, _sectorStatsDirsCache);
    }

    private void AppendSectorDir(string dir, int depth, System.Collections.Generic.Dictionary<string, (int count, int hidden)> files, System.Collections.Generic.Dictionary<string, (int count, int hidden)> dirs)
    {
        string key = NormPath(dir);
        if (key.Length == 0 || !System.IO.Directory.Exists(key)) return;
        bool open = _sectorExpanded.Contains(key);
        dirs.TryGetValue(key, out var st);
        string leaf = System.IO.Path.GetFileName(key);
        if (string.IsNullOrEmpty(leaf)) leaf = key;
        // Counts belong to the optional viewport overlay, not the disk inventory.
        var folderRow = new EyeRow(leaf, key, -1, EyeRow.Kind.Folder, st.count > 0 && st.hidden == st.count, depth, leaf, open);
        MarkAssign(folderRow);
        SectorDataList.Items.Add(folderRow);
        _sectorRowByKey[key] = SectorDataList.Items.Count - 1;
        if (!open) return;
        int child = depth + 1;
        System.Collections.Generic.List<string> subs;
        try
        {
            subs = System.IO.Directory.EnumerateDirectories(key)
                .OrderBy(x => System.IO.Path.GetFileName(x), StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch { return; }
        for (int i = 0; i < subs.Count; i++)
            AppendSectorDir(subs[i], child, files, dirs);
        System.Collections.Generic.List<string> listed;
        try
        {
            listed = System.IO.Directory.EnumerateFiles(key)
                .Where(ShowInSectorTree)
                .OrderBy(x => System.IO.Path.GetFileName(x), StringComparer.OrdinalIgnoreCase)
                .Take(12001)
                .ToList();
        }
        catch { return; }
        if (listed.Count > 12000)
        {
            listed.RemoveAt(listed.Count - 1);
            Log("Sector tree: showing 12000 files in " + leaf);
        }
        for (int i = 0; i < listed.Count; i++)
        {
            string file = NormPath(listed[i]);
            files.TryGetValue(file, out var fs);
            string name = System.IO.Path.GetFileName(file);
            string shown = SectorShownName(file);
            // A file row names the source file. Do not append scene-derived entity counts.
            bool twist = CanExpandSectorFile(file);
            bool fileOpen = twist && _sectorExpanded.Contains(file);
            var fileRow = new EyeRow(shown, file, -1, EyeRow.Kind.SourceFile, fs.count > 0 && fs.hidden == fs.count, child, name, fileOpen, twist);
            MarkAssign(fileRow);
            SectorDataList.Items.Add(fileRow);
            _sectorRowByKey[file] = SectorDataList.Items.Count - 1;
            if (fileOpen) BeginPayload(file);
        }
    }

    private bool ShowInSectorTree(string path)
    {
        // .secdat is represented by its layer summary on the sector folder row,
        // not as a second standalone file node. Other passport files remain
        // optionally visible through the user toggle.
        if (System.IO.Path.GetExtension(path).Equals(".secdat", StringComparison.OrdinalIgnoreCase))
            return false;
        if (_hideSectorPassports && IsSectorPassport(path)) return false;
        return IsSectorTreeFile(path);
    }

    private string SectorManifestSummary(string folder)
    {
        try
        {
            var manifests = System.IO.Directory.EnumerateFiles(folder, "*.secdat", System.IO.SearchOption.TopDirectoryOnly).ToList();
            if (manifests.Count == 0) return "";
            var nodeNames = new System.Collections.Generic.List<string>();
            var lrentNames = new System.Collections.Generic.List<string>();
            foreach (string manifest in manifests)
            {
                var data = GenomeWorldEditor.Dx11.Formats.World.SecDat.Read(System.IO.File.ReadAllBytes(manifest));
                foreach (var item in data.NodeFiles)
                {
                    string stem = SourceStem(item);
                    if (stem.Length > 0) nodeNames.Add(stem + ".node");
                }
                foreach (var item in data.LrentdatFiles)
                {
                    string stem = SourceStem(item);
                    if (stem.Length > 0) lrentNames.Add(stem + ".lrentdat");
                }
            }

            string Format(string label, System.Collections.Generic.List<string> names)
            {
                if (names.Count == 0) return label + ": —";
                string visible = string.Join(", ", names.Take(3));
                if (names.Count > 3) visible += " +" + (names.Count - 3);
                return label + ": " + visible;
            }

            return Format("NODE", nodeNames) + "   |   " + Format("LRENTDAT", lrentNames);
        }
        catch (Exception ex)
        {
            Log("Sector Data: could not read sector manifest for " + System.IO.Path.GetFileName(folder) + ": " + ex.Message);
            return "SECDAT: unreadable";
        }
    }

    private static bool CanExpandSectorFile(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext == ".node" || ext == ".lrentdat" || ext == ".secdat";
    }

    private static bool IsSectorTreeFile(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext == ".node" || ext == ".lrentdat" || ext == ".lrent"
            || ext == ".sec" || ext == ".secdat" || ext == ".lrgeo" || ext == ".lrgeodat";
    }

    private static string NormPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            if (!System.IO.Path.IsPathRooted(path)) return path.Trim();
            return System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
        }
        catch { return path.Trim().TrimEnd('\\', '/'); }
    }

    private static bool PathsEqual(string? a, string? b) =>
        string.Equals(NormPath(a), NormPath(b), StringComparison.OrdinalIgnoreCase);

    private static bool IsUnderPath(string? path, string? root)
    {
        string p = NormPath(path);
        string r = NormPath(root);
        if (p.Length == 0 || r.Length == 0) return false;
        return p.StartsWith(r + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSectorPayload(string? path)
    {
        string ext = System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
        return ext == ".node" || ext == ".lrentdat" || ext == ".secdat";
    }

    private void FocusSectorScope(EyeRow row)
    {
        try
        {
            if (_activeTab != "world") SetMainTab("world");
            FrameSectorRow(row);
        }
        catch (Exception ex) { Log("Sector view error: " + ex.Message); }
    }

    /// <summary>Every finite ContextBox named by this sector's .secdat, in that folder only. Each door is one gray dashed volume.</summary>
    private void ShowSectorDoors(string path)
    {
        string? dir = System.IO.Path.GetDirectoryName(path);
        string secdat = path;
        if (path.EndsWith(".sec", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(dir))
            {
                MeshViewport.ClearVolumes();
                Log("Sector doors: " + System.IO.Path.GetFileName(path) + " has no folder.");
                return;
            }
            secdat = System.IO.Path.Combine(dir, System.IO.Path.GetFileNameWithoutExtension(path) + ".secdat");
        }
        if (string.IsNullOrEmpty(dir) || !System.IO.File.Exists(secdat))
        {
            MeshViewport.ClearVolumes();
            Log("Sector doors: " + System.IO.Path.GetFileName(path) + " has no secdat, so there is no door list.");
            return;
        }
        var stems = ReadStems(secdat);
        var boxes = new System.Collections.Generic.List<MeshViewport.SectorVolume>(stems.Count);
        int skipped = 0;
        foreach (var stem in stems)
        {
            string dat = System.IO.Path.Combine(dir, stem + ".lrgeodat");
            if (!System.IO.File.Exists(dat)) continue;
            var foot = WorldProxyImportService.TryReadContextBox(dat);
            if (foot == null) { skipped++; continue; }
            var f = foot.Value;
            float floor = f.HasUp ? f.MinUp : MeshViewport.SectorPlaneY();
            float ceil = f.HasUp ? f.MaxUp : floor;
            boxes.Add(new MeshViewport.SectorVolume(f.MinX, f.MaxX, f.MinZ, f.MaxZ, floor, ceil, f.HasUp));
        }
        MeshViewport.SetVolumes(boxes.ToArray());
        string name = System.IO.Path.GetFileName(secdat);
        if (boxes.Count == 0)
        {
            Log("Sector doors: " + name + " has no ContextBox. This sector has no dashed door.");
            return;
        }
        string miss = skipped > 0 ? " " + skipped.ToString() + " file" + (skipped == 1 ? "" : "s") + " had no finite box." : "";
        if (boxes.Count == 1)
        {
            var v = boxes[0];
            string up = v.HasUp ? ", " + ((v.MaxUp - v.MinUp) / 100f).ToString("0.#") + " m up" : ", flat";
            Log("Sector " + name + ": 1 door, " + ((v.MaxEast - v.MinEast) / 100f).ToString("0.#") + " m east by " + ((v.MaxNorth - v.MinNorth) / 100f).ToString("0.#") + " m north" + up + "." + miss);
            return;
        }
        Log("Sector " + name + ": " + boxes.Count + " doors." + miss);
    }

    private void FrameSectorDoors()
    {
        var vols = MeshViewport.Volumes;
        if (vols.Length == 0 || vols.Length > 48) return;
        float minX = float.MaxValue, minN = float.MaxValue, minU = float.MaxValue;
        float maxX = float.MinValue, maxN = float.MinValue, maxU = float.MinValue;
        for (int i = 0; i < vols.Length; i++)
        {
            var v = vols[i];
            if (v.MinEast < minX) minX = v.MinEast;
            if (v.MaxEast > maxX) maxX = v.MaxEast;
            if (v.MinNorth < minN) minN = v.MinNorth;
            if (v.MaxNorth > maxN) maxN = v.MaxNorth;
            if (v.MinUp < minU) minU = v.MinUp;
            if (v.MaxUp > maxU) maxU = v.MaxUp;
        }
        float span = MathF.Max(maxX - minX, MathF.Max(maxN - minN, maxU - minU));
        float dist = MathF.Max(8000f, span * 1.6f);
        if (dist > 120000f) dist = 120000f;
        if (_flyMode) SetFlyMode(false);
        _camera.Target = new Vector3((minX + maxX) * 0.5f, (minN + maxN) * 0.5f, (minU + maxU) * 0.5f);
        _camera.Distance = dist;
        _camera.Yaw = MathF.PI * 0.5f + 0.55f;
        _camera.Pitch = 0.38f;
    }

    private bool FrameSectorRow(EyeRow row)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || string.IsNullOrEmpty(row.Key)) return false;
        var min = new System.Numerics.Vector3(float.MaxValue);
        var max = new System.Numerics.Vector3(float.MinValue);
        int n = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it.Terrain || it.Water) continue;
            if (!RowHits(it, row)) continue;
            float r = it.WorldRadius;
            if (!(r > 1f) || float.IsNaN(r)) r = 200f;
            var c = it.WorldCenter;
            min = System.Numerics.Vector3.Min(min, c - new System.Numerics.Vector3(r));
            max = System.Numerics.Vector3.Max(max, c + new System.Numerics.Vector3(r));
            n++;
        }
        if (n == 0)
        {
            Log("Sector view: no scene objects in " + System.IO.Path.GetFileName(row.Key));
            return false;
        }
        var center = (min + max) * 0.5f;
        float radius = (max - min).Length() * 0.5f;
        if (radius < 100f) radius = 100f;
        float dist = radius * 2.2f;
        if (dist < 400f) dist = 400f;
        if (dist > 120000f) dist = 120000f;
        if (_flyMode) SetFlyMode(false);
        _camera.Target = center;
        _camera.Distance = dist;
        Log("Sector view: " + n + " objects, " + System.IO.Path.GetFileName(row.Key));
        return true;
    }

    private void ShowOnlySector(EyeRow row)
    {
        var scene = MeshViewport.CurrentScene;
        string key = NormPath(row.Key);
        if (scene == null || key.Length == 0)
        {
            Log("Show only this: no scene");
            return;
        }
        if (_soloPrevHidden != null) ShowAllWorld();
        var prev = new System.Collections.Generic.Dictionary<LoadedScene.Item, bool>();
        int kept = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it.Terrain || it.Water) continue;
            prev[it] = it.Hidden;
            if (RowHits(it, row)) kept++;
            else
            {
                it.Hidden = true;
                UpdateSectorStatItem(it);
            }
        }
        _soloPrevHidden = prev;
        _soloSectorKey = key;
        RefreshSoloEyes(scene);
        Log("Show only this: " + System.IO.Path.GetFileName(key) + ", kept " + kept);
    }

    private void ShowAllWorld()
    {
        var scene = MeshViewport.CurrentScene;
        if (_soloPrevHidden != null)
        {
            foreach (var kv in _soloPrevHidden)
            {
                kv.Key.Hidden = kv.Value;
                UpdateSectorStatItem(kv.Key);
            }
        }
        _soloPrevHidden = null;
        _soloSectorKey = null;
        if (scene != null) RefreshSoloEyes(scene);
        Log("Show all world");
    }

    private void RefreshSoloEyes(LoadedScene scene)
    {
        SyncEyeGlyphs(scene);
        AnnotateSectorRows();
        int[] ids = MeshViewport.SelectedIndices();
        bool visible = false;
        for (int n = 0; n < ids.Length; n++)
        {
            int i = ids[n];
            if ((uint)i < (uint)scene.Items.Count && !scene.Items[i].Hidden) { visible = true; break; }
        }
        if (!visible)
        {
            MeshViewport.Select(-1);
            SyncSelectionPanels(-1);
        }
    }

    private bool RowHits(LoadedScene.Item it, EyeRow row) =>
        row.Mode == EyeRow.Kind.Folder ? ItemInFolder(it, row.Key) : ItemMatchesFile(it, row.Key);

    private bool ItemMatchesFile(LoadedScene.Item it, string key)
    {
        string src = it.SourceFile ?? "";
        if (src.Length == 0 || key.Length == 0) return false;
        if (PathsEqual(src, key)) return true;
        var names = SmallSectorNames(key);
        if (names == null) return false;
        string a = SourceStem(src);
        return a.Length > 0 && names.Contains(a);
    }

    private bool ItemInFolder(LoadedScene.Item it, string folder)
    {
        string src = it.SourceFile ?? "";
        if (src.Length == 0 || folder.Length == 0) return false;
        string full = NormPath(src);
        if (IsUnderPath(full, folder) || PathsEqual(full, folder) || PathsEqual(System.IO.Path.GetDirectoryName(full), folder))
            return true;
        if (System.IO.Path.IsPathRooted(full)) return false;
        EnsureStemMap();
        string stem = SourceStem(src);
        if (stem.Length == 0 || !_sectorStemFolder.TryGetValue(stem, out var home)) return false;
        return PathsEqual(home, folder) || IsUnderPath(home, folder);
    }

    private static readonly System.Text.RegularExpressions.Regex CellTokenRx = new(
        @"_x(-?\d+)y(-?\d+)z(-?\d+)_CStat",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled);

    private static string CellKey(string? path)
    {
        var m = CellTokenRx.Match(System.IO.Path.GetFileName(path ?? ""));
        return m.Success ? m.Groups[1].Value + ":" + m.Groups[3].Value : "";
    }

    private static string SectorShownName(string? path)
    {
        string name = System.IO.Path.GetFileName(path ?? "");
        if (string.IsNullOrEmpty(name)) return path ?? "";
        string ext = System.IO.Path.GetExtension(name);
        if (ext.Length == 0) return name;
        string stem = System.IO.Path.GetFileNameWithoutExtension(name);
        if (stem.Length == 0) return name;
        string? dir = System.IO.Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(dir)) return stem;
        int n = 0;
        if (System.IO.File.Exists(System.IO.Path.Combine(dir, stem + ".sec"))) n++;
        if (System.IO.File.Exists(System.IO.Path.Combine(dir, stem + ".secdat"))) n++;
        if (System.IO.File.Exists(System.IO.Path.Combine(dir, stem + ".lrent"))) n++;
        if (System.IO.File.Exists(System.IO.Path.Combine(dir, stem + ".lrentdat"))) n++;
        if (System.IO.File.Exists(System.IO.Path.Combine(dir, stem + ".node"))) n++;
        if (System.IO.File.Exists(System.IO.Path.Combine(dir, stem + ".lrgeo"))) n++;
        if (System.IO.File.Exists(System.IO.Path.Combine(dir, stem + ".lrgeodat"))) n++;
        return n > 1 ? name : stem;
    }

    private static string SourceStem(string? path)
    {
        string name = System.IO.Path.GetFileName(path ?? "");
        if (string.IsNullOrEmpty(name)) name = (path ?? "").Trim();
        string stem = System.IO.Path.GetFileNameWithoutExtension(name);
        return string.IsNullOrEmpty(stem) ? name : stem;
    }

    private static bool IsIndexExt(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext == ".sec" || ext == ".secdat" || ext == ".lrent";
    }

    private void EnsureStemMap()
    {
        if (_sectorStemsReady) return;
        _sectorStemsReady = true;
        if (!string.IsNullOrEmpty(_rawProjectDir)) return;
        string root = _sectorTreeRoot ?? "";
        if (root.Length == 0 || !System.IO.Directory.Exists(root)) return;
        try
        {
            foreach (var sec in System.IO.Directory.EnumerateFiles(root, "*.secdat", System.IO.SearchOption.AllDirectories))
            {
                string home = NormPath(System.IO.Path.GetDirectoryName(sec) ?? "");
                if (home.Length == 0) continue;
                foreach (var stem in ReadStems(sec))
                    _sectorStemFolder[stem] = home;
            }
        }
        catch (Exception ex)
        {
            Log("Sector Data: failed to enumerate .secdat indexes under " + root + ": " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private System.Collections.Generic.HashSet<string> ReadStems(string secdat)
    {
        string key = NormPath(secdat);
        if (_secNameCache.TryGetValue(key, out var cached)) return cached;
        var set = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var sec = GenomeWorldEditor.Dx11.Formats.World.SecDat.Read(System.IO.File.ReadAllBytes(key));
            foreach (var n in sec.NodeFiles)
            {
                string stem = SourceStem(n);
                if (stem.Length > 0) set.Add(stem);
            }
            foreach (var n in sec.LrentdatFiles)
            {
                string stem = SourceStem(n);
                if (stem.Length > 0) set.Add(stem);
            }
        }
        catch (Exception ex)
        {
            Log("Sector Data: failed to parse index " + key + ": " + ex.GetType().Name + ": " + ex.Message);
        }
        _secNameCache[key] = set;
        return set;
    }

    private System.Collections.Generic.HashSet<string>? SmallSectorNames(string path)
    {
        if (!IsIndexExt(path)) return null;
        string sec = path;
        if (!path.EndsWith(".secdat", StringComparison.OrdinalIgnoreCase))
        {
            string? dir = System.IO.Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir)) return null;
            sec = System.IO.Path.Combine(dir, System.IO.Path.GetFileNameWithoutExtension(path) + ".secdat");
        }
        if (!System.IO.File.Exists(sec)) return null;
        var set = ReadStems(sec);
        if (set.Count == 0 || set.Count > 48) return null;
        return set;
    }

    private sealed class PayloadRow
    {
        public string Label = "";
        public bool ManifestArtifact;
        public bool ManifestFound;
        public bool ManifestInvalid;
        public string ManifestError = "";
        public string ManifestRole = "";
        public int ManifestOrdinal = -1;
        public string ManifestStem = "";
        public string ArtifactPath = "";
        public string Guid = "";
        public string AltGuid = "";
        public string SourceGuid = "";
        public float X, Y, Z;
        public bool HasPos;
        public bool IsNavZone;
        public int PropertySetCount;
        public string PropertySetNames = "";
        public string PropertySetDetails = "";
        public string ReadWarning = "";
        public int SourceIndex = -1;
        public readonly System.Collections.Generic.List<PayloadRow> Children = new();
    }

    private void ToggleSectorPayload(string key)
    {
        string n = NormPath(key);
        if (n.Length == 0) return;
        bool opening = _sectorExpanded.Add(n);
        if (!opening) _sectorExpanded.Remove(n);
        if (!_sectorRowByKey.TryGetValue(n, out int at) || at < 0 || at >= SectorDataList.Items.Count)
        {
            RebuildSectorTree();
            return;
        }
        if (SectorDataList.Items[at] is EyeRow row) row.SetOpen(opening);
        if (opening) BeginPayload(n);
        else CollapseSectorChildren(at);
        SectorDataList.SelectedIndex = at;
        try { SectorDataList.ScrollIntoView(SectorDataList.Items[at]); } catch { }
    }

    private void ResumeOpenPayloads()
    {
        for (int i = 0; i < SectorDataList.Items.Count; i++)
        {
            if (SectorDataList.Items[i] is not EyeRow row || row.Mode != EyeRow.Kind.SourceFile || !row.Open) continue;
            if (_sectorExpanded.Contains(row.Key)) BeginPayload(row.Key);
        }
    }

    private void RevealAssigned(string file)
    {
        string key = NormPath(file);
        if (key.Length == 0) return;
        InvalidatePayloadRead(key);
        _sectorExpanded.Add(key);
        AnnotateSectorRowsForSources(new[] { key });
        if (!_sectorRowByKey.TryGetValue(key, out int at) || at < 0 || at >= SectorDataList.Items.Count) return;
        if (SectorDataList.Items[at] is EyeRow row) row.SetOpen(true);
        CollapseSectorChildren(at);
        BeginPayload(key);
        if (_sectorRowByKey.TryGetValue(key, out at) && at >= 0 && at < SectorDataList.Items.Count)
            SectorDataList.SelectedIndex = at;
    }

    private void NoteSectorTouch(string? source)
    {
        _sectorTouched.Add(NormPath(source));
        if (!_sectorTouchHold) FlushSectorTouch();
    }

    private void HoldSectorTouch() { _sectorTouchHold = true; }

    private void ReleaseSectorTouch()
    {
        _sectorTouchHold = false;
        FlushSectorTouch();
    }

    private void FlushSectorTouch()
    {
        if (_sectorTouched.Count == 0) return;
        var keys = new string[_sectorTouched.Count];
        _sectorTouched.CopyTo(keys);
        _sectorTouched.Clear();
        if (_listsHeld) return;
        AnnotateSectorRowsForSources(keys);
        for (int i = 0; i < keys.Length; i++) RefreshOpenPayload(keys[i]);
    }

    private int CurrentPayloadReadGen(string key)
    {
        return _payloadReadGen.TryGetValue(key, out int gen) ? gen : 0;
    }

    private void InvalidatePayloadRead(string key)
    {
        if (key.Length == 0) return;
        _payloadCache.Remove(key);
        _payloadLoading.Remove(key);
        _payloadReadGen[key] = CurrentPayloadReadGen(key) + 1;
    }

    private void RefreshOpenPayload(string? source)
    {
        string key = NormPath(source);
        if (key.Length == 0) return;
        InvalidatePayloadRead(key);
        if (!_sectorExpanded.Contains(key)) return;
        if (!_sectorRowByKey.TryGetValue(key, out int at) || at < 0 || at >= SectorDataList.Items.Count) return;
        CollapseSectorChildren(at);
        BeginPayload(key);
    }

    private void RefreshSectorPayload(string? source)
    {
        string key = NormPath(source);
        if (key.Length == 0) return;
        InvalidatePayloadRead(key);
        if (!_sectorTreeReady) RebuildSectorTree();
        RevealSectorFile(key, select: false);
        _sectorExpanded.Add(key);
        if (!_sectorRowByKey.TryGetValue(key, out int at) || at < 0 || at >= SectorDataList.Items.Count)
        {
            if (_sectorFocusGuid.Length != 32) _sectorFocusFile = key;
            return;
        }
        if (SectorDataList.Items[at] is EyeRow row) row.SetOpen(true);
        CollapseSectorChildren(at);
        BeginPayload(key);
        try { SectorDataList.ScrollIntoView(SectorDataList.Items[at]); } catch { }
    }

    private void RefreshSavedSectorPayloads(System.Collections.Generic.IEnumerable<string> files)
    {
        if (files == null) return;
        foreach (string path in files)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".lrentdat" && ext != ".node" && ext != ".secdat") continue;
            RefreshOpenPayload(path);
        }
    }

    private void BeginPayload(string file)
    {
        string key = NormPath(file);
        if (key.Length == 0 || !_sectorExpanded.Contains(key)) return;
        if (!_sectorRowByKey.TryGetValue(key, out int at) || at < 0 || at >= SectorDataList.Items.Count) return;
        if (SectorDataList.Items[at] is not EyeRow parent) return;
        int next = at + 1;
        if (next < SectorDataList.Items.Count && SectorDataList.Items[next] is EyeRow child && child.Depth > parent.Depth)
            return;
        if (_payloadCache.TryGetValue(key, out var cached))
        {
            PumpPayload(key, 0);
            return;
        }
        if (!_payloadLoading.Add(key)) return;
        int readGen = CurrentPayloadReadGen(key);
        try
        {
            if (new System.IO.FileInfo(key).Length > 1000000)
                Log("Reading " + System.IO.Path.GetFileName(key) + "...");
        }
        catch { }
        System.Threading.Tasks.Task.Run(() =>
        {
            PayloadRow[] rows = ReadPayloadRows(key);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (CurrentPayloadReadGen(key) != readGen)
                {
                    _payloadLoading.Remove(key);
                    if (_sectorExpanded.Contains(key)) BeginPayload(key);
                    return;
                }
                _payloadLoading.Remove(key);
                // Sector Data is a disk-authoritative inspection view. Do not merge
                // unsaved scene/session objects into the parsed file tree: they are not
                // present in the selected source file until a successful save.
                _payloadCache[key] = rows;
                string payloadExt = System.IO.Path.GetExtension(key);
                if (payloadExt.Equals(".secdat", StringComparison.OrdinalIgnoreCase))
                    Log(System.IO.Path.GetFileName(key) + ": manifest layer stems=" +
                        rows.Count(r => r.ManifestArtifact && r.ManifestRole.EndsWith("header", StringComparison.OrdinalIgnoreCase))
                            .ToString(System.Globalization.CultureInfo.InvariantCulture));
                else if (payloadExt.Equals(".node", StringComparison.OrdinalIgnoreCase)
                    || payloadExt.Equals(".lrentdat", StringComparison.OrdinalIgnoreCase))
                    Log(System.IO.Path.GetFileName(key) + ": " + DescribePayloadRead(rows));
                if (!_sectorExpanded.Contains(key)) return;
                PumpPayload(key, 0);
            }));
        });
    }

    private void PumpPayload(string file, int cursor)
    {
        string key = NormPath(file);
        if (!_sectorExpanded.Contains(key) || !_payloadCache.TryGetValue(key, out var rows)) return;
        if (!_sectorRowByKey.TryGetValue(key, out int at) || at < 0 || at >= SectorDataList.Items.Count) return;
        if (SectorDataList.Items[at] is not EyeRow parent) return;
        if (cursor == 0)
        {
            int peek = at + 1;
            if (peek < SectorDataList.Items.Count && SectorDataList.Items[peek] is EyeRow already && already.Depth > parent.Depth)
                return;
        }
        if (rows.Length == 0)
        {
            string emptyExt = System.IO.Path.GetExtension(key);
            if (!emptyExt.Equals(".lrentdat", StringComparison.OrdinalIgnoreCase))
                rows = new[] { new PayloadRow { Label = emptyExt.Equals(".lrent", StringComparison.OrdinalIgnoreCase) ? "(stub)" : "(empty)" } };
        }
        int depth = parent.Depth + 1;
        int end = FolderChildEnd(at);
        int inserted = 0;
        int take = Math.Min(300, rows.Length - cursor);
        if (take < 0) take = 0;
        for (int i = 0; i < take; i++)
        {
            PayloadRow rec = rows[cursor + i];
            int sourceIndex = rec.SourceIndex >= 0 ? rec.SourceIndex : cursor + i;
            if (rec.ManifestArtifact)
            {
                if (_hideSectorPassports
                    && (rec.ManifestRole.EndsWith("header", StringComparison.OrdinalIgnoreCase)))
                    continue;
                bool invalid = rec.ManifestInvalid;
                bool exists = !invalid && rec.ManifestFound && System.IO.File.Exists(rec.ArtifactPath);
                string artifactName = invalid ? rec.ManifestStem : System.IO.Path.GetFileName(rec.ArtifactPath);
                string label = invalid
                    ? "[Invalid] " + rec.ManifestRole + ": " + artifactName
                    : exists ? artifactName : "[Missing] " + artifactName;
                string rowKey = key + "\u001fmanifest-artifact\u001f" + sourceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
                bool spatialAssociation = rec.ManifestRole.Equals("Spatial entity payload", StringComparison.OrdinalIgnoreCase);
                string detail = (spatialAssociation ? "Retail same-stem spatial entity association" : "SECDAT " + rec.ManifestRole + " layer")
                    + "\nManifest list ordinal: " + rec.ManifestOrdinal.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + "\nOriginal stem: " + rec.ManifestStem
                    + "\nArtifact: " + (invalid ? "(not resolved)" : rec.ArtifactPath)
                    + "\nResolution: " + (invalid ? "Invalid manifest stem: " + rec.ManifestError : exists ? "Resolved (exact sibling)" : "Missing (exact sibling not found)");
                var artifactRow = new EyeRow(label, rowKey, -1,
                    EyeRow.Kind.Entity, false, depth, rec.ArtifactPath, false, false,
                    invalid ? "manifest-invalid" : exists ? "manifest-artifact" : "manifest-missing", detail);
                MarkAssign(artifactRow);
                SectorDataList.Items.Insert(end + inserted++, artifactRow);
                continue;
            }

            string entityLabel = string.IsNullOrWhiteSpace(rec.Label) ? "(unnamed)" : rec.Label;
            string entityKey = key + "\u001f" + sourceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            SectorDataList.Items.Insert(end + inserted++, new EyeRow(entityLabel, entityKey, -1, EyeRow.Kind.Entity, false, depth, entityLabel, false, rec.Children.Count > 0, rec.Guid, rec.PropertySetDetails));
        }
        ReindexSectorRows();
        TryFocusSectorEntity();
        int next = cursor + take;
        if (next < rows.Length)
            Dispatcher.BeginInvoke(new Action(() => PumpPayload(key, next)), System.Windows.Threading.DispatcherPriority.Background);
        else
            AppendPendingSceneAssignments(key, depth, rows);
    }

    /// <summary>
    /// Shows scene-only assignments separately from parsed NODE/LRENTDAT records.
    /// A pending row disappears automatically after a successful save because its
    /// GUID is then present in the disk-authoritative payload read.
    /// </summary>
    private void AppendPendingSceneAssignments(string file, int depth, PayloadRow[] diskRows)
    {
        string key = NormPath(file);
        if (key.Length == 0) return;
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return;

        var persisted = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < diskRows.Length; i++)
        {
            string guid = SceneIds.Norm(diskRows[i].Guid);
            if (guid.Length == 32) persisted.Add(guid);
        }

        if (!_sectorRowByKey.TryGetValue(key, out int parentAt) || parentAt < 0 || parentAt >= SectorDataList.Items.Count) return;
        int insertAt = FolderChildEnd(parentAt);
        int added = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (item == null || item.ViewportOnly || item.Water || !item.Inserted || !PathsEqual(item.SourceFile, key))
                continue;
            string guid = SceneIds.Norm(item.Guid);
            if (guid.Length != 32 || persisted.Contains(guid)) continue;

            string mesh = System.IO.Path.GetFileName(item.Mesh?.SourceName ?? item.Name ?? "static object");
            string label = "[Pending save] " + mesh;
            string detail = "SESSION ASSIGNMENT — NOT YET CONFIRMED ON DISK"
                + "\nTarget file: " + key
                + "\nGUID: " + guid
                + "\nThis object is assigned to this sector in the current editor session. It becomes a normal NODE entry only after Save world writes it successfully.";
            var pendingRow = new EyeRow(label,
                key + "\u001fscene-pending\u001f" + guid,
                -1, EyeRow.Kind.Entity, false, depth, label, false, false, guid, detail);
            MarkAssign(pendingRow);
            SectorDataList.Items.Insert(insertAt++, pendingRow);
            added++;
        }

        if (added > 0)
        {
            ReindexSectorRows();
            Log("Sector Data: " + added + " assigned object(s) pending save in " + System.IO.Path.GetFileName(key) + ".");
        }
    }

    private static PayloadRow[] ReadPayloadRows(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        try
        {
            if (ext == ".secdat")
            {
                var sec = GenomeWorldEditor.Dx11.Formats.World.SecDat.Read(System.IO.File.ReadAllBytes(path));
                var list = new System.Collections.Generic.List<PayloadRow>(
                    2 * (sec.NodeFiles.Count + sec.LrentdatFiles.Count) + sec.NodeFiles.Count);
                string directory = System.IO.Path.GetDirectoryName(path) ?? "";
                void AddManifestArtifacts(string role, System.Collections.Generic.IList<string> stems,
                    string headerExt, string dataExt, string spatialEntityExt = "")
                {
                    for (int i = 0; i < stems.Count; i++)
                    {
                        string stem = stems[i] ?? "";
                        bool invalid = string.IsNullOrEmpty(stem)
                            || stem == "." || stem == ".."
                            || stem.IndexOfAny(new[] { '\\', '/', ':', '\0' }) >= 0
                            || System.IO.Path.IsPathRooted(stem)
                            || !string.Equals(System.IO.Path.GetFileName(stem), stem, StringComparison.Ordinal);
                        string error = invalid ? "Expected a plain relative layer stem without path separators, drive syntax, or traversal segments." : "";
                        void AddArtifact(string artifactRole, string extension)
                        {
                            string artifact = invalid ? "" : System.IO.Path.Combine(directory, stem + extension);
                            list.Add(new PayloadRow
                            {
                                Label = invalid ? "[Invalid] " + artifactRole + ": " + stem : System.IO.Path.GetFileName(artifact),
                                ManifestArtifact = true,
                                ManifestFound = !invalid && System.IO.File.Exists(artifact),
                                ManifestInvalid = invalid,
                                ManifestError = error,
                                ManifestRole = artifactRole,
                                ManifestOrdinal = i,
                                ManifestStem = stem,
                                ArtifactPath = artifact
                            });
                        }

                        AddArtifact(role + " header", headerExt);
                        AddArtifact(role + " data", dataExt);
                        if (!string.IsNullOrEmpty(spatialEntityExt))
                            AddArtifact("Spatial entity payload", spatialEntityExt);
                    }
                }
                // Retail gCSector loads the first list as DynamicLayer (.lrent)
                // and the second as GeometryLayer (.lrgeo). Their data files are
                // separate siblings; legacy SecDat field names are not extensions.
                // Retail ReadNodes later opens the same-stem .node spatial-entity
                // payload from the geometry spatial context. It is an association,
                // not a third entry in the SECDAT list; resolve only the exact sibling.
                AddManifestArtifacts("Dynamic", sec.LrentdatFiles, ".lrent", ".lrentdat");
                AddManifestArtifacts("Geometry", sec.NodeFiles, ".lrgeo", ".lrgeodat", ".node");
                return list.ToArray();
            }
            if (ext != ".node" && ext != ".lrentdat") return System.Array.Empty<PayloadRow>();
            byte[] data = System.IO.File.ReadAllBytes(path);
            if (ext == ".node" && data.Length >= 2 &&
                System.BitConverter.ToUInt16(data, 0) == 0x1E)
                return ReadUnwrappedNodePayloadRows(data, path);
            var wf = GenomeWorldEditor.Dx11.Formats.World.WorldFile.Open(data, path);
            System.Collections.Generic.List<GenomeWorldEditor.Dx11.Formats.World.LrentdatExtractor.EntityRef>? refs = null;
            string extractorWarning = "";
            if (ext == ".lrentdat" || ext == ".lrent")
            {
                try { refs = GenomeWorldEditor.Dx11.Formats.World.LrentdatExtractor.ExtractRefs(data); }
                catch (Exception ex) { refs = null; extractorWarning = "LrentdatExtractor: " + ex.GetType().Name + ": " + ex.Message; }
            }
            var refsByGuid = new System.Collections.Generic.Dictionary<string, LrentdatExtractor.EntityRef>(StringComparer.OrdinalIgnoreCase);
            var duplicateRefGuids = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (refs != null)
            {
                for (int ri = 0; ri < refs.Count; ri++)
                {
                    string refGuid = refs[ri].Guid ?? "";
                    if (refGuid.Length != 32) continue;
                    if (!refsByGuid.TryAdd(refGuid, refs[ri])) duplicateRefGuids.Add(refGuid);
                }
                foreach (string duplicate in duplicateRefGuids) refsByGuid.Remove(duplicate);
            }

            var allRows = new PayloadRow[wf.Ents.Count];
            var parentGuids = new string[wf.Ents.Count];
            for (int i = 0; i < wf.Ents.Count; i++)
            {
                var e = wf.Ents[i];
                string wfGuid = GuidHex(e.Guid);
                string guid = wfGuid;
                float[]? mat = e.World;
                // Resolve extractor metadata by identity, never by ordinal. Duplicate
                // extractor GUIDs are deliberately excluded from the lookup.
                if (wfGuid.Length == 32 && refsByGuid.TryGetValue(wfGuid, out var er))
                {
                    if (er.WorldMatrix != null && er.WorldMatrix.Length >= 16) mat = er.WorldMatrix;
                }
                var rec = new PayloadRow
                {
                    Label = string.IsNullOrWhiteSpace(e.Name) ? "(unnamed)" : e.Name,
                    IsNavZone = e.Classes != null && e.Classes.Contains("gCNavZone_PS"),
                    PropertySetCount = e.Classes?.Count ?? 0,
                    PropertySetNames = e.Classes == null ? "" : string.Join("\n", e.Classes),
                    Guid = guid,
                    SourceGuid = wfGuid,
                    SourceIndex = i,
                    ReadWarning = extractorWarning,
                    AltGuid = guid.Length == 32 && wfGuid.Length == 32 && !string.Equals(guid, wfGuid, StringComparison.OrdinalIgnoreCase) ? wfGuid : ""
                };
                if (TryRenderOrigin(mat, out float x, out float y, out float z))
                {
                    rec.X = x;
                    rec.Y = y;
                    rec.Z = z;
                    rec.HasPos = true;
                }
                allRows[i] = rec;
                var body = wf.BodyOf(i);
                parentGuids[i] = body.HasEntityParent ? GuidHex(body.ParentGuid) : "";
                var detail = new System.Text.StringBuilder();
                detail.Append("Source file: ").Append(System.IO.Path.GetFileName(path));
                detail.Append("\nSource entity ordinal: ").Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                detail.Append("\nEntity GUID: ").Append(guid);
                if (body.HasEntityParent)
                    detail.Append("\nParent: ").Append(body.ParentName).Append(" [").Append(GuidHex(body.ParentGuid)).Append("]");
                else
                    detail.Append("\nParent: <root in this file>");
                detail.Append("\nDisablePatch: ").Append(body.DisablePatch ? "true" : "false");
                detail.Append("\nCreator stamp: ").Append(body.HasEntityCreatorStamp ? Convert.ToHexString(body.EntityCreatorStamp) : "<absent>");
                detail.Append("\nOuter creator stamp: ").Append(body.HasOuterCreatorStamp ? Convert.ToHexString(body.OuterCreatorStamp) : "<absent>");
                detail.Append("\nProperty Sets: ").Append(body.Classes.Count);
                if (!string.IsNullOrEmpty(extractorWarning))
                    detail.Append("\nWARNING: ").Append(extractorWarning);
                for (int ci = 0; ci < body.Classes.Count; ci++)
                {
                    var cls = body.Classes[ci];
                    detail.Append("\n\n[").Append(cls.Name).Append("] (").Append(cls.Fields.Count).Append(" fields)");
                    for (int fi = 0; fi < cls.Fields.Count; fi++)
                    {
                        var field = cls.Fields[fi];
                        detail.Append("\n  ").Append(field.Name).Append(" : ").Append(field.Type)
                            .Append(" [").Append(field.ValueKind).Append(", offset=").Append(field.DataOffset)
                            .Append(", size=").Append(field.DataSize).Append("]");
                        if (!string.IsNullOrWhiteSpace(field.Text))
                            detail.Append(" = ").Append(field.Text);
                        if (field.ProxyReference != null)
                        {
                            var proxy = field.ProxyReference;
                            detail.Append("\n    Proxy: ").Append(proxy.Kind)
                                .Append(", valid=").Append(proxy.IsValid)
                                .Append(", null=").Append(proxy.IsNull)
                                .Append(", resolution=").Append(proxy.ResolutionStatus);
                            if (!proxy.IsNull && proxy.GuidBytes != null)
                                detail.Append(", target GUID=").Append(proxy.GuidHex);
                            if (proxy.OpaqueTail != null && proxy.OpaqueTail.Length > 0)
                            {
                                detail.Append(", tail=");
                                for (int ti = 0; ti < proxy.OpaqueTail.Length; ti++)
                                    detail.Append(proxy.OpaqueTail[ti].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
                            }
                        }
                        if (field.ProxyArray != null)
                        {
                            detail.Append("\n    Proxy array: ").Append(field.ProxyArray.Kind)
                                .Append(", count=").Append(field.ProxyArray.Items.Length);
                            int proxyLimit = Math.Min(12, field.ProxyArray.Items.Length);
                            for (int pi = 0; pi < proxyLimit; pi++)
                            {
                                var item = field.ProxyArray.Items[pi];
                                detail.Append("\n      [").Append(pi).Append("] ").Append(item.GuidHex)
                                    .Append(" (").Append(item.ResolutionStatus).Append(")");
                            }
                            if (field.ProxyArray.Items.Length > proxyLimit)
                                detail.Append("\n      … ").Append(field.ProxyArray.Items.Length - proxyLimit).Append(" more");
                        }
                        if (field.RawData != null && field.RawData.Length > 0
                            && field.ProxyReference == null && field.ProxyArray == null)
                        {
                            detail.Append(" | RAW ");
                            int preview = Math.Min(24, field.RawData.Length);
                            for (int ri = 0; ri < preview; ri++)
                                detail.Append(field.RawData[ri].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
                            if (field.RawData.Length > preview) detail.Append("…");
                            detail.Append(" (").Append(field.RawData.Length).Append(" bytes)");
                        }
                    }
                }
                allRows[i].PropertySetDetails = detail.ToString();
            }

            // Parent links refer to the GUID stored in the original WorldFile record.
            // LrentdatExtractor may expose a different externally indexed GUID, so keep
            // that as an alias for selection but never use it to reconstruct parentage.
            var uniqueByGuid = new System.Collections.Generic.Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var duplicateGuids = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allRows.Length; i++)
            {
                string guid = allRows[i].SourceGuid ?? "";
                if (guid.Length != 32) continue;
                if (!uniqueByGuid.TryAdd(guid, i)) duplicateGuids.Add(guid);
            }
            var parentOf = new int[allRows.Length];
            for (int i = 0; i < parentOf.Length; i++) parentOf[i] = -1;
            for (int i = 0; i < allRows.Length; i++)
            {
                string parentGuid = parentGuids[i] ?? "";
                if (parentGuid.Length != 32 || duplicateGuids.Contains(parentGuid)) continue;
                if (uniqueByGuid.TryGetValue(parentGuid, out int parentIndex) && parentIndex != i)
                    parentOf[i] = parentIndex;
            }

            // Malformed parent cycles must not make an entire connected component vanish.
            // Break each cycle deterministically at its lowest original entity ordinal.
            var completed = new bool[allRows.Length];
            for (int start = 0; start < allRows.Length; start++)
            {
                if (completed[start]) continue;
                var pathNodes = new System.Collections.Generic.List<int>();
                var local = new System.Collections.Generic.Dictionary<int, int>();
                int at = start;
                while (at >= 0 && !completed[at])
                {
                    if (local.TryGetValue(at, out int cycleStart))
                    {
                        int root = pathNodes[cycleStart];
                        for (int p = cycleStart + 1; p < pathNodes.Count; p++)
                            if (pathNodes[p] < root) root = pathNodes[p];
                        parentOf[root] = -1;
                        break;
                    }
                    local.Add(at, pathNodes.Count);
                    pathNodes.Add(at);
                    at = parentOf[at];
                }
                for (int p = 0; p < pathNodes.Count; p++) completed[pathNodes[p]] = true;
            }

            var isChild = new bool[allRows.Length];
            for (int i = 0; i < allRows.Length; i++)
            {
                int parentIndex = parentOf[i];
                if (parentIndex < 0) continue;
                allRows[parentIndex].Children.Add(allRows[i]);
                isChild[i] = true;
            }
            var roots = new System.Collections.Generic.List<PayloadRow>(allRows.Length);
            for (int i = 0; i < allRows.Length; i++)
                if (!isChild[i]) roots.Add(allRows[i]);
            return roots.ToArray();
        }
        catch (Exception ex) { return new[] { new PayloadRow { Label = "(read error: " + ex.Message + ")" } }; }
    }

    private static PayloadRow[] ReadUnwrappedNodePayloadRows(byte[] data, string path)
    {
        var parsed = GenomeWorldEditor.Dx11.Formats.World.UnwrappedNodeFile.Read(data, path);
        var allRows = new PayloadRow[parsed.Entities.Count];
        for (int i = 0; i < parsed.Entities.Count; i++)
        {
            var entity = parsed.Entities[i];
            string guid = Convert.ToHexString(entity.Guid);
            var classNames = entity.PropertySets.Select(x => x.Name).ToArray();
            var rec = new PayloadRow
            {
                Label = string.IsNullOrWhiteSpace(entity.Name) ? "(unnamed)" : entity.Name,
                IsNavZone = classNames.Contains("gCNavZone_PS", StringComparer.Ordinal),
                PropertySetCount = classNames.Length,
                PropertySetNames = string.Join("\n", classNames),
                Guid = guid,
                SourceGuid = guid,
                SourceIndex = entity.Index
            };
            if (TryRenderOrigin(entity.WorldMatrix, out float x, out float y, out float z))
            {
                rec.X = x;
                rec.Y = y;
                rec.Z = z;
                rec.HasPos = true;
            }

            var detail = new System.Text.StringBuilder();
            detail.Append("Source file: ").Append(System.IO.Path.GetFileName(path));
            detail.Append("\nFormat: unwrapped NODE 0x1E (read-only)");
            detail.Append("\nSource entity ordinal: ").Append(entity.Index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            detail.Append("\nEntity GUID: ").Append(guid);
            detail.Append("\nInner version: 0x").Append(entity.InnerVersion.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            detail.Append("\nProperty Sets: ").Append(entity.PropertySets.Count);
            detail.Append("\nWorld matrix: ").Append(string.Join(", ", entity.WorldMatrix.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
            detail.Append("\nLocal matrix: ").Append(string.Join(", ", entity.LocalMatrix.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))));
            if (entity.ExtraValue.HasValue)
                detail.Append("\nOpaque extra I32: ").Append(entity.ExtraValue.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            for (int ci = 0; ci < entity.PropertySets.Count; ci++)
            {
                var cls = entity.PropertySets[ci];
                detail.Append("\n\n[").Append(cls.Name).Append("] (").Append(cls.Properties.Count).Append(" fields)");
                for (int fi = 0; fi < cls.Properties.Count; fi++)
                {
                    var field = cls.Properties[fi];
                    detail.Append("\n  ").Append(field.Name).Append(" : ").Append(field.Type)
                        .Append(" [flags=0x").Append(field.Flags.ToString("X4", System.Globalization.CultureInfo.InvariantCulture))
                        .Append(", size=").Append(field.RawData.Length).Append("] RAW ");
                    int preview = Math.Min(24, field.RawData.Length);
                    for (int ri = 0; ri < preview; ri++)
                        detail.Append(field.RawData[ri].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
                    if (field.RawData.Length > preview) detail.Append("…");
                }
                if (cls.OpaqueTail.Length > 0)
                    detail.Append("\n  Opaque class tail: ").Append(cls.OpaqueTail.Length).Append(" bytes");
            }
            detail.Append("\nRaw entity record: ").Append(entity.RawRecord.Length).Append(" bytes");
            rec.PropertySetDetails = detail.ToString();
            allRows[i] = rec;
        }

        var parentOf = new int[allRows.Length];
        for (int i = 0; i < parentOf.Length; i++) parentOf[i] = -1;
        var isChild = new bool[allRows.Length];
        foreach (var link in parsed.Links)
        {
            if (link.Parent < 0 || link.Child < 0 ||
                link.Parent >= allRows.Length || link.Child >= allRows.Length ||
                link.Parent == link.Child || parentOf[link.Child] >= 0)
                continue;
            parentOf[link.Child] = link.Parent;
            isChild[link.Child] = true;
        }

        // Break malformed cycles deterministically before building the UI tree.
        for (int start = 0; start < parentOf.Length; start++)
        {
            var seen = new System.Collections.Generic.Dictionary<int, int>();
            var chain = new System.Collections.Generic.List<int>();
            int at = start;
            while (at >= 0)
            {
                if (seen.TryGetValue(at, out int cycleAt))
                {
                    int root = chain[cycleAt];
                    for (int k = cycleAt + 1; k < chain.Count; k++)
                        if (chain[k] < root) root = chain[k];
                    parentOf[root] = -1;
                    isChild[root] = false;
                    break;
                }
                seen[at] = chain.Count;
                chain.Add(at);
                at = parentOf[at];
            }
        }

        for (int i = 0; i < allRows.Length; i++)
            if (parentOf[i] >= 0)
                allRows[parentOf[i]].Children.Add(allRows[i]);

        var roots = new System.Collections.Generic.List<PayloadRow>();
        for (int i = 0; i < allRows.Length; i++)
            if (parentOf[i] < 0) roots.Add(allRows[i]);
        return roots.ToArray();
    }

    private static string DescribePayloadRead(PayloadRow[] roots)
    {
        int entities = 0, rootEntities = 0, propertySets = 0, navZones = 0;
        var stack = new System.Collections.Generic.Stack<PayloadRow>();
        if (roots != null)
            for (int i = 0; i < roots.Length; i++) stack.Push(roots[i]);
        while (stack.Count > 0)
        {
            var row = stack.Pop();
            if (row.SourceIndex >= 0)
            {
                entities++;
                if (row.PropertySetCount > 0) propertySets += row.PropertySetCount;
                if (row.IsNavZone) navZones++;
            }
            for (int i = 0; i < row.Children.Count; i++) stack.Push(row.Children[i]);
        }
        if (roots != null)
            for (int i = 0; i < roots.Length; i++)
                if (roots[i].SourceIndex >= 0) rootEntities++;
        int nested = entities - rootEntities;
        return "Sector file index: entities=" + entities.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ", roots=" + rootEntities.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ", nested=" + nested.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ", propertySets=" + propertySets.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ", NavZones=" + navZones.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static PayloadRow? FindPayloadRow(PayloadRow[] roots, int sourceIndex)
    {
        if (roots == null) return null;
        var stack = new System.Collections.Generic.Stack<PayloadRow>();
        for (int i = roots.Length - 1; i >= 0; i--) stack.Push(roots[i]);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current.SourceIndex == sourceIndex) return current;
            for (int i = current.Children.Count - 1; i >= 0; i--) stack.Push(current.Children[i]);
        }
        return null;
    }

    private void TogglePayloadEntityGroup(EyeRow row)
    {
        if (row.Mode != EyeRow.Kind.Entity || !row.Twist) return;
        int at = SectorDataList.Items.IndexOf(row);
        if (at < 0) return;

        bool opening = !row.Open;
        row.SetOpen(opening);
        if (!opening)
        {
            CollapsePayloadEntityChildren(at);
        }
        else
        {
            int cut = row.Key.IndexOf('\u001f');
            if (cut <= 0 || !int.TryParse(row.Key.Substring(cut + 1),
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int index))
                return;
            string file = NormPath(row.Key.Substring(0, cut));
            if (!_payloadCache.TryGetValue(file, out var rows))
                return;
            var entity = FindPayloadRow(rows, index);
            if (entity == null) return;
            var children = entity.Children;
            int insertAt = at + 1;
            foreach (var child in children)
            {
                int childSourceIndex = child.SourceIndex >= 0 ? child.SourceIndex : index;
                string childKey = file + "\u001f" + childSourceIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
                SectorDataList.Items.Insert(insertAt++, new EyeRow(
                    string.IsNullOrWhiteSpace(child.Label) ? "(unnamed)" : child.Label,
                    childKey, -1, EyeRow.Kind.Entity, false, row.Depth + 1,
                    child.Label, false, child.Children.Count > 0, child.Guid, child.PropertySetDetails));
            }
            ReindexSectorRows();
        }

        SectorDataList.SelectedItem = row;
        try { SectorDataList.ScrollIntoView(row); } catch { }
    }

    private void CollapsePayloadEntityChildren(int at)
    {
        if (at < 0 || at >= SectorDataList.Items.Count || SectorDataList.Items[at] is not EyeRow parent)
            return;
        int depth = parent.Depth;
        int i = at + 1;
        while (i < SectorDataList.Items.Count
            && SectorDataList.Items[i] is EyeRow child
            && child.Depth > depth)
            SectorDataList.Items.RemoveAt(i);
        ReindexSectorRows();
    }

    private static string GuidHex(byte[]? guid)
    {
        if (guid == null || guid.Length < 16) return "";
        var sb = new System.Text.StringBuilder(32);
        for (int i = 0; i < 16; i++) sb.Append(guid[i].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static bool TryRenderOrigin(float[]? world, out float x, out float y, out float z)
    {
        x = y = z = 0f;
        if (world == null || world.Length < 16) return false;
        var m = (float[])world.Clone();
        GenomeCoords.ShiftMatrix(m);
        x = m[12];
        y = m[13];
        z = m[14];
        return FiniteCm(x) && FiniteCm(y) && FiniteCm(z);
    }

    private static bool FiniteCm(float v) => !float.IsNaN(v) && !float.IsInfinity(v) && Math.Abs(v) <= 500000f;

    private bool TryPayloadOrigin(EyeRow row, out string parent, out Vector3 origin, out string altGuid)
    {
        parent = "";
        origin = default;
        altGuid = "";
        int cut = row.Key.IndexOf('\u001f');
        if (cut <= 0) return false;
        parent = NormPath(row.Key.Substring(0, cut));
        if (!int.TryParse(row.Key.Substring(cut + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int index))
            return false;
        if (!_payloadCache.TryGetValue(parent, out var rows)) return false;
        var rec = FindPayloadRow(rows, index);
        if (rec == null) return false;
        altGuid = rec.AltGuid ?? "";
        if (!rec.HasPos) return false;
        origin = new Vector3(rec.X, rec.Y, rec.Z);
        return true;
    }

    private void FocusPayloadEntity(EyeRow row)
    {
        var scene = MeshViewport.CurrentScene;
        bool hasOrigin = TryPayloadOrigin(row, out string parent, out Vector3 origin, out string altGuid);
        int hit = scene == null ? -1 : FindPayloadItem(scene, row.Tag, altGuid, parent, origin, hasOrigin);
        if (hit >= 0 && scene != null)
        {
            if (_activeTab != "world") SetMainTab("world");
            if (_flyMode) SetFlyMode(false);
            var it = scene.Items[hit];
            if (it.Hidden)
            {
                it.Hidden = false;
                UpdateSectorStatItem(it);
                try
                {
                    if (SceneMeshesList.Items.Count == scene.Items.Count && SceneMeshesList.Items[hit] is EyeRow eye)
                        eye.SetHidden(false);
                }
                catch { }
            }
            // A logical NPC row may resolve to a visual component for camera focus.
            // Keep the entire NPC selected; explicit component rows remain single selections.
            bool logicalNpc = false;
            var layer = OpenNpcFile(it.SourceFile ?? "");
            string rowGuid = SceneIds.Norm(row.Tag);
            if (layer != null && layer.Index.TryGetValue(rowGuid, out int entityIndex) && entityIndex >= 0)
                logicalNpc = layer.IsNpc(entityIndex);
            if (!logicalNpc || !TrySelectLogicalEntity(scene, hit)) MeshViewport.Select(hit);
            bool wasSyncing = _syncingListSelection;
            _syncingListSelection = true;
            try { SceneMeshesList.SelectedIndex = hit; SceneMeshesList.ScrollIntoView(SceneMeshesList.SelectedItem); }
            finally { _syncingListSelection = wasSyncing; }
            RefreshObjectParams();
            MeshViewport.FocusSelected(_camera);
            Log("Entity view: " + row.Label);
            return;
        }
        if (hasOrigin)
        {
            if (_activeTab != "world") SetMainTab("world");
            if (_flyMode) SetFlyMode(false);
            _camera.Target = origin;
            _camera.Distance = 1500f;
            Log("Entity view: " + row.Label + ", file position");
            return;
        }
        Log("Entity is not in the scene");
    }

    private int FindPayloadItem(LoadedScene scene, string guid, string altGuid, string parent, Vector3 origin, bool hasOrigin)
    {
        string g = SceneIds.Norm(guid);
        string g2 = SceneIds.Norm(altGuid);
        int posHit = -1;
        float posBest = 2500f;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it.Terrain || it.Water) continue;
            if (g.Length == 32 || g2.Length == 32)
            {
                string ig = SceneIds.Norm(it.Guid);
                if (ig.Length == 32 && (ig == g || ig == g2)) return i;
            }
            if (!hasOrigin || parent.Length == 0 || !ItemMatchesFile(it, parent)) continue;
            float dx = it.Transform.M41 - origin.X;
            float dy = it.Transform.M42 - origin.Y;
            float dz = it.Transform.M43 - origin.Z;
            float d2 = dx * dx + dy * dy + dz * dz;
            if (d2 > 2500f) continue;
            if (posHit < 0 || d2 < posBest)
            {
                posBest = d2;
                posHit = i;
            }
        }
        return posHit;
    }

    private void RevealPayloadName(EyeRow row)
    {
        int cut = row.Key.IndexOf('\u001f');
        string parent = cut > 0 ? row.Key.Substring(0, cut) : "";
        string? dir = System.IO.Path.GetDirectoryName(parent);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(row.Leaf)) return;
        string[] exts = { ".node", ".lrentdat", ".lrent", ".sec", ".secdat", ".lrgeo", ".lrgeodat" };
        for (int i = 0; i < exts.Length; i++)
        {
            string cand = row.Leaf.EndsWith(exts[i], StringComparison.OrdinalIgnoreCase)
                ? System.IO.Path.Combine(dir, row.Leaf)
                : System.IO.Path.Combine(dir, row.Leaf + exts[i]);
            if (System.IO.File.Exists(cand))
            {
                RevealSectorFile(cand);
                return;
            }
        }
    }

    private bool _navBusy;
    private bool _navScanned;
    private string _routinePath = "";
    private long _routineStamp;
    private System.Collections.Generic.Dictionary<string, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink> _routines =
        new System.Collections.Generic.Dictionary<string, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink>(System.StringComparer.OrdinalIgnoreCase);

    private void AppendNpcPoints(LoadedScene.Item it)
    {
        if (!TryNpcHome(it, out var home) || home == null || home.Link == null) return;
        string click = it.Name ?? "";
        if (home.Name.Length > 0 && !string.Equals(click, home.Name, System.StringComparison.OrdinalIgnoreCase))
            ObjectParamsList.Items.Add("NPC: " + home.Name);
        if (!string.IsNullOrEmpty(home.Link.Routine))
            ObjectParamsList.Items.Add("Routine: " + home.Link.Routine);
        var owner = FindSceneGuid(home.Guid);
        bool bound = owner != null && (SceneIds.Norm(owner.BindWork).Length == 32 || SceneIds.Norm(owner.BindRelax).Length == 32 || SceneIds.Norm(owner.BindSleep).Length == 32);
        if (bound) ObjectParamsList.Items.Add("FP: stored, save the sector");
        PointLine("Work", BoundGuid(owner == null ? "" : owner.BindWork, home.Link.Work));
        PointLine("Relax", BoundGuid(owner == null ? "" : owner.BindRelax, home.Link.Relax));
        PointLine("Sleep", BoundGuid(owner == null ? "" : owner.BindSleep, home.Link.Sleep));
    }

    private static string BoundGuid(string bind, string fileGuid)
    {
        string g = SceneIds.Norm(bind);
        return g.Length == 32 ? g : fileGuid;
    }

    private System.Collections.Generic.Dictionary<string, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink> RoutinesOf(string path)
    {
        long stamp = 0;
        try { stamp = System.IO.File.GetLastWriteTimeUtc(path).Ticks; } catch { return new(System.StringComparer.OrdinalIgnoreCase); }
        if (!string.Equals(path, _routinePath, System.StringComparison.OrdinalIgnoreCase) || stamp != _routineStamp)
        {
            long len = 0;
            try { len = new System.IO.FileInfo(path).Length; } catch { }
            if (len > 16L * 1024 * 1024)
                Log("NPC: reading navigation " + System.IO.Path.GetFileName(path) + " (" + (len / (1024 * 1024)) + " MB). The first time takes a while.");
            _routinePath = path;
            _routineStamp = stamp;
            _routines = GenomeWorldEditor.Dx11.Formats.World.NavExtract.ReadRoutines(path);
            if (len > 16L * 1024 * 1024 && _routines.Count == 0)
                Log("NPC: navigation in " + System.IO.Path.GetFileName(path) + " did not load. The record still moves with the body if this is an NPC.");
        }
        return _routines;
    }

    private void PointLine(string label, string guid)
    {
        guid = SceneIds.Norm(guid);
        if (guid.Length != 32)
        {
            ObjectParamsList.Items.Add(label + ": none");
            return;
        }
        var fp = FindFree(guid);
        if (fp != null && fp.Matrix != null && fp.Matrix.Length >= 16)
        {
            ObjectParamsList.Items.Add(label + ": " + fp.Name + "  " + fp.Matrix[12].ToString("0") + ", " + fp.Matrix[14].ToString("0") + ", " + fp.Matrix[13].ToString("0") + "  " + System.IO.Path.GetFileName(fp.File ?? ""));
            return;
        }
        var placed = FindSceneGuid(guid);
        if (placed != null)
        {
            var t = placed.Transform;
            ObjectParamsList.Items.Add(label + ": " + (string.IsNullOrEmpty(placed.Name) ? "FreePoint" : placed.Name) + "  " + t.M41.ToString("0") + ", " + t.M42.ToString("0") + ", " + t.M43.ToString("0"));
            return;
        }
        ObjectParamsList.Items.Add(_navScanned ? label + ": no column  " + guid : label + ": " + guid + "  Nav off");
    }

    private GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint? FindFree(string guid)
    {
        for (int i = 0; i < _navPoints.Length; i++)
        {
            var fp = _navPoints[i];
            if (fp != null && string.Equals(fp.Guid, guid, System.StringComparison.OrdinalIgnoreCase)) return fp;
        }
        return null;
    }

    private GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint[] _navPoints = System.Array.Empty<GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint>();
    private GenomeWorldEditor.Dx11.Formats.World.NavExtract.Zone[] _navZones = System.Array.Empty<GenomeWorldEditor.Dx11.Formats.World.NavExtract.Zone>();
    private string _pendingNavZoneGuid = "";
    private string _pendingNavZoneSource = "";
    private Vector3[] _navFill = System.Array.Empty<Vector3>();
    private Vector3[] _navEdges = System.Array.Empty<Vector3>();
    private Vector3[] _navPaths = System.Array.Empty<Vector3>();
    private readonly System.Collections.Generic.List<(Vector3 Min, Vector3 Max)> _navBoxes = new();
    private bool _navClipProxy;
    private enum NavMode { Off, All, Sheet, Points }
    private NavMode _navMode;
    private LoadedMeshData? _freeColumn;
    const float FreeColumnScale = 100f;
    const string FreeTemplate = "FreePoint";

    private void NavMap_Click(object sender, RoutedEventArgs e)
    {
        if (_syncNav) return;
        SetNavMode(_navMode == NavMode.All ? NavMode.Off : NavMode.All);
    }

    private void NavOnlySheet_Click(object sender, RoutedEventArgs e) => SetNavMode(NavMode.Sheet);

    private void NavOnlyPoints_Click(object sender, RoutedEventArgs e) => SetNavMode(NavMode.Points);

    private void SetNavMode(NavMode mode)
    {
        _navMode = mode;
        _syncNav = true;
        BtnNavMap.IsChecked = mode != NavMode.Off;
        _syncNav = false;
        ApplyNavView(false);
    }

    private async System.Threading.Tasks.Task LoadNavFromIndexedFiles(bool publish)
    {
        if (_navBusy) return;
        _navBusy = true;
        Log("Nav: reading indexed nodes...");
        var roots = new System.Collections.Generic.List<string>(_resolver.Roots);
        var indexed = new System.Collections.Generic.List<string>();
        if (_worldIndex != null)
        {
            for (int i = 0; i < _worldIndex.Instances.Count; i++)
                indexed.Add(_worldIndex.Instances[i].FileUri ?? "");
        }
        GenomeWorldEditor.Dx11.Formats.World.NavExtract data;
        try
        {
            data = await System.Threading.Tasks.Task.Run(() => GenomeWorldEditor.Dx11.Formats.World.NavExtract.ReadFiles(CollectNodeFiles(roots, indexed)));
        }
        catch (Exception ex)
        {
            _navBusy = false;
            Log("Nav read error: " + ex.Message);
            return;
        }
        _navBusy = false;
        _navScanned = true;
        _navFill = data.Fill ?? System.Array.Empty<Vector3>();
        _navEdges = data.Edges ?? System.Array.Empty<Vector3>();
        _navPaths = data.Paths ?? System.Array.Empty<Vector3>();
        _navPoints = data.Points ?? System.Array.Empty<GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint>();
        _navZones = data.ZoneRecords ?? System.Array.Empty<GenomeWorldEditor.Dx11.Formats.World.NavExtract.Zone>();
        Log("Nav: " + data.Zones + " zones, " + data.PathCount + " paths, " + data.MarkCount + " freepoints from " + data.Files + " files");
        if (publish) ApplyNavView(true);
        if (_pendingNavZoneGuid.Length == 32)
        {
            string pending = _pendingNavZoneGuid;
            _pendingNavZoneGuid = "";
            var zone = FindNavZone(pending, _pendingNavZoneSource);
            _pendingNavZoneSource = "";
            if (zone != null) FocusNavZone(zone);
            else Log("NavZone " + pending + " was not found in indexed NODE files.");
        }
    }

    private GenomeWorldEditor.Dx11.Formats.World.NavExtract.Zone? FindNavZone(string guid, string source)
    {
        if (guid.Length != 32) return null;
        GenomeWorldEditor.Dx11.Formats.World.NavExtract.Zone? match = null;
        for (int i = 0; i < _navZones.Length; i++)
        {
            var zone = _navZones[i];
            if (zone == null || !string.Equals(zone.Guid, guid, StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(NormPath(zone.File), source, StringComparison.OrdinalIgnoreCase)) continue;
            if (match != null) return null;
            match = zone;
        }
        return match;
    }

    private bool SelectNavZone(EyeRow row)
    {
        string guid = SceneIds.Norm(row.Tag);
        if (guid.Length != 32) return false;
        int cut = row.Key.IndexOf('\u001f');
        if (cut <= 0 || !int.TryParse(row.Key.Substring(cut + 1), out int index)) return false;
        string source = NormPath(row.Key.Substring(0, cut));
        if (!_payloadCache.TryGetValue(source, out var rows)) return false;
        var payload = FindPayloadRow(rows, index);
        if (payload == null || !payload.IsNavZone) return false;
        string sourceGuid = payload.SourceGuid ?? "";
        var zone = FindNavZone(guid, source);
        if (zone == null && sourceGuid.Length == 32)
            zone = FindNavZone(sourceGuid, source);
        if (zone != null)
        {
            FocusNavZone(zone);
            return true;
        }
        if (!_navScanned)
        {
            _pendingNavZoneGuid = sourceGuid.Length == 32 ? sourceGuid : guid;
            _pendingNavZoneSource = source;
            if (!_navBusy) _ = LoadNavFromIndexedFiles(false);
            Log("Reading NavZone polygons for " + row.Label + "...; focusing the source Entity while polygon lookup runs.");
            return false; // Let the caller fall through to FocusPayloadEntity; async scan may later focus the polygon.
        }
        Log("NavZone polygon missing or ambiguous: " + row.Label + " [" + guid + "]; focusing the source Entity instead.");
        return false;
    }

    private void FocusNavZone(GenomeWorldEditor.Dx11.Formats.World.NavExtract.Zone zone)
    {
        var polygon = zone.Polygon;
        if (polygon == null || polygon.Length < 3)
        {
            Log("NavZone " + zone.Name + " has no valid polygon.");
            return;
        }
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = 0; i < polygon.Length; i++)
        {
            min = Vector3.Min(min, polygon[i]);
            max = Vector3.Max(max, polygon[i]);
        }
        var center = (min + max) * 0.5f;
        float radius = (max - min).Length() * 0.5f;
        _camera.Target = center;
        _camera.Distance = Math.Clamp(Math.Max(radius * 3f, 250f), 250f, 12000f);
        if (_flyMode) SetFlyMode(false);
        MeshViewport.SetNavSelection(polygon);
        MeshViewport.NavVisible = true;
        Log("NavZone selected: " + zone.Name + " [" + zone.Guid + "] — " + System.IO.Path.GetFileName(zone.File));
    }

    private void ApplyNavView(bool rebuild)
    {
        bool sheet = _navMode == NavMode.All || _navMode == NavMode.Sheet;
        bool points = _navMode == NavMode.All || _navMode == NavMode.Points;
        if (!_navScanned)
        {
            MeshViewport.NavVisible = false;
            if (_navMode == NavMode.Off || _navBusy) return;
            if (_worldIndex == null || _worldIndex.Instances.Count == 0)
            {
                Log("Nav: appears after Index game Data");
                return;
            }
            _ = LoadNavFromIndexedFiles(true);
            return;
        }
        if (rebuild) RebuildNavBoxes();
        if (rebuild) PublishNav();
        MeshViewport.NavVisible = sheet;
        var scene = MeshViewport.CurrentScene;
        int before = scene?.Items.Count ?? 0;
        if (rebuild && scene != null) DropFreePoints();
        if (points && _navPoints.Length > 0 && MeshViewport.CurrentScene != null) PlaceFreePoints();
        else if (!points) SetFreePointsHidden(true);
        if (points) SetFreePointsHidden(false);
        scene = MeshViewport.CurrentScene;
        if (scene != null && scene.Items.Count != before) RefreshScenePanels();
    }

    private void PublishNav()
    {
        MeshViewport.SetNav(FilterNav(_navFill, 3), FilterNav(_navEdges, 2), FilterNav(_navPaths, 2), System.Array.Empty<Vector3>());
        if (_navBoxes.Count > 0)
            Log("Nav: landscape bboxes " + _navBoxes.Count + ", repeated zones removed");
    }

    private Vector3[] FilterNav(Vector3[] src, int stride)
    {
        if (src == null || src.Length < stride) return System.Array.Empty<Vector3>();
        var dst = new System.Collections.Generic.List<Vector3>(System.Math.Min(src.Length, 65536));
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i + stride <= src.Length; i += stride)
        {
            if (_navBoxes.Count > 0)
            {
                bool inside = true;
                for (int k = 0; k < stride; k++)
                    if (!NavBoxHas(src[i + k])) { inside = false; break; }
                if (!inside) continue;
            }
            int h = 17;
            for (int k = 0; k < stride; k++) h = unchecked(h * 31 + NavQuant(src[i + k]));
            if (!seen.Add(h)) continue;
            for (int k = 0; k < stride; k++) dst.Add(src[i + k]);
        }
        return dst.ToArray();
    }

    private static int NavQuant(Vector3 v)
    {
        int x = (int)System.MathF.Round(v.X);
        int y = (int)System.MathF.Round(v.Y);
        int z = (int)System.MathF.Round(v.Z);
        return unchecked(x * 73856093 ^ y * 19349663 ^ z * 83492791);
    }

    private bool NavBoxHas(Vector3 p)
    {
        for (int i = 0; i < _navBoxes.Count; i++)
        {
            var b = _navBoxes[i];
            if (p.X >= b.Min.X && p.X <= b.Max.X && p.Y >= b.Min.Y && p.Y <= b.Max.Y && p.Z >= b.Min.Z && p.Z <= b.Max.Z)
                return true;
        }
        return false;
    }

    private void RebuildNavBoxes()
    {
        _navBoxes.Clear();
        if (!_navClipProxy || _proxyLandscapePaths.Count == 0) return;
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return;
        var names = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _proxyLandscapePaths.Count; i++)
        {
            string fn = System.IO.Path.GetFileName(_proxyLandscapePaths[i] ?? "");
            if (fn.Length > 0) names.Add(fn);
        }
        bool limited = _landSectors.Count > 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it == null || !it.Terrain) continue;
            string fn = System.IO.Path.GetFileName(it.SourceFile ?? it.Name ?? "");
            if (!names.Contains(fn)) continue;
            if (limited && !_landSectors.ContainsKey(fn)) continue;
            if (!WorldProxyImportService.TryLandscapeRenderAabb(it, out var min, out var max)) continue;
            float dx = max.X - min.X, dy = max.Y - min.Y, dz = max.Z - min.Z;
            const float pad = 20000f;
            if (dx <= dy && dx <= dz) { min.X -= pad; max.X += pad; }
            else if (dy <= dx && dy <= dz) { min.Y -= pad; max.Y += pad; }
            else { min.Z -= pad; max.Z += pad; }
            _navBoxes.Add((min, max));
        }
    }

    private void RefreshNavClip()
    {
        _navClipProxy = _proxyLandscapePaths.Count > 0;
        if (_navScanned) ApplyNavView(true);
    }

    private static System.Collections.Generic.List<string> CollectNodeFiles(System.Collections.Generic.IReadOnlyList<string> roots, System.Collections.Generic.IReadOnlyList<string> indexed)
    {
        var set = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new System.Collections.Generic.List<string>();
        void Add(string? path)
        {
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".node", StringComparison.OrdinalIgnoreCase)) return;
            if (!System.IO.File.Exists(path)) return;
            if (set.Add(path)) list.Add(path);
        }
        for (int r = 0; r < roots.Count; r++)
        {
            string root = roots[r];
            if (!System.IO.Directory.Exists(root)) continue;
            try
            {
                foreach (string path in System.IO.Directory.EnumerateFiles(root, "*.node", System.IO.SearchOption.AllDirectories))
                    Add(path);
            }
            catch { }
        }
        for (int i = 0; i < indexed.Count; i++) Add(indexed[i]);
        return list;
    }

    private void DropFreePoints()
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return;
        for (int i = scene.Items.Count - 1; i >= 0; i--)
        {
            var item = scene.Items[i];
            if (item != null && item.Template == FreeTemplate) RemoveSectorStatItem(item);
        }
        scene.Items.RemoveAll(it => it != null && it.Template == FreeTemplate);
    }

    private void DropNav()
    {
        _navScanned = false;
        _navPoints = System.Array.Empty<GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint>();
        _navZones = System.Array.Empty<GenomeWorldEditor.Dx11.Formats.World.NavExtract.Zone>();
        _pendingNavZoneGuid = "";
        MeshViewport.SetNavSelection(null);
        _navFill = System.Array.Empty<Vector3>();
        _navEdges = System.Array.Empty<Vector3>();
        _navPaths = System.Array.Empty<Vector3>();
        MeshViewport.NavVisible = false;
        MeshViewport.SetNav(System.Array.Empty<Vector3>(), System.Array.Empty<Vector3>(), System.Array.Empty<Vector3>(), System.Array.Empty<Vector3>());
    }

    private void EnsureFreePoints()
    {
        if (!_navScanned || _navPoints.Length == 0) return;
        if (_navMode != NavMode.All && _navMode != NavMode.Points) return;
        if (MeshViewport.CurrentScene == null) return;
        PlaceFreePoints();
    }

    private void SetFreePointsHidden(bool hidden)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it != null && it.Template == FreeTemplate && it.Hidden != hidden)
            {
                it.Hidden = hidden;
                UpdateSectorStatItem(it);
            }
        }
        foreach (var obj in SceneMeshesList.Items)
        {
            if (obj is not EyeRow row || row.Mode != EyeRow.Kind.SceneItem) continue;
            int i = row.SceneIndex;
            if ((uint)i >= (uint)scene.Items.Count) continue;
            var it = scene.Items[i];
            if (it != null && it.Template == FreeTemplate) row.SetHidden(hidden);
        }
    }

    private void PlaceFreePoints()
    {
        if (FreeColumn() == null) return;
        var scene = MeshViewport.CurrentScene ?? new LoadedScene();
        bool fresh = MeshViewport.CurrentScene == null;
        // The previous per-point duplicate check scanned the growing scene list,
        // making a full NavMap/freepoint reveal quadratic on large worlds.
        var knownGuids = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < scene.Items.Count; i++)
        {
            string guid = SceneIds.Norm(scene.Items[i]?.Guid);
            if (guid.Length == 32) knownGuids.Add(guid);
        }
        int added = 0;
        for (int i = 0; i < _navPoints.Length; i++)
        {
            if (!NavPointInView(_navPoints[i])) continue;
            int before = scene.Items.Count;
            int idx = AddFreePoint(scene, _navPoints[i], knownGuids);
            if (idx >= 0 && scene.Items.Count > before) added++;
        }
        if (added == 0 && fresh) return;
        if (fresh) MeshViewport.SetScene(scene);
        else if (added > 0) MeshViewport.NoteSceneGrew();
        if (added > 0) Log("Nav: placed " + added + " freepoints");
    }

    private bool NavPointInView(GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint? fp)
    {
        if (_navBoxes.Count == 0) return true;
        if (fp == null || fp.Matrix == null || fp.Matrix.Length < 16) return false;
        var at = GenomeWorldEditor.Dx11.Formats.Mesh.GenomeCoords.FileToRender(fp.Matrix[12], fp.Matrix[13], fp.Matrix[14]);
        return NavBoxHas(at);
    }

    private int AddFreePoint(LoadedScene scene, GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint? fp,
        System.Collections.Generic.HashSet<string>? knownGuids = null)
    {
        if (fp == null || fp.Matrix == null || fp.Matrix.Length < 16) return -1;
        string g = SceneIds.Norm(fp.Guid);
        if (g.Length != 32) return -1;
        if (knownGuids != null)
        {
            if (!knownGuids.Add(g)) return -1;
        }
        else
        {
            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                if (it != null && SceneIds.Norm(it.Guid) == g) return i;
            }
        }
        var mesh = FreeColumn();
        if (mesh == null) return -1;
        float[] w = (float[])fp.Matrix.Clone();
        GenomeCoords.ShiftMatrix(w);
        var tr = new Matrix4x4(w[0], w[1], w[2], w[3], w[4], w[5], w[6], w[7], w[8], w[9], w[10], w[11], w[12], w[13], w[14], w[15]);
        Vector3 c = Vector3.Transform(mesh.Center, tr);
        if (!float.IsFinite(c.X) || !float.IsFinite(c.Y) || !float.IsFinite(c.Z)) return -1;
        var added = new LoadedScene.Item
        {
            Mesh = mesh,
            Transform = tr,
            OriginalTransform = tr,
            WorldCenter = c,
            OriginalWorldCenter = c,
            WorldRadius = mesh.Radius,
            LocalMin = mesh.LocalMin,
            LocalMax = mesh.LocalMax,
            Name = string.IsNullOrEmpty(fp.Name) ? "FreePoint" : fp.Name,
            SourceFile = fp.File ?? "",
            Guid = g,
            Template = FreeTemplate,
            Kind = LoadedScene.StreamKind.Entity
        };
        scene.Items.Add(added);
        AddSectorStatItem(added);
        return scene.Items.Count - 1;
    }

    private LoadedScene.Item? FreePointTarget(int idx)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene != null && (uint)idx < (uint)scene.Items.Count && IsFreePointTarget(scene.Items[idx]))
            return scene.Items[idx];
        // The keyboard menu has no fresh cursor hit. Use the actor already selected with the left button.
        if (scene != null && (uint)scene.SelectedIndex < (uint)scene.Items.Count && IsFreePointTarget(scene.Items[scene.SelectedIndex]))
            return scene.Items[scene.SelectedIndex];
        return null;
    }

    private static bool IsFreePointTarget(LoadedScene.Item? it)
    {
        if (it == null || it.Terrain || it.Water) return false;
        if (it.Kind == LoadedScene.StreamKind.Tree || it.Kind == LoadedScene.StreamKind.Grass || it.Kind == LoadedScene.StreamKind.Node) return false;
        if (it.Template == FreeTemplate) return false;
        if (SceneIds.Norm(it.Guid).Length != 32) return false;
        string path = it.SourceFile ?? "";
        return path.EndsWith(".lrentdat", System.StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".lrent", System.StringComparison.OrdinalIgnoreCase);
    }

    private async void ShowActorFreePoint()
    {
        var hit = _fpClick;
        if (hit == null) return;
        if (!TryNpcLink(hit, out string owner, out var link) || link == null)
        {
            Log("Show FP: " + ActorLabel(hit) + " — no navigation");
            return;
        }
        string work = SceneIds.Norm(link.Work);
        if (work.Length != 32)
        {
            Log(FpWho(hit, owner) + " — the record has no WorkingPoint");
            return;
        }
        if (!_navScanned)
        {
            if (_worldIndex == null || _worldIndex.Instances.Count == 0)
            {
                Log(FpWho(hit, owner) + " — Nav is off");
                return;
            }
            if (_navBusy)
            {
                Log("Show FP: navigation is still loading");
                return;
            }
            Log("Show FP: reading freepoints...");
            await LoadNavFromIndexedFiles(true);
            if (MeshViewport.CurrentScene == null)
            {
                DropNav();
                Log("Show FP: the scene was cleared");
                return;
            }
            if (!_navScanned) return;
        }
        var fp = FindFree(work);
        if (fp == null || fp.Matrix == null || fp.Matrix.Length < 16)
        {
            Log(FpWho(hit, owner) + " — no column  " + work);
            return;
        }
        int idx = RevealFreePoint(fp);
        if (idx < 0)
        {
            Log("Show FP: the yellow column did not load");
            return;
        }
        if (_flyMode) SetFlyMode(false);
        MeshViewport.Select(idx);
        SyncSelectionPanels(idx);
        MeshViewport.FocusSelected(_camera);
        Log(FpWho(hit, owner) + " → " + (string.IsNullOrEmpty(fp.Name) ? "FreePoint" : fp.Name) + "  " + PointText(fp) + "  " + System.IO.Path.GetFileName(fp.File ?? ""));
        NoteOtherPoint("Relax", link.Relax, work);
        NoteOtherPoint("Sleep", link.Sleep, work);
    }

    private void NoteOtherPoint(string label, string guid, string work)
    {
        guid = SceneIds.Norm(guid);
        if (guid.Length != 32 || string.Equals(guid, work, System.StringComparison.OrdinalIgnoreCase)) return;
        var fp = FindFree(guid);
        if (fp == null || fp.Matrix == null || fp.Matrix.Length < 16)
            Log("Show FP: " + label + " — no column");
        else
            Log("Show FP: " + label + " " + fp.Name + "  " + PointText(fp));
    }

    private static string PointText(GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint fp)
    {
        return fp.Matrix[12].ToString("0") + ", " + fp.Matrix[14].ToString("0") + ", " + fp.Matrix[13].ToString("0");
    }

    private static string ActorLabel(LoadedScene.Item hit)
    {
        string name = hit.Name ?? "";
        return name.Length == 0 ? "actor" : name;
    }

    private static string FpWho(LoadedScene.Item hit, string owner)
    {
        string click = ActorLabel(hit);
        if (owner.Length == 0 || string.Equals(click, owner, System.StringComparison.OrdinalIgnoreCase))
            return "Show FP: " + click;
        return "Show FP: " + click + " → " + owner;
    }

    private int RevealFreePoint(GenomeWorldEditor.Dx11.Formats.World.NavExtract.FreePoint fp)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return -1;
        int before = scene.Items.Count;
        int idx = AddFreePoint(scene, fp);
        if (idx < 0) return -1;
        scene.Items[idx].Hidden = false;
        UpdateSectorStatItem(scene.Items[idx]);
        if (scene.Items.Count != before) MeshViewport.NoteSceneGrew();
        else if (SceneMeshesList.Items.Count == scene.Items.Count && SceneMeshesList.Items[idx] is EyeRow eye)
            eye.SetHidden(false);
        return idx;
    }

    private bool TryNpcLink(LoadedScene.Item hit, out string ownerName, out GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink? link)
    {
        ownerName = hit.Name ?? "";
        link = null;
        if (!TryNpcHome(hit, out var home) || home == null || home.Link == null) return false;
        ownerName = home.Name;
        link = home.Link;
        return true;
    }

    private static string Hex16(byte[]? g)
    {
        if (g == null || g.Length < 16) return "";
        var sb = new System.Text.StringBuilder(32);
        for (int i = 0; i < 16; i++) sb.Append(g[i].ToString("X2"));
        return sb.ToString();
    }

    private LoadedMeshData? FreeColumn()
    {
        if (_freeColumn != null) return _freeColumn;
        string? path = FindColumnMesh();
        if (string.IsNullOrEmpty(path))
        {
            Log("Nav: G3_EditSupporter_'COLUMN'_'YELLOW'.xcmsh was not found");
            return null;
        }
        LoadedMeshData? src;
        try { src = _resolver.LoadMeshFromPath(path); }
        catch { src = null; }
        if (src == null || src.SubMeshes == null || src.SubMeshes.Length == 0)
        {
            Log("Nav: yellow column did not load");
            return null;
        }
        try { AssetImport.BindTextures(path, src, indexRoots: false); } catch { }
        _freeColumn = ScaleColumn(src, FreeColumnScale);
        return _freeColumn;
    }

    private string? FindColumnMesh()
    {
        string direct = @"D:\Data\Data\_compiledMesh\G3_EditSupporter_01\G3_EditSupporter_'COLUMN'_'YELLOW'.xcmsh";
        if (System.IO.File.Exists(direct)) return direct;
        var roots = new System.Collections.Generic.List<string>();
        if (!string.IsNullOrEmpty(_sectorTreeRoot)) roots.Add(_sectorTreeRoot);
        foreach (string r in _resolver.Roots) roots.Add(r);
        for (int i = 0; i < roots.Count; i++)
        {
            System.IO.DirectoryInfo? dir;
            try { dir = new System.IO.DirectoryInfo(roots[i]); }
            catch { continue; }
            for (int up = 0; up < 6 && dir != null; up++, dir = dir.Parent)
            {
                string path = System.IO.Path.Combine(dir.FullName, "_compiledMesh", "G3_EditSupporter_01", "G3_EditSupporter_'COLUMN'_'YELLOW'.xcmsh");
                if (System.IO.File.Exists(path)) return path;
            }
        }
        return null;
    }

    private static LoadedMeshData ScaleColumn(LoadedMeshData src, float scale)
    {
        var data = new LoadedMeshData { SourceName = src.SourceName ?? "" };
        var subs = new LoadedMeshData.Sub[src.SubMeshes.Length];
        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        bool any = false;
        for (int s = 0; s < src.SubMeshes.Length; s++)
        {
            var sm = src.SubMeshes[s];
            var verts = new VertexPositionNormalTexture[sm.Vertices.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = sm.Vertices[i].Position * scale;
                verts[i] = new VertexPositionNormalTexture(p, sm.Vertices[i].Normal, sm.Vertices[i].TextureCoordinate);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                any = true;
            }
            subs[s] = new LoadedMeshData.Sub
            {
                Vertices = verts,
                Indices = (uint[])sm.Indices.Clone(),
                MaterialName = sm.MaterialName ?? "",
                DiffuseTextureName = sm.DiffuseTextureName ?? "",
                TextureDds = sm.TextureDds,
                SpecularDds = sm.SpecularDds,
                NormalDds = sm.NormalDds,
                Alpha = sm.Alpha,
                AlphaBlend = sm.AlphaBlend
            };
        }
        data.SubMeshes = subs;
        if (any)
        {
            data.LocalMin = min;
            data.LocalMax = max;
            data.Center = (min + max) * 0.5f;
            Vector3 ext = max - min;
            data.Radius = Math.Max(ext.X, Math.Max(ext.Y, ext.Z)) * 0.5f;
            if (data.Radius < 1f) data.Radius = 1f;
        }
        return data;
    }

    private bool _armFp;
    private LoadedScene.Item? _armOwner;
    private readonly System.Collections.Generic.HashSet<string> _carrySaid = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    private sealed class NpcHome
    {
        public string Name = "";
        public string Guid = "";
        public string File = "";
        public Matrix4x4 Render = Matrix4x4.Identity;
        public GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink? Link;
        public System.Collections.Generic.Dictionary<string, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink> Routines = new System.Collections.Generic.Dictionary<string, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink>(System.StringComparer.OrdinalIgnoreCase);
        public System.Collections.Generic.Dictionary<string, string> Names = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
    }

    private void LinkSelectionToGround()
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null)
        {
            Log("Link to ground: the scene is empty");
            return;
        }
        var idxs = new System.Collections.Generic.List<int>();
        var host = _fpClickHost ?? ViewportHost;
        if (host != null && host.ActualWidth > 2 && host.ActualHeight > 2)
        {
            SyncProxyPick();
            int hit = MeshViewport.Pick((float)_fpClickPos.X, (float)_fpClickPos.Y, (float)host.ActualWidth, (float)host.ActualHeight, _camera);
            if ((uint)hit < (uint)scene.Items.Count && CanLinkGround(scene.Items[hit]))
                idxs.Add(hit);
        }
        if (idxs.Count == 0)
        {
            int[] sel = MeshViewport.SelectedIndices();
            for (int i = 0; i < sel.Length; i++)
            {
                if ((uint)sel[i] >= (uint)scene.Items.Count) continue;
                if (CanLinkGround(scene.Items[sel[i]])) idxs.Add(sel[i]);
            }
        }
        if (idxs.Count == 0)
        {
            Log("Link to ground: no object. Select it with the left button first.");
            return;
        }
        var ground = new System.Collections.Generic.List<int>();
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int n = 0; n < idxs.Count; n++)
        {
            int idx = idxs[n];
            var it = scene.Items[idx];
            if (IsActorHead(it))
            {
                int bi = FindActorBodyIndex(scene, it);
                if (bi < 0)
                {
                    Log("Link to ground: " + GroundName(it) + " — the body is not in the scene, so it is not seated on the ground");
                    continue;
                }
                if (seen.Add(bi)) ground.Add(bi);
                continue;
            }
            if (seen.Add(idx)) ground.Add(idx);
        }
        if (ground.Count == 0) return;
        const float clearance = 0.5f;
        var moved = new System.Collections.Generic.List<LoadedScene.Item>();
        var anchors = new System.Collections.Generic.List<LoadedScene.Item>();
        var beforeM = new System.Collections.Generic.List<Matrix4x4>();
        var beforeC = new System.Collections.Generic.List<Vector3>();
        var afterM = new System.Collections.Generic.List<Matrix4x4>();
        var afterC = new System.Collections.Generic.List<Vector3>();
        for (int n = 0; n < ground.Count; n++)
        {
            int idx = ground[n];
            var it = scene.Items[idx];
            anchors.Add(it);
            if (!GroundFoot(it, out float x, out float y, out float foot, out float top))
            {
                Log("Link to ground: " + GroundName(it) + " — no position");
                continue;
            }
            if (!MeshViewport.SupportZ(x, y, foot, top, idx, out float surface))
            {
                Log("Link to ground: " + GroundName(it) + " — no ground under it");
                continue;
            }
            float move = surface + clearance - foot;
            if (System.MathF.Abs(move) < 0.05f)
            {
                Log("Link to ground: " + GroundName(it) + " is already on the ground");
                continue;
            }
            beforeM.Add(it.Transform);
            beforeC.Add(it.WorldCenter);
            var m = it.Transform;
            m.M43 += move;
            it.Transform = m;
            Vector3 local = it.Mesh != null ? it.Mesh.Center : Vector3.Zero;
            it.WorldCenter = Vector3.Transform(local, m);
            afterM.Add(it.Transform);
            afterC.Add(it.WorldCenter);
            moved.Add(it);
            string verb = move < 0f ? "lowered" : "raised";
            float abs = System.MathF.Abs(move);
            string dist = abs >= 1f ? abs.ToString("0.#") + " cm" : (abs * 10f).ToString("0.#") + " mm";
            Log("Link to ground: " + GroundName(it) + " " + verb + " by " + dist);
        }
        var extra = new System.Collections.Generic.List<LoadedScene.Item>();
        var extraM = new System.Collections.Generic.List<Matrix4x4>();
        var extraC = new System.Collections.Generic.List<Vector3>();
        var born = new System.Collections.Generic.List<LoadedScene.Item>();
        var bornIndex = new System.Collections.Generic.List<int>();
        for (int n = 0; n < anchors.Count; n++)
            SeatActorHeads(scene, anchors[n], extra, extraM, extraC);
        for (int n = 0; n < moved.Count; n++)
        {
            if (!IsActorFamily(moved[n])) continue;
            Vector3 delta = TransOf(moved[n].Transform) - TransOf(beforeM[n]);
            if (delta.LengthSquared() < 0.0001f) continue;
            ShiftActorFamily(scene, moved[n], delta, extra, extraM, extraC);
        }
        if (moved.Count == 0 && extra.Count == 0) return;
        if (moved.Count > 0)
            CarryNpcRoots(moved.ToArray(), extra, extraM, extraC, born, bornIndex);
        int n0 = moved.Count;
        int extraN = extra.Count;
        var group = new LoadedScene.Item[n0 + extraN];
        var bM = new Matrix4x4[n0 + extraN];
        var aM = new Matrix4x4[n0 + extraN];
        var bC = new Vector3[n0 + extraN];
        var aC = new Vector3[n0 + extraN];
        for (int i = 0; i < n0; i++)
        {
            group[i] = moved[i];
            bM[i] = beforeM[i];
            aM[i] = afterM[i];
            bC[i] = beforeC[i];
            aC[i] = afterC[i];
        }
        for (int i = 0; i < extraN; i++)
        {
            group[n0 + i] = extra[i];
            bM[n0 + i] = extraM[i];
            aM[n0 + i] = extra[i].Transform;
            bC[n0 + i] = extraC[i];
            aC[n0 + i] = extra[i].WorldCenter;
        }
        _undo.Push(new SceneOp
        {
            Kind = SceneOpKind.Transform,
            Item = group[0],
            Group = group,
            BeforeM = bM,
            AfterM = aM,
            BeforeC = bC,
            AfterC = aC,
            Born = born.Count == 0 ? null : born.ToArray(),
            BornIndex = bornIndex.Count == 0 ? null : bornIndex.ToArray()
        });
        _redo.Clear();
        MeshViewport.NotePickDirty();
    }

    private static bool CanLinkGround(LoadedScene.Item? it)
    {
        if (it == null || it.Terrain || it.Water || it.Hidden) return false;
        if (it.Kind == LoadedScene.StreamKind.Grass) return false;
        return true;
    }

    private static string ActorWords(LoadedScene.Item it)
    {
        return (it.Name ?? "") + " " + (it.Mesh?.SourceName ?? "");
    }

    private static bool Word(string value, string token)
    {
        if (string.IsNullOrEmpty(value) || token.Length == 0) return false;
        int n = value.Length, m = token.Length;
        for (int i = 0; i + m <= n; i++)
        {
            if (i > 0 && char.IsLetterOrDigit(value[i - 1])) continue;
            if (!value.AsSpan(i, m).Equals(token, System.StringComparison.OrdinalIgnoreCase)) continue;
            int end = i + m;
            if (end < n && char.IsLetterOrDigit(value[end])) continue;
            return true;
        }
        return false;
    }

    private static bool IsWorn(LoadedScene.Item it)
    {
        string n = ActorWords(it);
        return Word(n, "hair") || Word(n, "beard") || Word(n, "lash") || Word(n, "brow") || Word(n, "mustache") || Word(n, "moustache");
    }

    private static bool IsActorHead(LoadedScene.Item it)
    {
        return Word(ActorWords(it), "head") && !IsWorn(it);
    }

    private static bool IsActorBody(LoadedScene.Item it)
    {
        return Word(ActorWords(it), "body") && !IsActorHead(it);
    }

    private static bool IsActorFamily(LoadedScene.Item it)
    {
        if (it == null || it.ViewportOnly || it.Terrain || it.Water || it.Template == FreeTemplate) return false;
        if (IsActorHead(it) || IsActorBody(it) || IsWorn(it)) return true;
        return it.Kind == LoadedScene.StreamKind.Actor;
    }

    private System.Collections.Generic.List<LoadedScene.Item> GatherActorParts(LoadedScene scene, LoadedScene.Item[] seeds, bool skipSeeds)
    {
        var parts = new List<LoadedScene.Item>();

        if (scene == null || seeds == null || seeds.Length == 0)
            return parts;

        var seen = new HashSet<LoadedScene.Item>(
            System.Collections.Generic.ReferenceEqualityComparer.Instance);

        var wanted = new Dictionary<string, HashSet<string>>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var seed in seeds)
        {
            if (seed == null)
                continue;

            if (skipSeeds)
                seen.Add(seed);

            if (!IsActorFamily(seed))
                continue;

            if (!TryNpcHome(seed, out var home) ||
                home == null ||
                home.Guid.Length != 32)
                continue;

            string file = seed.SourceFile ?? "";

            if (file.Length == 0)
                continue;

            if (!wanted.TryGetValue(file, out var guids))
            {
                guids = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);

                wanted[file] = guids;
            }

            guids.Add(home.Guid);
        }

        if (wanted.Count == 0)
            return parts;

        foreach (var entry in wanted)
        {
            string sourceFile = entry.Key;
            var guids = entry.Value;

            var indices = scene.GetSourceIndices(sourceFile);

            foreach (int i in indices)
            {
                var it = scene.Items[i];

                if (it == null)
                    continue;

                if (!IsActorFamily(it))
                    continue;

                if (!seen.Add(it))
                    continue;

                if (!TryNpcHome(it, out var home) ||
                    home == null ||
                    home.Guid.Length != 32)
                    continue;

                if (!guids.Contains(home.Guid))
                    continue;

                if (string.Equals(
                    SceneIds.Norm(it.Guid),
                    home.Guid,
                    StringComparison.OrdinalIgnoreCase))
                    continue;

                parts.Add(it);
            }
        }

        return parts;
    }

    private static string ActorPartNames(System.Collections.Generic.IReadOnlyList<LoadedScene.Item> parts)
    {
        int n = System.Math.Min(8, parts.Count);
        var names = new string[n];
        for (int i = 0; i < n; i++)
        {
            string name = parts[i].Name ?? "";
            if (name.Length == 0) name = System.IO.Path.GetFileName(parts[i].Mesh?.SourceName ?? "");
            if (name.Length == 0) name = "part";
            names[i] = name;
        }
        string line = string.Join(", ", names);
        if (parts.Count > n) line += "…";
        return line;
    }

    private void ShiftActorFamily(LoadedScene scene, LoadedScene.Item body, Vector3 delta, System.Collections.Generic.List<LoadedScene.Item> extra, System.Collections.Generic.List<Matrix4x4> extraM, System.Collections.Generic.List<Vector3> extraC)
    {
        var parts = GatherActorParts(scene, new[] { body }, true);
        var shifted = new System.Collections.Generic.List<LoadedScene.Item>();
        for (int i = 0; i < parts.Count; i++)
        {
            var it = parts[i];
            if (IsActorHead(it)) continue;
            bool listed = false;
            for (int k = 0; k < extra.Count; k++)
                if (object.ReferenceEquals(extra[k], it)) { listed = true; break; }
            if (listed) continue;
            extra.Add(it);
            extraM.Add(it.Transform);
            extraC.Add(it.WorldCenter);
            var m = it.Transform;
            m.M41 += delta.X;
            m.M42 += delta.Y;
            m.M43 += delta.Z;
            it.Transform = m;
            Vector3 local = it.Mesh != null ? it.Mesh.Center : Vector3.Zero;
            it.WorldCenter = Vector3.Transform(local, m);
            shifted.Add(it);
        }
        if (shifted.Count > 0)
            Log("Link to ground: " + ActorPartNames(shifted) + " move with the body");
    }

    private int FindActorBodyIndex(LoadedScene scene, LoadedScene.Item head)
    {
        if (!TryNpcHome(head, out var home) || home == null || home.Guid.Length != 32) return -1;
        int fallback = -1;
        string file = head.SourceFile ?? "";
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it == null || object.ReferenceEquals(it, head)) continue;
            if (!string.Equals(it.SourceFile ?? "", file, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (IsActorHead(it) || IsWorn(it) || !CanLinkGround(it)) continue;
            if (!TryNpcHome(it, out var h) || h == null) continue;
            if (!string.Equals(h.Guid, home.Guid, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(SceneIds.Norm(it.Guid), home.Guid, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (IsActorBody(it)) return i;
            if (fallback < 0 && it.Kind == LoadedScene.StreamKind.Actor) fallback = i;
        }
        return fallback;
    }

    private void SeatActorHeads(LoadedScene scene, LoadedScene.Item body, System.Collections.Generic.List<LoadedScene.Item> extra, System.Collections.Generic.List<Matrix4x4> extraM, System.Collections.Generic.List<Vector3> extraC)
    {
        if (!TryNpcHome(body, out var home) || home == null || home.Guid.Length != 32) return;
        string file = body.SourceFile ?? "";
        Vector3 bodyAt = TransOf(body.Transform);
        Vector3 bodyWas = TransOf(body.OriginalTransform);
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var head = scene.Items[i];
            if (head == null || object.ReferenceEquals(head, body) || !IsActorHead(head)) continue;
            if (!string.Equals(head.SourceFile ?? "", file, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (!TryNpcHome(head, out var h) || h == null) continue;
            if (!string.Equals(h.Guid, home.Guid, System.StringComparison.OrdinalIgnoreCase)) continue;
            Vector3 seat = TransOf(head.OriginalTransform) - bodyWas;
            Vector3 dest = bodyAt + seat;
            if ((TransOf(head.Transform) - dest).LengthSquared() < 0.01f) continue;
            extra.Add(head);
            extraM.Add(head.Transform);
            extraC.Add(head.WorldCenter);
            var m = head.Transform;
            m.M41 = dest.X;
            m.M42 = dest.Y;
            m.M43 = dest.Z;
            head.Transform = m;
            Vector3 local = head.Mesh != null ? head.Mesh.Center : Vector3.Zero;
            head.WorldCenter = Vector3.Transform(local, m);
            Log("Link to ground: " + GroundName(head) + " moves with the body");
        }
    }

    private static string GroundName(LoadedScene.Item it)
    {
        string name = it.Name ?? "";
        return name.Length == 0 ? "object" : name;
    }

    private static bool GroundFoot(LoadedScene.Item it, out float x, out float y, out float foot, out float top)
    {
        x = y = foot = top = 0f;
        var lo = it.LocalMin;
        var hi = it.LocalMax;
        bool box = (hi - lo).LengthSquared() > 1f;
        if (!box && it.Mesh != null)
        {
            lo = it.Mesh.LocalMin;
            hi = it.Mesh.LocalMax;
            box = (hi - lo).LengthSquared() > 1f;
        }
        if (!box)
        {
            x = it.WorldCenter.X;
            y = it.WorldCenter.Y;
            foot = top = it.WorldCenter.Z;
            return float.IsFinite(foot);
        }
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        float sx = 0f, sy = 0f;
        var tr = it.Transform;
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(new Vector3((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z), tr);
            if (p.Z < minZ) minZ = p.Z;
            if (p.Z > maxZ) maxZ = p.Z;
            sx += p.X;
            sy += p.Y;
        }
        x = sx / 8f;
        y = sy / 8f;
        foot = minZ;
        top = maxZ;
        if (OriginIsGroundPivot(it))
        {
            float originZ = Vector3.Transform(Vector3.Zero, tr).Z;
            if (float.IsFinite(originZ) && originZ > foot)
                foot = originZ;
        }
        return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(foot) && float.IsFinite(top);
    }

    // Gothic buildings keep the placement pivot at the ground line. Foundation vertices sit below that pivot.
    // A centred prop has about half its vertices below the origin, so its foot stays the box bottom.
    private static bool OriginIsGroundPivot(LoadedScene.Item it)
    {
        var subs = it.Mesh?.SubMeshes;
        if (subs == null) return false;
        int total = 0, below = 0;
        float minZ = float.MaxValue;
        for (int s = 0; s < subs.Length; s++)
        {
            var verts = subs[s]?.Vertices;
            if (verts == null) continue;
            for (int i = 0; i < verts.Length; i++)
            {
                float z = verts[i].Position.Z;
                if (z < minZ) minZ = z;
                total++;
                if (z < -1f) below++;
            }
        }
        if (total == 0 || minZ >= -5f) return false;
        return below * 10 < total * 3;
    }

    private void CarrySelection()
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null) return;
        int[] ids = MeshViewport.SelectedIndices();
        if (ids.Length == 0) return;
        var items = new LoadedScene.Item[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            if ((uint)ids[i] >= (uint)scene.Items.Count) return;
            items[i] = scene.Items[ids[i]];
        }
        CarryNpcRoots(items, null, null, null);
    }

    private void CarryNpcRoots(LoadedScene.Item[] moved, System.Collections.Generic.List<LoadedScene.Item>? extra, System.Collections.Generic.List<Matrix4x4>? extraM, System.Collections.Generic.List<Vector3>? extraC, System.Collections.Generic.List<LoadedScene.Item>? born = null, System.Collections.Generic.List<int>? bornIndex = null)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || moved == null || moved.Length == 0) return;
        var best = new System.Collections.Generic.Dictionary<string, (LoadedScene.Item item, float len)>(System.StringComparer.OrdinalIgnoreCase);
        var homes = new System.Collections.Generic.Dictionary<string, NpcHome>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < moved.Length; i++)
        {
            var it = moved[i];
            if (it == null || it.ViewportOnly || it.Template == FreeTemplate) continue;
            if (!IsFreePointTarget(it)) continue;
            if (!TryNpcHome(it, out var home) || home == null || home.Guid.Length != 32) continue;
            Vector3 delta = TransOf(it.Transform) - TransOf(it.OriginalTransform);
            float len = delta.LengthSquared();
            if (len < 0.0025f) continue;
            if (!best.TryGetValue(home.Guid, out var cur) || len > cur.len)
                best[home.Guid] = (it, len);
            homes[home.Guid] = home;
        }
        foreach (var kv in best)
        {
            if (!homes.TryGetValue(kv.Key, out var home) || home.Link == null) continue;
            var src = kv.Value.item;
            Vector3 delta = TransOf(src.Transform) - TransOf(src.OriginalTransform);
            if (!string.Equals(SceneIds.Norm(src.Guid), home.Guid, System.StringComparison.OrdinalIgnoreCase))
                RideRecord(scene, home, delta, extra, extraM, extraC, moved, born, bornIndex);
            var seen = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var owner = FindSceneGuid(home.Guid);
            ConsiderPoint(scene, home, owner, home.Link.Work, delta, extra, extraM, extraC, moved, seen, born, bornIndex);
            ConsiderPoint(scene, home, owner, home.Link.Relax, delta, extra, extraM, extraC, moved, seen, born, bornIndex);
            ConsiderPoint(scene, home, owner, home.Link.Sleep, delta, extra, extraM, extraC, moved, seen, born, bornIndex);
        }
    }

    private void ConsiderPoint(LoadedScene scene, NpcHome home, LoadedScene.Item? owner, string fileGuid, Vector3 delta, System.Collections.Generic.List<LoadedScene.Item>? extra, System.Collections.Generic.List<Matrix4x4>? extraM, System.Collections.Generic.List<Vector3>? extraC, LoadedScene.Item[] moved, System.Collections.Generic.HashSet<string> seen, System.Collections.Generic.List<LoadedScene.Item>? born, System.Collections.Generic.List<int>? bornIndex)
    {
        string g = SceneIds.Norm(fileGuid);
        if (owner != null)
        {
            string over = SceneIds.Norm(SamePhase(fileGuid, home.Link, owner));
            if (over.Length == 32) g = over;
        }
        if (g.Length != 32 || !seen.Add(g)) return;
        int users = 0;
        var others = new System.Collections.Generic.List<string>();
        foreach (var kv in home.Routines)
        {
            if (kv.Value == null || !LinkUses(kv.Value, g)) continue;
            users++;
            if (string.Equals(kv.Key, home.Guid, System.StringComparison.OrdinalIgnoreCase)) continue;
            string nm = "";
            if (home.Names != null && home.Names.TryGetValue(kv.Key, out var n)) nm = n ?? "";
            if (nm.Length == 0) nm = kv.Key.Length >= 8 ? kv.Key.Substring(0, 8) : kv.Key;
            others.Add(nm);
        }
        LoadedScene.Item? col = FindSceneGuid(g);
        var fp = FindFree(g);
        bool placed = col != null || (fp != null && fp.Matrix != null && fp.Matrix.Length >= 16);
        if (users > 1)
        {
            if (!placed)
                SayOnce("nocl|" + home.Guid + "|" + g, home.Name + ": no shared column — the record moves.");
            else
            {
                string who = others.Count == 0 ? "others" : string.Join(", ", others.GetRange(0, System.Math.Min(6, others.Count)));
                if (others.Count > 6) who += "…";
                SayOnce("share|" + home.Guid + "|" + g, home.Name + ": the column is still used by " + who + ". It stays put, or they would move too. The NPC record moved, and the game will put him back on this column. Assign another with FP.");
            }
            return;
        }
        if (col == null && fp != null)
        {
            int before = scene.Items.Count;
            int idx = AddFreePoint(scene, fp);
            if (idx >= 0)
            {
                col = scene.Items[idx];
                if (scene.Items.Count != before)
                {
                    MeshViewport.NoteSceneGrew();
                    AppendSceneRowIfTail(scene);
                    NoteBorn(born, bornIndex, col, idx);
                }
            }
        }
        if (col == null)
        {
            SayOnce("miss|" + home.Guid + "|" + g, home.Name + ": the column is not in the scene. Turn Nav on or use Show FP and move him again, or the game leaves him on the old point.");
            return;
        }
        if (ShiftItem(col, delta, extra, extraM, extraC, moved))
        {
            string label = string.IsNullOrEmpty(col.Name) ? "FreePoint" : col.Name;
            SayOnce("col|" + home.Guid + "|" + g, home.Name + ": column " + label + " moves with him.");
        }
    }

    private static string SamePhase(string fileGuid, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink? link, LoadedScene.Item owner)
    {
        if (link == null) return "";
        string file = SceneIds.Norm(fileGuid);
        if (file.Length == 32 && file == SceneIds.Norm(link.Work)) return owner.BindWork;
        if (file.Length == 32 && file == SceneIds.Norm(link.Relax)) return owner.BindRelax;
        if (file.Length == 32 && file == SceneIds.Norm(link.Sleep)) return owner.BindSleep;
        return "";
    }

    private static bool LinkUses(GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink link, string guid)
    {
        return string.Equals(SceneIds.Norm(link.Work), guid, System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(SceneIds.Norm(link.Relax), guid, System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(SceneIds.Norm(link.Sleep), guid, System.StringComparison.OrdinalIgnoreCase);
    }

    private void RideRecord(LoadedScene scene, NpcHome home, Vector3 delta, System.Collections.Generic.List<LoadedScene.Item>? extra, System.Collections.Generic.List<Matrix4x4>? extraM, System.Collections.Generic.List<Vector3>? extraC, LoadedScene.Item[] moved, System.Collections.Generic.List<LoadedScene.Item>? born, System.Collections.Generic.List<int>? bornIndex)
    {
        var owner = FindSceneGuid(home.Guid);
        if (owner == null)
        {
            owner = EnsureOwner(scene, home, born, bornIndex);
            if (owner == null) return;
        }
        if (ShiftItem(owner, delta, extra, extraM, extraC, moved))
            SayOnce("rec|" + home.Guid, home.Name + " moves with the body. Save the sector — the game places him from this record, not from the head.");
    }

    private LoadedScene.Item? EnsureOwner(LoadedScene scene, NpcHome home, System.Collections.Generic.List<LoadedScene.Item>? born, System.Collections.Generic.List<int>? bornIndex)
    {
        var owner = FindSceneGuid(home.Guid);
        if (owner != null) return owner;
        if (home.Guid.Length != 32) return null;
        if (!FiniteCm(home.Render.M41) || !FiniteCm(home.Render.M42) || !FiniteCm(home.Render.M43)) return null;
        owner = new LoadedScene.Item
        {
            Mesh = new LoadedMeshData(),
            Transform = home.Render,
            OriginalTransform = home.Render,
            Name = home.Name,
            SourceFile = home.File,
            Guid = home.Guid,
            Kind = LoadedScene.StreamKind.Entity,
            Hidden = true,
            WorldRadius = 1f
        };
        owner.WorldCenter = TransOf(home.Render);
        owner.OriginalWorldCenter = owner.WorldCenter;
        scene.Items.Add(owner);
        AddSectorStatItem(owner);
        MeshViewport.NoteSceneGrew();
        AppendSceneRowIfTail(scene);
        NoteBorn(born, bornIndex, owner, scene.Items.Count - 1);
        return owner;
    }

    private static void NoteBorn(System.Collections.Generic.List<LoadedScene.Item>? born, System.Collections.Generic.List<int>? bornIndex, LoadedScene.Item item, int index)
    {
        if (born == null || bornIndex == null || item == null || index < 0) return;
        born.Add(item);
        bornIndex.Add(index);
    }

    private bool ShiftItem(LoadedScene.Item it, Vector3 delta, System.Collections.Generic.List<LoadedScene.Item>? extra, System.Collections.Generic.List<Matrix4x4>? extraM, System.Collections.Generic.List<Vector3>? extraC, LoadedScene.Item[] moved)
    {
        Vector3 dest = TransOf(it.OriginalTransform) + delta;
        if ((TransOf(it.Transform) - dest).LengthSquared() < 0.01f) return false;
        if (extra != null && extraM != null && extraC != null && !InMoved(it, moved))
        {
            extra.Add(it);
            extraM.Add(it.Transform);
            extraC.Add(it.WorldCenter);
        }
        var m = it.Transform;
        m.M41 = dest.X;
        m.M42 = dest.Y;
        m.M43 = dest.Z;
        it.Transform = m;
        Vector3 local = it.Mesh != null ? it.Mesh.Center : Vector3.Zero;
        it.WorldCenter = Vector3.Transform(local, m);
        return true;
    }

    private static bool InMoved(LoadedScene.Item it, LoadedScene.Item[] moved)
    {
        for (int i = 0; i < moved.Length; i++)
            if (object.ReferenceEquals(moved[i], it)) return true;
        return false;
    }

    private static Vector3 TransOf(Matrix4x4 m) => new Vector3(m.M41, m.M42, m.M43);

    private void AppendSceneRowIfTail(LoadedScene scene)
    {
        if (SceneMeshesList.Items.Count != scene.Items.Count - 1) return;
        int index = scene.Items.Count - 1;
        var item = scene.Items[index];
        CurrentTabState.SceneRows.Add(new EyeRow(SceneRowLabel(index, item), item.SourceFile ?? "", index, EyeRow.Kind.SceneItem, item.Hidden));
    }

    private void SayOnce(string key, string line)
    {
        if (!_carrySaid.Add(key)) return;
        Log(line);
    }

    private void ObjectFp_Click(object sender, RoutedEventArgs e)
    {
        if (_armFp)
        {
            _armFp = false;
            _armOwner = null;
            if (BtnObjectFp != null) BtnObjectFp.Content = "FP";
            Log("FP: cancelled");
            return;
        }
        var scene = MeshViewport.CurrentScene;
        int idx = scene?.SelectedIndex ?? -1;
        if (scene == null || (uint)idx >= (uint)scene.Items.Count)
        {
            Log("FP: select an NPC first");
            return;
        }
        var it = scene.Items[idx];
        if (!TryNpcHome(it, out var home) || home == null)
        {
            Log("FP: " + ActorLabel(it) + " has no navigation record");
            return;
        }
        var owner = EnsureOwner(scene, home, null, null);
        if (owner == null)
        {
            Log("FP: the record did not load");
            return;
        }
        _armOwner = owner;
        _armFp = true;
        if (BtnObjectFp != null) BtnObjectFp.Content = "FP…";
        Log("FP: click the yellow column. Work, Relax, and Sleep will use it. Then Save world.");
    }

    private bool TakeArmedFreePoint(int idx)
    {
        if (!_armFp) return false;
        var scene = MeshViewport.CurrentScene;
        if (scene == null || (uint)idx >= (uint)scene.Items.Count || scene.Items[idx].Template != FreeTemplate)
        {
            Log("FP: a yellow column is required");
            return true;
        }
        var col = scene.Items[idx];
        var owner = _armOwner;
        _armFp = false;
        _armOwner = null;
        if (BtnObjectFp != null) BtnObjectFp.Content = "FP";
        if (owner == null)
        {
            Log("FP: the record was lost");
            return true;
        }
        string g = SceneIds.Norm(col.Guid);
        if (g.Length != 32)
        {
            Log("FP: the column has no GUID");
            return true;
        }
        owner.BindWork = g;
        owner.BindRelax = g;
        owner.BindSleep = g;
        string who = owner.Name.Length == 0 ? "NPC" : owner.Name;
        Log(who + " → " + (string.IsNullOrEmpty(col.Name) ? "FreePoint" : col.Name) + ". Work, Relax, and Sleep are stored. Save world writes them into the file.");
        RefreshObjectParams();
        return true;
    }

    private LoadedScene.Item? FindSceneGuid(string guid)
    {
        var scene = MeshViewport.CurrentScene;
        guid = SceneIds.Norm(guid);
        if (scene == null || guid.Length != 32) return null;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it != null && SceneIds.Norm(it.Guid) == guid) return it;
        }
        return null;
    }

    private bool TryNpcHome(LoadedScene.Item hit, out NpcHome? home)
    {
        home = null;
        string path = hit.SourceFile ?? "";
        if (!IsWorldLayerPath(path) || !System.IO.File.Exists(path)) return false;
        string guid = SceneIds.Norm(hit.Guid);
        if (guid.Length != 32) return false;
        var map = RoutinesOf(path);
        if (map.TryGetValue(guid, out var self) && self != null)
        {
            var names = NamesOf(path);
            home = new NpcHome
            {
                Name = string.IsNullOrEmpty(hit.Name) ? guid : hit.Name,
                Guid = guid,
                File = path,
                Render = hit.OriginalTransform,
                Link = self,
                Routines = map,
                Names = names ?? new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
            };
            return true;
        }
        var layer = OpenNpcFile(path);
        if (layer == null || !layer.Index.TryGetValue(guid, out int at) || at < 0) return false;
        int npcAt = layer.LogicalIndex(at);
        for (int guard = 0; guard < 64; guard++)
        {
            at = layer.Parent[at];
            if (at < 0) break;
            string g = Hex16(layer.File.Ents[at].Guid);
            if (g.Length == 32 && map.TryGetValue(g, out var found) && found != null)
                return FinishHome(layer, at, hit.Name ?? "", path, map, found, out home);
        }
        if (!layer.IsNpc(npcAt)) return false;
        return FinishHome(layer, npcAt, hit.Name ?? "", path, map, null, out home);
    }

    private static bool FinishHome(ProjectContext.Layer layer, int at, string hitName, string path, System.Collections.Generic.Dictionary<string, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink> map, GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink? link, out NpcHome? home)
    {
        home = null;
        if (!TryFileRender(layer.File.Ents[at].World, out var render)) return false;
        string g = Hex16(layer.File.Ents[at].Guid);
        if (g.Length != 32) return false;
        string nm = layer.File.Ents[at].Name ?? "";
        home = new NpcHome
        {
            Name = nm.Length > 0 ? nm : hitName,
            Guid = g,
            File = path,
            Render = render,
            Link = link ?? new GenomeWorldEditor.Dx11.Formats.World.NavExtract.RoutineLink(),
            Routines = map,
            Names = layer.Names
        };
        return true;
    }

    private System.Collections.Generic.Dictionary<string, string>? NamesOf(string path)
    {
        return OpenNpcFile(path)?.Names;
    }

    private static bool IsWorldLayerPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        string ext = System.IO.Path.GetExtension(path);
        return ext.Equals(".node", System.StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".lrentdat", System.StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".lrent", System.StringComparison.OrdinalIgnoreCase);
    }

    private ProjectContext.Layer? OpenNpcFile(string path)
    {
        if (!IsWorldLayerPath(path)) return null;
        try { return _projectContext.Get(path); }
        catch (System.Exception ex)
        {
            Log("NPC: " + System.IO.Path.GetFileName(path) + " — " + ex.Message);
            return null;
        }
    }

    private static bool TryFileRender(float[]? world, out Matrix4x4 tr)
    {
        tr = Matrix4x4.Identity;
        if (world == null || world.Length < 16) return false;
        float[] w = (float[])world.Clone();
        GenomeCoords.ShiftMatrix(w);
        tr = new Matrix4x4(w[0], w[1], w[2], w[3], w[4], w[5], w[6], w[7], w[8], w[9], w[10], w[11], w[12], w[13], w[14], w[15]);
        return FiniteCm(tr.M41) && FiniteCm(tr.M42) && FiniteCm(tr.M43);
    }
}
