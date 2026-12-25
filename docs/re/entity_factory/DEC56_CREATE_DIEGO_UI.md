# DEC-56 — Create Diego UI re-verification

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `461c7615c396d42d0304d69f28aa1ee797ac914a`
**Правило:** ChatGPT UI source не редактировался. `D:\Data\testLevel` не открывался и не сохранялся. Retail/game files этим прогоном не перезаписывались.

Связанные документы: [DEC55_CREATE_DIEGO_UI.md](DEC55_CREATE_DIEGO_UI.md), [DEC52_DIEGO_FACTORY.md](DEC52_DIEGO_FACTORY.md).

UI fix commit: `088221d24f815b61fc890abf683c23de1ab5df21`. Assignment docs: `461c761`.

## 1. Сборка и harness

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 ошибок, 90 предупреждений.
- `dotnet build tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-incremental` — exit 0, 0 ошибок, 44 предупреждения.
- `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug --no-build` — exit 0, девять passed suite lines, ноль skip.

Suite lines:

1. Proxy parser/resolver tests passed.
2. PropertyID candidate index tests passed.
3. Synthetic format-gap rejection tests passed.
4. Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed.
5. DEC-52 Diego factory tests passed.
6. Local corpus format-gap tests passed.
7. Runtime Game.dll control tests passed.
8. Runtime SharedBase.dll control tests passed.
9. Runtime Engine.dll control tests passed.

Host SDK `11.0.101`. Runtime `Microsoft.NETCore.App 8.0.34`. Desktop runtime `Microsoft.WindowsDesktop.App 8.0.34`.

WPF Debug собрался. `MainWindow.Diego.cs` содержит `using GenomeWorldEditor.Dx11.Rendering;`. CS0103 больше нет.

## 2. DataRoot

Текущий settings file `GenomeWorldEditor.Vortice.Wpf/bin/Debug/net8.0-windows/gwe_settings.txt`:

- `savedata=D:\Gothic 3\Data`
- первый indexed root `D:\Data\Data`

`ResolveDiegoDataRoot` проверяет `_saveDataFolder`, затем `_resolver.Roots`. Кандидат принимается, если существуют четыре measured TPLE и Paladin seed.

| Candidate | HasFactorySources |
|---|---|
| `D:\Gothic 3\Data` | false |
| `D:\Data\Data` | true |

Selected DataRoot: `D:\Data\Data`.

На выбранном root все шесть factory sources существуют:

| Path | Size |
|---|---:|
| `Templates\NPC\Welt_Charaktere\Vier_Freunde_Diego.tple` | 16441 |
| `Templates\Navigation\Navigation\Nav_Freepoints_Stand.tple` | 1398 |
| `Templates\NPC\__Master_Humans\HumanBodyParts__Heros_Head_Diego.tple` | 5108 |
| `Templates\NPC\__Master_Humans\HumanBodyParts_Body_Body_Out_Novice_02.tple` | 5076 |
| Paladin seed `...\G3_Myrtana_01_Vangard_NPC_01.lrentdat` | 741029 |
| SysDyn seed retail `...\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat` | 80217253 |

`HasFactorySources` по-прежнему не проверяет SysDyn seed. На текущих settings выбранный `D:\Data\Data` этот seed содержит, поэтому factory write не блокируется. Это residual gap, не текущий blocker.

## 3. Registered targets на disposable `testLevel_DEC52`

Read-only `ProjectChain.Open` на `D:\Data\testLevel_DEC52\Projects_compiled\Projects.prj`:

- ActiveWorld `G3_World_01`
- WorldDirectory `D:\Data\testLevel_DEC52\Projects_compiled\G3_World_01`
- enabled sectors: `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}`, `testLevel01`
- `.secdat` Dynamic entries остаются stems без `.lrentdat`

Исправленный resolver добавляет `.lrentdat` и находит ровно один файл на stem:

| Sector | Layer | Path | Size |
|---|---|---|---:|
| `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}` | `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}` | `D:\Data\testLevel_DEC52\Projects_compiled\G3_World_01\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat` | 420918 |
| `testLevel01` | `testLevel01` | `D:\Data\testLevel_DEC52\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrentdat` | 21215 |

Picker target count = 2. Сортировка Sector/Layer ставит SysDyn первым.

## 4. Camera transform в file coordinates

Render camera Z-up: X east, Y north, Z up. File matrix: `[12]=X east`, `[13]=Y up`, `[14]=Z north`.
`GenomeCoords.FileToRender(x,y,z)` возвращает `(x,z,y)`.
UI пишет `spawn.X, spawn.Z, spawn.Y`.

Probe на `CameraSettings`:

| Pose | spawn render XYZ | file XYZ | FileToRender(file) roundtrip |
|---|---|---|---|
| default Target 0, Distance 25 | 0,0,0 | 0,0,0 | true; Y/Z оба 0 |
| fitted Target 23.05,0,0 Distance 8000 | 6085.52051, 4147.55908, 3105.61133 | 6085.52051, 3105.61133, 4147.55908 | true |
| chapel Target from file -2270.18,560.938,487.837 | -1985.11084, 682.863281, 706.969849 | -1985.11084, 706.969849, 682.863281 | true |

На позах с различными Y/Z swap восстанавливает render coordinates.

## 5. UI write на disposable copy

Для чистого UI write скопирован empty-layer `D:\Data\testLevel_DEC23` в `D:\Data\testLevel_DEC56`. До write `testLevel01.lrentdat` был 8636 bytes, SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`.

WPF Debug открыл `D:\Data\testLevel_DEC56\Projects_compiled\Projects.prj`. Runtime log:

- `Project scene built: items=8 center=<23,053955  0  0> radius=7115,52`
- `Create Diego: sector=testLevel01 layer=testLevel01`
- destination `D:\Data\testLevel_DEC56\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrentdat`
- backup `...\testLevel01.lrentdat.before-diego-20261225-235653`
- GUID `1BA65CC479B8B24BBFB6DCF7C6E1F394`
- после create Sector Data index: `entities=4, roots=2, nested=2`

Backup совпал с empty layer: 8636 bytes, SHA-256 `76B158AC...`.
Written layer: 21215 bytes, SHA-256 `AB0A90D811BFFDACA3F6EEC197490B0F8FBC60F4D54D040536F028C8321943E6`.
`.lrent` и `.secdat` не изменились.

`WorldFile.Open` дважды:

| Index | Name | GUID | file XYZ |
|---|---|---|---|
| 0 | Diego | `1BA65CC479B8B24BBFB6DCF7C6E1F394` | -2704.67358, 1485.71411, -1245.73169 |
| 1 | Stand | `6D3144F0A0436349BD88F32A83830F1F` | -2704.67358, 1485.71411, -1255.73169 |
| 2 | Head_Diego | `B837D5F7210B524D83DBABD8B909D980` | same as Diego |
| 3 | Body_Out_Novice_02 | `3DB804C9427CC041AE57CD2CBE6A2DDB` | same as Diego |

Links: `0->2`, `0->3`. Empty layer без RootEntity, поэтому Diego и Stand остаются roots.
Stand file Z = Diego file Z - 10.
`FileToRender` written Diego = render `-2704.67358, -1245.73169, 1485.71411`. File Y хранит up, file Z хранит north.
`Bytes()` после reopen совпал с файлом.

Post-load framed camera Target=`scene.Center`, Distance=`FitDistance(7115.52)=15654.1445`, default Yaw/Pitch дала бы другой spawn. Между load `23:56:29` и create `23:56:54` в log есть pick/present, camera pose на click не записан. Written Y/Z соответствуют swapped file axes.

UI reopen того же DEC56: `Project files: 4 shelves, 12 pictures`, `items=9`. До create pictures=9, items=8. Layer hash после reopen не изменился. Save world не вызывался.

## 6. Неизменённые sources

| Path | Size | SHA-256 |
|---|---:|---|
| `D:\Data\testLevel\...\testLevel01.lrentdat` | 8636 | `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E` |
| `D:\Data\testLevel_DEC23\...\testLevel01.lrentdat` | 8636 | `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E` |
| `D:\Data\testLevel_DEC52\...\testLevel01.lrentdat` | 21215 | `000119EF345177F70BC362F65E1173C3402C0A789111680480147F01EA5A6B20` |
| `D:\Gothic 3\Data\Projects_compiled\...\testLevel01.lrentdat` | 21215 | `000119EF345177F70BC362F65E1173C3402C0A789111680480147F01EA5A6B20` |
| game `New_Landscape_Cell_00.xcmsh` | 8734 | `447E6D568035C1EC42DF9E495DD4C497FF5AAB01A260EAF395433A0720B7F86E` |

## 7. Что не выполнялось

Gothic 3 после UI-created Diego не запускался. Пользовательский game test не запрашивался. ChatGPT UI source не правился. DEC-17 не закрывался. DEC-28 остаётся unresolved.
