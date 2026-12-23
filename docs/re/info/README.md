# INFO — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.info`. Корпус — 4591 loose INI и те же имена внутри `Infos.pak`. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Смысл числовых `ConditionType` / `InfoType` не назначался.

Связанные документы: compiled store [../compiledinfos/README.md](../compiledinfos/README.md), соседний `.quest` [../quest/README.md](../quest/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope и варианты

`.info` — текстовый INI диалогового узла. Это не `GENOMFLE`. Compiled сосед — `compiledinfos_*.bin`.

Локальный поиск 2026-12-23:

| Корень | `.info` |
|---|---:|
| `D:\Data\Data\Infos\G3_World_01` | 4591 |
| `D:\Data` other | 0 |
| `D:\Gothic 3` loose game `.info` | 0 |
| `D:\Gothic 3\goggame-1207658986.info` | 1 JSON GOG, не игровой `.info` |
| `D:\GWE` | 0 |
| `D:\Gothic 3\Data\Infos.pak` | 4591 |
| `D:\Gothic 3\Data\Infos.cpt` | 62 |

`D:\Gothic 3\Data\Infos` loose нет. `D:\Data\testLevel` `.info` нет. Имя файла: `{Name}_info_G3_World_01.info`.

Все 4591 loose файла — UTF-8 без BOM, CRLF, без `GENOMFLE`. Размеры: min 432, max 2287, median 594. Уникальных SHA-256: 4591.

`Infos.pak` hash-census: 4591 совпали с loose, miss 0, diff 0. `Infos.cpt` содержит 62 `.info`; с loose совпал 1 файл `SKALVERAM31111`, остальные 61 отличаются.

## 2. Источники знаний

- retail/editor `Game.dll`: `.info`, `Data/Infos/`, `compiledinfos_%s.bin`, `%s/%s_info_%s.info`, `noinfos`, `gCInfoManager_PS`, `gCInfoManager_PS::LoadInfosFromInis`, `gCInfo_PS`, `InfoScript_Commands`, `gEInfoType`, `gEInfoCondType`
- retail `Game.dll`: `skipped reading infos (-noinfos option)`
- editor `Game.dll`: те же путь/класс строки; `skipped reading infos` в этом проходе не найден
- `Genome.exe`: `Data/Infos/`, `Data\Infos\`, `_InfoErrors.txt`; ASCII `.info` нет
- `Genome.pdb`: `gCInfo_PS`, `gCInfoManager_PS`, `gEInfoType`, `gEInfoCondType`; ASCII `.info` нет
- retail/editor `Engine.dll`: `Infos`; `.info` нет
- `SharedBase.dll` retail/editor: этих строк нет
- `Lastlog_GE3.log` 22.12.2026: `Mount CPT pack file: D:\Gothic 3/Data/Infos.cpt for folder:#G3:/Data/Infos`, затем `mounted 'Data/Infos'`
- `WorldFile.Open` читает `.lrentdat` / `.node`, не `.info`
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена `gEInfoType` / `gEInfoCondType` не задают смысл чисел в INI. Лог монтирования не печатает имя `Infos.pak`.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Infos/G3_World_01/BPANKRATZ30_info_G3_World_01.info` | 455 | `35952A46085765F5DF53669F3E1E87E8B9FAFDE76426B78ABC3A439F56153060` | контроль |
| `Infos/G3_World_01/NEWM1001_info_G3_World_01.info` | 541 | `EFC2AB422969DD47214325181B123BB45FB0E508C98E296D5CC7806C84244CBF` | контроль |
| `Infos/G3_World_01/NEWM1003_info_G3_World_01.info` | 489 | `E04EE6C07F0D2380E68FF52929ED9838D3DE5FB684CBF7E11ACE4951AF352E2D` | `SuppressLog=true` |
| `Infos/G3_World_01/FILLER47_info_G3_World_01.info` | 520 | `9CD869B0660C71896920CD76C99335AF75A11F862F85A36497DD254742213C56` | первая строка `y[Info]` |
| `Infos/G3_World_01/KRONOS1_info_G3_World_01.info` | 655 | `003263972D6A0BD0A434E906B2945D16F7A4358DF3F72FFAEA490FC3F50634C3` | `Name=Kronos1` |
| `Infos/G3_World_01/FILLER134_info_G3_World_01.info` | 432 | `BC5960BCF22B4D3171F1520F47DD22ACB28F840018C577DCE504F785AD590653` | min size |
| `Infos/G3_World_01/BPANKRATZ31782_info_G3_World_01.info` | 2287 | `037CB520DA94A6A8A852C01F41CB36353F048F57760C7A0AF58AC71090E05B59` | max size |
| `Infos/G3_World_01/SKALVERAM3892_info_G3_World_01.info` | 469 | `3A452D8A7CE405ABFE1953CA145777DEECB355A23D244E10A2EC858B947CAFB6` | пустой `InfoScript_Commands` |
| `GAME/Data/Infos.pak` | 3827280 | `50DAFDACA9A6BD78C5FFFCB193577C2275CEB99E22D1023A2EFABB7A485A0DDE` | 4591 `.info` |
| `GAME/Data/Infos.pak::G3_World_01/BPANKRATZ30_info_G3_World_01.info` | 455 | `35952A46085765F5DF53669F3E1E87E8B9FAFDE76426B78ABC3A439F56153060` | совпал с loose |
| `GAME/Data/Infos.cpt` | 52014 | `7619FEE5A54EE530176C89A5DFBBF5575624969752F56AB4445DADB5D8F913A0` | 62 `.info` |
| `GAME/Data/Infos.cpt::G3_World_01/FILLER433_info_G3_World_01.info` | 594 | `D1E3521E16F3CABAAD102CD00001A818605F6E19A6D285F4368B82716383CB28` | `GoldCost=7500` |
| `GAME/Data/Infos.cpt::G3_World_01/SKALVERAM31111_info_G3_World_01.info` | 672 | `3C664DC70E0BB3AA82B7A692E6AAEF6F47567FDC117FD2D4E48FC688241249DF` | совпал с loose |

## 4. Структура INI

Файл — текст. Первая строка обычно `[Info]`. Дальше строки `Key=Value` либо голое имя ключа без `=`.

Контроль `BPANKRATZ30`, первые байты `5B-49-6E-66-6F-5D-0D-0A` = `[Info]\r\n`:

```
[Info]
Name=BPANKRATZ30
SortID=9
Owner=PC_Hero
InfoGiven=false
Parent
Quest
ConditionType=51
InfoType=3
GoldCost=0
CondOwnerNearEntity
Folder=PC_Hero/
...
InfoScript_Commands=Description
InfoScript_Entities1=player
InfoScript_Texts=BPANKRATZ31
Permanent=false
```

На всех 4591 файлах есть `Name`, `SortID`, `Owner`, `InfoGiven`, `ConditionType`, `InfoType`, `Folder`, `ClearChildren`. `InfoGiven=false` на всех 4591. `ClearChildren=false` ×4340, `true` ×251.

Голое имя ключа встречается часто: `Parent` ×3291, `Quest` ×1744, `CondOwnerNearEntity` ×4497. Это измерение текста, не доказанная эквивалентность пустому `Key=`.

`WorldFile.Open` на `BPANKRATZ30`: `old/unsupported format (need GENOMFLE)`. Редактор для `.info` пишет `Data: no handler for extension`.

## 5. Ключи и варианты записи

`ConditionType`: 36 уникальных чисел, чаще `3` ×1723. `InfoType`: `3` ×3808, `2` ×538, `1` ×148, `4` ×47, `0` ×27, `5` ×22, `7` ×1. Смысл чисел не назначался.

`Permanent` отсутствует на 95 файлах. `GoldCost` без `=` на 37 файлах. `SuppressLog=true` только на `NEWM1003`.

Списки `InfoScript_*` разделяются `;`. На 4577 файлах `InfoScript_Commands` не заканчивается `;`, на 13 заканчивается. Длины соседних списков не всегда равны числу команд.

`TeachSkill=...` ×109, голое `TeachSkill` ×69, строка `TeachSkill;` ×1 на `SKALVERAM3575`. Compiledinfos ранее насчитал 109 nonempty `TeachSkill`; это совпадает с числом `TeachSkill=`, не с голыми строками.

Дополнительные ключи: `TeachSkillIndex` ×5, `TeachSkillValue` ×2, `TeachSkillIsPerc` ×2, `CondPlayerPartyMember` ×1, голые `CondPlayerSkills` / `CondPlayerSkillValues` / `PlayerSkillsIsPerc` / `PlayerSkillsIndex` / `PlayerSkillsValue` ×5.

Имя файла совпало с `Name` на 4590 файлах. Исключение: `KRONOS1_info_G3_World_01.info`, `Name=Kronos1`.

Три файла без завершающего CRLF: `NEWDM0006`, `NEWDM0007`, `NEWM0073`.

## 6. `Infos.cpt`

62 файла, все `.info`, stored. С loose/`Infos.pak` совпал только `SKALVERAM31111`.

Полевые отличия остальных 61: `GoldCost` 60, `Parent` 4, плюс `KALVERAMX229`. Пример: `FILLER433` loose/`Infos.pak` `GoldCost=5000`, cpt `7500`. `Parent`: `FILLERX224` loose `FILLERX219`, cpt `FILLERX226`; `FILLERX229` loose `FILLERX226`, cpt `FILLERX219`; `FILLERX266` loose `FILLERX270`, cpt `FILLERX277`; `FILLERX271` loose `FILLERX277`, cpt `FILLERX270`.

Текущий loose `KALVERAMX229`: `GoldCost=2500`, `InfoScript_Entities1=player`. `Infos.pak` совпал. `Infos.cpt`: `GoldCost=2000`, `InfoScript_Entities1` без `=`, плюс `TeachSkillIsPerc=false`, `TeachSkillIndex=0`, `TeachSkillValue=0`.

Числа `GoldCost`/`Parent` в cpt совпали с ранее измеренным `Projects_compiled.cp33` compiledinfos. Почему cpt отличается от loose/`Infos.pak`, этот проход не устанавливает.

## 7. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.info` | 4591 |
| `Infos.pak` `.info` | 4591, hash match 4591 |
| `Infos.cpt` `.info` | 62, match loose 1, diff 61 |
| UTF-8 без BOM, CRLF | 4591/4591 loose |
| `GENOMFLE` | 0 |
| имя `{Name}_info_G3_World_01.info` | 4591/4591, регистр `Name` 1 исключение |
| `WorldFile.Open` Success | 0 |

## 8. Opaque / unknown

- Смысл чисел `ConditionType` / `InfoType`.
- Эквивалентны ли голое имя ключа, отсутствие ключа и `Key=`.
- Правило выбора `Infos.pak` против `Infos.cpt` в runtime.
- Связь `.info` `Quest=` с `.quest` `Name`: 2846 непустых ссылок, 535 уникальных имён; одно имя `Innos_Power` ×6 не найдено среди 570 `.quest`.

## 9. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, census ключей, hash `Infos.pak` / `Infos.cpt`, `WorldFile.Open`. Writer `.info` нет. Round-trip не измерялся.

## 10. Open questions

- Читает ли живая игра `.info` или только `compiledinfos_*.bin`.
- Нужен ли отдельный reader `.info` в GWE.
- Как трактовать повреждённые строки `y[Info]`, `TeachSkill;`, `InfoScript_IDs2;;;;;;;;`.

## 11. История

- 2026-12-23: измерен корпус 4591 `.info`, `Infos.pak` и `Infos.cpt`, паспорт первого прохода.
