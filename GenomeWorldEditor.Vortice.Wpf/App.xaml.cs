using System.Windows;

namespace GenomeWorldEditor.Dx11.Wpf;

public partial class App : Application
{
    public App()
    {
        UI.UiTheme.Install(this);
        InitializeComponent();
    }
}
