using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
/// <summary>One finite ContextBox from a sector .lrgeodat. East, altitude, north, in centimeters.</summary>
public sealed class SectorDoor
{
    public float MinEast;
    public float MinUp;
    public float MinNorth;
    public float MaxEast;
    public float MaxUp;
    public float MaxNorth;
    public bool HasUp;

    public double Area
    {
        get { return (double)(MaxEast - MinEast) * (double)(MaxNorth - MinNorth); }
    }

    public static SectorDoor TryRead(string path)
    {
        try
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 40 || Encoding.ASCII.GetString(data, 0, 8) != "GENOMFLE") return null;
            int tableOff = BitConverter.ToInt32(data, 10);
            if (tableOff < 14 || tableOff > data.Length - 8) return null;
            List<string> table = ReadTable(data, tableOff);
            if (table == null) return null;
            int pos = 14;
            if (!Skip(data, ref pos, 2) || data[pos++] == 0) return null;
            if (!Skip(data, ref pos, 3) || !TakeString(data, table, ref pos, out _)) return null;
            if (!Skip(data, ref pos, 3)) return null;
            if (!TakeU16(data, ref pos, out _)) return null;
            if (!TakeU16(data, ref pos, out int propSys)) return null;
            if (!TakeI32(data, ref pos, out int size)) return null;
            int sizeStart = pos;
            if (propSys < 81 && !TakeString(data, table, ref pos, out _)) return null;
            if (propSys < 82) pos += 20;
            int end = sizeStart + size;
            if (end > tableOff) end = tableOff;
            if (end > data.Length) end = data.Length;
            if (!TakeU16(data, ref pos, out _)) return null;
            if (!TakeI32(data, ref pos, out int count) || count < 0 || count > 64) return null;
            for (int i = 0; i < count; i++)
            {
                if (!TakeString(data, table, ref pos, out string name)) return null;
                if (!TakeString(data, table, ref pos, out string type)) return null;
                if (!TakeU16(data, ref pos, out _)) return null;
                if (!TakeI32(data, ref pos, out int psz) || psz < 0 || pos + psz > data.Length) return null;
                if (name == "ContextBox" && type == "bCBox" && psz >= 24)
                    return FromBox(data, pos);
                pos += psz;
            }
        }
        catch { }
        return null;
    }

    static SectorDoor FromBox(byte[] data, int pos)
    {
        float minX = BitConverter.ToSingle(data, pos);
        float minUp = BitConverter.ToSingle(data, pos + 4);
        float minZ = BitConverter.ToSingle(data, pos + 8);
        float maxX = BitConverter.ToSingle(data, pos + 12);
        float maxUp = BitConverter.ToSingle(data, pos + 16);
        float maxZ = BitConverter.ToSingle(data, pos + 20);
        if (maxX < minX) { float t = minX; minX = maxX; maxX = t; }
        if (maxZ < minZ) { float t = minZ; minZ = maxZ; maxZ = t; }
        if (maxUp < minUp) { float t = minUp; minUp = maxUp; maxUp = t; }
        const float lim = 2000000f;
        if (!float.IsFinite(minX) || !float.IsFinite(minZ) || !float.IsFinite(maxX) || !float.IsFinite(maxZ)) return null;
        if (Math.Abs(minX) >= lim || Math.Abs(minZ) >= lim || Math.Abs(maxX) >= lim || Math.Abs(maxZ) >= lim) return null;
        if (maxX - minX <= 1f || maxZ - minZ <= 1f) return null;
        var door = new SectorDoor();
        door.MinEast = minX;
        door.MaxEast = maxX;
        door.MinNorth = minZ;
        door.MaxNorth = maxZ;
        door.HasUp = float.IsFinite(minUp) && float.IsFinite(maxUp)
            && Math.Abs(minUp) < lim && Math.Abs(maxUp) < lim
            && maxUp - minUp > 1f && maxUp - minUp < 500000f;
        if (door.HasUp)
        {
            door.MinUp = minUp;
            door.MaxUp = maxUp;
        }
        return door;
    }

    static List<string> ReadTable(byte[] data, int tableOff)
    {
        int p = tableOff;
        if (p + 5 > data.Length) return null;
        if (BitConverter.ToInt32(data, p) != unchecked((int)0xDEADBEEF)) return null;
        p += 4;
        int flag = data[p++];
        var table = new List<string>();
        if (flag == 0) return table;
        if (p + 4 > data.Length) return null;
        int count = BitConverter.ToInt32(data, p);
        p += 4;
        if (count < 0 || count > 10000) return null;
        for (int i = 0; i < count; i++)
        {
            if (p + 2 > data.Length) return null;
            int len = BitConverter.ToUInt16(data, p);
            p += 2;
            if (len < 0 || p + len > data.Length) return null;
            table.Add(Encoding.Latin1.GetString(data, p, len));
            p += len;
        }
        return table;
    }

    static bool Skip(byte[] data, ref int pos, int n)
    {
        if (n < 0 || pos + n > data.Length) return false;
        pos += n;
        return true;
    }

    static bool TakeU16(byte[] data, ref int pos, out int v)
    {
        v = 0;
        if (pos + 2 > data.Length) return false;
        v = data[pos] | (data[pos + 1] << 8);
        pos += 2;
        return true;
    }

    static bool TakeI32(byte[] data, ref int pos, out int v)
    {
        v = 0;
        if (pos + 4 > data.Length) return false;
        v = BitConverter.ToInt32(data, pos);
        pos += 4;
        return true;
    }

    static bool TakeString(byte[] data, List<string> table, ref int pos, out string s)
    {
        s = "";
        if (!TakeU16(data, ref pos, out int idx)) return false;
        if (idx >= 0 && idx < table.Count && table[idx] != null) s = table[idx];
        return true;
    }
}
}
