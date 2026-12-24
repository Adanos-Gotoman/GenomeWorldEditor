using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World;

/// <summary>
/// Read-only bounded reader for the measured unwrapped NODE 0x1E family.
/// This is deliberately separate from WorldFile (GENOMFLE / 0x53) and has no writer.
/// Unknown bytes are retained on each entity and property set.
/// </summary>
public sealed class UnwrappedNodeFile
{
    public sealed class Property
    {
        public string Name { get; init; } = "";
        public string Type { get; init; } = "";
        public ushort Flags { get; init; }
        public byte[] RawData { get; init; } = Array.Empty<byte>();
    }

    public sealed class PropertySet
    {
        public string Name { get; init; } = "";
        public ushort Version { get; init; }
        public ushort BodyVersion { get; init; }
        public IReadOnlyList<Property> Properties { get; init; } = Array.Empty<Property>();
        public byte[] OpaqueTail { get; init; } = Array.Empty<byte>();
        public byte[] RawData { get; init; } = Array.Empty<byte>();
    }

    public sealed class Entity
    {
        public int Index { get; init; }
        public ushort SpatialVersion { get; init; }
        public ushort InnerVersion { get; init; }
        public byte[] Guid { get; init; } = new byte[16];
        public byte[] GuidTail { get; init; } = new byte[4];
        public byte[] Flags { get; init; } = new byte[8];
        public string Name { get; init; } = "";
        public float[] WorldMatrix { get; init; } = new float[16];
        public float[] LocalMatrix { get; init; } = new float[16];
        public float PreNameScalar { get; init; }
        public byte[] BoundsAndTrailer { get; init; } = Array.Empty<byte>();
        public int? ExtraValue { get; init; }
        public IReadOnlyList<PropertySet> PropertySets { get; init; } = Array.Empty<PropertySet>();
        public byte[] RawRecord { get; init; } = Array.Empty<byte>();
    }

    public int Version { get; }
    public string Source { get; }
    public byte[] OriginalBytes { get; }
    public IReadOnlyList<Entity> Entities { get; }
    public IReadOnlyList<(int Parent, int Child)> Links { get; }
    public int ConsumedBytes { get; }

    private UnwrappedNodeFile(int version, string source, byte[] original,
        List<Entity> entities, List<(int Parent, int Child)> links, int consumed)
    {
        Version = version;
        Source = source;
        OriginalBytes = original;
        Entities = entities;
        Links = links;
        ConsumedBytes = consumed;
    }

    public static UnwrappedNodeFile Read(byte[] data, string source = "<memory>")
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        var r = new Reader(data, source);
        int version = r.U16();
        if (version != 0x1E)
            throw r.Error($"unsupported unwrapped NODE version 0x{version:X}; this reader accepts only 0x1E");
        int count = r.I32();
        if (count < 0 || count > 1_000_000)
            throw r.Error($"invalid entity count {count}");
        if (r.U16() != 0)
            throw r.Error("unexpected 0x1E header marker");

        var entities = new List<Entity>(count);
        for (int i = 0; i < count; i++)
        {
            int start = r.Position;
            ushort spatial = r.U16();
            if (spatial != 0x22) throw r.Error($"entity[{i}] unsupported spatial version 0x{spatial:X}");
            byte spatialFlag = r.U8();
            if (spatialFlag != 0) throw r.Error($"entity[{i}] unexpected spatial flag {spatialFlag}");
            ushort inner = r.U16();
            if (inner != 0x2A && inner != 0x38)
                throw r.Error($"entity[{i}] unsupported inner version 0x{inner:X}");
            if (r.U16() != 1) throw r.Error($"entity[{i}] unexpected entity marker");

            byte[] guid = r.Bytes(16, $"entity[{i}] GUID");
            byte[] guidTail = r.Bytes(4, $"entity[{i}] GUID tail");
            byte[] flags = r.Bytes(8, $"entity[{i}] flags");
            if (r.U8() != 0) throw r.Error($"entity[{i}] unexpected post-flags byte");
            float preNameScalar = r.F32(); // semantics unknown; retain the measured value
            r.Skip(5, $"entity[{i}] pre-name padding");
            string name = r.LpString($"entity[{i}] name");
            var world = new float[16];
            var local = new float[16];
            for (int m = 0; m < 16; m++) world[m] = r.F32();
            for (int m = 0; m < 16; m++) local[m] = r.F32();
            byte[] boundsAndTrailer = r.Bytes(104 + 9, $"entity[{i}] bounds/trailer");
            int? extra = inner >= 0x38 ? r.I32() : null;
            int classCount = r.I32();
            if (classCount < 0 || classCount > 2000)
                throw r.Error($"entity[{i}] invalid property-set count {classCount}");

            var sets = new List<PropertySet>(classCount);
            for (int c = 0; c < classCount; c++)
                sets.Add(ReadPropertySet(r, i, c));

            int end = r.Position;
            entities.Add(new Entity
            {
                Index = i, SpatialVersion = spatial, InnerVersion = inner,
                Guid = guid, GuidTail = guidTail, Flags = flags, Name = name,
                WorldMatrix = world, LocalMatrix = local, PreNameScalar = preNameScalar,
                BoundsAndTrailer = boundsAndTrailer, ExtraValue = extra,
                PropertySets = sets, RawRecord = Slice(data, start, end - start)
            });

            if (i + 1 < count && r.U16() != 0)
                throw r.Error($"entity[{i}] missing zero inter-entity separator");
        }

        var links = new List<(int Parent, int Child)>();
        while (true)
        {
            int parent = r.I32();
            int child = r.I32();
            if (parent == -1 && child == -1) break;
            if (parent < 0 || child < 0 || parent >= count || child >= count)
                throw r.Error($"invalid link pair ({parent}, {child})");
            links.Add((parent, child));
            if (links.Count > 10_000_000) throw r.Error("link count exceeds safety limit");
        }
        if (r.Position != data.Length)
            throw r.Error($"trailing {data.Length - r.Position} bytes after link terminator");
        return new UnwrappedNodeFile(version, source, (byte[])data.Clone(), entities, links, r.Position);
    }

    private static PropertySet ReadPropertySet(Reader r, int entityIndex, int classIndex)
    {
        int start = r.Position;
        ushort version = r.U16();
        r.Skip(4, "property-set class id");
        string name = r.LpString("property-set name");
        r.Skip(6, "property-set marker");
        _ = r.LpString("property-set second name");
        r.Skip(5, "property-set header");
        ushort bodyVersion = r.U16();
        int bodySize = r.I32();
        if (bodySize < 0 || bodySize > r.Remaining)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] invalid body size {bodySize}");
        int bodyStart = r.Position;
        int bodyEnd = checked(bodyStart + bodySize);
        if (bodyVersion == 1)
            _ = r.LpStringWithin(bodyEnd, "property-set inner name");
        if (bodyVersion <= 0x51)
        {
            if (r.Position > bodyEnd - 20)
                throw r.Error($"entity[{entityIndex}] class[{classIndex}] body header exceeds class boundary");
            r.Skip(20, "property-set body prefix");
        }
        if (r.Position > bodyEnd - 6)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] body header exceeds class boundary");
        _ = r.U16(); // measured flags/version after the 20-byte prefix
        int propertyCount = r.I32();
        if (propertyCount < 0 || propertyCount > 4000)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] invalid property count {propertyCount}");
        var properties = new List<Property>(propertyCount);
        for (int p = 0; p < propertyCount; p++)
        {
            string propertyName = r.LpStringWithin(bodyEnd, "property name");
            string type = r.LpStringWithin(bodyEnd, "property type");
            if (r.Position > bodyEnd - 6)
                throw r.Error($"entity[{entityIndex}] class[{classIndex}] property[{p}] header exceeds class boundary");
            ushort flags = r.U16();
            int size = r.I32();
            if (size < 0 || size > bodyEnd - r.Position)
                throw r.Error($"entity[{entityIndex}] class[{classIndex}] property[{p}] exceeds class boundary");
            properties.Add(new Property
            {
                Name = propertyName, Type = type, Flags = flags,
                RawData = r.Bytes(size, "property payload")
            });
        }
        if (r.Position > bodyEnd)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] properties exceed class boundary");
        int opaqueStart = r.Position;
        r.Position = bodyEnd;
        byte[] opaqueTail = Slice(r.Data, opaqueStart, bodyEnd - opaqueStart);
        if (r.U32() != 0xDEADC0DE)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] missing DEADC0DE sentinel");
        int end = r.Position;
        return new PropertySet
        {
            Name = name, Version = version, BodyVersion = bodyVersion,
            Properties = properties,
            OpaqueTail = opaqueTail,
            RawData = Slice(r.Data, start, end - start)
        };
    }

    private static byte[] Slice(byte[] source, int offset, int count)
    {
        var result = new byte[count];
        Buffer.BlockCopy(source, offset, result, 0, count);
        return result;
    }

    private sealed class Reader
    {
        public readonly byte[] Data;
        private readonly string _source;
        public int Position;
        public int Remaining => Data.Length - Position;
        public Reader(byte[] data, string source) { Data = data; _source = source; }
        public InvalidDataException Error(string message) =>
            new($"{_source}: {message} at 0x{Position:X}");
        private void Need(int count, string field)
        {
            if (count < 0 || count > Remaining)
                throw Error($"truncated {field}; need {count}, have {Remaining}");
        }
        public byte U8() { Need(1, "U8"); return Data[Position++]; }
        public ushort U16()
        {
            Need(2, "U16");
            ushort v = (ushort)(Data[Position] | Data[Position + 1] << 8);
            Position += 2; return v;
        }
        public uint U32()
        {
            Need(4, "U32");
            uint v = (uint)Data[Position] |
                ((uint)Data[Position + 1] << 8) |
                ((uint)Data[Position + 2] << 16) |
                ((uint)Data[Position + 3] << 24);
            Position += 4; return v;
        }
        public int I32() => unchecked((int)U32());
        public float F32() => BitConverter.Int32BitsToSingle(I32());
        public void Skip(int count, string field) { Need(count, field); Position += count; }
        public byte[] Bytes(int count, string field)
        {
            Need(count, field);
            byte[] value = Slice(Data, Position, count);
            Position += count; return value;
        }
        public string LpString(string field)
        {
            int length = U16();
            if (length > 32767) throw Error($"{field} length exceeds limit ({length})");
            return Encoding.Latin1.GetString(Bytes(length, field));
        }
        public string LpStringWithin(int end, string field)
        {
            if (Position > end - 2) throw Error($"truncated {field} length within class boundary");
            int length = U16();
            if (length > 32767 || length > end - Position)
                throw Error($"{field} exceeds class boundary (length {length})");
            return Encoding.Latin1.GetString(Bytes(length, field));
        }
    }
}
