using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>Port of android g3.xcmsh.Xmot parser (.xmot = eCResourceAnimationMotion_PS, GENOMFLE + LMA).</summary>
    public sealed class XmotData
    {
        public string SourceName = string.Empty;
        public string FileExt = string.Empty;
        public string MotionClass = string.Empty;
        public string EditorName = string.Empty;
        public string WorkPath = string.Empty;
        public string WorkDate = string.Empty;
        public float Duration;
        public float KeyStep = 1f / 30f;
        public readonly List<Joint> Joints = new List<Joint>();
        public readonly List<string> Log = new List<string>();

        public sealed class Joint
        {
            public string Name = string.Empty;
            public uint Type;
            // legacy/compat
            public readonly List<Key4> ParentKeys = new List<Key4>();
            public readonly List<Key5> ChildKeys = new List<Key5>();
            public readonly List<Key5> Keys03 = new List<Key5>();
            public readonly List<Key5> Keys04 = new List<Key5>();

            // G3 motion (ported from android Xmot.MotionTrack)
            public Vector3 PosePosition = Vector3.Zero;
            public Vector3 PoseScale = Vector3.One;
            public Vector3 BindPosition = Vector3.Zero;
            public Vector3 BindScale = Vector3.One;
            public Quaternion PoseRotation = Quaternion.Identity;
            public Quaternion BindRotation = Quaternion.Identity;
            public readonly List<VecKey> PositionKeys = new();
            public readonly List<QuatKey> RotationKeys = new();
            public readonly List<VecKey> ScaleKeys = new();
            public char PositionInterp = 'L', RotationInterp = 'L', ScaleInterp = 'L';

            public Vector3 SamplePosition(float t) => SampleVec(PositionKeys, t, PosePosition);
            public Vector3 SampleScale(float t) => SampleVec(ScaleKeys, t, PoseScale);
            public Quaternion SampleRotation(float t)
            {
                if (RotationKeys.Count == 0) return PoseRotation;
                if (t <= RotationKeys[0].Time) return RotationKeys[0].Value;
                if (t >= RotationKeys[RotationKeys.Count - 1].Time) return RotationKeys[RotationKeys.Count - 1].Value;
                int i = FindKeyIndex(RotationKeys.Count, j => RotationKeys[j].Time, t);
                float f = (t - RotationKeys[i].Time) / Math.Max(1e-9f, RotationKeys[i + 1].Time - RotationKeys[i].Time);
                return QuaternionNormalizeSafe(Quaternion.Slerp(RotationKeys[i].Value, RotationKeys[i + 1].Value, f));
            }
            static Vector3 SampleVec(List<VecKey> k, float t, Vector3 def)
            {
                if (k.Count == 0) return def;
                if (t <= k[0].Time) return k[0].Value;
                if (t >= k[k.Count - 1].Time) return k[k.Count - 1].Value;
                int i = FindKeyIndex(k.Count, j => k[j].Time, t);
                float f = (t - k[i].Time) / Math.Max(1e-9f, k[i + 1].Time - k[i].Time);
                return Vector3.Lerp(k[i].Value, k[i + 1].Value, f);
            }
            static int FindKeyIndex(int n, Func<int,float> timeAt, float t)
            {
                int lo = 0, hi = n - 1;
                while (hi - lo > 1) { int m = (lo + hi) >> 1; if (timeAt(m) <= t) lo = m; else hi = m; }
                return lo;
            }
            static Quaternion QuaternionNormalizeSafe(Quaternion q) { float l = q.Length(); return l > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity; }
        }
        public sealed class Key4 { public Vector3 Pos; public float Time; }
        public sealed class Key5 { public Vector3 Pos; public float Quaternion; public float Time; }
        public sealed class VecKey { public float Time; public Vector3 Value; public VecKey(float t, Vector3 v){Time=t;Value=v;} }
        public sealed class QuatKey { public float Time; public Quaternion Value; public QuatKey(float t, Quaternion v){Time=t;Value=v;} }
    }

    public static class XmotParser
    {
        public static XmotData Parse(string path) => Parse(File.ReadAllBytes(path), Path.GetFileName(path));
        public static XmotData Parse(byte[] data, string sourceName = "")
        {
            if (data != null && data.Length >= 8 && data[0]=='G' && data[1]=='E' && data[2]=='N' && data[3]=='O' && data[4]=='M' && data[5]=='F' && data[6]=='L' && data[7]=='E')
            {
                var res = new XmotData { SourceName = sourceName ?? "", FileExt = "xmot", MotionClass = "G3 Motion" };
                try { return ParseG3(data, sourceName, res); }
                catch (Exception ex) { try { ex.Data["xmotLog"] = res.Log.ToArray(); } catch { } throw; }
            }
            return ParseLegacy(data, sourceName);
        }

        private static XmotData ParseG3(byte[] data, string sourceName, XmotData res)
        {
            var g = new GenomeReader(data);
            if (!g.IsGenomFile()) throw new ArgumentException("not a GENOMFLE resource");
            res.SourceName = sourceName ?? "";
            void L(string m) { try { res.Log.Add(m); } catch { } }

            L($"ParseG3: bytes={data.Length} name={sourceName}");
            int version = g.ReadU16();
            long resourceSize = (long)g.ReadU32();
            float priority = g.ReadFloat();
            long nativeFileTime = ReadI64(g);
            int nativeFileSize = g.ReadInt();
            long secondFileTime = version >= 3 ? ReadI64(g) : nativeFileTime;
            L($"header: ver={version} resSize={resourceSize} prio={priority} nativeSize={nativeFileSize} nativeTime={nativeFileTime} secondTime={secondFileTime} pos={g.Pos}");

            if (version >= 2)
            {
                int n = g.ReadU16();
                L($"effects: count={n} pos={g.Pos}");
                for (int i = 0; i < n; i++)
                {
                    int frame = g.ReadU16();
                    string en = g.ReadString(); // effect names are string-table strings (like Java g.readString())
                    L($"effect[{i}]: frame={frame} name='{en}' pos={g.Pos}");
                }
            }

            int size = g.ReadInt();
            long end = g.Pos + size;
            string lma = Read4Ascii(g);
            L($"LMA tag='{lma}' size={size} end={end} pos={g.Pos}");
            if (lma != "LMA ") throw new ArgumentException("no LMA");
            int hi = g.ReadByte(); int lo = g.ReadByte();
            L($"LMA ver={hi}.{lo}");
            if (hi != 1 || lo != 1) throw new ArgumentException("LMA " + hi + "." + lo);
            int flag = g.ReadByte();
            L($"LMA flag={flag} (expect 0=motion)");
            if (flag != 0) throw new ArgumentException("LMA flagged as actor");

            XmotData.Joint? cur = null;
            while (g.Pos < end)
            {
                int id = g.ReadInt();
                int csize = g.ReadInt();
                int cver = g.ReadInt();
                long cend = g.Pos + csize;
                if (cend > end) throw new ArgumentException("chunk " + id + " runs past motion");
                L($"CHUNK id={id} csize={csize} cver={cver} cstart={g.Pos} cend={cend}");

                if (id == 1 && cver == 3)
                {
                    cur = new XmotData.Joint();
                    cur.PosePosition = ReadV3(g);
                    cur.PoseRotation = Normalize(ReadQ4(g));
                    cur.PoseScale = ReadV3(g);
                    cur.BindPosition = ReadV3(g);
                    cur.BindRotation = Normalize(ReadQ4(g));
                    cur.BindScale = ReadV3(g);
                    cur.Name = ReadS32(g); // raw inline string (4-byte len + bytes), like Java readS32()
                    res.Joints.Add(cur);
                    L($"MOTION_PART node='{cur.Name}' posePos={V3s(cur.PosePosition)} poseRot={Q4s(cur.PoseRotation)} poseScale={V3s(cur.PoseScale)} bindPos={V3s(cur.BindPosition)} bindRot={Q4s(cur.BindRotation)} bindScale={V3s(cur.BindScale)}");
                }
                else if (id == 2 && cver == 1)
                {
                    if (cur == null) throw new ArgumentException("key track before any motion part");
                    int n = g.ReadInt();
                    char interp = (char)g.ReadByte();
                    char kind = (char)g.ReadByte();
                    g.ReadU16();
                    if (kind == 'R')
                    {
                        for (int i = 0; i < n; i++)
                        {
                            float t = g.ReadFloat();
                            var q = ReadQ4(g);
                            float len = q.Length();
                            if (len < 1e-3f) q = i > 0 ? cur.RotationKeys[i - 1].Value : cur.PoseRotation;
                            else q = Quaternion.Normalize(q);
                            cur.RotationKeys.Add(new XmotData.QuatKey(t, q));
                            cur.Keys04.Add(new XmotData.Key5 { Pos = new Vector3(q.X, q.Y, q.Z), Quaternion = q.W, Time = t });
                        }
                        cur.RotationInterp = interp;
                    }
                    else if (kind == 'P' || kind == 'S')
                    {
                        for (int i = 0; i < n; i++)
                        {
                            float t = g.ReadFloat();
                            var v = ReadV3(g);
                            if (kind == 'P') { cur.PositionKeys.Add(new XmotData.VecKey(t, v)); cur.ChildKeys.Add(new XmotData.Key5 { Pos = v, Quaternion = 0, Time = t }); }
                            else { cur.ScaleKeys.Add(new XmotData.VecKey(t, v)); cur.Keys03.Add(new XmotData.Key5 { Pos = v, Quaternion = 0, Time = t }); }
                        }
                        if (kind == 'P') cur.PositionInterp = interp; else cur.ScaleInterp = interp;
                    }
                    else throw new ArgumentException("key track kind '" + kind + "'");
                    L($"KEY_TRACK node='{cur.Name}' n={n} interp='{interp}' kind='{kind}' pos={cur.PositionKeys.Count} rot={cur.RotationKeys.Count} scale={cur.ScaleKeys.Count}");
                }
                else throw new ArgumentException("chunk " + id + " v" + cver + " in motion");

                if (g.Pos != cend) throw new ArgumentException("chunk " + id + " size mismatch " + (g.Pos - cend));
            }

            if (g.Pos != end) throw new ArgumentException("motion ends at " + g.Pos + " LMA end " + end);

            float dur = 0;
            foreach (var j in res.Joints)
            {
                foreach (var k in j.PositionKeys) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.ScaleKeys) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.RotationKeys) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.ParentKeys) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.ChildKeys) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.Keys03) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.Keys04) if (k.Time > dur) dur = k.Time;
            }
            res.Duration = dur;
            res.KeyStep = 1f / 30f;
            res.MotionClass = "G3 Motion (LMA 1.1)";
            L($"SUMMARY tracks={res.Joints.Count} duration={res.Duration:0.###} keyStep={res.KeyStep:0.###} OPEN OK");
            return res;
        }

        private static XmotData ParseLegacy(byte[] data, string sourceName)
        {
            using (var ms = new MemoryStream(data ?? Array.Empty<byte>(), false))
            using (var br = new BinaryReader(ms))
            {
                var r = new R(br);
                var res = new XmotData { SourceName = sourceName ?? "", FileExt = "xmot", MotionClass = "Legacy" };
                uint resMagic = r.U32();
                uint resClass = r.U32();
                uint propOffset = r.U32();
                uint propLength = r.U32();
                uint dataOffset = r.U32();
                uint dataLength = r.U32();
                uint rawDateTime = r.U32();
                res.FileExt = r.Chars(8).TrimEnd('\0', ' ');

                r.Pos = (int)propOffset;
                ReadXmotHeader(r, res);
                r.Pos = (int)dataOffset;
                ReadBone3D(r, res);
                res.MotionClass = "Legacy eCResourceAnimationMotion_PS";
                return res;
            }
        }

        private static void ReadXmotHeader(R r, XmotData res)
        {
            uint version = r.U32();
            res.MotionClass = r.Str16();
            res.EditorName = r.Str16();
            res.WorkPath = r.Str16();
            res.WorkDate = r.Str16();
        }

        private static void ReadBone3D(R r, XmotData res)
        {
            int chunks = r.U16();
            for (int i = 0; i < chunks; i++)
            {
                uint type = r.U32();
                uint size = r.U32();
                long start = r.Pos;
                var joint = new XmotData.Joint { Type = type };
                uint nameLen = r.U32();
                joint.Name = r.Chars((int)nameLen);
                uint parentKeyCount = r.U32();
                for (int k = 0; k < parentKeyCount; k++) { var v = r.V3(); float t = r.F32(); joint.ParentKeys.Add(new XmotData.Key4 { Pos = v, Time = t }); }
                uint childKeyCount = r.U32();
                for (int k = 0; k < childKeyCount; k++) { var v = r.V3(); float q = r.F32(); float t = r.F32(); joint.ChildKeys.Add(new XmotData.Key5 { Pos = v, Quaternion = q, Time = t }); }
                uint key03Count = r.U32();
                for (int k = 0; k < key03Count; k++) { var v = r.V3(); float q = r.F32(); float t = r.F32(); joint.Keys03.Add(new XmotData.Key5 { Pos = v, Quaternion = q, Time = t }); }
                uint key04Count = r.U32();
                for (int k = 0; k < key04Count; k++) { var v = r.V3(); float q = r.F32(); float t = r.F32(); joint.Keys04.Add(new XmotData.Key5 { Pos = v, Quaternion = q, Time = t }); }
                res.Joints.Add(joint);
                r.Pos = (int)(start + size);
            }
        }

        private static Vector3 ReadV3(GenomeReader g) => new Vector3(g.ReadFloat(), g.ReadFloat(), g.ReadFloat());
        private static Quaternion ReadQ4(GenomeReader g) => new Quaternion(g.ReadFloat(), g.ReadFloat(), g.ReadFloat(), g.ReadFloat());
        private static Quaternion Normalize(Quaternion q) { float l = q.Length(); return l > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity; }
        private static string V3s(Vector3 v) => $"({v.X:0.###},{v.Y:0.###},{v.Z:0.###})";
        private static string Q4s(Quaternion q) => $"({q.X:0.###},{q.Y:0.###},{q.Z:0.###},{q.W:0.###})";

        // S32 = raw inline string: int32 length + bytes (Latin1). NOT string-table index.
        private static string ReadS32(GenomeReader g)
        {
            int n = g.ReadInt();
            if (n < 0 || n > 4096) throw new ArgumentException("string length " + n);
            byte[] b = new byte[n];
            for (int i = 0; i < n; i++) b[i] = (byte)g.ReadByte();
            return Encoding.Latin1.GetString(b);
        }

        private static long ReadI64(GenomeReader g)
        {
            uint lo = (uint)g.ReadU32();
            uint hi = (uint)g.ReadU32();
            return (long)(((ulong)hi << 32) | lo);
        }

        private static string Read4Ascii(GenomeReader g)
        {
            byte[] b = new byte[4]; for (int i=0;i<4;i++) b[i]=(byte)g.ReadByte();
            return Encoding.ASCII.GetString(b);
        }

        private sealed class R
        {
            private readonly BinaryReader _br;
            public R(BinaryReader br) { _br = br; }
            public int Pos { get => (int)_br.BaseStream.Position; set => _br.BaseStream.Position = value; }
            public byte U8() => _br.ReadByte();
            public ushort U16() => _br.ReadUInt16();
            public uint U32() => _br.ReadUInt32();
            public float F32() => _br.ReadSingle();
            public string Chars(int n) { if (n <= 0) return string.Empty; var b = _br.ReadBytes(n); return Encoding.GetEncoding(1252).GetString(b); }
            public string Str16() { ushort n = U16(); return Chars(n); }
            public Vector3 V3() => new Vector3(F32(), F32(), F32()); }
    }
}
