using GenomeWorldEditor.Dx11.Formats.World;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>Read-only browser for template layers and their .tple references.</summary>
internal sealed class TemplateLayerBrowserWindow : Window
{
    private readonly WpfResourceResolver _resolver;
    private readonly List<string> _templatePaths;
    private readonly List<LayerRow> _layers;
    private readonly ListBox _layerList;
    private readonly DataGrid _entries;
    private readonly TextBox _filter;
    private readonly TextBlock _status;
    private readonly Button _auditAllButton;
    private readonly TextBlock _details;
    private readonly ScrollViewer _detailsScroll;
    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private readonly Dictionary<string, TemplateFileReader.Document> _templateCache = new(StringComparer.OrdinalIgnoreCase);
    private int _loadGeneration;
    private int _detailGeneration;

    private sealed class LayerRow
    {
        public string Path { get; init; } = "";
        public string DisplayName => System.IO.Path.GetFileName(Path) + "   —   " + Path;
    }

    public TemplateLayerBrowserWindow(WpfResourceResolver resolver)
    {
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));

        // Resolver enumeration may expose the same retail resource through nested
        // Data roots (for example Data/Templates/... and Templates/...). Collapse
        // only that known root alias. Disk entries are enumerated before PAK entries,
        // so the loose Data copy remains authoritative when both are present.
        var resources = resolver.EnumerateEntries()
            .Select(x => CanonicalTemplateResourcePath(x.name))
            .Where(x => x.Length != 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var all = resources
            .Where(x => string.Equals(System.IO.Path.GetExtension(x), ".lrtpldatasc", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        _layers = all.Select(x => new LayerRow { Path = x }).ToList();
        _templatePaths = resources
            .Where(x => string.Equals(System.IO.Path.GetExtension(x), ".tple", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Title = "Template Layers";
        Width = 1120;
        Height = 680;
        MinWidth = 760;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _filter = new TextBox { MinWidth = 240, Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        _filter.TextChanged += (_, _) => ApplyLayerFilter();
        _status = new TextBlock { Foreground = UiTheme.Dim, VerticalAlignment = VerticalAlignment.Center };
        _auditAllButton = new Button { Content = "Audit all layers", Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Center };
        _auditAllButton.Click += AuditAllLayers_Click;
        var top = new DockPanel { LastChildFill = true, Margin = new Thickness(10, 10, 10, 8) };
        DockPanel.SetDock(_status, Dock.Right);
        DockPanel.SetDock(_auditAllButton, Dock.Right);
        top.Children.Add(_status);
        top.Children.Add(_auditAllButton);
        top.Children.Add(_filter);

        _layerList = new ListBox
        {
            MinWidth = 300,
            Background = UiTheme.Panel,
            Foreground = UiTheme.Text,
            BorderBrush = UiTheme.BorderSoft,
            DisplayMemberPath = nameof(LayerRow.DisplayName),
            ItemsSource = _layers
        };
        _layerList.SelectionChanged += LayerList_SelectionChanged;

        _entries = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            Background = UiTheme.Panel,
            Foreground = UiTheme.Text,
            RowBackground = UiTheme.Window,
            AlternatingRowBackground = UiTheme.Panel,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            BorderBrush = UiTheme.BorderSoft
        };
        AddColumn("File", nameof(LrtplTemplateCatalog.Entry.FileName), 230);
        AddColumn("N", nameof(LrtplTemplateCatalog.Entry.NRaw), 70);
        AddColumn("Status", nameof(LrtplTemplateCatalog.Entry.Status), 170);
        AddColumn("GUID", nameof(LrtplTemplateCatalog.Entry.Guid), 280);
        AddColumn("Diagnostic", nameof(LrtplTemplateCatalog.Entry.Diagnostic), 360);
        _entries.SelectionChanged += Entry_SelectionChanged;

        _details = new TextBlock
        {
            Foreground = UiTheme.Dim,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(10, 8, 10, 10),
            MinHeight = 34
        };

        _detailsScroll = new ScrollViewer
        {
            Content = _details,
            MaxHeight = 230,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(0, 0, 0, 6)
        };

        var split = new Grid { Margin = new Thickness(10, 0, 10, 0) };
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 260 });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 400 });
        Grid.SetColumn(_layerList, 0);
        Grid.SetColumn(_entries, 1);
        split.Children.Add(_layerList);
        split.Children.Add(_entries);

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(_detailsScroll, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(_detailsScroll);
        root.Children.Add(split);
        Content = root;

        _status.Text = $"Layers: {_layers.Count}   Templates: {_templatePaths.Count}";
        if (_layers.Count > 0) _layerList.SelectedIndex = 0;
    }

    private static string CanonicalTemplateResourcePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        string normalized = path.Replace('\\', '/').TrimStart('/');
        const string duplicateRootPrefix = "Data/Templates/";
        if (normalized.StartsWith(duplicateRootPrefix, StringComparison.OrdinalIgnoreCase))
            normalized = normalized.Substring("Data/".Length);
        return normalized;
    }

    private void AddColumn(string header, string binding, double width)
    {
        _entries.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(binding),
            Width = new DataGridLength(width)
        });
    }

    private void ApplyLayerFilter()
    {
        string filter = _filter.Text?.Trim() ?? "";
        var rows = string.IsNullOrEmpty(filter)
            ? _layers
            : _layers.Where(x => x.Path.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
        _layerList.ItemsSource = rows;
        if (_layerList.Items.Count > 0) _layerList.SelectedIndex = 0;
        else
        {
            _entries.ItemsSource = null;
            _details.Text = "No template layers match the filter.";
        }
    }

    private async void LayerList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_layerList.SelectedItem is not LayerRow layer) return;
        int generation = Interlocked.Increment(ref _loadGeneration);
        Interlocked.Increment(ref _detailGeneration);
        _entries.ItemsSource = null;
        _details.Text = "Loading template references...";
        _status.Text = "Loading...";

        try
        {
            await _loadGate.WaitAsync();
            LrtplTemplateCatalog.Document document;
            try
            {
                if (generation != Volatile.Read(ref _loadGeneration)) return;
                document = await Task.Run(() => LoadLayer(layer));
            }
            finally
            {
                _loadGate.Release();
            }

            if (generation != Volatile.Read(ref _loadGeneration)) return;
            _entries.ItemsSource = document.Entries;
            _details.Text = $"{document.Path}   |   {document.EncodingName}   |   Entries: {document.Entries.Length}   |   Resolved: {document.ResolvedCount}   |   Problems: {document.ProblemCount}   |   Parse warnings: {document.Warnings.Length}";
            _status.Text = $"Layers: {_layers.Count}   Templates: {_templatePaths.Count}";
        }
        catch (Exception ex)
        {
            if (generation != Volatile.Read(ref _loadGeneration)) return;
            _entries.ItemsSource = null;
            _details.Text = "Template layer read failed: " + ex.Message;
            _status.Text = "Load failed";
        }
    }

    private async void Entry_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_entries.SelectedItem is not LrtplTemplateCatalog.Entry entry) return;
        int generation = Interlocked.Increment(ref _detailGeneration);
        if (entry.Status != LrtplTemplateCatalog.EntryStatus.Resolved ||
            string.IsNullOrWhiteSpace(entry.ResolvedPath))
        {
            _details.Text = $"Reference is not verified: {entry.Status}. {entry.Diagnostic}\nCandidates: {string.Join("; ", entry.Candidates)}";
            return;
        }

        _details.Text = "Reading verified TPLE header and property sets...";
        try
        {
            await _loadGate.WaitAsync();
            TemplateFileReader.Document document;
            try
            {
                if (generation != Volatile.Read(ref _detailGeneration)) return;
                if (!_templateCache.TryGetValue(entry.ResolvedPath, out var cached))
                {
                    document = await Task.Run(() =>
                    {
                        byte[]? bytes = _resolver.ReadBytesByName(entry.ResolvedPath);
                        if (bytes == null) throw new FileNotFoundException("Verified TPLE could not be read.", entry.ResolvedPath);
                        return TemplateFileReader.Parse(bytes, entry.ResolvedPath);
                    });
                    _templateCache[entry.ResolvedPath] = document;
                }
                else document = cached;
            }
            finally
            {
                _loadGate.Release();
            }

            if (generation != Volatile.Read(ref _detailGeneration)) return;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"TPLE: {document.Path}");
            sb.AppendLine($"File version: {document.FileVersion} | Headers: {document.Headers.Length} | Warnings: {document.Warnings.Length}");
            sb.AppendLine($"Catalog/helper header GUID (first 16 bytes → .lrtpldatasc): {document.CatalogHeader?.Guid ?? "(missing)"}");
            sb.AppendLine($"Entity definition header GUID (20 bytes → RefTemplate target): {document.EntityHeader?.Guid ?? "(missing)"}");
            foreach (var header in document.Headers)
            {
                sb.AppendLine();
                sb.AppendLine($"Header #{header.Index}: {header.Name} | {header.FileName}");
                sb.AppendLine($"GUID: {header.Guid} | HelperParent: {header.HelperParent} | RefTemplate: {header.RefTemplate ?? "(none)"}");
                sb.AppendLine($"Enabled: {header.Enabled} | Render: {header.RenderingEnabled} | Collision: {header.CollisionEnabled}");
                sb.AppendLine($"Parent header indices: [{string.Join(", ", header.ParentIndices)}] | Child header indices: [{string.Join(", ", header.Children)}]");
                sb.AppendLine($"Property sets ({header.PropertySets.Length}): {string.Join(", ", header.PropertySets)}");
                foreach (var property in header.Properties.Take(50))
                    sb.AppendLine($"  {property.PropertySet}.{property.Name} [{property.Type}] = {property.Value ?? property.DataPreview} (raw {property.DataSize} B)");
                if (header.Properties.Length > 50)
                    sb.AppendLine($"  ... {header.Properties.Length - 50} more properties");
            }
            foreach (string warning in document.Warnings.Take(12))
                sb.AppendLine("WARNING: " + warning);
            _details.Text = sb.ToString();
            _status.Text = $"TPLE headers: {document.Headers.Length}   Warnings: {document.Warnings.Length}";
        }
        catch (Exception ex)
        {
            if (generation != Volatile.Read(ref _detailGeneration)) return;
            _details.Text = "TPLE inspection failed: " + ex.Message;
            _status.Text = "TPLE read failed";
        }
    }

    private async void AuditAllLayers_Click(object sender, RoutedEventArgs e)
    {
        if (_layers.Count == 0 || _templatePaths.Count == 0) return;

        _auditAllButton.IsEnabled = false;
        _status.Text = "Auditing all template layers and TPLE definitions...";
        _details.Text = "Building cross-layer catalog graph. This scans the current loose Data and loaded PAK sources.";
        try
        {
            await _loadGate.WaitAsync();
            (TemplateLayerGraphIndex graph, int parsed, int failed, int unsupportedMagic, int otherParseFailures, int layerErrors, string[] failures) result;
            try
            {
                result = await Task.Run(() =>
                {
                    var descriptors = new List<TemplateGraphIndex.Descriptor>(_templatePaths.Count);
                    var failures = new List<string>();
                    int parsed = 0;
                    int failed = 0;
                    int unsupportedMagic = 0;
                    int otherParseFailures = 0;

                    foreach (string path in _templatePaths)
                    {
                        try
                        {
                            byte[]? bytes = _resolver.ReadBytesByName(path);
                            if (bytes == null) throw new FileNotFoundException("TPLE bytes not found.", path);
                            var document = TemplateFileReader.Parse(bytes, path);
                            descriptors.Add(new TemplateGraphIndex.Descriptor
                            {
                                Path = path,
                                CatalogGuid = document.CatalogHeader?.Guid ?? "",
                                EntityGuid = document.EntityHeader?.Guid ?? "",
                                BaseTemplateGuid = document.EntityHeader?.RefTemplate ?? ""
                            });
                            parsed++;
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            if (ex.Message.IndexOf("First bytes: 02000000", StringComparison.OrdinalIgnoreCase) >= 0)
                                unsupportedMagic++;
                            else
                                otherParseFailures++;
                            if (failures.Count < 40) failures.Add(path + " | " + ex.Message);
                        }
                    }

                    var templateGraph = TemplateGraphIndex.Build(descriptors);
                    var layerDocuments = new List<LrtplTemplateCatalog.Document>(_layers.Count);
                    int layerErrors = 0;
                    foreach (var layer in _layers)
                    {
                        try { layerDocuments.Add(LoadLayer(layer)); }
                        catch (Exception ex)
                        {
                            layerErrors++;
                            if (failures.Count < 40) failures.Add(layer.Path + " | " + ex.Message);
                        }
                    }

                    var graph = TemplateLayerGraphIndex.Build(layerDocuments, templateGraph);
                    return (graph, parsed, failed, unsupportedMagic, otherParseFailures, layerErrors, failures.ToArray());
                });
            }
            finally
            {
                _loadGate.Release();
            }

            var statusGroups = result.graph.References
                .Where(x => x.Status != TemplateLayerGraphIndex.JoinStatus.Resolved)
                .GroupBy(x => x.CatalogStatus)
                .OrderBy(g => g.Key)
                .ToArray();
            var unresolvedDetails = result.graph.References
                .Where(x => x.Status != TemplateLayerGraphIndex.JoinStatus.Resolved)
                .Select(x => $"{x.CatalogStatus}: {x.LayerPath}:{x.LineNumber} | {x.FileName} | {x.CatalogGuid} | N={x.NRaw} | {x.CatalogDiagnostic}");
            var duplicateDetails = result.graph.References
                .Where(x => !string.IsNullOrEmpty(x.CatalogGuid))
                .GroupBy(x => x.CatalogGuid, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key} | " + string.Join(" ; ", g.Select(x => x.LayerPath + ":" + x.LineNumber)));

            _details.Text =
                "Cross-layer template graph audit\n" +
                $"TPLE definitions parsed: {result.parsed:N0} / {_templatePaths.Count:N0}\n" +
                $"TPLE parse failures: {result.failed:N0} (02 00 00 00 signature: {result.unsupportedMagic:N0}; other: {result.otherParseFailures:N0})\n" +
                $"LRTPLDATASC layers parsed: {_layers.Count - result.layerErrors:N0} / {_layers.Count:N0}\n" +
                $"Layer read failures: {result.layerErrors:N0}\n" +
                $"Catalog references: {result.graph.References.Count:N0}\n" +
                $"Joined to verified TPLE definitions: {result.graph.ResolvedCount:N0}\n" +
                $"Unresolved/problem references: {result.graph.ProblemCount:N0}\n" +
                string.Join("\n", statusGroups.Select(g => $"  {g.Key}: {g.Count():N0}")) + "\n" +
                $"Catalog GUIDs referenced more than once: {result.graph.DuplicateCatalogGuidCount:N0}\n" +
                $"TPLE definitions referenced by multiple layers: {result.graph.TemplatesUsedByMultipleLayersCount:N0}\n\n" +
                "Unresolved catalog rows:\n" + (unresolvedDetails.Any() ? string.Join("\n", unresolvedDetails) : "(none)") + "\n\n" +
                "Repeated catalog GUID references:\n" + (duplicateDetails.Any() ? string.Join("\n", duplicateDetails) : "(none)") + "\n\n" +
                (result.failures.Length == 0 ? "No read failures recorded." : "First read failures:\n" + string.Join("\n", result.failures));
            _status.Text = $"Graph audit complete: {result.graph.ResolvedCount:N0}/{result.graph.References.Count:N0} references joined.";
        }
        catch (Exception ex)
        {
            _details.Text = "Cross-layer graph audit failed: " + ex.Message;
            _status.Text = "Graph audit failed";
        }
        finally
        {
            _auditAllButton.IsEnabled = true;
        }
    }

    private LrtplTemplateCatalog.Document LoadLayer(LayerRow layer)
    {
        byte[]? listBytes = _resolver.ReadBytesByName(layer.Path);
        if (listBytes == null)
            throw new FileNotFoundException("Could not read the selected .lrtpldatasc from the current Data/PAK sources.", layer.Path);

        string folder = System.IO.Path.GetDirectoryName(layer.Path.Replace('/', System.IO.Path.DirectorySeparatorChar)) ?? "";
        var siblings = _templatePaths.Where(p =>
        {
            string pFolder = System.IO.Path.GetDirectoryName(p.Replace('/', System.IO.Path.DirectorySeparatorChar)) ?? "";
            return string.Equals(folder, pFolder, StringComparison.OrdinalIgnoreCase);
        }).ToArray();

        return LrtplTemplateCatalog.Read(
            listBytes,
            layer.Path,
            siblings,
            path => _resolver.ReadBytesByName(path));
    }
}
