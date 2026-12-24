# INI — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода папки `Ini`. Это набор текстовых конфигов, не один бинарный формат. Два `*_local.wrldatasc` уже описаны в паспорте WRL и заново не разбирались. Статус A не ставится: INI cases не покрыты тестами.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: WRL [../wrl/README.md](../wrl/README.md), `.info` / `.quest` [../info/README.md](../info/README.md) / [../quest/README.md](../quest/README.md), `stringtable.ini` [../stringtable-ini/README.md](../stringtable-ini/README.md), pak census [../pak/README.md](../pak/README.md), ShaderCache list [../shadercache/README.md](../shadercache/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope и варианты

Папка `Ini` хранит runtime и editor конфиги. Обёртки `GENOMFLE` на измеренных файлах нет. Расширение `.ini` само по себе не задаёт одну раскладку: рядом лежат секционный INI, список `.bik` и generated readme.

Локальный поиск 2026-12-24:

| Корень | Что найдено |
|---|---|
| `D:\Data\Data\Ini` | 23 файла |
| `D:\Gothic 3\Ini` | 9 файлов |
| `D:\Gothic 3\Data\Ini` | каталога нет |
| `D:\GWE` | 0 |
| `C:\Users\Adanos Gotoman\Documents\gothic3\UserOptions.ini` | соседний runtime файл, 4605 |
| `D:\Gothic 3\goglog.ini` / `unins000.ini` / `goggame-galaxyFileList.ini` | GOG/installer, в этот паспорт не входят |

Пропущенные по указанию пользователя leftover: `.bik`, `.wav`, `IGL\hud_icons`, `Strings\SVMAdmin.dat`, `Strings\TeacherSVMs.dat`, `Strings\SVMTable.ini`, `Fonts\*.ttf`, `LogicalEditor\Presets`. Соседние `Strings\stringtable.ini` и `_compiledMaterial\_ShaderCacheMaterialList.ini` в этот паспорт не входят.

Два файла `Ini\G3_StartUp_local.wrldatasc` 67 и `Ini\G3_World_01_local.wrldatasc` 18547 уже в [../wrl/README.md](../wrl/README.md). Здесь только ссылка.

## 2. Источники знаний

- retail `Engine.dll`: `ge3.ini`, `ge3local.ini`, `mountlist.ini`, `controls.ini`, `events.ini`, `imagequality.ini`, `logo.ini`, `keyboard_and_console.txt`, `UserOptions.ini`, `local configfile`
- editor `Engine.dll`: те же имена кроме `UserOptions.ini`
- retail/editor `Game.dll`: `ge3.ini`, `log.ini`, `UserOptions.ini`
- retail `Gothic3.exe`: `ge3.ini`, `Ini\`
- `Genome.exe`: `genome.ini`, `GenomeLocal.ini` UTF-16, `editor_inserttypes.ini`, `InsertAdmin.ini`, `TemplateAdmin.ini`, `SCM.ini`, `Ini/`
- `Genome.pdb`, `SharedBase.dll`, `GUI.dll`, `GFC.dll`, `Importer.dll`, `FileSystem.dll`, `Dialogs.dll`: этих needles нет
- `Lastlog_GE3.log` 2026-12-22 23:15:33: `can't open local configfile ge3local.ini, using master config values`; `mounted 'Data/Projects' -> 'Data/Projects_compiled'`
- `WorldFile.Open` читает `.lrentdat` / `.node`
- локальное измерение 2026-12-24

Наличие ASCII в DLL — наличие строк, не разбор кода. Лог 2026-12-22 монтирует `Data/Projects_compiled`. Текущий игровой `mountlist.ini` держит другую активную строку `Data/Projects`.

## 3. Локальные образцы

Editor `D:\Data\Data\Ini`:

| Relative path | Size | SHA-256 | Encoding | Результат |
|---|---:|---|---|---|
| `Ini/compilation.ini` | 10851 | `36D8166D138DA93992E1ED3900D8E3E21FF92108CE12DD049D3BDE649F783865` | UTF-8 | `[ExcludeSectors]` + `[PackFilePathes]` |
| `Ini/controls.ini` | 183847 | `974D0318B1663BE55B7E00D8911F02652E86AD772EABA956E409B8C45190DDAB` | UTF-8 | MATCH с игрой |
| `Ini/debug.ini` | 41054 | `B439A9681F5214B95DBAC3FF1CCB953EEF81586D4D816B05A79439FA93DB418F` | UTF-8 | MATCH с игрой |
| `Ini/editor_inserttypes.ini` | 7150 | `E58C8C454060E25B83E2D52C30DFC8FCA96025677FA98EF77607C166AFB62704` | UTF-8 | 12 `InsertType.*` |
| `Ini/events.ini` | 66943 | `7C36198E5D535A5FC8FFC0F0C0BA2BD6D78B89809032F10034C33E9902970A8D` | cp1251 | MATCH с игрой |
| `Ini/G3_StartUp_local.wrldatasc` | 67 | `DDFC9AF13CD4BF9296EF4208864BAAC20B25E3B55E0043341CA481577002A990` | UTF-8 | WRL, `[Sector.List]` |
| `Ini/G3_World_01_local.ini` | 176 | `6015709E7F7C3B0BDBC1274CB5DBCE03CB466E5E42C22A10CE51ABE8BCA1E00F` | UTF-8 | `[LocalConfig]` |
| `Ini/G3_World_01_local.wrldatasc` | 18547 | `8809D219627B1AA8BB70F5DB26976FD4FA455B591BBA7E016A948D0B39CA4F7E` | UTF-8 | WRL, 446 `true` |
| `Ini/ge3.ini` | 12406 | `C35A8CF4C569157893A778E13FF10A989BBEEE388CD49C2ECC72F56F3ADC8D94` | cp1251 | равен `genome.ini` |
| `Ini/ge3local.ini` | 139 | `386DD87057D7CA3E0392F807AD848DCF03657EA29BFC5A23F21716E46AB7839B` | UTF-8 | local overlay |
| `Ini/genome.ini` | 12406 | `C35A8CF4C569157893A778E13FF10A989BBEEE388CD49C2ECC72F56F3ADC8D94` | cp1251 | равен `ge3.ini` |
| `Ini/genome.ini.old` | 13741 | `57CDF489DB4210206FBC9B8FD70BC4F46717226CC7B454CBF139B327F7E739FF` | cp1251 | `Name=GenomeLE` |
| `Ini/genomefilter.ini` | 3767 | `CBF216E37D52679549931FF311524984918031D435A6AD9764066693D23293B2` | UTF-8 | Navigation / VisualMesh |
| `Ini/GenomeLocal.ini` | 1170 | `54C669305DEACCC2BA85D725B5D3103F5DE1DED9FC56F5582B35E4DB9BF2CA60` | UTF-8 | camera / GUI / caps |
| `Ini/genomelocal.ini.old` | 3984 | `7C95E0FAB2204A0CFD3EF4CEA347945B001865166CB61E1A3BEB8535D42E20DD` | UTF-8 | старый local |
| `Ini/imagequality.ini` | 4665 | `B86655B27DD128D51F232DEFDF58D5CDB20AA7578A1C115072E07AC8545F9681` | UTF-8 | MATCH с игрой |
| `Ini/InsertAdmin.ini` | 1900 | `1375289690BEFBE592E2CF1089286505A69F05CF78BD3F1467964AD4F559A34E` | UTF-8 | checked lists |
| `Ini/keyboard_and_console.txt` | 24917 | `A437E8236C48928DA9B6817579674452C8B759E87F72A173B21473E82A40E4AA` | cp1251 | generated readme |
| `Ini/log.ini` | 993 | `3819711E8EF9981C8983DA53A6C4ADE5F125F0C868302C849612E7A5AF0EFE1A` | UTF-8 | DIFF vs игра |
| `Ini/logo.ini` | 38 | `BC81658F62AD88FDD9D2A02C1A3BDB512855DC2C1FF8A3D4760F227E23A58569` | UTF-8 | MATCH, три `.bik` |
| `Ini/mountlist.ini` | 1060 | `8E15F3D72A02E13087DB49194BC0204D2DBFB8A91D3E0B66B8A13C2FD9DE475A` | UTF-8 | DIFF vs игра |
| `Ini/SCM.ini` | 22 | `5B96B9A6A64A88DBDF0AF9986177DAE21AC08E4A6396C822B8935EBB5AB74D23` | UTF-8 | `ChangeList=-3` |
| `Ini/TemplateAdmin.ini` | 3235 | `F7EDB2C9D526A43824988D611492B91F7777747EB8C218F97B5F03060C0485EE` | UTF-8 | `SelectedTab=Items` |

Game `D:\Gothic 3\Ini`:

| Relative path | Size | SHA-256 | Encoding | Результат |
|---|---:|---|---|---|
| `GAME/Ini/controls.ini` | 183847 | `974D0318B1663BE55B7E00D8911F02652E86AD772EABA956E409B8C45190DDAB` | UTF-8 | MATCH |
| `GAME/Ini/debug.ini` | 41054 | `B439A9681F5214B95DBAC3FF1CCB953EEF81586D4D816B05A79439FA93DB418F` | UTF-8 | MATCH |
| `GAME/Ini/events.ini` | 66943 | `7C36198E5D535A5FC8FFC0F0C0BA2BD6D78B89809032F10034C33E9902970A8D` | cp1251 | MATCH |
| `GAME/Ini/ge3.ini` | 13717 | `1F047F2DFC82F9009E9E6044FB68F981D3913238113B256041E8F6D6EE1D046E` | cp1251 | DIFF vs editor |
| `GAME/Ini/ge3_cp_1_75_backup.ini` | 13711 | `54933211D17AC16935486BC00B6300E06EE1C2715A1A9D711576F8FC698AFC01` | cp1251 | только игра |
| `GAME/Ini/imagequality.ini` | 4665 | `B86655B27DD128D51F232DEFDF58D5CDB20AA7578A1C115072E07AC8545F9681` | UTF-8 | MATCH |
| `GAME/Ini/log.ini` | 977 | `998083FBA99094134D980A1AA9575E608D94DE1FAD7C9534A0447FC6521D2B07` | UTF-8 | DIFF vs editor |
| `GAME/Ini/logo.ini` | 38 | `BC81658F62AD88FDD9D2A02C1A3BDB512855DC2C1FF8A3D4760F227E23A58569` | UTF-8 | MATCH |
| `GAME/Ini/mountlist.ini` | 945 | `08D23AAAFE1B9671FF44FF13805F9964FC45874A170B41B08172E322C2A0B259` | UTF-8 | DIFF vs editor |

Сосед: `Documents\gothic3\UserOptions.ini` 4605, SHA `D73AE785D09122FC879A4065C09A59C9F3E6834C6690639973FD69E2B104BA78`, UTF-8, 2026-12-18 17:09:06.

Все измеренные файлы папки: без BOM, без NUL, без `GENOMFLE`, только CRLF. `imagequality.ini` не заканчивается CRLF: хвост `NoMip=True`.

## 4. Общая текстовая раскладка

Типичный файл — секционный текст:

```
[Section]
Key=Value
```

Комментарий начинается с `;`. Пустые секции встречаются: `controls.ini` `[SessionKeys]`, `events.ini` `[Startup]` … `[Shutdown]`.

Измеренные отклонения от этой схемы:

| Файл | Отклонение |
|---|---|
| `logo.ini` | три имени `.bik`, секций нет |
| `compilation.ini` | `[ExcludeSectors]` хранит голые имена, без `=` |
| `genomefilter.ini` | списки классов без `=`; ключ `Class` без значения |
| `ge3.ini` editor | две голые строки: `Physics.RemoteDebuggerClient`, `u32MaxFreePlayerGotoDistance` |
| `keyboard_and_console.txt` | generated readme; единственный ключ `Version=1, 75, 20108, 12` |
| `*_local.wrldatasc` | WRL `[Sector.List]`, не runtime INI |

`events.ini` начинается с CRLF. Ключ `Alle Items verkaufen` повторён 1356 раз в `[ALL]`. Уникальных пар секция/ключ 171 при 1526 строках `Key=Value`.

## 5. Общие файлы editor и game

Пять имён совпали побайтно: `controls.ini`, `debug.ini`, `events.ini`, `imagequality.ini`, `logo.ini`.

`controls.ini`: комментарии-заполнители, пустой `[SessionKeys]`, 59 ключей в `[DebugControls]`. Пример: `OnPlayerToggleSpeedUp=F6`. У части значений есть хвостовой пробел: `OnPlayerToggleSloMo=F7 `.

`debug.ini`: `[Debug]` 3 ключа, `[PropertySets]` 119 префиксов, `[Entity]` 10 ключей `Names.*`. Все `*.Enabled` на контроле `false`, кроме `Entity.Names.Enabled=true`.

`imagequality.ini`: `[Mounts]` плюс 18 групп `*.Low` / `*.Medium|Normal` / `*.High`, всего 55 секций и 224 ключа. Mount path пример: `Animation=data/Materials/Images/G3_Animation`.

`logo.ini` 38 байт:

```
G3_Logo_01.bik
Publisher.bik
CPT.bik
```

Сами `.bik` по указанию пользователя не разбирались.

## 6. `ge3.ini` / `genome.ini`

Editor `ge3.ini` и `genome.ini` byte-identical: 12406, SHA `C35A8CF4C569157893A778E13FF10A989BBEEE388CD49C2ECC72F56F3ADC8D94`. 15 секций, 210 ключей. `Window.Name=Gothic3`, `Fullscreen=false`, `CaptureCursor=false`, `Game.TestMode=true`, `Language.Subtitle.SupportedCount=5`. Есть секция `[FreeGotoToPlayer]`.

Game `ge3.ini` 13717, SHA `1F047F2DFC82F9009E9E6044FB68F981D3913238113B256041E8F6D6EE1D046E`. 14 секций, 220 ключей. `Fullscreen=true`, `CaptureCursor=true`, `Center=true`, `Debug.Filter=ignore`, `Timer.ThreadSafe=true`, `Subtitle.SupportedCount=10` плюс Czech/Hungarian/Polish/Russian/TRC. Секции `[FreeGotoToPlayer]` нет.

Editor vs game: only editor 23 ключа, only game 33, changed 23. Editor держит `Debug.DumpHeapProfiling` и соседние Debug/FPU ключи. Game держит `Render.HDR*` / `Render.BloomAberration` и соседние Render ключи.

`genome.ini.old` 13741, `Window.Name=GenomeLE`. Набор ключей совпал с текущим game `ge3.ini`. Отличаются 9 значений: `GUI.AutoAspect`, `IgnoreUserOptions`, `Render.DisableShaderCache`, `Render.Nvidia3DVisionFix`, `Game.TestMode`, `Window.CaptureCursor`, `Window.Center`, `Window.Fullscreen`, `Window.Name`.

Game `ge3_cp_1_75_backup.ini` 13711. Против текущего game `ge3.ini`: нет `IgnoreUserOptions`, `TestMode=false`, `Window.Bottom` с хвостовыми пробелами `768      `.

`ge3local.ini` есть только у editor: `CaptureCursor=true`, `Fullscreen=false`, `PlayerStart=PC_Hero`, `Render.GlobalVisualLoDFactor=0.00001`. Lastlog игры пишет, что `ge3local.ini` не открылся и взяты master values. В `D:\Gothic 3\Ini` этого файла нет.

## 7. `mountlist.ini` и `log.ini`

Editor `mountlist.ini`: секции `[MountRoot]`, `[Physical]`, `[List]`. Две строки `Data/Projects`: сначала `Data/Projects`, затем `Data/Projects_compiled`. Есть `Data/Fonts`, `Data/IGL`, `Data/Speech_English`.

Game `mountlist.ini`: только `[List]`. `Data/Projects=Data/Projects` закомментирован. Активная строка `Data/Projects=Data/Projects_compiled_305`. Речь: `Data/Speech_english`. Каталогов `Data/Fonts` и `Data/IGL` в этом списке нет.

Lastlog 2026-12-22 смонтировал `Data/Projects` -> `Data/Projects_compiled`. Текущий игровой файл после этой даты держит `Projects_compiled_305`. Какой путь открывает текущий процесс, этот паспорт не проверял запуском игры.

Editor `log.ini` 993 против game 977. Ключи те же 35. Отличаются 4 значения: `Battle.L2.Enabled` `true` -> `false`, `DecayDelaySeconds` `1.000000` -> `3.000000`, `MaxLines` `50` -> `10`, `MinLines` `10` -> `0`. Editor файл содержит пустые строки между `Battle.L1.Color.B` и `Battle.L1.Color.A`.

## 8. Editor-only конфиги

`compilation.ini`: 258 голых строк `[ExcludeSectors]`, 246 уникальных имён, 185 строк с хвостовым пробелом. Повторы включают `G3_Myrtana_01_Outdoor_Geldern_Vegetation_01.*` и `KapDun_New_Quest_01`. Одна строка содержит пробел внутри имени: `G3_Nordmar_01 _WolfClan_NPC_01`. `[PackFilePathes]` 20 ключей `Data/...=Data/...`.

`editor_inserttypes.ini`: 12 секций `InsertType.None` … `InsertType.Physics`. Ключи `TypeName`, `Pickpoint`, `PlacementFOR`, оси и лимиты поворота.

`genomefilter.ini`: `[Navigation]` 6 классов `gC*`, `[VisualMesh]` `eCVisualMeshDynamic_PS` / `eCVisualMeshStatic_PS`. `Navigation.Settings.Element.Active=false`, `VisualMesh.Settings.Element.Active=true`.

`GenomeLocal.ini`: камеры `G3_World_01` / `G3_StartUp` в нулях, `MainForm.Width/Height=0`, `Filemanagement.Enable=true`. `genomelocal.ini.old` шире: `LastPaths`, `EntitySelector`, ненулевая камера мира, `MainForm` 1024x768.

`InsertAdmin.ini`: секции `m_pCheckedListBox*` с ключами `000=true` и `m_treeBendingStrength.Value=0.200000`. Много пустых строк: 765 blanks при 20 ключах.

`TemplateAdmin.ini`: `SelectedTab=Items`, `SelectedTreeNode=It_Book_Arrow`, `PlaceMode=false`. Дата файла 2026-12-18 00:19:12.

`SCM.ini`: `[SCM] ChangeList=-3`.

`G3_World_01_local.ini`: пустой `ActiveSector`, один SysDyn `IsMarked=false` / `IsFreezed=false`.

`keyboard_and_console.txt`: cp1251 generated readme версии `1, 75, 20108, 12`. Команды записаны комментариями.

`UserOptions.ini`: секции `Options.*` и `SessionKey.*`, 222 ключа. `VoiceLanguage=English`, `SubtitleLanguage=Russian`. Файла нет в `D:\Gothic 3` и в `D:\Data\Data\Ini`.

## 9. Pak

`G3PakArchive.Read` открыл тома `D:\Gothic 3\Data`. Файлов папки `Ini` внутри томов нет.

Найденные `.ini` / соседние leftover внутри pak — другие файлы:

| Том | Entry | Size |
|---|---|---:|
| `Strings.pak` | `stringtable.ini` | 17323708 |
| `Strings.pak` | `SVMTable.ini` | 3948 |
| `_compiledMaterial.pak` | `_ShaderCacheMaterialList.ini` | 53180 |
| `Projects_compiled.pak33` | `G3_World_01/G3_World_01_StringTable.ini` | 10282 |
| `Workspace.pak` | `skilladmin.txt` | 2534 |

Остальные просмотренные тома hits 0: `gui.pak`, `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Speedtrees.pak`, `Templates.pak`, `Templates.cpt`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.p00_33`, `Projects_compiled.cp33`.

Loose `_ShaderCacheMaterialList.ini` 83776 и pak 53180 описаны отдельно. См. [../shadercache/README.md](../shadercache/README.md).

## 10. Decoder status

Отдельного `Ini` reader в `GenomeWorldEditor.Vortice.Formats` и WPF нет. Поиск `ge3.ini` / `genome.ini` / `mountlist.ini` / `.ini` в `.cs` совпадений не дал.

`WorldFile.Open` на editor `ge3.ini`, `genome.ini`, `mountlist.ini`, `logo.ini`, `G3_World_01_local.ini`, `G3_World_01_local.wrldatasc`, `keyboard_and_console.txt`, game `ge3.ini`, game `mountlist.ini` и `UserOptions.ini`: `old/unsupported format (need GENOMFLE)`.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 341504 байт, SHA-256 `2DC6DBD5A61226E0B2FD09EBDDB8EA9823F9FB1492EB1097C5AACEAE23DC3672`. Парсер не менялся.

## 11. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| `GENOMFLE` | 0 на всех файлах папки |
| BOM | 0 |
| CRLF | все файлы; `imagequality.ini` без финального CRLF |
| editor `ge3.ini` == `genome.ini` | да |
| MATCH editor/game | 5 имён |
| DIFF editor/game | `ge3.ini`, `log.ini`, `mountlist.ini` |
| pak содержит файлы папки `Ini` | 0 |
| `WorldFile.Open` Success | 0 |

## 12. Opaque / unknown

- Какие ключи `ge3.ini` runtime реально читает.
- Зачем editor держит одинаковые `ge3.ini` и `genome.ini`.
- Смысл голых строк `Physics.RemoteDebuggerClient` и `u32MaxFreePlayerGotoDistance`.
- Какая из двух editor строк `Data/Projects` побеждает.
- Почему текущий game `mountlist.ini` указывает `Projects_compiled_305`, а Lastlog 2026-12-22 монтировал `Projects_compiled`.
- Зачем `[ExcludeSectors]` хранит повторы, хвостовые пробелы и внутренний пробел в `G3_Nordmar_01 _WolfClan_NPC_01`.
- Почему `events.ini` повторяет `Alle Items verkaufen` 1356 раз.
- Читает ли Genome `compilation.ini` / `genomefilter.ini`: этих ASCII в `Genome.exe` этот проход не нашёл.

## 13. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но Ini cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: census двух папок `Ini`, encoding/BOM/CRLF, сверка editor/game, разбор секций, `WorldFile.Open`, pak listing, DLL strings, Lastlog. Writer нет. Round-trip не измерялся.

## 14. Open questions

- Должен ли Formats получить reader runtime `ge3.ini` / `mountlist.ini`.
- Нужен ли отдельный editor reader `genome.ini` / `GenomeLocal.ini`.
- Какой `Data/Projects` использует текущий игровой процесс.
- Какой следующий leftover: `Workspace\skilladmin.txt`.

## 15. История

- 2026-12-24: измерены editor/game папки `Ini`, соседний `UserOptions.ini`, отсутствие pak-копий и отсутствие Formats reader; паспорт первого прохода. `.wrldatasc` заново не разбирались. Парсер не менялся.
