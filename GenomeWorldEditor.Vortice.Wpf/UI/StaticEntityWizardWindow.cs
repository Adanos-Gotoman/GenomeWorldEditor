using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>
/// First-stage Static Entity creation wizard. It chooses a compiled static visual;
/// actual entity construction remains in the shared placement/save pipeline.
/// </summary>
internal sealed class StaticEntityWizardWindow : Window
{
    internal sealed class AssetRow
    {
        public string Name { get; init; } = "";
        public string Category { get; init; } = "";
        public string Path { get; init; } = "";
        public string Format { get; init; } = "";
        public string DisplayName => Name + "   ·   " + Category;
        public string Details => Path;
    }

    private readonly List<AssetRow> _all;
    private readonly ListBox _assets;
    private readonly TextBox _search;
    private readonly ComboBox _category;
    private readonly TextBlock _details;
    private readonly TextBlock _status;
    private readonly Button _create;

    public string? SelectedResourcePath { get; private set; }

    public StaticEntityWizardWindow(WpfResourceResolver resolver)
    {
        if (resolver == null) throw new ArgumentNullException(nameof(resolver));

        _all = resolver.EnumerateEntries()
            .Where(x => string.Equals(x.source, "disk", StringComparison.OrdinalIgnoreCase))
            .Where(x => IsStaticMesh(x.name))
            .Where(x => !string.IsNullOrWhiteSpace(x.location) && File.Exists(x.location))
            .Select(x => new AssetRow
            {
                Name = Path.GetFileNameWithoutExtension(x.name.Replace('/', Path.DirectorySeparatorChar)),
                Category = CategoryOf(x.name),
                Path = x.location,
                Format = Path.GetExtension(x.name).ToUpperInvariant()
            })
            .GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(x => x.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Title = "Create Static Entity";
        Width = 900;
        Height = 620;
        MinWidth = 720;
        MinHeight = 480;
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
        _category.SelectionChanged += (_, _) => ApplyFilter();

        _assets = new ListBox
        {
            Background = UiTheme.Panel,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.BorderSoft,
            DisplayMemberPath = nameof(AssetRow.DisplayName),
            MinWidth = 360
        };
        _assets.SelectionChanged += (_, _) => UpdateDetails();

        _details = new TextBlock
        {
            Foreground = UiTheme.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(12),
            VerticalAlignment = VerticalAlignment.Top
        };

        _status = new TextBlock
        {
            Foreground = UiTheme.Dim,
            VerticalAlignment = VerticalAlignment.Center
        };

        _create = new Button
        {
            Content = "Create and place",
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

        var intro = new TextBlock
        {
            Text = "Choose the visual resource for the new static object. GWE will create a scene instance and let you position it in the viewport. The resource is the appearance; the world entity, GUID, sector assignment and save data are handled by the editor.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = UiTheme.Text,
            Margin = new Thickness(0, 0, 0, 12)
        };

        var filters = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(_category, Dock.Right);
        filters.Children.Add(_category);
        filters.Children.Add(_search);

        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star), MinWidth = 340 });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4, GridUnitType.Star), MinWidth = 260 });
        Grid.SetColumn(_assets, 0);
        Grid.SetColumn(_details, 1);
        split.Children.Add(_assets);
        split.Children.Add(_details);

        var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 10, 0, 0) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(_create);
        var cancelWrap = new Border { Margin = new Thickness(8, 0, 0, 0), Child = cancel };
        actions.Children.Add(cancelWrap);
        DockPanel.SetDock(actions, Dock.Right);
        footer.Children.Add(actions);
        footer.Children.Add(_status);

        var root = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(intro, Dock.Top);
        DockPanel.SetDock(filters, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(intro);
        root.Children.Add(filters);
        root.Children.Add(footer);
        root.Children.Add(split);
        Content = root;

        ApplyFilter();
        if (_assets.Items.Count > 0) _assets.SelectedIndex = 0;
    }

    private static bool IsStaticMesh(string name)
    {
        string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
        return ext is ".xcmsh" or ".xmsh" or ".xnvmsh";
    }

    private static string CategoryOf(string path)
    {
        string normalized = (path ?? "").Replace('\\', '/').Trim('/');
        string[] parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && string.Equals(parts[0], "Data", StringComparison.OrdinalIgnoreCase))
            return parts[1];
        return parts.Length >= 2 ? parts[0] : "Other";
    }

    private void ApplyFilter()
    {
        string query = _search.Text?.Trim() ?? "";
        string category = _category.SelectedItem as string ?? "All categories";
        var rows = _all.Where(x =>
            (category == "All categories" || string.Equals(x.Category, category, StringComparison.OrdinalIgnoreCase)) &&
            (query.Length == 0 || x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             x.Path.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        _assets.ItemsSource = rows;
        _status.Text = rows.Count + " static mesh resources";
        if (rows.Count == 0)
        {
            _details.Text = "No matching compiled static meshes. Check the configured Data roots and resource index.";
            _create.IsEnabled = false;
        }
        else if (_assets.SelectedItem is not AssetRow selected || !rows.Contains(selected))
            _assets.SelectedIndex = 0;
    }

    private void UpdateDetails()
    {
        if (_assets.SelectedItem is not AssetRow row)
        {
            _details.Text = "Select a mesh to inspect its resource path.";
            _create.IsEnabled = false;
            return;
        }

        _details.Text = "STATIC VISUAL\n\n" + row.Name + "\n\nFormat: " + row.Format +
            "\nCategory: " + row.Category + "\n\nResource path:\n" + row.Path +
            "\n\nThe visual is only one part of a game entity. Collision, entity class data, sector registration and native serialization are validated by the subsequent creation/save pipeline.";
        _create.IsEnabled = File.Exists(row.Path);
    }
}
