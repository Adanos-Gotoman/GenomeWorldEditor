using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Read-only structural reader for original Genome .tple files.
    /// Unknown property-set payloads are skipped by their declared size and never rewritten.
    /// </summary>
    public static class TemplateFileReader
    {
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("GENOMETP");
        private const uint DeadCode = 0xDEADC0DE;

        public sealed class Header
        {
            public int Index { get; init; }
            public int Version { get; init; }
            public string FileName { get; init; } = "";
            public string Guid { get; init; } = "";
            public string Name { get; init; } = "";
            public string? RefTemplate { get; init; }
            public bool HelperParent { get; init; }
            public bool Enabled { get; init; }
            public bool RenderingEnabled { get; init; }
            public bool ProcessingDisabled { get; init; }
            public bool DeactivationEnabled { get; init; }
            public bool Pickable { get; init; }
            public bool CollisionEnabled { get; init; }
            public float RenderAlpha { get; init; }
            public int InsertType { get; init; }
            public int LastRenderPriority { get; init; }
            public float[] WorldMatrix { get; init; } = Array.Empty<float>();
            public float[] LocalMatrix { get; init; } = Array.Empty<float>();
            public string[] PropertySets { get; init; } = Array.Empty<string>();
            public PropertySetBlob[] PropertySetData { get; init; } = Array.Empty<PropertySetBlob>();
            public PropertyRow[] Properties { get; init; } = Array.Empty<PropertyRow>();
            public int[] ParentIndices { get; set; } = Array.Empty<int>();
            public int[] Children { get; set; } = Array.Empty<int>();
        }

        public sealed class PropertyRow
        {
            public string PropertySet { get; init; } = "";
            public string Name { get; init; } = "";
            public string Type { get; init; } = "";
            public int DataSize { get; init; }
            public string DataPreview { get; init; } = "";
            public string? Value { get; init; }
            /// <summary>Exact property payload bytes from the source TPLE; never normalized or rewritten.</summary>
            public byte[] RawData { get; init; } = Array.Empty<byte>();
        }

        /// <summary>
        /// Exact serialized property-set block, including its original wrapper and DEADC0DE marker.
        /// This is retained as source evidence for a future, format-correct entity factory.
        /// </summary>
        public sealed class PropertySetBlob
        {
            public string Name { get; init; } = "";
            public int OuterVersion { get; init; }
            public int OuterSize { get; init; }
            public int ObjectVersion { get; init; }
            public int PropertyClassVersion { get; init; }
            public byte[] RawData { get; init; } = Array.Empty<byte>();
        }

        public sealed class Document
        {
            public string Path { get; init; } = "";
            public int FileVersion { get; init; }
            public int CodeSectionSize { get; init; }
            public string[] StringTable { get; init; } = Array.Empty<string>();
            public Header[] Headers { get; init; } = Array.Empty<Header>();
            public string[] Warnings { get; init; } = Array.Empty<string>();
            /// <summary>Header identity used by .lrtpldatasc; evidence maps its GUID to the helper header.</summary>
            public Header? CatalogHeader => Headers.FirstOrDefault(h => h.HelperParent);
            /// <summary>Entity/template definition header used for RefTemplate and property inspection.</summary>
            public Header? EntityHeader => Headers.FirstOrDefault(h => !h.HelperParent);
            /// <summary>Compatibility alias for the non-helper entity/template definition header.</summary>
            public Header? ReferenceHeader => EntityHeader;
            public Header? ItemHeader => CatalogHeader ?? Headers.FirstOrDefault();
        }

        public static Document Read(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Template path is empty.", nameof(path));
            return Parse(File.ReadAllBytes(path), path);
        }

        public static Document Parse(byte[] data, string path = "")
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var r = new Reader(data);
            var warnings = new List<string>();
            var strings = new List<string>();
            int fileVersion;
            int genomeDeadbeefOffset = -1;
            // The on-disk 8-byte magic is 47 45 4E 4F 4D 46 4C 45 ("GENOMFLE"), not the 9-character spelling "GENOMFILE".
            bool wrappedGenomeFile = r.PeekEquals(Convert.FromHexString("47454E4F4D464C45"));

            if (wrappedGenomeFile)
            {
                // Standard GenomeFile envelope: 8-byte GENOMFLE magic, wrapper version, absolute
                // DEADBEEF offset. The string table is stored after the DEADBEEF marker.
                r.Skip(8);
                fileVersion = r.U16();
                genomeDeadbeefOffset = r.I32();
                if (genomeDeadbeefOffset < 14 || genomeDeadbeefOffset > data.Length - 5)
                    throw new InvalidDataException($"Invalid GenomeFile string-table offset: 0x{genomeDeadbeefOffset:X}.");
                r.Seek(genomeDeadbeefOffset + 4);
                if (r.Bool())
                {
                    int stringCount = r.Count("GenomeFile string table", 1_000_000);
                    for (int i = 0; i < stringCount; i++)
                        strings.Add(r.String(r.U16()));
                }
                r.Seek(14);
                if (!r.BytesEqual(Magic))
                    throw new InvalidDataException("GenomeFile envelope does not contain a GENOMETP payload at offset 0x0E.");
                _ = r.U16(); // TPLE format version (low word)
                _ = r.U16(); // TPLE format version (high word)

                // The indexed table maps local TPLE string indices to the outer GenomeFile table.
                if (r.Bool())
                {
                    int indexCount = r.Count("indexed string table", 1_000_000);
                    var indexed = new List<string>(indexCount);
                    for (int i = 0; i < indexCount; i++)
                    {
                        int sourceIndex = r.U16();
                        if ((uint)sourceIndex >= (uint)strings.Count)
                            throw new InvalidDataException($"TPLE string-table source index {sourceIndex} is outside {strings.Count} entries.");
                        indexed.Add(strings[sourceIndex]);
                    }
                    strings = indexed;
                }
            }
            else
            {
                // Legacy unwrapped TPLE stores its string table in place after the 4-byte version.
                if (!r.BytesEqual(Magic)) throw new InvalidDataException(
                    $"Not a Genome TPLE file. First bytes: {r.HexAt(0, Math.Min(16, data.Length))}");
                fileVersion = r.I32();
                bool hasStringTable = r.Bool();
                if (hasStringTable)
                {
                    int stringCount = r.Count("string table", 1_000_000);
                    for (int i = 0; i < stringCount; i++)
                        strings.Add(r.String(r.U16()));
                }
            }

            int codeSize = r.I32();
            if (codeSize < 0 || codeSize > data.Length - r.Position)
                throw new InvalidDataException("Invalid TPLE code section size: " + codeSize);
            int headerCount = r.Count("header", 100_000);
            if (headerCount == 0) throw new InvalidDataException("TPLE contains no entity headers.");

            var headers = new Header[headerCount];
            for (int i = 0; i < headerCount; i++)
                headers[i] = ReadHeader(r, strings, i, warnings);

            var children = new List<int>[headerCount];
            var parents = new List<int>[headerCount];
            for (int i = 0; i < children.Length; i++)
            {
                children[i] = new List<int>();
                parents[i] = new List<int>();
            }
            while (true)
            {
                int parent = r.I32();
                if (parent == -1) break;
                int child = r.I32();
                if ((uint)parent >= (uint)headerCount || (uint)child >= (uint)headerCount)
                {
                    warnings.Add($"Invalid sub-entity link {parent} -> {child}.");
                    continue;
                }
                children[parent].Add(child);
                parents[child].Add(parent);
            }
            for (int i = 0; i < headers.Length; i++)
            {
                headers[i].ParentIndices = parents[i].ToArray();
                headers[i].Children = children[i].ToArray();
            }

            // The original TPLE writer emits a pair of -1 values after the sub-entity links.
            // TemplateFile's reader stops after the first one; consume the second here.
            if (wrappedGenomeFile && r.Remaining >= 4 && r.PeekI32() == -1)
                _ = r.I32();

            if (wrappedGenomeFile)
            {
                if (r.Position != genomeDeadbeefOffset)
                    warnings.Add($"Expected DEADBEEF at 0x{genomeDeadbeefOffset:X}, parser stopped at 0x{r.Position:X}.");
                if (r.Remaining >= 4 && r.U32() != 0xDEADBEEF)
                    warnings.Add("GenomeFile DEADBEEF marker is invalid.");
                // The outer string table was already read from the absolute offset above.
            }
            else if (r.Remaining > 0)
                warnings.Add($"Unparsed trailing data: {r.Remaining} bytes at 0x{r.Position:X}.");

            return new Document
            {
                Path = path,
                FileVersion = fileVersion,
                CodeSectionSize = codeSize,
                StringTable = strings.ToArray(),
                Headers = headers,
                Warnings = warnings.ToArray()
            };
        }

        private static Header ReadHeader(Reader r, List<string> strings, int index, List<string> warnings)
        {
            int version = r.U16();
            string fileName = Entry(r, strings);
            string guid = r.Hex(20);
            bool enabled = r.Bool();
            bool rendering = r.Bool();
            bool processingDisabled = r.Bool();
            bool deactivation = r.Bool();
            bool pickable = r.Bool();
            bool collision = r.Bool();
            _ = r.Bool(); // unknown entity flag
            bool helperParent = r.Bool();
            string? reference = r.Bool() ? r.Hex(20) : null;
            float alpha = r.F32();
            int insertType = r.U16();
            int priority = r.U8();
            string name = Entry(r, strings);
            float[] world = r.Floats(16);
            float[] local = r.Floats(16);
            _ = r.Floats(6); // world tree bounds
            _ = r.Floats(6); // local node bounds
            _ = r.Floats(6); // world node bounds
            _ = r.F32(); // visual LOD factor
            _ = r.Bool(); // unknown flag
            _ = r.Bool(); // deleted
            if (version >= 40) _ = r.F32();
            if (version >= 56) _ = r.U32();
            if (version >= 58) _ = r.Bool();
            if (version >= 61) _ = r.F32();
            if (version >= 62) { _ = r.Bool(); _ = r.Bool(); }

            var propertySets = new List<string>();
            var propertySetData = new List<PropertySetBlob>();
            var properties = new List<PropertyRow>();
            if (reference == null)
            {
                int count = r.Count("template property set", 100_000);
                for (int i = 0; i < count; i++)
                {
                    int classStart = r.Position;
                    int outerVersion = r.U16();
                    int outerSize = r.I32();
                    string preType = Entry(r, strings);
                    r.Skip(6); // subclass marker
                    string className = Entry(r, strings);
                    r.Skip(5); // type/version filler
                    if (!string.IsNullOrEmpty(className)) propertySets.Add(className);

                    // Exact G3Class.Read layout (g3dit ClassUtil/G3Class):
                    // object version, relative size, optional entry/GUID, property-class version,
                    // property count + entries, class-specific pre-version, class version and post-version.
                    int objectVersion = r.U16();
                    int objectSize = r.I32();
                    int objectEnd = checked(r.Position + objectSize);
                    if (objectSize < 2 || objectEnd < r.Position || objectEnd > r.Length - 4)
                        throw new InvalidDataException($"Invalid G3Class payload size in header {index}, class {i} ({className}): version={objectVersion}, size={objectSize}.");

                    if (objectVersion == 1)
                        _ = Entry(r, strings); // legacy property-object class name
                    if (objectVersion <= 0x51)
                        _ = r.Hex(20); // legacy property-object GUID

                    int propertyClassVersion = r.U16();
                    int propertyCount = r.Count("property", 1_000_000);
                    for (int p = 0; p < propertyCount; p++)
                    {
                        string propertyName = Entry(r, strings);
                        string propertyType = Entry(r, strings);
                        _ = r.U16(); // ClassProperty magic/version
                        int dataSize = r.I32();
                        if (dataSize < 0 || dataSize > objectEnd - r.Position)
                            throw new InvalidDataException($"Invalid property payload size in {className}.{propertyName}: {dataSize} (class end 0x{objectEnd:X}, position 0x{r.Position:X}).");
                        string preview = r.HexAt(r.Position, Math.Min(dataSize, 32));
                        properties.Add(new PropertyRow
                        {
                            PropertySet = className,
                            Name = propertyName,
                            Type = propertyType,
                            DataSize = dataSize,
                            Value = DecodeValue(propertyType, r, dataSize, strings),
                            DataPreview = preview + (dataSize > 32 ? "…" : ""),
                            RawData = r.CopyAt(r.Position, dataSize)
                        });
                        r.Skip(dataSize);
                    }

                    // Class-specific fields (including classVersion and post-version data) are
                    // opaque for now. Skip to the exact G3Class end declared by its own size.
                    if (r.Position > objectEnd)
                        throw new InvalidDataException($"Property list overruns G3Class payload in {className}.");
                    r.Seek(objectEnd);
                    uint marker = r.U32();
                    if (marker != DeadCode)
                        throw new InvalidDataException($"Invalid DEADC0DE marker after template class {className} in header {index} (G3Class version {objectVersion}, outer size {outerSize}, pretype {preType}, property class version {propertyClassVersion}).");
                    propertySetData.Add(new PropertySetBlob
                    {
                        Name = className,
                        OuterVersion = outerVersion,
                        OuterSize = outerSize,
                        ObjectVersion = objectVersion,
                        PropertyClassVersion = propertyClassVersion,
                        RawData = r.CopyAt(classStart, r.Position - classStart)
                    });
                }
            }

            return new Header
            {
                Index = index, Version = version, FileName = fileName, Guid = guid, Name = name,
                RefTemplate = reference, HelperParent = helperParent, Enabled = enabled,
                RenderingEnabled = rendering, ProcessingDisabled = processingDisabled,
                DeactivationEnabled = deactivation, Pickable = pickable, CollisionEnabled = collision,
                RenderAlpha = alpha, InsertType = insertType, LastRenderPriority = priority,
                WorldMatrix = world, LocalMatrix = local, PropertySets = propertySets.ToArray(),
                PropertySetData = propertySetData.ToArray(), Properties = properties.ToArray()
            };
        }

        // Same scalar layouts as WorldFile.FormatValue, but require exact sizes.
        // Unknown layouts remain raw rather than guessing from payload length.
        private static string? DecodeValue(string type, Reader r, int size, List<string> strings)
        {
            int start = r.Position;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            try
            {
                if (size == 1 && (type == "bool" || type == "bCBool"))
                {
                    int value = r.U8();
                    return value == 0 ? "False" : value == 1 ? "True" : null;
                }
                if (size == 2 && (type == "bCString" || type == "bCUnicodeString" || type == "class bCString" || type == "class bCUnicodeString"))
                {
                    int index = r.U16();
                    return index < strings.Count ? strings[index] : null;
                }
                if (size == 4 && (type == "int" || type == "long" || type == "bCInt"))
                    return r.I32().ToString(culture);
                if (size == 4 && (type == "unsigned int" || type == "unsigned long"))
                    return r.U32().ToString(culture);
                if (size == 2 && type == "short")
                    return unchecked((short)r.U16()).ToString(culture);
                if (size == 2 && type == "unsigned short")
                    return r.U16().ToString(culture);
                if (size == 4 && (type == "float" || type == "bCFloat"))
                    return r.F32().ToString("G9", culture);
                if (size == 6 && (type.Contains("enum", StringComparison.OrdinalIgnoreCase) || type.Contains("PropertyContainer", StringComparison.Ordinal)))
                {
                    _ = r.U16();
                    return r.I32().ToString(culture);
                }
                string t = type.StartsWith("class ", StringComparison.Ordinal) ? type.Substring(6) : type;
                if ((t == "bCVector" && size == 12) || (t == "bCQuaternion" && size == 16) || (t == "bCMatrix" && size == 64))
                    return string.Join(", ", r.Floats(size / 4).Select(v => v.ToString("G9", culture)));
                if (t == "bCPropertyID" && size == 20)
                    return r.Hex(20);
                int stride = type == "bTValArray<class bCPropertyID>" ? 20 : type == "bTObjArray<class bCString>" ? 2 : 0;
                if (stride != 0 && size >= 5 && r.U8() == 1)
                {
                    int count = r.I32();
                    if (count < 0 || count * (long)stride != size - 5) return null;
                    var values = new List<string>();
                    for (int i = 0; i < Math.Min(count, 128); i++)
                    {
                        if (stride == 20) values.Add(r.Hex(20));
                        else
                        {
                            int index = r.U16();
                            if (index >= strings.Count) return null;
                            values.Add(strings[index]);
                        }
                    }
                    if (count > values.Count) values.Add("…");
                    return $"[{count}] " + string.Join(", ", values);
                }
                return null;
            }
            finally { r.Seek(start); }
        }

        private static string Entry(Reader r, List<string> strings)
        {
            int index = r.U16();
            if ((uint)index >= (uint)strings.Count)
                throw new InvalidDataException($"TPLE string-table index {index} is outside {strings.Count} entries at 0x{r.Position - 2:X}.");
            return strings[index];
        }

        private sealed class Reader
        {
            private readonly byte[] _data;
            public int Position { get; private set; }
            public int Length => _data.Length;
            public int Remaining => _data.Length - Position;
            public Reader(byte[] data) => _data = data;
            public void Need(int count)
            {
                if (count < 0 || Position < 0 || Position > _data.Length - count)
                    throw new EndOfStreamException($"TPLE ended at 0x{Position:X}; requested {count} bytes.");
            }
            public bool BytesEqual(byte[] value)
            {
                Need(value.Length);
                for (int i = 0; i < value.Length; i++) if (_data[Position + i] != value[i]) return false;
                Position += value.Length;
                return true;
            }
            public bool PeekEquals(byte[] value)
            {
                Need(value.Length);
                for (int i = 0; i < value.Length; i++) if (_data[Position + i] != value[i]) return false;
                return true;
            }
            public string HexAt(int position, int count)
            {
                if (position < 0 || count < 0 || position > _data.Length - count)
                    throw new InvalidDataException("Hex preview outside file.");
                return Convert.ToHexString(_data.AsSpan(position, count));
            }
            public byte[] CopyAt(int position, int count)
            {
                if (position < 0 || count < 0 || position > _data.Length - count)
                    throw new InvalidDataException("TPLE byte range outside file.");
                return _data.AsSpan(position, count).ToArray();
            }
            public byte U8() { Need(1); return _data[Position++]; }
            public bool Bool() => U8() == 1;
            public int U16() { Need(2); int v = _data[Position] | (_data[Position + 1] << 8); Position += 2; return v; }
            public int I32() { Need(4); int v = BitConverter.ToInt32(_data, Position); Position += 4; return v; }
            public int PeekI32()
            {
                Need(4);
                return BitConverter.ToInt32(_data, Position);
            }
            public uint U32() { Need(4); uint v = BitConverter.ToUInt32(_data, Position); Position += 4; return v; }
            public float F32() { Need(4); float v = BitConverter.ToSingle(_data, Position); Position += 4; return v; }
            public int Count(string label, int maximum)
            {
                int n = I32();
                if (n < 0 || n > maximum) throw new InvalidDataException($"Invalid {label} count: {n}.");
                return n;
            }
            public string String(int count)
            {
                Need(count);
                string value = Encoding.Latin1.GetString(_data, Position, count);
                Position += count;
                return value;
            }
            public string Hex(int count)
            {
                Need(count);
                string value = Convert.ToHexString(_data.AsSpan(Position, count));
                Position += count;
                return value;
            }
            public float[] Floats(int count)
            {
                Need(checked(count * 4));
                var values = new float[count];
                for (int i = 0; i < count; i++) values[i] = F32();
                return values;
            }
            public void Skip(int count) { Need(count); Position += count; }
            public void Seek(int position)
            {
                if (position < 0 || position > _data.Length) throw new InvalidDataException("TPLE seek outside file.");
                Position = position;
            }
        }
    }
}
