using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

// One context per project or standalone scene. Only readers share these snapshots.
// Save and compile continue to own private mutable WorldFile instances.
internal sealed class ProjectContext
{
    internal ProjectChain? Chain { get; }
    internal ProjectContext(ProjectChain? chain = null) => Chain = chain;

    internal ILookup<string, string>? Files { get; private set; }

    internal void RegisterFiles(IEnumerable<string> paths) =>
        Files = paths.ToLookup(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase);

    internal sealed class Layer
    {
        internal readonly string SourcePath;
        internal readonly WorldFile File;
        internal readonly Dictionary<string, int> Index = new(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase);
        internal readonly int[] Parent;
        internal readonly int[] ChildCount;

        internal Layer(string path)
        {
            SourcePath = path;
            File = WorldFile.Open(System.IO.File.ReadAllBytes(path), path);
            Parent = new int[File.Ents.Count];
            ChildCount = new int[Parent.Length];
            Array.Fill(Parent, -1);
            for (int i = 0; i < Parent.Length; i++)
            {
                var e = File.Ents[i];
                string id = EntityCatalog.Hex(e.Guid);
                if (id.Length != 32 || id == "00000000000000000000000000000000") continue;
                if (!Index.TryAdd(id, i)) Index[id] = -1;
                Names.TryAdd(id, e.Name ?? "");
            }
            foreach (var link in File.Links)
            {
                if (link == null || link.Length < 2) continue;
                int p = link[0], c = link[1];
                if ((uint)p >= Parent.Length || (uint)c >= Parent.Length || p == c) continue;
                if (Parent[c] == -1) Parent[c] = p;
                else if (Parent[c] != p) Parent[c] = -2;
            }
            foreach (int p in Parent)
                if (p >= 0) ChildCount[p]++;
        }

        internal bool IsNpc(int at) =>
            File.Ents[at].Classes?.Contains("gCNPC_PS", StringComparer.OrdinalIgnoreCase) == true;

        internal int LogicalIndex(int picked)
        {
            int at = picked;
            for (int depth = 0; depth < Parent.Length && at >= 0; depth++)
            {
                if (IsNpc(at)) return at;
                at = Parent[at];
            }
            return picked;
        }
    }

    private const long SourceBudget = 128L * 1024 * 1024;
    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _layers = new(StringComparer.OrdinalIgnoreCase);
    private long _clock;

    private sealed record Entry((long Time, long Size) Version, Lazy<Layer> Value)
    {
        internal long Access;
    }

    private static (long Time, long Size) VersionOf(string path)
    {
        var info = new FileInfo(path);
        return (info.LastWriteTimeUtc.Ticks, info.Length);
    }

    internal Layer Get(string path)
    {
        path = Path.GetFullPath(path);
        var version = VersionOf(path);
        if (version.Size > SourceBudget) return new Layer(path);
        Entry entry;
        lock (_gate)
        {
            if (!_layers.TryGetValue(path, out var found) || found.Version != version)
            {
                found = new Entry(version, new Lazy<Layer>(() =>
                {
                    var layer = new Layer(path);
                    if (VersionOf(path) != version)
                        throw new IOException("Layer changed during read: " + path);
                    return layer;
                }));
                _layers[path] = found;
            }
            entry = found;
            entry.Access = ++_clock;
            while (_layers.Count > 32 || _layers.Values.Sum(x => x.Version.Size) > SourceBudget)
                _layers.Remove(_layers.MinBy(x => x.Value.Access).Key);
        }
        // Never hold the cache lock while parsing or waiting on another reader.
        try { return entry.Value.Value; }
        catch
        {
            lock (_gate)
                if (_layers.TryGetValue(path, out var current) && ReferenceEquals(entry, current))
                    _layers.Remove(path);
            throw;
        }
    }

    internal void Invalidate(string path)
    {
        string key = Path.GetFullPath(path);
        lock (_gate) _layers.Remove(key);
    }
}
