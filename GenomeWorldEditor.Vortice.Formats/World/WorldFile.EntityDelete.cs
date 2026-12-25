using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    public sealed partial class WorldFile
    {
        /// <summary>
        /// Result of deleting one entity bundle from a GENOMFLE .lrentdat/.node document.
        /// A Diego NPC bundle is the NPC, its linked Head/Body children, and a Stand
        /// FreePoint that no remaining NPC still references.
        /// </summary>
        public sealed class EntityDeleteResult
        {
            public bool Success;
            public string Error = "";
            public int DeletedCount;
            public readonly List<string> DeletedGuids = new List<string>();
            public readonly List<string> DeletedNames = new List<string>();
        }

        public static bool TryDeleteEntityBundle(string path, string guidHex, out EntityDeleteResult result)
        {
            result = new EntityDeleteResult();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                result.Error = "Delete entity needs an existing .lrentdat or .node file.";
                return false;
            }

            byte[] before;
            try { before = File.ReadAllBytes(path); }
            catch (Exception ex)
            {
                result.Error = "Delete entity could not read " + path + ": " + ex.Message;
                return false;
            }

            WorldFile file;
            try { file = Open(before, path); }
            catch (Exception ex)
            {
                result.Error = "Delete entity could not open " + System.IO.Path.GetFileName(path) + ": " + ex.Message;
                return false;
            }

            if (!file.TryDeleteEntityBundle(guidHex, out result))
                return false;

            byte[] after;
            try { after = file.Bytes(); }
            catch (Exception ex)
            {
                result.Success = false;
                result.Error = "Delete entity could not rewrite " + System.IO.Path.GetFileName(path) + ": " + ex.Message;
                return false;
            }

            try { File.WriteAllBytes(path, after); }
            catch (Exception ex)
            {
                result.Success = false;
                result.Error = "Delete entity could not write " + path + ": " + ex.Message;
                return false;
            }

            try
            {
                WorldFile reopened = Open(File.ReadAllBytes(path), path);
                for (int i = 0; i < result.DeletedGuids.Count; i++)
                {
                    if (reopened.FindEntityIndexByGuid(result.DeletedGuids[i]) >= 0)
                    {
                        File.WriteAllBytes(path, before);
                        result.Success = false;
                        result.Error = "Delete entity rewrite still contained GUID " + result.DeletedGuids[i] + ". The original file was restored.";
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                try { File.WriteAllBytes(path, before); } catch { }
                result.Success = false;
                result.Error = "Delete entity reopen failed and the original file was restored: " + ex.Message;
                return false;
            }

            result.Success = true;
            return true;
        }

        public bool TryDeleteEntityBundle(string guidHex, out EntityDeleteResult result)
        {
            result = new EntityDeleteResult();
            if (!TryCollectEntityBundle(guidHex, out List<int> indices, out string error))
            {
                result.Error = error;
                return false;
            }

            for (int i = 0; i < indices.Count; i++)
            {
                int index = indices[i];
                Deleted[index] = true;
                result.DeletedGuids.Add(Convert.ToHexString(Ents[index].Guid));
                result.DeletedNames.Add(Ents[index].Name ?? "");
            }
            result.DeletedCount = indices.Count;
            Dirty = true;
            result.Success = true;
            return true;
        }

        public bool TryCollectEntityBundle(string guidHex, out List<int> indices, out string error)
        {
            indices = new List<int>();
            error = "";
            string guid = NormGuidHex(guidHex);
            if (guid.Length != 32)
            {
                error = "Delete entity needs a 32-character GUID.";
                return false;
            }
            if (Ents.Count != Deleted.Count || Ents.Count != Raw.Count)
            {
                error = "Delete entity found an inconsistent world document.";
                return false;
            }

            int seed = FindEntityIndexByGuid(guid);
            if (seed < 0)
            {
                error = "Delete entity found no unique live record for GUID " + guid + ".";
                return false;
            }
            if (IsProtectedRoot(seed))
            {
                error = "Delete entity refuses to remove " + (Ents[seed].Name ?? "Root") + ".";
                return false;
            }

            var drop = new HashSet<int>();
            int start = seed;
            int parent = ParentIndex(seed);
            if (parent >= 0 && IsNpcEntity(parent))
                start = parent;

            if (IsFreePointEntity(start))
            {
                List<int> owners = FindNpcOwnersOfFreePoint(start);
                if (owners.Count > 0)
                {
                    for (int i = 0; i < owners.Count; i++)
                        AddNpcBundle(owners[i], drop);
                }
                else
                {
                    drop.Add(start);
                    AddDescendants(drop);
                }
            }
            else if (IsNpcEntity(start))
            {
                AddNpcBundle(start, drop);
            }
            else
            {
                drop.Add(start);
                AddDescendants(drop);
            }

            var ordered = new List<int>(drop);
            ordered.Sort();
            for (int i = 0; i < ordered.Count; i++)
            {
                int index = ordered[i];
                if (index < 0 || index >= Ents.Count || Deleted[index]) continue;
                if (IsProtectedRoot(index))
                {
                    error = "Delete entity refuses to remove " + (Ents[index].Name ?? "Root") + ".";
                    return false;
                }
                indices.Add(index);
            }
            if (indices.Count == 0)
            {
                error = "Delete entity collected no live records.";
                return false;
            }
            return true;
        }

        void AddNpcBundle(int npcIndex, HashSet<int> drop)
        {
            if (npcIndex < 0 || npcIndex >= Ents.Count || Deleted[npcIndex]) return;
            drop.Add(npcIndex);
            AddDescendants(drop);
            HashSet<string> nav = CollectNavigationGuids(npcIndex);
            foreach (string point in nav)
            {
                int stand = FindEntityIndexByGuid(point);
                if (stand < 0 || drop.Contains(stand) || !IsFreePointEntity(stand)) continue;
                if (FreePointUsedByOtherNpc(stand, drop)) continue;
                drop.Add(stand);
            }
        }

        void AddDescendants(HashSet<int> drop)
        {
            bool grew = true;
            while (grew)
            {
                grew = false;
                for (int li = 0; li < Links.Count; li++)
                {
                    int[] link = Links[li];
                    if (link == null || link.Length < 2) continue;
                    int parent = link[0];
                    int child = link[1];
                    if (parent == child) continue;
                    if (!drop.Contains(parent)) continue;
                    if (child < 0 || child >= Ents.Count || Deleted[child] || drop.Contains(child)) continue;
                    drop.Add(child);
                    grew = true;
                }
            }
        }

        List<int> FindNpcOwnersOfFreePoint(int standIndex)
        {
            var owners = new List<int>();
            string standGuid = Convert.ToHexString(Ents[standIndex].Guid);
            for (int i = 0; i < Ents.Count; i++)
            {
                if (Deleted[i] || !IsNpcEntity(i)) continue;
                if (CollectNavigationGuids(i).Contains(standGuid))
                    owners.Add(i);
            }
            return owners;
        }

        bool FreePointUsedByOtherNpc(int standIndex, HashSet<int> drop)
        {
            string standGuid = Convert.ToHexString(Ents[standIndex].Guid);
            for (int i = 0; i < Ents.Count; i++)
            {
                if (Deleted[i] || drop.Contains(i) || !IsNpcEntity(i)) continue;
                if (CollectNavigationGuids(i).Contains(standGuid))
                    return true;
            }
            return false;
        }

        HashSet<string> CollectNavigationGuids(int index)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            EntityBody body = BodyOf(index);
            for (int ci = 0; ci < body.Classes.Count; ci++)
            {
                ClassBody cls = body.Classes[ci];
                if (!string.Equals(cls.Name, "gCNavigation_PS", StringComparison.Ordinal)) continue;
                for (int fi = 0; fi < cls.Fields.Count; fi++)
                {
                    Field field = cls.Fields[fi];
                    if (field.Name == "WorkingPoint" || field.Name == "RelaxingPoint" || field.Name == "SleepingPoint")
                        AddNavGuid(found, field.PropertyIdGuidHex);
                    if (field.Name == "WorkingPoints" || field.Name == "RelaxingPoints" || field.Name == "SleepingPoints")
                    {
                        for (int gi = 0; gi < field.PropertyIdArrayGuidHex.Count; gi++)
                            AddNavGuid(found, field.PropertyIdArrayGuidHex[gi]);
                    }
                }
            }
            return found;
        }

        static void AddNavGuid(HashSet<string> found, string hex)
        {
            string guid = NormGuidHex(hex);
            if (guid.Length == 32 && guid != "00000000000000000000000000000000")
                found.Add(guid);
        }

        int FindEntityIndexByGuid(string guidHex)
        {
            string guid = NormGuidHex(guidHex);
            if (guid.Length != 32) return -1;
            int found = -1;
            for (int i = 0; i < Ents.Count; i++)
            {
                if (i < Deleted.Count && Deleted[i]) continue;
                if (Ents[i] == null || Ents[i].Guid == null || Ents[i].Guid.Length < 16) continue;
                if (!string.Equals(Convert.ToHexString(Ents[i].Guid), guid, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (found >= 0) return -1;
                found = i;
            }
            return found;
        }

        bool IsNpcEntity(int index)
        {
            if (index < 0 || index >= Ents.Count || Ents[index] == null || Ents[index].Classes == null)
                return false;
            return Ents[index].Classes.Contains("gCNPC_PS") || Ents[index].Classes.Contains("gCNavigation_PS");
        }

        bool IsFreePointEntity(int index)
        {
            if (index < 0 || index >= Ents.Count || Ents[index] == null || Ents[index].Classes == null)
                return false;
            return Ents[index].Classes.Contains("gCAIHelper_FreePoint_PS");
        }

        bool IsProtectedRoot(int index)
        {
            if (index < 0 || index >= Ents.Count || Ents[index] == null) return false;
            string name = Ents[index].Name ?? "";
            return string.Equals(name, "Root", StringComparison.Ordinal)
                || string.Equals(name, "RootEntity", StringComparison.Ordinal);
        }

        static string NormGuidHex(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return "";
            var sb = new StringBuilder(32);
            for (int i = 0; i < guid.Length; i++)
            {
                char c = guid[i];
                if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
                    sb.Append(char.ToUpperInvariant(c));
            }
            return sb.Length == 32 ? sb.ToString() : "";
        }
    }
}
