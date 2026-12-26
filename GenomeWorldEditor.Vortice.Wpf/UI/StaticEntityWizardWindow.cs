using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Threading;
using System.Threading.Tasks;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>
/// First-stage Static Entity creation wizard. It chooses a compiled static visual;
/// the selected visual is passed to the existing scene-placement pipeline.
/// </summary>
internal sealed class StaticEntityWizardWindow : Window
{
    internal sealed class AssetRow : System.ComponentModel.INotifyPropertyChanged
    {
        private ImageSource? _thumbnail;
        public string Name { get; init; } = "";
        public string ResourceName { get; init; } = "";
        public string Category { get; init; } = "";
        public string Region { get; init; } = "";
        public string Path { get; init; } = "";
        public string Format { get; init; } = "";
        public string FullPath => Path;
        public ImageSource? Thumbnail
        {
            get => _thumbnail;
            set
            {
                if (ReferenceEquals(_thumbnail, value)) return;
                _thumbnail = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Thumbnail)));
            }
        }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly List<AssetRow> _all;
    private readonly WpfResourceResolver _resolver;
    private readonly BrowserThumbnails _thumbnails;
    private CancellationTokenSource? _previewCts;
    private CancellationTokenSource? _scanCts;
    private CancellationTokenSource? _iconCts;
    private readonly Button _scan;
    private readonly Button _copyReport;
    private readonly Image _preview;
    private readonly ListBox _assets;
    private readonly TextBox _search;
    private readonly ComboBox _category;
    private readonly ComboBox _speedTreeRegion;
    private readonly ToggleButton _myrtanaFilter;
    private readonly ToggleButton _varantFilter;
    private readonly ToggleButton _nordmarFilter;
    private readonly TextBlock _details;
    private readonly TextBlock _status;
    private readonly Button _create;
    private readonly ToggleButton _iconsView;
    private readonly System.Collections.ObjectModel.ObservableCollection<AssetRow> _displayedRows = new();
    private List<AssetRow> _filteredRows = new();
    private const int AssetPageSize = 96;
    private bool _isAppendingAssetPage;
    private const int IconPreviewBatchSize = 16;
    private bool _updatingRegionFilters;

    public string? SelectedResourcePath { get; private set; }

    public StaticEntityWizardWindow(WpfResourceResolver resolver, BrowserThumbnails thumbnails)
    {
        if (resolver == null) throw new ArgumentNullException(nameof(resolver));
        _resolver = resolver;
        _thumbnails = thumbnails ?? throw new ArgumentNullException(nameof(thumbnails));

        _all = resolver.EnumerateEntries()
            .Where(x => string.Equals(x.source, "disk", StringComparison.OrdinalIgnoreCase))
            .Where(x => IsStaticMesh(x.name))
            .Where(x => !string.IsNullOrWhiteSpace(x.location) && File.Exists(x.location))
            .Select(x => new AssetRow
            {
                Name = Path.GetFileNameWithoutExtension(x.name.Replace('/', Path.DirectorySeparatorChar)),
                ResourceName = Path.GetFileName(x.name.Replace('/', Path.DirectorySeparatorChar)),
                Category = CategoryOf(x.name),
                Region = RegionOf(x.name, x.location),
                Path = x.location,
                Format = Path.GetExtension(x.name).ToUpperInvariant(),
                Thumbnail = BrowserThumbnails.MakeTypeThumb(Path.GetExtension(x.name).TrimStart('.').ToUpperInvariant())
            })
            .GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(x => x.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Title = "Create Static Entity";
        // Fixed geometry keeps the five-column icon grid at a predictable
        // cell width, preserving equal gutters around every card.
        Width = 1280;
        Height = 820;
        MinWidth = 1280;
        MaxWidth = 1280;
        MinHeight = 820;
        MaxHeight = 820;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _search = new TextBox
        {
            MinWidth = 260,
            Height = 30,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = "Search by mesh name or resource path"
        };
        _search.TextChanged += (_, _) => ApplyFilter();

        _category = new ComboBox
        {
            Width = 190,
            Height = 30,
            Margin = new Thickness(0, 0, 8, 0),
            ItemsSource = new[] { "All categories" }.Concat(_all.Select(x => x.Category).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x)).ToList(),
            SelectedIndex = 0
        };
        // World & architecture remains visible as a planned category, but is
        // temporarily unavailable until its dedicated user-defined filters exist.
        var categoryItemStyle = new Style(typeof(ComboBoxItem));
        categoryItemStyle.Triggers.Add(new Trigger
        {
            Property = ContentControl.ContentProperty,
            Value = "World & architecture",
            Setters = { new Setter(IsEnabledProperty, false), new Setter(OpacityProperty, 0.45) }
        });
        _category.ItemContainerStyle = categoryItemStyle;
        _category.SelectionChanged += (_, _) => ApplyFilter();

        _speedTreeRegion = new ComboBox
        {
            Width = 150,
            Height = 30,
            Margin = new Thickness(0, 0, 8, 0),
            ItemsSource = new[] { "All regions", "Myrtana", "Varant", "Nordmar" },
            SelectedIndex = 0,
            Visibility = Visibility.Collapsed,
            ToolTip = "Filter SpeedTree assets by game region"
        };
        _speedTreeRegion.SelectionChanged += (_, _) => ApplyFilter();

        _assets = new ListBox
        {
            Background = UiTheme.Panel,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.BorderSoft,
            ItemTemplate = (DataTemplate)Application.Current.FindResource("StaticEntityRow"),
            ItemsPanel = (ItemsPanelTemplate)Application.Current.FindResource("BrowserRowsPanel"),
            MinWidth = 360
        };
        VirtualizingPanel.SetIsVirtualizing(_assets, true);
        VirtualizingPanel.SetVirtualizationMode(_assets, VirtualizationMode.Recycling);
        ScrollViewer.SetCanContentScroll(_assets, true);
        _assets.ItemsSource = _displayedRows;
        _assets.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(Assets_ScrollChanged));
        _assets.SelectionChanged += async (_, _) => await UpdateDetailsAsync();

        _details = new TextBlock
        {
            Foreground = UiTheme.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 6, 8, 4),
            VerticalAlignment = VerticalAlignment.Top,
            MaxHeight = 80
        };

        // The large selection preview is independent from the tiny icon cache.
        // Its natural pixel aspect matches the measured right pane.
        _preview = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(4)
        };
        RenderOptions.SetBitmapScalingMode(_preview, BitmapScalingMode.HighQuality);

        _status = new TextBlock
        {
            Foreground = UiTheme.Dim,
            VerticalAlignment = VerticalAlignment.Center
        };

        _create = new Button
        {
            Content = "Continue to placement",
            MinWidth = 140,
            Padding = new Thickness(12, 6, 12, 6),
            IsDefault = true,
            IsEnabled = false,
            Background = UiTheme.Accent,
            Foreground = UiTheme.OnAccent,
            BorderBrush = UiTheme.Accent
        };
        _create.Click += (_, _) =>
        {
            if (_assets.SelectedItem is not AssetRow row || !File.Exists(row.Path)) return;
            SelectedResourcePath = row.Path;
            DialogResult = true;
        };

        _scan = new Button
        {
            Content = "Analyze NODE corpus",
            MinWidth = 150,
            Padding = new Thickness(12, 6, 12, 6),
            Background = UiTheme.Button,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border
        };
        _scan.Click += async (_, _) => await ScanNodeSchemasAsync();

        _copyReport = new Button
        {
            Content = "Copy report",
            MinWidth = 110,
            Padding = new Thickness(12, 6, 12, 6),
            IsEnabled = false,
            Background = UiTheme.Button,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border
        };
        _copyReport.Click += (_, _) =>
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(_details.Text))
                {
                    Clipboard.SetText(_details.Text);
                    _status.Text = "NODE schema report copied to clipboard.";
                }
            }
            catch (Exception ex) { _status.Text = "Could not copy report: " + ex.Message; }
        };

        var myrtanaIcon = new Canvas { Width = 16, Height = 16 };
        myrtanaIcon.Children.Add(new System.Windows.Shapes.Path
        {
            Fill = new SolidColorBrush(Color.FromRgb(0x3E, 0x8E, 0x46)),
            Data = System.Windows.Media.Geometry.Parse("M1.2,13.8 L6,5.2 L8.4,8.6 L11.8,3 L15,13.8 Z")
        });
        myrtanaIcon.Children.Add(new System.Windows.Shapes.Path
        {
            Fill = new SolidColorBrush(Color.FromRgb(0x67, 0xC1, 0x6A)),
            Data = System.Windows.Media.Geometry.Parse("M6,5.2 L8.4,8.6 L7.1,8.6 L6.6,7.4 Z")
        });
        _myrtanaFilter = MakeRegionFilterButton("Myrtana", "Myrtana SpeedTree resources", myrtanaIcon);

        var nordmarIcon = new Canvas { Width = 16, Height = 16 };
        nordmarIcon.Children.Add(new System.Windows.Shapes.Path
        {
            Fill = new SolidColorBrush(Color.FromRgb(0x3D, 0x7E, 0xBF)),
            Data = System.Windows.Media.Geometry.Parse("M1.2,13.8 L6,5.2 L8.4,8.6 L11.8,3 L15,13.8 Z")
        });
        nordmarIcon.Children.Add(new System.Windows.Shapes.Path
        {
            Fill = new SolidColorBrush(Color.FromRgb(0xE7, 0xF3, 0xFB)),
            Data = System.Windows.Media.Geometry.Parse("M10.4,5.4 L11.8,3 L13.2,5.4 Z")
        });
        _nordmarFilter = MakeRegionFilterButton("Nordmar", "Nordmar SpeedTree resources", nordmarIcon);

        var varantIcon = new Canvas { Width = 16, Height = 16 };
        var varantSun = new System.Windows.Shapes.Ellipse
        {
            Width = 3.1,
            Height = 3.1,
            Fill = new SolidColorBrush(Color.FromRgb(0xF0, 0xD5, 0x6A))
        };
        Canvas.SetLeft(varantSun, 11.2);
        Canvas.SetTop(varantSun, 1.2);
        varantIcon.Children.Add(varantSun);
        varantIcon.Children.Add(new System.Windows.Shapes.Path
        {
            Fill = new SolidColorBrush(Color.FromRgb(0xE2, 0xB3, 0x40)),
            Data = System.Windows.Media.Geometry.Parse("M0.8,11 C3.4,8 5.6,8.2 7.4,10.6 C9,12.6 10.8,8.2 13.4,9.2 C14.6,9.6 15.2,10.4 15.2,11.2 L15.2,14.4 L0.8,14.4 Z")
        });
        varantIcon.Children.Add(new System.Windows.Shapes.Path
        {
            Fill = new SolidColorBrush(Color.FromRgb(0xC4, 0x92, 0x2A)),
            Data = System.Windows.Media.Geometry.Parse("M0.8,12.6 C2.8,11.2 4.6,11.6 6,12.8 C7.8,14.2 10,11.2 12.4,11.8 C13.8,12.2 14.8,12.8 15.2,13.2 L15.2,14.4 L0.8,14.4 Z")
        });
        _varantFilter = MakeRegionFilterButton("Varant", "Varant SpeedTree resources", varantIcon);
        _myrtanaFilter.Checked += (_, _) => ApplyRegionButton("Myrtana", _myrtanaFilter);
        _varantFilter.Checked += (_, _) => ApplyRegionButton("Varant", _varantFilter);
        _nordmarFilter.Checked += (_, _) => ApplyRegionButton("Nordmar", _nordmarFilter);
        _myrtanaFilter.Unchecked += (_, _) => ApplyRegionButton(null, _myrtanaFilter);
        _varantFilter.Unchecked += (_, _) => ApplyRegionButton(null, _varantFilter);
        _nordmarFilter.Unchecked += (_, _) => ApplyRegionButton(null, _nordmarFilter);

        var cancel = new Button
        {
            Content = "Cancel",
            MinWidth = 100,
            Padding = new Thickness(12, 6, 12, 6),
            IsCancel = true,
            Background = UiTheme.Button,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border
        };

        _iconsView = new ToggleButton
        {
            Content = "Icons",
            Width = 72,
            Height = 30,
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = "Switch between aligned list and Data Browser-style icon cards",
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _iconsView.Checked += (_, _) => ApplyAssetView(true);
        _iconsView.Unchecked += (_, _) => ApplyAssetView(false);

        var filters = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(_category, Dock.Right);
        DockPanel.SetDock(_speedTreeRegion, Dock.Right);
        DockPanel.SetDock(_iconsView, Dock.Right);
        filters.Children.Add(_category);
        filters.Children.Add(_speedTreeRegion);
        filters.Children.Add(_iconsView);
        filters.Children.Add(_search);

        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star), MinWidth = 340 });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4, GridUnitType.Star), MinWidth = 260 });
        Grid.SetColumn(_assets, 0);
        var detailPanel = new Grid { ClipToBounds = true };
        detailPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        detailPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_preview, 0);
        Grid.SetRow(_details, 1);
        detailPanel.Children.Add(_preview);
        detailPanel.Children.Add(_details);
        Grid.SetColumn(detailPanel, 1);
        split.Children.Add(_assets);
        split.Children.Add(detailPanel);

        var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 10, 0, 0) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        // NODE corpus analysis remains available internally for format research,
        // but is not a user-facing placement action. The region shortcuts take its place.
        actions.Children.Add(_myrtanaFilter);
        actions.Children.Add(_varantFilter);
        actions.Children.Add(_nordmarFilter);
        actions.Children.Add(new Border { Width = 8 });
        actions.Children.Add(_create);
        var cancelWrap = new Border { Margin = new Thickness(8, 0, 0, 0), Child = cancel };
        actions.Children.Add(cancelWrap);
        DockPanel.SetDock(actions, Dock.Right);
        footer.Children.Add(actions);
        footer.Children.Add(_status);

        var root = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(filters, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(filters);
        root.Children.Add(footer);
        root.Children.Add(split);
        Content = root;
        Loaded += async (_, _) => await UpdateDetailsAsync();

        ApplyFilter();
        if (_assets.Items.Count > 0) _assets.SelectedIndex = 0;
    }

    private static bool IsStaticMesh(string name)
    {
        string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
        if (ext is not (".xcmsh" or ".xmsh" or ".spt")) return false;

        string normalizedName = (name ?? "").Replace('\\', '/');
        string lower = normalizedName.ToLowerInvariant();
        // Landscape/terrain resources are deliberately hidden from this first
        // static-object workflow; they will get a dedicated tool later.
        if (lower.Contains("landscape", StringComparison.Ordinal)
            || lower.Contains("terrain", StringComparison.Ordinal)
            || lower.Contains("heightmap", StringComparison.Ordinal))
            return false;

        // Water surfaces and water-body meshes are not ordinary static props.
        // Keep them out of All categories as well as the disabled architecture
        // category until a dedicated, user-configurable filter system is added.
        string[] waterTokens = { "water", "watersurface", "water_surface", "waterplane", "water_plane",
            "watermesh", "water_mesh", "river", "lake", "ocean", "sea", "waterfall" };
        string[] resourceTokens = lower.Split(new[] { '_', '-', '.', '/', '\\', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (waterTokens.Any(w => resourceTokens.Any(t => string.Equals(t, w, StringComparison.OrdinalIgnoreCase)))
            || lower.Contains("water_surface", StringComparison.Ordinal)
            || lower.Contains("waterplane", StringComparison.Ordinal))
            return false;

        // Hair and facial-hair meshes are character attachments, not world props.
        string[] tokens = lower.Split(new[] { '_', '-', '.', '/', '\\', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string token in tokens)
        {
            if (token is "hair" or "hairs" or "haar" or "haare"
                or "beard" or "beards" or "bart" or "moustache" or "mustache"
                or "facialhair" or "facial_hair")
                return false;
            if (token.StartsWith("hair", StringComparison.Ordinal)
                || token.StartsWith("beard", StringComparison.Ordinal)
                || token.StartsWith("bart", StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    private static string CategoryOf(string path)
    {
        // Resource paths returned by WpfResourceResolver are often flat leaf names
        // (for example G3_Object_Chair_01.xcmsh). Treating path segments as
        // categories therefore turns every mesh into its own category. Use the
        // game's stable resource-family prefixes instead, with a single fallback.
        string name = Path.GetFileNameWithoutExtension((path ?? "").Replace('\\', '/'));
        if (Path.GetExtension(path ?? "").Equals(".spt", StringComparison.OrdinalIgnoreCase))
            return "SpeedTree";

        if (name.StartsWith("G3_World_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Building_", StringComparison.OrdinalIgnoreCase))
            return "World & architecture";
        if (name.StartsWith("G3_Object_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Prop_", StringComparison.OrdinalIgnoreCase))
            return "Objects & props";
        if (name.StartsWith("G3_Nature_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Tree_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Grass_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Foliage_", StringComparison.OrdinalIgnoreCase))
            return "Nature";
        if (name.StartsWith("G3_Character_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_NPC_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Actor_", StringComparison.OrdinalIgnoreCase))
            return "Characters";
        if (name.StartsWith("G3_Item_", StringComparison.OrdinalIgnoreCase))
            return "Items";
        if (name.StartsWith("G3_Weapon_", StringComparison.OrdinalIgnoreCase))
            return "Weapons";
        if (name.StartsWith("G3_Armor_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Cloth_", StringComparison.OrdinalIgnoreCase))
            return "Armor & clothing";
        if (name.StartsWith("G3_FX_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("G3_Effect_", StringComparison.OrdinalIgnoreCase))
            return "Effects";

        return "Other";
    }

    private static string RegionOf(string resourceName, string fullPath)
    {
        // Region is a folder-level heuristic, not a mesh-name heuristic.
        // The resolver exposes both the path relative to each indexed Data root
        // and the absolute disk path, so inspect directory segments from both.
        static string MatchRegionSegment(string segment)
        {
            string value = segment.Trim().Trim('_', '-', ' ');
            string compact = value.Replace("_", "", StringComparison.Ordinal)
                                  .Replace("-", "", StringComparison.Ordinal)
                                  .Replace(" ", "", StringComparison.Ordinal);

            if (compact.Equals("Myrtana", StringComparison.OrdinalIgnoreCase)
                || compact.StartsWith("G3Myrtana", StringComparison.OrdinalIgnoreCase)
                || compact.StartsWith("Myrtana", StringComparison.OrdinalIgnoreCase))
                return "Myrtana";
            if (compact.Equals("Varant", StringComparison.OrdinalIgnoreCase)
                || compact.StartsWith("G3Varant", StringComparison.OrdinalIgnoreCase)
                || compact.StartsWith("Varant", StringComparison.OrdinalIgnoreCase))
                return "Varant";
            if (compact.Equals("Nordmar", StringComparison.OrdinalIgnoreCase)
                || compact.StartsWith("G3Nordmar", StringComparison.OrdinalIgnoreCase)
                || compact.StartsWith("Nordmar", StringComparison.OrdinalIgnoreCase))
                return "Nordmar";
            return "";
        }

        static string FindInDirectorySegments(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string normalized = path.Replace('\\', '/').TrimEnd('/');
            string directory = Path.HasExtension(normalized)
                ? Path.GetDirectoryName(normalized.Replace('/', Path.DirectorySeparatorChar))?.Replace('\\', '/') ?? ""
                : normalized;
            foreach (string segment in directory.Split('/', StringSplitOptions.RemoveEmptyEntries).Reverse())
            {
                string region = MatchRegionSegment(segment);
                if (region.Length != 0) return region;
            }
            return "";
        }

        // Prefer the resource's relative folder hierarchy. Fall back to the
        // absolute disk hierarchy when the indexed root itself carries the region.
        string region = FindInDirectorySegments(resourceName);
        if (region.Length != 0) return region;
        return FindInDirectorySegments(fullPath);
    }

    private ToggleButton MakeRegionFilterButton(string region, string tooltip, Canvas iconCanvas)
    {
        var icon = new Viewbox { Width = 16, Height = 16, Child = iconCanvas };
        return new ToggleButton
        {
            Content = icon,
            Width = 32,
            Height = 30,
            Margin = new Thickness(0, 0, 6, 0),
            Padding = new Thickness(6),
            ToolTip = tooltip,
            Background = UiTheme.Button,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border,
            Tag = region
        };
    }

    private void ApplyRegionButton(string? region, ToggleButton source)
    {
        if (_updatingRegionFilters) return;

        _updatingRegionFilters = true;
        try
        {
            if (source.IsChecked == true)
            {
                foreach (var button in new[] { _myrtanaFilter, _varantFilter, _nordmarFilter })
                    if (!ReferenceEquals(button, source)) button.IsChecked = false;
                _category.SelectedItem = "SpeedTree";
                _speedTreeRegion.SelectedItem = region ?? "All regions";
            }
            else if (new[] { _myrtanaFilter, _varantFilter, _nordmarFilter }.All(b => b.IsChecked != true))
            {
                _speedTreeRegion.SelectedItem = "All regions";
            }
        }
        finally
        {
            _updatingRegionFilters = false;
        }

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        // ComboBox changes raised while a region shortcut updates the other
        // controls are intermediate states. Apply the combined filter once.
        if (_updatingRegionFilters) return;

        string query = _search.Text?.Trim() ?? "";
        string category = _category.SelectedItem as string ?? "All categories";
        string region = _speedTreeRegion.SelectedItem as string ?? "All regions";
        _speedTreeRegion.Visibility = category.Equals("SpeedTree", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;
        _filteredRows = _all.Where(x =>
            (category == "All categories" || string.Equals(x.Category, category, StringComparison.OrdinalIgnoreCase)) &&
            (category != "SpeedTree" || region == "All regions" || string.Equals(x.Region, region, StringComparison.OrdinalIgnoreCase)) &&
            (query.Length == 0 || x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             x.Path.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        _iconCts?.Cancel();
        RefreshAssetItems();
    }

    private void RefreshAssetItems()
    {
        _isAppendingAssetPage = true;
        try
        {
            _displayedRows.Clear();
            foreach (var row in _filteredRows.Take(AssetPageSize))
                _displayedRows.Add(row);
        }
        finally { _isAppendingAssetPage = false; }

        _status.Text = _filteredRows.Count > _displayedRows.Count
            ? "Showing " + _displayedRows.Count + " of " + _filteredRows.Count + " matching resources"
            : _filteredRows.Count + " static mesh resources";

        if (_filteredRows.Count == 0)
        {
            _previewCts?.Cancel();
            _preview.Source = null;
            _details.Text = "";
            _details.ToolTip = null;
            _create.IsEnabled = false;
        }
        else if (_assets.SelectedItem is not AssetRow selected || !_displayedRows.Contains(selected))
            _assets.SelectedIndex = 0;

        _ = LoadIconPreviewsAsync(_displayedRows.ToList());
    }

    private void Assets_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_isAppendingAssetPage || _displayedRows.Count >= _filteredRows.Count) return;
        if (e.OriginalSource is not ScrollViewer scroll) return;

        double threshold = Math.Max(2, scroll.ViewportHeight * 0.35);
        if (scroll.VerticalOffset + scroll.ViewportHeight < scroll.ExtentHeight - threshold) return;
        AppendNextAssetPage();
    }

    private void AppendNextAssetPage()
    {
        if (_isAppendingAssetPage || _displayedRows.Count >= _filteredRows.Count) return;
        int start = _displayedRows.Count;
        var next = _filteredRows.Skip(start).Take(AssetPageSize).ToList();
        if (next.Count == 0) return;

        _isAppendingAssetPage = true;
        try
        {
            foreach (var row in next) _displayedRows.Add(row);
        }
        finally { _isAppendingAssetPage = false; }

        _status.Text = _displayedRows.Count < _filteredRows.Count
            ? "Showing " + _displayedRows.Count + " of " + _filteredRows.Count + " matching resources"
            : _filteredRows.Count + " static mesh resources";
        // If a page arrives while earlier previews are still rendering, restart
        // over all currently displayed rows. Completed thumbnails are skipped, so
        // the in-flight work from the previous page is not abandoned.
        _ = LoadIconPreviewsAsync(_displayedRows.ToList());
    }

    private void ApplyAssetView(bool icons)
    {
        _assets.ItemsPanel = (ItemsPanelTemplate)Application.Current.FindResource(icons ? "StaticEntityIconsGrid" : "BrowserRowsPanel");
        _assets.ItemTemplate = (DataTemplate)Application.Current.FindResource(icons ? "BrowserIcon" : "StaticEntityRow");

        // UniformGrid owns the layout in icon mode: exactly five columns,
        // with as many rows as the filtered/page-limited item count requires.
        // Disable horizontal scrolling so the grid cannot expand into one long row.
        ScrollViewer.SetHorizontalScrollBarVisibility(_assets, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(_assets, ScrollBarVisibility.Auto);
        ScrollViewer.SetCanContentScroll(_assets, true);
        if (icons)
        {
            var baseStyle = (Style)Application.Current.FindResource(typeof(ListBoxItem));
            var gridCardStyle = new Style(typeof(ListBoxItem), baseStyle);
            gridCardStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
            gridCardStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            gridCardStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6)));
            _assets.ItemContainerStyle = gridCardStyle;
        }
        else
        {
            _assets.ClearValue(ItemsControl.ItemContainerStyleProperty);
        }

        RefreshAssetItems();
    }

    private async Task LoadIconPreviewsAsync(IReadOnlyList<AssetRow> rows)
    {
        // A previous page/filter may still be unwinding from an awaited render.
        // Cancel it, but let that invocation dispose its own CTS in its finally.
        _iconCts?.Cancel();
        var cts = new CancellationTokenSource();
        _iconCts = cts;
        CancellationToken token = cts.Token;
        int rendered = 0;
        try
        {
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                if (row.Thumbnail != null && row.Thumbnail.Width > 64) continue;

                // Process the complete visible page, yielding to WPF after each small batch.
                // The old hard break at 16 left every remaining card on its XMSh placeholder.
                // Use the full material/texture resolver for the same appearance as the detail preview.
                var image = await Task.Run(
                    () => _thumbnails.RenderMeshAsync(row.ResourceName, row.Path, token, fastPreview: false),
                    token);
                token.ThrowIfCancellationRequested();
                if (image != null) row.Thumbnail = image;
                rendered++;

                if (rendered % IconPreviewBatchSize == 0)
                {
                    _status.Text = "Rendering previews: " + rendered + " / " + rows.Count;
                    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                }
            }
            if (!token.IsCancellationRequested)
                _status.Text = "Previews ready: " + rows.Count + " resources";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _status.Text = "Icon previews: " + ex.Message; }
        finally
        {
            if (ReferenceEquals(_iconCts, cts))
                _iconCts = null;
            cts.Dispose();
        }
    }


    protected override void OnClosed(EventArgs e)
    {
        _previewCts?.Cancel();
        _iconCts?.Cancel();
        _iconCts = null;
        _previewCts = null;
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = null;
        base.OnClosed(e);
    }

    private async Task ScanNodeSchemasAsync()
    {
        if (_scanCts != null)
        {
            _scanCts.Cancel();
            _status.Text = "Cancelling NODE schema scan...";
            return;
        }

        var cts = new CancellationTokenSource();
        _scanCts = cts;
        _scan.Content = "Cancel scan";
        _status.Text = "Enumerating configured Data roots...";
        var warnings = new List<string>();
        try
        {
            var report = await Task.Run(() =>
            {
                var paths = EnumerateNodeFiles(_resolver.Roots, cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                return GenomeWorldEditor.Dx11.Formats.World.StaticEntitySchemaInventory.BuildFromPaths(
                    paths,
                    (done, total, path) =>
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        if (done == 1 || done == total || done % 25 == 0)
                            Dispatcher.BeginInvoke(new Action(() =>
                                _status.Text = "Analyzing NODE files: " + done + " / " + total));
                    },
                    warning =>
                    {
                        lock (warnings)
                        {
                            if (warnings.Count < 20) warnings.Add(warning);
                        }
                    });
            }, cts.Token);

            _details.Text = report.ToText();
            _copyReport.IsEnabled = true;
            lock (warnings)
            {
                if (warnings.Count > 0)
                    _details.Text += "\nWarnings (first " + warnings.Count + "):\n" + string.Join("\n", warnings);
            }
            _status.Text = "NODE scan finished. Parsed " + report.FilesScanned +
                ", failed " + report.FilesFailed + ", static visuals " + report.StaticVisualEntities + ".";
        }
        catch (OperationCanceledException)
        {
            _status.Text = "NODE schema scan cancelled.";
        }
        catch (Exception ex)
        {
            _status.Text = "NODE schema scan failed: " + ex.Message;
        }
        finally
        {
            if (ReferenceEquals(_scanCts, cts))
            {
                _scanCts.Dispose();
                _scanCts = null;
                _scan.Content = "Analyze NODE corpus";
            }
        }
    }

    private static List<string> EnumerateNodeFiles(IEnumerable<string> roots, CancellationToken token)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (roots == null) return result;

        foreach (string root in roots)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            try
            {
                if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) continue;
            }
            catch { continue; }
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string directory = pending.Pop();
                try
                {
                    foreach (string file in Directory.EnumerateFiles(directory, "*.node", SearchOption.TopDirectoryOnly))
                    {
                        token.ThrowIfCancellationRequested();
                        if (seen.Add(file)) result.Add(file);
                    }
                    foreach (string child in Directory.EnumerateDirectories(directory, "*", SearchOption.TopDirectoryOnly))
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue;
                        }
                        catch { continue; }
                        pending.Push(child);
                    }
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
        }
        return result;
    }

    private async Task UpdateDetailsAsync()
    {
        _previewCts?.Cancel();
        _preview.Source = null;
        if (_assets.SelectedItem is not AssetRow row)
        {
            _details.Text = "";
            _details.ToolTip = null;
            _create.IsEnabled = false;
            return;
        }

        _details.Text = row.Name + "\n" + row.Path;
        _details.ToolTip = row.Path;
        _create.IsEnabled = File.Exists(row.Path);
        // Initial selection is made in the constructor, before the pane has a size.
        // Loaded will issue the first correctly sized render.
        if (!IsLoaded) return;

        var cts = new CancellationTokenSource();
        _previewCts = cts;
        CancellationToken token = cts.Token;
        try
        {
            // Let the name/path row settle before measuring the remaining viewport.
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Loaded);
            token.ThrowIfCancellationRequested();
            var dpi = VisualTreeHelper.GetDpi(_preview);
            double width = (_preview.ActualWidth > 0 ? _preview.ActualWidth : 530) * dpi.DpiScaleX * 1.5;
            double height = (_preview.ActualHeight > 0 ? _preview.ActualHeight : 650) * dpi.DpiScaleY * 1.5;
            // Supersample the selected asset, preserve the pane aspect ratio and
            // cap the allocation. The browser's page thumbnails stay at 128 px.
            double fit = Math.Min(1.0, 2048.0 / Math.Max(width, height));
            int pixelWidth = Math.Clamp((int)Math.Ceiling(width * fit), 96, 2048);
            int pixelHeight = Math.Clamp((int)Math.Ceiling(height * fit), 96, 2048);
            var image = await Task.Run(
                () => _thumbnails.RenderMeshAsync(row.ResourceName, row.Path, token,
                    fastPreview: false, previewWidth: pixelWidth, previewHeight: pixelHeight), token);
            if (!token.IsCancellationRequested && ReferenceEquals(_previewCts, cts)
                && ReferenceEquals(_assets.SelectedItem, row) && image != null)
                _preview.Source = image;
        }
        catch (OperationCanceledException) { }
        catch { /* a missing preview must not block selecting the resource */ }
        finally
        {
            if (ReferenceEquals(_previewCts, cts)) _previewCts = null;
            cts.Dispose();
        }
    }

}
