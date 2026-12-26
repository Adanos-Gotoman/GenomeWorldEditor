using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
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
    readonly ComboBox _destination;
    readonly TextBlock _status;
    readonly Button _create;
    readonly WrapPanel _inventoryHost;
    readonly CancellationTokenSource _cancel = new();
    readonly Dictionary<string, SlotView> _slots = new();
    readonly List<InventoryRow> _inventory = new();
    readonly Image _doll;
    readonly Canvas _dollCanvas;
    const double DollWidth = 300;
    const double DollHeight = 534;
    const double DollLeft = 260;
    const double DollTop = 86;

    WorldFile.HumanNpcPart? _body;
    WorldFile.HumanNpcPart? _head;
    WorldFile.HumanNpcPart? _hair;
    WorldFile.HumanNpcPart? _beard;
    WorldFile.HumanNpcItem? _rightHand;
    WorldFile.HumanNpcItem? _leftHand;
    WorldFile.HumanNpcItem? _shield;
    WorldFile.HumanNpcItem? _ranged;
    WorldFile.HumanNpcItem? _helmet;
    WorldFile.HumanNpcItem? _amulet;
    WorldFile.HumanNpcItem? _ring1;
    WorldFile.HumanNpcItem? _ring2;
    DiegoTargetChoice? _target;

    public string NpcName => (_name.Text ?? "").Trim();
    public WorldFile.HumanNpcPart? SelectedHead => _head;
    public WorldFile.HumanNpcPart? SelectedBody => _body;
    public WorldFile.HumanNpcPart? SelectedHair => _hair;
    public WorldFile.HumanNpcPart? SelectedBeard => _beard;
    public WorldFile.HumanNpcItem? SelectedRightHand => _rightHand;
    public WorldFile.HumanNpcItem? SelectedLeftHand => _shield ?? _leftHand;
    public WorldFile.HumanNpcItem? SelectedRanged => _ranged;
    public int SelectedRangedSlot => _ranged != null && _ranged.UseType == 6
        ? WorldFile.HumanNpcSlotCrossbow
        : WorldFile.HumanNpcSlotBow;
    public WorldFile.HumanNpcItem? SelectedHelmet => _helmet;
    public WorldFile.HumanNpcItem? SelectedAmulet => _amulet;
    public WorldFile.HumanNpcItem? SelectedRing1 => _ring1;
    public WorldFile.HumanNpcItem? SelectedRing2 => _ring2;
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
        _body = FindPart(_dress.Bodies, "Body_Slave", "HumanBodyParts_Body_Body_Slave.tple")
            ?? (_dress.Bodies.Count > 0 ? _dress.Bodies[0] : null);
        _head = FindPart(_dress.Heads, "Head_Slave_01_S00", "HumanBodyParts_Head_Slave_01_S00.tple")
            ?? (_dress.Heads.Count > 0 ? _dress.Heads[0] : null);

        Title = "Create NPC";
        Width = 1280;
        Height = 900;
        MinWidth = 1280;
        MinHeight = 900;
        MaxHeight = 900;
        ResizeMode = ResizeMode.CanMinimize;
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
        _destination = new ComboBox
        {
            Width = 280, MinHeight = 28, Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            MaxDropDownHeight = 320
        };
        StyleSectorCombo(_destination);
        _status = new TextBlock
        {
            Text = "The slave body is ready. Click body or face to change the visual.",
            Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap
        };
        _create = ActionButton("Create NPC", (_, _) => TryAccept(), accent: true);
        _inventoryHost = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        _doll = new Image { Width = DollWidth, Height = DollHeight, Stretch = Stretch.Uniform };
        _dollCanvas = new Canvas { Width = 836, Height = 700, Background = UiTheme.Panel };

        var root = new DockPanel { LastChildFill = true };
        var header = new StackPanel { Margin = new Thickness(16, 12, 16, 6) };
        header.Children.Add(new TextBlock { Text = "NEW NPC", FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Text });
        header.Children.Add(new TextBlock
        {
            Text = "The window opens on a regular slave. Click a body part to replace that visual.",
            Foreground = UiTheme.Muted, Margin = new Thickness(0, 4, 0, 6), TextWrapping = TextWrapping.NoWrap
        });
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        nameRow.Children.Add(new TextBlock { Text = "Name", Foreground = UiTheme.Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        nameRow.Children.Add(_name);
        nameRow.Children.Add(_destination);
        header.Children.Add(nameRow);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var footer = new DockPanel { Margin = new Thickness(16, 6, 16, 10) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ActionButton("Cancel", (_, _) => { DialogResult = false; Close(); }));
        buttons.Children.Add(_create);
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_status);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var board = new Grid { Margin = new Thickness(12, 2, 12, 4) };
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(268) });
        var doll = BuildDoll();
        Grid.SetColumn(doll, 0);
        board.Children.Add(doll);
        var inventory = BuildInventory();
        Grid.SetColumn(inventory, 1);
        board.Children.Add(inventory);
        root.Children.Add(board);
        Content = root;

        FillDestinations();
        _name.TextChanged += (_, _) => UpdateStatus();
        Closed += (_, _) => _cancel.Cancel();
        RefreshAll();
    }

    UIElement BuildDoll()
    {
        var panel = new StackPanel { Margin = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Center };
        Place(_dollCanvas, _doll, DollLeft, DollTop);
        PlaceHit(_dollCanvas, DollLeft + 28, DollTop + 168, 244, 300, () => PickPart("body"), "Body");
        PlaceHit(_dollCanvas, DollLeft + 96, DollTop + 78, 108, 86, () => PickPart("head"), "Head");
        Place(_dollCanvas, MakeCompactCard("helmet", "helmet", 64, () => PickItem("helmet")), 298, 8);
        Place(_dollCanvas, MakeCompactCard("beard", "beard", 64, () => PickPart("beard")), 378, 8);
        Place(_dollCanvas, MakeCompactCard("hair", "hair", 64, () => PickPart("hair")), 458, 8);
        Place(_dollCanvas, MakeSideCard("right", "weapon", 96, 210, () => PickItem("right")), 4, 96);
        Place(_dollCanvas, MakeSideCard("ranged", "ranged", 96, 150, () => PickItem("ranged")), 4, 360);
        Place(_dollCanvas, MakeSideCard("left", "weapon", 96, 210, () => PickItem("left")), 568, 96);
        Place(_dollCanvas, MakeSideCard("shield", "shield", 96, 150, () => PickItem("shield")), 568, 360);
        Place(_dollCanvas, MakeCompactCard("amulet", "amulet", 44, () => PickItem("amulet")), DollLeft + 128, DollTop + 136);
        Place(_dollCanvas, MakeCompactCard("ring1", "ring", 40, () => PickItem("ring1")), DollLeft + 16, DollTop + 332);
        Place(_dollCanvas, MakeCompactCard("ring2", "ring", 40, () => PickItem("ring2")), DollLeft + 244, DollTop + 332);
        panel.Children.Add(new Border
        {
            BorderBrush = UiTheme.Border, BorderThickness = new Thickness(1),
            Background = UiTheme.Panel, Child = _dollCanvas, HorizontalAlignment = HorizontalAlignment.Center
        });
        return panel;
    }

    UIElement BuildInventory()
    {
        var panel = new StackPanel { Margin = new Thickness(4) };
        panel.Children.Add(Heading("Inventory"));
        panel.Children.Add(Help("Click the chest to open every game item as a card. Mark cards, set quantity, then Done."));
        var chest = MakeChestVisual();
        chest.MouseLeftButtonUp += (_, _) => PickChestItem();
        chest.Cursor = Cursors.Hand;
        panel.Children.Add(chest);
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Height = 470,
            Content = _inventoryHost
        };
        panel.Children.Add(scroll);
        return panel;
    }

    UIElement MakeSideCard(string key, string kind, double width, double height, Action click)
    {
        var image = new Image
        {
            Width = width - 16, Height = height - 16, Stretch = Stretch.Uniform,
            Source = BrowserThumbnails.MakeSlotPictogram(kind)
        };
        var button = new Button
        {
            Content = image, Width = width, Height = height, Padding = new Thickness(4),
            Background = UiTheme.Button, BorderBrush = UiTheme.Border, Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 0, 2), HorizontalAlignment = HorizontalAlignment.Center,
            ToolTip = key
        };
        button.Click += (_, _) => click();
        var caption = CaptionBlock(240);
        var stack = new StackPanel { Width = 248, Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(button);
        stack.Children.Add(caption);
        _slots[key] = new SlotView { Image = image, Caption = caption, Kind = kind };
        return stack;
    }

    UIElement MakeCompactCard(string key, string kind, double size, Action click)
    {
        var image = new Image
        {
            Width = size - 10, Height = size - 10, Stretch = Stretch.Uniform,
            Source = BrowserThumbnails.MakeSlotPictogram(kind)
        };
        var button = new Button
        {
            Content = image, Width = size, Height = size, Padding = new Thickness(3),
            Background = UiTheme.Button, BorderBrush = UiTheme.Border, Cursor = Cursors.Hand,
            ToolTip = key
        };
        button.Click += (_, _) => click();
        var caption = CaptionBlock(size);
        caption.Visibility = Visibility.Collapsed;
        _slots[key] = new SlotView { Image = image, Caption = caption, Kind = kind };
        return button;
    }

    void PlaceHit(Canvas canvas, double x, double y, double w, double h, Action click, string tip)
    {
        var hit = new Button
        {
            Width = w, Height = h, Opacity = 0.01,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
            Cursor = Cursors.Hand, ToolTip = tip
        };
        hit.Click += (_, _) => click();
        Place(canvas, hit, x, y);
    }

    static void Place(Canvas canvas, UIElement element, double left, double top)
    {
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
        canvas.Children.Add(element);
    }

    void FillDestinations()
    {
        _destination.ItemsSource = _targets;
        _destination.DisplayMemberPath = "Label";
        _destination.SelectedIndex = _targets.Count > 0 ? 0 : -1;
        _destination.SelectionChanged += (_, _) =>
        {
            _target = _destination.SelectedItem as DiegoTargetChoice;
            UpdateStatus();
        };
    }

    void PickPart(string slot)
    {
        if (slot == "body")
        {
            var picker = new NpcCardPickerWindow("Choose body",
                new List<NpcCardCategory> { Category("Body", NpcCardPickerWindow.FromParts(_dress.Bodies, "body")) },
                _thumbs, allowClear: false) { Owner = this };
            if (picker.ShowDialog() != true || picker.Selected?.Tag is not WorldFile.HumanNpcPart body) return;
            _body = body;
            RefreshAll();
            return;
        }
        if (slot == "head")
        {
            var picker = new NpcCardPickerWindow("Choose head",
                new List<NpcCardCategory> { Category("Head", NpcCardPickerWindow.FromParts(_dress.Heads, "head")) },
                _thumbs, allowClear: false) { Owner = this };
            if (picker.ShowDialog() != true || picker.Selected?.Tag is not WorldFile.HumanNpcPart head) return;
            _head = head;
            RefreshAll();
            return;
        }
        if (slot == "hair")
        {
            var picker = new NpcCardPickerWindow("Choose hair",
                new List<NpcCardCategory> { Category("Hair", NpcCardPickerWindow.FromParts(_dress.Hairs, "hair")) },
                _thumbs, allowClear: true, headVisual: _head?.Visual ?? "") { Owner = this };
            if (picker.ShowDialog() != true) return;
            if (picker.Cleared)
            {
                _hair = null;
                RefreshAll();
                return;
            }
            if (picker.Selected?.Tag is WorldFile.HumanNpcPart hair)
            {
                _hair = hair;
                RefreshAll();
            }
            return;
        }
        if (slot == "beard")
        {
            var picker = new NpcCardPickerWindow("Choose beard",
                new List<NpcCardCategory> { Category("Beard", NpcCardPickerWindow.FromParts(_dress.Beards, "beard")) },
                _thumbs, allowClear: true, headVisual: _head?.Visual ?? "") { Owner = this };
            if (picker.ShowDialog() != true) return;
            if (picker.Cleared)
            {
                _beard = null;
                RefreshAll();
                return;
            }
            if (picker.Selected?.Tag is WorldFile.HumanNpcPart beard)
            {
                _beard = beard;
                RefreshAll();
            }
        }
    }

    void PickItem(string slot)
    {
        var items = FilterItems(slot);
        var picker = new NpcCardPickerWindow("Choose " + slot,
            new List<NpcCardCategory> { Category("Items", NpcCardPickerWindow.FromItems(items)) },
            _thumbs, allowClear: true) { Owner = this };
        if (picker.ShowDialog() != true) return;
        WorldFile.HumanNpcItem? chosen = picker.Cleared ? null : picker.Selected?.Tag as WorldFile.HumanNpcItem;
        if (slot == "right")
        {
            _rightHand = chosen;
            ApplyTwoHanded("right", chosen);
        }
        else if (slot == "left")
        {
            _leftHand = chosen;
            if (chosen != null) _shield = null;
            ApplyTwoHanded("left", chosen);
        }
        else if (slot == "shield")
        {
            _shield = chosen;
            if (chosen != null)
            {
                _leftHand = null;
                if (IsTwoHanded(_rightHand)) _rightHand = null;
            }
        }
        else if (slot == "ranged") _ranged = chosen;
        else if (slot == "helmet") _helmet = chosen;
        else if (slot == "amulet") _amulet = chosen;
        else if (slot == "ring1") _ring1 = chosen;
        else if (slot == "ring2") _ring2 = chosen;
        RefreshAll();
    }

    void ApplyTwoHanded(string slot, WorldFile.HumanNpcItem? chosen)
    {
        if (chosen == null) return;
        if (IsTwoHanded(chosen))
        {
            if (slot == "right")
            {
                _leftHand = null;
                _shield = null;
            }
            else
            {
                _rightHand = null;
                _shield = null;
            }
            return;
        }
        if (slot == "right" && IsTwoHanded(_leftHand)) _leftHand = null;
        if (slot == "left" && IsTwoHanded(_rightHand)) _rightHand = null;
    }

    static bool IsTwoHanded(WorldFile.HumanNpcItem? item) => item != null && item.UseType == 3;

    void PickChestItem()
    {
        var categories = new List<NpcCardCategory>
        {
            ChestCategory("Weapon 1H", "1h"),
            ChestCategory("Weapon 2H", "2h"),
            ChestCategory("Ranged Weapon", "ranged"),
            ChestCategory("Staff", "staff"),
            ChestCategory("Magic Spells", "spell"),
            ChestCategory("Armor", "armor"),
            ChestCategory("Helmets", "helmet"),
            ChestCategory("Shields", "shield"),
            ChestCategory("Food & Drink", "food"),
            ChestCategory("Potions", "potion"),
            ChestCategory("Plants", "plant"),
            ChestCategory("Keys", "key"),
            ChestCategory("Documents", "document"),
            ChestCategory("Trophy", "trophy"),
            ChestCategory("Amulets", "amulet"),
            ChestCategory("Rings", "ring"),
            ChestCategory("Other", "other")
        };
        var picker = new NpcCardPickerWindow("Choose inventory item", categories, _thumbs, allowClear: false, stockFill: true) { Owner = this };
        if (picker.ShowDialog() != true) return;
        foreach (var pick in picker.StockPicks)
        {
            if (pick.Item == null || pick.Amount <= 0) continue;
            var have = _inventory.FirstOrDefault(r => string.Equals(r.Item.Guid, pick.Item.Guid, StringComparison.OrdinalIgnoreCase));
            if (have != null) have.Amount += pick.Amount;
            else _inventory.Add(new InventoryRow { Item = pick.Item, Amount = pick.Amount });
        }
        RefreshInventory();
        UpdateStatus();
    }

    List<WorldFile.HumanNpcItem> FilterItems(string slot)
    {
        if (slot == "right" || slot == "left") return _dress.Items.Where(IsMeleeWeapon).ToList();
        if (slot == "shield") return _dress.Items.Where(IsShieldItem).ToList();
        if (slot == "ranged") return _dress.Items.Where(IsRangedItem).ToList();
        if (slot == "helmet") return _dress.Items.Where(IsHelmetItem).ToList();
        if (slot == "amulet") return _dress.Items.Where(i => i.UseType == 13).ToList();
        if (slot == "ring1" || slot == "ring2") return _dress.Items.Where(i => i.UseType == 14).ToList();
        return _dress.Items;
    }

    static bool IsMeleeWeapon(WorldFile.HumanNpcItem item) =>
        item.UseType == 2 || item.UseType == 3 || item.UseType == 12 || item.UseType == 51 || item.UseType == 52;

    static bool IsRangedItem(WorldFile.HumanNpcItem item) =>
        item.UseType == 5 || item.UseType == 6;

    static bool IsShieldItem(WorldFile.HumanNpcItem item) =>
        item.UseType == 9 && (
            (item.TemplateName ?? "").IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0
            || (item.Visual ?? "").IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0);

    static bool IsHelmetItem(WorldFile.HumanNpcItem item) =>
        item.UseType == 11
        || (item.TemplateName ?? "").IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0
        || (item.TemplateName ?? "").IndexOf("Helm", StringComparison.OrdinalIgnoreCase) >= 0;

    void RefreshAll()
    {
        NpcCardPreview.LoadNpc(_doll, _thumbs, _body?.Visual ?? "", _head?.Visual ?? "", _hair?.Visual ?? "", _beard?.Visual ?? "", _helmet?.Visual ?? "", _cancel.Token);
        PaintSlot("left", _leftHand);
        PaintSlot("shield", _shield);
        PaintSlot("right", _rightHand);
        PaintSlot("ranged", _ranged);
        PaintSlot("amulet", _amulet);
        PaintSlot("ring1", _ring1);
        PaintSlot("ring2", _ring2);
        PaintPartSlot("helmet", _helmet?.Visual, _helmet?.Icon, "helmet");
        PaintPartSlot("hair", _hair?.Visual, "", "hair");
        PaintPartSlot("beard", _beard?.Visual, "", "beard");
        RefreshInventory();
        UpdateStatus();
    }

    void PaintSlot(string key, WorldFile.HumanNpcItem? item)
    {
        if (!_slots.TryGetValue(key, out var slot)) return;
        if (item == null)
        {
            slot.Image.Source = BrowserThumbnails.MakeSlotPictogram(slot.Kind);
            slot.Caption.Text = "";
            slot.Image.ToolTip = key;
            return;
        }
        slot.Caption.Text = item.TemplateName ?? "";
        slot.Image.ToolTip = item.TemplateName ?? key;
        NpcCardPreview.Load(slot.Image, _thumbs, item.Visual ?? "", item.Icon ?? "", _cancel.Token, slot.Kind);
    }

    void PaintPartSlot(string key, string? visual, string? icon, string kind)
    {
        if (!_slots.TryGetValue(key, out var slot)) return;
        if (string.IsNullOrWhiteSpace(visual))
        {
            slot.Image.Source = BrowserThumbnails.MakeSlotPictogram(kind);
            return;
        }
        if ((kind == "helmet" || kind == "hair" || kind == "beard") && !string.IsNullOrWhiteSpace(_head?.Visual))
        {
            NpcCardPreview.LoadFacialHead(slot.Image, _thumbs, _head!.Visual ?? "", visual ?? "", kind, _cancel.Token);
            return;
        }
        NpcCardPreview.Load(slot.Image, _thumbs, visual ?? "", icon ?? "", _cancel.Token, kind);
    }

    void RefreshInventory()
    {
        _inventoryHost.Children.Clear();
        foreach (var row in _inventory.ToList())
        {
            var current = row;
            string kind = KindOfItem(current.Item);
            var image = new Image { Width = 72, Height = 72, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
            NpcCardPreview.Load(image, _thumbs, current.Item.Visual, current.Item.Icon, _cancel.Token, kind);
            var stack = new StackPanel { Width = 248, Margin = new Thickness(4) };
            stack.Children.Add(image);
            stack.Children.Add(CaptionBlock(240, current.Item.TemplateName ?? ""));
            var qty = new TextBlock
            {
                Text = current.Amount.ToString(), Foreground = UiTheme.Text, Width = 28,
                TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold
            };
            var qtyRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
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
            stack.Children.Add(qtyRow);
            _inventoryHost.Children.Add(stack);
        }
    }

    static string KindOfItem(WorldFile.HumanNpcItem item)
    {
        if (IsShieldItem(item)) return "shield";
        if (IsAmmoItem(item)) return "ammo";
        if (IsRangedWeapon(item)) return "ranged";
        if (IsHelmetItem(item)) return "helmet";
        if (item.UseType == 13) return "amulet";
        if (item.UseType == 14) return "ring";
        if (IsMeleeWeapon(item)) return "weapon";
        if (IsBodyArmorItem(item)) return "body";
        if (IsPotionItem(item)) return "potion";
        if (IsPlantItem(item)) return "plant";
        if (IsDrinkItem(item)) return "drink";
        return "item";
    }

    NpcCardCategory ChestCategory(string label, string bucket)
    {
        return Category(label, NpcCardPickerWindow.FromItems(_dress.Items.Where(item => ChestBucket(item) == bucket)));
    }

    static string ChestBucket(WorldFile.HumanNpcItem item)
    {
        if (IsHelmetItem(item)) return "helmet";
        if (IsShieldItem(item)) return "shield";
        if (IsStaffItem(item)) return "staff";
        if (item.UseType == 2 || item.UseType == 52) return "1h";
        if (item.UseType == 3 || item.UseType == 51) return "2h";
        if (IsRangedWeapon(item)) return "ranged";
        if (IsSpellItem(item)) return "spell";
        if (IsBodyArmorItem(item)) return "armor";
        if (item.UseType == 13) return "amulet";
        if (item.UseType == 14) return "ring";
        if (IsPotionItem(item)) return "potion";
        if (IsPlantItem(item)) return "plant";
        if (IsFoodItem(item)) return "food";
        if (IsDocumentItem(item)) return "document";
        if (IsKeyItem(item)) return "key";
        if (IsTrophyItem(item)) return "trophy";
        return "other";
    }

    static bool IsStaffItem(WorldFile.HumanNpcItem item)
    {
        string name = item.TemplateName ?? "";
        return item.UseType == 12 || name.IndexOf("Staff", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsAmmoItem(WorldFile.HumanNpcItem item) =>
        item.UseType == 4 || item.UseType == 7;

    static bool IsRangedWeapon(WorldFile.HumanNpcItem item) =>
        item.UseType == 4 || item.UseType == 5 || item.UseType == 6 || item.UseType == 7;

    static bool IsSpellItem(WorldFile.HumanNpcItem item)
    {
        string name = item.TemplateName ?? "";
        return name.StartsWith("It_Spell_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("It_Scroll_", StringComparison.OrdinalIgnoreCase)
            || (item.UseType == 15 && item.Category == 9)
            || (item.UseType == 54 && name.IndexOf("Spell", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    static bool IsBodyArmorItem(WorldFile.HumanNpcItem item)
    {
        string name = item.TemplateName ?? "";
        return name.StartsWith("It_Armor_", StringComparison.OrdinalIgnoreCase)
            || name.IndexOf("_Armor", StringComparison.OrdinalIgnoreCase) >= 0
            || item.UseType == 114;
    }

    static bool IsPotionItem(WorldFile.HumanNpcItem item) =>
        (item.TemplateName ?? "").IndexOf("Potion", StringComparison.OrdinalIgnoreCase) >= 0;

    static bool IsPlantItem(WorldFile.HumanNpcItem item)
    {
        string name = item.TemplateName ?? "";
        return item.UseType == 17
            || name.IndexOf("It_Plant", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("It_FakePlant", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsDrinkItem(WorldFile.HumanNpcItem item) =>
        item.UseType == 16 && !IsPotionItem(item);

    static bool IsFoodItem(WorldFile.HumanNpcItem item)
    {
        if (IsPotionItem(item) || IsPlantItem(item)) return false;
        int use = item.UseType;
        return use == 16 || use == 18 || use == 19 || use == 20 || use == 22 || use == 23;
    }

    static bool IsDocumentItem(WorldFile.HumanNpcItem item)
    {
        if (IsSpellItem(item)) return false;
        string name = item.TemplateName ?? "";
        return item.UseType == 42 || item.UseType == 43 || item.UseType == 44
            || item.Category == 7
            || name.IndexOf("Book", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Letter", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Map", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Recipe", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsKeyItem(WorldFile.HumanNpcItem item)
    {
        string name = item.TemplateName ?? "";
        return item.UseType == 45 || item.UseType == 46
            || name.IndexOf("Key", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsTrophyItem(WorldFile.HumanNpcItem item)
    {
        if (item.UseType == 30 || item.UseType == 41 || item.UseType == 50) return true;
        string name = item.TemplateName ?? "";
        return name.IndexOf("Horn", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Fur", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Skin", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Tusk", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sting", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Heart", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("_Leather", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    void TryAccept()
    {
        if (NpcName.Length == 0)
        {
            _status.Text = "Enter a character name.";
            return;
        }
        if (_head == null || _body == null || _target == null)
        {
            _status.Text = "Choose destination, body and head.";
            return;
        }
        DialogResult = true;
        Close();
    }

    void UpdateStatus()
    {
        _create.IsEnabled = NpcName.Length > 0 && _head != null && _body != null && _target != null;
        _status.Text =
            "Body: " + (_body?.TemplateName ?? "(none)") +
            "   Head: " + (_head?.TemplateName ?? "(none)") +
            "   Hair: " + (_hair?.TemplateName ?? "(none)") +
            "   Beard: " + (_beard?.TemplateName ?? "(none)") +
            "   Helmet: " + (_helmet?.TemplateName ?? "(none)") +
            "   Inventory cards: " + _inventory.Count.ToString();
    }

    static WorldFile.HumanNpcPart? FindPart(List<WorldFile.HumanNpcPart> parts, string name, string fileLeaf)
    {
        foreach (var part in parts)
        {
            if (string.Equals(part.TemplateName, name, StringComparison.OrdinalIgnoreCase))
                return part;
            string path = part.TemplatePath ?? "";
            if (path.EndsWith(fileLeaf, StringComparison.OrdinalIgnoreCase))
                return part;
        }
        return null;
    }

    static NpcCardCategory Category(string label, IEnumerable<NpcCardChoice> cards)
    {
        var category = new NpcCardCategory { Label = label };
        category.Cards.AddRange(cards);
        return category;
    }

    static TextBlock CaptionBlock(double width, string text = "") => new()
    {
        Text = text, Width = width, Foreground = UiTheme.Text, FontFamily = new FontFamily("Segoe UI"),
        FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap,
        Margin = new Thickness(0, 2, 0, 0)
    };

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


    static void StyleSectorCombo(ComboBox box)
    {
        box.Background = UiTheme.Button;
        box.Foreground = UiTheme.Text;
        box.BorderBrush = UiTheme.Border;
        box.Template = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='ComboBox'>
  <Grid>
    <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template>
        <ControlTemplate TargetType='ToggleButton'>
          <Border Background='{DynamicResource ChromeButton}' BorderBrush='{DynamicResource ChromeBorder}' BorderThickness='1' Padding='8,3'>
            <Path HorizontalAlignment='Right' VerticalAlignment='Center' Data='M 0 0 L 4 4 L 8 0 Z' Fill='{DynamicResource ChromeInk}'/>
          </Border>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter Margin='8,3,22,3' VerticalAlignment='Center' HorizontalAlignment='Left'
                      Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                      ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}' IsHitTestVisible='False'/>
    <Popup IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
      <Border Background='{DynamicResource ChromePanel}' BorderBrush='{DynamicResource ChromeBorder}' BorderThickness='1' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
        <ScrollViewer SnapsToDevicePixels='True'>
          <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/>
        </ScrollViewer>
      </Border>
    </Popup>
  </Grid>
</ControlTemplate>");
        box.ItemContainerStyle = (Style)XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ComboBoxItem'>
  <Setter Property='Background' Value='{DynamicResource ChromePanel}'/>
  <Setter Property='Foreground' Value='{DynamicResource ChromeInk}'/>
  <Setter Property='Padding' Value='8,4'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='Transparent' BorderThickness='3,0,0,0' Padding='{TemplateBinding Padding}'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource ChromeButtonHover}'/>
          </Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='Bd' Property='Background' Value='{DynamicResource ChromeSelected}'/>
            <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource ChromeAccent}'/>
            <Setter Property='Foreground' Value='{DynamicResource ChromeText}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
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
        }, 16, 42);
        PlaceShape(canvas, new Rectangle
        {
            Width = 150, Height = 28, Fill = dark, Stroke = UiTheme.Border, StrokeThickness = 1.5, RadiusX = 4, RadiusY = 4
        }, 16, 22);
        PlaceShape(canvas, new Rectangle
        {
            Width = 18, Height = 16, Fill = UiTheme.Accent, Stroke = UiTheme.Border, StrokeThickness = 1
        }, 82, 62);
        return new Border
        {
            BorderBrush = UiTheme.Border, BorderThickness = new Thickness(1),
            Child = canvas, HorizontalAlignment = HorizontalAlignment.Left
        };
    }

    static void PlaceShape(Canvas canvas, UIElement shape, double left, double top)
    {
        Canvas.SetLeft(shape, left);
        Canvas.SetTop(shape, top);
        canvas.Children.Add(shape);
    }

    sealed class SlotView
    {
        public Image Image = null!;
        public TextBlock Caption = null!;
        public string Kind = "item";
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
