# Dynamic entity bundle delete

**Date:** 2026-12-26
**Branch:** `gwe_projectStruct`
**Owner:** Grok
**Request:** user asked for a deletion mechanism after leftover Diego records stayed in Sector Data and in `testLevel01.lrentdat`.

## Why the leftover remained

Scene Delete/X only detaches viewport items. `SectorSaveService.DropRemoved` later marks those scene GUIDs deleted and rewrites the file with `WorldFile.Bytes()`. Diego uses `G3_Hero_Skeleton.FXA`, which parses with zero submeshes, so the Diego GUID is not a scene item. Stand has no visual. After the user deleted Head_Diego and Body_Out_Novice_02 and saved, the log recorded `Save sector: removed 2 deleted object(s) from testLevel01.lrentdat.` Diego and Stand stayed on disk. Sector Data is disk-backed, so the Diego row remained and double-click logged `Entity view: Diego, file position`.

Measured `D:\Data\testLevel_DEC56\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrentdat` after that save and two later Create Diego writes:

- size 40223
- SHA-256 `F2A26A3388CD87155830A04BE81FC3CEFBAD0083EC28F7D75BEC6D1218434A53`
- 10 entities, 4 links
- leftover Diego `1BA65CC479B8B24BBFB6DCF7C6E1F394` and Stand `6D3144F0A0436349BD88F32A83830F1F`
- later bundles `13BBD56CDD323A4AB92080D0D1EC17A0` and `7C8EB40966DD3B48A5E37DC85FE1B4BB` still have Head/Body parent links

The leftover Diego navigation points still resolve to its own Stand. Head/Body of that first bundle are already gone.

## Writer

`WorldFile.TryDeleteEntityBundle` marks the selected bundle deleted and rewrites with the existing `Bytes()` path. `Bytes()` already omits `Deleted` records and drops links whose endpoints were deleted.

Cascade:

- Head or Body promotes to the parent NPC
- NPC delete collects link descendants and a same-file FreePoint referenced by `gCNavigation_PS` Working/Relaxing/Sleeping points when no remaining NPC still uses that FreePoint
- FreePoint delete also removes NPC owners that uniquely use it
- `Root` and `RootEntity` are refused
- duplicate GUIDs are refused

The file overload writes only after a successful mark, then reopens and restores the original bytes if a deleted GUID is still present.

## Editor

Sector Data entity rows now have **Delete entity**. Delete/X on a focused Sector Data entity row uses the same command. The command writes the `.lrentdat`/`.node` immediately, keeps a `.before-delete-*` backup, refreshes the payload cache, and detaches matching scene items.

Scene Delete/X still waits for Save world. It now also marks meshless bundle members, so deleting Head/Body also records Diego and a unique Stand for `DropRemoved`.

## Tests

Formats.Tests create a disposable DEC-23 copy, delete by Head GUID, recreate the meshless leftover, delete two bundles independently, refuse RootEntity, and delete one Diego from a TEMP copy of the current DEC56 layer. `D:\Data\testLevel` and the live DEC56 file are not written.

Measured run: solution Debug `--no-incremental` exit 0 / 0 errors / 92 warnings; Formats.Tests `--no-incremental` exit 0 / 0 errors / 44 warnings; full harness exit 0 with eleven passed suite lines, including `Diego entity delete tests passed.`

Interactive WPF delete is a user check after the Debug rebuild.

## Sector Data refresh after create and delete

**Date:** 2026-12-26
**Request:** user rejected the first delete UX. After the last Diego delete, Sector Data kept an `(empty)` row. Create and delete did not refresh the list. After reopening the world, Diego stayed in the scene and the Sector Data marker fell back to the parent `.lrentdat` row.

Measured causes:

- Reference empty `D:\Data\testLevel_DEC23\...\testLevel01.lrentdat` is 8636 bytes, SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`, 0 entities. The `(empty)` child was a synthetic `PumpPayload` placeholder, not a file record.
- `Create Diego` wrote the destination file and asked for a project reopen. It did not reread Sector Data.
- `OpenOriginalProject` rebuilt the scene and cleared `_sectorExpanded`, but left `_payloadCache` in place. After a delete to `entities=0`, a later reopen could still show the previous payload. `TryFocusSectorEntity` then selected the parent file row when the live GUID was missing from that stale cache.
- Scene Delete/X detached Head/Body and waited for Save world, so the disk-backed Sector Data list stayed unchanged.

Fix:

- Empty `.lrentdat` payloads insert no child row.
- Create Diego and Delete entity call `RefreshSectorPayload`, which drops the cache, reveals the layer, and rereads disk.
- Opening a project clears `_payloadCache`, `_payloadLoading`, and `_payloadReadGen`. After Create Diego the editor reopens the current project and reveals the written layer.
- Scene Delete/X of a live `.lrentdat`/`.node` bundle writes the file immediately, refreshes Sector Data, and keeps a backup for Undo.
- Save world rereads open payload rows after the files are written.
- A stale background payload read is discarded by generation and restarted.

TEMP copy of DEC23: create wrote 4 entities and the rebuilt scene placed Head_Diego and Body (`items=10`). Delete removed 4 records, left 0 entities, and the rebuilt scene had `items=8` with no Diego/Head/Body. `D:\Data\testLevel` stayed 8636 / `76B158AC...`. Live DEC52/DEC56 were not written by this probe.

Interactive WPF create/delete clicks were not run in this pass.
