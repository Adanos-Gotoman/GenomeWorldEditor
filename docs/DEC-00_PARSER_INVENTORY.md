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
| PAK | `G3PakArchive` / `GenomeWorldEditor.Vortice.Formats/Pak/G3PakArchive.cs`; исторически `Code/Loader/G3PakArchive.cs` | Read-only G3V0 reader; позже добавлялись Open/Unpack/Pack API; PAK подключён к Template catalogue через PakStore | Текущие вызовы, версии/варианты, compression/encryption, writer parity, тесты |
| NODE | `GenomeWorldEditor.Vortice.Formats/World/NodeFile.cs` | GENOMFLE wrapper/string-table support; извлечение mesh/SpeedTree refs; matrix offsets; чтение Entity/Class blocks | Полный inventory полей, bounds/opaque tails, версия, реальные тесты, сохранение |
| SECDAT | `GenomeWorldEditor.Vortice.Formats/World/SecDat.cs` | Reader и string-table decoding присутствуют | Структурные инварианты, варианты, вызовы, тесты |
| LRENTDAT | `GenomeWorldEditor.Vortice.Formats/World/LrentdatExtractor.cs`; исторически `LrentFile` / `LRENT_Base.cs` | Extractor и старый объектный reader; текущая цепочка использует данные слоя и сущностей | Сверить старый и новый reader, writer, block coverage, tails, тесты |
| WorldFile / class blocks | `GenomeWorldEditor.Vortice.Formats/World/WorldFile.cs` | Чтение/запись class blocks, string table remapping; используется как основа для преобразования TPLE property sets | Полный reader/writer contract, byte round-trip, unknown data preservation |
| World index | `WorldIndex` (в Formats); исторически отдельный индексатор | Индекс/сборка данных из NODE/LRENTDAT/SECDAT | Найти актуальные исходники и точки вызова, отделить индекс от парсинга |
| TPLE | `TemplateFileReader` (Entity Admin); исторически `TpleFile` | Read-only TPLE structural parser; headers, refs, property sets; исправлен G3Class порядок полей с version gates; RAW property bytes и PropertySetBlob сохраняются | Текущий путь/полный исходник, типы полей, версии, real-sample coverage, точные parser invariants |
| TPLE ↔ WorldFile | `WorldFile.TryConvertTemplatePropertySet` | Известна дополнительная 6-байтовая TPLE wrapper часть; remap string table и known collision/vegetation tails | Не проверено локальной сборкой/реальным импортом; не является Entity Factory или writer целой Entity |
| Genome container / properties | `GenomeReader` (исторически `GenomeWorldEditor.Vortice.Formats/Mesh/GenomeReader.cs`) | Minimal GENOMFLE + bCAccessorPropertyObject reader, порт Android implementation | Проверить, дублирует ли общий Genome/container core; границы применения и версии |
| Mesh | `XmshParser`, `GenomeReader` | G3 eCResourceMeshComplex_PS parser, порт Android reader | Форматные варианты, bounds, tests, round-trip (если нужен) |
| Actor / animation | `XactParser`, `XmotParser` | XACT FXA parsing; XMOT GENOMFLE/LMA parsing; базовое воспроизведение анимации ограничено | Разделить parser и runtime playback; skeletal/skin coverage; тесты |
| Другие ресурсы | `Ximg`, `Xmat`, SpeedTree parsing / resource resolvers (точные файлы ещё собрать) | Исторические классы и использование в импорте/рендеринге присутствуют | Найти полный список форматов и отделить runtime/render code от parser |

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

## 5. Ограничения текущего аудита

GitHub code search не вернул индексируемых совпадений, а доступный файловый API позволяет читать известные пути, но не выдаёт полный recursive tree. Поэтому этот документ сознательно помечен как предварительный: названия и выводы подтверждены историей коммитов и доступными changelog/patches, но полный перечень файлов и их текущие реализации ещё требуется сверить по рабочему checkout. Никаких отсутствующих файлов/парсеров не объявляем несуществующими на этом основании.

## 6. Следующие действия

1. Получить/прочитать полный recursive tree текущего checkout и выполнить поиск по `BinaryReader`, `BinaryWriter`, `GenomeReader`, `ReadClass`, `Parse`, `Write`, `Save`.
2. Прочитать исходники каждого найденного reader/writer и построить таблицу: file → format → caller → version → diagnostics → tests → round-trip.
3. Сверить с локальными заметками Grok и предыдущими исследованиями; Grok исследует только Gap List.
4. После завершения инвентаризации согласовать DEC-02/03, не меняя существующие parser APIs до фиксации контрактов.

## 7. Definition of Done

DEC-00 закрывается только после полного file-by-file inventory текущей ветки, списка вызовов, тестов, legacy duplicates, writer status и утверждённого Gap List. Этот предварительный документ сам по себе DEC-00 не закрывает.
