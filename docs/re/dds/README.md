# DDS — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.dds`. Packed `.ximg` заново не разбирался. Статус A не ставится: нет test project.  
**Reader эталона:** `XimgParser.Parse` принимает raw `DDS ` и возвращает исходные байты. Отдельного DDS decoder в решении нет.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: packed сосед [../ximg/README.md](../ximg/README.md), loose TGA [../tga/README.md](../tga/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md).

## 1. Scope и варианты

`.dds` — Microsoft DirectDraw Surface. Файл не имеет `GENOMFLE`. Это loose форма текстур редактора; retail мир в основном хранит те же stem как packed `.ximg`.

Локальный поиск 2026-12-23:

| Корень | `.dds` |
|---|---:|
| `D:\Data\Data` | 1984 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |

Все 1984 файла лежат под `D:\Data\Data`:

| Папка | Count |
|---|---:|
| `_compiledImage` | 1903 |
| `gui` | 77 |
| `IndependentLoadingScreenTex` | 3 |
| `Materials` | 1 |

`_compiledImage`: level 1063, animation 484, effects 99, items 80, speedtree 53, `_special` 50, `_Intern` 28, testlevel 21, sky 13, корень 6, editsupporter 4, masterhuman 2.

На корпусе один контейнер: magic `DDS `, header `dwSize=124`, pixel format `dwSize=32`, payload с offset 128. DX10 header нет. Коротких файлов нет.

| Вариант | Count | Notes |
|---|---:|---|
| DXT1 | 1129 | fourCC, pfFlags `4` |
| DXT3 | 429 | fourCC, pfFlags `4` |
| DXT5 | 422 | fourCC, pfFlags `4` |
| RGB32 | 4 | bits `32`, pfFlags `65`, маски `00FF0000` / `0000FF00` / `000000FF` / `FF000000` |
| cubemap DXT1 | 2 | `caps2=65024`, входят в DXT1 |

Размеры: min 152, median 349680, max 5592560. Уникальных SHA-256: 1945, групп дублей: 37.

Даты: 2024-09-07 ×1896, 2010-05-25 ×74, 2024-09-25 ×3, плюс одиночные 2006 и 2024 правки. `_compiledImage` почти весь 2024-09-07; исключения — 2 cubemap 2006, 2 Urban 2024-06-07, Bed_04_normal 2024-09-16, два sky 2024-09-13.

## 2. Источники знаний

- `XimgParser.Parse`: если первые 4 байта `DDS `, возвращает исходный буфер
- packed сосед [../ximg/README.md](../ximg/README.md): 1897 stem совпали с loose `.dds`
- retail `Engine.dll`: `.dds` ×6, `eCResourceImage` ×135, `DXT1`/`DXT3`/`DXT5`; строки `DDS ` нет
- editor `Engine.dll`: `.dds` ASCII ×7 и UTF-16 ×3, `DDS ` ×8, `eCResourceImage` ×134, `DXT1`/`DXT3`/`DXT5`
- retail/editor `Game.dll`: `_compiledImage` ×1; `.dds` нет
- retail/editor `Importer.dll`: `.dds` ×1, `eCResourceImage` ×1
- `Genome.exe`: `.dds` ASCII ×2 и UTF-16 ×3
- `Genome.pdb`: `eCResourceImage` ×40, `DXT1`/`DXT3`/`DXT5`
- retail/editor `SharedBase.dll`: этих строк нет
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена полей ниже — измеренные offset стандартного DDS header; семантика mip/fourCC сверена размером payload.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `_compiledImage/DotTex.dds` | 174904 | `5038D29C709E3E08E96CE37EB479B64961BD3F67BFA879E75CF7290814C0B1A4` | 512×512 DXT1, 10 mip |
| `_compiledImage/animation/G3_Animationen_Human_Babe_Cloth_Diffuse_S1.dds` | 43832 | `0C1BF5BFB743E36EB6F3D87B9E6ED55557009D2B77A03BB3CF85291D212AFF81` | 256×256 DXT1, 9 mip |
| `_compiledImage/_Intern/blue.dds` | 152 | `CAE7A3A83F0F3AC8BA50563F44A32DD40C9F16689ACE0EBC2B9659420F2B2E24` | min size, 4×4 DXT1, 3 mip |
| `_compiledImage/_special/G3_Nature_Plant_Herbs_Composit_01_Diffuse_S1.dds` | 5592560 | `91390C0B5F9B819E5E31825F866A13F626B210399D6E14F260E9D65D2D56A740` | max size |
| `_compiledImage/level/G3_Objects_Interact_Bed_04_normal.dds` | 1398256 | `179E4F2088E2EB00E657456B7323D6D4685D79F0D785611A806054F5D687D92D` | 1024×1024 DXT5, 11 mip |
| `_compiledImage/level/G3_Object_Interact_Bed_05_normal.dds` | 1398256 | `E22C6B0881D1F258FE3F3E28FC3A10995E90950807693B649C23F71D7CCC97AE` | 1024×1024 DXT3, 11 mip |
| `_compiledImage/level/G3_Misc_Cubemap_01.dds` | 65744 | `18591937CC212D880089F43E224FBA65D43F97F967077D9FA6246CE87ACE8B55` | cubemap 128×128 DXT1, 8 mip |
| `_compiledImage/level/G3_Misc_Cubemap_02.dds` | 65744 | `9935047EB5383801504FDA83B71243809E13638BAFB3C1FB90AB1E049DAB60AE` | cubemap 128×128 DXT1, 8 mip |
| `_compiledImage/_Intern/Vegetaion_AlphaDisolve.dds` | 262272 | `5848CA0D15A926A47909F3459527421F8671B90FEF6397E70A03D7A7D2081786` | RGB32 256×256, payload совпал с Materials |
| `Materials/Images/_Intern/Vegetaion_AlphaDisolve.dds` | 262272 | `3119EF68D1F37E832354CD7282B5C3B14454A54A8E3E6D42B5998344F6C159DD` | RGB32, другой header, тот же payload |
| `_compiledImage/_special/G3_Masked_Urban.dds` | 524416 | `0FA71663C591DAD76BC4AD9B645ABF45EE9CF9413B2667B51E9089A61F515D3E` | pak `.dds`, 1024×1024 DXT1, mips `0` |
| `_compiledImage/_special/G3_Blue_Urban.dds` | 262272 | `2182E0474E23BFF0CC421DFBB0D2EA79E9361850C68D56B1B0D7EA41321DE42F` | RGB32 256×256, mips `0` |
| `gui/icons/compiled/g3_hud_backgrounds_00.dds` | 1048704 | `4013E6E04F3EBCE4A84E32765BE87C4350C749B2756E49845DEE2DBECC23367D` | GUI 1024×1024 DXT3, mips `0` |
| `IndependentLoadingScreenTex/loading.dds` | 1637504 | `8D02DB794A1D7A3ABE95DA37E005BC5666C1DFDFE17D70F890DFDBC99DC6E13E` | RGB32 656×624 |
| `GAME/Data/_compiledImage.pak::_special/G3_Masked_Urban.dds` | 524416 | `0FA71663C591DAD76BC4AD9B645ABF45EE9CF9413B2667B51E9089A61F515D3E` | hash совпал с loose |
| `GAME/Data/Materials.pak::Images/_Intern/Vegetaion_AlphaDisolve.dds` | 262272 | `3119EF68D1F37E832354CD7282B5C3B14454A54A8E3E6D42B5998344F6C159DD` | hash совпал с Materials loose |
| `GAME/Data/gui.pak` | 79504282 | `183D27234F9910A96F0078F9FCFFBD453C8D05E2C91ED405BFCF590D0167005E` | 77 `.dds`, 74 совпали с loose |

## 4. Структура блоков

Все многобайтные поля little-endian. Payload начинается на offset 128.

### 4.1 Header

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 4 | bytes | `DDS ` | B на 1984/1984 |
| 4 | 4 | U32 | `dwSize` `124` | B на 1984/1984 |
| 8 | 4 | U32 | `dwFlags` | B, 4 значения |
| 12 | 4 | U32 | height | B |
| 16 | 4 | U32 | width | B |
| 20 | 4 | U32 | pitch / linear size | B на измеренных контролях |
| 24 | 4 | U32 | depth | B, `0` ×86 / `1` ×1898 |
| 28 | 4 | U32 | mip count | B; `0` трактуется как 1 mip |
| 32 | 44 | bytes | reserved1 | B zeros на 1978; tool tag на 6 |
| 76 | 32 | struct | pixel format | B |
| 108 | 4 | U32 | caps | B, 3 значения |
| 112 | 4 | U32 | caps2 | B, `0` ×1982 / `65024` ×2 |
| 116 | 12 | bytes | caps3 / caps4 / reserved2 | B zeros на 1984/1984 |
| 128 | rest | bytes | pixel payload | B size match 1984/1984 |

`dwFlags`: `659463` ×1867, `528391` ×40, `4103` ×75, `4111` ×2.  
`caps`: `4198408` ×1867, `4096` ×116, `4098` ×1.  
Width/height: 42 уникальных пары, min 4×4, max 2048×2048. Частые: 1024×1024 ×702, 512×512 ×664, 256×256 ×201.

Контроль DotTex: flags `659463`, 512×512, linear `131072`, mips `10`, fourCC `DXT1`, caps `4198408`.

### 4.2 Pixel format

| Offset | Size | Поле | Корпус |
|---|---:|---|---|
| 76 | 4 | pf size `32` | 1984/1984 |
| 80 | 4 | pfFlags `4` или `65` | `4` ×1980, `65` ×4 |
| 84 | 4 | fourCC | `DXT1`/`DXT3`/`DXT5` или нули |
| 88 | 4 | bit count | `0` ×1980, `32` ×4 |
| 92 | 16 | RGBA masks | нули на DXT; RGB masks на 4 uncompressed |

RGB32 файлы: `_compiledImage/_Intern/Vegetaion_AlphaDisolve.dds`, `_compiledImage/_special/G3_Blue_Urban.dds`, `IndependentLoadingScreenTex/loading.dds`, `Materials/Images/_Intern/Vegetaion_AlphaDisolve.dds`.

Две копии Vegetaion имеют одинаковый payload SHA `5B7A43D51E22CE5543F40FD0F05904956C2CDE9E2876527954D791057142D992` и разный header: compiled flags `4111` pitch `1024` mips `1` caps `4096` depth `1`; Materials flags `4103` pitch `0` mips `0` caps `4098` depth `0`.

### 4.3 Payload

Размер 2D цепи: сумма `((max(1,w)+3)/4)*((max(1,h)+3)/4)*block` по mip, `block=8` для DXT1 и `16` для DXT3/DXT5. Для RGB32 mip size = `w*h*4`. Если mip count `0`, цепь считается как 1 mip. На 1984/1984 `fileSize-128` совпал с этой формулой. Лишних байт после цепи нет.

Mip0 лежит сразу после header. Контроль `blue.dds` payload начинается `6F 31 90 29 AA AA BA AA`, как mip0 в паспорте `.ximg`.

Cubemap: payload `65616` = 6 × цепь 128×128 DXT1 8 mip. `caps2=65024`. Порядок граней этим проходом не сверялся с packed `.ximg`.

`reserved1` ненулевой на 6 файлах: GUI `g3_hud_backgrounds_17`, `g3_hud_icons_00`, `theme_g3_00` и `loading.dds` содержат `GIMP-DDS`; `background.dds` и `steel.dds` содержат `IMAGEMAGICK`.

## 5. String tables и remapping

Отдельной string table нет. Имя текстуры — имя файла. `.xshmat` и `.spt` ссылаются на stem; этот проход world/material references заново не считал. Ранее: `.xshmat` stem резолвится в `_compiledImage` `.dds` на 2078 путях; bark/composite `.spt` stem резолвится на 98/98.

## 6. References / GUID

GUID внутри `.dds` нет. Файл — pixel container, не property-object.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| magic / dwSize / pf size | B | 1984/1984 |
| width / height / fourCC / mip count | B | payload size match |
| DXT1 / DXT3 / DXT5 | B | 1980 файлов |
| RGB32 masks | B bytes / C channel order | 4 файла |
| cubemap caps2 / 6 цепей | B size | порядок граней U |
| mip `0` = one level | B size | 77 файлов |
| reserved1 tool tag | B bytes / C meaning | 6 файлов |
| pixel decode | U в этом reader | `XimgParser` байты не распаковывает |
| DX10 header | B absence | 0/1984 |

## 8. Текущий reader

`XimgParser.Parse` на 1984 loose `.dds`: ok 1984, throw 0, payload совпал с исходными байтами 1984. Reader проверяет только magic `DDS ` и не валидирует header/payload.

`WorldFile.Open`:

- DotTex.dds: `old/unsupported format (need GENOMFLE)`
- Babe cloth DDS: то же
- blue.dds: то же

`WorldFile.Open` читает `.lrentdat` / `.node`, не DDS.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок. Парсер не менялся.

## 9. Pak

`_compiledImage.pak` 611808737 байт, SHA `73EC30209F6DDA901986257F0BCB8BEC61259CB0E4C05B2A0460BCC9D2DB4D8A`. Entries 1902. `.dds` один: `_special/G3_Masked_Urban.dds`, compression `0`, hash совпал с loose.

`Materials.pak` 1087318 байт, SHA `196CCC8E27B541791802A9A6DF11E1CA23D3C8096B1113AF0EB6A07D5894C988`. Entries 46. `.dds` один: `Images/_Intern/Vegetaion_AlphaDisolve.dds`, compression `0`, hash совпал с `D:\Data\Data\Materials\...`, не с `_compiledImage` копией.

`gui.pak` 79504282 байт, SHA `183D27234F9910A96F0078F9FCFFBD453C8D05E2C91ED405BFCF590D0167005E`, LastWriteTime 15.12.2026 16:22:45. Entries 79: 77 `.dds` stored и 2 zlib (`resources/g3.gui.res`, `themes/g3/compiled/theme_g3.thm`). `gui.p00` / `.cpt` нет. Hash `.dds` против loose: match 74, diff 3, miss 0.

Три отличия — loose правки 2024 с `GIMP-DDS`:

| Файл | pak size / hash | loose size / hash |
|---|---|---|
| `icons/compiled/g3_hud_backgrounds_17.dds` | 1048704 `A6769E8CA272AFAB793D7A59CA66FD298872C81B1EB5B7B520AF31993C9F53F8` | 1048704 `B6874E74224409B03FA6561D650E487F913E23451920AE0F8414B5D252D9C327` |
| `icons/compiled/g3_hud_icons_00.dds` | 262272 `AB23A644CAA178F5AA6174E36B7BE6114882D2D70CA203FF38CAFC64103A2719` | 2097280 `2617B6B230604DA9B20EA8621D0CB4520FB20968A1A7E3B9FC13B382D81D30B9` |
| `themes/g3/compiled/theme_g3_00.dds` | 4194432 `91496D46AEC2447A0057B538E32840D10255922E37D34B0A392C163FAFF260BF` | 4194432 `8DBC44FB3F3915409B945A14FB3F6A44D885EA084780A343FDA7BB4D70B184DE` |

Pak варианты этих трёх: DXT3, mips `0`, flags `4103`. Loose: backgrounds_17 и theme стали DXT5 mips `1`; icons стал 1024×2048 DXT3 mips `1`.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.dds` | 1984 |
| magic `DDS ` + dwSize 124 + pf 32 | 1984/1984 |
| DX10 | 0 |
| payload size match | 1984/1984 |
| `XimgParser.Parse` ok / payload same | 1984/1984 |
| cubemap | 2 |
| RGB32 | 4 |
| `_compiledImage.pak` DDS hash vs loose | 1/1 |
| `Materials.pak` DDS hash vs Materials loose | 1/1 |
| `gui.pak` DDS hash vs loose | 74/77 |
| `WorldFile.Open` Success | 0 |

## 11. Opaque / unknown

- Pixel bytes после header не декодировались.
- Channel order RGB32 сверх записанных masks.
- Порядок граней cubemap.
- Почему два packed normal map в `.ximg` хранят DXT1, а loose DDS — DXT5/DXT3.
- Runtime-выбор packed `.ximg` против loose `.dds`.
- Смысл caps `4098` на одном Materials файле сверх измеренного header.

## 12. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, header/size census, `XimgParser.Parse`, hash `_compiledImage.pak` / `Materials.pak` / `gui.pak`, `WorldFile.Open`. Writer нет. Round-trip не измерялся. Pixel decode не гонялся.

## 13. Open questions

- Какой decoder GWE/игра использует после того, как `XimgParser` вернул raw DDS.
- Совпадает ли порядок cubemap faces loose DDS с packed `.ximg`.
- Должен ли preview принимать GUI/loading DDS вне `_compiledImage`.

## 14. История

- 2026-12-23: измерен loose корпус `.dds`, pak DDS и текущий `XimgParser.Parse`; паспорт первого прохода. Парсер не менялся.
