# SPT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.spt`. Известный `SptFile` заново не разбирался. Статус A не ставится: нет test project.  
**Reader эталона:** `SptFile.BuildPreview` читает генератор SpeedTree RT 1.6 и строит preview mesh. `SptFile.Read` private. Native preview: `gwe_spt.dll` / `gwe_spt_leaf.dll`.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md).

## 1. Scope и варианты

`.spt` — генератор дерева SpeedTree RT 1.6, не готовый mesh. Файл не имеет `GENOMFLE`. Preview mesh строится reader, в файле не хранится.

Локальный поиск 2026-12-23:

| Корень | `.spt` |
|---|---:|
| `D:\Data\Data\Speedtrees` | 98 |
| `D:\Data` вне этой папки | 0 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 1 sample, hash совпал с loose Broadleaf |
| `D:\Gothic 3\Data\Speedtrees.pak` | 98 |

`D:\Gothic 3\Data\Speedtrees` нет. `Speedtrees.p00` / `.cpt` нет. Папки loose: Myrtana 52, Nordmar 20, Varant 26.

Вариант на корпусе один: BeginFile `1000`, header `__IdvSpt_02_`, EndFile `1001`. Другого header не найдено.

Размеры: min 5099, median 6448, max 8661. Уникальных SHA-256: 98. Даты loose: 2010-05-25 ×98.

## 2. Источники знаний

- `SptFile.BuildPreview` / private `Read`: BeginFile `1000`, header `__IdvSpt_02_`, EndFile `1001`, tree/leaf/wind, cluster `7000`, tail `8000` / `9000` / `11000` / `10000`
- `docs/re/DEC-00R.md`: `.spt` уже имел reader; preview не равен розничной геометрии ветка-в-ветку
- retail/editor `Engine.dll`: `.spt`, `__IdvSpt_02_`, `eCResourceSpeedTree_PS`, `eCSpeedTree_PS`, `eCSpeedTreeCache`, `not a valid SpeedTree SPT file`
- retail/editor `Game.dll`: `SpeedTrees`, `eCSpeedTree_PS`
- retail/editor `Importer.dll`: `eCResourceSpeedTree_PS`, `CheckEntityForSpeedTree`
- `D:\Data\Data\Genome.exe`: UTF-16 `.spt`, ASCII `eCSpeedTree_PS`, `eCResourceSpeedTree_PS`
- `Genome.pdb`: `eCSpeedTree_PS::GetSpeedTreeResource`, `eCSpeedTreeAdmin`, `Speedtrees`
- retail/editor `SharedBase.dll`: этих строк нет
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Строка `eCResourceSpeedTree_PS::Read` в этом проходе не искалась как доказанный метод. Editor `Engine.dll` содержит путь `Speedtree\source\SourceCode\WindInfo.cpp`.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Speedtrees/Myrtana/G3_Tree_L_DouglasFir_02.spt` | 5344 | `9FB93F420A7281E3B81ECA99F50A8D3659D1B05F60BB12C360A81EC6674804B3` | header `__IdvSpt_02_`, leftover 894, preview 5109 verts / 4480 tris |
| `Speedtrees/Myrtana/G3_Tree_XS_BulfordHolly_01.spt` | 5269 | `F7AA38959F138558FE0AF4F34AD49F0D07ACA0F7195D9EE26DB8092A1B7E1988` | pak sample, leftover 856 |
| `Speedtrees/Myrtana/G3_Speedtree_Broadleaf_05_Var_01.spt` | 5473 | `7235E3A64B839AC13024C716C5B72A7BADFF0EF3D94CEC3FE5155A8B3664D4EF` | GWE sample совпал |
| `Speedtrees/Nordmar/G3_Tree_bush_01_winter.spt` | 6444 | `3896EFCC1108DBCB9AEC45DE254D52CD0F7D9E42E485E7E61321F15F420CD3B7` | winter bush, 4 branch levels |
| `Speedtrees/Varant/G3_Tree_M_CoconutPalm_01.spt` | 5205 | `B8E8E9C0B18F6C33F976726CB03FCD79C3F7D5932F16DC6F95AE7DBCCE5CA8CB` | palm, preview 593 verts |
| `Speedtrees/Myrtana/G3_Tree_S_EuropeanAspen_01.spt` | 5099 | `B9122EBFB2A5D9460C5837F3837A3319C04AD53532415C55204D78512E3774BD` | min size |
| `Speedtrees/Myrtana/G3_Tree_XXL_MontereyCypress_01.spt` | 8661 | `AFFC42B9CD6393D7DC3AA9BC136F05D3B17419960ED654B5DBCFC306BAE01062` | max size |
| `GAME/Data/Speedtrees.pak` | 217278 | `2E5D44B317A8828D671487C1E82781808FC1E75ABFFDE6373DDF4B6FFFA229F5` | 98 `.spt`, hash совпал с loose |

Контроли из таблицы внутри pak совпали с loose.

## 4. Структура блоков

Все многобайтные поля little-endian. Строка: I32 length + ASCII без NUL. На известном walk 3680 строк, NUL в length нет.

### 4.1 Header

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 4 | I32 | BeginFile `1000` | B на 98/98 |
| 4 | 4 | I32 | длина header `12` | B |
| 8 | 12 | bytes | `__IdvSpt_02_` | B на 98/98 |
| 20 | 4 | I32 | BeginTreeInfo `1002` | B на 98/98 |

Контроль DouglasFir_02: EndFile `1001` на offset 3982.

### 4.2 Top-level до EndFile

На 98/98 последовательность `1002`, `1004`, `1011`, затем `1001`.

| Token | Блок | Status |
|---|---|---|
| `1002`/`1003` | tree info | B walk |
| `1004`/`1005` | general leaf | B walk |
| `1011`/`1012` | wind | B walk |
| `1001` | EndFile | B |

Tree tokens на 98/98: `2000` bark, `2001`, `2002`, `2003`, `2005` seed, `2006` size, `2007`, `1014` branches. Token `2004` на корпусе нет.

Branch levels: 3 ×35, 4 ×47, 5 ×16. Все 18 branch tokens `6000`–`6017` есть на каждом уровне, всего 373 уровня. Spline prefix `BezierSpline` ×3357.

Leaf: `1009` single-leaf, `1006` count, `1007`/`1008` level, конец `1010` на 98/98. Leaf count 1 ×69, 2 ×29. Leaf level tokens `4000`–`4007` на 127 уровнях.

Wind tokens `5000`–`5006` на 98/98.

Seed min 38500, max 995328, unique 84. Tree size token `2006`: min 4.0, max 110.0.

### 4.3 После EndFile

На 98/98 сразу после EndFile идёт lighting `8000`, не cluster `7000`. `SptFile.Read` cluster читает только если следующий token `7000`. На этом корпусе cluster не читается.

Tail на 98/98: `8000`, `9000`, `11000`, `10000`. Lighting tokens `8002`–`8009`. LOD tokens `9002`–`9014`, включая bare `9005`/`9006`. New wind только `11002`. Texcoords `10002`/`10003`/`10004`. Token `10005` composite на корпусе нет.

Контроль DouglasFir_02: `8000` offset 3986, `9000` 4202, `11000` 4306, `10000` 4322, `10001` 4446.

### 4.4 Opaque leftover

После `10001` на 98/98 остаётся хвост min 856, median 989, max 1118 байт. Хвост начинается I32 `12000`. Файл кончается `F0 55 00 00` + U8: `00` ×47, `01` ×51. Внутренний layout `12000` на первом проходе не разбирался.

В хвосте на 98/98 лежит length-prefixed composite: token `20002`, length `45`, строка `G3_Speedtree_Misc_Composite_0N_Diffuse_01.dds`, затем `#N` и три нуля, затем token `20004`. `SptFile.ScanComposite` находит `Composite_` и обрезает имя на `#`.

Контроль DouglasFir_02: leftover offset 4450, token `22000` offset 5339.

## 5. String tables и remapping

Отдельной GENOMFLE string table нет. Имена текстур лежат inline.

Bark: 24 уникальных `.tga`. Stem находится как `.dds` под `D:\Data\Data\_compiledImage\speedtree` на 98/98.

Leaf filename: 41 уникальное `.tga`. Stem как loose `.dds` не найден на 127/127. Loose leaf `.tga` поиск не делал отдельным census кроме отсутствия stem `.dds`.

Composite: 6 имён `.dds`, все есть в `_compiledImage\speedtree`:

| Composite | Count |
|---|---:|
| `G3_Speedtree_Misc_Composite_01_Diffuse_01.dds` | 23 |
| `G3_Speedtree_Misc_Composite_02_Diffuse_01.dds` | 27 |
| `G3_Speedtree_Misc_Composite_03_Diffuse_01.dds` | 2 |
| `G3_Speedtree_Misc_Composite_04_Diffuse_01.dds` | 21 |
| `G3_Speedtree_Misc_Composite_05_Diffuse_01.dds` | 5 |
| `G3_Speedtree_Misc_Composite_06_Diffuse_01.dds` | 20 |

Loose `_compiledImage\speedtree`: 53 `.dds` — bark diffuse/normal плюс 6 composite. Packed `.ximg` папка `speedtree` в `_compiledImage.pak` ранее считалась 53.

## 6. References / GUID

Отдельного GUID в `.spt` нет. Мир ссылается на `.spt` через `eCSpeedTree_PS` / resource name. Этот проход world references не пересчитывал.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| BeginFile / header / EndFile | B | 98/98 |
| tree / leaf / wind tokens known to `SptFile` | B walk | неизвестных token нет |
| cluster `7000` after EndFile | B absence | 0/98 |
| tail `8000`/`9000`/`11000`/`10000` | B walk | 98/98 |
| token `10005` composite | B absence | ScanComposite fallback |
| leftover `12000` | R | layout не разбирался |
| trailer `22000` + U8 | B bytes / U meaning | 98/98 |
| preview mesh | C | generated, не retail match |
| bark / composite paths | B | DDS stem resolve |

## 8. Текущий reader

`SptFile.BuildPreview` на 98 loose `.spt`: ok 98, null 0, throw 0. Submeshes 2 на 98/98. Verts min 379, max 24114, avg 8383. Tris min 432, max 26648, avg 8343.

Контроли:

| Файл | verts | tris | bark / leaf composite |
|---|---:|---:|---|
| DouglasFir_02 | 5109 | 4480 | DouglasFir bark / Composite_02 |
| BulfordHolly_01 | 4295 | 3544 | RedOak bark / Composite_01 |
| Broadleaf_05_Var_01 | 4941 | 4228 | WeepingWillow bark / Composite_03 |
| bush_01_winter | 8015 | 7136 | Cypress winter bark / Composite_06 |
| CoconutPalm_01 | 593 | 776 | CoconutPalm bark / Composite_04 |
| EuropeanAspen_01 | 4811 | 4188 | EuropeanAspen bark / Composite_02 |
| MontereyCypress_01 | 21639 | 24040 | MontereyCypress bark / Composite_01 |

Preview использует leaf size, generated branches и ScanComposite. Это не branch-for-branch retail geometry. Native `gwe_spt.dll` в этом проходе не гонялся.

`WorldFile.Open`:

- DouglasFir_02: `old/unsupported format (need GENOMFLE)`
- BulfordHolly_01: то же

`WorldFile.Open` читает `.lrentdat` / `.node`, не SpeedTree.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок. Парсер не менялся.

## 9. Pak

`Speedtrees.pak` 217278 байт, SHA `2E5D44B317A8828D671487C1E82781808FC1E75ABFFDE6373DDF4B6FFFA229F5`, LastWriteTime 15.12.2026 16:22:35. Header `00-00-00-00` + `G3V0`. `volumeSize` 217274 = size-4. Хвост 4 нуля.

`G3PakArchive.Read(path)` и `Read(byte[])` entries 98, все `.spt`. Encryption 0. Compression `2` ×98. Папки Myrtana 52, Nordmar 20, Varant 26.

Hash против loose `D:\Data\Data\Speedtrees`: match 98, miss 0, diff 0. Loose only 0.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.spt` | 98 |
| BeginFile `1000` + `__IdvSpt_02_` | 98/98 |
| top-level `1002`/`1004`/`1011`/`1001` | 98/98 |
| known-token walk fail | 0 |
| cluster `7000` after EndFile | 0/98 |
| tail `8000`/`9000`/`11000`/`10000` | 98/98 |
| leftover starts `12000` | 98/98 |
| trailer `F0 55 00 00` + U8 | 98/98 |
| `SptFile.BuildPreview` ok | 98/98 |
| `Speedtrees.pak` hash vs loose | 98/98 |
| `WorldFile.Open` Success | 0 |

## 11. Opaque / unknown

- Layout leftover после `10001`, начиная с token `12000`.
- Смысл trailer U8 `00`/`01`.
- Смысл суффикса `#N` после composite `.dds`.
- Почему leaf `.tga` имена не имеют loose `.dds` stem.
- Token `2004` отсутствует; смысл остальных unread numeric fields не назначался сверх known reader.
- Native SpeedTree geometry vs `SptFile.BuildPreview`.

## 12. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, token walk known schema, `SptFile.BuildPreview`, hash `Speedtrees.pak`, `WorldFile.Open`. Writer нет. Round-trip не измерялся. Native preview не перепроверялся.

## 13. Open questions

- Какой блок `12000` пишет SpeedTree RT после texcoords.
- Как runtime резолвит leaf `.tga` в composite atlas.
- Совпадает ли native `gwe_spt` mesh с игрой на этом корпусе.

## 14. История

- 2026-12-23: измерен loose корпус `.spt`, `Speedtrees.pak` и текущий `SptFile.BuildPreview`; паспорт первого прохода. Парсер не менялся.
