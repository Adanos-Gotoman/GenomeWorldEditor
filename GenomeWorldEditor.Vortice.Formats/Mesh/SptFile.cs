using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// SpeedTree RT 1.6 token reader (__IdvSpt_02_). Gothic .spt files store the
    /// generator, not a mesh. This builds a Y-up spine from the length, radius,
    /// gravity and angle-profile splines, then leaf cards. Azimuth uses a seeded
    /// generator, so it will not match the game's Davies random branch for branch.
    /// </summary>
    public static class SptFile
    {
        const int BeginFile = 1000;
        const int EndFile = 1001;
        const int BeginTreeInfo = 1002;
        const int EndTreeInfo = 1003;
        const int BeginGeneralLeaf = 1004;
        const int EndGeneralLeaf = 1005;
        const int LeafLevelCount = 1006;
        const int BeginLeafLevel = 1007;
        const int EndLeafLevel = 1008;
        const int BeginSingleLeaf = 1009;
        const int BeginWind = 1011;
        const int EndWind = 1012;
        const int BeginBranchInfo = 1014;
        const int EndBranchInfo = 1015;
        const int BeginBranchLevel = 1016;
        const int EndBranchLevel = 1017;

        const int BranchDisturbance = 6000;
        const int BranchLength = 6004;
        const int BranchRadius = 6005;
        const int BranchRadiusScale = 6006;
        const int BranchStartAngle = 6007;
        const int BranchCross = 6008;
        const int BranchSegments = 6009;
        const int BranchFirst = 6010;
        const int BranchLast = 6011;
        const int BranchFrequency = 6012;

        const int LeafFilename = 4003;
        const int LeafSize = 4005;
        const int LeafSizeUsed = 4006;

        const int BeginLeafCluster = 7000;
        const int EndLeafCluster = 7001;
        const int BeginLeafLod = 7002;
        const int EndLeafLod = 7003;
        const int BeginBillboard = 7004;
        const int EndBillboard = 7005;
        const int BillboardPos = 7015;

        const string Header = "__IdvSpt_02_";

        public static XmshData BuildPreview(byte[] data)
        {
            if (data == null || data.Length < 16) return null;
            Tree tree;
            try { tree = Read(data); }
            catch { return null; }
            if (tree == null || tree.Size <= 0.0001f) return null;
            return MakeMesh(tree);
        }

        sealed class Tree
        {
            public float Size = 1f;
            public int Seed = 1;
            public string Bark = "";
            public string Composite = "";
            public readonly List<float[]> LeafMaps = new List<float[]>();
            public readonly List<Level> Levels = new List<Level>();
            public readonly List<LeafTex> Leaves = new List<LeafTex>();
            public readonly List<float> LeafPos = new List<float>();
        }

        sealed class Level
        {
            public string Length = "";
            public string Radius = "";
            public string RadiusScale = "";
            public string StartAngle = "";
            public string Disturbance = "";
            public string Gravity = "";
            public string AngleProfile = "";
            public float STile = 1f;
            public float TTile = 1f;
            public int Segments = 4;
            public int Cross = 8;
            public float First = 0.2f;
            public float Last = 0.9f;
            public float Frequency = 1f;
        }

        sealed class LeafTex
        {
            public string File = "";
            public float W;
            public float H;
            public float UsedW;
            public float UsedH;
        }

        static Tree Read(byte[] data)
        {
            var r = new R(data);
            if (r.I32() != BeginFile) return null;
            if (r.Str() != Header) return null;
            var tree = new Tree();
            int token = r.I32();
            while (token != EndFile)
            {
                if (token == BeginTreeInfo) ReadTree(r, tree);
                else if (token == BeginGeneralLeaf) ReadLeaves(r, tree);
                else if (token == BeginWind) SkipWind(r);
                else return tree.Size > 0f ? tree : null;
                if (r.Left < 4) break;
                token = r.I32();
            }
            if (r.Left >= 4 && r.PeekI32() == BeginLeafCluster)
            {
                r.I32();
                ReadCluster(r, tree);
            }
            try { ReadTail(r, tree); }
            catch { /* a later block must not drop the tree */ }
            if (tree.Composite.Length == 0) tree.Composite = ScanComposite(data);
            return tree;
        }

        static void ReadTree(R r, Tree tree)
        {
            int token = r.I32();
            while (token != EndTreeInfo)
            {
                if (token == 2000) tree.Bark = LeafName(r.Str());
                else if (token == 2005) tree.Seed = r.I32();
                else if (token == 2001 || token == 2003) r.F32();
                else if (token == 2002) r.U8();
                else if (token == 2004) r.I32();
                else if (token == 2006) tree.Size = r.F32();
                else if (token == 2007) r.F32();
                else if (token == BeginBranchInfo) ReadBranches(r, tree);
                else throw new InvalidDataException("tree token " + token);
                token = r.I32();
            }
        }

        static void ReadBranches(R r, Tree tree)
        {
            int count = r.I32();
            if (count < 0 || count > 32) throw new InvalidDataException("branch count");
            for (int i = 0; i < count; i++)
            {
                if (r.I32() != BeginBranchLevel) throw new InvalidDataException("branch level");
                var lv = new Level();
                int token = r.I32();
                while (token != EndBranchLevel)
                {
                    if (token == BranchLength) lv.Length = r.Str();
                    else if (token == BranchRadius) lv.Radius = r.Str();
                    else if (token == BranchRadiusScale) lv.RadiusScale = r.Str();
                    else if (token == BranchStartAngle) lv.StartAngle = r.Str();
                    else if (token == BranchCross) lv.Cross = r.I32();
                    else if (token == BranchSegments) lv.Segments = r.I32();
                    else if (token == BranchFirst) lv.First = r.F32();
                    else if (token == BranchLast) lv.Last = r.F32();
                    else if (token == BranchFrequency) lv.Frequency = r.F32();
                    else if (token == BranchDisturbance) lv.Disturbance = r.Str();
                    else if (token == 6001) lv.Gravity = r.Str();
                    else if (token == 6017) lv.AngleProfile = r.Str();
                    else if (token == 6002 || token == 6003) r.Str();
                    else if (token == 6013) lv.STile = r.F32();
                    else if (token == 6014) lv.TTile = r.F32();
                    else if (token == 6015 || token == 6016) r.U8();
                    else throw new InvalidDataException("branch token " + token);
                    token = r.I32();
                }
                tree.Levels.Add(lv);
            }
            if (r.I32() != EndBranchInfo) throw new InvalidDataException("end branch");
        }

        static void ReadLeaves(R r, Tree tree)
        {
            int token = r.I32();
            while (token != EndGeneralLeaf)
            {
                if (token == 3000 || token == 3002 || token == 3004 || token == 3005 || token == 3007 || token == 3010) r.F32();
                else if (token == 3001 || token == 3008) r.I32();
                else if (token == 3003 || token == 3006 || token == 3009) r.U8();
                else if (token == BeginSingleLeaf)
                {
                    if (r.I32() != LeafLevelCount) throw new InvalidDataException("leaf count token");
                    int count = r.I32();
                    if (count < 0 || count > 64) throw new InvalidDataException("leaf count");
                    for (int i = 0; i < count; i++)
                    {
                        if (r.I32() != BeginLeafLevel) throw new InvalidDataException("leaf level");
                        var leaf = new LeafTex();
                        int t = r.I32();
                        while (t != EndLeafLevel)
                        {
                            if (t == 4000) r.U8();
                            else if (t == 4001 || t == 4004) SkipVec3(r);
                            else if (t == 4002 || t == 4007) r.F32();
                            else if (t == LeafFilename) leaf.File = LeafName(r.Str());
                            else if (t == LeafSize) ReadSize(r, leaf, false);
                            else if (t == LeafSizeUsed) ReadSize(r, leaf, true);
                            else throw new InvalidDataException("leaf token " + t);
                            t = r.I32();
                        }
                        if (leaf.File.Length > 0) tree.Leaves.Add(leaf);
                    }
                    r.I32();
                }
                else throw new InvalidDataException("leaf info " + token);
                token = r.I32();
            }
        }

        static void ReadSize(R r, LeafTex leaf, bool used)
        {
            float x = r.F32();
            float y = r.F32();
            r.F32();
            if (used)
            {
                if (x > 0.0001f) leaf.UsedW = x;
                if (y > 0.0001f) leaf.UsedH = y;
            }
            else
            {
                if (x > 0.0001f) leaf.W = x;
                if (y > 0.0001f) leaf.H = y;
            }
        }

        static void SkipVec3(R r) { r.F32(); r.F32(); r.F32(); }

        static void SkipWind(R r)
        {
            int token = r.I32();
            while (token != EndWind)
            {
                if (token == 5000 || token == 5001 || token == 5002 || token == 5003 || token == 5004) SkipVec3(r);
                else if (token == 5005) r.F32();
                else if (token == 5006) r.U8();
                else throw new InvalidDataException("wind " + token);
                token = r.I32();
            }
        }

        static void ReadCluster(R r, Tree tree)
        {
            int lods = r.I32();
            if (lods < 0 || lods > 16) return;
            int token = r.I32();
            int lod = 0;
            while (token != EndLeafCluster && r.Left >= 4)
            {
                if (token != BeginLeafLod) return;
                token = r.I32();
                while (token != EndLeafLod)
                {
                    if (token != BeginBillboard) return;
                    token = r.I32();
                    float px = 0, py = 0, pz = 0;
                    bool has = false;
                    while (token != EndBillboard)
                    {
                        if (token == 7006) { r.I32(); r.I32(); }
                        else if (token == 7007 || token == 7008 || token == 7011 || token == 7012) r.U8();
                        else if (token == 7010 || token == BillboardPos)
                        {
                            float x = r.F32(); float y = r.F32(); float z = r.F32();
                            if (token == BillboardPos) { px = x; py = y; pz = z; has = true; }
                        }
                        else if (token == 7013) r.I32();
                        else if (token == 7016) r.F32();
                        else return;
                        token = r.I32();
                    }
                    if (lod == 0 && has && tree.LeafPos.Count < 4096 * 3)
                    {
                        // Same Y-up space as the grown branches. FixSptMeshCoords swaps once.
                        tree.LeafPos.Add(px);
                        tree.LeafPos.Add(py);
                        tree.LeafPos.Add(pz);
                    }
                    token = r.I32();
                }
                lod++;
                token = r.I32();
            }
        }

        static string LeafName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int slash = path.LastIndexOfAny(new[] { '/', '\\' });
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }

        static XmshData MakeMesh(Tree tree)
        {
            var mesh = new XmshData();
            var bark = new XmshData.SubMesh();
            bark.MaterialName = tree.Bark.Length > 0 ? tree.Bark : "bark";
            bark.DiffuseTexture = tree.Bark;
            var rng = new Lcg(tree.Seed);
            int budget = 25000;
            var tips = new List<Vector3>();
            bool storedLeaves = tree.LeafPos.Count >= 3;
            if (tree.Levels.Count > 0)
                Grow(tree, bark, tips, 0, 0f, Vector3.Zero, Vector3.UnitY, 0f, ref rng, ref budget);
            float height = 0.2f;
            for (int i = 1; i < bark.Positions.Count; i += 3)
                if (bark.Positions[i] > height) height = bark.Positions[i];
            if (bark.Positions.Count == 0)
            {
                height = tree.Size > 0.2f ? tree.Size * 0.45f : 1f;
                AddCylinder(bark, height, height * 0.04f, height * 0.01f, 8, 4);
            }
            mesh.SubMeshes.Add(bark);

            LeafTex leaf = tree.Leaves.Count > 0 ? tree.Leaves[0] : null;
            float cardW;
            float cardH;
            // SpeedTree uses the authored leaf size in tree units. Multiplying by Size again
            // and then clamping every species to 35% of the height made every crown the same blob.
            if (leaf != null && leaf.UsedW > 0.0001f)
            {
                cardW = leaf.UsedW;
                cardH = leaf.UsedH > 0.0001f ? leaf.UsedH : leaf.UsedW;
            }
            else if (leaf != null && leaf.W > 0.0001f)
            {
                cardW = leaf.W;
                cardH = leaf.H > 0.0001f ? leaf.H : leaf.W;
                if (cardW < 0.02f) { cardW *= tree.Size; cardH *= tree.Size; }
            }
            else
            {
                cardW = height * 0.08f;
                cardH = cardW;
            }
            float cap = height * 0.16f;
            if (cap < 0.15f) cap = 0.15f;
            if (cardW > cap) cardW = cap;
            if (cardH > cap) cardH = cap;
            if (cardW < 0.04f) cardW = height * 0.08f;
            if (cardH < 0.04f) cardH = cardW;
            var cards = new XmshData.SubMesh();
            string leafName = leaf != null && leaf.File.Length > 0 ? leaf.File : "leaf";
            cards.MaterialName = "leaf_" + leafName;
            cards.DiffuseTexture = tree.Composite.Length > 0 ? tree.Composite : (leaf != null ? leaf.File : "");
            int cardsLeft = 1800;
            if (tree.LeafPos.Count >= 3)
            {
                int n = tree.LeafPos.Count / 3;
                int step = n > cardsLeft ? (n + cardsLeft - 1) / cardsLeft : 1;
                if (step < 1) step = 1;
                int drawn = 0;
                for (int i = 0; i < n && cardsLeft > 0; i += step)
                {
                    float x = tree.LeafPos[i * 3];
                    float y = tree.LeafPos[i * 3 + 1];
                    float z = tree.LeafPos[i * 3 + 2];
                    AddCard(cards, x, y, z, i * 0.9f, cardW, cardH, MapOrFull(tree, drawn));
                    drawn++;
                    cardsLeft--;
                }
            }
            else
            {
                for (int i = 0; i < tips.Count && cardsLeft > 0; i++)
                {
                    var p = tips[i];
                    AddCard(cards, p.X, p.Y, p.Z, i * 0.9f, cardW, cardH, MapOrFull(tree, i));
                    cardsLeft--;
                }
                if (cards.Positions.Count == 0)
                {
                    int n = 10;
                    for (int i = 0; i < n; i++)
                    {
                        float yaw = (float)(i * Math.PI * 2.0 / n);
                        float y = height * (0.55f + 0.38f * ((i % 3) / 2f));
                        float ring = height * 0.22f;
                        AddCard(cards, (float)Math.Cos(yaw) * ring, y, (float)Math.Sin(yaw) * ring, yaw, cardW, cardH, MapOrFull(tree, i));
                    }
                }
            }
            if (cards.Positions.Count > 0) mesh.SubMeshes.Add(cards);
            return mesh;
        }

        static void AddCylinder(XmshData.SubMesh sm, float height, float baseR, float tipR, int sides, int stacks)
        {
            int row = sides + 1;
            for (int s = 0; s <= stacks; s++)
            {
                float t = s / (float)stacks;
                float y = height * t;
                float rad = baseR + (tipR - baseR) * t;
                for (int i = 0; i <= sides; i++)
                {
                    float u = i / (float)sides;
                    float ang = (float)(u * Math.PI * 2.0);
                    AddVert(sm, (float)Math.Cos(ang) * rad, y, (float)Math.Sin(ang) * rad, u, t);
                }
            }
            for (int s = 0; s < stacks; s++)
            {
                for (int i = 0; i < sides; i++)
                {
                    uint a = (uint)(s * row + i);
                    uint b = a + (uint)row;
                    sm.Indices.Add(a); sm.Indices.Add(b); sm.Indices.Add(a + 1);
                    sm.Indices.Add(a + 1); sm.Indices.Add(b); sm.Indices.Add(b + 1);
                }
            }
        }

        static void Grow(Tree tree, XmshData.SubMesh bark, List<Vector3> tips, int level, float parentPercent, Vector3 origin, Vector3 parentDir, float parentRadius, ref Lcg rng, ref int budget)
        {
            if (level < 0 || level >= tree.Levels.Count || budget < 32) return;
            Level lv = tree.Levels[level];
            float length = Eval(lv.Length, parentPercent) * tree.Size;
            if (length < 0.02f && level == 0) length = Math.Max(0.2f, tree.Size * 0.4f);
            if (length < 0.02f) return;
            float radius = Eval(lv.Radius, parentPercent) * tree.Size;
            if (radius < 0.004f) radius = length * 0.035f;
            if (parentRadius > 0f && radius > parentRadius * 0.85f)
                radius = parentRadius * 0.85f;

            int segs = lv.Segments;
            if (segs < 2) segs = 2;
            if (segs > 8) segs = 8;
            int sides = lv.Cross;
            if (sides < 4) sides = 4;
            if (sides > 8) sides = 8;

            Vector3 dir = parentDir.LengthSquared() < 1e-6f ? Vector3.UnitY : Vector3.Normalize(parentDir);
            if (level > 0)
                dir = Tilt(dir, rng.Next() * 360f - 180f, Eval(lv.StartAngle, parentPercent));
            else
            {
                float start = Eval(lv.StartAngle, 0f);
                if (start > 1f && start < 80f)
                    dir = RotateAround(Vector3.UnitY, Vector3.UnitX, start);
            }

            var pts = new Vector3[segs + 1];
            var rads = new float[segs + 1];
            pts[0] = origin;
            rads[0] = Math.Max(0.003f, radius * RadiusScaleAt(lv, 0f));
            Vector3 cur = dir;
            float run = 0f;
            for (int i = 1; i <= segs; i++)
            {
                float progress = i / (float)segs;
                float segLen = length * progress - run;
                float minSeg = length / segs;
                if (segLen < minSeg * 0.25f) segLen = minSeg;
                cur = ApplyGravity(cur, lv, progress, parentPercent);
                cur = Disturb(cur, lv, ref rng);
                if (cur.LengthSquared() < 1e-8f) cur = dir;
                else cur = Vector3.Normalize(cur);
                pts[i] = pts[i - 1] + cur * segLen;
                rads[i] = Math.Max(0.002f, radius * RadiusScaleAt(lv, progress));
                run += segLen;
            }
            AddTube(bark, pts, rads, sides, Tile(lv.STile), Tile(lv.TTile), ref budget);

            float first = lv.First;
            float last = lv.Last;
            if (last < first) { float swap = first; first = last; last = swap; }
            if (last - first < 0.02f) { first = 0.15f; last = 0.95f; }
            int children = 0;
            if (lv.Frequency > 0f && tree.Size > 0.0001f)
            {
                children = (int)Math.Round((lv.Frequency / tree.Size) * length);
                if (children < 0) children = 0;
                if (children > 10) children = 10;
            }
            bool buds = level + 1 >= tree.Levels.Count;
            if (buds)
            {
                if (tree.LeafPos.Count < 3)
                {
                    int n = children > 0 ? children : 3;
                    if (n > 6) n = 6;
                    for (int i = 0; i < n && tips.Count < 400; i++)
                    {
                        float t = first + (last - first) * ((i + 0.5f) / n);
                        SampleSpine(pts, rads, t, out var p, out _, out _);
                        tips.Add(p);
                    }
                }
                return;
            }
            for (int i = 0; i < children && budget > 32; i++)
            {
                float along = i == 0
                    ? first + (last - first) * (0.85f + 0.1f * rng.Next())
                    : rng.Next() * (last - first) + first;
                float span = last - first;
                float profile = span > 1e-4f ? (along - first) / span : 0.5f;
                if (profile < 0f) profile = 0f;
                if (profile > 1f) profile = 1f;
                SampleSpine(pts, rads, along, out var pos, out var pdir, out var prad);
                Grow(tree, bark, tips, level + 1, profile, pos, pdir, prad, ref rng, ref budget);
            }
        }

        static float RadiusScaleAt(Level lv, float t)
        {
            if (string.IsNullOrEmpty(lv.RadiusScale))
                return Math.Max(0.05f, 1f - t * 0.75f);
            float s = Eval(lv.RadiusScale, t);
            if (s < 0.01f) s = 0.01f;
            return s;
        }

        static Vector3 ApplyGravity(Vector3 dir, Level lv, float progress, float parentPercent)
        {
            if (dir.LengthSquared() < 1e-8f) return Vector3.UnitY;
            dir = Vector3.Normalize(dir);
            if (string.IsNullOrEmpty(lv.Gravity)) return dir;
            float grav = Eval(lv.Gravity, parentPercent);
            float profile = string.IsNullOrEmpty(lv.AngleProfile) ? 0.5f : Eval(lv.AngleProfile, progress);
            float gAngle = AngleDeg(dir, -Vector3.UnitY);
            float facing = 1f - Math.Abs(90f - gAngle) / 90f;
            if (facing < 0f) facing = 0f;
            float deg = -((profile - 0.5f) * 2f) * grav * gAngle * facing;
            if (deg > 12f) deg = 12f;
            if (deg < -12f) deg = -12f;
            if (Math.Abs(deg) < 0.05f) return dir;
            Vector3 axis = Vector3.Cross(dir, -Vector3.UnitY);
            if (axis.LengthSquared() < 1e-8f) return dir;
            return RotateAround(dir, Vector3.Normalize(axis), deg);
        }

        static Vector3 Disturb(Vector3 dir, Level lv, ref Lcg rng)
        {
            if (string.IsNullOrEmpty(lv.Disturbance)) return dir;
            float amp = SplineAmp(lv.Disturbance);
            if (amp < 0.01f) return dir;
            float wobble = amp * (rng.Next() * 0.3f - 0.15f);
            if (wobble > 6f) wobble = 6f;
            if (wobble < -6f) wobble = -6f;
            if (Math.Abs(wobble) < 0.05f) return dir;
            return RotateAround(dir, Perp(dir), wobble);
        }

        static void AddTube(XmshData.SubMesh sm, Vector3[] pts, float[] rads, int sides, float sTile, float tTile, ref int budget)
        {
            int rings = pts.Length;
            int row = sides + 1;
            if (rings < 2 || budget < rings * row) return;
            uint start = (uint)(sm.Positions.Count / 3);
            Vector3 side = Perp(pts[1] - pts[0]);
            for (int s = 0; s < rings; s++)
            {
                Vector3 seg = s == 0 ? pts[1] - pts[0] : pts[s] - pts[s - 1];
                Vector3 dir = seg.LengthSquared() < 1e-8f ? Vector3.UnitY : Vector3.Normalize(seg);
                side -= dir * Vector3.Dot(side, dir);
                if (side.LengthSquared() < 1e-8f) side = Perp(dir);
                else side = Vector3.Normalize(side);
                Vector3 bin = Vector3.Cross(dir, side);
                float v = (rings == 1 ? 0f : s / (float)(rings - 1)) * tTile;
                for (int i = 0; i <= sides; i++)
                {
                    float u = i / (float)sides;
                    float ang = u * (MathF.PI * 2f);
                    Vector3 p = pts[s] + (side * MathF.Cos(ang) + bin * MathF.Sin(ang)) * rads[s];
                    AddVert(sm, p.X, p.Y, p.Z, u * sTile, v);
                }
            }
            for (int s = 0; s < rings - 1; s++)
            {
                for (int i = 0; i < sides; i++)
                {
                    uint a = start + (uint)(s * row + i);
                    uint b = a + (uint)row;
                    sm.Indices.Add(a); sm.Indices.Add(b); sm.Indices.Add(a + 1);
                    sm.Indices.Add(a + 1); sm.Indices.Add(b); sm.Indices.Add(b + 1);
                }
            }
            budget -= rings * row;
        }

        static void SampleSpine(Vector3[] pts, float[] rads, float t, out Vector3 pos, out Vector3 dir, out float rad)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            float f = t * (pts.Length - 1);
            int i = (int)f;
            if (i >= pts.Length - 1) i = pts.Length - 2;
            if (i < 0) i = 0;
            float u = f - i;
            pos = Vector3.Lerp(pts[i], pts[i + 1], u);
            dir = pts[i + 1] - pts[i];
            dir = dir.LengthSquared() < 1e-8f ? Vector3.UnitY : Vector3.Normalize(dir);
            rad = rads[i] + (rads[i + 1] - rads[i]) * u;
        }

        static Vector3 Tilt(Vector3 parentDir, float azimuthDeg, float startDeg)
        {
            Vector3 dir = parentDir.LengthSquared() < 1e-8f ? Vector3.UnitY : Vector3.Normalize(parentDir);
            Vector3 pitched = Math.Abs(startDeg) < 0.01f ? dir : RotateAround(dir, Perp(dir), startDeg);
            if (Math.Abs(azimuthDeg) < 0.01f) return pitched;
            return RotateAround(pitched, dir, azimuthDeg);
        }

        static Vector3 RotateAround(Vector3 v, Vector3 axis, float deg)
        {
            if (axis.LengthSquared() < 1e-8f) return v;
            axis = Vector3.Normalize(axis);
            float rad = deg * (MathF.PI / 180f);
            float c = MathF.Cos(rad);
            float s = MathF.Sin(rad);
            return v * c + Vector3.Cross(axis, v) * s + axis * Vector3.Dot(axis, v) * (1f - c);
        }

        static Vector3 Perp(Vector3 v)
        {
            Vector3 a = Math.Abs(v.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            Vector3 p = Vector3.Cross(v, a);
            if (p.LengthSquared() < 1e-8f) return Vector3.UnitX;
            return Vector3.Normalize(p);
        }

        static float AngleDeg(Vector3 a, Vector3 b)
        {
            float la = a.Length();
            float lb = b.Length();
            if (la < 1e-6f || lb < 1e-6f) return 0f;
            float d = Vector3.Dot(a, b) / (la * lb);
            if (d > 1f) d = 1f;
            if (d < -1f) d = -1f;
            return MathF.Acos(d) * (180f / MathF.PI);
        }

        static float Tile(float t) => (t < 0.05f || t > 20f) ? 1f : t;

        static float SplineAmp(string spline)
        {
            if (string.IsNullOrEmpty(spline)) return 0f;
            var parts = spline.Split(new[] { ' ', '\t', '\r', '\n', '{', '}' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return 0f;
            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float min)) return 0f;
            if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float max)) return 0f;
            return Math.Abs(max - min);
        }

        struct Lcg
        {
            uint _s;
            public Lcg(int seed)
            {
                _s = unchecked((uint)seed);
                if (_s == 0) _s = 1;
            }
            public float Next()
            {
                _s = _s * 1664525u + 1013904223u;
                return (_s >> 8) * (1f / 16777216f);
            }
        }

        static float[] MapOrFull(Tree tree, int index)
        {
            if (tree.LeafMaps.Count == 0) return new float[] { 0f, 1f, 1f, 1f, 1f, 0f, 0f, 0f };
            int i = index % tree.LeafMaps.Count;
            if (i < 0) i = 0;
            return tree.LeafMaps[i];
        }

        static void AddCard(XmshData.SubMesh sm, float x, float y, float z, float yaw, float w, float h, float[] uv)
        {
            AddQuad(sm, x, y, z, yaw, w, h, uv);
            AddQuad(sm, x, y, z, yaw + 1.5707963f, w, h, uv);
        }

        static void AddQuad(XmshData.SubMesh sm, float x, float y, float z, float yaw, float w, float h, float[] uv)
        {
            float c = (float)Math.Cos(yaw);
            float s = (float)Math.Sin(yaw);
            float hw = w * 0.5f;
            uint b = (uint)(sm.Positions.Count / 3);
            AddVert(sm, x - c * hw, y, z - s * hw, uv[0], uv[1]);
            AddVert(sm, x + c * hw, y, z + s * hw, uv[2], uv[3]);
            AddVert(sm, x + c * hw, y + h, z + s * hw, uv[4], uv[5]);
            AddVert(sm, x - c * hw, y + h, z - s * hw, uv[6], uv[7]);
            sm.Indices.Add(b); sm.Indices.Add(b + 1); sm.Indices.Add(b + 2);
            sm.Indices.Add(b); sm.Indices.Add(b + 2); sm.Indices.Add(b + 3);
        }

        static void AddVert(XmshData.SubMesh sm, float x, float y, float z, float u, float v)
        {
            sm.Positions.Add(x); sm.Positions.Add(y); sm.Positions.Add(z);
            sm.Uvws.Add(u); sm.Uvws.Add(v); sm.Uvws.Add(0);
        }

        static float Eval(string spline, float percent)
        {
            if (string.IsNullOrEmpty(spline)) return 0f;
            var parts = spline.Split(new[] { ' ', '\t', '\r', '\n', '{', '}' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 5 || !parts[0].StartsWith("Bezier", StringComparison.OrdinalIgnoreCase)) return 0f;
            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float min)) return 0f;
            if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float max)) return 0f;
            if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)) return min;
            if (count < 1) return min;
            int need = 5 + count * 5;
            if (parts.Length < need) return (min + max) * 0.5f;
            float y = 0f;
            bool hit = false;
            float prevX = 0f, prevY = 0f;
            for (int i = 0; i < count; i++)
            {
                int o = 5 + i * 5;
                if (!float.TryParse(parts[o], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
                if (!float.TryParse(parts[o + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float cy)) continue;
                if (!hit || percent <= x)
                {
                    if (!hit || i == 0) y = cy;
                    else
                    {
                        float span = x - prevX;
                        float t = span > 1e-5f ? (percent - prevX) / span : 0f;
                        if (t < 0f) t = 0f;
                        if (t > 1f) t = 1f;
                        y = prevY + (cy - prevY) * t;
                    }
                    hit = true;
                    if (percent <= x) break;
                }
                prevX = x; prevY = cy; y = cy;
            }
            return y * (max - min) + min;
        }

        static void ReadTail(R r, Tree tree)
        {
            while (r.Left >= 4)
            {
                int token = r.PeekI32();
                if (token == 8000) { r.I32(); SkipLighting(r); }
                else if (token == 9000) { r.I32(); SkipLod(r); }
                else if (token == 11000) { r.I32(); SkipNewWind(r); }
                else if (token == 10000) { r.I32(); ReadTexCoords(r, tree); }
                else return;
            }
        }

        static void SkipLighting(R r)
        {
            int token = r.I32();
            while (token != 8001)
            {
                if (token == 8002 || token == 8004 || token == 8007 || token == 8008) r.I32();
                else if (token == 8003 || token == 8005 || token == 8009)
                {
                    for (int i = 0; i < 13; i++) r.F32();
                }
                else if (token == 8006) r.F32();
                else throw new InvalidDataException("light " + token);
                token = r.I32();
            }
        }

        static void SkipLod(R r)
        {
            int token = r.I32();
            while (token != 9001)
            {
                if (token == 9002 || token == 9007 || token == 9011) r.I32();
                else if (token == 9003 || token == 9004 || token == 9008 || token == 9009 || token == 9010 || token == 9012 || token == 9013 || token == 9014) r.F32();
                else if (token != 9005 && token != 9006) throw new InvalidDataException("lod " + token);
                token = r.I32();
            }
        }

        static void SkipNewWind(R r)
        {
            int token = r.I32();
            while (token != 11001)
            {
                if (token == 11002) r.I32();
                else throw new InvalidDataException("wind " + token);
                token = r.I32();
            }
        }

        static void ReadTexCoords(R r, Tree tree)
        {
            int token = r.I32();
            while (token != 10001)
            {
                if (token == 10002 || token == 10003 || token == 10004)
                {
                    int n = r.I32();
                    if (n < 0 || n > 64) throw new InvalidDataException("tex maps");
                    for (int i = 0; i < n; i++)
                    {
                        var map = new float[8];
                        for (int j = 0; j < 8; j++) map[j] = r.F32();
                        if (token == 10002) tree.LeafMaps.Add(map);
                    }
                }
                else if (token == 10005)
                {
                    string name = LeafName(r.Str());
                    if (name.Length > 0) tree.Composite = name;
                }
                else if (token == 10006 || token == 10007) r.U8();
                else throw new InvalidDataException("tex " + token);
                token = r.I32();
            }
        }

        static string ScanComposite(byte[] data)
        {
            string ascii = System.Text.Encoding.ASCII.GetString(data);
            int hit = ascii.IndexOf("Composite_", StringComparison.OrdinalIgnoreCase);
            if (hit < 0) return "";
            int a = hit;
            while (a > 0 && IsNameChar(ascii[a - 1])) a--;
            int b = hit;
            while (b < ascii.Length && IsNameChar(ascii[b])) b++;
            if (b <= a) return "";
            return ascii.Substring(a, b - a);
        }

        static bool IsNameChar(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.';
        }

        sealed class R
        {
            readonly byte[] _d;
            int _p;
            public int Left { get { return _d.Length - _p; } }
            public R(byte[] d) { _d = d; }
            public int PeekI32() { return BitConverter.ToInt32(_d, _p); }
            public int I32() { int v = BitConverter.ToInt32(_d, _p); _p += 4; return v; }
            public float F32() { float v = BitConverter.ToSingle(_d, _p); _p += 4; return v; }
            public byte U8() { return _d[_p++]; }
            public string Str()
            {
                int n = I32();
                if (n < 0 || n > 1 << 20 || _p + n > _d.Length) throw new InvalidDataException("string");
                string s = System.Text.Encoding.ASCII.GetString(_d, _p, n);
                _p += n;
                return s;
            }
        }
    }
}
