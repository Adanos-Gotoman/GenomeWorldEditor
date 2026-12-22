using System;
using System.Collections.Generic;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Formats.Mesh;

public sealed record BlendMap(string Image, int Uv, Vector2 Scale, Vector2 Offset, Vector2 Velocity);
public sealed record BlendLayer(BlendMap Color, BlendMap? Detail, BlendMap? Normal = null);
public sealed record VertexBlend(BlendLayer First, BlendLayer Second);

// Resolve the shader's diffuse and normal inputs by token. The physical node
// order also includes detail, specular and other unrelated samplers.
internal static class VertexBlendGraph
{
    private sealed record Node(GPropertyObject Object, int Start);
    private readonly record struct Link(int Component, Guid Target);

    internal static VertexBlend? Read(GenomeReader g, GPropertyObject resource)
    {
        var strings = g.Table;
        if (resource.ClassName != "eCResourceShaderMaterial_PS") return null;
        g.ReadResourceTail();
        var shader = g.ReadObject();
        if (shader == null || shader.ClassName != "eCShaderDefault" ||
            shader.ClassVersion is not (1 or 2) || shader.End > resource.End) return null;

        var mode = shader.Get("BlendMode")?.Value;
        if (mode == null || mode.Length != 6 || BitConverter.ToInt32(mode, 2) != 0) return null;

        var nodes = new Dictionary<Guid, Node>();
        Link ReadLink()
        {
            int channel = g.ReadInt();
            g.Need(20);
            Guid id = new Guid(g.Data.AsSpan(g.Pos, 16));
            g.Skip(16);
            return new Link(channel, (g.ReadInt() & 255) == 0 ? Guid.Empty : id);
        }

        var diffuse = ReadLink();
        g.Skip(24 * 4); // opacity, emission, specular and specular power
        var normal = ReadLink();
        if (shader.ClassVersion == 2) g.Skip(24); // distortion
        if (g.ReadU16() != 1 || g.ReadU16() != 1) return null;
        g.Skip(36); // shader token (20) and editor rectangle (16)
        int count = g.ReadInt();
        if (count < 1 || count > 4096) return null;
        for (int i = 0; i < count; ++i)
        {
            var obj = g.ReadObject();
            if (obj == null || obj.End > shader.End || obj.End - g.Pos < 36) return null;
            int start = g.Pos;
            g.Seek((int)obj.End - 36);
            var id = new Guid(g.Data.AsSpan(g.Pos, 16));
            if (id != Guid.Empty && !nodes.TryAdd(id, new Node(obj, start))) return null;
            g.Seek((int)obj.End);
        }

        bool Open(Link link, string type, int size, out GPropertyObject obj)
        {
            obj = null!;
            if (!nodes.TryGetValue(link.Target, out var n) || n.Object.ClassName != type ||
                n.Object.End - n.Start != size) return false;
            obj = n.Object;
            g.Seek(n.Start);
            return true;
        }

        BlendMap? Sampler(Link link)
        {
            if (link.Component != 0 || !Open(link, "eCColorSrcSampler", 68, out var sampler)) return null;
            var path = sampler.Get("ImageFilePath");
            if (path == null || path.Value.Length < 2) return null;
            int valueOrLength = BitConverter.ToUInt16(path.Value);
            string image;
            if (strings != null)
            {
                if (path.Value.Length != 2 || valueOrLength >= strings.Count) return null;
                image = strings[valueOrLength];
            }
            else
            {
                if (path.Value.Length != valueOrLength + 2) return null;
                image = System.Text.Encoding.Latin1.GetString(path.Value, 2, valueOrLength);
            }
            if (string.IsNullOrWhiteSpace(image)) return null;
            var uv = ReadLink();
            if (Open(uv, "eCTexCoordSrcBumpOffset", 88, out _))
            {
                // Keep the base UV chain. The first proxy is height, not a color layer.
                g.Skip(24);
                uv = ReadLink();
            }
            Vector2 scale = Vector2.One;
            Vector2 offset = Vector2.Zero, velocity = Vector2.Zero;
            if (Open(uv, "eCTexCoordSrcScroller", 64, out var scroll))
            {
                var origin = scroll.Get("ScrollOffset")?.Value;
                var dir = scroll.Get("Direction")?.Value;
                var rate = scroll.Get("Rate")?.Value;
                if (origin?.Length != 8 || dir?.Length != 8 || rate?.Length != 4) return null;
                offset = new Vector2(BitConverter.ToSingle(origin, 0), BitConverter.ToSingle(origin, 4));
                velocity = new Vector2(BitConverter.ToSingle(dir, 0), BitConverter.ToSingle(dir, 4)) * BitConverter.ToSingle(rate, 0);
                if (!float.IsFinite(offset.LengthSquared()) || !float.IsFinite(velocity.LengthSquared())) return null;
                uv = ReadLink();
                if (uv.Target != Guid.Empty) return null;
            }
            else if (uv.Target != Guid.Empty)
            {
                if (!Open(uv, "eCTexCoordSrcScale", 64, out var transform)) return null;
                var value = transform.Get("Scale")?.Value;
                if (value == null || value.Length != 8) return null;
                scale = new Vector2(BitConverter.ToSingle(value, 0), BitConverter.ToSingle(value, 4));
                if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y)) return null;
                uv = ReadLink();
                if (uv.Target != Guid.Empty) return null;
            }
            return uv.Component is >= 0 and < 8 ? new BlendMap(image, uv.Component, scale, offset, velocity) : null;
        }

        BlendLayer? Layer(Link link)
        {
            if (link.Component != 0) return null;
            if (!Open(link, "eCColorSrcCombiner", 88, out var combiner))
                return Sampler(link) is { } direct ? new BlendLayer(direct, null) : null;
            var op = combiner.Get("CombinerType")?.Value;
            if (op == null || op.Length != 6 || BitConverter.ToInt32(op, 2) != 2) return null;
            var a = ReadLink();
            var b = ReadLink();
            var color = Sampler(a);
            var detail = Sampler(b);
            return color != null && detail != null ? new BlendLayer(color, detail) : null;
        }

        if (diffuse.Component != 0) return null;
        if (!Open(diffuse, "eCColorSrcBlend", 112, out _))
        {
            // A plain tile bordering a transition needs the same UV transform and detail.
            var tile = Layer(diffuse);
            if (tile == null || (tile.Color.Scale == Vector2.One && (tile.Detail == null || tile.Detail.Scale == Vector2.One))) return null;
            tile = tile with { Normal = Sampler(normal) };
            return new VertexBlend(tile, tile);
        }

        var first = ReadLink();
        var second = ReadLink();
        var mask = ReadLink();
        if (mask.Component != 5 || !Open(mask, "eCColorSrcVertexColor", 40, out _)) return null;
        var left = Layer(first);
        var right = Layer(second);
        if (left == null || right == null) return null;
        BlendMap? n1 = null, n2 = null;
        if (normal.Component == 0 && Open(normal, "eCColorSrcBlend", 112, out _))
        {
            var a = ReadLink();
            var b = ReadLink();
            if (ReadLink() == mask)
            {
                n1 = Sampler(a);
                n2 = Sampler(b);
            }
        }
        else n1 = n2 = Sampler(normal);
        return new VertexBlend(left with { Normal = n1 }, right with { Normal = n2 });
    }
}
