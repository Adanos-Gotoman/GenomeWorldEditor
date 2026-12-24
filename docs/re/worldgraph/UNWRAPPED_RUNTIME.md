# Unwrapped NODE / LRENTDAT — retail runtime load



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Правило:** runtime-вход считается доказанным только по дизассемблированию retail DLL и сверке байт локальных файлов. Совпадение заголовка само по себе не равно успешной загрузке. Парсеры не менялись.



Связанные документы: [README.md](README.md), [WORLD_LOAD_PATCH.md](WORLD_LOAD_PATCH.md), [../node/NODE_UNWRAPPED_GAP.md](../node/NODE_UNWRAPPED_GAP.md), [../lrentdat/LRENTDAT_UNWRAPPED_GAP.md](../lrentdat/LRENTDAT_UNWRAPPED_GAP.md), [../hierarchy/README.md](../hierarchy/README.md).



## 1. Retail binaries



| Файл | Size | SHA-256 |

|---|---:|---|

| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |

| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |

| `D:\Gothic 3\SharedBase.dll` | 937984 | `3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4` |



Image base PE32: `0x10000000`.



## 2. Общий вход без GENOMFLE



`Open@eCArchiveFile` RVA `0x2A7280` при access mode `0` читает 8 байт и сравнивает `GENOMFLE`. Если маркер есть и второй аргумент `== 1`, файл разворачивается. Если маркера нет, путь `0x2A7416` делает seek `0,0,0` и возвращает успех. Unwrapped файл остаётся на начале.



`ReadNodes@eCGeometrySpatialContext` RVA `0x21C080` открывает `.node` сам. После Open он снова читает 8 байт. При отсутствии `GENOMFLE` путь `0x21C339` делает seek 0, затем на `0x21C353` читает U16 version. Дальше:



- version `< 0x38` → `ReadNodesOld` RVA `0x21B9C0`

- version `< 0x53` → `ReadNodesV56` RVA `0x21BC30`

- иначе → `ReadNodesV83` RVA `0x21BE70`



`CacheIn@eCGeometrySpatialContext` RVA `0x21C830` вызывает `ReadNodes` на `0x21C869`, если graph ещё нет. `DoLoadData@gCGeometryLayer` RVA `0xC7800` читает входящий stream как property-object и вызывает `Activate@eCGeometrySpatialContext`. Прямого вызова `ReadNodes` из `DoLoadData` нет. `Activate` только регистрирует context. `ReadNodes` вызывают `CacheIn` и `CacheInStaticContexts@eCPVSPrefetcherJob`.



## 3. Unwrapped NODE `0x1E`



Все 6 файлов имеют version `0x1E` и идут в `ReadNodesOld`.



`ReadNodesOld` читает I32 count, затем на каждую сущность два Bool, создаёт сущность и вызывает vtable `+0x10` `Read`.



`Read@eCSpatialEntity` RVA `0x228D50`:



- spatial `0x1E` сразу вызывает `Read@eCEntity`;

- иначе читает creator Bool и optional `bCPropertyID`;

- bounds читаются только при spatial `> 0x22`;

- затем `Read@eCEntity`.



На корпусе `0x1E` spatial равен `0x22`, creator `0`, bounds на spatial-уровне нет.



`Read@eCEntity` при version `< 0x53` вызывает `ReadV63`. `Read@eCNode` RVA `0x20DD50` читает U16 и `bCPropertyID` 20 байт. Ранее неизвестные 4 байта после GUID — хвост этого `bCPropertyID`.



Runtime-shaped walk 2026-12-24 по порядку `ReadNodesOld` / `Read@eCSpatialEntity` / `ReadV63` / length-prefixed class до `DEADC0DE` / links `-1 -1`:



| Файл | Count | Walked | Links | Leftover | Root GUID |

|---|---:|---:|---:|---:|---|

| Faring dummy water | 3 | 3 | 2 | 0 | `FAF11EFFD4861E4E81E38A1BCFCA3183` |

| Landscape_03 | 182 | 182 | 181 | 0 | `20BC728A1A394A4AB0D80E4B47454926` |

| Landscape_04 | 175 | 175 | 174 | 0 | `20C86DFDE129714D92B091AD135C3E5F` |

| FireClan | 11 | 11 | 10 | 0 | `B42EACA5071BEC4DBF885DC61AF3473C` |

| WolfClan | 10 | 10 | 9 | 0 | `1288150313709047A7C826B3A246FA5B` |

| REPLACE Varant | 71 | 71 | 70 | 0 | `64C35BA3EA6807469142E810A2F8E924` |



Контроль dummy water: два Bool после count `00 00`, spatial `0x22`, inner `0x38`, имя `Root` на offset 53. Live-копий этих 6 файлов в текущем `D:\Gothic 3\Data\Projects_compiled` нет. Это не отменяет совпадение раскладки с retail `Read`.



## 4. Unwrapped NODE `0x38` / `0x48`



Эти 7 файлов `ReadNodes` направляет в `ReadNodesV56`. `ReadNodesV56` создаёт `bCPOStream` и вызывает `ReadFile`.



`ReadFile@bCPOStream` RVA `0x57B50` читает U16 и требует `== 1`, затем I32 size и копирует ровно столько байт в memory stream. `ReadNodesV56` после `ReadFile` читает I32 count уже из этого memory stream.



После U16 version все 7 файлов начинаются с `01 00`, поэтому проверка version `ReadFile` проходит. Дальше I32 на offset 4:



| Файл | Size | I32@4 | Remain after 6 | Size fits | Payload@8 |

|---|---:|---:|---:|---|---|

| Faring VFX Spat | 330 | 257 | 322 | yes | `00` + lp `Root` |

| MoraSul Lights Spat | 419 | 257 | 411 | yes | `00` + lp `Root` |

| Nordmar Landscape Locations ADD | 3136 | 12545 | 3128 | no | |

| Landscape_02 | 516793 | 176385 | 516785 | yes | `00` + lp `Root` |

| watertest | 2702 | 11009 | 2694 | no | |

| Water Depth | 40210 | 37889 | 40202 | yes | `00` + lp `Root` |

| Vangard Magic Barrier | 3244 | 13569 | 3236 | no | |



Даже когда I32 size помещается в файл, payload на offset 8 начинается с байта `00` и length-prefixed `Root` на offset 9, а не с I32 entityCount. Walk этого payload как `ReadNodesV56` даёт count `1375732736` (`00 04 00 52`) и останавливается. Успешная runtime-загрузка unwrapped `0x38` / `0x48` не доказана. Раскладка этих файлов не совпадает с кадром `ReadFile` + `ReadNodesV56`.



`ReadNodesV56` не проверяет результат `ReadFile`. Это не делает чужой кадр валидным.



## 5. Unwrapped LRENTDAT



`DoLoadData@gCDynamicLayer` RVA `0xC5A50` читает два I32. Если это `GENOMEDL`, читает U16 version и вызывает `OnLoadDynamicContext`. Flag равен `version > 0x38`.



`OnLoadDynamicContext` RVA `0x19C420`:



- flag `0` → `bCPOStream::ReadFile`, затем `stream >> accessor`;

- flag `1` → `stream >> accessor` напрямую.



Если маркера `GENOMEDL` нет, fallback `0xC5B19` делает `Close`, `Open(mode 0, unwrap 1)` на `0xC5B3A` и вызывает `OnLoadDynamicContext(..., true)`.



### 5.1 StartUp SysDyn



Файл 6229 байт, SHA-256 `B27581FF140DB0849AB7B7A64D8C9156302F9EAD0F6CE56073B44CECF21704A8`. Нет `GENOMFLE` и нет `GENOMEDL`. Live copy byte-identical.



`DoLoadData` не видит `GENOMEDL`, идёт в fallback, Open оставляет stream на начале, flag `1` читает accessor напрямую.



`Read@bCAccessorPropertyObject` RVA `0x63670` читает U16 и U8 `== 1`, затем `ReadNewObject`. StartUp начинается с `01 00 01`. `ReadNewObject` снова читает U16 и U8 `== 1`, затем имя класса. На StartUp это length-prefixed `eCEntityDynamicContext` на offset 6. Префикс совпадает с accessor `Read`. Полный runtime `Read` property-object до EOF этим проходом отдельно не исполнялся; файловый walk уже закрыт leftover 0. Live presence плюс совпавший префикс — текущее доказательство входа, не playtest.



### 5.2 Faring VFX и MoraSul Lights `GENOMEDL` `0x38`



Оба файла начинаются с `GENOMEDL` version `0x38`. Flag `version > 0x38` ложен, поэтому путь идёт в `ReadFile`.



После magic+version байты начинаются с `01 00 01` и I32 stringCount, не с кадра `ReadFile` size+payload.



| Файл | Size | I32@12 | Remain after 16 | Size fits |

|---|---:|---:|---:|---|

| Faring VFX | 551 | 1537 | 535 | no |

| MoraSul Lights | 42976 | 4097 | 42960 | yes, но `16+4097 != 42976` |



7 stubs по 10 байт короче кадра `ReadFile`. Успешная runtime-загрузка этих `GENOMEDL` `0x38` файлов не доказана.



Контроль wrapped `CPT_Quest_NPC_01.lrentdat`: после `GENOMFLE` идёт `GENOMEDL` version `0x53`. Open с unwrap снимает контейнер, `DoLoadData` видит `GENOMEDL`, version `> 0x38`, flag `1`, accessor читает property-object напрямую без `ReadFile`.



## 6. Что доказано и что остаётся



Доказано:



- retail Open и `ReadNodes` принимают файл без `GENOMFLE` и возвращают stream на начало;

- unwrapped NODE `0x1E` совпадает с `ReadNodesOld` / `ReadV63` и проходится до EOF leftover 0;

- 4 байта после GUID — хвост `bCPropertyID` из `Read@eCNode`;

- StartUp SysDyn попадает в fallback accessor и совпадает с префиксом `Read@bCAccessorPropertyObject`;

- `DoLoadData@gCGeometryLayer` сам `ReadNodes` не вызывает; `ReadNodes` вызывает `CacheIn`.



Не доказано:



- успешная загрузка unwrapped NODE `0x38` / `0x48` через `ReadNodesV56` / `ReadFile`;

- успешная загрузка `GENOMEDL` `0x38` LRENTDAT через `ReadFile`;

- playtest этих editor leftovers в текущем live pack;

- writer unwrapped вариантов.



## 7. Tests



Harness проверяет retail bytes Open / `ReadNodes` / `CacheIn` / `ReadFile` / accessor, runtime walk шести NODE `0x1E` до leftover 0, несовпадение `0x38`/`0x48` и `GENOMEDL` `0x38` с кадром `ReadFile`, и префикс StartUp accessor.


## 8. DEC-25 dated note (2026-12-24)

Open and `ReadNodes` seek unwrapped NODE to 0 and read U16 version from the raw file start. `ReadNodesV56` then calls `ReadFile` at offset 2, not at the raw file start. On Faring VFX Spat, Nordmar ADD and Landscape_02, U16@2 is 1, so the `ReadFile` version check passes. I32@4 remains Offset5 * 256 + 1, and the copied payload still starts with `00` + lp `Root`. Successful runtime load remains unproven. Details: [../node/NODE_3848_READER_VERIFY.md](../node/NODE_3848_READER_VERIFY.md) §10. Previous §4 text is unchanged.

## 9. DEC-28 dated note (2026-12-25)

After the DEC-25 offset-2 `ReadFile` call, I32@4 equals Offset5 * 256 + 1 because U8 `1` at offset 4 overlaps Offset5 at offset 5. `ReadFile` version `== 1` passes and returns true without checking remaining bytes. `ReadNodesV56` ignores that bool and reads I32 count `1375732736` from payload `00 04 00 52`. `ReadNodesV56` always returns 1. No other NODE `0x38` / `0x48` `ReadFile` caller was found. The seven files are present in `Projects_compiled.pak33` and editor Data, and absent from the current live loose pack. Runtime load of the three controls was not captured. Details: [../node/NODE_3848_READER_VERIFY.md](../node/NODE_3848_READER_VERIFY.md) §11. Previous §4 text is unchanged.
