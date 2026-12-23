# FX / FXGE / FXC — format passport

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Статус тикета:** паспорт первого прохода `.fx` / `.fxge` / `.fxc`. Известные material/texture паспорта заново не разбирались. Статус A не ставится: нет test project.  
**Reader эталона:** отдельного reader `.fx` / `.fxge` / `.fxc` в решении нет. `WorldFile.Open` эти файлы отвергает.  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось.

Связанные документы: material [../xshmat/README.md](../xshmat/README.md), texture [../dds/README.md](../dds/README.md), pak census [../pak/README.md](../pak/README.md), корпус [../DEC-01_SAMPLE_MANIFEST.md](../DEC-01_SAMPLE_MANIFEST.md), контейнер [../genomfle/README.md](../genomfle/README.md).

## 1. Scope и варианты

Это три соседних формы shader/effect ресурсов, не `GENOMFLE` и не `gCEffect_PS`.

- `.fx` — текстовый HLSL/effect source, ASCII, CRLF.
- `.fxge` — compiled effect descriptor с magic `FXGE`.
- `.fxc` — compiled shader bytecode с magic `DXBC`.

`gCEffect_PS` в `Game.dll` — отдельный property-set мира. Этот проход его не разбирал.

Локальный поиск 2026-12-23:

| Корень | `.fx` | `.fxge` | `.fxc` |
|---|---:|---:|---:|
| `D:\Data\Data` | 8 | 12 | 36 |
| `D:\Data` | 8 | 12 | 36 |
| `D:\Gothic 3` loose | 0 | 0 | 0 |
| `D:\GWE` | 0 | 0 | 0 |
| `D:\Gothic 3\Data\Materials.pak` | 16 | 0 | 0 |

Loose `.fx` лежат только в `D:\Data\Data\Materials\ShaderMaterial\Effects`. Loose `.fxge` / `.fxc` лежат только в `D:\Data\Data\Materials\Effects\ImageProcessing`. `D:\Gothic 3\Data\Materials` нет. `.bfx` / `.fxo` / `.cso` поиск не нашёл.

Два корпуса `.fx` не совпадают:

| Корпус | Count | Состав |
|---|---:|---|
| loose editor | 8 | `ge_default`, `ge_globals`, `ge_indicator`, `ge_leaf`, `ge_particle`, `ge_skydome`, `ge_vegetation`, `ge_water` |
| `Materials.pak` | 16 | те же 8 `ge_*` плюс 8 `Effects/ImageProcessing/IP_*.fx` |

Все 8 общих имён `ge_*` отличаются по size и SHA-256. Pak не содержит `.fxge` / `.fxc`. Editor tree не содержит loose `IP_*.fx`.

`.fxc`: 36 файлов, unique SHA 31. Одна группа из 6 байт-идентичных VS: `IP_BloomDown_VS_BloomDown`, `IP_BloomUp_VS_BloomUp`, `IP_Copy_VS_Copy`, `IP_DOF_VS_DOF`, `IP_HDRI_VS_HDRI`, `IP_MaskHighLights_VS_MaskHighLights`, SHA `CDFEE749BB5E56A1216AC08AB4B9730553C8AE8A4AECBFC3F23031BB60358D2F`.

Размеры:

| Формат | Min | Median | Max |
|---|---:|---:|---:|
| loose `.fx` | 7256 | 14423 | 30420 |
| pak `.fx` | 4084 | 11057 | 31173 |
| `.fxge` | 135 | 295 | 1436 |
| `.fxc` | 604 | 1380 | 7748 |

Даты loose: `.fx` все 2024; `.fxc` все 2024-08-30; `.fxge` 2023-11-21 ×10, `post_Fog` 2024-02-14, `post_SSM` 2024-02-27.

## 2. Источники знаний

- локальное измерение 2026-12-23 loose tree и `Materials.pak`
- `G3PakArchive.Read` / `ReadEntry` на `Materials.pak`
- `WorldFile.Open` отвергает `.fx` / `.fxge` / `.fxc` как `old/unsupported format (need GENOMFLE)`
- retail `Engine.dll`: `ge_default.fx`, `IP_Blur.fx`, `IP_Noise`, `eCImageProcessingAdmin`, `Data/Materials/Effects/ImageProcessing/`, `.bfx`, `VH_VL_*`; строк `FXGE` / `.fxge` / `.fxc` нет; `IP_Copy` / `IP_Bloom` / `post_Fog` / `post_SSM` нет
- editor `Engine.dll`: `FXGE`, `.fxc`, `%s_%s.fxc`, `ReadFxgeData`, `IP_Copy`, `IP_Bloom`, `post_Fog`, `post_SSM`, `IP_Blur.fx`; `IP_Noise` нет
- `Genome.pdb`: `ReadFxgeData`, `eCGfxShared::eSGfxFxgeData` / `TechniqueData` / `PassData` / `SamplerState` / `ShaderArgs`, путь `ge_globals.fx`
- retail/editor `Game.dll`: `gCEffect_PS`; строк `.fx` / `FXGE` нет
- `Genome.exe`: UTF-16 `.fx`

Наличие ASCII в DLL — наличие строк, не разбор кода. Имена PDB не доказывают layout без сверки с байтами.

## 3. Локальные образцы

| Relative path | Size | SHA-256 | Результат |
|---|---:|---|---|
| `Materials/ShaderMaterial/Effects/ge_default.fx` | 26517 | `227C8E768AD89B04B30358959F7FE506A87AB4545673513FD3B48DFCFFA64F52` | loose source, include `ge_globals.fx` |
| `Materials/ShaderMaterial/Effects/ge_globals.fx` | 30420 | `09BFA8EE3D5BB0F3CDA69FBE85E094AEE5BBB82F2E6C4DCEB3F07EE4BA6D30B9` | loose include target, без `#include` |
| `Materials/ShaderMaterial/Effects/ge_water.fx` | 15784 | `543AF99528EB21B3527EBA2E982F9E10DAA39A5207D42FF1ED672017B636B002` | header `ge_water.fx` Version 2.0 |
| `Materials/Effects/ImageProcessing/IP_Copy.fxge` | 135 | `C43CDE176AACA3DB71D1F10189D11B4E3F83B2353CF84F65E8538613149AAE3F` | min `.fxge`, 1 technique, walk до trailer |
| `Materials/Effects/ImageProcessing/IP_Copy_VS_Copy.fxc` | 604 | `CDFEE749BB5E56A1216AC08AB4B9730553C8AE8A4AECBFC3F23031BB60358D2F` | min `.fxc`, общий VS шести файлов |
| `Materials/Effects/ImageProcessing/IP_Copy_PS_Copy.fxc` | 688 | `C56FF66C13C1FB900C4D0D13926248A829B6E11985B0A2C73F703A31DF6B1D42` | PS `DXBC` |
| `Materials/Effects/ImageProcessing/IP_CreateLightmaps.fxge` | 1436 | `1A03A20E225E6FD2AEA61C38A2F873CF2BBA730EC2B893D836CE3B6056CFD642` | max `.fxge`, 6 techniques |
| `Materials/Effects/ImageProcessing/post_SSM.fxge` | 1212 | `A5FD88201E5E117B995FF969D4E1814F2130FD449CE87C2EFFD3EE65F4C87B8F` | flag `1` pass state, 4 missing `.fxc` |
| `Materials/Effects/ImageProcessing/post_SSM_PS_SSAO.fxc` | 7748 | `63519BB316D332AD042690CB75A6F16B16DA2267DF8D4161925D5DB29C8503BE` | max `.fxc` |
| `GAME/Data/Materials.pak` | 1087318 | `196CCC8E27B541791802A9A6DF11E1CA23D3C8096B1113AF0EB6A07D5894C988` | 16 `.fx`, 29 `.tga`, 1 `.dds` |
| `GAME/Data/Materials.pak::ShaderMaterial/Effects/ge_default.fx` | 31173 | `DEF41ADEC3DA6D3567E3E71F25A0229FC44E8AA792FAD9FB6490CC658698F610` | pak source, не равен loose |
| `GAME/Data/Materials.pak::Effects/ImageProcessing/IP_Blur.fx` | 4397 | `67E74201B44675145311D3AF0105EE0FAE873579297CCDD6D1F080CD0505A2B8` | retail IP source, techniques `BlurH` / `BlurV` |
| `GAME/Data/Materials.pak::Effects/ImageProcessing/IP_Noise_ColorLUT.fx` | 5926 | `ADA30DF1B241937059837ADBB4F5450C47EFC95B9754AA772CBDF7E9E3F1B9F3` | pak-only IP source, editor `.fxge` нет |
| `GAME/Data/Library.pak` | 79120 | `2A56F90A9C4C0D86AACD520DC6A4241301F94A4CA08E6916851D5CF57DFA46C7` | `.fx` / `.fxge` / `.fxc` нет |

## 4. Структура `.fx`

Файл текстовый, ASCII, без BOM, без NUL. На 8 loose и 16 pak файлах все переводы строк — CRLF.

`ge_*.fx` не содержат строки `technique`. 7 из 8 loose файлов имеют `#include "ge_globals.fx"`; `ge_globals.fx` include не имеет. Pak `ge_skydome.fx` хранит закомментированную строку `//#include "ge_globals.fx"`.

Заголовочный комментарий loose/pak часто сохраняет старое имя `VH_VL_OB_V.fx`. Это текст комментария, не имя файла на диске.

Pak `IP_*.fx` содержат `technique` и `compile vs_3_0` / `ps_3_0`, кроме `IP_CreateLightmaps.fx`: `vs_2_0` / `ps_2_a`.

| Pak IP file | Techniques |
|---|---|
| `IP_Blur.fx` | `BlurH`, `BlurV` |
| `IP_CreateLightmaps.fx` | `CreateLightmap_Point`, `CreateLightmap_Point_Shadows`, `CreateLightmap_Spot`, `CreateLightmap_Spot_Shadows`, `FilterLightmapBorder`, `CopyLightmap` |
| `IP_DOF.fx` | `DOF30` |
| `IP_EdgeBlur.fx` | `EdgeBlur` |
| `IP_Feedback.fx` | `Feedback`, `FeedbackLT` |
| `IP_HDRI.fx` | `HDRIBloom`, `Bloom` |
| `IP_MaskHighLights.fx` | `MaskHighLights`, `MaskHighLightsHDR` |
| `IP_Noise_ColorLUT.fx` | `NoiseColorLUT`, `Noise`, `ColorLUT` |

Editor `.fxge` для тех же stem часто хранит другие имена technique: `IP_Blur` → `Blur`, `IP_DOF` → `DOF`, `IP_HDRI` → `HDRIBloom` / `HDRI`, `IP_MaskHighLights` → только `MaskHighLights`. Это измеренное расхождение корпусов, не доказанная runtime-эквивалентность.

## 5. Структура `.fxc`

Все 36 файлов начинаются с `DXBC`. Поле version на offset 20 равно `1`. Поле file size на offset 24 равно размеру файла на 36/36. Chunk count `5`. Порядок chunk: `RDEF`, `ISGN`, `OSGN`, `SHEX`, `STAT`. `STAT` size `148` на 36/36.

Первый dword payload `SHEX`: `vs_5_0` ×17, `ps_5_0` ×19. Имя файла совпадает с `{fxgeStem}_{VS|PS name}.fxc`, кроме четырёх отсутствующих `post_SSM` shader.

`DXBC` checksum и содержимое `RDEF` / bytecode на первом проходе не разбирались.

## 6. Структура `.fxge`

Все многобайтные поля little-endian. Строка: U16 length + ASCII без NUL.

### 6.1 Header

| Offset | Size | Type | Поле | Status |
|---|---:|---|---|---|
| 0 | 4 | bytes | `FXGE` | B на 12/12 |
| 4 | 2 | U16 | technique count | B на 12/12 |
| 6 | 2 | U16 | parameter count | B на 12/12 |
| 8 | 2 | U16 | texture-related count | B как число; на 11/12 равно числу texture params type `5`/`7`. На `IP_CreateLightmaps.fxge` header `3`, texture param `1` |

На 12/12 walk дошёл до trailer `00 00`.

### 6.2 Technique

Повтор count раз:

| Поле | Status |
|---|---|
| string technique name | B |
| U8 `1` | B на 23/23 techniques |
| U16 `2` + `p0` | B на 23/23; других pass name нет |
| U8 flag | B: `0` ×18, `1` ×5 |
| если flag `0`: 14 нулевых байт | B на 18/18 |
| если flag `1`: 22 байта `00 01 0f 00 00 00 01 00 01 00 01 03` + 10 нулей | B на 5/5, все в `post_SSM.fxge` |
| string VS name | B |
| U32 `0` | B на 23/23 |
| string PS name | B |
| U32 annotation count | B: `0` или `1` |
| annotation: string + тот же value record, что у parameter | B на 5 annotations |

Смысл flag `1` и 22 байт оставлен RAW. Имена PDB `eSGfxFxgePassData` / `TechniqueData` на layout не назначались.

### 6.3 Parameter value

| Поле | Status |
|---|---|
| string name | B |
| U32 type | B как число |
| U8 `0` | B на измеренных records |
| U32 dim0 | B |
| U32 dim1 | B |
| U8 hasDefault | B: `0` или `1` |
| если hasDefault: 4 байта | B; на контроле float LE |
| string semantic, length может быть `0` | B |

Измеренные type U32 на 77 parameter records: `3` ×49, `5` ×16, `7` ×8, `1` ×1, `0x403` ×2, `0x803` ×1. Имена type не назначались. Type `5`/`7` встречаются на именах `*Texture`. Type `1` встретился на `bHighQuality`.

Контроль default: `PointDepthBias` bytes `6f 12 03 3a` = float `0.0005`; `SpotDepthBias` `0.02`; `DepthFactor` `0.98`.

`IP_CreateLightmaps.fxge` хранит опечатку имени `TransormMatrix`.

### 6.4 Sampler и trailer

После parameters идут sampler records до trailer: string name + 7 байт state. Count sampler в header нет. На 12/12 после последнего sampler стоят `00 00`.

Измеренные 7-byte state: `03 03 03 00 02 02 00`, `03 03 03 00 01 01 00`, `03 03 03 01 01 01 00`, `01 01 03 00 02 02 00`, `01 01 03 00 01 01 00`. Смысл байт не назначался.

### 6.5 Связь с `.fxc`

Имя compiled shader ожидается как `{stem}_{shaderName}.fxc`. На 12 `.fxge` найдены все referenced `.fxc`, кроме четырёх имён `post_SSM.fxge`: `VS_SSAOBlur`, `PS_SSAOBlur`, `VS_Blur`, `PS_Blur`.

Editor `Engine.dll` содержит шаблон `%s_%s.fxc`. Это строка, не доказанный loader path.

## 7. Инварианты текущего корпуса

| Проверка | Результат |
|---|---|
| loose `.fx` / `.fxge` / `.fxc` | 8 / 12 / 36 |
| `.fx` ASCII CRLF без NUL | 8/8 loose, 16/16 pak |
| pak `ge_*` hash vs loose | 0/8 |
| `.fxc` `DXBC` + size field + 5 chunks | 36/36 |
| `.fxc` `SHEX` vs_5_0 / ps_5_0 | 17 / 19 |
| `.fxge` `FXGE` + walk до `00 00` | 12/12 |
| `.fxge` referenced `.fxc` present | 4 missing у `post_SSM` |
| `Materials.pak` `.fxge` / `.fxc` | 0 |
| `WorldFile.Open` Success | 0 |

## 8. Opaque / unknown

- Смысл `.fxge` type U32 и dim fields сверх измеренных чисел.
- Смысл 7 байт sampler state.
- Смысл flag `1` и 22 байт `post_SSM` pass state.
- Почему `IP_CreateLightmaps.fxge` header texture count `3`, а texture param один.
- Почему 4 shader `post_SSM` не имеют соседнего `.fxc`.
- Почему editor `.fxge` technique names расходятся с pak `IP_*.fx`.
- Где retail хранит compiled form `IP_*.fx`: `.bfx` строки есть, файлов `.bfx` нет.
- `DXBC` `RDEF` names и bytecode.
- Отличие 8 loose `ge_*.fx` от pak copies.

## 9. Tests and round-trip

Отдельного test project нет. Локальный прогон: поиск копий, hash loose/pak `.fx`, `DXBC` census, `.fxge` walk, `Materials.pak` listing, `WorldFile.Open`. Writer нет. Round-trip не измерялся. Shader compile/disassembly не гонялись.

Корпус pak читался `GenomeWorldEditor.Vortice.Formats.dll`, собранной из текущего HEAD в temp: 0 ошибок, 336896 байт, SHA-256 `A4CB42A392B024038CB4594959F313A42505A0DEA28E831FED3988D9A73F8549`. Парсер не менялся.

## 10. Open questions

- Какой loader editor вызывает `ReadFxgeData` и собирает путь `%s_%s.fxc`.
- Компилирует ли retail `Engine.dll` pak `.fx` в память или ищет отсутствующие `.bfx`.
- Должен ли GWE читать editor `.fxge`/`.fxc` или retail `IP_*.fx`.
- Как `eCImageProcessingAdmin` выбирает stem `IP_*` против `post_*`.

## 11. История

- 2026-12-23: измерен loose корпус `.fx` / `.fxge` / `.fxc`, `Materials.pak` `.fx` и отсутствие reader; паспорт первого прохода. Парсер не менялся.
