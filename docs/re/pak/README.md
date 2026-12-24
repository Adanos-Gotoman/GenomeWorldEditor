# PAK — listing томов

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** листинг томов текущим `G3PakArchive`. `Projects_compiled.pak33` / `.p00_33` / `.cp33` — переименованные оригиналы `Projects_compiled.pak` / `.p00` / `.cpt`. Известная схема G3V0 заново не разбиралась. Статус A не ставится: test project нет.  
**Reader эталона:** `G3PakArchive.Read` / `ReadEntry` / `Find`.  
**Правило:** содержимое pak в git не копировалось. Парсер не менялся.

Связанные документы: корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope

Этот проход закрывает открытый пункт DEC-01: открыть тома после выравнивания streamed header и записать SHA-256 внутренних образцов уже описанных форматов.

Проверены тома `D:\Gothic 3\Data\`:

- `Projects_compiled.pak33`, `Projects_compiled.p00_33`, `Projects_compiled.cp33`
- `Templates.pak`
- `Workspace.pak`
- `_compiledMesh.pak`, `_compiledMesh.p00`
- `_compiledPhysic.pak`
- `_compiledAnimation.pak`
- `_compiledMaterial.pak`
- `Materials.pak`
- `_compiledImage.pak`
- `Lightmaps.pak`
- `Infos.pak`, `Infos.cpt`
- `Quests.pak`
- `Speedtrees.pak`
- `gui.pak`

## 1.1 Живые имена Projects_compiled

На диске нет `Projects_compiled.pak`, `Projects_compiled.p00` и `Projects_compiled.cpt`. Поиск 2026-12-23 по `D:\Gothic 3`, `D:\Data`, `D:\GWE`, Documents, Desktop и Downloads нашёл только переименованные файлы.

| Живое имя | Исходное имя | Size | SHA-256 | LastWriteTime |
|---|---|---:|---|---|
| `Projects_compiled.pak33` | `Projects_compiled.pak` | 180390899 | `8FE5E3F5810F3648E527FE275A5FF45089B8FA91E1A90ED4B019FA97FFFD2307` | 15.12.2026 16:22:35 |
| `Projects_compiled.p00_33` | `Projects_compiled.p00` | 6477811 | `232FDC71107DBC9C52C0CFE9001E0EC2AD3E08D5998A94C203593D42C2BED751` | 15.12.2026 16:21:53 |
| `Projects_compiled.cp33` | `Projects_compiled.cpt` | 333715 | `1D3863E8008F3133EA21F9859A5D6DCCCDD85F3759A126AA48343DC519F62737` | 15.12.2026 16:21:53 |

Размеры совпадают с ранее записанными оригиналами. Даты остались датами установки GOG 15.12.2026. Соседние розничные тома сохранили исходные расширения: `Templates.pak` / `Templates.cpt`, `Infos.pak` / `Infos.cpt`, `_compiledMesh.pak` / `_compiledMesh.p00`.

Переименование меняет только имя файла. `G3PakArchive.Read` открывает том по пути и расширение не проверяет. В `Engine.dll` есть `.pak`, `%s/%s.p0%i` и `.cpt`; строки `.pak33` нет.

Логи монтирования:

- `ge3log0.log` 16.12.2026 13:48 монтировал `Projects_compiled.p00` и `Projects_compiled.cpt`.
- `ge3log2.log` и `ge3log3.log` 16.12.2026 ещё монтировали `Projects_compiled.cpt`.
- `Lastlog_GE3.log` 22.12.2026 23:15 монтирует `Data/Projects` -> `Data/Projects_compiled` и не монтирует `Projects_compiled.cpt` / `.p00`. `Templates.cpt` и `_compiledMesh.p00` монтируются.

Листинг и hash-census читают байты переименованного оригинала. Это содержимое исходного архива. Текущая игра этот том не монтирует. Первый проход листинга записал живые имена как розничные и переименование не отметил.

## 2. Header

На всех семнадцати томах первые 8 байт — `00 00 00 00` + `G3V0`. Поле `volumeSize` на offset 40 равно размеру файла минус 4. Хвост файла — 4 нулевых байта.

`G3PakArchive.Read(path)` открыл каждый том. Для томов не больше 250000000 байт `Read(byte[])` дал то же число записей. Для `_compiledMesh.pak`, `_compiledImage.pak` и `_compiledAnimation.pak` `Read(byte[])` в этом проходе не гонялся. Для `_compiledMaterial.pak`, `Materials.pak` и `Speedtrees.pak` `Read(byte[])` дал то же число записей.

На всех перечисленных томах `header encryption=0`, записей с `Encryption != 0` нет, записей с выходом за размер файла нет. Сжатие только `0` stored и `2` zlib.

## 3. Listing

| Том | Size | Entries | Состав |
|---|---:|---:|---|
| `Projects_compiled.pak33` | 180390899 | 8100 | мир: 115 `.lrentdat`, 100 `.lrent`, 2421 `.node`, 297 `.secdat`, 297 `.sec`, 2432 `.lrgeodat`, 2424 `.lrgeo`, 2 `.wrl`, 1 `.prj` |
| `Projects_compiled.p00_33` | 6477811 | 2 | `compiledinfos_G3_World_01.bin`, `stringtable.bin` |
| `Projects_compiled.cp33` | 333715 | 1 | `compiledinfos_G3_World_01.bin` |
| `Templates.pak` | 21930333 | 7273 | 6295 `.tple` |
| `Workspace.pak` | 6820 | 5 | `Data.wks`, `Data.wksdat`, `Database.db`, `Database.dbdat`, `skilladmin.txt` |
| `_compiledMesh.p00` | 4762562 | 59 | 58 `.xcmsh`, 1 `.xlmsh` |
| `_compiledMesh.pak` | 469926307 | 6282 | 5392 `.xcmsh`, 108 `.xlmsh`, 782 `.xnvmsh` |
| `_compiledPhysic.pak` | 112217479 | 6735 | 6735 `.xnvmsh` |
| `_compiledAnimation.pak` | 153211667 | 6324 | 387 `.xact`, 5937 `.xmot` |
| `_compiledMaterial.pak` | 2671445 | 1151 | 1150 `.xshmat`, 1 `_ShaderCacheMaterialList.ini` |
| `Materials.pak` | 1087318 | 46 | 16 `.fx`, 29 `.tga`, 1 `.dds` |
| `_compiledImage.pak` | 611808737 | 1902 | 1897 `.ximg`, 1 `.dds`, 4 `.tga` |
| `Lightmaps.pak` | 138313391 | 11233 | 11233 `.xlmp` |
| `Infos.pak` | 3827280 | 4591 | 4591 `.info` |
| `Infos.cpt` | 52014 | 62 | 62 `.info` |
| `Quests.pak` | 402553 | 570 | 570 `.quest` |
| `Speedtrees.pak` | 217278 | 98 | 98 `.spt` |
| `gui.pak` | 79504282 | 79 | 77 `.dds`, 1 `.gui.res`, 1 `.thm` |

`Projects_compiled.pak33` не содержит `.wks`. Счётчики `.lrentdat` / `.lrent` / `.node` / `.secdat` / `.sec` / `.lrgeodat` / `.lrgeo` совпали с loose census `D:\Data\Data\Projects_compiled`. Счётчик `.tple` в `Templates.pak` совпал с loose census 6295.

`_compiledMesh.p00` не содержит `G3_Varant_Landscape_Cell_4.xcmsh` и `New_Landscape_Cell_00.xcmsh`. `_compiledImage.pak` не содержит loose `DotTex.dds`.

`Infos.pak` счётчик 4591 совпал с loose `D:\Data\Data\Infos\G3_World_01`. `Infos.cpt` — overlay из 62 `.info`. `Quests.pak` счётчик 570 совпал с loose `D:\Data\Data\Quests\G3_World_01`. `Quests.cpt` нет.

## 4. Внутренние образцы

SHA-256 считался по распакованным байтам `ReadEntry`.

| Pak path | Size | SHA-256 | Сверка с loose `D:\Data\Data` |
|---|---:|---|---|
| `Projects_compiled.pak33` / `Projects.prj` | 261 | `9AAA11B69B31019DF28339F85AA7147EF2DC94471F5CA986A79D01503984EAA0` | отличается от 269-байтного контроля |
| `Projects_compiled.pak33` / `Projects.prjdat` | 58 | `7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66` | совпадает |
| `Projects_compiled.pak33` / `G3_World_01/G3_World_01.wrl` | 91 | `DA352D050CE5C1B67954010D743BA4F8F6A2B4F4043F08C81C8D9480511892C2` | совпадает |
| `Projects_compiled.pak33` / `G3_World_01/G3_World_01.wrldat` | 86 | `C64570F7B176B2066EDBF027D57617F6B0C0A3689ABF1215552054761110BD8D` | совпадает |
| `Projects_compiled.pak33` / `G3_World_01/G3_World_01.wrldatasc` | 18672 | `FF675780D706F8E46281EDCF14201882269797E59BC842A1EADC7F2A2477D4FB` | совпадает |
| `Projects_compiled.pak33` / `G3_StartUp/G3_StartUp.wrl` | 94 | `580BFEE8F860BA0CEBE3D13E84CAAE6884B420E0778A29E3AD56F79B42870805` | совпадает с loose контролем паспорта WRL |
| `Projects_compiled.pak33` / `.../CPT_Quest_NPC_01.secdat` | 53 | `B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A` | совпадает |
| `Projects_compiled.pak33` / `.../CPT_Quest_NPC_01.sec` | 365 | `389D71B408CFD967CB89A31FF3500AE690DD887CB4BB2AA68EAA5586E7C41D31` | совпадает |
| `Projects_compiled.pak33` / `.../CPT_Dynamic_Objects_01.sec` | 365 | `7378B613EFF673484C66685C920D98225F91FDD81D88C8B0F662F9029E1E0001` | совпадает |
| `Projects_compiled.pak33` / `.../CPT_Quest_NPC_01.lrentdat` | 15476 | `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557` | совпадает |
| `Projects_compiled.pak33` / `.../CPT_Quest_NPC_01.lrent` | 217 | `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8` | совпадает |
| `Projects_compiled.pak33` / `..._SHyb.lrgeodat` Montera | 197 | `BA62797333DECE9B440768311342BD83BAC665162E221E52EE3C9C69170F00E6` | совпадает |
| `Projects_compiled.pak33` / `..._SHyb.lrgeo` Montera | 264 | `B7FED56DB61219C1B8D210DEF18648FFE8EB4765FB20C652D1C3C5C034D9EE76` | совпадает |
| `Projects_compiled.pak33` / `..._SHyb.node` Montera | 22097 | `E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C` | совпадает |
| `Templates.pak` / `Editor/Editor/Editor_Editor_Lineal_01.tple` | 3316 | `6D27FB92353F4E91FB0037B1C44FC811E5C72EF7040EC753DD0BAF8B2FE4D7C7` | совпадает |
| `Templates.pak` / `NPC/_Monster/Goblin_Goblin.tple` | 15705 | `DFF9DC686154E3CBA093BE6159C27884B692AC63B25DE8B981AC737720EE6A84` | совпадает |
| `Templates.pak` / `Editor/Editor/Editor_MapMarker_Editor_MapMarker_01.tple` | 753 | `A0682AEE996DAFF168543D9326DD197F5253B2F096642679C5866CF1F02C54C3` | совпадает |
| `Workspace.pak` / `Data.wks` | 298 | `526B9E4FADEE93AB41DF7AFD730266818147F6B804C2346BA6823387ADA3FB70` | совпадает |
| `Workspace.pak` / `Data.wksdat` | 30 | `352BBC34F08FA821E0DCD415A9E6F1CBA677E4137E54069D13AA11400661976D` | совпадает |
| `Workspace.pak` / `Database.db` | 222 | `560988EC024F32389D60D4F36D7CC21BE0ED8EAEBA51F8E94EC1757D1822C993` | loose 230, другой hash |
| `Workspace.pak` / `Database.dbdat` | 5771 | `CC83E6D6737362AEC8D5CB8013978739F6D496D5B2CAB2408FEC057C5E05C253` | loose 5793, другой hash |
| `_compiledMesh.pak` / `G3_Nordmar_Landscape_01/lod/G3_Nordmar_Landscape_Cell_4.xcmsh` | 2772 | `DCE2814D59D7B0745CE730626CF99A86CDC96F7195B7A88512447B6FB651021E` | совпадает |
| `_compiledMesh.pak` / `G3_Objects_Myrtana_Misc_01/G3_Object_Crystal_01.xcmsh` | 49212 | `DCD70B18A9B9F540158E70385DD722C0D7FE247DB070A7BEB7BBAA08FBB579F0` | совпадает |
| `_compiledImage.pak` / `animation/G3_Animationen_Human_Babe_Cloth_Diffuse_S1.ximg` | 43800 | `A23726721204C3217F6C42ED2A627D00497EBB414218B5C4CBA0D7832AFABE08` | loose `.ximg` в корпусе не было |
| `Projects_compiled.p00_33` / `compiledinfos_G3_World_01.bin` | 4432595 | `B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310` | совпадает с `D:\Data\Data\Projects_compiled` |
| `Projects_compiled.p00_33` / `stringtable.bin` | 17498823 | `B8B8139CEE20594B9F5E624A81A707B5F84A937BEFF39D54E0A7B63727024F96` | loose 17513408, другой hash |
| `Projects_compiled.cp33` / `compiledinfos_G3_World_01.bin` | 4432595 | `87215F9948F39C728A8797B68FA6F4E5F322E5E3018D06B88776CC23AE80BAC8` | тот же size, другой hash, чем p00 и loose Data |
| `Infos.pak` / `G3_World_01/BPANKRATZ30_info_G3_World_01.info` | 455 | `35952A46085765F5DF53669F3E1E87E8B9FAFDE76426B78ABC3A439F56153060` | совпадает |
| `Infos.cpt` / `G3_World_01/FILLER433_info_G3_World_01.info` | 594 | `D1E3521E16F3CABAAD102CD00001A818605F6E19A6D285F4368B82716383CB28` | loose `GoldCost=5000`, cpt `7500` |
| `Infos.cpt` / `G3_World_01/SKALVERAM31111_info_G3_World_01.info` | 672 | `3C664DC70E0BB3AA82B7A692E6AAEF6F47567FDC117FD2D4E48FC688241249DF` | совпадает |
| `Quests.pak` / `G3_World_01/Abbas_Artefakt_quest_G3_World_01.quest` | 456 | `5C0F75717155AF4EEC059639096AC2CE6AB392FEC82A243845E1A0DC41C1451B` | loose 560, другой hash |
| `_compiledMaterial.pak` / `G3_Animation_Monster_Aligator_01.xshmat` | 2214 | `B4310A3C5903D4CFE94567173BD6AC340ADED03B4EC69B192B2545DA6C93E1FB` | совпадает |
| `_compiledMaterial.pak` / `G3_World_Lowpoly_Nordmar_01_Diffuse_01.xshmat` | 1369 | `E21B8E6E2363647C7972F673C0F157A76A2382EA1D7E8D7E6403BE5B5497BFC9` | loose 2514, другой hash |
| `Materials.pak` / `ShaderMaterial/Effects/ge_default.fx` | 31173 | `DEF41ADEC3DA6D3567E3E71F25A0229FC44E8AA792FAD9FB6490CC658698F610` | loose 26517, другой hash |
| `Materials.pak` / `Effects/ImageProcessing/IP_Blur.fx` | 4397 | `67E74201B44675145311D3AF0105EE0FAE873579297CCDD6D1F080CD0505A2B8` | loose editor `.fx` нет |
| `Speedtrees.pak` / `Myrtana/G3_Tree_L_DouglasFir_02.spt` | 5344 | `9FB93F420A7281E3B81ECA99F50A8D3659D1B05F60BB12C360A81EC6674804B3` | совпадает |
| `Speedtrees.pak` / `Myrtana/G3_Tree_XS_BulfordHolly_01.spt` | 5269 | `F7AA38959F138558FE0AF4F34AD49F0D07ACA0F7195D9EE26DB8092A1B7E1988` | совпадает |

Восемь tableless `.lrentdat` внутри `Projects_compiled.pak33` совпали с loose обрезанными копиями, включая `{B0AB0D87-9642-4E99-B5B4-D07BE69DD078}.lrentdat` SHA `EDFDA75F2A72B8C1FCEE8F86B0045F85D50D60C0CE6C9A19FC85235D280C2FBC`. Полных замен этих слоёв переименованный оригинал pak не дал.

## 5. PRJ внутри pak

Розничный `Projects.prj` из pak — второй измеренный вариант compiled `.prj`.

- Size 261, tableOff 84, класс `gCProject`, `ActiveWorld=G3_World_01`.
- `.prjdat` byte-identical loose контролю.
- Отличие от 269-байтного loose файла только в строке типа свойства `Worlds`: pak хранит `bTRefPtrArray<class bCPropertyObjectBase *>`, loose хранит `bTRefPtrArray<class bCPropertyObjectBase * __ptr64>`.
- `ProjectChain.Open` на временной паре pak `.prj` + pak `.prjdat` + pak `.wrldatasc` вернул `ActiveWorld=G3_World_01`, миры `G3_World_01,G3_StartUp`, 446 секторов.

Подробности контроля loose: [../prj/README.md](../prj/README.md).

## 6. Hash-census pak против loose

Сверка 2026-12-23: каждый pak entry распакован `ReadEntry`, SHA-256 сравнен с одноимённым loose файлом.

| Пара | Pak | Loose | Equal | Content diff | Path-only |
|---|---:|---:|---:|---:|---|
| `Projects_compiled.pak33` vs `D:\Data\Data\Projects_compiled` | 8100 | 8103 | 8099 | 1: `Projects.prj` | pak `KapDun_Präasentation` vs loose `KapDun_Prдasentation` |
| `Templates.pak` vs `D:\Data\Data\Templates` | 7273 | 7273 | 7264 | 5 `.tple` | pak `Küstenregion*` vs loose `Kьstenregion*` |
| `Workspace.pak` vs `D:\Data\Data\Workspace` | 5 | 5 | 3 | 2: `Database.db`, `Database.dbdat` | нет |
| `Infos.pak` vs `D:\Data\Data\Infos` | 4591 | 4591 | 4591 | 0 | нет |
| `Infos.cpt` vs `D:\Data\Data\Infos` | 62 | 4591 | 1: `SKALVERAM31111` | 61 | нет |
| `Quests.pak` vs `D:\Data\Data\Quests` | 570 | 570 | 0 | 570 | нет |
| `_compiledMesh.pak` `.xcmsh`/`.xlmsh` vs `D:\Data\Data\_compiledMesh` | 5500 | 5518 | 5500 | 0 | нет; 18 loose `G3_Master_Collisions_01` только в `.p00` |
| `_compiledMesh.p00` vs `D:\Data\Data\_compiledMesh` | 59 | 5518 | 30 | 29 | нет |
| `_compiledMaterial.pak` vs `D:\Data\Data\_compiledMaterial` | 1151 | 1151 | 1115 | 36: 35 `.xshmat` + ini | нет |
| `Materials.pak` vs `D:\Data\Data\_compiledMaterial` | 46 | 1151 | 0 | 0 | нет; другой набор файлов |
| `Speedtrees.pak` vs `D:\Data\Data\Speedtrees` | 98 | 98 | 98 | 0 | нет |

Loose `Projects_compiled` сверх pak держит `compiledinfos_G3_World_01.bin`, `stringtable.bin` и `G3_World_01/New_Landscape_Cell_00.xcmsh`. `compiledinfos` и `stringtable` лежат в `Projects_compiled.p00_33`.

KapDun: pak хранит и `KapDun_Pr_asentation`, и `KapDun_Präasentation` (U+00E4). Loose хранит `KapDun_Pr_asentation` и `KapDun_Prдasentation` (U+0434). Семь файлов в каждой паре byte-identical, SHA `.secdat` `B6E2A2C37EA4661E53FCE18F190E0762DC4E42BEC37AD6DC7B248F3CD6C60FA3`.

Küstenregion: pak хранит `K_stenregion*` и `Küstenregion*` (U+00FC). Loose хранит `K_stenregion*` и `Kьstenregion*` (U+044C). Четыре файла в каждой паре byte-identical.

Пять `.tple` с разным содержимым, оба варианта читает `TemplateFileReader.Parse`:

| Path | Pak size / SHA-256 | Loose size / SHA-256 | Измеренное отличие |
|---|---|---|---|
| `Items/Items/Items_Story/Plants_Story_It_Plant_DruidStone.tple` | 5777 `F9FF297BCB347958CC4302A74F5AAD0F8CCD43256DBD7877AFADC46A0FBCF44E` | 5777 `3DCEAB182718EE72BB671DF397608723EDD5754D0CE2F1CB936DD036EA709441` | offset 1852: U32 `6` vs `4` |
| `Items/Items/Items_Story/Plants_Story_It_Plant_Trelott.tple` | 5737 `BAAF0C79633B59165B88FFCCE8E88D9653ED26F96316A257EDDF26C717D385E1` | 5737 `A93762D4D54FD7547165DED35372A3A308500E8365CF466A94A5001C00493063` | offset 2553: U32 `17` vs `0` |
| `Items/Items/Items_Story/Written_Story_It_Book_Arrow.tple` | 5744 `EC09E3C7C3CDFCE19CC968A2D877C861FEBB612D9BC1262D894EF1C7AC32947F` | 5767 `76C16AEF8E906118D52DD54BA53E53913B0F24358A290A65D23D05AA4D36FBCB` | tableOff `0xBBD` vs `0xBCA`; loose string `FullBody` |
| `Items/Items/Items_World/Food_World_It_Meatbugragout.tple` | 5745 `16048E12EC63DCD190D7AE1862AF8BBB7653A39205F1F6075E09494AB3D5A885` | 5745 `95A64EC05D17FBBDBCFCCC888D71D3660B256E1517B37FC6EB3A949ED562328D` | offset 1814: U32 `10` vs `50` |
| `Objects/Interacts/Objects_Interacts_G3_Object_Interact_Animated_Chest_02.tple` | 6052 `12DEF3EBF48E640074C5F05B1B9C539E34C3EDE96441014C11E28AF6462809F1` | 6029 `2E98626532620F82DAC7E5B6C257F07FD3D1588799C59A77ADECBBCF5E9D51C7` | pak string `G3_Chest_Body_Chest_02.fxa`; loose string `KeyAmount` |

## 7. Database внутри Workspace.pak

`Database.db` pak 222 / loose 230. Оба GENOMFLE, tableOff 72, класс `gCDatabase`, свойства `WorkspacePtr` size 0, `TemplateLayers` size 0, `IsPersistable=true`. Отличие только в строке типа `TemplateLayers`: pak `bTRefPtrArray<class bCPropertyObjectBase *>`, loose `bTRefPtrArray<class bCPropertyObjectBase * __ptr64>`.

`Database.dbdat` pak 5771 / loose 5793. Оба GENOMFLE: U16 `1`, U32 count, затем U16-индексы, таблица до EOF. Pak count 324, tableOff 668. Loose count 325, tableOff 670. Единственное имя только в loose: `World_Spawn_Points`. В loose `Templates/Navigation/Navigation/` и в `Templates.pak` этот слой есть. Паспорт: [../db/README.md](../db/README.md).

`skilladmin.txt` внутри pak совпал с loose, 2534 байт, SHA `6DD4646438D94CB53102DB77D6C58F2C6D74A71C68A726F8152A0DAB632F101D`.

## 8. Что этот проход не закрывает

- Первый проход packed `.ximg`: [../ximg/README.md](../ximg/README.md). Первый проход `compiledinfos_*.bin`: [../compiledinfos/README.md](../compiledinfos/README.md). Первый проход `.xnav`: [../xnav/README.md](../xnav/README.md). Первый проход `stringtable.bin`: [../stringtable/README.md](../stringtable/README.md). Первый проход `stringtable.ini`: [../stringtable-ini/README.md](../stringtable-ini/README.md). Первый проход папки `Ini`: [../ini/README.md](../ini/README.md). Первый проход `skilladmin.txt`: [../skilladmin/README.md](../skilladmin/README.md). Первый проход runtime world txt: [../worldtxt/README.md](../worldtxt/README.md). Первый проход `.xlmp`: [../xlmp/README.md](../xlmp/README.md). Первый проход `.info`: [../info/README.md](../info/README.md). Первый проход `.quest`: [../quest/README.md](../quest/README.md). Первый проход `.xcmsh` / `.xlmsh`: [../xcmsh/README.md](../xcmsh/README.md). Первый проход `.xnvmsh`: [../xnvmsh/README.md](../xnvmsh/README.md). Первый проход `.xact` / `.xmot`: [../xact/README.md](../xact/README.md). Первый проход `.xshmat`: [../xshmat/README.md](../xshmat/README.md). Первый проход `.spt`: [../spt/README.md](../spt/README.md). Первый проход `.tga`: [../tga/README.md](../tga/README.md). Первый проход `.ogg`: [../ogg/README.md](../ogg/README.md). Первый проход `.xlip`: [../xlip/README.md](../xlip/README.md).
- Writer `Pack` и split-volume concatenation.
- Регрессионный test project.

## 9. История

- 2026-12-23: текущий `G3PakArchive` открыл тома, включая `Projects_compiled.pak33`; записаны listing counts и sample hashes.
- 2026-12-23: hash-census `Projects_compiled.pak33`, `Templates.pak` и `Workspace.pak` против loose; измерены отличия `Database.db` / `Database.dbdat` и пяти `.tple`.
- 2026-12-23: зафиксировано, что `Projects_compiled.pak33` / `.p00_33` / `.cp33` — переименованные оригиналы `Projects_compiled.pak` / `.p00` / `.cpt`. Listing и census относятся к байтам исходного архива; текущая игра эти тома не монтирует.
- 2026-12-23: hash-census 2424 `.lrgeo` внутри `Projects_compiled.pak33`: 2423 совпали с loose, KapDun отличается только encoding пути. См. [../lrgeo/README.md](../lrgeo/README.md).
- 2026-12-23: hash-census 297 `.sec` внутри `Projects_compiled.pak33`: 296 совпали с loose, KapDun отличается только encoding пути. См. [../sec/README.md](../sec/README.md).
- 2026-12-23: hash-census 100 `.lrent` внутри `Projects_compiled.pak33`: 99 совпали с loose, KapDun отличается только encoding пути. См. [../lrent/README.md](../lrent/README.md).
- 2026-12-23: `compiledinfos` внутри `p00_33` совпал с loose Data; `cp33` тот же size, другой hash, 61 запись отличается. `pak33` содержит stub StartUp. См. [../compiledinfos/README.md](../compiledinfos/README.md).
- 2026-12-23: pack check `_compiledImage.pak`: 1897 `.ximg`, все GENOMFLE, `G3IMG` на offset 38. См. [../ximg/README.md](../ximg/README.md).
- 2026-12-23: `Projects_compiled.pak33` содержит `G3_World_01/NavigationMap.xnav`, hash совпал с loose Data. См. [../xnav/README.md](../xnav/README.md).
- 2026-12-23: `Projects_compiled.p00_33` содержит `stringtable.bin` 17498823 байт, hash не совпал с loose Data. `Strings.pak` содержит `stringtable.ini`, не `.bin`. См. [../stringtable/README.md](../stringtable/README.md).
- 2026-12-24: `Strings.pak` открыт повторно: 4 entries, `stringtable.ini` 17323708 байт, hash не совпал с loose Data. `Projects_compiled.pak33` содержит `G3_World_01_StringTable.ini`, hash совпал с editor subset. См. [../stringtable-ini/README.md](../stringtable-ini/README.md).
- 2026-12-24: тома `D:\Gothic 3\Data` открыты повторно. Файлов папки `Ini` внутри pak нет. Найденные `.ini` — `stringtable.ini`, `SVMTable.ini`, `_ShaderCacheMaterialList.ini` и world `G3_World_01_StringTable.ini`. См. [../ini/README.md](../ini/README.md).
- 2026-12-24: `Workspace.pak::skilladmin.txt` распакован повторно: 2534 байт, stored, hash совпал с loose. См. [../skilladmin/README.md](../skilladmin/README.md).
- 2026-12-24: `_compiledMaterial.pak::_ShaderCacheMaterialList.ini` распакован повторно: 53180 байт, zlib, hash не совпал с loose 83776. Pak список 701 имя, loose 1150. См. [../shadercache/README.md](../shadercache/README.md).
- 2026-12-23: `Lightmaps.pak` открыт текущим `G3PakArchive`: 11233 `.xlmp`, hash совпал с loose `D:\Data\Data\Lightmaps`. См. [../xlmp/README.md](../xlmp/README.md).
- 2026-12-23: `Infos.pak` 4591 `.info`, hash совпал с loose. `Infos.cpt` 62 `.info`, совпал 1, отличаются 61. `Quests.pak` 570 `.quest`, все 570 отличаются от loose. См. [../info/README.md](../info/README.md) и [../quest/README.md](../quest/README.md).
- 2026-12-23: `_compiledMesh.pak` hash `.xcmsh`/`.xlmsh` совпал с loose на 5500 файлах. `_compiledMesh.p00` совпал на 30 из 59, 29 отличаются. См. [../xcmsh/README.md](../xcmsh/README.md).
- 2026-12-23: `_compiledPhysic.pak` открыт текущим `G3PakArchive`: 6735 `.xnvmsh`. Hash против loose `D:\Data\Data\_compiledPhysic` не совпал ни на одном файле. Landscape `.xnvmsh` внутри `_compiledMesh.pak` тоже отличаются от loose. См. [../xnvmsh/README.md](../xnvmsh/README.md).
- 2026-12-23: `_compiledAnimation.pak` открыт текущим `G3PakArchive`: 387 `.xact` + 5937 `.xmot`. Hash совпал с loose `D:\Data\Data\_compiledAnimation` на всех 6324 файлах. См. [../xact/README.md](../xact/README.md).
- 2026-12-23: `_compiledMaterial.pak` открыт текущим `G3PakArchive`: 1150 `.xshmat` + ini. Hash совпал с loose на 1115 файлах; 35 `.xshmat` 2024 года и ini отличаются. `Materials.pak` содержит 46 `.fx`/`.tga`/`.dds` и не содержит `.xshmat`. См. [../xshmat/README.md](../xshmat/README.md).
- 2026-12-23: `Speedtrees.pak` открыт текущим `G3PakArchive`: 98 `.spt`. Hash совпал с loose `D:\Data\Data\Speedtrees` на всех 98 файлах. См. [../spt/README.md](../spt/README.md).
- 2026-12-23: DDS hash-census: `_compiledImage.pak` 1 `.dds` совпал с loose; `Materials.pak` 1 `.dds` совпал с `D:\Data\Data\Materials`; `gui.pak` открыт текущим `G3PakArchive`: 77 `.dds`, hash совпал на 74, три loose GUI файла 2024 года отличаются. См. [../dds/README.md](../dds/README.md).
- 2026-12-23: `Materials.pak` открыт текущим `G3PakArchive`: 16 `.fx`, 29 `.tga`, 1 `.dds`. Восемь `ge_*` отличаются от loose editor copies; `.fxge` / `.fxc` в томе нет. См. [../fx/README.md](../fx/README.md).
- 2026-12-23: TGA hash-census: `Materials.pak` 29 `.tga` совпали с loose; `_compiledImage.pak` 4 `.tga` совпали с loose. См. [../tga/README.md](../tga/README.md).
- 2026-12-23: OGG hash-census: `Music.pak` 102 и `Music.p00` 2 совпали с loose; `Speech_English.pak` 24238 `.ogg` совпали с loose; `Speech_English.p00` 12 MATCH / 4 DIFF; `Sound.pak` 1611 `.ogg` без loose копий. См. [../ogg/README.md](../ogg/README.md).
- 2026-12-24: XLIP hash-census: `Speech_English.pak` 24238 `.xlip` совпали с loose; `Speech_English.p00` 12 `.xlip` совпали с loose и отсутствуют в pak. Остальные просмотренные тома содержат 0 `.xlip`. См. [../xlip/README.md](../xlip/README.md).
- 2026-12-24: FSB census: `Sound.pak` содержит 0 `.fsb`; stem `.ogg`/`.wav` совпал с loose `.fsb` 1880/1880. Остальные просмотренные тома содержат 0 `.fsb`. См. [../fsb/README.md](../fsb/README.md).
- 2026-12-24: Library hash-census: `Library.pak` 6 entries совпали с loose `D:\Data\Data\Library`. Остальные просмотренные тома содержат 0 Library names. См. [../library/README.md](../library/README.md).
- 2026-12-24: GUI hash-census: `gui.pak` `theme_g3.thm` совпал с loose; `g3.gui.res` отличается от loose 2024. Остальные просмотренные тома содержат 0 `.gui.res` / `.thm`. См. [../gui/README.md](../gui/README.md).
- 2026-12-24: `Projects_compiled.pak33` содержит три world txt `CriticalCollisionCircles` / `CriticalNavObjects` / `NavZoneClusters`, zlib, hash совпал с editor loose. Live game файлы другого размера. См. [../worldtxt/README.md](../worldtxt/README.md).
