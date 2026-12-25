using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    public sealed partial class WorldFile
    {
        public enum FieldValueKind
        {
            Unknown, Boolean, Float32, SignedInteger, UnsignedInteger,
            StringTableReference, Enumeration, EntityProxy, TemplateEntityProxy,
            VectorOrStruct, PropertyId, PropertyIdArray, VectorArray, OpaqueBytes
        }

        /// <summary>One property on one property set. RawData is always the exact serialized payload.</summary>
        public sealed class Field
        {
            public int DataOffset, DataSize;
            public string Name = "";
            public string Type = "";
            public string Text = "";
            public FieldValueKind ValueKind;
            public byte[] RawData = Array.Empty<byte>();
            public EntityProxyReference ProxyReference;
            public EntityProxyArray ProxyArray;
            public long? SignedValue;
            public ulong? UnsignedValue;
            public float? FloatValue;
            public bool? BooleanValue;
            public int? EnumValue;
            public byte[] PropertyIdGuid = Array.Empty<byte>();
            public byte[] PropertyIdOpaqueTail = Array.Empty<byte>();
            public string PropertyIdGuidHex = "";
            public readonly List<string> PropertyIdArrayGuidHex = new List<string>();
            public readonly List<string> VectorArrayValues = new List<string>();
        }

        /// <summary>One property set on eCEntity. The ordered list of these is what the entity is.</summary>
        public sealed class ClassBody
        {
            public string Name = "";
            public readonly List<Field> Fields = new List<Field>();
        }

        /// <summary>
        /// eCEntity as the file stores it: name, guid, the link parent, the creator stamp, and each property set.
        /// A root has no link parent. The sector folder is that parent, and the caller knows the file.
        /// </summary>
        public sealed class EntityBody
        {
            public string Name = "";
            public byte[] Guid = new byte[16];
            public byte[] ParentGuid = new byte[16];
            public string ParentName = "";
            public bool HasEntityParent;
            public bool HasCreator;
            public byte[] Creator = new byte[20];
            public bool HasEntityCreatorStamp;
            public int LrentEntityVersion;
            public int DynamicEntityVersion;
            public byte[] EntityCreatorStamp = new byte[20];
            public bool HasOuterCreatorFlag;
            public bool HasOuterCreatorStamp;
            public byte[] OuterCreatorStamp = new byte[20];
            public bool DisablePatch;
            public readonly List<ClassBody> Classes = new List<ClassBody>();
        }

        /// <summary>
        /// Validated TPLE-derived input used by the measured-seed Dynamic LRENTDAT record appender.
        /// It is not itself an on-disk record.
        /// </summary>
        public sealed class PreparedDynamicEntity
        {
            public string Name = "";
            public byte[] Guid = Array.Empty<byte>();
            public int NameStringIndex = -1;
            public float[] WorldMatrix = Array.Empty<float>();
            public string TemplateName = "";
            public string TemplateGuid = "";
            // Exact 20-byte identity from the non-helper TPLE header. DEC-38 measured that
            // native SetCreator copies the template PropertyID into the optional Dynamic stamp;
            // this is retained as provenance, not a decision to emit a stamp for every instance.
            public byte[] TemplateCreatorStamp = Array.Empty<byte>();
            // Template-authored defaults retained as evidence for the eventual common-body builder.
            // These are not asserted to map 1:1 to serialized eCEntity fields yet.
            public float[] TemplateLocalMatrix = Array.Empty<float>();
            public bool TemplateEnabled;
            public bool TemplateRenderingEnabled;
            public bool TemplateProcessingDisabled;
            public bool TemplateDeactivationEnabled;
            public bool TemplatePickable;
            public bool TemplateCollisionEnabled;
            public float TemplateRenderAlpha;
            public int TemplateInsertType;
            public int TemplateLastRenderPriority;
            public List<ConvertedTemplatePropertySet> PropertySets = new List<ConvertedTemplatePropertySet>();
        }

        /// <summary>
        /// Prepare identity, transform and converted TPLE classes as one validated in-memory object.
        /// No WorldFile is mutated and no LRENTDAT envelope/common-body bytes are synthesized.
        /// </summary>
        public static bool TryPrepareDynamicEntity(
            TemplateFileReader.Document template,
            string instanceName,
            byte[] guid16,
            float[] worldMatrix,
            Func<int, int> mapStringIndex,
            out PreparedDynamicEntity prepared)
        {
            prepared = null;
            if (template == null || string.IsNullOrWhiteSpace(instanceName)
                || guid16 == null || guid16.Length != 16
                || worldMatrix == null || worldMatrix.Length != 16
                || mapStringIndex == null)
                return false;

            bool hasNonZeroGuidByte = false;
            for (int i = 0; i < guid16.Length; i++)
                hasNonZeroGuidByte |= guid16[i] != 0;
            if (!hasNonZeroGuidByte)
                return false;

            for (int i = 0; i < worldMatrix.Length; i++)
                if (float.IsNaN(worldMatrix[i]) || float.IsInfinity(worldMatrix[i]))
                    return false;

            TemplateFileReader.Header header = template.EntityHeader;
            if (header == null || header.PropertySetData == null || header.PropertySetData.Length == 0)
                return false;

            if (!TryConvertTemplatePropertySets(
                header.PropertySetData, template.StringTable, mapStringIndex, out var propertySets))
                return false;
            for (int i = 0; i < propertySets.Count; i++)
                if (propertySets[i]?.ClassBlock == null || propertySets[i].ClassBlock.Length == 0)
                    return false;

            prepared = new PreparedDynamicEntity
            {
                Name = instanceName,
                Guid = (byte[])guid16.Clone(),
                WorldMatrix = (float[])worldMatrix.Clone(),
                TemplateName = header.Name ?? "",
                TemplateGuid = header.Guid ?? "",
                TemplateCreatorStamp = TryDecodeTemplateIdentity(header.Guid, out var templateCreatorStamp)
                    ? templateCreatorStamp : Array.Empty<byte>(),
                TemplateLocalMatrix = header.LocalMatrix == null ? Array.Empty<float>() : (float[])header.LocalMatrix.Clone(),
                TemplateEnabled = header.Enabled,
                TemplateRenderingEnabled = header.RenderingEnabled,
                TemplateProcessingDisabled = header.ProcessingDisabled,
                TemplateDeactivationEnabled = header.DeactivationEnabled,
                TemplatePickable = header.Pickable,
                TemplateCollisionEnabled = header.CollisionEnabled,
                TemplateRenderAlpha = header.RenderAlpha,
                TemplateInsertType = header.InsertType,
                TemplateLastRenderPriority = header.LastRenderPriority,
                PropertySets = propertySets
            };
            return true;
        }

        /// <summary>
        /// Prepare a Dynamic Entity against a destination .lrentdat document. String-table additions
        /// are staged and committed only after every Property Set has converted successfully.
        /// This still does not serialize or append an entity record.
        /// </summary>
        public static bool TryPrepareDynamicEntity(
            WorldFile destination,
            TemplateFileReader.Document template,
            string instanceName,
            byte[] guid16,
            float[] worldMatrix,
            out PreparedDynamicEntity prepared)
        {
            prepared = null;
            if (destination == null || !destination.IsLrent || template == null
                || template.StringTable == null || guid16 == null || guid16.Length != 16)
                return false;

            // A new instance must not reuse an identity already present in this document.
            // Check before conversion/string-table staging so rejection is side-effect free.
            for (int entityIndex = 0; entityIndex < destination.Ents.Count; entityIndex++)
            {
                byte[] existingGuid = destination.Ents[entityIndex]?.Guid;
                if (existingGuid != null && existingGuid.Length == 16
                    && ByteArraysEqual(existingGuid, guid16))
                    return false;
            }

            var stagedIndices = new Dictionary<string, int>(StringComparer.Ordinal);
            var stagedStrings = new List<string>();

            int MapStringValue(string value)
            {
                value ??= "";
                if (Encoding.Latin1.GetByteCount(value) > ushort.MaxValue)
                    return -1;
                if (destination.StrIdx.TryGetValue(value, out int existing))
                    return existing;
                if (stagedIndices.TryGetValue(value, out int staged))
                    return staged;

                int next = destination.Table.Count + stagedStrings.Count;
                if (next >= 65535)
                    return -1;

                stagedStrings.Add(value);
                stagedIndices[value] = next;
                return next;
            }

            int MapSourceIndex(int sourceIndex)
            {
                if (sourceIndex < 0 || sourceIndex >= template.StringTable.Length)
                    return -1;
                return MapStringValue(template.StringTable[sourceIndex] ?? "");
            }

            if (!TryPrepareDynamicEntity(
                template, instanceName, guid16, worldMatrix, MapSourceIndex, out prepared))
                return false;

            int nameStringIndex = MapStringValue(instanceName);
            if (nameStringIndex < 0)
            {
                prepared = null;
                return false;
            }
            prepared.NameStringIndex = nameStringIndex;

            // Preflight the complete commit before mutating the destination. Verify that every
            // existing table entry is represented by a valid first-occurrence index and that each
            // staged string still owns its predicted append index.
            if (destination.Table.Count + stagedStrings.Count > 65535)
            {
                prepared = null;
                return false;
            }

            for (int i = 0; i < destination.Table.Count; i++)
            {
                string value = destination.Table[i] ?? "";
                if (!destination.StrIdx.TryGetValue(value, out int indexed)
                    || indexed < 0 || indexed > i
                    || !string.Equals(destination.Table[indexed], value, StringComparison.Ordinal))
                {
                    prepared = null;
                    return false;
                }
            }

            for (int i = 0; i < stagedStrings.Count; i++)
            {
                string value = stagedStrings[i];
                if (destination.StrIdx.ContainsKey(value)
                    || !stagedIndices.TryGetValue(value, out int predicted)
                    || predicted != destination.Table.Count + i)
                {
                    prepared = null;
                    return false;
                }
            }

            // The complete append is now known to be valid. Add directly so no per-item
            // Intern failure can leave a partially committed table.
            for (int i = 0; i < stagedStrings.Count; i++)
            {
                string value = stagedStrings[i];
                int index = destination.Table.Count;
                destination.Table.Add(value);
                destination.StrIdx.Add(value, index);
            }
            if (stagedStrings.Count > 0)
                destination.TableChanged = true;

            return true;
        }

        /// <summary>
        /// Append a Dynamic Entity using an existing same-document record as the measured
        /// common-envelope seed and the TPLE's converted Property Sets as the entity body.
        /// The seed must have the exact same ordered Property Set names as the TPLE.
        /// Unknown common-envelope fields are preserved from the seed; this is intentionally
        /// not a general-purpose serializer for arbitrary TPLE layouts.
        /// </summary>
        public bool TryAppendDynamicEntityFromTemplate(
            int seedIndex,
            TemplateFileReader.Document template,
            string instanceName,
            byte[] guid16,
            float[] worldMatrix,
            out int entityIndex,
            out string error)
        {
            return TryAppendDynamicEntityFromTemplate(this, seedIndex, template, instanceName,
                guid16, worldMatrix, out entityIndex, out error);
        }

        /// <summary>
        /// Append into this destination using a seed record from a separate measured LRENTDAT.
        /// When the seed is external, the new record is emitted as a root with world == local transform.
        /// </summary>
        public bool TryAppendDynamicEntityFromTemplate(
            WorldFile seedFile,
            int seedIndex,
            TemplateFileReader.Document template,
            string instanceName,
            byte[] guid16,
            float[] worldMatrix,
            out int entityIndex,
            out string error)
        {
            entityIndex = -1;
            error = "";
            if (!IsLrent || seedFile == null || !seedFile.IsLrent)
            {
                error = "Destination and seed must both be LRENTDAT documents.";
                return false;
            }
            if (Ents.Count != Raw.Count || Ents.Count != Deleted.Count
                || seedFile.Ents.Count != seedFile.Raw.Count || seedFile.Ents.Count != seedFile.Deleted.Count)
            {
                error = "Destination or seed entity/raw/deleted collections are not aligned.";
                return false;
            }
            if (seedIndex < 0 || seedIndex >= seedFile.Ents.Count || seedIndex >= seedFile.Raw.Count
                || seedIndex >= seedFile.Deleted.Count || seedFile.Deleted[seedIndex])
            {
                error = "Dynamic seed entity is missing or deleted.";
                return false;
            }
            if (template?.EntityHeader?.PropertySetData == null
                || template.EntityHeader.PropertySetData.Length == 0)
            {
                error = "TPLE has no measured Property Set data.";
                return false;
            }

            Entity seed = seedFile.Ents[seedIndex];
            byte[] seedRaw = seedFile.Raw[seedIndex];
            if (seed == null || seedRaw == null || !seed.Span.Valid
                || seed.Span.End - seed.Span.Start != seedRaw.Length)
            {
                error = "Dynamic seed has no valid raw record span.";
                return false;
            }
            if (seed.LrentEntityVersion != 0x40 || seed.DynamicEntityVersion != 0x53)
            {
                error = "Dynamic seed envelope versions are outside the measured 0x40/0x53 pair.";
                return false;
            }
            if (seed.HasEntityCreatorStamp
                && !TryDecodeTemplateIdentity(template.EntityHeader.Guid, out _))
            {
                error = "Seed has a creator stamp, but the TPLE does not provide a valid 20-byte identity.";
                return false;
            }

            int guidOffset = seed.Span.Guid - seed.Span.Start;
            int nameOffset = seed.Span.Name - seed.Span.Start;
            int matrixOffset = seed.Span.Matrix - seed.Span.Start;
            int classCountOffset = matrixOffset + 251;
            if (guidOffset < 0 || guidOffset + 16 > seedRaw.Length
                || nameOffset <= guidOffset || nameOffset + 2 > seedRaw.Length
                || matrixOffset < nameOffset + 2 || matrixOffset + 64 > seedRaw.Length
                || classCountOffset < 0 || classCountOffset + 4 > seedRaw.Length)
            {
                error = "Dynamic seed has invalid GUID/name/matrix/class offsets.";
                return false;
            }

            int storedNameIndex = ReadU16(seedRaw, nameOffset);
            if (storedNameIndex < 0 || storedNameIndex >= seedFile.Table.Count
                || !string.Equals(seedFile.Table[storedNameIndex], seed.Name, StringComparison.Ordinal))
            {
                error = "Dynamic seed name offset does not resolve through the destination string table.";
                return false;
            }

            int seedClassCount = ReadI32(seedRaw, classCountOffset);
            if (seedClassCount != seed.Classes.Count
                || seedClassCount != template.EntityHeader.PropertySetData.Length)
            {
                error = "TPLE Property Set count does not match the Dynamic seed layout.";
                return false;
            }
            for (int i = 0; i < seedClassCount; i++)
            {
                string seedClass = seed.Classes[i] ?? "";
                string templateClass = template.EntityHeader.PropertySetData[i]?.Name ?? "";
                if (!string.Equals(seedClass, templateClass, StringComparison.Ordinal))
                {
                    error = "TPLE Property Set order differs from the Dynamic seed at index " + i.ToString(CultureInfo.InvariantCulture) + ".";
                    return false;
                }
            }

            // The writer currently replaces the seed's complete class tail. Refuse records
            // with any unmeasured trailing bytes instead of silently dropping them.
            try
            {
                var seedCursor = new R(seedRaw) { Table = seedFile.Table.ToArray(), Pos = classCountOffset };
                if (seedCursor.I32() != seedClassCount)
                {
                    error = "Dynamic seed class count changed during validation.";
                    return false;
                }
                var parsedSeed = new Entity();
                for (int i = 0; i < seedClassCount; i++)
                    ReadClass(seedCursor, parsedSeed);
                if (seedCursor.Pos != seedRaw.Length
                    || !parsedSeed.Classes.SequenceEqual(seed.Classes, StringComparer.Ordinal))
                {
                    error = "Dynamic seed has trailing or inconsistent class data outside the measured Property Set layout.";
                    return false;
                }
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentOutOfRangeException || ex is IndexOutOfRangeException)
            {
                error = "Dynamic seed class tail is not fully understood: " + ex.Message;
                return false;
            }

            if (!TryPrepareDynamicEntity(this, template, instanceName, guid16, worldMatrix, out PreparedDynamicEntity prepared))
            {
                error = "TPLE could not be prepared against the destination string table.";
                return false;
            }
            if (prepared.NameStringIndex < 0 || prepared.NameStringIndex >= Table.Count
                || prepared.PropertySets.Count != seedClassCount)
            {
                error = "Prepared Dynamic Entity has an invalid name index or Property Set count.";
                return false;
            }

            long totalLength = (long)classCountOffset + 4;
            for (int i = 0; i < prepared.PropertySets.Count; i++)
            {
                byte[] block = prepared.PropertySets[i]?.ClassBlock;
                if (block == null || block.Length == 0)
                {
                    error = "Prepared Property Set block is empty at index " + i.ToString(CultureInfo.InvariantCulture) + ".";
                    return false;
                }
                totalLength += block.Length;
            }
            if (totalLength > int.MaxValue)
            {
                error = "Prepared Dynamic Entity record is too large.";
                return false;
            }

            int prefixLength = classCountOffset + 4;
            byte[] copy = new byte[(int)totalLength];
            Buffer.BlockCopy(seedRaw, 0, copy, 0, prefixLength);
            Buffer.BlockCopy(guid16, 0, copy, guidOffset, 16);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)prepared.NameStringIndex), 0, copy, nameOffset, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(seedClassCount), 0, copy, classCountOffset, 4);
            if (seed.HasEntityCreatorStamp)
                Buffer.BlockCopy(prepared.TemplateCreatorStamp, 0, copy, 5, 20);

            int write = prefixLength;
            for (int i = 0; i < prepared.PropertySets.Count; i++)
            {
                byte[] block = prepared.PropertySets[i].ClassBlock;
                Buffer.BlockCopy(block, 0, copy, write, block.Length);
                write += block.Length;
            }

            float ox = seed.World[12], oy = seed.World[13], oz = seed.World[14];
            float dx = worldMatrix[12] - ox, dy = worldMatrix[13] - oy, dz = worldMatrix[14] - oz;
            bool turned = false;
            for (int i = 0; i < 12; i++)
                if (Math.Abs(worldMatrix[i] - seed.World[i]) > 0.0001f) { turned = true; break; }
            ShiftBox(copy, matrixOffset + 128, dx, dy, dz, ox, oy, oz);
            ShiftBox(copy, matrixOffset + 140, dx, dy, dz, ox, oy, oz);
            ShiftBox(copy, matrixOffset + 176, dx, dy, dz, ox, oy, oz);
            ShiftBox(copy, matrixOffset + 188, dx, dy, dz, ox, oy, oz);
            MoveCloneSpheres(copy, matrixOffset, dx, dy, dz, turned);

            // The first 64 bytes of the measured transform block are the world matrix.
            // WriteCloneLocal below writes only the local matrix at +64; omitting this
            // write leaves the donor's world transform in the serialized record.
            Buffer.BlockCopy(worldMatrix, 0, copy, matrixOffset, 64);

            float[] parent = null;
            int parentIndex = ReferenceEquals(seedFile, this) ? ParentIndex(seedIndex) : -1;
            if (parentIndex >= 0 && parentIndex < Ents.Count && Ents[parentIndex].World != null)
                parent = Ents[parentIndex].World;
            WriteCloneLocal(copy, matrixOffset, worldMatrix, parent);

            int newIndex = Ents.Count;
            var entity = new Entity
            {
                Name = instanceName,
                Source = seed.Source,
                Mesh = seed.Mesh,
                Index = newIndex,
                LrentEntityVersion = seed.LrentEntityVersion,
                DynamicEntityVersion = seed.DynamicEntityVersion,
                HasCreatorGuid = seed.HasCreatorGuid,
                HasEntityCreatorStamp = seed.HasEntityCreatorStamp,
                DisablePatch = seed.DisablePatch
            };
            Buffer.BlockCopy(guid16, 0, entity.Guid, 0, 16);
            if (seed.CreatorGuid != null && seed.CreatorGuid.Length >= 20)
                Buffer.BlockCopy(seed.CreatorGuid, 0, entity.CreatorGuid, 0, 20);
            if (seed.HasEntityCreatorStamp)
            {
                Buffer.BlockCopy(prepared.TemplateCreatorStamp, 0, entity.EntityCreatorStamp, 0, 20);
                Buffer.BlockCopy(prepared.TemplateCreatorStamp, 0, entity.CreatorGuid, 0, 20);
            }
            else if (seed.EntityCreatorStamp != null && seed.EntityCreatorStamp.Length >= 20)
            {
                Buffer.BlockCopy(seed.EntityCreatorStamp, 0, entity.EntityCreatorStamp, 0, 20);
            }
            Array.Copy(worldMatrix, entity.World, 16);
            Buffer.BlockCopy(copy, matrixOffset + 128, entity.TreeMin, 0, 12);
            Buffer.BlockCopy(copy, matrixOffset + 140, entity.TreeMax, 0, 12);
            Buffer.BlockCopy(copy, matrixOffset + 176, entity.NodeMin, 0, 12);
            Buffer.BlockCopy(copy, matrixOffset + 188, entity.NodeMax, 0, 12);
            for (int i = 0; i < prepared.PropertySets.Count; i++)
                entity.Classes.Add(prepared.PropertySets[i].Name ?? "");
            entity.Span.Start = 0;
            entity.Span.End = copy.Length;
            entity.Span.Name = nameOffset;
            entity.Span.Guid = guidOffset;
            entity.Span.Matrix = matrixOffset;
            entity.Span.Valid = true;

            if (ReferenceEquals(seedFile, this))
            {
                int oldLinkCount = Links.Count;
                for (int i = 0; i < oldLinkCount; i++)
                {
                    int[] link = Links[i];
                    if (link != null && link.Length >= 2 && link[1] == seedIndex && link[0] != seedIndex)
                        Links.Add(new int[] { link[0], newIndex });
                }
            }

            Ents.Add(entity);
            Raw.Add(copy);
            Deleted.Add(false);
            Dirty = true;
            entityIndex = newIndex;
            return true;
        }

        private static bool TryDecodeTemplateIdentity(string value, out byte[] identity)
        {
            identity = Array.Empty<byte>();
            if (string.IsNullOrEmpty(value) || value.Length != 40)
                return false;
            try
            {
                byte[] parsed = Convert.FromHexString(value);
                if (parsed.Length != 20) return false;
                identity = parsed;
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static bool ByteArraysEqual(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] != right[i]) return false;
            return true;
        }

        /// <summary>One converted class block ready for a future, evidence-backed entity record builder.</summary>
        public sealed class ConvertedTemplatePropertySet
        {
            public string Name = "";
            public byte[] ClassBlock = Array.Empty<byte>();
        }

        /// <summary>
        /// Convert every TPLE Property Set as one atomic preparation step. If any block fails,
        /// no partial list is returned. This does not serialize an entity envelope or mutate a WorldFile.
        /// </summary>
        public static bool TryConvertTemplatePropertySets(
            IList<TemplateFileReader.PropertySetBlob> sourceSets,
            IList<string> sourceTable,
            Func<int, int> mapStringIndex,
            out List<ConvertedTemplatePropertySet> convertedSets)
        {
            convertedSets = new List<ConvertedTemplatePropertySet>();
            if (sourceSets == null || sourceTable == null || mapStringIndex == null)
                return false;

            foreach (TemplateFileReader.PropertySetBlob source in sourceSets)
            {
                if (!TryConvertTemplatePropertySet(source, sourceTable, mapStringIndex, out byte[] classBlock))
                {
                    convertedSets.Clear();
                    return false;
                }

                convertedSets.Add(new ConvertedTemplatePropertySet
                {
                    Name = source.Name ?? "",
                    ClassBlock = classBlock
                });
            }

            return true;
        }

        /// <summary>
        /// Convert one original TPLE Property Set block into the class-block layout used by
        /// .node/.lrentdat. TPLE adds a six-byte wrapper field after the outer version
        /// (outer size + pre-type string index); the WorldFile class reader does not store it.
        /// All remaining bytes are retained and every string-table reference is remapped.
        /// </summary>
        /// <remarks>
        /// The caller must pass the TPLE indexed string table and a map from its indices to
        /// indices in the destination WorldFile string table. Unknown class tails stay opaque;
        /// the existing class-specific remapper handles the known collision/vegetation tails.
        /// </remarks>
        public static bool TryConvertTemplatePropertySet(
            TemplateFileReader.PropertySetBlob source,
            IList<string> sourceTable,
            Func<int, int> mapStringIndex,
            out byte[] worldClassBlock)
        {
            worldClassBlock = Array.Empty<byte>();
            if (source == null || source.RawData == null || sourceTable == null || mapStringIndex == null)
                return false;

            byte[] original = source.RawData;
            // [outerVersion:2][outerSize:4][preTypeIndex:2][subclass marker:6]...
            // WorldFile.ReadClass expects [classVersion:2][subclass marker:6]...
            const int wrapperBytes = 6;
            if (original.Length <= wrapperBytes + 16) return false;

            var converted = new byte[original.Length - wrapperBytes];
            Buffer.BlockCopy(original, 0, converted, 0, 2);
            Buffer.BlockCopy(original, 2 + wrapperBytes, converted, 2, original.Length - 2 - wrapperBytes);

            int cursor = 0;
            if (!PatchClass(converted, ref cursor, sourceTable, mapStringIndex))
                return false;
            if (cursor != converted.Length)
                return false;

            worldClassBlock = converted;
            return true;
        }

        public EntityBody BodyOf(int index)
        {
            var body = new EntityBody();
            if (index < 0 || index >= Ents.Count) return body;
            Entity e = Ents[index];
            body.Name = e.Name ?? "";
            if (e.Guid != null && e.Guid.Length >= 16) Buffer.BlockCopy(e.Guid, 0, body.Guid, 0, 16);
            body.HasEntityCreatorStamp = e.HasEntityCreatorStamp;
            body.LrentEntityVersion = e.LrentEntityVersion;
            body.DynamicEntityVersion = e.DynamicEntityVersion;
            body.HasOuterCreatorFlag = e.HasOuterCreatorFlag;
            body.HasOuterCreatorStamp = e.HasOuterCreatorStamp;
            body.DisablePatch = e.DisablePatch;
            if (e.EntityCreatorStamp != null && e.EntityCreatorStamp.Length >= 20)
                Buffer.BlockCopy(e.EntityCreatorStamp, 0, body.EntityCreatorStamp, 0, 20);
            if (e.OuterCreatorStamp != null && e.OuterCreatorStamp.Length >= 20)
                Buffer.BlockCopy(e.OuterCreatorStamp, 0, body.OuterCreatorStamp, 0, 20);
            if (e.HasEntityCreatorStamp)
            {
                body.HasCreator = true;
                Buffer.BlockCopy(e.EntityCreatorStamp, 0, body.Creator, 0, 20);
            }
            int parent = ParentIndex(index);
            if (parent >= 0)
            {
                body.HasEntityParent = true;
                body.ParentName = Ents[parent].Name ?? "";
                byte[] g = Ents[parent].Guid;
                if (g != null && g.Length >= 16) Buffer.BlockCopy(g, 0, body.ParentGuid, 0, 16);
            }
            if (index < Raw.Count && e.Span.Valid)
                ReadClassBodies(Raw[index], e.Span.Matrix - e.Span.Start, body);
            return body;
        }

        void ReadClassBodies(byte[] raw, int mOff, EntityBody body)
        {
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length) return;
            int n = ReadI32(raw, p);
            p += 4;
            if (n < 0 || n > 2000) return;
            for (int ci = 0; ci < n; ci++)
            {
                if (p + 10 > raw.Length) return;
                p += 2;
                p += 6;
                string cn = StrAt(raw, ref p);
                if (p + 11 > raw.Length) return;
                p += 5;
                p += 2;
                if (p + 4 > raw.Length) return;
                int size = ReadI32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length) return;
                var cls = new ClassBody { Name = cn ?? "" };
                if (p + 6 > raw.Length) return;
                p += 2;
                int np = ReadI32(raw, p);
                p += 4;
                if (np < 0 || np > 4000) return;
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > raw.Length || p > end) return;
                    string pn = StrAt(raw, ref p);
                    string tn = StrAt(raw, ref p);
                    if (p + 6 > raw.Length) return;
                    p += 2;
                    int sz = ReadI32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > end) return;
                    cls.Fields.Add(CreateField(pn, tn, raw, p, sz));
                    p += sz;
                }
                if (cn == "eCCollisionShape_PS")
                    ReadShapeFields(raw, ref p, end, cls);
                if (end - p > 0)
                    cls.Fields.Add(new Field { Name = "Rest", Type = "bytes", Text = (end - p).ToString(CultureInfo.InvariantCulture) + " bytes" });
                body.Classes.Add(cls);
                p = end;
                if (p + 4 > raw.Length || ReadU32(raw, p) != 0xDEADC0DEu) return;
                p += 4;
            }
        }

        void ReadShapeFields(byte[] raw, ref int p, int end, ClassBody cls)
        {
            if (p + 6 > end) return;
            int mark = p;
            p += 2;
            int shapes = ReadI32(raw, p);
            p += 4;
            if (shapes < 1 || shapes > 8) { p = mark; return; }
            for (int s = 0; s < shapes; s++)
            {
                if (!EnterShapeFields(raw, ref p, end, out int shapeEnd)) { p = mark; return; }
                if (p + 6 > shapeEnd) { p = mark; return; }
                p += 2;
                int np = ReadI32(raw, p);
                p += 4;
                if (np < 0 || np > 64) { p = mark; return; }
                string prefix = shapes == 1 ? "Shape." : "Shape" + (s + 1).ToString(CultureInfo.InvariantCulture) + ".";
                for (int pi = 0; pi < np; pi++)
                {
                    if (p + 10 > shapeEnd) { p = mark; return; }
                    string pn = StrAt(raw, ref p);
                    string tn = StrAt(raw, ref p);
                    if (p + 6 > shapeEnd) { p = mark; return; }
                    p += 2;
                    int sz = ReadI32(raw, p);
                    p += 4;
                    if (sz < 0 || p + sz > shapeEnd) { p = mark; return; }
                    cls.Fields.Add(CreateField(prefix + (pn ?? ""), tn, raw, p, sz));
                    p += sz;
                }
                p = shapeEnd;
            }
        }

        static bool EnterShapeFields(byte[] raw, ref int cursor, int end, out int shapeEnd)
        {
            shapeEnd = cursor;
            if (cursor + 16 > end) return false;
            cursor += 2;
            if (raw[cursor++] == 0) return false;
            cursor += 3;
            cursor += 2;
            cursor += 3;
            if (cursor + 8 > end) return false;
            cursor += 2;
            int propSys = raw[cursor] | (raw[cursor + 1] << 8);
            cursor += 2;
            int sz = ReadI32(raw, cursor);
            cursor += 4;
            int sizeStart = cursor;
            if (propSys < 81) cursor += 2;
            if (propSys < 82) cursor += 20;
            int remain = sz - (cursor - sizeStart);
            if (remain < 0 || cursor + remain > end) return false;
            shapeEnd = cursor + remain;
            return true;
        }

        Field CreateField(string name, string type, byte[] raw, int offset, int size)
        {
            var field = new Field
            {
                DataOffset = offset, DataSize = size, Name = name ?? "", Type = type ?? "",
                RawData = new byte[size]
            };
            if (size > 0) Buffer.BlockCopy(raw, offset, field.RawData, 0, size);
            string t = field.Type;

            if (t == "bool" || t == "bCBool")
            {
                field.ValueKind = FieldValueKind.Boolean;
                field.BooleanValue = size > 0 && raw[offset] != 0;
                field.Text = field.BooleanValue.Value ? "true" : "false";
            }
            else if (t == "float" || t == "bCFloat")
            {
                field.ValueKind = FieldValueKind.Float32;
                if (size == 4)
                {
                    float value = BitConverter.ToSingle(raw, offset);
                    field.FloatValue = value;
                    field.Text = FormatFloat(value);
                }
                else field.Text = HexBytes(raw, offset, size);
            }
            else if (t == "short")
            {
                field.ValueKind = FieldValueKind.SignedInteger;
                if (size == 2)
                {
                    short value = unchecked((short)ReadU16(raw, offset));
                    field.SignedValue = value;
                    field.Text = value.ToString(CultureInfo.InvariantCulture);
                }
                else field.Text = HexBytes(raw, offset, size);
            }
            else if (t == "int" || t == "bCInt")
            {
                field.ValueKind = FieldValueKind.SignedInteger;
                if (size == 4)
                {
                    int value = ReadI32(raw, offset);
                    field.SignedValue = value;
                    field.Text = value.ToString(CultureInfo.InvariantCulture);
                }
                else field.Text = HexBytes(raw, offset, size);
            }
            else if (t == "long")
            {
                field.ValueKind = FieldValueKind.SignedInteger;
                if (size == 4)
                {
                    // Retail corpus: serialized "long" fields are 4-byte signed values.
                    // Preserve 8-byte support for other measured/legacy variants.
                    long value = ReadI32(raw, offset);
                    field.SignedValue = value;
                    field.Text = value.ToString(CultureInfo.InvariantCulture);
                }
                else if (size == 8)
                {
                    long value = BitConverter.ToInt64(raw, offset);
                    field.SignedValue = value;
                    field.Text = value.ToString(CultureInfo.InvariantCulture);
                }
                else field.Text = HexBytes(raw, offset, size);
            }
            else if (t.IndexOf("enum", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     t.IndexOf("PropertyContainer", StringComparison.Ordinal) >= 0)
            {
                field.ValueKind = FieldValueKind.Enumeration;
                if (size == 6 && raw[offset] == 0x01 && raw[offset + 1] == 0x00)
                {
                    int value = ReadI32(raw, offset + 2);
                    field.EnumValue = value;
                    field.SignedValue = value;
                    field.Text = value.ToString(CultureInfo.InvariantCulture);
                }
                else field.Text = HexBytes(raw, offset, size);
            }
            else if (t == "bCPropertyID")
            {
                field.ValueKind = FieldValueKind.PropertyId;
                if (size == 20)
                {
                    field.PropertyIdGuid = new byte[16];
                    field.PropertyIdOpaqueTail = new byte[4];
                    Buffer.BlockCopy(raw, offset, field.PropertyIdGuid, 0, 16);
                    Buffer.BlockCopy(raw, offset + 16, field.PropertyIdOpaqueTail, 0, 4);
                    field.PropertyIdGuidHex = Convert.ToHexString(field.PropertyIdGuid);
                    field.Text = field.PropertyIdGuidHex + " [tail " +
                        Convert.ToHexString(field.PropertyIdOpaqueTail) + "]";
                }
                else field.Text = HexBytes(raw, offset, size);
            }
            else if (t == "bTValArray<class bCPropertyID>" ||
                     t == "bTValArray<class bCVector>")
            {
                int stride = t == "bTValArray<class bCPropertyID>" ? 20 : 12;
                if (size >= 5 && raw[offset] == 1)
                {
                    int count = ReadI32(raw, offset + 1);
                    if (count >= 0 && count <= 1000000 && (long)count * stride == size - 5)
                    {
                        int itemOffset = offset + 5;
                        if (stride == 20)
                        {
                            field.ValueKind = FieldValueKind.PropertyIdArray;
                            for (int i = 0; i < count; i++, itemOffset += stride)
                                field.PropertyIdArrayGuidHex.Add(Convert.ToHexString(raw, itemOffset, 16));
                            field.Text = "[" + count.ToString(CultureInfo.InvariantCulture) + "] " +
                                string.Join(", ", field.PropertyIdArrayGuidHex);
                        }
                        else
                        {
                            field.ValueKind = FieldValueKind.VectorArray;
                            for (int i = 0; i < count; i++, itemOffset += stride)
                            {
                                float x = BitConverter.ToSingle(raw, itemOffset);
                                float y = BitConverter.ToSingle(raw, itemOffset + 4);
                                float z = BitConverter.ToSingle(raw, itemOffset + 8);
                                field.VectorArrayValues.Add("(" + FormatFloat(x) + ", " +
                                    FormatFloat(y) + ", " + FormatFloat(z) + ")");
                            }
                            field.Text = "[" + count.ToString(CultureInfo.InvariantCulture) + "] " +
                                string.Join(", ", field.VectorArrayValues);
                        }
                    }
                    else field.Text = HexBytes(raw, offset, size);
                }
                else field.Text = HexBytes(raw, offset, size);
            }
            else if (t == "eCEntityProxy" || t == "eCEntityProxy_PS")
            {
                field.ValueKind = FieldValueKind.EntityProxy;
                field.Text = HexBytes(raw, offset, size);
                EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, field.RawData, out field.ProxyReference);
            }
            else if (t == "eCTemplateEntityProxy" || t == "eCTemplateEntityProxy_PS")
            {
                field.ValueKind = FieldValueKind.TemplateEntityProxy;
                field.Text = HexBytes(raw, offset, size);
                EntityProxyReference.TryParseScalar(EntityProxyKind.Template, field.RawData, out field.ProxyReference);
            }
            else if (t == "bTObjArray<class eCEntityProxy>" ||
                     t == "bTObjArray<class eCTemplateEntityProxy>")
            {
                field.ValueKind = t.Contains("eCTemplateEntityProxy", StringComparison.Ordinal)
                    ? FieldValueKind.TemplateEntityProxy : FieldValueKind.EntityProxy;
                field.Text = HexBytes(raw, offset, size);
                EntityProxyArray.TryParse(
                    field.ValueKind == FieldValueKind.TemplateEntityProxy ? EntityProxyKind.Template : EntityProxyKind.Entity,
                    field.RawData, out field.ProxyArray);
            }
            else if (t.IndexOf("String", StringComparison.OrdinalIgnoreCase) >= 0 && size == 2)
            {
                field.ValueKind = FieldValueKind.StringTableReference;
                field.UnsignedValue = (ulong)ReadU16(raw, offset);
                field.Text = StrAtValue(raw, offset);
            }
            else if (LooksLikeFloats(t) && size >= 4 && size <= 64 && (size % 4) == 0)
            {
                field.ValueKind = FieldValueKind.VectorOrStruct;
                field.Text = FloatList(raw, offset, size / 4);
            }
            else
            {
                field.ValueKind = FieldValueKind.OpaqueBytes;
                field.Text = size <= 24 ? HexBytes(raw, offset, size) : size.ToString(CultureInfo.InvariantCulture) + " bytes";
            }
            return field;
        }

        static string FormatFloat(float value)
        {
            if (float.IsNaN(value)) return "NaN";
            if (float.IsPositiveInfinity(value)) return "+Infinity";
            if (float.IsNegativeInfinity(value)) return "-Infinity";
            return value.ToString("G9", CultureInfo.InvariantCulture);
        }

        static string FloatList(byte[] raw, int p, int n)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(FormatFloat(BitConverter.ToSingle(raw, p + i * 4)));
            }
            return sb.ToString();
        }

        static bool LooksLikeFloats(string t)
        {
            if (string.IsNullOrEmpty(t)) return false;
            return t.IndexOf("Vector", StringComparison.Ordinal) >= 0
                || t.IndexOf("Matrix", StringComparison.Ordinal) >= 0
                || t.IndexOf("Box", StringComparison.Ordinal) >= 0
                || t.IndexOf("Range", StringComparison.Ordinal) >= 0
                || t.IndexOf("Euler", StringComparison.Ordinal) >= 0
                || t.IndexOf("Quaternion", StringComparison.Ordinal) >= 0
                || t.IndexOf("Color", StringComparison.Ordinal) >= 0
                || t.IndexOf("Sphere", StringComparison.Ordinal) >= 0;
        }

        static string HexBytes(byte[] raw, int p, int n)
        {
            var sb = new StringBuilder(n * 2);
            for (int i = 0; i < n; i++) sb.Append(raw[p + i].ToString("X2"));
            return sb.ToString();
        }
    }
}
