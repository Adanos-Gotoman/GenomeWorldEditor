using System;
using System.Collections.Generic;
using System.Linq;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    public enum EntityProxyKind { Entity, Template }
    public enum EntityProxyResolutionStatus { NotResolved, Unique, Missing, Ambiguous, Invalid }

    /// <summary>Conservative, lossless interpretation of the measured proxy payload.</summary>
    public sealed class EntityProxyReference
    {
        public EntityProxyKind Kind { get; }
        public byte[] RawData { get; }
        public byte[] GuidBytes { get; }
        public string GuidHex => GuidBytes == null ? "" : Convert.ToHexString(GuidBytes);
        public byte[] OpaqueTail { get; }
        public bool IsNull { get; }
        public bool IsValid { get; }
        public EntityProxyResolutionStatus ResolutionStatus { get; internal set; }
        public string ResolvedName { get; internal set; } = "";
        public string ResolvedPath { get; internal set; } = "";

        private EntityProxyReference(EntityProxyKind kind, byte[] raw, bool isNull, bool valid,
            byte[] guid, byte[] tail)
        {
            Kind = kind;
            RawData = (byte[])raw.Clone();
            IsNull = isNull;
            IsValid = valid;
            GuidBytes = guid == null ? null : (byte[])guid.Clone();
            OpaqueTail = tail == null ? Array.Empty<byte>() : (byte[])tail.Clone();
            ResolutionStatus = valid ? EntityProxyResolutionStatus.NotResolved : EntityProxyResolutionStatus.Invalid;
        }

        public static bool TryParseScalar(EntityProxyKind kind, byte[] raw, out EntityProxyReference reference)
        {
            reference = null;
            if (raw == null) return false;
            if (raw.Length == 3 && raw[0] == 0x01 && raw[1] == 0x00 && raw[2] == 0x00)
            {
                reference = new EntityProxyReference(kind, raw, true, true, null, null);
                return true;
            }
            if (raw.Length == 23 && raw[0] == 0x01 && raw[1] == 0x00 && raw[2] == 0x01)
            {
                var guid = new byte[16];
                var tail = new byte[4];
                Buffer.BlockCopy(raw, 3, guid, 0, 16);
                Buffer.BlockCopy(raw, 19, tail, 0, 4);
                reference = new EntityProxyReference(kind, raw, false, true, guid, tail);
                return true;
            }
            return false;
        }
    }

    /// <summary>Measured bTObjArray proxy form. Unknown layouts are rejected and remain RAW.</summary>
    public sealed class EntityProxyArray
    {
        public EntityProxyKind Kind { get; }
        public byte[] RawData { get; }
        public EntityProxyReference[] Items { get; }
        private EntityProxyArray(EntityProxyKind kind, byte[] raw, EntityProxyReference[] items)
        { Kind = kind; RawData = (byte[])raw.Clone(); Items = items; }

        public static bool TryParse(EntityProxyKind kind, byte[] raw, out EntityProxyArray result)
        {
            result = null;
            if (raw == null || raw.Length < 5 || raw[0] != 1) return false;
            uint count = (uint)(raw[1] | (raw[2] << 8) | (raw[3] << 16) | (raw[4] << 24));
            if (count > 1_000_000 || 5L + 23L * count != raw.Length) return false;
            var items = new EntityProxyReference[(int)count];
            for (int i = 0; i < items.Length; i++)
            {
                var item = new byte[23];
                Buffer.BlockCopy(raw, 5 + i * 23, item, 0, 23);
                if (!EntityProxyReference.TryParseScalar(kind, item, out items[i]) || items[i].IsNull)
                    return false;
            }
            result = new EntityProxyArray(kind, raw, items);
            return true;
        }
    }

    /// <summary>
    /// Type-correct GUID resolver. Entity proxies and template proxies use separate indexes.
    /// Duplicate GUIDs deliberately remain Ambiguous; no first-match fallback is allowed.
    /// </summary>
    public sealed class EntityProxyResolver
    {
        public sealed class Target
        {
            public byte[] Guid { get; init; } = Array.Empty<byte>();
            public string Name { get; init; } = "";
            public string Path { get; init; } = "";
            public bool IsHelperTemplate { get; init; }
        }

        private readonly Dictionary<string, List<Target>> _entities;
        private readonly Dictionary<string, List<Target>> _templates;

        public EntityProxyResolver(IEnumerable<Target> entities, IEnumerable<Target> templates)
        {
            _entities = BuildIndex(entities, false);
            _templates = BuildIndex(templates, true);
        }

        private static Dictionary<string, List<Target>> BuildIndex(IEnumerable<Target> source, bool templates)
        {
            var index = new Dictionary<string, List<Target>>(StringComparer.Ordinal);
            if (source == null) return index;
            foreach (var target in source)
            {
                if (target?.Guid == null || target.Guid.Length != 16 || (templates && target.IsHelperTemplate))
                    continue;
                string key = Convert.ToHexString(target.Guid);
                if (!index.TryGetValue(key, out var matches))
                    index[key] = matches = new List<Target>();
                matches.Add(target);
            }
            return index;
        }

        public EntityProxyResolutionStatus Resolve(EntityProxyReference reference)
        {
            if (reference == null || !reference.IsValid)
                return EntityProxyResolutionStatus.Invalid;
            if (reference.IsNull)
            {
                reference.ResolutionStatus = EntityProxyResolutionStatus.Missing;
                reference.ResolvedName = "";
                reference.ResolvedPath = "";
                return reference.ResolutionStatus;
            }

            var index = reference.Kind == EntityProxyKind.Entity ? _entities : _templates;
            if (!index.TryGetValue(reference.GuidHex, out var matches) || matches.Count == 0)
            {
                reference.ResolutionStatus = EntityProxyResolutionStatus.Missing;
                reference.ResolvedName = "";
                reference.ResolvedPath = "";
            }
            else if (matches.Count != 1)
            {
                reference.ResolutionStatus = EntityProxyResolutionStatus.Ambiguous;
                reference.ResolvedName = "";
                reference.ResolvedPath = "";
            }
            else
            {
                reference.ResolutionStatus = EntityProxyResolutionStatus.Unique;
                reference.ResolvedName = matches[0].Name ?? "";
                reference.ResolvedPath = matches[0].Path ?? "";
            }
            return reference.ResolutionStatus;
        }

        public void Resolve(EntityProxyArray array)
        {
            if (array == null) return;
            foreach (var item in array.Items) Resolve(item);
        }
    }
}
