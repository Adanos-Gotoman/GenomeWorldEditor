using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
/// <summary>
/// A new sector is a name plus a door. This writes the shelf the game expects beside it:
/// passport, list, static node, dynamic layer, geometry slip and the ContextBox,
/// then turns that name on in the world sector list.
/// </summary>
public static class SectorStamp
{
    const string SecTemplate = @"D:\Data\Data\Projects_compiled\G3_World_01\CPT_Content\CPT_Dynamic_Objects_01\CPT_Dynamic_Objects_01.sec";
    const string LrentTemplate = @"D:\Data\Data\Projects_compiled\G3_World_01\CPT_Content\CPT_Quest_NPC_01\CPT_Quest_NPC_01.lrent";
    const string LrentdatTemplate = @"D:\Data\Data\Projects_compiled\G3_World_01\CPT_Content\CPT_Quest_NPC_01\CPT_Quest_NPC_01.lrentdat";
    const string GeoTemplate = @"D:\Data\Data\Projects_compiled\G3_World_01\CPT_Content\CPT_Dynamic_Objects_01\CPT_Dynamic_Objects_01_SHyb.lrgeo";
    const string DoorTemplate = @"D:\Data\Data\Projects_compiled\G3_World_01\CPT_Content\CPT_Dynamic_Objects_01\CPT_Dynamic_Objects_01_SHyb.lrgeodat";

    public static string Create(string parentDir, string name, string worldDir, float minEast, float minUp, float minNorth, float maxEast, float maxUp, float maxNorth)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new InvalidOperationException("Sector name is empty.");
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name == "." || name == "..")
            throw new InvalidOperationException("Sector name has a character a file name cannot use.");
        if (string.IsNullOrWhiteSpace(parentDir) || !Directory.Exists(parentDir))
            throw new DirectoryNotFoundException("Sector folder parent is missing.");
        if (string.IsNullOrWhiteSpace(worldDir) || !Directory.Exists(worldDir))
            throw new DirectoryNotFoundException("World folder is missing.");
        if (!DoorOk(minEast, minUp, minNorth, maxEast, maxUp, maxNorth))
            throw new InvalidOperationException("Sector door needs two corners and a size.");
        Require(SecTemplate);
        Require(LrentTemplate);
        Require(LrentdatTemplate);
        Require(GeoTemplate);
        Require(DoorTemplate);

        string dir = Path.Combine(parentDir, name);
        if (Directory.Exists(dir)) throw new InvalidOperationException("That sector already exists.");
        Directory.CreateDirectory(dir);
        File.Copy(SecTemplate, Path.Combine(dir, name + ".sec"));
        File.Copy(LrentTemplate, Path.Combine(dir, name + ".lrent"));
        File.Copy(GeoTemplate, Path.Combine(dir, name + ".lrgeo"));
        File.WriteAllBytes(Path.Combine(dir, name + ".lrgeodat"), WriteDoor(File.ReadAllBytes(DoorTemplate), minEast, minUp, minNorth, maxEast, maxUp, maxNorth));
        File.WriteAllBytes(Path.Combine(dir, name + ".node"), EmptyNode());
        File.WriteAllBytes(Path.Combine(dir, name + ".lrentdat"), EmptyLrentdat());
        SecDat.Write(Path.Combine(dir, name + ".secdat"), new[] { name }, new[] { name });
        Enable(WorldList(worldDir), name);
        return dir;
    }

    public static bool IsLibrary(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Inside(full, @"D:\Gothic 3");
        }
        catch { return false; }
    }

    public static string WorldDirectory(string projectDir)
    {
        if (string.IsNullOrWhiteSpace(projectDir) || !Directory.Exists(projectDir)) return "";
        try
        {
            foreach (string dir in Directory.GetDirectories(projectDir))
            {
                string leaf = Path.GetFileName(dir);
                if (File.Exists(Path.Combine(dir, leaf + ".wrldatasc"))) return dir;
            }
        }
        catch { }
        return "";
    }

    public static bool ListsSectors(string worldDir)
    {
        string list = WorldList(worldDir);
        if (!File.Exists(list)) return false;
        foreach (string raw in File.ReadAllLines(list))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '[') continue;
            int eq = line.IndexOf('=');
            if (eq > 0 && line.Substring(0, eq).Trim().Length > 0) return true;
        }
        return false;
    }

    static string WorldList(string worldDir)
    {
        string leaf = Path.GetFileName(worldDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return Path.Combine(worldDir, leaf + ".wrldatasc");
    }

    static void Enable(string path, string name)
    {
        var utf8 = new UTF8Encoding(false);
        string text = File.Exists(path) ? File.ReadAllText(path) : "";
        if (text.IndexOf("[Sector.List]", StringComparison.OrdinalIgnoreCase) < 0)
        {
            if (text.Length > 0 && !text.EndsWith("\n")) text += "\r\n";
            text += "[Common]\r\nSaveGameName\r\n;Insert here all available sectors\r\n[Sector.List]\r\n";
        }
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        bool found = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            if (!line.Substring(0, eq).Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            lines[i] = name + "=true";
            found = true;
        }
        var sb = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == lines.Length - 1 && lines[i].Length == 0) continue;
            if (sb.Length > 0) sb.Append("\r\n");
            sb.Append(lines[i]);
        }
        if (!found)
        {
            if (sb.Length > 0 && !sb.ToString().EndsWith("\n")) sb.Append("\r\n");
            sb.Append(name).Append("=true");
        }
        if (!sb.ToString().EndsWith("\n")) sb.Append("\r\n");
        File.WriteAllText(path, sb.ToString(), utf8);
    }

    /// <summary>The world folder above a sector file: the directory that holds {name}.wrldatasc.</summary>
    public static string WorldAbove(string start)
    {
        if (string.IsNullOrWhiteSpace(start)) return "";
        string dir;
        try { dir = Path.GetFullPath(start); }
        catch { return ""; }
        if (File.Exists(dir)) dir = Path.GetDirectoryName(dir) ?? "";
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
        {
            string trimmed = dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string leaf = Path.GetFileName(trimmed);
            if (leaf.Length > 0 && File.Exists(Path.Combine(trimmed, leaf + ".wrldatasc")))
                return trimmed;
            string parent = Path.GetDirectoryName(trimmed) ?? "";
            if (parent.Length == 0 || string.Equals(parent, trimmed, StringComparison.OrdinalIgnoreCase)) break;
            dir = parent;
        }
        return "";
    }

    /// <summary>
    /// Turns one sector on in an existing world list. Appends name=true, or flips that one line.
    /// Leaves every other line as it was. A missing file or a list without [Sector.List] is left untouched.
    /// </summary>
    public static bool Include(string path, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0 || name.IndexOf('=') >= 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        byte[] raw = File.ReadAllBytes(path);
        if (raw.Length >= 2 && ((raw[0] == 0xFF && raw[1] == 0xFE) || (raw[0] == 0xFE && raw[1] == 0xFF)))
            return false;
        var utf8 = new UTF8Encoding(false);
        string text = utf8.GetString(raw);
        if (text.IndexOf("[Sector.List]", StringComparison.OrdinalIgnoreCase) < 0) return false;
        string nl = text.Contains("\r\n") ? "\r\n" : "\n";
        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        bool found = false;
        bool changed = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '[') continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            if (!line.Substring(0, eq).Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            found = true;
            string val = line.Substring(eq + 1).Trim();
            if (!val.Equals("true", StringComparison.OrdinalIgnoreCase))
            {
                lines[i] = name + "=true";
                changed = true;
            }
        }
        if (!found)
        {
            var add = new StringBuilder();
            if (raw.Length > 0 && raw[raw.Length - 1] != (byte)'\n') add.Append(nl);
            add.Append(name).Append("=true").Append(nl);
            File.AppendAllText(path, add.ToString(), utf8);
            return true;
        }
        if (!changed) return true;
        var sb = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == lines.Length - 1 && lines[i].Length == 0) continue;
            if (sb.Length > 0) sb.Append(nl);
            sb.Append(lines[i]);
        }
        if (!sb.ToString().EndsWith("\n")) sb.Append(nl);
        File.WriteAllText(path, sb.ToString(), utf8);
        return true;
    }

    /// <summary>
    /// Drops one sector line from an existing world list. Leaves every other line as it was.
    /// A missing file, a UTF-16 list, or a list without [Sector.List] is left untouched.
    /// </summary>
    public static bool Exclude(string path, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0 || name.IndexOf('=') >= 0) return false;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        byte[] raw = File.ReadAllBytes(path);
        if (raw.Length >= 2 && ((raw[0] == 0xFF && raw[1] == 0xFE) || (raw[0] == 0xFE && raw[1] == 0xFF)))
            return false;
        var utf8 = new UTF8Encoding(false);
        string text = utf8.GetString(raw);
        if (text.IndexOf("[Sector.List]", StringComparison.OrdinalIgnoreCase) < 0) return false;
        string nl = text.Contains("\r\n") ? "\r\n" : "\n";
        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var kept = new System.Collections.Generic.List<string>(lines.Length);
        bool removed = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == lines.Length - 1 && lines[i].Length == 0) continue;
            string line = lines[i].Trim();
            int eq = line.IndexOf('=');
            if (eq > 0 && line[0] != ';' && line[0] != '['
                && line.Substring(0, eq).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                removed = true;
                continue;
            }
            kept.Add(lines[i]);
        }
        if (!removed) return true;
        var sb = new StringBuilder();
        for (int i = 0; i < kept.Count; i++)
        {
            if (i > 0) sb.Append(nl);
            sb.Append(kept[i]);
        }
        if (sb.Length > 0 && !sb.ToString().EndsWith("\n")) sb.Append(nl);
        File.WriteAllText(path, sb.ToString(), utf8);
        return true;
    }

    /// <summary>A geometry slip and a ContextBox for one more node stem in a sector that already exists.</summary>
    public static void WriteGeometryLayer(string directory, string stem, float minEast, float minUp, float minNorth, float maxEast, float maxUp, float maxNorth)
    {
        stem = (stem ?? "").Trim();
        if (stem.Length == 0 || stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("Layer name is empty.");
        if (!DoorOk(minEast, minUp, minNorth, maxEast, maxUp, maxNorth))
            throw new InvalidOperationException("Sector door needs two corners and a size.");
        Require(GeoTemplate);
        Require(DoorTemplate);
        Directory.CreateDirectory(directory);
        File.Copy(GeoTemplate, Path.Combine(directory, stem + ".lrgeo"), true);
        File.WriteAllBytes(Path.Combine(directory, stem + ".lrgeodat"), WriteDoor(File.ReadAllBytes(DoorTemplate), minEast, minUp, minNorth, maxEast, maxUp, maxNorth));
    }

    /// <summary>The 217-byte dynamic stub that sits beside a new .lrentdat.</summary>
    public static void WriteEntityStub(string directory, string stem)
    {
        stem = (stem ?? "").Trim();
        if (stem.Length == 0 || stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("Layer name is empty.");
        Require(LrentTemplate);
        Directory.CreateDirectory(directory);
        File.Copy(LrentTemplate, Path.Combine(directory, stem + ".lrent"), true);
    }

    static byte[] EmptyNode()
    {
        // GENOMFLE, version 0x53, zero entities, link terminator, empty string table.
        return new byte[]
        {
            0x47, 0x45, 0x4E, 0x4F, 0x4D, 0x46, 0x4C, 0x45, 0x01, 0x00,
            0x1C, 0x00, 0x00, 0x00,
            0x53, 0x00,
            0x00, 0x00, 0x00, 0x00,
            0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
            0xEF, 0xBE, 0xAD, 0xDE, 0x00
        };
    }

    static byte[] EmptyLrentdat()
    {
        // The game opens .lrentdat through eCArchiveFile. A zero stub fails the
        // archive director token. Keep a retail layer header and drop its entities.
        Require(LrentdatTemplate);
        byte[] raw = File.ReadAllBytes(LrentdatTemplate);
        WorldFile wf = WorldFile.Open(raw, LrentdatTemplate);
        for (int i = 0; i < wf.Deleted.Count; i++) wf.Deleted[i] = true;
        wf.Dirty = true;
        return wf.Bytes();
    }

    static bool DoorOk(float minEast, float minUp, float minNorth, float maxEast, float maxUp, float maxNorth)
    {
        float[] v = { minEast, minUp, minNorth, maxEast, maxUp, maxNorth };
        for (int i = 0; i < v.Length; i++)
        {
            if (!float.IsFinite(v[i]) || Math.Abs(v[i]) >= 2000000f) return false;
        }
        if (maxEast <= minEast || maxUp <= minUp || maxNorth <= minNorth) return false;
        if (maxEast - minEast <= 1f || maxUp - minUp <= 1f || maxNorth - minNorth <= 1f) return false;
        return true;
    }

    /// <summary>Writes both ContextBox copies. A retail .lrgeodat stores the same six floats twice.</summary>
    public static byte[] PatchDoor(byte[] src, float minEast, float minUp, float minNorth, float maxEast, float maxUp, float maxNorth)
    {
        if (src == null || src.Length < 40)
            throw new InvalidOperationException("Sector door file is missing.");
        if (!DoorOk(minEast, minUp, minNorth, maxEast, maxUp, maxNorth))
            throw new InvalidOperationException("The door is too thin, too large, or outside the world.");
        return WriteDoor(src, minEast, minUp, minNorth, maxEast, maxUp, maxNorth);
    }

    /// <summary>The two ContextBox copies, each minEast, minUp, minNorth, maxEast, maxUp, maxNorth.</summary>
    // Observed prefixes for the second ContextBox copy across the retail LRGEODAT corpus.
    // Keep this list evidence-driven; the four-byte prefix precedes the 24-byte bCBox payload.
    static bool IsDoorCopyPrefix(byte[] data, int i) =>
        data[i] == 0x53 && data[i + 1] == 0x00 &&
        ((data[i + 2] == 0x01 && (data[i + 3] == 0x00 || data[i + 3] == 0x01)) ||
         (data[i + 2] == 0x00 && data[i + 3] == 0x01));

    public static bool TryDoorCopies(byte[] data, out float[] first, out float[] second)
    {
        first = null;
        second = null;
        if (data == null || data.Length < 28) return false;
        var found = new System.Collections.Generic.List<float[]>();
        for (int i = 0; i + 28 <= data.Length; i++)
        {
            bool size = data[i] == 0x18 && data[i + 1] == 0 && data[i + 2] == 0 && data[i + 3] == 0;
            bool copy = IsDoorCopyPrefix(data, i);
            if (!size && !copy) continue;
            var box = new float[6];
            for (int k = 0; k < 6; k++)
                box[k] = BitConverter.ToSingle(data, i + 4 + k * 4);
            found.Add(box);
            if (found.Count == 2) break;
            i += 27;
        }
        if (found.Count < 2) return false;
        first = found[0];
        second = found[1];
        return true;
    }

    static byte[] WriteDoor(byte[] src, float minEast, float minUp, float minNorth, float maxEast, float maxUp, float maxNorth)
    {
        var box = new byte[24];
        WriteFloat(box, 0, minEast);
        WriteFloat(box, 4, minUp);
        WriteFloat(box, 8, minNorth);
        WriteFloat(box, 12, maxEast);
        WriteFloat(box, 16, maxUp);
        WriteFloat(box, 20, maxNorth);
        var d = (byte[])src.Clone();
        int hits = 0;
        for (int i = 0; i + 28 <= d.Length; i++)
        {
            bool size = d[i] == 0x18 && d[i + 1] == 0 && d[i + 2] == 0 && d[i + 3] == 0;
            bool copy = IsDoorCopyPrefix(d, i);
            if (!size && !copy) continue;
            Buffer.BlockCopy(box, 0, d, i + 4, 24);
            hits++;
        }
        if (hits < 2) throw new InvalidOperationException("Sector door template has no ContextBox.");
        return d;
    }

    static void WriteFloat(byte[] d, int at, float v)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(v), 0, d, at, 4);
    }

    static void Require(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Sector template is missing.", path);
    }

    static bool Inside(string path, string root)
    {
        root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(path, root, StringComparison.OrdinalIgnoreCase)) return true;
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Renames a sector folder, its shelf files, the world list line, and the secdat stems.
    /// A boot sector whose name contains SysDyn must keep that text.
    /// </summary>
    public static string Rename(string folder, string newName)
    {
        folder = Path.GetFullPath(folder ?? "");
        newName = (newName ?? "").Trim();
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("Sector folder is missing.");
        if (IsLibrary(folder)) throw new InvalidOperationException("The game folder is not written.");
        string oldName = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (oldName.Length == 0 || !File.Exists(Path.Combine(folder, oldName + ".secdat")))
            throw new InvalidOperationException("That folder is not a sector.");
        if (newName.Length == 0) throw new InvalidOperationException("Sector name is empty.");
        if (newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || newName == "." || newName == "..")
            throw new InvalidOperationException("Sector name has a character a file name cannot use.");
        if (oldName.IndexOf("SysDyn", StringComparison.OrdinalIgnoreCase) >= 0
            && newName.IndexOf("SysDyn", StringComparison.OrdinalIgnoreCase) < 0)
            throw new InvalidOperationException("The boot sector name must still contain SysDyn.");
        if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase)) return folder;
        string parent = Path.GetDirectoryName(folder) ?? "";
        string dest = Path.Combine(parent, newName);
        if (Directory.Exists(dest)) throw new InvalidOperationException("That sector already exists.");

        foreach (string file in Directory.GetFiles(folder))
        {
            string leaf = Path.GetFileName(file);
            if (!leaf.StartsWith(oldName, StringComparison.OrdinalIgnoreCase)) continue;
            string renamed = newName + leaf.Substring(oldName.Length);
            File.Move(file, Path.Combine(folder, renamed));
        }

        string secdat = Path.Combine(folder, newName + ".secdat");
        if (File.Exists(secdat))
        {
            SecDat dat = SecDat.Read(File.ReadAllBytes(secdat));
            RewriteStems(dat.LrentdatFiles, oldName, newName);
            RewriteStems(dat.NodeFiles, oldName, newName);
            SecDat.Write(secdat, dat.LrentdatFiles, dat.NodeFiles);
        }

        Directory.Move(folder, dest);

        string world = WorldAbove(dest);
        if (world.Length > 0)
        {
            string list = WorldList(world);
            if (File.Exists(list))
            {
                string text = File.ReadAllText(list);
                string nl = text.Contains("\r\n") ? "\r\n" : "\n";
                string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    if (!line.Substring(0, eq).Trim().Equals(oldName, StringComparison.OrdinalIgnoreCase)) continue;
                    lines[i] = newName + line.Substring(eq);
                }
                var sb = new StringBuilder();
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i == lines.Length - 1 && lines[i].Length == 0) continue;
                    if (sb.Length > 0) sb.Append(nl);
                    sb.Append(lines[i]);
                }
                if (sb.Length > 0 && !sb.ToString().EndsWith("\n")) sb.Append(nl);
                File.WriteAllText(list, sb.ToString(), new UTF8Encoding(false));
            }
        }
        return dest;
    }

    static void RewriteStems(List<string> names, string oldName, string newName)
    {
        if (names == null) return;
        for (int i = 0; i < names.Count; i++)
        {
            string stem = SecDat.Stem(names[i]);
            if (!stem.Equals(oldName, StringComparison.OrdinalIgnoreCase)
                && !stem.StartsWith(oldName, StringComparison.OrdinalIgnoreCase))
                continue;
            string leaf = Path.GetFileName((names[i] ?? "").Replace('/', '\\'));
            string ext = Path.GetExtension(leaf);
            names[i] = newName + stem.Substring(oldName.Length) + ext;
        }
    }
}
}
