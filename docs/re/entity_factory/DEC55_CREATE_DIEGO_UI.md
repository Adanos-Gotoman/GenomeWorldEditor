# DEC-53/54/55 — Create Diego UI verification

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `0fabc1253d4b47f7dcb6ebecd20e512a993a616e`
**Правило:** ChatGPT UI source не редактировался. `D:\Data\testLevel` не открывался. Live game data этим чатом не перезаписывался. Interactive WPF не запускался, потому что Debug WPF не собрался.

Связанные документы: [DEC52_DIEGO_FACTORY.md](DEC52_DIEGO_FACTORY.md), [../secdat/SECTOR_DATA_SPATIAL_ENTITY.md](../secdat/SECTOR_DATA_SPATIAL_ENTITY.md).

## 1. Сборка и harness

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 1, 1 ошибка, 66 предупреждений.
- Ошибка: `GenomeWorldEditor.Vortice.Wpf/UI/MainWindow.Diego.cs(118,19): error CS0103: Имя "MeshViewport" не существует в текущем контексте.`
- `MeshViewport` объявлен в `GenomeWorldEditor.Dx11.Rendering`. `MainWindow.Diego.cs` не содержит `using GenomeWorldEditor.Dx11.Rendering;`. Соседние partial-файлы, например `MainWindow.ViewportMenu.cs` и `MainWindow.SectorData.cs`, этот using имеют.
- Formats.Tests `--no-incremental` — exit 0, 0 ошибок, 44 предупреждения.
- Полный harness — exit 0, девять passed suite lines, ноль skip.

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

WPF interaction test не выполнялся: локальная WPF сборка неуспешна.

## 2. `_saveDataFolder` и catalog root

Текущий editor settings file `GenomeWorldEditor.Vortice.Wpf/bin/Debug/net8.0-windows/gwe_settings.txt` содержит `savedata=D:\Gothic 3\Data`. Это loose game Data directory, не `Projects_compiled`.

`CreateDiego_Click` передаёт `_saveDataFolder` в `DiegoFactoryCatalog.DataRoot`. Factory ищет measured sources относительно этого корня:

| Path under `D:\Gothic 3\Data` | Result |
|---|---|
| `Templates\NPC\Welt_Charaktere\Vier_Freunde_Diego.tple` | missing; `D:\Gothic 3\Data\Templates` отсутствует |
| Stand / Head_Diego / Body_Out_Novice_02 TPLE | missing |
| Paladin seed `Projects_compiled\G3_World_01\Myrtana\Vangard_City\G3_Myrtana_01_Vangard_NPC_01\G3_Myrtana_01_Vangard_NPC_01.lrentdat` | missing |
| SysDyn seed текущего game `Projects_compiled` | present, 420918 bytes |

Те же шесть factory sources под `D:\Data\Data` существуют. Editor Templates и retail SysDyn/Paladin seeds лежат там. Текущий game SysDyn — testLevel SysDyn 420918 bytes, не retail seed 80217253 bytes.

Даже после исправления CS0103 текущий `savedata=D:\Gothic 3\Data` не даёт factory measured TPLE/Paladin sources.

## 3. `_openWorldDir` и registered destinations

`MainWindow.Projects` пишет `_openWorldDir = chain.WorldDirectory`. Для `Projects.prj` это `{prjDir}\{ActiveWorld}`.

Read-only `ProjectChain.Open` на disposable `D:\Data\testLevel_DEC52\Projects_compiled\Projects.prj`:

- ActiveWorld `G3_World_01`
- WorldDirectory `D:\Data\testLevel_DEC52\Projects_compiled\G3_World_01`
- enabled sectors: `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}`, `testLevel01`
- `.secdat` Dynamic entries: stems `SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}` and `testLevel01`

`FindDiegoTargets` пропускает entry, если он не заканчивается на `.lrentdat`. Измеренные `.secdat` entries — stems без расширения. Тот же контракт уже использует `EntityAdminSource`: `Include(name, ".lrentdat")`. На этой disposable копии picker получит 0 destinations и покажет отказ «No registered Dynamic (.lrentdat) layer was found».

Same-stem files существуют:

- `...\testLevel01\testLevel01.lrentdat`
- `...\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}\SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat`

`_openWorldDir` указывает на world directory открытого проекта. Destination resolver берёт `chain.WorldDirectory` из `.prj` в `_projectDir`, не `_openWorldDir`.

## 4. Camera placement axes

Camera orbit Z-up: `CameraSettings.UpZ = 1`. `MainWindow.SectorData` читает `_camera.Target` как east=`X`, north=`Y`, up=`Z` и ставит Target как `new Vector3(cx, cz, cy)` из file east/north/up.

`GenomeCoords.FileToRender(x, y, z)` возвращает `(x, z, y)`. File matrix translation: `[12]=X east`, `[13]=Y up`, `[14]=Z north`.

`CreateDiego_Click` пишет factory matrix:

- `[12] = spawn.X` — render east, совпадает с file X
- `[13] = spawn.Y` — render north, factory/file ждут up
- `[14] = spawn.Z` — render up, factory/file ждут north

Render Y/Z попадают в file matrix без `FileToRender` inverse. Для ненулевого camera pitch/north spawn file up и north меняются местами.

Spawn distance: `eye + forward * 25`. Camera/scene units — Gothic centimeters (`FitDistance`, `camdst=220000` в settings). 25 units = 25 cm от eye, не от Target.

## 5. Что не выполнялось

Interactive WPF Create Diego не запускался. Disposable UI write не выполнялся. Gothic 3 после UI create не запускался. ChatGPT UI source не правился. DEC-17 не закрывался.
