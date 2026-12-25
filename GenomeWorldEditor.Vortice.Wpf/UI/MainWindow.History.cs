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
    private enum SceneOpKind { Transform, Insert, Remove }
    private sealed class SceneOp
    {
        public SceneOpKind Kind;
        public LoadedScene.Item Item = null!;
        public int Index;
        public System.Numerics.Matrix4x4 Before;
        public System.Numerics.Matrix4x4 After;
        public System.Numerics.Vector3 CBefore;
        public System.Numerics.Vector3 CAfter;
        public LoadedScene.Item[]? Group;
        public int[]? GroupIndex;
        public System.Numerics.Matrix4x4[]? BeforeM;
        public System.Numerics.Matrix4x4[]? AfterM;
        public System.Numerics.Vector3[]? BeforeC;
        public System.Numerics.Vector3[]? AfterC;
        public LoadedScene.Item[]? Born;
        public int[]? BornIndex;
        public (string Guid, string Source)[]? ExtraRemoved;
        public (string File, string Backup)[]? FileBackups;
    }
    private readonly System.Collections.Generic.Stack<SceneOp> _undo = new();
    private readonly System.Collections.Generic.Stack<SceneOp> _redo = new();

    private void UndoScene()
    {
        FinishGizmoDrag();
        if (_undo.Count == 0) return;
        var op = _undo.Pop();
        ApplySceneOp(op, forward: false);
        _redo.Push(op);
        Log("Undo");
    }

    private void RedoScene()
    {
        FinishGizmoDrag();
        if (_redo.Count == 0) return;
        var op = _redo.Pop();
        ApplySceneOp(op, forward: true);
        _undo.Push(op);
        Log("Redo");
    }

    private void RefreshTransformState()
    {
        MeshViewport.NotePickDirty();
        MeshViewport.ClearPickPoint();
        RefreshObjectParams();
        RefreshSelectedGroups();
    }

    private void ApplySceneOp(SceneOp op, bool forward)
    {
        var perf = System.Diagnostics.Stopwatch.StartNew();
        if (op.Kind == SceneOpKind.Transform)
        {
            if (op.Group != null && op.BeforeM != null && op.AfterM != null && op.BeforeC != null && op.AfterC != null)
            {
                for (int i = 0; i < op.Group.Length; i++)
                {
                    op.Group[i].Transform = forward ? op.AfterM[i] : op.BeforeM[i];
                    op.Group[i].WorldCenter = forward ? op.AfterC[i] : op.BeforeC[i];
                }
            }
            else
            {
                op.Item.Transform = forward ? op.After : op.Before;
                op.Item.WorldCenter = forward ? op.CAfter : op.CBefore;
            }
            int born = ApplyBorn(op, forward);
            RefreshTransformState();
            Log("[PERF] " + (forward ? "Redo" : "Undo") + " transform items=" + (op.Group?.Length ?? 1) + " born=" + born + " total=" + perf.ElapsedMilliseconds + " ms");
            return;
        }
        bool insert = op.Kind == SceneOpKind.Insert ? forward : !forward;
        HoldSectorTouch();
        try
        {
        if (op.Group != null && op.GroupIndex != null)
        {
            if (insert)
            {
                var order = Enumerable.Range(0, op.Group.Length).OrderBy(i => op.GroupIndex[i]).ToArray();
                for (int k = 0; k < order.Length; k++)
                {
                    int i = order[k];
                    AttachItem(op.Group[i], op.GroupIndex[i], refreshLists: false);
                }
                // AttachItem leaves only the last restored part selected. Put the whole group back.
                MeshViewport.SelectSet(op.GroupIndex);
                ForgetExtraRemoved(op);
                RestoreSceneDeleteFiles(op);
            }
            else
            {
                var order = Enumerable.Range(0, op.Group.Length).OrderByDescending(i => op.GroupIndex[i]).ToArray();
                for (int k = 0; k < order.Length; k++)
                    DetachItem(op.Group[order[k]], refreshLists: false);
                if (op.FileBackups != null && op.FileBackups.Length > 0)
                    RewriteSceneDeleteFiles(op);
                else
                    NoteExtraRemoved(op);
            }
            RefreshObjectParams();
            RefreshSelectedGroups();
            var sc = MeshViewport.CurrentScene;
            SyncSelectionPanels(sc?.SelectedIndex ?? -1);
            return;
        }
        if (insert) AttachItem(op.Item, op.Index, refreshLists: false);
        else DetachItem(op.Item, refreshLists: false);
        RefreshObjectParams();
        RefreshSelectedGroups();
        }
        finally
        {
            ReleaseSectorTouch();
            Log("[PERF] " + (forward ? "Redo" : "Undo") + " " + (insert ? "insert" : "remove") + " items=" + (op.Group?.Length ?? 1) + " total=" + perf.ElapsedMilliseconds + " ms");
        }
    }

    private int ApplyBorn(SceneOp op, bool forward)
    {
        if (op.Born == null || op.BornIndex == null || op.Born.Length == 0) return 0;
        var sc = MeshViewport.CurrentScene;
        int[] keep = MeshViewport.SelectedIndices();
        HoldSectorTouch();
        try
        {
            if (forward)
            {
                var order = Enumerable.Range(0, op.Born.Length).OrderBy(i => op.BornIndex[i]).ToArray();
                for (int k = 0; k < order.Length; k++)
                {
                    int i = order[k];
                    var item = op.Born[i];
                    if (item == null || (sc != null && sc.Items.IndexOf(item) >= 0)) continue;
                    AttachItem(item, op.BornIndex[i], refreshLists: false);
                }
            }
            else
            {
                var order = Enumerable.Range(0, op.Born.Length).OrderByDescending(i => op.BornIndex[i]).ToArray();
                for (int k = 0; k < order.Length; k++)
                {
                    var item = op.Born[order[k]];
                    if (item != null) DetachItem(item, refreshLists: false);
                }
            }
        }
        finally { ReleaseSectorTouch(); }
        sc = MeshViewport.CurrentScene;
        if (sc != null)
        {
            var still = new System.Collections.Generic.List<int>();
            for (int i = 0; i < keep.Length; i++)
            {
                int at = keep[i];
                if ((uint)at >= (uint)sc.Items.Count) continue;
                bool born = false;
                for (int b = 0; b < op.Born.Length; b++)
                    if (object.ReferenceEquals(sc.Items[at], op.Born[b])) { born = true; break; }
                if (!born) still.Add(at);
            }
            MeshViewport.SelectSet(still);
            SyncSelectionPanels(sc.SelectedIndex);
        }
        RefreshObjectParams();
        RefreshSelectedGroups();
        return op.Born.Length;
    }

    private void DeleteSelected()
    {
        if (_activeTab != "world") return;
        var sc = MeshViewport.CurrentScene;
        if (sc == null) return;
        int[] ids = MeshViewport.SelectedIndices();
        if (ids.Length == 0) return;
        Array.Sort(ids);
        var perf = System.Diagnostics.Stopwatch.StartNew();
        var selected = new System.Collections.Generic.List<LoadedScene.Item>();
        for (int i = 0; i < ids.Length; i++) selected.Add(sc.Items[ids[i]]);
        var extra = new System.Collections.Generic.List<(string Guid, string Source)>();
        ExpandSceneDeleteBundle(sc, selected, extra);
        var ordered = selected
            .Select(item => (Item: item, Index: sc.Items.IndexOf(item)))
            .Where(pair => pair.Index >= 0)
            .OrderBy(pair => pair.Index)
            .ToArray();
        var items = ordered.Select(pair => pair.Item).ToArray();
        ids = ordered.Select(pair => pair.Index).ToArray();
        if (ids.Length == 0) return;
        var backups = TryWriteSceneDeleteFiles(items, extra);
        HoldSectorTouch();
        try
        {
        for (int i = ids.Length - 1; i >= 0; i--) DetachItem(items[i], refreshLists: false);
        if (backups == null)
        {
            for (int i = 0; i < extra.Count; i++)
                SectorSaveService.NoteRemovedGuid(extra[i].Guid, extra[i].Source);
        }
        MeshViewport.Select(-1);
        SyncSelectionPanels(-1);
        _undo.Push(new SceneOp { Kind = SceneOpKind.Remove, Item = items[0], Index = ids[0], Group = items, GroupIndex = ids, ExtraRemoved = extra.ToArray(), FileBackups = backups });
        _redo.Clear();
        RefreshObjectParams();
        RefreshSelectedGroups();
        Log(ids.Length == 1 ? $"Deleted {items[0].Name}" : $"Deleted {ids.Length}");
        if (backups != null)
        {
            for (int i = 0; i < backups.Length; i++)
                RefreshSectorPayload(backups[i].File);
            Log("Delete: world file updated.");
        }
        else if (extra.Count > 0)
            Log("Delete: also marked " + extra.Count + " meshless bundle record(s) for Save world.");
        }
        finally
        {
            ReleaseSectorTouch();
            Log("[PERF] Delete items=" + ids.Length + " total=" + perf.ElapsedMilliseconds + " ms");
        }
    }

    private (string File, string Backup)[]? TryWriteSceneDeleteFiles(LoadedScene.Item[] items, System.Collections.Generic.List<(string Guid, string Source)> extra)
    {
        var byFile = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>(System.StringComparer.OrdinalIgnoreCase);
        void Add(string? guidHex, string? source)
        {
            string guid = SceneIds.Norm(guidHex);
            string file = NormPath(source);
            if (guid.Length != 32 || file.Length == 0 || !File.Exists(file)) return;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext != ".lrentdat" && ext != ".node") return;
            if (!byFile.TryGetValue(file, out var list))
            {
                list = new System.Collections.Generic.List<string>();
                byFile[file] = list;
            }
            if (!list.Contains(guid)) list.Add(guid);
        }
        if (items != null)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null || item.Terrain || item.Water) continue;
                Add(item.Guid, item.SourceFile);
            }
        }
        if (extra != null)
        {
            for (int i = 0; i < extra.Count; i++)
                Add(extra[i].Guid, extra[i].Source);
        }
        if (byFile.Count == 0) return null;

        var backups = new System.Collections.Generic.List<(string File, string Backup)>();
        bool wrote = false;
        try
        {
            foreach (var pair in byFile)
            {
                string file = pair.Key;
                string backup = file + ".before-delete-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                int n = 1;
                while (File.Exists(backup))
                    backup = file + ".before-delete-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + n++;
                File.Copy(file, backup, false);
                backups.Add((file, backup));
                bool fileWrote = false;
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    string guid = pair.Value[i];
                    WorldFile preview = WorldFile.Open(File.ReadAllBytes(file), file);
                    if (!preview.TryCollectEntityBundle(guid, out _, out _)) continue;
                    if (!WorldFile.TryDeleteEntityBundle(file, guid, out var result))
                    {
                        RestoreCopiedBackups(backups);
                        Log("Delete: file rewrite refused: " + result.Error);
                        return null;
                    }
                    fileWrote = true;
                    wrote = true;
                    Log("Delete: " + Path.GetFileName(file) + " removed " + result.DeletedCount +
                        " record(s): " + string.Join(", ", result.DeletedNames));
                    Log("Delete: backup " + backup);
                }
                if (!fileWrote)
                {
                    try { File.Delete(backup); } catch { }
                    backups.RemoveAt(backups.Count - 1);
                }
            }
            if (!wrote) return null;
            return backups.ToArray();
        }
        catch (Exception ex)
        {
            RestoreCopiedBackups(backups);
            Log("Delete: file rewrite failed: " + ex.Message);
            return null;
        }
    }

    private static void RestoreCopiedBackups(System.Collections.Generic.List<(string File, string Backup)> backups)
    {
        for (int i = 0; i < backups.Count; i++)
        {
            try { File.Copy(backups[i].Backup, backups[i].File, true); } catch { }
        }
    }

    private void RestoreSceneDeleteFiles(SceneOp op)
    {
        if (op.FileBackups == null) return;
        for (int i = 0; i < op.FileBackups.Length; i++)
        {
            try
            {
                File.Copy(op.FileBackups[i].Backup, op.FileBackups[i].File, true);
                RefreshSectorPayload(op.FileBackups[i].File);
            }
            catch (Exception ex) { Log("Undo delete restore failed: " + ex.Message); }
        }
    }

    private void RewriteSceneDeleteFiles(SceneOp op)
    {
        if (op.FileBackups == null) return;
        var items = op.Group ?? new[] { op.Item };
        var extra = new System.Collections.Generic.List<(string Guid, string Source)>();
        if (op.ExtraRemoved != null) extra.AddRange(op.ExtraRemoved);
        var rewritten = TryWriteSceneDeleteFiles(items, extra);
        if (rewritten == null) return;
        op.FileBackups = rewritten;
        for (int i = 0; i < rewritten.Length; i++)
            RefreshSectorPayload(rewritten[i].File);
    }

    private static bool IsInList(System.Windows.DependencyObject? el, System.Windows.Controls.ListBox list)
    {
        while (el != null)
        {
            if (ReferenceEquals(el, list)) return true;
            if (el is System.Windows.Media.Visual || el is System.Windows.Media.Media3D.Visual3D)
                el = System.Windows.Media.VisualTreeHelper.GetParent(el);
            else
                el = System.Windows.LogicalTreeHelper.GetParent(el);
        }
        return false;
    }

    private static bool IsEyeSource(System.Windows.DependencyObject? el)
    {
        while (el != null)
        {
            if (el is System.Windows.Controls.Button) return true;
            if (el is System.Windows.Media.Visual || el is System.Windows.Media.Media3D.Visual3D)
                el = System.Windows.Media.VisualTreeHelper.GetParent(el);
            else
                break;
        }
        return false;
    }


    private void DetachItem(LoadedScene.Item item, bool refreshLists = true)
    {
        var perf = System.Diagnostics.Stopwatch.StartNew();
        var sc = MeshViewport.CurrentScene;
        if (sc == null) return;
        int i = sc.Items.IndexOf(item);
        if (i < 0) return;
        SectorSaveService.NoteRemoved(item);
        bool listSynced = SceneMeshesList.Items.Count == sc.Items.Count;
        RemoveSectorStatItem(item);
        sc.Items.RemoveAt(i);
        MeshViewport.NoteItemRemoved(i);
        ShiftSelectionAfterRemove(sc, i);
        if (!refreshLists && listSynced && i < SceneMeshesList.Items.Count)
        {
            _syncingListSelection = true;
            try
            {
                CurrentTabState.SceneRows.RemoveAt(i);
                for (int k = i; k < SceneMeshesList.Items.Count; k++)
                    if (SceneMeshesList.Items[k] is EyeRow row) row.SceneIndex = k;
                AdjustSectorRow(item.SourceFile, -1);
            }
            finally { _syncingListSelection = false; }
            if (sc.SelectedIndex < 0) MeshViewport.Select(-1);
            SyncSelectionPanels(sc.SelectedIndex);
            Log("[PERF] Detach index=" + i + " refresh=" + refreshLists + " fast total=" + perf.ElapsedMilliseconds + " ms");
            return;
        }
        NoteSectorTouch(item.SourceFile);
        if (sc.SelectedIndex < 0) MeshViewport.Select(-1);
        RefreshScenePanels();
        SyncSelectionPanels(sc.SelectedIndex);
        Log("[PERF] Detach index=" + i + " refresh=" + refreshLists + " total=" + perf.ElapsedMilliseconds + " ms");
    }

    private void AttachItem(LoadedScene.Item item, int index, bool refreshLists = true)
    {
        var perf = System.Diagnostics.Stopwatch.StartNew();
        var sc = MeshViewport.CurrentScene ?? new LoadedScene();
        bool fresh = MeshViewport.CurrentScene == null;
        if (index < 0) index = 0;
        if (index > sc.Items.Count) index = sc.Items.Count;
        bool listSynced = !fresh && SceneMeshesList.Items.Count == sc.Items.Count;
        SectorSaveService.ForgetRemoved(item);
        sc.Items.Insert(index, item);
        if (fresh) MeshViewport.SetScene(sc);
        else MeshViewport.NoteItemInserted(index);
        AddSectorStatItem(item);
        ShiftSelectionAfterInsert(sc, index);
        MeshViewport.Select(index);
        if (!refreshLists && listSynced)
        {
            for (int k = index; k < SceneMeshesList.Items.Count; k++)
                if (SceneMeshesList.Items[k] is EyeRow row) row.SceneIndex = k + 1;
            CurrentTabState.SceneRows.Insert(index, new EyeRow(SceneRowLabel(index, item), item.SourceFile ?? "", index, EyeRow.Kind.SceneItem, item.Hidden));
            AdjustSectorRow(item.SourceFile, 1);
            SyncSelectionPanels(index);
            Log("[PERF] Attach index=" + index + " refresh=" + refreshLists + " fast total=" + perf.ElapsedMilliseconds + " ms");
            return;
        }
        NoteSectorTouch(item.SourceFile);
        RefreshScenePanels();
        SyncSelectionPanels(index);
        Log("[PERF] Attach index=" + index + " refresh=" + refreshLists + " total=" + perf.ElapsedMilliseconds + " ms");
    }

    private static void ShiftSelectionAfterRemove(LoadedScene sc, int removed)
    {
        for (int i = sc.Selected.Count - 1; i >= 0; i--)
        {
            if (sc.Selected[i] == removed) sc.Selected.RemoveAt(i);
            else if (sc.Selected[i] > removed) sc.Selected[i]--;
        }
        if (sc.SelectedIndex == removed) sc.SelectedIndex = sc.Selected.Count == 0 ? -1 : sc.Selected[sc.Selected.Count - 1];
        else if (sc.SelectedIndex > removed) sc.SelectedIndex--;
    }

    private static void ShiftSelectionAfterInsert(LoadedScene sc, int index)
    {
        for (int i = 0; i < sc.Selected.Count; i++)
            if (sc.Selected[i] >= index) sc.Selected[i]++;
        if (sc.SelectedIndex >= index) sc.SelectedIndex++;
    }

    private void AdjustSectorRow(string? source, int delta)
    {
        _ = delta;
        NoteSectorTouch(source);
    }
}
