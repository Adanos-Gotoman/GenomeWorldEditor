# OGG — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.ogg`. Паспорт `.xlip`: [../xlip/README.md](../xlip/README.md). Паспорт `.fsb`: [../fsb/README.md](../fsb/README.md). Соседние `.wav` / `.bik` заново не разбирались. Статус A не ставится: OGG не покрыт тестами.  
**Reader эталона:** отдельного OGG parser в Formats нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md).

## 1. Scope и варианты

`.ogg` — стандартный контейнер Ogg с codec Vorbis. Файл не имеет `GENOMFLE`. Это звук речи, музыки и, в retail `Sound.pak`, части SFX.

Локальный поиск 2026-12-23:

| Корень | `.ogg` |
|---|---:|
| `D:\Data\Data` | 24354 |
| `D:\Data` | 24354 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |

Все 24354 файла лежат под `D:\Data\Data`:

| Папка | Count |
|---|---:|
| `Speech_English\English_ogg` | 24250 |
| `Music\fragments` | 62 |
| `Music\transitions` | 42 |

Соседний `.xlip` 24250 в `Speech_English\English_LipSyncData` разобран отдельно: [../xlip/README.md](../xlip/README.md). Editor SFX `.fsb` 1878 в `D:\Data\Data\Sound` разобран отдельно: [../fsb/README.md](../fsb/README.md). Соседние `.bik` / `.wav` пропущены по указанию пользователя. Library разобран отдельно: [../library/README.md](../library/README.md). GUI разобран отдельно: [../gui/README.md](../gui/README.md). Loose `.ogg` в `Sound` нет: editor tree держит те же stem как `.fsb`.

На loose корпусе один контейнерный вариант: magic `OggS`, version 0, один logical bitstream, BOS на первой странице, ровно один EOS. Codec Vorbis на 24354/24354.

| Вариант | Count | Notes |
|---|---:|---|
| speech, channels 1, 44100 Hz, nominal 86000 | 24250 | vendor `20050304` ×24248; `20020717` ×2 |
| music, channels 2, nominal 256000 | 104 | 44100 Hz ×69, 48000 Hz ×35 |

Размеры loose: min 4790 (`Music/transitions/transition_29.ogg`), median 24887, max 9033748 (`Music/fragments/myrtana_explore_day_01.ogg`), sum 872945423. Speech: min 6343, median 24801, max 109552. Music: min 4790, median 1462617, max 9033748. Страниц: min 3, median 7, max 2123.

Уникальных SHA-256 loose: 24342. 12 duplicate groups, все пары speech, 24 файла. 12 файлов даты 2010-05-25 байт-в-байт совпали с другими speech stem.

Даты loose: speech 2006-08-15 ×23756, 2006-08-17 ×480, 2006-09-07 ×2, 2010-05-25 ×12. Music 2006-09-11 ×100, 2006-09-20 ×2, 2006-09-06 ×2.

Speech stem совпал с `.xlip` 24250/24250. Паспорт `.xlip`: [../xlip/README.md](../xlip/README.md).

## 2. Источники знаний

- локальное измерение 2026-12-23 loose tree и retail `Music.pak` / `Music.p00` / `Speech_English.pak` / `Speech_English.p00` / `Sound.pak`
- `G3PakArchive.Read` / `ReadEntry`
- `WorldFile.Open` отвергает `.ogg` как `old/unsupported format (need GENOMFLE)`
- retail `Engine.dll`: `.ogg` ×1, `.wav` ×2
- retail `Game.dll`: `.ogg` ×3, `.wav` ×12
- retail `Importer.dll`: `.xlip` ×1, `.wav` ×1
- retail `fmodex.dll`: `.ogg` ×1, `OggS` ×2, `vorbis` ×1, `Vorbis` ×1
- editor `D:\Data\Data\Engine.dll`: `.ogg` ×1, `.xlip` ×1, `.fsb` ×1, `.wav` ×2
- editor `Game.dll`: `.ogg` ×3, `.wav` ×12
- editor `Importer.dll`: `.xlip` ×1, `.wav` ×1
- editor `fmod.dll`: `OggS` ×2, `vorbis` ×35, `Vorbis` ×2, `.wav` ×6
- `D:\Data\Data\Genome.exe`: `.ogg` ASCII ×1 и UTF-16 ×4, `Vorbis` UTF-16 ×1
- `D:\Data\Data\Genome.pdb`: этих строк нет
- retail/editor `SharedBase.dll` и `GUI.dll`: `.ogg` нет

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена полей ниже — измеренные offset стандартного Ogg page и Vorbis identification/comment packet.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Music/transitions/transition_29.ogg` | 4790 | `251E760D7178ECA89FCA5C61220B328FAADE2CDAE8ECE714B6CA31FF1917A2CA` | min size, stereo 48000, 4 pages |
| `Music/fragments/myrtana_explore_day_01.ogg` | 9033748 | `5C8ED60F92C2AA611B7F981880CCCC0D85679B0CA6C18BE5511A360EDC5C9688` | max size, stereo 48000, 2123 pages |
| `Music/fragments/arena_explore_day_01.ogg` | 465926 | `838A82E3734A4B3BD227C7D67BD875BEB52C7770403268D66C48CFCB0A815732` | stereo 48000; `Music.pak` match |
| `Music/fragments/arena_fight_day_01.ogg` | 1462617 | `A0651B7A4380E0016643DD7654AEA90E65D71098A668E826717B7510188BB857` | stereo 44100; `Music.pak` match |
| `Music/fragments/thedig_explore_day_02.ogg` | 2327458 | `468AD6C79120CFB4FD065A0067273E9E07447EF1CA0701B9B07380BDCCEE158C` | `Music.p00` match |
| `Music/fragments/xardasindoor_explore_day_02.ogg` | 2450106 | `E66FD649AB1AA918A5A5F90A149E6970B87BE57DFB6D525E45C96AE052980765` | `Music.p00` match |
| `Speech_English/English_ogg/INFO_Player_PC_Hero_BPANKRATZ320060201133313_English.ogg` | 24887 | `94EC42143F80E2145BEDB1FB69E58DEA0494B1610E37D186B85FEE3056426EB2` | median size, mono 44100 |
| `Speech_English/English_ogg/SVM_Ass_Fat_Hectic_Aargh_01_English.ogg` | 6343 | `EB0EBD840EA3BA99FABAEA0CB180F5E54F7C3BAAD55C9ABE159701AD5EBFEE67` | speech min size |
| `Speech_English/English_ogg/SVM_Orc_Old_Insidious_Whisper_English.ogg` | 109552 | `F858973BAC888ACF2C844BA9602D3930955C46245BAD3C926E848C4122269FDF` | speech max size |
| `Speech_English/English_ogg/INFO_Ass_Warrior_Dumb_Masil_BPANKRATZ320060210144842_0_English.ogg` | 13082 | `61FC6F8560F3D946766A1DE4E4E8C5D10907426BB584CA6161B25D444B0EE9C5` | vendor `20020717`, comment `Sony Ogg Vorbis 1.0 Final` |
| `Speech_English/English_ogg/INFO_Player_PC_Hero_BPANKRATZ320060124135358_English.ogg` | 25255 | `3B050A99B20689EC851C64C62BFDCC9FA1847AAC9B1A157D18D7E01C087542C7` | второй файл vendor `20020717` |
| `Speech_English/English_ogg/SVM_Ass_Fat_Bearish_BadNews_English.ogg` | 23835 | `5508A17D81F9197FC78926B97333F9B3FFA02033007E5F9630484D743A536F45` | дата 2010-05-25; нет в `Speech_English.pak`; `p00` match |
| `Speech_English/English_ogg/INFO_Hum_Warrior_Bearish_Cobryn_BPANKRATZ320060316164037_0_English.ogg` | 34816 | `EBB7D00FCD110A0DE777EA2AF10994A538D381ED468101D29E527EA9612C3744` | `Speech_English.pak` match; `p00` 45524 другой hash |
| `GAME/Data/Speech_English.p00::English_ogg/INFO_Hum_Warrior_Bearish_Cobryn_BPANKRATZ320060316164037_0_English.ogg` | 45524 | `97945E7D186B388A21956414C1FC463959487BFD050D2E2D18E0B8ED68581EFB` | overlay DIFF vs loose/pak |
| `GAME/Data/Sound.pak::nosound.ogg` | 3699 | `BC57B23B0B518C3565899D70BADDA0D3EB769CA887E124AD7333CCC2D41B4300` | min `Sound.pak`, stereo 44100, EOS есть |
| `GAME/Data/Sound.pak::gui/GUI_SelChange.ogg` | 3895 | `8DD1A58908A4136955BEF59C6544E944D91AE804B1266AFD614FA1AAA5BABBE0` | mono 22050 |
| `GAME/Data/Sound.pak::creature/Goblin/sfx_creature_goblin_attack_01.ogg` | 12642 | `AE64DD702BF72121B9D7919870B3B6214945D19DF80F524965C1CF7F9CB3F39C` | EOS нет; vendor `20030909` |
| `GAME/Data/Sound.pak::environment/ambience/wood_eerie_01.ogg` | 1221993 | `6271E123CF451C0BC3FB77AA5EFA8EA9E183343F0C8553B34A036D81DCA68F22` | max `Sound.pak` |
| `GAME/Data/Sound.pak::environment/water/SFX_Env_Waterfal_Small_18.ogg` | 477921 | `92CD428DEABB9FA9AAF374C59A81FE8688BA8558F7F330B09E03ABD9136F3F13` | 12 Vorbis comments Community Patch |
| `GAME/Data/Music.pak::fragments/arena_explore_day_01.ogg` | 465926 | `838A82E3734A4B3BD227C7D67BD875BEB52C7770403268D66C48CFCB0A815732` | hash совпал с loose |
| `GAME/Data/Speech_English.pak::English_ogg/INFO_Player_PC_Hero_BPANKRATZ320060201133313_English.ogg` | 24887 | `94EC42143F80E2145BEDB1FB69E58DEA0494B1610E37D186B85FEE3056426EB2` | hash совпал с loose |

## 4. Структура блоков

Все многобайтные поля little-endian. Файл начинается сразу с Ogg page, без `GENOMFLE`.

### 4.1 Ogg page

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 4 | bytes | `OggS` | B на 24354/24354 loose |
| 4 | 1 | U8 | version `0` | B |
| 5 | 1 | U8 | flags: bit 0 continued, bit 1 BOS, bit 2 EOS | B |
| 6 | 8 | U64 | granule position | B bytes; last granule `0` на 0 loose файлах |
| 14 | 4 | U32 | serial | B; один serial на файл |
| 18 | 4 | U32 | page sequence, с `0` | B |
| 22 | 4 | U32 | CRC | B; 245552/245552 loose pages |
| 26 | 1 | U8 | segment count | B |
| 27 | n | U8[] | segment table | B |
| 27+n | sum | bytes | page body | B |

Первая страница loose: flags `2` (BOS) на 24354/24354. BOS count `1`, EOS count `1`, leftover `0`, sequence без дыр.

### 4.2 Vorbis packets

Первые три packet: identification `01 vorbis`, comment `03 vorbis`, setup `05 vorbis`. Identification packet size 30 на 24354/24354.

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 7 | bytes | `01 vorbis` | B |
| 7 | 4 | U32 | Vorbis version `0` | B |
| 11 | 1 | U8 | channels | B: speech 1, music 2 |
| 12 | 4 | U32 | sample rate | B |
| 16 | 4 | I32 | bitrate max | B: `0` ×24352, `-1` ×2 |
| 20 | 4 | I32 | bitrate nominal | B: speech 86000, music 256000 |
| 24 | 4 | I32 | bitrate min | B: `0` ×24352, `-1` ×2 |
| 28 | 1 | U8 | blocksize byte `184` | B bytes / C meaning |
| 29 | 1 | U8 | framing `1` | B |

Comment packet: vendor length, vendor, comment count, comments, framing `1`. На 24352 loose файлах vendor `Xiph.Org libVorbis I 20050304`, comments 0, packet size 45. На двух speech файлах vendor `Xiph.Org libVorbis I 20020717`, один comment `Sony Ogg Vorbis 1.0 Final`, packet size 74.

Audio packets после setup не декодировались. Count audio packets loose: min 14, median 207, max 18757.

## 5. String tables и remapping

Отдельной string table нет. Имя звука — имя файла.

Speech `.ogg` stem совпал с `.xlip` 24250/24250. Retail `Speech_English.pak` хранит пары `.ogg`+`.xlip`.

`Sound.pak` stem `.ogg`/`.wav` совпал с loose `.fsb` path 1880/1880. Unique FSB stem 1878: два stem существуют и как `.ogg`, и как `.wav`: `sfx_creature_shadowbeast_ambient_02`, `sfx_creature_shadowbeast_ambient_03`. Паспорт `.fsb`: [../fsb/README.md](../fsb/README.md).

## 6. References / GUID

GUID внутри `.ogg` нет. Файл — audio container, не property-object.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| Ogg page header / CRC / BOS / EOS | B | loose 24354/24354; `Sound.pak` EOS нет на 22 файлах |
| Vorbis ident channels / rate / nominal bitrate | B | loose 24354/24354 |
| vendor / comments | B | |
| blocksize byte `184` | B bytes / C meaning | |
| audio decode | U | Formats reader нет |
| last granule как duration | C | granule измерен, длительность не сверялась decoder |
| runtime выбор `.ogg` против `.fsb` | U | паспорт `.fsb` записал pairing, не runtime |

## 8. Текущий reader

Отдельного OGG parser в `GenomeWorldEditor.Vortice.Formats` нет. WPF audio preview для `.ogg` не найден.

`WorldFile.Open` на 24354/24354: `old/unsupported format (need GENOMFLE)`.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 340992 байт, SHA-256 `F0F051E92F69E894B79F7DD177C6D69FEC903D5362F149B36F8B5E27F0FB0A47`. Парсер не менялся.

## 9. Pak

`Music.pak` 186689536 байт, SHA `10135B1E639F7C1F34D763F08355050833A72CB724656A0318A9A432AC31FCA4`. Entries 102, все `.ogg`. Hash совпал с loose 102/102. Compression 0.

`Music.p00` 4778111 байт, SHA `4EBB91D2E2E64C0E0B9202D851AE8FB04F9B173D24D6573335054CDC402C0391`. Entries 2: `fragments/thedig_explore_day_02.ogg`, `fragments/xardasindoor_explore_day_02.ogg`. Hash совпал с loose 2/2. Вместе с `Music.pak` покрыты все 104 loose music файла.

`Speech_English.pak` 699535922 байт, SHA `1AA46964C5DB9C1317ABA500883D4466113D4125720B0B88A132E11D952192C3`. Entries 48476: `.ogg` 24238, `.xlip` 24238. Hash `.ogg` совпал с loose 24238/24238.

`Speech_English.p00` 600504 байт, SHA `734BACD07D895EB5620A9DF2253FD7D18310157C9CDF31BDA6FBDFDF1630DBC5`. Entries 28: `.ogg` 16, `.xlip` 12. 12 `.ogg` совпали с loose и отсутствуют в `Speech_English.pak`; это ровно 12 файлов даты 2010-05-25. 4 `.ogg` есть и в pak, и в p00: pak совпал с loose, p00 отличается размером и hash.

| Name | loose/pak size | loose/pak SHA-256 | p00 size | p00 SHA-256 |
|---|---:|---|---:|---|
| `INFO_Hum_Warrior_Bearish_Cobryn_BPANKRATZ320060316164037_0_English.ogg` | 34816 | `EBB7D00FCD110A0DE777EA2AF10994A538D381ED468101D29E527EA9612C3744` | 45524 | `97945E7D186B388A21956414C1FC463959487BFD050D2E2D18E0B8ED68581EFB` |
| `INFO_Hum_Warrior_Proud_Will_BPANKRATZ3621_English.ogg` | 26624 | `5CB86F9C7B3E21B865D9E5ADD2B0ACD7AE28E7F7D909C080774369AAD52EEF12` | 31963 | `BBCABE8DF0352A9FE281F0576A864C2936414116831AEC220E3C9EE13904E102` |
| `INFO_Player_PC_Hero_BPANKRATZ320060302122527_English.ogg` | 16384 | `0998342966A901DE5A075A55C5821A0DAEB1871B4FDB55832339DF76ACF242C4` | 19575 | `6D7178925DC34D3F6152374E125D6763822DA78FC5457B31CB763C85F8AB622E` |
| `INFO_Player_PC_Hero_BPANKRATZ320060328191239_English.ogg` | 14765 | `D37455629F3B9C33ECD24C3A89CEA9417F9F25972E3C6D5CDE03F20F56A6357B` | 16031 | `D926CC8D13726C603A82B0F96308BC3D1B768C2C2D69D973E1999A373406A44A` |

`Sound.pak` 86789425 байт, SHA `C4F8528B8C5E585A5A341C813E42A82DD95D55FFFB46745ECA2948A0B8E38EBE`. Entries 1880: `.ogg` 1611, `.wav` 269. Loose `.ogg`/`.wav` нет. Все 1611 `.ogg` начинаются с `OggS`, page walk до EOF, Vorbis ident/comment/setup на месте. EOS есть на 1589, нет на 22. Channels: 1 ×1472, 2 ×139. Rate: 44100 ×1595, 22050 ×16. Unique SHA 1581, duplicate groups 15. Размеры: min 3699 `nosound.ogg`, median 19252, max 1221993 `environment/ambience/wood_eerie_01.ogg`.

`Sound.pak` vendor: `20050304` ×1547, `20030909` ×22, `20070622` ×25, `20040629` ×16, `BS; Lancer(SSE) [20060331] (based on aoTuV b4b [20051117])` ×1 (`magic/sfx_magic_fireball_projectile_01.ogg`). Comments ненулевые на 23 файлах: 22 файла vendor `20030909` с `ENCODER=Ahead OGG encoder`, плюс `SFX_Env_Waterfal_Small_18.ogg` с 12 Community Patch tags. Все 22 файла без EOS совпали с vendor `20030909`.

`.ogg` folders в `Sound.pak`: creature 836, foley 423, environment 272, magic 56, inventory 14, gui 6, event 3, root `nosound.ogg` 1. `.wav` folders: foley 257, voice 10, creature 2. Все 269 `.wav` имеют `RIFF`/`WAVE`.

Остальные просмотренные тома содержат 0 `.ogg`: `gui.pak`, `Infos.pak`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Quests.pak`, `Strings.pak`, `Speedtrees.pak`, `Templates.pak`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledPhysic.pak`, `_compiledMesh.p00`, `Infos.cpt`, `Templates.cpt`, `Projects_compiled.pak33`, `.p00_33`, `.cp33`.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.ogg` | 24354 |
| `OggS` / version 0 / один serial / BOS 1 / EOS 1 | 24354/24354 |
| CRC pages | 245552/245552 |
| Vorbis ident 30 / comment / setup | 24354/24354 |
| GENOMFLE | 0 |
| speech mono 44100 / music stereo | 24250 / 104 |
| speech stem = `.xlip` stem | 24250/24250 |
| `WorldFile.Open` Success | 0 |
| `Music.pak`+`Music.p00` hash vs loose | 104/104 |
| `Speech_English.pak` hash vs loose | 24238/24238 |
| `Speech_English.p00` MATCH / DIFF | 12 / 4 |
| `Sound.pak` Vorbis walk | 1611/1611 |
| `Sound.pak` EOS отсутствует | 22 |

## 11. Opaque / unknown

- Audio packets после Vorbis setup не декодировались.
- Смысл last granule как длительности не сверялся независимым decoder.
- Почему 22 `Sound.pak` файла не имеют EOS flag.
- Почему 4 speech файла в `Speech_English.p00` отличаются от pak/loose.
- Runtime-выбор retail `.ogg` против editor `.fsb`.
- Содержимое соседнего `.wav` как отдельный паспорт. Паспорт `.fsb`: [../fsb/README.md](../fsb/README.md). Паспорт `.xlip`: [../xlip/README.md](../xlip/README.md).

## 12. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но OGG cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, Ogg page/CRC/Vorbis census, speech/xlip stem, hash `Music.pak` / `Music.p00` / `Speech_English.pak` / `Speech_English.p00`, `Sound.pak` Vorbis walk, `WorldFile.Open`. Writer нет. Round-trip не измерялся. Audio decode не гонялся.

## 13. Open questions

- Должен ли Formats получить отдельный OGG reader, или preview остаётся на внешнем decoder.
- Почему 22 retail SFX обрезаны без EOS.
- Какой вариант 4 speech overlay в `Speech_English.p00` использует runtime.
- Как editor/runtime резолвит SFX `.fsb` против retail `.ogg`/`.wav`. Паспорт `.fsb`: [../fsb/README.md](../fsb/README.md).

## 14. История

- 2026-12-23: измерен loose корпус `.ogg`, retail Music/Speech/Sound pak и отсутствие Formats reader; паспорт первого прохода. Парсер не менялся.
