using System.IO;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal static class BrowserFolders
{
    // Browser roots are user choices. Resolver roots can include unrelated dependencies.
    internal static string? Library(string? data, string name)
    {
        if (string.IsNullOrWhiteSpace(data)) return null;
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(data));
        var dir = name.Equals(Path.GetFileName(root), StringComparison.OrdinalIgnoreCase)
            ? root : Path.Combine(root, name);
        return Directory.Exists(dir) && Contains(root, dir) ? dir : null;
    }

    internal static bool Contains(string root, string path)
    {
        string relative = Path.GetRelativePath(root, path);
        if (relative == ".") return true;
        if (Path.IsPathRooted(relative)) return false;
        string current = root;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar))
        {
            if (part == "..") return false;
            current = Path.Combine(current, part);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return false;
        }
        return true;
    }

    internal static EnumerationOptions Options(bool recursive = false) => new()
    {
        RecurseSubdirectories = recursive,
        IgnoreInaccessible = recursive,
        AttributesToSkip = FileAttributes.ReparsePoint
    };

    internal static IEnumerable<string> Children(string dir) =>
        Directory.EnumerateDirectories(dir, "*", Options())
            .OrderBy(path => Path.GetFileName(path).StartsWith('_') ? 0 : 1)
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase);
}
