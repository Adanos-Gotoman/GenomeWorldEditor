# World load — creator stamp и PatchWithTemplate

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Правило:** runtime-вызов считается доказанным только по дизассемблированию retail DLL. Файловый creator stamp сам по себе не равен instantiate через `CreateFromTemplate`. Неоднозначный GUID не разрешается выбором первого файла.

Связанные документы: [README.md](README.md), [../lrentdat/README.md](../lrentdat/README.md), [../node/README.md](../node/README.md), [../tple/TPLE_REFTEMPLATE_EVIDENCE.md](../tple/TPLE_REFTEMPLATE_EVIDENCE.md), [../hierarchy/README.md](../hierarchy/README.md).

## 1. Retail binaries

| Файл | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |

Image base обоих PE32: `0x10000000`.

## 2. Dynamic layer load

Retail `DoLoadData@gCDynamicLayer` RVA `0xC5A50` проверяет маркеры `GENOMEDL` и вызывает `OnLoadDynamicContext@gCWorld` RVA `0x19C420`.

`Read@eCEntityDynamicContext` RVA `0x21E120` создаёт сущности через vtable `+0x70`, читает каждую через vtable `+0x10`, затем вызывает `ReadDependency`.

Для игровой сущности vtable `+0x10` — `Read@gCEntity` RVA `0x66910` в `Game.dll`:

- читает U16 version;
- если version `== 2`, читает optional Bool и при `1` читает `bCPropertyID`, после чего этот ID уничтожает и не патчит;
- всегда вызывает `Read@eCDynamicEntity`.

Контроль `CPT_Quest_NPC_01.lrentdat`: entity 0 начинается с U16 `0x40`, затем U16 `0x53`, creator flag `0`. Entity 1: `0x40`, `0x53`, creator flag `1`, 20-байтный stamp. Version `0x40 != 2`, поэтому лишний PropertyID `gCEntity` на этом контроле не читается.

## 3. Read@eCDynamicEntity

RVA `0x2295C0`, prologue `83 EC 08 53 56 57 8B 7C`.

- читает U16 version;
- если version `< 0x53`, читает Bool;
- всегда читает Bool creator flag;
- если flag `== 1`, читает `bCPropertyID` в `this+0x1B8`;
- вызывает `Read@eCEntity` RVA `0x2257F0`;
- если flag `== 1` и байт `ms_bEntityPatchingEnabled` по VA `0x105E3485` равен `1`, вызывает `PatchWithTemplate(PropertyID, true)` RVA `0x224350`.

В образе retail `Engine.dll` байт RVA `0x5E3485` равен `01`. Runtime может изменить флаг после загрузки DLL; этот проход измеряет только байт образа.

`PatchWithTemplate(PropertyID)` резолвит template через scene admin `+0x34`, затем вызывает vtable `+0x104` `OnPatchWithTemplate(template, 0, flag)`. Второй аргумент здесь `0`. `OnPatchWithTemplate` RVA `0x2242C0` при нулевом втором аргументе может пропустить `PatchEntity`, если DWORD `+0x130` `GetDataChangedTimeStamp` совпал и не равен `-1`, а `ms_bForceEntityPatching` выключен; иначе при `ms_bEntityPatchingEnabled` вызывает `PatchEntity` RVA `0x22BF30`. `+0x130` не является creator stamp. Политика override: [PATCH_ENTITY_OVERRIDE.md](PATCH_ENTITY_OVERRIDE.md).

`CreateFromTemplate` на пути `Read@eCDynamicEntity` не вызывается. World load патчит уже прочитанную сущность по creator stamp.

## 4. Geometry / NODE load

`ReadNodes@eCGeometrySpatialContext` RVA `0x21C080` при version `>= 0x53` вызывает `ReadNodesV83` RVA `0x21BE70`.

`ReadNodesV83` для каждой сущности:

- читает Bool `hc` и Bool `dp`;
- создаёт сущность через vtable `+0x70`;
- вызывает vtable `+0x10` `Read`;
- если `hc != 0` и `dp != 1`, читает outer `bCPropertyID`, резолвит template и при успехе вызывает vtable `+0x104` `OnPatchWithTemplate`;
- после массива вызывает `ReadDependency`.

`Read@eCSpatialEntity` RVA `0x228D50`, prologue `83 EC 18 53 56 57 8B 7C`:

- читает U16 spatial version;
- version `0x1E` сразу вызывает `Read@eCEntity` и выходит;
- иначе читает Bool creator flag и optional `bCPropertyID` в локальный ID;
- при version `> 0x22` читает bounds;
- вызывает `Read@eCEntity`;
- если creator flag `== 1`, вызывает `PatchWithTemplate(PropertyID, true)` без отдельной проверки `ms_bEntityPatchingEnabled` в этой функции. Сам `OnPatchWithTemplate` флаг проверяет.

Контроли SHyb/CStat: prefix `hc/dp/u16/creator = 0/0/0x23/0`. На 2408 успешных `.node` и 195689 сущностях creator stamp, outer flag, `DisablePatch` и outer stamp равны 0. Runtime-путь патча для `.node` существует, на этом корпусе он не берётся.

`DoLoadData@gCGeometryLayer` RVA `0xC7800` читает входящий stream как property-object и вызывает `Activate@eCGeometrySpatialContext`. `Activate` только регистрирует context. `ReadNodes` вызывает `CacheIn@eCGeometrySpatialContext` RVA `0x21C830`. Unwrapped вход разобран в [UNWRAPPED_RUNTIME.md](UNWRAPPED_RUNTIME.md).

## 5. Census creator stamp → TPLE

Корпус: loose `D:\Data\Data\Projects_compiled` и `D:\Data\Data\Templates`. `WorldFile.Open` / `TemplateFileReader.Parse`. Сравнение по первым 16 байтам 20-байтного stamp и header GUID. Helper headers в попадания не вошли.

| Измерение | Count |
|---|---:|
| `.lrentdat` файлов / Success / Failure | 115 / 97 / 18 |
| сущности успешных `.lrentdat` | 35437 |
| creator stamp | 34974 |
| без stamp | 463 |
| без stamp и имя `RootEntity` | 458 |
| без stamp, другое имя | 5 |
| stamp → unique TPLE path | 34916 сущностей / 1930 GUID |
| stamp → Ambiguous, несколько путей | 58 сущностей / 8 GUID |
| stamp → Missing | 0 |
| stamp → helper GUID | 0 |
| `.node` Success / сущности / creator flags | 2408 / 195689 / 0 |

Пять сущностей без stamp и без имени `RootEntity`:

- `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat` `#1 World_MCP`, `#548 G3_World_Border_001`
- `G3_Myrtana_01_Ardea_NPC_02.lrentdat` `#0` пустое имя
- `G3_World_Demo_Border_01.lrentdat` `#1 G3_World_Border_Demo_001`
- `G3_World_Lowpoly_01_Levelmesh_01.lrentdat` `#1 LowPoly_MCP`

Ambiguous примеры: `Ortega` GUID `DBCA1328EDA0E34B9484F6F6B2428D4D` в 2 путях; waterfall GUID `868ADF299555874D9B9612715894BF38` в 6 путях. Первый кандидат не выбирается.

## 6. Контроль CPT Goblin

`CPT_Quest_NPC_01.lrentdat` 15476 байт, SHA-256 `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557`.

- entity 0 `RootEntity`: stamp нет, GUID `48E81CE7A816EB4DB3D2BA34B81D9D85`
- entity 1 `CPT_Goblin_01`: stamp16 `820947DF2C02CC4DA0C14BAB3EAC3072`, GUID `7C3593F96AE78F4C9C0585EEEC1B1A22`, 16 классов

Stamp Goblin указывает на два non-helper header с тем же именем `CPT_Goblin_01`:

| Path | Size | SHA-256 |
|---|---:|---|
| `Templates/NPC/_NPCs/Easteregg_CPT_Goblin_01.tple` | 15679 | `1F9C216EF2B4698964E9AD7058538A1008C34F87F9E92E9C13F79A4C1A33E5E8` |
| `Templates/NPC/_NPCs/Easteregg_Goblin.tple` | 15725 | `29E9B5C60186672A2C7E91DC6D07B6FB70228D908CA1DE7AEF035A31A39E6B6F` |

Это Ambiguous. Сравнение Property Sets ниже сделано с первым из двух файлов только как контроль совпадения байт, не как разрешение ссылки.

На `Easteregg_CPT_Goblin_01.tple`: compared=299, equal=276, diff=23, missingOnEntity=0, extraOnEntity=46 с Rest / 31 без Rest. Entity уже хранит Property Sets. После string table сырые отличия `Routine` / `Voice` / `TreasureSet*` на этом контроле совпали по значению; timestamp world и первого tple равны `0x0000005C`, второго tple `0x00000026`. Политика override: [PATCH_ENTITY_OVERRIDE.md](PATCH_ENTITY_OVERRIDE.md).

## 7. Что остаётся неизвестным

- Порядок загрузки слоёв относительно `.secdat` закрыт в [../secdat/SECDAT_RUNTIME.md](../secdat/SECDAT_RUNTIME.md).
- Меняет ли игра `ms_bEntityPatchingEnabled` после старта процесса.
- Playtest загруженного NPC после equal-timestamp skip или `PatchEntity`. Политика override записана в [PATCH_ENTITY_OVERRIDE.md](PATCH_ENTITY_OVERRIDE.md).
- Успешно ли retail `ReadFile` / `ReadNodesV56` загружает unwrapped NODE `0x38`/`0x48` и `GENOMEDL` `0x38` LRENTDAT. Кадр этих файлов не совпадает с `ReadFile`. См. [UNWRAPPED_RUNTIME.md](UNWRAPPED_RUNTIME.md).
- Unwrapped NODE `0x1E` и StartUp SysDyn accessor fallback разобраны в [UNWRAPPED_RUNTIME.md](UNWRAPPED_RUNTIME.md).

## 8. Tests

Harness проверяет CPT creator flags, Ambiguous Goblin stamp на двух `.tple`, нулевые NODE creator flags на SHyb/CStat и retail bytes `Read@eCDynamicEntity` / `PatchWithTemplate` / `Read@eCSpatialEntity` / `ms_bEntityPatchingEnabled` / `Read@gCEntity`. Override timestamp/skip/slots: [PATCH_ENTITY_OVERRIDE.md](PATCH_ENTITY_OVERRIDE.md). Unwrapped runtime controls: [UNWRAPPED_RUNTIME.md](UNWRAPPED_RUNTIME.md). Secdat load order: [../secdat/SECDAT_RUNTIME.md](../secdat/SECDAT_RUNTIME.md).

## 9. Editor-side creator stamp resolver

`TemplateCreatorStampResolver` compares the first 16 bytes of the measured 20-byte world creator stamp with non-helper TPLE header GUIDs. It returns `Unique`, `Missing`, `Ambiguous`, or `Invalid`; duplicate GUIDs never select the first file. The last four stamp bytes are not interpreted. The CPT Goblin control stamp is intentionally Ambiguous across `Easteregg_CPT_Goblin_01.tple` and `Easteregg_Goblin.tple`. The resolver is a format-layer lookup primitive; it is not yet wired into Entity Admin or world-load simulation. Corpus regression added; execution pending.

## 10. Entity Admin integration

The existing project `EntityProxyCatalog` now builds `TemplateCreatorStampResolver` from the same already parsed, de-duplicated non-helper TPLE headers used by template proxy resolution. It does not perform a second template scan. Entity Admin displays `EntityCreatorStamp` resolution as Unique/Missing/Ambiguous/Invalid, shows the unique template name/path or ambiguous candidate count, and displays `OuterCreatorStamp` separately as RAW. The 20-byte stamp is matched by its first 16 bytes only; the remaining four bytes stay opaque. This is inspection/navigation evidence only: it does not simulate `PatchWithTemplate`, determine per-field override policy, or modify the entity. Tests include a unique real-corpus target and the known ambiguous CPT Goblin stamp. Build/UI acceptance pending.
