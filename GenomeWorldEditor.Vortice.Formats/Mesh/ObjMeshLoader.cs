using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>Minimal OBJ loader (positions/normals/uvs, triangulated or fan). Used for SpeedTree OBJ exports.</summary>
    public static class ObjMeshLoader
    {
        public static XmshData Parse(string path)
        {
            using (var sr = new StreamReader(path))
                return Parse(sr, Path.GetFileName(path) ?? path);
        }

        public static XmshData Parse(TextReader reader, string name)
        {
            var positions = new List<float[]>();
            var normals = new List<float[]>();
            var uvs = new List<float[]>();

            var sub = new XmshData.SubMesh { MaterialName = name };
            var subs = new List<XmshData.SubMesh>();
            XmshData.SubMesh cur = sub;
            subs.Add(cur);

            // vertex dedup by (v,vt,vn)
            var vmap = new Dictionary<string, uint>(StringComparer.Ordinal);

            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line.StartsWith("v ", StringComparison.Ordinal)) { var p = Floats(line, 3); positions.Add(p); }
                else if (line.StartsWith("vn ", StringComparison.Ordinal)) { var p = Floats(line, 3); normals.Add(p); }
                else if (line.StartsWith("vt ", StringComparison.Ordinal)) { var p = Floats(line, 2); uvs.Add(p); }
                else if (line.StartsWith("o ", StringComparison.Ordinal) || line.StartsWith("g ", StringComparison.Ordinal))
                {
                    // start new submesh if current has data
                    if (cur.Positions.Count > 0 && cur.Indices.Count > 0)
                    {
                        cur = new XmshData.SubMesh { MaterialName = line.Substring(2).Trim() };
                        subs.Add(cur);
                        vmap.Clear();
                    }
                    else
                    {
                        cur.MaterialName = line.Substring(2).Trim();
                    }
                }
                else if (line.StartsWith("usemtl ", StringComparison.Ordinal))
                {
                    string mat = line.Substring(7).Trim();
                    if (cur.Positions.Count > 0 && cur.Indices.Count > 0)
                    {
                        cur = new XmshData.SubMesh { MaterialName = mat };
                        subs.Add(cur);
                        vmap.Clear();
                    }
                    else cur.MaterialName = mat;
                }
                else if (line.StartsWith("f ", StringComparison.Ordinal))
                {
                    var parts = line.Substring(2).Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 3) continue;
                    // fan triangulation
                    uint i0 = Resolve(parts[0], positions, normals, uvs, cur, vmap);
                    for (int k = 2; k < parts.Length; k++)
                    {
                        uint i1 = Resolve(parts[k - 1], positions, normals, uvs, cur, vmap);
                        uint i2 = Resolve(parts[k], positions, normals, uvs, cur, vmap);
                        cur.Indices.Add(i0); cur.Indices.Add(i1); cur.Indices.Add(i2);
                    }
                }
            }

            var mesh = new XmshData();
            foreach (var sm in subs)
                if (sm.Positions.Count > 0 && sm.Indices.Count > 0) mesh.SubMeshes.Add(sm);
            return mesh;
        }

        private static uint Resolve(string tok, List<float[]> pos, List<float[]> nrm, List<float[]> uv, XmshData.SubMesh cur, Dictionary<string, uint> vmap)
        {
            if (vmap.TryGetValue(tok, out uint found)) return found;
            int vi = 0, vti = 0, vni = 0;
            // formats: v, v/vt, v//vn, v/vt/vn
            var a = tok.Split('/');
            if (a.Length >= 1) int.TryParse(a[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out vi);
            if (a.Length >= 2 && a[1].Length > 0) int.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out vti);
            if (a.Length >= 3 && a[2].Length > 0) int.TryParse(a[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out vni);
            vi = Index(vi, pos.Count); vti = Index(vti, uv.Count); vni = Index(vni, nrm.Count);

            float px=0,py=0,pz=0,nx=0,ny=0,nz=1,tu=0,tv=0;
            if (vi >= 0 && vi < pos.Count) { var p = pos[vi]; px=p[0]; py=p.Length>1?p[1]:0; pz=p.Length>2?p[2]:0; }
            if (vni >= 0 && vni < nrm.Count) { var p = nrm[vni]; nx=p[0]; ny=p.Length>1?p[1]:0; nz=p.Length>2?p[2]:0; }
            if (vti >= 0 && vti < uv.Count) { var p = uv[vti]; tu=p[0]; tv=p.Length>1?p[1]:0; }

            uint idx = (uint)(cur.Positions.Count / 3);
            cur.Positions.Add(px); cur.Positions.Add(py); cur.Positions.Add(pz);
            cur.Normals.Add(nx); cur.Normals.Add(ny); cur.Normals.Add(nz);
            // XmshData uses UVW triplets in this codebase (see Xact/Xmsh parsing)
            cur.Uvws.Add(tu); cur.Uvws.Add(tv); cur.Uvws.Add(0f);
            vmap[tok] = idx;
            return idx;
        }

        private static int Index(int i, int count)
        {
            if (i > 0) return i - 1;
            if (i < 0) return count + i; // negative indexing
            return -1;
        }

        private static float[] Floats(string line, int min)
        {
            var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var r = new float[Math.Max(min, parts.Length - 1)];
            for (int i = 1; i < parts.Length && i - 1 < r.Length; i++)
                float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out r[i - 1]);
            return r;
        }
    }
}
