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

internal static class AnimationCatalog
{
    internal static string? FindCompiledAnimationDir(IEnumerable<string> roots)
    {
        foreach (var root in roots)
        {
            if (string.IsNullOrEmpty(root)) continue;
            string direct = System.IO.Path.Combine(root, "_compiledAnimation");
            if (Directory.Exists(direct)) return direct;
            if (root.EndsWith("_compiledAnimation", StringComparison.OrdinalIgnoreCase) && Directory.Exists(root))
                return root;
        }
        const string fallback = @"D:\Data\Data\_compiledAnimation";
        return Directory.Exists(fallback) ? fallback : null;
    }

    internal static (List<string> actors, Dictionary<string, List<string>> clips) ScanAnimLib(string? dir)
    {
        var actors = new List<string>();
        var clips = new Dictionary<string, List<string>>(System.StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return (actors, clips);
        try
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*.xact", SearchOption.TopDirectoryOnly))
                actors.Add(f);
            actors.Sort(System.StringComparer.OrdinalIgnoreCase);
            foreach (var pattern in new[] { "*.xmot", "*._xmot" })
            {
                foreach (var f in Directory.EnumerateFiles(dir, pattern, SearchOption.TopDirectoryOnly))
                {
                    string fn = System.IO.Path.GetFileName(f);
                    int us = fn.IndexOf('_');
                    if (us <= 0) continue;
                    string species = fn.Substring(0, us);
                    if (!clips.TryGetValue(species, out var list))
                    {
                        list = new List<string>();
                        clips[species] = list;
                    }
                    list.Add(f);
                }
            }
            foreach (var list in clips.Values)
                list.Sort(System.StringComparer.OrdinalIgnoreCase);
        }
        catch { }
        return (actors, clips);
    }

    internal static string ActorSpecies(string path)
    {
        string n = System.IO.Path.GetFileNameWithoutExtension(path);
        if (n.StartsWith("G3_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(3);
        else if (n.StartsWith("GFG_", StringComparison.OrdinalIgnoreCase)) n = n.Substring(4);
        int body = n.IndexOf("_Body", StringComparison.OrdinalIgnoreCase);
        int head = n.IndexOf("_Head", StringComparison.OrdinalIgnoreCase);
        int cut = -1;
        if (body >= 0 && head >= 0) cut = Math.Min(body, head);
        else if (body >= 0) cut = body;
        else if (head >= 0) cut = head;
        if (cut > 0) n = n.Substring(0, cut);
        if (n.StartsWith("Head_", StringComparison.OrdinalIgnoreCase))
        {
            n = n.Substring(5);
            int us = n.IndexOf('_');
            if (us > 0) n = n.Substring(0, us);
            return n;
        }
        int us2 = n.IndexOf('_');
        if (us2 > 0) n = n.Substring(0, us2);
        return n;
    }
}
