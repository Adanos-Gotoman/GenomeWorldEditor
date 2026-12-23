# DEC-00R — Knowledge Recovery

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Правило:** известные форматы заново не разбирались. Ниже собраны уже существующие реализации, прежние измерения, ссылки на локальные DLL/PDB и найденные пробелы/противоречия.

Статусы ниже — предварительные метки восстановления, не закрытие форматного тикета. Паспорт, корпус SHA-256 и регрессионные тесты относятся к DEC-01 и далее.

## 1. Источники знаний

### 1.1 Репозиторий GWE

| Источник | Что уже зафиксировано |
|---|---|
| `GenomeWorldEditor.Vortice.Formats/` | Текущие readers/writers |
| `gwe_gameformats.txt` | Краткая схема `.sec` / `.secdat` / `.lrgeodat` / `.node` / `.lrentdat` |
| `gwe_changelog.txt` | TPLE/G3Class, Entity Admin, decompiler reset |
| `gwe_landscape_changelog.txt` | Ландшафт, cook, ContextBox, Save world |
| `docs/DECOMPILATION_ROADMAP.md` | Целевая архитектура и DEC-тикеты |
| Комментарии парсеров | Порт с `genome-re` Android и сверка TPLE с g3dit |

Локальная копия исходников `genome-re` и дерево g3dit на этой машине в `D:\GWE`, Documents, Downloads и Desktop не найдены. Ссылки на них пока живут только в комментариях GWE и в `gwe_changelog.txt`.

### 1.2 Локальная среда, только чтение

| Путь | Роль |
|---|---|
| `D:\Gothic 3\` | Розничная игра 1.75.20108.14: `Gothic3.exe`, `Engine.dll`, `Game.dll`, `SharedBase.dll`, `Importer.dll`, `NxCooking.dll` |
| `D:\Gothic 3\Data\` | Паки игры и loose `Projects_compiled` |
| `D:\Data\Data\` | Редакторское дерево: loose compiled-ресурсы, `Projects_compiled`, Templates |
| `D:\Data\Data\Genome.exe` + `Genome.pdb` | Оригинальный Genome Editor, 2024-11-24. PDB 18 010 112 байт |
| `D:\Data\Data\Engine.dll`, `Game.dll`, `SharedBase.dll` | DLL редакторской сборки, отдельно от розничных DLL игры |

`Genome.pdb` содержит ASCII-имена `gCProject`, `eCEntity`, `gCTemplate`, `bCPropertyObjectBase`, `eCArchiveFile`. Строк `GENOMFLE` / `GENOMETP` / `GENOMEDL` в этом PDB нет.

### 1.3 Где в локальных бинарниках встречаются уже известные имена

Проверка 2026-12-23 — наличие ASCII-строки, не разбор кода.

| Имя | Розница `D:\Gothic 3` | Редактор `D:\Data\Data` |
|---|---|---|
| `GENOMFLE` | `Engine.dll`, `Game.dll` | в проверенных editor DLL/EXE/PDB не найдено |
| `GENOMEDL` | в розничных Engine/Game/SharedBase/Importer не найдено | `Game.dll` |
| `GENOMETP` | не найдено | не найдено |
| `eCEntity` | `Engine.dll`, `Game.dll`, `Importer.dll`, `Script.dll` | PDB редактора |
| `gCProject` / `gCWorld` / `gCWorkspace` | `Game.dll`; `gCProject` также `Importer.dll`, `Script.dll` | `Genome.exe`, PDB |
| `gCTemplateLayer` | `Game.dll` | `Genome.exe` |
| `eCResourceMeshComplex_PS` | `Engine.dll`, `Importer.dll` | — |
| `eCResourceAnimationActor_PS` | `Engine.dll`, `Importer.dll` | — |
| `eCResourceAnimationMotion_PS` | `Engine.dll`, `Game.dll`, `Importer.dll`, `Script.dll` | — |
| `eCResourceShaderMaterial_PS` | `Engine.dll`, `Importer.dll` | — |
| `eCResourceCollisionMesh_PS` | `Engine.dll`, `Importer.dll` | — |
| `eCCollisionShape_PS` | `Engine.dll`, `Game.dll`, `Importer.dll`, `Script.dll` | — |
| `gCNavZone_PS` / `gCNavPath_PS` / `gCNPC_PS` / `gCNavigation_PS` | `Game.dll`, `Importer.dll`; часть имён также `Script.dll` | — |
| `bCAccessorPropertyObject` / `bCPropertyObjectBase` | `SharedBase.dll` и почти все Genome DLL | PDB: `bCPropertyObjectBase` |
| `eCArchiveFile` | `Engine.dll`, `Game.dll`, `Importer.dll` | `Genome.exe`, editor `Engine.dll`/`Game.dll`, PDB |

`GENOMETP` как ASCII в этих бинарниках не найден, но лежит в самих `.tple` сразу после GENOMFLE-обёртки. Это пробел для точечной сверки с PDB/g3dit, не повод заново разбирать TPLE.

## 2. Инвентарь реализаций GWE

Общие примитивы:

- `BinCursor` — little-endian курсор.
- `GenomeReader` — минимальный GENOMFLE + `bCAccessorPropertyObject`, порт с Android.
- Отдельный класс `R` остаётся в `NodeFile`, `XmotParser`, `XactGeometryParser`, `SptFile`. `WorldFile`, `SecDat`, `LrentdatExtractor`, `XactParser` наследуют `BinCursor` через свой `R`.

| Формат | Reader | Writer / edit | Основные вызовы | Предварительный статус |
|---|---|---|---|---|
| GENOMFLE container | `GenomeReader`, обёртки в каждом парсере | `WorldFile.Bytes`, `SecDat.Write`, `SectorStamp`, `PlaneWorld`, `LandscapePlane`, `MeshCollisionCook` | почти все форматы | B для magic/offset/DEADBEEF на розничных образцах; единого bounded reader нет |
| `.pak/.p00/.p01` | `G3PakArchive` | нет packer в Formats | `PakStore`, browser | B: magic `305419896` + `G3V0`, zlib 2 |
| `.prj/.prjdat` | `ProjectChain` | копия цепочки в `UncompiledProject` / `WorldCompile` | Open World | B для измеренного `Projects.prj` 269 байт; полного property decode нет |
| `.wks` | нет | нет | — | U как парсер; файл измерен: без GENOMFLE, класс `gCWorkspace` |
| `.wrl/.wrldat` | нет отдельного decoder | копирование/запись пути в compile | `PlaneWorld`, `UncompiledProject` | C: `.wrl` начинается с GENOMFLE, payload как свойства не разобран |
| `.wrldatasc` | текстовый список в `ProjectChain` | `SectorStamp`, Save world | Open World | B: UTF-8 `[Sector.List]`, `name=true/false` |
| `.sec/.secdat` | `SecDat` | `SecDat.Write` | Sector Data, `ProjectChain` | B: список имён слоёв; часть `.sec` не этот контейнер |
| `.lrgeo` | UI прячет/не открывает как меш | `SectorStamp.WriteGeometryLayer` | Sector Data | C: `gCGeometryLayer`, коробку не хранит |
| `.lrgeodat` | `SectorDoor`, `WorldProxyImportService.TryReadContextBox`, `SectorSaveService` | `SectorStamp.PatchDoor` пишет обе копии ContextBox | двери сектора | B для ContextBox; остальные поля слоя не сведены в один reader |
| `.node` | `WorldFile`, `NodeFile`, `LrentdatExtractor` | `WorldFile` + `SectorSaveService` | Build World, Save world | B для GENOMFLE/0x53/матрицы/GUID; семантика property sets частичная |
| `.lrent/.lrentdat` | `WorldFile`, `LrentdatExtractor` | `WorldFile` + Save world | динамики, NPC | B для GENOMEDL/0x53; 8 файлов ранее падали `IndexOutOfRangeException` |
| `.tple` | `TemplateFileReader` | нет writer; есть мост `TryConvertTemplatePropertySet` | Entity Admin Template Browser | B для обёртки/G3Class layout после сверки с g3dit; значения свойств в основном RAW |
| `.xcmsh/.xlmsh` | `XmshParser` | `LandscapePlane` пишет простой `.xcmsh` | импорт мешей | B для розничных landscape/static mesh |
| `.xnvmsh` | `XnvmshParser` | cook через 32-bit `cook.exe` | collision overlay, bake | B: вершины cook ×100, MESH dword 0 для Gothic 3 |
| `.xact` | `XactParser`, `XactGeometryParser`, `XactActor` | нет | актёры | B для геометрии/UV/материалов на проверенных головах и телах |
| `.xmot` | `XmotParser` | нет | Animation admin | B для воспроизведения; код анимации пользователь просил не трогать |
| `.xshmat` | `XshmatParser` | нет | материалы | B для путей текстур |
| `.ximg` / DDS | `XimgParser` | нет | текстуры | B для DDS payload; loose `.ximg` в `D:\Data\Data` сейчас 0 |
| `.spt` | `SptFile` + `tools/gwe_spt` | нет | деревья | C: preview/native mesh, не полное совпадение SpeedTree |
| `.xnav` | нет | нет | — | U |
| `.xlmp` | нет | нет | lightmaps | U; в редакторе lightmap path нет |
| `.info/.quest` | нет в Formats | нет | — | U для декомпилятора; это INI, не GENOMFLE |
| compiledinfos / stringtable | нет | нет | — | U |

Тестового проекта в решении нет. Регрессии форматов сейчас живут как ручные прогоны и записи в changelog.

## 3. Уже восстановленная структура

### 3.1 Контейнер GENOMFLE

Повторяющаяся схема, сверенная с розничными файлами:

- 8 байт `GENOMFLE` (`47 45 4E 4F 4D 46 4C 45`), не строка `GENOMFILE`.
- Далее wrapper version и абсолютный offset таблицы строк.
- Таблица начинается с `DEADBEEF`.
- Классовый блок заканчивается `DEADC0DE`.

Измеренные заголовки 2026-12-23, только первые 32 байта:

- `Projects.prj` (269): `GENOMFLE`, version `01 00`, table offset `0x54`.
- `G3_World_01.wrl` (91): `GENOMFLE`, table offset `0x34`.
- `Editor_Editor_Lineal_01.tple`: `GENOMFLE`, затем `GENOMETP` с offset `0x0E`.
- `CPT_Quest_NPC_01.lrentdat`: `GENOMFLE`, затем `GENOMEDL`, version `0x53`.
- `CPT_Dynamic_Objects_01_SHyb.node`: `GENOMFLE`, version `0x53` на offset 14, без `GENOMEDL`.
- `Workspace\Data.wks` (298): GENOMFLE нет; в начале класс `gCWorkspace`.

`WorldFile.Open` отвергает файл короче 22 байт и файл без `GENOMFLE`. Для не-lrent требуется version `0x53`.

### 3.2 Цепочка мира

Уже измеренная цепочка:

`.prj` → sibling `.prjdat` → `{world}.wrl` / `.wrldat` → `{world}.wrldatasc` → сектор `.secdat` → `.lrgeodat` + `.node` / `.lrentdat`.

На `D:\Data\Data\Projects_compiled\Projects.prj` ранее измерено: 446 секторов, 393 включены. `.secdat` хранит имена слоёв без payload сущностей. `.lrent` — stub. Игра читает `D:\Gothic 3\Data\Projects_compiled`. Редактор индексирует `D:\Data\Data`. При совпадении коротких имён побеждает более глубокий путь.

`gwe_gameformats.txt` называет `.secdat` «сектором» и кладёт ContextBox в `.lrgeodat`. Поздние измерения уточняют: `.secdat` — список слоёв, географическая дверь — ContextBox в `.lrgeodat`.

### 3.3 Entity в `.node` / `.lrentdat`

Уже используемая раскладка `eCEntity` version `0x53`:

- GUID 16 байт; у lrentdat может быть creator 20 байт.
- World matrix 64 байта, затем local matrix.
- `WorldTreeBoundary` на matrix+128, `LocalNodeBoundary` +152, `WorldNodeBoundary` +176, две cull-сферы с +200.
- Перед матрицей в `.node` есть visual bound 84 байта.
- Игра восстанавливает world из local * parent. Запись только world matrix недостаточна.
- Розничный static `.node`: entity 0 `Root` без классов, entity 1 пустой helper, parent links 0→1 и 1→остальные.
- `WorldFile.Open` сохраняет сырой span сущности и при `Bytes()` умеет переписать count/links/table.
- `WorldFile.ReadClass` пропускает payload свойств, оставляя размер.
- `WorldFile.BodyOf` / `ReadClassBodies` читает имена, типы и размеры полей; неизвестный хвост класса помечается как `Rest`.
- `NodeFile` читает mesh/spt/vegetation и class tails; неизвестные байты для rewrite не сохраняет как полный документ.
- `LrentdatExtractor` достаёт матрицу и resource refs для картинки сцены.

Навигация: зоны/пути/freepoint живут в `.node`, не в `.xnav`. `gCNavigation_PS` ссылается на GUID freepoint.

### 3.4 TPLE

Уже сверено с g3dit и с реальным `Editor_Henkel.tple`:

- Внешняя обёртка GENOMFLE, внутренний `GENOMETP` с `0x0E`.
- Индексная таблица TPLE отображается на внешнюю string table.
- G3Class: objectVersion, relative size, условные legacy/GUID поля, затем propertyClassVersion и propertyCount.
- TPLE property set имеет лишние 6 байт (`outerSize` + pre-type) относительно class block `.node/.lrentdat`.
- `TryConvertTemplatePropertySet` снимает эту обёртку и ремапит строки. Это мост сериализации, не Entity Factory.
- Цепочка `RefTemplate` показывается как ссылки. Семантика inherited/overridden не доказана.

### 3.5 Ресурсы

- Оси файла: X east, Y altitude, Z north. В сцену: `(x, y, z) → (x, z, y)`, без зеркала X.
- `.xcmsh`: `eCResourceMeshComplex_PS`. Розничный landscape cell: GENOMFLE, resource 30, element 5.
- `.xnvmsh`: PhysX triangle/convex cook. Gothic 3 грузит MESH dword 0. Loose cook 2022-02-17 в `D:\Data\Data\_compiledPhysic` имеет dword 1 и в розничную игру не ставится.
- `.xact`: FXA, строки int32 length. Diffuse/normal/UV уже чинились на реальных актёрах.
- `.xmot`: ключи EMFX; playback считается закрытым.
- `.spt`: генератор SpeedTree RT 1.6, не готовый меш.
- Collision shape type: Engine enum Box, TriMesh, ConvexHull, None, Plane, Capsule, Sphere, Point.

### 3.6 Счётчики loose-файлов `D:\Data\Data` на 2026-12-23

Это не DEC-01 manifest: нет SHA-256, паки игры не разбирались.

| Расширение | Количество |
|---|---|
| `.node` | 2422 |
| `.lrentdat` | 115 |
| `.lrent` | 100 |
| `.secdat` / `.sec` | 297 / 297 |
| `.lrgeo` / `.lrgeodat` | 2424 / 2432 |
| `.tple` | 6295 |
| `.xcmsh` / `.xlmsh` / `.xnvmsh` | 5411 / 108 / 7518 |
| `.xact` / `.xmot` | 387 / 5937 |
| `.xshmat` | 1150 |
| `.dds` | 1984 |
| `.ximg` / `._ximg` | 0 / 0 |
| `.spt` | 98 |
| `.wrl` / `.wrldat` / `.wrldatasc` | 2 / 2 / 4 |
| `.prj` | 1 |
| `.xnav` | 1 |
| `.xlmp` | 11233 |
| `.pak` | 1 (`Workspace.pak`) |

Игровые ресурсы в `D:\Gothic 3\Data` в основном лежат в паках (`Templates.pak`, `_compiledMesh.pak`, `_compiledImage.pak` и соседние). Их состав — задача DEC-01.

## 4. Пробелы

Повторный разбор известных контейнеров не требуется. Ниже только то, чего нет или что не доказано.

1. Нет единого bounded parse result Success/Partial/Failure. Это DEC-02/03, владелец контракта — ChatGPT.
2. Несколько независимых readers одного `.node/.lrentdat`: `WorldFile`, `NodeFile`, `LrentdatExtractor`.
3. ContextBox читается минимум в трёх местах: `SectorDoor`, `WorldProxyImportService`, `SectorSaveService`.
4. `.wks`, `.wrl`, `.wrldat` не имеют format decoder.
5. `.xnav`, `.xlmp`, compiledinfos, stringtable, `.info/.quest` не входят в текущий декомпилятор.
6. Семантика большинства Property Sets остаётся RAW, хотя имена классов и размеры уже читаются.
7. Правила наследования TPLE не доказаны.
8. Нет lossless round-trip пилота DEC-08 на реальных NODE/LRENTDAT/TPLE.
9. Нет регрессионного test project.
10. 8 `.lrentdat` ранее валили `WorldFile.Open` с `IndexOutOfRangeException`.
11. `*_SpG.node` и часть VFX/lights отвергаются как unsupported format / version 72.
12. `GENOMETP` не найден ASCII-поиском в проверенных DLL/PDB, хотя есть в `.tple`.
13. Локальные деревья g3dit и genome-re не найдены; сверка сейчас опирается на комментарии и changelog.
14. Lightmap/sky/clock curves живут в DLL, не в world files; редактор их не воспроизводит.
15. SpeedTree preview не равен розничной геометрии ветка-в-ветку.

## 5. Противоречия

1. **Оси в комментарии `GenomeCoords`.** Комментарий говорит: файл Z-up `(X east, Y north, Z up)`, renderer Y-up. Измеренная база GWE: файл `(X east, Y altitude, Z north)`, сцена `(X east, Y north, Z altitude)`, камера Z-up. Сама функция `FileToRender` возвращает `(x, z, y)`. Комментарий и измерение расходятся; код конверсии при этом совпадает с рабочей сценой.
2. **`.ximg`.** Прежние заметки допускают loose `.ximg`. Пересчёт `D:\Data\Data` дал 0 `.ximg` и 1984 `.dds`. Нужна проверка паков, не новый парсер.
3. **`gwe_gameformats.txt` vs измерения `.secdat`.** Текст называет `.secdat` сектором с зоной. Файлы `.secdat` — списки имён; зона задаётся `.lrgeodat`.
4. **Розничный vs редакторский `GENOMEDL`.** Строка есть в `D:\Data\Data\Game.dll` и в `.lrentdat`, в розничном `D:\Gothic 3\Game.dll` ASCII-поиском не найдена. Загрузчик игры при этом открывает `.lrentdat`.
5. **`WorldFile.Open` vs `BodyOf`.** Open пропускает payload классов; BodyOf читает поля. Для инспектора и для save используются разные глубины разбора одного span.
6. **Версия `.secdat`.** `SecDat.Write` пишет inner version `0x1B`. Entity/node version — `0x53`. Это разные поля, их нельзя смешивать в одном version gate.
7. **Collision cook.** Игра держит pak cook dword 0. Дерево `D:\Data\Data\_compiledPhysic` — другой cook dword 1. Путать эти источники нельзя.

## 6. Что не делалось

- Не переписывались парсеры, UI, Entity Admin, save, collision.
- Не создавались DEC-01 паспорта и SHA-256 corpus.
- Не открывались игровые файлы на запись.
- Не дизассемблировались DLL/PDB: зафиксировано только наличие локальных символов и строк.
- `gwe_changelog.txt` не менялся: общий файл статуса, параллельно с DEC-00 ChatGPT.

## 7. Предлагаемый вход в DEC-01

После DEC-00 inventory ChatGPT:

1. Утвердить gap list из разделов 4 и 5.
2. Собрать локальный corpus manifest: относительный путь, размер, SHA-256, вариант, ожидаемый parser. Без копирования файлов в git.
3. Первые паспорта: GENOMFLE, `.node`, `.lrentdat`, `.tple`, `.secdat`, `.lrgeodat`, `.prj`.
4. Точечный reverse engineering только по утверждённым gaps: `.wks/.wrl`, 8 падающих `.lrentdat`, `GENOMETP` в editor PDB, property-set tails, `.xnav/.xlmp`.
