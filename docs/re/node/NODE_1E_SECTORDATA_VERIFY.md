# NODE 0x1E — проверка Sector Data

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец проверки:** Grok  
**Тикет:** `DEC-14-SECTORDATA-UNWRAPPED-1E`  
**Интеграция ChatGPT:** `c8c10492c9`, затем `20498f3` и `d84f6d5`  
**Правило:** `MainWindow.SectorData.cs` не редактировался. Readers не менялись.

Связанные документы: [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md), [NODE_1E_READER_FAILURE.md](NODE_1E_READER_FAILURE.md), [README.md](README.md).

## 1. Что проверялось

Независимая проверка после интеграции read-only Sector Data для unwrapped NODE `0x1E`.

- Сборка: `dotnet build GenomeWorldEditor.Vortice.sln -c Debug`.
- Harness: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`.
- Чтение двух контрольных файлов через `UnwrappedNodeFile.Read`.
- Сверка исходного кода Sector Data: dispatch, дерево, `PropertySetDetails`, tooltip, focus.

Интерактивный клик в Sector Data в этом проходе не выполнялся. Acceptance пользователя остаётся открытым.

## 2. Сборка и harness

Прогон 2026-12-24 на HEAD `53c36bc`.

| Проверка | Результат |
|---|---|
| WPF Debug build | 0 ошибок, 90 существующих предупреждений |
| `GenomeWorldEditor.Vortice.Wpf.dll` | 851456 байт, 22:35:42 |
| `GenomeWorldEditor.Vortice.Formats.dll` | 358400 байт, 22:35:39 |
| Formats.Tests | exit 0: proxy, PropertyID, synthetic format-gap, local corpus format-gap, Game.dll, SharedBase.dll, Engine.dll |

## 3. Контрольные файлы

Локальные loose-файлы `D:\Data\Data\Projects_compiled`.

| Файл | Size | SHA-256 | `WorldFile.Open` | `UnwrappedNodeFile.Read` |
|---|---:|---|---|---|
| `G3_World_01\Myrtana\Faring_City\G3_Myrtana_01_Faring_Levelmesh_01\G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | `old/unsupported format (need GENOMFLE)` | 3 / 3 / 17 / 2, consumed 3052, leftover 0 |
| `G3_World_01\Myrtana\_Level\G3_Myrtana_01_Levelmesh_01\G3_Myrtana_Landscape_03_SpG.node` | 530233 | `54D67EE165F0F411D3329B45107E4592E4BED183D3CE5B82E22FCF67562BE3C2` | `old/unsupported format (need GENOMFLE)` | 182 / 432 / 2030 / 181, consumed 530233, leftover 0 |

Счётчики: entities / classes / properties / links. Они совпадают с [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md) §8.1.

### 3.1 Faring Dummy Water

- Root GUID `FAF11EFFD4861E4E81E38A1BCFCA3183`, inner `0x38`, extra 0, classCount 0, pos `0,0,0`.
- Helper без имени, GUID `8F8CA7E90B739D46B4AFBA6133BD4FBD`, extra -1, classCount 0.
- `G3_Dummy_Faring_Water_01`, GUID `B12AFDFE44F7034C8792DC66F0BDC7B4`, extra 96, pos `56017.508, 8161.756, 49561.676`.
- Классы water: `eCVisualMeshStatic_PS` 6 полей, `eCCollisionShape_PS` 4 поля, `eCIlluminated_PS` 7 полей.
- Links `0→1`, `1→2`. Один root. `gCNavZone_PS` нет.

### 3.2 Landscape_03

- Root GUID `20BC728A1A394A4AB0D80E4B47454926`, inner `0x2A`, extra отсутствует, classCount 0.
- Entity 1 `CellRoot_G3_Myrtana_Landscape_03`, классы `eCVisualMeshStatic_PS`, `eCIlluminated_PS`.
- Один root, 181 вложенных. `gCNavZone_PS` нет.
- Links начинаются с `0→1`, `1→2`, `1→92`.

## 4. Код Sector Data

Проверено по текущему исходнику, без правок.

| Место | Наблюдение |
|---|---|
| `MainWindow.SectorData.cs:2681-2683` | `.node` с ведущим U16 `0x1E` идёт в `ReadUnwrappedNodePayloadRows`, не в `WorldFile.Open` |
| `MainWindow.SectorData.cs:2875-2980` | строки строятся из `UnwrappedNodeFile.Read`: имя, GUID, world matrix, Property Sets, RAW preview, opaque tail, links |
| `MainWindow.SectorData.cs:2657` | корневые Entity rows получают `PropertySetDetails` |
| `MainWindow.SectorData.cs:3054-3057` | после `20498f3` дочерние rows тоже получают `child.PropertySetDetails` |
| `EyeRow.cs:53` | `Detail` берёт переданный detail, иначе key |
| `MainWindow.xaml:80` | tooltip Sector Data: `ToolTip="{Binding Detail}"` |
| `MainWindow.SectorData.cs:3120-3168` | double-click ищет scene item по GUID, иначе двигает камеру к file position, если `HasPos` |
| `MainWindow.SectorData.cs:32-33` и `3394-3422` | `d84f6d5` возвращает `false`, если NavZone polygon нет; на этих двух файлах NavZone нет |

`0x38` / `0x48` по-прежнему идут в `WorldFile.Open` и падают на `need GENOMFLE`. Это ожидаемо: reader для них ещё не создавался.

## 5. Найденные ошибки

Оставшейся ошибки кода на Dummy Water и Landscape_03 не подтверждено.

Ранее найденный дефект: раскрытие nested child row создавало `EyeRow` без `PropertySetDetails`. ChatGPT исправил это в `20498f3`. Текущие строки `3054-3057` передают `child.PropertySetDetails`.

Интерактивная проверка UI не выполнялась. Для acceptance нужно открыть оба файла в Sector Data и проверить:

1. Dummy Water: Root → unnamed helper → `G3_Dummy_Faring_Water_01`.
2. Tooltip water entity содержит GUID, три Property Set и RAW поля.
3. Double-click water entity двигает камеру к `56017.508, 8161.756, 49561.676`, если объекта нет в сцене.
4. Landscape_03: 182 сущности, раскрытие `CellRoot_G3_Myrtana_Landscape_03`, tooltip nested row содержит свой `PropertySetDetails`.
5. Обычные `0x53` `.node` открываются как раньше.

`PumpPayload` показывает не больше 300 корневых rows за проход. Landscape_03 имеет один root, поэтому этот лимит не режет дерево файла.

## 6. Что не проверялось

- Mesh rendering unwrapped `0x1E`.
- Semantic decode Property Set values.
- Save / `SectorSaveService` / `NodeFile` writer.
- Открытие `0x38` / `0x48` в Sector Data.


## 7. Disk-authority follow-up (ChatGPT, 2026-12-25)

The prior §4 source review established that `ReadPayloadRows` reads selected `.node` / `.lrentdat` bytes, but it did not account for the post-read `MergeAssigned` step in `BeginPayload`. That step appended unsaved session-inserted `LoadedScene` items to the parsed rows. It has now been removed in commit `3ecaa25`; Sector Data displays only records parsed from the selected source file. A session insertion becomes visible only after save and payload refresh.

Grok DEC-40 remains a read-only independent audit. It must verify the exact current HEAD, build and harness, source path selection, disk-only row behavior for the supported file families, and any other scene-derived path. UI acceptance remains open until the user tests it.
