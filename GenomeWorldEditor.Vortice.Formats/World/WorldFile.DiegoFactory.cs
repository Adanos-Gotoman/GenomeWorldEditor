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
        /// Measured original Diego/Stand/Head/Body sources. The later one-button UI
        /// supplies only a data root; seeds, TPLEs and child objects stay internal.
        /// </summary>
        public sealed class DiegoFactoryCatalog
        {
            public string DataRoot = @"D:\Data\Data";

            public string DiegoTplePath => System.IO.Path.Combine(DataRoot, "Templates", "NPC", "Welt_Charaktere", "Vier_Freunde_Diego.tple");
            public string StandTplePath => System.IO.Path.Combine(DataRoot, "Templates", "Navigation", "Navigation", "Nav_Freepoints_Stand.tple");
            public string HeadTplePath => System.IO.Path.Combine(DataRoot, "Templates", "NPC", "__Master_Humans", "HumanBodyParts__Heros_Head_Diego.tple");
            public string BodyTplePath => System.IO.Path.Combine(DataRoot, "Templates", "NPC", "__Master_Humans", "HumanBodyParts_Body_Body_Out_Novice_02.tple");
            public string PaladinSeedPath => System.IO.Path.Combine(DataRoot, "Projects_compiled", "G3_World_01", "Myrtana", "Vangard_City", "G3_Myrtana_01_Vangard_NPC_01", "G3_Myrtana_01_Vangard_NPC_01.lrentdat");
            public string SysDynSeedPath => System.IO.Path.Combine(DataRoot, "Projects_compiled", "G3_World_01", "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}", "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat");
        }

        public sealed class DiegoBundleResult
        {
            public bool Success;
            public string Error = "";
            public readonly List<string> Diagnostics = new List<string>();
            public int DiegoIndex = -1;
            public int StandIndex = -1;
            public int HeadIndex = -1;
            public int BodyIndex = -1;
            public byte[] DiegoGuid = Array.Empty<byte>();
            public byte[] StandGuid = Array.Empty<byte>();
            public byte[] HeadGuid = Array.Empty<byte>();
            public byte[] BodyGuid = Array.Empty<byte>();
        }

        static readonly string[] DiegoNpcClasses =
        {
            "gCNavigation_PS", "eCRigidBody_PS", "eCCollisionShape_PS", "gCCharacterMovement_PS",
            "gCNPC_PS", "gCInventory_PS", "gCScriptRoutine_PS", "gCInteraction_PS",
            "gCDamage_PS", "gCDamageReceiver_PS", "gCFocus_PS", "gCDialog_PS",
            "eCIlluminated_PS", "gCParty_PS", "gCEffect_PS", "eCVisualAnimation_PS"
        };

        static readonly string[] StandClasses = { "gCAIHelper_FreePoint_PS", "gCInteraction_PS" };
        static readonly string[] BodyPartClasses = { "gCItem_PS", "gCInteraction_PS", "eCVisualAnimation_PS" };

        const string PaladinStampHex = "8DC4D83E7F43C6488D13B2A08B1A2CC400000000";
        const string StandStampHex = "8B5872C18FD4F24BBA2EA6BA8BC3C4C900000000";
        const string HeadStampHex = "E2B57C4F8F3A0B40B4D4F3B76171341400000000";
        const string BodyStampHex = "26BF147E4688B546977F6C6F377EC31C00000000";

        /// <summary>
        /// Create Diego + Stand + Head + Body in an existing Dynamic document.
        /// On failure the destination WorldFile is left unchanged.
        /// </summary>
        public static bool TryCreateDiegoBundle(
            WorldFile destination,
            DiegoFactoryCatalog catalog,
            float[] worldMatrix,
            out DiegoBundleResult result)
        {
            result = new DiegoBundleResult();
            if (destination == null || !destination.IsLrent)
            {
                result.Error = "Destination must be an opened Dynamic LRENTDAT document.";
                return false;
            }
            if (catalog == null || string.IsNullOrWhiteSpace(catalog.DataRoot))
            {
                result.Error = "Diego factory catalog is missing.";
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
            try
            {
                snapshot = destination.Bytes();
            }
            catch (Exception ex)
            {
                result.Error = "Destination snapshot failed: " + ex.Message;
                return false;
            }

            WorldFile work;
            try
            {
                work = Open(snapshot, destination.Path ?? "");
            }
            catch (Exception ex)
            {
                result.Error = "Destination snapshot could not be reopened: " + ex.Message;
                return false;
            }

            if (!TryCreateDiegoBundleOnWorkingCopy(work, catalog, worldMatrix, result))
            {
                result.Success = false;
                return false;
            }

            AdoptWorldState(destination, work);
            result.Success = true;
            result.Error = "";
            return true;
        }

        /// <summary>
        /// Create the Diego bundle in an existing Dynamic layer file. The file is
        /// replaced only after the complete bundle serializes successfully.
        /// </summary>
        public static bool TryCreateDiegoBundle(
            string destinationPath,
            DiegoFactoryCatalog catalog,
            float[] worldMatrix,
            out DiegoBundleResult result)
        {
            result = new DiegoBundleResult();
            if (string.IsNullOrWhiteSpace(destinationPath) || !File.Exists(destinationPath))
            {
                result.Error = "Destination Dynamic layer file is missing.";
                return false;
            }

            byte[] original;
            try
            {
                original = File.ReadAllBytes(destinationPath);
            }
            catch (Exception ex)
            {
                result.Error = "Destination file could not be read: " + ex.Message;
                return false;
            }

            WorldFile destination;
            try
            {
                destination = Open(original, destinationPath);
            }
            catch (Exception ex)
            {
                result.Error = "Destination file could not be opened: " + ex.Message;
                return false;
            }

            if (!TryCreateDiegoBundle(destination, catalog, worldMatrix, out result))
                return false;

            byte[] written;
            try
            {
                written = destination.Bytes();
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Error = "Created bundle could not be serialized: " + ex.Message;
                return false;
            }

            string tempPath = destinationPath + ".gwe-diego.tmp";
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

        static bool TryCreateDiegoBundleOnWorkingCopy(
            WorldFile work,
            DiegoFactoryCatalog catalog,
            float[] worldMatrix,
            DiegoBundleResult result)
        {
            string[] required =
            {
                catalog.DiegoTplePath, catalog.StandTplePath, catalog.HeadTplePath, catalog.BodyTplePath,
                catalog.PaladinSeedPath, catalog.SysDynSeedPath
            };
            for (int i = 0; i < required.Length; i++)
            {
                if (!File.Exists(required[i]))
                {
                    result.Error = "Measured Diego factory source is missing: " + required[i];
                    return false;
                }
            }

            TemplateFileReader.Document diegoTple;
            TemplateFileReader.Document standTple;
            TemplateFileReader.Document headTple;
            TemplateFileReader.Document bodyTple;
            WorldFile paladinSeed;
            WorldFile sysDynSeed;
            try
            {
                diegoTple = TemplateFileReader.Read(catalog.DiegoTplePath);
                standTple = TemplateFileReader.Read(catalog.StandTplePath);
                headTple = TemplateFileReader.Read(catalog.HeadTplePath);
                bodyTple = TemplateFileReader.Read(catalog.BodyTplePath);
                paladinSeed = Open(File.ReadAllBytes(catalog.PaladinSeedPath), catalog.PaladinSeedPath);
                sysDynSeed = Open(File.ReadAllBytes(catalog.SysDynSeedPath), catalog.SysDynSeedPath);
            }
            catch (Exception ex)
            {
                result.Error = "Measured Diego factory source could not be opened: " + ex.Message;
                return false;
            }

            if (!HeaderMatches(diegoTple, "AF238290D40B354793440B9BD0F5144800000000", DiegoNpcClasses, out string diegoHeaderError))
            {
                result.Error = diegoHeaderError;
                return false;
            }
            if (!HeaderMatches(standTple, StandStampHex, StandClasses, out string standHeaderError))
            {
                result.Error = standHeaderError;
                return false;
            }
            if (!HeaderMatches(headTple, HeadStampHex, BodyPartClasses, out string headHeaderError))
            {
                result.Error = headHeaderError;
                return false;
            }
            if (!HeaderMatches(bodyTple, BodyStampHex, BodyPartClasses, out string bodyHeaderError))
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
                result.Error = "Measured Dynamic seed record was not found for Diego, Stand, Head or Body.";
                return false;
            }

            var used = CollectGuids(work);
            byte[] diegoGuid = NewUniqueGuid(used);
            byte[] standGuid = NewUniqueGuid(used);
            byte[] headGuid = NewUniqueGuid(used);
            byte[] bodyGuid = NewUniqueGuid(used);
            if (diegoGuid == null || standGuid == null || headGuid == null || bodyGuid == null)
            {
                result.Error = "Could not generate four unique bundle GUIDs.";
                return false;
            }

            float[] diegoMatrix = (float[])worldMatrix.Clone();
            float[] standMatrix = (float[])worldMatrix.Clone();
            standMatrix[14] -= 10f;
            float[] childMatrix = (float[])worldMatrix.Clone();

            if (!work.TryAppendDynamicEntityFromTemplate(
                    paladinSeed, paladinIndex, diegoTple, "Diego", diegoGuid, diegoMatrix,
                    out int diegoIndex, out string diegoError))
            {
                result.Error = "Diego append failed: " + diegoError;
                return false;
            }
            if (!work.TryAppendDynamicEntityFromTemplate(
                    sysDynSeed, standSeedIndex, standTple, "Stand", standGuid, standMatrix,
                    out int standIndex, out string standError))
            {
                result.Error = "Stand append failed: " + standError;
                return false;
            }
            if (!work.TryAppendDynamicEntityFromTemplate(
                    sysDynSeed, headSeedIndex, headTple, "Head_Diego", headGuid, childMatrix,
                    out int headIndex, out string headError))
            {
                result.Error = "Head append failed: " + headError;
                return false;
            }
            if (!work.TryAppendDynamicEntityFromTemplate(
                    sysDynSeed, bodySeedIndex, bodyTple, "Body_Out_Novice_02", bodyGuid, childMatrix,
                    out int bodyIndex, out string bodyError))
            {
                result.Error = "Body append failed: " + bodyError;
                return false;
            }

            if (!work.TryRemapDiegoNavigationToStand(diegoIndex, standGuid, out string remapError))
            {
                result.Error = remapError;
                return false;
            }
            if (!work.TryWriteInteractionOwner(headIndex, diegoGuid, out string headOwnerError))
            {
                result.Error = "Head Owner write failed: " + headOwnerError;
                return false;
            }
            if (!work.TryWriteInteractionOwner(bodyIndex, diegoGuid, out string bodyOwnerError))
            {
                result.Error = "Body Owner write failed: " + bodyOwnerError;
                return false;
            }

            int rootIndex = work.FindRootEntityIndex();
            if (rootIndex >= 0)
            {
                work.Links.Add(new int[] { rootIndex, diegoIndex });
                work.Links.Add(new int[] { rootIndex, standIndex });
                work.WriteChildLocal(diegoIndex, rootIndex);
                work.WriteChildLocal(standIndex, rootIndex);
            }
            work.Links.Add(new int[] { diegoIndex, headIndex });
            work.Links.Add(new int[] { diegoIndex, bodyIndex });
            work.WriteChildLocal(headIndex, diegoIndex);
            work.WriteChildLocal(bodyIndex, diegoIndex);
            work.Dirty = true;

            result.DiegoIndex = diegoIndex;
            result.StandIndex = standIndex;
            result.HeadIndex = headIndex;
            result.BodyIndex = bodyIndex;
            result.DiegoGuid = (byte[])diegoGuid.Clone();
            result.StandGuid = (byte[])standGuid.Clone();
            result.HeadGuid = (byte[])headGuid.Clone();
            result.BodyGuid = (byte[])bodyGuid.Clone();
            result.Diagnostics.Add("Diego TPLE " + catalog.DiegoTplePath);
            result.Diagnostics.Add("Stand TPLE " + catalog.StandTplePath);
            result.Diagnostics.Add("Head TPLE " + catalog.HeadTplePath);
            result.Diagnostics.Add("Body TPLE " + catalog.BodyTplePath);
            result.Diagnostics.Add("Paladin seed index " + paladinIndex.ToString(CultureInfo.InvariantCulture));
            result.Diagnostics.Add("Stand seed index " + standSeedIndex.ToString(CultureInfo.InvariantCulture));
            result.Diagnostics.Add("Head seed index " + headSeedIndex.ToString(CultureInfo.InvariantCulture));
            result.Diagnostics.Add("Body seed index " + bodySeedIndex.ToString(CultureInfo.InvariantCulture));
            result.Diagnostics.Add(rootIndex >= 0
                ? "Diego and Stand parented to RootEntity index " + rootIndex.ToString(CultureInfo.InvariantCulture)
                : "Destination has no RootEntity; Diego and Stand remain roots.");
            result.Diagnostics.Add("Stand placed at requested transform with Z-10.");
            return true;
        }

        static bool HeaderMatches(
            TemplateFileReader.Document template,
            string stampHex,
            string[] classes,
            out string error)
        {
            error = "";
            TemplateFileReader.Header header = template?.EntityHeader;
            if (header == null)
            {
                error = "TPLE has no entity header: " + (template?.Path ?? "");
                return false;
            }
            if (!string.Equals(header.Guid, stampHex, StringComparison.OrdinalIgnoreCase))
            {
                error = "TPLE entity GUID does not match the measured stamp: " + (template.Path ?? "");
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

        static int FindMeasuredSeed(WorldFile file, string stampHex, string[] classes)
        {
            if (file == null || string.IsNullOrEmpty(stampHex) || classes == null) return -1;
            byte[] stamp;
            try { stamp = Convert.FromHexString(stampHex); }
            catch (FormatException) { return -1; }
            if (stamp.Length != 20) return -1;

            for (int i = 0; i < file.Ents.Count; i++)
            {
                if (i >= file.Deleted.Count || file.Deleted[i]) continue;
                Entity entity = file.Ents[i];
                if (entity == null || !entity.HasEntityCreatorStamp || entity.EntityCreatorStamp == null
                    || entity.EntityCreatorStamp.Length < 20)
                    continue;
                if (!ByteArraysEqual(entity.EntityCreatorStamp, stamp)) continue;
                if (entity.Classes == null || entity.Classes.Count != classes.Length) continue;
                bool same = true;
                for (int c = 0; c < classes.Length; c++)
                {
                    if (!string.Equals(entity.Classes[c], classes[c], StringComparison.Ordinal))
                    {
                        same = false;
                        break;
                    }
                }
                if (same) return i;
            }
            return -1;
        }

        static HashSet<string> CollectGuids(WorldFile file)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (file?.Ents == null) return used;
            for (int i = 0; i < file.Ents.Count; i++)
            {
                byte[] guid = file.Ents[i]?.Guid;
                if (guid != null && guid.Length == 16)
                    used.Add(Convert.ToHexString(guid));
            }
            return used;
        }

        static byte[] NewUniqueGuid(HashSet<string> used)
        {
            for (int attempt = 0; attempt < 64; attempt++)
            {
                byte[] guid = Guid.NewGuid().ToByteArray();
                bool nonzero = false;
                for (int i = 0; i < guid.Length; i++)
                    nonzero |= guid[i] != 0;
                if (!nonzero) continue;
                string hex = Convert.ToHexString(guid);
                if (used.Add(hex)) return guid;
            }
            return null;
        }

        bool TryRemapDiegoNavigationToStand(int diegoIndex, byte[] standGuid, out string error)
        {
            error = "";
            if (diegoIndex < 0 || diegoIndex >= Ents.Count || diegoIndex >= Raw.Count
                || standGuid == null || standGuid.Length != 16)
            {
                error = "Diego navigation remap received an invalid entity or Stand GUID.";
                return false;
            }

            byte[] raw = Raw[diegoIndex];
            Entity entity = Ents[diegoIndex];
            if (raw == null || entity == null || !entity.Span.Valid)
            {
                error = "Diego record is missing a valid raw span.";
                return false;
            }

            int remapped = 0;
            if (!WalkClassProperties(raw, entity, (className, fieldName, typeName, payload, size) =>
            {
                if (!string.Equals(className, "gCNavigation_PS", StringComparison.Ordinal))
                    return true;
                if (string.Equals(fieldName, "WorkingPoint", StringComparison.Ordinal)
                    || string.Equals(fieldName, "RelaxingPoint", StringComparison.Ordinal)
                    || string.Equals(fieldName, "SleepingPoint", StringComparison.Ordinal))
                {
                    if (!string.Equals(typeName, "bCPropertyID", StringComparison.Ordinal) || size != 20)
                        return false;
                    Buffer.BlockCopy(standGuid, 0, raw, payload, 16);
                    remapped++;
                    return true;
                }
                if (string.Equals(fieldName, "WorkingPoints", StringComparison.Ordinal)
                    || string.Equals(fieldName, "RelaxingPoints", StringComparison.Ordinal)
                    || string.Equals(fieldName, "SleepingPoints", StringComparison.Ordinal))
                {
                    if (!string.Equals(typeName, "bTValArray<class bCPropertyID>", StringComparison.Ordinal)
                        || size < 5 || raw[payload] != 1)
                        return false;
                    int count = ReadI32(raw, payload + 1);
                    if (count < 0 || 5L + count * 20L != size)
                        return false;
                    for (int i = 0; i < count; i++)
                    {
                        Buffer.BlockCopy(standGuid, 0, raw, payload + 5 + i * 20, 16);
                        remapped++;
                    }
                    return true;
                }
                return true;
            }, out error))
            {
                if (string.IsNullOrEmpty(error))
                    error = "Diego navigation PropertyID remap failed.";
                return false;
            }

            if (remapped < 6)
            {
                error = "Diego navigation remap did not find the measured Working/Relaxing/Sleeping PropertyIDs.";
                return false;
            }
            return true;
        }

        bool TryWriteInteractionOwner(int entityIndex, byte[] ownerGuid, out string error)
        {
            error = "";
            if (entityIndex < 0 || entityIndex >= Ents.Count || entityIndex >= Raw.Count
                || ownerGuid == null || ownerGuid.Length != 16)
            {
                error = "Owner write received an invalid entity or GUID.";
                return false;
            }

            byte[] raw = Raw[entityIndex];
            Entity entity = Ents[entityIndex];
            int payload = -1;
            int size = -1;
            int sizeOffset = -1;
            int classSizeOffset = -1;
            int classSize = -1;
            if (!WalkClassProperties(raw, entity, (className, fieldName, typeName, fieldPayload, fieldSize, fieldSizeOffset, currentClassSizeOffset, currentClassSize) =>
            {
                if (string.Equals(className, "gCInteraction_PS", StringComparison.Ordinal)
                    && string.Equals(fieldName, "Owner", StringComparison.Ordinal))
                {
                    if (!string.Equals(typeName, "eCEntityProxy", StringComparison.Ordinal))
                        return false;
                    payload = fieldPayload;
                    size = fieldSize;
                    sizeOffset = fieldSizeOffset;
                    classSizeOffset = currentClassSizeOffset;
                    classSize = currentClassSize;
                }
                return true;
            }, out error))
            {
                if (string.IsNullOrEmpty(error))
                    error = "Owner field walk failed.";
                return false;
            }
            if (payload < 0)
            {
                error = "gCInteraction_PS.Owner was not found.";
                return false;
            }

            byte[] proxy = new byte[23];
            proxy[0] = 0x01;
            proxy[1] = 0x00;
            proxy[2] = 0x01;
            Buffer.BlockCopy(ownerGuid, 0, proxy, 3, 16);

            if (size == 23)
            {
                Buffer.BlockCopy(proxy, 0, raw, payload, 23);
                return true;
            }
            if (size != 3 || raw[payload] != 0x01 || raw[payload + 1] != 0x00 || raw[payload + 2] != 0x00)
            {
                error = "Owner payload is not the measured empty or 23-byte entity proxy.";
                return false;
            }

            int insertAt = payload + 3;
            byte[] expanded = new byte[raw.Length + 20];
            Buffer.BlockCopy(raw, 0, expanded, 0, insertAt);
            Buffer.BlockCopy(proxy, 0, expanded, payload, 23);
            Buffer.BlockCopy(raw, insertAt, expanded, insertAt + 20, raw.Length - insertAt);
            WriteI32Bytes(expanded, sizeOffset, 23);
            WriteI32Bytes(expanded, classSizeOffset, classSize + 20);
            Raw[entityIndex] = expanded;
            entity.Span.End = entity.Span.Start + expanded.Length;
            return true;
        }

        delegate bool ClassPropertyVisitor(string className, string fieldName, string typeName, int payload, int size);
        delegate bool ClassPropertyVisitorEx(
            string className, string fieldName, string typeName, int payload, int size,
            int sizeOffset, int classSizeOffset, int classSize);

        bool WalkClassProperties(byte[] raw, Entity entity, ClassPropertyVisitor visitor, out string error)
        {
            return WalkClassProperties(raw, entity, (className, fieldName, typeName, payload, size, sizeOffset, classSizeOffset, classSize) =>
                visitor(className, fieldName, typeName, payload, size), out error);
        }

        bool WalkClassProperties(byte[] raw, Entity entity, ClassPropertyVisitorEx visitor, out string error)
        {
            error = "";
            if (raw == null || entity == null || !entity.Span.Valid || visitor == null)
            {
                error = "Class walk received an invalid record.";
                return false;
            }
            int mOff = entity.Span.Matrix - entity.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length)
            {
                error = "Class walk matrix/class offsets are invalid.";
                return false;
            }
            int classCount = ReadI32(raw, p);
            p += 4;
            if (classCount < 0 || classCount > 2000)
            {
                error = "Class walk found an invalid class count.";
                return false;
            }
            for (int ci = 0; ci < classCount; ci++)
            {
                if (p + 10 > raw.Length)
                {
                    error = "Class walk truncated before class header.";
                    return false;
                }
                p += 8;
                string className = StrAt(raw, ref p);
                if (p + 11 > raw.Length)
                {
                    error = "Class walk truncated after class name.";
                    return false;
                }
                p += 5;
                p += 2;
                if (p + 4 > raw.Length)
                {
                    error = "Class walk truncated before class size.";
                    return false;
                }
                int classSizeOffset = p;
                int classSize = ReadI32(raw, p);
                p += 4;
                int end = p + classSize;
                if (classSize < 0 || end < p || end > raw.Length)
                {
                    error = "Class walk class size is out of range.";
                    return false;
                }
                if (p + 6 > raw.Length)
                {
                    error = "Class walk truncated before property count.";
                    return false;
                }
                p += 2;
                int propCount = ReadI32(raw, p);
                p += 4;
                if (propCount < 0 || propCount > 4000)
                {
                    error = "Class walk found an invalid property count.";
                    return false;
                }
                for (int pi = 0; pi < propCount; pi++)
                {
                    if (p + 10 > raw.Length || p > end)
                    {
                        error = "Class walk truncated before property header.";
                        return false;
                    }
                    string fieldName = StrAt(raw, ref p);
                    string typeName = StrAt(raw, ref p);
                    if (p + 6 > raw.Length)
                    {
                        error = "Class walk truncated before property size.";
                        return false;
                    }
                    p += 2;
                    int sizeOffset = p;
                    int size = ReadI32(raw, p);
                    p += 4;
                    if (size < 0 || p + size > end)
                    {
                        error = "Class walk property size is out of range.";
                        return false;
                    }
                    if (!visitor(className ?? "", fieldName ?? "", typeName ?? "", p, size, sizeOffset, classSizeOffset, classSize))
                    {
                        error = "Class walk visitor rejected " + className + "." + fieldName + ".";
                        return false;
                    }
                    p += size;
                }
                p = end;
                if (p + 4 > raw.Length || ReadU32(raw, p) != 0xDEADC0DEu)
                {
                    error = "Class walk missing DEADC0DE after " + className + ".";
                    return false;
                }
                p += 4;
            }
            return true;
        }

        int FindRootEntityIndex()
        {
            for (int i = 0; i < Ents.Count; i++)
            {
                if (i < Deleted.Count && Deleted[i]) continue;
                if (string.Equals(Ents[i]?.Name, "RootEntity", StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        static void WriteI32Bytes(byte[] raw, int offset, int value)
        {
            raw[offset] = (byte)(value & 0xFF);
            raw[offset + 1] = (byte)((value >> 8) & 0xFF);
            raw[offset + 2] = (byte)((value >> 16) & 0xFF);
            raw[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        static void AdoptWorldState(WorldFile destination, WorldFile source)
        {
            destination.Src = source.Src;
            destination.Ents = source.Ents;
            destination.Raw = source.Raw;
            destination.Deleted = source.Deleted;
            destination.Links = source.Links;
            destination.Table = source.Table;
            destination.StrIdx = source.StrIdx;
            destination.CountOff = source.CountOff;
            destination.LinksBeg = source.LinksBeg;
            destination.LinksEnd = source.LinksEnd;
            destination.Dirty = source.Dirty;
            destination.TableChanged = source.TableChanged;
            destination.OrigRoot = source.OrigRoot;
            destination.IsLrent = source.IsLrent;
            destination.Path = source.Path;
        }
    }
}
