# Static Entity insertion and factory — implementation track

**Branch:** `static-entity-prototype`  
**Base:** `gwe_projectStruct` at branch creation  
**Owner:** ChatGPT  
**Scope:** static world objects only. Dynamic/NPC creation remains on the separate NPC prototype track.

## Current code facts

The current insertion path is already capable of reusing an existing static record:

- `SectorSaveService.Write` dispatches `.node` edits through `SeedEmpty` for small/empty files and `InsertMissing` for populated files.
- `InsertMissing` first tries an explicit donor GUID, same-resource donor, or mesh-stem donor in the target NODE. If none matches, it chooses a visual-class donor with `WorldFile.FindVisualDonor`, clones the record through `CloneLike`, and retargets the visual resource.
- `SeedEmpty` finds a matching entity in another NODE and adopts it through `AdoptRoot` / `AdoptForeign`; it cannot synthesize a class record.
- `WorldFile.Bytes()` serializes existing raw records and links. It is not a new-record constructor.
- Static collision handling (`AimStaticCollision`, `MatchWorldCollision`, collision cooking) operates on existing collision class payloads or copied donor payloads.
- `Write` writes one selected sector file. A complete new-entity operation still needs a validated multi-file save plan for NODE and SECDAT registration.

These behaviors are compatibility insertion, not a no-donor Static Entity Factory.

## Work split

### S1 — Make the existing static insertion path explicit and dependable

1. Trace the UI action from Data Browser selection to scene item creation and identify how the target geometry NODE is chosen.
2. Ensure the inserted scene item is classified as static and routed only to a geometry `.node`, never to `.lrentdat`.
3. Preserve donor selection, GUID uniqueness, transform/bounds update, Root/helper links and existing collision behavior.
4. Verify destination NODE membership and `.secdat` registration; do not silently report success if only the NODE was written.
5. Add regression tests for existing same-file donor, cross-file donor, empty NODE adoption, missing donor and collision-bearing donor cases.
6. Keep edits staged on a copied project; no writes to the original game Data tree.

### S2 — Build a genuine no-donor static record factory

Blocked until the record contract is evidence-backed. Do not synthesize opaque bytes as zeroes or borrow a dynamic TPLE record.

Required evidence:
- a native/editor-produced static entity created without a donor record, or an equivalent fully measured native construction path;
- exact static NODE envelope and common entity body fields;
- Property Set list and class/property framing, including required defaults and opaque tails;
- resource dependency and geometry-layer/Root registration behavior;
- bounds and collision policy for both ordinary and collision-bearing static resources.

Then implement a dedicated static record builder and NODE mutation API. Keep it separate from the dynamic LRENTDAT builder. Add synthetic bounded tests and copied-project save/reopen validation before game testing.

## Acceptance

S1 is accepted only when a static mesh can be selected, placed, saved to the intended geometry NODE, reopened in GWE, and its sector registration and transform remain correct. Collision acceptance is separate.

S2 is accepted only when a resource with no existing donor becomes a new serialized static record, survives close/reopen, resolves dependencies, and loads in the original game. Donor cloning never counts toward S2.

## Current next action

Trace the Data Browser / scene insertion entry point and the project save/SECDAT update path. Avoid editing the shared `SectorSaveService.cs` until the caller flow and file ownership are fully mapped; this file is shared by static and dynamic save operations.


## STATIC-03 — guided visual selection scaffold

The viewport command now opens a dedicated Static Entity wizard instead of requiring a prior Data Browser selection. The wizard enumerates indexed disk resources with compiled render-mesh extensions (`.xcmsh`, `.xmsh`), provides text search, a folder-derived category filter, resource details and a Continue to placement action. It intentionally does not accept actor/animation/template resources. PAK-only resources are not yet selectable because the current scene placement entry point consumes a filesystem path; PAK resource materialization is a follow-up.

The wizard hands the chosen visual to the same `PlaceMeshInFront` pipeline already used by Data Browser drag/drop. This preserves one placement implementation, scene GUID generation, selection, Gizmo, and Undo insertion. Drag/drop remains the fast path for users who already found a resource; the wizard is the discoverable guided path for users who start from Create Entity.

**Important boundary:** this is a guided visual-selection and placement scaffold, not yet the native no-donor Static Entity Factory. NODE serialization still uses the existing donor/adoption mechanism. The factory work must supply and validate the native static class/property-set record, sector registration, and save/reopen behavior before the UI can claim fully native creation. Collision is deliberately absent from this creation workflow: GWE handles collision baking automatically during world build. Do not add a collision picker, checkbox, preview, or manual collision assignment to this wizard. Any internal collision data needed by serialization/build remains an implementation detail, not a user-facing creation step.


## UX decision — collision is not a Static creation step

Do not expose collision in the Static Entity wizard or placement workflow. The user-facing process is visual selection → placement → sector assignment → save. Collision is baked automatically during Build World. Keep any internal collision processing required by formats/build intact, but do not ask the user to select, attach, configure, or preview collision here.


## STATIC-04 — mesh preview and picker refinement

- The wizard now renders a real mesh thumbnail for the selected `.xcmsh`/`.xmsh` using the existing `BrowserThumbnails.RenderMeshAsync` pipeline. Selection changes cancel the prior preview request; preview failure leaves the resource selectable.
- The category filter now skips technical container folders such as `Data` and `_compiledMesh`, using the first meaningful resource folder as the category.
- `.xmsh` is included in the common browser mesh classification so picker and browser agree.
- Collision remains entirely absent from the UI; automatic collision baking remains part of Build World.

Next: validate this UI with a local build and real game Data index, then continue the native no-donor static record contract and factory using unpacked disk resources only. PAK/VFS resource selection is explicitly deferred to a later phase; do not spend implementation time on archives now. The no-donor native static record builder remains a separate evidence-gated task.


## Scope decision — defer PAK/VFS

PAK archive and VFS resource selection are explicitly out of scope for the current Static Entity milestone. The wizard should work with already unpacked/indexed disk resources. Do not block the factory, preview, placement, sector assignment, or save/reopen work on archive support. Revisit PAK/VFS only after the disk-resource workflow is complete and verified.


## STATIC-05 — extracted-resource-only workflow and category refinement

- PAK/VFS selection is explicitly deferred. The current wizard intentionally enumerates only indexed disk resources from unpacked Data roots; no archive work is part of this milestone.
- Categories now use up to two meaningful resource-folder levels after skipping technical roots, making large unpacked asset sets easier to browse.
- Empty search results cancel any in-flight preview and reset the preview surface so a stale mesh is not shown beside an empty result list.
- The user-facing wizard does not mention or expose collision at all. Internal build/serialization handling remains separate and unchanged.
- Native no-donor record construction remains the next format-level milestone; this UI work does not claim that save path is complete.


## STATIC-06 — NODE schema inventory (read-only)

- Added `StaticEntitySchemaInventory` to the Formats layer. It scans already-opened NODE `WorldFile` instances without mutation and selects records containing `eCVisualMeshStatic_PS`.
- Groups records by ordered Property Set signature and inventories each field by class/name/type, decoded value kind, exact payload length, and occurrence count. It records incomplete/empty bodies rather than choosing a fallback record.
- Added empty-corpus/null-input tests to the Formats test harness. A real unpacked-game corpus scan and build/test execution remain pending.
- Added a format evidence note describing the proven NODE record framing, property-body envelope, link table, and the still-unknown creation defaults. The note explicitly prohibits zero-filling unknown fields or treating parser support as proof of constructibility.

Next: wire a small read-only report command/test fixture over representative unpacked NODE files, inspect common static signatures and payloads, then implement only explicit, evidence-backed encoders. No donor selection, PAK/VFS, or collision UI is part of this milestone.

## STATIC-07 — incremental NODE corpus scanner

- Added `StaticEntitySchemaInventory.BuildFromPaths`: accepts NODE paths, de-duplicates them, opens one file at a time, and aggregates the schema report without retaining the entire parsed corpus in memory.
- Reports visited, parsed and failed files separately; exposes progress and warning callbacks so the WPF layer can present a cancellable/progress-aware scan later.
- Tightened evidence classification: `OpaqueBytes` is not counted as decoded, and the synthetic `Rest` marker is reported as an unparsed remainder with its measured byte count rather than as an ordinary zero-length property.
- Added tests for duplicate paths, non-NODE filtering and unreadable NODE reporting.
- Still no retail corpus has been scanned from this session and no build/test runner is configured in the repository's GitHub Actions. Runtime validation remains outstanding.

Next: connect this path scanner to the Static Entity wizard as an explicit read-only “Analyze NODE corpus” action, using the configured game/project roots. Display common signatures and opaque/remainder fields. Only after a real scan should we choose the minimal supported static class set and implement a no-donor writer.

## STATIC-08 — wizard integration for schema evidence

- Added an explicit **Analyze NODE corpus** action to the Static Entity wizard.
- The action enumerates configured disk Data roots only, skips reparse-point directories, de-duplicates NODE paths, and scans asynchronously with progress and cancellation.
- The report is shown in a scrollable details panel; the first 20 parse/access warnings are retained for diagnosis. This is read-only and does not alter the scene or game files.
- Added a Windows GitHub Actions workflow for solution build plus the Formats regression harness. The workflow file is committed, but GitHub has not reported a run for the commit yet; build status remains unverified.

Next: let the user run the corpus scan on the configured Gothic 3 Data roots and return the report. Use that evidence to identify common minimal static signatures, then design the smallest safe writer. Do not treat the current scene preview/placement + donor-copy save path as a no-donor factory.

## STATIC-09 — placement and save path traced on current main

The guided wizard is now wired alongside the NPC menu on the current main-line code. Source trace confirms:

1. `Create Entity → Static` opens `StaticEntityWizardWindow`; it lists unpacked disk `.xcmsh` / `.xmsh` resources only. Archive resources remain deferred.
2. Choosing a visual calls `PlaceMeshInFront`. That creates a `LoadedScene.Item` with a fresh scene GUID, `KindForPlaced(path)` (NODE for compiled static meshes), `Inserted=true`, source visual path, and an Undo insert operation. This is a scene instance, not yet a serialized NODE entity.
3. The user must assign the loose insert to a target sector in Sector Data. `SaveSector_Click` / `SaveOpenProject` routes project files through `SectorSaveService.TrySaveInProject`.
4. The current `SectorSaveService` still uses `SeedEmpty` / `InsertMissing`; for populated NODE files, it clones a local donor or `FindVisualDonor` + `CloneLike` and may retarget the visual. Empty NODE seeding adopts a donor from another NODE. It does not construct a fresh static record.
5. The save path also updates NODE spatial bounds and may update the sibling `.lrgeodat` ContextBox. No manual collision control is added to the wizard; collision remains part of the automatic world-build pipeline.

The wizard's introductory text now tells the user to assign the placed instance to a sector and explains that current persistence still depends on a compatible existing NODE record. Do not describe this as donor-free creation or guarantee game load until S2 acceptance tests pass.

Next: validate the migrated UI and donor-backed save on a disposable project, then use the real NODE corpus inventory to design a strictly bounded no-donor writer. Do not modify the shared static/dynamic save service until the new static record API can be kept isolated.

## Migration status — merged to main (2026-12-26)

- Static Entity picker, placement wiring, read-only NODE inventory, scan action, tests, and format notes were merged by PR #2 into `gwe_projectStruct`.
- Merge commit: `033e63c881d855fc72b9a7692d56e7aef78281e9`. The merge was based on main HEAD `9272a71c`; Grok's three human-NPC commits remain ancestors of the merge.
- CI completed successfully for the integration code at `ac2357ea` (solution build and Formats checks). Later changes on the integration branch were limited to explanatory UI text and documentation; a new main-branch CI run was triggered after migration.
- Follow-up hardening: NODE scan now skips a reparse-point Data root as well as reparse-point child directories.
- The factory is still not donor-free. The next acceptance step is a read-only scan of the user's unpacked Data roots and disposable-project placement/save/reopen validation.

## STATIC-10 — make the corpus evidence portable

- Added a **Copy report** action to the wizard. After the asynchronous NODE scan completes, the complete schema inventory and retained warnings can be copied directly for review; the button remains disabled until a report exists.
- Hardened root enumeration: configured roots that are themselves reparse points are skipped, as are reparse-point child directories. This prevents a configured junction/symlink from causing the scan to walk outside the intended Data roots or loop back into itself.
- No corpus data is uploaded or written by the scanner. The scan reads files only and the report is copied only on explicit user action.

Next: user runs the scan on unpacked Gothic 3 Data roots and shares the report. That report is required before selecting a minimal native static Property Set signature or inventing any default payload.

## STATIC-11 — representative NODE field evidence

- Extended each schema signature with one representative entity name and visual resource name, so common class signatures can be traced back to a real game object.
- Extended field inventory with a representative decoded text value (when available) and the first 16 raw payload bytes in hex. This is diagnostic evidence only; it does not reinterpret opaque payloads or propose defaults.
- The report remains grouped by ordered Property Set signature and occurrence count. It now provides enough context to identify which real static objects and values should be compared during corpus review.

Next: run the inventory on the user's unpacked Data roots. Compare multiple examples of the same signature before deriving any constructor defaults; one sample is never treated as authoritative.

## STATIC-12 — category taxonomy and explicit sector ownership state

- Fixed the Static picker category bug. Resource resolver entries are frequently flat leaf names, so deriving categories from path segments made each mesh name its own category. Categories now group known Gothic 3 resource families (World & architecture, Objects & props, Nature, Characters, Items, Weapons, Armor & clothing, Effects); unknown prefixes are grouped into Other. The mesh list remains the asset list; the category selector is now a real family filter.
- Kept Sector Data disk-authoritative: parsed NODE rows still represent only records actually read from the file. To make assignment state visible without pretending it has been serialized, the expanded target NODE now appends separate `[Pending save]` scene rows for inserted scene items assigned to that file whose GUID is not yet present in the parsed NODE.
- Pending rows carry the live scene GUID and target file in their details and can be double-clicked to focus/select the scene object. They are excluded from the pending overlay automatically when a successful save makes the GUID appear in the disk payload; failed/no-donor inserts remain visibly pending.
- Empty .lrentdat files can now still display pending scene assignments without inventing an empty payload record.

Manual acceptance:
1. Create a static mesh from the picker; confirm the category selector contains grouped family names rather than one entry per mesh.
2. Assign it to a sector NODE. Confirm it appears under that NODE as `[Pending save]`, and the detail identifies target NODE + GUID.
3. Double-click the pending row; it should select/focus the same scene object.
4. Save world. After the payload refresh, a successful inserted record should appear as a normal NODE entity row (not pending). If insertion is rejected for lack of donor, it must remain marked pending.

## STATIC-13 — static asset picker presentation and SpeedTree

User-requested picker refinements:

- Texture previews now composite per-pixel DDS alpha over a checkerboard instead of forcing every sampled texel opaque. Fully transparent texels are skipped; foliage-style cutout materials retain their alpha test.
- Added List / Icons presentation switching. Icons reuse the Data Browser icon panel/template and render actual mesh previews (first 200 visible resources); list mode uses a compact row with the category in a fixed, right-aligned column so category labels line up vertically.
- Added `.spt` resources to the static visual picker. They are grouped under the dedicated SpeedTree category; the existing SPT preview builder and mesh import path generate the tree mesh for both the icon preview and viewport placement.
- Hair and facial-hair resources are excluded by resource-name tokens (hair/haar, beard/bart, moustache/mustache, facial hair).
- Landscape/terrain/heightmap resources are excluded from this picker for now; no landscape category or entries are exposed.

Manual acceptance:
1. Open Static Entity picker and switch List / Icons several times; selection and filtering should remain intact.
2. In list mode, category labels should align in one clean vertical column, separated from asset names.
3. Switch to Icons and confirm normal meshes and SpeedTree entries render image cards. Trees should have visible trunk/branches/leaves, not a generic SPT placeholder.
4. Confirm a tree can be selected and passed to normal placement.
5. Check transparent glass/leaf objects: transparent areas should reveal the checkerboard, not render as opaque black. Cutout leaves should keep clean holes.
6. Confirm hair, beard, terrain, and landscape resources do not appear in the static picker.
