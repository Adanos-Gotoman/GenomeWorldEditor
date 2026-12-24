# Sector Data — manifest-to-layer file resolution

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `1a43556b5a68f045b7701870b3db475fa519a77e`
**Тикет:** DEC-47
**Правило:** `MainWindow.SectorData.cs`, `EntityAdminSource.cs`, `SecDat.cs`, save path, fixtures и ChatGPT-owned reports не редактировались. Неизвестная семантика формата не достраивалась.

Связанные документы: [README.md](README.md), [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md), [SECTOR_DATA_EXTENSION_ROLES.md](SECTOR_DATA_EXTENSION_ROLES.md), [../worldgraph/README.md](../worldgraph/README.md), [../lrent/README.md](../lrent/README.md), [../lrentdat/README.md](../lrentdat/README.md), [../lrgeo/README.md](../lrgeo/README.md), [../lrgeodat/README.md](../lrgeodat/README.md), [../node/README.md](../node/README.md), [../pak/README.md](../pak/README.md).

DEC-46 `docs/re/secdat/SECTOR_DATA_EXTENSION_ROLES.md` измерял HEAD `22fbe7e`. Этот файл не является проверкой того снимка. После `22fbe7e` landed documentation-only `2da811d` и changelog-only `1a43556`. Source Sector Data / Formats на `1a43556` совпадает с `2da811d`. Ниже действует exact HEAD `1a43556`.

## 1. Что проверялось

Read-only audit разрешения stem из `.secdat` в файлы слоя.

- Паспорта `SECDAT_RUNTIME.md`, `secdat/README.md`, `lrent`, `lrentdat`, `lrgeo`, `lrgeodat`, `node`.
- Retail `Game.dll` / `Engine.dll`: `ImportDynamicLayer`, `ImportGeometryLayer`, `GetFileExt` / `GetDataFileExt`, `eCArchiveManager::GetFile`.
- Loose corpus `D:\Data\Data\Projects_compiled`.
- Текущие GWE resolvers: Sector Data `RevealPayloadName`, `EntityAdminSource.Include`.
- Сборка solution Debug, no-incremental Formats.Tests и полный harness.
- Интерактивный клик Sector Data и retail playtest в этом проходе не выполнялись.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `1a43556`:

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 ошибок, 90 существующих предупреждений.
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

`Formats.Tests` не покрывает Sector Data UI. Успешный harness не закрывает DEC-17.

## 3. Retail mapping

Бинарники этого прохода:

| Файл | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |

Image base PE32: `0x10000000`.

Статические `bCString` объекты, не сырые C-строки. ASCII инициализаторы:

| Объект | ASCII | Кто возвращает |
|---|---|---|
| `0x103F3C3C` | `.lrent` at `0x102DEC64` | `GetFileExt@gCDynamicLayer` RVA `0xC5700` |
| `0x103F3C40` | `.lrentdat` at `0x102DEC6C` | `GetDataFileExt@gCDynamicLayer` RVA `0xC5740` |
| `0x103F3C8C` | `.lrgeo` at `0x102DF1D4` | `GetFileExt@gCGeometryLayer` RVA `0xC75D0` |
| `0x103F3C90` | `.lrgeodat` at `0x102DF1DC` | `GetDataFileExt@gCGeometryLayer` RVA `0xC7610` |

`DoLoadData@gCSector` читает два списка stem. Первый список в `SecDat` называется `LrentdatFiles`; retail передаёт его в `ImportDynamicLayer` RVA `0x1931D0`. Второй список называется `NodeFiles`; retail передаёт его в `ImportGeometryLayer` RVA `0x193690`.

`ImportDynamicLayer(bCString)`:

1. копирует входной stem;
2. дописывает `bCString` `0x103F3C3C` (`.lrent`);
3. открывает archive через IAT `0x1024C0E8` / `0x1024C0EC`;
4. при успехе вызывает `ImportDynamicLayer(eCArchiveFile)` RVA `0x193290`.

`ImportGeometryLayer(bCString)` делает то же с `0x103F3C8C` (`.lrgeo`) и затем `ImportGeometryLayer(eCArchiveFile)` RVA `0x193750`.

В этих двух функциях нет directory prefix и нет подстановки `.lrentdat` / `.node`. Имена списков `LrentdatFiles` / `NodeFiles` — legacy field names GWE reader, не retail archive names.

`eCArchiveManager::GetFile` RVA `0x2A7AA0` вызывает helper RVA `0x2A7A10`. Helper при непустом имени вызывает lookup RVA `0x29CAC0`. Lookup делает SplitPath через vtable `+0x28`, затем map lookup RVA `0x299810`. Archive-root / pak / case / Unicode policy внутри этого lookup этим проходом полностью не разобраны. Playtest не выполнялся.

`.node` в `Game.dll` встречается один раз как ASCII рядом с форматом `%s%s_#%d%s` VA `0x102FC980`. Xref `.node` VA `0x102FC98C`: `0x1925BD` / `0x1925EC`. Это не `GetFileExt` / `GetDataFileExt` geometry layer.

SysDyn CStat speedup по-прежнему может строить `stem + .lrgeodat` (`0x102DF1DC` около `0x193E36`) без `ImportGeometryLayer`. Listed stems при этом остаются geometry stems. См. [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md) §6.

## 4. Corpus names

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

`SecDat.Read` 297/297 OK.

Manifest refs: dynamic 100, geometry 2405. Empty names 0. Names with path 0. Names with extension 0. Duplicate stem inside one list 0. Non-ASCII names 4, все KapDun.

Имена на корпусе — stems без пути и без расширения. Разрешение sibling делается от каталога, содержащего `.secdat`.

## 5. Sibling resolution

Containing-directory `File.Exists` и exact ordinal leaf match совпали. Case-only hits 0. Other-directory hits 0. World duplicate referenced leaves 0.

| Manifest list | Header | Data | Extra sibling |
|---|---|---|---|
| dynamic `LrentdatFiles` 100 | `.lrent` hit 98 / miss 2 | `.lrentdat` hit 98 / miss 2 | same-stem `.node` / `.lrgeo` / `.lrgeodat` = 0 |
| geometry `NodeFiles` 2405 | `.lrgeo` hit 2403 / miss 2 | `.lrgeodat` hit 2403 / miss 2 | same-stem `.node` hit 2403 / miss 2 |

Все 4 miss — две KapDun `.secdat`, каждая с двумя stems.

Passport claims:

- каждый из 100 `.lrent` имеет same-stem `.lrentdat`: `withDat=100 noDat=0`;
- 100 named `.lrentdat` имеют header: `withHeader=100`;
- 15 GUID `.lrentdat` не имеют `.lrent`: 8 `tableOff=0`, 7 size 10;
- формулировка «2405 `.lrgeo` have same-stem `.lrgeodat`» совпадает с числом geometry stems в `.secdat`, не с числом файлов `.lrgeo`. На диске все 2424 `.lrgeo` имеют same-stem `.lrgeodat`;
- 8 GUID `.lrgeodat` не имеют `.lrgeo`, все size 107 `tableOff=0`.

Same-folder overlap stem, у которого одновременно есть dynamic и geometry extensions: 0. Ни один `.lrent` не делит stem с `.node` / `.lrgeo` / `.lrgeodat`. Ни один `.lrgeo` не делит stem с `.lrent` / `.lrentdat`.

`.node` не является именем из `.secdat`. 2403 `.node` — same-stem entity payload рядом с referenced geometry stem. 18 `.node` не названы exact secdat stem. Все 2421 `.node` имеют same-stem `.lrgeo`. Unreferenced leftovers включают Dummy Water, оба KapDun `_Spat.node`, landscape/water `*_SpG` и несколько `*_Spat`.

Unreferenced by exact secdat stem: `.lrent` 2 (оба KapDun disk names), `.lrentdat` 17 = 15 GUID + 2 KapDun, `.lrgeo` 21, `.lrgeodat` 29, `.node` 18.

`EntityAdminSource.Include` ищет local `stem + ".lrentdat"` / `stem + ".node"`, затем unique world leaf. На этом корпусе local=2501, world fallback=0, miss=4, ambiguous=0. Retail headers `.lrent` / `.lrgeo` этот resolver не открывает.

## 6. KapDun Unicode

Обе KapDun `.secdat` size 86 SHA `B6E2A2C37EA4661E53FCE18F190E0762DC4E42BEC37AD6DC7B248F3CD6C60FA3`. Table Latin1 byte `E4` at offsets 48 and 70. Stems `KapDun_Präasentation` / `KapDun_Präasentation_Spat` (U+00E4).

Disk folders/files:

- `KapDun_Pr_asentation` U+005F
- `KapDun_Prдasentation` U+0434

Exact sibling `stem + ext` не находится ни в одном из двух каталогов. Соседние файлы byte-identical между папками: `.lrent` SHA `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8`, `.lrentdat` SHA `DCC2F3C9A7B14C7A72E536035126C48539B0DF34DD7EE4E6355E63986C361AF5`, `_Spat.lrgeo` SHA `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76`.

Pak listing already records `KapDun_Präasentation` U+00E4 vs loose `KapDun_Prдasentation` U+0434, and pak also has `KapDun_Pr_asentation`. См. [../pak/README.md](../pak/README.md). Этот audit имена не нормализует и не выбирает одну из повреждённых disk spelling как resolved path.

Retail lookup case/Unicode policy внутри `0x29CAC0` / `0x299810` не измерен. Поэтому нельзя утверждать, что retail silently maps U+00E4 onto U+005F or U+0434.

## 7. Current GWE navigation

`ReadPayloadRows` for `.secdat` `2490-2496` concatenates `LrentdatFiles` then `NodeFiles` into generic `PayloadRow.Label` stems. List role and source ordinal are not stored on the row. `PumpPayload` inserts them as `EyeRow.Kind.Entity`. Double-click with empty GUID calls `RevealPayloadName` `30-35`.

`RevealPayloadName` `3019-3036` ищет same folder in order `.node`, `.lrentdat`, `.lrent`, `.sec`, `.secdat`, `.lrgeo`, `.lrgeodat` and reveals the first existing sibling.

Corpus simulation of that order: hit 2501, miss 4. First hit `.lrentdat` 98, `.node` 2403. Dynamic stems currently land on `.lrentdat`. Geometry stems currently land on `.node`. Retail import opens `.lrent` / `.lrgeo`.

On this corpus the role-blind probe does not currently collide two lists onto one stem, because same-folder dyn/geo stem overlap is 0. The probe still loses list role and labels geometry stems as `.node`.

Controls:

- CPT dynamic stem reveals `.lrentdat`; `.lrent` exists; `.node` / `.lrgeo` absent.
- Ardea / Faring VFX / Start_Points / Lowpoly geometry stems reveal `.node`; `.lrgeo` / `.lrgeodat` exist.
- Both KapDun stems reveal nothing.

## 8. Recommended UI model

Recommendation only. Source was not changed.

- Manifest child rows should keep list role (`dynamic` / `geometry`) and source ordinal.
- Dynamic row artifacts: header `.lrent`, data `.lrentdat`.
- Geometry row artifacts: header `.lrgeo`, data `.lrgeodat`. Sibling `.node` is entity payload, not the geometry archive label.
- Resolve from the `.secdat` containing directory first. World-leaf fallback only with explicit Unique / Missing / Ambiguous / Invalid.
- Preserve the original stem bytes/text. KapDun U+00E4 must stay Missing until a measured alias policy exists.
- Do not reconstruct the target from `RevealPayloadName` extension order and do not fall back from a geometry stem to `.node`.
- Header and data files should be exposed as distinct artifacts. A single guessed click target is not unique.

## 9. Documentation reconciliation

First-pass `docs/re/secdat/README.md` and `docs/re/worldgraph/README.md` still describe `.secdat` lists as `.lrentdat` / `.node` stems and sibling `stem.node` / `stem.lrentdat`. That matches current GWE `EntityAdminSource` field usage and the entity-payload files that sit next to those stems. It does not match retail `ImportDynamicLayer` / `ImportGeometryLayer`, which append `.lrent` / `.lrgeo`. DEC-47 records both facts. First-pass passport tables were not rewritten.

## 10. What this audit does not close

- Interactive Sector Data UI was not run.
- Retail playtest of KapDun / CPT / Lowpoly was not run.
- Archive lookup case/Unicode/pak policy was not fully dumped.
- DEC-17 is not accepted.
- DEC-28 remains unresolved.
- NODE `0x38` / `0x48` were not wired into Sector Data.
- Original Genome was not launched or diagnosed in this GWE chat.
- Source, fixtures and ChatGPT-owned reports were not edited.
