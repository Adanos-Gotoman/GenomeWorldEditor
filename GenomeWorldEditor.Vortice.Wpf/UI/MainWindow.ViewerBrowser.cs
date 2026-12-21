using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private bool _viewerBrowserReady;
    private int _viewerBrowserGeneration;

    private static bool IsViewerMesh(string path)
    {
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".xcmsh" => true,
            ".xmsh" => true,
            ".xnvmsh" => true,
            _ => false
        };
    }

    private async void EnsureViewerBrowser()
    {
        if (_viewerBrowserReady || ViewerMeshTree == null)
            return;

        _viewerBrowserReady = true;

        int generation = ++_viewerBrowserGeneration;
        var roots = _resolver.Roots.ToArray();

        ViewerMeshTree.Items.Clear();
        ViewerMeshTree.Items.Add("Loading mesh library...");

        try
        {
            var directories = await Task.Run(() =>
                FindViewerMeshDirectories(roots));

            if (generation != _viewerBrowserGeneration)
                return;

            ViewerMeshTree.Items.Clear();

            foreach (string directory in directories)
                ViewerMeshTree.Items.Add(
                    CreateViewerFolder(directory));

            if (directories.Length == 0)
                ViewerMeshTree.Items.Add(
                    "_compiledMesh not found");
        }
        catch (Exception ex)
        {
            if (generation != _viewerBrowserGeneration)
                return;

            ViewerMeshTree.Items.Clear();
            ViewerMeshTree.Items.Add("Mesh library error");
            Log("Mesh library error: " + ex.Message);
            _viewerBrowserReady = false;
        }
    }

    private TreeViewItem CreateViewerFolder(string path)
    {
        var label = new TextBlock
        {
            Text = Path.GetFileName(path.TrimEnd('\\', '/')),
            Margin = new Thickness(2, 1, 2, 1)
        };

        label.SetResourceReference(
            TextBlock.ForegroundProperty,
            "ChromeClip");

        var item = new TreeViewItem
        {
            Header = label,
            Tag = path,
            ToolTip = path
        };

        item.Items.Add("...");
        item.Expanded += ViewerFolder_Expanded;

        return item;
    }

    private async void ViewerFolder_Expanded(
        object sender,
        RoutedEventArgs e)
    {
        if (sender is not TreeViewItem item ||
            !ReferenceEquals(e.OriginalSource, item) ||
            item.Tag is not string path)
            return;

        item.Expanded -= ViewerFolder_Expanded;
        item.Items.Clear();
        item.Items.Add("Loading...");

        try
        {
            var result = await Task.Run(() =>
            {
                var folders = Directory.GetDirectories(path)
                    .OrderBy(x => x,
                        StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                var files = Directory.GetFiles(path)
                    .Where(IsViewerMesh)
                    .OrderBy(x => x,
                        StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                return (folders, files);
            });

            item.Items.Clear();

            foreach (string folder in result.folders)
                item.Items.Add(CreateViewerFolder(folder));

            foreach (string file in result.files)
            {
                item.Items.Add(new TreeViewItem
                {
                    Header = Path.GetFileName(file),
                    Tag = file,
                    ToolTip = file
                });
            }
        }
        catch (Exception ex)
        {
            item.Items.Clear();
            item.Items.Add("Cannot read folder");
            Log("Mesh folder error: " + ex.Message);
        }
    }

    private void ViewerMeshTree_DoubleClick(
        object sender,
        MouseButtonEventArgs e)
    {
        if (_activeTab != "viewer")
            return;

        if (ViewerMeshTree.SelectedItem
            is not TreeViewItem item)
            return;

        if (item.Tag is not string path)
            return;

        if (!File.Exists(path) || !IsViewerMesh(path))
            return;

        e.Handled = true;
        LoadMeshFile(path);
    }

    private void ViewerMeshRefresh_Click(
        object sender,
        RoutedEventArgs e)
    {
        _viewerBrowserReady = false;
        EnsureViewerBrowser();
    }

    private static string[] FindViewerMeshDirectories(
    IEnumerable<string> roots)
    {
        var found = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var visited = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var pending = new Stack<string>(roots);

        while (pending.Count > 0)
        {
            try
            {
                string path = Path.GetFullPath(pending.Pop())
                    .TrimEnd('\\', '/');

                if (!Directory.Exists(path))
                    continue;

                if (!visited.Add(path))
                    continue;

                string name = Path.GetFileName(path);

                if (name.Equals("_compiledMesh",
                    StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(path);
                    continue;
                }

                foreach (string child in
                    Directory.GetDirectories(path))
                {
                    if ((File.GetAttributes(child) &
                        FileAttributes.ReparsePoint) != 0)
                        continue;

                    pending.Push(child);
                }
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (IOException)
            {
            }
        }

        return found
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}