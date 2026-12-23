using System.Linq;
using System.Text;
using System.Windows;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private void CopyObjectParamLines()
    {
        if (ObjectParamsList.SelectedItems.Count == 0) return;
        var picked = new System.Collections.Generic.HashSet<int>();
        foreach (var obj in ObjectParamsList.SelectedItems)
        {
            int i = ObjectParamsList.Items.IndexOf(obj);
            if (i >= 0) picked.Add(i);
        }
        var sb = new StringBuilder();
        for (int i = 0; i < ObjectParamsList.Items.Count; i++)
        {
            if (!picked.Contains(i)) continue;
            if (sb.Length > 0) sb.AppendLine();
            sb.Append(ObjectParamsList.Items[i]?.ToString() ?? "");
        }
        if (sb.Length == 0) return;
        try
        {
            System.Windows.Clipboard.SetText(sb.ToString());
            Log(picked.Count == 1 ? "Copied 1 object param line" : "Copied " + picked.Count + " object param lines");
        }
        catch (Exception ex) { Log("Copy object params: " + ex.Message); }
    }

    private void CopySceneSelection()
    {
        if (_activeTab != "world") return;
        var sc = MeshViewport.CurrentScene;
        if (sc == null) return;
        int[] ids = MeshViewport.SelectedIndices();
        if (ids.Length == 0) return;
        Array.Sort(ids);
        _sceneClip.Clear();
        _pasteGen = 0;
        int skipped = 0;
        for (int n = 0; n < ids.Length; n++)
        {
            int i = ids[n];
            if ((uint)i >= (uint)sc.Items.Count) continue;
            var it = sc.Items[i];
            if (it.Terrain || it.Water) { skipped++; continue; }
            _sceneClip.Add(SnapshotItem(it));
        }
        if (_sceneClip.Count == 0)
        {
            Log(skipped > 0 ? "Copy skipped landscape and water" : "Copy: nothing selected");
            return;
        }
        string sector = System.IO.Path.GetFileName(_sceneClip[0].SourceFile ?? "");
        Log(_sceneClip.Count == 1
            ? "Copied " + SceneItemCaption(_sceneClip[0]) + (string.IsNullOrEmpty(sector) ? "" : " from " + sector)
            : "Copied " + _sceneClip.Count + (string.IsNullOrEmpty(sector) ? "" : " from " + sector));
    }

    private void PasteSceneClip()
    {
        var perf = System.Diagnostics.Stopwatch.StartNew();
        if (_activeTab != "world" || _sceneClip.Count == 0)
        {
            if (_sceneClip.Count == 0) Log("Paste: nothing copied");
            return;
        }
        var scene = MeshViewport.CurrentScene ?? new LoadedScene();
        bool fresh = MeshViewport.CurrentScene == null;
        if (fresh) _sceneBuiltFromIndex = false;
        _pasteGen++;
        var delta = new System.Numerics.Vector3(200f * _pasteGen, 0f, 0f);
        bool listSynced = !fresh && SceneMeshesList.Items.Count == scene.Items.Count;
        var made = new LoadedScene.Item[_sceneClip.Count];
        var idxs = new int[_sceneClip.Count];
        for (int n = 0; n < _sceneClip.Count; n++)
        {
            var item = CloneSnapshot(_sceneClip[n], NewSceneGuid(scene), delta);
            scene.Items.Add(item);
            AddSectorStatItem(item);
            int index = scene.Items.Count - 1;
            made[n] = item;
            idxs[n] = index;
            if (listSynced)
                CurrentTabState.SceneRows.Add(new EyeRow(SceneRowLabel(index, item), item.SourceFile ?? "", index, EyeRow.Kind.SceneItem, false));
        }
        if (fresh) MeshViewport.SetScene(scene);
        else MeshViewport.NoteSceneGrew();
        if (!listSynced) RefreshScenePanels();
        if (idxs.Length == 1) MeshViewport.Select(idxs[0]);
        else
        {
            MeshViewport.SelectSet(idxs);
            if ((MeshViewport.CurrentScene?.SelectedIndex ?? -1) < 0) MeshViewport.Select(idxs[idxs.Length - 1]);
        }
        int show = MeshViewport.CurrentScene?.SelectedIndex ?? idxs[idxs.Length - 1];
        if (show < 0) show = idxs[idxs.Length - 1];
        _syncingListSelection = true;
        try
        {
            if (show >= 0 && show < SceneMeshesList.Items.Count)
            {
                SceneMeshesList.SelectedIndex = show;
                SceneMeshesList.ScrollIntoView(SceneMeshesList.Items[show]);
            }
        }
        finally { _syncingListSelection = false; }
        _undo.Push(new SceneOp { Kind = SceneOpKind.Insert, Item = made[0], Index = idxs[0], Group = made, GroupIndex = idxs });
        _redo.Clear();
        int have = _filterHave;
        for (int n = 0; n < made.Length; n++) have |= FilterKindBit(made[n].Kind);
        if (have != _filterHave) { _filterHave = have; SyncFilterChecks(); }
        _listsHeld = false;
        AnnotateSectorRowsForSources(made.Select(x => x.SourceFile));
        RefreshOpenPayload(made[0].SourceFile);
        RefreshObjectParams();
        RefreshSelectedGroups();
        string sector = System.IO.Path.GetFileName(made[0].SourceFile ?? "");
        Log("Pasted " + made.Length + " into " + (string.IsNullOrEmpty(sector) ? "the same source" : sector)
            + ", new GUID, shifted " + (200 * _pasteGen) + " cm east. Save world copies that entity into the same file.");
        Log("[PERF] Paste items=" + made.Length + " total=" + perf.ElapsedMilliseconds + " ms");
    }

    private static LoadedScene.Item SnapshotItem(LoadedScene.Item src)
    {
        return new LoadedScene.Item
        {
            Mesh = src.Mesh,
            Transform = src.Transform,
            OriginalTransform = src.Transform,
            TextureDds = src.TextureDds,
            WorldCenter = src.WorldCenter,
            OriginalWorldCenter = src.WorldCenter,
            WorldRadius = src.WorldRadius,
            LocalMin = src.LocalMin,
            LocalMax = src.LocalMax,
            Name = src.Name,
            SourceFile = src.SourceFile,
            Guid = src.Guid,
            DonorGuid = src.DonorGuid,
            Template = src.Template,
            ViewportOnly = src.ViewportOnly,
            Hidden = false,
            Terrain = src.Terrain,
            Water = src.Water,
            Kind = src.Kind
        };
    }

    private static LoadedScene.Item CloneSnapshot(LoadedScene.Item src, string guid, System.Numerics.Vector3 delta)
    {
        var tr = src.Transform * System.Numerics.Matrix4x4.CreateTranslation(delta);
        var center = src.WorldCenter + delta;
        return new LoadedScene.Item
        {
            Mesh = src.Mesh,
            Transform = tr,
            OriginalTransform = tr,
            TextureDds = src.TextureDds,
            WorldCenter = center,
            OriginalWorldCenter = center,
            WorldRadius = src.WorldRadius,
            LocalMin = src.LocalMin,
            LocalMax = src.LocalMax,
            Name = src.Name,
            SourceFile = src.SourceFile,
            Guid = guid,
            DonorGuid = SceneIds.Norm(src.DonorGuid).Length == 32 ? src.DonorGuid : src.Guid,
            Template = src.Template,
            ViewportOnly = src.ViewportOnly,
            Hidden = false,
            Terrain = false,
            Water = false,
            Kind = src.Kind,
            Inserted = true
        };
    }

    private static string SceneItemCaption(LoadedScene.Item it)
    {
        string name = (it.Name ?? "").Trim();
        if (name.Length == 0 || string.Equals(name, "Root", StringComparison.OrdinalIgnoreCase))
        {
            string src = it.Mesh?.SourceName ?? "";
            string leaf = System.IO.Path.GetFileName(src);
            if (!string.IsNullOrWhiteSpace(leaf)) return leaf;
        }
        return name.Length == 0 ? "(unnamed)" : name;
    }

    private static string SceneRowLabel(int index, LoadedScene.Item it) => $"[{index}] {SceneItemCaption(it)}";

    private static string ObjectFileName(LoadedScene.Item it)
    {
        string leaf = System.IO.Path.GetFileName(it.Mesh?.SourceName ?? "");
        if (!string.IsNullOrWhiteSpace(leaf)) return leaf;
        leaf = System.IO.Path.GetFileName((it.Name ?? "").Replace('/', '\\'));
        if (!string.IsNullOrWhiteSpace(leaf) && !string.Equals(leaf, "Root", StringComparison.OrdinalIgnoreCase))
            return leaf;
        return "(unnamed)";
    }
}
