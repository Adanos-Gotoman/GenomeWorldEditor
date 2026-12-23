# DB — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.db` / `.dbdat`. На машине два комплекта: loose editor и `Workspace.pak`. Раскладка обоих контролей измерена. Статус B для общего формата не ставится: test project нет.  
**Reader эталона:** отдельного decoder нет.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: workspace [../wks/README.md](../wks/README.md), контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md).

## 1. Scope и варианты

`.db` — заголовок базы шаблонов класса `gCDatabase`. На обоих контролях свойства `WorkspacePtr` и `TemplateLayers` имеют size 0, `IsPersistable=true`.

`.dbdat` — соседний список имён template layers. Property-object в `.dbdat` нет. Имена совпадают со stems `.lrtpl`.

Локальный поиск 2026-12-23:

| Корень | `.db` / `.dbdat` |
|---|---|
| `D:\Data\Data\Workspace` | 230 / 5793 |
| `D:\Gothic 3` loose | 0 |
| `D:\Gothic 3\Data\Workspace.pak` | 222 / 5771 |
| `D:\GWE` | 0 |

Других loose `.db` / `.dbdat` под `D:\Data`, `D:\Gothic 3` и `D:\GWE` нет. `Data.wks` хранит `ActiveDatabase=Database`, что совпадает со stem `Database.db`.

## 2. Источники знаний

- `GenomeReader.ReadObject` как схема GENOMFLE property-object version `0x53`
- ASCII `gCDatabase`, `TemplateLayers`, `.db`, `.dbdat`, `TemplateHeaders.dat` в retail `Game.dll` и editor `Game.dll`
- ASCII `gCDatabase` / `TemplateLayers` в `Genome.exe` и `Genome.pdb`
- Retail `Game.dll`: `gCDatabase::DoLoadData` строки `try to read from templateheaderfile`, `successfully read from templateheaderfile`, `scan template directories for existing templates`
- Локальное измерение 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. В `GenomeWorldEditor.Vortice.Formats` обращений к `.db` / `.dbdat` нет. Наличие строк в DLL — наличие ASCII, не разбор кода.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Workspace/Database.db` | 230 | `64D571E55D9E795827FA58D1CA50E464063E20974E00738B56F544ED93D78684` | `gCDatabase`, tableOff=72 |
| `Workspace/Database.dbdat` | 5793 | `CDA034811D48CCCEB7A5B4B6876ADE57E4A2A146B85407472CE663302AC4F029` | tableOff=670, 325 имён |
| `GAME/Data/Workspace.pak::Database.db` | 222 | `560988EC024F32389D60D4F36D7CC21BE0ED8EAEBA51F8E94EC1757D1822C993` | `gCDatabase`, tableOff=72; тип `TemplateLayers` без `__ptr64` |
| `GAME/Data/Workspace.pak::Database.dbdat` | 5771 | `CC83E6D6737362AEC8D5CB8013978739F6D496D5B2CAB2408FEC057C5E05C253` | tableOff=668, 324 имени |

## 4. Структура контрольного `.db`

Контроль: `D:\Data\Data\Workspace\Database.db`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=72 | измерение контроля |
| 14 | 2 | U16 | `1` | C |
| 16 | 1 | U8 | `1` | C |
| 17 | 2 | U16 | `1` | C |
| 19 | 1 | U8 | `1` | C |
| 20 | 2 | имя класса | индекс `0` = `gCDatabase` | измерение контроля |
| 22 | 2 | U16 | `1` | C |
| 24 | 1 | U8 | `0` | C |
| 25 | 2 | object version | `0x53` | C |
| 27 | 2 | property system | `0x53` | C |
| 29 | 4 | размер тела | `39` | измерение контроля |
| 33 | 2 | property list version | `0x1E` | C |
| 35 | 4 | propertyCount | `3` | измерение контроля |
| 39 | 10 | `WorkspacePtr` `bTPOSmartPtr<class gCWorkspace>` size 0 | пустой payload | измерение контроля |
| 49 | 10 | `TemplateLayers` `bTRefPtrArray<class bCPropertyObjectBase * __ptr64>` size 0 | пустой payload | измерение контроля |
| 59 | 11 | `IsPersistable` `bool` size 1 | `01` | измерение контроля |
| 70 | 2 | хвост после свойств | `01 00` | C |
| 72 | … | таблица `DEADBEEF` до EOF | 7 строк | измерение контроля |

Таблица контроля: `[0] gCDatabase`, `[1] WorkspacePtr`, `[2] bTPOSmartPtr<class gCWorkspace>`, `[3] TemplateLayers`, `[4] bTRefPtrArray<class bCPropertyObjectBase * __ptr64>`, `[5] IsPersistable`, `[6] bool`.

Pak-вариант 222 байт совпадает с контролем по wrapper, tableOff=72, payload до таблицы и свойствам. Единственное измеренное отличие — строка типа `TemplateLayers`: pak хранит `bTRefPtrArray<class bCPropertyObjectBase *>`, loose хранит `bTRefPtrArray<class bCPropertyObjectBase * __ptr64>`. Это даёт разницу 8 байт. Тот же суффикс уже измерен у `Projects.prj` / `Worlds`.

Каркас совпадает с порядком чтения `GenomeReader.ReadObject` при property system `0x53`: class index, version, size, затем записи `name/type/ver/size/payload`. Отдельного вызова `GenomeReader` на `.db` в GWE нет.

## 5. Структура контрольного `.dbdat`

| Offset | Size | Поле | Loose контроль | Pak вариант | Status |
|---|---:|---|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=670 | tableOff=668 | измерение контроля |
| 14 | 2 | U16 | `1` | `1` | C |
| 16 | 4 | count | `325` | `324` | измерение контроля |
| 20 | 2*count | U16 индексы | `0..324` | `0..323` | измерение контроля |
| tableOff | … | таблица `DEADBEEF` до EOF | 325 строк | 324 строки | измерение контроля |

На обоих файлах индексы идут подряд с нуля, список имён совпадает с таблицей строк. Первое имя `TemplateHeaders`, последнее `_deleted`. Дубликатов нет.

Единственное имя только в loose: `World_Spawn_Points` на индексе 100, между `Navigation_0` и `Ardea_City`. После удаления этой строки порядок pak и loose совпадает.

`.dbdat` хранит Latin1. Loose и pak пишут `Küstenregion` как `K` + `FC` + `stenregion`. На loose диске тот же слой лежит как `Templates\NPC\Myrtana\Kьstenregion.lrtpl` с UTF-8 `D1 8C`. `Templates.pak` хранит stem `Küstenregion` с `FC`.

## 6. String tables и remapping

Оба файла хранят имена как U16-индексы во внешнюю GENOMFLE-таблицу. Отдельного reader `.dbdat` в GWE нет.

## 7. References / GUID

GUID в контрольных `.db` / `.dbdat` нет.

Сверка имён `.dbdat` со stems `.lrtpl` 2026-12-23:

| Список | Count | Совпадение |
|---|---:|---|
| loose `Database.dbdat` vs `D:\Data\Data\Templates\*.lrtpl` | 325 / 325 | все имена есть; расходится только encoding `Küstenregion` / `Kьstenregion` |
| pak `Database.dbdat` vs `Templates.pak` `.lrtpl` | 324 / 325 | все 324 имени есть в pak; в `Templates.pak` дополнительно есть `World_Spawn_Points.lrtpl` |

`World_Spawn_Points.lrtpl` есть и в loose `Templates\Navigation\Navigation\`, и в `Templates.pak`. В pak `Database.dbdat` этого имени нет.

`TemplateHeaders.dat` на `D:\Data`, `D:\Gothic 3` и `D:\GWE` не найден. Рядом с шаблонами лежат `TemplateHeaders.lrtpl` / `.lrtpldat` / `.lrtpldatasc`.

Пустой `TemplateLayers` в `.db` не содержит список слоёв. Список имён лежит в соседнем `.dbdat`.

## 8. Failure cases

Отдельного reader нет. GWE открывает шаблоны из каталога `Templates`, не через `Database.db`.

## 9. Opaque / unknown

- Смысл байт property-object header кроме измеренных значений.
- Почему `WorkspacePtr` и `TemplateLayers` на обоих контролях имеют size 0.
- Смысл суффикса `__ptr64` в loose типе `TemplateLayers`.
- Читает ли runtime `.dbdat` как `templateheaderfile`, или отдельно `TemplateHeaders.dat`.
- Раскладка `.lrtpl` / `.lrtpldat` / `.lrtpldatasc` вынесена в паспорт слоя.

## 10. Tests and round-trip

Отдельного test project нет. Локальный прогон: разбор двух `.db` и двух `.dbdat`, сверка имён с `.lrtpl`. Writer `.db` / `.dbdat` в GWE нет. Round-trip не измерялся.

## 11. Open questions

- Читает ли compiled игра `Workspace.pak` / `Database.dbdat`, или только loose Templates.
- Почему pak `Database.dbdat` не содержит `World_Spawn_Points`, хотя `Templates.pak` этот слой содержит.
- Паспорт `.lrtpl`: [../lrtpl/README.md](../lrtpl/README.md).

## 12. История

- 2026-12-23: измерены loose и pak комплекты `Database.db` / `Database.dbdat`, паспорт первого прохода.
- 2026-12-23: паспорт соседнего `Data.wksdat` записан в [../wksdat/README.md](../wksdat/README.md).
- 2026-12-23: паспорт `.lrtpl` / `.lrtpldat` / `.lrtpldatasc` записан в [../lrtpl/README.md](../lrtpl/README.md).
