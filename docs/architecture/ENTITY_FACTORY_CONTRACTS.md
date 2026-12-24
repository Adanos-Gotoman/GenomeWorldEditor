# Entity Factory Contracts — design boundary

**Date:** 2026-12-24  
**Branch:** `gwe_projectStruct`  
**Owner:** ChatGPT  
**Evidence inputs:** DEC-18 `docs/re/entity_factory/README.md`; DEC-19 `docs/re/static_entity_factory/README.md`; NODE reader/runtime passports.  
**Status:** architecture contract only. No production writer or no-donor factory is claimed.

## 1. Purpose

Define separate creation contracts for genuinely new Dynamic and Static world objects. The editor must eventually create both without copying an existing serialized entity record. Existing donor-clone insertion remains a supported compatibility path and is not replaced by these factories.

A mesh visible in the viewport, an in-memory runtime object, or a copied donor record does not satisfy factory acceptance.

## 2. Evidence boundary

### Dynamic (DEC-18)

Measured:
- Runtime instantiate path: `CreateDynamicEntity` → `CreateFromTemplate` → `PatchEntity(entity, 1, 0)`.
- New Entity GUID uses `CreateRandom` / `CoCreateGuid`.
- Dynamic creator stamp is written by `eCDynamicEntity`; `.secdat` references the dynamic layer and `.lrentdat` carries dynamic records.
- Runtime save-order primitives are measured.

Not yet proven:
- A complete GWE writer for a newly instantiated dynamic entity.
- Exact editor PE32+ save parity and required outer wrappers for all supported dynamic records.
- A uniquely resolved creator-stamp case that survives save/reopen and loads in original Gothic 3.
- Save/reopen and original-game playtest.

### Static (DEC-19)

Measured:
- `CreateSpatialEntity` / `eCSpatialEntity` construction and static geometry-layer save path.
- `.node` geometry records are listed by `.secdat`; static writer emits its own GENOMFLE / NODE record sequence.
- Retail static corpus includes `eCVisualMeshStatic_PS` and collision-bearing records without a dynamic creator stamp.

Not yet proven:
- A retail/editor placement path that creates a new static mesh record from a resource without an existing donor.
- Editor PE32+ create/save path.
- A complete no-donor static entity record contract, including property sets, collision, spatial registration and resource dependency updates.
- Save/reopen and original-game playtest.

### NODE 0x38 / 0x48

The bounded reader passes the seven-file corpus, but runtime `ReadNodesV56` parity, nested collision tails and writer behavior remain open. Do not route production Sector Data/world loading through this reader until the runtime framing and compatibility gate is explicitly accepted.

## 3. Separate public contracts

The names below are design-level names, not existing APIs. Implementation must align with the repository's actual project/layer abstractions after code review.

### 3.1 Dynamic creation request

A future dynamic request must identify:
- A uniquely resolved non-helper TPLE (Missing/Ambiguous/Invalid are explicit failures).
- Target world and dynamic layer/sector context.
- Parent relationship (normally the dynamic root, where proven).
- Requested world transform and optional name override, with explicit policy for whether template transform/name is retained.
- Source template identity and preserved Property Set payloads.

Required result:
- Newly generated entity GUID, distinct from the template GUID and all existing entity GUIDs.
- Creator stamp only when the exact source template identity and stamp semantics are proven.
- Dynamic record plus all required layer/sector index updates.
- Explicit list of files changed and a validation report.

### 3.2 Static creation request

A future static request must identify:
- A resolvable static visual resource (resource path and resource identity where the format requires it).
- Target world and geometry layer/sector.
- Requested transform.
- Explicit collision policy: none, resolve existing collision resource, or a separately validated collision-generation path.
- Material/visual dependencies and optional source template only if editor/runtime evidence proves it is required.

Required result:
- New spatial/static entity GUID and valid static Property Set payloads.
- Correct geometry-layer and NODE membership, Root/parent relationships and spatial bounds.
- Resource dependencies resolvable after reopen.
- Collision-bearing objects accepted only after independent collision round-trip.
- Explicit list of files changed and a validation report.

Static creation must not be implemented as "dynamic creation minus creator stamp". Dynamic creation must not be implemented by serializing a static NODE record into `.lrentdat`.

## 4. Shared low-level services — only where proven

Potentially shared services:
- GUID allocation and uniqueness checks.
- Transform conversion and validation.
- Resource identity/resolution.
- Bounds calculation.
- Parent/child relationship validation.
- Atomic multi-file save plan and rollback.
- Round-trip diagnostics.

Do not force a shared serialized Entity DTO or writer. The two formats have distinct entity classes, layer ownership, wrappers, creator-stamp semantics and persistence files. Share utilities only when tests and measured evidence show identical semantics.

## 5. Proposed internal boundaries

Keep these responsibilities separate:

1. **Request validation:** reject missing, ambiguous or invalid template/resource references before modifying scene or files.
2. **Runtime/model construction:** create the in-memory entity model with correct type and property-set semantics.
3. **Layer registration:** attach to dynamic or geometry layer and maintain sector/root relationships.
4. **Serialization:** write the appropriate native format using a version-specific writer.
5. **Project manifest update:** update the exact sector/world index files required by evidence.
6. **Round-trip verifier:** reopen from disk and compare identity, transform, hierarchy, property sets, resources and collision.
7. **Commit/rollback:** stage all files, validate them, then atomically replace; never leave a partially updated world.

No production implementation may skip a boundary by directly editing opaque byte arrays in the UI layer.

## 6. Implementation gates

### Gate A — evidence complete
- Grok completes DEC-20 dynamic writer/editor parity and DEC-21 static editor placement/no-donor investigation.
- All claims cite module/RVA, caller chain, file samples, offsets and confidence.
- Ambiguous creator stamps and unknown tails remain explicit blockers.

### Gate B — model and writer design
- ChatGPT maps the measured record contracts onto current GWE classes.
- Synthetic bounded fixtures cover valid, truncated, ambiguous and malformed cases.
- Writers preserve unsupported/opaque payloads exactly where required.

### Gate C — copied-project round-trip
- Dynamic: create from a uniquely resolved TPLE with no donor, save, close, reopen, compare GUID/stamp/property sets/parent/transform.
- Static: create from a resource with no donor, save, close, reopen, compare GUID/property sets/parent/transform/resource dependencies; collision-bearing static case separately.
- Verify every modified `.secdat`, `.node`, `.lrent`, `.lrentdat` or other file against measured save order.

### Gate D — original game
- Both object kinds load in original Gothic 3.
- Static collision is verified in-game if collision is claimed.
- Only then mark the respective Factory accepted.

## 7. Immediate ownership

- **Grok DEC-20:** dynamic writer and editor PE32+ parity; uniquely resolved TPLE save/reopen experiment; do not modify GWE production code.
- **Grok DEC-21:** static editor PE32+ placement/creation path; find a genuine no-donor static placement route or explicitly document why it cannot be produced; do not modify GWE production code.
- **Grok DEC-22:** NODE 0x38/0x48 runtime framing parity and writer contract, including nested collision tails; keep separate from Factory implementation.
- **ChatGPT:** audit current model/layer/save abstractions, design factory service boundaries, implement only after evidence gates are met. Preserve donor-clone insertion.

## 8. Current GWE code audit (2026-12-24)

The following are confirmed code facts on the current branch; they are not claims of native factory completion.

### Existing reusable pieces

- `TemplateFileReader.Document` exposes non-helper/helper headers, template GUID/name/RefTemplate, world/local matrices, Property Set names and exact `PropertySetBlob.RawData`. The reader is read-only and preserves source payload bytes.
- `WorldFile.TryConvertTemplatePropertySet` converts one TPLE Property Set block to the WorldFile class-block layout: it removes the six-byte TPLE wrapper, remaps known string-table references and requires the remapper to consume the converted block exactly. Unknown class tails remain opaque unless a class-specific remapper exists.
- `WorldFile.EntityBody` models entity name, 16-byte GUID, parent GUID/name, entity creator stamp, outer creator flag/stamp, disable-patch flag and parsed class bodies. `BodyOf(index)` extracts this information from an existing entity. It is an inspection/conversion model, not yet a complete standalone Entity constructor or writer.
- `TemplateCreatorStampResolver.Resolve` explicitly distinguishes Unique, Missing, Ambiguous and Invalid. Duplicate TPLE GUIDs must not be resolved by selecting the first candidate.
- `SecDat.Read/Write` handles sector lists for dynamic `.lrentdat` stems and static `.node` stems. Its current writer emits a GENOMFLE wrapper and string table, but it does not by itself create or serialize either entity kind.

### Existing save path and limits

- `SectorSaveService.Write` handles `.node` and `.lrentdat` source files. A `.lrent` is logged as a stub; dynamic entities are stored in the sibling `.lrentdat`.
- For a non-empty `.node` / `.lrentdat`, new scene objects are inserted by `InsertMissing`; for a small/empty file, `SeedEmpty` tries to adopt a donor. The code audit in DEC-19 shows these insertion paths depend on existing donor records.
- The service also patches matrices, bounds, local transforms, links, collision-related data and writes a single selected file. This is not yet a transaction across all files required by a complete new-entity operation.
- `TryConvertTemplatePropertySet` is a useful bridge for future dynamic creation, but it does not supply entity framing, correct dynamic layer root/parent, creator stamp selection, `.lrentdat` wrapper or `.secdat` registration.
- Static creation additionally needs a real no-donor static Property Set construction path and geometry-layer/NODE serialization; no such path is established by the current audited pieces.

### Consequence for implementation

Do not bolt a new factory directly into `SectorSaveService.Write`. First isolate format-specific builders/writers and a multi-file save plan. Reuse the current template parser, stamp resolver, class-block converter and sector index reader/writer behind explicit validation. Keep the existing donor insertion path as a separate fallback/compatibility operation, not as the factory implementation.

### `WorldFile.Bytes()` — an important existing serialization boundary

- `WorldFile.Bytes()` is the current serializer for the already-parsed 0x53 `.node` / `.lrentdat` model. It rebuilds the entity count, emits each non-deleted raw entity record, remaps and emits parent-child link indices, writes the link terminator, and preserves or rebuilds the string-table tail depending on `TableChanged`.
- This is a useful native-format persistence primitive, but it does **not** construct a new entity record. It only emits bytes from the existing `Raw` list. `CloneLike`, `AdoptRoot`, `AdoptForeign` and `TakeNodeEntities` still obtain entity bytes from a donor record.
- Consequently, a no-donor factory may be able to target `WorldFile`'s in-memory model and `Bytes()` once it has an evidence-backed entity-record builder. The builder must populate all framing fields, raw entity bytes, spans, identity, transforms, class payloads and link entries consistently; simply adding an `Entity` object to `Ents` is insufficient.
- Added corpus regression assertions for unchanged byte-identical `Bytes()` round trips across SHyb static NODE, CStat static NODE, CPT dynamic LRENTDAT and Paladin dynamic LRENTDAT (91cfe3b). Grok subsequently ran Formats.Tests successfully (exit 0) and independently dumped all four files: firstDiff = -1 for each, with matching sizes and SHA-256 values recorded in `AGENTS.md` under “Grok result — WorldFile 0x53 serializer baseline”. This validates only no-edit 0x53 round trips, not no-donor creation or NODE 0x38/0x48.

## 9. Native WorldFile record framing audit — 0x53

This section records the exact structure consumed by the current `WorldFile.Open` parser. Fields described as skipped/opaque are deliberately not assigned semantic names. These are parser observations, not proof that arbitrary new values may be emitted.

### 9.1 Shared `eCEntity` body (after the format-specific envelope)

The current `ReadEntityCommon` consumes:

1. Entity version `U16` (currently required to be `0x53`).
2. A second `U16` (currently opaque).
3. GUID: 16 bytes.
4. 20 opaque bytes.
5. 7 opaque bytes.
6. One `F32`.
7. 6 opaque bytes.
8. Length-prefixed string: entity name.
9. World matrix: 16 `F32` values (64 bytes).
10. 64 opaque bytes.
11. Tree bounds: min/max `Vec3` (24 bytes).
12. 24 opaque bytes.
13. Node bounds: min/max `Vec3` (24 bytes).
14. 32 opaque bytes.
15. `F32`, `U8`, `F32`, `U32`, `F32`, then 2 opaque bytes.
16. Property Set count `I32`, followed by that many class records.

Each class record is parsed as: `U16`, 6 opaque bytes, length-prefixed class name, 5 opaque bytes, then a size-bounded class body. The class body contains `U16`, property count `U32`, then properties (name string, type string, `U16`, payload size `I32`, payload bytes), ending with `U16`. The current parser bounds the class body and each property payload, but the opaque bytes still require class/version-specific evidence before a constructor can emit them.

### 9.2 Dynamic LRENTDAT envelope

Before the shared body, `ReadLrentEntity` consumes:
- `U16`, `U16`;
- creator-present `U8`;
- if set, a 20-byte entity creator stamp;
- then the shared `eCEntity` body.

The sibling `.lrent` is treated by `SectorSaveService` as a stub; dynamic records are written to `.lrentdat`. The `.secdat` sector index lists the dynamic `.lrentdat` stem.

### 9.3 Static NODE envelope

Before the shared body, `ReadNodeEntity` consumes:
- outer-creator-present `U8`;
- disable-patch `U8`;
- spatial-record version `U16`;
- entity-creator-present `U8`;
- optional 20-byte entity creator stamp;
- 24 + 60 opaque bytes;
- then the shared `eCEntity` body;
- optional 20-byte outer creator stamp when outer-creator-present is set and disable-patch is false.

Static `.node` membership is indexed through the geometry-layer sector list in `.secdat`.

### 9.4 File-level links and serializer constraints

- The parser records each entity's exact raw span in `Raw`; `Bytes()` emits these raw spans in order for non-deleted entities.
- Links are pairs of signed 32-bit entity indices, terminated by `(-1, -1)`. `Bytes()` remaps indices after deletion and omits links whose endpoints were deleted.
- The string table is located through the absolute offset stored at byte offset 10. If `TableChanged` is false, `Bytes()` copies the original table tail; if true, it rebuilds the table and remaps only through the existing mutation helpers.
- `CloneLike` changes the donor's GUID, matrices and spatial bounds but retains its entire class payload. It cannot prove a no-donor constructor.
- `AdoptRoot` and `AdoptForeign` copy a donor record into another document, with table compatibility/remapping. They cannot prove a no-donor constructor.

### 9.5 Consequence for factory implementation

A future builder cannot be a single `EntityBody -> byte[]` routine. At minimum it needs:
1. A format-specific envelope builder (`StaticNodeRecordBuilder` versus `DynamicLrentdatRecordBuilder`).
2. A shared `eCEntity` builder only for fields proven identical and with explicit versioned/opaque-field policies.
3. A Property Set builder that emits valid class headers, property records, class terminators and preserved opaque tails.
4. A document mutation API that appends `Entity`, raw record, deleted=false and link entries atomically.
5. A multi-file save plan for the matching `.node`/`.lrentdat` and `.secdat` registrations.

Do not implement the builder by filling guessed zeroes for opaque fields. A new record must first be derived from a measured native creation/save experiment or a fully understood editor-produced record, and then pass save/reopen and original-game load.


## 10. Prepared TPLE input versus serialized record — provenance boundary

This table is an implementation boundary, not a claim that similarly named fields share a binary layout.

| Prepared input | Source/evidence | Serialized destination | Current status |
|---|---|---|---|
| Instance GUID | Caller-supplied 16 bytes | Shared eCEntity body GUID slot (16 bytes) | Slot measured; generation/identity policy for a new instance remains an explicit factory decision |
| Instance name | Caller-supplied string | Shared body length-prefixed name | Slot measured; writer must use destination string-table semantics |
| World matrix | Caller-supplied 16 floats | Shared body 16-float world matrix | Slot measured; transform convention/parent composition must be verified |
| Template GUID/name | TPLE non-helper header | No proven direct shared-body slot | Retain as provenance; do not silently substitute for instance GUID/name |
| Template local matrix | TPLE non-helper header | No proven direct shared-body slot | Retain as source default/evidence only |
| Enabled/render/collision/processing flags | TPLE non-helper header | Candidate common-body fields are within opaque regions; no 1:1 mapping established | Retain as defaults only; do not emit into guessed offsets |
| RenderAlpha / InsertType / LastRenderPriority | TPLE non-helper header | Candidate common-body fields are within mixed typed/opaque tail; exact mapping unproven | Retain as defaults only |
| Property Sets | TPLE class blocks | Shared body class records | Wrapper conversion and string-index remapping implemented; class/property opaque bytes still need version-specific audit |
| Creator stamp | Native dynamic envelope | Optional 20-byte bCPropertyID before shared body | Layout and CreateRandom behavior audited; policy for new instance not selected |
| Dynamic envelope versions | Native writer/reader | gCEntity 0x40 then eCDynamicEntity 0x53 | Native save/load chain measured; production writer absent |
| Parent/children | Source hierarchy and WorldFile links | File-level index pairs and/or proxy properties | Requires explicit link/proxy policy and atomic index remapping |
| Sector membership | Sector/SECDAT structures | .secdat registration and owning .lrentdat stem | Separate multi-file save plan required |

### Required next native evidence

1. Obtain a controlled Genome editor-created Dynamic Entity saved to a disposable copy of the game data, then reopen it in the editor and retail runtime. Compare the complete record against its source TPLE and a no-edit control.
2. If GUI instantiation cannot be automated, use the editor's own native instantiate/save path in a dedicated disposable project; record exact template, instance GUID, parent, transform, sector and output file hashes.
3. Align record offsets field-by-field with the current ReadEntityCommon and native Write@gCEntity / Write@eCDynamicEntity call chain. Mark each byte range as measured, copied opaque, derived, or unresolved.
4. Only then implement a record builder. A successful WorldFile.Bytes() round trip of existing records is not evidence that a newly synthesized record is valid.

No source-code writer is authorized by this audit. Static NODE has a separate envelope and geometry-layer registration path and must not reuse the Dynamic writer.


## 11. Dynamic preparation identity preflight (not record serialization)

- A prepared new instance GUID must be exactly 16 bytes and must not be all zero.
- When preparing against a destination `.lrentdat`, the requested GUID must not match any existing entity GUID in that document. Current policy deliberately includes records marked deleted: reuse is not considered safe until identity lifecycle and link/reference semantics are proven.
- Collision rejection happens before Property Set conversion and before destination string-table mutation. Tests assert both the rejection and unchanged `Table` / `StrIdx` counts.
- This check establishes only an in-memory preparation invariant. It does not generate GUIDs, write creator stamps, serialize a Dynamic envelope, append a record, or register a sector.


## 12. TPLE creator identity provenance in Dynamic preparation

`TemplateFileReader.Header.Guid` is parsed as an exact 20-byte header identity. DEC-38 native `SetCreator@eCDynamicEntity` copies the template's 20-byte `bCPropertyID` into the optional Dynamic creator stamp. The measured Paladin TPLE header identity matches the Paladin LRENTDAT creator stamp byte-for-byte.

`PreparedDynamicEntity.TemplateCreatorStamp` therefore retains these exact 20 source bytes as provenance. This does not establish that every new instance must carry a creator stamp, does not select a policy for the final DWORD, and does not serialize an envelope. Optional presence remains a separate factory decision requiring native instantiate/save evidence.


## 13. Sector Data is a disk-authoritative inspection view

The expanded source-file payload must be parsed from the bytes of the selected `.node`, `.lrentdat`, `.lrent`, `.sec`, or `.secdat` file. Do not merge unsaved `LoadedScene` items or otherwise synthesize source-file rows from viewport/session state. An unsaved insertion is not part of the selected file and must not be presented as one. It becomes visible in the file tree only after a successful save and payload refresh.

`MainWindow.SectorData.BeginPayload` stores the rows returned by `ReadPayloadRows` directly. The former `MergeAssigned` scene insertion merge was removed in commit `3ecaa25`.
