# LRTPL — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.lrtpl` / `.lrtpldat` / `.lrtpldatasc`. Раскладка локального корпуса измерена. Статус B для общего формата не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), шаблон [../tple/README.md](../tple/README.md), база [../db/README.md](../db/README.md), pak census [../pak/README.md](../pak/README.md), GUID evidence [LRTPL_GUID_EVIDENCE.md](LRTPL_GUID_EVIDENCE.md).

## 1. Scope и варианты

`.lrtpl` — заголовок слоя шаблонов класса `gCTemplateLayer`. Имя слоя в wrapped файле не хранится: 264 таких файла byte-identical.

`.lrtpldat` — соседний spatial context класса `eCEntityTemplateContext`. Список шаблонов здесь не хранится.

`.lrtpldatasc` — текстовый список шаблонов слоя. Первая строка `[TemplateList]`.

Локальный поиск 2026-12-23:

| Корень | `.lrtpl` | `.lrtpldat` | `.lrtpldatasc` |
|---|---:|---:|---:|
| `D:\Data\Data\Templates` | 325 | 325 | 328 |
| `D:\Gothic 3` loose | 0 | 0 | 0 |
| `D:\Gothic 3\Data\Templates.pak` | 325 | 325 | 328 |
| `D:\GWE` | 0 | 0 | 0 |

325 комплектов имеют все три файла. Ещё 3 `.lrtpldatasc` лежат без `.lrtpl` / `.lrtpldat`: `MonsterBodyParts`, `SFX_Env_Waterfall`, `VFX_Env_0`. Все три пустые: `[TemplateList]` и CRLF.

`Database.dbdat` перечисляет 325 имён слоёв. Расходится encoding `Küstenregion`: dbdat и `Templates.pak` пишут Latin1 `FC`, loose диск держит UTF-8 `D1 8C` и отдельную копию `K_stenregion*`. Байты копий совпадают.

## 2. Источники знаний

- `GenomeReader.ReadObject` как схема property-object
- ASCII `.lrtpl`, `.lrtpldat`, `gCTemplateLayer`, `Game.Layer.Template` в retail `Game.dll` и editor `Game.dll`
- ASCII `.lrtpldatasc`, `TemplateList`, `eCEntityTemplateContext::Read` в retail `Engine.dll` и editor `Engine.dll`
- ASCII `.lrtpl`, `gCTemplateLayer`, `aCTemplateList` в `Genome.exe`; `gCTemplateLayer` в `Genome.pdb`
- Паспорт `.db`: имена `.dbdat` совпадают со stems `.lrtpl`
- Локальное измерение 2026-12-23

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены. В `GenomeWorldEditor.Vortice.Formats` обращений к `.lrtpl` нет. GWE открывает шаблоны как `*.tple` из каталога `Templates`. Наличие строк в DLL — наличие ASCII, не разбор кода.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Templates/TemplateHeaders.lrtpl` | 150 | `EEABE14951B839B476F35AC9F260089ECAD6BE1D6A6FE43A4E65CE7DB2531C9B` | GENOMFLE `gCTemplateLayer`; тот же hash у всех 264 wrapped `.lrtpl` |
| `Templates/TemplateHeaders.lrtpldat` | 170 | `3C2399583B2E94A3A0FFA098C01E9941F1464835DB83172A595F46D5108CDBC4` | `eCEntityTemplateContext`, нулевые `ID` и `ContextBox` |
| `Templates/TemplateHeaders.lrtpldatasc` | 16 | `C510D4BC7979AF36665F63CAA8CE8A5787BC487EED23716F76C09133A636294A` | пустой `[TemplateList]` |
| `Templates/Editor/Editor/Editor.lrtpldat` | 170 | `657BCE81015FED6C84E53E97F4B95A1BFA056B2121D7C0D569C62FE0963D1872` | wrapped context, `ID` похож на leftover ASCII |
| `Templates/Editor/Editor/Editor.lrtpldatasc` | 313 | `D5B18FEE7FCB9801017E0A719B7F896407C0B39FF6D3FA3BC181435AEFED1BE6` | 4 шаблона |
| `Templates/NPC/Myrtana/Ardea_City.lrtpldat` | 170 | `A6104BD3D94E858580DA275B1FA289299C9A242894B19DF805FD3562CBA48578` | wrapped NPC layer context |
| `Templates/NPC/Myrtana/Ardea_City.lrtpldatasc` | 1468 | `536DBB6D82D9FD9A7391A351F6316EA5675F0327A4670C6CF337655D95ABF734` | список NPC-шаблонов |
| `Templates/NPC/Myrtana/Okara_Outdoor.lrtpl` | 152 | `4F9AF8F54E0C80F2E787501802D38A43AC97FE431F308579EEAA35A936B282D3` | без GENOMFLE, version `0x01`, имя `Okara_Outdoor` |
| `Templates/NPC/Myrtana/Okara_Outdoor.lrtpldat` | 182 | `3167E1D4F7FB4CA84FB9B0DE4A2DBFF283ED6574170F598E9132D5F580FC017B` | `ContextBox` содержит leftover ASCII пути |
| `Templates/NPC/Myrtana/Okara_Outdoor.lrtpldatasc` | 16 | `C510D4BC7979AF36665F63CAA8CE8A5787BC487EED23716F76C09133A636294A` | пустой список |
| `Templates/Test/Particles/Particles_Samples/Size.lrtpl` | 68 | `C6798179333F7DC6112ADCA70281417565E5EE259316B22D7ED0BB97A4DE30CA` | без GENOMFLE, 0 свойств |
| `Templates/Test/Particles/Particles_Samples/Size.lrtpldat` | 95 | `887974FE75C78B320B6813563EF44192E114A716C325B7AD43F040FDA10E1ECD` | без GENOMFLE, 0 свойств |
| `Templates/Skills/Skills_Passive/Skills_Passive_ALC.lrtpldat` | 170 | `E50AC520150DE3067484987DBAB447A4DFA416FD8B257ACDC2AA50E336801953` | `ContextBox` = `±FLT_MAX` |
| `Templates/_deleted/_deleted/_deleted.lrtpldatasc` | 59857 | `7897ACAE18455F192A35DFCA9557D58EBD9FF909EDA456EE2A64AEF9A334E538` | большой список `_deleted` |
| `Templates/Items/Items/Items_Story/Potions_Story.lrtpldatasc` | 2526 | `CF21673ABD81E752AB577D9A3B59FBB67D8E3A0696BA67ED16793A6669D7C9CA` | ссылается на отсутствующие `MCMax` / `SCMax` |
| `Templates/NPC/Myrtana/Kьstenregion.lrtpl` | 137 | `1F48C01BDE7FA39A8A53E0FA7234ACCDC602A28B83C701DA6C90BD8FB25B992C` | без GENOMFLE, version `0x51`; копия `K_stenregion.lrtpl` |

`Templates.pak` держит те же 325 / 325 / 328 файлов. 975 путей совпали с loose и дали тот же SHA-256. Path-only отличие то же, что в pak census: pak `Küstenregion*` против loose `Kьstenregion*`.

## 4. Структура `.lrtpl`

Все многобайтные поля little-endian. На всех 325 файлах каркас property-object читается до EOF.

Общий header на корпусе: `01 00 01 01 00 01`, затем имя класса, затем `01 00 00`.

| Вариант | Count | GENOMFLE | object/property version | Свойства |
|---|---:|---|---|---|
| wrapped рабочий | 264 | да, tableOff=62, 5 строк | `0x53` / `0x53` | `SectorPtr` size 0, `IsPersistable=true` |
| unwrapped `0x01` | 36 | нет | `0x01` / `0x01` | те же 2 свойства; имя объекта = stem файла |
| unwrapped `0x01` пустой | 16 | нет | `0x01` / `0x01` | propertyCount 0 |
| unwrapped `0x52` | 6 | нет | `0x52` / `0x52` | 2 свойства |
| unwrapped `0x51` | 3 | нет | `0x51` / `0x51` | 2 свойства |

Контроль wrapped: `Templates\TemplateHeaders.lrtpl`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=62 | измерение корпуса |
| 14 | 6 | header | `01 00 01 01 00 01` | C |
| 20 | 2 | имя класса | индекс `0` = `gCTemplateLayer` | измерение корпуса |
| 22 | 3 | header | `01 00 00` | C |
| 25 | 2 | object version | `0x53` | C |
| 27 | 2 | property system | `0x53` | C |
| 29 | 4 | размер тела | `29` | измерение контроля |
| 33 | 2 | property list version | `0x1E` | C |
| 35 | 4 | propertyCount | `2` | измерение контроля |
| 39 | 10 | `SectorPtr` `bTPOSmartPtr<class gCSector>` size 0 | пустой payload | измерение корпуса |
| 49 | 11 | `IsPersistable` `bool` size 1 | `01` | измерение корпуса |
| 60 | 2 | хвост | `01 00` | C |
| 62 | … | таблица `DEADBEEF` до EOF | 5 строк | измерение корпуса |

Таблица wrapped контроля: `[0] gCTemplateLayer`, `[1] SectorPtr`, `[2] bTPOSmartPtr<class gCSector>`, `[3] IsPersistable`, `[4] bool`.

При property system `0x53` схема `GenomeReader` не читает имя объекта и не пропускает 20 байт. При `0x01` читает length-prefixed имя и 20 байт. На 52 unwrapped `.lrtpl` с version `0x01` имя объекта совпало со stem файла. Смысл 20 байт не доказан; на корпусе они ненулевые.

`SectorPtr` на 309 файлах с свойствами имеет size 0. Список шаблонов лежит в `.lrtpldatasc`.

## 5. Структура `.lrtpldat`

Класс на всех 325 файлах: `eCEntityTemplateContext`. Тот же header `01 00 01 01 00 01` / `01 00 00`.

| Вариант | Count | Size | Свойства |
|---|---:|---:|---|
| wrapped | 264 | 170 | `ID` `bCGuid` size 20 и `ContextBox` `bCBox` size 24 |
| unwrapped с свойствами | 45 | 137 / 157 / 182 | те же 2 свойства |
| unwrapped пустой | 16 | 95 | propertyCount 0; те же 16 слоёв, что пустой `.lrtpl` |

Порядок свойств не фиксирован: 198 файлов `ID` затем `ContextBox`, 111 файлов наоборот.

Контроль wrapped: `Templates\TemplateHeaders.lrtpldat`, tableOff=105, body size 72, таблица 5 строк: `[0] eCEntityTemplateContext`, `[1] ID`, `[2] bCGuid`, `[3] ContextBox`, `[4] bCBox`. Хвост после свойств на контроле `38 00`. На 307 файлах хвост `38 00`, на 18 файлах `25 00`. Смысл хвоста C.

`ID` занимает 20 байт, как в `.lrgeodat`. На корпусе payload часто начинается с нулей и дальше содержит leftover ASCII путей и имён. Как GUID этот payload не доказан.

`ContextBox` — 6 float. На 309 файлах со свойством:

| Вид payload | Count |
|---|---:|
| конечная упорядоченная коробка | 218 |
| конечная точка min=max | 11 |
| все нули | 37 |
| `±FLT_MAX` | 25 |
| leftover ASCII пути/имён | 14 |
| иной payload без конечной коробки | 4 |

Второй копии `ContextBox`, как в рабочем `.lrgeodat`, в `.lrtpldat` нет. Единицы конечной коробки этим паспортом не доказаны; для `.lrgeodat` ранее измерялись сантиметры файла.

## 6. Структура `.lrtpldatasc`

UTF-8 без BOM, кроме двух копий `*stenregion.lrtpldatasc`: там Latin1 `FC` в имени `Küstenregion_Ortega.tple`. Все 328 файлов используют CRLF.

```
[TemplateList]
{guid}:N=FileName.tple
```

На корпусе 6147 строк списка, все совпали с этой формой. 6031 строка имеет `N=0`, 116 строк имеют другое целое. Смысл `N` не доказан.

17 списков пустые. 14 из них имеют соседний `.lrtpl`.

Сверка с соседними `.tple`:

- 6143 имени найдены в той же папке.
- `Potions_Story.lrtpldatasc` ссылается на `Potions_Story_It_Potion_MCMax.tple` и `Potions_Story_It_Potion_SCMax.tple`; этих файлов в loose `Templates` нет.
- Две `*stenregion` ссылаются на `Küstenregion_Ortega.tple` с `FC`; на loose диске лежат `K_stenregion_Ortega.tple` и `Kьstenregion_Ortega.tple`.
- `VFX_Magic_Misc.lrtpldatasc` дважды перечисляет `VFX_Magic_Misc_VFX_Magic_TimeBubble_Target_01.tple`.
- 154 `.tple` в той же папке списком не упомянуты; большая часть выборки — лишние файлы `_deleted`.
- `Maps_Story.lrtpldatasc` пишет `Saturastemplekeys`; на диске файл называется `SaturasTempleKeys`.

Сверка GUID: [LRTPL_GUID_EVIDENCE.md](LRTPL_GUID_EVIDENCE.md). На 6124 строках `{guid}` совпал с Windows GUID первых 16 байт helper header 0 соседнего `.tple`. Header 1 не совпал ни разу. 2 строки TimeBubble не совпали с текущим файлом. 17 найденных `.tple` начинаются с `02 00 00 00` и reader их не разбирает.

## 7. String tables и remapping

Wrapped `.lrtpl` / `.lrtpldat` хранят имена класса и свойств как U16-индексы во внешнюю GENOMFLE-таблицу. Unwrapped файлы хранят length-prefixed Latin1. `.lrtpldatasc` таблиц не имеет.

## 8. References / GUID

`.lrtpl` список шаблонов не хранит. Связь слоя с шаблонами лежит в `.lrtpldatasc`.

`{guid}` в `.lrtpldatasc` на измеренном корпусе совпадает с helper GUID header 0 соседнего `.tple`, не с GUID следующего header. Подробности и исключения: [LRTPL_GUID_EVIDENCE.md](LRTPL_GUID_EVIDENCE.md).

`ID` в `.lrtpldat` — 20 байт, смысл не доказан.

`SectorPtr` на измеренных файлах пуст. Retail `Game.dll` рядом с `gCTemplateLayer` содержит ASCII `Storage layer doesn't have a sector !`.

## 9. Failure cases

Отдельного reader нет. GWE не открывает `.lrtpl` при загрузке шаблонов.

Пустой `.lrtpldatasc` не означает отсутствие `.tple` в папке: у `Okara_Outdoor` список пуст.

## 10. Opaque / unknown

- Смысл байт property-object header кроме измеренных значений.
- Смысл 20 байт после имени объекта при property system `< 0x52`.
- Почему 16 слоёв не имеют свойств `SectorPtr` / `IsPersistable` / `ID` / `ContextBox`.
- Смысл 20-байтного `ID`.
- Смысл хвоста `38 00` / `25 00` в `.lrtpldat`.
- Смысл числа `N` в строке `.lrtpldatasc`.
- Почему часть `ContextBox` хранит leftover ASCII или `±FLT_MAX`.

## 11. Tests and round-trip

Отдельного test project нет. Локальный прогон: разбор 325 `.lrtpl` и 325 `.lrtpldat` до EOF, разбор 328 `.lrtpldatasc`, сверка с `Templates.pak`. Writer этих файлов в GWE нет. Round-trip не измерялся.

## 12. Open questions

- Читает ли Genome Editor `.lrtpldatasc` как основной список слоя.
- Почему две строки TimeBubble хранят GUID, которых нет в текущем `.tple`.
- Почему `Potions_Story` ссылается на два отсутствующих `.tple`; этих GUID нет и среди loose `.tple`.
- Паспорт `.lrgeo` записан: [../lrgeo/README.md](../lrgeo/README.md).

## 13. История

- 2026-12-23: измерен локальный корпус `.lrtpl` / `.lrtpldat` / `.lrtpldatasc`, паспорт первого прохода. `Templates.pak` совпал с loose кроме encoding `Küstenregion`.
- 2026-12-23: DEC-06-LRTPL-EVIDENCE сверил GUID списка с helper header `.tple`. См. [LRTPL_GUID_EVIDENCE.md](LRTPL_GUID_EVIDENCE.md).
