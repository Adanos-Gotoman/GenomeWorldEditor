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



Байты между GUID и именем зависят от version. Их смысл остаётся R. Полный walk Property Sets этих 50 файлов не закрыт.



Рабочий wrapped контроль Lineal имеет другую раскладку: `GENOMFLE`, `GENOMETP`, version words `0x3E`/`1`, helper header 0.



## 3. Waterfall table desync



`Templates/SFX/SFX_Foley_Animation/SFX_Environment/sfx_env_water_waterfall_03.tple`  

Size 1249, SHA-256 `3D8042D21DD77BF56DF9455F1362C9229A9B4D3D961254E3208C4D85A0B152BB`.



tableOff 853, `DEADBEEF`, flag 1, count 23. Первая заявленная длина 39 на offset 862. Имя `sfx_env_water_waterfall_03.tple` занимает 31 байт, сразу затем `14 00` и вторая строка `sfx_env_water_waterfall_03`. Длина 39 съедает length следующей записи, walker читает 24438.



Почему первая длина равна 39, остаётся U. Остальные wrapped файлы таблицу разбирают.



## 4. Общий reader



Текущий `TemplateFileReader` для 50 файлов `02` использовать нельзя: нет `GENOMETP`. Нужен отдельный вход с length-prefixed именем на offset 42 и сохранением RAW. Для waterfall нужен либо ремонт таблицы, либо отказ с сохранением RAW; подмена длины 39 на 31 без доказательства исходного writer запрещена.



Новый parser не создавался.



## 5. Tests



Synthetic отказ `02 00 00 00`. Локальный отказ ForceField и waterfall. Прогон 2026-12-24 прошёл.

