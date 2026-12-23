# STRINGTABLE.INI — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `stringtable.ini`. Раскладка текста измерена на loose Data и retail `Strings.pak`. Соседний compiled `stringtable.bin` уже описан отдельно и заново не разбирался. Статус A не ставится: INI cases не покрыты тестами.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. `stringtable.ini` — читаемая локализация, не таблица классов `.lrentdat`.

Связанные документы: compiled сосед [../stringtable/README.md](../stringtable/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), отличие от `.info` / `.quest` [../info/README.md](../info/README.md) / [../quest/README.md](../quest/README.md).

## 1. Scope и варианты

`stringtable.ini` — текстовый localization store. Это не `GENOMFLE`. Compiled сосед — `stringtable.bin`.

Локальный поиск 2026-12-24 по именам `*stringtable*` / `*StringTable*`:

| Корень | Что найдено |
|---|---|
| `D:\Data\Data\Strings\stringtable.ini` | контроль, 17337206 |
| `D:\Gothic 3\Data\Strings.pak` | retail `stringtable.ini`, 17323708 |
| `D:\Data\Data\Projects_compiled\G3_World_01\G3_World_01_StringTable.ini` | маленький German subset, 10282 |
| `D:\Data\Partial_decompildes\G3_World_01\G3_World_01_StringTable.ini` | byte-identical subset |
| `D:\Gothic 3\Data\Projects_compiled.pak33` | тот же subset |
| `D:\Gothic 3` loose `stringtable.ini` | 0 |
| `D:\Gothic 3\Data\Strings` | каталога нет |
| `D:\Gothic 3\Data\Projects_compiled\G3_World_01\G3_World_01_StringTable.ini` | нет |
| `D:\Data\Data\Strings.pak` | нет |
| `D:\GWE` | 0 |

Два измеренных полных варианта:

| Вариант | Size | SHA-256 | Encoding | Ключи |
|---|---:|---|---|---:|
| loose Data | 17337206 | `8C6A423D88A30B1F2F480169228C74536DA58038BEDF89AFB519653BB50BD404` | UTF-16 LE BOM | 22256 |
| `Strings.pak::stringtable.ini` | 17323708 | `EC9257EBAFBD3BA120CA2F7BDD267DA7AC022D536D5D3D3ADAEAD64EE6AD6930` | UTF-16 LE BOM | 22255 |

Оба полных варианта имеют один каркас: BOM, секции `[LocAdmin_Languages]`, `[LocAdmin_Strings]`, пустая `[LocAdmin_Revisions]`, 10 языков, строки `Key=...;` .

Маленький `G3_World_01_StringTable.ini` — другой вариант того же имени семейства: UTF-8 без BOM, один язык `German`, значения `Key;HEX;`, 74 ключа. Hash трёх копий совпал: `3FCC6883403FD9EE16C40D06383D0620E64506A78FC9A7D156BBBC0BF4338E6D`.

Пропущенные по указанию пользователя leftover: `.bik`, `.wav`, `IGL\hud_icons`, `Strings\SVMAdmin.dat`, `Strings\TeacherSVMs.dat`. Соседний `Strings\SVMTable.ini` в этот паспорт не входит.

## 2. Источники знаний

- retail/editor `Engine.dll`: `Data/Strings/stringtable.ini`, `LocAdmin_Languages`, `LocAdmin_Strings`, `LocAdmin_Revisions`, `CurrentLanguage`, `CurrentRevision`, `eCLocAdmin::Read`, `eCLocAdmin::ReadBinary`, `eCLocAdmin::WriteBinary`, `GetStringTableFile`, `eCLocTable`, `eCLocString`, `-nostringtable` / `nostringtable`, `Convert Strings into binary`
- retail/editor `Game.dll`: `eCLocAdmin` / `eCLocTable` / `eCLocString` / `CurrentLanguage`; строк `stringtable.ini` нет
- retail/editor `Importer.dll`: `GetStringTableFile`, `LocAdmin`; строк `stringtable.ini` нет
- `Genome.exe` / `Genome.pdb`: `eCLocAdmin`, `eCLocTable`, `GetStringTableFile`, `OnEditMenuEditStringTable`; ASCII `stringtable.ini` в этом проходе не найден
- retail/editor `SharedBase.dll`, `GUI.dll`, `GFC.dll`, `FileSystem.dll`, `Dialogs.dll`, retail `Gothic3.exe`: этих needles нет
- `Lastlog_GE3.log` 2026-12-22 23:15:33: `mounted 'Data/Strings' -> 'Data/Strings'`. Имя `Strings.pak` в этой строке не напечатано
- `WorldFile.Open` читает `.lrentdat` / `.node`, не `stringtable.ini`
- compiled сосед: [../stringtable/README.md](../stringtable/README.md)
- локальное измерение 2026-12-24

Наличие ASCII в DLL — наличие строк, не разбор кода. Имя `GetStringTableFile` не доказывает, какой именно путь возвращается. Лог монтирования не печатает имя `Strings.pak`.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Strings/stringtable.ini` | 17337206 | `8C6A423D88A30B1F2F480169228C74536DA58038BEDF89AFB519653BB50BD404` | loose контроль, 2023-10-29 00:10:07 |
| `GAME/Data/Strings.pak::stringtable.ini` | 17323708 | `EC9257EBAFBD3BA120CA2F7BDD267DA7AC022D536D5D3D3ADAEAD64EE6AD6930` | retail, DIFF vs loose |
| `GAME/Data/Strings.pak` | 5876768 | `E4047EA8CC865701C78001411A8AF2F16B7AF05131763E577312A6B3B45F65DD` | 4 entries |
| `Projects_compiled/G3_World_01/G3_World_01_StringTable.ini` | 10282 | `3FCC6883403FD9EE16C40D06383D0620E64506A78FC9A7D156BBBC0BF4338E6D` | German subset, 2010-05-25 03:17:09 |
| `Partial_decompildes/G3_World_01/G3_World_01_StringTable.ini` | 10282 | `3FCC6883403FD9EE16C40D06383D0620E64506A78FC9A7D156BBBC0BF4338E6D` | byte-identical |
| `GAME/Data/Projects_compiled.pak33::G3_World_01/G3_World_01_StringTable.ini` | 10282 | `3FCC6883403FD9EE16C40D06383D0620E64506A78FC9A7D156BBBC0BF4338E6D` | byte-identical |

Head loose/pak: `FF-FE-5B-00-4C-00-6F-00-63-00-41-00-64-00-6D-00-69-00-6E-00-5F-00-4C-00-61-00-6E-00-67-00-75-00-61-00-67-00-65-00-73-00-5D-00-0D-00-0A-00` = UTF-16 LE `[LocAdmin_Languages]\r\n`.

Head subset: `5B-4C-6F-63-41-64-6D-69-6E-5F-4C-61-6E-67-75-61-67-65-73-5D-0D-0A` = UTF-8 `[LocAdmin_Languages]\r\n`.

## 4. Структура полного INI

Файл — текст. Все измеренные полные копии: UTF-16 LE BOM, только CRLF, без `GENOMFLE`. Loose: 22262 CRLF lines, ends CRLF. Pak: 22261 lines.

Контроль, первые строки:

```
[LocAdmin_Languages]
Languages=English;Italian;French;German;Spanish;Czech;Hungarian;Polish;Russian;TRC
CurrentLanguage=English
CurrentRevision=0
[LocAdmin_Strings]
ATTRIB_ALC=Alchemy;;Alchimia;;Alchimie;;Alchemie;;Alquimia;;Alchymie;;Alkímia;;Alchemia;;Алхимия;;煉金術;
ATTRIB_DEX=Hunting skill;;Abilità nella caccia;;Compétence de chasse;;Jagdgeschick;;Habilidad de caza;;Lov;;Vadászat;;Zdolności łowieckie;;Ловкость;;狩獵技能;
```

Последняя строка обоих полных вариантов: `[LocAdmin_Revisions]`. После неё записей нет.

| Поле | Контроль | Status |
|---|---|---|
| BOM `FF FE` | да | измерение |
| `[LocAdmin_Languages]` | line 1 | измерение |
| `Languages` | 10 имён через `;` | измерение |
| `CurrentLanguage` | `English` | измерение; смысл runtime не доказан |
| `CurrentRevision` | `0` | измерение; смысл не доказан |
| `[LocAdmin_Strings]` | line 5 | измерение |
| строка ключа | `Key=` + 10 полей через `;;` + `;` | измерение |
| `[LocAdmin_Revisions]` | последняя строка, пустая | измерение |

Порядок языков INI: English, Italian, French, German, Spanish, Czech, Hungarian, Polish, Russian, TRC. Этот порядок не совпадает с порядком блоков `stringtable.bin`.

Каждая строка ключа на обоих полных вариантах заканчивается `;`. После снятия хвостового `;` и замены шести `; ;` на `;;` все строки дают ровно 10 полей: loose 22256/22256, pak 22255/22255.

Шесть строк используют `; ;` между Italian и French:

- `SVM_Orc_Warrior_Bearish_BattleWon`
- `SVM_Orc_Warrior_Hard_FriendWon`
- `SVM_Orc_Old_Calm_BattleWon`
- `SVM_Orc_Warrior_Proud_BattleWon`
- `SVM_Orc_Warrior_Dumb_FriendWon`
- `SVM_Orc_Boss_Hard_FriendWon`

Обычный `split(';;')` на этих шести строках даёт 9 полей. Это измерение текста, не доказанный escape.

Ключи уникальны, ASCII, без пробелов и без `;`. Дубликатов 0. Комментариев 0. Пустых строк 0. Строк без `=` 0. Порядок ключей не алфавитный. Префиксы идут группами: 27 runs, 22 уникальных префикса. Первые ключи `ATTRIB_*`, последние `TUT_*`.

Самая длинная строка контроля: 5699 символов, ключ `BOOKTEXTLEFT_MARCEL20080907172940`.

## 5. Ключи и языковые поля

Контроль: 22256 ключей. Pak: 22255. В pak нет `HUD_ChestLocked`.

Непустые поля контроля совпали с record count compiled `.bin` контроля: English 21260, Italian 21033, French 20998, German 22256, Spanish 21020, Czech 20953, Hungarian 21098, Polish 21519, Russian 22252, TRC 21176. German заполнен на всех 22256 ключах. Russian пуст на 4 ключах: `ATTRIBTAG_THF`, `FO_Attack_Point`, `ITEMDESC_It_Hammer_Smith`, `ITEMDESC_It_Key_Geldern`.

Значение `-` встречается как текст. На контроле dash: English 390, Italian 354, French 389, German 346, Spanish 339, Czech 134, Hungarian 389, Polish 161, Russian 314, TRC 443. Смысл `-` не назначался.

| Prefix | Ключи контроля |
|---|---:|
| `INFO` | 12217 |
| `SVM` | 4791 |
| `FO` | 2928 |
| `ITEMDESC` | 918 |
| `QUEST` | 680 |
| `HUD` | 246 |
| без `_` | 130 |
| `GO` | 80 |
| `Info` | 59 |
| прочие | остальные |

`Info_MD*` — отдельная группа из 59 ключей, не те же строки, что `INFO_*`.

На контроле 50 ключей содержат литерал `\\n` как два символа. Настоящих CR/LF внутри полей нет.

Управляющие символы контроля, все в TRC:

| Ключ | Код |
|---|---|
| `INFO_BPANKRATZ31163` | U+0002 в конце |
| `INFO_BPANKRATZ320060211183545_3` | U+0002 в конце |
| `INFO_FILLER798` | U+0002 в конце |
| `SVM_Hum_Elite_Proud_YouKnowTheAnswer` | U+0002 в конце |
| `SVM_Orc_Old_Calm_Teach_HeavyArmor_00` | U+0002 в конце |
| `SVM_Rhobar_BetYouAreResponsibleForThatToo` | U+000C внутри `我敢打賭，你也要為\x0c那」負起責任！` |

Те же 6 ключей есть в pak. Смысл U+0002 / U+000C не назначался.

Первый ключ `ATTRIB_ALC`, контроль English `Alchemy`. Ключ `SVM_Zuben_Good` English `Good!`. `HUD_ChestLocked` есть только в loose.

## 6. Сверка loose и pak

Заголовок языков совпал. Общих ключей 22255. Только loose: `HUD_ChestLocked`. Только pak: 0. Общих ключей с разным текстом: 417.

Поля 417 ключей, loose → pak:

| Изменение | Поля |
|---|---:|
| текст → другой текст | 279 |
| `-` → пусто | 134, все Czech |
| текст → `-` | 104 |
| пусто → `-` | 1, `ITEMDESC_It_Hammer_Smith` Russian |
| `-` → текст | 1, `FO_DriveAway` TRC |

По языкам поля: English 43, Italian 38, French 6, German 13, Spanish 13, Czech 139, Hungarian 9, Polish 14, Russian 238, TRC 6.

Pak Czech dash 0, empty 1437. Loose Czech dash 134, empty 1303. Это согласуется с 134 полями `-` → пусто.

Пример текстового отличия: `FO_Ali_Chest` loose German `Alis Truhe`, pak `Truhe`.

Почему loose 2023 отличается от retail pak, этот проход не устанавливает.

## 7. Маленький `G3_World_01_StringTable.ini`

Это не копия полного `stringtable.ini`.

| Поле | Значение | Status |
|---|---|---|
| encoding | UTF-8 без BOM, CRLF, 78 lines | измерение |
| `Languages` | `German` | измерение |
| `CurrentLanguage` | `German` | измерение |
| `CurrentRevision` | нет | измерение |
| `[LocAdmin_Revisions]` | нет | измерение |
| ключи | 74, unique | измерение |
| строка | `Key=Key;HEX;` | измерение |

`HEX` на всех 74 строках — чётное hex UTF-16 LE без завершающего NUL. Decode успешен 74/74. Пример: `GO_GoldGiven=GO_GoldGiven;47006f006c00640020006700650067006500620065006e00;` → `Gold gegeben`. Последний ключ `attr.full.name.Intelligence` → `Intelligenz`. Один ключ содержит пробел: `trait.full.name.Lockpick 3`.

Из 74 ключей 39 есть в полном loose INI, 35 нет. Среди 39 общих German совпал на 28, отличается на 11. Пример: `SKALVERAM321` loose `Ich suche zwei Bananen.`, subset `Berichte dem Jäger\r\n`. Subset датирован 2010-05-25 и не является срезом текущего полного INI.

Живой `D:\Gothic 3\Data\Projects_compiled` этот файл не держит. `Projects_compiled.pak33` держит ту же копию, что editor Data.

## 8. Pak

`Strings.pak` 5876768 байт, SHA `E4047EA8CC865701C78001411A8AF2F16B7AF05131763E577312A6B3B45F65DD`, LastWriteTime 2026-12-15 16:21:55. Entries 4:

| Entry | Size | Packed | Comp |
|---|---:|---:|---:|
| `stringtable.ini` | 17323708 | 5854620 | 2 |
| `SVMAdmin.dat` | 28215 | 7007 | 2 |
| `SVMTable.ini` | 3948 | 3948 | 0 |
| `TeacherSVMs.dat` | 36038 | 10449 | 2 |

`stringtable.bin` в `Strings.pak` нет. Encryption 0. `Strings.p00` / `.cpt` нет.

`Projects_compiled.pak33` содержит `G3_World_01/G3_World_01_StringTable.ini` 10282, packed 2573, zlib, hash совпал с loose subset. `p00_33` содержит `stringtable.bin`, не INI.

Остальные просмотренные тома содержат 0 `*stringtable*`: `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Speedtrees.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `gui.pak`, `Projects_compiled.cp33`.

## 9. Decoder status

Отдельного `stringtable.ini` reader в `GenomeWorldEditor.Vortice.Formats` и WPF нет. Поиск `stringtable` / `.ini` в WPF `.cs` совпадений не дал.

`WorldFile.Open`:

| Файл | Результат |
|---|---|
| loose / pak `stringtable.ini` | `old/unsupported format (need GENOMFLE)` |
| loose / pak33 `G3_World_01_StringTable.ini` | `old/unsupported format (need GENOMFLE)` |
| соседний `stringtable.bin` | `node version not supported: 0x1` |

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 341504 байт, SHA-256 `0F840A8D93F7E74A1DAC4558936237A19479C7B5CFEF910B459BF1F11D5652D9`. Парсер не менялся.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| полный INI UTF-16 LE BOM + CRLF | loose и pak |
| секции Languages / Strings / пустая Revisions | оба полных варианта |
| языков 10, тот же список | оба |
| хвостовой `;` на строке ключа | 22256/22256 и 22255/22255 |
| 10 полей после ремонта `; ;` | все ключи обоих вариантов |
| дубликаты ключей | 0 |
| pak vs loose hash | DIFF |
| subset hash трёх копий | MATCH |
| subset = полный INI | нет |
| `WorldFile.Open` Success | 0 |

## 11. Opaque / unknown

- Смысл `CurrentLanguage` / `CurrentRevision=0`.
- Почему `[LocAdmin_Revisions]` пустая.
- Смысл значения `-` и пустого поля.
- Почему шесть строк пишут `; ;` вместо `;;`.
- Смысл U+0002 и U+000C в TRC.
- Какой файл читает runtime: loose INI, pak INI, `.bin` или путь из `GetStringTableFile`.
- Почему editor loose INI 2023 года отличается от retail pak на 417 ключах и без `HUD_ChestLocked`.
- Зачем нужен world subset 2010 года и почему 11 общих German строк не совпали с текущим полным INI.

## 12. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но `stringtable.ini` cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, encoding/BOM/CRLF, разбор секций и 10 полей, сверка loose/pak, decode world subset, listing `Strings.pak` и остальных томов, `WorldFile.Open`, DLL strings. Writer нет. Round-trip не измерялся.

## 13. Open questions

- Должен ли Formats получить reader `stringtable.ini`.
- Нужен ли отдельный reader `.bin`, если редактор открывает INI.
- Какой вариант использует runtime: loose 2023 или retail pak.
- Как runtime использует пустую `LocAdmin_Revisions`.
- Какой следующий leftover: `Strings\SVMTable.ini`.

## 14. История

- 2026-12-24: измерены loose/pak `stringtable.ini`, world subset и отсутствие Formats reader; паспорт первого прохода. Compiled `.bin` заново не разбирался. Парсер не менялся.
