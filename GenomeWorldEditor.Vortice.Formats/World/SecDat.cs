using GenomeWorldEditor.Dx11.Formats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
/// <summary>.secdat/.sec reader: node and lrentdat file lists (plain or GENOMFLE-wrapped).</summary>
public sealed class SecDat
{
    public readonly List<string> NodeFiles = new List<string>();
    public readonly List<string> LrentdatFiles = new List<string>();
    public int Version;

    public static SecDat Read(byte[] data)
    {
        var r = new R(data);
        if (r.HasMagic("GENOMFLE"))
        {
            r.Pos = 8;
            r.U16();
            int deadbeefOffset = r.I32();
            var st = ReadStringTable(data, deadbeefOffset + 4);
            r.Pos = 14;
            var s = new SecDat { Version = r.U16() };
            int lrentdatCount = r.I32();
            int nodeCount = r.I32();
            if (lrentdatCount < 0 || lrentdatCount > 1_000_000) throw new InvalidDataException(string.Format("bad lrentdatCount={0}", lrentdatCount));
            if (nodeCount < 0 || nodeCount > 1_000_000) throw new InvalidDataException(string.Format("bad nodeCount={0}", nodeCount));
            for (int i = 0; i < lrentdatCount; i++) s.LrentdatFiles.Add(ReadEntry(r, st));
            for (int i = 0; i < nodeCount; i++) s.NodeFiles.Add(ReadEntry(r, st));
            return s;
        }

        // Raw secdat: [u16 version][i32 lrentCount][i32 nodeCount][entries...]
        // Some *.sec files are not this format; fail softly with a clear exception.
        if (data.Length < 10) throw new InvalidDataException($"SecDat: file too small ({data.Length} bytes)");
        var raw = new SecDat { Version = r.U16() };
        int lc = r.I32();
        int nc = r.I32();
        if (lc < 0 || lc > 200000 || nc < 0 || nc > 200000)
            throw new InvalidDataException($"SecDat: not a secdat/sec container (ver={raw.Version} lrent={lc} node={nc})");
        // sanity: remaining bytes must be able to hold count*2 at least
        long remaining = data.Length - r.Pos;
        if (remaining < (long)(lc + nc) * 2)
            throw new InvalidDataException($"SecDat: truncated (ver={raw.Version} lrent={lc} node={nc} remaining={remaining})");
        for (int i = 0; i < lc; i++) raw.LrentdatFiles.Add(r.EntryRaw());
        for (int i = 0; i < nc; i++) raw.NodeFiles.Add(r.EntryRaw());
        return raw;
    }

    private static string[] ReadStringTable(byte[] data, int off)
    {
        if (off < 0 || off + 5 > data.Length) return new string[0];
        var r = new R(data) { Pos = off };
        bool active = r.U8() != 0;
        if (!active) return new string[0];
        int count = r.I32();
        if (count < 0 || count > 1_000_000) return new string[0];
        var st = new string[count];
        for (int i = 0; i < count; i++)
        {
            int len = r.U16();
            if (len < 0 || r.Pos + len > data.Length)
            {
                st[i] = "";
                r.Pos = Math.Min(data.Length, r.Pos + Math.Max(0, len));
                continue;
            }
            st[i] = Encoding.Latin1.GetString(data, r.Pos, len);
            r.Pos += len;
        }
        return st;
    }

    private static string ReadEntry(R r, string[] st)
    {
        int idx = r.U16();
        return idx >= 0 && idx < st.Length && st[idx] != null ? st[idx] : "";
    }

    private sealed class R : BinCursor
    {
        public R(byte[] d) : base(d) { }
        public string EntryRaw()
        {
            int len = U16();
            if (len < 0 || Pos + len > D.Length) throw new InvalidDataException(string.Format("bad entry len={0} pos={1}", len, Pos - 2));
            return Latin1(len);
        }
    }
}
}
