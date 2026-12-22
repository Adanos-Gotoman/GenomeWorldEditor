using GenomeWorldEditor.Dx11.Rendering;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private EntityAdminSource? _nativeInspectorSource;
    private string? _nativeInspectorPath;
    private Task<EntityAdminSource>? _nativeInspectorLoad;
    private int _nativeInspectorVersion;

    private static EntityAdminSource.Row ResolveLogicalEntity(
    EntityAdminSource source,
    EntityAdminSource.Row picked)
    {
        var current = picked;

        var visited = new System.Collections.Generic.HashSet<int>();

        while (visited.Add(current.Index))
        {
            bool isNpc = current.Head.Classes
                .Split(';')
                .Any(c => string.Equals(
                    c.Trim(),
                    "gCNPC_PS",
                    StringComparison.OrdinalIgnoreCase));

            if (isNpc)
                return current;

            if (!current.Head.EntityParent)
                break;

            var parents = source.Rows
                .Where(r =>
                    ReferenceEquals(r.Owner, current.Owner) &&
                    string.Equals(
                        r.Head.Guid,
                        current.Head.ParentGuid,
                        StringComparison.OrdinalIgnoreCase))
                .Take(2)
                .ToArray();

            if (parents.Length != 1)
                break;

            current = parents[0];
        }

        return picked;
    }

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

        if (!File.Exists(path))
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
            if (!string.Equals(
                _nativeInspectorPath, path,
                StringComparison.OrdinalIgnoreCase))
            {
                _nativeInspectorPath = path;
                _nativeInspectorSource = null;

                _nativeInspectorLoad = Task.Run(
                    () => new EntityAdminSource(path));
            }

            var source = _nativeInspectorSource;

            if (source == null)
            {
                if (_nativeInspectorLoad == null)
                    return;

                source = await _nativeInspectorLoad;

                if (version != _nativeInspectorVersion)
                    return;

                _nativeInspectorSource = source;
            }

            var matches = source.Rows
                .Where(r => r.Head.Guid == id)
                .Take(2)
                .ToArray();

            if (matches.Length != 1)
                return;

            var row = matches[0];          

            if (!componentMode)
            {
                row = await Task.Run(
                    () => ResolveLogicalEntity(source, row));
            }

            var card = await Task.Run(
                () => source.Read(row));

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

            _nativeInspectorPath = null;
            _nativeInspectorSource = null;
            _nativeInspectorLoad = null;

            Log("Native Entity Inspector: " + ex.Message);
        }
    }
}