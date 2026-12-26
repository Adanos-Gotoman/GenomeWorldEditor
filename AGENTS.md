# AGENTS.md — GenomeWorldEditor

## Назначение
GenomeWorldEditor — Windows WPF редактор миров Gothic 3: исследование оригинальных форматов, декомпиляция, визуализация, редактирование и обратная сериализация. Главная цель и этапы заданы в `docs/DECOMPILATION_ROADMAP.md`.

## Технологии и ограничения
- C# 12, .NET 8, WPF, Vortice / Direct3D.
- Qt не использовать.
- Существующие решения, рендерер и рабочие pipeline сохранять; не проводить масштабный рефакторинг без отдельного тикета.
- Не менять .sln, .csproj, NuGet.config и зависимости без отдельного согласования.

## Структура
- `GenomeWorldEditor.Vortice.Core/` — ядро и рендеринг.
- `GenomeWorldEditor.Vortice.Formats/` — оригинальные format readers/writers.
- `GenomeWorldEditor.Vortice.Wpf/` — приложение и UI.
- `docs/DECOMPILATION_ROADMAP.md` — главный технический план.
- `docs/re/<format>/` — паспорта форматов, evidence, гипотезы.
- `gwe_changelog.txt` — оперативные задачи и фактический статус.

## Сборка и проверки
- Сборка: `dotnet build GenomeWorldEditor.Vortice.sln -c Debug`.
- Тесты: `dotnet test` (с учётом реально существующих test projects).
- Перед коммитом format changes выполнить релевантные regression tests.
- Не заявлять, что сборка/тест/запуск игры успешны, если они фактически не выполнялись.

## Архитектурные правила
- Binary parsing не размещать в WPF/UI; UI использует сервисы и общую semantic model.
- Reader обязан быть bounded: вложенный блок не читает за объявленной границей.
- Parse result различает Success, Partial и Failure; содержит consumed/opaque ranges, warnings/errors и контекст offset/version/block.
- Неизвестные блоки/поля сохранять как opaque bytes, включая порядок, размер и известные metadata.
- Неизвестное значение не подменять догадкой.
- Reference resolution различает Resolved, Missing, Ambiguous и Invalid.
- Неоднозначный GUID никогда не разрешать выбором первого совпадения.
- Долгие операции async, cancellable, с прогрессом.
- Все данные semantic model имеют provenance: исходный файл/слой/версия/range, где доступно.
- Writer использует согласованную схему reader; round-trip и редактирование тестируются отдельно.
- UI маркирует подтверждённые, гипотетические и RAW значения раздельно.

## Достоверность
Статусы A/B/C/R/U определены в roadmap. Статус структуры не означает доказанную семантику каждого поля. Отдельно измерять coverage, structural correctness, semantic coverage, opaque coverage, round-trip и game validation. Не использовать единый процент декомпиляции.

## Роли

### ChatGPT — архитектор, интегратор, Entity/Project Admin
- Владеет общей архитектурой, semantic model, reader/writer contracts и критериями качества.
- Проводит DEC-00 инвентаризацию текущего кода и восстанавливает связи с уже выполненными работами.
- Развивает Entity Admin и Project Admin поверх общей модели.
- Интегрирует format-specific результаты Grok, добавляет диагностику, тесты, индексы и resolution.
- Сохраняет работающие import/save/render/terrain/collision механизмы.
- Не делает повторный reverse engineering известного формата без конкретного gap/contradiction.
- Не меняет код только ради косметической архитектурной унификации.

### Grok — локальный reverse engineering оригинальной игры
- Имеет доступ к локальной установленной Gothic 3, Data, PAK, DLL, ресурсам, оригинальным инструментам и рабочему локальному проекту пользователя.
- В первую очередь систематизирует уже накопленные знания/реверс, исходные ссылки и доказательства; не начинает известные форматы с нуля.
- Сопоставляет GWE с оригинальными DLL, классами/методами, g3dit и независимыми реализациями.
- Исследует только gaps и противоречия, выявленные аудитом.
- Для каждой схемы создаёт format passport с локальными sample hashes, offsets, sizes, versions, invariants, evidence, неизвестными зонами и тестами.
- Результаты записывает в `docs/re/<format>/`; игровые бинарники и DLL в git не добавляет.
- Реализует согласованные format-specific парсеры/декодеры только в назначенных файлах.
- Не меняет общие reader/writer contracts, semantic model, UI или чужие файлы без координации.
- Не объявляет структуру подтверждённой по одному успешному parse.

### Пользователь — владелец локальной среды и acceptance
- Предоставляет локальный доступ/пути к игре и Data через свою машину и запускает предложенные команды.
- Выполняет сборку, тесты и проверку GWE/оригинальной игры.
- Подтверждает acceptance по реальным игровым сценариям.
- Запись и эксперименты выполняет только на копиях.

## Совместная работа и автономное выполнение
- Единственная рабочая ветка: `gwe_projectStruct`.
- Пользователь не должен быть диспетчером между агентами и не должен согласовывать каждое небольшое техническое решение.
- После команды пользователя «начинай» агенты самостоятельно выполняют следующий безопасный этап Roadmap до получения проверяемого результата: исследуют код, вносят изменения, добавляют тесты/документацию и коммитят в рабочую ветку.
- Не спрашивать разрешения на обратимые локальные изменения, уточнение документации, тесты, диагностику, исправления ошибок и реализацию уже утверждённой архитектуры.
- Спрашивать пользователя только при реальном блокере, неоднозначном продуктовом выборе, риске потери данных, изменении публичного поведения/формата, требовании доступа к его машине или destructive action.
- Если блокер требует участия пользователя, задавать один короткий конкретный вопрос и продолжать независимую работу.
- Не перекладывать на пользователя выбор технической последовательности. Владелец этапа сам выбирает следующий безопасный шаг в рамках Roadmap.
- До параллельной работы назначить владельца и точные файлы; никогда не редактировать один файл одновременно двумя агентами.
- ChatGPT владеет общей архитектурой, контрактами, интеграцией и UI; Grok владеет локальным reverse engineering и format-specific задачами. Каждый коммитит свои файлы напрямую в `gwe_projectStruct`; общие файлы меняет назначенный владелец.
- Не ждать отдельного одобрения на каждый commit. Коммитить небольшими логическими порциями с понятными сообщениями.
- Новые гипотезы и результаты фиксировать в `docs/re/<format>/`, статус задач — в `gwe_changelog.txt`.
- Не повторять уже сделанный реверс. Повторное исследование допускается только при конкретном пробеле, противоречии, новом варианте формата или непокрытом тесте.
- Если локальная сборка/игровая проверка недоступна агенту, всё равно выполнить доступную работу и явно записать, что осталось проверить; не объявлять задачу закрытой без acceptance.
- В каждом пользовательском отчёте давать только: что готово, что делается следующим, требуется ли действие пользователя. Не пересказывать весь Roadmap без запроса.

## Безопасность
- Игровые Data, PAK, DLL, exe, memory dumps и пользовательские проекты — только локальные источники; не коммитить.
- Не коммитить bin/, obj/, .vs/, временные анализаторы и большие игровые samples.
- Все изменения игровых файлов — только на копиях.
- Не удалять старый parser до parity на корпусе.
- Не менять подтверждённый terrain/collision/world save pipeline без отдельной регрессии.

## Актуальная координация (2026-12-23)
- PRJ/PRJDAT: паспорт первого прохода уже существует в `docs/re/prj/README.md`. Не назначать Grok повторный паспорт. DEC-04-PRJ-02 (ChatGPT): структурный reader ActiveWorld и списка миров вместо substring-эвристики, с bounded reads и regression. DEC-04-PRJ-03 (Grok): только дополнительные уникальные варианты/retail PAK и локальная проверка по необходимости, после текущей работы ВКС. Один уникальный комплект не доказывает общий формат.
- Git является каналом координации: перед новой задачей читать roadmap, changelog и соответствующий паспорт. Статус паспорта отделять от статуса реализации и acceptance.


## Expensive integration-test cadence
- Do not ask the user to rebuild the full world after every small UI or tree change. Batch related changes and request one visual regression after a coherent milestone.
- Use `dotnet build` as the lightweight compile gate when available; distinguish it from the expensive Build World operation inside GWE.
- Request a full world rebuild only when changes affect world parsing, scene construction, geometry, transforms, or serialized data. For UI-only tree changes, reuse the already built scene and reopen/refresh the affected panel when possible.
- Keep commits small and independently reversible, but consolidate user-facing test requests into a single practical test package.

## Координация после новых паспортов (2026-12-23)
- Grok завершил первые проходы WKS, WKSDAT, DB/DBDAT и LRTPL/LRTPLDAT/LRTPLDATASC. Ссылки собраны в `docs/re/README.md`; повторно эти паспорта не заказывать.
- Текущий следующий участок Grok: DEC-06-LRTPL-EVIDENCE — независимо проверить соответствие GUID в строках `.lrtpldatasc` GUID заголовка соответствующего `.tple`, проверить дубликаты/отсутствующие ссылки и варианты кодировок. Число N, 20-byte ID и ContextBox semantics не считать установленными без дополнительных образцов/runtime evidence.
- ChatGPT: DEC-06-LRTPL-CATALOG — спроектировать и реализовать read-only каталог template layers по `.lrtpldatasc` с сохранением исходного GUID, N, имени файла, source path и диагностик missing/duplicate/ambiguous. Не менять template writer и не подменять текущую загрузку `.tple` до проверки совместимости.
- Grok может продолжать иные паспорта только после записи evidence и проверки, что соответствующего reader/паспорта ещё нет. ChatGPT не дублирует его локальный реверс.
- PRJ structural reader уже реализован; его acceptance остаётся открытым до локального build и regression. Не выдавать его за полностью принятый формат.

 
## Координация после синхронизации Grok (2026-12-23)
- DEC-06-LRTPL-EVIDENCE завершён Grok: commit `1715c83`, отчёт `docs/re/lrtpl/LRTPL_GUID_EVIDENCE.md`. Не назначать повторную сверку GUID.
- Grok сейчас выполняет первый проход `.lrgeo` (DEC-07-LRGEO). Не редактировать его исследовательские файлы параллельно; дождаться паспорта, затем назначать узкие задачи интеграции.
- ChatGPT продолжает DEC-06-LRTPL-CATALOG: read-only каталог записей `.lrtpldatasc` с точным сохранением исходных данных и диагностикой ambiguous/missing/mismatch/unreadable. Не интерпретировать N, не менять writer и не выбирать произвольный файл при duplicate GUID.


## LRTPL catalog implementation status (2026-12-23)
- `LrtplTemplateCatalog.Read` is implemented (commit `8cf22ba`) as a read-only Formats API. Build/corpus/malformed regression remains pending.
- Do not wire it into the existing template loader yet. First review the API and validate it against the Grok evidence corpus; UI/browser integration is a separate follow-up.

- DEC-06-LRTPL-CATALOG now also has a source-agnostic overload (list bytes + sibling path keys + lazy byte reader) for loose/PAK/VFS integration; commits `dedfeec` / `a7f8ce9`. The filesystem overload remains available. WPF resolver/PakStore wiring and all build/corpus acceptance are still pending; do not mark the catalog fully accepted.

- Template Layers UI first pass is now present: `TemplateLayerBrowserWindow`, `MainWindow.TemplateLayers.cs`, and Tools menu entry. It is read-only and uses current resolver Data/PAK indexes. Do not claim accepted until Windows build and loose/PAK visual checks pass; do not connect it to entity creation/writing yet.

- Template Layers browser now drills into verified TPLE rows and displays header/property-set/property/parent-child evidence read-only. `TemplateFileReader.Header.ParentIndices` preserves incoming sub-entity links; multiple parent links are not collapsed. Do not treat this as a runtime Entity or create/save template entities until a separate format-correct factory and acceptance tests exist.

- DEC-06 catalog browser is now reachable from Entity Admin → Templates via `Browse template layers (.lrtpldatasc)` (commits `745ad96`, `0eab3ca`). It reuses the attached `WpfResourceResolver` and the existing read-only browser; do not create a second LRTPL parser. Existing `Audit templates` is still the separate loose-TPLE GUID/ref audit. Treat these as complementary until a shared Template Engine is explicitly implemented. Build and loose/PAK acceptance remain open.

- DEC-06 Template Graph now has `TemplateGraphIndex`: keep `.lrtpldatasc` helper/catalog GUID (first 16 bytes) distinct from non-helper entity GUID (full 20 bytes) used by `RefTemplate`. Resolve RefTemplate only against a unique entity GUID; preserve missing/ambiguous/invalid/cycle outcomes. Never merge properties or claim inheritance semantics from links alone. Entity Admin audit uses this graph; validate on full local template corpus before acceptance.

- UI terminology: call traversal `RefTemplate chain`, not semantic inheritance, until inherited/overridden property behavior is independently proven. TPLE detail panes must display helper/catalog GUID separately from non-helper entity-definition GUID.

- Template audit reports graph-level RefTemplate states (resolved/missing/ambiguous/invalid) separately from legacy header counters. Only display candidate lists for `Ambiguous` edges; a uniquely resolved edge is not an ambiguous candidate set.

- DEC-06 cross-layer catalog graph: `TemplateLayerGraphIndex` joins `.lrtpldatasc` entries to TPLE definitions only by both the catalog/helper GUID and the resolved source path. Keep unresolved rows unresolved. `Audit all layers` is opt-in and scans current loose Data plus loaded PAK sources. It does not prove a placed NODE/LRENTDAT entity's template origin; do not map `CreatorGuid` to TPLE without separate evidence.

- Template Layers audit correction: the first local audit counted the same retail resources twice through `Data/Templates/...` and `Templates/...` aliases. The browser now canonicalizes this known prefix before deduplication; disk-first enumeration keeps loose Data authoritative over PAK. Re-run the audit before using its counts. Do not interpret the earlier 6,146 duplicate catalog GUID groups as real format duplicates.

- Latest user-confirmed Template Layers audit passed source de-duplication: 328 layers, 6,295 TPLE, 6,244 parsed, 51 parse failures, 6,147 rows, 6,124 joined, 23 unresolved, one cross-list repeated GUID group, zero layer read failures. Interpret 23 as 17 unsupported `02 00 00 00` entries + 2 TimeBubble GUID mismatches + 2 Ortega encoding/name candidates + 2 missing MCMax/SCMax. The one repeated GUID is shared by the two Küstenregion list copies, not duplicated within one list. Do not auto-resolve any of these by filename/GUID guessing.
- TPLE parser failures are 50 `02 00 00 00` layout files (25 `_deleted`) plus one known waterfall wrapped-table desynchronization. These are unsupported/failed parser cases, not automatically corrupt files.
- Template audit diagnostics now expose each unresolved catalog row and its preserved source diagnostic; rebuild and rerun after commit `75a0ed2` before treating the expanded breakdown as locally verified.


- Expanded Template Layers audit diagnostics retain the catalog parser's per-row message, list unresolved rows and duplicate-GUID provenance, and count `02 00 00 00` TPLE failures separately. The expanded result tuple includes both failure counters; latest fix `f3a7e86`. User Windows rebuild/rerun is still required.

- NODE instance identity work: `NodeFile.EntityPose` preserves the 20-byte creator stamp after the entity-level creator flag (`EntityCreatorStamp`) and the 20-byte creator stamp after the outer record flags when `hasOuterCreator && !disablePatch` (`OuterCreatorStamp`), plus presence flags and `DisablePatch` (commit `1232fcc`). These are positional/raw fields only. Do not equate either to TPLE CatalogGuid/EntityGuid/RefTemplate until a corpus census and independent byte-level evidence establish the relationship. Windows build and representative source-byte validation are pending.

- Follow-up `f14b515`: `EntityPose` also retains the NODE entity ordinal and name, and distinguishes the outer creator flag from whether an outer 20-byte creator stamp is actually present (`disablePatch` can suppress the GUID read). This prevents conflating flag presence with GUID presence.

- Correction from source-level cross-check (`a0e9c7d`, `cd43d0a`): `WorldFile.ReadNodeEntity` and `ReadLrentEntity` consume 20 bytes for creator stamps, while the actual entity GUID remains 16 bytes. `NodeFile` now reads both creator stamps as 20 raw bytes and retains them under `EntityCreatorStamp` / `OuterCreatorStamp`; ordinary entity `Guid` remains 16 bytes. This fixes a four-byte cursor drift in each present creator stamp. Windows build and corpus comparison remain pending.

- `LrentdatExtractor` was aligned with the authoritative `WorldFile` framing (`5072041`, `f64a68a`): LRENTDAT's creator stamp is 20 bytes; NODE consumes outer flags, spatial version, inner 20-byte creator stamp, entity body, then the optional outer 20-byte stamp only when `hasOuterCreator && !disablePatch`. The extractor now records entity ordinal and both raw stamps instead of skipping/misaligning them. Entity GUID remains 16 bytes. Build and corpus comparison are still required.

- DEC-08 shared entity core: for standard `GENOMFLE` NODE/LRENTDAT, `NodeFile.Read` and `LrentdatExtractor.Extract` now first route through `WorldFile.Open` + `WorldFile.BodyOf`; format-specific entry/fallback readers remain for unsupported/tableless variants. NODE vegetation nested payload still uses its specialized decoder over the canonical raw entity slice. Keep entity GUID (16 bytes), entity creator stamp (20 bytes), outer NODE creator flag, `DisablePatch`, and optional outer creator stamp (20 bytes) distinct. Do not delete fallbacks or claim parity until Windows build and corpus comparison pass. Commits `05f464e`, `087e93a`, `647726b`, `c8592c4`.

- Follow-up guards `3398a12` / `7a23dbb`: if `WorldFile.BodyOf` does not yield one property-body per parsed class header, the adapters throw into the legacy recovery reader instead of silently returning incomplete resource references. This is a structural parity guard, not a full property-value parity test.

- Compile-review follow-up `a1c6f09`: added the LINQ import required by the NODE adapter's string-table snapshot. No local Windows build is available from the GitHub editing session; compile and corpus acceptance remain explicitly pending.

- DEC-09 typed Property Set values: WorldFile.Field.RawData preserves exact serialized payload. ValueKind is conservative; primitive decode only for known exact widths (bool/bCBool, float/bCFloat, short=2, int/bCInt=4, long=8). Float uses invariant G9 and must not coerce NaN/Infinity to zero. Enum-like PropertyContainer values remain numeric; symbolic names are not guessed. Proxy scalar/array payloads now have conservative measured-layout decoders attached to WorldFile.Field; unknown values remain RAW. Commits 2c93884, b666d91, 84ed0bc, f2a8bf4, 589d533. Windows build and raw-byte comparison pending.

- DEC-09 follow-up `c606184` removes the obsolete duplicate FloatList/F3 formatter left by the initial refactor; `29c98d1` restricts scalar float decoding to exactly four bytes. Other sizes stay raw rather than being partially interpreted. Entity Admin already displays Field.Text, so the safer bool/float formatting flows through without a UI-specific decoder change.

- Entity Admin now exposes the selected property's exact raw payload (up to 64 bytes, with total length) in the bottom detail pane; the property model carries a RAW preview alongside the formatted value (`a8d17a5`, `b0b69cf`). This is diagnostic display only and does not change file bytes.

- Build feedback follow-up: commit f9e3707 fixes two compile errors in typed field decoding: CreateField is now an instance method so it can resolve string-table references through StrAtValue, and the 16-bit string-table index is explicitly widened to ulong. RawData remains declared on WorldFile.Field and is used by EntityAdminSource; if a local build still reports CS1061 for RawData after pulling this commit, check that the working tree is on gwe_projectStruct and rebuild the Formats project to eliminate stale binaries.

### Batched acceptance / small test world
- Accumulate manual acceptance tickets in the roadmap; do not request full world rebuild for isolated UI changes. Close only after user confirmation.
- Pending batch: NPC single/double LMB on head/body, logical NPC selection in Sector Data, explicit component selection (Alt/tree), gizmo and selection synchronization (7cc002c, 6629885); DEC-09 typed field/raw display regression and corpus parity.
- Prioritize a minimal native-format test project: empty world with PRJ/sector/layer chain, create static Entity and dynamic Entity, instantiate TPLE with unique GUID, edit transform/properties, save and reopen original formats. Validate in editor and game separately. No invented persistent format. Use this small project for fast regression tests before full-world acceptance.

- Grok completed DEC-09-PROXY-EVIDENCE (`ed08428`). Treat docs/re/proxy/README.md as evidence. `EntityProxyReference`, `EntityProxyArray`, and `EntityProxyResolver` are implemented and attached to `WorldFile.Field` (`84ed0bc`, `f2a8bf4`, `589d533`). Scalar proxy exact measured sizes/prefixes: empty 3 bytes `01 00 00`; non-empty 23 bytes `01 00 01` + 16-byte GUID + 4-byte opaque tail. Resolve entity proxy only against entity GUIDs, template proxy only against non-helper TPLE header GUIDs. Resolver distinguishes Unique/Missing/Ambiguous/Invalid; never pick first duplicate or invent missing target. Keep RawData; unknown forms and non-empty pointer arrays stay opaque. Existing dependency-free harness at `tests/GenomeWorldEditor.Vortice.Formats.Tests/` was expanded with malformed array, null element, missing and invalid-reference fixtures (`1a9d3d6`). Windows build/run and corpus acceptance remain pending. Next: construct project-wide indexes, wire resolved references into Entity Admin while retaining RAW, then validate on the full local corpus.
- SPT passport (`4e9b95b`) covers 98/98 first-pass files and BuildPreview; token 12000 tail and native retail geometry equivalence remain unresolved.

- Required final deliverables: after workflows stabilize, write creator-facing GWE documentation (not reverse-engineering documentation) and a complete beginner's zero-to-world Gothic 3 creation course for the user. Keep internals in developer docs; explain user workflows plainly. Do not slow current engineering by asking the user to study internals or repeatedly seek approvals.
- Final representative test world must cover one of each supported family: static and dynamic entities, NPC, start/freepoint, nav zone/path, vegetation/SpeedTree, materials/textures, lights/lightmaps, interactive furniture/container/door, custom barrier+collision, PFX preview and other discovered families. Include user-created visual asset/archetype. For editor-only preview features, distinguish preview validation from saved/in-game content. Existing new-world creation, in-game loading and static insertion are already user-confirmed; do not reimplement.


## Proxy decoder regression update (2026-12-24)
- The existing dependency-free test harness was extended in place; do not add a second test project. Added checks for array count/length mismatch, null array-element rejection, `Resolve(null) == Invalid`, and missing entity references. Commit `1a9d3d6`.
- GitHub editing session cannot run the .NET harness. User-side `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj` remains required before acceptance.


## DEC-09 proxy integration status (2026-12-24)
- User acceptance: dependency-free proxy harness passes; full solution build succeeds with 0 errors and 46 existing warnings.
- Added a project-wide read-only index over `.node`/`.lrentdat` files referenced by the project's `.secdat` manifests. Duplicate layer paths/GUIDs are retained for Ambiguous resolution; ambiguous leaf-name paths are not guessed.
- Added VFS exact-entry byte reads and a TPLE index across loose Data and loaded PAK resources. Index every non-helper header (not only the primary convenience `EntityHeader`); proxy identity uses the first 16 bytes of the measured 20-byte header GUID. Same virtual path prefers loose disk over PAK; duplicate GUIDs across distinct paths remain ambiguous.
- Entity Admin now formats measured scalar and `bTObjArray` proxy references with resolution status and, for Unique, target name/path. Exact RAW preview remains available in the property detail pane. Unknown proxy layouts remain RAW.
- New local acceptance is required: `dotnet build GenomeWorldEditor.Vortice.sln`, open a real `.prj`, open Entity Admin, wait for the proxy index summary, and inspect known controls from `docs/re/proxy/README.md` (Ardea NavZone Owner should resolve to `#541:Ardea`; the 2 KapDun GUID groups must remain Ambiguous; the 28 missing entity proxy records must remain Missing; template proxies and TeachSkills elements should resolve against non-helper TPLE headers). Do not close corpus acceptance until counts match the evidence passport.


## NAVMAP-FREEPOINT-PERF-01 (2026-12-24)
- User reports that enabling World NavMap hard-freezes GWE. Source inspection found a quadratic duplicate check in `PlaceFreePoints`: every freepoint scanned the growing `scene.Items` list, and each accepted point also expanded the scene. The default NavMode.All path includes freepoints, so this cost is hit when enabling the main NavMap toggle.
- Replaced repeated scene scans with one case-insensitive GUID HashSet built once per placement pass; new points register their GUID as they are inserted (`52113b6`). This reduces duplicate detection from O(existing-scene × freepoints) to O(existing-scene + freepoints).
- This is a targeted mitigation, not yet proof that NavMap is fully responsive: polygon extraction/triangulation, geometry upload and per-point UI bookkeeping still need profiling on the user's full project. Windows build and acceptance are pending. Until the new build is tested, avoid enabling the main NavMap toggle on a large world; use the existing "Only NavMap" menu item only after confirming the app remains responsive.


## NAVZONE-SELECTION-01 (2026-12-24)
- User reports that a NavZone cannot be selected/focused from Sector Data; double-clicking a NavZone row instead returns camera focus to the whole world.
- Root cause in current architecture: `NavExtract.ReadFile` recognizes `gCNavZone_PS` and emits only flattened aggregate `Fill`/`Edges` arrays. It discards per-zone identity (entity GUID, name, source NODE, polygon). The NavMap is therefore render-only aggregate geometry, not a collection of selectable scene objects.
- Sector Data double-click dispatches Entity rows to `FocusPayloadEntity`; this only finds ordinary scene items by GUID or falls back to a position from the payload. File/folder rows go through `FocusSectorScope`/`FrameSectorRow`, which frames every scene object matching the file/folder. Neither path can select a particular NavZone polygon.
- Required implementation: preserve a per-zone record during NODE extraction (source file, entity GUID, entity name, polygon vertices/world transform); maintain a GUID-to-zone map when publishing NavMap; make Sector Data NavZone double-click resolve the exact record, focus its polygon bounds, and visually highlight/select only that zone without selecting an unrelated actor. Keep aggregate NavMap rendering unchanged. If mapping is missing/ambiguous, report that explicitly and do not silently frame the whole world.
- Manual acceptance: open a world with known NavZones; expand the NODE in Sector Data; double-click a named NavZone; camera frames that polygon only and a clear selected-zone highlight appears; double-click another zone changes the highlight; no whole-world reset. Confirm ordinary Entity and sector-file double-click behavior is unchanged.


## NAVZONE-SELECTION-01 — implementation pass (2026-12-24)
- NavExtract now retains per-zone records (name, 16-byte GUID, source NODE path, world-space polygon) alongside the existing aggregate Fill/Edges buffers (ad8ab71). Aggregate rendering semantics remain unchanged.
- Sector Data entity double-click now resolves the row GUID against those records. If navigation data has not been scanned yet, it starts a background NODE read and focuses the requested zone when the scan completes. Focus is computed from that polygon's own bounds; it does not call FocusSectorScope or frame the whole sector/world (395f061).
- Added a dedicated selected-zone outline in the navigation renderer. The selection is retained independently from the aggregate NavMap geometry and can render without enabling the full NavMap (901e1a0, 5743cd5, 98e6cf2). Dropping the navigation cache clears the selection (6d6109b).
- Local build and manual acceptance are pending. Test a known NavZone row in Sector Data: first double-click may trigger background indexing; after it completes, double-click again if necessary. Expected: camera frames the polygon only and a red outline identifies the selected zone. Switch to another zone; the outline and camera target must update. Verify ordinary entity/file double-click remains unchanged. If a GUID has no indexed polygon, current generic entity focus may still be used; add explicit NavZone-type detection/diagnostic if corpus testing exposes that case.

## BIK scope decision (2026-12-24)
- .bik is Bink video/media, not a world-structure dependency. It is not required for PRJ/World/sector/NODE/Entity/Property Set/World Graph reconstruction or editable world serialization. Keep any Grok BIK notes as optional media-format research only; do not block DEC-00/World Graph/Entity creation on a BIK reader or playback UI. Revisit only if a later Media Browser/cutscene workflow is explicitly prioritized.


## SECTOR-LOGICAL-PAYLOAD-01 (2026-12-24)
- User screenshot shows Ardea NavZones SHyb.node as (empty) despite visible NavMap. Confirmed BeginPayload bypassed ReadPayloadRows for NODE/LRENTDAT and used ScenePayload exclusively. Commit 63ba6f4 restores asynchronous original-file enumeration and MergeAssigned for session inserts; parser exceptions now appear as read-error rows. Lazy NavZone scan is restricted to names containing NavZone rather than intercepting all entity clicks. Name detection is provisional, not a verified property-set classifier.
- Pending local build and batched acceptance: expand Ardea SHyb NODE and CStat NODE, verify logical rows and GUIDs, NavZone focus, NPC grouping/visual selection and inserted entities. Original-file flat rows replace scene-derived grouping; hierarchy and live edits need regression review. No corpus parity claimed.

- Follow-up e855847: Sector Data payload records classify NavZone by parsed gCNavZone_PS, not name. Polygon lookup requires exact normalized source path and GUID; duplicate matches return no selection. Missing/ambiguous polygon is logged without generic focus fallback. Pending local compile and corpus acceptance; original-file hierarchy regression remains open.


## SECTOR-FILE-HIERARCHY-02 (2026-12-24)
- Follow-up `4734683`: Sector Data continues to enumerate NODE/LRENTDAT from original file bytes via WorldFile.Open; now it also builds the displayed hierarchy from `WorldFile.BodyOf(i).HasEntityParent/ParentGuid`, not scene items. Parent GUIDs must be unique; duplicate/missing/self references remain roots rather than guessed. Child rows retain their original file entity ordinal in row keys, so focus/NavZone resolution and recursive expansion address the correct file record. Session-inserted scene items are still merged as extras only. Build and corpus acceptance pending; check NODE and LRENTDAT, nested parents, duplicate GUID behavior and assigned session inserts.

- Follow-ups `b8e5cd8`, `3ebee24`, `29d962b`: nested row keys now carry original file entity ordinals and all child expansion/focus/NavZone lookups resolve through the logical tree rather than indexing the root array. Parentage is keyed by the original WorldFile GUID (not LrentdatExtractor's external GUID alias). Malformed parent cycles are broken deterministically at the lowest source ordinal so their entities remain visible. NavZone polygon lookup tries the original source GUID. Build and real-game corpus acceptance remain pending.

- Follow-up `2fb8845`: Sector Data no longer assumes LrentdatExtractor refs are aligned to WorldFile entity ordinals merely because the counts match. Extractor GUID/matrix data is accepted only when its GUID matches the original WorldFile entity GUID; original WorldFile GUID remains the hierarchy key. This avoids silent cross-entity GUID/transform assignment. Build and in-game corpus checks remain pending.

- Follow-up `16d1dcd`: file-backed Sector Data now reports a per-NODE/LRENTDAT parse summary in the editor log: parsed entity count, root count, nested count, total Property Set count and recognized gCNavZone_PS count. This is diagnostic only and does not infer completeness from scene contents. It enables targeted corpus comparison for SHyb/CStat/NPC layers. Local build and corpus acceptance pending.

- Follow-up `dfc517c`: LrentdatExtractor metadata is now joined to WorldFile entities by a unique GUID dictionary, not by same ordinal plus a same-GUID check. Duplicate extractor GUIDs are excluded from the join; unmatched records retain WorldFile's original matrix/GUID. This prevents wrong metadata pairing when extractor and WorldFile ordering differ. Build and corpus acceptance pending.

- Follow-up `72ef77d`: fixed a compile-time defect in DescribePayloadRead introduced by the prior diagnostics change (a nested counter was referenced before declaration and duplicated the later computed value). Root/nested counts are now computed once from the flattened traversal and root list. No build run; pending compile and full NODE/LRENTDAT corpus validation.

- Follow-up `f3c7382`, `db72a33`, `201c051`: Sector Data Entity rows now carry the actual ordered Property Set class names parsed from the original WorldFile entity. Hover tooltip displays these names; Property Sets remain details of the owning Entity, not fabricated child Entity rows. Rows without detail retain their source key tooltip. Local build and corpus verification pending.

- Follow-up `1ed9508`: Sector Data tooltip now includes the parsed Entity GUID and each original Property Set's ordered field list (field name, serialized type name, decoded text when available, otherwise raw-byte length). Data comes from `WorldFile.BodyOf(i)` / `EntityBody.ClassBody.Fields`; no synthetic Property Set entities are created. This is inspection-only; editing/serialization of individual fields is not implemented. Build and corpus acceptance pending.

- Follow-up `ba28eee`: Sector Data Property Set field details now include parsed FieldValueKind, source-relative DataOffset, DataSize, decoded Text, and a bounded first-24-byte RAW hex preview for payloads longer than 24 bytes. This is inspection-only and preserves the original RawData; no field semantics are inferred beyond WorldFile's existing conservative decoder. Build and corpus acceptance pending.

- Follow-up `7ff0e23`: Sector Data's per-entity detail now includes source filename/ordinal, original Parent name+GUID (or root-in-file), DisablePatch, EntityCreatorStamp and OuterCreatorStamp presence/hex, alongside Property Set fields. LrentdatExtractor exceptions are no longer silently discarded: the diagnostic is attached to each entity detail. A duplicate diagnostic field introduced in the same pass was removed in `6ae0d3d`. Build and corpus acceptance pending.

- Follow-up `43ad214`: Sector Data now exposes already-measured scalar `eCEntityProxy` / `eCTemplateEntityProxy` payload interpretation from `WorldFile.Field.ProxyReference`: kind, validity/null status, GUID and opaque 4-byte tail. Measured proxy arrays show kind, count and up to 12 target GUIDs. This is intentionally a raw GUID inspection only; it does not claim project-wide resolution. `EntityProxyCatalog` / `EntityProxyResolver` remain the separate type-correct resolver; missing and ambiguous targets must remain explicit. Build and corpus acceptance pending.

- Follow-up `4d23d8a` / `3b341cc`: Grok's 2026-12-24 Property Set census proved retail `long` fields are 4-byte signed values (260,884 occurrences; e.g. CPT Goblin `gCNPC_PS.Level` at offset 2379, size 4). `WorldFile.BodyOf` now decodes size-4 `long` as signed Int32 while retaining size-8 support. Formats.Tests asserts `Level` => SignedInteger 0 / text `0`. Not yet built/run in this environment.

- Follow-up `0bc7456`: Entity Admin now passes the project-wide `EntityProxyResolver` into each item of a measured proxy array when formatting its value. Previously the array was indexed, but each element was formatted with a null resolver, so only GUID/status appeared and the unique target name/path were omitted. Scalar proxy display was already resolved correctly. No parser or on-disk data changed; build/UI verification pending.

- Follow-up `d25a8e7`: Entity Admin now decodes only measured Property Set payload layouts: scalar `bCPropertyID` size 20 as 16-byte GUID + preserved/displayed 4-byte tail; `bTValArray<class bCPropertyID>` count/20-byte elements; `bTValArray<class bCVector>` count/12-byte XYZ float elements; existing `bTObjArray<class bCString>` remains. Strict offset, count, stride and payload-length checks fall back to the original field text on mismatch. Values are display-only; raw source bytes remain untouched. Symbolic bCPropertyID semantics and the 4-byte tail remain unknown. Build/UI corpus verification pending.

- Follow-up `1179bb2` / `6fe6c52`: moved measured scalar `bCPropertyID` decoding into the shared `WorldFile.Field` model (`ValueKind.PropertyId`, 16-byte GUID hex, exact 4-byte opaque tail). Entity Admin now consumes this shared representation rather than re-decoding scalar IDs independently. Regression assertions added to the existing Formats.Tests control for CPT Goblin `gCNavigation_PS.WorkingPoint` (`e050076`). This does not resolve PropertyID to an Entity: the GUID's relationship to Entity identity remains unproven and the tail remains opaque. Build/test execution pending.

- Follow-up `6c3c082` / `6f75cd7`: moved measured `bTValArray<class bCPropertyID>` and `bTValArray<class bCVector>` decoding into shared `WorldFile.Field`. Added explicit `PropertyIdArray` / `VectorArray` kinds and typed item collections; validation requires marker `01`, nonnegative bounded count, and exact `5 + count*stride` payload length (20 / 12). Entity Admin now consumes shared `Field.Text` for these kinds instead of reparsing offsets/strides; its separate `bTObjArray<class bCString>` decoder remains. `a355d9e` adds a corpus regression asserting Goblin `WorkingPoints` resolves to one PropertyID GUID equal to `WorkingPoint`. RawData remains untouched. Build/test execution pending.

- Follow-up `83b7248` / `71e78d7`: tightened enum decoding to require the measured six-byte retail payload prefix `01 00` before interpreting the trailing I32. A six-byte payload with another prefix now remains RAW rather than being misreported as an enum value. Added a corpus regression for CPT Goblin `gCNPC_PS.Species` (observed integer 6); no symbolic enum name is inferred. Build/test execution pending.

- Follow-up `e040c4f` / `1339ef8`: added a separate `PropertyIdCandidateIndex` for cautious cross-catalog GUID comparison. It returns `UniqueCandidate`, `Missing`, `Ambiguous`, or `Invalid`; it never calls a match a resolved reference. This reflects the corpus evidence that some `bCPropertyID` GUIDs match entity GUIDs and others do not. Added synthetic regression coverage. Not yet wired into UI or treated as a World Graph edge; build/test pending.

- Follow-up `49d7c4b` / `f7640fb`: added `TemplateCreatorStampResolver` for measured 20-byte `.lrentdat` creator stamps against non-helper TPLE header GUIDs. Only first 16 bytes are identity-matched; 4-byte tail remains opaque. States: Unique/Missing/Ambiguous/Invalid. Added full loose-template-corpus regression preserving the CPT Goblin's two-template ambiguity. Resolver is not yet connected to Entity Admin or any world-load writer/simulator. Build/test execution pending.
- DEC-12-CREATOR-STAMP-UI (ChatGPT): `TemplateCreatorStampResolver` is now integrated into the existing project `EntityProxyCatalog`; it indexes every non-helper TPLE header using its serialized 20-byte GUID, matching only the first 16 stamp bytes. Entity Admin displays the entity creator stamp resolution (Unique/Missing/Ambiguous/Invalid), unique TPLE name/path, ambiguous candidate count, and the separate outer stamp as RAW. The four-byte tail remains opaque. `TemplateCreatorStampResolver` is not a world-load simulator and does not apply template patches. Corpus tests cover the known ambiguous CPT Goblin stamp and one unique stamp. Build/UI acceptance pending.


## Unwrapped NODE reader coordination (2026-12-24)
- ChatGPT owns DEC-13-NODE-1E-READER: a separate read-only bounded `UnwrappedNodeFile` for the runtime-shaped unwrapped `0x1E` family. Keep `WorldFile` `GENOMFLE` / `0x53` parsing and writing unchanged until parity and acceptance.
- First reader pass is committed (`f10c595`, `5b2a298`, `4e104bd`) with corpus assertions (`483b6ce`); local build/harness execution is pending. Do not wire it into `NodeFile.Read`, Entity Admin, scene import or saving until local tests pass and property values / transforms are checked against the corpus.
- Do not apply this reader to unwrapped NODE `0x38` / `0x48`: their retail runtime path remains unproven and differs from `ReadFile` / `ReadNodesV56`. Preserve those as a separate unresolved family.


## Grok follow-up — DEC-13-NODE-1E-CORPUS-VALIDATION (2026-12-24)
- Independently validate ChatGPT's `UnwrappedNodeFile.Read` against all six local `0x1E` samples, especially exact matrix-to-classCount offsets, the optional `inner >= 0x38` I32, class-body terminator/tail, entity record boundaries, and link boundaries.
- Compare reader counts and ordered names/property sets/properties/links with the existing independent walk in `docs/re/node/NODE_UNWRAPPED_GAP.md` §8. Report exact per-file hashes, offsets, counts, first mismatch and whether the implementation matches all six samples. Do not edit `UnwrappedNodeFile.cs` or the test harness; return evidence/recommendations only. This is a validation task, not a new reverse from scratch.


## Grok follow-up — DEC-13-NODE-1E-READER-FAILURE (2026-12-24)
- Local full harness now reports `UnwrappedNodeFile.Read` fails on Faring Dummy Water: `truncated property-set name; need 17253, have 2114 at 0x3AA`. Existing TPLE/LRENTDAT/retail DLL control tests passed; the corpus walk after skipping the two failing reader calls completed. See latest `docs/re/node/NODE_UNWRAPPED_GAP.md` / commit `e9f98dd5df10`.
- Reproduce against exact local file bytes and SHA-256. Diagnose from offsets, not guesswork: report parser offset vs independent walk for each entity field (especially trailer, inner-version extra, classCount, class header, class body size). Confirm which `0x1E` sample first diverges and why the measured independent walker reached EOF.
- Own the fix in `UnwrappedNodeFile.cs` and matching tests only after the byte-level cause is demonstrated. Preserve `WorldFile` `0x53` behavior. Then run the complete local `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug` and report all pass/fail output. Do not mark accepted if only tests after bypassing reader cases pass. Do not wire into scene import/Entity Admin until all six `0x1E` samples pass.


## DEC-14-SECTORDATA-UNWRAPPED-1E (2026-12-24)
- ChatGPT owns the first read-only UI integration for the now corpus-validated `UnwrappedNodeFile.Read` (`999c2b6`). `MainWindow.SectorData.ReadPayloadRows` now dispatches `.node` files with leading U16 `0x1E` to that dedicated reader and builds Sector Data entity rows from parsed names, GUIDs, world matrices, ordered Property Sets, RAW property payload previews, and measured parent/child links (`c8c1049`).
- This is inspection-only. Do not route these files through `WorldFile.Open`, `SectorSaveService`, `NodeFile` matrix writer paths, scene import, or any `0x53` writer. Do not claim mesh rendering or editable property semantics. Next: compile WPF, test selection/focus/children in UI on Faring Dummy Water and Landscape_03, then only consider read-only NodeFile mesh reference extraction after class string payload decoding is separately proven.

- Follow-up `20498f3`: when expanding a child Entity row in Sector Data, pass its `PropertySetDetails` into the child `EyeRow` too. This keeps RAW field inspection available at every hierarchy depth, not only top-level entities. WPF compile/UI validation still pending.

- Follow-up `d84f6d5`: Sector Data's NavZone double-click no longer swallows the normal Entity focus when polygon lookup is missing/ambiguous or still scanning. It continues the asynchronous polygon scan, returns control to the caller, and lets `FocusPayloadEntity` focus the source Entity matrix as an immediate fallback. This does not create or decode NavZone polygons. WPF compile/UI validation pending.

## Grok follow-up — DEC-14-SECTORDATA-UNWRAPPED-1E verification (2026-12-24)
- Independent check after `c8c1049`, `20498f3`, and `d84f6d5`. `MainWindow.SectorData.cs` was not edited.
- WPF Debug build: 0 errors, 90 existing warnings. Formats.Tests harness exit 0.
- Dummy Water: `UnwrappedNodeFile.Read` 3 / 3 / 17 / 2, leftover 0. Landscape_03: 182 / 432 / 2030 / 181, leftover 0. `WorldFile.Open` still rejects both with `need GENOMFLE`.
- Nested child `PropertySetDetails` is present at `MainWindow.SectorData.cs:3054-3057` after `20498f3`. No remaining confirmed code defect. Interactive UI acceptance remains open. Report: `docs/re/node/NODE_1E_SECTORDATA_VERIFY.md`.

## Grok assignment — NODE 0x38 / 0x48 format passport (2026-12-24)
- Independent remeasure of the seven unwrapped `0x38` / `0x48` files listed in `docs/re/node/NODE_UNWRAPPED_GAP.md`. All seven files walked to EOF leftover 0. Nested collision schema measured. Passport status B. No reader, no editor integration, existing readers unchanged.
- Evidence: `docs/re/node/NODE_3848_PASSPORT.md`, `docs/re/node/NODE_3848_CORPUS.md`, `docs/re/node/NODE_3848_UNKNOWN.md`.
- Do not fit `0x38` / `0x48` to `UnwrappedNodeFile` `0x1E` or `WorldFile` `0x53`. Do not wire Sector Data to these versions until a bounded reader reproduces the corpus counts.
- ChatGPT: keep Sector Data `0x1E` UI acceptance open. Do not start `0x38` / `0x48` integration until this passport is reviewed.



## DEC-16-NAVEXTRACT-UNWRAPPED-1E (2026-12-24)
- ChatGPT owns `GenomeWorldEditor.Vortice.Formats/World/NavExtract.cs` and `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs` for adding NavZone/NavPath/freepoint extraction from bounded unwrapped NODE `0x1E`.
- `NavExtract.ReadFiles` now dispatches `0x1E` to `UnwrappedNodeFile.Read`, looks for `gCNavZone_PS` / `gCNavPath_PS` and the measured `Point : bTValArray<class bCVector>` payload, validates exact `1 + I32 count + 12*N` byte layout, and applies the entity WorldMatrix using the existing coordinate conversion (`404ebd0`, `7f8e956`). Legacy `0x53` path is unchanged.
- Synthetic NavZone regression plus real six-file corpus invariant checks added (`4975acd`, corrected existing test expectations in `ebeccbc`, `a9c7f12`). No local build/test has been run by ChatGPT; do not claim actual corpus NavZone count until Grok runs it.
- Grok: validation only, do not edit these two files. Run full `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`, report compile/test output, counts of 0x1E NavZones/NavPaths/freepoints per file, exact property type/raw sizes for extracted Point fields, and compare a known 0x53 NavZone with a known 0x1E result if present. If no real 0x1E NavZones occur in the six samples, report that explicitly; synthetic test proves dispatch only, not retail presence.


## Grok follow-up — DEC-16-NAVEXTRACT-UNWRAPPED-1E validation (2026-12-24)
- Validate ChatGPT's new `NavExtract` path in `GenomeWorldEditor.Vortice.Formats/World/NavExtract.cs` and test changes in `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs`. Do not edit either file.
- Build WPF Debug and run the complete Formats.Tests harness at current HEAD. Report exit codes, warnings/errors and exact failing assertion/stack if any.
- Run NavExtract over the six `0x1E` files and report per-file counts of `gCNavZone_PS`, `gCNavPath_PS`, `gCAIHelper_FreePoint_PS`, decoded Point vector arrays and produced polygons/paths/freepoints. Compare against direct class census from `UnwrappedNodeFile.Read`; no guessing.
- Existing Grok report `NODE_1E_SECTORDATA_VERIFY.md` establishes Dummy Water and Landscape_03 have no `gCNavZone_PS`. Explicitly state whether any of the other four files contain NavZone. Do not claim this fixes the user's empty NavZones unless real project files with NavZone are found and verified.
- Check the synthetic NavZone fixture and unchanged `0x53` NavExtract controls. Return evidence only; ChatGPT owns any fixes to the two files above.


## DEC-17-NODE-3848-BOUNDED-READER (2026-12-24)
- ChatGPT owns `GenomeWorldEditor.Vortice.Formats/World/UnwrappedNode3848File.cs` and its fixtures/corpus assertions in `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs`.
- A separate read-only bounded first-pass reader now accepts only unwrapped `0x38` / `0x48`; it does not extend `UnwrappedNodeFile` (`0x1E`) or `WorldFile` (`0x53`). It retains raw entity records, 0x48 visual bytes, GUID tails, flags, matrices, bounds/trailer, property payloads, body prefixes/tails, and links. Nested collision tails remain opaque. No Sector Data, scene import, renderer, or writer integration.
- Reader implementation commits: `5ecc077`, `327e039`, `7f7b683`. Synthetic fixtures and seven-file corpus count assertions: `6e2cf86`, `9938692`.
- Grok: validation only; do not edit the reader or test harness. At current HEAD, run WPF Debug build and complete Formats.Tests. Report exact failures/stack traces. For all seven passport files compare version/entity/class/declared-property/link counts, exact EOF, and per-entity raw preservation. Also verify string-table entry counts/index mapping, especially Landscape_02's reserved index 0 and nested collision second-name index 1. Confirm the two no-table Spat files parse as length-prefixed names. Report body/property-name encoding results. If any mismatch occurs, independently measure source offsets and report evidence; ChatGPT owns fixes.
- Do not integrate `0x38` / `0x48` into Sector Data or world loading yet. Passport says retail routes these versions to `ReadNodesV56`, but the measured unwrapped framing does not match the known `bCPOStream::ReadFile` envelope. Keep runtime parity and writer explicitly unproven.


## DEC-18-ENTITY-FACTORY-RUNTIME-EVIDENCE (queued after DEC-16/17 validation)
- Goal: unblock creation of a genuinely new dynamic Entity from an original TPLE in an empty native test world. Keep static insertion and dynamic creation as separate required scenarios.
- Current implementation finding: `SectorSaveService.SeedEmpty` / `InsertMissing` and `WorldFile.CloneLike` / `AdoptRoot` / `AdoptForeign` duplicate an existing serialized entity record (and optionally remap strings). They are donor-clone mechanisms, not a general TPLE-to-Entity factory. `TemplateFileReader` preserves exact TPLE PropertySetBlob data but no native entity writer/factory consumes it yet.
- Grok owns local reverse-engineering evidence after finishing the current parser validation. Inspect retail `Engine.dll` / `Game.dll` creation paths around the already identified `OnCreateFromTemplate` / `PatchEntity` / `PatchWithTemplate` / dynamic layer creation, and compare with g3dit or other independent implementations. Determine exact source/target records, GUID generation, creator stamps, flags, matrices, parent links, dynamic-vs-static differences, required LRENTDAT/NODE wrappers and save order. Record offsets, function callers, byte-level examples, and unknowns in `docs/re/entity_factory/README.md` (create folder/file if absent).
- Do not write a production factory or modify the existing save path from hypotheses. First deliver a measured factory passport and a minimal fixture plan. Do not equate runtime template patching with serialization of a new entity.
- ChatGPT owns design/implementation after evidence: a separate `EntityFactory` / writer path with bounded tests, exact TPLE source blob preservation, new unique identity generation only where proven, and save/reopen regression. Do not break the existing static donor-clone workflow. The final acceptance world must separately contain a user-created static object and a user-created dynamic Entity.

## Grok result — DEC-16-NAVEXTRACT-UNWRAPPED-1E (2026-12-24)
- Independent validation on HEAD `8d9e349`. `NavExtract.cs` and Formats.Tests `Program.cs` were not edited.
- WPF Debug build: 0 errors, 90 existing warnings. Formats.Tests aborted on `UnwrappedNode3848File.Read` for Nordmar `0x38`: `string table entry exceeds boundary (length 21) at 0x33` (`Program.cs:680`). Proxy, PropertyID, synthetic `0x1E` NavZone and six-file `0x1E` corpus checks ran before that abort.
- All six retail `0x1E` files: reader and NavExtract both report `gCNavZone_PS` = 0, `gCNavPath_PS` = 0, `gCAIHelper_FreePoint_PS` = 0, Point fields = 0. Landscape_04, FireClan, WolfClan and REPLACE Varant also have no NavZone.
- Synthetic 0x1E fixture: 1 zone, 3-point polygon, Point type `bTValArray<class bCVector>`, RAW size 41.
- Ardea `0x53` control unchanged: 17 zones, 18 paths, first polygon 64, Point offset 424 size 773. This pass does not fix empty NavZones. Report: `docs/re/node/NODE_1E_NAVEXTRACT_VERIFY.md`.

## Grok result — DEC-17-NODE-3848-BOUNDED-READER (2026-12-24)
- Independent validation on HEAD `8d9e349`. `UnwrappedNode3848File.cs` and Formats.Tests `Program.cs` were not edited.
- WPF Debug build: 0 errors, 90 existing warnings. Formats.Tests aborted at `Program.cs:680` on Nordmar `0x38`: `string table entry exceeds boundary (length 21) at 0x33`.
- Reader accepts the two no-table Spat files to EOF. The five table files fail before entity records.
- Independent measurement: `Offset5 - 1` equals string-table entry count, not byte size. Nordmar Offset5 49, walked 48 entries / 1134 bytes, remaining at 1149, entity 0 at 1159.
- Landscape_02 stored `table[0] = G3_Myrtana_Landscape_02_0`; nested collision second-name index 1 resolves to that entry. Report: `docs/re/node/NODE_3848_READER_VERIFY.md`. ChatGPT owns the reader fix.


## DEC-19-STATIC-ENTITY-FACTORY-EVIDENCE (2026-12-24)
- Goal: create a genuinely new static world object from a resource without cloning an existing serialized entity. This is a separate required capability from DEC-18 dynamic TPLE instantiation.
- Existing Data Browser/static insertion and `SectorSaveService` donor-clone paths must be preserved. `SeedEmpty`, `InsertMissing`, `WorldFile.CloneLike`, `AdoptRoot` and `AdoptForeign` are not proof of a no-donor factory.
- Grok owns local runtime evidence after DEC-17 reader validation. Inspect retail `Engine.dll` / `Game.dll`, `gCGeometryLayer`, static creation callers, sector import/activation and save/load. Measure module/RVA/callers, source resource identity, native record fields, GUID, transforms/bounds/cull spheres, sector/layer ownership, hierarchy, resource references and exact persistence files/save order. Compare ordinary static mesh and collision-bearing static object if available. Use copied worlds only; do not commit game binaries or private project data.
- Passport and experiment matrix: `docs/re/static_entity_factory/README.md`. Dynamic TPLE creation remains exclusively in `docs/re/entity_factory/README.md` (DEC-18).
- After DEC-17 validation, Grok should complete both DEC-18 and DEC-19 evidence passes as one coordinated investigation, keeping the two passports separate and recording shared runtime facts once with cross-links. Do not edit ChatGPT-owned common serializers/contracts or claim either factory based on donor cloning.
- ChatGPT owns separate static/dynamic factory design and implementation after both evidence passports are reviewed. Keep static and dynamic contracts separate unless common behavior is proven. Preserve current static insertion. Acceptance requires no-donor creation, correct sector/layer registration, save/reopen, and original-game load; collision-bearing static object must be tested separately where supported.

## Grok result — DEC-17 re-validation (2026-12-24)
- Independent re-validation on HEAD `ed1c393` after ChatGPT Offset5 fix `f6277ac` / `de43c2c`. `UnwrappedNode3848File.cs` and Formats.Tests `Program.cs` were not edited.
- WPF Debug rebuild: 0 errors, 90 existing warnings. Formats.Tests exit 0, including `Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed`.
- Direct `UnwrappedNode3848File.Read` on all seven retail files: OK. Counts match the passport. ConsumedBytes equals file size. Raw records preserved. Two no-table Spat files parse as length-prefixed names.
- Independent walk leftover 0. Landscape_02 stored `table[0] = G3_Myrtana_Landscape_02_0`; nested collision second-name is `G3_Myrtana_Landscape_02_0`. Nested tails remain opaque in the reader.
- Do not mark DEC-17 accepted for Sector Data/world loading. Runtime `ReadNodesV56` parity and writer remain unproven. Report: `docs/re/node/NODE_3848_READER_VERIFY.md` §8.

## Grok result — DEC-18 / DEC-19 factory evidence (2026-12-24)
- Measured dynamic factory passport: `docs/re/entity_factory/README.md`. Retail GUID is `CreateRandom` / `CoCreateGuid`. Dynamic instantiate path is `CreateDynamicEntity` + `CreateFromTemplate` + `PatchEntity(entity, 1, 0)`. Goblin stamp remains Ambiguous. Production factory and save path were not written.
- Measured static factory passport: `docs/re/static_entity_factory/README.md`. `CreateSpatialEntity` measured E8 caller is save-time Root creation. CStat/SHyb crystals have no creator stamp and differ from Crystal TPLE. No-donor static factory is not proven. Existing donor-clone insertion was not changed.
- Shared runtime facts are recorded once in the DEC-18 passport and cross-linked from DEC-19. ChatGPT owns factory design after evidence review.


## DEC-20 / DEC-21 / DEC-22 — next Grok assignments (2026-12-24; supersedes queued DEC-18/19 evidence assignment)
The DEC-18 and DEC-19 retail passports are delivered. Do not repeat their already-measured runtime analysis. ChatGPT has published the design boundary in `docs/architecture/ENTITY_FACTORY_CONTRACTS.md`.

### DEC-20 — Dynamic writer and editor parity
- Investigate the **unmeasured gap after runtime instantiate**: exact editor PE32+ `Engine.dll` / `Game.dll` create/save path and the writer contract for a newly instantiated Dynamic Entity.
- Use a copied project/world only. Prefer a uniquely resolved TPLE stamp; do not use ambiguous Goblin stamp as the sole test.
- Establish exact record prefix/wrappers, creator stamp source, GUID, root/parent, dynamic layer registration, `.secdat` / `.lrent` / `.lrentdat` modifications, save ordering, dependency records, and any editor-vs-retail differences.
- If a controlled editor/runtime placement can be made, capture before/after hashes and byte ranges, close/reopen, then load in original Gothic 3. If not possible, document the blocker and measured code path; do not invent a successful experiment.
- Do not edit production GWE code, serializer contracts or existing save paths. Update `docs/re/entity_factory/README.md` with a dated addendum, exact evidence, confidence and open questions.

### DEC-21 — Static editor placement / no-donor creation
- Continue from measured retail DEC-19. Investigate editor PE32+ binaries and actual editor placement path for a static mesh/resource; retail `CreateSpatialEntity` save-time Root call is not a placement factory.
- Determine whether editor placement constructs a new `eCSpatialEntity` from resource metadata, transforms a template, or uses another object creation service. Measure callers, module/RVA, arguments, property-set construction, GUID, static visual/collision data, bounds, geometry-layer/sector registration and dependencies.
- Try a copied project with a static mesh that has no instance in the target sector. A donor-clone result does not count. Compare ordinary mesh and collision-bearing object if possible.
- Capture changed files, close/reopen and original-game load where possible. If no-donor placement cannot be reproduced, state precisely why and leave Factory blocked.
- Do not edit production GWE code or claim no-donor creation from existing corpus samples. Update `docs/re/static_entity_factory/README.md` with a dated addendum.

### DEC-22 — NODE 0x38/0x48 runtime framing and writer parity
- Continue after the seven-file bounded reader pass. Determine retail `ReadNodesV56` / `bCPOStream::ReadFile` framing and reconcile it with the unwrapped samples and current reader API.
- Investigate nested collision tails and the native writer contract. Use exact retail file controls and bounded experiments; do not guess offsets.
- Do not integrate `UnwrappedNode3848File` into production Sector Data/world loading or modify the `0x53` writer until parity and round-trip are demonstrated.
- Update `docs/re/node/NODE_3848_READER_VERIFY.md` and relevant passport with a dated evidence addendum.

### Ownership and coordination
- Grok owns local-binary/runtime investigation and reports only evidence; do not modify ChatGPT-owned production code.
- ChatGPT owns factory contracts, code audit and GWE implementation after the relevant gate. Existing static donor-clone insertion must remain intact.
- Grok may work DEC-20, DEC-21 and DEC-22 independently. Keep commits small, in the single `gwe_projectStruct` branch, and do not rewrite previous evidence; append dated results.
- These assignments supersede earlier AGENTS lines that say Grok is still waiting to begin DEC-18/DEC-19 runtime evidence.


### Additional validation request — WorldFile 0x53 serializer baseline
- Run the updated Formats.Tests harness on the local game corpus and report the four new byte-identical `WorldFile.Bytes()` assertions: SHyb static NODE, CStat static NODE, CPT dynamic LRENTDAT and Paladin dynamic LRENTDAT.
- If any assertion fails, capture the first differing offset and classify whether it is entity framing, links, string-table offset/content or trailing data. Do not silently relax the assertion or modify the writer; report evidence to ChatGPT.
- This is a read/write baseline for the existing 0x53 path only. It does not validate new no-donor entity creation or NODE 0x38/0x48.


## Grok result — WorldFile 0x53 serializer baseline (2026-12-24)
- HEAD `1fc3cf2`. Formats.Tests and WorldFile writer were not edited.
- `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`: exit 0. Output included proxy, PropertyID, synthetic format-gap, unwrapped 0x38/0x48 corpus, local corpus format-gap, runtime Game/SharedBase/Engine control tests.
- Independent `WorldFile.Open` + `Bytes()` dump, firstDiff -1 on all four:
  - SHyb size 22097 SHA `E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C`, ents 16, links 15.
  - CStat `x-105000y0z-105000` size 336604 SHA `177C5D541C5DF7A11F90D1A0288EBEBF0FA60E27C9B098A5D7EE6B41DE2829B9`, ents 88, links 87.
  - CPT size 15476 SHA `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557`, ents 2, links 1.
  - Paladin size 741029 SHA `D4ED28FCAF026262C84E59E84EC36638D598679339B7B75C20C87B72F9298A6B`, ents 212, links 211.
- This is a 0x53 no-edit baseline only. It does not validate no-donor creation or NODE 0x38/0x48.

## Grok result — DEC-20 dynamic writer and editor parity (2026-12-24)
- Editor PE32+ create/save/write path measured. Genome Template Admin instantiate path is `CreateDynamicEntity` + `CreateFromTemplate` on the active dynamic layer, then `DoInsertEntity`.
- Unique stamp control: Paladin_02 stamp16 `8DC4D83E7F43C6488D13B2A08B1A2CC4` resolves to one TPLE. Goblin was not used as the sole test.
- Copied-project Genome GUI instantiate/save/reopen was not performed. Blocker recorded. Production factory was not written. Addendum: `docs/re/entity_factory/README.md` §15.

## Grok result — DEC-21 static editor placement / no-donor creation (2026-12-24)
- Editor `CreateSpatialEntity` measured thunk caller count 1: save-time Root creation in `DoSaveData@gCGeometryLayer`.
- Genome.exe has no `CreateSpatialEntity` import. Measured IL mesh paths create a dynamic mesh entity or clone-retarget an existing node.
- Copied `testLevel01.node` has no `G3_Object_Crystal_01` instance. GUI no-donor placement was not reproduced. Factory remains blocked. Addendum: `docs/re/static_entity_factory/README.md` §15.

## Grok result — DEC-22 NODE 0x38/0x48 runtime framing and writer parity (2026-12-24)
- Retail and editor `ReadNodes` dispatch `0x38`/`0x48` to `ReadNodesV56`, which uses `ReadFile` U16 `== 1` + I32 size. Unwrapped samples do not match that frame.
- Native collision writer emits PS `0x3F` and shape `0x4A`. Unwrapped nested layout differs. Writer parity unproven.
- Reader was not integrated. `0x53` writer was not modified. Addendum: `docs/re/node/NODE_3848_READER_VERIFY.md` §9.


## Next Grok assignments — DEC-23 / DEC-24 / DEC-25 (2026-12-24)

DEC-20/21/22 evidence passports are delivered. Do not repeat their static analysis. The next phase is to close the remaining experiment and call-path gaps. Grok remains evidence owner only; do not edit production GWE code or writers.

### DEC-23 — Dynamic TPLE instantiate → save → reopen experiment
- Use only a disposable copy of `D:\Data\testLevel` (never the source project or installed game data).
- In Genome editor, use the measured Template Admin path to instantiate `Rebells_Paladin_02.tple` (unique non-helper stamp already established) into the active dynamic layer. Place it at a clearly recorded transform and save the copied project.
- Capture pre/post SHA-256 and sizes for every changed `.secdat`, `.lrent`, `.lrentdat`, and any related file. Record the new entity GUID, creator stamp, parent/root, layer/sector and exact entity byte span.
- Close Genome fully, reopen the copied project, and verify the entity and transform persist. If possible, load the saved copy in original Gothic 3 and record result.
- If GUI interaction cannot be automated, provide a precise manual click-by-click procedure for the user and a checklist of files/hashes to collect. Do not report this experiment as passed until actual before/after artifacts exist.
- Append findings to `docs/re/entity_factory/README.md` §16. No production factory implementation.

### DEC-24 — Static mesh placement command discovery and controlled test
- Continue from DEC-21: do not repeat the measured fact that `CreateSpatialEntity` is save-time Root creation.
- Trace Genome.exe UI command/event wiring for Data Browser mesh drag/drop, viewport placement, scene compiler, and geometry-layer insertion. Follow managed IL calls into native exports/vtables; search for any path that constructs `eCSpatialEntity` or `eCVisualMeshStatic_PS` from a resource without cloning an existing node.
- Use `G3_Object_Crystal_01.xcmsh` in a disposable copy of `testLevel01` because its absence from that sector was already established. Distinguish true no-donor creation from clone-retarget or copied NODE record.
- If a genuine static placement path exists, perform one controlled placement, capture all changed files/hashes and entity bytes, close/reopen, then test original-game load and collision separately. If no path is found, document the complete UI command chain and exact point where it falls back to clone/dynamic creation.
- Append findings to `docs/re/static_entity_factory/README.md` §16. No production GWE code changes.

### DEC-25 — NODE 0x38/0x48 outer-open framing resolution
- Resolve the apparent mismatch from DEC-22 without assuming that `ReadFile` receives the raw file start. Trace the full call chain from file open / decompression / header stripping into `ReadNodes` and identify every stream seek, wrapper removal, substream construction and version read.
- Reconcile at least three controls: Faring VFX Spat 0x38, Nordmar ADD 0x38, Landscape_02 0x48. Show exact byte offsets at each stage and explain why the raw unwrapped header reaches `ReadNodesV56` as observed.
- Determine whether the seven-file `UnwrappedNode3848File` reader models an editor-specific preprocessed payload, an alternate file variant, or a genuinely separate container. Do not choose among these without trace evidence.
- Investigate native writer only after the actual stream boundary is resolved. No 0x38/0x48 writer implementation and no production Sector Data integration.
- Append findings to `docs/re/node/NODE_3848_READER_VERIFY.md` §10.

### Coordination
- Grok may work DEC-23/24/25 in parallel, but keep one small commit per evidence passport and preserve prior addenda.
- If any task requires user interaction, ask for a single bounded manual test with exact steps and expected artifacts; do not silently mark it blocked if a reproducible manual procedure can be supplied.
- ChatGPT owns GWE implementation and integration. Existing static donor-clone insertion remains untouched.

## Grok result — DEC-25 NODE 0x38/0x48 outer-open framing (2026-12-24)
- Open / `ReadNodes` seek unwrapped NODE to 0 and consume U16 version. `ReadNodesV56` then calls `ReadFile` at file offset 2, not at the raw file start.
- On Faring VFX Spat, Nordmar ADD and Landscape_02, U16@2 `== 1` passes. Remaining mismatch: I32@4 = Offset5 * 256 + 1 and payload `00` + lp `Root`.
- `UnwrappedNode3848File` models the on-disk unwrapped file. Successful runtime load, writer parity and Sector Data integration remain unproven. Addendum: `docs/re/node/NODE_3848_READER_VERIFY.md` §10.

## Grok result — DEC-24 static mesh placement command discovery (2026-12-24)
- Genome.exe has no Data Browser form and no `CreateSpatialEntity` IL caller. Measured UI paths fall back to ASE/BSE import, dynamic mesh template creation, clone-retarget, convert-existing-type, vegetation mesh list, collision cook, or hierarchy move.
- `G3_Object_Crystal_01.xcmsh` was not placed. No-donor static factory remains blocked. Addendum: `docs/re/static_entity_factory/README.md` §16.

## Grok result — DEC-23 dynamic TPLE instantiate / save / reopen (2026-12-24)
- Disposable copy `D:\Data\testLevel_DEC23` matches source hashes. Baseline `testLevel01` hashes recorded. Genome GUI instantiate/save/reopen was not driven.
- Manual Paladin_02 procedure and hash checklist: `docs/re/entity_factory/README.md` §16. Experiment not passed. Production factory was not written.

## Grok result — DEC-23 Genome launch diagnosis (2026-12-25)
- Original editor binaries now live at `D:\GenomeOriginal`. Hashes match the previously measured editor set. `D:\Data\Data\Genome.exe` is absent.
- Shortcut `-compiledprojects` crashes with CLR `0xe0434352` / `E_INVALIDARG`. Bare `Genome.exe` opened the editor window in a diagnostic session. DEC-23 GUI instantiate/save/reopen was not performed. Experiment not passed. Addendum: `docs/re/entity_factory/README.md` §16.7.



## Next Grok assignments — DEC-26 / DEC-27 / DEC-28 (2026-12-25)

DEC-23/24/25 evidence passports are delivered. Do not repeat their completed tracing. No acceptance gate is waived by static analysis alone.

### DEC-26 — Dynamic writer prefix and creator-stamp semantics
- Resolve the editor gCEntity::Write U16 0x40 prefix versus current GWE ReadLrentEntity / ReadEntityCommon expecting the dynamic envelope then eCEntity U16 0x53.
- Trace the full call chain and stream layering: determine whether 0x40 is an outer object version consumed by the owning layer/accessor, or bytes that must appear in .lrentdat. Reconcile a known original Paladin_02 record with a controlled editor-produced record if one can be obtained.
- Resolve the final four bytes of the 20-byte creator stamp: determine whether they are a PropertyID type/tail or remain opaque. Do not normalize them.
- Deliver exact offsets and before/after byte excerpts; distinguish measured from inferred. No production writer changes.

### DEC-27 — Static creation outside Genome UI
- Starting from DEC-24, search the retail/editor runtime APIs and available import/export tools for a real no-donor constructor of eCSpatialEntity + eCVisualMeshStatic_PS from a compiled .xcmsh resource.
- Investigate public/native factories, RTTI construction paths, layer ownership and geometry-layer attach. A CreateSpatialEntity save-time Root call, clone/retarget, dynamic mesh template, or existing corpus record does not count.
- If an actual constructor is found, produce one disposable-copy experiment with a new GUID, static property sets, NODE + SECDAT registration, save/reopen and game load. Otherwise provide a bounded negative result and keep Static Factory blocked.
- No production GWE code changes.

### DEC-28 — Runtime outcome for unwrapped NODE 0x38/0x48
- Continue from DEC-25's corrected offset-2 ReadFile call. Identify why the ReadFile payload size (Offset5 * 256 + 1) does not yield a valid V56 entity count.
- Determine whether these files are accepted by any other actual engine path or are malformed/alternate resources. Search all runtime callers of ReadNodesV56, ReadFile, and UnwrappedNode3848File-equivalent readers; if possible capture runtime error/return state for the three controls.
- Do not add a fallback parser to production Sector Data. No writer changes until a native read/write contract is proven.

### Coordination
- One commit per evidence passport. Preserve previous addenda. If local GUI interaction is needed, provide exact manual steps and artifact checklist; never mark an unperformed test passed.
- ChatGPT owns GWE implementation; Grok owns local runtime/binary evidence only.

## Grok result — DEC-26 dynamic writer prefix and creator-stamp semantics (2026-12-25)
- `gCEntity` U16 `0x40` is persisted `.lrentdat` entity data. Retail/editor save writes it through `Write@gCEntity`; load consumes it in `Read@gCEntity`. It is not stripped by the layer accessor.
- Current GWE `ReadLrentEntity` already consumes that `0x40` as the first envelope U16, then `0x53`, creator stamp, then `ReadEntityCommon` `0x53`. Paladin entity 1 offsets 455 / 457 / 459 / 460 / 480.
- Creator-stamp last 4 bytes are the `bCPropertyID` DWORD at `+0x10`. `Read` consumes them then zeros memory; `Write` emits the live DWORD. Measured corpus tails are `00000000`. Semantic name of a nonzero tail remains U. Tails were not normalized.
- Editor-produced Paladin record was not obtained. Production writer was not changed. Addendum: `docs/re/entity_factory/README.md` §17.


## ChatGPT implementation follow-up — dynamic envelope metadata
- DEC-26 confirmed the dynamic record begins with persisted gCEntity U16 0x40 followed by eCDynamicEntity U16 0x53. WorldFile.Entity now retains both values; WorldFile.BodyOf propagates them to EntityBody. The parser does not impose a new hard-coded 0x40 rejection because native Read@gCEntity has a special-case check for version 2 and otherwise continues to eCDynamicEntity.
- Regression tests cover Paladin/CPT envelope versions, BodyOf propagation, a synthetic nonzero 4-byte creator-stamp tail preserved verbatim, and identity versus non-identity TPLE string-index remapping for each Paladin Property Set.
- Commits: 1fccfb8, 90cc9c3, d8f9d33, 78dc4b8, 6e7e0c7, 856cc40, ea13477. Tests have not been executed in this session; do not report them passing.


## Grok follow-up — DEC-29 Formats.Tests execution (2026-12-25)
- Pull the current `gwe_projectStruct` HEAD after commit `c8512b9` and verify the working tree is on that exact branch/head before testing.
- Run the full `GenomeWorldEditor.Vortice.Formats.Tests` suite against the configured Gothic 3 data root, including the new TPLE invalid string-index rejection tests, dynamic envelope metadata tests, nonzero creator-stamp byte-preservation test, and prior static/dynamic byte-identical corpus round trips.
- Report exact command, runtime/SDK version, exit code, test count, and any skipped tests. Do not edit source or fixtures to make failures pass. If the suite requires local-only corpus paths, report which tests ran and which were skipped with reasons.
- Keep DEC-27 (true no-donor static constructor search) and DEC-28 (NODE 0x38/0x48 runtime acceptance) active; one evidence passport per commit. No production code changes.

## Grok result — DEC-27 static creation outside Genome UI (2026-12-25)
- HEAD `4988b6e`. Production GWE code was not edited.
- Retail/editor Importer.dll is the only scanned importer of `CreateSpatialEntity` / `SetResourceFile@eCSpatialEntity`. Game.dll caller remains save-time Root. `CreateSpecificEntity` has no E8 callers.
- Closest native path: `ImportFile` ASE/BSE/SCE → `RunAllGeomEntityPasses` → `iCGothic3Writer::RunGeomEntityPass` → `CreateSpatialEntity` + `SetResourceFile(stem.xcmsh|.xlmsh)`. This is import-compile, not no-donor placement of an existing compiled `.xcmsh`.
- Relocated Genome.exe still has no `CreateSpatialEntity` IL caller. Import Mesh remains `*.ase;*.bse`. Crystal was not placed. Static Factory remains blocked. Addendum: `docs/re/static_entity_factory/README.md` §17.

## Grok result — DEC-29 Formats.Tests execution (2026-12-25)
- HEAD `22b3091` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 0.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 0 errors, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:643` CS8600).
- Console harness printed eight passed suite lines and zero skip lines: proxy, PropertyID, synthetic format-gap, unwrapped NODE 0x38/0x48 corpus, local corpus format-gap, runtime Game.dll, runtime SharedBase.dll, runtime Engine.dll.
- `D:\Data\Data` was present, so the skip at `Program.cs:273` did not fire. Retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present. Live StartUp `.secdat` at `D:\Gothic 3\Data\Projects_compiled\G3_StartUp\...` was present.
- Source contains 303 `Check(` sites and 20 `ExpectInvalid(` sites. The run reached Paladin/CPT envelope `0x40`/`0x53`, BodyOf envelope propagation, nonzero creator-stamp DWORD preservation, Paladin TPLE identity/remap coverage, TPLE mapper rejection of `-1` and `65536` per Property Set, and the four byte-identical `WorldFile.Bytes()` round trips.
- This run does not accept DEC-17 Sector Data integration, DEC-23 GUI instantiate, or Static/Dynamic Factory. DEC-28 remains active.


## ChatGPT implementation follow-up — atomic TPLE class preparation
- Added `WorldFile.TryConvertTemplatePropertySets` and `ConvertedTemplatePropertySet` as an atomic batch conversion of all TPLE Property Set blocks with destination string-table remapping. Failure in any block clears the returned list; it does not emit a partial batch.
- This is preparation only. It does not construct `eCEntity`, create opaque common-body fields, append to `WorldFile`, register NODE/LRENTDAT/SECDAT or write files. Do not describe it as a working Dynamic Factory.
- Commits 0e16c34 and cfd519b. Grok should independently run the complete Formats.Tests suite against the current exact HEAD and report command/runtime/exit code, not modify source or fixtures.

- Test hardening commit `fe8962d` asserts multi-set fixture and nonzero mapper calls before injecting a later mapping failure. Run full suite against current HEAD (after this commit).

## Grok result — DEC-28 runtime outcome for unwrapped NODE 0x38/0x48 (2026-12-25)
- HEAD `fd3781d`. Production GWE code, Sector Data and writers were not edited.
- I32@4 = Offset5 * 256 + 1 because `ReadFile` at offset 2 reads an I32 that overlaps U8 `1` at offset 4 with Offset5 at offset 5. All seven files then present payload I32 count `1375732736` from `00 04 00 52`.
- `ReadFile` version `== 1` passes and returns true without checking remaining bytes. `ReadNodesV56` ignores that bool and always returns 1. No other NODE `0x38` / `0x48` `ReadFile` caller was found.
- The seven files are shipped in `Projects_compiled.pak33` and editor Data, and absent from the current live loose pack. Runtime load of the three controls was not captured. Addendum: `docs/re/node/NODE_3848_READER_VERIFY.md` §11.


## ChatGPT implementation follow-up — validated Dynamic Entity preparation
- Added `PreparedDynamicEntity` / `TryPrepareDynamicEntity`: validated in-memory name, exact 16-byte GUID, finite 16-float world transform, source TPLE identity, and all atomically converted Property Sets. Identity and transform are defensive copies.
- Explicit boundary: this is not serialized `gCEntity`/`eCDynamicEntity`, does not invent common-body bytes, parent links, sector membership, or mutate/write a WorldFile. Do not call it a working factory.
- Commits 34f57e6 and 9a3642e. Assign Grok independent full Formats.Tests execution against current HEAD; no source/fixture changes.

## Grok follow-up — DEC-30 test current Dynamic preparation HEAD
- Pull exact current `gwe_projectStruct` HEAD after `9a3642e`; verify branch/head and report dirty files.
- Run full `GenomeWorldEditor.Vortice.Formats.Tests` with local Gothic 3 data and DLLs. Report exact command, SDK/runtime, exit code, compile errors/warnings, passed suite lines, skips, and confirm the new PreparedDynamicEntity tests executed.
- Do not modify source or fixtures. DEC-28 remains an evidence-only unresolved runtime-load result; do not wire NODE 0x38/0x48 into Sector Data. Static Factory remains blocked per DEC-27.

## Grok result — Formats.Tests after atomic TPLE conversion (2026-12-25)
- HEAD `ad2bec7` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 0.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 0 errors, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:681` CS8600).
- Console harness printed eight passed suite lines and zero skip lines: proxy, PropertyID, synthetic format-gap, unwrapped NODE 0x38/0x48 corpus, local corpus format-gap, runtime Game.dll, runtime SharedBase.dll, runtime Engine.dll.
- `D:\Data\Data` was present, so the skip at `Program.cs:273` did not fire. Retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present. Live StartUp SysDyn `.lrentdat` was present.
- Source contains 312 `Check(` sites and 20 `ExpectInvalid(` sites. The run reached Paladin atomic batch conversion success, order/name/block preservation, multi-set fixture and first-set mapper-call hardening, later invalid mapping rejection with an empty result list, and the prior envelope / stamp-tail / mapper / byte-identical round-trip coverage.
- This run does not accept DEC-17 Sector Data integration, DEC-23 GUI instantiate, or Static/Dynamic Factory. `TryConvertTemplatePropertySets` remains preparation only.

## Grok result — DEC-30 Formats.Tests execution (2026-12-25)
- HEAD `f73d980` on `gwe_projectStruct`, ahead of `origin/gwe_projectStruct` `31941b1` by 1. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 0.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 0 errors, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:713` CS8600).
- Console harness printed eight passed suite lines and zero skip lines: proxy, PropertyID, synthetic format-gap, unwrapped NODE 0x38/0x48 corpus, local corpus format-gap, runtime Game.dll, runtime SharedBase.dll, runtime Engine.dll.
- `D:\Data\Data` was present, so the skip at `Program.cs:273` did not fire. Retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present. Live StartUp SysDyn `.lrentdat` and `.secdat` were present.
- Source contains 319 `Check(` sites and 20 `ExpectInvalid(` sites. The run reached PreparedDynamicEntity success, requested identity, source template identity, all converted Property Sets, requested world matrix, defensive copies after mutating caller GUID/matrix, and NaN matrix rejection with a null partial result at `Program.cs:460-489`.
- This run does not accept DEC-17 Sector Data integration, DEC-23 GUI instantiate, or Static/Dynamic Factory. `TryPrepareDynamicEntity` remains preparation only. DEC-28 remains an evidence-only unresolved runtime-load result. Static Factory remains blocked per DEC-27.


## ChatGPT implementation follow-up — transactional destination string mapping
- Added destination-aware `TryPrepareDynamicEntity(WorldFile destination, ...)`. It requires an `.lrentdat` WorldFile, stages missing TPLE strings without mutating destination, converts every class block against staged indices, then commits the strings only after complete conversion. Full-table failure leaves destination table unchanged.
- This still does not append a raw entity record or serialize any guessed envelope/common-body bytes.
- Commits c2fc904, f99f281, 1e63eaf. Grok DEC-31: pull exact latest `gwe_projectStruct` HEAD; run full Formats.Tests and report command, SDK/runtime, exit code, diagnostics, suite lines/skips; explicitly confirm success and capacity-failure tests. Do not modify source or fixtures.


## ChatGPT implementation follow-up — destination table commit preflight
- Destination-aware Dynamic preparation now preflights every existing `Table`/`StrIdx` relation, available U16 capacity, and staged append index before mutating. It then appends directly and marks `TableChanged`; no per-string `Intern` failure can leave a partial table.
- Tests now require actual missing-string additions on success, reject static NODE destinations unchanged, reject inconsistent destination index maps unchanged, and retain full-capacity no-partial-mutation coverage.
- Commits 12189fb and b4c3c12. Grok DEC-32: run full Formats.Tests at exact current HEAD, report command, SDK/runtime, exit code, diagnostics, suite lines/skips, explicitly confirm all destination preflight tests. Do not edit source/fixtures.


## ChatGPT implementation follow-up — preserve TPLE authored defaults
- `PreparedDynamicEntity` retains a defensive snapshot of template local matrix and behavior/render defaults: Enabled, RenderingEnabled, ProcessingDisabled, DeactivationEnabled, Pickable, CollisionEnabled, RenderAlpha, InsertType, LastRenderPriority.
- These values are kept as source evidence for later mapping; do not claim a 1:1 serialized common-body mapping until proven. No record writer or file mutation added by this change.
- Commits 4729be1 and 5db26a4. Grok DEC-33: pull exact latest HEAD; run full Formats.Tests and report command, SDK/runtime, exit code, diagnostics, suite lines/skips; confirm all template-default snapshot assertions. No source/fixture edits.


## ChatGPT implementation follow-up — template local matrix defensive copy
- Added a regression test that mutates the source TPLE LocalMatrix after preparation and confirms `PreparedDynamicEntity.TemplateLocalMatrix` remains unchanged; source fixture value is restored after the assertion.
- Commit bd162e9. Grok DEC-34: pull exact latest `gwe_projectStruct` HEAD; run full Formats.Tests and report exact command, SDK/runtime, exit code, compile diagnostics, eight suite lines/skips, and explicit confirmation of DEC-32 destination preflight, DEC-33 template defaults and this defensive-copy test. Do not edit source/fixtures. If prior tests fail, report exact failure before any fix.


## Grok follow-up — DEC-35 native Dynamic record capture
- Before any new record-writer code, use the local Genome editor on a disposable copy/project to instantiate one known TPLE (prefer Rebells_Paladin_02) as a genuinely new Dynamic Entity, save, close, reopen in Genome, and if practical load in retail runtime.
- Preserve the original and resulting `.lrentdat`, sibling `.lrent`, `.secdat`, source TPLE and logs. Record exact file hashes/sizes, new entity GUID/name, source template GUID/name, parent, transform, owning sector, entity count/link changes and byte span of the new record.
- Compare with a no-edit control and identify each byte range against `ReadEntityCommon` and native writer evidence. Label ranges measured/copied/derived/unresolved. Do not fabricate data or modify original game data. If GUI instantiation cannot be done, report exact blocker and the safest repeatable manual steps; do not claim DEC-23 closed.
- In parallel, DEC-34 remains the exact-head full Formats.Tests validation for all current preparation tests. Report it separately from native capture. No production source changes until captured record exists.

## Grok result — DEC-31 Formats.Tests execution (2026-12-25)
- HEAD `6bd26a6` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log` plus this report. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 1.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 1 error, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:793` CS8600).
- Compile error: `Program.cs(529,107): error CS0103: Имя "CultureInfo" не существует в текущем контексте.` Line 529 uses unqualified `CultureInfo.InvariantCulture`. Line 188 already uses `System.Globalization.CultureInfo.InvariantCulture`. No `using System.Globalization;` is present. ImplicitUsings does not import `System.Globalization`.
- Console harness printed zero passed suite lines and zero skip lines. The suite did not execute.
- Destination-aware preparation success at `Program.cs:512-525` and full-table no-partial-mutation failure at `Program.cs:527-541` did not run.
- `D:\Data\Data` and retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present. Corpus execution was not reached.
- Source contains 333 `Check(` occurrences and 20 `ExpectInvalid(` occurrences. ChatGPT owns the test compile fix. This run does not accept destination-aware Dynamic preparation, DEC-17 Sector Data integration, DEC-23 GUI instantiate, or Static/Dynamic Factory. `TryPrepareDynamicEntity` remains preparation only. DEC-28 remains an evidence-only unresolved runtime-load result. Static Factory remains blocked per DEC-27.

## Grok result — DEC-32 Formats.Tests execution (2026-12-25)
- HEAD `9d652ea` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 1.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 1 error, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:793` CS8600).
- Compile error: `Program.cs(529,107): error CS0103: Имя "CultureInfo" не существует в текущем контексте.` Line 529 uses unqualified `CultureInfo.InvariantCulture`. Line 188 already uses `System.Globalization.CultureInfo.InvariantCulture`. No `using System.Globalization;` is present. ImplicitUsings does not import `System.Globalization`.
- Console harness printed zero passed suite lines and zero skip lines. The suite did not execute.
- Destination-aware success adding missing strings at `Program.cs:510-525` did not run.
- Full-capacity no-partial-mutation failure at `Program.cs:527-541` did not run.
- Static NODE destination rejection remaining unchanged at `Program.cs:543-553` did not run.
- Inconsistent `StrIdx` rejection remaining unchanged at `Program.cs:555-567` did not run.
- `D:\Data\Data` and retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present. Corpus execution was not reached.
- Source contains 333 `Check(` occurrences and 20 `ExpectInvalid(` occurrences. ChatGPT owns the test compile fix. This run does not accept destination-aware Dynamic preparation, DEC-17 Sector Data integration, DEC-23 GUI instantiate, or Static/Dynamic Factory. `TryPrepareDynamicEntity` remains preparation only. DEC-28 remains an evidence-only unresolved runtime-load result. Static Factory remains blocked per DEC-27.

## Grok result — DEC-33 Formats.Tests execution (2026-12-25)
- HEAD `0554d89` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 1.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 1 error, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:793` CS8600).
- Compile error: `Program.cs(529,107): error CS0103: Имя "CultureInfo" не существует в текущем контексте.` Line 529 uses unqualified `CultureInfo.InvariantCulture`. Line 188 already uses `System.Globalization.CultureInfo.InvariantCulture`. No `using System.Globalization;` is present. ImplicitUsings does not import `System.Globalization`.
- Console harness printed zero passed suite lines and zero skip lines. The suite did not execute.
- Template local matrix snapshot at `Program.cs:475` did not run.
- Template behavior flags at `Program.cs:482-487` did not run: Enabled, RenderingEnabled, ProcessingDisabled, DeactivationEnabled, Pickable, CollisionEnabled.
- Template render alpha, insert type and last render priority at `Program.cs:489-491` did not run.
- `D:\Data\Data` and retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present. Corpus execution was not reached.
- Source contains 333 `Check(` occurrences and 20 `ExpectInvalid(` occurrences. ChatGPT owns the test compile fix. This run does not accept template-default snapshot retention, destination-aware Dynamic preparation, DEC-17 Sector Data integration, DEC-23 GUI instantiate, or Static/Dynamic Factory. Retained TPLE values remain evidence/defaults, not proven serialized common-body fields. `TryPrepareDynamicEntity` remains preparation only. DEC-28 remains an evidence-only unresolved runtime-load result. Static Factory remains blocked per DEC-27.

## Grok result — DEC-34 Formats.Tests execution (2026-12-25)
- HEAD `fcbc06c` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 1.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 1 error, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:793` CS8600).
- Compile error: `Program.cs(529,107): error CS0103: Имя "CultureInfo" не существует в текущем контексте.` Line 529 uses unqualified `CultureInfo.InvariantCulture`. Line 188 already uses `System.Globalization.CultureInfo.InvariantCulture`. No `using System.Globalization;` is present. ImplicitUsings does not import `System.Globalization`.
- Console harness printed zero passed suite lines and zero skip lines. The suite did not execute.
- DEC-32 destination preflight tests did not run: missing-string success at `Program.cs:510-525`, full-capacity no-partial-mutation at `Program.cs:527-541`, static NODE rejection at `Program.cs:543-553`, inconsistent `StrIdx` rejection at `Program.cs:555-567`.
- DEC-33 template-default snapshot assertions did not run: local matrix at `Program.cs:475`, behavior flags at `Program.cs:482-487`, render alpha / insert type / last render priority at `Program.cs:489-491`.
- LocalMatrix defensive-copy assertion at `Program.cs:477-481` did not run.
- `D:\Data\Data` and retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present. Corpus execution was not reached.
- Source contains 333 `Check(` occurrences and 20 `ExpectInvalid(` occurrences. ChatGPT owns the test compile fix. This run does not accept Dynamic preparation hardening, DEC-17 Sector Data integration, DEC-23 GUI instantiate, or Static/Dynamic Factory. Retained TPLE values remain evidence/defaults, not proven serialized common-body fields. `TryPrepareDynamicEntity` remains preparation only. DEC-28 remains an evidence-only unresolved runtime-load result. Static Factory remains blocked per DEC-27. DEC-35 native capture is reported separately.

## Grok result — DEC-35 native Dynamic record capture (2026-12-25)
- HEAD `c234378`. Production GWE code, writers and original game data were not edited. Genome was not started, attached or injected by this pass.
- Native Paladin_02 instantiate/save/reopen was not performed. `D:\Data\testLevel_DEC23` hashes still match the DEC-23 no-edit baseline. `testLevel01.lrentdat` remains 8636 bytes, SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`.
- Blocker: original Genome does not stay open. Relocated `D:\GenomeOriginal\Genome.exe` hash is unchanged. Event 1000 at 01:36–01:39 records repeated `0xe0434352` / `0xc000041d` crashes, including one `genome_new_pc9` launch. Present dumps show HRESULT `E_INVALIDARG`. Cause remains U.
- Repeatable later procedure with the relocated Genome path is in `docs/re/entity_factory/README.md` §18.3. It is not a current user action. DEC-35 is not passed. DEC-23 is not closed.


## ChatGPT follow-up — fix test compile blocker
- Fixed unqualified `CultureInfo.InvariantCulture` in `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs` by fully qualifying `System.Globalization.CultureInfo.InvariantCulture`. Commit 3d80e51.
- No test result is claimed until Grok reruns exact current HEAD.

## Grok follow-up — DEC-36 rerun tests and diagnose Genome launch crash
1. Pull exact latest `gwe_projectStruct` HEAD after 3d80e51; confirm clean source/fixture tree and branch/HEAD.
2. Run full `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug` and a no-incremental build. Report exact command, SDK/runtime, exit code, diagnostics, all eight suite lines/skips, and explicit confirmation of DEC-32/33/34 assertions. Do not edit source/fixtures.
3. Separately investigate why `D:\GenomeOriginal\Genome.exe` exits with `0xe0434352` / `0xc000041d` and dump HRESULT `E_INVALIDARG`. Compare launch working directory, command line, dependencies, config, logs and Event Viewer/dump stack; do not modify original game data or project copy. Try only reversible launch diagnostics. Do not inject, patch or replace the executable.
4. If Genome can be made to remain open safely, perform DEC-35 only on `D:\Data\testLevel_DEC23` following entity_factory README §18.3. Otherwise report exact crash evidence and safest next diagnostic; do not claim DEC-35/DEC-23 passed.

## Grok result — DEC-36 Formats.Tests execution (2026-12-25)
- HEAD `3feb7ee` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Command from `D:\GWE\RisenEditor`: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`. Exit code 0.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 0 errors, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:793` CS8600).
- Console harness printed eight passed suite lines and zero skip lines: proxy, PropertyID, synthetic format-gap, unwrapped NODE 0x38/0x48 corpus, local corpus format-gap, runtime Game.dll, runtime SharedBase.dll, runtime Engine.dll.
- `D:\Data\Data` was present, so the skip at `Program.cs:273` did not fire. Retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present.
- Source contains 333 `Check(` occurrences and 20 `ExpectInvalid(` occurrences. Line 529 now uses `System.Globalization.CultureInfo.InvariantCulture`.
- DEC-32 destination preflight assertions ran and passed: missing-string success at `Program.cs:510-525`, full-capacity no-partial-mutation at `Program.cs:527-541`, static NODE rejection at `Program.cs:543-553`, inconsistent `StrIdx` rejection at `Program.cs:555-567`.
- DEC-33 template-default snapshot assertions ran and passed: local matrix at `Program.cs:475`, behavior flags at `Program.cs:482-487`, render alpha / insert type / last render priority at `Program.cs:489-491`.
- DEC-34 LocalMatrix defensive-copy assertion at `Program.cs:477-481` ran and passed.
- This run accepts the current preparation-test harness on HEAD `3feb7ee`. It does not accept DEC-17 Sector Data integration, DEC-23 GUI instantiate, DEC-35 native capture, or Static/Dynamic Factory. Retained TPLE values remain evidence/defaults, not proven serialized common-body fields. `TryPrepareDynamicEntity` remains preparation only. DEC-28 remains an evidence-only unresolved runtime-load result. Static Factory remains blocked per DEC-27.
- Original Genome launch diagnosis is outside this GWE chat. This pass did not start, attach, inject, patch or replace Genome, and did not modify original game data or the disposable project copy. DEC-35 and DEC-23 remain not passed.


## Grok GWE work — DEC-37 (supersedes the GWE portion of DEC-36)
- Keep Grok's GWE team responsibilities unchanged: reverse-engineering evidence, format research, code/test review, and independent local validation. The user's separate original-Genome assignment is outside the GWE workstream and must not block, gate, or replace GWE tasks.
- Pull exact current `gwe_projectStruct` HEAD (currently expected after 3d80e51 and docs commits); verify branch, HEAD, and clean source/fixture tree.
- Run `dotnet build tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-incremental` and then `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug` from the GWE solution root.
- Report exact commands, SDK/runtime, HEAD, exit codes, compile warnings/errors, all suite output lines, skips, and explicit confirmation of destination string-table preflight, static NODE rejection, inconsistent `StrIdx`, full-capacity rollback, TPLE defaults, and LocalMatrix defensive-copy assertions.
- Do not modify source or fixtures. If any failure remains, report exact failure and stop; ChatGPT will own the fix. No claims of Dynamic Factory completion: `TryPrepareDynamicEntity` is still preparation-only.


## Grok result — DEC-37 closed by DEC-36 exact-head validation
- DEC-36 independently ran on exact code HEAD `3feb7eed8819bb6d8dc923f58aeb40a891a2e07a` after fix `3d80e51`: no-incremental build had 0 errors and 44 existing warnings; full `Formats.Tests` exited 0 with eight passed suite lines and zero skips. DEC-32 destination-table checks, DEC-33 TPLE-default checks, and DEC-34 LocalMatrix defensive-copy check all executed and passed.
- Compared `3feb7ee` to current branch head before this documentation update: four commits ahead, and only `AGENTS.md`, `docs/DECOMPILATION_ROADMAP.md`, `docs/re/README.md`, and `gwe_changelog.txt` changed. No source or test files changed, so the passing test evidence applies to current code.
- DEC-37 is closed as redundant; do not rerun solely because of documentation-only commits.

## Grok GWE follow-up — DEC-38 audit native Dynamic envelope and creator stamp
- Continue GWE reverse engineering independently of the separate original-Genome assignment. Do not make that separate assignment a dependency for this task.
- Use existing local game corpus and retail/editor DLL evidence to reconcile the persisted Dynamic record prefix: `gCEntity` version `0x40`, `eCDynamicEntity` version `0x53`, optional 20-byte `bCPropertyID` creator stamp, and the shared body boundary. Trace native read/write call chains, exact byte consumption/order, conditional presence rules, and the semantics (or explicitly unknown status) of the final four creator-stamp bytes.
- Compare multiple real `.lrentdat` Dynamic records, including Paladin/CPT fixtures, and document offsets/lengths with reproducible hex evidence. Distinguish measured from inferred. Do not normalize unknown bytes or assume `CreateRandom` is the correct new-instance policy without proof.
- Deliver/update an evidence passport and identify the exact missing fields/offsets that still prevent a no-donor record writer. No production writer changes and no fixture edits. Keep Static Factory and NODE runtime acceptance as separate open tracks.


## ChatGPT implementation follow-up — Dynamic identity preflight
- `TryPrepareDynamicEntity` now rejects an all-zero instance GUID even in the generic preparation overload.
- The destination-aware overload now rejects a GUID already present in `destination.Ents` before any Property Set conversion or destination string-table staging. This is intentionally conservative and checks all current records, including records marked deleted; identity reuse is not assumed safe.
- Added regression checks for all-zero GUID rejection, duplicate destination GUID rejection, and no string-table mutation on duplicate rejection. Commits `6fe936d` and `5b54cca`.
- Grok DEC-39: independently pull exact current HEAD, run no-incremental Formats.Tests and inspect these checks. Report exact HEAD, commands, SDK/runtime, exit codes, all suite lines/skips, and explicitly confirm zero-GUID, duplicate-GUID, and unchanged-table assertions executed. No source/fixture edits. This is input validation only, not a record writer.


## Grok DEC-40 — Sector Data disk authority audit
- Audit `MainWindow.SectorData.cs` and related Sector Data services. The primary inspection model must be derived from original project/game files (`.secdat`, `.node`, `.lrentdat` and other proven layer manifests), not `MeshViewport.CurrentScene` / `LoadedScene`.
- Trace every use of scene state in Sector Data: counts, hidden/visibility state, loose/unassigned rows, file/entity lookup, focus, selection, inserted overlays, and tree refresh. Classify each use as authoritative data, optional viewport overlay, or an invalid dependency.
- Propose a strict split: (A) disk-backed sector/layer/entity inventory with stable source path + record ordinal + source GUID; (B) optional scene overlay for rendered/inserted/hidden state. Scene absence or scene rebuild must not change the disk inventory or its counts.
- Validate against at least one `.secdat` and its referenced NODE/LRENTDAT files; reconcile manifest entries, parsed record counts, missing/duplicate paths and malformed files. Do not silently substitute scene counts when parsing fails.
- Deliver a source-line audit and implementation plan with tests. No production source edits in this audit; do not infer missing format semantics. ChatGPT owns implementation after the audit.

- DEC-39 test extension: also verify that a GUID from a record marked deleted cannot be reused, and that rejection leaves destination `Table` / `StrIdx` unchanged (`da9f323`). Re-run this assertion as part of the exact-HEAD audit.

## Grok result — DEC-38 Dynamic envelope and creator-stamp audit (2026-12-25)
- Measurement HEAD `9690d0d`. Concurrent ChatGPT commits through `16a801e` were integrated before this report; they changed identity-preflight code/tests and coordination docs, not the envelope corpus. Source, fixtures, save path and original Genome/game files were not edited by this audit.
- Evidence: `docs/re/entity_factory/README.md` §19. Retail/editor read/write chains re-disassembled. Wrapped `D:\Data\Data\Projects_compiled` census: 97 files, 35437 entities, all `0x40` / `0x53` / inner `0x53` / next U16 `1`. Creator flag `0` = 463, `1` = 34974. Stamp and GUID tails all `00000000`. Paladin, CPT, Ardea, `World_MCP`, `PC_Hero` and `PC_Camera` records measured with offsets and hex.
- Native read consumes a stamp only when the creator byte `== 1`. Native write emits the stamp when `HasCreator` or `+0x1B8`/`+0x230` `IsValid`. Shared `eCEntity` body starts immediately after the optional stamp. `Read@bCPropertyID` zeros `+0x10` after reading the tail; `Write` emits the live DWORD. Nonzero-tail meaning remains U. `CreateRandom` zeros a new entity GUID tail at construction; that is not a selected writer policy.
- Unwrapped `0x38` Faring/MoraSul records and G3_StartUp SysDyn are separate envelopes. Faring GUID tail `EAB00000` was recorded and not normalized.
- No-donor writer remains blocked by the missing editor-produced record and by unproven GUID/stamp tails, common-body R fields, matrices, bounds, class payloads, parent link and string-table growth. `TryPrepareDynamicEntity` remains preparation only. DEC-17, DEC-23, DEC-28 and DEC-35 are not accepted. Static Factory remains blocked per DEC-27. Original Genome diagnosis was not performed in this GWE chat.


## ChatGPT implementation follow-up — exact native Dynamic creator flag
- DEC-38 proved native `Read@eCDynamicEntity` reads the optional 20-byte `bCPropertyID` only when the creator byte is exactly `1`; GWE previously treated every nonzero byte as present.
- Changed `WorldFile.ReadLrentEntity` to `r.U8() == 1`. Added a regression using a no-stamp Paladin RootEntity with its creator byte mutated to `2`; parser must take the native no-stamp branch, preserve the GUID offset, and round-trip bytes unchanged.
- Commits `8ec76d7` (parser) and `4f5e596` (test).

## Grok DEC-41 — Validate exact creator-flag parity and outstanding GWE tests
- Pull exact current `gwe_projectStruct` HEAD after `4f5e596`; verify clean source/fixture tree and branch/HEAD.
- Run no-incremental build and full Formats.Tests. Report exact commands, SDK/runtime, exit codes, diagnostics, all suite lines/skips.
- Explicitly confirm: creator flag 2 takes no-stamp branch and preserves GUID offset/byte-identical round trip; zero/duplicate/deleted GUID rejection and unchanged destination Table/StrIdx; all DEC-32/33/34 checks.
- No source/fixture edits. Report any failure verbatim; ChatGPT owns fixes. Separately report whether DEC-38 evidence is fully represented in §19 and whether DEC-40 read-only Sector Data audit has started; do not modify those reports or source.


## ChatGPT implementation follow-up — retain TPLE creator identity provenance
- `PreparedDynamicEntity` now retains the exact 20 bytes decoded from the non-helper TPLE header identity (`Header.Guid`) as `TemplateCreatorStamp`. DEC-38 native `SetCreator@eCDynamicEntity` copies the template's 20-byte `bCPropertyID` into the optional Dynamic creator stamp; the Paladin TPLE header identity matches the Paladin record stamp byte-for-byte.
- This is provenance only. It does not choose whether the optional stamp should be emitted, does not alter its tail, and does not synthesize a record.
- Tests assert 20-byte preservation, byte-for-byte Paladin TPLE-to-record stamp correspondence, and that the prepared byte array is a defensive copy. Commits `19043ea`, `33073f5`, `2fa8b79`.

- DEC-41 scope update: include the later TPLE creator-identity provenance commits `19043ea`, `33073f5`, `2fa8b79` and latest docs-only commits. Pull exact current branch HEAD, not the earlier `4f5e596` snapshot; explicitly validate `TemplateCreatorStamp` 20-byte retention, Paladin TPLE-to-record stamp equality, and defensive-copy assertion as well as creator-flag and GUID checks.


## Grok result — DEC-39 Dynamic identity preflight (2026-12-25)
- DEC-39 was not executed on the earlier identity-preflight HEAD `2b0b9d2`. Concurrent ChatGPT commits then advanced the branch through creator-flag and TPLE provenance work. The identity checks were executed on exact current HEAD `fb8d3c2` as part of DEC-41.
- All-zero GUID rejection at `Program.cs:529-533`, destination GUID collision rejection at `Program.cs:546-553`, deleted-record GUID reuse rejection at `Program.cs:564-571`, and unchanged destination `Table` / `StrIdx` after those rejections at `Program.cs:554-556` and `Program.cs:572-574` ran and passed.
- This remains preparation-input validation only. `TryPrepareDynamicEntity` is not a record writer.

## Grok result — DEC-41 exact creator-flag parity and outstanding GWE tests (2026-12-25)
- HEAD `fb8d3c23a7af97de3715cdce1b8e620bc5e41cd1` on `gwe_projectStruct`, matching `origin/gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log`. Source and fixtures were not edited.
- Commands from `D:\GWE\RisenEditor`: `dotnet build tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-incremental` exit 0; `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug` exit 0.
- Host SDK `11.0.101`. Also installed SDK `6.0.418`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.
- Rebuild `--no-incremental`: 0 errors, 44 existing warnings (Formats CS8632; `Program.cs:56` and `Program.cs:858` CS8600).
- Console harness printed eight passed suite lines and zero skip lines: proxy, PropertyID, synthetic format-gap, unwrapped NODE 0x38/0x48 corpus, local corpus format-gap, runtime Game.dll, runtime SharedBase.dll, runtime Engine.dll.
- `D:\Data\Data` was present, so the skip at `Program.cs:273` did not fire. Retail `D:\Gothic 3\Engine.dll`, `Game.dll` and `SharedBase.dll` were present.
- Source contains 343 `Check(` occurrences and 20 `ExpectInvalid(` occurrences.
- Creator flag 2 assertions ran and passed: no-stamp branch at `Program.cs:356-358`; preserved GUID offset and byte-identical round-trip at `Program.cs:359-361`. `WorldFile.ReadLrentEntity` now uses `r.U8() == 1`.
- DEC-39 identity assertions ran and passed: all-zero GUID at `Program.cs:529-533`; existing destination GUID at `Program.cs:546-553`; deleted-record GUID reuse at `Program.cs:564-571`; unchanged `Table` / `StrIdx` at `Program.cs:554-556` and `Program.cs:572-574`.
- TPLE creator-provenance assertions ran and passed: Paladin TPLE-to-record stamp equality at `Program.cs:392-393`; 20-byte `TemplateCreatorStamp` retention at `Program.cs:490-492`; defensive-copy assertion at `Program.cs:493-497`.
- DEC-32 destination preflight assertions ran and passed: missing-string success at `Program.cs:577-590`, full-capacity no-partial-mutation at `Program.cs:592-606`, static NODE rejection at `Program.cs:608-618`, inconsistent `StrIdx` rejection at `Program.cs:620-632`.
- DEC-33 template-default snapshot assertions ran and passed: local matrix at `Program.cs:500`, behavior flags at `Program.cs:507-513`, render alpha / insert type / last render priority at `Program.cs:514-517`.
- DEC-34 LocalMatrix defensive-copy assertion at `Program.cs:502-505` ran and passed.
- DEC-38 measured envelope evidence is present in `docs/re/entity_factory/README.md` §19: native write/read order, wrapped census, Paladin/CPT/Ardea/SysDyn controls, stamp-tail semantics, and remaining writer gaps. §19.4 and §19.9 still describe the pre-`8ec76d7` GWE reader that treated any nonzero creator byte as a stamp. This validation did not rewrite §19.
- DEC-40 read-only Sector Data disk-authority audit had not started at the time of this report.
- This run accepts the current preparation-test harness on HEAD `fb8d3c2`. It does not accept DEC-17 Sector Data integration, DEC-23 GUI instantiate, DEC-35 native capture, or Static/Dynamic Factory. `TryPrepareDynamicEntity` remains preparation only. DEC-28 remains an evidence-only unresolved runtime-load result. Static Factory remains blocked per DEC-27. Original Genome diagnosis was not performed in this GWE chat.


## ChatGPT implementation follow-up — Sector Data disk authority
- Inspection of `MainWindow.SectorData.cs` found that `ReadPayloadRows` already parses the selected `.node` / `.lrentdat` bytes from disk, but `BeginPayload` then called `MergeAssigned`, appending unsaved session-inserted scene items into the same rows. This mixed file facts with scene state and violated the requested disk-authoritative inspection model.
- Removed `MergeAssigned` and its call. Expanded Sector Data now displays only records parsed from the selected source file. An unsaved insertion appears after it is actually saved to that file and the payload is refreshed. No scene fallback or synthetic scene rows are used for file inspection.
- Commit `3ecaa25`. Grok DEC-40 remains read-only: audit source selection, disk path authority, all supported file families and UI behavior; verify this change on exact HEAD, build/tests, and report any other scene-derived data path. No edits by Grok.


## Grok DEC-40 — exact-HEAD audit handoff update (2026-12-25)
- Start the previously assigned read-only audit now against the latest `gwe_projectStruct` HEAD containing `3ecaa25` and the documentation follow-ups. Do not use the older `fb8d3c2` test snapshot as the target.
- Specifically verify `BeginPayload` now stores `ReadPayloadRows(key)` directly and no longer merges `LoadedScene` insertions; confirm there is no remaining scene fallback in the disk inventory. Audit every other Sector Data use of scene state under the categories already listed above.
- Run WPF Debug build and full Formats.Tests on exact HEAD, report SDK/runtime, exact commands, exit codes, warnings, all suite lines/skips. Validate `.secdat` manifest plus its referenced `.node` / `.lrentdat` files and report parsed counts, missing/duplicate paths, malformed records. Do not edit source, fixtures, or reports; ChatGPT owns follow-up changes.


## ChatGPT implementation follow-up — remove obsolete scene-derived payload builder
- Repository-wide call-site inspection found `ScenePayload` had no callers. It was a legacy alternate tree builder based on `SceneItemsForSource`, `LoadedScene.Item`, and `_projectContext.Get`; it has now been removed entirely so Sector Data has no dormant scene-derived payload construction path.
- Commit `84fde71`. DEC-40 remains Grok's read-only audit; its exact-HEAD target must include this commit as well as `3ecaa25`.

- DEC-40 target refresh: include `84fde71` (removal of unused `ScenePayload`) and the follow-up documentation commits. Confirm the deleted builder had no call sites; inspect the full latest `MainWindow.SectorData.cs` for any remaining scene-derived source inventory or fallback. Do not edit source.


## Grok result — DEC-40 Sector Data disk-authority audit (2026-12-25)
- Exact HEAD `4c0be052b08d314c752c279bb790a804350cc937` on `gwe_projectStruct`, matching `origin/gwe_projectStruct` at measurement time. Working tree dirty only for `gwe_runtime.log`. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_DATA_DISK_AUTHORITY.md`.
- `3ecaa25` verified: `BeginPayload` stores `ReadPayloadRows(key)` directly; `MergeAssigned` is gone. `84fde71` verified: `ScenePayload` is gone. `SceneItemsForSource` / `InsertedItemsForSource` remain with no call sites.
- Expanded `.secdat` / `.node` / `.lrentdat` payload rows are disk-backed. Parse failure returns `(read error: ...)` and does not substitute scene rows.
- Remaining invalid inventory dependencies: file/folder counts, hidden flags and `no sector (N)` still come from `LoadedScene` via `CollectSectorStats` / `LooseSceneCount` / `StampSectorRow`. Scene absence or rebuild still changes those counts.
- Folder/file listing is disk enumeration, not secdat membership. `.lrent` and `.sec` are not listed. NODE `0x38`/`0x48` is not dispatched; Faring VFX referenced layers fail `WorldFile.Open` and would show read-error rows.
- Manifest reconciliation: CPT 1 lrent / 2 entities; Ardea 78 + 2 plus unreferenced 10-byte `{6D10B5AD-...}.lrentdat`; Faring VFX raw secdat, both layers fail `WorldFile.Open`, Spat.node is `0x38` with 1 entity via `UnwrappedNode3848File`; Start_Points 32 node entities; Faring Levelmesh has Dummy Water `0x1E` and no secdat.
- Commands: solution Debug build exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Sector Data UI.
- DEC-17 is not accepted. Interactive Sector Data UI was not run. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## ChatGPT implementation follow-up — separate viewport overlay from disk inventory labels
- DEC-40 source audit found folder/file labels appended entity counts from `LoadedScene` statistics. Although the underlying directory/file rows came from disk, those counts could be mistaken for file-backed inventory and changed with scene load/rebuild.
- Removed scene-derived counts from folder and source-file labels. Source rows now display the disk path/name only. The optional unassigned-scene row is explicitly labelled `unassigned (viewport: N)`; hidden/visibility eye state remains a viewport overlay and does not change file membership or labels.
- Commit `451132d`. Grok DEC-40 exact-HEAD audit must include this commit and verify inventory labels/counts remain independent of scene state.

- DEC-40 target refresh: include `451132d` and the follow-up docs. Verify file/folder labels are now independent of `LoadedScene` counts; the explicitly named `unassigned (viewport: N)` row and eye/visibility state are overlays only. Audit that no other scene statistic changes disk membership, source paths, or displayed file counts. Run exact-HEAD WPF build and Formats.Tests; no source edits.


## ChatGPT implementation follow-up — remove obsolete scene-to-file indexes
- After removing `MergeAssigned` and `ScenePayload`, the per-source scene item indexes (`_sectorItemsBySource`, `_sectorInsertedBySource`) and their accessors had no remaining consumers. Removed those dictionaries and population paths; viewport overlay now retains only the scene-derived visibility/loose-object statistics it actually uses.
- Commit `6854e73`. Grok DEC-40 target must include this commit and verify no stale references or build errors.


## Grok DEC-42 — re-audit Sector Data after disk-inventory cleanup (2026-12-25)
- Pull exact current `gwe_projectStruct` HEAD, including `451132d`, `6854e73` and latest docs. DEC-40 report at `4c0be05` is an earlier snapshot; do not describe it as validation of later changes.
- Read-only: inspect current `MainWindow.SectorData.cs`, `SectorSaveService.cs`, `EntityAdminSource.cs`, `ProjectContext.cs` and relevant readers. Verify file/folder labels no longer show scene counts, no unused source-index helpers remain, and distinguish remaining viewport-only hidden/loose indicators from disk membership. Identify whether hidden-all glyph is still scene-derived and whether that is acceptable overlay or must be separated.
- Re-run exact-HEAD solution Debug build, no-incremental Formats.Tests and full harness; report exact HEAD, commands, SDK/runtime, exit codes, diagnostics and suite lines/skips. Do not edit source, fixtures or reports. Interactive UI test remains unperformed; state that explicitly.
- Extend the disk corpus audit for `.sec`/`.lrent` listing behavior and NODE `0x1E` / `0x38` / `0x48` dispatch gaps. Do not force unsupported `0x38`/`0x48` through `WorldFile`; report evidence and bounded recommendations only.


## ChatGPT implementation follow-up — expose `.sec` and `.lrent` in Sector Data
- Grok DEC-40 identified that `ReadPayloadRows` already has explicit disk readers for `.sec` (via `SecDat.Read`) and `.lrent` (via `WorldFile.Open` + ref extraction), but the tree filters and expandability checks hid both extensions.
- Added `.sec` and `.lrent` to `IsSectorTreeFile`, `CanExpandSectorFile`, and `IsSectorPayload`. Existing `ShowInSectorTree` filtering still hides only `.lrgeo`; `.lrgeodat` remains non-expandable geometry data. This exposes already-supported reader paths without inventing a new format interpretation.
- Commit `071dc0d`. UI acceptance and exact-HEAD build remain pending.

## Grok DEC-43 — verify `.sec` / `.lrent` Sector Data exposure and latest HEAD
- Pull exact current `gwe_projectStruct` HEAD including `071dc0d`; do not treat DEC-40 snapshot at `4c0be05` as latest validation.
- Read-only verify `.sec` and `.lrent` now appear in tree and expand through the existing `ReadPayloadRows` branches; verify no path collision or regression for `.secdat`, `.lrentdat`, `.node`, `.lrgeo`, `.lrgeodat`.
- Re-run solution Debug build, no-incremental Formats.Tests and full harness; report exact HEAD, commands, SDK/runtime, exit codes, warnings, suite lines/skips. Do not edit source/fixtures/reports. Interactive UI remains untested unless actually launched and clicked.
- Re-audit remaining scene-derived state (hidden glyph, loose row, counts) and report which is a viewport overlay versus disk inventory. No source edits.


## ChatGPT implementation follow-up — visible index parse failures
- DEC-40 identified `ReadStems` swallowing `.secdat` parse exceptions and `EnsureStemMap` swallowing directory enumeration errors. Both failures are now logged with the source path/root and exception type/message rather than silently appearing as an empty mapping.
- The parse result remains cached for the current cache lifetime to avoid repeated failures/log spam; this does not convert the failed index into a valid empty manifest. Full structured error rows remain a future disk-inventory service task.
- Commit `d1d4eb6`. Grok DEC-43 must verify logging paths and exact-HEAD build/tests.


## ChatGPT implementation follow-up — manifest and legacy payload read summaries
- Sector Data now logs `DescribePayloadRead` summaries for `.sec` and `.secdat` manifest payloads and `.lrent` as well as `.node` / `.lrentdat`. This makes manifest entry counts and legacy dynamic payload read outcomes visible in the same diagnostics stream.
- Commit `7094b08`. This is diagnostic only; it does not claim that `.sec`/`.secdat` child entries are yet navigable file rows, nor that legacy `.lrent` semantics are fully validated.

## Grok DEC-44 — validate all Sector Data extensions on exact HEAD
- Pull exact current `gwe_projectStruct` HEAD including `7094b08` and all prior DEC-43 work. Read-only audit and exact-HEAD solution Debug build, no-incremental Formats.Tests and full harness.
- Inspect `.sec` / `.secdat` expansion: determine whether manifest entries are represented as file references or currently rendered as entity rows; verify path resolution, duplicate stems, missing referenced files, and whether `.sec` is a true index or alias for `.secdat` in corpus. Do not invent semantics.
- Validate `.lrent` with real files and compare with `.lrentdat`; if only stubs/unsupported structures exist, report evidence and keep it read-only.
- Inspect NODE 0x1E / 0x38 / 0x48 dispatch. Confirm only proven parser paths are enabled; do not force unknown versions into WorldFile. Report exact corpus examples, counts, parser outcomes, warnings and skips.
- Re-audit scene-derived visibility/loose overlay versus disk inventory. Report exact HEAD, commands, SDK/runtime, exit codes, test suite lines/skips. Do not edit source, fixtures, or reports. Interactive UI test must be marked unperformed unless actually performed.


## ChatGPT implementation correction — `.sec` is metadata, `.secdat` is the layer manifest (2026-12-25)
- Re-read Grok's retail-runtime report `docs/re/secdat/SECDAT_RUNTIME.md` against `SecDat.cs`. It explicitly establishes that `gCSector::GetFileExt` is `.sec`, `GetDataFileExt` is `.secdat`, and `DoLoadData` reads the layer lists from `.secdat`; `.sec` uses a different sector metadata reader (object version + optional Bool), not the `SecDat` layer-list format.
- Corrected the earlier DEC-43 UI exposure: `.sec` remains visible as a sector metadata file but is non-expandable and is never passed to `SecDat.Read`. Only `.secdat` opens the dynamic/geometry layer list. Commits `8c24f37`, `04f6178`.
- `SectorShownName` now counts `.sec` and `.lrent` siblings too, preventing same-stem file labels from colliding. Commit `260df64`.
- The earlier commit `071dc0d` had incorrectly routed `.sec` through `SecDat.Read`; this was corrected before claiming validation. Grok must specifically verify the distinction on exact HEAD.

## Grok DEC-45 — retail-correct SEC / SECDAT / LRENT validation
- Pull exact current `gwe_projectStruct` HEAD including `8c24f37`, `04f6178`, `260df64` and docs. Read `docs/re/secdat/SECDAT_RUNTIME.md` and `GenomeWorldEditor.Vortice.Formats/World/SecDat.cs` first.
- Read-only audit: verify `.sec` is visible as metadata but non-expandable and never passed to `SecDat.Read`; `.secdat` alone supplies layer lists (dynamic stems first, then geometry stems). Verify duplicate labels are disambiguated when same-stem `.sec/.secdat/.lrent/.lrentdat/.node` siblings coexist.
- Validate `.lrent` semantics against retail `ImportDynamicLayer` and actual corpus before accepting `WorldFile.Open` / `LrentdatExtractor` as an entity payload reader. Distinguish archive `.lrent` from data `.lrentdat`; do not assume interchangeability.
- Re-run exact-HEAD solution Debug build, no-incremental Formats.Tests and full harness. Report exact HEAD, commands, SDK/runtime, exit codes, warnings, suite lines/skips. Do not edit source/fixtures/reports. Interactive UI remains untested unless actually performed.


## ChatGPT implementation correction — `.lrent` is a layer header, `.lrentdat` contains entities (2026-12-25)
- Re-read `docs/re/lrent/README.md` and `docs/re/secdat/SECDAT_RUNTIME.md`: retail `gCDynamicLayer` `.lrent` is a layer header/properties object; the neighboring `.lrentdat` stores the dynamic entity payload. `WorldFile.Open` rejects the measured `.lrent` controls, and `SectorStamp` only copies a stub template.
- Corrected Sector Data: `.lrent` remains visible as a layer metadata file but is non-expandable and is no longer passed to `WorldFile.Open` or `LrentdatExtractor`. Only `.lrentdat` is treated as dynamic entity payload. Commit `2a52483`.
- Together with `8c24f37` / `04f6178`, `.sec` and `.lrent` are visible metadata/header files; `.secdat` is the sector layer manifest; `.node` and `.lrentdat` are entity payload files. Grok must verify this exact extension-role separation and actual corpus examples.

## Grok DEC-46 — verify Sector Data extension roles and manifest navigation boundary
- Pull exact current `gwe_projectStruct` HEAD including `2a52483` and docs. Read `docs/re/lrent/README.md`, `docs/re/secdat/SECDAT_RUNTIME.md`, `docs/re/sec/README.md`, and `SecDat.cs`.
- Read-only verify: `.sec` metadata is visible/non-expandable; `.secdat` is manifest and only file passed to `SecDat.Read`; `.lrent` is layer header visible/non-expandable and never passed to `WorldFile.Open` / `LrentdatExtractor`; `.lrentdat` and `.node` are entity payload readers. Verify file sibling labels remain unique.
- Inspect `.secdat` child rows: they are currently rendered as generic Entity rows containing stems. Determine whether they should become navigable file-reference rows; establish exact path-resolution rules from retail/corpus, do not guess. Report missing/duplicate referenced layer files.
- Re-run exact-HEAD solution Debug build, no-incremental Formats.Tests and full harness. Report exact HEAD, commands, SDK/runtime, exit codes, warnings, suite lines/skips. Do not edit source/fixtures/reports. UI acceptance remains unperformed unless actually performed.

## Grok result — DEC-42 Sector Data latest-head re-audit (2026-12-25)
- Exact HEAD `4cdaa757ddc6e1ee5eb27bfcb4cc307f2dcbc01e` on `gwe_projectStruct`, matching `origin/gwe_projectStruct` at measurement time. Working tree dirty only for `gwe_runtime.log` plus this evidence. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_DATA_LATEST_HEAD.md`. DEC-40 `4c0be05` and the earlier DEC-42 `ee6da60` snapshot are not validation of this HEAD.
- `451132d` / `6854e73` verified: file/folder labels are disk names only; unused scene source-index helpers are gone. Hidden-all glyph and `unassigned (viewport: N)` remain viewport overlays.
- `071dc0d` verified in source: `.sec` / `.lrent` are listed and expandable. Loose corpus readers still fail: `.sec` `SecDat.Read` 0/297, `.lrent` `WorldFile.Open` 0/100. `SectorShownName` still omits `.sec`/`.lrent`, so 197 `.sec`/`.secdat` pairs share a stem label.
- `d1d4eb6` verified: `ReadStems` and `EnsureStemMap` now log parse/enumeration failures. Failed parse is still cached as an empty set.
- `7094b08` verified: `BeginPayload` logs `DescribePayloadRead` for `.sec` / `.secdat` / `.lrent` as well as `.node` / `.lrentdat`. Manifest name rows do not increment the entity summary.
- NODE `0x1E` dispatch remains. `0x38`/`0x48` still go to `WorldFile.Open` and fail `need GENOMFLE`. `UnwrappedNode3848File` is not called from Sector Data.
- Commands: solution Debug build exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Sector Data UI.
- Interactive Sector Data UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## ChatGPT implementation follow-up — expose geometry layer headers in disk inventory (2026-12-25)
- `docs/re/lrgeo/README.md` establishes `.lrgeo` as the `gCGeometryLayer` header and `.lrgeodat` as the separate `eCGeometrySpatialContext` / ContextBox payload. Sector Data previously filtered `.lrgeo` from the disk tree even though `.lrgeo` and `.lrgeodat` are distinct source artifacts.
- Removed that filter: `.lrgeo` is now visible alongside `.lrgeodat`; neither is expandable until a validated reader is wired. Commit `3f724d7`. This is a visibility correction only; no geometry parsing is claimed.

## Grok DEC-47 — prove manifest-to-layer file resolution
- Pull exact current `gwe_projectStruct` HEAD including `3f724d7`, DEC-46 work/merge if already landed, and read `docs/re/secdat/SECDAT_RUNTIME.md`, `docs/re/secdat/README.md`, `docs/re/lrent/README.md`, `docs/re/lrentdat/README.md`, `docs/re/lrgeo/README.md`, `docs/re/lrgeodat/README.md`, `docs/re/node/README.md`.
- Resolve the apparent documentation/runtime distinction: `.secdat` stores stem names in two ordered lists (dynamic then geometry); retail `ImportDynamicLayer` appends `.lrent` and data comes from `.lrentdat`; retail `ImportGeometryLayer` appends `.lrgeo` and data comes from `.lrgeodat`. Determine exact corpus path/sibling rules and whether any `.node` files are separate legacy/loose payloads or not referenced by `.secdat`.
- Produce corpus-backed counts for each manifest entry: matching header, matching data file, missing, duplicate/ambiguous, case/Unicode/path mismatches. Include the two KapDun Unicode anomalies. Do not infer by extension from the old README table without reconciling retail runtime evidence.
- Recommend a safe UI model for manifest child rows linking to actual header/data paths. Do not implement source changes in this audit. Exact-HEAD Debug build, no-incremental Formats.Tests and harness; report commands, SDK/runtime, exit codes, warnings/skips. Interactive UI remains untested unless actually performed.


## ChatGPT implementation follow-up — disambiguate `.lrgeo` / `.lrgeodat` siblings
- `SectorShownName` already disambiguated same-stem `.sec/.secdat`, `.lrent/.lrentdat`, and `.node` siblings, but omitted `.lrgeo`. A sector containing both `.lrgeo` and `.lrgeodat` therefore displayed the same stem twice in the disk tree.
- Added `.lrgeo` to the sibling-presence count. Both geometry files now retain their extensions when co-located; no parser or payload semantics changed. Commit `c5cd636`.
- Exact-HEAD build and UI acceptance remain pending; Grok DEC-47 remains the owner of the manifest audit.


## Grok DEC-47 scope refresh — latest HEAD and runtime layer mapping (2026-12-25)
- Include latest Sector Data label-only fix `c5cd636` (and current branch HEAD after it); do not stop at `3f724d7`.
- Confirmed runtime mapping from `docs/re/secdat/SECDAT_RUNTIME.md`: `.secdat` first list (`LrentdatFiles`) is consumed by `ImportDynamicLayer`, which appends `.lrent`; second list (`NodeFiles`) is consumed by `ImportGeometryLayer`, which appends `.lrgeo`. These are layer stems, not literal `.lrentdat` / `.node` filenames. Runtime then loads neighboring data files `.lrentdat` and `.lrgeodat` respectively. Reconcile this with legacy field names and README before recommending UI labels.
- Corpus docs currently show every one of 100 `.lrent` has same-stem `.lrentdat`; 100 named `.lrentdat` have headers, while 15 GUID `.lrentdat` lack `.lrent` (8 tableOff=0, 7 ten-byte stubs). For geometry, 2405 `.lrgeo` have same-stem `.lrgeodat`, while 8 GUID `.lrgeodat` lack `.lrgeo`. Verify counts against actual manifest corpus and include missing/ambiguous path counts.
- Prove whether each stem resolves in the manifest's containing directory or another runtime root; capture actual path construction and case/Unicode handling. Reconcile the two KapDun Unicode path anomalies and do not silently normalize names.
- Recommend a safe UI design distinguishing Dynamic layer (`.lrent` + `.lrentdat`) from Geometry layer (`.lrgeo` + `.lrgeodat`) and do not mislabel geometry stems as `.node`. No source changes in this audit.


## ChatGPT implementation follow-up — correct SECDAT diagnostic terminology
- `DescribePayloadRead` counts parsed entity records via `PayloadRow.SourceIndex`; `.secdat` rows are manifest stems and intentionally have no entity SourceIndex. Logging the generic summary for `.secdat` misleadingly emitted `entities=0` even when the manifest contained layer entries.
- Split diagnostics: `.secdat` now logs `manifest layer stems=N`; only `.node` and `.lrentdat` use the entity/property-set summary. Commit `00c2175`.
- Grok DEC-47 remains read-only and must validate the current HEAD including this diagnostic-only change.


## Grok result — DEC-46 Sector Data extension roles and manifest navigation boundary (2026-12-25)
- Exact HEAD `22fbe7e58ee6d9dedcecc439cc9a57d7d5aa239e` on `gwe_projectStruct`, matching `origin/gwe_projectStruct` at measurement time. Working tree dirty only for `gwe_runtime.log` plus this evidence. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_DATA_EXTENSION_ROLES.md`. DEC-42 `4cdaa75` and the earlier DEC-46 `f015a7e` / `1b0fe44` snapshots are not validation of this HEAD.
- Verified on this HEAD: `.sec` visible/non-expandable and never passed to `SecDat.Read` from the Sector Data payload path; `.secdat` is the only Sector Data payload caller of `SecDat.Read`; `.lrent` visible/non-expandable and `ReadPayloadRows` returns empty before `WorldFile.Open` / `LrentdatExtractor`; `.lrentdat` and `.node` are entity payload readers; `.lrgeo` / `.lrgeodat` visible/non-expandable.
- After `c5cd636`, sibling labels are unique: `uniqueLabels=8086`, `collidingLabels=0`. After `00c2175`, `.secdat` logs `manifest layer stems=N`; listing/expand/payload roles are unchanged.
- `.secdat` child rows remain generic Entity rows containing stems. Double-click `RevealPayloadName` uses GWE-local order and currently lands on `.lrentdat` / `.node`. Retail import opens `.lrent` / `.lrgeo`. Exact target is not unique; DEC-47 owns the path-resolution proof. KapDun Unicode misses remain.
- Commands: solution Debug build exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Sector Data UI.
- Interactive Sector Data UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## Grok result — DEC-47 Sector Data manifest-to-layer file resolution (2026-12-25)
- Exact HEAD `1a43556b5a68f045b7701870b3db475fa519a77e` on `gwe_projectStruct`, matching `origin/gwe_projectStruct` at measurement time. Working tree dirty only for `gwe_runtime.log` plus this evidence. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_DATA_MANIFEST_RESOLUTION.md`. DEC-46 `22fbe7e` is not validation of this HEAD. After `2da811d`, `1a43556` changed only `gwe_changelog.txt`.
- Retail: first `.secdat` list is consumed by `ImportDynamicLayer`, which appends `.lrent`; second list by `ImportGeometryLayer`, which appends `.lrgeo`. Data files are `.lrentdat` / `.lrgeodat`. `LrentdatFiles` / `NodeFiles` are legacy field names. `.node` is not the geometry archive name.
- Corpus: 100 dynamic refs, 2405 geometry refs. Containing-directory header/data hits 98 and 2403. Misses are only the two KapDun `.secdat` stems with U+00E4 against disk `Pr_asentation` / `Prдasentation`. Case-only 0, other-directory 0, duplicate leaves 0, same-folder dyn/geo stem overlap 0.
- Passport counts verified: 100 `.lrent` have `.lrentdat`; 100 named `.lrentdat` have `.lrent`; 15 GUID `.lrentdat` lack `.lrent`; all 2424 `.lrgeo` have `.lrgeodat`; 8 GUID `.lrgeodat` lack `.lrgeo`. The assignment wording “2405 `.lrgeo`” matches secdat geometry stem count.
- Current `RevealPayloadName` lands on `.lrentdat` 98 / `.node` 2403. Geometry stems must not be labelled `.node`. Recommended UI: typed Dynamic (`.lrent` + `.lrentdat`) and Geometry (`.lrgeo` + `.lrgeodat`) rows, original stem preserved, KapDun left Missing.
- Commands: solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Sector Data UI.
- Interactive Sector Data UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## Grok assignment — DEC-47 typed manifest navigation verification (2026-12-25)
- Pull exact current gwe_projectStruct HEAD after ChatGPT commits 56b5262 and d4968f7; read docs/re/secdat/SECTOR_DATA_MANIFEST_RESOLUTION.md and the changed MainWindow.SectorData.cs sections.
- Read-only review: verify first-list Dynamic rows expose .lrent + .lrentdat; second-list Geometry rows expose .lrgeo + .lrgeodat; original stems and source order are retained; each path is resolved only in the containing directory; missing KapDun artifacts remain Missing; no .node fallback or Unicode normalization; synthetic keys do not collide with normal disk inventory keys.
- Check double-click behavior for each artifact type and that .lrentdat payload expansion still uses its real disk path. Check no change to .node entity parsing, NavZone selection, viewport overlays, or save behavior.
- Run exact-HEAD solution Debug build with --no-incremental, Formats.Tests build with --no-incremental, and full harness. Report exact HEAD, SDK/runtime, commands, exit codes, warnings and all suite/skip lines. Do not edit source, fixtures, or ChatGPT-owned reports; report any defect before changing anything.
- Interactive UI acceptance is still required: CPT Dynamic, Ardea/Lowpoly Geometry, and both KapDun missing references. Do not claim DEC-17 accepted unless actually launched and clicked.

- Verification scope includes follow-up 77c41d0: manifest artifact rows must not participate in viewport hide/show statistics, file assignment, or disk row-key indexing; confirm their eye control is inert and double-click dispatches only through the manifest role.


## Grok result — DEC-47 typed manifest navigation verification (2026-12-25)
- Exact HEAD `b522606a205c1c76a2af10ee008b487574980fb6` on `gwe_projectStruct`, matching `origin/gwe_projectStruct` at measurement time. Working tree dirty only for `gwe_runtime.log` plus this evidence. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_DATA_TYPED_MANIFEST.md`. DEC-47 `1a43556` is not validation of this HEAD.
- Typed rows: first list exposes `.lrent` + `.lrentdat`; second list exposes `.lrgeo` + `.lrgeodat`. Resolution is containing-directory `File.Exists` only. Corpus 297 `.secdat`, 5010 artifact rows. Hits 98/100 dynamic and 2403/2405 geometry. Misses are only KapDun U+00E4. No `.node` fallback and no Unicode normalize.
- Double-click: resolved `.lrent` reveals the disk header; `.lrentdat` reveals and expands the real disk payload path; geometry uses `ShowGeometryFile`; Missing logs and does not fall back. `.node` parsing and NavZone entity path are unchanged.
- Defects, source not edited: `BeginPayload` logs artifact-row count as `manifest layer stems=`; `StampSectorRow` rewrites Entity labels to full `ArtifactPath` and drops `[Missing]`; eye click hides 0 scene items but still toggles the artifact glyph; synthetic keys are indexed in `_sectorRowByKey` without overwriting disk keys.
- Commands: solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Sector Data UI.
- Interactive Sector Data UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## Grok assignment — DEC-47 correction re-verification (2026-12-25)
- Pull latest `gwe_projectStruct` after the manifest UI correction commits (preserve labels/stem counts, disable viewport eye action, hide eye glyph).
- Verify exact source behavior: `[Missing]` remains visible after `StampSectorRow`; resolved rows retain just the intended artifact label; no assignment `+` appears; no eye glyph/action can affect viewport; manifest diagnostic counts stems, not doubled header/data artifacts.
- Re-run exact-HEAD solution Debug build `--no-incremental`, Formats.Tests build `--no-incremental`, and full harness. Report exact HEAD, SDK/runtime, warnings and suite/skip lines.
- Interactive UI acceptance remains separate and open; do not claim DEC-17 closed without actual clicks for CPT Dynamic, Ardea/Lowpoly Geometry and KapDun Missing rows.

- Also verify commit `1f75a65`: every Dynamic/Geometry header/data artifact retains the original zero-based ordinal from its own SECDAT list (not the flattened UI index), and details show that ordinal consistently for the header/data pair.


## Grok result — DEC-47 correction re-verification (2026-12-25)
- Exact HEAD `8315bb8d5960e976c9857aa2855d7e7aaf7fa58b` on `gwe_projectStruct`, matching `origin/gwe_projectStruct` at measurement time. Working tree dirty only for `gwe_runtime.log` plus this evidence. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_DATA_MANIFEST_CORRECTIONS.md`. Typed-manifest HEAD `b522606` is not validation of this HEAD.
- Corrections verified in source: `StampSectorRow` keeps `[Missing]` and filename labels; resolved rows keep the artifact filename; artifact rows get no assignment `+`; eye glyph is empty and eye click returns immediately for `manifest-*`; `.secdat` diagnostic logs `rows.Length / 2` stems.
- `1f75a65`: Dynamic/Geometry header and data rows keep the zero-based ordinal of their own SECDAT list. Details show that ordinal for the header/data pair. Flattened UI index remains only the synthetic row key. Corpus `pairOrdinalMismatch=0`; Lowpoly Geometry second pair is list ordinal 1 while flat indexes are 4/5.
- Corpus unchanged: 297 `.secdat`, 2505 stems, 5010 artifact rows. Hits 98/100 dynamic and 2403/2405 geometry. Misses are only KapDun U+00E4.
- Commands: solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Sector Data UI.
- Interactive Sector Data UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## Grok assignment — DEC-47 malformed manifest stem hardening (2026-12-25)
- Pull exact current `gwe_projectStruct` HEAD after `5e5b91d` and `19982e3`.
- Read-only review `ReadPayloadRows(.secdat)` and dispatch: empty, `.`, `..`, rooted/drive-qualified, slash/backslash and NUL stems must be Invalid; ensure no filesystem path is constructed/probed for invalid input, no traversal or fallback occurs, and invalid rows remain visible/non-navigable. Valid plain stems must still resolve exact `.lrent/.lrentdat` and `.lrgeo/.lrgeodat` siblings; KapDun remains Missing, not Invalid.
- Verify original stem, role, source-list ordinal and two-row-per-stem invariant are retained. Run exact-HEAD solution Debug `--no-incremental`, Formats.Tests `--no-incremental`, and full harness; report SDK/runtime, exit codes, warnings and all suite/skip lines. Do not edit source/fixtures/reports.
- Interactive UI acceptance remains unperformed unless actually launched and clicked; DEC-17 remains open.


## Grok result — DEC-47 malformed manifest stem hardening (2026-12-25)
- Exact HEAD `29e3487801520d310e860fd800537e6b316cc00d` on `gwe_projectStruct` at measurement time. After measurement, origin advanced docs-only to `80e2a25` (`2eab26f` / `80e2a25`); `MainWindow.SectorData.cs` did not change. Working tree dirty only for `gwe_runtime.log` plus this evidence. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_DATA_MANIFEST_STEMS.md`. Correction HEAD `8315bb8` is not validation of this HEAD.
- `ReadPayloadRows(.secdat)` classifies empty, `.`, `..`, rooted/drive-qualified, slash/backslash and NUL stems as Invalid before `Path.Combine` / `File.Exists`. Invalid rows keep original stem, role and list ordinal, stay visible as `[Invalid]`, and double-click returns without resolving a path. No traversal or fallback.
- Valid plain stems still resolve exact `.lrent/.lrentdat` and `.lrgeo/.lrgeodat` siblings. KapDun U+00E4 remains Missing, not Invalid. Corpus 297 `.secdat`, 2505 stems, 5010 artifact rows, `invalidRows=0`. Hits 98/100 dynamic and 2403/2405 geometry. Synthetic 13 malformed cases produced empty `ArtifactPath` and did not open parent trap files.
- Commands: solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Sector Data UI.
- Interactive Sector Data UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## Grok DEC-48 — reconcile Entity Admin project-layer source mapping (2026-12-25)
- Pull exact current gwe_projectStruct HEAD. Read docs/re/secdat/SECDAT_RUNTIME.md, docs/re/worldgraph/README.md, docs/re/node/README.md, docs/re/lrgeo/README.md, docs/re/lrgeodat/README.md, ProjectChain.cs, EntityAdminSource.cs, EntityProxyCatalog.cs, and EntityAdminView.xaml.cs.
- Resolve the conflict with retail evidence: SecDat.NodeFiles is consumed by ImportGeometryLayer and appends .lrgeo, with .lrgeodat as geometry context. Yet EntityAdminSource.Project.EnumerateLayerPaths and .secdat loading append .node and feed those files to WorldFile.Open. NODE passport independently documents .node as entity payload. Determine, with retail call-chain and corpus path evidence, how .node entity files are associated with sectors (or prove they are not the payload of the SECDAT geometry list). Inspect OriginImportName, folder rules, worldgraph/runtime traversal, loose and PAK corpus. Distinguish dynamic .lrentdat from geometry .lrgeodat; do not treat .lrgeodat as entity payload without proof.
- Produce exact counts: SECDAT second-list stems, same-folder .lrgeo/.lrgeodat, same-folder .node, cross-folder candidates, missing/duplicate/ambiguous associations, and representative CPT/Lowpoly/Ardea/SysDyn cases. Explain what Entity Admin currently reads and what Proxy Catalog currently indexes, including false-positive/false-negative impact.
- Read-only only. Do not edit source, fixtures, passports, reports, or original game files. Recommend explicit association states and the safest next implementation boundary. Exact HEAD and evidence paths required. Build/harness optional unless source is changed (do not change source).
- ChatGPT owns any code correction after the evidence is reconciled. This task is separate from original Genome diagnosis, which remains Grok's separate responsibility.


## Grok assignment — verify sector-local Entity Proxy Catalog resolution (2026-12-25)
- Pull exact current `gwe_projectStruct` HEAD after commit `0bc5f81`.
- Verify `EntityAdminSource.Project.ResolveSectorLayer`: exact same-folder sibling beside `sector.SecDatPath` must win even if another sector contains the same leaf; when local is absent, existing project-wide `Unique(leaf)` fallback remains; when fallback has 0 or >1 hits, result is null. Check both `.node` and `.lrentdat`, case-insensitive behavior, and HashSet de-duplication.
- Run a synthetic duplicate-leaf scenario or a focused test without changing production fixtures. Confirm existing loose corpus results are unchanged (local 2501, world fallback 0, missing 4, ambiguous 0, per DEC-47 report). Check the retail semantics: second SECDAT list selects `.lrgeo` geometry layer, same-stem `.node` is the entity payload; do not treat `.lrgeodat` as WorldFile entity payload.
- Run exact-HEAD solution Debug `--no-incremental`, Formats.Tests `--no-incremental`, and full harness. Report exact HEAD, SDK/runtime, exit codes, warning counts, all suite/skip lines. Read-only after test setup; do not alter source, fixtures, passports or reports.
- DEC-48 independent runtime/corpus reconciliation remains open. Interactive UI acceptance (DEC-17) remains separate and open.

## Grok result — sector-local Entity Proxy Catalog resolution (2026-12-25)
- Exact HEAD `528f6fda72c8fed388848ef1a32b7b7b989275fc` on `gwe_projectStruct`. Working tree dirty only for `gwe_runtime.log` plus this evidence. Source, fixtures, save path and original Genome/game files were not edited.
- Evidence: `docs/re/secdat/SECTOR_LOCAL_PROXY_RESOLUTION.md`. DEC-47 stem HEAD `29e3487` is not validation of this resolver.
- `ResolveSectorLayer` returns the exact same-folder sibling beside `sector.SecDatPath` even when another sector has the same leaf. If local is absent, `Unique(leaf)` remains; 0 or >1 fallback hits return null. Checked for both `.node` and `.lrentdat`, case-insensitive leaves, and HashSet de-duplication.
- Synthetic duplicate-leaf: local wins in both sectors; Unique of the duplicated leaf is null; fallback 1 hit succeeds; fallback 0 or >1 returns null. Loose corpus 297 `.secdat`: local 2501, world fallback 0, missing 4, ambiguous 0. Misses remain both KapDun U+00E4 stems. `ProjectChain.Open` catalog is 2472 local / 0 miss because those KapDun stems are outside the active project chain.
- Retail: second SECDAT list selects `.lrgeo`; geometry data file is `.lrgeodat`; same-stem `.node` is the entity payload opened later by `ReadNodes`. `.lrgeodat` / `.lrgeo` fail `WorldFile.Open`. Entity Admin / Proxy Catalog still index `.node` / `.lrentdat`.
- Commands: solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Entity Admin UI.
- Interactive UI was not run. DEC-17 is not accepted. DEC-48 remains open. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.

## Grok result — DEC-48 Entity Admin project-layer source mapping (2026-12-25)
- Exact HEAD `e4820146693780774a938f3efa9be13efd93402c`. Evidence: `docs/re/secdat/DEC48_ENTITY_ADMIN_LAYER_MAPPING.md`. Source, fixtures, existing passports and original game files were not edited.
- Retail second SECDAT list selects `.lrgeo`; geometry data file is `.lrgeodat`. Same-stem `.node` is the spatial-entity payload opened later by `ReadNodes@eCGeometrySpatialContext`. `OriginImportName` is a mesh import path, not a `.node` association.
- Loose corpus: 2405 geometry stems, same-folder `.lrgeo/.lrgeodat/.node` 2403/2403/2403, misses both KapDun U+00E4. Cross-folder `.node` 0. Unreferenced `.node` 18. All 2421 `.node` have same-stem `.lrgeo`.
- Entity Admin / Proxy Catalog currently open `.node` / `.lrentdat`. Referenced `.node` WorldFile.Open OK 2401 / fail 2. All present referenced `.lrgeo` and `.lrgeodat` fail WorldFile.Open. Switching the catalog to those files would break entity inspection.
- Safest boundary: keep `.node` / `.lrentdat` as entity payloads; label retail `.lrgeo` / `.lrgeodat` separately; do not Unicode-fold KapDun. ChatGPT owns any code correction.
- Playtest and interactive UI were not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.


## Grok assignment — verify Entity Admin parse-failure diagnostics (2026-12-25)
- Pull latest `gwe_projectStruct` HEAD after `74b66ed`, `26a60f6`, `681bbd7`.
- Read-only review: `EntityProxyCatalog.EntityFileIssues` must retain one diagnostic per failed `.node` / `.lrentdat` parse, including exact path and exception message. Successful files still increment EntityFilesRead and contribute targets; failed files increment EntityFilesFailed only. Entity Admin `BuildProxyCatalog` must expose up to 30 diagnostics via `Status.ToolTip`, clear stale tooltip before rebuild, and leave summary counts intact.
- Run exact-HEAD solution Debug `--no-incremental`, Formats.Tests `--no-incremental`, full harness. Report exact HEAD, SDK/runtime, exit codes, warnings, all suite/skip lines. Compare project corpus counts with DEC48 report: geometry `.node` WorldFile.Open 2401/2 fail; dynamic `.lrentdat` 3 fail; do not reinterpret expected parser gaps as missing siblings.
- Interactive UI acceptance remains separate; if unavailable, state not run. No source/fixture/report edits during verification. Original Genome remains separate from GWE.


## Grok assignment — verify binary signature diagnostics for rejected Entity layers (2026-12-25)
- Pull latest `gwe_projectStruct` HEAD after `f5b4835`.
- Read-only review `EntityProxyCatalog.Build`: candidate bytes are read once; successful files unchanged; failed reads report exact path, byte length, ASCII signature, at most 24 leading bytes in hex, exception type and message. Check empty/unreadable path case, files shorter than 8 bytes, and no out-of-range `Encoding.ASCII.GetString` / `Convert.ToHexString`.
- Run exact-HEAD solution Debug `--no-incremental`, Formats.Tests `--no-incremental`, full harness. Confirm DEC-48 corpus five known parse failures produce expected diagnostic families (2 unwrapped NODE; 1 StartUp property-object; 2 GENOMEDL 0x38) without opening any alternate parser. Do not edit source/fixtures/reports.
- Interactive UI acceptance remains separate and open. No source-format acceptance or retail playtest is implied.

## Grok result — Entity Admin parse-failure diagnostics (2026-12-25)
- Exact HEAD `0bd78826a82e397e75a46358e3ac6daf3fa62c29`. Evidence: `docs/re/secdat/PROXY_CATALOG_BINARY_DIAGNOSTICS.md`. Source, fixtures, existing passports and original game files were not edited.
- `EntityFileIssues` keeps one diagnostic per failed `.node` / `.lrentdat` parse, with exact path and exception message. Successful files increment `EntityFilesRead` and contribute targets; failed files increment `EntityFilesFailed` only. Synthetic catalog: read 1, failed 43, issues 43. `BuildProxyCatalog` clears `Status.ToolTip` before rebuild and shows at most 30 issues.
- `ProjectChain.Open` catalog: 2472 paths, read 2472, failed 0. DEC-48 loose referenced Open remains `.node` 2401/2 fail and `.lrentdat` 95/3 fail. Those five parser-gap files exist beside their `.secdat` and are outside the active project chain; they are not missing siblings.
- Commands: solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings; Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings; full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Formats.Tests does not cover Entity Admin UI.
- Interactive UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved. Original Genome diagnosis was not performed in this GWE chat.

## Grok result — binary signature diagnostics for rejected Entity layers (2026-12-25)
- Exact HEAD `0bd78826a82e397e75a46358e3ac6daf3fa62c29`. Evidence: `docs/re/secdat/PROXY_CATALOG_BINARY_DIAGNOSTICS.md`. Source, fixtures and reports were not edited.
- `EntityProxyCatalog.Build` reads each candidate once, then `WorldFile.Open`. Failed reads report path, byte length, ASCII signature, at most 24 leading bytes in hex, exception type and message. Empty/unreadable files use `signature=unknown` and `head=(unreadable)`. Length 1/7/8/24/25 did not throw from `Encoding.ASCII.GetString` or `Convert.ToHexString`.
- Five known DEC-48 parse failures produced the expected families without an alternate parser: 2 unwrapped NODE (`0x38` / `0x48`), 1 StartUp property-object, 2 `GENOMEDL` `0x38`. `WorldFile.Open` still rejects them as `need GENOMFLE`.
- Project catalog on `Projects.prj` currently has 0 failed entity files, so those five diagnostics appear only when the files are actually opened. Interactive UI was not run. DEC-17 is not accepted.


## Grok assignment — verify Sector Data spatial-entity manifest association (2026-12-25)
- Pull exact latest `gwe_projectStruct` HEAD after `ac5cb8a`.
- Read-only review `MainWindow.SectorData.cs`: geometry stems should show `.lrgeo` header, `.lrgeodat` data and same-stem `.node` spatial entity payload; `.node` must be described as a retail runtime association, not a third SECDAT list member. Dynamic stems remain `.lrent` + `.lrentdat` only.
- Run exact-HEAD solution Debug `--no-incremental`, Formats.Tests and full harness against configured local corpus. Compare at least the DEC-48 controls and report exact same-folder `.node` hits/misses, including KapDun Unicode missing cases; do not normalize or cross-folder fallback. Verify clicking is wired to existing `.node` payload parser and that 0x38/0x48 remain unintegrated pending DEC-22/28.
- No production source or fixture edits during verification. Interactive WPF UI should be run if available; otherwise explicitly report not run. Original Genome remains separate.


## Grok assignment — verify first template-backed Dynamic Entity writer (2026-12-25)
- Pull exact latest `gwe_projectStruct` HEAD after `a34b058`.
- Run solution Debug build `--no-incremental`, Formats.Tests build `--no-incremental`, and the full Formats.Tests harness against the configured retail corpus. Report exact HEAD, SDK/runtime, exit codes, warnings and every suite line.
- Specifically verify the new Paladin test: seed entity 1 has the same ordered class list as `Rebells_Paladin_02.tple`; `TryAppendDynamicEntityFromTemplate` succeeds; Bytes() output reopens; new name/GUID/creator stamp/property sets/string references/world position are correct; second Bytes() is byte-identical; mismatched RootEntity seed rejects with no document/table mutation.
- Read-only review of the record writer: confirm it only accepts LRENTDAT `0x40/0x53`, same ordered Property Set names, valid raw span/name index, and measured creator-stamp semantics. Check that class count and entity/raw/deleted lists remain aligned and links are copied only for the seed's existing parent. Confirm no source TPLE/game files are changed.
- If build and harness pass, try loading only a disposable copy of the generated LRENTDAT in the retail game/runtime if a safe existing test world is available; never overwrite original game data. Report clearly if game-load test is unavailable. Do not edit source, fixtures or reports during verification.
- This is constrained same-layout insertion, not yet blank `.lrentdat` creation, arbitrary TPLE serialization, UI placement or accepted in-game behavior. Keep the next task focused on a new dynamic layer shell + seed-source separation, then wire a minimal Entity Admin action.


## Grok assignment — verify empty LRENTDAT shell + external-seed Dynamic writer (2026-12-25)
- Pull exact latest `gwe_projectStruct` HEAD after `925d56e`.
- Run solution Debug build `--no-incremental`, Formats.Tests build `--no-incremental`, and full harness against the configured corpus. Report exact HEAD, SDK/runtime, exit codes, warning counts and all suite lines.
- Verify both writer paths: same-document append from Paladin seed entity 1; and `NewLrentShell(paladin)` followed by external-seed append from `(paladin,1)`. Confirm the empty shell initially has zero entities/raw records/strings; the appended shell has exactly one root record; `Bytes()` reopens; name/GUID/creator stamp/property sets/string references/world position are correct; second Bytes() is byte-identical.
- Review all guards: only `0x40/0x53` LRENTDAT seed; exact ordered Property Set names; source name index resolves against seed file table; destination name and TPLE references map into the new destination table; creator stamp only emitted when seed carries the measured flag; no parent links imported from external seed; entity/raw/deleted counts stay aligned. Confirm rejected input does not mutate destination.
- If harness passes, test a disposable generated `.lrentdat` in the retail runtime/game if safely possible. Do not overwrite any original data. Report game-load result separately from parser round-trip.
- No source/fixture/report edits during verification. UI placement is not yet implemented. Original Genome remains a separate Grok task.


## Grok assignment — verify DEC-49 bounds consistency fix (2026-12-25)
- Pull exact latest `gwe_projectStruct` HEAD after `8508196`.
- Run full solution Debug build and Formats.Tests build with `--no-incremental`, then run the full Formats.Tests harness against the configured corpus. Report exact HEAD, SDK/runtime, exit codes, warnings and all suite lines.
- Confirm new bounds assertion passes for same-file and external-seed paths, and no existing static/dynamic byte-identical round-trip checks regress.
- Read-only review only; do not modify sources, fixtures, changelog or roadmap during verification. If tests fail, report exact failing assertion/stack and wait for us to fix.
- Retail runtime load of a disposable generated `.lrentdat` remains a separate acceptance step; do not overwrite original game data.


## Grok assignment — verify DEC-49 seed-tail guards (2026-12-25)
- Pull exact latest `gwe_projectStruct` HEAD after `34b91b7`.
- Run full solution Debug build and Formats.Tests build with `--no-incremental`, then run full Formats.Tests harness against configured retail corpus. Report exact HEAD, SDK/runtime, exit codes, warnings and every suite line.
- Verify Paladin seed passes full raw class-tail reparse; mutated seed with one appended trailing byte is rejected and destination shell remains empty (zero entities/raw records/string entries). Verify all previous round-trip and bounds assertions still pass.
- Read-only review only; no source/fixture/report edits during verification. Retail game acceptance remains separate and must use disposable data only.


## Grok assignment — rerun DEC-49 after compile fix (2026-12-25)
- New exact HEAD: `cf87e848075e228f87cd990e70236713ecedfb68` (`cf87e848` adds `using System.IO;` to `WorldFile.EntityBody.cs` for `InvalidDataException`).
- Repeat solution Debug build `--no-incremental`, Formats.Tests project Debug build `--no-incremental`, then full Formats.Tests harness against configured corpus.
- Report exact HEAD, SDK/runtime, exit codes, warning counts, and all harness suite lines. Confirm Paladin seed-tail passes, mutated trailing-byte seed rejects without destination mutation, bounds assertions pass, and previous round-trip checks remain green.
- If builds/harness pass, attempt retail runtime load only on a disposable copy; report separately. Do not edit sources/fixtures/reports during verification. Original Genome remains separate.


## Next implementation gate — DEC-50 Entity Admin creation UI (blocked by DEC-49 verification)
- Do not begin implementation until Grok reports successful exact-HEAD solution Debug build, Formats.Tests build and full harness for DEC-49.
- Current `EntityAdminView` is a browser/inspector: it can browse project sectors, inspect NODE/LRENTDAT entities, browse/audit TPLE templates, resolve template chains, show selected objects in the world and copy GUIDs. It has no create/insert action.
- Current `SectorSaveService` writes scene-selected/loose objects by cloning/adopting an existing donor record. It does not call `WorldFile.TryAppendDynamicEntityFromTemplate`; therefore DEC-49 is not yet exposed to the UI.
- After DEC-49 gate passes, implement a deliberately narrow first vertical slice: choose a TPLE in Entity Admin, choose/resolve target sector `.lrentdat`, choose a verified compatible seed (can be external), enter instance name and world transform, call `NewLrentShell` only when creating a genuinely new dynamic layer, append, update sector layer manifest/links only if required by measured existing project structure, save to a disposable project copy, reopen through ProjectContext and verify the entity appears in Entity Admin and viewport.
- No donor game files may be overwritten. Do not invent missing `.lrent`/`.secdat` metadata; if a new layer requires unmeasured registration, stop and document the exact missing evidence rather than writing a guessed manifest.
- This is a planning gate only; do not distract Grok from DEC-49 verification. Original Genome remains Grok's separate task.


## Grok assignment — DEC-49 matrix fix + string-table failure investigation (2026-12-25)
- New code commits: `c3453df` writes all 16 requested world-matrix floats into the first 64 bytes at `matrixOffset` before `WriteCloneLocal` writes local matrix at `matrixOffset+64`; `c5f5e1f` upgrades the round-trip assertion to compare all 16 components.
- Pull exact latest `gwe_projectStruct` HEAD and rerun solution Debug build `--no-incremental`, Formats.Tests build `--no-incremental`, and full harness.
- Verify both same-document and empty-shell/external-seed cases retain all 16 world matrix components after Bytes()/reopen, not only X translation. Confirm local matrix remains correctly derived for roots and parented same-file seeds.
- Investigate failing `CurrentTask` string reference with evidence, not a guessed patch: log TPLE `template.StringTable` source index/value and raw payload/type for `gCScriptRoutine_PS.CurrentTask` and `LastTask`; log mapped destination indices, `prepared.PropertySets` class block bytes, destination `Table` values at those indices before Bytes(), serialized table values/offset after Bytes(), and reopened field raw index/value. Check whether property type detection selects `PatchPropertyData` string remap path and whether TPLE string indices are from the same table used by the raw PropertySetBlob. Compare all 21 source refs against decoded destination refs.
- Fix only after the stage where source value/index diverges is identified. Add a regression assertion that both CurrentTask and LastTask resolve to their expected TPLE values after reopen. Ensure string-table staging rejection is side-effect-free.
- Report exact HEAD, SDK/runtime, build exit codes/warnings, harness lines, and the two string reference diagnostics. Do not start DEC-50 until harness is clean. No retail load until harness passes; use disposable copy only. Original Genome remains separate.


## Active DEC-49 verification — supersedes previous string investigation
- Grok's reported probe confirmed all 21 TPLE string references on both append paths and all 16 world matrix components after reopen. CurrentTask/LastTask are empty in the TPLE; ZS_Guard belongs to the existing world instance. No writer change is required for this discrepancy.
- Pull latest HEAD containing `a83567a`; rerun both Debug builds --no-incremental and the complete Formats.Tests harness. Report exact HEAD and results. If green, test a disposable retail world copy; never overwrite original game data. DEC-50 remains gated on full harness success.

## Grok result — Active DEC-49 verification (2026-12-25)
- Exact HEAD `ba34d798d54d6b43cab6b7cdf766fc8c179d4ba9`. Evidence: `docs/re/lrentdat/DEC49_EXACT_HEAD.md`. Writer, tests, fixtures and original game files were not edited.
- After `a83567a` this HEAD contains only docs commits `f03964e` / `49f3120` / `ba34d79`. Source and Formats.Tests match `a83567a`.
- Solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`.
- Disposable copy `%TEMP%\gwe-dec49-retail-copy`: same-document and empty-shell appends reopened with requested name/GUID, all 16 world-matrix components, and TPLE-empty CurrentTask/LastTask. Original Data Paladin `.lrentdat` and TPLE hashes were unchanged. Loose game Paladin `.lrentdat` is absent. Gothic 3 was not launched.
- WPF / Save world still do not call `TryAppendDynamicEntityFromTemplate` or `NewLrentShell`. DEC-50 was not started.

## Grok result — Sector Data spatial-entity manifest association (2026-12-25)
- Exact HEAD `ba34d798d54d6b43cab6b7cdf766fc8c179d4ba9`. Evidence: `docs/re/secdat/SECTOR_DATA_SPATIAL_ENTITY.md`. `MainWindow.SectorData.cs` was not edited. Last source commit remains `ac5cb8a`.
- Geometry stems emit `.lrgeo` header, `.lrgeodat` data and same-stem `.node` with role `Spatial entity payload`. Tooltip: `Retail same-stem spatial entity association`. Dynamic stems remain `.lrent` + `.lrentdat` only.
- Loose 297 `.secdat`: geometry same-folder `.node` 2403/2. Misses are both KapDun U+00E4 stems; folder siblings keep U+005F or U+0434 and are not substituted. Dynamic same-stem `.node` 0/100.
- Double-click of an existing `.node` artifact reveals the file and expands payload through `ReadPayloadRows`. `0x1E` uses `UnwrappedNodeFile.Read`; other `.node` files use `WorldFile.Open`. Seven `0x38`/`0x48` files still fail `need GENOMFLE`. `UnwrappedNode3848File` is not dispatched.
- Interactive WPF UI was not run. DEC-17 is not accepted. DEC-28 remains unresolved.


## DEC-50 — viewport-first Dynamic placement (supersedes Entity Admin wizard plan)
- User-facing workflow must be simple and viewport-centered. Do not make the user manually select a seed record, raw `.lrentdat` file, GUID, or internal string-table details.
- Entity Admin remains the searchable TPLE/entity catalogue and advanced inspector. User selects a template there (or via viewport Create menu), then invokes Place/Create in Viewport.
- First usable interaction: choose TPLE -> enter placement mode -> show preview/ghost if an existing preview asset can be resolved -> click a point in the viewport -> adjust with existing transform gizmo -> commit. Name may default from template with optional rename; GUID is generated automatically.
- Editor internally resolves active project/sector and target Dynamic layer from placement position, selects a compatible measured seed, calls the DEC-49 writer, updates the in-memory scene/catalog and persists through the existing save path. Seed selection and writer calls are implementation details, never user steps.
- Initial scope: placement into an existing sector Dynamic layer. If no Dynamic layer exists, do not ask user to manufacture metadata; only create/register one if the `.lrent`/`.secdat` pattern is proven from existing project files. Otherwise give a clear actionable message and record the missing format evidence.
- Keep the first vertical slice small: template selection, viewport placement, automatic GUID/name, save/reopen verification. Avoid building a multi-field technical creation wizard.
- Preserve original game data; all write tests use a disposable project copy. Grok continues independent Sector Data/runtime verification. Original Genome remains separate.


## DEC-50 — RMB Create Entity workflow (user's clarified interaction)
- Viewport RMB context menu must expose `Create Entity` with two choices: `Dynamic` and `Static`.
- `Dynamic` means the first implementation creates NPCs directly; do not ask the user to separately classify an entity as NPC. Since the user still needs to choose which NPC, Dynamic opens a filtered NPC TPLE chooser (templates whose parsed entity header/property sets identify `gCNPC_PS`), then enters viewport placement mode.
- After NPC TPLE selection, create a preview/ghost in front of the active camera. User moves it to the desired location by viewport interaction and confirms placement; existing gizmo is used for later transform adjustment. The editor generates instance name/GUID and resolves sector, Dynamic layer and compatible seed internally.
- `Static` is a separate branch for static mesh/entity placement; do not route it through the Dynamic writer. It can be implemented after the first NPC path if necessary, but keep the context menu branch visible as the intended workflow.
- No technical seed/raw-file/GUID workflow exposed to user. Existing Entity Admin remains catalogue/inspector; it may host the filtered NPC template chooser but must not be a required technical wizard.
- First vertical slice: RMB -> Create Entity -> Dynamic -> choose NPC template -> preview in front of camera -> place -> save/reopen. Target existing Dynamic layer first. Never invent new layer registration; prove `.lrent`/`.secdat` metadata from measured project data before creating a new layer.
- All persistence tests use disposable project copies. Grok continues Sector Data/runtime verification independently.

## DEC-51 — One-click Diego NPC creation (Grok owns game-data investigation; 2026-12-25)

### User-visible acceptance goal
- The user presses ONE button in GWE (e.g. toolbar/context action "Create Diego"). No TPLE browsing, seed selection, GUID entry, FreePoint selection, Property Set editing, sector/layer selection, or manual file editing.
- GWE creates a NEW Diego instance in the currently open TEST project/world, with a unique instance GUID and a valid initial world transform. It must not overwrite or mutate the original Diego/game files.
- The created NPC must have the complete, correct NPC Property Set chain and any required runtime links/metadata. Determine whether a FreePoint is required for startup/spawn; if required, create a new compatible FreePoint instance and link Diego using the exact mechanism proven from retail game files. Do not assume a guessed relation.
- Save using original Gothic 3 formats; close/reopen the project and confirm both NPC and FreePoint/link are preserved. Final acceptance is loading the disposable world in Gothic 3 and observing the new Diego at the intended location. A model visible in viewport or a successful byte round-trip alone is not acceptance.

### Grok — required local research and prototype
1. On local game installation, locate the canonical Diego TPLE/template chain and at least one known-good Diego instance in retail world data. Record exact paths, GUIDs, ordered Property Sets, parent/base template references, creator/template identity, transform and relevant raw record offsets.
2. Trace the full base Property Set inheritance and identify the complete minimum runtime NPC class set. Compare with at least two other known-good NPCs to separate generic NPC requirements from Diego-specific data. gCNPC_PS alone is not sufficient proof.
3. Find Diego's current spawn/start behavior and determine whether a FreePoint is mandatory. Inspect actual FreePoint TPLE and instance records, NPC fields/links, GUID references, parent/owner/sector data, and relevant layer/sector metadata. Establish exact direction/cardinality of the relation from real bytes and in-game evidence.
4. Identify a safe test world/project copy and a spawn location. Do not edit retail source files. Preserve backups and record hashes before/after.
5. Produce a small reproducible prototype that clones/adapts the measured Diego template/instance and required FreePoint using DEC-49 writer or a clearly documented extension. Ensure fresh GUIDs, remap all internal GUID/string references, and do not duplicate creator IDs or instance IDs.
6. Build/save/reopen and validate with existing harness plus targeted assertions for full class order, critical property values, GUID uniqueness, FreePoint link integrity, sector/layer registration and transforms.
7. Launch Gothic 3 with the disposable test world and verify the new Diego actually spawns/loads. Record logs/screenshots and exact steps. If full runtime launch is unavailable, state that explicitly and do not claim game acceptance.

### Deliverables
- Findings report with exact source files and measured evidence for Diego TPLE, base chain, NPC Property Sets, FreePoint TPLE/instance and link mechanism.
- Minimal prototype/commits on gwe_projectStruct, or a precise blocker if the format cannot yet be safely written.
- One-click integration contract: what single UI action calls, what files are changed, where it places the NPC, how it creates/links FreePoint, and how it can be undone.
- Tests proving save/reopen and runtime spawn where possible.

### Scope and coordination
- Grok has local game/content access and owns this research/runtime prototype. Continue Sector Data verification in parallel only if it does not delay DEC-51.
- Assistant integrates the one-button GWE UI after Grok supplies the measured data contract/prototype API. Do not create a speculative UI-only stub that claims to create a valid NPC.
- User's only required action for the first acceptance flow is one button press; default location is in front of active camera or the chosen safe test-world spawn point.
- Original Genome diagnosis remains Grok's separate task. Keep all work focused on GWE and original Gothic 3 file formats.

## Grok result — DEC-51 Diego NPC creation (2026-12-25)
- Exact HEAD `e8380ca0a1567fc180c54ab8595d9cfd4685866d`. Evidence: `docs/re/entity_factory/DEC51_DIEGO_NPC.md`. Production writer, Formats.Tests, WPF UI, save path and original game files were not edited.
- Solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, eight passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`.
- Canonical Diego TPLE `Vier_Freunde_Diego.tple` has no RefTemplate and 16 ordered NPC Property Sets. Known-good instance is SysDyn entity 363. Gorn/Milten/Lester/Paladin/Goblin share the same 16-set list.
- Retail Diego WorkingPoint resolves to SysDyn Stand FreePoint. Link direction is NPC `bCPropertyID` -> FreePoint GUID. Census npc=10279 wpResolved=2481 wpUnresolved=7757 wpTemplateDefault=4992, so FreePoint is not proven mandatory for spawn.
- TEMP prototype on a copy of `testLevel_DEC23` `testLevel01.lrentdat` appended Diego, Stand, Head and Body, then remapped Working/Relaxing/Sleeping IDs to the new FreePoint. Reopen kept class order, stamps, transforms and the remapped link. Source hashes were unchanged.
- Current DEC-49 writer still leaves TPLE WorkingPoint defaults and does not write parent links or Head/Body Owner proxies. Gothic 3 was not launched. DEC-50 UI was not started.

## DEC-52 — Production Diego factory API (next Grok task; 2026-12-25)

### Goal
- Convert the measured DEC-51 TEMP prototype into a tested production Formats API, without adding UI. The UI remains ChatGPT's responsibility after the API contract is stable.
- One factory operation must create a complete Diego bundle in an existing Dynamic layer: Diego NPC + Stand FreePoint + Head + Body, with fresh unique GUIDs, complete parent/Owner relations, and all NPC navigation PropertyID references remapped to the new Stand.
- Never modify retail source files. Work only on disposable project copies.

### Required implementation
1. Add a narrowly scoped factory API (e.g. `TryCreateDiegoBundle`) using measured original TPLE/seed data and DEC-49 append path. Keep the public contract simple: destination file, source catalog/data provider, requested world transform; return created entity IDs/GUIDs and diagnostics.
2. Extend writer support for PropertyID remapping in a type-aware way. For Diego's gCNavigation_PS, remap WorkingPoint, RelaxingPoint, SleepingPoint and arrays using exact measured 16-byte PropertyID layout. Do not blanket-replace arbitrary 16-byte sequences.
3. Create Stand using measured 2-set TPLE and compatible seed. Remap Diego navigation references to the fresh Stand GUID. Preserve measured tails and string-table references.
4. Create Head_Diego and Body_Out_Novice_02. Add parent relations to Diego and set Head/Body `gCInteraction_PS.Owner` to Diego's fresh GUID using exact measured proxy representation. Ensure entity parent links and local/world transforms are correct.
5. Ensure creation is atomic: on any failure destination remains byte-for-byte unchanged. Provide snapshot/rollback or stage all output in memory before commit. Generate all GUIDs once per operation and reject collisions against destination and bundle.
6. Expose a single factory API suitable for later one-button UI. Do not require the user to select seeds, TPLEs, FreePoint or child objects.

### Tests and proof
- Add permanent Formats.Tests for complete bundle, 4 fresh unique GUIDs, expected creator stamps, all 16 NPC classes and 2 FreePoint classes, Diego Working/Relaxing/Sleeping links resolve to the new Stand, Head/Body parent and Owner resolve to Diego, all transforms persist after Bytes()/reopen, source/destination seed files unchanged, and failed operation is atomic.
- Test in a disposable copy of `testLevel_DEC23` using its existing registered Dynamic layer. Do not invent `.lrent`/`.secdat` metadata.
- Build full solution and Formats.Tests with `--no-incremental`; run full harness and report exact HEAD, SDK/runtime, warnings, all suite lines.
- Then run Gothic 3 against disposable world copy and verify spawned Diego. If the editor/game pipeline cannot yet load it, identify exact blocker and do not claim runtime success.

### Evidence references
- `docs/re/entity_factory/DEC51_DIEGO_NPC.md` is the measured source of truth. It documents exact TPLE paths, class order, seed IDs, GUID fields, FreePoint link direction, test world, temp prototype and known writer gaps.
- Critical measured relation: NPC gCNavigation_PS PropertyID -> FreePoint GUID; FreePoint does not store NPC GUID. Retail Diego has Head/Body child records whose Owner proxies target Diego.
- FreePoint is not proven mandatory for spawn in general, but Diego's actual WorkingPoint resolves to a Stand. For the one-click Diego bundle create and link a new Stand as measured.

### Coordination
- Grok owns this production Formats API, tests and local Gothic 3 runtime verification. Do not add WPF button/UI.
- ChatGPT owns later one-button UI: one click creates the full bundle at a default transform in front of active camera / test spawn. User must not manually choose internal records.
- Continue other work only if it does not delay DEC-52. Original Genome remains a separate Grok task.

## Grok result — DEC-52 Production Diego factory API (2026-12-25)
- Exact HEAD измерения `a8f3486c45dfcf6e6c18a9a6ffbeb7473abf1814`. Evidence: `docs/re/entity_factory/DEC52_DIEGO_FACTORY.md`. WPF UI, Save world и original game files не редактировались.
- Solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, nine passed suite lines, zero skips. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`.
- Добавлен `TryCreateDiegoBundle`: один вызов создаёт Diego, Stand, Head и Body в существующем Dynamic layer, с fresh GUID, creator stamps, type-aware navigation PropertyID remap, Head/Body parent/Owner и atomic failure.
- Permanent Formats.Tests прошли на disposable copy `testLevel_DEC23`. Source hashes неизменны. Новые `.lrent`/`.secdat` metadata не создавались.
- Gothic 3 не запускался. Live `D:\Gothic 3\Data\Projects_compiled` не заменялся. Runtime spawn не заявляется. DEC-50 UI не начинался.

## Grok result — DEC-52 Gothic 3 runtime spawn (2026-12-25)
- Disposable мир `D:\Data\testLevel_DEC52` собран через `TryCreateDiegoBundle`. `testLevel01.lrentdat` 21215 байт, SHA-256 `000119EF345177F70BC362F65E1173C3402C0A789111680480147F01EA5A6B20`. Diego `-1400,0,50`, Stand `-1400,0,40`. Source `D:\Data\testLevel` и `D:\Data\testLevel_DEC23` не менялись.
- Этот чат live game data не перезаписывал. Пользователь скопировал `Projects_compiled` сам. После копирования game `testLevel01.lrentdat` совпал с DEC52 copy. Игровой `New_Landscape_Cell_00.xcmsh` остался 8734 байта.
- Пользователь прислал скриншот Gothic 3 с NPC «Диего» и подтвердил, что со спавном порядок. Runtime spawn Diego принят. DEC-50 UI не начинался.


## DEC-53 — one-click Create Diego UI integration (2026-12-25)
- Added viewport RMB `Create Entity -> Dynamic -> Diego (NPC)` command calling the production `WorldFile.TryCreateDiegoBundle` API. This is a one-click action; no second confirmation dialog.
- Handler requires an open original project, configured game Data root and exactly one existing SysDyn `.lrentdat` under the project's world directory. It refuses ambiguous/missing targets and does not invent `.lrent`/`.secdat` metadata.
- Before writing it creates a timestamped byte-for-byte backup beside the destination layer. Uses camera target + 25 world units as initial placement; factory creates Diego + Stand + Head + Body. `Static` menu branch is visible but disabled until a separate measured static factory exists.
- After creation, current scene source index is invalidated and user is told to reopen project to refresh viewport. UI compile/runtime validation is still required; no claim that this code has been built locally.
- Verify `_saveDataFolder` points at the loose game `Data` directory (not `Projects_compiled`) and `_openWorldDir` resolves to the currently opened disposable project's world directory. Never run this against the retail game world.


## DEC-54 — choose registered sector Dynamic destination for Create Diego
- Replaced hard-coded `SysDyn*` folder scan with `ProjectChain`/`.wrldatasc`/`.secdat` enumeration. The Create Diego action now offers a picker of enabled sectors and their registered `.lrentdat` entries, resolving each path against the active world's directory and refusing unresolved/ambiguous entries.
- Destination selection is user-visible; storage file is chosen only from sector-registered Dynamic entries. Placement transform remains independent and uses camera target +25 units.
- Before writing, the selected `.lrentdat` receives a timestamped byte-for-byte backup. Retail Data remains read-only. Reopen project to refresh viewport.
- Still requires local Debug build and WPF interaction test. Do not claim compiled until verified. Follow-up: select placement point in viewport and validate that the factory's requested world transform is respected; then refresh the in-memory scene rather than requiring reopen.


## DEC-55 — camera-relative initial spawn and destination path safety
- Create Diego now computes initial translation 25 world units along normalized camera view direction (`GetEye()` toward `Target`) rather than adding a fixed world-X offset.
- Registered Dynamic destination resolution is constrained to the active world's canonical directory. Direct paths escaping the world root are rejected; leaf-name fallback is accepted only when exactly one matching file exists inside that root.
- Build/runtime verification remains pending; do not ask user to test until local WPF build succeeds.

## Grok result — DEC-53/54/55 Create Diego UI verification (2026-12-25)
- Exact HEAD `0fabc1253d4b47f7dcb6ebecd20e512a993a616e`. Evidence: `docs/re/entity_factory/DEC55_CREATE_DIEGO_UI.md`. ChatGPT UI source не редактировался.
- Solution Debug `--no-incremental` exit 1, 1 error, 66 warnings. `MainWindow.Diego.cs(118,19)` CS0103: `MeshViewport` недоступен без `using GenomeWorldEditor.Dx11.Rendering`. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, nine passed suite lines. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`.
- `_saveDataFolder` сейчас `D:\Gothic 3\Data`. Factory catalog с этим root не находит measured TPLE и Paladin seed. Те же sources есть под `D:\Data\Data`.
- Disposable `testLevel_DEC52` `.secdat` хранит Dynamic stems без `.lrentdat`. `FindDiegoTargets` требует suffix `.lrentdat` и на этой копии даст 0 destinations.
- Camera Target — render Z-up: X east, Y north, Z up. UI пишет `spawn.Y/Z` в file Y/Z без inverse Y/Z swap. Spawn 25 units = 25 cm от eye.
- Interactive WPF не запускался. Пользователя просить тест нельзя, пока WPF Debug не соберётся.


## DEC-56 — Grok re-verification after UI fixes
- Grok's DEC55 report identified four blockers: missing Rendering using (CS0103), `.secdat` LRENT stems without extension, wrong configured Data root vs actual resolver root, and render/file Y-Z coordinate swap. ChatGPT committed fixes in `MainWindow.Diego.cs` at `088221d24f815b61fc890abf683c23de1ab5df21`.
- Fixes: import `GenomeWorldEditor.Dx11.Rendering`; append `.lrentdat` to registered stems before resolving; resolve factory Data root only from configured folder or indexed resolver roots that contain every measured TPLE and Paladin seed; swap render Y/Z into file matrix.
- Grok must now run full Debug solution `--no-incremental`, Formats.Tests and full harness on exact current HEAD; inspect DataRoot selection and registered target list on disposable `testLevel_DEC52`; verify camera transform in file coordinates; then run UI action only on disposable copy and validate save/reopen. No user test request until build and disposable write pass.
- Report exact HEAD, commands, exit codes, warnings/errors, selected DataRoot, resolved sector/layer path and test results. Never edit retail game files.

## Grok result — DEC-56 Create Diego UI re-verification (2026-12-25)
- Exact HEAD `461c7615c396d42d0304d69f28aa1ee797ac914a`. Evidence: `docs/re/entity_factory/DEC56_CREATE_DIEGO_UI.md`. ChatGPT UI source не редактировался.
- Solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, nine passed suite lines. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`.
- Selected DataRoot `D:\Data\Data`. `savedata=D:\Gothic 3\Data` не содержит factory TPLE/Paladin sources и пропускается.
- Disposable `testLevel_DEC52`: stems без `.lrentdat` резолвятся в два registered layers, SysDyn 420918 и testLevel01 21215.
- Camera spawn пишет file `spawn.X,spawn.Z,spawn.Y`. Probe roundtrip `FileToRender` совпал. UI write на `D:\Data\testLevel_DEC56` создал Diego+Stand+Head+Body в `testLevel01`; reopen сохранил 4 entities. Game files не менялись.
- Gothic 3 после UI create не запускался.

## Grok result — Diego head FXA FileInfo (2026-12-26)
- User request: editor-created Diego is listed but not visible and gizmo cannot operate. Exact starting HEAD `a4d8dc81b309d388e12f4374c955dc206287000c`. Evidence: `docs/re/xact/DIEGO_HEAD_FILEINFO.md`. ChatGPT UI не редактировался.
- Cause: `G3_Head_Hero_Diego_01.xact` and `G3_Head_Hero_Diego_Animated_01.xact` store a short FXA section 16 size. Walkers desynced, head mesh did not load, scene kept Body only.
- Fix: `FxaSectionWalk` measures FileInfo strings; `XactParser` and `XactActor` use that end for section 16.
- Solution Debug `--no-incremental` exit 0, 0 errors, 90 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, ten passed suite lines. Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`.
- Diego head parser: 2 submesh, 3920 verts. `XactActor.Read` Success 387/387. DEC56 scene probe: items=10, skipped=2, Head_Diego and Body placed. Interactive WPF click не выполнялся.
- Game files and `D:\Data\testLevel` не менялись.

## Grok result — Diego entity delete (2026-12-26)
- User request: leftover Diego cannot be removed from Sector Data or the world, so a new Diego cannot be inserted cleanly. Starting HEAD `d64470ac0128aa4740a7d17b4619888fb4ef5f42`.
- Cause: scene Delete/X and Save world drop only scene-removed GUIDs. Diego skeleton and Stand are not scene items. After Head/Body save, DEC56 `testLevel01.lrentdat` still held leftover Diego `1BA65CC479B8B24BBFB6DCF7C6E1F394` plus two later bundles; file size 40223 SHA `F2A26A3388CD87155830A04BE81FC3CEFBAD0083EC28F7D75BEC6D1218434A53`.
- Fix: `WorldFile.TryDeleteEntityBundle` cascades NPC + Head/Body + unique Stand. Sector Data **Delete entity** writes the file immediately. Scene Delete also marks meshless bundle GUIDs for Save world.
- Evidence: `docs/re/lrentdat/ENTITY_DELETE.md`. `D:\Data\testLevel` and live DEC56 were not written by the harness.
- Solution Debug `--no-incremental` exit 0, 0 errors, 92 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, eleven passed suite lines including `Diego entity delete tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`.
- Interactive WPF Delete entity click не выполнялся. Protected hashes unchanged: testLevel/DEC23 8636, DEC52 21215, DEC56 40223, game mesh 8734.

## Grok result — Diego Sector Data refresh (2026-12-26)
- User request: after delete Sector Data kept an `empty` row; create/delete did not refresh the list; after world reopen Diego remained and the marker became the parent `.lrentdat`. Starting HEAD `8c82bc7fc7dc2f2c329583177a3b548638bcc77c`.
- Cause: empty `.lrentdat` used a synthetic `(empty)` child; Create Diego did not reread Sector Data; project open kept `_payloadCache`; scene Delete waited for Save world. Reference DEC23 empty layer is 0 entities.
- Fix: no `(empty)` row for an empty `.lrentdat`; create/delete refresh and reveal the layer; project open clears the payload cache; Create Diego reopens the current project; scene Delete writes the bundle immediately.
- Evidence: `docs/re/lrentdat/ENTITY_DELETE.md`. TEMP DEC23 copy: create scene items=10, delete ents=0 and scene items=8. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, eleven passed suite lines including `Diego entity delete tests passed.`
- Interactive WPF create/delete click не выполнялся.

## Grok result — Human NPC dress factory (2026-12-26)
- User request: the next NPC must not be template Diego. It must be a new NPC from scratch, with visual assignment of body, head, weapon and inventory, done as first-time Gothic 3 modding. Starting HEAD `9049422cdecbb02554be07365cb35004281e97c9`.
- Measured retail human NPC: skeleton + Head + Body. Weapon and inventory are `gCInventory_PS` TreasureSet names, not child item meshes. MASTERHUMAN layout has no measured world seed, so the writable class skeleton is `Outlaws_OutNovice_01.tple`.
- Fix: `TryCreateHumanNpcBundle` writes a named NPC with chosen Head/Body TPLEs and TreasureSet1..5. Viewport **Create Entity → Dynamic → New NPC...** opens the dress dialog, refreshes Sector Data, and reopens the project.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. TEMP DEC23 copy created `Marek` with Head01 / Paladin visual / Out_1H / Out_Novice, reopen ents=4, delete ents=0. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the dressed NPC were not run.

## Grok result — Human NPC card paper-doll form (2026-12-26)
- User request: reject the listing NPC creator. Listings showed unreadable white text, and the listing mechanism was not wanted. The form must be a card paper-doll: appearance silhouette for body/head/hair, center equipment slots, chest inventory, card pickers, and `-` quantity `+` under each visual. Starting HEAD `657cbb254dcc6b27e4edce23fece181bf9ae62d6`.
- Cause of the rejected listings: ComboBox/ListBox dress dialog. The replacement form uses buttons, cards, and a search TextBox with `UiTheme` contrast. No ComboBox/ListBox remains on that form.
- Fix: `NpcCreatorWindow` paper-doll, `NpcCardPickerWindow` card picker, `WriteCardInventory` Rest slots/stacks, optional hair child. Viewport **Create Entity → Dynamic → New NPC...** still refreshes Sector Data and reopens the project.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. TEMP DEC23 copy created `CardMarek` with hair/equipment/gold 20, reopen ents=5, Rest 1120, delete ents=0. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the card NPC were not run.

## Grok result — Human NPC slave paper-doll form (2026-12-26)
- User request: draw a regular slave on the new form; make body, wrists, head, neck and face clickable; replace those parts live when the visual changes; add left/right weapon cards, a left shield card that clears the left weapon, and a ranged card; fix banana/missing icons; draw quantity only in the chest; stop the inventory fill from looking like a full Data rescan. Starting HEAD `a70ae29bc3dd8b9a7640adeffa03916061c39f57`.
- Cause of bananas: item visual took the first `.xcmsh`, and many TPLEs store the banana placeholder first. Cause of the rescan feel: New NPC reloaded the dress catalog and scanned all Templates TPLEs, and the chest picker rastered every item card.
- Fix: slave defaults, clickable doll parts, live rasters, side cards, shield exclusivity, ranged slot 7/8, banana-skipping visual pick, icon-first lazy card previews, catalog cache, GUID-name scan limited to `Templates\Items\Items`.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. TEMP DEC23 copy created `CardMarek` with slave body/head, hair, shield and bow, reopen ents=5, Rest 1206, delete ents=0. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the slave NPC were not run.

## Grok result — Human NPC slave form corrections (2026-12-26)
- User request: chest `-`/`+` immediately under icons; remove Add item; swap left and right weapon/shield icons; draw the NPC full-height and clearly from the front without head/body gaps; remove Wrist L/R; remove icon captions and draw a pictogram only on an empty slot; remove `It_Perk` skills from the chest; fix helmets that showed as turbans; raster weapons and shields vertical and facing the viewer. Starting HEAD `b28eb6c5d62f59b531f23f9242ef94f74fa864c6`.
- Cause of turban helmets: catalog scoring missed `Helm` versus `Helmet`, so many cards kept the first mesh `G3_Armor_Helm_Orient_04.xcmsh`. Horn, LightHorn and LightMerc name a different `ResourceFileName`. Leather, Merc and Guard TPLEs themselves still name Orient_04.
- Fix: skill filter, ResourceFileName preference, front card raster after Z-up conversion, one seated body+head+hair doll, swapped hand columns, chest quantity under icons, empty-slot pictograms.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. Catalog items 743, perk 0, Horn visual Myrtana_06. Front composite hair seated at Z 167.9..190.5. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 98 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.

## Grok result — Human NPC slave form 02:59 corrections (2026-12-26)
- User request: flip ring/hair/beard/helmet rasters 180 vertically; rotate bows and crossbows 90 degrees toward the viewer; clear the other hand and shield when a two-handed weapon is chosen; enlarge the NPC; restore icon captions only outside the doll and strictly under the icon, excluding armor, hair, helmets and beards; make beard selectable; use forehead/chin/crown as the hair/beard/helmet pictograms with a more transparent orange wash; caption chest icons under the icons. Starting HEAD `f03cc9db3e3a578ac83e390779fd2fc11f2e108d`. After origin advanced, verification HEAD `cafd243f93c8ff8a8f69dceb8bb8ffddb953ad36`.
- Cause of the missing beard: the form had no beard catalog, picker or head hit. Cause of flat bows: card raster used yaw `PI/2` pitch `0`, which shows a bow edge-on.
- Fix: vertical flip of ring/hair/beard/helmet rasters, ranged pitch `PI/2`, 2H exclusivity, 360x640 doll, captions under outside icons, beard catalog/write slot 4, head-region hits with wash alpha 56.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. Catalog heads 459, bodies 66, hairs 299, beards 421, items 743. TEMP DEC23 copy created `CardMarek` with hair and beard, reopen ents=6, delete ents=0. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.

## Grok result — Human NPC slave form 03:29 corrections (2026-12-26)
- User request: draw beards, hair and helmets as Mesh Admin shows the mesh, then flip 180 vertically; make forehead, chin and crown highlights follow those contours; make the central face the head-choice pictogram; draw a chosen helmet on the NPC preview and not in the scene; tilt rings 45 degrees vertically away from the viewer; move sector choice after the NPC name; enlarge the NPC with the freed space; stretch weapon and shield icons with the body preview length; redraw the chest as a wallet on the right instead of the ring, and stack amulet, ring and ring vertically; remove checkerboards and keep the gray background. Starting HEAD `f8f6a53c8c6dd0c9b717fd000f18dbe834e6b11b`.
- Cause of the facial card view: card rasters Z-up-converted `.xcmsh` and used front yaw `PI/2`. Mesh Admin loads `.xcmsh` without that Z-up and uses camera yaw `0.6` pitch `0.4`.
- Fix: facial cards skip Z-up, use Mesh Admin yaw/pitch, then flip vertically. Rings raster at pitch `+PI/4`. Head hits are silhouette contours. Helmet seats on `Slot_Helmet` for the doll only. Destination moved onto the name row. Doll `450x800`. Wallet on the right. Jewelry stacked on the left. Gray raster background kept.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. Slave head `Slot_Helmet` node 88. Seated helmet Z `167.3..211.2`. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.

## Grok result — Human NPC icon captions on one line (2026-12-26)
- User request: icon captions must fit on one line, with no wrapping. Starting HEAD `f592334497fe10730ab9406878e3cb2c6b29d9aa`.
- Cause: captions used `TextWrapping.Wrap` in widths 104 to 144, so long names such as `It_Weapon_Ranged_Bow_Army_Composite_01` broke onto a second line.
- Fix: captions use `NoWrap` and width 240. Side columns, jewelry space, inventory stacks and picker cards were widened to hold that line.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. Measured Segoe UI 11 width of that bow name is 233 px.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings.
- Interactive WPF New NPC click was not run.

## Grok result — Human NPC slave form 03:51 corrections (2026-12-26)
- User request: make sectors a dropdown immediately after the NPC name; shrink the window and stop icon overlap; restore the previous icon render and draw cards as Static Entity creation, 180 degrees vertically; stop main-form scrolling and keep one height; draw helmets as NPCs wear them; move the amulet below the neck and rings onto the wrists; return the chest to its previous place; move weapons and shield onto the former ring, amulet and chest pictogram places and shrink the width; remove face highlight and put helmet, beard and hair pictograms above the NPC; review heads because many were identical and female heads were missing. Starting HEAD `5e64aa0`.
- Cause of identical heads: skin variants `_S00` to `_S29` share one FXA, so the catalog listed the same mesh many times. The only retail female head mesh is `G3_Head_Hero_Babe_01.FXA`. Fat and slave head templates sat outside the old glob.
- Fix: ComboBox after the name. Window `1280x900` with fixed height and no main ScrollViewer. Weapons and shield on the doll sides. Chest back in inventory. Jewelry on neck and wrists. Top helmet, beard and hair cards. Card yaw `CardYaw + PI` with the previous Z-up, pitch and flipY rules. Helmet seats on `Slot_Helmet` and hides hair on the doll. Head catalog keeps one template per visual and includes Babe, fat and slave heads. Measured unique heads 59.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.

## Grok result — Human NPC slave form 04:10 corrections (2026-12-26)
- User request: move the amulet a bit higher toward the neck and keep rings on the wrists; draw helmets, hair and beards at 45 degrees away from the viewer and 180 degrees vertically, because they currently look top-down; draw rings at 45 degrees away from the viewer, forward; in the chest draw quantity under each icon, let a single pick only mark the icon, and let Done fill inventory from those quantities; make the sector list the same style as the application. Starting HEAD `5dd0158`.
- Fix: amulet at `DollTop + 136`. Rings stay at `DollTop + 332`. Facial cards use yaw `CardYaw + PI`, pitch `PI/4`, `flipY`. Rings use yaw `CardYaw`, pitch `PI/4`, no flip. Chest picker marks cards, shows `- count +`, and Done writes the marked amounts into inventory. Sector ComboBox uses Chrome* templates.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. `D:\Data\testLevel` unchanged.
- WPF Debug to `%TEMP%\gwe-0410` exit 0, 0 errors, 54 warnings. Solution Debug `--no-incremental` into `bin\Debug` failed because GWE and Visual Studio locked the output. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.

## Grok result — Human NPC slave form 18:23 corrections (2026-12-26)
- User request: draw helmets, beards and hair like Create Static Entity; keep inventory cards one size in five columns; draw armor as worn armor rather than packets and review the other card visuals; include arrows and crossbow bolts; caption every card; shrink the search row and put a ListView filter to its right with Weapon 1H, Weapon 2H, Ranged Weapon, Staff, Magic Spells, Armor, Helmets, Shields, Food & Drink, Potions, Keys, Documents, Trophy, Amulets, Rings, Other. Starting HEAD `5c486e8`.
- Cause of the facial card view: card rasters still used a different camera from Create Static Entity. Cause of packet armor cards: armor TPLEs name `G3_Item_Packet_01.xcmsh`. Cause of missing ammo in the old chest Weapons list: that filter used UseType 5 and 6 only.
- Fix: facial cards skip extra Z-up and use Static Entity yaw `0.6+PI` pitch `0.4`. Cards are width 236 in five columns and always captioned. Armor visuals map to the worn body FXA by name first. Ranged Weapon includes UseType 4 and 7. Search is 220 wide, with a ListView of the sixteen categories. Empty spell visuals use the scroll mesh. `Fist` and `TrollFist` still have no visual.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. Catalog items 743. Leather armor `G3_Hero_Body_RebBandit.FXA`. Peasant armor `G3_Hero_Body_Peasant.FXA`. Thorald armor `G3_Hero_Body_FatSmith.fxa`. Swamp packet stays a packet. `D:\Data\testLevel` unchanged. DEC56 hash changed because the user saved that world at 18:35:29.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`
- `ListSectorFiles` was made an instance method so the existing Sector Data visibility check compiles.
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.

## Grok result — Human NPC slave form 19:12 corrections (2026-12-26)
- User request: after choosing a beard, helmet or hair, draw it directly on the head, seated the way it sits in the scene, because the helmet was rotated 90 degrees horizontally toward the viewer; in the hair and beard card menus, draw the head so the style is visible as it will look on the head. Starting HEAD `8278eee`.
- Cause of the sideways helmet: the doll loaded facial `.xcmsh` meshes with the extra Z-up conversion, then applied the file-space slot matrix. Scene import loads those compiled meshes without that extra Z-up.
- Fix: doll and compact helmet, hair and beard slots load facial meshes without extra Z-up and seat them on `Slot_Helmet`, `Slot_Hair` or `Slot_Beard`. Hair and beard picker cards draw the current head with the seated style. Helmet picker cards stay loose Static Entity rasters. Hair stays hidden on the doll while a helmet is selected. The helmet still seats on the preview only.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. Slave head `Slot_Helmet` node 88. `D:\Data\testLevel` unchanged.
- Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, thirteen passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.

## Grok result — Human NPC slave form 19:19 corrections (2026-12-26)
- User request: draw potions, drinks, plants, arrows and bolts vertically like swords; list categories in an expandable list instead of horizontal buttons; add a Plants category. Starting HEAD `f0de964`.
- Cause of the flat bottles and plants: those compiled meshes are already tall on file Z, and the extra card Z-up conversion laid them on their side. Cause of the top-down arrows and bolts: those meshes are tall on file Y like swords, so they need Z-up, but they used the ranged pitch `PI/2`.
- Fix: potion, drink and plant cards skip extra Z-up and use the sword camera. Arrow and bolt cards keep Z-up and use the sword camera. Those cards skip inventory icons so the mesh raster is shown. Picker categories sit in a Chrome ComboBox dropdown. The chest adds Plants after Potions.
- Evidence: `docs/re/entity_factory/HUMAN_NPC_DRESS.md`. `It_Plant_Health_02` UseType 17 visual `G3_Item_Health_02`. `D:\Data\testLevel` unchanged.
- WPF Debug to `%TEMP%\gwe-1919` exit 0, 0 errors, 54 warnings. Solution Debug `--no-incremental` into `bin\Debug` failed because GWE and Visual Studio locked the output. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, thirteen passed suite lines including `Human NPC dress factory tests passed.`
- Interactive WPF New NPC click and Gothic 3 spawn of the corrected slave NPC were not run.
