using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private bool TryDeleteSelectedSectorEntity()
    {
        if (SectorDataList?.SelectedItem is not EyeRow row) return false;
        if (!IsSectorPayloadEntityRow(row)) return false;
        DeleteSectorPayloadEntity(row);
        return true;
    }

    private static bool IsSectorPayloadEntityRow(EyeRow row)
    {
        if (row == null || row.Mode != EyeRow.Kind.Entity) return false;
        if (!string.IsNullOrEmpty(row.Tag) && row.Tag.StartsWith("manifest-", StringComparison.Ordinal))
            return false;
        if (SceneIds.Norm(row.Tag).Length != 32) return false;
        int cut = row.Key.IndexOf('\u001f');
        if (cut <= 0) return false;
        string file = row.Key.Substring(0, cut);
        string ext = Path.GetExtension(file).ToLowerInvariant();
        return ext == ".lrentdat" || ext == ".node";
    }

    private void DeleteSectorPayloadEntity(EyeRow row)
    {
        if (!IsSectorPayloadEntityRow(row))
        {
            Log("Delete entity: select a .lrentdat or .node entity row in Sector Data.");
            return;
        }

        int cut = row.Key.IndexOf('\u001f');
        string file = NormPath(row.Key.Substring(0, cut));
        string guid = SceneIds.Norm(row.Tag);
        string label = string.IsNullOrWhiteSpace(row.Label) ? guid : row.Label;
        if (!File.Exists(file))
        {
            MessageBox.Show(this, "The source file is missing:\n" + file, "Delete entity",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        WorldFile preview;
        List<int> indices;
        try
        {
            preview = WorldFile.Open(File.ReadAllBytes(file), file);
            if (!preview.TryCollectEntityBundle(guid, out indices, out string collectError))
            {
                MessageBox.Show(this, collectError, "Delete entity", MessageBoxButton.OK, MessageBoxImage.Warning);
                Log("Delete entity refused: " + collectError);
                return;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not read " + Path.GetFileName(file) + ":\n" + ex.Message,
                "Delete entity", MessageBoxButton.OK, MessageBoxImage.Error);
            Log("Delete entity read error: " + ex.Message);
            return;
        }

        var names = new List<string>();
        for (int i = 0; i < indices.Count; i++)
        {
            string name = preview.Ents[indices[i]].Name;
            names.Add(string.IsNullOrWhiteSpace(name) ? "(unnamed)" : name);
        }

        var answer = MessageBox.Show(this,
            "Delete " + label + " from " + Path.GetFileName(file) + "?\n\n" +
            "This removes " + indices.Count + " record(s) from the world file:\n" +
            string.Join(", ", names) + "\n\n" +
            "A backup copy is written next to the file.",
            "Delete entity", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        string backup = file + ".before-delete-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        try
        {
            File.Copy(file, backup, false);
            if (!WorldFile.TryDeleteEntityBundle(file, guid, out var result))
            {
                try { File.Delete(backup); } catch { }
                MessageBox.Show(this, result.Error, "Delete entity", MessageBoxButton.OK, MessageBoxImage.Error);
                Log("Delete entity failed: " + result.Error);
                return;
            }

            DetachDeletedSceneGuids(file, result.DeletedGuids);
            try { MeshViewport.CurrentScene?.InvalidateSourceIndex(); } catch { }
            RefreshSectorPayload(file);
            Log("Delete entity: " + Path.GetFileName(file) + " removed " + result.DeletedCount +
                " record(s): " + string.Join(", ", result.DeletedNames));
            Log("Delete entity: backup " + backup);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Delete entity failed: " + ex.Message, "Delete entity",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Log("Delete entity exception: " + ex);
        }
    }

    private void DetachDeletedSceneGuids(string file, List<string> guids)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || guids == null || guids.Count == 0) return;
        var want = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < guids.Count; i++)
        {
            string guid = SceneIds.Norm(guids[i]);
            if (guid.Length == 32) want.Add(guid);
        }
        if (want.Count == 0) return;

        var remove = new List<LoadedScene.Item>();
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (item == null) continue;
            string guid = SceneIds.Norm(item.Guid);
            if (guid.Length != 32 || !want.Contains(guid)) continue;
            if (!string.IsNullOrEmpty(item.SourceFile) &&
                !string.Equals(NormPath(item.SourceFile), NormPath(file), StringComparison.OrdinalIgnoreCase))
                continue;
            remove.Add(item);
        }
        if (remove.Count == 0) return;
        HoldSectorTouch();
        try
        {
            for (int i = 0; i < remove.Count; i++)
            {
                DetachItem(remove[i], refreshLists: false);
                SectorSaveService.ForgetRemoved(remove[i]);
            }
            MeshViewport.Select(-1);
            SyncSelectionPanels(-1);
            RefreshScenePanels();
        }
        finally { ReleaseSectorTouch(); }
    }

    private void ExpandSceneDeleteBundle(LoadedScene scene, List<LoadedScene.Item> items, List<(string Guid, string Source)> extra)
    {
        if (scene == null || items == null) return;
        var files = new Dictionary<string, WorldFile>(StringComparer.OrdinalIgnoreCase);
        var seenItems = new HashSet<LoadedScene.Item>();
        for (int i = 0; i < items.Count; i++) seenItems.Add(items[i]);
        var extraSeen = new HashSet<string>(StringComparer.Ordinal);

        int original = items.Count;
        for (int i = 0; i < original; i++)
        {
            var item = items[i];
            if (item == null) continue;
            string guid = SceneIds.Norm(item.Guid);
            string source = item.SourceFile ?? "";
            if (guid.Length != 32 || !SectorSaveService.IsSectorFile(source)) continue;
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (ext != ".lrentdat" && ext != ".node") continue;

            if (!files.TryGetValue(source, out WorldFile? file) || file == null)
            {
                try { file = WorldFile.Open(File.ReadAllBytes(source), source); }
                catch { continue; }
                files[source] = file;
            }
            if (!file.TryCollectEntityBundle(guid, out List<int> indices, out _)) continue;
            for (int n = 0; n < indices.Count; n++)
            {
                string bundleGuid = SceneIds.Norm(Convert.ToHexString(file.Ents[indices[n]].Guid));
                if (bundleGuid.Length != 32) continue;
                LoadedScene.Item? sceneItem = FindSceneItemByGuid(scene, bundleGuid, source);
                if (sceneItem != null)
                {
                    if (seenItems.Add(sceneItem)) items.Add(sceneItem);
                    continue;
                }
                string key = bundleGuid + "|" + NormPath(source);
                if (!extraSeen.Add(key)) continue;
                extra.Add((bundleGuid, source));
            }
        }
    }

    private static LoadedScene.Item? FindSceneItemByGuid(LoadedScene scene, string guid, string source)
    {
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (item == null) continue;
            if (SceneIds.Norm(item.Guid) != guid) continue;
            if (!string.IsNullOrEmpty(item.SourceFile) &&
                !string.Equals(item.SourceFile, source, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Path.GetFullPath(item.SourceFile), Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase))
                continue;
            return item;
        }
        return null;
    }

    private static void NoteExtraRemoved(SceneOp op)
    {
        if (op.ExtraRemoved == null) return;
        for (int i = 0; i < op.ExtraRemoved.Length; i++)
            SectorSaveService.NoteRemovedGuid(op.ExtraRemoved[i].Guid, op.ExtraRemoved[i].Source);
    }

    private static void ForgetExtraRemoved(SceneOp op)
    {
        if (op.ExtraRemoved == null) return;
        for (int i = 0; i < op.ExtraRemoved.Length; i++)
            SectorSaveService.ForgetRemovedGuid(op.ExtraRemoved[i].Guid);
    }
}
