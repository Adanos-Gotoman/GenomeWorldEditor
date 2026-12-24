# NODE 0x1E — отказ UnwrappedNodeFile.Read

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Тикет:** `DEC-13-NODE-1E-CORPUS-VALIDATION` / `DEC-13-NODE-1E-READER-FAILURE`  
**Reader под проверкой:** `UnwrappedNodeFile.Read` (`GenomeWorldEditor.Vortice.Formats/World/UnwrappedNodeFile.cs`)  
**Эталон walk:** независимый обход `docs/re/node/NODE_UNWRAPPED_GAP.md` §8 и `WalkUnwrappedNode1E`  
**Правило:** игровые файлы только читались. `WorldFile` / `0x53` не менялись.

Связанные документы: [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md), [README.md](README.md), [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

## 1. Корпус

Локальные loose-файлы `D:\Data\Data\Projects_compiled`. Все шесть начинаются с U16 `0x1E` и не содержат `GENOMFLE`.

| Файл | Size | SHA-256 | Ents | Classes | Props | Links | Leftover walk |
|---|---:|---|---:|---:|---:|---:|---:|
| `G3_Test_Faring_Dummy_Water_01_SpG.node` | 3052 | `86A557CBD0B33D23DDBBAD09385263AD92584CF83210810271DD68AFA462AC4A` | 3 | 3 | 17 | 2 | 0 |
| `G3_Myrtana_Landscape_03_SpG.node` | 530233 | `54D67EE165F0F411D3329B45107E4592E4BED183D3CE5B82E22FCF67562BE3C2` | 182 | 432 | 2030 | 181 | 0 |
| `G3_Myrtana_Landscape_04_SpG.node` | 525406 | `9F81153CB294B577B6AEB0DCB9A6512523B182C95F767C7AD107A4E5B1F17861` | 175 | 400 | 1888 | 174 | 0 |
| `G3_Nordmar_City_FireClan_01_SpG.node` | 40194 | `B882F4745A9A4DFEBD181E762172BF01D120EEF76EB0A0ADE0C32C31A5993CB3` | 11 | 27 | 153 | 10 | 0 |
| `G3_Nordmar_City_WolfClan_01_SpG.node` | 35642 | `9D0A118B2A7ADFF2E15241608F5799168536BB7957DAF069CA3A1D67AE12670B` | 10 | 24 | 136 | 9 | 0 |
| `REPLACE_G3_Varant_Locations_01_ADD_SpG.node` | 314555 | `FBE9002859B55BB5F1374741194A4B28F83EB55455FEF117012E5CC9EBBE26E0` | 71 | 207 | 1173 | 70 | 0 |

Счётчики совпадают с §8. Независимый walk доходит до EOF на всех шести файлах.

## 2. Что ридер уже читает верно

До первого class record курсор `UnwrappedNodeFile.Read` совпадает с независимым walk.

| Поле | Dummy water | Landscape_03 |
|---|---|---|
| entity 0 start | 8 | 8 |
| world matrix | 59 | 59 |
| trailer | 291 | 291 |
| classCount offset | 304 | 300 |
| matrix → classCount | 245 | 241 |
| inner | `0x38` | `0x2A` |
| extra I32 | Root 0; helper -1; water 96 | нет |
| separator U16 | 0 | 0 |

На всех шести файлах:

- inner `0x38` только у Faring dummy water; остальные пять — `0x2A`
- расстояние world matrix → classCount: 245 при inner `>= 0x38`, 241 при inner `0x2A`
- между сущностями, кроме последней, U16 0
- links начинаются сразу после последней сущности и заканчиваются `-1 -1` на EOF

Первое расхождение — не trailer, не extra I32 и не classCount. Оно начинается на первом class header.

## 3. Первый отказ по файлам

Симуляция текущего `ReadPropertySet` на тех же байтах:

| Файл | Первый class | Offset class | Ошибка текущего ридера |
|---|---|---:|---|
| Dummy water | entity 2 class 0 `eCVisualMeshStatic_PS` | 928 / `0x3A0` | `truncated property-set name; need 17253, have 2114 at 0x3AA` |
| Landscape_03 | entity 1 class 0 | 630 / `0x276` | после съеденных 17253 байт: `invalid body size -706684291 at 0x45F0` |
| Landscape_04 | entity 1 class 0 | 630 / `0x276` | `invalid body size 83896576 at 0x45F0` |
| FireClan | entity 2 class 0 | 927 / `0x39F` | `invalid body size 1103626240 at 0x4719` |
| WolfClan | entity 2 class 0 | 927 / `0x39F` | `invalid body size 0 at 0x4719` |
| REPLACE Varant | entity 2 class 0 | 926 / `0x39E` | `invalid body size 22237279 at 0x4718` |

Dummy water падает сразу: после ошибочного чтения длины на `0x3AA` остаётся 2114 байт, а запрошено 17253. На остальных файлах длины хватает, курсор уходит внутрь тела, и следующее поле читается уже не с границы class body.

`UnwrappedNodeFile.Read` на текущей реализации не совпадает ни с одним из шести образцов.

## 4. Байтовая причина

Текущий `ReadPropertySet`:

1. U16 version
2. Skip 6
3. LpString name
4. Skip 5
5. U16
6. I32 bodySize
7. внутри body сразу U16 + I32 propertyCount

Измеренный class record на всех 1093 классах шести файлов:

| Порядок | Размер | Контроль dummy water class 0 | Status |
|---|---:|---|---|
| U16 class version | 2 | `0x32` | B для значения; смысл R |
| I32 class id | 4 | 531 | R |
| lp name | 2+21 | `eCVisualMeshStatic_PS` | B |
| marker | 6 | `01 00 01 01 00 01` | B для значения |
| lp second name | 2+21 | то же имя | B |
| marker | 5 | `01 00 00 01 00` | B для значения |
| U16 object version | 2 | 1 | B для значения |
| I32 objectSize | 4 | 491 | B |
| body | objectSize | см. ниже | B |
| U32 | 4 | `DEADC0DE` | B |

Контрольные байты dummy water с offset 928:

```
32 00 13 02 00 00 15 00 65 43 56 69 73 75 61 6C 4D 65 73 68 53 74 61 74 69 63 5F 50 53
01 00 01 01 00 01 15 00 65 43 ...
```

Ридер после U16 `0x32` пропускает 6 байт `13 02 00 00 15 00` и читает длину на offset 936 / `0x3A8`. Там лежат `65 43` = U16 `0x4365` = 17253. Настоящая длина имени стоит на offset 934 / `0x3A6`: `15 00` = 21.

Skip 6 вместо Skip 4 сдвигает курсор на 2 байта внутрь length-prefixed имени. Дальше `0x4365` — это ASCII `eC` имени класса, а не длина строки.

Та же пара `15 00 65 43` стоит на первом class header всех шести файлов, потому что первое имя везде `eCVisualMeshStatic_PS`.

## 5. Тело класса

После I32 objectSize тело на корпусе:

| Порядок | Контроль dummy water mesh | Status |
|---|---|---|
| lp inner name | `eCVisualMeshStatic_PS` на 997 | B |
| 20 байт | `42 8C CB 0D 32 9E 42 47 8E 5C 51 31 82 BC 9F 6D D9 65 04 00` | R |
| U16 | `0x1E` | B для значения |
| I32 propertyCount | 6 | B |
| properties | name, type, U16 flags `0x1E`, I32 size, payload | B |
| opaque tail | 7 байт `32 00 01 00 02 00 01` | R |
| sentinel | `DEADC0DE` на 1488 | B |

На всех 1093 классах:

- object version всегда 1
- inner name совпадает с обоими именами заголовка
- 6-байтный marker всегда `01 00 01 01 00 01`
- 5-байтный marker всегда `01 00 00 01 00`
- U16 после 20 байт всегда `0x1E`
- 20 байт уникальны почти на каждом классе; смысл не назначался
- минимальный opaque tail 7 байт
- property flags на контролях dummy water / Landscape_03 равны `0x1E`

Текущий ридер внутри body читает U16+I32 сразу, без inner name и без 20 байт. Даже после исправления Skip 6 это второе расхождение: propertyCount читался бы с чужого смещения.

Контроль dummy water:

| Class | Offset | version | id | objectSize | props | tail |
|---|---:|---:|---:|---:|---:|---:|
| `eCVisualMeshStatic_PS` | 928 | `0x32` | 531 | 491 | 6 | 7 |
| `eCCollisionShape_PS` | 1492 | `0x29` | 934 | 896 | 4 | 693 |
| `eCIlluminated_PS` | 2457 | `0x03` | 543 | 508 | 7 | 150 |

После третьего sentinel на 3028 начинаются links `0,1` / `1,2` / `-1,-1`.

Landscape_03 entity 1 class 0: offset 630, version `0x05`, id 448, objectSize 408, 6 props, tail 7. Class version на Landscape_03/04 часто `0x05`, на остальных контролях `0x32` / `0x29` / `0x03`.

## 6. Почему независимый walk доходит до EOF

`WalkUnwrappedNode1E` после classCount делает:

1. Skip 2+4
2. lp name
3. Skip 6
4. lp second name
5. Skip 5
6. U16 object version, I32 objectSize
7. если version == 1 — lp inner name
8. если version `<= 0x51` — Skip 20
9. Skip 2, I32 propertyCount, затем свойства
10. курсор = body end, проверка `DEADC0DE`

Этот порядок совпадает с байтами всех шести файлов. Текущий C# ридер повторяет более короткий class header семейства `GENOMFLE` / `WorldFile.ReadClass` (`U16`, Skip 6, одно имя, Skip 5) и не является раскладкой unwrapped `0x1E`.

## 7. Что исправлять

В `UnwrappedNodeFile.ReadPropertySet`:

1. После U16 version пропускать 4 байта, не 6.
2. Читать первое lp name.
3. Пропускать 6 байт, читать второе lp name, пропускать 5 байт.
4. Читать U16 object version и I32 objectSize.
5. Внутри body при version 1 читать lp inner name; при version `<= 0x51` пропускать 20 байт; затем U16 и I32 propertyCount.
6. Остаток body до objectSize сохранять как opaque tail.
7. Требовать `DEADC0DE`.

Synthetic fixture в harness сейчас собран под старый короткий header и после исправления должен повторять измеренную раскладку. `WorldFile` `0x53` не менять. Интеграция в `NodeFile.Read`, Entity Admin и scene import по-прежнему запрещена, пока все шесть файлов не проходят сам `UnwrappedNodeFile.Read` и полный harness.

## 8. Исправление и локальный прогон

После доказательства причины `UnwrappedNodeFile.ReadPropertySet` переведён на измеренную раскладку §4–§5. Synthetic fixture harness переписан под тот же class header и body. Добавлены проверки extra I32 dummy water / Landscape_03 и чтение всех шести файлов самим ридером.

Прогон 2026-12-24:

```
dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj -c Debug
```

Exit code 0. Вывод:

```
Proxy parser/resolver tests passed.
PropertyID candidate index tests passed.
Synthetic format-gap rejection tests passed.
Local corpus format-gap tests passed.
Runtime Game.dll control tests passed.
Runtime SharedBase.dll control tests passed.
Runtime Engine.dll control tests passed.
```

На этом прогоне `UnwrappedNodeFile.Read` читает все шесть файлов, счётчики совпадают с §1, каждый файл потребляется до EOF. `WorldFile` `0x53` не менялся. Ридер по-прежнему не подключён к `NodeFile.Read`, Entity Admin и scene import. Пользовательский acceptance остаётся открытым.
