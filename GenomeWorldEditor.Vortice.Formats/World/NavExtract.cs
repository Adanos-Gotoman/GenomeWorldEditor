using GenomeWorldEditor.Dx11.Formats.Mesh;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Navigation authoring from .node files: gCNavZone_PS polygons, gCNavPath_PS polylines,
    /// and gCAIHelper_FreePoint_PS entities. Zone points use the same file basis as entity
    /// matrices: X east, Y altitude, Z north. FileToRender turns that into render
    /// (east, north, altitude), so the sheet is horizontal with render Z up, like the landscape.
    /// A freepoint has no point list: its position is the entity matrix.
    /// </summary>
    public sealed class NavExtract
    {
        public sealed class FreePoint
        {
            public string Name = "";
            public string Guid = "";
            public string File = "";
            public float[] Matrix = new float[16];
        }

        /// <summary>One logical NavZone, retained separately from the aggregate render buffers.</summary>
        public sealed class Zone
        {
            public string Name = "";
            public string Guid = "";
            public string File = "";
            public Vector3[] Polygon = Array.Empty<Vector3>();
        }

        public Zone[] ZoneRecords = Array.Empty<Zone>();
        public Vector3[] Fill = Array.Empty<Vector3>();
        public Vector3[] Edges = Array.Empty<Vector3>();
        public Vector3[] Paths = Array.Empty<Vector3>();
        public Vector3[] Marks = Array.Empty<Vector3>();
        public FreePoint[] Points = Array.Empty<FreePoint>();
        public int Zones;
        public int PathCount;
        public int MarkCount;
        public int Files;

        // The walk polygon is the ground. A 150 cm lift put the sheet in front of props.
        const float Lift = 0f;
        const int MaxPoints = 512;
        const int MaxFill = 600000;

        public static NavExtract ReadTree(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                return new NavExtract();
            return ReadFiles(Directory.EnumerateFiles(root, "*.node", SearchOption.AllDirectories));
        }

        public static NavExtract ReadFiles(IEnumerable<string> files)
        {
            var fill = new List<Vector3>(8192);
            var edges = new List<Vector3>(8192);
            var paths = new List<Vector3>(4096);
            var marks = new List<Vector3>(16);
            var points = new List<FreePoint>(4096);
            var zoneRecords = new List<Zone>(4096);
            int zones = 0, pathCount = 0, markCount = 0, filesRead = 0;
            if (files == null) return new NavExtract();
            byte[] zoneNeedle = Encoding.ASCII.GetBytes("gCNavZone_PS");
            byte[] pathNeedle = Encoding.ASCII.GetBytes("gCNavPath_PS");
            byte[] freeNeedle = Encoding.ASCII.GetBytes("gCAIHelper_FreePoint_PS");
            foreach (string file in files)
            {
                byte[] data;
                try { data = File.ReadAllBytes(file); }
                catch { continue; }
                if (data.Length < 64 || data.Length > 32 * 1024 * 1024) continue;
                bool zone = IndexOf(data, zoneNeedle) >= 0;
                bool path = IndexOf(data, pathNeedle) >= 0;
                bool free = IndexOf(data, freeNeedle) >= 0;
                if (!zone && !path && !free) continue;
                try
                {
                    if (ReadFile(file, data, zone, path, free, fill, edges, paths, points, zoneRecords, ref zones, ref pathCount, ref markCount))
                        filesRead++;
                }
                catch { }
                if (fill.Count >= MaxFill) break;
            }
            return new NavExtract
            {
                Fill = fill.ToArray(),
                Edges = edges.ToArray(),
                Paths = paths.ToArray(),
                Marks = marks.ToArray(),
                Points = points.ToArray(),
                ZoneRecords = zoneRecords.ToArray(),
                Zones = zones,
                PathCount = pathCount,
                MarkCount = markCount,
                Files = filesRead
            };
        }

        static bool ReadFile(string file, byte[] d, bool wantZone, bool wantPath, bool wantFree,
            List<Vector3> fill, List<Vector3> edges, List<Vector3> paths, List<FreePoint> points, List<Zone> zoneRecords,
            ref int zones, ref int pathCount, ref int markCount)
        {
            if (d.Length >= 2 && BitConverter.ToUInt16(d, 0) == 0x1E)
                return ReadUnwrapped1E(file, d, wantZone, wantPath, wantFree,
                    fill, edges, paths, points, zoneRecords, ref zones, ref pathCount, ref markCount);

            int tab = BitConverter.ToInt32(d, 10);
            string[] table = ReadTable(d, tab);
            if (table.Length == 0) return false;
            int p = 14;
            if (U16(d, ref p) != 0x53) return false;
            int nEnt = I32(d, ref p);
            if (nEnt < 0 || nEnt > 1000000) return false;
            bool any = false;
            var locals = new List<Vector3>(64);
            for (int ei = 0; ei < nEnt; ei++)
            {
                int hc = d[p++];
                int dp = d[p++];
                p += 2;
                int hasC = d[p++];
                if (hasC != 0) p += 20;
                p += 84;
                if (U16(d, ref p) != 0x53) return any;
                p += 2;
                int guidAt = p;
                p += 20;
                p += 7;
                p += 4;
                p += 6;
                string name = Str(d, table, ref p);
                var m = new float[16];
                for (int k = 0; k < 16; k++) m[k] = F32(d, ref p);
                p += 64;
                p += 24;
                p += 24;
                p += 24;
                p += 32;
                p += 4; p += 1; p += 4; p += 4; p += 4; p += 2;
                int nc = I32(d, ref p);
                if (nc < 0 || nc > 2000) return any;
                bool free = false;
                for (int ci = 0; ci < nc; ci++)
                {
                    p += 2;
                    p += 6;
                    string cn = Str(d, table, ref p);
                    p += 5;
                    p += 2;
                    int body = (int)U32(d, ref p);
                    int end = p + body;
                    if (end < p || end > d.Length) return any;
                    p += 2;
                    int np = (int)U32(d, ref p);
                    if (np < 0 || np > 4000) return any;
                    bool takePts = (wantZone && cn == "gCNavZone_PS") || (wantPath && cn == "gCNavPath_PS");
                    if (wantFree && cn == "gCAIHelper_FreePoint_PS") free = true;
                    locals.Clear();
                    for (int pi = 0; pi < np; pi++)
                    {
                        string pn = Str(d, table, ref p);
                        SkipStr(d, ref p);
                        p += 2;
                        int sz = I32(d, ref p);
                        if (sz < 0 || p + sz > d.Length) return any;
                        if (takePts && pn == "Point") ReadVecs(d, p, sz, locals);
                        p += sz;
                    }
                    p += 2;
                    p = end;
                    if (U32(d, ref p) != 0xDEADC0DEu) return any;
                    if (locals.Count >= 3 && cn == "gCNavZone_PS" && fill.Count < MaxFill)
                    {
                        Vector3[] polygon = AddZone(m, locals, fill, edges);
                        if (polygon.Length >= 3)
                        {
                            zoneRecords.Add(new Zone
                            {
                                Name = string.IsNullOrWhiteSpace(name) ? "NavZone" : name,
                                Guid = HexGuid(d, guidAt),
                                File = file,
                                Polygon = polygon
                            });
                            zones++;
                            any = true;
                        }
                    }
                    else if (locals.Count >= 2 && cn == "gCNavPath_PS")
                    {
                        AddPath(m, locals, paths);
                        pathCount++;
                        any = true;
                    }
                    locals.Clear();
                }
                if (hc != 0 && dp == 0) p += 20;
                if (free)
                {
                    points.Add(new FreePoint
                    {
                        Name = string.IsNullOrEmpty(name) ? "FreePoint" : name,
                        Guid = HexGuid(d, guidAt),
                        File = file,
                        Matrix = m
                    });
                    markCount++;
                    any = true;
                }
            }
            return any;
        }

        static bool ReadUnwrapped1E(string file, byte[] data, bool wantZone, bool wantPath, bool wantFree,
            List<Vector3> fill, List<Vector3> edges, List<Vector3> paths, List<FreePoint> points,
            List<Zone> zoneRecords, ref int zones, ref int pathCount, ref int markCount)
        {
            var parsed = UnwrappedNodeFile.Read(data, file);
            bool any = false;
            foreach (var entity in parsed.Entities)
            {
                bool isFreePoint = false;
                foreach (var propertySet in entity.PropertySets)
                {
                    bool isZone = wantZone && propertySet.Name == "gCNavZone_PS";
                    bool isPath = wantPath && propertySet.Name == "gCNavPath_PS";
                    if (wantFree && propertySet.Name == "gCAIHelper_FreePoint_PS")
                        isFreePoint = true;
                    if (!isZone && !isPath) continue;

                    var pointField = propertySet.Properties.FirstOrDefault(p =>
                        p.Name == "Point" && p.Type == "bTValArray<class bCVector>");
                    if (pointField == null || !TryReadVectorArray(pointField.RawData, out var local))
                        continue;

                    if (isZone && local.Count >= 3 && fill.Count < MaxFill)
                    {
                        Vector3[] polygon = AddZone(entity.WorldMatrix, local, fill, edges);
                        if (polygon.Length >= 3)
                        {
                            zoneRecords.Add(new Zone
                            {
                                Name = string.IsNullOrWhiteSpace(entity.Name) ? "NavZone" : entity.Name,
                                Guid = Convert.ToHexString(entity.Guid),
                                File = file,
                                Polygon = polygon
                            });
                            zones++;
                            any = true;
                        }
                    }
                    else if (isPath && local.Count >= 2)
                    {
                        AddPath(entity.WorldMatrix, local, paths);
                        pathCount++;
                        any = true;
                    }
                }

                if (isFreePoint)
                {
                    points.Add(new FreePoint
                    {
                        Name = string.IsNullOrWhiteSpace(entity.Name) ? "FreePoint" : entity.Name,
                        Guid = Convert.ToHexString(entity.Guid),
                        File = file,
                        Matrix = entity.WorldMatrix
                    });
                    markCount++;
                    any = true;
                }
            }
            return any;
        }

        static bool TryReadVectorArray(byte[] raw, out List<Vector3> vectors)
        {
            vectors = new List<Vector3>();
            if (raw == null || raw.Length < 5 || raw[0] != 1) return false;
            int count = BitConverter.ToInt32(raw, 1);
            if (count < 0 || count > MaxPoints || raw.Length != 5 + count * 12) return false;
            int offset = 5;
            for (int i = 0; i < count; i++, offset += 12)
            {
                float x = BitConverter.ToSingle(raw, offset);
                float y = BitConverter.ToSingle(raw, offset + 4);
                float z = BitConverter.ToSingle(raw, offset + 8);
                if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))
                {
                    vectors.Clear();
                    return false;
                }
                vectors.Add(new Vector3(x, y, z));
            }
            return true;
        }

        static Vector3[] AddZone(float[] m, List<Vector3> local, List<Vector3> fill, List<Vector3> edges)
        {
            var poly = new Vector3[local.Count];
            int n = 0;
            for (int i = 0; i < local.Count; i++)
            {
                Vector3 r = Place(m, local[i]);
                if (n > 0 && (r - poly[n - 1]).LengthSquared() < 1f) continue;
                poly[n++] = r;
            }
            if (n < 3) return Array.Empty<Vector3>();
            if (n != poly.Length) Array.Resize(ref poly, n);
            for (int i = 0; i < n; i++)
            {
                edges.Add(poly[i]);
                edges.Add(poly[(i + 1) % n]);
            }
            Triangulate(poly, fill);
            return poly;
        }

        static void AddPath(float[] m, List<Vector3> local, List<Vector3> paths)
        {
            Vector3 prev = default;
            bool has = false;
            for (int i = 0; i < local.Count; i++)
            {
                Vector3 r = Place(m, local[i]);
                if (has && (r - prev).LengthSquared() > 1f)
                {
                    paths.Add(prev);
                    paths.Add(r);
                }
                prev = r;
                has = true;
            }
        }

        static string HexGuid(byte[] d, int at)
        {
            var sb = new StringBuilder(32);
            for (int i = 0; i < 16; i++) sb.Append(d[at + i].ToString("X2"));
            return sb.ToString();
        }

        static Vector3 Place(float[] w, Vector3 local)
        {
            var fm = new Matrix4x4(w[0], w[1], w[2], w[3], w[4], w[5], w[6], w[7], w[8], w[9], w[10], w[11], w[12], w[13], w[14], w[15]);
            Vector3 world = Vector3.Transform(local, fm);
            Vector3 r = GenomeCoords.FileToRender(world.X, world.Y, world.Z);
            r.Z += Lift;
            return r;
        }

        static void Triangulate(Vector3[] poly, List<Vector3> fill)
        {
            int n = poly.Length;
            if (n < 3 || n > MaxPoints) return;
            double area = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = poly[i];
                Vector3 q = poly[(i + 1) % n];
                area += (double)p.X * q.Y - (double)q.X * p.Y;
            }
            var idx = new List<int>(n);
            if (area < 0) { for (int i = n - 1; i >= 0; i--) idx.Add(i); }
            else { for (int i = 0; i < n; i++) idx.Add(i); }
            int guard = n * n;
            while (idx.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                int c = idx.Count;
                for (int i = 0; i < c; i++)
                {
                    int i0 = idx[(i + c - 1) % c];
                    int i1 = idx[i];
                    int i2 = idx[(i + 1) % c];
                    if (!Ear(poly, idx, i0, i1, i2)) continue;
                    AddBoth(fill, poly[i0], poly[i1], poly[i2]);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3)
                AddBoth(fill, poly[idx[0]], poly[idx[1]], poly[idx[2]]);
            else if (idx.Count > 3)
            {
                int i0 = idx[0];
                for (int i = 1; i < idx.Count - 1; i++)
                    AddBoth(fill, poly[i0], poly[idx[i]], poly[idx[i + 1]]);
            }
        }

        static bool Ear(Vector3[] poly, List<int> idx, int i0, int i1, int i2)
        {
            Vector3 a = poly[i0], b = poly[i1], c = poly[i2];
            if (Cross(a, b, c) <= 0.5f) return false;
            for (int k = 0; k < idx.Count; k++)
            {
                int j = idx[k];
                if (j == i0 || j == i1 || j == i2) continue;
                if (Inside(poly[j], a, b, c)) return false;
            }
            return true;
        }

        static float Cross(Vector3 a, Vector3 b, Vector3 c)
        {
            return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        }

        static bool Inside(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float c0 = Cross(a, b, p);
            float c1 = Cross(b, c, p);
            float c2 = Cross(c, a, p);
            return c0 > 0.5f && c1 > 0.5f && c2 > 0.5f;
        }

        static void AddBoth(List<Vector3> fill, Vector3 a, Vector3 b, Vector3 c)
        {
            if (!Ok(a) || !Ok(b) || !Ok(c)) return;
            fill.Add(a); fill.Add(b); fill.Add(c);
            fill.Add(a); fill.Add(c); fill.Add(b);
        }

        static bool Ok(Vector3 v)
        {
            return float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z)
                && Math.Abs(v.X) < 2000000f && Math.Abs(v.Y) < 2000000f && Math.Abs(v.Z) < 2000000f;
        }

        static void ReadVecs(byte[] d, int pos, int size, List<Vector3> dst)
        {
            if (size < 5 || d[pos] != 1) return;
            int count = BitConverter.ToInt32(d, pos + 1);
            if (count <= 0 || count > MaxPoints || 5 + count * 12 > size) return;
            int o = pos + 5;
            for (int i = 0; i < count; i++)
            {
                float x = BitConverter.ToSingle(d, o);
                float y = BitConverter.ToSingle(d, o + 4);
                float z = BitConverter.ToSingle(d, o + 8);
                o += 12;
                if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) continue;
                dst.Add(new Vector3(x, y, z));
            }
        }

        static string[] ReadTable(byte[] d, int off)
        {
            try
            {
                if (off < 0 || off + 9 > d.Length) return Array.Empty<string>();
                if (BitConverter.ToUInt32(d, off) != 0xDEADBEEFu) return Array.Empty<string>();
                int p = off + 4;
                if (d[p++] == 0) return Array.Empty<string>();
                int n = BitConverter.ToInt32(d, p); p += 4;
                if (n < 0 || n > 500000) return Array.Empty<string>();
                var t = new string[n];
                var enc = Encoding.Latin1;
                for (int i = 0; i < n; i++)
                {
                    int len = d[p] | (d[p + 1] << 8); p += 2;
                    if (len < 0 || p + len > d.Length) { t[i] = ""; break; }
                    t[i] = enc.GetString(d, p, len);
                    p += len;
                }
                return t;
            }
            catch { return Array.Empty<string>(); }
        }

        static int IndexOf(byte[] data, byte[] needle)
        {
            int n = needle.Length;
            int last = data.Length - n;
            for (int i = 0; i <= last; i++)
            {
                if (data[i] != needle[0]) continue;
                int j = 1;
                for (; j < n; j++) if (data[i + j] != needle[j]) break;
                if (j == n) return i;
            }
            return -1;
        }

        static int U16(byte[] d, ref int p)
        {
            int v = d[p] | (d[p + 1] << 8);
            p += 2;
            return v;
        }
        static int I32(byte[] d, ref int p)
        {
            int v = BitConverter.ToInt32(d, p);
            p += 4;
            return v;
        }
        static uint U32(byte[] d, ref int p)
        {
            uint v = BitConverter.ToUInt32(d, p);
            p += 4;
            return v;
        }
        static float F32(byte[] d, ref int p)
        {
            float v = BitConverter.ToSingle(d, p);
            p += 4;
            return v;
        }
        static string Str(byte[] d, string[] table, ref int p)
        {
            int idx = U16(d, ref p);
            if ((uint)idx < (uint)table.Length) return table[idx] ?? "";
            return "";
        }
        static void SkipStr(byte[] d, ref int p) { U16(d, ref p); }

        public sealed class RoutineLink
        {
            public string Routine = "";
            public string Work = "";
            public string Relax = "";
            public string Sleep = "";
            public int WorkAt = -1;
            public int RelaxAt = -1;
            public int SleepAt = -1;
        }

        /// <summary>gCNavigation_PS point ids for each entity GUID. Large layers such as SysDyn are read too; the caller caches the result.</summary>
        public static Dictionary<string, RoutineLink> ReadRoutines(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length < 64)
                    return new Dictionary<string, RoutineLink>(StringComparer.OrdinalIgnoreCase);
                return ReadRoutineBytes(File.ReadAllBytes(path));
            }
            catch
            {
                return new Dictionary<string, RoutineLink>(StringComparer.OrdinalIgnoreCase);
            }
        }

        /// <summary>Writes replacement WorkingPoint / RelaxingPoint / SleepingPoint GUIDs. An empty hex leaves that property. Returns how many 16-byte ids changed.</summary>
        public static int ApplyPointBinds(byte[] d, string entityGuid, string work, string relax, string sleep)
        {
            entityGuid = OnlyHex(entityGuid);
            if (d == null || entityGuid.Length != 32) return 0;
            Dictionary<string, RoutineLink> map;
            try { map = ReadRoutineBytes(d); }
            catch { return 0; }
            if (!map.TryGetValue(entityGuid, out var link) || link == null) return 0;
            int n = 0;
            n += WritePoint(d, link.WorkAt, link.Work, work);
            n += WritePoint(d, link.RelaxAt, link.Relax, relax);
            n += WritePoint(d, link.SleepAt, link.Sleep, sleep);
            return n;
        }

        static Dictionary<string, RoutineLink> ReadRoutineBytes(byte[] d)
        {
            var map = new Dictionary<string, RoutineLink>(StringComparer.OrdinalIgnoreCase);
            if (d == null || d.Length < 22) return map;
            int tab = BitConverter.ToInt32(d, 10);
            string[] table = ReadTable(d, tab);
            if (table.Length == 0) return map;
            bool lrent = Encoding.ASCII.GetString(d, 14, 8) == "GENOMEDL";
            int p = lrent ? 22 : 14;
            if (p + 2 > d.Length || U16(d, ref p) != 0x53) return map;
            if (lrent && !SkipLrentHead(d, table, ref p)) return map;
            if (p + 4 > d.Length) return map;
            int nEnt = I32(d, ref p);
            if (nEnt < 0 || nEnt > 200000) return map;
            for (int ei = 0; ei < nEnt; ei++)
                if (!ReadRoutineEntity(d, table, lrent, ref p, map)) break;
            return map;
        }

        static int WritePoint(byte[] d, int at, string oldHex, string neuHex)
        {
            neuHex = OnlyHex(neuHex);
            if (neuHex.Length != 32 || at < 0 || at + 16 > d.Length) return 0;
            string cur = HexGuid(d, at);
            if (oldHex != null && oldHex.Length == 32 && !string.Equals(cur, oldHex, StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(cur, neuHex, StringComparison.OrdinalIgnoreCase)) return 0;
            var bytes = new byte[16];
            for (int i = 0; i < 16; i++)
            {
                int hi = HexNibble(neuHex[i * 2]);
                int lo = HexNibble(neuHex[i * 2 + 1]);
                if (hi < 0 || lo < 0) return 0;
                bytes[i] = (byte)((hi << 4) | lo);
            }
            Buffer.BlockCopy(bytes, 0, d, at, 16);
            return 1;
        }

        static string OnlyHex(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(32);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
                    sb.Append(char.ToUpperInvariant(c));
            }
            return sb.Length == 32 ? sb.ToString() : "";
        }

        static int HexNibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            return -1;
        }

        static bool SkipLrentHead(byte[] d, string[] table, ref int p)
        {
            if (p + 6 > d.Length) return false;
            p += 6;
            Str(d, table, ref p);
            if (p + 5 + 2 + 4 + 2 + 4 > d.Length) return false;
            p += 5;
            U16(d, ref p);
            U32(d, ref p);
            U16(d, ref p);
            int nprops = (int)U32(d, ref p);
            if (nprops < 0 || nprops > 4000) return false;
            for (int i = 0; i < nprops; i++)
            {
                Str(d, table, ref p);
                Str(d, table, ref p);
                if (p + 2 + 4 > d.Length) return false;
                U16(d, ref p);
                int sz = I32(d, ref p);
                if (sz < 0 || p + sz > d.Length) return false;
                p += sz;
            }
            if (p + 2 + 33 > d.Length) return false;
            U16(d, ref p);
            p += 33;
            return true;
        }

        static bool ReadRoutineEntity(byte[] d, string[] table, bool lrent, ref int p, Dictionary<string, RoutineLink> map)
        {
            if (lrent)
            {
                if (p + 5 > d.Length) return false;
                U16(d, ref p);
                U16(d, ref p);
                int creator = d[p++];
                if (creator != 0)
                {
                    if (p + 20 > d.Length) return false;
                    p += 20;
                }
            }
            else
            {
                if (p + 5 > d.Length) return false;
                int hc = d[p++];
                int dp = d[p++];
                p += 2;
                int hasC = d[p++];
                if (hasC != 0)
                {
                    if (p + 20 > d.Length) return false;
                    p += 20;
                }
                if (p + 84 > d.Length) return false;
                p += 84;
                if (!ReadRoutineCommon(d, table, ref p, map)) return false;
                if (hc != 0 && dp == 0)
                {
                    if (p + 20 > d.Length) return false;
                    p += 20;
                }
                return true;
            }
            return ReadRoutineCommon(d, table, ref p, map);
        }

        static bool ReadRoutineCommon(byte[] d, string[] table, ref int p, Dictionary<string, RoutineLink> map)
        {
            if (p + 2 > d.Length || U16(d, ref p) != 0x53) return false;
            if (p + 2 + 20 + 7 + 4 + 6 > d.Length) return false;
            U16(d, ref p);
            string guid = HexGuid(d, p);
            p += 20;
            p += 7;
            p += 4;
            p += 6;
            Str(d, table, ref p);
            if (p + 64 + 64 + 24 + 24 + 24 + 32 + 4 + 1 + 4 + 4 + 4 + 2 + 4 > d.Length) return false;
            p += 64;
            p += 64;
            p += 24;
            p += 24;
            p += 24;
            p += 32;
            p += 4; p += 1; p += 4; p += 4; p += 4; p += 2;
            int nc = I32(d, ref p);
            if (nc < 0 || nc > 2000) return false;
            RoutineLink link = null;
            for (int ci = 0; ci < nc; ci++)
            {
                if (p + 2 + 6 > d.Length) return false;
                p += 2;
                p += 6;
                string cn = Str(d, table, ref p);
                if (p + 5 + 2 + 4 > d.Length) return false;
                p += 5;
                p += 2;
                int body = (int)U32(d, ref p);
                int end = p + body;
                if (end < p || end > d.Length) return false;
                if (p + 2 + 4 > d.Length) return false;
                U16(d, ref p);
                int np = (int)U32(d, ref p);
                if (np < 0 || np > 4000) return false;
                bool nav = cn == "gCNavigation_PS";
                for (int pi = 0; pi < np; pi++)
                {
                    string pn = Str(d, table, ref p);
                    SkipStr(d, ref p);
                    if (p + 2 + 4 > d.Length) return false;
                    p += 2;
                    int sz = I32(d, ref p);
                    if (sz < 0 || p + sz > d.Length) return false;
                    if (nav && (pn == "WorkingPoint" || pn == "RelaxingPoint" || pn == "SleepingPoint") && sz >= 16)
                    {
                        link ??= new RoutineLink();
                        string id = HexGuid(d, p);
                        if (pn == "WorkingPoint") { link.Work = id; link.WorkAt = p; }
                        else if (pn == "RelaxingPoint") { link.Relax = id; link.RelaxAt = p; }
                        else { link.Sleep = id; link.SleepAt = p; }
                    }
                    else if (nav && pn == "Routine" && sz >= 2)
                    {
                        link ??= new RoutineLink();
                        int idx = d[p] | (d[p + 1] << 8);
                        if ((uint)idx < (uint)table.Length) link.Routine = table[idx] ?? "";
                    }
                    p += sz;
                }
                if (p + 2 > d.Length) return false;
                p += 2;
                p = end;
                if (p + 4 > d.Length || U32(d, ref p) != 0xDEADC0DEu) return false;
            }
            if (link != null && guid.Length == 32 && !map.ContainsKey(guid)) map[guid] = link;
            return true;
        }
    }
}
