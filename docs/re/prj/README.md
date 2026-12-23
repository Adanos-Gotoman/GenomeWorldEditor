# PRJ — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода плюс packed-вариант из переименованного оригинала `Projects_compiled.pak`. Loose контроль — 269 байт. Внутри `Projects_compiled.pak33` лежит второй compiled `.prj` на 261 байт. Статус B для общего формата не ставится: test project нет.  
**Reader эталона:** `ProjectChain.Open` читает `ActiveWorld` и список миров структурно.  
**Правило:** парсер в этом проходе не менялся. Паспорт сводит байты контроля, pak-вариант и отказы reader.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), список слоёв [../secdat/README.md](../secdat/README.md).

## 1. Scope и варианты

`.prj` — compiled project root класса `gCProject`. На контроле активный мир записан свойством `ActiveWorld`. Список секторов в `.prj` не хранится.

`.prjdat` — соседний список имён миров. На контроле это `G3_World_01` и `G3_StartUp`. Property-object `gCProject` в `.prjdat` нет.

Локальный поиск 2026-12-23:

| Путь | Size `.prj` / `.prjdat` | SHA-256 совпадает с контролем |
|---|---|---|
| `D:\Data\Data\Projects_compiled` | 269 / 58 | да |
| `D:\Gothic 3\Data\Projects_compiled` | 269 / 58 | да |
| `D:\Data\testLevel\Projects_compiled` | 269 / 58 | да |
| `D:\Data\Partial_decompildes` | 269 / 58 | да |

Повторный поиск 2026-12-23 по `D:\Data`, `D:\Gothic 3`, `D:\GWE`, Documents, Desktop и Downloads не нашёл другого compiled loose комплекта. Четыре loose-копии — один и тот же байтовый комплект. Отдельный compiled вариант лежит внутри `D:\Gothic 3\Data\Projects_compiled.pak33`, переименованного оригинала `Projects_compiled.pak`. Учебный `Study.prj` из GenomeLab в этот compiled корпус не входит. См. [PRJ-03_INDEPENDENT_VARIANTS.md](PRJ-03_INDEPENDENT_VARIANTS.md).

`ProjectChain.Open` на этих копиях возвращает `ActiveWorld=G3_World_01`. Число секторов берётся из соседнего `.wrldatasc`, не из `.prj`:

| Копия | sectors | enabled | missing `.secdat` |
|---|---:|---:|---:|
| `D:\Data\Data\Projects_compiled` | 446 | 393 | 166 |
| `D:\Gothic 3\Data\Projects_compiled` | 2 | 2 | 0 |
| `D:\Data\testLevel\Projects_compiled` | 2 | 2 | 0 |
| `D:\Data\Partial_decompildes` | 839 | 786 | 169 |

Игровой loose `Projects_compiled` сейчас совпадает с testLevel по `.wrldatasc` (109 байт), не с полным деревом `D:\Data\Data`.

## 2. Источники знаний

- `ProjectChain.Open`
- `GenomeReader.ReadObject` / `ReadProperties` как уже существующая схема property-object
- `UncompiledProject.WriteProjectDoor` копирует `.prj` / `.prjdat` без разбора
- `PlaneWorld.PatchName` заменяет ASCII `G3_World_01` в таблице строк
- DEC-00R §3.2
- ASCII `gCProject`, `ActiveWorld`, `WorkspacePtr` в `Genome.pdb`, editor `Game.dll` и retail `Game.dll`
- Локальный прогон 2026-12-23 на Debug `Formats.dll` 303104 байт

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/Projects.prj` | 269 | `D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D` | `gCProject`, tableOff=84, `ActiveWorld=G3_World_01` |
| `Projects_compiled/Projects.prjdat` | 58 | `7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66` | tableOff=24, миры `G3_World_01`, `G3_StartUp` |
| `GAME/Data/Projects_compiled/Projects.prj` | 269 | `D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D` | byte-identical контроль |
| `GAME/Data/Projects_compiled/Projects.prjdat` | 58 | `7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66` | byte-identical контроль |
| `GAME/Data/Projects_compiled.pak33::Projects.prj` | 261 | `9AAA11B69B31019DF28339F85AA7147EF2DC94471F5CA986A79D01503984EAA0` | `gCProject`, tableOff=84, `ActiveWorld=G3_World_01`; тип `Worlds` без `__ptr64` |
| `GAME/Data/Projects_compiled.pak33::Projects.prjdat` | 58 | `7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66` | byte-identical контроль |

## 4. Структура контрольного `.prj`

Контроль: `D:\Data\Data\Projects_compiled\Projects.prj`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=84 | измерение контроля |
| 14 | 2 | U16 | `1` | C |
| 16 | 1 | U8 | `1` | C |
| 17 | 2 | U16 | `1` | C |
| 19 | 1 | U8 | `1` | C |
| 20 | 2 | имя класса | индекс `0` = `gCProject` | измерение контроля |
| 22 | 2 | U16 | `1` | C |
| 24 | 1 | U8 | `0` | C |
| 25 | 2 | object version | `0x53` | C |
| 27 | 2 | property system | `0x53` | C |
| 29 | 4 | размер тела | `51` | измерение контроля |
| 33 | 2 | property list version | `0x1E` | C |
| 35 | 4 | propertyCount | `4` | измерение контроля |
| 39 | 10 | `WorkspacePtr` `bTPOSmartPtr<class gCWorkspace>` size 0 | пустой payload | измерение контроля; смысл пустого указателя C |
| 49 | 10 | `Worlds` `bTRefPtrArray<class bCPropertyObjectBase * __ptr64>` size 0 | пустой payload | измерение контроля; список миров лежит в `.prjdat` |
| 59 | 12 | `ActiveWorld` `bCString` size 2 | индекс `7` = `G3_World_01` | измерение контроля |
| 71 | 11 | `IsPersistable` `bool` size 1 | `01` | измерение контроля |
| 82 | 2 | хвост после свойств | `01 00` | C |
| 84 | … | таблица `DEADBEEF` до EOF | 10 строк | измерение контроля |

Таблица контроля: `[0] gCProject`, `[1] WorkspacePtr`, `[2] bTPOSmartPtr<class gCWorkspace>`, `[3] Worlds`, `[4] bTRefPtrArray<class bCPropertyObjectBase * __ptr64>`, `[5] ActiveWorld`, `[6] bCString`, `[7] G3_World_01`, `[8] IsPersistable`, `[9] bool`.

Pak-вариант 261 байт совпадает с контролем по wrapper, tableOff, свойствам и `ActiveWorld`. Единственное измеренное отличие — строка типа `Worlds`: pak хранит `bTRefPtrArray<class bCPropertyObjectBase *>`, loose хранит `bTRefPtrArray<class bCPropertyObjectBase * __ptr64>`. Это даёт разницу 8 байт.

Каркас совпадает с порядком чтения `GenomeReader.ReadObject`: class index, version `0x53`, property system `0x53`, size, затем записи `name/type/ver/size/payload`. Отдельного вызова `GenomeReader` на `.prj` в GWE нет.

## 5. Структура контрольного `.prjdat`

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=24 | измерение контроля |
| 14 | 2 | U16 | `1` | C |
| 16 | 4 | count | `2` | измерение контроля |
| 20 | 2 | индекс мира | `0` = `G3_World_01` | измерение контроля |
| 22 | 2 | индекс мира | `1` = `G3_StartUp` | измерение контроля |
| 24 | … | таблица `DEADBEEF` до EOF | 2 строки | измерение контроля |

## 6. String tables и remapping

Оба файла хранят имена как U16-индексы во внешнюю GENOMFLE-таблицу. Текущий `ProjectChain.Open` читает эту таблицу структурно: `.prjdat` даёт список миров, `.prj` даёт `ActiveWorld`.

## 7. References / GUID

GUID в контрольных `.prj` / `.prjdat` нет. Связь с миром — имя каталога `ActiveWorld`. Связь со списком секторов — `{ActiveWorld}/{ActiveWorld}.wrldatasc`.

## 8. Failure cases текущего reader

`ProjectChain.Open` на временных копиях:

| Случай | Результат |
|---|---|
| нет соседнего `.prjdat` | `FileNotFoundException`: `prjdat not found beside the prj` |
| `.prj` обрезан до 20 байт | отказ structural reader |
| валидная пара без каталога мира | `FileNotFoundException`: `sector list not found` |
| pak `.prj` 261 байт + pak `.prjdat` + pak `.wrldatasc` | `ActiveWorld=G3_World_01`, 446 секторов |

После `3c45aa9` reader проверяет `GENOMFLE`, класс `gCProject` и свойство `ActiveWorld`. Неподдержанный вариант падает явно.

## 9. Opaque / unknown

- Смысл байт property-object header кроме измеренных значений.
- Почему `WorkspacePtr` и `Worlds` на compiled контроле имеют size 0.
- Раскладка `.wrl` / `.wrldat`.
- Смысл суффикса `__ptr64` в loose типе `Worlds`.

## 10. Tests and round-trip

Отдельного test project нет. Локальный прогон: 4 успешных `ProjectChain.Open` на одинаковых loose `.prj`, открытие pak-варианта 261 байт и отказы на временных копиях.

Отдельного writer `.prj` нет. `UncompiledProject` копирует файлы. `PlaneWorld.PatchName` меняет ASCII имени мира в таблице. Round-trip property-object не измерялся.

## 11. Open questions

- Как editor/runtime читает пустые `WorkspacePtr` и `Worlds` в compiled `.prj`.
- Паспорта `.wrl` / `.wrldat` / `.wrldatasc`.
- Есть ли ещё compiled варианты `.prj` кроме loose 269 и pak 261. Поиск PRJ-03 другого compiled комплекта не нашёл; учебный GenomeLab fixture имеет другую раскладку.

## 12. История

- 2026-12-23: найден один уникальный комплект `.prj` / `.prjdat`, паспорт первого прохода.
- 2026-12-23: внутри `Projects_compiled.pak33` измерен второй compiled `.prj` на 261 байт. Живое имя тома — переименованный оригинал `Projects_compiled.pak`.
- 2026-12-23: DEC-04-PRJ-03 повторил поиск loose копий и просканировал открытые PAK. Нового compiled варианта нет. Учебный `Study.prj` отвергнут текущим reader. См. [PRJ-03_INDEPENDENT_VARIANTS.md](PRJ-03_INDEPENDENT_VARIANTS.md).
