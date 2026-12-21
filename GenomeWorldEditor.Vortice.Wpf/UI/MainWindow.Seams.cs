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
    private sealed class SeamHit
    {
        public string Title = "";
        public readonly System.Collections.Generic.List<LoadedScene.Item> Copies = new();
    }

    private void SeamCheck_Click(object sender, RoutedEventArgs e)
    {
        var scene = MeshViewport.CurrentScene;
        PruneLandSectors(scene);
        if (scene == null || _landSectors.Count < 2)
        {
            MessageBox.Show(this,
                "Sector objects from two landscapes are required.\nImport replaces the previous set. Use Merge sector data for the second landscape.",
                "Seams 20 m");
            return;
        }

        const float pad = 2000f;
        var boxes = new System.Collections.Generic.List<(string name, Vector3 min, Vector3 max)>();
        var missing = new System.Collections.Generic.List<string>();
        foreach (var kv in _landSectors)
        {
            LoadedScene.Item? land = null;
            for (int i = 0; i < scene.Items.Count; i++)
            {
                var it = scene.Items[i];
                if (it == null || !it.Terrain) continue;
                if (string.Equals(LandFileName(it), kv.Key, StringComparison.OrdinalIgnoreCase)) { land = it; break; }
            }
            if (land != null && WorldProxyImportService.TryLandscapeRenderAabb(land, out var min, out var max))
                boxes.Add((kv.Key, min, max));
            else
                missing.Add(kv.Key);
        }
        if (boxes.Count < 2)
        {
            MessageBox.Show(this,
                "Fewer than two imports have a landscape box. Import the Landscape_Cell meshes first.",
                "Seams 20 m");
            return;
        }

        var owner = new System.Collections.Generic.Dictionary<LoadedScene.Item, System.Collections.Generic.List<string>>();
        foreach (var kv in _landSectors)
        {
            var pack = kv.Value.Items;
            for (int i = 0; i < pack.Count; i++)
            {
                var it = pack[i];
                if (it == null || it.Terrain || it.Mesh == null) continue;
                if (!owner.TryGetValue(it, out var names))
                {
                    names = new System.Collections.Generic.List<string>();
                    owner[it] = names;
                }
                if (!names.Contains(kv.Key)) names.Add(kv.Key);
            }
        }

        var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<LoadedScene.Item>>(StringComparer.Ordinal);
        foreach (var it in owner.Keys)
        {
            string key = ExactSeamKey(it.WorldCenter);
            if (!groups.TryGetValue(key, out var list))
            {
                list = new System.Collections.Generic.List<LoadedScene.Item>();
                groups[key] = list;
            }
            list.Add(it);
        }

        var hits = new System.Collections.Generic.List<SeamHit>();
        int grassPairs = 0;
        foreach (var group in groups.Values)
        {
            if (group.Count < 2) continue;
            var p = group[0].WorldCenter;
            var claim = new System.Collections.Generic.List<string>();
            bool inPad = false;
            for (int b = 0; b < boxes.Count; b++)
            {
                bool raw = InLandscapeBox(p, boxes[b].min, boxes[b].max, 0f);
                bool padded = InLandscapeBox(p, boxes[b].min, boxes[b].max, pad);
                if (!padded) continue;
                if (!raw)
                {
                    inPad = true;
                    claim.Add(boxes[b].name + " 20 m margin");
                }
                else
                    claim.Add(boxes[b].name + " inside");
            }
            if (!inPad) continue;

            var marked = new bool[group.Count];
            bool same = false;
            bool grass = false;
            for (int i = 0; i < group.Count; i++)
            {
                for (int j = i + 1; j < group.Count; j++)
                {
                    if (!SameSeamName(group[i], group[j])) continue;
                    if (Vector3.Distance(group[i].WorldCenter, group[j].WorldCenter) > 0.1f) continue;
                    bool pairGrass = IsSeamGrass(group[i]) || IsSeamGrass(group[j]);
                    if (pairGrass && !SameSeamPose(group[i], group[j])) continue;
                    marked[i] = marked[j] = true;
                    same = true;
                    if (pairGrass) grass = true;
                }
            }
            if (grass) grassPairs++;
            if (!same) continue;

            var files = new System.Collections.Generic.List<string>();
            int copies = 0;
            for (int i = 0; i < group.Count; i++)
            {
                if (!marked[i]) continue;
                copies++;
                string file = System.IO.Path.GetFileName(group[i].SourceFile ?? "");
                if (file.Length > 0 && !files.Contains(file)) files.Add(file);
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string coord = p.X.ToString("0.###", inv) + ", " + p.Y.ToString("0.###", inv) + ", " + p.Z.ToString("0.###", inv);
            string namesLine = "";
            for (int i = 0; i < group.Count && namesLine.Length < 180; i++)
            {
                if (!marked[i]) continue;
                if (namesLine.Length > 0) namesLine += " | ";
                string guid = group[i].Guid ?? "";
                if (guid.Length > 8) guid = guid.Substring(0, 8);
                namesLine += SeamMeshName(group[i]) + (guid.Length > 0 ? " " + guid : "");
            }
            var hit = new SeamHit
            {
                Title = (grass ? "grass 1:1  " : "") + copies + " with one name  " + coord
                    + (grass ? "  rotation matched" : "") + "  —  " + string.Join("; ", claim)
                    + (namesLine.Length > 0 ? "  —  " + namesLine : "")
                    + (files.Count > 0 ? "  —  " + string.Join(", ", files) : "")
            };
            for (int i = 0; i < group.Count; i++)
                if (marked[i]) hit.Copies.Add(group[i]);
            hits.Add(hit);
        }
        hits.Sort((a, b) =>
        {
            int c = b.Copies.Count.CompareTo(a.Copies.Count);
            if (c != 0) return c;
            bool ap = a.Title.IndexOf("20 m margin", StringComparison.Ordinal) >= 0;
            bool bp = b.Title.IndexOf("20 m margin", StringComparison.Ordinal) >= 0;
            if (ap != bp) return bp ? 1 : -1;
            return string.Compare(a.Title, b.Title, StringComparison.Ordinal);
        });

        Log("Seam 20 m: lands=" + boxes.Count + " objects=" + owner.Count + " same=" + hits.Count + " grassPairs=" + grassPairs
            + (missing.Count > 0 ? " noBox=" + missing.Count : ""));
        if (hits.Count == 0)
        {
            MessageBox.Show(this,
                "No duplicates. The 20 m strip has no two objects with the same name and the same point.\n"
                + "Grass was checked too: a 1:1 copy is the same name, the same point, and the same rotation. Such pairs: 0.",
                "Seams 20 m");
            return;
        }
        ShowSeamWindow(hits, boxes.Count, owner.Count, grassPairs, missing);
    }

    private static bool IsSeamGrass(LoadedScene.Item it)
    {
        if (it.Kind == LoadedScene.StreamKind.Grass) return true;
        string n = SeamMeshName(it);
        return n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string ExactSeamKey(Vector3 t)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        return ((int)MathF.Round(t.X * 10f)).ToString(inv)
            + "|" + ((int)MathF.Round(t.Y * 10f)).ToString(inv)
            + "|" + ((int)MathF.Round(t.Z * 10f)).ToString(inv);
    }

    private static string SeamMeshName(LoadedScene.Item it)
    {
        string src = it.Mesh?.SourceName ?? "";
        if (src.Length > 0) return System.IO.Path.GetFileName(src);
        return it.Name ?? "";
    }

    private static bool SameSeamName(LoadedScene.Item a, LoadedScene.Item b)
    {
        string na = SeamMeshName(a);
        string nb = SeamMeshName(b);
        if (na.Length == 0 || nb.Length == 0) return false;
        if (na.Equals("eCEntityDynamicContext", StringComparison.OrdinalIgnoreCase)) return false;
        return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameSeamPose(LoadedScene.Item a, LoadedScene.Item b)
    {
        var ma = a.Transform;
        var mb = b.Transform;
        return Near(ma.M11, mb.M11) && Near(ma.M12, mb.M12) && Near(ma.M13, mb.M13)
            && Near(ma.M21, mb.M21) && Near(ma.M22, mb.M22) && Near(ma.M23, mb.M23)
            && Near(ma.M31, mb.M31) && Near(ma.M32, mb.M32) && Near(ma.M33, mb.M33)
            && NearPos(ma.M41, mb.M41) && NearPos(ma.M42, mb.M42) && NearPos(ma.M43, mb.M43);
    }

    private static bool Near(float x, float y) => MathF.Abs(x - y) <= 0.0001f;
    private static bool NearPos(float x, float y) => MathF.Abs(x - y) <= 0.1f;

    private static bool InLandscapeBox(Vector3 p, Vector3 min, Vector3 max, float pad)
    {
        return p.X >= min.X - pad && p.X <= max.X + pad
            && p.Y >= min.Y - pad && p.Y <= max.Y + pad
            && p.Z >= min.Z - pad && p.Z <= max.Z + pad;
    }

    private void ShowSeamWindow(System.Collections.Generic.List<SeamHit> hits, int lands, int objects, int grassPairs, System.Collections.Generic.List<string> missing)
    {
        const int cap = 1200;
        int shown = hits.Count < cap ? hits.Count : cap;
        var win = new Window
        {
            Title = "Seams 20 m",
            Width = 1100,
            Height = 640,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = UiTheme.Window
        };
        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        string miss = missing.Count == 0 ? "" : "\nNo box: " + string.Join(", ", missing) + ".";
        var header = new TextBlock
        {
            Foreground = UiTheme.Ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
            Text = "Lands: " + lands + ". Imported objects: " + objects + ". Pairs in the 20 m strip: " + hits.Count
                + ". Grass 1:1 among them: " + grassPairs + ".\n"
                + "The strip is outside the box and no farther than 20 m from the edge. Same name and a point within 1 mm. Grass also needs the same rotation and matrix translation, or it is not a 1:1 copy.\n"
                + "Double-click selects one copy. Move the gizmo: the second copy stays if the neighboring sector inserted it."
                + (shown < hits.Count ? "\nShowing " + shown + " of " + hits.Count + "." : "")
                + miss
        };
        var list = new ListBox
        {
            Background = UiTheme.Panel,
            Foreground = UiTheme.Ink,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x44)),
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11
        };
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, UiTheme.Ink.Clone()));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4, 2, 4, 2)));
        list.ItemContainerStyle = itemStyle;
        for (int i = 0; i < shown; i++) list.Items.Add(hits[i].Title);
        list.MouseDoubleClick += (_, _) =>
        {
            int i = list.SelectedIndex;
            if (i < 0 || i >= shown) return;
            FocusSeamHit(hits[i]);
        };
        var close = new Button
        {
            Content = "Close",
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Padding = new Thickness(14, 4, 14, 4)
        };
        close.Click += (_, _) => win.Close();
        Grid.SetRow(header, 0);
        Grid.SetRow(list, 1);
        Grid.SetRow(close, 2);
        root.Children.Add(header);
        root.Children.Add(list);
        root.Children.Add(close);
        win.Content = root;
        win.Show();
    }

    private void FocusSeamHit(SeamHit hit)
    {
        if (_activeTab != "world") SetMainTab("world");
        if (_flyMode) SetFlyMode(false);
        var sc = MeshViewport.CurrentScene;
        int best = -1;
        if (sc != null)
        {
            for (int c = 0; c < hit.Copies.Count; c++)
            {
                var copy = hit.Copies[c];
                for (int i = 0; i < sc.Items.Count; i++)
                {
                    if (!ReferenceEquals(sc.Items[i], copy)) continue;
                    if (copy.Hidden)
                    {
                        copy.Hidden = false;
                        for (int r = 0; r < SceneMeshesList.Items.Count; r++)
                            if (SceneMeshesList.Items[r] is EyeRow row && row.SceneIndex == i) row.SetHidden(false);
                    }
                    if (best < 0) best = i;
                    break;
                }
            }
        }
        if (best >= 0)
        {
            MeshViewport.Select(best);
            SyncSelectionPanels(best);
            MeshViewport.FocusSelected(_camera);
            Log("Seam 20 m: camera on " + SeamMeshName(hit.Copies[0]));
            return;
        }
        if (hit.Copies.Count > 0)
        {
            _camera.Target = hit.Copies[0].Transform.Translation;
            _camera.Distance = 4000f;
        }
        Log("Seam 20 m: the object is no longer in the scene");
    }
}
