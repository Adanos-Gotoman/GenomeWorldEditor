# LRENTDAT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. Раскладка рабочего `.lrentdat` на 97 локальных файлах имеет статус B. Статус A не ставится: нет независимого подтверждения вне корпуса.  
**Gap 2026-12-24:** 3 файла без `GENOMFLE` разобраны в [LRENTDAT_UNWRAPPED_GAP.md](LRENTDAT_UNWRAPPED_GAP.md).  
**Reader эталона:** `WorldFile.Open` после коммитов `3ce4095` / `5486d12`.  
**Правило:** рабочий `.lrentdat` с таблицей заново не разбирался. Паспорт сводит уже используемую раскладку, корпус и failure cases.

Связанные документы: [LRENTDAT_TABLELESS_GAP.md](LRENTDAT_TABLELESS_GAP.md), [LRENTDAT_UNWRAPPED_GAP.md](LRENTDAT_UNWRAPPED_GAP.md), контейнер [../genomfle/README.md](../genomfle/README.md), соседний заголовок [../lrent/README.md](../lrent/README.md), Property Sets [../propertysets/README.md](../propertysets/README.md), world-load patch [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md), unwrapped runtime [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

## 1. Scope и варианты

`.lrentdat` — слой динамических сущностей сектора. Игра читает assembled `.lrentdat` из `Projects_compiled`. Соседний `.lrent` — заголовок `gCDynamicLayer`, не список сущностей. См. [../lrent/README.md](../lrent/README.md).

Наблюдавшиеся варианты loose `D:\Data\Data\Projects_compiled` (115 файлов):

| Вариант | Count | `WorldFile.Open` на `1a09984` |
|---|---:|---|
| `GENOMFLE` + `GENOMEDL` + version `0x53` + таблица | 97 | Success |
| `GENOMFLE` + `GENOMEDL` + `tableOff=0`, файл обрезан | 8 | `InvalidDataException` truncated |
| 10 байт `GENOMEDL` + `38 00` | 7 | `file too small` |
| без `GENOMFLE`, начинается с property-object | 1 | `old/unsupported format` |
| без `GENOMFLE`, начинается с `GENOMEDL` | 2 | `old/unsupported format` |

Итого census: 97 Success, 18 Failure.

## 2. Источники знаний

- `WorldFile.Open`, `ReadLrentEntity`, `ReadEntityCommon`, `ReadClass`
- `LrentdatExtractor` как отдельный extractor картинки сцены
- DEC-00R §3.3
- Локальный прогон `WorldFile.Open` 2026-12-23 на Debug `Formats.dll`, собранной из `1a09984` в `%TEMP%` (0 ошибок, существующие CS8632)

`LrentdatExtractor` пропускает 16 байт creator stamp. `WorldFile` пропускает 20. На контроле creator entity GUID начинается на offset 484, что совпадает с skip 20. Extractor в этом паспорте не считается эталоном полной раскладки.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.lrentdat` | 15476 | `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557` | 2 ents, table=414, links=1 |
| `Projects_compiled/G3_World_01/Myrtana/Ardea_City/G3_Myrtana_01_Ardea_NPC_01/G3_Myrtana_01_Ardea_NPC_01.lrentdat` | 277498 | `DD0B5005AE87028F7A7264485537960C1DE3E18F4F352987FAC2DB3027E923BD` | 78 ents, table=594, links=77 |
| `Projects_compiled/G3_World_01/Myrtana/Ardea_City/G3_Myrtana_01_Ardea_NPC_02/G3_Myrtana_01_Ardea_NPC_02.lrentdat` | 447424 | `617A7770C2A28C58C174A178FC3F1F34913961BC08CF9DFDFE6742DFAC6ACA32` | 133 ents; имя entity 0 пустое, table[5]=`""` |
| 8 tableless GUID-файлов | см. gap-отчёт | см. gap-отчёт | truncated |
| `Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.lrentdat` | 6229 | `B27581FF140DB0849AB7B7A64D8C9156302F9EAD0F6CE56073B44CECF21704A8` | нет `GENOMFLE` |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX.lrentdat` | 551 | `D85D0DB0FDB3A809D11AB578A70086C6142C0E60A6DB450769C997ABD3D9FEA8` | начинается с `GENOMEDL` |
| `Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01.lrentdat` | 42976 | `2520CDF30EF95A17FEAD9A8DF97D9D6ECE8C5B1B9896691FE3C1A1BD49039319` | начинается с `GENOMEDL` |

## 4. Структура рабочего файла

Контроль: `CPT_Quest_NPC_01.lrentdat`. Все 97 успешных файлов имеют `countOff=148`, первую сущность без классов. У 96 из 97 имя первой сущности `RootEntity`.

### 4.1 Заголовок

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=7000 | B |
| 14 | 8 | `GENOMEDL` | `GENOMEDL` | B |
| 22 | 2 | version | `0x53` | B |
| 24 | 6 | байты `01 00 01 01 00 01` | те же | R |
| 30 | 2 | U16 имя класса context | index 0 `eCEntityDynamicContext` | B |
| 32 | 5 | хвост заголовка класса | `01 00 00 53 00` | R |
| 37 | 2+4+2 | version / size / propSys | `0x53` / 6957 / 30 | C для смысла size |
| 45 | 4 | число свойств context | 2 | B |
| 49 | … | свойства `ID:bCGuid`, `ContextBox:bCBox` | размеры 20 и 24 | B для имён/типов; payload ID на контроле ASCII-путь |
| далее | 2+33 | U16 `0x53` + 33 байта context tail | два float `1.0` и повтор ContextBox | C |
| 148 | 4 | entityCount | 2 | B |
| 152 | … | сущности | | B |

Таблица контроля: `[0] eCEntityDynamicContext`, `[1] ID`, `[2] bCGuid`, `[3] ContextBox`, `[4] bCBox`, `[5] RootEntity`. Тот же префикс таблицы есть у Ardea NPC_01.

### 4.2 Сущность `eCEntity` version `0x53`

Раскладка, которую проходит `WorldFile` и которая совпала с контролем:

| Порядок | Size | Поле | Status |
|---|---:|---|---|
| U16, U16, U8 | 5 | служебные поля; U8 = creator flag | C |
| creator | 20 | если flag ≠ 0 | B: skip 20 подтверждён offset GUID |
| U16 version | 2 | `0x53` | B |
| U16 | 2 | | R |
| GUID | 16 | затем `Skip(20)` покрывает GUID и ещё 4 байта | B для 16 байт GUID; смысл +4 R |
| Skip(7), F32, Skip(6) | 17 | | R |
| U16 name | 2 | индекс таблицы | B |
| world matrix | 64 | 16 float, translation в последних 3 | B |
| local matrix | 64 | | B как размер; запись world без local недостаточна по DEC-00R |
| WorldTreeBoundary | 24 + Skip(24) | min/max | B для 24 байт координат |
| WorldNodeBoundary | 24 + Skip(32) | min/max | B для 24 байт координат |
| F32, U8, F32, U32, F32, Skip(2) | 19 | U32 = `GetDataChangedTimeStamp` `+0x130`; контроль Goblin offset 764 = `0x0000005C` | B для U32; соседние поля R |
| I32 classCount | 4 | | B |
| class blocks | … | до `DEADC0DE` | B для границ; семантика свойств в основном R |

Контроль entity 0: span 152..455, GUID offset 161, name `RootEntity`, matrix offset 200, classes=0.  
Контроль entity 1: span 455..6984, creator=20 байт, GUID offset 484, name `CPT_Goblin_01`, 16 классов, каждый закрыт `DEADC0DE`. Stamp16 `820947DF2C02CC4DA0C14BAB3EAC3072` совпадает с двумя `.tple` и остаётся Ambiguous. См. [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).

### 4.3 Class block

`WorldFile.ReadClass`: U16, Skip(6), имя, Skip(5), затем property body с объявленным size и терминатор `DEADC0DE`. После `5486d12` чтение свойств ограничено объявленной границей класса.

Имена классов на контроле читаются. Значения большинства Property Sets остаются RAW: `Open` пропускает payload, `BodyOf` читает имена/типы/размеры.

### 4.4 Links и таблица

После последней сущности идут пары I32 parent/child. Терминатор контроля: `-1, -1` на offset 6984. `linksEnd=7000` совпадает с `tableOff`. На 97 успешных файлах таблица идёт до EOF. Retail `Read@eCEntityDynamicContext` после чтения сущностей вызывает `ReadDependency` → `AttachChild`. См. [../hierarchy/README.md](../hierarchy/README.md).

## 5. String tables

Рабочий файл хранит U16-индексы. Пустая таблица при `tableOff=0` не переключает `Str()` на length-prefixed Latin1. Имена из 8 tableless файлов без доказанного источника таблицы не восстанавливаются.

`stringtable.bin` — локализация, не таблица классов `.lrentdat`. Паспорт: [../stringtable/README.md](../stringtable/README.md).

## 6. References / GUID

- Entity GUID: 16 байт.
- Creator stamp: 20 байт при flag ≠ 0; смысл последних 4 байт на контроле `00 00 00 00` не доказан.
- На 97 успешных файлах 34974 stamp; первые 16 байт указывают на non-helper TPLE GUID: 34916 unique path, 58 Ambiguous, missing 0. Retail `Read@eCDynamicEntity` после `Read@eCEntity` вызывает `PatchWithTemplate` по этому stamp. Файл уже хранит Property Sets.
- Parent/child: список индексов сущностей после массива.
- Resource refs живут внутри Property Sets и этим паспортом как семантика не закрыты.
- Payload `eCEntityProxy` / `eCTemplateEntityProxy` измерен отдельно. См. [../proxy/README.md](../proxy/README.md).

Неоднозначный GUID этот reader не разрешает: он только читает байты.

## 7. Failure cases текущего `WorldFile.Open`

Прогон 2026-12-23 на `Formats.dll` из `1a09984`.

Пять файлов по 124 байта: `WorldFile truncated at 0x73 (need 33 byte(s), have 9; context=Skip)`.

| Файл | Offset | Diagnostic |
|---|---|---|
| `{B0AB0D87-9642-4E99-B5B4-D07BE69DD078}.lrentdat` size 6863356 | `0x68B9AC` | truncated, need 2, have 0, UInt16 |
| `{4EBE4FCF-27C6-4835-889F-A61827F963F0}.lrentdat` size 406784 | `0x634B4` | truncated, need 2, have 0, UInt16 |
| `{90976D99-1115-4C3F-A13A-A9B7D5D4B6EB}.lrentdat` size 3185001 | `0x309966` | truncated, need 6, have 3, Skip |

До hardening те же 8 файлов давали `IndexOutOfRangeException`. Причина файлов прежняя: `tableOff=0` и обрезка. Подробности обхода до hardening: [LRENTDAT_TABLELESS_GAP.md](LRENTDAT_TABLELESS_GAP.md).

7 stubs по 10 байт: `file too small`.  
3 файла без ведущего `GENOMFLE`: `old/unsupported format (need GENOMFLE)`.

## 8. Opaque / unknown

- Поля сущности между version и GUID, 4 байта после GUID, блок до имени, 32 байта после node box, F32/U8/F32 вокруг timestamp.
- Семантика большинства Property Sets.
- Происхождение пустой table[5] в `G3_Myrtana_01_Ardea_NPC_02.lrentdat`.
- Смысл creator/stamp и хвостов unwrapped SysDyn кроме измеренного walk. Faring VFX, MoraSul Lights `0x38` и StartUp SysDyn разобраны до EOF в [LRENTDAT_UNWRAPPED_GAP.md](LRENTDAT_UNWRAPPED_GAP.md).

Неизвестные байты успешного `Open` сохраняются в `Entity.Span` / `Raw`.

## 9. Tests and round-trip

Harness `tests/GenomeWorldEditor.Vortice.Formats.Tests` проверяет synthetic отказ 10-байтного stub, локальный отказ Faring VFX, MoraSul Lights и StartUp SysDyn `.lrentdat`, entityCount/GUID Faring, Lights и SysDyn, CPT Root без stamp и Ambiguous Goblin stamp. Прогон 2026-12-24: эти LRENTDAT-проверки прошли; полный harness остановился на `UnwrappedNodeFile.Read` dummy water. Локальный census: 97 успешных открытий и 18 ожидаемых отказов.

`WorldFile.Bytes` умеет переписать count/links/table и сохранить сырые span. Byte-identical round-trip в этом проходе не измерялся.

## 10. Open questions

- Где должна была лежать таблица 8 обрезанных файлов.
- Отдельный вход для `.lrentdat` без `GENOMFLE` нужен. См. [LRENTDAT_UNWRAPPED_GAP.md](LRENTDAT_UNWRAPPED_GAP.md).
- Восемь tableless слоёв внутри `Projects_compiled.pak33` совпали с loose обрезанными копиями. См. [../pak/README.md](../pak/README.md).
- Согласование skip creator 16/20 между `LrentdatExtractor` и `WorldFile` — предложение для владельца readers, код здесь не менялся.

## 11. История

- 2026-12-23: gap-отчёт по 8 отказам, commit `3d34eca`.
- 2026-12-23: ChatGPT ограничил чтения `WorldFile`; локальный повторный прогон записал новые diagnostics.
- 2026-12-23: первый паспорт `.lrentdat`.
- 2026-12-23: соседний `.lrent` измерен как property-object `gCDynamicLayer`. См. [../lrent/README.md](../lrent/README.md).
- 2026-12-23: proxy payload `.lrentdat` измерен в [../proxy/README.md](../proxy/README.md). Раскладка `.lrentdat` не пересматривалась.
- 2026-12-24: три файла без `GENOMFLE` измерены в [LRENTDAT_UNWRAPPED_GAP.md](LRENTDAT_UNWRAPPED_GAP.md). Парсер не менялся.
- 2026-12-24: Faring VFX и MoraSul Lights `0x38` пройдены до EOF. StartUp SysDyn walk остаётся открытым.
- 2026-12-24: StartUp SysDyn unwrapped `eCEntityDynamicContext` пройден до EOF, leftover 0.
- 2026-12-24: creator stamp census и retail `Read@eCDynamicEntity` / `PatchWithTemplate` записаны в [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).
- 2026-12-26: `WorldFile.TryDeleteEntityBundle` removes a Dynamic NPC bundle, including meshless Diego/Stand leftovers. См. [ENTITY_DELETE.md](ENTITY_DELETE.md).
