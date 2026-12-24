# XNAV — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.xnav`. Локально найден один уникальный файл `NavigationMap.xnav`. Статус A не ставится: нет test project. Один комплект не доказывает общий формат.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Payload после измеренного header оставлен RAW.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), слой зон [../node/README.md](../node/README.md), compiler reports [../worldtxt/README.md](../worldtxt/README.md).

## 1. Scope и варианты

`.xnav` — compiled navigation map мира. Локальный контроль: `NavigationMap.xnav` мира `G3_World_01`.

Локальный поиск 2026-12-23:

| Корень | `.xnav` |
|---|---:|
| `D:\Data\Data\Projects_compiled` | 1 |
| `D:\Data\Partial_decompildes` | 1, byte-identical |
| `D:\Data\testLevel` | 0 |
| `D:\Gothic 3` loose | 0 |
| `D:\Gothic 3\Data\Projects_compiled.pak33` | 1, byte-identical |
| `D:\GWE` | 0 |

Остальные просмотренные тома `D:\Gothic 3\Data\*.pak`, `p00_33`, `cp33` и `_compiledMesh.p00` `.xnav` не содержат. `Lightmaps.pak` содержит 11233 `.xlmp` и 0 `.xnav`.

Живой `D:\Gothic 3\Data\Projects_compiled\G3_World_01` держит только compiler reports `G3_World_01_CriticalNavObjects.txt` и `G3_World_01_NavZoneClusters.txt`. Самого `NavigationMap.xnav` там нет.

Авторские зоны/пути/freepoint живут в `.node`, не в этом файле. Этот паспорт `.node` заново не разбирает.

## 2. Источники знаний

- ASCII `.xnav`, `NavigationMap.xnav`, `gCNavigationMap::ReadLists`, `Unsupported xnav-file version!` в retail `Game.dll` и editor `Game.dll`
- retail `Game.dll`: `gCNavigationMap::BuildLists`, `UpdateNavigationEnabledFlags`, `_CriticalNavObjects.txt`
- `Genome.pdb`: `gCNavigationMap`
- `Engine.dll` retail/editor, `Genome.exe`, `SharedBase.dll`: строк `.xnav` / `NavigationMap` нет
- `WorldFile.Open` читает `.lrentdat` / `.node`, не `.xnav`
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Сообщение `Unsupported xnav-file version!` не доказывает, какое именно поле файла является версией.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Projects_compiled/G3_World_01/NavigationMap.xnav` | 17955112 | `F5A45F461AEE5391DD92D7BFDB535EA9A748831CD0ED3B746AB3AD23BFD5BF6C` | контроль |
| `Partial_decompildes/G3_World_01/NavigationMap.xnav` | 17955112 | `F5A45F461AEE5391DD92D7BFDB535EA9A748831CD0ED3B746AB3AD23BFD5BF6C` | byte-identical |
| `GAME/Data/Projects_compiled.pak33::G3_World_01/NavigationMap.xnav` | 17955112 | `F5A45F461AEE5391DD92D7BFDB535EA9A748831CD0ED3B746AB3AD23BFD5BF6C` | byte-identical |
| `Projects_compiled/G3_World_01/G3_World_01_NavZoneClusters.txt` | 12975 | `38D8927A5924F8CCB93C532C1791A8D7254AC07522B664DCDBDE2989CAA40E14` | соседний compiler report |
| `Projects_compiled/G3_World_01/G3_World_01_CriticalNavObjects.txt` | 14390 | `C7E1CEECB9700EA740269731CA66322C1ECCA4B49EF943B61AD6068DE305F99B` | соседний compiler report |
| `GAME/Data/Projects_compiled/G3_World_01/G3_World_01_NavZoneClusters.txt` | 274 | `684C4760D10F10F839CB35D2DDADCF1D58239F160ADACEB12C866F9272FAC9D4` | живой пустой cluster list |
| `GAME/Data/Projects_compiled/G3_World_01/G3_World_01_CriticalNavObjects.txt` | 1943 | `2306B51FDB388959BF16E31EBADE59E6CF137686EF95A2875C3F248A65E602DB` | живой empty critical list |

## 4. Структура контейнера

Все многобайтные поля little-endian.

Hex контроля, первые 64 байта:

`47-45-4E-4F-4D-46-4C-45-01-00-F1-F8-11-01-47-45-33-2D-4E-41-56-2D-4D-41-50-03-00-00-00-00-00-00-00-01-31-00-00-00-01-2D-00-00-00-01-00-00-00-00-01-00-00-00-00-01-00-00-00-00-01-00-00-00-00-01`

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 8 | `GENOMFLE` | | измерение |
| 8 | 2 | wrapper version | `1` | измерение |
| 10 | 4 | tableOff | `17955057` | измерение |
| 14 | 11 | `GE3-NAV-MAP` | | измерение |
| 25 | 4 | U32 | `3` | измерение; смысл не доказан |
| 29 | 4 | U32 | `0` | измерение |
| 33 | 4 | U32 | `12545` | измерение; смысл не доказан |
| 37 | 48 | header RAW | | R |
| 85 | tableOff-85 | payload RAW | | R |
| 17955057 | 4 | `DEADBEEF` | `EF BE AD DE` | измерение |
| 17955061 | 1 | table flag | `1` | измерение |
| 17955062 | 4 | table count | `3` | измерение |
| далее | 46 | три строки | | измерение |

Таблица доходит до EOF. Строки:

| Index | String |
|---:|---|
| 0 | `gCNavZone_PS` |
| 1 | `gCNavPath_PS` |
| 2 | `gCInteraction_PS` |

Имена классов в payload до таблицы не найдены. `GE3-NAV-MAP` встречается один раз, на offset 14.

`WorldFile.Open` на контроле: `node version not supported: 0x4547`. Reader видит на offset 14 байты `GE` magic `GE3-NAV-MAP`, не node version `0x53`.

## 5. Соседние compiler reports

Оба соседних `.txt` — GENOMFLE, wrap `1`, tableOff `16`, flag `1`, count `1`. Единственная строка таблицы — весь текст отчёта.

`G3_World_01_NavZoneClusters.txt` editor/Data: cluster 1 lists `Number of clustered NavZones: 2236`. Живой cluster list: `None`.

`G3_World_01_CriticalNavObjects.txt` editor/Data перечисляет critical NavPath. Живой список critical paths: `None`.

Эти отчёты не являются `.xnav` и в этот паспорт как layout `.xnav` не входят. Полный layout трёх runtime world txt: [../worldtxt/README.md](../worldtxt/README.md).

## 6. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| уникальных локальных `.xnav` | 1 |
| копий с тем же SHA-256 | 3: Data, Partial_decompildes, pak33 |
| `GENOMFLE` + wrap `1` | да |
| magic `GE3-NAV-MAP` на offset 14 | да |
| таблица 3 строки до EOF | да |
| `WorldFile.Open` Success | 0 |

## 7. Opaque / unknown

- Смысл U32 `3` на offset 25.
- Смысл U32 `12545` на offset 33.
- 48 байт header после offset 37.
- Весь payload от offset 85 до tableOff.
- Связь таблицы `gCNavZone_PS` / `gCNavPath_PS` / `gCInteraction_PS` с payload.
- Почему живая игра не держит loose `NavigationMap.xnav`.

Повторяющиеся 16-байтные поля внутри payload наблюдались, но устойчивая длина записи на этом проходе не установлена.

## 8. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, hex header, разбор таблицы, hash pak33, `WorldFile.Open`. Writer `.xnav` нет. Round-trip не измерялся.

## 9. Open questions

- Какое поле `gCNavigationMap::ReadLists` проверяет как xnav-file version.
- Как payload ссылается на зоны/пути `.node`.
- Нужен ли отдельный reader `.xnav`, если overlay GWE уже читает зоны из `.node`.

## 10. История

- 2026-12-23: измерен единственный локальный `NavigationMap.xnav`, паспорт первого прохода. Payload оставлен RAW.
