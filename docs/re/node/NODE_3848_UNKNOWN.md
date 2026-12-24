# NODE 0x38 / 0x48 — неизвестные поля

**Дата:** 2026-12-24  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Правило:** неизвестное значение не подменяется догадкой. Здесь перечислены поля, у которых размер или наблюдаемое значение известны, а смысл нет.

Связанные документы: [NODE_3848_PASSPORT.md](NODE_3848_PASSPORT.md), [NODE_3848_CORPUS.md](NODE_3848_CORPUS.md).

## 1. Заголовок

| Поле | Что измерено | Что неизвестно |
|---|---|---|
| U16 после version | всегда 1 | смысл |
| U8 после него | всегда 1 | смысл |
| I32 Offset5 | `tableSize + 1` | почему `+1`, а не размер таблицы |
| Header lp `Root` | всегда `Root` | зачем отдельное имя, если entity 0 пустой |
| U16 после walkedCount | всегда 0 | смысл |

## 2. Entity

| Поле | Что измерено | Что неизвестно |
|---|---|---|
| spatial `0x22` / `0x23` | стабильно по version | полная семантика version word |
| 4 байта после GUID | разные значения, на части `0x48` нули | смысл хвоста `bCPropertyID` |
| 8-byte flags | `0x38`: `01 01 00 01 00 00 01 01`; `0x48`: `01 01 00 01 00 01 01 00` | смысл отдельных байт |
| U8 перед F32 на `0x38` | всегда 0 | смысл |
| 6-byte pad | нули, кроме 36 Depth entities `00 00 00 01 00` | смысл ненулевого pad |
| 84-byte visual `0x48` | размер совпал на всех `0x48` | внутренняя раскладка visual bound |
| 104-byte bounds | размер совпал | какие 24-byte boxes входят в блок |
| I32 extra | всегда -1 | смысл |
| `0x48` F32 1.0 и U16 0 перед classCount | стабильны | смысл |

## 3. Property Set

| Поле | Что измерено | Что неизвестно |
|---|---|---|
| class version | visual 50; collision 41 на `0x38` и 63 на `0x48`; illuminated 3 / 6 | таблица class versions |
| I32 class id | разные значения, visual Nordmar 140, Vangard 154 | смысл id |
| 20 opaque bytes в body | уникальны на контролях | это не доказанный GUID |
| visual tail 7 байт | всегда `32 00 01 00 02 00 01` | смысл |
| illuminated tail | `0x38` 150 байт, начинается U16 3, 145 нулей, конец 1.0; `0x48` 118 байт, начинается U16 6, затем F32 1.0, 115 нулей | смысл |
| большинство property payloads | size и type name известны | semantic decode, кроме уже измеренных ширин |

## 4. Nested collision

| Поле | Что измерено | Что неизвестно |
|---|---|---|
| nested GUID tail 4 байта | разные значения | смысл |
| nested marker `00 01 00 01 00` | стабилен на 875 формах | отличие от внешнего marker `01 00 00 01 00` |
| opaque first U16 | равен FileVersion на Nordmar и Landscape_02; на Vangard/watertest/Depth равен 74 | почему равенство не общее |
| два U16 после mesh index | второй всегда 1; первый на Landscape_02 меняется 0..15 | смысл пары |
| 6 float после них | все конечные | это AABB, matrix fragment или иное |
| `0x38` leftover I32 0 контейнера | всегда 0 | смысл |
| `0x48` 12 trailing zeros nested opaque | всегда нули | смысл |

Mesh index доказан как 1-based ссылка на `.xnvmsh` в string table. Это не доказывает, что runtime грузит именно этот файл без дополнительных правил.

## 5. Runtime и writer

- Совпадение unwrapped `0x38` / `0x48` с `ReadFile` + `ReadNodesV56` не доказано.
- Writer не доказан.
- Live-копии этих семи файлов в текущем `D:\Gothic 3\Data\Projects_compiled` этим паспортом не подтверждались как загруженные игрой.
- Нет production reader. Нет round-trip.

## 6. Что уже нельзя считать неизвестной структурой

Следующее измерено и не должно снова объявляться gap без нового противоречия:

- file header, Offset5, remaining, walkedCount
- 1-based string table и reserved index 0
- entity layout `0x38` и `0x48`, включая visual 84 и extra `0x48`
- внешний class record до `DEADC0DE`
- nested collision container и nested shape без `DEADC0DE`
- EOF leftover 0 на всех семи файлах
- контрольные количества корпуса

## 7. DEC-22 addendum (2026-12-24)

Runtime `ReadFile` / `ReadNodesV56` framing and native collision writer versions are now measured against the unwrapped samples. See [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §9. The mismatch is evidence, not a newly guessed field. Nested writer layout after the measured container/shape prefix remains U. Previous unknown rows are unchanged.

## 8. DEC-25 addendum (2026-12-24)

The DEC-22 `ReadFile` mismatch is now measured against the actual stream boundary: after U16 version, `ReadFile` sees offset 2. See [NODE_3848_READER_VERIFY.md](NODE_3848_READER_VERIFY.md) §10. Successful runtime load of the seven unwrapped files remains U. Previous unknown rows are unchanged.
