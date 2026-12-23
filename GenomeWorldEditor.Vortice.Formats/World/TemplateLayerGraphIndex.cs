using System;
using System.Collections.Generic;
using System.Linq;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Cross-layer index joining .lrtpldatasc rows to parsed TPLE definitions.
    /// The source layer and line are retained. A catalog row is joined only when
    /// its catalog GUID and the resolved TPLE path both match the parsed helper header.
    /// This does not associate placed NODE/LRENTDAT instances with templates.
    /// </summary>
    public sealed class TemplateLayerGraphIndex
    {
        public enum JoinStatus
        {
            Resolved,
            CatalogEntryNotResolved,
            TemplateMissingFromGraph,
            HelperGuidMismatch,
            AmbiguousTemplatePath
        }

        public sealed class Reference
        {
            public string LayerPath { get; internal set; } = "";
            public int LineNumber { get; internal set; }
            public string RawLine { get; internal set; } = "";
            public string CatalogGuid { get; internal set; } = "";
            public string FileName { get; internal set; } = "";
            public string NRaw { get; internal set; } = "";
            public LrtplTemplateCatalog.EntryStatus CatalogStatus { get; internal set; }
            public string CatalogDiagnostic { get; internal set; } = "";
            public JoinStatus Status { get; internal set; }
            public bool DuplicateGuidInLayer { get; internal set; }
            public bool SameGuidReferencedByOtherLayers { get; internal set; }
            public TemplateGraphIndex.Node Template { get; internal set; }
            public IReadOnlyList<TemplateGraphIndex.Node> Candidates { get; internal set; } =
                Array.Empty<TemplateGraphIndex.Node>();
        }

        private readonly Dictionary<string, List<Reference>> _byCatalogGuid =
            new Dictionary<string, List<Reference>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<Reference>> _byTemplatePath =
            new Dictionary<string, List<Reference>>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<Reference> References { get; }
        public int ResolvedCount => References.Count(x => x.Status == JoinStatus.Resolved);
        public int ProblemCount => References.Count - ResolvedCount;
        public int DuplicateCatalogGuidCount => _byCatalogGuid.Count(x => x.Value.Count > 1);
        public int TemplatesUsedByMultipleLayersCount =>
            _byTemplatePath.Count(x => x.Value.Select(r => r.LayerPath).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1);

        private TemplateLayerGraphIndex(List<Reference> references)
        {
            References = references;
            foreach (Reference reference in references)
            {
                Add(_byCatalogGuid, reference.CatalogGuid, reference);
                if (reference.Template != null)
                    Add(_byTemplatePath, reference.Template.Path, reference);
            }

            foreach (var group in _byCatalogGuid.Values)
            {
                bool duplicateInLayer = group.GroupBy(x => x.LayerPath, StringComparer.OrdinalIgnoreCase)
                    .Any(layer => layer.Count() > 1);
                var distinctLayers = group.Select(x => x.LayerPath)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count();
                foreach (Reference reference in group)
                {
                    reference.DuplicateGuidInLayer = duplicateInLayer;
                    reference.SameGuidReferencedByOtherLayers = distinctLayers > 1;
                }
            }
        }

        public static TemplateLayerGraphIndex Build(
            IEnumerable<LrtplTemplateCatalog.Document> layerDocuments,
            TemplateGraphIndex templateGraph)
        {
            if (layerDocuments == null) throw new ArgumentNullException(nameof(layerDocuments));
            if (templateGraph == null) throw new ArgumentNullException(nameof(templateGraph));

            var nodesByPath = templateGraph.Nodes
                .GroupBy(n => n.Path, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
            var references = new List<Reference>();

            foreach (var document in layerDocuments)
            {
                if (document == null) continue;
                foreach (var entry in document.Entries)
                {
                    var reference = new Reference
                    {
                        LayerPath = document.Path,
                        LineNumber = entry.LineNumber,
                        RawLine = entry.RawLine,
                        CatalogGuid = Normalize(entry.Guid),
                        FileName = entry.FileName,
                        NRaw = entry.NRaw,
                        CatalogStatus = entry.Status,
                        CatalogDiagnostic = entry.Diagnostic,
                        Status = JoinStatus.CatalogEntryNotResolved
                    };

                    if (entry.Status == LrtplTemplateCatalog.EntryStatus.Resolved &&
                        !string.IsNullOrWhiteSpace(entry.ResolvedPath))
                    {
                        if (!nodesByPath.TryGetValue(entry.ResolvedPath, out var candidates) || candidates.Length == 0)
                        {
                            reference.Status = JoinStatus.TemplateMissingFromGraph;
                        }
                        else if (candidates.Length != 1)
                        {
                            reference.Status = JoinStatus.AmbiguousTemplatePath;
                            reference.Candidates = candidates;
                        }
                        else if (!string.Equals(candidates[0].CatalogGuid, reference.CatalogGuid,
                                     StringComparison.OrdinalIgnoreCase))
                        {
                            reference.Status = JoinStatus.HelperGuidMismatch;
                            reference.Candidates = candidates;
                        }
                        else
                        {
                            reference.Status = JoinStatus.Resolved;
                            reference.Template = candidates[0];
                            reference.Candidates = candidates;
                        }
                    }

                    references.Add(reference);
                }
            }

            return new TemplateLayerGraphIndex(references);
        }

        public IReadOnlyList<Reference> FindCatalogGuid(string guid)
        {
            string key = Normalize(guid);
            return key.Length != 0 && _byCatalogGuid.TryGetValue(key, out var matches)
                ? matches
                : Array.Empty<Reference>();
        }

        public IReadOnlyList<Reference> FindTemplatePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return Array.Empty<Reference>();
            return _byTemplatePath.TryGetValue(path, out var matches)
                ? matches
                : Array.Empty<Reference>();
        }

        private static void Add(Dictionary<string, List<Reference>> index, string key, Reference value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!index.TryGetValue(key, out var matches))
                index.Add(key, matches = new List<Reference>());
            matches.Add(value);
        }

        private static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string text = value.Trim().Trim('{', '}');
            return Guid.TryParse(text, out Guid guid)
                ? guid.ToString("D").ToLowerInvariant()
                : "";
        }
    }
}
