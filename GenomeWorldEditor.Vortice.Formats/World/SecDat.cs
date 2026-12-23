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

    public static void Write(string path, IList<string> lrents, IList<string> nodes)
    {
        if (lrents == null) lrents = new List<string>();
        if (nodes == null) nodes = new List<string>();
        var names = new List<string>();
        var lrentIndex = new List<int>();
        var nodeIndex = new List<int>();
        foreach (string name in lrents)
        {
            lrentIndex.Add(names.Count);
            names.Add(name ?? "");
        }
        foreach (string name in nodes)
        {
            nodeIndex.Add(names.Count);
            names.Add(name ?? "");
        }
        // References are serialized as UInt16 indices (0..65535).
        // Reject an oversized table instead of silently wrapping indices.
        if (names.Count > (int)ushort.MaxValue + 1)
            throw new InvalidOperationException("sector string table exceeds the UInt16 index range");
        int dead = checked(24 + names.Count * 2);
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("GENOMFLE"));
        bw.Write((ushort)1);
        bw.Write(dead);
        bw.Write((ushort)0x1B);
        bw.Write(lrentIndex.Count);
        bw.Write(nodeIndex.Count);
        foreach (int idx in lrentIndex) bw.Write((ushort)idx);
        foreach (int idx in nodeIndex) bw.Write((ushort)idx);
        bw.Write(unchecked((int)0xDEADBEEF));
        if (names.Count == 0)
        {
            bw.Write((byte)0);
        }
        else
        {
            bw.Write((byte)1);
            bw.Write(names.Count);
            foreach (string name in names)
            {
                byte[] text = Encoding.Latin1.GetBytes(name);
                if (text.Length > 65535) throw new InvalidOperationException("sector name is too long");
                bw.Write((ushort)text.Length);
                bw.Write(text);
            }
        }
        File.WriteAllBytes(path, ms.ToArray());
    }

    public static bool DropStems(string path, HashSet<string> stems)
    {
        if (stems == null || stems.Count == 0 || !File.Exists(path)) return false;
        SecDat dat = Read(File.ReadAllBytes(path));
        int before = dat.LrentdatFiles.Count + dat.NodeFiles.Count;
        dat.LrentdatFiles.RemoveAll(name => stems.Contains(Stem(name)));
        dat.NodeFiles.RemoveAll(name => stems.Contains(Stem(name)));
        int after = dat.LrentdatFiles.Count + dat.NodeFiles.Count;
        if (after == before) return false;
        Write(path, dat.LrentdatFiles, dat.NodeFiles);
        return true;
    }

    public static string Stem(string entry)
    {
        if (string.IsNullOrEmpty(entry)) return "";
        string leaf = Path.GetFileName(entry.Replace('/', '\\'));
        string stem = Path.GetFileNameWithoutExtension(leaf);
        return string.IsNullOrEmpty(stem) ? leaf : stem;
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
