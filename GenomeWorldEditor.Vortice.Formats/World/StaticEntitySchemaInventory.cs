using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GenomeWorldEditor.Dx11.Formats.World
{
    /// <summary>
    /// Read-only inventory of static visual NODE records. This is evidence collection,
    /// not a donor selector and not a serializer.
    /// </summary>
    public static class StaticEntitySchemaInventory
    {
        public sealed class FieldShape
        {
            public string ClassName { get; init; } = "";
            public string FieldName { get; init; } = "";
            public string FieldType { get; init; } = "";
            public WorldFile.FieldValueKind ValueKind { get; init; }
            public int PayloadLength { get; init; }
            public bool HasDecodedValue { get; init; }
            public bool IsRemainder { get; init; }
            public string SampleText { get; internal set; } = "";
            public string SampleRawHex { get; internal set; } = "";
            public int Occurrences { get; internal set; }
        }

        public sealed class RecordShape
        {
            public string ClassSignature { get; init; } = "";
            public string SampleEntityName { get; internal set; } = "";
            public string SampleVisualName { get; internal set; } = "";
            public int Occurrences { get; internal set; }
            public readonly List<FieldShape> Fields = new List<FieldShape>();
        }

        public sealed class Report
        {
            public int FilesVisited { get; internal set; }
            public int FilesScanned { get; internal set; }
            public int FilesFailed { get; internal set; }
            public int EntitiesScanned { get; internal set; }
            public int StaticVisualEntities { get; internal set; }
            public int InvalidBodies { get; internal set; }
            public readonly List<RecordShape> Signatures = new List<RecordShape>();

            public string ToText()
            {
                var sb = new StringBuilder();
                sb.AppendLine("STATIC NODE SCHEMA INVENTORY");
                sb.Append("Files visited: ").AppendLine(FilesVisited.ToString(CultureInfo.InvariantCulture));
                sb.Append("Files parsed: ").AppendLine(FilesScanned.ToString(CultureInfo.InvariantCulture));
                sb.Append("Files failed: ").AppendLine(FilesFailed.ToString(CultureInfo.InvariantCulture));
                sb.Append("Entities scanned: ").AppendLine(EntitiesScanned.ToString(CultureInfo.InvariantCulture));
                sb.Append("Static visual entities: ").AppendLine(StaticVisualEntities.ToString(CultureInfo.InvariantCulture));
                sb.Append("Invalid/incomplete bodies: ").AppendLine(InvalidBodies.ToString(CultureInfo.InvariantCulture));
                foreach (RecordShape signature in Signatures)
                {
                    sb.AppendLine();
                    sb.Append("Signature (").Append(signature.Occurrences).Append("): ")
                        .AppendLine(signature.ClassSignature);
                    sb.Append("  sample entity: ").AppendLine(signature.SampleEntityName);
                    sb.Append("  sample visual: ").AppendLine(signature.SampleVisualName);
                    foreach (FieldShape field in signature.Fields)
                    {
                        sb.Append("  ").Append(field.ClassName).Append('.').Append(field.FieldName)
                            .Append(" : ").Append(field.FieldType)
                            .Append(" | ").Append(field.ValueKind)
                            .Append(" | bytes=").Append(field.PayloadLength.ToString(CultureInfo.InvariantCulture))
                            .Append(" | decoded=").Append(field.HasDecodedValue ? "yes" : "no")
                            .Append(" | remainder=").Append(field.IsRemainder ? "yes" : "no")
                            .Append(" | occurrences=").Append(field.Occurrences.ToString(CultureInfo.InvariantCulture));
                        if (field.SampleText.Length > 0) sb.Append(" | sample=").Append(field.SampleText);
                        if (field.SampleRawHex.Length > 0) sb.Append(" | raw16=").Append(field.SampleRawHex);
                        sb.AppendLine();
                    }
                }
                return sb.ToString();
            }
        }

        public static Report Build(IEnumerable<WorldFile> files)
        {
            var report = new Report();
            var signatures = new Dictionary<string, RecordShape>(StringComparer.Ordinal);
            if (files == null) return report;

            foreach (WorldFile file in files)
                Accumulate(report, signatures, file);

            Finish(report, signatures);
            return report;
        }

        /// <summary>
        /// Opens and inventories a sequence of NODE paths one at a time. Files are not
        /// retained after parsing, so a large game corpus does not require holding every
        /// WorldFile and its raw entity records in memory simultaneously.
        /// </summary>
        public static Report BuildFromPaths(
            IEnumerable<string> paths,
            Action<int, int, string> progress = null,
            Action<string> warning = null)
        {
            var report = new Report();
            var signatures = new Dictionary<string, RecordShape>(StringComparer.Ordinal);
            if (paths == null) return report;

            var unique = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (string.IsNullOrWhiteSpace(path) ||
                    !string.Equals(Path.GetExtension(path), ".node", StringComparison.OrdinalIgnoreCase))
                    continue;
                string full;
                try { full = Path.GetFullPath(path); }
                catch { full = path; }
                if (seen.Add(full)) unique.Add(full);
            }

            for (int i = 0; i < unique.Count; i++)
            {
                string path = unique[i];
                report.FilesVisited++;
                try
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    WorldFile file = WorldFile.Open(bytes, path);
                    if (file.IsLrent)
                        throw new InvalidDataException("Expected NODE but file has an LRENTDAT header.");
                    Accumulate(report, signatures, file);
                }
                catch (Exception ex)
                {
                    report.FilesFailed++;
                    if (warning != null) warning(path + ": " + ex.Message);
                }
                if (progress != null) progress(i + 1, unique.Count, path);
            }

            Finish(report, signatures);
            return report;
        }

        private static void Accumulate(
            Report report,
            Dictionary<string, RecordShape> signatures,
            WorldFile file)
        {
            if (file == null || file.IsLrent) return;
            report.FilesScanned++;
            for (int i = 0; i < file.Ents.Count; i++)
            {
                if (i >= file.Deleted.Count || file.Deleted[i]) continue;
                report.EntitiesScanned++;
                WorldFile.Entity entity = file.Ents[i];
                if (entity.Classes == null || !entity.Classes.Contains("eCVisualMeshStatic_PS", StringComparer.Ordinal))
                    continue;

                report.StaticVisualEntities++;
                WorldFile.EntityBody body = file.BodyOf(i);
                string signature = string.Join(" > ", body.Classes.Select(c => c.Name ?? ""));
                if (body.Classes.Count == 0 || body.Classes.Count != entity.Classes.Count)
                {
                    report.InvalidBodies++;
                    continue;
                }

                if (!signatures.TryGetValue(signature, out RecordShape shape))
                {
                    shape = new RecordShape
                    {
                        ClassSignature = signature,
                        SampleEntityName = entity.Name ?? "",
                        SampleVisualName = file.PictureOf(i).Tree ?? ""
                    };
                    signatures.Add(signature, shape);
                }
                shape.Occurrences++;

                foreach (WorldFile.ClassBody cls in body.Classes)
                {
                    foreach (WorldFile.Field field in cls.Fields)
                    {
                        bool remainder = string.Equals(field.Name, "Rest", StringComparison.Ordinal);
                        int payloadLength = field.DataSize;
                        if (remainder && !int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out payloadLength))
                            payloadLength = 0;
                        bool decoded = field.ValueKind != WorldFile.FieldValueKind.Unknown
                            && field.ValueKind != WorldFile.FieldValueKind.OpaqueBytes;
                        FieldShape existing = shape.Fields.FirstOrDefault(x =>
                            x.ClassName == cls.Name && x.FieldName == field.Name && x.FieldType == field.Type
                            && x.ValueKind == field.ValueKind && x.PayloadLength == payloadLength
                            && x.IsRemainder == remainder);
                        if (existing == null)
                        {
                            existing = new FieldShape
                            {
                                ClassName = cls.Name ?? "",
                                FieldName = field.Name ?? "",
                                FieldType = field.Type ?? "",
                                ValueKind = field.ValueKind,
                                PayloadLength = payloadLength,
                                HasDecodedValue = decoded,
                                IsRemainder = remainder
                            };
                            shape.Fields.Add(existing);
                        }
                        if (existing.SampleText.Length == 0 && !string.IsNullOrWhiteSpace(field.Text))
                        {
                            string sample = field.Text.Replace("\r", " ").Replace("\n", " ");
                            existing.SampleText = sample.Length > 160 ? sample.Substring(0, 160) + "…" : sample;
                        }
                        if (existing.SampleRawHex.Length == 0 && field.RawData != null && field.RawData.Length > 0)
                            existing.SampleRawHex = BitConverter.ToString(field.RawData, 0, Math.Min(16, field.RawData.Length));
                        existing.Occurrences++;
                    }
                }
            }
        }

        private static void Finish(Report report, Dictionary<string, RecordShape> signatures)
        {
            report.Signatures.AddRange(signatures.Values
                .OrderByDescending(x => x.Occurrences)
                .ThenBy(x => x.ClassSignature, StringComparer.Ordinal));
        }
    }
}
