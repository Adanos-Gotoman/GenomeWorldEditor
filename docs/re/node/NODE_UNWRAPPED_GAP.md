# NODE — 13 файлов без ведущего GENOMFLE



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Reader под проверкой:** `WorldFile.Open`, `NodeFile.Read`  

**Правило:** парсеры не менялись. Новый reader не создавался. RAW байты файлов не переписывались.



Связанные документы: [README.md](README.md), [../lrentdat/LRENTDAT_UNWRAPPED_GAP.md](../lrentdat/LRENTDAT_UNWRAPPED_GAP.md), [../hierarchy/README.md](../hierarchy/README.md), [NODE_1E_SECTORDATA_VERIFY.md](NODE_1E_SECTORDATA_VERIFY.md), [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md), [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md), [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md).



## 1. Корпус отказа



Прогон 2026-12-24 на `Formats.dll` 341504 байт, SHA-256 `3042714C12182294897E733E64D837B284C3DE6634FE63BCB2A8C867B9E455B4`.



Loose `D:\Data\Data\Projects_compiled`: 2421 `.node`. `WorldFile.Open`: 2408 Success, 13 Failure. Все 13 отказов: `old/unsupported format (need GENOMFLE)`.



`WorldFile.Open` сначала требует длину ≥ 22 и первые 8 байт `GENOMFLE`. Эти 13 файлов до проверки version `0x53` не доходят.



Общий `WorldFile` без изменения входного контракта эти файлы не читает: нет `GENOMFLE`, нет таблицы `DEADBEEF`, version не `0x53`.



## 2. Три семейства заголовка



На всех 13 файлах маркера `DEADBEEF` нет. Первая сущность во всех измеренных заголовках называется `Root`.



### 2.1 Version `0x1E` — 6 файлов



| Offset | Size | Поле | Контроль Faring dummy water | Status |

|---|---:|---|---|---|

| 0 | 2 | U16 version | `0x1E` | B |

| 2 | 4 | I32 entityCount | 3 | B |

| 6 | 2 | `00 00` | `00 00` | R |

| 8 | 2 | U16 spatial | `0x22` | B для значения; смысл C |

| 10 | 1 | U8 | 0 | R |

| 11 | 2 | U16 inner version | `0x38` | B для значения |

| 13 | 2 | `01 00` | `01 00` | R |

| 15 | 16 | GUID | `FAF11EFFD4861E4E81E38A1BCFCA3183` | B |

| 31 | 4 | хвост после GUID | `FB 3B 0E 00` | R |

| 53 | 2+4 | length-prefixed name | `Root` | B |



Пять остальных `0x1E` файлов имеют inner version `0x2A`, spatial `0x22`, имя `Root` на offset 53.



| Relative path | Size | SHA-256 | Count | Inner |

|---|---:|---|---:|---|

| `.../G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | 3 | `0x38` |

| `.../G3_Myrtana_Landscape_03_SpG.node` | 530233 | `54D67EE165F0F411D3329B45107E4592E4BED183D3CE5B82E22FCF67562BE3C2` | 182 | `0x2A` |

| `.../G3_Myrtana_Landscape_04_SpG.node` | 525406 | `9F81153CB294B577B6AEB0DCB9A6512523B182C95F767C7AD107A4E5B1F17861` | 175 | `0x2A` |

| `.../G3_Nordmar_City_FireClan_01_SpG.node` | 40194 | `B882F4745A9A4DFEBD181E762172BF01D120EEF76EB0A0ADE0C32C31A5993CB3` | 11 | `0x2A` |

| `.../G3_Nordmar_City_WolfClan_01_SpG.node` | 35642 | `9D0A118B2A7ADFF2E15241608F5799168536BB7957DAF069CA3A1D67AE12670B` | 10 | `0x2A` |

| `.../REPLACE_G3_Varant_Locations_01_ADD_SpG.node` | 314555 | `FBE9002859B55BB5F1374741194A4B28F83EB55455FEF117012E5CC9EBBE26E0` | 71 | `0x2A` |



Контроль Landscape_03: GUID `20BC728A1A394A4AB0D80E4B47454926`, хвост `E6 1B 00 00`. Entity 1 начинается около offset 300, имя `CellRoot_G3_Myrtana_Landscape_03`.



### 2.2 Version `0x38` — 2 файла и `0x48` — 5 файлов



| Offset | Size | Поле | Контроль Faring VFX Spat | Status |

|---|---:|---|---|---|

| 0 | 2 | U16 version | `0x38` | B |

| 2 | 3 | `01 00 01` | `01 00 01` | R |

| 5 | 4 | I32 Offset5 | 1 | B для значения; на Root-only совпадает с walkedCount |

| 9 | 2+4 | length-prefixed name | `Root` | B |



| Relative path | Size | SHA-256 | Version | Offset5 |

|---|---:|---|---|---:|

| `.../G3_Myrtana_01_Faring_VFX_Spat.node` | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | `0x38` | 1 |

| `.../G3_Nordmar_Landscape_Locations_01_ADD_SpG.node` | 3136 | `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A` | `0x38` | 49 |

| `.../G3_Myrtana_City_Vangard_Magic_Barrier_01_SpG.node` | 3244 | `9053F3257548B4C5DB2B2998FDB68CC8853A9888187A397F34C8FB758F8360B6` | `0x48` | 53 |

| `.../G3_Myrtana_Landscape_02_SpG.node` | 516793 | `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792` | `0x48` | 689 |

| `.../G3_Myrtana_watertest_01_SpG.node` | 2702 | `847325DB2BA57DF9E5463D1B1E03BC4F5637813CB243025D64ACDEA29965BA6E` | `0x48` | 43 |

| `.../G3_Myrtana_Water_01_Depth_01_SpG.node` | 40210 | `86E5BAE33F54C0D0BDCDE0645D24EFE933B6C5BBCAA2271429F5E0BC97EB2D7F` | `0x48` | 148 |

| `.../G3_Varant_01_MoraSul_Temple_Lights_01_Spat.node` | 419 | `A99C4F8F5ACAE5247AAD15FC7908CD33ABB2ECB543732B6F21DF39CD2308F867` | `0x48` | 1 |



Faring VFX Spat: файловый заголовок хранит `Root`, тело сущности без словаря имеет пустое имя, GUID `F50AC1B55466F0429B53A85E8A006858` на offset 32.  
MoraSul Lights Spat: файловый заголовок хранит `Root`, GUID `01933E10FF7DFC458FF3F3C613F09B97` на offset 116. Offset5 у этих двух файлов равен 1 и совпадает с числом сущностей. На файлах со словарём Offset5 равен `tableSize + 1`.


## 3. Отличие от рабочего `0x53`



Рабочий контроль `G3_Nordmar_Landscape_Locations_01_COL_ADD_SpG.node`: `GENOMFLE`, tableOff 415, version `0x53`, count 1, spatial `0x23`.  

Рабочий SHyb: version `0x53`, spatial `0x23`, indexed table.



Unwrapped файлы хранят length-prefixed имена и более старые version. Spatial на `0x1E` равен `0x22`, не `0x23`.



Суффикс `SpG` / `Spat` сам по себе отказ не объясняет: 4 `*_SpG.node` и 17 `*_Spat.node` открываются как обычный `GENOMFLE` `0x53`.



## 4. Почему падает текущий reader



1. `WorldFile.Open` отвергает файл до разбора сущностей, потому что нет `GENOMFLE`.

2. `NodeFile.Read` принимает отсутствие `GENOMFLE` за начало payload: U16 version + I32 entityCount на offset 2. Для `0x38`/`0x48` count читается не с того offset и даёт `bad entityCount`. Для `0x1E` count на offset 2 совпадает, затем разбор срывается на другой раскладке сущности.

3. Даже если снять проверку `GENOMFLE`, walker `0x53` + U16-индексы эти файлы не пройдёт.



## 5. Общий reader и необходимые изменения



Общий `WorldFile` в текущем виде использовать нельзя. Нужен отдельный входной путь:



- распознать version `0x1E` / `0x38` / `0x48` без `GENOMFLE`;

- читать length-prefixed строки;

- сохранить весь исходный буфер как RAW;

- не подменять эти файлы рабочей раскладкой `0x53`.



Полный walk всех 13 файлов до EOF записан в §8. Writer для этих вариантов не доказан. Игра эти unwrapped `.node` в текущем live `Projects_compiled` не показывает: live-копии Faring VFX / MoraSul Lights отсутствуют.



## 6. Что доказано и что неизвестно



Доказано: 13 отказов, три семейства заголовка, `Root` на измеренных offsets, отсутствие `DEADBEEF`, невозможность текущего `WorldFile`/`NodeFile` прочитать файлы без потери контракта.



Доказано дополнительно: полный walk всех 13 файлов до EOF, leftover 0.  

Доказано дополнительно: 4 байта после GUID — хвост `bCPropertyID` из retail `Read@eCNode`. Unwrapped `0x1E` проходится retail-порядком `ReadNodesOld` / `ReadV63` до EOF. Unwrapped `0x38`/`0x48` не совпадают с кадром `ReadNodesV56` / `ReadFile`. См. [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

Неизвестно: смысл I32 extra перед classCount; нужно ли сохранять эти файлы тем же writer, что `0x53`.



## 7. Tests



`tests/GenomeWorldEditor.Vortice.Formats.Tests`: synthetic отказ `0x1E`/`0x38`/`0x48`; локальный отказ dummy water, Landscape_03 и Faring VFX Spat; контрольные байты dummy water count 3 / Root на 53, Landscape_03 count 182, Faring remaining identity и GUID на 32, MoraSul Lights GUID на 116; runtime walk шести `0x1E` leftover 0; `0x38`/`0x48` не совпадают с `ReadFile`. Прогон 2026-12-24: `Local corpus format-gap tests passed.`

## 8. Walk сущностей 2026-12-24

Парсеры не менялись. Обход выполнен отдельным измерительным скриптом по исходным байтам. Все 13 файлов прочитаны до EOF, leftover 0.

### 8.1 Version `0x1E`

Заголовок: U16 version, I32 entityCount, U16 0. Дальше entityCount сущностей. Между сущностями, кроме последней, лежит U16 0. После последней сущности идут links I32/I32 до `-1 -1`.

Сущность:

| Порядок | Поле | Контроль dummy water Root | Status |
|---|---|---|---|
| U16 | spatial `0x22` | `0x22` | B |
| U8 | 0 | 0 | B для значения |
| U16 | inner version | `0x38` | B |
| U16 | 1 | 1 | B для значения |
| 16 | GUID | `FAF11EFFD4861E4E81E38A1BCFCA3183` | B |
| 4 | хвост после GUID | `FB 3B 0E 00` | R |
| 8 | flags | `01 01 00 01 00 00 01 01` | B для значения |
| U8 | 0 | 0 | R |
| F32 | 1.0 | 1.0 | B для значения |
| 5 | нули | | R |
| lp | name | `Root` | B |
| 64+64 | world/local matrix | identity | B |
| 104 | bounds | | B для размера |
| F32, U8, F32 | trailer | 1.0, 0, 1.0 | B для значений |
| I32 | только inner `>= 0x38` | Root extra 0; helper -1; water 96 | B для наличия; смысл R |
| I32 | classCount | 0 / 0 / 3 | B |
| classes | G3Class, length-prefixed names | water: `eCVisualMeshStatic_PS`, `eCCollisionShape_PS`, `eCIlluminated_PS` | B |

Inner `0x2A` не хранит I32 extra перед classCount.

| Файл | Walked | Classes | Props | Links | Leftover |
|---|---:|---:|---:|---:|---:|
| Faring dummy water | 3 | 3 | 17 | 2 | 0 |
| Landscape_03 | 182 | 432 | 2030 | 181 | 0 |
| Landscape_04 | 175 | 400 | 1888 | 174 | 0 |
| FireClan | 11 | 27 | 153 | 10 | 0 |
| WolfClan | 10 | 24 | 136 | 9 | 0 |
| REPLACE Varant | 71 | 207 | 1173 | 70 | 0 |

Контроль Landscape_03: entity 1 `CellRoot_G3_Myrtana_Landscape_03`, классы `eCVisualMeshStatic_PS`, `eCIlluminated_PS`. Dummy water helper имеет пустое имя; water entity `G3_Dummy_Faring_Water_01`.

### 8.2 Version `0x38` и `0x48`

После length-prefixed `Root`:

1. Если I32 на текущей позиции равен `fileSize - pos - 4`, словаря нет.
2. Иначе идут length-prefixed строки, включая пустые, пока следующий I32 не станет remaining size.
3. Затем I32 remaining, I32 walkedCount, U16 0.

На всех 7 файлах walkedCount равен фактически прочитанному числу сущностей.

| Файл | Offset5 | Table | walkedCount / walked | Classes | Props | Links |
|---|---:|---:|---:|---:|---:|---:|
| Faring VFX Spat | 1 | 0 | 1 | 0 | 0 | 0 |
| Nordmar Landscape Locations ADD | 49 | 48 | 3 | 3 | 17 | 2 |
| Vangard Magic Barrier | 53 | 52 | 3 | 3 | 18 | 2 |
| Landscape_02 | 689 | 688 | 286 | 747 | 4698 | 285 |
| watertest | 43 | 42 | 3 | 2 | 11 | 2 |
| Water Depth | 148 | 147 | 38 | 72 | 396 | 37 |
| MoraSul Lights Spat | 1 | 0 | 1 | 0 | 0 | 0 |

Индексы словаря 1-based; index 0 читается как пустое имя. На Nordmar stored index 3 при 1-based даёт `eCVisualMeshStatic_PS`.

`0x38` сущность: spatial `0x22`, U8 0, inner `0x3B`, U16 1, GUID, 4 байта, flags, U8 0, F32, 6 нулей, optional name, matrices, 104 bounds, F32 U8 F32, I32 extra, I32 classCount. На всех 7 файлах extra сущности равен -1. Faring VFX GUID на offset 32.

`0x48` сущность: spatial `0x23`, U8 0, 84 байта visual, inner `0x3F`, U16 1, GUID, 4 байта, flags, F32 без промежуточного U8, 6 нулей, optional name, matrices, 104 bounds, тот же trailer что `0x38`, затем ещё F32 и U16 0 перед classCount. MoraSul Lights GUID на offset 116.

Имена walk: Nordmar last `G3_Nordmar_Dungeon_SP01_S01_01`; Vangard last `G3_Myrtana_Vanguard_Magic_Barrier_01`; Landscape_02 last `G3_Myrtana_Landscape_02_99`; Water Depth last `G3_Myrtana_Rivermesh_01_Depth_36`.

Между сущностями U16 0 только если дальше снова spatial `0x22`/`0x23`. Links до `-1 -1`. Все 7 файлов leftover 0.

Writer по-прежнему не доказан. Runtime: `0x1E` совпадает с `ReadNodesOld`; `0x38`/`0x48` не совпадают с `ReadFile`. См. [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

Поправки независимого переизмерения 2026-12-24 записаны в §15. Паспорт семейства: [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md). Корпус: [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md). Неизвестные поля: [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md).


## 9. Separate bounded reader — 0x1E only (2026-12-24)

Added `UnwrappedNodeFile.Read` in `GenomeWorldEditor.Vortice.Formats/World/UnwrappedNodeFile.cs` (`f10c595`, follow-up boundary/tail fixes `5b2a298`, `4e104bd`). This is a separate read-only API; `WorldFile.Open` and the existing `0x53` writer are unchanged.

The reader accepts only the measured unwrapped `0x1E` family with spatial `0x22` and inner `0x2A` / `0x38`. It bounds every read, parses length-prefixed entity/property-set/property names, validates class-body lengths and `DEADC0DE`, preserves property payloads, per-entity raw records, original file bytes, GUID tails, flags, matrices, bounds/trailer, extra values and links. Unknown property-set tail bytes remain opaque. It requires the link terminator to land exactly at EOF. It does not interpret unknown field semantics and has no writer.

Corpus regression assertions were added for Faring dummy water and Landscape_03 (`483b6ce`): entity/property-set/property/link counts, ordered class names, GUID/name, raw-byte preservation, EOF consumption and truncated-input rejection. Local build and test execution are not yet available from this Git session; do not mark the reader accepted until the user runs the harness. `NodeFile.Read`, Entity Admin, scene import and world save are not wired to this reader yet.


## 10. Current implementation status — failure is open (2026-12-24)

The first `UnwrappedNodeFile.Read` implementation is **not accepted**. Full local harness execution reported `truncated property-set name; need 17253, have 2114 at 0x3AA` on Faring Dummy Water. The independent runtime-shaped byte walker in §8 still reaches EOF for all six samples, so this is a parser/offset-contract defect, not evidence that the file is malformed. TPLE, LRENTDAT and retail DLL control checks passed in the same run; bypassing the failing reader calls allowed later suites to complete, but does not constitute a passing full harness. See assignment `DEC-13-NODE-1E-READER-FAILURE` in `AGENTS.md` (`f0a1a581`).

Until root cause is demonstrated and fixed against raw offsets, do not integrate this reader into `NodeFile.Read`, Entity Admin or scene import. Required acceptance: all six sample files pass the actual reader; exact per-file entity/class/property/link counts match §8; every file consumes to EOF; malformed-boundary tests still fail safely; full unmodified harness exits successfully. The earlier §7/§8 walk results describe the independent measurement script, not acceptance of `UnwrappedNodeFile.Read`.

## 11. Root cause and reader fix (2026-12-24)

Byte-level diagnosis is in [NODE_1E_READER_FAILURE.md](NODE_1E_READER_FAILURE.md). The first mismatch was the class header: `ReadPropertySet` skipped 6 bytes after the class version and then read U16 `0x4365` (`eC`) as a name length. Measured unwrapped `0x1E` class records skip 4 bytes, read two length-prefixed names, then object version / objectSize. The class body starts with an inner length-prefixed name and 20 opaque bytes before propertyCount.

After that layout was applied, the unmodified full harness exited 0. All six `0x1E` samples now pass `UnwrappedNodeFile.Read` with the §8 counts and EOF consumption. `WorldFile` `0x53` is unchanged. The reader is still not wired into `NodeFile.Read`, Entity Admin or scene import. User acceptance remains open.


## 12. Sector Data read-only integration (2026-12-24)

`MainWindow.SectorData.ReadPayloadRows` now dispatches `.node` files whose leading U16 is `0x1E` to `UnwrappedNodeFile.Read` (`c8c1049`). It displays entity name/GUID, world-matrix position, ordered Property Set names, field type/flags/size and RAW payload preview, opaque class tails, and the entity tree from measured link pairs. This bypasses `WorldFile.Open` only for this exact version; `0x53` remains unchanged.

This is not mesh/scene import, semantic field decoding, transform editing, or a writer. `SectorSaveService` and `NodeFile` save offsets must not be used for unwrapped `0x1E`. WPF compile and interactive acceptance are pending. First manual checks should use Faring Dummy Water (3 entities / 3 classes / 17 properties / 2 links) and Landscape_03 (182 / 432 / 2030 / 181), confirming child expansion, selection, and coordinate focus.


## 13. Hierarchy detail propagation follow-up

Sector Data's expanded child Entity rows now receive their own `PropertySetDetails` payload (`20498f3`). Before this fix, top-level entities showed the RAW Property Set detail text, but clicking into a nested child created an `EyeRow` without that detail string. This is a UI data-propagation fix only; no format/parser behavior changed. WPF build and UI verification remain pending.


## 14. NavZone selection fallback

Sector Data's `SelectNavZone` previously returned `true` when polygon lookup was pending or yielded no unique polygon. That consumed the double-click and prevented `FocusPayloadEntity` from moving the camera to the source Entity's measured world-matrix origin. Commit `d84f6d5` now returns `false` in those two cases after retaining the pending asynchronous scan, allowing the normal Entity focus to run immediately. A later successful scan may still focus the polygon. This is a navigation fallback only; it does not decode NavZone geometry or mark empty polygon data as valid.

## 15. Independent remeasure 0x38 / 0x48 and Sector Data 0x1E check (2026-12-24)

Grok independently remeasured the seven `0x38` / `0x48` files from original bytes. Declared counts in §8.2 remain valid. All seven files still reach EOF leftover 0. Readers were not changed. Editor integration for `0x38` / `0x48` was not created.

Corrections to earlier gap text:

- Header lp `Root` is not the name of entity 0. Entity 0 is empty on all 7 files. The §2 sentence that the first entity is named `Root` is therefore false for this family.
- Remaining I32 equals the number of bytes after the remaining field.
- String indexes are 1-based; index 0 is reserved empty even when stored `table[0]` is a real name. Landscape_02 `table[0]='G3_Myrtana_Landscape_02_0'`.
- The 6-byte pad is not always zeros. Water Depth named entities use `00 00 00 01 00`.
- `0x48` extra after the trailer is I32 `-1`, then F32 `1.0`, then U16 `0`, then classCount. §8.2 omitted the I32 `-1`.
- Collision class tails contain nested shape records without class version, class id, or `DEADC0DE`. Nested counts are in [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md).

Format passport: [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md).  
Unknown fields: [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md).

Sector Data `0x1E` verification after `c8c1049` / `20498f3` / `d84f6d5` is in [NODE_1E_SECTORDATA_VERIFY.md](NODE_1E_SECTORDATA_VERIFY.md). WPF Debug build finished with 0 errors. Dummy Water and Landscape_03 reader counts match §8.1. Interactive UI acceptance remains open. `MainWindow.SectorData.cs` was not edited in this pass.


## 15. Navigation extraction for unwrapped NODE 0x1E

`NavExtract.ReadFiles` now dispatches leading U16 `0x1E` to the bounded `UnwrappedNodeFile.Read` instead of trying to interpret it as a GENOMFLE `0x53` file (`404ebd0`). It recognizes only the measured class names `gCNavZone_PS` / `gCNavPath_PS` and the exact field signature `Point : bTValArray<class bCVector>`. The payload decoder requires marker `01`, a bounded count (0..512), and exact size `5 + count*12`; malformed payloads are ignored rather than partially decoded. Valid local vectors are transformed by the entity WorldMatrix and existing `FileToRender` conversion. Freepoint entities use their measured world matrix. The old `0x53` path is unchanged.

A synthetic 0x1E NavZone with three vectors verifies the extraction dispatch (`4975acd`). The six-file real corpus is passed through `NavExtract.ReadFiles` with polygon invariants (`a9c7f12`), but actual NavZone counts and successful local harness execution remain pending Grok's validation. Synthetic success does not prove that the six current retail 0x1E samples contain NavZones.

Grok validation on HEAD `8d9e349`: WPF Debug build 0 errors / 90 existing warnings. Direct `UnwrappedNodeFile.Read` census and `NavExtract.ReadFiles` both report zero `gCNavZone_PS` / `gCNavPath_PS` / `gCAIHelper_FreePoint_PS` on all six retail `0x1E` files, including Landscape_04, FireClan, WolfClan and REPLACE Varant. Synthetic fixture extracts 1 zone / 3-point polygon / Point size 41. Ardea `0x53` still extracts 17 zones / 18 paths; first Point is type `bTValArray<class bCVector>`, offset 424, size 773, count 64. This does not create retail `0x1E` NavZones. Full Formats.Tests aborted on `UnwrappedNode3848File.Read` for Nordmar `0x38` (`string table entry exceeds boundary (length 21) at 0x33`); that abort is DEC-17, not NavExtract. Report: [NODE_1E_NAVEXTRACT_VERIFY.md](NODE_1E_NAVEXTRACT_VERIFY.md).


## 16. Grok independent findings for 0x38 / 0x48

Grok's `fae94c6` passport pass independently walked all seven unwrapped `0x38` / `0x48` files to EOF with zero leftover, measured nested collision shapes, and recorded the unknown ranges. Status B only; no reader, runtime parity, or writer. See [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md), [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md), [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md). Grok also built WPF Debug with 0 errors / 90 existing warnings and ran Formats.Tests exit 0 for the prior `0x1E` Sector Data state; it did not perform interactive UI acceptance. This build predates DEC-16 NavExtract changes and does not validate them.
