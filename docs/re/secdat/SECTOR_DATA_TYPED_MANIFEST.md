# Sector Data — typed manifest navigation verification

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `b522606a205c1c76a2af10ee008b487574980fb6`
**Тикет:** DEC-47 typed manifest navigation verification
**Правило:** `MainWindow.SectorData.cs`, `SecDat.cs`, save path, fixtures и ChatGPT-owned reports не редактировались. Найденные дефекты записаны, source не менялся.

Связанные документы: [SECTOR_DATA_MANIFEST_RESOLUTION.md](SECTOR_DATA_MANIFEST_RESOLUTION.md), [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md), [README.md](README.md).

DEC-47 `SECTOR_DATA_MANIFEST_RESOLUTION.md` измерял HEAD `1a43556`. Этот файл не является проверкой того снимка. После `d1f8165` ChatGPT landed `56b5262` / `d4968f7` / `77c41d0` и documentation commits `e06ea04` / `8bd76f6` / `6ebf0ee` / `b522606`. Ниже действует exact HEAD `b522606`.

## 1. Что проверялось

Read-only verification typed `.secdat` child rows после ChatGPT implementation.

- Построчное чтение `MainWindow.SectorData.cs` на HEAD `b522606`.
- `EyeToggle_PreviewMouseDown` / `EyeMatches` в `MainWindow.ScenePanels.cs`.
- `ShowGeometryFile` в `MainWindow.SectorMap.cs`.
- Loose corpus `D:\Data\Data\Projects_compiled`: 297 `.secdat`.
- Controls: CPT Dynamic, Ardea NPC_01, Lowpoly Geometry, оба KapDun.
- Сборка solution Debug `--no-incremental`, Formats.Tests `--no-incremental` и полный harness.
- Интерактивный клик Sector Data в этом проходе не выполнялся.

`git diff d1f8165..HEAD` не содержит изменений `GenomeWorldEditor.Vortice.Formats`, `EntityAdminSource.cs`, `ProjectContext.cs`, `SectorSaveService.cs`, `MainWindow.ScenePanels.cs`, `MainWindow.SectorMap.cs` и `tests`. Изменены только `MainWindow.SectorData.cs`, `AGENTS.md` и `gwe_changelog.txt`.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `b522606`:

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

## 3. Source: typed rows

`ReadPayloadRows` для `.secdat` читает `SecDat.Read` и строит по два artifact row на stem.

- Первый список `LrentdatFiles`: role `Dynamic`, header `stem + .lrent`, data `stem + .lrentdat`. Строки 2570.
- Второй список `NodeFiles`: role `Geometry`, header `stem + .lrgeo`, data `stem + .lrgeodat`. Строки 2571.
- Путь: `Path.Combine(directory, stem + ext)`, где `directory` — каталог самого `.secdat`. Строки 2539–2546.
- `File.Exists` на этом exact sibling. Нет world-leaf fallback, нет `RevealPayloadName`, нет `.node`.
- Исходный stem сохраняется в `ManifestStem` без `SecDat.Stem` и без Unicode normalize.
- Порядок: Dynamic stems в порядке первого списка, внутри stem header затем data; затем Geometry stems в порядке второго списка.

`PumpPayload` для `ManifestArtifact`:

- Label: имя файла, либо `[Missing] ` + имя файла. Строки 2503–2505.
- Key: `secdatPath + U+001F + manifest-artifact + U+001F + sourceIndex`. Строка 2506.
- Leaf: полный `ArtifactPath`. Строка 2512.
- Tag: `manifest-artifact` если exact sibling существует, иначе `manifest-missing`. Строка 2513.
- Kind после `77c41d0`: всегда `Entity`. Twist false.

`SourceIndex` у artifact `PayloadRow` остаётся default `-1`, поэтому `PumpPayload` использует `cursor + i`. Для `.secdat` это ordinal artifact row, не ordinal stem.

## 4. Double-click

`SectorDataList_MouseDoubleClick` сначала проверяет Tag, до Folder/Entity веток.

- `manifest-artifact` + `.lrgeo` / `.lrgeodat`: `ShowGeometryFile(row.Leaf)` на exact artifact path. Строки 29–31. `ShowGeometryFile` для `.lrgeo` читает sibling `.lrgeodat` через `ChangeExtension` в том же каталоге. Это существующий geometry inspection path, не `.node`.
- `manifest-artifact` + `.lrent`: `RevealSectorFile(artifact, false)` и `SelectSectorKey(artifact)`. Payload не раскрывается: `.lrent` не expandable.
- `manifest-artifact` + `.lrentdat`: `RevealSectorFile(artifact, false)`, затем `ToggleSectorPayload(artifact)` если файл ещё не expanded, затем `SelectSectorKey(artifact)`. Строки 35–38. Expansion идёт по реальному disk path, не по synthetic key.
- `manifest-missing`: log `exact sibling is missing; no fallback path was selected` и return. Строки 49–52. `RevealPayloadName` не вызывается.
- `SelectNavZone` для typed rows не вызывается: обе manifest ветки возвращаются раньше Entity/NavZone path. Обычные `.node` / `.lrentdat` entity rows по-прежнему идут через `SelectNavZone` / `FocusPayloadEntity`.

`RevealPayloadName` остаётся только для non-manifest Entity rows с пустым GUID. Typed `.secdat` rows туда больше не попадают.

## 5. Overlay, assign, keys, eye

- `CanTakeAssign` принимает только Folder и SourceFile `.node` / `.lrentdat`. Artifact rows — `Kind.Entity`, поэтому assign plus не ставится. Строки 169–174.
- `EyeMatches` для `Kind.Entity` требует `Tag.Length == 32`. `manifest-artifact` имеет длину 17, `manifest-missing` — 16. Scene hide/show по GUID не срабатывает. `SetRowHidden` возвращает 0.
- `CollectSectorStats` / `StampSectorRow` для SourceFile смотрят `row.Key`. Artifact Key synthetic, поэтому file hidden-all overlay на disk `.lrentdat` / `.node` этими rows не переписывается.
- `ReindexSectorRows` индексирует любой непустой `row.Key`, включая synthetic artifact keys. Disk inventory keys остаются отдельными строками, потому что synthetic key содержит `U+001F`. Collision synthetic key с disk path на корпусе: 0.
- Eye click всё же не полностью inert: `PaintMatchingEyes` вызывает `source.SetHidden(hidden)` и пишет log `Hidden/Shown: <label> (0)`. Scene items не скрываются. Интерактивно не кликалось; это source-line evidence.

## 6. Corpus

Census повторяет path construction `ReadPayloadRows` через `SecDat.Read` и `File.Exists`.

- `.secdat` 297, `SecDat.Read` 297/297 OK.
- Dynamic stems 100, Geometry stems 2405, artifact rows 5010.
- Dynamic header/data hit 98/98, miss 2/2.
- Geometry header/data hit 2403/2403, miss 2/2.
- `nodeFallbackCandidates=0`, `otherDir=0`, `pathOrExtStem=0`, `emptyStem=0`, `orderBreak=0`, `syntheticCollideDisk=0`.
- Все 8 miss — KapDun. Оба `.secdat` содержат stems `KapDun_Präasentation` / `KapDun_Präasentation_Spat` с U+00E4. Disk names в `KapDun_Pr_asentation` используют U+005F; в `KapDun_Prдasentation` используют U+0434. Exact sibling `File.Exists` = false. Соседний `.node` с U+00E4 stem тоже отсутствует. Нормализация не выполнялась.

Controls:

- `CPT_Quest_NPC_01.secdat`: Dynamic `CPT_Quest_NPC_01.lrent` + `.lrentdat`, оба Resolved. Geometry list пуст. `WorldFile.Open` на `CPT_Quest_NPC_01.lrentdat`: 2 entities.
- `G3_Myrtana_01_Ardea_NPC_01.secdat`: Dynamic `.lrent` + `.lrentdat` Resolved; Geometry `..._SHyb.lrgeo` + `.lrgeodat` Resolved.
- `G3_World_Lowpoly_01_Levelmesh_01.secdat`: Dynamic `.lrent` + `.lrentdat` Resolved; Geometry `_Spat.lrgeo` / `_Spat.lrgeodat` и `Landscape_01_SpG.lrgeo` / `.lrgeodat` Resolved. Соседний `_Spat.node` остаётся отдельным disk inventory файлом; `WorldFile.Open` на нём: 8386 entities. Manifest geometry rows на `.node` не ссылаются.
- Оба KapDun: 4 artifact rows, все Missing.

## 7. Defects

Source не менялся. Дефекты для ChatGPT:

1. `BeginPayload` после `00c2175` логирует `manifest layer stems=` + `rows.Length`. После typed expansion `rows.Length` равен числу artifact rows, не stems. CPT: 1 stem / 2 artifacts. Ardea NPC_01: 2 stems / 4 artifacts. Lowpoly: 3 stems / 6 artifacts. KapDun: 2 stems / 4 artifacts. Строка 2469.
2. Artifact rows после `77c41d0` имеют `Kind.Entity` и `Leaf = ArtifactPath`. `StampSectorRow` для `Kind.Entity` делает `SetLabel(Leaf)`. Строки 1710–1713. После `AnnotateSectorRows` / `AnnotateSectorRowsForSources` label становится полным путём, а префикс `[Missing]` теряется. Сразу после `PumpPayload` label ещё короткий; порча проявляется на следующем stamp. Интерактивно не воспроизводилось.
3. Eye click на artifact row не скрывает scene items, но переключает glyph этой row и пишет log с count 0. Это не полное inert.
4. Synthetic keys попадают в `_sectorRowByKey`. Disk file keys не перезаписываются. Если требование `77c41d0` читать как полное исключение из индекса, текущий `ReindexSectorRows` его не выполняет.

## 8. Что этот проход не закрывает

- Interactive Sector Data UI не запускался. CPT Dynamic, Ardea/Lowpoly Geometry и оба KapDun Missing не кликались.
- DEC-17 не принят.
- DEC-28 остаётся unresolved.
- Archive lookup case/Unicode/pak policy из DEC-47 §10 этим UI verification не закрыт.
- Original Genome не запускался и не диагностировался в этом GWE chat.
- Source, fixtures и ChatGPT-owned reports не редактировались.
