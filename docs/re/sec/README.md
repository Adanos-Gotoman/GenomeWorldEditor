# SEC — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.sec`. Раскладка рабочего wrapped файла на 239 одинаковых локальных копиях измерена. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. `SecDat.Read` этот файл отвергает. GWE копирует шаблон `SectorStamp` `CPT_Dynamic_Objects_01.sec`.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), список слоёв [../secdat/README.md](../secdat/README.md), слой геометрии [../lrgeo/README.md](../lrgeo/README.md), список секторов [../wrl/README.md](../wrl/README.md), pak census [../pak/README.md](../pak/README.md).

## 1. Scope и варианты

`.sec` — заголовок сектора класса `gCSector`. Список слоёв лежит в соседнем `.secdat`. ContextBox лежит в `.lrgeodat` слоя. Payload сущностей здесь не хранится.

Локальный поиск 2026-12-23:

| Корень | `.sec` |
|---|---:|
| `D:\Data\Data\Projects_compiled` | 297 |
| `D:\Data\Partial_decompildes\G3_World_01` | 686 |
| `D:\Data\testLevel\Projects_compiled` | 3 |
| `D:\Gothic 3` loose | 3 |
| `D:\Gothic 3\Data\Projects_compiled.pak33` | 297 |
| `D:\GWE` | 0 |

Корпус паспорта: loose `D:\Data\Data\Projects_compiled`, 297 файлов. Все разобраны как `gCSector`, отказ 0. Header на всех `01 00 01 01 00 01`. Property list version на всех `0x1E`. Девять свойств на всех файлах: `WorldPtr`, `GeometryLayers`, `EntityLayers`, `Marked`, `Freezed`, `Locked`, `VisualLoDFactor`, `ObjectCullFactor`, `IsPersistable`. После свойств внутри тела остаются 3 байта `1B 00` плюс один байт `00` или `01`.

| Вариант | Count | GENOMFLE | object/property version | Size |
|---|---:|---|---|---:|
| wrapped, байт после `1B 00` = `01` | 239 | да, tableOff=144, 14 строк | `0x53` / `0x53` | 365 |
| wrapped, байт после `1B 00` = `00` | 53 | да, tableOff=144, 14 строк | `0x53` / `0x53` | 365 |
| wrapped, `VisualLoDFactor` `00004040` | 1 | да, tableOff=144 | `0x53` / `0x53` | 365 |
| wrapped, `VisualLoDFactor` `00002041`, `ObjectCullFactor` `0000A041` | 1 | да, tableOff=144 | `0x53` / `0x53` | 365 |
| unwrapped `0x01` | 2 | нет | `0x01` / `0x01` | 441 / 420 |
| unwrapped `0x51` | 1 | нет | `0x51` / `0x51` | 394 |

Уникальных SHA-256 на корпусе 7. Каждый `.sec` имеет соседний `.secdat` с тем же stem. Каждый `.secdat` имеет соседний `.sec`.

Три loose файла `D:\Gothic 3\Data\Projects_compiled` совпали с корпусом: StartUp SysDyn SHA `BC590B3B38C136CDFA03E4E85373D80D16D2B5BF571F0415EB2194F6E0066F51`, SysDyn `G3_World_01` и `testLevel01.sec` SHA `7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001`. Те же три hash есть в `D:\Data\testLevel\Projects_compiled`.

`Partial_decompildes` в этот проход не разбирался.

## 2. Источники знаний

- `GenomeReader.ReadObject` как схема property-object
- `SecDat.Read` отвергает все 297 `.sec`
- `SectorStamp` копирует шаблон `CPT_Dynamic_Objects_01.sec`
- `ProjectChain` перечисляет `*.secdat` и текстовый `.wrldatasc`
- ASCII `.sec`, `gCSector`, `.secdat`, `WorldPtr`, `GeometryLayers`, `EntityLayers`, `VisualLoDFactor`, `ObjectCullFactor`, `Freezed`, `Locked`, `Marked` в retail `Game.dll` и editor `Game.dll`
- ASCII `.sec`, `gCSector` и имена bool/float свойств в `Genome.exe`; строк `WorldPtr` / `GeometryLayers` / `EntityLayers` там нет
- `Genome.pdb` содержит `gCSector` и все девять имён свойств; строки `.sec` там нет
- `Engine.dll` содержит `VisualLoDFactor` / `ObjectCullFactor` / `Freezed` / `Locked` / `Marked`; строки `gCSector` там нет
- Паспорт `.secdat`: соседний файл хранит список слоёв
- Локальное измерение 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. В `GenomeWorldEditor.Vortice.Formats` отдельного reader `.sec` нет. Наличие строк в DLL — наличие ASCII, не разбор кода.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Dynamic_Objects_01/CPT_Dynamic_Objects_01.sec` | 365 | `7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001` | wrapped контроль; тот же hash у 239 файлов; шаблон `SectorStamp` |
| `Projects_compiled/G3_World_01/Start_Points/Start_Points.sec` | 365 | `7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001` | тот же wrapped контроль |
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.sec` | 365 | `389D71B408CFD967CB89A31FF3500AE690DD887CB4BB2AA68EAA5586E7C41D31` | wrapped; байт после `1B 00` = `00`; 53 копии |
| `Projects_compiled/G3_World_01/Myrtana/Geldern_City/G3_Myrtana_01_Geldern_Items_01/G3_Myrtana_01_Geldern_Items_01.sec` | 365 | `DB3C1EEAE25F15948FAB3F9E22BE1D466F4868FD95E52811F3A0EEE5689F818A` | wrapped; `VisualLoDFactor` `00004040` |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Lowpoly_01_Levelmesh_01/G3_World_Lowpoly_01_Levelmesh_01.sec` | 365 | `5A9C5AF9527D618A5A22213E44AC23CE448EC8CFE79D3253316488BBE1BB7564` | wrapped; оба float отличаются |
| `Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.sec` | 441 | `BC590B3B38C136CDFA03E4E85373D80D16D2B5BF571F0415EB2194F6E0066F51` | без GENOMFLE, version `0x01` |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX.sec` | 420 | `33FC91C760A2F3E9031F22467630CED31AD593837DA8E9760BCCC65DAC86931F` | без GENOMFLE, version `0x01` |
| `Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01.sec` | 394 | `8F491D7A621603A2FBE80A6A443F1625DCF7FAB8EADCEA708B232237DABC94E3` | без GENOMFLE, version `0x51` |

`Projects_compiled.pak33` содержит 297 `.sec`. 296 путей совпали с loose и дали тот же SHA-256. Единственное path-only отличие то же, что в pak census: pak `KapDun_Präasentation.sec` против loose `KapDun_Prдasentation.sec`. Оба файла 365 байт, SHA `7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001`. Контроли CPT Dynamic Objects, CPT Quest NPC, Start_Points, Geldern Items, Lowpoly, Faring VFX, MoraSul Temple Lights и оба SysDyn совпали с loose.

## 4. Структура рабочего wrapped файла

Все многобайтные поля little-endian. На всех 294 wrapped файлах каркас читается до таблицы, tableOff=144, body size 111. Таблица доходит до EOF.

Общий header: `01 00 01 01 00 01`, затем имя класса, затем `01 00 00`.

Контроль: `CPT_Dynamic_Objects_01.sec`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=144 | измерение корпуса |
| 14 | 6 | header | `01 00 01 01 00 01` | C |
| 20 | 2 | имя класса | индекс `0` = `gCSector` | измерение корпуса |
| 22 | 3 | header | `01 00 00` | C |
| 25 | 2 | object version | `0x53` | C |
| 27 | 2 | property system | `0x53` | C |
| 29 | 4 | размер тела | `111` | измерение контроля |
| 33 | 2 | property list version | `0x1E` | C |
| 35 | 4 | propertyCount | `9` | измерение контроля |
| 39 | 10 | `WorldPtr` `bTPOSmartPtr<class gCWorld>` size 0 | пустой payload | измерение корпуса |
| 49 | 10 | `GeometryLayers` `bTRefPtrArray<class bCPropertyObjectBase *>` size 0 | пустой payload | измерение корпуса |
| 59 | 10 | `EntityLayers` тот же тип, size 0 | пустой payload | измерение корпуса |
| 69 | 11 | `Marked` `bool` size 1 | `00` | измерение корпуса |
| 80 | 11 | `Freezed` `bool` size 1 | `00` | измерение корпуса |
| 91 | 11 | `Locked` `bool` size 1 | `00` | измерение корпуса |
| 102 | 14 | `VisualLoDFactor` `float` size 4 | `0000803F` | измерение корпуса; смысл R |
| 116 | 14 | `ObjectCullFactor` `float` size 4 | `0000803F` | измерение корпуса; смысл R |
| 130 | 11 | `IsPersistable` `bool` size 1 | `01` | измерение корпуса |
| 141 | 2 | байты после свойств | `1B 00` | R |
| 143 | 1 | следующий байт тела | `01` | измерение корпуса; смысл R |
| 144 | … | таблица `DEADBEEF` до EOF | 14 строк | измерение корпуса |

Таблица wrapped контроля: `[0] gCSector`, `[1] WorldPtr`, `[2] bTPOSmartPtr<class gCWorld>`, `[3] GeometryLayers`, `[4] bTRefPtrArray<class bCPropertyObjectBase *>`, `[5] EntityLayers`, `[6] Marked`, `[7] bool`, `[8] Freezed`, `[9] Locked`, `[10] VisualLoDFactor`, `[11] float`, `[12] ObjectCullFactor`, `[13] IsPersistable`. Типы `bool` и `float` повторно используют более ранние индексы.

При property system `0x53` схема `GenomeReader` не читает имя объекта и не пропускает 20 байт.

На всех 297 файлах `WorldPtr`, `GeometryLayers` и `EntityLayers` имеют size 0. Список слоёв на этом корпусе лежит в `.secdat`. `Marked` / `Freezed` / `Locked` на всех 297 файлах равны `00`. `IsPersistable` на всех 297 файлах равен `01`.

`VisualLoDFactor` на 295 файлах равен `0000803F`. `G3_Myrtana_01_Geldern_Items_01.sec` хранит `00004040`. `G3_World_Lowpoly_01_Levelmesh_01.sec` хранит `00002041`. `ObjectCullFactor` на 296 файлах равен `0000803F`. Lowpoly хранит `0000A041`. IEEE754 little-endian этих четырёх байт даёт `1.0`, `3.0`, `10.0` и `20.0`. Это измерение битового шаблона, не доказанные runtime-единицы.

`CPT_Quest_NPC_01.sec` совпадает с контролем, кроме байта на offset 143: там `00` вместо `01`. Тот же hash имеют 53 файла.

## 5. Unwrapped варианты

3 файла без `GENOMFLE` начинаются с `01 00 01 01 00 01 08 00 gCSector`. Имена класса и свойств — length-prefixed Latin1.

2 файла имеют version `0x01` / `0x01`. После размера тела идёт length-prefixed имя объекта, совпадающее со stem файла, затем 20 байт. Смысл 20 байт не доказан.

1 файл `G3_Varant_01_MoraSul_Temple_Lights_01.sec` имеет version `0x51` / `0x51`. Имени объекта нет, 20 байт пропускаются.

Контроль unwrapped `0x01`: StartUp SysDyn, size 441, body 414, имя объекта = stem.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 6 | header | `01 00 01 01 00 01` | C |
| 6 | 10 | имя класса | length 8 + `gCSector` | измерение корпуса |
| 16 | 3 | header | `01 00 00` | C |
| 19 | 2 | object version | `0x01` | C |
| 21 | 2 | property system | `0x01` | C |
| 23 | 4 | размер тела | `414` | измерение контроля |
| 27 | 47 | имя объекта | stem SysDyn StartUp | измерение контроля |
| 74 | 20 | skip | `8448c79028858e4ba948c0d795bce748b79b0200` | R |
| 94 | 2 | property list version | `0x1E` | C |
| 96 | 4 | propertyCount | `9` | измерение контроля |
| далее | … | те же 9 свойств, length-prefixed имена | | измерение корпуса |
| EOF-3 | 3 | хвост тела | `1B 00 01` | измерение корпуса; смысл R |

Faring VFX: size 420, body 393, имя объекта `G3_Myrtana_01_Faring_VFX`, skip `c7008017004db04c8490071f7fae3d3a9dd70800`, хвост `1B 00 01`.

MoraSul Temple Lights: size 394, body 367, version `0x51`, skip сразу после размера тела `f01429808a712143aa69f0c9c0d8d8ef00000000`, хвост `1B 00 01`.

На всех трёх unwrapped файлах те же 9 свойств и те же payload, что у рабочего wrapped контроля, кроме хвоста.

## 6. Байт после `1B 00` и `.wrldatasc`

На корпусе байт после `1B 00` равен `01` у 244 файлов и `00` у 53 файлов. Все 53 файла с `00` имеют один SHA-256 `389D71B4...`.

Сверка с compiled `G3_World_01.wrldatasc` (446 имён, 393 `true`, 53 `false`) и `G3_StartUp.wrldatasc`:

| Сверка | Count |
|---|---:|
| сектор в списке `false`, байт `00` | 53 |
| сектор в списке `true`, байт `01` | 228 |
| `.sec` нет в списке, байт `01` | 16 |
| имя `false` без `.sec` | 0 |
| имя `true` без `.sec` | 166 |
| расхождение `false`/`00` или `true`/`01` среди перечисленных `.sec` | 0 |

166 имён `true` без `.sec` совпадают с ранее измеренными 166 именами `.wrldatasc` без `.secdat`. 16 `.sec` вне списка включают `G3_Saturas_Maps` и `G3_World_MapCaves`, которые в compiled списке стоят комментариями.

`Ini\G3_World_01_local.wrldatasc` перечисляет те же 446 имён, все `true`. Те же 53 `.sec` при этом сохраняют байт `00`. Байт в `.sec` не повторяет текущий флаг каждого варианта `.wrldatasc`.

Смысл байта этим паспортом не назначается. Совпадение с compiled списком — измерение корпуса, не доказанный runtime Enabled.

## 7. String tables и remapping

Wrapped `.sec` хранит имена класса и свойств как U16-индексы во внешнюю GENOMFLE-таблицу. Unwrapped файлы хранят length-prefixed Latin1.

На 294 wrapped файлах таблица одинакова: 14 строк. Индексы свойств остаются теми же.

## 8. References / GUID

`.sec` GUID сектора не хранит. `WorldPtr` на корпусе пуст. `GeometryLayers` и `EntityLayers` на корпусе пусты. Связь сектора со слоями на этом корпусе наблюдается в соседнем `.secdat`.

Соседний `.lrgeo` хранит пустой `SectorPtr`. Разрешение этой ссылки паспорт `.lrgeo` не закрывает. Соседний `.lrent` тоже хранит пустой `SectorPtr`. См. [../lrent/README.md](../lrent/README.md).

## 9. Failure cases

`SecDat.Read` на всех 297 `.sec` падает:

- wrapped: reader принимает GENOMFLE и читает offset 16 как `lrentdatCount`; байты property-object дают `16777473`
- unwrapped `gCSector`: `not a secdat/sec container`

Отдельного reader `.sec` нет. `SectorStamp` копирует 365-байтный шаблон с байтом `01` и не разбирает свойства. Это запись нового сектора, не round-trip корпуса.

GWE открывает `.sec` обработчиком сектора; список слоёв при этом читается из `.secdat`.

## 10. Opaque / unknown

- Смысл байт property-object header кроме измеренных значений.
- Смысл 20 байт после имени объекта при property system `< 0x52`.
- Смысл байт `1B 00` после свойств.
- Смысл следующего байта `00` / `01`.
- Смысл float payload `VisualLoDFactor` / `ObjectCullFactor`.
- Почему 3 файла сохранены без `GENOMFLE`.
- Почему `WorldPtr` / `GeometryLayers` / `EntityLayers` на корпусе пусты.

## 11. Tests and round-trip

Отдельного test project нет. Локальный прогон: разбор 297 `.sec`, сверка байта после `1B 00` с compiled `.wrldatasc`, сверка 297 pak-файлов с loose. Writer `.sec` в GWE копирует шаблон. Round-trip корпуса не измерялся.

## 12. Open questions

- Читает ли runtime байт после `1B 00` как флаг сектора.
- Почему `Ini\*_local.wrldatasc` ставит `true` секторам, у которых `.sec` хранит `00`.
- Зачем retail секторам пустые `GeometryLayers` / `EntityLayers`, если список слоёв лежит в `.secdat`.
- Нужен ли отдельный reader `.sec` для World Graph, если список слоёв уже читается из `.secdat`.

## 13. История

- 2026-12-23: измерен локальный корпус 297 `.sec`, паспорт первого прохода. `Projects_compiled.pak33` совпал с loose кроме encoding пути KapDun. Байт после `1B 00` совпал с compiled `.wrldatasc` на перечисленных секторах и не совпал с `Ini\*_local.wrldatasc`.
