# LRGEO — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.lrgeo`. Раскладка рабочего wrapped файла на 2405 одинаковых локальных копиях измерена. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. GWE копирует шаблон `SectorStamp.WriteGeometryLayer`.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), spatial context [../lrgeodat/README.md](../lrgeodat/README.md), список слоёв [../secdat/README.md](../secdat/README.md), сектор [../sec/README.md](../sec/README.md), динамический слой [../lrent/README.md](../lrent/README.md), pak census [../pak/README.md](../pak/README.md).

## 1. Scope и варианты

`.lrgeo` — заголовок слоя геометрии класса `gCGeometryLayer`. Список сущностей и ContextBox здесь не хранятся. Соседний `.lrgeodat` держит `eCGeometrySpatialContext` и `ContextBox`.

Локальный поиск 2026-12-23:

| Корень | `.lrgeo` |
|---|---:|
| `D:\Data\Data\Projects_compiled` | 2424 |
| `D:\Data\Partial_decompildes\G3_World_01` | 2424 |
| `D:\Data\testLevel\Projects_compiled` | 2 |
| `D:\Gothic 3` loose | 2 |
| `D:\Gothic 3\Data\Projects_compiled.pak33` | 2424 |
| `D:\GWE` | 0 |

Корпус паспорта: loose `D:\Data\Data\Projects_compiled`, 2424 файла. Все разобраны до EOF, класс на всех `gCGeometryLayer`. Header на всех `01 00 01 01 00 01`. Хвост на всех `01 00`. Property list version на всех `0x1E`. Четыре свойства на всех файлах: `OriginImportName`, `GeometryType`, `SectorPtr`, `IsPersistable`.

| Вариант | Count | GENOMFLE | object/property version | Size |
|---|---:|---|---|---:|
| wrapped рабочий | 2405 | да, tableOff=90, 10 строк | `0x53` / `0x53` | 264 |
| wrapped, непустой `OriginImportName` | 4 | да, tableOff=90 | `0x53` / `0x53` | 311 / 316 / 336 / 348 |
| unwrapped `0x01` | 14 | нет | `0x01` / `0x01` | 266–370 |
| unwrapped `0x51` | 1 | нет | `0x51` / `0x51` | 241 |

Суффиксы корпуса: 2177 `*_CStat`, 210 `*_SHyb`, 20 `*_Spat`, 17 `*_SpG`. Суффикс не меняет payload `GeometryType`.

Каждый `.lrgeo` имеет соседний `.lrgeodat`. 8 GUID-`.lrgeodat` не имеют соседнего `.lrgeo`. Строк `ContextBox` / `HybridContext` в `.lrgeo` нет.

Два loose файла `D:\Gothic 3\Data\Projects_compiled` имеют тот же SHA-256, что рабочий 264-байтный контроль: `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrgeo` и `testLevel01.lrgeo`.

## 2. Источники знаний

- `GenomeReader.ReadObject` как схема property-object
- `SectorStamp.WriteGeometryLayer` / `File.Copy` шаблона `CPT_Dynamic_Objects_01_SHyb.lrgeo`
- ASCII `.lrgeo`, `gCGeometryLayer`, `gEGeometryType`, `OriginImportName` в retail `Game.dll` и editor `Game.dll`
- ASCII `gEGeometryType_Spatial` / `gEGeometryType_Culling` в тех же `Game.dll` и в `Genome.pdb`
- ASCII `gCGeometryLayer`, `gEGeometryType`, `OriginImportName` в `Genome.exe`; строк `.lrgeo` там нет
- `Engine.dll` этих строк не содержит
- Паспорт `.lrgeodat`: соседний файл хранит ContextBox
- Локальное измерение 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. В `GenomeWorldEditor.Vortice.Formats` отдельного reader `.lrgeo` нет. Наличие строк в DLL — наличие ASCII, не разбор кода. Имена enum в DLL не задают смысл payload `GeometryType` на этом корпусе.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.lrgeo` | 264 | `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76` | wrapped контроль; тот же hash у 2405 файлов |
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Dynamic_Objects_01/CPT_Dynamic_Objects_01_SHyb.lrgeo` | 264 | `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76` | шаблон `SectorStamp` |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Demo_Border_01/G3_World_Border_Demo_01_SpG.lrgeo` | 316 | `3A4541EF0E12317E1F1F077641DCC4151B72C7D7D6D76AB04D8BA9DDFFAF682A` | wrapped, `OriginImportName` = BSE-путь |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Lowpoly_01_Levelmesh_01/G3_World_Lowpoly_Landscape_01_SpG.lrgeo` | 336 | `46247F9A0324A239868BC49312F6C29C8F0332DD9F9216AE1F7C2AE774D64085` | wrapped, BSE-путь |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Oceanmeshes_01/G3_World_Border_01_SpG.lrgeo` | 311 | `225A12040F4F5488F72CD2AD9D4850118337A13B77746171561BED0E0D173B29` | wrapped, BSE-путь |
| `Projects_compiled/G3_World_01/Nordmar/_Level/G3_Nordmar_01_Levelmesh_02/G3_Nordmar_Landscape_Locations_01_COL_ADD_SpG.lrgeo` | 348 | `47648E3F683EF77492D85BAA33C17283304D58BB2B2E0419103DE404001A012E` | wrapped, BSE-путь |
| `Projects_compiled/G3_World_01/Myrtana/_Level/G3_Myrtana_01_Levelmesh_01/G3_Myrtana_Landscape_02_SpG.lrgeo` | 336 | `F48FFCC932F9523D8FB9397DBF2A9A93738CD0FF234718E5A1DFBB23E6CCC181` | без GENOMFLE, version `0x01`, BSE-путь |
| `Projects_compiled/G3_World_01/Myrtana/_Level/G3_Myrtana_01_Levelmesh_02/G3_Myrtana_Water_02_SpG.lrgeo` | 266 | `981CE45A580FCDFFA8F7ACF1CE4D3E3A3A994576A941ACE7A3F53CBB3DC70F60` | без GENOMFLE, пустой `OriginImportName` |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX_Spat.lrgeo` | 272 | `46DCC39E932608900A564CC476463B55377CBE0CD25D044098AF803BA7610061` | без GENOMFLE, `*_Spat`, пустой `OriginImportName` |
| `Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01_Spat.lrgeo` | 241 | `EEDE771CA8C5E1EBE2E3120A5AEB73048527F55355669D3BA76DCB3F596A536B` | без GENOMFLE, version `0x51` |

`Projects_compiled.pak33` содержит 2424 `.lrgeo`. 2423 пути совпали с loose и дали тот же SHA-256. Единственное path-only отличие то же, что в pak census: pak `KapDun_Präasentation_Spat.lrgeo` против loose `KapDun_Prдasentation_Spat.lrgeo`. Оба файла 264 байта, SHA `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76`. Контроли Montera SHyb, CPT SHyb и перечисленные atypical совпали с loose.

## 4. Структура рабочего wrapped файла

Все многобайтные поля little-endian. На всех 2409 wrapped файлах каркас читается до EOF, tableOff=90, body size 57.

Общий header: `01 00 01 01 00 01`, затем имя класса, затем `01 00 00`.

Контроль: `G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.lrgeo`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=90 | измерение корпуса |
| 14 | 6 | header | `01 00 01 01 00 01` | C |
| 20 | 2 | имя класса | индекс `0` = `gCGeometryLayer` | измерение корпуса |
| 22 | 3 | header | `01 00 00` | C |
| 25 | 2 | object version | `0x53` | C |
| 27 | 2 | property system | `0x53` | C |
| 29 | 4 | размер тела | `57` | измерение контроля |
| 33 | 2 | property list version | `0x1E` | C |
| 35 | 4 | propertyCount | `4` | измерение контроля |
| 39 | 12 | `OriginImportName` `bCString` size 2 | индекс `3` | измерение корпуса |
| 51 | 16 | `GeometryType` `bTPropertyContainer<enum gEGeometryType>` size 6 | `01 00 00 00 00 00` | измерение корпуса; смысл R |
| 67 | 10 | `SectorPtr` `bTPOSmartPtr<class gCSector>` size 0 | пустой payload | измерение корпуса |
| 77 | 11 | `IsPersistable` `bool` size 1 | `01` | измерение корпуса |
| 88 | 2 | хвост | `01 00` | C |
| 90 | … | таблица `DEADBEEF` до EOF | 10 строк | измерение корпуса |

Таблица wrapped контроля: `[0] gCGeometryLayer`, `[1] OriginImportName`, `[2] bCString`, `[3] ""`, `[4] GeometryType`, `[5] bTPropertyContainer<enum gEGeometryType>`, `[6] SectorPtr`, `[7] bTPOSmartPtr<class gCSector>`, `[8] IsPersistable`, `[9] bool`.

При property system `0x53` схема `GenomeReader` не читает имя объекта и не пропускает 20 байт.

На 2405 одинаковых файлах `OriginImportName` — пустая строка таблицы `[3]`. На 4 wrapped файлах другого размера tableOff остаётся 90, payload свойства остаётся индексом `3`, а строка `[3]` хранит путь `\Data\Meshes\...`.

`GeometryType` на всех 2424 файлах корпуса имеет payload `01 00 00 00 00 00`. Это измерение байт, не расшифровка enum.

`SectorPtr` на всех 2424 файлах имеет size 0. `IsPersistable` на всех 2424 файлах равен `01`.

## 5. Unwrapped варианты

15 файлов без `GENOMFLE` начинаются с `01 00 01 01 00 01 0f 00 gCGeometryLayer`. Имена класса и свойств — length-prefixed Latin1.

14 файлов имеют version `0x01` / `0x01`. После размера тела идёт length-prefixed имя объекта, совпадающее со stem файла, затем 20 байт. Смысл 20 байт не доказан.

1 файл `G3_Varant_01_MoraSul_Temple_Lights_01_Spat.lrgeo` имеет version `0x51` / `0x51`. Имени объекта нет, 20 байт пропускаются.

Контроль unwrapped `0x01`: `G3_Myrtana_Landscape_02_SpG.lrgeo`, size 336, body 302, имя объекта `G3_Myrtana_Landscape_02_SpG`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 6 | header | `01 00 01 01 00 01` | C |
| 6 | 17 | имя класса | length 15 + `gCGeometryLayer` | измерение корпуса |
| 23 | 3 | header | `01 00 00` | C |
| 26 | 2 | object version | `0x01` | C |
| 28 | 2 | property system | `0x01` | C |
| 30 | 4 | размер тела | `302` | измерение контроля |
| 34 | 29 | имя объекта | `G3_Myrtana_Landscape_02_SpG` | измерение контроля |
| 63 | 20 | skip | ненулевые байты | R |
| 83 | 2 | property list version | `0x1E` | C |
| 85 | 4 | propertyCount | `4` | измерение контроля |
| далее | … | те же 4 свойства, length-prefixed имена | | измерение корпуса |
| EOF-2 | 2 | хвост | `01 00` | C |

На unwrapped файлах `OriginImportName` хранится как length-prefixed строка внутри payload. Пустая строка имеет payload `00 00`. Непустая строка — путь `\Data\Meshes\...` с расширением `.BSE` или `.ASE`.

## 6. OriginImportName

| Вид | Count | Где |
|---|---:|---|
| wrapped, пустая строка | 2405 | все 2177 `*_CStat`, 210 `*_SHyb`, часть `*_Spat` / `*_SpG` |
| wrapped, путь в таблице `[3]` | 4 | `*_SpG` из §3 |
| unwrapped, пустая строка | 4 | `G3_Myrtana_Water_02_SpG`, `G3_Myrtana_Water_04_SpG`, `G3_Myrtana_01_Faring_VFX_Spat`, MoraSul Temple Lights |
| unwrapped, путь в payload | 11 | остальные unwrapped `*_SpG` |

15 непустых путей:

| Файл | OriginImportName |
|---|---|
| `G3_World_Border_Demo_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_World_Border_Demo_01.BSE` |
| `G3_World_Lowpoly_Landscape_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Lowpoly_01\G3_World_Lowpoly_Landscape_01.BSE` |
| `G3_World_Border_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_World_Border_01.BSE` |
| `G3_Nordmar_Landscape_Locations_01_COL_ADD_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Nordmar_01\G3_Nordmar_Landscape_Locations_01_COL_ADD.BSE` |
| `G3_Myrtana_Landscape_02_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Myrtana_01\G3_Myrtana_Landscape_02.BSE` |
| `G3_Myrtana_Landscape_03_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Myrtana_01\G3_Myrtana_Landscape_03.BSE` |
| `G3_Myrtana_Landscape_04_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Myrtana_01\G3_Myrtana_Landscape_04.BSE` |
| `G3_Myrtana_Water_01_Depth_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Myrtana_01\G3_Myrtana_Water_01_Depth_01.BSE` |
| `G3_Myrtana_watertest_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Myrtana_01\G3_Myrtana_watertest_01.ASE` |
| `G3_Test_Faring_Dummy_Water_01_SpG.lrgeo` | `\Data\Meshes\G3_Testlevel_01\G3_Test_Faring_Dummy_Water_01.BSE` |
| `G3_Myrtana_City_Vangard_Magic_Barrier_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Myrtana_01\G3_Myrtana_City_Vangard_Magic_Barrier_01.BSE` |
| `G3_Nordmar_Landscape_Locations_01_ADD_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Nordmar_01\G3_Nordmar_Landscape_Locations_01_ADD.BSE` |
| `G3_Nordmar_City_FireClan_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Nordmar_01\G3_Nordmar_City_FireClan_01.BSE` |
| `G3_Nordmar_City_WolfClan_01_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Nordmar_01\G3_Nordmar_City_WolfClan_01.BSE` |
| `REPLACE_G3_Varant_Locations_01_ADD_SpG.lrgeo` | `\Data\Meshes\G3_World_01\G3_Varant_01\REPLACE_G3_Varant_Locations_01_ADD.ASE` |

Каталогов `D:\Data\Data\Meshes`, `D:\Data\Meshes` и `D:\Gothic 3\Data\Meshes` на машине нет. Эти 15 путей на текущем диске не разрешаются в существующие файлы. Строка остаётся измеренным payload, не доказанной живой ссылкой.

## 7. String tables и remapping

Wrapped `.lrgeo` хранит имена класса и свойств как U16-индексы во внешнюю GENOMFLE-таблицу. Unwrapped файлы хранят length-prefixed Latin1.

На 2405 рабочих файлах таблица одинакова, включая пустую строку `[3]`. На 4 wrapped файлах с путём меняется только строка `[3]`; индексы свойств остаются теми же.

## 8. References / GUID

`.lrgeo` GUID слоя не хранит. `SectorPtr` на корпусе пуст. Связь слоя с сектором в этом файле отдельным разрешённым указателем не наблюдается.

Соседний `.lrgeodat` хранит 20-байтный `ID` и `ContextBox`. Смысл `ID` остаётся в паспорте `.lrgeodat`.

`OriginImportName` на 15 файлах хранит путь исходного `.BSE` / `.ASE`. Разрешения этих путей текущий корпус не даёт.

## 9. Failure cases

Отдельного reader нет. GWE не открывает `.lrgeo` как меш. Double-click по слою читает ContextBox соседнего `.lrgeodat`.

`SectorStamp.WriteGeometryLayer` копирует 264-байтный шаблон и не заполняет `OriginImportName`. Это запись нового сектора, не round-trip корпуса.

Суффикс файла не задаёт отдельную раскладку: `*_CStat`, `*_SHyb`, `*_Spat` и `*_SpG` встречаются и среди одинаковых 264-байтных файлов, и среди atypical.

## 10. Opaque / unknown

- Смысл байт property-object header кроме измеренных значений.
- Смысл 20 байт после имени объекта при property system `< 0x52`.
- Смысл 6 байт payload `GeometryType`.
- Смысл хвоста `01 00`.
- Почему 15 файлов сохранены без `GENOMFLE`.
- Почему 4 wrapped файла держат путь в `OriginImportName`, а 2405 рабочих копий держат пустую строку.
- Читает ли runtime путь `OriginImportName`, если исходного `.BSE` / `.ASE` на диске нет.

## 11. Tests and round-trip

Отдельного test project нет. Локальный прогон: разбор 2424 `.lrgeo` до EOF, сверка 2424 pak-файлов с loose. Writer `.lrgeo` в GWE копирует шаблон. Round-trip корпуса не измерялся.

## 12. Open questions

- Какое значение enum соответствует payload `01 00 00 00 00 00`.
- Зачем retail слоям пустой `OriginImportName`, если часть `*_SpG` хранит путь импорта.
- Почему 8 GUID-`.lrgeodat` не имеют соседнего `.lrgeo`.
- Нужен ли отдельный reader `.lrgeo` для World Graph, если ContextBox уже читается из `.lrgeodat`.

## 13. История

- 2026-12-23: измерен локальный корпус 2424 `.lrgeo`, паспорт первого прохода. `Projects_compiled.pak33` совпал с loose кроме encoding пути KapDun.
