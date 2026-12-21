using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>Looks up one decompiled eCEntity and shows its parent and property sets.</summary>
internal sealed class EntityFindWindow : Window
{
    readonly EntityCatalog.Book _book;
    readonly TextBox _query;
    readonly ListBox _hits;
    readonly TextBox _card;

    public EntityFindWindow(EntityCatalog.Book book)
    {
        _book = book;
        Title = "Find entity";
        Width = 720;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _query = new TextBox { MinHeight = 26, Margin = new Thickness(0, 0, 8, 0), Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border, CaretBrush = UiTheme.Text };
        var find = new Button
        {
            Content = "Find",
            MinWidth = 84,
            MinHeight = 26,
            IsDefault = true,
            Background = UiTheme.Accent,
            Foreground = UiTheme.OnAccent,
            BorderBrush = UiTheme.Accent,
            FontWeight = FontWeights.SemiBold
        };
        find.Click += (_, _) => Search();
        var row = new Grid { Margin = new Thickness(12, 12, 12, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(find, 1);
        row.Children.Add(_query);
        row.Children.Add(find);

        _hits = new ListBox { Height = 160, Margin = new Thickness(12, 0, 12, 8), Background = UiTheme.Panel, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border };
        _hits.SelectionChanged += (_, _) => ShowHit();
        _card = new TextBox
        {
            Margin = new Thickness(12, 0, 12, 12),
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Background = UiTheme.Panel,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border,
            CaretBrush = UiTheme.Text
        };

        var root = new DockPanel();
        DockPanel.SetDock(row, Dock.Top);
        DockPanel.SetDock(_hits, Dock.Top);
        root.Children.Add(row);
        root.Children.Add(_hits);
        root.Children.Add(_card);
        Content = root;
    }

    void Search()
    {
        _hits.Items.Clear();
        _card.Text = "";
        var found = _book.Find(_query.Text, 40);
        if (found.Count == 0)
        {
            _card.Text = "No entity matches.";
            return;
        }
        foreach (EntityCatalog.Head head in found)
        {
            string parent = head.EntityParent ? head.ParentName : "sector " + head.Sector;
            _hits.Items.Add(new Hit(head, head.Name + "    parent " + parent));
        }
        _hits.SelectedIndex = 0;
    }

    void ShowHit()
    {
        if (_hits.SelectedItem is not Hit hit) return;
        _card.Text = hit.Head.Name + "\nGUID: " + hit.Head.Guid + "\n" + _book.Card(hit.Head.Guid);
    }

    sealed class Hit
    {
        public readonly EntityCatalog.Head Head;
        readonly string _label;
        public Hit(EntityCatalog.Head head, string label) { Head = head; _label = label; }
        public override string ToString() { return _label; }
    }
}
