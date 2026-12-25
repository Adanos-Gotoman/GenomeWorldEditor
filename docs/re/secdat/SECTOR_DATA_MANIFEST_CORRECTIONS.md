# Sector Data — DEC-47 correction re-verification

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `8315bb8d5960e976c9857aa2855d7e7aaf7fa58b`
**Тикет:** DEC-47 correction re-verification
**Правило:** `MainWindow.SectorData.cs`, `MainWindow.ScenePanels.cs`, `EyeRow.cs`, `SecDat.cs`, save path, fixtures и ChatGPT-owned reports не редактировались. Source не менялся.

Связанные документы: [SECTOR_DATA_TYPED_MANIFEST.md](SECTOR_DATA_TYPED_MANIFEST.md), [SECTOR_DATA_MANIFEST_RESOLUTION.md](SECTOR_DATA_MANIFEST_RESOLUTION.md), [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md).

Typed-manifest verification `SECTOR_DATA_TYPED_MANIFEST.md` измерял HEAD `b522606`. Этот файл не является проверкой того снимка. После `5c76f33` ChatGPT landed `61cb2db` / `1098343` / `ac30919` / `1f75a65` и documentation commits `7790b7b` / `ab31de8` / `8f43e97` / `8315bb8`. Ниже действует exact HEAD `8315bb8`.

## 1. Что проверялось

Read-only re-verification исправлений typed `.secdat` rows.

- Построчное чтение `MainWindow.SectorData.cs`, `MainWindow.ScenePanels.cs`, `EyeRow.cs` на HEAD `8315bb8`.
- `ShowGeometryFile` в `MainWindow.SectorMap.cs`.
- Loose corpus `D:\Data\Data\Projects_compiled`: 297 `.secdat`.
- Controls: CPT Dynamic, Ardea NPC_01, Lowpoly Geometry, оба KapDun.
- Сборка solution Debug `--no-incremental`, Formats.Tests `--no-incremental` и полный harness.
- Интерактивный клик Sector Data в этом проходе не выполнялся.

`git diff 5c76f33..HEAD` не содержит изменений `GenomeWorldEditor.Vortice.Formats`, `EntityAdminSource.cs`, `ProjectContext.cs`, `SectorSaveService.cs`, `MainWindow.SectorMap.cs` и `tests`. Изменены `MainWindow.SectorData.cs`, `MainWindow.ScenePanels.cs`, `EyeRow.cs`, `AGENTS.md` и `gwe_changelog.txt`.

Исправления:

- `61cb2db` — `StampSectorRow` сохраняет label artifact row; `BeginPayload` логирует `rows.Length / 2`.
- `1098343` — `EyeToggle_PreviewMouseDown` сразу возвращается для Tag `manifest-*`.
- `ac30919` — `EyeGlyph` для Tag `manifest-*` пустой.
- `1f75a65` — `ManifestOrdinal` хранит zero-based ordinal своего SECDAT списка; details показывают этот ordinal.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `8315bb8`:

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

## 3. Labels, assign, eye, stem count

`StampSectorRow` для Tag, начинающегося с `manifest-`, вызывает только `SetAssign(false)` и возвращается. Строки 1710–1715. `SetLabel(Leaf)` для `Kind.Entity` больше не выполняется на artifact rows. Поэтому после `AnnotateSectorRows` / `AnnotateSectorRowsForSources` label остаётся тем, что выставил `PumpPayload`:

- resolved: имя файла artifact, без полного пути;
- missing: `[Missing] ` + имя файла.

`PumpPayload` по-прежнему строит label так на строках 2510–2512. `Leaf` остаётся полным `ArtifactPath` и используется double-click, не label.

Assign:

- `CanTakeAssign` принимает только Folder и SourceFile `.node` / `.lrentdat`. Строки 169–174. Artifact rows — `Kind.Entity`, поэтому `MarkAssign` ставит `Assign=false`.
- `StampSectorRow` дополнительно вызывает `SetAssign(false)` для `manifest-*`.
- XAML показывает `+` только при `AssignVisibility`. На artifact rows `+` не появляется.

Eye:

- `EyeGlyph` возвращает пустую строку, если Tag начинается с `manifest-`. `EyeRow.cs` строка 34. Glyph глаза на artifact row не рисуется.
- `EyeToggle_PreviewMouseDown` после `e.Handled = true` сразу возвращается для Tag `manifest-*`. `MainWindow.ScenePanels.cs` строка 164. `SetRowHidden` / `PaintMatchingEyes` / log `Hidden/Shown` не вызываются.
- Кнопка глаза в `EyeRowTemplate` остаётся в разметке с пустым `Content`. Клик по этой пустой зоне не меняет viewport.
- `EyeMatches` для `Kind.Entity` по-прежнему требует `Tag.Length == 32`. `manifest-artifact` длина 17, `manifest-missing` длина 16.
- `StampSectorRow` для `manifest-*` не вызывает `SetHidden`. Hidden-all overlay disk file этими rows не переписывается.

Stem count:

- `BeginPayload` для `.secdat` логирует `manifest layer stems=` + `(rows.Length / 2)`. Строка 2476.
- `ReadPayloadRows` для каждого stem всегда добавляет header и data. На успешном `SecDat.Read` `rows.Length` чётный и равен `2 * (dynamic stems + geometry stems)`.
- Corpus: 297/297 `SecDat.Read` OK, 2505 stems, 5010 artifact rows, `stemCountMismatch=0`, `oddRowCount=0`.
- Controls: CPT 1 stem / 2 artifacts / log 1; Ardea NPC_01 2 / 4 / 2; Lowpoly 3 / 6 / 3; каждый KapDun 2 / 4 / 2.
- Если `ReadPayloadRows` ловит исключение, он возвращает одну non-artifact row `(read error: ...)`. Тогда `rows.Length / 2` даёт 0. На этом корпусе parse failure не было. Это edge diagnostic, не corpus defect.

## 4. Source-list ordinal (`1f75a65`)

`PayloadRow.ManifestOrdinal` default `-1`. Строка 2349.

`AddManifestArtifacts` пишет `ManifestOrdinal = i`, где `i` — zero-based индекс текущего списка. Строки 2550–2571.

- Dynamic header и Dynamic data одного stem получают один и тот же `i` из `sec.LrentdatFiles`.
- Geometry header и Geometry data одного stem получают один и тот же `i` из `sec.NodeFiles`.
- Geometry ordinal начинается снова с 0, а не продолжается после Dynamic rows.

`PumpPayload` пишет в details `Manifest list ordinal: ` + `rec.ManifestOrdinal`. Строка 2515. Header и data одной пары показывают одно и то же значение.

Synthetic key по-прежнему использует flattened UI index: `SourceIndex` у artifact row остаётся default `-1`, поэтому `sourceIndex = cursor + i`. Строки 2507 и 2513. Changelog `1f75a65` прямо оставляет flat index только как unique UI row key. Details ordinal и row key — разные величины.

Corpus:

- `ordinalMismatch=0`, `pairOrdinalMismatch=0`.
- `flattenedWouldDiffer=4713` из 5010 artifact rows: list ordinal не равен flattened index. Это ожидаемо после первой пары и после перехода Dynamic → Geometry.

Controls:

- CPT: обе Dynamic rows `listOrdinal=0`, `flatIndex=0/1`.
- Ardea NPC_01: Dynamic pair `listOrdinal=0` `flatIndex=0/1`; Geometry pair `listOrdinal=0` `flatIndex=2/3`.
- Lowpoly: Dynamic pair `0` / flat `0/1`; Geometry `_Spat` pair `0` / flat `2/3`; Geometry `Landscape_01_SpG` pair `1` / flat `4/5`.
- Оба KapDun: Dynamic pair ordinal 0, Geometry pair ordinal 0; все 4 rows Missing.

## 5. Typed rows, KapDun, double-click

Typed mapping не изменился относительно `b522606`:

- первый список Dynamic: `.lrent` + `.lrentdat`;
- второй список Geometry: `.lrgeo` + `.lrgeodat`;
- путь только containing directory + exact `File.Exists`;
- нет `.node` fallback, нет Unicode normalize.

Corpus hits: Dynamic header/data 98/98, Geometry header/data 2403/2403. Miss 2/2/2/2, все KapDun U+00E4. `nodeFallbackCandidates=0`, `emptyStem=0`, `pathOrExtStem=0`, `syntheticCollideDisk=0`.

Double-click path не менялся:

- `manifest-artifact` `.lrgeo` / `.lrgeodat` → `ShowGeometryFile(row.Leaf)`;
- `manifest-artifact` `.lrent` → `RevealSectorFile` + `SelectSectorKey`;
- `manifest-artifact` `.lrentdat` → reveal, expand real disk path, select;
- `manifest-missing` → log и return, без fallback.

`WorldFile.Open` CPT `.lrentdat`: 2 entities. Lowpoly `_Spat.node`: 8386 entities. Manifest geometry rows на `.node` не ссылаются.

## 6. Что осталось с прошлого verification

Не входит в текущее assignment как обязательный fix, source не менялся:

- Synthetic keys по-прежнему индексируются в `_sectorRowByKey` через `ReindexSectorRows`. Disk file keys не перезаписываются, потому что synthetic key содержит `U+001F`. Collision на корпусе 0.

Предыдущие дефекты `b522606` на этом HEAD закрыты source-line evidence:

1. stem log считает `rows.Length / 2`;
2. `StampSectorRow` не переписывает artifact label и не снимает `[Missing]`;
3. eye glyph пустой, eye click для `manifest-*` сразу возвращается.

## 7. Что этот проход не закрывает

- Interactive Sector Data UI не запускался. CPT Dynamic, Ardea/Lowpoly Geometry и оба KapDun Missing не кликались.
- DEC-17 не принят.
- DEC-28 остаётся unresolved.
- Archive lookup case/Unicode/pak policy из DEC-47 §10 этим UI re-verification не закрыт.
- Original Genome не запускался и не диагностировался в этом GWE chat.
- Source, fixtures и ChatGPT-owned reports не редактировались.
