# LRGEODAT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. Раскладка рабочего wrapped `.lrgeodat` на 2409 локальных файлах имеет статус B. Статус A не ставится: нет test project.  
**Reader эталона:** единого reader нет. ContextBox читают `SectorDoor.TryRead`, `WorldProxyImportService.TryReadContextBox` и `SectorSaveService.FindContextBox`.  
**Правило:** известный поиск ContextBox заново не разбирался. Паспорт сводит offsets, корпус и failure cases.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), список слоёв [../secdat/README.md](../secdat/README.md). Соседний `.lrgeo` — короткий заголовок слоя `gCGeometryLayer`, не эта коробка. См. [../lrgeo/README.md](../lrgeo/README.md).

## 1. Scope и варианты

`.lrgeodat` — spatial context одного слоя. На рабочем корпусе класс `eCGeometrySpatialContext`, свойства `ID:bCGuid` и `ContextBox:bCBox`. Список сущностей здесь не хранится.

Наблюдавшиеся варианты loose `D:\Data\Data\Projects_compiled` (2432 файла):

| Вариант | Count | `SectorDoor.TryRead` |
|---|---:|---|
| `GENOMFLE` + таблица до EOF, конечный ContextBox | 2297 | finite door |
| `GENOMFLE` + таблица до EOF, бесконечный ContextBox | 111 | `null` |
| `GENOMFLE` + таблица до EOF, нулевой ContextBox | 1 | `null` |
| `GENOMFLE`, `tableOff=0`, size 107 | 8 | `null` |
| без `GENOMFLE`, property-object `eCGeometrySpatialContext` | 15 | `null` |

Суффиксы: 2177 `*_CStat`, 210 `*_SHyb`, 20 `*_Spat`, 17 `*_SpG`, 8 GUID-имён.

Соседний `.lrgeo`: 2424 файла. 2409 `GENOMFLE`, из них 2405 size 264. 15 файлов без `GENOMFLE`. Ни один `.lrgeo` не содержит строк `ContextBox` / `HybridContext`. Раскладка: [../lrgeo/README.md](../lrgeo/README.md).

## 2. Источники знаний

- `SectorDoor.TryRead`, `WorldProxyImportService.TryReadContextBox`, `SectorSaveService.FindContextBox`
- `SectorStamp.TryDoorCopies` / `PatchDoor`
- DEC-00R §3.2
- `gwe_landscape_changelog.txt`: DOOR-01 / DOOR-02
- Локальный прогон 2026-12-23 на Debug `Formats.dll` 303104 байт

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.lrgeodat` | 197 | `BA62797333DECE9B440768311342BD83BAC665162E221E52EE3C9C69170F00E6` | конечная дверь, tableOff=131 |
| `Projects_compiled/G3_World_01/Myrtana/Ardea_City/G3_Myrtana_01_Ardea_NPC_01/G3_Myrtana_01_Ardea_NPC_01_SHyb.lrgeodat` | 197 | `07E7AF1EEDF94E3C368FA768860CD673991136BC59E44652347B7C481C088FCC` | конечная дверь SHyb |
| `Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/G3_World_01_x-105000y0z-35000_CStat.lrgeodat` | 197 | `A41BB198A77498EBDB0A428F0776F863FAB23FD5D1E5019D6D6EC820CA169BD6` | бесконечный ContextBox; 67 одинаковых копий |
| `Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}_Spat.lrgeodat` | 197 | `F77126E0561563968C3A29809C80043D541476A468B08594059AFDD4BD4AAC29` | нулевой ContextBox, второй копии нет |
| `Projects_compiled/G3_World_01/Myrtana/Vangard_City/G3_Myrtana_01_Vangard_Levelmesh_01/{4480D80B-1874-43A3-A14D-9E1EFF4D7916}.lrgeodat` | 107 | `F8A8B86BCA016701B3B1E674C1175B16640F7DCD26BFC396D6E3ADA40A4F463B` | `tableOff=0` |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX_Spat.lrgeodat` | 209 | `89EFECB7D21DD669F0B8D160785891FE22699FB489CC899F0C1625961910A59D` | без `GENOMFLE` |
| `Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.lrgeo` | 264 | `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76` | соседний `.lrgeo` |

## 4. Структура рабочего wrapped файла

Контроль: `G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.lrgeodat`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=131 | B |
| 14 | … | property-object header | `01 00 01 01 …` | B для размера каркаса; часть байт R |
| далее | 2 | имя класса | `eCGeometrySpatialContext` | B |
| далее | … | version / size / propSys | | C |
| далее | 4 | propertyCount | 2 | B |
| далее | … | `ID` `bCGuid` size 20 | | B для границ; payload R |
| 75 | 4 | size `0x18` | 24 | B |
| 79 | 24 | ContextBox min/max | east, altitude, north | B |
| 103 | 4 | маркер второй копии | на контроле `53 00 01 01` | B для наличия; значение маркера не одно |
| 107 | 24 | вторая копия ContextBox | совпадает с первой | B |
| 131 | … | таблица `DEADBEEF` до EOF | 5 строк | B |

Таблица контроля: `[0] eCGeometrySpatialContext`, `[1] ID`, `[2] bCGuid`, `[3] ContextBox`, `[4] bCBox`.

Шесть float: `minEast, minUp, minNorth, maxEast, maxUp, maxNorth`. Единицы — сантиметры файла.

На 2409 wrapped файлах оба свойства есть, `tableOff=131`, size 197. `ID` на этих файлах не выглядит печатным ASCII.

## 5. String tables и remapping

Рабочий файл хранит имена класса и свойств как U16-индексы во внешнюю GENOMFLE-таблицу. Строки `HybridContext` на 2432 `.lrgeodat` нет.

## 6. References / GUID

`ID` занимает 20 байт. Смысл payload на этом корпусе не доказан.

Конечный ContextBox — дверь слоя. `SectorDoor` отвергает бесконечные, нулевые и слишком тонкие коробки (`max-min <= 1` по east/north).

## 7. Вторая копия ContextBox

На 2408 из 2409 wrapped файлов 24 байта коробки повторяются. Префикс второй копии:

| Префикс | Count | Где |
|---|---:|---|
| `53 00 01 00` | 2198 | все 2177 `*_CStat`, 17 `*_Spat`, 4 wrapped `*_SpG` |
| `53 00 01 01` | 202 | часть `*_SHyb` |
| `53 00 00 01` | 8 | часть `*_SHyb` |
| второй копии нет | 1 | SysDyn `_Spat`, нулевая коробка |

До коммита `fe7b7da` `SectorStamp.TryDoorCopies` / `PatchDoor` искали только `18 00 00 00` и `53 00 01 01`. На `*_CStat` вторая копия имеет префикс `53 00 01 00`, а на части `*_SHyb` — `53 00 00 01`. Коммит `fe7b7da` добавил распознавание всех трёх наблюдавшихся префиксов второй копии (`53 00 01 00`, `53 00 01 01`, `53 00 00 01`) в обоих путях чтения/записи. Локальная регрессия на реальных файлах ещё не выполнена.

## 8. Failure cases текущих readers

`SectorDoor.TryRead` на 2432 файлах: 2297 finite door, 135 `null`.

| Причина `null` | Count |
|---|---:|
| бесконечный ContextBox (`±FLT_MAX`) | 111 |
| нулевой ContextBox | 1 |
| `tableOff=0` | 8 |
| нет `GENOMFLE` | 15 |

Из 2177 `*_CStat` конечная дверь есть у 2111. Из 210 `*_SHyb` — у 182.

8 GUID-файлов по 107 байт совпадают с ранее отмеченными `tableOff=0`. Два ocean GUID имеют одинаковый SHA-256 `04462B96712A23CCFFEED78B185ADEFC506D9EE04C24A4726EF8B1ED55A47721`.

15 файлов без `GENOMFLE` начинаются с `01 00 01 01` и length-prefixed `eCGeometrySpatialContext`. Текущие readers требуют `GENOMFLE` и возвращают `null`.

## 9. Opaque / unknown

- Полный property-object header до имени класса.
- Payload `ID`.
- Смысл байта после `53 00` во второй копии.
- Раскладка 8 файлов `tableOff=0` и 15 файлов без `GENOMFLE`.
- Раскладка `.lrgeo` вынесена в [../lrgeo/README.md](../lrgeo/README.md).
- Утверждение, что игровые триггеры чуть больше ContextBox: в файле отдельной большей коробки нет; игровой runtime в этом проходе не измерялся.

## 10. Tests and round-trip

Отдельного test project нет. Локальный прогон: 2297 finite `SectorDoor` и 135 `null`.

Отдельного writer целого `.lrgeodat` нет. `PatchDoor` переписывает найденные копии коробки. Round-trip корпуса не измерялся.

## 11. Open questions

- Почему 111 wrapped файлов держат бесконечный ContextBox.
- Почему 8 GUID-файлов имеют `tableOff=0`.
- Нужен ли `PatchDoor` для префиксов `53 00 01 00` и `53 00 00 01`.
- `Projects_compiled.pak33` содержит 2432 `.lrgeodat`; контроль Montera SHyb совпал с loose. См. [../pak/README.md](../pak/README.md).

## 12. История

- 2026-12-23: census 2432 `.lrgeodat` / 2424 `.lrgeo`, паспорт первого прохода.
- 2026-12-23: паспорт соседнего `.lrgeo` записан в [../lrgeo/README.md](../lrgeo/README.md).
