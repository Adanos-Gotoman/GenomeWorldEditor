# NODE 0x38 / 0x48 — проверка bounded reader

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец проверки:** Grok  
**Тикет:** `DEC-17-NODE-3848-BOUNDED-READER`  
**HEAD первой проверки:** `8d9e349`  
**HEAD повторной проверки:** `ed1c393`  
**Правило:** `UnwrappedNode3848File.cs` и `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs` не редактировались.  
**DEC-22 addendum:** 2026-12-24 runtime framing / writer parity. См. §9.
**DEC-25 addendum:** 2026-12-24 outer-open framing. `ReadFile` получает offset 2. См. §10.
**DEC-28 addendum:** 2026-12-25 runtime outcome after offset-2 `ReadFile`. См. §11.

Связанные документы: [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md), [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md), [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md), [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md).

## 1. Что проверялось

Независимая проверка first-pass reader `UnwrappedNode3848File.Read` на семи retail-файлах паспорта.

- Сборка WPF Debug и полный Formats.Tests на текущем HEAD.
- Прямой вызов reader на каждом из семи файлов.
- Независимый walk string table до remaining I32.
- Контроль двух Spat-файлов без таблицы.
- Landscape_02: stored `table[0]` и nested collision second-name index 1.

Reader и harness не менялись. Sector Data и world loading не подключались.

## 2. Сборка и harness

| Проверка | Результат |
|---|---|
| WPF Debug build | exit 0, 0 ошибок, 90 существующих предупреждений |
| Formats.Tests compile | 2 существующих предупреждения CS8600 в `Program.cs:56` и `Program.cs:540` |
| Formats.Tests run | abort на `Program.cs:680` |

Точный отказ harness:

```
Unhandled exception. System.IO.InvalidDataException: D:\Data\Data\Projects_compiled\G3_World_01\Nordmar\_Level\G3_Nordmar_01_Levelmesh_02\G3_Nordmar_Landscape_Locations_01_ADD_SpG.node: string table entry exceeds boundary (length 21) at 0x33
   at GenomeWorldEditor.Dx11.Formats.World.UnwrappedNode3848File.Reader.LpStringWithin(Int32 end, String field) in D:\GWE\RisenEditor\GenomeWorldEditor.Vortice.Formats\World\UnwrappedNode3848File.cs:line 335
   at GenomeWorldEditor.Dx11.Formats.World.UnwrappedNode3848File.Read(Byte[] data, String source) in D:\GWE\RisenEditor\GenomeWorldEditor.Vortice.Formats\World\UnwrappedNode3848File.cs:line 99
   at Program.<Main>$(String[] args) in D:\GWE\RisenEditor\tests\GenomeWorldEditor.Vortice.Formats.Tests\Program.cs:line 680
```

Синтетические fixture `0x38` / `0x48` без таблицы прошли: harness дошёл до corpus loop. Faring VFX Spat в corpus тоже читается, потому что Offset5 = 1 и таблицы нет. Первый table-файл Nordmar останавливает harness.

## 3. Reader на семи файлах

Прямой вызов `UnwrappedNode3848File.Read` на тех же байтах:

| Файл | Size | SHA-256 | Reader |
|---|---:|---|---|
| Faring VFX Spat | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | OK: ver `0x38`, table 0, ents 1, classes 0, props 0, links 0, EOF, empty name |
| Nordmar Landscape Locations ADD | 3136 | `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A` | FAIL: `string table entry exceeds boundary (length 21) at 0x33` |
| Vangard Magic Barrier | 3244 | `9053F3257548B4C5DB2B2998FDB68CC8853A9888187A397F34C8FB758F8360B6` | FAIL: `string table entry exceeds boundary (length 21) at 0x39` |
| Landscape_02 | 516793 | `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792` | FAIL: `string table entry exceeds boundary (length 47) at 0x2AD` |
| watertest | 2702 | `847325DB2BA57DF9E5463D1B1E03BC4F5637813CB243025D64ACDEA29965BA6E` | FAIL: `string table entry exceeds boundary (length 21) at 0x2C` |
| Water Depth | 40210 | `86E5BAE33F54C0D0BDCDE0645D24EFE933B6C5BBCAA2271429F5E0BC97EB2D7F` | FAIL: `string table entry exceeds boundary (length 18) at 0x9C` |
| MoraSul Lights Spat | 419 | `A99C4F8F5ACAE5247AAD15FC7908CD33ABB2ECB543732B6F21DF39CD2308F867` | OK: ver `0x48`, table 0, ents 1, classes 0, props 0, links 0, EOF, empty name |

Два Spat-файла без таблицы читаются как length-prefixed имена. Entity 0 на обоих пустой. Counts совпадают с паспортом: 1 / 0 / 0 / 0, leftover 0.

На пяти table-файлах reader не доходит до entity records, поэтому version/entity/class/declared-property/link counts, per-entity raw preservation и body/property-name encoding на этих файлах reader-ом не подтверждены.

Независимый walk тех же семи файлов по-прежнему доходит до EOF leftover 0 и даёт паспортные counts: Faring 1/0/0/0, Nordmar 3/3/17/2, Vangard 3/3/18/2, Landscape_02 286/747/4698/285, watertest 3/2/11/2, Depth 38/72/396/37, MoraSul 1/0/0/0.

## 4. Причина отказа: Offset5 — число записей, не размер в байтах

Reader считает границу таблицы так:

```
tableStart = позиция после lp Root
tableEnd = tableStart + Offset5 - 1
```

Это трактует `Offset5 - 1` как число байт. Измерение исходных байт даёт другое:

| Файл | Offset5 | tableStart | reader tableEnd | walked entries | walked tableEnd | walked table bytes |
|---|---:|---:|---:|---:|---:|---:|
| Nordmar ADD | 49 | 15 | 63 | 48 | 1149 | 1134 |
| Vangard Barrier | 53 | 15 | 67 | 52 | 1224 | 1209 |
| Landscape_02 | 689 | 15 | 703 | 688 | 27001 | 26986 |
| watertest | 43 | 15 | 57 | 42 | 946 | 931 |
| Water Depth | 148 | 15 | 162 | 147 | 4994 | 4979 |

На всех пяти table-файлах `Offset5 = walked entry count + 1`. Байтовый размер таблицы больше `Offset5 - 1`. Корпус [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md) уже хранит эти числа как колонку Table: 48, 52, 688, 42, 147.

Формулировка паспорта `Offset5 = tableSize + 1` совпадает с измерением только если `tableSize` читать как число записей. Reader прочитал её как байтовый размер.

Контроль Nordmar, offsets после lp `Root` на 15:

| Offset | Байты | Независимый смысл |
|---:|---|---|
| 15 | `00 00` | table[0] пустая строка |
| 17 | `1E 00` + 30 байт | table[1] `G3_Nordmar_Dungeon_SP01_S01_01` |
| 49 / `0x31` | `15 00` | длина следующей записи 21 |
| 51 / `0x33` | `eCVisualMeshStatic_PS` | reader уже прочитал U16 length и отвергает 21 байт, потому что 51+21=72 > reader tableEnd 63 |
| 1149 | remaining `1983` | walked table end; remaining равен байтам после поля remaining |
| 1159 | entity 0 | паспортный старт первой сущности |

Остальные четыре отказа совпадают с той же границей:

- Vangard: reader tableEnd 67, отказ на `0x39` после length 21 у `eCVisualMeshStatic_PS`.
- watertest: reader tableEnd 57, отказ на `0x2C`.
- Water Depth: reader tableEnd 162, отказ на `0x9C` для length 18 `StaticLightingType`.
- Landscape_02: reader tableEnd 703, отказ на `0x2AD` для length 47 `{67C84967-02B5-4E9C-B7A8-F7E22F674F2B}_10.xcmsh`.

После независимого конца таблицы remaining / walkedCount / U16 0 совпадают с паспортом. Entity 0 offsets тоже совпадают: Nordmar 1159, Vangard 1234, Landscape_02 27011, watertest 956, Depth 5004.

## 5. String table mapping, пока reader не читает таблицу

Независимый walk:

- Landscape_02 stored `table[0] = 'G3_Myrtana_Landscape_02_0'`. Index 0 по-прежнему reserved empty.
- Landscape_02 table count 688. Последняя запись: `{67C84967-02B5-4E9C-B7A8-F7E22F674F2B}_99.xnvmsh`.
- Первая collision shape Landscape_02, entity 3, class start 29587: nested name index 37 = `eCCollisionShape`, second-name index 1 = `table[0]` = `G3_Myrtana_Landscape_02_0`.
- Entity 4 повторяет second-name index 1.

Harness assertion `landscape02Parsed.StringTable[0] == "G3_Myrtana_Landscape_02_0"` на текущем reader не исполняется: Landscape_02 падает раньше, на границе таблицы.

Два Spat-файла таблицы не имеют. Reader на них возвращает пустой `StringTable` и пустое имя entity 0, что совпадает с length-prefixed пустым именем.

## 6. Что reader не проверил на table-файлах

Из-за отказа на таблице не подтверждены reader-ом:

- version / entity / class / declared-property / link counts пяти table-файлов
- exact EOF и per-entity raw preservation этих пяти файлов
- 1-based index mapping entity/class/property names
- body/property-name encoding
- Landscape_02 reserved index 0 через API reader

Независимый source walk эти counts и Landscape_02 mapping подтверждает. Это не заменяет успешный reader pass.

Синтетические fixture `0x38` / `0x48` в harness не содержат string table, поэтому они не ловят эту ошибку.

## 7. Вывод

`UnwrappedNode3848File.Read` на HEAD `8d9e349` читает только два no-table Spat-файла. Пять retail-файлов со словарём отвергаются на границе string table.

Причина измерена: reader использует `Offset5 - 1` как байтовую длину таблицы. На корпусе `Offset5 - 1` равно числу length-prefixed записей.

ChatGPT владеет исправлением reader и harness. После исправления нужна повторная независимая проверка семи файлов: counts, EOF, raw records, table mapping, no-table lp names и полный Formats.Tests.

Runtime `ReadNodesV56` parity и writer остаются недоказанными. Интеграция в Sector Data не выполнялась.

## 8. Повторная проверка после исправления Offset5

**Дата:** 2026-12-24  
**HEAD:** `ed1c393`  
**Правило:** `UnwrappedNode3848File.cs` и `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs` не редактировались.

ChatGPT исправил reader в `f6277ac`: `Offset5 - 1` теперь читается как число length-prefixed записей таблицы, с проверкой, что это число помещается в оставшийся файл. Синтетические table/index/EOF fixture для `0x38` и `0x48` добавлены в `de43c2c`. Docs commit `3791d40`. Входящие коммиты `ad3d664` / `429cd9c` / `ed1c393` меняли только `docs/re/static_entity_factory/README.md` и `gwe_changelog.txt`.

Первый проход §1–§7 остаётся историей отказа на HEAD `8d9e349`.

### 8.1 Сборка и harness

| Проверка | Результат |
|---|---|
| WPF Debug rebuild | exit 0, 0 ошибок, 90 существующих предупреждений |
| Formats.Tests compile | 2 существующих предупреждения CS8600 в `Program.cs:56` и `Program.cs:552` |
| Formats.Tests run | exit 0 |

Harness напечатал:

```
Proxy parser/resolver tests passed.
PropertyID candidate index tests passed.
Synthetic format-gap rejection tests passed.
Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed.
Local corpus format-gap tests passed.
Runtime Game.dll control tests passed.
Runtime SharedBase.dll control tests passed.
Runtime Engine.dll control tests passed.
```

Corpus pass стоит на `Program.cs:717`. Harness assertion `landscape02Parsed.StringTable[0] == "G3_Myrtana_Landscape_02_0"` на этом HEAD исполняется.

### 8.2 Reader на семи файлах

Прямой вызов `UnwrappedNode3848File.Read` на тех же байтах. Counts совпали с паспортом. `ConsumedBytes` равен размеру файла. Каждый `RawRecord` найден в исходных байтах. `SecondName == Name`. `InnerName == Name` при `BodyVersion == 1`. Имена Latin1/printable. Entity 0 пустой.

| Файл | Ver | Table | Ents | Classes | Props | Links | EOF | Reader |
|---|---|---:|---:|---:|---:|---:|---|---|
| Faring VFX Spat | `0x38` | 0 | 1 | 0 | 0 | 0 | 330/330 | OK, empty name |
| Nordmar ADD | `0x38` | 48 | 3 | 3 | 17 | 2 | 3136/3136 | OK |
| Vangard Barrier | `0x48` | 52 | 3 | 3 | 18 | 2 | 3244/3244 | OK |
| Landscape_02 | `0x48` | 688 | 286 | 747 | 4698 | 285 | 516793/516793 | OK |
| watertest | `0x48` | 42 | 3 | 2 | 11 | 2 | 2702/2702 | OK |
| Water Depth | `0x48` | 147 | 38 | 72 | 396 | 37 | 40210/40210 | OK |
| MoraSul Lights Spat | `0x48` | 0 | 1 | 0 | 0 | 0 | 419/419 | OK, empty name |

Два Spat-файла без таблицы: `StringTable` пустой, entity 0 хранит length-prefixed пустое имя.

Landscape_02 stored `table[0] = 'G3_Myrtana_Landscape_02_0'`, last table `{67C84967-02B5-4E9C-B7A8-F7E22F674F2B}_99.xnvmsh`, entity 0 empty, last entity `G3_Myrtana_Landscape_02_99`.

### 8.3 Независимый walk

Независимый walk тех же семи файлов: leftover 0, hashes не изменились, entity 0 offsets 25 / 1159 / 1234 / 27011 / 956 / 5004 / 25. Remaining offsets table-файлов: Nordmar 1149/1983, Vangard 1224/2016, Landscape_02 27001/489788, watertest 946/1752, Depth 4994/35212.

Nested counts: Nordmar 2/26, Vangard 1/15, Landscape_02 835/12525, watertest 1/15, Depth 36/540.

Landscape_02 первая nested collision: name `eCCollisionShape`, second-name `G3_Myrtana_Landscape_02_0`. Это подтверждено независимым walk. Reader оставляет nested collision tails opaque, поэтому nested second-name через API reader не проверялся.

Контрольный dump `OpaqueTail` Landscape_02 напечатал `tail=1686 bodyPrefix=20`, затем ложный nested parse `ver=63 shapes=6 nameIdx=257`. Этот dump невалиден: nested layout не начинается с U16 version на offset 0 хвоста и не хранит индексы на offsets 8/10. Авторитет — независимый walk.

### 8.4 Вывод повторной проверки

После `f6277ac` reader читает все семь retail-файлов до EOF и воспроизводит паспортные counts, raw records, table mapping и no-table length-prefixed names.

DEC-17 не принимается для Sector Data / world loading. Runtime `ReadNodesV56` parity и writer остаются недоказанными. Nested collision tails остаются opaque. Интеграция в редактор не выполнялась.

## 9. DEC-22 addendum — runtime framing and writer parity (2026-12-24)

**Ticket:** DEC-22  
**HEAD measurement:** `1fc3cf2`  
**Rule:** `UnwrappedNode3848File.cs`, Formats.Tests `Program.cs` and the `0x53` writer were not edited. Sector Data / world loading were not wired. Previous §§1–8 are unchanged.

### 9.1 Retail and editor ReadNodes dispatch

Retail `ReadNodes@eCGeometrySpatialContext` `0x21C080`, after unwrapped open:

- `0x21C353` read U16 version
- `cmp ax, 0x38` at `0x21C366`: version `< 0x38` → `ReadNodesOld` `0x21B9C0`
- `cmp ax, 0x53` at `0x21C37D`: version `< 0x53` → `ReadNodesV56` `0x21BC30`
- else → `ReadNodesV83` `0x21BE70`

Editor `ReadNodes` `0x320D00`, same unwrapped window at `0x321256`:

- read U16 version
- `cmp ax, 0x38` at `0x32126F`: `< 0x38` → `ReadNodesOld` `0x320220`
- `cmp ax, 0x53` at `0x321280`: `< 0x53` → `ReadNodesV56` `0x3205D0`
- else → `ReadNodesV83` `0x320960`

Unwrapped `0x38` / `0x48` therefore enter `ReadNodesV56` on both retail and editor. Status B.

### 9.2 ReadFile / ReadNodesV56 frame

Retail `ReadFile@bCPOStream` `0x57B50` and editor `0x6EAB0`: read U16, require `== 1`, then read I32 payload size and copy that many bytes.

Retail `ReadNodesV56` `0x21BC30` and editor `0x3205D0`: construct `bCPOStream`, call `ReadFile`, then read I32 entity count from the memory stream.

### 9.3 Unwrapped sample headers versus that frame

| File | Size | SHA-256 | Head | I32@4 as ReadFile size | payload@8 |
|---|---:|---|---|---|---|
| Faring VFX Spat `0x38` | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | `38 00 01 00 01 01 00 00 00 04 00 52 6f 6f 74` | 257, fits | `00 04 00 52 6f 6f 74` |
| Nordmar ADD `0x38` | 3136 | `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A` | `38 00 01 00 01 31 00 00 00 04 00 52 6f 6f 74` | 12545, does not fit | `00 04 00 52 6f 6f 74` |
| Landscape_02 `0x48` | 516793 | `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792` | `48 00 01 00 01 b1 02 00 00 04 00 52 6f 6f 74` | 176385, fits | `00 04 00 52 6f 6f 74` |

Unwrapped files store U16 version, U16 1, U8 1, I32 Offset5, then length-prefixed `Root`. They do not store the `ReadFile` U16 `== 1` + I32 payload-size envelope. Even when I32@4 fits, payload starts with `00` + lp `Root`, not I32 entityCount. Runtime `ReadNodesV56` parity remains unproven. Status B for the mismatch.

Current reader API `UnwrappedNode3848File.Read` remains a separate bounded file reader. It is not a `ReadFile`/`ReadNodesV56` implementation.

### 9.4 Nested collision versus native writer

Passport nested container remains the file authority. This pass reconfirmed:

- Nordmar nested container at offset 2310: `29 00 02 00 00 00` then shape marker `01 00 01 01 00 01`.
- Landscape_02 first measured `0x3F` container candidate at 29691: `3f 00 06 00 00 00` then `01 00 01 01 00 01`.

Native writers, retail and editor:

- `Write@eCCollisionShape_PS` writes U16 `0x3F`, then I32 count of shapes whose skip-byte is 0, then per-shape writes. Retail `0x17FF00`, editor `0x2612B0`.
- `Read@eCCollisionShape_PS` reads U16 version, I32 count, per-shape reads; if version `< 0x3F` and `>= 0x29` reads an extra I32 and extra shape reads; if version `>= 0x3E` reads an extra Bool. Retail `0x17FDE0`, editor `0x261110`.
- `Write@eCCollisionShape` writes U16 `0x4A`, then shape-type payload. Retail `0x18BFE0`, editor `0x2420A0`.
- `Read@eCCollisionShape` reads U16 version and stores it; version `< 0x1C` takes an older path. Retail `0x18BD30`, editor `0x241CF0`.

Unwrapped nested shapes have no class version `0x4A`, class id or `DEADC0DE` (passport §7). Current native `0x53`-era collision writer is therefore not the unwrapped nested writer. `0x38` nested container version `0x29` is also not the current PS writer version `0x3F`. Nested writer contract remains unproven. Nested tails stay opaque in `UnwrappedNode3848File`. Offsets after the measured container/shape prefix were not guessed.

### 9.5 Conclusion

Runtime `ReadNodesV56` / `ReadFile` framing does not match the seven unwrapped samples. Native collision writer does not emit the measured unwrapped nested layout. Writer parity and round-trip are unproven. DEC-17 / DEC-22 are not accepted for Sector Data or world loading. `0x53` writer was not modified.

## 10. DEC-25 addendum — outer-open framing resolution (2026-12-24)

**Ticket:** DEC-25  
**HEAD measurement:** `6e341a7`  
**Rule:** previous §§1–9 are unchanged. `UnwrappedNode3848File.cs`, Formats.Tests `Program.cs` and the `0x53` writer were not edited. Sector Data / world loading were not wired. No `0x38` / `0x48` writer was implemented.

DEC-22 recorded that unwrapped `0x38` / `0x48` headers do not match a `ReadFile` envelope if `ReadFile` is assumed to receive the raw file start. This pass traces Open / `ReadNodes` / `ReadNodesV56` and shows that `ReadFile` receives the stream after the U16 version, at file offset 2.

### 10.1 Binaries

Retail and editor hashes match DEC-20 §15.1 and `UNWRAPPED_RUNTIME.md` §1. Image bases unchanged.

| File | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Data\Data\Engine.dll` | 10809344 | `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` |
| `D:\Data\Data\SharedBase.dll` | 1144320 | `564DE19356495F713CDCED3FAE3E8B49F17B6C25DFF3070C16B5FD915ECD9309` |
| `D:\Data\Data\Genome.exe` | 4343296 | `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7` |

Retail Engine has no `zlib` / `inflate` string. Editor Engine has `inflate` at file offset 7309329. The measured NODE Open / `ReadNodes` path does not call decompression for these samples. Editor Engine has no ASCII or UTF-16 `GENOMFLE` string; Open still compares the 8-byte magic via immediates `0x4F4E4547` / `0x454C464D`.

### 10.2 Retail Open and ReadNodes

Retail `Open@eCArchiveFile` `0x2A7280`, access mode 0:

- reads 8 bytes
- if the 8 bytes are not `GENOMFLE`, path `0x2A7416` seeks `0,0,0` via vtable `+0x10`
- wrapped unwrap happens only when the second argument `== 1` (`cmp byte ptr [ebp+0xc], 1` at `0x2A7345`)
- unwrapped NODE is not decompressed and is left at file start

Retail `ReadNodes@eCGeometrySpatialContext` `0x21C080`:

- if already open (`cmp al, 1` at `0x21C1F8`), jump `0x21C353`
- else Open via vtable `+0x3C` with unwrap argument 1
- read 8 bytes; if not `GENOMFLE`, jump `0x21C339` seek `0,0,0` via vtable `+0x10`
- `0x21C353` reads U16 version via IAT `0x396630` (`??5bCIStream@@QAEAAV0@AAG@Z`)
- `cmp ax, 0x38` at `0x21C366`; `cmp ax, 0x53` at `0x21C37D`; `< 0x53` calls `ReadNodesV56` at `0x21C38C`

There is no seek between the version read and `ReadNodesV56`. After the version U16 is consumed, the stream is at file offset 2.

### 10.3 Editor Open and ReadNodes

Editor `Open@eCArchiveFile` `0x3CB9A0`: if the 8-byte magic is not `GENOMFLE`, path `0x3CBB73` seeks `0,0,0` via vtable `+0x20`. Wrapped unwrap is the `GENOMFLE` path only.

Editor `ReadNodes` `0x320D00`:

- `0x320D66` vtable `+0x30`; if already open, `0x320D75` vtable `+0x48`
- `0x320FD1` is `IsEmpty` of a filename string, not the already-open test. If the filename is empty, jump `0x321256`
- if the filename is not empty, `0x320FE1` / `0x320FF4` call vtable `+0x30`; if that returns not 1, jump `0x3210DE` Open via vtable `+0x40` with unwrap argument 1 (`r9b, 1`)
- read 8 bytes; if not `GENOMFLE`, `0x321217` seeks `0,0,0` via vtable `+0x20` (`xor r8d, edx`)
- `0x321256` reads U16 version via IAT `0x6EFD18`
- `cmp ax, 0x38` at `0x32126F`; `cmp ax, 0x53` at `0x321280`; V56 call at `0x321286`

The earlier working note that treated `0x320FD1 cmp al, 1` as already-open was wrong. The already-open / Open path is `0x320D66` / `0x320FE1` / `0x3210DE`. After the unwrapped seek, version is read from the raw file start.

### 10.4 ReadNodesV56 receives offset 2

Retail `ReadNodesV56` `0x21BC30`: construct `bCPOStream` via IAT `0x396518`, call `ReadFile` via IAT `0x396F80` (`SharedBase.dll!?ReadFile@bCPOStream@@QAE_NAAVbCIStream@@@Z`), then read I32 count via IAT `0x396640`. No seek.

Editor `ReadNodesV56` `0x3205D0`: construct `bCPOStream` via IAT `0x6EFDA0`, `call qword ptr [rip+0x3d0c48]` at `0x180320612` resolves to IAT RVA `0x6F1260` = `ReadFile@bCPOStream`. Then I32 count via IAT `0x6EFCD8`. No seek.

`ReadFile` therefore receives the stream at offset 2, not the raw file start. The DEC-22 table that interpreted I32@4 as a `ReadFile` size from the raw file start assumed the wrong stream position. That assumption is now measured false. The remaining mismatch is the payload after the corrected `ReadFile` window.

### 10.5 Three controls after the measured stream boundary

All three files have no leading `GENOMFLE`. Open / `ReadNodes` seek to 0. Version is the raw U16 at offset 0. `ReadFile` then sees offset 2.

| Stage | Faring VFX Spat `0x38` | Nordmar ADD `0x38` | Landscape_02 `0x48` |
|---|---|---|---|
| Size / SHA-256 | 330 / `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | 3136 / `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A` | 516793 / `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792` |
| Offset 0 after Open seek | U16 `0x38` | U16 `0x38` | U16 `0x48` |
| After version consume, offset 2 | U16 `1` (`01 00`) | U16 `1` | U16 `1` |
| `ReadFile` U16 `== 1` | passes | passes | passes |
| I32 at offset 4 | 257 = Offset5 `1` * 256 + 1 | 12545 = Offset5 `49` * 256 + 1 | 176385 = Offset5 `689` * 256 + 1 |
| Remain after 8 | 322, size fits | 3128, size does not fit | 516785, size fits |
| Bytes at offset 8 | `00 04 00 52 6f 6f 74` | `00 04 00 52 6f 6f 74` | `00 04 00 52 6f 6f 74` |
| I32 at copied payload 0 | 1375732736, not entityCount | same | same |

On-disk layout remains U16 version, U16 1, U8 1, I32 Offset5, length-prefixed `Root`. Offset5 equals table entry count + 1. After version consumption the next U16 is 1, so the `ReadFile` version check is not the failure. The I32 that `ReadFile` treats as payload size is Offset5 overlapped with the following U8 1. Even when that I32 fits, the copied payload starts with `00` + lp `Root`, not I32 entityCount.

Wrapped CStat control `G3_World_01_x-105000y0z-105000_CStat.node`: `GENOMFLE`, wrapper U16 1, I32 size 319831, inner U16@14 = `0x53`. Size 336604 SHA `177C5D541C5DF7A11F90D1A0288EBEBF0FA60E27C9B098A5D7EE6B41DE2829B9`. Unwrap would leave inner version `0x53`, which dispatches to `ReadNodesV83`, not V56.

Loose `D:\Data\Data\Projects_compiled` recount: two unwrapped `0x38` files and five unwrapped `0x48` files. No wrapped copies of the three named controls.

### 10.6 What UnwrappedNode3848File models

Trace evidence: Open and `ReadNodes` seek to 0 and read version from the raw unwrapped file start. There is no decompression and no editor-only header strip before that version read. `UnwrappedNode3848File.Read` therefore models the on-disk unwrapped file, not an editor-preprocessed payload.

Whether runtime successfully loads these seven files remains unproven, because after version consumption `ReadNodesV56` still fails the `ReadFile` size / entityCount contract. This pass does not choose alternate file variant versus genuinely separate container. Successful load evidence is absent.

### 10.7 Writer

Native writer investigation stays deferred. The stream boundary is now resolved, but successful `ReadNodesV56` load of the unwrapped samples is still unproven. No `0x38` / `0x48` writer was implemented. Nested collision writer parity from §9.4 is unchanged.

### 10.8 Conclusion

`ReadFile` does not receive the raw file start. After Open / unwrapped seek / U16 version, `ReadNodesV56` calls `ReadFile` at offset 2. U16@2 `== 1` passes on the three controls. The remaining mismatch is I32@4 = Offset5 * 256 + 1 and payload `00` + lp `Root`. `UnwrappedNode3848File` models the on-disk unwrapped file. Runtime load, writer parity, Sector Data integration and DEC-17 acceptance remain open.

## 11. DEC-28 runtime outcome (2026-12-25)

**HEAD measurement:** `fd3781d`  
**Rule:** previous §§1–10 are unchanged. `UnwrappedNode3848File.cs`, Formats.Tests `Program.cs`, Sector Data and the `0x53` writer were not edited. No `0x38` / `0x48` writer and no Sector Data fallback parser were added.

DEC-25 left the remaining mismatch after the corrected offset-2 `ReadFile` call: I32@4 = Offset5 * 256 + 1, and the copied payload starts with `00` + lp `Root`. This pass measures why that I32 is not a V56 payload size, searches other runtime callers, and records that live game load of the three controls was not captured.

### 11.1 Binaries

Retail hashes unchanged:

| File | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\Gothic 3\SharedBase.dll` | 937984 | `3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4` |

Editor binaries now live at `D:\GenomeOriginal`. Hashes match the previously measured editor set:

| File | Size | SHA-256 |
|---|---:|---|
| `D:\GenomeOriginal\Engine.dll` | 10809344 | `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` |
| `D:\GenomeOriginal\Game.dll` | 9706496 | `176777FF2748AFF19CBDFF6D676A017CFB5FFE080C811C3306EF79E3189ECA11` |
| `D:\GenomeOriginal\SharedBase.dll` | 1144320 | `564DE19356495F713CDCED3FAE3E8B49F17B6C25DFF3070C16B5FD915ECD9309` |
| `D:\GenomeOriginal\Genome.exe` | 4343296 | `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7` |

`D:\Data\Data\Genome.exe` is absent. Image bases remain retail `0x10000000`, editor Engine/Game/SharedBase `0x180000000`, Genome.exe `0x140000000`.

### 11.2 Why I32@4 is Offset5 * 256 + 1

On-disk unwrapped layout after the U16 version is U16 `1`, U8 `1`, I32 Offset5, then length-prefixed `Root`. After Open / `ReadNodes` consume the version, `ReadFile` sees offset 2. It reads U16@2 `== 1`, then I32 at offset 4.

Offset 4 is U8 `1`. Offset5 is the I32 at offset 5. The little-endian I32 at offset 4 is therefore `1 + Offset5 * 256`. This identity holds on all seven corpus files.

| File | Ver | Size | Offset5 | U8@4 | I32@4 | Offset5*256+1 | Remain after 8 | Size fits | Payload@8 | I32 count |
|---|---|---:|---:|---:|---:|---:|---:|---|---|---:|
| Faring VFX Spat | `0x38` | 330 | 1 | 1 | 257 | 257 | 322 | yes | `00 04 00 52 6f 6f 74` | 1375732736 |
| Nordmar ADD | `0x38` | 3136 | 49 | 1 | 12545 | 12545 | 3128 | no | `00 04 00 52 6f 6f 74` | 1375732736 |
| Landscape_02 | `0x48` | 516793 | 689 | 1 | 176385 | 176385 | 516785 | yes | `00 04 00 52 6f 6f 74` | 1375732736 |
| Water Depth | `0x48` | 40210 | 148 | 1 | 37889 | 37889 | 37889 | 40202 | yes | `00 04 00 52 6f 6f 74` | 1375732736 |
| watertest | `0x48` | 2702 | 43 | 1 | 11009 | 11009 | 2694 | no | `00 04 00 52 6f 6f 74` | 1375732736 |
| Vangard Barrier | `0x48` | 3244 | 53 | 1 | 13569 | 13569 | 3236 | no | `00 04 00 52 6f 6f 74` | 1375732736 |
| MoraSul Lights Spat | `0x48` | 419 | 1 | 1 | 257 | 257 | 411 | yes | `00 04 00 52 6f 6f 74` | 1375732736 |

Three-control hashes remain Faring `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1`, Nordmar `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A`, Landscape_02 `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792`.

`1375732736` is the little-endian I32 of payload bytes `00 04 00 52`. It is not the corpus entity count. Passport entity counts remain 1 / 3 / 286 for the three controls.

### 11.3 ReadFile contract

Retail `ReadFile@bCPOStream` `0x57B50`:

- if `[this+0x14] == 0`, return false;
- read U16 from the input stream;
- if that U16 `!= 1`, log `bCPOStream::ReadFile warning - illegal version in file detected !` and return false;
- read I32 size;
- grow the memory stream if needed;
- request `size` bytes from the input stream into the memory-stream buffer;
- seek the memory stream to 0;
- return true.

The function does not compare the requested size with remaining input length, and it does not check the byte count returned by the inner Read. After U16 `== 1`, it returns true even when the I32 size exceeds remaining file bytes.

Editor `ReadFile@bCPOStream` `0x6EAB0` uses the same contract with `[this+0x28]`. Editor SharedBase has no `illegal version` string; a version mismatch just returns false.

Retail ctor `0x578A0` writes `[this+0x14]` from a global singleton check. Editor ctor `0x6E4F0` writes `[this+0x28]` the same way.

`bCMemoryStream::Read` retail `0x57D00` / editor `0xEAA0` clamps to remaining memory-stream bytes. After `ReadFile`, the memory-stream count is set from the requested size even if the inner Read short-read. If at least four payload bytes were copied, the later I32 count read is still `1375732736`. If the inner Read copied nothing, the buffer contents remain unmeasured.

`Read@eCArchiveFile` retail `0xDEE50` / editor `0x3CBF60` is a thunk to the inner stream vtable Read. `Read@eCVirtualFile` retail `0x29B3C0` / editor `0x3DB6C0` is a thunk to `IFFVirtualFile`. SharedBase KERNEL32 `ReadFile` IAT sites (retail 3, editor 3) look like CRT stdio, not the Genome physical-file reader. Deepest `IFFVirtualFile` disk Read short-read fill/zero behavior was not dumped and remains unmeasured.

### 11.4 ReadNodesV56 after ReadFile

Retail `ReadNodesV56` `0x21BC30`: construct `bCPOStream`, call `ReadFile` at `0x21BC62` (result ignored), read I32 count from the memory stream, if count `> 0` allocate a pointer array through `0x27B110` (`lea eax, [esi*4]` then Realloc), loop count times reading two Bools and entity `Read`. Always returns `eax = 1` at `0x21BE5B`.

Editor `ReadNodesV56` `0x3205D0`: same ignore of `ReadFile` at `0x320612`, read count, if count `> 0` Realloc `(count+8)*8`, loop, always return 1 at `0x18032094C`.

On the seven files, that ignored `ReadFile` result is not the failure point: U16@2 is 1, so `ReadFile` returns true. The next I32 is `1375732736`. Retail alloc helper `0x27B110` would request `count * 4` bytes, about 5.1 GB for that count. This pass did not execute that allocation.

`ReadNodesV56` E8 callers: retail only `0x21C38C` inside `ReadNodes`; editor only `0x321286` inside `ReadNodes`. No other V56 caller was found.

Retail Engine `cmp ax, 0x38` occurs only at `0x21C366` in `ReadNodes`. Editor uses `cmp ax, 0x38` at `0x32126F`. No `cmp ax, 0x48` dispatch was found. Versions `0x38` / `0x48` enter V56 because they are `>= 0x38` and `< 0x53`.

### 11.5 Other ReadFile callers

`ReadFile@bCPOStream` IAT call sites:

| Binary | Site | Nearest export |
|---|---|---|
| retail Engine | `0x21BC62` | `ReadNodesV56` |
| retail Engine | `0x21FA7C` | `Read@eCEntityTemplateContext` |
| retail Engine | `0x22CF98` | `ReadAll@eCTemplateEntity` |
| retail Game | `0x19C4A5` | `OnLoadDynamicContext@gCWorld` |
| editor Engine | `0x320612` | `ReadNodesV56` |
| editor Engine | `0x31D039` | `Read@eCEntityTemplateContext` |
| editor Engine | `0x334BF8` | `ReadAll@eCTemplateEntity` |
| editor Game | `0x7DFD94` | accessor / LRENTDAT path |

No other NODE `0x38` / `0x48` `ReadFile` caller was found. The template and dynamic-layer callers are not a NODE `0x38` / `0x48` reader.

### 11.6 CacheIn and occlusion

Retail `ReadNodes` E8 caller: only `CacheIn` `0x21C869`. Editor `ReadNodes` E8 callers: `CacheIn` `0x321E63` and `Process@eCOcclusionProcessor` `0x28B710`.

Retail `CacheIn` `0x21C830`: if no graph, call `ReadNodes`, `cmp eax, 1`, `setne al`, store fail flag at `[esi+0x59]`. Editor `CacheIn` `0x321E20` stores the same fail flag at `[rbx+0x79]`. Editor occlusion `0x28B6E3`–`0x28B71B` repeats the CacheIn-like sequence: `[rbx+0x78]`, graph at `+0x50`, `ReadNodes`, `cmp eax, 1`, `setne`, fail flag at `+0x79`.

Because `ReadNodesV56` always returns 1, CacheIn / occlusion would not mark failure from that constant return. This does not prove a successful entity graph. It only shows that the measured V56 return is not the fail-flag source.

`CacheInStaticContexts@eCPVSPrefetcherJob` retail `0x1A6B70` / editor `0x28D680` calls vtable `+0x60` (CacheIn), not `ReadNodes` directly.

### 11.7 Shipped corpus versus live pack

Original shipped archive `D:\Gothic 3\Data\Projects_compiled.pak33` size 180390899 SHA `8FE5E3F5810F3648E527FE275A5FF45089B8FA91E1A90ED4B019FA97FFFD2307`, 8100 entries, 2421 `.node`. Pak NODE census: 2408 `GENOMFLE` `0x53`, 6 unwrapped `0x1E`, 2 unwrapped `0x38`, 5 unwrapped `0x48`. All seven `0x38` / `0x48` pak entries are byte-identical to editor Data hashes. Landscape_02 is zlib packed 89836; Water Depth packed 8543. These seven files are shipped retail resources, not editor-only leftovers.

Editor Data `D:\Data\Data\Projects_compiled` census matches the pak: 2408 / 6 / 2 / 5.

Live `D:\Gothic 3\Data\Projects_compiled` has 0 unwrapped `0x38` / `0x48` files and 0 copies of the three control names. Live loose NODE census is only 2 `GENOMFLE` `0x53` files. Live listing is StartUp/World headers, SysDyn, testLevel01, Projects.prj, stringtable.

Pak `.secdat` token search: only two of the seven names appear in any `.secdat`. `G3_Myrtana_01_Faring_VFX.secdat` contains `G3_Myrtana_01_Faring_VFX_Spat`. `G3_Varant_01_MoraSul_Temple_Lights_01.secdat` contains `G3_Varant_01_MoraSul_Temple_Lights_01_Spat`. Landscape_02_SpG, Nordmar ADD, watertest, Water Depth and Vangard Barrier names appear in sibling `.lrgeo` files, not in secdat. Those landscape folders in the pak contain `.lrgeo` + `.node` and no sibling `.secdat` / `.sec`.

### 11.8 Genome IL and GWE Sector Data

`D:\GenomeOriginal\Genome.exe` IL: HITCOUNT 0 for `ReadNodes`. `ReadFile` IL callers are `eCConfigFile.ReadFile` only (11). `CacheIn` IL callers: `aCFormTemplateAdmin::Redraw` → `eCEntity.CacheIn`; `aCFormDialogLogicalEditor::CollectEntities` → `eCGeometrySpatialContext.CacheIn`. No user-string hits for `.node`, `0x38`, or `Landscape_02`. No `UnwrappedNode3848` string in retail/editor Engine/Game/SharedBase.

GWE Sector Data dispatches only unwrapped `0x1E` via `UnwrappedNodeFile.Read` at `MainWindow.SectorData.cs:2682-2683` / `2877`. `UnwrappedNode3848File` is used only by Formats.Tests, not Sector Data. This pass did not add a fallback parser.

`UnwrappedNode3848File` remains a GWE bounded file reader of the on-disk unwrapped file. It is not a runtime path.

### 11.9 Runtime capture

Live Gothic 3 last log `C:\Users\Adanos Gotoman\Documents\gothic3\Lastlog_GE3.log` is dated Tuesday, December 22, 2026, 23:15:33. FATAL `eCArchiveFile::Open` security token test failed. The game was not running this pass. Runtime load of Faring VFX Spat, Nordmar ADD and Landscape_02 was not captured. No attach/inject. Original Genome GUI was not launched.

The measured static path does not yield a valid V56 entity count. Successful runtime load remains unproven because it was not captured. The files are not classified as malformed solely from that static mismatch.

### 11.10 Conclusion

`ReadFile` payload size Offset5 * 256 + 1 is the I32 that overlaps U8 `1` at offset 4 with Offset5 at offset 5. After the version check passes, `ReadNodesV56` ignores the `ReadFile` bool and reads I32 count `1375732736` from payload `00 04 00 52`. No other runtime NODE `0x38` / `0x48` reader was found. The seven files are shipped retail resources. Live loose Projects_compiled does not contain them. Runtime error/return state for the three controls was not captured. Writer parity, Sector Data integration and DEC-17 acceptance remain open.
