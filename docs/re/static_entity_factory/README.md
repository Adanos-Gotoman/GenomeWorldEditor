# Native Static Entity Factory — measured passport

**Ticket:** DEC-19-STATIC-ENTITY-FACTORY-EVIDENCE  
**Date:** 2026-12-24  
**Branch:** `gwe_projectStruct`  
**Evidence owner:** Grok  
**HEAD measurement:** `ed1c393`  
**Status:** measured runtime/file evidence. No-donor static factory is not proven. Production factory is not written.  
**Implementation owner:** ChatGPT after evidence review.

Dynamic TPLE instantiation remains exclusively in [../entity_factory/README.md](../entity_factory/README.md) (DEC-18). Shared GUID / stamp / `PatchEntity` facts are recorded there and linked here.  
**DEC-21 addendum:** 2026-12-24 editor PE32+ create/save path and Genome IL placement. No-donor factory remains blocked. See §15.  
**DEC-24 addendum:** 2026-12-24 Genome UI static mesh command chain. No-donor factory remains blocked. See §16.
**DEC-24 Genome path note:** 2026-12-25 original editor binaries now live at `D:\GenomeOriginal`. Crystal was still not placed. See §16.6.
**DEC-27 addendum:** 2026-12-25 retail/editor runtime APIs outside Genome UI. No no-donor compiled-`.xcmsh` constructor found. See §17.

## 1. Goal

Establish how Gothic 3 creates, registers, serializes, reloads and activates a genuinely new **static world object** that did not previously exist in the target world. The intended source may be a static visual/resource selected from Data Browser; do not assume that a static object must be instantiated from a dynamic TPLE.

This is separate from DEC-18 dynamic Entity creation from TPLE. It is also separate from the already working donor-clone insertion path.

## 2. Current GWE code audit (confirmed implementation behavior, not runtime proof)

The current source paths have been inspected on `gwe_projectStruct`:

- `SectorSaveService.InsertMissing` first searches the target sector's donor index by explicit donor GUID, resource leaf/game name or mesh stem. If no exact donor exists, it calls `WorldFile.FindVisualDonor` for the resource extension and clones that entity with `WorldFile.CloneLike`; it then retargets the visual resource. If no suitable visual class exists in the target sector, it logs that the class block cannot be invented and skips insertion.
- `WorldFile.FindVisualDonor` prefers `eCVisualMeshStatic_PS`, then `eCVisualMeshBase_PS`, then `eCVisualMeshDynamic_PS`; collision-aware selection prefers an entity with a richer collision setup where available. This is donor selection, not proof that the resulting record is a native no-donor creation.
- `SectorSaveService.SeedEmpty` searches other `.node` / `.lrentdat` files for a matching resource and uses `WorldFile.AdoptRoot` or `AdoptForeign`. If no donor is found, the insertion is rejected because the class block cannot be invented.
- `WorldFile.NewNodeShell` creates a target node shell by copying an existing NODE header. `TakeNodeEntities` copies existing donor records and remaps string-table indices. These are document-shell/adoption utilities, not a serializer for a new static entity.
- `WorldFile.EnsureRetailNodeTree` / `PrependRetailShell` build the expected Root/helper/link structure by copying the shell entities from a donor. The source comments describe retail static NODEs as Root + empty helper + object children; treat that as a code assertion pending independent retail/runtime evidence.
- Static collision is also currently donor-based: `AimStaticCollision`, `MatchWorldCollision` and cook placement work around existing class/shape payloads and available collision resources. A mesh appearing in the viewport does not establish a correct native collision record.

Relevant current files:
- `GenomeWorldEditor.Vortice.Wpf/UI/SectorSaveService.cs`: `SeedEmpty`, `InsertForeignTree`, `FindDonor`, `InsertMissing`, collision placement.
- `GenomeWorldEditor.Vortice.Formats/World/WorldFile.cs`: `FindVisualDonor`, `NewNodeShell`, `TakeNodeEntities`, `EnsureRetailNodeTree`, `AdoptRoot`, `AdoptForeign`, `CloneLike`, `AimStaticCollision`.

This audit narrows the actual gap: GWE can reuse/adapt an existing static record and can assemble a NODE document around donor records; it cannot yet prove construction of a new static entity record from resource metadata without a donor.

## 3. Existing implementation boundary

The current `SectorSaveService.SeedEmpty`, `InsertMissing`, `WorldFile.CloneLike`, `AdoptRoot` and `AdoptForeign` paths can copy/adopt existing serialized records. They are useful for existing static-object workflows but do not by themselves prove a general native static-object factory.

Preserve current insertion behavior. Do not replace it or claim a native factory until a no-donor creation path is proven.

## 4. Retail binaries and shared facts

Retail hashes and PE type are the same as DEC-18 §2. Editor PE32+ DLLs were not disassembled. g3dit was not found.

Shared measured facts, recorded once in DEC-18:

- Entity GUID generation: DEC-18 §3.
- `PatchEntity` / `CopyEntityPrivateData`: DEC-18 §6.
- Creator stamp write rules: DEC-18 §7.
- Sector save order: DEC-18 §8.

Static-specific create/write/save is measured below.

## 5. Static create path

| Function | Module | RVA | Measured role |
|---|---|---|---|
| `CreateSpatialEntity@gCGeometryLayer` | Game.dll | `0xC7A10` | create `eCSpatialEntity` via context `+0x70` |
| `CreateSpecificEntity@eCGeometrySpatialContext` | Engine.dll | `0x21B610` | allocate `0x20C`, construct spatial entity |
| `??0eCEntity` | Engine.dll | `0x221030` | constructor used by geometry create; random GUID |
| `SetCreator@eCSpatialEntity` | Engine.dll | `0x228A10` | store creator pointer at `+0x1B4`; PropertyID is not copied |
| `Write@eCSpatialEntity` | Engine.dll | `0x228E20` | write U16 `0x23`, HasCreator Bool, optional stamp, visual boxes, then `Write@eCEntity` |
| `WriteNodes@eCGeometrySpatialContext` | Engine.dll | `0x21C4E0` | write GENOMFLE wrapper and spatial entity records |
| `DoSaveData@gCGeometryLayer` | Game.dll | `0xC78E0` | save geometry layer |

`CreateSpatialEntity` creates via context `+0x70` with RTTI `eCSpatialEntity` (`0x103DBCBC` `.?AVeCSpatialEntity@@`) and `eCNode` (`0x103DE5BC` `.?AVeCNode@@`), then attaches to parent or graph.

Measured E8 caller count is 1: `DoSaveData@gCGeometryLayer` at `0xC79AB`. That call is used when the graph has no Root, then `WriteNodes`. This is save-time Root creation, not a measured mesh-placement factory.

`CreateSpecificEntity@eCGeometrySpatialContext` allocates `0x20C`, constructs `eCEntity` via `??0eCEntity`, sets spatial vtable `0x1047585C`, flags `+0x3C` to `0x2C`, creator pointer `+0x1B4=0`, then vtable `+0x18` and `RegisterEntity`.

`SetCreator@eCSpatialEntity` stores the pointer at `+0x1B4` and does not copy PropertyID. Dynamic `SetCreator` does copy PropertyID; see DEC-18 §7.

No measured retail editor/runtime path places a new static mesh from a resource without donor clone. Original Gothic 3 is not a world editor. No UI path was used to create a new static object.

## 6. Static save order

`DoSaveData@gCGeometryLayer` `0xC78E0`:

1. If there is no graph, create Root via context `+0x70` with the same spatial/node RTTI, attach, `SetName("Root")`.
2. Write the layer property object.
3. If the graph still has no Root, call `CreateSpatialEntity` at `0xC79AB` and attach.
4. Call `WriteNodes`.

`WriteNodes` `0x21C4E0` writes the GENOMFLE wrapper (`GENO`/`MFLE` DWORDs, U16 1, tableOff placeholder 0), U16 `0x53`, entityCount, then for each entity: HasCreator Bool, Bool 0, vtable `+0x8` Write, and if HasCreator an outer 20-byte stamp from `GetCreator()+0x18`. Then `WriteDependency`.

`DoSaveData@gCSector` writes persistable dynamic stems first, then geometry stems. See DEC-18 §8 and [../secdat/README.md](../secdat/README.md).

A compiled static object lives in a `.node` listed by `.secdat`. `.lrentdat` is the dynamic layer.

## 7. File controls: ordinary mesh, collision-bearing static, TPLE

### 7.1 CStat crystal, collision-bearing static

`G3_World_01_x-105000y0z-165000_CStat.node` size 585840 SHA-256 `B5B529502DDF0CFB5CB07B6252E6B25714231F0249BAD103109AB6DE1487C6C7`. 191 entities.

Five crystal instances: E179 / E181 / E183 / E185 / E187. Empty names, no creator stamp, 3 classes `eCVisualMeshStatic_PS,eCCollisionShape_PS,eCIlluminated_PS`, mesh `G3_Object_Crystal_01.xcmsh`. Collision `FileVersion=74`. File also contains `G3_Object_Crystal_01_CV.xnvmsh`.

Control `G3_World_01_x-105000y0z-105000_CStat.node` SHA-256 `177C5D541C5DF7A11F90D1A0288EBEBF0FA60E27C9B098A5D7EE6B41DE2829B9` has `VisualMeshStatic` and `CollisionShape`, no crystal name.

These are existing corpus records, not a created fixture.

### 7.2 SHyb crystal, no stamp

`G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.node` size 22097 SHA-256 `E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C`. Prefix `0000230000`. Root GUID `5456D1A38F1D814DA20B41A91FB4857C`. 16 entities. E1..E15 are crystals, all stamp `-`, parent Root, 5 classes `eCVisualMeshStatic_PS,eCCollisionShape_PS,eCStaticPointLight_PS,eCIlluminated_PS,gCEffect_PS`. E1 name `G3_Object_Crystal_01` span 407..1745 guidOff 500 GUID `F2A9CBB498EC794EAA3B7623B5408C71`. E4/E9 are Crystal_02. Mesh `G3_Object_Crystal_01.xcmsh`. Collision `FileVersion=74`, ShapeType 6.

SHyb crystal entity GUID is absent from the Crystal TPLE. No creator stamp.

### 7.3 Crystal TPLE

`Nature_Misc_G3_Object_Crystal_01.tple` size 3523 SHA-256 `4FB747ECBE54A7BB492B51383373E19C1EBD0CBA1E9D7C9906443537A1016814`. Helper GUID `D3FD7E24D0DB9146A6E74CA3C83FD8A100000000` at offset 199. Non-helper GUID `989E97F7645295469F6F30628DCC97E200000000` at offset 466. 6 sets `eCVisualMeshDynamic_PS,gCCollisionCircle_PS,eCCollisionShape_PS,eCStaticPointLight_PS,eCIlluminated_PS,gCEffect_PS`.

Placed SHyb snapshot is not a byte copy of TPLE sets: 5 vs 6 classes, Static vs Dynamic visual, CollisionShape vs CollisionCircle+CollisionShape. Cause not proven. Status U.

### 7.4 Dynamic contrast

CPT Goblin in `.lrentdat` has creator stamp, 16 classes matching TPLE, prefix `0x40`. Static CStat/SHyb crystals have no stamp and Static visual. This isolates a measured static-vs-dynamic file difference. It does not prove a no-donor factory.

Corpus census already recorded: 2408 successful `.node` files, 195689 entities, creator flags 0. See [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).

## 8. Whether TPLE is required for static objects

Measured:

- CStat and SHyb crystal instances have no creator stamp.
- Crystal entity GUIDs are absent from the Crystal TPLE.
- Crystal TPLE class list differs from placed SHyb/CStat crystals.
- Retail `.node` corpus creator flags are 0.

This shows that existing static records can persist without a TPLE stamp. It does not prove that a new static object can be constructed from mesh metadata alone, and it does not prove that TPLE is never involved in editor placement.

## 9. Experiment limitation

Original Gothic 3 is not a world editor. No UI path was used to create a new static object. Retail `CreateSpatialEntity` measured caller is save-time Root creation. Editor PE32+ create/save path remains unmeasured. Round-trip of a newly created static object was not performed.

This limitation is recorded instead of fabricating a round-trip.

## 10. Unknowns

- No measured retail path that places a new static mesh from a resource without donor clone. U
- Editor PE32+ create/save path. U
- Why SHyb crystal Property Sets differ from Crystal TPLE. U
- Whether a no-donor writer must emit retail Root/helper tree. C, current GWE code copies donor shell.
- Collision cook/layout for a newly created static object. U
- 4-byte GUID tail. U
- Playtest of a newly created static object. Not performed.

## 11. Minimal fixture plan

Use a copied project only.

1. Choose a static mesh that has no instance in the copied target sector.
2. Ordinary static mesh and a collision-bearing static object are separate cases. CStat crystal is the collision-bearing corpus control, not a created fixture.
3. Create/place through a proven native path. If no such path is available, stop and keep this limitation.
4. Capture changed files and byte ranges: `.secdat`, `.node`, resource names, GUID, matrices, bounds, collision.
5. Reopen in GWE and original Gothic 3.
6. Compare with an existing static donor and with a DEC-18 dynamic TPLE instance.
7. Do not count donor clone or viewport mesh as acceptance.

## 12. Controlled experiment matrix

Use at least two representative static object families if the corpus permits (e.g. ordinary static mesh and a static object with collision). For each:

- Identify a source resource that has no existing instance in the copied target sector/world.
- Create/place it through the original game/runtime or a proven native tool path.
- Capture all changed files and exact changed byte ranges.
- Reopen in the original game and GWE; verify identity, transform, sector membership and resource resolution.
- Compare with an existing static donor and with a dynamic TPLE instance to isolate true format differences.

If the original game cannot create a test object through a UI path, find a runtime/API entry point or independent tool path and document the limitation rather than fabricating a result.

## 13. Acceptance gates

Do not call this complete until:

- A new static object can be serialized without cloning an existing entity record.
- Its native sector/layer registration and resource references are understood.
- Save → close → reopen preserves its identity and transform.
- Original Gothic 3 loads it.
- A collision-bearing static object is separately tested if collision is part of the supported scope.
- The result is compared against a dynamic factory case; static and dynamic contracts remain separate.

## 14. ChatGPT implementation boundary

After the evidence passport is reviewed, ChatGPT designs a separate static creation/writer path or a shared low-level serializer with explicit static/dynamic profiles only where commonality is proven. Preserve the existing donor-clone path and accepted static insertion behavior. Add bounded synthetic tests, retail corpus tests and save/reopen regression. Do not write speculative fields or modify the existing save path from hypotheses.

## 15. DEC-21 addendum — editor PE32+ static placement (2026-12-24)

**Ticket:** DEC-21  
**HEAD measurement:** `1fc3cf2`  
**Rule:** previous DEC-19 sections are unchanged. Production GWE code and donor-clone insertion were not edited. No-donor factory remains blocked.

### 15.1 Editor create / save path

Editor hashes are the same as DEC-20 §15.1.

| Function | Export / body | Measured role |
|---|---|---|
| `CreateSpatialEntity@gCGeometryLayer` | export `0x2FACC4` → `0x5912C0` | create spatial entity via context `+0xE0`, RTTI attach |
| `DoSaveData@gCGeometryLayer` | export `0x2E8CEA` → `0x5915A0` | if geometry type 0 and no graph, create Root via context `+0xE0`, `SetName("Root")`; write layer property object; if still no graph call `CreateSpatialEntity`; then `WriteNodes` |
| `Write@eCSpatialEntity` | Engine `0x332A20` | vtable `+0x258`, U16 `0x23`, HasCreator `+0x220`, optional stamp from creator `+0x30`, boxes at `+0x230`/`+0x248`, then `Write@eCEntity` |
| `WriteNodes` | Engine `0x321510` | GENOMFLE wrapper and spatial records |

Measured E8 caller count of the `CreateSpatialEntity` export thunk is 1: `DoSaveData@gCGeometryLayer` at `0x5916F0`. The followed body `0x5912C0` has E8 caller count 0. This is the same save-time Root role as retail DEC-19 §5. It is not a mesh-placement factory.

### 15.2 Genome.exe placement IL

Genome.exe has `CreateDynamicEntity` and `CreateFromTemplate` strings/imports. `CreateSpatialEntity` string/import search returned not found.

Measured IL paths:

- `aCFormNewTemplate::CreateMesh`: `gCWorld.CreateDynamicEntity`, then `eCVisualMeshDynamic_PS.SetResourceFilePath`. This creates a **dynamic** mesh template entity.
- `aCFormDialogSceneCompiler::CreateVisualEntity`: `eCNode.Clone`, `RemoveAllPropertySets`, add `eCVisualMeshDynamic_PS` or `eCVisualMeshStatic_PS`, then `DoInsertEntity`. Clone-then-retarget, not a no-donor factory.
- `CloneEntitiesFromWorld` / `CloneEntities`: `CloneSubgraphFrom`, then `DoInsertEntity`. Donor/clone path.
- `CreateHelperParent`: `CreateDynamicEntity` with `eCEditorEntityPropertySet`, then `DoInsertEntity`.
- `OnPlaceEntity` / `DoPlaceEntity` / `DoInsertEntity`: placement or insert of an already constructed entity.

No measured Genome IL caller constructs a new `eCSpatialEntity` from mesh metadata. Status B for the measured IL lists. A hidden native editor path outside these methods remains U.

### 15.3 Copied-project corpus, no placement

`D:\Data\testLevel\Projects_compiled\G3_World_01\testLevel01\testLevel01.node` size 34924 SHA-256 `769C288C5062F5F7797DED7A96A32337104D03630D2CE0B7453F31D45F011074`. 7 entities, 6 links. Root + empty helper + `G3_Myrtana_Vangard_Castle_01` + `G3_Nordmar_Innos_Monastery_Chappel_01` + three SpeedTree records. No creator stamps. Castle/chapel are collision-bearing static meshes already present in the sector.

`G3_Object_Crystal_01.xcmsh` exists at `D:\Data\Data\_compiledMesh\G3_Objects_Myrtana_Misc_01\G3_Object_Crystal_01.xcmsh` and is absent from `testLevel01.node`. That mesh is a candidate no-instance resource for a later copied-project experiment. It was not placed.

Other testLevel01 hashes: `.secdat` 63 `1BEB09D0FE4234A73804DC7A02B7F3BF58DFB3312DB3B27FE8E01D0AE9A4845C`; `.lrent` 217 `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8`; `.lrentdat` 8636 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`.

### 15.4 Why no-donor placement was not reproduced

1. Retail and editor `CreateSpatialEntity` measured E8/thunk caller is save-time Root creation.
2. Genome.exe has no `CreateSpatialEntity` import; measured mesh/template IL paths create dynamic entities or clone existing nodes.
3. Genome GUI placement/save/reopen was not driven: editor processes were not running, and mixed-mode Genome cannot be automated from this session without attach/inject.
4. Existing CStat/SHyb crystal records remain corpus controls, not a created fixture.
5. Donor-clone / clone-retarget does not count.

Factory remains blocked. Ordinary mesh and collision-bearing no-donor creation are still unproven.

### 15.5 Open questions after DEC-21

- Actual Genome UI command that inserts a static mesh into a geometry layer, if it is not one of the measured IL methods. U
- Save/reopen of a newly created static object. U
- Collision cook/layout for a newly created static object. U
- Whether a no-donor writer must emit retail Root/helper tree. C

## 16. DEC-24 addendum — Genome UI static mesh command chain (2026-12-24)

**Ticket:** DEC-24  
**HEAD measurement:** `6e341a7`  
**Rule:** previous DEC-19 / DEC-21 sections are unchanged. Production GWE code and donor-clone insertion were not edited. `CreateSpatialEntity` save-time Root creation is not re-measured here.

### 16.1 Genome forms and strings

Genome.exe SHA-256 `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7`. Mixed-mode IL was dumped with `System.Reflection.Metadata`. PDB placement RVAs remain IL, not native x64.

Genome has no type named Data Browser / `aCFormBrowser` / `aCFormFile`. ASCII / UTF-16 `Data Browser` search returned not found. Closest forms: Template Admin, Import Admin, Vegetation Admin, New Template, Scene Compiler, Sector Admin, Entity Collection, Insert Admin.

Measured UI strings: `Load Project`, `Save World`, `Template Admin`, `Insert Admin`, `Import Mesh`, `.xcmsh`. No `Insert Mesh` / `Place Entity` command string.

IL scan of `CreateSpatialEntity`: no Genome caller. Genome.exe has no `CreateSpatialEntity` import.

### 16.2 Measured UI command / event chain

| UI entry | IL method | Measured create / insert | Classification |
|---|---|---|---|
| Template Admin tree select | `aCFormTemplateAdmin::OnTVAfterSelect` `0xEE2A0` IL 1221 | `ActiveDynamicLayer.CreateDynamicEntity`, `eCEntity.CreateFromTemplate`, copy world matrix, `DoInsertEntity`, then `SetInsertMode` / `SetClipboardMode` | dynamic TPLE instantiate |
| Template Admin Place | `OnPlace` `0xEEAF0` IL 54 | `CancelInsert`, re-fire `OnTVAfterSelect` | same dynamic path |
| Template Admin drag | `OnTVMouseMove` starts `DoDragDrop`; `OnTVDragOver` validates drop inside Template Admin | no mesh-from-resource create | template-tree drag |
| New Template Create Mesh | `aCFormNewTemplate::CreateMesh` | `gCWorld.CreateDynamicEntity`, `eCVisualMeshDynamic_PS.SetResourceFilePath` | dynamic mesh template |
| Scene Compiler | `CreateVisualEntity` IL 175 | `eCNode.Clone`, `RemoveAllPropertySets`, add `eCVisualMeshDynamic_PS` or `eCVisualMeshStatic_PS`, `DoInsertEntity` | clone-then-retarget |
| Convert Entity Type | `aCLEOperation_ConvertEntityType.ExecuteOperation` | `g_CreatePropertyObject<eCVisualMeshDynamic_PS>` or `eCVisualMeshStatic_PS` on an existing entity | retarget |
| Import Mesh | `aCFormImportAdmin::ImportMesh` IL 1868 | file dialog `*.ase;*.bse`, `iCMeshImporter.SetWriteStaticEntities`, `Process` | ASE/BSE resource import, not `.xcmsh` placement |
| Vegetation Admin Add Mesh | `OnAddMeshClicked` | `eCVegetation_PS.CreateMesh`, `SetMeshFilePath` | vegetation mesh list |
| Physics Admin Create Mesh | `OnButtonCreateMesh` | collision cook | not world placement |
| Entity Collection drop | `OnDragDrop` | `MoveToWorldNode`, `DoChangeHierachy` | hierarchy move of existing entities |
| Sector Admin tree drop | `OnTreeViewDragDrop` IL length 1; `OnTreeViewDragOver` sets drag effect | no create | stub / hit-test |
| Insert Admin | `LoadConfig` / picking / moving / placing listboxes | no create / clone / mesh placement | UI state |
| Default insert / place | `DoInsert` / `OnPlaceEntity` / `DoPlaceEntity` / `DoInsertEntity` | place, clone, or raise insert of an already constructed entity | placement, not factory |
| Clipboard | `SetClipboardMode` `0x14805C` IL 3803 | `CreateHelperParent`, `CloneEntities`, `gCWorld.CreateDynamicEntity` | copy / clone |
| Add children | `aCLEOperation_AddChildren.ExecuteOperation` | `CreateDynamicEntity` + `CreateFromTemplate`, or `eCNode.Clone` | dynamic or clone |

IL callers of `CreateDynamicEntity`: AddChildren, Template Admin `OnTVAfterSelect`, `CloneSubgraphFrom`, `CreateHelperParent`, DefaultInsertMode `SetClipboardMode`, GrapTemplate Ok, NewTemplate CreateMesh / Navigation / Animation / Label / Empty.

IL callers of `CreateFromTemplate`: AddChildren, Template Admin Redraw, Template Admin `OnTVAfterSelect`.

IL callers of `eCVisualMeshStatic_PS`: Scene Compiler `CreateVisualEntity` and ConvertEntityType only.

IL callers of `SetResourceFilePath`: Scene Compiler Preview (dynamic), NewTemplate CreateMesh (dynamic), NewTemplate CreateAnimation.

### 16.3 Exact fallback point

No measured Genome UI path constructs a new `eCSpatialEntity` from `G3_Object_Crystal_01.xcmsh` or another compiled mesh without cloning an existing node.

The chain falls back as follows:

1. Compiled `.xcmsh` is not an Import Mesh input. Import Mesh accepts `*.ase;*.bse` and writes resources.
2. New Template Create Mesh creates a **dynamic** entity and sets `eCVisualMeshDynamic_PS`.
3. Scene Compiler and Convert Entity Type add `eCVisualMeshStatic_PS` only after cloning or retargeting an existing node.
4. Viewport place / insert / clipboard paths place or clone an already constructed entity.
5. Native `CreateSpatialEntity` remains the save-time Root path from DEC-21. Genome IL does not call it.

A hidden native editor path outside these IL methods remains U. Donor-clone / clone-retarget does not count as no-donor creation.

### 16.4 Crystal corpus and disposable copy

`G3_Object_Crystal_01.xcmsh` size 49212 SHA-256 `DCD70B18A9B9F540158E70385DD722C0D7FE247DB070A7BEB7BBAA08FBB579F0`. Absent from `testLevel01.node` (name hit -1).

Disposable copy `D:\Data\testLevel_DEC24`: 33 files, hash mismatch 0 versus `D:\Data\testLevel`. Original `D:\Data\testLevel` was not modified. Crystal was not placed. No before/after placement hashes exist.

### 16.5 Conclusion

No genuine Genome static placement path from a compiled mesh resource was found. The measured UI chain falls back to ASE/BSE import, dynamic mesh template creation, clone-retarget, convert-existing-type, vegetation mesh list, collision cook, or hierarchy move. Controlled Crystal placement, save/reopen and original-game load were not performed. No-donor static factory remains blocked. DEC-24 does not close factory acceptance.

### 16.6 Genome path note (2026-12-25)

HEAD measurement: `7f0aba4`. Previous §§16.1–16.5 are unchanged. `CreateSpatialEntity` save-time Root creation is not re-measured here.

`D:\Data\Data\Genome.exe` is absent. Measured editor binaries now live at `D:\GenomeOriginal` with the same hashes recorded in DEC-23 §16.7. Genome GUI Crystal placement was not performed. No-donor static factory remains blocked. DEC-24 does not close factory acceptance.

## 17. DEC-27 addendum — static creation outside Genome UI (2026-12-25)

**Ticket:** DEC-27  
**HEAD measurement:** `4988b6e`  
**Rule:** previous DEC-19 / DEC-21 / DEC-24 sections are unchanged. Production GWE code and donor-clone insertion were not edited. `CreateSpatialEntity` save-time Root creation is not re-measured as a placement factory. Crystal was not placed. Genome GUI was not launched.

### 17.1 Scope

DEC-27 searches retail and editor runtime APIs, plus import/export tools, for a real no-donor constructor of `eCSpatialEntity` + `eCVisualMeshStatic_PS` from a compiled `.xcmsh` resource. Save-time Root, clone/retarget, dynamic mesh template, and existing corpus records do not count.

Original editor binaries remain at `D:\GenomeOriginal`. `D:\Data\Data\Genome.exe` is absent.

### 17.2 Measured hashes

| File | Size | SHA-256 |
|---|---|---|
| `D:\Gothic 3\Importer.dll` | 667648 | `A8696074BA2B0FAFFD9B70F85FF32EAAF3D679B755386E69E3CCCAEFE268E606` |
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\GenomeOriginal\Importer.dll` | 611328 | `0562AD354AEDAD66713C5115832EF5CA97EB3CEF4CAF23D5482D7C9FBBC2A45F` |
| `D:\GenomeOriginal\Engine.dll` | 10809344 | `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` |
| `D:\GenomeOriginal\Game.dll` | 9706496 | `176777FF2748AFF19CBDFF6D676A017CFB5FFE080C811C3306EF79E3189ECA11` |
| `D:\GenomeOriginal\Genome.exe` | 4343296 | `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7` |
| `D:\GenomeOriginal\genome_new\Release\Importer.dll` | 611328 | same as editor root Importer |
| `D:\GenomeOriginal\genome_new_pc9\Release_PC9\Importer.dll` | 611328 | `F6E82F524D648051DDB3C469CBACBB37E3EABED3BC93FC975859CF60DD8FCF87` |
| `D:\GenomeOriginal\genome_new\Debug\Importer_Debug.dll` | 1792000 | `52DED9669B79F21276B7D04676F28B0043CB355AC6CEC362B9D3BA6219005B33` |

Image bases: retail `0x10000000`; editor Engine/Game/Importer `0x180000000`; Genome.exe `0x140000000`. Editor Game.dll exports are incremental-link JMP thunks; dumps follow `E9`.

### 17.3 Import scan

Root `*.dll` / `*.exe` scan of `D:\Gothic 3` and `D:\GenomeOriginal` found `CreateSpatialEntity@gCGeometryLayer` and `SetResourceFile@eCSpatialEntity` only in Importer.dll. The pc9 and Debug Importer copies import the same two APIs.

Genome.exe imports `EnableGeomEntityWrite@iCImporterAdmin` and `ImportFile@iCImporterAdmin`. It does not import `CreateSpatialEntity`, `SetResourceFile@eCSpatialEntity`, `RunAllGeomEntityPasses`, `ProcessMeshOnly`, or `iCGothic3Writer`. Genome ASCII `SetResourceFile` hits are `SetResourceFilePath` / `SetResourceFileName` only.

Game.dll `CreateSpatialEntity` E8 caller remains save-time Root: retail `0xC79AB` in `DoSaveData@gCGeometryLayer`; editor thunk `0x5916F0`. Body E8 callers 0.

`CreateSpecificEntity@eCGeometrySpatialContext` retail Engine `0x21B610` / editor `0x31F9F0` allocates an `eCSpatialEntity`. E8 callers of export and body: 0. This is a virtual context factory, not a compiled-`.xcmsh` constructor.

Engine.dll E8 caller count of `SetResourceFile@eCSpatialEntity` export/body: 0. Callers are Importer IAT sites.

### 17.4 Importer `CreateSpatialEntity` sites

Retail IAT `0x64694` FF15 sites (9):

| Site | Classification | Counts as no-donor `.xcmsh` constructor |
|---|---|---|
| `0x1C534` | one-shot helper `0x1C520`, parent 0 | no |
| `0x2118B` | `iCGothic3Writer::RunGeomEntityPass` start `0x210A0` | no; import-compile writer, see §17.5 |
| `0x2DE53` | `ConvertDynamicToStaticEntity` `0x2DE20` | no; requires existing source entity |
| `0x2E04C` | `ConvertDynamicToStaticLayer` `0x2DFF0` | no; requires existing dynamic layer |
| `0x2FA31` | `OptimizeStaticGeometry` | no; existing world geometry |
| `0x31E6B` | `CheckEntityForLowPoly` | no; existing entity |
| `0x322AA` / `0x32330` | `iCSectorCompiler::Create` | no; sector compile |
| `0x323D2` | `CreateHybridLayer` | no; hybrid layer |

Editor IAT `0x6BC38` FF15 sites (16): `0x6F5B` one-shot helper `0x6F40` parent 0; `0xBFED` `RunGeomEntityPass` start `0xBF30`; remaining sites sit in convert / convert-layer / optimize / compile / sector / lowpoly / hybrid / `Process@iCSectorCompiler` windows. None of those remaining sites is a user-selected compiled-`.xcmsh` placement API.

`CreateVisualEntity@iCMeshImporter` remains clone-retarget: retail `0x27C40`; editor `0x31B60`. E8 callers only from `Cellifier`. Genome IL Scene Compiler `CreateVisualEntity` `0x5A28C` still clones then adds visual PS.

### 17.5 Closest native path: `RunGeomEntityPass`

`iCGothic3Writer::RunGeomEntityPass` is the measured Importer path that calls `CreateSpatialEntity` and `SetResourceFile` with `.xcmsh`. Retail start `0x210A0`; editor start `0xBF30`. E8 callers of those starts: 0. The call is virtual.

Retail Writer vtable starts `0x7BB9C`; slot `+0x24` at `0x7BBC0` = `0x210A0`. Editor Writer vtable starts `0x76268`; slot `+0x48` at `0x762B0` = `0xBF30`.

`RunAllGeomEntityPasses@iCImporterAdmin` retail `0x391D0` / editor `0x2630`. E8 callers: retail `0x39E7D` inside `ImportFile`; editor `0x3235` inside `ImportFile`. Strings: `Preparing ...`, `Start to run all geometry entity passes (count %d)`, FileReader/Writer pass failures. Loop: FileReader vtable then Writer vtable.

Call chain:

`ImportFile` → geom-write flag → `RunAllGeomEntityPasses` → Writer vtable `RunGeomEntityPass` → `CreateSpatialEntity` → `SetResourceFile(stem + .xlmsh|.xcmsh)`.

Retail `EnableGeomEntityWrite` `0x39810` stores bool at `+0x19`. Editor `0x2AA0` stores bool at `+0x2d`. Retail `ImportFile` checks `+0x19` or `+0x21` at `0x39E57`/`0x39E5D` then calls `RunAllGeomEntityPasses` at `0x39E7D`. Editor `ImportFile` checks `+0x2d` at `0x3212` then calls `RunAllGeomEntityPasses` at `0x3235`.

`RunGeomEntityPass` input is a mesh stem on the writer (`0x10095C00` retail), not a user-selected compiled `.xcmsh` placement. It looks up stem+`.xlmsh` then stem+`.xcmsh` (and `.xmsh` fallback). Errors: `Can't find or use mesh resource` / `Undefined mesh type`. Collision uses `eCResourceCollisionMesh_PS` proprietary ext, with high-poly fallback warning. Water names `_Rivermesh_` / `_Oceanmesh_` / `_Lakemesh_` / `_Depth_` can add `gCWaterZone_PS`. Optional `gCNavOffset_PS` when flag `0x1009581C==1`. Correction Pass exists when `0x1009582F==1`.

Retail `SetResourceFile` IAT `0x64070` sites: `0x21311` and `0x218D8`, both inside `RunGeomEntityPass`. Editor IAT `0x6B1B8` sites: `0xC164` and `0xC9CF`.

This is ASE/BSE/SCE import-compile writer, not placement of an existing compiled `.xcmsh`.

### 17.6 `SetResourceFile` constructs `eCVisualMeshStatic_PS`

Retail Engine `SetResourceFile@eCSpatialEntity` `0x2287A0`; editor `0x3320A0`. Both `QueryNewObject` + `AddPropertySet`. Retail GetClassName helper `0x12B4D0` unmangles `.?AVeCVisualMeshStatic_PS@@` from Engine RVA `0x5F0448`. Editor helper `0x332DB0` unmangles the same from Engine RVA `0x9A59E0`. After add, `SetResourceFile` gets visual PS type `2` (`eCVisualMeshBase_PS`), `SplitPath`, sets `ResourceFilePath` and `ResourceFileName`, then `UpdateContents`.

`RunGeomEntityPass` also `QueryNewObject` + `AddPropertySet` for extra sets:

| Class | Retail typeinfo / helper | GetPropertySetType |
|---|---|---|
| `eCVisualMeshStatic_PS` | Engine `0x5F0448` / editor `0x9A59E0` | visual base `0x2` |
| `eCCollisionShape_PS` | Importer `0x93F08`; helper `0x242D0`/`0x24330` | `0xE` |
| `eCIlluminated_PS` | Importer `0x94230`; retail `0x21B07` | `0x4A` |
| `gCWaterZone_PS` | Importer `0x9407C`; editor TLS `0x8FD28` | `0x6E` |
| `gCNavOffset_PS` | Importer `0x93F2C`; editor TLS `0x8FD00` | `0x3D` |

### 17.7 `ImportFile` accepts ASE / BSE / SCE only

`ImportFile@iCImporterAdmin` retail `0x39940` / editor `0x2C20`. Editor compares `.ase` `.ASE` `.bse` `.BSE` `.sce` `.SCE` at `0x2D90`–`0x2E13`. Unsupported otherwise. Not a compiled `.xcmsh` placement API.

`iCMeshImporter::Process` is ASE/BSE import: retail `0x276D0`; editor `0x31510`. `SetWriteStaticEntities` stores bool at retail `+0x22` / editor `+0x3e`. When WriteStaticEntities is set, Process may `InsertNewGeometryLayer`, then `Cellifier`.

`ProcessMeshOnly@iCMeshImporter` retail `0x27530` / editor `0x313B0`. Empty path returns false. Otherwise constructs `iCImporterAdmin`, copies mesh-importer flags, `SplitPath`, then `ImportFile`. E8 callers: 0. Genome.exe does not import ProcessMeshOnly. `ConvertMeshes@iCResourceCompiler` retail `0x29AF0` / editor `0x347F0` calls `Process@iCMeshImporter` (retail `0x29BE9`, editor `0x3496D`), not ProcessMeshOnly.

### 17.8 Relocated Genome.exe IL

Genome.exe SHA-256 still `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7`. Mixed-mode IL dumped with `System.Reflection.Metadata`.

`CreateSpatialEntity` IL callers: 0.

`ImportMesh` `0x84150` IL 1868: `ldstr *.ase;*.bse` / `ASE file;BSE file` / `Import Mesh`, then `iCMeshImporter.Process` at IL_0581. `ImportNewScene` `0x84C24` IL 2262, same filter, `Process` at IL_067F. `UpdateScene` `0x858B8` reuses last imported path and `Process` at IL_0300.

`g_AddPropertySet<eCVisualMeshStatic_PS>` only from Scene Compiler `CreateVisualEntity`. `g_CreatePropertyObject<eCVisualMeshStatic_PS>` only from ConvertEntityType. `SetWriteStaticEntities` callers: ImportNewScene, UpdateScene, ImportMesh. `CreateDynamicEntity` / `CreateFromTemplate` remain Template Admin / clone / New Template paths.

Sole Genome IL caller of `EnableGeomEntityWrite` and `ImportFile`: `Genome.aCImporterSupporter::Process` `0x183E0C` IL 1462, at IL_031C and IL_03EC. Same method `InsertNewGeometryLayer` at IL_0131, `SetSpatialLayer` at IL_02B3/IL_02BD, `EnableDynamicEntityWrite` at IL_032C, then after ImportFile `DoSectorUpdate` at IL_056D. This is ASE/BSE/SCE scene import, not compiled `.xcmsh` placement.

`Genome.AmbientContext::ImportFile` `0x3846C` is ambient-sound library import, called from `ImportFolder`.

### 17.9 Conclusion

No no-donor constructor of `eCSpatialEntity` + `eCVisualMeshStatic_PS` from a compiled `.xcmsh` resource was found in the scanned retail/editor runtime APIs, Importer copies, or relocated Genome.exe IL.

The closest native path is import-compile `RunGeomEntityPass` after ASE/BSE/SCE `ImportFile`. It creates a spatial entity and sets the resource file to stem+`.xcmsh`/`.xlmsh`, but the source is an imported mesh stem, not placement of an existing compiled mesh.

`G3_Object_Crystal_01.xcmsh` was not placed. Disposable save/reopen/game-load was not performed. No-donor static factory remains blocked. DEC-27 does not close factory acceptance.
