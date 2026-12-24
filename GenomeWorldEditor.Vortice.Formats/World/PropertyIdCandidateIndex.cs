using System;
using System.Collections.Generic;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Finds entities whose GUID bytes match a bCPropertyID GUID.
    /// A match is only a candidate: it does not prove that PropertyID is an entity reference.
    /// </summary>
    public sealed class PropertyIdCandidateIndex
    {
        public enum Status { Invalid, Missing, UniqueCandidate, Ambiguous }

        public sealed class Target
        {
            public byte[] Guid { get; set; } = Array.Empty<byte>();
            public string Name { get; set; } = "";
            public string Path { get; set; } = "";
        }

        public sealed class Result
        {
            public Status Resolution { get; internal set; }
            public string GuidHex { get; internal set; } = "";
            public string CandidateName { get; internal set; } = "";
            public string CandidatePath { get; internal set; } = "";
            public int CandidateCount { get; internal set; }
        }

        private readonly Dictionary<string, List<Target>> _entities =
            new Dictionary<string, List<Target>>(StringComparer.Ordinal);

        public PropertyIdCandidateIndex(IEnumerable<Target> targets)
        {
            if (targets == null) return;
            foreach (var target in targets)
            {
                if (target?.Guid == null || target.Guid.Length != 16) continue;
                string key = Convert.ToHexString(target.Guid);
                if (!_entities.TryGetValue(key, out var matches))
                    _entities[key] = matches = new List<Target>();
                matches.Add(target);
            }
        }

        public Result FindCandidate(byte[] guid)
        {
            if (guid == null || guid.Length != 16)
                return new Result { Resolution = Status.Invalid };

            string key = Convert.ToHexString(guid);
            if (!_entities.TryGetValue(key, out var matches) || matches.Count == 0)
                return new Result { Resolution = Status.Missing, GuidHex = key };

            if (matches.Count != 1)
                return new Result
                {
                    Resolution = Status.Ambiguous,
                    GuidHex = key,
                    CandidateCount = matches.Count
                };

            return new Result
            {
                Resolution = Status.UniqueCandidate,
                GuidHex = key,
                CandidateName = matches[0].Name ?? "",
                CandidatePath = matches[0].Path ?? "",
                CandidateCount = 1
            };
        }
    }
}
