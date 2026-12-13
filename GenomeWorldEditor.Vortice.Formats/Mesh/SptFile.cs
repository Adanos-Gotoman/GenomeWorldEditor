using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// SpeedTree RT 1.6 token reader (__IdvSpt_02_). Gothic .spt files store the
    /// generator, not a mesh. This builds a Y-up preview: trunk from the level-0
    /// length and radius splines, plus a few leaf cards. The full branch Compute
    /// is not ported.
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
            public string Bark = "";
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
            return tree;
        }

        static void ReadTree(R r, Tree tree)
        {
            int token = r.I32();
            while (token != EndTreeInfo)
            {
                if (token == 2000) tree.Bark = LeafName(r.Str());
                else if (token == 2005) r.I32();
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
                    else if (token == BranchDisturbance || token == 6001 || token == 6002 || token == 6003 || token == 6017)
                        r.Str();
                    else if (token == 6013 || token == 6014) r.F32();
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
                    if (lod == 0 && has && tree.LeafPos.Count < 48 * 3)
                    {
                        tree.LeafPos.Add(px);
                        tree.LeafPos.Add(pz);
                        tree.LeafPos.Add(py);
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
            Level trunk = tree.Levels.Count > 0 ? tree.Levels[0] : new Level();
            float length = Eval(trunk.Length, 0f);
            if (length < 0.05f) length = 0.8f;
            float height = length * tree.Size;
            if (height < 0.2f) height = tree.Size;
            float radius = Eval(trunk.Radius, 0f) * tree.Size;
            if (radius < 0.01f) radius = height * 0.04f;
            float tipScale = Eval(trunk.RadiusScale, 1f);
            float baseScale = Eval(trunk.RadiusScale, 0f);
            if (baseScale < 0.05f) baseScale = 1f;
            if (tipScale < 0.02f) tipScale = 0.25f;
            float baseR = Math.Max(0.01f, radius * baseScale);
            float tipR = Math.Max(0.005f, radius * tipScale);
            int sides = trunk.Cross < 5 ? 8 : (trunk.Cross > 10 ? 10 : trunk.Cross);
            int stacks = trunk.Segments < 2 ? 4 : (trunk.Segments > 8 ? 8 : trunk.Segments);

            var bark = new XmshData.SubMesh();
            bark.MaterialName = tree.Bark.Length > 0 ? tree.Bark : "bark";
            bark.DiffuseTexture = tree.Bark;
            AddCylinder(bark, height, baseR, tipR, sides, stacks);
            mesh.SubMeshes.Add(bark);

            if (tree.Levels.Count > 1)
            {
                Level child = tree.Levels[1];
                float childLen = Eval(child.Length, 0.5f) * tree.Size;
                float childR = Eval(child.Radius, 0.5f) * tree.Size * 0.35f;
                int n = (int)Math.Round(child.Frequency);
                if (n < 3) n = 3;
                if (n > 8) n = 8;
                if (childLen > height * 0.05f && childLen < height * 3f)
                {
                    float along = (child.First + child.Last) * 0.5f;
                    if (along < 0.15f || along > 0.95f) along = 0.62f;
                    float ang = Eval(child.StartAngle, 0.5f);
                    if (ang < 5f || ang > 120f) ang = 42f;
                    float pitch = ang * (float)(Math.PI / 180.0);
                    for (int i = 0; i < n; i++)
                    {
                        float yaw = (float)(i * Math.PI * 2.0 / n);
                        AddBranch(bark, height * along, baseR * 0.4f, childLen, Math.Max(0.01f, childR), yaw, pitch);
                    }
                }
            }

            LeafTex leaf = tree.Leaves.Count > 0 ? tree.Leaves[0] : null;
            float cardW;
            float cardH;
            if (leaf != null && leaf.W > 0.0001f)
            {
                cardW = leaf.W * tree.Size;
                cardH = (leaf.H > 0.0001f ? leaf.H : leaf.W) * tree.Size;
            }
            else if (leaf != null && leaf.UsedW > 0.05f)
            {
                cardW = leaf.UsedW;
                cardH = leaf.UsedH > 0.05f ? leaf.UsedH : leaf.UsedW;
            }
            else
            {
                cardW = height * 0.12f;
                cardH = cardW;
            }
            float cap = height * 0.35f;
            if (cap < 0.3f) cap = 0.3f;
            if (cardW > cap) cardW = cap;
            if (cardH > cap) cardH = cap;
            if (cardW < 0.05f) cardW = height * 0.12f;
            if (cardH < 0.05f) cardH = cardW;
            var cards = new XmshData.SubMesh();
            string leafName = leaf != null && leaf.File.Length > 0 ? leaf.File : "leaf";
            cards.MaterialName = leafName.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0 ? leafName : ("leaf_" + leafName);
            cards.DiffuseTexture = leaf != null ? leaf.File : "";
            if (tree.LeafPos.Count >= 3)
            {
                int n = tree.LeafPos.Count / 3;
                if (n > 24) n = 24;
                for (int i = 0; i < n; i++)
                {
                    float x = tree.LeafPos[i * 3];
                    float y = tree.LeafPos[i * 3 + 1];
                    float z = tree.LeafPos[i * 3 + 2];
                    AddCard(cards, x, y, z, i * 0.9f, cardW, cardH);
                }
            }
            else
            {
                int n = 10;
                for (int i = 0; i < n; i++)
                {
                    float yaw = (float)(i * Math.PI * 2.0 / n);
                    float y = height * (0.55f + 0.38f * ((i % 3) / 2f));
                    float ring = height * 0.22f;
                    AddCard(cards, (float)Math.Cos(yaw) * ring, y, (float)Math.Sin(yaw) * ring, yaw, cardW, cardH);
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

        static void AddBranch(XmshData.SubMesh sm, float y0, float x0, float length, float radius, float yaw, float pitch)
        {
            float dx = (float)(Math.Cos(yaw) * Math.Sin(pitch));
            float dy = (float)Math.Cos(pitch);
            float dz = (float)(Math.Sin(yaw) * Math.Sin(pitch));
            int sides = 5;
            uint start = (uint)(sm.Positions.Count / 3);
            for (int s = 0; s <= 1; s++)
            {
                float rad = s == 0 ? radius : radius * 0.35f;
                float ox = dx * length * s;
                float oy = y0 + dy * length * s;
                float oz = dz * length * s;
                for (int i = 0; i <= sides; i++)
                {
                    float u = i / (float)sides;
                    float ang = (float)(u * Math.PI * 2.0);
                    float rx = (float)Math.Cos(ang) * rad;
                    float rz = (float)Math.Sin(ang) * rad;
                    AddVert(sm, x0 * dx + ox + rx, oy, x0 * dz + oz + rz, u, s);
                }
            }
            int row = sides + 1;
            for (int i = 0; i < sides; i++)
            {
                uint a = start + (uint)i;
                uint b = a + (uint)row;
                sm.Indices.Add(a); sm.Indices.Add(b); sm.Indices.Add(a + 1);
                sm.Indices.Add(a + 1); sm.Indices.Add(b); sm.Indices.Add(b + 1);
            }
        }

        static void AddCard(XmshData.SubMesh sm, float x, float y, float z, float yaw, float w, float h)
        {
            AddQuad(sm, x, y, z, yaw, w, h);
            AddQuad(sm, x, y, z, yaw + 1.5707963f, w, h);
        }

        static void AddQuad(XmshData.SubMesh sm, float x, float y, float z, float yaw, float w, float h)
        {
            float c = (float)Math.Cos(yaw);
            float s = (float)Math.Sin(yaw);
            float hw = w * 0.5f;
            uint b = (uint)(sm.Positions.Count / 3);
            AddVert(sm, x - c * hw, y, z - s * hw, 0, 1);
            AddVert(sm, x + c * hw, y, z + s * hw, 1, 1);
            AddVert(sm, x + c * hw, y + h, z + s * hw, 1, 0);
            AddVert(sm, x - c * hw, y + h, z - s * hw, 0, 0);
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
