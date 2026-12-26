using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>Physical, presentation-only world folders. No sector or layer metadata is written.</summary>
    public static class WorldFolderGroups
    {
        public static IEnumerable<string> Enumerate(string world)
        {
            if (string.IsNullOrWhiteSpace(world) || !Directory.Exists(world)) yield break;
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };
            foreach (string directory in Directory.EnumerateDirectories(world, "*", options))
                yield return directory;
        }

        public static string Create(string world, string parent, string name)
        {
            if (string.IsNullOrWhiteSpace(world) || string.IsNullOrWhiteSpace(parent)
                || !Directory.Exists(world) || !Directory.Exists(parent))
                throw new DirectoryNotFoundException("The selected world folder is missing.");
            world = Path.TrimEndingDirectorySeparator(Path.GetFullPath(world));
            parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
            if (SectorStamp.IsLibrary(world) || SectorStamp.IsLibrary(parent))
                throw new InvalidOperationException("Game Data is not a working project.");

            // Reject escape via paths or Windows junctions, including junctions
            // above the world directory. A project folder is an actual directory.
            string relative = Path.GetRelativePath(world, parent);
            if (Path.IsPathRooted(relative) || relative == ".."
                || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("Choose a folder inside the active world.");
            for (DirectoryInfo current = new DirectoryInfo(parent); current != null; current = current.Parent)
            {
                if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Folders cannot be created through a symbolic link or junction.");
                if (string.Equals(current.FullName, world, StringComparison.OrdinalIgnoreCase)) continue;
                // Existing sector folders are not grouping destinations.
                if (Path.GetRelativePath(world, current.FullName) is string rel && rel != ".."
                    && !rel.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    && !Path.IsPathRooted(rel)
                    && File.Exists(Path.Combine(current.FullName, current.Name + ".secdat")))
                    throw new InvalidOperationException("A sector cannot contain a group folder.");
            }

            name = (name ?? "").Trim();
            if (name.Length == 0 || name == "." || name == ".." || name.EndsWith(".", StringComparison.Ordinal)
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || name.IndexOfAny(new[] { '/', '\\', ':', '<', '>', '"', '|', '?', '*' }) >= 0
                || name.Any(char.IsControl))
                throw new InvalidOperationException("Enter a valid folder name.");
            string device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (device is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"
                || (device.Length == 4 && (device.StartsWith("COM", StringComparison.Ordinal)
                    || device.StartsWith("LPT", StringComparison.Ordinal))
                    && "123456789¹²³".Contains(device[3])))
                throw new InvalidOperationException("That folder name is reserved by Windows.");

            string destination = Path.Combine(parent, name);
            if (Directory.Exists(destination) || File.Exists(destination))
                throw new InvalidOperationException("A file or folder with that name already exists.");
            Directory.CreateDirectory(destination);
            return destination;
        }
    }
}
