using System.Windows;
using System.Windows.Media;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>Flat chrome colors. The live brushes stay out of Application.Resources, which would seal them and make the light-theme switch throw.</summary>
internal static class UiTheme
{
    static Application? _app;

    public static bool Light { get; private set; }

    public static readonly SolidColorBrush Window = Make(0x1E, 0x1E, 0x1E);
    public static readonly SolidColorBrush Panel = Make(0x1A, 0x1A, 0x1A);
    public static readonly SolidColorBrush Button = Make(0x2D, 0x2D, 0x30);
    public static readonly SolidColorBrush ButtonHover = Make(0x2A, 0x2D, 0x2E);
    public static readonly SolidColorBrush Selected = Make(0x40, 0x35, 0x2A);
    public static readonly SolidColorBrush Menu = Make(0x1F, 0x1F, 0x1F);
    public static readonly SolidColorBrush Accent = Make(0xC5, 0x6A, 0x22);
    public static readonly SolidColorBrush Text = Make(0xE6, 0xE6, 0xE6);
    public static readonly SolidColorBrush Ink = Make(0xC5, 0x6A, 0x22);
    public static readonly SolidColorBrush Muted = Make(0x99, 0x99, 0x99);
    public static readonly SolidColorBrush Dim = Make(0xB5, 0xB5, 0xB5);
    public static readonly SolidColorBrush Border = Make(0x3F, 0x3F, 0x46);
    public static readonly SolidColorBrush BorderSoft = Make(0x44, 0x44, 0x44);
    public static readonly SolidColorBrush Split = Make(0x2F, 0x2F, 0x2F);
    public static readonly SolidColorBrush Disabled = Make(0x6A, 0x6A, 0x6A);
    public static readonly SolidColorBrush OnAccent = Make(0xFF, 0xFF, 0xFF);
    public static readonly SolidColorBrush Clip = Make(0x9A, 0xB4, 0xD0);

    public static void Install(Application app)
    {
        if (app == null) return;
        _app = app;
        Publish();
    }

    public static void SetLight(bool light)
    {
        Light = light;
        if (light)
        {
            Paint(Window, 0xF4, 0xF4, 0xF4);
            Paint(Panel, 0xFF, 0xFF, 0xFF);
            Paint(Button, 0xE8, 0xE8, 0xE8);
            Paint(ButtonHover, 0xDC, 0xDC, 0xDC);
            Paint(Selected, 0xFF, 0xE5, 0xCE);
            Paint(Menu, 0xF7, 0xF7, 0xF7);
            Paint(Text, 0x00, 0x00, 0x00);
            Paint(Ink, 0x00, 0x00, 0x00);
            Paint(Muted, 0x00, 0x00, 0x00);
            Paint(Dim, 0x00, 0x00, 0x00);
            Paint(Border, 0xC8, 0xC8, 0xC8);
            Paint(BorderSoft, 0xD0, 0xD0, 0xD0);
            Paint(Split, 0xD8, 0xD8, 0xD8);
            Paint(Disabled, 0x9A, 0x9A, 0x9A);
            Paint(Clip, 0x00, 0x00, 0x00);
        }
        else
        {
            Paint(Window, 0x1E, 0x1E, 0x1E);
            Paint(Panel, 0x1A, 0x1A, 0x1A);
            Paint(Button, 0x2D, 0x2D, 0x30);
            Paint(ButtonHover, 0x2A, 0x2D, 0x2E);
            Paint(Selected, 0x40, 0x35, 0x2A);
            Paint(Menu, 0x1F, 0x1F, 0x1F);
            Paint(Text, 0xE6, 0xE6, 0xE6);
            Paint(Ink, 0xC5, 0x6A, 0x22);
            Paint(Muted, 0x99, 0x99, 0x99);
            Paint(Dim, 0xB5, 0xB5, 0xB5);
            Paint(Border, 0x3F, 0x3F, 0x46);
            Paint(BorderSoft, 0x44, 0x44, 0x44);
            Paint(Split, 0x2F, 0x2F, 0x2F);
            Paint(Disabled, 0x6A, 0x6A, 0x6A);
            Paint(Clip, 0x9A, 0xB4, 0xD0);
        }
        Paint(Accent, 0xC5, 0x6A, 0x22);
        Paint(OnAccent, 0xFF, 0xFF, 0xFF);
        Publish();
    }

    static void Publish()
    {
        if (_app == null) return;
        Put("ChromeWindow", Window);
        Put("ChromePanel", Panel);
        Put("ChromeButton", Button);
        Put("ChromeButtonHover", ButtonHover);
        Put("ChromeSelected", Selected);
        Put("ChromeMenu", Menu);
        Put("ChromeAccent", Accent);
        Put("ChromeText", Text);
        Put("ChromeInk", Ink);
        Put("ChromeMuted", Muted);
        Put("ChromeDim", Dim);
        Put("ChromeBorder", Border);
        Put("ChromeBorderSoft", BorderSoft);
        Put("ChromeSplit", Split);
        Put("ChromeDisabled", Disabled);
        Put("ChromeOnAccent", OnAccent);
        Put("ChromeClip", Clip);
        Put("ChromeFolder", Light ? Make(0x99, 0x48, 0x0B) : Accent);
    }

    // The dictionary seals the instance it stores. A copy leaves the live brush mutable for Paint.
    static void Put(string key, SolidColorBrush brush)
    {
        if (_app == null) return;
        _app.Resources[key] = brush.Clone();
    }

    static SolidColorBrush Make(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));

    static void Paint(SolidColorBrush brush, byte r, byte g, byte b) => brush.Color = Color.FromRgb(r, g, b);
}
