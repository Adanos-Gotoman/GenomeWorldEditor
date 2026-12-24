# TPLE — цепочки RefTemplate



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Reader:** `TemplateFileReader.Parse`  

**Правило:** файловая ссылка сама по себе не равна runtime-наследованию. Copy Property Sets доказан отдельно на `PatchEntity` / `CreateFromTemplate`.



Связанные документы: [README.md](README.md), [../lrtpl/LRTPL_GUID_EVIDENCE.md](../lrtpl/LRTPL_GUID_EVIDENCE.md).



## 1. Корпус успешных файлов



6244 файла, 17962 headers, helper 6244, non-helper 11718. Header 0 всегда helper. Helper с `RefTemplate`: 0.



`RefTemplate` непустой у 5690 non-helper headers. Все 5690 уникально разрешаются в non-helper GUID другого или того же корпуса. missing=0, ambig=0.



Цепочки: 5690 headers имеют walk depth ≥ 1, depth ≥ 2 = 0, max=1, cycles=0. На этом корпусе ссылка всегда одношаговая: child → base, base сам `RefTemplate` не имеет.



GUID tail `00000000`: helper 6163 / other 81; non-helper 11637 / other 81. Хвост не является признаком helper.



## 2. Property Sets на child и parent



Все 5690 child headers с `RefTemplate` имеют пустые Property Sets и 0 properties.



5551 parent имеют Property Sets. 139 child ссылаются на parent, у которого Property Sets тоже пусты.



Сравнение полей parent → child: compared=131941, equal=0, diff=0, missingOnChild=131941, extraOnChild=0. Child не хранит ни inherited, ни overridden поля. Переопределение, если оно есть, в этих файлах не сериализовано.



## 3. Контрольная цепочка



`Templates/Editor/EditorTest/EditorTest_Baum_MitPilzen_Einzel.tple`



| Header | Helper | GUID | RefTemplate | Sets |

|---|---|---|---|---|

| `Baum_MitPilzen_Einzel` | yes | `6B77538466E29F40B446B952B7174DB600000000` | | 0 |

| `G3_Speedtree_Broadleaf_03_Var_06` | no | `8BECFC5BA743164588BAC07AD4AF305100000000` | `8243EF1B8F62474FAFACAAAC970CEAF100000000` | 0 |



Parent: `Templates/Objects/Nature/Nature_Trees_G3_Tree_M_CrepeMyrtle_01.tple`  

non-helper `G3_Tree_M_CrepeMyrtle_01` GUID `8243EF1B8F62474FAFACAAAC970CEAF100000000`  

sets `gCCollisionCircle_PS,eCCollisionShape_PS,eCSpeedTree_PS,eCIlluminated_PS`, 24 properties.



Контроли без `RefTemplate` хранят свои Property Sets: Goblin 16 sets, Crystal, Lineal, Henkel.



`.lrtpldatasc` `{guid}` ранее сверен с helper header, не с `RefTemplate`. См. LRTPL GUID evidence.



## 4. Что можно показать как файловое состояние



Для header без `RefTemplate` файл хранит итоговый список Property Sets.



Для header с `RefTemplate` файл хранит ссылку и пустые sets. Базовый набор лежит у parent. Runtime `PatchEntity` при ненулевом `+0x1C4` сначала рекурсивно применяет parent template, затем копирует private data текущего template. Entity Admin не должен считать child поля переопределёнными: в child их нет.



Добавленные или отсутствующие компоненты относительно parent на child не наблюдались, потому что child не хранит sets.



## 5. Что остаётся неизвестным



- Вызывает ли загрузка world `.node` / `.lrentdat` `CreateFromTemplate` / `PatchEntity`, или world entity уже несёт готовые Property Sets из файла.

- Может ли runtime override жить только в памяти после `PatchEntity`.

- Почему 139 parent тоже пустые.

- Смысл 4 байт GUID кроме наблюдаемого хвоста.

- Точное имя header Bool, который `ReadHeader` кладёт в `+0x1C0` mask 2. Reader сейчас зовёт соседние Bool unknown/deleted.

## 5.1 Runtime load и PatchEntity

Retail `Engine.dll` SHA-256 `AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C`. Vtable `eCTemplateEntity` start `0x476254`:

| Слот | Функция | RVA |
|---|---|---|
| `+0x10` | `Read@eCTemplateEntity` | `0x22CA20` |
| `+0x15C` | `ReadHeader@eCTemplateEntity` | `0x22D2D0` |
| `+0x160` | `ReadContent@eCTemplateEntity` | `0x22D7F0` |
| `+0x164` | `ReadAll@eCTemplateEntity` | `0x22CC80` |
| `+0x168` | `ReadAll@eCTemplateEntity` stream | `0x22D270` |
| `+0x16C` | `ReadSkipData@eCTemplateEntity` | `0x22C890` |

`ReadHeader` version `< 39` или `> 0x3E` — fatal. После 8 flag Bool читает 9-й Bool; если он `1`, выделяет `0x14` байт `bCPropertyID` и читает ID в `+0x1C4`. Это совпадает с файловым `RefTemplate`: optional 20 байт. `GetRefTemplateID` возвращает указатель `+0x1C4`. `SetRefTemplate` выделяет те же 20 байт и копирует ID. `GetRefTemplate` резолвит этот ID в указатель template и сам Property Sets не копирует.

`Read@eCTemplateEntity` сначала вызывает `ReadHeader`. Если `+0x1C4 != 0`, Property Sets не читает. Иначе читает count и blocks до `DEADC0DE`. `ReadContent` при version `>= 0x27` и ненулевом `+0x1C4` тоже пропускает Property Sets. Это совпадает с файлами: child с `RefTemplate` sets не хранит.

`CreateFromTemplate(entity)` вызывает vtable `+0x100` `OnCreateFromTemplate`, затем `+0x14C` `OnChildrenAvailable`. `OnCreateFromTemplate` сначала вызывает `+0x104` `OnPatchWithTemplate(template, 1, 0)`, затем для каждого child template создаёт child, `AttachChild` и рекурсивно `OnCreateFromTemplate`.

`OnPatchWithTemplate` RVA `0x2242C0`:

- если у template `+0x1C0` mask 2, ставит entity flag `0x400000`, `SetCreator(0)`, `Kill`, возвращает true;
- иначе при нулевом втором аргументе, выключенном `ms_bForceEntityPatching` и равных `GetDataChangedTimeStamp` `+0x130` вызывает только `SetCreator`; `+0x130` не creator stamp;
- иначе при `ms_bEntityPatchingEnabled` вызывает `PatchEntity@eCTemplateEntity` RVA `0x22BF30`.

`PatchEntity`:

- если `this+0x1C4 != 0`, резолвит parent тем же lookup, что `GetRefTemplate`, рекурсивно вызывает `PatchEntity` parent, затем `CopyEntityPrivateData` текущего template;
- если ссылки нет, обходит Property Sets template `+0x13E/+0x140`: vtable property-set `+0x74` `IsReferencedByTemplate` или второй аргумент `1` удаляет entity set и при `IsCopyable` клонирует template set; иначе существующий set остаётся и вызывается property-set `+0x148` `OnCustomPatch`. `+0x148` здесь слот Property Set, не entity vtable. Sets entity, которых нет у template, удаляет; затем `CopyEntityPrivateData`. World-load политика: [../worldgraph/PATCH_ENTITY_OVERRIDE.md](../worldgraph/PATCH_ENTITY_OVERRIDE.md).

`CreateFromTemplate` передаёт второй аргумент `1`, поэтому путь equal-stamp skip не берётся. Retail `Game.dll` SHA-256 `4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4` импортирует `CreateFromTemplate(entity)` и вызывает его из `CreateChildEntityFromTemplate`, `SpawnEntity`, `gCEntity::CreateFromTemplate(name)` и `GetTreasureSet`. `GetRefTemplate` / `SetRefTemplate` в `Game.dll` вызываются из `InsertNewTemplateEntity`.

Итог для template instantiation: child с `RefTemplate` получает Property Sets parent в памяти через рекурсивный `PatchEntity`. Файл child override не хранит. World `.lrentdat` load не вызывает `CreateFromTemplate`: `Read@eCDynamicEntity` патчит уже прочитанную сущность по creator stamp через `PatchWithTemplate`. На 97 успешных `.lrentdat` 34974 stamp, missing 0; 58 сущностей остаются Ambiguous. `.node` корпус creator flags не ставит. Подробности: [../worldgraph/WORLD_LOAD_PATCH.md](../worldgraph/WORLD_LOAD_PATCH.md). TPLE `0x38` walk отдельного поля `RefTemplate` на пяти файлах не нашёл.



## 6. Tests



Harness проверяет пустой child `G3_Speedtree_Broadleaf_03_Var_06`, GUID `RefTemplate`, parent с 4 sets / 24 properties, retail `Engine.dll` bytes `GetRefTemplateID` / `PatchEntity` / `ReadHeader` / `PatchWithTemplate` и Ambiguous CPT Goblin stamp. Прогон 2026-12-24 прошёл.

