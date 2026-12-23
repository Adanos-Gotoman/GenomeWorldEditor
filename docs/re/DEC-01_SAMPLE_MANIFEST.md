# DEC-01 — Local sample manifest

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Правило:** в git только пути, размеры и SHA-256. Содержимое игровых файлов не копировалось.

Корни:

- Editor/data tree: `D:\Data\Data\`
- Retail game Data: `D:\Gothic 3\Data\`

Относительные пути ниже даны от `D:\Data\Data\`, кроме строк `GAME/Data/...`.

Это стартовый корпус DEC-01, не полный inventory всех 2422 `.node` / 6295 `.tple`. Первые паспорта: [genomfle/README.md](genomfle/README.md), [lrentdat/README.md](lrentdat/README.md), [node/README.md](node/README.md), [tple/README.md](tple/README.md), [secdat/README.md](secdat/README.md), [lrgeodat/README.md](lrgeodat/README.md), [prj/README.md](prj/README.md), [wrl/README.md](wrl/README.md), [wks/README.md](wks/README.md), [wksdat/README.md](wksdat/README.md), [db/README.md](db/README.md), [lrtpl/README.md](lrtpl/README.md). GUID evidence: [lrtpl/LRTPL_GUID_EVIDENCE.md](lrtpl/LRTPL_GUID_EVIDENCE.md). [lrgeo/README.md](lrgeo/README.md). [sec/README.md](sec/README.md). [lrent/README.md](lrent/README.md). [compiledinfos/README.md](compiledinfos/README.md). [ximg/README.md](ximg/README.md). [xnav/README.md](xnav/README.md). [stringtable/README.md](stringtable/README.md). Листинг pak: [pak/README.md](pak/README.md).

Полный разбор 8 tableless `.lrentdat`: [lrentdat/LRENTDAT_TABLELESS_GAP.md](lrentdat/LRENTDAT_TABLELESS_GAP.md).

## Manifest

| Relative path | Format | Size | SHA-256 | Version/class | Expected reader | Notes |
|---|---|---:|---|---|---|---|
| Projects_compiled/Projects.prj | .prj | 269 | D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D | GENOMFLE tableOff=84 gCProject | ProjectChain | compiled project root |
| Projects_compiled/Projects.prjdat | .prjdat | 58 | 7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66 | GENOMFLE tableOff=24 | ProjectChain | world name list |
| GAME/Data/Projects_compiled/Projects.prj | .prj | 269 | D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D | GENOMFLE tableOff=84 gCProject | ProjectChain | byte-identical editor copy |
| GAME/Data/Projects_compiled/Projects.prjdat | .prjdat | 58 | 7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66 | GENOMFLE tableOff=24 | ProjectChain | byte-identical editor copy |
| Projects_compiled/G3_World_01/G3_World_01.wrl | .wrl | 91 | DA352D050CE5C1B67954010D743BA4F8F6A2B4F4043F08C81C8D9480511892C2 | GENOMFLE tableOff=52 gCWorld | none dedicated | world header |
| Projects_compiled/G3_World_01/G3_World_01.wrldat | .wrldat | 86 | C64570F7B176B2066EDBF027D57617F6B0C0A3689ABF1215552054761110BD8D | GENOMFLE tableOff=18 | none dedicated | path to wrldatasc |
| Projects_compiled/G3_World_01/G3_World_01.wrldatasc | .wrldatasc | 18672 | FF675780D706F8E46281EDCF14201882269797E59BC842A1EADC7F2A2477D4FB | text `[Common]` | ProjectChain text | 446 sectors, 393 true |
| Projects_compiled/G3_StartUp/G3_StartUp.wrl | .wrl | 94 | 580BFEE8F860BA0CEBE3D13E84CAAE6884B420E0778A29E3AD56F79B42870805 | not GENOMFLE gCWorld | none dedicated | startup world header variant |
| Projects_compiled/G3_StartUp/G3_StartUp.wrldat | .wrldat | 50 | F56F4AD9C9A2A81A4235DADB7E39C92786FBC12984D549E6A227766D17FD8E81 | not GENOMFLE | none dedicated | unwrapped path to wrldatasc |
| Projects_compiled/G3_StartUp/G3_StartUp.wrldatasc | .wrldatasc | 127 | 226CAEB43728D5175E41AFA9D2F3834A4B394F92FF526F490CE1BFE756E715A2 | text `[Common]` | ProjectChain text | one SysDyn sector |
| Ini/G3_World_01_local.wrldatasc | .wrldatasc | 18547 | 8809D219627B1AA8BB70F5DB26976FD4FA455B591BBA7E016A948D0B39CA4F7E | text `[Sector.List]` | none dedicated | local editor list, all true |
| Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.secdat | .secdat | 53 | B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A | GENOMFLE inner 0x1B | SecDat | layer name list |
| Projects_compiled/G3_World_01/Start_Points/Start_Points.secdat | .secdat | 54 | FDE587FF92DC9387F392CE6BDC0E26DFFC3642C6E6AA2A88175414AD02CF5D21 | GENOMFLE inner 0x1B | SecDat | node-only layer list |
| Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.secdat | .secdat | 83608 | E460310CDB9742B0793E0C5DCB8624729C0D7354B39E292B2AB119C71EC22F8A | GENOMFLE inner 0x1B tableOff=4380 | SecDat | 2177 CStat names |
| Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX.secdat | .secdat | 67 | 7725032BE4FD0BAE4EC93217D2847B9D5A7368BFCB4AFD1F96E0523F10698920 | raw 0x1B | SecDat | unwrapped layer list |
| Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.secdat | .secdat | 57 | B98864011E439C85B7CD3167055A8B727EB1320D759085A063564F1451F726D1 | raw 0x1B | SecDat | startup raw list |
| Projects_compiled/G3_World_01/Myrtana/Kap_Dun_City/KapDun_Pr_asentation/KapDun_Pr_asentation.secdat | .secdat | 86 | B6E2A2C37EA4661E53FCE18F190E0762DC4E42BEC37AD6DC7B248F3CD6C60FA3 | GENOMFLE inner 0x1B | SecDat | Latin1 U+00E4 stems |
| Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.sec | .sec | 365 | 389D71B408CFD967CB89A31FF3500AE690DD887CB4BB2AA68EAA5586E7C41D31 | GENOMFLE tableOff=144 gCSector | SecDat reject | sibling header, extra byte 00 |
| Projects_compiled/G3_World_01/CPT_Content/CPT_Dynamic_Objects_01/CPT_Dynamic_Objects_01.sec | .sec | 365 | 7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001 | GENOMFLE tableOff=144 gCSector | none dedicated | 239 identical wrapped copies |
| Projects_compiled/G3_World_01/Myrtana/Geldern_City/G3_Myrtana_01_Geldern_Items_01/G3_Myrtana_01_Geldern_Items_01.sec | .sec | 365 | DB3C1EEAE25F15948FAB3F9E22BE1D466F4868FD95E52811F3A0EEE5689F818A | GENOMFLE tableOff=144 | none dedicated | VisualLoDFactor 00004040 |
| Projects_compiled/G3_World_01/World/_Level/G3_World_Lowpoly_01_Levelmesh_01/G3_World_Lowpoly_01_Levelmesh_01.sec | .sec | 365 | 5A9C5AF9527D618A5A22213E44AC23CE448EC8CFE79D3253316488BBE1BB7564 | GENOMFLE tableOff=144 | none dedicated | both float payloads differ |
| Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.sec | .sec | 441 | BC590B3B38C136CDFA03E4E85373D80D16D2B5BF571F0415EB2194F6E0066F51 | no GENOMFLE version 0x01 | SecDat reject | unwrapped gCSector |
| Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX.sec | .sec | 420 | 33FC91C760A2F3E9031F22467630CED31AD593837DA8E9760BCCC65DAC86931F | no GENOMFLE version 0x01 | SecDat reject | unwrapped gCSector |
| Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01.sec | .sec | 394 | 8F491D7A621603A2FBE80A6A443F1625DCF7FAB8EADCEA708B232237DABC94E3 | no GENOMFLE version 0x51 | SecDat reject | unwrapped gCSector |
| Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.lrgeodat | .lrgeodat | 197 | BA62797333DECE9B440768311342BD83BAC665162E221E52EE3C9C69170F00E6 | GENOMFLE tableOff=131 | SectorDoor/ContextBox | sector door box |
| Projects_compiled/G3_World_01/Myrtana/Ardea_City/G3_Myrtana_01_Ardea_NPC_01/G3_Myrtana_01_Ardea_NPC_01_SHyb.lrgeodat | .lrgeodat | 197 | 07E7AF1EEDF94E3C368FA768860CD673991136BC59E44652347B7C481C088FCC | GENOMFLE tableOff=131 | SectorDoor | finite SHyb door |
| Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/G3_World_01_x-105000y0z-35000_CStat.lrgeodat | .lrgeodat | 197 | A41BB198A77498EBDB0A428F0776F863FAB23FD5D1E5019D6D6EC820CA169BD6 | GENOMFLE tableOff=131 | SectorDoor null | infinite ContextBox |
| Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}_Spat.lrgeodat | .lrgeodat | 197 | F77126E0561563968C3A29809C80043D541476A468B08594059AFDD4BD4AAC29 | GENOMFLE tableOff=131 | SectorDoor null | zero ContextBox |
| Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX_Spat.lrgeodat | .lrgeodat | 209 | 89EFECB7D21DD669F0B8D160785891FE22699FB489CC899F0C1625961910A59D | no GENOMFLE | SectorDoor null | unwrapped spatial context |
| Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.lrgeo | .lrgeo | 264 | B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76 | GENOMFLE tableOff=90 gCGeometryLayer | none dedicated | 2405 identical wrapped copies |
| Projects_compiled/G3_World_01/World/_Level/G3_World_Demo_Border_01/G3_World_Border_Demo_01_SpG.lrgeo | .lrgeo | 316 | 3A4541EF0E12317E1F1F077641DCC4151B72C7D7D6D76AB04D8BA9DDFFAF682A | GENOMFLE tableOff=90 | none dedicated | wrapped OriginImportName path |
| Projects_compiled/G3_World_01/Myrtana/_Level/G3_Myrtana_01_Levelmesh_01/G3_Myrtana_Landscape_02_SpG.lrgeo | .lrgeo | 336 | F48FFCC932F9523D8FB9397DBF2A9A93738CD0FF234718E5A1DFBB23E6CCC181 | no GENOMFLE version 0x01 | none dedicated | unwrapped OriginImportName path |
| Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01_Spat.lrgeo | .lrgeo | 241 | EEDE771CA8C5E1EBE2E3120A5AEB73048527F55355669D3BA76DCB3F596A536B | no GENOMFLE version 0x51 | none dedicated | unwrapped, empty OriginImportName |
| Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.node | .node | 22097 | E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C | GENOMFLE version 0x53 tableOff=20605 | WorldFile/NodeFile | static layer with embedded table |
| Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.lrentdat | .lrentdat | 15476 | 4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557 | GENOMEDL 0x53 tableOff=7000 | WorldFile | working dynamic layer |
| Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.lrent | .lrent | 217 | 13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8 | GENOMFLE tableOff=78 gCDynamicLayer | none dedicated | 97 identical wrapped copies |
| Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.lrent | .lrent | 247 | 427D0D8498ED02CDC17F84789FE5B2F7A45208A73FA3F54DBA82D8293A84D608 | no GENOMFLE version 0x01 | WorldFile reject | unwrapped gCDynamicLayer |
| Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX.lrent | .lrent | 226 | D7A97AA0903D5A32B114DD518FBB0466DF8BEBE98A2F492023C3C74B5A575D69 | no GENOMFLE version 0x01 | WorldFile reject | unwrapped gCDynamicLayer |
| Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Lights_01/G3_Varant_01_MoraSul_Temple_Lights_01.lrent | .lrent | 200 | 1B0C8253F25B18CFA057695012B0607AA5D7777899147419B741D557CBE54C41 | no GENOMFLE version 0x51 | WorldFile reject | unwrapped gCDynamicLayer |
| Projects_compiled/compiledinfos_G3_StartUp.bin | compiledinfos | 29 | DAEDE07204AD8E34EF792F3502AD7DC63390E4B404CB46A26D19D8EAAAE5DEB9 | GENOMFLE tableOff=20 count=0 | none dedicated | empty stub |
| Projects_compiled/compiledinfos_G3_World_01.bin | compiledinfos | 4432595 | B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310 | GENOMFLE tableOff=3962915 count=4591 gCInfo_PS | none dedicated | working world infos |
| Infos/_compiledinfos_G3_World_01.bin | compiledinfos | 4432595 | B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310 | GENOMFLE tableOff=3962915 | none dedicated | byte-identical Projects_compiled copy |
| GAME/Data/Projects_compiled/compiledinfos_G3_World_01.bin | compiledinfos | 29 | DAEDE07204AD8E34EF792F3502AD7DC63390E4B404CB46A26D19D8EAAAE5DEB9 | GENOMFLE tableOff=20 count=0 | none dedicated | live game stub |
| GAME/Data/Projects_compiled.p00_33::compiledinfos_G3_World_01.bin | compiledinfos | 4432595 | B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310 | GENOMFLE tableOff=3962915 | none dedicated | matches loose Data |
| GAME/Data/Projects_compiled.cp33::compiledinfos_G3_World_01.bin | compiledinfos | 4432595 | 87215F9948F39C728A8797B68FA6F4E5F322E5E3018D06B88776CC23AE80BAC8 | GENOMFLE tableOff=3962915 | none dedicated | same size, 61 records differ |
| Templates/Editor/Editor/Editor_Editor_Lineal_01.tple | .tple | 3316 | 6D27FB92353F4E91FB0037B1C44FC811E5C72EF7040EC753DD0BAF8B2FE4D7C7 | GENOMFLE + GENOMETP tableOff=1990 | TemplateFileReader | template sample |
| Templates/Editor/Editor/Editor_Henkel.tple | .tple | 696 | 46436FEEB929E533D9C2DE15D24B8C480E7AAA0D98E73D6C249F4E2E5363C543 | GENOMFLE + GENOMETP tableOff=634 | TemplateFileReader | previously user-verified sample |
| Templates/NPC/_Monster/Goblin_Goblin.tple | .tple | 15705 | DFF9DC686154E3CBA093BE6159C27884B692AC63B25DE8B981AC737720EE6A84 | GENOMFLE + GENOMETP tableOff=7469 | TemplateFileReader | NPC template |
| Templates/Objects/Nature/Nature_Misc_G3_Object_Crystal_01.tple | .tple | 3523 | 4FB747ECBE54A7BB492B51383373E19C1EBD0CBA1E9D7C9906443537A1016814 | GENOMFLE + GENOMETP tableOff=1870 | TemplateFileReader | object template |
| Templates/Editor/Editor/Editor_MapMarker_Editor_MapMarker_01.tple | .tple | 753 | A0682AEE996DAFF168543D9326DD197F5253B2F096642679C5866CF1F02C54C3 | unwrapped GENOMETP | TemplateFileReader | trailing -1 warning |
| Templates/SFX/SFX_Foley_Animation/SFX_Environment/sfx_env_water_waterfall_03.tple | .tple | 1249 | 3D8042D21DD77BF56DF9455F1362C9229A9B4D3D961254E3208C4D85A0B152BB | GENOMFLE tableOff=853 | TemplateFileReader | table desync |
| Templates/Editor/EditorTest/EditorTest_ForceFieldTest.tple | .tple | 3105 | 4BBC70454573AB0153D6AB3969977B9FE65C40512B7F5400AE593F9963E23CC4 | starts 02 00 00 00 | TemplateFileReader reject | no GENOMETP |
| _compiledMesh/G3_Nordmar_Landscape_01/lod/G3_Nordmar_Landscape_Cell_4.xcmsh | .xcmsh | 2772 | DCE2814D59D7B0745CE730626CF99A86CDC96F7195B7A88512447B6FB651021E | GENOMFLE tableOff=2617 | XmshParser | landscape cell |
| _compiledMesh/G3_Objects_Myrtana_Misc_01/G3_Object_Crystal_01.xcmsh | .xcmsh | 49212 | DCD70B18A9B9F540158E70385DD722C0D7FE247DB070A7BEB7BBAA08FBB579F0 | no GENOMFLE, starts 01 00 01 01 | XmshParser | static mesh variant |
| _compiledPhysic/G3_Architecture_Arena_Manege_01_COL.xnvmsh | .xnvmsh | 51599 | 1BA0F927FB89ABFF8D68CA7E2FEB7665EE18CF1213E6823B9C360702A02214A9 | GENOMFLE tableOff=51537 | XnvmshParser | editor physic tree; do not mix with retail pak cook |
| _compiledAnimation/G3_Alligator_Body_01.xact | .xact | 866571 | BA13D83801CC549F0BCEC26C4E468076A7B2A88B55884A9611603F33A6A76220 | GENOMFLE tableOff=866498 | XactParser | actor |
| _compiledAnimation/Alligator_LieDead_None_None_P0_Ambient_Loop_N_Fwd_00_%_00_P0_0.xmot | .xmot | 11644 | 2F010E02E9650F749D53312E9D1E04832874E1420E88507B737A4889B242A3B3 | GENOMFLE tableOff=11635 | XmotParser | motion |
| _compiledMaterial/!FH_GRADIENTHELPERBLUE_MATERIAL.xshmat | .xshmat | 2013 | F4250916AFBF7601FBE8CCD4065D13FEC55F82F557A7439F2438AF536F6325B3 | no GENOMFLE | XshmatParser | material |
| Workspace/Data.wks | .wks | 298 | 526B9E4FADEE93AB41DF7AFD730266818147F6B804C2346BA6823387ADA3FB70 | no GENOMFLE gCWorkspace | none | ActiveProject=Projects |
| Workspace/Data.wksdat | .wksdat | 30 | 352BBC34F08FA821E0DCD415A9E6F1CBA677E4137E54069D13AA11400661976D | no GENOMFLE | none | Database then Projects |
| Workspace/Database.db | .db | 230 | 64D571E55D9E795827FA58D1CA50E464063E20974E00738B56F544ED93D78684 | GENOMFLE tableOff=72 gCDatabase | none | workspace database header |
| Workspace/Database.dbdat | .dbdat | 5793 | CDA034811D48CCCEB7A5B4B6876ADE57E4A2A146B85407472CE663302AC4F029 | GENOMFLE tableOff=670 | none | 325 template layer names |
| Templates/TemplateHeaders.lrtpl | .lrtpl | 150 | EEABE14951B839B476F35AC9F260089ECAD6BE1D6A6FE43A4E65CE7DB2531C9B | GENOMFLE tableOff=62 gCTemplateLayer | none | identical on 264 wrapped layers |
| Templates/TemplateHeaders.lrtpldat | .lrtpldat | 170 | 3C2399583B2E94A3A0FFA098C01E9941F1464835DB83172A595F46D5108CDBC4 | GENOMFLE tableOff=105 eCEntityTemplateContext | none | zero ID and ContextBox |
| Templates/TemplateHeaders.lrtpldatasc | .lrtpldatasc | 16 | C510D4BC7979AF36665F63CAA8CE8A5787BC487EED23716F76C09133A636294A | text [TemplateList] | none | empty list |
| Templates/Editor/Editor/Editor.lrtpldatasc | .lrtpldatasc | 313 | D5B18FEE7FCB9801017E0A719B7F896407C0B39FF6D3FA3BC181435AEFED1BE6 | text [TemplateList] | none | 4 templates |
| Templates/NPC/Myrtana/K_stenregion.lrtpldatasc | .lrtpldatasc | 83 | 16FC7932AD6FA1B0B7B2004572E13DBC065216E6A478909BA003BE37F3D5C51B | Latin1 FC | none | Ortega GUID matches two disk copies |
| Templates/VFX/VFX_Particles/VFX_Magic/VFX_Magic_Misc_VFX_Magic_TimeBubble_Target_01.tple | .tple | 5832 | 848BC3C181A00EDE7264EF1D4884720742B6B3EA142849ED10ECEF72485BB34E | GENOMFLE + GENOMETP | TemplateFileReader | list GUID mismatch |
| Templates/Items/Items/Items_Story/Maps_Story_It_Map_SaturasTempleKeys.tple | .tple | 4642 | ADD443D353EAF1114DEE2DEE7A0B6F50C641DAE458DF9CFC6968FFB24AF14C96 | GENOMFLE + GENOMETP | TemplateFileReader | list name case differs |
| Templates/NPC/Myrtana/Okara_Outdoor.lrtpl | .lrtpl | 152 | 4F9AF8F54E0C80F2E787501802D38A43AC97FE431F308579EEAA35A936B282D3 | no GENOMFLE version 0x01 | none | object name Okara_Outdoor |
| Templates/NPC/Myrtana/Okara_Outdoor.lrtpldat | .lrtpldat | 182 | 3167E1D4F7FB4CA84FB9B0DE4A2DBFF283ED6574170F598E9132D5F580FC017B | no GENOMFLE eCEntityTemplateContext | none | leftover ASCII in ContextBox |
| GAME/Data/Workspace.pak::Database.db | .db | 222 | 560988EC024F32389D60D4F36D7CC21BE0ED8EAEBA51F8E94EC1757D1822C993 | GENOMFLE tableOff=72 gCDatabase | none | pak variant; TemplateLayers type without __ptr64 |
| GAME/Data/Workspace.pak::Database.dbdat | .dbdat | 5771 | CC83E6D6737362AEC8D5CB8013978739F6D496D5B2CAB2408FEC057C5E05C253 | GENOMFLE tableOff=668 | none | 324 headers; no World_Spawn_Points |
| Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_Levelmesh_01/G3_Test_Faring_Dummy_Water_01_SpG.node | .node | 3052 | 86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A | not GENOMFLE | WorldFile reject | SpG variant |
| Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/G3_World_01_x-105000y0z-105000_CStat.node | .node | 336604 | 177C5D541C5DF7A11F90D1A0288EBEBF0FA60E27C9B098A5D7EE6B41DE2829B9 | GENOMFLE version 0x53 tableOff=319831 | WorldFile/NodeFile | retail CStat tree |
| Projects_compiled/G3_World_01/World/_Level/G3_World_Lowpoly_01_Levelmesh_01/G3_World_Lowpoly_01_Levelmesh_01_Spat.node | .node | 6621251 | 459063D77EB3D58106414537CFD6CC3AD7D435F92B8EE6AF6A6AFC7FAB9F5C6E | GENOMFLE version 0x53 tableOff=6608188 | WorldFile/NodeFile | atypical: empty entity names, first entity has classes |
| Projects_compiled/G3_World_01/Nordmar/_Level/G3_Nordmar_01_Levelmesh_02/G3_Nordmar_Landscape_Locations_01_COL_ADD_SpG.node | .node | 430 | 5C6F469FFB84D8BD0F79ADD21C16316FBF9EA5577E075FEBA9890D689BE69289 | GENOMFLE version 0x53 tableOff=415 | WorldFile/NodeFile | successful SpG, one Root entity |
| Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_VFX/G3_Myrtana_01_Faring_VFX_Spat.node | .node | 330 | 234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1 | not GENOMFLE | WorldFile reject | Spat variant |
| SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.node | .node | 3311 | 7E3C023FB2EAAE5E3CC40374AED01E13D271162CFD8B03B1C8AF32D534BEFFC1 | GENOMFLE version 0x53 | WorldFile/NodeFile | leftover outside Projects_compiled |
| _compiledImage/DotTex.dds | .dds | 174904 | 5038D29C709E3E08E96CE37EB479B64961BD3F67BFA879E75CF7290814C0B1A4 | DDS | texture bind | loose image; loose .ximg count remains 0 |
| Projects_compiled/stringtable.bin | stringtable.bin | 17513408 | 28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB | GENOMFLE tableOff=16871388 langs=10 | none dedicated | localization, not lrentdat class table |
| Strings/_stringtable.bin | stringtable.bin | 17513408 | 28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB | GENOMFLE tableOff=16871388 | none dedicated | byte-identical Projects_compiled copy |
| GAME/Data/Projects_compiled/stringtable.bin | stringtable.bin | 17513408 | 28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB | GENOMFLE tableOff=16871388 | none dedicated | live game loose copy |
| GAME/Data/Projects_compiled.p00_33::stringtable.bin | stringtable.bin | 17498823 | B8B8139CEE20594B9F5E624A81A707B5F84A937BEFF39D54E0A7B63727024F96 | GENOMFLE tableOff=16856820 langs=10 | none dedicated | p00 variant, different hash |
| Strings/stringtable.ini | stringtable.ini | 17337206 | 8C6A423D88A30B1F2F480169228C74536DA58038BEDF89AFB519653BB50BD404 | UTF-16 LE BOM | none | readable localization INI, 22256 keys |
| GAME/Data/Strings.pak::stringtable.ini | stringtable.ini | 17323708 | EC9257EBAFBD3BA120CA2F7BDD267DA7AC022D536D5D3D3ADAEAD64EE6AD6930 | UTF-16 LE BOM | none | pak INI, 22255 keys |
| Projects_compiled/G3_World_01/NavigationMap.xnav | .xnav | 17955112 | F5A45F461AEE5391DD92D7BFDB535EA9A748831CD0ED3B746AB3AD23BFD5BF6C | GENOMFLE GE3-NAV-MAP tableOff=17955057 | WorldFile reject | only local .xnav sample |
| GAME/Data/Projects_compiled.pak33::G3_World_01/NavigationMap.xnav | .xnav | 17955112 | F5A45F461AEE5391DD92D7BFDB535EA9A748831CD0ED3B746AB3AD23BFD5BF6C | GENOMFLE GE3-NAV-MAP | none | byte-identical loose control |
| Projects_compiled/G3_World_01/Myrtana/Montera_Outdoor/G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03/{B0AB0D87-9642-4E99-B5B4-D07BE69DD078}.lrentdat | .lrentdat | 6863356 | EDFDA75F2A72B8C1FCEE8F86B0045F85D50D60C0CE6C9A19FC85235D280C2FBC | GENOMEDL tableOff=0 | WorldFile | truncated tableless layer |
| Projects_compiled/G3_World_01/Nordmar/_Outdoor/G3_Nordmar_01_Outdoor_NPC_01/{4F32492E-0A06-4A93-9FF7-BA8404F88D1F}.lrentdat | .lrentdat | 124 | 1A99D8F32BE2F6CA6AC948B4835E1474144F82F285FAE2B7B86F96CC9D21E87B | GENOMEDL tableOff=0 | WorldFile | truncated after context |
| Projects_compiled/G3_World_01/Varant/AlShedim_City/G3_Varant_01_AlShedim_Dynamic_Objects_01/{CF5A236D-8D44-4472-BD78-2E83A4719C76}.lrentdat | .lrentdat | 124 | 34411A46547B370EE10E5FF70F97FD2F3ABD8CF39D009618171AD4EE48032BAC | GENOMEDL tableOff=0 | WorldFile | truncated after context |
| Projects_compiled/G3_World_01/Varant/MoraSul_Outdoor/G3_Varant_01_Outdoor_MoraSul_NPC_01/{4EBE4FCF-27C6-4835-889F-A61827F963F0}.lrentdat | .lrentdat | 406784 | 24654A8A2604FD3D1697F855FABD88A1D4F556E3E4A79C81051E8A3A7759985E | GENOMEDL tableOff=0 | WorldFile | truncated tableless layer |
| Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_MoraSul_Temple_Dynamic_Objects_01/{ABC69492-2381-454A-8B93-5825E1C4E7D1}.lrentdat | .lrentdat | 124 | 5B9C726301A0E23E469099FA225B8DB17D2F8C8B17BF8B1E99CAD2B49F68ABC0 | GENOMEDL tableOff=0 | WorldFile | truncated after context |
| Projects_compiled/G3_World_01/Varant/MoraSul_Temple/G3_Varant_01_Outdoor_MoraSul_Temple_Dynamic_Objects_01/{42B3018A-EF8A-4A8D-8CA7-8F28937093C8}.lrentdat | .lrentdat | 124 | 34082177C942FC5ECCF00C8492C279C3BDAE73E11E57889A7E8D1FBC36586BA9 | GENOMEDL tableOff=0 | WorldFile | truncated after context |
| Projects_compiled/G3_World_01/Varant/_Outdoor/G3_Varant_01_Outdoor_Dynamic_Objects_02/{90976D99-1115-4C3F-A13A-A9B7D5D4B6EB}.lrentdat | .lrentdat | 3185001 | 49BDC8B082242E127E33E8603B0ADAC1D3A143C0834C99C8D9B2086EA18DA14E | GENOMEDL tableOff=0 | WorldFile | truncated tableless layer |
| Projects_compiled/G3_World_01/Varant/_Outdoor/G3_Varant_01_Ruins_Dynamic_Objects_01/{C051A734-A680-4740-8CFA-D1CD8F243241}.lrentdat | .lrentdat | 124 | 76C70F9411277243E00B55CE75565F0331A863A805C5D5FA2ACB00DD68D284F5 | GENOMEDL tableOff=0 | WorldFile | truncated after context |
| Projects_compiled/G3_World_01/Myrtana/Ardea_City/G3_Myrtana_01_Ardea_NPC_01/{6D10B5AD-4161-4A78-A308-1450A565D9A7}.lrentdat | .lrentdat | 10 | 0021C548C98F8402975A77F92251FDE5394F8859B36E729FC2BBBF61FE9949B4 | GENOMEDL only | WorldFile reject | one of 7 identical 10-byte stubs |
| GAME/Data/Projects_compiled.pak33 | .pak | 180390899 | 8FE5E3F5810F3648E527FE275A5FF45089B8FA91E1A90ED4B019FA97FFFD2307 | 4 zero bytes then G3V0 | G3PakArchive | renamed original Projects_compiled.pak; Read() entries=8100 |
| GAME/Data/Projects_compiled.p00_33 | .pak | 6477811 | 232FDC71107DBC9C52C0CFE9001E0EC2AD3E08D5998A94C203593D42C2BED751 | 4 zero bytes then G3V0 | G3PakArchive | renamed original Projects_compiled.p00; Read() entries=2 |
| GAME/Data/Projects_compiled.cp33 | .pak | 333715 | 1D3863E8008F3133EA21F9859A5D6DCCCDD85F3759A126AA48343DC519F62737 | 4 zero bytes then G3V0 | G3PakArchive | renamed original Projects_compiled.cpt; Read() entries=1 |
| GAME/Data/Templates.pak | .pak | 21930333 | 06D6CBCE8CA5B363E12ED597DD4DD93131712F02CE6E46CBAF9F13DC46406034 | 4 zero bytes then G3V0 | G3PakArchive | retail templates; Read() entries=7273 |
| GAME/Data/Workspace.pak | .pak | 6820 | C06798A532ED0742C19F6BA7A2BF361E84AC86F2473C4F16D227D40A0EC999DD | 4 zero bytes then G3V0 | G3PakArchive | retail workspace; Read() entries=5 |
| GAME/Data/_compiledMesh.pak | .pak | 469926307 | 057F969522ACC0863052EB0F0C832E53E626329AF10339352026F0B02BB106FA | 4 zero bytes then G3V0 | G3PakArchive | retail meshes; Read() entries=6282 |
| GAME/Data/_compiledMesh.p00 | .pak | 4762562 | 6E9CA3DE41A1C866194D7BFBED6DD17B4ECAAEA0A1404D924E8C31115D8CA9F2 | 4 zero bytes then G3V0 | G3PakArchive | retail mesh increment; Read() entries=59 |
| GAME/Data/_compiledImage.pak | .pak | 611808737 | 73EC30209F6DDA901986257F0BCB8BEC61259CB0E4C05B2A0460BCC9D2DB4D8A | 4 zero bytes then G3V0 | G3PakArchive | retail images; Read() entries=1902, .ximg=1897 |
| GAME/Data/Projects_compiled.pak33::Projects.prj | .prj | 261 | 9AAA11B69B31019DF28339F85AA7147EF2DC94471F5CA986A79D01503984EAA0 | GENOMFLE tableOff=84 gCProject | ProjectChain | original packed variant; Worlds type without __ptr64 |
| GAME/Data/Projects_compiled.pak33::Projects.prjdat | .prjdat | 58 | 7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66 | GENOMFLE tableOff=24 | ProjectChain | byte-identical loose control |
| GAME/Data/Projects_compiled.pak33::G3_World_01/G3_World_01.wrl | .wrl | 91 | DA352D050CE5C1B67954010D743BA4F8F6A2B4F4043F08C81C8D9480511892C2 | GENOMFLE tableOff=52 gCWorld | none dedicated | byte-identical loose control |
| GAME/Data/Templates.pak::Editor/Editor/Editor_Editor_Lineal_01.tple | .tple | 3316 | 6D27FB92353F4E91FB0037B1C44FC811E5C72EF7040EC753DD0BAF8B2FE4D7C7 | GENOMFLE + GENOMETP tableOff=1990 | TemplateFileReader | byte-identical loose control |
| GAME/Data/Workspace.pak::Data.wks | .wks | 298 | 526B9E4FADEE93AB41DF7AFD730266818147F6B804C2346BA6823387ADA3FB70 | no GENOMFLE gCWorkspace | none | byte-identical loose control |
| GAME/Data/_compiledMesh.pak::G3_Nordmar_Landscape_01/lod/G3_Nordmar_Landscape_Cell_4.xcmsh | .xcmsh | 2772 | DCE2814D59D7B0745CE730626CF99A86CDC96F7195B7A88512447B6FB651021E | GENOMFLE tableOff=2617 | XmshParser | byte-identical loose control |
| GAME/Data/_compiledImage.pak::animation/G3_Animationen_Human_Babe_Cloth_Diffuse_S1.ximg | .ximg | 43800 | A23726721204C3217F6C42ED2A627D00497EBB414218B5C4CBA0D7832AFABE08 | GENOMFLE tableOff=43791 G3IMG@38 | XimgParser fail | first packed .ximg sample |
| _compiledImage/animation/G3_Animationen_Human_Babe_Cloth_Diffuse_S1.dds | .dds | 43832 | 0C1BF5BFB743E36EB6F3D87B9E6ED55557009D2B77A03BB3CF85291D212AFF81 | DDS 256x256 DXT1 mips=9 | texture bind | loose sibling of packed control |
| GAME/Data/_compiledImage.pak::_Intern/blue.ximg | .ximg | 120 | 0F92C68F2F6F4F7C91642F866928E3D932F41626600300387605672C8155DC83 | GENOMFLE G3IMG@38 4x4 DXT1 | XimgParser fail | smallest packed .ximg |
| GAME/Data/_compiledImage.pak::animation/G3_Human_Gorn__Hair_Diffuse_01.ximg | .ximg | 5592528 | 4BEB23118248485D478FFD5FEBA6D5A4ACCD04D89B145AEB0C9E3C6612FDAC10 | GENOMFLE G3IMG@38 2048x2048 DXT3 | XimgParser fail | largest packed .ximg |
| GAME/Data/_compiledImage.pak::_Intern/Vegetaion_AlphaDisolve.ximg | .ximg | 262240 | A81B11540E1C112F825ACD9D073220C164A6921746E2953DCDC535CAA2279289 | GENOMFLE format I32 21 | XimgParser fail | uncompressed packed .ximg |
| GAME/Data/_compiledImage.pak::level/G3_Misc_Cubemap_01.ximg | .ximg | 65712 | C973B2A0CFAD82A32AACD2B51F1C77C18121E98F6FD877FBFA6B9146A05CBB53 | GENOMFLE payload=6 chains | XimgParser fail | cubemap packed .ximg |

## Census notes

- Loose `D:\Data\Data\Projects_compiled`: 115 `.lrentdat`. `WorldFile.Open` на `1a09984`: 97 Success, 8 truncated `tableOff=0`, 7 stubs `file too small`, 3 файла без ведущего `GENOMFLE`.
- Loose `D:\Data\Data\Projects_compiled`: 2421 `.node`. `WorldFile.Open`: 2408 Success, 13 файлов без ведущего `GENOMFLE`. Все 2177 `*_CStat.node` имеют retail tree. Подробности: [node/README.md](node/README.md).
- Loose `D:\Data\Data`: 6295 `.tple`. `TemplateFileReader.Parse`: 6244 Success, 51 Failure. 6129 wrapped Success, 1 wrapped table desync, 115 unwrapped `GENOMETP` Success с trailing `-1`, 50 файлов с началом `02 00 00 00`. Подробности: [tple/README.md](tple/README.md).
- Loose `D:\Data\Data\Projects_compiled`: 297 `.secdat` и 297 `.sec`. `SecDat.Read`: 297 Success на `.secdat`, 0 Success на `.sec`. 294 wrapped `.secdat`, 3 raw. Подробности: [secdat/README.md](secdat/README.md).
- Loose `D:\Data\Data\Projects_compiled`: 2432 `.lrgeodat` и 2424 `.lrgeo`. `SectorDoor.TryRead`: 2297 finite door, 135 `null`. 2409 wrapped size 197. Подробности: [lrgeodat/README.md](lrgeodat/README.md).
- Loose `D:\Data\Data\Projects_compiled`: 2424 `.lrgeo`. 2405 wrapped size 264 byte-identical. 4 wrapped файла хранят путь в `OriginImportName`. 15 файлов без `GENOMFLE`. Подробности: [lrgeo/README.md](lrgeo/README.md).
- Loose `D:\Data\Data\Projects_compiled`: 100 `.lrent`. 97 wrapped size 217 byte-identical. 3 файла без `GENOMFLE`. Каждый `.lrent` имеет соседний `.lrentdat`. 15 GUID-`.lrentdat` соседнего `.lrent` не имеют. Подробности: [lrent/README.md](lrent/README.md).
- Локальные `.prj` / `.prjdat`: 4 одинаковые копии одного комплекта 269 / 58 байт. `ProjectChain.Open` на всех четырёх даёт `ActiveWorld=G3_World_01`. Подробности: [prj/README.md](prj/README.md).
- Локальные `.wrl` / `.wrldat` / `.wrldatasc`: compiled `G3_World_01.wrl` — `gCWorld` + `IsPersistable`; `.wrldat` хранит путь к `.wrldatasc`. Подробности: [wrl/README.md](wrl/README.md).
- Локальный `.wks`: один файл `Workspace/Data.wks`, класс `gCWorkspace`, `ActiveProject=Projects`, `ActiveDatabase=Database`. Подробности: [wks/README.md](wks/README.md).
- Локальный `.wksdat`: один файл `Workspace/Data.wksdat`, 30 байт, без `GENOMFLE`, имена `Database` и `Projects`. Pak-копия совпала. Подробности: [wksdat/README.md](wksdat/README.md).
- Локальные `.db` / `.dbdat`: loose `gCDatabase` 230 байт и 325 имён слоёв; pak вариант 222 / 5771 без `World_Spawn_Points`. Подробности: [db/README.md](db/README.md).
- Локальные `.lrtpl` / `.lrtpldat` / `.lrtpldatasc`: 325 / 325 / 328. 264 wrapped `.lrtpl` byte-identical. `.lrtpldatasc` хранит `[TemplateList]` и строки `{guid}:N=file.tple`. Подробности: [lrtpl/README.md](lrtpl/README.md).
- GUID `.lrtpldatasc` сверен с helper header `.tple`: 6124 совпадения, 2 mismatch, 17 нечитаемых `.tple`, 4 missing имени. Подробности: [lrtpl/LRTPL_GUID_EVIDENCE.md](lrtpl/LRTPL_GUID_EVIDENCE.md).
- `Projects_compiled.pak33` содержит 2424 `.lrgeo`; 2423 пути совпали с loose, KapDun отличается только encoding. Подробности: [lrgeo/README.md](lrgeo/README.md).
- `Projects_compiled.pak33` содержит 100 `.lrent`; 99 путей совпали с loose, KapDun отличается только encoding. Подробности: [lrent/README.md](lrent/README.md).
- Локальные `compiledinfos_*.bin`: stub 29 байт и рабочий `G3_World_01` 4432595 байт, 4591 `gCInfo_PS`. Живая игра держит stub. `p00_33` совпал с loose Data; `cp33` отличается на 61 записи. Подробности: [compiledinfos/README.md](compiledinfos/README.md).
- Packed `.ximg`: `_compiledImage.pak` содержит 1897 файлов, все GENOMFLE, `G3IMG` на offset 38. Loose `.ximg` остаётся 0. `XimgParser.Parse` отверг все 1897. Подробности: [ximg/README.md](ximg/README.md).
- Локальный `.xnav`: один уникальный `NavigationMap.xnav`, 17955112 байт, magic `GE3-NAV-MAP`. Копии Data / Partial_decompildes / pak33 совпали. Живой game `Projects_compiled` loose `.xnav` не держит. Подробности: [xnav/README.md](xnav/README.md).
- Локальный `stringtable.bin`: loose контроль 17513408 байт, 10 языков, 22256 ключей. Копии Data / `_stringtable.bin` / live game совпали. `p00_33` 17498823 байт, другой hash. Подробности: [stringtable/README.md](stringtable/README.md).
- SHA-256 считался `Get-FileHash -Algorithm SHA256` 2026-12-23.
- Pak listing 2026-12-23: текущий `G3PakArchive.Read` открыл `Projects_compiled.pak33` (8100 entries), `p00_33` (2), `cp33` (1), `Templates.pak` (7273), `Workspace.pak` (5), `_compiledMesh.pak` (6282), `_compiledMesh.p00` (59), `_compiledImage.pak` (1902). `Projects_compiled.pak33` / `.p00_33` / `.cp33` — переименованные оригиналы `Projects_compiled.pak` / `.p00` / `.cpt`. Подробности: [pak/README.md](pak/README.md).
- `Projects.prj` внутри переименованного оригинала pak — 261 байт, SHA `9AAA11B69B31019DF28339F85AA7147EF2DC94471F5CA986A79D01503984EAA0`. Loose контроль остаётся 269 байт. `.prjdat` совпадает.
- Восемь tableless `.lrentdat` внутри pak совпали с loose обрезанными копиями.
- Hash-census: `Projects_compiled.pak33` совпал с loose миром кроме `Projects.prj` и имён KapDun; `Templates.pak` дал 5 отличающихся `.tple`; `Workspace.pak` отличается только `Database.db` / `Database.dbdat`. Подробности: [pak/README.md](pak/README.md).

## Что ещё не сделано

- Регрессионный test project: в решении его по-прежнему нет.
