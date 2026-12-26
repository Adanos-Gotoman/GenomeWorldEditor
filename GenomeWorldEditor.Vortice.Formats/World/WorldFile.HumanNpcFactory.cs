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
            public string HairDirectory => System.IO.Path.Combine(DataRoot, "Templates", "NPC", "__Master_Humans");
            public string ItemFilesDirectory => System.IO.Path.Combine(DataRoot, "Templates", "Items", "Items");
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

        public sealed class HumanNpcItem
        {
            public string DisplayName = "";
            public string TemplatePath = "";
            public string TemplateName = "";
            public string Visual = "";
            public string Icon = "";
            public string Guid = "";
            public int UseType;
            public int Category;
        }

        public sealed class HumanNpcDressCatalog
        {
            public readonly List<HumanNpcPart> Heads = new List<HumanNpcPart>();
            public readonly List<HumanNpcPart> Bodies = new List<HumanNpcPart>();
            public readonly List<HumanNpcTreasureSet> Weaponry = new List<HumanNpcTreasureSet>();
            public readonly List<HumanNpcTreasureSet> Plunder = new List<HumanNpcTreasureSet>();
            public readonly List<HumanNpcPart> Hairs = new List<HumanNpcPart>();
            public readonly List<HumanNpcPart> Beards = new List<HumanNpcPart>();
            public readonly List<HumanNpcItem> Items = new List<HumanNpcItem>();
        }

        public sealed class HumanNpcCreateRequest
        {
            public string Name = "";
            public string HeadTplePath = "";
            public string BodyTplePath = "";
            public string WeaponrySetName = "";
            public readonly List<string> InventorySetNames = new List<string>();
            public bool WriteCardInventory;
            public string HairTplePath = "";
            public string BeardTplePath = "";
            public string RightHandGuid = "";
            public string LeftHandGuid = "";
            public string HelmetGuid = "";
            public string AmuletGuid = "";
            public string Ring1Guid = "";
            public string Ring2Guid = "";
            public string RangedGuid = "";
            public int RangedSlot = HumanNpcSlotBow;
            public readonly List<HumanNpcStack> InventoryStacks = new List<HumanNpcStack>();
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
            public int HairIndex = -1;
            public int BeardIndex = -1;
            public byte[] NpcGuid = Array.Empty<byte>();
            public byte[] StandGuid = Array.Empty<byte>();
            public byte[] HeadGuid = Array.Empty<byte>();
            public byte[] BodyGuid = Array.Empty<byte>();
            public byte[] HairGuid = Array.Empty<byte>();
            public byte[] BeardGuid = Array.Empty<byte>();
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

            Dictionary<string, string> items = LoadTemplateGuidNames(catalog.ItemFilesDirectory);
            try
            {
                var seenHeadVisuals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string path in Directory.GetFiles(catalog.HeadDirectory, "HumanBodyParts_Head_*.tple")
                    .Concat(Directory.GetFiles(catalog.HeadDirectory, "HumanBodyParts__Heros_Head_*.tple"))
                    .Concat(Directory.GetFiles(catalog.HeadDirectory, "HumanBodyParts_Fat_Head_*.tple"))
                    .Concat(Directory.GetFiles(catalog.HeadDirectory, "HumanBodyParts_Slave_Head_*.tple"))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    if (!TryReadBodyPart(path, out HumanNpcPart part))
                        continue;
                    string visualKey = System.IO.Path.GetFileName((part.Visual ?? "").Replace('\\', '/'));
                    if (visualKey.Length == 0)
                        visualKey = part.TemplateName ?? path;
                    if (!seenHeadVisuals.Add(visualKey))
                        continue;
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
                if (Directory.Exists(catalog.HairDirectory))
                {
                    foreach (string path in Directory.GetFiles(catalog.HairDirectory, "HumanBodyParts_FacialStuff_Hair_*.tple")
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                    {
                        if (TryReadHair(path, out HumanNpcPart hair))
                            dress.Hairs.Add(hair);
                    }
                    foreach (string path in Directory.GetFiles(catalog.HairDirectory, "HumanBodyParts_FacialStuff_Beard_*.tple")
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                    {
                        if (TryReadHair(path, out HumanNpcPart beard))
                            dress.Beards.Add(beard);
                    }
                }
                if (Directory.Exists(catalog.ItemFilesDirectory))
                {
                    foreach (string path in Directory.GetFiles(catalog.ItemFilesDirectory, "*.tple", SearchOption.AllDirectories)
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                    {
                        if (TryReadItem(path, out HumanNpcItem item) && !IsSkillItem(item))
                            dress.Items.Add(item);
                    }
                    ReplaceArmorPacketVisuals(catalog, dress);
                    ReplaceMissingSpellVisuals(dress);
                    dress.Items.Sort((a, b) => string.Compare(a.TemplateName, b.TemplateName, StringComparison.OrdinalIgnoreCase));
                }
            }
            catch (Exception ex)
            {
                error = "Human NPC dress catalog could not be read: " + ex.Message;
                return false;
            }

            if (dress.Heads.Count == 0 || dress.Bodies.Count == 0 || dress.Weaponry.Count == 0 || dress.Plunder.Count == 0
                || dress.Hairs.Count == 0 || dress.Beards.Count == 0 || dress.Items.Count == 0)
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
            if (!request.WriteCardInventory)
            {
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
            }

            TemplateFileReader.Document npcTple;
            TemplateFileReader.Document standTple;
            TemplateFileReader.Document headTple;
            TemplateFileReader.Document bodyTple;
            TemplateFileReader.Document hairTple = null;
            TemplateFileReader.Document beardTple = null;
            WorldFile paladinSeed;
            WorldFile sysDynSeed;
            bool writeHair = !string.IsNullOrWhiteSpace(request.HairTplePath);
            bool writeBeard = !string.IsNullOrWhiteSpace(request.BeardTplePath);
            try
            {
                npcTple = TemplateFileReader.Read(catalog.NpcTplePath);
                standTple = TemplateFileReader.Read(catalog.StandTplePath);
                headTple = TemplateFileReader.Read(request.HeadTplePath);
                bodyTple = TemplateFileReader.Read(request.BodyTplePath);
                if (writeHair)
                    hairTple = TemplateFileReader.Read(request.HairTplePath);
                if (writeBeard)
                    beardTple = TemplateFileReader.Read(request.BeardTplePath);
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
            if (writeHair && !LayoutMatches(hairTple, HairClasses, out string hairHeaderError))
            {
                result.Error = hairHeaderError;
                return false;
            }
            if (writeBeard && !LayoutMatches(beardTple, HairClasses, out string beardHeaderError))
            {
                result.Error = beardHeaderError;
                return false;
            }

            int paladinIndex = FindMeasuredSeed(paladinSeed, PaladinStampHex, DiegoNpcClasses);
            int standSeedIndex = FindMeasuredSeed(sysDynSeed, StandStampHex, StandClasses);
            int headSeedIndex = FindMeasuredSeed(sysDynSeed, HeadStampHex, BodyPartClasses);
            int bodySeedIndex = FindMeasuredSeed(sysDynSeed, BodyStampHex, BodyPartClasses);
            int hairSeedIndex = writeHair ? FindMeasuredSeed(sysDynSeed, HairStampHex, HairClasses) : -1;
            int beardSeedIndex = writeBeard ? FindMeasuredSeed(sysDynSeed, BeardStampHex, HairClasses) : -1;
            if (paladinIndex < 0 || standSeedIndex < 0 || headSeedIndex < 0 || bodySeedIndex < 0
                || (writeHair && hairSeedIndex < 0) || (writeBeard && beardSeedIndex < 0))
            {
                result.Error = "Measured Dynamic seed record was not found for NPC, Stand, Head, Body, Hair or Beard.";
                return false;
            }

            var used = CollectGuids(work);
            byte[] npcGuid = NewUniqueGuid(used);
            byte[] standGuid = NewUniqueGuid(used);
            byte[] headGuid = NewUniqueGuid(used);
            byte[] bodyGuid = NewUniqueGuid(used);
            byte[] hairGuid = writeHair ? NewUniqueGuid(used) : Array.Empty<byte>();
            byte[] beardGuid = writeBeard ? NewUniqueGuid(used) : Array.Empty<byte>();
            if (npcGuid == null || standGuid == null || headGuid == null || bodyGuid == null
                || (writeHair && hairGuid == null) || (writeBeard && beardGuid == null))
            {
                result.Error = "Could not generate unique bundle GUIDs.";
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
            int hairIndex = -1;
            string hairName = "";
            if (writeHair)
            {
                hairName = "Hair_" + npcName;
                if (!work.TryAppendDynamicEntityFromTemplate(
                        sysDynSeed, hairSeedIndex, hairTple, hairName, hairGuid, childMatrix,
                        out hairIndex, out string hairError))
                {
                    result.Error = "Hair append failed: " + hairError;
                    return false;
                }
            }
            int beardIndex = -1;
            string beardName = "";
            if (writeBeard)
            {
                beardName = "Beard_" + npcName;
                if (!work.TryAppendDynamicEntityFromTemplate(
                        sysDynSeed, beardSeedIndex, beardTple, beardName, beardGuid, childMatrix,
                        out beardIndex, out string beardError))
                {
                    result.Error = "Beard append failed: " + beardError;
                    return false;
                }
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
            if (writeHair)
            {
                if (!work.TryWriteInteractionOwner(hairIndex, npcGuid, out string hairOwnerError))
                {
                    result.Error = "Hair Owner write failed: " + hairOwnerError;
                    return false;
                }
            }
            if (writeBeard)
            {
                if (!work.TryWriteInteractionOwner(beardIndex, npcGuid, out string beardOwnerError))
                {
                    result.Error = "Beard Owner write failed: " + beardOwnerError;
                    return false;
                }
            }

            string[] treasure = { "", "", "", "", "" };
            if (!request.WriteCardInventory)
            {
                treasure[0] = request.WeaponrySetName.Trim();
                int slot = 1;
                for (int i = 0; i < request.InventorySetNames.Count && slot < 5; i++)
                {
                    string setName = (request.InventorySetNames[i] ?? "").Trim();
                    if (setName.Length == 0) continue;
                    treasure[slot++] = setName;
                }
            }
            for (int i = 0; i < 5; i++)
            {
                if (!work.TrySetStringProperty(npcIndex, "gCInventory_PS", "TreasureSet" + (i + 1).ToString(CultureInfo.InvariantCulture), treasure[i], out string treasureError))
                {
                    result.Error = "Treasure set write failed: " + treasureError;
                    return false;
                }
            }

            if (request.WriteCardInventory || writeHair || writeBeard)
            {
                var slots = new List<HumanNpcEquipSlot>();
                slots.Add(new HumanNpcEquipSlot
                {
                    Slot = HumanNpcSlotHead,
                    TemplateGuid = headTple.EntityHeader.Guid ?? "",
                    ItemGuid = headGuid
                });
                slots.Add(new HumanNpcEquipSlot
                {
                    Slot = HumanNpcSlotBody,
                    TemplateGuid = bodyTple.EntityHeader.Guid ?? "",
                    ItemGuid = bodyGuid
                });
                if (writeHair)
                {
                    slots.Add(new HumanNpcEquipSlot
                    {
                        Slot = HumanNpcSlotHair,
                        TemplateGuid = hairTple.EntityHeader.Guid ?? "",
                        ItemGuid = hairGuid
                    });
                }
                if (writeBeard)
                {
                    slots.Add(new HumanNpcEquipSlot
                    {
                        Slot = HumanNpcSlotBeard,
                        TemplateGuid = beardTple.EntityHeader.Guid ?? "",
                        ItemGuid = beardGuid
                    });
                }
                AddEquipSlot(slots, HumanNpcSlotRightHand, request.RightHandGuid);
                AddEquipSlot(slots, HumanNpcSlotLeftHand, request.LeftHandGuid);
                AddEquipSlot(slots, HumanNpcSlotHelmet, request.HelmetGuid);
                AddEquipSlot(slots, HumanNpcSlotAmulet, request.AmuletGuid);
                AddEquipSlot(slots, HumanNpcSlotRing1, request.Ring1Guid);
                AddEquipSlot(slots, HumanNpcSlotRing2, request.Ring2Guid);
                int rangedSlot = request.RangedSlot == HumanNpcSlotCrossbow ? HumanNpcSlotCrossbow : HumanNpcSlotBow;
                AddEquipSlot(slots, rangedSlot, request.RangedGuid);
                if (!work.TryWriteHumanNpcInventory(npcIndex, request.InventoryStacks, slots, out string inventoryError))
                {
                    result.Error = "Inventory Rest write failed: " + inventoryError;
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
            if (writeHair)
            {
                work.Links.Add(new int[] { npcIndex, hairIndex });
                work.WriteChildLocal(hairIndex, npcIndex);
            }
            if (writeBeard)
            {
                work.Links.Add(new int[] { npcIndex, beardIndex });
                work.WriteChildLocal(beardIndex, npcIndex);
            }
            work.Dirty = true;

            result.NpcIndex = npcIndex;
            result.StandIndex = standIndex;
            result.HeadIndex = headIndex;
            result.BodyIndex = bodyIndex;
            result.HairIndex = hairIndex;
            result.BeardIndex = beardIndex;
            result.NpcGuid = (byte[])npcGuid.Clone();
            result.StandGuid = (byte[])standGuid.Clone();
            result.HeadGuid = (byte[])headGuid.Clone();
            result.BodyGuid = (byte[])bodyGuid.Clone();
            result.HairGuid = writeHair ? (byte[])hairGuid.Clone() : Array.Empty<byte>();
            result.BeardGuid = writeBeard ? (byte[])beardGuid.Clone() : Array.Empty<byte>();
            result.Diagnostics.Add("NPC TPLE " + catalog.NpcTplePath);
            result.Diagnostics.Add("Head TPLE " + request.HeadTplePath);
            result.Diagnostics.Add("Body TPLE " + request.BodyTplePath);
            if (writeHair) result.Diagnostics.Add("Hair TPLE " + request.HairTplePath);
            if (writeBeard) result.Diagnostics.Add("Beard TPLE " + request.BeardTplePath);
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

        static readonly string[] HairClasses =
        {
            "eCVisualMeshDynamic_PS", "gCItem_PS", "gCInteraction_PS", "eCIlluminated_PS"
        };
        const string HairStampHex = "239F51D46058084E85B5EB8E5FFABDBC00000000";
        const string BeardStampHex = "4549056B7D655D4E9E4F12818F42CFA400000000";

        static void AddEquipSlot(List<HumanNpcEquipSlot> slots, int slot, string guid)
        {
            if (string.IsNullOrWhiteSpace(guid)) return;
            slots.Add(new HumanNpcEquipSlot { Slot = slot, TemplateGuid = guid.Trim() });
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

        static bool TryReadHair(string path, out HumanNpcPart part)
        {
            part = null;
            TemplateFileReader.Document doc = TemplateFileReader.Read(path);
            if (!LayoutMatches(doc, HairClasses, out _))
                return false;
            string visual = FirstMeshVisual(doc);
            string stem = System.IO.Path.GetFileNameWithoutExtension(path);
            part = new HumanNpcPart
            {
                DisplayName = doc.EntityHeader.Name ?? stem,
                TemplatePath = path,
                TemplateName = doc.EntityHeader.Name ?? stem,
                Visual = visual,
                Guid = doc.EntityHeader.Guid ?? ""
            };
            return true;
        }

        static bool TryReadItem(string path, out HumanNpcItem item)
        {
            item = null;
            TemplateFileReader.Document doc;
            try { doc = TemplateFileReader.Read(path); }
            catch { return false; }
            TemplateFileReader.Header header = doc.EntityHeader;
            if (header == null || string.IsNullOrWhiteSpace(header.Name) || string.IsNullOrWhiteSpace(header.Guid))
                return false;
            int useType = 0;
            int category = 0;
            if (header.Properties != null)
            {
                for (int i = 0; i < header.Properties.Length; i++)
                {
                    TemplateFileReader.PropertyRow row = header.Properties[i];
                    if (row == null) continue;
                    if (row.Name == "UseType") int.TryParse(row.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out useType);
                    if (row.Name == "Category") int.TryParse(row.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out category);
                }
            }
            string visual = BestItemVisual(doc, header.Name);
            string named = MeshResource(doc, header, "ResourceFileName");
            if (named.Length > 0 && named.IndexOf("Banana", StringComparison.OrdinalIgnoreCase) < 0)
                visual = named;
            string icon = FirstIcon(doc);
            item = new HumanNpcItem
            {
                DisplayName = header.Name,
                TemplatePath = path,
                TemplateName = header.Name,
                Visual = visual,
                Icon = icon,
                Guid = header.Guid,
                UseType = useType,
                Category = category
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

        static string FirstMeshVisual(TemplateFileReader.Document doc)
        {
            return BestItemVisual(doc, "");
        }

        static void ReplaceArmorPacketVisuals(HumanNpcFactoryCatalog catalog, HumanNpcDressCatalog dress)
        {
            var byIcon = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var byBody = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (catalog != null && Directory.Exists(catalog.BodyDirectory))
            {
                foreach (string path in Directory.GetFiles(catalog.BodyDirectory, "HumanBodyParts_Body_*.tple"))
                {
                    TemplateFileReader.Document doc;
                    try { doc = TemplateFileReader.Read(path); }
                    catch { continue; }
                    TemplateFileReader.Header header = doc.EntityHeader;
                    if (header == null) continue;
                    string visual = FirstVisual(doc);
                    if (visual.Length == 0) continue;
                    string bodyName = header.Name ?? "";
                    if (bodyName.Length > 0 && !byBody.ContainsKey(bodyName))
                        byBody[bodyName] = visual;
                    string icon = FirstIcon(doc);
                    string leaf = System.IO.Path.GetFileName((icon ?? "").Replace('\\', '/'));
                    if (leaf.Length > 0 && !byIcon.ContainsKey(leaf))
                        byIcon[leaf] = visual;
                }
            }
            var armorBodies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["It_Armor_Ass_H"] = "Body_AssMage",
                ["It_Armor_Ass_L"] = "Body_AssNovice",
                ["It_Armor_Ass_M"] = "Body_AssWarrior",
                ["It_Armor_Druid"] = "Body_Druid",
                ["It_Armor_KDF"] = "Body_Firemage",
                ["It_Armor_KDW"] = "Body_Watermage",
                ["It_Armor_Leather"] = "Body_Leather",
                ["It_Armor_Merc_H"] = "Body_MercElite",
                ["It_Armor_Merc_L"] = "Body_Mercenary",
                ["It_Armor_Merc_M"] = "Body_Mercenary_02",
                ["It_Armor_Nom_H"] = "Body_NomadWarrior",
                ["It_Armor_Nom_L"] = "Body_NomadNovice",
                ["It_Armor_Nom_M"] = "Body_Nomad",
                ["It_Armor_Nrd_H"] = "Body_NrdElite",
                ["It_Armor_Nrd_L"] = "Body_NrdScout",
                ["It_Armor_Nrd_M"] = "Body_NrdWarrior",
                ["It_Armor_Paladin"] = "Body_Paladin",
                ["It_Armor_Peasant"] = "Body_Peasant",
                ["It_Armor_Ranger"] = "Body_Ranger",
                ["It_Armor_Reb_H"] = "Body_RebElite",
                ["It_Armor_Reb_L"] = "Body_RebBandit",
                ["It_Armor_Reb_M"] = "Body_RebBandit_02",
                ["It_Armor_Rhobar"] = "Body_King",
                ["It_Armor_RoyalGuard"] = "Body_KingGuard",
                ["It_Armor_Xardas"] = "Body_Xardas",
                ["It_Armor_Zuben"] = "Body_Zuben",
                ["It_Thorald_Armor"] = "Fat_Body_Smith"
            };
            foreach (HumanNpcItem item in dress.Items)
            {
                string name = item.TemplateName ?? "";
                bool armor = name.StartsWith("It_Armor_", StringComparison.OrdinalIgnoreCase)
                    || name.IndexOf("_Armor", StringComparison.OrdinalIgnoreCase) >= 0
                    || item.UseType == 114;
                if (!armor) continue;
                string worn = "";
                if (armorBodies.TryGetValue(name, out string bodyName))
                    byBody.TryGetValue(bodyName, out worn);
                if (string.IsNullOrEmpty(worn))
                {
                    string iconLeaf = System.IO.Path.GetFileName((item.Icon ?? "").Replace('\\', '/'));
                    if (iconLeaf.Length > 0)
                        byIcon.TryGetValue(iconLeaf, out worn);
                }
                if (!string.IsNullOrEmpty(worn))
                    item.Visual = worn;
            }
        }

        static void ReplaceMissingSpellVisuals(HumanNpcDressCatalog dress)
        {
            foreach (HumanNpcItem item in dress.Items)
            {
                if (!string.IsNullOrWhiteSpace(item.Visual)) continue;
                string name = item.TemplateName ?? "";
                if (name.StartsWith("It_Spell_", StringComparison.OrdinalIgnoreCase)
                    || name.IndexOf("Spell", StringComparison.OrdinalIgnoreCase) >= 0)
                    item.Visual = "G3_Item_Scroll_01.xcmsh";
            }
        }

        static bool IsSkillItem(HumanNpcItem item)
        {
            if (item == null) return false;
            if (item.Category == 10) return true;
            string name = item.TemplateName ?? "";
            string path = item.TemplatePath ?? "";
            return name.IndexOf("It_Perk", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Items_Skills", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string MeshResource(TemplateFileReader.Document doc, TemplateFileReader.Header header, string propertyName)
        {
            if (doc?.StringTable == null || header?.Properties == null) return "";
            for (int i = 0; i < header.Properties.Length; i++)
            {
                TemplateFileReader.PropertyRow row = header.Properties[i];
                if (row == null || row.Name != propertyName || row.RawData == null || row.RawData.Length < 2)
                    continue;
                int index = row.RawData[0] | (row.RawData[1] << 8);
                if (index <= 0 || index >= doc.StringTable.Length) return "";
                string value = doc.StringTable[index] ?? "";
                if (value.IndexOf(".xcmsh", StringComparison.OrdinalIgnoreCase) >= 0
                    || value.IndexOf(".FXA", StringComparison.OrdinalIgnoreCase) >= 0)
                    return value;
                return "";
            }
            return "";
        }

        static string BestItemVisual(TemplateFileReader.Document doc, string itemName)
        {
            if (doc?.StringTable == null) return "";
            var meshes = new List<string>();
            for (int i = 0; i < doc.StringTable.Length; i++)
            {
                string value = doc.StringTable[i] ?? "";
                if (value.IndexOf(".xcmsh", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (!meshes.Contains(value))
                    meshes.Add(value);
            }
            bool bananaItem = (itemName ?? "").IndexOf("Banana", StringComparison.OrdinalIgnoreCase) >= 0;
            string best = "";
            int bestScore = -1;
            for (int i = 0; i < meshes.Count; i++)
            {
                string mesh = meshes[i];
                bool banana = mesh.IndexOf("Banana", StringComparison.OrdinalIgnoreCase) >= 0;
                if (banana && !bananaItem)
                    continue;
                int score = VisualScore(mesh, itemName);
                if (score > bestScore)
                {
                    best = mesh;
                    bestScore = score;
                }
            }
            if (best.Length > 0)
                return best;
            string fxa = FirstVisual(doc);
            if (fxa.Length > 0)
                return fxa;
            if (bananaItem && meshes.Count > 0)
                return meshes[0];
            return "";
        }

        static int VisualScore(string mesh, string itemName)
        {
            if (string.IsNullOrWhiteSpace(itemName))
                return 0;
            string meshName = System.IO.Path.GetFileNameWithoutExtension(mesh.Replace('\\', '/'));
            int score = 0;
            string[] tokens = itemName.Split(new[] { '_', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (token.Length < 3) continue;
                if (token.Equals("It", StringComparison.OrdinalIgnoreCase)) continue;
                if (meshName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    score += token.Length;
            }
            return score;
        }

        static string FirstIcon(TemplateFileReader.Document doc)
        {
            if (doc?.StringTable == null) return "";
            string fallback = "";
            for (int i = 0; i < doc.StringTable.Length; i++)
            {
                string value = doc.StringTable[i] ?? "";
                bool icon = value.IndexOf(".tga", StringComparison.OrdinalIgnoreCase) >= 0
                    || value.IndexOf(".ximg", StringComparison.OrdinalIgnoreCase) >= 0
                    || value.IndexOf(".dds", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!icon) continue;
                string leaf = System.IO.Path.GetFileName(value.Replace('\\', '/'));
                if (leaf.StartsWith("IT_", StringComparison.OrdinalIgnoreCase))
                    return value;
                if (fallback.Length == 0)
                    fallback = value;
            }
            return fallback;
        }
    }
}
