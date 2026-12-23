# XNVMSH — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.xnvmsh`. Известный `XnvmshParser` заново не разбирался. Статус A не ставится: нет test project.  
**Reader эталона:** `XnvmshParser.Parse` ищет первый блок `NXS\x01MESH` и читает вершины/индексы треугольного cook. Convex `NXS\x01CVXM` этот reader отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Дерево `D:\Data\Data\_compiledPhysic` не смешивается с розничным pak cook.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), visual mesh [../xcmsh/README.md](../xcmsh/README.md).

## 1. Scope и варианты

`.xnvmsh` — compiled collision resource класса `eCResourceCollisionMesh_PS`. Расширение не navigation mesh и не `.xnav`. Внутри лежит PhysX cook: треугольный `NXS\x01MESH` либо convex `NXS\x01CVXM`. Игра берёт collision из `_compiledPhysic.pak` и соседних landscape `.xnvmsh` в `_compiledMesh.pak`.

Локальный поиск 2026-12-23:

| Корень | `.xnvmsh` |
|---|---:|
| `D:\Data\Data` | 7518 |
| `D:\Data\Data\_compiledPhysic` | 6736 |
| `D:\Data\Data\_compiledMesh` | 782 |
| `D:\Data\testLevel\_compiledPhysic` | 2 |
| `D:\Gothic 3` loose | 2 |
| `D:\Gothic 3\Data\_compiledPhysic.pak` | 6735 |
| `D:\Gothic 3\Data\_compiledMesh.pak` | 782 |
| `D:\GWE` | 0 |

`D:\Gothic 3\Data\_compiledPhysic` держит два loose файла: `New_Landscape_Cell_00_COL.xnvmsh` 408 байт и `G3_Myrtana_Vangard_Castle_01_COL.xnvmsh` 1050162 байт. Первый совпал с `D:\Data\Data` и `D:\Data\testLevel`. Второй совпал с `testLevel` и в `D:\Data\Data\_compiledPhysic` отсутствует. `_compiledPhysic.p00` / `.cpt` нет.

Два разных корпуса нельзя смешивать:

| Корпус | Дата | MESH dword | CVXM dword | Hash vs pak |
|---|---|---:|---:|---|
| retail `_compiledPhysic.pak` / landscape в `_compiledMesh.pak` | установка игры | 0 | 2, один файл 0 | эталон игры |
| loose `D:\Data\Data\_compiledPhysic` + landscape `_compiledMesh` | 2022-02-17, плюс 1 файл 2026-12-19 | 1 на `NXS` offset 72 | 3, один файл 0 | 0 совпадений |

На 6693 из 6735 pak-файлов loose копия больше ровно на 62 байта. Остальные 42 отличаются сильнее: часть loose файлов 2022 потеряла `NXS` или получила несколько вложенных cook.

Варианты loose `D:\Data\Data` 7518:

| Вариант | Count | Признак |
|---|---:|---|
| wrapped `NXS MESH` на offset 72 | 4584 | dword `1`, class `eCResourceCollisionMesh_PS` |
| wrapped `NXS CVXM` на offset 72 | 2794 | dword `3`, дальше `ICE\x01CLHL` |
| wrapped, `NXS MESH` позже | 105 | offset 64 = U32 `30`, первый `NXS` с offset 135..394799, dword `0` |
| wrapped, без `NXS` | 33 | objSize `98`, payload без `NXS` |
| wrapped, `NXS CVXM` на offset 153 | 1 | `G3_Object_Crategroup_01_CV.xnvmsh`, dword `0` |
| unwrapped property-object | 1 | `New_Landscape_Cell_00_COL.xnvmsh`, начало `01 00 01 01 00 01 1A 00` |

Все 7517 wrapped файлов: wrap `1`, header `01 00 01 01 00 01`, versions `0x53`/`0x53`, `DEADBEEF` на `tableOff`, таблица 3 строки до EOF, класс `eCResourceCollisionMesh_PS`. Свойство одно: `ResourcePriority` / `float` / size 4.

Имена loose: `_COL` 1900, `_CV` 608, landscape cell 782, прочие 4228 (`BBQ_Base.xnvmsh`, `Chest_Base.xnvmsh`, дома без суффикса). Все 608 `_CV` содержат `NXS CVXM`. Ещё 2187 CVXM файлов суффикса `_CV` не имеют.

Размеры loose: min 408, max 3468476, median 9896. Уникальных SHA-256: 7063. Самая большая одинаковая группа: 139 файлов `G3_World_Seamesh_*_COL.xnvmsh`, 453 байта, SHA `359B58EF79CB215117847C4DE476D009DA24A8FDD3050B0C7CF4A73CD4BD0556`.

Варианты retail pak:

| Том | Count | wrapped | unwrapped | MESH dword 0 | CVXM dword 2 |
|---|---:|---:|---:|---:|---:|
| `_compiledPhysic.pak` | 6735 | 5249 | 1486 | 3940 | 2794 |
| `_compiledMesh.pak` | 782 | 782 | 0 | 782 | 0 |

Pak `_compiledPhysic.pak`: 3940 MESH + 2795 CVXM. Один CVXM dword `0`: `G3_Object_Crategroup_01_CV.xnvmsh`, `NXS` на offset 153. Unwrapped pak файлы начинаются `01 00 01 01 00 01 1A 00` и несут length-prefixed имя класса.

## 2. Источники знаний

- `XnvmshParser`: текущий reader треугольного cook; вершины ×100, затем swap Y/Z как у `XmshParser`
- `MeshCollisionCook.Wrap`: editor writer GENOMFLE-обёртки вокруг cook dword 0
- `docs/re/DEC-00R.md`: PhysX triangle/convex cook; Gothic 3 грузит MESH dword 0
- retail/editor `Engine.dll`: `.xnvmsh`, `eCResourceCollisionMesh_PS`, `eCResourceCollisionMesh_PS::Read`, `NxCookTriangleMesh`, `ResourcePriority`
- retail/editor `Game.dll`: `_compiledPhysic`
- retail/editor `Importer.dll`: `eCResourceCollisionMesh_PS`, `GetProprietaryFileExt`; ASCII `.xnvmsh` в этом проходе не найден
- `D:\Data\Data\Genome.exe` / `Genome.pdb`: `.xnvmsh`, `eCResourceCollisionMesh_PS`
- retail `NxCooking.dll`: `NxCookTriangleMesh`
- retail/editor `SharedBase.dll`: этих строк нет
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Сообщение `old version not supported` не доказывает, какое именно поле файла является версией.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `_compiledPhysic/BBQ_Base.xnvmsh` | 954 | `78620EA788ED9046B6550E1004FB1C7AEE6C2D1CC9AA3DC2DF0B0C43B882CF6E` | loose 2022 wrapped MESH dword 1, tableOff 892 |
| `_compiledPhysic/G3_Architecture_Arena_Manege_01_COL.xnvmsh` | 51599 | `1BA0F927FB89ABFF8D68CA7E2FEB7665EE18CF1213E6823B9C360702A02214A9` | editor physic tree; не смешивать с pak |
| `_compiledMesh/G3_Nordmar_Landscape_01/lod/G3_Nordmar_Landscape_Cell_4.xnvmsh` | 1414 | `B42EC2051B1995CA32626873D5E11AF41128E6F9038ED03A5437F03402D0420D` | loose landscape MESH dword 1 |
| `_compiledMesh/G3_Varant_Landscape_01/lod/G3_Varant_Landscape_Cell_4.xnvmsh` | 543 | `7C6F3189086B97648A4069578B5C268F08C8DBC9003F613377A5A12C42FB01D7` | loose landscape MESH dword 1 |
| `_compiledPhysic/G3_Armor_Helmet_Crone_01_CV.xnvmsh` | 8885 | `373A561CC8AA902A9F4F188810A08FE3932CAB493314FCBE62BD882FFB094520` | loose CVXM dword 3 |
| `_compiledPhysic/G3_Object_Bench_01.xnvmsh` | 15255 | `2030D095F2ACDFF9185FEA4E1394500C7D3E53D4FD02CE080260F31AE6066E06` | loose без `NXS` |
| `_compiledPhysic/G3_AI_Testlevel_Landscape_Silden_01.xnvmsh` | 3468476 | `96763722EFC0499EAF7160BCA96E305507688AA39AAC1886A5021B55073609F2` | loose, 20 блоков `NXS MESH` |
| `_compiledPhysic/G3_Object_Crategroup_01_CV.xnvmsh` | 22961 | `4E8167988E01895D96CCFCC346937290FA475603D894EBD55E88EF0557D57BC5` | CVXM на offset 153 |
| `_compiledPhysic/New_Landscape_Cell_00_COL.xnvmsh` | 408 | `EA5F048786BC94FDFA4DDDD3AF05CF3433C67627FD3D04A5DEC1618C5ED6D84A` | unwrapped editor cook dword 0 |
| `GAME/Data/_compiledPhysic/G3_Myrtana_Vangard_Castle_01_COL.xnvmsh` | 1050162 | `2A03488A3FD2C62749501D723DD73AD02B44D88CA52421F9B22113DDBD234D2B` | live loose editor cook dword 0 |
| `_compiledPhysic/G3_Myrtana_Faring_Castle_Donjon_04_COL.xnvmsh` | 356567 | `1C8EA5AAAB2D815B7DDA78FA93311292198DA01FD2549B4E05FCE1B65DE5DA70` | loose dword 1; pak 356505 |
| `_compiledPhysic/G3_Myrtana_Faring_House_Hut_02_COL.xnvmsh` | 11595 | `D5D0F33980C392A34BB37B49C83F78F4622EFF2F7CBADEE6A59BD28C15FCE94A` | loose dword 1; pak 11533 |
| `_compiledPhysic/G3_Myrtana_House_Small_01_COL.xnvmsh` | 28963 | `B3925531314643AFC1A43D6D3A68D969B5CA6D6FB3CCBFFE0D32C2863F577895` | loose house `_COL` |

Pak controls, hash не совпал с loose:

| Pak path | Size | SHA-256 | Notes |
|---|---:|---|---|
| `_compiledPhysic.pak::BBQ_Base.xnvmsh` | 892 | `88327F958BB5A5A8E32DE2BE8FE4A3C4F85584FB74F2FCF8E1C039402E6F4243` | unwrapped, MESH dword 0, nv/nt 7/6 |
| `_compiledPhysic.pak::G3_Architecture_Arena_Manege_01_COL.xnvmsh` | 51537 | `5C0795DC98BE5A872DB90A27B9CFC371C4AD130434AE7A8EFD848AA324429259` | wrapped MESH dword 0 |
| `_compiledPhysic.pak::G3_Myrtana_Faring_Castle_Donjon_04_COL.xnvmsh` | 356505 | `EA71E1E8D72F5456373A33CB5A0E501916F3B8A13E68831BA9099DF1EF7FEAC8` | wrapped MESH dword 0, nv/nt 5731/9040 |
| `_compiledPhysic.pak::G3_Object_Bench_01.xnvmsh` | 15193 | `36524281AD277A85173F6B87254E33D81ECDFEF7BE69872366271FD125B69BB0` | unwrapped MESH dword 0; loose `NXS` нет |
| `_compiledPhysic.pak::G3_Armor_Helmet_Crone_01_CV.xnvmsh` | 8823 | `D7CE04EEF8B49AD41FB4C65E634DEBF22BEB16AA4BBC477669E0E74B103DC0DC` | wrapped CVXM dword 2 |
| `_compiledPhysic.pak::G3_AI_Testlevel_Landscape_Silden_01.xnvmsh` | 3468414 | `B49B859675D69A2B553E8F182AEC29CAD5306D5AC307A29B15C7D4B87EB38B97` | unwrapped MESH dword 0, nv/nt 983/1758 |
| `_compiledMesh.pak::G3_Nordmar_Landscape_01/lod/G3_Nordmar_Landscape_Cell_4.xnvmsh` | 1352 | `034F0EDBF885EBFCC5CEB9F5FE79F3EB5C57E722AE4E585785A62B1F3CF918E1` | wrapped MESH dword 0, nv/nt 10/9 |

Donjon loose и pak имеют одинаковые nv/nt 5731/9040. BBQ loose и pak: 7/6. Landscape Cell_4: 10/9. Silden loose parser читает первый из 20 cook: 973/1362; pak Silden один MESH 983/1758.

## 4. Структура блоков

Рабочий wrapped MESH/CVXM каркас на offset 72. Все многобайтные поля little-endian.

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 8 | bytes | `GENOMFLE` | B на wrapped корпусе |
| 8 | 2 | U16 | wrapper version `1` | B |
| 10 | 4 | I32 | tableOff | B |
| 14 | 11 | bytes | `01 00 01 01 00 01 00 00 01 00 00` | B на 7517 wrapped |
| 25 | 4 | U16+U16 | `0x53` / `0x53` | B |
| 29 | 4 | U32 | objSize | B как поле; граница объекта относительно cook не доказана |
| 33 | 2 | U16 | property version `0x1E` | B |
| 35 | 4 | U32 | propertyCount `1` | B |
| 39 | 14 | property | `ResourcePriority` / `float` / size 4 | B имя/тип/размер |
| 49 | 4 | bytes | payload свойства | R: `00000000` на 2402/7517; иначе часто повтор байт cook/пути |
| 53 | 2 | U16 | `0x40` | B на 7517 |
| 55 | 1 | U8 | `0` | B на измеренных контролях |
| 56 | 4 | bytes | повтор payload offset 49 | B на 7517/7517 |
| 60 | 4 | U32 | наблюдались `1`..`8+` | R |
| 64 | 4 | U32 | на MESH72 не равен длине cook | R |
| 68 | 4 | U32 | `0` на MESH72/CVXM72 | B на этих вариантах |
| 72 | 8 | bytes | `NXS\x01MESH` или `NXS\x01CVXM` | B на 7378 wrapped |
| 80 | 4 | U32 | cook dword | B: retail MESH `0`, loose 2022 MESH `1`; retail CVXM `2`, loose 2022 CVXM `3` |
| 84 | 4 | U32 | на loose MESH72: `9`/`11`/`19` | R |
| 88 | 4 | U32 | `0x3A83126F` на 4584 loose MESH72 | B как константа корпуса |
| 92 | 4 | U32 | `255` на 4584 loose MESH72 | B как константа корпуса |
| 96 | 4 | U32 | `0` на 4584 loose MESH72 | B |
| 100 | 4 | I32 | nv, как читает `XnvmshParser` | B для parser overlay |
| 104 | 4 | I32 | nt | B для parser overlay |
| 108 | nv*12 | float3 | вершины cook | B для parser overlay; масштаб ×100 делает reader |
| далее | … | indices | 1/2/4 байта по nv | B для parser overlay |
| после индексов до tableOff | … | bytes | остальной cook | R |
| tableOff | … | table | `eCResourceCollisionMesh_PS`, `ResourcePriority`, `float` | B |

`ResourcePriority` payload нельзя читать как доказанный float: на BBQ_Base байты `95 00 00 00` повторяются на offset 56 и не равны `0.0`. Смысл поля остаётся U.

Unwrapped розничный/editor вариант начинается `01 00 01 01 00 01 1A 00`, затем length-prefixed `eCResourceCollisionMesh_PS`. На `New_Landscape_Cell_00_COL.xnvmsh` `NXS MESH` стоит на offset 105, dword `0`, nv/nt 4/2. На pak `BBQ_Base` `NXS` на offset 135.

Вариант без `NXS` на offset 72 после offset 64 держит U32 `30`, дальше RAW. 33 loose файла `NXS` не содержат вовсе. 105 loose файлов содержат один или несколько `NXS MESH` позже; Silden содержит 20.

Convex cook после `NXS CVXM` на контроле Crone: dword, затем `ICE\x01CLHL`. Дальнейшая convex-раскладка на первом проходе RAW.

## 5. String tables и remapping

Wrapped файлы держат таблицу из трёх строк: класс, `ResourcePriority`, `float`. Индексы свойства: name `1`, type `2`. Unwrapped файлы несут length-prefixed строки, внешней `DEADBEEF`-таблицы нет.

## 6. References / GUID

Отдельного GUID collision в измеренном wrapped prefix нет. Имя файла обычно stem visual mesh плюс `_COL` / `_CV`, но 4228 loose имён без этих суффиксов. Связь entity `eCCollisionShape_PS` → leaf `.xnvmsh` в этом проходе по `.node` не пересчитывалась.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| GENOMFLE / table | B | 7517/7518 loose; 1 unwrapped |
| class `eCResourceCollisionMesh_PS` | B | 7517 wrapped |
| `ResourcePriority` name/type/size | B | payload R |
| `NXS MESH` / `NXS CVXM` | B | magic измерен |
| MESH dword 0 vs 1 | B | pak 0, loose 2022 на offset 72 равен 1 |
| CVXM dword 2 vs 3 | B | pak 2, loose 2022 на offset 72 равен 3 |
| nv/nt/vertices/indices | B | только треугольный cook текущего parser |
| остальной PhysX tree / materials / opcode | R | parser не читает |
| convex payload | R | parser отвергает |
| файлы без `NXS` | U | 33 loose |

## 8. Текущий reader

`XnvmshParser.Parse` на loose `D:\Data\Data` 7518:

| Результат | Count |
|---|---:|
| Success | 4684 |
| `xnvmsh has no NXS triangle cook` | 2828 |
| `xnvmsh triangle index is outside the vertex list` | 6 |

2828 = 2795 CVXM + 33 без `NXS`. Parser берёт первый `NXS MESH` в файле, поэтому Silden Success читает только первый cook.

6 loose index fail: `G3_Myrtana_Dungeon_V06_S01_02/03/04`, `G3_Nordmar_Innos_Monastery_Entrance_01_COL`, landscape `Cell_264` / `Cell_308`.

Retail pak: `_compiledPhysic.pak` parse 3936 / 2799; `_compiledMesh.pak` parse 780 / 2. Те же 4 physic + 2 landscape index fail. CVXM pak тоже отвергается.

Контроли BBQ, Manege, landscape Cell_4, New_Landscape, Castle, Donjon, Hut_02, House_Small читаются. Castle: 24288 vertices, 41462 triangles. Donjon: 5731 / 9040.

`WorldFile.Open`:

- wrapped BBQ / landscape / Castle: `node version not supported: 0x1`
- unwrapped New_Landscape: `old/unsupported format (need GENOMFLE)`

`WorldFile.Open` читает `.lrentdat` / `.node`, не collision cook.

Корпус parser гонялся существующей `GenomeWorldEditor.Vortice.Formats.dll` Debug. После compile-fix `f9e3707` текущий `Formats.csproj` собрался в temp с 0 ошибок. Парсер `.xnvmsh` не менялся.

## 9. Pak

`_compiledPhysic.pak` 112217479 байт, SHA `1A33E89FDB5BC9F80DF5F14448B72699C4D49DF1A2F5253ABCCBDC28746DE6C8`. Header `00-00-00-00` + `G3V0`. `G3PakArchive.Read` entries 6735, все `.xnvmsh`. Encryption 0. Compression `0` ×2234, `2` ×4501.

Hash против loose `D:\Data\Data\_compiledPhysic`: match 0, miss 0, diff 6735. Имена совпали, байты нет.

`_compiledMesh.pak` 782 `.xnvmsh`, все wrapped MESH dword 0, hash против loose landscape: match 0, diff 782.

Не копировать `D:\Data\Data\_compiledPhysic` в игру. Розничный cook — pak dword 0 / CVXM dword 2.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `D:\Data\Data` `.xnvmsh` | 7518 |
| wrapped class `eCResourceCollisionMesh_PS` | 7517/7517 |
| свойство `ResourcePriority` size 4 | 7517/7517 |
| payload offset 49 равен байтам offset 56 | 7517/7517 |
| retail MESH dword | 0 на всех найденных pak MESH |
| loose 2022 MESH на offset 72 dword | 1 на 4584/4584 |
| `_compiledPhysic.pak` hash vs loose | 0/6735 |
| `_compiledMesh.pak` landscape hash vs loose | 0/782 |
| `XnvmshParser` Success loose | 4684/7518 |
| `WorldFile.Open` Success | 0 |

## 11. Opaque / unknown

- Смысл payload `ResourcePriority`.
- Смысл U32 на offset 60/64 wrapped каркаса.
- Почему objSize на большинстве wrapped файлов не доходит до `tableOff`.
- Полная раскладка PhysX cook после nv/nt/indices.
- Convex cook кроме magic/dword/`ICE CLHL`.
- 33 loose файла без `NXS` и 105 loose файлов с поздним/множественным `NXS`.
- Почему 6 файлов дают index outside vertex list.
- Почему 42 pak/loose пары отличаются не на 62 байта.

## 12. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, census header/NXS/dword, `XnvmshParser.Parse`, hash `_compiledPhysic.pak` / landscape в `_compiledMesh.pak`, `WorldFile.Open`. Writer `MeshCollisionCook` / `cook.exe` в этом проходе не гонялся. Round-trip не измерялся.

## 13. Open questions

- Какое поле `eCResourceCollisionMesh_PS::Read` считает версией cook.
- Как игра читает unwrapped pak `.xnvmsh` без `GENOMFLE`.
- Нужен ли reader convex `.xnvmsh` для overlay.
- Почему parser index width не подходит к 6 файлам.

## 14. История

- 2026-12-23: измерен loose корпус `.xnvmsh`, розничные `_compiledPhysic.pak` / landscape в `_compiledMesh.pak`, текущий `XnvmshParser`; паспорт первого прохода. Парсер не менялся.
