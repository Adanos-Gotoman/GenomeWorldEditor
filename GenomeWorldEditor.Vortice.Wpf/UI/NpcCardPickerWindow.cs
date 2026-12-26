using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal sealed class NpcCardChoice
{
    public string Key = "";
    public string Title = "";
    public string Subtitle = "";
    public string Visual = "";
    public string Icon = "";
    public string Kind = "item";
    public object? Tag;
}

internal sealed class NpcCardCategory
{
    public string Label = "";
    public readonly List<NpcCardChoice> Cards = new();
}

internal static class NpcCardPreview
{
    public static string MeshName(string? visual)
    {
        if (string.IsNullOrWhiteSpace(visual)) return "";
        string leaf = Path.GetFileName(visual.Replace('\\', '/'));
        string ext = Path.GetExtension(leaf);
        if (ext.Equals(".fxa", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".xmac", StringComparison.OrdinalIgnoreCase)
            || ext.Equals("._xmac", StringComparison.OrdinalIgnoreCase))
            return Path.GetFileNameWithoutExtension(leaf) + ".xact";
        return leaf;
    }

    static readonly SemaphoreSlim Gate = new(2);
    static readonly Dictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static async void Load(Image image, BrowserThumbnails thumbs, string visual, string icon, CancellationToken token, string kind = "item")
    {
        try
        {
            string cacheKey = "card|" + (icon ?? "") + "|" + (visual ?? "") + "|" + (kind ?? "");
            if (Cache.TryGetValue(cacheKey, out var cached))
            {
                image.Source = cached;
                return;
            }
            image.Source = BrowserThumbnails.MakeSlotPictogram(kind ?? "item");
            if (!string.IsNullOrWhiteSpace(icon))
            {
                var iconThumb = thumbs.TryMakeIcon(icon);
                if (iconThumb != null)
                {
                    image.Source = iconThumb;
                    Cache[cacheKey] = iconThumb;
                    return;
                }
            }
            string mesh = MeshName(visual);
            if (mesh.Length == 0) return;
            await Gate.WaitAsync(token);
            try
            {
                var raster = await thumbs.RenderCardMeshAsync(mesh, token, kind ?? "item");
                if (raster != null && !token.IsCancellationRequested)
                {
                    image.Source = raster;
                    Cache[cacheKey] = raster;
                }
            }
            finally
            {
                Gate.Release();
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    public static async void LoadNpc(Image image, BrowserThumbnails thumbs, string body, string head, string hair, string beard, string helmet, CancellationToken token, Action? loaded = null)
    {
        try
        {
            string cacheKey = "npc|" + (body ?? "") + "|" + (head ?? "") + "|" + (hair ?? "") + "|" + (beard ?? "") + "|" + (helmet ?? "");
            if (Cache.TryGetValue(cacheKey, out var cached))
            {
                image.Source = cached;
                loaded?.Invoke();
                return;
            }
            image.Source = BrowserThumbnails.MakeSlotPictogram("item");
            await Gate.WaitAsync(token);
            try
            {
                var raster = await thumbs.RenderNpcAsync(body ?? "", head ?? "", hair ?? "", beard ?? "", helmet ?? "", token);
                if (raster != null && !token.IsCancellationRequested)
                {
                    image.Source = raster;
                    Cache[cacheKey] = raster;
                    loaded?.Invoke();
                }
            }
            finally
            {
                Gate.Release();
            }
        }
        catch (OperationCanceledException) { }
        catch { }
    }
}

internal sealed class NpcCardPickerWindow : Window
{
    readonly BrowserThumbnails _thumbs;
    readonly List<NpcCardCategory> _categories;
    readonly WrapPanel _cards;
    readonly ScrollViewer _scroll;
    readonly TextBox _search;
    readonly TextBlock _status;
    readonly StackPanel _filters;
    CancellationTokenSource _cancel = new();
    readonly bool _allowClear;
    int _category;
    public NpcCardChoice? Selected { get; private set; }
    public bool Cleared { get; private set; }

    public NpcCardPickerWindow(string title, List<NpcCardCategory> categories, BrowserThumbnails thumbs, bool allowClear)
    {
        _thumbs = thumbs ?? throw new ArgumentNullException(nameof(thumbs));
        _categories = categories ?? throw new ArgumentNullException(nameof(categories));
        _allowClear = allowClear;

        Title = title;
        Width = 1280;
        Height = 720;
        MinWidth = 980;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _search = new TextBox
        {
            MinHeight = 28, Padding = new Thickness(6, 3, 6, 3),
            Background = UiTheme.Button, Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border, CaretBrush = UiTheme.Text
        };
        _status = new TextBlock { Foreground = UiTheme.Muted, VerticalAlignment = VerticalAlignment.Center };
        _cards = new WrapPanel { Margin = new Thickness(4) };
        _filters = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        _scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _cards,
            Background = UiTheme.Panel
        };

        var root = new DockPanel { LastChildFill = true, Margin = new Thickness(14) };
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock
        {
            Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Text
        });
        header.Children.Add(new TextBlock
        {
            Text = "Click a card to attach it. Search uses a readable name.",
            Foreground = UiTheme.Muted, Margin = new Thickness(0, 4, 0, 8), TextWrapping = TextWrapping.Wrap
        });
        header.Children.Add(_filters);
        header.Children.Add(_search);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (_allowClear)
            buttons.Children.Add(ActionButton("Clear", (_, _) => { Cleared = true; DialogResult = true; Close(); }));
        buttons.Children.Add(ActionButton("Cancel", (_, _) => { DialogResult = false; Close(); }));
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_status);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        root.Children.Add(_scroll);
        Content = root;

        BuildFilters();
        _search.TextChanged += (_, _) => FillCards();
        _scroll.ScrollChanged += (_, _) => LoadVisiblePreviews();
        _scroll.Loaded += (_, _) => LoadVisiblePreviews();
        Closed += (_, _) => _cancel.Cancel();
        FillCards();
    }

    void BuildFilters()
    {
        _filters.Children.Clear();
        if (_categories.Count <= 1) return;
        for (int i = 0; i < _categories.Count; i++)
        {
            int index = i;
            var button = ActionButton(_categories[i].Label, (_, _) =>
            {
                _category = index;
                PaintFilters();
                FillCards();
            });
            button.Tag = index;
            _filters.Children.Add(button);
        }
        PaintFilters();
    }

    void PaintFilters()
    {
        foreach (var child in _filters.Children)
        {
            if (child is not Button button || button.Tag is not int index) continue;
            bool on = index == _category;
            button.Background = on ? UiTheme.Accent : UiTheme.Button;
            button.Foreground = on ? UiTheme.OnAccent : UiTheme.Text;
            button.BorderBrush = on ? UiTheme.Accent : UiTheme.Border;
        }
    }

    void FillCards()
    {
        _cancel.Cancel();
        _cancel.Dispose();
        _cancel = new CancellationTokenSource();
        _cards.Children.Clear();
        if (_categories.Count == 0)
        {
            _status.Text = "No cards.";
            return;
        }
        if (_category < 0 || _category >= _categories.Count) _category = 0;
        string needle = (_search.Text ?? "").Trim();
        int shown = 0;
        foreach (var card in _categories[_category].Cards)
        {
            if (needle.Length > 0
                && card.Title.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0
                && card.Subtitle.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0
                && card.Visual.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            _cards.Children.Add(MakeCard(card));
            shown++;
        }
        _status.Text = shown.ToString() + " cards";
        Dispatcher.BeginInvoke(new Action(LoadVisiblePreviews), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void LoadVisiblePreviews()
    {
        if (_scroll.ViewportHeight <= 0) return;
        double top = _scroll.VerticalOffset - 180;
        double bottom = _scroll.VerticalOffset + _scroll.ViewportHeight + 180;
        foreach (var child in _cards.Children)
        {
            if (child is not Button button || button.Tag is not CardBind bind || bind.Loaded) continue;
            try
            {
                var point = button.TransformToAncestor(_cards).Transform(new Point(0, 0));
                if (point.Y + button.ActualHeight < top || point.Y > bottom) continue;
            }
            catch { continue; }
            bind.Loaded = true;
            NpcCardPreview.Load(bind.Image, _thumbs, bind.Choice.Visual, bind.Choice.Icon, _cancel.Token, bind.Choice.Kind);
        }
    }

    UIElement MakeCard(NpcCardChoice card)
    {
        var image = new Image
        {
            Width = 96, Height = 120, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            Source = BrowserThumbnails.MakeSlotPictogram(card.Kind)
        };
        UIElement content = image;
        bool caption = ShowCaption(card.Kind);
        if (caption)
        {
            var stack = new StackPanel();
            stack.Children.Add(image);
            stack.Children.Add(new TextBlock
            {
                Text = card.Title, Foreground = UiTheme.Text, FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap,
                Margin = new Thickness(2, 4, 2, 0), Width = 240
            });
            content = stack;
        }
        var button = new Button
        {
            Content = content, Width = caption ? 252 : 112, Height = caption ? 156 : 136, Margin = new Thickness(6),
            Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border,
            Cursor = Cursors.Hand, Padding = new Thickness(4),
            ToolTip = card.Title,
            Tag = new CardBind { Choice = card, Image = image }
        };
        button.Click += (_, _) =>
        {
            Selected = card;
            Cleared = false;
            DialogResult = true;
            Close();
        };
        return button;
    }

    static Button ActionButton(string text, RoutedEventHandler click)
    {
        var button = new Button
        {
            Content = text, MinWidth = 96, MinHeight = 30,
            Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 4, 10, 4),
            Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border
        };
        button.Click += click;
        return button;
    }

    public static List<NpcCardChoice> FromParts(IEnumerable<WorldFile.HumanNpcPart> parts, string kind)
    {
        var cards = new List<NpcCardChoice>();
        foreach (var part in parts)
        {
            cards.Add(new NpcCardChoice
            {
                Key = part.TemplatePath,
                Title = part.TemplateName,
                Subtitle = part.Visual,
                Visual = part.Visual,
                Kind = kind,
                Tag = part
            });
        }
        return cards;
    }

    public static List<NpcCardChoice> FromItems(IEnumerable<WorldFile.HumanNpcItem> items)
    {
        var cards = new List<NpcCardChoice>();
        foreach (var item in items)
        {
            cards.Add(new NpcCardChoice
            {
                Key = item.Guid,
                Title = item.TemplateName,
                Subtitle = item.Visual,
                Visual = item.Visual,
                Icon = item.Icon,
                Kind = KindOf(item),
                Tag = item
            });
        }
        return cards;
    }

    static bool ShowCaption(string kind)
    {
        string key = (kind ?? "").ToLowerInvariant();
        return key != "hair" && key != "helmet" && key != "beard" && key != "armor";
    }

    static string KindOf(WorldFile.HumanNpcItem item)
    {
        if (item.UseType == 9 && (
            (item.TemplateName ?? "").IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0
            || (item.Visual ?? "").IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0))
            return "shield";
        if (item.UseType == 5 || item.UseType == 6) return "ranged";
        if (item.UseType == 11 || (item.TemplateName ?? "").IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0
            || (item.TemplateName ?? "").IndexOf("Helm", StringComparison.OrdinalIgnoreCase) >= 0)
            return "helmet";
        if ((item.TemplateName ?? "").IndexOf("Beard", StringComparison.OrdinalIgnoreCase) >= 0)
            return "beard";
        if (item.UseType == 114 || item.UseType == 9)
            return "armor";
        if (item.UseType == 13) return "amulet";
        if (item.UseType == 14) return "ring";
        if (item.UseType == 2 || item.UseType == 3 || item.UseType == 12 || item.UseType == 51 || item.UseType == 52)
            return "weapon";
        return "item";
    }

    sealed class CardBind
    {
        public NpcCardChoice Choice = null!;
        public Image Image = null!;
        public bool Loaded;
    }
}
