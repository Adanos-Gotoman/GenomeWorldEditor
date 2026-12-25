using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal sealed class NpcCreatorWindow : Window
{
    readonly TextBox _name;
    readonly TextBox _headFilter;
    readonly TextBox _bodyFilter;
    readonly ComboBox _head;
    readonly ComboBox _body;
    readonly ComboBox _weapon;
    readonly ComboBox _inventoryPick;
    readonly ListBox _inventory;
    readonly ComboBox _destination;
    readonly TextBlock _summary;
    readonly TextBlock _status;
    readonly Button _create;
    readonly WorldFile.HumanNpcDressCatalog _dress;
    readonly List<DiegoTargetChoice> _targets;

    public string NpcName => (_name.Text ?? "").Trim();
    public WorldFile.HumanNpcPart? SelectedHead => _head.SelectedItem as WorldFile.HumanNpcPart;
    public WorldFile.HumanNpcPart? SelectedBody => _body.SelectedItem as WorldFile.HumanNpcPart;
    public WorldFile.HumanNpcTreasureSet? SelectedWeapon => _weapon.SelectedItem as WorldFile.HumanNpcTreasureSet;
    public DiegoTargetChoice? SelectedTarget => _destination.SelectedItem as DiegoTargetChoice;
    public List<string> InventorySetNames
    {
        get
        {
            var names = new List<string>();
            foreach (var item in _inventory.Items)
                if (item is WorldFile.HumanNpcTreasureSet set && !string.IsNullOrWhiteSpace(set.SetName))
                    names.Add(set.SetName);
            return names;
        }
    }

    public NpcCreatorWindow(WorldFile.HumanNpcDressCatalog dress, List<DiegoTargetChoice> targets)
    {
        _dress = dress ?? throw new ArgumentNullException(nameof(dress));
        _targets = targets ?? throw new ArgumentNullException(nameof(targets));

        Title = "Create NPC";
        Width = 980;
        Height = 720;
        MinWidth = 860;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _name = Input("NewCharacter");
        _headFilter = Input("");
        _bodyFilter = Input("");
        _head = PartPicker();
        _body = PartPicker();
        _weapon = TreasurePicker(_dress.Weaponry);
        _inventoryPick = TreasurePicker(_dress.Plunder);
        _inventory = new ListBox
        {
            Background = UiTheme.Panel, Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border, MinHeight = 120, DisplayMemberPath = "DisplayName"
        };
        _destination = new ComboBox
        {
            ItemsSource = _targets, SelectedIndex = _targets.Count > 0 ? 0 : -1,
            MinHeight = 28, DisplayMemberPath = "Label",
            Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border
        };
        _summary = new TextBlock { Foreground = UiTheme.Dim, TextWrapping = TextWrapping.Wrap };
        _status = new TextBlock
        {
            Text = "Choose a body, head, weapon and inventory. The NPC is placed in front of the camera.",
            Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap
        };
        _create = ActionButton("Create NPC", (_, _) => TryAccept(), accent: true);

        FillParts(_head, _dress.Heads, "");
        FillParts(_body, _dress.Bodies, "");

        var root = new DockPanel { LastChildFill = true };
        var header = new StackPanel { Margin = new Thickness(18, 16, 18, 8) };
        header.Children.Add(new TextBlock { Text = "NEW NPC", FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Text });
        header.Children.Add(new TextBlock
        {
            Text = "Build a new human character from Gothic 3 heads, bodies, weapons and inventory sets.",
            Foreground = UiTheme.Muted, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap
        });
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var footer = new DockPanel { Margin = new Thickness(18, 8, 18, 14) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ActionButton("Cancel", (_, _) => { DialogResult = false; Close(); }));
        buttons.Children.Add(_create);
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_status);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var grid = new Grid { Margin = new Thickness(14, 4, 14, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        var form = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = BuildForm() };
        Grid.SetColumn(form, 0);
        grid.Children.Add(form);
        var preview = BuildPreview();
        Grid.SetColumn(preview, 1);
        grid.Children.Add(preview);
        root.Children.Add(grid);
        Content = root;

        _name.TextChanged += (_, _) => UpdateSummary();
        _head.SelectionChanged += (_, _) => UpdateSummary();
        _body.SelectionChanged += (_, _) => UpdateSummary();
        _weapon.SelectionChanged += (_, _) => UpdateSummary();
        _destination.SelectionChanged += (_, _) => UpdateSummary();
        _headFilter.TextChanged += (_, _) => FillParts(_head, _dress.Heads, _headFilter.Text);
        _bodyFilter.TextChanged += (_, _) => FillParts(_body, _dress.Bodies, _bodyFilter.Text);
        UpdateSummary();
    }

    UIElement BuildForm()
    {
        var panel = new StackPanel { Margin = new Thickness(4) };
        panel.Children.Add(Heading("1. Character"));
        panel.Children.Add(Field("Name", _name));
        panel.Children.Add(Field("Destination layer", _destination));
        panel.Children.Add(Heading("2. Body"));
        panel.Children.Add(Help("The body is the clothing and armor the character wears."));
        panel.Children.Add(Field("Filter bodies", _bodyFilter));
        panel.Children.Add(Field("Body", _body));
        panel.Children.Add(Heading("3. Head"));
        panel.Children.Add(Field("Filter heads", _headFilter));
        panel.Children.Add(Field("Head", _head));
        panel.Children.Add(Heading("4. Weapon"));
        panel.Children.Add(Help("Gothic 3 gives an NPC a weapon through a weaponry treasure set."));
        panel.Children.Add(Field("Weapon set", _weapon));
        panel.Children.Add(Heading("5. Inventory"));
        panel.Children.Add(Help("Add one to four inventory sets. The list shows the items inside each set."));
        panel.Children.Add(Field("Inventory set", _inventoryPick));
        var inventoryButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        inventoryButtons.Children.Add(ActionButton("Add set", (_, _) => AddInventorySet()));
        inventoryButtons.Children.Add(ActionButton("Remove selected", (_, _) =>
        {
            if (_inventory.SelectedItem != null) _inventory.Items.Remove(_inventory.SelectedItem);
            UpdateSummary();
        }));
        panel.Children.Add(inventoryButtons);
        panel.Children.Add(_inventory);
        return panel;
    }

    UIElement BuildPreview()
    {
        var panel = new StackPanel { Margin = new Thickness(12, 4, 4, 4) };
        panel.Children.Add(Heading("Chosen character"));
        panel.Children.Add(_summary);
        panel.Children.Add(Help("After Create NPC the head and body appear in the viewport. The skeleton itself has no mesh."));
        return panel;
    }

    void AddInventorySet()
    {
        if (_inventoryPick.SelectedItem is not WorldFile.HumanNpcTreasureSet set) return;
        if (_inventory.Items.Count >= 4)
        {
            _status.Text = "Inventory can hold at most four treasure sets.";
            return;
        }
        foreach (var item in _inventory.Items)
            if (item is WorldFile.HumanNpcTreasureSet have && string.Equals(have.SetName, set.SetName, StringComparison.OrdinalIgnoreCase))
                return;
        _inventory.Items.Add(set);
        UpdateSummary();
    }

    void TryAccept()
    {
        if (NpcName.Length == 0)
        {
            _status.Text = "Enter a character name.";
            return;
        }
        if (SelectedHead == null || SelectedBody == null || SelectedWeapon == null || SelectedTarget == null)
        {
            _status.Text = "Choose destination, body, head and weapon.";
            return;
        }
        if (InventorySetNames.Count == 0)
        {
            _status.Text = "Add at least one inventory set.";
            return;
        }
        DialogResult = true;
        Close();
    }

    void UpdateSummary()
    {
        var weapon = SelectedWeapon;
        var inventory = InventorySetNames;
        _summary.Text =
            "Name: " + (NpcName.Length == 0 ? "(none)" : NpcName) +
            "\nBody: " + (SelectedBody?.TemplateName ?? "(none)") +
            "\nBody mesh: " + (SelectedBody?.Visual ?? "") +
            "\nHead: " + (SelectedHead?.TemplateName ?? "(none)") +
            "\nHead mesh: " + (SelectedHead?.Visual ?? "") +
            "\nWeapon: " + (weapon?.SetName ?? "(none)") +
            "\nWeapon items: " + (weapon == null || weapon.Items.Count == 0 ? "(none listed)" : string.Join(", ", weapon.Items)) +
            "\nInventory sets: " + (inventory.Count == 0 ? "(none)" : string.Join(", ", inventory)) +
            "\nLayer: " + (SelectedTarget?.Label ?? "(none)");
        _create.IsEnabled = NpcName.Length > 0 && SelectedHead != null && SelectedBody != null
            && SelectedWeapon != null && SelectedTarget != null && inventory.Count > 0;
    }

    static void FillParts(ComboBox box, List<WorldFile.HumanNpcPart> parts, string filter)
    {
        string keep = (box.SelectedItem as WorldFile.HumanNpcPart)?.TemplatePath ?? "";
        box.Items.Clear();
        string needle = (filter ?? "").Trim();
        WorldFile.HumanNpcPart? restore = null;
        foreach (var part in parts)
        {
            if (needle.Length > 0
                && part.DisplayName.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0
                && part.Visual.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            box.Items.Add(part);
            if (string.Equals(part.TemplatePath, keep, StringComparison.OrdinalIgnoreCase))
                restore = part;
        }
        if (restore != null) box.SelectedItem = restore;
        else if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    static ComboBox PartPicker() => new()
    {
        MinHeight = 28, DisplayMemberPath = "DisplayName",
        Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border
    };

    static ComboBox TreasurePicker(List<WorldFile.HumanNpcTreasureSet> sets)
    {
        var box = new ComboBox
        {
            MinHeight = 28, DisplayMemberPath = "DisplayName",
            Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border,
            ItemsSource = sets
        };
        if (sets.Count > 0) box.SelectedIndex = 0;
        return box;
    }

    static TextBlock Heading(string text) => new()
    {
        Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold,
        Foreground = UiTheme.Text, Margin = new Thickness(0, 8, 0, 8)
    };

    static TextBlock Help(string text) => new()
    {
        Text = text, Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 8)
    };

    static TextBox Input(string value) => new()
    {
        Text = value, MinHeight = 28, Padding = new Thickness(6, 3, 6, 3),
        Background = UiTheme.Button, Foreground = UiTheme.Text,
        BorderBrush = UiTheme.Border, CaretBrush = UiTheme.Text
    };

    static UIElement Field(string label, Control control)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        panel.Children.Add(new TextBlock { Text = label, Foreground = UiTheme.Dim, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(control);
        return panel;
    }

    static Button ActionButton(string text, RoutedEventHandler click, bool accent = false)
    {
        var button = new Button
        {
            Content = text, MinWidth = 112, MinHeight = 30,
            Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 4, 10, 4),
            Background = accent ? UiTheme.Accent : UiTheme.Button,
            Foreground = accent ? UiTheme.OnAccent : UiTheme.Text,
            BorderBrush = accent ? UiTheme.Accent : UiTheme.Border
        };
        button.Click += click;
        return button;
    }
}

internal sealed class DiegoTargetChoice
{
    public string Sector = "";
    public string Layer = "";
    public string Path = "";
    public string Label => Sector + "  /  " + Layer;
    public override string ToString() => Label;
}
