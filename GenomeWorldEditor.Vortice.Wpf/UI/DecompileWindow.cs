using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GenomeWorldEditor.Dx11.Formats.World;
using Microsoft.Win32;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>One window: pick the project and the folder, watch the bar, then open the raw world or close.</summary>
internal sealed class DecompileWindow : Window
{
    public Action<string> LogLine { get; set; } = _ => { };
    public string ProjectToOpen { get; private set; } = "";

    readonly TextBlock _projectPath;
    readonly TextBlock _folderPath;
    readonly Button _chooseProject;
    readonly Button _chooseFolder;
    readonly Button _go;
    readonly CheckBox _full;
    readonly CheckBox _partial;
    readonly ProgressBar _bar;
    readonly TextBlock _status;
    readonly StackPanel _result;
    readonly TextBlock _headline;
    readonly TextBlock _detail;
    readonly TextBlock _question;
    readonly Button _yes;
    readonly Button _no;

    string _project = "";
    string _folder = "";
    string _writtenProject = "";
    bool _running;
    bool _closed;
    readonly CancellationTokenSource _cancel = new CancellationTokenSource();

    public DecompileWindow()
    {
        Title = "Decompile world";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _projectPath = PathLine();
        _folderPath = PathLine();
        _chooseProject = Choice("Choose project", ChooseProject);
        _chooseFolder = Choice("Choose folder", ChooseFolder);
        _go = new Button
        {
            Content = "Decompile",
            MinWidth = 120,
            MinHeight = 28,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 14, 0, 0),
            IsEnabled = false,
            Background = UiTheme.Accent,
            Foreground = UiTheme.OnAccent,
            BorderBrush = UiTheme.Accent,
            FontWeight = FontWeights.SemiBold
        };
        _go.Click += Go_Click;
        _full = ModeBox("Full decompile", true);
        _partial = ModeBox("Partial decompile", false);
        _full.Checked += (_, _) => Exclusive(_full, _partial);
        _full.Unchecked += (_, _) => KeepOne(_full, _partial);
        _partial.Checked += (_, _) => Exclusive(_partial, _full);
        _partial.Unchecked += (_, _) => KeepOne(_partial, _full);
        var modes = new StackPanel { Orientation = Orientation.Horizontal };
        modes.Children.Add(_full);
        modes.Children.Add(_partial);
        var hint = new TextBlock
        {
            Text = "Every entity keeps its parent and its property sets. A root's parent is the sector folder. A child points at the house, the hero, or the slot. Full puts every picture on one shelf. Partial keeps the sector files and lifts only _CStat shelves and the one large lrentdat. Creating an entity comes after this.",
            Foreground = UiTheme.Dim,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
            FontSize = 12
        };

        _bar = new ProgressBar
        {
            Height = 18,
            Minimum = 0,
            Maximum = 1,
            Value = 0,
            Margin = new Thickness(0, 16, 0, 0),
            Foreground = UiTheme.Accent,
            Background = UiTheme.Button
        };
        _status = new TextBlock
        {
            Foreground = UiTheme.Dim,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
            MinHeight = 36,
            FontSize = 12
        };

        _headline = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = UiTheme.Ink };
        _detail = new TextBlock { Foreground = UiTheme.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), FontSize = 12 };
        _question = new TextBlock { Text = "Do you want to open it?", Margin = new Thickness(0, 12, 0, 0) };
        _yes = new Button { Content = "Yes", Width = 84, MinHeight = 28, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        _no = new Button { Content = "No", Width = 84, MinHeight = 28, IsCancel = true };
        _yes.Click += Yes_Click;
        _no.Click += (_, _) => Close();
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };
        buttons.Children.Add(_yes);
        buttons.Children.Add(_no);
        _result = new StackPanel { Margin = new Thickness(0, 16, 0, 0), Visibility = Visibility.Collapsed };
        _result.Children.Add(_headline);
        _result.Children.Add(_detail);
        _result.Children.Add(_question);
        _result.Children.Add(buttons);

        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(_chooseProject);
        root.Children.Add(_projectPath);
        root.Children.Add(_chooseFolder);
        root.Children.Add(_folderPath);
        root.Children.Add(modes);
        root.Children.Add(hint);
        root.Children.Add(_go);
        root.Children.Add(_bar);
        root.Children.Add(_status);
        root.Children.Add(_result);
        Content = root;

        string guess = @"D:\Data\Data\Projects_compiled\Projects.prj";
        if (File.Exists(guess)) SetProject(guess);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closed = true;
        try { _cancel.Cancel(); } catch { }
        base.OnClosing(e);
    }

    bool _modeLock;

    void Exclusive(CheckBox on, CheckBox other)
    {
        if (_modeLock || on.IsChecked != true) return;
        _modeLock = true;
        other.IsChecked = false;
        _modeLock = false;
    }

    void KeepOne(CheckBox changed, CheckBox other)
    {
        if (_modeLock || changed.IsChecked == true || other.IsChecked == true) return;
        _modeLock = true;
        changed.IsChecked = true;
        _modeLock = false;
    }

    static CheckBox ModeBox(string caption, bool on)
    {
        return new CheckBox
        {
            Content = caption,
            IsChecked = on,
            Foreground = UiTheme.Text,
            Margin = new Thickness(0, 12, 18, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    static Button Choice(string caption, RoutedEventHandler click)
    {
        var button = new Button
        {
            Content = caption,
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 128,
            MinHeight = 28,
            Margin = new Thickness(0, 10, 0, 0),
            Padding = new Thickness(10, 2, 10, 2)
        };
        button.Click += click;
        return button;
    }

    static TextBlock PathLine()
    {
        return new TextBlock
        {
            Text = "Not chosen",
            Foreground = UiTheme.Dim,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 4, 0, 0),
            FontSize = 12,
            MaxHeight = 36
        };
    }

    void ChooseProject(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Genome project (*.prj)|*.prj|All files (*.*)|*.*", Title = "Choose project" };
        if (File.Exists(_project)) dlg.FileName = _project;
        if (dlg.ShowDialog(this) != true) return;
        SetProject(dlg.FileName);
    }

    void ChooseFolder(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Folder for the decompiled world" };
        if (Directory.Exists(_folder)) dlg.InitialDirectory = _folder;
        if (dlg.ShowDialog(this) != true || string.IsNullOrWhiteSpace(dlg.FolderName)) return;
        SetFolder(dlg.FolderName);
    }

    void SetProject(string path)
    {
        _project = path ?? "";
        _projectPath.Text = _project.Length == 0 ? "Not chosen" : _project;
        _projectPath.ToolTip = _projectPath.Text;
        RefreshGo();
    }

    void SetFolder(string path)
    {
        _folder = path ?? "";
        _folderPath.Text = _folder.Length == 0 ? "Not chosen" : _folder;
        _folderPath.ToolTip = _folderPath.Text;
        RefreshGo();
    }

    void RefreshGo()
    {
        _go.IsEnabled = !_running && File.Exists(_project) && !string.IsNullOrWhiteSpace(_folder);
    }

    void Go_Click(object sender, RoutedEventArgs e)
    {
        if (_running || !File.Exists(_project) || string.IsNullOrWhiteSpace(_folder)) return;
        _running = true;
        _result.Visibility = Visibility.Collapsed;
        _chooseProject.IsEnabled = false;
        _chooseFolder.IsEnabled = false;
        _full.IsEnabled = false;
        _partial.IsEnabled = false;
        _go.IsEnabled = false;
        _bar.IsIndeterminate = true;
        _bar.Value = 0;
        _status.Text = "Listing files...";
        string prj = _project;
        string dest = _folder;
        bool partial = _partial.IsChecked == true;
        Note(partial
            ? "Partial decompile started. Sector files stay. _CStat shelves and the large lrentdat are lifted. Parents and property sets are recorded. The game Data is not changed."
            : "Decompile started. Parents and property sets are recorded. The game Data is not changed.");
        Task.Run(() => UncompiledProject.Write(prj, dest, Note, OnProgress, _cancel.Token, partial))
            .ContinueWith(Finish, TaskScheduler.FromCurrentSynchronizationContext());
    }

    void OnProgress(int done, int total, string name)
    {
        Ui(() =>
        {
            _bar.IsIndeterminate = false;
            _bar.Maximum = Math.Max(1, total);
            _bar.Value = done;
            string leaf = string.IsNullOrEmpty(name) ? "" : name;
            _status.Text = total <= 0 ? leaf : done + " / " + total + (leaf.Length == 0 ? "" : "   " + leaf);
        });
    }

    void Finish(Task<UncompiledProject.Result> task)
    {
        _running = false;
        if (_closed) return;
        if (task.IsCanceled || (task.IsFaulted && task.Exception != null && task.Exception.GetBaseException() is OperationCanceledException))
            return;
        if (task.IsFaulted)
        {
            string message = task.Exception.GetBaseException().Message;
            Note("Decompile error: " + message);
            ShowOutcome(false, "The world was not decompiled.", message, false);
            return;
        }
        UncompiledProject.Result result = task.Result;
        _writtenProject = result.ProjectPath ?? "";
        _bar.Value = _bar.Maximum;
        _status.Text = "Finished.";
        Note("Decompile done: " + result.Entities + " entities, " + result.Pictures + " with a picture.");
        string note = string.Equals(result.Mode, "partial", StringComparison.OrdinalIgnoreCase)
            ? "Sector files kept. Static cells and the large dynamic file are on the shelf."
            : "Pictures are on one shelf. The sector of each entity is kept on the entity.";
        string detail = result.Catalog + " entities, " + result.WithParent + " with a parent entity, " + result.Pictures + " with a picture, from " + result.Files + " files. Skipped " + result.Skipped + ". " + note;
        ShowOutcome(true, "The world was decompiled successfully.", detail, true);
    }

    void ShowOutcome(bool ok, string headline, string detail, bool canOpen)
    {
        _headline.Text = headline;
        _headline.Foreground = ok ? UiTheme.Ink : UiTheme.Text;
        _detail.Text = detail;
        _question.Visibility = canOpen ? Visibility.Visible : Visibility.Collapsed;
        _yes.Visibility = canOpen ? Visibility.Visible : Visibility.Collapsed;
        _yes.IsEnabled = canOpen;
        _result.Visibility = Visibility.Visible;
        _chooseProject.IsEnabled = true;
        _chooseFolder.IsEnabled = true;
        _full.IsEnabled = true;
        _partial.IsEnabled = true;
        RefreshGo();
    }

    void Yes_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_writtenProject)) return;
        ProjectToOpen = _writtenProject;
        Close();
    }

    void Note(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        try { LogLine?.Invoke(line); } catch { }
    }

    void Ui(Action work)
    {
        if (_closed || work == null) return;
        try
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_closed) return;
                try { work(); } catch { }
            }));
        }
        catch { }
    }

}
