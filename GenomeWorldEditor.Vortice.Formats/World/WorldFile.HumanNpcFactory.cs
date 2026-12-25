using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    public sealed partial class WorldFile
    {
        /// <summary>
        /// Measured sources for a new human NPC that is not the Diego template clone.
        /// The playable 16-set human layout matches OutNovice_01 and the Paladin seed.
        /// MASTERHUMAN uses a different Property Set order and has no measured world seed.
        /// </summary>
        public sealed class HumanNpcFactoryCatalog
        {
            public string DataRoot = @"D:\Data\Data";

            public string NpcTplePath => System.IO.Path.Combine(DataRoot, "Templates", "NPC", "_NPCs", "Outlaws_OutNovice_01.tple");
            public string StandTplePath => System.IO.Path.Combine(DataRoot, "Templates", "Navigation", "Navigation", "Nav_Freepoints_Stand.tple");
            public string PaladinSeedPath => System.IO.Path.Combine(DataRoot, "Projects_compiled", "G3_World_01", "Myrtana", "Vangard_City", "G3_Myrtana_01_Vangard_NPC_01", "G3_Myrtana_01_Vangard_NPC_01.lrentdat");
            public string SysDynSeedPath => System.IO.Path.Combine(DataRoot, "Projects_compiled", "G3_World_01", "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}", "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat");
            public string HeadDirectory => System.IO.Path.Combine(DataRoot, "Templates", "NPC", "__Master_Humans");
            public string BodyDirectory => System.IO.Path.Combine(DataRoot, "Templates", "NPC", "__Master_Humans");
            public string TreasureDirectory => System.IO.Path.Combine(DataRoot, "Templates", "Treasure", "NPC");
            public string ItemDirectory => System.IO.Path.Combine(DataRoot, "Templates");
        }

        public sealed class HumanNpcPart
        {
            public string DisplayName = "";
            public string TemplatePath = "";
            public string TemplateName = "";
            public string Visual = "";
            public string Guid = "";
        }

        public sealed class HumanNpcTreasureSet
        {
            public string DisplayName = "";
            public string TemplatePath = "";
            public string SetName = "";
            public readonly List<string> Items = new List<string>();
        }

        public sealed class HumanNpcDressCatalog
        {
            public readonly List<HumanNpcPart> Heads = new List<HumanNpcPart>();
            public readonly List<HumanNpcPart> Bodies = new List<HumanNpcPart>();
            public readonly List<HumanNpcTreasureSet> Weaponry = new List<HumanNpcTreasureSet>();
            public readonly List<HumanNpcTreasureSet> Plunder = new List<HumanNpcTreasureSet>();
        }

        public sealed class HumanNpcCreateRequest
        {
            public string Name = "";
            public string HeadTplePath = "";
            public string BodyTplePath = "";
            public string WeaponrySetName = "";
            public readonly List<string> InventorySetNames = new List<string>();
        }

        public sealed class HumanNpcBundleResult
        {
            public bool Success;
            public string Error = "";
            public readonly List<string> Diagnostics = new List<string>();
            public int NpcIndex = -1;
            public int StandIndex = -1;
            public int HeadIndex = -1;
            public int BodyIndex = -1;
            public byte[] NpcGuid = Array.Empty<byte>();
            public byte[] StandGuid = Array.Empty<byte>();
            public byte[] HeadGuid = Array.Empty<byte>();
            public byte[] BodyGuid = Array.Empty<byte>();
        }

        const string HumanNpcStampHex = "9199EF8D92584543BD5BCE4857FF3B8800000000";

        public static bool TryLoadHumanNpcDressCatalog(
            HumanNpcFactoryCatalog catalog,
            out HumanNpcDressCatalog dress,
            out string error)
        {
            dress = new HumanNpcDressCatalog();
            error = "";
            if (catalog == null || string.IsNullOrWhiteSpace(catalog.DataRoot) || !Directory.Exists(catalog.DataRoot))
            {
                error = "Human NPC catalog data root is missing.";
                return false;
            }
            if (!Directory.Exists(catalog.HeadDirectory) || !Directory.Exists(catalog.TreasureDirectory))
            {
                error = "Human NPC head, body or treasure folders are missing under " + catalog.DataRoot;
                return false;
            }

            Dictionary<string, string> items = LoadTemplateGuidNames(catalog.ItemDirectory);
            try
            {
                foreach (string path in Directory.GetFiles(catalog.HeadDirectory, "HumanBodyParts_Head_*.tple")
                    .Concat(Directory.GetFiles(catalog.HeadDirectory, "HumanBodyParts__Heros_Head_*.tple"))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (TryReadBodyPart(path, out HumanNpcPart part))
                        dress.Heads.Add(part);
                }
                foreach (string path in Directory.GetFiles(catalog.BodyDirectory, "HumanBodyParts_Body_*.tple")
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (TryReadBodyPart(path, out HumanNpcPart part))
                        dress.Bodies.Add(part);
                }
                foreach (string path in Directory.GetFiles(catalog.TreasureDirectory, "Weaponry_*.tple")
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (TryReadTreasureSet(path, items, out HumanNpcTreasureSet set))
                        dress.Weaponry.Add(set);
                }
                foreach (string path in Directory.GetFiles(catalog.TreasureDirectory, "Plunder_*.tple")
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (TryReadTreasureSet(path, items, out HumanNpcTreasureSet set))
                        dress.Plunder.Add(set);
                }
            }
            catch (Exception ex)
            {
                error = "Human NPC dress catalog could not be read: " + ex.Message;
                return false;
            }

            if (dress.Heads.Count == 0 || dress.Bodies.Count == 0 || dress.Weaponry.Count == 0 || dress.Plunder.Count == 0)
            {
                error = "Human NPC dress catalog is incomplete.";
                return false;
            }
            return true;
        }

        public static bool TryCreateHumanNpcBundle(
            WorldFile destination,
            HumanNpcFactoryCatalog catalog,
            HumanNpcCreateRequest request,
            float[] worldMatrix,
            out HumanNpcBundleResult result)
        {
            result = new HumanNpcBundleResult();
            if (destination == null || !destination.IsLrent)
            {
                result.Error = "Destination must be an opened Dynamic LRENTDAT document.";
                return false;
            }
            if (catalog == null || string.IsNullOrWhiteSpace(catalog.DataRoot))
            {
                result.Error = "Human NPC factory catalog is missing.";
                return false;
            }
            if (request == null)
            {
                result.Error = "Human NPC create request is missing.";
                return false;
            }
            string npcName = (request.Name ?? "").Trim();
            if (npcName.Length == 0 || npcName.Length > 64)
            {
                result.Error = "NPC name must contain 1 to 64 characters.";
                return false;
            }
            if (worldMatrix == null || worldMatrix.Length != 16)
            {
                result.Error = "Requested world transform must contain 16 floats.";
                return false;
            }
            for (int i = 0; i < 16; i++)
            {
                if (float.IsNaN(worldMatrix[i]) || float.IsInfinity(worldMatrix[i]))
                {
                    result.Error = "Requested world transform contains a non-finite component.";
                    return false;
                }
            }

            byte[] snapshot;
            try { snapshot = destination.Bytes(); }
            catch (Exception ex)
            {
                result.Error = "Destination snapshot failed: " + ex.Message;
                return false;
            }

            WorldFile work;
            try { work = Open(snapshot, destination.Path ?? ""); }
            catch (Exception ex)
            {
                result.Error = "Destination snapshot could not be reopened: " + ex.Message;
                return false;
            }

            if (!TryCreateHumanNpcBundleOnWorkingCopy(work, catalog, request, npcName, worldMatrix, result))
            {
                result.Success = false;
                return false;
            }

            AdoptWorldState(destination, work);
            result.Success = true;
            result.Error = "";
            return true;
        }

        public static bool TryCreateHumanNpcBundle(
            string destinationPath,
            HumanNpcFactoryCatalog catalog,
            HumanNpcCreateRequest request,
            float[] worldMatrix,
            out HumanNpcBundleResult result)
        {
            result = new HumanNpcBundleResult();
            if (string.IsNullOrWhiteSpace(destinationPath) || !File.Exists(destinationPath))
            {
                result.Error = "Destination Dynamic layer file is missing.";
                return false;
            }

            byte[] original;
            try { original = File.ReadAllBytes(destinationPath); }
            catch (Exception ex)
            {
                result.Error = "Destination file could not be read: " + ex.Message;
                return false;
            }

            WorldFile destination;
            try { destination = Open(original, destinationPath); }
            catch (Exception ex)
            {
                result.Error = "Destination file could not be opened: " + ex.Message;
                return false;
            }

            if (!TryCreateHumanNpcBundle(destination, catalog, request, worldMatrix, out result))
                return false;

            byte[] written;
            try { written = destination.Bytes(); }
            catch (Exception ex)
            {
                result.Success = false;
                result.Error = "Created NPC bundle could not be serialized: " + ex.Message;
                return false;
            }

            string tempPath = destinationPath + ".gwe-npc.tmp";
            try
            {
                File.WriteAllBytes(tempPath, written);
                File.Copy(tempPath, destinationPath, true);
                File.Delete(tempPath);
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                try { File.WriteAllBytes(destinationPath, original); } catch { }
                result.Success = false;
                result.Error = "Destination write failed and the original bytes were restored: " + ex.Message;
                return false;
            }
            return true;
        }

        public bool TrySetStringProperty(int index, string className, string propName, string value, out string error)
        {
            error = "";
            if (index < 0 || index >= Ents.Count || index >= Raw.Count || Deleted[index])
            {
                error = "String property write received an invalid entity.";
                return false;
            }
            Entity entity = Ents[index];
            byte[] raw = Raw[index];
            int payload = -1;
            int size = -1;
            if (!WalkClassProperties(raw, entity, (cn, pn, tn, fieldPayload, fieldSize) =>
            {
                if (string.Equals(cn, className, StringComparison.Ordinal)
                    && string.Equals(pn, propName, StringComparison.Ordinal))
                {
                    payload = fieldPayload;
                    size = fieldSize;
                }
                return true;
            }, out error))
                return false;
            if (payload < 0 || size != 2)
            {
                error = className + "." + propName + " is not a measured 2-byte string reference.";
                return false;
            }
            int id = Intern(value ?? "");
            if (id < 0 || id > 65535)
            {
                error = "String table cannot accept " + className + "." + propName + ".";
                return false;
            }
            raw[payload] = (byte)id;
            raw[payload + 1] = (byte)(id >> 8);
            Dirty = true;
            return true;
        }

        static bool TryCreateHumanNpcBundleOnWorkingCopy(
            WorldFile work,
            HumanNpcFactoryCatalog catalog,
            HumanNpcCreateRequest request,
            string npcName,
            float[] worldMatrix,
            HumanNpcBundleResult result)
        {
            string[] required =
            {
                catalog.NpcTplePath, catalog.StandTplePath, catalog.PaladinSeedPath, catalog.SysDynSeedPath,
                request.HeadTplePath, request.BodyTplePath
            };
            for (int i = 0; i < required.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(required[i]) || !File.Exists(required[i]))
                {
                    result.Error = "Measured human NPC factory source is missing: " + required[i];
                    return false;
                }
            }
            if (string.IsNullOrWhiteSpace(request.WeaponrySetName))
            {
                result.Error = "A weaponry treasure set is required.";
                return false;
            }
            if (request.InventorySetNames == null || request.InventorySetNames.Count == 0
                || request.InventorySetNames.All(string.IsNullOrWhiteSpace))
            {
                result.Error = "At least one inventory treasure set is required.";
                return false;
            }
            if (request.InventorySetNames.Count > 4)
            {
                result.Error = "Inventory can use at most four treasure sets.";
                return false;
            }

            TemplateFileReader.Document npcTple;
            TemplateFileReader.Document standTple;
            TemplateFileReader.Document headTple;
            TemplateFileReader.Document bodyTple;
            WorldFile paladinSeed;
            WorldFile sysDynSeed;
            try
            {
                npcTple = TemplateFileReader.Read(catalog.NpcTplePath);
                standTple = TemplateFileReader.Read(catalog.StandTplePath);
                headTple = TemplateFileReader.Read(request.HeadTplePath);
                bodyTple = TemplateFileReader.Read(request.BodyTplePath);
                paladinSeed = Open(File.ReadAllBytes(catalog.PaladinSeedPath), catalog.PaladinSeedPath);
                sysDynSeed = Open(File.ReadAllBytes(catalog.SysDynSeedPath), catalog.SysDynSeedPath);
            }
            catch (Exception ex)
            {
                result.Error = "Measured human NPC factory source could not be opened: " + ex.Message;
                return false;
            }

            if (!HeaderMatches(npcTple, HumanNpcStampHex, DiegoNpcClasses, out string npcHeaderError))
            {
                result.Error = npcHeaderError;
                return false;
            }
            if (!HeaderMatches(standTple, StandStampHex, StandClasses, out string standHeaderError))
            {
                result.Error = standHeaderError;
                return false;
            }
            if (!LayoutMatches(headTple, BodyPartClasses, out string headHeaderError))
            {
                result.Error = headHeaderError;
                return false;
            }
            if (!LayoutMatches(bodyTple, BodyPartClasses, out string bodyHeaderError))
            {
                result.Error = bodyHeaderError;
                return false;
            }

            int paladinIndex = FindMeasuredSeed(paladinSeed, PaladinStampHex, DiegoNpcClasses);
            int standSeedIndex = FindMeasuredSeed(sysDynSeed, StandStampHex, StandClasses);
            int headSeedIndex = FindMeasuredSeed(sysDynSeed, HeadStampHex, BodyPartClasses);
            int bodySeedIndex = FindMeasuredSeed(sysDynSeed, BodyStampHex, BodyPartClasses);
            if (paladinIndex < 0 || standSeedIndex < 0 || headSeedIndex < 0 || bodySeedIndex < 0)
            {
                result.Error = "Measured Dynamic seed record was not found for NPC, Stand, Head or Body.";
                return false;
            }

            var used = CollectGuids(work);
            byte[] npcGuid = NewUniqueGuid(used);
            byte[] standGuid = NewUniqueGuid(used);
            byte[] headGuid = NewUniqueGuid(used);
            byte[] bodyGuid = NewUniqueGuid(used);
            if (npcGuid == null || standGuid == null || headGuid == null || bodyGuid == null)
            {
                result.Error = "Could not generate four unique bundle GUIDs.";
                return false;
            }

            float[] npcMatrix = (float[])worldMatrix.Clone();
            float[] standMatrix = (float[])worldMatrix.Clone();
            standMatrix[14] -= 10f;
            float[] childMatrix = (float[])worldMatrix.Clone();
            string headName = "Head_" + npcName;
            string bodyName = "Body_" + (bodyTple.EntityHeader.Name ?? "Body");
            string standName = "Stand_" + npcName;

            if (!work.TryAppendDynamicEntityFromTemplate(
                    paladinSeed, paladinIndex, npcTple, npcName, npcGuid, npcMatrix,
                    out int npcIndex, out string npcError))
            {
                result.Error = "NPC append failed: " + npcError;
                return false;
            }
            if (!work.TryAppendDynamicEntityFromTemplate(
                    sysDynSeed, standSeedIndex, standTple, standName, standGuid, standMatrix,
                    out int standIndex, out string standError))
            {
                result.Error = "Stand append failed: " + standError;
                return false;
            }
            if (!work.TryAppendDynamicEntityFromTemplate(
                    sysDynSeed, headSeedIndex, headTple, headName, headGuid, childMatrix,
                    out int headIndex, out string headError))
            {
                result.Error = "Head append failed: " + headError;
                return false;
            }
            if (!work.TryAppendDynamicEntityFromTemplate(
                    sysDynSeed, bodySeedIndex, bodyTple, bodyName, bodyGuid, childMatrix,
                    out int bodyIndex, out string bodyError))
            {
                result.Error = "Body append failed: " + bodyError;
                return false;
            }

            if (!work.TryRemapDiegoNavigationToStand(npcIndex, standGuid, out string remapError))
            {
                result.Error = remapError;
                return false;
            }
            if (!work.TryWriteInteractionOwner(headIndex, npcGuid, out string headOwnerError))
            {
                result.Error = "Head Owner write failed: " + headOwnerError;
                return false;
            }
            if (!work.TryWriteInteractionOwner(bodyIndex, npcGuid, out string bodyOwnerError))
            {
                result.Error = "Body Owner write failed: " + bodyOwnerError;
                return false;
            }

            string[] treasure =
            {
                request.WeaponrySetName.Trim(),
                "", "", "", ""
            };
            int slot = 1;
            for (int i = 0; i < request.InventorySetNames.Count && slot < 5; i++)
            {
                string setName = (request.InventorySetNames[i] ?? "").Trim();
                if (setName.Length == 0) continue;
                treasure[slot++] = setName;
            }
            for (int i = 0; i < 5; i++)
            {
                if (!work.TrySetStringProperty(npcIndex, "gCInventory_PS", "TreasureSet" + (i + 1).ToString(CultureInfo.InvariantCulture), treasure[i], out string treasureError))
                {
                    result.Error = "Treasure set write failed: " + treasureError;
                    return false;
                }
            }

            int rootIndex = work.FindRootEntityIndex();
            if (rootIndex >= 0)
            {
                work.Links.Add(new int[] { rootIndex, npcIndex });
                work.Links.Add(new int[] { rootIndex, standIndex });
                work.WriteChildLocal(npcIndex, rootIndex);
                work.WriteChildLocal(standIndex, rootIndex);
            }
            work.Links.Add(new int[] { npcIndex, headIndex });
            work.Links.Add(new int[] { npcIndex, bodyIndex });
            work.WriteChildLocal(headIndex, npcIndex);
            work.WriteChildLocal(bodyIndex, npcIndex);
            work.Dirty = true;

            result.NpcIndex = npcIndex;
            result.StandIndex = standIndex;
            result.HeadIndex = headIndex;
            result.BodyIndex = bodyIndex;
            result.NpcGuid = (byte[])npcGuid.Clone();
            result.StandGuid = (byte[])standGuid.Clone();
            result.HeadGuid = (byte[])headGuid.Clone();
            result.BodyGuid = (byte[])bodyGuid.Clone();
            result.Diagnostics.Add("NPC TPLE " + catalog.NpcTplePath);
            result.Diagnostics.Add("Head TPLE " + request.HeadTplePath);
            result.Diagnostics.Add("Body TPLE " + request.BodyTplePath);
            result.Diagnostics.Add("Weaponry " + treasure[0]);
            result.Diagnostics.Add("Inventory " + string.Join(",", treasure.Skip(1).Where(s => s.Length > 0)));
            result.Diagnostics.Add(rootIndex >= 0
                ? "NPC and Stand parented to RootEntity index " + rootIndex.ToString(CultureInfo.InvariantCulture)
                : "Destination has no RootEntity; NPC and Stand remain roots.");
            return true;
        }

        static bool LayoutMatches(TemplateFileReader.Document template, string[] classes, out string error)
        {
            error = "";
            TemplateFileReader.Header header = template?.EntityHeader;
            if (header == null)
            {
                error = "TPLE has no entity header: " + (template?.Path ?? "");
                return false;
            }
            if (!TryDecodeTemplateIdentity(header.Guid, out _))
            {
                error = "TPLE does not provide a valid 20-byte identity: " + (template.Path ?? "");
                return false;
            }
            if (header.PropertySets == null || header.PropertySets.Length != classes.Length)
            {
                error = "TPLE Property Set count does not match the measured layout: " + (template.Path ?? "");
                return false;
            }
            for (int i = 0; i < classes.Length; i++)
            {
                if (!string.Equals(header.PropertySets[i], classes[i], StringComparison.Ordinal))
                {
                    error = "TPLE Property Set order differs at index " + i.ToString(CultureInfo.InvariantCulture) + ": " + (template.Path ?? "");
                    return false;
                }
            }
            return true;
        }

        static bool TryReadBodyPart(string path, out HumanNpcPart part)
        {
            part = null;
            TemplateFileReader.Document doc = TemplateFileReader.Read(path);
            if (!LayoutMatches(doc, BodyPartClasses, out _))
                return false;
            string visual = FirstVisual(doc);
            string stem = System.IO.Path.GetFileNameWithoutExtension(path);
            part = new HumanNpcPart
            {
                DisplayName = stem + (visual.Length > 0 ? "  [" + visual + "]" : ""),
                TemplatePath = path,
                TemplateName = doc.EntityHeader.Name ?? stem,
                Visual = visual,
                Guid = doc.EntityHeader.Guid ?? ""
            };
            return true;
        }

        static bool TryReadTreasureSet(string path, Dictionary<string, string> items, out HumanNpcTreasureSet set)
        {
            set = null;
            TemplateFileReader.Document doc = TemplateFileReader.Read(path);
            TemplateFileReader.Header header = doc.EntityHeader;
            if (header == null || string.IsNullOrWhiteSpace(header.Name))
                return false;
            set = new HumanNpcTreasureSet
            {
                TemplatePath = path,
                SetName = header.Name,
                DisplayName = header.Name
            };
            TemplateFileReader.PropertySetBlob blob = header.PropertySetData.FirstOrDefault(b => b.Name == "gCInventory_PS");
            if (blob?.RawData != null)
            {
                byte[] raw = blob.RawData;
                for (int i = 0; i + 23 <= raw.Length; i++)
                {
                    if (raw[i] != 0x01 || raw[i + 1] != 0x00 || raw[i + 2] != 0x01)
                        continue;
                    string guid = Convert.ToHexString(raw, i + 3, 20);
                    if (items.TryGetValue(guid, out string itemName) && !set.Items.Contains(itemName))
                        set.Items.Add(itemName);
                }
            }
            if (set.Items.Count > 0)
                set.DisplayName = header.Name + "  (" + string.Join(", ", set.Items) + ")";
            return true;
        }

        static Dictionary<string, string> LoadTemplateGuidNames(string root)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                return map;
            foreach (string path in Directory.GetFiles(root, "*.tple", SearchOption.AllDirectories))
            {
                TemplateFileReader.Document doc;
                try { doc = TemplateFileReader.Read(path); }
                catch { continue; }
                TemplateFileReader.Header header = doc.EntityHeader;
                if (header == null || string.IsNullOrWhiteSpace(header.Guid) || string.IsNullOrWhiteSpace(header.Name))
                    continue;
                if (!map.ContainsKey(header.Guid))
                    map[header.Guid] = header.Name;
            }
            return map;
        }

        static string FirstVisual(TemplateFileReader.Document doc)
        {
            if (doc?.StringTable == null) return "";
            string animated = "";
            for (int i = 0; i < doc.StringTable.Length; i++)
            {
                string value = doc.StringTable[i] ?? "";
                if (value.IndexOf(".FXA", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (value.IndexOf("Animated", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (animated.Length == 0) animated = value;
                    continue;
                }
                return value;
            }
            return animated;
        }
    }
}
