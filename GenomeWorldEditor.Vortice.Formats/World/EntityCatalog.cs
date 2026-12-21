using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Parents and property sets for a decompiled world.
    /// The picture list stays a flat shelf. This file is the eCEntity record the picture list used to drop.
    /// </summary>
    public static class EntityCatalog
    {
        public const string EntName = "entities.ent";
        public const string IndexName = "entities.idx";

        public sealed class Head
        {
            public string Guid = "";
            public string ParentGuid = "";
            public string Name = "";
            public string ParentName = "";
            public string Home = "";
            public string Sector = "";
            public bool EntityParent;
            public bool HasCreator;
            public string Creator = "";
            public string Classes = "";
            public long Offset;
            public int Length;
        }

        public sealed class Book
        {
            public readonly Dictionary<string, Head> ByGuid = new Dictionary<string, Head>(StringComparer.OrdinalIgnoreCase);
            public string EntPath = "";
            public int Count { get { return ByGuid.Count; } }

            public string Card(string guid)
            {
                if (string.IsNullOrEmpty(guid) || !ByGuid.TryGetValue(guid, out Head head)) return "";
                var sb = new StringBuilder();
                sb.Append("Parent: ");
                if (head.EntityParent)
                    sb.Append(string.IsNullOrEmpty(head.ParentName) ? "(unnamed)" : head.ParentName).Append("  ").Append(head.ParentGuid);
                else
                    sb.Append("sector ").Append(string.IsNullOrEmpty(head.Sector) ? head.Home : head.Sector);
                sb.AppendLine();
                sb.Append("Home: ").AppendLine(head.Home);
                sb.Append("Sector: ").AppendLine(head.Sector);
                if (head.HasCreator) sb.Append("Creator: ").AppendLine(head.Creator);
                sb.Append("Classes: ").AppendLine(head.Classes);
                if (head.Length <= 0 || string.IsNullOrEmpty(EntPath) || !File.Exists(EntPath)) return sb.ToString();
                try
                {
                    using var fs = new FileStream(EntPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    fs.Position = head.Offset;
                    var buf = new byte[head.Length];
                    if (fs.Read(buf, 0, buf.Length) != buf.Length) return sb.ToString();
                    AppendBody(sb, buf);
                }
                catch (Exception ex)
                {
                    sb.Append("Properties: ").AppendLine(ex.Message);
                }
                return sb.ToString();
            }

            public List<Head> Find(string query, int limit)
            {
                var list = new List<Head>();
                if (string.IsNullOrWhiteSpace(query) || limit < 1) return list;
                string q = query.Trim();
                foreach (Head h in ByGuid.Values)
                {
                    if (h.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && h.Guid.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && h.ParentName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && h.Classes.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && h.Home.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    list.Add(h);
                    if (list.Count >= limit) break;
                }
                return list;
            }
        }

        public sealed class Writer : IDisposable
        {
            readonly FileStream _ent;
            readonly BinaryWriter _ew;
            readonly FileStream _idx;
            readonly BinaryWriter _iw;
            readonly UTF8Encoding _utf8 = new UTF8Encoding(false);
            int _count;
            bool _closed;

            public int Count { get { return _count; } }

            public Writer(string dir)
            {
                Directory.CreateDirectory(dir);
                _ent = new FileStream(Path.Combine(dir, EntName), FileMode.Create, FileAccess.Write, FileShare.None);
                _ew = new BinaryWriter(_ent, _utf8, leaveOpen: true);
                _idx = new FileStream(Path.Combine(dir, IndexName), FileMode.Create, FileAccess.Write, FileShare.None);
                _iw = new BinaryWriter(_idx, _utf8, leaveOpen: true);
                _iw.Write(Encoding.ASCII.GetBytes("GWEI"));
                _iw.Write(1);
                _iw.Write(0);
            }

            public void Add(WorldFile.EntityBody body, string home, string sector)
            {
                if (body == null) return;
                long offset = _ent.Position;
                int classes = body.Classes.Count;
                _ew.Write((ushort)Math.Min(classes, 65535));
                var names = new StringBuilder();
                int limit = Math.Min(classes, 65535);
                for (int c = 0; c < limit; c++)
                {
                    WorldFile.ClassBody cls = body.Classes[c];
                    if (c > 0) names.Append("; ");
                    names.Append(cls.Name ?? "");
                    WriteUtf8(_ew, cls.Name);
                    int nf = cls.Fields.Count;
                    _ew.Write((ushort)Math.Min(nf, 65535));
                    int fl = Math.Min(nf, 65535);
                    for (int f = 0; f < fl; f++)
                    {
                        WorldFile.Field field = cls.Fields[f];
                        WriteUtf8(_ew, field.Name);
                        WriteUtf8(_ew, field.Type);
                        WriteUtf8(_ew, field.Text);
                    }
                }
                int length = (int)(_ent.Position - offset);
                _iw.Write(body.Guid ?? new byte[16]);
                byte[] parent = body.ParentGuid ?? new byte[16];
                if (parent.Length < 16) parent = new byte[16];
                _iw.Write(parent);
                _iw.Write((byte)(body.HasEntityParent ? 1 : 0));
                _iw.Write((byte)(body.HasCreator ? 1 : 0));
                if (body.HasCreator) _iw.Write(body.Creator ?? new byte[20]);
                WriteUtf8(_iw, body.Name);
                WriteUtf8(_iw, body.HasEntityParent ? body.ParentName : "");
                WriteUtf8(_iw, home);
                WriteUtf8(_iw, sector);
                WriteUtf8(_iw, names.ToString());
                _iw.Write(offset);
                _iw.Write(length);
                _count++;
            }

            public void Dispose()
            {
                if (_closed) return;
                _closed = true;
                _ew.Flush();
                _iw.Flush();
                _idx.Position = 8;
                byte[] count = BitConverter.GetBytes(_count);
                _idx.Write(count, 0, 4);
                _idx.Flush();
                _ew.Dispose();
                _ent.Dispose();
                _iw.Dispose();
                _idx.Dispose();
            }

            void WriteUtf8(BinaryWriter bw, string text)
            {
                byte[] b = _utf8.GetBytes(text ?? "");
                if (b.Length > 65535) Array.Resize(ref b, 65535);
                bw.Write((ushort)b.Length);
                if (b.Length > 0) bw.Write(b);
            }
        }

        public static Book Open(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return null;
            string idx = Path.Combine(dir, IndexName);
            string ent = Path.Combine(dir, EntName);
            if (!File.Exists(idx) || !File.Exists(ent)) return null;
            var book = new Book { EntPath = ent };
            using var fs = new FileStream(idx, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: true);
            byte[] magic = br.ReadBytes(4);
            if (magic.Length != 4 || magic[0] != (byte)'G' || magic[1] != (byte)'W' || magic[2] != (byte)'E' || magic[3] != (byte)'I')
                return null;
            int ver = br.ReadInt32();
            int count = br.ReadInt32();
            if (ver != 1 || count < 0) return null;
            for (int i = 0; i < count; i++)
            {
                var head = new Head();
                byte[] guid = br.ReadBytes(16);
                byte[] parent = br.ReadBytes(16);
                if (guid.Length != 16 || parent.Length != 16) return book;
                head.Guid = Hex(guid);
                head.ParentGuid = Hex(parent);
                head.EntityParent = br.ReadByte() != 0;
                head.HasCreator = br.ReadByte() != 0;
                if (head.HasCreator) head.Creator = Hex(br.ReadBytes(20));
                head.Name = ReadUtf8(br);
                head.ParentName = ReadUtf8(br);
                head.Home = ReadUtf8(br);
                head.Sector = ReadUtf8(br);
                head.Classes = ReadUtf8(br);
                head.Offset = br.ReadInt64();
                head.Length = br.ReadInt32();
                if (head.Guid.Length == 32 && !book.ByGuid.ContainsKey(head.Guid))
                    book.ByGuid[head.Guid] = head;
            }
            return book;
        }

        static void AppendBody(StringBuilder sb, byte[] buf)
        {
            int p = 0;
            if (p + 2 > buf.Length) return;
            int classes = ReadU16(buf, ref p);
            int shown = 0;
            for (int c = 0; c < classes; c++)
            {
                string name = ReadBuf(buf, ref p);
                int fields = p + 2 <= buf.Length ? ReadU16(buf, ref p) : 0;
                sb.AppendLine(name);
                for (int f = 0; f < fields; f++)
                {
                    string pn = ReadBuf(buf, ref p);
                    string tn = ReadBuf(buf, ref p);
                    string tx = ReadBuf(buf, ref p);
                    shown++;
                    if (shown <= 80)
                        sb.Append("  ").Append(pn).Append(" (").Append(tn).Append(") = ").AppendLine(tx);
                }
            }
            if (shown > 80) sb.AppendLine("  ... " + (shown - 80) + " more fields");
        }

        static string ReadBuf(byte[] buf, ref int p)
        {
            if (p + 2 > buf.Length) { p = buf.Length; return ""; }
            int n = ReadU16(buf, ref p);
            if (n < 0 || p + n > buf.Length) { p = buf.Length; return ""; }
            string s = n == 0 ? "" : Encoding.UTF8.GetString(buf, p, n);
            p += n;
            return s;
        }

        static int ReadU16(byte[] buf, ref int p)
        {
            int n = buf[p] | (buf[p + 1] << 8);
            p += 2;
            return n;
        }

        static string ReadUtf8(BinaryReader br)
        {
            int n = br.ReadUInt16();
            if (n == 0) return "";
            byte[] b = br.ReadBytes(n);
            if (b.Length != n) throw new EndOfStreamException("entities.idx ended early");
            return Encoding.UTF8.GetString(b);
        }

        public static string Hex(byte[] g)
        {
            if (g == null || g.Length == 0) return "";
            var sb = new StringBuilder(g.Length * 2);
            for (int i = 0; i < g.Length; i++) sb.Append(g[i].ToString("X2"));
            return sb.ToString();
        }

        public static string SectorOf(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return "";
            string dir = Path.GetDirectoryName(rel) ?? "";
            return dir.Replace('/', '\\');
        }
    }
}
