# Иерархия и составные Entity



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Reader:** `WorldFile.Open` + `BodyOf` + links  

**Правило:** parent GUID, которого нет в индексе, остаётся Missing. Первый дубликат не выбирается. Runtime parent/child доказан дизассемблированием retail `Engine.dll`.



Связанные документы: [../node/README.md](../node/README.md), [../lrentdat/README.md](../lrentdat/README.md), [../propertysets/README.md](../propertysets/README.md).



## 1. Parent/Child внутри файла



На 2408 успешных `.node`: `badLinkIndex=0`, `self=0`, `multiParent=0`. Link parent всегда указывает на сущность того же файла.



На 97 успешных `.lrentdat`: первая сущность всегда без parent, nested=35340, noParent=97.



`BodyOf.ParentGuid` берётся из link index, не из отдельного GUID-поля сущности.



Файловая модель: parent/child = пары индексов после массива сущностей. Runtime применяет эти пары при загрузке wrapped context.

Retail `D:\Gothic 3\Engine.dll` SHA-256 `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C`, image base `0x10000000`, PE32. Контрольные RVA:

| Функция | RVA | Доказанный эффект |
|---|---|---|
| `GetParent@eCEntity` | `0x218A0` | байты `8B 41 0C C3`; возвращает указатель `eCEntity+0x0C` |
| `AttachChild@eCNode` | `0x20DDF0` | пишет `child+0x0C = parent` и добавляет child в массив `parent+0x10` |
| `Read@eCEntity` | `0x2257F0` | читает U16 version; `>= 0x53` → `ReadV83`, иначе `ReadV63` |
| `ReadV63@eCEntity` | `0x225840` | fatal, если version `< 31` или `> 0x53` |
| `ReadV83@eCEntity` | `0x225F40` | `Read@eCNode`, флаги, матрицы, имя, Property Sets до `DEADC0DE` |
| `ReadDependency@eCContextBase` | `0x21A150` | цикл читает 8 байт: I32 parent index, I32 child index; стоп на `-1/-1` |
| `Read@eCEntityDynamicContext` | `0x21E120` | читает сущности через vtable `+0x10`, затем `ReadDependency` |
| `ReadHeaders@eCEntityTemplateContext` | `0x21F020` | цикл header читает сущность через vtable `+0x15C`, затем `ReadDependency` |
| `Read@eCEntityTemplateContext` | `0x21F4D0` | version `< 0x25` → `ReadOldV2`; иначе после сущностей вызывает `ReadDependency` |

`ReadDependency` при индексе вне count пишет warning `Illegal parentnode` / `Illegal childnode` и пару пропускает. Иначе берёт `array[parent]` и `array[child]` и вызывает parent vtable `+0x7C`. На vtable `eCEntity` start `0x4756A4` слот `+0x7C` = `AttachChild`, слот `+0x64` = `GetParent`. Тот же RVA `0x218A0` из-за ICF также экспортирован как `GetAnimationRenderHook`; идентичность `GetParent` дают байты и вызов child vtable `+0x64` из `AttachChild`.

`Read@eCNode` регистрирует сущность в `eCSceneAdmin` и сам children не цепляет. Parent появляется после массива сущностей, когда context читает link pairs.

Прямых E8-вызовов `AttachChild` в `Engine.dll` нет: callers идут через vtable. `ReadDependency` вызывают `ReadNodesOld` / `ReadNodesV56` / `ReadNodesV83`, `Read@eCEntityDynamicContext`, `ReadHeaders`, `ReadOldV2` и два места `Read@eCEntityTemplateContext`.

Unwrapped NODE `0x1E` совпадает с retail `ReadNodesOld` / `ReadV63` и проходится до EOF. Unwrapped NODE `0x38`/`0x48` и `GENOMEDL` `0x38` LRENTDAT не совпадают с кадром `ReadFile`. StartUp SysDyn совпадает с accessor fallback. См. [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

Retail `D:\Gothic 3\Game.dll` SHA-256 `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` экспортирует `CreateChildEntity@gCWorld`, `CreateChildEntityFromTemplate@gCWorld`, `GetEntityContext@gCDynamicLayer`.

Editor `D:\Data\Data\Engine.dll` SHA-256 `22E200B5404E8C9B1446A5684D00B18162BF2DB87C8F382134BDEEFFC8A69667` экспортирует те же имена с 64-bit mangling.

`SetParent@eCEntity` в dumpbin exports retail и editor `Engine.dll` не найден. Найденные `SetParent` относятся к `eCWnd` / `eCMenu` / `gCInfo_PS`. `Genome.pdb` SHA-256 `6552A55DA90DC0B276CCB3924962327BCB606AC579FF3EC886F686FD6E8F457F` содержит короткие имена `ReadV83`, `ReadV63`, `AttachChild`, `CreateHelperParent`, но не точную строку `eCEntity::GetParent`.



## 2. SHyb и CStat: Root / helper



Census: CStat 2177/2177 retail tree; SHyb 210/0; Spat 17/0; успешные SpG 4/3.



Контроль SHyb Montera: entity 0 `Root` GUID `5456D1A38F1D814DA20B41A91FB4857C`, classes 0. Entity 1 `G3_Object_Crystal_01` GUID `F2A9CBB498EC794EAA3B7623B5408C71` parent = Root. Links `0→1`, `0→2`, `0→3`. Helper entity 1 нет.



Контроль CStat: entity 0 `Root` GUID `FB642342799FF1478F81462B57EF6AA9`. Entity 1 пустое имя GUID `0A93637F42AC8543A62F0ECE3853AC0A`, classes 0, parent Root. Entity 2 `G3_Varant_Ruins_Wall_07` GUID `FEDB25EEEA63C44B97B1827896FB79F8` parent = helper. Links `0→1`, `1→2`.



Это файловое различие деревьев. Почему SHyb не пишет helper, остаётся C.

`IsHelperParent@eCTemplateEntity` RVA `0x22C860` возвращает бит 0 поля `+0x1C0`. `ReadHeader@eCTemplateEntity` пишет этот бит из 8-го header Bool. `IsHelperParent@eCEntity` всегда возвращает false. Файловый helper CStat — entity без классов; runtime helper flag доказан для template entity.



## 3. NPC и составные части



Контроль `G3_Myrtana_01_Ardea_NPC_01.lrentdat` SHA-256 `DD0B5005AE87028F7A7264485537960C1DE3E18F4F352987FAC2DB3027E923BD`.



| Entity | Name | GUID | Parent |

|---|---|---|---|

| 1 | `Ardea_Orkboss` | `089BB7D182CBC042913DA7931F3D74AF` | RootEntity |

| 2 | `Orc_Boss_Head_S00` | `935879F43A9A894690D670877950C142` | Ardea_Orkboss |

| 3 | `Orc_Body_Boss_S00` | `7C0D3DE7C2303B4C96CEA3F0E6D20A65` | Ardea_Orkboss |

| 4 | `Orc_GameStartRaider_Warrior_01` | `C3A279A1BE344543BECC4EA823C684CC` | RootEntity |

| 5 | `Orc_Head_S12` | `AC8D4A85C84D884D97A0F94CB7156FD1` | warrior |



Head/body несут `gCItem_PS`, `gCInteraction_PS`, `eCVisualAnimation_PS`. NPC несёт 16 классов.



`gCInteraction_PS.Owner` на head/body равен GUID parent NPC:  

head/body Orkboss → `010001089BB7D182CBC042913DA7931F3D74AF00000000`  

head warrior → `010001C3A279A1BE344543BECC4EA823C684CC00000000`



На самом NPC `Owner` пустой `01 00 00`.



Корпус `.lrentdat`: Interaction Owner 32060, empty 26421, equals parent 5639, other local 0, missing 0. На этом корпусе непустой Interaction.Owner всегда совпадает с link parent той же сущности.



## 4. NavZone Owner



Поле `gCAIZone_PS.Owner` на успешных `.node`: 2408 полей, empty 1691, same-file 0, SysDyn entity 710, missing 7.



Контроль Ardea: Owner `A5DDBEFFDA328B4199C43E34687133DD` находится в SysDyn entity #541 name `Ardea`. Тот же GUID записан в `gCNPC_PS.Enclave` у `Ardea_Orkboss` и warrior.



7 missing owners — один GUID `1AD286F8C4E019499A7AA68CA2781A6F` на семи сущностях `Nav_Zone` файла `G3_Varant_01_Lago_NavZones_01_SHyb.node` SHA-256 `87DF7C1F1CDC38299B5D6AF42EA1697D67AEFF0B8952ECB74B48185A6ABC9F46`. Этого GUID нет среди entity GUID успешного корпуса. В SysDyn он встречается один раз как payload `Arena_Lago` `gCAIZone_PS.Owner` `01 00 01` + GUID + нули. Цель этой ссылки в текущем корпусе отсутствует.



NavZone Owner никогда не указывает на сущность того же `.node`.



## 5. NODE и LRENTDAT



На успешном корпусе пересечение entity GUID `.node` и `.lrentdat` равно 0. Это разные пространства экземпляров.



Связь слоя с сектором идёт через каталог `.secdat` / папку сектора, не через общий entity GUID. См. [../worldgraph/README.md](../worldgraph/README.md).



Дубликаты GUID на успешном корпусе: 3 node + 7 lrent. Почти все — две encoding-копии `KapDun_Präsentation`. Ещё два пустых имени внутри одного `G3_World_01_x-125000y0z-145000_CStat.node`. Такие GUID остаются Ambiguous.



## 6. Parent GUID отсутствует в текущем файле



Link parent внутри успешных `.node`/`.lrentdat` всегда есть в том же файле.



Отсутствующие цели встречаются у proxy-ссылок:



- NavZone Owner → сущность другого файла, обычно SysDyn;

- 7 Lago Owner → GUID, которого нет среди entity GUID корпуса;

- пустой proxy остаётся null, не Missing.



Parent GUID из другого файла через links на этом корпусе не наблюдался.



## 7. Что доказано и что неизвестно



Доказано: link tree, различие SHyb/CStat, NPC head/body parent, Interaction.Owner = parent, NavZone Owner вне своего файла, нулевое пересечение GUID NODE/LRENTDAT. Runtime: `GetParent` возвращает указатель `+0x0C`; wrapped load читает сущности, затем `ReadDependency` вызывает `AttachChild` для каждой пары parent/child. Dynamic world entity после `Read` может вызвать `PatchWithTemplate` по creator stamp; это не заменяет link parent. См. [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md).



Неизвестно: загружает ли игра unwrapped `.node` / `.lrentdat` тем же `ReadDependency`; смысл helper кроме файловой роли и template bit 0; куда должен указывать Lago Owner `1AD286F8...`.



## 8. Tests



Harness проверяет SHyb parent=Root, CStat parent=helper, контрольные link pairs и retail `Engine.dll` bytes `GetParent` / `ReadDependency`. Прогон 2026-12-24 прошёл.

