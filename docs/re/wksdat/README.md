# WKSDAT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. На машине найден один `.wksdat`: `Workspace\Data.wksdat`. Раскладка этого контроля измерена. Статус B для общего формата не ставится: второго образца нет, test project нет.  
**Reader эталона:** отдельного decoder нет.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: workspace [../wks/README.md](../wks/README.md), база шаблонов [../db/README.md](../db/README.md), pak census [../pak/README.md](../pak/README.md).

## 1. Scope и варианты

`.wksdat` — соседний список workspace. На контроле файл без `GENOMFLE`. В нём два length-prefixed имени: `Database`, затем `Projects`.

Локальный поиск 2026-12-23:

| Корень | `.wksdat` |
|---|---|
| `D:\Data\Data\Workspace` | 1: `Data.wksdat`, 30 байт |
| `D:\Gothic 3` loose | 0 |
| `D:\Gothic 3\Data\Workspace.pak` | 1: `Data.wksdat`, 30 байт, тот же SHA-256 |
| `D:\GWE` | 0 |
| `D:\` | других `.wksdat` нет |

`Data.wks` хранит `ActiveDatabase=Database` и `ActiveProject=Projects`. Массивы `Databases` и `Projects` в `.wks` имеют size 0. Имена из `.wksdat` совпадают с этими active-полями и со stems `Database.db` / `Projects.prj`.

## 2. Источники знаний

- Паспорт `.wks`: [../wks/README.md](../wks/README.md)
- ASCII `.wks`, `.wksdat`, `Game.Workspace`, `gCWorkspace` в retail `Game.dll` и editor `Game.dll`
- Retail `Game.dll`: `gCWorkspace::DoLoadData` строки `illegal database` / `illegal project`, `ImportDatabase`, `ImportProject`
- Локальное измерение 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. В `GenomeWorldEditor.Vortice.Formats` обращений к `.wksdat` нет. Наличие строк в DLL — наличие ASCII, не разбор кода. В `Genome.exe` и `Genome.pdb` строк `.wksdat` нет; `gCWorkspace` там есть.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Workspace/Data.wksdat` | 30 | `352BBC34F08FA821E0DCD415A9E6F1CBA677E4137E54069D13AA11400661976D` | без GENOMFLE, `Database`, `Projects` |
| `GAME/Data/Workspace.pak::Data.wksdat` | 30 | `352BBC34F08FA821E0DCD415A9E6F1CBA677E4137E54069D13AA11400661976D` | byte-identical loose контроль |

## 4. Структура контрольного `.wksdat`

Контроль: `D:\Data\Data\Workspace\Data.wksdat`. Все многобайтные поля little-endian. Файл доходит до EOF без хвоста.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 2 | U16 | `1` | C |
| 2 | 4 | U32 | `1` | C |
| 6 | 4 | U32 | `1` | C |
| 10 | 2 | U16 длина | `8` | измерение контроля |
| 12 | 8 | Latin1 | `Database` | измерение контроля |
| 20 | 2 | U16 длина | `8` | измерение контроля |
| 22 | 8 | Latin1 | `Projects` | измерение контроля |

Hex контроля:

```
01 00 01 00 00 00 01 00 00 00 08 00 44 61 74 61
62 61 73 65 08 00 50 72 6F 6A 65 63 74 73
```

Разбор `U16` + два `U32` + две length-prefixed строки расходует все 30 байт. Другой устойчивой нарезки на этом контроле нет.

Оба `U32` равны `1`. На единственном образце это совпадает с одним именем базы и одним именем проекта. Считать эти поля доказанными счётчиками списков нельзя: второго файла с другим числом имён нет.

`.prjdat` и `.dbdat` хранят списки иначе: `GENOMFLE`, `U16 1`, `U32 count`, затем `U16`-индексы во внешнюю таблицу. `.wksdat` хранит имена inline и таблицы `DEADBEEF` не имеет.

## 5. String tables и remapping

Таблицы `DEADBEEF` нет. Имена лежат в самом файле как `U16` длина + Latin1.

## 6. References / GUID

GUID в контрольном `.wksdat` нет.

| Имя в `.wksdat` | Сосед / поле |
|---|---|
| `Database` | stem `Database.db`; `Data.wks` `ActiveDatabase=Database` |
| `Projects` | stem `Projects.prj`; `Data.wks` `ActiveProject=Projects` |

Порядок на контроле: сначала база, затем проект.

## 7. Failure cases

Отдельного reader нет. GWE открывает мир через `Projects.prj`, не через `Data.wksdat`.

## 8. Opaque / unknown

- Смысл `U16` на offset 0 кроме измеренного значения `1`.
- Смысл двух `U32` кроме измеренного значения `1`.
- Есть ли варианты с числом имён больше одного.
- Читает ли runtime `.wksdat` при `gCWorkspace::DoLoadData`.

## 9. Tests and round-trip

Отдельного test project нет. Локальный прогон: hex-разбор loose контроля и byte-identical сверка с `Workspace.pak`. Writer `.wksdat` в GWE нет. Round-trip не измерялся.

## 10. Open questions

- Читает ли Genome Editor `Data.wksdat` вместе с `Data.wks`.
- Являются ли два `U32` счётчиками списков баз и проектов.
- Паспорт `.lrtpl`: [../lrtpl/README.md](../lrtpl/README.md).

## 11. История

- 2026-12-23: измерен единственный локальный `Data.wksdat`, паспорт первого прохода. Pak-копия совпала с loose.
- 2026-12-23: паспорт `.lrtpl` записан в [../lrtpl/README.md](../lrtpl/README.md).
