# NPC Creator — first UX mockup

**Branch:** npc-creator-prototype  
**Status:** UI prototype only; no world files are written.

## User goal

A person opening GWE for the first time should be able to make a genuinely new Gothic 3 NPC without knowing TPLE, PropertySet, GUID, creator stamps, sector manifests, or the binary layout. The editor should expose game concepts in plain language and handle technical structures internally.

Diego is a runtime-verified proof that a complete NPC bundle can be created. He is not the authoring template and must not become the source of every new NPC.

## Entry point

Viewport RMB → Create Entity → Dynamic → **Новый NPC...**

The previous Diego command remains available but is explicitly relabelled as a test character.

## Mockup structure

The window is organized around five beginner-facing steps:

1. **Внешность** — choose body and head; eventual live 3D preview.
2. **Экипировка** — clothing/armor, main and secondary weapon, shield.
3. **Инвентарь** — add/remove carried items; inventory is separate from equipped slots.
4. **Персонаж** — display name and measured gameplay properties such as faction and health.
5. **Размещение** — choose a registered sector/layer and position; resolve any required FreePoint relation internally.

A right-hand summary keeps the current selections visible. The left step rail explains the workflow. Technical identifiers and binary fields are intentionally absent from the beginner path.

## Explicit prototype boundary

- Asset pickers currently show an explicit “catalogue not connected” placeholder. They do not pretend to enumerate real body/head/equipment assets.
- The 3D panel is a reserved preview surface, not a renderer.
- Inventory add/remove is local UI state only.
- “Создать NPC” is disabled. This mockup cannot write .lrentdat, .lrent, .node, .secdat, or any other game file.
- No fake TPLE, PropertySet, GUID, FreePoint, or equipment compatibility rules are introduced.

## Native-data integration gates

Before enabling creation, connect only measured existing services and evidence:

- Reuse the current resource resolver and verified TPLE/template catalog; do not build a parallel parser.
- Build a searchable NPC archetype/part catalog from actual game resources. Distinguish body/head child entities from NPC roots using measured parent/Owner links and class/property evidence.
- Establish how visual body/head choices are represented and persisted for a newly authored NPC. A Diego-specific bundle is not a universal authoring API.
- Establish equipment slots, item attachment, and inventory serialization from retail examples. Do not infer these from mesh names alone.
- Build a new-NPC factory that composes the required inherited PropertySet chain and all dependent records with fresh identifiers and verified references. Preserve unknown bytes.
- Resolve sector/layer and any navigation/freepoint links from the selected project and measured runtime rules.
- Save atomically with backups/Undo, reopen from disk, and validate in Gothic 3 before enabling the final button.

## Next implementation slices

1. **Asset catalogue proof:** list actual body/head assets with thumbnails and source paths; identify compatible pairs from retail NPCs.
2. **Preview proof:** compose the selected parts in the existing viewport without writing files.
3. **Equipment and inventory proof:** identify and preview real item records; validate compatibility and serialization separately.
4. **Factory contract:** define a data model independent of Diego and test it against multiple retail NPC archetypes.
5. **First new NPC:** create from selected parts, save/reopen, then validate in game.

## Acceptance for this mockup

- The window opens from the viewport Create Entity menu.
- The workflow is understandable without exposing binary-format terminology.
- It distinguishes appearance, equipped items, carried inventory, identity, and placement.
- It clearly communicates that asset catalogues and the writer are not connected yet.
- It cannot accidentally modify the project or game data.
