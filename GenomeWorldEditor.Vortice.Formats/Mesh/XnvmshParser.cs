using System;
using System.IO;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// Reads a Gothic 3 cooked triangle mesh (.xnvmsh, GENOMFLE or a raw NXS).
    /// PhysX stores the cook at 1/100 of the xcmsh centimetres. Positions are multiplied
    /// by 100, then swapped the same way as <see cref="XmshParser"/> so the two overlays match.
    /// </summary>
    public static class XnvmshParser
    {
        public const float ToCentimetres = 100f;

        public static XmshData Parse(string path)
        {
            return Parse(File.ReadAllBytes(path));
        }

        public static XmshData Parse(byte[] data)
        {
            if (data == null || data.Length < 48) throw new InvalidDataException("xnvmsh is empty");
            int nxs = FindMesh(data);
            if (nxs < 0) throw new InvalidDataException("xnvmsh has no NXS triangle cook");
            int nv = ReadI32(data, nxs + 28);
            int nt = ReadI32(data, nxs + 32);
            if (nv < 1 || nv > 500000 || nt < 1 || nt > 1000000)
                throw new InvalidDataException("xnvmsh vertex or triangle count is unusable");

            int vertAt = nxs + 36;
            long vertBytes = (long)nv * 12L;
            int width = nv <= 255 ? 1 : (nv <= 65535 ? 2 : 4);
            long indexBytes = (long)nt * 3L * width;
            if ((long)vertAt + vertBytes + indexBytes > data.Length)
                throw new InvalidDataException("xnvmsh cook is truncated");

            var sub = new XmshData.SubMesh();
            sub.MaterialName = "Collision";
            int p = vertAt;
            for (int v = 0; v < nv; v++)
            {
                float x = BitConverter.ToSingle(data, p) * ToCentimetres;
                float y = BitConverter.ToSingle(data, p + 4) * ToCentimetres;
                float z = BitConverter.ToSingle(data, p + 8) * ToCentimetres;
                p += 12;
                sub.Positions.Add(x);
                sub.Positions.Add(z);
                sub.Positions.Add(y);
            }

            int indexAt = vertAt + (int)vertBytes;
            for (int t = 0; t < nt; t++)
            {
                int a = ReadIndex(data, indexAt, width); indexAt += width;
                int b = ReadIndex(data, indexAt, width); indexAt += width;
                int c = ReadIndex(data, indexAt, width); indexAt += width;
                if ((uint)a >= (uint)nv || (uint)b >= (uint)nv || (uint)c >= (uint)nv)
                    throw new InvalidDataException("xnvmsh triangle index is outside the vertex list");
                sub.Indices.Add((uint)a);
                sub.Indices.Add((uint)b);
                sub.Indices.Add((uint)c);
            }

            var mesh = new XmshData();
            mesh.SubMeshes.Add(sub);
            return mesh;
        }

        private static int FindMesh(byte[] data)
        {
            int last = data.Length - 8;
            for (int i = 0; i <= last; i++)
            {
                if (data[i] == (byte)'N' && data[i + 1] == (byte)'X' && data[i + 2] == (byte)'S' && data[i + 3] == 1
                    && data[i + 4] == (byte)'M' && data[i + 5] == (byte)'E' && data[i + 6] == (byte)'S' && data[i + 7] == (byte)'H')
                    return i;
            }
            return -1;
        }

        private static int ReadI32(byte[] data, int offset)
        {
            if (offset < 0 || offset + 4 > data.Length) throw new InvalidDataException("xnvmsh header is truncated");
            return BitConverter.ToInt32(data, offset);
        }

        private static int ReadIndex(byte[] data, int offset, int width)
        {
            if (width == 1) return data[offset];
            if (width == 2) return BitConverter.ToUInt16(data, offset);
            return BitConverter.ToInt32(data, offset);
        }
    }
}
