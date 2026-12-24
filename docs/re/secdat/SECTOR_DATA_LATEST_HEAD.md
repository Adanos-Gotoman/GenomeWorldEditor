# Sector Data — latest-head re-audit after disk-inventory cleanup

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `4cdaa757ddc6e1ee5eb27bfcb4cc307f2dcbc01e`
**Тикет:** DEC-42
**Правило:** `MainWindow.SectorData.cs`, save path, fixtures и ChatGPT-owned reports не редактировались. Неизвестная семантика формата не достраивалась.

Связанные документы: [README.md](README.md), [SECTOR_DATA_DISK_AUTHORITY.md](SECTOR_DATA_DISK_AUTHORITY.md), [../node/NODE_1E_SECTORDATA_VERIFY.md](../node/NODE_1E_SECTORDATA_VERIFY.md), [../node/NODE_3848_READER_VERIFY.md](../node/NODE_3848_READER_VERIFY.md), [../sec/README.md](../sec/README.md), [../lrent/README.md](../lrent/README.md).

DEC-40 `docs/re/secdat/SECTOR_DATA_DISK_AUTHORITY.md` измерял HEAD `4c0be05`. Этот файл не является проверкой `451132d` / `6854e73` / `071dc0d` / `d1d4eb6` / `7094b08`. Промежуточный снимок DEC-42 на `ee6da60` тоже не является проверкой current HEAD: после него ChatGPT добавил index-error logging `d1d4eb6` и payload-summary logging `7094b08`. Ниже действует только exact HEAD `4cdaa75`.

## 1. Что проверялось

Read-only re-audit Sector Data на exact HEAD `4cdaa75`, включая `451132d`, `6854e73`, `071dc0d`, `d1d4eb6` и `7094b08`.

- Построчная классификация `MainWindow.SectorData.cs`.
- Read-only осмотр `SectorSaveService.cs`, `EntityAdminSource.cs`, `ProjectContext.cs`.
- Сверка listing `.sec` / `.lrent` и dispatch NODE `0x1E` / `0x38` / `0x48`.
- Сборка solution Debug, no-incremental Formats.Tests и полный harness.
- Интерактивный клик Sector Data в этом проходе не выполнялся. UI acceptance остаётся открытым.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `4cdaa75`:

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug` — exit 0, 0 ошибок, 90 существующих предупреждений.
- `dotnet build tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-incremental` — exit 0, 0 ошибок, 44 существующих предупреждения.
- `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug` — exit 0.

Host SDK `11.0.101`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.

Harness напечатал восемь passed suite lines и ноль skip lines:

- Proxy parser/resolver tests passed.
- PropertyID candidate index tests passed.
- Synthetic format-gap rejection tests passed.
- Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed.
- Local corpus format-gap tests passed.
- Runtime Game.dll control tests passed.
- Runtime SharedBase.dll control tests passed.
- Runtime Engine.dll control tests passed.

`Formats.Tests` не покрывает Sector Data UI. Успешный harness не закрывает disk-authority Sector Data и не принимает DEC-17.

## 3. Текущий поток данных

```
disk folder
  Directory.EnumerateDirectories / EnumerateFiles
       |
       v
  Sector Data tree listing          [disk-backed]
       |
       +-- .secdat / .sec expand --> SecDat.Read
       |         .secdat --> manifest names
       |         .sec    --> parse fail --> "(read error: ...)"
       +-- .node/.lrentdat/.lrent expand --> ReadPayloadRows
              |
              +-- NODE u16==0x1E --> UnwrappedNodeFile.Read
              +-- otherwise --> WorldFile.Open
              |         .lrent --> parse fail --> "(read error: ...)"
              +-- parse fail --> "(read error: ...)"

LoadedScene / MeshViewport.CurrentScene
       |
       +-- CollectSectorStats --> hidden-all eye glyph only
       +-- LooseSceneCount --> "unassigned (viewport: N)"
       +-- Focus / Frame / ShowOnly / assign / nav / NPC move
```

Имена папок и файлов больше не содержат scene counts. Hidden-all glyph и loose row остаются viewport overlay.

## 4. Проверка `451132d` и `6854e73`

На HEAD `4cdaa75`:

- `AppendSectorDir` ставит folder label = имя папки `1885-1888` и file label = `SectorShownName` `1923-1928`.
- `StampSectorRow` для folder/file вызывает `row.SetLabel(leaf)` `1710`. Scene count в label не добавляется.
- Loose row создаётся как `unassigned (viewport: N)` `1586`.
- `SceneItemsForSource`, `InsertedItemsForSource`, `_sectorItemsBySource`, `_sectorInsertedBySource`, `MergeAssigned`, `ScenePayload` в текущем WPF source отсутствуют.
- `BeginPayload` кладёт `ReadPayloadRows(key)` в `_payloadCache` без merge `2430-2437`.
- Solution Debug build на этом HEAD завершился с 0 ошибок.

Раскрытые entity rows `.node` / `.lrentdat` / `.secdat` по-прежнему disk-backed. Это подтверждено чтением исходника, не интерактивным UI.

## 5. Классификация scene-state

Статусы: **disk** = authoritative file facts; **overlay** = допустимое viewport/session состояние; **invalid** = scene используется как inventory, membership или displayed file count.

| Строки | Метод / поле | Что делает | Класс |
|---|---|---|---|
| 1563-1622 | `RebuildSectorTree` | список папок/файлов с диска; loose row из `LooseSceneCount` | listing = disk; loose = overlay |
| 1879-1933 | `AppendSectorDir` | `EnumerateDirectories` / `EnumerateFiles`; label = `SectorShownName`; hidden из scene stats | listing = disk; hidden = overlay |
| 1936-1955 | `ShowInSectorTree` / `CanExpandSectorFile` / `IsSectorTreeFile` | фильтр расширений, включая `.sec` / `.lrent` после `071dc0d` | disk |
| 1979-1984 | `IsSectorPayload` | `.node` / `.lrentdat` / `.lrent` / `.sec` / `.secdat` | disk classification |
| 1679-1712 | `StampSectorRow` | folder/file label = leaf/`SectorShownName`; hidden-all из scene cache | label = disk; hidden/loose = overlay |
| 1432-1447, 1582-1587 | `LooseSceneCount` | считает scene items без файла или `unassigned.*` | overlay, явно помечен viewport |
| 2215-2230 | `SectorShownName` | unique-stem label; считает `.node`/`.secdat`/`.lrentdat`/`.lrgeodat`, не `.sec`/`.lrent` | disk label; collision gap |
| 2241-2244 | `IsIndexExt` | `.sec` / `.secdat` / `.lrent` | disk helper |
| 2247-2268 | `EnsureStemMap` | enumerates `.secdat`; after `d1d4eb6` logs enumeration failure | disk; error now logged |
| 2270-2295 | `ReadStems` | `SecDat.Read`; after `d1d4eb6` logs parse failure, still caches empty set | disk; failed parse is not a valid empty manifest |
| 2407-2448 | `BeginPayload` | только `ReadPayloadRows`; after `7094b08` logs `DescribePayloadRead` for `.node`/`.lrentdat`/`.lrent`/`.sec`/`.secdat` | disk |
| 2484-2690 | `ReadPayloadRows` | `.secdat`/`.sec` через `SecDat.Read`; `.node`/`.lrentdat`/`.lrent`; `0x1E` отдельно; иначе `WorldFile.Open` | disk |
| 2693+ | `ReadUnwrappedNodePayloadRows` | `UnwrappedNodeFile.Read` | disk |
| `EntityAdminSource.cs` 46-47, 81-115 | secdat -> unique leaf -> `WorldFile.Open` | `0x1E`/`0x38` не читаются | disk membership; reader gap |
| `ProjectContext.cs` 30-33 | `WorldFile.Open` only | нет `0x1E`/`0x38` dispatch | reader gap |
| `SectorSaveService.cs` 484-489, 521 | save path; `WorldFile.Open` | save, не Sector Data listing | save path |

`ReadPayloadRows` при ошибке возвращает `(read error: ...)`. Scene rows вместо ошибки не подставляются.

`DescribePayloadRead` считает rows с `SourceIndex >= 0`. Manifest names из `.sec` / `.secdat` этот счётчик не увеличивают, поэтому summary для успешно прочитанного `.secdat` остаётся `entities=0`. Это диагностика, не доказательство пустого манифеста.

### 5.1 Hidden-all glyph

Hidden-all glyph остаётся scene-derived:

- `AppendSectorDir` передаёт `st.count > 0 && st.hidden == st.count` `1888`, `1928`.
- `StampSectorRow` повторяет то же условие `1711`.
- `EyeRow.SetHidden` меняет только `EyeGlyph`. Label и membership не меняются.

Это допустимый viewport overlay, пока glyph читается как «все загруженные scene items этого source скрыты», а не как disk membership. Пустая сцена даёт visible eye даже для существующего disk file. Интерактивно это не проверялось.

Рекомендация: оставить glyph overlay; не возвращать scene counts в labels.

### 5.2 Loose / unassigned

Loose row явно подписана `unassigned (viewport: N)`. Count scene-derived. Membership disk files от неё не зависит. Это overlay.

## 6. Listing `.sec` / `.lrent` на current HEAD

После `071dc0d`:

- `IsSectorTreeFile` `1950-1954` включает `.sec` и `.lrent`.
- `ShowInSectorTree` по-прежнему скрывает только `.lrgeo`.
- `CanExpandSectorFile` `1943-1947` раскрывает `.sec` и `.lrent`.
- `IsSectorPayload` `1979-1983` включает `.sec` и `.lrent`.
- `ReadPayloadRows` для `.sec` вызывает `SecDat.Read` `2489-2495`.
- `ReadPayloadRows` для `.lrent` вызывает `WorldFile.Open` `2497-2502`.

Симуляция listing по диску, не интерактивное дерево:

| Папка | TREE files after `071dc0d` | `.lrgeo` |
|---|---|---|
| CPT_Quest_NPC_01 | `.lrent` `.lrentdat` `.sec` `.secdat` | нет |
| Ardea NPC | 7 files including `.sec` / `.lrent` and unreferenced `.lrentdat` | hidden |
| Faring VFX | 6 files including `.sec` / `.lrent` / `_Spat.node` | hidden |
| Start_Points | `.sec` `.secdat` `_SHyb.lrgeodat` `_SHyb.node` | hidden |
| Faring Levelmesh | Dummy Water `.lrgeodat` `.node` | hidden |
| MoraSul Lights | 6 files including `.sec` / `.lrent` / `_Spat.node` `0x48` | hidden |

`.secdat` / `.lrentdat` / `.node` / `.lrgeodat` listing не регрессировал: эти расширения по-прежнему проходят `ShowInSectorTree`. `.lrgeo` по-прежнему скрыт.

### 6.1 Expand `.sec` / `.lrent`

Корпус `D:\Data\Data\Projects_compiled`:

| Reader path | Files | OK | Fail |
|---|---:|---:|---:|
| `.sec` -> `SecDat.Read` | 297 | 0 | 297 |
| `.lrent` -> `WorldFile.Open` | 100 | 0 | 100 |
| `.secdat` -> `SecDat.Read` | 297 | 297 | 0 |
| `.lrentdat` -> `WorldFile.Open` | 115 | 97 | 18 |

`.sec` failures: 294 `bad lrentdatCount=16777473`; 3 `not a secdat/sec container`.
`.lrent` failures: 97 `node version not supported: 0x1`; 3 `old/unsupported format (need GENOMFLE)`.

Контроли:

- `CPT_Quest_NPC_01.sec` size 365 SHA `389D71B408CFD967CB89A31FF3500AE690DD887CB4BB2AA68EAA5586E7C41D31`
- `CPT_Quest_NPC_01.lrent` size 217 SHA `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8`
- `G3_Myrtana_01_Faring_VFX.sec` size 420 SHA `33FC91C760A2F3E9031F22467630CED31AD593837DA8E9760BCCC65DAC86931F`
- `G3_Myrtana_01_Faring_VFX.lrent` size 226 SHA `D7A97AA0903D5A32B114DD518FBB0466DF8BEBE98A2F492023C3C74B5A575D69`

Раскрытие `.sec` / `.lrent` на этом корпусе дойдёт до существующих reader branches и покажет `(read error: ...)`. Это не успешный payload listing. Паспорта `.sec` / `.lrent` ранее зафиксировали, что `SecDat.Read` отвергает `.sec`, а `WorldFile.Open` не читает `.lrent`. `071dc0d` открыл listing/expand, но не добавил рабочие readers.

`PumpPayload` для пустого `.lrent` показал бы `(stub)` только если `ReadPayloadRows` вернул пустой массив. На измеренном корпусе `.lrent` падает раньше, в `WorldFile.Open`.

### 6.2 Label collision `.sec` / `.secdat`

Row key остаётся полным путём, поэтому `_sectorRowByKey` не сталкивает `.sec` и `.secdat`.

`SectorShownName` `2215-2230` считает uniqueness только по `.node` / `.secdat` / `.lrentdat` / `.lrgeodat`. `.sec` и `.lrent` в этот счёт не входят.

На корпусе `Projects_compiled`: 197 пар `.sec` + sibling `.secdat` получают одинаковый displayed label = stem. Контроль `Start_Points.sec` и `Start_Points.secdat` оба показываются как `Start_Points`. CPT не сталкивается визуально, потому что у stem есть и `.secdat`, и `.lrentdat`, поэтому `n > 1` и показываются полные имена.

`.lrent` / sibling `.lrentdat` на этом корпусе одинаковый stem-label не получили: у каждого измеренного `.lrent` stem уже имеет больше одного counted sibling.

Это listing/label gap после `071dc0d`. Source не правился.

## 7. NODE `0x1E` / `0x38` / `0x48`

Census loose `Projects_compiled`: `.node` 2421. `u16@0`: `0x1E` = 6, `0x38` = 2, `0x48` = 5, `0x4547` = 2408.

Все 6 файлов `0x1E` читаются `UnwrappedNodeFile.Read` до EOF. Sector Data dispatch для `0x1E` есть `2499-2501`. `UnwrappedNode3848File` в `MainWindow.SectorData.cs` не вызывается.

| Файл | Size | SHA-256 | `UnwrappedNodeFile` |
|---|---:|---|---|
| `G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | ents=3 |
| `G3_Myrtana_Landscape_03_SpG.node` | 530233 | `54D67EE165F0F411D3329B45107E4592E4BED183D3CE5B82E22FCF67562BE3C2` | ents=182 |
| `G3_Myrtana_Landscape_04_SpG.node` | 525406 | `9F81153CB294B577B6AEB0DCB9A6512523B182C95F767C7AD107A4E5B1F17861` | ents=175 |
| `G3_Nordmar_City_FireClan_01_SpG.node` | 40194 | `B882F4745A9A4DFEBD181E762172BF01D120EEF76EB0A0ADE0C32C31A5993CB3` | ents=11 |
| `G3_Nordmar_City_WolfClan_01_SpG.node` | 35642 | `9D0A118B2A7ADFF2E15241608F5799168536BB7957DAF069CA3A1D67AE12670B` | ents=10 |
| `REPLACE_G3_Varant_Locations_01_ADD_SpG.node` | 314555 | `FBE9002859B55BB5F1374741194A4B28F83EB55455FEF117012E5CC9EBBE26E0` | ents=71 |

Все 7 файлов `0x38`/`0x48` читаются `UnwrappedNode3848File.Read` до EOF. Sector Data их не вызывает: `.node` и `u16 != 0x1E` идут в `WorldFile.Open` и падают `need GENOMFLE`. Файлы остаются в disk listing.

| Файл | Ver | Size | SHA-256 | ents |
|---|---|---:|---|---:|
| Faring VFX Spat | `0x38` | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | 1 |
| Nordmar Landscape Locations ADD | `0x38` | 3136 | `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A` | 3 |
| Vangard Magic Barrier | `0x48` | 3244 | `9053F3257548B4C5DB2B2998FDB68CC8853A9888187A397F34C8FB758F8360B6` | 3 |
| Landscape_02 | `0x48` | 516793 | `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792` | 286 |
| watertest | `0x48` | 2702 | `847325DB2BA57DF9E5463D1B1E03BC4F5637813CB243025D64ACDEA29965BA6E` | 3 |
| Water Depth | `0x48` | 40210 | `86E5BAE33F54C0D0BDCDE0645D24EFE933B6C5BBCAA2271429F5E0BC97EB2D7F` | 38 |
| MoraSul Lights Spat | `0x48` | 419 | `A99C4F8F5ACAE5247AAD15FC7908CD33ABB2ECB543732B6F21DF39CD2308F867` | 1 |

`0x38`/`0x48` через `WorldFile` не форсировались. Runtime load остаётся недоказанным (DEC-28). DEC-17 не принят.

## 8. Контрольные payload `.secdat` / `.lrentdat` / `.node`

Hashes контролей совпали с DEC-40 snapshot; current HEAD listing добавил соседние `.sec` / `.lrent`.

- CPT secdat SHA `B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A`, lrentdat ents=2
- Ardea secdat SHA `4DD2A32F132F8FFEC77596122332F128DCCA12479D1E45622ACC287019AE1E26`, lrentdat ents=78, SHyb node ents=2, unreferenced 10-byte `.lrentdat` `file too small`
- Faring VFX raw secdat SHA `7725032BE4FD0BAE4EC93217D2847B9D5A7368BFCB4AFD1F96E0523F10698920`; referenced `.lrentdat` и `_Spat.node` `0x38` падают в `WorldFile.Open`
- Start_Points secdat SHA `FDE587FF92DC9387F392CE6BDC0E26DFFC3642C6E6AA2A88175414AD02CF5D21`, node ents=32
- Dummy Water `0x1E` ents=3; папка без `.secdat` / `.sec` / `.lrent`

## 9. Ограниченные рекомендации

Production source в этом аудите не менялся.

1. File/folder labels уже независимы от scene counts. Не возвращать counts в labels.
2. Hidden-all glyph и `unassigned (viewport: N)` оставить overlay.
3. `.sec` / `.lrent` теперь видны и expandable, но current readers на всём loose корпусе падают. Нужны отдельные доказанные readers, не повторный вызов `SecDat.Read` / `WorldFile.Open`.
4. `SectorShownName` должен учитывать `.sec` / `.lrent`, иначе 197 `.sec`/`.secdat` пар показывают один stem. Это ChatGPT UI fix, не правка Grok.
5. `0x38`/`0x48` не форсировать через `WorldFile`. DEC-17 / DEC-28 не закрыты.
6. `EntityAdminSource` / `ProjectContext` / `SectorSaveService` по-прежнему открывают слои через `WorldFile.Open`.
7. `ReadStems` после `d1d4eb6` логирует ошибку, но всё ещё кэширует пустой set. Это не превращает failed index в valid empty manifest.

## 10. Что не закрыто

- Интерактивный Sector Data UI не запускался.
- DEC-17 не принят.
- DEC-28 runtime load `0x38`/`0x48` не измерялся в этом аудите.
- `.sec` / `.lrent` listing открыт, payload на корпусе не читается.
- Hidden-all glyph остаётся scene-derived overlay; визуальная приёмка не выполнялась.
- Original Genome в этом чате не запускался и не диагностировался.
