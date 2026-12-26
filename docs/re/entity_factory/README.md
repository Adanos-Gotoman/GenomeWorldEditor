# Native Dynamic Entity Factory — measured passport

**Ticket:** DEC-18-DYNAMIC-ENTITY-FACTORY-EVIDENCE  
**Date:** 2026-12-24  
**Branch:** `gwe_projectStruct`  
**Evidence owner:** Grok  
**HEAD measurement:** `ed1c393`  
**Status:** measured runtime/file evidence. Production factory is not written. Save path is not modified.  
**Implementation owner:** ChatGPT after this passport is reviewed.  
**Scope:** create a genuinely new dynamic Entity from an original TPLE. Static creation is tracked separately in [../static_entity_factory/README.md](../static_entity_factory/README.md) (DEC-19).  
**DEC-20 addendum:** 2026-12-24 editor PE32+ writer/save path, unique Paladin stamp control, copied-project blocker. See §15.  
**DEC-23 addendum:** 2026-12-24 disposable copy, baseline hashes and manual Paladin instantiate procedure. Experiment not passed. See §16.
**DEC-23 Genome launch note:** 2026-12-25 original editor binaries now live at `D:\GenomeOriginal`. Shortcut `-compiledprojects` crashes. Experiment still not passed. See §16.7.
**DEC-26 addendum:** 2026-12-25 `gCEntity` U16 `0x40` is persisted `.lrentdat` data. Creator-stamp last 4 bytes remain opaque. See §17.
**DEC-35 addendum:** 2026-12-25 native Genome Dynamic record capture blocked. Experiment not passed. See §18.
**DEC-38 addendum:** 2026-12-25 persisted Dynamic envelope and creator-stamp audit. See §19.

Shared runtime facts are recorded here once. DEC-19 links back to these sections for GUID generation, creator stamps, `PatchEntity` and save-order primitives.

Related documents: [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md), [../worldgraph/PATCH_ENTITY_OVERRIDE.md](../worldgraph/PATCH_ENTITY_OVERRIDE.md), [../tple/TPLE_REFTEMPLATE_EVIDENCE.md](../tple/TPLE_REFTEMPLATE_EVIDENCE.md), [../lrentdat/README.md](../lrentdat/README.md), [../lrent/README.md](../lrent/README.md), [../secdat/README.md](../secdat/README.md), [../node/README.md](../node/README.md).

## 1. Why this is a separate task

The current `SectorSaveService` can insert a scene object by copying an existing serialized entity record:

- `SeedEmpty` searches a donor `.node` / `.lrentdat` and calls `WorldFile.AdoptRoot`.
- `InsertMissing` uses `WorldFile.CloneLike`, `AdoptForeign`, or a visual donor fallback.
- `WorldFile.CloneLike` copies the donor raw entity record, changes its GUID and matrices, adjusts bounds/cull spheres, and carries donor class bytes/links.

This is useful and already supports existing static-object workflows, but it is not a general Entity Factory. It cannot prove how to construct a new entity solely from a TPLE when no matching donor exists.

`TemplateFileReader` already retains parsed TPLE headers, property rows and exact `PropertySetBlob.RawData`. No writer/factory currently turns these into a new native NODE/LRENTDAT entity.

`WorldFile.TryConvertTemplatePropertySet` is a Property Set serialization bridge, not an Entity Factory.

## 2. Retail binaries

| File | Size | SHA-256 | PE |
|---|---:|---|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` | PE32 `0x10B` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` | PE32 `0x10B` |
| `D:\Gothic 3\SharedBase.dll` | 937984 | `3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4` | PE32 `0x10B` |

Image base `0x10000000`. Editor `D:\Data\Data\Engine.dll` is PE32+ (`0x20B`), SHA-256 `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667`, size 10809344. Editor `D:\Data\Data\Game.dll` is PE32+, SHA-256 `176777FF2748AFF19CBDFF6D676A017CFB5FFE080C811C3306EF79E3189ECA11`, size 9706496. Editor DLLs were not used for disassembly. `D:\Data\Data\Genome.exe` exists. Local g3dit / genome-re trees were not found.

Hashes were reconfirmed on HEAD `ed1c393`.

## 3. GUID generation

Entity GUID is `bCPropertyID` at `eCEntity+0x18`.

Constructor `??0eCEntity` RVA `0x221030` calls `CreateRandom@bCPropertyID` IAT `0x396F6C` at `0x22105B`.

SharedBase `CreateRandom` RVA `0x5D830` calls `ole32!CoCreateGuid` at `0x5D840`, stores 16 GUID bytes, and writes DWORD 0 at `+0x10` (`0x5D861`). File controls confirm 16-byte GUID + 4 zero tail.

A new dynamic entity therefore receives a random GUID at construction. Instantiate does not copy the template GUID into `+0x18`.

## 4. Dynamic create path

| Function | Module | RVA | Measured role |
|---|---|---|---|
| `CreateDynamicEntity@gCDynamicLayer` void | Game.dll | `0xC59D0` | create/attach a dynamic entity |
| `CreateDynamicEntity@gCDynamicLayer` name | Game.dll | `0xC57F0` | wrap one name and call array overload |
| `CreateDynamicEntity@gCDynamicLayer` array | Game.dll | `0xC5900` | create entity, then `AddPropertySet` per named class |
| `CreateDynamicEntity@gCWorld` void | Game.dll | `0x19A210` | `GetSystemLayer` then layer void create |
| `CreateSpecificEntity@eCEntityDynamicContext` | Engine.dll | `0x21D410` | allocate `0x1D0`, construct `eCDynamicEntity`, vtable `+0x18`, `RegisterEntity` |
| `Create@gCEntity` | Game.dll | `0x669D0` | jumps to `Create@eCDynamicEntity` |
| `Create@eCDynamicEntity` | Engine.dll | `0x229E20` | vtable `+0x18` |

`CreateDynamicEntity` void first checks vtable `+0x4`. If context `+0x40` is missing, it returns null. It gets the graph via `GetGraph`. If there is no graph, it creates a root via context `+0x70`, attaches via `+0x64`, then vtable `+0x24`. Then it creates the entity via context `+0x70`, `AttachChild` via graph `+0x7C`, then entity vtable `+0x24`.

The name overload does not instantiate a TPLE. The array overload first creates an empty dynamic entity, then adds named Property Sets through `bCAccessorCreator`.

`CreateSpecificEntity@eCEntityDynamicContext` allocates `0x1D0` and constructs `eCDynamicEntity`. Static geometry create is a different function; see DEC-19.

## 5. Instantiate from TPLE

`CreateFromTemplate@eCEntity` template RVA `0x224520` calls vtable `+0x100` then `+0x14C`.

PropertyID overload `0x224550` resolves via scene admin `+0x34`. Name overload `0x2245A0` warns `Use game specific method in gCEntity` and returns false.

Game.dll IAT `CreateFromTemplate@eCEntity` `0x24CC44` callers measured this pass:

- `CreateFromTemplate@gCEntity` `0x66628`
- `SpawnEntity` `0x1730EB`
- `CreateChildEntityFromTemplate` `0x19A204`
- `GetTreasureSet` `0x1B6B6F`

`OnCreateFromTemplate` RVA `0x224450` calls `OnPatchWithTemplate(template, 1, 0)`, then for each child template creates a child via context vtable `+0x70`, `AttachChild`, recursive `OnCreateFromTemplate`. Engine RTTI at `0x105EB2F0` / `0x105F8474` is `.?AVeCEntity@@` / `.?AVeCNode@@`.

`SpawnEntity@gCSession` RVA `0x173070`:

1. `GetTemplateEntityByName`
2. `GetCurrentWorld`
3. `GetSystemLayer`
4. `CreateDynamicEntity@gCDynamicLayer` void at `0x1730C1`
5. `CreateFromTemplate` IAT `0x24CC44` at `0x1730EB`

If the third `SpawnEntity` argument is 0, position is overwritten from the world camera/matrix after instantiate. Instantiate itself copies template matrices because `CopyEntityPrivateData` second argument is 1.

`CreateChildEntityFromTemplate@gCWorld` `0x19A1C0` first calls `CreateChildEntity`, then dynamic_cast. If the cast succeeds, it calls child vtable `+0x1C` `CopyFrom`; otherwise `CreateFromTemplate`. Game RTTI: `0x103DA710` `.?AVeCEntity@@`, `0x103DA728` `.?AVeCTemplateEntity@@`.

World load does not call `CreateFromTemplate`. `Read@eCDynamicEntity` patches an already read entity by creator stamp. See [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).

## 6. PatchEntity and CopyEntityPrivateData

`OnPatchWithTemplate` RVA `0x2242C0`:

- if template `+0x1C0` mask 2: flag `0x400000`, `SetCreator(0)`, `Kill`;
- else if second arg `0`, timestamps equal and not `-1`: only `SetCreator`;
- else if `ms_bEntityPatchingEnabled` (`0x5E3485`) is 1: `PatchEntity(entity, arg2, arg3)` at `0x22433E`.

Instantiate second arg `1` closes the timestamp skip.

`PatchEntity@eCTemplateEntity` RVA `0x22BF30`, `ret 0xC`. If `+0x1C4` RefTemplate is present, it recursively `PatchEntity`s the parent with third arg `0`, then `CopyEntityPrivateData` with the second PatchEntity arg. No-ref path: for each template set, `IsReferencedByTemplate` or second arg `== 1` removes the existing entity set and, if `IsCopyable`, clones the template set; otherwise the existing set stays and `OnCustomPatch` is called. Then it removes entity sets absent from the template, calls vtable `+0x114` `CopyEntityPrivateData(template, [ebp+0xc])` at `0x22C1FA`, sets flag `0x400000`, `SetCreator(template)` via `+0x108`. If third arg `0`, it walks sets and calls `OnChildrenAvailable`.

Instantiate: `PatchEntity(entity, 1, 0)`, so matrices/name are copied from the template. World load: `PatchEntity(entity, 0, true)`, matrices are not copied.

`CopyEntityPrivateData@eCEntity` RVA `0x223370` always copies selected flags `+0x3C`, F32 `+0x34`, U8 `+0x38`, F32 `+0x128/+0x12C`. Only if second arg `== 1` (`0x22348A`) it copies world/local matrices `+0x40/+0x80` and boxes/spheres, then `SetName` via vtable `+0x90` from source `+0x138`. Remaining bytes after `0x22358A`: `mov edx,[eax+0x90]; call edx; ret 8`. GUID `+0x18` is not copied in the visible body.

`CopyEntityPrivateData@eCDynamicEntity` RVA `0x2295B0` is `jmp 0x223370`. Spatial vtable `+0x114` is the same `eCEntity` function. `gCEntity` vtable `+0x114` jumps to dynamic `CopyEntityPrivateData`.

`CopyFrom@eCEntity` `0x2235C0` calls `CopyEntityPrivateData(source, 1)`, removes referenced sets, clones copyable source sets, then `CopyFrom@bCObjectBase`. Whether `CopyFrom@bCObjectBase` copies GUID was not measured.

Runtime template patching mutates the in-memory entity: it can replace copyable Property Sets, copy private data, and set creator. It is not itself a serializer of a new file record.

## 7. Creator stamps

`SetCreator@eCDynamicEntity` `0x229E50` stores the template pointer at `+0x1B4` and copies template PropertyID `+0x18` into entity `+0x1B8`. `HasCreator` `0x229E40` is `+0x1B4 != 0`. `GetCreator` `0x228A80` returns `+0x1B4`. `Invalidate@eCDynamicEntity` `0x229DB0` clears `+0x1B4` and `Destroy`s `+0x1B8`. `SetCreator@eCEntity` `0x224270` is a pure-virtual warning stub.

`Write@eCDynamicEntity` `0x229660` writes U16 `0x53`, then HasCreator via `+0x110`. If HasCreator is false, it also checks `IsValid@bCPropertyID` IAT `0x396F70` on `+0x1B8`. It writes Bool 1 if either is true. If creator pointer `+0x1B4 != 0`, it writes PropertyID from creator `+0x18`, then `Write@eCEntity`. No-creator path `0x2296CB`: if `+0x1B8` is valid, it writes that PropertyID, then `Write@eCEntity`.

`Write@eCEntity` `0x226400` writes U16 `0x53`, U16 1, PropertyID `+0x18`, flag Bools from `+0x3C`, F32 `+0x34`, name `+0x138`, world matrix `+0x40`, local matrix `+0x80`, boxes/spheres, timestamp `+0x130`, then property sets.

`Write@gCEntity` `0x66980` writes U16 `0x40`, then `Write@eCDynamicEntity`. This matches NPC control prefix `40 00 53 00`.

Creator stamp is 20 bytes: 16-byte template GUID + 4-byte tail. Entity GUID remains 16 bytes. Stamp identity is matched on the first 16 bytes. Ambiguous stamps are not resolved by picking the first file.

## 8. Dynamic save order

`Write@eCEntityDynamicContext` writes U16 `0x53`, context fields, `CollectNodes`, entityCount of nodes without flag `0x20000000`, then for each such node vtable `+0x8` Write, then `WriteDependency`. Dynamic context does not write a NODE-style outer `hc/dp` prefix.

`DoSaveData@gCDynamicLayer` `0xC5BC0` creates `RootEntity` if there is no graph, writes `GENOMEDL` as DWORDs `0x4F4E4547` / `0x4C44454D`, U16 `0x53`, then accessor-writes the context.

`DoSaveData@gCSector` `0x193FB0` writes U16 `0x1B`, persistable dynamic count (`+0xC==1`), geometry count, then persistable dynamic stems, then geometry stems. This matches the secdat passport order.

`Create@gCDynamicLayer` `0xC5E20` with EntityType==1 sets persistable byte `+0xC=0`.

Required compiled files for a dynamic layer: `.secdat` lists the `.lrentdat` stem; `.lrent` is the `gCDynamicLayer` header; `.lrentdat` holds the entity records. `.node` is the static/spatial layer, not the dynamic TPLE instance file.

## 9. File controls

`CPT_Quest_NPC_01.lrentdat` size 15476 SHA-256 `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557`.

- Entity 0 prefix `400053000053000100`, GUID `48E81CE7A816EB4DB3D2BA34B81D9D85`, tail 0, name `RootEntity`, classes 0, span 152..455, guidOff 161.
- Entity 1 start `4000530001`, creator flag 1 at 459, stamp at 460 `820947DF2C02CC4DA0C14BAB3EAC307200000000`.
- Entity 1 GUID `7C3593F96AE78F4C9C0585EEEC1B1A22`, tail 0, name `CPT_Goblin_01`, 16 classes matching the Goblin TPLE class list, parent `RootEntity`, span 455..6984, guidOff 484.
- Entity GUID is absent from both Goblin tples.

Goblin tples:

| Path | Size | SHA-256 | Helper name | Non-helper GUID |
|---|---:|---|---|---|
| `Templates/NPC/_NPCs/Easteregg_CPT_Goblin_01.tple` | 15679 | `1F9C216EF2B4698964E9AD7058538A1008C34F87F9E92E9C13F79A4C1A33E5E8` | `CPT_Goblin_01` | `820947DF2C02CC4DA0C14BAB3EAC307200000000` |
| `Templates/NPC/_NPCs/Easteregg_Goblin.tple` | 15725 | `29E9B5C60186672A2C7E91DC6D07B6FB70228D908CA1DE7AEF035A31A39E6B6F` | `Goblin` | `820947DF2C02CC4DA0C14BAB3EAC307200000000` |

Both non-helper headers have 16 sets: `gCNavigation_PS,eCRigidBody_PS,eCCollisionShape_PS,gCCharacterMovement_PS,gCNPC_PS,gCInventory_PS,gCScriptRoutine_PS,gCInteraction_PS,gCDamage_PS,gCDamageReceiver_PS,gCFocus_PS,gCDialog_PS,eCIlluminated_PS,gCParty_PS,gCEffect_PS,eCVisualAnimation_PS`. Stamp is Ambiguous across the two files. First file is not selected.

Helper GUID of both files: `99AF6FE7179FBE4FB2BEA4F3ACFF3CC800000000`.

`CPT_Quest_NPC_01.secdat` size 53 SHA-256 `B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A`.  
`CPT_Quest_NPC_01.lrent` size 217 SHA-256 `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8`.

Crystal TPLE / SHyb comparison belongs to DEC-19: placed static crystals have no creator stamp and a different class list from the Crystal TPLE.

## 10. Vtables used by instantiate/save

Spatial `0x47585C`: `+0x08 Write@eCSpatialEntity`, `+0x10 Read@eCSpatialEntity`, `+0x18 Create@eCDynamicEntity`, `+0x1C CopyFrom@eCSpatialEntity`, `+0x100 OnCreateFromTemplate`, `+0x104 OnPatchWithTemplate`, `+0x108 SetCreator@eCSpatialEntity`, `+0x10C GetCreator`, `+0x110 HasCreator`, `+0x114 CopyEntityPrivateData@eCEntity`, `+0x14C OnChildrenAvailable`.

Dynamic `0x475AD4`: same except `+0x08 Write@eCDynamicEntity`, `+0x10 Read@eCDynamicEntity`, `+0x1C CopyFrom@eCDynamicEntity`, `+0x108 SetCreator@eCDynamicEntity`, `+0x114 CopyEntityPrivateData@eCDynamicEntity`.

## 11. Unknowns

- Whether `CopyFrom@bCObjectBase` copies entity GUID. U
- Meaning of the 4-byte GUID/stamp tail. U
- Whether a GWE writer must emit the `gCEntity` `0x40` prefix. Retail Game `Write@gCEntity` does; Engine `Write@eCDynamicEntity` does not. C
- Editor PE32+ save path versus retail `DoSaveData`. U
- g3dit comparison unavailable.
- Playtest of a newly instantiated entity was not performed.
- Ambiguous Goblin stamp remains Ambiguous.

Runtime instantiate is measured. Serialization of a newly created dynamic entity, save/reopen and original-game load are not measured.

## 12. Minimal fixture plan

Use a copied project only.

1. Empty native test world with `.secdat` / persistable `.lrent` / `.lrentdat`.
2. Instantiate one dynamic TPLE with a unique non-helper GUID, for example a uniquely resolved template. Do not use the Ambiguous Goblin stamp as the only control.
3. Record new entity GUID, creator stamp, class list, matrices, parent `RootEntity`.
4. Save through a future factory/writer path, not donor clone.
5. Reopen and compare GUID, stamp, Property Sets and parent.
6. Load in original Gothic 3.
7. Keep a separate static object from DEC-19 in the same acceptance world.

Do not treat donor clone, visual appearance, or runtime in-memory patch as factory acceptance.

## 13. ChatGPT implementation boundary

After the evidence passport is complete, design a separate `EntityFactory` / writer path. Preserve the existing donor-clone path and accepted static insertion behavior. Do not replace donor cloning with speculative generic serialization.

Implementation gates:

- Synthetic bounded fixtures for each supported entity kind.
- Real local corpus comparison for source TPLE and target entity records.
- Unique identity and reference resolution with explicit Missing/Ambiguous/Invalid states.
- Exact preservation of source Property Set bytes where the format requires copying.
- Save to a copied project only.
- Save → reopen → compare semantic and raw fields.
- Validate static and dynamic entities separately in GWE and original game.

## 14. Minimal test-world acceptance

The small native-format test world must contain:

- One static entity inserted by the existing static workflow.
- One genuinely new dynamic entity instantiated from TPLE without a donor entity.
- Both placed in the correct sector/layer and saved in original formats.
- Both survive editor close/reopen and load in Gothic 3.
- Their GUIDs, transforms, Property Sets, template references and parent links are independently checked.

Do not mark the factory complete when only the visual mesh appears in the editor.

## 15. DEC-20 addendum — editor PE32+ writer and save path (2026-12-24)

**Ticket:** DEC-20  
**HEAD measurement:** `1fc3cf2`  
**Rule:** previous DEC-18 sections are unchanged. Production GWE code, serializer contracts and save paths were not edited.

### 15.1 Editor binaries

| File | Size | SHA-256 | PE |
|---|---:|---|---|
| `D:\Data\Data\Engine.dll` | 10809344 | `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` | PE32+ `0x20B` |
| `D:\Data\Data\Game.dll` | 9706496 | `176777FF2748AFF19CBDFF6D676A017CFB5FFE080C811C3306EF79E3189ECA11` | PE32+ |
| `D:\Data\Data\SharedBase.dll` | 1144320 | `564DE19356495F713CDCED3FAE3E8B49F17B6C25DFF3070C16B5FD915ECD9309` | PE32+ |
| `D:\Data\Data\Genome.exe` | 4343296 | `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7` | PE32+ mixed-mode |

Image base Engine/Game/SharedBase `0x180000000`. Genome.exe image base `0x140000000`. Editor Game.dll exports are incremental-link `E9` thunks; bodies below are the followed targets. Hashes reconfirmed on this pass. Retail hashes in §2 are unchanged.

### 15.2 Editor create / instantiate path

| Function | Module | Export / body | Measured role |
|---|---|---|---|
| `CreateFromTemplate@eCEntity` template | Engine.dll | body `0x32B2C0` | vtable `+0x200` then `+0x298` |
| `OnCreateFromTemplate` | Engine.dll | `0x32B1B0` | vtable `+0x208` with args `1, 0` |
| `CreateDynamicEntity@gCDynamicLayer` void | Game.dll | export `0x2DD949` → `0x58AEC0` | create/attach dynamic entity |
| `CreateFromTemplate@gCEntity` | Game.dll | export `0x2D61DA` → `0x475040` | game wrapper |
| `CreateRandom@bCPropertyID` | SharedBase.dll | `0x6CD30` | `CoCreateGuid`, 16 bytes, DWORD 0 at `+0x10` |

Genome.exe PDB RVAs for placement methods are .NET IL (`0B 30` headers), not native x64. IL dump of `Genome.exe`:

- `aCFormTemplateAdmin::OnTVAfterSelect` IL: if current world and `ActiveDynamicLayer` exist, `gCDynamicLayer.CreateDynamicEntity`, `eCEntity.CreateFromTemplate`, copy world matrix, `DoInsertEntity`. This is the measured editor TPLE instantiate path. It uses the active **dynamic** layer.
- `aCFormMainApp::DoInsertEntity` IL length 28: `GetInstance` / `IsEngineCreated` / `raise_InsertEntityEvent`. It does not create an entity.
- `aCFormMainApp::DoPlaceEntity` IL length 1218: name uniqueness, `GetEntitiesByName`, `DoDeleteEntity`, `raise_PlaceEntityEvent`, select. No `CreateDynamicEntity` / `CreateFromTemplate`.
- `aCDefaultInsertMode::DoInsert`: two `DoPlaceEntity` calls. Placement of an already constructed entity.
- `aCLEOperation_AddChildren.ExecuteOperation`: `gCWorld.CreateDynamicEntity` + `CreateFromTemplate`, or `eCNode.Clone`, then `DoInsertEntity`.

This matches the retail instantiate sequence `CreateDynamicEntity` + `CreateFromTemplate`, with editor-specific RVAs and IL UI wrappers. Status B for the measured editor path. Save/reopen of a newly instantiated entity is still unmeasured.

### 15.3 Editor writer contract

| Function | Body | Measured write |
|---|---|---|
| `GetVersion@gCEntity` | `0x475AC0` | `mov eax, 0x40; ret` |
| `Write@gCEntity` | `0x476DE0` | writes `GetVersion` U16, then `Write@eCDynamicEntity` via IAT |
| `Write@eCDynamicEntity` | `0x324860` | U16 `0x53`; HasCreator vtable `+0x220`; if false also `IsValid` on PropertyID `+0x230`; writes Bool 1 if either true; if creator pointer `+0x228 != 0` writes PropertyID from creator `+0x30`; else if `+0x230` valid writes that PropertyID; then `Write@eCEntity` |
| `Write@eCEntity` | `0x32DFD0` | U16 `0x53`, U16 1, PropertyID `+0x30`, flag Bools from `+0x60`, then remaining entity fields |
| `Write@eCEntityDynamicContext` | `0x31A4C0` | U16 `0x53`, then context fields |

Editor offsets differ from retail (`+0x1B4/+0x1B8` retail vs `+0x228/+0x230` editor). The written prefix remains `0x40` then `0x53`. Whether a GWE writer must emit the `gCEntity` `0x40` prefix remains C, same as §11.

### 15.4 Editor save order

- `DoSaveData@gCDynamicLayer` export `0x2C7E2D` → `0x58B1C0`: if no graph, create root, `SetName`, write magic codes + version + accessor property object.
- `DoSaveData@gCSector` export `0x2E0E3C` → `0x7CD3D0`: write version, persistable dynamic count, geometry count, then persistable dynamic stems.
- Genome `DoSaveWorld` IL: walks sectors / geometry / dynamic layers, `HasGraph`, `IsSysSector`, backup/config/camera/info/quest. Native layer save still goes through editor `DoSaveData`.

Required compiled files remain `.secdat` + `.lrent` + `.lrentdat` for a dynamic layer. Status B for the measured save functions. A live editor save of a newly placed Paladin was not performed.

### 15.5 Unique stamp control: Paladin_02

Goblin remains Ambiguous and was not used as the sole test.

`G3_Myrtana_01_Vangard_NPC_01.lrentdat` size 741029 SHA-256 `D4ED28FCAF026262C84E59E84EC36638D598679339B7B75C20C87B72F9298A6B`. 212 entities, 211 links.

- Entity 1 name `Paladin_02`, span 455..7024, prefix `4000530001` + stamp.
- Entity GUID `9C679A3B7F821E4D96E2255ECFFB86DB`. Absent from the loose TPLE corpus (`entityGuidHits=0`).
- Creator stamp `8DC4D83E7F43C6488D13B2A08B1A2CC400000000`.
- Parent GUID `ED68AEC6635BCD459655314B3C7E0B3E` = RootEntity.
- 16 classes matching `Rebells_Paladin_02.tple`.

`Templates/NPC/_NPCs/Rebells_Paladin_02.tple` size 15989 SHA-256 `B230B0D9C838316C61D78011D7E7F93155A1E973F662F7F41527C94453F6E1F0`. Helper GUID `34784183322CB444A0EFD8CF69BEB71500000000`. Non-helper GUID `8DC4D83E7F43C6488D13B2A08B1A2CC400000000`.

Loose `D:\Data\Data\Templates\*.tple` scan of non-helper headers: `uniqueHits=1`, only `Rebells_Paladin_02.tple`. Status Unique for this existing corpus instance. This is not a newly instantiated save/reopen fixture.

### 15.6 Copied-project experiment blocker

Copied native world `D:\Data\testLevel` exists and was inspected read-only. `testLevel01.lrentdat` size 8636 SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E` opens with 0 entities. SysDyn `.lrentdat` contains `PC_Hero` / `PC_Camera` / `World_MCP`.

Genome.exe, Genome_Debug and GWE were not running. A controlled Genome GUI instantiate / save / close / reopen cannot be driven from this session without attaching to or injecting into the mixed-mode editor. Original editor and game files were not modified. No before/after placement hashes were captured. The blocker is recorded instead of a fabricated experiment.

### 15.7 Open questions after DEC-20

- Save/reopen and Gothic 3 load of a newly instantiated unique-stamp dynamic entity. U
- Whether a GWE writer must emit `gCEntity` `0x40`. C
- 4-byte GUID/stamp tail. U
- Live Genome GUI placement remains a user-side experiment on a copy.

Production factory is not written. DEC-20 does not close factory acceptance.

## 16. DEC-23 addendum — disposable copy and manual instantiate procedure (2026-12-24)

**Ticket:** DEC-23  
**HEAD measurement:** `6e341a7`  
**Rule:** previous DEC-18 / DEC-20 sections are unchanged. Production factory was not written. This experiment is **not passed**. Genome GUI instantiate / save / reopen was not driven from this session.

### 16.1 Disposable copies

Source project `D:\Data\testLevel` was hashed read-only and left unmodified.

| Copy | Files | Hash mismatch versus source |
|---|---:|---:|
| `D:\Data\testLevel_DEC23` | 33 | 0 |
| `D:\Data\testLevel_DEC24` | 33 | 0 |

DEC-23 uses only `D:\Data\testLevel_DEC23`. Do not open or save `D:\Data\testLevel`. Do not copy into `D:\Gothic 3` until a later explicit game-load step.

### 16.2 Baseline hashes before instantiate

`testLevel01.secdat` lists geometry stem `testLevel01` and dynamic stem `testLevel01`. `testLevel01.lrentdat` size 8636 opens with 0 entities. Paladin / Crystal names are absent from `testLevel01.node` and `testLevel01.lrentdat`.

| File | Size | SHA-256 |
|---|---:|---|
| `Projects.prj` | 269 | `D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D` |
| `G3_World_01.wrldatasc` | 109 | `97E9A77EFFBA00155557DD8C221AB6E23F66C460133A23EFAF529D053D9FB4B8` |
| `testLevel01.secdat` | 63 | `1BEB09D0FE4234A73804DC7A02B7F3BF58DFB3312DB3B27FE8E01D0AE9A4845C` |
| `testLevel01.lrent` | 217 | `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8` |
| `testLevel01.lrentdat` | 8636 | `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E` |
| `testLevel01.node` | 34924 | `769C288C5062F5F7797DED7A96A32337104D03630D2CE0B7453F31D45F011074` |
| `testLevel01.lrgeo` | 264 | `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76` |
| `testLevel01.lrgeodat` | 197 | `1306DCF9366252119D2BAF297642F19D1368E36D8705AC29F4464AA325535A50` |
| `testLevel01.sec` | 365 | `7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001` |
| SysDyn `.node` | 3328 | `18073778DCC340053D5757AADB9ABA529DEF98A3E21175BEBB878E16F83717D8` |
| SysDyn `.lrentdat` | 420918 | `EA1F214C83AA8876A72AF9E47AB16A1895D6DBF2F1DE09FAE2C7E6BEB35F149E` |
| SysDyn `.secdat` | 131 | `27FE14EC0B62EDD8928D35C0BCF7662DCBEF298790CD9BE166329C6360BDA4F4` |
| `Rebells_Paladin_02.tple` | 15989 | `B230B0D9C838316C61D78011D7E7F93155A1E973F662F7F41527C94453F6E1F0` |

Unique stamp control remains Paladin_02: non-helper GUID `8DC4D83E7F43C6488D13B2A08B1A2CC400000000`, `uniqueHits=1`. Goblin is not used.

### 16.3 Measured Genome instantiate path

`aCFormTemplateAdmin::OnTVAfterSelect` IL: if current world and `ActiveDynamicLayer` exist, `gCDynamicLayer.CreateDynamicEntity`, `eCEntity.CreateFromTemplate`, copy world matrix, `DoInsertEntity`, then `GetInsertType` / `SetInsertMode` / `SetClipboardMode`. This is the measured editor TPLE instantiate path. It uses the active **dynamic** layer.

Genome strings for the user procedure: `Load Project`, filter `*.prj` / `Open existing Project`, `Load World`, `Template Admin`, `Save World`.

### 16.4 Manual click-by-click procedure

Genome.exe was not running. Mixed-mode Genome cannot be automated from this session without attach/inject. User procedure:

1. Close Genome if it is open. Do not save `D:\Data\testLevel`.
2. Start `D:\Data\Data\Genome.exe`.
3. Use **Load Project**. In the `*.prj` dialog choose `D:\Data\testLevel_DEC23\Projects_compiled\Projects.prj`.
4. If the world is not active, use **Load World** or **Activate World** for `G3_World_01`.
5. In **Sector Admin** select sector `testLevel01`. Template Admin instantiate uses `ActiveDynamicLayer`; that sector's dynamic layer must be the active one.
6. Open **Template Admin**. Find and select `Rebells_Paladin_02`. Measured IL then calls `ActiveDynamicLayer.CreateDynamicEntity` and `CreateFromTemplate`.
7. If the editor enters insert mode, click the viewport to place the entity. Record the world translation shown after placement. A distinctive point such as `100, 0, 100` is enough if the UI shows the matrix.
8. Use **Save World**.
9. Close Genome fully.
10. Do not start Gothic 3 yet. First collect the hashes in §16.5.

Expected after a successful save, not yet observed:

- `testLevel01.lrentdat` size and SHA-256 change; entity count becomes at least 1
- new entity name contains `Paladin_02` or `Rebells_Paladin_02`
- creator stamp16 equals `8DC4D83E7F43C6488D13B2A08B1A2CC4`
- new entity GUID is not the TPLE helper GUID and is not present in the baseline empty layer
- parent is the dynamic-layer root
- recorded world translation matches the placed transform
- `testLevel01.node` may stay unchanged if only the dynamic layer was written

### 16.5 Files and hashes to collect after save

After step 9, collect size and SHA-256 for every file under `D:\Data\testLevel_DEC23\Projects_compiled` whose hash differs from §16.2. At minimum re-hash:

- `testLevel01.secdat`
- `testLevel01.lrent`
- `testLevel01.lrentdat`
- `testLevel01.node`
- SysDyn `.lrentdat` / `.node` / `.secdat`
- `Projects.prj`
- `G3_World_01.wrldatasc`

Then reopen the same copied project in Genome and confirm the Paladin entity and recorded transform persist. Original-game load is a later separate step and must use a copy of the saved `Projects_compiled`, not the live game folder, until that step is requested.

### 16.6 Open questions after DEC-23

- Actual before/after hashes, new GUID, stamp, parent, layer/sector and entity byte span. U
- Close/reopen persistence of the newly instantiated Paladin. U
- Original Gothic 3 load of the saved copy. U

Production factory is not written. DEC-23 is not passed.

### 16.7 Genome launch diagnosis (2026-12-25)

HEAD measurement: `7f0aba4`. Previous §§16.1–16.6 are unchanged. Production factory was not written. This experiment is still **not passed**.

The user stated on 2026-12-25 that original Genome cannot be launched. The §16.4 click-by-click Genome GUI procedure is therefore not assigned as a user action. Mixed-mode Genome was not attached or injected.

Editor binaries previously cited as `D:\Data\Data\Genome.exe` / `Engine.dll` / `Game.dll` / `SharedBase.dll` / `Genome.pdb` are absent from `D:\Data\Data`. The same measured hashes are now present under `D:\GenomeOriginal`:

| File | Size | SHA-256 |
|---|---:|---|
| `D:\GenomeOriginal\Genome.exe` | 4343296 | `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7` |
| `D:\GenomeOriginal\Engine.dll` | 10809344 | `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` |
| `D:\GenomeOriginal\Game.dll` | 9706496 | `176777FF2748AFF19CBDFF6D676A017CFB5FFE080C811C3306EF79E3189ECA11` |
| `D:\GenomeOriginal\SharedBase.dll` | 1144320 | `564DE19356495F713CDCED3FAE3E8B49F17B6C25DFF3070C16B5FD915ECD9309` |
| `D:\GenomeOriginal\Genome.pdb` | 18010112 | `6552A55DA90DC0B276CCB3924962327BCB606AC579FF3EC886F686FD6E8F457F` |

`D:\GenomeOriginal\Genome_Debug.exe` was absent on this pass. Templates and `_compiledMesh` remain under `D:\Data\Data`. Original editor files, the shortcut and Ini were not modified.

User crash dumps 00:34–00:43 from `D:\GenomeOriginal` used command line `-compiledprojects`. Latest dump `Genome.exe.22300.dmp` size 31562459. Exception `0xE0434352`, first parameter `0xFFFFFFFF80070057` = HRESULT `E_INVALIDARG`. Shortcut `D:\GenomeOriginal\Genome.exe — ярлык.lnk` size 675, written 00:40:53, contains UTF-16 `-compiledprojects`. `Genome.exe` itself contains no ASCII/UTF-16 `compiledprojects` switch string. Editor `Engine.dll` ASCII `compiledprojects` sits near engine mount keys, not a Genome command-line switch.

Diagnostic launch without arguments at about 00:46: `Start-Process D:\GenomeOriginal\Genome.exe`, working directory `D:\GenomeOriginal`. After 12 s the process was alive, responding, MainWindowTitle `Genome Editor v0.0.0 (Rev. 0)`. The process was then stopped. No leftover Genome process remained.

Diagnostic relaunch with `-compiledprojects` at about 00:47 reproduced the same crash: process exit `-1073740771` (`0xC000041D`); Event 1000 at 00:47:19 `0xe0434352` and 00:47:22 `0xc000041d`. Remaining Genome processes 0.

This diagnosis explains the crashing shortcut path. It does not produce a Paladin instantiate/save/reopen artifact. Disposable copy hashes in §16.2 remain the baseline. DEC-23 remains not passed.

Open questions after this note:

- Actual before/after hashes of a newly instantiated Paladin. U
- Close/reopen persistence. U
- Original Gothic 3 load of a saved copy. U

## 17. DEC-26 addendum — `0x40` prefix and creator-stamp tail (2026-12-25)

**Ticket:** DEC-26  
**HEAD measurement:** `feb5a49`  
**Rule:** previous §§1–16 are unchanged. Production GWE code, serializer contracts and save paths were not edited. Editor binaries were read from `D:\GenomeOriginal`. Original game/editor files were not modified.

### 17.1 Question

DEC-20 left C: whether a GWE writer must emit `gCEntity` U16 `0x40`. Current GWE `ReadLrentEntity` consumes two U16s, then the creator flag, then `ReadEntityCommon`, which requires `eCEntity` U16 `0x53`. This addendum measures whether `0x40` is outer stream framing or persisted `.lrentdat` bytes, and records the last four bytes of the 20-byte creator stamp without normalizing them.

### 17.2 Binaries

| File | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\Gothic 3\SharedBase.dll` | 937984 | `3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4` |
| `D:\GenomeOriginal\Engine.dll` | 10809344 | `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` |
| `D:\GenomeOriginal\Game.dll` | 9706496 | `176777FF2748AFF19CBDFF6D676A017CFB5FFE080C811C3306EF79E3189ECA11` |
| `D:\GenomeOriginal\SharedBase.dll` | 1144320 | `564DE19356495F713CDCED3FAE3E8B49F17B6C25DFF3070C16B5FD915ECD9309` |

Retail image base `0x10000000`. Editor Engine/Game/SharedBase image base `0x180000000`. Editor Game.dll exports are incremental-link `E9` thunks.

### 17.3 File controls: `0x40` is on disk

Paladin control `G3_Myrtana_01_Vangard_NPC_01.lrentdat` size 741029 SHA-256 `D4ED28FCAF026262C84E59E84EC36638D598679339B7B75C20C87B72F9298A6B`. Header `GENOMFLE` + `tableOff=726082` + `GENOMEDL` + version `0x53`. entityCount at offset 148 = 212. Prefix `40 00 53 00` hits = 212, first offsets 152 and 455.

Entity 0 span starts at 152, creator flag 0:

```
152: 40 00 53 00 00 53 00 01 00 ED 68 AE C6 63 5B CD 45 96 55 31 4B 3C 7E 0B 3E 00 00 00 00
```

Entity 1 `Paladin_02` span starts at 455, creator flag 1:

```
455: 40 00 53 00 01 8D C4 D8 3E 7F 43 C6 48 8D 13 B2 A0 8B 1A 2C C4 00 00 00 00 53 00 01 00 9C 67 9A 3B 7F 82 1E 4D 96 E2 25 5E CF FB 86 DB 00 00 00 00
```

Measured fields on entity 1:

| Offset | Bytes | Field |
|---:|---|---|
| 455 | `40 00` | `gCEntity` version `0x40` |
| 457 | `53 00` | `eCDynamicEntity` version `0x53` |
| 459 | `01` | creator flag |
| 460 | `8DC4D83E7F43C6488D13B2A08B1A2CC400000000` | 20-byte creator stamp |
| 480 | `53 00` | `eCEntity` version `0x53` |
| 482 | `01 00` | next U16 `1` |
| 484 | `9C679A3B7F821E4D96E2255ECFFB86DB` | entity GUID |
| 500 | `00000000` | GUID tail |

CPT control size 15476 SHA-256 `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557`. Prefix hits at 152 flag 0 and 455 flag 1. Entity 1 stamp `820947DF2C02CC4DA0C14BAB3EAC307200000000`.

Disposable `D:\Data\testLevel_DEC23\...\testLevel01.lrentdat` size 8636 SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E` has entityCount 0 at offset 148 and zero `40 00 53 00` hits. It is not an editor-produced Paladin record.

Corpus `D:\Data\Data\Projects_compiled\*.lrentdat`: 115 files, 105 `GENOMFLE`, 10 other. Five 124-byte `GENOMFLE` stubs have `tableOff=0` and no `40 00 53 00`. They are truncated wrappers, not a second entity envelope.

Status B: `0x40` is present in persisted `.lrentdat` entity records. It is not removed by the `GENOMFLE` / `GENOMEDL` wrapper.

### 17.4 Save chain writes `0x40` into the layer stream

Retail `DoSaveData@gCDynamicLayer` `0xC5BC0` writes `GENOMEDL` DWORDs `0x4F4E4547` / `0x4C44454D`, U16 `0x53`, then accessor-writes the context. It does not write a separate outer `0x40`.

Retail `Write@eCEntityDynamicContext` `0x21DE50` writes U16 `0x53`, context fields, `CollectNodes` `0x219DC0`, entityCount of nodes without flag `0x20000000`, then for each remaining node:

```
0x1021E0AE  mov eax, dword ptr [ecx]
0x1021E0B4  mov eax, dword ptr [eax + 8]
0x1021E0B8  call eax
```

Retail `gCEntity` vtable `??_7gCEntity@@6B@` RVA `0x2CAB94`: `+0x08` = `Write@gCEntity` `0x66980`, `+0x10` = `Read@gCEntity` `0x66910`.

Retail `GetVersion@gCEntity` `0x1A7DC0`: `mov ax, 0x40; ret`.  
Retail `Write@gCEntity` `0x66980`: `push 0x40`, write U16, then `Write@eCDynamicEntity` IAT `0x1024CC00`.  
Retail `Write@eCDynamicEntity` `0x229660`: `push 0x53`, write U16, HasCreator / optional 20-byte stamp, then `Write@eCEntity` `0x226400`.  
Retail `Write@eCEntity` writes U16 `0x53`, U16 `1`, then PropertyID at `+0x18`.

Editor `DoSaveData@gCDynamicLayer` export `0x2C7E2D` → `0x58B1C0` writes the two magic DWORDs through helpers `0x2F0DA0` / `0x2C82D3`, then U16 version from helper `0x2C955C` (`mov eax, 0x53; ret`), then accessor-writes the context.

Editor `gCEntity` vtable RVA `0x8E7628`: `+0x00` `GetVersion@gCEntity` `0x475AC0` (`mov eax, 0x40; ret`), `+0x10` `Write@gCEntity` `0x476DE0`, `+0x20` `Read@gCEntity` `0x476110`. Slot widths are 8 bytes.

Editor `Write@eCEntityDynamicContext` `0x31A4C0` writes U16 `0x53`, then for each node without flag `0x20000000`:

```
0x18031A80E  mov rax, qword ptr [rcx]
0x18031A814  call qword ptr [rax + 0x10]
```

Editor `Write@gCEntity` `0x476DE0` calls `GetVersion@gCEntity` export `0x2F1200`, writes that U16, then `Write@eCDynamicEntity` `0x324860`. Editor `Write@eCDynamicEntity` writes U16 `0x53`, optional stamp, then `Write@eCEntity` `0x32DFD0`.

Status B: both retail and editor save paths emit `0x40` as the first U16 of each persisted dynamic entity record.

### 17.5 Load chain consumes `0x40` from the same stream

Retail `DoLoadData@gCDynamicLayer` `0xC5A50` checks `GENOMEDL`, reads U16 layer version, then `OnLoadDynamicContext@gCWorld` `0x19C420`.

Retail `Read@eCEntityDynamicContext` `0x21E120` creates each entity through vtable `+0x70`, then:

```
0x1021E202  mov edx, dword ptr [eax]
0x1021E206  mov eax, dword ptr [edx + 0x10]
0x1021E20A  call eax
```

That `+0x10` slot is `Read@gCEntity`. Retail `Read@gCEntity` `0x66910` reads U16 version, compares it with `2`, and only if equal reads an extra Bool / optional PropertyID. Version `0x40 != 2`, so those extra fields are skipped. It always calls `Read@eCDynamicEntity` IAT `0x1024CC0C`.

Retail `Read@eCDynamicEntity` `0x2295C0` reads U16 and compares with `0x53`, then creator flag and optional 20-byte stamp at `+0x1B8`, then `Read@eCEntity` `0x2257F0`, which again requires U16 `0x53`.

Editor `Read@eCEntityDynamicContext` `0x31A8A0` creates each entity through vtable `+0xE0`, then `0x18031A9A4` `call qword ptr [r8 + 0x20]`. Editor `+0x20` is `Read@gCEntity` `0x476110`, same version-`2` test, then `Read@eCDynamicEntity` `0x324780`.

Status B: `0x40` is consumed by `Read@gCEntity` from the `.lrentdat` entity stream. It is not an accessor-only wrapper stripped before entity read.

### 17.6 Current GWE reader

`WorldFile.ReadLrentEntity` (`WorldFile.cs` 161–178) consumes two U16s, creator flag, optional 20-byte stamp, then `ReadEntityCommon`. `ReadEntityCommon` (205–208) requires the next U16 to be `0x53`.

On Paladin entity 1 that cursor is:

1. U16 `0x40` at 455  
2. U16 `0x53` at 457  
3. flag `1` at 459  
4. stamp 460..479  
5. U16 `0x53` at 480, accepted by `ReadEntityCommon`

The current GWE reader therefore already consumes the persisted `0x40` as the first envelope U16. It does not treat `0x40` as `eCEntity` version. `ReadLrentEntity` does not itself assert that the first U16 equals `0x40`. This addendum does not change that parser.

A future GWE writer that omitted `0x40` would desynchronize retail/editor `Read@gCEntity`. That writer implication is measured from the native save/load chain. No production writer was changed.

### 17.7 Editor-produced Paladin record

A controlled Genome save of a newly instantiated `Rebells_Paladin_02` was not obtained. DEC-23 GUI instantiate/save/reopen remains unperformed. Original Paladin_02 bytes above are the retail corpus control. They were not compared with a new editor-produced record.

### 17.8 Creator-stamp last four bytes

`bCPropertyID` is 16 GUID bytes plus DWORD at `+0x10`.

| Function | Retail | Editor | Measured |
|---|---|---|---|
| `CreateRandom` | `0x5D830` | `0x6CD30` | `CoCreateGuid`, store 16 bytes, DWORD 0 at `+0x10` |
| `IsValid` | `0x5D810` | `0x6CD10` | tests only the four DWORDs of the 16 GUID bytes |
| `Read` | `0x5D9E0` | `0x6CFB0` | read 16, read 4 into `+0x10`, then store 0 at `+0x10` |
| `Write` | `0x5DA10` | `0x6D000` | write 16, then write the live DWORD at `+0x10` |

Retail `Read@bCPropertyID`:

```
0x1005D9ED  push 0x10
0x1005D9F9  push 4
0x1005DA03  mov dword ptr [edi], 0
```

Retail `Write@bCPropertyID`:

```
0x1005DA1D  push 0x10
0x1005DA24  mov eax, dword ptr [edi + 0x10]
0x1005DA30  push 4
```

On the measured corpus, 43593 creator stamps and 44059 entity GUID tails are all `00000000`. Nonzero stamp tails 0. Nonzero GUID tails 0. Paladin stamp tail `00000000`. Paladin TPLE non-helper GUID at offset 1114 is `8DC4D83E7F43C6488D13B2A08B1A2CC400000000`.

The last four bytes are the serialized `bCPropertyID` DWORD at `+0x10`. After `Read`, that in-memory DWORD is zero even if the file bytes were nonzero. `Write` emits whatever DWORD is currently stored. `IsValid` ignores the DWORD. Stamp identity matching on the first 16 bytes remains the existing rule.

The semantic name of a nonzero tail is unproven. Tails were not normalized. Status B for the 20-byte `bCPropertyID` layout and the measured zero tails. Status U for any nonzero-tail meaning.

### 17.9 Open questions after DEC-26

- Editor-produced Paladin_02 record after a real Genome save. U
- Semantic name of a nonzero `bCPropertyID` `+0x10` DWORD. U
- Whether a future GWE writer should copy stamp/GUID tails from a source record or emit `CreateRandom` zeros. Implementation owner: ChatGPT. This pass did not change a writer.

DEC-26 does not close factory acceptance. Production factory is not written.

## 18. DEC-35 addendum — native Dynamic record capture blocked (2026-12-25)

**Ticket:** DEC-35  
**HEAD measurement:** `c234378`  
**Rule:** previous §§1–17 are unchanged. Production factory was not written. This capture is **not passed**. DEC-23 remains not passed. Genome was not attached or injected. Original game data, `D:\Data\testLevel`, `D:\GenomeOriginal` binaries, Ini and shortcut were not modified.

### 18.1 Blocker

The user stated on 2026-12-25 that original Genome cannot be launched, and later postponed further launch diagnosis. This pass did not start Genome. Mixed-mode Genome GUI instantiate/save/reopen was not driven.

Current process count for `Genome` / `Genome_Debug` is 0. `D:\Data\Data\Genome.exe` remains absent. Relocated `D:\GenomeOriginal\Genome.exe` size 4343296 SHA-256 `679148FB716746ADA1EFC92673F6AE01A9A900E3235BF90C522FD54B44A36DA7` is unchanged. `D:\GenomeOriginal\genome_new\Release\Genome.exe` matches that hash. `D:\GenomeOriginal\genome_new_pc9\Release_PC9\Genome.exe` size 4342784 SHA-256 `0E4EA5F3514EC8DD25B37B58AD0E417D1963D515089403F7C704A1364F08D83C`.

Application Event 1000 records after 01:30 show repeated `Genome.exe` crashes with `0xe0434352` then `0xc000041d`:

- 01:36:32 / 01:36:36 `D:\GenomeOriginal\Genome.exe` pid `0x5B24`
- 01:36:57 / 01:37:01 `D:\GenomeOriginal\Genome.exe` pid `0x4D84`
- 01:37:45 / 01:37:49 `D:\GenomeOriginal\Genome.exe` pid `0x1FC0`
- 01:37:59 / 01:38:04 `D:\GenomeOriginal\Genome.exe` pid `0x2A2C`
- 01:38:14 / 01:38:18 `D:\GenomeOriginal\Genome.exe` pid `0xA38`
- 01:38:27 / 01:38:30 `D:\GenomeOriginal\Genome.exe` pid `0x3BAC`
- 01:39:03 `D:\GenomeOriginal\genome_new_pc9\Release_PC9\Genome.exe` pid `0x12C8`

Still-present dumps `Genome.exe.8128.dmp`, `Genome.exe.10796.dmp`, `Genome.exe.2616.dmp` and `Genome.exe.15276.dmp` record exception `0xE0434352`, first parameter `0xFFFFFFFF80070057` = HRESULT `E_INVALIDARG`. Companion dumps record `0xC000041D`. UTF-16 command-line hits in those dumps contain `D:\GenomeOriginal\Genome.exe` and do not contain `-compiledprojects`. Dump `Genome.exe.4808.dmp` is the PC9 path and the same `E_INVALIDARG` first parameter. Cause of the crash remains unassigned. This is a launch blocker, not a captured entity record.

### 18.2 Disposable copy remains the no-edit control

`D:\Data\testLevel_DEC23` hashes still match §16.2. Source `D:\Data\testLevel` hashes for the same control files are unchanged.

| File | Size | SHA-256 |
|---|---:|---|
| `Projects.prj` | 269 | `D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D` |
| `G3_World_01\G3_World_01.wrldatasc` | 109 | `97E9A77EFFBA00155557DD8C221AB6E23F66C460133A23EFAF529D053D9FB4B8` |
| `testLevel01.secdat` | 63 | `1BEB09D0FE4234A73804DC7A02B7F3BF58DFB3312DB3B27FE8E01D0AE9A4845C` |
| `testLevel01.lrent` | 217 | `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8` |
| `testLevel01.lrentdat` | 8636 | `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E` |
| `testLevel01.node` | 34924 | `769C288C5062F5F7797DED7A96A32337104D03630D2CE0B7453F31D45F011074` |
| SysDyn `.lrentdat` | 420918 | `EA1F214C83AA8876A72AF9E47AB16A1895D6DBF2F1DE09FAE2C7E6BEB35F149E` |
| `D:\Data\Data\Templates\NPC\_NPCs\Rebells_Paladin_02.tple` | 15989 | `B230B0D9C838316C61D78011D7E7F93155A1E973F662F7F41527C94453F6E1F0` |

`testLevel01.lrentdat` still opens as the empty 0-entity baseline. No new Paladin GUID, creator stamp, parent, transform, sector registration or entity byte span exists. No byte range is classified measured/copied/derived because no editor-produced record was obtained.

### 18.3 Repeatable later procedure

This procedure is recorded for a later session in which Genome actually stays open. It is not a current user action. §16.4 step 2 path `D:\Data\Data\Genome.exe` is obsolete.

1. Confirm Genome is closed. Do not save `D:\Data\testLevel`. Use only `D:\Data\testLevel_DEC23`.
2. Start `D:\GenomeOriginal\Genome.exe` with working directory `D:\GenomeOriginal` and no `-compiledprojects` argument, only after a launch that remains open.
3. **Load Project** → `D:\Data\testLevel_DEC23\Projects_compiled\Projects.prj`.
4. Activate `G3_World_01` if needed. In **Sector Admin** select `testLevel01` so its dynamic layer is active.
5. **Template Admin** → `Rebells_Paladin_02`. Place at a recorded transform such as `100, 0, 100`.
6. **Save World**. Close Genome fully.
7. Re-hash every changed file under the copied `Projects_compiled`, at minimum `testLevel01.secdat`, `.lrent`, `.lrentdat`, `.node`, SysDyn siblings, `Projects.prj` and `G3_World_01.wrldatasc`.
8. Record new entity GUID, name, stamp16, parent, transform, sector, entity/link counts and the new record byte span. Compare with this no-edit control.
9. Reopen the same copy in Genome and confirm persistence. Original Gothic 3 load remains a later separate copy step.

### 18.4 Open questions after DEC-35

- Actual before/after hashes of a newly instantiated Paladin. U
- New entity GUID, stamp, parent, transform, sector and record byte span. U
- Close/reopen persistence. U
- Original Gothic 3 load of a saved copy. U
- Genome launch crash cause. U; diagnosis remains postponed.

DEC-35 is not passed. DEC-23 is not closed. Production factory is not written. No writer code is authorized by this addendum.

## 19. DEC-38 addendum — persisted Dynamic envelope and creator stamp (2026-12-25)

**Ticket:** DEC-38  
**HEAD measurement:** `9690d0d`  
**Rule:** previous §§1–18 are unchanged. Production GWE code, serializer contracts, fixtures and save paths were not edited. Original Genome was not launched, attached, injected, patched or restored. Original game/editor files were not modified. Static Factory and NODE runtime acceptance stay separate open tracks.

### 19.1 Question

Reconcile the persisted Dynamic record prefix on real `.lrentdat` files: `gCEntity` U16 `0x40`, `eCDynamicEntity` U16 `0x53`, optional 20-byte `bCPropertyID` creator stamp, and the shared `eCEntity` body boundary. Trace native read/write order and conditional presence. Record the last four stamp bytes without normalizing them. Identify the remaining offsets that still block a no-donor record writer.

### 19.2 Binaries

| File | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\Gothic 3\SharedBase.dll` | 937984 | `3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4` |
| `D:\GenomeOriginal\Engine.dll` | 10809344 | `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` |
| `D:\GenomeOriginal\Game.dll` | 9706496 | `176777FF2748AFF19CBDFF6D676A017CFB5FFE080C811C3306EF79E3189ECA11` |
| `D:\GenomeOriginal\SharedBase.dll` | 1144320 | `564DE19356495F713CDCED3FAE3E8B49F17B6C25DFF3070C16B5FD915ECD9309` |

Retail image base `0x10000000`. Editor image base `0x180000000`. Editor `Game.dll` exports are `E9` thunks; bodies below are the followed RVAs.

### 19.3 Native write order

Retail `GetVersion@gCEntity` `0x1A7DC0`: `mov ax, 0x40; ret`.  
Retail `Write@gCEntity` `0x66980`: write U16 `0x40` through IAT `0x1024DFC0` `??6bCOStream@@...G`, then IAT `0x1024CC00` `Write@eCDynamicEntity`.

Retail `Write@eCDynamicEntity` `0x229660`:

1. write U16 `0x53`;
2. call vtable `+0x110` `HasCreator@eCDynamicEntity` `0x229E40`, which is `+0x1B4 != 0`;
3. if `HasCreator` is false, call IAT `0x10396F70` `IsValid@bCPropertyID` on `+0x1B8`;
4. write Bool 1 if either test is true, otherwise Bool 0, through IAT `0x10396778`;
5. if creator pointer `+0x1B4 != 0`, write PropertyID from creator `+0x18` through IAT `0x10396F78` `??6...bCPropertyID`;
6. else at `0x2296CB`, if `+0x1B8` `IsValid`, write that PropertyID;
7. always call `Write@eCEntity` `0x226400`.

Retail `Write@eCEntity` writes U16 `0x53`, U16 `1`, then PropertyID at `+0x18` through the same `bCPropertyID` inserter. Shared body therefore starts immediately after the optional stamp.

Retail `SetCreator@eCDynamicEntity` `0x229E50` stores the template pointer at `+0x1B4` and assigns template PropertyID `+0x18` into entity `+0x1B8` through IAT `0x103972D0` `??4bCPropertyID`.

Editor `GetVersion@gCEntity` `0x475AC0`: `mov eax, 0x40; ret`.  
Editor `Write@gCEntity` `0x476DE0` writes that U16, then `Write@eCDynamicEntity` `0x324860`.  
Editor `Write@eCDynamicEntity` writes U16 `0x53`, `HasCreator` vtable `+0x220` (`+0x228 != 0`), optional `IsValid` on `+0x230`, Bool, then PropertyID from creator `+0x30` or from `+0x230`, then `Write@eCEntity` `0x32DFD0`.  
Editor `SetCreator@eCDynamicEntity` `0x325250` stores the pointer at `+0x228` and copies template PropertyID `+0x30` into `+0x230`.

Status B: both save paths emit `0x40`, then `0x53`, then a Bool, then a 20-byte stamp only when the Bool is 1, then the shared `eCEntity` body.

### 19.4 Native read order and conditional presence

Retail `Read@gCEntity` `0x66910` reads U16 version through IAT `0x1024DFCC`. If version `== 2`, it reads a Bool and, when that Bool is 1, a `bCPropertyID` that is then destroyed. Version `0x40 != 2`, so those extra fields are absent on the measured corpus. It always calls IAT `0x1024CC0C` `Read@eCDynamicEntity`.

Retail `Read@eCDynamicEntity` `0x2295C0`:

1. read U16 through IAT `0x10396630`;
2. if version `< 0x53`, read one extra Bool through IAT `0x1039675C`;
3. always read creator Bool;
4. if that Bool `== 1`, read `bCPropertyID` into `+0x1B8` through IAT `0x10396F74`;
5. call `Read@eCEntity` `0x2257F0`;
6. if creator Bool `== 1` and `ms_bEntityPatchingEnabled` byte VA `0x105E3485` is 1, call `PatchWithTemplate`.

Retail `Read@eCEntity` reads U16 and, when version `>= 0x53`, dispatches vtable `+0xB0`.

Editor `Read@gCEntity` `0x476110` uses the same version-`2` test, then `Read@eCDynamicEntity` `0x324780`. Editor `Read@eCDynamicEntity` also reads the extra Bool only when version `< 0x53`, reads the stamp only when the creator byte `== 1` into `+0x230`, then reads the inner `eCEntity` version and dispatches `+0x160` or `+0x168`.

Measured presence rules on wrapped version `0x53` files:

| Condition | Bytes consumed | Corpus |
|---|---|---|
| `gCEntity` version `0x40` | U16 only | 35437 / 35437 |
| `gCEntity` version `== 2` extra Bool / PropertyID | not taken | 0 records |
| `eCDynamicEntity` version `0x53` | no extra Bool | 35437 / 35437 |
| creator flag `0` | no stamp; body at record+5 | 463 |
| creator flag `1` | 20-byte stamp; body at record+25 | 34974 |
| creator flag other | native read would skip the stamp | 0 |

Native read tests creator `== 1`. Current GWE `ReadLrentEntity` treats any nonzero byte as a stamp. On this corpus the two rules consume the same bytes. Status B for the measured `0`/`1` flags. Status U for any future flag other than `0` or `1`.

### 19.5 Wrapped corpus census

Loose `D:\Data\Data\Projects_compiled`: 115 `.lrentdat`, 97 wrapped walks succeeded, 18 failed for the already documented stub / tableless / unwrapped reasons. Successful walks: 35437 entities, 34974 stamps. `D:\GenomeOriginal\Data\Projects_compiled` matched those counts and hashes.

| Field | Measured |
|---|---|
| `gCEntity` version | `0x40` on all 35437 |
| `eCDynamicEntity` version | `0x53` on all 35437 |
| creator flag | `0` = 463, `1` = 34974 |
| first entity flag | `0` on all 97 files |
| body delta flag 0 | 5 |
| body delta flag 1 | 25 |
| inner `eCEntity` version | `0x53` on all 35437 |
| next U16 | `1` on all 35437 |
| stamp tails | `00000000` on all 34974 |
| entity GUID tails | `00000000` on all 35437 |

Flag `0` is not only the first `RootEntity`. 366 later records also have flag `0`: 362 additional `RootEntity` names, plus `World_MCP`, `G3_World_Border_001`, `G3_World_Border_Demo_001` and `LowPoly_MCP`.

Live `D:\Gothic 3\Data\Projects_compiled` currently holds a reduced pack: 3 `.lrentdat`, 2 wrapped successes, 6 entities, 4 stamps, same envelope versions and zero tails. Live Paladin file is absent. Live SysDyn `.lrentdat` size 420918 SHA-256 `EA1F214C83AA8876A72AF9E47AB16A1895D6DBF2F1DE09FAE2C7E6BEB35F149E` is not the editor Data SysDyn file size 80217253 SHA-256 `189368B25D9A9BD8DB65241B1CCC19AEB07B6264A395CA830AD5C8CCA28F2319`.

### 19.6 Real record controls

Paladin file `G3_Myrtana_01_Vangard_NPC_01.lrentdat` size 741029 SHA-256 `D4ED28FCAF026262C84E59E84EC36638D598679339B7B75C20C87B72F9298A6B`. entityCount 212. Prefix `40 00 53 00` hits 212.

Entity 0 `RootEntity` start 152, flag 0, body 157, GUID offset 161, span 303:

```
152: 40 00 53 00 00 53 00 01 00 ED 68 AE C6 63 5B CD 45 96 55 31 4B 3C 7E 0B 3E 00 00 00 00
```

Entity 1 `Paladin_02` start 455, flag 1, stamp offset 460, body 480, GUID offset 484, classCount offset 774, span 6569:

```
455: 40 00 53 00 01 8D C4 D8 3E 7F 43 C6 48 8D 13 B2 A0 8B 1A 2C C4 00 00 00 00 53 00 01 00 9C 67 9A 3B 7F 82 1E 4D 96 E2 25 5E CF FB 86 DB 00 00 00 00
```

| Offset | Bytes | Field | Status |
|---:|---|---|---|
| 455 | `40 00` | `gCEntity` `0x40` | B |
| 457 | `53 00` | `eCDynamicEntity` `0x53` | B |
| 459 | `01` | creator flag | B |
| 460 | `8DC4D83E7F43C6488D13B2A08B1A2CC400000000` | 20-byte stamp | B for bytes; tail meaning U |
| 480 | `53 00` | shared `eCEntity` `0x53` | B |
| 482 | `01 00` | next U16 `1` | B for value |
| 484 | `9C679A3B7F821E4D96E2255ECFFB86DB` | entity GUID | B |
| 500 | `00000000` | GUID tail | B for bytes; meaning U |
| 504 | `01 01 00 01 00 01 01` | 7 flag bytes | R |
| 511 | F32 `1.0` | | B for value |
| 515 | `01 00 00 00 00 00` | | R |
| 521 | name index | `Paladin_02` | B |
| 523 / 587 | world / local matrices | placed transform | B for size |
| 651 / 699 | tree / node bounds | | B for size |
| 755 | 19-byte trailer, timestamp `0x241` | | B for timestamp DWORD; neighbours R |
| 774 | classCount 16 | | B |

Entity 2 `Head_Hero_05_S08` start 7024, flag 1, stamp `E07A22D71EF558459794111D5C959C5500000000`, GUID `973D3FFBB256694CBFFCE631B18C4B3D`, 3 classes.

CPT `CPT_Quest_NPC_01.lrentdat` size 15476 SHA-256 `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557`. Entity 0 flag 0 at 152. Entity 1 `CPT_Goblin_01` start 455, stamp `820947DF2C02CC4DA0C14BAB3EAC307200000000`, GUID `7C3593F96AE78F4C9C0585EEEC1B1A22`, body 480. Goblin stamp remains Ambiguous.

Ardea `G3_Myrtana_01_Ardea_NPC_01.lrentdat` size 277498 SHA-256 `DD0B5005AE87028F7A7264485537960C1DE3E18F4F352987FAC2DB3027E923BD`. Entity 1 `Ardea_Orkboss` start 455, stamp `E84514D11B9222428D52195AEC57247C00000000`, GUID `089BB7D182CBC042913DA7931F3D74AF`.

Editor SysDyn controls:

| Name | Start | Flag | Stamp | GUID |
|---|---:|---:|---|---|
| `World_MCP` | 455 | 0 | absent | `7D1CCBD0BC24884D8FCB75CE15A713C7` |
| `PC_Hero` | 1595670 | 1 | `96455C87CFD20D4BB82E2F641734434200000000` | `054D6E4A5F059340BC5C2CA0CCA66745` |
| `PC_Camera` | 1687953 | 1 | `D1848C6F8AB4FE418B5AB156AE83BC8900000000` | `CA267D02866EFE44A88F0B338696685A` |

Disposable `D:\Data\testLevel_DEC23\...\testLevel01.lrentdat` size 8636 SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E` still has entityCount 0 and zero `40 00 53 00` hits.

### 19.7 Other `.lrentdat` envelopes, not this `0x53` prefix

These files are recorded so they are not forced into the wrapped `0x40`/`0x53` reader.

- G3_StartUp SysDyn size 6229 SHA-256 `B27581FF140DB0849AB7B7A64D8C9156302F9EAD0F6CE56073B44CECF21704A8` starts `01 00 01 01 00 01` and has zero `40 00` hits.
- Faring VFX size 551 SHA-256 `D85D0DB0FDB3A809D11AB578A70086C6142C0E60A6DB450769C997ABD3D9FEA8` is unwrapped `GENOMEDL` version `0x38`. First record at 238: `40 00 01 00 00 00 3F 00 01 00` + GUID `38C352BE7E5E194FB031CC9BC46623D9` + tail `EAB00000`. That tail was not normalized.
- MoraSul Temple Lights size 42976 SHA-256 `2520CDF30EF95A17FEAD9A8DF97D9D6ECE8C5B1B9896691FE3C1A1BD49039319` is the same `0x38` envelope. 92 records, 91 stamps, measured GUID and stamp tails all `00000000`.

The `0x38` family is a separate envelope. It does not change the wrapped `0x53` census.

### 19.8 Creator-stamp last four bytes

`bCPropertyID` is 16 GUID bytes plus DWORD at `+0x10`.

| Function | Retail | Editor | Measured |
|---|---|---|---|
| `CreateRandom` | `0x5D830` | `0x6CD30` | `CoCreateGuid`, store 16 bytes, DWORD 0 at `+0x10` |
| `IsValid` | `0x5D810` | `0x6CD10` | tests only the four DWORDs of the 16 GUID bytes |
| `Read` | `0x5D9E0` | `0x6CFB0` | read 16, read 4 into `+0x10`, then store 0 at `+0x10` |
| `Write` | `0x5DA10` | `0x6D000` | write 16, then write the live DWORD at `+0x10` |

Retail `??0eCEntity` `0x221030` calls IAT `0x10396F6C` `CreateRandom` on `+0x18`. Instantiate does not copy the template GUID into the new entity GUID.

On the wrapped `0x53` corpus every stamp tail and every entity GUID tail is `00000000`. Wrapped TPLE parse: 6129 files, helper GUID tails `00000000` = 6129, non-helper GUID tails `00000000` = 11557, `RefTemplate` tails `00000000` = 5642, nonzero tails 0. One wrapped TPLE failed the same truncated size already listed in the TPLE passport. Paladin non-helper GUID at offset 1114 is `8DC4D83E7F43C6488D13B2A08B1A2CC400000000`, uniqueHits=1.

The last four stamp bytes are the serialized `bCPropertyID` DWORD at `+0x10`. After `Read`, that in-memory DWORD is 0 even if the file bytes were nonzero. `Write` emits the live DWORD. `SetCreator` copies the template PropertyID, including its current `+0x10`. `IsValid` ignores the DWORD. Stamp identity remains the first 16 bytes.

A nonzero semantic name is unproven. Tails were not normalized. `CreateRandom` is measured as the constructor path that zeros `+0x10` on a new entity GUID. That measurement is not a selected GWE writer policy for stamp tails, GUID tails, or any other new-instance field.

Status B for the 20-byte layout and the measured zero tails on wrapped `0x53` records and wrapped TPLE headers. Status U for any nonzero-tail meaning. Faring `0x38` GUID tail `EAB00000` stays a separate measured exception.

### 19.9 Current GWE reader

`WorldFile.ReadLrentEntity` consumes two U16s, one creator byte, optional 20 stamp bytes, then `ReadEntityCommon`, which requires `eCEntity` U16 `0x53`. On Paladin entity 1 that cursor is `0x40` at 455, `0x53` at 457, flag at 459, stamp 460..479, body `0x53` at 480. The reader already consumes the persisted envelope. It does not assert that the first U16 equals `0x40`. This addendum does not change that parser.

### 19.10 Remaining gaps before a no-donor record writer

A no-donor writer still lacks a measured editor-produced record and still lacks proven file values for these Paladin-relative offsets. The same relative layout holds on CPT, Ardea, `PC_Hero` and `PC_Camera`.

| Gap | Paladin entity 1 offset | Status |
|---|---:|---|
| Editor-produced new record after Genome save/reopen | whole span | U; DEC-35 / DEC-23 not passed |
| New entity GUID | 484, 16 bytes | constructor `CreateRandom` is measured; file-writer policy not selected |
| GUID tail | 500, 4 bytes | measured `00000000`; nonzero meaning U |
| Stamp tail | 476, 4 bytes | measured `00000000`; nonzero meaning U; do not assume `CreateRandom` zeros are the stamp policy |
| Common-body 7 flag bytes | 504 | R |
| Common-body 6 bytes after scale | 515 | R |
| World / local matrices | 523 / 587 | placement values, not TPLE identity |
| Tree / node bounds | 651 / 699 | derived values unproven for a new instance |
| Trailer around timestamp | 755, 19 bytes | timestamp DWORD B; neighbours R |
| Class payload bytes after TPLE conversion / patch | from 778 | preparation conversion is not a saved record |
| Parent link index pair | after last entity | U for a newly inserted Paladin |
| String-table growth for a new name | table | not measured on a new save |
| Flag `0` records such as `World_MCP` | creator byte | writer cannot assume every non-root record has a stamp |

`TryPrepareDynamicEntity` remains preparation only. No production writer was written. DEC-17, DEC-23, DEC-28 and DEC-35 stay not accepted. Static Factory remains blocked per DEC-27.

### 19.11 Open questions after DEC-38

- Editor-produced Paladin record bytes. U
- Semantic name of a nonzero `bCPropertyID` `+0x10` DWORD. U
- Common-body flag / trailer semantics at Paladin offsets 504, 515 and 755. R
- Whether a future writer copies measured tails, emits constructor zeros, or uses another proven rule. Implementation owner: ChatGPT. This pass did not choose a policy.


## 20. DEC-41 / DEC-42 implementation corrections (2026-12-25)

### 20.1 Creator flag reader correction

DEC-41 changed `WorldFile.ReadLrentEntity` to consume the optional 20-byte creator stamp only when the creator byte is exactly `1`, matching native `Read@eCDynamicEntity`. Regression coverage mutates a no-stamp Paladin RootEntity flag to `2` and verifies the no-stamp branch, unchanged GUID offset and byte-identical round-trip. Commit `8ec76d7`; test `4f5e596`. DEC-41 independent build/harness validation is recorded in `AGENTS.md` and passed on `fb8d3c2`.

The earlier §17.6 and §19.4/§19.9 statements describing the old `!= 0` GWE behavior are historical snapshots, not current source behavior. Current source uses `r.U8() == 1`.

### 20.2 TPLE creator identity provenance

`PreparedDynamicEntity.TemplateCreatorStamp` now retains the exact 20 bytes from the non-helper TPLE header identity. This reflects measured native `SetCreator` behavior and Paladin TPLE-to-LRENTDAT byte equality. It is provenance only; it does not select optional-stamp presence or tail serialization policy. Commits `19043ea`, `33073f5`, `2fa8b79`.

### 20.3 Sector Data disk authority

`BeginPayload` no longer merges unsaved scene insertions into parsed source-file rows. Sector Data displays only entities physically present in the selected file; unsaved objects appear after save and payload refresh. Commit `3ecaa25`. Independent DEC-40 audit remains open.

### 20.4 Diego bundle delete

Create Diego writes Diego + Stand + Head + Body. Scene Delete/X only removes viewport items, so a meshless Diego/Stand leftover can remain in the `.lrentdat` and in Sector Data. `WorldFile.TryDeleteEntityBundle` deletes that bundle from the Dynamic layer. Evidence: [../lrentdat/ENTITY_DELETE.md](../lrentdat/ENTITY_DELETE.md).

### 20.5 Human NPC dress factory

After Diego create/delete/game spawn were accepted, the next NPC path writes a named human from chosen Head/Body TPLEs and TreasureSet weapon/inventory. MASTERHUMAN remains unwritable with the current seed writer. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.6 Human NPC card paper-doll form

The listing dress dialog was rejected. **New NPC...** now opens a paper-doll card form: appearance silhouette, equipment slots, chest inventory, and card pickers with `-` quantity `+`. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.7 Human NPC slave paper-doll form

The 01:18 card form was corrected. **New NPC...** opens on `Body_Slave` / `Head_Slave_01_S00`. Body, wrists, head, neck and face are clickable. Chosen visuals replace the open-window parts. Left and right vertical cards hold melee weapons. The left shield card clears the left-hand weapon. A ranged card sits beside the right hand. Quantity is only in the chest. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.8 Human NPC slave form corrections

The 02:32 slave form was corrected. Chest quantity sits under the icons. The extra Add item button is gone. Hand cards follow a front-facing figure. The doll is one full-height front NPC. Wrist hits and icon captions are gone. Skills are excluded from the chest. Helmet visuals prefer `ResourceFileName`. Weapons and shields raster vertical and front-facing. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.9 Human NPC slave form 02:59 corrections

The 02:59 slave form was corrected. Ring, hair, beard and helmet cards keep the previous front view and flip vertically. Bows and crossbows raster toward the viewer. A two-handed weapon clears the other hand and the shield. The doll is larger. Captions sit under icons outside the doll, except armor, hair, helmets and beards. Beard is a catalog part written as a child in slot 4. Forehead, chin and crown are the hair, beard and helmet hits. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.10 Human NPC slave form 03:29 corrections

The 03:29 slave form was corrected. Hair, beard and helmet cards use the Mesh Admin camera and then flip vertically. Forehead, chin and crown highlights follow the head contour. The face contour opens the head picker. A chosen helmet draws on the NPC preview only. Rings tilt 45 degrees away from the viewer. Destination sits after the NPC name. The doll is larger, weapon and shield cards are taller, the wallet sits on the right, and amulet plus both rings form a left vertical row. Mesh previews keep the gray background. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.11 Icon captions stay on one line

Icon captions on the New NPC form and card picker stay on one line with no wrapping. Caption width is 240 so names such as `It_Weapon_Ranged_Bow_Army_Composite_01` fit. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.12 Human NPC slave form 03:51 corrections

The 03:51 slave form was corrected. Destination is a dropdown after the NPC name. The window is smaller and fixed in height, with no main-form scroll. Weapon and shield cards occupy the former jewelry and chest places. The chest is back in the inventory column. Amulet and rings sit on the neck and wrists. Helmet, beard and hair pictograms sit above the NPC. Card rasters restore the previous view and add the Static Entity 180 degree vertical-axis yaw. Heads keep one template per visual and include the female Babe head. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.13 Human NPC slave form 04:10 corrections

The 04:10 slave form was corrected. The amulet sits higher toward the neck and the rings stay on the wrists. Helmet, hair and beard cards raster at 45 degrees with the 180 degree vertical-axis yaw. Ring cards raster at 45 degrees facing forward. The chest picker marks cards, shows quantity under each icon, and fills inventory only on Done. The sector dropdown uses the application chrome. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.14 Human NPC slave form 18:23 corrections

The 18:23 slave form was corrected. Helmet, hair and beard cards raster like Create Static Entity. Picker cards stay one size in five columns and every card is captioned. Armor cards raster the worn body mesh instead of the inventory packet. Arrow and bolt stacks are in the Ranged Weapon chest bucket. The search box is shorter, and a ListView to its right filters the sixteen named categories. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.15 Human NPC slave form 19:12 corrections

The 19:12 slave form was corrected. A chosen helmet, hair or beard draws seated on the current head, using the same file-space seating as the scene. Hair and beard card menus draw each style on that head. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).

### 20.16 Human NPC slave form 19:19 corrections

The 19:19 slave form was corrected. Potion, drink, plant, arrow and bolt cards raster vertically like swords. Picker categories sit in a dropdown instead of a horizontal list. The chest has a Plants category. Evidence: [HUMAN_NPC_DRESS.md](HUMAN_NPC_DRESS.md).
