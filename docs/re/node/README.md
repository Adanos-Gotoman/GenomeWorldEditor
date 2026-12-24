# NODE — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. Раскладка рабочего `.node` на 2408 локальных файлах имеет статус B. Статус A не ставится: нет независимого подтверждения вне корпуса.  
**Gap 2026-12-24:** 13 файлов без `GENOMFLE` разобраны в [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md). Отказ и исправление `UnwrappedNodeFile.Read` — в [NODE_1E_READER_FAILURE.md](NODE_1E_READER_FAILURE.md). Проверка Sector Data `0x1E` — в [NODE_1E_SECTORDATA_VERIFY.md](NODE_1E_SECTORDATA_VERIFY.md). Паспорт `0x38` / `0x48` — в [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md). Проверка NavExtract `0x1E` — в [NODE_1E_NAVEXTRACT_VERIFY.md](NODE_1E_NAVEXTRACT_VERIFY.md). Проверка reader `0x38` / `0x48` — в [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md). DEC-22 runtime framing / writer parity — §9 того же отчёта. DEC-25 outer-open framing — §10 того же отчёта.  
**Reader эталона:** `WorldFile.Open`. `NodeFile.Read` — отдельный extractor картинки сцены, не эталон полной раскладки.  
**Правило:** известная раскладка `WorldFile` заново не разбиралась. Паспорт сводит уже используемые offsets, корпус и failure cases.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), динамический слой [../lrentdat/README.md](../lrentdat/README.md), unwrapped gap [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md), отказ ридера `0x1E` [NODE_1E_READER_FAILURE.md](NODE_1E_READER_FAILURE.md), проверка Sector Data `0x1E` [NODE_1E_SECTORDATA_VERIFY.md](NODE_1E_SECTORDATA_VERIFY.md), паспорт `0x38` / `0x48` [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md), корпус `0x38` / `0x48` [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md), неизвестные поля `0x38` / `0x48` [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md), проверка NavExtract `0x1E` [NODE_1E_NAVEXTRACT_VERIFY.md](NODE_1E_NAVEXTRACT_VERIFY.md), проверка reader `0x38` / `0x48` [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md), Property Sets [../propertysets/README.md](../propertysets/README.md), иерархия [../hierarchy/README.md](../hierarchy/README.md), world-load patch [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md), unwrapped runtime [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

## 1. Scope и варианты

`.node` — слой статических / spatial сущностей сектора. Игра читает assembled `.node` из `Projects_compiled`. Соседние `.lrgeo` / `.lrgeodat` хранят метаданные слоя и ContextBox, не список сущностей.

Наблюдавшиеся варианты loose `D:\Data\Data\Projects_compiled` (2421 файл):

| Вариант | Count | `WorldFile.Open` |
|---|---:|---|
| `GENOMFLE` + version `0x53` на offset 14, таблица до EOF | 2408 | Success |
| без `GENOMFLE` | 13 | `old/unsupported format (need GENOMFLE)` |

Суффиксы корпуса:

| Суффикс | Count | Success | `HasRetailNodeTree` |
|---|---:|---:|---:|
| `*_CStat.node` | 2177 | 2177 | 2177 |
| `*_SHyb.node` | 210 | 210 | 0 |
| `*_Spat.node` | 19 | 17 | не универсально |
| `*_SpG.node` | 15 | 4 | 3 из 4 успешных |

Под `D:\Data\Data` есть ещё один `.node` вне `Projects_compiled`: `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.node`. Это leftover, не часть census сектора.

Рабочий файл не содержит `GENOMEDL`. Version `0x53` стоит сразу после 14-байтного GENOMFLE-заголовка.

## 2. Источники знаний

- `WorldFile.Open`, `ReadNodeEntity`, `ReadEntityCommon`, `ReadClass`, `HasRetailNodeTree`
- `NodeFile.Read` как extractor mesh/spt/vegetation и matrix offset
- DEC-00R §3.3
- Локальный прогон 2026-12-23 на Debug `Formats.dll` 302592 байт, собранной в `%TEMP%` (0 ошибок). Новые коммиты `51920ef` / `4d39592` / `ffabcee` меняли только PAK reader, inventory и changelog.

`NodeFile` после GENOMFLE читает U16 version и I32 entityCount, затем сущность как Bool/Bool + `spatialVer` U16 `0x23`. Матрицу он ищет эвристикой `DetectWorldMatrixPos`. На контрольных файлах matrix offset совпал с `WorldFile`, но `NodeFile` не хранит сырой span и не считается lossless reader.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.node` | 22097 | `E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C` | 16 ents, table=70, links=15, retail=false |
| `Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/G3_World_01_x-105000y0z-105000_CStat.node` | 336604 | `177C5D541C5DF7A11F90D1A0288EBEBF0FA60E27C9B098A5D7EE6B41DE2829B9` | 88 ents, table=229, links=87, retail=true |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Lowpoly_01_Levelmesh_01/G3_World_Lowpoly_01_Levelmesh_01_Spat.node` | 6621251 | `459063D77EB3D58106414537CFD6CC3AD7D435F92B8EE6AF6A6AFC7FAB9F5C6E` | 8386 ents; имя entity 0 пустое, 2 класса |
| `Projects_compiled/G3_World_01/Nordmar/_Level/G3_Nordmar_01_Levelmesh_02/G3_Nordmar_Landscape_Locations_01_COL_ADD_SpG.node` | 430 | `5C6F469FFB84D8BD0F79ADD21C16316FBF9EA5577E075FEBA9890D689BE69289` | GENOMFLE, 1 entity `Root` |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Demo_Border_01/G3_World_Border_Demo_01_SpG.node` | 3238 | `6C38E9DCDA51885B166BD186EB3B2FAE55D49E358CDE8598C78663B19FC8B26C` | GENOMFLE, retail tree |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Lowpoly_01_Levelmesh_01/G3_World_Lowpoly_Landscape_01_SpG.node` | 302623 | `3811CD980927BFC113A1B3778FA50A1D6A801E7E60505FCE56C2408E453BAFC0` | GENOMFLE, 351 ents, retail tree |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Oceanmeshes_01/G3_World_Border_01_SpG.node` | 3223 | `775AC834D7D5315138A14D4D410F2C7C4155BC9C5CCE854BF5FE5AAA3886665F` | GENOMFLE, retail tree |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_Levelmesh_01/G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | нет `GENOMFLE`, head `1E 00 03 00...` |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX_Spat.node` | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | нет `GENOMFLE`, head `38 00 01 00...` |
| `Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01_Spat.node` | 419 | `A99C4F8F5ACAE5247AAD15FC7908CD33ABB2ECB543732B6F21DF39CD2308F867` | нет `GENOMFLE`, head `48 00 01 00...` |
| `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.node` | 3311 | `7E3C023FB2EAAE5E3CC40374AED01E13D271162CFD8B03B1C8AF32D534BEFFC1` | leftover вне `Projects_compiled`; Open OK, 3 ents, retail=true |

Полный список 13 отказов — в §7.

## 4. Структура рабочего файла

Контроль SHyb: `G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.node`.  
Контроль CStat: `G3_World_01_x-105000y0z-105000_CStat.node`.

Все 2408 успешных файлов имеют `countOff=16`, `linksEnd=tableOff`, таблицу в пределах файла. На всех 195689 сущностях этих файлов префикс `hc/dp/u16/creator` равен `0 / 0 / 0x23 / 0`. Retail `ReadNodesV83` при version `>= 0x53` читает этот prefix; при нулевом creator `Read@eCSpatialEntity` не вызывает `PatchWithTemplate`. См. [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).

### 4.1 Заголовок

| Offset | Size | Поле | Контроль SHyb | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=20605 | B |
| 14 | 2 | version | `0x53` | B |
| 16 | 4 | entityCount | 16 | B |
| 20 | … | сущности | | B |

CStat контроль: version `0x53`, entityCount=88, tableOff=319831.

### 4.2 Сущность `.node`

Раскладка, которую проходит `WorldFile.ReadNodeEntity` и которая совпала с контролем:

| Порядок | Size | Поле | Status |
|---|---:|---|---|
| U8 hc | 1 | на корпусе всегда 0 | B для значения; смысл C |
| U8 dp | 1 | на корпусе всегда 0 | B для значения; смысл C |
| U16 | 2 | на корпусе всегда `0x23` | B для значения; смысл C |
| U8 creator flag | 1 | на корпусе всегда 0 | B |
| creator | 20 | если flag ≠ 0; на этом корпусе не встречался | C по коду |
| visual bound | 84 | `Skip(24+60)` от `Span.Vis` | B для размера; семантика частичная |
| далее | … | `ReadEntityCommon` | B |

`ReadEntityCommon` совпадает с `.lrentdat` после version:

| Порядок | Size | Поле | Status |
|---|---:|---|---|
| U16 version | 2 | `0x53` | B |
| U16 | 2 | | R |
| GUID | 16 | затем `Skip(20)` покрывает GUID и ещё 4 байта | B для 16 байт GUID; смысл +4 R |
| Skip(7), F32, Skip(6) | 17 | | R |
| U16 name | 2 | индекс таблицы | B |
| world matrix | 64 | 16 float, translation в последних 3 | B |
| local matrix | 64 | | B как размер |
| WorldTreeBoundary | 24 + Skip(24) | min/max | B для 24 байт координат |
| WorldNodeBoundary | 24 + Skip(32) | min/max | B для 24 байт координат |
| F32, U8, F32, U32, F32, Skip(2) | 19 | | R |
| I32 classCount | 4 | | B |
| class blocks | … | до `DEADC0DE` | B для границ; семантика свойств в основном R |

Если `hc != 0 && dp == 0`, `WorldFile` дополнительно пропускает 20 байт после классов. На текущем корпусе этот хвост не наблюдался.

Контроль SHyb entity 0: span 20..407, vis=25, GUID offset 113, matrix 152, name `Root`, classes=0, translation 0/0/0.  
Контроль SHyb entity 1: span 407..1745, name `G3_Object_Crystal_01`, 5 классов, matrix 539.  
Контроль CStat entity 0: тот же span 20..407, `Root`, classes=0.  
Контроль CStat entity 1: span 407..794, имя пустое (`table[1]=""`), classes=0.

Пустой helper CStat без классов занимает те же 387 байт, что и `Root`.

### 4.3 Class block

`WorldFile.ReadClass` тот же, что у `.lrentdat`: U16, Skip(6), имя, Skip(5), property body с объявленным size, терминатор `DEADC0DE`.

Имена классов на контроле читаются. Значения большинства Property Sets остаются RAW.

### 4.4 Links и таблица

После последней сущности идут пары I32 parent/child. Терминатор контроля: `-1, -1`. На 2408 успешных файлах `linksEnd` совпадает с `tableOff`, таблица начинается с `DEADBEEF`. Retail `ReadDependency` читает те же пары и вызывает `AttachChild`. См. [../hierarchy/README.md](../hierarchy/README.md).

Розничное дерево `HasRetailNodeTree`: entity 0 `Root` без классов, entity 1 без классов, link 0→1, остальные сущности имеют parent. Это верно для всех 2177 `*_CStat.node`. Для `*_SHyb.node` дерево другое: на контроле links `0→1` и `0→2`, entity 1 уже несёт классы объекта.

41 успешный файл содержит ровно одну сущность. 228 успешных файлов не проходят `HasRetailNodeTree`.

## 5. String tables

Рабочий файл хранит U16-индексы. Контроль SHyb: `[0] Root`, `[1] G3_Object_Crystal_01`, `[2] eCVisualMeshStatic_PS`. Контроль CStat: `[0] Root`, `[1] ""`.

Атипичный `G3_World_Lowpoly_01_Levelmesh_01_Spat.node` открывается, но `table[0]=""` и имена сущностей пустые. Это свойство файла, не отказ reader.

## 6. References / GUID

- Entity GUID: 16 байт.
- Creator stamp на этом корпусе не включён: flag всегда 0. Outer creator flag и `DisablePatch` тоже 0 на всех 195689 сущностях.
- Parent/child: список индексов сущностей после массива.
- Resource refs живут внутри Property Sets и этим паспортом как семантика не закрыты.
- Payload `eCEntityProxy` / `eCTemplateEntityProxy` измерен отдельно. См. [../proxy/README.md](../proxy/README.md).
- `gCNavZone_PS` / `gCNavPath_PS` / freepoint живут в `.node`; раскладка Point уже описана в накопленных заметках и здесь не пересматривалась.

Неоднозначный GUID этот reader не разрешает: он только читает байты.

## 7. Failure cases текущего `WorldFile.Open`

Прогон 2026-12-23 на `Formats.dll` 302592 байт. Все 13 отказов: `old/unsupported format (need GENOMFLE)`. `NodeFile.Read` на тех же 13 файлах тоже падает, но с другими сообщениями (`bad entityCount` / parse entity), потому что принимает отсутствие GENOMFLE за начало payload.

| Relative path | Size | SHA-256 | Head |
|---|---:|---|---|
| `.../G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | `1E 00 03 00 00 00 00 00 22 00 00 38 00 01 00 FA` |
| `.../G3_Myrtana_01_Faring_VFX_Spat.node` | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | `38 00 01 00 01 01 00 00 00 04 00 52 6F 6F 74 37` |
| `.../G3_Myrtana_City_Vangard_Magic_Barrier_01_SpG.node` | 3244 | `9053F3257548B4C5DB2B2998FDB68CC8853A9888187A397F34C8FB758F8360B6` | `48 00 01 00 01 35 00 00 00 04 00 52 6F 6F 74 00` |
| `.../G3_Myrtana_Landscape_02_SpG.node` | 516793 | `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792` | `48 00 01 00 01 B1 02 00 00 04 00 52 6F 6F 74 19` |
| `.../G3_Myrtana_Landscape_03_SpG.node` | 530233 | `54D67EE165F0F411D3329B45107E4592E4BED183D3CE5B82E22FCF67562BE3C2` | `1E 00 B6 00 00 00 00 00 22 00 00 2A 00 01 00 20` |
| `.../G3_Myrtana_Landscape_04_SpG.node` | 525406 | `9F81153CB294B577B6AEB0DCB9A6512523B182C95F767C7AD107A4E5B1F17861` | `1E 00 AF 00 00 00 00 00 22 00 00 2A 00 01 00 20` |
| `.../G3_Myrtana_watertest_01_SpG.node` | 2702 | `847325DB2BA57DF9E5463D1B1E03BC4F5637813CB243025D64ACDEA29965BA6E` | `48 00 01 00 01 2B 00 00 00 04 00 52 6F 6F 74 00` |
| `.../G3_Myrtana_Water_01_Depth_01_SpG.node` | 40210 | `86E5BAE33F54C0D0BDCDE0645D24EFE933B6C5BBCAA2271429F5E0BC97EB2D7F` | `48 00 01 00 01 94 00 00 00 04 00 52 6F 6F 74 00` |
| `.../G3_Nordmar_City_FireClan_01_SpG.node` | 40194 | `B882F4745A9A4DFEBD181E762172BF01D120EEF76EB0A0ADE0C32C31A5993CB3` | `1E 00 0B 00 00 00 00 00 22 00 00 2A 00 01 00 B4` |
| `.../G3_Nordmar_City_WolfClan_01_SpG.node` | 35642 | `9D0A118B2A7ADFF2E15241608F5799168536BB7957DAF069CA3A1D67AE12670B` | `1E 00 0A 00 00 00 00 00 22 00 00 2A 00 01 00 12` |
| `.../G3_Nordmar_Landscape_Locations_01_ADD_SpG.node` | 3136 | `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A` | `38 00 01 00 01 31 00 00 00 04 00 52 6F 6F 74 00` |
| `.../G3_Varant_01_MoraSul_Temple_Lights_01_Spat.node` | 419 | `A99C4F8F5ACAE5247AAD15FC7908CD33ABB2ECB543732B6F21DF39CD2308F867` | `48 00 01 00 01 01 00 00 00 04 00 52 6F 6F 74 90` |
| `.../REPLACE_G3_Varant_Locations_01_ADD_SpG.node` | 314555 | `FBE9002859B55BB5F1374741194A4B28F83EB55455FEF117012E5CC9EBBE26E0` | `1E 00 47 00 00 00 00 00 22 00 00 2A 00 01 00 64` |

`WorldFile.Open` также отвергает version ≠ `0x53` строкой `node version not supported`. На 2408 GENOMFLE `.node` этого корпуса version всегда `0x53`.

## 8. Opaque / unknown

- Смысл `hc`, `dp` и U16 `0x23` кроме наблюдаемых значений.
- 4 байта после GUID, блок до имени, 32 байта после node box, хвост перед classCount.
- 24 и 60 байт visual bound: размер известен, полная семантика нет.
- Условие `hc != 0 && dp == 0` на этом корпусе не встретилось.
- Семантика большинства Property Sets.
- Смысл I32 extra и 4 байт после GUID на 13 unwrapped `.node`. Полный walk записан в [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md).
- Происхождение пустых имён в `G3_World_Lowpoly_01_Levelmesh_01_Spat.node`.

Неизвестные байты успешного `Open` сохраняются в `Entity.Span` / `Raw`.

## 9. Tests and round-trip

Harness `tests/GenomeWorldEditor.Vortice.Formats.Tests` проверяет synthetic отказ unwrapped `0x1E`/`0x38`/`0x48`, локальный отказ Faring dummy water / Landscape_03 / Faring VFX Spat, контрольные байты walk и SHyb/CStat link pairs. Прогон 2026-12-24 прошёл. Локальный census: 2408 успешных открытий и 13 ожидаемых отказов.

`WorldFile.Bytes` на контроле SHyb, контроле CStat, атипичном Lowpoly Spat и четырёх успешных SpG вернул byte-identical буфер. Корпусный round-trip всех 2408 файлов в этом проходе не измерялся.

## 10. Open questions

- Отдельный вход для 13 `.node` без `GENOMFLE` нужен: текущий `WorldFile` их не читает. Измерительный walk всех 13 файлов до EOF записан в [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md). `0x1E` читает `UnwrappedNodeFile.Read`. Паспорт `0x38` / `0x48` записан в [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md). Bounded reader после `f6277ac` воспроизводит корпус; интеграция в редактор не выполнялась.
- Почему `*_SHyb.node` не держат retail helper tree.
- Hash-census `Projects_compiled.pak33`: pak `.node` совпали с loose по содержимому. См. [../pak/README.md](../pak/README.md).
- Согласование creator skip и эвристики матрицы между `NodeFile` и `WorldFile` — предложение для владельца readers, код здесь не менялся.

## 11. История

- 2026-12-23: census 2421 `.node`, паспорт первого прохода.
- 2026-12-23: proxy payload `.node` измерен в [../proxy/README.md](../proxy/README.md). Раскладка `.node` не пересматривалась.
- 2026-12-24: заголовки 13 unwrapped `.node` измерены в [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md). Парсер не менялся.
- 2026-12-24: полный walk сущностей всех 13 unwrapped `.node` до EOF записан в том же gap-отчёте.
- 2026-12-24: нулевые creator flags корпуса и runtime `ReadNodesV83` / `Read@eCSpatialEntity` записаны в [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).
- 2026-12-24: отказ `UnwrappedNodeFile.Read` разобран по offsets в [NODE_1E_READER_FAILURE.md](NODE_1E_READER_FAILURE.md); после исправления class header/body полный harness завершился с кодом 0.
- 2026-12-24: независимая проверка Sector Data `0x1E` записана в [NODE_1E_SECTORDATA_VERIFY.md](NODE_1E_SECTORDATA_VERIFY.md). Интерактивный UI acceptance остаётся открытым.
- 2026-12-24: независимое переизмерение семи файлов `0x38` / `0x48` записано в [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md), [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md) и [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md). Reader не создавался.
- 2026-12-24: независимая проверка NavExtract `0x1E` записана в [NODE_1E_NAVEXTRACT_VERIFY.md](NODE_1E_NAVEXTRACT_VERIFY.md). На шести retail-файлах NavZone нет. Синтетический fixture и контроль Ardea `0x53` прошли.
- 2026-12-24: независимая проверка reader `0x38` / `0x48` записана в [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md). Два Spat-файла без таблицы читаются. Пять table-файлов отвергаются: Offset5 считает записи, reader принимает байты.
- 2026-12-24: повторная проверка reader `0x38` / `0x48` на HEAD `ed1c393` записана в [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §8. Все семь файлов читаются до EOF. Runtime `ReadNodesV56` parity и Sector Data интеграция остаются открытыми.

- 2026-12-24: DEC-25 outer-open framing записан в [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §10. `ReadFile` получает stream после U16 version. Runtime load остаётся недоказанным.
