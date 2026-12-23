# COMPILEDINFOS — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `compiledinfos_*.bin`. Раскладка рабочего файла `G3_World_01` измерена на 4591 записи `gCInfo_PS`. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Раскладка `.info` как INI описана отдельно в [../info/README.md](../info/README.md); этот паспорт использует `.info` как соседний читаемый корпус.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), соседний `.info` [../info/README.md](../info/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope и варианты

`compiledinfos_*.bin` — compiled store диалогов/info мира. Читаемая соседняя форма — INI `.info` под `D:\Data\Data\Infos\G3_World_01`.

Локальный поиск 2026-12-23 по имени `*compiledinfos*.bin`:

| Корень | Count |
|---|---:|
| `D:\Data` | 5 |
| `D:\Gothic 3` | 2 |
| `D:\GWE` | 0 |

| Вариант | Size | SHA-256 | Count / класс |
|---|---:|---|---|
| пустой stub | 29 | `DAEDE07204AD8E34EF792F3502AD7DC63390E4B404CB46A26D19D8EAAAE5DEB9` | count 0, таблицы строк нет |
| рабочий `G3_World_01` | 4432595 | `B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310` | 4591 `gCInfo_PS` |
| `Projects_compiled.cp33` | 4432595 | `87215F9948F39C728A8797B68FA6F4E5F322E5E3018D06B88776CC23AE80BAC8` | тот же каркас, 61 запись отличается |

Живые loose файлы `D:\Gothic 3\Data\Projects_compiled\compiledinfos_G3_StartUp.bin` и `compiledinfos_G3_World_01.bin` — оба stub 29 байт. Полный retail world-файл лежит в `D:\Data\Data\Projects_compiled`, в `D:\Data\Data\Infos\_compiledinfos_G3_World_01.bin` и в `Projects_compiled.p00_33`.

`D:\Data\testLevel\Projects_compiled` держит два stub. `Projects_compiled.pak33` содержит только stub `compiledinfos_G3_StartUp.bin`.

## 2. Источники знаний

- ASCII `compiledinfos`, `compiledinfos_%s.bin`, `gCInfo_PS`, `gCInfoScript_PS`, `gCInfoScriptLine_PS`, `gEInfoCondType`, `gEInfoType`, `.info` в retail `Game.dll` и editor `Game.dll`
- retail `Game.dll`: `Data/Infos/` + `compiledinfos_%s.bin`, `%s/%s_info_%s.info`, `noinfos`, `skipped reading infos`, `gCInfoManager_PS`
- editor `Game.dll`: те же `compiledinfos_%s.bin` / `.info` строки и `gCInfoManager_PS`
- `Genome.exe` и `Genome.pdb`: `gCInfo_PS`, script-классы, enum; строки `compiledinfos` там нет
- `Engine.dll` retail/editor: `InfoScript`; строк `compiledinfos` / `gCInfo_PS` нет
- `SharedBase.dll` retail/editor: этих строк нет
- `WorldFile.Open` читает `.lrentdat` / `.node`, не compiledinfos
- локальное измерение 2026-12-23
- соседний корпус `.info`: 4591 файл

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена `gEInfoCondType` / `gEInfoType` не задают смысл числового payload.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/compiledinfos_G3_StartUp.bin` | 29 | `DAEDE07204AD8E34EF792F3502AD7DC63390E4B404CB46A26D19D8EAAAE5DEB9` | stub |
| `Projects_compiled/compiledinfos_G3_World_01.bin` | 4432595 | `B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310` | рабочий контроль |
| `Infos/_compiledinfos_G3_World_01.bin` | 4432595 | `B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310` | byte-identical рабочему контролю |
| `GAME/Data/Projects_compiled/compiledinfos_G3_World_01.bin` | 29 | `DAEDE07204AD8E34EF792F3502AD7DC63390E4B404CB46A26D19D8EAAAE5DEB9` | живой stub |
| `GAME/Data/Projects_compiled.p00_33::compiledinfos_G3_World_01.bin` | 4432595 | `B4BDA449835C61D5A300BD54FEFD6D52A35EB9D2CCC1011FCEB9762763913310` | совпадает с loose Data |
| `GAME/Data/Projects_compiled.cp33::compiledinfos_G3_World_01.bin` | 4432595 | `87215F9948F39C728A8797B68FA6F4E5F322E5E3018D06B88776CC23AE80BAC8` | тот же size, другой hash |
| `GAME/Data/Projects_compiled.pak33::compiledinfos_G3_StartUp.bin` | 29 | `DAEDE07204AD8E34EF792F3502AD7DC63390E4B404CB46A26D19D8EAAAE5DEB9` | stub |

Контрольные записи рабочего файла: первая `BPANKRATZ30`, вторая контрольная `NEWM1001`.

## 4. Структура stub

Все многобайтные поля little-endian.

Hex stub: `47454e4f4d464c45010014000000010000000000efbeadde0100000000`

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 8 | `GENOMFLE` | | измерение |
| 8 | 2 | wrapper version | `1` | измерение |
| 10 | 4 | tableOff | `20` | измерение |
| 14 | 2 | prefix U16 | `1` | измерение |
| 16 | 4 | count U32 | `0` | измерение |
| 20 | 4 | `DEADBEEF` | `EF BE AD DE` | измерение |
| 24 | 1 | table flag | `1` | измерение |
| 25 | 4 | table count | `0` | измерение |

Таблица stub доходит до EOF. Записей `gCInfo_PS` нет.

## 5. Структура рабочего файла

Рабочий контроль: `Projects_compiled/compiledinfos_G3_World_01.bin`.

После 14-байтного GENOMFLE идёт prefix списка: U16 `1` + U32 count. Первая запись начинается на offset 20.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 14 | GENOMFLE wrapper, tableOff | tableOff=3962915 | измерение |
| 14 | 2 | prefix U16 | `1` | измерение |
| 16 | 4 | число записей | `4591` | измерение |
| 20 | 3962895 | 4591 объектов `gCInfo_PS` | consumed до tableOff | измерение корпуса |
| 3962915 | … | таблица `DEADBEEF` до EOF | 19868 строк, flag 1 | измерение |

Walk 4591 записей: fail 0, конец 3962915 = tableOff. Класс на всех `gCInfo_PS`. Header на всех `01 00 01 01 00 01`, затем `01 00 00`. Version `0x53` / `0x53`. Property list `0x1E`, count 32. Хвост записи `01 00`. Имена записей уникальны. Body size 498..4867. `InfoScript` size 56..4417.

Одна пустая строка таблицы: индекс `11`. Первые строки: `[0] gCInfo_PS`, `[1] Name`, `[2] bCString`, `[3] BPANKRATZ30`. Последние строки `SUPERNOVA7337`..`SUPERNOVA7341`. В payload нет `DEADBEEF` и `DEADC0DE`. `GENOMFLE` только в начале файла.

### 5.1 Запись `gCInfo_PS`

Контроль `BPANKRATZ30`, offset 20, body 585.

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 20 | 6 | header | `01 00 01 01 00 01` | C |
| 26 | 2 | имя класса | индекс `0` = `gCInfo_PS` | измерение корпуса |
| 28 | 3 | header | `01 00 00` | C |
| 31 | 2 | object version | `0x53` | C |
| 33 | 2 | property system | `0x53` | C |
| 35 | 4 | размер тела | `585` | измерение контроля |
| 39 | 2 | property list version | `0x1E` | C |
| 41 | 4 | propertyCount | `32` | измерение корпуса |
| 45 | … | 32 свойства | см. ниже | измерение корпуса |
| 622 | 2 | хвост | `01 00` | C |

При property system `0x53` имя объекта и 20-байтный skip не читаются.

На всех 4591 записях имена и типы 32 свойств одинаковы:

| # | Имя | Тип |
|---:|---|---|
| 0 | `Name` | `bCString` |
| 1 | `SortID` | `long` |
| 2 | `Owner` | `bCString` |
| 3 | `InfoGiven` | `bool` |
| 4 | `Parent` | `bCString` |
| 5 | `Quest` | `bCString` |
| 6 | `ConditionType` | `bTPropertyContainer<enum gEInfoCondType>` |
| 7 | `Type` | `bTPropertyContainer<enum gEInfoType>` |
| 8 | `GoldCost` | `long` |
| 9 | `ConditionOwnerNearEntity` | `bCString` |
| 10 | `ConditionPlayerKnows` | `bTObjArray<class bCString>` |
| 11 | `ConditionItemContainer` | `bCString` |
| 12 | `CondItems` | `bTObjArray<class bCString>` |
| 13 | `CondItemAmounts` | `bTValArray<unsigned long>` |
| 14 | `CondSecondaryNPC` | `bTObjArray<class bCString>` |
| 15 | `CondSecondaryNPCStatus` | `bTValArray<unsigned long>` |
| 16 | `TeachSkill` | `eCTemplateEntityProxy` |
| 17 | `TeachAttrib` | `bCString` |
| 18 | `TeachAttribValue` | `long` |
| 19 | `ClearChildren` | `bool` |
| 20 | `Permanent` | `bool` |
| 21 | `Folder` | `bCString` |
| 22 | `ConditionPlayerKnowsNot` | `bTObjArray<class bCString>` |
| 23 | `CondWearsItem` | `bTObjArray<class bCString>` |
| 24 | `CondHasSkill` | `bTObjArray<class bCString>` |
| 25 | `CondReputGroup` | `bTObjArray<class bCString>` |
| 26 | `CondReputAmount` | `bTObjArray<unsigned long>` |
| 27 | `CondReputRelation` | `bTObjArray<class bCString>` |
| 28 | `CondPAL` | `bTObjArray<class bCString>` |
| 29 | `CondPlayerPartyMember` | `bTObjArray<class bCString>` |
| 30 | `SuppressLog` | `bool` |
| 31 | `InfoScript` | `bTPropertyObject<class gCInfoScript_PS,class bCObjectRefBase>` |

Каждое свойство: U16 name, U16 type, U16 version `0x1E`, I32 size, payload. На корпусе `bCString` всегда size 2, `long` size 4, `bool` size 1. `bCString` хранит U16-индекс таблицы.

Контроль `BPANKRATZ30`: `Name=BPANKRATZ30`, `SortID=9`, `Owner=PC_Hero`, `InfoGiven=00`, `Parent`/`Quest` пустые индекс 11, `ConditionType` `01 00 33 00 00 00`, `Type` `01 00 03 00 00 00`, `GoldCost=0`, `Folder=PC_Hero/`, `InfoScript` size 145.

Контроль `NEWM1001`: `SortID=4601`, `Owner=Lardo`, `Quest=Lardo_SpellQuestTest`, `ConditionType` `01 00 03 00 00 00`, `Type` `01 00 03 00 00 00`, `Folder=Myrtana/Ardea_City/`, `ConditionPlayerKnows` count 1 строка `LardoQuest`.

### 5.2 Enum payload

`ConditionType` и `Type` на корпусе всегда size 6. Байты вида `01 00 xx xx 00 00`. U16 на offset 2 совпал с `.info` `ConditionType` / `InfoType` на всех 4591 файлах. Это измерение соответствия числу в INI, не расшифровка enum.

`ConditionType`: 36 уникальных payload, самый частый `01 00 03 00 00 00` ×1723.  
`Type`: 7 уникальных payload, самый частый `01 00 03 00 00 00` ×3808.

### 5.3 Массивы

Пустой массив на корпусе всегда 5 байт `01 00 00 00 00`: flag `1` + U32 count `0`. Таких payload 56746.

Непустой `bTObjArray<class bCString>`: flag `1`, U32 count, затем count штук U16-индексов. Size = 5 + 2×count.

Непустой `bTValArray<unsigned long>`: flag `1`, U32 count, затем count штук U32. Size = 5 + 4×count.

Контроль nonempty string array: `BPANKRATZ31000` `ConditionPlayerKnows` `01 01 00 00 00 41 00` → `Fedor_WantsArenaFightWithMarik`.  
Контроль item/amount: `BPANKRATZ31343` `CondItems` → `It_FiremageCup`, `CondItemAmounts` `01 01 00 00 00 01 00 00 00`.

### 5.4 `TeachSkill`

На 4482 записях payload `01 00 00` size 3. На 109 записях size 23: `01 00 01` + 16 байт + `00 00 00 00`. Уникальных 16-байтных полей 103. В `.info` непустой `TeachSkill` тоже 109 файлов. Смысл 16 байт не доказан; как GUID не утверждается.

### 5.5 Прочие измеренные payload

- `InfoGiven` = `00` на всех 4591
- `Permanent` `00` ×4132 / `01` ×459
- `ClearChildren` `00` ×4340 / `01` ×251
- `SuppressLog` `00` ×4590 / `01` ×1, запись `NEWM1003`
- пустой `Parent` 3292
- `GoldCost` 0 на 4365 записях, 30 уникальных значений

### 5.6 Nested `InfoScript`

Payload `InfoScript` не начинается с обычного 6-байтного property-object header и не хранит имя класса. На всех 4591: version `0x53`, затем U32 declared size, `declared size + 6 = payload size`. Property list `0x1E`, 3 свойства: `InfoScriptLines`, `CurrentScriptLine:int`, `ScriptIsRunnig:bool`. Хвост nested на всех `02 00 0b 00`. Индекс `0x0b` = пустая строка таблицы. Смысл `02 00` не доказан.

На всех 4591 контрольных измерениях nested: `CurrentScriptLine` payload `ff ff ff ff`, `ScriptIsRunnig` `00`. Смысл этих runtime-полей не доказан.

Контроль `BPANKRATZ30`: nested size 145, declared 139, `InfoScriptLines` size 94, одна строка.

### 5.7 Script line `gCInfoScriptLine_PS`

17838 строк, fail 0. На всех строках header `01 00 01 53 00` + U32 body size `80`. Это не header `01 00 01 01 00 01`. Имени класса в строке нет. Property list `0x1E`, 6 свойств: `Command`, `Entity1`, `Entity2`, `ID1`, `ID2` как `bCString`, `Text` как `eCLocString` size 2. Хвост строки `01 00`.

`eCLocString` size 2 на контролях — U16-индекс таблицы: `BPANKRATZ30` → `[58] BPANKRATZ31`; `NEWM1001` → `Info_MD001`, `Info_MD002`.

Число строк на запись: 0×1 (`SKALVERAM3892`), 1×577, 2×900, 3×781, 4×802, 5×613, максимум 49 (`BPANKRATZ31832`). Команд 60 уникальных; чаще всего `Say` 12547, `SetGameEvent` 1354, `Description` 623, `Give` 584, `SaySVM` 467, `GiveXP` 346, `End` 271, `SetRoutine` 247.

Контроль первой строки `BPANKRATZ30`: `Command=Description`, `Entity1=player`, остальные строки пустые, `Text=BPANKRATZ31`.

## 6. Соседний `.info`

`D:\Data\Data\Infos\G3_World_01`: 4591 `.info`. Множество `Name` совпало с compiled без пропуска. Порядок compiled не равен порядку имён файлов.

Одно отличие регистра filename vs `Name`: файл `KRONOS1_info_G3_World_01.info`, `Name=Kronos1`. Compiled хранит `Kronos1`.

Сверка скаляров 4591: missing 0. `ConditionType` / `InfoType` совпали с U16 payload на всех 4591. Расхождения ключей:

- 95 `.info` без ключа `Permanent`; compiled на всех 95 хранит `00`
- 37 `.info` с голым ключом `GoldCost` без `=`; compiled на всех 37 хранит `0`
- `SuppressLog` есть только в `NEWM1003_info_G3_World_01.info` как `true`; compiled `NEWM1003` хранит `01`
- файл `FILLER47_info_G3_World_01.info` начинается с `y[Info]`; compiled запись `FILLER47` при этом читается

Сверка непустых `InfoScript_Texts` с compiled `Text`: 4588 совпали, 3 расхождения. На `FILLER256`, `FILLER576`, `NEWM0014` compiled повторяет последний text key на хвостовых командах `Give` / `SetGameEvent` / `GiveXP`, а `.info` этот повтор не пишет. Команды, entities и ID на этих трёх файлах совпали.

`.info` использует имена `InfoType`, `CondOwnerNearEntity`, `CondPlayerKnows`, `CondSecondaryNPCstates`. Compiled хранит `Type`, `ConditionOwnerNearEntity`, `ConditionPlayerKnows`, `CondSecondaryNPCStatus`.

## 7. Вариант `Projects_compiled.cp33`

Decoded `compiledinfos_G3_World_01.bin` из `cp33`: тот же size 4432595, tableOff 3962915, count 4591, та же таблица 19868 строк, walk fail 0, 17838 строк скрипта. Имена и порядок записей совпали с loose.

Отличие от loose/p00: 125 байт в 65 runs, 61 запись. Поля: `GoldCost` 60, `Parent` 4, `InfoScript` 1.

На всех 60 отличиях `GoldCost` значение `.info` совпало с loose/p00 и не совпало с cp33. Примеры: `FILLER433` loose/info 5000, cp33 7500; `FILLERX224` loose/info 5000, cp33 15000.

`Parent`: `FILLERX224` loose/info `FILLERX219`, cp33 `FILLERX226`; `FILLERX229` loose/info `FILLERX226`, cp33 `FILLERX219`; `FILLERX266` loose/info `FILLERX270`, cp33 `FILLERX277`; `FILLERX271` loose/info `FILLERX277`, cp33 `FILLERX270`.

`KALVERAMX229`: один байт `InfoScript`, индекс `Entity1` `52`=`player` в loose против `11`=пустая строка в cp33. Текущий loose `.info` и `Infos.pak` хранят `InfoScript_Entities1=player` и совпали с loose compiledinfos. `Infos.cpt` хранит голое `InfoScript_Entities1` и совпал с пустым значением cp33. Ранее записанное утверждение, что `.info` `InfoScript_Entities1` пуст, текущими байтами loose/`Infos.pak` не подтверждается.

Почему cp33 отличается от p00/loose, этот проход не устанавливает.

## 8. String tables и remapping

Рабочий файл хранит имена класса, свойств, типов и строковые значения как U16-индексы во внешнюю GENOMFLE-таблицу. Stub таблицу строк не содержит.

## 9. References / GUID

Отдельного GUID записи compiledinfos на этом проходе не измерялось. `TeachSkill` type `eCTemplateEntityProxy` на 109 записях хранит 16-байтное поле; разрешение этого поля к `.tple` не выполнялось.

`Parent` / `Quest` / `Owner` — строки, не разрешённые указатели.

## 10. Failure cases

`WorldFile.Open` на рабочем файле и на stub: `node version not supported: 0x1`. На offset 14 reader видит prefix `01 00`, не `GENOMEDL` и не node version `0x53`.

Отдельного reader compiledinfos в `GenomeWorldEditor.Vortice.Formats` нет.

## 11. Opaque / unknown

- Смысл prefix U16 `1`.
- Смысл байт property-object header кроме измеренных значений.
- Смысл хвоста записи `01 00` и nested хвоста `02 00 0b 00`.
- Смысл compact header строки `01 00 01 53 00`.
- Смысл enum payload кроме совпадения U16 с `.info`.
- Смысл 16 байт nonempty `TeachSkill`.
- Смысл `CurrentScriptLine=ffffffff` и `ScriptIsRunnig=00`.
- Почему 3 `.info` не повторяют хвостовой `InfoScript_Texts`.
- Почему cp33 отличается от p00/loose на 61 записи.
- Runtime-правило выбора stub vs полного файла.

## 12. Tests and round-trip

Отдельного test project нет. Локальный прогон: walk 4591 записей loose и cp33 до tableOff, 17838 строк, сверка 4591 `.info`, hash p00/cp33/pak33. Writer compiledinfos нет. Round-trip не измерялся.

## 13. Open questions

- Какое правило runtime выбирает `Data/Infos/compiledinfos_%s.bin` против `Projects_compiled`.
- Нужен ли отдельный reader compiledinfos для диалогов, если `.info` остаётся исходником редактора.
- Как разрешать nonempty `TeachSkill`.
- Почему живая игра сейчас держит stub `G3_World_01`, а p00 хранит полный файл.

## 14. История

- 2026-12-23: измерен локальный корпус stub / world / cp33, паспорт первого прохода. `WorldFile.Open` отверг оба контроля как node version `0x1`.
- 2026-12-23: сверка с текущими `.info` / `Infos.pak` / `Infos.cpt` исправила запись `KALVERAMX229` и уточнила, что 37 файлов хранят голое `GoldCost`, а не `GoldCost=`. См. [../info/README.md](../info/README.md).
