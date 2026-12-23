# PRJ — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. На машине найден один уникальный комплект `Projects.prj` / `Projects.prjdat`. Раскладка этого контроля измерена. Статус B для общего формата не ставится: независимого второго варианта нет, test project нет.  
**Reader эталона:** отдельного property decoder нет. Цепочку мира открывает `ProjectChain.Open`.  
**Правило:** эвристика `ProjectChain` заново не переписывалась. Паспорт сводит байты контроля, соседние копии и отказы reader.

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

Других `.prj` / `.prjdat` под `D:\Data`, `D:\Gothic 3` и `D:\GWE` нет. Четыре копии — один и тот же байтовый комплект.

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

Оба файла хранят имена как U16-индексы во внешнюю GENOMFLE-таблицу. `ProjectChain` таблицу не читает: он собирает печатные Latin1-строки из `.prjdat` и оставляет последнее имя, которое встречается как подстрока в сырых байтах `.prj`.

На контроле эвристика даёт тот же `G3_World_01`, что и свойство `ActiveWorld`. Совпадение держится на том, что имя мира лежит печатной строкой в таблице `.prj`.

## 7. References / GUID

GUID в контрольных `.prj` / `.prjdat` нет. Связь с миром — имя каталога `ActiveWorld`. Связь со списком секторов — `{ActiveWorld}/{ActiveWorld}.wrldatasc`.

## 8. Failure cases текущего reader

`ProjectChain.Open` на временных копиях:

| Случай | Результат |
|---|---|
| нет соседнего `.prjdat` | `FileNotFoundException`: `prjdat not found beside the prj` |
| `.prj` обрезан до 20 байт | `InvalidDataException`: `prj does not name a world from prjdat` |
| в таблице `.prj` имя мира заменено на `G3_World_XX` | та же ошибка про имя мира |
| валидная пара без каталога мира | `FileNotFoundException`: `sector list not found` |

Reader не проверяет `GENOMFLE`, класс `gCProject` и свойство `ActiveWorld`. Обрезанный файл падает только когда печатное имя мира больше не находится.

## 9. Opaque / unknown

- Смысл байт property-object header кроме измеренных значений.
- Почему `WorkspacePtr` и `Worlds` на compiled контроле имеют size 0.
- Есть ли другой вариант `.prj` вне найденных четырёх копий.
- Раскладка `.wrl` / `.wrldat`.
- Розничные копии внутри pak.

## 10. Tests and round-trip

Отдельного test project нет. Локальный прогон: 4 успешных `ProjectChain.Open` на одинаковых `.prj` и 4 отказа на временных копиях.

Отдельного writer `.prj` нет. `UncompiledProject` копирует файлы. `PlaneWorld.PatchName` меняет ASCII имени мира в таблице. Round-trip property-object не измерялся.

## 11. Open questions

- Как editor/runtime читает пустые `WorkspacePtr` и `Worlds` в compiled `.prj`.
- Нужен ли отдельный decoder вместо строковой эвристики `ProjectChain`.
- Паспорта `.wrl` / `.wrldat` / `.wrldatasc`.
- Розничные копии внутри pak.

## 12. История

- 2026-12-23: найден один уникальный комплект `.prj` / `.prjdat`, паспорт первого прохода.
