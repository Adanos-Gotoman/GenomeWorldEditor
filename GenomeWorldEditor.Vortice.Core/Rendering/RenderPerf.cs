using System.Diagnostics;
using System.Text;

namespace GenomeWorldEditor.Dx11.Rendering;

/// <summary>RENDER-01 timings. Writes the same runtime log the editor already uses.</summary>
internal static class RenderPerf
{
    private static readonly object Gate = new();
    private static string? path;

    public static void Write(string message)
    {
        try
        {
            string file = Resolve();
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] [PERF] " + message + Environment.NewLine;
            lock (Gate)
                File.AppendAllText(file, line, new UTF8Encoding(false));
        }
        catch { }
    }

    public static void Note(string name, Stopwatch clock)
    {
        if (clock.ElapsedMilliseconds < 1) return;
        Write(name + " ms=" + clock.ElapsedMilliseconds);
    }

    private static string Resolve()
    {
        if (path != null) return path;
        try
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "GenomeWorldEditor.Vortice.sln")) ||
                    Directory.Exists(Path.Combine(dir, ".git")))
                {
                    path = Path.Combine(dir, "gwe_runtime.log");
                    return path;
                }
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
        }
        catch { }
        path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gwe_runtime.log");
        return path;
    }
}
