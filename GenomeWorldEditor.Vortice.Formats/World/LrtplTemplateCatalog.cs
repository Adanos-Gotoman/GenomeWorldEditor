using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Read-only index of a .lrtpldatasc TemplateList. Source lines and identifiers
    /// are preserved; unresolved or ambiguous references are reported, never guessed.
    /// </summary>
    public static class LrtplTemplateCatalog
    {
        public enum EntryStatus
        {
            Resolved,
            NameMismatchGuidCandidate,
            Missing,
            GuidMismatch,
            UnreadableTemplate,
            AmbiguousFileName,
            AmbiguousGuid
        }

        public sealed class Entry
        {
            public int LineNumber { get; init; }
            public string RawLine { get; init; } = "";
            public string Guid { get; init; } = "";
            public string NRaw { get; init; } = "";
            public long? N { get; init; }
            public string FileName { get; init; } = "";
            public EntryStatus Status { get; internal set; }
            public string Diagnostic { get; internal set; } = "";
            public string? ResolvedPath { get; internal set; }
            public string[] Candidates { get; internal set; } = Array.Empty<string>();
            public bool DuplicateGuidInList { get; internal set; }
            public bool DuplicateFileNameInList { get; internal set; }
            public bool FileNameCaseMismatch { get; internal set; }
        }

        public sealed class Document
        {
            public string Path { get; init; } = "";
            public string EncodingName { get; init; } = "";
            public Entry[] Entries { get; init; } = Array.Empty<Entry>();
            public string[] Warnings { get; init; } = Array.Empty<string>();
            public int ResolvedCount => Entries.Count(e => e.Status == EntryStatus.Resolved);
            public int ProblemCount => Entries.Length - ResolvedCount;
        }

        private sealed class TemplateInfo
        {
            public string Path = "";
            public bool Readable;
            public string Error = "";
            public string[] HelperGuids = Array.Empty<string>();
        }

        public static Document Read(string listPath)
        {
            if (string.IsNullOrWhiteSpace(listPath))
                throw new ArgumentException("Template list path is empty.", nameof(listPath));
            if (!File.Exists(listPath))
                throw new FileNotFoundException("LRTPLDATASC file was not found.", listPath);

            string fullListPath = Path.GetFullPath(listPath);
            string directory = Path.GetDirectoryName(fullListPath)!;
            string[] siblingPaths = Directory.Exists(directory)
                ? Directory.EnumerateFiles(directory, "*.tple", SearchOption.TopDirectoryOnly).ToArray()
                : Array.Empty<string>();

            return ReadCore(
                File.ReadAllBytes(fullListPath),
                fullListPath,
                siblingPaths,
                path => File.Exists(path) ? File.ReadAllBytes(path) : null);
        }

        /// <summary>
        /// Reads a template list from any source (loose files, PAK/VFS, etc.).
        /// siblingTemplatePaths identifies files in the same logical folder; readTemplateBytes
        /// retrieves their bytes on demand. Paths are provenance keys, not rewritten filenames.
        /// </summary>
        public static Document Read(
            byte[] listBytes,
            string sourcePath,
            IEnumerable<string> siblingTemplatePaths,
            Func<string, byte[]?> readTemplateBytes)
        {
            if (listBytes == null) throw new ArgumentNullException(nameof(listBytes));
            if (string.IsNullOrWhiteSpace(sourcePath))
                throw new ArgumentException("Template list source path is empty.", nameof(sourcePath));
            if (siblingTemplatePaths == null) throw new ArgumentNullException(nameof(siblingTemplatePaths));
            if (readTemplateBytes == null) throw new ArgumentNullException(nameof(readTemplateBytes));

            return ReadCore(listBytes, sourcePath, siblingTemplatePaths.ToArray(), readTemplateBytes);
        }

        private static Document ReadCore(
            byte[] bytes,
            string sourcePath,
            IReadOnlyList<string> siblingTemplatePaths,
            Func<string, byte[]?> readTemplateBytes)
        {
            string text;
            string encodingName;
            try
            {
                text = new UTF8Encoding(false, true).GetString(bytes);
                encodingName = "UTF-8";
            }
            catch (DecoderFallbackException)
            {
                text = Encoding.Latin1.GetString(bytes);
                encodingName = "Latin-1";
            }

            var warnings = new List<string>();
            var lines = text.Replace("\\r\\n", "\\n").Replace('\\r', '\\n').Split('\\n');
            if (lines.Length == 0 || !string.Equals(lines[0].TrimStart('\\uFEFF'), "[TemplateList]", StringComparison.Ordinal))
                throw new InvalidDataException("LRTPLDATASC does not start with [TemplateList].");

            var entries = new List<Entry>();
            for (int i = 1; i < lines.Length; i++)
            {
                string raw = lines[i];
                if (string.IsNullOrWhiteSpace(raw)) continue;
                if (!TryParseLine(raw, out var entry, out string error))
                {
                    warnings.Add($"Line {i + 1}: {error}");
                    continue;
                }
                entries.Add(new Entry
                {
                    LineNumber = i + 1,
                    RawLine = raw,
                    Guid = entry.guid,
                    NRaw = entry.nRaw,
                    N = entry.n,
                    FileName = entry.fileName
                });
            }

            MarkListDuplicates(entries);
            ResolveEntries(siblingTemplatePaths, entries, warnings, readTemplateBytes);

            return new Document
            {
                Path = sourcePath,
                EncodingName = encodingName,
                Entries = entries.ToArray(),
                Warnings = warnings.ToArray()
            };
        }

        private static bool TryParseLine(string line, out (string guid, string nRaw, long? n, string fileName) value, out string error)
        {
            value = default;
            error = "";
            if (line.Length < 40 || line[0] != '{')
            {
                error = "Expected {guid}:N=file.tple.";
                return false;
            }

            int close = line.IndexOf('}');
            if (close != 37 || !Guid.TryParseExact(line.Substring(1, 36), "D", out _))
            {
                error = "Invalid 36-character GUID.";
                return false;
            }
            if (close + 3 >= line.Length || line[close + 1] != ':' )
            {
                error = "Missing ':' after GUID.";
                return false;
            }
            int equals = line.IndexOf('=', close + 2);
            if (equals < 0 || equals == close + 2 || equals == line.Length - 1)
            {
                error = "Missing N value or template filename.";
                return false;
            }

            string nRaw = line.Substring(close + 2, equals - close - 2);
            long? n = long.TryParse(nRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : null;
            if (n == null)
            {
                error = "N is not a signed 64-bit integer; raw value retained only in diagnostic.";
                return false;
            }

            string fileName = line.Substring(equals + 1);
            if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                fileName.Contains('/') || fileName.Contains('\\') ||
                fileName == "." || fileName == "..")
            {
                error = "Template entry must be a file name, not a path.";
                return false;
            }

            value = (line.Substring(1, 36).ToLowerInvariant(), nRaw, n, fileName);
            return true;
        }

        private static void MarkListDuplicates(List<Entry> entries)
        {
            foreach (var group in entries.GroupBy(e => e.Guid, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                foreach (var entry in group) entry.DuplicateGuidInList = true;

            foreach (var group in entries.GroupBy(e => e.FileName, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                foreach (var entry in group) entry.DuplicateFileNameInList = true;
        }

        private static void ResolveEntries(
            IReadOnlyList<string> siblingTemplatePaths,
            List<Entry> entries,
            List<string> warnings,
            Func<string, byte[]?> readTemplateBytes)
        {
            var files = siblingTemplatePaths
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToArray();
            var byName = files.GroupBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p, StringComparer.Ordinal).ToArray(), StringComparer.OrdinalIgnoreCase);

            var parsed = new Dictionary<string, TemplateInfo>(StringComparer.OrdinalIgnoreCase);
            TemplateInfo ReadTemplate(string path)
            {
                if (parsed.TryGetValue(path, out var cached)) return cached;
                var info = new TemplateInfo { Path = path };
                try
                {
                    byte[]? templateBytes = readTemplateBytes(path);
                    if (templateBytes == null)
                        throw new FileNotFoundException("Template bytes could not be read.", path);

                    var doc = TemplateFileReader.Parse(templateBytes, path);
                    info.HelperGuids = doc.Headers
                        .Where(h => h.HelperParent)
                        .Select(HeaderHelperGuid)
                        .Where(g => g.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                    info.Readable = true;
                }
                catch (Exception ex)
                {
                    info.Error = ex.Message;
                }
                parsed[path] = info;
                return info;
            }

            // Most list rows resolve by exact sibling filename. Build the expensive
            // folder-wide GUID index only if a filename is absent; this avoids parsing
            // every unrelated / _deleted TPLE for every ordinary layer.
            Dictionary<string, List<string>>? byGuid = null;
            void EnsureGuidIndex()
            {
                if (byGuid != null) return;
                byGuid = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (string file in files)
                {
                    var info = ReadTemplate(file);
                    foreach (string guid in info.HelperGuids)
                    {
                        if (!byGuid.TryGetValue(guid, out var candidates))
                            byGuid.Add(guid, candidates = new List<string>());
                        candidates.Add(file);
                    }
                }
            }

            foreach (var entry in entries)
            {
                if (byName.TryGetValue(entry.FileName, out var nameMatches))
                {
                    entry.Candidates = nameMatches;
                    if (nameMatches.Length > 1)
                    {
                        entry.Status = EntryStatus.AmbiguousFileName;
                        entry.Diagnostic = "Multiple files match the listed filename.";
                        continue;
                    }

                    var info = ReadTemplate(nameMatches[0]);
                    if (!info.Readable)
                    {
                        entry.Status = EntryStatus.UnreadableTemplate;
                        entry.Diagnostic = info.Error;
                        continue;
                    }
                    if (info.HelperGuids.Contains(entry.Guid, StringComparer.OrdinalIgnoreCase))
                    {
                        entry.Status = EntryStatus.Resolved;
                        entry.ResolvedPath = nameMatches[0];
                        entry.FileNameCaseMismatch = !string.Equals(
                            Path.GetFileName(nameMatches[0]), entry.FileName, StringComparison.Ordinal);
                        entry.Diagnostic = entry.FileNameCaseMismatch
                            ? "Filename and helper-header GUID match; filename case differs from disk."
                            : "Filename and helper-header GUID match.";
                    }
                    else
                    {
                        entry.Status = EntryStatus.GuidMismatch;
                        entry.Diagnostic = "Filename exists, but no helper header GUID matches the list GUID.";
                    }
                    continue;
                }

                EnsureGuidIndex();
                if (byGuid!.TryGetValue(entry.Guid, out var guidMatches))
                {
                    entry.Candidates = guidMatches.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if (entry.Candidates.Length == 1)
                    {
                        entry.Status = EntryStatus.NameMismatchGuidCandidate;
                        entry.Diagnostic = "GUID matches a helper header, but the listed filename does not exist. Candidate is advisory only.";
                    }
                    else
                    {
                        entry.Status = EntryStatus.AmbiguousGuid;
                        entry.Diagnostic = "GUID matches multiple helper headers; no file was selected.";
                    }
                }
                else
                {
                    entry.Status = EntryStatus.Missing;
                    entry.Diagnostic = "Neither the listed filename nor a folder-local helper GUID candidate was found.";
                }
            }

            foreach (var entry in entries)
            {
                if (entry.DuplicateGuidInList)
                    entry.Diagnostic = AppendDiagnostic(entry.Diagnostic, "GUID is repeated in this list.");
                if (entry.DuplicateFileNameInList)
                    entry.Diagnostic = AppendDiagnostic(entry.Diagnostic, "Filename is repeated in this list.");
            }
        }

        private static string AppendDiagnostic(string current, string extra) =>
            string.IsNullOrEmpty(current) ? extra : current + " " + extra;

        private static string HeaderHelperGuid(TemplateFileReader.Header header)
        {
            try
            {
                byte[] bytes = Convert.FromHexString(header.Guid);
                if (bytes.Length < 16) return "";
                return new Guid(bytes.AsSpan(0, 16)).ToString("D").ToLowerInvariant();
            }
            catch
            {
                return "";
            }
        }
    }
}
