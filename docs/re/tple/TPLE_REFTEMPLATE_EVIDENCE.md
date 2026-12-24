# TPLE — цепочки RefTemplate



**Дата:** 2026-12-24  

**Ветка:** `gwe_projectStruct`  

**Владелец:** Grok  

**Reader:** `TemplateFileReader.Parse`  

**Правило:** файловая ссылка не объявляется runtime-наследованием, пока copy/override не доказаны отдельно.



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



Для header с `RefTemplate` файл хранит ссылку и пустые sets. Базовый набор лежит у parent. Правило «показать parent sets как inherited» следует из файловой раскладки, но runtime copy/override не доказаны. Entity Admin не должен считать child поля переопределёнными: в child их нет.



Добавленные или отсутствующие компоненты относительно parent на child не наблюдались, потому что child не хранит sets.



## 5. Что остаётся неизвестным



- Копирует ли игра parent Property Sets при загрузке.

- Может ли runtime override отсутствовать в файле и жить только в памяти.

- Почему 139 parent тоже пустые.

- Смысл 4 байт GUID кроме наблюдаемого хвоста.

## 5.1 Runtime API без дизассемблирования

Retail `Engine.dll` экспортирует `GetRefTemplate@eCTemplateEntity`, `GetRefTemplateID@eCTemplateEntity`, `SetRefTemplate@eCTemplateEntity`. Retail `Game.dll` экспортирует `CreateChildEntityFromTemplate@gCWorld` и `IsReferencedByTemplate` на `gCNPC_PS` / `gCNavZone_PS`. Editor `Engine.dll` экспортирует те же `GetRefTemplate` / `SetRefTemplate` с 64-bit mangling. `Genome.pdb` содержит `GetRefTemplateID`, `SetRefTemplate`, `GetRefTemplate`. `Genome.exe` строки `RefTemplate` не содержит; есть `SetAsHelperParent`.

Это наличие API. Copy/override parent Property Sets при загрузке по-прежнему не доказаны. TPLE `0x38` walk отдельного поля `RefTemplate` на пяти файлах не нашёл.



## 6. Tests



Harness проверяет пустой child `G3_Speedtree_Broadleaf_03_Var_06`, GUID `RefTemplate` и parent с 4 sets / 24 properties. Прогон 2026-12-24 прошёл.

