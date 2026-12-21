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

internal static class BrowserFileSearch
{
    internal static System.Collections.Generic.List<(string name, string loc, string path, bool folder)> CollectDataFiles(string dir, bool animFolder)
    {
        var raw = new System.Collections.Generic.List<(string name, string loc, string path, int pfx, int extOrder)>();
        foreach (var x in System.IO.Directory.EnumerateFiles(dir))
        {
            string nm = System.IO.Path.GetFileName(x) ?? "";
            string ext = System.IO.Path.GetExtension(nm).ToLowerInvariant();
            int extOrder = 0;
            if (animFolder) extOrder = ext == ".xact" ? 0 : ext == ".xmot" ? 1 : 2;
            raw.Add((nm, ext, x, nm.StartsWith("_") ? 0 : 1, extOrder));
        }
        raw.Sort((a, b) =>
        {
            int c = a.pfx.CompareTo(b.pfx);
            if (c != 0) return c;
            c = a.extOrder.CompareTo(b.extOrder);
            if (c != 0) return c;
            return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        });
        int cap = animFolder ? 20000 : 8000;
        if (raw.Count > cap) raw.RemoveRange(cap, raw.Count - cap);
        var rows = new System.Collections.Generic.List<(string name, string loc, string path, bool folder)>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
            rows.Add((raw[i].name, raw[i].loc, raw[i].path, false));
        return rows;
    }

    internal static System.Collections.Generic.List<(string name, string loc, string path, bool folder)> CollectDataSearch(System.Collections.Generic.List<string> roots, string filter)
    {
        var rows = new System.Collections.Generic.List<(string name, string loc, string path, bool folder)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (!System.IO.Directory.Exists(root)) continue;
            foreach (var file in System.IO.Directory.EnumerateFiles(root, "*.*", System.IO.SearchOption.AllDirectories))
            {
                string name = System.IO.Path.GetFileName(file);
                if (name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!seen.Add(file)) continue;
                rows.Add((name, System.IO.Path.GetExtension(name), file, false));
                if (rows.Count > 3000) return rows;
            }
        }
        return rows;
    }
}
