# LRENT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.lrent`. Раскладка рабочего wrapped файла на 97 одинаковых локальных копиях измерена. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает. GWE копирует шаблон `SectorStamp.WriteEntityStub` `CPT_Quest_NPC_01.lrent`.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Раскладка `.lrentdat` заново не разбиралась.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), слой сущностей [../lrentdat/README.md](../lrentdat/README.md), список слоёв [../secdat/README.md](../secdat/README.md), сектор [../sec/README.md](../sec/README.md), pak census [../pak/README.md](../pak/README.md).

## 1. Scope и варианты

`.lrent` — заголовок динамического слоя класса `gCDynamicLayer`. Список сущностей здесь не хранится. Соседний `.lrentdat` держит payload `eCEntityDynamicContext` / `eCEntity`. Retail `DoLoadData@gCDynamicLayer` проверяет `GENOMEDL` и передаёт поток в `OnLoadDynamicContext`. См. [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).

Локальный поиск 2026-12-23:

| Корень | `.lrent` |
|---|---:|
| `D:\Data\Data\Projects_compiled` | 100 |
| `D:\Data\Partial_decompildes` | 99 |
| `D:\Data\testLevel\Projects_compiled` | 3 |
| `D:\Gothic 3` loose | 3 |
| `D:\Gothic 3\Data\Projects_compiled.pak33` | 100 |
| `D:\GWE` | 0 |

Корпус паспорта: loose `D:\Data\Data\Projects_compiled`, 100 файлов. Все разобраны до EOF, класс на всех `gCDynamicLayer`. Header на всех `01 00 01 01 00 01`. Хвост на всех `01 00`. Property list version на всех `0x1E`. Три свойства на всех файлах: `EntityType`, `SectorPtr`, `IsPersistable`.

| Вариант | Count | GENOMFLE | object/property version | Size |
|---|---:|---|---|---:|
| wrapped рабочий | 97 | да, tableOff=78, 7 строк | `0x53` / `0x53` | 217 |
| unwrapped `0x01` | 2 | нет | `0x01` / `0x01` | 247 / 226 |
| unwrapped `0x51` | 1 | нет | `0x51` / `0x51` | 200 |

Уникальных SHA-256 на корпусе 4. Каждый `.lrent` имеет соседний `.lrentdat` с тем же stem. 100 именованных `.lrentdat` имеют соседний `.lrent`. 15 GUID-`.lrentdat` соседнего `.lrent` не имеют: 8 файлов `tableOff=0` и 7 десятибайтных stub `GENOMEDL`. Итого 115 `.lrentdat` = 100 именованных + 15 GUID.

Три loose файла `D:\Gothic 3\Data\Projects_compiled` совпали с корпусом: StartUp SysDyn SHA `427D0D8498ED02CDC17F84789FE5B2F7A45208A73FA3F54DBA82D8293A84D608`, SysDyn `G3_World_01` и `testLevel01.lrent` SHA `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8`. Те же три hash есть в `D:\Data\testLevel\Projects_compiled`.

`Partial_decompildes` в этот проход не разбирался.

## 2. Источники знаний

- `GenomeReader.ReadObject` как схема property-object
- `WorldFile.Open` читает `.lrentdat` / `.node`, не `.lrent`
- `SectorStamp.WriteEntityStub` копирует шаблон `CPT_Quest_NPC_01.lrent`
- ASCII `.lrent`, `.lrentdat`, `gCDynamicLayer`, `EntityType`, `SectorPtr`, `IsPersistable` в retail `Game.dll` и editor `Game.dll`
- ASCII `gEEntityType_Game` / `gEEntityType_Temporary` в тех же `Game.dll` и в `Genome.pdb`
- ASCII `gCDynamicLayer`, `gEEntityType`, `EntityType` в `Genome.exe`; строк `.lrent` и двух имён enum там нет
- `Genome.pdb` содержит `gCDynamicLayer`, `EntityType`, `SectorPtr`, `gEEntityType_Game` / `gEEntityType_Temporary`
- `Engine.dll` содержит `EntityType` / `IsPersistable`; строки `gCDynamicLayer` там нет
- Паспорт `.lrentdat`: соседний файл хранит сущности
- Локальное измерение 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. В `GenomeWorldEditor.Vortice.Formats` отдельного reader `.lrent` нет. Наличие строк в DLL — наличие ASCII, не разбор кода. Имена enum в DLL не задают смысл payload `EntityType` на этом корпусе.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.lrent` | 217 | `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8` | wrapped контроль; тот же hash у 97 файлов; шаблон `SectorStamp` |
| `Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrent` | 217 | `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8` | тот же wrapped контроль |
| `Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.lrent` | 247 | `427D0D8498ED02CDC17F84789FE5B2F7A45208A73FA3F54DBA82D8293A84D608` | без GENOMFLE, version `0x01` |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX.lrent` | 226 | `D7A97AA0903D5A32B114DD518FBB0466DF8BEBE98A2F492023C3C74B5A575D69` | без GENOMFLE, version `0x01` |
| `Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01.lrent` | 200 | `1B0C8253F25B18CFA057695012B0607AA5D7777899147419B741D557CBE54C41` | без GENOMFLE, version `0x51` |

`Projects_compiled.pak33` содержит 100 `.lrent`. 99 путей совпали с loose и дали тот же SHA-256. Единственное path-only отличие то же, что в pak census: pak `KapDun_Präasentation.lrent` против loose `KapDun_Prдasentation.lrent`. Оба файла 217 байт, SHA `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8`. Контроли CPT Quest NPC, StartUp SysDyn, Faring VFX, MoraSul Temple Lights и SysDyn `G3_World_01` совпали с loose. Уникальных pak hash 4, те же счётчики, что у loose.

## 4. Структура рабочего wrapped файла

Все многобайтные поля little-endian. На всех 97 wrapped файлах каркас читается до EOF, tableOff=78, body size 45.

Общий header: `01 00 01 01 00 01`, затем имя класса, затем `01 00 00`.

Контроль: `CPT_Quest_NPC_01.lrent`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=78 | измерение корпуса |
| 14 | 6 | header | `01 00 01 01 00 01` | C |
| 20 | 2 | имя класса | индекс `0` = `gCDynamicLayer` | измерение корпуса |
| 22 | 3 | header | `01 00 00` | C |
| 25 | 2 | object version | `0x53` | C |
| 27 | 2 | property system | `0x53` | C |
| 29 | 4 | размер тела | `45` | измерение контроля |
| 33 | 2 | property list version | `0x1E` | C |
| 35 | 4 | propertyCount | `3` | измерение контроля |
| 39 | 16 | `EntityType` `bTPropertyContainer<enum gEEntityType>` size 6 | `01 00 00 00 00 00` | измерение корпуса; смысл R |
| 55 | 10 | `SectorPtr` `bTPOSmartPtr<class gCSector>` size 0 | пустой payload | измерение корпуса |
| 65 | 11 | `IsPersistable` `bool` size 1 | `01` | измерение корпуса |
| 76 | 2 | хвост | `01 00` | C |
| 78 | … | таблица `DEADBEEF` до EOF | 7 строк | измерение корпуса |

Таблица wrapped контроля: `[0] gCDynamicLayer`, `[1] EntityType`, `[2] bTPropertyContainer<enum gEEntityType>`, `[3] SectorPtr`, `[4] bTPOSmartPtr<class gCSector>`, `[5] IsPersistable`, `[6] bool`.

При property system `0x53` схема `GenomeReader` не читает имя объекта и не пропускает 20 байт.

На всех 100 файлах `EntityType` имеет payload `01 00 00 00 00 00`. Это измерение байт, не расшифровка enum.

`SectorPtr` на всех 100 файлах имеет size 0. `IsPersistable` на всех 100 файлах равен `01`.

## 5. Unwrapped варианты

3 файла без `GENOMFLE` начинаются с `01 00 01 01 00 01 0e 00 gCDynamicLayer`. Имена класса и свойств — length-prefixed Latin1.

2 файла имеют version `0x01` / `0x01`. После размера тела идёт length-prefixed имя объекта, совпадающее со stem файла, затем 20 байт. Смысл 20 байт не доказан.

1 файл `G3_Varant_01_MoraSul_Temple_Lights_01.lrent` имеет version `0x51` / `0x51`. Имени объекта нет, 20 байт пропускаются.

Контроль unwrapped `0x01`: StartUp SysDyn, size 247, body 214, имя объекта = stem.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 6 | header | `01 00 01 01 00 01` | C |
| 6 | 16 | имя класса | length 14 + `gCDynamicLayer` | измерение корпуса |
| 22 | 3 | header | `01 00 00` | C |
| 25 | 2 | object version | `0x01` | C |
| 27 | 2 | property system | `0x01` | C |
| 29 | 4 | размер тела | `214` | измерение контроля |
| 33 | 47 | имя объекта | stem SysDyn StartUp | измерение контроля |
| 80 | 20 | skip | `6de3c1fb9d2dcd45bf53496f0a7b37bb41890400` | R |
| 100 | 2 | property list version | `0x1E` | C |
| 102 | 4 | propertyCount | `3` | измерение контроля |
| далее | … | те же 3 свойства, length-prefixed имена | | измерение корпуса |
| EOF-2 | 2 | хвост | `01 00` | C |

Faring VFX: size 226, body 193, имя объекта `G3_Myrtana_01_Faring_VFX`, skip `ad4d172dd2787d44b059397f8c5c1438160f0d00`.

MoraSul Temple Lights: size 200, body 167, version `0x51`, skip сразу после размера тела `29b08f07801a7b44b153d585ff16183a00000000`.

На всех трёх unwrapped файлах те же 3 свойства и те же payload, что у рабочего wrapped контроля.

## 6. Соседний `.lrentdat`

Каждый из 100 `.lrent` имеет соседний `.lrentdat`. Каждый именованный `.lrentdat` имеет соседний `.lrent`.

15 GUID-`.lrentdat` без соседнего `.lrent`:

| Вид | Count |
|---|---:|
| wrapped `tableOff=0` | 8 |
| 10 байт `GENOMEDL` | 7 |

Эти 15 файлов уже описаны паспортом `.lrentdat` как truncated / stub / отказ `WorldFile`. Этот паспорт их раскладку заново не разбирает.

`.secdat` перечисляет stems `.lrentdat`, не `.lrent`.

## 7. String tables и remapping

Wrapped `.lrent` хранит имена класса и свойств как U16-индексы во внешнюю GENOMFLE-таблицу. Unwrapped файлы хранят length-prefixed Latin1.

На 97 wrapped файлах таблица одинакова: 7 строк. Индексы свойств остаются теми же.

## 8. References / GUID

`.lrent` GUID слоя не хранит. `SectorPtr` на корпусе пуст. Связь слоя с сектором в этом файле отдельным разрешённым указателем не наблюдается.

Соседний `.lrentdat` хранит GUID сущностей. Смысл этих GUID остаётся в паспорте `.lrentdat`.

## 9. Failure cases

`WorldFile.Open` на контролях `.lrent` падает:

- wrapped `CPT_Quest_NPC_01.lrent`: `node version not supported: 0x1` — на offset 14 нет `GENOMEDL`, reader читает property-object как version `.node`
- три unwrapped контроля: `old/unsupported format (need GENOMFLE)`

Отдельного reader `.lrent` нет. `SectorStamp.WriteEntityStub` копирует 217-байтный шаблон и не разбирает свойства. Это запись нового слоя, не round-trip корпуса.

GWE открывает `.lrent` как stub; сущности при этом читаются из соседнего `.lrentdat`.

## 10. Opaque / unknown

- Смысл байт property-object header кроме измеренных значений.
- Смысл 20 байт после имени объекта при property system `< 0x52`.
- Смысл 6 байт payload `EntityType`.
- Смысл хвоста `01 00`.
- Почему 3 файла сохранены без `GENOMFLE`.
- Почему `SectorPtr` на корпусе пуст.
- Почему 15 GUID-`.lrentdat` не имеют соседнего `.lrent`.

## 11. Tests and round-trip

Отдельного test project нет. Локальный прогон: разбор 100 `.lrent` до EOF, отказ `WorldFile.Open` на 4 контролях, сверка 100 pak-файлов с loose. Writer `.lrent` в GWE копирует шаблон. Round-trip корпуса не измерялся.

## 12. Open questions

- Какое значение enum соответствует payload `01 00 00 00 00 00`.
- Зачем retail слоям пустой `SectorPtr`.
- Почему 15 GUID-`.lrentdat` не имеют соседнего `.lrent`.
- Нужен ли отдельный reader `.lrent` для World Graph, если сущности уже читаются из `.lrentdat`.

## 13. История

- 2026-12-23: измерен локальный корпус 100 `.lrent`, паспорт первого прохода. `Projects_compiled.pak33` совпал с loose кроме encoding пути KapDun. `WorldFile.Open` отверг wrapped контроль как `.node` version `0x1` и три unwrapped контроля как отсутствие `GENOMFLE`.
