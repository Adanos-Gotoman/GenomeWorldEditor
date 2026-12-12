using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public sealed class WorldProgressWindow : Window
{
    private readonly TextBlock _status;
    private readonly ProgressBar _bar;
    private readonly ListBox _list;

    public WorldProgressWindow(string title)
    {
        Title = title;
        Width = 760;
        Height = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(0x1e, 0x1e, 0x1e));
        var root = new Grid { Margin = new Thickness(10) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _status = new TextBlock { Foreground = Brushes.Gainsboro, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false };
        _bar = new ProgressBar { Height = 18, Minimum = 0, Maximum = 100, IsIndeterminate = true, Margin = new Thickness(0, 0, 0, 8) };
        _list = new ListBox { Background = new SolidColorBrush(Color.FromRgb(0x1a, 0x1a, 0x1a)), Foreground = Brushes.Gainsboro, BorderBrush = new SolidColorBrush(Color.FromRgb(0x44, 0x44, 0x44)), Focusable = false };
        Cursor = System.Windows.Input.Cursors.Arrow;
        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(ListBoxItem.FocusableProperty, false));
        itemStyle.Setters.Add(new Setter(ListBoxItem.IsHitTestVisibleProperty, false));
        _list.ItemContainerStyle = itemStyle;

        Grid.SetRow(_status, 0);
        Grid.SetRow(_bar, 1);
        Grid.SetRow(_list, 2);
        root.Children.Add(_status);
        root.Children.Add(_bar);
        root.Children.Add(_list);
        Content = root;
    }

    public void SetStatus(string text) => _status.Text = text;
    public void SetProgress(double value, double max)
    {
        _bar.IsIndeterminate = false;
        _bar.Maximum = Math.Max(1, max);
        _bar.Value = Math.Max(0, Math.Min(_bar.Maximum, value));
    }
    public void AddLine(string text)
    {
        _list.Items.Add(text);
        _list.ScrollIntoView(text);
    }
}
