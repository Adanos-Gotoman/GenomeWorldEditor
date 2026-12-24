# WKS — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. На машине найден один `.wks`: `Workspace\Data.wks`. Раскладка этого контроля измерена. Статус B для общего формата не ставится: второго образца нет, test project нет.  
**Reader эталона:** отдельного decoder нет.  
**Правило:** `Data.wksdat` описан отдельно. `Database.db` / `Database.dbdat` описаны отдельно.

Связанные документы: проект [../prj/README.md](../prj/README.md), список workspace [../wksdat/README.md](../wksdat/README.md), база шаблонов [../db/README.md](../db/README.md), skilladmin [../skilladmin/README.md](../skilladmin/README.md).

## 1. Scope и варианты

`.wks` — workspace редактора класса `gCWorkspace`. На контроле активный проект `Projects`, активная база `Database`. Compiled world chain `.prj` → `.wrl` этот файл не читает.

Локальный поиск 2026-12-23:

| Корень | `.wks` |
|---|---:|
| `D:\Data` | 1: `D:\Data\Data\Workspace\Data.wks` |
| `D:\Gothic 3` loose | 0 |
| `D:\Gothic 3\Data\Workspace.pak` | 1: `Data.wks` |
| `D:\GWE` | 0 |

Рядом в том же каталоге лежат `Data.wksdat` (30), `Database.db` (230), `Database.dbdat` (5793) и `skilladmin.txt`. Других loose `.wksdat` / `.db` / `.dbdat` под `D:\Data` и `D:\Gothic 3` нет. В `Workspace.pak` те же имена есть; `Data.wks` и `Data.wksdat` совпали с loose, `Database.db` 222 и `Database.dbdat` 5771 отличаются.

## 2. Источники знаний

- DEC-00R: `.wks` без `GENOMFLE`, класс `gCWorkspace`
- `GenomeReader.ReadObject` как схема unwrapped property-object
- ASCII `gCWorkspace`, `ActiveProject`, `ActiveDatabase` в retail `Game.dll`, editor `Game.dll`, `Genome.exe` и `Genome.pdb`
- Локальное измерение 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. В `GenomeWorldEditor.Vortice.Formats` обращений к `.wks` нет.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Workspace/Data.wks` | 298 | `526B9E4FADEE93AB41DF7AFD730266818147F6B804C2346BA6823387ADA3FB70` | без GENOMFLE, `gCWorkspace` |
| `Workspace/Data.wksdat` | 30 | `352BBC34F08FA821E0DCD415A9E6F1CBA677E4137E54069D13AA11400661976D` | сосед, паспорт [../wksdat/README.md](../wksdat/README.md) |
| `Workspace/Database.db` | 230 | `64D571E55D9E795827FA58D1CA50E464063E20974E00738B56F544ED93D78684` | сосед, GENOMFLE `gCDatabase` |
| `Workspace/Database.dbdat` | 5793 | `CDA034811D48CCCEB7A5B4B6876ADE57E4A2A146B85407472CE663302AC4F029` | сосед, GENOMFLE, строки template headers |
| `GAME/Data/Workspace.pak::Database.db` | 222 | `560988EC024F32389D60D4F36D7CC21BE0ED8EAEBA51F8E94EC1757D1822C993` | pak variant, тип `TemplateLayers` без `__ptr64` |
| `GAME/Data/Workspace.pak::Database.dbdat` | 5771 | `CC83E6D6737362AEC8D5CB8013978739F6D496D5B2CAB2408FEC057C5E05C253` | pak variant, 324 header без `World_Spawn_Points` |

## 4. Структура контрольного `.wks`

Контроль: `D:\Data\Data\Workspace\Data.wks`. Файл без `GENOMFLE`. Имена записаны length-prefixed Latin1. Размер тела `268` от offset 30 до EOF.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 2 | U16 | `1` | C |
| 2 | 1 | U8 | `1` | C |
| 3 | 2 | U16 | `1` | C |
| 5 | 1 | U8 | `1` | C |
| 6 | 2+11 | имя класса | `gCWorkspace` | измерение контроля |
| 19 | 2 | U16 | `1` | C |
| 21 | 1 | U8 | `0` | C |
| 22 | 2 | object version | `0x01` | C |
| 24 | 2 | property system | `0x01` | C |
| 26 | 4 | размер тела | `268` | измерение контроля |
| 30 | 2+4 | имя объекта | `Data` | измерение контроля |
| 36 | 20 | область после имени | `D8 05 B1 B9 … 01 00` | R |
| 56 | 2 | property list version | `0x1E` | C |
| 58 | 4 | propertyCount | `5` | измерение контроля |
| 62 | … | `Projects` `bTRefPtrArray<class bCPropertyObjectBase *>` size 0 | пустой payload | измерение контроля |
| 123 | … | `Databases` тот же тип массива size 0 | пустой payload | измерение контроля |
| 185 | … | `ActiveProject` `bCString` size 10 | `Projects` | измерение контроля |
| 226 | … | `ActiveDatabase` `bCString` size 10 | `Database` | измерение контроля |
| 268 | … | `IsPersistable` `bool` size 1 | `01` | измерение контроля |
| 296 | 2 | хвост | `01 00` | C |

При property system `0x01` схема `GenomeReader` читает имя объекта и пропускает 20 байт. Смысл этих 20 байт на этом проходе не доказан.

Тип массива на контроле записан без `__ptr64`. В compiled `Projects.prj` тот же вид массива содержит `__ptr64`.

`bCString` payload: U16 длина `8` и ASCII `Projects` / `Database`.

## 5. String tables и remapping

Таблицы `DEADBEEF` нет. Все имена лежат в самом файле.

## 6. References / GUID

`ActiveProject=Projects` совпадает со stem `Projects.prj`. `ActiveDatabase=Database` совпадает со stem `Database.db`. Пустые массивы `Projects` и `Databases` на контроле полезной нагрузки не несут.

## 7. Соседний `Data.wksdat`

30 байт, без `GENOMFLE`. Раскладка контроля: `U16 1`, два `U32 1`, затем length-prefixed `Database` и `Projects`. Pak-копия совпала с loose. Подробности: [../wksdat/README.md](../wksdat/README.md).

## 8. Failure cases

Отдельного reader нет. GWE открывает мир через `Projects.prj`, не через `Data.wks`.

## 9. Opaque / unknown

- Смысл 20 байт после имени объекта.
- Почему массивы `Projects` и `Databases` имеют size 0.
- `.wks` внутри `Workspace.pak` совпал с loose контролем. См. [../pak/README.md](../pak/README.md).

## 10. Tests and round-trip

Отдельного test project нет. Writer `.wks` в GWE нет. Round-trip не измерялся.

## 11. Open questions

- Читает ли Genome Editor `Data.wks` при старте, или compiled игра обходится без него.
- Pak `Database.db` отличается от loose только суффиксом `__ptr64`. Pak `Database.dbdat` не содержит header `World_Spawn_Points`. См. [../db/README.md](../db/README.md).

## 12. История

- 2026-12-23: измерен единственный локальный `Data.wks`, паспорт первого прохода.
- 2026-12-23: `Workspace.pak` содержит тот же `Data.wks`; `Database.db` / `Database.dbdat` внутри pak отличаются от loose.
- 2026-12-23: измерено отличие pak/loose `Database.db` (`__ptr64`) и `Database.dbdat` (`World_Spawn_Points`).
- 2026-12-23: паспорт `Database.db` / `Database.dbdat` вынесен в [../db/README.md](../db/README.md).
- 2026-12-23: паспорт `Data.wksdat` вынесен в [../wksdat/README.md](../wksdat/README.md).
