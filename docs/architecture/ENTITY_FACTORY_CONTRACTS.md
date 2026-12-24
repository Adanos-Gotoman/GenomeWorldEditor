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
