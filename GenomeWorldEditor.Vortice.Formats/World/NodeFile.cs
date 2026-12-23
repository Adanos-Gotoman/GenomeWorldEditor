using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>.node reader: referenced mesh/spt resources and world-matrix offsets. Ported from Android genome-re.</summary>
    public sealed class NodeFile
    {
        public sealed class MeshRef
        {
            public string EntityName = "";
            public string Guid = "";
            public string MeshFileName = "";
            public float[] WorldMatrix = new float[16];
            public int MatrixOffset = -1;
        }

        public sealed class SptRef
        {
            public string EntityName = "";
            public string Guid = "";
            public string SptFileName = "";
            public float[] WorldMatrix = new float[16];
            public int MatrixOffset = -1;
        }

        public readonly List<MeshRef> MeshRefs = new List<MeshRef>();
        public readonly List<SptRef> SptRefs = new List<SptRef>();
        public readonly List<string> VegetationMeshes = new List<string>();
        public readonly List<VegInst> Vegetation = new List<VegInst>();
        /// <summary>Plant records read from the grid before the extent check. Zero means the grid was empty.</summary>
        public int VegetationRaw;

        public sealed class VegInst
        {
            public string MeshFileName = "";
            public float[] WorldMatrix = new float[16];
        }

        /// <summary>Every entity, including ones with no mesh. Save matches these by GUID.</summary>
        public sealed class EntityPose
        {
            public int Index = -1;
            public string Name = "";
            public string Guid = "";
            public int MatrixOffset = -1;
            /// <summary>Raw 20-byte creator stamp following the entity-level creator flag; semantics are not inferred.</summary>
            public bool HasEntityCreatorStamp;
            public string EntityCreatorStamp = "";
            /// <summary>Raw 20-byte creator stamp following the outer record creator flag when disablePatch is false.</summary>
            public bool HasOuterCreatorFlag;
            public bool HasOuterCreatorStamp;
            public string OuterCreatorStamp = "";
            public bool DisablePatch;
        }
        public readonly List<EntityPose> EntityPoses = new List<EntityPose>();

        public static NodeFile Read(byte[] data)
        {
            if (data != null && data.Length >= 8 &&
                Encoding.ASCII.GetString(data, 0, 8) == "GENOMFLE")
            {
                try { return ReadWithWorldFile(data); }
                catch
                {
                    // Keep the legacy NODE reader as a recovery path for variants
                    // that the canonical WorldFile parser does not yet accept.
                }
            }

            NodeFile nf = new NodeFile();
            R r = new R(data);
            int version = r.U16();
            int entityCount = r.I32();
            if (entityCount < 0 || entityCount > 10000000)
                throw new InvalidDataException("bad entityCount=" + entityCount + " version=" + version + " pos=" + (r.Pos - 4) + " head=" + HexHead(data));
            for (int i = 0; i < entityCount; i++) ReadEntity(r, nf, i);
            while (true)
            {
                int parent = r.I32();
                if (parent == -1) { r.I32(); break; }
                r.I32();
            }
            return nf;
        }

        private static NodeFile ReadWithWorldFile(byte[] data)
        {
            WorldFile world = WorldFile.Open(data, "<memory>");
            var result = new NodeFile();
            string[] table = world.Table.ToArray();

            for (int i = 0; i < world.Ents.Count; i++)
            {
                WorldFile.Entity source = world.Ents[i];
                WorldFile.EntityBody body = world.BodyOf(i);
                if (body.Classes.Count != source.Classes.Count)
                    throw new InvalidDataException("WorldFile property-body count mismatch for NODE entity " + i +
                        ": headers=" + source.Classes.Count + " bodies=" + body.Classes.Count);
                string guid = Hex(source.Guid);

                result.EntityPoses.Add(new EntityPose
                {
                    Index = source.Index,
                    Name = source.Name ?? "",
                    Guid = guid,
                    MatrixOffset = source.Span != null ? source.Span.Matrix : -1,
                    HasEntityCreatorStamp = body.HasEntityCreatorStamp,
                    EntityCreatorStamp = body.HasEntityCreatorStamp ? Hex(body.EntityCreatorStamp) : "",
                    HasOuterCreatorFlag = body.HasOuterCreatorFlag,
                    HasOuterCreatorStamp = body.HasOuterCreatorStamp,
                    OuterCreatorStamp = body.HasOuterCreatorStamp ? Hex(body.OuterCreatorStamp) : "",
                    DisablePatch = body.DisablePatch
                });

                foreach (WorldFile.ClassBody classBody in body.Classes)
                {
                    if (IsVisualMeshClass(classBody.Name))
                    {
                        string mesh = GetStringField(classBody, "ResourceFileName");
                        if (string.IsNullOrEmpty(mesh)) mesh = GetStringField(classBody, "ResourceFilePath");
                        if (!string.IsNullOrEmpty(mesh))
                            result.MeshRefs.Add(new MeshRef
                            {
                                EntityName = source.Name ?? "",
                                Guid = guid,
                                MeshFileName = mesh,
                                WorldMatrix = source.World,
                                MatrixOffset = source.Span.Matrix
                            });
                    }

                    if (classBody.Name == "eCSpeedTree_PS")
                    {
                        string spt = GetStringField(classBody, "ResourceFilePath");
                        if (string.IsNullOrEmpty(spt)) spt = GetStringField(classBody, "ResourceFileName");
                        if (!string.IsNullOrEmpty(spt))
                            result.SptRefs.Add(new SptRef
                            {
                                EntityName = source.Name ?? "",
                                Guid = guid,
                                SptFileName = spt,
                                WorldMatrix = source.World,
                                MatrixOffset = source.Span.Matrix
                            });
                    }
                }

                // Vegetation embeds nested mesh records in the opaque class tail.
                // Reuse the existing specialized decoder, but take entity framing,
                // matrix offset and class start from the shared WorldFile parser.
                if (i < world.Raw.Count && source.Span != null && source.Span.Valid)
                {
                    byte[] raw = world.Raw[i];
                    int matrixOffset = source.Span.Matrix - source.Span.Start;
                    int classCountOffset = matrixOffset + 251;
                    if (classCountOffset >= 0 && classCountOffset + 4 <= raw.Length)
                    {
                        int classCount = I32At(raw, classCountOffset);
                        if (classCount >= 0 && classCount <= 2000)
                        {
                            var cursor = new R(raw, table) { Pos = classCountOffset + 4 };
                            for (int ci = 0; ci < classCount; ci++)
                            {
                                ClassBlock block = ReadClass(cursor);
                                if (block.ClassName == "eCVegetation_PS")
                                    ReadVegMeshes(result, block);
                            }
                        }
                    }
                }
            }

            return result;
        }

        private static string GetStringField(WorldFile.ClassBody body, string name)
        {
            foreach (WorldFile.Field field in body.Fields)
                if (field.Name == name && field.Type != null &&
                    field.Type.IndexOf("String", StringComparison.OrdinalIgnoreCase) >= 0)
                    return field.Text ?? "";
            return "";
        }

        private static string Hex(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte value in bytes) sb.Append(value.ToString("X2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        private static void ReadEntity(R r, NodeFile nf, int idx)
        {
            int start = r.Pos;
            try
            {
                bool hasOuterCreator = r.Bool();
                bool disablePatch = r.Bool();
                Entity e = new Entity();
                e.Read(r);
                string outerCreatorGuid = hasOuterCreator && !disablePatch ? r.ReadHexBytes(20) : "";
                for (int ci = 0; ci < e.Classes.Count; ci++)
                {
                    ClassBlock c = e.Classes[ci];
                    if (IsVisualMeshClass(c.ClassName))
                    {
                        string mesh = c.GetStringProp("ResourceFileName");
                        if (string.IsNullOrEmpty(mesh)) mesh = c.GetStringProp("ResourceFilePath");
                        if (!string.IsNullOrEmpty(mesh))
                            nf.MeshRefs.Add(new MeshRef { EntityName = e.Name, Guid = e.Guid, MeshFileName = mesh, WorldMatrix = e.WorldMatrix, MatrixOffset = e.WorldMatrixOffset });
                    }
                    if (c.ClassName == "eCSpeedTree_PS")
                    {
                        string spt = c.GetStringProp("ResourceFilePath");
                        if (string.IsNullOrEmpty(spt)) spt = c.GetStringProp("ResourceFileName");
                        if (!string.IsNullOrEmpty(spt))
                            nf.SptRefs.Add(new SptRef { EntityName = e.Name, Guid = e.Guid, SptFileName = spt, WorldMatrix = e.WorldMatrix, MatrixOffset = e.WorldMatrixOffset });
                    }
                    if (c.ClassName == "eCVegetation_PS")
                        ReadVegMeshes(nf, c);
                }
                if (!string.IsNullOrEmpty(e.Guid) && e.WorldMatrixOffset >= 0)
                    nf.EntityPoses.Add(new EntityPose
                    {
                        Index = idx,
                        Name = e.Name,
                        Guid = e.Guid,
                        MatrixOffset = e.WorldMatrixOffset,
                        HasEntityCreatorStamp = e.HasEntityCreatorStamp,
                        EntityCreatorStamp = e.EntityCreatorStamp,
                        HasOuterCreatorFlag = hasOuterCreator,
                        HasOuterCreatorStamp = outerCreatorGuid.Length != 0,
                        OuterCreatorStamp = outerCreatorGuid,
                        DisablePatch = disablePatch
                    });
            }
            catch (Exception ex)
            {
                throw new InvalidDataException("entity[" + idx + "] at pos=" + start + ": " + ex.Message, ex);
            }
        }

        private static string HexHead(byte[] d)
        {
            int n = Math.Min(d.Length, 32);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < n; i++) { if (i > 0) sb.Append(' '); sb.Append(d[i].ToString("X2", CultureInfo.InvariantCulture)); }
            return sb.ToString();
        }

        private static bool IsVisualMeshClass(string cn)
            => cn == "eCVisualMeshDynamic_PS" || cn == "eCVisualMeshStatic_PS" || cn == "eCVisualMeshBase_PS";

        static readonly byte[] VegMagic = new byte[] { 1, 0, 1, 1, 0, 1 };

        // Mesh names sit in embedded eCVegetation_Mesh objects. Instances are the
        // eCVegetation_Grid that follows them: world-space position, quaternion, two scales.
        private static void ReadVegMeshes(NodeFile nf, ClassBlock c)
        {
            bool parsed = false;
            try { parsed = TryReadVegGrid(nf, c); }
            catch (Exception) { parsed = false; }
            if (!parsed) ReadVegMeshNames(nf, c);
        }

        private static void ReadVegMeshNames(NodeFile nf, ClassBlock c)
        {
            byte[] t = c.Tail;
            if (t == null || t.Length < 32 || c.Props.Count == 0) return;
            string[] table = c.Props[0].Table;
            if (table == null) return;
            int at = IndexOfBytes(t, 0, VegMagic);
            int guard = 0;
            while (at >= 2 && guard < 256)
            {
                guard++;
                int p = at - 2;
                int nameIdx = U16At(t, p + 8);
                int size = I32At(t, p + 17);
                int body = p + 21;
                if (nameIdx < 0 || nameIdx >= table.Length || size < 20 || body + size > t.Length
                    || table[nameIdx] != "eCVegetation_Mesh")
                {
                    at = IndexOfBytes(t, at + 6, VegMagic);
                    continue;
                }
                string file = VegMeshFile(t, table, body, body + size);
                if (file.Length > 0)
                {
                    bool known = false;
                    for (int i = 0; i < nf.VegetationMeshes.Count; i++)
                        if (string.Equals(nf.VegetationMeshes[i], file, StringComparison.OrdinalIgnoreCase)) known = true;
                    if (!known) nf.VegetationMeshes.Add(file);
                }
                int next = body + size;
                if (next <= at) next = at + 6;
                at = IndexOfBytes(t, next, VegMagic);
            }
        }

        private static string VegMeshFile(byte[] t, string[] table, int body, int end)
        {
            if (body + 6 > end) return "";
            int pc = I32At(t, body + 2);
            if (pc < 1 || pc > 32) return "";
            int q = body + 6;
            for (int i = 0; i < pc; i++)
            {
                if (q + 10 > end) return "";
                int ni = U16At(t, q); q += 2;
                q += 2;
                if (ni < 0 || ni >= table.Length) return "";
                q += 2;
                int psz = I32At(t, q); q += 4;
                if (psz < 0 || q + psz > end) return "";
                if (psz >= 2 && table[ni] == "MeshFilePath")
                {
                    int id = U16At(t, q);
                    if (id < 0 || id >= table.Length) return "";
                    string s = table[id];
                    if (string.IsNullOrEmpty(s)) return "";
                    return Path.GetFileName(s.Replace('/', '\\'));
                }
                q += psz;
            }
            return "";
        }

        // Tail layout, after the five properties: u16 version 2, bool, types, mesh counts,
        // then eCVegetation_Mesh subclasses, then eCVegetation_Grid (version 2, cell size,
        // rect, sparse nodes of 44-byte plants). Positions are already world space.
        private static bool TryReadVegGrid(NodeFile nf, ClassBlock c)
        {
            byte[] t = c.Tail;
            if (t == null || t.Length < 64 || c.Props.Count == 0) return false;
            string[] table = c.Props[0].Table;
            if (table == null) return false;
            int o = 0;
            if (U16At(t, o) != 2) return false;
            o += 2;
            if (t[o] != 1) return false;
            o += 1;
            if (o + 4 > t.Length) return false;
            int typeCount = I32At(t, o); o += 4;
            if (typeCount < 0 || typeCount > 16 || o + typeCount * 4 > t.Length) return false;
            o += typeCount * 4;
            if (o + 8 > t.Length) return false;
            int meshCount = I32At(t, o); o += 4;
            int meshIdCount = I32At(t, o); o += 4;
            if (meshCount < 0 || meshCount > 512 || meshIdCount < 0 || meshIdCount > 512) return false;
            var files = new Dictionary<int, string>();
            for (int i = 0; i < meshIdCount; i++)
            {
                if (o + 21 > t.Length || !MatchAt(t, o, VegMagic)) return false;
                int nameIdx = U16At(t, o + 6);
                if (nameIdx < 0 || nameIdx >= table.Length || table[nameIdx] != "eCVegetation_Mesh") return false;
                int size = I32At(t, o + 15);
                int body = o + 19;
                if (size < 20 || body + size > t.Length) return false;
                int mend = body + size;
                int after;
                string file = VegMeshFileAt(t, table, body, mend, out after);
                if (file.Length > 0) AddVegName(nf, file);
                if (after + 6 <= mend && file.Length > 0)
                {
                    int index = U16At(t, after + 4);
                    if (!files.ContainsKey(index)) files.Add(index, file);
                }
                o = mend;
                if (o + 4 <= t.Length && I32At(t, o) == unchecked((int)0xDEADC0DE)) o += 4;
            }
            if (o + 26 > t.Length) return false;
            if (U16At(t, o) != 2) return false;
            float nodeDim = BitConverter.ToSingle(t, o + 2);
            if (float.IsNaN(nodeDim) || float.IsInfinity(nodeDim) || nodeDim < 100f || nodeDim > 100000f) return false;
            o += 6 + 16;
            int nodeCount = I32At(t, o); o += 4;
            if (nodeCount < 0 || nodeCount > 200000) return false;
            var pending = new List<VegInst>();
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            for (int n = 0; n < nodeCount; n++)
            {
                if (o + 34 > t.Length) return false;
                o += 4;
                int nv = U16At(t, o); o += 2;
                if (nv != 1) return false;
                o += 24;
                int ec = I32At(t, o); o += 4;
                if (ec < 0 || ec > 2000000 || o + (long)ec * 44 > t.Length) return false;
                for (int e = 0; e < ec; e++)
                {
                    int at = o;
                    o += 44;
                    int meshIndex = U16At(t, at + 2);
                    string meshFile;
                    if (!files.TryGetValue(meshIndex, out meshFile) || meshFile.Length == 0) continue;
                    float x = BitConverter.ToSingle(t, at + 4);
                    float y = BitConverter.ToSingle(t, at + 8);
                    float z = BitConverter.ToSingle(t, at + 12);
                    if (!WorldIndex.SanePos(x, y, z)) continue;
                    float sw = BitConverter.ToSingle(t, at + 32);
                    float sh = BitConverter.ToSingle(t, at + 36);
                    if (!SaneVegScale(sw) || !SaneVegScale(sh)) continue;
                    float[] wm = PlantFileMatrix(x, y, z,
                        BitConverter.ToSingle(t, at + 16), BitConverter.ToSingle(t, at + 20),
                        BitConverter.ToSingle(t, at + 24), BitConverter.ToSingle(t, at + 28), sw, sh);
                    pending.Add(new VegInst { MeshFileName = meshFile, WorldMatrix = wm });
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                    if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
                }
            }
            nf.VegetationRaw = pending.Count;
            if (pending.Count >= 8)
            {
                int axes = 0;
                if (maxX - minX > 100f) axes++;
                if (maxY - minY > 100f) axes++;
                if (maxZ - minZ > 100f) axes++;
                if (axes < 2) return true;
            }
            for (int i = 0; i < pending.Count; i++) nf.Vegetation.Add(pending[i]);
            return true;
        }

        private static void AddVegName(NodeFile nf, string file)
        {
            for (int i = 0; i < nf.VegetationMeshes.Count; i++)
                if (string.Equals(nf.VegetationMeshes[i], file, StringComparison.OrdinalIgnoreCase)) return;
            nf.VegetationMeshes.Add(file);
        }

        private static string VegMeshFileAt(byte[] t, string[] table, int body, int end, out int after)
        {
            after = body;
            if (body + 6 > end) return "";
            int pc = I32At(t, body + 2);
            if (pc < 1 || pc > 32) return "";
            int q = body + 6;
            string found = "";
            for (int i = 0; i < pc; i++)
            {
                if (q + 10 > end) { after = q; return found; }
                int ni = U16At(t, q); q += 2;
                q += 4;
                int psz = I32At(t, q); q += 4;
                if (psz < 0 || q + psz > end) { after = q; return found; }
                if (psz >= 2 && ni >= 0 && ni < table.Length && table[ni] == "MeshFilePath")
                {
                    int id = U16At(t, q);
                    if (id >= 0 && id < table.Length && !string.IsNullOrEmpty(table[id]))
                        found = Path.GetFileName(table[id].Replace('/', '\\'));
                }
                q += psz;
            }
            after = q;
            return found;
        }

        private static bool SaneVegScale(float s)
        {
            if (float.IsNaN(s) || float.IsInfinity(s)) return false;
            float a = Math.Abs(s);
            return a >= 0.01f && a <= 100f;
        }

        // File space, same layout as other sector instances. Height is engine Y. ShiftMatrix happens at place.
        private static float[] PlantFileMatrix(float x, float y, float z, float qx, float qy, float qz, float qw, float sw, float sh)
        {
            float len = qx * qx + qy * qy + qz * qz + qw * qw;
            Quaternion q = len > 1e-8f ? Quaternion.Normalize(new Quaternion(qx, qy, qz, qw)) : Quaternion.Identity;
            Matrix4x4 m = Matrix4x4.CreateFromQuaternion(q);
            m.M11 *= sw; m.M12 *= sw; m.M13 *= sw;
            m.M21 *= sh; m.M22 *= sh; m.M23 *= sh;
            m.M31 *= sw; m.M32 *= sw; m.M33 *= sw;
            m.M41 = x; m.M42 = y; m.M43 = z; m.M44 = 1f;
            return new float[]
            {
                m.M11, m.M12, m.M13, m.M14,
                m.M21, m.M22, m.M23, m.M24,
                m.M31, m.M32, m.M33, m.M34,
                m.M41, m.M42, m.M43, m.M44
            };
        }

        private static bool MatchAt(byte[] d, int p, byte[] m)
        {
            if (p < 0 || p + m.Length > d.Length) return false;
            for (int i = 0; i < m.Length; i++) if (d[p + i] != m[i]) return false;
            return true;
        }

        private static int IndexOfBytes(byte[] d, int from, byte[] m)
        {
            for (int i = from; i + m.Length <= d.Length; i++)
                if (MatchAt(d, i, m)) return i;
            return -1;
        }

        private static int U16At(byte[] d, int p) => (d[p] & 0xFF) | ((d[p + 1] & 0xFF) << 8);
        private static int I32At(byte[] d, int p) => (d[p] & 0xFF) | ((d[p + 1] & 0xFF) << 8) | ((d[p + 2] & 0xFF) << 16) | (d[p + 3] << 24);

        private sealed class Entity
        {
            public string Name = "";
            public string Guid = "";
            public bool HasEntityCreatorStamp;
            public string EntityCreatorStamp = "";
            public float[] WorldMatrix = new float[16];
            public int WorldMatrixOffset = -1;
            public readonly List<ClassBlock> Classes = new List<ClassBlock>();

            public void Read(R r)
            {
                int spatialVer = r.U16(); // 0x23
                HasEntityCreatorStamp = r.Bool();
                if (HasEntityCreatorStamp) EntityCreatorStamp = r.ReadHexBytes(20);
                r.Skip(24);
                r.Skip(60);
                int eVer = r.U16();
                if (eVer != 0x53) { r.U16(); int e3 = r.U16(); if (e3 == 0x53) { r.U16(); } else { r.Pos -= 6; r.U16(); r.U16(); } }
                else { r.U16(); }
                Guid = r.ReadGuid();
                r.Bool(); r.Bool(); r.Bool(); r.Bool(); r.Bool(); r.Bool(); r.Bool();
                r.F32();
                r.U16();
                r.U8();
                r.Bool(); r.Bool(); r.Bool();
                Name = r.Entry();
                int posAfterName = r.Pos;
                int matPos = DetectWorldMatrixPos(r, posAfterName);
                int extra = matPos - posAfterName;
                r.Pos = matPos;
                WorldMatrixOffset = matPos;
                for (int mi = 0; mi < 16; mi++) WorldMatrix[mi] = r.F32();
                r.Skip(64 - extra);
                r.Skip(24); r.Skip(24); r.Skip(24); r.Skip(16); r.Skip(16);
                r.F32();
                r.Bool();
                r.F32();
                r.Skip(8);
                r.F32();
                r.Bool();
                r.Bool();
                int classCount = r.I32();
                if (classCount < 0 || classCount > 100000)
                {
                    bool fixedCount = false;
                    for (int skip = 0; skip < 4 && !fixedCount; skip++)
                    {
                        int alt = r.PeekI32(); r.I32();
                        if (alt >= 0 && alt <= 100000) { classCount = alt; fixedCount = true; }
                    }
                    if (!fixedCount) throw new InvalidDataException("bad classCount=" + classCount + " entity=" + Name + " pos=" + (r.Pos - 4) + " posAfterName=" + posAfterName);
                }
                for (int i = 0; i < classCount; i++)
                {
                    int cp = r.Pos;
                    try { Classes.Add(ReadClass(r)); }
                    catch (Exception ex)
                    {
                        throw new InvalidDataException("class[" + i + "/" + classCount + "] entity=" + Name + " at " + cp + " posAfterName=" + posAfterName + " classCountPos=" + (cp - 4) + ": " + ex.Message, ex);
                    }
                }
            }

            private static bool LooksLikeMatrix(byte[] d, int p, int end)
            {
                if (p < 0 || p + 64 > end) return false;
                for (int i = 0; i < 16; i++)
                {
                    int off = p + i * 4;
                    float f = BitConverter.ToSingle(d, off);
                    if (float.IsNaN(f) || float.IsInfinity(f) || Math.Abs(f) > 1.0e7f) return false;
                }
                float m3 = BitConverter.ToSingle(d, p + 12);
                float m7 = BitConverter.ToSingle(d, p + 28);
                float m11 = BitConverter.ToSingle(d, p + 44);
                float m15 = BitConverter.ToSingle(d, p + 60);
                return Math.Abs(m3) < 0.01f && Math.Abs(m7) < 0.01f && Math.Abs(m11) < 0.01f && Math.Abs(m15 - 1.0f) < 0.01f;
            }

            private static int ReadClassCountAt(R r, int posAfterName, int extra)
            {
                int p = posAfterName + extra + 64 + (64 - extra) + 24 + 24 + 24 + 16 + 16 + 4 + 1 + 4 + 8 + 4 + 1 + 1;
                if (p + 4 > r.End) return -1;
                return BitConverter.ToInt32(r.D, p);
            }

            private static int DetectWorldMatrixPos(R r, int posAfterName)
            {
                bool a = LooksLikeMatrix(r.D, posAfterName, r.End);
                bool b = LooksLikeMatrix(r.D, posAfterName + 4, r.End);
                if (b && !a) return posAfterName + 4;
                if (a && !b) return posAfterName;
                if (b && a)
                {
                    int c4 = ReadClassCountAt(r, posAfterName, 4);
                    int c0 = ReadClassCountAt(r, posAfterName, 0);
                    bool p4 = c4 >= 0 && c4 <= 100000;
                    bool p0 = c0 >= 0 && c0 <= 100000;
                    if (p4 && !p0) return posAfterName + 4;
                    if (p0 && !p4) return posAfterName;
                    return posAfterName + 4;
                }
                return posAfterName;
            }
        }

        private sealed class ClassBlock
        {
            public string ClassName = "";
            public byte[] Tail = Array.Empty<byte>();
            public readonly List<Prop> Props = new List<Prop>();
            public string GetStringProp(string name)
            {
                for (int i = 0; i < Props.Count; i++) if (Props[i].Name == name) return Props[i].AsString();
                return null;
            }
        }

        private sealed class Prop
        {
            public string Name = "";
            public string Type = "";
            public byte[] Value = Array.Empty<byte>();
            public string[]? Table;
            public string AsString()
            {
                if (Value == null) return "";
                if (Table != null)
                {
                    if (Value.Length >= 2)
                    {
                        int idx = (Value[0] & 0xFF) | ((Value[1] & 0xFF) << 8);
                        if (idx >= 0 && idx < Table.Length) return Table[idx];
                    }
                    return "";
                }
                if (Value.Length >= 2)
                {
                    int len = (Value[0] & 0xFF) | ((Value[1] & 0xFF) << 8);
                    if (len >= 0 && 2 + len <= Value.Length) return Encoding.Latin1.GetString(Value, 2, len);
                }
                return Encoding.Latin1.GetString(Value).Trim();
            }
        }

        private static readonly byte[] SUB_CLASS_IDENTIFIER = new byte[] { 1, 0, 1, 1, 0, 1 };
        private static readonly byte[] TYPE_TO_VERSION_FILLER = new byte[] { 1, 0, 0, 0x53, 0 };

        private static ClassBlock ReadClass(R r)
        {
            int start = r.Pos;
            try
            {
                int classVersion = r.U16();
                r.Expect(SUB_CLASS_IDENTIFIER);
                string className = r.Entry();
                r.Skip(TYPE_TO_VERSION_FILLER.Length);
                int ver = r.U16();
                int size = r.I32();
                int endPos = r.Pos + size;
                int propertyClassVersion = r.U16();
                int propertyCount = r.I32();
                if (propertyCount < 0 || propertyCount > 100000) throw new InvalidDataException("bad propertyCount=" + propertyCount + " cls=" + className);
                ClassBlock cb = new ClassBlock { ClassName = className };
                for (int i = 0; i < propertyCount; i++)
                {
                    Prop p = new Prop();
                    p.Name = r.Entry();
                    p.Type = r.Entry();
                    r.U16(); // magic
                    int psize = r.I32();
                    p.Value = r.Bytes(psize);
                    p.Table = r.Table;
                    cb.Props.Add(p);
                }
                if (endPos < r.Pos || endPos > r.End) throw new InvalidDataException("bad class end=" + endPos + " pos=" + r.Pos + " end=" + r.End + " cls=" + className);
                int tail = endPos - r.Pos;
                if (tail > 0 && className == "eCVegetation_PS" && tail < 8000000)
                    cb.Tail = r.Bytes(tail);
                else
                    r.Pos = endPos;
                int dead = r.I32();
                if (dead != unchecked((int)0xDEADC0DE)) throw new InvalidDataException("bad deadcode=" + dead.ToString("X8", CultureInfo.InvariantCulture) + " cls=" + className + " endPos=" + endPos);
                return cb;
            }
            catch (Exception ex) { throw new InvalidDataException("class at pos=" + start + " : " + ex.Message, ex); }
        }

        private sealed class R
        {
            public readonly byte[] D;
            public int Pos;
            public readonly int End;
            public readonly string[]? Table;

            public R(byte[] data) : this(data, null) { }

            public R(byte[] data, string[] table)
            {
                D = data;
                if (table != null)
                {
                    Table = table;
                    End = data.Length;
                    return;
                }
                string[]? t = null;
                int pStart = 0;
                int pEnd = data.Length;
                if (data.Length >= 14 && Ascii(data, 0, 8) == "GENOMFLE")
                {
                    int tableOffset = I32At(data, 10);
                    pStart = 14; pEnd = tableOffset;
                    if (pEnd < pStart || pEnd > data.Length) throw new InvalidDataException("GENOMFLE string table offset out of range");
                    int p = tableOffset;
                    if (I32At(data, p) != unchecked((int)0xDEADBEEF)) throw new InvalidDataException("GENOMFLE string table magic mismatch");
                    p += 4;
                    int flag = data[p++] & 0xFF;
                    var list = new List<string>();
                    if (flag != 0)
                    {
                        int count = I32At(data, p); p += 4;
                        if (count < 0 || count > data.Length) throw new InvalidDataException("GENOMFLE string table count");
                        for (int i = 0; i < count; i++)
                        {
                            int len = U16At(data, p); p += 2;
                            if (p + len > data.Length) throw new InvalidDataException("GENOMFLE string table truncated");
                            list.Add(Encoding.Latin1.GetString(data, p, len));
                            p += len;
                        }
                    }
                    t = list.ToArray();
                }
                Table = t; Pos = pStart; End = pEnd;
            }

            static string Ascii(byte[] d, int o, int n) => Encoding.Latin1.GetString(d, o, n);
            static int U16At(byte[] d, int p) => (d[p] & 0xFF) | ((d[p + 1] & 0xFF) << 8);
            static int I32At(byte[] d, int p) => (d[p] & 0xFF) | ((d[p + 1] & 0xFF) << 8) | ((d[p + 2] & 0xFF) << 16) | (d[p + 3] << 24);

            public int U8() { if (Pos >= End) throw new EndOfStreamException(); return D[Pos++] & 0xFF; }
            public int U16() { if (Pos + 2 > End) throw new EndOfStreamException(); int v = U16At(D, Pos); Pos += 2; return v; }
            public int I32() { if (Pos + 4 > End) throw new EndOfStreamException(); int v = I32At(D, Pos); Pos += 4; return v; }
            public int PeekI32() { if (Pos + 4 > End) return -1; return I32At(D, Pos); }
            public float F32() => BitConverter.ToSingle(BitConverter.GetBytes(I32()), 0);
            public bool Bool() => U8() != 0;
            public void Skip(int n) { if (n < 0 || Pos + n > End) throw new InvalidDataException("bad skip=" + n + " at pos=" + Pos + " end=" + End); Pos += n; }
            public byte[] Bytes(int n) { if (n < 0 || n > End - Pos) throw new InvalidDataException("bad bytes len=" + n + " at pos=" + Pos + " rem=" + (End - Pos)); byte[] b = new byte[n]; Buffer.BlockCopy(D, Pos, b, 0, n); Pos += n; return b; }
            public void Expect(byte[] e) { for (int i = 0; i < e.Length; i++) { int got = Pos < End ? (D[Pos] & 0xFF) : -1; int want = e[i] & 0xFF; if (got != want) throw new InvalidDataException("bad magic at " + Pos); Pos++; } }
            public string Entry()
            {
                if (Table != null)
                {
                    int idx = U16();
                    if (idx < 0 || idx >= Table.Length) throw new InvalidDataException("string table index=" + idx + " size=" + Table.Length + " pos=" + (Pos - 2));
                    return Table[idx];
                }
                int len = U16();
                if (len < 0 || Pos + len > End) throw new InvalidDataException("bad string len=" + len + " at pos=" + (Pos - 2));
                string s = Encoding.Latin1.GetString(D, Pos, len); Pos += len; return s;
            }
            public string ReadGuid() => ReadHexBytes(16);
            public string ReadHexBytes(int count)
            {
                byte[] b = Bytes(count);
                var sb = new StringBuilder(count * 2);
                for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("X2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }
    }
}
