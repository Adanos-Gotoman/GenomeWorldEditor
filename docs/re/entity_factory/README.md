# Native Entity Factory — evidence task

**Ticket:** DEC-18-DYNAMIC-ENTITY-FACTORY-EVIDENCE  
**Status:** queued for Grok runtime evidence after DEC-17 parser validation. Static creation is tracked separately in `docs/re/static_entity_factory/README.md` (DEC-19).  
**Implementation owner:** ChatGPT after the evidence passport is reviewed.  
**Scope:** create a genuinely new Entity from an original TPLE in the native Gothic 3 world formats.

## 1. Why this is a separate task

The current \`SectorSaveService\` can insert a scene object by copying an existing serialized entity record:

- \`SeedEmpty\` searches a donor \`.node\` / \`.lrentdat\` and calls \`WorldFile.AdoptRoot\`.
- \`InsertMissing\` uses \`WorldFile.CloneLike\`, \`AdoptForeign\`, or a visual donor fallback.
- \`WorldFile.CloneLike\` copies the donor raw entity record, changes its GUID and matrices, adjusts bounds/cull spheres, and carries donor class bytes/links.

This is useful and already supports existing static-object workflows, but it is not a general Entity Factory. It cannot prove how to construct a new entity solely from a TPLE when no matching donor exists.

\`TemplateFileReader\` already retains parsed TPLE headers, property rows and exact \`PropertySetBlob.RawData\`. No writer/factory currently turns these into a new native NODE/LRENTDAT entity.

## 2. Required independent evidence (Grok)

This ticket is exclusively the dynamic TPLE-instantiation path. Do not fold static geometry-layer creation into this passport; report shared lower-level structures separately and link to DEC-19 where relevant.

Inspect retail \`Engine.dll\` / \`Game.dll\` and independent implementations around:

- \`OnCreateFromTemplate\`
- \`PatchEntity\`
- \`PatchWithTemplate\` / property-set behavior
- \`gCDynamicLayer\` creation and save/load
- \`gCGeometryLayer\` / static entity creation and save/load
- sector/layer import and activation order

For each relevant function record module, RVA, callers, relevant branches and exact byte evidence. Compare with g3dit or another independent implementation where possible.

Measure separately for static and dynamic entities:

1. Required entity record/header fields and version.
2. Entity GUID creation and helper/template identity.
3. EntityCreatorStamp / OuterCreatorStamp / DisablePatch flags and opaque tails.
4. TPLE header and PropertySetBlob selection/copy rules.
5. Property Set ordering, class IDs/versions, \`DEADC0DE\` and class-specific tails.
6. World/local matrices, bounds, cull spheres and transform conventions.
7. Parent/child links and sector/layer placement.
8. Required \`.secdat\`, \`.node\`, \`.lrentdat\`, \`.lrent\` relationships and save order.
9. Whether runtime template patching mutates the entity, merges property values, or only initializes missing sets.
10. Exact unknowns and evidence confidence; never infer a writer from a reader alone.

Use only local copies for experiments. Do not commit game binaries or private project data.

## 3. ChatGPT implementation boundary

After the evidence passport is complete, design a separate \`EntityFactory\` / writer path. Preserve the existing donor-clone path and accepted static insertion behavior. Do not replace donor cloning with speculative generic serialization.

Implementation gates:

- Synthetic bounded fixtures for each supported entity kind.
- Real local corpus comparison for source TPLE and target entity records.
- Unique identity and reference resolution with explicit Missing/Ambiguous/Invalid states.
- Exact preservation of source Property Set bytes where the format requires copying.
- Save to a copied project only.
- Save → reopen → compare semantic and raw fields.
- Validate static and dynamic entities separately in GWE and original game.

## 4. Minimal test-world acceptance

The small native-format test world must contain:

- One static entity inserted by the existing static workflow.
- One genuinely new dynamic entity instantiated from TPLE without a donor entity.
- Both placed in the correct sector/layer and saved in original formats.
- Both survive editor close/reopen and load in Gothic 3.
- Their GUIDs, transforms, Property Sets, template references and parent links are independently checked.

Do not mark the factory complete when only the visual mesh appears in the editor.
