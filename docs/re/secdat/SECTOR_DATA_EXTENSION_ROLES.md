# Sector Data — extension roles and manifest navigation boundary

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `22fbe7e58ee6d9dedcecc439cc9a57d7d5aa239e`
**Тикет:** DEC-46
**Правило:** `MainWindow.SectorData.cs`, `SecDat.cs`, save path, fixtures и ChatGPT-owned reports не редактировались. Неизвестная семантика формата не достраивалась.

Связанные документы: [README.md](README.md), [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md), [SECTOR_DATA_LATEST_HEAD.md](SECTOR_DATA_LATEST_HEAD.md), [../sec/README.md](../sec/README.md), [../lrent/README.md](../lrent/README.md), [../lrentdat/README.md](../lrentdat/README.md), [../lrgeo/README.md](../lrgeo/README.md), [../lrgeodat/README.md](../lrgeodat/README.md), [../node/README.md](../node/README.md).

DEC-42 `docs/re/secdat/SECTOR_DATA_LATEST_HEAD.md` измерял HEAD `4cdaa75`. Этот файл не является проверкой `8c24f37` / `04f6178` / `260df64` / `2a52483` / `3f724d7` / `c5cd636` / `00c2175`. Промежуточные снимки DEC-46 на `f015a7e` и `1b0fe44` тоже не являются проверкой current HEAD: после `1b0fe44` ChatGPT разделил `.secdat` diagnostic log коммитом `00c2175`. Ниже действует только exact HEAD `22fbe7e`.

## 1. Что проверялось

Read-only audit Sector Data на exact HEAD `22fbe7e`, включая `2a52483`, `3f724d7`, `c5cd636` и `00c2175`.

- Построчная классификация `MainWindow.SectorData.cs`.
- Чтение `docs/re/lrent/README.md`, `docs/re/secdat/SECDAT_RUNTIME.md`, `docs/re/sec/README.md`, `SecDat.cs`.
- Listing, expand, payload readers и sibling labels на loose `D:\Data\Data\Projects_compiled`.
- Child rows `.secdat` и текущий `RevealPayloadName`.
- Сборка solution Debug, no-incremental Formats.Tests и полный harness.
- Интерактивный клик Sector Data в этом проходе не выполнялся. UI acceptance остаётся открытым.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `22fbe7e`:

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

`Formats.Tests` не покрывает Sector Data UI. Успешный harness не закрывает extension-role audit и не принимает DEC-17.

## 3. Retail roles used as the check

Из паспортов и `SECDAT_RUNTIME.md`:

- `.sec` — заголовок `gCSector`. `GetFileExt@gCSector` возвращает `.sec`. `SecDat.Read` отвергает все 297 loose `.sec`.
- `.secdat` — список слоёв. `GetDataFileExt@gCSector` возвращает `.secdat`. `DoLoadData@gCSector` читает соседний `.secdat`.
- `.lrent` — заголовок `gCDynamicLayer`. `WorldFile.Open` этот файл отвергает. Соседний `.lrentdat` хранит dynamic entity payload.
- `.lrgeo` — заголовок `gCGeometryLayer`. `.lrgeodat` — `eCGeometrySpatialContext` / ContextBox.
- `.node` — static/spatial entity layer. Retail `ImportGeometryLayer` дописывает `.lrgeo`, не `.node`. `.node` не является `GetDataFileExt` geometry layer.

`SecDat.cs` comment всё ещё говорит `.secdat/.sec reader`. Raw path comment: `Some *.sec files are not this format`. Это комментарий, не текущий Sector Data dispatch. Файл не редактировался.

## 4. Source roles on HEAD `22fbe7e`

Номера строк — текущий `MainWindow.SectorData.cs`.

| Extension | Visible | Expand | Payload reader in Sector Data |
|---|---|---|---|
| `.sec` | yes `1950-1955` | no `1944-1948` | none; `ReadPayloadRows` returns empty `2498` |
| `.secdat` | yes | yes | `SecDat.Read` `2490-2496` |
| `.lrent` | yes | no | none; `ReadPayloadRows` returns empty `2498` before `WorldFile.Open` |
| `.lrentdat` | yes | yes | `WorldFile.Open` `2503` |
| `.node` | yes | yes | `0x1E` via `UnwrappedNodeFile.Read` `2499-2501`; otherwise `WorldFile.Open` |
| `.lrgeo` | yes after `3f724d7` | no | none |
| `.lrgeodat` | yes | no | none |

Дополнительные факты:

- `ShowInSectorTree` `1936-1942` возвращает `IsSectorTreeFile(path)`.
- `IsSectorPayload` `1979-1983` = `.node` / `.lrentdat` / `.secdat`.
- `BeginPayload` после `00c2175` логирует `.secdat` как `manifest layer stems=N` `2441-2442` и `DescribePayloadRead` только для `.node` / `.lrentdat` `2443-2445`.
- `SecDat.Read` в этом файле: delete-sector sibling `.secdat` `581`, `ReadStems` `2279`, `ReadPayloadRows` `2492` только при `ext == ".secdat"`. `.sec` в `SecDat.Read` из Sector Data не передаётся.
- `EnsureStemMap` перечисляет только `*.secdat` `2258`.
- `UnwrappedNode3848File` из этого файла не вызывается. NODE `0x38` / `0x48` идут в `WorldFile.Open` и падают `need GENOMFLE`.
- Double-click geometry row `.lrgeo` / `.lrgeodat` вызывает `ShowGeometryFile` `37-41`. Это не entity payload reader.

Остатки, которые сейчас не достигаются expand/payload path:

- `ReadPayloadRows` всё ещё содержит ветку `if (ext == ".lrentdat" || ext == ".lrent")` `2506`. Для `.lrent` она недостижима из-за раннего `return` `2498`.
- `PumpPayload` всё ещё подставляет `(stub)` для `.lrent` `2465`. `.lrent` больше не expandable.
- `IsIndexExt` `2243-2246` всё ещё включает `.sec` / `.lrent`. `SmallSectorNames` для `.sec` / `.lrent` ищет соседний `.secdat`.

Эти остатки не меняют текущие visible/expand/payload roles. Source не правился.

## 5. Corpus listing and readers

Loose `D:\Data\Data\Projects_compiled`:

| Ext | Count |
|---|---:|
| `.sec` | 297 |
| `.secdat` | 297 |
| `.lrent` | 100 |
| `.lrentdat` | 115 |
| `.node` | 2421 |
| `.lrgeo` | 2424 |
| `.lrgeodat` | 2432 |

Listing simulation, not interactive UI: `listed=8086`, `hidden_lrgeo=0`, `omitted_other=17`.

| Ext | Listed | Expand |
|---|---:|---:|
| `.sec` | 297 | 0 |
| `.secdat` | 297 | 297 |
| `.lrent` | 100 | 0 |
| `.lrentdat` | 115 | 115 |
| `.node` | 2421 | 2421 |
| `.lrgeo` | 2424 | 0 |
| `.lrgeodat` | 2432 | 0 |

`expandYes=2833`, `listedNonExpandable=5253`.

Readers on the same corpus:

| File | Reader | OK | Fail |
|---|---|---:|---:|
| `.sec` | `SecDat.Read` | 0 | 297 |
| `.secdat` | `SecDat.Read` | 297 | 0 |
| `.lrent` | `WorldFile.Open` | 0 | 100 |
| `.lrentdat` | `WorldFile.Open` | 97 | 18 |
| `.node` | `WorldFile.Open` | 2408 | 13 |

`.sec` failures: 294 `bad lrentdatCount=16777473`; 3 `not a secdat/sec container`.
`.lrent` failures: 97 `node version not supported: 0x1`; 3 `old/unsupported format (need GENOMFLE)`.
`.node` failures: 13 `need GENOMFLE`. NODE versions: wrapped GENO=2408, `0x1E`=6, `0x38`=2, `0x48`=5.

Sector Data still dispatches only `0x1E`. Runtime load of `0x38` / `0x48` was not captured. DEC-28 remains unresolved.

## 6. Sibling labels

`SectorShownName` `2214-2233` after `c5cd636` counts `.sec` / `.secdat` / `.lrent` / `.lrentdat` / `.node` / `.lrgeo` / `.lrgeodat`. If more than one sibling exists, the full filename is shown.

Simulation on HEAD `22fbe7e`: `foldersWithShown=313`, `uniqueLabels=8086`, `collidingLabels=0`.

The three pairs that collided on `f015a7e` now keep extensions because both `.lrgeo` and `.lrgeodat` exist and no same-stem `.node` is present:

| Files | Size | SHA-256 |
|---|---:|---|
| `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}_Spat.lrgeo` | 264 | `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76` |
| `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}_Spat.lrgeodat` | 197 | `F77126E0561563968C3A29809C80043D541476A468B08594059AFDD4BD4AAC29` |
| `G3_Myrtana_Water_02_SpG.lrgeo` | 266 | `981CE45A580FCDFFA8F7ACF1CE4D3E3A3A994576A941ACE7A3F53CBB3DC70F60` |
| `G3_Myrtana_Water_02_SpG.lrgeodat` | 210 | `7A226D943068B0CCD267DB56A6060B701BC53F17E32D3E8C97BADDC5A0A7DE77` |
| `G3_Myrtana_Water_04_SpG.lrgeo` | 266 | `98DDF4D6C3B543463F919F7CDB0BE8D0959A7FBB065BA48A82DE43CBD359BE09` |
| `G3_Myrtana_Water_04_SpG.lrgeodat` | 210 | `5C1ECBBA084498DEBCEB5C36F7DF96AB485AC2137FC802A652BBD54F1656122D` |

Row keys remain full paths. Label uniqueness is a display property, not a path identity.

Control listing after `3f724d7` / `c5cd636`:

- CPT_Quest_NPC_01: `.lrent` `.lrentdat` `.sec` `.secdat`, all full names.
- Ardea NPC: 8 files including `.lrgeo` / `.lrgeodat` / `.node` and unreferenced 10-byte `{6D10B5AD-4161-4A78-A308-1450A565D9A7}.lrentdat` shown as stem because `n=1`.
- Faring VFX: 7 files including `.lrgeo`.
- Start_Points: `.sec` `.secdat` `_SHyb.lrgeo` `_SHyb.lrgeodat` `_SHyb.node`.
- Dummy Water: `.lrgeo` `.lrgeodat` `.node`, all full names. Dummy Water `.lrgeo` size 338 SHA `F720919C545775A5B45072969BC7865475D7B71296A54F8DA94B3813555BBD1E`.
- MoraSul Lights: 7 files including `_Spat.node` `0x48` and `_Spat.lrgeo`.

Interactive UI was not run, so these labels were not clicked in the live tree.

## 7. Manifest child rows

`ReadPayloadRows` for `.secdat` emits generic `PayloadRow` with `Label = stem` and empty GUID `2493-2495`. `PumpPayload` inserts them as `EyeRow.Kind.Entity`. Double-click with empty GUID calls `RevealPayloadName` `30-35`.

`RevealPayloadName` `3019-3036` searches the same folder in order `.node`, `.lrentdat`, `.lrent`, `.sec`, `.secdat`, `.lrgeo`, `.lrgeodat` and reveals the first existing sibling. That order is GWE-local. Retail import opens `.lrent` for a dynamic stem and `.lrgeo` for a geometry stem.

Corpus:

- `lrentRefs=100`, `nodeRefs=2405`, `emptyNames=0`, `namesWithPath=0`, `namesWithExt=0`.
- Local sibling hits: lrent `.lrent` 98 / miss 2; lrent `.lrentdat` 98 / miss 2; node `.node` 2403 / miss 2; node `.lrgeo` 2403 / miss 2; node `.lrgeodat` 2403 / miss 2.
- World duplicate referenced leaves = 0. Unique world leaves: `.node` 2421, `.lrentdat` 115, `.lrent` 100.
- `RevealPayloadName` local hit=2501 miss=4. First hit `.node` 2403, `.lrentdat` 98.
- Dynamic stems therefore navigate to `.lrentdat`. Geometry stems navigate to `.node`.
- Reveal misses are the four KapDun stems.

Missing local siblings are only the two KapDun Unicode anomalies. Both KapDun `.secdat` name `KapDun_Präasentation` / `KapDun_Präasentation_Spat` (U+00E4). Disk folders/files are `KapDun_Pr_asentation` and `KapDun_Prдasentation` (U+0434).

Unreferenced by local secdat sibling match: `.node` 18, `.lrentdat` 17. Includes Dummy Water `.node`, both KapDun `_Spat.node` / `.lrentdat`, Ardea 10-byte GUID `.lrentdat`, landscape/water leftovers, and GUID `.lrentdat` files.

Recommendation, not an implementation:

- Manifest child rows should become navigable file-reference rows.
- The exact target is not unique: retail archive `.lrent` / `.lrgeo`, GWE entity payload `.lrentdat` / `.node`, geometry data `.lrgeodat`.
- A single guessed target must not be wired from this audit. DEC-47 is assigned to prove the corpus path/sibling rules.

## 8. What this audit does not close

- Interactive Sector Data UI was not run.
- DEC-17 is not accepted.
- DEC-28 remains unresolved.
- NODE `0x38` / `0x48` were not wired into Sector Data.
- Original Genome was not launched or diagnosed in this GWE chat.
- Source, fixtures and ChatGPT-owned reports were not edited.
