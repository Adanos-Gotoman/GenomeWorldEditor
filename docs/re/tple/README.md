# TPLE — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. Раскладка рабочего wrapped `.tple` на 6129 локальных файлах имеет статус B. Статус A не ставится: нет независимого подтверждения вне корпуса.  
**Gap 2026-12-24:** 51 отказ разобран в [TPLE_LEGACY_GAP.md](TPLE_LEGACY_GAP.md). `RefTemplate` — в [TPLE_REFTEMPLATE_EVIDENCE.md](TPLE_REFTEMPLATE_EVIDENCE.md).  
**Reader эталона:** `TemplateFileReader.Parse`.  
**Правило:** известная раскладка `TemplateFileReader` заново не разбиралась. Паспорт сводит уже используемые offsets, корпус и failure cases.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), слой шаблонов [../lrtpl/README.md](../lrtpl/README.md), legacy gap [TPLE_LEGACY_GAP.md](TPLE_LEGACY_GAP.md), RefTemplate [TPLE_REFTEMPLATE_EVIDENCE.md](TPLE_REFTEMPLATE_EVIDENCE.md).

## 1. Scope и варианты

`.tple` — шаблон одной prefab-сущности: mesh/actor path, collision и Property Sets. Это не размещённый экземпляр мира. Соседний `.lrtpl` / `.lrtpldatasc` хранит слой и список шаблонов, не payload `.tple`.

Наблюдавшиеся варианты loose `D:\Data\Data` (6295 файлов):

| Вариант | Count | `TemplateFileReader.Parse` |
|---|---:|---|
| `GENOMFLE` + `GENOMETP` на offset 14, таблица до EOF | 6129 | Success, warnings=0 |
| `GENOMFLE` + `GENOMETP`, таблица срывается | 1 | `EndOfStreamException` |
| без `GENOMFLE`, начинается с `GENOMETP` | 115 | Success + warning `Unparsed trailing data: 4 bytes` |
| без `GENOMFLE` и без `GENOMETP`, первые 4 байта `02 00 00 00` | 50 | `Not a Genome TPLE file` |

Итого census: 6244 Success, 51 Failure.

На всех 6130 wrapped файлах wrapper version = 1, TPLE version words = `0x3E` / `1`.

## 2. Источники знаний

- `TemplateFileReader.Parse` / `ReadHeader`
- `WorldFile.TryConvertTemplatePropertySet` в `WorldFile.EntityBody.cs`
- DEC-00R §3.4
- `gwe_changelog.txt`: INS-03 / INS-04, сверка с g3dit `ClassUtil`/`G3Class` и `Editor_Henkel.tple`
- Локальный прогон 2026-12-23 на Debug `Formats.dll` 303104 байт, собранной в `%TEMP%` (0 ошибок, существующие CS8632)

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. Наследование `RefTemplate` этим паспортом не доказывается.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Templates/Editor/Editor/Editor_Editor_Lineal_01.tple` | 3316 | `6D27FB92353F4E91FB0037B1C44FC811E5C72EF7040EC753DD0BAF8B2FE4D7C7` | wrapped, 2 headers, tableOff=1990, strings=57 |
| `Templates/Editor/Editor/Editor_Henkel.tple` | 696 | `46436FEEB929E533D9C2DE15D24B8C480E7AAA0D98E73D6C249F4E2E5363C543` | wrapped, 2 headers, tableOff=634, strings=3 |
| `Templates/NPC/_Monster/Goblin_Goblin.tple` | 15705 | `DFF9DC686154E3CBA093BE6159C27884B692AC63B25DE8B981AC737720EE6A84` | wrapped NPC, 16 Property Sets, 299 properties |
| `Templates/Objects/Nature/Nature_Misc_G3_Object_Crystal_01.tple` | 3523 | `4FB747ECBE54A7BB492B51383373E19C1EBD0CBA1E9D7C9906443537A1016814` | wrapped static/dynamic object, 6 Property Sets |
| `Templates/Editor/Editor/Editor_MapMarker_Editor_MapMarker_01.tple` | 753 | `A0682AEE996DAFF168543D9326DD197F5253B2F096642679C5866CF1F02C54C3` | unwrapped `GENOMETP`, trailing `-1` |
| `Templates/SFX/SFX_Foley_Animation/SFX_Environment/sfx_env_water_waterfall_03.tple` | 1249 | `3D8042D21DD77BF56DF9455F1362C9229A9B4D3D961254E3208C4D85A0B152BB` | wrapped, table desync |
| `Templates/Editor/EditorTest/EditorTest_ForceFieldTest.tple` | 3105 | `4BBC70454573AB0153D6AB3969977B9FE65C40512B7F5400AE593F9963E23CC4` | начинается с `02 00 00 00`, нет `GENOMETP`/`DEADBEEF` |

## 4. Структура рабочего wrapped файла

Контроль: `Editor_Editor_Lineal_01.tple`.

### 4.1 Заголовок

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=1990 | B |
| 14 | 8 | `GENOMETP` | `GENOMETP` | B |
| 22 | 2 | TPLE version low | `0x3E` | B |
| 24 | 2 | TPLE version high | `1` | B |
| 26 | 1 | indexed table flag | 1 | B |
| 27 | 4 | число индексных записей | 57 | B |
| 31 | 2×N | U16 индексы во внешнюю таблицу | 57 записей | B |
| далее | 4 | codeSize | 1841 | B для размера; смысл границы C |
| далее | 4 | headerCount | 2 | B |
| далее | … | entity headers | | B |
| далее | … | пары I32 parent/child, затем `-1` | | B |
| tableOff-4 | 4 | второй `-1` | reader его съедает | B |
| tableOff | … | внешняя таблица `DEADBEEF` до EOF | 57 строк | B |

`TemplateFileReader` для wrapped файла читает `FileVersion` из wrapper version (`1`), не из слов `0x3E`/`1`.

### 4.2 Unwrapped `GENOMETP`

Контроль: `Editor_MapMarker_Editor_MapMarker_01.tple`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 8 | `GENOMETP` | `GENOMETP` | B |
| 8 | 4 | version bytes `3E 00 01 00` | reader кладёт их в I32 `FileVersion=65598` | B для байт; трактовка reader C |
| 12 | 1 | string table flag | 1 | B |
| 13 | 4 | string count | 4 | B |
| далее | … | U16 len + Latin1 | таблица лежит в начале payload | B |
| далее | … | codeSize, headers, links | | B |
| EOF-4 | 4 | I32 `-1` | на всех 115 успешных unwrapped файлах | B |

Второй `-1` unwrapped reader не съедает, поэтому все 115 успешных unwrapped файлов дают warning на 4 хвостовых байта.

### 4.3 Entity header

Раскладка `ReadHeader` на контроле Lineal: header 0 `Editor_Lineal_01` helper, header 1 `G3_EDITOR_OBJECT_LINEAL_01` с тремя Property Sets. На 6244 успешных файлах header 0 всегда helper. 5972 файла имеют ровно 2 headers, 272 файла — больше двух.

| Порядок | Size | Поле | Status |
|---|---:|---|---|
| U16 version | 2 | на корпусе 62, редко 58/59 | B |
| string fileName | 2 | индекс | B |
| GUID | 20 | 16 байт + 4 | B для 20 байт; смысл +4 R |
| 8×Bool | 8 | enabled/rendering/processing/deactivation/pickable/collision/unknown/helperParent | B для helperParent; остальные C |
| Bool + optional 20 | 1/21 | RefTemplate | B для наличия ссылки |
| F32, U16, U8 | 7 | alpha, insertType, priority | C |
| string name | 2 | индекс | B |
| world/local matrix | 128 | | B как размер |
| 3× bounds | 72 | tree/local/world | B как размер |
| F32 + 2×Bool | 6 | LOD / unknown / deleted | C |
| version ≥ 40/56/58/61/62 | … | version `>= 56` включает U32 `GetDataChangedTimeStamp`; контроль Goblin_02 offset 1346 = `0x0000007C` | B для наличия и U32 |
| property sets | … | только если `RefTemplate` пуст | B |

На успешном корпусе header version: 62 у 17954 headers, 59 у 6, 58 у 2. Файлы version 58/59: два `_deleted` шаблона и два `SFX_Env_Ambience_*`.

### 4.4 Property set / G3Class

Если у header нет `RefTemplate`, далее I32 count и блоки:

| Порядок | Size | Поле | Status |
|---|---:|---|---|
| U16 outerVersion | 2 | | C |
| I32 outerSize | 4 | сохраняется, граница класса проверяется по `objectSize` | C для контракта outerSize |
| string preType | 2 | | B |
| Skip(6) | 6 | subclass marker | B как размер |
| string className | 2 | | B |
| Skip(5) | 5 | | R |
| U16 objectVersion | 2 | | B |
| I32 objectSize | 4 | | B |
| optional legacy name/GUID | … | если version == 1 / ≤ `0x51` | C |
| U16 propertyClassVersion | 2 | | B |
| I32 propertyCount | 4 | | B |
| property rows | … | name, type, U16, size, payload | B для границ; значения частичные |
| class tail | … | до `objectEnd` | R |
| `DEADC0DE` | 4 | | B |

Относительно class block `.node/.lrentdat` у TPLE есть лишние 6 байт: `outerSize` + pre-type index. `TryConvertTemplatePropertySet` снимает эти 6 байт и ремапит строки. Это мост Property Set, не writer целого `.tple`.

Контроль Lineal header 1: `eCVisualMeshStatic_PS`, `eCCollisionShape_PS`, `eCIlluminated_PS`.  
Контроль Goblin header 1: 16 sets, включая `gCNavigation_PS`, `gCNPC_PS`, `eCVisualAnimation_PS`.  
Контроль Crystal header 1: `eCVisualMeshDynamic_PS`, `gCCollisionCircle_PS`, `eCCollisionShape_PS`, `eCStaticPointLight_PS`, `eCIlluminated_PS`, `gCEffect_PS`.

## 5. String tables

Wrapped файл хранит внешнюю GENOMFLE-таблицу и индексную TPLE-таблицу. Индекс в header/property указывает уже в remapped список.

Unwrapped `GENOMETP` хранит length-prefixed Latin1 строки сразу после version/flag/count.

На контроле Lineal remapped `[0]=Editor_Editor_Lineal_01.tple`, `[1]=Editor_Lineal_01`.  
На контроле Henkel `[0]=Editor_Henkel.tple`, `[1]=Henkel`, `[2]=gCAIHelper_FreePoint_PS`. Совпадает с ранее подтверждённым пользовательским открытием: 3 strings, 2 headers.

## 6. References / GUID

- Header GUID: 20 байт.
- `RefTemplate`: optional 20 байт. На успешном корпусе 5690 headers несут ссылку.
- Parent/child: пары индексов headers.
- Resource refs живут внутри Property Sets.
- Payload `eCEntityProxy` / `eCTemplateEntityProxy` измерен отдельно. См. [../proxy/README.md](../proxy/README.md).

Цепочка `RefTemplate` показывает ссылки. Runtime copy при `CreateFromTemplate` / `PatchEntity` записан в [TPLE_REFTEMPLATE_EVIDENCE.md](TPLE_REFTEMPLATE_EVIDENCE.md). Неоднозначный GUID reader не разрешает.

## 7. Failure cases текущего `TemplateFileReader.Parse`

Прогон 2026-12-23 на `Formats.dll` 303104 байт.

### 7.1 Срыв таблицы `sfx_env_water_waterfall_03.tple`

Файл wrapped: tableOff=853, `DEADBEEF`, flag=1, count=23. Первая длина = 39. Имя файла `sfx_env_water_waterfall_03.tple` занимает 31 байт. Сразу после этих 31 байт уже стоит `14 00` и вторая строка `sfx_env_water_waterfall_03`. Заявленные 39 байт съедают length следующей записи, walker читает длину 24438 и `TemplateFileReader` падает: `TPLE ended at 0x389; requested 24438 bytes`.

Причина неверной первой длины остаётся U. Остальные 6129 wrapped `.tple` таблицу до EOF разбирают.

### 7.2 50 файлов без `GENOMETP`

Все 50 начинаются с `02 00 00 00`. Внутри нет ни `GENOMETP`, ни `DEADBEEF`. 25 из них лежат в `Templates/_deleted/`. Текущий reader отвергает их как `Not a Genome TPLE file`. Заголовок и имя на offset 42 измерены в [TPLE_LEGACY_GAP.md](TPLE_LEGACY_GAP.md).

Пример: `EditorTest_ForceFieldTest.tple`, size 3105, SHA-256 `4BBC70454573AB0153D6AB3969977B9FE65C40512B7F5400AE593F9963E23CC4`, tail `FF FF FF FF FF FF FF FF`.

## 8. Opaque / unknown

- Смысл wrapper version кроме `1` и слов `0x3E`/`1`.
- Контракт `outerSize` относительно `objectSize`.
- Class-specific tails после property list.
- 4 байта после 16-байтного GUID.
- Семантика большинства Property Sets и значений.
- Правила inheritance/override.
- Смысл I32 unknown на TPLE `0x38` и 20 байт после GUID. Все 50 файлов `02`, включая 5 `0x38`, пройдены до EOF в [TPLE_LEGACY_GAP.md](TPLE_LEGACY_GAP.md).
- Почему первая длина таблицы waterfall равна 39.

Неизвестные payload Property Sets сохраняются в `PropertySetBlob.RawData` / `PropertyRow.RawData`.

## 9. Tests and round-trip

Harness `tests/GenomeWorldEditor.Vortice.Formats.Tests` проверяет synthetic отказ `02 00 00 00`, локальный отказ ForceField/waterfall/Nomad/Broadleaf/World_MCP, name-at-42, World_MCP `DEADC0DE`/classCount и контрольную цепочку RefTemplate. Прогон 2026-12-24: эти TPLE-проверки прошли; полный harness остановился на `UnwrappedNodeFile.Read` dummy water. Локальный census: 6244 успешных parse и 51 отказ.

Writer целого `.tple` в решении нет. Round-trip не измерялся. `TryConvertTemplatePropertySet` на корпусе в этом проходе не гонялся.

## 10. Open questions

- Отдельный вход для 50 файлов с началом `02 00 00 00` нужен. См. [TPLE_LEGACY_GAP.md](TPLE_LEGACY_GAP.md).
- Нужно ли unwrapped reader съедать второй `-1`.
- Hash-census `Templates.pak`: 7264 файла совпали с loose по пути; 4 пути `Küstenregion*` в pak соответствуют loose `Kьstenregion*` с теми же байтами; 5 `.tple` отличаются содержимым и оба варианта читает `TemplateFileReader`. См. [../pak/README.md](../pak/README.md).
- Файловые цепочки `RefTemplate` измерены в [TPLE_REFTEMPLATE_EVIDENCE.md](TPLE_REFTEMPLATE_EVIDENCE.md). Runtime `PatchEntity` копирует parent sets при instantiate. World `.lrentdat` load патчит сущность по creator stamp; см. [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).

## 11. История

- 2026-12-23: census 6295 `.tple`, паспорт первого прохода.
- 2026-12-23: hash-census `Templates.pak` нашёл 5 `.tple` с другим содержимым, чем loose editor tree.
- 2026-12-23: паспорт соседнего слоя `.lrtpl` записан в [../lrtpl/README.md](../lrtpl/README.md).
- 2026-12-23: GUID строк `.lrtpldatasc` сверен с helper header 0. См. [../lrtpl/LRTPL_GUID_EVIDENCE.md](../lrtpl/LRTPL_GUID_EVIDENCE.md).
- 2026-12-23: proxy payload `.tple` измерен в [../proxy/README.md](../proxy/README.md). Непустой `eCTemplateEntityProxy` указывает на non-helper header GUID.
- 2026-12-24: 51 отказ и файловые цепочки `RefTemplate` записаны в gap/evidence. Reader не менялся.
- 2026-12-24: Property Set walk закрыт для 45 TPLE `02` версий `0x26`/`0x28`/`0x2A`. Пять файлов `0x38` остаются открытыми.
- 2026-12-24: Property Set walk закрыт для всех 5 TPLE `0x38`, leftover 0.
- 2026-12-24: retail `ReadHeader` / `PatchEntity` доказали хранение `RefTemplate` и recursive copy parent Property Sets при instantiate.
- 2026-12-24: world-load `PatchWithTemplate` по creator stamp записан в [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).
- 2026-12-24: `PatchEntity` override и timestamp skip записаны в [../worldgraph/PATCH_ENTITY_OVERRIDE.md](../worldgraph/PATCH_ENTITY_OVERRIDE.md).

