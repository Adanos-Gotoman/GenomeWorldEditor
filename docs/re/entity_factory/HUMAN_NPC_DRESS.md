# Human NPC dress factory

**Date:** 2026-12-26
**Branch:** `gwe_projectStruct`
**Evidence owner:** Grok
**Starting HEAD:** `9049422cdecbb02554be07365cb35004281e97c9`
**Rule:** `D:\Data\testLevel` was not opened or saved. Retail/game files were not rewritten. Original Genome was not launched.

Related documents: [DEC52_DIEGO_FACTORY.md](DEC52_DIEGO_FACTORY.md), [DEC51_DIEGO_NPC.md](DEC51_DIEGO_NPC.md), [../lrentdat/ENTITY_DELETE.md](../lrentdat/ENTITY_DELETE.md).

This records the first-time Gothic 3 NPC path requested after Diego create/delete/game spawn were accepted. The new NPC is not the Diego template clone.

## 1. How a Gothic 3 human NPC is actually built

Measured on retail Paladin_02 and Diego:

- A playable human NPC is a skeleton entity plus two children, Head and Body.
- The NPC visual is `G3_Hero_Skeleton.FXA`. The skeleton has no mesh, so the viewport shows Head and Body.
- Weapon is not a child entity in the `.lrentdat`.
- Inventory lives on `gCInventory_PS` as `TreasureSet1`..`TreasureSet5`.
- Treasure-set TPLEs store item stacks as template GUIDs. The dress catalog resolves those GUIDs to item names.

`Humans_Master_HUMAN.tple` (`MASTERHUMAN`) is the editor master, but its 16 Property Sets are in a different order and include `gCTouchDamage_PS` without `gCFocus_PS`. Paladin and SysDyn scans found no MASTERHUMAN-layout world seed. DEC-38 still blocks a no-donor writer, so this slice writes the playable 16-set layout from `Outlaws_OutNovice_01.tple`.

## 2. Sources

| File | Size | SHA-256 |
|---|---:|---|
| `D:\Data\Data\Templates\NPC\_NPCs\Outlaws_OutNovice_01.tple` | 15965 | `5695B752F3E8484DC9156BB0FA96FDB3B6A271A3F760E83F1D3B6066D0A2B03C` |
| `D:\Data\Data\Templates\Navigation\Navigation\Nav_Freepoints_Stand.tple` | 1398 | `B73F9B97838039C8DBAE6A01203911C56B393A1E0CBCCF96CA15640C3E877CE5` |

OutNovice_01 stamp `9199EF8D92584543BD5BCE4857FF3B8800000000`. Paladin seed and SysDyn Head/Body/Stand seeds are the same measured records used by the Diego factory.

Dress catalog under `D:\Data\Data`:

- Heads: 459
- Bodies: 66 (`HumanBodyParts_Body_Body_King_02.tple` excluded; extra `eCIlluminated_PS`)
- Weaponry sets: 58
- Plunder sets: 33

`HumanBodyParts_Head_Head01.tple` visual `G3_Hero_Head_Head01.FXA`, GUID `7B19D7DA622D7844955F94A32C0ACB3900000000`.
`HumanBodyParts_Body_Body_Paladin_02.tple` visual `G3_Hero_Body_Paladin.FXA`, GUID `842672B0973CB74498DE38A76F47D79100000000`.
`TS_Weaponry_Out_1H` lists `It_1H_Sword_Rust_01`.
`TS_Plunder_Out_Novice` lists `It_Plant_Health_04`, `It_Rice`, `It_Gold`.

Four body TPLEs share `G3_Hero_Body_Paladin.FXA`: `Body_Merc_Orcish`, `Body_Paladin`, `Body_Paladin_02`, `Body_Paladin_03`. The picker lists the TPLE name and the visual.

## 3. Production API

File: `GenomeWorldEditor.Vortice.Formats/World/WorldFile.HumanNpcFactory.cs`.

- `WorldFile.TryLoadHumanNpcDressCatalog`
- `WorldFile.TryCreateHumanNpcBundle` memory and file overloads
- `WorldFile.TrySetStringProperty`

The factory writes NPC + Stand + Head + Body. TreasureSet1 is the chosen weaponry set. TreasureSet2..5 are the chosen inventory sets. Head/Body keep the chosen TPLE visuals. The NPC name is the user name, not `Diego`.

UI: viewport context menu **Create Entity** → **Dynamic** → **New NPC...**. After the 01:18 rejection of the listing dialog, the form is a paper-doll card layout: appearance silhouette, equipment slots, chest inventory, and card pickers. After write it refreshes Sector Data and reopens the current project.

## 4. Build and harness

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 errors, 96 warnings.
- Formats.Tests `--no-incremental` — exit 0, 0 errors, 44 warnings.
- Full harness — exit 0, twelve passed suite lines, including `Human NPC dress factory tests passed.`

Host SDK `11.0.101`. Runtime `Microsoft.NETCore.App 8.0.34`. Desktop `Microsoft.WindowsDesktop.App 8.0.34`.

## 5. Disposable write / reopen / delete

TEMP copy of `D:\Data\testLevel_DEC23\...\testLevel01.lrentdat` (8636 bytes, SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`).

Created `Marek` with Head01, the first catalog body that uses `G3_Hero_Body_Paladin.FXA` (`Body_Merc_Orcish`), `TS_Weaponry_Out_1H`, and `TS_Plunder_Out_Novice`.

Reopen:

- 4 entities: `Marek`, `Stand_Marek`, `Head_Marek`, `Body_Body_Merc_Orcish`
- NPC visual `G3_Hero_Skeleton.FXA`
- Head visual `G3_Hero_Head_Head01.FXA`
- Body visual `G3_Hero_Body_Paladin.FXA`
- TreasureSet1 `TS_Weaponry_Out_1H`
- TreasureSet2 `TS_Plunder_Out_Novice`
- TreasureSet3 empty
- rewritten layer 20806 bytes, SHA-256 `FF14327217A6830BEFED895479A690D17A718784478CE81BE141FFEEBC531BD6`
- GUIDs `8CAFE57899DC894096F05DCDD4F96451`, `3A488841B629AA4BA0F9C626E44A2062`, `57924A5AE339104982F69417D8FE9524`, `5BE0D2AF1B6CDB49893AD7F869DE0724`

Delete by NPC GUID left 0 entities. DEC23 source stayed 8636 / `76B158AC...`.

Protected hashes after the harness and probe:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC52: 21215 / `326BC768F3B4FA726144975187B2DB16841F9B253FF13EC62D7A6C6B9E9FB29A`
- DEC56: 21215 / `ED2C578023D801C3962CF40FB1EFA49F2B17704FCFEB0F406B931E3F2403857A`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`

## 6. Not done

- Interactive WPF **New NPC...** click was not run.
- Scene placement of the chosen Head/Body after a UI create was not run.
- Gothic 3 spawn of a dressed non-Diego NPC was not launched.
- Whether Gothic 3 equips Rest slots 1/2/11/12/13/18 and NPC Rest stacks at runtime is unproven.
- MASTERHUMAN remains unwritable with the current seed writer.
- `origin/npc-creator-prototype` was inspected and not merged.

## 7. Card paper-doll form (2026-12-26 01:18)

The listing dialog was rejected: ComboBox/ListBox rows showed unreadable white text, and the listing mechanism was not wanted. The replacement form has no ComboBox or ListBox.

Layout:

- Top-left appearance silhouette of body and head. Click opens Body / Head / Hair cards.
- Center equipment silhouette split into Helmet, Amulet, Armor, Left hand, Right hand, Ring L, Ring R. Each part is a button that opens the matching cards.
- Right-side chest visual. Click opens every game item as a card, with All / Weapons / Armor / Jewelry / Other filters.
- Under each visual: `-`, quantity, `+`.

Card previews reuse `BrowserThumbnails.RenderMeshAsync`. `.FXA` visuals resolve to the same-stem `.xact`. Search is a TextBox with dark background and light text.

Catalog counts on `D:\Data\Data`: Heads 459, Bodies 66, Hairs 299, Items 815.

Measured item UseTypes used by the slot filters: sword `It_1H_Sword_Rust_01` = 2, shield `It_Shield_Wood_01` = 9, helmet `It_Helmet_Leather_01` = 11, amulet `It_Am_STR_01` = 13, ring `It_Ring_STR_01` = 14, gold `It_Gold` = 0.

Card write path (`WriteCardInventory=true`):

- Hair child from SysDyn seed stamp `239F51D46058084E85B5EB8E5FFABDBC00000000`, classes `eCVisualMeshDynamic_PS,gCItem_PS,gCInteraction_PS,eCIlluminated_PS`.
- Inventory Rest writes Head/Body/Hair slots 16/17/15 and equipment slots 1/2/11/12/13/18 from the Game.dll `gESlot` order, plus chest-style stacks with Amount.
- TreasureSet1..5 stay empty on this path. The older Marek treasure-set path remains for the existing harness check.

TEMP DEC23 copy probe:

- Created `CardMarek` with hair, sword, shield, helmet, amulet, rings, gold Amount 20.
- Reopen ents=5: `CardMarek`, `Stand_CardMarek`, `Head_CardMarek`, `Body_Body_Merc_Orcish`, `Hair_CardMarek`.
- TreasureSet1 empty. Rest 1120 bytes. Gold and sword GUIDs present.
- Delete left 0 entities. Rewritten layer 23722 bytes.
- DEC23 source stayed 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`.

Build after the card form: solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`

## 8. Slave paper-doll form (2026-12-26 02:06)

The 01:18 card form was tested and then corrected. The window now opens on a regular slave and replaces the open-window parts when a visual is chosen.

Defaults:

- Body `Body_Slave` visual `G3_Hero_Body_Slave.FXA`
- Head `Head_Slave_01_S00` visual `G3_Head_Slave_Myrtana_01.FXA`

Clickable doll parts:

- Body opens body cards.
- Face (front of the head) opens head cards.
- Head (top) opens hair cards.
- Neck opens amulet cards.
- Wrist L / Wrist R open ring cards.

Live rasters of body, head and optional hair replace the parts shown at open. Helmet, amulet and ring cards stay as small cards so those slots remain reachable.

Side cards:

- Left vertical card: left-hand melee weapon.
- Extra left card: shield. Choosing a shield clears the left-hand weapon. Choosing a left-hand weapon clears the shield. `SelectedLeftHand` is the shield if set, otherwise the left weapon.
- Right vertical card: right-hand melee weapon.
- Card to the right of the right hand: bow or crossbow. UseType 5 writes slot 7. UseType 6 writes slot 8.

Quantity `-` / count / `+` is drawn only on chest inventory cards.

Icon and catalog:

- Old `FirstMeshVisual` took the first `.xcmsh`. 63 item TPLEs stored `G3_Item_Food_Banana_01.xcmsh` first even when a later mesh is the real object. `It_Key` now resolves to `G3_Item_Key_01.xcmsh`. Banana visuals remain only on `It_FakeBanana` and `It_Banana`.
- Catalog items 815 of 817. Two TPLEs still fail `TemplateFileReader`: `Artefacts_It_FiremageCup.tple` and `Story_Items_It_TempleTreasure.tple`.
- Empty visuals 114. FXA visuals 35. Bows 21. Crossbows 13. Shields 15.
- Per-item `IT_*.tga` files named by TPLEs are still absent from loose data and the scanned paks. Cards try `TryMakeIcon` first, then mesh raster.
- Picker lists every matching catalog item and rasters only cards in the viewport plus 180 px.
- `LoadTemplateGuidNames` now scans `Templates\Items\Items` instead of all `Templates`. `MainWindow` caches the dress catalog by data root. Chest fill does not call `IndexRoots`.

TEMP DEC23 copy probe:

- Created `CardMarek` with slave head/body, hair, sword, shield, helmet, amulet, rings, bow, gold Amount 20.
- Reopen ents=5: `CardMarek`, `Stand_CardMarek`, `Head_CardMarek`, `Body_Body_Slave`, `Hair_CardMarek`.
- Head visual `G3_Head_Slave_Myrtana_01.FXA`. Body visual `G3_Hero_Body_Slave.FXA`.
- TreasureSet1 empty. Rest 1206 bytes. Gold, sword, hair, bow and shield GUIDs present.
- Rewritten layer 23755 bytes, SHA-256 `3D72FE6FFC51FBF68E6D5FA13F261B0F30EE5412412CAE2796AC6EB5049A2BA2`.
- Delete left 0 entities. DEC23 source stayed 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`.

Build after the slave form: solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`

Protected hashes after harness and probe:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 21215 / `ED2C578023D801C3962CF40FB1EFA49F2B17704FCFEB0F406B931E3F2403857A`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the slave NPC was not launched.

## 9. Slave form corrections after the 02:32 test

The user tested the slave form and asked for nine corrections.

Form:

- Chest quantity `-` / count / `+` sits immediately under each inventory icon. Item names are not drawn between the icon and the quantity.
- The extra **Add item** button is gone. Clicking the chest still opens the item cards.
- Side cards follow a front-facing figure: the viewer-left column is the right-hand weapon and the bow/crossbow card; the viewer-right column is the left-hand weapon and the shield.
- The doll is one full-height front raster of body, head and optional hair. Hair is seated on the head `Slot_Hair` matrix. Body, face, hair and neck stay clickable through transparent hits.
- Wrist L and Wrist R hits are gone. The separate ring cards remain.
- Icon captions are gone. An empty slot draws an improvised pictogram. Picker cards keep the name only as a tooltip so search still works.

Catalog and raster:

- Skills are excluded from the chest catalog: Category 10, name contains `It_Perk`, or path contains `Items_Skills`. Readable catalog items went from 815 to 743. Perk count is 0.
- Item visual prefers a non-banana `ResourceFileName` when that property names `.xcmsh` or `.FXA`. `It_Helmet_Horn_01` now uses `G3_Armor_Helm_Myrtana_06.xcmsh`. `It_Helmet_LightHorn_01` uses `Myrtana_04`. `It_Helmet_LightMerc_01` uses `Myrtana_01`.
- `It_Helmet_Leather_01`, `It_Helmet_Leather_02`, `It_Helmet_Merc_01`, `It_Helmet_Guard_01`, `It_Helmet_LightLeather_01`, `It_Helmet_Turban_01` and `It_Helmet_HeavyTurban_01` still name `G3_Armor_Helm_Orient_04.xcmsh` in both `ResourceFilePath` and `ResourceFileName`. That mesh is the only helm mesh in those TPLEs. A front untextured raster of Orient_04 looks like a wrapped cap. No other mesh was invented for those items.
- NPC cards convert Y-up `.xcmsh` back to Z-up and raster with yaw `PI/2`, pitch `0`. Weapons and shields stand vertical and face the viewer. Data Browser thumbs keep the old yaw `0.6` / pitch `0.4` camera.

Measured front composite: slave body Z `-0.6..172.4`, head through `194.8`, seated slave hair Z `167.9..190.5`. Sword and leather shield rasters are vertical and front-facing. Horn helmet raster shows the horned Myrtana_06 mesh.

Build after these corrections: solution Debug `--no-incremental` exit 0, 0 errors, 98 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.`

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 21215 / `ED2C578023D801C3962CF40FB1EFA49F2B17704FCFEB0F406B931E3F2403857A`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.

## 10. Slave form corrections after the 02:59 test

The user tested the 02:32 slave form and asked for eight corrections.

Raster:

- Rings, hair, beards and helmets keep the previous front camera yaw `PI/2`, pitch `0`, then the finished raster is flipped vertically.
- Bows and crossbows raster at pitch `PI/2` so the weapon faces the viewer. A yaw-only bow raster is a flat sliver. At `|sin(pitch)| > 0.9` the raster up-axis switches from `(0,0,1)` to `(0,1,0)`.
- The NPC doll raster grew from `240x440` to `360x640`. Hair still seats on the head `Slot_Hair` matrix. A chosen beard seats on `Slot_Beard`.

Form:

- A two-handed `UseType` 3 weapon clears the other melee hand and the shield. Choosing a one-handed weapon or a shield clears an existing two-handed weapon.
- Icon captions returned under cards that sit outside the doll, and under picker cards. Armor, hair, helmets and beards stay uncaptioned. Captions use Segoe UI 11 and `UiTheme.Text`, strictly under the icon. Chest quantity stays under that caption.
- Beard can be chosen. The catalog reads `HumanBodyParts_FacialStuff_Beard_*.tple`. Measured counts: heads 459, bodies 66, hairs 299, beards 421, items 743. Sample beard `Beard_Head_01_Fat_01_S00` visual `G3_Animation_Head_Beard_Fat_01_01.xcmsh`. Beard layout matches hair: `eCVisualMeshDynamic_PS,gCItem_PS,gCInteraction_PS,eCIlluminated_PS`. SysDyn beard seed stamp `4549056B7D655D4E9E4F12818F42CFA400000000`. Beard slot is `gESlot` 4. The written child is `Beard_<name>`.
- Hair, beard and helmet pictograms are the head regions themselves: forehead for hair, chin for beard, crown for helmet. Each region uses the app orange `197,106,34` at alpha 56, with an orange border.
- Measured 360x640 slave composite `G3_Hero_Body_Slave.xact` + `G3_Head_Slave_Myrtana_01.xact`: bounds X `-65.9..66.1`, Y `-16.1..20.2`, Z `-0.6..194.8`. Doll hits sit on the crown, forehead, face, chin, neck and torso of that raster.

TEMP DEC23 copy created `CardMarek` with hair and beard. Reopen showed 6 entities: NPC, Stand, Head, Body, Hair and Beard. Delete left 0. DEC23 source stayed 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`.

Build after these corrections: solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. The branch was fast-forwarded from `f03cc9d` to `cafd243` before this verification. Incoming `BrowserThumbnails.cs` alpha compositing was kept.

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 35797 / `7B349E4CBE4A1D261B09D6DE2597B4654D9C225C1C5B32051833D3456E732963`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.

## 11. Slave form corrections after the 03:29 test

The user tested the 02:59 slave form and asked for ten corrections.

Raster:

- Hair, beard and helmet cards skip the card Z-up conversion, raster at the Mesh Admin camera yaw `0.6` pitch `0.4`, then flip the finished image vertically. Mesh Admin `LoadMeshFile` for `.xcmsh` does not apply Z-up. Card `LoadCardMesh` still Z-up-converts compiled meshes for the doll and for other cards.
- Rings keep the front yaw `PI/2` and Z-up mesh, then raster at pitch `+PI/4` (`0.7853982`) so the ring tilts away from the viewer. A pitch `+45` dump is an ellipse. Rings are no longer flipped vertically.
- Bows and crossbows still raster at pitch `PI/2`.
- Mesh preview background stays solid gray `45,45,50`. The checkerboard is already gone.

Form:

- Forehead, chin and crown washes follow the doll silhouette contour of those bands. The face band is a transparent contour hit that opens the head picker.
- A chosen helmet seats on the head `Slot_Helmet` matrix and draws on the NPC preview. Create still writes helmet Rest slot 18 and does not add a helmet scene child.
- Destination layer buttons sit on the name row, after the NPC name.
- The doll display grew from `360x640` to `450x800`. Weapon cards are `120x430`. Shield and ranged cards are `120x250`.
- The chest is redrawn as a wallet on the right of the doll. Amulet, ring and ring sit in a vertical row on the left.

Measured 360x640 slave composite `G3_Hero_Body_Slave.xact` + `G3_Head_Slave_Myrtana_01.xact`: silhouette x `32..328`, y `102..538`. Head band y `102..163`. Contour dump bands: crown `102..119`, forehead `119..132`, face `132..149`, chin `149..164`. Slave head `G3_Head_Slave_Myrtana_01.xact` has `Slot_Hair` node 86, `Slot_Beard` 87, `Slot_Helmet` 88. Helmet `G3_Armor_Helm_Myrtana_06.xcmsh` seated Z-up on `Slot_Helmet` sits on the head. Unseated helmet Z-up bounds Z `-15.8..28.1`; seated Z `167.3..211.2`.

Build after these corrections: solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. The branch was fast-forwarded from `9133699` to `f8f6a53` before this verification. Incoming commits touched `App.xaml`, `StaticEntityWizardWindow.cs` and `gwe_changelog.txt`.

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 35797 / `7B349E4CBE4A1D261B09D6DE2597B4654D9C225C1C5B32051833D3456E732963`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.

## 12. Icon captions stay on one line

The user asked that icon captions fit on one line with no wrapping.

- Form and picker captions use `TextWrapping.NoWrap`.
- Caption width is 240. The longest measured item name `It_Weapon_Ranged_Bow_Army_Composite_01` is 38 characters and 233 px in Segoe UI 11.
- Side columns are 256. Jewelry captions sit left of the doll. Inventory stacks are 248. Picker cards with captions are 252 wide.

Solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Interactive WPF **New NPC...** click was not run.

## 13. Slave form corrections after the 03:51 test

The user tested the 03:29 slave form and asked for ten corrections.

Form:

- Destination is a ComboBox immediately after the NPC name. The previous name-row layer buttons are gone.
- The window is `1280x900` with a fixed height. The main form has no ScrollViewer. Inventory keeps its own list scroll.
- Weapon and shield cards sit on the doll canvas. Right-hand and ranged cards are on the left. Left-hand and shield cards are on the right. Side columns are gone, so the window is narrower.
- The wooden chest is back in the inventory column. The wallet is gone.
- The amulet sits below the neck. Both rings sit on the wrists.
- Face contour highlight is removed. Helmet, beard and hair pictograms sit above the NPC and show the chosen mesh icons.
- Card rasters restore the previous Z-up front view, pitch `0` except ranged `PI/2`, and vertical flip for ring, hair, beard and helmet. Yaw is `CardYaw + PI`, the same 180 degree vertical-axis turn used by Static Entity preview.
- A chosen helmet seats on `Slot_Helmet`. Hair is omitted from the doll while a helmet is selected, matching a closed helmet wear.
- Head catalog keeps one template per visual file. Skin variants `_S00` to `_S29` share one FXA, so the previous 459 heads collapsed. Retail female head mesh is `G3_Head_Hero_Babe_01.FXA` from `Head_Hero_Babe_01`. Fat and slave head templates outside the old glob are included. Measured catalog count is 59 unique heads.

Build after these corrections: solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Starting HEAD `5e64aa0`.

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 35797 / `7B349E4CBE4A1D261B09D6DE2597B4654D9C225C1C5B32051833D3456E732963`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.

## 14. Slave form corrections after the 04:10 test

The user tested the 03:51 slave form and asked for five corrections.

Form:

- The amulet sits higher, toward the neck. Both rings stay on the wrists.
- Helmet, hair and beard cards raster at pitch `PI/4` (`0.7853982`), yaw `CardYaw + PI`, and vertical flip. The previous pitch `0` plus flip looked top-down.
- Ring cards raster at pitch `PI/4`, yaw `CardYaw` so the ring faces forward, with no vertical flip.
- The chest picker draws `- count +` under each icon. A single click only marks the card. **Done** fills inventory from the marked cards and their quantities. Body, head and equipment pickers still close on one click.
- The sector ComboBox uses the application Chrome* ComboBox and ComboBoxItem templates, including the open list.

Build after these corrections: WPF Debug to `%TEMP%\gwe-0410` exit 0, 0 errors, 54 warnings. Solution Debug `--no-incremental` into `bin\Debug` failed MSB3027/MSB3021 because GWE PID `24168` and Visual Studio PID `11776` locked the output. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Starting HEAD `5dd0158`.

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 35797 / `7B349E4CBE4A1D261B09D6DE2597B4654D9C225C1C5B32051833D3456E732963`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.

## 15. Slave form corrections after the 18:23 test

The user tested the 04:10 slave form and asked for six corrections.

- Helmet, hair and beard cards raster like Create Static Entity. Facial compiled meshes skip the extra Z-up conversion. Camera yaw is `0.6 + PI`, pitch is `0.4`, and the image is not flipped. Card texture lookup uses the same fallbacks as the Static Entity preview.
- Picker cards keep one size. The wrap width is five columns of `236` plus gap `12`. Remaining cards stay in that row grid. Every picker card and every inventory card shows a caption.
- Armor item TPLEs name the inventory packet mesh `G3_Item_Packet_01.xcmsh`. The catalog now replaces `It_Armor_*`, names containing `_Armor`, and UseType 114 with the matching worn body FXA. The name map runs before the icon fallback. `It_Armor_Leather` is `G3_Hero_Body_RebBandit.FXA`. `It_Armor_Peasant` is `G3_Hero_Body_Peasant.FXA`. `It_Armor_KDW` is `G3_Hero_Body_Firemage.FXA`, which is the measured `Body_Watermage` visual. `It_Thorald_Armor` is `G3_Hero_Body_FatSmith.fxa`. `It_Swampherb_Paket` stays `G3_Item_Packet_01.xcmsh`. Empty spell visuals use `G3_Item_Scroll_01.xcmsh`. `Fist` and `TrollFist` still have no mesh or icon.
- The item catalog already contained `Arrow` and `Bolt`. The chest **Ranged Weapon** bucket includes UseType 4, 5, 6 and 7. Search with text walks every category.
- The search box is 220 wide. To its right a ListView holds Weapon 1H, Weapon 2H, Ranged Weapon, Staff, Magic Spells, Armor, Helmets, Shields, Food & Drink, Potions, Keys, Documents, Trophy, Amulets, Rings and Other.

Build after these corrections: solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, twelve passed suite lines including `Human NPC dress factory tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Starting HEAD `5c486e8`.

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 35797 / `D55EB1628CDECB2C6EC79FF7102FBB3C1540D6ADFEBC6ACDAB2D8C79CA879638`. The user saved `D:\Data\testLevel_DEC56` at 18:35:29. This work did not open or save that world.
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.

## 16. Slave form corrections after the 19:12 test

The user tested the 18:23 slave form and asked for two corrections.

- After a helmet, hair or beard is chosen, the doll and the compact helmet, hair and beard slots draw that part seated on the current head. Facial compiled meshes stay in file space, matching the scene loader, then seat on `Slot_Helmet`, `Slot_Hair` or `Slot_Beard`. The extra card Z-up conversion is not applied. The doll and the compact slots use front yaw `CardYaw` and pitch `0`. Hair is omitted from the doll while a helmet is selected. The helmet still seats on the preview only and is not placed in the scene.
- The hair and beard card menus draw each style on the current head, so the card shows how the part will sit on that head. Helmet picker cards stay loose Static Entity rasters.

Cause of the sideways helmet: the doll loaded facial `.xcmsh` meshes with the extra Z-up conversion, then applied the file-space slot matrix. Scene import loads those compiled meshes without that extra Z-up. Measured slave head `G3_Head_Slave_Myrtana_01.xact`: `Slot_Hair` node 86 and `Slot_Helmet` node 88 are `[-1 0 0 | 0 -1 0 | 0 0 1 | 0 0 183.045]`. `Slot_Beard` node 87 is `[-1 0 0 | 0 -0.985 0.174 | 0 0.174 0.985 | 0 11.318 176.658]`.

Build after these corrections: solution Debug `--no-incremental` exit 0, 0 errors, 96 warnings. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, thirteen passed suite lines including `Human NPC dress factory tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Starting HEAD `8278eee`.

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 35797 / `D55EB1628CDECB2C6EC79FF7102FBB3C1540D6ADFEBC6ACDAB2D8C79CA879638`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.

## 17. Slave form corrections after the 19:19 test

The user tested the 19:12 slave form and asked for three corrections.

- Potion, drink and plant cards skip the extra card Z-up conversion and raster with the sword camera: yaw `CardYaw + PI`, pitch `0`. Those meshes are already tall on file Z, so the extra Z-up laid them flat. Arrow and bolt cards keep Z-up because those meshes are tall on file Y like swords, and they use the same sword camera instead of the ranged pitch `PI/2`. Bows and crossbows stay pitched. Potion, drink, plant, arrow and bolt cards skip inventory icons so the mesh raster is shown.
- Chest and other picker categories sit in a Chrome ComboBox dropdown to the right of search, matching the sector dropdown. The previous horizontal ListView chips are gone. Search with text still walks every category.
- The chest has a Plants category after Potions. Plants are UseType 17 or names containing `It_Plant` or `It_FakePlant`. Drinks stay in Food & Drink and raster as bottles.

Build after these corrections: WPF Debug to `%TEMP%\gwe-1919` exit 0, 0 errors, 54 warnings. Solution Debug `--no-incremental` into `bin\Debug` failed MSB3027/MSB3021 because GWE PID `9844` and Visual Studio PID `11776` locked the output. Formats.Tests `--no-incremental` exit 0, 0 errors, 44 warnings. Full harness exit 0, thirteen passed suite lines including `Human NPC dress factory tests passed.` Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`. Starting HEAD `f0de964`.

Protected hashes after harness:

- `D:\Data\testLevel` and DEC23 `testLevel01.lrentdat`: 8636 / `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- DEC56: 35797 / `D55EB1628CDECB2C6EC79FF7102FBB3C1540D6ADFEBC6ACDAB2D8C79CA879638`
- game mesh `New_Landscape_Cell_00.xcmsh`: 8734 / `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`
- `D:\Data\testLevel_DEC52` was missing and was not restored.

Interactive WPF **New NPC...** click was not run. Gothic 3 spawn of the corrected slave NPC was not launched.
