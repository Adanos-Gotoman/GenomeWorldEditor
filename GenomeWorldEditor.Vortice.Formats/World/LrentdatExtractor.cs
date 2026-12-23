using GenomeWorldEditor.Dx11.Formats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
/// <summary>Lightweight .lrentdat/.node archive extractor: entity world matrix + resource refs.</summary>
public sealed class LrentdatExtractor
{
    public sealed class EntityRef
    {
        public string EntityName = "";
        public string Guid = "";
        public float[] WorldMatrix = new float[16];
        public string MeshFile;
        public string ActorFile;
    }

    public sealed class EntityMesh
    {
        public int Index = -1;
        public string EntityName = "";
        public string Guid = "";
        public bool HasEntityCreatorStamp;
        public string EntityCreatorStamp = "";
        public bool HasOuterCreatorFlag;
        public bool HasOuterCreatorStamp;
        public string OuterCreatorStamp = "";
        public bool DisablePatch;
        public float[] WorldMatrix = new float[16];
        public int WorldMatrixOffset = -1;
        public readonly List<string> MeshRefs = new List<string>();
        public readonly List<string> AnimRefs = new List<string>();
    }

    public static List<EntityRef> ExtractRefs(byte[] data)
        {
            List<EntityMesh> meshes = Extract(data);
            List<EntityRef> refs = new List<EntityRef>(meshes.Count);
            for (int i = 0; i < meshes.Count; i++)
            {
                EntityMesh m = meshes[i];
                EntityRef r = new EntityRef();
                r.EntityName = m.EntityName;
                r.Guid = m.Guid;
                r.WorldMatrix = m.WorldMatrix;
                string mesh = "";
                string actor = "";
                string fallback = "";
                for (int j = 0; j < m.MeshRefs.Count; j++)
                {
                    string v = m.MeshRefs[j];
                    if (string.IsNullOrEmpty(v)) continue;
                    string lower = v.ToLowerInvariant();
                    if (lower.EndsWith(".xact") || lower.EndsWith("._xact") || lower.EndsWith(".xmac") || lower.EndsWith("._xmac") || lower.EndsWith(".fxa"))
                    {
                        if (actor.Length == 0) actor = v;
                    }
                    else if (lower.EndsWith(".xcmsh") || lower.EndsWith("._xcmsh") || lower.EndsWith(".xlmsh") || lower.EndsWith("._xlmsh") || lower.EndsWith(".xnvmsh"))
                    {
                        if (mesh.Length == 0) mesh = v;
                    }
                    else if (fallback.Length == 0)
                        fallback = v;
                }
                r.MeshFile = mesh.Length > 0 ? mesh : fallback;
                r.ActorFile = actor;
                refs.Add(r);
            }
            return refs;
        }

        public static List<EntityMesh> Extract(byte[] data)
    {
        if (data != null && data.Length >= 8 &&
            Encoding.ASCII.GetString(data, 0, 8) == "GENOMFLE")
        {
            try { return ExtractWithWorldFile(data); }
            catch
            {
                // Preserve the legacy recovery path for malformed/tableless variants.
                // The normal GENOMFLE path is parsed by WorldFile's shared entity core.
            }
        }

        var r = new R(data);
        string[] st = null;
        if (r.HasMagic("GENOMFLE"))
        {
            r.Pos = 8;
            r.U16();
            int deadbeefOffset = r.I32();
            st = ReadStringTable(data, deadbeefOffset + 4);
            r.Pos = 14;
        }
        r.St = st;

        bool isLrentdat = r.PeekMagic("GENOMEDL");
        bool isNode = r.PeekMagic("GENOMEDN");
        if (!isLrentdat && !isNode)
        {
            int dl = IndexOf(data, Encoding.ASCII.GetBytes("GENOMEDL"));
            int dn = IndexOf(data, Encoding.ASCII.GetBytes("GENOMEDN"));
            int m = dl >= 0 ? dl : dn;
            if (m < 0) throw new InvalidDataException("Not a lrentdat/node archive");
            r.Pos = m;
            isLrentdat = dl >= 0;
            isNode = dn >= 0;
        }
        r.Pos += 8;
        r.U16();
        if (isLrentdat) ReadDynamicContext(r);

        int entityCount = r.I32();
        if (entityCount < 0 || entityCount > 2_000_000) throw new InvalidDataException(string.Format("bad entityCount={0}", entityCount));
        var output = new List<EntityMesh>(Math.Min(entityCount, 10000));
        for (int i = 0; i < entityCount; i++)
        {
            try
            {
                EntityMesh entity = ReadEntity(r, isLrentdat, isNode);
                entity.Index = i;
                output.Add(entity);
            }
            catch { break; }
        }
        try
        {
            while (r.Pos + 8 <= r.D.Length)
            {
                int parent = r.I32();
                if (parent == -1) { r.I32(); break; }
                int child = r.I32();
                if (parent < 0 || child < 0) break;
            }
        }
        catch { }
        return output;
    }

    private static List<EntityMesh> ExtractWithWorldFile(byte[] data)
    {
        WorldFile world = WorldFile.Open(data, "<memory>");
        var output = new List<EntityMesh>(world.Ents.Count);
        for (int i = 0; i < world.Ents.Count; i++)
        {
            WorldFile.Entity source = world.Ents[i];
            WorldFile.EntityBody body = world.BodyOf(i);
            if (body.Classes.Count != source.Classes.Count)
                throw new InvalidDataException("WorldFile property-body count mismatch for entity " + i +
                    ": headers=" + source.Classes.Count + " bodies=" + body.Classes.Count);
            var entity = new EntityMesh
            {
                Index = source.Index,
                EntityName = source.Name ?? "",
                Guid = Hex(source.Guid),
                WorldMatrix = source.World != null ? (float[])source.World.Clone() : new float[16],
                WorldMatrixOffset = source.Span != null ? source.Span.Matrix : -1,
                HasEntityCreatorStamp = body.HasEntityCreatorStamp,
                EntityCreatorStamp = body.HasEntityCreatorStamp ? Hex(body.EntityCreatorStamp) : "",
                HasOuterCreatorFlag = body.HasOuterCreatorFlag,
                HasOuterCreatorStamp = body.HasOuterCreatorStamp,
                OuterCreatorStamp = body.HasOuterCreatorStamp ? Hex(body.OuterCreatorStamp) : "",
                DisablePatch = body.DisablePatch
            };

            foreach (WorldFile.ClassBody classBody in body.Classes)
            {
                foreach (WorldFile.Field field in classBody.Fields)
                {
                    if (field == null || string.IsNullOrEmpty(field.Text)) continue;
                    if (!IsStringType(field.Type)) continue;
                    CollectRef(classBody.Name, field.Name, field.Text, entity);
                }
            }

            output.Add(entity);
        }
        return output;
    }

    private static string Hex(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return "";
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (byte value in bytes) sb.Append(value.ToString("X2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static EntityMesh ReadEntity(R r, bool isLrentdat, bool isNode)
    {
        bool hasEntityCreatorStamp = false;
        string entityCreatorStamp = "";
        bool hasOuterCreatorFlag = false;
        bool disablePatch = false;

        if (isLrentdat)
        {
            r.U16();
            r.U16();
            hasEntityCreatorStamp = r.U8() != 0;
            if (hasEntityCreatorStamp) entityCreatorStamp = r.ReadHexBytes(20);
        }
        else if (isNode)
        {
            hasOuterCreatorFlag = r.U8() != 0;
            disablePatch = r.U8() != 0;
            r.U16(); // spatial record version
            hasEntityCreatorStamp = r.U8() != 0;
            if (hasEntityCreatorStamp) entityCreatorStamp = r.ReadHexBytes(20);
            r.Skip(24);
            r.Skip(60);
        }
        else
        {
            r.U16(); r.U16();
            hasEntityCreatorStamp = r.U8() != 0;
            if (hasEntityCreatorStamp) entityCreatorStamp = r.ReadHexBytes(20);
        }

        int ecVer = r.U16();
        if (ecVer != 0x53)
        {
            int ecVer2 = r.U16();
            int ecVer3 = r.U16();
            if (ecVer3 == 0x53) r.U16();
            else throw new InvalidDataException(string.Format("bad eCEntity ver={0} at {1}", ecVer, r.Pos - 6));
        }
        else r.U16();
        string entGuid = ReadGuid(r);
        for (int i = 0; i < 7; i++) r.U8();
        r.F32();
        r.U16();
        r.U8();
        r.U8();
        r.U8();
        r.U8();
        string name = r.ReadEntry();
        if (r.Pos + 68 <= r.D.Length)
        {
            int p0 = r.Pos, p4 = r.Pos + 4;
            float m15_0 = BitConverter.Int32BitsToSingle((r.D[p0 + 60] & 0xff) | ((r.D[p0 + 61] & 0xff) << 8) | ((r.D[p0 + 62] & 0xff) << 16) | (r.D[p0 + 63] << 24));
            float m15_4 = BitConverter.Int32BitsToSingle((r.D[p4 + 60] & 0xff) | ((r.D[p4 + 61] & 0xff) << 8) | ((r.D[p4 + 62] & 0xff) << 16) | (r.D[p4 + 63] << 24));
            bool ok0 = Math.Abs(m15_0 - 1.0f) < 0.01f;
            bool ok4 = Math.Abs(m15_4 - 1.0f) < 0.01f;
            if (!ok0 && ok4) r.Skip(4);
        }
        var em = new EntityMesh
        {
            Index = -1,
            EntityName = name,
            Guid = entGuid,
            HasEntityCreatorStamp = hasEntityCreatorStamp,
            EntityCreatorStamp = entityCreatorStamp,
            HasOuterCreatorFlag = hasOuterCreatorFlag,
            DisablePatch = disablePatch,
            WorldMatrixOffset = r.Pos
        };
        for (int i = 0; i < 16; i++) em.WorldMatrix[i] = r.F32();
        r.Skip(64);
        r.Skip(24);
        r.Skip(24);
        r.Skip(24);
        r.Skip(16);
        r.Skip(16);
        r.F32();
        r.U8();
        r.F32();
        r.U32();
        r.F32();
        r.U8();
        r.U8();
        int classCount = r.I32();
        if (classCount < 0 || classCount > 100000) throw new InvalidDataException("bad classCount=" + classCount);
        for (int i = 0; i < classCount; i++) ReadClass(r, em);
        if (isNode && hasOuterCreatorFlag && !disablePatch)
        {
            em.OuterCreatorStamp = r.ReadHexBytes(20);
            em.HasOuterCreatorStamp = true;
        }
        return em;
    }

    private static void ReadClass(R r, EntityMesh em)
    {
        r.U16();
        r.Skip(6);
        string className = r.ReadEntry();
        r.Skip(5);
        r.U16();
        int size = r.I32();
        int deadcodePos = r.Pos + size;
        r.U16();
        int propCount = r.I32();
        if (propCount < 0 || propCount > 100000) { if (deadcodePos >= r.Pos && deadcodePos <= r.D.Length) r.Pos = deadcodePos; r.U32(); return; }
        for (int i = 0; i < propCount && r.Pos < deadcodePos; i++)
        {
            string propName = r.ReadEntry();
            string propType = r.ReadEntry();
            r.U16();
            int propSize = r.I32();
            int pEnd = r.Pos + propSize;
            if (pEnd > deadcodePos) { r.Pos = deadcodePos; break; }
            if (IsStringType(propType) && propSize >= 2)
            {
                string val = r.ReadEntry();
                if (!string.IsNullOrEmpty(val)) CollectRef(className, propName, val, em);
                r.Pos = pEnd;
            }
            else
            {
                r.Pos = pEnd;
            }
        }
        r.Pos = deadcodePos;
        r.U32();
    }

    private static void ReadDynamicContext(R r)
    {
        r.Skip(6);
        r.ReadEntry();
        r.Skip(5);
        int ver = r.U16();
        int size = r.I32();
        int deadcodePos = r.Pos + size;
        if (ver == 0x01) r.ReadEntry();
        if (ver <= 0x51) r.Skip(16);
        r.U16();
        int propCount = r.I32();
        for (int i = 0; i < propCount && r.Pos < deadcodePos; i++)
        {
            r.ReadEntry();
            r.ReadEntry();
            r.U16();
            int psize = r.I32();
            r.Skip(Math.Max(0, psize));
        }
        r.U16();
        r.U8(); r.F32(); r.F32(); r.Skip(24);
    }

    private static string ReadGuid(R r)
    {
        var g = new byte[16];
        for (int i = 0; i < 16; i++) g[i] = (byte)r.U8();
        var sb = new StringBuilder(32);
        foreach (byte b in g) sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static bool IsStringType(string t)
    {
        return t == "bCString" || t == "bCMeshResourceString" || t == "bCAnimationResourceString"
            || t == "bCImageOrMaterialResourceString" || t == "bCImageResourceString" || t == "bCScriptString"
            || t == "bCSpeedTreeResourceString" || t == "eCLocString";
    }

    private static void CollectRef(string className, string propName, string val, EntityMesh em)
    {
        string lower = val.ToLowerInvariant();
        if (propName == "ResourceFileName" || propName == "ResourceFilePath" || propName == "MeshFileName")
        {
            if (lower.EndsWith(".xcmsh") || lower.EndsWith(".xlmsh") || lower.EndsWith("._xcmsh") || lower.EndsWith("._xlmsh") || lower.EndsWith(".xnvmsh"))
                em.MeshRefs.Add(val);
            else if (lower.EndsWith(".xact") || lower.EndsWith("._xact") || lower.EndsWith(".xmac") || lower.EndsWith("._xmac") || lower.EndsWith(".fxa"))
                em.MeshRefs.Add(val); // actor/anim refs; classified later by extension
            else if (className.Contains("VisualAnimation") || className.Contains("Animation"))
                em.AnimRefs.Add(val);
            else if (className.Contains("Mesh") || className.Contains("Visual"))
                em.MeshRefs.Add(val);
            else
                em.MeshRefs.Add(val); // keep unknown resource refs so we can try to resolve them
        }
        if (propName == "FacialAnimFilePath" && !string.IsNullOrEmpty(val)) em.AnimRefs.Add(val);
    }

    private static string[] ReadStringTable(byte[] data, int off)
    {
        if (off < 0 || off + 5 > data.Length) return new string[0];
        var r = new R(data) { Pos = off };
        bool active = r.U8() != 0;
        if (!active) return new string[0];
        int count = r.I32();
        if (count < 0 || count > 2_000_000) return new string[0];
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

    private static int IndexOf(byte[] data, byte[] needle)
    {
        for (int i = 0; i <= data.Length - needle.Length; i++)
        {
            int j = 0;
            for (; j < needle.Length; j++) if (data[i + j] != needle[j]) break;
            if (j == needle.Length) return i;
        }
        return -1;
    }

    private sealed class R : BinCursor
    {
        public string[] St;
        public R(byte[] d) : base(d) { }
        public override void Skip(int n) => Pos = Math.Min(D.Length, Math.Max(0, Pos + n));
        public string ReadEntry()
        {
            int idx = U16();
            return St != null && idx >= 0 && idx < St.Length && St[idx] != null ? St[idx] : "";
        }
        public string ReadHexBytes(int count)
        {
            var sb = new StringBuilder(count * 2);
            for (int i = 0; i < count; i++) sb.Append(U8().ToString("X2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
}
