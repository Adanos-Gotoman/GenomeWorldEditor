using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.Rendering;
using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    private readonly string _logFile = ResolveLogFilePath();

    private static string ResolveLogFilePath()
    {
        // prefer repo root (so user can push log to git), fallback to exe dir
        try
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(System.IO.Path.Combine(dir, "GenomeWorldEditor.Vortice.sln")) ||
                    Directory.Exists(System.IO.Path.Combine(dir, ".git")))
                    return System.IO.Path.Combine(dir, "gwe_runtime.log");
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
        }
        catch { }
        return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gwe_runtime.log");
    }

    private readonly object _logGate = new();
    private readonly List<string> _logPending = new();
    private bool _logFlushPosted;

    private void Log(string msg)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
        try { System.IO.File.AppendAllText(_logFile, line + Environment.NewLine); } catch { }
        var disp = Dispatcher;
        if (disp.HasShutdownStarted || disp.HasShutdownFinished) return;
        bool post;
        lock (_logGate)
        {
            _logPending.Insert(0, line);
            if (_logPending.Count > 500) _logPending.RemoveRange(500, _logPending.Count - 500);
            post = !_logFlushPosted;
            if (post) _logFlushPosted = true;
        }
        if (!post) return;
        // Apply on idle so the list is not mutated during layout or container generation.
        disp.BeginInvoke(DispatcherPriority.ContextIdle, new Action(FlushLogList));
    }

    private void FlushLogList()
    {
        if (Dispatcher.HasShutdownStarted || LogList == null)
        {
            lock (_logGate) _logFlushPosted = false;
            return;
        }
        string[] lines;
        lock (_logGate)
        {
            _logFlushPosted = false;
            lines = _logPending.ToArray();
        }
        LogList.ItemsSource = lines;
    }

    private void ShowTextWindow(string title, string text)
    {
        var box = new TextBox
        {
            Text = text, IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            TextWrapping = TextWrapping.NoWrap,
            Margin = new Thickness(8),
            Background = UiTheme.Panel,
            Foreground = UiTheme.Ink,
            BorderThickness = new Thickness(0)
        };
        FloatTab(new TabItem { Header = title, Tag = "tool", Content = box }, center: true, followMouse: false, width: 1000, height: 700);
    }
}
