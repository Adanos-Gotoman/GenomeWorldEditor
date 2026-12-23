using System.IO;
using System.Windows;
using System.Windows.Controls;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;
using static GenomeWorldEditor.Dx11.Wpf.UI.EntityAdminSource;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class EntityAdminView : UserControl
{
    private ProjectContext _context = new();
    private PakStore? _pakStore;
    private readonly List<TemplateRow> _templates = new();
    private bool _showingTemplates;

    private sealed class TemplateRow
    {
        internal string Name { get; init; } = "";
        internal string Caption { get; init; } = "";
        internal string PakName { get; init; } = "";
        internal PakStore.PakItem Pak { get; init; } = null!;
        internal GenomeWorldEditor.Dx11.Formats.Pak.G3PakArchive.Entry Entry { get; init; } = null!;
    }

    internal void BindContext(ProjectContext context)
    {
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
        Status.Text = "Layer saved. Reopen to refresh.";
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

    internal void Attach(string? project, LoadedScene.Item? selection, Func<string, string?> focus, PakStore? pakStore = null)
    {
        _pakStore = pakStore;
        _focus = focus;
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

    private async Task Load(string path, string guid = "", EntityAdminSource.Project? project = null)
    {
        var context = _context;
        int version = BeginLoad(path);
        if (project == null)
        {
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
        _showingTemplates = false;
        TemplatePanel.Visibility = Visibility.Collapsed;
        SectorPanel.Visibility = _project == null ? Visibility.Collapsed : Visibility.Visible;
        Total.Visibility = Search.Visibility = StaticOnly.Visibility = DynamicOnly.Visibility = Visibility.Visible;
        Results.Visibility = Visibility.Visible;
        Inspector.Visibility = Current == null ? Visibility.Hidden : Visibility.Visible;
        Status.Text = "Entity browser.";
    }

    private void ShowTemplates(object sender, RoutedEventArgs e)
    {
        _showingTemplates = true;
        SectorPanel.Visibility = Visibility.Collapsed;
        Total.Visibility = Search.Visibility = StaticOnly.Visibility = DynamicOnly.Visibility = Visibility.Collapsed;
        Results.Visibility = Visibility.Collapsed;
        Inspector.Visibility = Visibility.Hidden;
        TemplatePanel.Visibility = Visibility.Visible;
        LoadTemplateIndex();
    }

    private void LoadTemplateIndex()
    {
        _templates.Clear();
        if (_pakStore != null)
        {
            foreach (var pak in _pakStore.Paks)
            {
                string pakName = Path.GetFileName(pak.PakPath);
                foreach (var entry in pak.Archive.Entries)
                {
                    if (!entry.Name.EndsWith(".tple", StringComparison.OrdinalIgnoreCase)) continue;
                    _templates.Add(new TemplateRow
                    {
                        Name = entry.Name,
                        Caption = $"{pakName}  |  {entry.Size:N0} bytes",
                        PakName = pakName,
                        Pak = pak,
                        Entry = entry
                    });
                }
            }
        }
        ApplyTemplateFilter();
    }

    private void FilterTemplates(object sender, TextChangedEventArgs e) => ApplyTemplateFilter();

    private void ApplyTemplateFilter()
    {
        if (!_showingTemplates) return;
        string q = TemplateSearch.Text.Trim();
        var rows = string.IsNullOrEmpty(q) ? _templates :
            _templates.Where(x => Has(x.Name, q) || Has(x.PakName, q)).ToList();
        TemplateResults.ItemsSource = rows;
        TemplateCount.Text = $"ORIGINAL TEMPLATES   {rows.Count:N0} / {_templates.Count:N0}";
    }

    private void SelectedTemplate(object sender, SelectionChangedEventArgs e)
    {
        if (TemplateResults.SelectedItem is not TemplateRow row) return;
        Heading.Text = Path.GetFileNameWithoutExtension(row.Name);
        Metadata.Text = $"Template path  {row.Name}\nArchive       {row.PakName}\nUnpacked size  {row.Entry.Size:N0} bytes\nPacked size    {row.Entry.PackedSize:N0} bytes\nCompression    {row.Entry.Compression}\nEncryption     {row.Entry.Encryption}\nOffset         0x{row.Entry.Offset:X}";
        Fields.ItemsSource = null;
        Sets.Text = "Template metadata";
        Detail.Text = "Raw .tple inspection and safe template instantiation are the next step. No template data has been modified.";
        Inspector.Visibility = Visibility.Visible;
        Status.Text = "Read-only template catalogue.";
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
            var card = await Task.Run(() => EntityAdminSource.Read(row));
            if (version != _cardVersion) return;
            var h = row.Head;
            _card = card;
            Heading.Text = row.Label;
            ParentButton.IsEnabled = h.EntityParent && ValidId(h.ParentGuid);
            CreatorButton.IsEnabled = h.HasCreator && h.Creator.Length > 0;
            ChildButton.IsEnabled = ValidId(h.Guid);
            string parent = h.EntityParent ? h.ParentName + "  " + h.ParentGuid : "(sector root)";
            Metadata.Text = $"GUID     {h.Guid}\nParent   {parent}\nCreator  {(h.HasCreator ? h.Creator : "—")}\nSource   {h.Home}";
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
        if (_card == null) return;
        var q = FieldSearch.Text.Trim();
        var rows = _card.Fields.Where(x => Has(x.Set, q) || Has(x.Name, q) || Has(x.Type, q) || Has(x.Value, q)).ToList();
        Fields.ItemsSource = rows;
        Sets.Text = $"{_card.Classes.Length} sets   /   {rows.Count} rows";
        Detail.Clear();
        if (rows.Count > 0) Fields.SelectedIndex = 0;
    }

    private void SelectedField(object sender, SelectionChangedEventArgs e)
    {
        if (Fields.SelectedItem is Property p) Detail.Text = $"{p.Set}  /  {p.Name}  [{p.Type}]\n{p.Value}";
    }

    private void Jump(string id, WorldFile? owner = null)
    {
        if (_source == null) return;
        var target = _source.Rows.FirstOrDefault(r => r.Head.Guid == id && (owner == null || r.Owner == owner));
        if (target == null) { Status.Text = "Parent not found in this source."; return; }
        ResetFilters();
        Present(_source.Rows, id, target);
    }

    private void GoParent(object sender, RoutedEventArgs e) { if (Current != null) Jump(Current.Head.ParentGuid, Current.Owner); }
    private void ResetSearch(object sender, RoutedEventArgs e)
    {
        if (_source == null) return;
        ResetFilters();
        Present(_source.Rows, target: Current);
    }

    private void Children(object sender, RoutedEventArgs e)
    {
        if (_source == null || Current == null) return;
        string id = Current.Head.Guid;
        var children = _source.Rows.Where(r => r.Owner == Current.Owner && r.Head.EntityParent && r.Head.ParentGuid == id).ToList();
        if (children.Count == 0) { Status.Text = "No children in this source."; return; }
        ResetFilters();
        Present(children);
    }

    private void SharedCreator(object sender, RoutedEventArgs e)
    {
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
