using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

/// <summary>
/// First UX prototype for creating a new NPC from parts.
/// This window is intentionally non-writing: asset catalogues and the native-format
/// factory must be connected only after their contracts are verified.
/// </summary>
internal sealed class NpcCreatorWindow : Window
{
    readonly TextBox _name;
    readonly ComboBox _body;
    readonly ComboBox _head;
    readonly ComboBox _armor;
    readonly ComboBox _weapon;
    readonly ListBox _inventory;
    readonly TextBlock _summary;
    readonly TextBlock _status;

    public NpcCreatorWindow()
    {
        Title = "Создание нового NPC";
        Width = 1120;
        Height = 760;
        MinWidth = 900;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = UiTheme.Window;
        Foreground = UiTheme.Text;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;

        _name = Input("Новый персонаж");
        _body = Picker("Тело", "Каталог тел будет подключён из игровых ресурсов");
        _head = Picker("Голова", "Каталог голов будет подключён из игровых ресурсов");
        _armor = Picker("Одежда и броня", "Выберите предмет из каталога экипировки");
        _weapon = Picker("Оружие", "Выберите предмет из каталога оружия");
        _inventory = new ListBox
        {
            Background = UiTheme.Panel, Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border, MinHeight = 170
        };
        _inventory.Items.Add("Инвентарь пока пуст");
        _summary = new TextBlock { Foreground = UiTheme.Dim, TextWrapping = TextWrapping.Wrap };
        _status = new TextBlock
        {
            Text = "Макет интерфейса. Игровые ресурсы и запись в мир пока не подключены.",
            Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };

        var root = new DockPanel { LastChildFill = true };
        root.Children.Add(BuildHeader());
        DockPanel.SetDock(root.Children[0], Dock.Top);
        var footer = BuildFooter();
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var body = new Grid { Margin = new Thickness(14, 8, 14, 10) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        var steps = BuildSteps();
        Grid.SetColumn(steps, 0);
        body.Children.Add(steps);
        var tabs = BuildTabs();
        Grid.SetColumn(tabs, 1);
        body.Children.Add(tabs);
        var preview = BuildPreview();
        Grid.SetColumn(preview, 2);
        body.Children.Add(preview);
        root.Children.Add(body);
        Content = root;
        _name.TextChanged += (_, _) => UpdateSummary();
        foreach (var picker in new[] { _body, _head, _armor, _weapon })
            picker.SelectionChanged += (_, _) => UpdateSummary();
        UpdateSummary();
    }

    UIElement BuildHeader()
    {
        var panel = new StackPanel { Margin = new Thickness(18, 16, 18, 10) };
        panel.Children.Add(new TextBlock
        {
            Text = "НОВЫЙ NPC", FontSize = 19, FontWeight = FontWeights.SemiBold,
            Foreground = UiTheme.Text
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Соберите персонажа из игровых частей. Технические структуры редактор подготовит сам.",
            Foreground = UiTheme.Muted, Margin = new Thickness(0, 4, 0, 0)
        });
        return panel;
    }

    UIElement BuildSteps()
    {
        var panel = Card();
        panel.Children.Add(Heading("Этапы создания"));
        foreach (var item in new[]
        {
            ("1", "Внешность", "Тело и голова"),
            ("2", "Экипировка", "Одежда и оружие"),
            ("3", "Инвентарь", "Предметы и количество"),
            ("4", "Персонаж", "Имя и игровые параметры"),
            ("5", "Размещение", "Место появления в мире")
        })
        {
            var row = new StackPanel { Margin = new Thickness(0, 8, 0, 8) };
            row.Children.Add(new TextBlock
            {
                Text = item.Item1 + "   " + item.Item2,
                Foreground = UiTheme.Text, FontWeight = FontWeights.SemiBold
            });
            row.Children.Add(new TextBlock
            {
                Text = item.Item3, Foreground = UiTheme.Muted,
                Margin = new Thickness(26, 2, 0, 0), FontSize = 11
            });
            panel.Children.Add(row);
            panel.Children.Add(new Border { Height = 1, Background = UiTheme.Border, Margin = new Thickness(0, 2, 0, 2) });
        }
        panel.Children.Add(new TextBlock
        {
            Text = "Подсказка\nНачните с внешности. Вы сможете вернуться к любому этапу до создания персонажа.",
            TextWrapping = TextWrapping.Wrap, Foreground = UiTheme.Muted,
            Margin = new Thickness(0, 12, 0, 0)
        });
        return panel;
    }

    UIElement BuildTabs()
    {
        var tabs = new TabControl
        {
            Margin = new Thickness(10, 0, 10, 0),
            Background = UiTheme.Window, Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border
        };
        var appearance = new StackPanel { Margin = new Thickness(14) };
        appearance.Children.Add(Heading("Внешность персонажа"));
        appearance.Children.Add(Help("Подберите тело и голову. Выбор будет сразу отображаться в окне 3D после подключения каталога моделей."));
        appearance.Children.Add(Field("Тело персонажа", _body));
        appearance.Children.Add(Field("Голова персонажа", _head));
        appearance.Children.Add(Help("Позже здесь появятся миниатюры, фильтры по расе/полу и кнопка предпросмотра выбранной модели."));
        tabs.Items.Add(new TabItem { Header = "Внешность", Content = appearance });

        var equipment = new StackPanel { Margin = new Thickness(14) };
        equipment.Children.Add(Heading("Одежда и вооружение"));
        equipment.Children.Add(Field("Одежда / броня", _armor));
        equipment.Children.Add(Field("Основное оружие", _weapon));
        equipment.Children.Add(Field("Дополнительное оружие", Picker("Дополнительное оружие", "Не выбрано")));
        equipment.Children.Add(Field("Щит", Picker("Щит", "Не выбран")));
        equipment.Children.Add(Help("Экипировка будет подбираться из игровых предметов с проверкой совместимости слотов."));
        tabs.Items.Add(new TabItem { Header = "Экипировка", Content = equipment });

        var inventory = new StackPanel { Margin = new Thickness(14) };
        inventory.Children.Add(Heading("Инвентарь"));
        inventory.Children.Add(Help("Добавляйте предметы, которые персонаж будет носить с собой. Экипировка и содержимое инвентаря — разные вещи."));
        inventory.Children.Add(_inventory);
        var inventoryButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        inventoryButtons.Children.Add(ActionButton("Добавить предмет", (_, _) => AddInventoryItem()));
        inventoryButtons.Children.Add(ActionButton("Удалить выбранный", (_, _) =>
        {
            if (_inventory.SelectedItem != null) _inventory.Items.Remove(_inventory.SelectedItem);
            if (_inventory.Items.Count == 0) _inventory.Items.Add("Инвентарь пока пуст");
            UpdateSummary();
        }));
        inventory.Children.Add(inventoryButtons);
        tabs.Items.Add(new TabItem { Header = "Инвентарь", Content = inventory });

        var identity = new StackPanel { Margin = new Thickness(14) };
        identity.Children.Add(Heading("Кто этот персонаж?"));
        identity.Children.Add(Field("Имя персонажа", _name));
        identity.Children.Add(Field("Фракция", Picker("Фракция", "Выберите фракцию из игровых данных")));
        identity.Children.Add(Field("Здоровье", Input("100")));
        identity.Children.Add(Field("Уровень", Input("1")));
        identity.Children.Add(Help("Остальные характеристики и поведение будут добавляться по мере подтверждения их игровых PropertySet."));
        tabs.Items.Add(new TabItem { Header = "Персонаж", Content = identity });

        var placement = new StackPanel { Margin = new Thickness(14) };
        placement.Children.Add(Heading("Где появится NPC?"));
        placement.Children.Add(Help("По умолчанию персонаж будет размещён перед активной камерой. Вы сможете передвинуть его в сцене."));
        placement.Children.Add(Field("Сектор", Picker("Сектор", "Текущий сектор проекта")));
        placement.Children.Add(Field("Слой", Picker("Динамический слой", "Выберем зарегистрированный Dynamic-слой")));
        placement.Children.Add(new CheckBox
        {
            Content = "Создать точку появления / FreePoint, если она нужна выбранному типу NPC",
            Foreground = UiTheme.Text, Margin = new Thickness(0, 12, 0, 0),
            IsChecked = true
        });
        tabs.Items.Add(new TabItem { Header = "Размещение", Content = placement });
        return tabs;
    }

    UIElement BuildPreview()
    {
        var panel = Card();
        panel.Children.Add(Heading("Предпросмотр"));
        var viewport = new Border
        {
            Height = 330, Background = new SolidColorBrush(Color.FromRgb(28, 31, 34)),
            BorderBrush = UiTheme.Border, BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = "3D\n\nЗдесь будет персонаж\nв выбранном теле и экипировке",
                Foreground = UiTheme.Muted, TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            }
        };
        panel.Children.Add(viewport);
        panel.Children.Add(Heading("Состав персонажа"));
        panel.Children.Add(_summary);
        panel.Children.Add(new TextBlock
        {
            Text = "Никакие файлы игры не изменяются в этом макете.",
            Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0), FontSize = 11
        });
        return panel;
    }

    UIElement BuildFooter()
    {
        var grid = new Grid
        {
            Margin = new Thickness(18, 8, 18, 14),
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Auto }
            }
        };
        Grid.SetColumn(_status, 0);
        grid.Children.Add(_status);
        var cancel = ActionButton("Закрыть", (_, _) => Close());
        Grid.SetColumn(cancel, 1);
        cancel.Margin = new Thickness(8, 0, 8, 0);
        grid.Children.Add(cancel);
        var create = ActionButton("Создать NPC", (_, _) =>
        {
            MessageBox.Show(this,
                "Это UX-макет. Перед записью в мир нужно подключить проверенный NPC Factory и каталоги игровых ресурсов.",
                "Создание NPC пока недоступно", MessageBoxButton.OK, MessageBoxImage.Information);
        }, accent: true);
        Grid.SetColumn(create, 2);
        create.IsEnabled = false;
        create.ToolTip = "Будет включено после подключения проверенного механизма создания NPC.";
        grid.Children.Add(create);
        return grid;
    }

    void AddInventoryItem()
    {
        if (_inventory.Items.Count == 1 && Equals(_inventory.Items[0], "Инвентарь пока пуст"))
            _inventory.Items.Clear();
        _inventory.Items.Add("Новый предмет — каталог будет подключён");
        _inventory.SelectedIndex = _inventory.Items.Count - 1;
        UpdateSummary();
    }

    void UpdateSummary()
    {
        _summary.Text = "Имя: " + _name.Text +
            "\nТело: " + (_body.SelectedItem ?? "не выбрано") +
            "\nГолова: " + (_head.SelectedItem ?? "не выбрана") +
            "\nОдежда: " + (_armor.SelectedItem ?? "не выбрана") +
            "\nОружие: " + (_weapon.SelectedItem ?? "не выбрано") +
            "\nПредметов в инвентаре: " + (_inventory.Items.Count == 1 && Equals(_inventory.Items[0], "Инвентарь пока пуст") ? 0 : _inventory.Items.Count);
    }

    static StackPanel Card() => new()
    {
        Background = UiTheme.Panel, Margin = new Thickness(0, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Stretch
    };

    static TextBlock Heading(string text) => new()
    {
        Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold,
        Foreground = UiTheme.Text, Margin = new Thickness(0, 0, 0, 10)
    };

    static TextBlock Help(string text) => new()
    {
        Text = text, Foreground = UiTheme.Muted, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 12)
    };

    static TextBox Input(string value) => new()
    {
        Text = value, MinHeight = 28, Padding = new Thickness(6, 3, 6, 3),
        Background = UiTheme.Button, Foreground = UiTheme.Text,
        BorderBrush = UiTheme.Border, CaretBrush = UiTheme.Text
    };

    static ComboBox Picker(string label, string hint)
    {
        var box = new ComboBox
        {
            MinHeight = 28, IsEditable = false,
            Background = UiTheme.Button, Foreground = UiTheme.Text,
            BorderBrush = UiTheme.Border
        };
        box.Items.Add("Каталог не подключён — " + hint);
        box.SelectedIndex = 0;
        return box;
    }

    static UIElement Field(string label, Control control)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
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
