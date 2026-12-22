using System.Collections.Generic;
using System.Numerics;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal static class TerrainBinding
{
    internal static TerrainBlendData? Create(LoadedMeshData.Sub mesh, VertexBlend graph,
        Func<string?, byte[]?> load)
    {
        int count = mesh.Vertices.Length;
        var weights = mesh.BlendWeights;
        var channels = mesh.BlendUvs;
        if (weights == null || weights.Length != count || channels == null) return null;
        var a = graph.First;
        var b = graph.Second;
        bool Available(BlendMap map) => map.Uv == 0 || ((uint)map.Uv < (uint)channels.Length &&
            channels[map.Uv]?.Length == count * 2);
        if (!Available(a.Color) || !Available(b.Color)) return null;

        var first = load(a.Color.Image);
        var second = load(b.Color.Image);
        if (first is not { Length: > 0 } || second is not { Length: > 0 }) return null;
        byte[]? LoadOptional(BlendMap? map) => map != null && Available(map) ? load(map.Image) : null;
        var d1 = LoadOptional(a.Detail);
        var d2 = LoadOptional(b.Detail);
        var n1 = LoadOptional(a.Normal);
        var n2 = LoadOptional(b.Normal);
        Vector2 Uv(BlendMap? map, int i)
        {
            if (map == null) return Vector2.Zero;
            if (map.Uv == 0) return mesh.Vertices[i].TextureCoordinate * map.Scale + map.Offset;
            var channel = channels[map.Uv];
            return new Vector2(channel[2 * i], channel[2 * i + 1]) * map.Scale + map.Offset;
        }
        static Vector4 Pair(Vector2 x, Vector2 y) => new Vector4(x.X, x.Y, y.X, y.Y);

        var samples = new TerrainSample[count];
        for (int i = 0; i < count; ++i)
        {
            samples[i].ColorsUv = Pair(Uv(a.Color, i), Uv(b.Color, i));
            samples[i].DetailsUv = Pair(Uv(d1 != null ? a.Detail : null, i), Uv(d2 != null ? b.Detail : null, i));
            samples[i].NormalsUv = Pair(Uv(n1 != null ? a.Normal : null, i), Uv(n2 != null ? b.Normal : null, i));
            samples[i].Weight = weights[i] / 255f;
            var normal = mesh.Vertices[i].Normal;
            if (mesh.BlendNormals is { } source && source.Length == count * 3)
            {
                var authored = new Vector3(source[3 * i], source[3 * i + 1], source[3 * i + 2]);
                float length = authored.LengthSquared();
                if (float.IsFinite(length) && length > 1e-8f) normal = Vector3.Normalize(authored);
            }
            samples[i].Normal = normal;
        }
        if (a != b && mesh.BlendNormals != null) MatchSplitWeights(mesh, samples);
        return new TerrainBlendData(samples, first, second, d1, d2, n1, n2,
            Pair(a.Color.Velocity, b.Color.Velocity),
            Pair(a.Normal?.Velocity ?? Vector2.Zero, b.Normal?.Velocity ?? Vector2.Zero));
    }

    // Preview only. Do not write to BlendWeights or merge geometry/UV indices.
    private static void MatchSplitWeights(LoadedMeshData.Sub mesh, TerrainSample[] samples)
    {
        int count = samples.Length;
        var positions = new Dictionary<Vector3, int>(count);
        var canonical = new int[count];
        bool mismatch = false;
        for (int i = 0; i < count; ++i)
        {
            var p = mesh.Vertices[i].Position;
            if (!positions.TryGetValue(p, out int first))
                positions.Add(p, first = i);
            canonical[i] = first;
            mismatch |= samples[first].Weight != samples[i].Weight;
        }
        if (!mismatch) return;

        // Only pair two opposite half-edges. A shared point alone is insufficient.
        var edges = new Dictionary<(int, int), (int A, int B, int C, int D)>();
        void AddEdge(int a, int b)
        {
            int u = canonical[a], v = canonical[b];
            if (u == v) return;
            var key = u < v ? (u, v) : (v, u);
            if (!edges.TryGetValue(key, out var old))
                edges[key] = (a, b, -1, -1);
            else if (old.C == -1 && canonical[old.A] == v)
                edges[key] = (old.A, old.B, b, a);
            else
                edges[key] = (-1, -1, -2, -2); // non-manifold or inconsistent winding
        }

        var idx = mesh.Indices;
        for (int i = 0; i + 2 < idx.Length; i += 3)
        {
            if (idx[i] >= (uint)count || idx[i + 1] >= (uint)count || idx[i + 2] >= (uint)count) continue;
            int a = (int)idx[i], b = (int)idx[i + 1], c = (int)idx[i + 2];
            if (canonical[a] == canonical[b] || canonical[b] == canonical[c] || canonical[c] == canonical[a]) continue;
            AddEdge(a, b);
            AddEdge(b, c);
            AddEdge(c, a);
        }

        bool Compatible(int i, int j) =>
            i == j || (samples[i].ColorsUv == samples[j].ColorsUv &&
                       samples[i].DetailsUv == samples[j].DetailsUv &&
                       samples[i].NormalsUv == samples[j].NormalsUv &&
                       Vector3.Dot(samples[i].Normal, samples[j].Normal) >= 0.9999f);

        // A corner can have more than two copies. Average the original values once.
        var parent = new int[count];
        for (int i = 0; i < count; i++) parent[i] = i;
        int Root(int i)
        {
            while (i != parent[i])
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }
        foreach (var (a, b, c, d) in edges.Values)
        {
            if (c < 0 || (a == c && b == d) || !Compatible(a, c) || !Compatible(b, d)) continue;
            parent[Root(a)] = Root(c);
            parent[Root(b)] = Root(d);
        }

        var totals = new (float Sum, int Count)[count];
        for (int i = 0; i < count; i++)
        {
            int root = Root(i);
            totals[root].Sum += samples[i].Weight;
            totals[root].Count++;
        }
        for (int i = 0; i < count; i++)
        {
            var group = totals[parent[i]];
            if (group.Count > 1) samples[i].Weight = group.Sum / group.Count;
        }
    }
}
