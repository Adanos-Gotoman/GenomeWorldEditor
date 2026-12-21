using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private bool _animBrowserReady;
    private int _animBrowserGen;
    private string _animLibEmpty = "";
    private List<string> _animActorFiles = new();
    private readonly System.Collections.Generic.HashSet<string> _animExpanded = new(System.StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<string>> _animClipsBySpecies = new(System.StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _animScan;

    private void EnsureAnimBrowser()
    {
        if (!_animBrowserReady && AnimActorList != null) _ = LoadAnimationLibraryAsync();
    }

    private async Task LoadAnimationLibraryAsync()
    {
        _animBrowserReady = true;
        int generation = ++_animBrowserGen;
        var data = _browserRoot;
        using var scan = new CancellationTokenSource();
        _animScan = scan;
        AnimActorList.ItemsSource = new[] { new AnimLibRow { Label = "Loading actors..." } };
        try
        {
            var result = await Task.Run(() =>
            {
                var dir = BrowserFolders.Library(data, "_compiledAnimation");
                var (actors, clips) = AnimationCatalog.ScanAnimLib(dir, scan.Token);
                return (dir, actors, clips);
            }, scan.Token);
            if (generation != _animBrowserGen) return;
            _animActorFiles = result.actors;
            _animClipsBySpecies = result.clips;
            _animLibEmpty = result.dir == null ? "Animation folder unavailable. Check Data settings." : "No .xact files";
            RebuildAnimActorList();
            Log($"Animation library: actors={result.actors.Count} species={result.clips.Count} dir={result.dir}");
        }
        catch (OperationCanceledException) when (scan.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (generation != _animBrowserGen) return;
            _animBrowserReady = false;
            AnimActorList.ItemsSource = new[] { new AnimLibRow { Label = "Cannot read animation folder" } };
            Log($"Animation library error: {ex}");
        }
        finally
        {
            if (_animScan == scan) _animScan = null;
        }
    }

    private void RebuildAnimActorList()
    {
        if (AnimActorList == null) return;
        var rows = new List<AnimLibRow>();
        if (_animActorFiles.Count == 0)
        {
            AnimActorList.ItemsSource = new[] { new AnimLibRow { Label = _animLibEmpty } };
            return;
        }
        for (int a = 0; a < _animActorFiles.Count; a++)
        {
            string path = _animActorFiles[a];
            rows.Add(new AnimLibRow { Label = System.IO.Path.GetFileName(path), FullPath = path });
            if (!_animExpanded.Contains(path)) continue;
            string species = AnimationCatalog.ActorSpecies(path);
            if (species.Length == 0 || !_animClipsBySpecies.TryGetValue(species, out var clips)) continue;
            for (int i = 0; i < clips.Count; i++)
                rows.Add(new AnimLibRow { Clip = true, Label = System.IO.Path.GetFileName(clips[i]), FullPath = clips[i] });
        }
        AnimActorList.ItemsSource = rows;
    }

    private void AnimActorList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource is DependencyObject source ? ItemsControl.ContainerFromElement(AnimActorList, source) : null;
        if (dep is not ListBoxItem lbi) return;
        var data = lbi.Content as AnimLibRow ?? AnimActorList.ItemContainerGenerator.ItemFromContainer(lbi) as AnimLibRow;
        if (data == null || data.Clip || string.IsNullOrEmpty(data.FullPath)) return;
        var row = data;
        lbi.IsSelected = true;
        string path = row.FullPath;
        bool open = _animExpanded.Contains(path);
        var menu = new ContextMenu();
        var mi = new MenuItem { Header = open ? "Hide actor ANI" : "Show actor ANI" };
        mi.Click += (_, __) =>
        {
            if (!_animExpanded.Add(path)) _animExpanded.Remove(path);
            RebuildAnimActorList();
            for (int i = 0; i < AnimActorList.Items.Count; i++)
            {
                if (AnimActorList.Items[i] is AnimLibRow r && !r.Clip && string.Equals(r.FullPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    AnimActorList.SelectedIndex = i;
                    AnimActorList.ScrollIntoView(AnimActorList.Items[i]);
                    break;
                }
            }
        };
        menu.Items.Add(mi);
        menu.PlacementTarget = lbi;
        e.Handled = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
        {
            try { menu.IsOpen = true; } catch { }
        }));
    }

    private void AnimActorList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource is DependencyObject source ? ItemsControl.ContainerFromElement(AnimActorList, source) : null;
        if (e.ChangedButton != System.Windows.Input.MouseButton.Left || dep is not ListBoxItem hit) return;
        var row = hit.Content as AnimLibRow ?? AnimActorList.ItemContainerGenerator.ItemFromContainer(hit) as AnimLibRow;
        if (row == null || string.IsNullOrEmpty(row.FullPath)) return;
        if (row.Clip) PlayImportedAni(row.FullPath);
        else LoadMeshFile(row.FullPath);
    }
}
