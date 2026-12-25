using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>
/// Builds the read-only, project-wide target indexes used by eCEntityProxy and
/// eCTemplateEntityProxy. It never rewrites source files and never guesses duplicate targets.
/// </summary>
internal sealed class EntityProxyCatalog
{
    internal EntityProxyResolver Resolver { get; }
    internal TemplateCreatorStampResolver CreatorStampResolver { get; }
    internal int EntityFilesRead { get; }
    internal int EntityFilesFailed { get; }
    internal string[] EntityFileIssues { get; }
    internal int EntityTargets { get; }
    internal int TemplateFilesRead { get; }
    internal int TemplateFilesFailed { get; }
    internal int TemplateTargets { get; }

    private EntityProxyCatalog(
        EntityProxyResolver resolver,
        TemplateCreatorStampResolver creatorStampResolver,
        int entityFilesRead, int entityFilesFailed, string[] entityFileIssues, int entityTargets,
        int templateFilesRead, int templateFilesFailed, int templateTargets)
    {
        Resolver = resolver;
        CreatorStampResolver = creatorStampResolver;
        EntityFilesRead = entityFilesRead;
        EntityFilesFailed = entityFilesFailed;
        EntityFileIssues = entityFileIssues ?? Array.Empty<string>();
        EntityTargets = entityTargets;
        TemplateFilesRead = templateFilesRead;
        TemplateFilesFailed = templateFilesFailed;
        TemplateTargets = templateTargets;
    }

    internal string Summary =>
        $"Proxy index: entities {EntityTargets:N0} from {EntityFilesRead:N0} layer files" +
        (EntityFilesFailed == 0 ? "" : $" ({EntityFilesFailed:N0} failed)") +
        $"; templates {TemplateTargets:N0} from {TemplateFilesRead:N0} TPLE files" +
        (TemplateFilesFailed == 0 ? "" : $" ({TemplateFilesFailed:N0} failed)") + ".";

    internal static EntityProxyCatalog Build(
        EntityAdminSource.Project project,
        WpfResourceResolver? resources,
        CancellationToken token,
        IProgress<string>? progress = null)
    {
        if (project == null) throw new ArgumentNullException(nameof(project));

        var entities = new List<EntityProxyResolver.Target>();
        var entityFileIssues = new List<string>();
        int entityRead = 0, entityFailed = 0;
        string[] layerPaths = project.EnumerateLayerPaths();
        for (int i = 0; i < layerPaths.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            string path = layerPaths[i];
            byte[]? fileBytes = null;
            try
            {
                fileBytes = File.ReadAllBytes(path);
                var file = WorldFile.Open(fileBytes, path);
                foreach (var entity in file.Ents)
                {
                    if (entity.Guid == null || entity.Guid.Length != 16) continue;
                    entities.Add(new EntityProxyResolver.Target
                    {
                        Guid = (byte[])entity.Guid.Clone(),
                        Name = entity.Name ?? "",
                        Path = path
                    });
                }
                entityRead++;
            }
            catch (Exception ex)
            {
                entityFailed++;
                int length = fileBytes?.Length ?? 0;
                string header = fileBytes == null || fileBytes.Length == 0
                    ? "(unreadable)"
                    : Convert.ToHexString(fileBytes, 0, Math.Min(fileBytes.Length, 24));
                string format = fileBytes == null || fileBytes.Length < 2
                    ? "unknown"
                    : System.Text.Encoding.ASCII.GetString(fileBytes, 0, Math.Min(fileBytes.Length, 8))
                        .TrimEnd('\0', ' ');
                entityFileIssues.Add(path + " — bytes=" + length.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + "; signature=" + format
                    + "; head=" + header
                    + "; parser=" + ex.GetType().Name + ": " + ex.Message);
            }
            if ((i + 1) % 100 == 0)
                progress?.Report($"Proxy index: world layers {i + 1:N0}/{layerPaths.Length:N0}...");
        }

        var templates = new List<EntityProxyResolver.Target>();
        var creatorStampTemplates = new List<TemplateCreatorStampResolver.Target>();
        int templateRead = 0, templateFailed = 0;
        if (resources != null)
        {
            var entries = resources.EnumerateEntries()
                .Where(x => x.name.EndsWith(".tple", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenDiskPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                var entry = entries[i];
                // EnumerateEntries yields loose files before PAK entries. The first exact
                // virtual path is authoritative; same-name PAK copies are not double-counted.
                if (!seenNames.Add(entry.name.Replace('\\', '/').TrimStart('/'))) continue;
                if (entry.source == "disk")
                {
                    string physicalPath = Path.GetFullPath(entry.location);
                    if (!seenDiskPaths.Add(physicalPath)) continue;
                }
                try
                {
                    byte[]? bytes = resources.ReadEntryBytes(entry.name, entry.source);
                    if (bytes == null) { templateFailed++; continue; }
                    var document = TemplateFileReader.Parse(bytes, entry.location);
                    // A TPLE may contain several non-helper entity headers. Index every one;
                    // EntityHeader is only a convenience accessor for the primary header.
                    foreach (var header in document.Headers.Where(h => !h.HelperParent))
                    {
                        if (string.IsNullOrWhiteSpace(header.Guid) || header.Guid.Length < 32) continue;
                        creatorStampTemplates.Add(new TemplateCreatorStampResolver.Target
                        {
                            GuidHex = header.Guid,
                            Name = header.Name ?? "",
                            Path = entry.location
                        });
                        // Proxy target identity is the first 16 bytes of the measured 20-byte
                        // non-helper TPLE entity-header GUID. The helper/catalog GUID is excluded.
                        byte[] guid = Convert.FromHexString(header.Guid.Substring(0, 32));
                        templates.Add(new EntityProxyResolver.Target
                        {
                            Guid = guid,
                            Name = header.Name ?? "",
                            Path = entry.location,
                            IsHelperTemplate = false
                        });
                    }
                    templateRead++;
                }
                catch { templateFailed++; }
                if ((i + 1) % 250 == 0)
                    progress?.Report($"Proxy index: TPLE resources {i + 1:N0}/{entries.Length:N0}...");
            }
        }

        token.ThrowIfCancellationRequested();
        return new EntityProxyCatalog(
            new EntityProxyResolver(entities, templates),
            new TemplateCreatorStampResolver(creatorStampTemplates),
            entityRead, entityFailed, entityFileIssues.ToArray(), entities.Count,
            templateRead, templateFailed, templates.Count);
    }
}
