using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>
    /// Bakes a visual mesh into a Gothic collision file.
    /// The 64-bit editor shells out to the 32-bit cook.exe. It does not load NxCooking.dll.
    /// </summary>
    public static class CollisionBake
    {
        public static string FindCooker()
        {
            string beside = Path.Combine(AppContext.BaseDirectory ?? "", "cook.exe");
            if (File.Exists(beside)) return beside;
            string temp = Path.Combine(Path.GetTempPath(), "gwe-cook", "cook.exe");
            if (File.Exists(temp)) return temp;
            return "";
        }

        public static bool Fresh(string meshPath, string colPath)
        {
            if (string.IsNullOrWhiteSpace(colPath) || !File.Exists(colPath)) return false;
            if (string.IsNullOrWhiteSpace(meshPath) || !File.Exists(meshPath)) return true;
            return File.GetLastWriteTimeUtc(colPath) >= File.GetLastWriteTimeUtc(meshPath);
        }

        public static bool CookMeshFile(string meshPath, string colPath, Action<string> log)
        {
            if (log == null) log = _ => { };
            if (string.IsNullOrWhiteSpace(meshPath) || !File.Exists(meshPath))
            {
                log("Collision: mesh file is missing for " + Path.GetFileName(colPath) + ".");
                return false;
            }
            XmshData mesh;
            try { mesh = XmshParser.Parse(meshPath); }
            catch (Exception ex)
            {
                log("Collision: " + Path.GetFileName(meshPath) + " did not parse. " + ex.Message);
                return false;
            }
            var verts = new List<float>();
            var inds = new List<uint>();
            if (mesh.SubMeshes != null)
            {
                for (int s = 0; s < mesh.SubMeshes.Count; s++)
                {
                    var sub = mesh.SubMeshes[s];
                    if (sub == null || sub.Positions == null || sub.Indices == null || sub.Indices.Count < 3) continue;
                    uint b = (uint)(verts.Count / 3);
                    for (int i = 0; i + 2 < sub.Positions.Count; i += 3)
                    {
                        // Parser stores render axes. The cooker wants file centimetres.
                        verts.Add(sub.Positions[i]);
                        verts.Add(sub.Positions[i + 2]);
                        verts.Add(sub.Positions[i + 1]);
                    }
                    for (int k = 0; k < sub.Indices.Count; k++) inds.Add(sub.Indices[k] + b);
                }
            }
            return CookTriangles(verts, inds, colPath, log);
        }

        public static bool CookTriangles(IList<float> fileVerts, IList<uint> indices, string colPath, Action<string> log)
        {
            if (log == null) log = _ => { };
            if (fileVerts == null || indices == null || fileVerts.Count < 9 || indices.Count < 3)
            {
                log("Collision: " + Path.GetFileName(colPath) + " has no triangles to cook.");
                return false;
            }
            string exe = FindCooker();
            if (exe.Length == 0)
            {
                log("Collision cook tool is missing.");
                return false;
            }
            string dir = Path.GetDirectoryName(exe) ?? Path.GetTempPath();
            string input = Path.Combine(dir, "mesh.bin");
            string output = Path.Combine(dir, "mesh-cook.bin");
            try
            {
                using (var ms = new MemoryStream())
                using (var bw = new BinaryWriter(ms))
                {
                    bw.Write(fileVerts.Count / 3);
                    bw.Write(indices.Count / 3);
                    for (int i = 0; i < fileVerts.Count; i++) bw.Write(fileVerts[i]);
                    for (int i = 0; i < indices.Count; i++) bw.Write(indices[i]);
                    File.WriteAllBytes(input, ms.ToArray());
                }
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "mesh \"" + input + "\" \"" + output + "\"",
                    WorkingDirectory = dir,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using (Process proc = Process.Start(psi))
                {
                    if (proc == null || !proc.WaitForExit(60000) || proc.ExitCode != 0)
                    {
                        log("Collision cook failed for " + Path.GetFileName(colPath) + ".");
                        return false;
                    }
                }
                byte[] nxs = File.ReadAllBytes(output);
                MeshCollisionCook.Wrap(colPath, nxs);
                log("Collision cooked from the mesh triangles: " + colPath);
                return true;
            }
            catch (Exception ex)
            {
                log("Collision cook failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>Bake every static mesh named by the compiled world that has no fresh collision file.</summary>
        public static void BakeCompiled(string projectDir, IEnumerable<string> meshRoots, Action<string> log)
        {
            if (log == null) log = _ => { };
            if (string.IsNullOrWhiteSpace(projectDir) || !Directory.Exists(projectDir)) return;
            if (SectorStamp.IsLibrary(projectDir))
            {
                log("Collision: the game folder is not written.");
                return;
            }
            string home = ProjectHome(projectDir);
            string physic = PhysicDir(projectDir);
            Directory.CreateDirectory(physic);
            var roots = new List<string>();
            if (meshRoots != null)
                foreach (string root in meshRoots)
                    if (!string.IsNullOrWhiteSpace(root)) roots.Add(root);
            roots.Add(projectDir);
            string parent = Path.GetDirectoryName(Path.GetFullPath(projectDir)) ?? "";
            if (parent.Length > 0) roots.Add(parent);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string node in Directory.EnumerateFiles(projectDir, "*.node", SearchOption.AllDirectories))
            {
                NodeFile nf;
                try { nf = NodeFile.Read(File.ReadAllBytes(node)); }
                catch { continue; }
                for (int i = 0; i < nf.MeshRefs.Count; i++)
                {
                    string leaf = Path.GetFileName(nf.MeshRefs[i].MeshFileName ?? "");
                    if (leaf.Length == 0) continue;
                    string ext = Path.GetExtension(leaf).ToLowerInvariant();
                    if (ext != ".xcmsh" && ext != ".xlmsh") continue;
                    if (!seen.Add(leaf)) continue;
                    string stem = Path.GetFileNameWithoutExtension(leaf);
                    string col = stem + "_COL.xnvmsh";
                    string meshPath = FindLeaf(leaf, roots);
                    string colPath = Path.Combine(physic, col);
                    if (Fresh(meshPath, colPath)) continue;
                    string existing = FindLeaf(col, roots);
                    if (existing.Length > 0 && Fresh(meshPath, existing) && !SameProjectMesh(meshPath, home))
                    {
                        log("Collision: " + col + " stays with the existing cook.");
                        continue;
                    }
                    if (meshPath.Length == 0)
                    {
                        log("Collision: no loose mesh for " + leaf + ".");
                        continue;
                    }
                    CookMeshFile(meshPath, colPath, log);
                }
            }
        }

        public static string PhysicDir(string projectDir)
        {
            string full = Path.GetFullPath(projectDir);
            string leaf = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (leaf.Equals("Projects_compiled", StringComparison.OrdinalIgnoreCase))
            {
                string parent = Path.GetDirectoryName(full) ?? full;
                return Path.Combine(parent, "_compiledPhysic");
            }
            if (Directory.Exists(Path.Combine(full, "Projects_compiled")))
                return Path.Combine(full, "_compiledPhysic");
            return Path.Combine(full, "_compiledPhysic");
        }

        public static string FindLeaf(string leaf, IEnumerable<string> roots)
        {
            leaf = Path.GetFileName(leaf ?? "");
            if (leaf.Length == 0 || roots == null) return "";
            string best = "";
            DateTime newest = DateTime.MinValue;
            foreach (string root in roots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                try
                {
                    foreach (string hit in Directory.EnumerateFiles(root, leaf, SearchOption.AllDirectories))
                    {
                        DateTime stamp = File.GetLastWriteTimeUtc(hit);
                        if (best.Length == 0 || stamp > newest)
                        {
                            best = hit;
                            newest = stamp;
                        }
                    }
                }
                catch { }
            }
            return best;
        }

        static string ProjectHome(string projectDir)
        {
            string full = Path.GetFullPath(projectDir);
            string leaf = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (leaf.Equals("Projects_compiled", StringComparison.OrdinalIgnoreCase))
                return Path.GetDirectoryName(full) ?? full;
            return full;
        }

        static bool SameProjectMesh(string meshPath, string projectDir)
        {
            if (string.IsNullOrWhiteSpace(meshPath) || string.IsNullOrWhiteSpace(projectDir)) return false;
            try
            {
                string mesh = Path.GetFullPath(meshPath);
                string root = Path.GetFullPath(projectDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return mesh.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }
}
