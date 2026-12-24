# NODE 0x38 / 0x48 — format passport

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус структуры:** B на семи локальных файлах. Bounded reader `UnwrappedNode3848File.Read` после `f6277ac` воспроизводит корпус. Статус A не ставится: нет независимого runtime load и нет writer.  
**Правило:** раскладка измерена по исходным байтам. Эти файлы не подгонялись под reader `0x1E` или `0x53`. Существующие readers не менялись. Интеграция в редактор не создавалась.

Связанные документы: [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md), [NODE_3848_UNKNOWN.md](NODE_3848_UNKNOWN.md), [NODE_UNWRAPPED_GAP.md](NODE_UNWRAPPED_GAP.md), [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md), [README.md](README.md).

## 1. Scope

Семь loose `.node` без `GENOMFLE` и без `DEADBEEF`:

- version `0x38`: 2 файла
- version `0x48`: 5 файлов

Это отдельное семейство. `UnwrappedNodeFile.Read` принимает только `0x1E`. `WorldFile.Open` требует `GENOMFLE` и version `0x53`.

Полный список, hashes и контрольные количества — в [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md). Все 7 файлов прочитаны до EOF, leftover 0.

## 2. Retail DLL

| Файл | Size | SHA-256 |
|---|---:|---|
| `D:\Gothic 3\Engine.dll` | 6901760 | `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C` |
| `D:\Gothic 3\SharedBase.dll` | 937984 | `3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4` |
| `D:\Gothic 3\Game.dll` | 4640768 | `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` |

`ReadNodes@eCGeometrySpatialContext` RVA `0x21C080` после отсутствия `GENOMFLE` читает U16 version:

- version `< 0x38` → `ReadNodesOld` RVA `0x21B9C0`
- version `< 0x53` → `ReadNodesV56` RVA `0x21BC30`
- иначе → `ReadNodesV83` RVA `0x21BE70`

Сравнение `66 3d 38 00` стоит на `0x21C366`. Значит `0x38` и `0x48` retail направляет в `ReadNodesV56`.

`ReadNodesV56` вызывает `bCPOStream::ReadFile`. `ReadFile` живёт в `SharedBase.dll` RVA `0x57B50`, не в Engine.dll. После U16 version `== 1` он читает I32 size на `0x57BE1` (`6A 04`).

Unwrapped `0x38` / `0x48` этому кадру не соответствуют. После version они хранят U16 1, U8 1 и I32 Offset5, а не payload size. Даже когда I32 на offset 4 помещается в файл, дальше идёт не I32 entityCount. Успешная runtime-загрузка этих семи файлов не доказана. Подробности — в [../worldgraph/UNWRAPPED_RUNTIME.md](../worldgraph/UNWRAPPED_RUNTIME.md).

## 3. Заголовок файла

Одинаков для `0x38` и `0x48`.

| Порядок | Size | Поле | Контроль Faring VFX | Status |
|---|---:|---|---|---|
| U16 | 2 | version | `0x38` | B |
| U16 | 2 | 1 | 1 | B для значения |
| U8 | 1 | 1 | 1 | B для значения; смысл R |
| I32 | 4 | Offset5 | 1 | B |
| lp | 2+n | имя | `Root` | B |
| … | … | optional string table | нет | B |
| I32 | 4 | remaining | 311 | B |
| I32 | 4 | walkedCount | 1 | B |
| U16 | 2 | 0 | 0 | B для значения |

Инварианты на всех 7 файлах:

- Offset5 = `tableSize + 1`. Если таблицы нет, Offset5 = 1.
- Если I32 на текущей позиции равен `fileSize - pos - 4`, таблицы нет.
- Иначе идут length-prefixed строки, пока следующий I32 не станет remaining.
- remaining равен числу байт после поля remaining.
- walkedCount равен фактически прочитанному числу сущностей.
- Первая сущность во всех семи файлах имеет пустое имя. Header lp `Root` не является именем entity 0.

Контроль Faring VFX: size 330, table 0, remaining на offset 15, entity 0 на offset 25, GUID на offset 32.

## 4. String table и индексы

Пять файлов имеют таблицу. Два Spat-файла таблицы не имеют и хранят length-prefixed имена.

Индексы 1-based. Index 0 читается как пустое имя.

На Landscape_02 stored `table[0] = 'G3_Myrtana_Landscape_02_0'`. Entity 0 всё равно использует index 0 и получает пустое имя. Nested second name первой collision shape использует index 1 и получает `table[0]`.

После nested parse и учёта mesh index неиспользованных table entries на всех пяти table-файлах 0.

Двухбайтовый payload `bCMeshResourceString` на table-файлах тоже является индексом. Это измерено по расходу таблицы, семантика пути ресурса отдельно не закрыта.

## 5. Entity

### 5.1 Version `0x38`

Контроль Faring VFX Root / Nordmar Root.

| Порядок | Size | Поле | Контроль VFX | Status |
|---|---:|---|---|---|
| U16 | 2 | spatial `0x22` | `0x22` | B |
| U8 | 1 | 0 | 0 | B для значения |
| U16 | 2 | inner `0x3B` | `0x3B` | B |
| U16 | 2 | 1 | 1 | B для значения |
| 16 | 16 | GUID | `F50AC1B55466F0429B53A85E8A006858` | B |
| 4 | 4 | хвост после GUID | `3A 40 03 00` | R |
| 8 | 8 | flags | `01 01 00 01 00 00 01 01` | B для значения |
| U8 | 1 | 0 | 0 | R |
| F32 | 4 | 1.0 | 1.0 | B для значения |
| 6 | 6 | pad | `00 00 00 00 00 00` | B для размера |
| name | 2 или lp | index / lp name | пустое lp | B |
| 64 | 64 | world matrix | identity | B |
| 64 | 64 | local matrix | identity | B |
| 104 | 104 | bounds | | B для размера |
| F32, U8, F32 | 9 | trailer | 1.0, 0, 1.0 | B для значений |
| I32 | 4 | extra | -1 | B для значения; смысл R |
| I32 | 4 | classCount | 0 | B |

VFX: entity start 25, matrix 73, classCount 318.

### 5.2 Version `0x48`

Контроль MoraSul Root / Vangard Root.

| Порядок | Size | Поле | Контроль MoraSul | Status |
|---|---:|---|---|---|
| U16 | 2 | spatial `0x23` | `0x23` | B |
| U8 | 1 | 0 | 0 | B для значения |
| 84 | 84 | visual | | B для размера; семантика частичная |
| U16 | 2 | inner `0x3F` | `0x3F` | B |
| U16 | 2 | 1 | 1 | B для значения |
| 16 | 16 | GUID | `01933E10FF7DFC458FF3F3C613F09B97` | B |
| 4 | 4 | хвост после GUID | `00 00 00 00` | R |
| 8 | 8 | flags | `01 01 00 01 00 01 01 00` | B для значения |
| F32 | 4 | 1.0, без промежуточного U8 | 1.0 | B для значения |
| 6 | 6 | pad | `00 00 00 00 00 00` | B для размера |
| name | 2 или lp | index / lp name | пустое lp | B |
| 64+64 | 128 | world/local matrix | identity | B |
| 104 | 104 | bounds | | B для размера |
| F32, U8, F32 | 9 | trailer | 1.0, 0, 1.0 | B для значений |
| I32 | 4 | extra | -1 | B для значения; смысл R |
| F32 | 4 | 1.0 | 1.0 | B для значения; смысл R |
| U16 | 2 | 0 | 0 | B для значения; смысл R |
| I32 | 4 | classCount | 0 | B |

MoraSul: entity start 25, visual 28, inner 112, GUID 116, name 154, matrix 156, classCount 407.

На Water Depth pad равен `00 00 00 01 00` у 36 именованных depth entities. Root и helper остаются с нулевым pad. Формулировка «6 нулей» для всего корпуса неверна.

На всех 7 файлах extra сущности равен -1. На всех 286 сущностях Landscape_02 world и local matrices identity.

Между сущностями U16 0 читается только если следующая запись начинается с spatial `0x22` / `0x23`.

## 6. Property Set

Внешний class record одинаков для `0x38` и `0x48`. Имена — index или lp, как у entity.

| Порядок | Поле | Контроль Nordmar visual | Status |
|---|---|---|---|
| U16 | class version | 50 | B для значения |
| I32 | class id | 140 | R |
| name | class name | `eCVisualMeshStatic_PS` | B |
| 6 | marker `01 00 01 01 00 01` | совпал на всех 827 классах | B |
| name | second name, равен первому | совпал на всех 827 | B |
| 5 | marker `01 00 00 01 00` | совпал на всех 827 | B |
| U16 | body version | 1 | B для значения |
| I32 | bodySize | 121 | B |
| body | … | | B |
| U32 | `DEADC0DE` | | B |

Body:

| Порядок | Поле | Status |
|---|---|---|
| name | inner name, равен class name | B |
| 20 | opaque unique bytes | R |
| U16 | flags `0x1E` | B для значения |
| I32 | propertyCount | B |
| properties | name, type, U16 flags `0x1E`, I32 size, payload | B |
| remainder | opaque tail | R |

Контроль Nordmar entity 2:

- visual start 2054, body 121, tail 7
- collision start 2206, body 579, tail 502
- illuminated start 2816, body 265, tail 150

Visual tail на этом корпусе всегда 7 байт `32 00 01 00 02 00 01`.

## 7. Nested collision

Хвост `eCCollisionShape_PS` содержит вложенный контейнер форм. Это измерено, не кандидат.

Контейнер:

| Порядок | Поле | Nordmar | `0x48` | Status |
|---|---|---|---|---|
| U16 | version, равна outer collision class version | 41 / `0x29` | 63 / `0x3F` | B |
| I32 | shapeCount | 2 | 1 / 6 / … | B |
| shapes | … | | | B |
| leftover | I32 0 на `0x38`; 0 байт на `0x48` | `00 00 00 00` | пусто | B для размера |

Вложенная форма не имеет class version, class id и `DEADC0DE`.

| Порядок | Поле | Контроль Nordmar shape 0 | Status |
|---|---|---|---|
| 6 | marker `01 00 01 01 00 01` | | B |
| name | `eCCollisionShape` | | B |
| name | second name | пусто; на L02 `G3_Myrtana_Landscape_02_0` | B |
| 5 | marker `00 01 00 01 00` | | B |
| I32 | bodySize | | B |
| name | inner `eCCollisionShape` | | B |
| 16 | GUID | `C04806168449FF4F9E101D7F2541977A` | B |
| 4 | хвост | `14 0A 0D 00` | R |
| U16 | flags `0x1E` | | B для значения |
| I32 | propertyCount | 13 | B |
| properties | как у внешнего Property Set | | B |
| remainder | opaque | 32 байта | B для размера |

`0x38` nested properties, 13 штук: `ShapeType`, `Group`, `Material`, `UpdateFromPS`, `IgnoredByTraceRay`, `DisableCollision`, `DisableResponse`, `TriggersOnTouch`, `TriggersOnUntouch`, `TriggersOnIntersect`, `SkinWidth`, `IsLazyGenerated`, `FileVersion`.

`0x48` nested properties, 15 штук: `ShapeType`, `Group`, `Material`, `ShapeAABBAdaptMode`, `IgnoredByTraceRay`, `EnableCCD`, `OverrideEntityAABB`, `DisableCollision`, `DisableResponse`, `TriggersOnTouch`, `TriggersOnUntouch`, `TriggersOnIntersect`, `SkinWidth`, `IsLazyGenerated`, `FileVersion`.

`FileVersion` на всех 875 формах — `short` size 2.

Opaque remainder начинается с U16, затем U16 mesh index. Mesh index 1-based и на всех 875 формах указывает на `.xnvmsh`.

Дальше два U16, затем 6 конечных float. На `0x48` после них 12 нулей. Opaque size: `0x38` 32 байта, `0x48` 44 байта.

Первый opaque U16 равен nested `FileVersion` на Nordmar (39) и Landscape_02 (66). На Vangard / watertest / Depth он равен 74, а `FileVersion` равен 66 или 0.

Второй из двух U16 после mesh index на всех 875 формах равен 1. Первый меняется: на Landscape_02 есть значения 0..15; на остальных контролях первой формы он 0.

## 8. Links и иерархия

После последней сущности идут пары I32 parent/child до `-1 -1`. Индексы — ordinal сущностей файла.

На всех 7 файлах leftover 0, один root, duplicate GUID нет.

Контроль Nordmar: links `0→1`, `1→2`. Landscape_02: 285 links, root 0 имеет детей `1..`. Water Depth: 37 links.

## 9. Отличие от `0x1E` и `0x53`

- Нет `GENOMFLE`, нет `DEADBEEF`, version не `0x1E` и не `0x53`.
- `0x1E` не имеет string table и хранит I32 entityCount сразу после version.
- `0x53` идёт через `WorldFile` / `ReadNodesV83`.
- Nested collision `0x38`/`0x48` нельзя читать схемой внешнего class record: нет version, id и `DEADC0DE`.
- `0x48` entity имеет 84-byte visual и extra F32/U16 перед classCount. `0x38` этого не имеет.

## 10. Tests

Первый проход паспорта выполнялся без reader. После `f6277ac` / `de43c2c` bounded reader `UnwrappedNode3848File.Read` читает все семь файлов до EOF и воспроизводит контрольные количества [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md). Повторная независимая проверка: [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §8.

`WorldFile.Open` по-прежнему отвергает эти файлы (`need GENOMFLE`). Nested collision tails reader оставляет opaque. Runtime `ReadNodesV56` parity, writer и интеграция в Sector Data не доказаны.

## 11. DEC-22 addendum (2026-12-24)

Dated evidence only. Sections 1–10 are unchanged.

Retail and editor `ReadNodes` both dispatch unwrapped version `< 0x38` to `ReadNodesOld`, `< 0x53` to `ReadNodesV56`, else `ReadNodesV83`. `ReadNodesV56` uses `bCPOStream::ReadFile` (U16 `== 1`, then I32 size). The seven unwrapped samples do not store that envelope. Details: [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §9.

Native `Write@eCCollisionShape_PS` emits version `0x3F`. Native `Write@eCCollisionShape` emits version `0x4A`. Unwrapped nested `0x38` container version is `0x29`; nested shapes have no `0x4A` class version. Writer parity remains unproven. Reader integration and `0x53` writer changes were not made.

## 12. DEC-25 addendum (2026-12-24)

Dated evidence only. Sections 1–11 are unchanged.

Open / `ReadNodes` seek to 0 and consume U16 version. `ReadNodesV56` then calls `ReadFile` at file offset 2. U16@2 `== 1` passes on Faring VFX Spat, Nordmar ADD and Landscape_02. Remaining mismatch: I32@4 = Offset5 * 256 + 1 and payload `00` + lp `Root`. `UnwrappedNode3848File` models the on-disk unwrapped file. Runtime load and writer remain unproven. Details: [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §10.

## 13. DEC-28 addendum (2026-12-25)

Dated evidence only. Sections 1–12 are unchanged.

I32@4 = Offset5 * 256 + 1 because `ReadFile` at offset 2 reads an I32 that overlaps U8 `1` at offset 4 with Offset5 at offset 5. Payload I32 count is `1375732736`. No other runtime NODE `0x38` / `0x48` reader was found. The seven files are shipped in `Projects_compiled.pak33`. Runtime load was not captured. Details: [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §11.
