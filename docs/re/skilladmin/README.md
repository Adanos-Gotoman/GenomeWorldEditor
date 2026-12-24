# SKILLADMIN — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `skilladmin.txt`. На машине один loose контроль и byte-identical копия внутри `Workspace.pak`. Статус A не ставится: skilladmin cases не покрыты тестами.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: workspace [../wks/README.md](../wks/README.md), список workspace [../wksdat/README.md](../wksdat/README.md), база шаблонов [../db/README.md](../db/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope и варианты

`skilladmin.txt` — текстовый список атрибутов и traits. Обёртки `GENOMFLE` нет. Файл лежит рядом с editor workspace, не внутри `.wks` / `.db`.

Локальный поиск 2026-12-24 по имени `skilladmin.txt` и файлам с `skill` в имени:

| Корень | Что найдено |
|---|---|
| `D:\Data\Data\Workspace\skilladmin.txt` | 1, 2534 |
| `D:\Gothic 3` loose | 0 |
| `D:\Gothic 3\Data\Workspace.pak` | 1, 2534 |
| `D:\GWE` | 0 |
| `Documents\gothic3` | 0 |

Других loose копий под `D:\Data` нет. Игра держит файл внутри `Workspace.pak`; loose `D:\Gothic 3\Data\Workspace` нет.

Пропущенные leftover и уже закрытые паспорта в этот проход не входят. Соседний `_compiledMaterial\_ShaderCacheMaterialList.ini` описан отдельно. См. [../shadercache/README.md](../shadercache/README.md).

## 2. Источники знаний

- retail/editor `Game.dll`: `data/workspace/skilladmin.txt`, `data/ge_script_stats.h`, `gCStatistics_PS`, `Admin`, `Attrib.Count`, `Trait.Count`, `Attrib.%d`, `Valid`, `Enum`, `Cap`, `Trait.%d`, `Mod.Count`, `Dep.Count`, `Cond.Count`, `Cost.Count`, `Trait.%d.Dep.%d`, `Trait.%d.Cond.%d`, `Trait.%d.Mod.%d`, `Trait.%d.Cost.%d`
- `Genome.exe` / `Genome.pdb`: `SkillAdmin`, `Failed to check out header file for SkillAdmin.`, `Failed to retrieve file info for SkillAdmin header file from SCM.`
- retail/editor `Engine.dll`, retail `Gothic3.exe`, `SharedBase.dll`, `GUI.dll`, `Importer.dll`: этих needles нет
- editor/game `mountlist.ini`: `Data/workspace=Data/workspace`
- `Lastlog_GE3.log` 2026-12-22 23:15:33: history log начинается с `Infos.cpt`; строка mount `Data/workspace` в этом логе не напечатана
- локальные `ge_script_stats.h` / `ge_scriptstats.h` поиск не нашёл
- `WorldFile.Open` читает `.lrentdat` / `.node`
- локальное измерение 2026-12-24

Наличие ASCII в DLL — наличие строк, не разбор кода. Соседство `gCStatistics_PS` и `skilladmin.txt` не доказывает, какой класс читает файл. Ключ `Tag` есть в самом файле; в окне 500 байт после пути `skilladmin.txt` retail `Game.dll` строка `Tag` не напечатана.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Workspace/skilladmin.txt` | 2534 | `6DD4646438D94CB53102DB77D6C58F2C6D74A71C68A726F8152A0DAB632F101D` | loose контроль, 2010-05-25 04:17:09 |
| `GAME/Data/Workspace.pak` | 6820 | `C06798A532ED0742C19F6BA7A2BF361E84AC86F2473C4F16D227D40A0EC999DD` | 5 entries, 2026-12-15 16:22:45 |
| `GAME/Data/Workspace.pak::skilladmin.txt` | 2534 | `6DD4646438D94CB53102DB77D6C58F2C6D74A71C68A726F8152A0DAB632F101D` | MATCH loose, stored |

Head: `5B-41-64-6D-69-6E-5D-0D-0A-41-74-74-72-69-62-2E-43-6F-75-6E-74-3D-32-35-0D-0A` = `[Admin]\r\nAttrib.Count=25\r\n`.

UTF-8 без BOM, только CRLF, 170 строк, файл заканчивается CRLF, NUL нет.

## 4. Структура

Файл — секционный текст:

```
[Admin]
Attrib.Count=25
Trait.Count=6
[Attrib.0]
Valid=true
Tag=Hitpoints
Enum=ATT_Hitpoints
Cap=false
[Trait.0]
Valid=true
Tag=Lockpick1
Mod.Count=0
Dep.Count=0
Cond.Count=0
Cost.Count=0
```

32 секции, все уникальны: `[Admin]`, `[Attrib.0]` … `[Attrib.24]`, `[Trait.0]` … `[Trait.5]`. 138 ключей. Пустых строк, комментариев и голых строк нет.

`[Admin]` совпадает с числом секций: `Attrib.Count=25`, `Trait.Count=6`.

Каждый `[Attrib.N]` держит ровно 4 ключа: `Valid=true`, `Tag`, `Enum=ATT_<Tag>`, `Cap=false`. Индексы идут подряд 0..24.

Каждый `[Trait.N]` держит ровно 6 ключей: `Valid=true`, `Tag`, `Mod.Count=0`, `Dep.Count=0`, `Cond.Count=0`, `Cost.Count=0`. Индексы идут подряд 0..5.

На контроле все `Mod` / `Dep` / `Cond` / `Cost` счётчики равны 0, поэтому секций `Trait.N.Mod.M` и соседних нет. `Game.dll` содержит шаблоны этих имён.

## 5. Атрибуты

| N | Tag | Enum |
|---:|---|---|
| 0 | Hitpoints | ATT_Hitpoints |
| 1 | Mana | ATT_Mana |
| 2 | Stamina | ATT_Stamina |
| 3 | Strength | ATT_Strength |
| 4 | Dexterity | ATT_Dexterity |
| 5 | Intelligence | ATT_Intelligence |
| 6 | Endurance | ATT_Endurance |
| 7 | Prot_Blade | ATT_Prot_Blade |
| 8 | Prot_Impact | ATT_Prot_Impact |
| 9 | Reputation_ORC | ATT_Reputation_ORC |
| 10 | Reputation_REB | ATT_Reputation_REB |
| 11 | Reputation_ASS | ATT_Reputation_ASS |
| 12 | Reputation_NRD | ATT_Reputation_NRD |
| 13 | Reputation_MID | ATT_Reputation_MID |
| 14 | Reputation_NOM | ATT_Reputation_NOM |
| 15 | Reputation_Gladiator | ATT_Reputation_Gladiator |
| 16 | Reputation_Thief | ATT_Reputation_Thief |
| 17 | Reputation_Hunter | ATT_Reputation_Hunter |
| 18 | Reputation_Smith | ATT_Reputation_Smith |
| 19 | Reputation_Alchemist | ATT_Reputation_Alchemist |
| 20 | Reputation_Mage | ATT_Reputation_Mage |
| 21 | Prot_Missile | ATT_Prot_Missile |
| 22 | Prot_Ice | ATT_Prot_Ice |
| 23 | Prot_Fire | ATT_Prot_Fire |
| 24 | Prot_Lightning | ATT_Prot_Lightning |

На всех 25 строках `Valid=true` и `Cap=false`. Смысл `Cap` этот проход не назначал.

## 6. Traits

| N | Tag |
|---:|---|
| 0 | Lockpick1 |
| 1 | Lockpick2 |
| 2 | Lockpick3 |
| 3 | Pickpocket1 |
| 4 | Pickpocket2 |
| 5 | Pickpocket3 |

Других traits на контроле нет. Связь этих Tag с stringtable / NPC property sets не измерялась.

## 7. Pak

`Workspace.pak` открыт `G3PakArchive.Read`: 5 entries, encryption 0.

| Entry | Size | Packed | Comp |
|---|---:|---:|---:|
| `Data.wks` | 298 | 298 | 0 |
| `Data.wksdat` | 30 | 30 | 0 |
| `Database.db` | 222 | 222 | 0 |
| `Database.dbdat` | 5771 | 2840 | 2 |
| `skilladmin.txt` | 2534 | 2534 | 0 |

`ReadEntry` для `skilladmin.txt` дал 2534 байт и тот же SHA, что loose. Остальные просмотренные тома hits 0: `gui.pak`, `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Speedtrees.pak`, `Strings.pak`, `Templates.pak`, `Templates.cpt`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.pak33`, `Projects_compiled.p00_33`, `Projects_compiled.cp33`.

Ранее census `Workspace.pak` уже записал совпадение `skilladmin.txt` с loose. Этот проход повторил extract и hash.

## 8. Decoder status

Отдельного `skilladmin.txt` reader в `GenomeWorldEditor.Vortice.Formats` и WPF нет. Поиск `skilladmin` / `SkillAdmin` / `ATT_Hitpoints` в `.cs` совпадений не дал.

`WorldFile.Open`:

| Файл | Результат |
|---|---|
| loose `skilladmin.txt` | `old/unsupported format (need GENOMFLE)` |
| pak `skilladmin.txt` | `old/unsupported format (need GENOMFLE)` |

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 341504 байт, SHA-256 `11E0E537407BCB4691C1DC0076DB67D5A8B841D6A2912BDF4636062BBBF9FA5C`. Парсер не менялся.

## 9. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| UTF-8 без BOM + CRLF | loose и pak |
| `GENOMFLE` | нет |
| секций 32, ключей 138 | да |
| `Attrib.Count` = число `Attrib.N` | 25 = 25 |
| `Trait.Count` = число `Trait.N` | 6 = 6 |
| `Enum=ATT_` + `Tag` | 25/25 |
| все `Valid=true`, все `Cap=false` | да |
| все trait counts = 0 | 6/6 |
| pak vs loose hash | MATCH |
| `WorldFile.Open` Success | 0 |

## 10. Opaque / unknown

- Смысл `Cap=false`.
- Почему на контроле нет traits кроме Lockpick/Pickpocket.
- Как runtime использует нулевые `Mod` / `Dep` / `Cond` / `Cost`.
- Читает ли игра pak-копию или loose editor файл.
- Связь `gCStatistics_PS` с этим файлом.
- Зачем `Genome.exe` говорит про header file SkillAdmin и SCM.
- Есть ли compiled сосед `ge_script_stats.h`.

## 11. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но skilladmin cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, encoding/BOM/CRLF, разбор секций, extract `Workspace.pak`, scan остальных томов, `WorldFile.Open`, DLL strings. Writer нет. Round-trip не измерялся.

## 12. Open questions

- Должен ли Formats получить reader `skilladmin.txt`.
- Нужны ли редактору Tag/Enum как отдельный skill catalog.
- Какой следующий leftover: `_compiledMaterial\_ShaderCacheMaterialList.ini`.

## 13. История

- 2026-12-24: измерены loose/pak `skilladmin.txt`, секции Attrib/Trait и отсутствие Formats reader; паспорт первого прохода. Парсер не менялся.
