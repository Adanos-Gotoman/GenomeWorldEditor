# FSB — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.fsb`. Соседний `.bik` заново не разбирался. Retail `.wav` измерен только как sibling в `Sound.pak`. Статус A не ставится: FSB не покрыт тестами.  
**Reader эталона:** отдельного FSB parser в Formats нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: retail SFX [../ogg/README.md](../ogg/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md).

## 1. Scope и варианты

`.fsb` — FMOD Sample Bank. Файл не имеет `GENOMFLE`. Это editor-форма SFX: loose дерево `D:\Data\Data\Sound` держит те же stem, которые retail `Sound.pak` хранит как `.ogg` / `.wav`.

Локальный поиск 2026-12-24:

| Корень | `.fsb` |
|---|---:|
| `D:\Data\Data` | 1878 |
| `D:\Data` | 1878 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |

Все 1878 файла лежат под `D:\Data\Data\Sound`. Loose `.ogg` / `.wav` в `Sound` нет. Unique stem 1878.

| Папка | Count |
|---|---:|
| `creature` | 836 |
| `foley` | 680 |
| `environment` | 272 |
| `magic` | 56 |
| `inventory` | 14 |
| `voice` | 10 |
| `gui` | 6 |
| `event` | 3 |
| root `nosound.fsb` | 1 |

Соседние `.bik` / `.wav` пропущены по указанию пользователя. Library разобран отдельно: [../library/README.md](../library/README.md). GUI разобран отдельно: [../gui/README.md](../gui/README.md). Следующий leftover: `IGL\hud_icons`.

На loose корпусе один контейнерный вариант: magic `FSB5`, version `1`, один sample, name table size `0`, mode `2`.

Размеры loose: min 1504 (`gui/GUI_SelChange.fsb`), median 87008 (`foley/ani/interact/sfx_ani_chest_open_04_A00.fsb` и `sfx_ani_chest_open_06_A00.fsb`), max 7262400 (`environment/ambience/wood_eerie_01.fsb`), sum 478821760. Размер = `96 + dataSize` на 1878/1878.

Уникальных SHA-256 loose: 1836. 25 duplicate groups, 67 файлов.

Даты loose: 2024-02-07 ×1878.

Channels: mono 1739, stereo 139. Rate: 44100 ×1862, 22050 ×16. Sample count: min 680, max 1873956 (`environment/creatures/small/birds/bird20_raw.fsb`). Duration `sampleCount / rate`: min 0.030839 с, max 42.493 с.

## 2. Источники знаний

- локальное измерение 2026-12-24 loose tree и retail `Sound.pak`
- `G3PakArchive.Read` / `ReadEntry`
- `WorldFile.Open` отвергает `.fsb` как `old/unsupported format (need GENOMFLE)`
- retail `Engine.dll`: `.fsb` ×0, `.ogg` ×1, `.wav` ×2
- retail `fmodex.dll`: `FSB5` ×1, `FSB4` ×1, `FSB3` ×1, `FMOD FSB Codec`
- editor `D:\Data\Data\Engine.dll`: `.fsb` ×1 рядом с `.ogg` / `.mp3` в строке `create sub sound instance for file: %s`
- editor `fmod.dll`: `FSB5` ×1, `FSB4` ×1, `FMOD FSB Codec`; `FSB3` нет
- retail/editor `Game.dll`, `Importer.dll`: `.wav` есть, `.fsb` нет
- `D:\Data\Data\Genome.pdb`: `.fsb` нет
- retail/editor `SharedBase.dll`, `GUI.dll`, `FileSystem.dll`, `Genome.exe`: `.fsb` нет

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена полей ниже — измеренные offset заголовка `FSB5` и packed sample header. Таблица frequency id сверена с rate sibling в `Sound.pak`.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Sound/gui/GUI_SelChange.fsb` | 1504 | `C778A2C7BC997429E0B4E0BEDF5420DA1900DBDA1D50A6AB7722BD76AA09A020` | min size, mono 22050, samples 680 |
| `Sound/gui/GUI_Open.fsb` | 19552 | `4A1DDDEEBEB429C22DD95C562BC199DA74D87BC7E2515AD0FEFAF37DF542707C` | mono 22050, samples 9707 |
| `Sound/foley/ani/interact/sfx_ani_chest_open_04_A00.fsb` | 87008 | `6BBDC391BF541381C6E02E556C08ED9E5392B6BB7FED239F953F031934B295DC` | median size, mono 44100, samples 43433 |
| `Sound/foley/ani/interact/sfx_ani_chest_open_06_A00.fsb` | 87008 | `6BBDC391BF541381C6E02E556C08ED9E5392B6BB7FED239F953F031934B295DC` | тот же hash, что median |
| `Sound/environment/ambience/wood_eerie_01.fsb` | 7262400 | `BA03F07A4B1F3BE8915DA5EDF9B1B0FCEA31F500C64FE2CD9217F8A1E2DDE936` | max size, stereo 44100, samples 1815554 |
| `Sound/nosound.fsb` | 176576 | `1F28024C300BACEDE80E4CC8C681C4DD8F9ED4DF1531E04E782F213B3B28C6B1` | root, stereo 44100, samples 44100 |
| `Sound/creature/shadowbeast/sfx_creature_shadowbeast_ambient_02.fsb` | 95360 | `3C16AFD667A4CD541B47210AEDFD7AF627E3D953DE55C45B91302F6FE4E8B257` | stem есть в `Sound.pak` и как `.ogg`, и как `.wav` |
| `Sound/creature/shadowbeast/sfx_creature_shadowbeast_ambient_03.fsb` | 162080 | `130C4868E58C6DEA5CA346B2D22E00A976EDF212C648DC0295E266CB6FB12F03` | второй dual stem |
| `Sound/magic/sfx_magic_light_cast_01.fsb` | 538720 | `9C5D20336A68D3318636772FD361AB53E11859D6ACFE5C3DBFAD8BF35BFD3578` | stereo 22050, samples 134636 |
| `Sound/environment/creatures/small/birds/bird20_raw.fsb` | 3748064 | `8BFA7C2BD3F4552F0D003DB4402701F170D37074D71B53D0E07F4E25EB7E7224` | max sample count 1873956 |
| `Sound/creature/Alligator/sfx_creature_alligator_ambient_02.fsb` | 154368 | `95868358891C0775EBBD4E5653FCF770727BF4A8B67FA35A30C7EC1A835CC9A8` | min zero-pad 32 |
| `Sound/creature/seagull/sfx_creature_seagull_ambient_01.fsb` | 202944 | `BF5B7C9D22EC8D698BC78F7A849A92B9C1EFEDB2C110F0D613827DF764D5B0DF` | max zero-pad 92 |
| `GAME/Data/Sound.pak::nosound.ogg` | 3699 | `BC57B23B0B518C3565899D70BADDA0D3EB769CA887E124AD7333CCC2D41B4300` | retail sibling, не `.fsb` |
| `GAME/Data/Sound.pak::creature/shadowbeast/sfx_creature_shadowbeast_ambient_02.wav` | | | WAV data совпал с prefix payload `.fsb` |

Min hex 96 байт `GUI_SelChange.fsb`:

`4653423501000000010000002400000000000000800500000200000000000000000000000000000000000000000000000000000000000000000000000a000000a00a000000000000000000000000000000000000000000000000000000000000`

## 4. Структура блоков

Все многобайтные поля little-endian.

### 4.1 FSB5 header

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 4 | bytes | `FSB5` | B на 1878/1878 |
| 4 | 4 | U32 | version `1` | B |
| 8 | 4 | U32 | sample count `1` | B |
| 12 | 4 | U32 | sample header size `36` | B |
| 16 | 4 | U32 | name table size `0` | B |
| 20 | 4 | U32 | data size | B |
| 24 | 4 | U32 | mode `2` | B bytes / C codec name |
| 28 | 8 | bytes | нули | B |
| 36 | 16 | bytes | нули | B bytes / C meaning |
| 52 | 8 | bytes | нули | B |
| 60 | 36 | sample | packed header + 28 нулей | B |
| 96 | dataSize | bytes | sample payload | B |

`60 + 36 + 0 + dataSize = file size` на 1878/1878. Name table отсутствует. Имя звука — имя файла.

### 4.2 Packed sample header

8 байт little-endian U64 на offset 60:

| Bits | Поле | Status |
|---|---|---|
| 0 | extra flag `0` | B |
| 1..4 | frequency id | B: `8` ×1862, `5` ×16 |
| 5 | stereo flag | B: `0` mono 1739, `1` stereo 139 |
| 6..33 | data offset `0` | B |
| 34..63 | sample count | B |

Frequency id `5` совпал с rate 22050, id `8` совпал с rate 44100 на 1880/1880 sibling entries `Sound.pak`. Других frequency id на корпусе нет.

После 8 байт идут 28 нулевых байт. Extra chunks нет на 1878/1878.

### 4.3 Payload

Payload начинается с offset 96. Длина `sampleCount * channels * 2` байт, затем zero-pad. Pad min 32, max 92. Байты pad = `00` на 1878/1878.

На 269 stem, которые в `Sound.pak` лежат как `.wav`, data chunk WAV совпал с prefix payload `.fsb` 269/269. Все 269 `.wav` — RIFF/WAVE, mono, 44100 Hz, 16 bit. WAV data короче FSB data на 32..62 байт; хвост FSB — нули.

Mode `2` на корпусе согласуется с 16-bit PCM: frame size `channels * 2`, WAV bits 16, byte match на WAV stem. Независимый decode OGG sibling в PCM не гонялся.

## 5. String tables и remapping

Name table size `0` на 1878/1878. Remapping нет.

`Sound.pak` stem `.ogg`/`.wav` совпал с loose `.fsb` path 1880/1880. Unique pak stem 1878. Два stem существуют и как `.ogg`, и как `.wav`: `creature/shadowbeast/sfx_creature_shadowbeast_ambient_02`, `creature/shadowbeast/sfx_creature_shadowbeast_ambient_03`. Channels и rate `.fsb` совпали с sibling 1880/1880. Duration `.fsb` (`sampleCount / rate`) совпала с OGG last granule / rate и с WAV data frames 1880/1880.

## 6. References / GUID

GUID внутри `.fsb` нет. Связь с retail SFX — одинаковый relative stem.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| `FSB5` / version 1 / one sample | B | 1878/1878 |
| header size fields / data size | B | size = `96 + dataSize` |
| mode `2` | B bytes / C codec | WAV siblings 16-bit PCM |
| packed freq / channels / sample count | B | сверено с `Sound.pak` |
| name table empty | B | |
| zero pad after PCM frames | B | 32..92 байт |
| hash field zeros | B bytes / C meaning | |
| runtime playback | U | Formats reader нет |

## 8. Текущий reader

Отдельного FSB parser в `GenomeWorldEditor.Vortice.Formats` нет. WPF audio preview для `.fsb` не найден.

`WorldFile.Open` на 1878/1878: `old/unsupported format (need GENOMFLE)`.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 340992 байт, SHA-256 `15F734C804499B2C63A789A7CA1C7CEB86E167572496FFFC177BD8701267FC7C`. Парсер не менялся.

## 9. Pak

`Sound.pak` 86789425 байт, SHA `C4F8528B8C5E585A5A341C813E42A82DD95D55FFFB46745ECA2948A0B8E38EBE`. Entries 1880: `.ogg` 1611, `.wav` 269, `.fsb` 0. Compression 0 на 1880/1880. Loose `.fsb` в retail Data нет. Stem match 1880/1880.

`.ogg` folders: creature 836, foley 423, environment 272, magic 56, inventory 14, gui 6, event 3, root `nosound.ogg` 1. `.wav` folders: foley 257, voice 10, creature 2.

Остальные просмотренные тома содержат 0 `.fsb`: `gui.pak`, `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Speech_English.pak`, `Speech_English.p00`, `Strings.pak`, `Speedtrees.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.pak33`, `.p00_33`, `.cp33`.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.fsb` | 1878 |
| `FSB5` / version 1 / samples 1 / shdr 36 / names 0 / mode 2 | 1878/1878 |
| size = `96 + dataSize` | 1878/1878 |
| extra flag 0 / data offset 0 / 28 нулей после packed header | 1878/1878 |
| header hash/zero/dummy поля нули | 1878/1878 |
| payload pad нули | 1878/1878 |
| GENOMFLE | 0 |
| stem = `Sound.pak` stem | 1880/1880 entries, 1878 unique |
| channels / rate vs `Sound.pak` | 1880/1880 |
| duration vs OGG granule / WAV frames | 1880/1880 |
| WAV data = FSB payload prefix | 269/269 |
| `WorldFile.Open` Success | 0 |
| `Sound.pak` `.fsb` | 0 |

## 11. Opaque / unknown

- Смысл нулевого 16-byte поля на offset 36.
- Имя codec для mode `2` не бралось из FMOD headers; на корпусе оно согласуется с PCM16.
- Байты OGG sibling не декодировались в PCM для сравнения с payload.
- Почему pad всегда 32..92 нулевых байт.
- Почему два shadowbeast stem лежат в pak и как `.ogg`, и как `.wav`.
- Runtime-выбор editor `.fsb` против retail `.ogg`/`.wav`.
- Содержимое соседнего `.bik`.

## 12. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но FSB cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, FSB5 census, stem/channel/rate/duration против `Sound.pak`, WAV data compare, listing остальных томов, `WorldFile.Open`. Writer нет. Round-trip не измерялся. Audio playback не гонялся.

## 13. Open questions

- Должен ли Formats получить отдельный FSB reader, или preview остаётся на внешнем decoder.
- Как editor/runtime резолвит SFX `.fsb` против retail `.ogg`/`.wav`.
- Нужен ли отдельный паспорт pak-only `.wav`.
- Какой следующий leftover: `IGL\hud_icons`.

## 14. История

- 2026-12-24: измерен loose корпус `.fsb`, pairing с retail `Sound.pak` и отсутствие Formats reader; паспорт первого прохода. Парсер не менялся.
