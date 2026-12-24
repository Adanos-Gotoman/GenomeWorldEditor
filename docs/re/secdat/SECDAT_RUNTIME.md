# SECDAT — retail runtime load order

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Правило:** порядок загрузки считается доказанным только по дизассемблированию retail DLL и сверке байт локальных `.secdat`. Playtest не заявляется. Парсеры не менялись.

Связанные документы: [README.md](README.md), [../worldgraph/README.md](../worldgraph/README.md), [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md), [../sec/README.md](../sec/README.md), [../lrent/README.md](../lrent/README.md), [../lrgeo/README.md](../lrgeo/README.md).

## 1. Retail binaries

| Файл | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |
| `D:\Gothic 3\SharedBase.dll` | 937984 | `3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4` |

Image base PE32: `0x10000000`. PDB в `D:\Gothic 3` нет.

## 2. Какой файл открывает сектор

`GetFileExt@gCSector` RVA `0x193050` возвращает `.sec` из `0x103F7F18`.  
`GetDataFileExt@gCSector` RVA `0x1930B0` возвращает `.secdat` из `0x103F7F1C`.

`LoadData@eCProcessibleElement` RVA `0x5D2F0` открывает `GetDataFilePath`. Для `gCSector` это соседний `.secdat`, не `.sec`. Vtable `gCSector` `??_7gCSector@@6B@` RVA `0x2FCCEC` слот `+0x80` указывает на `DoLoadData@gCSector` RVA `0x193C40`. `LoadData` после подготовки stream вызывает этот слот на `0x5D580`.

`.sec` / `Read@gCSector` RVA `0x194100` читает object version и optional Bool. Это не список слоёв.

## 3. Stream, который получает DoLoadData

`eCArchiveFile` ctor RVA `0x2A6950` кладёт `0` в `this+0x18`. Это указатель string table.

`LoadData` держит `eCArchiveFile` в локали и передаёт его в `DoLoadData`. Поле `+0x18` совпадает с локалью, куда пишется table pointer.

Wrapped `GENOMFLE`:

1. сравнивает `GENO` / `MFLE`;
2. читает wrapper version и table offset;
3. требует `DEADBEEF`;
4. выделяет 12-байтный массив и читает таблицу RVA `0x29F220`: flag, count, затем length-prefixed `bCString`;
5. возвращает позицию на начало inner payload;
6. пишет table pointer в `eCArchiveFile+0x18`;
7. вызывает `DoLoadData`.

Raw / без `GENOMFLE`: seek `0,0,0`, helper RVA `0x22E040` освобождает table и обнуляет `+0x18`, затем тот же `DoLoadData`.

`Read@eCArchiveFile(bCString)` RVA `0x2A7600`:

- если `this+0x18 == 0`, вызывает `Read@bCIStream(bCString)` RVA `0xB730`: U16 length + bytes. Это raw `.secdat`;
- если table есть, читает U16 index, сверяет с count в `table+4`, копирует `table[index]`. Это wrapped `.secdat`.

`operator>>(bCIStream, bCString)` RVA `0x5B8F0` вызывает virtual `Read(bCString)`. `DoLoadData@gCSector` читает имена именно этим оператором. Wrapped U16 `0` на CPT поэтому становится `CPT_Quest_NPC_01`, а не пустой length-prefixed строкой.

`bCPOStream::Read(bCString)` RVA `0x57DA0` тоже умеет индекс, но `LoadData` сектора передаёт `eCArchiveFile`, не `bCPOStream`.

## 4. Порядок чтения списка

`DoLoadData@gCSector` RVA `0x193C40`:

1. читает U16 version;
2. читает I32 `lrentdatCount`;
3. читает I32 `nodeCount`;
4. цикл `lrentdatCount`: `bCString` + `ImportDynamicLayer` RVA `0x1931D0`;
5. цикл `nodeCount`: `bCString` + обычно `ImportGeometryLayer` RVA `0x193690`.

Имена идут в файловом порядке: сначала все lrent stems, затем все node stems. Это совпадает с `SecDat.Read`.

`ImportDynamicLayer(bCString)` дописывает `.lrent` из `0x103F3C3C` и открывает этот archive.  
`ImportGeometryLayer(bCString)` дописывает `.lrgeo` из `0x103F3C8C`.  
Data file геометрии остаётся `.lrgeodat`. `.node` не является `GetDataFileExt` слоя геометрии.

`ImportDynamicLayer(eCArchiveFile)` RVA `0x193290` после Load вызывает `InsertDynamicLayer` RVA `0x193480`.  
`ImportGeometryLayer(eCArchiveFile)` RVA `0x193750` вызывает `InsertGeometryLayer` RVA `0x193950`.

`InsertDynamicLayer` добавляет в массив `this+0x28` / count `this+0x2C`.  
`InsertGeometryLayer` добавляет в массив `this+0x1C` / count `this+0x20`.  
Helper append RVA `0x18FBC0` увеличивает count и пишет новый элемент в конец. Повторный stem, уже найденный `Access*Layer`, второй раз не вставляется.

`DoSaveData@gCSector` RVA `0x193FB0` пишет U16 `0x1B`, затем dynamic count, geometry count и имена. Save order совпадает с load loops.

## 5. OnActivate

`OnActivate@gCSector` RVA `0x194190` при `ms_bEnableLayerActivation` image byte `0x3D85FC == 1`:

1. обходит dynamic layers `0 .. this+0x2C` по массиву `this+0x28`;
2. затем geometry layers `0 .. this+0x20` по массиву `this+0x1C`.

Обход идёт по индексу вставки. Geometry layer с `[layer+0x48] == 1` пропускается, порядок остальных не переставляется.

## 6. Исключения SysDyn

Static ctor RVA `0x219900` пишет `SysDyn` в `ms_strDynamicEntitySector` `0x103F7F28`.

Если имя сектора содержит `SysDyn`:

- после списка lrent `DoLoadData` может сбросить side-массив `this+0x50`;
- при `ms_bStaticLayerSpeedUp` image byte `0x3D85FD == 1` и lowercased stem содержит `_cstat`, geometry import не вызывается: строится `stem + .lrgeodat`, файл открывается и читается как accessor property-object в side-массив;
- после всех listed stems создаётся GUID и `InsertNewDynamicLayer` с форматом `%s_%s`.

Обычные секторы этого пути не берут. Listed stems всё равно читаются в порядке `.secdat`. CStat speedup меняет способ загрузки geometry stem, не порядок чтения списка.

Image bytes: `ms_bEnableLayerActivation=01`, `ms_bStaticLayerSpeedUp=01`. Меняет ли процесс эти байты после старта, этот проход не измерял.

## 7. Контрольные файлы

| Файл | Size | SHA-256 | Runtime names |
|---|---:|---|---|
| `CPT_Quest_NPC_01.secdat` | 53 | `B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A` | wrapped index `0` → `CPT_Quest_NPC_01`; node пуст |
| `G3_World_Lowpoly_01_Levelmesh_01.secdat` | 147 | `2562D9E13440A5A5F636585710BA4135989B6A631CF6E2F3DA614179936225D1` | indices `0,1,2` → lrent `..._Levelmesh_01`, node `..._Spat`, `G3_World_Lowpoly_Landscape_01_SpG` |
| `G3_Myrtana_01_Faring_VFX.secdat` | 67 | `7725032BE4FD0BAE4EC93217D2847B9D5A7368BFCB4AFD1F96E0523F10698920` | raw lrent `G3_Myrtana_01_Faring_VFX`, node `G3_Myrtana_01_Faring_VFX_Spat` |
| editor/live StartUp SysDyn `.secdat` | 57 | `B98864011E439C85B7CD3167055A8B727EB1320D759085A063564F1451F726D1` | raw, byte-identical, lrent = sector stem, node пуст |

CPT bytes: `GENOMFLE`, tableOff `26`, inner `1B 00`, counts `1` / `0`, index `00 00`, затем `DEADBEEF` и одна строка таблицы.

Lowpoly inner после GENOMFLE: `1b000100000002000000000001000200`.

Live `D:\Gothic 3\Data\Projects_compiled` сейчас содержит 3 `.secdat`: raw StartUp SysDyn, wrapped `G3_World_01` SysDyn size 131 (`lrent` + один node того же stem), wrapped `testLevel01` size 63. Editor corpus остаётся 297 файлов. Live SysDyn `G3_World_01` не совпадает с editor size 83608; это различие копий, не порядок чтения.

## 8. Что доказано

- Сектор грузит список из `.secdat`.
- Wrapped индексы резолвятся через table pointer `eCArchiveFile+0x18`.
- Raw имена читаются как length-prefixed, потому что table pointer остаётся `0`.
- Dynamic stems импортируются раньше geometry stems, каждый список в файловом порядке.
- Insert добавляет слой в конец своего массива.
- `OnActivate` обходит dynamic массив, затем geometry массив.
- Игра принимает и wrapped, и raw `.secdat` одним `DoLoadData`.

## 9. Что не доказано

- Playtest загрузки CPT / Lowpoly / Faring / StartUp.
- Успешная загрузка каждого из 2177 editor SysDyn `*_CStat` stems.
- Меняет ли процесс `ms_bStaticLayerSpeedUp` после старта.
- Полный смысл `[geometryLayer+0x48] == 1`.
- Live `G3_World_01` SysDyn `.secdat` 131 байт против editor 83608.

## 10. Tests

Harness проверяет `SecDat.Read` контролей CPT / Lowpoly / Faring / StartUp, wrapped индексы, live StartUp identity и retail bytes `LoadData` / `Read@eCArchiveFile` / `DoLoadData@gCSector` / `Import*Layer` / `OnActivate` / `SysDyn`.
