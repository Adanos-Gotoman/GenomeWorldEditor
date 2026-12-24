using System;
using System.Collections.Generic;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Resolves the measured 20-byte world creator stamp against non-helper TPLE header GUIDs.
    /// The first 16 bytes are compared as serialized bytes; the final four remain opaque.
    /// Duplicate template GUIDs deliberately remain Ambiguous.
    /// </summary>
    public sealed class TemplateCreatorStampResolver
    {
        public enum Status { Invalid, Missing, Unique, Ambiguous }

        public sealed class Target
        {
            public string GuidHex { get; set; } = "";
            public string Name { get; set; } = "";
            public string Path { get; set; } = "";
        }

        public sealed class Result
        {
            public Status Resolution { get; internal set; }
            public string GuidHex { get; internal set; } = "";
            public string TemplateName { get; internal set; } = "";
            public string TemplatePath { get; internal set; } = "";
            public int CandidateCount { get; internal set; }
        }

        private readonly Dictionary<string, List<Target>> _templates =
            new Dictionary<string, List<Target>>(StringComparer.Ordinal);

        public TemplateCreatorStampResolver(IEnumerable<Target> targets)
        {
            if (targets == null) return;
            foreach (var target in targets)
            {
                string key = NormalizeGuid(target?.GuidHex);
                if (key == null) continue;
                if (!_templates.TryGetValue(key, out var matches))
                    _templates[key] = matches = new List<Target>();
                matches.Add(target);
            }
        }

        /// <param name="stamp">Measured 20-byte creator stamp; only bytes 0..15 are identity-matched.</param>
        public Result Resolve(byte[] stamp)
        {
            if (stamp == null || stamp.Length != 20)
                return new Result { Resolution = Status.Invalid };

            string key = Convert.ToHexString(stamp.AsSpan(0, 16));
            if (!_templates.TryGetValue(key, out var matches) || matches.Count == 0)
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
                Resolution = Status.Unique,
                GuidHex = key,
                TemplateName = matches[0].Name ?? "",
                TemplatePath = matches[0].Path ?? "",
                CandidateCount = 1
            };
        }

        private static string NormalizeGuid(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string hex = value.Replace("-", "").Replace("{", "").Replace("}", "").Trim();
            // TemplateFileReader exposes the serialized 20-byte header GUID (40 hex chars).
            // Creator stamps are also 20 bytes, but corpus evidence matches only the first 16.
            if (hex.Length != 32 && hex.Length != 40) return null;
            for (int i = 0; i < hex.Length; i++)
                if (!Uri.IsHexDigit(hex[i])) return null;
            return hex.Substring(0, 32).ToUpperInvariant();
        }
    }
}
