using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;
using static GenomeWorldEditor.Dx11.Wpf.UI.EntityAdminSource;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class EntityAdminView : UserControl
{
    private ProjectContext _context = new();
    private WpfResourceResolver? _resolver;
    private EntityProxyCatalog? _proxyCatalog;
    private CancellationTokenSource? _proxyCatalogRequest;
    private int _proxyCatalogVersion;
    private int _templateScanVersion;
    private int _templateCardVersion;
    private readonly List<TemplateRow> _templates = new();
    private bool _showingTemplates;
    private List<Property>? _templateFields;
    private int _templateHeaderCount;
    private CancellationTokenSource? _templateAudit;
    private Dictionary<string, List<TemplateRow>> _templateGuids = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<TemplateRow>> _templateReferrers = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<TemplateRow>> _templateCanonicalGuids = new(StringComparer.OrdinalIgnoreCase);
    private TemplateGraphIndex? _templateGraph;
    private TemplateFileReader.Document? _selectedTemplateDocument;

    private sealed class TemplateRow
    {
        public string Name { get; init; } = "";
        public string Caption { get; init; } = "";
        public string DiskPath { get; init; } = "";
        public long Size { get; init; }
    }

    internal void BindContext(ProjectContext context)
    {
        _proxyCatalogRequest?.Cancel();
        _proxyCatalogRequest = null;
        _proxyCatalog = null;
        _proxyCatalogVersion++;
        _context = context;
        _project = null;
        _worldProject = context.Chain?.ProjectPath;
        _selection = null;
        SectorList.ItemsSource = null;
        SectorPanel.Visibility = Visibility.Collapsed;
        BeginLoad(_worldProject ?? "");
        Status.Text = "Open a project or select an entity.";
    }

    internal void InvalidateSource(string path)
    {
        if (_source == null || !_source.Rows.Any(r =>
            string.Equals(r.Head.Home, path, StringComparison.OrdinalIgnoreCase))) return;
        BeginLoad(_source.PathName);
        _proxyCatalog = null;
        if (_project != null) BuildProxyCatalog(_project);
        Status.Text = "Layer saved. Rebuilding proxy index.";
    }

    private EntityAdminSource? _source;
    private string? _worldProject;
    private EntityAdminSource.Project? _project;
    private LoadedScene.Item? _selection;
    private Func<string, string?>? _focus;
    private CancellationTokenSource? _search;
    private int _loadVersion, _cardVersion;
    private bool _resetting;
    private Card? _card;
    private Row? Current => Results.SelectedItem as Row;

    public EntityAdminView()
    {
        InitializeComponent();
        Inspector.Visibility = Visibility.Hidden;
        All.Checked += SearchChanged;
        StaticOnly.Checked += SearchChanged;
        DynamicOnly.Checked += SearchChanged;
        Status.Text = "Open .prj, .secdat, .node or .lrentdat to inspect Gothic 3 entities.";
    }

    internal void Attach(string? project, LoadedScene.Item? selection, Func<string, string?> focus, WpfResourceResolver? resolver = null)
    {
        _resolver = resolver;
        _focus = focus;
        if (_project != null && _proxyCatalog == null && _proxyCatalogRequest == null)
            BuildProxyCatalog(_project);
        _selection = selection;
        _worldProject = project;
        SelectionButton.IsEnabled = selection != null;
        ProjectButton.ToolTip = project ?? "Choose a Gothic 3 project";
    }

    private static bool IsSector(string path) => Path.GetExtension(path).ToLowerInvariant() is ".node" or ".lrentdat";

    private int BeginLoad(string path)
    {
        _loadVersion++;
        _cardVersion++;
        ResetFilters();
        _source = null;
        _card = null;
        Fields.ItemsSource = null;
        Results.ItemsSource = null;
        Inspector.Visibility = Visibility.Hidden;
        Total.Text = "ENTITIES";
        SourceLabel.Text = path;
        SourceLabel.ToolTip = path;
        Status.Text = "Reading…";
        return _loadVersion;
    }

    private async void BuildProxyCatalog(EntityAdminSource.Project project)
    {
        _proxyCatalogRequest?.Cancel();
        var request = new CancellationTokenSource();
        _proxyCatalogRequest = request;
        int version = ++_proxyCatalogVersion;
        var token = request.Token;
        var resources = _resolver;
        Status.Text = "Building project-wide proxy indexes…";
        Status.ToolTip = null;
        var progress = new Progress<string>(message =>
        {
            if (_proxyCatalogRequest == request && version == _proxyCatalogVersion)
                Status.Text = message;
        });
        try
        {
            var catalog = await Task.Run(
                () => EntityProxyCatalog.Build(project, resources, token, progress), token);
            if (token.IsCancellationRequested || version != _proxyCatalogVersion) return;
            _proxyCatalog = catalog;
            Status.Text = catalog.Summary;
            Status.ToolTip = catalog.EntityFileIssues.Length == 0
                ? null
                : string.Join(Environment.NewLine, catalog.EntityFileIssues.Take(30));
            if (Current != null) SelectedEntity(this, null!);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (version == _proxyCatalogVersion)
                Status.Text = "Proxy index failed — " + ex.Message;
        }
        finally
        {
            if (_proxyCatalogRequest == request) _proxyCatalogRequest = null;
            request.Dispose();
        }
    }

    private async Task Load(string path, string guid = "", EntityAdminSource.Project? project = null)
    {
        var context = _context;
        int version = BeginLoad(path);
        if (project == null)
        {
            _proxyCatalogRequest?.Cancel();
            _proxyCatalogRequest = null;
            _proxyCatalog = null;
            _proxyCatalogVersion++;
            _project = null;
            SectorList.ItemsSource = null;
            SectorPanel.Visibility = Visibility.Collapsed;
        }
        try
        {
            if (path.EndsWith(".prj", StringComparison.OrdinalIgnoreCase))
            {
                var opened = await Task.Run(() => new EntityAdminSource.Project(path, context));
                if (version != _loadVersion) return;
                _project = opened;
                BuildProxyCatalog(opened);
                SectorPanel.Visibility = Visibility.Visible;
                SectorSearch.Clear();
                SectorList.ItemsSource = opened.Sectors;
                Status.Text = $"{opened.Sectors.Length} sectors. Select a sector to inspect its entities.";
                return;
            }
            var source = await Task.Run(() => new EntityAdminSource(path, context, project));
            if (version != _loadVersion) return;
            _source = source;
            if (source.Issues.Count != 0)
            {
                SourceLabel.Text = $"⚠ {source.Issues.Count} file issues   " + path;
                SourceLabel.ToolTip = string.Join(Environment.NewLine, source.Issues.Take(30));
            }
            Present(source.Rows, guid);
        }
        catch (Exception ex)
        {
            if (version == _loadVersion) Status.Text = "Cannot open source — " + ex.Message;
        }
    }

    private void ShowEntities(object sender, RoutedEventArgs e)
    {
        LineageButton.Visibility = Visibility.Collapsed;
        _templateAudit?.Cancel();
        _showingTemplates = false;
        ++_templateCardVersion;
        _templateFields = null;
        DisplayFields();
        TemplatePanel.Visibility = Visibility.Collapsed;
        SectorPanel.Visibility = _project == null ? Visibility.Collapsed : Visibility.Visible;
        Total.Visibility = Search.Visibility = StaticOnly.Visibility = DynamicOnly.Visibility = Visibility.Visible;
        Results.Visibility = Visibility.Visible;
        Inspector.Visibility = Current == null ? Visibility.Hidden : Visibility.Visible;
        Status.Text = "Entity browser.";
    }

    private void ShowTemplates(object sender, RoutedEventArgs e)
    {
        ++_templateCardVersion;
        LineageButton.Visibility = Visibility.Visible;
        LineageButton.IsEnabled = true;
        _showingTemplates = true;
        ++_cardVersion;
        _templateFields = null;
        Fields.ItemsSource = null;
        SectorPanel.Visibility = Visibility.Collapsed;
        Total.Visibility = Search.Visibility = StaticOnly.Visibility = DynamicOnly.Visibility = Visibility.Collapsed;
        Results.Visibility = Visibility.Collapsed;
        Inspector.Visibility = Visibility.Hidden;
        TemplatePanel.Visibility = Visibility.Visible;
        ParentButton.Content = "Base template";
        ChildButton.Content = "Child headers";
        CreatorButton.Content = "Referenced by";
        LoadTemplateIndex();
    }

    private void BrowseTemplateLayers(object sender, RoutedEventArgs e)
    {
        if (_resolver == null)
        {
            Status.Text = "Template layer browser requires an attached project resource resolver.";
            return;
        }

        var browser = new TemplateLayerBrowserWindow(_resolver);
        var owner = Window.GetWindow(this);
        if (owner != null) browser.Owner = owner;
        browser.Show();
    }

    private async void LoadTemplateIndex()
    {
        _templateAudit?.Cancel();
        _templateGuids.Clear();
        _templateReferrers.Clear();
        _templateCanonicalGuids.Clear();
        _templateGraph = null;
        _selectedTemplateDocument = null;
        int version = ++_templateScanVersion;
        _templates.Clear();
        TemplateResults.ItemsSource = null;
        TemplateCount.Text = "Scanning configured Data folders…";
        var roots = _resolver?.Roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            ?? Array.Empty<string>();
        try
        {
            var rows = await Task.Run(() =>
            {
                var found = new List<TemplateRow>();
                var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string root in roots)
                {
                    var options = new EnumerationOptions
                    {
                        RecurseSubdirectories = true,
                        IgnoreInaccessible = true,
                        ReturnSpecialDirectories = false,
                        AttributesToSkip = FileAttributes.ReparsePoint
                    };
                    foreach (string file in Directory.EnumerateFiles(root, "*.tple", options))
                    {
                        try
                        {
                            string fullPath = Path.GetFullPath(file);
                            if (!seenFiles.Add(fullPath)) continue;
                            var info = new FileInfo(file);
                            string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                            found.Add(new TemplateRow
                            {
                                Name = relative,
                                Caption = root + "  |  " + info.Length.ToString("N0") + " bytes",
                                DiskPath = file,
                                Size = info.Length
                            });
                        }
                        catch { }
                    }
                }
                return found.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
            });
            if (version != _templateScanVersion || !_showingTemplates) return;
            _templates.AddRange(rows);
            ApplyTemplateFilter();
            if (_templates.Count == 0)
                TemplateCount.Text = roots.Length == 0
                    ? "No Data folders configured. Set the Data root in Settings."
                    : "No .tple files found in configured Data folders.";
            Status.Text = $"Read-only template catalogue: {_templates.Count:N0} disk templates.";
        }
        catch (Exception ex)
        {
            if (version == _templateScanVersion)
                TemplateCount.Text = "Template scan failed: " + ex.Message;
        }
    }

    private async void AuditTemplates(object sender, RoutedEventArgs e)
    {
        if (_templateAudit != null) { _templateAudit.Cancel(); return; }
        if (_templates.Count == 0) return;
        using var request = new CancellationTokenSource();
        _templateAudit = request;
        var token = request.Token;
        int version = _templateScanVersion;
        var snapshot = _templates.ToArray();
        AuditButton.Content = "Cancel audit";
        var progress = new Progress<string>(message =>
        {
            if (_templateAudit == request && _showingTemplates && version == _templateScanVersion)
                Status.Text = message;
        });
        try
        {
            var result = await Task.Run(() =>
            {
                var index = new Dictionary<string, List<TemplateRow>>(StringComparer.OrdinalIgnoreCase);
                var referrers = new Dictionary<string, List<TemplateRow>>(StringComparer.OrdinalIgnoreCase);
                var referenceCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var canonical = new Dictionary<string, List<TemplateRow>>(StringComparer.OrdinalIgnoreCase);
                var graphDescriptors = new List<TemplateGraphIndex.Descriptor>();
                var issues = new List<string>();
                int ok = 0, failed = 0, warned = 0, decoded = 0, raw = 0;
                int headers = 0, helperHeaders = 0, referenceLinks = 0, resolvedLinks = 0, unresolvedLinks = 0;
                foreach (var row in snapshot)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        var doc = TemplateFileReader.Read(row.DiskPath);
                        var catalogHeader = doc.CatalogHeader;
                        var entityHeader = doc.EntityHeader;
                        graphDescriptors.Add(new TemplateGraphIndex.Descriptor
                        {
                            Path = row.DiskPath,
                            CatalogGuid = catalogHeader?.Guid ?? "",
                            EntityGuid = entityHeader?.Guid ?? "",
                            BaseTemplateGuid = entityHeader?.RefTemplate ?? ""
                        });
                        foreach (var header in doc.Headers)
                        {
                            headers++;
                            string id = header.Guid;
                            if (!string.IsNullOrWhiteSpace(id) && id.Any(c => c != '0'))
                            {
                                if (!index.TryGetValue(id, out var matches))
                                    index[id] = matches = new List<TemplateRow>();
                                if (!matches.Any(x => string.Equals(x.DiskPath, row.DiskPath, StringComparison.OrdinalIgnoreCase))) matches.Add(row);
                                if (header.HelperParent) helperHeaders++;
                                else
                                {
                                    if (!canonical.TryGetValue(id, out var definitions))
                                        canonical[id] = definitions = new List<TemplateRow>();
                                    if (!definitions.Any(x => string.Equals(x.DiskPath, row.DiskPath, StringComparison.OrdinalIgnoreCase))) definitions.Add(row);
                                }
                            }
                            if (!string.IsNullOrWhiteSpace(header.RefTemplate) && header.RefTemplate.Any(c => c != '0'))
                            {
                                referenceLinks++;
                                referenceCounts[header.RefTemplate] = referenceCounts.TryGetValue(header.RefTemplate, out int count) ? count + 1 : 1;
                                if (!referrers.TryGetValue(header.RefTemplate, out var sources))
                                    referrers[header.RefTemplate] = sources = new List<TemplateRow>();
                                if (!sources.Any(x => string.Equals(x.DiskPath, row.DiskPath, StringComparison.OrdinalIgnoreCase))) sources.Add(row);
                            }
                            foreach (var p in header.Properties)
                                if (p.Value != null) decoded++; else raw++;
                        }
                        if (doc.Warnings.Length != 0)
                        {
                            warned++;
                            foreach (var warning in doc.Warnings) issues.Add(row.DiskPath + " | WARNING | " + warning);
                        }
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        issues.Add(row.DiskPath + " | ERROR | " + ex.Message);
                    }
                    if ((ok + failed) % 100 == 0)
                        ((IProgress<string>)progress).Report($"Audit {ok + failed:N0}/{snapshot.Length:N0}: {ok:N0} parsed, {failed:N0} errors");
                }
                int ambiguous = canonical.Count(x => x.Value.Count > 1);
                var graph = TemplateGraphIndex.Build(graphDescriptors);
                var duplicateCatalogGuids = graph.Nodes
                    .Where(n => !string.IsNullOrEmpty(n.CatalogGuid))
                    .GroupBy(n => n.CatalogGuid, StringComparer.OrdinalIgnoreCase)
                    .Where(g => g.Count() > 1).ToArray();
                foreach (var duplicate in duplicateCatalogGuids)
                    issues.Add("DUPLICATE CATALOG/HELPER GUID " + duplicate.Key + " | " + string.Join(" | ", duplicate.Select(n => n.Path)));
                foreach (var pair in referrers)
                {
                    if (canonical.TryGetValue(pair.Key, out var targets))
                    {
                        resolvedLinks += referenceCounts.TryGetValue(pair.Key, out int count) ? count : pair.Value.Count;
                        if (targets.Count > 1) issues.Add("AMBIGUOUS REFERENCE " + pair.Key + " | sources: " + string.Join(" | ", pair.Value.Select(x => x.DiskPath)) + " | targets: " + string.Join(" | ", targets.Select(x => x.DiskPath)));
                    }
                    else
                    {
                        unresolvedLinks += referenceCounts.TryGetValue(pair.Key, out int count) ? count : pair.Value.Count;
                        issues.Add("UNRESOLVED REFERENCE " + pair.Key + " | " + string.Join(" | ", pair.Value.Select(x => x.DiskPath)));
                    }
                }
                int graphResolved = graph.Nodes.Count(n => n.BaseStatus == TemplateGraphIndex.ReferenceStatus.Resolved);
                int graphMissing = graph.Nodes.Count(n => n.BaseStatus == TemplateGraphIndex.ReferenceStatus.Missing);
                int graphAmbiguous = graph.Nodes.Count(n => n.BaseStatus == TemplateGraphIndex.ReferenceStatus.Ambiguous);
                int graphInvalid = graph.Nodes.Count(n => n.BaseStatus == TemplateGraphIndex.ReferenceStatus.Invalid);
                string summary = $"Templates: {snapshot.Length:N0}; parsed: {ok:N0}; errors: {failed:N0}; warnings: {warned:N0}; headers: {headers:N0} (helper: {helperHeaders:N0}); decoded fields: {decoded:N0}; raw fields: {raw:N0}; header GUID keys: {index.Count:N0}; catalog/helper GUID keys: {graph.CatalogGuidCount:N0}; duplicate catalog/helper GUIDs: {duplicateCatalogGuids.Length:N0}; entity GUID keys: {graph.EntityGuidCount:N0}; canonical GUID keys: {canonical.Count:N0}; duplicate canonical GUIDs across files: {ambiguous:N0}; header reference links: {referenceLinks:N0}; header resolved: {resolvedLinks:N0}; header unresolved: {unresolvedLinks:N0}; entity RefTemplate graph: resolved {graphResolved:N0}, missing {graphMissing:N0}, ambiguous {graphAmbiguous:N0}, invalid {graphInvalid:N0}";
                foreach (var pair in canonical.Where(x => x.Value.Count > 1))
                    issues.Add("DUPLICATE TEMPLATE GUID " + pair.Key + " | " + string.Join(" | ", pair.Value.Select(x => x.DiskPath)));
                string report = Path.Combine(Path.GetTempPath(), "GWE-template-audit-" + Guid.NewGuid().ToString("N") + ".txt");
                File.WriteAllLines(report, new[] { summary }.Concat(issues));
                return (index, referrers, canonical, graph, summary, report);
            }, token);
            if (token.IsCancellationRequested || version != _templateScanVersion || !_showingTemplates) return;
            _templateGuids = result.index;
            _templateReferrers = result.referrers;
            _templateCanonicalGuids = result.canonical;
            _templateGraph = result.graph;
            if (_selectedTemplateDocument != null)
            {
                string selectedGuid = _selectedTemplateDocument.ReferenceHeader?.Guid ?? "";
                CreatorButton.IsEnabled = !string.IsNullOrWhiteSpace(selectedGuid) && _templateReferrers.ContainsKey(selectedGuid);
            }
            Status.Text = result.summary + " | Report: " + result.report;
            AuditButton.ToolTip = result.report;
        }
        catch (OperationCanceledException) { if (_showingTemplates) Status.Text = "Template audit cancelled."; }
        catch (Exception ex) { if (_showingTemplates) Status.Text = "Template audit failed: " + ex.Message; }
        finally { _templateAudit = null; AuditButton.Content = "Audit templates"; }
    }

    private void FilterTemplates(object sender, TextChangedEventArgs e) => ApplyTemplateFilter();

    private void ApplyTemplateFilter()
    {
        if (!_showingTemplates) return;
        string q = TemplateSearch.Text.Trim();
        var rows = string.IsNullOrEmpty(q) ? _templates :
            _templates.Where(x => Has(x.Name, q) || Has(x.Caption, q) || (_templateGuids.TryGetValue(q, out var matches) && matches.Contains(x))).ToList();
        TemplateResults.ItemsSource = rows;
        TemplateCount.Text = $"ORIGINAL TEMPLATES   {rows.Count:N0} / {_templates.Count:N0}";
    }

    private async void SelectedTemplate(object sender, SelectionChangedEventArgs e)
    {
        if (TemplateResults.SelectedItem is not TemplateRow row) return;
        int version = ++_templateCardVersion;
        _templateFields = null;
        _selectedTemplateDocument = null;
        FieldSearch.Clear();
        Inspector.Visibility = Visibility.Hidden;
        Heading.Text = Path.GetFileNameWithoutExtension(row.Name);
        Metadata.Text = $"Template path  {row.Name}\nData file      {row.DiskPath}\nFile size      {row.Size:N0} bytes\nSource         Loose Data folder";
        Fields.ItemsSource = null;
        Sets.Text = "Reading TPLE structure…";
        Detail.Clear();
        Status.Text = "Parsing original template…";
        try
        {
            var document = await Task.Run(() => TemplateFileReader.Read(row.DiskPath));
            if (!_showingTemplates || version != _templateCardVersion || TemplateResults.SelectedItem != row) return;
            _selectedTemplateDocument = document;
            ParentButton.Content = "Base template";
            ChildButton.Content = "Child headers";
            CreatorButton.Content = "Referenced by";
            ParentButton.IsEnabled = document.Headers.Any(h => !string.IsNullOrWhiteSpace(h.RefTemplate));
            ChildButton.IsEnabled = document.Headers.Any(h => h.Children.Length > 0);
            string selectedGuid = document.ReferenceHeader?.Guid ?? "";
            CreatorButton.IsEnabled = !string.IsNullOrWhiteSpace(selectedGuid) && _templateReferrers.ContainsKey(selectedGuid);
            var rows = new List<Property>();
            rows.Add(new Property("File", "Format", "magic", "GENOMETP"));
            rows.Add(new Property("File", "Version", "int32", document.FileVersion.ToString()));
            rows.Add(new Property("File", "Code section size", "int32", document.CodeSectionSize.ToString("N0")));
            rows.Add(new Property("File", "String table entries", "count", document.StringTable.Length.ToString("N0")));
            rows.Add(new Property("File", "Entity headers", "count", document.Headers.Length.ToString("N0")));
            foreach (var header in document.Headers)
            {
                string role = header.HelperParent ? $"Header {header.Index} / Item helper" : $"Header {header.Index} / Reference";
                rows.Add(new Property(role, "Name", "bCString", header.Name));
                rows.Add(new Property(role, "File name", "bCString", header.FileName));
                rows.Add(new Property(role, "GUID", "bCGuid", header.Guid));
                rows.Add(new Property(role, "Reference template", "bCGuid", header.RefTemplate ?? "—"));
                rows.Add(new Property(role, "Header version", "uint16", header.Version.ToString()));
                rows.Add(new Property(role, "Enabled", "bool", header.Enabled.ToString()));
                rows.Add(new Property(role, "Rendering enabled", "bool", header.RenderingEnabled.ToString()));
                rows.Add(new Property(role, "Processing disabled", "bool", header.ProcessingDisabled.ToString()));
                rows.Add(new Property(role, "Deactivation enabled", "bool", header.DeactivationEnabled.ToString()));
                rows.Add(new Property(role, "Pickable", "bool", header.Pickable.ToString()));
                rows.Add(new Property(role, "Collision enabled", "bool", header.CollisionEnabled.ToString()));
                rows.Add(new Property(role, "Render alpha", "float", header.RenderAlpha.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)));
                rows.Add(new Property(role, "Insert type", "uint16", header.InsertType.ToString()));
                rows.Add(new Property(role, "Last render priority", "uint8", header.LastRenderPriority.ToString()));
                if (header.WorldMatrix.Length == 16)
                    rows.Add(new Property(role, "World position", "bCMatrix", FormattableString.Invariant($"{header.WorldMatrix[12]:G9}, {header.WorldMatrix[13]:G9}, {header.WorldMatrix[14]:G9}")));
                if (header.LocalMatrix.Length == 16)
                    rows.Add(new Property(role, "Local position", "bCMatrix", FormattableString.Invariant($"{header.LocalMatrix[12]:G9}, {header.LocalMatrix[13]:G9}, {header.LocalMatrix[14]:G9}")));
                rows.Add(new Property(role, "Child headers", "count", header.Children.Length.ToString()));
                foreach (string set in header.PropertySets)
                    rows.Add(new Property(role, "Property Set", "class", set));
                foreach (var property in header.Properties)
                {
                    string propertyRole = role + " / " + property.PropertySet;
                    rows.Add(new Property(propertyRole, property.Name, property.Type,
                        property.Value ?? $"raw ({property.DataSize} bytes) | {property.DataPreview}"));
                }
            }
            foreach (string warning in document.Warnings)
                rows.Add(new Property("Warnings", "Parser", "warning", warning));

            Metadata.Text += $"\nFormat         GENOMETP\nFile version   {document.FileVersion}\nString table   {document.StringTable.Length:N0}\nHeaders        {document.Headers.Length:N0}\nCode section   {document.CodeSectionSize:N0} bytes";
            _templateFields = rows;
            _templateHeaderCount = document.Headers.Length;
            DisplayFields();
            Detail.Text = document.Warnings.Length == 0
                ? "Read-only parse completed. Known property values are decoded; unknown layouts remain raw."
                : string.Join(Environment.NewLine, document.Warnings);
            Inspector.Visibility = Visibility.Visible;
            Status.Text = $"Parsed TPLE: {document.Headers.Length} headers, {document.StringTable.Length:N0} string-table entries.";
        }
        catch (Exception ex)
        {
            if (!_showingTemplates || version != _templateCardVersion) return;
            Detail.Text = ex.ToString();
            Sets.Text = "TPLE parse error";
            Inspector.Visibility = Visibility.Visible;
            Status.Text = "Cannot parse template — " + ex.Message;
        }
    }

    private async void ResolveTemplateChain(object sender, RoutedEventArgs e)
    {
        if (!_showingTemplates || _selectedTemplateDocument == null ||
            TemplateResults.SelectedItem is not TemplateRow startRow)
            return;

        if (_templateGraph == null)
        {
            Status.Text = "Run Audit templates first to build the separate helper/entity GUID indexes.";
            return;
        }

        int version = ++_templateCardVersion;
        var graph = _templateGraph;
        LineageButton.IsEnabled = false;
        Status.Text = "Resolving verified RefTemplate links…";

        try
        {
            var result = await Task.Run(() =>
            {
                var rows = new List<Property>();
                var start = graph.Nodes.FirstOrDefault(n =>
                    string.Equals(n.Path, startRow.DiskPath, StringComparison.OrdinalIgnoreCase));
                if (start == null)
                    return (Rows: rows, Outcome: "Selected template is not present in the current audit graph.", Chain: new List<string>());

                var chainResult = graph.GetBaseChain(start);
                var chain = new List<string>();
                int depth = 0;
                foreach (var node in chainResult.Nodes)
                {
                    var document = TemplateFileReader.Read(node.Path);
                    var helper = document.CatalogHeader;
                    var header = document.EntityHeader;
                    if (header == null)
                    {
                        rows.Add(new Property("Resolution", "Entity header", "status", "Missing"));
                        break;
                    }

                    string group = $"Level {depth} / {Path.GetFileName(node.Path)}";
                    chain.Add(Path.GetFileName(node.Path));
                    rows.Add(new Property(group, "Source path", "file", node.Path));
                    rows.Add(new Property(group, "Catalog/helper GUID", "guid", helper?.Guid ?? "—"));
                    rows.Add(new Property(group, "Catalog GUID (LRTPL)", "guid", node.CatalogGuid));
                    rows.Add(new Property(group, "Entity/template GUID", "guid", node.EntityGuid));
                    rows.Add(new Property(group, "Header name", "bCString", header.Name));
                    rows.Add(new Property(group, "RefTemplate GUID", "guid", node.BaseTemplateGuid.Length == 0 ? "—" : node.BaseTemplateGuid));
                    rows.Add(new Property(group, "Reference status", "status", node.BaseStatus.ToString()));
                    rows.Add(new Property(group, "Property Sets", "count", header.PropertySets.Length.ToString()));
                    foreach (var property in header.Properties)
                    {
                        string propertyGroup = group + " / " + property.PropertySet;
                        rows.Add(new Property(propertyGroup, property.Name, property.Type,
                            property.Value ?? $"raw ({property.DataSize} bytes) | {property.DataPreview}"));
                    }
                    depth++;
                }

                var lastNode = chainResult.Nodes.LastOrDefault();
                if (lastNode != null && lastNode.BaseStatus == TemplateGraphIndex.ReferenceStatus.Ambiguous)
                {
                    foreach (var candidate in lastNode.BaseCandidates)
                        rows.Add(new Property("Ambiguous base candidates", Path.GetFileName(candidate.Path), "file", candidate.Path));
                }

                rows.Insert(0, new Property("RefTemplate graph", "Resolved templates", "count", chain.Count.ToString()));
                rows.Insert(1, new Property("RefTemplate graph", "Chain", "path", string.Join(" → ", chain)));
                return (Rows: rows, Outcome: chainResult.Outcome, Chain: chain);
            });

            if (version != _templateCardVersion || !_showingTemplates ||
                TemplateResults.SelectedItem != startRow)
                return;

            _templateFields = result.Rows;
            FieldSearch.Clear();
            DisplayFields();
            Detail.Text = result.Outcome;
            Metadata.Text += Environment.NewLine + "RefTemplate chain  " +
                (result.Chain.Count == 0 ? "(none)" : string.Join(" → ", result.Chain));
            Status.Text = $"Resolved {result.Chain.Count} template level(s). {result.Outcome}";
        }
        catch (Exception ex)
        {
            if (version == _templateCardVersion)
                Status.Text = "Template graph inspection failed — " + ex.Message;
        }
        finally
        {
            if (version == _templateCardVersion)
                LineageButton.IsEnabled = true;
        }
    }

    private void FilterSectors(object sender, TextChangedEventArgs e)
    {
        if (_project == null) return;
        var term = SectorSearch.Text.Trim();
        SectorList.ItemsSource = _project.Sectors.Where(s => Has(s.Entry.Name, term)).ToArray();
    }

    private async void SelectSector(object sender, SelectionChangedEventArgs e)
    {
        if (_project == null || SectorList.SelectedItem is not EntityAdminSource.Sector sector) return;
        var path = _project.Unique(sector.Entry.Name + ".secdat");
        if (path == null)
        {
            BeginLoad(_project.PathName);
            Status.Text = "Missing or ambiguous sector — " + sector.Entry.Name;
            return;
        }
        await Load(path, project: _project);
    }

    private async void OpenSector(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Gothic 3|*.prj;*.secdat;*.node;*.lrentdat|Project|*.prj|Sector|*.secdat|Static|*.node|Dynamic|*.lrentdat"
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) await Load(dialog.FileName);
    }

    private async void OpenProjectCatalog(object sender, RoutedEventArgs e)
    {
        if (_worldProject != null) { await Load(_worldProject); return; }
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Gothic 3 project|*.prj" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true) await Load(dialog.FileName);
    }

    private async void FromSelection(object sender, RoutedEventArgs e)
    {
        if (_selection == null) return;
        string id = SceneIds.Norm(_selection.Guid);
        if (!ValidId(id)) { Status.Text = "The selected visual has no entity GUID."; return; }
        string path = _selection.SourceFile;
        if (_source != null && _source.Rows.Any(r => r.Head.Guid == id)) Jump(id);
        else if (File.Exists(path) && IsSector(path)) await Load(path, id);
        else Status.Text = "No local sector for " + id;
    }

    private static bool ValidId(string id) => id.Length == 32 && id != "00000000000000000000000000000000";

    private void ResetFilters()
    {
        _search?.Cancel();
        _resetting = true;
        Search.Clear();
        All.IsChecked = true;
        _resetting = false;
    }

    private void Present(List<Row> rows, string guid = "", Row? target = null)
    {
        _cardVersion++;
        Results.ItemsSource = null;
        Results.ItemsSource = rows;
        Total.Text = $"ENTITIES    {rows.Count:N0} / {_source?.Rows.Count:N0}";
        Status.Text = rows.Count == 0 ? "No matching entities." : "Read only";
        var row = target ?? (guid.Length == 0 ? rows.FirstOrDefault() : rows.FirstOrDefault(r => r.Head.Guid == guid));
        if (row == null)
        {
            Inspector.Visibility = Visibility.Hidden;
            if (guid.Length != 0) Status.Text = "GUID not found — " + guid;
            return;
        }
        Results.SelectedItem = row;
        Results.ScrollIntoView(row);
    }

    private async void SearchChanged(object sender, RoutedEventArgs e)
    {
        if (_resetting || _source == null) return;
        var source = _source;
        var term = Search.Text.Trim();
        int layer = StaticOnly.IsChecked == true ? 1 : DynamicOnly.IsChecked == true ? 2 : 0;
        _search?.Cancel();
        using var request = new CancellationTokenSource();
        _search = request;
        var token = request.Token;
        try
        {
            await Task.Delay(180, token);
            var rows = await Task.Run(() => source.Filter(term, layer, token), token);
            if (!token.IsCancellationRequested && ReferenceEquals(source, _source)) Present(rows);
        }
        catch (OperationCanceledException) { }
        finally { if (_search == request) _search = null; }
    }

    private async void SelectedEntity(object sender, SelectionChangedEventArgs e)
    {
        int version = ++_cardVersion;
        Inspector.Visibility = Visibility.Hidden;
        _card = null;
        Detail.Clear();
        var row = Current;
        var source = _source;
        if (row == null || source == null) return;
        try
        {
            var proxyResolver = _proxyCatalog?.Resolver;
            var card = await Task.Run(() => EntityAdminSource.Read(row, proxyResolver));
            if (version != _cardVersion) return;
            var h = row.Head;
            _card = card;
            Heading.Text = row.Label;
            ParentButton.IsEnabled = h.EntityParent && ValidId(h.ParentGuid);
            CreatorButton.IsEnabled = h.HasCreator && h.Creator.Length > 0;
            ChildButton.IsEnabled = ValidId(h.Guid);
            string parent = h.EntityParent ? h.ParentName + "  " + h.ParentGuid : "(sector root)";
            var sourceEntity = row.Owner.Ents[row.Index];
            string creatorStamp = "—";
            if (sourceEntity.HasEntityCreatorStamp)
            {
                string stampHex = Convert.ToHexString(sourceEntity.EntityCreatorStamp);
                var stampResult = _proxyCatalog?.CreatorStampResolver.Resolve(sourceEntity.EntityCreatorStamp);
                string resolution = stampResult == null ? "index pending" : stampResult.Resolution.ToString();
                creatorStamp = stampHex + " — " + resolution;
                if (stampResult?.Resolution == TemplateCreatorStampResolver.Status.Unique)
                    creatorStamp += $" → {stampResult.TemplateName} [{stampResult.TemplatePath}]";
                else if (stampResult?.Resolution == TemplateCreatorStampResolver.Status.Ambiguous)
                    creatorStamp += $" ({stampResult.CandidateCount} TPLE candidates)";
            }
            string outerStamp = sourceEntity.HasOuterCreatorStamp
                ? Convert.ToHexString(sourceEntity.OuterCreatorStamp)
                : "—";
            Metadata.Text = $"GUID     {h.Guid}\nParent   {parent}\nCreator  {(h.HasCreator ? h.Creator : "—")}\nTemplate stamp  {creatorStamp}\nOuter stamp     {outerStamp}\nSource   {h.Home}";
            if (card.Matrix is { Length: 16 } m)
                Metadata.Text += FormattableString.Invariant($"\nFile XYZ {m[12]:G9}  {m[13]:G9}  {m[14]:G9} cm");
            FieldSearch.Clear();
            DisplayFields();
            Inspector.Visibility = Visibility.Visible;
            Status.Text = (row.Dynamic ? "Dynamic" : "Static") + "   /   " + h.Sector + "   /   Read only";
        }
        catch (Exception ex)
        {
            if (version == _cardVersion) Status.Text = "Cannot read properties — " + ex.Message;
        }
    }

    private void FilterFields(object sender, TextChangedEventArgs e) => DisplayFields();
    private void DisplayFields()
    {
        if (Fields == null || FieldSearch == null) return;
        IEnumerable<Property>? source = _showingTemplates ? _templateFields : _card?.Fields;
        if (source == null)
        {
            Fields.ItemsSource = null;
            return;
        }
        var q = FieldSearch.Text.Trim();
        var rows = source.Where(x => Has(x.Set, q) || Has(x.Name, q) || Has(x.Type, q) || Has(x.Value, q)).ToList();
        var view = new ListCollectionView(rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Property.Set)));
        Fields.ItemsSource = view;
        Sets.Text = _showingTemplates
            ? $"{_templateHeaderCount} headers   /   {rows.Count} fields"
            : $"{_card!.Classes.Length} sets   /   {rows.Count} rows";
        Detail.Clear();
    }

    private void SelectedField(object sender, SelectionChangedEventArgs e)
    {
        if (Fields.SelectedItem is Property p)
        {
            Detail.Text = $"{p.Set}  /  {p.Name}  [{p.Type}]\n{p.Value}" +
                (string.IsNullOrEmpty(p.Raw) ? "" : "\nRAW: " + p.Raw);
        }
    }

    private void Jump(string id, WorldFile? owner = null)
    {
        if (_source == null) return;
        var target = _source.Rows.FirstOrDefault(r => r.Head.Guid == id && (owner == null || r.Owner == owner));
        if (target == null) { Status.Text = "Parent not found in this source."; return; }
        ResetFilters();
        Present(_source.Rows, id, target);
    }

    private void GoParent(object sender, RoutedEventArgs e)
    {
        if (_showingTemplates && _selectedTemplateDocument != null)
        {
            string? target = _selectedTemplateDocument.Headers.FirstOrDefault(h => !string.IsNullOrWhiteSpace(h.RefTemplate))?.RefTemplate;
            if (string.IsNullOrWhiteSpace(target)) { Status.Text = "Selected template has no base-template reference."; return; }
            if (!_templateCanonicalGuids.TryGetValue(target, out var matches) || matches.Count == 0)
            {
                TemplateSearch.Text = target;
                Status.Text = "Base-template GUID is not present in the loose Data template catalogue: " + target;
                return;
            }
            TemplateResults.ItemsSource = matches;
            TemplateCount.Text = $"BASE TEMPLATE   {matches.Count:N0} match(es) for {target}";
            Status.Text = matches.Count == 1 ? "Base template resolved." : "Base template GUID is ambiguous; choose the correct file.";
            return;
        }
        if (Current != null) Jump(Current.Head.ParentGuid, Current.Owner);
    }
    private void ResetSearch(object sender, RoutedEventArgs e)
    {
        if (_source == null) return;
        ResetFilters();
        Present(_source.Rows, target: Current);
    }

    private void Children(object sender, RoutedEventArgs e)
    {
        if (_showingTemplates && _selectedTemplateDocument != null)
        {
            var links = _selectedTemplateDocument.Headers.SelectMany(h => h.Children.Select(i => (Parent: h, Index: i)))
                .Where(x => (uint)x.Index < (uint)_selectedTemplateDocument.Headers.Length).ToArray();
            if (links.Length == 0) { Status.Text = "Selected template has no child headers."; return; }
            var rows = new List<Property>();
            foreach (var link in links)
            {
                var child = _selectedTemplateDocument.Headers[link.Index];
                string role = child.HelperParent ? "Item helper" : "Reference";
                rows.Add(new Property("Child headers", $"Header {child.Index}: {child.Name}", role, child.Guid));
                rows.Add(new Property("Child headers", "Parent header", "bCString", link.Parent.Name));
                if (!string.IsNullOrWhiteSpace(child.RefTemplate))
                    rows.Add(new Property("Child headers", "Reference template", "bCGuid", child.RefTemplate));
            }
            _templateFields = rows;
            FieldSearch.Clear();
            DisplayFields();
            Status.Text = $"Showing {links.Length:N0} child-header links inside this TPLE.";
            return;
        }
        if (_source == null || Current == null) return;
        string id = Current.Head.Guid;
        var children = _source.Rows.Where(r => r.Owner == Current.Owner && r.Head.EntityParent && r.Head.ParentGuid == id).ToList();
        if (children.Count == 0) { Status.Text = "No children in this source."; return; }
        ResetFilters();
        Present(children);
    }

    private void SharedCreator(object sender, RoutedEventArgs e)
    {
        if (_showingTemplates && _selectedTemplateDocument != null)
        {
            string? id = _selectedTemplateDocument.ReferenceHeader?.Guid;
            if (string.IsNullOrWhiteSpace(id) || !_templateReferrers.TryGetValue(id, out var referringRows) || referringRows.Count == 0)
            {
                Status.Text = "No templates reference this template GUID in the current catalogue.";
                return;
            }
            TemplateResults.ItemsSource = referringRows;
            TemplateCount.Text = $"REFERENCING TEMPLATES   {referringRows.Count:N0}";
            Status.Text = $"Found {referringRows.Count:N0} templates with a reference to {id}.";
            return;
        }
        if (_source == null || Current == null) return;
        var h = Current.Head;
        var rows = _source.Rows.Where(r => r.Head.HasCreator && r.Head.Creator == h.Creator).ToList();
        ResetFilters();
        Present(rows, h.Guid);
    }

    private void ShowWorld(object sender, RoutedEventArgs e)
    {
        if (Current == null) return;
        string id = Current.Head.Guid;
        if (!ValidId(id)) { Status.Text = "No valid entity GUID."; return; }
        string? error = _focus?.Invoke(id);
        if (error != null) Status.Text = error;
    }

    private void CopyEntity(object sender, RoutedEventArgs e)
    {
        if (_card == null || Current == null) return;
        var h = Current.Head;
        try
        {
            Clipboard.SetText(h.Guid);
            Status.Text = "GUID copied.";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}
