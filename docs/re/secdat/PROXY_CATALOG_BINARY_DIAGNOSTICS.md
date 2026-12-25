# Entity Admin — proxy catalog parse and binary diagnostics

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `0bd78826a82e397e75a46358e3ac6daf3fa62c29`
**Тикеты:** verify Entity Admin parse-failure diagnostics; verify binary signature diagnostics for rejected Entity layers
**Правило:** `EntityProxyCatalog.cs`, `EntityAdminView.xaml.cs`, `EntityAdminSource.cs`, fixtures, существующие паспорта и original game files не редактировались. Source не менялся.

Связанные документы: [DEC48_ENTITY_ADMIN_LAYER_MAPPING.md](DEC48_ENTITY_ADMIN_LAYER_MAPPING.md), [SECTOR_LOCAL_PROXY_RESOLUTION.md](SECTOR_LOCAL_PROXY_RESOLUTION.md).

Этот файл измеряет exact HEAD `0bd7882` после `74b66ed` / `26a60f6` / `681bbd7` / `f5b4835`. DEC-48 HEAD `e482014` не является проверкой этих diagnostic changes.

## 1. Что проверялось

- Построчное чтение `EntityProxyCatalog.Build`, `EntityFileIssues`, `BuildProxyCatalog`.
- Reflection вызов `EntityProxyCatalog.Build` на Debug WPF DLL exact HEAD.
- Синтетический корпус в `%TEMP%`: успешный CPT `.lrentdat`, пустой файл, 1/7/8/24/25 байт, locked unreadable, 31 короткий отказ, копии пяти известных DEC-48 отказов.
- `ProjectChain.Open(Projects.prj)` и `EnumerateLayerPaths`.
- Loose census всех 297 `.secdat` и прямой `WorldFile.Open` пяти известных отказов.
- Сборка solution Debug `--no-incremental`, Formats.Tests `--no-incremental` и полный harness.
- Интерактивный UI в этом проходе не запускался.

## 2. Сборка и harness

Команды из `D:\GWE\RisenEditor` на HEAD `0bd7882`:

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 ошибок, 90 существующих предупреждений.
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

`Formats.Tests` не покрывает Entity Admin catalog diagnostics. Успешный harness не закрывает DEC-17.

Пересобранный WPF Debug DLL: 851968 байт, LastWriteTime 25.12.2026 21:29:06.

## 3. Source review

`EntityProxyCatalog.Build` строки 64–96:

1. `File.ReadAllBytes(path)` читает candidate один раз в `fileBytes`.
2. `WorldFile.Open(fileBytes, path)` — единственный entity parser. `UnwrappedNode*` / `NodeFile` не вызываются.
3. Успех: entities с 16-байтным GUID идут в targets, `entityRead++`.
4. Отказ: `entityFailed++` и одна строка `EntityFileIssues` с path, `bytes=`, `signature=`, `head=`, `parser=` type и message.
5. `fileBytes == null` или length 0: `signature=unknown`, `head=(unreadable)`.
6. length 1: `signature=unknown`; hex берёт фактическую длину.
7. length >= 2: `Encoding.ASCII.GetString(..., Min(length, 8)).TrimEnd('\0', ' ')`.
8. hex: `Convert.ToHexString(..., Min(length, 24))`. Length 7/8/24/25 не выходят за диапазон; 25 байт дают 24 hex-байта.

`BuildProxyCatalog` строки 126 и 139–141: перед rebuild `Status.ToolTip = null`; после успеха tooltip = первые 30 `EntityFileIssues` либо `null`. `Status.Text` остаётся `catalog.Summary`.

Пустой path в `EnumerateLayerPaths` на этом проходе не появился. Unreadable проверен exclusive lock.

Пустой читаемый файл получает `head=(unreadable)`, потому что length 0 использует ту же ветку, что и failed read. Это измеренное поведение, не правка source.

## 4. Synthetic diagnostics

Синтетика: read 1, failed 43, issues 43, targets 2. Summary сохранил counts: `entities 2 from 1 layer files (43 failed)`.

| Case | Diagnostic |
|---|---|
| empty `.node` | `bytes=0; signature=unknown; head=(unreadable); parser=InvalidDataException: file too small` |
| 1 byte | `bytes=1; signature=unknown; head=38; file too small` |
| 7 / 8 bytes | hex полной длины; `file too small`; out-of-range нет |
| 24 / 25 bytes | hex 24 байт; 25-й байт в `head` не попал; `need GENOMFLE` |
| locked `.node` | `bytes=0; signature=unknown; head=(unreadable); parser=IOException: ... used by another process` |
| CPT `Ok.lrentdat` | в issues нет; read/targets выросли |

31 короткий отказ плюс остальные synthetic failures дали `issues.Length=43`. `Take(30)` на UI ограничен source; interactive tooltip не кликался.

Копии пяти известных отказов дали те же family, что прямой `WorldFile.Open`. Alternate parser не открывался.

## 5. Пять известных DEC-48 отказов

Loose referenced census всех 297 `.secdat` совпал с DEC-48: `.node` Open OK 2401 / fail 2 / miss 2; `.lrentdat` Open OK 95 / fail 3 / miss 2.

| File | Family | bytes | signature | head prefix | parser |
|---|---|---:|---|---|---|
| Faring VFX `_Spat.node` | unwrapped NODE `0x38` | 330 | `8\x00\x01\x00\x01\x01` | `38000100...` | `InvalidDataException: old/unsupported format (need GENOMFLE)` |
| MoraSul Temple Lights `_Spat.node` | unwrapped NODE `0x48` | 419 | `H\x00\x01\x00\x01\x01` | `48000100...` | `need GENOMFLE` |
| StartUp SysDyn `.lrentdat` | property-object | 6229 | `\x01\x00\x01\x01\x00\x01\x16` | `0100010100011600...` | `need GENOMFLE` |
| Faring VFX `.lrentdat` | `GENOMEDL` `0x38` | 551 | `GENOMEDL` | `47454E4F4D45444C3800...` | `need GENOMFLE` |
| MoraSul Temple Lights `.lrentdat` | `GENOMEDL` `0x38` | 42976 | `GENOMEDL` | `47454E4F4D45444C3800...` | `need GENOMFLE` |

`WorldFile.Open` отвергает эти файлы на проверке `GENOMFLE`, поэтому parser message не называет `0x38`/`0x48`. Family читается из signature/head. Unwrapped NODE signature содержит встроенные NUL, потому что первый байт `0x38`/`0x48` печатается как ASCII `8`/`H`, а `TrimEnd` снимает только хвост.

Это parser gaps существующих файлов, не missing siblings. KapDun miss 2 `.node` / miss 2 `.lrentdat` остаются отдельными missing stems.

## 6. Project catalog vs DEC-48

`ProjectChain.Open(Projects.prj)`: 446 секторов, `EnumerateLayerPaths` 2472.

`EntityProxyCatalog.Build` на этом project: read 2472, failed 0, issues 0, targets 228175. Summary без failed suffix.

Пять известных отказов в project catalog отсутствуют:

- `G3_Myrtana_01_Faring_VFX.secdat` не входит в `G3_World_01.wrldatasc`. В chain есть `G3_Myrtana_01_Faring_VFX_Temp` и `G3_Myrtana_01_Outdoor_Faring_VFX`, оба `no secdat`.
- `G3_Varant_01_MoraSul_Temple_Lights_01` в wrldatasc нет.
- StartUp SysDyn лежит вне `G3_World_01`.

Поэтому project `EntityFileIssues` на текущем `Projects.prj` пуст. DEC-48 числа 2401/2 и 3 fail относятся к loose referenced siblings всех 297 `.secdat`, не к active project catalog. Эти отказы не переименовывались в missing siblings.

Selected-sector `EntityAdminSource.Include` по-прежнему открывает local `.node` / `.lrentdat` через `WorldFile.Open`. Если открыть loose Faring/MoraSul/StartUp `.secdat` напрямую, эти parser gaps остаются. Interactive Entity Admin UI не запускался.

## 7. Что этот проход не закрывает

- Interactive Entity Admin UI и tooltip не кликались. DEC-17 не принят.
- Dedicated readers для unwrapped NODE / `GENOMEDL` 0x38 / StartUp property-object не подключались.
- DEC-28 остаётся unresolved.
- Original Genome не запускался и не диагностировался в этом GWE chat.
- Source, fixtures и существующие паспорта не редактировались.
