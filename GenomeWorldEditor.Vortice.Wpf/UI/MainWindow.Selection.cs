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
        MeshViewport.AllowTerrainPick = on;
    }

    private void TryPick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (viewport == null)
            return;

        var sw = System.Diagnostics.Stopwatch.StartNew();

        SyncProxyPick();

        bool arm = _armFp;

        int idx = MeshViewport.Pick(
            (float)p.X,
            (float)p.Y,
            (float)viewport.ActualWidth,
            (float)viewport.ActualHeight,
            _camera,
            arm);

        long pickMs = sw.ElapsedMilliseconds;
        sw.Restart();

        if (arm && TakeArmedFreePoint(idx))
        {
            ClearSectorCellSelection();
            return;
        }

        var scene = MeshViewport.CurrentScene;

        if (MeshViewport.AllowTerrainPick &&
            _sectorCells.Count > 0 &&
            scene != null &&
            (uint)idx < (uint)scene.Items.Count &&
            scene.Items[idx].Terrain)
        {
            HighlightSectorUnderLand();
        }
        else
        {
            ClearSectorCellSelection();
        }

        long sectorMs = sw.ElapsedMilliseconds;
        sw.Restart();

        bool componentMode =
            (System.Windows.Input.Keyboard.Modifiers &
             System.Windows.Input.ModifierKeys.Alt) != 0;

        if (componentMode ||
            scene == null ||
            !TrySelectLogicalEntity(scene, idx))
        {
            MeshViewport.Select(idx);
        }

        long selectMs = sw.ElapsedMilliseconds;
        sw.Restart();

        SyncSelectionPanels(scene?.SelectedIndex ?? idx);

        long panelsMs = sw.ElapsedMilliseconds;

        Log(
            $"[PERF] Pick={pickMs} ms | " +
            $"Sector={sectorMs} ms | " +
            $"Selection={selectMs} ms | " +
            $"Panels={panelsMs} ms");

        if (scene != null &&
            idx >= 0 &&
            idx < scene.Items.Count)
        {
            var it = scene.Items[idx];

            Log($"Selected [{idx}] {it.Name} " +
                $"center={it.WorldCenter} " +
                $"r={it.WorldRadius:0.##}");
        }
        else
        {
            Log("Pick: no selection");
        }
    }

    private void TogglePick(FrameworkElement? viewport, System.Windows.Point p)
    {
        if (viewport == null) return;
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

    private bool TrySelectLogicalEntity(
    LoadedScene scene, int index)
    {
        if (_activeTab != "world")
            return false;

        if ((uint)index >= (uint)scene.Items.Count)
            return false;

        var picked = scene.Items[index];

        if (!IsActorFamily(picked))
            return false;

        if (!TryNpcHome(picked, out var home) ||
            home == null)
            return false;

        var parts = GatherActorParts(
            scene,
            new[] { picked },
            true);

        var indices = new List<int>();

        foreach (var part in parts)
        {
            if (!MeshViewport.CanGroupSelect(part))
                continue;

            int i = scene.Items.IndexOf(part);

            if (i >= 0 && i != index)
                indices.Add(i);
        }

        // Последний индекс становится основным.
        indices.Add(index);

        MeshViewport.SelectSet(indices);

        Log($"Entity selected: {home.Name} " +
            $"[{home.Guid}], components: {indices.Count}");

        return true;
    }
}
