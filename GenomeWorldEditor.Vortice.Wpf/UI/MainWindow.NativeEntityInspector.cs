using GenomeWorldEditor.Dx11.Rendering;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private int _nativeInspectorVersion;

    private async void AppendNativeEntityCard(string guid, string path)
    {
        bool componentMode =
                (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Alt) != 0;

        int version = ++_nativeInspectorVersion;

        if (_entityBook != null)
            return;

        if (string.IsNullOrWhiteSpace(path))
            return;

        string ext = Path.GetExtension(path);

        if (!ext.Equals(".node",
                StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".lrentdat",
                StringComparison.OrdinalIgnoreCase))
            return;

        string id = SceneIds.Norm(guid);

        if (id.Length != 32 ||
            id == "00000000000000000000000000000000")
            return;

        var scene = MeshViewport.CurrentScene;

        if (scene == null)
            return;

        int selected = scene.SelectedIndex;
        if ((uint)selected >= (uint)scene.Items.Count)
            return;

        try
        {
            var context = _projectContext;
            var result = await Task.Run<(EntityAdminSource.Row, EntityAdminSource.Card)?>(() =>
            {
                var layer = context.Get(path);
                if (!layer.Index.TryGetValue(id, out int at) || at < 0) return null;
                var item = EntityAdminSource.CreateRow(layer, componentMode ? at : layer.LogicalIndex(at));
                return (item, EntityAdminSource.Read(item));
            });
            if (result == null) return;
            var (row, card) = result.Value;

            if (version != _nativeInspectorVersion ||
                _activeTab != "world" ||
                !ReferenceEquals(
                    MeshViewport.CurrentScene, scene) ||
                scene.SelectedIndex != selected ||
                (uint)selected >= (uint)scene.Items.Count)
                return;

            var selectedItem = scene.Items[selected];
            var transform = CreateInspectorGroup("Transform", true);
            AddInspectorField(transform, "Position (scene coordinates)", FormatVector(selectedItem.Transform.Translation));
            if (System.Numerics.Matrix4x4.Decompose(selectedItem.Transform, out var scale, out var rotation, out var translation))
            {
                AddInspectorField(transform, "Scale", FormatVector(scale));
                AddInspectorField(transform, "Rotation (quaternion)", $"{rotation.X:0.######}, {rotation.Y:0.######}, {rotation.Z:0.######}, {rotation.W:0.######}");
            }
            else
                AddInspectorField(transform, "Decomposition", "Unavailable (non-decomposable matrix)");
            AddInspectorField(transform, "World center", FormatVector(selectedItem.WorldCenter));
            AddInspectorField(transform, "World radius", selectedItem.WorldRadius.ToString("0.###"));
            AddInspectorField(transform, "Local bounds min", FormatVector(selectedItem.LocalMin));
            AddInspectorField(transform, "Local bounds max", FormatVector(selectedItem.LocalMax));
            AddInspectorField(transform, "World matrix", FormatMatrix(selectedItem.Transform));

            var visual = CreateInspectorGroup("Visual", true);
            AddInspectorField(visual, "Kind", selectedItem.Kind.ToString());
            AddInspectorField(visual, "Template", selectedItem.Template);
            AddInspectorField(visual, "Mesh", selectedItem.Mesh?.SourceName ?? "");
            AddInspectorField(visual, "Submeshes", selectedItem.Mesh?.SubMeshes?.Length ?? 0);
            if (selectedItem.Mesh?.SubMeshes != null)
            {
                for (int i = 0; i < selectedItem.Mesh.SubMeshes.Length; i++)
                {
                    var sub = selectedItem.Mesh.SubMeshes[i];
                    AddInspectorField(visual, $"Submesh {i}", $"{sub.MaterialName} | vertices={sub.Vertices?.Length ?? 0} | triangles={(sub.Indices?.Length ?? 0) / 3} | texture={(sub.TextureDds != null ? "yes" : "no")}");
                }
            }

            var identity = CreateInspectorGroup("Entity", true);
            AddInspectorField(identity, "Name", row.Head.Name);
            AddInspectorField(identity, "Entity GUID", row.Head.Guid);
            if (row.Head.Guid != id)
                AddInspectorField(identity, "Picked component GUID", id);
            AddInspectorField(identity, "Parent", row.Head.ParentName);
            AddInspectorField(identity, "Parent GUID", row.Head.ParentGuid);
            AddInspectorField(identity, "Creator", row.Head.Creator);
            AddInspectorField(identity, "Source layer", row.Head.Sector);
            AddInspectorField(identity, "Source file", path);
            AddInspectorField(identity, "Property Sets", card.Classes.Length.ToString());

            foreach (var group in card.Fields.GroupBy(p => p.Set))
            {
                var panel = CreateInspectorGroup(group.Key, false);
                foreach (var field in group)
                    AddInspectorField(panel,
                        string.IsNullOrWhiteSpace(field.Type) ? field.Name : $"{field.Name}  [{field.Type}]",
                        field.Value);
            }
        }
        catch (Exception ex)
        {
            if (version != _nativeInspectorVersion)
                return;

            Log("Native Entity Inspector: " + ex.Message);
        }
    }

    private static string FormatVector(System.Numerics.Vector3 value) =>
        $"{value.X:0.###}, {value.Y:0.###}, {value.Z:0.###}";

    private static string FormatMatrix(System.Numerics.Matrix4x4 m) =>
        $"{m.M11:0.######}, {m.M12:0.######}, {m.M13:0.######}, {m.M14:0.######}\n" +
        $"{m.M21:0.######}, {m.M22:0.######}, {m.M23:0.######}, {m.M24:0.######}\n" +
        $"{m.M31:0.######}, {m.M32:0.######}, {m.M33:0.######}, {m.M34:0.######}\n" +
        $"{m.M41:0.######}, {m.M42:0.######}, {m.M43:0.######}, {m.M44:0.######}";

    private System.Windows.Controls.StackPanel CreateInspectorGroup(string title, bool expanded)
    {
        var panel = new System.Windows.Controls.StackPanel();
        var expander = new System.Windows.Controls.Expander
        {
            Header = title,
            IsExpanded = expanded,
            Content = panel,
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            Margin = new System.Windows.Thickness(0, 3, 0, 3)
        };
        expander.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "ChromeInk");
        ObjectParamsList.Items.Add(expander);
        return panel;
    }

    private static void AddInspectorField(System.Windows.Controls.StackPanel panel, string name, object? value)
    {
        var grid = new System.Windows.Controls.Grid { Margin = new System.Windows.Thickness(8, 1, 2, 1) };
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition
        {
            Width = new System.Windows.GridLength(2, System.Windows.GridUnitType.Star)
        });
        grid.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition
        {
            Width = new System.Windows.GridLength(3, System.Windows.GridUnitType.Star)
        });
        var label = new System.Windows.Controls.TextBlock
        {
            Text = name,
            TextWrapping = System.Windows.TextWrapping.Wrap,
            Margin = new System.Windows.Thickness(0, 2, 6, 2),
            ToolTip = name
        };
        label.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "ChromeInk");
        var editor = new System.Windows.Controls.TextBox
        {
            Text = value?.ToString() ?? string.Empty,
            IsReadOnly = true,
            TextWrapping = System.Windows.TextWrapping.Wrap,
            BorderThickness = new System.Windows.Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
            Padding = new System.Windows.Thickness(2)
        };
        editor.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, "ChromeInk");
        System.Windows.Controls.Grid.SetColumn(editor, 1);
        grid.Children.Add(label);
        grid.Children.Add(editor);
        panel.Children.Add(grid);
    }

}