using System;
using System.Collections.Generic;
using System.Text;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>Port of android g3.xcmsh.Xact. .xact = eCResourceAnimationActor_PS (gena v4 + FXA 1.1).</summary>
    public sealed class XactActor
    {
        public const int ESection_Node = 0;
        public const int ESection_Mesh = 3;
        public const int ESection_Skin = 4;
        public const int ESection_Material = 6;
        public const int ESection_TexMap = 7;
        public const uint FXA_MAGIC = 0x20415846; // "FXA "

        public sealed class Node
        {
            public string Name = "";
            public string ParentName = "";
            public int Parent = -1;
            public bool IsBone = true;
            public Matrix4x4 Transform = Matrix4x4.Identity;
            public Vector3 Position; public Quaternion Rotation = Quaternion.Identity;
            public Vector3 OrgPos; public Quaternion OrgRot = Quaternion.Identity; public Vector3 OrgScale = Vector3.One;
            public Quaternion OrgScaleOrient = Quaternion.Identity; public Vector3 OrgShear;
        }
        public sealed class SubMesh { public int MaterialId; public int UvSets; public int VertexStart; public int VertexCount; public int IndexStart; public int IndexCount; }
        public sealed class Mesh
        {
            public int Node; public int NumOrgVerts; public int NumUVerts; public int NumFaces; public int NumMaterials; public int NumChannels;
            public float[] OrgVerts = Array.Empty<float>(); public float[] Verts = Array.Empty<float>();
            public float[] VNormals = Array.Empty<float>(); public float[] TVerts = Array.Empty<float>(); public float[] TVerts1 = Array.Empty<float>();
            public int[] OrgVertex = Array.Empty<int>(); public int[] Faces = Array.Empty<int>(); public int[] VNFaces = Array.Empty<int>(); public int[] TVFaces = Array.Empty<int>();
            public readonly List<SubMesh> SubMeshes = new();
            public int[] SkinVertexIndices = Array.Empty<int>(); public int[] SkinBoneIndices = Array.Empty<int>(); public float[] SkinWeights = Array.Empty<float>();
            public int[] FirstWeightIndexPerVertex = Array.Empty<int>(); public int[] SkinBoneIds = Array.Empty<int>();
            public int SkinWeightCount;
        }
        public sealed class Material { public string Name = ""; public string DiffusePath = ""; public string NormalPath = ""; public string SpecularPath = ""; }
        public string Name = ""; public int Version; public int ResourceSize; public float Priority; public long NativeFileTime; public int NativeFileSize;
        public Vector3 BoundsMin, BoundsMax;
        public readonly List<Node> Nodes = new(); public readonly List<Mesh> Meshes = new(); public readonly List<Material> Materials = new();

        public int FindNode(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            for (int i = 0; i < Nodes.Count; i++) if (Nodes[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return i;
            int us = name.IndexOf('_');
            string suf = us > 0 ? name.Substring(us + 1) : name;
            if (suf == name) return -1;
            int best = -1;
            for (int i = 0; i < Nodes.Count; i++)
            {
                string nn = Nodes[i].Name; int us2 = nn.IndexOf('_'); string suf2 = us2 > 0 ? nn.Substring(us2 + 1) : nn;
                if (suf2.Equals(suf, StringComparison.OrdinalIgnoreCase)) { if (best < 0) best = i; else { best = -2; break; } }
            }
            return best >= 0 ? best : -1;
        }

        public static XactActor Read(byte[] data, string name)
        {
            if (data == null || data.Length == 0) throw new ArgumentException("empty file");
            var g = new GenomeReader(data);
            if (!g.IsGenomFile()) throw new ArgumentException("not a GENOMFLE resource");
            var a = new XactActor { Name = name };
            a.Version = g.ReadU16(); if (a.Version != 54) throw new ArgumentException("actor version " + a.Version);
            a.ResourceSize = g.ReadInt(); a.Priority = g.ReadFloat(); a.NativeFileTime = ReadI64(g); a.NativeFileSize = g.ReadInt();
            a.BoundsMin = ShiftVector(ReadV3(g)); a.BoundsMax = ShiftVector(ReadV3(g));
            int n = g.ReadInt(); for (int i = 0; i < n; i++) { g.ReadString(); g.ReadFloat(); ReadV3(g); ReadV3(g); }

            var nodes = new List<Node>(); var parentNames = new List<string>(); var meshes = new List<Mesh>();
            long uEndFxaOffset = -1; long uNextSection = -1;
            try { g.Seek(74); long oldEnd = (long)g.ReadU32() + 78; if (g.ReadU32() == FXA_MAGIC && oldEnd > 78 && oldEnd <= data.Length) { uEndFxaOffset = oldEnd; uNextSection = g.Pos + 2; } } catch { }
            if (uEndFxaOffset < 0)
            {
                for (int i = 0; i + 16 <= data.Length; i++)
                {
                    uint magic = BitConverter.ToUInt32(data, i);
                    if (magic != 0x616E6567) continue; // 'gena'
                    ushort ver = BitConverter.ToUInt16(data, i + 4); if (ver != 4) continue;
                    uint size = BitConverter.ToUInt32(data, i + 6);
                    int fxaPos = i + 10; if (fxaPos + 6 > data.Length) continue;
                    uint fxaMagic = BitConverter.ToUInt32(data, fxaPos); if (fxaMagic != FXA_MAGIC) continue;
                    long end = (long)fxaPos + size; if (end <= fxaPos || end > data.Length) continue;
                    uEndFxaOffset = end; uNextSection = fxaPos + 6; break;
                }
                if (uEndFxaOffset < 0) throw new ArgumentException("Invalid .xact file: no FXA chunk found.");
            }

            while (uNextSection < uEndFxaOffset)
            {
                int sectionStart = (int)uNextSection;
                g.Seek(sectionStart);
                long uSectionID = g.ReadU32();
                long uSectionRawSize = g.ReadU32();
                if (FxaSectionWalk.TryMeasurePayloadEnd(data, sectionStart, (uint)uSectionID, (uint)uSectionRawSize, out int measuredEnd))
                    uSectionRawSize = measuredEnd - (sectionStart + 12);
                long uSectionSize = uSectionRawSize + 12;
                uNextSection += uSectionSize;
                g.Skip(4);
                long dataStart = g.Pos; long dataEnd = dataStart + uSectionRawSize;

                if (uSectionID == ESection_Node)
                {
                    var node = new Node();
                    Vector3 pos = ReadV3(g); Quaternion rot = ReadQ4(g); Quaternion scaleOrient = ReadQ4(g); Vector3 scale = ReadV3(g); Vector3 shear = ReadV3(g);
                    node.Name = ReadS32(g);
                    string parentName = ReadS32(g);
                    node.ParentName = parentName;
                    node.IsBone = IsBoneName(node.Name);
                    node.OrgPos = pos; node.OrgRot = rot; node.OrgScale = scale; node.OrgScaleOrient = scaleOrient; node.OrgShear = shear;
                    node.Transform = Mat.BuildLocalMatrix(pos, rot, scale, scaleOrient, shear);
                    GenomeCoords.ShiftMatrix(ref node.Transform);
                    node.Position = new Vector3(node.Transform.M41, node.Transform.M42, node.Transform.M43);
                    node.Rotation = Mat.ToQuat(node.Transform);
                    nodes.Add(node); parentNames.Add(parentName);
                }
                else if (uSectionID == ESection_Mesh)
                {
                    meshes.Add(ReadMesh(g));
                }
                else if (uSectionID == ESection_Skin)
                {
                    int nodeIndex = g.ReadInt();
                    Mesh? mesh = null;
                    for (int i = meshes.Count - 1; i >= 0; i--) if (meshes[i].Node == nodeIndex) { mesh = meshes[i]; break; }
                    if (mesh == null) throw new ArgumentException("skin without mesh");
                    ReadSkinning(g, mesh, nodes, nodeIndex, uSectionRawSize);
                }
                else if (uSectionID == ESection_Material)
                {
                    g.Skip(68);
                    string matName = ReadS32(g);
                    a.Materials.Add(new Material { Name = matName });
                }
                else if (uSectionID == ESection_TexMap)
                {
                    int u8Type = g.ReadByte();
                    g.Skip(27);
                    string texPath = ReadS32(g);
                    if (a.Materials.Count > 0)
                    {
                        var mat = a.Materials[a.Materials.Count - 1];
                        // EMFX StandardMaterialLayer: 1 ambient, 2 diffuse, 3 specular, 5 bump.
                        // A type-1 path is only a color map when the file name is not a normal or specular.
                        if (u8Type == 2 || (u8Type == 1 && TextureRoles.IsColor(texPath)))
                        {
                            if (u8Type == 2 || string.IsNullOrEmpty(mat.DiffusePath)) mat.DiffusePath = texPath;
                        }
                        else if (u8Type == 5 || TextureRoles.IsNormal(texPath)) mat.NormalPath = texPath;
                        else if (u8Type == 3 || TextureRoles.IsSpecular(texPath)) mat.SpecularPath = texPath;
                    }
                }
                g.Seek((int)dataEnd);
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                if (string.IsNullOrEmpty(node.ParentName)) continue;
                int p = -1;
                for (int j = 0; j < nodes.Count; j++) if (nodes[j].Name.Equals(node.ParentName, StringComparison.OrdinalIgnoreCase)) { p = j; break; }
                node.Parent = p;
            }
            a.Nodes.AddRange(nodes);
            a.Meshes.AddRange(meshes);
            return a;
        }

        private static bool IsBoneName(string name)
        {
            string low = (name ?? "").ToLowerInvariant();
            string left4 = low.Length >= 4 ? low.Substring(0, 4) : low;
            return left4 != "slot" && !low.Contains("dummy") && !low.Contains("particle");
        }

        private static Mesh ReadMesh(GenomeReader g)
        {
            var m = new Mesh();
            m.Node = g.ReadInt(); m.NumOrgVerts = g.ReadInt(); m.NumUVerts = g.ReadInt(); m.NumFaces = g.ReadInt() / 3; m.NumMaterials = g.ReadInt(); m.NumChannels = g.ReadInt(); g.ReadU32();
            m.OrgVerts = new float[m.NumOrgVerts * 3];
            m.Verts = new float[m.NumUVerts * 3];
            m.VNormals = new float[m.NumUVerts * 3];
            if (m.NumChannels > 0) m.TVerts = new float[m.NumUVerts * 2];
            if (m.NumChannels > 1) m.TVerts1 = new float[m.NumUVerts * 2];
            m.OrgVertex = new int[m.NumUVerts];
            m.Faces = new int[Math.Max(0, m.NumFaces) * 3];
            m.VNFaces = new int[Math.Max(0, m.NumFaces) * 3];
            m.TVFaces = new int[Math.Max(0, m.NumFaces) * 3];
            int totalPassed = 0, vb = 0, fb = 0, splitBase = 0;
            for (int s = 0; s < m.NumMaterials; s++)
            {
                var sm = new SubMesh();
                sm.MaterialId = g.ReadByte(); g.ReadByte(); g.ReadByte(); g.ReadByte();
                sm.IndexCount = g.ReadInt(); sm.VertexCount = g.ReadInt(); sm.VertexStart = vb; sm.IndexStart = fb;
                int partFaceCount = sm.IndexCount / 3;
                for (int v = 0; v < sm.VertexCount; v++)
                {
                    int org = g.ReadInt();
                    float x = g.ReadFloat(), y = g.ReadFloat(), z = g.ReadFloat();
                    int oi = org * 3;
                    if (oi + 2 < m.OrgVerts.Length) { m.OrgVerts[oi] = x; m.OrgVerts[oi + 1] = y; m.OrgVerts[oi + 2] = z; }
                    int i = splitBase + v;
                    m.Verts[i * 3] = x; m.Verts[i * 3 + 1] = y; m.Verts[i * 3 + 2] = z;
                    float nx = g.ReadFloat(), ny = g.ReadFloat(), nz = g.ReadFloat();
                    m.VNormals[i * 3] = nx; m.VNormals[i * 3 + 1] = ny; m.VNormals[i * 3 + 2] = nz;
                    for (int ch = 0; ch < m.NumChannels; ch++)
                    {
                        float uu = g.ReadFloat(), vv = g.ReadFloat();
                        if (ch == 0) { m.TVerts[i * 2] = uu; m.TVerts[i * 2 + 1] = vv; }
                        else if (ch == 1 && m.TVerts1.Length >= (i + 1) * 2) { m.TVerts1[i * 2] = uu; m.TVerts1[i * 2 + 1] = vv; }
                    }
                    m.OrgVertex[i] = org;
                }
                int[] face = new int[sm.IndexCount];
                for (int k = 0; k < sm.IndexCount; k++) face[k] = g.ReadInt();
                for (int k = 0; k < partFaceCount; k++)
                {
                    int a0 = face[k * 3], b0 = face[k * 3 + 1], c0 = face[k * 3 + 2];
                    int orgA = m.OrgVertex[splitBase + a0]; int orgB = m.OrgVertex[splitBase + b0]; int orgC = m.OrgVertex[splitBase + c0];
                    int fbi = fb + k * 3;
                    m.Faces[fbi] = orgC; m.Faces[fbi + 1] = orgB; m.Faces[fbi + 2] = orgA;
                    m.VNFaces[fbi] = splitBase + c0; m.VNFaces[fbi + 1] = splitBase + b0; m.VNFaces[fbi + 2] = splitBase + a0;
                    m.TVFaces[fbi] = splitBase + c0; m.TVFaces[fbi + 1] = splitBase + b0; m.TVFaces[fbi + 2] = splitBase + a0;
                }
                vb += sm.VertexCount; fb += sm.IndexCount; totalPassed += sm.VertexCount; splitBase += sm.VertexCount; m.SubMeshes.Add(sm);
            }
            for (int i = 0; i + 2 < m.OrgVerts.Length; i += 3) { float t = m.OrgVerts[i + 1]; m.OrgVerts[i + 1] = m.OrgVerts[i + 2]; m.OrgVerts[i + 2] = t; }
            for (int i = 0; i + 2 < m.Verts.Length; i += 3) { float t = m.Verts[i + 1]; m.Verts[i + 1] = m.Verts[i + 2]; m.Verts[i + 2] = t; }
            for (int i = 0; i + 2 < m.VNormals.Length; i += 3) { float t = m.VNormals[i + 1]; m.VNormals[i + 1] = m.VNormals[i + 2]; m.VNormals[i + 2] = t; }
            // V is flipped once, above, while the channel is read. A second flip put the unwrap back upside down.
            for (int i = 0; i + 2 < m.TVFaces.Length; i += 3) { int t = m.TVFaces[i]; m.TVFaces[i] = m.TVFaces[i + 2]; m.TVFaces[i + 2] = t; }
            for (int i = 0; i + 2 < m.Faces.Length; i += 3) { int t = m.Faces[i]; m.Faces[i] = m.Faces[i + 2]; m.Faces[i + 2] = t; }
            for (int i = 0; i + 2 < m.VNFaces.Length; i += 3) { int t = m.VNFaces[i]; m.VNFaces[i] = m.VNFaces[i + 2]; m.VNFaces[i + 2] = t; }
            return m;
        }

        private static void ReadSkinning(GenomeReader g, Mesh m, List<Node> nodes, int nodeIndex, long uSectionRawSize)
        {
            int uVertCount = m.NumOrgVerts;
            long uWeightCountI = (uSectionRawSize + 12 - 12 - 4 - uVertCount) / 8;
            int uWeightCount = (int)uWeightCountI;
            int[] firstWeightIndexPerVertex = new int[uVertCount];
            int[] vertexIndices = new int[Math.Max(1, uWeightCount)];
            int[] boneIndices = new int[Math.Max(1, uWeightCount)];
            float[] weights = new float[Math.Max(1, uWeightCount)];
            int w = 0;
            for (int u = 0; u < uVertCount; u++)
            {
                firstWeightIndexPerVertex[u] = w;
                int k = g.ReadByte();
                for (int v = 0; v < k; v++)
                {
                    int bone = g.ReadU16(); g.Skip(2); int wi = w++; if (wi >= vertexIndices.Length) { Array.Resize(ref vertexIndices, wi + 64); Array.Resize(ref boneIndices, wi + 64); Array.Resize(ref weights, wi + 64); }
                    vertexIndices[wi] = u; boneIndices[wi] = bone; weights[wi] = g.ReadFloat();
                }
            }
            int[] used = new int[nodes.Count];
            for (int i = 0; i < w; i++) { int b = boneIndices[i]; if (b < 0 || b >= nodes.Count) throw new ArgumentException("Skinning includes bone not present in base .xact file: " + b); used[b] = 1; }
            int boneCount = 0; int[] newBoneIndices = new int[nodes.Count]; for (int i = 0; i < newBoneIndices.Length; i++) newBoneIndices[i] = nodes.Count;
            for (int u = 0; u < nodes.Count; u++) if (used[u] != 0) newBoneIndices[u] = boneCount++;
            int[] boneIds = new int[boneCount];
            for (int u = 0; u < nodes.Count; u++) if (newBoneIndices[u] != nodes.Count) boneIds[newBoneIndices[u]] = u;
            for (int u = w; u-- > 0;) boneIndices[u] = newBoneIndices[boneIndices[u]];
            Array.Resize(ref vertexIndices, w); Array.Resize(ref boneIndices, w); Array.Resize(ref weights, w);
            m.SkinVertexIndices = vertexIndices; m.SkinBoneIndices = boneIndices; m.SkinWeights = weights; m.FirstWeightIndexPerVertex = firstWeightIndexPerVertex; m.SkinBoneIds = boneIds; m.SkinWeightCount = w;
        }

        static long ReadI64(GenomeReader g) { uint lo = (uint)g.ReadU32(); uint hi = (uint)g.ReadU32(); return (long)(((ulong)hi << 32) | lo); }
        static Vector3 ReadV3(GenomeReader g) => new Vector3(g.ReadFloat(), g.ReadFloat(), g.ReadFloat());
        static Quaternion ReadQ4(GenomeReader g) => new Quaternion(g.ReadFloat(), g.ReadFloat(), g.ReadFloat(), g.ReadFloat());
        static string ReadS32(GenomeReader g) { int len = g.ReadInt(); if (len < 0 || len > 4096) throw new ArgumentException("string length"); byte[] b = new byte[len]; for (int i = 0; i < len; i++) b[i] = (byte)g.ReadByte(); return Encoding.Latin1.GetString(b); }
        static Vector3 ShiftVector(Vector3 v) => new Vector3(v.X, v.Z, v.Y);

        public static class Mat
        {
            public static Matrix4x4 Identity => Matrix4x4.Identity;
            public static void ShiftMatrixCoords(ref Matrix4x4 m) => GenomeCoords.ShiftMatrix(ref m);
            public static Matrix4x4 BuildLocalMatrix(Vector3 pos, Quaternion rot, Vector3 scale, Quaternion scaleOrient, Vector3 shear)
            {
                var S = Matrix4x4.CreateScale(scale);
                var R = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(rot));
                var T = Matrix4x4.CreateTranslation(pos);
                bool hasSO = Math.Abs(scaleOrient.X) > 1e-6f || Math.Abs(scaleOrient.Y) > 1e-6f || Math.Abs(scaleOrient.Z) > 1e-6f || Math.Abs(scaleOrient.W - 1) > 1e-4f;
                bool hasShear = Math.Abs(shear.X) > 1e-6f || Math.Abs(shear.Y) > 1e-6f || Math.Abs(shear.Z) > 1e-6f;
                var Sh = Matrix4x4.Identity;
                if (hasShear) { Sh.M12 = shear.X; Sh.M13 = shear.Y; Sh.M23 = shear.Z; }
                if (hasSO)
                {
                    var SO = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(scaleOrient));
                    Matrix4x4.Invert(SO, out var invSO);
                    return SO * S * Sh * invSO * R * T;
                }
                return S * Sh * R * T;
            }
            public static Quaternion ToQuat(Matrix4x4 m)
            {
                float tr = m.M11 + m.M22 + m.M33; float w,x,y,z;
                if (tr > 0) { float s = MathF.Sqrt(tr + 1.0f) * 2f; w = 0.25f * s; x = (m.M23 - m.M32) / s; y = (m.M31 - m.M13) / s; z = (m.M12 - m.M21) / s; }
                else if (m.M11 > m.M22 && m.M11 > m.M33) { float s = MathF.Sqrt(1.0f + m.M11 - m.M22 - m.M33) * 2f; w = (m.M23 - m.M32) / s; x = 0.25f * s; y = (m.M12 + m.M21) / s; z = (m.M31 + m.M13) / s; }
                else if (m.M22 > m.M33) { float s = MathF.Sqrt(1.0f + m.M22 - m.M11 - m.M33) * 2f; w = (m.M31 - m.M13) / s; x = (m.M12 + m.M21) / s; y = 0.25f * s; z = (m.M23 + m.M32) / s; }
                else { float s = MathF.Sqrt(1.0f + m.M33 - m.M11 - m.M22) * 2f; w = (m.M12 - m.M21) / s; x = (m.M31 + m.M13) / s; y = (m.M23 + m.M32) / s; z = 0.25f * s; }
                var q = new Quaternion(x, y, z, w); float l = q.Length(); return l > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity;
            }
        }
    }
}
