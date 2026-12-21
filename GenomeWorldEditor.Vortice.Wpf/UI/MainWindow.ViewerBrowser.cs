using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private bool _viewerBrowserReady;
    private int _viewerBrowserGeneration;
    private string? _viewerDirectory;

    private static bool IsViewerMesh(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".xcmsh" or ".xmsh" or ".xnvmsh";

    private void EnsureViewerBrowser()
    {
        if (!_viewerBrowserReady && ViewerMeshList != null)
            _ = LoadViewerFolderAsync(_viewerDirectory);
    }

    private async Task LoadViewerFolderAsync(string? requested)
    {
        int generation = ++_viewerBrowserGeneration;
        _viewerBrowserReady = true;
        var data = _browserRoot;
        ViewerMeshList.ItemsSource = new[] { new DataListItem { Name = "Loading meshes..." } };
        try
        {
            var (directory, rows) = await Task.Run(() => ReadViewerFolder(data, requested));
            if (generation != _viewerBrowserGeneration) return;
            _viewerDirectory = directory;
            foreach (var row in rows)
            {
                if (row.FullPath == null) continue;
                row.Thumbnail = row.IsBack ? BrowserThumbnails.MakeBackThumb() :
                    BrowserThumbnails.MakeTypeThumb(row.IsFolder ? "DIR" : BrowserThumbnails.ExtensionLabel(row.Name));
            }
            ViewerMeshList.ItemsSource = rows;
            if (rows.Count > 0) ViewerMeshList.ScrollIntoView(rows[0]);
        }
        catch (Exception ex)
        {
            if (generation != _viewerBrowserGeneration) return;
            _viewerDirectory = null;
            _viewerBrowserReady = false;
            ViewerMeshList.ItemsSource = new[] { new DataListItem { Name = "Cannot read mesh folder. Refresh to retry." } };
            Log($"Mesh folder error: {ex}");
        }
    }

    private static (string? directory, List<DataListItem> rows) ReadViewerFolder(string? data, string? requested)
    {
        var root = BrowserFolders.Library(data, "_compiledMesh");
        var rows = new List<DataListItem>();
        if (root == null)
        {
            rows.Add(new DataListItem { Name = "Mesh folder unavailable. Check Data settings." });
            return (null, rows);
        }

        string dir = requested != null && Directory.Exists(requested) && BrowserFolders.Contains(root, requested)
            ? requested : root;
        if (!PathsEqual(root, dir) && Directory.GetParent(dir) is { } parent)
            rows.Add(new DataListItem { Name = "Back", FullPath = parent.FullName, IsFolder = true, IsBack = true });

        foreach (var path in BrowserFolders.Children(dir))
            rows.Add(new DataListItem { Name = Path.GetFileName(path), FullPath = path, IsFolder = true });
        foreach (var path in Directory.EnumerateFiles(dir, "*", BrowserFolders.Options())
                     .Where(IsViewerMesh).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            rows.Add(new DataListItem { Name = Path.GetFileName(path), FullPath = path });
        if (rows.All(row => row.IsBack)) rows.Add(new DataListItem { Name = "No meshes in this folder" });
        return (dir, rows);
    }

    private void ViewerMeshList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_activeTab != "viewer" || e.ChangedButton != MouseButton.Left ||
            e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(ViewerMeshList, source) is not ListBoxItem item ||
            item.Content is not DataListItem row || row.FullPath is not string path) return;

        e.Handled = true;
        if (row.IsFolder) _ = LoadViewerFolderAsync(path);
        else if (IsViewerMesh(path) && File.Exists(path)) LoadMeshFile(path);
    }

    private void ViewerMeshRefresh_Click(object sender, RoutedEventArgs e) =>
        _ = LoadViewerFolderAsync(_viewerDirectory);
}
