# LRTPL — GUID / reference / encoding evidence

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Владелец:** Grok  
**Тикет:** DEC-06-LRTPL-EVIDENCE  
**Правило:** парсер не менялся. Содержимое игровых файлов в git не копировалось. Смысл `N`, 20-byte `ID` и `ContextBox` этим проходом не устанавливался.

Связанные документы: паспорт слоя [README.md](README.md), паспорт шаблона [../tple/README.md](../tple/README.md).

## 1. Scope

Проверено соответствие `{guid}` в строках `.lrtpldatasc` GUID заголовка соседнего `.tple`. Отдельно записаны missing / duplicate / case / encoding варианты.

Корпус loose `D:\Data\Data\Templates`: 328 `.lrtpldatasc`, 6147 строк списка, 6295 `.tple`.

Независимый walker читал header GUID без `TemplateFileReader`. Затем тот же корпус сверен `TemplateFileReader.Parse`: 6244 Success, 51 Failure, header 0 всегда `HelperParent=true`. Оба прохода дали одну и ту же картину совпадений.

## 2. Как сравнивался GUID

В `.tple` header GUID занимает 20 байт. Текстовый `{guid}` списка совпадает с Windows/.NET представлением первых 16 байт (`Guid` little-endian). Big-endian представление тех же 16 байт не совпало ни на одной строке.

Контроль `Editor_Henkel.tple`:

| Header | HelperParent | 20 байт | Текст GUID |
|---|---|---|---|
| 0 | true | `f8137afdfa13fb45bfda2ece3e8ec18300000000` | `{fd7a13f8-13fa-45fb-bfda-2ece3e8ec183}` |
| 1 | false | `9c4e2229f3cb2f40b7cbb3924cc9b57600000000` | `{29224e9c-cbf3-402f-b7cb-b3924cc9b576}` |

Строка `Editor.lrtpldatasc`: `{fd7a13f8-13fa-45fb-bfda-2ece3e8ec183}:0=Editor_Henkel.tple`. Совпадает header 0, не header 1.

Контроль `Editor_Editor_Lineal_01.tple`: список `{9182bb1f-73f7-4139-a458-15cee0ee3ea6}` совпадает с helper header 0. Header 1 `{893c62d1-1f87-4a8e-8824-7182300d60e5}` в списке этой строки нет.

На 6124 совпавших строках GUID списка равен helper header 0 и ни разу не равен non-helper header. Все 6147 текстовых GUID записаны в нижнем регистре.

Последние 4 байта 20-байтного поля в текст списка не входят. На большинстве совпавших helper они нулевые; на части файлов ненулевые. Смысл этих 4 байт остаётся R, как в паспорте `.tple`.

## 3. Сводка сверки

Имя файла искалось в той же папке, что и `.lrtpldatasc`.

| Результат | Count |
|---|---:|
| строк списка | 6147 |
| имя найдено в той же папке без учёта регистра | 6143 |
| точное совпадение имени с диском | 6142 |
| GUID списка = helper GUID найденного `.tple` | 6124 |
| файл найден, GUID не совпал | 2 |
| файл найден, раскладка `.tple` не читается (`02 00 00 00`) | 17 |
| имя в той же папке отсутствует | 4 |

`TemplateFileReader` на тех же 6124 строках дал те же helper GUID.

## 4. Missing

| Список | Имя | GUID | Loose `.tple` | `Templates.pak` |
|---|---|---|---|---|
| `Items/Items/Items_Story/Potions_Story.lrtpldatasc` | `Potions_Story_It_Potion_MCMax.tple` | `{d6ce5a4f-f46e-495f-b1ac-4d8129acc548}` | нет | нет |
| `Items/Items/Items_Story/Potions_Story.lrtpldatasc` | `Potions_Story_It_Potion_SCMax.tple` | `{cbc35df7-fc2d-4a3d-8bab-eae8f2401c79}` | нет | нет |
| `NPC/Myrtana/K_stenregion.lrtpldatasc` | `Küstenregion_Ortega.tple` | `{11255c8b-9617-49d5-9df0-1db2ec019bae}` | точного имени нет | точного имени нет; есть `K_stenregion_Ortega.tple` и `Küstenregion_Ortega.tple` |
| `NPC/Myrtana/Kьstenregion.lrtpldatasc` | `Küstenregion_Ortega.tple` | `{11255c8b-9617-49d5-9df0-1db2ec019bae}` | точного имени нет | см. выше |

Оба GUID `MCMax` / `SCMax` не встречаются как 16-байтная последовательность ни в одном loose `.tple`. Pak `Potions_Story.lrtpldatasc` byte-identical loose и содержит те же две строки.

## 5. Encoding

Два loose списка `*stenregion.lrtpldatasc` byte-identical, 83 байта, SHA-256 `16FC7932AD6FA1B0B7B2004572E13DBC065216E6A478909BA003BE37F3D5C51B`. UTF-8 decode падает. Latin1 читает имя `Küstenregion_Ortega.tple` с байтом `FC`.

На loose диске нет файла `Küstenregion_Ortega.tple`. Есть `K_stenregion_Ortega.tple` и `Kьstenregion_Ortega.tple`. Оба 15951 байт, SHA-256 `613511F37D849854D556FA6EB541E06764234FC93CDABF0EF919C087BAA4920E`, helper GUID `{11255c8b-9617-49d5-9df0-1db2ec019bae}`.

`Templates.pak` хранит `Küstenregion.lrtpldatasc` и `Küstenregion_Ortega.tple`. Байты списка совпали с loose `K_stenregion.lrtpldatasc`. Байты pak `Küstenregion_Ortega.tple` совпали с loose `K_stenregion_Ortega.tple`.

Разрешение только по точному имени из Latin1-строки loose файл не находит. Разрешение по GUID на loose корпусе даёт два одинаковых файла.

## 6. Case

`Maps_Story.lrtpldatasc` пишет `Maps_Story_It_Map_Saturastemplekeys.tple`. На диске и в `Templates.pak` файл называется `Maps_Story_It_Map_SaturasTempleKeys.tple`, 4642 байта, SHA-256 `ADD443D353EAF1114DEE2DEE7A0B6F50C641DAE458DF9CFC6968FFB24AF14C96`.

Внутреннее имя header 0 того же `.tple` совпадает со строкой списка: `Maps_Story_It_Map_Saturastemplekeys.tple`. Helper GUID `{b04fe532-95e4-49ca-824c-1aa19c0374df}` совпадает со списком. Это единственное расхождение регистра между строкой списка и именем файла на корпусе.

## 7. Duplicate / mismatch

`VFX_Magic_Misc.lrtpldatasc` дважды перечисляет одно имя с разными GUID, оба `N=0`:

- `{85cd4ce0-9a23-4b69-a4da-a45fef8039bc}:0=VFX_Magic_Misc_VFX_Magic_TimeBubble_Target_01.tple`
- `{b8af1519-81c6-419c-b9f8-548069ad6db0}:0=VFX_Magic_Misc_VFX_Magic_TimeBubble_Target_01.tple`

Файл один: 5832 байта, SHA-256 `848BC3C181A00EDE7264EF1D4884720742B6B3EA142849ED10ECEF72485BB34E`. Helper GUID файла `{319d4589-978f-43c1-8ea5-2f9d4a2a95ce}`, item GUID `{7ecbc52a-27a1-4af1-8358-7b2efcf0bf88}`. Ни один из двух GUID списка не найден как 16 байт ни в одном loose `.tple`. Pak список и pak `.tple` совпали с loose.

Других повторённых GUID внутри одного списка нет. Других повторённых сырых строк списка нет.

Один GUID списка встречается в двух списках: `{11255c8b-9617-49d5-9df0-1db2ec019bae}` в обеих `*stenregion` копиях.

## 8. Ambiguous helper GUID

На разобранных `.tple` 66 helper/item GUID встречаются больше чем в одном файле. Из 6147 строк списка 27 GUID helper встречаются больше чем в одном разобранном `.tple`. Часть копий лежит в `_deleted`, часть — живые файлы с разными именами.

Примеры живых неоднозначностей:

- `{58c3b06b-7cd7-4853-a628-55a84607b64f}`: `Trade_Generate_TS_Trader_Vibald.tple` и `Trade_Generate_TS_Trader_Vibalt.tple`
- `{11255c8b-9617-49d5-9df0-1db2ec019bae}`: две encoding-копии Ortega
- несколько waterfall/SFX копий с одним helper GUID и разными именами

Каталог не должен выбирать первый файл при совпадении GUID. Имя в той же папке и GUID нужно проверять вместе.

## 9. Семнадцать нечитаемых `.tple`

17 строк списка указывают на файлы с началом `02 00 00 00`. `TemplateFileReader` их отвергает. Раскладка header этим проходом не восстанавливалась.

На всех 17 файлах 16 байт Windows GUID из строки списка присутствуют в файле. Это наличие байт, не доказанная позиция header.

Контроль: `Test/Particles/Particles_Samples/Size_PS_Size.tple`, 3296 байт, SHA-256 `AFA1C90DF084438565074D88F809E237BBA90D339AE9641530DDCBE4F0838B81`, список `{ea71d4b5-eef5-438b-b750-753ccc336c69}`.

## 10. Что измерено про `N` без семантики

6031 строка имеет `N=0`. 116 строк имеют ненулевое целое. Все 116 ненулевых значений различны, диапазон 3388..998565, они лежат в 33 списках. Совпадение GUID с helper header встречается и при `N=0`, и при ненулевом `N`. Смысл `N` не установлен.

## 11. Pak

Контрольные pak-копии `Editor.lrtpldatasc`, `Editor_Henkel.tple`, `Potions_Story.lrtpldatasc`, `Maps_Story.lrtpldatasc`, `Maps_Story_It_Map_SaturasTempleKeys.tple`, `VFX_Magic_Misc.lrtpldatasc` и `VFX_Magic_Misc_VFX_Magic_TimeBubble_Target_01.tple` совпали с loose SHA-256.

## 12. Open questions

- Почему две строки TimeBubble хранят GUID, которых нет в текущем `.tple`.
- Где лежали `MCMax` / `SCMax`, если они существовали.
- Как читать header GUID у 50 файлов с началом `02 00 00 00`.
- Смысл `N` остаётся открытым.

## 13. История

- 2026-12-23: независимая сверка GUID `.lrtpldatasc` с helper header `.tple`; записаны missing, duplicate, case и encoding варианты.
