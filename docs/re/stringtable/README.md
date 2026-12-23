# STRINGTABLE — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `stringtable.bin`. Раскладка контейнера и языковых блоков измерена на двух вариантах: loose Data и `Projects_compiled.p00_33`. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. `stringtable.bin` — локализация, не таблица классов `.lrentdat`.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), читаемый сосед [../stringtable-ini/README.md](../stringtable-ini/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), отличие от `.lrentdat` [../lrentdat/README.md](../lrentdat/README.md).

## 1. Scope и варианты

`stringtable.bin` — compiled localization store. Читаемая соседняя форма — UTF-16 INI `stringtable.ini`.

Локальный поиск 2026-12-23 по именам `*stringtable*`:

| Корень | Что найдено |
|---|---|
| `D:\Data\Data\Projects_compiled\stringtable.bin` | контроль, 17513408 |
| `D:\Data\Data\Strings\_stringtable.bin` | byte-identical |
| `D:\Data\testLevel\Projects_compiled\stringtable.bin` | byte-identical |
| `D:\Gothic 3\Data\Projects_compiled\stringtable.bin` | byte-identical |
| `D:\Gothic 3\Data\Projects_compiled.p00_33` | другой вариант, 17498823 |
| `D:\Gothic 3\Data\Strings.pak` | `stringtable.ini`, не `.bin` |
| `D:\GWE` | 0 |

`Projects_compiled.pak33` и `cp33` `stringtable.bin` не содержат. `D:\Data\Data\stringtable.bin` нет. Editor tree использует `D:\Data\Data\Projects_compiled\stringtable.bin`.

Два измеренных `.bin` варианта:

| Вариант | Size | SHA-256 | tableOff | table count | языки / ключи |
|---|---:|---|---:|---:|---|
| loose Data / live game | 17513408 | `28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB` | 16871388 | 22266 | 10 / 22256 |
| `Projects_compiled.p00_33` | 17498823 | `B8B8139CEE20594B9F5E624A81A707B5F84A937BEFF39D54E0A7B63727024F96` | 16856820 | 22265 | 10 / 22255 |

Оба варианта имеют один каркас: GENOMFLE, wrap `1`, U16 `1`, U8 `1`, U32 language count `10`, затем 10 языковых блоков, 13 байт trailer, таблица до EOF.

## 2. Источники знаний

- retail/editor `Engine.dll`: `Data/Strings/stringtable.ini`, `eCLocAdmin::Read`, `eCLocAdmin::ReadBinary`, `eCLocAdmin::WriteBinary`, `GetStringTableFile`, `LocAdmin_Languages`, `LocAdmin_Strings`, `eCLocTable`, `eCLocString`, `-nostringtable` / `nostringtable`, `Convert Strings into binary`
- retail/editor `Game.dll`: `eCLocAdmin`, `eCLocTable`, `eCLocString`; строк `stringtable.bin` / `stringtable.ini` нет
- `Genome.exe` / `Genome.pdb`: `eCLocAdmin`, `eCLocTable`, `GetStringTableFile`, `OnEditMenuEditStringTable`; строк `stringtable.bin` нет
- `SharedBase.dll` retail: этих строк нет
- `WorldFile.Open` читает `.lrentdat` / `.node`, не `stringtable.bin`
- соседний корпус: `D:\Data\Data\Strings\stringtable.ini` и `Strings.pak::stringtable.ini`
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Имя `GetStringTableFile` не доказывает, какой именно путь возвращается.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/stringtable.bin` | 17513408 | `28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB` | контроль |
| `Strings/_stringtable.bin` | 17513408 | `28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB` | byte-identical |
| `GAME/Data/Projects_compiled/stringtable.bin` | 17513408 | `28016ACD9E3831DB8A224353A5F735E1D9C80BCEC91F745C9AA4DF13D6C070CB` | byte-identical |
| `GAME/Data/Projects_compiled.p00_33::stringtable.bin` | 17498823 | `B8B8139CEE20594B9F5E624A81A707B5F84A937BEFF39D54E0A7B63727024F96` | второй вариант |
| `Strings/stringtable.ini` | 17337206 | `8C6A423D88A30B1F2F480169228C74536DA58038BEDF89AFB519653BB50BD404` | UTF-16 LE BOM, 22256 ключей |
| `GAME/Data/Strings.pak::stringtable.ini` | 17323708 | `EC9257EBAFBD3BA120CA2F7BDD267DA7AC022D536D5D3D3ADAEAD64EE6AD6930` | UTF-16 LE BOM, 22255 ключей |
| `Projects_compiled/G3_World_01/G3_World_01_StringTable.ini` | 10282 | `3FCC6883403FD9EE16C40D06383D0620E64506A78FC9A7D156BBBC0BF4338E6D` | маленький German subset, 74 ключа |

Loose `stringtable.ini`: `Languages=English;Italian;French;German;Spanish;Czech;Hungarian;Polish;Russian;TRC`, `CurrentLanguage=English`, `CurrentRevision=0`. Pak INI тот же список языков. В pak нет ключа `HUD_ChestLocked`. Общих ключей с разным текстом: 417.

## 4. Структура контейнера

Все многобайтные поля little-endian.

Hex контроля, первые 64 байта:

`47-45-4E-4F-4D-46-4C-45-01-00-DC-6F-01-01-01-00-01-0A-00-00-00-00-00-02-00-00-00-01-1C-52-00-00-01-00-01-00-0C-00-A1-00-42-00-69-00-65-00-6E-00-21-00-00-00-02-00-01-00-3A-00-A1-00-4E-00-6F-00`

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 8 | `GENOMFLE` | | измерение |
| 8 | 2 | wrapper version | `1` | измерение |
| 10 | 4 | tableOff | `16871388` | измерение |
| 14 | 2 | U16 | `1` | измерение; смысл не доказан |
| 16 | 1 | U8 | `1` | измерение; смысл не доказан |
| 17 | 4 | language count | `10` | измерение |
| 21 | | 10 языковых блоков | | измерение |
| 16871375 | 13 | trailer | `00 00 00 00 F8 56 F8 56 01 00 00 00 00` | R |
| 16871388 | 4 | `DEADBEEF` | `EF BE AD DE` | измерение |
| 16871392 | 1 | table flag | `1` | измерение |
| 16871393 | 4 | table count | `22266` | измерение |

Таблица доходит до EOF. На контроле 22266 уникальных непустых строк: 10 имён языков и 22256 ключей. Имена языков стоят не подряд: `[0] Spanish`, `[21021] French`, `[21029] German`, `[22259] Czech`, `[22260] Russian`, `[22261] Polish`, `[22262] Italian`, `[22263] TRC`, `[22264] English`, `[22265] Hungarian`.

`WorldFile.Open` на контроле: `node version not supported: 0x1`. Reader видит на offset 14 U16 `1`, не node version `0x53`.

## 5. Языковой блок

Каждый блок начинается 11-байтным заголовком:

| Size | Поле | Контроль, первый блок | Status |
|---:|---|---|---|
| 2 | U16 table index имени языка | `0` = `Spanish` | измерение |
| 2 | U16 | `2` | измерение; на всех 20 блоках двух вариантов равно `2` |
| 2 | U16 повтор table index имени | `0` | измерение |
| 1 | U8 | `1` | измерение; на всех 20 блоках равно `1` |
| 4 | U32 record count | `21020` | измерение |

Дальше `count` записей:

| Size | Поле | Status |
|---:|---|---|
| 2 | U16 key index в таблице | измерение |
| 2 | U16 field | на всех записях контроля `1`; смысл не доказан |
| 2 | U16 byte length UTF-16 текста | измерение |
| N | UTF-16 LE текст без NUL | измерение |
| 2 | U16 extra length | обычно `0` |
| extra | extra bytes | на контроле 6 записей Italian, extra `2`, payload `20 00` |

Порядок языков контроля: Spanish, French, German, Czech, Russian, Polish, Italian, TRC, English, Hungarian.

| Язык | Records | Первый ключ / текст | Status |
|---|---:|---|---|
| Spanish | 21020 | `SVM_Zuben_Good` / `¡Bien!` | измерение |
| French | 20998 | `SVM_Zuben_Good` / `Bien!` | измерение |
| German | 22256 | `SVM_Zuben_Good` / `Gut!` | измерение |
| Czech | 20953 | `SVM_Zuben_Good` / `Dobře!` | измерение |
| Russian | 22252 | `SVM_Zuben_Good` / `Хорошо!` | измерение |
| Polish | 21519 | `SVM_Zuben_Good` / `Dobrze!` | измерение |
| Italian | 21033 | `SVM_Zuben_Good` / `Bene!` | измерение |
| TRC | 21176 | `SVM_Zuben_Good` / `好！` | измерение |
| English | 21260 | `SVM_Zuben_Good` / `Good!` | измерение |
| Hungarian | 21098 | `SVM_Zuben_Good` / `Jó!` | измерение |

Всего на контроле 213565 записей. Пустых текстов 0. Key index указывает на строку таблицы и не указывает на имя языка. На Spanish ID идут подряд `1..21020`. На остальных языках ID уникальны, но не отсортированы.

`p00_33` использует тот же каркас, другой порядок языков: Italian, English, French, Russian, German, Czech, Spanish, Polish, TRC, Hungarian. Первый ключ `SVM_Zuben_ThisTimeYoureLucky`. Italian records 21032, тоже 6 extra `20 00`.

Trailer контроля: U32 `0`, затем дважды U16 `22264` (`English`), U8 `1`, U32 `0`. Trailer `p00_33`: дважды U16 `22258` (`German`). Смысл trailer не доказан.

## 6. Сверка с `stringtable.ini`

Отдельный паспорт читаемого INI: [../stringtable-ini/README.md](../stringtable-ini/README.md). Ниже — только сверка compiled контроля с loose INI.

Ключи таблицы контроля совпали с 22256 ключами loose INI.

После обычного split по `;;` English совпал на всех 21260 записях. Шесть INI-строк используют `; ;` между Italian и French:

- `SVM_Orc_Warrior_Bearish_BattleWon`
- `SVM_Orc_Warrior_Hard_FriendWon`
- `SVM_Orc_Old_Calm_BattleWon`
- `SVM_Orc_Warrior_Proud_BattleWon`
- `SVM_Orc_Warrior_Dumb_FriendWon`
- `SVM_Orc_Boss_Hard_FriendWon`

На этих шести Italian-записях binary хранит текст без `; `, extra length `2`, extra `20 00`. После отдельного разбора этих шести строк тексты совпали на всех языках, кроме одного TRC ключа.

Единственное оставшееся расхождение: `SVM_Rhobar_BetYouAreResponsibleForThatToo`. Loose INI обрывает TRC на `我敢打賭，你也要為`. Binary хранит `我敢打賭，你也要為\x0c那」負起責任！`. Других записей с U+000C на контроле нет.

Для каждого языка отсутствующие в binary ключи — это пустые поля loose INI. Непустой ключ без записи не найден. Значение `-` в binary сохраняется как текст `-`.

Порядок языков INI и порядок блоков `.bin` не совпадают.

## 7. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| уникальных loose `.bin` SHA | 1, четыре byte-identical копии |
| `p00_33` SHA совпал с loose | нет |
| `GENOMFLE` + wrap `1` | да, оба варианта |
| language count `10` | да, оба варианта |
| таблица до EOF | да, оба варианта |
| языковой header 11 байт, повтор имени, U16 `2`, U8 `1` | 20/20 блоков |
| record field `1` | все записи обоих вариантов |
| extra length не `0` | 6 Italian записей на каждом варианте |
| `WorldFile.Open` Success | 0 |

## 8. Opaque / unknown

- Смысл U16 `1` на offset 14 и U8 `1` на offset 16.
- Смысл U16 `2` и U8 `1` в языковом заголовке.
- Смысл record field `1`.
- Смысл extra length и extra `20 00`.
- 13 байт trailer и повтор индекса имени языка.
- Почему `p00_33` отличается от loose Data и от live loose файла.
- Какой путь возвращает `eCLocAdmin::GetStringTableFile`.

## 9. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, hex header, разбор таблицы и 10 языковых блоков на двух вариантах, сверка с INI, hash `p00_33` / `Strings.pak`, `WorldFile.Open`. Writer `stringtable.bin` нет. Round-trip не измерялся.

## 10. Open questions

- Какой файл читает runtime: loose `Projects_compiled/stringtable.bin`, `_stringtable.bin` или путь из `GetStringTableFile`.
- Нужен ли отдельный reader `.bin`, если редактор уже открывает `stringtable.ini`.
- Почему live game loose `.bin` совпал с editor Data, а `p00_33` нет.

## 11. История

- 2026-12-23: измерены loose и `p00_33` варианты `stringtable.bin`, паспорт первого прохода. Соседний INI использован только как читаемый корпус.
- 2026-12-24: добавлена ссылка на отдельный паспорт [../stringtable-ini/README.md](../stringtable-ini/README.md). Раскладка `.bin` не пересматривалась.
