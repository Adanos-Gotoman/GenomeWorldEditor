using GenomeWorldEditor.Dx11.Formats;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// GENOMFLE world (.lrentdat/.node) reader/editor (move/save bytes).
    /// Ported from genome-re/android-app (g3.xcmsh.WorldFile) / desktop Genome.Core.WorldFile.
    /// </summary>
    public sealed partial class WorldFile
    {
        public sealed class Entity
        {
            public string Name = "";
            public byte[] Guid = new byte[16];
            // Legacy LRENTDAT creator field retained for existing callers.
            public byte[] CreatorGuid = new byte[20];
            public bool HasCreatorGuid;
            // Normalized framing evidence shared by NODE and LRENTDAT.
            public byte[] EntityCreatorStamp = new byte[20];
            public bool HasEntityCreatorStamp;
            public byte[] OuterCreatorStamp = new byte[20];
            public bool HasOuterCreatorFlag;
            public bool HasOuterCreatorStamp;
            // Persisted dynamic LRENTDAT envelope versions (gCEntity then eCDynamicEntity).
            public int LrentEntityVersion;
            public int DynamicEntityVersion;
            public bool DisablePatch;
            public float[] World = new float[16];
            public string Mesh;
            public string Source = "";
            public int Index;
            public Span Span = new Span();
            public float[] TreeMin = new float[3];
            public float[] TreeMax = new float[3];
            public float[] NodeMin = new float[3];
            public float[] NodeMax = new float[3];
            public List<string> Classes = new List<string>();
        }

        public sealed class Span
        {
            public int Start;
            public int End;
            public int Name;
            public int Guid;
            public int Matrix;
            public int Vis = -1;
            public bool Valid;
        }

        public string Path;
        public byte[] Src;
        public bool IsLrent;
        public List<Entity> Ents = new List<Entity>();
        public List<byte[]> Raw = new List<byte[]>();
        public List<bool> Deleted = new List<bool>();
        public List<int[]> Links = new List<int[]>();
        public List<string> Table = new List<string>();
        public Dictionary<string, int> StrIdx = new Dictionary<string, int>(StringComparer.Ordinal);
        public int CountOff;
        public int LinksBeg;
        public int LinksEnd;
        public bool Dirty;
        public bool TableChanged;
        public byte[] OrigRoot = new byte[24];

        private WorldFile(string path, byte[] data, bool isLrent)
        {
            Path = path;
            Src = data;
            IsLrent = isLrent;
        }

        public static WorldFile Open(byte[] d, string path)
        {
            if (d == null || d.Length < 22) throw new InvalidDataException("file too small");
            if (Encoding.ASCII.GetString(d, 0, 8) != "GENOMFLE") throw new InvalidDataException("old/unsupported format (need GENOMFLE)");
            bool isLrent = d.Length >= 22 && Encoding.ASCII.GetString(d, 14, 8) == "GENOMEDL";
            R r = Genome(d);
            WorldFile wf = new WorldFile(path, d, isLrent);
            if (r.Table != null)
            {
                for (int i = 0; i < r.Table.Length; i++)
                {
                    string s = r.Table[i];
                    wf.Table.Add(s);
                    if (!wf.StrIdx.ContainsKey(s)) wf.StrIdx[s] = wf.Table.Count - 1;
                }
            }
            if (isLrent)
            {
                r.Pos = 22;
                int v = r.U16();
                if (v != 0x53) throw new InvalidDataException("lrentdat version not supported: 0x" + v.ToString("X"));
                r.Skip(6); r.Str(); r.Skip(5);
                r.U16(); r.U32(); r.U16();
                int nprops = (int)r.U32();
                for (int i = 0; i < nprops; i++) { r.Str(); r.Str(); r.U16(); int sz = r.I32(); r.Skip(sz); }
                r.U16(); r.Skip(33);
            }
            else
            {
                r.Pos = 14;
                int v = r.U16();
                if (v != 0x53) throw new InvalidDataException("node version not supported: 0x" + v.ToString("X"));
            }
            List<Entity> ents = ReadEntities(r, path, isLrent);
            wf.Ents.AddRange(ents);
            wf.CountOff = r.CountOff;
            wf.LinksBeg = r.LinksStart;
            wf.LinksEnd = r.LinksEnd;
            for (int i = 0; i < r.Links.Count; i++) wf.Links.Add(new int[] { r.Links[i][0], r.Links[i][1] });
            for (int i = 0; i < ents.Count; i++)
            {
                Entity e = ents[i];
                byte[] raw = new byte[e.Span.End - e.Span.Start];
                Buffer.BlockCopy(d, e.Span.Start, raw, 0, raw.Length);
                wf.Raw.Add(raw);
                wf.Deleted.Add(false);
            }
            if (ents.Count > 0)
            {
                Entity e0 = ents[0];
                int o = e0.Span.Matrix - e0.Span.Start + 128;
                if (o + 24 <= wf.Raw[0].Length) Buffer.BlockCopy(wf.Raw[0], o, wf.OrigRoot, 0, 24);
            }
            return wf;
        }

        private static List<Entity> ReadEntities(R r, string source, bool isLrent)
        {
            int n = r.I32();
            if (n < 0 || n > 10000000) throw new InvalidDataException("bad entity count " + n);
            List<Entity> ents = new List<Entity>(Math.Max(0, n));
            r.CountOff = r.Pos - 4;
            for (int i = 0; i < n; i++)
            {
                Entity e = new Entity();
                e.Source = source;
                e.Index = i;
                e.Span.Start = r.Pos;
                e.Span.Vis = -1;
                if (isLrent) ReadLrentEntity(r, e); else ReadNodeEntity(r, e);
                e.Span.End = r.Pos;
                e.Span.Valid = true;
                ents.Add(e);
            }
            r.LinksStart = r.Pos;
            while (true)
            {
                int a = r.I32();
                int b = r.I32();
                if (a == -1) break;
                r.Links.Add(new int[] { a, b });
            }
            r.LinksEnd = r.Pos;
            return ents;
        }

        private static void ReadLrentEntity(R r, Entity e)
        {
            e.LrentEntityVersion = r.U16();
            e.DynamicEntityVersion = r.U16();
            // Native Read@eCDynamicEntity consumes bCPropertyID only when the creator
            // byte is exactly 1. Do not treat arbitrary nonzero values as a present stamp.
            bool creator = r.U8() == 1;
            e.HasEntityCreatorStamp = creator;
            if (creator)
            {
                r.Require(20, "LRENTDAT creator stamp");
                for (int i = 0; i < 20; i++)
                {
                    byte value = r.D[r.Pos + i];
                    e.CreatorGuid[i] = value;
                    e.EntityCreatorStamp[i] = value;
                }
                r.Skip(20);
                e.HasCreatorGuid = true;
            }
            ReadEntityCommon(r, e);
        }

        private static void ReadNodeEntity(R r, Entity e)
        {
            e.HasOuterCreatorFlag = r.U8() != 0;
            e.DisablePatch = r.U8() != 0;
            r.U16(); // spatial record version
            e.HasEntityCreatorStamp = r.U8() != 0;
            if (e.HasEntityCreatorStamp)
            {
                r.Require(20, "NODE entity creator stamp");
                for (int i = 0; i < 20; i++) e.EntityCreatorStamp[i] = r.D[r.Pos + i];
                r.Skip(20);
            }
            e.Span.Vis = r.Pos;
            r.Skip(24 + 60);
            ReadEntityCommon(r, e);
            if (e.HasOuterCreatorFlag && !e.DisablePatch)
            {
                r.Require(20, "NODE outer creator stamp");
                for (int i = 0; i < 20; i++) e.OuterCreatorStamp[i] = r.D[r.Pos + i];
                r.Skip(20);
                e.HasOuterCreatorStamp = true;
            }
        }

        private static void ReadEntityCommon(R r, Entity e)
        {
            int ev = r.U16();
            if (ev != 0x53) throw new InvalidDataException("eCEntity version unsupported: 0x" + ev.ToString("X"));
            r.U16();
            e.Span.Guid = r.Pos;
            r.Require(16, "entity GUID");
            for (int i = 0; i < 16; i++) e.Guid[i] = r.D[r.Pos + i];
            r.Skip(20);
            r.Skip(7);
            r.F32();
            r.Skip(2 + 1 + 3);
            e.Span.Name = r.Pos;
            e.Name = r.Str();
            e.Span.Matrix = r.Pos;
            for (int i = 0; i < 16; i++) e.World[i] = r.F32();
            r.Skip(64);
            ReadVec3(r, e.TreeMin); ReadVec3(r, e.TreeMax);
            r.Skip(24);
            ReadVec3(r, e.NodeMin); ReadVec3(r, e.NodeMax);
            r.Skip(32);
            r.F32(); r.U8(); r.F32(); r.U32(); r.F32(); r.Skip(2);
            int n = r.I32();
            if (n < 0 || n > 2000) throw new InvalidDataException("bad class count " + n);
            for (int i = 0; i < n; i++) ReadClass(r, e);
        }

        private static void ReadClass(R r, Entity e)
        {
            r.U16();
            r.Skip(6);
            string name = r.Str();
            e.Classes.Add(name);
            r.Skip(5);
            int end = PropsBodyEnd(r);
            if (end < r.Pos || end > r.D.Length) throw new InvalidDataException("bad class size " + name);
            r.Pos = end;
            if (r.U32() != 0xDEADC0DEu) throw new InvalidDataException("missing DEADC0DE for " + name);
        }

        private static int PropsBodyEnd(R r)
        {
            r.U16();
            uint bodySize = r.U32();
            long endLong = (long)r.Pos + bodySize;
            if (endLong < r.Pos || endLong > r.Limit)
                throw new InvalidDataException("WorldFile class body exceeds its parent boundary at 0x" + r.Pos.ToString("X"));
            int end = (int)endLong;
            int previousLimit = r.PushLimit(end);
            try
            {
                r.U16();
                uint rawPropertyCount = r.U32();
                if (rawPropertyCount > 500000)
                    throw new InvalidDataException("WorldFile property count exceeds limit at 0x" + r.Pos.ToString("X"));
                int propertyCount = (int)rawPropertyCount;
                for (int i = 0; i < propertyCount; i++)
                {
                    r.Str();
                    r.Str();
                    r.U16();
                    int payloadSize = r.I32();
                    if (payloadSize < 0)
                        throw new InvalidDataException("negative WorldFile property payload size at 0x" + r.Pos.ToString("X"));
                    r.Skip(payloadSize);
                }
                r.U16();
            }
            finally
            {
                r.RestoreLimit(previousLimit);
            }
            return end;
        }

        private static void ReadVec3(R r, float[] o) { o[0] = r.F32(); o[1] = r.F32(); o[2] = r.F32(); }

        /// <summary>
        /// Append a copy of an existing entity. The class bytes stay the donor's until RetargetVisual.
        /// GUID is 16 raw bytes. Matrix is 16 file-space floats.
        /// Local matrix is world * inverse(parent), or the world matrix when there is no parent.
        /// The two cull spheres move with the box. An optional file-space AABB replaces the shifted donor box.
        /// A parent link is copied.
        /// </summary>
        public bool CloneLike(int donor, byte[] guid16, float[] fileMatrix, float[] boxMin = null, float[] boxMax = null)
        {
            if (donor < 0 || donor >= Ents.Count || donor >= Raw.Count) return false;
            if (Deleted[donor] || guid16 == null || guid16.Length < 16 || fileMatrix == null || fileMatrix.Length < 16) return false;
            Entity src = Ents[donor];
            if (!src.Span.Valid) return false;
            int gOff = src.Span.Guid - src.Span.Start;
            int mOff = src.Span.Matrix - src.Span.Start;
            byte[] raw = Raw[donor];
            if (gOff < 0 || mOff < 0 || gOff + 16 > raw.Length || mOff + 232 > raw.Length) return false;
            byte[] copy = new byte[raw.Length];
            Buffer.BlockCopy(raw, 0, copy, 0, raw.Length);
            Buffer.BlockCopy(guid16, 0, copy, gOff, 16);
            for (int i = 0; i < 16; i++)
            {
                byte[] fb = BitConverter.GetBytes(fileMatrix[i]);
                Buffer.BlockCopy(fb, 0, copy, mOff + i * 4, 4);
            }
            float ox = src.World[12], oy = src.World[13], oz = src.World[14];
            float dx = fileMatrix[12] - ox, dy = fileMatrix[13] - oy, dz = fileMatrix[14] - oz;
            bool turned = false;
            for (int i = 0; i < 12; i++)
                if (Math.Abs(fileMatrix[i] - src.World[i]) > 0.0001f) { turned = true; break; }
            bool haveBox = boxMin != null && boxMax != null && boxMin.Length >= 3 && boxMax.Length >= 3
                && Finite3(boxMin) && Finite3(boxMax);
            if (haveBox)
                WriteCloneBox(copy, mOff, dx, dy, dz, ox, oy, oz, src, boxMin, boxMax);
            else
            {
                ShiftBox(copy, mOff + 128, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 140, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 176, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 188, dx, dy, dz, ox, oy, oz);
                MoveCloneSpheres(copy, mOff, dx, dy, dz, turned);
            }
            float[] parent = null;
            int pi = ParentIndex(donor);
            if (pi >= 0 && Ents[pi].World != null && Ents[pi].World.Length >= 16)
                parent = Ents[pi].World;
            WriteCloneLocal(copy, mOff, fileMatrix, parent);
            int neu = Ents.Count;
            int linkCount = Links.Count;
            for (int li = 0; li < linkCount; li++)
            {
                int[] l = Links[li];
                if (l[1] == donor && l[0] != donor)
                    Links.Add(new int[] { l[0], neu });
            }
            Entity e = new Entity();
            e.Name = src.Name;
            e.Source = src.Source;
            e.Index = neu;
            Buffer.BlockCopy(guid16, 0, e.Guid, 0, 16);
            for (int i = 0; i < 16; i++) e.World[i] = fileMatrix[i];
            e.Span.Start = 0;
            e.Span.End = copy.Length;
            e.Span.Guid = gOff;
            e.Span.Matrix = mOff;
            e.Span.Valid = true;
            Ents.Add(e);
            Raw.Add(copy);
            Deleted.Add(false);
            Dirty = true;
            return true;
        }

        /// <summary>
        /// Copy one entity from another file into this empty document and keep it as a root.
        /// The donor string table is taken once, so the class bytes keep their indexes.
        /// A second mesh has to come from that same table.
        /// </summary>
        public bool AdoptRoot(WorldFile donorFile, int donor, byte[] guid16, float[] fileMatrix, float[] boxMin = null, float[] boxMax = null)
        {
            if (donorFile == null || donor < 0 || donor >= donorFile.Ents.Count || donor >= donorFile.Raw.Count) return false;
            if (donorFile.Deleted[donor] || guid16 == null || guid16.Length < 16 || fileMatrix == null || fileMatrix.Length < 16) return false;
            if (Table.Count == 0)
            {
                if (!CopyTable(donorFile)) return false;
            }
            else if (!SameTable(donorFile)) return false;
            Entity src = donorFile.Ents[donor];
            if (!src.Span.Valid) return false;
            int gOff = src.Span.Guid - src.Span.Start;
            int mOff = src.Span.Matrix - src.Span.Start;
            byte[] raw = donorFile.Raw[donor];
            if (gOff < 0 || mOff < 0 || gOff + 16 > raw.Length || mOff + 232 > raw.Length) return false;
            byte[] copy = new byte[raw.Length];
            Buffer.BlockCopy(raw, 0, copy, 0, raw.Length);
            Buffer.BlockCopy(guid16, 0, copy, gOff, 16);
            for (int i = 0; i < 16; i++)
                Buffer.BlockCopy(BitConverter.GetBytes(fileMatrix[i]), 0, copy, mOff + i * 4, 4);
            float ox = src.World[12], oy = src.World[13], oz = src.World[14];
            float dx = fileMatrix[12] - ox, dy = fileMatrix[13] - oy, dz = fileMatrix[14] - oz;
            bool haveBox = boxMin != null && boxMax != null && boxMin.Length >= 3 && boxMax.Length >= 3
                && Finite3(boxMin) && Finite3(boxMax);
            if (haveBox)
                WriteCloneBox(copy, mOff, dx, dy, dz, ox, oy, oz, src, boxMin, boxMax);
            else
            {
                ShiftBox(copy, mOff + 128, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 140, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 176, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 188, dx, dy, dz, ox, oy, oz);
                bool turned = false;
                for (int i = 0; i < 12; i++)
                    if (Math.Abs(fileMatrix[i] - src.World[i]) > 0.0001f) { turned = true; break; }
                MoveCloneSpheres(copy, mOff, dx, dy, dz, turned);
            }
            WriteCloneLocal(copy, mOff, fileMatrix, null);
            Entity e = new Entity();
            e.Name = src.Name;
            e.Source = src.Source;
            e.Index = Ents.Count;
            e.Mesh = src.Mesh;
            if (src.Classes != null) e.Classes.AddRange(src.Classes);
            Buffer.BlockCopy(guid16, 0, e.Guid, 0, 16);
            for (int i = 0; i < 16; i++) e.World[i] = fileMatrix[i];
            e.Span.Start = 0;
            e.Span.End = copy.Length;
            e.Span.Guid = gOff;
            e.Span.Matrix = mOff;
            e.Span.Valid = true;
            Ents.Add(e);
            Raw.Add(copy);
            Deleted.Add(false);
            Dirty = true;
            return true;
        }

        /// <summary>
        /// Copy one node entity from another file and remap its string indexes into this file.
        /// The new entity stays a root. A tree can enter a node that already holds a building.
        /// </summary>
        public bool AdoptForeign(WorldFile donorFile, int donor, byte[] guid16, float[] fileMatrix, float[] boxMin = null, float[] boxMax = null)
        {
            if (IsLrent || donorFile == null || donorFile.IsLrent) return false;
            if (donor < 0 || donor >= donorFile.Ents.Count || donor >= donorFile.Raw.Count) return false;
            if (donorFile.Deleted[donor] || guid16 == null || guid16.Length < 16 || fileMatrix == null || fileMatrix.Length < 16) return false;
            Entity src = donorFile.Ents[donor];
            if (!src.Span.Valid) return false;
            int gOff = src.Span.Guid - src.Span.Start;
            int mOff = src.Span.Matrix - src.Span.Start;
            byte[] raw = donorFile.Raw[donor];
            if (gOff < 0 || mOff < 0 || gOff + 16 > raw.Length || mOff + 232 > raw.Length) return false;
            int[] strMap = new int[donorFile.Table.Count];
            for (int si = 0; si < strMap.Length; si++)
            {
                int mapped = Intern(donorFile.Table[si] ?? "");
                if (mapped < 0) return false;
                strMap[si] = mapped;
            }
            byte[] copy = new byte[raw.Length];
            Buffer.BlockCopy(raw, 0, copy, 0, raw.Length);
            if (!PatchNodeStrings(copy, donorFile.Table, idx =>
            {
                if (idx >= 0 && idx < strMap.Length) return strMap[idx];
                return Intern("");
            })) return false;
            Buffer.BlockCopy(guid16, 0, copy, gOff, 16);
            for (int i = 0; i < 16; i++)
                Buffer.BlockCopy(BitConverter.GetBytes(fileMatrix[i]), 0, copy, mOff + i * 4, 4);
            float ox = src.World[12], oy = src.World[13], oz = src.World[14];
            float dx = fileMatrix[12] - ox, dy = fileMatrix[13] - oy, dz = fileMatrix[14] - oz;
            bool haveBox = boxMin != null && boxMax != null && boxMin.Length >= 3 && boxMax.Length >= 3
                && Finite3(boxMin) && Finite3(boxMax);
            if (haveBox)
                WriteCloneBox(copy, mOff, dx, dy, dz, ox, oy, oz, src, boxMin, boxMax);
            else
            {
                ShiftBox(copy, mOff + 128, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 140, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 176, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 188, dx, dy, dz, ox, oy, oz);
                bool turned = false;
                for (int i = 0; i < 12; i++)
                    if (Math.Abs(fileMatrix[i] - src.World[i]) > 0.0001f) { turned = true; break; }
                MoveCloneSpheres(copy, mOff, dx, dy, dz, turned);
            }
            WriteCloneLocal(copy, mOff, fileMatrix, null);
            Entity e = new Entity();
            e.Name = src.Name;
            e.Source = src.Source;
            e.Index = Ents.Count;
            e.Mesh = src.Mesh;
            if (src.Classes != null) e.Classes.AddRange(src.Classes);
            Buffer.BlockCopy(guid16, 0, e.Guid, 0, 16);
            for (int i = 0; i < 16; i++) e.World[i] = fileMatrix[i];
            e.Span.Start = 0;
            e.Span.End = copy.Length;
            e.Span.Guid = gOff;
            e.Span.Matrix = mOff;
            e.Span.Valid = true;
            Ents.Add(e);
            Raw.Add(copy);
            Deleted.Add(false);
            Dirty = true;
            return true;
        }

        bool CopyTable(WorldFile donor)
        {
            if (donor == null || donor.Table.Count == 0) return false;
            Table.Clear();
            StrIdx.Clear();
            for (int i = 0; i < donor.Table.Count; i++)
            {
                string s = donor.Table[i] ?? "";
                Table.Add(s);
                if (!StrIdx.ContainsKey(s)) StrIdx[s] = Table.Count - 1;
            }
            TableChanged = true;
            return true;
        }

        bool SameTable(WorldFile donor)
        {
            if (donor == null || donor.Table.Count != Table.Count) return false;
            for (int i = 0; i < Table.Count; i++)
                if (!string.Equals(Table[i], donor.Table[i], StringComparison.Ordinal)) return false;
            return true;
        }

        private static void ShiftBox(byte[] raw, int off, float dx, float dy, float dz, float cx, float cy, float cz)
        {
            if (off < 0 || off + 12 > raw.Length) return;
            float x = BitConverter.ToSingle(raw, off);
            float y = BitConverter.ToSingle(raw, off + 4);
            float z = BitConverter.ToSingle(raw, off + 8);
            const float lim = 500000f;
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) return;
            if (Math.Abs(x - cx) > lim || Math.Abs(y - cy) > lim || Math.Abs(z - cz) > lim) return;
            Buffer.BlockCopy(BitConverter.GetBytes(x + dx), 0, raw, off, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(y + dy), 0, raw, off + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(z + dz), 0, raw, off + 8, 4);
        }

        /// <summary>First entity whose class can carry this resource. Static meshes prefer eCVisualMeshStatic_PS.</summary>
        public int FindVisualDonor(string ext)
        {
            ext = (ext ?? "").ToLowerInvariant();
            if (ext == ".spt") return FindClass("eCSpeedTree_PS");
            if (ext == ".xact" || ext == "._xact" || ext == ".xmac" || ext == "._xmac" || ext == ".fxa")
            {
                for (int i = 0; i < Ents.Count; i++)
                    if (!Deleted[i] && HasWanted(Ents[i], ext)) return i;
                return -1;
            }
            int solid = FindMeshDonor(true);
            if (solid >= 0) return solid;
            return FindMeshDonor(false);
        }

        /// <summary>Static visual first. A new mesh copies a two-shape building when the cell has one. The first _COL prop, often a crate, is only the fallback.</summary>
        int FindMeshDonor(bool needCollision)
        {
            if (needCollision)
            {
                int building = BestColDonor(-1);
                if (building >= 0) return building;
            }
            string[] order = { "eCVisualMeshStatic_PS", "eCVisualMeshBase_PS", "eCVisualMeshDynamic_PS" };
            int convex = -1;
            for (int k = 0; k < order.Length; k++)
            {
                for (int i = 0; i < Ents.Count; i++)
                {
                    if (Deleted[i]) continue;
                    Entity e = Ents[i];
                    if (!HasClass(e, order[k])) continue;
                    if (!needCollision) return i;
                    int kind = CollisionMeshKind(i);
                    if (kind >= 2) return i;
                    if (kind == 1 && convex < 0) convex = i;
                }
            }
            return needCollision ? convex : -1;
        }

        static bool HasClass(Entity e, string className)
        {
            if (e.Classes == null) return false;
            for (int c = 0; c < e.Classes.Count; c++)
                if (e.Classes[c] == className) return true;
            return false;
        }

        /// <summary>
        /// Point the clone's visual resource at a mesh name in THIS file's string table.
        /// Indices are file-local, so the name is appended instead of copying another file's bytes.
        /// </summary>
        public bool RetargetVisual(int index, string resourceLeaf)
        {
            resourceLeaf = System.IO.Path.GetFileName((resourceLeaf ?? "").Replace('/', '\\'));
            if (resourceLeaf.Length == 0 || index < 0 || index >= Ents.Count || index >= Raw.Count || Deleted[index]) return false;
            Entity e = Ents[index];
            if (!e.Span.Valid) return false;
            byte[] raw = Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return false;
            int n = ReadI32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            string ext = System.IO.Path.GetExtension(resourceLeaf).ToLowerInvariant();
            var spots = new List<int>();
            var currents = new List<string>();
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return false;
                p += 2;
                p += 6;
                string cn = StrAt(raw, ref p);
                if (p + 5 + 6 > raw.Length) return false;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return false;
                int size = ReadI32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length) return false;
                if (p + 6 > raw.Length) return false;
                p += 2;
                int np = ReadI32(raw, p);
                p += 4;
                if (np < 0 || np > 4000) return false;
                bool want = WantVisual(cn, ext);
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > raw.Length || p > end) return false;
                    string pn = StrAt(raw, ref p);
                    string ty = StrAt(raw, ref p);
                    if (p + 6 > raw.Length) return false;
                    p += 2;
                    int sz = ReadI32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > raw.Length) return false;
                    bool named = pn == "ResourceFileName" || pn == "ResourceFilePath" || pn == "MeshFileName" || pn == "MeshFilePath";
                    bool text = ty.IndexOf("String", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (want && text && sz >= 2 && (named || SameExt(StrAtValue(raw, p), ext)))
                    {
                        spots.Add(p);
                        currents.Add(StrAtValue(raw, p));
                    }
                    p += sz;
                }
                if (p + 2 <= end) p += 2;
                p = end;
                if (p + 4 > raw.Length || ReadU32(raw, p) != 0xDEADC0DEu) return false;
                p += 4;
            }
            if (spots.Count == 0) return false;
            for (int i = 0; i < spots.Count; i++)
            {
                string neu = Styled(currents[i], resourceLeaf);
                int id = Intern(neu);
                if (id < 0) return false;
                int at = spots[i];
                raw[at] = (byte)(id & 0xFF);
                raw[at + 1] = (byte)((id >> 8) & 0xFF);
            }
            if (StrAtValue(raw, mOff - 2) == (e.Name ?? ""))
            {
                int nameId = Intern(resourceLeaf);
                if (nameId >= 0)
                {
                    raw[mOff - 2] = (byte)(nameId & 0xFF);
                    raw[mOff - 1] = (byte)((nameId >> 8) & 0xFF);
                    e.Name = resourceLeaf;
                }
            }
            return true;
        }

        public int Intern(string s)
        {
            if (s == null) s = "";
            if (StrIdx.TryGetValue(s, out int have)) return have;
            if (Table.Count >= 65535) return -1;
            int n = Table.Count;
            Table.Add(s);
            StrIdx[s] = n;
            TableChanged = true;
            return n;
        }

        /// <summary>
        /// Point a static shape at this visual's stem_COL.xnvmsh and mark it a triangle mesh.
        /// A mismatched .xnvmsh is renamed in place. A primitive with no mesh file, on a freshly
        /// retargeted entity or one already named as that visual, is replaced by a _COL shape from
        /// another entity in this file. Retail primitives stay. colNames receives one leaf per change.
        /// </summary>
        public int AimStaticCollision(List<string> colNames, HashSet<int> fresh = null, Dictionary<int, float[]> localBoxes = null, Dictionary<int, float[][]> shapeBoxes = null)
        {
            int n = 0;
            for (int i = 0; i < Ents.Count; i++)
            {
                if (Deleted[i]) continue;
                bool born = fresh != null && fresh.Contains(i);
                float[] box = null;
                if (localBoxes != null) localBoxes.TryGetValue(i, out box);
                float[][] shapes = null;
                if (shapeBoxes != null) shapeBoxes.TryGetValue(i, out shapes);
                if (!AimOne(i, born, box, shapes, out string col)) continue;
                n++;
                if (colNames != null && col.Length > 0) colNames.Add(col);
            }
            return n;
        }

        /// <summary>Replace this entity's collision class with the building-shaped solid in this file, aimed at its own mesh.</summary>
        public bool AdoptSolid(int index, float[] box)
        {
            return AimOne(index, true, box, null, out _);
        }

        /// <summary>Per-shape mesh boxes of the first entity whose collision mesh is this leaf. Null when this file has none.</summary>
        public float[][] ShapeBoxesFor(string colLeaf)
        {
            if (string.IsNullOrEmpty(colLeaf)) return null;
            for (int i = 0; i < Ents.Count; i++)
            {
                if (Deleted[i]) continue;
                Entity e = Ents[i];
                if (!e.Span.Valid) continue;
                byte[] raw = Raw[i];
                int mOff = e.Span.Matrix - e.Span.Start;
                if (!ClassBounds(raw, mOff, out int a, out int b)) continue;
                var slots = new List<int>();
                var types = new List<int>();
                if (!CollectSlots(raw, a, b, slots, types, out int ignored)) continue;
                _ = types;
                _ = ignored;
                var boxes = new List<float[]>();
                bool hit = false;
                for (int s = 0; s < slots.Count; s++)
                {
                    string have = StrAtValue(raw, slots[s]);
                    if (!have.EndsWith(".xnvmsh", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(have, colLeaf, StringComparison.OrdinalIgnoreCase)
                        || have.EndsWith("\\" + colLeaf, StringComparison.OrdinalIgnoreCase)
                        || have.EndsWith("/" + colLeaf, StringComparison.OrdinalIgnoreCase))
                        hit = true;
                    float[] one = ReadShapeAabb(raw, slots[s]);
                    if (one != null) boxes.Add(one);
                }
                if (hit && boxes.Count > 0) return boxes.ToArray();
            }
            return null;
        }

        /// <summary>How many collision shapes name a mesh. 0 when this entity has no mesh collision.</summary>
        public int CollisionShapeCount(int index)
        {
            if (!CollisionSlots(index, out byte[] raw, out List<int> slots)) return 0;
            _ = raw;
            return slots.Count;
        }

        /// <summary>Leaf of the first collision mesh on this entity. Empty when there is none.</summary>
        public string CollisionMeshLeaf(int index)
        {
            if (!CollisionSlots(index, out byte[] raw, out List<int> slots) || slots.Count == 0) return "";
            string have = StrAtValue(raw, slots[0]);
            return System.IO.Path.GetFileName(have ?? "");
        }

        /// <summary>First live entity whose collision mesh is this leaf and whose shape count is wantShapes.</summary>
        public int FindCollisionEntity(string leaf, int wantShapes)
        {
            if (string.IsNullOrEmpty(leaf) || wantShapes <= 0) return -1;
            for (int i = 0; i < Ents.Count; i++)
            {
                if (Deleted[i]) continue;
                if (CollisionShapeCount(i) != wantShapes) continue;
                if (string.Equals(CollisionMeshLeaf(i), leaf, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        /// <summary>
        /// Replace this entity's collision class with the donor class.
        /// A chapel cloned from a castle keeps the castle's twelve shapes, while the chapel cook has three meshes.
        /// </summary>
        public bool ReplaceCollisionFrom(int index, WorldFile donor, int donorIndex)
        {
            if (donor == null || index < 0 || index >= Raw.Count || Deleted[index]) return false;
            if (donorIndex < 0 || donorIndex >= donor.Raw.Count || donor.Deleted[donorIndex]) return false;
            Entity e = Ents[index];
            Entity src = donor.Ents[donorIndex];
            if (!e.Span.Valid || !src.Span.Valid) return false;
            int[] strMap = new int[donor.Table.Count];
            for (int si = 0; si < strMap.Length; si++)
            {
                int mapped = Intern(donor.Table[si] ?? "");
                if (mapped < 0) return false;
                strMap[si] = mapped;
            }
            byte[] copy = new byte[donor.Raw[donorIndex].Length];
            Buffer.BlockCopy(donor.Raw[donorIndex], 0, copy, 0, copy.Length);
            if (!PatchNodeStrings(copy, donor.Table, idx =>
            {
                if (idx >= 0 && idx < strMap.Length) return strMap[idx];
                return Intern("");
            })) return false;
            int srcOff = src.Span.Matrix - src.Span.Start;
            if (!ClassBounds(copy, srcOff, out int a, out int b)) return false;
            byte[] cur = Raw[index];
            int curOff = e.Span.Matrix - e.Span.Start;
            if (!ClassBounds(cur, curOff, out int ca, out int cb)) return false;
            byte[] chunk = new byte[b - a];
            Buffer.BlockCopy(copy, a, chunk, 0, chunk.Length);
            byte[] neu = new byte[cur.Length - (cb - ca) + chunk.Length];
            Buffer.BlockCopy(cur, 0, neu, 0, ca);
            Buffer.BlockCopy(chunk, 0, neu, ca, chunk.Length);
            Buffer.BlockCopy(cur, cb, neu, ca + chunk.Length, cur.Length - cb);
            Raw[index] = neu;
            Dirty = true;
            return true;
        }

        bool CollisionSlots(int index, out byte[] raw, out List<int> slots)
        {
            raw = null;
            slots = new List<int>();
            if (index < 0 || index >= Raw.Count || index >= Ents.Count || Deleted[index]) return false;
            Entity e = Ents[index];
            if (!e.Span.Valid) return false;
            raw = Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            if (!ClassBounds(raw, mOff, out int a, out int b)) return false;
            var types = new List<int>();
            if (!CollectSlots(raw, a, b, slots, types, out int ignored)) return false;
            _ = types;
            _ = ignored;
            return slots.Count > 0;
        }

        bool AimOne(int index, bool fresh, float[] box, float[][] shapes, out string col)
        {
            col = "";
            if (index < 0 || index >= Raw.Count || Deleted[index]) return false;
            Entity e = Ents[index];
            if (!e.Span.Valid) return false;
            byte[] raw = Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return false;
            int n = ReadI32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            string visual = "";
            int rangeAt = -1;
            var names = new List<int>();
            var types = new List<int>();
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return false;
                p += 2;
                p += 6;
                string cn = StrAt(raw, ref p);
                if (p + 11 > raw.Length) return false;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return false;
                int size = ReadI32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length) return false;
                if (p + 6 > raw.Length) return false;
                p += 2;
                int np = ReadI32(raw, p);
                p += 4;
                if (np < 0 || np > 4000) return false;
                bool visualClass = WantVisual(cn, ".xcmsh") || WantVisual(cn, ".xlmsh");
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > raw.Length || p > end) return false;
                    string pn = StrAt(raw, ref p);
                    StrAt(raw, ref p);
                    if (p + 6 > raw.Length) return false;
                    p += 2;
                    int sz = ReadI32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > raw.Length) return false;
                    if (visualClass && visual.Length == 0 && (pn == "ResourceFileName" || pn == "ResourceFilePath") && sz >= 2)
                        visual = StrAtValue(raw, p);
                    if (cn == "eCCollisionShape_PS" && pn == "Range" && sz >= 6)
                        rangeAt = p + 2;
                    p += sz;
                }
                if (cn == "eCCollisionShape_PS" && visual.Length > 0 && p + 6 <= end)
                {
                    int cursor = p + 2;
                    if (cursor + 4 <= end)
                    {
                        int count = ReadI32(raw, cursor);
                        cursor += 4;
                        if (count >= 0 && count <= 32)
                        {
                            for (int s = 0; s < count; s++)
                            {
                                if (!SkipShapeHeader(raw, ref cursor, end, out int shapeEnd)) break;
                                int typeAt = -1;
                                int meshAt = -1;
                                if (!ReadShapeProps(raw, ref cursor, shapeEnd, ref typeAt, ref meshAt)) break;
                                if (meshAt >= 0) { names.Add(meshAt); types.Add(typeAt); }
                                cursor = shapeEnd;
                            }
                        }
                    }
                }
                p = end;
                if (p + 4 > raw.Length || ReadU32(raw, p) != 0xDEADC0DEu) return false;
                p += 4;
            }
            string stem = CollisionStem(visual);
            if (stem.Length < 3) return false;
            string want = stem + "_COL.xnvmsh";
            if (fresh && box != null && GraftCollision(index, want, box, shapes))
            {
                SetBareName(index, stem);
                col = want;
                return true;
            }
            bool changed = false;
            int meshShapes = 0;
            for (int i = 0; i < names.Count; i++)
            {
                string have = StrAtValue(raw, names[i]);
                if (!have.EndsWith(".xnvmsh", StringComparison.OrdinalIgnoreCase)) continue;
                meshShapes++;
                if (string.Equals(CollisionStem(have), stem, StringComparison.OrdinalIgnoreCase)) continue;
                int id = Intern(want);
                if (id < 0) return changed;
                int at = names[i];
                raw[at] = (byte)(id & 0xFF);
                raw[at + 1] = (byte)((id >> 8) & 0xFF);
                int typeAt = types[i];
                if (typeAt >= 0 && typeAt + 4 <= raw.Length)
                {
                    raw[typeAt] = 1;
                    raw[typeAt + 1] = 0;
                    raw[typeAt + 2] = 0;
                    raw[typeAt + 3] = 0;
                }
                WriteShapeAabb(raw, at, ShapeBoxAt(shapes, i, box));
                changed = true;
            }
            if (changed && rangeAt >= 0 && rangeAt + 4 <= raw.Length)
            {
                raw[rangeAt] = 1;
                raw[rangeAt + 1] = 0;
                raw[rangeAt + 2] = 0;
                raw[rangeAt + 3] = 0;
            }
            if (!changed && meshShapes == 0 && (fresh || SameLeaf(e.Name, visual)))
                changed = GraftCollision(index, want, box, shapes);
            if (changed) col = want;
            return changed;
        }

        /// <summary>2 when a shape names stem_COL.xnvmsh, 1 for any other .xnvmsh, 0 for a primitive.</summary>
        int CollisionMeshKind(int index)
        {
            if (index < 0 || index >= Raw.Count || Deleted[index]) return 0;
            Entity e = Ents[index];
            if (!e.Span.Valid) return 0;
            byte[] raw = Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            if (!ClassBounds(raw, mOff, out int a, out int b)) return 0;
            var meshAt = new List<int>();
            var typeAt = new List<int>();
            CollectSlots(raw, a, b, meshAt, typeAt, out int ignored);
            _ = ignored;
            int rank = 0;
            for (int i = 0; i < meshAt.Count; i++)
            {
                string have = StrAtValue(raw, meshAt[i]);
                if (have.EndsWith("_COL.xnvmsh", StringComparison.OrdinalIgnoreCase)) return 2;
                if (have.EndsWith(".xnvmsh", StringComparison.OrdinalIgnoreCase)) rank = 1;
            }
            return rank;
        }

        /// <summary>
        /// The 6 floats after a shape's mesh name are the mesh-local box, file axes (x, y, z).
        /// A renamed donor keeps its own box, so a tower cloned from a crate stays crate-sized.
        /// The two bytes in front of that box stay as the donor wrote them. Retail buildings keep 00 00
        /// on the first shape and 01 00 on the second. Forcing 01 00 onto the first shape makes the game skip the mesh.
        /// </summary>
        static void WriteShapeAabb(byte[] raw, int meshAt, float[] box)
        {
            if (box == null || box.Length < 6 || meshAt < 0) return;
            int at = meshAt + 6;
            if (meshAt + 3 >= raw.Length || at + 24 > raw.Length) return;
            for (int i = 0; i < 6; i++)
                if (!float.IsFinite(box[i])) return;
            for (int i = 0; i < 6; i++)
                Buffer.BlockCopy(BitConverter.GetBytes(box[i]), 0, raw, at + i * 4, 4);
        }

        /// <summary>Donor with two _COL shapes, matching a retail building. A one-shape crate is not used when a building exists.</summary>
        int BestColDonor(int skip)
        {
            int best = -1;
            int bestScore = -1;
            for (int i = 0; i < Ents.Count; i++)
            {
                if (i == skip || Deleted[i]) continue;
                Entity src = Ents[i];
                if (!src.Span.Valid) continue;
                byte[] raw = Raw[i];
                int mOff = src.Span.Matrix - src.Span.Start;
                if (!ClassBounds(raw, mOff, out int a, out int b)) continue;
                var meshAt = new List<int>();
                var typeAt = new List<int>();
                CollectSlots(raw, a, b, meshAt, typeAt, out int ignored);
                _ = ignored;
                int n = 0;
                for (int m = 0; m < meshAt.Count; m++)
                {
                    string have = StrAtValue(raw, meshAt[m]);
                    if (have.EndsWith("_COL.xnvmsh", StringComparison.OrdinalIgnoreCase)) n++;
                }
                if (n < 2) continue;
                int score = (n == 2 ? 1000000 : n * 1000) + (b - a);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        void SetBareName(int index, string stem)
        {
            if (stem == null || stem.Length < 3 || index < 0 || index >= Raw.Count) return;
            Entity e = Ents[index];
            if (!e.Span.Valid) return;
            byte[] raw = Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            if (mOff < 2) return;
            int id = Intern(stem);
            if (id < 0) return;
            raw[mOff - 2] = (byte)(id & 0xFF);
            raw[mOff - 1] = (byte)((id >> 8) & 0xFF);
            e.Name = stem;
        }

        static float[] ShapeBoxAt(float[][] shapes, int index, float[] fallback)
        {
            if (shapes != null && index >= 0 && index < shapes.Length && shapes[index] != null && shapes[index].Length >= 6)
                return shapes[index];
            return fallback;
        }

        static float[] ReadShapeAabb(byte[] raw, int meshAt)
        {
            int at = meshAt + 6;
            if (meshAt < 0 || at + 24 > raw.Length) return null;
            var box = new float[6];
            for (int i = 0; i < 6; i++)
            {
                box[i] = BitConverter.ToSingle(raw, at + i * 4);
                if (!float.IsFinite(box[i])) return null;
            }
            return box;
        }

        bool GraftCollision(int index, string want, float[] box, float[][] shapes)
        {
            int donor = BestColDonor(index);
            if (donor < 0) return false;
            Entity src = Ents[donor];
            byte[] srcRaw = Raw[donor];
            int srcOff = src.Span.Matrix - src.Span.Start;
            if (!ClassBounds(srcRaw, srcOff, out int a, out int b)) return false;
            byte[] chunk = new byte[b - a];
            Buffer.BlockCopy(srcRaw, a, chunk, 0, chunk.Length);
            var slots = new List<int>();
            var types = new List<int>();
            if (!CollectSlots(chunk, 0, chunk.Length, slots, types, out int rangeAt)) return false;
            int id = Intern(want);
            if (id < 0) return false;
            int written = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                string have = StrAtValue(chunk, slots[i]);
                if (!have.EndsWith(".xnvmsh", StringComparison.OrdinalIgnoreCase)) continue;
                chunk[slots[i]] = (byte)(id & 0xFF);
                chunk[slots[i] + 1] = (byte)((id >> 8) & 0xFF);
                int typeAt = types[i];
                if (typeAt >= 0 && typeAt + 4 <= chunk.Length)
                {
                    chunk[typeAt] = 1;
                    chunk[typeAt + 1] = 0;
                    chunk[typeAt + 2] = 0;
                    chunk[typeAt + 3] = 0;
                }
                WriteShapeAabb(chunk, slots[i], ShapeBoxAt(shapes, written, box));
                written++;
            }
            if (written == 0) return false;
            if (rangeAt >= 0 && rangeAt + 4 <= chunk.Length)
            {
                chunk[rangeAt] = 1;
                chunk[rangeAt + 1] = 0;
                chunk[rangeAt + 2] = 0;
                chunk[rangeAt + 3] = 0;
            }
            Entity e = Ents[index];
            byte[] cur = Raw[index];
            int curOff = e.Span.Matrix - e.Span.Start;
            if (!ClassBounds(cur, curOff, out int ca, out int cb)) return false;
            byte[] neu = new byte[cur.Length - (cb - ca) + chunk.Length];
            Buffer.BlockCopy(cur, 0, neu, 0, ca);
            Buffer.BlockCopy(chunk, 0, neu, ca, chunk.Length);
            Buffer.BlockCopy(cur, cb, neu, ca + chunk.Length, cur.Length - cb);
            Raw[index] = neu;
            return true;
        }

        bool ClassBounds(byte[] raw, int mOff, out int start, out int end)
        {
            start = 0;
            end = 0;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return false;
            int n = ReadI32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            for (int ci = 0; ci < n; ci++)
            {
                int at = p;
                if (p + 10 > raw.Length) return false;
                p += 2;
                p += 6;
                string cn = StrAt(raw, ref p);
                if (p + 11 > raw.Length) return false;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return false;
                int size = ReadI32(raw, p);
                p += 4;
                int bodyEnd = p + size;
                if (size < 0 || bodyEnd < p || bodyEnd + 4 > raw.Length) return false;
                p = bodyEnd;
                if (ReadU32(raw, p) != 0xDEADC0DEu) return false;
                p += 4;
                if (cn == "eCCollisionShape_PS") { start = at; end = p; return true; }
            }
            return false;
        }

        bool CollectSlots(byte[] raw, int origin, int limit, List<int> meshAt, List<int> typeAt, out int rangeAt)
        {
            rangeAt = -1;
            int p = origin;
            if (p < 0 || limit > raw.Length || p + 16 > limit) return false;
            p += 2;
            p += 6;
            StrAt(raw, ref p);
            if (p + 11 > limit) return false;
            p += 5;
            p += 2;
            if (p + 4 > limit) return false;
            int size = ReadI32(raw, p);
            p += 4;
            int end = p + size;
            if (size < 0 || end > limit) return false;
            if (p + 6 > end) return false;
            p += 2;
            int np = ReadI32(raw, p);
            p += 4;
            if (np < 0 || np > 4000) return false;
            for (int pi = 0; pi < np; pi++)
            {
                if (p + 10 > end) return false;
                string pn = StrAt(raw, ref p);
                StrAt(raw, ref p);
                if (p + 6 > end) return false;
                p += 2;
                int sz = ReadI32(raw, p);
                p += 4;
                if (sz < 0 || p + sz > end) return false;
                if (pn == "Range" && sz >= 6) rangeAt = p + 2;
                p += sz;
            }
            if (p + 6 > end) return false;
            int cursor = p + 2;
            int count = ReadI32(raw, cursor);
            cursor += 4;
            if (count < 0 || count > 32) return false;
            for (int s = 0; s < count; s++)
            {
                if (!SkipShapeHeader(raw, ref cursor, end, out int shapeEnd)) break;
                int typeSlot = -1;
                int meshSlot = -1;
                if (!ReadShapeProps(raw, ref cursor, shapeEnd, ref typeSlot, ref meshSlot)) break;
                if (meshSlot >= 0) { meshAt.Add(meshSlot); typeAt.Add(typeSlot); }
                cursor = shapeEnd;
            }
            return meshAt.Count > 0;
        }

        static bool SameLeaf(string name, string visual)
        {
            string leaf = System.IO.Path.GetFileName(visual ?? "");
            return leaf.Length > 3 && string.Equals(name ?? "", leaf, StringComparison.OrdinalIgnoreCase);
        }

        bool ReadShapeProps(byte[] raw, ref int cursor, int shapeEnd, ref int typeAt, ref int meshAt)
        {
            if (cursor + 6 > shapeEnd) return false;
            cursor += 2;
            int np = ReadI32(raw, cursor);
            cursor += 4;
            if (np < 0 || np > 64) return false;
            for (int pi = 0; pi < np; pi++)
            {
                if (cursor + 10 > shapeEnd) return false;
                string pn = StrAt(raw, ref cursor);
                StrAt(raw, ref cursor);
                if (cursor + 6 > shapeEnd) return false;
                cursor += 2;
                int sz = ReadI32(raw, cursor);
                cursor += 4;
                if (sz < 0 || cursor + sz > shapeEnd) return false;
                if (pn == "ShapeType" && sz >= 6) typeAt = cursor + 2;
                cursor += sz;
            }
            if (cursor + 4 <= shapeEnd) meshAt = cursor + 2;
            return true;
        }

        bool SkipShapeHeader(byte[] raw, ref int cursor, int end, out int shapeEnd)
        {
            shapeEnd = cursor;
            if (cursor + 16 > end) return false;
            cursor += 2;
            if (raw[cursor++] == 0) return false;
            cursor += 3;
            cursor += 2;
            cursor += 3;
            if (cursor + 8 > end) return false;
            cursor += 2;
            int propSys = ReadU16(raw, cursor);
            cursor += 2;
            int sz = ReadI32(raw, cursor);
            cursor += 4;
            int sizeStart = cursor;
            if (propSys < 81)
            {
                if (cursor + 2 > end) return false;
                cursor += 2;
            }
            if (propSys < 82)
            {
                if (cursor + 20 > end) return false;
                cursor += 20;
            }
            int remain = sz - (cursor - sizeStart);
            if (remain < 0 || cursor + remain > end) return false;
            shapeEnd = cursor + remain;
            return true;
        }

        static string CollisionStem(string name)
        {
            string stem = System.IO.Path.GetFileNameWithoutExtension(name ?? "");
            if (stem.EndsWith("_COL", StringComparison.OrdinalIgnoreCase) && stem.Length > 4)
                stem = stem.Substring(0, stem.Length - 4);
            else if (stem.EndsWith("_CV", StringComparison.OrdinalIgnoreCase) && stem.Length > 3)
                stem = stem.Substring(0, stem.Length - 3);
            if (stem.EndsWith("_LOWPOLY", StringComparison.OrdinalIgnoreCase) && stem.Length > 8)
                stem = stem.Substring(0, stem.Length - 8);
            return stem;
        }

        /// <summary>
        /// eEPhysicRangeType 1 is World, 2 is ProcessingRange. Both names are in Engine.dll.
        /// SysDyn ships 110032 shapes and every one of them is World. A full restart with
        /// entity #263 set to ProcessingRange still had no solid. Do not call this for inserts.
        /// </summary>
        public bool UseRuntimeCollision(int index)
        {
            if (index < 0 || index >= Raw.Count || Deleted[index]) return false;
            Entity e = Ents[index];
            if (!e.Span.Valid) return false;
            byte[] raw = Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return false;
            int n = ReadI32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            bool set = false;
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return set;
                p += 2;
                p += 6;
                string cn = StrAt(raw, ref p);
                if (p + 11 > raw.Length) return set;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return set;
                int size = ReadI32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length) return set;
                if (p + 6 > raw.Length) return set;
                p += 2;
                int np = ReadI32(raw, p);
                p += 4;
                if (np < 0 || np > 4000) return set;
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > raw.Length || p > end) return set;
                    string pn = StrAt(raw, ref p);
                    StrAt(raw, ref p);
                    if (p + 6 > raw.Length) return set;
                    p += 2;
                    int sz = ReadI32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > raw.Length) return set;
                    if (cn == "eCCollisionShape_PS" && pn == "Range" && sz >= 6)
                    {
                        raw[p + 2] = 2;
                        raw[p + 3] = 0;
                        raw[p + 4] = 0;
                        raw[p + 5] = 0;
                        set = true;
                    }
                    p += sz;
                }
                if (p + 2 <= end) p += 2;
                p = end;
                if (p + 4 > raw.Length || ReadU32(raw, p) != 0xDEADC0DEu) return set;
                p += 4;
            }
            return set;
        }

        int FindClass(string className)
        {
            for (int i = 0; i < Ents.Count; i++)
            {
                if (Deleted[i]) continue;
                List<string> cs = Ents[i].Classes;
                if (cs == null) continue;
                for (int c = 0; c < cs.Count; c++)
                    if (cs[c] == className) return i;
            }
            return -1;
        }

        static bool HasWanted(Entity e, string ext)
        {
            if (e.Classes == null) return false;
            for (int c = 0; c < e.Classes.Count; c++)
                if (WantVisual(e.Classes[c], ext)) return true;
            return false;
        }

        static bool WantVisual(string cn, string ext)
        {
            if (string.IsNullOrEmpty(cn)) return false;
            if (ext == ".spt") return cn == "eCSpeedTree_PS";
            if (ext == ".xact" || ext == "._xact" || ext == ".xmac" || ext == "._xmac" || ext == ".fxa")
                return cn.IndexOf("Visual", StringComparison.OrdinalIgnoreCase) >= 0
                    && cn.IndexOf("Animation", StringComparison.OrdinalIgnoreCase) >= 0;
            return cn == "eCVisualMeshStatic_PS" || cn == "eCVisualMeshDynamic_PS" || cn == "eCVisualMeshBase_PS";
        }

        public Picture PictureOf(int index)
        {
            string mesh = "", actor = "", tree = "";
            try { ReadPicture(index, ref mesh, ref actor, ref tree); }
            catch { mesh = actor = tree = ""; }
            return new Picture(mesh, actor, tree);
        }

        void ReadPicture(int index, ref string mesh, ref string actor, ref string tree)
        {
            if (index < 0 || index >= Raw.Count || index >= Ents.Count) return;
            Entity e = Ents[index];
            if (!e.Span.Valid) return;
            byte[] raw = Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return;
            int n = ReadI32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return;
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return;
                p += 2;
                p += 6;
                StrAt(raw, ref p);
                if (p + 11 > raw.Length) return;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return;
                int size = ReadI32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length) return;
                if (p + 6 > raw.Length) return;
                p += 2;
                int np = ReadI32(raw, p);
                p += 4;
                if (np < 0 || np > 4000) return;
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > raw.Length || p > end) return;
                    string pn = StrAt(raw, ref p);
                    StrAt(raw, ref p);
                    if (p + 6 > raw.Length) return;
                    p += 2;
                    int sz = ReadI32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > raw.Length) return;
                    bool named = pn == "ResourceFileName" || pn == "ResourceFilePath" || pn == "MeshFileName" || pn == "MeshFilePath";
                    if (named && sz >= 2) TakePicture(StrAtValue(raw, p), ref mesh, ref actor, ref tree);
                    p += sz;
                }
                p = end;
                if (p + 4 > raw.Length || ReadU32(raw, p) != 0xDEADC0DEu) return;
                p += 4;
            }
        }

        static void TakePicture(string val, ref string mesh, ref string actor, ref string tree)
        {
            if (string.IsNullOrEmpty(val)) return;
            string lower = val.ToLowerInvariant();
            if (mesh.Length == 0 && (lower.EndsWith(".xcmsh") || lower.EndsWith("._xcmsh") || lower.EndsWith(".xlmsh") || lower.EndsWith("._xlmsh")))
                mesh = val;
            else if (actor.Length == 0 && (lower.EndsWith(".xact") || lower.EndsWith("._xact") || lower.EndsWith(".xmac") || lower.EndsWith("._xmac") || lower.EndsWith(".fxa")))
                actor = val;
            else if (tree.Length == 0 && (lower.EndsWith(".spt") || lower.EndsWith("._spt")))
                tree = val;
        }

        public readonly struct Picture
        {
            public readonly string Mesh;
            public readonly string Actor;
            public readonly string Tree;
            public Picture(string mesh, string actor, string tree)
            {
                Mesh = mesh ?? "";
                Actor = actor ?? "";
                Tree = tree ?? "";
            }
            public bool Any { get { return Mesh.Length > 0 || Actor.Length > 0 || Tree.Length > 0; } }
        }

        string StrAt(byte[] raw, ref int p)
        {
            int idx = ReadU16(raw, p);
            p += 2;
            if (idx < 0 || idx >= Table.Count) return "";
            return Table[idx] ?? "";
        }

        string StrAtValue(byte[] raw, int p)
        {
            int idx = ReadU16(raw, p);
            if (idx < 0 || idx >= Table.Count) return "";
            return Table[idx] ?? "";
        }

        static bool SameExt(string value, string ext)
        {
            if (ext.Length == 0 || string.IsNullOrEmpty(value)) return false;
            return value.EndsWith(ext, StringComparison.OrdinalIgnoreCase);
        }

        static string Styled(string current, string leaf)
        {
            if (string.IsNullOrEmpty(current)) return leaf;
            int slash = Math.Max(current.LastIndexOf('\\'), current.LastIndexOf('/'));
            if (slash >= 0) return current.Substring(0, slash + 1) + leaf;
            return leaf;
        }

        int ParentIndex(int child)
        {
            for (int li = 0; li < Links.Count; li++)
            {
                int[] l = Links[li];
                if (l == null || l.Length < 2) continue;
                if (l[1] == child && l[0] != child && l[0] >= 0 && l[0] < Ents.Count && !Deleted[l[0]])
                    return l[0];
            }
            return -1;
        }

        static void WriteCloneLocal(byte[] copy, int mOff, float[] world, float[] parent)
        {
            if (mOff < 0 || mOff + 128 > copy.Length) return;
            float[] local = world;
            if (parent != null && parent.Length >= 16)
            {
                if (Matrix4x4.Invert(Mat(parent), out Matrix4x4 inv))
                {
                    Matrix4x4 lm = Mat(world) * inv;
                    if (float.IsFinite(lm.M41) && float.IsFinite(lm.M42) && float.IsFinite(lm.M43) && Math.Abs(lm.M44 - 1f) < 0.05f)
                        local = new float[]
                        {
                            lm.M11, lm.M12, lm.M13, lm.M14,
                            lm.M21, lm.M22, lm.M23, lm.M24,
                            lm.M31, lm.M32, lm.M33, lm.M34,
                            lm.M41, lm.M42, lm.M43, lm.M44
                        };
                }
            }
            for (int i = 0; i < 16; i++)
                Buffer.BlockCopy(BitConverter.GetBytes(local[i]), 0, copy, mOff + 64 + i * 4, 4);
        }

        static Matrix4x4 Mat(float[] a) => new Matrix4x4(
            a[0], a[1], a[2], a[3],
            a[4], a[5], a[6], a[7],
            a[8], a[9], a[10], a[11],
            a[12], a[13], a[14], a[15]);

        static void WriteCloneBox(byte[] copy, int mOff, float dx, float dy, float dz, float ox, float oy, float oz, Entity src, float[] min, float[] max)
        {
            bool leaf = Close3(src.TreeMin, src.NodeMin) && Close3(src.TreeMax, src.NodeMax);
            Write3(copy, mOff + 176, min[0], min[1], min[2]);
            Write3(copy, mOff + 188, max[0], max[1], max[2]);
            if (leaf)
            {
                Write3(copy, mOff + 128, min[0], min[1], min[2]);
                Write3(copy, mOff + 140, max[0], max[1], max[2]);
            }
            else
            {
                ShiftBox(copy, mOff + 128, dx, dy, dz, ox, oy, oz);
                ShiftBox(copy, mOff + 140, dx, dy, dz, ox, oy, oz);
                UnionBox(copy, mOff + 128, min, max);
            }
            SphereFromBox(copy, mOff + 200, mOff + 176);
            SphereFromBox(copy, mOff + 216, mOff + 128);
        }

        static void MoveCloneSpheres(byte[] copy, int mOff, float dx, float dy, float dz, bool turned)
        {
            if (!turned)
            {
                if (!NudgeSphere(copy, mOff + 200, dx, dy, dz)) SphereFromBox(copy, mOff + 200, mOff + 176);
                if (!NudgeSphere(copy, mOff + 216, dx, dy, dz)) SphereFromBox(copy, mOff + 216, mOff + 128);
                return;
            }
            SphereFromBox(copy, mOff + 200, mOff + 176);
            SphereFromBox(copy, mOff + 216, mOff + 128);
        }

        static bool NudgeSphere(byte[] raw, int at, float dx, float dy, float dz)
        {
            if (at < 0 || at + 16 > raw.Length) return false;
            float r = BitConverter.ToSingle(raw, at);
            float x = BitConverter.ToSingle(raw, at + 4);
            float y = BitConverter.ToSingle(raw, at + 8);
            float z = BitConverter.ToSingle(raw, at + 12);
            if (!float.IsFinite(r) || r <= 1f || r > 500000f) return false;
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) return false;
            if (Math.Abs(x) > 2000000f || Math.Abs(y) > 2000000f || Math.Abs(z) > 2000000f) return false;
            Buffer.BlockCopy(BitConverter.GetBytes(r), 0, raw, at, 4);
            Write3(raw, at + 4, x + dx, y + dy, z + dz);
            return true;
        }

        static void SphereFromBox(byte[] raw, int at, int box)
        {
            if (at < 0 || at + 16 > raw.Length) return;
            if (!Read3(raw, box, out float x0, out float y0, out float z0)) return;
            if (!Read3(raw, box + 12, out float x1, out float y1, out float z1)) return;
            float ex = x1 - x0, ey = y1 - y0, ez = z1 - z0;
            if (!(ex > 0f && ey > 0f && ez > 0f) || ex > 500000f || ey > 500000f || ez > 500000f) return;
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, cz = (z0 + z1) * 0.5f;
            float r = 0.5f * (float)Math.Sqrt(ex * ex + ey * ey + ez * ez);
            if (!float.IsFinite(r) || r <= 1f) return;
            Buffer.BlockCopy(BitConverter.GetBytes(r), 0, raw, at, 4);
            Write3(raw, at + 4, cx, cy, cz);
        }

        static void UnionBox(byte[] raw, int off, float[] min, float[] max)
        {
            if (!Read3(raw, off, out float x0, out float y0, out float z0)
                || !Read3(raw, off + 12, out float x1, out float y1, out float z1)
                || Math.Abs(x0) > 2000000f || Math.Abs(y0) > 2000000f || Math.Abs(z0) > 2000000f)
            {
                Write3(raw, off, min[0], min[1], min[2]);
                Write3(raw, off + 12, max[0], max[1], max[2]);
                return;
            }
            Write3(raw, off, Math.Min(x0, min[0]), Math.Min(y0, min[1]), Math.Min(z0, min[2]));
            Write3(raw, off + 12, Math.Max(x1, max[0]), Math.Max(y1, max[1]), Math.Max(z1, max[2]));
        }

        static bool Read3(byte[] raw, int off, out float x, out float y, out float z)
        {
            x = y = z = 0f;
            if (off < 0 || off + 12 > raw.Length) return false;
            x = BitConverter.ToSingle(raw, off);
            y = BitConverter.ToSingle(raw, off + 4);
            z = BitConverter.ToSingle(raw, off + 8);
            return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);
        }

        static void Write3(byte[] raw, int off, float x, float y, float z)
        {
            if (off < 0 || off + 12 > raw.Length) return;
            Buffer.BlockCopy(BitConverter.GetBytes(x), 0, raw, off, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(y), 0, raw, off + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(z), 0, raw, off + 8, 4);
        }

        static bool Finite3(float[] v)
        {
            return float.IsFinite(v[0]) && float.IsFinite(v[1]) && float.IsFinite(v[2])
                && Math.Abs(v[0]) < 2000000f && Math.Abs(v[1]) < 2000000f && Math.Abs(v[2]) < 2000000f;
        }

        static bool Close3(float[] a, float[] b)
        {
            if (a == null || b == null || a.Length < 3 || b.Length < 3) return false;
            return Math.Abs(a[0] - b[0]) <= 1f && Math.Abs(a[1] - b[1]) <= 1f && Math.Abs(a[2] - b[2]) <= 1f;
        }

        public static WorldFile NewNodeShell(WorldFile donor)
        {
            if (donor == null || donor.IsLrent || donor.CountOff < 14 || donor.CountOff > donor.Src.Length)
                throw new InvalidDataException("The static document has no node header.");
            byte[] src = new byte[donor.CountOff];
            Buffer.BlockCopy(donor.Src, 0, src, 0, src.Length);
            WriteU32(src, 10, (uint)src.Length);
            WorldFile wf = new WorldFile(donor.Path, src, false);
            wf.CountOff = donor.CountOff;
            wf.LinksEnd = src.Length;
            wf.TableChanged = true;
            return wf;
        }

        /// <summary>
        /// Create an empty Dynamic document while retaining the measured LRENTDAT file header.
        /// The caller must append records before writing the new file.
        /// </summary>
        public static WorldFile NewLrentShell(WorldFile donor)
        {
            if (donor == null || !donor.IsLrent || donor.CountOff < 22 || donor.CountOff > donor.Src.Length)
                throw new InvalidDataException("The dynamic document has no supported LRENTDAT header.");
            byte[] src = new byte[donor.CountOff];
            Buffer.BlockCopy(donor.Src, 0, src, 0, src.Length);
            WriteU32(src, 10, (uint)src.Length);
            WorldFile wf = new WorldFile(donor.Path, src, true);
            wf.CountOff = donor.CountOff;
            wf.LinksEnd = src.Length;
            wf.TableChanged = true;
            return wf;
        }

        public int TakeNodeEntities(WorldFile donor, IList<int> ids)
        {
            if (donor == null || donor.IsLrent || ids == null) return -1;
            if (Table.Count == 0 && donor.Table.Count > 0)
                CopyTable(donor);
            int[] strMap = new int[donor.Table.Count];
            for (int si = 0; si < strMap.Length; si++)
            {
                int mapped = Intern(donor.Table[si] ?? "");
                if (mapped < 0) return -1;
                strMap[si] = mapped;
            }
            int[] remap = new int[donor.Ents.Count];
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;
            int added = 0;
            for (int k = 0; k < ids.Count; k++)
            {
                int id = ids[k];
                if (id < 0 || id >= donor.Ents.Count || id >= donor.Raw.Count || remap[id] >= 0) continue;
                if (donor.Deleted[id]) continue;
                byte[] copy = new byte[donor.Raw[id].Length];
                Buffer.BlockCopy(donor.Raw[id], 0, copy, 0, copy.Length);
                if (!PatchNodeStrings(copy, donor.Table, idx =>
                {
                    if (idx >= 0 && idx < strMap.Length) return strMap[idx];
                    return Intern("");
                })) return -1;
                remap[id] = Ents.Count;
                Entity e = new Entity();
                e.Name = donor.Ents[id].Name ?? "";
                e.Index = remap[id];
                if (donor.Ents[id].Classes != null) e.Classes.AddRange(donor.Ents[id].Classes);
                Ents.Add(e);
                Raw.Add(copy);
                Deleted.Add(false);
                added++;
            }
            for (int li = 0; li < donor.Links.Count; li++)
            {
                int[] l = donor.Links[li];
                int a = l[0] >= 0 && l[0] < remap.Length ? remap[l[0]] : -1;
                int b = l[1] >= 0 && l[1] < remap.Length ? remap[l[1]] : -1;
                if (a < 0 || b < 0) continue;
                Links.Add(new int[] { a, b });
            }
            Dirty = true;
            TableChanged = true;
            return added;
        }

        // Retail CStat: entity 0 is Root, entity 1 is the empty helper, links are 0->1 and 1->each object.
        // A node whose meshes are all roots draws only the first mesh. The castle stayed visible that way.
        public bool HasRetailNodeTree()
        {
            if (IsLrent || Ents.Count < 2 || Raw.Count != Ents.Count || Deleted.Count != Ents.Count) return false;
            if (Deleted[0] || Deleted[1]) return false;
            if (!string.Equals(Ents[0].Name, "Root", StringComparison.Ordinal)) return false;
            if (Ents[0].Classes.Count != 0 || Ents[1].Classes.Count != 0) return false;
            if (!HasLink(0, 1)) return false;
            bool[] parented = ParentFlags(Ents.Count);
            for (int i = 2; i < Ents.Count; i++)
            {
                if (Deleted[i]) continue;
                if (!parented[i]) return false;
            }
            return true;
        }

        public bool EnsureRetailNodeTree(WorldFile donor)
        {
            if (IsLrent || Ents.Count == 0 || Raw.Count != Ents.Count || Deleted.Count != Ents.Count) return false;
            if (HasRetailNodeTree()) return false;
            if (!HasRetailShell())
            {
                if (FindNamed("Root") >= 0) return false;
                if (!PrependRetailShell(donor)) return false;
            }
            int helper = RetailHelper();
            if (helper < 0) return false;
            bool[] parented = ParentFlags(Ents.Count);
            bool linked = false;
            for (int i = 0; i < Ents.Count; i++)
            {
                if (i == 0 || i == helper || Deleted[i] || parented[i]) continue;
                Links.Add(new int[] { helper, i });
                WriteChildLocal(i, helper);
                linked = true;
            }
            if (linked) Dirty = true;
            return HasRetailNodeTree();
        }

        bool HasRetailShell()
        {
            if (Ents.Count < 2 || Deleted[0] || Deleted[1]) return false;
            if (!string.Equals(Ents[0].Name, "Root", StringComparison.Ordinal)) return false;
            if (Ents[0].Classes.Count != 0 || Ents[1].Classes.Count != 0) return false;
            return HasLink(0, 1);
        }

        int RetailHelper()
        {
            if (!HasRetailShell()) return -1;
            return 1;
        }

        int FindNamed(string name)
        {
            for (int i = 0; i < Ents.Count; i++)
            {
                if (Deleted[i]) continue;
                if (string.Equals(Ents[i].Name, name, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        bool HasLink(int parent, int child)
        {
            for (int i = 0; i < Links.Count; i++)
            {
                int[] l = Links[i];
                if (l != null && l.Length >= 2 && l[0] == parent && l[1] == child) return true;
            }
            return false;
        }

        bool PrependRetailShell(WorldFile donor)
        {
            if (donor == null || donor.IsLrent || donor.Ents.Count < 2 || donor.Raw.Count < 2) return false;
            if (!string.Equals(donor.Ents[0].Name, "Root", StringComparison.Ordinal)) return false;
            if (donor.Ents[0].Classes.Count != 0 || donor.Ents[1].Classes.Count != 0) return false;
            if (!donor.HasLink(0, 1)) return false;
            if (!CopyShellEntity(donor, 1, out Entity helper, out byte[] helperRaw)) return false;
            if (!CopyShellEntity(donor, 0, out Entity root, out byte[] rootRaw)) return false;
            Ents.Insert(0, helper);
            Raw.Insert(0, helperRaw);
            Deleted.Insert(0, false);
            Ents.Insert(0, root);
            Raw.Insert(0, rootRaw);
            Deleted.Insert(0, false);
            for (int i = 0; i < Ents.Count; i++) Ents[i].Index = i;
            for (int i = 0; i < Links.Count; i++)
            {
                int[] l = Links[i];
                if (l == null || l.Length < 2) continue;
                Links[i] = new int[] { l[0] + 2, l[1] + 2 };
            }
            Links.Insert(0, new int[] { 0, 1 });
            Dirty = true;
            return true;
        }

        bool CopyShellEntity(WorldFile donor, int donorIndex, out Entity entity, out byte[] raw)
        {
            entity = null;
            raw = null;
            if (donorIndex < 0 || donorIndex >= donor.Ents.Count || donorIndex >= donor.Raw.Count) return false;
            Entity src = donor.Ents[donorIndex];
            if (!src.Span.Valid || donor.Deleted[donorIndex]) return false;
            int gOff = src.Span.Guid - src.Span.Start;
            int mOff = src.Span.Matrix - src.Span.Start;
            byte[] srcRaw = donor.Raw[donorIndex];
            if (gOff < 0 || mOff < 2 || gOff + 16 > srcRaw.Length || mOff + 232 > srcRaw.Length) return false;
            int[] strMap = new int[donor.Table.Count];
            for (int si = 0; si < strMap.Length; si++)
            {
                int mapped = Intern(donor.Table[si] ?? "");
                if (mapped < 0) return false;
                strMap[si] = mapped;
            }
            byte[] copy = new byte[srcRaw.Length];
            Buffer.BlockCopy(srcRaw, 0, copy, 0, srcRaw.Length);
            if (!PatchNodeStrings(copy, donor.Table, idx =>
            {
                if (idx >= 0 && idx < strMap.Length) return strMap[idx];
                return Intern("");
            })) return false;
            byte[] guid16 = Guid.NewGuid().ToByteArray();
            Buffer.BlockCopy(guid16, 0, copy, gOff, 16);
            Entity e = new Entity();
            e.Name = src.Name ?? "";
            e.Source = src.Source;
            e.Mesh = src.Mesh;
            if (src.Classes != null) e.Classes.AddRange(src.Classes);
            Buffer.BlockCopy(guid16, 0, e.Guid, 0, 16);
            for (int i = 0; i < 16; i++) e.World[i] = src.World[i];
            e.Span.Start = 0;
            e.Span.End = copy.Length;
            e.Span.Guid = gOff;
            e.Span.Matrix = mOff;
            e.Span.Vis = src.Span.Vis >= src.Span.Start ? src.Span.Vis - src.Span.Start : -1;
            e.Span.Valid = true;
            entity = e;
            raw = copy;
            return true;
        }

        void WriteChildLocal(int child, int parent)
        {
            if (child < 0 || parent < 0 || child >= Ents.Count || parent >= Ents.Count) return;
            if (child >= Raw.Count || Ents[child].World == null || Ents[parent].World == null) return;
            byte[] raw = Raw[child];
            int mOff = Ents[child].Span.Matrix - Ents[child].Span.Start;
            if (Ents[child].Span.Start == 0) mOff = Ents[child].Span.Matrix;
            if (mOff < 0 || mOff + 128 > raw.Length) return;
            WriteCloneLocal(raw, mOff, Ents[child].World, Ents[parent].World);
        }

        // Retail has one entity named Root, and it is entity 0.
        // A merged cell still carries every source file's empty Root. The game treats
        // each of those as a document and dies in eCCollisionShape_PS.
        public void SealSingleRoot()
        {
            int n = Ents.Count;
            if (n == 0 || Raw.Count != n || Deleted.Count != n) return;
            bool[] parented = ParentFlags(n);
            int chosen = ChooseRoot(parented);
            if (chosen < 0) return;
            if (chosen != 0)
            {
                int[] remap = new int[n];
                var ents = new List<Entity>(n);
                var raw = new List<byte[]>(n);
                var deleted = new List<bool>(n);
                remap[chosen] = 0;
                ents.Add(Ents[chosen]);
                raw.Add(Raw[chosen]);
                deleted.Add(Deleted[chosen]);
                int at = 1;
                for (int i = 0; i < n; i++)
                {
                    if (i == chosen) continue;
                    remap[i] = at++;
                    ents.Add(Ents[i]);
                    raw.Add(Raw[i]);
                    deleted.Add(Deleted[i]);
                }
                for (int i = 0; i < ents.Count; i++) ents[i].Index = i;
                Ents = ents;
                Raw = raw;
                Deleted = deleted;
                for (int i = 0; i < Links.Count; i++)
                {
                    int[] l = Links[i];
                    if (l == null || l.Length < 2) continue;
                    int a = l[0] >= 0 && l[0] < n ? remap[l[0]] : -1;
                    int b = l[1] >= 0 && l[1] < n ? remap[l[1]] : -1;
                    Links[i] = new int[] { a, b };
                }
                chosen = 0;
            }
            DropExtraRoots(n, chosen);
            parented = ParentFlags(n);
            for (int i = 0; i < n; i++)
            {
                if (i == chosen || Deleted[i] || parented[i]) continue;
                Links.Add(new int[] { chosen, i });
            }
            Dirty = true;
        }

        void DropExtraRoots(int n, int chosen)
        {
            var drop = new bool[n];
            int dropped = 0;
            for (int i = 0; i < n; i++)
            {
                if (i == chosen || Deleted[i]) continue;
                Entity e = Ents[i];
                if (e == null || e.Classes.Count != 0) continue;
                if (!string.Equals(e.Name, "Root", StringComparison.Ordinal)) continue;
                drop[i] = true;
                dropped++;
            }
            if (dropped == 0) return;
            for (int i = 0; i < Links.Count; i++)
            {
                int[] l = Links[i];
                if (l == null || l.Length < 2) continue;
                if (l[0] >= 0 && l[0] < n && drop[l[0]]) l[0] = chosen;
            }
            for (int i = Links.Count - 1; i >= 0; i--)
            {
                int[] l = Links[i];
                if (l != null && l.Length >= 2 && l[1] >= 0 && l[1] < n && drop[l[1]])
                    Links.RemoveAt(i);
            }
            for (int i = 0; i < n; i++) if (drop[i]) Deleted[i] = true;
        }

        bool[] ParentFlags(int n)
        {
            var parented = new bool[n];
            for (int i = 0; i < Links.Count; i++)
            {
                int[] l = Links[i];
                if (l == null || l.Length < 2) continue;
                int child = l[1];
                if (child >= 0 && child < n && !Deleted[child]) parented[child] = true;
            }
            return parented;
        }

        int ChooseRoot(bool[] parented)
        {
            int chosen = -1;
            for (int i = 0; i < parented.Length; i++)
            {
                if (Deleted[i] || parented[i]) continue;
                if (chosen < 0) chosen = i;
                else if (!string.Equals(Ents[chosen].Name, "Root", StringComparison.Ordinal)
                    && string.Equals(Ents[i].Name, "Root", StringComparison.Ordinal))
                    chosen = i;
            }
            return chosen;
        }

        public static bool PatchNodeStrings(byte[] raw, Func<int, int> map)
        {
            return PatchNodeStrings(raw, null, map);
        }

        public static bool PatchNodeStrings(byte[] raw, IList<string> table, Func<int, int> map)
        {
            if (raw == null || map == null) return false;
            int p = 0;
            if (!U8At(raw, ref p, out int hc)) return false;
            if (!U8At(raw, ref p, out int dp)) return false;
            if (!SkipAt(raw, ref p, 2)) return false;
            if (!U8At(raw, ref p, out int creator)) return false;
            if (creator != 0 && !SkipAt(raw, ref p, 20)) return false;
            if (!SkipAt(raw, ref p, 84)) return false;
            if (!PatchCommon(raw, ref p, table, map)) return false;
            if (hc != 0 && dp == 0 && !SkipAt(raw, ref p, 20)) return false;
            return p == raw.Length;
        }

        static bool PatchCommon(byte[] raw, ref int p, IList<string> table, Func<int, int> map)
        {
            if (!SkipAt(raw, ref p, 31)) return false;
            if (!SkipAt(raw, ref p, 4)) return false;
            if (!SkipAt(raw, ref p, 6)) return false;
            if (!PatchStr(raw, ref p, map)) return false;
            if (!SkipAt(raw, ref p, 232)) return false;
            if (!SkipAt(raw, ref p, 19)) return false;
            if (!I32At(raw, ref p, out int n) || n < 0 || n > 2000) return false;
            for (int i = 0; i < n; i++)
                if (!PatchClass(raw, ref p, table, map)) return false;
            return true;
        }

        static bool PatchClass(byte[] raw, ref int p, IList<string> table, Func<int, int> map)
        {
            if (!SkipAt(raw, ref p, 8)) return false;
            if (!PeekU16(raw, p, out int classOld)) return false;
            string className = TableAt(table, classOld);
            if (!PatchStr(raw, ref p, map)) return false;
            if (!SkipAt(raw, ref p, 5)) return false;
            if (!SkipAt(raw, ref p, 2)) return false;
            if (!I32At(raw, ref p, out int size) || size < 0) return false;
            int end = p + size;
            if (end < p || end > raw.Length) return false;
            if (!SkipAt(raw, ref p, 2)) return false;
            if (!I32At(raw, ref p, out int props) || props < 0 || props > 100000) return false;
            for (int i = 0; i < props; i++)
            {
                if (!PatchStr(raw, ref p, map)) return false;
                if (!PeekU16(raw, p, out int typeOld)) return false;
                string typeName = table != null && typeOld >= 0 && typeOld < table.Count ? (table[typeOld] ?? "") : "";
                if (!PatchStr(raw, ref p, map)) return false;
                if (!SkipAt(raw, ref p, 2)) return false;
                if (!I32At(raw, ref p, out int sz) || sz < 0) return false;
                if (!PatchPropertyData(raw, ref p, sz, typeName, map)) return false;
            }
            if (!SkipAt(raw, ref p, 2) || p > end) return false;
            if (className == "eCVegetation_PS")
            {
                if (!PatchVegTail(raw, p, end, table, map)) return false;
            }
            else if (className == "eCCollisionShape_PS")
            {
                if (!PatchCollisionTail(raw, p, end, table, map)) return false;
            }
            p = end;
            return SkipAt(raw, ref p, 4);
        }

        // String arrays use the compact flag/count/index layout decoded by TemplateFileReader.
        // Remap every element; remapping only the first index would silently corrupt imported arrays.
        static bool PatchPropertyData(byte[] raw, ref int p, int size, string typeName, Func<int, int> map)
        {
            if (size < 0 || p < 0 || p > raw.Length - size) return false;
            if (string.Equals(typeName, "bTObjArray<class bCString>", StringComparison.Ordinal))
            {
                if (size == 0) return true;
                if (size < 5) return false;
                byte flag = raw[p];
                if (flag == 1)
                {
                    int count = ReadI32(raw, p + 1);
                    if (count < 0 || 5L + count * 2L != size) return false;
                    int item = p + 5;
                    for (int i = 0; i < count; i++)
                    {
                        if (!PatchStr(raw, ref item, map)) return false;
                    }
                }
                else if (flag != 0) return false;
                return SkipAt(raw, ref p, size);
            }

            bool text = size >= 2 && typeName.IndexOf("String", StringComparison.OrdinalIgnoreCase) >= 0;
            if (text)
            {
                if (!PatchStr(raw, ref p, map)) return false;
                return SkipAt(raw, ref p, size - 2);
            }
            return SkipAt(raw, ref p, size);
        }

        static string TableAt(IList<string> table, int idx)
        {
            if (table == null || idx < 0 || idx >= table.Count) return "";
            return table[idx] ?? "";
        }

        // Mesh names for grass and collision live after the property list. The property walk
        // does not see them, so a shorter string table sends the game off the end of the table.
        static bool PatchVegTail(byte[] raw, int o, int end, IList<string> table, Func<int, int> map)
        {
            if (end - o < 17) return true;
            if (!PeekU16(raw, o, out int ver) || ver != 0x0101) return false;
            int defAt = o + 7;
            if (!PatchStr(raw, ref defAt, map)) return false;
            int meshCount = ReadI32(raw, o + 9);
            int meshIds = ReadI32(raw, o + 13);
            if (meshCount < 0 || meshIds < 0 || meshCount > 512 || meshIds > 512) return false;
            int p = o + 17;
            for (int i = 0; i < meshIds; i++)
                if (!PatchVegMesh(raw, ref p, end, table, map)) return false;
            return true;
        }

        static bool PatchVegMesh(byte[] raw, ref int p, int end, IList<string> table, Func<int, int> map)
        {
            if (p + 19 > end || !IsVegMagic(raw, p)) return false;
            if (!PeekU16(raw, p + 6, out int name) || !string.Equals(TableAt(table, name), "eCVegetation_Mesh", StringComparison.Ordinal))
                return false;
            int nameAt = p + 6;
            if (!PatchStr(raw, ref nameAt, map)) return false;
            int size = ReadI32(raw, p + 15);
            int body = p + 19;
            int mend = body + size;
            if (size < 20 || mend < body || mend > end || body + 6 > mend) return false;
            int pc = ReadI32(raw, body + 2);
            if (pc < 0 || pc > 32) return false;
            int q = body + 6;
            for (int i = 0; i < pc; i++)
            {
                if (q + 10 > mend) return false;
                if (!PatchStr(raw, ref q, map)) return false;
                if (!PeekU16(raw, q, out int typeOld)) return false;
                string typeName = TableAt(table, typeOld);
                if (!PatchStr(raw, ref q, map)) return false;
                if (!SkipAt(raw, ref q, 2)) return false;
                if (!I32At(raw, ref q, out int sz) || sz < 0 || q + sz > mend) return false;
                if (!PatchPropertyData(raw, ref q, sz, typeName, map)) return false;
            }
            if (!PatchVegDiffuse(raw, q, mend, map)) return false;
            p = mend;
            if (p + 4 <= end && ReadI32(raw, p) == unchecked((int)0xDEADC0DE)) p += 4;
            return true;
        }

        // The plant picture sits after the mesh properties: version 2, a mesh id, an 8-byte time, then the image name.
        // Joining nodes keeps that index on the donor table, so the game looks up a sack or a crate and draws no grass.
        static bool PatchVegDiffuse(byte[] raw, int q, int mend, Func<int, int> map)
        {
            if (q + 16 > mend) return false;
            if (!PeekU16(raw, q, out int ver) || ver != 2) return false;
            int diffAt = q + 14;
            return PatchStr(raw, ref diffAt, map);
        }

        static bool IsVegMagic(byte[] raw, int o)
        {
            return o >= 0 && o + 6 <= raw.Length
                && raw[o] == 1 && raw[o + 1] == 0 && raw[o + 2] == 1
                && raw[o + 3] == 1 && raw[o + 4] == 0 && raw[o + 5] == 1;
        }

        static bool PatchCollisionTail(byte[] raw, int o, int end, IList<string> table, Func<int, int> map)
        {
            if (o + 4 > end) return true;
            int count = ReadI32(raw, o);
            if (count < 0 || count > 32) return false;
            int p = o + 4;
            for (int s = 0; s < count; s++)
            {
                int start = p;
                if (!SkipShape(raw, ref p, end, out int shapeEnd)) return false;
                int nameAt = start + 6;
                if (!PatchStr(raw, ref nameAt, map)) return false;
                if (!PatchShapeBody(raw, ref p, shapeEnd, table, map)) return false;
                p = shapeEnd;
            }
            return true;
        }

        static bool PatchShapeBody(byte[] raw, ref int cursor, int shapeEnd, IList<string> table, Func<int, int> map)
        {
            if (cursor + 6 > shapeEnd) return false;
            cursor += 2;
            if (cursor + 4 > shapeEnd) return false;
            int np = ReadI32(raw, cursor);
            cursor += 4;
            if (np < 0 || np > 64) return false;
            for (int i = 0; i < np; i++)
            {
                if (cursor + 10 > shapeEnd) return false;
                if (!PatchStr(raw, ref cursor, map)) return false;
                if (!PeekU16(raw, cursor, out int typeOld)) return false;
                string typeName = TableAt(table, typeOld);
                if (!PatchStr(raw, ref cursor, map)) return false;
                if (!SkipAt(raw, ref cursor, 2)) return false;
                if (!I32At(raw, ref cursor, out int sz) || sz < 0 || cursor + sz > shapeEnd) return false;
                if (!PatchPropertyData(raw, ref cursor, sz, typeName, map)) return false;
            }
            if (cursor + 4 <= shapeEnd)
            {
                int meshAt = cursor + 2;
                if (PeekU16(raw, meshAt, out int id) && id >= 0 && table != null && id < table.Count)
                {
                    if (!PatchStr(raw, ref meshAt, map)) return false;
                }
            }
            return true;
        }

        static bool SkipShape(byte[] raw, ref int cursor, int end, out int shapeEnd)
        {
            shapeEnd = cursor;
            if (cursor + 16 > end) return false;
            cursor += 2;
            if (cursor >= end || raw[cursor++] == 0) return false;
            cursor += 3;
            cursor += 2;
            cursor += 3;
            if (cursor + 8 > end) return false;
            cursor += 2;
            int propSys = ReadU16(raw, cursor);
            cursor += 2;
            int sz = ReadI32(raw, cursor);
            cursor += 4;
            int sizeStart = cursor;
            if (propSys < 81)
            {
                if (cursor + 2 > end) return false;
                cursor += 2;
            }
            if (propSys < 82)
            {
                if (cursor + 20 > end) return false;
                cursor += 20;
            }
            int remain = sz - (cursor - sizeStart);
            if (remain < 0 || cursor + remain > end) return false;
            shapeEnd = cursor + remain;
            return true;
        }

        static bool PeekU16(byte[] raw, int p, out int v)
        {
            v = 0;
            if (p < 0 || p + 2 > raw.Length) return false;
            v = (raw[p] & 0xFF) | ((raw[p + 1] & 0xFF) << 8);
            return true;
        }

        static bool PatchStr(byte[] raw, ref int p, Func<int, int> map)
        {
            if (p < 0 || p + 2 > raw.Length) return false;
            int idx = (raw[p] & 0xFF) | ((raw[p + 1] & 0xFF) << 8);
            int neu = map(idx);
            if (neu < 0 || neu > 65535) return false;
            raw[p] = (byte)(neu & 0xFF);
            raw[p + 1] = (byte)((neu >> 8) & 0xFF);
            p += 2;
            return true;
        }

        static bool U8At(byte[] raw, ref int p, out int v)
        {
            v = 0;
            if (p < 0 || p >= raw.Length) return false;
            v = raw[p] & 0xFF;
            p++;
            return true;
        }

        static bool I32At(byte[] raw, ref int p, out int v)
        {
            v = 0;
            if (p < 0 || p + 4 > raw.Length) return false;
            v = (raw[p] & 0xFF) | ((raw[p + 1] & 0xFF) << 8) | ((raw[p + 2] & 0xFF) << 16) | ((raw[p + 3] & 0xFF) << 24);
            p += 4;
            return true;
        }

        static bool SkipAt(byte[] raw, ref int p, int n)
        {
            if (n < 0 || p < 0 || p + n > raw.Length) return false;
            p += n;
            return true;
        }

        public byte[] Bytes()
        {
            int[] remap = new int[Ents.Count];
            int n = 0;
            for (int i = 0; i < Ents.Count; i++) { if (Deleted[i]) remap[i] = -1; else remap[i] = n++; }
            MemoryStream outMs = new MemoryStream(Src.Length + 4096);
            outMs.Write(Src, 0, CountOff);
            WriteI32(outMs, n);
            for (int i = 0; i < Ents.Count; i++) if (!Deleted[i]) { byte[] b = Raw[i]; outMs.Write(b, 0, b.Length); }
            for (int li = 0; li < Links.Count; li++)
            {
                int[] l = Links[li];
                int a = (l[0] >= 0 && l[0] < remap.Length) ? remap[l[0]] : -1;
                int b = (l[1] >= 0 && l[1] < remap.Length) ? remap[l[1]] : -1;
                if (a < 0 || b < 0) continue;
                WriteI32(outMs, a); WriteI32(outMs, b);
            }
            WriteI32(outMs, -1); WriteI32(outMs, -1);
            int tabOld = (int)ReadU32(Src, 10);
            if (LinksEnd < tabOld) outMs.Write(Src, LinksEnd, tabOld - LinksEnd);
            int tabNew = (int)outMs.Length;
            if (TableChanged)
            {
                if (Table.Count > 500000)
                    throw new InvalidOperationException("world string table exceeds the reader's 500,000-entry limit");

                // Preflight every length before writing: the on-disk string length is UInt16.
                // Do not emit a truncated length followed by the full payload.
                for (int ti = 0; ti < Table.Count; ti++)
                {
                    string value = Table[ti] ?? string.Empty;
                    if (Encoding.Latin1.GetByteCount(value) > ushort.MaxValue)
                        throw new InvalidOperationException("world string table entry exceeds the UInt16 byte-length limit at index " + ti);
                }
                WriteU32(outMs, 0xDEADBEEF);
                outMs.WriteByte(1);
                WriteU32(outMs, (uint)Table.Count);
                for (int ti = 0; ti < Table.Count; ti++)
                {
                    string ts = Table[ti] ?? string.Empty;
                    byte[] sb = Encoding.Latin1.GetBytes(ts);
                    WriteU16(outMs, (ushort)sb.Length);
                    outMs.Write(sb, 0, sb.Length);
                }
                int p = tabOld + 4;
                if (p < Src.Length && (Src[p] & 0xFF) != 0)
                {
                    int ns = ReadI32(Src, p + 1); p += 5;
                    for (int i = 0; i < ns && p + 2 <= Src.Length; i++) { int ln = ReadU16(Src, p); p += 2 + ln; }
                }
                else { p = Math.Min(Src.Length, p + 1); }
                if (p < Src.Length) outMs.Write(Src, p, Src.Length - p);
            }
            else
            {
                outMs.Write(Src, tabOld, Src.Length - tabOld);
            }
            byte[] result = outMs.ToArray();
            WriteU32(result, 10, (uint)tabNew);
            return result;
        }

        private static R Genome(byte[] d)
        {
            R r = new R(d);
            if (d.Length >= 22 && Encoding.ASCII.GetString(d, 0, 8) == "GENOMFLE")
            {
                int deadbeef = (int)ReadU32(d, 10);
                r.Table = ReadStringTable(d, deadbeef);
            }
            return r;
        }

        private static string[] ReadStringTable(byte[] d, int off)
        {
            try
            {
                if (off < 0 || off + 5 > d.Length) return new string[0];
                if (ReadU32(d, off) != 0xDEADBEEFu) return new string[0];
                int p = off + 4;
                int flag = d[p++] & 0xFF;
                if (flag == 0) return new string[0];
                int n = ReadI32(d, p); p += 4;
                if (n < 0 || n > 500000) return new string[0];
                string[] t = new string[n];
                for (int i = 0; i < n; i++)
                {
                    int len = ReadU16(d, p); p += 2;
                    if (p + len > d.Length) { t[i] = ""; p = d.Length; break; }
                    t[i] = Encoding.Latin1.GetString(d, p, len);
                    p += len;
                }
                return t;
            }
            catch { return new string[0]; }
        }

        private static void WriteI32(MemoryStream s, int v)
        {
            s.WriteByte((byte)(v & 0xFF)); s.WriteByte((byte)((v >> 8) & 0xFF)); s.WriteByte((byte)((v >> 16) & 0xFF)); s.WriteByte((byte)((v >> 24) & 0xFF));
        }
        private static void WriteU32(MemoryStream s, uint v)
        {
            s.WriteByte((byte)(v & 0xFF)); s.WriteByte((byte)((v >> 8) & 0xFF)); s.WriteByte((byte)((v >> 16) & 0xFF)); s.WriteByte((byte)((v >> 24) & 0xFF));
        }
        private static void WriteU16(MemoryStream s, ushort v)
        {
            s.WriteByte((byte)(v & 0xFF)); s.WriteByte((byte)((v >> 8) & 0xFF));
        }
        private static uint ReadU32(byte[] d, int o)
        {
            return (uint)(d[o] & 0xFF) | ((uint)(d[o + 1] & 0xFF) << 8) | ((uint)(d[o + 2] & 0xFF) << 16) | ((uint)(d[o + 3] & 0xFF) << 24);
        }
        private static int ReadI32(byte[] d, int o) { return (int)ReadU32(d, o); }
        private static int ReadU16(byte[] d, int o) { return (d[o] & 0xFF) | ((d[o + 1] & 0xFF) << 8); }
        private static void WriteU32(byte[] d, int o, uint v)
        {
            d[o] = (byte)(v & 0xFF); d[o + 1] = (byte)((v >> 8) & 0xFF); d[o + 2] = (byte)((v >> 16) & 0xFF); d[o + 3] = (byte)((v >> 24) & 0xFF);
        }

        private sealed class R : BinCursor
        {
            public int CountOff;
            public int LinksStart;
            public int LinksEnd;
            public string[] Table;
            public readonly List<int[]> Links = new List<int[]>();
            private int _limit;

            public int Limit { get { return _limit; } }

            public R(byte[] d) : base(d)
            {
                _limit = d.Length;
            }

            public int PushLimit(int end)
            {
                if (end < Pos || end > _limit)
                    throw new InvalidDataException("WorldFile invalid nested boundary at 0x" + Pos.ToString("X"));
                int previous = _limit;
                _limit = end;
                return previous;
            }

            public void RestoreLimit(int previous)
            {
                _limit = previous;
            }

            public void Require(int count, string context)
            {
                if (count < 0 || Pos < 0 || (long)Pos + count > _limit)
                    throw new InvalidDataException(
                        "WorldFile truncated at 0x" + Pos.ToString("X") +
                        " (need " + count + " byte(s), have " + Math.Max(0, _limit - Pos) +
                        "; context=" + (context ?? "unknown") + ")");
            }

            public new int U8()
            {
                Require(1, "UInt8");
                return D[Pos++] & 0xFF;
            }

            public new int U16()
            {
                Require(2, "UInt16");
                int value = (D[Pos] & 0xFF) | ((D[Pos + 1] & 0xFF) << 8);
                Pos += 2;
                return value;
            }

            public new int I32()
            {
                Require(4, "Int32");
                int value = (D[Pos] & 0xFF) | ((D[Pos + 1] & 0xFF) << 8) |
                    ((D[Pos + 2] & 0xFF) << 16) | (D[Pos + 3] << 24);
                Pos += 4;
                return value;
            }

            public new uint U32()
            {
                Require(4, "UInt32");
                uint value = (uint)(D[Pos] & 0xFF) | ((uint)(D[Pos + 1] & 0xFF) << 8) |
                    ((uint)(D[Pos + 2] & 0xFF) << 16) | ((uint)(D[Pos + 3] & 0xFF) << 24);
                Pos += 4;
                return value;
            }

            public new float F32()
            {
                Require(4, "Single");
                float value = BitConverter.ToSingle(D, Pos);
                Pos += 4;
                return value;
            }

            public override void Skip(int count)
            {
                Require(count, "Skip");
                Pos += count;
            }

            public string Str()
            {
                if (Table != null)
                {
                    int idx = U16();
                    if (idx >= 0 && idx < Table.Length) return Table[idx] ?? "";
                    return "";
                }
                int len = U16();
                Require(len, "Latin1 string payload");
                string value = Encoding.Latin1.GetString(D, Pos, len);
                Pos += len;
                return value;
            }
        }
    }
}
