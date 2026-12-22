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
    private bool _syncingListSelection;

    private readonly System.Collections.Generic.Dictionary<string, int> _sectorRowByKey = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.HashSet<string> _sectorExpanded = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.List<LoadedScene.Item> _sceneClip = new();
    private int _pasteGen;
    private bool _sectorTreeReady;
    private bool _listsHeld;
    private bool _sectorTouchHold;
    private readonly System.Collections.Generic.HashSet<string> _sectorTouched = new(System.StringComparer.OrdinalIgnoreCase);
    private bool _sectorRootOpened;
    private string? _sectorTreeRoot;

    private int _sectorFillGen;
    private readonly System.Collections.Generic.Dictionary<string, int> _sectorFillToken = new(System.StringComparer.OrdinalIgnoreCase);
    private System.Collections.Generic.Dictionary<string, (int count, int hidden)>? _sectorStatFiles;
    private System.Collections.Generic.Dictionary<string, (int count, int hidden)>? _sectorStatDirs;
    private readonly System.Collections.Generic.Dictionary<string, PayloadRow[]> _payloadCache = new(System.StringComparer.OrdinalIgnoreCase);
    private string _sectorFocusFile = "";
    private string _sectorFocusGuid = "";
    private readonly System.Collections.Generic.HashSet<string> _payloadLoading = new(System.StringComparer.OrdinalIgnoreCase);
    private bool _syncNav;
    private bool _sectorStemsReady;
    private readonly System.Collections.Generic.Dictionary<string, string> _sectorStemFolder = new(System.StringComparer.OrdinalIgnoreCase);
    private readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>> _secNameCache = new(System.StringComparer.OrdinalIgnoreCase);
    private string? _soloSectorKey;
    private System.Collections.Generic.Dictionary<LoadedScene.Item, bool>? _soloPrevHidden;
    private bool _assignArmed;
    private readonly System.Collections.Generic.List<LoadedScene.Item> _assignItems = new();

    private void SceneMeshesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        try
        {
            if (_syncingListSelection) return;
            if (SceneMeshesList.SelectedIndex < 0) return;
            MeshViewport.Select(SceneMeshesList.SelectedIndex);
            if (ChkSectorAutofocus.IsChecked == true)
                HighlightSectorRow(SceneMeshesList.SelectedIndex);
            RefreshObjectParams();
        }
        catch (Exception ex) { Log("SceneMeshesList select error: " + ex.Message); }
    }

    private void SyncSelectionPanels(int idx)
    {
        _syncingListSelection = true;
        try
        {
            var scene = MeshViewport.CurrentScene;
            if (scene != null && SceneMeshesList.Items.Count != scene.Items.Count)
                RefreshScenePanels();
            if (idx >= 0 && idx < SceneMeshesList.Items.Count)
            {
                SceneMeshesList.SelectedIndex = idx;
                SceneMeshesList.ScrollIntoView(SceneMeshesList.SelectedItem);
                if (ChkSectorAutofocus.IsChecked == true)
                    HighlightSectorRow(idx);
                FocusProxyLandscape(idx);
            }
            else
            {
                SceneMeshesList.SelectedIndex = -1;
                if (ChkSectorAutofocus.IsChecked == true)
                    SectorDataList.SelectedIndex = -1;
            }
        }
        finally { _syncingListSelection = false; }
        RefreshObjectParams();
    }

    private void HighlightSectorRow(int sceneIndex)
    {
        FocusPickedEntity(sceneIndex);
    }

    private static void CenterListIndex(System.Windows.Controls.ListBox list, int index)
    {
        if (index < 0 || index >= list.Items.Count) return;
        list.UpdateLayout();
        var sv = FindScrollViewer(list);
        if (sv == null)
        {
            list.ScrollIntoView(list.Items[index]);
            return;
        }
        double view = sv.ViewportHeight;
        if (double.IsNaN(view) || view < 1)
        {
            list.ScrollIntoView(list.Items[index]);
            list.UpdateLayout();
            view = sv.ViewportHeight;
        }
        double offset = index - Math.Max(0, view - 1) * 0.5;
        if (offset < 0) offset = 0;
        sv.ScrollToVerticalOffset(offset);
    }

    private static System.Windows.Controls.ScrollViewer? FindScrollViewer(System.Windows.DependencyObject root)
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is System.Windows.Controls.ScrollViewer sv) return sv;
            var deep = FindScrollViewer(child);
            if (deep != null) return deep;
        }
        return null;
    }

    private void FocusProxyLandscape(int sceneIndex)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || (uint)sceneIndex >= (uint)scene.Items.Count) return;
        var it = scene.Items[sceneIndex];
        if (!it.Terrain) return;
        string fn = System.IO.Path.GetFileName(string.IsNullOrEmpty(it.SourceFile) ? (it.Name ?? "") : it.SourceFile);
        if (string.IsNullOrEmpty(fn)) return;
        int n = Math.Min(_proxyLandscapePaths.Count, ProxyLandscapesList.Items.Count);
        for (int i = 0; i < n; i++)
        {
            string row = System.IO.Path.GetFileName(_proxyLandscapePaths[i]);
            if (!string.Equals(row, fn, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(it.Name, row, StringComparison.OrdinalIgnoreCase))
                continue;
            ProxyLandscapesList.SelectedIndex = i;
            CenterListIndex(ProxyLandscapesList, i);
            return;
        }
    }

    private void SceneMeshesList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (SceneMeshesList.SelectedIndex < 0) return;
            MeshViewport.Select(SceneMeshesList.SelectedIndex);
            RefreshObjectParams();
            MeshViewport.FocusSelected(_camera);
            Log($"Focus scene item #{SceneMeshesList.SelectedIndex}");
        }
        catch (Exception ex) { Log("SceneMeshesList focus error: " + ex.Message); }
    }

    private void EyeToggle_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            if (sender is not System.Windows.Controls.Button btn || btn.DataContext is not EyeRow row) return;
            e.Handled = true;
            var scene = _demoWorld.Context.Scene ?? MeshViewport.CurrentScene;
            if (scene == null) { Log("Eye toggle: no scene"); return; }
            bool hidden = !RowIsHidden(scene, row);
            int n = SetRowHidden(scene, row, hidden);
            if (row.Mode == EyeRow.Kind.SceneItem)
            {
                row.SetHidden(hidden);
                if (!hidden) MarkFileEyesShown(scene, row.SceneIndex);
            }
            else
                PaintMatchingEyes(scene, row, hidden);
            Log(hidden ? $"Hidden: {row.Label} ({n})" : $"Shown: {row.Label} ({n})");
        }
        catch (Exception ex) { Log("Eye toggle error: " + ex.Message); }
    }

    private bool RowIsHidden(LoadedScene scene, EyeRow row)
    {
        if (row.Mode == EyeRow.Kind.SceneItem)
            return row.SceneIndex >= 0 && row.SceneIndex < scene.Items.Count && scene.Items[row.SceneIndex].Hidden;
        bool any = false;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            if (!EyeMatches(scene.Items[i], row)) continue;
            any = true;
            if (!scene.Items[i].Hidden) return false;
        }
        return any;
    }

    private int SetRowHidden(LoadedScene scene, EyeRow row, bool hidden)
    {
        if (row.Mode == EyeRow.Kind.SceneItem)
        {
            if (row.SceneIndex >= 0 && row.SceneIndex < scene.Items.Count)
            {
                scene.Items[row.SceneIndex].Hidden = hidden;
                return 1;
            }
            return 0;
        }
        int n = 0;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            if (!EyeMatches(scene.Items[i], row)) continue;
            scene.Items[i].Hidden = hidden;
            n++;
        }
        return n;
    }

    private bool EyeMatches(LoadedScene.Item it, EyeRow row)
    {
        switch (row.Mode)
        {
            case EyeRow.Kind.Folder:
                return ItemInFolder(it, row.Key);
            case EyeRow.Kind.SourceFile:
                return ItemMatchesFile(it, row.Key);
            case EyeRow.Kind.LandscapeFile:
                return string.Equals(System.IO.Path.GetFileName(it.SourceFile ?? ""), row.Key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(it.Name ?? "", row.Key, StringComparison.OrdinalIgnoreCase);
            case EyeRow.Kind.SectorFile:
                string leaf = System.IO.Path.GetFileName(row.Key) ?? row.Key;
                string src = it.SourceFile ?? "";
                return string.Equals(src, row.Key, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(leaf) && src.IndexOf(leaf, StringComparison.OrdinalIgnoreCase) >= 0);
            case EyeRow.Kind.Entity:
                return row.Tag.Length == 32 && string.Equals(it.Guid, row.Tag, StringComparison.OrdinalIgnoreCase);
            default:
                return false;
        }
    }

    private void PaintMatchingEyes(LoadedScene scene, EyeRow source, bool hidden)
    {
        source.SetHidden(hidden);
        foreach (var obj in SceneMeshesList.Items)
        {
            if (obj is not EyeRow row || row.Mode != EyeRow.Kind.SceneItem) continue;
            if (row.SceneIndex < 0 || row.SceneIndex >= scene.Items.Count) continue;
            if (EyeMatches(scene.Items[row.SceneIndex], source))
                row.SetHidden(hidden);
        }
    }

    private void MarkFileEyesShown(LoadedScene scene, int index)
    {
        if (index < 0 || index >= scene.Items.Count) return;
        var it = scene.Items[index];
        void Show(System.Windows.Controls.ListBox box)
        {
            foreach (var obj in box.Items)
            {
                if (obj is EyeRow row && row.Mode != EyeRow.Kind.SceneItem && EyeMatches(it, row))
                    row.SetHidden(false);
            }
        }
        Show(SectorDataList);
        Show(ProxyLandscapesList);
        Show(ProxySectorList);
    }

    private void SyncEyeGlyphs(LoadedScene? scene, bool includeScene = true)
    {
        void Sync(System.Windows.Controls.ListBox box)
        {
            foreach (var obj in box.Items)
            {
                if (obj is not EyeRow row) continue;
                row.SetHidden(scene != null && RowIsHidden(scene, row));
            }
        }
        if (includeScene) Sync(SceneMeshesList);
        Sync(ProxyLandscapesList);
        Sync(ProxySectorList);
    }

    private void RefreshScenePanels()
    {
        bool syncing = _syncingListSelection;
        _syncingListSelection = true;
        try
        {
            EnsureFreePoints();
            // Preserve row objects and scroll position across tab changes.
            var tab = CurrentTabState;
            var rows = tab.SceneRows;
            ObjectParamsList.Items.Clear();
            var scene = MeshViewport.CurrentScene;
            int count = scene?.Items.Count ?? 0;
            // Populate bulk replacements off the visual tree, then bind once.
            bool replace = count > 0 && Math.Abs(rows.Count - count) > 256;
            if (replace) rows = new System.Collections.ObjectModel.ObservableCollection<EyeRow>();
            if (count == 0 && rows.Count != 0) rows.Clear();
            while (rows.Count > count) rows.RemoveAt(rows.Count - 1);
            int have = 0;
            if (scene == null)
            {
                if (!_listsHeld)
                {
                    if (!_sectorTreeReady) RebuildSectorTree();
                    else AnnotateSectorRows();
                }
                RefreshSelectedGroups();
                if (have != _filterHave) { _filterHave = have; SyncFilterChecks(); }
                return;
            }

            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                have |= FilterKindBit(it.Kind);
                string key = it.SourceFile ?? "";
                string label = SceneRowLabel(i, it);
                var old = i < rows.Count ? rows[i] : null;
                if (old != null && old.Key == key && old.SceneIndex == i)
                {
                    if (old.Label != label) old.SetLabel(label);
                    old.SetHidden(it.Hidden);
                    continue;
                }
                var row = new EyeRow(label, key, i, EyeRow.Kind.SceneItem, it.Hidden);
                if (i == rows.Count) rows.Add(row);
                else rows[i] = row;
            }
            if (replace)
            {
                tab.SceneRows = rows;
                SceneMeshesList.ItemsSource = rows;
            }

            if (!_listsHeld)
            {
                if (!_sectorTreeReady) RebuildSectorTree();
                else AnnotateSectorRows();
            }

            SceneMeshesList.SelectedIndex = scene.SelectedIndex >= 0 && scene.SelectedIndex < count ? scene.SelectedIndex : -1;
            SyncEyeGlyphs(scene, includeScene: false);
            RefreshObjectParams();
            RefreshSelectedGroups();
            if (have != _filterHave)
            {
                _filterHave = have;
                SyncFilterChecks();
            }
        }
        catch (Exception ex) { Log("RefreshScenePanels error: " + ex.Message); }
        finally { _syncingListSelection = syncing; }
    }

    private void RefreshObjectParams()
    {
        ++_nativeInspectorVersion;

        try
        {
            ObjectParamsList.Items.Clear();
            var scene = MeshViewport.CurrentScene;
            if (scene == null) return;
            int idx = scene.SelectedIndex;
            if (idx < 0 || idx >= scene.Items.Count) { ObjectParamsList.Items.Add("No selection"); return; }
            var it = scene.Items[idx];
            ObjectParamsList.Items.Add($"Name: {ObjectFileName(it)}");
            ObjectParamsList.Items.Add($"SourceFile: {ShownSource(it.SourceFile)}");
            ObjectParamsList.Items.Add($"GUID: {it.Guid}");
            ObjectParamsList.Items.Add($"Template: {it.Template}");
            AppendEntityCard(it.Guid);
            AppendNativeEntityCard(it.Guid, it.SourceFile);
            ObjectParamsList.Items.Add($"WorldCenter: {it.WorldCenter.X:0.###}, {it.WorldCenter.Y:0.###}, {it.WorldCenter.Z:0.###}");
            ObjectParamsList.Items.Add($"Radius: {it.WorldRadius:0.###}");
            ObjectParamsList.Items.Add($"LocalMin: {it.LocalMin.X:0.###}, {it.LocalMin.Y:0.###}, {it.LocalMin.Z:0.###}");
            ObjectParamsList.Items.Add($"LocalMax: {it.LocalMax.X:0.###}, {it.LocalMax.Y:0.###}, {it.LocalMax.Z:0.###}");
            if (it.Mesh?.SubMeshes != null)
            {
                ObjectParamsList.Items.Add($"Submeshes: {it.Mesh.SubMeshes.Length}");
                for (int si = 0; si < it.Mesh.SubMeshes.Length; si++)
                {
                    var sm = it.Mesh.SubMeshes[si];
                    ObjectParamsList.Items.Add($"  [{si}] mat={sm.MaterialName} verts={sm.Vertices?.Length ?? 0} tris={(sm.Indices?.Length ?? 0)/3} tex={(sm.TextureDds != null ? "yes" : "no")}");
                }
            }
        }
        catch (Exception ex) { Log("RefreshObjectParams error: " + ex.Message); }
        finally { RefreshSelectedGroups(); }
    }

    private void AppendEntityCard(string guid)
    {
        if (_entityBook != null)
        {
            string card = _entityBook.Card(guid);
            if (card.Length == 0)
            {
                ObjectParamsList.Items.Add("Parent: this picture has no entity record");
                return;
            }
            string[] lines = card.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length > 0) ObjectParamsList.Items.Add(line);
            }
            return;
        }
        if (!string.IsNullOrEmpty(_rawProjectDir))
            ObjectParamsList.Items.Add("Parent: decompile this world again to read parents and property sets");
    }
}
