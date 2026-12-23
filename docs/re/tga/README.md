# TGA — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.tga`. Packed `.ximg` и `.dds` заново не разбирались. Статус A не ставится: TGA не покрыт тестами.  
**Reader эталона:** отдельного TGA parser в Formats нет. `XimgParser.Parse` эти файлы отвергает. WPF preview идёт через `BitmapImage`, не через Formats.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: packed сосед [../ximg/README.md](../ximg/README.md), loose DDS [../dds/README.md](../dds/README.md), material paths [../xshmat/README.md](../xshmat/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md).

## 1. Scope и варианты

`.tga` — Truevision TGA. Файл не имеет `GENOMFLE`. Это исходная/служебная форма изображений редактора. Мировые текстуры в retail в основном хранятся как packed `.ximg`; loose editor tree держит те же stem как `.dds`.

Локальный поиск 2026-12-23:

| Корень | `.tga` |
|---|---:|
| `D:\Data\Data` | 33 |
| `D:\Data` | 33 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |

Все 33 файла лежат под `D:\Data\Data`:

| Папка | Count |
|---|---:|
| `Materials\Images\_Intern` | 29 |
| `_compiledImage\_special` | 4 |

Четыре `_special` файла: `G3_Color_LUT_HDR.tga`, `G3_Color_LUT_LDR.tga`, `G3_Color_LUT_Template.tga`, `G3_Noisy_Urban.tga`. Loose `.ximg` рядом нет.

На корпусе один image type: `2` uncompressed true-color. Colormap type `0`, ID length `0`, origin `0,0`. Коротких файлов нет. RLE type `10` нет.

| Вариант | Count | Notes |
|---|---:|---|
| depth 24, descriptor `0` | 19 | BGR, bottom-left |
| depth 24, descriptor `32` | 2 | `blue.tga`, `static_text.tga`; bit 5 top-left |
| depth 32, descriptor `8` | 12 | BGRA, 8 alpha bits, bottom-left |

Размеры: min 66 (`blue.tga`), median 3116, max 786476 (`checker_grey.tga` / `console.tga`). Уникальных SHA-256: 29.

Дубли:

| SHA-256 | Файлы |
|---|---|
| `AFD7A79EFB5C8096DA64615250FDE0C92F0B01ECAA7F40CA305551290443F977` | `dlg.tga`, `edit.tga`, `progress.tga` |
| `E0982EDF20F193F238D2510B84CFB9DD0D3DF1BEC48EA85513AD23BEB95CB26A` | `healthbar_bg.tga`, `scrollbar.tga` |
| `56D46A48731D8B00CFEE9EE8F01E99A8C1165D836E3DC001D018C9EC1E7EF32E` | `healthbar_progress.tga`, `red.tga` |

Даты: 2004-03-23 ×26, 2024-06-07 ×4 (четыре `_special`), 2004-03-01 `checker_grey`, 2002-11-07 `EchoBright0000`, 2005-12-09 `Vegetaion_AlphaDisolve`.

Width/height: 4×4 ×6, 16×16 ×8, 32×32 ×3, 128×128 ×3, 256×16 ×4, 256×32 ×3, 256×256 ×3, 512×256 ×1, 512×512 ×2.

Этот корпус не покрывает мировые texture stem. `.xshmat` хранит 2111 путей `.tga` / 1231 unique stem; из них loose `.tga` совпал только `console`. `.spt` хранит 96 unique `.tga` stem, loose совпадений 0. Runtime remap `.tga` → `.dds` / `.ximg` этим проходом не доказывался.

## 2. Источники знаний

- локальное измерение 2026-12-23 loose tree, `Materials.pak` и `_compiledImage.pak`
- `G3PakArchive.Read` / `ReadEntry`
- `WorldFile.Open` отвергает `.tga` как `old/unsupported format (need GENOMFLE)`
- `XimgParser.Parse` отвергает `.tga` как `unsupported ximg format`
- `WpfResourceResolver.LoadTextureBytesFromPath` для `.tga` возвращает `null`
- `BrowserThumbnails` открывает `.tga` через WPF `BitmapImage`; decode success на корпусе не измерялся
- retail `Engine.dll`: `.tga` ×26 и `.TGA` ×1, `eCResourceImage` ×135, `TRUEVISION` нет
- editor `D:\Data\Data\Engine.dll`: `.tga` ×22, `TRUEVISION` ×1, `eCResourceImage` ×134
- retail `Game.dll`: `.tga` ×89; editor `Game.dll`: `.tga` ×97
- retail/editor `Importer.dll`: `.tga` ×3, `eCResourceImage` ×1
- retail/editor `SharedBase.dll` и retail `GUI.dll`: `.tga` нет
- `D:\Data\Data\Genome.exe`: `.tga` ASCII ×3 и UTF-16 ×10
- `D:\Data\Data\Genome.pdb`: `.tga` нет, `eCResourceImage` ×40

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена полей ниже — измеренные offset стандартного TGA header; семантика depth/descriptor сверена размером payload.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Materials/Images/_Intern/blue.tga` | 66 | `5508D779DDACE8B6CAB761F36BF0D9585E27DF3C5C946D2B2DCD6B45CF8F4F7F` | min size, 4×4 depth 24, desc 32, без footer |
| `Materials/Images/_Intern/green.tga` | 92 | `161C618A9A44C1F2D834D5786FEFAC17497463B6378674F4285A23958FD2AA51` | 4×4 depth 24, footer |
| `Materials/Images/_Intern/cursor.tga` | 16402 | `EE9C03213F9AD25F94D37A47869B7FB475E1AF69C23FA663FCCDD75216FA2AA3` | 256×16 depth 32, без footer |
| `Materials/Images/_Intern/FONT_default.tga` | 524332 | `134AF6B5EB38C6E78438F61820D6199008EEA9719F63AB24CACFABFC1BF667E4` | 512×256 depth 32 |
| `Materials/Images/_Intern/checker_grey.tga` | 786476 | `F7244AC9486766BF7BDC0C40FF67BC50BF7CCEA496BCEEF9722983FF526BEF79` | max size, 512×512 depth 24 |
| `Materials/Images/_Intern/console.tga` | 786476 | `DCFD1620735543D21BACB81D0DFCF408599E346C0E2B1E960059F4B945EB4BFB` | тот же size, другой hash; единственный loose stem из `.xshmat` |
| `Materials/Images/_Intern/Iris-b.tga` | 259859 | `CB5A710C4D39A3F913A1F257EBA7FCEFCC554DA2C7664CD55F5324D58E8DEB7C` | 256×256 depth 24, extra 63207 RAW |
| `Materials/Images/_Intern/Iris-blaugruen.tga` | 196652 | `AA936EDDE1F5BCF9B7AE57B85257D03EDCC168F9B32657759CABE49EE365C65F` | 256×256 depth 24, обычный footer |
| `Materials/Images/_Intern/Vegetaion_AlphaDisolve.tga` | 196652 | `C2ADB37375B5C0C00484D58F7C70B583207C454FB341C9F98F58F0F2EFA63990` | 256×256 depth 24; sibling DDS RGB32 |
| `Materials/Images/_Intern/Augapfel.tga` | 49196 | `C8F59553F0A7149A2F4A7C5ECE896FD7EAEB3A238606C88C1D658C9E991A857C` | 128×128 depth 24 |
| `_compiledImage/_special/G3_Color_LUT_HDR.tga` | 12332 | `A8BF13F499CDA5FC3B4A05FDE4B78389B6953A14C9ADD557615A42D21895834C` | 256×16 depth 24, footer |
| `_compiledImage/_special/G3_Color_LUT_LDR.tga` | 12332 | `F921505657793454664B7580C794BA637F8B792C55D3AB54B66EDA84FD584649` | 256×16 depth 24, footer |
| `_compiledImage/_special/G3_Color_LUT_Template.tga` | 12306 | `ED4411F4EB54146812684988E28AB4D96C691C44857767D607FB5A5278C8C262` | 256×16 depth 24, без footer |
| `_compiledImage/_special/G3_Noisy_Urban.tga` | 49196 | `32096A56D59DC70B0E4B753261A4CF285F7BD8F6D989C8035D3F16EBC60375C5` | 128×128 depth 24, без DDS sibling |
| `GAME/Data/Materials.pak::Images/_Intern/blue.tga` | 66 | `5508D779DDACE8B6CAB761F36BF0D9585E27DF3C5C946D2B2DCD6B45CF8F4F7F` | hash совпал с loose |
| `GAME/Data/_compiledImage.pak::_special/G3_Color_LUT_HDR.tga` | 12332 | `A8BF13F499CDA5FC3B4A05FDE4B78389B6953A14C9ADD557615A42D21895834C` | hash совпал с loose |

## 4. Структура блоков

Все многобайтные поля little-endian. Pixel payload начинается на offset 18: ID length 0 и colormap нет.

### 4.1 Header

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 1 | U8 | ID length `0` | B на 33/33 |
| 1 | 1 | U8 | colormap type `0` | B на 33/33 |
| 2 | 1 | U8 | image type `2` | B на 33/33 |
| 3 | 5 | bytes | colormap spec | B zeros на 31; `00 00 00 00 18` на `blue.tga` и `static_text.tga` |
| 8 | 2 | U16 | x origin `0` | B на 33/33 |
| 10 | 2 | U16 | y origin `0` | B на 33/33 |
| 12 | 2 | U16 | width | B |
| 14 | 2 | U16 | height | B |
| 16 | 1 | U8 | pixel depth | B: `24` ×21, `32` ×12 |
| 17 | 1 | U8 | descriptor | B: `0` ×19, `8` ×12, `32` ×2 |
| 18 | rest | bytes | pixel payload | B size на 32/33 |

Descriptor bit 3 (`8`) стоит ровно на 12 файлах depth 32. Bit 5 (`32`) стоит на двух depth 24 файлах. Interleave bits 6-7 = `0` на 33/33.

Контроль `blue.tga`: header `00 00 02 00 00 00 00 18 00 00 00 00 04 00 04 00 18 20`, затем 16 пикселей `7F 2E 2E`. Footer нет. Size `18+48=66`.

### 4.2 Payload и footer

Ожидаемый payload: `width * height * (depth/8)`. На 32/33 `fileSize` равен `18 + payload` либо `18 + payload + 26`.

TGA 2.0 footer: 26 байт `00*8 + TRUEVISION-XFILE.\0`. На 27 файлах footer есть в конце файла, extension offset `0`, developer offset `0`. Footer нет на 6 файлах: `G3_Color_LUT_Template.tga`, `blue.tga`, `cursor.tga`, `healthbar_bg.tga`, `scrollbar.tga`, `static_text.tga`.

`Iris-b.tga` — единственное исключение размера. Header 256×256 depth 24, payload 196608. Сразу после payload лежат 26 байт `00*8 + TRUEVISION-XFILE.` и terminator `C6`, не `00`. Затем 63207 extra байт, затем обычный footer в EOF. Extra не является вторым TGA header, PNG, DDS, GENOMFLE, G3IMG, Photoshop или 8BIM. Пара байт `FF D8` внутри extra не доказана как JPEG. Extra оставлен RAW.

Pixel bytes после header не декодировались. Channel order BGR/BGRA взят из стандартного TGA для type 2 и не сверялся независимым decoder.

## 5. String tables и remapping

Отдельной string table нет. Имя изображения — имя файла.

Соседний loose `.dds` stem в `_compiledImage\_Intern` есть у 28 из 29 Materials `.tga`. Width/height совпали на 28/28. FourCC sibling: DXT1 ×15, DXT3 ×12, RGB32 ×1 (`Vegetaion_AlphaDisolve`). `Vegetaion_AlphaDisolve` также имеет `Materials\Images\_Intern\Vegetaion_AlphaDisolve.dds`. Нет DDS sibling: `Iris-b.tga` и четыре `_compiledImage\_special` `.tga`.

`.xshmat` и `.spt` ссылаются на `.tga` имена, которых в этом loose корпусе почти нет. Этот проход remap stem → packed `.ximg` заново не считал.

## 6. References / GUID

GUID внутри `.tga` нет. Файл — pixel container, не property-object.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| image type / depth / width / height | B | 33/33 |
| uncompressed payload size | B | 32/33; `Iris-b` extra |
| TGA 2.0 footer offsets 0/0 | B | 27 файлов |
| descriptor alpha / origin bits | B bytes / C meaning | 33/33 |
| colormap spec `18` при type 0 | B bytes / C meaning | 2 файла |
| pixel decode | U | Formats reader нет |
| `Iris-b` extra 63207 | R | границы известны, смысл нет |
| runtime `.tga` → `.dds`/`.ximg` | U | |

## 8. Текущий reader

Отдельного TGA parser в `GenomeWorldEditor.Vortice.Formats` нет.

`XimgParser.Parse` на 33 loose `.tga`: ok 0, throw 33, все `unsupported ximg format`.

`WorldFile.Open` на 33/33: `old/unsupported format (need GENOMFLE)`. Контроли: `blue.tga`, `Iris-b.tga`, `G3_Color_LUT_HDR.tga`, `Vegetaion_AlphaDisolve.tga`.

`WpfResourceResolver` для пути `.tga` возвращает `null` и не отдаёт байты в texture bind. `BrowserThumbnails` передаёт `.tga` в `BitmapImage`. Успех WPF decode на этих 33 файлах не измерялся.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 340992 байт, SHA-256 `46F7BD7B0C887BA83A1D0B24115CA55C63DC25D16A7C93E6C79F0848658DDB05`. Парсер не менялся.

## 9. Pak

`Materials.pak` 1087318 байт, SHA `196CCC8E27B541791802A9A6DF11E1CA23D3C8096B1113AF0EB6A07D5894C988`. Entries 46. `.tga` 29, все `Images/_Intern/...`, hash совпал с loose 29/29.

`_compiledImage.pak` 611808737 байт, SHA `73EC30209F6DDA901986257F0BCB8BEC61259CB0E4C05B2A0460BCC9D2DB4D8A`. Entries 1902. `.tga` 4, все `_special/...`, hash совпал с loose 4/4.

Остальные просмотренные тома содержат 0 `.tga`: `gui.pak`, `Infos.pak`, `Library.pak`, `Lightmaps.pak`, `Music.pak`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speedtrees.pak`, `Strings.pak`, `Templates.pak`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledPhysic.pak`, `Music.p00`, `Speech_English.p00`, `_compiledMesh.p00`, `Infos.cpt`, `Templates.cpt`, `Projects_compiled.pak33`, `.p00_33`, `.cp33`.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.tga` | 33 |
| type 2 / cmap 0 / ID 0 / origin 0,0 | 33/33 |
| GENOMFLE / `DDS ` / `G3IMG` | 0 |
| payload size match без extra | 32/33 |
| TGA 2.0 footer | 27 |
| `XimgParser.Parse` Success | 0 |
| `WorldFile.Open` Success | 0 |
| `Materials.pak` TGA hash vs loose | 29/29 |
| `_compiledImage.pak` TGA hash vs loose | 4/4 |
| Materials stem с `_compiledImage\_Intern` DDS | 28/29 |

## 11. Opaque / unknown

- Pixel bytes после header не декодировались.
- Channel order BGR/BGRA сверх стандартного type 2.
- Смысл colormap depth `24` при colormap type `0` на двух файлах.
- `Iris-b.tga` extra 63207 байт и terminator `C6` первого footer-like блока.
- Почему 6 файлов не имеют TGA 2.0 footer.
- Runtime-выбор loose `.tga` против sibling `.dds` / packed `.ximg`.
- Почему мировые `.xshmat` / `.spt` пути остаются `.tga`, а loose TGA корпус почти пуст.

## 12. Tests and round-trip

В решении появился `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но TGA cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, header/size/footer census, sibling DDS stem, hash `Materials.pak` / `_compiledImage.pak`, `XimgParser.Parse`, `WorldFile.Open`. Writer нет. Round-trip не измерялся. Pixel decode и WPF `BitmapImage` не гонялись.

## 13. Open questions

- Должен ли Formats получить отдельный TGA reader, или preview остаётся на WPF `BitmapImage`.
- Что лежит в extra `Iris-b.tga` после первого footer-like блока.
- Как editor/runtime резолвит `.tga` путь материала в `.dds` / `.ximg`.
- Нужны ли Color LUT `.tga` в compiled image pipeline отдельно от DDS.

## 14. История

- 2026-12-23: измерен loose корпус `.tga`, pak TGA и отсутствие Formats reader; паспорт первого прохода. Парсер не менялся.
