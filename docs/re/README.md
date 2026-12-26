# docs/re — reverse engineering GWE

Рабочая ветка: `gwe_projectStruct`.

Этот каталог хранит восстановленные знания, паспорта форматов и evidence. Игровые бинарники, PAK, DLL, PDB и пользовательские проекты сюда не копируются.

## Текущий статус

- **DEC-00R Knowledge Recovery** — собран 2026-12-23. См. [DEC-00R.md](DEC-00R.md).
- **DEC-01 sample manifest** — локальный корпус SHA-256 без бинарников в git. См. [DEC-01_SAMPLE_MANIFEST.md](DEC-01_SAMPLE_MANIFEST.md).
- **GENOMFLE passport** — первый проход контейнера. См. [genomfle/README.md](genomfle/README.md).
- **LRENTDAT passport** — первый проход `.lrentdat`. См. [lrentdat/README.md](lrentdat/README.md).
- **LRENT passport** — первый проход `.lrent` / `gCDynamicLayer`. См. [lrent/README.md](lrent/README.md).
- **COMPILEDINFOS passport** — первый проход `compiledinfos_*.bin`. См. [compiledinfos/README.md](compiledinfos/README.md).
- **XIMG passport** — первый проход packed `.ximg`. См. [ximg/README.md](ximg/README.md).
- **XNAV passport** — первый проход `.xnav`. См. [xnav/README.md](xnav/README.md).
- **STRINGTABLE passport** — первый проход `stringtable.bin`. См. [stringtable/README.md](stringtable/README.md).
- **STRINGTABLE.INI passport** — первый проход `stringtable.ini`. См. [stringtable-ini/README.md](stringtable-ini/README.md).
- **INI passport** — первый проход папки `Ini`. См. [ini/README.md](ini/README.md).
- **SKILLADMIN passport** — первый проход `skilladmin.txt`. См. [skilladmin/README.md](skilladmin/README.md).
- **SHADERCACHE passport** — первый проход `_ShaderCacheMaterialList.ini`. См. [shadercache/README.md](shadercache/README.md).
- **WORLDTXT passport** — первый проход runtime world txt `G3_World_01`. См. [worldtxt/README.md](worldtxt/README.md).
- **XLMP passport** — первый проход `.xlmp`. См. [xlmp/README.md](xlmp/README.md).
- **INFO passport** — первый проход `.info`. См. [info/README.md](info/README.md).
- **QUEST passport** — первый проход `.quest`. См. [quest/README.md](quest/README.md).
- **XCMsh passport** — первый проход `.xcmsh` / `.xlmsh`. См. [xcmsh/README.md](xcmsh/README.md).
- **XNVMSH passport** — первый проход `.xnvmsh`. См. [xnvmsh/README.md](xnvmsh/README.md).
- **XACT/XMOT passport** — первый проход `.xact` / `.xmot`. См. [xact/README.md](xact/README.md).
- **Diego head FXA FileInfo** — короткий section 16 size на двух Diego heads; после walk mesh читается. См. [xact/DIEGO_HEAD_FILEINFO.md](xact/DIEGO_HEAD_FILEINFO.md).
- **XSHMAT passport** — первый проход `.xshmat`. См. [xshmat/README.md](xshmat/README.md).
- **SPT passport** — первый проход `.spt`. См. [spt/README.md](spt/README.md).
- **DDS passport** — первый проход `.dds`. См. [dds/README.md](dds/README.md).
- **FX/FXGE/FXC passport** — первый проход `.fx` / `.fxge` / `.fxc`. См. [fx/README.md](fx/README.md).
- **TGA passport** — первый проход `.tga`. См. [tga/README.md](tga/README.md).
- **OGG passport** — первый проход `.ogg`. См. [ogg/README.md](ogg/README.md).
- **XLIP passport** — первый проход `.xlip`. См. [xlip/README.md](xlip/README.md).
- **FSB passport** — первый проход `.fsb`. См. [fsb/README.md](fsb/README.md).
- **Library passport** — первый проход editor `Library`. См. [library/README.md](library/README.md).
- **GUI passport** — первый проход `g3.gui.res` / `theme_g3.thm`. См. [gui/README.md](gui/README.md).
- **PROXY evidence** — payload `eCEntityProxy` / `eCTemplateEntityProxy` в NODE/LRENTDAT/TPLE. См. [proxy/README.md](proxy/README.md).
- **LRENTDAT tableless/truncated gap** — разобраны 8 файлов с `tableOff=0`. См. [lrentdat/LRENTDAT_TABLELESS_GAP.md](lrentdat/LRENTDAT_TABLELESS_GAP.md).
- **LRENTDAT unwrapped gap** — 3 `.lrentdat` без ведущего `GENOMFLE`. См. [lrentdat/LRENTDAT_UNWRAPPED_GAP.md](lrentdat/LRENTDAT_UNWRAPPED_GAP.md).
- **NODE passport** — первый проход `.node`. См. [node/README.md](node/README.md).
- **NODE unwrapped gap** — 13 `.node` без `GENOMFLE`. См. [node/NODE_UNWRAPPED_GAP.md](node/NODE_UNWRAPPED_GAP.md).
- **NODE 0x1E reader failure** — отказ и исправление `UnwrappedNodeFile.Read`. См. [node/NODE_1E_READER_FAILURE.md](node/NODE_1E_READER_FAILURE.md).
- **NODE 0x1E Sector Data verification** — независимая проверка интеграции. См. [node/NODE_1E_SECTORDATA_VERIFY.md](node/NODE_1E_SECTORDATA_VERIFY.md).
- **NODE 0x38 / 0x48 passport** — независимое измерение семи unwrapped файлов. См. [node/NODE_3848_PASSPORT.md](node/NODE_3848_PASSPORT.md).
- **NODE 0x38 / 0x48 corpus** — hashes, offsets и контрольные количества. См. [node/NODE_3848_CORPUS.md](node/NODE_3848_CORPUS.md).
- **NODE 0x38 / 0x48 unknown fields** — измеренные, но не интерпретированные поля. См. [node/NODE_3848_UNKNOWN.md](node/NODE_3848_UNKNOWN.md).
- **NODE 0x1E NavExtract verification** — независимая проверка извлечения NavZone. См. [node/NODE_1E_NAVEXTRACT_VERIFY.md](node/NODE_1E_NAVEXTRACT_VERIFY.md).
- **NODE 0x38 / 0x48 reader verification** — независимая проверка bounded reader. Первый проход на `8d9e349` зафиксировал отказ Offset5. Повторная проверка на `ed1c393` после `f6277ac`: все семь файлов читаются до EOF. См. [node/NODE_3848_READER_VERIFY.md](node/NODE_3848_READER_VERIFY.md).
- **TPLE passport** — первый проход `.tple`. См. [tple/README.md](tple/README.md).
- **TPLE legacy gap** — 51 отказ reader. См. [tple/TPLE_LEGACY_GAP.md](tple/TPLE_LEGACY_GAP.md).
- **TPLE RefTemplate evidence** — файловые цепочки и runtime `PatchEntity`. См. [tple/TPLE_REFTEMPLATE_EVIDENCE.md](tple/TPLE_REFTEMPLATE_EVIDENCE.md).
- **Property Sets evidence** — размеры, enum values, контрольные поля. См. [propertysets/README.md](propertysets/README.md).
- **Hierarchy evidence** — parent/child, NPC parts, NavZone owners, retail `ReadDependency` / `AttachChild`. См. [hierarchy/README.md](hierarchy/README.md).
- **World Graph** — confirmed / assumed / unknown связи. См. [worldgraph/README.md](worldgraph/README.md).
- **World load patch** — creator stamp, `Read@eCDynamicEntity` / `PatchWithTemplate`. См. [worldgraph/WORLD_LOAD_PATCH.md](worldgraph/WORLD_LOAD_PATCH.md).
- **PatchEntity override** — timestamp skip и политика world snapshot. См. [worldgraph/PATCH_ENTITY_OVERRIDE.md](worldgraph/PATCH_ENTITY_OVERRIDE.md).
- **Unwrapped runtime load** — retail Open / `ReadNodes` / accessor для файлов без `GENOMFLE`. См. [worldgraph/UNWRAPPED_RUNTIME.md](worldgraph/UNWRAPPED_RUNTIME.md).
- **SECDAT passport** — первый проход `.secdat`. См. [secdat/README.md](secdat/README.md).
- **SECDAT runtime load order** — retail `DoLoadData@gCSector` читает stems в порядке `.secdat`. См. [secdat/SECDAT_RUNTIME.md](secdat/SECDAT_RUNTIME.md).
- **LRGEODAT passport** — первый проход `.lrgeodat`. См. [lrgeodat/README.md](lrgeodat/README.md).
- **PRJ passport** — первый проход `.prj` / `.prjdat`. См. [prj/README.md](prj/README.md).
- **PRJ-03 independent variants** — поиск других compiled `.prj` и retail PAK. См. [prj/PRJ-03_INDEPENDENT_VARIANTS.md](prj/PRJ-03_INDEPENDENT_VARIANTS.md).
- **WRL passport** — первый проход `.wrl` / `.wrldat` / `.wrldatasc`. См. [wrl/README.md](wrl/README.md).
- **WKS passport** — первый проход `.wks`. См. [wks/README.md](wks/README.md).
- **WKSDAT passport** — первый проход `.wksdat`. См. [wksdat/README.md](wksdat/README.md).
- **DB passport** — первый проход `.db` / `.dbdat`. См. [db/README.md](db/README.md).
- **LRTPL passport** — первый проход `.lrtpl` / `.lrtpldat` / `.lrtpldatasc`. См. [lrtpl/README.md](lrtpl/README.md).
- **LRTPL GUID evidence** — сверка `{guid}` `.lrtpldatasc` с helper header `.tple`. См. [lrtpl/LRTPL_GUID_EVIDENCE.md](lrtpl/LRTPL_GUID_EVIDENCE.md).
- **LRGEO passport** — первый проход `.lrgeo`. См. [lrgeo/README.md](lrgeo/README.md).
- **SEC passport** — первый проход `.sec` / `gCSector`. См. [sec/README.md](sec/README.md).
- **PAK listing** — тома открыты текущим `G3PakArchive`; hash-census мира, шаблонов и workspace записан. `Projects_compiled.pak33` / `.p00_33` / `.cp33` — переименованные оригиналы. См. [pak/README.md](pak/README.md).
- Статус A не ставится без покрытия тестами и независимого подтверждения. `tests/GenomeWorldEditor.Vortice.Formats.Tests` на 2026-12-24 проходит proxy cases, format-gap cases, контрольные инварианты unwrapped walk, retail `Engine.dll` runtime bytes, creator stamp / world-load patch и `.secdat` load order.

## Правила

- Статусы доказанности A/B/C/R/U задаются в `docs/DECOMPILATION_ROADMAP.md`.
- Одно успешное чтение файла не повышает статус до A/B.
- Неизвестные поля остаются RAW/opaque.
- Локальные пути Data/игры указываются как источники; содержимое файлов в git не кладётся.

- **Dynamic Entity Factory evidence (DEC-18)** — измеренный runtime/file паспорт instantiate из TPLE. Production factory не писался. См. [entity_factory/README.md](entity_factory/README.md).
- **Static Entity Factory evidence (DEC-19)** — измеренный static create/save паспорт. No-donor factory не доказан. См. [static_entity_factory/README.md](static_entity_factory/README.md).
- **DEC-20 dynamic writer / editor parity** — editor PE32+ create/save/write path and unique Paladin stamp control. Save/reopen of a newly instantiated entity was not performed. См. [entity_factory/README.md](entity_factory/README.md) §15.
- **DEC-21 static editor placement** — editor `CreateSpatialEntity` remains save-time Root creation. Genome IL has no `CreateSpatialEntity` import. No-donor factory remains blocked. См. [static_entity_factory/README.md](static_entity_factory/README.md) §15.
- **DEC-22 NODE 0x38/0x48 runtime framing** — retail/editor `ReadNodesV56` / `ReadFile` do not match unwrapped samples. Nested writer parity unproven. См. [node/NODE_3848_READER_VERIFY.md](node/NODE_3848_READER_VERIFY.md) §9.
- **WorldFile 0x53 serializer baseline** — Formats.Tests and independent `Bytes()` dump: SHyb, CStat `x-105000y0z-105000`, CPT and Paladin round-trip byte-identical. firstDiff -1. This is not no-donor creation and not NODE 0x38/0x48.

- **Entity Factory design contracts** — separate Dynamic/Static creation boundaries, evidence gates and current code audit. См. [../architecture/ENTITY_FACTORY_CONTRACTS.md](../architecture/ENTITY_FACTORY_CONTRACTS.md).

- **DEC-25 NODE 0x38/0x48 outer-open framing** — `ReadFile` receives offset 2 after U16 version. Runtime load remains unproven. См. [node/NODE_3848_READER_VERIFY.md](node/NODE_3848_READER_VERIFY.md) §10.

- **DEC-24 static mesh command chain** — Genome UI has no no-donor `.xcmsh` placement path. Factory remains blocked. См. [static_entity_factory/README.md](static_entity_factory/README.md) §16.

- **DEC-23 dynamic instantiate experiment** — disposable `testLevel_DEC23` copy, baseline hashes and manual Paladin_02 procedure. Experiment not passed. 2026-12-25: original Genome binaries now live at `D:\GenomeOriginal`; shortcut `-compiledprojects` crashes; GUI instantiate/save/reopen still not performed. См. [entity_factory/README.md](entity_factory/README.md) §16.7.

- **DEC-26 dynamic writer prefix / creator-stamp tail** — `0x40` is persisted `.lrentdat` data consumed by `Read@gCEntity`. Stamp last 4 bytes are the `bCPropertyID` DWORD; measured tails `00000000`; nonzero meaning U. См. [entity_factory/README.md](entity_factory/README.md) §17.

- **DEC-27 static creation outside Genome UI** — scanned retail/editor runtime APIs and relocated Genome IL. No no-donor compiled-`.xcmsh` constructor found. Closest path is ASE/BSE/SCE import-compile `RunGeomEntityPass`. Factory remains blocked. См. [static_entity_factory/README.md](static_entity_factory/README.md) §17.

- **DEC-29 Formats.Tests execution** — HEAD `22b3091`, full harness exit 0, eight passed suite lines, zero skips. Source and fixtures unchanged. См. `AGENTS.md` Grok result DEC-29.

- **DEC-28 NODE 0x38/0x48 runtime outcome** — offset-2 `ReadFile` size is Offset5 * 256 + 1; V56 count is `1375732736`. No other NODE runtime reader found. Runtime load not captured. См. [node/NODE_3848_READER_VERIFY.md](node/NODE_3848_READER_VERIFY.md) §11.

- **Formats.Tests after atomic TPLE conversion** — HEAD `ad2bec7`, full harness exit 0, eight passed suite lines, zero skips. Source and fixtures unchanged. См. `AGENTS.md` Grok result Formats.Tests after atomic TPLE conversion.

- **DEC-30 Formats.Tests execution** — HEAD `f73d980`, full harness exit 0, eight passed suite lines, zero skips. PreparedDynamicEntity tests ran. Source and fixtures unchanged. См. `AGENTS.md` Grok result DEC-30.

- **DEC-31 Formats.Tests execution** — HEAD `6bd26a6`, full harness exit 1. Compile failed on unqualified `CultureInfo` at `Program.cs:529`. Suite did not run. Source and fixtures unchanged. См. `AGENTS.md` Grok result DEC-31.

- **DEC-32 Formats.Tests execution** — HEAD `9d652ea`, full harness exit 1. Compile failed on unqualified `CultureInfo` at `Program.cs:529`. Suite did not run. Destination preflight tests did not execute. Source and fixtures unchanged. См. `AGENTS.md` Grok result DEC-32.

- **DEC-33 Formats.Tests execution** — HEAD `0554d89`, full harness exit 1. Compile failed on unqualified `CultureInfo` at `Program.cs:529`. Suite did not run. Template-default snapshot assertions did not execute. Source and fixtures unchanged. См. `AGENTS.md` Grok result DEC-33.

- **DEC-34 Formats.Tests execution** — HEAD `fcbc06c`, full harness exit 1. Compile failed on unqualified `CultureInfo` at `Program.cs:529`. Suite did not run. Destination preflight, template-default and LocalMatrix defensive-copy assertions did not execute. Source and fixtures unchanged. См. `AGENTS.md` Grok result DEC-34.

- **DEC-35 native Dynamic record capture** — HEAD `c234378`. Genome launch crashed; no editor-produced Paladin record. Disposable copy hashes unchanged. Experiment not passed. См. [entity_factory/README.md](entity_factory/README.md) §18.

- **DEC-36 Formats.Tests execution** — HEAD `3feb7ee`, full harness exit 0, eight passed suite lines, zero skips. DEC-32/33/34 preparation assertions ran and passed. Source and fixtures unchanged. Original Genome diagnosis was not performed in this GWE chat. См. `AGENTS.md` Grok result DEC-36.

- **DEC-36 Formats.Tests execution** — PASS on exact code HEAD `3feb7ee`: 0 build errors, 44 existing warnings, eight passed suite lines, zero skips; DEC-32/33/34 assertions passed. Only documentation changed after this code HEAD, so evidence applies to current source. DEC-37 duplicate rerun closed.
- **DEC-38 Dynamic envelope/creator-stamp audit** — wrapped `0x40`/`0x53` prefix, optional 20-byte stamp and shared-body boundary reconciled on 35437 retail records plus Paladin/CPT/SysDyn controls. Stamp/GUID tails measured `00000000`; nonzero meaning U. No-donor writer still blocked. См. [entity_factory/README.md](entity_factory/README.md) §19.

- **DEC-39 / DEC-41 Formats.Tests execution** — HEAD `fb8d3c2`, full harness exit 0, eight passed suite lines, zero skips. Creator flag 2, zero/duplicate/deleted GUID rejection, unchanged destination `Table` / `StrIdx`, `TemplateCreatorStamp` provenance, and DEC-32/33/34 assertions ran and passed. Source and fixtures unchanged. DEC-40 audit had not started. См. `AGENTS.md` Grok result DEC-41.

- **DEC-40 Sector Data disk-authority audit** — HEAD `4c0be05`. Expanded payload rows are disk-backed after `3ecaa25` / `84fde71`. File/folder counts, hidden flags and loose rows still come from `LoadedScene`. CPT/Ardea/Faring VFX/Start_Points/Dummy Water reconciled. См. [secdat/SECTOR_DATA_DISK_AUTHORITY.md](secdat/SECTOR_DATA_DISK_AUTHORITY.md).

- **DEC-42 Sector Data latest-head re-audit** — HEAD `4cdaa75`. File/folder labels are disk names only. Hidden-all glyph and loose row remain viewport overlays. `.sec` / `.lrent` are listed, but current readers fail the loose corpus. NODE `0x38`/`0x48` still not dispatched. См. [secdat/SECTOR_DATA_LATEST_HEAD.md](secdat/SECTOR_DATA_LATEST_HEAD.md).

- **DEC-46 Sector Data extension roles** — HEAD `22fbe7e`. `.sec` / `.lrent` / `.lrgeo` / `.lrgeodat` visible and non-expandable. `.secdat` is the only Sector Data payload caller of `SecDat.Read`. `.lrentdat` / `.node` are entity payload readers. Sibling labels unique after `c5cd636`. Manifest child rows remain stem Entity rows. См. [secdat/SECTOR_DATA_EXTENSION_ROLES.md](secdat/SECTOR_DATA_EXTENSION_ROLES.md).

- **DEC-47 Sector Data manifest resolution** — HEAD `1a43556`. Retail first list opens `.lrent`, second list opens `.lrgeo`. Corpus sibling hits 98/100 dynamic and 2403/2405 geometry; misses are KapDun U+00E4. Current `RevealPayloadName` lands on `.lrentdat` / `.node`. См. [secdat/SECTOR_DATA_MANIFEST_RESOLUTION.md](secdat/SECTOR_DATA_MANIFEST_RESOLUTION.md).

- **DEC-47 typed manifest navigation verification** — HEAD `b522606`. First list exposes `.lrent` + `.lrentdat`; second list exposes `.lrgeo` + `.lrgeodat`. KapDun U+00E4 stays Missing. Defects: stem log counts artifact rows; Entity stamp rewrites labels to full paths. См. [secdat/SECTOR_DATA_TYPED_MANIFEST.md](secdat/SECTOR_DATA_TYPED_MANIFEST.md).

- **DEC-47 correction re-verification** — HEAD `8315bb8`. `[Missing]`/filename labels, no assign `+`, inert empty eye, stem-count diagnostic, and SECDAT list ordinals verified. KapDun U+00E4 stays Missing. См. [secdat/SECTOR_DATA_MANIFEST_CORRECTIONS.md](secdat/SECTOR_DATA_MANIFEST_CORRECTIONS.md).

- **DEC-47 malformed manifest stem hardening** — HEAD `29e3487`. Empty/`.`/`..`/rooted/separator/NUL stems are Invalid before path construction. Valid siblings still resolve. KapDun U+00E4 stays Missing, not Invalid. См. [secdat/SECTOR_DATA_MANIFEST_STEMS.md](secdat/SECTOR_DATA_MANIFEST_STEMS.md).

- **Sector-local Entity Proxy Catalog resolution** — HEAD `528f6fd`. `ResolveSectorLayer` prefers same-folder `.node` / `.lrentdat`. Loose corpus local 2501 / fallback 0 / miss 4 / ambiguous 0. Synthetic duplicate-leaf local wins. См. [secdat/SECTOR_LOCAL_PROXY_RESOLUTION.md](secdat/SECTOR_LOCAL_PROXY_RESOLUTION.md).

- **DEC-48 Entity Admin layer mapping** — HEAD `e482014`. Retail second list opens `.lrgeo`; same-stem `.node` is entity payload. Catalog still indexes `.node` / `.lrentdat`. См. [secdat/DEC48_ENTITY_ADMIN_LAYER_MAPPING.md](secdat/DEC48_ENTITY_ADMIN_LAYER_MAPPING.md).

- **Entity Admin proxy catalog diagnostics** — HEAD `0bd7882`. Parse-failure issues and binary signatures verified. Project catalog 2472/0 fail; DEC-48 loose five parser gaps remain outside the active chain. См. [secdat/PROXY_CATALOG_BINARY_DIAGNOSTICS.md](secdat/PROXY_CATALOG_BINARY_DIAGNOSTICS.md).

- **DEC-49 exact-HEAD writer verification** — HEAD `ba34d79`. After `a83567a`, Debug builds and full harness passed. Disposable Paladin copy reopened both append paths. Retail Gothic 3 load was not run. См. [lrentdat/DEC49_EXACT_HEAD.md](lrentdat/DEC49_EXACT_HEAD.md).

- **Sector Data spatial-entity manifest association** — HEAD `ba34d79`. Geometry stems show `.lrgeo` / `.lrgeodat` / same-stem `.node`. Loose `.node` 2403/2; both KapDun U+00E4 stay Missing. `0x38`/`0x48` remain unintegrated. См. [secdat/SECTOR_DATA_SPATIAL_ENTITY.md](secdat/SECTOR_DATA_SPATIAL_ENTITY.md).

- **DEC-51 Diego NPC creation evidence** — HEAD `e8380ca`. Canonical Diego TPLE/instance, 16-set NPC chain, FreePoint link and TEMP prototype measured. Gothic 3 load was not run. См. [entity_factory/DEC51_DIEGO_NPC.md](entity_factory/DEC51_DIEGO_NPC.md).

- **DEC-52 production Diego factory API** — HEAD `a8f3486`. `TryCreateDiegoBundle` создаёт Diego + Stand + Head + Body на disposable `testLevel_DEC23` copy. Пользователь подтвердил Gothic 3 spawn Diego из `D:\Data\testLevel_DEC52`. См. [entity_factory/DEC52_DIEGO_FACTORY.md](entity_factory/DEC52_DIEGO_FACTORY.md).

- **DEC-56 Create Diego UI re-verification** — HEAD `461c761`. WPF Debug собрался. DataRoot `D:\Data\Data`, DEC52 targets резолвятся, UI write/reopen на `testLevel_DEC56` прошли. См. [entity_factory/DEC56_CREATE_DIEGO_UI.md](entity_factory/DEC56_CREATE_DIEGO_UI.md).
- **Diego editor visibility** — HEAD `a4d8dc8` plus FileInfo walk. Diego head `.xact` читается, DEC56 scene ставит Head_Diego и Body. См. [xact/DIEGO_HEAD_FILEINFO.md](xact/DIEGO_HEAD_FILEINFO.md).
- **DEC-53/54/55 Create Diego UI verification** — HEAD `0fabc12`. WPF Debug не собрался: CS0103 `MeshViewport`. Destination picker, catalog root и camera Y/Z измерены. См. [entity_factory/DEC55_CREATE_DIEGO_UI.md](entity_factory/DEC55_CREATE_DIEGO_UI.md).
- **Diego entity delete** — leftover Diego/Stand stay in `.lrentdat` after scene Delete of Head/Body. `TryDeleteEntityBundle` and Sector Data **Delete entity** remove the bundle from the world file. См. [lrentdat/ENTITY_DELETE.md](lrentdat/ENTITY_DELETE.md).
- **Human NPC dress factory** — starting HEAD `9049422`. New NPC is skeleton + chosen Head/Body + TreasureSet weapon/inventory, not the Diego clone. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).
- **Human NPC card paper-doll form** — starting HEAD `657cbb2`. Listing dialog replaced by appearance/equipment silhouettes, chest inventory, and card pickers. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).
- **Human NPC slave paper-doll form** — starting HEAD `a70ae29`. New NPC opens on a regular slave, live body/head/hair rasters, clickable parts, side weapon/shield/ranged cards, chest-only quantity. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).
- **Human NPC slave form corrections** — starting HEAD `b28eb6c`. Chest quantity under icons, swapped hand cards, full-height front NPC, no icon captions, skills removed from the chest, helmet `ResourceFileName`, vertical front weapons. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).
- **Human NPC slave form 02:59 corrections** — starting HEAD `f03cc9d`, verification HEAD `cafd243`. Ring/hair/beard/helmet rasters flip vertically, bows face the viewer, two-handed weapons clear the other hand and shield, beard is selectable, head regions replace facial pictograms. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).

- **Human NPC slave form 03:29 corrections** — starting HEAD `f8f6a53`. Hair/beard/helmet cards use the Mesh Admin view flipped vertically, head hits follow the contour, helmets draw on the preview only, rings tilt 45 degrees, destination sits after the name, the doll and weapon cards are larger, and the wallet replaces the chest on the right. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).

- **Human NPC icon captions on one line** — starting HEAD `f592334`. Form and picker captions use NoWrap and width 240 so item names fit on one line. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).

- **Human NPC slave form 03:51 corrections** — starting HEAD `5e64aa0`. Destination is a dropdown after the name, the window is smaller with a fixed height, weapon cards replace the former jewelry and chest places, card rasters restore the previous view plus Static Entity yaw, and the head catalog keeps unique visuals including the female Babe head. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).

- **Human NPC slave form 04:10 corrections** — starting HEAD `5dd0158`. Amulet sits higher toward the neck, rings stay on the wrists, helmet/hair/beard cards raster at 45 degrees with the 180 degree yaw, rings raster at 45 degrees facing forward, the chest marks cards and fills inventory on Done, and the sector dropdown uses the application chrome. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).

- **Human NPC slave form 18:23 corrections** — starting HEAD `5c486e8`. Helmet, hair and beard cards use the Static Entity camera, picker cards stay one size in five columns with captions, armor cards show the worn body, arrows and bolts are in Ranged Weapon, and the chest filter is a ListView of sixteen categories. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).

- **Human NPC slave form 19:12 corrections** — starting HEAD `8278eee`. A chosen helmet, hair or beard draws seated on the current head with scene seating. Hair and beard card menus draw each style on that head. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).

- **Human NPC slave form 19:19 corrections** — starting HEAD `f0de964`. Potion, drink, plant, arrow and bolt cards raster vertically like swords. Picker categories sit in a dropdown. The chest has a Plants category. См. [entity_factory/HUMAN_NPC_DRESS.md](entity_factory/HUMAN_NPC_DRESS.md).
