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
    private int _dataLoadGen;
    private System.Threading.CancellationTokenSource? _previewLoad;
    private readonly PreviewCache _previewCache = new();
    private string _indexedBrowserRoots = "";

    private string? _dataCurrentDir;

    private void StyleDataTab(Button? b, bool active)
    {
        if (b == null) return;
        b.Background = active ? UiTheme.Selected : UiTheme.Window;
        b.Foreground = active ? UiTheme.Text : UiTheme.Ink;
        b.BorderBrush = active ? UiTheme.Accent : UiTheme.BorderSoft;
        b.BorderThickness = new Thickness(0,0,0, active ? 2 : 0);
    }
    private void ShowLog_Click(object sender, RoutedEventArgs e) => FocusDockTab(TabLog);
    private void ShowData_Click(object sender, RoutedEventArgs e)
    {
        FocusDockTab(TabData);
        if (DataList.Items.Count == 0) DataBrowserRefresh_Click(sender, e);
    }

    private string? _browserRoot;

    private void SelectBrowserRoot(string folder)
    {
        _browserRoot = Path.GetFullPath(folder);
        _dataCurrentDir = _browserRoot;
        DataFilterBox.Clear();
        _viewerDirectory = null;
        _viewerBrowserReady = false;
        ++_viewerBrowserGeneration;
        ViewerMeshList.ItemsSource = null;
        _animBrowserReady = false;
        ++_animBrowserGen;
        _animScan?.Cancel();
        _animExpanded.Clear();
        AnimActorList.ItemsSource = null;
        if (_activeTab == "anim") EnsureAnimBrowser();
        if (_activeTab == "viewer") EnsureViewerBrowser();
    }

    private void DataClearSearch_Click(object sender, RoutedEventArgs e)
    {
        DataFilterBox.Text = "";
        DataBrowserRefresh_Click(sender, e);
    }

    private void DataUp_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_browserRoot == null || _dataCurrentDir == null) return;
            var parentPath = Directory.GetParent(_dataCurrentDir)?.FullName;
            if (parentPath == null || !BrowserFolders.Contains(_browserRoot, parentPath)) return;
            _dataCurrentDir = parentPath;
            // keep search text (user asked to continue searching)
            DataBrowserRefresh_Click(sender, e);
            try { if (DataList.Items.Count > 0) DataList.ScrollIntoView(DataList.Items[0]); } catch { }
        }
        catch (Exception ex) { Log("Data up error: " + ex.Message); }
    }

    private string _dataSortMode = "name"; // name|size|format

    private void DataSort_Click(object sender, RoutedEventArgs e)
    {
        _dataSortMode = _dataSortMode switch { "name" => "size", "size" => "format", _ => "name" };
        try { BtnDataSort.Content = _dataSortMode switch { "name" => "⇅ Name", "size" => "⇅ Size", "format" => "⇅ Format", _ => "⇅ Name" }; } catch { }
        ApplyDataSortFilter();
    }

    private void DataSortFilter_Changed(object sender, RoutedEventArgs e)
    {
        ApplyDataSortFilter();
    }

    private void ApplyDataSortFilter()
    {
        try
        {
            var items = DataList.Items.OfType<DataListItem>().ToList();
            if (items.Count == 0) return;
            bool hideLrgeo = ChkHideLrgeo?.IsChecked == true;
            IEnumerable<DataListItem> q = items;
            if (hideLrgeo)
                q = q.Where(it => !it.Name.EndsWith(".lrgeo", StringComparison.OrdinalIgnoreCase) && !it.Name.EndsWith(".lrgeodat", StringComparison.OrdinalIgnoreCase));
            // keep Back/roots/folders stable at top when sorting by name? we'll sort within groups
            var back = q.Where(x => x.IsBack).ToList();
            var dirs = q.Where(x => !x.IsBack && x.IsFolder).ToList();
            var files = q.Where(x => !x.IsBack && !x.IsFolder).ToList();

            System.Func<DataListItem, object> key = _dataSortMode switch
            {
                "size" => it => GetDataItemSize(it),
                "format" => it => (object)(System.IO.Path.GetExtension(it.Name) ?? "").ToLowerInvariant(),
                _ => it => (object)(it.Name ?? "").ToLowerInvariant()
            };
            dirs = dirs.OrderBy(key).ThenBy(x => (x.Name ?? "").ToLowerInvariant()).ToList();
            files = files.OrderBy(key).ThenBy(x => (x.Name ?? "").ToLowerInvariant()).ToList();

            DataList.Items.Clear();
            foreach (var it in back) DataList.Items.Add(it);
            foreach (var it in dirs) DataList.Items.Add(it);
            foreach (var it in files) DataList.Items.Add(it);
        }
        catch { }
    }

    private long GetDataItemSize(DataListItem it)
    {
        try
        {
            if (!string.IsNullOrEmpty(it.FullPath) && System.IO.File.Exists(it.FullPath)) return new System.IO.FileInfo(it.FullPath).Length;
        }
        catch { }
        return 0;
    }

    private void DataBrowserRefresh_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _resolver.Paks = _paks;
            string rootSig = string.Join("|", _resolver.Roots);
            if (!string.Equals(rootSig, _indexedBrowserRoots, StringComparison.Ordinal))
            {
                _indexedBrowserRoots = rootSig;
                _resolver.IndexRoots();
            }
            string filter = (DataFilterBox.Text ?? "").Trim();
            DataList.Items.Clear();
            int gen = ++_dataLoadGen;
            _previewLoad?.Cancel();
            _previewLoad?.Dispose();
            _previewLoad = new System.Threading.CancellationTokenSource();

            var root = _browserRoot;
            if (root == null || !Directory.Exists(root))
            {
                DataPathText.Text = root == null ? "(no data root)" : $"Folder unavailable: {root}";
                Log("Data browser: select a Data folder in Settings.");
                return;
            }
            if (_dataCurrentDir == null || !Directory.Exists(_dataCurrentDir) ||
                !BrowserFolders.Contains(root, _dataCurrentDir))
                _dataCurrentDir = root;

            DataPathText.Text = _dataCurrentDir;
            string capturedDir = _dataCurrentDir;
            string capturedFilter = filter;
            if (!PathsEqual(root, _dataCurrentDir))
            {
                var parent = System.IO.Directory.GetParent(_dataCurrentDir);
                if (parent != null)
                    DataList.Items.Add(new DataListItem { Name = "Back", Location = "UP", FullPath = parent.FullName, IsFolder = true, IsBack = true, Thumbnail = BrowserThumbnails.MakeBackThumb() });
            }

            if (filter.Length > 0)
            {
                Log($"Data browser search started (filter='{filter}')");
                System.Threading.Tasks.Task.Run(() => BrowserFileSearch.CollectDataSearch(root, filter)).ContinueWith(t =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (t.IsFaulted)
                        {
                            Log("Data browser search error: " + t.Exception?.GetBaseException().Message);
                            return;
                        }
                        BeginDataBatches(t.Result, gen, capturedDir, capturedFilter, 0, sortWhenDone: true);
                    }), System.Windows.Threading.DispatcherPriority.Background);
                });
                return;
            }

            var folderRows = new System.Collections.Generic.List<(string name, string loc, string path, bool folder)>();
            foreach (var dir in BrowserFolders.Children(_dataCurrentDir).Take(5000))
            {
                string name = System.IO.Path.GetFileName(dir) ?? dir;
                folderRows.Add((name, "DIR", dir, true));
            }
            bool animFolder = _dataCurrentDir.IndexOf("compiledanimation", StringComparison.OrdinalIgnoreCase) >= 0;
            void QueueFiles()
            {
                System.Threading.Tasks.Task.Run(() => BrowserFileSearch.CollectDataFiles(capturedDir, animFolder)).ContinueWith(t =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (t.IsFaulted)
                        {
                            Log("Data browser file list error: " + t.Exception?.GetBaseException().Message);
                            return;
                        }
                        BeginDataBatches(t.Result, gen, capturedDir, capturedFilter, 0, sortWhenDone: true);
                    }), System.Windows.Threading.DispatcherPriority.Background);
                });
            }
            if (folderRows.Count <= 80)
            {
                for (int i = 0; i < folderRows.Count; i++)
                {
                    var f = folderRows[i];
                    DataList.Items.Add(new DataListItem { Name = f.name, Location = "DIR", FullPath = f.path, IsFolder = true, Thumbnail = BrowserThumbnails.MakeTypeThumb("DIR") });
                }
                QueueFiles();
            }
            else
            {
                BeginDataBatches(folderRows, gen, capturedDir, capturedFilter, 0, sortWhenDone: false, onDone: QueueFiles);
            }
        }
        catch (Exception ex) { Log("Data browser error: " + ex.Message); }
    }

    private void BeginDataBatches(System.Collections.Generic.List<(string name, string loc, string path, bool folder)> rows, int gen, string dir, string filter, int start, bool sortWhenDone, Action? onDone = null)
    {
        try
        {
            if (gen != _dataLoadGen) return;
            if (!string.Equals(_dataCurrentDir, dir, StringComparison.OrdinalIgnoreCase)) return;
            if (!string.Equals((DataFilterBox.Text ?? "").Trim(), filter, StringComparison.OrdinalIgnoreCase)) return;
            const int batch = 150;
            int end = Math.Min(rows.Count, start + batch);
            for (int i = start; i < end; i++)
            {
                var f = rows[i];
                var item = new DataListItem
                {
                    Name = f.name,
                    Location = f.folder ? "DIR" : f.loc,
                    FullPath = f.path,
                    IsFolder = f.folder,
                    Thumbnail = BrowserThumbnails.MakeTypeThumb(f.folder ? "DIR" : BrowserThumbnails.ExtensionLabel(f.name))
                };
                DataList.Items.Add(item);
            }
            if (end < rows.Count)
            {
                Dispatcher.BeginInvoke(new Action(() => BeginDataBatches(rows, gen, dir, filter, end, sortWhenDone, onDone)), System.Windows.Threading.DispatcherPriority.Background);
                return;
            }
            onDone?.Invoke();
            if (!sortWhenDone) return;
            if (_dataSortMode != "name" || ChkHideLrgeo?.IsChecked == true)
                ApplyDataSortFilter();
            Log($"Data browser: {DataList.Items.Count} items in {dir} (filter='{filter}', sort={_dataSortMode})");
            _ = LoadPreviewsAsync(gen, _previewLoad!.Token);
        }
        catch (Exception ex) { Log("Data browser batch error: " + ex.Message); }
    }

    private async System.Threading.Tasks.Task LoadPreviewsAsync(int gen, System.Threading.CancellationToken token)
    {
        try
        {
            // Snapshot the sorted rows. Sorting may reorder them during a decode.
            var rows = DataList.Items.OfType<DataListItem>().Where(x => !x.IsFolder).ToArray();
            int meshes = 0;
            var slice = System.Diagnostics.Stopwatch.StartNew();
            foreach (var item in rows)
            {
                if (gen != _dataLoadGen || token.IsCancellationRequested) return;
                if (slice.ElapsedMilliseconds >= 6)
                {
                    await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
                    if (gen != _dataLoadGen || token.IsCancellationRequested) return;
                    slice.Restart();
                }
                string ext = System.IO.Path.GetExtension(item.Name).ToLowerInvariant();
                ImageSource? preview;
                if (BrowserThumbnails.IsBrowserMesh(ext))
                {
                    if (++meshes > 200) continue;
                    preview = await _thumbnails.RenderMeshAsync(item.Name, item.FullPath, token);
                }
                else if (BrowserThumbnails.IsBrowserImage(ext))
                {
                    // Material and PAK lookup use the shared resolver on its owning thread.
                    preview = item.FullPath is string path && ext is not (".xshmat" or "._xmat" or ".xmat")
                        ? await _previewCache.LoadAsync(path, ext, token)
                        : null;
                    if (gen != _dataLoadGen || token.IsCancellationRequested) return;
                    preview ??= _thumbnails.TryMakeThumbnail(item.Name, item.FullPath);
                }
                else continue;
                if (gen != _dataLoadGen || token.IsCancellationRequested) return;
                if (preview != null) item.Thumbnail = preview;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log("Browser previews: " + ex.Message); }
    }

    private void DataViewMode_Click(object sender, RoutedEventArgs e)
    {
        ApplyBrowserView(BtnDataIcons.IsChecked == true);
    }

    private void ApplyBrowserView(bool icons)
    {
        DataList.ItemsPanel = (ItemsPanelTemplate)FindResource(icons ? "BrowserIconsPanel" : "BrowserRowsPanel");
        DataList.ItemTemplate = (DataTemplate)FindResource(icons ? "BrowserIcon" : "BrowserRow");
        // The panel and template change, but the folder and rows stay the same.
    }
}
