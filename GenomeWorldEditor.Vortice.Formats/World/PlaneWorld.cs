using GenomeWorldEditor.Dx11.Formats.Mesh;
using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// An empty project the game can boot: G3_World_01, one dynamic sector, the flat landscape cell,
    /// and PC_Hero standing on that cell. The game folder is never written.
    /// New Game looks up the world by the literal name G3_World_01.
    /// After the world activates, Game.dll looks for a sector whose name contains SysDyn
    /// and crashes if that sector is missing.
    /// The session then resolves the entity PC_Camera. Without it the view stays the fog
    /// color, and the startup tutorial writes through that null a moment later.
    /// World_MCP carries the sun, the sky dome and the ambient hemisphere. Without it
    /// the player renders black and the ground has no light to show its surface.
    /// </summary>
    public static class PlaneWorld
    {
        public const string WorldName = "G3_World_01";
        public const string SectorName = "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}";
        public const string MeshLeaf = "New_Landscape_Cell_00.xcmsh";
        public const string CollisionLeaf = CollisionPlane.Leaf;
        // The stone floor and the plane are at altitude 0. The hero origin is the feet.
        const float StartAltitude = 0f;
        const string Retail = @"D:\Data\Data\Projects_compiled";
        const string DonorNode = @"D:\Data\Data\Projects_compiled\G3_World_01\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}\G3_World_01_x-225000y0z-265000_CStat.node";
        const string HeroFile = @"D:\Data\Data\Projects_compiled\G3_World_01\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat";

        public static string Write(string destRoot)
        {
            if (string.IsNullOrWhiteSpace(destRoot)) throw new ArgumentException("dest");
            destRoot = Path.GetFullPath(destRoot);
            if (SectorStamp.IsLibrary(destRoot))
                throw new InvalidOperationException("The game folder is not written.");
            if (!File.Exists(DonorNode) || !File.Exists(HeroFile))
                throw new FileNotFoundException("Retail world files needed to clone the ground and the player are missing.");

            string pack = Path.Combine(destRoot, "Projects_compiled");
            string worldDir = Path.Combine(pack, WorldName);
            Directory.CreateDirectory(worldDir);
            string stalePlane = Path.Combine(pack, "G3_Plane_01");
            if (Directory.Exists(stalePlane)) Directory.Delete(stalePlane, true);
            string staleInfos = Path.Combine(pack, "compiledinfos_G3_Plane_01.bin");
            if (File.Exists(staleInfos)) File.Delete(staleInfos);

            CopyTree(Path.Combine(Retail, "G3_StartUp"), Path.Combine(pack, "G3_StartUp"));
            File.Copy(Path.Combine(Retail, "stringtable.bin"), Path.Combine(pack, "stringtable.bin"), true);
            File.Copy(Path.Combine(Retail, "compiledinfos_G3_StartUp.bin"), Path.Combine(pack, "compiledinfos_G3_StartUp.bin"), true);
            File.Copy(Path.Combine(Retail, "compiledinfos_G3_StartUp.bin"), Path.Combine(pack, "compiledinfos_" + WorldName + ".bin"), true);
            PatchName(Path.Combine(Retail, "Projects.prj"), Path.Combine(pack, "Projects.prj"));
            PatchName(Path.Combine(Retail, "Projects.prjdat"), Path.Combine(pack, "Projects.prjdat"));
            File.Copy(Path.Combine(Retail, "G3_World_01", "G3_World_01.wrl"), Path.Combine(worldDir, WorldName + ".wrl"), true);
            WriteWrldat(Path.Combine(worldDir, WorldName + ".wrldat"),
                "/Data/Projects_compiled/" + WorldName + "/" + WorldName + ".wrldatasc");

            string sectorDir = Path.Combine(worldDir, SectorName);
            if (Directory.Exists(sectorDir)) Directory.Delete(sectorDir, true);
            string staleGround = Path.Combine(worldDir, "Plane_Ground_01");
            if (Directory.Exists(staleGround)) Directory.Delete(staleGround, true);
            var utf8 = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(worldDir, WorldName + ".wrldatasc"),
                "[Common]\r\nSaveGameName\r\n[Sector.List]\r\n", utf8);
            // The starter door is wide enough for a test level. Save stretches it to the content.
            SectorStamp.Create(worldDir, SectorName, worldDir, -500000f, -20000f, -500000f, 500000f, 80000f, 500000f);

            string meshLod = Path.Combine(destRoot, "_compiledMesh", "G3_New_Landscape_01", "lod");
            Directory.CreateDirectory(meshLod);
            LandscapePlane.Write(Path.Combine(meshLod, MeshLeaf));
            string staleRootMesh = Path.Combine(destRoot, "Landscape", MeshLeaf);
            if (File.Exists(staleRootMesh)) File.Delete(staleRootMesh);
            string staleRootDir = Path.Combine(destRoot, "Landscape");
            if (Directory.Exists(staleRootDir) && Directory.GetFileSystemEntries(staleRootDir).Length == 0)
                Directory.Delete(staleRootDir);
            string staleLandscape = Path.Combine(worldDir, "Landscape");
            if (Directory.Exists(staleLandscape)) Directory.Delete(staleLandscape, true);

            File.WriteAllBytes(Path.Combine(sectorDir, SectorName + ".node"), GroundNode());
            File.WriteAllBytes(Path.Combine(sectorDir, SectorName + ".lrentdat"), HeroLayer());
            string physDir = Path.Combine(destRoot, "_compiledPhysic");
            Directory.CreateDirectory(physDir);
            CollisionPlane.Write(Path.Combine(physDir, CollisionLeaf));
            string staleStoneCol = Path.Combine(physDir, "G3_Ground_Stone_Plane_01_COL.xnvmsh");
            if (File.Exists(staleStoneCol)) File.Delete(staleStoneCol);

            long nodeBytes = new FileInfo(Path.Combine(sectorDir, SectorName + ".node")).Length;
            File.WriteAllText(Path.Combine(destRoot, "HOW_TO_COPY.txt"),
                "Delete the game Data\\Projects_compiled folder, then copy this Projects_compiled in its place.\r\n"
                + "Do not merge it onto the previous world. New Game only starts a world named G3_World_01.\r\n"
                + "This folder already contains G3_StartUp.\r\n"
                + "Copy _compiledMesh\\G3_New_Landscape_01\\lod\\" + MeshLeaf + " into the game Data\\_compiledMesh\\G3_New_Landscape_01\\lod.\r\n"
                + "The node is " + nodeBytes.ToString(CultureInfo.InvariantCulture) + " bytes.\r\n"
                + "Copy _compiledPhysic\\" + CollisionLeaf + " into the game Data\\_compiledPhysic.\r\n"
                + "Do not replace _compiledMesh.pak or _compiledPhysic.pak.\r\n"
                + "Active world is " + WorldName + ". The player start is PC_Hero.\r\n"
                + "PC_Camera is in the same layer. The startup tutorial is already marked done.\r\n"
                + "World_MCP is in the same layer and stays at the origin. It is the sun and the sky.\r\n", utf8);
            return Path.Combine(pack, "Projects.prj");
        }

        static byte[] GroundNode()
        {
            WorldFile donor = WorldFile.Open(File.ReadAllBytes(DonorNode), DonorNode);
            if (donor.Ents.Count < 3) throw new InvalidDataException("Ground donor has no mesh entity.");
            WorldFile shell = WorldFile.NewNodeShell(donor);
            for (int i = 0; i < 3; i++)
            {
                float[] boxMin = null;
                float[] boxMax = null;
                float[] place = donor.Ents[i].World;
                if (i == 2)
                {
                    float h = LandscapePlane.DefaultHalfCm;
                    boxMin = new float[] { -h, -1f, -h };
                    boxMax = new float[] { h, 1f, h };
                    place = Identity();
                }
                if (!shell.AdoptRoot(donor, i, Guid.NewGuid().ToByteArray(), place, boxMin, boxMax))
                    throw new InvalidDataException("Ground entity " + i + " was not copied.");
            }
            shell.Links.Add(new int[] { 0, 1 });
            shell.Links.Add(new int[] { 1, 2 });
            // The leaf box was moved to the origin. Its parents still carried the Varant
            // cull sphere, so the renderer never visited the mesh. Collision does not use that sphere.
            float half = LandscapePlane.DefaultHalfCm;
            CoverFloor(shell, 0, half);
            CoverFloor(shell, 1, half);
            CoverFloor(shell, 2, half);
            // Vertices are already in file centimetres, so the ground stays at identity.
            WriteIdentity(shell, 2);
            // The renderer culls from the 84 bytes in front of the entity, and from the box
            // between the tree and the node bounds. Both were still the Varant cell.
            StampFloorVisual(shell, 2, half);
            if (!shell.RetargetVisual(2, MeshLeaf))
                throw new InvalidDataException("The ground mesh name was not written.");
            // The donor cell keeps ResourceFilePath empty and puts the leaf in ResourceFileName.
            // A path that repeats the leaf makes the game look for that string and never open the mesh.
            if (!SetStringProperty(shell, 2, "eCVisualMeshStatic_PS", "ResourceFilePath", ""))
                throw new InvalidDataException("ResourceFilePath was not cleared.");
            var cols = new List<string>();
            var boxes = new Dictionary<int, float[]>();
            boxes[2] = new float[] { -half, -1f, -half, half, 1f, half };
            shell.AimStaticCollision(cols, null, boxes, null);
            if (cols.Count == 0 || !string.Equals(cols[0], CollisionLeaf, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The ground collision name was not written.");
            // The landing ray filters eEShapeGroup Static. A plane holds the body and
            // never ends the jump. Dynamic on this grid threw the body upward.
            // Type 2 makes eCEntity::Read03 miss the end of eCCollisionShape_PS.
            if (!SetStaticGround(shell, 2))
                throw new InvalidDataException("The ground triangles were not marked static.");
            // The donor cell is lightmapped. Instance lets the sun in World_MCP light the ground.
            if (!SetEnumProperty(shell, 2, "eCVisualMeshStatic_PS", "StaticLightingType", 1))
                throw new InvalidDataException("StaticLightingType was not found on the ground.");
            return shell.Bytes();
        }

        static void CoverFloor(WorldFile wf, int index, float half)
        {
            byte[] raw = wf.Raw[index];
            WorldFile.Entity e = wf.Ents[index];
            int m = e.Span.Matrix - e.Span.Start;
            float y0 = -1f;
            float y1 = 1f;
            WriteBox(raw, m + 128, -half, y0, -half, half, y1, half);
            WriteBox(raw, m + 176, -half, y0, -half, half, y1, half);
            float cx = 0f;
            float cy = (y0 + y1) * 0.5f;
            float cz = 0f;
            float ex = half * 2f;
            float ey = y1 - y0;
            float ez = half * 2f;
            float r = 0.5f * (float)Math.Sqrt(ex * ex + ey * ey + ez * ez);
            WriteSphere(raw, m + 200, r, cx, cy, cz);
            WriteSphere(raw, m + 216, r, cx, cy, cz);
        }

        static void StampFloorVisual(WorldFile wf, int index, float half)
        {
            byte[] raw = wf.Raw[index];
            int m = wf.Ents[index].Span.Matrix - wf.Ents[index].Span.Start;
            float y0 = -1f;
            float y1 = 1f;
            WriteBox(raw, m + 152, -half, y0, -half, half, y1, half);
            int vis = VisualOffset(raw);
            if (vis < 0) throw new InvalidDataException("The visual bound is missing.");
            WriteBox(raw, vis, -half, y0, -half, half, y1, half);
            float cy = (y0 + y1) * 0.5f;
            WriteF(raw, vis + 24, 0f);
            WriteF(raw, vis + 28, cy);
            WriteF(raw, vis + 32, 0f);
            WriteF(raw, vis + 36, half);
            WriteF(raw, vis + 40, (y1 - y0) * 0.5f);
            WriteF(raw, vis + 44, half);
            float[] basis = { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };
            for (int i = 0; i < 9; i++) WriteF(raw, vis + 48 + i * 4, basis[i]);
        }

        static int VisualOffset(byte[] raw)
        {
            if (raw == null || raw.Length < 89) return -1;
            int vis = raw[4] != 0 ? 25 : 5;
            if (vis + 84 > raw.Length) return -1;
            return vis;
        }

        static float[] Identity()
        {
            return new float[]
            {
                1f, 0f, 0f, 0f,
                0f, 1f, 0f, 0f,
                0f, 0f, 1f, 0f,
                0f, 0f, 0f, 1f
            };
        }

        static void WriteIdentity(WorldFile wf, int index)
        {
            byte[] raw = wf.Raw[index];
            int m = wf.Ents[index].Span.Matrix - wf.Ents[index].Span.Start;
            float[] basis = Identity();
            WriteBasis(raw, m, basis);
            WriteBasis(raw, m + 64, basis);
            for (int i = 0; i < 16; i++) wf.Ents[index].World[i] = basis[i];
        }

        static void WriteBasis(byte[] raw, int at, float[] basis)
        {
            for (int i = 0; i < 16; i++) WriteF(raw, at + i * 4, basis[i]);
        }

        static void WriteBox(byte[] raw, int at, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            WriteF(raw, at, x0); WriteF(raw, at + 4, y0); WriteF(raw, at + 8, z0);
            WriteF(raw, at + 12, x1); WriteF(raw, at + 16, y1); WriteF(raw, at + 20, z1);
        }

        static void WriteSphere(byte[] raw, int at, float r, float x, float y, float z)
        {
            WriteF(raw, at, r);
            WriteF(raw, at + 4, x); WriteF(raw, at + 8, y); WriteF(raw, at + 12, z);
        }

        static byte[] HeroLayer()
        {
            WorldFile wf = WorldFile.Open(File.ReadAllBytes(HeroFile), HeroFile);
            int hero = -1;
            for (int i = 0; i < wf.Ents.Count; i++)
                if (wf.Ents[i].Name == "PC_Hero") { hero = i; break; }
            if (hero < 0) throw new InvalidDataException("PC_Hero is not in the retail dynamic layer.");

            var keep = new HashSet<int>();
            keep.Add(hero);
            var stack = new Stack<int>();
            stack.Push(hero);
            while (stack.Count > 0)
            {
                int a = stack.Pop();
                for (int i = 0; i < wf.Links.Count; i++)
                {
                    int[] link = wf.Links[i];
                    if (link[0] != a || !keep.Add(link[1])) continue;
                    stack.Push(link[1]);
                }
            }
            int camera = -1;
            for (int i = 0; i < wf.Ents.Count; i++)
                if (wf.Ents[i].Name == "PC_Camera") { camera = i; break; }
            if (camera < 0) throw new InvalidDataException("PC_Camera is not in the retail dynamic layer.");
            keep.Add(camera);
            int sun = -1;
            for (int i = 0; i < wf.Ents.Count; i++)
                if (wf.Ents[i].Name == "World_MCP") { sun = i; break; }
            if (sun < 0) throw new InvalidDataException("World_MCP is not in the retail dynamic layer.");
            keep.Add(sun);

            int anchor = -1;
            if (wf.Ents.Count > 0 && wf.Ents[0].Name == "RootEntity" && NearOrigin(wf.Ents[0]))
            {
                anchor = 0;
                keep.Add(0);
            }

            float ox = wf.Ents[hero].World[12];
            float oy = wf.Ents[hero].World[13];
            float oz = wf.Ents[hero].World[14];
            float dx = 0f - ox, dy = StartAltitude - oy, dz = 0f - oz;
            foreach (int i in keep)
            {
                if (i == anchor || i == sun) continue;
                WorldFile.Entity e = wf.Ents[i];
                int m = e.Span.Matrix - e.Span.Start;
                byte[] raw = wf.Raw[i];
                if (i == hero || i == camera)
                {
                    SetTranslation(raw, m + 48, 0f, StartAltitude, 0f);
                    SetTranslation(raw, m + 112, 0f, StartAltitude, 0f);
                }
                else
                {
                    AddTranslation(raw, m + 48, dx, dy, dz);
                    float lx = Bit(raw, m + 112), ly = Bit(raw, m + 116), lz = Bit(raw, m + 120);
                    if (Math.Abs(lx) > 1000f || Math.Abs(ly) > 1000f || Math.Abs(lz) > 1000f)
                        SetTranslation(raw, m + 112, 0f, 0f, 0f);
                }
                float bx = dx, by = dy, bz = dz;
                if (i == camera)
                {
                    bx = 0f - e.World[12];
                    by = StartAltitude - e.World[13];
                    bz = 0f - e.World[14];
                }
                NudgeBox(raw, m + 128, bx, by, bz);
                NudgeBox(raw, m + 140, bx, by, bz);
                NudgeBox(raw, m + 176, bx, by, bz);
                NudgeBox(raw, m + 188, bx, by, bz);
                NudgeSphere(raw, m + 200, bx, by, bz);
                NudgeSphere(raw, m + 216, bx, by, bz);
            }
            for (int i = 0; i < wf.Ents.Count; i++)
                if (!keep.Contains(i)) wf.Deleted[i] = true;
            if (anchor == 0)
            {
                wf.Links.Add(new int[] { 0, hero });
                wf.Links.Add(new int[] { 0, camera });
            }
            if (!SetLongProperty(wf.Raw[hero], wf, "gCPlayerMemory_PS", "TutorialFlags", 1))
                throw new InvalidDataException("TutorialFlags was not found on PC_Hero.");
            return wf.Bytes();
        }

        static bool SetStaticGround(WorldFile wf, int index)
        {
            if (index < 0 || index >= wf.Raw.Count) return false;
            WorldFile.Entity e = wf.Ents[index];
            if (!e.Span.Valid) return false;
            byte[] raw = wf.Raw[index];
            int p = (e.Span.Matrix - e.Span.Start) + 251;
            if (p < 4 || p + 4 > raw.Length) return false;
            int n = BitConverter.ToInt32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return false;
                p += 2;
                p += 6;
                string cn = TableAt(wf, raw, ref p);
                if (p + 11 > raw.Length) return false;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return false;
                int classSize = BitConverter.ToInt32(raw, p);
                p += 4;
                int classEnd = p + classSize;
                if (classSize < 0 || classEnd > raw.Length) return false;
                if (cn != "eCCollisionShape_PS") { p = classEnd + 4; continue; }
                if (p + 6 > classEnd) return false;
                p += 2;
                int np = BitConverter.ToInt32(raw, p);
                p += 4;
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > classEnd) return false;
                    TableAt(wf, raw, ref p);
                    TableAt(wf, raw, ref p);
                    if (p + 6 > classEnd) return false;
                    p += 2;
                    int sz = BitConverter.ToInt32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > classEnd) return false;
                    p += sz;
                }
                if (p + 6 > classEnd) return false;
                p += 2;
                int shapes = BitConverter.ToInt32(raw, p);
                p += 4;
                if (shapes != 1) return false;
                if (p + 20 > classEnd) return false;
                p += 2 + 1 + 3 + 2 + 3 + 2;
                int propSys = BitConverter.ToUInt16(raw, p);
                p += 2;
                int shapeSize = BitConverter.ToInt32(raw, p);
                p += 4;
                int sizeStart = p;
                if (propSys < 81) p += 2;
                if (propSys < 82) p += 20;
                int shapeEnd = sizeStart + shapeSize;
                if (shapeSize < 0 || shapeEnd > classEnd || p > shapeEnd) return false;
                if (p + 6 > shapeEnd) return false;
                p += 2;
                int snp = BitConverter.ToInt32(raw, p);
                p += 4;
                int typeAt = -1;
                int groupAt = -1;
                for (int pi = 0; pi < snp; pi++)
                {
                    if (p + 10 > shapeEnd) return false;
                    string pn = TableAt(wf, raw, ref p);
                    TableAt(wf, raw, ref p);
                    if (p + 6 > shapeEnd) return false;
                    p += 2;
                    int sz = BitConverter.ToInt32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > shapeEnd) return false;
                    if (pn == "ShapeType" && sz >= 6) typeAt = p + 2;
                    if (pn == "Group" && sz >= 6) groupAt = p + 2;
                    p += sz;
                }
                if (typeAt < 0 || groupAt < 0 || shapeEnd - p != 44) return false;
                if (BitConverter.ToInt32(raw, typeAt) != 1) return false;
                // eEShapeGroup Static. The ground ray filters on this group.
                raw[groupAt] = 0;
                raw[groupAt + 1] = 0;
                raw[groupAt + 2] = 0;
                raw[groupAt + 3] = 0;
                return true;
            }
            return false;
        }

        static void WriteStoneMesh(string path)
        {
            const string src = @"D:\Data\Data\_compiledMesh\G3_Objects_Myrtana_Misc_01\G3_Object_Pelt_01.xcmsh";
            const string stone = "G3_Nature_Ground_Stone_01_A.xshmat";
            byte[] d = File.ReadAllBytes(src);
            int beef = IndexOf(d, new byte[] { 0xEF, 0xBE, 0xAD, 0xDE });
            if (beef < 8 || BitConverter.ToUInt16(d, 103) != 5 || BitConverter.ToUInt32(d, 105) != 0x1d2u)
                throw new InvalidDataException("The pelt mesh is not the file this floor is copied from.");
            int uv = 361;
            if (uv + 32 > beef) throw new InvalidDataException("The pelt UV stream moved.");
            const float tiles = 40f;
            const float minX = -40.7177734375f;
            const float maxX = 40.7177734375f;
            const float minZ = -71.138427734375f;
            const float maxZ = 71.138427734375f;
            int pos = 189;
            for (int i = 0; i < 4; i++)
            {
                float x = BitConverter.ToSingle(d, pos + i * 12);
                float z = BitConverter.ToSingle(d, pos + i * 12 + 8);
                float u = (x - minX) / (maxX - minX) * tiles;
                float v = (z - minZ) / (maxZ - minZ) * tiles;
                Buffer.BlockCopy(BitConverter.GetBytes(u), 0, d, uv + i * 8, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(v), 0, d, uv + i * 8 + 4, 4);
            }
            int q = beef + 5;
            int n = BitConverter.ToInt32(d, q);
            q += 4;
            if (n != 6) throw new InvalidDataException("The pelt string table changed.");
            var names = new string[n];
            for (int i = 0; i < n; i++)
            {
                int len = BitConverter.ToUInt16(d, q);
                q += 2;
                names[i] = Encoding.ASCII.GetString(d, q, len);
                q += len;
            }
            if (q != d.Length || names[5] != "01 - Default.xshmat")
                throw new InvalidDataException("The pelt material string moved.");
            names[5] = stone;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                ms.Write(d, 0, beef + 4);
                w.Write((byte)1);
                w.Write(n);
                for (int i = 0; i < n; i++)
                {
                    byte[] text = Encoding.ASCII.GetBytes(names[i]);
                    w.Write((ushort)text.Length);
                    w.Write(text);
                }
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        static int IndexOf(byte[] data, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= data.Length; i++)
            {
                bool same = true;
                for (int k = 0; k < needle.Length; k++) if (data[i + k] != needle[k]) { same = false; break; }
                if (same) return i;
            }
            return -1;
        }

        static byte[] PlaneGeometry(float half)
        {
            var b = new MemoryStream(96);
            var w = new BinaryWriter(b);
            w.Write((ushort)74);
            w.Write(half);
            w.Write(half);
            w.Write(1f); w.Write(0f); w.Write(0f);
            w.Write(0f); w.Write(0f); w.Write(1f);
            w.Write(0f); w.Write(-1f); w.Write(0f);
            w.Write(0f); w.Write(0f); w.Write(0f);
            w.Write((ushort)1);
            // Retail floor planes are flat in altitude. A metre-thick box was the landing volume.
            w.Write(-half); w.Write(0f); w.Write(-half);
            w.Write(half); w.Write(0f); w.Write(half);
            w.Write(new byte[12]);
            byte[] raw = b.ToArray();
            if (raw.Length != 96) throw new InvalidDataException("plane geometry");
            return raw;
        }

        static void AddI32(byte[] raw, int at, int delta)
        {
            int v = BitConverter.ToInt32(raw, at) + delta;
            Buffer.BlockCopy(BitConverter.GetBytes(v), 0, raw, at, 4);
        }

        static bool SetStringProperty(WorldFile wf, int index, string className, string propName, string value)
        {
            if (index < 0 || index >= wf.Raw.Count) return false;
            WorldFile.Entity e = wf.Ents[index];
            if (!e.Span.Valid) return false;
            byte[] raw = wf.Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return false;
            int n = BitConverter.ToInt32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            int id = wf.Intern(value ?? "");
            if (id < 0 || id > 65535) return false;
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return false;
                p += 2;
                p += 6;
                string cn = TableAt(wf, raw, ref p);
                if (p + 11 > raw.Length) return false;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return false;
                int size = BitConverter.ToInt32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length) return false;
                if (p + 6 > raw.Length) return false;
                p += 2;
                int np = BitConverter.ToInt32(raw, p);
                p += 4;
                if (np < 0 || np > 4000) return false;
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > raw.Length || p > end) return false;
                    string pn = TableAt(wf, raw, ref p);
                    TableAt(wf, raw, ref p);
                    if (p + 6 > raw.Length) return false;
                    p += 2;
                    int sz = BitConverter.ToInt32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > raw.Length) return false;
                    if (cn == className && pn == propName && sz == 2)
                    {
                        raw[p] = (byte)id;
                        raw[p + 1] = (byte)(id >> 8);
                        return true;
                    }
                    p += sz;
                }
                p = end;
                if (p + 4 > raw.Length || BitConverter.ToUInt32(raw, p) != 0xDEADC0DEu) return false;
                p += 4;
            }
            return false;
        }

        static bool SetEnumProperty(WorldFile wf, int index, string className, string propName, int value)
        {
            if (index < 0 || index >= wf.Raw.Count) return false;
            WorldFile.Entity e = wf.Ents[index];
            if (!e.Span.Valid) return false;
            byte[] raw = wf.Raw[index];
            int mOff = e.Span.Matrix - e.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return false;
            int n = BitConverter.ToInt32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return false;
                p += 2;
                p += 6;
                string cn = TableAt(wf, raw, ref p);
                if (p + 11 > raw.Length) return false;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return false;
                int size = BitConverter.ToInt32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length) return false;
                if (p + 6 > raw.Length) return false;
                p += 2;
                int np = BitConverter.ToInt32(raw, p);
                p += 4;
                if (np < 0 || np > 4000) return false;
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > raw.Length || p > end) return false;
                    string pn = TableAt(wf, raw, ref p);
                    TableAt(wf, raw, ref p);
                    if (p + 6 > raw.Length) return false;
                    p += 2;
                    int sz = BitConverter.ToInt32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > raw.Length) return false;
                    if (cn == className && pn == propName && sz == 6)
                    {
                        raw[p + 2] = (byte)value;
                        raw[p + 3] = 0;
                        raw[p + 4] = 0;
                        raw[p + 5] = 0;
                        return true;
                    }
                    p += sz;
                }
                p = end;
                if (p + 4 > raw.Length || BitConverter.ToUInt32(raw, p) != 0xDEADC0DEu) return false;
                p += 4;
            }
            return false;
        }

        static bool SetLongProperty(byte[] raw, WorldFile wf, string className, string propName, int value)
        {
            int p = 4;
            int creator = raw[p];
            p += 1;
            if (creator != 0) p += 20;
            p += 2 + 2 + 20 + 7 + 4 + 2 + 1 + 3;
            p += 2;
            p += 64 + 64 + 12 + 12 + 24 + 12 + 12 + 32 + 4 + 1 + 4 + 4 + 4 + 2;
            int n = BitConverter.ToInt32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return false;
            for (int c = 0; c < n; c++)
            {
                p += 2 + 6;
                string cn = TableAt(wf, raw, ref p);
                p += 5;
                p += 2;
                int size = BitConverter.ToInt32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end > raw.Length) return false;
                p += 2;
                int np = BitConverter.ToInt32(raw, p);
                p += 4;
                if (cn == className)
                {
                    for (int i = 0; i < np; i++)
                    {
                        string pn = TableAt(wf, raw, ref p);
                        TableAt(wf, raw, ref p);
                        p += 2;
                        int sz = BitConverter.ToInt32(raw, p);
                        p += 4;
                        if (pn == propName && sz == 4)
                        {
                            raw[p] = (byte)value;
                            raw[p + 1] = 0;
                            raw[p + 2] = 0;
                            raw[p + 3] = 0;
                            return true;
                        }
                        p += sz;
                    }
                    return false;
                }
                p = end + 4;
            }
            return false;
        }

        static string TableAt(WorldFile wf, byte[] raw, ref int p)
        {
            int idx = raw[p] | (raw[p + 1] << 8);
            p += 2;
            if (idx < 0 || idx >= wf.Table.Count) return "";
            return wf.Table[idx] ?? "";
        }

        static bool NearOrigin(WorldFile.Entity e)
        {
            return Math.Abs(e.World[12]) < 1f && Math.Abs(e.World[13]) < 1f && Math.Abs(e.World[14]) < 1f;
        }

        static float Bit(byte[] raw, int at)
        {
            if (at < 0 || at + 4 > raw.Length) return 0f;
            return BitConverter.ToSingle(raw, at);
        }

        static void SetTranslation(byte[] raw, int at, float x, float y, float z)
        {
            if (at < 0 || at + 12 > raw.Length) return;
            WriteF(raw, at, x); WriteF(raw, at + 4, y); WriteF(raw, at + 8, z);
        }

        static void AddTranslation(byte[] raw, int at, float dx, float dy, float dz)
        {
            if (at < 0 || at + 12 > raw.Length) return;
            WriteF(raw, at, Bit(raw, at) + dx);
            WriteF(raw, at + 4, Bit(raw, at + 4) + dy);
            WriteF(raw, at + 8, Bit(raw, at + 8) + dz);
        }

        static void NudgeBox(byte[] raw, int at, float dx, float dy, float dz)
        {
            float x = Bit(raw, at), y = Bit(raw, at + 4), z = Bit(raw, at + 8);
            if (!float.IsFinite(x) || Math.Abs(x) > 2000000f) return;
            if (!float.IsFinite(y) || Math.Abs(y) > 2000000f) return;
            if (!float.IsFinite(z) || Math.Abs(z) > 2000000f) return;
            SetTranslation(raw, at, x + dx, y + dy, z + dz);
        }

        static void NudgeSphere(byte[] raw, int at, float dx, float dy, float dz)
        {
            float r = Bit(raw, at);
            if (!float.IsFinite(r) || r <= 1f || r > 500000f) return;
            AddTranslation(raw, at + 4, dx, dy, dz);
        }

        static void WriteF(byte[] raw, int at, float v)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(v), 0, raw, at, 4);
        }

        static void PatchName(string src, string dst)
        {
            byte[] oldName = Encoding.ASCII.GetBytes("G3_World_01");
            byte[] newName = Encoding.ASCII.GetBytes(WorldName);
            byte[] data = File.ReadAllBytes(src);
            int hits = 0;
            for (int i = 0; i + oldName.Length <= data.Length; i++)
            {
                bool same = true;
                for (int k = 0; k < oldName.Length; k++) if (data[i + k] != oldName[k]) { same = false; break; }
                if (!same) continue;
                Buffer.BlockCopy(newName, 0, data, i, newName.Length);
                hits++;
                i += oldName.Length - 1;
            }
            if (hits < 1) throw new InvalidDataException("G3_World_01 was not in " + src);
            Directory.CreateDirectory(Path.GetDirectoryName(dst) ?? destDirOf(dst));
            File.WriteAllBytes(dst, data);
        }

        static string destDirOf(string dst) { return Path.GetDirectoryName(dst) ?? ""; }

        static void WriteWrldat(string path, string virt)
        {
            byte[] text = Encoding.ASCII.GetBytes(virt);
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(Encoding.ASCII.GetBytes("GENOMFLE"));
                bw.Write((ushort)1);
                bw.Write(0x12);
                bw.Write(0x24);
                bw.Write(unchecked((int)0xDEADBEEF));
                bw.Write((byte)1);
                bw.Write(1);
                bw.Write((ushort)text.Length);
                bw.Write(text);
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        static void CopyTree(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(src))
                CopyTree(dir, Path.Combine(dst, Path.GetFileName(dir)));
        }
    }
}
