# DEC-00 — Parser Inventory (предварительный аудит)

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Статус:** IN PROGRESS — подтверждена история и часть точек входа; полный file-by-file audit ещё не завершён.  
**Правило:** это инвентаризация уже существующих результатов, не разрешение переписывать их.

## 1. Проверенные источники

- `docs/DECOMPILATION_ROADMAP.md` — основной план и критерии доказанности.
- `gwe_changelog.txt` — текущие тикеты Entity/Project Admin, производительности, TPLE и редактирования.
- Git history: перенос старых world/PAK readers, GENOMFLE support, TPLE structural parser, TPLE class parsing corrections, TPLE → WorldFile bridge, template lineage.
- Коммиты аудита шаблонов: canonical GUID index, поиск base/child/referencing templates, inheritance chain.
- Последний HEAD на момент аудита: `7a8e9e6e1b569c55a0c41985a89e13f7a4a7c653` (`meshstat`).

## 2. Найденные группы существующих readers / parsers

| Область | Найденные реализации / файлы | Что подтверждено историей | Что ещё проверить |
|---|---|---|---|
| PAK | `GenomeWorldEditor.Vortice.Formats/Pak/G3PakArchive.cs`; исторически `Code/Loader/G3PakArchive.cs` | Текущий исходник объявляет G3V0 reader для .pak/.p00/.p01/.mod; есть разбор entries и compression/encryption metadata. PAK подключён к Template catalogue через PakStore | Проверить весь файл: заголовок, directory, entry bounds, encryption/compression, вызывающие сервисы, тесты. Не считать PAK writer доказанным: текущий reader summary — read-only |
| NODE | `GenomeWorldEditor.Vortice.Formats/World/NodeFile.cs` | Текущий исходник имеет `Read(byte[])`, читает version/entityCount, EntityPose (включая сущности без mesh), mesh/SpeedTree refs и matrix offsets; GENOMFLE wrapper/string-table support исправлялся исторически | Полный inventory полей, bounds/opaque tails, version gates, вызывающие сервисы, реальные тесты, наличие отдельного writer |
| SECDAT | `GenomeWorldEditor.Vortice.Formats/World/SecDat.cs` | Текущий исходник читает wrapped GENOMFLE и raw .sec/.secdat; проверяет count bounds и минимальный размер entries. В исходнике присутствует `Write(path, lrents, nodes)` | Проверить writer round-trip, wrapped/raw variants, string-table remap, все инварианты и реальные образцы |
| LRENTDAT | `GenomeWorldEditor.Vortice.Formats/World/LrentdatExtractor.cs`; исторически `LrentFile` / `LRENT_Base.cs` | Текущий extractor извлекает Entity refs, GUID, world matrix, mesh/actor/animation refs. Отдельно существует полноценный `WorldFile` для .lrentdat/.node | Не путать lightweight extractor с полноценным reader/editor. Сверить старый и новый reader, writer, block coverage, tails, тесты |
| WorldFile / class blocks | `GenomeWorldEditor.Vortice.Formats/World/WorldFile.cs` | Текущий исходник описан как GENOMFLE world .lrentdat/.node reader/editor (move/save bytes); хранит исходный Src, Raw, Deleted, Links, string table и offsets; есть string-table serialization и TPLE class bridge | Полный reader/writer contract, byte round-trip, unknown data preservation, все типы class tails |
| World index | `WorldIndex` (в Formats; точный путь не подтверждён) | Исторически индексатор строился поверх NODE/LRENTDAT/SECDAT; используется в старой World Viewer/новых сценариях импорта | Найти актуальные исходники и точки вызова, отделить индекс от парсинга |
| TPLE | `GenomeWorldEditor.Vortice.Formats/World/TemplateFileReader.cs`; исторически `TpleFile` | Read-only TPLE structural parser; headers, refs, property sets; исправлен G3Class порядок полей с version gates; RAW property bytes и PropertySetBlob сохраняются | Текущий путь/полный исходник, типы полей, версии, real-sample coverage, точные parser invariants |
| TPLE ↔ WorldFile | `WorldFile.TryConvertTemplatePropertySet` | Известна дополнительная 6-байтовая TPLE wrapper часть; remap string table и known collision/vegetation tails | Не проверено локальной сборкой/реальным импортом; не является Entity Factory или writer целой Entity |
| Genome container / properties | `GenomeReader` (исторически `GenomeWorldEditor.Vortice.Formats/Mesh/GenomeReader.cs`) | Minimal GENOMFLE + bCAccessorPropertyObject reader, порт Android implementation | Проверить, дублирует ли общий Genome/container core; границы применения и версии |
| Mesh | `XmshParser`, `GenomeReader` | G3 eCResourceMeshComplex_PS parser, порт Android reader | Форматные варианты, bounds, tests, round-trip (если нужен) |
| Actor / animation | `XactParser`, `XmotParser` | XACT FXA parsing; XMOT GENOMFLE/LMA parsing; базовое воспроизведение анимации ограничено | Разделить parser и runtime playback; skeletal/skin coverage; тесты |
| Другие ресурсы | `Ximg`, `Xmat`, SpeedTree parsing / resource resolvers (точные файлы ещё собрать) | Исторические классы и использование в импорте/рендеринге присутствуют | Найти полный список форматов и отделить runtime/render code от parser |

### 2.1 Source-level observations (проверены чтением текущих исходников)

- `NodeFile.Read(byte[])` начинает с `U16 version` и `I32 entityCount`, ограничивает entityCount сверху и формирует отдельный `EntityPose` для каждой сущности, в том числе без mesh. Это полезно для сохранения transform, но само по себе не доказывает полную семантику Entity.
- `SecDat.Read(byte[])` имеет две ветки: GENOMFLE-wrapped и raw. Для raw проверяет размер и минимально возможную длину списка. В том же файле есть writer `SecDat.Write`; его корректность ещё не подтверждена round-trip тестом.
- `LrentdatExtractor` — lightweight extractor refs/resources, не считать его полным Entity reader.
- `WorldFile` содержит исходный буфер и массивы raw/deleted/link data, string table и dirty flags; его XML summary прямо описывает его как reader/editor с move/save bytes. Нужен отдельный аудит методов Read/Save и opaque retention.
- Текущий `TemplateFileReader` — read-only parser; хранит `PropertySetBlob.RawData` и `PropertyRow.RawData`, но выводимое `Value` формируется отдельным `DecodeValue` и требует отдельной проверки на каждом типе. `outerSize` читается и сохраняется в модели, но текущая граница G3Class проверяется через внутренний `objectSize`; корректность outer-size contract ещё не установлена. `codeSize` проверяется на допустимый диапазон файла, но строгая граница всех header/link reads относительно code section требует отдельного теста.
- Текущий `G3PakArchive` имеет read-only summary и публичные Read overloads. Исторический commit с Open/Unpack/Pack API не является доказательством, что эти операции остались в текущем файле/ветке.
- На этом этапе не обнаружен подтверждённый writer для NODE/LRENTDAT как независимый lossless writer. `WorldFile` — кандидат на существующий save path, но его byte-preservation ещё не доказана.

## 3. Уже установленные технические факты (не считать автоматически статусом A)

1. В NODE исправлялась обработка GENOMFLE wrapper/string table, в том числе ошибка entityCount.
2. Для TPLE обнаружена отдельная 6-байтовая обёртка перед стандартным class block.
3. Для TPLE G3Class порядок чтения включает objectVersion, relative payload size, условные legacy/GUID поля, propertyClassVersion и propertyCount. Исправление делалось по сравнению с g3dit ClassUtil/G3Class.
4. После property entries присутствует opaque class-specific tail и проверяется DEADC0DE marker.
5. TPLE → WorldFile bridge переназначает string indices и сохраняет прочие байты; заявленные class-specific remappers охватывают известные collision/vegetation tails.
6. Template lineage использует canonical GUID index; отсутствующие/ambiguous GUID не разрешаются произвольным выбором; циклы и depth limit обнаруживаются.
7. Inheritance chain сейчас доказывает цепочку ссылок RefTemplate, но не семантическое наследование/merge эффективных значений.
8. TPLE bridge и lineage были записаны как partial / ожидающие локальной сборки и проверки на реальных образцах.

## 4. Открытые вопросы / Gap List (первый проход)

- **DEC-GAP-01:** составить полный список всех reader/writer классов по текущему дереву репозитория, включая legacy namespace/project.
- **DEC-GAP-02:** для каждого reader указать вызывающий сервис/команду UI и фактический runtime path.
- **DEC-GAP-03:** сопоставить legacy `Code/Genome FileSystem` readers с текущими `GenomeWorldEditor.Vortice.Formats`; установить дубли и authoritative implementation без удаления legacy.
- **DEC-GAP-04:** найти тестовые проекты, fixtures, golden files и regression coverage.
- **DEC-GAP-05:** установить наличие writer для PRJ/WRLDATASC/SECDAT/LRGEODAT/NODE/LRENTDAT/TPLE/PAK; отдельно указать read-only, partial writer и tested writer.
- **DEC-GAP-06:** проследить полную загрузочную цепочку PRJ → WRLDATASC → SECDAT → LRGEODAT/NODE/LRENTDAT и ProjectContext/WorldImportService.
- **DEC-GAP-07:** проверить diagnostics: silent catch/break, trailing bytes, consumed bytes, bounded sub-readers, unknown versions.
- **DEC-GAP-08:** собрать evidence ссылки и локальные тесты для каждого заявленного структурного/семантического факта.
- **DEC-GAP-09:** для TPLE отдельно проверить outerSize, codeSize, sub-entity links, второй `-1`, внешний DEADBEEF offset/marker на нескольких реальных шаблонах; доказать, что все reads ограничены соответствующими областями.
- **DEC-GAP-10:** проверить каждый `DecodeValue` тип на независимом evidence; не повышать эвристические декодеры до A/B без fixtures и expected values.

## 5. Ограничения текущего аудита

GitHub code search не вернул индексируемых совпадений, а доступный файловый API позволяет читать известные пути, но не выдаёт полный recursive tree. Поэтому этот документ сознательно помечен как предварительный: названия и выводы подтверждены историей коммитов и доступными changelog/patches, но полный перечень файлов и их текущие реализации ещё требуется сверить по рабочему checkout. Никаких отсутствующих файлов/парсеров не объявляем несуществующими на этом основании.

## 6. Следующие действия

1. Получить/прочитать полный recursive tree текущего checkout и выполнить поиск по `BinaryReader`, `BinaryWriter`, `GenomeReader`, `ReadClass`, `Parse`, `Write`, `Save`.
2. Прочитать исходники каждого найденного reader/writer и построить таблицу: file → format → caller → version → diagnostics → tests → round-trip.
3. Сверить с локальными заметками Grok и предыдущими исследованиями; Grok исследует только Gap List.
4. После завершения инвентаризации согласовать DEC-02/03, не меняя существующие parser APIs до фиксации контрактов.

## 7. Definition of Done

DEC-00 закрывается только после полного file-by-file inventory текущей ветки, списка вызовов, тестов, legacy duplicates, writer status и утверждённого Gap List. Этот предварительный документ сам по себе DEC-00 не закрывает.
