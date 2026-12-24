# SHADERCACHE — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `_compiledMaterial\_ShaderCacheMaterialList.ini`. Loose editor список и pak-копия отличаются по размеру, составу и hash. Статус A не ставится: ShaderCache cases не покрыты тестами.  
**Reader эталона:** отдельного decoder нет. `WorldFile.Open` этот файл отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. `.xshmat` заново не разбирался.

Связанные документы: compiled material [../xshmat/README.md](../xshmat/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), папка Ini [../ini/README.md](../ini/README.md), shader source [../fx/README.md](../fx/README.md).

## 1. Scope и варианты

`_ShaderCacheMaterialList.ini` — текстовый список имён `.xshmat` рядом с compiled materials. Обёртки `GENOMFLE` нет. Это не материал и не shader bytecode.

Локальный поиск 2026-12-24 по имени `ShaderCache` / `_ShaderCacheMaterialList.ini`:

| Корень | Что найдено |
|---|---|
| `D:\Data\Data\_compiledMaterial\_ShaderCacheMaterialList.ini` | 1, 83776 |
| `D:\Gothic 3` loose | 0 |
| `D:\Gothic 3\Data\_compiledMaterial.pak` | 1, 53180 |
| `D:\GWE` | 0 |
| `Documents\gothic3` | 0 |

`D:\Gothic 3\Data\_compiledMaterial` нет. `_compiledMaterial.p00` / `.cpt` нет. Loose папка editor плоская: 1150 `.xshmat` плюс этот ini.

Два измеренных варианта:

| Вариант | Size | Имена | Раскладка |
|---|---:|---:|---|
| loose editor | 83776 | 1150 | 1150 строк `name=name` |
| `_compiledMaterial.pak` | 53180 | 701 | 698 строк `name=name` и 3 голых имени |

Pak-набор — подмножество loose: 701 общее имя, 449 только в loose, 0 только в pak. Hash не совпал.

Пропущенные leftover и уже закрытые паспорта в этот проход не входят. Соседние 1150 `.xshmat` уже в [../xshmat/README.md](../xshmat/README.md).

## 2. Источники знаний

- retail `Engine.dll`: `_ShaderCacheMaterialList.ini`, `MaterialList`, `Shader.Cache`, `eCShaderMaterialAdmin`, `{EB69F142-1B15-4c00-A5C0-7491D83CFBAB}`, `Render.DisableShaderCache`, `gCPhysShaderCacheFile`, `eCShaderMaterialAdmin::CompileShaderPoolEllement`
- editor `Engine.dll`: `Render.DisableShaderCache`; строк `_ShaderCacheMaterialList.ini` / `MaterialList` / `gCPhysShaderCacheFile` этот проход не нашёл
- retail/editor `Game.dll`: `_compiledMaterial`, `GetCompiledMaterialLibPath`
- `Genome.exe` / `Genome.pdb`: `GetCompiledMaterialLibPath`, `m_bDisableShaderCache`, `m_strCompiledMaterialPath`
- editor/game `ge3.ini` и editor `genome.ini`: `Render.DisableShaderCache=false`; комментарий `false=default, true=disable shader cache read-/writing`
- `genome.ini.old`: `Render.DisableShaderCache=true`
- editor/game `mountlist.ini`: `Data/_compiledMaterial=Data/_compiledMaterial`
- `Lastlog_GE3.log` 2026-12-22 23:15:33: `Succesfully mounted 'Data/_compiledMaterial' -> 'Data/_compiledMaterial'`; строки `ShaderCache` и pack-file mount для `_compiledMaterial.pak` в этом логе нет
- retail/editor `SharedBase.dll`, `Importer.dll`, `GUI.dll`, retail `Gothic3.exe`, editor `FileSystem.dll`: этих needles нет
- `WorldFile.Open` читает `.lrentdat` / `.node`
- локальное измерение 2026-12-24

Наличие ASCII в DLL — наличие строк, не разбор кода. Соседство `eCShaderMaterialAdmin` и `_ShaderCacheMaterialList.ini` не доказывает, какой метод читает файл. Класс `gCPhysShaderCacheFile` лежит в retail `Engine.dll` отдельно от окна строк списка.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `_compiledMaterial/_ShaderCacheMaterialList.ini` | 83776 | `73B51F11353EF6FDAED6C0A76451EA4B8DB84E215497B0BC2DB98206E1CAF2D2` | loose контроль, 2023-07-14 15:30:22 |
| `GAME/Data/_compiledMaterial.pak` | 2671445 | `FED8E05A07EF06B9D3DD9E061B168FA363AC4B90F7643E29C8042FD76F2EC615` | 1151 entries, 2026-12-15 16:21:53 |
| `GAME/Data/_compiledMaterial.pak::_ShaderCacheMaterialList.ini` | 53180 | `8A8DCF6A77E02127A051736D06EA86B6DD4D1DBB686DE997B790586F864ECDEB` | DIFF loose, zlib packed 8855 |

Loose head: `5B-4D-61-74-65-72-69-61-6C-4C-69-73-74-5D-0D-0A` = `[MaterialList]\r\n`.  
Pak head после той же секции: `G3_Nature_Tree_Root_01_02_A.xshmat=...`.

Оба файла UTF-8 без BOM, только CRLF, заканчиваются CRLF, NUL нет, non-ASCII нет. Loose 1151 строк. Pak 702 строки.

## 4. Структура

Файл — секционный текст:

```
[MaterialList]
!FH_GRADIENTHELPERBLUE_MATERIAL.xshmat=!FH_GRADIENTHELPERBLUE_MATERIAL.xshmat
G3_Nature_Tree_Root_01_02_A.xshmat=G3_Nature_Tree_Root_01_02_A.xshmat
```

На loose контроле одна секция `[MaterialList]`, 1150 ключей, все уникальны. Каждая строка после секции имеет вид `name.xshmat=name.xshmat`. Пустых строк, комментариев и голых строк нет. Длина ключа 10..92.

На pak-копии та же секция, 698 пар `name=name` и 3 голые строки без `=`:

```
G3_Animation_Body_King_02_A.xshmat
G3_Animation_Body_King_02_B.xshmat
G3_Animation_Body_King_02_E.xshmat
```

Эти три имени есть как `.xshmat` в loose папке и в pak. В loose ini они записаны как `name=name`.

String table нет. GUID внутри ini нет. GUID `{EB69F142-1B15-4c00-A5C0-7491D83CFBAB}` найден только рядом с `eCShaderMaterialAdmin` в retail `Engine.dll`.

## 5. Связь с `.xshmat`

Loose ini перечисляет все 1150 loose `.xshmat` и только их. Порядок ключей совпал с `os.listdir` / `Directory.GetFiles` этой папки и с порядком 1150 `.xshmat` внутри `_compiledMaterial.pak`. Ordinal и case-insensitive sort этот порядок не дают.

Все 701 pak-имя есть среди pak `.xshmat` и среди loose `.xshmat`. 449 pak `.xshmat` в pak ini отсутствуют. Порядок pak ini не совпал с порядком pak entries.

35 loose `.xshmat` 2024 года все есть в loose ini. В pak ini из них 33; нет `G3_World_Lowpoly_Myrtana_01_Diffuse__06.xshmat` и `G3_World_Lowpoly__Static_Objects_Nordmar_01_Diffuse_03.xshmat`. Loose ini датирован 2023-07-14, раньше текущих mtime этих 35 файлов.

Имена с пробелом: loose 22, pak 2 (`01 - Default.xshmat`, `G3_Animation_Orc_ Boss_01.xshmat`). Имена с `#`: loose 11, pak 0.

Live landscape material `G3_Architecture_GroundPlates_02_Diffuse_01_Z.xshmat` есть в loose ini и отсутствует в pak ini.

## 6. Поля

| Поле | Loose | Pak | Статус |
|---|---|---|---|
| секция `[MaterialList]` | 1 | 1 | B: повтор на двух копиях, строка есть в retail `Engine.dll` |
| `name=name` | 1150 | 698 | B: ключ равен значению на всех парах |
| голое имя `.xshmat` | 0 | 3 | C: три строки измерены, смысл не установлен |
| имя есть как `.xshmat` | 1150/1150 | 701/701 | B на текущем корпусе |
| покрытие всех `.xshmat` | 1150/1150 | 701/1150 | B как наблюдение корпуса |
| runtime-смысл списка | | | C: имя файла и соседние DLL-строки, чтение не трассировалось |

## 7. Pak

`_compiledMaterial.pak` открыт `G3PakArchive.Read`: 1151 entries, encryption 0, compression `0` ×1133 и `2` ×18.

| Entry | Size | Packed | Comp |
|---|---:|---:|---:|
| 1150 `.xshmat` | | | |
| `_ShaderCacheMaterialList.ini` | 53180 | 8855 | 2 |

`ReadEntry` дал 53180 байт и SHA `8A8DCF6A77E02127A051736D06EA86B6DD4D1DBB686DE997B790586F864ECDEB`. Имена 1150 pak `.xshmat` совпали с loose 1150/1150. Остальные просмотренные тома hits 0: `gui.pak`, `Infos.pak`, `Infos.cpt`, `Library.pak`, `Lightmaps.pak`, `Materials.pak`, `Music.pak`, `Music.p00`, `Quests.pak`, `Sound.pak`, `Speech_English.pak`, `Speech_English.p00`, `Speedtrees.pak`, `Strings.pak`, `Templates.pak`, `Templates.cpt`, `Workspace.pak`, `_compiledAnimation.pak`, `_compiledImage.pak`, `_compiledMesh.pak`, `_compiledMesh.p00`, `_compiledPhysic.pak`, `Projects_compiled.pak33`, `Projects_compiled.p00_33`, `Projects_compiled.cp33`.

Ранее xshmat passport уже записал DIFF hash loose/pak ini. Этот проход повторил extract и разобрал текст.

## 8. Decoder status

Отдельного reader `_ShaderCacheMaterialList.ini` в `GenomeWorldEditor.Vortice.Formats` и WPF нет. Поиск `ShaderCache` / `MaterialList` / `_compiledMaterial` в `.cs` совпадений не дал.

`WorldFile.Open`:

| Файл | Результат |
|---|---|
| loose `_ShaderCacheMaterialList.ini` | `old/unsupported format (need GENOMFLE)` |
| pak `_ShaderCacheMaterialList.ini` | `old/unsupported format (need GENOMFLE)` |

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 341504 байт, SHA-256 `EF3369683E703C2B784D10AB1010BC40BF36468BB03AD0C2733D5DDE74ABEF9C`. Парсер не менялся.

## 9. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| UTF-8 без BOM + CRLF | loose и pak |
| `GENOMFLE` | нет |
| секция `[MaterialList]` | обе копии |
| loose ключ = значение = имя `.xshmat` | 1150/1150 |
| pak пары ключ = значение | 698/698 |
| pak имена существуют как `.xshmat` | 701/701 |
| loose покрывает все loose `.xshmat` | 1150/1150 |
| pak покрывает все pak `.xshmat` | 701/1150 |
| pak имена ⊆ loose имена | 701/701 |
| pak vs loose hash | DIFF |
| `WorldFile.Open` Success | 0 |

## 10. Opaque / unknown

- Почему pak хранит 701 имя из 1150.
- Зачем pak держит три голых имени `G3_Animation_Body_King_02_*`.
- Почему порядок pak ini не совпадает с порядком pak entries.
- Читает ли runtime этот ini, и какую из двух копий.
- Пишет ли игра или editor список заново.
- Связь `Render.DisableShaderCache` / `m_bDisableShaderCache` с этим файлом.
- Связь `gCPhysShaderCacheFile` с этим файлом.
- Почему editor `Engine.dll` не содержит строку `_ShaderCacheMaterialList.ini`.
- Почему loose ini 2023-07-14 уже содержит имена файлов с текущим mtime 2024.

## 11. Tests and round-trip

В решении есть `tests/GenomeWorldEditor.Vortice.Formats.Tests`, но ShaderCache cases туда не добавлялись и harness в этом проходе не запускался. Локальный прогон: поиск копий, encoding/BOM/CRLF, разбор секций, сверка имён с `.xshmat`, extract `_compiledMaterial.pak`, scan остальных томов, `WorldFile.Open`, DLL strings, Lastlog. Writer нет. Round-trip не измерялся.

## 12. Open questions

- Должен ли Formats получить reader `_ShaderCacheMaterialList.ini`.
- Нужен ли редактору этот список как индекс compiled materials.
- Какой следующий leftover: runtime world txt `G3_World_01_CriticalCollisionCircles.txt`, `G3_World_01_CriticalNavObjects.txt`, `G3_World_01_NavZoneClusters.txt`.

## 13. История

- 2026-12-24: измерены loose/pak `_ShaderCacheMaterialList.ini`, сверка имён с `.xshmat` и отсутствие Formats reader; паспорт первого прохода. `.xshmat` заново не разбирался. Парсер не менялся.
