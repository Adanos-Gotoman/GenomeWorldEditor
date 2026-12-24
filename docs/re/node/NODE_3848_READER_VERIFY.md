# NODE 0x38 / 0x48 — проверка bounded reader

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец проверки:** Grok  
**Тикет:** `DEC-17-NODE-3848-BOUNDED-READER`  
**HEAD первой проверки:** `8d9e349`  
**HEAD повторной проверки:** `ed1c393`  
**Правило:** `UnwrappedNode3848File.cs` и `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs` не редактировались.  
**DEC-22 addendum:** 2026-12-24 runtime framing / writer parity. См. §9.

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
