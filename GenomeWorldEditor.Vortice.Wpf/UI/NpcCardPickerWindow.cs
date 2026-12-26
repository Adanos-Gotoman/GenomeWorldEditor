using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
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

internal sealed class NpcCardStockPick
{
    public WorldFile.HumanNpcItem Item = null!;
    public int Amount = 1;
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

    static bool IsUprightCard(string? kind)
    {
        string key = (kind ?? "").ToLowerInvariant();
        return key == "potion" || key == "drink" || key == "plant" || key == "ammo";
    }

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
            if (!IsUprightCard(kind) && !string.IsNullOrWhiteSpace(icon))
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

    public static async void LoadFacialHead(Image image, BrowserThumbnails thumbs, string head, string part, string kind, CancellationToken token)
    {
        try
        {
            string cacheKey = "facial|" + (head ?? "") + "|" + (part ?? "") + "|" + (kind ?? "");
            if (Cache.TryGetValue(cacheKey, out var cached))
            {
                image.Source = cached;
                return;
            }
            image.Source = BrowserThumbnails.MakeSlotPictogram(kind ?? "item");
            await Gate.WaitAsync(token);
            try
            {
                var raster = await thumbs.RenderFacialHeadAsync(head ?? "", part ?? "", kind ?? "hair", token);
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
    readonly ComboBox _filters;
    const double CardWidth = 236;
    const double CardGap = 12;
    const int CardColumns = 5;
    CancellationTokenSource _cancel = new();
    readonly bool _allowClear;
    readonly bool _stockFill;
    readonly string _headVisual;
    readonly Dictionary<string, int> _amounts = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _marked = new(StringComparer.OrdinalIgnoreCase);
    int _category;
    public NpcCardChoice? Selected { get; private set; }
    public bool Cleared { get; private set; }
    public List<NpcCardStockPick> StockPicks { get; } = new();

    public NpcCardPickerWindow(string title, List<NpcCardCategory> categories, BrowserThumbnails thumbs, bool allowClear, bool stockFill = false, string headVisual = "")
    {
        _thumbs = thumbs ?? throw new ArgumentNullException(nameof(thumbs));
        _categories = categories ?? throw new ArgumentNullException(nameof(categories));
        _allowClear = allowClear;
        _stockFill = stockFill;
        _headVisual = headVisual ?? "";

        Title = title;
        Width = 1360;
        Height = 760;
        MinWidth = 1320;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _search = new TextBox
        {
            Width = 220, MinHeight = 28, Padding = new Thickness(6, 3, 6, 3),
            Background = UiTheme.Button, Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border, CaretBrush = UiTheme.Text,
            VerticalAlignment = VerticalAlignment.Top
        };
        _status = new TextBlock { Foreground = UiTheme.Muted, VerticalAlignment = VerticalAlignment.Center };
        _cards = new WrapPanel
        {
            Margin = new Thickness(4),
            Width = CardColumns * (CardWidth + CardGap)
        };
        _filters = new ComboBox
        {
            Width = 220, MinHeight = 28, Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            MaxDropDownHeight = 320
        };
        StyleFilterCombo(_filters);
        _scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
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
            Text = _stockFill
                ? "Click a card to mark it. Set quantity under the icon. Done puts the marked items into inventory."
                : "Click a card to attach it. Search uses a readable name.",
            Foreground = UiTheme.Muted, Margin = new Thickness(0, 4, 0, 8), TextWrapping = TextWrapping.Wrap
        });
        var filterRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(_search, Dock.Left);
        filterRow.Children.Add(_search);
        filterRow.Children.Add(_filters);
        header.Children.Add(filterRow);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (_allowClear)
            buttons.Children.Add(ActionButton("Clear", (_, _) => { Cleared = true; DialogResult = true; Close(); }));
        if (_stockFill)
            buttons.Children.Add(ActionButton("Done", (_, _) => AcceptStock(), accent: true));
        buttons.Children.Add(ActionButton("Cancel", (_, _) => { DialogResult = false; Close(); }));
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_status);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        root.Children.Add(_scroll);
        Content = root;

        BuildFilters();
        _filters.SelectionChanged += (_, _) =>
        {
            if (_filters.SelectedIndex < 0) return;
            _category = _filters.SelectedIndex;
            FillCards();
        };
        _search.TextChanged += (_, _) => FillCards();
        _scroll.ScrollChanged += (_, _) => LoadVisiblePreviews();
        _scroll.Loaded += (_, _) => LoadVisiblePreviews();
        Closed += (_, _) => _cancel.Cancel();
        FillCards();
    }

    static void StyleFilterCombo(ComboBox box)
    {
        box.Background = UiTheme.Button;
        box.Foreground = UiTheme.Text;
        box.BorderBrush = UiTheme.Border;
        box.Template = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='ComboBox'>
  <Grid>
    <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template>
        <ControlTemplate TargetType='ToggleButton'>
          <Border Background='{DynamicResource ChromeButton}' BorderBrush='{DynamicResource ChromeBorder}' BorderThickness='1' Padding='8,3'>
            <Path HorizontalAlignment='Right' VerticalAlignment='Center' Data='M 0 0 L 4 4 L 8 0 Z' Fill='{DynamicResource ChromeInk}'/>
          </Border>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter Margin='8,3,22,3' VerticalAlignment='Center' HorizontalAlignment='Left'
                      Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                      ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}' IsHitTestVisible='False'/>
    <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
      <Border Background='{DynamicResource ChromePanel}' BorderBrush='{DynamicResource ChromeBorder}' BorderThickness='1' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
        <ScrollViewer SnapsToDevicePixels='True'>
          <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/>
        </ScrollViewer>
      </Border>
    </Popup>
  </Grid>
</ControlTemplate>");
        box.ItemContainerStyle = (Style)XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ComboBoxItem'>
  <Setter Property='Background' Value='{DynamicResource ChromePanel}'/>
  <Setter Property='Foreground' Value='{DynamicResource ChromeInk}'/>
  <Setter Property='Padding' Value='8,4'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='Transparent' BorderThickness='3,0,0,0' Padding='{TemplateBinding Padding}'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource ChromeButtonHover}'/>
          </Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource ChromeSelected}'/>
            <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource ChromeAccent}'/>
            <Setter Property='Foreground' Value='{DynamicResource ChromeText}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
    }

    void BuildFilters()
    {
        _filters.Items.Clear();
        if (_categories.Count <= 1)
        {
            _filters.Visibility = Visibility.Collapsed;
            return;
        }
        _filters.Visibility = Visibility.Visible;
        for (int i = 0; i < _categories.Count; i++)
            _filters.Items.Add(_categories[i].Label);
        _category = 0;
        _filters.SelectedIndex = 0;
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
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IEnumerable<NpcCardChoice> source = needle.Length > 0
            ? _categories.SelectMany(category => category.Cards)
            : _categories[_category].Cards;
        foreach (var card in source)
        {
            string key = string.IsNullOrWhiteSpace(card.Key) ? card.Title : card.Key;
            if (!seen.Add(key)) continue;
            if (needle.Length > 0
                && card.Title.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0
                && card.Subtitle.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0
                && card.Visual.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            _cards.Children.Add(MakeCard(card));
            shown++;
        }
        _status.Text = _stockFill
            ? shown.ToString() + " cards, " + _marked.Count.ToString() + " marked"
            : shown.ToString() + " cards";
        Dispatcher.BeginInvoke(new Action(LoadVisiblePreviews), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void LoadVisiblePreviews()
    {
        if (_scroll.ViewportHeight <= 0) return;
        double top = _scroll.VerticalOffset - 180;
        double bottom = _scroll.VerticalOffset + _scroll.ViewportHeight + 180;
        foreach (var child in _cards.Children)
        {
            if (child is not FrameworkElement element || element.Tag is not CardBind bind || bind.Loaded) continue;
            try
            {
                var point = element.TransformToAncestor(_cards).Transform(new Point(0, 0));
                if (point.Y + element.ActualHeight < top || point.Y > bottom) continue;
            }
            catch { continue; }
            bind.Loaded = true;
            string kind = bind.Choice.Kind ?? "";
            if ((kind == "hair" || kind == "beard") && _headVisual.Length > 0)
                NpcCardPreview.LoadFacialHead(bind.Image, _thumbs, _headVisual, bind.Choice.Visual, kind, _cancel.Token);
            else
                NpcCardPreview.Load(bind.Image, _thumbs, bind.Choice.Visual, bind.Choice.Icon, _cancel.Token, kind);
        }
    }

    UIElement MakeCard(NpcCardChoice card)
    {
        return _stockFill ? MakeStockCard(card) : MakePickCard(card);
    }

    UIElement MakePickCard(NpcCardChoice card)
    {
        var image = new Image
        {
            Width = 96, Height = 120, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            Source = BrowserThumbnails.MakeSlotPictogram(card.Kind)
        };
        var stack = new StackPanel();
        stack.Children.Add(image);
        stack.Children.Add(new TextBlock
        {
            Text = card.Title, Foreground = UiTheme.Text, FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap,
            Margin = new Thickness(2, 4, 2, 0), Width = CardWidth - 16
        });
        var button = new Button
        {
            Content = stack, Width = CardWidth, Height = 156, Margin = new Thickness(6),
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

    UIElement MakeStockCard(NpcCardChoice card)
    {
        string key = StockKey(card);
        if (!_amounts.ContainsKey(key)) _amounts[key] = 1;
        var image = new Image
        {
            Width = 96, Height = 120, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            Source = BrowserThumbnails.MakeSlotPictogram(card.Kind)
        };
        var stack = new StackPanel();
        stack.Children.Add(image);
        stack.Children.Add(new TextBlock
        {
            Text = card.Title, Foreground = UiTheme.Text, FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap,
            Margin = new Thickness(2, 4, 2, 0), Width = CardWidth - 16
        });
        var qty = new TextBlock
        {
            Text = _amounts[key].ToString(), Foreground = UiTheme.Text, Width = 28,
            TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeights.SemiBold
        };
        var qtyRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
        qtyRow.Children.Add(QtyButton("-", () =>
        {
            _amounts[key] = Math.Max(0, _amounts[key] - 1);
            qty.Text = _amounts[key].ToString();
        }));
        qtyRow.Children.Add(qty);
        qtyRow.Children.Add(QtyButton("+", () =>
        {
            _amounts[key] = _amounts[key] + 1;
            qty.Text = _amounts[key].ToString();
        }));
        stack.Children.Add(qtyRow);
        var border = new Border
        {
            Child = stack, Width = CardWidth, Height = 188, Margin = new Thickness(6),
            Background = UiTheme.Button, BorderBrush = _marked.Contains(key) ? UiTheme.Accent : UiTheme.Border,
            BorderThickness = new Thickness(_marked.Contains(key) ? 2 : 1),
            Cursor = Cursors.Hand, Padding = new Thickness(4),
            ToolTip = card.Title,
            Tag = new CardBind { Choice = card, Image = image }
        };
        border.MouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject src && FindQtyButton(src) != null) return;
            if (_marked.Contains(key)) _marked.Remove(key);
            else _marked.Add(key);
            bool on = _marked.Contains(key);
            border.BorderBrush = on ? UiTheme.Accent : UiTheme.Border;
            border.BorderThickness = new Thickness(on ? 2 : 1);
            _status.Text = _cards.Children.Count.ToString() + " cards, " + _marked.Count.ToString() + " marked";
        };
        return border;
    }

    static Button? FindQtyButton(DependencyObject src)
    {
        while (src != null)
        {
            if (src is Button button && button.Tag as string == "qty") return button;
            src = VisualTreeHelper.GetParent(src);
        }
        return null;
    }

    void AcceptStock()
    {
        StockPicks.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var category in _categories)
        {
            foreach (var card in category.Cards)
            {
                string key = StockKey(card);
                if (!_marked.Contains(key) || !seen.Add(key)) continue;
                if (card.Tag is not WorldFile.HumanNpcItem item) continue;
                int amount = _amounts.TryGetValue(key, out int have) ? have : 1;
                if (amount <= 0) continue;
                StockPicks.Add(new NpcCardStockPick { Item = item, Amount = amount });
            }
        }
        DialogResult = true;
        Close();
    }

    static string StockKey(NpcCardChoice card) =>
        string.IsNullOrWhiteSpace(card.Key) ? card.Title : card.Key;

    static Button QtyButton(string text, Action click)
    {
        var button = new Button
        {
            Content = text, Width = 28, Height = 24, Margin = new Thickness(2, 0, 2, 0),
            Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border,
            Padding = new Thickness(0), Tag = "qty"
        };
        button.Click += (_, e) =>
        {
            click();
            e.Handled = true;
        };
        return button;
    }

    static Button ActionButton(string text, RoutedEventHandler click, bool accent = false)
    {
        var button = new Button
        {
            Content = text, MinWidth = 96, MinHeight = 30,
            Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 4, 10, 4),
            Background = accent ? UiTheme.Accent : UiTheme.Button,
            Foreground = accent ? UiTheme.OnAccent : UiTheme.Text,
            BorderBrush = accent ? UiTheme.Accent : UiTheme.Border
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

    static string KindOf(WorldFile.HumanNpcItem item)
    {
        string name = item.TemplateName ?? "";
        string visual = item.Visual ?? "";
        if (item.UseType == 9 && (
            name.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0
            || visual.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0))
            return "shield";
        if (item.UseType == 4 || item.UseType == 7) return "ammo";
        if (item.UseType == 5 || item.UseType == 6) return "ranged";
        if (item.UseType == 11 || name.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Helm", StringComparison.OrdinalIgnoreCase) >= 0)
            return "helmet";
        if (name.IndexOf("Beard", StringComparison.OrdinalIgnoreCase) >= 0)
            return "beard";
        if (name.StartsWith("It_Armor_", StringComparison.OrdinalIgnoreCase)
            || name.IndexOf("_Armor", StringComparison.OrdinalIgnoreCase) >= 0
            || visual.IndexOf("Hero_Body", StringComparison.OrdinalIgnoreCase) >= 0
            || item.UseType == 114 || item.UseType == 9)
            return "body";
        if (item.UseType == 13) return "amulet";
        if (item.UseType == 14) return "ring";
        if (item.UseType == 2 || item.UseType == 3 || item.UseType == 12 || item.UseType == 51 || item.UseType == 52)
            return "weapon";
        if (name.IndexOf("Potion", StringComparison.OrdinalIgnoreCase) >= 0) return "potion";
        if (item.UseType == 17
            || name.IndexOf("It_Plant", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("It_FakePlant", StringComparison.OrdinalIgnoreCase) >= 0)
            return "plant";
        if (item.UseType == 16) return "drink";
        return "item";
    }

    sealed class CardBind
    {
        public NpcCardChoice Choice = null!;
        public Image Image = null!;
        public bool Loaded;
    }
}
