# WRL — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода для `.wrl` / `.wrldat` / `.wrldatasc`. Раскладка локальных контролей измерена. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder `.wrl` / `.wrldat` нет. `.wrldatasc` читает `ProjectChain.Open` как текст.  
**Правило:** известный текстовый разбор `ProjectChain` заново не переписывался. Паспорт сводит байты контролей, варианты и отказы.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), проект [../prj/README.md](../prj/README.md), папка `Ini` [../ini/README.md](../ini/README.md).

## 1. Scope и варианты

`.wrl` — заголовок мира класса `gCWorld`. На compiled контроле единственное свойство `IsPersistable=true`. Имя мира в compiled `.wrl` не хранится.

`.wrldat` — путь к соседнему `.wrldatasc`.

`.wrldatasc` — текстовый список секторов и флагов `true`/`false`. Это не payload сущностей и не ContextBox.

Локальный поиск 2026-12-23 под `D:\Data`, `D:\Gothic 3` и `D:\GWE`:

| Расширение | Count | Варианты |
|---|---:|---|
| `.wrl` | 5 | 3 одинаковых `G3_World_01.wrl` 91 байт; 2 одинаковых `G3_StartUp.wrl` 94 байта |
| `.wrldat` | 5 | 3 одинаковых compiled `G3_World_01.wrldat` 86 байт; 2 одинаковых `G3_StartUp.wrldat` 50 байт; 1 `Partial_decompildes` 85 байт |
| `.wrldatasc` | 7+2 игровых | compiled world/startup, testLevel, Partial, два `Ini\*_local.wrldatasc` |

`D:\GWE` этих файлов не содержит. Игровой `G3_World_01.wrl` / `.wrldat` совпадает с `D:\Data\Data`. Игровой `G3_World_01.wrldatasc` совпадает с testLevel (109 байт).

## 2. Источники знаний

- `ProjectChain.Open` текстовый разбор `.wrldatasc`
- `SectorStamp.Include`
- `PlaneWorld.WriteWrldat`, `UncompiledProject.WriteWrldat`, `WorldCompile.WriteWrldat`
- `GenomeReader.ReadObject` как уже существующая схема property-object
- DEC-00R §3.2
- ASCII `gCWorld`, `.wrldatasc`, `Sector.List` в retail `Game.dll`, editor `Game.dll` и `Genome.exe`
- Локальные измерения 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/G3_World_01.wrl` | 91 | `DA352D050CE5C1B67954010D743BA4F8F6A2B4F4043F08C81C8D9480511892C2` | GENOMFLE `gCWorld`, tableOff=52 |
| `Projects_compiled/G3_World_01/G3_World_01.wrldat` | 86 | `C64570F7B176B2066EDBF027D57617F6B0C0A3689ABF1215552054761110BD8D` | GENOMFLE tableOff=18, путь на `.wrldatasc` |
| `Projects_compiled/G3_World_01/G3_World_01.wrldatasc` | 18672 | `FF675780D706F8E46281EDCF14201882269797E59BC842A1EADC7F2A2477D4FB` | 446 секторов, 393 `true` |
| `Projects_compiled/G3_StartUp/G3_StartUp.wrl` | 94 | `580BFEE8F860BA0CEBE3D13E84CAAE6884B420E0778A29E3AD56F79B42870805` | без GENOMFLE, `gCWorld` |
| `Projects_compiled/G3_StartUp/G3_StartUp.wrldat` | 50 | `F56F4AD9C9A2A81A4235DADB7E39C92786FBC12984D549E6A227766D17FD8E81` | без GENOMFLE |
| `Projects_compiled/G3_StartUp/G3_StartUp.wrldatasc` | 127 | `226CAEB43728D5175E41AFA9D2F3834A4B394F92FF526F490CE1BFE756E715A2` | один сектор SysDyn |
| `Ini/G3_World_01_local.wrldatasc` | 18547 | `8809D219627B1AA8BB70F5DB26976FD4FA455B591BBA7E016A948D0B39CA4F7E` | только `[Sector.List]`, все 446 `true` |
| `D:\Data\testLevel\Projects_compiled\G3_World_01\G3_World_01.wrldatasc` | 109 | `97E9A77EFFBA00155557DD8C221AB6E23F66C460133A23EFAF529D053D9FB4B8` | SysDyn + `testLevel01` |
| `D:\Data\Partial_decompildes\G3_World_01\G3_World_01.wrldat` | 85 | `C63401CD8CE3E550725083BF47F60A3CD7BC0069D2AE958A664F1EA70077458B` | путь `/Data/Projests_Partial/...` |

## 4. Структура compiled `.wrl`

Контроль: `G3_World_01.wrl`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=52 | измерение контроля |
| 14 | 2 | U16 | `1` | C |
| 16 | 1 | U8 | `1` | C |
| 17 | 2 | U16 | `1` | C |
| 19 | 1 | U8 | `1` | C |
| 20 | 2 | имя класса | индекс `0` = `gCWorld` | измерение контроля |
| 22 | 2 | U16 | `1` | C |
| 24 | 1 | U8 | `0` | C |
| 25 | 2 | object version | `0x53` | C |
| 27 | 2 | property system | `0x53` | C |
| 29 | 4 | размер тела | `19` | измерение контроля |
| 33 | 2 | property list version | `0x1E` | C |
| 35 | 4 | propertyCount | `1` | измерение контроля |
| 39 | 11 | `IsPersistable` `bool` size 1 | `01` | измерение контроля |
| 50 | 2 | хвост после свойств | `01 00` | C |
| 52 | … | таблица `DEADBEEF` до EOF | `[0] gCWorld`, `[1] IsPersistable`, `[2] bool` | измерение контроля |

Каркас совпадает с `GenomeReader.ReadObject`. Отдельного вызова `GenomeReader` на `.wrl` в GWE нет. `PlaneWorld` копирует retail `.wrl` без разбора.

## 5. Структура `G3_StartUp.wrl`

Файл без `GENOMFLE`. Имена записаны length-prefixed Latin1.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 2 | U16 | `1` | C |
| 2 | 1 | U8 | `1` | C |
| 3 | 2 | U16 | `1` | C |
| 5 | 1 | U8 | `1` | C |
| 6 | 2+7 | имя класса | `gCWorld` | измерение контроля |
| 15 | 2 | U16 | `1` | C |
| 17 | 1 | U8 | `0` | C |
| 18 | 2 | object version | `0x01` | C |
| 20 | 2 | property system | `0x01` | C |
| 22 | 4 | размер тела | `68` | измерение контроля |
| 26 | 2+10 | имя объекта | `G3_StartUp` | измерение контроля |
| 38 | 20 | область после имени | `7A 55 28 E7 … 07 00` | R |
| 58 | 2 | property list version | `0x1E` | C |
| 60 | 4 | propertyCount | `1` | измерение контроля |
| 64 | … | `IsPersistable` `bool` size 1 | `01` | измерение контроля |
| 92 | 2 | хвост | `01 00` | C |

При property system `0x01` схема `GenomeReader` читает имя объекта и пропускает 20 байт. Смысл этих 20 байт на этом проходе не доказан.

## 6. Структура `.wrldat`

Compiled контроль `G3_World_01.wrldat`:

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=18 | измерение контроля |
| 14 | 4 | U32 | `0x24` | C |
| 18 | … | таблица `DEADBEEF` до EOF | 1 строка `/Data/Projects_compiled/G3_World_01/G3_World_01.wrldatasc` | измерение контроля |

Повторная сборка тем же каркасом, что пишут `PlaneWorld` / `UncompiledProject` / `WorldCompile`, дала byte-identical 86 байт контроля.

`G3_StartUp.wrldat` без `GENOMFLE`:

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 2 | U16 | `0x24` | C |
| 2 | 2 | длина пути | `46` | измерение контроля |
| 4 | 46 | путь | `/Data/Projects/G3_StartUp/G3_StartUp.wrldatasc` | измерение контроля |

`Partial_decompildes` хранит путь `/Data/Projests_Partial/G3_World_01/G3_World_01.wrldatasc`. Написание `Projests` измерено в самом файле.

## 7. Структура `.wrldatasc`

Все найденные файлы — UTF-8 без BOM, строки CRLF.

Compiled контроль `G3_World_01.wrldatasc`:

- `[Common]`
- `SaveGameName`
- `[Sector.List]`
- 446 строк `имя=true/false`: 393 `true`, 53 `false`
- два комментария: `;G3_Saturas_Maps=true`, `;G3_World_MapCaves=true`

`ProjectChain` пропускает пустые строки, `;` и `[...]`, берёт `имя=true/false`. На контроле это даёт 446 секторов и 393 включённых.

Другие варианты:

| Файл | Отличие |
|---|---|
| `G3_StartUp.wrldatasc` | комментарий `;Insert here all available sectors`, один сектор SysDyn |
| `Ini\G3_World_01_local.wrldatasc` | нет `[Common]` / `SaveGameName`; те же 446 имён, все `true` |
| testLevel / игровой compiled | SysDyn + `testLevel01`, оба `true` |
| `Partial_decompildes` | 839 имён, из них 390 `C300_*` |

На `D:\Data\Data\Projects_compiled\G3_World_01` 166 имён из `.wrldatasc` не имеют `.secdat`. 16 `.secdat` не входят в список, среди них `G3_Saturas_Maps` и `G3_World_MapCaves`, которые в compiled списке стоят комментариями.

## 8. String tables и remapping

Compiled `.wrl` хранит имена класса и свойства как U16-индексы. `G3_StartUp.wrl` хранит length-prefixed строки. Compiled `.wrldat` хранит путь как единственную строку таблицы. `.wrldatasc` таблицы не имеет.

## 9. References / GUID

Связь мира со списком секторов — путь внутри `.wrldat`. `ProjectChain` этот путь не читает: он строит `{ActiveWorld}/{ActiveWorld}.wrldatasc` от каталога `.prj`.

## 10. Failure cases текущих readers

- Отдельного reader `.wrl` / `.wrldat` нет.
- `ProjectChain.Open` требует существующий `{ActiveWorld}.wrldatasc`. На временной копии без каталога мира отказ: `sector list not found`.
- `SectorStamp.Include` отвергает UTF-16 BOM и файл без `[Sector.List]`.

## 11. Opaque / unknown

- Смысл U32/U16 `0x24` в `.wrldat`.
- 20 байт после имени объекта в `G3_StartUp.wrl`.
- Почему compiled и StartUp `.wrl` имеют разные object/property system versions.
- `G3_World_01.wrl` / `.wrldat` / `.wrldatasc` внутри переименованного оригинала `Projects_compiled.pak33` совпали с loose контролем. См. [../pak/README.md](../pak/README.md).

## 12. Tests and round-trip

Отдельного test project нет. Локальный прогон: разбор контролей и текстовый census `.wrldatasc`.

Compiled `.wrldat` совпал с текущим writer GWE. `.wrl` writer в этом проходе не измерялся. `WorldCompile.StripGridLines` удаляет строки `C300_*` из `.wrldatasc`.

## 13. Open questions

- Читает ли runtime путь из `.wrldat` или собирает его из имени мира.
- Зачем editor держит `Ini\*_local.wrldatasc` отдельно от compiled списка.
- Байт после `1B 00` в соседнем `.sec` совпал с compiled `false`/`true` на секторах, у которых файл есть, и не совпал с `Ini\*_local.wrldatasc`. См. [../sec/README.md](../sec/README.md).

## 14. История

- 2026-12-23: census локальных `.wrl` / `.wrldat` / `.wrldatasc`, паспорт первого прохода.
- 2026-12-23: внутри `Projects_compiled.pak33` найдены те же два `.wrl`; контроли совпали с loose.
