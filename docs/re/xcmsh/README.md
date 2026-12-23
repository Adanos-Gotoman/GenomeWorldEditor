# XCMsh / XLMESH — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.xcmsh` / `.xlmsh`. Известный `XmshParser` заново не разбирался. Статус A не ставится: нет test project.  
**Reader эталона:** `XmshParser.Parse` читает `.xcmsh` как `eCResourceMeshComplex_PS`. `.xlmsh` этот reader отвергает: класс `eCResourceMeshLoD_PS`.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), lightmap [../xlmp/README.md](../xlmp/README.md).

## 1. Scope и варианты

`.xcmsh` — compiled mesh класса `eCResourceMeshComplex_PS`. `.xlmsh` — соседний LoD-контейнер класса `eCResourceMeshLoD_PS`: короткий property-object и список имён `.xcmsh`. Геометрия high/LOD лежит в названных `.xcmsh`, не внутри `.xlmsh`.

Локальный поиск 2026-12-23:

| Корень | `.xcmsh` | `.xlmsh` |
|---|---:|---:|
| `D:\Data\Data` | 5411 | 108 |
| `D:\Data\Data\_compiledMesh` | 5410 | 108 |
| `D:\Data\Data\Projects_compiled` | 1 | 0 |
| `D:\Data\testLevel` | 1 | 0 |
| `D:\Gothic 3` loose | 1 | 0 |
| `D:\Gothic 3\Data\_compiledMesh.pak` | 5392 | 108 |
| `D:\Gothic 3\Data\_compiledMesh.p00` | 58 | 1 |
| `D:\GWE` | 0 | 0 |

`D:\Gothic 3\Data\_compiledMesh` держит один loose override: `G3_New_Landscape_01\lod\New_Landscape_Cell_00.xcmsh`, 8734 байт. `D:\Data\testLevel` и `D:\Data\Data\Projects_compiled\G3_World_01` держат один и тот же 492-байтный `New_Landscape_Cell_00.xcmsh`.

Варианты `.xcmsh` на `D:\Data\Data`:

| Вариант | Count | Признак |
|---|---:|---|
| wrapped `GENOMFLE` | 3360 | wrap `1`, header `01 00 01 01 00 01`, object/property system `0x53`/`0x53` |
| unwrapped property-object | 2043 | начало `01 00 01 01 00 01 18 00` |
| пустой файл | 8 | size 0, `G3_Master_Collisions_01\*_COL.xcmsh` |

Все 3360 wrapped файлов имеют `DEADBEEF` на `tableOff` и таблицу до EOF. Класс на 5403 непустых файлах: `eCResourceMeshComplex_PS`.

Object/property system на непустых `.xcmsh`: `83` ×3361, `1` ×1055, `82` ×981, `81` ×6. Wrapped корпус весь `83`. Один unwrapped файл с `83`: `Projects_compiled\G3_World_01\New_Landscape_Cell_00.xcmsh`.

Размеры `.xcmsh`: min 0, min ненулевой 492, max 8707357, median 20005. Уникальных SHA-256: 5376. 8 пустых файлов дают один hash пустого содержимого.

Варианты `.xlmsh` на 108 файлах:

| Вариант | Count | Признак |
|---|---:|---|
| unwrapped | 105 | начало `01 00 01 01 00 01 14 00` |
| wrapped `GENOMFLE` | 3 | tableOff `117`, таблица 8 строк до EOF |

Класс всех 108: `eCResourceMeshLoD_PS`. Object/property system: `1` ×84, `82` ×21, `83` ×3. Wrapped файлы все `83`. Размеры: min 234, max 333, median 302. Уникальных SHA-256: 108.

Все 108 `.xlmsh` имеют в той же папке `{stem}.xcmsh` и `{stem}_LOD1.xcmsh`.

## 2. Источники знаний

- `XmshParser` / `GenomeReader`: текущий G3 reader `eCResourceMeshComplex_PS`, порт Android reader
- `docs/re/DEC-00R.md`: розничный landscape cell — `GENOMFLE`, resource 30, element 5
- `docs/DEC-00_PARSER_INVENTORY.md`: `XmshParser` — read-only mesh parser
- `WpfResourceResolver`: `.xlmsh` открывается как контейнер имён `.xcmsh`, не как mesh
- `LandscapePlane` пишет простой `.xcmsh`; writer в этом проходе не проверялся
- retail/editor `Engine.dll`: `.xcmsh`, `.xlmsh`, `eCResourceMeshComplex_PS`, `eCResourceMeshLoD_PS`, `eCResourceMeshComplex_PS::Read`, `eCResourceMeshLoD_PS::Read`, `LoDScale`, `ResourcePriority`, `AddMeshFile`
- retail/editor `Importer.dll`: `.xcmsh`, `.xlmsh`, `GetProprietaryFileExt` обоих классов
- retail/editor `Game.dll`: `.xcmsh`, `_compiledMesh`; строки `.xlmsh` нет
- `Genome.exe`: ASCII/UTF-16 `.xcmsh`, UTF-16 `.xlmsh`, классы обоих ресурсов
- `Genome.pdb`: `eCResourceMeshComplex_PS`, `eCResourceMeshLoD_PS`, `eELoDStage`, `LoDScale`
- retail/editor `SharedBase.dll`: этих строк нет
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Сообщение `old version not supported` не доказывает, какое именно поле файла является версией.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `_compiledMesh/G3_Nordmar_Landscape_01/lod/G3_Nordmar_Landscape_Cell_4.xcmsh` | 2772 | `DCE2814D59D7B0745CE730626CF99A86CDC96F7195B7A88512447B6FB651021E` | wrapped landscape, tableOff 2617 |
| `_compiledMesh/G3_Varant_Landscape_01/lod/G3_Varant_Landscape_Cell_4.xcmsh` | 1041 | `4DE505ECCF2DE3D61EC54DB3077DBC87C26F061AF2C2B5079ACDEB48F0E84BE7` | wrapped landscape, tableOff 917 |
| `_compiledMesh/G3_Objects_Myrtana_Misc_01/G3_Object_Crystal_01.xcmsh` | 49212 | `DCD70B18A9B9F540158E70385DD722C0D7FE247DB070A7BEB7BBAA08FBB579F0` | unwrapped static, object/property system 1 |
| `_compiledMesh/G3_Nordmar_Innos_Monastery_01/G3_Nordmar_Innos_Monastery_Chappel_01.xcmsh` | 470126 | `14E29C88795A869C767AAD687D689508DA4B986E12B77341A4D40917A34D5104` | wrapped house/chapel mesh |
| `_compiledMesh/G3_Myrtana_City_Vangard_01/G3_Myrtana_Vangard_Castle_01.xcmsh` | 8707357 | `8DA17E7FD993A9E4B510835FF6800E3F027FBB89C1B6A0E1CDC8268E0F1BCEAD` | max size |
| `_compiledMesh/G3_World_Sea_01/G3_World_Seamesh_001.xcmsh` | 650 | `C4BD459477EDF9480FC0415B1139F4185F84FA278CBF573CAFCACF174403818A` | малый wrapped mesh |
| `_compiledMesh/G3_Objects_Myrtana_Buildings_01/G3_Myrtana_House_Small_01.xlmsh` | 287 | `3B0093F713A7660B05B152A119598C966256A16B098FD83DE0A370526AAA9D83` | unwrapped LoD, object/property system 1 |
| `_compiledMesh/G3_Objects_Myrtana_Buildings_01/G3_Myrtana_House_Blockhut_Stone_Burned_01.xlmsh` | 306 | `96DE10A075F710F0645239E291A70E388D2BA4644C7AF630A8DDC68C4C82D263` | wrapped LoD, tableOff 117 |
| `_compiledMesh/G3_Objects_Myrtana_Misc_01/G3_Object_Herbs_Cinnamon_01.xlmsh` | 333 | `184788AABCDDEF6E90DAF07BC0C15299CC8FEFA06EAF08C7B16DBB4D83471588` | 3 стадии LoD |
| `Projects_compiled/G3_World_01/New_Landscape_Cell_00.xcmsh` | 492 | `EFE5EE71655FD9E47FBDEF1ED26703DAEE5D98A320481B4472E2383352CABF4B` | unwrapped, resource 1, element 1 |
| `GAME/Data/_compiledMesh/G3_New_Landscape_01/lod/New_Landscape_Cell_00.xcmsh` | 8734 | `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E` | живой loose override |
| `GAME/Data/_compiledMesh.pak::G3_Nordmar_Landscape_01/lod/G3_Nordmar_Landscape_Cell_4.xcmsh` | 2772 | `DCE2814D59D7B0745CE730626CF99A86CDC96F7195B7A88512447B6FB651021E` | совпал с loose |
| `GAME/Data/_compiledMesh.pak::G3_Objects_Myrtana_Misc_01/G3_Object_Crystal_01.xcmsh` | 49212 | `DCD70B18A9B9F540158E70385DD722C0D7FE247DB070A7BEB7BBAA08FBB579F0` | совпал с loose |
| `GAME/Data/_compiledMesh.pak` | 469926307 | `057F969522ACC0863052EB0F0C832E53E626329AF10339352026F0B02BB106FA` | 5392 `.xcmsh`, 108 `.xlmsh` |
| `GAME/Data/_compiledMesh.p00` | 4762562 | `6E9CA3DE41A1C866194D7BFBED6DD17B4ECAAEA0A1404D924E8C31115D8CA9F2` | 58 `.xcmsh`, 1 `.xlmsh` |

## 4. Структура `.xcmsh`

Все многобайтные поля little-endian.

Hex контроля landscape, первые 64 байта:

`47-45-4E-4F-4D-46-4C-45-01-00-39-0A-00-00-01-00-01-01-00-01-00-00-01-00-00-53-00-53-00-18-0A-00-00-1E-00-02-00-00-00-01-00-02-00-1E-00-18-00-00-00-CA-FE-4A-47-8E-3B-8D-46-0C-CB-8F-47-CC-91-5A`

Hex контроля Crystal, первые 64 байта:

`01-00-01-01-00-01-18-00-65-43-52-65-73-6F-75-72-63-65-4D-65-73-68-43-6F-6D-70-6C-65-78-5F-50-53-01-00-00-01-00-01-00-11-C0-00-00-14-00-47-33-5F-4F-62-6A-65-63-74-5F-43-72-79-73-74-61-6C-5F-30`

Wrapped landscape:

| Offset | Size | Поле | Контроль | Status |
|---|---:|---|---|---|
| 0 | 8 | `GENOMFLE` | | измерение, 3360/3360 |
| 8 | 2 | wrapper version | `1` | измерение |
| 10 | 4 | tableOff | `2617` | измерение |
| 14 | 6 | header | `01 00 01 01 00 01` | измерение корпуса |
| 20 | 2 | имя класса | индекс `0` = `eCResourceMeshComplex_PS` | измерение |
| 22 | 3 | header | `01 00 00` | C |
| 25 | 2 | object version | `0x53` | измерение wrapped корпуса |
| 27 | 2 | property system | `0x53` | измерение wrapped корпуса |
| 29 | 4 | размер тела | `2584` | измерение; `tableOff-33` |
| 33 | 2 | property list version | `0x1E` | измерение, 5403/5403 непустых |
| 35 | 4 | propertyCount | `2` | измерение, 5403/5403 |
| 39 | | `BoundingBox` `bCBox` size 24 | | измерение |
| | | `ResourcePriority` `float` size 4 | `0.0` | измерение, 5403/5403 payload `0` |
| | 2 | class version | `35` | измерение; смысл C |
| | 2 | resource version | `30` | измерение; 5402 файла `30`, 1 файл `1` |
| | 4 | U32 после resource version `>= 0x17` | `1520` | измерение; смысл R |
| | 4 | resource priority float | `0.0` | измерение |
| | 4 | element count | `2` | измерение |
| | | elements | | см. ниже |
| tableOff | | таблица `DEADBEEF` до EOF | 7 строк | измерение wrapped корпуса |

Unwrapped Crystal начинается сразу с property-object. При property system `< 81` после размера тела читается length-prefixed имя объекта: на Crystal это `G3_Object_Crystal_01`. При property system `< 82` текущий `GenomeReader` пропускает 20 байт. На Crystal эти 20 байт начинаются `10-80-9C-9A-07-E0-44-42-A7-33-BC-FB-D8-DA-63-54-00-00-00-00`. Смысл 20 байт не доказан.

На всех 5403 непустых файлах свойства одинаковы: `BoundingBox:bCBox` size 24 и `ResourcePriority:float` size 4. Payload `ResourcePriority` везде `0.0`.

После свойств текущий reader читает class version, resource tail, resource priority, element count и elements. На 5403 непустых файлах walker дошёл ровно до конца payload / EOF.

Class version: `35` ×5357, `34` ×46. 46 файлов: `G3_EditSupporter_01` 21, `G3_PhysicSupporter_01` 17, `G3_Myrtana_Static_Objects_01` 6, `G3_EditSupporter_Anchor_01` 1, `Intern_EditorHelper_EPS` 1.

Resource version `30` на 5402 файлах. Единственный `1`: 492-байтный `New_Landscape_Cell_00.xcmsh`. При resource version `< 0x1E` reader дополнительно читает U16; на этом файле U16 `1`.

Element count: чаще `1` ×3911. Max 26: `G3_Myrtana_GoldenHind_01.xcmsh`.

Element version на корпусе: `5` ×8260, `4` ×903, `3` ×129, `2` ×7, `1` ×1. Контроли landscape / Crystal / chapel / seamesh имеют element version `5`.

FVF на корпусе: `466` ×6845, `1234` ×764, `146` ×580, `722` ×469, `402` ×415, `210` ×163, `978` ×63, `274` ×1. Смысл битов FVF в этом проходе не назначался.

Поток element, как его читает текущий `XmshParser`:

| Поле | Status |
|---|---|
| U16 version | измерение |
| U32 FVF | измерение |
| 24 байта bbox | reader skip; смысл как box C |
| U32 size hint | измерение; смысл R |
| material string | измерение |
| I32 stream count | измерение |
| streams: I32 type, U16, array | измерение |

Типы stream на корпусе: `0` indices, `1` positions, `3` normals встречаются на всех 9300 элементах. `5` specular нет только у 492-байтного `New_Landscape_Cell_00`. `4` diffuse нет на элементах 826 файлов. `12` UV0 ×8557. `64` ×8309. `73` ×2263. `15`/`18`/`21` — дополнительные UV. `72` ×12.

Material: 9164 строки `.xshmat`, 136 строк `.xmat`. `.xmat` чаще у EditSupporter и части старых `NW_*` имён.

При element version `>= 3` reader пропускает два массива. При `>= 2` читает группы с двумя массивами и хвостом 84 байта. При `>= 4` пропускает 24-байтные записи и ещё один массив. Эти хвосты на первом проходе оставлены как layout текущего reader; семантика групп/charts не доказана.

`XmshParser.Parse` после разбора меняет Y/Z у позиций, нормалей и BoundingBox. Это поведение reader, не раскладка файла.

Таблица wrapped landscape Cell_4: `[0] eCResourceMeshComplex_PS`, `[1] BoundingBox`, `[2] bCBox`, `[3] ResourcePriority`, `[4] float`, `[5] G3_Nature_Ground_Snow_01_B.xshmat`, `[6] G3_Nature_Trans_Grass_Snow_01_A.xshmat`.

## 5. Структура `.xlmsh`

`.xlmsh` — не mesh geometry. Это `eCResourceMeshLoD_PS`.

Hex unwrapped `G3_Myrtana_House_Small_01.xlmsh` начинается:

`01-00-01-01-00-01-14-00-65-43-52-65-73-6F-75-72-63-65-4D-65-73-68-4C-6F-44-5F-50-53-01-00-00-01-00-01-00`

Hex wrapped `G3_Myrtana_House_Blockhut_Stone_Burned_01.xlmsh` начинается `GENOMFLE`, tableOff `117`.

На всех 108 файлах свойства одинаковы:

| Свойство | Тип | Size | Корпус |
|---|---|---:|---|
| `LoDScale` | `float` | 4 | payload `00 00 80 3F` = `1.0` на 108/108 |
| `BoundingBox` | `bCBox` | 24 | измерение |
| `ResourcePriority` | `float` | 4 | `0.0` на 108/108 |

После свойств на всех 108: class version `23`, resource version `30`, U32, затем I32 count и count имён `.xcmsh`. Walker дошёл до конца payload / EOF на 108/108.

| Count стадий | Файлов |
|---:|---:|
| 2 | 104 |
| 3 | 4 |

4 файла с тремя стадиями: `G3_Object_Crane_01`, `G3_Object_Herbs_Cinnamon_01`, `G3_Object_Shelf_Weapons_02`, `G3_Object_Statue_King_01`. Имена: `{stem}.xcmsh`, `{stem}_LOD1.xcmsh`, `{stem}_LOD2.xcmsh`.

Первое имя совпало со stem файла на 108/108. Второе имя на 108/108 оканчивается `_LOD1.xcmsh`. Все 220 названных `.xcmsh` существуют под `D:\Data\Data\_compiledMesh`.

U32 после resource version: `84` ×84, `88` ×24. Смысл не доказан.

Wrapped таблица burned: `[0] eCResourceMeshLoD_PS`, `[1] LoDScale`, `[2] float`, `[3] BoundingBox`, `[4] bCBox`, `[5] ResourcePriority`, `[6] G3_Myrtana_House_Blockhut_Stone_Burned_01.xcmsh`, `[7] ..._LOD1.xcmsh`. После resource tail wrapped файл хранит U16-индексы `6` и `7`.

`XmshParser.Parse` на всех 108 `.xlmsh`: `not xcmsh: eCResourceMeshLoD_PS`. `WpfResourceResolver` ищет внутри файла ASCII-имена `.xcmsh` и открывает high mesh, если имя не похоже на LOD. Это поведение редактора, не отдельный format reader.

## 6. Текущий reader

`XmshParser.Parse` на `D:\Data\Data`:

| Корпус | Success | Failure |
|---|---:|---:|
| `.xcmsh` 5411 | 5403 | 8 пустых `empty file` |
| `.xlmsh` 108 | 0 | 108 `not xcmsh: eCResourceMeshLoD_PS` |

Контроли landscape Cell_4, Crystal, Varant Cell_4, chapel, castle, seamesh, оба `New_Landscape_Cell_00` читаются. Landscape Cell_4: 2 submesh, 30 vertices, 27 triangles. Crystal: 2 submesh, 755 vertices, 453 triangles. Живой 8734-байтный override: 1 submesh, 81 vertices, 128 triangles. 492-байтный файл: 1 submesh, 4 vertices, 2 triangles.

`WorldFile.Open`:

- wrapped landscape: `node version not supported: 0x1`
- unwrapped Crystal: `old/unsupported format (need GENOMFLE)`
- unwrapped House_Small `.xlmsh`: `old/unsupported format (need GENOMFLE)`

`WorldFile.Open` читает `.lrentdat` / `.node`, не mesh.

## 7. Pak

`_compiledMesh.pak` 469926307 байт, SHA `057F969522ACC0863052EB0F0C832E53E626329AF10339352026F0B02BB106FA`. 6282 entries: 5392 `.xcmsh`, 108 `.xlmsh`, 782 `.xnvmsh`. Hash `.xcmsh`/`.xlmsh` против loose `D:\Data\Data\_compiledMesh`: match 5500, miss 0, diff 0.

18 loose файлов `G3_Master_Collisions_01\*_COL.xcmsh` в `.pak` нет. Они есть в `_compiledMesh.p00` и совпали с loose, включая 8 пустых.

`_compiledMesh.p00` 4762562 байт, SHA `6E9CA3DE41A1C866194D7BFBED6DD17B4ECAAEA0A1404D924E8C31115D8CA9F2`. 59 entries. Против loose: match 30, diff 29. Против `.pak`: match 12, diff 29, нет в pak 18.

29 отличающихся p00 файлов — overlay, не порча loose. Пример: loose/pak `G3_Armor_Shield_Knight_01.xcmsh` 21401 байт, начало без `GENOMFLE`; p00 21436 байт, начало `GENOMFLE`. Другие diffs меняют size в обе стороны. Полный список 29 hash в паспорт не копировался; измерение локальное 2026-12-23.

Контроли landscape Cell_4 и Crystal внутри `.pak` совпали с loose. Compression landscape/Crystal `2`, House_Small `.xlmsh` `0`, encryption `0`.

## 8. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `D:\Data\Data` `.xcmsh` / `.xlmsh` | 5411 / 108 |
| непустой `.xcmsh` class `eCResourceMeshComplex_PS` | 5403/5403 |
| свойства `BoundingBox` + `ResourcePriority` | 5403/5403 |
| `ResourcePriority` payload `0.0` | 5403/5403 |
| walker payload до конца | 5403/5403 |
| `XmshParser.Parse` Success | 5403 `.xcmsh`, 0 `.xlmsh` |
| `.xlmsh` class `eCResourceMeshLoD_PS` | 108/108 |
| `.xlmsh` свойства `LoDScale`/`BoundingBox`/`ResourcePriority` | 108/108 |
| `.xlmsh` `LoDScale=1.0` | 108/108 |
| `.xlmsh` стадии 2 или 3, имена существуют | 108/108 |
| `_compiledMesh.pak` hash `.xcmsh`/`.xlmsh` | 5500/5500 |
| `WorldFile.Open` Success | 0 |

## 9. Opaque / unknown

- Смысл 20 байт после object name при property system `< 82`.
- Смысл U32 после resource version `>= 0x17`.
- Смысл class version `35` / `34` / `23`.
- Смысл FVF bits и части stream types `64`/`72`/`73`.
- Хвосты element version `>= 2` после streams.
- Почему 8 `*_COL.xcmsh` пустые.
- Почему `_compiledMesh.p00` хранит 29 других mesh/LoD файлов.
- Runtime-выбор стадии LoD по `LoDScale` и дистанции.

## 10. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, census header/property/element/LoD, `XmshParser.Parse`, hash `_compiledMesh.pak` / `.p00`, `WorldFile.Open`. Writer `LandscapePlane` в этом проходе не гонялся. Round-trip не измерялся.

## 11. Open questions

- Какое поле `eCResourceMeshComplex_PS::Read` / `eCResourceMeshLoD_PS::Read` считает версией.
- Нужен ли отдельный reader `.xlmsh` в Formats, или достаточно текущего resolver.
- Как игра выбирает `_COL.xcmsh` рядом с visual `.xcmsh`. Эти 18 файлов лежат в `_compiledMesh`, не в `_compiledPhysic`.

## 12. История

- 2026-12-23: измерен корпус `.xcmsh` / `.xlmsh`, текущий `XmshParser`, `_compiledMesh.pak` / `.p00`; паспорт первого прохода. Парсер не менялся.
