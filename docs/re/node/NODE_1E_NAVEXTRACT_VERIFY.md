# NODE 0x1E — проверка NavExtract

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец проверки:** Grok  
**Тикет:** `DEC-16-NAVEXTRACT-UNWRAPPED-1E`  
**Интеграция ChatGPT:** `404ebd0`, `7f8e956`, `4975acd`, `ebeccbc`, `a9c7f12`  
**HEAD проверки:** `8d9e349`  
**Правило:** `NavExtract.cs` и `tests/GenomeWorldEditor.Vortice.Formats.Tests/Program.cs` не редактировались.

Связанные документы: [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md), [NODE_1E_SECTORDATA_VERIFY.md](NODE_1E_SECTORDATA_VERIFY.md), [../propertysets/README.md](../propertysets/README.md), [README.md](README.md).

## 1. Что проверялось

Независимая проверка пути `NavExtract` для unwrapped NODE `0x1E`.

- Сборка: `dotnet build GenomeWorldEditor.Vortice.sln -c Debug`.
- Harness: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug`.
- Прямой census классов через `UnwrappedNodeFile.Read` на шести retail-файлах `0x1E`.
- `NavExtract.ReadFiles` на тех же шести файлах, на синтетическом NavZone и на двух контролях `0x53`.
- Для контроля Ardea `0x53`: тип и RAW-размер каждого поля `Point` через `WorldFile.BodyOf`.

На шести retail-файлах `0x1E` нет извлечённых полей `Point`, потому что нет классов `gCNavZone_PS` / `gCNavPath_PS` / `gCAIHelper_FreePoint_PS`. Синтетический fixture доказывает только dispatch, не наличие NavZone в retail `0x1E`.

Первый census был снят на HEAD `6e2cf86`. Повтор на текущем HEAD `8d9e349` дал те же счётчики. `NavExtract.cs` между этими HEAD не менялся.

## 2. Сборка и harness

Прогон 2026-12-24 на HEAD `8d9e349`. Редактор не был запущен. Visual Studio `devenv` PID 11776 не блокировал запись Debug output.

| Проверка | Результат |
|---|---|
| WPF Debug build | exit 0, 0 ошибок, 90 существующих предупреждений |
| `GenomeWorldEditor.Vortice.Wpf.dll` | 851456 байт, 22:52:10 |
| `GenomeWorldEditor.Vortice.Formats.dll` | 372736 байт, 22:52:08 |
| Formats.Tests compile | 2 существующих предупреждения CS8600 в `Program.cs:56` и `Program.cs:540` |
| Formats.Tests run | abort: `InvalidDataException` в `UnwrappedNode3848File.Read` |

Harness успел пройти proxy, PropertyID и synthetic format-gap, включая синтетический `0x1E` NavZone. Затем corpus `0x1E` прошёл без исключения. Полный harness остановился на первом table-файле `0x38`:

```
Unhandled exception. System.IO.InvalidDataException: D:\Data\Data\Projects_compiled\G3_World_01\Nordmar\_Level\G3_Nordmar_01_Levelmesh_02\G3_Nordmar_Landscape_Locations_01_ADD_SpG.node: string table entry exceeds boundary (length 21) at 0x33
   at GenomeWorldEditor.Dx11.Formats.World.UnwrappedNode3848File.Reader.LpStringWithin(Int32 end, String field) in D:\GWE\RisenEditor\GenomeWorldEditor.Vortice.Formats\World\UnwrappedNode3848File.cs:line 335
   at GenomeWorldEditor.Dx11.Formats.World.UnwrappedNode3848File.Read(Byte[] data, String source) in D:\GWE\RisenEditor\GenomeWorldEditor.Vortice.Formats\World\UnwrappedNode3848File.cs:line 99
   at Program.<Main>$(String[] args) in D:\GWE\RisenEditor\tests\GenomeWorldEditor.Vortice.Formats.Tests\Program.cs:line 680
```

Этот abort относится к reader `0x38` / `0x48`, не к `NavExtract`. Проверки Game.dll / SharedBase.dll / Engine.dll в этом прогоне не выполнились, потому что harness завершился раньше. На HEAD `6e2cf86`, до corpus assertions `0x38` / `0x48`, тот же harness завершался с кодом 0.

Harness corpus checks `Zones == ZoneRecords.Length` и `Polygon.Length >= 3` на шести файлах `0x1E` проходят при нуле зон. Это не доказательство наличия retail NavZone.

## 3. Код без правок

| Место | Наблюдение |
|---|---|
| `NavExtract.cs:79-82` | файл без ASCII `gCNavZone_PS` / `gCNavPath_PS` / `gCAIHelper_FreePoint_PS` пропускается до чтения |
| `NavExtract.cs:110-111` | ведущий U16 `0x1E` идёт в `ReadUnwrapped1E` |
| `NavExtract.cs:220-280` | чтение через `UnwrappedNodeFile.Read`; зона/путь только при `Point : bTValArray<class bCVector>` |
| `NavExtract.cs:282-301` | decoder требует marker `01`, count `0..512`, размер `5 + count*12` |
| `NavExtract.cs:114-218` | путь `0x53` не менялся |
| `Program.cs:193-195` | синтетический `0x1E` NavZone: `Zones==1`, `ZoneRecords.Length==1`, polygon 3 точки |
| `Program.cs:631-634` | шесть retail-файлов: только инварианты счётчиков, без ожидаемого числа NavZone |

## 4. Шесть retail-файлов 0x1E

Локальные loose-файлы `D:\Data\Data\Projects_compiled`. SHA-256 совпали с паспортом. `UnwrappedNodeFile.Read` на каждом файле дошёл до EOF.

| Файл | Size | SHA-256 | ents / classes | needle zone/path/free | reader zone/path/free/Point | NavExtract zones/records/paths/freepoints |
|---|---:|---|---|---|---|---|
| `G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | 3 / 3 | -1 / -1 / -1 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 |
| `G3_Myrtana_Landscape_03_SpG.node` | 530233 | `54D67EE165F0F411D3329B45107E4592E4BED183D3CE5B82E22FCF67562BE3C2` | 182 / 432 | -1 / -1 / -1 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 |
| `G3_Myrtana_Landscape_04_SpG.node` | 525406 | `9F81153CB294B577B6AEB0DCB9A6512523B182C95F767C7AD107A4E5B1F17861` | 175 / 400 | -1 / -1 / -1 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 |
| `G3_Nordmar_City_FireClan_01_SpG.node` | 40194 | `B882F4745A9A4DFEBD181E762172BF01D120EEF76EB0A0ADE0C32C31A5993CB3` | 11 / 27 | -1 / -1 / -1 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 |
| `G3_Nordmar_City_WolfClan_01_SpG.node` | 35642 | `9D0A118B2A7ADFF2E15241608F5799168536BB7957DAF069CA3A1D67AE12670B` | 10 / 24 | -1 / -1 / -1 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 |
| `REPLACE_G3_Varant_Locations_01_ADD_SpG.node` | 314555 | `FBE9002859B55BB5F1374741194A4B28F83EB55455FEF117012E5CC9EBBE26E0` | 71 / 207 | -1 / -1 / -1 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 |

На каждом из шести файлов имена классов только `eCCollisionShape_PS`, `eCIlluminated_PS`, `eCVisualMeshStatic_PS`. Сумма reader: zone=0 path=0 free=0 pointFields=0. Сумма NavExtract: zones=0 records=0 pathCount=0 marks=0 points=0 files=0.

Dummy Water и Landscape_03 уже были без `gCNavZone_PS` в [NODE_1E_SECTORDATA_VERIFY.md](NODE_1E_SECTORDATA_VERIFY.md). Landscape_04, FireClan, WolfClan и REPLACE Varant тоже не содержат NavZone, NavPath и FreePoint.

Извлечённых полей `Point` на этих шести файлах нет: тип и RAW-размер для retail `0x1E` NavZone здесь измерить нельзя.

## 5. Синтетический 0x1E и контроли 0x53

Синтетический fixture, собранный по той же раскладке, что harness:

- `UnwrappedNodeFile.Read`: 1 entity, class `gCNavZone_PS`, `Point` type `bTValArray<class bCVector>`, RAW size 41 = `1 + 4 + 3*12`.
- `NavExtract.ReadFiles`: zones=1, records=1, polygon=3.

Контроль `0x53` Ardea:

| Поле | Значение |
|---|---|
| Файл | `G3_Myrtana_01_Ardea_NavZones_01_SHyb.node` |
| Size | 27706 |
| SHA-256 | `8D00455F6D888F0F566850301FBF704BB2EA404AB881CACE07E52928FB0420C4` |
| Head / version | `GENOMFLE` / `0x53` |
| needle zone / path / free | 27125 / 27460 / -1 |
| `WorldFile` census | 36 ents, 17 `gCNavZone_PS`, 18 `gCNavPath_PS`, 0 FreePoint |
| Point fields | 35, все `bTValArray<class bCVector>`, marker 1, size `5+count*12`, `pointBad=0` |
| Entity 1 | name `Nav_NavZone 1 Edge`, GUID `C8E162553E1D4B4895F47BA68950E64E`, `Point` offset 424, size 773, count 64 |
| NavExtract | zones=17, records=17, pathCount=18, files=1, fill=702, edges=302, first polygon 64 |

Offset 424 / size 773 / count 64 совпадают с паспортом Property Sets. Путь `0x53` на этом контроле читает NavZone как раньше.

Отрицательный контроль `0x53` Montera `G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.node`: size 22097, SHA-256 `E439EF2B7F1FB00F3D09D300E2D65D65E95BD8F81BD7BE45A90BE211FA63DB2C`, needles все -1, NavExtract все нули.

## 6. Вывод

Оставшейся ошибки `NavExtract` на этих шести retail-файлах `0x1E` не подтверждено: reader и extractor оба дают нули, и нули совпадают.

Синтетический fixture проходит. Контроль Ardea `0x53` сохраняет 17 зон и полигон из 64 точек.

Шесть retail-файлов `0x1E` не содержат NavZone. Этот проход не закрывает пустые NavZones пользователя: реальных project-файлов `0x1E` с NavZone в корпусе нет.

Полный Formats.Tests на HEAD `8d9e349` не завершился из-за reader `0x38` / `0x48`. Это отдельный дефект DEC-17.

## 7. Что не проверялось

- Интерактивный NavMap / Sector Data UI.
- Retail `0x1E` файл с настоящим `gCNavZone_PS`: такого образца в шести файлах нет.
- Save / writer.
- Оставшиеся harness-проверки DLL после abort на Nordmar `0x38`.
