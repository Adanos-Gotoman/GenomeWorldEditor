# PatchEntity — политика override world snapshot

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Правило:** runtime-политика считается доказанной только по дизассемблированию retail DLL. Совпадение байт world/template само по себе не равно загруженному состоянию. Неоднозначный GUID не разрешается выбором первого файла. Playtest не заявляется. Парсеры не менялись.

Связанные документы: [WORLD_LOAD_PATCH.md](WORLD_LOAD_PATCH.md), [README.md](README.md), [../propertysets/README.md](../propertysets/README.md), [../tple/TPLE_REFTEMPLATE_EVIDENCE.md](../tple/TPLE_REFTEMPLATE_EVIDENCE.md), [../lrentdat/README.md](../lrentdat/README.md).

## 1. Retail binaries

| Файл | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |

Image base PE32: `0x10000000`. PDB в `D:\Gothic 3` нет. Game vtable резолвится по Game image base, затем через `jmp [IAT]`. Сверять Game RVA с Engine нельзя: оба PE имеют один image base.

## 2. `+0x130` — timestamp, не creator stamp

`GetDataChangedTimeStamp@eCEntity` RVA `0x223360` возвращает `[ecx+0x130]`. Байты `8B 81 30 01 00 00 C3`.

`GetCreator@eCDynamicEntity` RVA `0x228A80` возвращает `[ecx+0x1B4]`. Creator PropertyID лежит в `+0x1B8`.

`ReadV83@eCEntity` RVA `0x225F40` читает DWORD и пишет его в `+0x130` на `0x2263C9` (`89 8E 30 01 00 00`). `ReadHeader@eCTemplateEntity` при version `>= 0x38` читает DWORD и пишет его в `+0x130` на `0x22D7CF` (`89 86 30 01 00 00`). `Invalidate@eCEntity` пишет `0xFFFFFFFF` в `+0x130` на `0x224733`.

`WorldFile.ReadEntityCommon` уже пропускает этот DWORD как `r.U32()`. `TemplateFileReader.ReadHeader` пропускает его при `version >= 56`.

Контроли timestamp:

| Сущность | World offset | World DWORD | Template | Template offset | Template DWORD |
|---|---:|---|---|---:|---|
| `CPT_Goblin_01` | 764 | `0x0000005C` | `Easteregg_CPT_Goblin_01.tple` | 1346 | `0x0000005C` |
| `CPT_Goblin_01` | 764 | `0x0000005C` | `Easteregg_Goblin.tple` | 1352 | `0x00000026` |
| `CPT_Goblin_02` | 764 | `0x0000007C` | `Easteregg_CPT_Goblin_02.tple` | 1346 | `0x0000007C` |

Stamp Goblin остаётся Ambiguous. Первый файл совпадает по timestamp, второй нет. Skip для Goblin без разрешения Ambiguous не назначается.

## 3. Когда `PatchEntity` вообще вызывается

`OnPatchWithTemplate` RVA `0x2242C0`:

- если у template `+0x1C0` mask 2: flag `0x400000`, `SetCreator(0)`, `Kill`, return true;
- иначе если второй аргумент `0`, байт `ms_bForceEntityPatching` RVA `0x602D9D` равен `0`, DWORD `+0x130` entity и template равны и не `-1`: только `SetCreator`, return true;
- иначе если `ms_bEntityPatchingEnabled` равен `1`: `PatchEntity`.

Сравнение timestamp: `0x224307` `8B 86 30 01 00 00 3B 81 30 01 00 00`. Проверка `-1`: `0x224315` `83 F8 FF 74 13`. Force flag: `0x2242FF` `38 15 9D 2D 60 10`.

Image bytes: `ms_bEntityPatchingEnabled=01`, `ms_bForceEntityPatching=00`. Runtime может изменить флаги после загрузки DLL; этот проход измеряет только байты образа.

World `.lrentdat` load: `PatchWithTemplate(PropertyID, true)` вызывает `OnPatchWithTemplate(template, 0, flag)`. Второй аргумент `0`, поэтому equal-timestamp skip доступен.

`OnCreateFromTemplate` RVA `0x224450` вызывает `OnPatchWithTemplate(template, 1, 0)`: `push 0` / `push 1`. Второй аргумент `1` закрывает skip. Instantiate всегда идёт в `PatchEntity`.

## 4. Census timestamp на unique stamp

Корпус: 97 успешных `.lrentdat`, 35437 сущностей, 34974 stamp, 34916 unique path, 58 Ambiguous, missing 0.

Первый проход сравнивал unique path и требовал ровно один non-helper header в файле. 40 сущностей SysDyn указывали на `Templates/Objects/StorySets/NPCCamps_Anchor_Roam_Herd.tple` 4964 байт: 14 headers, 13 non-helper. Это unique path, не unique header. Stamp этих 40 сущностей совпал с header `Anchor_Roam` GUID `B88C82491378434C9594642560AEF63C`. World и header DWORD оба `0x0000000C`.

После сверки header GUID:

| Измерение | Count |
|---|---:|
| unique stamp, timestamp прочитан | 34916 |
| world DWORD == template DWORD, оба не `-1` | 31161 |
| DWORD различаются | 3755 |
| world/template `-1` | 0 |
| unique NPC `gCNPC_PS` | 10276 |
| unique NPC с равным timestamp | 7638 |

Равный DWORD не `-1` означает, что world-load `OnPatchWithTemplate` может пропустить `PatchEntity` и только вызвать `SetCreator`. Тогда дискретное отличие world/template остаётся загруженным состоянием. Это runtime-условие, не playtest.

## 5. Политика `PatchEntity` по Property Set

`PatchEntity@eCTemplateEntity` RVA `0x22BF30`, `ret 0xC`. Сигнатура: entity, bool, bool.

World load: `PatchEntity(entity, 0, true)`. Instantiate: `PatchEntity(entity, 1, 0)`.

Для каждого template set:

- vtable `+0x74` `IsReferencedByTemplate`;
- если результат `1` или второй аргумент `== 1`: удалить существующий entity set; если `+0x7C` `IsCopyable()==1`, клонировать template set (`+0xB4`) и добавить;
- иначе если entity set есть: оставить world snapshot и вызвать `+0x148` `OnCustomPatch(template set)`.

Доказанные байты тела: `0x22C0F5` вызов `+0x74`; `0x22C100` `cmp` второго аргумента с `1`; `0x22C10E` вызов `+0x148`; `0x22C12D` вызов `+0x7C`; `0x22C13A` вызов `+0xB4`.

Default Engine `IsReferencedByTemplate` / `IsCopyable` RVA `0x20F6A0`: `B0 01 C3`. Engine false stub RVA `0x214E50`: `32 C0 C3`. Game false stub RVA `0x101D00`: `32 C0 C3`. Game true stub RVA `0x8F130`: `B0 01 C3`. Default `OnCustomPatch` RVA `0x276700`: `C2 04 00`.

`eCVisualAnimation_PS`, `eCVisualMeshStatic_PS` и default sets используют `+0x74 = 0x20F6A0`. `eCIlluminated_PS` vtable `0x44BEB4` слот `+0x74` указывает на false stub `0x214E50`.

После обхода sets `PatchEntity` удаляет entity sets, которых нет у template, вызывает `CopyEntityPrivateData`, ставит flag `0x400000`, `SetCreator(template)`. Если третий аргумент `0`, обходит sets и вызывает `OnChildrenAvailable`. World load третий аргумент `true` (`0x22C225` `80 7D 10 00 75`), этот обход пропускается.

`CopyEntityPrivateData@eCEntity` RVA `0x223370` копирует matrices/boxes только если второй аргумент `== 1` (`0x22348A` `80 7C 24 10 01`). World load передаёт `0`, поэтому transform из файла не заменяется template. Flags/alpha и соседние private поля копируются. Name/GUID в видимом коде не копируются.

## 6. Какие sets держат world snapshot

Game `IsReferencedByTemplate == false`: `gCAIZone_PS`, `gCAnchor_PS`, `gCInteraction_PS`, `gCInventory_PS`, `gCItem_PS`, `gCNPC_PS`, `gCNavHelper_PS`, `gCNavPath_PS`, `gCNavZone_PS`, `gCNavigation_PS`, `gCNegZone_PS`, `gCParty_PS`, `gCPlayerMemory_PS`, `gCPrefPath_PS`, `gCScriptRoutine_PS`, `gCStatistics_PS`, `gCWaterZone_PS`.

Engine `IsReferencedByTemplate == false`: `eCEffectBase_PS`, `eCIlluminated_PS`, `eCStaticPointLight_PS`, `eCStaticSpotLight_PS`, `eCWeatherZone_PS`. `eCEditorEntityPropertySet` `IsCopyable == false`.

`gCInfo_PS`, `gCQuest_PS`, `gCInfoScript_PS`, `gCInfoScriptLine_PS` по exported `??_7` не совпали с измеренной раскладкой property-set vtable; их `IsReferencedByTemplate` не назначался.

Если `PatchEntity` выполняется при world-load arg2=`0`:

- referenced/copyable sets, включая visual mesh и `eCVisualAnimation_PS`, заменяются clone template;
- перечисленные false sets оставляют world snapshot;
- default `OnCustomPatch` — no-op, поэтому world `Routine` / `TreasureSet*` / `CurrentTask` у Navigation/Inventory/ScriptRoutine сохраняются;
- `gCNPC_PS.OnCustomPatch` RVA `0x143EB0` копирует `Voice`, `RoleDescription`, `Description`, `Level`, `LevelMax`, `PoliticalAlignment`, `Gender`, `Species`, `Class`, `TeachAttribs`, `TeachSkills`, обнуляет `LastHitTimestamp` / `LastCastTimestamp`, копирует `Immortal`; `ret` `0x14414C`. Поля `Type`, `AttitudeToPlayer2`, `Enclave` в этом списке нет;
- `gCInteraction_PS.OnCustomPatch` копирует `FocusPriority`, `UseType`, `UseFunc`, `FocusNameType`, `FocusNameBone`, `FocusViewOffset`, `FocusWorldOffset`, `EnterROIScript`, `ExitROIScript`; `ScriptUseFunc` не копируется; `ret` `0x1B14A2`;
- `gCItem_PS.OnCustomPatch` копирует `Amount` … `ActivateSkill1/2`; `ret` `0xB9965`;
- `eCIlluminated_PS` остаётся world snapshot; default `OnCustomPatch` поля `EnableDynamicLighting` / `EnableAmbient` не копирует.

Instantiate arg2=`1` принудительно заменяет copyable sets даже при `IsReferencedByTemplate == false`.

## 7. Контрольные отличия диска после string table

Сырые отличия U16 индекса не считаются семантикой, пока строка не резолвлена через таблицу своего файла. `Rest` tails в compare не входят: extraOnEntity=31 без Rest, 46 с Rest.

`CPT_Quest_NPC_02.lrentdat` 28580 байт, SHA-256 `647F0AB8AA0F765B821272EE73C56720399ED654BFC25F0CE079F41C933E49FF`. Entity 1 `CPT_Goblin_02` stamp `558FC5E5C12C2144A01B3CD9C961A1D0` unique на `Easteregg_CPT_Goblin_02.tple` 15679, SHA-256 `856996A6F9436F028FEC7ABF87A2496593C1CAE4839E1434C225706C99597D1C`. compared=299 equal=276 rawDiff=23. После резолва строк и вложенного `ClothEffector`: indexOnly=23 semantic=0. Timestamp равны, world-load skip может оставить snapshot.

`G3_Myrtana_01_Ardea_NPC_01.lrentdat` 277498, SHA-256 `DD0B5005AE87028F7A7264485537960C1DE3E18F4F352987FAC2DB3027E923BD`. Entity 1 `Ardea_Orkboss` stamp `E84514D11B9222428D52195AEC57247C` unique на `Ardea_City_Ardea_Orkboss.tple` 16029, SHA-256 `D4A935EC3F523F5681044B734F009A6ADC4AB4D063C6BCD518A649665A0DC71F`. rawDiff=29. После резолва: semantic `LastUseableNavigationPosition/ZoneID`, `gCNPC_PS.Type/AttitudeToPlayer2`, `eCIlluminated_PS.EnableDynamicLighting/EnableAmbient`. Timestamp равны `0x00000545`.

`G3_Myrtana_01_Vangard_NPC_01.lrentdat` 741029, SHA-256 `D4ED28FCAF026262C84E59E84EC36638D598679339B7B75C20C87B72F9298A6B`. Entity 1 `Paladin_02` stamp `8DC4D83E7F43C6488D13B2A08B1A2CC4` unique на `Rebells_Paladin_02.tple` 15989, SHA-256 `B230B0D9C838316C61D78011D7E7F93155A1E973F662F7F41527C94453F6E1F0`. rawDiff=35. После резолва semantic остаются Working/Relaxing/Sleeping points, LastUseable*, `Type`, `Enclave`, `CurrentTask/LastTask=ZS_Guard`, `CurrentState=ZS_SwitchTask`, Illuminated bools. Timestamp равны `0x00000241`.

Goblin vs первый tple после резолва: rawDiff=23, semantic=0. Goblin vs второй tple: semantic `LastUseableNavigationPosition`, `TreasureSet1/2`, `MaterialSwitch`. Stamp остаётся Ambiguous.

## 8. Вложенный `ClothEffector`

На контролях CPT Goblin / CPT_Goblin_02 / Ardea_Orkboss / Paladin_02 payload 214 байт:

- U16 version `0x53`, I32 objectSize `208`, U16 classVersion `0x1E`, I32 count `13`;
- 13 свойств: 9 float, 2 пустых `eCEntityProxy` `01 00 00`, 2 нулевых `bCVector`;
- хвост 6 байт `3E 00 27 00 01 00`.

Имена после string table: `SpringDistCompressSaturate`, `SpringDistRelaxed`, `SpringDistStretchSaturate`, `SpringMaxCompressForce`, `SpringMaxStretchForce`, `DamperVelCompressSaturate`, `DamperVelStretchSaturate`, `DamperMaxCompressForce`, `DamperMaxStretchForce`, `Entity1`, `Entity2`, `Pos1`, `Pos2`. На пяти сравнениях имена/типы/payload совпали, сырые байты нет из-за разных индексов. Это контроль, не census всех 16604 вхождений. Статус раскладки на контроле B; полный корпус не закрыт.

## 9. Что остаётся неизвестным

- Меняет ли игра `ms_bEntityPatchingEnabled` / `ms_bForceEntityPatching` после старта процесса.
- Playtest загруженного NPC после skip или `PatchEntity`.
- `IsReferencedByTemplate` у `gCInfo_PS` / `gCQuest_PS` / `gCInfoScript*_PS`.
- Полный корпус вложенного `ClothEffector` вне пяти контролей.
- 3755 unique entities с разным timestamp: какие именно поля дискретны, этот проход на всём корпусе не сравнивал.

## 10. Tests

Harness проверяет retail bytes timestamp/skip/`PatchEntity` slots, image flags, Game false stub, unique `CPT_Goblin_02` timestamp/hash, Ambiguous Goblin timestamps, resolved empty strings и nested `ClothEffector` names.

Прогон 2026-12-24: новые override-проверки корпуса и retail DLL прошли. Полный `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug` остановился на уже существующем `UnwrappedNodeFile.Read` dummy water: `truncated property-set name; need 17253, have 2114 at 0x3AA`. `UnwrappedNodeFile.cs` и этот reader-тест в этом проходе не менялись. Продолжение харнесса после обхода двух corpus-вызовов `UnwrappedNodeFile.Read` завершилось: `Local corpus format-gap tests passed.`, `Runtime Game.dll control tests passed.`, `Runtime SharedBase.dll control tests passed.`, `Runtime Engine.dll control tests passed.`
