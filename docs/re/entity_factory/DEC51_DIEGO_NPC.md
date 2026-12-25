# DEC-51 — Diego NPC creation evidence

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `e8380ca0a1567fc180c54ab8595d9cfd4685866d`
**Тикет:** DEC-51 one-click Diego NPC creation
**Правило:** production writer, Formats.Tests, WPF UI, save path и original game files не редактировались. Прототип жил только в `%TEMP%`.

Связанные документы: [README.md](README.md), [../lrentdat/DEC49_EXACT_HEAD.md](../lrentdat/DEC49_EXACT_HEAD.md), [../tple/TPLE_REFTEMPLATE_EVIDENCE.md](../tple/TPLE_REFTEMPLATE_EVIDENCE.md), [../proxy/README.md](../proxy/README.md).

Этот файл измеряет exact HEAD `e8380ca`. После `c047a93` в этот HEAD вошли только docs commits до `e8380ca`. Writer/tests совпадают с проверенным DEC-49 source.

## 1. Сборка и harness

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 ошибок, 90 предупреждений.
- Formats.Tests `--no-incremental` — exit 0, 0 ошибок, 44 предупреждения.
- Полный harness — exit 0, восемь passed suite lines, ноль skip.

Host SDK `11.0.101`. Runtime `Microsoft.NETCore.App 8.0.34`.

Harness не содержит DEC-51 Diego assertions. Целевые проверки выполнены отдельным TEMP harness `%TEMP%\gwe-dec51-assert`.

## 2. Канонический Diego TPLE

Путь: `D:\Data\Data\Templates\NPC\Welt_Charaktere\Vier_Freunde_Diego.tple`
Размер 16441. SHA-256 `3311EAFD020994A8785D42EC2A1E1812E5A595660C778D76D50A925B9FE29998`.
`fileVersion=1`, strings=405, headers=2, warnings=0.

- helper header: name `Diego`, GUID `6C6EB031B679034EA0E4D216785827EF00000000`, sets=0
- entity header: name `Diego`, GUID `AF238290D40B354793440B9BD0F5144800000000`, `RefTemplate` пуст, sets=16, props=299
- ordered Property Sets: `gCNavigation_PS,eCRigidBody_PS,eCCollisionShape_PS,gCCharacterMovement_PS,gCNPC_PS,gCInventory_PS,gCScriptRoutine_PS,gCInteraction_PS,gCDamage_PS,gCDamageReceiver_PS,gCFocus_PS,gCDialog_PS,eCIlluminated_PS,gCParty_PS,gCEffect_PS,eCVisualAnimation_PS`

Diego-specific TPLE values: `Voice=Diego`, `Level=20`, `LevelMax=50`, `TreasureSet1=TS_Weaponry_Diego`, `TreasureSet2=TS_Plunder_Reb_Elite`, `TeachSkills` size 350 = `01 0F 00 00 00` + 15 proxies, `CurrentTask` empty, `ResourceFilePath` на world instance `G3_Hero_Skeleton.FXA`.

Связанные TPLE, не входящие в 16-set NPC header:

- `D:\Data\Data\Templates\NPC\__Master_Humans\HumanBodyParts__Heros_Head_Diego.tple` size 5108 SHA `B85D9FDF3F2978B574C40F18E33D46DF31D3F4AF8E54BD6FCD953DDE5A19B4C1`, entity GUID `E2B57C4F8F3A0B40B4D4F3B76171341400000000`, sets `gCItem_PS,gCInteraction_PS,eCVisualAnimation_PS`
- `D:\Data\Data\Templates\NPC\__Master_Humans\HumanBodyParts_Body_Body_Out_Novice_02.tple` size 5076 SHA `7BF955780A148B542AF3EB989D7EC63AD9EBB97470FCC0594F8DE8DC5518E1EE`
- `D:\Data\Data\Templates\Treasure\NPC\Weaponry_Story_NPC_TS_Weaponry_Diego.tple` size 2142 SHA `A955360A8A3765BA308FDD8BE195F1904637A75716C5E01FBD48A9691D6DACA4`

Template index: ok=6244 fail=51 uniqueGuids=6191. Diego/Gorn/Milten/Lester/Paladin/Goblin/Stand/Guard не имеют `RefTemplate` и хранят свои Property Sets. На этом корпусе inheritance chain одношаговая: NPC header самодостаточен.

## 3. Сравнение с другими NPC

Одинаковый ordered 16-set список и отсутствие `RefTemplate`:

| TPLE | entity GUID | props | Voice | TreasureSet1 |
| --- | --- | --- | --- | --- |
| `Vier_Freunde_Diego.tple` | `AF238290D40B354793440B9BD0F51448` | 299 | Diego | TS_Weaponry_Diego |
| `Vier_Freunde_Gorn.tple` | `A385A41340A64C4FAE3A244C36ED1E62` | 299 | Gorn | TS_Weaponry_Gorn |
| `Vier_Freunde_Milten.tple` | `6707583E139F1B4C9EFA43047B082CB1` | 299 | Milten | TS_Weaponry_Milten |
| `Vier_Freunde_Lester.tple` | `C8B2E27009CABE4392759996BD7A1D63` | 300 | Lester | TS_Weaponry_Lester |
| `Rebells_Paladin_02.tple` | `8DC4D83E7F43C6488D13B2A08B1A2CC4` | 299 | Hum_Warrior_Bearish | TS_Plunder_Reb_Elite |
| `Goblin_Goblin.tple` | `F9386A4A84843E47AAB0E8F7228E72D9` | 299 | empty | TS_Plunder_Goblin |

`gCNPC_PS` alone is not the NPC proof. Minimum measured runtime NPC class set is the 16 ordered sets above. PC_Hero in `testLevel_DEC23` SysDyn has 19 classes, including `gCCharacterControl_PS`, `gCCharacterSensor_PS`, `gCPlayerMemory_PS`, and is not a compatible 16-set seed.

Diego/Gorn/Paladin/Goblin TPLE `WorkingPoint` default `6D62C61FE69D0F4DA4B7D1F8C9290A7B`. Milten/Lester TPLE `WorkingPoint` is zero. These template defaults resolve to zero world entities.

## 4. Known-good retail Diego instance

File: `D:\Data\Data\Projects_compiled\G3_World_01\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat`
Size 80217253. SHA-256 `189368B25D9A9BD8DB65241B1CCC19AEB07B6264A395CA830AD5C8CCA28F2319`. ents=26976.

- entity 363 name `Diego`
- instance GUID `1E51DF278C13ED4F9D578491BBD3C4CD`
- creator stamp `AF238290D40B354793440B9BD0F5144800000000`
- envelope `0x40/0x53`
- parent `RootEntity` GUID `C3CA5797B45ED14DB97962E0CDC9A0E0`
- span `1193108..1200088`, nameOff 1193174, guidOff 1193137, matrixOff 1193176, rawLen 6980
- world `-0.935334563,0,-0.353764713,0,0,1,0,0,0.353764713,0,-0.935334563,0,88540.3359,5157.56543,-10058.1797,1`
- same 16 classes as TPLE
- `WorkingPoint`/`RelaxingPoint`/`SleepingPoint` = `BCE7457EADF75F45B70381866846A486` tail `00000000`
- `WorkingPoints[1]` = `A1DE805AF5925D4083666B8B91CF96F6`
- `RelaxingPoints[1]`/`SleepingPoints[1]` = `233DF8EDA08BAF459114A71D2D6A1D5D`

Children:

- 364 `Head_Diego` GUID `2CF752C14C4B9F42BF1244E6422A3BDA`, stamp Head TPLE, Owner proxy to Diego GUID, `G3_Head_Hero_Diego_01.FXA` / `G3_Head_Hero_Diego_Animated_01.FXA`
- 365 `Body_Out_Novice_02` GUID `29963A1C0B73E2499B438DBB14CFAD41`
- links 362 RootEntity->Diego, 363->364 Head, 363->365 Body

Loose `.lrentdat` scan: files=115 openOk=97 openFail=18 diegoHits=5, all in SysDyn. Loose `.node` scan: files=2421 openOk=2408 openFail=13 diegoHits=1 (`Diego_Hunt_Comment_01` FreePoint), fpHits=4810.

## 5. FreePoint TPLE, instance, link

Stand TPLE: `D:\Data\Data\Templates\Navigation\Navigation\Nav_Freepoints_Stand.tple` size 1398 SHA `B73F9B97838039C8DBAE6A01203911C56B393A1E0CBCCF96CA15640C3E877CE5`, entity GUID `8B5872C18FD4F24BBA2EA6BA8BC3C4C900000000`, sets `gCAIHelper_FreePoint_PS,gCInteraction_PS`, no RefTemplate.

Master FreePoint SHA `8B2CD9B6DAC44CFC6013AEBE094F2E1CE1A369774DAF90C06D53F181A0B200A8`. Guard TPLE SHA `547E88446DB0AF1526A18BCF7EA8D9183406C00906B0FA7203EBF96D4DBBD897`.

Retail Diego WorkingPoint `BCE7457EADF75F45B70381866846A486` resolves uniquely to SysDyn entity 26920 `Stand`, stamp Stand TPLE, parent `Ardea_4Friends`, pos `88306.3281,5115.41602,-11121.124`. WorkingPoints[1] resolves to SysDyn 7530 `Stand` parent `Braga_Diego`. Relaxing/Sleeping extra ID resolves to bench `G3_Object_Interact_Bench_04`, not a FreePoint.

Link direction measured from bytes: NPC `gCNavigation_PS` `bCPropertyID` -> FreePoint entity GUID. FreePoint `gCAIHelper_FreePoint_PS` stores only Rest and does not store the NPC GUID. SysDyn Stand has a creator stamp. NODE FreePoints have a zero stamp. Nearest FreePoint to Diego is not his WorkingPoint: Ardea Dynamic Objects Stand `CAF1D4C547A841488ED795553960A125` at dist 238.9.

NPC WorkingPoint census on loose `Projects_compiled`: npc=10279, wpResolved=2481, wpUnresolved=7757, wpZero=41, wpTemplateDefault=4992. Four friends and Paladin_02 resolve. `Ardea_Orkboss` and testLevel `PC_Hero` keep unresolved template defaults. FreePoint is therefore not proven mandatory for entity load/spawn. Retail Diego nevertheless has a resolved WorkingPoint.

## 6. Safe test world

`D:\Data\testLevel` was not opened for write and was not saved. Disposable source is `D:\Data\testLevel_DEC23`.

- `testLevel01.lrentdat` size 8636 SHA `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`, ents=0, CountOff 148
- `testLevel01.lrent` size 217 SHA `13EC45027ADB2CA6CC3076A24CA128D502FC7B513DB22492D2F36EC3F5E378A8`
- `testLevel01.secdat` size 63 SHA `1BEB09D0FE4234A73804DC7A02B7F3BF58DFB3312DB3B27FE8E01D0AE9A4845C`, version 27, lists existing stem `testLevel01` in both Dynamic and Geometry lists
- SysDyn `.lrentdat` size 420918 SHA `EA1F214C83AA8876A72AF9E47AB16A1895D6DBF2F1DE09FAE2C7E6BEB35F149E`, 6 ents, `PC_Hero` at `-1425.09314,0,0`
- no FreePoint in testLevel

Spawn used by the prototype: Diego `-1400,0,50`, Stand `-1400,0,40`, in front of `PC_Hero`. Existing Dynamic layer registration is reused. New `.lrent`/`.secdat` metadata was not invented.

## 7. Prototype

TEMP harness: `%TEMP%\gwe-dec51-assert`. Destination copy: `%TEMP%\gwe-dec51-assert\testlevel_copy\testLevel01.lrentdat`.

Measured DEC-49 path:

1. `TryAppendDynamicEntityFromTemplate` Diego TPLE + external Paladin seed entity 1 into empty copied `testLevel01.lrentdat`
2. reopen: 16 classes, Voice/TreasureSet/Level/TeachSkills/CurrentTask/FXA match TPLE, transform `-1400,0,50`, fresh GUID, stamp Diego TPLE
3. append Stand TPLE + external SysDyn seed 26920 into the now non-empty destination
4. append Head_Diego and Body_Out_Novice_02 from SysDyn seeds 364/365

Writer gaps measured on the same copy:

- after DEC-49 append, WorkingPoint remains TPLE default `6D62C61F...`
- writer does not remap PropertyID references
- generated records are roots, `links=0`, no RootEntity parent
- Head/Body `gCInteraction_PS.Owner` remains empty `010000`; retail Head Owner points to Diego GUID
- Head/Body TPLE append succeeded, but parent/owner remap is not in the writer

TEMP documented extension, not a production writer change: replace the three template-default 16-byte GUIDs inside the appended Diego span with the new Stand GUID, keeping measured tails. After that remap, Working/Relaxing/Sleeping points and the first array entries resolve to the new FreePoint. `WorkingPoints[1]` remains unresolved TPLE ID `3EEC87AF...`. Second `Bytes()`/reopen kept the link.

One measured run:

- Diego GUID `D4A98B070CC6D9498F433DCE48F6B8A4`
- Stand GUID `720249200B94C84C832FAF24F216B24E`
- Head GUID `30D3E120EC0F9C4781D79C925E9C2DA9`
- Body GUID `0BDD76B9945B684389C1B9F7332E0365`
- copy size 21202 SHA `B857B0D3660AD3309E6C29627F0815DD8F20762183300480C5CA15B7B26B9FF6`
- `FAILS=0`
- original Diego GUID and original WorkingPoint GUID absent
- source hashes unchanged, including DEC-23 layer/lrent/secdat, Paladin, SysDyn, Diego/Stand/Head/Body TPLE

## 8. One-click integration contract

ChatGPT owns UI. Grok does not add a button.

A later one-button action can:

1. Use the currently open disposable TEST project.
2. Resolve the existing sector Dynamic layer. For `testLevel_DEC23` this is already registered `testLevel01`.
3. Call `TryAppendDynamicEntityFromTemplate` with Diego TPLE and a measured 16-set seed such as Paladin entity 1.
4. If a FreePoint is created, append Stand TPLE with a measured 2-set seed such as SysDyn Stand 26920.
5. Remap Diego Working/Relaxing/Sleeping PropertyIDs to the new FreePoint GUID. This remap is not in the current writer.
6. Place the NPC at the requested world transform. Prototype default: in front of `PC_Hero`.
7. Persist only the destination `.lrentdat` of the disposable copy.
8. Undo is not implemented. A later UI must snapshot the destination bytes before append.

Not ready for a claim of valid in-game Diego:

- production writer still leaves template WorkingPoint IDs
- parent links and Head/Body Owner proxies are not written
- WPF / Save world still do not call the DEC-49 writer
- Gothic 3 load of the generated layer was not run

## 9. Что не выполнялось

Процесс Gothic 3 не запускался. Live `D:\Gothic 3\Data\Projects_compiled` не заменялся. Runtime spawn нового Diego не наблюдался. Interactive WPF UI не запускался. Original Genome не запускался. DEC-50 UI не начинался. Production source не менялся.
