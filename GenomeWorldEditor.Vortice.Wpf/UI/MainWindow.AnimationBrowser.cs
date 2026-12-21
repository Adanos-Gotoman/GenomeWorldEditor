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
    private bool _animBrowserReady;
    private int _animBrowserGen;
    private string _animLibEmpty = "";
    private List<string> _animActorFiles = new();
    private readonly System.Collections.Generic.HashSet<string> _animExpanded = new(System.StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<string>> _animClipsBySpecies = new(System.StringComparer.OrdinalIgnoreCase);

    private void EnsureAnimBrowser()
    {
        if (_animBrowserReady) return;
        _animBrowserReady = true;
        if (AnimActorList == null) return;
        AnimActorList.Items.Clear();
        AnimActorList.Items.Add(new AnimLibRow { Label = "..." });
        int gen = ++_animBrowserGen;
        string? dir = AnimationCatalog.FindCompiledAnimationDir(_resolver.Roots);
        System.Threading.Tasks.Task.Run(() => AnimationCatalog.ScanAnimLib(dir)).ContinueWith(t =>
        {
            List<string> actors;
            Dictionary<string, List<string>> clips;
            if (t.IsFaulted)
            {
                actors = new List<string>();
                clips = new Dictionary<string, List<string>>(System.StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                actors = t.Result.actors;
                clips = t.Result.clips;
            }
            Dispatcher.BeginInvoke(() =>
            {
                if (gen != _animBrowserGen) return;
                _animActorFiles = actors;
                _animClipsBySpecies = clips;
                _animLibEmpty = dir == null ? "The _compiledAnimation folder was not found" : "No .xact files";
                RebuildAnimActorList();
                Log($"Animation library: actors={_animActorFiles.Count} species={_animClipsBySpecies.Count} dir={dir ?? "(missing)"}");
            });
        });
    }

    private void RebuildAnimActorList()
    {
        if (AnimActorList == null) return;
        AnimActorList.Items.Clear();
        if (_animActorFiles.Count == 0)
        {
            AnimActorList.Items.Add(new AnimLibRow { Label = string.IsNullOrEmpty(_animLibEmpty) ? "..." : _animLibEmpty });
            return;
        }
        for (int a = 0; a < _animActorFiles.Count; a++)
        {
            string path = _animActorFiles[a];
            AnimActorList.Items.Add(new AnimLibRow { Label = System.IO.Path.GetFileName(path), FullPath = path });
            if (!_animExpanded.Contains(path)) continue;
            string species = AnimationCatalog.ActorSpecies(path);
            if (species.Length == 0 || !_animClipsBySpecies.TryGetValue(species, out var clips)) continue;
            for (int i = 0; i < clips.Count; i++)
                AnimActorList.Items.Add(new AnimLibRow { Clip = true, Label = System.IO.Path.GetFileName(clips[i]), FullPath = clips[i] });
        }
    }

    private void AnimActorList_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource as DependencyObject;
        while (dep != null && dep is not ListBoxItem) dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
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
        lbi.ContextMenu = menu;
        e.Handled = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
        {
            try { menu.IsOpen = true; } catch { }
        }));
    }

    private void AnimActorList_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var dep = e.OriginalSource as DependencyObject;
        while (dep != null && dep is not ListBoxItem) dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
        if (dep is not ListBoxItem hit) return;
        var row = hit.Content as AnimLibRow ?? AnimActorList.ItemContainerGenerator.ItemFromContainer(hit) as AnimLibRow;
        if (row == null || string.IsNullOrEmpty(row.FullPath)) return;
        if (row.Clip) PlayImportedAni(row.FullPath);
        else LoadMeshFile(row.FullPath);
    }
}
