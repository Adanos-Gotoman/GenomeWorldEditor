using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World;

/// <summary>
/// Read-only bounded reader for the separately measured unwrapped NODE 0x38/0x48 family.
/// This is intentionally not an extension of UnwrappedNodeFile (0x1E) or WorldFile (0x53).
/// Unknown entity, visual, bounds, property and nested-collision bytes are retained verbatim.
/// </summary>
public sealed class UnwrappedNode3848File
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
        public ushort Version { get; init; }
        public int ClassId { get; init; }
        public string Name { get; init; } = "";
        public string SecondName { get; init; } = "";
        public string InnerName { get; init; } = "";
        public ushort BodyVersion { get; init; }
        public IReadOnlyList<Property> Properties { get; init; } = Array.Empty<Property>();
        public byte[] BodyPrefix { get; init; } = Array.Empty<byte>();
        public byte[] OpaqueTail { get; init; } = Array.Empty<byte>();
        public byte[] RawData { get; init; } = Array.Empty<byte>();
    }

    public sealed class Entity
    {
        public int Index { get; init; }
        public ushort SpatialVersion { get; init; }
        public ushort InnerVersion { get; init; }
        public byte[] VisualData { get; init; } = Array.Empty<byte>();
        public byte[] Guid { get; init; } = new byte[16];
        public byte[] GuidTail { get; init; } = new byte[4];
        public byte[] Flags { get; init; } = new byte[8];
        public float PreNameScalar { get; init; }
        public byte[] PreNamePad { get; init; } = new byte[6];
        public string Name { get; init; } = "";
        public float[] WorldMatrix { get; init; } = new float[16];
        public float[] LocalMatrix { get; init; } = new float[16];
        public byte[] BoundsAndTrailer { get; init; } = Array.Empty<byte>();
        public int ExtraValue { get; init; }
        public float? Version48Scalar { get; init; }
        public ushort? Version48Marker { get; init; }
        public IReadOnlyList<PropertySet> PropertySets { get; init; } = Array.Empty<PropertySet>();
        public byte[] RawRecord { get; init; } = Array.Empty<byte>();
    }

    public int Version { get; }
    public string Source { get; }
    public byte[] OriginalBytes { get; }
    public IReadOnlyList<string> StringTable { get; }
    public IReadOnlyList<Entity> Entities { get; }
    public IReadOnlyList<(int Parent, int Child)> Links { get; }
    public int ConsumedBytes { get; }

    private UnwrappedNode3848File(int version, string source, byte[] original,
        List<string> table, List<Entity> entities, List<(int Parent, int Child)> links, int consumed)
    {
        Version = version;
        Source = source;
        OriginalBytes = original;
        StringTable = table;
        Entities = entities;
        Links = links;
        ConsumedBytes = consumed;
    }

    public static UnwrappedNode3848File Read(byte[] data, string source = "<memory>")
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        var r = new Reader(data, source);
        int version = r.U16();
        if (version != 0x38 && version != 0x48)
            throw r.Error($"unsupported unwrapped NODE version 0x{version:X}; expected 0x38 or 0x48");
        if (r.U16() != 1) throw r.Error("unexpected header U16 marker");
        if (r.U8() != 1) throw r.Error("unexpected header U8 marker");
        int offset5 = r.I32();
        if (offset5 < 1 || offset5 > data.Length) throw r.Error($"invalid Offset5 {offset5}");
        _ = r.LpString("header root label");

        var table = new List<string>();
        if (offset5 > 1)
        {
            // Independent retail measurements show Offset5 - 1 is the number of
            // length-prefixed entries, not the table's byte length.
            int entryCount = offset5 - 1;
            if (entryCount > r.Remaining / 2)
                throw r.Error($"string table entry count {entryCount} cannot fit in the remaining file");
            for (int i = 0; i < entryCount; i++)
                table.Add(r.LpString("string table entry"));
        }

        int remaining = r.I32();
        if (remaining != r.Remaining) throw r.Error($"remaining mismatch: header {remaining}, actual {r.Remaining}");
        int entityCount = r.I32();
        if (entityCount < 0 || entityCount > 1_000_000)
            throw r.Error($"invalid entity count {entityCount}");
        if (r.U16() != 0) throw r.Error("unexpected header terminator");

        var entities = new List<Entity>(entityCount);
        for (int i = 0; i < entityCount; i++)
        {
            int start = r.Position;
            ushort spatial = r.U16();
            ushort expectedSpatial = version == 0x38 ? (ushort)0x22 : (ushort)0x23;
            if (spatial != expectedSpatial)
                throw r.Error($"entity[{i}] unsupported spatial version 0x{spatial:X}");
            if (r.U8() != 0) throw r.Error($"entity[{i}] unexpected spatial flag");

            byte[] visual = version == 0x48 ? r.Bytes(84, $"entity[{i}] visual data") : Array.Empty<byte>();
            ushort inner = r.U16();
            ushort expectedInner = version == 0x38 ? (ushort)0x3B : (ushort)0x3F;
            if (inner != expectedInner) throw r.Error($"entity[{i}] unsupported inner version 0x{inner:X}");
            if (r.U16() != 1) throw r.Error($"entity[{i}] unexpected entity marker");

            byte[] guid = r.Bytes(16, $"entity[{i}] GUID");
            byte[] guidTail = r.Bytes(4, $"entity[{i}] GUID tail");
            byte[] flags = r.Bytes(8, $"entity[{i}] flags");
            float preName = 0;
            if (version == 0x38)
            {
                if (r.U8() != 0) throw r.Error($"entity[{i}] unexpected 0x38 post-flags byte");
                preName = r.F32();
            }
            else
            {
                preName = r.F32();
            }
            byte[] pad = r.Bytes(6, $"entity[{i}] pre-name pad");
            string name = ReadName(r, table, offset5 > 1, $"entity[{i}] name");
            var world = new float[16];
            var local = new float[16];
            for (int m = 0; m < 16; m++) world[m] = r.F32();
            for (int m = 0; m < 16; m++) local[m] = r.F32();
            byte[] boundsAndTrailer = r.Bytes(113, $"entity[{i}] bounds and trailer");

            int extra = r.I32();
            float? v48Scalar = null;
            ushort? v48Marker = null;
            if (version == 0x48)
            {
                v48Scalar = r.F32();
                v48Marker = r.U16();
            }
            int classCount = r.I32();
            if (classCount < 0 || classCount > 2000)
                throw r.Error($"entity[{i}] invalid property-set count {classCount}");

            var sets = new List<PropertySet>(classCount);
            for (int c = 0; c < classCount; c++)
                sets.Add(ReadPropertySet(r, table, offset5 > 1, i, c));

            int end = r.Position;
            entities.Add(new Entity
            {
                Index = i, SpatialVersion = spatial, InnerVersion = inner, VisualData = visual,
                Guid = guid, GuidTail = guidTail, Flags = flags, Name = name,
                WorldMatrix = world, LocalMatrix = local,
                PreNameScalar = preName, PreNamePad = pad,
                BoundsAndTrailer = boundsAndTrailer, ExtraValue = extra,
                Version48Scalar = v48Scalar, Version48Marker = v48Marker,
                PropertySets = sets, RawRecord = Slice(data, start, end - start)
            });

            if (i + 1 < entityCount && r.PeekU16() == 0)
                _ = r.U16();
        }

        var links = new List<(int Parent, int Child)>();
        while (true)
        {
            int parent = r.I32();
            int child = r.I32();
            if (parent == -1 && child == -1) break;
            if (parent < 0 || child < 0 || parent >= entityCount || child >= entityCount)
                throw r.Error($"invalid link pair ({parent}, {child})");
            links.Add((parent, child));
            if (links.Count > 10_000_000) throw r.Error("link count exceeds safety limit");
        }
        if (r.Position != data.Length)
            throw r.Error($"trailing {data.Length - r.Position} bytes after link terminator");
        return new UnwrappedNode3848File(version, source, (byte[])data.Clone(), table, entities, links, r.Position);
    }

    private static PropertySet ReadPropertySet(Reader r, List<string> table, bool indexedNames, int entityIndex, int classIndex)
    {
        int start = r.Position;
        ushort version = r.U16();
        int classId = r.I32();
        string name = ReadName(r, table, indexedNames, "property-set name");
        r.Skip(6, "property-set marker");
        string secondName = ReadName(r, table, indexedNames, "property-set second name");
        r.Skip(5, "property-set header");
        ushort bodyVersion = r.U16();
        int bodySize = r.I32();
        if (bodySize < 0 || bodySize > r.Remaining)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] invalid body size {bodySize}");
        int bodyStart = r.Position;
        int bodyEnd = checked(bodyStart + bodySize);

        string innerName = bodyVersion == 1
            ? ReadNameWithin(r, table, indexedNames, bodyEnd, "property-set inner name")
            : "";
        byte[] bodyPrefix = Array.Empty<byte>();
        if (bodyVersion <= 0x51)
        {
            if (r.Position > bodyEnd - 20)
                throw r.Error($"entity[{entityIndex}] class[{classIndex}] body prefix exceeds boundary");
            bodyPrefix = r.Bytes(20, "property-set opaque body prefix");
        }
        if (r.Position > bodyEnd - 6)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] body header exceeds boundary");
        _ = r.U16();
        int propertyCount = r.I32();
        if (propertyCount < 0 || propertyCount > 4000)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] invalid property count {propertyCount}");

        var properties = new List<Property>(propertyCount);
        for (int p = 0; p < propertyCount; p++)
        {
            string propertyName = ReadNameWithin(r, table, indexedNames, bodyEnd, "property name");
            string type = ReadNameWithin(r, table, indexedNames, bodyEnd, "property type");
            if (r.Position > bodyEnd - 6)
                throw r.Error($"entity[{entityIndex}] class[{classIndex}] property[{p}] header exceeds boundary");
            ushort flags = r.U16();
            int size = r.I32();
            if (size < 0 || size > bodyEnd - r.Position)
                throw r.Error($"entity[{entityIndex}] class[{classIndex}] property[{p}] exceeds boundary");
            properties.Add(new Property { Name = propertyName, Type = type, Flags = flags, RawData = r.Bytes(size, "property payload") });
        }

        if (r.Position > bodyEnd) throw r.Error($"entity[{entityIndex}] class[{classIndex}] exceeds body boundary");
        int tailStart = r.Position;
        r.Position = bodyEnd;
        byte[] tail = Slice(r.Data, tailStart, bodyEnd - tailStart);
        if (r.U32() != 0xDEADC0DEu)
            throw r.Error($"entity[{entityIndex}] class[{classIndex}] missing DEADC0DE");
        int end = r.Position;
        return new PropertySet
        {
            Version = version, ClassId = classId, Name = name, SecondName = secondName,
            InnerName = innerName, BodyVersion = bodyVersion,
            Properties = properties, BodyPrefix = bodyPrefix, OpaqueTail = tail,
            RawData = Slice(r.Data, start, end - start)
        };
    }

    private static string ReadName(Reader r, List<string> table, bool indexed, string field) =>
        indexed ? TableName(r.U16(), table, r, field) : r.LpString(field);

    private static string ReadNameWithin(Reader r, List<string> table, bool indexed, int end, string field) =>
        indexed ? TableName(r.U16Within(end), table, r, field) : r.LpStringWithin(end, field);

    private static string TableName(ushort index, List<string> table, Reader r, string field)
    {
        if (index == 0) return "";
        if (index > table.Count) throw r.Error($"{field} string-table index {index} exceeds {table.Count}");
        return table[index - 1];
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
        public InvalidDataException Error(string message) => new($"{_source}: {message} at 0x{Position:X}");
        private void Need(int count, string field)
        {
            if (count < 0 || count > Remaining) throw Error($"truncated {field}; need {count}, have {Remaining}");
        }
        public byte U8() { Need(1, "U8"); return Data[Position++]; }
        public ushort PeekU16()
        {
            Need(2, "U16");
            return (ushort)(Data[Position] | Data[Position + 1] << 8);
        }
        public ushort U16()
        {
            ushort value = PeekU16();
            Position += 2;
            return value;
        }
        public ushort U16Within(int end)
        {
            if (Position > end - 2) throw Error("U16 exceeds declared boundary");
            return U16();
        }
        public uint U32()
        {
            Need(4, "U32");
            uint value = (uint)Data[Position] | ((uint)Data[Position + 1] << 8) |
                ((uint)Data[Position + 2] << 16) | ((uint)Data[Position + 3] << 24);
            Position += 4;
            return value;
        }
        public int I32() => unchecked((int)U32());
        public float F32() => BitConverter.Int32BitsToSingle(I32());
        public void Skip(int count, string field) { Need(count, field); Position += count; }
        public byte[] Bytes(int count, string field)
        {
            Need(count, field);
            byte[] result = Slice(Data, Position, count);
            Position += count;
            return result;
        }
        public string LpString(string field)
        {
            int length = U16();
            if (length > 32767) throw Error($"{field} length exceeds limit ({length})");
            return Encoding.Latin1.GetString(Bytes(length, field));
        }
        public string LpStringWithin(int end, string field)
        {
            if (Position > end - 2) throw Error($"truncated {field} length within boundary");
            int length = U16();
            if (length > 32767 || length > end - Position) throw Error($"{field} exceeds boundary (length {length})");
            return Encoding.Latin1.GetString(Bytes(length, field));
        }
    }
}
