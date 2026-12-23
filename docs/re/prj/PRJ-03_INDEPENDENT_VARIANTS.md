# PRJ-03 — independent `.prj` / `.prjdat` variants

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** поиск независимых вариантов и retail PAK. Новый compiled retail/editor комплект не найден. Найден учебный комплект GenomeLab, который не является розничным `.prj`. Статус A не ставится: нет test project.  
**Правило:** парсер не менялся. Содержимое игровых и учебных файлов в git не копировалось. Учебный комплект не используется как доказательство розничного формата.

Связанные документы: паспорт [README.md](README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), pak census [../pak/README.md](../pak/README.md).

## 1. Поиск loose копий

Поиск 2026-12-23 по `D:\Data`, `D:\Gothic 3`, `D:\GWE`, Documents, Desktop и Downloads.

| Путь | Size `.prj` / `.prjdat` | SHA-256 `.prj` / `.prjdat` | Класс |
|---|---|---|---|
| `D:\Data\Data\Projects_compiled` | 269 / 58 | `D809D556959D76B564F8CE9579B2C292B5654B01CE2B9FE139845444C6F13A6D` / `7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66` | retail/editor compiled |
| `D:\Gothic 3\Data\Projects_compiled` | 269 / 58 | те же | byte-identical |
| `D:\Data\testLevel\Projects_compiled` | 269 / 58 | те же | byte-identical |
| `D:\Data\Partial_decompildes` | 269 / 58 | те же | byte-identical |
| `...\GenomeLab\Data\Study.prj` | 13 / 35 | `1ADB2B110B5A76BF11422DEABE2E05472FDF902E405A5D78A6F59B46B14CD789` / `7CD2C6494391F7EFB81B24FDBE8CF663DDBD4D6D29E5B7D6F717F28E8690FD1F` | учебный fixture |
| `...\GenomeLab\bin\x64\Debug\Data\Study.prj` | 13 / 35 | те же | byte-identical учебная копия |

`D:\Data\NewWorld`, `D:\Data\Projects_compiled_305` и `D:\Gothic 3\Data\Projects_compiled_305` в этом поиске отсутствовали. Других loose `.prj` / `.prjdat` нет.

Четыре compiled loose-копии остаются одним байтовым комплектом. `ProjectChain.Open` на всех четырёх вернул `ActiveWorld=G3_World_01`, миры `G3_World_01,G3_StartUp`.

## 2. Retail PAK

`G3PakArchive.Read` открыл тома `D:\Gothic 3\Data\` и loose `D:\Data\Data\Workspace.pak`.

`.prj` / `.prjdat` найдены только в `Projects_compiled.pak33`:

| Entry | Size | SHA-256 | Сверка |
|---|---:|---|---|
| `Projects.prj` | 261 | `9AAA11B69B31019DF28339F85AA7147EF2DC94471F5CA986A79D01503984EAA0` | уже известный packed вариант без `__ptr64` |
| `Projects.prjdat` | 58 | `7FA2CCCFFE9190F349489CCD2180F203F05E5832F1D371676249D594847F4F66` | совпадает с loose контролем |

Остальные открытые тома дали `prj=0` и `prjdat=0`: `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMaterial.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `gui.pak`, `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Projects_compiled.p00_33`, `Projects_compiled.cp33`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Speedtrees.pak`, `Strings.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, loose `D:\Data\Data\Workspace.pak`.

Нового packed compiled `.prj` нет. `Projects_compiled.pak33` остаётся переименованным оригиналом `Projects_compiled.pak`.

## 3. Учебный комплект GenomeLab

Локальное дерево: `C:\Users\Adanos Gotoman\Downloads\Genome-Lab-Sources\GenomeLab`. Это не g3dit и не genome-re. `README.md` называет `Data` учебными файлами и запрещает копировать их в игру. `fixtures.py` записывает `Study.prj` как `World=Valley\0` и `Study.prjdat` как GENOMFLE с телом `U32 36`.

`Study.prj`: 13 байт, текст `World=Valley` плюс завершающий `00`. `GENOMFLE` нет. Класса `gCProject` нет.

`Study.prjdat`: 35 байт.

| Offset | Size | Поле | Значение |
|---|---:|---|---|
| 0 | 8 | magic | `GENOMFLE` |
| 8 | 2 | wrapper | `1` |
| 10 | 4 | tableOff | `18` |
| 14 | 4 | body | U32 `36` |
| 18 | 4 | table magic | `DEADBEEF` |
| 22 | 1 | flag | `1` |
| 23 | 4 | count | `1` |
| 27 | 2 | string length | `6` |
| 29 | 6 | string | `Valley` |

Розничный `Projects.prjdat` после wrapper хранит U16 `1`, U32 count `2` и U16-индексы таблицы. Учебный `.prjdat` этой схемы не повторяет.

`project.hpp` читает `.prj` как текст и ищет в `.prjdat` печатную строку, которая встречается в тексте `.prj`. Это поведение учебной программы, не измерение retail reader.

## 4. Текущий `ProjectChain.Open`

| Пара | Результат |
|---|---|
| `Study.prj` + `Study.prjdat` | `InvalidDataException`: `unsupported PRJDAT version` |
| `Study.prj` + retail `Projects.prjdat` | `InvalidDataException`: `missing project GENOMFLE header` |
| retail `Projects.prj` + `Study.prjdat` | `InvalidDataException`: `unsupported PRJDAT version` |

`Open` читает `.prjdat` раньше `.prj`. На учебной паре отказ происходит на U16 `36` в `Study.prjdat`, не на отсутствии `GENOMFLE` в `Study.prj`. Parser не менялся.

## 5. Вывод PRJ-03

- Дополнительного независимого compiled retail/editor `.prj` нет.
- Единственный packed compiled вариант остаётся 261-байтный `Projects.prj` внутри переименованного оригинала pak.
- Учебный `Study.prj` / `Study.prjdat` — отдельный fixture с другой раскладкой. Он не доказывает общий формат и не является вторым розничным комплектом.
- Общий формат `.prj` по-прежнему не доказан: compiled корпус состоит из двух близких вариантов одного проекта `G3_World_01`.

## 6. История

- 2026-12-23: повторный поиск loose копий, скан открытых PAK и измерение учебного комплекта GenomeLab.
