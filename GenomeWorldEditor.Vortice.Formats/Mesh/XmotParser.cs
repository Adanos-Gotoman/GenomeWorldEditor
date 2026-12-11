using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>Pure-data .xmot parser. Supports G3 GENOMFLE/LMA motion (Android port) and legacy Risen1 format.</summary>
    public sealed class XmotData
    {
        public string SourceName = string.Empty;
        public string FileExt = string.Empty;
        public string MotionClass = string.Empty;
        public string EditorName = string.Empty;
        public string WorkPath = string.Empty;
        public string WorkDate = string.Empty;
        public float Duration;
        public float KeyStep;
        public readonly List<Joint> Joints = new List<Joint>();
        public readonly List<string> Log = new List<string>();

        public sealed class Joint
        {
            public string Name = string.Empty;
            public uint Type;
            public readonly List<Key4> ParentKeys = new List<Key4>();
            public readonly List<Key5> ChildKeys = new List<Key5>();
            public readonly List<Key5> Keys03 = new List<Key5>();
            public readonly List<Key5> Keys04 = new List<Key5>();
        }
        public sealed class Key4 { public Vector3 Pos; public float Time; }
        public sealed class Key5 { public Vector3 Pos; public float Quaternion; public float Time; }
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

        private static XmotData ParseG3(byte[] data, string sourceName, XmotData? res = null)
        {
            var g = new GenomeReader(data);
            if (!g.IsGenomFile()) throw new ArgumentException("not a GENOMFLE resource");
            res ??= new XmotData { SourceName = sourceName ?? "", FileExt = "xmot", MotionClass = "G3 Motion" };
            res.SourceName = sourceName ?? "";
            void L(string m) { try { res.Log.Add(m); } catch { } }

            L($"ParseG3: bytes={data.Length} name={sourceName}");
            int version = g.ReadU16();
            uint resourceSize = (uint)g.ReadU32();
            float priority = g.ReadFloat();
            long nativeFileTime = ReadI64(g);
            int nativeFileSize = g.ReadInt();
            long secondFileTime = version >= 3 ? ReadI64(g) : nativeFileTime;
            L($"header: ver={version} resSize={resourceSize} prio={priority} nativeSize={nativeFileSize} nativeTime={nativeFileTime} secondTime={secondFileTime} pos={g.Pos}");

            // effects (v>=2)
            if (version >= 2)
            {
                int n = g.ReadU16();
                L($"effects: count={n} pos={g.Pos}");
                for (int i = 0; i < n; i++)
                {
                    int frame = g.ReadU16();
                    string en = ReadS32(g);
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
            var tracks = new List<TrackTmp>();
            while (g.Pos < end)
            {
                int id = g.ReadInt();
                int csize = g.ReadInt();
                int cver = g.ReadInt();
                long cend = g.Pos + csize;
                L($"chunk: id={id} ver={cver} size={csize} pos={g.Pos} end={cend}");
                if (cend > end) throw new ArgumentException("chunk " + id + " runs past motion");

                if (id == 1 && cver == 3)
                {
                    var posePos = ReadV3(g); var poseRot = ReadQ4(g); var poseScale = ReadV3(g);
                    var bindPos = ReadV3(g); var bindRot = ReadQ4(g); var bindScale = ReadV3(g);
                    string node = ReadS32(g);
                    int nodeIdx = g.LastStringIdx;
                    cur = new XmotData.Joint { Name = node, Type = 0 };
                    // store bind/pose as initial keys for display
                    cur.ParentKeys.Add(new XmotData.Key4 { Pos = new Vector3(posePos.X, posePos.Y, posePos.Z), Time = 0 });
                    cur.ChildKeys.Add(new XmotData.Key5 { Pos = new Vector3(bindPos.X, bindPos.Y, bindPos.Z), Quaternion = bindRot.W, Time = 0 });
                    res.Joints.Add(cur);
                    tracks.Add(new TrackTmp { Node = node, PosePos = posePos, PoseRot = poseRot, PoseScale = poseScale });
                    L($"  LMA_CHUNK_POSE node='{node}' idx={nodeIdx} posePos=({posePos.X:0.###},{posePos.Y:0.###},{posePos.Z:0.###}) poseRot=({poseRot.X:0.###},{poseRot.Y:0.###},{poseRot.Z:0.###},{poseRot.W:0.###}) poseScale=({poseScale.X:0.###},{poseScale.Y:0.###},{poseScale.Z:0.###}) bindPos=({bindPos.X:0.###},{bindPos.Y:0.###},{bindPos.Z:0.###})");
                }
                else if (id == 2 && cver == 1)
                {
                    if (cur == null) throw new ArgumentException("key track before any motion part");
                    int n = g.ReadInt();
                    char interp = (char)g.ReadByte();
                    char kind = (char)g.ReadByte();
                    g.ReadU16();
                    L($"  LMA_CHUNK_KEYTRACK node='{cur.Name}' kind={kind} interp={interp} keys={n}");
                    if (kind == 'R')
                    {
                        for (int i = 0; i < n; i++)
                        {
                            float t = g.ReadFloat();
                            var q = ReadQ4(g);
                            cur.Keys04.Add(new XmotData.Key5 { Pos = new Vector3(q.X, q.Y, q.Z), Quaternion = q.W, Time = t });
                        }
                    }
                    else if (kind == 'P' || kind == 'S')
                    {
                        for (int i = 0; i < n; i++)
                        {
                            float t = g.ReadFloat();
                            var v = ReadV3(g);
                            var k = new XmotData.Key5 { Pos = new Vector3(v.X, v.Y, v.Z), Quaternion = 0, Time = t };
                            if (kind == 'P') cur.ChildKeys.Add(k); else cur.Keys03.Add(k);
                        }
                    }
                    else throw new ArgumentException("key track kind '" + kind + "'");
                }
                else
                {
                    L($"  skip unknown chunk id={id} ver={cver} size={csize}");
                }

                if (g.Pos != cend) {
                    int left = (int)cend - g.Pos;
                    int dumpN = Math.Min(left, 64);
                    var sb = new System.Text.StringBuilder();
                    for (int bi=0; bi<dumpN; bi++) sb.Append(g.Data[g.Pos+bi].ToString("X2")).Append(' ');
                    L($"  leftover {left} bytes: {sb}");
                    // also try to interpret as floats/ints
                    try {
                        var sb2 = new System.Text.StringBuilder();
                        int fp = g.Pos;
                        for (int fi=0; fi+4<=left && fi<32; fi+=4) { float fv = BitConverter.ToSingle(g.Data, fp+fi); int iv = BitConverter.ToInt32(g.Data, fp+fi); sb2.Append($"[f={fv:0.###} i={iv}] "); }
                        L($"  leftover as vals: {sb2}");
                    } catch { }
                    L($"  seek to chunk end {cend} (was {g.Pos})");
                    g.Seek((int)cend);
                }
            }

            // duration/keyStep
            float dur = 0f;
            foreach (var j in res.Joints)
            {
                foreach (var k in j.ParentKeys) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.ChildKeys) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.Keys03) if (k.Time > dur) dur = k.Time;
                foreach (var k in j.Keys04) if (k.Time > dur) dur = k.Time;
            }
            res.Duration = dur;
            res.KeyStep = 1f / 30f;
            res.MotionClass = "G3 Motion (LMA 1.1)";
            L($"done: joints={res.Joints.Count} duration={res.Duration:0.###}s tracks={tracks.Count}");
            return res;
        }

        private sealed class TrackTmp { public string Node=""; public V3 PosePos=new V3(0,0,0); public Q4 PoseRot=new Q4(0,0,0,1); public V3 PoseScale=new V3(1,1,1); }

        private static XmotData ParseLegacy(byte[] data, string sourceName)
        {
            using (var ms = new MemoryStream(data ?? Array.Empty<byte>(), false))
            using (var br = new BinaryReader(ms))
            {
                var r = new R(br);
                var res = new XmotData { SourceName = sourceName ?? "" };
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
                return res;
            }
        }

        private static void ReadXmotHeader(R r, XmotData res)
        {
            r.U16(); r.U8(); r.U16(); r.U8();
            res.MotionClass = r.Str16();
            r.U8();
            r.U16();
            r.U16(); r.U16();
            r.U32();
            r.U16();
            uint numberEffects = r.U32();
            r.Str16();
            r.Str16();
            r.U16();
            r.U32();
            r.U8();
            uint nEff = r.U32();
            if (nEff > 0) { for (int i = 0; i < nEff; i++) { r.U16(); r.Str16(); } r.U16(); }
            else { r.U16(); }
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

        private struct V3 { public float X,Y,Z; public V3(float x,float y,float z){X=x;Y=y;Z=z;} }
        private struct Q4 { public float X,Y,Z,W; public Q4(float x,float y,float z,float w){X=x;Y=y;Z=z;W=w;} }
        private static V3 ReadV3(GenomeReader g) => new V3(g.ReadFloat(), g.ReadFloat(), g.ReadFloat());
        private static Q4 ReadQ4(GenomeReader g) => new Q4(g.ReadFloat(), g.ReadFloat(), g.ReadFloat(), g.ReadFloat());
        private static string ReadS32(GenomeReader g)
        {
            // GENOMFLE resources store strings in string table (U16 index).
            if (g.IsGenomFile())
                return g.ReadString();
            int n = g.ReadInt();
            if (n < 0 || n > 1_000_000) throw new ArgumentException("string length " + n);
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
            public Vector3 V3() => new Vector3(F32(), F32(), F32());
        }
    }
}
