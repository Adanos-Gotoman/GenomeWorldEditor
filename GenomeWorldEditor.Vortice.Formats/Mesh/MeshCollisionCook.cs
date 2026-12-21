using System;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// Wraps a Mimicry triangle cook. Vertices were divided by 100 and the height-field axis is 0xFF.
    /// </summary>
    public static class MeshCollisionCook
    {
        public static void Wrap(string path, byte[] nxs)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path");
            if (nxs == null || nxs.Length < 16) throw new ArgumentException("nxs");
            int table = 72 + nxs.Length;
            int objSize = nxs.Length + 39;
            int inner = nxs.Length - 63;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(Encoding.ASCII.GetBytes("GENOMFLE"));
                bw.Write((ushort)1);
                bw.Write(table);
                bw.Write((ushort)1);
                bw.Write((byte)1);
                bw.Write((ushort)1);
                bw.Write((byte)1);
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((byte)0);
                bw.Write((ushort)0x53);
                bw.Write((ushort)0x53);
                bw.Write(objSize);
                bw.Write((ushort)0x1E);
                bw.Write(1);
                bw.Write((ushort)1);
                bw.Write((ushort)2);
                bw.Write((ushort)0x1E);
                bw.Write(4);
                bw.Write(0f);
                bw.Write((ushort)0x40);
                bw.Write((byte)0);
                bw.Write(0);
                bw.Write(1);
                bw.Write(inner);
                bw.Write(0);
                bw.Write(nxs);
                bw.Write(unchecked((int)0xDEADBEEF));
                bw.Write((byte)1);
                bw.Write(3);
                WriteStr(bw, "eCResourceCollisionMesh_PS");
                WriteStr(bw, "ResourcePriority");
                WriteStr(bw, "float");
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        static void WriteStr(BinaryWriter bw, string text)
        {
            byte[] raw = Encoding.ASCII.GetBytes(text);
            bw.Write((ushort)raw.Length);
            bw.Write(raw);
        }
    }
}