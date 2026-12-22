using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal static class WorldEntityCache
{
    private sealed class Entry
    {
        public WorldFile File = null!;
        public long Stamp;
        public long Length;
        public long LastAccess;
    }

    private static readonly object Sync = new();

    private static readonly Dictionary<string, Entry> Files =
        new(StringComparer.OrdinalIgnoreCase);

    private const int MaxFiles = 32;

    private const long MaxBytes =
        128L * 1024 * 1024;

    private static long _access;

    internal static WorldFile Get(string path)
    {
        path = Path.GetFullPath(path);

        lock (Sync)
        {
            var info = new FileInfo(path);

            if (!info.Exists)
                throw new FileNotFoundException(
                    "World file not found", path);

            long stamp = info.LastWriteTimeUtc.Ticks;
            long length = info.Length;

            if (Files.TryGetValue(path, out var cached))
            {
                if (cached.Stamp == stamp &&
                    cached.Length == length)
                {
                    cached.LastAccess = ++_access;

                    return cached.File;
                }

                Files.Remove(path);
            }

            var file = WorldFile.Open(
                File.ReadAllBytes(path), path);

            info.Refresh();

            if (!info.Exists ||
                info.LastWriteTimeUtc.Ticks != stamp ||
                info.Length != length)
            {
                throw new IOException(
                    "World file changed while reading: " + path);
            }

            if (length <= MaxBytes)
            {
                Files[path] = new Entry
                {
                    File = file,
                    Stamp = stamp,
                    Length = length,
                    LastAccess = ++_access
                };

                Trim();
            }

            return file;
        }
    }

    private static void Trim()
    {
        while (Files.Count > MaxFiles ||
               Files.Values.Sum(e => e.Length) > MaxBytes)
        {
            var oldest = Files
                .OrderBy(x => x.Value.LastAccess)
                .First();

            Files.Remove(oldest.Key);
        }
    }

    internal static void Invalidate(string path)
    {
        path = Path.GetFullPath(path);

        lock (Sync)
        {
            Files.Remove(path);
        }
    }

    internal static void Clear()
    {
        lock (Sync)
        {
            Files.Clear();
        }
    }

    internal static int Count
    {
        get
        {
            lock (Sync)
                return Files.Count;
        }
    }
}