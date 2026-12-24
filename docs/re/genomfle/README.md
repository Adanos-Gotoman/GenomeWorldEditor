# GENOMFLE — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. Контейнерный каркас на локальном корпусе имеет статус B. Статус A не ставится: в решении нет test project.  
**Правило:** известный контейнер заново не разбирался. Ниже сведены DEC-00R, текущие readers и измерения 2026-12-23.

## 1. Scope и варианты

GENOMFLE — общая бинарная обёртка Genome. На локальном дереве `D:\Data\Data` она встречается у мировых, шаблонных и части ресурсных файлов.

Варианты payload после 14-байтного заголовка, уже наблюдавшиеся на корпусе:

| Признак на offset 14 | Примеры расширений |
|---|---|
| `GENOMEDL` | `.lrentdat` |
| `GENOMETP` | `.tple` |
| U16 `0x53` | `.node` |
| U16 `0x1B` | `.secdat` |
| property-object `01 00 ...` | `.prj`, `.wrl`, `.lrgeodat`, `.lrgeo`, `.sec`, `.lrent`, `.lrtpl`, `.lrtpldat`, `.xlmp`, часть `.xcmsh` / `.xnvmsh` / `.xshmat` |
| U16 `1` + U32 count | `compiledinfos_*.bin` |
| U16 `32` + `G3IMG` на offset 38 | packed `.ximg` |
| `GE3-NAV-MAP` | `.xnav` |
| U16 `1` + U8 `1` + U32 language count | `stringtable.bin` |
| U16 `54` | `.xact` |
| U16 `5` | `.xmot` |
| U16 `1` + U32 count + 8-byte records, пустая таблица | `.xlip` |
| U16 `2` + counted property-object lists | `.ams`, `.mul` |
| U16 `2` + U16 `595` effect records | `.efm` |
| U32 `13` + 13 group indices | `.igl` |
| `GEWS` + 8 `eCWeatherStates` | `.g3ws` |
| U16 `1` + theme payload, table 165 | `.thm` |
| U16 `0` + inner U16 indices, table of report text | runtime world txt `G3_World_01_*.txt` |

Отдельные файлы без `GENOMFLE` в этот паспорт не входят: `Data.wks`, `G3_StartUp.wrl`, `*_SpG.node`, часть `.sec`, часть `.lrent`, часть `.xcmsh` / `.xlmsh` / `.xnvmsh` / `.xshmat`, `.spt`, `.dds`, `.tga`, `.ogg`, `.fsb`, `.fx`, `.fxge`, `.fxc`, `.info`, `.quest`, `g3.emf`, `g3.gui.res`.

## 2. Источники знаний

- `docs/re/DEC-00R.md` §3.1
- `GenomeReader`, `WorldFile.Genome` / `ReadStringTable`, `NodeFile`, `SecDat`, `TemplateFileReader`, `SectorDoor`
- ASCII-наличие `GENOMFLE` в розничных `Engine.dll` и `Game.dll` (`docs/re/DEC-00R.md`)
- Локальный корпус: `D:\Data\Data`, только чтение

Независимые деревья g3dit / genome-re на машине по-прежнему не найдены.

## 3. Локальные образцы

Полный стартовый manifest: [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

| Relative path | Size | SHA-256 | Вариант |
|---|---:|---|---|
| `Projects_compiled/Projects.prj` | 269 | `D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D` | wrap=1 tableOff=84 count=10 |
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.lrentdat` | 15476 | `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557` | `GENOMEDL` tableOff=7000 count=414 |
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.lrent` | 217 | `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8` | property-object tableOff=78 count=7 |
| `Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.node` | 22097 | `E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C` | version `0x53` tableOff=20605 count=70 |
| `Templates/Editor/Editor/Editor_Editor_Lineal_01.tple` | 3316 | `6D27FB92353F4E91FB0037B1C44FC811E5C72EF7040EC753DD0BAF8B2FE4D7C7` | `GENOMETP` tableOff=1990 count=57 |
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.secdat` | 53 | `B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A` | inner `0x1B` tableOff=26 |
| `Templates/SFX/SFX_Foley_Animation/SFX_Environment/sfx_env_water_waterfall_03.tple` | 1249 | `3D8042D21DD77BF56DF9455F1362C9229A9B4D3D961254E3208C4D85A0B152BB` | таблица не доходит до EOF |
| `Projects_compiled/G3_World_01/Myrtana/Vangard_City/G3_Myrtana_01_Vangard_Levelmesh_01/{4480D80B-1874-43A3-A14D-9E1EFF4D7916}.lrgeodat` | 107 | `F8A8B86BCA016701B3B1E674C1175B16640F7DCD26BFC396D6E3ADA40A4F463B` | `tableOff=0` |
| `Projects_compiled/compiledinfos_G3_World_01.bin` | 4432595 | `B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310` | prefix count=4591 tableOff=3962915 |
| `Projects_compiled/compiledinfos_G3_StartUp.bin` | 29 | `DAEDE07204AD8E34EF792F3502AD7DC63390E4B404CB46A26D19D8EAAAE5DEB9` | prefix count=0 tableOff=20 |
| `GAME/Data/_compiledImage.pak::animation/G3_Animationen_Human_Babe_Cloth_Diffuse_S1.ximg` | 43800 | `A23726721204C3217F6C42ED2A627D00497EBB414218B5C4CBA0D7832AFABE08` | U16 32 G3IMG@38 tableOff=43791 |
| `Projects_compiled/G3_World_01/NavigationMap.xnav` | 17955112 | `F5A45F461AEE5391DD92D7BFDB535EA9A748831CD0ED3B746AB3AD23BFD5BF6C` | GE3-NAV-MAP tableOff=17955057 count=3 |
| `Projects_compiled/stringtable.bin` | 17513408 | `28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB` | langs=10 tableOff=16871388 count=22266 |
| `Lightmaps/G3_Nordmar_Innos_Monastery_Chappel_01_{21ee9af3-3b43-4a23-a477-ef73e3a82c7b}.xlmp` | 202623 | `AD62CB1A7BDC58B4FF7EA83A171BA62F6A18CE7B6396C5863631C8803963BA66` | eCResourceLightmap_PS tableOff=202471 |

## 4. Структура контейнера

Все многобайтные поля little-endian. Выравнивание полей — плотное, без padding.

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 8 | bytes | magic `GENOMFLE` (`47 45 4E 4F 4D 46 4C 45`) | B |
| 8 | 2 | U16 | wrapper version | B: на корпусе всегда `1` |
| 10 | 4 | I32 | абсолютный offset таблицы `DEADBEEF` | B |
| 14 | … | payload | зависит от формата | см. паспорта форматов |
| tableOff | 4 | U32 | `DEADBEEF` (`EF BE AD DE`) | B |
| tableOff+4 | 1 | U8 | flag таблицы | B: на корпусе всегда `1` |
| tableOff+5 | 4 | I32 | число строк | B |
| далее | … | U16 len + Latin1 bytes | записи строк | B |

На контрольных образцах таблица занимает файл до EOF.

`WorldFile.ReadStringTable` принимает offset как позицию `DEADBEEF`. `SecDat`, `TemplateFileReader` и `LrentdatExtractor` читают тот же offset и начинают разбор строк с `offset+4`. Это одна раскладка, разные точки входа reader.

## 5. String tables и remapping

Рабочий режим мировых `.node` / `.lrentdat`: строки в payload хранятся как U16-индекс во внешнюю таблицу.

`TemplateFileReader` дополнительно читает индексную TPLE-таблицу и отображает её на внешнюю GENOMFLE-таблицу. Это уже описано в DEC-00R и здесь не пересматривалось.

`tableOff=0` на текущем корпусе означает отсутствие `DEADBEEF`. `WorldFile` в этом случае получает пустую таблицу и продолжает читать U16-индексы.

## 6. References / GUID

Контейнер сам GUID не хранит. GUID появляются в payload `.node` / `.lrentdat` / `.tple`.

## 7. Инварианты корпуса 2026-12-23

Скан выбранных расширений под `D:\Data\Data`: `.prj`, `.prjdat`, `.wrl`, `.wrldat`, `.secdat`, `.sec`, `.lrgeodat`, `.lrgeo`, `.node`, `.lrent`, `.lrentdat`, `.tple`, `.xcmsh`, `.xlmsh`, `.xnvmsh`, `.xact`, `.xmot`, `.bin`.

| Проверка | Результат |
|---|---|
| файлов просмотрено | 33754 |
| начинаются с `GENOMFLE` | 31368 |
| wrapper version = 1 | 31368 |
| `DEADBEEF` на `tableOff`, flag=1, таблица до EOF | 31351 |
| `tableOff=0` | 16 |
| таблица не разбирается до EOF | 1 |

16 файлов с `tableOff=0`: 8 `.lrentdat` из [../lrentdat/LRENTDAT_TABLELESS_GAP.md](../lrentdat/LRENTDAT_TABLELESS_GAP.md) и 8 GUID-`.lrgeodat` по 107 байт.

Единственный сбой разбора таблицы: `sfx_env_water_waterfall_03.tple`. На offset 853 стоит `DEADBEEF`, count=23, первая длина 39, после заявленных 39 байт walker теряет синхронизацию. Остальные 6129 `.tple` этого скана таблицу до EOF разобрали. Причина одного файла остаётся U; TPLE заново не разбирался.

## 8. Opaque / unknown

- Смысл wrapper version кроме наблюдаемого значения `1` не доказан.
- Flag таблицы кроме наблюдаемого `1` на этом корпусе не встречался.
- Payload после offset 14 принадлежит конкретным форматам.

## 9. Failure cases

- Файл короче 14 байт не содержит полного GENOMFLE-заголовка.
- `tableOff=0` не указывает на таблицу.
- `WorldFile.Open` отвергает отсутствие magic строкой `old/unsupported format (need GENOMFLE)`.
- Общий bounded GENOMFLE reader в решении отсутствует: каждый парсер читает обёртку сам.

## 10. Tests and round-trip

Регрессионного test project нет. Round-trip контейнера в этом проходе не измерялся. `WorldFile.Bytes`, `SecDat.Write` и генераторы плоскости пишут `GENOMFLE` + `DEADBEEF`; byte-identical статус не заявлен.

## 11. Open questions

- Почему 8 `.lrgeodat` и 8 `.lrentdat` имеют `tableOff=0`. Для `.lrgeodat`: [../lrgeodat/README.md](../lrgeodat/README.md).
- Почему первая длина таблицы `sfx_env_water_waterfall_03.tple` равна 39 при 31-байтном имени файла. Измерение: [../tple/README.md](../tple/README.md).
- Розничные GENOMFLE-файлы внутри pak: листинг открыт, контрольные образцы совпали с loose кроме `Projects.prj`. См. [../pak/README.md](../pak/README.md).

## 12. История

- 2026-12-23: первый паспорт по DEC-00R и локальному скану корпуса.
- 2026-12-23: wrapped `.sec` измерен как property-object `gCSector`, не как inner `0x1B`. См. [../sec/README.md](../sec/README.md).
- 2026-12-23: wrapped `.lrent` измерен как property-object `gCDynamicLayer`, tableOff=78. См. [../lrent/README.md](../lrent/README.md).
- 2026-12-23: `compiledinfos_*.bin` измерен как GENOMFLE со списком `gCInfo_PS` после prefix U16 `1` + U32 count. См. [../compiledinfos/README.md](../compiledinfos/README.md).
- 2026-12-23: packed `.ximg` измерен как GENOMFLE с U16 `32` и `G3IMG` на offset 38. См. [../ximg/README.md](../ximg/README.md).
- 2026-12-23: `.xnav` измерен как GENOMFLE с magic `GE3-NAV-MAP` на offset 14. См. [../xnav/README.md](../xnav/README.md).
- 2026-12-23: `stringtable.bin` измерен как GENOMFLE с U16 `1`, U8 `1` и U32 language count `10`. См. [../stringtable/README.md](../stringtable/README.md).
- 2026-12-23: `.xlmp` измерен как GENOMFLE property-object `eCResourceLightmap_PS`. См. [../xlmp/README.md](../xlmp/README.md).
- 2026-12-23: часть `.xcmsh` / `.xlmsh` измерена как GENOMFLE property-object; часть файлов начинается сразу с `01 00 01 01`. См. [../xcmsh/README.md](../xcmsh/README.md).
- 2026-12-23: часть `.xshmat` измерена как GENOMFLE property-object `eCResourceShaderMaterial_PS`; 472 файла начинаются сразу с `01 00 01 01 00 01 1B 00`. См. [../xshmat/README.md](../xshmat/README.md).
- 2026-12-23: `.spt` измерен без `GENOMFLE`: BeginFile `1000` и header `__IdvSpt_02_`. См. [../spt/README.md](../spt/README.md).
- 2026-12-23: `.dds` измерен без `GENOMFLE`: magic `DDS `, header 124, payload с offset 128. См. [../dds/README.md](../dds/README.md).
- 2026-12-23: `.fx` / `.fxge` / `.fxc` измерены без `GENOMFLE`: ASCII HLSL, magic `FXGE` и magic `DXBC`. См. [../fx/README.md](../fx/README.md).
- 2026-12-23: `.tga` измерен без `GENOMFLE`: Truevision header 18 байт, type 2, payload с offset 18. См. [../tga/README.md](../tga/README.md).
- 2026-12-23: `.ogg` измерен без `GENOMFLE`: magic `OggS`, Vorbis ident/comment/setup. См. [../ogg/README.md](../ogg/README.md).
- 2026-12-24: `.xlip` измерен как GENOMFLE: wrap `1`, U16 `1`, U32 count, 8-byte lipsync records, пустая таблица строк. См. [../xlip/README.md](../xlip/README.md).
- 2026-12-24: `.fsb` измерен без `GENOMFLE`: magic `FSB5`, version 1, один sample, пустая name table. См. [../fsb/README.md](../fsb/README.md).
- 2026-12-24: Library измерен: пять GENOMFLE файлов и `g3.emf` без обёртки. См. [../library/README.md](../library/README.md).
- 2026-12-24: GUI измерен: `theme_g3.thm` GENOMFLE U16 `1`, `g3.gui.res` без обёртки. См. [../gui/README.md](../gui/README.md).
- 2026-12-24: runtime world txt измерены как GENOMFLE wrap `1`, offset 14 = U16 `0`, текст отчёта в таблице строк. См. [../worldtxt/README.md](../worldtxt/README.md).
