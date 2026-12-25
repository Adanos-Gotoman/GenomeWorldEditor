# Entity Admin — sector-local proxy layer resolution

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `528f6fda72c8fed388848ef1a32b7b7b989275fc`
**Тикет:** verify sector-local Entity Proxy Catalog resolution
**Правило:** `EntityAdminSource.cs`, `EntityProxyCatalog.cs`, `ProjectChain.cs`, Sector Data, save path, fixtures и существующие паспорта не редактировались. Source не менялся.

Связанные документы: [SECTOR_DATA_MANIFEST_RESOLUTION.md](SECTOR_DATA_MANIFEST_RESOLUTION.md), [SECTOR_DATA_MANIFEST_STEMS.md](SECTOR_DATA_MANIFEST_STEMS.md), [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md), [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

Этот файл измеряет exact HEAD `528f6fd` после `0bc5f81`. DEC-47 stem verification HEAD `29e3487` не является проверкой этого resolver. DEC-48 independent runtime/corpus reconciliation остаётся открытым.

## 1. Что проверялось

Read-only verification `EntityAdminSource.Project.ResolveSectorLayer` после `0bc5f81`.

- Построчное чтение `ResolveSectorLayer`, `Unique`, `EnumerateLayerPaths`, selected-sector `Include`, `EntityProxyCatalog.Build`.
- Reflection вызов private `ResolveSectorLayer` на Debug WPF DLL exact HEAD.
- Синтетический duplicate-leaf корпус в `%TEMP%`: два сектора с одним leaf, fallback 1/0/>1, case-insensitive leaf, HashSet de-dupe, пустой `SecDatPath`.
- Loose corpus `D:\Data\Data\Projects_compiled`: все 297 `.secdat`.
- `ProjectChain.Open(Projects.prj)` отдельно: 446 секторов активного мира.
- Retail Game.dll / Engine.dll SHA и static extension strings.
- Controls `WorldFile.Open`: CPT, Lowpoly, Ardea.
- Сборка solution Debug `--no-incremental`, Formats.Tests `--no-incremental` и полный harness.
- Интерактивный UI в этом проходе не запускался.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `528f6fd`:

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

`Formats.Tests` не покрывает Entity Admin resolver. Успешный harness не закрывает DEC-17.

## 3. Resolver

`ResolveSectorLayer` строки 60–73:

1. строит `leaf = stem + extension`;
2. если `sector.SecDatPath` задан и `Path.GetDirectoryName` не пуст, проверяет `File.Exists(Path.Combine(directory, leaf))`;
3. при exact local sibling возвращает этот путь;
4. иначе возвращает `Unique(leaf)`.

`Unique` строки 51–55: ровно одно совпадение leaf в project lookup, иначе `null`. Lookup строится case-insensitive `ToLookup(..., OrdinalIgnoreCase)` по `.node` / `.lrentdat` / `.secdat`.

`EnumerateLayerPaths` строки 78–95:

- второй SECDAT список резолвит `.node`;
- первый SECDAT список резолвит `.lrentdat`;
- `HashSet<string>(OrdinalIgnoreCase)` дедуплицирует один и тот же путь;
- результат сортируется `OrdinalIgnoreCase`.

`EntityProxyCatalog.Build` вызывает `WorldFile.Open` на путях из `EnumerateLayerPaths`. `.lrgeo` / `.lrgeodat` в этот список не входят.

Selected-sector `Include` по-прежнему предпочитает sibling рядом с открытым `.secdat`, затем `project.Unique`.

## 4. Synthetic duplicate-leaf

Временный мир, production fixtures не менялись.

| Case | Result |
|---|---|
| SectorA и SectorB оба имеют `DupLeaf.node` / `DupLeaf.lrentdat` | каждый сектор получает свой local path |
| `Unique(DupLeaf.node)` / `Unique(DupLeaf.lrentdat)` | `null`, 2 hits |
| SectorD без local, один world `OnlyOne.*` | fallback на SectorC |
| SectorD без local, два world `DupLeaf.*` | `null` |
| SectorD `MissingLeaf.*` | `null`, 0 hits |
| disk `MixedCase.NODE` / `MixedCase.LRENTDAT`, stem `mixedcase` / `MIXEDCASE` | local hit |
| `Unique(mixedcase.node)` | hit |
| пустой `SecDatPath`, unique `OnlyOne.node` | fallback hit |
| DupList дважды ссылается на `Once` / `once` | `EnumerateLayerPaths` содержит каждый leaf один раз |
| оба local `DupLeaf` | оба пути остаются в enumerate |

Все synthetic checks прошли. Local sibling побеждает даже когда тот же leaf есть в другом секторе.

## 5. Loose corpus

Все 297 `.secdat` прочитаны `SecDat.Read`. Resolver вызван на каждом stem.

| Count | Value |
|---|---:|
| secdat | 297 |
| dynamic stems | 100 |
| geometry stems | 2405 |
| stems total | 2505 |
| local | 2501 |
| world fallback | 0 |
| miss | 4 |
| ambiguous | 0 |
| `EnumerateLayerPaths` | 2501 |

Четыре miss — обе KapDun `.secdat`, stems `KapDun_Präasentation` / `KapDun_Präasentation_Spat` с U+00E4. Disk folders остаются `KapDun_Pr_asentation` U+005F и `KapDun_Prдasentation` U+0434. Unique не нормализует Unicode.

Same-folder siblings: geometry `.lrgeo` 2403, `.lrgeodat` 2403, `.node` 2403; dynamic `.lrentdat` 98.

`ProjectChain.Open(D:\Data\Data\Projects_compiled\Projects.prj)` видит 446 секторов активного `G3_World_01`: 83 dynamic + 2389 geometry stems, local 2472, fallback 0, miss 0, ambiguous 0, enumerate 2472. KapDun U+00E4 stems в этот project catalog не входят. StartUp `.secdat` лежит вне `G3_World_01`. DEC-47 числа 2501/0/4/0 относятся ко всем 297 loose `.secdat`, не только к `ProjectChain`.

На этом корпусе world fallback не сработал ни разу: каждый найденный payload уже лежит рядом со своим `.secdat`. Duplicate-leaf поведение доказано синтетикой, не retail duplicate leaves.

## 6. Retail semantics

Retail binaries unchanged:

| File | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |

Image base `0x10000000`.

- Static ctor `0x10207AA0` пишет ASCII `.lrent` `0x102DEC64` в object `0x103F3C3C`. `ImportDynamicLayer` RVA `0x1931D0` на `0x101931F1` пушит этот object.
- Static ctor `0x10207C10` пишет ASCII `.lrgeo` `0x102DF1D4` в object `0x103F3C8C`. Static ctor `0x10207C30` пишет ASCII `.lrgeodat` `0x102DF1DC` в object `0x103F3C90`.
- `GetFileExt@gCGeometryLayer` RVA `0xC75B0` копирует `0x103F3C8C`. `GetDataFileExt@gCGeometryLayer` RVA `0xC7610` копирует `0x103F3C90`.
- `ImportGeometryLayer(bCString)` RVA `0x193690` на `0x101936B1` пушит `0x103F3C8C` и дописывает `.lrgeo`.
- Engine static ctor `0x10365580` пишет ASCII `.node` `0x104743A0` в `0x1060B3F4`. `ReadNodes@eCGeometrySpatialContext` RVA `0x21C080` использует этот object. `CacheIn` вызывает `ReadNodes`. `.node` не является `GetFileExt` geometry layer.

Controls на этом HEAD:

- CPT `CPT_Quest_NPC_01.lrentdat` `WorldFile.Open` OK, ents=2. `.lrent` fails `node version not supported: 0x1`. Same-stem `.node` отсутствует.
- Lowpoly `_Spat.node` OK, ents=8386. `_Spat.lrgeo` и `_Spat.lrgeodat` fail version `0x1`.
- Ardea `.lrentdat` OK, ents=78. `_SHyb.node` OK, ents=2. `_SHyb.lrgeo` / `_SHyb.lrgeodat` fail version `0x1`.

`.lrgeodat` не является WorldFile entity payload. Entity Admin / Proxy Catalog читают same-stem `.node` и `.lrentdat`. Переключение catalog на `.lrgeo` / `.lrgeodat` сломает `WorldFile.Open`.

Playtest retail runtime не выполнялся. Эти выводы опираются на DLL bytes, corpus paths и `WorldFile.Open`.

## 7. Что этот проход не закрывает

- DEC-48 independent runtime/corpus reconciliation остаётся открытым.
- Interactive Sector Data UI и Entity Admin UI не запускались. DEC-17 не принят.
- DEC-28 остаётся unresolved.
- Archive lookup case/Unicode/pak policy не измерен. KapDun U+00E4 не отображается на U+005F или U+0434.
- Original Genome не запускался и не диагностировался в этом GWE chat.
- Source, fixtures и существующие паспорта не редактировались.
