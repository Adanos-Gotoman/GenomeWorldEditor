# Diego head FXA FileInfo walk

**Дата:** 2026-12-26  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**HEAD измерения до коммита фикса:** `a4d8dc81b309d388e12f4374c955dc206287000c`  
**Запрос:** пользователь 2026-12-26 00:07 `исправь это` — editor-created Diego есть в списках, во viewport его не видно, gizmo недоступен.

Связанные документы: паспорт [README.md](README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), UI write [../entity_factory/DEC56_CREATE_DIEGO_UI.md](../entity_factory/DEC56_CREATE_DIEGO_UI.md).

Игровые `.xact` не менялись. `D:\Data\testLevel` не открывался и не сохранялся. ChatGPT UI не редактировался.

## 1. Симптом

Factory и UI пишут те же visual refs, что retail Diego:

| Entity | ResourceFilePath |
|---|---|
| Diego | `G3_Hero_Skeleton.FXA` |
| Head_Diego | `G3_Head_Hero_Diego_01.FXA` |
| Body_Out_Novice_02 | `G3_Hero_Body_RebBanditMed.FXA` |

Loose `.fxa` нет. `LoadMeshByName` для `.FXA` берёт stem + `.xact`. До фикса `G3_Head_Hero_Diego_01.xact` давал `XactParser` Success с 0 submesh, `LoadMeshByName` возвращал null, import писал `missing ref` и не ставил Head_Diego. Skeleton без mesh, поэтому в сцене оставалось только Body. Diego GUID не становился scene item, gizmo не к чему было применить.

На disposable `D:\Data\testLevel_DEC56` до фикса: pictures=12, items=9, skipped=3, `HAS diego=False head=False body=True`.

## 2. Причина

FXA section 16 — FileInfo: 8 prefix bytes и три int32-prefixed строки (exporter, source `.max`, date). Walker шёл по declared `raw` из 12-byte header.

На 387/387 loose `.xact` FileInfo layout читается. Declared end совпадает с концом трёх строк на 385 файлах. Короткий declared size только у двух Diego heads:

| File | Size | SHA-256 | Section 16 off | raw | declared end | parsed end | delta |
|---|---:|---|---:|---:|---:|---:|---:|
| `G3_Head_Hero_Diego_01.xact` | 337784 | `1509F2D77D126D5D956004EF2207326A8FB768D9A2C805C46BE32F0263F19C80` | 84 | 128 | 224 | 248 | +24 |
| `G3_Head_Hero_Diego_Animated_01.xact` | 378753 | `F376ADF89BFC0E9FD4D6276F41A7A58C6F7664341685BDE7BCE13FF388FE4D61` | 84 | 144 | 240 | 282 | +42 |

`G3_Head_Hero_Diego_01.xact` path `W:\GothicIII_Figuren\Humans\_Heads\Named_Heros\Hero_Head_Special_Diego_11.max`, length 77. Declared payload кончается внутри `Hero_Head_Special_Die`; remainder `go_11.max` (9) + date length (4) + `Mar  1 2005` (11) = 24.

Контроли с delta 0: `G3_Head_Hero_Hero_01.xact` raw=134 end=230; `G3_Hero_Head_Diego.xact` raw=149 end=245; `G3_Hero_Body_Player.xact` raw=141 end=237.

Короткий declared size сдвигал следующий chunk. Mesh section не находился. `XactActor.Read` падал `seek out of range`.

## 3. Исправление

`FxaSectionWalk.TryMeasurePayloadEnd` для section 16 берёт конец после трёх FileInfo строк, если layout читается. `XactParser` и `XactActor` используют этот конец вместо короткого declared size. Остальные section id не меняются.

## 4. Проверка после фикса

Команды на dirty tree поверх HEAD `a4d8dc8`:

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` exit 0, 0 errors, 90 warnings
- `dotnet build tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-incremental` exit 0, 0 errors, 44 warnings
- `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-build` exit 0, 10 suite lines, включая `Diego head xact tests passed.`

Host SDK `11.0.101`, runtime `Microsoft.NETCore.App 8.0.34`, desktop `Microsoft.WindowsDesktop.App 8.0.34`.

| File | XactParser | XactActor |
|---|---|---|
| `G3_Head_Hero_Diego_01.xact` | subs=2 verts=3920 idx=19482 | nodes=116 meshes=1 |
| `G3_Head_Hero_Diego_Animated_01.xact` | subs=2 verts=3920 idx=19482 | nodes=138 meshes=1 |
| `G3_Head_Hero_Hero_01.xact` | subs=2 verts=2607 | nodes=116 meshes=1 |
| `G3_Hero_Body_RebBanditMed.xact` | subs=1 verts=6892 | nodes=123 meshes=1 |
| `G3_Hero_Skeleton.xact` | subs=0 | nodes=112 meshes=0 |

Census 387 loose `.xact`: `XactParser` Success 387, `XactActor.Read` Success 387, with mesh 382, no mesh 5 (`G3_Fat/Hero/Orc/Slave_Skeleton.xact`, `G3_Fish_Body_01.xact`). Submesh 820, vertices 937802, actor nodes 39283, actor meshes 383.

`LoadMeshByName("G3_Head_Hero_Diego_01.FXA")` резолвит `D:\Data\Data\_compiledAnimation\G3_Head_Hero_Diego_01.xact`, subs=2. Head textures bound: `G3_Head_Hero_Special_Diego_01_A`, `G3_Head_Hero_Special_Diego_01_B`.

Disposable scene probe `D:\Data\testLevel_DEC56`: pictures=12, items=10, skipped=2. Missing refs остались только два skeleton: PC_Hero и Diego. `HAS diego=False head=True body=True stand=False`. Head_Diego и Body стоят в render xyz `-2704.674,-1245.732,1485.714`. Diego GUID по-прежнему не scene item, как PC_Hero: skeleton без mesh. Head/Body GUID есть в сцене; Sector Data double-click Diego может взять same-file origin в пределах 50 cm и выбрать logical NPC. Interactive click не выполнялся.

Protected hashes unchanged:

- `D:\Data\testLevel` и `testLevel_DEC23` `testLevel01.lrentdat` 8636 SHA `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- `testLevel_DEC52` 21215 SHA `000119EF345177F70BC362F65E1173C3402C0A789111680480147F01EA5A6B20`
- `testLevel_DEC56` 21215 SHA `AB0A90D811BFFDACA3F6EEC197490B0F8FBC60F4D54D040536F028C8321943E6`
- live game mesh `New_Landscape_Cell_00.xcmsh` 8734 SHA `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E`

## 5. Что не закрыто

- Interactive WPF reopen, pick и gizmo пользователь ещё не подтвердил.
- Create Diego по-прежнему пишет `.lrentdat` и просит reopen; live scene сам не обновляется.
- Diego actor GUID не становится отдельным scene item, пока skeleton без mesh.
- DEC-17 не принят. DEC-28 не закрыт. Gothic 3 после этого фикса не запускался.
