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
                scene.SelectedIndex != selected)
                return;

            var identity = CreateInspectorGroup("Entity", true);
            AddInspectorField(identity, "Name", row.Head.Name);
            AddInspectorField(identity, "Entity GUID", row.Head.Guid);
            if (row.Head.Guid != id)
                AddInspectorField(identity, "Picked component GUID", id);
            AddInspectorField(identity, "Parent", row.Head.ParentName);
            AddInspectorField(identity, "Parent GUID", row.Head.ParentGuid);
            AddInspectorField(identity, "Creator", row.Head.Creator);
            AddInspectorField(identity, "Source file", path);
            AddInspectorField(identity, "Property Sets", card.Classes.Length.ToString());

            foreach (var group in card.Fields.GroupBy(p => p.Set))
            {
                var panel = CreateInspectorGroup(group.Key, false);
                foreach (var field in group)
                    AddInspectorField(panel, field.Name, field.Value);
            }
        }
        catch (Exception ex)
        {
            if (version != _nativeInspectorVersion)
                return;

            Log("Native Entity Inspector: " + ex.Message);
        }
    }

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