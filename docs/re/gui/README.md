# GUI resources — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `g3.gui.res` / `theme_g3.thm`. Соседние `.bik` / `.wav` по указанию пользователя не разбирались. Статус A не ставится: GUI cases не покрыты тестами.  
**Reader эталона:** отдельного GUI resource parser в Formats нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md), DDS [../dds/README.md](../dds/README.md), Library/icons [../library/README.md](../library/README.md).

## 1. Scope и варианты

Editor tree `D:\Data\Data\gui` держит два не-DDS файла ресурсов интерфейса: текстовый `g3.gui.res` и compiled theme `theme_g3.thm`. Соседние `.dds` уже в [dds/README.md](../dds/README.md).

Локальный поиск 2026-12-24:

| Корень | `.gui.res` / `.thm` |
|---|---:|
| `D:\Data\Data` | 1 / 1 |
| `D:\Data` | 1 / 1 |
| `D:\Gothic 3` loose | 0 / 0 |
| `D:\GWE` | 0 / 0 |

Оба файла лежат под `D:\Data\Data\gui`. Loose `D:\Gothic 3\Data\gui` нет. Retail копия — `gui.pak`.

| Файл | Size | Дата | Контейнер |
|---|---:|---|---|
| `gui/resources/g3.gui.res` | 584924 | 2024-11-19 15:18:45 | текст, не GENOMFLE |
| `gui/themes/g3/compiled/theme_g3.thm` | 53510 | 2010-05-25 02:58:43 | GENOMFLE wrap 1 |

Loose `g3.gui.res` отличается от `gui.pak`. `theme_g3.thm` совпал с pak.

Пропущенные по указанию пользователя leftover: `.bik` 9 в `D:\Data\Data\Video`; pak-only `.wav` 269 в `Sound.pak`. Следующий leftover без паспорта: `IGL\hud_icons`, затем `Strings\SVMAdmin.dat` / `TeacherSVMs.dat`.

## 2. Источники знаний

- локальное измерение 2026-12-24 loose `D:\Data\Data\gui` и retail `gui.pak`
- `G3PakArchive.Read` / `ReadEntry`
- `WorldFile.Open` отвергает `g3.gui.res` как `need GENOMFLE`, `theme_g3.thm` как `node version not supported: 0x1`
- retail `Engine.dll`: путь `data/gui/resources/g3.gui.res`, `eCGUIModule::LoadResources`, `.thm` рядом с `themes/` / `compiled/`
- editor `D:\Data\Data\Engine.dll`: тот же путь, `eCGUIModule`, `eCThemeAdmin::CreateFontA`, `theme_g3_element_listctrl_item_tiles_selector.bmp`
- `D:\Data\Data\Genome.exe`: `data/gui/resources/g3.gui.res` и templates `ge_gui_resources.h` / `ge_gui_form.h`
- retail/editor `GUI.dll`: `GUI.Window.Class`
- retail/editor `GFC.dll` и `Game.dll`: `CFFGFCStatic` / `FFGFC`
- retail/editor `SharedBase.dll`, `Importer.dll`, `FileSystem.dll`: GUI resource needles нет

Наличие ASCII в DLL — наличие строк, не разбор кода.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `gui/resources/g3.gui.res` | 584924 | `90215F46681B7223B8BD773B78C7155362BDB561AEAC418ACCFC174AE5FED961` | loose 2024, XML-like text |
| `gui/themes/g3/compiled/theme_g3.thm` | 53510 | `AC7B0CF33FC5E154C4F4B10DA1B248DDCB4D2087A93F7CB6AA3B0CD7838724BC` | GENOMFLE, table 165 |
| `GAME/Data/gui.pak` `resources/g3.gui.res` | 549251 | `430EB3F802B2D9D8270207861FC0A088DFCEFAD76421D29D37187C79939C934D` | retail text, DIFF vs loose |
| `GAME/Data/gui.pak` `themes/g3/compiled/theme_g3.thm` | 53510 | `AC7B0CF33FC5E154C4F4B10DA1B248DDCB4D2087A93F7CB6AA3B0CD7838724BC` | MATCH loose |
| `GAME/Data/gui.pak` | 79504282 | `183D27234F9910A96F0078F9FCFFBD453C8D05E2C91ED405BFCF590D0167005E` | 79 entries |

Head:

- loose/pak `g3.gui.res`: `<resources\r\n>\r\n\t<user\r\n\t\tNextID="10001"`
- `theme_g3.thm`: `47454e4f4d464c450100c1a000000100000000000a000000010000003a00000000050000`

## 4. Структура блоков

Все многобайтные поля little-endian.

### 4.1 `g3.gui.res`

Файл — текст без BOM, UTF-8/ASCII, только CRLF, без NUL. XML declaration нет. Корень `<resources>`. Теги часто разорваны переводом строки: `<resources` затем `>`. `xml.etree.ElementTree` разбирает и loose, и pak.

Секции корня на обоих вариантах: `user`, `controls`, `dialogs`, `bitmaps`, `cursors`, `themes`. `user` / `bitmaps` / `cursors` / `themes` пустые. `NextID`: user `10001`, bitmaps `40001`, cursors `50001`, themes `60001`. `dialogs` `NextID` `30108` на обоих.

Дочерние теги: `window`, `image`, `item`. Атрибуты — `Key="value"` на отдельных строках.

| Поле | pak | loose |
|---|---:|---:|
| size | 549251 | 584924 |
| CRLF lines | 18730 | 19913 |
| `window` | 935 | 1007 |
| `controls` top `window` | 424 | 438 |
| `dialogs` top `window` | 62 | 65 |
| `image` | 96 | 96 |
| `item` | 60 | 60 |
| attribute keys | 62 | 62 |
| `ResName` unique | 486 | 530 |
| `GUI.Window.Font.Face` | 500, все `Times New Roman` | 516, все `Times New Roman` |
| `controls` `NextID` | `20842` | `20849` |

Классы `GUI.Window.Class` pak: Static 536, Button 134, Slider 78, View 62, ListCtrl 50, HeaderCtrl 25, RadioButton 20, TabCtrl 12, ProgressBar 10, AnimateCtrl 4, CheckBox 4. Loose: Static 605, View 65, остальные те же.

Общие window-атрибуты: `GUI.Window.Anchor`, `Class`, `Dock`, `ID`, `Name`, `Placement`, `Style`. `Placement` всегда 4 числа. View несёт `GFC.FileHeader` / `GFC.FileImplement`. `GUI.AnimateCtrl.Video` пуст на 4/4. `GUI.TabCtrl.Image.File` пуст на 96/96.

Первое отличие loose vs pak — offset 81: `controls` `NextID` `20849` против `20842`. Loose добавляет 44 `ResName` и 3 dialog: `IDD_STATIC_LEGENDS`, `IDD_USER_MODAL`, `IDD_VIEW_BAR_ASSIGN_QUICKSLOTS`. Pak-only `ResName` нет.

`GUI.Window.ID` не уникален глобально: pak 425 unique из 935, loose 474 unique из 1007. Многие View ID равны `4294967295`.

### 4.2 `theme_g3.thm`

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 8 | bytes | `GENOMFLE` | B |
| 8 | 2 | U16 | wrap `1` | B |
| 10 | 4 | I32 | tableOff `41153` | B |
| 14 | 2 | U16 | `1` | B |
| 16 | | | payload до tableOff | см. ниже |
| 41153 | | | `DEADBEEF` + flag `1` + 165 strings | B, leftover 0 |

Таблица читается до EOF. Strings все ASCII: `[0]` `g3`, `[1]` `/data/gui/themes/g3/compiled//theme_g3_00.dds`, `[2..164]` 163 пути `/data/gui/themes/g3/elements/theme_g3_element_*.bmp`.

Payload 41139 байт. Измеренный каркас:

| Offset | Size | Наблюдение | Status |
|---|---:|---|---|
| 14 | 4 | U32 `1` | B |
| 32 | 2 | U16 `1280` | B |
| 36 | 2 | U16 `1024` | B |
| 40 | 2 | U16 `32` | B |
| 44 | 2 | U16 `32` | B |
| 268 | 294 | 7 записей по 42 байта | B layout, смысл C |
| 562 | 4 | U32 `163` | B; совпал с числом BMP strings |
| 672 | 40338 | 162 записи по 249 байт | B |
| 41010 | 143 | последняя запись короче | B length, смысл C |

U16 `1280` / `1024` не равны размеру loose `theme_g3_00.dds` 2048×2048. Назначение этих полей — C.

42-байтная запись: U32 `1`, U16 `1`, четыре U32, 12-байтный блок с маркером `88 00 1b 10`, затем нули. Первая четвёрка `299,303,427,431`.

249-байтная запись начинается с U16 `0`, затем блоки `88 00 1b 10` + 8 байт. На offset `+78` стоит U16 `30` и UTF-16 `Times New Roman`. Таких шрифтовых вхождений 163, stride 249 на 162 интервалах. Смысл цветовых блоков и хвоста записи — C. Последняя запись 143 байта тоже содержит тот же шрифт и доходит до tableOff.

Пути BMP/DDS внутри payload не повторяются: они только в таблице строк. Nested смысл payload после измеренного каркаса оставлен RAW.

## 5. String tables / remapping

`g3.gui.res` хранит имена и пути как текст атрибутов. `theme_g3.thm` использует обычную таблицу `DEADBEEF`, flag 1, U16 length + Latin1. Remapping индекса payload на table index на этом проходе не доказан.

## 6. References / GUID

- `g3.gui.res` ссылается на texture path в `GUI.Static.Bitmap`, `GUI.View.Bitmap`, `GUI.ProgressBar.Bitmap.*`. GUID нет.
- Loose unique leaf: 106 (`104` `.tga`, `1` `.dds`, `1` `.bmp`). Pak unique leaf: 73. Эти leaf под `D:\Data\Data\gui` как отдельные файлы не найдены. Loose compiled icons держат atlas-имена `g3_hud_*.dds`, не эти leaf.
- `theme_g3.thm` ссылается на `theme_g3_00.dds` и 163 BMP. Loose `theme_g3_00.dds` есть, 4194432 байт. Каталога `gui\themes\g3\elements` и этих BMP нет.
- GUID в обоих файлах не найден.

## 7. Decoder status

Отдельного GUI resource reader в `GenomeWorldEditor.Vortice.Formats` и WPF нет.

`WorldFile.Open`:

| Файл | Результат |
|---|---|
| loose / pak `g3.gui.res` | `old/unsupported format (need GENOMFLE)` |
| loose / pak `theme_g3.thm` | `node version not supported: 0x1` |

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 341504 байт, SHA-256 `23D7D4C36FF0423313CF2A165A69960298C9AEACFB2FF0043AB2EF8063D80CC8`. Парсер не менялся.

## 8. Pak

`gui.pak` 79504282 байт, SHA `183D27234F9910A96F0078F9FCFFBD453C8D05E2C91ED405BFCF590D0167005E`, LastWriteTime 2026-12-15 16:22:45. Entries 79: 77 `.dds`, 1 `.gui.res`, 1 `.thm`. `gui.p00` / `.cpt` нет.

| Entry | Size | Packed | Comp | vs loose |
|---|---:|---:|---:|---|
| `resources/g3.gui.res` | 549251 | 44548 | 2 | DIFF |
| `themes/g3/compiled/theme_g3.thm` | 53510 | 3801 | 2 | MATCH |

Encryption 0. DDS hash уже в [dds/README.md](../dds/README.md).

Остальные просмотренные тома содержат 0 `.gui.res` / `.thm`: `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Strings.pak`, `Speedtrees.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.pak33`, `.p00_33`, `.cp33`.

## 9. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.gui.res` / `.thm` | 1 / 1 |
| `g3.gui.res` XML parse | pak и loose |
| `g3.gui.res` GENOMFLE | 0 |
| `theme_g3.thm` GENOMFLE wrap 1 / table to EOF | да |
| `theme_g3.thm` table count | 165 |
| `theme_g3.thm` font `Times New Roman` | 163 |
| `gui.pak` thm hash vs loose | MATCH |
| `gui.pak` res hash vs loose | DIFF |
| `WorldFile.Open` Success | 0 |

## 10. Opaque / unknown

- Полный смысл prefix `theme_g3.thm` до offset 268, включая U16 `1280` / `1024`.
- Смысл 42-байтных записей, цветовых блоков `88 00 1b 10` и хвоста 249-байтных записей.
- Почему последняя theme-запись 143 байта, а не 249.
- Как runtime резолвит отсутствующие BMP/TGA leaf.
- Почему loose `g3.gui.res` 2024 года отличается от retail pak.
- Runtime загрузка GUI resources.

## 11. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но GUI cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, XML census loose/pak, GENOMFLE/table `theme_g3.thm`, prefix/record walk, `gui.pak` hash, listing остальных томов, `WorldFile.Open`. Writer нет. Round-trip не измерялся.

## 12. Open questions

- Должен ли Formats получить readers для `.gui.res` / `.thm`.
- Как декодировать theme payload до семантики цветов и метрик.
- Какой вариант `g3.gui.res` использует runtime: loose 2024 или pak.
- Какой следующий leftover: `IGL\hud_icons`, затем Strings SVM.

## 13. История

- 2026-12-24: измерены loose `g3.gui.res` / `theme_g3.thm`, retail `gui.pak` и отсутствие Formats reader; паспорт первого прохода. Парсер не менялся.
