using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    readonly Image _doll;
    readonly Canvas _dollCanvas;
    readonly List<UIElement> _headHits = new();
    static readonly SolidColorBrush HeadWash = MakeWash();
    const double DollWidth = 450;
    const double DollHeight = 800;
    const double DollLeft = 186;
    const double DollTop = 36;
    const double RasterWidth = 360;
    const double RasterHeight = 640;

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
        Width = 1560;
        Height = 1080;
        MinWidth = 1360;
        MinHeight = 900;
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
            Text = "The slave body is ready. Click body, face, forehead, beard or crown to change the visual.",
            Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap
        };
        _create = ActionButton("Create NPC", (_, _) => TryAccept(), accent: true);
        _destinationHost = new WrapPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _inventoryHost = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        _doll = new Image { Width = DollWidth, Height = DollHeight, Stretch = Stretch.Uniform };
        _dollCanvas = new Canvas { Width = 820, Height = 880, Background = UiTheme.Panel };

        var root = new DockPanel { LastChildFill = true };
        var header = new StackPanel { Margin = new Thickness(18, 16, 18, 8) };
        header.Children.Add(new TextBlock { Text = "NEW NPC", FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Text });
        header.Children.Add(new TextBlock
        {
            Text = "The window opens on a regular slave. Click a body part to replace that visual. Side cards hold weapons, a shield and a bow or crossbow.",
            Foreground = UiTheme.Muted, Margin = new Thickness(0, 4, 0, 8), TextWrapping = TextWrapping.Wrap
        });
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        nameRow.Children.Add(new TextBlock { Text = "Name", Foreground = UiTheme.Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        nameRow.Children.Add(_name);
        nameRow.Children.Add(new TextBlock { Text = "Destination layer", Foreground = UiTheme.Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 8, 0) });
        nameRow.Children.Add(_destinationHost);
        header.Children.Add(nameRow);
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
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
        board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
        var left = BuildLeftCards();
        Grid.SetColumn(left, 0);
        board.Children.Add(left);
        var doll = BuildDoll();
        Grid.SetColumn(doll, 1);
        board.Children.Add(doll);
        var right = BuildRightCards();
        Grid.SetColumn(right, 2);
        board.Children.Add(right);
        var inventory = BuildInventory();
        Grid.SetColumn(inventory, 3);
        board.Children.Add(inventory);
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = board });
        Content = root;

        FillDestinations();
        _name.TextChanged += (_, _) => UpdateStatus();
        Closed += (_, _) => _cancel.Cancel();
        RefreshAll();
    }

    UIElement BuildLeftCards()
    {
        var panel = new StackPanel { Margin = new Thickness(4) };
        panel.Children.Add(Heading("Right hand"));
        panel.Children.Add(Help("Melee weapon, then bow or crossbow."));
        panel.Children.Add(MakeSideCard("right", "weapon", 120, 430, () => PickItem("right")));
        panel.Children.Add(MakeSideCard("ranged", "ranged", 120, 250, () => PickItem("ranged")));
        return panel;
    }

    UIElement BuildRightCards()
    {
        var panel = new StackPanel { Margin = new Thickness(4) };
        panel.Children.Add(Heading("Left hand"));
        panel.Children.Add(Help("Weapon card. A shield clears the left-hand weapon."));
        panel.Children.Add(MakeSideCard("left", "weapon", 120, 430, () => PickItem("left")));
        panel.Children.Add(MakeSideCard("shield", "shield", 120, 250, () => PickItem("shield")));
        return panel;
    }

    UIElement BuildDoll()
    {
        var panel = new StackPanel { Margin = new Thickness(8, 4, 8, 4), HorizontalAlignment = HorizontalAlignment.Center };
        panel.Children.Add(Heading("Slave"));
        panel.Children.Add(Help("Click body or face. Forehead, beard and crown choose hair, beard and helmet."));
        Place(_dollCanvas, _doll, DollLeft, DollTop);
        PlaceHit(_dollCanvas, DollLeft + 40, DollTop + 206, 370, 466, () => PickPart("body"), "Body");
        PlaceHit(_dollCanvas, DollLeft + 168, DollTop + 198, 50, 28, () => PickItem("amulet"), "Amulet");
        Place(_dollCanvas, MakeSideCard("amulet", "amulet", 84, 84, () => PickItem("amulet")), 28, 250);
        Place(_dollCanvas, MakeSideCard("ring1", "ring", 84, 84, () => PickItem("ring1")), 28, 370);
        Place(_dollCanvas, MakeSideCard("ring2", "ring", 84, 84, () => PickItem("ring2")), 28, 490);
        var wallet = MakeWalletVisual();
        wallet.MouseLeftButtonUp += (_, _) => PickChestItem();
        wallet.Cursor = Cursors.Hand;
        Place(_dollCanvas, wallet, 668, 360);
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
        panel.Children.Add(Help("Click the wallet to open every game item as a card. Quantity is only here."));
        panel.Children.Add(_inventoryHost);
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
        var caption = CaptionBlock(width + 24);
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(button);
        stack.Children.Add(caption);
        _slots[key] = new SlotView { Image = image, Caption = caption, Kind = kind };
        return stack;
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
                _thumbs, allowClear: true) { Owner = this };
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
                _thumbs, allowClear: true) { Owner = this };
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
            Category("All", NpcCardPickerWindow.FromItems(_dress.Items)),
            Category("Weapons", NpcCardPickerWindow.FromItems(_dress.Items.Where(i => IsMeleeWeapon(i) || IsRangedItem(i) || IsShieldItem(i)))),
            Category("Armor", NpcCardPickerWindow.FromItems(_dress.Items.Where(IsArmorItem))),
            Category("Jewelry", NpcCardPickerWindow.FromItems(_dress.Items.Where(i => i.UseType == 13 || i.UseType == 14))),
            Category("Other", NpcCardPickerWindow.FromItems(_dress.Items.Where(i => !IsMeleeWeapon(i) && !IsRangedItem(i) && !IsShieldItem(i) && !IsArmorItem(i) && i.UseType != 13 && i.UseType != 14)))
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

    static bool IsArmorItem(WorldFile.HumanNpcItem item) =>
        IsHelmetItem(item) || item.UseType == 114
        || (item.UseType == 9 && !IsShieldItem(item));

    void RefreshAll()
    {
        NpcCardPreview.LoadNpc(_doll, _thumbs, _body?.Visual ?? "", _head?.Visual ?? "", _hair?.Visual ?? "", _beard?.Visual ?? "", _helmet?.Visual ?? "", _cancel.Token, PaintHeadContours);
        PaintSlot("left", _leftHand);
        PaintSlot("shield", _shield);
        PaintSlot("right", _rightHand);
        PaintSlot("ranged", _ranged);
        PaintSlot("amulet", _amulet);
        PaintSlot("ring1", _ring1);
        PaintSlot("ring2", _ring2);
        RefreshInventory();
        UpdateStatus();
    }

    void PaintHeadContours()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(PaintHeadContours);
            return;
        }
        foreach (var hit in _headHits)
            _dollCanvas.Children.Remove(hit);
        _headHits.Clear();
        if (_doll.Source is not BitmapSource bmp || bmp.PixelWidth < 8 || bmp.PixelHeight < 8) return;
        int w = bmp.PixelWidth, h = bmp.PixelHeight;
        var pixels = new byte[w * h * 4];
        bmp.CopyPixels(pixels, w * 4, 0);
        var rows = new List<(int y, int left, int right)>();
        for (int y = 0; y < h; y++)
        {
            int left = w, right = -1;
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4;
                if (pixels[o] > 70 || pixels[o + 1] > 70 || pixels[o + 2] > 80)
                {
                    if (x < left) left = x;
                    if (x > right) right = x;
                }
            }
            if (right >= 0) rows.Add((y, left, right));
        }
        if (rows.Count == 0) return;
        int headTop = rows[0].y;
        int headBottom = headTop;
        foreach (var row in rows)
        {
            if (row.y < headTop) continue;
            int width = row.right - row.left + 1;
            if (width > 90 && row.y > headTop + 28)
                break;
            headBottom = row.y;
        }
        if (headBottom <= headTop + 12) return;
        int span = headBottom - headTop;
        AddContour(rows, headTop, headTop + span * 28 / 100, true, () => PickItem("helmet"), "Helmet");
        AddContour(rows, headTop + span * 28 / 100, headTop + span * 50 / 100, true, () => PickPart("hair"), "Hair");
        AddContour(rows, headTop + span * 50 / 100, headTop + span * 78 / 100, false, () => PickPart("head"), "Face");
        AddContour(rows, headTop + span * 78 / 100, headBottom + 1, true, () => PickPart("beard"), "Beard");
    }

    void AddContour(List<(int y, int left, int right)> rows, int y0, int y1, bool wash, Action click, string tip)
    {
        var band = rows.Where(r => r.y >= y0 && r.y < y1).ToList();
        if (band.Count < 2) return;
        double sx = DollWidth / RasterWidth;
        double sy = DollHeight / RasterHeight;
        var geo = new StreamGeometry();
        using (var gc = geo.Open())
        {
            gc.BeginFigure(MapPoint(band[0].left, band[0].y, sx, sy), true, true);
            for (int i = 1; i < band.Count; i++)
                gc.LineTo(MapPoint(band[i].left, band[i].y, sx, sy), true, false);
            for (int i = band.Count - 1; i >= 0; i--)
                gc.LineTo(MapPoint(band[i].right, band[i].y, sx, sy), true, false);
        }
        geo.Freeze();
        var path = new Path
        {
            Data = geo,
            Fill = wash ? HeadWash : Brushes.Transparent,
            Stroke = wash ? UiTheme.Accent : Brushes.Transparent,
            StrokeThickness = wash ? 1 : 0,
            Cursor = Cursors.Hand,
            ToolTip = tip
        };
        path.MouseLeftButtonUp += (_, _) => click();
        _dollCanvas.Children.Add(path);
        _headHits.Add(path);
    }

    static Point MapPoint(int x, int y, double sx, double sy) =>
        new(DollLeft + x * sx, DollTop + y * sy);

    void PaintSlot(string key, WorldFile.HumanNpcItem? item)
    {
        if (!_slots.TryGetValue(key, out var slot)) return;
        if (item == null)
        {
            slot.Image.Source = BrowserThumbnails.MakeSlotPictogram(slot.Kind);
            slot.Caption.Text = "";
            return;
        }
        slot.Caption.Text = item.TemplateName ?? "";
        NpcCardPreview.Load(slot.Image, _thumbs, item.Visual ?? "", item.Icon ?? "", _cancel.Token, slot.Kind);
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
            var stack = new StackPanel { Width = 120, Margin = new Thickness(4) };
            stack.Children.Add(image);
            if (ShowChestCaption(current.Item))
                stack.Children.Add(CaptionBlock(116, current.Item.TemplateName ?? ""));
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

    static bool ShowChestCaption(WorldFile.HumanNpcItem item) =>
        !IsArmorItem(item) && !IsHelmetItem(item);

    static string KindOfItem(WorldFile.HumanNpcItem item)
    {
        if (IsShieldItem(item)) return "shield";
        if (IsRangedItem(item)) return "ranged";
        if (IsHelmetItem(item)) return "helmet";
        if (item.UseType == 13) return "amulet";
        if (item.UseType == 14) return "ring";
        if (IsMeleeWeapon(item)) return "weapon";
        if (IsArmorItem(item)) return "armor";
        return "item";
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
        FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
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

    static Border MakeWalletVisual()
    {
        var canvas = new Canvas { Width = 120, Height = 96, Background = UiTheme.Panel };
        var leather = new SolidColorBrush(Color.FromRgb(122, 78, 36));
        var dark = new SolidColorBrush(Color.FromRgb(74, 46, 20));
        leather.Freeze();
        dark.Freeze();
        PlaceShape(canvas, new Rectangle
        {
            Width = 88, Height = 62, Fill = leather, Stroke = UiTheme.Border, StrokeThickness = 1.5, RadiusX = 8, RadiusY = 8
        }, 16, 22);
        PlaceShape(canvas, new Rectangle
        {
            Width = 88, Height = 22, Fill = dark, Stroke = UiTheme.Border, StrokeThickness = 1.5, RadiusX = 8, RadiusY = 8
        }, 16, 12);
        PlaceShape(canvas, new Ellipse
        {
            Width = 16, Height = 16, Fill = UiTheme.Accent, Stroke = UiTheme.Border, StrokeThickness = 1
        }, 52, 42);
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

    static SolidColorBrush MakeWash()
    {
        var brush = new SolidColorBrush(Color.FromArgb(56, 197, 106, 34));
        brush.Freeze();
        return brush;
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
