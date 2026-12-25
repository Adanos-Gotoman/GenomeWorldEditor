using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using GenomeWorldEditor.Dx11.Formats.World;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal sealed class NpcCreatorWindow : Window
{
    readonly WorldFile.HumanNpcDressCatalog _dress;
    readonly List<DiegoTargetChoice> _targets;
    readonly BrowserThumbnails _thumbs;
    readonly TextBox _name;
    readonly TextBlock _status;
    readonly Button _create;
    readonly WrapPanel _destinationHost;
    readonly WrapPanel _inventoryHost;
    readonly CancellationTokenSource _cancel = new();
    readonly Dictionary<string, SlotView> _slots = new();
    readonly List<InventoryRow> _inventory = new();

    WorldFile.HumanNpcPart? _body;
    WorldFile.HumanNpcPart? _head;
    WorldFile.HumanNpcPart? _hair;
    WorldFile.HumanNpcItem? _armor;
    WorldFile.HumanNpcItem? _rightHand;
    WorldFile.HumanNpcItem? _leftHand;
    WorldFile.HumanNpcItem? _helmet;
    WorldFile.HumanNpcItem? _amulet;
    WorldFile.HumanNpcItem? _ring1;
    WorldFile.HumanNpcItem? _ring2;
    DiegoTargetChoice? _target;
    int _bodyQty = 0;
    int _headQty = 0;
    int _hairQty = 0;

    public string NpcName => (_name.Text ?? "").Trim();
    public WorldFile.HumanNpcPart? SelectedHead => _head;
    public WorldFile.HumanNpcPart? SelectedBody => _body;
    public WorldFile.HumanNpcPart? SelectedHair => _hairQty > 0 ? _hair : null;
    public WorldFile.HumanNpcItem? SelectedRightHand => SlotItem(_rightHand, "right");
    public WorldFile.HumanNpcItem? SelectedLeftHand => SlotItem(_leftHand, "left");
    public WorldFile.HumanNpcItem? SelectedHelmet => SlotItem(_helmet, "helmet");
    public WorldFile.HumanNpcItem? SelectedAmulet => SlotItem(_amulet, "amulet");
    public WorldFile.HumanNpcItem? SelectedRing1 => SlotItem(_ring1, "ring1");
    public WorldFile.HumanNpcItem? SelectedRing2 => SlotItem(_ring2, "ring2");
    public DiegoTargetChoice? SelectedTarget => _target;
    public List<WorldFile.HumanNpcStack> InventoryStacks
    {
        get
        {
            var stacks = new List<WorldFile.HumanNpcStack>();
            foreach (var row in _inventory)
            {
                if (row.Amount <= 0 || string.IsNullOrWhiteSpace(row.Item.Guid)) continue;
                stacks.Add(new WorldFile.HumanNpcStack { TemplateGuid = row.Item.Guid, Amount = row.Amount });
            }
            return stacks;
        }
    }

    public NpcCreatorWindow(
        WorldFile.HumanNpcDressCatalog dress,
        List<DiegoTargetChoice> targets,
        BrowserThumbnails thumbs)
    {
        _dress = dress ?? throw new ArgumentNullException(nameof(dress));
        _targets = targets ?? throw new ArgumentNullException(nameof(targets));
        _thumbs = thumbs ?? throw new ArgumentNullException(nameof(thumbs));
        if (_targets.Count > 0) _target = _targets[0];

        Title = "Create NPC";
        Width = 1180;
        Height = 780;
        MinWidth = 980;
        MinHeight = 680;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _name = new TextBox
        {
            Text = "NewCharacter", MinHeight = 28, Padding = new Thickness(6, 3, 6, 3),
            Background = UiTheme.Button, Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border, CaretBrush = UiTheme.Text, Width = 220
        };
        _status = new TextBlock
        {
            Text = "Click the appearance doll, then the equipment slots and the chest.",
            Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap
        };
        _create = ActionButton("Create NPC", (_, _) => TryAccept(), accent: true);
        _destinationHost = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        _inventoryHost = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };

        var root = new DockPanel { LastChildFill = true };
        var header = new StackPanel { Margin = new Thickness(18, 16, 18, 8) };
        header.Children.Add(new TextBlock { Text = "NEW NPC", FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Text });
        header.Children.Add(new TextBlock
        {
            Text = "Choose the body, head and hair, then attach armor, weapons and inventory cards.",
            Foreground = UiTheme.Muted, Margin = new Thickness(0, 4, 0, 8), TextWrapping = TextWrapping.Wrap
        });
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        nameRow.Children.Add(new TextBlock { Text = "Name", Foreground = UiTheme.Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        nameRow.Children.Add(_name);
        header.Children.Add(nameRow);
        header.Children.Add(new TextBlock { Text = "Destination layer", Foreground = UiTheme.Dim, Margin = new Thickness(0, 10, 0, 0) });
        header.Children.Add(_destinationHost);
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

        var board = new Grid { Margin = new Thickness(14, 4, 14, 8) };
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
        var appearance = BuildAppearance();
        Grid.SetColumn(appearance, 0);
        board.Children.Add(appearance);
        var equipment = BuildEquipment();
        Grid.SetColumn(equipment, 1);
        board.Children.Add(equipment);
        var chest = BuildChest();
        Grid.SetColumn(chest, 2);
        board.Children.Add(chest);
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = board });
        Content = root;

        FillDestinations();
        _name.TextChanged += (_, _) => UpdateStatus();
        Closed += (_, _) => _cancel.Cancel();
        RefreshAll();
    }

    UIElement BuildAppearance()
    {
        var panel = new StackPanel { Margin = new Thickness(4) };
        panel.Children.Add(Heading("Appearance"));
        panel.Children.Add(Help("Click the doll to choose body, head and hair."));
        var doll = MakeDollCanvas(false);
        doll.MouseLeftButtonUp += (_, _) => PickAppearance();
        doll.Cursor = Cursors.Hand;
        panel.Children.Add(doll);
        panel.Children.Add(MakeSlot("appear-body", "Body", () => PickPart("body")));
        panel.Children.Add(MakeSlot("appear-head", "Head", () => PickPart("head")));
        panel.Children.Add(MakeSlot("appear-hair", "Hair", () => PickPart("hair")));
        return panel;
    }

    UIElement BuildEquipment()
    {
        var panel = new StackPanel { Margin = new Thickness(8, 4, 8, 4) };
        panel.Children.Add(Heading("Equipment"));
        panel.Children.Add(Help("Each body part opens the cards that can be attached there."));
        var canvas = new Canvas { Width = 520, Height = 430, Background = UiTheme.Panel };
        DrawSilhouette(canvas, 160, 20, 200, 390, true);
        PlaceEquip(canvas, "helmet", "Helmet", 210, 18, () => PickItem("helmet"));
        PlaceEquip(canvas, "amulet", "Amulet", 210, 92, () => PickItem("amulet"));
        PlaceEquip(canvas, "armor", "Armor", 210, 168, () => PickPart("armor"));
        PlaceEquip(canvas, "left", "Left hand", 48, 168, () => PickItem("left"));
        PlaceEquip(canvas, "right", "Right hand", 372, 168, () => PickItem("right"));
        PlaceEquip(canvas, "ring1", "Ring L", 48, 268, () => PickItem("ring1"));
        PlaceEquip(canvas, "ring2", "Ring R", 372, 268, () => PickItem("ring2"));
        panel.Children.Add(new Border
        {
            BorderBrush = UiTheme.Border, BorderThickness = new Thickness(1),
            Background = UiTheme.Panel, Child = canvas, HorizontalAlignment = HorizontalAlignment.Center
        });
        return panel;
    }

    UIElement BuildChest()
    {
        var panel = new StackPanel { Margin = new Thickness(4) };
        panel.Children.Add(Heading("Inventory"));
        panel.Children.Add(Help("Click the chest to open every game item as a card."));
        var chest = MakeChestVisual();
        chest.MouseLeftButtonUp += (_, _) => PickChestItem();
        chest.Cursor = Cursors.Hand;
        panel.Children.Add(chest);
        panel.Children.Add(ActionButton("Add item", (_, _) => PickChestItem()));
        panel.Children.Add(_inventoryHost);
        return panel;
    }

    void PlaceEquip(Canvas canvas, string key, string label, double x, double y, Action click)
    {
        var slot = MakeSlot(key, label, click);
        Canvas.SetLeft(slot, x);
        Canvas.SetTop(slot, y);
        canvas.Children.Add(slot);
    }

    UIElement MakeSlot(string key, string label, Action click)
    {
        var image = new Image { Width = 72, Height = 72, Stretch = Stretch.Uniform };
        var caption = new TextBlock
        {
            Text = label, Foreground = UiTheme.Text, TextAlignment = TextAlignment.Center,
            FontSize = 11, Margin = new Thickness(0, 2, 0, 2)
        };
        var qty = new TextBlock
        {
            Text = "0", Foreground = UiTheme.Text, Width = 28, TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold
        };
        var minus = QtyButton("-", () => ChangeQty(key, -1));
        var plus = QtyButton("+", () => ChangeQty(key, 1));
        var qtyRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        qtyRow.Children.Add(minus);
        qtyRow.Children.Add(qty);
        qtyRow.Children.Add(plus);
        var stack = new StackPanel { Width = 108 };
        var visual = new Button
        {
            Content = image, Width = 84, Height = 84, Padding = new Thickness(4),
            Background = UiTheme.Button, BorderBrush = UiTheme.Border, Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        visual.Click += (_, _) => click();
        stack.Children.Add(visual);
        stack.Children.Add(caption);
        stack.Children.Add(qtyRow);
        _slots[key] = new SlotView { Image = image, Qty = qty, Caption = caption };
        return stack;
    }

    void FillDestinations()
    {
        _destinationHost.Children.Clear();
        foreach (var target in _targets)
        {
            var choice = target;
            var button = ActionButton(choice.Label, (_, _) =>
            {
                _target = choice;
                PaintDestinations();
                UpdateStatus();
            });
            button.Tag = choice;
            button.MinWidth = 160;
            _destinationHost.Children.Add(button);
        }
        PaintDestinations();
    }

    void PaintDestinations()
    {
        foreach (var child in _destinationHost.Children)
        {
            if (child is not Button button || button.Tag is not DiegoTargetChoice choice) continue;
            bool on = _target != null && string.Equals(_target.Path, choice.Path, StringComparison.OrdinalIgnoreCase);
            button.Background = on ? UiTheme.Accent : UiTheme.Button;
            button.Foreground = on ? UiTheme.OnAccent : UiTheme.Text;
            button.BorderBrush = on ? UiTheme.Accent : UiTheme.Border;
        }
    }

    void PickAppearance()
    {
        var categories = new List<NpcCardCategory>
        {
            new NpcCardCategory { Label = "Body" },
            new NpcCardCategory { Label = "Head" },
            new NpcCardCategory { Label = "Hair" }
        };
        categories[0].Cards.AddRange(NpcCardPickerWindow.FromParts(_dress.Bodies));
        categories[1].Cards.AddRange(NpcCardPickerWindow.FromParts(_dress.Heads));
        categories[2].Cards.AddRange(NpcCardPickerWindow.FromParts(_dress.Hairs));
        var picker = new NpcCardPickerWindow("Choose body, head and hair", categories, _thumbs, allowClear: false) { Owner = this };
        if (picker.ShowDialog() != true || picker.Selected?.Tag is not WorldFile.HumanNpcPart part) return;
        ApplyPart(part);
    }

    void PickPart(string slot)
    {
        if (slot == "body" || slot == "armor")
        {
            var cards = NpcCardPickerWindow.FromParts(_dress.Bodies);
            var picker = new NpcCardPickerWindow(slot == "armor" ? "Choose armor" : "Choose body",
                new List<NpcCardCategory> { Category("Body", cards) }, _thumbs, allowClear: slot == "armor") { Owner = this };
            if (picker.ShowDialog() != true) return;
            if (picker.Cleared)
            {
                _armor = null;
                RefreshAll();
                return;
            }
            if (picker.Selected?.Tag is WorldFile.HumanNpcPart body)
            {
                _body = body;
                _bodyQty = 1;
                if (slot == "armor") _armor = BodyAsArmor(body);
                RefreshAll();
            }
            return;
        }
        if (slot == "head")
        {
            var picker = new NpcCardPickerWindow("Choose head",
                new List<NpcCardCategory> { Category("Head", NpcCardPickerWindow.FromParts(_dress.Heads)) },
                _thumbs, allowClear: false) { Owner = this };
            if (picker.ShowDialog() != true || picker.Selected?.Tag is not WorldFile.HumanNpcPart head) return;
            _head = head;
            _headQty = 1;
            RefreshAll();
            return;
        }
        if (slot == "hair")
        {
            var picker = new NpcCardPickerWindow("Choose hair",
                new List<NpcCardCategory> { Category("Hair", NpcCardPickerWindow.FromParts(_dress.Hairs)) },
                _thumbs, allowClear: true) { Owner = this };
            if (picker.ShowDialog() != true) return;
            if (picker.Cleared)
            {
                _hair = null;
                _hairQty = 0;
                RefreshAll();
                return;
            }
            if (picker.Selected?.Tag is WorldFile.HumanNpcPart hair)
            {
                _hair = hair;
                _hairQty = 1;
                RefreshAll();
            }
        }
    }

    void ApplyPart(WorldFile.HumanNpcPart part)
    {
        string path = part.TemplatePath ?? "";
        if (path.IndexOf("HumanBodyParts_Body_", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            _body = part;
            _bodyQty = 1;
            _armor = BodyAsArmor(part);
        }
        else if (path.IndexOf("Hair_", StringComparison.OrdinalIgnoreCase) >= 0
            || path.IndexOf("FacialStuff_Hair", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            _hair = part;
            _hairQty = 1;
        }
        else
        {
            _head = part;
            _headQty = 1;
        }
        RefreshAll();
    }

    void PickItem(string slot)
    {
        var items = FilterItems(slot);
        var picker = new NpcCardPickerWindow("Choose " + slot, new List<NpcCardCategory> { Category("Items", NpcCardPickerWindow.FromItems(items)) },
            _thumbs, allowClear: true) { Owner = this };
        if (picker.ShowDialog() != true) return;
        WorldFile.HumanNpcItem? chosen = picker.Cleared ? null : picker.Selected?.Tag as WorldFile.HumanNpcItem;
        if (slot == "right") _rightHand = chosen;
        else if (slot == "left") _leftHand = chosen;
        else if (slot == "helmet") _helmet = chosen;
        else if (slot == "amulet") _amulet = chosen;
        else if (slot == "ring1") _ring1 = chosen;
        else if (slot == "ring2") _ring2 = chosen;
        RefreshAll();
    }

    void PickChestItem()
    {
        var categories = new List<NpcCardCategory>
        {
            Category("All", NpcCardPickerWindow.FromItems(_dress.Items)),
            Category("Weapons", NpcCardPickerWindow.FromItems(FilterItems("right").Concat(FilterItems("left")).Distinct())),
            Category("Armor", NpcCardPickerWindow.FromItems(_dress.Items.Where(IsArmorItem))),
            Category("Jewelry", NpcCardPickerWindow.FromItems(_dress.Items.Where(i => i.UseType == 13 || i.UseType == 14))),
            Category("Other", NpcCardPickerWindow.FromItems(_dress.Items.Where(i => !IsWeaponItem(i) && !IsArmorItem(i) && i.UseType != 13 && i.UseType != 14)))
        };
        var picker = new NpcCardPickerWindow("Choose inventory item", categories, _thumbs, allowClear: false) { Owner = this };
        if (picker.ShowDialog() != true || picker.Selected?.Tag is not WorldFile.HumanNpcItem item) return;
        var have = _inventory.FirstOrDefault(r => string.Equals(r.Item.Guid, item.Guid, StringComparison.OrdinalIgnoreCase));
        if (have != null) have.Amount++;
        else _inventory.Add(new InventoryRow { Item = item, Amount = 1 });
        RefreshInventory();
        UpdateStatus();
    }

    List<WorldFile.HumanNpcItem> FilterItems(string slot)
    {
        if (slot == "right") return _dress.Items.Where(IsWeaponItem).ToList();
        if (slot == "left") return _dress.Items.Where(i => i.UseType == 9 || IsWeaponItem(i)).ToList();
        if (slot == "helmet") return _dress.Items.Where(i => i.UseType == 11).ToList();
        if (slot == "amulet") return _dress.Items.Where(i => i.UseType == 13).ToList();
        if (slot == "ring1" || slot == "ring2") return _dress.Items.Where(i => i.UseType == 14).ToList();
        return _dress.Items;
    }

    static bool IsWeaponItem(WorldFile.HumanNpcItem item) =>
        item.UseType == 2 || item.UseType == 3 || item.UseType == 5 || item.UseType == 6
        || item.UseType == 12 || item.UseType == 51 || item.UseType == 52;

    static bool IsArmorItem(WorldFile.HumanNpcItem item) =>
        item.UseType == 9 || item.UseType == 11 || item.UseType == 114;

    void ChangeQty(string key, int delta)
    {
        if (key == "appear-body")
        {
            _bodyQty = Clamp((_body == null ? 0 : _bodyQty) + delta, 0, 1);
            if (_bodyQty == 0) _body = null;
        }
        else if (key == "appear-head")
        {
            _headQty = Clamp((_head == null ? 0 : _headQty) + delta, 0, 1);
            if (_headQty == 0) _head = null;
        }
        else if (key == "appear-hair")
        {
            _hairQty = Clamp((_hair == null ? 0 : _hairQty) + delta, 0, 1);
            if (_hairQty == 0) _hair = null;
        }
        else if (key == "armor")
        {
            if (delta < 0) { _armor = null; }
            else if (_body != null) _armor = BodyAsArmor(_body);
            else PickPart("armor");
        }
        else if (key == "right") ToggleEquip(ref _rightHand, delta, "right");
        else if (key == "left") ToggleEquip(ref _leftHand, delta, "left");
        else if (key == "helmet") ToggleEquip(ref _helmet, delta, "helmet");
        else if (key == "amulet") ToggleEquip(ref _amulet, delta, "amulet");
        else if (key == "ring1") ToggleEquip(ref _ring1, delta, "ring1");
        else if (key == "ring2") ToggleEquip(ref _ring2, delta, "ring2");
        RefreshAll();
    }

    void ToggleEquip(ref WorldFile.HumanNpcItem? item, int delta, string slot)
    {
        if (delta < 0) item = null;
        else if (item == null) PickItem(slot);
    }

    void RefreshAll()
    {
        PaintSlot("appear-body", _body?.Visual ?? "", "", _body == null ? 0 : _bodyQty, _body?.TemplateName ?? "Body");
        PaintSlot("appear-head", _head?.Visual ?? "", "", _head == null ? 0 : _headQty, _head?.TemplateName ?? "Head");
        PaintSlot("appear-hair", _hair?.Visual ?? "", "", _hair == null ? 0 : _hairQty, _hair?.TemplateName ?? "Hair");
        PaintSlot("armor", _body?.Visual ?? "", "", _armor == null ? 0 : 1, _body?.TemplateName ?? "Armor");
        PaintSlot("right", _rightHand?.Visual ?? "", _rightHand?.Icon ?? "", _rightHand == null ? 0 : 1, _rightHand?.TemplateName ?? "Right hand");
        PaintSlot("left", _leftHand?.Visual ?? "", _leftHand?.Icon ?? "", _leftHand == null ? 0 : 1, _leftHand?.TemplateName ?? "Left hand");
        PaintSlot("helmet", _helmet?.Visual ?? "", _helmet?.Icon ?? "", _helmet == null ? 0 : 1, _helmet?.TemplateName ?? "Helmet");
        PaintSlot("amulet", _amulet?.Visual ?? "", _amulet?.Icon ?? "", _amulet == null ? 0 : 1, _amulet?.TemplateName ?? "Amulet");
        PaintSlot("ring1", _ring1?.Visual ?? "", _ring1?.Icon ?? "", _ring1 == null ? 0 : 1, _ring1?.TemplateName ?? "Ring L");
        PaintSlot("ring2", _ring2?.Visual ?? "", _ring2?.Icon ?? "", _ring2 == null ? 0 : 1, _ring2?.TemplateName ?? "Ring R");
        RefreshInventory();
        UpdateStatus();
    }

    void PaintSlot(string key, string visual, string icon, int qty, string caption)
    {
        if (!_slots.TryGetValue(key, out var slot)) return;
        slot.Qty.Text = qty.ToString();
        slot.Caption.Text = caption;
        if (qty <= 0 || (visual.Length == 0 && icon.Length == 0))
        {
            slot.Image.Source = BrowserThumbnails.MakeTypeThumb("NPC");
            return;
        }
        NpcCardPreview.Load(slot.Image, _thumbs, visual, icon, _cancel.Token);
    }

    void RefreshInventory()
    {
        _inventoryHost.Children.Clear();
        foreach (var row in _inventory.ToList())
        {
            var current = row;
            var image = new Image { Width = 72, Height = 72, Stretch = Stretch.Uniform };
            NpcCardPreview.Load(image, _thumbs, current.Item.Visual, current.Item.Icon, _cancel.Token);
            var qty = new TextBlock
            {
                Text = current.Amount.ToString(), Foreground = UiTheme.Text, Width = 28,
                TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold
            };
            var qtyRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            qtyRow.Children.Add(QtyButton("-", () =>
            {
                current.Amount--;
                if (current.Amount <= 0) _inventory.Remove(current);
                RefreshInventory();
                UpdateStatus();
            }));
            qtyRow.Children.Add(qty);
            qtyRow.Children.Add(QtyButton("+", () =>
            {
                current.Amount++;
                RefreshInventory();
                UpdateStatus();
            }));
            var stack = new StackPanel { Width = 108, Margin = new Thickness(4) };
            stack.Children.Add(image);
            stack.Children.Add(new TextBlock
            {
                Text = current.Item.TemplateName, Foreground = UiTheme.Text, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, FontSize = 11, MaxHeight = 32
            });
            stack.Children.Add(qtyRow);
            _inventoryHost.Children.Add(stack);
        }
    }

    void TryAccept()
    {
        if (NpcName.Length == 0)
        {
            _status.Text = "Enter a character name.";
            return;
        }
        if (_head == null || _body == null || _target == null || _headQty <= 0 || _bodyQty <= 0)
        {
            _status.Text = "Choose destination, body and head.";
            return;
        }
        DialogResult = true;
        Close();
    }

    void UpdateStatus()
    {
        _create.IsEnabled = NpcName.Length > 0 && _head != null && _body != null && _target != null && _headQty > 0 && _bodyQty > 0;
        _status.Text =
            "Body: " + (_body?.TemplateName ?? "(none)") +
            "   Head: " + (_head?.TemplateName ?? "(none)") +
            "   Hair: " + (_hairQty > 0 ? _hair?.TemplateName ?? "(none)" : "(none)") +
            "   Inventory cards: " + _inventory.Count.ToString();
    }

    WorldFile.HumanNpcItem? SlotItem(WorldFile.HumanNpcItem? item, string key)
    {
        if (item == null) return null;
        return item;
    }

    static WorldFile.HumanNpcItem BodyAsArmor(WorldFile.HumanNpcPart body) => new()
    {
        DisplayName = body.DisplayName,
        TemplatePath = body.TemplatePath,
        TemplateName = body.TemplateName,
        Visual = body.Visual,
        Guid = body.Guid
    };

    static NpcCardCategory Category(string label, IEnumerable<NpcCardChoice> cards)
    {
        var category = new NpcCardCategory { Label = label };
        category.Cards.AddRange(cards);
        return category;
    }

    static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

    static Button QtyButton(string text, Action click)
    {
        var button = new Button
        {
            Content = text, Width = 28, Height = 24, Margin = new Thickness(2, 0, 2, 0),
            Background = UiTheme.Button, Foreground = UiTheme.Text, BorderBrush = UiTheme.Border,
            Padding = new Thickness(0)
        };
        button.Click += (_, _) => click();
        return button;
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

    static TextBlock Heading(string text) => new()
    {
        Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold,
        Foreground = UiTheme.Text, Margin = new Thickness(0, 0, 0, 8)
    };

    static TextBlock Help(string text) => new()
    {
        Text = text, Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 8)
    };

    static Canvas MakeDollCanvas(bool split)
    {
        var canvas = new Canvas { Width = 220, Height = 250, Background = UiTheme.Panel };
        DrawSilhouette(canvas, 40, 8, 140, 230, split);
        return canvas;
    }

    static void DrawSilhouette(Canvas canvas, double x, double y, double w, double h, bool split)
    {
        var fill = new SolidColorBrush(Color.FromRgb(70, 70, 76));
        var line = new SolidColorBrush(Color.FromRgb(180, 180, 186));
        fill.Freeze();
        line.Freeze();
        double cx = x + w / 2;
        PlaceShape(canvas, new Ellipse
        {
            Width = w * 0.28, Height = h * 0.16, Fill = fill, Stroke = line, StrokeThickness = 1.5
        }, cx - w * 0.14, y + 4);
        PlaceShape(canvas, new Rectangle
        {
            Width = w * 0.42, Height = h * 0.34, Fill = fill, Stroke = line, StrokeThickness = 1.5, RadiusX = 10, RadiusY = 10
        }, cx - w * 0.21, y + h * 0.20);
        PlaceShape(canvas, new Rectangle
        {
            Width = w * 0.12, Height = h * 0.28, Fill = fill, Stroke = line, StrokeThickness = 1.5, RadiusX = 6, RadiusY = 6
        }, x + w * 0.08, y + h * 0.22);
        PlaceShape(canvas, new Rectangle
        {
            Width = w * 0.12, Height = h * 0.28, Fill = fill, Stroke = line, StrokeThickness = 1.5, RadiusX = 6, RadiusY = 6
        }, x + w * 0.80, y + h * 0.22);
        PlaceShape(canvas, new Rectangle
        {
            Width = w * 0.14, Height = h * 0.32, Fill = fill, Stroke = line, StrokeThickness = 1.5, RadiusX = 6, RadiusY = 6
        }, cx - w * 0.18, y + h * 0.54);
        PlaceShape(canvas, new Rectangle
        {
            Width = w * 0.14, Height = h * 0.32, Fill = fill, Stroke = line, StrokeThickness = 1.5, RadiusX = 6, RadiusY = 6
        }, cx + w * 0.04, y + h * 0.54);
        if (!split) return;
        PlaceShape(canvas, new Ellipse
        {
            Width = 18, Height = 10, Fill = UiTheme.Accent
        }, cx - 9, y + h * 0.17);
    }

    static void PlaceShape(Canvas canvas, UIElement shape, double left, double top)
    {
        Canvas.SetLeft(shape, left);
        Canvas.SetTop(shape, top);
        canvas.Children.Add(shape);
    }

    static Border MakeChestVisual()
    {
        var canvas = new Canvas { Width = 220, Height = 140, Background = UiTheme.Panel };
        var wood = new SolidColorBrush(Color.FromRgb(122, 78, 36));
        var dark = new SolidColorBrush(Color.FromRgb(74, 46, 20));
        wood.Freeze();
        dark.Freeze();
        PlaceShape(canvas, new Rectangle
        {
            Width = 150, Height = 70, Fill = wood, Stroke = UiTheme.Border, StrokeThickness = 1.5, RadiusX = 4, RadiusY = 4
        }, 35, 50);
        PlaceShape(canvas, new Rectangle
        {
            Width = 150, Height = 28, Fill = dark, Stroke = UiTheme.Border, StrokeThickness = 1.5, RadiusX = 4, RadiusY = 4
        }, 35, 28);
        PlaceShape(canvas, new Rectangle
        {
            Width = 18, Height = 16, Fill = UiTheme.Accent
        }, 101, 62);
        return new Border
        {
            BorderBrush = UiTheme.Border, BorderThickness = new Thickness(1),
            Child = canvas, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8)
        };
    }

    sealed class SlotView
    {
        public Image Image = null!;
        public TextBlock Qty = null!;
        public TextBlock Caption = null!;
    }

    sealed class InventoryRow
    {
        public WorldFile.HumanNpcItem Item = null!;
        public int Amount = 1;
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
