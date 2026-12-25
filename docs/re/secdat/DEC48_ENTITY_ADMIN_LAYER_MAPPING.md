# DEC-48 — Entity Admin project-layer source mapping

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `e4820146693780774a938f3efa9be13efd93402c`
**Тикет:** DEC-48 reconcile Entity Admin project-layer source mapping
**Правило:** source, fixtures, существующие паспорта, reports и original game files не редактировались. Source не менялся.

Связанные документы: [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md), [SECTOR_DATA_MANIFEST_RESOLUTION.md](SECTOR_DATA_MANIFEST_RESOLUTION.md), [SECTOR_LOCAL_PROXY_RESOLUTION.md](SECTOR_LOCAL_PROXY_RESOLUTION.md), [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md), [../node/README.md](../node/README.md), [../lrgeo/README.md](../lrgeo/README.md), [../lrgeodat/README.md](../lrgeodat/README.md).

Этот файл измеряет exact HEAD `e482014`. Source `EntityAdminSource.cs` остаётся `0bc5f81`. Sector-local resolver verification HEAD `528f6fd` не заменяет этот audit. Существующие паспорта не переписывались: worldgraph README всё ещё содержит старую строку «`.secdat` перечисляет stems `.lrentdat` и `.node`»; DEC-47 note на строке 148 уже фиксирует retail `.lrent` / `.lrgeo`.

## 1. Конфликт

`SecDat.NodeFiles` — второе имя списка в GWE. Retail `DoLoadData@gCSector` передаёт этот список в `ImportGeometryLayer`, который дописывает `.lrgeo`. Data file слоя — `.lrgeodat`.

`EntityAdminSource` и `EntityProxyCatalog` берут те же stems и открывают same-stem `.node` / `.lrentdat` через `WorldFile.Open`.

Конфликт имён не означает, что `.node` отсутствует. На этом корпусе geometry stem имеет три разных соседних файла: retail header `.lrgeo`, retail context `.lrgeodat`, и spatial-entity payload `.node`.

## 2. Retail call chain

Retail binaries:

| File | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |

- `ImportDynamicLayer(bCString)` RVA `0x1931D0` дописывает `.lrent` из object `0x103F3C3C`. Static ctor `0x10207AA0` заполняет этот object ASCII `.lrent` `0x102DEC64`.
- `ImportGeometryLayer(bCString)` RVA `0x193690` дописывает `.lrgeo` из object `0x103F3C8C`. Static ctor `0x10207C10` заполняет его ASCII `.lrgeo` `0x102DF1D4`.
- `GetFileExt@gCGeometryLayer` RVA `0xC75B0` возвращает `.lrgeo`. `GetDataFileExt@gCGeometryLayer` RVA `0xC7610` возвращает `.lrgeodat` из object `0x103F3C90`.
- `DoLoadData@gCGeometryLayer` RVA `0xC7800` вызывает `SetFilePath@eCContextBase` на `0x100C786D`. `SetFilePath` пишет `this+0x50`. Прямого `ReadNodes` из `DoLoadData` нет.
- Engine static ctor `0x10365580` пишет ASCII `.node` `0x104743A0` в `0x1060B3F4`.
- `ReadNodes@eCGeometrySpatialContext` RVA `0x21C080` берёт path context, дописывает `.node` и открывает этот файл. `CacheIn` RVA `0x21C830` вызывает `ReadNodes`.
- Game.dll ASCII `.node` `0x102FC98C` используется `BackupFiles@gCSector`, не layer import.
- `OriginImportName` в `.lrgeo` — mesh BSE/ASE path. На 2405 рабочих файлах строка пустая. Это не association на `.node`.

Playtest не выполнялся. Цепочка доказана DLL bytes, не runtime capture.

## 3. Loose corpus

`D:\Data\Data\Projects_compiled`:

| File | Count |
|---|---:|
| `.secdat` | 297 |
| `.node` | 2421 |
| `.lrgeo` | 2424 |
| `.lrgeodat` | 2432 |
| `.lrent` | 100 |
| `.lrentdat` | 115 |

`SecDat.Read` 297/297 OK. Dynamic stems 100. Geometry stems 2405.

| Association | Hit | Miss |
|---|---:|---:|
| geometry same-folder `.lrgeo` | 2403 | 2 |
| geometry same-folder `.lrgeodat` | 2403 | 2 |
| geometry same-folder `.node` | 2403 | 2 |
| dynamic same-folder `.lrentdat` | 98 | 2 |
| dynamic same-stem `.node` | 0 | 100 |

Misses: обе KapDun `.secdat`, stems U+00E4. Cross-folder `.node` candidates 0. Ambiguous 0. Duplicate `.node` leaves 0. Duplicate `.lrentdat` leaves 0.

Все 2421 `.node` имеют same-stem `.lrgeo`. Unreferenced by exact secdat stem: 18 `.node`. Среди них Dummy Water, оба KapDun `_Spat.node`, landscape/water `*_SpG`, два outdoor `*_Spat`.

Duplicate SECDAT stems: `KapDun_Präasentation_Spat` 2, `KapDun_Präasentation` 2. Unique geo stems 2404, unique dyn stems 99.

## 4. PAK corpus

`D:\Gothic 3\Data\Projects_compiled.pak33`: 8100 entries. Extension counts совпали с loose: secdat 297, node 2421, lrgeo 2424, lrgeodat 2432, lrent 100, lrentdat 115.

PAK geometry stems 2405, same-folder `.lrgeo` 2404, same-folder `.node` 2404, node miss 1. Miss — pak folder `KapDun_Pr_asentation`, где secdat stem U+00E4, а siblings named `Pr_asentation`. Pak также содержит folder `KapDun_Präasentation` с matching U+00E4 `.secdat` / `.lrgeo` / `.node`. Dynamic `.lrentdat` 99. Loose miss 2 включает KapDun; pak miss 1, потому что второй KapDun folder в pak совпадает по U+00E4.

## 5. Controls

- CPT Quest NPC_01: только dynamic. `.lrent` + `.lrentdat` есть. `.node` / `.lrgeo` нет. `.lrentdat` `WorldFile.Open` OK ents=2. `.lrent` fails version `0x1`.
- Ardea NPC_01: dynamic + `_SHyb` geometry. `.lrgeo` / `.lrgeodat` / `.node` есть. `_SHyb.node` Open OK ents=2.
- Lowpoly: dynamic + `_Spat` + `Landscape_01_SpG`. Все три geometry siblings есть. `_Spat.node` Open OK ents=8386. `_Spat.lrgeo` / `_Spat.lrgeodat` fail version `0x1`.
- KapDun `Pr_asentation`: stems U+00E4, все siblings в этой папке отсутствуют. Вторая loose folder `KapDun_Prдasentation` U+0434 имеет matching siblings с другим spelling.
- StartUp SysDyn: только dynamic. `.lrent` + `.lrentdat` есть. `.lrentdat` `WorldFile.Open` fails.
- G3_World_01 SysDyn: dynamic + 2177 `CStat` geometry stems. Первые 8 имеют `.lrgeo` / `.lrgeodat` / `.node`.

## 6. WorldFile.Open impact

Referenced same-folder `.node` 2403: Open OK 2401, fail 2, ents 195678. Fails: Faring VFX `_Spat.node` и MoraSul Temple Lights `_Spat.node`, оба need GENOMFLE.

Unreferenced `.node` 18: Open OK 7, fail 11.

Referenced `.lrentdat`: Open OK 95, fail 3, miss 2, ents 35423. Fails: StartUp SysDyn, Faring VFX, MoraSul Temple Lights.

Все 2403 present referenced `.lrgeo` и `.lrgeodat` fail `WorldFile.Open`.

## 7. Что сейчас читает GWE

`ProjectChain.Open` копирует `SecDat.NodeFiles` / `LrentdatFiles` без смены расширения.

После `0bc5f81`:

- selected-sector `EntityAdminSource.Include` открывает local `stem.node` / `stem.lrentdat`, иначе `Unique(leaf)`;
- `EnumerateLayerPaths` делает то же через `ResolveSectorLayer`;
- `EntityProxyCatalog.Build` индексирует entities из этих путей через `WorldFile.Open`.

На loose secdat census resolver: local 2501, fallback 0, miss 4, amb 0. `ProjectChain` catalog активного мира: 2472 local, miss 0, потому что KapDun U+00E4 stems не входят в этот chain.

False negative:

- 18 unreferenced `.node` не попадают в project catalog через `.secdat`;
- 4 KapDun stems не резолвятся из-за disk spelling;
- 2 referenced `.node` и 3 referenced `.lrentdat` есть на диске, но `WorldFile.Open` их отвергает.

False positive на текущем `.node` mapping: на этом корпусе same-stem `.node` есть у 2403/2405 geometry stems, и 2401 из них открываются как entity payload. Cross-folder unique fallback на этом корпусе не сработал.

Переключение Entity Admin на `.lrgeo` / `.lrgeodat` сломает inspection: все 2403 present geometry headers/contexts fail `WorldFile.Open`. `.lrgeodat` хранит `eCGeometrySpatialContext` / `ContextBox`, не entity list.

## 8. Рекомендуемые association states

Для geometry stem:

- `GeometryHeader` = same-folder `stem.lrgeo`
- `GeometryContext` = same-folder `stem.lrgeodat`
- `SpatialEntityPayload` = same-folder `stem.node`
- `Missing` = exact sibling absent
- `Ambiguous` = local absent и `Unique(leaf)` не unique
- `UnreferencedNode` = `.node` без exact secdat stem

Для dynamic stem:

- `DynamicHeader` = `stem.lrent`
- `DynamicEntityPayload` = `stem.lrentdat`

Не нормализовать KapDun Unicode. Не выбирать `.lrgeo` / `.lrgeodat` как WorldFile entity payload.

## 9. Safest next implementation boundary

ChatGPT owns any code correction.

Безопасная граница: оставить Entity Admin и Proxy Catalog на `.node` / `.lrentdat`. Если UI показывает geometry stem, маркировать retail header/context отдельно от spatial-entity payload. Не переключать `WorldFile.Open` на `.lrgeo` / `.lrgeodat`. Не добавлять unreferenced `.node` в catalog без отдельного решения. Не закрывать KapDun через Unicode folding.

## 10. Что этот проход не закрывает

- Interactive UI не запускался. DEC-17 не принят.
- DEC-28 остаётся unresolved.
- Runtime capture `ReadNodes` / unwrapped `0x38`/`0x48` не выполнялся.
- Archive lookup case/Unicode/pak policy не измерен.
- Original Genome не запускался и не диагностировался в этом GWE chat.
- Source, fixtures и существующие паспорта не редактировались.
