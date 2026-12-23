# DEC-09 — eCEntityProxy / eCTemplateEntityProxy evidence

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Тикет:** DEC-09-PROXY-EVIDENCE  
**Правило:** парсер, UI и shared contracts не менялись. Decoder не включался. Содержимое игровых файлов в git не копировалось. Статус A не ставится: нет test project.

Связанные документы: [../node/README.md](../node/README.md), [../lrentdat/README.md](../lrentdat/README.md), [../tple/README.md](../tple/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope

Измерены payload `eCEntityProxy` и `eCTemplateEntityProxy` отдельно в `.node`, `.lrentdat` и `.tple`: версии, длины, пустые и непустые кандидаты, массивы, неизвестные байты. Кандидат GUID сверен с индексом entity GUID и индексом header GUID `.tple`. Неразрешённые и неоднозначные случаи записаны отдельно.

Корпус loose `D:\Data\Data`:

| Корпус | Файлов | Reader Success | Reader Failure |
|---|---:|---:|---:|
| `.node` | 2421 | 2408 | 13 |
| `.lrentdat` | 115 | 97 | 18 |
| `.tple` | 6295 | 6244 | 51 |

Отказы совпадают с уже записанными паспортами. Proxy census считался только по успешным чтениям.

Reader: `WorldFile.Open` + `BodyOf` для `.node` / `.lrentdat`, `TemplateFileReader.Parse` для `.tple`. `Formats.dll` собрана в `%TEMP%\gwe-proxy-formats` с 0 ошибок, размер 336896, SHA-256 `4316645A1A92B47AD31A82FFCDBAC8A81C8E061D278F5ACBF49D2FADBB7A0116`.

## 2. Источники имён

Имена классов есть в retail `Engine.dll` / `Game.dll` / `Importer.dll` / `Script.dll` и в editor `Genome.exe` / `Engine.dll` / `Game.dll`. `SharedBase.dll` этих строк не содержит. Суффикс `_PS` у proxy-типа на этом корпусе не встретился.

`Genome.pdb` содержит `eCEntityProxy::GetVersion`, `GetEntityID`, `IsEntityIDValid`, `Read`, `Write`, `ResolveEntity` и `eCTemplateEntityProxy::GetVersion`, `Read`, `Write`. Эти имена подтверждают наличие runtime API. Раскладку payload они сами не доказывают.

`WorldFile.EntityBody.cs` помечает поля как `FieldValueKind.EntityProxy` / `TemplateEntityProxy` и оставляет `Text` как hex `RawData`.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Что видно |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/CPT_Content/CPT_Quest_NPC_01/CPT_Quest_NPC_01.lrentdat` | 15476 | `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557` | пустые scalar `01 00 00`, пустой `TeachSkills` `01 00 00 00 00` |
| `Templates/NPC/_Monster/Goblin_Goblin.tple` | 15705 | `DFF9DC686154E3CBA093BE6159C27884B692AC63B25DE8B981AC737720EE6A84` | те же пустые scalar и пустой `TeachSkills` на header 1 |
| `Projects_compiled/G3_World_01/Myrtana/Ardea_City/G3_Myrtana_01_Ardea_NavZones_01/G3_Myrtana_01_Ardea_NavZones_01_SHyb.node` | 27706 | `8D00455F6D888F0F566850301FBF704BB2EA404AB881CACE07E52928FB0420C4` | непустой `gCAIZone_PS.Owner` size 23 |
| `Projects_compiled/G3_World_01/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}/SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat` | 80217253 | `189368B25D9A9BD8DB65241B1CCC19AEB07B6264A395CA830AD5C8CCA28F2319` | непустой template proxy и `TeachSkills` size 350 у `Diego` |
| `Templates/Magic/Magic_Spells/Magic_Spells_Adanos_Spl_FrostWave.tple` | 2125 | `EB32930B8CD19AB21F5655F986319A7BFFF6B4BFC77FFDD49F9CF779BDBA07E1` | непустой `gCMagic_PS.Spawn` |
| `Templates/NPC/__Master_Monster/Monster_Master_Master_ Bison.tple` | 10298 | `909A9EA121C43A77288177199B248760F5F5B92A755AB9E6D2C9C37B81AC6495` | `bTPtrArray<class eCEntityProxy *>` size 0 |
| `Projects_compiled/G3_World_01/Myrtana/Kap_Dun_City/KapDun_Pr_asentation/KapDun_Pr_asentation.lrentdat` | 30837 | `DCC2F3C9A7B14C7A72E536035126C48539B0DF34DD7EE4E6355E63986C361AF5` | неоднозначный Owner из-за второй encoding-копии папки |
| `Projects_compiled/G3_World_01/Myrtana/Kap_Dun_City/G3_Myrtana_01_Kap_Dun_Dynamic_Objects_01/G3_Myrtana_01_Kap_Dun_Dynamic_Objects_01_SHyb.node` | 321575 | `0C272D6269C48EE18FAB61FBB7EF0325949A1741E7093CF657E08F6CD668C6CE` | неразрешённый `AnchorPoint` |
| `Projects_compiled/G3_World_01/Varant/Lago_City/G3_Varant_01_Lago_NavZones_01/G3_Varant_01_Lago_NavZones_01_SHyb.node` | 24309 | `87DF7C1F1CDC38299B5D6AF42EA1697D67AEFF0B8952ECB74B48185A6ABC9F46` | неразрешённый `Owner` |
| `Projects_compiled/G3_World_01/Myrtana/Faring_City/G3_Myrtana_01_Faring_NPC_01/G3_Myrtana_01_Faring_NPC_01.lrentdat` | 1151289 | `31F08B1FAE3FB9E2F5966EC056C8F4FF82646DB2A1763281B1BB3B1673D40E96` | неразрешённый `CurrentAttackerEntity` |

Контроль Ardea: `Nav_NavZone 1 Edge` / `gCAIZone_PS.Owner` = `01 00 01 A5 DD BE FF DA 32 8B 41 99 C4 3E 34 68 71 33 DD 00 00 00 00`. GUID в порядке байт файла указывает на SysDyn entity `#541:Ardea`.

Контроль CPT `CPT_Goblin_01`: все перечисленные proxy-поля пустые `01 00 00`, `TeachSkills` = `01 00 00 00 00`.

## 4. Census payload

Всего proxy-записей на успешном корпусе: **494207**.

| Корпус | Тип | Count | Размеры |
|---|---|---:|---|
| NODE | `eCEntityProxy` | 22550 | 3 × 21826, 23 × 724 |
| NODE | `eCTemplateEntityProxy` | 6714 | 3 × 6714 |
| LRENTDAT | `eCEntityProxy` | 210422 | 3 × 200779, 23 × 9643 |
| LRENTDAT | `eCTemplateEntityProxy` | 188467 | 3 × 185192, 23 × 3275 |
| LRENTDAT | `bTObjArray<class eCEntityProxy>` | 704 | 5 × 704 |
| LRENTDAT | `bTObjArray<class eCTemplateEntityProxy>` | 10279 | 5 × 10129, плюс 150 непустых |
| TPLE | `eCEntityProxy` | 27962 | 3 × 27962 |
| TPLE | `eCTemplateEntityProxy` | 25603 | 3 × 24776, 23 × 827 |
| TPLE | `bTObjArray<class eCEntityProxy>` | 213 | 5 × 213 |
| TPLE | `bTObjArray<class eCTemplateEntityProxy>` | 1278 | 5 × 1144, плюс 134 непустых |
| TPLE | `bTPtrArray<class eCEntityProxy *>` | 15 | 0 × 15 |

Других размеров у scalar proxy нет. Пустой scalar всегда ровно `01 00 00` (467249). Непустой scalar всегда size 23 (14469).

## 5. Измеренная раскладка

### 5.1 Scalar

Пустой кандидат, 3 байта:

```
01 00 00
```

Непустой кандидат, 23 байта:

```
01 00 01 | 16 байт GUID | 4 байта
```

На всех 14469 непустых scalar:

- первые 3 байта = `01 00 01`
- GUID занимает offset 3..18
- хвост 4 байта = `00 00 00 00`

Другого 16-байтного окна, которое попадало бы в entity или template index, нет. Offset 3 — единственное совпадение.

Имена байт `version` / `valid` здесь не назначаются как доказанный runtime-контракт. На корпусе байт 0 всегда `01`, байт 2 отличает пустой `00` от непустого `01`. Это статус C для семантики и B для наблюдаемой длины/байтов.

Хвост 4 байта сохраняется как R.

Пустой payload короче непустого: GUID в пустой записи отсутствует. Decoder не должен дописывать 16 нулевых байт.

### 5.2 `bTObjArray`

Пустой массив, 5 байт:

```
01 | 00 00 00 00
```

Непустой массив:

```
U8 01 | U32 count LE | count * 23 байта элемента
```

На 284 непустых массивах `size = 5 + 23 * count`, version byte = 1, `ARRAY_BAD = 0`. Все 1955 элементов имеют prefix `01 00 01` и хвост `00 00 00 00`. Пустых элементов `01 00 00` внутри непустого массива нет.

Пустых массивов size 5: 12190. Все они `01 00 00 00 00`.

Все 1955 элементов — `bTObjArray<class eCTemplateEntityProxy>` (`TeachSkills`). Непустых `bTObjArray<class eCEntityProxy>` на корпусе нет: 704 + 213 записей пустые.

Контроль `Diego` / `gCNPC_PS.TeachSkills`: size 350 = 5 + 23 × 15, начало `01 0F 00 00 00`.

### 5.3 `bTPtrArray<class eCEntityProxy *>`

15 строк только в `.tple`. У всех `DataSize = 0` и пустой `RawData`. Это отдельный тип, не `bTObjArray`. Раскладка ненулевого pointer-array этим корпусом не наблюдается и остаётся U.

## 6. Сверка GUID

Индексы:

- entity GUID: первые 16 байт `WorldFile.Entity.Guid` из успешных `.node` и `.lrentdat`. Unique 231116, duplicate groups 10.
- template GUID: первые 16 байт 20-байтного header GUID `TemplateFileReader`. Unique 17856, duplicate groups 66. Helper unique 6191, non-helper unique 11665.

Сравнение шло по сырым 16 байтам в порядке файла, без текстового `{guid}`.

### 6.1 Type-correct scalar

`eCEntityProxy` сверялся только с entity index. `eCTemplateEntityProxy` сверялся только с template header index.

| Проверка | Count |
|---|---:|
| непустой `eCEntityProxy` | 10367 |
| unique hit entity | 10331 |
| missing entity | 28 |
| ambiguous entity | 8 |
| hit template index | 0 |
| same-file entity | 9094 |
| other-file entity | 1245 |
| непустой `eCTemplateEntityProxy` | 4102 |
| unique hit template | 4102 |
| missing template | 0 |
| ambiguous template | 0 |
| hit entity index | 0 |
| hit helper header | 0 |
| hit non-helper header | 4102 |
| hit both helper and non-helper | 0 |

Все 4102 непустых template proxy указывают на non-helper header `.tple`, не на helper/catalog GUID. Это измерение цели ссылки, не доказательство inheritance.

`eCEntityProxy` часто указывает на сущность другого файла: контроль Ardea `Owner` из `.node` ведёт в SysDyn `.lrentdat`.

### 6.2 Array elements

1955 элементов `TeachSkills` все unique-hit non-helper template GUID. Missing 0, ambiguous 0.

Уникальных GUID непустых scalar: 3781. Уникальных GUID элементов массива: 107. Вместе 3783.

### 6.3 Ambiguous

8 записей, 2 GUID, все `gCInteraction_PS.Owner` в двух encoding-копиях одного сектора:

- `11CA1D5E1ED48142A712ACDB8BFC91A1` → `Merc_04`
- `7A74DDB0D2AE2744BD9A1E023AA197D2` → `Orc_Warrior_01`

Копии:

- `KapDun_Pr_asentation/KapDun_Pr_asentation.lrentdat`
- `KapDun_Prдasentation/KapDun_Prдasentation.lrentdat` (U+0434)

Оба файла 30837 байт, SHA-256 `DCC2F3C9A7B14C7A72E536035126C48539B0DF34DD7EE4E6355E63986C361AF5`. Это известная KapDun пара из pak census, не два разных NPC. Resolution обязан вернуть Ambiguous и не выбирать первый путь.

Остальные entity duplicate groups на этом proxy corpus непустым `eCEntityProxy` не задеты: два GUID внутри одного `G3_World_01_x-125000y0z-145000_CStat.node` и ещё KapDun Root/Spat копии.

66 duplicate template GUID groups есть в корпусе, в основном `_deleted` / `Copy of` / waterfall SFX. Ни один непустой template proxy и ни один элемент `TeachSkills` в эти группы не попал.

### 6.4 Unresolved

28 записей, 12 уникальных GUID. Все `eCEntityProxy`. Ни один не найден как entity GUID успешного корпуса, как template header GUID, как сырые 16 байт в 13+18+51 отказавших файлах, и как сырые 16 байт в live `D:\Gothic 3\Data\Projects_compiled`.

| GUID bytes | Count | Где лежит proxy |
|---|---:|---|
| `400E201AA1306F4A95A069F6B10FE44D` | 1 | Kap Dun Dynamic `Dig_Ground` `gCInteraction_PS.AnchorPoint` |
| `B2AB20752F16034D9B5AB9DF3549DF57` | 1 | Okara Dynamic `Practice_Sword` `AnchorPoint` |
| `C204E330A8B13E4B8A7AC621634A3578` | 3 | Bakaresh Dynamic `Guard` `AnchorPoint` |
| `1AD286F8C4E019499A7AA68CA2781A6F` | 8 | Lago NavZones `Nav_Zone` `Owner` ×7 и SysDyn `Arena_Lago` `Owner` |
| `A8CB3D9508B3974EB422769BA4D2B26A` | 7 | SysDyn `Montera_Bandit_01..04` `gCNavigation_PS.CurrentZoneEntityProxy` |
| `80AFDB5D31CDDE49BBF1791CE12914E4` | 1 | Faring `Orc_Shaman_01` `CurrentAttackerEntity` |
| `DE02F6ED4B1ECA45B4151F776757BEBF` | 1 | Faring `Orc_Elite_02` `CurrentAttackerEntity` |
| `CD805746AF11384FBA0E14C48C983DB8` | 1 | Faring `NoviceMerc_08` `CurrentAttackerEntity` |
| `364CFABBA20A7240BCB131C4E88F0AE2` | 1 | Faring `Merc_06` `CurrentAttackerEntity` |
| `4DEBBEEB5417A249967A1CE9EEF2DAD3` | 1 | Geldern `Orc_Warrior_05` `CurrentAttackerEntity` |
| `AD8BDE483280B745814B59356DEB7030` | 1 | Geldern `NoviceMerc_03` `CurrentAttackerEntity` |
| `86C4063B2634A243A6EF702D8E64B296` | 2 | Silden `Orc_Warrior_03/04` `CurrentZoneEntityProxy` |

`A8CB3D9508B3974EB422769BA4D2B26A` дополнительно встречается как `bCPropertyID` `gCNavPath_PS.ZoneBEntityID` в `G3_Myrtana_01_Outdoor_Montera_NavZones_01_SHyb.node` (41813 байт, SHA-256 `C2E785D6AF9048411787D26E93B514527D6FC857FE4A6E774777F35073B23A93`), offset 21041, payload `A8CB3D95...00000000`. Entity с таким GUID в этом файле нет. `bCPropertyID` — другой тип: 20 байт, 16 GUID + 4 байта. На NODE/LRENTDAT его 49106 строк, все size 20. Этот тикет `bCPropertyID` не закрывает.

Остальные 11 unresolved GUID как `bCPropertyID` не встретились. Missing остаётся Missing. Подставлять ближайшее имя или первый похожий GUID нельзя.

## 7. Что decoder может считать измеренным

После этого evidence ChatGPT может включать decoder только так:

1. Сохранять точные `RawData`.
2. Пустой scalar = size 3 и байты `01 00 00`.
3. Непустой scalar = size 23, prefix `01 00 01`, GUID на offset 3, хвост 4 байта RAW.
4. Пустой `bTObjArray` = size 5 и байты `01 00 00 00 00`.
5. Непустой `bTObjArray` = `01` + U32 count + `count` элементов по 23 байта той же scalar-раскладки.
6. `eCEntityProxy` резолвить только по entity GUID; `eCTemplateEntityProxy` — только по non-helper header GUID `.tple`.
7. Unique / Missing / Ambiguous / Invalid различать. Ambiguous не сводить к первому совпадению.
8. `bTPtrArray<class eCEntityProxy *>` size 0 оставлять пустым RAW; ненулевой вариант не выдумывать.
9. Любой другой размер или prefix оставлять RAW.

Этот проход decoder не добавляет.

## 8. Opaque / unknown

- Семантика байта 0 кроме наблюдаемого `01`.
- Семантика байта 1 кроме наблюдаемого `00`.
- 4 байта после GUID: на корпусе всегда нули, смысл R.
- Runtime-поведение `ResolveEntity` / `IsEntityIDValid`.
- Ненулевой `bTPtrArray<class eCEntityProxy *>`.
- Почему 12 entity GUID отсутствуют в текущем loose корпусе.
- Раскладка `bCPropertyID` сверх измеренных 20 байт.
- Proxy внутри 13+18+51 файлов, которые текущие readers не открывают.

## 9. Tests and round-trip

Отдельного test project нет. Локальный прогон: полный census успешных `.node` / `.lrentdat` / `.tple`, type-correct сверка GUID, raw-поиск 12 missing GUID, hash контрольных образцов. Writer proxy нет. Round-trip не измерялся. Игра не запускалась.

## 10. Open questions

- Нужно ли runtime считать 4 нулевых байта частью identity.
- Где originally жили 12 missing entity GUID.
- Есть ли в других установках ненулевой `bTPtrArray`.
- Совпадает ли `bCPropertyID` identity с entity GUID в общем случае: на этом корпусе часть `ZoneA/ZoneBEntityID` попадает в entity index, часть нет.

## 11. История

- 2026-12-23: корпусный census proxy payload, сверка GUID, запись unresolved/ambiguous. Парсер не менялся. Decoder не включался.
