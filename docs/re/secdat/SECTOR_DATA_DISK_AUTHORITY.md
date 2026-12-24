# Sector Data — аудит disk authority

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `4c0be052b08d314c752c279bb790a804350cc937`
**Тикет:** DEC-40
**Правило:** `MainWindow.SectorData.cs` и production readers не редактировались. Неизвестная семантика формата не достраивалась.

Связанные документы: [README.md](README.md), [SECDAT_RUNTIME.md](SECDAT_RUNTIME.md), [../node/NODE_1E_SECTORDATA_VERIFY.md](../node/NODE_1E_SECTORDATA_VERIFY.md), [../lrentdat/README.md](../lrentdat/README.md).

## 1. Что проверялось

Read-only аудит Sector Data на exact HEAD `4c0be05`, включая `3ecaa25` (`MergeAssigned` удалён) и `84fde71` (`ScenePayload` удалён).

- Построчная классификация зависимостей `MainWindow.SectorData.cs` от `MeshViewport.CurrentScene` / `LoadedScene`.
- Сверка реальных `.secdat` с referenced `.node` / `.lrentdat` и соседними файлами папки.
- Сборка solution Debug и полный `Formats.Tests`.
- Интерактивный клик Sector Data в этом проходе не выполнялся. UI acceptance остаётся открытым.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `4c0be05`:

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug` — exit 0, 0 ошибок, 90 существующих предупреждений.
- `dotnet build tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-incremental` — exit 0, 0 ошибок, 44 существующих предупреждения.
- `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug` — exit 0.

Host SDK `11.0.101`. TargetFramework `net8.0`. Host runtime `Microsoft.NETCore.App 8.0.34`.

Harness напечатал восемь passed suite lines и ноль skip lines:

- Proxy parser/resolver tests passed.
- PropertyID candidate index tests passed.
- Synthetic format-gap rejection tests passed.
- Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed.
- Local corpus format-gap tests passed.
- Runtime Game.dll control tests passed.
- Runtime SharedBase.dll control tests passed.
- Runtime Engine.dll control tests passed.

`Formats.Tests` не покрывает Sector Data UI. Успешный harness не закрывает disk-authority Sector Data.

## 3. Текущий поток данных

```
disk folder
  Directory.EnumerateDirectories / EnumerateFiles
       |
       v
  Sector Data tree listing          [disk-backed]
       |
       +-- .secdat expand --> SecDat.Read --> manifest names
       +-- .node/.lrentdat expand --> ReadPayloadRows --> entity rows
              |
              +-- NODE u16==0x1E --> UnwrappedNodeFile.Read
              +-- otherwise --> WorldFile.Open
              +-- parse fail --> "(read error: ...)"

LoadedScene / MeshViewport.CurrentScene
       |
       +-- CollectSectorStats --> file/folder counts and hidden flags
       +-- LooseSceneCount --> "no sector (N)"
       +-- Focus / Frame / ShowOnly / assign / nav / NPC move
```

Дерево папок и файлов строится с диска. Раскрытый payload строится из байт выбранного файла. Число в скобках у папки/файла, hidden-флаг строки и loose-строка по-прежнему считаются по `LoadedScene`.

## 4. Проверка `3ecaa25` и `84fde71`

На HEAD `4c0be05`:

- `BeginPayload` вызывает `ReadPayloadRows(key)` и кладёт результат в `_payloadCache[key]` без merge. `MainWindow.SectorData.cs:2475-2482`.
- `MergeAssigned` отсутствует.
- `ScenePayload` отсутствует.
- `SceneItemsForSource` `1875-1882` и `InsertedItemsForSource` `1884-1891` остаются в файле и не имеют call sites.
- `_sectorItemsBySource` / `_sectorInsertedBySource` по-прежнему заполняются stats cache `1846-1872`.

Раскрытые entity rows больше не дополняются unsaved scene insertions. Это подтверждено чтением исходника, не интерактивным UI.

## 5. Классификация scene-state

Статусы: **disk** = authoritative file facts; **overlay** = допустимое viewport/session состояние; **invalid** = scene используется как inventory или count.

| Строки | Метод / поле | Что делает | Класс |
|---|---|---|---|
| 1563-1623 | `RebuildSectorTree` | список папок/файлов с диска; loose row из `LooseSceneCount` | listing = disk; loose = invalid |
| 1933-1988 | `AppendSectorDir` | `EnumerateDirectories` / `EnumerateFiles`; label count из scene stats | listing = disk; count/hidden = invalid |
| 1990-2007 | `ShowInSectorTree` / `CanExpandSectorFile` / `IsSectorTreeFile` | фильтр расширений | disk |
| 1679-1712 | `StampSectorRow` | count и hidden из scene cache; entity label из payload | count/hidden = invalid; entity label = disk |
| 1432-1447, 1582-1587 | `LooseSceneCount` | считает scene items без файла или `unassigned.*` | invalid |
| 1725-1931 | sector stats cache | ключ = `CurrentScene` + tree root; count/hidden/source maps | invalid как inventory |
| 2298-2340 | `EnsureStemMap` / `ReadStems` | stems из `.secdat`; parse error глотается | disk; silent catch = gap |
| 2452-2488 | `BeginPayload` | только `ReadPayloadRows` | disk |
| 2525-2731 | `ReadPayloadRows` | `.secdat`/`.sec`/`.node`/`.lrentdat`/`.lrent`; `0x1E` отдельно; иначе `WorldFile.Open`; fail = read-error row | disk |
| 2734+ | `ReadUnwrappedNodePayloadRows` | `UnwrappedNodeFile.Read` | disk |
| 1875-1891 | `SceneItemsForSource` / `InsertedItemsForSource` | мёртвые helpers после `84fde71` | leftover overlay index |
| 1449-1481 | `FocusPickedEntity` | scene item -> file/GUID focus | overlay |
| 2126-2161 | `FrameSectorRow` | camera по scene bounds | overlay |
| 2163-2208 | `ShowOnlySector` / `ShowAllWorld` | меняет `item.Hidden` | overlay; затем invalid, потому что hidden входит в stamp |
| 2979-3034 | `FocusPayloadEntity` / `FindPayloadItem` | GUID lookup в scene, иначе file origin | overlay |
| 101-180 | assign to sector | session inserted items | overlay / edit |
| 414-432, 489-535 | rename/delete sector | правит scene `SourceFile` / detach | edit |
| 3436+ | nav / FreePoint / NPC carry / Link to ground | viewport и edit | overlay / edit |
| `EntityAdminSource.cs` 81-115 | secdat -> unique leaf -> `ProjectContext.Get` -> `WorldFile.Open` | related service; `0x1E`/`0x38` не читаются | disk membership; reader gap |
| `ProjectContext.cs` 30-33 | `WorldFile.Open` only | нет `0x1E`/`0x38` dispatch | reader gap |

`ReadPayloadRows` при ошибке возвращает `(read error: ...)`. Scene counts при этом не подставляются в payload rows. Scene counts всё ещё могут стоять у самой file row.

Открытие, закрытие или rebuild сцены меняет counts, hidden flags и loose row. Disk inventory от этого меняться не должен.

## 6. Поддерживаемые семейства файлов

| Расширение | В дереве | Expand | Reader |
|---|---|---|---|
| `.secdat` | да | да | `SecDat.Read`; rows = manifest names |
| `.sec` | нет | нет | `ReadPayloadRows` умеет, дерево не показывает |
| `.lrentdat` | да | да | `WorldFile.Open` |
| `.lrent` | нет | нет | `ReadPayloadRows` умеет, дерево не показывает |
| `.node` wrapped `0x53` | да | да | `WorldFile.Open` |
| `.node` `0x1E` | да | да | `UnwrappedNodeFile.Read` |
| `.node` `0x38`/`0x48` | да | да | нет dispatch; `WorldFile.Open` падает |
| `.lrgeodat` | да | нет | geometry path, не entity inventory |
| `.lrgeo` | скрыт `ShowInSectorTree` | нет | — |

`0x38`/`0x48` в Sector Data не подключались. Runtime load этих файлов остаётся недоказанным (DEC-28).

## 7. Сверка манифестов

Корпус: `D:\Data\Data\Projects_compiled\G3_World_01`. Readers: `SecDat.Read`, `WorldFile.Open`, `UnwrappedNodeFile.Read`, `UnwrappedNode3848File.Read`. Временный harness ссылался на Debug `Formats.dll`. Production source не менялся.

### 7.1 CPT_Quest_NPC_01

| Файл | Size | SHA-256 | Результат |
|---|---:|---|---|
| `CPT_Content\CPT_Quest_NPC_01\CPT_Quest_NPC_01.secdat` | 53 | `B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A` | wrapped `0x1B`, lrent=1 node=0, stem `CPT_Quest_NPC_01` |
| `CPT_Quest_NPC_01.lrentdat` | 15476 | `4F53A6DAB12C119EB886EC764F587C9138CB04A0462353B14164CCDFB0154557` | `WorldFile.Open` ents=2, deleted=0, empty/dup GUID=0 |
| folder | 4 files | `.lrent` `.lrentdat` `.sec` `.secdat` | unreferenced `.node`/`.lrentdat` нет |

Entities: `[0] RootEntity 48E81CE7A816EB4DB3D2BA34B81D9D85`; `[1] CPT_Goblin_01 7C3593F96AE78F4C9C0585EEEC1B1A22`. Missing referenced files: нет. Duplicate paths: нет.

### 7.2 Ardea NPC

| Файл | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Myrtana\Ardea_City\G3_Myrtana_01_Ardea_NPC_01\G3_Myrtana_01_Ardea_NPC_01.secdat` | 98 | `4DD2A32F132F8FFEC77596122332F128DCCA12479D1E45622ACC287019AE1E26` | wrapped `0x1B`, lrent=1 node=1 |
| `G3_Myrtana_01_Ardea_NPC_01.lrentdat` | 277498 | `DD0B5005AE87028F7A7264485537960C1DE3E18F4F352987FAC2DB3027E923BD` | ents=78, deleted=0 |
| `G3_Myrtana_01_Ardea_NPC_01_SHyb.node` | 3157 | `08297D24B447934EA9122A622317BF09846DAD382B0360462B6D0C04D5669303` | wrapped, ents=2 |
| `{6D10B5AD-4161-4A78-A308-1450A565D9A7}.lrentdat` | 10 | `0021C548C98F8402975A77F92251FDE5394F8859B36E729FC2BBBF61FE9949B4` | unreferenced; head `GENOMEDL`; `WorldFile.Open` `file too small` |

Первые записи: lrent `[0] RootEntity E87D9DE5E8E40A4793D9562A149CC0B7`, `[1] Ardea_Orkboss 089BB7D182CBC042913DA7931F3D74AF`; node `[0] Root 25226C73F1A30242BE35D6AC75D172A5`, `[1] G3_Object_Torch_01 6C9B21BF0443C24894EA462B5EBCF897`.

Referenced files найдены. Unreferenced malformed layer лежит в той же папке и попадёт в disk listing Sector Data, потому что дерево перечисляет файлы папки, а не только secdat membership.

### 7.3 Faring VFX

| Файл | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Myrtana\Faring_City\G3_Myrtana_01_Faring_VFX\G3_Myrtana_01_Faring_VFX.secdat` | 67 | `7725032BE4FD0BAE4EC93217D2847B9D5A7368BFCB4AFD1F96E0523F10698920` | raw `0x1B`, lrent=1 node=1 |
| `G3_Myrtana_01_Faring_VFX.lrentdat` | 551 | `D85D0DB0FDB3A809D11AB578A70086C6142C0E60A6DB450769C997ABD3D9FEA8` | head `GENOMEDL`; `WorldFile.Open` `old/unsupported format (need GENOMFLE)` |
| `G3_Myrtana_01_Faring_VFX_Spat.node` | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | u16@0=`0x38`; `UnwrappedNode3848File` entities=1 consumed=330 leftover=0; GUID `F50AC1B55466F0429B53A85E8A006858`; `WorldFile.Open` тот же GENOMFLE error |

Оба referenced layer существуют. Sector Data `ReadPayloadRows` для них дойдёт до `WorldFile.Open` и покажет `(read error: ...)`. Scene rows вместо ошибки не подставляются. `0x38` reader в UI не вызывается.

### 7.4 Start_Points

| Файл | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Start_Points\Start_Points.secdat` | 54 | `FDE587FF92DC9387F392CE6BDC0E26DFFC3642C6E6AA2A88175414AD02CF5D21` | wrapped `0x1B`, lrent=0 node=1 |
| `Start_Points_SHyb.node` | 21825 | `D91E11610049E74FC9BDA310B46B10F0627D30DE03BE58BDF6457B71BE84757D` | ents=32, deleted=0 |

`[0] Root 95FD87624B26924AB998BEE2D1AAB233`. Missing/unreferenced layer files: нет.

### 7.5 Папка без secdat и NODE 0x1E

`Myrtana\Faring_City\G3_Myrtana_01_Faring_Levelmesh_01` не содержит `.secdat`. В папке только Dummy Water `.lrgeo` / `.lrgeodat` / `.node`.

| Файл | Size | SHA-256 | Результат |
|---|---:|---|---|
| `G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | `0x1E`; `UnwrappedNodeFile` entities=3 consumed=3052; `WorldFile.Open` GENOMFLE fail |
| `Myrtana\_Level\G3_Myrtana_01_Levelmesh_01\G3_Myrtana_Landscape_03_SpG.node` | 530233 | `54D67EE165F0F411D3329B45107E4592E4BED183D3CE5B82E22FCF67562BE3C2` | `0x1E`; entities=182 consumed=530233 |

Dummy Water: `[0] Root FAF11EFFD4861E4E81E38A1BCFCA3183`; `[2] G3_Dummy_Faring_Water_01 B12AFDFE44F7034C8792DC66F0BDC7B4`. Sector Data может показать эти файлы только через directory listing: secdat membership для этой папки отсутствует.

## 8. Предлагаемое разделение

**(A) Disk inventory**

- Источник: project/world folders + `.secdat` manifests + referenced `.node` / `.lrentdat` / proven unwrapped NODE readers.
- Identity записи: source path + record ordinal + source GUID.
- Counts: число disk records / manifest entries. Scene load/unload/rebuild counts не меняет.
- Parse failure, missing file, duplicate leaf, unreferenced layer и malformed file остаются явными статусами.
- Unreferenced disk file можно показывать как disk file, отдельно от secdat membership.

**(B) Optional viewport overlay**

- rendered / inserted / hidden / selected / camera focus / Show only this.
- Overlay не добавляет и не удаляет inventory rows.
- Unsaved insertion видна в overlay; в file payload она появляется после save и refresh.

Не подключать `0x38`/`0x48` в этот inventory, пока DEC-17/DEC-28 не закрыты отдельно.

## 9. План реализации и тестов для ChatGPT

Production source в этом аудите не менялся. Предлагаемые шаги:

1. Вынести disk inventory из `MainWindow.SectorData.cs` в сервис: path, size, last-write, secdat stems, record ordinal, GUID, parse status.
2. Считать file/folder counts из disk records. Scene stats оставить только для overlay badges.
3. Loose/unassigned и unsaved insertions держать в session overlay, не в disk counts.
4. Hidden/solo не должен переписывать disk hidden-all flag inventory row.
5. Удалить неиспользуемые `SceneItemsForSource` / `InsertedItemsForSource`, если overlay их не возьмёт.
6. `ReadStems` не должен молча превращать broken `.secdat` в пустой stem set без статуса.
7. `EntityAdminSource` / `ProjectContext` отдельно решить для `0x1E`; `0x38` не форсировать в `WorldFile`.

Предлагаемые тесты, без нового test project:

- CPT secdat resolves to one `.lrentdat` with 2 records, независимо от пустой сцены.
- Ardea secdat resolves to 78 + 2 records; unreferenced 10-byte `.lrentdat` reported, not silently dropped and not counted as secdat member.
- Faring VFX referenced files exist; Sector Data payload is read-error, not scene fallback; `0x38` file is not parsed as `0x53`.
- Dummy Water `0x1E` yields 3 records from disk with no scene.
- Scene rebuild / Clear World does not change disk counts.
- Parse failure stays `(read error: ...)` and does not substitute scene item counts into payload rows.
- Unsaved insertion does not appear in expanded file rows.

## 10. Что не закрыто

- Интерактивный Sector Data UI не запускался.
- DEC-17 не принят.
- DEC-28 runtime load `0x38`/`0x48` не измерялся в этом аудите.
- Counts/hidden/loose всё ещё scene-derived.
- Original Genome в этом чате не запускался и не диагностировался.
