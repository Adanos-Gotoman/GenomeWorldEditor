using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>Read-only projection of registered sectors and their exact sibling artifacts.
    /// No directory listing can add a layer to a sector, and no writer is involved.</summary>
    public sealed class SectorTreeInventory
    {
        public enum Resolution { Resolved, Missing, Invalid, Ambiguous }
        public sealed record Artifact(string Stem, string Role, string Extension, string Path,
            bool Header, int Ordinal, Resolution Status);
        public sealed record Sector(string Name, bool Enabled, string Manifest, string Note,
            IReadOnlyList<Artifact> Artifacts);

        public IReadOnlyList<Sector> Sectors { get; }
        private SectorTreeInventory(IReadOnlyList<Sector> sectors) => Sectors = sectors;

        public static SectorTreeInventory Build(ProjectChain chain)
        {
            var sectors = new List<Sector>();
            var duplicateNames = chain.Sectors.GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var source in chain.Sectors)
            {
                var files = new List<Artifact>();
                string note = source.Note ?? "";
                string manifest = source.SecDatPath ?? "";
                if (duplicateNames.Contains(source.Name))
                    note = "ambiguous sector registration (duplicate WRLDATASC name)";
                else if (manifest.Length != 0)
                {
                    string directory = Path.GetDirectoryName(manifest) ?? "";
                    void Add(string stem, string role, string extension, bool header, int ordinal)
                    {
                        bool valid = !string.IsNullOrWhiteSpace(stem) && stem != "." && stem != ".."
                            && stem.IndexOfAny(new[] { '/', '\\', ':', '\0', '<', '>', '"', '|', '?', '*' }) < 0
                            && stem.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
                            && !stem.EndsWith(".") && !stem.EndsWith(" ")
                            && !Path.IsPathRooted(stem);
                        string path = valid ? Path.Combine(directory, stem + extension) : "";
                        files.Add(new Artifact(stem ?? "", role, extension, path, header, ordinal,
                            !valid ? Resolution.Invalid : File.Exists(path) ? Resolution.Resolved : Resolution.Missing));
                    }

                    // SEC is the sector header, not another layer manifest.
                    Add(Path.GetFileNameWithoutExtension(manifest), "Sector header", ".sec", true, -1);
                    if (note.Length == 0)
                    {
                        for (int i = 0; i < source.LrentdatFiles.Count; i++)
                        {
                            string stem = source.LrentdatFiles[i];
                            Add(stem, "Dynamic header", ".lrent", true, i);
                            Add(stem, "Dynamic entities", ".lrentdat", false, i);
                        }
                        for (int i = 0; i < source.NodeFiles.Count; i++)
                        {
                            string stem = source.NodeFiles[i];
                            Add(stem, "Geometry header", ".lrgeo", true, i);
                            Add(stem, "Geometry bounds", ".lrgeodat", false, i);
                            // NODE is the same-stem spatial entity association, not a third manifest list.
                            Add(stem, "Spatial entities", ".node", false, i);
                        }
                    }
                }
                else if (note.Length == 0) note = "missing SECDAT";
                sectors.Add(new Sector(source.Name, source.Enabled, manifest, note, files));
            }

            // Do not bind a physical artifact to the first of several registrations.
            var ambiguous = sectors.SelectMany(s => s.Artifacts)
                .Where(a => a.Path.Length != 0)
                .GroupBy(a => a.Path, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return new SectorTreeInventory(sectors.Select(s => s with
            {
                Artifacts = s.Artifacts.Select(a => ambiguous.Contains(a.Path)
                    ? a with { Status = Resolution.Ambiguous } : a).ToArray()
            }).ToArray());
        }
    }
}
