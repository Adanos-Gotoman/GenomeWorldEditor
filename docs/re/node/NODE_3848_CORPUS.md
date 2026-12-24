# NODE 0x38 / 0x48 — test corpus

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Источник:** loose `D:\Data\Data\Projects_compiled`  
**Правило:** игровые файлы в git не копируются. Счётчики сняты независимым walk по исходным байтам.

Связанные документы: [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md), [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md).

## 1. Файлы

| Файл | Size | SHA-256 | Ver |
|---|---:|---|---|
| `G3_World_01\Myrtana\Faring_City\G3_Myrtana_01_Faring_VFX\G3_Myrtana_01_Faring_VFX_Spat.node` | 330 | `234FF1D28A4DC9AB9C6EC9D1F42AA7B788AAA94D4B4E4E53C3AD8FDA772FFCA1` | `0x38` |
| `G3_World_01\Nordmar\_Level\G3_Nordmar_01_Levelmesh_02\G3_Nordmar_Landscape_Locations_01_ADD_SpG.node` | 3136 | `DE370BCCA8D872871A5DC4259171507E4593FC86052E7ADF5563459B828BDB4A` | `0x38` |
| `G3_World_01\Myrtana\Vangard_City\G3_Myrtana_01_Vangard_Levelmesh_02\G3_Myrtana_City_Vangard_Magic_Barrier_01_SpG.node` | 3244 | `9053F3257548B4C5DB2B2998FDB68CC8853A9888187A397F34C8FB758F8360B6` | `0x48` |
| `G3_World_01\Myrtana\_Level\G3_Myrtana_01_Levelmesh_01\G3_Myrtana_Landscape_02_SpG.node` | 516793 | `37F32CF597DCD6BB1FF54AAAA2C5BFB9A21F287D2326EEE9EB35E576F3204792` | `0x48` |
| `G3_World_01\Myrtana\_Level\G3_Myrtana_01_Levelmesh_02\G3_Myrtana_watertest_01_SpG.node` | 2702 | `847325DB2BA57DF9E5463D1B1E03BC4F5637813CB243025D64ACDEA29965BA6E` | `0x48` |
| `G3_World_01\Myrtana\_Level\G3_Myrtana_01_Levelmesh_02\G3_Myrtana_Water_01_Depth_01_SpG.node` | 40210 | `86E5BAE33F54C0D0BDCDE0645D24EFE933B6C5BBCAA2271429F5E0BC97EB2D7F` | `0x48` |
| `G3_World_01\Varant\MoraSul_Temple\G3_Varant_01_MoraSul_Temple_Lights_01\G3_Varant_01_MoraSul_Temple_Lights_01_Spat.node` | 419 | `A99C4F8F5ACAE5247AAD15FC7908CD33ABB2ECB543732B6F21DF39CD2308F867` | `0x48` |

## 2. Контрольные количества

Declared props — свойства внешних Property Sets. Nested shapes / nested props считаются отдельно и в declared props не входят.

| Файл | Offset5 | Table | Ents | Classes | Declared props | Nested shapes | Nested props | Links | Roots | Leftover |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Faring VFX Spat | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 1 | 0 |
| Nordmar Landscape Locations ADD | 49 | 48 | 3 | 3 | 17 | 2 | 26 | 2 | 1 | 0 |
| Vangard Magic Barrier | 53 | 52 | 3 | 3 | 18 | 1 | 15 | 2 | 1 | 0 |
| Landscape_02 | 689 | 688 | 286 | 747 | 4698 | 835 | 12525 | 285 | 1 | 0 |
| watertest | 43 | 42 | 3 | 2 | 11 | 1 | 15 | 2 | 1 | 0 |
| Water Depth | 148 | 147 | 38 | 72 | 396 | 36 | 540 | 37 | 1 | 0 |
| MoraSul Lights Spat | 1 | 0 | 1 | 0 | 0 | 0 | 0 | 0 | 1 | 0 |

Declared counts совпадают с [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md) §8.2. Nested counts измерены в этом проходе.

## 3. Контрольные offsets

| Файл | Entity 0 | GUID offset | GUID | Matrix | classCount offset |
|---|---:|---:|---|---:|---:|
| Faring VFX Spat | 25 | 32 | `F50AC1B55466F0429B53A85E8A006858` | 73 | 318 |
| Nordmar ADD | 1159 | 1166 | `09B59B580A730249A8B3F22C83456A83` | 1207 | 1452 |
| Vangard Barrier | 1234 | 1325 | `3D7AE3919A65454486AB22BC6D5C157A` | 1365 | 1616 |
| Landscape_02 | 27011 | 27102 | `5F4C0A32CB86C14BB258FB10225D136A` | 27142 | 27393 |
| watertest | 956 | 1047 | `6F8FEE7BFFBE294692063B814660C89D` | 1087 | 1338 |
| Water Depth | 5004 | 5095 | `F6ACD859BB5A094C95FFEB500FE7EFB5` | 5135 | 5386 |
| MoraSul Lights | 25 | 116 | `01933E10FF7DFC458FF3F3C613F09B97` | 156 | 407 |

На всех семи файлах entity 0 имеет пустое имя, extra -1, classCount 0, world translation `0,0,0`.

## 4. Имена и links

| Файл | Last name | Links |
|---|---|---|
| Faring VFX Spat | пустое | нет |
| Nordmar ADD | `G3_Nordmar_Dungeon_SP01_S01_01` | `0→1`, `1→2` |
| Vangard Barrier | `G3_Myrtana_Vanguard_Magic_Barrier_01` | `0→1`, `1→2` |
| Landscape_02 | `G3_Myrtana_Landscape_02_99` | 285 пар, первые `0→1` … `0→8` |
| watertest | `G3_Myrtana_Rivermesh_09` | `0→1`, `1→2` |
| Water Depth | `G3_Myrtana_Rivermesh_01_Depth_36` | 37 пар, первые `0→1`, `1→2` … |
| MoraSul Lights | пустое | нет |

## 5. Nested collision controls

| Файл | Collision classes | Nested version | Shapes | FileVersion | Mesh index hits |
|---|---:|---:|---:|---|---|
| Nordmar ADD | 1 | 41 | 2 | 39 | 2 / 2 |
| Vangard Barrier | 1 | 63 | 1 | 66 | 1 / 1 |
| Landscape_02 | 177 | 63 | 835 | 66 | 835 / 835 |
| watertest | 1 | 63 | 1 | 0 | 1 / 1 |
| Water Depth | 36 | 63 | 36 | 0 | 36 / 36 |

Контрольные mesh names:

- Nordmar shape 0: `G3_Nordmar_Dungeon_SP01_S01_01.xnvmsh`
- Vangard: `G3_Myrtana_Vanguard_Magic_Barrier_01.xnvmsh`
- Landscape_02 first nested shape: `{67C84967-02B5-4E9C-B7A8-F7E22F674F2B}_10.xnvmsh`
- watertest: `G3_Myrtana_Rivermesh_09_COL.xnvmsh`
- Depth first: `G3_Myrtana_Rivermesh_01_Depth_01.xnvmsh`

Nordmar nested shape 0 GUID `C04806168449FF4F9E101D7F2541977A`. Opaque `27 00 26 00 00 00 01 00` + 6 float.

## 6. Acceptance будущего reader

Reader можно считать структурно совпавшим с корпусом только если на каждом из семи файлов:

1. SHA-256 совпадает с таблицей §1.
2. Ents / classes / declared props / nested shapes / nested props / links совпадают с §2.
3. Entity 0 GUID и offsets совпадают с §3.
4. Last name и link count совпадают с §4.
5. Nested mesh index разрешается в `.xnvmsh` на всех формах файла.
6. Consumed bytes равны file size, leftover 0.
7. Неизвестные поля остаются RAW.

Успешное открытие файла без этих сверок не является доказательством формата.
