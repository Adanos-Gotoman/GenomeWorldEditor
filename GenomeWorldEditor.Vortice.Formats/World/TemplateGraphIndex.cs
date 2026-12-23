using System;
using System.Collections.Generic;
using System.Linq;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Read-only index of the two distinct TPLE identities and RefTemplate links.
    /// The LRTPL list GUID identifies the helper header (first 16 bytes of its 20-byte GUID);
    /// RefTemplate links are resolved against the non-helper entity-header GUID.
    /// No property values are merged and no inheritance semantics are inferred.
    /// </summary>
    public sealed class TemplateGraphIndex
    {
        public enum ReferenceStatus
        {
            None,
            Resolved,
            Missing,
            Ambiguous,
            Invalid
        }

        public sealed class Descriptor
        {
            public string Path { get; set; } = "";
            public string CatalogGuid { get; set; } = "";
            public string EntityGuid { get; set; } = "";
            public string BaseTemplateGuid { get; set; } = "";
        }

        public sealed class Node
        {
            public string Path { get; internal set; } = "";
            public string CatalogGuid { get; internal set; } = "";
            public string EntityGuid { get; internal set; } = "";
            public string BaseTemplateGuid { get; internal set; } = "";
            public ReferenceStatus BaseStatus { get; internal set; }
            public Node BaseTemplate { get; internal set; }
            public IReadOnlyList<Node> BaseCandidates { get; internal set; } = Array.Empty<Node>();
        }

        public sealed class ChainResult
        {
            public IReadOnlyList<Node> Nodes { get; internal set; } = Array.Empty<Node>();
            public string Outcome { get; internal set; } = "";
            public bool HasCycle { get; internal set; }
            public bool HitDepthLimit { get; internal set; }
        }

        private readonly Dictionary<string, List<Node>> _byCatalogGuid =
            new Dictionary<string, List<Node>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<Node>> _byEntityGuid =
            new Dictionary<string, List<Node>>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<Node> Nodes { get; }
        public int CatalogGuidCount => _byCatalogGuid.Count;
        public int EntityGuidCount => _byEntityGuid.Count;

        private TemplateGraphIndex(List<Node> nodes)
        {
            Nodes = nodes;
            foreach (Node node in nodes)
            {
                Add(_byCatalogGuid, node.CatalogGuid, node);
                Add(_byEntityGuid, node.EntityGuid, node);
            }

            foreach (Node node in nodes)
                ResolveBase(node);
        }

        /// <summary>
        /// Builds a compact graph from parsed TPLE evidence. Catalog and entity GUID
        /// namespaces are intentionally kept separate.
        /// </summary>
        public static TemplateGraphIndex Build(IEnumerable<Descriptor> descriptors)
        {
            if (descriptors == null) throw new ArgumentNullException(nameof(descriptors));

            var nodes = new List<Node>();
            foreach (Descriptor descriptor in descriptors)
            {
                if (descriptor == null) continue;
                nodes.Add(new Node
                {
                    Path = descriptor.Path ?? "",
                    CatalogGuid = NormalizeCatalogGuid(descriptor.CatalogGuid),
                    EntityGuid = NormalizeRawGuid(descriptor.EntityGuid),
                    BaseTemplateGuid = NormalizeRawGuid(descriptor.BaseTemplateGuid)
                });
            }
            return new TemplateGraphIndex(nodes);
        }

        public IReadOnlyList<Node> FindCatalogGuid(string guid)
        {
            string key = NormalizeCatalogGuid(guid);
            return key.Length != 0 && _byCatalogGuid.TryGetValue(key, out var matches)
                ? matches
                : Array.Empty<Node>();
        }

        public IReadOnlyList<Node> FindEntityGuid(string guid)
        {
            string key = NormalizeRawGuid(guid);
            return key.Length != 0 && _byEntityGuid.TryGetValue(key, out var matches)
                ? matches
                : Array.Empty<Node>();
        }

        /// <summary>
        /// Follows only uniquely resolved RefTemplate links. It never picks one of
        /// several duplicate definitions and never combines property sets.
        /// </summary>
        public ChainResult GetBaseChain(Node start, int maxDepth = 64)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (maxDepth < 1) throw new ArgumentOutOfRangeException(nameof(maxDepth));

            var chain = new List<Node>();
            var visited = new HashSet<Node>();
            Node current = start;
            string outcome = "";

            while (chain.Count < maxDepth)
            {
                if (!visited.Add(current))
                {
                    outcome = "RefTemplate cycle detected at " + current.EntityGuid;
                    return Result(chain, outcome, true, false);
                }

                chain.Add(current);
                if (current.BaseStatus == ReferenceStatus.None)
                {
                    outcome = "Reached a template with no RefTemplate reference.";
                    return Result(chain, outcome, false, false);
                }
                if (current.BaseStatus == ReferenceStatus.Invalid)
                {
                    outcome = "RefTemplate contains an invalid GUID.";
                    return Result(chain, outcome, false, false);
                }
                if (current.BaseStatus == ReferenceStatus.Missing)
                {
                    outcome = "Base template GUID is not present in the index: " + current.BaseTemplateGuid;
                    return Result(chain, outcome, false, false);
                }
                if (current.BaseStatus == ReferenceStatus.Ambiguous)
                {
                    outcome = "Base template GUID has multiple definitions: " + current.BaseTemplateGuid;
                    return Result(chain, outcome, false, false);
                }

                current = current.BaseTemplate;
            }

            outcome = "RefTemplate chain exceeded the safety limit of " + maxDepth + " templates.";
            return Result(chain, outcome, false, true);
        }

        private void ResolveBase(Node node)
        {
            if (string.IsNullOrEmpty(node.BaseTemplateGuid) || IsZeroGuid(node.BaseTemplateGuid))
            {
                node.BaseStatus = ReferenceStatus.None;
                return;
            }

            if (node.BaseTemplateGuid.Length != 40 || !IsHex(node.BaseTemplateGuid))
            {
                node.BaseStatus = ReferenceStatus.Invalid;
                return;
            }

            if (!_byEntityGuid.TryGetValue(node.BaseTemplateGuid, out var candidates) || candidates.Count == 0)
            {
                node.BaseStatus = ReferenceStatus.Missing;
                return;
            }

            node.BaseCandidates = candidates;
            if (candidates.Count != 1)
            {
                node.BaseStatus = ReferenceStatus.Ambiguous;
                return;
            }

            node.BaseTemplate = candidates[0];
            node.BaseStatus = ReferenceStatus.Resolved;
        }

        private static ChainResult Result(List<Node> nodes, string outcome, bool cycle, bool limit) =>
            new ChainResult
            {
                Nodes = nodes.ToArray(),
                Outcome = outcome,
                HasCycle = cycle,
                HitDepthLimit = limit
            };

        private static void Add(Dictionary<string, List<Node>> index, string key, Node node)
        {
            if (string.IsNullOrEmpty(key) || IsZeroGuid(key)) return;
            if (!index.TryGetValue(key, out var matches))
                index.Add(key, matches = new List<Node>());
            matches.Add(node);
        }

        private static string NormalizeCatalogGuid(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string text = value.Trim().Trim('{', '}');
            if (Guid.TryParse(text, out Guid parsed))
                return parsed.ToString("D").ToLowerInvariant();

            string raw = NormalizeRawGuid(text);
            if (raw.Length != 40) return "";
            try
            {
                byte[] bytes = Convert.FromHexString(raw);
                return new Guid(bytes.AsSpan(0, 16)).ToString("D").ToLowerInvariant();
            }
            catch { return ""; }
        }

        private static string NormalizeRawGuid(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string text = value.Trim().Replace("-", "").Replace("{", "").Replace("}", "");
            return IsHex(text) ? text.ToUpperInvariant() : "";
        }

        private static bool IsZeroGuid(string value) =>
            string.IsNullOrEmpty(value) || value.All(c => c == '0');

        private static bool IsHex(string value) =>
            !string.IsNullOrEmpty(value) && value.All(Uri.IsHexDigit);
    }
}
