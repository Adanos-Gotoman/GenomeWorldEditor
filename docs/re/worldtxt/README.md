# WORLDTXT — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода runtime world txt `G3_World_01_CriticalCollisionCircles.txt`, `G3_World_01_CriticalNavObjects.txt`, `G3_World_01_NavZoneClusters.txt`. Это GENOMFLE compiler reports, не plain `.txt`. Editor/Data копии и живые game-копии отличаются по размеру, составу и hash. Статус A не ставится: worldtxt cases не покрыты тестами.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. `.xnav` заново не разбирался.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), navigation map [../xnav/README.md](../xnav/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), слой зон [../node/README.md](../node/README.md).

## 1. Scope и варианты

Три файла лежат в `Projects_compiled\G3_World_01` рядом с миром. Расширение `.txt` не задаёт plain text: каждый файл начинается с `GENOMFLE`. Текст отчёта лежит в таблице строк.

Локальный поиск 2026-12-24 по именам `CriticalCollision` / `CriticalNav` / `NavZoneCluster`:

| Корень | Что найдено |
|---|---|
| `D:\Data\Data\Projects_compiled\G3_World_01` | 3 |
| `D:\Data\Partial_decompildes\G3_World_01` | 3, byte-identical |
| `D:\Gothic 3\Data\Projects_compiled\G3_World_01` | 3, другие размеры |
| `D:\Gothic 3\Data\Projects_compiled.pak33` | 3, hash совпал с editor loose |
| `D:\Data\testLevel\Projects_compiled\G3_World_01` | 0 |
| `G3_StartUp` editor/game | 0 |
| `D:\GWE` | 0 |
| `Documents` | 0 |

`_CriticalNPCs.txt` и `PartyList.txt` loose-поиск не нашёл. В `Projects_compiled.pak33` этих имён нет. Строки `_CriticalNPCs.txt` есть в `Game.dll` и `Genome.exe`.

Два измеренных варианта каждого имени:

| Файл | Editor/Data | Live game |
|---|---:|---:|
| `G3_World_01_CriticalCollisionCircles.txt` | 282706 | 617 |
| `G3_World_01_CriticalNavObjects.txt` | 14390 | 1943 |
| `G3_World_01_NavZoneClusters.txt` | 12975 | 274 |

Live game файлы переписаны 2026-12-23 02:15:05 и содержат пустые списки `None`. Editor/Data файлы датированы 2010-05-25 04:17:09.

Пропущенные leftover и уже закрытые паспорта в этот проход не входят. Соседний `NavigationMap.xnav` уже в [../xnav/README.md](../xnav/README.md).

## 2. Источники знаний

- retail/editor `Game.dll`: `_CriticalCollisionCircles.txt`, `_CriticalNavObjects.txt`, `_NavZoneClusters.txt`, заголовки отчётов, `WriteCriticalNavObjects@gCNavigationMap`, `DetectNetIndices`, `Number of clustered NavZones`
- retail `Game.dll`: `_CriticalNPCs.txt`, `LIST OF ALL CRITICAL NPCS AND DOORS`
- editor `Game.dll`: те же три имени `.txt` и `_CriticalNPCs.txt`; английский фрагмент `since paths must be obstacle-free` стоит рядом с немецким текстом отчёта
- `Genome.exe`: `_CriticalCollisionCircles.txt`, `_CriticalNavObjects.txt`, `_CriticalNPCs.txt`, `LIST ENTRIES:`; `_NavZoneClusters.txt` этот проход не нашёл
- `Genome.pdb`: `OnWorldMenuCriticalCollisionCircles`, `pWorldMenuCriticalCollisionCircles`, `pWorldMenuCriticalNavObjects`, `m_pCriticalNavObjects`; `NavZoneClusters` не найден
- retail/editor `Engine.dll`, `SharedBase.dll`, `Importer.dll`, retail `Gothic3.exe`: этих needles нет
- `Lastlog_GE3.log` 2026-12-22 23:15:33: строк `CriticalCollision` / `CriticalNav` / `NavZoneCluster` нет
- `WorldFile.Open` читает `.lrentdat` / `.node`
- локальное измерение 2026-12-24

Наличие ASCII в DLL — наличие строк, не разбор кода. Соседство `WriteCriticalNavObjects` и `_CriticalNavObjects.txt` не доказывает, какой метод пишет файл. Меню `OnWorldMenuCriticalCollisionCircles` не доказывает раскладку editor-копии.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/G3_World_01_CriticalCollisionCircles.txt` | 282706 | `769B20AA41CF6F19D12292C803193D81E6DFE88E6BC7AC19C9C0740050122D5E` | editor контроль, 2010-05-25 04:17:09 |
| `Projects_compiled/G3_World_01/G3_World_01_CriticalNavObjects.txt` | 14390 | `C7E1CEECB9700EA740269731CA66322C1ECCA4B49EF943B61AD6068DE305F99B` | editor контроль, 2010-05-25 04:17:09 |
| `Projects_compiled/G3_World_01/G3_World_01_NavZoneClusters.txt` | 12975 | `38D8927A5924F8CCB93C532C1791A8D7254AC07522B664DCDBDE2989CAA40E14` | editor контроль, 2010-05-25 04:17:09 |
| `Partial_decompildes/G3_World_01/` те же три имени | те же | те же | byte-identical |
| `GAME/Data/Projects_compiled.pak33::G3_World_01/` те же три имени | те же | те же | MATCH editor loose, zlib |
| `GAME/Data/Projects_compiled/G3_World_01/G3_World_01_CriticalCollisionCircles.txt` | 617 | `B174B5F6647961AA93DDFE496E18631F1153578DC1D7613AD27FE4048EBC6BD8` | live empty, 2026-12-23 02:15:05 |
| `GAME/Data/Projects_compiled/G3_World_01/G3_World_01_CriticalNavObjects.txt` | 1943 | `2306B51FDB388959BF16E31EBADE59E6CF137686EF95A2875C3F248A65E602DB` | live empty, 2026-12-23 02:15:05 |
| `GAME/Data/Projects_compiled/G3_World_01/G3_World_01_NavZoneClusters.txt` | 274 | `684C4760D10F10F839CB35D2DDADCF1D58239F160ADACEB12C866F9272FAC9D4` | live empty, 2026-12-23 02:15:05 |

Editor CollisionCircles head: `47-45-4E-4F-4D-46-4C-45-01-00-2A-00-00-00-00-00`.  
Остальные пять текущих файлов: tableOff `16`, head `...01-00-10-00-00-00-00-00-EF-BE-AD-DE`.

## 4. Структура контейнера

Все многобайтные поля little-endian.

| Offset | Size | Поле | Editor CollisionCircles | Остальные пять файлов | Status |
|---|---:|---|---|---|---|
| 0 | 8 | `GENOMFLE` | | | B |
| 8 | 2 | wrapper version | `1` | `1` | B |
| 10 | 4 | tableOff | `42` | `16` | B |
| 14 | tableOff-14 | inner U16 list | 14 значений `0..13` | одно значение `0` | C: совпало с индексами таблицы, смысл не доказан |
| tableOff | 4 | table magic | `EF BE AD DE` | `EF BE AD DE` | B |
| tableOff+4 | 1 | table flag | `1` | `1` | B |
| tableOff+5 | 4 | table count | `14` | `1` | B |
| далее | до EOF | U16 length + bytes | 14 строк | 1 строка | B |

Таблица доходит до EOF на всех шести файлах. Каждая строка начинается с LF и не заканчивается LF. Склейка строк даёт текст отчёта. Текст только LF, без BOM. Единственный байт `0D` в editor CollisionCircles — младший байт inner U16 `13`, не CRLF.

`WorldFile.Open` видит `GENOMFLE`, затем на offset 14 байты `00 00`, и отвергает файл как `node version not supported: 0x0`.

Non-ASCII в тексте: editor/live CollisionCircles байт `FC` (`ü`); live CriticalNavObjects байты `F6`/`FC` (`ö`/`ü`); clusters non-ASCII нет. Текст читается как cp1252.

Паспорт xnav ранее записал, что оба соседних nav `.txt` имеют tableOff `16` и count `1`. Это верно для двух nav reports и для live CollisionCircles. Editor CollisionCircles имеет tableOff `42` и count `14`.

## 5. Текст отчётов

### 5.1 Editor CollisionCircles

Склейка 14 строк: 990 `Critical collision circle`, 441 `Critical nav path`, 1431 GUID / 1423 unique, 8 повторённых GUID, два `LIST ENTRIES:`, `END OF LIST` нет. Последняя строка полная.

Строки 0..8 держат collision circles. Строка 9 закрывает оставшиеся 90 circles и начинает `CRITICAL NAVIGATION PATHS`. Строки 10..13 продолжают nav paths. После первой порции стоит `--Next 100 entries:` ×13.

Заголовки:

```
LIST OF ALL CRITICAL COLLISION CIRCLES
CRITICAL COLLISIONCIRCLES
CRITICAL NAVIGATION PATHS
```

Строка записи:

```
Critical collision circle -> position: X=..., Y=..., Z=...; sector name: ...; name: ...; Entity-ID: {guid}
Critical nav path -> position: X=..., Y=..., Z=...; sector name: ...; name: ...; Entity-ID: {guid}
```

### 5.2 Editor CriticalNavObjects

Одна строка таблицы. 85 `Critical navigation path`, 84 GUID, один `LIST ENTRIES:`, `END OF LIST` нет. Есть только секция `CRITICAL NAVIGATION PATHS`. Последняя строка обрезана на `secto` и записана как измерено:

```
Critical navigation path -> position: X=79295, Y=398, Z=-102829; secto
```

Live файл того же имени содержит восемь секций и `END OF LIST`. Editor-копия эти секции не содержит.

### 5.3 Editor NavZoneClusters

Одна строка таблицы. 65 `Cluster-No.`, сумма `Number of clustered NavZones` 2419, max 2236, 52 singleton, 65 unique GUID, `END OF LIST` есть.

```
Cluster-No.: 1  ->  Number of clustered NavZones: 2236; position: X=87821, Y=5124, Z=-9831; sector name: ...; Entity-ID: {guid}
```

### 5.4 Live game

Все три live файла — одна строка таблицы, tableOff `16`, count `1`.

- CollisionCircles: обе секции `None`, `END OF LIST` нет
- CriticalNavObjects: 8 секций все `None`, `END OF LIST` есть
- NavZoneClusters: `None`, `END OF LIST` есть

Live CriticalNavObjects секции: `CRITICAL NAVIGATION PATHS`, `CRITICAL NEGATIVE ZONES`, `CRITICAL PREFERRED PATHS`, `CRITICAL FREEPOINTS`, `ILLEGAL NAVIGATION ZONES`, `ILLEGAL NEGATIVE ZONES`, `ILLEGAL NAVIGATION PATHS`, `ILLEGAL PREFERRED PATHS`.

## 6. Поля

| Поле | Editor | Live | Статус |
|---|---|---|---|
| `GENOMFLE` wrap `1` | 3/3 | 3/3 | B |
| table magic / flag `1` / table to EOF | 3/3 | 3/3 | B |
| inner U16 `0..count-1` | 3/3 | 3/3 | C |
| CollisionCircles count `14` / `1` | 14 | 1 | B как наблюдение двух копий |
| текст LF, строка начинается с LF | 3/3 | 3/3 | B |
| `LIST ENTRIES:` | 3/3 | 3/3 | B |
| `END OF LIST` | только clusters | nav + clusters | C: CollisionCircles обеих копий без маркера |
| GUID `{...}` в строках записей | есть | нет, списки `None` | B как наблюдение корпуса |
| runtime-смысл отчёта | | | C: имена файлов и DLL-строки, запись не трассировалась |

## 7. Pak

`Projects_compiled.pak33` открыт `G3PakArchive.Read`: 8100 entries. Три world txt найдены только там.

| Entry | Size | Packed | Comp | Enc | SHA vs editor loose |
|---|---:|---:|---:|---:|---|
| `G3_World_01/G3_World_01_CriticalCollisionCircles.txt` | 282706 | 66198 | 2 | 0 | MATCH |
| `G3_World_01/G3_World_01_CriticalNavObjects.txt` | 14390 | 3892 | 2 | 0 | MATCH |
| `G3_World_01/G3_World_01_NavZoneClusters.txt` | 12975 | 3472 | 2 | 0 | MATCH |

Остальные просмотренные тома hits 0: `gui.pak`, `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Speedtrees.pak`, `Strings.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.p00_33`, `Projects_compiled.cp33`.

Текущая игра переименованные `pak33` / `p00_33` / `cp33` не монтирует. Live loose файлы — отдельный пустой вариант, не pak-копия.

## 8. Decoder status

Отдельного reader этих `.txt` в `GenomeWorldEditor.Vortice.Formats` и WPF нет. Поиск `CriticalCollision` / `CriticalNavObjects` / `NavZoneClusters` в `.cs` совпадений не дал.

`WorldFile.Open` на всех шести loose файлах: `node version not supported: 0x0`.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 341504 байт, SHA-256 `2EAF83208BA377F3F906218EF4A464827905B96CB91300AC45DF1C8989AAFCE4`. Парсер не менялся.

## 9. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| `GENOMFLE` + wrap `1` | 6/6 loose |
| table magic `EF BE AD DE` + flag `1` | 6/6 |
| таблица до EOF | 6/6 |
| строка начинается с LF, текст без CRLF | 6/6 |
| Partial_decompildes = editor Data | 3/3 |
| pak33 = editor Data | 3/3 |
| live hash = editor hash | 0/3 |
| `WorldFile.Open` Success | 0 |

## 10. Opaque / unknown

- Смысл inner U16 списка `0..count-1`.
- Почему editor CollisionCircles режет отчёт на 14 строк, а остальные файлы держат одну.
- Почему editor CollisionCircles и live CollisionCircles не пишут `END OF LIST`.
- Почему editor CriticalNavObjects обрезан на `secto` и не содержит остальные семь live-секций.
- Почему 8 GUID в editor CollisionCircles повторяются.
- Кто пишет live файлы при старте мира, и читает ли runtime editor/pak копии.
- Почему `Genome.exe` / `Genome.pdb` не содержат `_NavZoneClusters.txt`.
- Где должен лежать `_CriticalNPCs.txt`, если loose и pak33 его не держат.

## 11. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но worldtxt cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, разбор GENOMFLE/таблицы, склейка строк, Windows timestamps, extract `Projects_compiled.pak33`, scan остальных томов, `WorldFile.Open`, DLL strings, Lastlog. Writer нет. Round-trip не измерялся.

## 12. Open questions

- Должен ли Formats получить reader этих compiler reports.
- Нужны ли редактору эти списки как диагностика мира.
- Какой следующий leftover: `Genome.exe.metagen`.

## 13. История

- 2026-12-24: измерены editor/live/pak world txt `CriticalCollisionCircles` / `CriticalNavObjects` / `NavZoneClusters`; паспорт первого прохода. `.xnav` заново не разбирался. Парсер не менялся.
