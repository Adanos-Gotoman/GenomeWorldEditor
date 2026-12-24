# World Graph — подтверждённые связи



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Правило:** связь помечается confirmed только если она измерена на файлах, закрытом паспорте или дизассемблированном retail runtime. Непроверенная runtime-загрузка остаётся assumed или unknown.



## 1. Цепочка



```

PRJ → World → Sector → Layer → NODE/LRENTDAT → Entity → Property Sets → Proxy → TPLE → Resources

```



## 2. Confirmed



| Связь | Доказательство |

|---|---|

| `.prj` → ActiveWorld | `ProjectChain` читает `G3_World_01`; `.prjdat` перечисляет миры |

| World → `.wrldatasc` sector list | compiled `G3_World_01.wrldatasc` 446 секторов |

| Sector folder → `.secdat` layer stems | `.secdat` перечисляет stems `.lrentdat` и `.node` |

| Layer stem → `.node` / `.lrentdat` | соседние файлы того же stem |

| `.lrent` / `.lrgeo` / `.lrgeodat` / `.sec` | соседние заголовки слоя/сектора, не список сущностей |

| `.node` / `.lrentdat` → Entity | `WorldFile.Open` на 2408 / 97 файлах |

| Entity → parent/child | links внутри того же файла; retail `ReadDependency` вызывает `AttachChild` |

| Entity → Property Sets | class blocks до `DEADC0DE` |

| Property Set → typed fields | `BodyOf` имена/типы/размеры |

| `eCEntityProxy` / `eCTemplateEntityProxy` | 3-byte null / 23-byte GUID payload |

| `.tple` helper GUID → `.lrtpldatasc` | LRTPL GUID evidence |

| `.tple` `RefTemplate` → non-helper GUID | 5690/5690 unique resolve |

| `RefTemplate` → runtime ID `+0x1C4` | `ReadHeader` читает optional `bCPropertyID` |

| Template instantiate → parent Property Sets | `CreateFromTemplate` → `PatchEntity` рекурсивно применяет parent |

| Resource string → leaf name | `ResourceFileName` / `ResourceFilePath` U16 → `.xcmsh` / `.FXA` |

| NavZone Owner → SysDyn entity | 710 owners, контроль Ardea → SysDyn `Ardea` |

| NPC part → NPC | link parent + Interaction.Owner |

| `.lrentdat` creator stamp → non-helper TPLE GUID | 34974 stamp; 34916 unique path; 58 Ambiguous; missing 0 |

| World `.lrentdat` load → `PatchWithTemplate` | `Read@eCDynamicEntity` читает stamp и при флаге патчит; `CreateFromTemplate` на этом пути нет |

| World `.node` load path | `ReadNodesV83` / `Read@eCSpatialEntity`; на корпусе creator flags 0, патч не берётся |

| Unwrapped NODE `0x1E` → retail `ReadNodesOld` / `ReadV63` | 6 файлов пройдены runtime-порядком до EOF, leftover 0 |

| StartUp SysDyn unwrapped → accessor fallback | live copy byte-identical; префикс совпадает с `Read@bCAccessorPropertyObject` |

| `.secdat` → порядок загрузки слоёв | `DoLoadData@gCSector` читает lrent stems, затем node stems; Insert добавляет в конец массива; `OnActivate` обходит dynamic, затем geometry. См. [../secdat/SECDAT_RUNTIME.md](../secdat/SECDAT_RUNTIME.md) |

| World `.lrentdat` `PatchEntity` override | equal `+0x130` может пропустить patch; иначе referenced sets берут clone template, non-referenced держат snapshot. См. [PATCH_ENTITY_OVERRIDE.md](PATCH_ENTITY_OVERRIDE.md) |



## 3. Assumed



| Связь | Почему ещё не confirmed |

|---|---|

| `DoLoadData@gCGeometryLayer` напрямую вызывает `ReadNodes` | `DoLoadData` читает property-object и вызывает `Activate`; `ReadNodes` вызывает `CacheIn` |

| Unwrapped NODE `0x38`/`0x48` и `GENOMEDL` `0x38` LRENTDAT читаются тем же runtime API | `ReadNodes` / `DoLoadData` принимают вход без `GENOMFLE`, но кадр файлов не совпадает с `ReadFile` |

| TPLE `02` читается тем же runtime API | загрузка TPLE этим проходом не трассировалась |

| Resource leaf резолвится через path cache игры | в Property Set доказано только имя |

| ContextBox управляет загрузкой сектора | коробка измерена, алгоритм загрузки нет |



## 4. Unknown



| Связь | Состояние |

|---|---|

| 13 unwrapped `.node` → полный entity walk | все 13 файлов пройдены до EOF, leftover 0 |

| 3 unwrapped `.lrentdat` → полный entity walk | Faring VFX, MoraSul Lights и StartUp SysDyn пройдены до EOF, leftover 0 |

| 50 TPLE `02` → Property Sets | все 50 файлов, включая 5 `0x38`, пройдены до EOF, leftover 0 |

| 8 tableless `.lrentdat` → имена | таблица отсутствует |

| Lago Owner `1AD286F8...` → entity | цели нет в корпусе |

| Enum integer → symbolic name | значения сняты, имена не назначались |

| Запись изменений обратно в unwrapped варианты | writer не доказан |



## 5. Разрывы текущего reader



Текущие readers закрывают confirmed путь для wrapped `0x53` `.node`/`.lrentdat` и для `GENOMETP` `.tple`. Они не закрывают 13+18+51 отказ. Карта выше не требует нового parser в этом проходе; она фиксирует, какие рёбра ещё нельзя строить из текущих readers.



## 6. Tests



Связанные harness cases: control SHyb/CStat/CPT, отказ unwrapped samples, RefTemplate child/parent, retail `Engine.dll` runtime bytes, creator stamp / world-load patch. См. [WORLD_LOAD_PATCH.md](WORLD_LOAD_PATCH.md), [PATCH_ENTITY_OVERRIDE.md](PATCH_ENTITY_OVERRIDE.md), [UNWRAPPED_RUNTIME.md](UNWRAPPED_RUNTIME.md) и [../secdat/SECDAT_RUNTIME.md](../secdat/SECDAT_RUNTIME.md). Прогон 2026-12-24: override-проверки прошли; полный harness остановился на `UnwrappedNodeFile.Read` dummy water.


- Follow-up `e040c4f` / `1339ef8`: added a separate `PropertyIdCandidateIndex` for cautious cross-catalog GUID comparison. It returns `UniqueCandidate`, `Missing`, `Ambiguous`, or `Invalid`; it never calls a match a resolved reference. This reflects the corpus evidence that some `bCPropertyID` GUIDs match entity GUIDs and others do not. Added synthetic regression coverage. Not yet wired into UI or treated as a World Graph edge; build/test pending.

- Follow-up `49d7c4b` / `f7640fb`: added `TemplateCreatorStampResolver` for measured 20-byte `.lrentdat` creator stamps against non-helper TPLE header GUIDs. Only first 16 bytes are identity-matched; 4-byte tail remains opaque. States: Unique/Missing/Ambiguous/Invalid. Added full loose-template-corpus regression preserving the CPT Goblin's two-template ambiguity. Resolver is not yet connected to Entity Admin or any world-load writer/simulator. Build/test execution pending.

- 2026-12-25 DEC-47: `.secdat` хранит layer stems. Retail first list → `ImportDynamicLayer` → `.lrent` + data `.lrentdat`; second list → `ImportGeometryLayer` → `.lrgeo` + data `.lrgeodat`. Поля `LrentdatFiles` / `NodeFiles` и sibling `.node` — GWE/legacy names, не retail archive names. См. [../secdat/SECTOR_DATA_MANIFEST_RESOLUTION.md](../secdat/SECTOR_DATA_MANIFEST_RESOLUTION.md).
