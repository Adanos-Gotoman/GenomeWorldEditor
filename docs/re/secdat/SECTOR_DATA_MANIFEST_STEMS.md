# Sector Data — DEC-47 malformed manifest stem hardening

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `29e3487801520d310e860fd800537e6b316cc00d`
**Тикет:** DEC-47 malformed manifest stem hardening
**Правило:** `MainWindow.SectorData.cs`, `MainWindow.ScenePanels.cs`, `EyeRow.cs`, `SecDat.cs`, save path, fixtures и ChatGPT-owned reports не редактировались. Source не менялся.

Связанные документы: [SECTOR_DATA_MANIFEST_CORRECTIONS.md](SECTOR_DATA_MANIFEST_CORRECTIONS.md), [SECTOR_DATA_TYPED_MANIFEST.md](SECTOR_DATA_TYPED_MANIFEST.md), [SECTOR_DATA_MANIFEST_RESOLUTION.md](SECTOR_DATA_MANIFEST_RESOLUTION.md).

Correction re-verification `SECTOR_DATA_MANIFEST_CORRECTIONS.md` измерял HEAD `8315bb8`. Этот файл не является проверкой того снимка. После `1f0dcfe` ChatGPT landed `5e5b91d` / `19982e3` и documentation commits `2b6d187` / `29e3487`. Ниже действует exact HEAD `29e3487`. После измерения origin advanced docs-only до `80e2a25`. Source `MainWindow.SectorData.cs` не менялся. Этот файл измеряет HEAD `29e3487`.

## 1. Что проверялось

Read-only verification hardening некорректных SECDAT stem.

- Построчное чтение `ReadPayloadRows(.secdat)`, `PumpPayload`, double-click dispatch, `StampSectorRow`, `EyeRow.EyeGlyph`, `EyeToggle_PreviewMouseDown`.
- Reflection вызов private `MainWindow.ReadPayloadRows` на Debug DLL exact HEAD.
- Синтетические `.secdat` в `%TEMP%`: empty, `.`, `..`, `/`, `\`, `C:foo`, `C:\Windows\win`, `/foo`, `\foo`, UNC, NUL, `../secret`, `..\secret`. Рядом лежали trap-файлы вне containing directory.
- Loose corpus `D:\Data\Data\Projects_compiled`: 297 `.secdat`.
- Controls: CPT Quest NPC_01 Dynamic, Ardea NPC_01, Lowpoly Geometry, оба KapDun.
- Сборка solution Debug `--no-incremental`, Formats.Tests `--no-incremental` и полный harness.
- Интерактивный клик Sector Data в этом проходе не выполнялся.

`git diff 1f0dcfe..HEAD` меняет только `MainWindow.SectorData.cs`, `AGENTS.md` и `gwe_changelog.txt`. Formats, fixtures, save path и ChatGPT-owned reports не менялись.

Исправления:

- `5e5b91d` — stem проверяется до `Path.Combine` / `File.Exists`.
- `19982e3` — double-click на `manifest-invalid` логирует и возвращается без filesystem resolve.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `29e3487`:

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

## 3. Классификация Invalid

`ReadPayloadRows` для `.secdat` строки 2563–2567:

```
invalid = empty
  || stem == "." || stem == ".."
  || IndexOfAny('\', '/', ':', '\0')
  || Path.IsPathRooted(stem)
  || Path.GetFileName(stem) != stem
```

Для Invalid:

- `Path.Combine` не вызывается; `ArtifactPath` остаётся `""`. Строки 2569–2570.
- `File.Exists` не вызывается: `ManifestFound = !invalid && File.Exists(...)`. Строки 2575 и 2587.
- `ManifestStem` сохраняет исходный stem, включая пустую строку и NUL.
- `ManifestRole` остаётся `Dynamic header/data` или `Geometry header/data`.
- `ManifestOrdinal` остаётся zero-based индексом своего SECDAT списка.
- На каждый stem по-прежнему две rows.

`PumpPayload` строки 2516–2531:

- Invalid label: `[Invalid] ` + role + `: ` + original stem.
- Tag `manifest-invalid`.
- `File.Exists` повторно вызывается только при `!invalid`.
- Details: `Artifact: (not resolved)` и `Resolution: Invalid manifest stem: ...`.

Double-click строки 49–53: Tag `manifest-invalid` логирует `Sector manifest: invalid layer stem; no filesystem path was resolved.` и возвращается. `RevealSectorFile`, `ShowGeometryFile`, `SelectNavZone` не вызываются. Tag не равен `manifest-artifact`, поэтому geometry/lrent dispatch не берёт Invalid row.

`StampSectorRow` 1715–1719, `EyeGlyph` 34 и `EyeToggle_PreviewMouseDown` 164 по-прежнему смотрят префикс `manifest-`. Invalid rows остаются без assign `+` и без eye action.

Right-click не навигирует Invalid row: `Mode` = Entity, synthetic key не является существующей папкой, `CanCreateSectorHere` / `IsDeletableSector` ложны.

## 4. Синтетические stems

Reflection `ReadPayloadRows` на Debug WPF DLL HEAD `29e3487`. Результат harness: `RESULT PASS`.

Valid plain stems:

- Dynamic `ValidDyn` → exact sibling `.lrent` + `.lrentdat`, `Found=true`, `Invalid=false`.
- Geometry `ValidGeo` → exact sibling `.lrgeo` + `.lrgeodat`, `Found=true`, `Invalid=false`.

KapDun-like U+00E4:

- Stem `KapDun_Präasentation` / `_Spat` не Invalid.
- Path сохраняет U+00E4. Соседний `KapDun_Pr_asentation.lrent` не выбирается.
- `Found=false` → Missing, не Invalid.

Malformed, все 13 cases × 4 rows:

| case | stem | Invalid | Found | ArtifactPath |
|---|---|---|---|---|
| empty | `` | true | false | empty |
| dot | `.` | true | false | empty |
| dotdot | `..` | true | false | empty |
| slash | `foo/bar` | true | false | empty |
| backslash | `foo\bar` | true | false | empty |
| driveRel | `C:foo` | true | false | empty |
| driveAbs | `C:\Windows\win` | true | false | empty |
| rootedSlash | `/foo` | true | false | empty |
| rootedBack | `\foo` | true | false | empty |
| unc | `\\server\share\x` | true | false | empty |
| nul | `foo\0bar` | true | false | empty |
| traverse | `../secret` | true | false | empty |
| traverseWin | `..\secret` | true | false | empty |

Trap `secret.lrent` / `secret.lrentdat` лежали в parent directory. Invalid rows их не открыли и не пометили Found.

Mixed list `ValidDyn`, `..`, KapDun U+00E4 / `ValidGeo`, `foo/bar`:

- 10 rows, two-row-per-stem сохранён.
- Dynamic ordinals 0 / 1 / 2; Geometry ordinals 0 / 1.
- Valid resolved, `..` и `foo/bar` Invalid, KapDun Missing.

## 5. Corpus и KapDun

Census вызывает тот же `ReadPayloadRows`, не повторную копию predicate.

- `.secdat` 297, `ReadPayloadRows` 297/297 OK.
- stems 2505, artifact rows 5010, `odd=0`, `pairMismatch=0`, `ordinalMismatch=0`.
- `invalidRows=0`, `emptyStem=0`, `pathOrExt=0`.
- Dynamic header/data hit 98/98, miss 2/2.
- Geometry header/data hit 2403/2403, miss 2/2.
- Все 8 miss — KapDun U+00E4. `kapdunInvalid=0`, `kapdunMissing=8`, `kapdunFound=0`.

Controls:

- `CPT_Quest_NPC_01.secdat`: Dynamic `CPT_Quest_NPC_01.lrent` + `.lrentdat`, оба Resolved, ordinal 0.
- `G3_Myrtana_01_Ardea_NPC_01.secdat`: Dynamic pair Resolved; Geometry `_SHyb` pair Resolved.
- `G3_World_Lowpoly_01_Levelmesh_01.secdat`: Dynamic pair Resolved; Geometry `_Spat` ordinal 0 и `Landscape_01_SpG` ordinal 1 Resolved.
- Оба KapDun: 4 rows, stems `KapDun_Präasentation` / `_Spat` с U+00E4, `Invalid=false`, `Found=false`. Path не нормализован к U+005F или U+0434.

Retail corpus на этом проходе не содержит malformed stems. Invalid path проверен синтетикой, не retail files.

## 6. Что этот проход не закрывает

- Interactive Sector Data UI не запускался. CPT Dynamic, Ardea/Lowpoly Geometry, оба KapDun Missing и synthetic Invalid rows не кликались.
- DEC-17 не принят.
- DEC-28 остаётся unresolved.
- Archive lookup case/Unicode/pak policy из DEC-47 §10 этим stem verification не закрыт.
- Original Genome не запускался и не диагностировался в этом GWE chat.
- Source, fixtures и ChatGPT-owned reports не редактировались.
