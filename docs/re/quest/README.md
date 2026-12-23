# QUEST — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.quest`. Корпус — 570 loose INI и 570 файлов внутри `Quests.pak`. Loose и pak не совпали побайтно. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Смысл числового `Type` не назначался.

Связанные документы: соседний `.info` [../info/README.md](../info/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope и варианты

`.quest` — текстовый INI квеста. Это не `GENOMFLE`. Отдельного compiled `*.bin` для квестов в локальном поиске нет.

Локальный поиск 2026-12-23:

| Корень | `.quest` |
|---|---:|
| `D:\Data\Data\Quests\G3_World_01` | 570 |
| `D:\Data` other | 0 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |
| `D:\Gothic 3\Data\Quests.pak` | 570 |

`D:\Gothic 3\Data\Quests` loose нет. `Quests.cpt` нет. `D:\Data\testLevel` `.quest` нет. Имя файла: `{Name}_quest_G3_World_01.quest`.

Все 570 loose файла — UTF-8 без BOM, CRLF, без `GENOMFLE`. Размеры loose: min 501, max 784, median 566. Уникальных SHA-256: 570. `Name` совпал со stem на всех 570.

`Quests.pak`: 570 `.quest`, UTF-8 без BOM, CRLF, размеры min 397, max 680. Hash-census против loose: match 0, miss 0, diff 570.

## 2. Источники знаний

- retail/editor `Game.dll`: `.quest`, `Data/Quests/`, `%s/%s_quest_%s.quest`, `-noquests`, `gCQuestManager_PS`, `gCQuestManager_PS::LoadQuestsFromInis`, `gCQuest_PS`, `QuestDescription`, `gEQuestType`, `gEQuestStatus`
- retail/editor `Game.dll`: `LoadQuestsFromInis: Duplicated quest name`
- `Genome.exe`: `Data/Quests/`, `Data\Quests\`, `_QuestErrors.txt`; ASCII `.quest` нет
- `Genome.pdb`: `gCQuest_PS`, `gCQuestManager_PS`, `gEQuestType`, `gEQuestStatus`; ASCII `.quest` нет
- retail/editor `Engine.dll` и `SharedBase.dll`: `.quest` / `Quests` нет
- `Lastlog_GE3.log` 22.12.2026: `mounted 'Data/Quests' -> 'Data/Quests'`. Имя `Quests.pak` в этой строке не напечатано
- `WorldFile.Open` читает `.lrentdat` / `.node`, не `.quest`
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Имя `gEQuestType` не задаёт смысл чисел `Type`.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Quests/G3_World_01/Abbas_Artefakt_quest_G3_World_01.quest` | 560 | `69F936A1F0C7061FDBB5D3A1B83444A757ADD296D853E59C02872155EE652922` | loose контроль |
| `Quests/G3_World_01/Test_Kill_quest_G3_World_01.quest` | 525 | `FF7CFFC5AA3AFA48AD1EC801EA620B0A2617D64D5676290E732F77994F4D8CB6` | `Type=2` |
| `Quests/G3_World_01/Lardo_SpellQuestTest_quest_G3_World_01.quest` | 607 | `C0111DB6DBE5905ACDE417A2ED19B0BD219C8C9201027003FDA20C0824A412D3` | `SpellName`, `Type=13` |
| `Quests/G3_World_01/Lago_Prisoner_quest_G3_World_01.quest` | 501 | `AA64943AC2D1494278D5B55A0687A149C6293B33725AAC634C846CBE4A850996` | min loose size |
| `Quests/G3_World_01/Kaelin_KillOrks_quest_G3_World_01.quest` | 784 | `DE0FB4F0D2D2F74E8CC1E4F02F0A5C94C652E152E6711F193FE24C688FCBE7DD` | max loose size |
| `Quests/G3_World_01/Ishtar_Test_quest_G3_World_01.quest` | 536 | `B5FA7D32970D6BF0E0F97E8A1719ECD8D87AE660B1322E85DE484447DEC152F1` | loose `DeliveryEntities=Zuben` |
| `GAME/Data/Quests.pak` | 402553 | `118E0FEE68AFFF604263E16FED5D944D59A83AFEB74CBAC32E35EF4975799F0E` | 570 `.quest` |
| `GAME/Data/Quests.pak::G3_World_01/Abbas_Artefakt_quest_G3_World_01.quest` | 456 | `5C0F75717155AF4EEC059639096AC2CE6AB392FEC82A243845E1A0DC41C1451B` | короче loose |
| `GAME/Data/Quests.pak::G3_World_01/Lardo_SpellQuestTest_quest_G3_World_01.quest` | 521 | `C1FFF932BADD01EA2140667CA5B1DA062A91B81DA5ECF18B4AD77423FFFEB910` | короче loose |
| `GAME/Data/Quests.pak::G3_World_01/Ishtar_Test_quest_G3_World_01.quest` | 433 | `D564749A9AC94D1118200B6F35A668DD50ED08727508679B347549CF2949FD6C` | `DeliveryEntities=Zuben ` |

## 4. Структура INI

Файл — текст. Первая строка `[Quest]` на всех 570 loose и 570 pak файлах.

Контроль loose `Abbas_Artefakt`, первые байты `5B-51-75-65-73-74-5D-0D-0A` = `[Quest]\r\n`:

```
[Quest]
Name=Abbas_Artefakt
Type=0
FinishedQuests
LogTopic=QUEST_FILLER60
LogText
ExperiencePoints=300
...
DeliveryEntities=It_Artefact_Abbas
DestinationEntity=Nafalem
QuestDescription
PoliticalFailure=0
PoliticalFailureAmount=0
EnclaveFailure
EnclaveFailureAmount=0
```

Тот же файл внутри `Quests.pak` заканчивается на `AttribSuccessAmount=0` и не содержит пять хвостовых ключей loose: `QuestDescription`, `PoliticalFailure`, `PoliticalFailureAmount`, `EnclaveFailure`, `EnclaveFailureAmount`. На контроле разница размера 104 байта равна этим пяти строкам CRLF.

`WorldFile.Open` на loose `Abbas_Artefakt`: `old/unsupported format (need GENOMFLE)`. Редактор для `.quest` пишет `Data: no handler for extension`.

## 5. Ключи loose корпуса

На всех 570 loose файлах есть `Name`, `Type`, `LogTopic`, `ExperiencePoints`, `PoliticalSuccess`, `PoliticalSuccessAmount`, `Folder`, `DeliveryEntities`, `DeliveryAmounts`, `DeliveryCounter`, `RunningTimeYears`, `RunningTimeDays`, `RunningTimeHours`, `AttribSuccessAmount`, `PoliticalFailure`, `PoliticalFailureAmount`, `EnclaveFailureAmount`. `EnclaveFailure` всегда голое имя.

`Type`: `0` ×157, `1` ×130, `2` ×114, `7` ×57, `5` ×35, `10` ×31, `6` ×20, `3` ×10, `8` ×8, `11` ×4, `4` ×3, `13` ×1. Значений `9` и `12` нет. Смысл чисел не назначался.

`JobSuccess` / `JobSuccessAmount` отсутствуют на 29 файлах. `LogText` есть как голое имя на 261 файле и отсутствует на 309. `QuestDescription=` только на `Lardo_SpellQuestTest`; на остальных 569 ключ голый. `SpellName=Spl_HealOther` только на `Lardo_SpellQuestTest`. `EnclaveSuccessAmount` без `=` на `Candela_BringShadowHorn` и `Rufus_BringsYouToOkara`.

Списки `DeliveryEntities` / `DeliveryAmounts` / `DeliveryCounter` содержат `;` на 48 файлах. Контроль `Kaelin_KillOrks` хранит 7 сущностей.

## 6. `Quests.pak` против loose

На всех 570 pak файлах нет `PoliticalFailure`, `PoliticalFailureAmount`, `EnclaveFailure`, `EnclaveFailureAmount`. `QuestDescription` в pak есть только у `Lardo_SpellQuestTest`.

Общие ключи совпали по значению на 569 файлах. Единственное отличие значения: `Ishtar_Test` pak `DeliveryEntities=Zuben ` с хвостовым пробелом, loose `DeliveryEntities=Zuben`.

Почему loose длиннее pak, этот проход не устанавливает. Не утверждается, какой вариант читает живая игра.

## 7. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.quest` | 570 |
| `Quests.pak` `.quest` | 570 |
| hash loose=pak | 0 |
| UTF-8 без BOM, CRLF | 570/570 loose и 570/570 pak |
| `GENOMFLE` | 0 |
| имя `{Name}_quest_G3_World_01.quest` | 570/570 |
| `[Quest]` | 570/570 |
| `WorldFile.Open` Success | 0 |

## 8. Opaque / unknown

- Смысл чисел `Type`.
- Эквивалентны ли голое имя ключа, отсутствие ключа и `Key=`.
- Какой вариант, loose или `Quests.pak`, является источником для runtime/редактора.
- Смысл хвостового пробела `Zuben ` в pak `Ishtar_Test`.

## 9. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, census ключей, hash `Quests.pak`, сравнение loose/pak, `WorldFile.Open`. Writer `.quest` нет. Round-trip не измерялся.

## 10. Open questions

- Нужен ли отдельный reader `.quest` в GWE.
- Почему editor loose хранит ключи failure/description, которых нет в `Quests.pak`.
- Есть ли compiled quest store вне `.quest`.

## 11. История

- 2026-12-23: измерен корпус 570 loose `.quest` и `Quests.pak`, паспорт первого прохода. Побайтного совпадения loose/pak нет.
