using System.Windows;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private ProjectContext _projectContext = new();

    private void UseProjectContext(ProjectContext context)
    {
        _projectContext = context;
        _nativeInspectorVersion++;
        _routinePath = "";
        EntityPanel.BindContext(context);
    }

    private void InvalidateLayer(string path)
    {
        _projectContext.Invalidate(path);
        _nativeInspectorVersion++;
        _routinePath = "";
        EntityPanel.InvalidateSource(path);
    }

    private void EntityAdminTab_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab == "entity") return;
        if (_flyMode) SetFlyMode(false);
        FinishGizmoDrag();
        SetMainTab("entity");
        var world = _worldTabState.Scene;
        var selected = world != null && (uint)world.SelectedIndex < (uint)world.Items.Count
            ? world.Items[world.SelectedIndex] : null;
        if (!string.IsNullOrWhiteSpace(_browserRoot) && System.IO.Directory.Exists(_browserRoot))
            _resolver.AddRoot(_browserRoot);
        if (!string.IsNullOrWhiteSpace(_saveDataFolder) && System.IO.Directory.Exists(_saveDataFolder))
            _resolver.AddRoot(_saveDataFolder);
        EntityPanel.Attach(_projectContext.Chain?.ProjectPath, selected, ShowEntityInWorld, _resolver);
    }

    private string? ShowEntityInWorld(string guid)
    {
        var scene = _worldTabState.Scene;
        if (scene == null) return "Open a world scene first.";
        int match = -1;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var item = scene.Items[i];
            if (item.ViewportOnly || SceneIds.Norm(item.Guid) != guid) continue;
            if (match >= 0) return "Multiple scene items have this GUID. Select one in World Admin.";
            match = i;
        }
        if (match < 0) return "No matching visual in the current world scene.";
        if (scene.Items[match].Hidden) return "This object is hidden in World Admin.";
        SetMainTab("world");
        MeshViewport.Select(match);
        SyncSelectionPanels(match);
        RefreshSelectedGroups();
        MeshViewport.FocusSelected(_camera);
        return null;
    }
}
