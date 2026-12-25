using GenomeWorldEditor.Dx11.Formats;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>Minimal G3 .xact (eCResourceAnimationActor_PS / FXA) mesh parser for geometry import.</summary>
    public static class XactParser
    {
        private const uint FXA_MAGIC = 0x20415846; // "FXA "

        public static XmshData Parse(string path) => Parse(File.ReadAllBytes(path), path);
        public static XmshData Parse(byte[] data, string sourceName = "")
        {
            if (data == null || data.Length == 0) throw new ArgumentException("empty xact");
            if (!IsGenomFile(data)) throw new ArgumentException("not a GENOMFLE resource");
            var r = new R(data);

            long fxaEnd = -1; long next = -1;
            try
            {
                r.Seek(74);
                long oldEnd = r.ReadU32() + 78;
                if (r.ReadU32() == FXA_MAGIC && oldEnd > 78 && oldEnd <= data.Length) { fxaEnd = oldEnd; next = r.Pos + 2; }
            }
            catch { }

            if (fxaEnd < 0)
            {
                for (int i = 0; i + 16 <= data.Length; i++)
                {
                    uint magic = BitConverter.ToUInt32(data, i);
                    if (magic != 0x616E6567) continue; // 'gena'
                    ushort ver = BitConverter.ToUInt16(data, i + 4);
                    if (ver != 4) continue;
                    uint size = BitConverter.ToUInt32(data, i + 6);
                    int fxaPos = i + 10;
                    if (fxaPos + 6 > data.Length) continue;
                    uint fxaMagic = BitConverter.ToUInt32(data, fxaPos);
                    if (fxaMagic != FXA_MAGIC) continue;
                    long end = (long)fxaPos + size;
                    if (end <= fxaPos || end > data.Length) continue;
                    fxaEnd = end; next = fxaPos + 6; // after FXA+2 bytes version
                }
            }
            if (fxaEnd < 0) throw new ArgumentException("Invalid .xact file: no FXA chunk found.");

            var result = new XmshData();
            var materials = new List<MatRef>();

            while (next < fxaEnd && next + 12 <= data.Length)
            {
                int sectionStart = (int)next;
                r.Seek(sectionStart);
                uint secId = r.ReadU32();
                uint rawSize = r.ReadU32();
                if (FxaSectionWalk.TryMeasurePayloadEnd(data, sectionStart, secId, rawSize, out int measuredEnd))
                    rawSize = (uint)(measuredEnd - (sectionStart + 12));
                uint secSize = rawSize + 12;
                next += secSize;
                r.ReadU32(); // skip
                long dataStart = r.Pos;
                long dataEnd = dataStart + rawSize;
                if (dataEnd > data.Length) break;

                if (secId == 3) // Mesh
                {
                    ReadMesh(r, result, materials);
                }
                else if (secId == 6) // Material
                {
                    string matName = "";
                    try
                    {
                        r.Skip(68);
                        matName = CleanName(r.ReadS32());
                        if (string.IsNullOrWhiteSpace(matName) || matName.Length < 3 || !IsPlausibleName(matName))
                            matName = FindPlausibleNameInRange(data, (int)dataStart, (int)dataEnd) ?? matName;
                    }
                    catch
                    {
                        matName = FindPlausibleNameInRange(data, (int)dataStart, (int)dataEnd) ?? "";
                    }
                    materials.Add(new MatRef { Name = CleanName(matName) });
                }
                else if (secId == 7 && materials.Count > 0) // Texture map, belongs to the material just read
                {
                    try
                    {
                        int layerType = r.ReadByte();
                        r.Skip(27);
                        string tex = CleanName(r.ReadS32());
                        var mat = materials[materials.Count - 1];
                        // EMFX: 2 diffuse, 1 ambient. Ambient is the color map only when the file is not a normal.
                        if (layerType == 2 || (layerType == 1 && TextureRoles.IsColor(tex)))
                        {
                            if (layerType == 2 || string.IsNullOrEmpty(mat.Diffuse)) mat.Diffuse = tex;
                        }
                    }
                    catch { }
                }
                r.Seek((int)dataEnd);
            }

            for (int i = 0; i < result.SubMeshes.Count; i++)
            {
                var sm = result.SubMeshes[i];
                int id = sm.MaterialId;
                if (id < 0 || id >= materials.Count) continue;
                sm.MaterialName = materials[id].Name;
                sm.DiffuseTexture = materials[id].Diffuse;
            }

            return result;
        }

        private sealed class MatRef
        {
            public string Name = "";
            public string Diffuse = "";
        }

        private static void ReadMesh(R r, XmshData result, List<MatRef> materials)
        {
            int node = r.ReadI32();
            int numOrgVerts = r.ReadI32();
            int numUVerts = r.ReadI32();
            int numFaces = r.ReadI32() / 3;
            int numMaterials = r.ReadI32();
            int numChannels = r.ReadI32();
            r.ReadU32();

            var splitVerts = new float[numUVerts * 3];
            var splitUV = numChannels > 0 ? new float[numUVerts * 2] : null;

            int splitBase = 0;
            for (int s = 0; s < numMaterials; s++)
            {
                var sm = new XmshData.SubMesh();
                int materialId = r.ReadByte() & 0xFF;
                r.ReadByte(); r.ReadByte(); r.ReadByte();
                sm.MaterialId = materialId;
                if (materialId >= 0 && materialId < materials.Count)
                {
                    sm.MaterialName = materials[materialId].Name;
                    sm.DiffuseTexture = materials[materialId].Diffuse;
                }
                int indexCount = r.ReadI32();
                int vertexCount = r.ReadI32();
                for (int v = 0; v < vertexCount; v++)
                {
                    int org = r.ReadI32();
                    float x = r.ReadF32(); float y = r.ReadF32(); float z = r.ReadF32();
                    int i = splitBase + v;
                    if ((i * 3 + 2) < splitVerts.Length)
                    {
                        splitVerts[i * 3] = x; splitVerts[i * 3 + 1] = y; splitVerts[i * 3 + 2] = z;
                    }
                    float nx = r.ReadF32(); float ny = r.ReadF32(); float nz = r.ReadF32(); // normals (discard)
                    // Every channel is in the stream. Reading only the first one shifts the
                    // rest of the vertex (torso unwraps on actors with a second UV set).
                    // Channel 0 is stored as authored. Negating V here flips every actor the
                    // world/lrentdat path draws; Import Actor (XactActor) flips on its own.
                    for (int ch = 0; ch < numChannels; ch++)
                    {
                        float uu = r.ReadF32(); float vv = r.ReadF32();
                        if (ch == 0 && splitUV != null && (i * 2 + 1) < splitUV.Length)
                        {
                            splitUV[i * 2] = uu;
                            splitUV[i * 2 + 1] = vv;
                        }
                    }
                }
                int[] face = new int[indexCount];
                for (int k = 0; k < indexCount; k++) face[k] = r.ReadI32();
                for (int v = 0; v < vertexCount; v++)
                {
                    int i = splitBase + v;
                    if ((i * 3 + 2) < splitVerts.Length)
                    {
                        sm.Positions.Add(splitVerts[i * 3]); sm.Positions.Add(splitVerts[i * 3 + 1]); sm.Positions.Add(splitVerts[i * 3 + 2]);
                    }
                    else { sm.Positions.Add(0); sm.Positions.Add(0); sm.Positions.Add(0); }
                    if (splitUV != null && (i * 2 + 1) < splitUV.Length) { sm.Uvws.Add(splitUV[i * 2]); sm.Uvws.Add(splitUV[i * 2 + 1]); sm.Uvws.Add(0); }
                    else { sm.Uvws.Add(0); sm.Uvws.Add(0); sm.Uvws.Add(0); }
                }
                for (int k = 0; k < indexCount; k++)
                {
                    uint idx = (uint)face[k];
                    if (idx < (uint)vertexCount) sm.Indices.Add(idx);
                }
                if (sm.Indices.Count > 0 && sm.Positions.Count > 0)
                    result.SubMeshes.Add(sm);
                splitBase += vertexCount;
            }
        }

        private static bool IsPlausibleName(string s)
        {
            if (string.IsNullOrWhiteSpace(s) || s.Length < 2) return false;
            int letters = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsLetterOrDigit(c) || c=='_' || c=='-' || c=='.' || c==' ' ) { if (char.IsLetter(c)) letters++; }
                else return false;
            }
            return letters >= 2;
        }

        private static string? FindPlausibleNameInRange(byte[] data, int start, int end)
        {
            // scan for u16-length prefixed latin1 strings
            string? best = null;
            for (int i = start; i + 3 < end && i + 3 < data.Length; i++)
            {
                int len = BitConverter.ToUInt16(data, i);
                if (len < 3 || len > 120) continue;
                if (i + 2 + len > end || i + 2 + len > data.Length) continue;
                bool ok = true; int letters = 0;
                for (int k=0;k<len;k++) { byte c = data[i+2+k]; if (c==0) { ok=false; break; } if ((c>='a'&&c<='z')||(c>='A'&&c<='Z')) letters++; else if ((c>='0'&&c<='9')||c=='_'||c=='-'||c=='.'||c==' ') {} else { ok=false; break; } }
                if (!ok || letters < 3) continue;
                string s = Encoding.Latin1.GetString(data, i+2, len);
                // prefer names that look like material names
                if (best == null || s.Length > best.Length) best = s;
            }
            return best;
        }

        private static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            int start = 0; while (start < s.Length && (char.IsControl(s[start]) || s[start] == '\0' || s[start] == ' ')) start++;
            int end = s.Length - 1; while (end >= start && (char.IsControl(s[end]) || s[end] == '\0' || s[end] == ' ' || s[end] == '|')) end--;
            return end >= start ? s.Substring(start, end - start + 1) : string.Empty;
        }

        private static bool IsGenomFile(byte[] data)
        {
            if (data.Length < 8) return false;
            return data[0] == (byte)'G' && data[1] == (byte)'E' && data[2] == (byte)'N' && data[3] == (byte)'O' && data[4] == (byte)'M' && data[5] == (byte)'F' && data[6] == (byte)'L' && data[7] == (byte)'E';
        }

        private sealed class R : BinCursor
        {
            public R(byte[] d) : base(d) { }
            public byte ReadByte() => (byte)U8();
            public ushort ReadU16() => (ushort)U16();
            public short ReadI16() => (short)I16();
            public uint ReadU32() => U32();
            public int ReadI32() => I32();
            public long ReadI64() => I64();
            public float ReadF32() => F32();
            public void ReadV3() { Pos += 12; }
            public string ReadS32()
            {
                // FXA strings are int32-prefixed. A uint16 length eats the high zeros as the first characters and drops the last two.
                int len = ReadI32();
                if (len < 0 || len > 4096) return "";
                return Latin1(len);
            }
            public string ReadString() => ReadS32();
        }
    }
}
