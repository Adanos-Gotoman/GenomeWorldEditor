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

            chain.Worlds.AddRange(ReadWorlds(File.ReadAllBytes(prjdat)));
            chain.ActiveWorld = ReadActiveWorld(File.ReadAllBytes(prjPath));
            if (chain.Worlds.FindAll(n => string.Equals(n, chain.ActiveWorld, StringComparison.Ordinal)).Count != 1)
                throw new InvalidDataException("ActiveWorld must occur exactly once in PRJDAT");
            if (string.IsNullOrWhiteSpace(chain.ActiveWorld) || chain.ActiveWorld == "." ||
                chain.ActiveWorld == ".." || chain.ActiveWorld.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("invalid ActiveWorld directory name");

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

        // First-pass compiled layout measured in docs/re/prj/README.md.
        // Unsupported variants fail explicitly rather than falling back to ASCII scanning.
        static List<string> ReadWorlds(byte[] data)
        {
            var r = new ProjectReader(data);
            if (r.U16() != 1) throw new InvalidDataException("unsupported PRJDAT version");
            uint count = r.U32();
            if (count > (r.End - r.Position) / 2)
                throw new InvalidDataException("PRJDAT world count exceeds body");
            var worlds = new List<string>();
            for (uint j = 0; j < count; j++) worlds.Add(r.Str());
            if (r.Position != r.End) throw new InvalidDataException("unexpected PRJDAT body tail");
            return worlds;
        }

        static string ReadActiveWorld(byte[] data)
        {
            var r = new ProjectReader(data);
            if (r.U16() != 1 || r.U8() != 1 || r.U16() != 1 || r.U8() != 1 ||
                r.Str() != "gCProject" || r.U16() != 1 || r.U8() != 0 ||
                r.U16() != 0x53 || r.U16() != 0x53)
                throw new InvalidDataException("unsupported PRJ object header");
            uint size = r.U32();
            if (size != r.End - r.Position) throw new InvalidDataException("unexpected PRJ body size");
            if (r.U16() != 0x1E) throw new InvalidDataException("unsupported PRJ property list version");
            uint count = r.U32();
            if (count > (r.End - r.Position) / 10) throw new InvalidDataException("invalid PRJ property count");
            string active = null;
            for (uint j = 0; j < count; j++)
            {
                string name = r.Str(), type = r.Str();
                r.U16();
                uint length = r.U32();
                if (name == "ActiveWorld")
                {
                    if (active != null || type != "bCString" || length != 2)
                        throw new InvalidDataException("invalid or duplicate PRJ ActiveWorld");
                    active = r.Str();
                }
                else r.Skip(length);
            }
            if (r.U16() != 1 || r.Position != r.End || active == null)
                throw new InvalidDataException("invalid PRJ tail or missing ActiveWorld");
            return active;
        }

        sealed class ProjectReader
        {
            readonly byte[] data;
            readonly List<string> strings = new();
            public int Position { get; private set; }
            public int End { get; private set; }

            public ProjectReader(byte[] bytes)
            {
                data = bytes;
                End = data.Length;
                if (End < 14 || Encoding.ASCII.GetString(data, 0, 8) != "GENOMFLE")
                    throw new InvalidDataException("missing project GENOMFLE header");
                Position = 8;
                if (U16() != 1) throw new InvalidDataException("unsupported project wrapper version");
                uint offset = U32();
                if (offset < 14 || offset > data.Length - 5)
                    throw new InvalidDataException("invalid project string table offset");
                Position = (int)offset;
                if (U32() != 0xDEADBEEF || U8() != 1)
                    throw new InvalidDataException("invalid project string table header");
                uint count = U32();
                if (count > 65536 || count > (End - Position) / 2)
                    throw new InvalidDataException("invalid project string table count");
                for (uint j = 0; j < count; j++)
                {
                    int length = U16();
                    Require(length);
                    strings.Add(Encoding.Latin1.GetString(data, Position, length));
                    Position += length;
                }
                if (Position != End) throw new InvalidDataException("unexpected project string table tail");
                End = (int)offset;
                Position = 14;
            }

            void Require(int count)
            {
                if (count < 0 || count > End - Position)
                    throw new InvalidDataException($"truncated project data at 0x{Position:X}");
            }
            public byte U8() { Require(1); return data[Position++]; }
            public ushort U16() { Require(2); return (ushort)(U8() | U8() << 8); }
            public uint U32() { Require(4); return (uint)U16() | (uint)U16() << 16; }
            public void Skip(uint count)
            {
                if (count > End - Position) throw new InvalidDataException("project property exceeds body");
                Position += (int)count;
            }
            public string Str()
            {
                int index = U16();
                if (index >= strings.Count) throw new InvalidDataException("invalid project string index");
                return strings[index];
            }
        }
    }
}
