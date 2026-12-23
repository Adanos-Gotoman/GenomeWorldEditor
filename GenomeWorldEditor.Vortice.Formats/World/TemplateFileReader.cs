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
            public int[] Children { get; set; } = Array.Empty<int>();
        }

        public sealed class Document
        {
            public string Path { get; init; } = "";
            public int FileVersion { get; init; }
            public int CodeSectionSize { get; init; }
            public string[] StringTable { get; init; } = Array.Empty<string>();
            public Header[] Headers { get; init; } = Array.Empty<Header>();
            public string[] Warnings { get; init; } = Array.Empty<string>();
            public Header? ReferenceHeader => Headers.FirstOrDefault(h => !h.HelperParent);
            public Header? ItemHeader => Headers.FirstOrDefault(h => h.HelperParent) ?? Headers.FirstOrDefault();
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
            if (!r.BytesEqual(Magic)) throw new InvalidDataException("Not a GENOMETP template file.");
            int fileVersion = r.I32();
            var warnings = new List<string>();
            var strings = new List<string>();
            bool hasStringTable = r.Bool();
            if (hasStringTable)
            {
                int stringCount = r.Count("string table", 1_000_000);
                for (int i = 0; i < stringCount; i++)
                {
                    int length = r.U16();
                    strings.Add(r.String(length));
                }
            }

            int codeSize = r.I32();
            if (codeSize < 0 || codeSize > data.Length - r.Position)
                throw new InvalidDataException("Invalid TPLE code section size: " + codeSize);
            int headerCount = r.Count("header", 100_000);
            if (headerCount == 0) throw new InvalidDataException("TPLE contains no entity headers.");

            var headers = new Header[headerCount];
            for (int i = 0; i < headerCount; i++)
                headers[i] = ReadHeader(r, strings, i);

            var children = new List<int>[headerCount];
            for (int i = 0; i < children.Length; i++) children[i] = new List<int>();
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
            }
            for (int i = 0; i < headers.Length; i++) headers[i].Children = children[i].ToArray();

            // The original writer emits a second -1 after the terminating parent index.
            if (r.Remaining == 4 && r.I32() == -1) { }
            if (r.Remaining > 0)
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

        private static Header ReadHeader(Reader r, List<string> strings, int index)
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
            if (reference == null)
            {
                int count = r.Count("template property set", 100_000);
                for (int i = 0; i < count; i++)
                {
                    int classStart = r.Position;
                    _ = r.U16(); // class version
                    int declaredSize = r.I32();
                    string preType = Entry(r, strings);
                    r.Skip(6); // subclass marker
                    string className = Entry(r, strings);
                    r.Skip(5); // type/version filler
                    if (!string.IsNullOrEmpty(className)) propertySets.Add(className);
                    int end = checked(classStart + 8 + declaredSize);
                    if (declaredSize < 0 || end < r.Position || end > r.Length - 4)
                        throw new InvalidDataException($"Invalid property-set size in header {index}, class {i} ({preType}).");
                    r.Seek(end);
                    uint marker = r.U32();
                    if (marker != DeadCode)
                        throw new InvalidDataException($"Invalid DEADC0DE marker after {className} in header {index}.");
                }
            }

            return new Header
            {
                Index = index, Version = version, FileName = fileName, Guid = guid, Name = name,
                RefTemplate = reference, HelperParent = helperParent, Enabled = enabled,
                RenderingEnabled = rendering, ProcessingDisabled = processingDisabled,
                DeactivationEnabled = deactivation, Pickable = pickable, CollisionEnabled = collision,
                RenderAlpha = alpha, InsertType = insertType, LastRenderPriority = priority,
                WorldMatrix = world, LocalMatrix = local, PropertySets = propertySets.ToArray()
            };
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
            public byte U8() { Need(1); return _data[Position++]; }
            public bool Bool() => U8() == 1;
            public int U16() { Need(2); int v = _data[Position] | (_data[Position + 1] << 8); Position += 2; return v; }
            public int I32() { Need(4); int v = BitConverter.ToInt32(_data, Position); Position += 4; return v; }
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
