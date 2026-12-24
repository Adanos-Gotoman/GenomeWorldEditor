# XSHMAT — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.xshmat`. Известный `XshmatParser` заново не разбирался. Статус A не ставится: нет test project.  
**Reader эталона:** `XshmatParser.Parse` читает `eCResourceShaderMaterial_PS` и собирает пути текстур. `VertexBlendGraph.Read` принимает только `eCShaderDefault` с `BlendMode` dword `0`.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: контейнер [../genomfle/README.md](../genomfle/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), visual mesh [../xcmsh/README.md](../xcmsh/README.md), shader source [../fx/README.md](../fx/README.md), loose TGA [../tga/README.md](../tga/README.md), ShaderCache list [../shadercache/README.md](../shadercache/README.md).

## 1. Scope и варианты

`.xshmat` — compiled shader material класса `eCResourceShaderMaterial_PS`. После resource tail лежит вложенный shader object и граф color/texcoord nodes. Пути текстур хранятся как `.tga` / `.dds` / `.ximg`.

Локальный поиск 2026-12-23:

| Корень | `.xshmat` |
|---|---:|
| `D:\Data\Data\_compiledMaterial` | 1150 |
| `D:\Data` вне этой папки | 0 |
| `D:\Gothic 3` loose | 0 |
| `D:\GWE` | 0 |
| `D:\Gothic 3\Data\_compiledMaterial.pak` | 1150 |

`D:\Gothic 3\Data\_compiledMaterial` нет. `_compiledMaterial.p00` / `.cpt` нет. Папка loose плоская: 1150 `.xshmat` плюс `_ShaderCacheMaterialList.ini`. Loose `.xmat` поиск не нашёл. `.xcmsh` всё ещё ссылается на 136 строк `.xmat`.

Варианты на 1150 loose файлах:

| Вариант | Count | Признак |
|---|---:|---|
| wrapped `GENOMFLE` | 678 | wrap `1`, `DEADBEEF`, таблица до EOF, obj/propSys `83`/`83` |
| unwrapped property-object | 472 | начало `01 00 01 01 00 01 1B 00` |

Unwrapped obj/propSys: `1`/`1` ×395, `82`/`82` ×48, `81`/`81` ×29. Имя объекта есть и совпадает со stem на 395 файлах propSys `1`. На остальных 755 имя пустое.

Размеры: min 934, median 2132, max 4867. Уникальных SHA-256: 1149. Одинаковая пара: `G3_Animation_Monster_Oger_01.xshmat` и `Oger_Body.xshmat`, SHA `02D8FF0D44E9F3DA4E9FE4D45A2D3356BC4286CB0BFCA4CD87057A3B7233A0C9`.

Даты loose: 2010-05-25 ×894; 2024-04-29 ×33; 2024-05-30 ×2. Все 472 unwrapped файла датированы 2010-05-25. Все 35 файлов 2024 года wrapped.

Shader class после resource tail:

| Shader | Count | classVer |
|---|---:|---|
| `eCShaderDefault` | 1013 | `1` ×136, `2` ×877 |
| `eCShaderSkin` | 118 | `2` |
| `eCShaderLeaf` | 12 | `1` |
| `eCShaderWater` | 5 | `3` |
| `eCShaderLightStreaks` | 1 | `1` |
| `eCShaderParticle` | 1 | `3` |

Shader obj/propSys совпадает с материалом на 1150/1150.

## 2. Источники знаний

- `XshmatParser`: GenomeReader object, regex путей текстур, fallback string scan
- `VertexBlendGraph.Read`: только `eCShaderDefault` classVer `1`/`2`, `BlendMode` dword `0`
- `GenomeReader.ReadObject` / `ReadResourceTail`
- `docs/re/DEC-00R.md`: `.xshmat` уже имел reader
- `docs/re/xcmsh/README.md`: mesh material strings в основном `.xshmat`
- retail/editor `Engine.dll`: `.xshmat`, `.xmat`, `eCResourceShaderMaterial_PS`, `eCShaderDefault` / `Skin` / `Leaf` / `Water` / `Particle`, `ImageFilePath`, `BlendMode`, `PhysicMaterial`
- retail/editor `Game.dll`: `_compiledMaterial`
- retail/editor `Importer.dll`: `.xshmat`, `eCResourceShaderMaterial_PS`
- `D:\Data\Data\Genome.exe`: UTF-16 `.xshmat`, ASCII class names
- `Genome.pdb`: `eCResourceShaderMaterial_PS`, shader class names, `LightStreaks`
- retail/editor `SharedBase.dll`: этих строк нет
- локальное измерение 2026-12-23

Наличие ASCII в DLL — наличие строк, не разбор кода. ASCII `eCShaderLightStreaks` в этом проходе не найден; есть `LightStreaks`. Строка `eCResourceShaderMaterial_PS::Read` не искалась как доказанный метод.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `_compiledMaterial/!FH_GRADIENTHELPERBLUE_MATERIAL.xshmat` | 2013 | `F4250916AFBF7601FBE8CCD4065D13FEC55F82F557A7439F2438AF536F6325B3` | unwrapped, classVer `1`, только `ResourcePriority`, без пути текстуры |
| `_compiledMaterial/G3_Animation_Monster_Aligator_01.xshmat` | 2214 | `B4310A3C5903D4CFE94567173BD6AC340ADED03B4EC69B192B2545DA6C93E1FB` | wrapped tableOff 1201, `eCShaderSkin`, Normal+Diffuse |
| `_compiledMaterial/monster_zaehne.xshmat` | 1601 | `797DFD708FA1BEDA9A4A9981868B05045AFD1B685CA5D0A7A00C2CC11A7938B5` | unwrapped, один diffuse |
| `_compiledMaterial/FACE.xshmat` | 1059 | `BA292600EE84D7777068AB2454714E3517B27CCBBE435B7DC5C87430431ECD82` | unwrapped propSys `81`, `eCColorSrcConstant`, без пути текстуры |
| `_compiledMaterial/G3_Animation_Head_Hair_Myrtana_01_A.xshmat` | 1801 | `E4A5B00CCE00789EC4BA77B448D1B06372DD90A41549F2AE6BAC53975D01D31E` | wrapped tableOff 860, путь `Data/Materials/Images/G3_Animation_Head_Hair_Myrtana_01_S1.tga` |
| `_compiledMaterial/G3_Animation_Head_Fat_Main_01.xshmat` | 2212 | `12DAB9FA7E92C9A41FC8C8F3B2F5846123EA59A8285D40727B8CEB6B67AFF22E` | wrapped tableOff 1201, Head_Main_01_S1 + Fat normal |
| `_compiledMaterial/G3_Nature_Ground_Snow_01_B.xshmat` | 2520 | `ACE7E11FF2EA4DF62CF5E7B4EA4C8356666C389EF3CC2747E396F7F15ACCD4C7` | wrapped, `VertexBlend` есть, `PhysicMaterial` `01000b000000` |
| `_compiledMaterial/G3_Architecture_GroundPlates_02_Diffuse_01_Z.xshmat` | 3933 | `EA528A1D02DC95DC2BF52F1072D0EB6834677280E2261D11D95FAE38DD3A7470` | unwrapped, `VertexBlend` есть, live landscape material |
| `_compiledMaterial/G3_Lightstreaks_01.xshmat` | 2456 | `F3CC2F7B4BB12DD3ADC3DACE7806CBEC4D1793FCD474B4A0FF0C7FCDD7E8F1C7` | unwrapped, `eCShaderLightStreaks` |
| `_compiledMaterial/G3_Myrtana_Water_Ocean_01_A.xshmat` | 4867 | `018864CE15E19304C02B5A6175E1146B5BA8776F07B14BF835F6491021531A25` | wrapped, max size, `eCShaderWater` |
| `_compiledMaterial/G3_Special_HeatHaze_01.xshmat` | 1196 | `228AEC21FD4032242135C83330D80C5CFBE62E5221B525E63AC2E4B1E47E28A7` | wrapped, `eCShaderParticle` |
| `_compiledMaterial/G3_Speedtree_Misc_Composite_01_Diffuse_01_Leafs.xshmat` | 1523 | `50794F8FD92B1205919E7A83188B006A508C12712C49E23BF54B8221CB0A08A9` | wrapped, `eCShaderLeaf` |
| `_compiledMaterial/G3_Nature_Crystal_Green_02_A.xshmat` | 934 | `78B18007A2B41D515E71AEE6A3C4488A12D94A42C169EBADF5974990CD81E523` | unwrapped, min size |
| `_compiledMaterial/G3_World_Lowpoly_Nordmar_01_Diffuse_01.xshmat` | 2514 | `ED269F8DDDDEFECCDE72913A9C60CA727B45FC5ED68FB1F16EA60EDD58E11701` | loose 2024 wrapped; pak unwrapped 1369, другой hash |

`_compiledMaterial.pak` 2671445 байт, SHA `FED8E05A07EF06B9D3DD9E061B168FA363AC4B90F7643E29C8042FD76F2EC615`. Контроли из таблицы, кроме Lowpoly Nordmar, внутри pak совпали с loose.

## 4. Структура блоков

Все многобайтные поля little-endian.

### 4.1 Wrapped

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 8 | bytes | `GENOMFLE` | B |
| 8 | 2 | U16 | wrapper version `1` | B на 678/678 |
| 10 | 4 | I32 | tableOff | B |
| 14 | … | object | property-object `eCResourceShaderMaterial_PS` | B |
| tableOff | … | table | class / property / texture names | B |

На 678 wrapped файлах payload на offset 14 начинается `01 00 01 01 00 01`. Таблица: count min 28, max 68. Контроль Aligator: count 46, tableOff 1201, таблица до EOF.

### 4.2 Unwrapped

Файл начинается сразу с property-object. Unwrapped start `01 00 01 01 00 01 1B 00`: длина class name `0x1B` = 27, `eCResourceShaderMaterial_PS`.

### 4.3 Material object

`GenomeReader.ReadObject` читает class, objVer/propSys, size, optional name если propSys `< 81`, skip 20 если propSys `< 82`, затем properties и classVer.

| Поле | Status | Notes |
|---|---|---|
| class `eCResourceShaderMaterial_PS` | B | 1150/1150 |
| classVer `64` | B | 992 файла, пять свойств |
| classVer `1` | B | 158 файлов, только `ResourcePriority` |
| propsVer `30` | B | 1150/1150 |
| object end = payload end | B | 1150/1150 |

Свойства classVer `64`:

| Имя | Type в таблице | Payload | Status |
|---|---|---|---|
| `PhysicMaterial` | `bTPropertyContainer<enum eEShapeMaterial>` | size 6; чаще `010000000000` ×904 | B layout / U enum |
| `IgnoredByTraceRay` | `bool` | `00` на 992/992 | B |
| `DisableCollision` | `bool` | `00` на 992/992 | B |
| `DisableResponse` | `bool` | `00` на 992/992 | B |
| `ResourcePriority` | `float` | `00000000` ×1028, `cdcdcdcd` ×107, other ×15 | R: ненулевые байты не считать доказанным float |

`PhysicMaterial` unique payloads 18. Смысл enum не назначался.

### 4.4 Resource tail и shader

После classVer `ReadResourceTail` читает U16 version `30` на 1150/1150. Затем U32: `60` ×755, `56` ×237, `44` ×158. Файлы classVer `1` все имеют extra `44`. Смысл U32 остаётся R.

Далее второй property-object shader. На контроле Aligator таблица содержит `eCShaderSkin`, `eCColorSrcSampler`, `ImageFilePath`, `eCColorSrcCombiner` и пути `G3_Monster_Aligator_Body_Normal_S1.tga` / `_Diffuse_S1.tga`. Полный граф nodes на корпусе не разбирался, кроме покрытия `VertexBlendGraph`.

`eCShaderDefault` `BlendMode` payload: `010000000000` ×879, `010001000000` ×80, `010002000000` ×50, `010007000000` ×3, `010008000000` ×1. `VertexBlendGraph` требует dword на offset 2 равный `0`.

## 5. String tables и remapping

Wrapped таблица хранит class names, property names, type names и пути текстур. Unwrapped файл хранит те же строки inline как U16 length + bytes.

Пути на unique-per-file regex: `.tga` 2101, `.dds` 160, `.ximg` 1. Prefix `Data/` 1044, без prefix 1218. Count путей на файл совпал с `XshmatParser.TextureHints`: 0 ×97, 1 ×356, 2 ×411, 3 ×160, 4 ×57, 5 ×41, 6 ×25, 7 ×3.

Stem пути находится как `.dds` под `D:\Data\Data\_compiledImage` на 2078 путях; 184 пути не резолвятся. Loose `_compiledImage` держит 1903 `.dds` stem и 0 `.ximg`.

## 6. References / GUID

Отдельного GUID в измеренном material object нет. `VertexBlendGraph` читает 16-byte node id внутри shader graph; семантика этих id на корпусе не назначалась.

Связь mesh → material: `.xcmsh` хранит имя `.xshmat` или `.xmat`. `.xact` таблица тоже хранит `.xshmat` имена.

## 7. Поля и статус decoder

| Поле | Status | Notes |
|---|---|---|
| class / wrap variants | B | 678 + 472 |
| material properties | B layout | 992 five / 158 one |
| `ResourcePriority` bytes | R | type string `float`, корпус часто не `0.0` |
| `PhysicMaterial` enum | U | 18 payloads |
| resource version `30` | B | 1150/1150 |
| extra U32 after resource version | R | 60 / 56 / 44 |
| shader class | B | 6 имён |
| shader graph payload | R | первый проход не полный walker |
| texture paths | B | parser hints совпали с unique regex |
| `BlendMode` dword | B bytes / U enum | 5 payloads |

## 8. Текущий reader

`XshmatParser.Parse` на 1150 loose `.xshmat`: class `eCResourceShaderMaterial_PS` 1150, throw 0. Diffuse заполнен на 1053, Normal 633, Specular 245, `HasAlphaHint` 10, `TextureHints` empty 97.

`VertexBlendGraph` через `XshmatData.Blend`: non-null 115. Контроли Snow_01_B и GroundPlates_02_Diffuse_01_Z дали Blend; Aligator Skin, helper BLUE и FACE — нет.

`WorldFile.Open`:

- wrapped Aligator: `node version not supported: 0x1`
- unwrapped helper BLUE: `old/unsupported format (need GENOMFLE)`

`WorldFile.Open` читает `.lrentdat` / `.node`, не material.

Корпус гонялся `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок. Парсер не менялся.

## 9. Pak

`_compiledMaterial.pak` header `00-00-00-00` + `G3V0`. `volumeSize` 2671441 = size-4. `G3PakArchive.Read(path)` и `Read(byte[])` entries 1151: 1150 `.xshmat` + `_ShaderCacheMaterialList.ini`. Encryption 0. Compression `0` ×1133, `2` ×18.

Hash против loose `D:\Data\Data\_compiledMaterial`: match 1115, miss 0, diff 36. Из них 35 `.xshmat` и ini. Все 35 отличающихся `.xshmat` — loose файлы 2024 года. 8 `G3_World_Lowpoly_Myrtana_*` в pak остаются wrapped, но меньше loose. Остальные 27 pak-копий unwrapped и меньше loose wrapped 2024 файлов. Pak ini 53180 байт SHA `8A8DCF6A77E02127A051736D06EA86B6DD4D1DBB686DE997B790586F864ECDEB`; loose ini 83776 SHA `73B51F11353EF6FDAED6C0A76451EA4B8DB84E215497B0BC2DB98206E1CAF2D2`.

`Materials.pak` 1087318 байт, SHA `196CCC8E27B541791802A9A6DF11E1CA23D3C8096B1113AF0EB6A07D5894C988`. Entries 46: 16 `.fx`, 29 `.tga`, 1 `.dds`. `.xshmat` нет. Это shader effects и intern images, не compiled material corpus. `Materials.p00` / `.cpt` нет.

## 10. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.xshmat` | 1150 |
| class `eCResourceShaderMaterial_PS` | 1150/1150 |
| wrapped table до EOF | 678/678 |
| object end = payload end | 1150/1150 |
| resource version 30 | 1150/1150 |
| `XshmatParser` class ok | 1150/1150 |
| `VertexBlendGraph` non-null | 115/1150 |
| `_compiledMaterial.pak` hash vs loose `.xshmat` | 1115/1150 |
| `WorldFile.Open` Success | 0 |

## 11. Opaque / unknown

- Смысл ненулевых `ResourcePriority` bytes, включая `cdcdcdcd`.
- Смысл `PhysicMaterial` enum values.
- Смысл extra U32 `60` / `56` / `44`.
- Полный shader graph кроме уже читаемого `VertexBlendGraph`.
- Смысл `BlendMode` payloads кроме проверки dword `0`.
- Почему 97 файлов не содержат пути текстуры.
- Где лежат 136 `.xmat`, на которые ссылается `.xcmsh`.
- Почему 35 loose `.xshmat` 2024 года отличаются от `_compiledMaterial.pak`.

## 12. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, census wrap/class/properties/shader/paths, `XshmatParser` / `VertexBlendGraph`, hash `_compiledMaterial.pak` и listing `Materials.pak`, `WorldFile.Open`. Writer нет. Round-trip не измерялся. Preview bind текстур не перепроверялся.

## 13. Open questions

- Какое поле `eCResourceShaderMaterial_PS::Read` считает classVer `64` против `1`.
- Как runtime резолвит `.tga` путь в packed `.ximg` / loose `.dds`.
- Нужен ли отдельный reader `.xmat`.
- Что изменилось в 35 loose материалах 2024 года относительно pak.

## 14. История

- 2026-12-23: измерен loose корпус `.xshmat`, `_compiledMaterial.pak`, `Materials.pak` и текущий reader; паспорт первого прохода. Парсер не менялся.
- 2026-12-23: соседние `.fx` / `.fxge` / `.fxc` вынесены в отдельный паспорт. См. [../fx/README.md](../fx/README.md).
