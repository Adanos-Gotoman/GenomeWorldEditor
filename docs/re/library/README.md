# Library — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода editor `Library`. Соседние `.bik` / `.wav` по указанию пользователя не разбирались. Статус A не ставится: Library не покрыт тестами.  
**Reader эталона:** отдельного Library parser в Formats нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md), SFX [../fsb/README.md](../fsb/README.md), music [../ogg/README.md](../ogg/README.md).

## 1. Scope и варианты

Editor tree `D:\Data\Data\Library` держит шесть файлов игровых библиотек: ambient, effects, icon groups, music, weather. Пять файлов — `GENOMFLE`. `g3.emf` обёртки не имеет.

Локальный поиск 2026-12-24:

| Корень | Library files |
|---|---:|
| `D:\Data\Data` | 6 |
| `D:\Data` | 6 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |

Все 6 файлов лежат под `D:\Data\Data\Library`. Loose `D:\Gothic 3\Data\Library` нет. Retail копия — `Library.pak`.

| Файл | Size | Дата | Контейнер |
|---|---:|---|---|
| `g3.ams` | 7498 | 2010-05-25 02:58:43 | GENOMFLE wrap 1 |
| `g3.efm` | 217978 | 2010-10-03 16:39:56 | GENOMFLE wrap 1 |
| `g3.emf` | 185 | 2010-05-25 02:58:43 | не GENOMFLE |
| `g3.igl` | 101080 | 2010-05-25 02:58:43 | GENOMFLE wrap 1 |
| `g3.mul` | 203784 | 2010-05-25 02:58:43 | GENOMFLE wrap 1 |
| `WeatherStates.g3ws` | 22076 | 2012-03-01 22:02:47 | GENOMFLE wrap 1 |

Сумма loose: 552601. Уникальных SHA-256: 6.

Пропущенные по указанию пользователя leftover: `.bik` 9 в `D:\Data\Data\Video`; pak-only `.wav` 269 в `Sound.pak`. Следующий leftover без паспорта: `gui\resources\g3.gui.res` и `gui\themes\g3\compiled\theme_g3.thm`.

## 2. Источники знаний

- локальное измерение 2026-12-24 loose `D:\Data\Data\Library` и retail `Library.pak`
- `G3PakArchive.Read` / `ReadEntry`
- `WorldFile.Open` отвергает GENOMFLE Library files как `node version not supported`, `g3.emf` как `need GENOMFLE`
- retail `Engine.dll`: `.g3ws` ×2, `WeatherStates` ×156, `eCWeatherStates` ×142, путь `Data/Library/WeatherStates.g3ws`
- retail `Game.dll`: `.ams` / `.efm` / `.igl` / `.mul` и `g3.ams` / `g3.efm` / `g3.igl` / `g3.mul` ×1; классы `gCAmbientSound`, `gCEffect`, `gCMusicTrigger`, `gCAmbientEnvironment`, `gCEffectCommandPlaySound`, `gCMusicFragment`
- editor `D:\Data\Data\Engine.dll` / `Game.dll`: те же Library names и классы; `gCAmbientLibrary::AddObject`
- `D:\Data\Data\Genome.exe`: ASCII `g3.ams` / `g3.igl` / `g3.mul`, UTF-16 `.efm` / `g3.efm`
- `D:\Data\Data\Genome.pdb`: class names, без отдельного layout proof
- retail/editor `SharedBase.dll`, `Importer.dll`, `GUI.dll`, `FileSystem.dll`: Library needles нет
- `.emf` / `g3.emf` в просмотренных бинарниках нет. Совпадения `EMF` относятся к `EMFX2` / Winsock, не к `g3.emf`

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена классов ниже взяты из измеренных таблиц строк и совпали с DLL strings.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Library/g3.ams` | 7498 | `ACDAB073FB4C7E2B1CF3935E94EA60A2CC2E5BAC45951F3EBA2D5789FA54FD12` | 28 `gCAmbientSound` + 24 `gCAmbientEnvironment` |
| `Library/g3.efm` | 217978 | `DD2A0125ADC46545ABFC555C52034F2BEE583F9C51D3036F7E1015AECF01152D` | 595 effects, walk до таблицы |
| `Library/g3.emf` | 185 | `F01D2A8DF78077909C359E81F8941071F7C78F22A2F3F03EA7D7CE0470D7A663` | не GENOMFLE, layout U |
| `Library/g3.igl` | 101080 | `C784DAD9B5DC76C023C5EA2D74B097826D7AA2D2EDA37EBC3B12193A926954C3` | 13 icon groups, nested U |
| `Library/g3.mul` | 203784 | `E830B77267AECA8A7DE72B40EC6765159209FB9BFD6DF4BA904C28EB4DF2E4A3` | 8 triggers + 62 fragments + 42 transitions |
| `Library/WeatherStates.g3ws` | 22076 | `7FD08758A97EF97381BB30CB1BA4DC640B3D5360FC2AD0CBBA0164A05B43D5D1` | magic `GEWS`, 8 `eCWeatherStates` |
| `GAME/Data/Library.pak` | 79120 | `2A56F90A9C4C0D86AACD520DC6A4241301F94A4CA08E6916851D5CF57DFA46C7` | 6 entries, hash совпал с loose |

Head 32:

- `g3.ams`: `47454e4f4d464c4501005e1a0000020001001c00000001000101000100000100`
- `g3.efm`: `47454e4f4d464c45010065350200020053020000000001000100000001000101`
- `g3.emf`: `223e3df633c7c4c23dc4c276c73c76c23e39c3763f31c53d763e31c376303d3d`
- `g3.igl`: `47454e4f4d464c450100885800000d0000000000010002000300040005000600`
- `g3.mul`: `47454e4f4d464c450100820c0300020001000800000001000101000100000100`
- `WeatherStates.g3ws`: `47454e4f4d464c45010083510000474557530200080000000100010100010000`

## 4. Структура блоков

Все многобайтные поля little-endian.

### 4.1 GENOMFLE header

На пяти файлах:

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 8 | bytes | `GENOMFLE` | B на 5/5 |
| 8 | 2 | U16 | wrap `1` | B |
| 10 | 4 | I32 | tableOff | B |
| 14 | | | payload до tableOff | см. ниже |
| tableOff | | | `DEADBEEF` + flag `1` + strings | B, leftover 0 |

| Файл | tableOff | table count |
|---|---:|---:|
| `g3.ams` | 6750 | 46 |
| `g3.efm` | 144741 | 2185 |
| `g3.igl` | 22664 | 1208 |
| `g3.mul` | 199810 | 210 |
| `WeatherStates.g3ws` | 20867 | 36 |

Таблица читается до EOF на 5/5. Property-object строки — U16 index в эту таблицу.

### 4.2 `g3.ams`

Offset 14: U16 `2`, U16 `1`, U32 `28`. Затем 28 объектов `gCAmbientSound`. Сразу после них U32 `24` и 24 объекта `gCAmbientEnvironment`. Walk доходит до tableOff 6750.

Каждый `gCAmbientSound`: objVersion 83, propSys 83, propsVer 30, classVersion 1, 9 свойств, span 157, leftover внутри объекта 0.

Свойства: `Climate`, `Environment`, `DayTime`, `Sample` `bCString`, `Volume` float, `MinDistance` float, `MaxDistance` float, `Weight` int, `Duration` long.

Каждый `gCAmbientEnvironment`: те же версии, 5 свойств, span 97. Свойства: `MinNumSounds`, `MaxNumSounds`, `MinSpawnDelay`, `MaxSpawnDelay`, `SpawnProbability`.

Первый sound sample: `bird12_04.wav`, Volume `0.2`, MinDistance `500`, MaxDistance `1000000`, Weight `1`, Duration `0`. Первый environment: MinNumSounds `1`, MaxNumSounds `4`, MinSpawnDelay `12`, MaxSpawnDelay `10`, SpawnProbability `1`.

Таблица содержит 23 уникальных `.wav`. Stem совпал с loose `.fsb` 23/23.

### 4.3 `g3.mul`

Offset 14: U16 `2`, U16 `1`, U32 `8`. Затем 8 `gCMusicTrigger`. Далее U16 `1`, U32 `62`, 62 `gCMusicFragment`. Далее U16 `1`, U32 `42`, 42 `gCMusicTransition`. Walk доходит до tableOff 199810.

`gCMusicTrigger`: 13 свойств, span 197, leftover 0. Поля: `ID`, `Location`, `Situation`, `DayTime`, `Variation`, `TransitionMode`, `Exit`, `Entrance`, `ConnectIn`, `ConnectOut`, `Transition`, `IsStopTrigger`, `DisableTriggers`.

`gCMusicFragment`: 11 свойств, span 364..10636. После classVersion остаётся nested payload 198..10470 байт. Nested начинается с U16 `1` + U32 count и содержит `count` объектов `gCMusicLink` без leftover. На 62/62 fragment nested walk дошёл до конца leftover. Link count min 2, max 109, sum 1852. `gCMusicLink`: `Offset`, `ConnectIn`, `ConnectOut`, `IsPriority`, `Type`.

`gCMusicTransition`: 15 свойств, span 232, leftover 0. Поля включают `Sample` `transition_00.wav` на первом объекте, fade/lead поля и `Duration`.

Таблица содержит 104 уникальных `.wav`. Stem совпал с loose music `.ogg` 103/104. Miss: `trelis_explore_night_01_new.wav`. Соседний loose/pak файл — `trelis_explore_night_01.ogg`.

### 4.4 `WeatherStates.g3ws`

Offset 14: magic `GEWS`, U16 `2`, U16 `8`, U16 `0`. Затем 8 объектов `eCWeatherStates`. Walk объектов заканчивается на 20228. До tableOff остаётся 639 байт RAW.

`eCWeatherStates`: objVersion 83, propSys 83, propsVer 30, classVersion 7, 13 свойств, span 1853..3429. После classVersion остаётся nested payload 1634..3210 байт, на первом проходе RAW.

Свойства: `ParticlesPerSecond`, `SpeedMinMax`, `Size`, `DirectionScale`, `CurrentTextureTile`, `SpawnPointDizzer`, `JitterPower`, `JitterSpeed`, `SplashDuration`, `SplashTextureTile`, `SplashSizeScale`, `LoopSample`, `LoopVolume`.

Три `LoopSample` ссылаются на table entries длины 260: prefix `rain_medium_01.ogg` / `wind_highplaces_01.ogg` / `wind_varant_01.ogg`, затем NUL и binary tail. Хвост на первом проходе RAW. Stem трёх prefix совпал с loose `.fsb` 3/3. Имена состояний в таблице: `Sunny`, `Rainy`, `Foggy`, `Sunny(Nordmar)`, `Snowy(Nordmar)`, `Snowstorm(Nordmar)`, `Sunny(Varant)`, `Sandstormy(Varant)`, плюс `Myrtana`, `Magic_HailStorm`, `Varant`, `Bakaresh`, `Nordmar`, `Cave`.

### 4.5 `g3.efm`

Offset 14: U16 `2`, U16 `595`, U32 `0`. U16 `595` совпал с числом effect records. Walk 595 records доходит до tableOff 144741. Unique effect names 595.

Первая запись: U16 `1`, U16 count, U16 name, затем `count` command objects. Последующие записи: U16 name, U16 `1`, U16 count, optional U16 `0`, затем `count` command objects. Optional zero пропускался, когда дальше шёл object header, следующее имя `eff_*` или count `0`. Поле `a`/`unk` на всех 595 записях равно `1`. Смысл optional zero и поля `1` — C.

Command count: 0×19, 1×401, 2×88, 3×38, 4×20, 5×7, 6×10, 7×3, 8×2, 9×2, 10×1, 13×1, 14×2, 33×1. Всего commands 1005: `gCEffectCommandPlaySound` 446, `gCEffectCommandSpawnEntity` 559.

`gCEffectCommandPlaySound`: 4 свойства `Volume`, `MinDistance`, `MaxDistance`, `TimeOffset`. После classVersion leftover = sample list: U32 count + `count` пар `(U16 string index, float weight)`. Разбор списка успешен на 446/446. Sample count min 0, max 18. Два PlaySound имеют count 0. Всего sample refs 1870, unique names 1555, все `.wav`/`.ogg`. Weight min 1.0, max 16.0, ровно `1.0` на 1828/1870.

`gCEffectCommandSpawnEntity`: 7 свойств, classVersion 1, leftover 0. Поля: `EntityIndex`, `TemplateEntity` `eCTemplateEntityProxy` size 23, `BoneName`, `CoordinateSystem`, `AutoKill`, `Offset` `bCRange3`, `TimeOffset`. Proxy payload на этом проходе не декодировался.

Таблица: 369 unique `.ogg` + 1188 unique `.wav` = 1557. Stem совпал с loose Sound/Music 1527/1557. 30 table names без loose stem. Из них 28 также встречаются в PlaySound leftover; два table-only miss: `eff_step_creature01_double_earth_01.wav`, `eff_step_creature01_sneak_earth_01.wav`. Эти 30 stem нет и в `Sound.pak`.

### 4.6 `g3.igl`

Offset 14: U32 `13`, затем 13 U16 indices `0..12`. Имена групп: `it_alchemy`, `it_armor`, `it_artefacts`, `it_documents`, `it_misc`, `it_perks`, `it_recipe`, `it_spells`, `it_weapons`, `hud_icons`, `hud_backgrounds`, `hud_maps`, `hud_slides`. Payload после offset 44 до tableOff на первом проходе RAW.

Таблица содержит пути `#G3:\Data\gui\icons\...`, `Data\gui\icons\...` и compiled `Data\gui\icons\compiled\/g3_hud_....dds`. Unique `.tga` leaves 1051, unique `.dds` leaves 116. Loose `D:\Data\Data\gui\icons\compiled` содержит 76 `.dds`; все 76 есть в `g3.igl`. 40 `.dds` из таблицы, включая `g3_epilog_00.dds` …, в loose GUI и в `gui.pak` нет. Loose `.tga` по этим 1051 leaf нет. Соседний текстовый `D:\Data\Data\IGL\hud_icons` 27752 байт начинается с `Path: Data\gui\icons\compiled\` и в этот паспорт как формат не входит.

### 4.7 `g3.emf`

185 байт, не `GENOMFLE`. Unique bytes 33. Частый байт `0x76` ×34, `0x3d` ×19. Constant XOR 0..255 не дал `GENOMFLE` и class names. zlib/raw/gzip не распаковались. Layout U.

Полный hex:

`223e3df633c7c4c23dc4c276c73c76c23e39c3763f31c53d763e31c376303d3dc4763dc43e31c4333d32f630c976132622047619c476c23e3d76c5c7c53dc4c276c9c7cd76c33d3d76c23e39c376c23dcec276c9c7cd76cf39c2c43dc3c376c539c3cdc33d76c73c76c631c2333e7613267601040f060476223e39c376c23dcec27639c376c7c43ac976cc39c339303a3d7639c4763331c33d76c73c76cdc431cdc23ec7c039c83d3276cdc33d76c73c7613267601040f0604`

## 5. String tables / remapping

Пять GENOMFLE файлов используют обычную таблицу `DEADBEEF`, flag 1, U16 length + Latin1. Property names, type names, class names и resource names ссылаются U16 index. `WeatherStates.g3ws` entries 20/25/28 — length 260, не plain text. `g3.igl` длинные path strings — plain text. Remapping между файлами не измерялся: у каждого файла своя таблица.

## 6. References / GUID

- `.ams` / `.efm` / `.mul` / `.g3ws` ссылаются на sound names, не на GUID.
- `.igl` ссылается на icon paths, не на GUID.
- `gCEffectCommandSpawnEntity.TemplateEntity` хранит 23-байтный `eCTemplateEntityProxy`. Decoder proxy здесь не включался.
- GUID в `g3.emf` не найден.

## 7. Decoder status

Отдельного Library reader в `GenomeWorldEditor.Vortice.Formats` и WPF нет. `SectorStamp.IsLibrary` проверяет путь игровой папки `D:\Gothic 3`, не эти файлы.

`WorldFile.Open` на loose и на decoded `Library.pak` entries:

| Файл | Результат |
|---|---|
| `g3.ams` | `node version not supported: 0x2` |
| `g3.efm` | `node version not supported: 0x2` |
| `g3.emf` | `old/unsupported format (need GENOMFLE)` |
| `g3.igl` | `node version not supported: 0xD` |
| `g3.mul` | `node version not supported: 0x2` |
| `WeatherStates.g3ws` | `node version not supported: 0x4547` |

`0x4547` — little-endian U16 первых двух байт `GE`. Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 341504 байт, SHA-256 `4861D7262AB9EB885817FF696252C61773B16979DB0587A4B900CBFC279B5B55`. Парсер не менялся.

## 8. Pak

`Library.pak` 79120 байт, SHA `2A56F90A9C4C0D86AACD520DC6A4241301F94A4CA08E6916851D5CF57DFA46C7`, LastWriteTime 15.12.2026 16:21:53. Entries 6. Hash decoded bytes совпал с loose 6/6. Compression: zlib 5, stored 1 (`g3.emf`). Encryption 0.

| Entry | Size | Packed | Comp |
|---|---:|---:|---:|
| `g3.ams` | 7498 | 924 | 2 |
| `g3.efm` | 217978 | 35816 | 2 |
| `g3.emf` | 185 | 185 | 0 |
| `g3.igl` | 101080 | 18972 | 2 |
| `g3.mul` | 203784 | 14862 | 2 |
| `WeatherStates.g3ws` | 22076 | 7361 | 2 |

Остальные просмотренные тома содержат 0 Library names: `gui.pak`, `Infos.pak`, `Infos.cpt`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Strings.pak`, `Speedtrees.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.pak33`, `.p00_33`, `.cp33`.

## 9. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose Library files | 6 |
| GENOMFLE wrap 1 / table to EOF | 5/5 |
| `g3.emf` GENOMFLE | 0 |
| `g3.ams` sounds 28 + env 24, walk to table | да |
| `g3.mul` 8 + 62 + 42, walk to table | да |
| `g3.mul` fragment nested `gCMusicLink` | 62/62 |
| `WeatherStates.g3ws` `GEWS` + 8 states | да |
| `g3.efm` 595 records, walk to table | да |
| `g3.efm` PlaySound sample list | 446/446 |
| `Library.pak` hash vs loose | 6/6 |
| `WorldFile.Open` Success | 0 |

## 10. Opaque / unknown

- Layout `g3.emf`.
- Nested payload `eCWeatherStates` после classVersion и 639 байт после 8 states.
- Binary tail трёх 260-byte weather strings.
- Nested payload `g3.igl` после 13 group indices.
- Смысл U16 `1` после version `2` в `.ams` / `.mul`, поля `1` в effect records и optional U16 `0`.
- Почему 19 effects имеют command count 0 и 2 PlaySound имеют sample count 0.
- Почему 30 `.efm` sound names и `trelis_explore_night_01_new.wav` не имеют loose stem.
- Почему 40 `.igl` compiled DDS отсутствуют в loose GUI / `gui.pak`.
- Runtime загрузка Library files.

## 11. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но Library cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, GENOMFLE/table census, object walk `.ams` / `.mul` / `.g3ws` / `.efm`, prefix `.igl`, hex `.emf`, stem pairing, `Library.pak` hash, listing остальных томов, `WorldFile.Open`. Writer нет. Round-trip не измерялся.

## 12. Open questions

- Должен ли Formats получить отдельные readers для `.ams` / `.efm` / `.igl` / `.mul` / `.g3ws`.
- Какой layout у `g3.emf`.
- Как декодировать nested weather / icon payload.
- Какой следующий leftover: `g3.gui.res` / `theme_g3.thm`.

## 13. История

- 2026-12-24: измерен loose `D:\Data\Data\Library`, retail `Library.pak` и отсутствие Formats reader; паспорт первого прохода. Парсер не менялся.
