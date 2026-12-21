using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>Shows each sector file and the folder found by its exact name. Nothing is written until the user confirms.</summary>
internal sealed class SavePlaceWindow : Window
{
    public string[]? Chosen { get; private set; }

    readonly string _root;
    readonly List<Row> _rows = new();

    static SolidColorBrush Ink => UiTheme.Text;
    static SolidColorBrush Dim => UiTheme.Dim;
    static SolidColorBrush Back => UiTheme.Window;

    public SavePlaceWindow(string root, IReadOnlyList<string> sources, Dictionary<string, List<string>> index)
    {
        _root = root ?? "";
        Title = "Saving folder";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Back;
        Foreground = Ink;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 12;

        var files = new StackPanel();
        for (int i = 0; i < sources.Count; i++)
            files.Children.Add(BuildRow(sources[i], index));
        var scroll = new ScrollViewer
        {
            Content = files,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 240
        };
        var warning = new TextBlock
        {
            Text = "Do you want to overwrite existing files?",
            Foreground = UiTheme.Ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        };
        var save = new Button { Content = "Save", Width = 84, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = "Cancel", Width = 84, IsCancel = true };
        save.Click += Write_Click;
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        var grid = new Grid { Margin = new Thickness(12) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(scroll, 0);
        Grid.SetRow(warning, 1);
        Grid.SetRow(buttons, 2);
        grid.Children.Add(scroll);
        grid.Children.Add(warning);
        grid.Children.Add(buttons);
        Content = grid;
    }

    UIElement BuildRow(string source, Dictionary<string, List<string>> index)
    {
        var hits = SectorSaveService.Matches(index, source);
        int pick = SectorSaveService.Preferred(_root, source, hits);
        var row = new Row { Leaf = Path.GetFileName(source), Ambiguous = pick < 0 && hits.Count > 0 };
        if (pick >= 0) row.Dest = hits[pick];
        var name = new TextBlock
        {
            Text = row.Leaf,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = source,
            VerticalAlignment = VerticalAlignment.Center
        };
        var icon = new Image
        {
            Width = 32,
            Height = 32,
            Margin = new Thickness(0, 0, 8, 0),
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Source = BrowserThumbnails.MakeTypeThumb(BrowserThumbnails.ExtensionLabel(row.Leaf))
        };
        var path = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = Dim,
            Margin = new Thickness(0, 2, 0, 4),
            FontSize = 11
        };
        var set = new Button
        {
            Content = "Set folder",
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 88,
            Padding = new Thickness(8, 2, 8, 2)
        };
        row.Path = path;
        _rows.Add(row);
        set.Click += (_, _) => Browse(row);
        ShowPath(row);
        var head = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(icon, Dock.Left);
        head.Children.Add(icon);
        head.Children.Add(name);
        var line = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        line.Children.Add(head);
        line.Children.Add(path);
        line.Children.Add(set);
        return line;
    }

    void ShowPath(Row row)
    {
        if (row.Dest.Length > 0)
        {
            row.Path.Text = row.Dest;
            row.Path.Foreground = Dim;
            return;
        }
        row.Path.Text = row.Ambiguous ? "Several folders match. Set folder." : "Not found";
        row.Path.Foreground = UiTheme.Ink;
    }

    void Browse(Row row)
    {
        var dlg = new OpenFolderDialog { Title = "Set folder" };
        if (row.Dest.Length > 0)
        {
            string? dir = Path.GetDirectoryName(row.Dest);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
        }
        else if (Directory.Exists(_root)) dlg.InitialDirectory = _root;
        if (dlg.ShowDialog(this) != true) return;
        string folder = dlg.FolderName ?? "";
        if (!Directory.Exists(folder)) return;
        row.Dest = Path.Combine(folder, row.Leaf);
        row.Ambiguous = false;
        ShowPath(row);
    }

    void Write_Click(object sender, RoutedEventArgs e)
    {
        var chosen = new string[_rows.Count];
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].Dest.Length == 0)
            {
                MessageBox.Show(this, "Set a folder for " + _rows[i].Leaf + ".", "Saving folder", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            chosen[i] = _rows[i].Dest;
        }
        Chosen = chosen;
        DialogResult = true;
    }

    sealed class Row
    {
        public string Leaf = "";
        public string Dest = "";
        public bool Ambiguous;
        public TextBlock Path = null!;
    }
}
