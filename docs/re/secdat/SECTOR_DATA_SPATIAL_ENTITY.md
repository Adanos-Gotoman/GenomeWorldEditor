# Sector Data — spatial-entity manifest association verification

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `ba34d798d54d6b43cab6b7cdf766fc8c179d4ba9`
**Тикет:** verify Sector Data spatial-entity manifest association
**Правило:** `MainWindow.SectorData.cs`, fixtures, save path и original game files не редактировались. Source не менялся.

Связанные документы: [DEC48_ENTITY_ADMIN_LAYER_MAPPING.md](DEC48_ENTITY_ADMIN_LAYER_MAPPING.md), [SECTOR_DATA_TYPED_MANIFEST.md](SECTOR_DATA_TYPED_MANIFEST.md), [SECTOR_DATA_MANIFEST_STEMS.md](SECTOR_DATA_MANIFEST_STEMS.md).

Этот файл измеряет exact HEAD `ba34d79`. Source `MainWindow.SectorData.cs` последний раз менялся в `ac5cb8a`. Typed-manifest HEAD `b522606` не является проверкой третьей `.node` строки. После `a83567a` в этот HEAD вошли только docs commits `f03964e` / `49f3120` / `ba34d79`.

## 1. Что проверялось

- Read-only чтение `MainWindow.SectorData.cs`.
- Loose corpus `D:\Data\Data\Projects_compiled`: 297 `.secdat`.
- Controls: CPT Dynamic, Ardea NPC_01, Lowpoly Geometry, оба KapDun.
- Reflection `ReadPayloadRows` против Debug WPF DLL.
- Solution Debug `--no-incremental`, Formats.Tests `--no-incremental`, полный harness.
- Интерактивный Sector Data UI не запускался.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `ba34d79`:

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 ошибок, 90 предупреждений.
- `dotnet build tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-incremental` — exit 0, 0 ошибок, 44 предупреждения.
- `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-build` — exit 0.

Host SDK `11.0.101`. Runtime `Microsoft.NETCore.App 8.0.34`.

Harness напечатал восемь passed suite lines и ноль skip:

- Proxy parser/resolver tests passed.
- PropertyID candidate index tests passed.
- Synthetic format-gap rejection tests passed.
- Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed.
- Local corpus format-gap tests passed.
- Runtime Game.dll control tests passed.
- Runtime SharedBase.dll control tests passed.
- Runtime Engine.dll control tests passed.

Formats.Tests не покрывает Sector Data UI.

## 3. Source review

`ReadPayloadRows` для `.secdat` вызывает:

- `AddManifestArtifacts("Dynamic", sec.LrentdatFiles, ".lrent", ".lrentdat")`
- `AddManifestArtifacts("Geometry", sec.NodeFiles, ".lrgeo", ".lrgeodat", ".node")`

Комментарий фиксирует, что `.node` — retail `ReadNodes` association, не третий член SECDAT list, и что резолвится только exact sibling.

Geometry stem даёт три artifact rows: `.lrgeo` header, `.lrgeodat` data, same-stem `.node` с ролью `Spatial entity payload`. Dynamic stem остаётся `.lrent` + `.lrentdat`.

Tooltip для `Spatial entity payload`: `Retail same-stem spatial entity association`. Остальные artifact rows: `SECDAT ... layer`.

Путь строится как `Path.Combine(directory, stem + extension)` только после проверки plain stem. `File.Exists` смотрит containing directory. Invalid: empty, `.`, `..`, rooted/drive, slash/backslash, NUL.

Double-click существующего `.node` artifact: `RevealSectorFile`, затем `ToggleSectorPayload`, если файл ещё не раскрыт, затем `SelectSectorKey`. `CanExpandSectorFile` включает `.node`. `BeginPayload` вызывает `ReadPayloadRows`.

`.node` payload: leading U16 `0x1E` идёт в `UnwrappedNodeFile.Read`; иначе `WorldFile.Open`. `UnwrappedNode3848File` в `MainWindow.SectorData.cs` нет.

## 4. Loose corpus

| Association | Hit | Miss |
|---|---:|---:|
| geometry same-folder `.lrgeo` | 2403 | 2 |
| geometry same-folder `.lrgeodat` | 2403 | 2 |
| geometry same-folder `.node` | 2403 | 2 |
| dynamic same-folder `.lrentdat` | 98 | 2 |
| dynamic same-stem `.node` | 0 | 100 |

Geometry stems 2405. Dynamic stems 100. Числа совпали с DEC-48 HEAD `e482014`. Cross-folder fallback не использовался.

Miss `.node`:

- `...\KapDun_Pr_asentation\KapDun_Pr_asentation.secdat` stem `KapDun_Präasentation_Spat` U+00E4. В папке лежат `KapDun_Pr_asentation_Spat.*` с U+005F.
- `...\KapDun_Prдasentation\KapDun_Prдasentation.secdat` stem `KapDun_Präasentation_Spat` U+00E4. В папке лежат `KapDun_Prдasentation_Spat.*` с U+0434.

Оба случая остаются Missing. Stem не нормализуется в U+005F или U+0434. Соседняя папка не подставляется.

## 5. Controls через ReadPayloadRows

- CPT Quest NPC_01: только Dynamic `.lrent` + `.lrentdat`. Spatial rows 0.
- Ardea NPC_01: Dynamic две строки; Geometry `_SHyb` `.lrgeo` / `.lrgeodat` / `.node`, все Found.
- Lowpoly: Dynamic две строки; `_Spat` и `Landscape_01_SpG` дают по три geometry rows, оба `.node` Found.
- Оба KapDun presentation `.secdat`: Dynamic и Geometry stems U+00E4, все sibling rows Missing, включая `.node`. Invalid нет.

## 6. NODE 0x38 / 0x48

На loose corpus найдено 7 unwrapped `.node` с leading U16 `0x38` или `0x48`. `ReadPayloadRows` для каждого вернул одну error row `old/unsupported format (need GENOMFLE)`. `WorldFile.Open` их отвергает. Bounded reader `UnwrappedNode3848File` в Sector Data не подключён. DEC-17 не принят. DEC-22/28 не закрыты.

## 7. Что не выполнялось

Интерактивный WPF UI не запускался. Playtest не выполнялся. Original Genome не запускался.
