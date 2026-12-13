using System;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats
{
    /// <summary>
    /// Little-endian cursor shared by the Genome file parsers.
    /// Format-specific string tables stay in the parsers; the byte reads do not.
    /// </summary>
    public class BinCursor
    {
        public readonly byte[] D;
        public int Pos;

        public BinCursor(byte[] data)
        {
            D = data ?? throw new ArgumentNullException(nameof(data));
        }

        public bool HasMagic(string magic)
        {
            if (magic == null || D.Length < magic.Length) return false;
            for (int i = 0; i < magic.Length; i++)
                if (D[i] != (byte)magic[i]) return false;
            return true;
        }

        public bool PeekMagic(string magic)
        {
            if (magic == null || Pos + magic.Length > D.Length) return false;
            for (int i = 0; i < magic.Length; i++)
                if (D[Pos + i] != (byte)magic[i]) return false;
            return true;
        }

        public virtual void Skip(int n) { Pos += n; }

        public void Seek(int p) { Pos = p; }

        public int U8() => D[Pos++] & 0xFF;

        public int U16()
        {
            int v = (D[Pos] & 0xFF) | ((D[Pos + 1] & 0xFF) << 8);
            Pos += 2;
            return v;
        }

        public int I16()
        {
            short v = (short)((D[Pos] & 0xFF) | (D[Pos + 1] << 8));
            Pos += 2;
            return v;
        }

        public int I32()
        {
            int v = (D[Pos] & 0xFF) | ((D[Pos + 1] & 0xFF) << 8) | ((D[Pos + 2] & 0xFF) << 16) | (D[Pos + 3] << 24);
            Pos += 4;
            return v;
        }

        public int PeekI32()
        {
            if (Pos + 4 > D.Length) return -1;
            return (D[Pos] & 0xFF) | ((D[Pos + 1] & 0xFF) << 8) | ((D[Pos + 2] & 0xFF) << 16) | (D[Pos + 3] << 24);
        }

        public uint U32()
        {
            uint v = (uint)(D[Pos] & 0xFF) | ((uint)(D[Pos + 1] & 0xFF) << 8) | ((uint)(D[Pos + 2] & 0xFF) << 16) | ((uint)(D[Pos + 3] & 0xFF) << 24);
            Pos += 4;
            return v;
        }

        public long I64()
        {
            long v = BitConverter.ToInt64(D, Pos);
            Pos += 8;
            return v;
        }

        public float F32()
        {
            float f = BitConverter.ToSingle(D, Pos);
            Pos += 4;
            return f;
        }

        public string Latin1(int len)
        {
            if (len <= 0) return string.Empty;
            if (Pos + len > D.Length) { Pos = D.Length; return string.Empty; }
            string s = Encoding.Latin1.GetString(D, Pos, len);
            Pos += len;
            return s;
        }
    }
}
