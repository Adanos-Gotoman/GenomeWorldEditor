# SECDAT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода. Раскладка рабочего `.secdat` на 297 локальных файлах имеет статус B. Статус A не ставится: нет test project.  
**Reader эталона:** `SecDat.Read`.  
**Правило:** известная раскладка `SecDat` заново не разбиралась. Паспорт сводит уже используемые offsets, корпус и failure cases.

Связанные документы: runtime load order [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md). Контейнер [../genomfle/README.md](../genomfle/README.md). Соседний `.sec` — заголовок `gCSector`, не список слоёв. См. [../sec/README.md](../sec/README.md). Соседний `.lrent` — заголовок `gCDynamicLayer`; список хранит stems `.lrentdat`. См. [../lrent/README.md](../lrent/README.md).

## 1. Scope и варианты

`.secdat` — список имён слоёв сектора: сначала `.lrentdat`, затем `.node`. Payload сущностей, ContextBox и mesh здесь не хранятся. Файл в секторе потому, что его stem записан в этом списке.

Текущая справка `gwe_gameformats.txt` описывает `.secdat` как список имён слоёв. Измерения оставляют ContextBox в `.lrgeodat`.

Наблюдавшиеся варианты loose `D:\Data\Data\Projects_compiled` (297 файлов):

| Вариант | Count | `SecDat.Read` |
|---|---:|---|
| `GENOMFLE` + inner `0x1B`, таблица до EOF | 294 | Success |
| без `GENOMFLE`, raw `[U16 0x1B][counts][length-prefixed names]` до EOF | 3 | Success |

Все 297 файлов лежат под `Projects_compiled`: 296 в `G3_World_01`, 1 в `G3_StartUp`. У каждого есть соседний `.sec` с тем же stem.

Соседний `.sec` на этом корпусе — другой контейнер:

| Вариант `.sec` | Count | `SecDat.Read` |
|---|---:|---|
| `GENOMFLE`, size 365, tableOff=144, payload `01 00 01 01` | 294 | `bad lrentdatCount=16777473` |
| без `GENOMFLE`, начинается с property-object `gCSector` | 3 | `not a secdat/sec container` |

`ProjectChain` перечисляет `*.secdat`, не `*.sec`.

## 2. Источники знаний

- `SecDat.Read` / `SecDat.Write` / `SecDat.DropStems`
- `ProjectChain`, `WorldCompile`, `SectorStamp`, Sector Data
- DEC-00R §3.2 / inventory SECDAT
- `gwe_gameformats.txt` как исходная формулировка; поздние измерения её уточняют
- Локальный прогон 2026-12-23 на Debug `Formats.dll` 303104 байт, собранной в `%TEMP%` (0 ошибок, существующие CS8632)

Локальные деревья g3dit / genome-re на машине по-прежнему не найдены.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.secdat` | 53 | `B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A` | wrapped, lrent=1 node=0, tableOff=26 |
| `Projects_compiled/G3_World_01/World/Story_Xardas/Story_Xardas.secdat` | 49 | `0B3E3C7F7A5D48365B7E9D0394FD0FA407AC7AEA0EBCC52FD1B75C44C88C1177` | самый короткий wrapped, lrent=1 node=0 |
| `Projects_compiled/G3_World_01/Start_Points/Start_Points.secdat` | 54 | `FDE587FF92DC9387F392CE6BDC0E26DFFC3642C6E6AA2A88175414AD02CF5D21` | wrapped, lrent=0 node=1 |
| `Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03.secdat` | 90 | `7A11BC6D6499BB6C9698A3A56CCCF49885697D96FE92D9030EDE335DF393CF04` | wrapped, lrent=0 node=1 `..._SHyb` |
| `Projects_compiled/G3_World_01/Myrtana/Ardea_City/G3_Myrtana_01_Ardea_NPC_01/G3_Myrtana_01_Ardea_NPC_01.secdat` | 98 | `4DD2A32F132F8FFEC77596122332F128DCCA12479D1E45622ACC287019AE1E26` | wrapped, lrent=1 node=1 `..._SHyb` |
| `Projects_compiled/G3_World_01/World/_Level/G3_World_Lowpoly_01_Levelmesh_01/G3_World_Lowpoly_01_Levelmesh_01.secdat` | 147 | `2562D9E13440A5A5F636585710BA4135989B6A631CF6E2F3DA614179936225D1` | wrapped, lrent=1 node=2 |
| `Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.secdat` | 83608 | `E460310CDB9742B0793E0C5DCB8624729C0D7354B39E292B2AB119C71EC22F8A` | wrapped, lrent=1 node=2177, tableOff=4380 |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX.secdat` | 67 | `7725032BE4FD0BAE4EC93217D2847B9D5A7368BFCB4AFD1F96E0523F10698920` | raw, lrent=1 node=1 |
| `Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.secdat` | 57 | `B98864011E439C85B7CD3167055A8B727EB1320D759085A063564F1451F726D1` | raw, lrent=1 node=0 |
| `Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01.secdat` | 93 | `115921D71C41CB6D04AE2A4725BCFE58BDB3EA591F10F609C01D231A8DFE5008` | raw, lrent=1 node=1 |
| `Projects_compiled/G3_World_01/Myrtana/Kap_Dun_City/KapDun_Pr_asentation/KapDun_Pr_asentation.secdat` | 86 | `B6E2A2C37EA4661E53FCE18F190E0762DC4E42BEC37AD6DC7B248F3CD6C60FA3` | wrapped; имена в таблице с U+00E4 |
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.sec` | 365 | `389D71B408CFD967CB89A31FF3500AE690DD887CB4BB2AA68EAA5586E7C41D31` | соседний `.sec`, не список слоёв |
| `Projects_compiled/G3_World_01/Start_Points/Start_Points.sec` | 365 | `7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001` | самый частый wrapped `.sec`, 239 копий |

Второй KapDun-каталог `KapDun_Prдasentation` содержит byte-identical `.secdat` с тем же SHA-256.

## 4. Структура рабочего wrapped файла

Контроль: `CPT_Quest_NPC_01.secdat`.

### 4.1 Заголовок и списки

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=26 | B |
| 14 | 2 | inner version | `0x1B` | B |
| 16 | 4 | lrentdatCount | 1 | B |
| 20 | 4 | nodeCount | 0 | B |
| 24 | 2×N | U16 индексы: сначала lrent, затем node | индекс 0 | B |
| tableOff | … | таблица `DEADBEEF` до EOF | 1 строка `CPT_Quest_NPC_01` | B |

На 294 wrapped файлах `tableOff = 24 + 2×(lrentdatCount+nodeCount)`. Списки заканчиваются ровно на `DEADBEEF`. Inner version на корпусе всегда `0x1B`. Wrapper version всегда 1.

`SecDat.Read` inner version не сверяет с `0x1B`. На этом корпусе другого значения нет.

### 4.2 Raw файл

Контроль: `G3_Myrtana_01_Faring_VFX.secdat`.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 2 | version | `0x1B` | B |
| 2 | 4 | lrentdatCount | 1 | B |
| 6 | 4 | nodeCount | 1 | B |
| 10 | … | U16 len + Latin1, сначала lrent, затем node | `G3_Myrtana_01_Faring_VFX`, `G3_Myrtana_01_Faring_VFX_Spat` | B |

Все 3 raw файла читаются до EOF. В raw-ветке нет `DEADBEEF` и нет индексной таблицы.

## 5. String tables и remapping

Wrapped файл хранит stems как строки внешней GENOMFLE-таблицы. Индекс в списке указывает в эту таблицу.

Имена на корпусе — stems без пути и без расширения `.node` / `.lrentdat`. `SecDat.Stem` снимает leaf и extension, если они всё же встретятся.

Raw файл хранит те же stems как length-prefixed Latin1.

На контроле SysDyn `G3_World_01` таблица содержит 2178 строк: один lrent stem и 2177 `*_CStat` stems. `tableOff=4380` = `24 + 2×2178`.

## 6. References / GUID

`.secdat` GUID не хранит. Ссылка — stem слоя. Разрешение в файл делает вызывающий код: sibling `stem.node` / `stem.lrentdat` в каталоге сектора.

На 295 файлах оба имени списка находятся рядом с `.secdat`. Два byte-identical KapDun `.secdat` называют `KapDun_Präasentation` / `KapDun_Präasentation_Spat` (U+00E4). На диске те же stems записаны иначе: `KapDun_Pr_asentation` и `KapDun_Prдasentation` (U+0434). Это повреждение имён каталога/файлов, не отказ `SecDat.Read`.

Неоднозначный stem reader не разрешает: он только возвращает строки.

## 7. Инварианты корпуса 2026-12-23

Прогон `SecDat.Read` на `Formats.dll` 303104 байт: 297 Success, 0 Failure.

| Проверка | Результат |
|---|---|
| lrentdatCount | 0 у 197 файлов, 1 у 100, больше 1 нет |
| nodeCount | 0 у 69, 1 у 226, 2 у Lowpoly Levelmesh, 2177 у SysDyn `G3_World_01` |
| пустые списки одновременно | 0 |
| пустые имена после разбора | 0 |
| `.sec` рядом с тем же stem | 297 |

`SecDat.Read` для `.sec` на всех 297 файлах падает. 294 wrapped `.sec` имеют size 365 и 4 различных SHA-256; payload после GENOMFLE начинается с `01 00 01 01`. Раскладка `.sec`: [../sec/README.md](../sec/README.md).

## 8. Failure cases текущего `SecDat.Read`

На 297 `.secdat` отказов нет.

Ожидаемые отказы соседних `.sec`:

- wrapped `.sec`: reader принимает GENOMFLE и читает offset 16 как `lrentdatCount`; байты property-object дают `16777473`
- raw `.sec` `gCSector`: `not a secdat/sec container`

`ReadStringTable` при плохом offset возвращает пустую таблицу, и `ReadEntry` тогда даёт пустые имена. На этом корпусе пустых имён нет.

## 9. Opaque / unknown

- Смысл inner version кроме наблюдаемого `0x1B`.
- Раскладка соседнего `.sec` вынесена в [../sec/README.md](../sec/README.md).
- Raw `.secdat` читается тем же `DoLoadData@gCSector`: при пустом table pointer `Read@eCArchiveFile` берёт length-prefixed `bCString`. См. [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md).
- `Projects_compiled.pak33` содержит 297 `.secdat`; контроль `CPT_Quest_NPC_01.secdat` совпал с loose. См. [../pak/README.md](../pak/README.md).

## 10. Tests and round-trip

Harness `tests/GenomeWorldEditor.Vortice.Formats.Tests` проверяет контроли CPT / Lowpoly / Faring / StartUp и retail bytes load order. См. [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md). Первый проход: 297 успешных `SecDat.Read`.

`SecDat.Write` всегда пишет GENOMFLE + `0x1B`. На контролях `CPT_Quest_NPC_01`, `Start_Points` и SysDyn `G3_World_01` повторная запись во временный каталог дала byte-identical буфер. Raw `Faring_VFX` после `Write` стал wrapped size 94; списки имён сохранились. Корпусный round-trip всех 297 файлов не измерялся. Пустая таблица writer пишет flag `0`; на этом корпусе пустых `.secdat` нет.

## 11. Open questions

- Раскладка `.sec` / `gCSector` записана в [../sec/README.md](../sec/README.md).
- Почему три сектора остались без GENOMFLE.
- Hash-census `Projects_compiled.pak33`: все pak `.secdat` совпали с loose по содержимому; KapDun в pak назван `Präasentation` (U+00E4), на loose диске `Prдasentation` (U+0434). См. [../pak/README.md](../pak/README.md).
- Как editor/runtime должен сопоставлять KapDun stem с повреждёнными именами на диске.
- Runtime load order закрыт в [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md). Playtest не заявляется.

## 12. История

- 2026-12-23: census 297 `.secdat` / 297 `.sec`, паспорт первого прохода.
- 2026-12-23: паспорт соседнего `.sec` записан в [../sec/README.md](../sec/README.md).
- 2026-12-24: retail `DoLoadData@gCSector` читает `.secdat` в файловом порядке; wrapped индексы резолвятся через `eCArchiveFile+0x18`. См. [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md).

## 13. DEC-47 reconciliation (2026-12-25)

Первый проход называл списки `.secdat` stems `.lrentdat` и `.node`, потому что так называются поля `SecDat` и соседние entity-payload файлы GWE. Retail `ImportDynamicLayer` дописывает `.lrent`, `ImportGeometryLayer` дописывает `.lrgeo`. Data files остаются `.lrentdat` / `.lrgeodat`. Корпус, KapDun и текущий `RevealPayloadName` измерены в [SECTOR_DATA_MANIFEST_RESOLUTION.md](SECTOR_DATA_MANIFEST_RESOLUTION.md). Имена KapDun не нормализовались.
