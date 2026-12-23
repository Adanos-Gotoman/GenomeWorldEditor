# XLMP — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.xlmp`. Корпус — 11233 loose файла и тот же набор внутри `Lightmaps.pak`. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Payload после измеренного prefix оставлен RAW.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope и варианты

`.xlmp` — compiled lightmap ресурса `eCResourceLightmap_PS`. Имя файла: `{meshStem}_{guid}.xlmp`.

Локальный поиск 2026-12-23:

| Корень | `.xlmp` |
|---|---:|
| `D:\Data\Data\Lightmaps` | 11233 |
| `D:\Data` other | 0 |
| `D:\Gothic 3` loose | 0 |
| `D:\Gothic 3\Data\Lightmaps.pak` | 11233 |
| `D:\GWE` | 0 |

`D:\Gothic 3\Data\Lightmaps` нет. `Lightmaps.p00` и `Lightmaps.cpt` нет.

Все 11233 loose файла — `GENOMFLE`, wrap `1`, header `01 00 01 01 00 01`, version `0x53`/`0x53`, property list `0x1E`, propertyCount `1`, класс `eCResourceLightmap_PS`, таблица 4 строки до EOF.

Размеры: min 264, max 3164939, median 3617. Уникальных SHA-256: 6858. Самая большая группа одинаковых байт: 2293 файла `G3_Object_Stone_05`, size 3617, SHA `C7564A6E34661AA9AA7AD95A06284A6A2A5C8A457FD4CFBDE321BAD894748095`.

## 2. Источники знаний

- ASCII `.xlmp`, `eCResourceLightmap_PS`, `eCResourceLightmap_PS::Read`, `eCResourceLightmap_PS::Read - old version not supported`, `Data\Lightmaps` в retail `Engine.dll` и editor `Engine.dll`
- retail/editor `Engine.dll`: `CopyLightmap`, `UseLightmaps`, `HasLightmaps`, `OnCacheOutLightmaps`, `ResourcePriority`, `UnitsPerLightmapTexel`
- `Genome.exe` / `Genome.pdb`: `Lightmaps`; ASCII `.xlmp` там нет
- retail/editor `Game.dll` и `SharedBase.dll`: строк `.xlmp` / `Lightmaps` нет
- `WorldFile.Open` читает `.lrentdat` / `.node`, не `.xlmp`
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Сообщение `old version not supported` не доказывает, какое именно поле файла является версией. Строки `%s_{%s}` в проверенных Engine.dll нет.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Lightmaps/G3_Nordmar_Innos_Monastery_Chappel_01_{21ee9af3-3b43-4a23-a477-ef73e3a82c7b}.xlmp` | 202623 | `AD62CB1A7BDC58B4FF7EA83A171BA62F6A18CE7B6396C5863631C8803963BA66` | контроль chapel |
| `Lightmaps/G3_Myrtana_Vangard_Castle_01_{2526cfd3-8ab0-43d9-9732-0856bca0e857}.xlmp` | 3164939 | `A3A31F17266F478F44F5C251CD169492E384CE9044BEF71DF6078FBDCAE130E7` | max size |
| `Lightmaps/G3_World_Seamesh_001_{5e75f9ab-2007-4fe8-b4eb-b5d58ff09978}.xlmp` | 264 | `66CF28D68E64AA2805EFA189D3B9DC02D0073043F1C4B41F9E1F1A9A43299A80` | min size |
| `Lightmaps/G3_Object_Stone_05_{0014c274-655c-42b5-8359-f116148cfc99}.xlmp` | 3617 | `C7564A6E34661AA9AA7AD95A06284A6A2A5C8A457FD4CFBDE321BAD894748095` | один из 2293 одинаковых |
| `GAME/Data/Lightmaps.pak::G3_Nordmar_Innos_Monastery_Chappel_01_{21ee9af3-3b43-4a23-a477-ef73e3a82c7b}.xlmp` | 202623 | `AD62CB1A7BDC58B4FF7EA83A171BA62F6A18CE7B6396C5863631C8803963BA66` | совпал с loose |
| `GAME/Data/Lightmaps.pak` | 138313391 | `76F8BCBE530EE87979BB40C96BE34F457F54749C30E643E24DA726D62E742305` | 11233 `.xlmp` |

`Lightmaps.pak` hash-census: 11233 совпали с loose, miss 0, diff 0.

## 4. Структура контейнера

Все многобайтные поля little-endian.

Hex контроля chapel, первые 64 байта:

`47-45-4E-4F-4D-46-4C-45-01-00-E7-16-03-00-01-00-01-01-00-01-00-00-01-00-00-53-00-53-00-C6-16-03-00-1E-00-01-00-00-00-01-00-02-00-1E-00-04-00-00-00-79-72-74-61-04-00-1E-00-00-00-00-00-79-72-74`

| Offset | Size | Поле | Контроль chapel | Status |
|---|---:|---|---|---|
| 0 | 8 | `GENOMFLE` | | измерение, 11233/11233 |
| 8 | 2 | wrapper version | `1` | измерение |
| 10 | 4 | tableOff | `202471` | измерение |
| 14 | 6 | header | `01 00 01 01 00 01` | измерение корпуса |
| 20 | 2 | имя класса | индекс `0` = `eCResourceLightmap_PS` | измерение корпуса |
| 22 | 3 | header | `01 00 00` | C |
| 25 | 2 | object version | `0x53` | измерение корпуса |
| 27 | 2 | property system | `0x53` | измерение корпуса |
| 29 | 4 | размер тела | `202438` | измерение; на корпусе `tableOff-33` |
| 33 | 2 | property list version | `0x1E` | измерение корпуса |
| 35 | 4 | propertyCount | `1` | измерение корпуса |
| 39 | 14 | `ResourcePriority` `float` size 4 | payload `79 72 74 61` | измерение; смысл R |
| 53 | 32 | prefix после свойства | | измерение корпуса; смысл R |
| 85 | tableOff-85 | payload RAW | | R |
| tableOff | | таблица `DEADBEEF` до EOF | 4 строки | измерение корпуса |

Таблица chapel: `[0] eCResourceLightmap_PS`, `[1] ResourcePriority`, `[2] float`, `[3] /Data/_compiledMesh/G3_Nordmar_Innos_Monastery_01/G3_Nordmar_Innos_Monastery_Chappel_01.xcmsh`.

На всех 11233 файлах строка `[3]` — путь `.xcmsh`, stem пути совпал со stem файла, файл существует под `D:\Data\Data\_compiledMesh`. Уникальных table signature: 3369, равно числу уникальных stem.

`WorldFile.Open` на chapel и seamesh: `node version not supported: 0x1`. Reader видит на offset 14 U16 `1`, не node version `0x53`.

## 5. ResourcePriority и prefix

Свойство одно: имя `ResourcePriority`, тип `float`, version `0x1E`, size 4.

Payload size 4 на корпусе не выглядит как один устойчивый float:

| Наблюдение | Count |
|---|---:|
| payload `00 00 00 00` | 162 |
| 4 байта входят в строку пути `[3]` | 8226 |
| иначе | 2845 |

На контролях chapel / castle / seamesh payload равен фрагментам пути: `yrta` / `bjec` / `orld`. На части других файлов payload совпадает с IEEE float, например `00 00 80 3F`. Это измерение байт, не доказанный `ResourcePriority`.

После свойства на всех 11233 файлах повторяется prefix:

| Offset | Size | Поле | Корпус | Status |
|---|---:|---|---|---|
| 53 | 2 | U16 | `4` | измерение |
| 55 | 2 | U16 | `0x1E` | измерение |
| 57 | 4 | U32 | `0` | измерение |
| 61 | 4 | те же 4 байта, что payload свойства | | измерение, 11233/11233 |
| 65 | 2 | U16 | `3` | измерение |
| 67 | 4 | U32 | `0` ×8418, `1` ×2815 | измерение |
| 71 | 4 | float | `0.04` ×10461, `0.02` ×487, `0.01` ×179, `1/30` ×53, `1/15` ×53 | измерение; смысл не доказан |
| 75 | 4 | U32 | 15 значений, чаще `1` ×8779 | измерение |
| 79 | 1 | U8 | `1` | измерение |
| 80 | 2 | U16 | `3` | измерение |
| 82 | 1 | U8 | `1` | измерение |
| 83 | 2 | U16 | 1074 значения, min 3, max 35273 | измерение |
| 85 | | payload RAW до tableOff | | R |

`DDS `, `DXT1`, `DXT3`, `DXT5` и `G3IMG` внутри контроля не найдены.

## 6. Имена и GUID

Все 11233 имени совпали с шаблоном `{stem}_{guid}.xlmp`. Уникальных stem: 3369. Уникальных GUID: 10800.

433 GUID встречаются дважды. Все 433 пары — `{stem}` и `{stem}_LOD1` с одним GUID. Файлов `*_LOD1_*.xlmp`: 433.

GUID в имени здесь не сверялся с GUID сущности `.node`.

## 7. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.xlmp` | 11233 |
| `Lightmaps.pak` `.xlmp` | 11233, hash match 11233 |
| `GENOMFLE` + wrap `1` + header property-object | 11233/11233 |
| class `eCResourceLightmap_PS` | 11233/11233 |
| propertyCount `1` `ResourcePriority` | 11233/11233 |
| table 4 строки до EOF | 11233/11233 |
| path stem = file stem | 11233/11233 |
| `WorldFile.Open` Success | 0 |

## 8. Opaque / unknown

- Смысл payload `ResourcePriority`.
- Смысл prefix 53..84, включая float на offset 71 и U16 на offset 83.
- Весь payload от offset 85 до tableOff.
- Связь GUID имени с GUID сущности мира.
- Почему 2293 `G3_Object_Stone_05` byte-identical.

## 9. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, census header/table/path, hash `Lightmaps.pak`, `WorldFile.Open`. Writer `.xlmp` нет. Round-trip не измерялся.

## 10. Open questions

- Какое поле `eCResourceLightmap_PS::Read` считает версией.
- Как payload кодирует lightmap pixels / pages.
- Нужен ли отдельный reader `.xlmp` для viewport lighting.

## 11. История

- 2026-12-23: измерен корпус 11233 `.xlmp` и `Lightmaps.pak`, паспорт первого прохода. Payload после offset 85 оставлен RAW.
