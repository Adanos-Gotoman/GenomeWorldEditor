using System;
using System.Collections.Generic;
using System.Globalization;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    public sealed partial class WorldFile
    {
        public const int HumanNpcSlotNone = 0;
        public const int HumanNpcSlotRightHand = 1;
        public const int HumanNpcSlotLeftHand = 2;
        public const int HumanNpcSlotBeard = 4;
        public const int HumanNpcSlotBow = 7;
        public const int HumanNpcSlotCrossbow = 8;
        public const int HumanNpcSlotAmulet = 11;
        public const int HumanNpcSlotRing1 = 12;
        public const int HumanNpcSlotRing2 = 13;
        public const int HumanNpcSlotHair = 15;
        public const int HumanNpcSlotHead = 16;
        public const int HumanNpcSlotBody = 17;
        public const int HumanNpcSlotHelmet = 18;
        const int HumanNpcSlotCount = 24;

        public sealed class HumanNpcStack
        {
            public string TemplateGuid = "";
            public int Amount = 1;
        }

        public sealed class HumanNpcEquipSlot
        {
            public int Slot;
            public string TemplateGuid = "";
            public byte[] ItemGuid = Array.Empty<byte>();
        }

        public bool TryWriteHumanNpcInventory(
            int npcIndex,
            List<HumanNpcStack> stacks,
            List<HumanNpcEquipSlot> slots,
            out string error)
        {
            error = "";
            if (!TryBuildHumanNpcInventoryRest(stacks, slots, out byte[] rest, out error))
                return false;
            return TryReplaceClassRest(npcIndex, "gCInventory_PS", rest, out error);
        }

        bool TryBuildHumanNpcInventoryRest(
            List<HumanNpcStack> stacks,
            List<HumanNpcEquipSlot> slots,
            out byte[] rest,
            out string error)
        {
            rest = Array.Empty<byte>();
            error = "";
            int stackClass = Intern("gCInventoryStack");
            int slotClass = Intern("gCInventorySlot");
            int amountName = Intern("Amount");
            int qualityName = Intern("Quality");
            int quickSlotName = Intern("QuickSlot");
            int sortIndexName = Intern("SortIndex");
            int generatedName = Intern("Generated");
            int learnedName = Intern("Learned");
            int activationName = Intern("ActivationCount");
            int transactionName = Intern("TransactionCount");
            int templateName = Intern("Template");
            int itemName = Intern("Item");
            int slotName = Intern("Slot");
            int intType = Intern("int");
            int boolType = Intern("bool");
            int stackType = Intern("bTPropertyContainer<enum gEStackType>");
            int slotType = Intern("bTPropertyContainer<enum gESlot>");
            int templateProxyType = Intern("eCTemplateEntityProxy");
            int entityProxyType = Intern("eCEntityProxy");
            if (stackClass < 0 || slotClass < 0 || intType < 0 || slotType < 0)
            {
                error = "Inventory Rest string table could not intern the measured class names.";
                return false;
            }

            var bytes = new List<byte>(512);
            WriteBytes(bytes, new byte[] { 0x09, 0x00, 0x01, 0x00 });
            int stackCount = 0;
            if (stacks != null)
            {
                for (int i = 0; i < stacks.Count; i++)
                    if (stacks[i] != null && stacks[i].Amount > 0 && !string.IsNullOrWhiteSpace(stacks[i].TemplateGuid))
                        stackCount++;
            }
            WriteI32(bytes, stackCount);
            if (stacks != null)
            {
                for (int i = 0; i < stacks.Count; i++)
                {
                    HumanNpcStack stack = stacks[i];
                    if (stack == null || stack.Amount <= 0 || string.IsNullOrWhiteSpace(stack.TemplateGuid))
                        continue;
                    if (!TryGuid20(stack.TemplateGuid, out byte[] templateGuid))
                    {
                        error = "Inventory stack template GUID is not 20 bytes: " + stack.TemplateGuid;
                        return false;
                    }
                    bytes.Add(0x01); bytes.Add(0x00); bytes.Add(0x01);
                    var props = new List<byte>();
                    WriteIntProp(props, amountName, intType, stack.Amount);
                    WriteIntProp(props, qualityName, intType, 0);
                    WriteIntProp(props, quickSlotName, intType, -1);
                    WriteIntProp(props, sortIndexName, intType, -1);
                    WriteEnumProp(props, generatedName, stackType, 0);
                    WriteBoolProp(props, learnedName, boolType, false);
                    WriteIntProp(props, activationName, intType, 0);
                    WriteIntProp(props, transactionName, intType, 0);
                    WriteTemplateProp(props, templateName, templateProxyType, templateGuid);
                    WriteEmptyProxyProp(props, itemName, entityProxyType);
                    WriteEnumProp(props, slotName, slotType, 0);
                    WriteNestedObject(bytes, stackClass, 11, props);
                }
            }

            bytes.Add(0x01); bytes.Add(0x00);
            WriteI32(bytes, 19);

            var filled = new HumanNpcEquipSlot[HumanNpcSlotCount];
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    HumanNpcEquipSlot slot = slots[i];
                    if (slot == null || slot.Slot < 0 || slot.Slot >= HumanNpcSlotCount)
                        continue;
                    if (string.IsNullOrWhiteSpace(slot.TemplateGuid))
                        continue;
                    filled[slot.Slot] = slot;
                }
            }

            for (int slotIndex = 0; slotIndex < HumanNpcSlotCount; slotIndex++)
            {
                HumanNpcEquipSlot slot = filled[slotIndex];
                if (slot == null)
                {
                    bytes.Add(0x01); bytes.Add(0x00); bytes.Add(0x00);
                    continue;
                }
                if (!TryGuid20(slot.TemplateGuid, out byte[] templateGuid))
                {
                    error = "Inventory slot template GUID is not 20 bytes: " + slot.TemplateGuid;
                    return false;
                }
                bytes.Add(0x01); bytes.Add(0x00); bytes.Add(0x01);
                var props = new List<byte>();
                WriteTemplateProp(props, templateName, templateProxyType, templateGuid);
                if (slot.ItemGuid != null && slot.ItemGuid.Length == 16 && !IsZeroGuid(slot.ItemGuid))
                    WriteEntityProp(props, itemName, entityProxyType, slot.ItemGuid);
                else
                    WriteEmptyProxyProp(props, itemName, entityProxyType);
                WriteEnumProp(props, slotName, slotType, slot.Slot);
                WriteNestedObject(bytes, slotClass, 3, props);
            }

            rest = bytes.ToArray();
            return true;
        }

        bool TryReplaceClassRest(int index, string className, byte[] rest, out string error)
        {
            error = "";
            if (index < 0 || index >= Ents.Count || index >= Raw.Count || Deleted[index])
            {
                error = "Inventory Rest write received an invalid entity.";
                return false;
            }
            if (rest == null)
            {
                error = "Inventory Rest bytes are missing.";
                return false;
            }

            byte[] raw = Raw[index];
            Entity entity = Ents[index];
            if (raw == null || entity == null || !entity.Span.Valid)
            {
                error = "Inventory Rest write found no raw span.";
                return false;
            }

            int mOff = entity.Span.Matrix - entity.Span.Start;
            int p = mOff + 251;
            if (mOff < 2 || p < 0 || p + 4 > raw.Length)
            {
                error = "Inventory Rest class walk offsets are invalid.";
                return false;
            }
            int classCount = ReadI32(raw, p);
            p += 4;
            if (classCount < 0 || classCount > 2000)
            {
                error = "Inventory Rest class walk found an invalid class count.";
                return false;
            }

            int classSizeOffset = -1;
            int classSize = -1;
            int restStart = -1;
            int restEnd = -1;
            for (int ci = 0; ci < classCount; ci++)
            {
                if (p + 10 > raw.Length)
                {
                    error = "Inventory Rest class walk truncated before class header.";
                    return false;
                }
                p += 8;
                string current = StrAt(raw, ref p);
                if (p + 11 > raw.Length)
                {
                    error = "Inventory Rest class walk truncated after class name.";
                    return false;
                }
                p += 5;
                p += 2;
                if (p + 4 > raw.Length)
                {
                    error = "Inventory Rest class walk truncated before class size.";
                    return false;
                }
                int sizeOffset = p;
                int size = ReadI32(raw, p);
                p += 4;
                int end = p + size;
                if (size < 0 || end < p || end > raw.Length)
                {
                    error = "Inventory Rest class size is out of range.";
                    return false;
                }
                if (p + 6 > raw.Length)
                {
                    error = "Inventory Rest class walk truncated before property count.";
                    return false;
                }
                p += 2;
                int propCount = ReadI32(raw, p);
                p += 4;
                if (propCount < 0 || propCount > 4000)
                {
                    error = "Inventory Rest class walk found an invalid property count.";
                    return false;
                }
                for (int pi = 0; pi < propCount; pi++)
                {
                    if (p + 10 > raw.Length || p > end)
                    {
                        error = "Inventory Rest class walk truncated before property header.";
                        return false;
                    }
                    StrAt(raw, ref p);
                    StrAt(raw, ref p);
                    if (p + 6 > raw.Length)
                    {
                        error = "Inventory Rest class walk truncated before property size.";
                        return false;
                    }
                    p += 2;
                    int propSize = ReadI32(raw, p);
                    p += 4;
                    if (propSize < 0 || p + propSize > end)
                    {
                        error = "Inventory Rest property size is out of range.";
                        return false;
                    }
                    p += propSize;
                }
                if (string.Equals(current, className, StringComparison.Ordinal))
                {
                    classSizeOffset = sizeOffset;
                    classSize = size;
                    restStart = p;
                    restEnd = end;
                }
                p = end;
                if (p + 4 > raw.Length || ReadU32(raw, p) != 0xDEADC0DEu)
                {
                    error = "Inventory Rest class walk missing DEADC0DE after " + current + ".";
                    return false;
                }
                p += 4;
            }

            if (classSizeOffset < 0 || restStart < 0 || restEnd < restStart)
            {
                error = className + " Rest was not found.";
                return false;
            }

            int oldRest = restEnd - restStart;
            int delta = rest.Length - oldRest;
            byte[] expanded = new byte[raw.Length + delta];
            Buffer.BlockCopy(raw, 0, expanded, 0, restStart);
            Buffer.BlockCopy(rest, 0, expanded, restStart, rest.Length);
            Buffer.BlockCopy(raw, restEnd, expanded, restStart + rest.Length, raw.Length - restEnd);
            WriteI32Bytes(expanded, classSizeOffset, classSize + delta);
            Raw[index] = expanded;
            entity.Span.End = entity.Span.Start + expanded.Length;
            Dirty = true;
            return true;
        }

        static void WriteNestedObject(List<byte> dest, int className, int propCount, List<byte> props)
        {
            dest.Add(0x01); dest.Add(0x00); dest.Add(0x01);
            WriteU16(dest, className);
            dest.Add(0x01); dest.Add(0x00); dest.Add(0x00);
            dest.Add(0x53); dest.Add(0x00); dest.Add(0x53); dest.Add(0x00);
            int size = 2 + 4 + props.Count + 2;
            WriteI32(dest, size);
            dest.Add(0x1E); dest.Add(0x00);
            WriteI32(dest, propCount);
            dest.AddRange(props);
            dest.Add(0x01); dest.Add(0x00);
        }

        static void WriteIntProp(List<byte> dest, int name, int type, int value)
        {
            WritePropHeader(dest, name, type, 4);
            WriteI32(dest, value);
        }

        static void WriteBoolProp(List<byte> dest, int name, int type, bool value)
        {
            WritePropHeader(dest, name, type, 1);
            dest.Add(value ? (byte)1 : (byte)0);
        }

        static void WriteEnumProp(List<byte> dest, int name, int type, int value)
        {
            WritePropHeader(dest, name, type, 6);
            dest.Add(0x01); dest.Add(0x00);
            WriteI32(dest, value);
        }

        static void WriteTemplateProp(List<byte> dest, int name, int type, byte[] guid20)
        {
            WritePropHeader(dest, name, type, 23);
            dest.Add(0x01); dest.Add(0x00); dest.Add(0x01);
            dest.AddRange(guid20);
        }

        static void WriteEntityProp(List<byte> dest, int name, int type, byte[] guid16)
        {
            WritePropHeader(dest, name, type, 23);
            dest.Add(0x01); dest.Add(0x00); dest.Add(0x01);
            dest.AddRange(guid16);
            dest.Add(0x00); dest.Add(0x00); dest.Add(0x00); dest.Add(0x00);
        }

        static void WriteEmptyProxyProp(List<byte> dest, int name, int type)
        {
            WritePropHeader(dest, name, type, 3);
            dest.Add(0x01); dest.Add(0x00); dest.Add(0x00);
        }

        static void WritePropHeader(List<byte> dest, int name, int type, int size)
        {
            WriteU16(dest, name);
            WriteU16(dest, type);
            dest.Add(0x1E); dest.Add(0x00);
            WriteI32(dest, size);
        }

        static void WriteU16(List<byte> dest, int value)
        {
            dest.Add((byte)(value & 0xFF));
            dest.Add((byte)((value >> 8) & 0xFF));
        }

        static void WriteI32(List<byte> dest, int value)
        {
            dest.Add((byte)(value & 0xFF));
            dest.Add((byte)((value >> 8) & 0xFF));
            dest.Add((byte)((value >> 16) & 0xFF));
            dest.Add((byte)((value >> 24) & 0xFF));
        }

        static void WriteBytes(List<byte> dest, byte[] value)
        {
            dest.AddRange(value);
        }

        static bool TryGuid20(string hex, out byte[] guid)
        {
            guid = Array.Empty<byte>();
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string clean = hex.Trim();
            if (clean.Length != 40) return false;
            try { guid = Convert.FromHexString(clean); }
            catch (FormatException) { return false; }
            return guid.Length == 20;
        }

        static bool IsZeroGuid(byte[] guid)
        {
            if (guid == null || guid.Length == 0) return true;
            for (int i = 0; i < guid.Length; i++)
                if (guid[i] != 0) return false;
            return true;
        }
    }
}
