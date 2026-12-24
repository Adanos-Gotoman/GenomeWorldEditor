# NODE 0x38 / 0x48 — проверка bounded reader

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец проверки:** Grok  
**Тикет:** `DEC-17-NODE-3848-BOUNDED-READER`  
**HEAD проверки:** `8d9e349`  
**Правило:** `UnwrappedNode3848File.cs` и `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs` не редактировались.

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
