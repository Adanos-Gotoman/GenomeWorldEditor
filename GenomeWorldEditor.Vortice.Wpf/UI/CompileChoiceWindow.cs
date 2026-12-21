using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>Picks the compiled-project folder and which compiler writes it. It does not load the world.</summary>
public sealed class CompileChoiceWindow : Window
{
    readonly RadioButton _grid;
    readonly RadioButton _pack;
    readonly TextBox _folder;
    bool _packDoors;
    string _dest = "";

    public bool PackDoors => _packDoors;
    public string DestDir => _dest;

    public CompileChoiceWindow()
    {
        Title = "Build World";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;

        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock
        {
            Text = "Build World writes a new compiled project into the folder you choose. The open partial decompile is not changed, and nothing is copied into the game. Put that folder inside a Data directory, for example D:\\Data\\Projects_compiled, so the game path is /Data/Projects_compiled/.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = UiTheme.Text,
            Margin = new Thickness(0, 0, 0, 12)
        });
        root.Children.Add(new TextBlock
        {
            Text = "Compiled project folder",
            Foreground = UiTheme.Text,
            Margin = new Thickness(0, 0, 0, 4)
        });
        _folder = new TextBox { MinHeight = 24, Margin = new Thickness(0, 0, 0, 6), Background = UiTheme.Panel, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border };
        var choose = new Button
        {
            Content = "Choose folder",
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 120,
            Margin = new Thickness(0, 0, 0, 12),
            Background = UiTheme.Button,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border
        };
        choose.Click += (_, _) =>
        {
            var dlg = new OpenFolderDialog { Title = "Compiled project folder" };
            if (dlg.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
                _folder.Text = dlg.FolderName;
        };
        root.Children.Add(_folder);
        root.Children.Add(choose);

        _grid = new RadioButton
        {
            Content = "Cut statics into 300 m sectors",
            IsChecked = true,
            GroupName = "compile",
            Foreground = UiTheme.Text,
            Margin = new Thickness(0, 0, 0, 6)
        };
        _pack = new RadioButton
        {
            Content = "Pack into existing sector doors",
            GroupName = "compile",
            Foreground = UiTheme.Text,
            Margin = new Thickness(0, 0, 0, 8)
        };
        root.Children.Add(_grid);
        root.Children.Add(_pack);
        root.Children.Add(new TextBlock
        {
            Text = "300 m writes the static meshes of one cell into one node file, and the dynamic entities of that cell into one file. Existing doors write a mesh into the sector whose door contains it. Story travelers (Milten, Diego, Gorn, Lester, Xardas, Rhobar, Zuben, Nefarius, Saturas, Myxir, Riordian, Vatras, Cronos) are compiled into a new SysDyn file. A sector that already has a dynamic file does not get a second one. Anything outside every door goes to a new 300 m sector.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = UiTheme.Muted,
            Margin = new Thickness(0, 0, 0, 14)
        });

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var compile = new Button
        {
            Content = "Compile",
            Width = 100,
            Margin = new Thickness(0, 0, 8, 0),
            IsDefault = true,
            Background = UiTheme.Accent,
            Foreground = UiTheme.OnAccent,
            BorderBrush = UiTheme.Accent,
            Padding = new Thickness(8, 4, 8, 4)
        };
        compile.Click += (_, _) =>
        {
            string folder = (_folder.Text ?? "").Trim();
            if (folder.Length == 0)
            {
                MessageBox.Show(this, "Choose a folder for the compiled project.", "Build World");
                return;
            }
            _packDoors = _pack.IsChecked == true;
            _dest = folder;
            DialogResult = true;
        };
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 100,
            IsCancel = true,
            Background = UiTheme.Button,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border,
            Padding = new Thickness(8, 4, 8, 4)
        };
        row.Children.Add(compile);
        row.Children.Add(cancel);
        root.Children.Add(row);
        Content = root;
    }
}
