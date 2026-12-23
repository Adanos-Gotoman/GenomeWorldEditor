# LRENTDAT — tableless / truncated gap

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Источник файлов:** `D:\Data\Data\Projects_compiled` (только чтение)  
**Reader под проверкой:** `WorldFile.Open` в `GenomeWorldEditor.Vortice.Formats/World/WorldFile.cs`  
**Статус:** C для варианта `tableOff=0` + U16-индексы без встроенной таблицы. Семантика имён без таблицы не доказана. Парсер в этом отчёте не менялся.

Известный `.lrentdat` с встроенной `DEADBEEF`-таблицей заново не разбирался. Ниже только 8 ранее падавших GUID-файлов и контрольный рабочий образец.

## 1. Корпус отказа

Перепись `D:\Data\Data\Projects_compiled\*.lrentdat` 2026-12-23:

| Класс | Количество |
|---|---:|
| всего `.lrentdat` | 115 |
| `tableOff > 0` | 100 |
| `tableOff = 0` | 8 |
| длина `< 22` | 7 |

Все 8 файлов с `tableOff=0` — те же GUID-пути, что раньше пропускались при decompile. Именованных копий этих слоёв (`G3_...Dynamic_Objects_03.lrentdat` и аналоги) в loose `Projects_compiled` нет. В live `D:\Gothic 3\Data\Projects_compiled` этих GUID-файлов тоже нет: игровой loose-каталог сейчас не является розничным миром.

Контроль: `CPT_Quest_NPC_01.lrentdat`, SHA-256 `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557`, `tableOff=7000`, `WorldFile.Open` → 2 entities, table=414.

## 2. Общий инвариант восьми файлов

Все 8 начинаются с `GENOMFLE`, wrapper `01 00`, **int32 table offset на байте 10 равен 0**, затем `GENOMEDL` и version `0x53`.

Маркера `DEADBEEF` в этих файлах нет. `WorldFile.ReadStringTable` при offset 0 читает не `DEADBEEF`, а начало `GENOMFLE`, и возвращает **пустой массив**, не `null`. Поэтому `R.Str()` остаётся в режиме U16-индекса и не переключается на length-prefixed Latin1.

Индексы в заголовке совпадают с рабочей схемой dynamic context:

| Offset | Поле | Значение на контроле и на 8 файлах |
|---|---|---|
| 22 | version | `0x53` |
| 30 | header string | index 0 |
| 49 | prop0 name/type | index 1 / 2 |
| далее | prop1 name/type | index 3 / 4 |

На контроле таблица расшифровывает их как `eCEntityDynamicContext`, `ID:bCGuid`, `ContextBox:bCBox`. На 8 файлах те же индексы есть, строк нет.

`Projects_compiled\stringtable.bin` — отдельный GENOMFLE-файл локализации (UTF-16 реплики), не таблица классов `.lrentdat`. Соседний `_SHyb.node` имеет свою таблицу (`Root`, mesh names) и не подставляется вместо отсутствующей lrentdat-таблицы.

## 3. Точная причина каждого отказа

Первый прогон `WorldFile.Open` 2026-12-23, до bounded reads: во всех 8 случаях `System.IndexOutOfRangeException`. Причина не в `Str()` как length-prefix: таблица не `null`. Падение давал unbounded `BinCursor.U16/I32` после выхода курсора за EOF.

Повторный прогон того же дня на `Formats.dll` из `1a09984` после коммитов `3ce4095` / `5486d12`: те же 8 файлов дают `InvalidDataException` с offset. Рабочие 97 `.lrentdat` по-прежнему открываются.

| Файл | Diagnostic на `1a09984` |
|---|---|
| пять файлов по 124 байта | `WorldFile truncated at 0x73 (need 33 byte(s), have 9; context=Skip)` |
| `{B0AB0D87-9642-4E99-B5B4-D07BE69DD078}.lrentdat` | `WorldFile truncated at 0x68B9AC (need 2 byte(s), have 0; context=UInt16)` |
| `{4EBE4FCF-27C6-4835-889F-A61827F963F0}.lrentdat` | `WorldFile truncated at 0x634B4 (need 2 byte(s), have 0; context=UInt16)` |
| `{90976D99-1115-4C3F-A13A-A9B7D5D4B6EB}.lrentdat` | `WorldFile truncated at 0x309966 (need 6 byte(s), have 3; context=Skip)` |

### 3.1 Пять файлов по 124 байта — обрезка после dynamic context

После двух свойств курсор стоит на offset 115. Остаётся 9 байт: `01 00 00 80 3F 00 00 80 3F` (`u8=1`, два float `1.0`). Это хвост context (`U16` уже прочитан как `0x53` на 113). Дальше в полном файле идут ещё 24 байта context и `entityCount`. В 124-байтном файле их нет.

`WorldFile.Open` делает `U16` + `Skip(33)`. На `1a09984` этот `Skip(33)` останавливается на offset `0x73`: нужно 33 байта, в файле остаются 9.

Минимальный воспроизводимый случай: любой из пяти 124-байтных файлов. Достаточно проверить `tableOff==0`, длину 124 и отсутствие `entityCount`.

| Файл | Size | SHA-256 | Exception site |
|---|---:|---|---|
| `Nordmar\_Outdoor\G3_Nordmar_01_Outdoor_NPC_01\{4F32492E-0A06-4A93-9FF7-BA8404F88D1F}.lrentdat` | 124 | `1A99D8F32BE2F6CA6AC948B4835E1474144F82F285FAE2B7B86F96CC9D21E87B` | `ReadEntities` `I32` |
| `Varant\AlShedim_City\G3_Varant_01_AlShedim_Dynamic_Objects_01\{CF5A236D-8D44-4472-BD78-2E83A4719C76}.lrentdat` | 124 | `34411A46547B370EE10E5FF70F97FD2F3ABD8CF39D009618171AD4EE48032BAC` | `ReadEntities` `I32` |
| `Varant\MoraSul_Temple\G3_Varant_01_MoraSul_Temple_Dynamic_Objects_01\{ABC69492-2381-454A-8B93-5825E1C4E7D1}.lrentdat` | 124 | `5B9C726301A0E23E469099FA225B8DB17D2F8C8B17BF8B1E99CAD2B49F68ABC0` | `ReadEntities` `I32` |
| `Varant\MoraSul_Temple\G3_Varant_01_Outdoor_MoraSul_Temple_Dynamic_Objects_01\{42B3018A-EF8A-4A8D-8CA7-8F28937093C8}.lrentdat` | 124 | `34082177C942FC5ECCF00C8492C279C3BDAE73E11E57889A7E8D1FBC36586BA9` | `ReadEntities` `I32` |
| `Varant\_Outdoor\G3_Varant_01_Ruins_Dynamic_Objects_01\{C051A734-A680-4740-8CFA-D1CD8F243241}.lrentdat` | 124 | `76C70F9411277243E00B55CE75565F0331A863A805C5D5FA2ACB00DD68D284F5` | `ReadEntities` `I32` |

Первые два свойства 124-байтных файлов непустые по размеру, но payload пути выглядит повреждённым относительно контроля: у контроля 20-байтный `ID` начинается с ASCII, у tableless stub — с четырёх нулей и фрагмента пути со вставленным `00`. Это наблюдение RAW, не доказанная новая схема строки.

### 3.2 Три больших файла — индексная раскладка без таблицы и обрезка до конца списка сущностей

Entity layout совпадает с контролем: первая сущность `nameIdx=5`, `classes=0`, span 152..455. Дальше читаются классы, property name/type как U16, payload skip по size, терминатор `DEADC0DE`. Число пройденных `DEADC0DE` совпало с числом маркеров в файле.

Файлы обрываются внутри следующей сущности. Заявленный `entityCount` больше числа целых сущностей. Хвост не содержит `DEADBEEF`.

| Файл | Size | SHA-256 | entityCount | Целых сущностей до отказа | DEADC0DE | WorldFile site |
|---|---:|---|---:|---:|---:|---|
| `Myrtana\Montera_Outdoor\...\Dynamic_Objects_03\{B0AB0D87-9642-4E99-B5B4-D07BE69DD078}.lrentdat` | 6863356 | `EDFDA75F2A72B8C1FCEE8F86B0045F85D50D60C0CE6C9A19FC85235D280C2FBC` | 6032 | 5589 (`lastEnt=5588`) | 18160 | `PropsBodyEnd` `I32` |
| `Varant\MoraSul_Outdoor\...\Outdoor_MoraSul_NPC_01\{4EBE4FCF-27C6-4835-889F-A61827F963F0}.lrentdat` | 406784 | `24654A8A2604FD3D1697F855FABD88A1D4F556E3E4A79C81051E8A3A7759985E` | 209 | 92 (`lastEnt=91`) | 927 | `PropsBodyEnd` `Str` `U16` |
| `Varant\_Outdoor\...\Outdoor_Dynamic_Objects_02\{90976D99-1115-4C3F-A13A-A9B7D5D4B6EB}.lrentdat` | 3185001 | `49BDC8B082242E127E33E8603B0ADAC1D3A143C0834C99C8D9B2086EA18DA14E` | 3090 | 2940 (`lastEnt=2939`) | 10267 | `ReadClass` `Str` `U16` |

Хвост `90976D99` заканчивается `DEADC0DE` и пятью байтами `08 00 01 00 01` — начало следующей записи без завершения.

Имена сущностей и классов из этих трёх файлов сейчас восстановить нельзя: индексы есть, таблицы нет. Успешный structural walk до обрезки не повышает статус имён выше U.

## 4. Семь файлов по 10 байт — отдельный ожидаемый отказ

Это не входят в восьмёрку `IndexOutOfRangeException`. Все 7 имеют один SHA-256 `0021C548C98F8402975A77F92251FDE5394F8859B36E729FC2BBBF61FE9949B4` и байты `GENOMEDL` + `38 00`. `WorldFile.Open` отвергает их как `file too small` / нет `GENOMFLE`.

## 5. Что это меняет для reader

Текущий контракт `WorldFile.Open` для этих 8 файлов не выполняется:

1. `tableOff=0` нельзя трактовать как length-prefixed strings. Фактический режим `Str()` — пустая индексная таблица.
2. Reader обязан быть bounded. Обрезка должна давать Failure/Partial с offset, не `IndexOutOfRangeException`.
3. Пустые имена при пустой таблице нельзя выдавать за успешный semantic parse.
4. Подставлять `stringtable.bin` или таблицу соседнего `.node` без отдельного доказательства нельзя.

Этот отчёт parser не менял. Позднее ChatGPT ограничил чтения `WorldFile`; локальный повторный прогон подтвердил новые truncated diagnostics и сохранил Success на 97 рабочих файлах.

## 6. Проверка противоречий DEC-00R, связанных с отказом

Повторный ASCII-поиск 2026-12-23:

- `GENOMEDL` есть в editor `D:\Data\Data\Game.dll`, нет в retail `D:\Gothic 3\Game.dll` и `Engine.dll`. На отказ 8 файлов это не влияет: файлы сами содержат `GENOMEDL`.
- `GENOMETP` по-прежнему нет в `Genome.pdb`, editor/retail `Game.dll`. Для LRENTDAT gap это не требуется.
- Комментарий осей `GenomeCoords` этот отказ не объясняет.

## 7. Открытые вопросы

- Где originally хранилась таблица строк этих 8 файлов: не записалась, была отдельным sidecar, или файлы скопированы обрезанными.
- Почему payload `ID` в tableless stub отличается от контрольного ASCII layout.
- Полных копий этих 8 слоёв внутри переименованного оригинала `Projects_compiled.pak33` нет: все 8 записей совпали с loose обрезанными файлами, включая `{B0AB0D87-9642-4E99-B5B4-D07BE69DD078}.lrentdat` SHA `EDFDA75F2A72B8C1FCEE8F86B0045F85D50D60C0CE6C9A19FC85235D280C2FBC`. Листинг: [../pak/README.md](../pak/README.md).