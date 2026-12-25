# XACT / XMOT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.xact` / `.xmot`. 2026-12-26 закрыт Diego head FileInfo gap: `XactParser` и `XactActor` читают section 16 по фактическим строкам. Статус A не ставится.  
**Reader эталона:** `XactParser.Parse` читает геометрию FXA. `XactActor.Read` читает actor version `54`, кости и mesh. `XmotParser.Parse` читает GENOMFLE motion с `LMA`.  
**Правило:** playback не трогался. Содержимое игровых файлов в git не копировалось. Evidence фикса: [DIEGO_HEAD_FILEINFO.md](DIEGO_HEAD_FILEINFO.md).

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md).

## 1. Scope и варианты

`.xact` — compiled actor класса `eCResourceAnimationActor_PS`. Внутри `gena` version `4` и `FXA ` version `1.1`.  
`.xmot` — compiled motion класса `eCResourceAnimationMotion_PS`. Внутри `LMA ` version `1.1`.

Оба расширения на локальном корпусе всегда начинаются с `GENOMFLE`. Это не property-object `.xcmsh`: на offset 14 стоит U16 resource version `54` у `.xact` и `5` у `.xmot`.

Локальный поиск 2026-12-23:

| Корень | `.xact` | `.xmot` |
|---|---:|---:|
| `D:\Data\Data\_compiledAnimation` | 387 | 5937 |
| `D:\Data` вне этой папки | 0 | 0 |
| `D:\Gothic 3` loose | 0 | 0 |
| `D:\GWE` | 0 | 0 |
| `D:\Gothic 3\Data\_compiledAnimation.pak` | 387 | 5937 |

`D:\Gothic 3\Data\_compiledAnimation` нет. `_compiledAnimation.p00` / `.cpt` нет. Папка loose плоская: 6324 файла, без подкаталогов.

Все 387 `.xact` и 5937 `.xmot`: wrap `1`, `DEADBEEF` на `tableOff`, flag `1`, таблица до EOF. U32 на offset 16 равен `0` на всём корпусе.

| Корпус | Count | Size min / median / max | Unique SHA-256 |
|---|---:|---|---:|
| `.xact` | 387 | 1932 / 215634 / 1099375 | 386 |
| `.xmot` | 5937 | 635 / 19381 / 381253 | 5828 |

Одинаковая пара `.xact`: `G3_Head_Hero_Myrtana_06.xact` и `G3_Head_Hero_Myrtana_Animated_06.xact`, 172309 байт, SHA `65F0AEAD4E1231092BC3DE0DC06F0707606B6770196585903CD2D16C9E214054`. У `.xmot` 69 групп одинаковых hash; самая большая 12 файлов SHA `3E29507CD5F62F0EF7DC955E29EDA597468141B9CABEF90FE00F1E457CC37718`.

Варианты `.xact`:

| Вариант | Count | Признак |
|---|---:|---|
| обычный actor | 381 | `gena` на offset 68, `FXA ` на 78, в FXA есть mesh |
| skeleton без mesh | 4 | `G3_Fat/Hero/Orc/Slave_Skeleton.xact`, count на offset 60 = `4`, `gena` на 188 |
| `G3_Fish_Body_01.xact` | 1 | пустая таблица, mesh нет, 12 nodes |
| Diego heads | 2 | section 16 declared size короткий; после FileInfo walk оба файла дают mesh |

Варианты `.xmot`: 4632 файла с пустой таблицей и `LMA ` на offset 50; 1305 файлов с effect records. Effect count 0..9. Имена эффектов лежат в таблице строк; один индекс может повторяться.

Даты loose: `.xact` в основном 2010-05-25 ×345; `.xmot` 2010-05-25 ×5757 и 2010-04-22 ×179.

## 2. Источники знаний

- `XactParser`: минимальный FXA mesh reader; строки FXA читаются как int32 length
- `XactActor.Read`: actor version `54`, bounds, extra records, nodes/mesh/materials
- `XactGeometryParser`: отдельный путь `XAC`, на текущем `.xact` корпусе не эталон
- `XmotParser.ParseG3`: version `5`, effects как table strings, `LMA ` 1.1
- `docs/re/DEC-00R.md`: `.xact` / `.xmot` уже имели readers; playback пользователь просил не трогать
- retail/editor `Engine.dll`: `.xact`, `.xmot`, `eCResourceAnimationActor_PS`, `eCResourceAnimationMotion_PS`, `ResourcePriority`
- retail/editor `Game.dll`: `_compiledAnimation`, `eCResourceAnimationMotion_PS`
- retail/editor `Importer.dll`: оба class name; ASCII `.xact` / `.xmot` в этом проходе не найдены
- `D:\Data\Data\Genome.exe`: UTF-16 `.xact` / `.xmot`, ASCII `.xmot`, оба class name
- `Genome.pdb`: оба class name, `ResourcePriority`
- retail/editor `SharedBase.dll`: этих строк нет
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. Строки `eCResourceAnimationActor_PS::Read` / `eCResourceAnimationMotion_PS::Read` в этом проходе не найдены.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `_compiledAnimation/G3_Alligator_Body_01.xact` | 866571 | `BA13D83801CC549F0BCEC26C4E468076A7B2A88B55884A9611603F33A6A76220` | tableOff 866498, 2 materials |
| `_compiledAnimation/G3_Hero_Body_SlavePants.xact` | 429595 | `23A1BD3EE4D1E6757756EAF8BF613CE8625CC419F3E95B4E0F0D0542A42DEA07` | 1 UV channel в прежних заметках |
| `_compiledAnimation/G3_Hero_Body_NrdWarrior.xact` | 577671 | `A2FF77EC73D14A58A23866A55D2655F1439AC6EDF8BD780148A1F96F28060812` | 2 UV channel в прежних заметках |
| `_compiledAnimation/G3_Fat_Head_Head01.xact` | 522935 | `F4EB8968BD89BD2171249C114B2B3318C1C970CA67ECDF004B4B4D7970C6FB5A` | Face/Hair/Eye |
| `_compiledAnimation/G3_Orc_Body_Boss.xact` | 601548 | `C9231F2A80E799A5DA67B42BBA4786CFF4C090C4C8D72E34DDD9100FF8359EE0` | 1 UV channel в прежних заметках |
| `_compiledAnimation/G3_Fish_Body_01.xact` | 1932 | `0D0B65283DF8E2240848F359259D3E0F32DEDAB4708B6AECC13E1D3BE07FE9E4` | пустая таблица, без mesh |
| `_compiledAnimation/G3_Hero_Skeleton.xact` | 22429 | `4D4F9BD9B2634D713BC0F2B81ABF6BD0FBC3F8447FEA25406E3472FC3FA1E0F3` | 4 extra records, без mesh |
| `_compiledAnimation/G3_Head_Hero_Diego_01.xact` | 337784 | `1509F2D77D126D5D956004EF2207326A8FB768D9A2C805C46BE32F0263F19C80` | FileInfo declared end 224, parsed end 248; после фикса parser 2 submesh |
| `_compiledAnimation/G3_Head_Hero_Myrtana_06.xact` | 172309 | `65F0AEAD4E1231092BC3DE0DC06F0707606B6770196585903CD2D16C9E214054` | байт-в-байт как Animated_06 |
| `_compiledAnimation/Alligator_LieDead_None_None_P0_Ambient_Loop_N_Fwd_00_%_00_P0_0.xmot` | 11644 | `2F010E02E9650F749D53312E9D1E04832874E1420E88507B737A4889B242A3B3` | пустая таблица, LMA на 50 |
| `_compiledAnimation/Alligator_Stand_None_Fist_P0_Attack_Hit_N_Fwd_00_%_00_P0_150_L.xmot` | 20621 | `62F341E04B1BAC9DDB3FC2C92A155195BE1E853311ADA8132B0F7ABE4D3B8F28` | 3 effect records, 2 table names |

`_compiledAnimation.pak` 153211667 байт, SHA `3F08357946FDD9932B5BF99AA8EF7ADE9A4F24E030356F1415A4A297A1019281`. Контроли внутри pak совпали с loose.

## 4. Структура блоков

Все многобайтные поля little-endian.

### 4.1 `.xact`

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 8 | bytes | `GENOMFLE` | B |
| 8 | 2 | U16 | wrapper version `1` | B |
| 10 | 4 | I32 | tableOff | B |
| 14 | 2 | U16 | resource version `54` | B на 387/387 |
| 16 | 4 | U32 | `0` | B на 387/387 |
| 20 | 4 | bytes | поле, которое `XactActor` читает как `Priority` float | R: ни одного `00000000`; часто фрагмент пути |
| 24 | 8 | I64 | native file time | B как поле reader |
| 32 | 4 | I32 | native file size | B как поле reader; не равен размеру `.xact` |
| 36 | 24 | float3+float3 | bounds, которые читает `XactActor` | R: на 387/387 байты `FF FF 7F 7F` ×3 затем `FF FF FF 7F` ×3 |
| 60 | 4 | U32 | extra record count `0` ×383 / `4` ×4 | B |
| 64 | 30*n | records | U16 table index + float + 2×float3 | B на 4 skeleton; смысл U |
| после records | 4 | U32 | `0` ×325, `1` ×10, `2` ×52 | R |
| далее | 10 | bytes | `gena` + U16 `4` + U32 size | B |
| далее | … | FXA | `FXA ` + version `01 01` + chunks | B контейнер; payload частично читают readers |
| после FXA до tableOff | … | bytes | хвост | R |
| tableOff | … | table | material / bone names | B |

На 383 файлах `gena` стоит на offset 68, `FXA ` на 78. На 4 skeleton `gena` на 188, `FXA ` на 198. Extra records skeleton: индексы `0..3`, имена из таблицы (`*_Head_Neck_1/2/3`, `*_Head_Head_1`). Смысл float и двух float3 остаётся U.

`Priority` нельзя считать доказанным float: на Alligator байты `41 00 00 00`, на Fat_Head `othi`. `XactActor` всё равно кладёт эти 4 байта в `Priority`.

FXA size на offset `gena+6` задаёт конец FXA. На всех 387 файлах после FXA до `tableOff` остаётся ненулевой хвост, min 9 байт. Этот хвост на первом проходе RAW. Секции FXA, которые видит текущий walker: `16`, node `0`, mesh `3`, skin `4`, material `6`, texmap `7`, плюс `8`/`9`. Mesh/skin отсутствуют на 7 файлах: 4 skeleton, Fish, 2 Diego.

Таблица `.xact`: 818 строк с суффиксом `.xshmat`, 16 bone names на 4 skeleton, 1 пустая таблица Fish. 805 `.xshmat` имён находятся в `D:\Data\Data\_compiledMaterial`; 13 ссылок / 8 уникальных имён отсутствуют, в основном `GFG_*`.

### 4.2 `.xmot`

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 14 | header | `GENOMFLE` wrap `1` tableOff | B |
| 14 | 2 | U16 | resource version `5` | B на 5937/5937 |
| 16 | 4 | U32 | `0` | B |
| 20 | 4 | bytes | поле, которое `XmotParser` читает как priority float | R: `00000000` на 561/5937; иначе часто ASCII-фрагмент |
| 24 | 8 | I64 | native file time | B как поле reader |
| 32 | 4 | I32 | native file size | B как поле reader; на корпусе больше размера `.xmot` |
| 36 | 8 | I64 | second file time | B: равно первому на 4632 файлах без effects |
| 44 | 2 | U16 | effect count | B |
| 46 | 4*n | records | U16 frame + U16 table index | B |
| далее | 4 | I32 | LMA size | B: `LMA + size == tableOff` на 5937/5937 |
| далее | … | LMA | `LMA ` + `01 01` + flag `0` + chunks | B контейнер; ключи читает `XmotParser` |
| tableOff | … | table | пусто или effect names | B |

На контроле Alligator LieDead: version `5`, LMA на 50, 80 joints, duration `0.4`. Effect walk `pos+4 == LMA` на 5937/5937. Индексы effects попадают в таблицу на всех 2969 записях.

Native size `.xmot` больше файла на всех 5937; смысл этого поля остаётся R.

## 5. String tables и remapping

`.xact` таблица не хранит имя класса. Строки — `.xshmat` или bone names skeleton.  
`.xmot` таблица пустая либо хранит имена effects. Индекс в effect record указывает в эту таблицу.

## 6. References / GUID

Отдельного GUID в измеренном header нет. Связь actor leaf → `.xmot` в этом проходе по `.node` не пересчитывалась. Имена `.xmot` начинаются с species prefix: `Hero` 2753, `Orc` 927, `Slave` 204, `Fat` 182.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| GENOMFLE / table | B | 387+5937 |
| `.xact` version 54 / `.xmot` version 5 | B | весь корпус |
| `gena` 4 + `FXA ` 1.1 | B | 387/387 |
| `LMA ` 1.1 flag 0 | B | 5937/5937 |
| Priority bytes | R | reader читает float, корпус часто не 0.0 |
| bounds bytes `.xact` | R | одинаковый шаблон на 387 |
| extra records skeleton | B layout / U смысл | 4 файла |
| FXA tail после chunk | R | 387/387 |
| native size | R | не равен размеру compiled файла |
| Diego FXA walk | B | section 16 FileInfo; два Diego heads имеют короткий declared size |

## 8. Текущий reader

`XactParser.Parse` на 387 loose `.xact` после FileInfo walk: Success 387, Failure 0. Сумма submesh 820, vertices 937802. Нулевая геометрия остаётся у Fish и 4 skeleton.

`XactActor.Read`: Success 387, Failure 0. Nodes 39283, meshes 383. До фикса Diego heads давали пустой parser и `seek out of range`.

Контроли `XactParser`: Alligator 2/9525/16512; SlavePants 1/3946/6410; NrdWarrior 1/6135/9408; Fat_Head 3/967/859; Orc Boss 1/7776/10194; Myrtana_06 3/1738/3214.

`XmotParser.Parse` на 5937 loose `.xmot`: Success 5937, Failure 0. Joints 374764. Duration min 0, max 21.

`WorldFile.Open`:

- Alligator `.xact`: `node version not supported: 0x36`
- Alligator LieDead `.xmot`: `node version not supported: 0x5`

`WorldFile.Open` читает `.lrentdat` / `.node`, не actor/motion.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок. Парсеры не менялись.

## 9. Pak

`_compiledAnimation.pak` header `00-00-00-00` + `G3V0`. `G3PakArchive.Read` entries 6324: 387 `.xact` + 5937 `.xmot`. Encryption 0. Compression `2` ×6213, `0` ×111.

Hash против loose `D:\Data\Data\_compiledAnimation`: match 6324, miss 0, diff 0.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.xact` / `.xmot` | 387 / 5937 |
| GENOMFLE wrap 1, table до EOF | 6324/6324 |
| `.xact` version 54, `gena` 4, `FXA ` 1.1 | 387/387 |
| `.xmot` version 5, `LMA ` 1.1 flag 0 | 5937/5937 |
| `XactParser` Success | 387/387 |
| `XactActor.Read` Success | 387/387 |
| `XmotParser` Success | 5937/5937 |
| `_compiledAnimation.pak` hash vs loose | 6324/6324 |
| `WorldFile.Open` Success | 0 |

## 11. Opaque / unknown

- Смысл Priority bytes.
- Смысл bounds template `.xact`.
- Смысл U32 после extra records `.xact`.
- Смысл extra record float / float3 на skeleton.
- Хвост после FXA до таблицы.
- Почему два Diego heads хранят короткий declared size в FXA section 16. Reader теперь идёт по фактическим FileInfo строкам.
- Почему native size не равен размеру compiled файла.
- Полный набор FXA chunk id кроме уже читаемых mesh/material/texmap/node/skin.

## 12. Tests and round-trip

Formats.Tests проверяет Diego heads, контроли и census 387 loose `.xact`. Writer нет. Round-trip не измерялся. Playback не перепроверялся. Evidence: [DIEGO_HEAD_FILEINFO.md](DIEGO_HEAD_FILEINFO.md).

## 13. Open questions

- Какое поле `eCResourceAnimationActor_PS::Read` / `eCResourceAnimationMotion_PS::Read` считает версией.
- Что лежит в хвосте `.xact` после FXA.
- Почему два Diego `.xact` расходятся с текущими readers.
- Нужен ли отдельный reader skeleton `.xact` без mesh.

## 14. История

- 2026-12-23: измерен loose корпус `.xact` / `.xmot`, `_compiledAnimation.pak`, текущие readers; паспорт первого прохода. Парсеры не менялись.
