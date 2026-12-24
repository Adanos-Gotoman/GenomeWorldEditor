# TPLE — 51 отказ текущего reader



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Reader под проверкой:** `TemplateFileReader.Parse`  

**Правило:** reader не менялся. Наследование `RefTemplate` разобрано отдельно в [TPLE_REFTEMPLATE_EVIDENCE.md](TPLE_REFTEMPLATE_EVIDENCE.md).



## 1. Census



Loose `D:\Data\Data\Templates`: 6295 `.tple`. Success 6244, Failure 51.



| Класс | Count | Diagnostic |

|---|---:|---|

| начало `02 00 00 00` | 50 | `Not a Genome TPLE file. First bytes: 02000000...` |

| wrapped table desync | 1 | `TPLE ended at 0x389; requested 24438 bytes` |



`TemplateFileReader` принимает либо `GENOMFLE`+`GENOMETP`, либо unwrapped `GENOMETP`. Файлы `02 00 00 00` не содержат ни `GENOMETP`, ни `DEADBEEF`.



## 2. 50 файлов `02 00 00 00`



Инвариант на всех 50: на offset 42 лежит корректное length-prefixed ASCII имя. `TPLE02_BADNAME=0`.



| Offset | Size | Поле | Контроль ForceField | Status |

|---|---:|---|---|---|

| 0 | 4 | I32 | 2 | B для значения; смысл C |

| 4 | 2 | U16 version | `0x2A` | B |

| 6 | 16 | GUID | `9FA54EC5F850F24CAB9CB4255CF86243` | B |

| 22 | 20 | version-dependent bytes | | R |

| 42 | 2+N | length-prefixed name | `ForceFieldTest` | B |



Версии: `0x2A` 25, `0x28` 19, `0x38` 5, `0x26` 1. 25 файлов лежат в `Templates/_deleted/`.



| Relative path | Size | SHA-256 | Version | Name |

|---|---:|---|---|---|

| `Templates/Editor/EditorTest/EditorTest_ForceFieldTest.tple` | 3105 | `4BBC70454573AB0153D6AB3969977B9FE65C40512B7F5400AE593F9963E23CC4` | `0x2A` | `ForceFieldTest` |

| `Templates/Essentials/World_MCP/world_mcp_Default_World_MCP.tple` | 2554 | `8C8E9E98B27DAEF75C1899B23902BBD71702CA3EC28D5A084F87FC4489CBDA2C` | `0x38` | `Default_World_MCP` |

| `Templates/NPC/__Master_Humans/Myrtana_Nomad.tple` | 13315 | `83171AC7F47D0604DF451293F53B76AD272BC587E2E96DB0D9334E9EC3381CFA` | `0x28` | `Nomad` |

| `Templates/Objects/Nature/Trees_G3_Speedtree_Broadleaf_03_Var_02.tple` | 3453 | `3DBAAB1CDB089EDD9F8966506068A336465CEF3E66AE52458FA6BF34D3DC726F` | `0x26` | `G3_Speedtree_Broadleaf_03_Var_02` |



Байты между GUID и именем зависят от version. Их смысл остаётся R. Полный walk всех 50 файлов `02`, включая пять `0x38`, закрыт в §6 и §7.



Рабочий wrapped контроль Lineal имеет другую раскладку: `GENOMFLE`, `GENOMETP`, version words `0x3E`/`1`, helper header 0.



## 3. Waterfall table desync



`Templates/SFX/SFX_Foley_Animation/SFX_Environment/sfx_env_water_waterfall_03.tple`  

Size 1249, SHA-256 `3D8042D21DD77BF56DF9455F1362C9229A9B4D3D961254E3208C4D85A0B152BB`.



tableOff 853, `DEADBEEF`, flag 1, count 23. Первая заявленная длина 39 на offset 862. Имя `sfx_env_water_waterfall_03.tple` занимает 31 байт, сразу затем `14 00` и вторая строка `sfx_env_water_waterfall_03`. Длина 39 съедает length следующей записи, walker читает 24438.



Почему первая длина равна 39, остаётся U. Остальные wrapped файлы таблицу разбирают.



## 4. Общий reader



Текущий `TemplateFileReader` для 50 файлов `02` использовать нельзя: нет `GENOMETP`. Нужен отдельный вход с length-prefixed именем на offset 42 и сохранением RAW. Для waterfall нужен либо ремонт таблицы, либо отказ с сохранением RAW; подмена длины 39 на 31 без доказательства исходного writer запрещена.



Новый parser не создавался. Измерительный walk не является reader решения.



## 5. Tests



Synthetic отказ `02 00 00 00`. Локальный отказ ForceField, waterfall, Nomad, Broadleaf и World_MCP. Контрольный инвариант name-at-42. World_MCP: `DEADC0DE` на 2534 и classCount 1 на 550. Прогон 2026-12-24 прошёл.

## 6. Walk Property Sets 2026-12-24

Парсер не менялся. На всех 50 файлах U16 длины имени стоит на offset 42. Файл начинается с I32 2, затем два header, затем один link и `-1 -1`.

Общий header после version: 16 байт GUID, 20 version-dependent байт, length-prefixed name, 64+64 matrices, 72 bounds.

| Version | Trailer после bounds | Class block | Walk |
|---|---|---|---|
| `0x2A` | F32, U16 0, F32, I32 classCount | G3Class + `DEADC0DE` | 25/25 leftover 0 |
| `0x28` | F32, U16 0, F32, I32 classCount | U16 1, `01 01 00 01`, lp name, object body, без `DEADC0DE` | 19/19 leftover 0 |
| `0x26` | F32, U16 flag, I32 classCount; второго F32 нет | тот же legacy class, что `0x28` | 1/1 leftover 0 |
| `0x38` | F32, U16, F32, I32 unknown, I32 classCount | G3Class + `DEADC0DE` на objectEnd | 5/5 leftover 0 |

Контроль ForceField `0x2A`: helper classCount 0, конец 272; второй header classCount 2, классы `eCCollisionShape_PS` и `eCForceField_PS`, 40 свойств, leftover 0, size 3105.

Контроль Nomad `0x28`: headers `Nomad` / `NrdWarrior_01`, 14 классов, 280 свойств, leftover 0.

Контроль Broadleaf Var_02 `0x26`: helper flag 0 classCount 0; второй header flag 1 classCount 2, 5 свойств, leftover 0.

На всех 45 успешных walk оба header прочитаны, links = 1, leftover 0.

`0x38` закрыт в §7. Прежняя запись, где первый I32 после двух float назывался classCount, снята: classCount — второй I32.

## 7. Walk TPLE `0x38` 2026-12-24

Парсер не менялся. Все 5 файлов начинаются с I32 2 и version `0x38`. После name: 128 matrices, 72 bounds, затем trailer F32, U16, F32, I32 unknown, I32 classCount. G3Class: U16 outer version, I32 outerSize, lp name, marker `01 00 01 01 00 01`, lp name again, 5 filler, U16 object version, I32 objectSize. `DEADC0DE` стоит на objectEnd, не на конце outerSize.

| Relative path | Size | SHA-256 | Headers | Links | Leftover |
|---|---:|---|---:|---|---:|
| `Templates/Essentials/World_MCP/world_mcp_Default_World_MCP.tple` | 2554 | `8C8E9E98B27DAEF75C1899B23902BBD71702CA3EC28D5A084F87FC4489CBDA2C` | 2 | `0-1` | 0 |
| `Templates/_deleted/_deleted/_deleted_deleted_{1F427C07-5266-47E2-8151-F1BF460F4703}.tple` | 605 | `B7A72905F307A45F6EAEEDE23CFA8DE87028534B601110B65983D0000E576372` | 2 | `0-1` | 0 |
| `Templates/_deleted/_deleted/_deleted_deleted_{48C6473E-C729-4450-A587-EA8DCE529E34}.tple` | 7357 | `F2E7A22DEB7D58195BE0DD518D5A1F89BF703D11415FD8EC5DC5483C9226F4BE` | 2 | `0-1` | 0 |
| `Templates/_deleted/_deleted/_deleted_deleted_{671A7C8F-8651-4B57-BE55-B77C47F4F628}.tple` | 587 | `246E2DFB44589D8CF3F49D999C4E5E0B9FD1295741E6C4BFE65FA8E9B164F04A` | 2 | `0-1` | 0 |
| `Templates/_deleted/_deleted/_deleted_deleted_{D3FC9918-1459-439B-BA2F-4A833C2FEA4B}.tple` | 7365 | `CB731C6A47263BDCB1DEBA5842572A5B9D4471C5EC5535B9620B285DE6C54F27` | 2 | `0-1` | 0 |

Контроль World_MCP: helper GUID `DAB2993A86AD7F4D8C24C24CA181C4E6`, unknown 0, classCount 0, U16 0. Entity GUID `F2A651B338AC2C4B8046E20EA1CBD336` на offset 281, unknown 2, classCount 1 на offset 550. Класс начинается на 554: `eCPhysicsScene_PS` version `0x34`, 9 свойств, object tail 1526, единственный `DEADC0DE` на 2534. Links `0-1`, затем `-1 -1`, leftover 0.

Deleted classed trees: classCount 3, классы `eCSpeedTree_PS` / `eCCollisionShape_PS` / `eCIlluminated_PS`, 14 свойств, leftover 0. `DEADC0DE` на UmbrellaThorn 852/6766/7337 и CaliforniaBuckeye 860/6774/7345.

Два deleted entity header имеют classCount 0: `G3_Tree_S_DouglasFir_03` GUID `B2D27D4B53EAFB4EA5470AD4E83EF4C5` и `Tarok` GUID `9E971FD6CB5C0E49AAFEBB378CB5C646`. Эти GUID в других `.tple` не найдены. Пустой classCount не объявляется `RefTemplate`.

Unknown I32 остаётся R: World_MCP helper 0 / entity 2; deleted helpers 4/1/3; deleted entities 7/5/3.

Имена DouglasFir, UmbrellaThorn и Tarok встречаются в других wrapped `.tple`. Это совпадение имён, не доказательство общей GUID-идентичности.

На всех 5 файлах отдельное поле `RefTemplate` на header `0x38` не найдено. 20 байт после GUID остаются version-dependent RAW.
