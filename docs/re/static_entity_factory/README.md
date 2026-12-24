# Native Static Entity Factory — evidence task

**Ticket:** DEC-19-STATIC-ENTITY-FACTORY-EVIDENCE  
**Status:** queued immediately after DEC-17 reader validation; run alongside DEC-18 dynamic factory evidence when local runtime investigation begins.  
**Evidence owner:** Grok (local Gothic 3 installation, Engine.dll/Game.dll, retail Data and runtime tools).  
**Implementation owner:** ChatGPT after evidence review.  
**Branch:** `gwe_projectStruct`.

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

## 3. Required runtime and file evidence

Inspect retail `Engine.dll` / `Game.dll`, callers and relevant runtime classes around `gCGeometryLayer`, static entity creation, sector import/activation and save/load. Compare with g3dit or another independent implementation where possible.

Measure and document:

1. Exact static object creation entry point, caller chain, module/RVA, arguments and relevant branches.
2. Source identity: mesh/resource path, resource GUID, optional template reference, material/collision dependencies. Establish whether a TPLE is required, optional or not involved.
3. Entity identity and record layout: GUID generation, class/property-set list, required fields, versions, creator stamps, flags and opaque tails.
4. Transform and spatial data: world/local matrices, bounds, cull spheres, static spatial/visual fields and coordinate conventions.
5. Sector ownership: how sector is chosen, which layer owns the object, how parent/child links and sector indexes are updated.
6. Native persistence: exact relationship and save order among PRJ, SECDAT, NODE, LRENTDAT, LRENT or any additional files. Do not assume every format participates.
7. Resource resolution after reload: how the saved entity points to mesh, material, collision and other dependencies.
8. Static-vs-dynamic differences demonstrated with matched examples, not guessed from class names.
9. Round-trip evidence: before/after byte ranges, parsed field values, GUID uniqueness, reopen behavior and original-game load.
10. Unknown fields and confidence (A/B/C/R/U); explicitly separate measured facts from hypotheses.

Use only copies of projects/world files for experiments. Never commit game binaries, private Data, dumps or user project content.

## 4. Controlled experiment matrix

Use at least two representative static object families if the corpus permits (e.g. ordinary static mesh and a static object with collision). For each:

- Identify a source resource that has no existing instance in the copied target sector/world.
- Create/place it through the original game/runtime or a proven native tool path.
- Capture all changed files and exact changed byte ranges.
- Reopen in the original game and GWE; verify identity, transform, sector membership and resource resolution.
- Compare with an existing static donor and with a dynamic TPLE instance to isolate true format differences.

If the original game cannot create a test object through a UI path, find a runtime/API entry point or independent tool path and document the limitation rather than fabricating a result.

## 5. Acceptance gates

Do not call this complete until:

- A new static object can be serialized without cloning an existing entity record.
- Its native sector/layer registration and resource references are understood.
- Save → close → reopen preserves its identity and transform.
- Original Gothic 3 loads it.
- A collision-bearing static object is separately tested if collision is part of the supported scope.
- The result is compared against a dynamic factory case; static and dynamic contracts remain separate.

## 6. ChatGPT implementation boundary

After the evidence passport is reviewed, ChatGPT designs a separate static creation/writer path or a shared low-level serializer with explicit static/dynamic profiles only where commonality is proven. Preserve the existing donor-clone path and accepted static insertion behavior. Add bounded synthetic tests, retail corpus tests and save/reopen regression. Do not write speculative fields or modify the existing save path from hypotheses.
