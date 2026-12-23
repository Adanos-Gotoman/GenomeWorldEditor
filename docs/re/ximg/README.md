# XIMG — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода packed `.ximg`. Корпус — 1897 файлов внутри `_compiledImage.pak`. Статус A не ставится: нет test project.  
**Reader эталона:** `XimgParser.Parse`. На текущем packed корпусе reader отвергает все 1897 файлов.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Loose `.dds` использован как соседний читаемый корпус.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), loose сосед [../dds/README.md](../dds/README.md), loose TGA [../tga/README.md](../tga/README.md).

## 1. Scope и варианты

`.ximg` — compiled texture. Retail корпус лежит в `D:\Gothic 3\Data\_compiledImage.pak`. Loose editor tree хранит те же stem как `.dds` / `.tga` под `D:\Data\Data\_compiledImage`.

Локальный поиск 2026-12-23:

| Корень | `.ximg` | `._ximg` | `.dds` | `.tga` |
|---|---:|---:|---:|---:|
| `D:\Data\Data` | 0 | 0 | 1984 | 33 |
| `D:\Gothic 3` loose | 0 | 0 | 0 | 0 |
| `D:\GWE` | 0 | 0 | 0 | 0 |
| `D:\Gothic 3\Data\_compiledImage.pak` | 1897 | 0 | 1 | 4 |

`D:\Gothic 3\Data\_compiledImage` существует; внутри пустой `_Intern`. `_compiledImage.p00` и `_compiledImage.cpt` нет. Loose `_compiledImage.pak` под `D:\Data\Data` нет.

`_compiledImage.pak`: 1902 записи, 611808737 байт. Кроме 1897 `.ximg` там `_special/G3_Masked_Urban.dds` и четыре `.tga`: `G3_Color_LUT_HDR.tga`, `G3_Color_LUT_LDR.tga`, `G3_Color_LUT_Template.tga`, `G3_Noisy_Urban.tga`.

Все 1897 packed `.ximg` начинаются с `GENOMFLE`, wrapper `1`, U16 на offset 14 = `32`, `G3IMG` на offset 38, пустая таблица строк до EOF. `XimgParser.Parse` на всех 1897: `unsupported ximg format`.

| Вариант | Count | Size / payload |
|---|---:|---|
| 2D DXT1/DXT3/DXT5 | 1894 | payload = одна mip-цепь |
| cubemap DXT1 | 2 | payload = 6 × одна цепь 128×128, 8 mip |
| uncompressed I32 `21` | 1 | `_Intern/Vegetaion_AlphaDisolve.ximg`, 256×256×4 |

Размеры packed `.ximg`: min 120, max 5592528, median 349648.

Папки pak: level 1063, animation 484, effects 99, items 80, speedtree 53, `_special` 44, `_Intern` 28, testlevel 21, sky 13, корень 6, editsupporter 4, masterhuman 2.

Stem packed `.ximg` совпал с loose `.dds` на всех 1897. Loose `.dds` без packed `.ximg`: 6 файлов `_special`.

## 2. Источники знаний

- ASCII `.ximg`, `eCResourceImage_PS`, `eCResourceImage_PS::DoLoad` в retail `Engine.dll`
- editor `Engine.dll`: `eCResourceImage_PS`, строки `.ximg` нет
- retail/editor `Game.dll`: `_compiledImage`, строки `.ximg` нет
- `Genome.exe`: UTF-16 `.ximg`, ASCII `.ximg` нет
- `Genome.pdb`: `eCResourceImage_PS`, строки `.ximg` нет
- `G3IMG` ASCII/UTF-16 в проверенных Engine/Game/Genome/SharedBase не найден
- `XimgParser` принимает raw `DDS `, `G3IMG` на offset 22, либо legacy blob по I32 на 16/20
- `WpfResourceResolver` ищет `._ximg`, `.ximg`, `.dds` и вызывает `XimgParser.Parse` для `.ximg` / `._ximg`
- локальное измерение packed корпуса 2026-12-23
- соседний loose `.dds` корпус `D:\Data\Data\_compiledImage`

Наличие ASCII в DLL — наличие строк, не разбор кода. Комментарий resolver, что compiled textures обычно `._ximg`, с retail pak не совпадает: pak хранит `.ximg`.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `GAME/Data/_compiledImage.pak::animation/G3_Animationen_Human_Babe_Cloth_Diffuse_S1.ximg` | 43800 | `A23726721204C3217F6C42ED2A627D00497EBB414218B5C4CBA0D7832AFABE08` | контроль 256×256 DXT1, 9 mip |
| `_compiledImage/animation/G3_Animationen_Human_Babe_Cloth_Diffuse_S1.dds` | 43832 | `0C1BF5BFB743E36EB6F3D87B9E6ED55557009D2B77A03BB3CF85291D212AFF81` | loose сосед контроля |
| `GAME/Data/_compiledImage.pak::_Intern/blue.ximg` | 120 | `0F92C68F2F6F4F7C91642F866928E3D932F41626600300387605672C8155DC83` | min size, 4×4 DXT1, 3 mip |
| `_compiledImage/_Intern/blue.dds` | 152 | `CAE7A3A83F0F3AC8BA50563F44A32DD40C9F16689ACE0EBC2B9659420F2B2E24` | loose сосед tiny |
| `GAME/Data/_compiledImage.pak::animation/G3_Human_Gorn__Hair_Diffuse_01.ximg` | 5592528 | `4BEB23118248485D478FFD5FEBA6D5A4ACCD04D89B145AEB0C9E3C6612FDAC10` | max size, 2048×2048 DXT3, 12 mip |
| `GAME/Data/_compiledImage.pak::_Intern/Vegetaion_AlphaDisolve.ximg` | 262240 | `A81B11540E1C112F825ACD9D073220C164A6921746E2953DCDC535CAA2279289` | uncompressed I32 `21` |
| `GAME/Data/_compiledImage.pak::_special/G3_World_Lowpoly_Myrtana_01_Diffuse__01.ximg` | 524384 | `38190C09532D3F7B3EDBD94433B352AA3354F823FD89D45D5B7B5C5A03988DC1` | 1024×1024 DXT1, 1 mip |
| `GAME/Data/_compiledImage.pak::level/G3_Misc_Cubemap_01.ximg` | 65712 | `C973B2A0CFAD82A32AACD2B51F1C77C18121E98F6FD877FBFA6B9146A05CBB53` | cubemap, payload 6 цепей |
| `GAME/Data/_compiledImage.pak::level/G3_Misc_Cubemap_02.ximg` | 65712 | `2EF5E9BFE1013499FA624B3A8CD6EEAD24C2FB04EED3FFDC2A308C6112374501` | cubemap, payload 6 цепей |
| `GAME/Data/_compiledImage.pak::_special/G3_Masked_Urban.dds` | 524416 | `0FA71663C591DAD76BC4AD9B645ABF45EE9CF9413B2667B51E9089A61F515D3E` | единственный pak `.dds` |

Контроль `XimgParser.Parse`: `unsupported ximg format`. Тот же вызов на loose DDS контроля возвращает исходные DDS-байты, потому что файл начинается с `DDS `.

## 4. Структура контейнера

Все многобайтные поля little-endian.

Hex контроля, первые 96 байт:

`47-45-4E-4F-4D-46-4C-45-01-00-0F-AB-00-00-20-00-AA-AA-00-00-A0-16-B7-0A-00-55-12-8B-E6-BD-C6-01-2C-00-03-00-01-00-47-33-49-4D-47-02-00-2F-00-00-01-00-00-00-01-00-00-00-00-00-00-00-61-67-65-09-00-00-00-00-00-00-00-44-58-54-31-01-00-00-00-AA-AA-00-00-00-00-00-00-87-41-87-41-00-00-00-00-29`

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 8 | `GENOMFLE` | | измерение, 1897/1897 |
| 8 | 2 | wrapper version | `1` | измерение, 1897/1897 |
| 10 | 4 | tableOff | `43791` | измерение |
| 14 | 2 | U16 | `32` | измерение, 1897/1897 |
| 16 | 22 | prefix RAW | | R |
| 38 | 5 | `G3IMG` | | измерение, 1897/1897 |
| 43 | 2 | U16 | `2` | измерение, 1897/1897 |
| 45 | 2 | U16 | `0x2F` | R, на корпусе меняется |
| 47 | 4 | width I32 | `256` | измерение |
| 51 | 4 | height I32 | `256` | измерение |
| 55 | 8 | два I32 `0` | | измерение на контроле |
| 63 | 4 | mipCount I32 | `9` | измерение |
| 67 | 4 | I32 `0` | | измерение на контроле |
| 71 | 4 | fourCC или format I32 | `DXT1` | измерение |
| 75 | 12 | header tail RAW | | R |
| 87 | tableOff-87 | pixel payload | `43704` | измерение, 1897/1897 start |
| tableOff | 9 | пустая таблица | `EF BE AD DE 01 00 00 00 00` | измерение, 1897/1897 |

Таблица на всех 1897: flag `1`, count `0`, до EOF. `DDS ` внутри packed `.ximg` не найден.

На контроле width/height/mipCount/fourCC совпали с loose DDS: 256×256, 9 mip, DXT1.

FourCC census: DXT1 1125, DXT5 418, DXT3 353, format I32 `21` ×1.  
Mip census: 10×711, 11×592, 9×318, 8×109, 12×44, 1×34, 7×30, 5×23, 3×21, 6×12, 4×3.

## 5. Pixel payload

На всех 1897 файлах payload начинается на offset 87 и заканчивается на `tableOff`.

Для 2D DXT размер цепи считается как сумма `((w+3)/4)*((h+3)/4)*block` по mip, где `block=8` для DXT1 и `16` для DXT3/DXT5. На 1894 файлах `tableOff-87` равен этой цепи. На двух cubemap `tableOff-87` равен 6 × цепь 128×128 DXT1 8 mip = 65616. На uncompressed файле `tableOff-87` = 256×256×4 = 262144.

Порядок mip на 2D контроле — от меньшего к большему. Сверка с loose DDS контроля:

| Mip | packed offset | size | совпал с DDS |
|---|---:|---:|---|
| 8 | 87 | 8 | да |
| 7 | 95 | 8 | да |
| 6 | 103 | 8 | да |
| 5 | 111 | 32 | да |
| 4 | 143 | 128 | да |
| 3 | 271 | 512 | да |
| 2 | 783 | 2048 | да |
| 1 | 2831 | 8192 | да |
| 0 | 11023 | 32768 | да |

Tiny `_Intern/blue.ximg`: packed payload `6F 31 6F 31 ...` затем mip0 `6F 31 90 29 AA AA BA AA`. Loose DDS начинается с mip0. Это тот же smallest-first порядок.

Mip0 2D DXT, взятый как последние `CompressedSize(width,height)` байт перед таблицей, совпал с loose DDS mip0 на 1892 файлах. Несовпадения: 2 cubemap, 2 normal map, 1 uncompressed.

`XimgParser.DecodeG3ImgToDds` читает `G3IMG` на offset 22 буфера и копирует mip, начиная с largest на offset 87 этого буфера. Packed файл этому контракту не соответствует: `G3IMG` на 38, largest mip лежит в конце payload.

## 6. Сверка с loose DDS

На 1894 файлах width/height/mipCount/fourCC packed `.ximg` совпали с соседним loose `.dds`. Три расхождения заголовка:

| Packed | Packed fields | Loose DDS |
|---|---|---|
| `level/G3_Objects_Interact_Bed_04_normal.ximg` | 1024×1024 DXT1, 11 mip, 699160 | 1024×1024 DXT5, 1398256, SHA `179E4F2088E2EB00E657456B7323D6D4685D79F0D785611A806054F5D687D92D` |
| `level/G3_Object_Interact_Bed_05_normal.ximg` | 1024×1024 DXT1, 11 mip, 699160 | 1024×1024 DXT3, 1398256, SHA `E22C6B0881D1F258FE3F3E28FC3A10995E90950807693B649C23F71D7CCC97AE` |
| `_Intern/Vegetaion_AlphaDisolve.ximg` | format I32 `21`, fourCC пустой | uncompressed DDS, 262272, SHA `5848CA0D15A926A47909F3459527421F8671B90FEF6397E70A03D7A7D2081786` |

Uncompressed payload packed файла совпал с первыми 32 байтами DDS pixel data; размеры 262144 равны. Канальный порядок отдельно не разбирался.

Два cubemap: loose DDS `caps2=0xFE00`, pixel size 65616 совпал с packed payload. Обход 6 граней как последовательных smallest-first цепей с loose DDS не совпал. Порядок граней остаётся U.

Loose only stems: `_special/G3_Blue_Urban`, `_special/G3_Masked_Urban`, `_special/G3_World_Lowpoly__Static_Objects_Detail_Diffuse_01`, `_special/G3_World_Lowpoly_Myrtana_Detail_Diffuse_01`, `_special/G3_World_Lowpoly_Nordmar_Detail_Diffuse_01`, `_special/G3_World_Lowpoly_Varant_Detail_Diffuse_01`.

## 7. Инварианты корпуса 2026-12-23

| Проверка | Результат |
|---|---|
| packed `.ximg` | 1897 |
| `GENOMFLE` + wrap `1` | 1897 |
| U16 на offset 14 = `32` | 1897 |
| `G3IMG` на offset 38 | 1897 |
| U16 после `G3IMG` = `2` | 1897 |
| pixel start 87, payload до tableOff | 1897 |
| пустая таблица до EOF | 1897 |
| `XimgParser.Parse` Success | 0 |
| `XimgParser.Parse` Failure | 1897 |
| stem совпал с loose `.dds` | 1897 |
| 2D chain size | 1894 |
| cubemap 6 × chain | 2 |
| uncompressed `w*h*4` | 1 |

## 8. Failure cases

`XimgParser.Parse` на packed контроле: `unsupported ximg format`. Файл не начинается с `DDS `, `G3IMG` стоит на offset 38, не 22. Legacy поля I32 на 16/20 на контроле дают `AAAA0000` / `0AB716A0` и не указывают на внутренний DDS/`G3IMG` blob с `G3IMG` на относительном offset 22.

`WpfResourceResolver` при открытии packed `.ximg` вызывает тот же `XimgParser.Parse`.

Отдельного reader packed GENOMFLE `.ximg` в решении нет.

## 9. Opaque / unknown

- Смысл U16 `32` на offset 14.
- 22 байта prefix после этого U16.
- Смысл U16 на `G3IMG+7`.
- 12 байт после fourCC/format до offset 87.
- Порядок граней cubemap.
- Почему два packed normal map хранят DXT1, а loose DDS — DXT5/DXT3.
- Runtime-выбор `.ximg` против loose `.dds`.

## 10. Tests and round-trip

Отдельного test project нет. Локальный прогон: census 1897 packed файлов, hex контроль/tiny/large/cubemap/uncompressed, сверка mip контроля с loose DDS, stem compare. Writer `.ximg` нет. Round-trip не измерялся. `XimgParser` не менялся.

## 11. Open questions

- Какой контракт должен читать packed GENOMFLE `.ximg`: отдельный unwrap или расширение `XimgParser`.
- Нужен ли preview cubemap и uncompressed format `21`.
- Почему retail pak не содержит `._ximg`, хотя resolver ищет это расширение первым.

## 12. История

- 2026-12-23: pack check `_compiledImage.pak`; измерены 1897 GENOMFLE `.ximg`; паспорт первого прохода. `XimgParser` не менялся.
