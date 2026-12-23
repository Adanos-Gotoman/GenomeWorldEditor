using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.Rendering;
using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private void SyncProxyPick()
    {
        bool on = false;
        foreach (var kv in _floatTabs)
        {
            if (!ReferenceEquals(kv.Value, TabProxyLevel)) continue;
            if (kv.Key.IsActive) { on = true; break; }
        }
        if (!on && TabProxyLevel.IsSelected)
        {
            var host = System.Windows.Controls.ItemsControl.ItemsControlFromItemContainer(TabProxyLevel) as System.Windows.Controls.TabControl;
            if (host != null && host.IsVisible && host.ActualWidth > 2 && host.ActualHeight > 2) on = true;
        }
        if (!on && _activeTab == "world" && !string.IsNullOrEmpty(_projectDir) && !SectorStamp.IsLibrary(_projectDir))
            on = true;
        MeshViewport.AllowTerrainPick = on;
    }

    private void TryPick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (_flyMode || viewport == null) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        SyncProxyPick();
        bool arm = _armFp;
        int idx = MeshViewport.Pick((float)p.X, (float)p.Y, (float)viewport.ActualWidth, (float)viewport.ActualHeight, _camera, arm);
        long pickMs = sw.ElapsedMilliseconds;
        sw.Restart();
        if (arm && TakeArmedFreePoint(idx)) { ClearSectorCellSelection(); return; }
        var scene = MeshViewport.CurrentScene;
        if (MeshViewport.AllowTerrainPick && _sectorCells.Count > 0 && scene != null && (uint)idx < (uint)scene.Items.Count && scene.Items[idx].Terrain)
            HighlightSectorUnderLand();
        else ClearSectorCellSelection();
        long sectorMs = sw.ElapsedMilliseconds;
        sw.Restart();
        bool componentMode = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Alt) != 0;
        if (componentMode || scene == null || !TrySelectLogicalEntity(scene, idx)) MeshViewport.Select(idx);
        long selectMs = sw.ElapsedMilliseconds;
        sw.Restart();
        SyncSelectionPanels(scene?.SelectedIndex ?? idx);
        long panelsMs = sw.ElapsedMilliseconds;
        Log($"[PERF] Pick={pickMs} ms | Sector={sectorMs} ms | Selection={selectMs} ms | Panels={panelsMs} ms");
        if (scene != null && idx >= 0 && idx < scene.Items.Count)
        {
            var it = scene.Items[idx];
            Log($"Selected [{idx}] {it.Name} center={it.WorldCenter} r={it.WorldRadius:0.##}");
        }
        else Log("Pick: no selection");
    }

    private void TogglePick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (_flyMode || viewport == null) return;
        ClearSectorCellSelection();
        SyncProxyPick();
        int idx = MeshViewport.Pick((float)p.X, (float)p.Y, (float)viewport.ActualWidth, (float)viewport.ActualHeight, _camera);
        var scene = MeshViewport.CurrentScene;
        if (scene == null || idx < 0 || idx >= scene.Items.Count)
        {
            Log("Pick: no selection");
            return;
        }
        if (!MeshViewport.CanGroupSelect(scene.Items[idx]))
        {
            Log("Pick: skipped");
            return;
        }
        bool componentMode = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Alt) != 0;
        if (componentMode || !TrySelectLogicalEntity(scene, idx, toggle: true))
            MeshViewport.ToggleSelect(idx);
        SyncSelectionPanels(scene.SelectedIndex);
        Log($"Toggle [{idx}] {scene.Items[idx].Name}  group={scene.Selected.Count}");
    }

    private void ShowMarquee(FrameworkElement target, System.Windows.Point a, System.Windows.Point b)
    {
        MeshViewport.MarqueeActive = true;
        MeshViewport.MarqueeX0 = (float)a.X;
        MeshViewport.MarqueeY0 = (float)a.Y;
        MeshViewport.MarqueeX1 = (float)b.X;
        MeshViewport.MarqueeY1 = (float)b.Y;
        MeshViewport.MarqueeW = (float)Math.Max(1.0, target.ActualWidth);
        MeshViewport.MarqueeH = (float)Math.Max(1.0, target.ActualHeight);
    }

    private void HideMarquee()
    {
        MeshViewport.MarqueeActive = false;
        try { MarqueePopup.IsOpen = false; } catch { }
    }

    private sealed class GroupRow
    {
        public int SceneIndex;
        public string Label = "";
        public override string ToString() => Label;
    }

    private void RefreshSelectedGroups()
    {
        try
        {
            if (SelectedGroupsList == null) return;
            SelectedGroupsList.Items.Clear();
            var scene = MeshViewport.CurrentScene;
            if (scene == null) return;
            int[] ids = MeshViewport.SelectedIndices();
            for (int n = 0; n < ids.Length; n++)
            {
                int i = ids[n];
                if ((uint)i >= (uint)scene.Items.Count) continue;
                var it = scene.Items[i];
                if (it.Template == "FreePoint") continue;
                SelectedGroupsList.Items.Add(new GroupRow { SceneIndex = i, Label = $"[{i}] {SceneItemCaption(it)}" });
            }
        }
        catch (Exception ex) { Log("Selected groups: " + ex.Message); }
    }

    private void SelectedGroupsList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            DependencyObject? d = e.OriginalSource as DependencyObject;
            while (d != null && d is not ListBoxItem)
                d = ParentOf(d);
            if (d is not ListBoxItem lbi || lbi.DataContext is not GroupRow row) return;
            lbi.IsSelected = true;
            var scene = MeshViewport.CurrentScene;
            if (scene == null || (uint)row.SceneIndex >= (uint)scene.Items.Count) return;
            var it = scene.Items[row.SceneIndex];
            string asset = it.Mesh?.SourceName ?? "";
            bool dyn = it.Kind == LoadedScene.StreamKind.Actor || it.Kind == LoadedScene.StreamKind.Entity;
            SelectionDetailText.Text =
                "Name: " + it.Name + "\nGUID: " + it.Guid
                + "\nCoords: " + it.WorldCenter.X.ToString("0.###") + ", " + it.WorldCenter.Y.ToString("0.###") + ", " + it.WorldCenter.Z.ToString("0.###")
                + "\n" + (dyn ? "xact: " : "mesh: ") + asset;
            SelectionDetailPopup.IsOpen = true;
            e.Handled = true;
        }
        catch (Exception ex) { Log("Selected groups: " + ex.Message); }
    }

    // The source-index list is replaced whenever LoadedScene rebuilds its index.
    // Weak keys prevent this cache from keeping obsolete scenes/layers alive.
    private sealed class NpcVisualIndex
    {
        internal readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProjectContext.Layer, Dictionary<int, List<int>>> Layers = new();
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<int>, NpcVisualIndex> _npcVisualIndices = new();

    private IReadOnlyList<int> GetNpcVisualIndices(LoadedScene scene,
        string path, ProjectContext.Layer layer, IReadOnlyList<int> sourceIndices, int owner)
    {
        var entry = _npcVisualIndices.GetValue(sourceIndices, _ => new NpcVisualIndex());
        var groups = entry.Layers.GetValue(layer, current =>
        {
            var result = new Dictionary<int, List<int>>();
            foreach (int i in sourceIndices)
            {
                if ((uint)i >= (uint)scene.Items.Count) continue;
                var part = scene.Items[i];
                if (part == null || !string.Equals(part.SourceFile, path, StringComparison.OrdinalIgnoreCase)) continue;
                string id = SceneIds.Norm(part.Guid);
                if (id.Length != 32 || !current.Index.TryGetValue(id, out int at) || at < 0) continue;
                int root = current.LogicalIndex(at);
                if (!current.IsNpc(root) || root == at) continue;
                if (!result.TryGetValue(root, out var list)) result.Add(root, list = new List<int>());
                list.Add(i);
            }
            return result;
        });
        return groups.TryGetValue(owner, out var indices) ? indices : Array.Empty<int>();
    }

    private bool TrySelectLogicalEntity(LoadedScene scene, int index, bool toggle = false)
    {
        if (_activeTab != "world" || (uint)index >= (uint)scene.Items.Count)
            return false;

        var picked = scene.Items[index];
        if (!IsActorFamily(picked)) return false;

        string path = picked.SourceFile ?? "";
        string guid = SceneIds.Norm(picked.Guid);
        if (path.Length == 0 || guid.Length != 32) return false;

        var perf = System.Diagnostics.Stopwatch.StartNew();
        var layer = OpenNpcFile(path);
        double layerMs = perf.Elapsed.TotalMilliseconds;
        perf.Restart();
        if (layer == null) return false;
        if (!layer.Index.TryGetValue(guid, out int at) || at < 0) return false;
        int owner = layer.LogicalIndex(at);
        if (!layer.IsNpc(owner)) return false;
        var entity = layer.File.Ents[owner];
        string ownerGuid = Hex16(entity.Guid);
        if (ownerGuid.Length != 32) return false;
        string ownerName = entity.Name ?? "";
        if (ownerName.Length == 0) ownerName = picked.Name ?? ownerGuid;
        var indices = new List<int>();
        double ownerMs = perf.Elapsed.TotalMilliseconds;
        perf.Restart();
        var sourceIndices = scene.GetSourceIndices(path);
        var ownerIndices = GetNpcVisualIndices(scene, path, layer, sourceIndices, owner);
        double indexMs = perf.Elapsed.TotalMilliseconds;
        perf.Restart();

        foreach (int i in ownerIndices)
        {
            if (i == index || (uint)i >= (uint)scene.Items.Count) continue;
            var part = scene.Items[i];
            if (part == null) continue;
            if (!string.Equals(part.SourceFile, path, StringComparison.OrdinalIgnoreCase)) continue;
            if (!IsActorFamily(part) || !MeshViewport.CanGroupSelect(part)) continue;
            string partGuid = SceneIds.Norm(part.Guid);
            if (partGuid.Length != 32 || partGuid == ownerGuid) continue;
            if (!layer.Index.TryGetValue(partGuid, out int partAt) || partAt < 0) continue;
            if (layer.LogicalIndex(partAt) != owner) continue;
            indices.Add(i);
        }
        double scanMs = perf.Elapsed.TotalMilliseconds;
        perf.Restart();
        indices.Add(index);
        if (toggle)
        {
            var selected = MeshViewport.SelectedIndices();
            var family = new HashSet<int>(indices);
            var existing = new HashSet<int>(selected);
            bool remove = indices.All(existing.Contains);
            var combined = selected.Where(i => !family.Contains(i)).ToList();
            if (!remove) combined.AddRange(indices);
            MeshViewport.SelectSet(combined);
        }
        else MeshViewport.SelectSet(indices);
        double selectMs = perf.Elapsed.TotalMilliseconds;
        Log($"[NPC-PERF] {ownerName} | Layer={layerMs:0.###} ms | Owner={ownerMs:0.###} ms | Index={indexMs:0.###} ms | Scan={scanMs:0.###} ms | SelectSet={selectMs:0.###} ms | Candidates={ownerIndices.Count} | SourceItems={sourceIndices.Count}");
        Log($"Entity {(toggle ? "toggled" : "selected")}: {ownerName} [{ownerGuid}], components: {indices.Count}");
        return true;
    }
}
