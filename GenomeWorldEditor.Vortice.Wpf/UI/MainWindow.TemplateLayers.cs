using System.Windows;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private void TemplateLayers_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _resolver.Paks = _paks;
            _resolver.IndexRoots();
            var window = new TemplateLayerBrowserWindow(_resolver) { Owner = this };
            window.Show();
        }
        catch (System.Exception ex)
        {
            Log("Template Layers browser error: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Template Layers");
        }
    }
}
