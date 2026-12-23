# PAK — retail listing

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** листинг розничных томов текущим `G3PakArchive`. Известная схема G3V0 заново не разбиралась. Статус A не ставится: test project нет.  
**Reader эталона:** `G3PakArchive.Read` / `ReadEntry` / `Find`.  
**Правило:** содержимое pak в git не копировалось. Парсер не менялся.

Связанные документы: корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope

Этот проход закрывает открытый пункт DEC-01: открыть розничные тома после выравнивания streamed header и записать SHA-256 внутренних образцов уже описанных форматов.

Проверены тома `D:\Gothic 3\Data\`:

- `Projects_compiled.pak33`, `Projects_compiled.p00_33`, `Projects_compiled.cp33`
- `Templates.pak`
- `Workspace.pak`
- `_compiledMesh.pak`, `_compiledMesh.p00`
- `_compiledImage.pak`

## 2. Header

На всех восьми томах первые 8 байт — `00 00 00 00` + `G3V0`. Поле `volumeSize` на offset 40 равно размеру файла минус 4. Хвост файла — 4 нулевых байта.

`G3PakArchive.Read(path)` открыл каждый том. Для томов не больше 250000000 байт `Read(byte[])` дал то же число записей. Для `_compiledMesh.pak` и `_compiledImage.pak` `Read(byte[])` в этом проходе не гонялся.

На всех перечисленных томах `header encryption=0`, записей с `Encryption != 0` нет, записей с выходом за размер файла нет. Сжатие только `0` stored и `2` zlib.

## 3. Listing

| Том | Size | Entries | Состав |
|---|---:|---:|---|
| `Projects_compiled.pak33` | 180390899 | 8100 | мир: 115 `.lrentdat`, 2421 `.node`, 297 `.secdat`, 2432 `.lrgeodat`, 2424 `.lrgeo`, 2 `.wrl`, 1 `.prj` |
| `Projects_compiled.p00_33` | 6477811 | 2 | `compiledinfos_G3_World_01.bin`, `stringtable.bin` |
| `Projects_compiled.cp33` | 333715 | 1 | `compiledinfos_G3_World_01.bin` |
| `Templates.pak` | 21930333 | 7273 | 6295 `.tple` |
| `Workspace.pak` | 6820 | 5 | `Data.wks`, `Data.wksdat`, `Database.db`, `Database.dbdat`, `skilladmin.txt` |
| `_compiledMesh.p00` | 4762562 | 59 | 58 `.xcmsh`, 1 `.xlmsh` |
| `_compiledMesh.pak` | 469926307 | 6282 | 5392 `.xcmsh`, 108 `.xlmsh`, 782 `.xnvmsh` |
| `_compiledImage.pak` | 611808737 | 1902 | 1897 `.ximg`, 1 `.dds`, 4 `.tga` |

`Projects_compiled.pak33` не содержит `.wks`. Счётчики `.lrentdat` / `.node` / `.secdat` / `.lrgeodat` / `.lrgeo` совпали с loose census `D:\Data\Data\Projects_compiled`. Счётчик `.tple` в `Templates.pak` совпал с loose census 6295.

`_compiledMesh.p00` не содержит `G3_Varant_Landscape_Cell_4.xcmsh` и `New_Landscape_Cell_00.xcmsh`. `_compiledImage.pak` не содержит loose `DotTex.dds`.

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
| `Projects_compiled.pak33` / `.../CPT_Quest_NPC_01.lrentdat` | 15476 | `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557` | совпадает |
| `Projects_compiled.pak33` / `..._SHyb.lrgeodat` Montera | 197 | `BA62797333DECE9B440768311342BD83BAC665162E221E52EE3C9C69170F00E6` | совпадает |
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

Восемь tableless `.lrentdat` внутри `Projects_compiled.pak33` совпали с loose обрезанными копиями, включая `{B0AB0D87-9642-4E99-B5B4-D07BE69DD078}.lrentdat` SHA `EDFDA75F2A72B8C1FCEE8F86B0045F85D50D60C0CE6C9A19FC85235D280C2FBC`. Полных розничных замен этих слоёв pak не дал.

## 5. PRJ внутри pak

Розничный `Projects.prj` из pak — второй измеренный вариант compiled `.prj`.

- Size 261, tableOff 84, класс `gCProject`, `ActiveWorld=G3_World_01`.
- `.prjdat` byte-identical loose контролю.
- Отличие от 269-байтного loose файла только в строке типа свойства `Worlds`: pak хранит `bTRefPtrArray<class bCPropertyObjectBase *>`, loose хранит `bTRefPtrArray<class bCPropertyObjectBase * __ptr64>`.
- `ProjectChain.Open` на временной паре pak `.prj` + pak `.prjdat` + pak `.wrldatasc` вернул `ActiveWorld=G3_World_01`, миры `G3_World_01,G3_StartUp`, 446 секторов.

Подробности контроля loose: [../prj/README.md](../prj/README.md).

## 6. Что этот проход не закрывает

- Полный inventory всех внутренних путей каждого pak.
- Раскладка `compiledinfos_*.bin`, `Database.db` / `Database.dbdat`, `.ximg`.
- Writer `Pack` и split-volume concatenation.
- Регрессионный test project.

## 7. История

- 2026-12-23: текущий `G3PakArchive` открыл розничные тома, включая `Projects_compiled.pak33`; записаны listing counts и sample hashes.
