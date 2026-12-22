using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Rendering;
using Sub = GenomeWorldEditor.Dx11.Rendering.LoadedMeshData.Sub;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

// Display-only repair within one landscape cell. Keep authored geometry and masks intact.
internal static class TerrainBoundaries
{
    private readonly record struct Side(Sub Mesh, int A, int B);
    private readonly record struct Edge(Side First, Side Second, int Count);
    private readonly record struct Join(Sub Host, BlendLayer Donor, bool Half);
    private static bool Static(BlendMap? map) =>
        map == null || (map.Uv == 0 && map.Velocity == Vector2.Zero);
    private static bool Eligible(BlendLayer layer) =>
        Static(layer.Color) && Static(layer.Detail) && Static(layer.Normal);

    internal static void Apply(LoadedMeshData mesh, Dictionary<Sub, VertexBlend> graphs,
        Func<string?, byte[]?> load, Action<string> log)
    {
        var ids = new Dictionary<Vector3, int>();
        var edges = new Dictionary<(int, int), Edge>();
        // Include untextured triangles in incidence counts to reject non-manifold joins.
        foreach (var part in mesh.SubMeshes)
        {
            var indices = part.Indices;
            var keys = new int[part.Vertices.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                var p = part.Vertices[i].Position;
                if (!ids.TryGetValue(p, out int id)) ids.Add(p, id = ids.Count);
                keys[i] = id;
            }
            void Add(int a, int b)
            {
                int x = keys[a], y = keys[b];
                var key = x < y ? (x, y) : (y, x);
                var side = new Side(part, a, b);
                edges[key] = edges.TryGetValue(key, out var old)
                    ? new Edge(old.First, side, old.Count + 1) : new Edge(side, default, 1);
            }
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int a = (int)indices[t], b = (int)indices[t+1], c = (int)indices[t+2];
                if ((uint)a >= keys.Length || (uint)b >= keys.Length || (uint)c >= keys.Length ||
                    keys[a] == keys[b] || keys[b] == keys[c] || keys[a] == keys[c]) continue;
                Add(a, b);
                Add(b, c);
                Add(c, a);
            }
        }

        var contacts = new List<(Side Host, Side Source)>();
        var joins = new Dictionary<Join, List<(Side Side, Sub Neighbor)>>();
        var masks = new Dictionary<(Sub Mesh, int Index), float>();
        void Offer(Side side, Sub neighbor, BlendLayer donor, bool half)
        {
            var key = new Join(side.Mesh, donor, half);
            if (!joins.TryGetValue(key, out var list)) joins.Add(key, list = new());
            list.Add((side, neighbor));
        }

        foreach (var edge in edges.Values)
        {
            if (edge.Count != 2) continue;
            var (left, a, b) = edge.First;
            var (right, d, c) = edge.Second;
            if (left == right || left.AlphaBlend || right.AlphaBlend ||
                !graphs.TryGetValue(left, out var x) || !graphs.TryGetValue(right, out var y) ||
                left.TerrainBlend is not { } l || right.TerrainBlend is not { } r ||
                !Eligible(x.First) || !Eligible(x.Second) || !Eligible(y.First) || !Eligible(y.Second)) continue;
            bool Same(int i, int j) =>
                left.Vertices[i].Position == right.Vertices[j].Position &&
                left.Vertices[i].TextureCoordinate == right.Vertices[j].TextureCoordinate &&
                Vector3.Dot(l.Samples[i].Normal, r.Samples[j].Normal) >= .9f;
            if (!Same(a, c) || !Same(b, d)) continue;

            bool singleX = x.First == x.Second, singleY = y.First == y.Second;
            if (singleX && singleY)
            {
                if (x.First.Color.Image != y.First.Color.Image)
                {
                    contacts.Add((edge.First, edge.Second));
                    Offer(edge.First, right, y.First, true);
                    Offer(edge.Second, left, x.First, true);
                }
                continue;
            }

            if (singleX != singleY)
            {
                var plain = singleX ? edge.First : edge.Second;
                var mixed = singleX ? edge.Second : edge.First;
                var image = graphs[plain.Mesh].First.Color.Image;
                var pair = graphs[mixed.Mesh];
                if (pair.First.Color.Image != image && pair.Second.Color.Image != image)
                    contacts.Add((mixed, plain));
                else
                {
                    // Both ends use the opposite tile despite sharing a layer.
                    float opposite = pair.First.Color.Image == image ? 1f : 0f;
                    var values = mixed.Mesh.TerrainBlend!.Samples;
                    if (values[mixed.A].Weight == opposite && values[mixed.B].Weight == opposite)
                        contacts.Add((plain, mixed));
                }
            }

            // A plain tile has a spare sampler. Fade into the other scale only
            // where the transition actually ends on this same diffuse image.
            void Scale(Side host, BlendLayer tile, Side other, VertexBlend pair)
            {
                var samples = other.Mesh.TerrainBlend!.Samples;
                float u = samples[other.A].Weight, v = samples[other.B].Weight;
                var layer = u == 0 && v == 0 ? pair.First : u == 1 && v == 1 ? pair.Second : null;
                if (layer != null && layer.Color.Image == tile.Color.Image &&
                    layer.Color.Scale != tile.Color.Scale) Offer(host, other.Mesh, layer, false);
            }
            if (singleX) Scale(edge.First, x.First, edge.Second, y);
            if (singleY) Scale(edge.Second, y.First, edge.First, x);

            // Snap only small residuals at a unique common endpoint.
            if (x == y || (x.First == y.Second && x.Second == y.First)) continue;
            void Match(int i, int j)
            {
                float u = l.Samples[i].Weight, v = r.Samples[j].Weight;
                float p = MathF.Round(u), q = MathF.Round(v);
                if ((!singleX && !singleY && MathF.Abs(u-p) == MathF.Abs(v-q)) ||
                    MathF.Abs(u-p) > .25f || MathF.Abs(v-q) > .25f ||
                    (p == 0 ? x.First : x.Second) != (q == 0 ? y.First : y.Second)) return;
                if (!singleX && u != p) masks[(left, i)] = p;
                if (!singleY && v != q) masks[(right, j)] = q;
            }
            Match(a, c);
            Match(b, d);
        }

        // Two samplers per draw. Prefer the most shared edges, skip ties.
        var best = new Dictionary<Sub, Join>();
        foreach (var group in joins.Keys.GroupBy(k => k.Host))
        {
            var top = group.OrderByDescending(k => joins[k].Count).Take(2).ToArray();
            if (top.Length == 1 || joins[top[0]].Count > joins[top[1]].Count)
                best.Add(group.Key, top[0]);
        }
        var pending = new Dictionary<Sub, TerrainBlendData>();
        int paired = 0, scaled = 0;
        foreach (var join in best.Values)
        {
            var host = join.Host;
            var tile = graphs[host].First;
            var sides = joins[join].Where(item => !join.Half ||
                (best.TryGetValue(item.Neighbor, out var back) && back.Half && back.Donor == tile)).ToArray();
            if (sides.Length == 0) continue;
            var preview = TerrainBinding.Create(host, new VertexBlend(tile, join.Donor), load);
            if (preview == null)
            {
                log("Terrain joins skipped: missing layer for " + host.MaterialName);
                return;
            }
            foreach (ref var sample in preview.Samples.AsSpan()) sample.Weight = 0;
            if (join.Half) paired += sides.Length;
            else scaled += sides.Length;
            foreach (var (side, _) in sides)
                preview.Samples[side.A].Weight = preview.Samples[side.B].Weight = join.Half ? .5f : 1f;
            pending.Add(host, preview);
        }
        foreach (var (host, preview) in pending) host.TerrainBlend = preview;
        foreach (var (key, weight) in masks) key.Mesh.TerrainBlend!.Samples[key.Index].Weight = weight;
        var active = new Dictionary<Sub, VertexBlend>(graphs);
        foreach (var host in pending.Keys)
            active[host] = new VertexBlend(graphs[host].First, best[host].Donor);

        var extra = new Dictionary<Sub, Dictionary<int, Dictionary<BlendLayer, float>>>();
        foreach (var (host, source) in contacts)
        {
            var h = host.Mesh;
            var donor = source.Mesh;
            if (graphs[h].First == graphs[h].Second && graphs[donor].First == graphs[donor].Second)
            {
                if (pending.ContainsKey(h) && best[h].Donor == graphs[donor].First) continue;
                // Keep an existing paired transition on the donor side.
                if (pending.ContainsKey(h) && !pending.ContainsKey(donor))
                {
                    Transfer(source, host);
                    continue;
                }
            }
            Transfer(host, source);
        }

        void Transfer(Side host, Side donor)
        {
            var pair = active[donor.Mesh];
            var samples = donor.Mesh.TerrainBlend!.Samples;
            if (!extra.TryGetValue(host.Mesh, out var vertices))
                extra.Add(host.Mesh, vertices = new());
            void Copy(int i, int j)
            {
                if (!vertices.TryGetValue(i, out var weights)) vertices.Add(i, weights = new());
                float w = samples[j].Weight;
                if (w < 1) weights[pair.First] = weights.GetValueOrDefault(pair.First) + 1 - w;
                if (w > 0) weights[pair.Second] = weights.GetValueOrDefault(pair.Second) + w;
            }
            Copy(host.A, donor.B);
            Copy(host.B, donor.A);
        }

        int parts = 0, matched = 0, skipped = 0;
        foreach (var (host, vertices) in extra)
        {
            // Reserve two maps for the most frequent neighbors. Never apply
            // just one component of an unrepresentable junction.
            var layers = vertices.Values.SelectMany(v => v.Keys).GroupBy(k => k)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Color.Image, StringComparer.Ordinal)
                .Take(2).Select(g => g.Key).ToArray();
            if (layers.Length == 0) continue;
            var a = layers[0];
            var b = layers[^1];
            var maps = TerrainBinding.Create(host, new VertexBlend(a, b), load);
            if (maps == null) { skipped += vertices.Count; continue; }
            var buffer = new TerrainContactSample[maps.Samples.Length];
            int count = 0;
            for (int i = 0; i < buffer.Length; i++)
            {
                // All three vertices need valid UVs, even at zero contribution.
                var sample = maps.Samples[i];
                buffer[i].ColorsUv = sample.ColorsUv;
                buffer[i].DetailsUv = sample.DetailsUv;
                buffer[i].NormalsUv = sample.NormalsUv;
                if (!vertices.TryGetValue(i, out var weights)) continue;
                if (weights.Keys.Any(k => k != a && k != b)) { skipped++; continue; }
                float u = weights.GetValueOrDefault(a);
                float v = a == b ? 0 : weights.GetValueOrDefault(b);
                buffer[i].Weights = new Vector2(u, v) / (u + v);
                count++;
            }
            if (count == 0) continue;
            // Preserve narrow strips with every corner on a material boundary.
            // Cap shared vertices once, independently of triangle order.
            var indices = host.Indices;
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                uint x = indices[t], y = indices[t + 1], z = indices[t + 2];
                if (x >= buffer.Length || y >= buffer.Length || z >= buffer.Length ||
                    buffer[x].Weights == Vector2.Zero || buffer[y].Weights == Vector2.Zero ||
                    buffer[z].Weights == Vector2.Zero) continue;
                Cap(x);
                Cap(y);
                Cap(z);
            }
            void Cap(uint i)
            {
                var w = buffer[i].Weights;
                if (w.X + w.Y > .9f) buffer[i].Weights = w * .75f;
            }
            var original = host.TerrainBlend!;
            host.TerrainBlend = original with
            {
                Contact = new TerrainContact(buffer, maps.First, maps.Second, maps.FirstDetail,
                    maps.SecondDetail, maps.FirstNormal, maps.SecondNormal)
            };
            parts++;
            matched += count;
        }
        log($"Terrain contacts: parts={parts}, vertices={matched}, skipped={skipped}");
        log($"Terrain joins: paired={paired / 2}, rescaled={scaled}, masks={masks.Count}");
    }
}
