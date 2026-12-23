using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>Reads the retail project chain: prj, prjdat, wrldatasc, then each sector .secdat. Does not move or rewrite files.</summary>
    public sealed class ProjectChain
    {
        public string ProjectPath = "";
        public string ActiveWorld = "";
        public readonly List<string> Worlds = new List<string>();
        public string WorldDirectory = "";
        public string SectorListPath = "";

        public string ProjectDataPath = "";
        public readonly List<Sector> Sectors = new List<Sector>();

        public sealed class Sector
        {
            public string Name = "";
            public bool Enabled;
            public string SecDatPath = "";

            public int NodeCount;
            public int LrentCount;

            public readonly List<string> NodeFiles = new();
            public readonly List<string> LrentdatFiles = new();

            public string Note = "";
        }

        public static ProjectChain Open(string prjPath)
        {
            if (string.IsNullOrWhiteSpace(prjPath) || !File.Exists(prjPath))
                throw new FileNotFoundException("prj not found", prjPath);

            var chain = new ProjectChain();
            chain.ProjectPath = prjPath;
            string dir = Path.GetDirectoryName(prjPath) ?? "";
            string prjdat = Path.Combine(dir, Path.GetFileNameWithoutExtension(prjPath) + ".prjdat");
            chain.ProjectDataPath = prjdat;

            if (!File.Exists(prjdat)) throw new FileNotFoundException("prjdat not found beside the prj", prjdat);

            string prjText = Encoding.Latin1.GetString(File.ReadAllBytes(prjPath));

            foreach (string name in StringsOf(File.ReadAllBytes(prjdat)))
            {
                if (name == "GENOMFLE" || name.Length < 2) continue;
                chain.Worlds.Add(name);
            }
            var worldMatches = new List<string>();
            foreach (string name in chain.Worlds)
            {
                if (prjText.IndexOf(name, StringComparison.Ordinal) >= 0)
                    worldMatches.Add(name);
            }
            if (worldMatches.Count == 0)
                throw new InvalidDataException("prj does not name a world from prjdat");
            if (worldMatches.Count != 1)
                throw new InvalidDataException(
                    $"prj world reference is ambiguous: {worldMatches.Count} names from prjdat occur in the project file");
            chain.ActiveWorld = worldMatches[0];

            chain.WorldDirectory = Path.Combine(dir, chain.ActiveWorld);
            chain.SectorListPath = Path.Combine(chain.WorldDirectory, chain.ActiveWorld + ".wrldatasc");

            if (!File.Exists(chain.SectorListPath))
                throw new FileNotFoundException("sector list not found", chain.SectorListPath);

            var secdatByStem = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.EnumerateFiles(chain.WorldDirectory, "*.secdat", SearchOption.AllDirectories))
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                if (!secdatByStem.TryGetValue(stem, out var matches))
                    secdatByStem.Add(stem, matches = new List<string>());
                matches.Add(file);
            }

            string listText = Encoding.Latin1.GetString(File.ReadAllBytes(chain.SectorListPath));

            foreach (string raw in listText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '[') continue;

                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string name = line.Substring(0, eq).Trim();
                string flag = line.Substring(eq + 1).Trim();
                bool on = flag.Equals("true", StringComparison.OrdinalIgnoreCase);

                if (!on && !flag.Equals("false", StringComparison.OrdinalIgnoreCase)) continue;

                var sector = new Sector();
                sector.Name = name;
                sector.Enabled = on;

                if (secdatByStem.TryGetValue(name, out var secMatches))
                {
                    if (secMatches.Count != 1)
                    {
                        sector.Note = $"ambiguous secdat: {secMatches.Count} files match this sector stem";
                    }
                    else
                    {
                        string secPath = secMatches[0];
                        sector.SecDatPath = secPath;
                        try
                        {
                            SecDat dat = SecDat.Read(File.ReadAllBytes(secPath));

                            sector.NodeFiles.AddRange(dat.NodeFiles);
                            sector.LrentdatFiles.AddRange(dat.LrentdatFiles);

                            sector.NodeCount = sector.NodeFiles.Count;
                            sector.LrentCount = sector.LrentdatFiles.Count;
                        }
                        catch (Exception ex)
                        {
                            sector.Note = ex.Message;
                        }
                    }
                }
                else sector.Note = "no secdat";
                chain.Sectors.Add(sector);
            }
            return chain;
        }

        static List<string> StringsOf(byte[] data)
        {
            var list = new List<string>();
            var sb = new StringBuilder();

            foreach (byte b in data)
            {
                if (b >= 32 && b < 127) sb.Append((char)b);
                else if (sb.Length > 0)
                {
                    list.Add(sb.ToString());
                    sb.Clear();
                }
            }
            if (sb.Length > 0) list.Add(sb.ToString());
            return list;
        }
    }
}
