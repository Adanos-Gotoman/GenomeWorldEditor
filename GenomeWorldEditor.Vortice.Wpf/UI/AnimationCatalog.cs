using System.IO;
using System.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal static class AnimationCatalog
{
    internal static (List<string> actors, Dictionary<string, List<string>> clips) ScanAnimLib(
        string? dir, CancellationToken token)
    {
        var actors = new List<string>();
        var clips = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (dir == null) return (actors, clips);

        foreach (var file in Directory.EnumerateFiles(dir, "*", BrowserFolders.Options(recursive: true)))
        {
            token.ThrowIfCancellationRequested();
            string extension = Path.GetExtension(file).ToLowerInvariant();
            if (extension == ".xact")
            {
                actors.Add(file);
                continue;
            }
            if (extension is not (".xmot" or "._xmot")) continue;
            string name = Path.GetFileName(file);
            int separator = name.IndexOf('_');
            if (separator <= 0) continue;
            string species = name[..separator];
            if (!clips.TryGetValue(species, out var list)) clips[species] = list = new List<string>();
            list.Add(file);
        }
        actors.Sort(StringComparer.OrdinalIgnoreCase);
        foreach (var list in clips.Values) list.Sort(StringComparer.OrdinalIgnoreCase);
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
