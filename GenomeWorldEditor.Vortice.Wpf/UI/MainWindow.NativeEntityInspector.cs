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

            ObjectParamsList.Items.Add("");
            ObjectParamsList.Items.Add(
                "===== ENTITY =====");

            ObjectParamsList.Items.Add(
                $"Name: {row.Head.Name}");

            ObjectParamsList.Items.Add(
                $"Entity GUID: {row.Head.Guid}");

            if (row.Head.Guid != id)
            {
                ObjectParamsList.Items.Add(
                    $"Picked component GUID: {id}");
            }

            ObjectParamsList.Items.Add(
                $"Parent: {row.Head.ParentName}");

            ObjectParamsList.Items.Add(
                $"Parent GUID: {row.Head.ParentGuid}");

            ObjectParamsList.Items.Add(
                $"Creator: {row.Head.Creator}");

            ObjectParamsList.Items.Add(
                $"Property Sets: {card.Classes.Length}");

            foreach (var group in
                card.Fields.GroupBy(p => p.Set))
            {
                ObjectParamsList.Items.Add("");
                ObjectParamsList.Items.Add(
                    $"===== {group.Key} =====");

                foreach (var field in group)
                {
                    ObjectParamsList.Items.Add(
                        $"{field.Name}: {field.Value}");
                }
            }
        }
        catch (Exception ex)
        {
            if (version != _nativeInspectorVersion)
                return;

            Log("Native Entity Inspector: " + ex.Message);
        }
    }
}