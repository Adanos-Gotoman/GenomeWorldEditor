# LRENTDAT — 3 файла без ведущего GENOMFLE



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Reader под проверкой:** `WorldFile.Open`  

**Правило:** парсер не менялся. 8 tableless файлов остаются в [LRENTDAT_TABLELESS_GAP.md](LRENTDAT_TABLELESS_GAP.md).



Связанные документы: [README.md](README.md), [../node/NODE_UNWRAPPED_GAP.md](../node/NODE_UNWRAPPED_GAP.md).



## 1. Место среди 18 отказов



Прогон 2026-12-24: 115 `.lrentdat`, 97 Success, 18 Failure.



| Класс | Count | Diagnostic |

|---|---:|---|

| 10 байт `GENOMEDL` + `38 00` | 7 | `file too small` |

| `GENOMFLE` + `tableOff=0` | 8 | truncated, см. tableless gap |

| без ведущего `GENOMFLE` | 3 | `old/unsupported format (need GENOMFLE)` |



7 stubs byte-identical, SHA-256 `0021C548C98F8402975A77F92251FDE5394F8859B36E729FC2BBBF61FE9949B4`. Это пустые заголовки слоя, не список сущностей.



## 2. StartUp SysDyn — unwrapped property-object



`Projects_compiled/G3_StartUp/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}/SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.lrentdat`  

Size 6229, SHA-256 `B27581FF140DB0849AB7B7A64D8C9156302F9EAD0F6CE56073B44CECF21704A8`.



Начало: `01 00 01 01 00 01` + length-prefixed `eCEntityDynamicContext`. Нет `GENOMFLE`, нет `GENOMEDL`, нет `DEADBEEF`. Имена `RootEntity` offset 267, `World_MCP` offset 576. `PC_Hero` в этом файле нет. `DEADC0DE` 9.



Live `D:\Gothic 3\Data\Projects_compiled\...` byte-identical, тот же SHA-256.



Соседний `.lrent` 247 байт, SHA-256 `427D0D8498ED02CDC17F84789FE5B2F7A45208A73FA3F54DBA82D8293A84D608`, unwrapped `gCDynamicLayer`.



Это тот же класс dynamic context, но без GENOMFLE wrapper и без indexed table. Текущий `WorldFile` такой вход не принимает.



## 3. Faring VFX и MoraSul Lights — `GENOMEDL` version `0x38`



Оба файла начинаются с `GENOMEDL`, version `0x38`, затем `01 00 01` и I32 stringCount на offset 13. После списка length-prefixed строк лежит I32 payloadSize. Тождество `tableEnd + 4 + payloadSize = fileSize` выполняется на обоих полных образцах.



### 3.1 Faring VFX



Size 551, SHA-256 `D85D0DB0FDB3A809D11AB578A70086C6142C0E60A6DB450769C997ABD3D9FEA8`.



| Offset | Поле | Значение | Status |

|---|---|---|---|

| 0 | `GENOMEDL` | | B |

| 8 | version | `0x38` | B |

| 10 | `01 00 01` | | R |

| 13 | I32 stringCount | 6 | B |

| 17 | 6 length-prefixed строк | `eCEntityDynamicContext`, `ContextBox`, `bCBox`, `ID`, `bCGuid`, `RootEntity` | B |

| 84 | I32 payloadSize | 463 | B |

| 234 | I32 entityCount | 1 | B |

| 248 | GUID | `38C352BE7E5E194FB031CC9BC46623D9` | B |



`84+4+463=551`. После словаря property rows используют U16 индексы. `DEADC0DE` 0. Live game copy отсутствует. Соседний `.lrent` 226 байт, SHA-256 `D7A97AA0903D5A32B114DD518FBB0466DF8BEBE98A2F492023C3C74B5A575D69`.



### 3.2 MoraSul Temple Lights



Size 42976, SHA-256 `2520CDF30EF95A17FEAD9A8DF97D9D6ECE8C5B1B9896691FE3C1A1BD49039319`.



stringCount 16 на offset 13. Строки включают `RootEntity`, `Boden Dark Blue`, `eCStaticPointLight_PS`, `Color`, `bCFloatColor`, `Range`, `float`, `CastShadows`, `bool`, `Offset`, `bCVector`. Таблица кончается на offset 196. payloadSize 42776, `196+4+42776=42976`. entityCount 92 на offset 344. GUID первой сущности `B9CB26AF4B26D14588FF94313C3CD35B` на offset 358. `DEADC0DE` 91. Хвост links содержит `0x59`/`0x5A`/`0x5B`, затем `-1 -1`. Live game copy отсутствует. Соседний `.lrent` 200 байт, SHA-256 `1B0C8253F25B18CFA057695012B0607AA5D7777899147419B741D557CBE54C41`.



Полный walk всех 92 световых сущностей в этом проходе не закрыт.



## 4. Отличие от рабочего `.lrentdat`



Контроль `CPT_Quest_NPC_01.lrentdat`: `GENOMFLE` + `GENOMEDL` + version `0x53` + `DEADBEEF` на 7000.  

Unwrapped `0x38` использует version `0x38` и встроенный length-prefixed словарь. StartUp SysDyn не имеет даже `GENOMEDL`.



## 5. Общий reader



Текущий `WorldFile` нельзя использовать без нового входного пути:



- 7 stubs короче 22 байт — это пустой слой, не truncated entity list;

- 8 tableless файлов требуют отдельного решения таблицы, уже описанного в gap-отчёте;

- 3 файла без `GENOMFLE` требуют length-prefixed / unwrapped входа и сохранения RAW.



Новый parser в этом проходе не создавался: необходимость отдельного входа доказана, полная раскладка сущностей `0x38` ещё не закрыта.



## 6. Tests



Synthetic отказ 10-байтного stub. Локальный отказ Faring VFX `.lrentdat`. Прогон 2026-12-24 прошёл.

