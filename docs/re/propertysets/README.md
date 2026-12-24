# Property Sets — размеры, типы и контрольные значения



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Reader:** `WorldFile.Open` + `BodyOf` на успешных `.node` / `.lrentdat`  

**Правило:** неизвестные значения не угадывались. Enum записаны как наблюдаемые целые. Symbolic names из PDB сами по себе значения полей не назначают. Парсер не менялся.



Связанные документы: [../proxy/README.md](../proxy/README.md), [../node/README.md](../node/README.md), [../lrentdat/README.md](../lrentdat/README.md), [../tple/README.md](../tple/README.md).



## 1. Корпус



Прогон 2026-12-24: 2505 успешных файлов, 231126 сущностей, 10354945 полей, 262 ключа type/size/kind, 63 класса.



`bytes|0|Unknown` = 680485 — это хвосты `Rest`, которые `BodyOf` добавляет после списка свойств. Это не отдельный игровой тип.



## 2. Доказанные размеры



| Type | Size | Count | Decoder сейчас | Status |

|---|---:|---:|---|---|

| `bool` | 1 | 3537347 | Boolean | B |

| `float` | 4 | 1479854 | Float32 | B |

| `bCString` | 2 | 484690 | U16 table index | B |

| `int` | 4 | 353715 | I32 | B |

| `bCVector` | 12 | 285692 | 3×float | B |

| `bCMeshResourceString` | 2 | 266839 | U16 table index | B |

| `long` | 4 | 260884 | SignedInteger, size 4 или 8 | B |

| `eCEntityProxy` | 3 / 23 | 222605 / 10367 | proxy evidence | B |

| enum `bTPropertyContainer<enum …>` | 6 | см. census | `01 00` + I32 | B для раскладки |

| `bCPropertyID` | 20 | 49106 | 16-byte GUID + 4 нуля | B |

| `bCFloatColor` | 16 | 8767 | 4×float | B для размера |

| `short` | 2 | 101592 | I16 | B |

| `eCTemplateEntityProxy` | 3 / 23 | 191906 / 3275 | proxy evidence | B |

| `bTValArray<class bCPropertyID>` | 25 на контроле | 22440 | `01` + count + элементы по 20 | B на контроле Goblin |

| `bTObjArray<class bCString>` | 5 пустой / 7 с одной строкой | | `01` + count + U16 | B на контроле |

| `bCRange1` | 8 | 17574 | 2×float | B для размера |

| `bCRange3` | 24 | 17127 | 6×float | B для размера |

| `bTPropertyObject<…eCSpringAndDamperEffector…>` | 214 | 16604 | nested 13 props on 5 controls | B на контроле; корпус R |

| `bTValArray<class bCVector>` | зависит от count | | `01` + I32 count + 12×N | B на NavZone Point |



На всём корпусе `long` всегда size 4, other=0. `bCPropertyID` всегда size 20, хвост всегда `00 00 00 00`. Proxy other=0.



После commit `4d23d8a` `WorldFile.BodyOf` декодирует retail `long` size 4 как signed 32-bit и сохраняет size 8. Контрольный `gCNPC_PS.Level` даёт SignedInteger 0 / text `0`. Formats.Tests это проверяет.



## 3. Enum: раскладка и наблюдаемые значения



Все измеренные enum payload имеют size 6: `01 00` + I32. Symbolic names в этом проходе не назначались.



Примеры наблюдаемых целых, без перевода в имена:



| Type | Наблюдаемые значения |

|---|---|

| `eECollisionShapeType` | 1, 3, 4, 5, 6 |

| `eEStaticLighingType` | 0, 1 |

| `eECollisionGroup` | 1, 2, 4, 12, 17 |

| `gESpecies` | 0..24, 26, 28..30, 32..34, 36, 38, 39, 41, 44, 48..52 |

| `gEPoliticalAlignment` | 0..8 |

| `gEUseType` | 101 различных значений, включая 0 |

| `gETradeCategory` | -1, 0, 1, 2 |

| `gEZoneType` | 0, 1 |



Полный список type → values снят тем же прогоном. Значение 6 у `gESpecies` на контроле Goblin/Ardea не переводилось в имя вида.



## 4. Контрольные образцы



### 4.1 CPT Goblin — `CPT_Quest_NPC_01.lrentdat`



SHA-256 `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557`.  

Entity 1 `CPT_Goblin_01` GUID `7C3593F96AE78F4C9C0585EEEC1B1A22`, span 455..6984, GUID offset 484, 16 классов.



| Поле | Offset | Size | Raw / value |

|---|---:|---:|---|

| `gCNavigation_PS.WorkingPoint` | 382 | 20 | `6D62C61FE69D0F4DA4B7D1F8C9290A7B00000000` |

| `gCNavigation_PS.WorkingPoints` | 484 | 25 | `01 01 00 00 00` + тот же ID |

| `gCNavigation_PS.CurrentDestinationPointProxy` | 606 | 3 | `01 00 00` |

| `eCCollisionShape_PS.Group` | 1101 | 6 | enum 4 |

| `Shape1.ShapeType` | 1197 | 6 | enum 4 |

| `Shape2.ShapeType` | 1507 | 6 | enum 3 |

| `gCNPC_PS.Level` | 2379 | 4 | `00 00 00 00` |

| `gCNPC_PS.LevelMax` | 2393 | 4 | `0F 00 00 00` |

| `gCNPC_PS.Species` | 2423 | 6 | enum 6 |

| `gCInteraction_PS.Owner` | 3668 | 3 | `01 00 00` |



Тот же 16-set набор есть у шаблона `Goblin_Goblin.tple` header 1.



### 4.2 Crystal SHyb entity 1



Файл SHA-256 `E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C`.  

GUID `F2A9CBB498EC794EAA3B7623B5408C71`, span 407..1745, matrix 539.



| Поле | Offset | Size | Value |

|---|---:|---:|---|

| `ResourceFilePath` / `ResourceFileName` | 424 / 436 | 2 | `G3_Object_Crystal_01.xcmsh` |

| `StaticLightingType` | 448 | 6 | 1 |

| `LightmapAmbientOcclusion` | 464 | 6 | 1 |

| `LightmapType` | 480 | 6 | 0 |

| `UnitsPerLightmapTexel` | 496 | 4 | 25 |

| `MaterialSwitch` | 510 | 4 | 0 |

| `Shape.ShapeType` | 658 | 6 | 6 |

| `eCStaticPointLight_PS.Range` | 948 | 4 | 1500 |

| `Offset` | 973 | 12 | 0, 150, 0 |



Transform сущности лежит в world/local matrix span, не в Property Set. Отдельного класса Transform в этих контролях нет.



### 4.3 CStat entity 2



GUID `FEDB25EEEA63C44B97B1827896FB79F8`. Resource `G3_Varant_Ruins_Wall_07.xcmsh`. `StaticLightingType` 0. `Shape.ShapeType` 1. `SkinWidth` `9.99999975E-05` raw `17 B7 D1 38` на offset 810.



### 4.4 Ardea NavZone entity 1



Файл SHA-256 `8D00455F6D888F0F566850301FBF704BB2EA404AB881CACE07E52928FB0420C4`.  

GUID `C8E162553E1D4B4895F47BA68950E64E`.



| Поле | Offset | Size | Value |

|---|---:|---:|---|

| `gCNavZone_PS.Point` | 424 | 773 | `01` + count 64 + vectors |

| `Radius` | 1207 | 4 | 3654.63086 |

| `ZoneIsCCW` | 1243 | 1 | true |

| `gCAIZone_PS.Owner` | 1380 | 23 | `01 00 01` + `A5DDBEFFDA328B4199C43E34687133DD` + `00 00 00 00` |



### 4.5 Resource references



На контролях resource path/name хранятся как U16 индекс в таблицу строк файла, size 2. Строка совпадает с leaf `.xcmsh` / `.FXA`. Это доказанная ссылка на ресурс по имени. Разрешение пути через filesystem этим документом не закрыто.

### 4.6 World entity snapshot и template

Успешный `.lrentdat` уже хранит Property Sets сущности. Контроль `CPT_Goblin_01` против `Easteregg_CPT_Goblin_01.tple`: 16 классов, compared=299, equal=276, diff=23, extraOnEntity=46 с Rest / 31 без Rest. Stamp Goblin Ambiguous на двух `.tple`. После string table эти 23 сырых отличия на первом tple совпали по значению, включая вложенный `ClothEffector`. Unique контроль `CPT_Goblin_02` дал тот же rawDiff=23 и semantic=0 после резолва. Runtime override: equal `+0x130` может пропустить `PatchEntity`; иначе referenced sets берут clone template, non-referenced держат world snapshot. См. [../worldgraph/PATCH_ENTITY_OVERRIDE.md](../worldgraph/PATCH_ENTITY_OVERRIDE.md).



## 5. Что остаётся неизвестным



- Symbolic names enum.

- Семантика `Rest` tails.

- Полный корпус вложенного `eCSpringAndDamperEffector` вне пяти контролей override.

- Полная раскладка редких массивов кроме измеренных контролей.

- 4 байта после GUID в `bCPropertyID` кроме наблюдаемых нулей.

- Runtime interpretation значений enum.



## 6. Tests



Локальный harness проверяет crystal `ResourceFileName`, NPC `Level` size 4 как SignedInteger 0, `WorkingPoint` size 20 с нулевым хвостом, CPT Goblin creator stamp и unique `CPT_Goblin_02` timestamp/ClothEffector. Прогон 2026-12-24: эти проверки прошли; полный harness остановился на `UnwrappedNodeFile.Read` dummy water.



## 7. PropertyID candidate lookup (editor-side)

`PropertyIdCandidateIndex` compares the first 16 bytes of a measured 20-byte `bCPropertyID` against the project entity GUID catalog. Result states are `UniqueCandidate`, `Missing`, `Ambiguous`, and `Invalid`. A unique GUID match is deliberately named a *candidate*, not a resolved entity reference: corpus evidence shows some PropertyID values match entity GUIDs while others do not, and runtime semantics are unproven. The final four bytes remain outside the index. Synthetic tests cover unique, missing, ambiguous and invalid inputs; execution pending.
