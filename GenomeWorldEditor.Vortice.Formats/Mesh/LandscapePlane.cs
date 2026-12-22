using System;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// Flat landscape cell as eCResourceMeshComplex_PS (.xcmsh).
    /// Vertices stay in file space: X east, Y altitude, Z north.
    /// XmshParser swaps Y and Z when the editor reads the file.
    /// The envelope matches the Varant cell the game already draws: property system 83,
    /// class version 35, resource version 30, element version 5, FVF 0x4d2, ten streams.
    /// Stream 12 is the tiling UV. Streams 15, 18 and 21 are the extra UV sets that cell carries.
    /// The default square is the 80 m cell the game drew: X/Z -4000..4000 cm, file -Y winding.
    /// </summary>
    public static class LandscapePlane
    {
        /// <summary>Half of the square, in centimeters. 4000 is the 80 m floor confirmed in the game.</summary>
        public const float DefaultHalfCm = 4000f;

        public const string GroundMaterial = "G3_Architecture_GroundPlates_02_Diffuse_01_Z.xshmat";

        public static void Write(string path, float halfCm = DefaultHalfCm, float altitudeCm = 0f)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path");
            if (!(halfCm > 1f) || float.IsNaN(halfCm) || float.IsInfinity(halfCm))
                throw new ArgumentOutOfRangeException(nameof(halfCm));
            if (float.IsNaN(altitudeCm) || float.IsInfinity(altitudeCm))
                throw new ArgumentOutOfRangeException(nameof(altitudeCm));
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, Build(halfCm, altitudeCm));
        }

        public static byte[] Build(float halfCm, float altitudeCm)
        {
            byte[] element = BuildElement(halfCm, altitudeCm);
            var payload = new Buf();
            payload.U16(1);
            payload.U8(1);
            payload.U16(1);
            payload.U8(1);
            payload.U16(0);
            payload.U16(1);
            payload.U8(1);
            payload.U16(83);
            payload.U16(83);
            int sizeAt = payload.Count;
            payload.U32(0);
            payload.U16(30);
            payload.U32(2);
            WriteProp(payload, 1, 2, Box(halfCm, altitudeCm));
            WriteProp(payload, 3, 4, payload.TakeFloat(0f));
            payload.U16(35);
            payload.U16(30);
            payload.U32((uint)element.Length);
            payload.F(0f);
            payload.I32(1);
            payload.Bytes(element);
            payload.PatchU32(sizeAt, (uint)(payload.Count - sizeAt - 4));

            string[] strings =
            {
                "eCResourceMeshComplex_PS",
                "BoundingBox",
                "bCBox",
                "ResourcePriority",
                "float",
                GroundMaterial
            };
            var table = new Buf();
            table.U32(0xDEADBEEF);
            table.U8(1);
            table.I32(strings.Length);
            for (int i = 0; i < strings.Length; i++)
            {
                byte[] raw = Encoding.Latin1.GetBytes(strings[i]);
                table.U16(raw.Length);
                table.Bytes(raw);
            }

            var file = new Buf();
            file.Bytes(Encoding.ASCII.GetBytes("GENOMFLE"));
            file.U16(1);
            file.U32((uint)(14 + payload.Count));
            file.Bytes(payload.ToArray());
            file.Bytes(table.ToArray());
            return file.ToArray();
        }

        static void WriteProp(Buf payload, int name, int type, byte[] value)
        {
            payload.U16(name);
            payload.U16(type);
            payload.U16(30);
            payload.I32(value.Length);
            payload.Bytes(value);
        }

        static byte[] Box(float halfCm, float altitudeCm)
        {
            var b = new Buf();
            b.F(-halfCm); b.F(altitudeCm - 1f); b.F(-halfCm);
            b.F(halfCm); b.F(altitudeCm + 1f); b.F(halfCm);
            return b.ToArray();
        }

        static byte[] BuildElement(float halfCm, float altitudeCm)
        {
            float y = altitudeCm;
            // Ten-metre tiles keep a vertex in frame. Two triangles across the square
            // leave every corner outside the view.
            const float tileCm = 1000f;
            int cells = (int)Math.Round((halfCm * 2f) / tileCm);
            if (cells < 1) cells = 1;
            int side = cells + 1;
            float step = (halfCm * 2f) / cells;
            int verts = side * side;
            float[] xyz = new float[verts * 3];
            for (int iz = 0; iz < side; iz++)
            {
                for (int ix = 0; ix < side; ix++)
                {
                    int v = (iz * side + ix) * 3;
                    xyz[v] = -halfCm + ix * step;
                    xyz[v + 1] = y;
                    xyz[v + 2] = -halfCm + iz * step;
                }
            }
            int[] idx = new int[cells * cells * 6];
            int t = 0;
            for (int iz = 0; iz < cells; iz++)
            {
                for (int ix = 0; ix < cells; ix++)
                {
                    int a = iz * side + ix;
                    int b = a + 1;
                    int c = a + side;
                    int d = c + 1;
                    // File -Y, the winding of the floor the game already drew.
                    idx[t++] = a; idx[t++] = b; idx[t++] = c;
                    idx[t++] = b; idx[t++] = d; idx[t++] = c;
                }
            }

            var e = new Buf();
            e.U16(5);
            e.U32(0x4d2);
            e.Bytes(Box(halfCm, altitudeCm));
            int hintAt = e.Count;
            e.U32(0);
            e.U16(5);
            e.I32(10);
            StreamU32(e, 0, idx);
            StreamUv(e, 15, xyz, halfCm, false);
            StreamUv(e, 12, xyz, halfCm, true);
            StreamColor(e, 5, xyz.Length / 3, 0xFD000000);
            StreamColor(e, 4, xyz.Length / 3, 0xFFFFFFFF);
            StreamVec3(e, 3, xyz.Length / 3, 0f, 1f, 0f);
            StreamVec3(e, 1, xyz);
            StreamUv(e, 21, xyz, halfCm, false);
            StreamUv(e, 18, xyz, halfCm, true);
            StreamVec3(e, 64, xyz.Length / 3, 1f, 0f, 0f);
            EmptyArray(e);
            EmptyArray(e);
            EmptyArray(e);
            // Charts of the confirmed cell. Radius covers the corners. Count is the triangle count.
            float radius = (float)(Math.Sqrt(halfCm * halfCm * 2.0) + 50.0);
            e.I32(5);
            WriteChart(e, radius, 0f, y, 0f, 0, idx.Length / 3);
            WriteChart(e, 0f, 0f, 0f, 0f, 0, 2);
            WriteChart(e, 0f, 0f, 0f, 0f, 0, 1);
            WriteChart(e, radius * 0.5f, 0f, 0f, 0f, 0, 1);
            WriteChart(e, radius * 0.5f, 0f, 0f, 0f, 1, 1);
            e.U8(1);
            e.I32(idx.Length / 3);
            for (int tri = 0; tri < idx.Length / 3; tri++) e.U32((uint)tri);
            e.PatchU32(hintAt, (uint)e.Count);
            return e.ToArray();
        }

        static void WriteChart(Buf e, float a, float b, float c, float d, int i0, int i1)
        {
            e.F(a); e.F(b); e.F(c); e.F(d);
            e.I32(i0); e.I32(i1);
        }

        static void EmptyArray(Buf e)
        {
            e.U8(1);
            e.I32(0);
        }

        static void StreamU32(Buf e, int type, int[] values)
        {
            e.I32(type);
            e.U16(1);
            e.U8(1);
            e.I32(values.Length);
            for (int i = 0; i < values.Length; i++) e.U32((uint)values[i]);
        }

        static void StreamUv(Buf e, int type, float[] xyz, float halfCm, bool tile)
        {
            int n = xyz.Length / 3;
            e.I32(type);
            e.U16(1);
            e.U8(1);
            e.I32(n);
            float span = halfCm * 2f;
            for (int i = 0; i < n; i++)
            {
                float x = xyz[i * 3];
                float z = xyz[i * 3 + 2];
                if (tile)
                {
                    e.F(x / 100f);
                    e.F(z / 100f);
                }
                else
                {
                    e.F((x + halfCm) / span);
                    e.F((z + halfCm) / span);
                }
            }
        }

        static void StreamColor(Buf e, int type, int count, uint packed)
        {
            e.I32(type);
            e.U16(1);
            e.U8(1);
            e.I32(count);
            for (int i = 0; i < count; i++) e.U32(packed);
        }

        static void StreamVec3(Buf e, int type, int count, float x, float y, float z)
        {
            e.I32(type);
            e.U16(1);
            e.U8(1);
            e.I32(count);
            for (int i = 0; i < count; i++)
            {
                e.F(x); e.F(y); e.F(z);
            }
        }

        static void StreamVec3(Buf e, int type, float[] xyz)
        {
            e.I32(type);
            e.U16(1);
            e.U8(1);
            e.I32(xyz.Length / 3);
            for (int i = 0; i < xyz.Length; i++) e.F(xyz[i]);
        }

        sealed class Buf
        {
            readonly System.Collections.Generic.List<byte> _b = new System.Collections.Generic.List<byte>();
            public int Count => _b.Count;
            public void U8(int v) { _b.Add((byte)v); }
            public void U16(int v) { _b.Add((byte)v); _b.Add((byte)(v >> 8)); }
            public void U32(uint v)
            {
                _b.Add((byte)v);
                _b.Add((byte)(v >> 8));
                _b.Add((byte)(v >> 16));
                _b.Add((byte)(v >> 24));
            }
            public void I32(int v) { U32(unchecked((uint)v)); }
            public void F(float v) { I32(BitConverter.SingleToInt32Bits(v)); }
            public void Bytes(byte[] raw)
            {
                for (int i = 0; i < raw.Length; i++) _b.Add(raw[i]);
            }
            public byte[] TakeFloat(float v)
            {
                var one = new Buf();
                one.F(v);
                return one.ToArray();
            }
            public void PatchU32(int at, uint v)
            {
                _b[at] = (byte)v;
                _b[at + 1] = (byte)(v >> 8);
                _b[at + 2] = (byte)(v >> 16);
                _b[at + 3] = (byte)(v >> 24);
            }
            public byte[] ToArray() { return _b.ToArray(); }
        }
    }
}
