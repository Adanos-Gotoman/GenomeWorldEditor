# XLIP — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.xlip`. Соседние `.ogg` / `.fsb` разобраны отдельно. `.wav` / `.bik` заново не разбирались. Статус A не ставится: XLIP не покрыт тестами.  
**Reader эталона:** отдельного XLIP parser в Formats нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: речь [../ogg/README.md](../ogg/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md).

## 1. Scope и варианты

`.xlip` — GENOMFLE lipsync. Файл не является property-object и не является Ogg. Это таблица viseme-ключей, парная к speech `.ogg`.

Локальный поиск 2026-12-24:

| Корень | `.xlip` |
|---|---:|
| `D:\Data\Data` | 24250 |
| `D:\Data` | 24250 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |

Все 24250 файла лежат в `D:\Data\Data\Speech_English\English_LipSyncData`. Stem совпал с speech `.ogg` 24250/24250.

Соседний `.fsb` 1878 в `D:\Data\Data\Sound` разобран отдельно: [../fsb/README.md](../fsb/README.md). Соседние `.bik` / `.wav` пропущены по указанию пользователя. Library разобран отдельно: [../library/README.md](../library/README.md). GUI разобран отдельно: [../gui/README.md](../gui/README.md).

На loose корпусе один контейнерный вариант: `GENOMFLE`, wrap `1`, U16 `1` на offset 14, U32 count на offset 16, затем `count` записей по 8 байт, затем пустая таблица строк.

Размеры loose: min 37 (`INFO_Ass_Fat_Hectic_Felipe_SKALVERAM320060123174545_2_English.xlip`), median 221 (`SVM_Hum_Old_Weird_SmalltalkRefuse_English.xlip`), max 949 (`SVM_Gorn_Teach_Crossbow_2_02_English.xlip`), sum 6075282. Count: min 1, median 24, max 115. Размер = `29 + count*8` на 24250/24250.

Уникальных SHA-256 loose: 24070. 128 duplicate groups, 308 файлов.

Даты loose: 2006-08-28 ×24238, 2010-05-25 ×12. 12 файлов даты 2010-05-25 — те же SVM stem, которых нет в `Speech_English.pak` как `.ogg`.

## 2. Источники знаний

- локальное измерение 2026-12-24 loose tree и retail `Speech_English.pak` / `Speech_English.p00`
- `G3PakArchive.Read` / `ReadEntry`
- `WorldFile.Open` отвергает `.xlip` как `node version not supported: 0x1`
- retail `Engine.dll`: `.xlip` ×0, `LipSync` ×21, `eCVisualAnimationLipSync` ×20
- retail `Importer.dll`: `.xlip` ×1, `LipSync` ×15, `lipsync` ×10, `iCResourceCompiler::CompileLipSync` ×7, `sapi_textless_lipsync` ×1, `sapi_textbased_lipsync` ×1
- editor `D:\Data\Data\Engine.dll`: `.xlip` ×1, `LipSync` ×27, `eCacheInLipSyncFilesTask` ×1, `Can't play lipsync animation` ×2
- editor `Importer.dll`: `.xlip` ×1, `LipSync` ×5, `iCResourceCompiler::CompileLipSync` ×1
- `D:\Data\Data\Genome.pdb`: `LipSync` ×120, `eCVisualAnimationLipSync` ×111, `eCacheInLipSyncFilesTask` ×2, `eEMotionType_LipSync` ×1, `ge_visualanimation_lipsync.h` ×2
- retail/editor `Game.dll`, `SharedBase.dll`, `GUI.dll`, `fmodex.dll` / `fmod.dll`, `Genome.exe`: `.xlip` нет

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена viseme ID не назначались.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Speech_English/English_LipSyncData/INFO_Ass_Fat_Hectic_Felipe_SKALVERAM320060123174545_2_English.xlip` | 37 | `39CC0152EC470F7269E8C4A5FDB09777655C6F09B96B838039473CB71F0B4094` | min size, count 1, запись `(0.0, 1)` |
| `Speech_English/English_LipSyncData/SVM_Hum_Old_Weird_SmalltalkRefuse_English.xlip` | 221 | `8792512F7F00B62C7222319EC143395ACE8662C71427F41CA043CE42CE740DDE` | median size, count 24, first `(0.0, 7)`, last `(2.304, 1)` |
| `Speech_English/English_LipSyncData/SVM_Gorn_Teach_Crossbow_2_02_English.xlip` | 949 | `FE0BF463EBBDC19714BAB77A31B24D96AC94153A0B5E244C766E2F66D1461C3F` | max size, count 115, first `(0.0, 11)`, last `(8.909, 1)` |
| `Speech_English/English_LipSyncData/INFO_Ass_Elite_Hard_Bandaro_BPANKRATZ320060426162052_0_English.xlip` | 309 | `6B530636A326DD01FEAE044231AA664816AA4E6C13228600B497175F3D08272C` | count 35; `Speech_English.pak` match |
| `Speech_English/English_LipSyncData/INFO_Player_PC_Hero_BPANKRATZ320060201133313_English.xlip` | 213 | `0D54105FA7E587E2CED0CAE815B221911CE6C15F815D4E08D418AA128D4CCD80` | sibling median speech `.ogg`, count 23 |
| `Speech_English/English_LipSyncData/SVM_Ass_Fat_Bearish_BadNews_English.xlip` | 101 | `000150C3BA94E4AC3AC011F53CAFC528F301BF5C4E250F100E4C464819D31371` | дата 2010-05-25; `Speech_English.p00` match |
| `Speech_English/English_LipSyncData/INFO_Ass_Warrior_Dumb_Masil_BPANKRATZ320060210144842_0_English.xlip` | 125 | `8F88D2BE55F0EB6DC26D5FECD40A1D5FE005B3087584391DDBEA4508449E1134` | sibling Sony Vorbis `.ogg`, count 12 |
| `Speech_English/English_LipSyncData/INFO_Player_PC_Hero_BPANKRATZ320060124135358_English.xlip` | 309 | `B2972B032D903E86C2123D3278A232E7EA6DDD533D259F58BFD0E52096DED364` | last time 2.623 > OGG duration 1.992 |
| `Speech_English/English_LipSyncData/INFO_Player_PC_Hero_SKALVERAM320060214145625_1_English.xlip` | 61 | `B7869D76B87EBD08410619E64D59B166B3C6056F1ED551C782CB53B3518DC5C2` | last time 0.568 > OGG duration 0.396 |
| `GAME/Data/Speech_English.pak::English_LipSyncData/INFO_Ass_Elite_Hard_Bandaro_BPANKRATZ320060426162052_0_English.xlip` | 309 | `6B530636A326DD01FEAE044231AA664816AA4E6C13228600B497175F3D08272C` | hash совпал с loose |
| `GAME/Data/Speech_English.p00::English_LipSyncData/SVM_Ass_Fat_Bearish_BadNews_English.xlip` | 101 | `000150C3BA94E4AC3AC011F53CAFC528F301BF5C4E250F100E4C464819D31371` | hash совпал с loose |

12 файлов даты 2010-05-25:

| Name | Size | SHA-256 | Count |
|---|---:|---|---:|
| `SVM_Ass_Fat_Bearish_BadNews_English.xlip` | 101 | `000150C3BA94E4AC3AC011F53CAFC528F301BF5C4E250F100E4C464819D31371` | 9 |
| `SVM_Ass_Fat_Bearish_FirstEnclaveCrime_English.xlip` | 221 | `1F1EE36CDEFB4A58BD0B345A696E7B22A09D5AAC728E36712E019FC7BBE35C93` | 24 |
| `SVM_Ass_Fat_Bearish_KillAllSuspectsNow_English.xlip` | 461 | `1269A22BDB5EB23FECF22E4A3B891514353F161647EDB456BF98B7358DA87F79` | 54 |
| `SVM_Ass_Fat_Bearish_SecondEnclaveCrime_English.xlip` | 349 | `8BF7D01019E08ED20E31DAE74A094768C51E831E5529777B4D0E247968F8C6BD` | 40 |
| `SVM_Ass_Fat_Bearish_WillKillAllSuspects_English.xlip` | 517 | `E2E0C5F6D9494ACD6E32AF32A7FDFD74C3CCEEDB473BEA736FB9C632EAA48BC2` | 61 |
| `SVM_Ass_Fat_Bearish_WillKillSuspect_English.xlip` | 373 | `962E9B359641F4A5EAE54C48D6C7D73BB0F1D0E73EAE69808D694AEEAE4EF908` | 43 |
| `SVM_Ass_Fat_Bearish_WillTakeNoMoreRisks_English.xlip` | 293 | `F2CE30E8F0B6A60AF899BC068A01152726A1986612B0FF32D367B2452404F3EB` | 33 |
| `SVM_Ass_Fat_Bearish_YouKnowTheAnswer_English.xlip` | 317 | `54AE30D303DDEA53867B540138B23EB976C6516893982D698C3A3153941BB40E` | 36 |
| `SVM_Ass_Old_Wise_NoFriendOfEnclave_English.xlip` | 245 | `DD19B5183616E02B6040F813AC9DB62D41086CF24AF101A71E7E82FDED9D2BBF` | 27 |
| `SVM_Hum_Warrior_Clear_AdanosTeacher_00_English.xlip` | 325 | `7BD8C07D8526EBC290CDDABAA33D564F754BB92D2028ADD805D9B3D644A28D36` | 37 |
| `SVM_Hum_Warrior_Clear_AdanosTeacher_01_English.xlip` | 693 | `339F9B466DBD3EFDF4794AA2240558BA4BB1EC59A58CE3983C666533AEEA3173` | 83 |
| `SVM_Hum_Warrior_Clear_AdanosTeacher_02_English.xlip` | 493 | `C2B6424B7F1F4EB4304CA0F4BCCDF724FB0456F1D86071671BBDE78D9203F5CA` | 58 |

## 4. Структура блоков

Все многобайтные поля little-endian.

### 4.1 GENOMFLE header

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 8 | bytes | `GENOMFLE` | B на 24250/24250 |
| 8 | 2 | U16 | wrap version `1` | B |
| 10 | 4 | I32 | tableOff = `20 + count*8` | B |
| 14 | 2 | U16 | `1` | B bytes / C meaning |
| 16 | 4 | U32 | count записей | B |
| 20 | count*8 | records | viseme keys | B |

Min файл 37 байт: `GENOMFLE`, wrap `1`, tableOff `28`, U16 `1`, count `1`, запись `(0.0, 1)`, таблица `DEADBEEF` / flag `1` / count `0`.

### 4.2 Record

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 4 | float32 | time | B |
| 4 | 4 | U32 | viseme ID | B bytes / U names |

Первое time = `0.0` на 24250/24250. Times строго возрастают на 24250/24250. Равных соседних time 0. Отрицательных time 0. Time min `0.0`, max `10.892999649047852`.

Viseme ID на корпусе только `1..13`. Последний viseme = `1` на 24250/24250. Первый viseme варьируется.

| ID | Count | First-record count |
|---:|---:|---:|
| 1 | 135882 | 2712 |
| 2 | 20405 | 459 |
| 3 | 7044 | 335 |
| 4 | 37673 | 1878 |
| 5 | 36068 | 2069 |
| 6 | 38797 | 919 |
| 7 | 132591 | 6280 |
| 8 | 35869 | 115 |
| 9 | 34751 | 2169 |
| 10 | 26852 | 927 |
| 11 | 131734 | 6036 |
| 12 | 22344 | 293 |
| 13 | 11494 | 58 |

Имена viseme не назначались.

### 4.3 String table

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| tableOff | 4 | bytes | `DEADBEEF` (`EF BE AD DE`) | B |
| tableOff+4 | 1 | U8 | flag `1` | B |
| tableOff+5 | 4 | I32 | string count `0` | B |
| tableOff+9 | 0 | | EOF | B |

Таблица пустая на 24250/24250. Имя lipsync — имя файла.

## 5. String tables и remapping

Таблица строк есть, но на корпусе всегда пустая. Remapping нет.

Speech `.xlip` stem совпал с `.ogg` 24250/24250. Retail `Speech_English.pak` хранит пары `.ogg`+`.xlip`.

## 6. References / GUID

GUID внутри `.xlip` нет. Связь с речью — одинаковый stem файла.

Last time `<=` длительности sibling `.ogg` (last granule / sample rate) на 24248/24250. Два файла, где last time больше длительности:

| Name | last time | OGG duration | delta |
|---|---:|---:|---:|
| `INFO_Player_PC_Hero_BPANKRATZ320060124135358_English.xlip` | 2.623 | 1.992 | -0.631 |
| `INFO_Player_PC_Hero_SKALVERAM320060214145625_1_English.xlip` | 0.568 | 0.396 | -0.172 |

Первый outlier — sibling второго speech `.ogg` с vendor `20020717`. Delta duration-last: min -0.631, median 0.041, max 7.743. `|delta| <= 0.05`: 22115. `delta > 0.05`: 2133.

Длительность OGG здесь взята из last granule / rate, без независимого decoder.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| GENOMFLE / wrap 1 / tableOff | B | 24250/24250 |
| U16 `1` на offset 14 | B bytes / C meaning | |
| count / 8-byte records | B | |
| time float32, строго возрастает, first `0.0` | B | |
| viseme U32 `1..13`, last всегда `1` | B bytes / U names | |
| пустая string table | B | |
| last time vs OGG duration | C | 2 outlier |
| viseme names / runtime playback | U | Formats reader нет |

## 8. Текущий reader

Отдельного XLIP parser в `GenomeWorldEditor.Vortice.Formats` нет. WPF preview для `.xlip` не найден.

`WorldFile.Open` на 24250/24250: `node version not supported: 0x1`. Файл проходит проверку `GENOMFLE` и пустую таблицу, затем падает на U16 `1` вместо node version `0x53`.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 303104 байт, SHA-256 `5279A9DB03DAE81610FA3F3AC5D4EBB4116FC75EF9B405B893D1973789A76F6A`. Парсер не менялся.

## 9. Pak

`Speech_English.pak` 699535922 байт, SHA `1AA46964C5DB9C1317ABA500883D4466113D4125720B0B88A132E11D952192C3`. Entries 48476: `.ogg` 24238, `.xlip` 24238. Hash `.xlip` совпал с loose 24238/24238. Compression 0.

`Speech_English.p00` 600504 байт, SHA `734BACD07D895EB5620A9DF2253FD7D18310157C9CDF31BDA6FBDFDF1630DBC5`. Entries 28: `.ogg` 16, `.xlip` 12. Все 12 `.xlip` совпали с loose и отсутствуют в `Speech_English.pak`; это ровно 12 файлов даты 2010-05-25. Overlap p00/pak по `.xlip`: 0. Четыре speech `.ogg`, которые есть и в pak, и в p00, не имеют `.xlip` overlay в p00.

Остальные просмотренные тома содержат 0 `.xlip`: `gui.pak`, `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Strings.pak`, `Speedtrees.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.pak33`, `.p00_33`, `.cp33`.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.xlip` | 24250 |
| `GENOMFLE` / wrap 1 / offset 14 = 1 | 24250/24250 |
| tableOff = `20 + count*8` | 24250/24250 |
| size = `29 + count*8` | 24250/24250 |
| empty `DEADBEEF` table, flag 1, count 0, EOF | 24250/24250 |
| first time `0.0` / times strictly increasing | 24250/24250 |
| viseme ID `1..13` / last viseme `1` | 24250/24250 |
| speech stem = `.ogg` stem | 24250/24250 |
| last time `<=` OGG duration | 24248/24250 |
| `WorldFile.Open` Success | 0 |
| `Speech_English.pak` hash vs loose | 24238/24238 |
| `Speech_English.p00` hash vs loose | 12/12 |

## 11. Opaque / unknown

- Смысл U16 `1` на offset 14.
- Имена viseme ID `1..13`.
- Почему last viseme всегда `1`.
- Почему 2 файла имеют last time больше длительности sibling `.ogg`.
- Почему 2133 файла заканчиваются более чем за 0.05 с до конца `.ogg`.
- Runtime playback и связь с `eCVisualAnimationLipSync`.
- Содержимое соседних `.wav` / `.bik`. Паспорт `.fsb`: [../fsb/README.md](../fsb/README.md).

## 12. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но XLIP cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, GENOMFLE/table/record census, speech stem, duration compare, hash `Speech_English.pak` / `Speech_English.p00`, listing остальных томов, `WorldFile.Open`. Writer нет. Round-trip не измерялся.

## 13. Open questions

- Должен ли Formats получить отдельный XLIP reader.
- Какие viseme соответствуют ID `1..13`.
- Как runtime выбирает `.xlip` рядом с speech `.ogg`.
- Почему два lipsync файла длиннее своего `.ogg`.

## 14. История

- 2026-12-24: измерен loose корпус `.xlip`, retail Speech pak/p00 и отсутствие Formats reader; паспорт первого прохода. Парсер не менялся.
