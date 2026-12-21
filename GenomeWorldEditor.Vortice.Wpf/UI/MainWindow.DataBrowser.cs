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

    private string? DataRootBoundary => SaveFolderOwns(_dataCurrentDir) ? _saveDataFolder : _resolver.Roots.FirstOrDefault();

    private bool SaveFolderOwns(string? path)
    {
        if (string.IsNullOrEmpty(path) || string.IsNullOrWhiteSpace(_saveDataFolder)) return false;
        return PathsEqual(path, _saveDataFolder) || IsUnderPath(path, _saveDataFolder);
    }

    private bool IsAtOrAboveDataRoot(string? path)
    {
        var root = DataRootBoundary;
        if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path)) return true;
        string p = System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar);
        string r = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar);
        return string.Equals(p, r, StringComparison.OrdinalIgnoreCase);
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
            if (string.IsNullOrEmpty(_dataCurrentDir)) return;
            if (IsAtOrAboveDataRoot(_dataCurrentDir)) return; // do not go above configured Data root
            var parent = System.IO.Directory.GetParent(_dataCurrentDir);
            if (parent == null) return;
            string parentPath = parent.FullName;
            var root = DataRootBoundary;
            if (!string.IsNullOrEmpty(root))
            {
                string p = System.IO.Path.GetFullPath(parentPath).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                string r = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar);
                // block going above root
                if (!p.StartsWith(r, StringComparison.OrdinalIgnoreCase)) return;
            }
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
            // ensure common sibling roots (compiledimage/material/mesh) are indexed
            try
            {
                foreach (var root in _resolver.Roots.ToList())
                {
                    var cur = new System.IO.DirectoryInfo(root);
                    for (int i = 0; i < 4 && cur != null; i++)
                    {
                        try
                        {
                            foreach (var sib in cur.GetDirectories())
                            {
                                string sn = sib.Name.ToLowerInvariant();
                                if (sn.Contains("material") || sn.Contains("image") || sn.Contains("texture") || sn.Contains("mesh") || sn.Contains("compiled") || sn.Contains("animation"))
                                    _resolver.AddRoot(sib.FullName);
                            }
                        } catch { }
                        cur = cur.Parent;
                    }
                }
            } catch { }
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

            if (string.IsNullOrEmpty(_dataCurrentDir))
            {
                // start at configured data root(s)
                string? root = _resolver.Roots.FirstOrDefault();
                if (root != null && System.IO.Directory.Exists(root)) _dataCurrentDir = root;
            }

            if (string.IsNullOrEmpty(_dataCurrentDir) || !System.IO.Directory.Exists(_dataCurrentDir))
            {
                // fallback: show roots
                foreach (var r in _resolver.Roots)
                    DataList.Items.Add(new DataListItem { Name = System.IO.Path.GetFileName(r.TrimEnd(System.IO.Path.DirectorySeparatorChar)), Location = r, FullPath = r, IsFolder = true, Thumbnail = BrowserThumbnails.MakeTypeThumb("DIR") });
                DataPathText.Text = "(no data root)";
                Log("Data browser: no data root. Use Settings -> Add Data Folder...");
                return;
            }

            DataPathText.Text = _dataCurrentDir;
            string capturedDir = _dataCurrentDir;
            string capturedFilter = filter;
            if (!IsAtOrAboveDataRoot(_dataCurrentDir))
            {
                var parent = System.IO.Directory.GetParent(_dataCurrentDir);
                if (parent != null)
                    DataList.Items.Add(new DataListItem { Name = "Back", Location = "UP", FullPath = parent.FullName, IsFolder = true, IsBack = true, Thumbnail = BrowserThumbnails.MakeBackThumb() });
            }

            if (filter.Length > 0)
            {
                var roots = _resolver.Roots.ToList();
                if (SaveFolderOwns(_dataCurrentDir))
                {
                    roots.Clear();
                    roots.Add(_saveDataFolder);
                }
                else if (roots.Count == 0) roots.Add(_dataCurrentDir);
                Log($"Data browser search started (filter='{filter}')");
                System.Threading.Tasks.Task.Run(() => BrowserFileSearch.CollectDataSearch(roots, filter)).ContinueWith(t =>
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
            foreach (var dir in System.IO.Directory.EnumerateDirectories(_dataCurrentDir).OrderBy(x => { var nm = System.IO.Path.GetFileName(x) ?? ""; return (nm.StartsWith("_") ? 0 : 1, nm.ToLowerInvariant()); }).Take(5000))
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
        bool icons = BtnDataIcons.IsChecked == true;
        if (icons)
        {
            DataList.ItemsPanel = BrowserTemplates.CreateItemsPanelTemplate("WrapPanel");
            DataList.ItemTemplate = BrowserTemplates.CreateIconTemplate();
        }
        else
        {
            var sp = new FrameworkElementFactory(typeof(VirtualizingStackPanel));
            DataList.ItemsPanel = new ItemsPanelTemplate(sp);
            DataList.ItemTemplate = BrowserTemplates.CreateListTemplate();
        }
        // The panel and template change, but the folder and rows stay the same.
    }
}
