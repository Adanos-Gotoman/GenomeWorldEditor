# DEC-00 — Parser Inventory (предварительный аудит)

**Дата:** 2026-12-23  
**Ветка:** `gwe_projectStruct`  
**Статус:** IN PROGRESS — recursive tree и основные parser/writer исходники проверены; caller map и диагностика по всем форматам ещё уточняются.  
**Правило:** это инвентаризация уже существующих результатов, не разрешение переписывать их.

## 1. Проверенные источники

- `docs/DECOMPILATION_ROADMAP.md` — основной план и критерии доказанности.
- `gwe_changelog.txt` — текущие тикеты Entity/Project Admin, производительности, TPLE и редактирования.
- Git history: перенос старых world/PAK readers, GENOMFLE support, TPLE structural parser, TPLE class parsing corrections, TPLE → WorldFile bridge, template lineage.
- Коммиты аудита шаблонов: canonical GUID index, поиск base/child/referencing templates, inheritance chain.
- Последний проверенный HEAD: `96eaff6a68261e38d6d5a1f91e6ffb37b3c0db4d`. Recursive Git tree получен через Git Data API: 186 файлов, truncated=false; в solution ровно три проекта Core, Formats, Wpf.

## 2. Найденные группы существующих readers / parsers

| Область | Найденные реализации / файлы | Что подтверждено историей | Что ещё проверить |
|---|---|---|---|
| PAK | `GenomeWorldEditor.Vortice.Formats/Pak/G3PakArchive.cs`, `Pak/MultiFileStream.cs` | Текущий файл содержит Read overloads, ReadEntry, Find, Open, Unpack и Pack. PakStore использует Read/ReadEntry; WpfResourceResolver также использует архив | Writer Pack существует, но форматная совместимость/round-trip не доказаны; проверить split volumes, compression/encryption и bounds |
| NODE | `GenomeWorldEditor.Vortice.Formats/World/NodeFile.cs` | Текущий исходник имеет `Read(byte[])`, читает version/entityCount, EntityPose (включая сущности без mesh), mesh/SpeedTree refs и matrix offsets; GENOMFLE wrapper/string-table support исправлялся исторически | Полный inventory полей, bounds/opaque tails, version gates, вызывающие сервисы, реальные тесты, наличие отдельного writer |
| SECDAT | `GenomeWorldEditor.Vortice.Formats/World/SecDat.cs` | Текущий исходник читает wrapped GENOMFLE и raw .sec/.secdat; проверяет count bounds и минимальный размер entries. В исходнике присутствует `Write(path, lrents, nodes)` | Проверить writer round-trip, wrapped/raw variants, string-table remap, все инварианты и реальные образцы |
| LRENTDAT | `GenomeWorldEditor.Vortice.Formats/World/LrentdatExtractor.cs`; исторически `LrentFile` / `LRENT_Base.cs` | Текущий extractor извлекает Entity refs, GUID, world matrix, mesh/actor/animation refs. Отдельно существует полноценный `WorldFile` для .lrentdat/.node | Не путать lightweight extractor с полноценным reader/editor. Сверить старый и новый reader, writer, block coverage, tails, тесты |
| WorldFile / class blocks | `GenomeWorldEditor.Vortice.Formats/World/WorldFile.cs` | Текущий исходник описан как GENOMFLE world .lrentdat/.node reader/editor (move/save bytes); хранит исходный Src, Raw, Deleted, Links, string table и offsets; есть string-table serialization и TPLE class bridge | Полный reader/writer contract, byte round-trip, unknown data preservation, все типы class tails |
| World index | `GenomeWorldEditor.Vortice.Formats/World/WorldIndex.cs` | In-memory spatial index Inst и file-key de-duplication, не самостоятельный binary reader | Уточнить полную цепочку создания/инвалидации индекса |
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

Первоначально GitHub code search не вернул совпадений. Позже recursive Git tree был успешно получен через Git Data API (186 файлов, truncated=false). Локальные незакоммиченные файлы пользователя и игровые Data/PAK этим аудитом не охвачены.

## 6. Следующие действия

1. Получить/прочитать полный recursive tree текущего checkout и выполнить поиск по `BinaryReader`, `BinaryWriter`, `GenomeReader`, `ReadClass`, `Parse`, `Write`, `Save`.
2. Прочитать исходники каждого найденного reader/writer и построить таблицу: file → format → caller → version → diagnostics → tests → round-trip.
3. Сверить с локальными заметками Grok и предыдущими исследованиями; Grok исследует только Gap List.
4. После завершения инвентаризации согласовать DEC-02/03, не меняя существующие parser APIs до фиксации контрактов.

## 7. Definition of Done

DEC-00 закрывается только после полного file-by-file inventory текущей ветки, списка вызовов, тестов, legacy duplicates, writer status и утверждённого Gap List. Этот предварительный документ сам по себе DEC-00 не закрывает.

## 8. Проверка текущего дерева и реализаций (2026-12-23)

### 8.1 Состав репозитория

- Recursive tree: 186 файлов, truncated=false.
- Solution содержит 3 проекта: Core, Formats, Wpf.
- В текущем tree нет отдельного test project, каталогов Tests/Fixtures или golden sample files. Это подтверждает отсутствие тестового проекта/фикстур в данном checkout, но не исключает локальные тесты вне Git.
- В текущем tree нет каталога Code/ и старого Code/Loader/G3PakArchive.cs. Исторические реализации следует искать по git history; считать их текущими runtime callers нельзя.
- Новые ParseResult.cs и BoundedBinaryReader.cs добавлены в этой сессии. Они пока не подключены к legacy readers.

### 8.2 Форматные readers — проверенные текущие реализации

| Формат | Реализация | Роль и основные callers | Writer |
|---|---|---|---|
| Genome property core | Formats/Mesh/GenomeReader.cs | GProperty/GPropertyObject; используется XMSH, XSHMAT, XMOT, VertexBlendGraph | Нет |
| XMSH | Formats/Mesh/XmshParser.cs | Parse(byte[]/path), mesh resource/element/streams; AssetImportService, WpfResourceResolver | Read-only |
| XACT | Formats/Mesh/XactParser.cs | Actor/mesh/material references; AssetImportService, WpfResourceResolver | Read-only |
| XACT geometry | Formats/Mesh/XactGeometryParser.cs | Nodes, materials, vertices/UV/normals/indices; AssetImportService, WpfResourceResolver | Read-only |
| XMOT | Formats/Mesh/XmotParser.cs | G3 и legacy animation paths; MainWindow.Animation / animation runtime | Read-only |
| XIMG | Formats/Mesh/XimgParser.cs | Image payload → DDS bytes; WpfResourceResolver | Decode only |
| XNVMESH | Formats/Mesh/XnvmshParser.cs | Navigation mesh → XmshData; AssetImportService | Read-only |
| XSHMAT | Formats/Mesh/XshmatParser.cs | Material/property data; GenomeReader и VertexBlendGraph; AssetImportService / WpfResourceResolver | Read-only |
| SPT | Formats/Mesh/SptFile.cs | SpeedTree data → preview mesh; AssetImportService / WpfResourceResolver | Preview builder, не retail tree writer |
| PAK | Formats/Pak/G3PakArchive.cs, MultiFileStream.cs | G3V0 directory, entries, split-volume stream, extract/read; PakStore, WpfResourceResolver, Archives UI | Pack существует; round-trip не проверен |
| NODE | Formats/World/NodeFile.cs | Entity poses, mesh/SpeedTree refs, vegetation instances; WorldImportService, SectorSaveService | Отдельный writer не найден |
| NODE/LRENTDAT shared | Formats/World/WorldFile.cs, WorldFile.EntityBody.cs | Общий reader/editor: raw entity spans, GUID, transforms, class headers, links, string table; EntityBody читает body/property details | Bytes() сериализует изменения; byte-identical round-trip не доказан |
| LRENTDAT refs | Formats/World/LrentdatExtractor.cs | Lightweight extraction mesh/actor/animation refs; SectorSaveService | Read-only; не заменяет WorldFile |
| SECDAT | Formats/World/SecDat.cs | Wrapped GENOMFLE и raw list variants; ProjectChain, WorldImportService, WorldProxyImportService, WorldCompile, SectorStamp | Write/DropStems существуют; round-trip не доказан |
| TPLE | Formats/World/TemplateFileReader.cs | Read-only GENOMETP structure, entity headers, Property Sets, property rows/raw payload; Entity Admin / Template Browser | Нет writer целого TPLE |
| Project chain | Formats/World/ProjectChain.cs | Читает project/world folder и SECDAT links; используется UncompiledProject / WorldCompile | Отдельный PRJ/WRLDATASC writer не найден |
| Navigation | Formats/World/NavExtract.cs | ReadTree/ReadFiles, free points/routine links; ApplyPointBinds меняет byte[] | Частичная byte patch, не полный NAV writer |
| Sector door | Formats/World/SectorDoor.cs | TryRead door/context bounds; также чтение контекстных данных в save/import helpers | Полный writer не установлен |
| Sector stamp | Formats/World/SectorStamp.cs | Создание/переименование sector; пишет geometry layer и entity stub через шаблонный WorldFile | Partial sector writer |
| World compiler | Formats/World/WorldCompile.cs | Компилирует project sectors, читает WorldFile/SECDAT и записывает итоговые слои | Writer pipeline есть; acceptance не подтверждён этим аудитом |
| Uncompiled export | Formats/World/UncompiledProject.cs | Читает ProjectChain/WorldFile, экспортирует GWEU и индексы/таблицы | Writer собственного GWEU формата, не игровой writer |
| Entity catalog | Formats/World/EntityCatalog.cs | Индекс/карточки GUID и EntityBody | Writer собственного GWEI/index формата, не игровой writer |
| World index | Formats/World/WorldIndex.cs | In-memory spatial/file index, строится import services | Не binary reader/writer |
| Plane world | Formats/World/PlaneWorld.cs | Генерация plane-world output | Writer, не reader PRJ/WRLDATASC |
| Shared cursor | Formats/BinCursor.cs | Little-endian cursor, используется WorldFile/SecDat/XactParser и другими readers | Не parser сам по себе |

### 8.3 Writer inventory

| Формат / output | Текущий writer | Квалификация |
|---|---|---|
| PAK | G3PakArchive.Pack | Writer есть; split-volume/encryption/compression parity и round-trip не подтверждены |
| SECDAT | SecDat.Write | Writer есть; normalizes to GENOMFLE indexed-string-table form; raw input byte identity не ожидается и не проверена |
| NODE/LRENTDAT | WorldFile.Bytes + mutation helpers | Shared serializer с сохранением части исходных RAW spans/blocks; отдельная lossless-гарантия отсутствует |
| TPLE | Полного writer нет | Есть только TPLE PropertySet → WorldFile bridge, не целый TPLE writer |
| PRJ/WRLDATASC | В текущем Formats tree отдельный writer не найден | Gap; проверить project pipeline и локальные tools |
| LRGEODAT / geometry | SectorStamp/WorldCompile helpers | Частичные generated/compiled outputs; требуется отдельный форматный паспорт |
| NAV | NavExtract.ApplyPointBinds | Ограниченная in-place byte patch, не полный writer |
| GWEU / GWEI | UncompiledProject / EntityCatalog | Собственные производные индексы/экспорты, не оригинальные игровые форматы |
| XMSH/XACT/XMOT/XIMG/XSHMAT/XNVMESH/SPT | Полного writer в просмотренных parser-классах нет | Read/decode/preview |

### 8.4 Диагностические риски, подтверждённые чтением исходников

- BinCursor не выполняет централизованную проверку границ для U8/U16/I32/U32/F32; отдельные readers добавляют собственные проверки, другие напрямую индексируют массив.
- WorldFile использует внутренний R : BinCursor; в Open/ReadEntities границы классов в основном определяются текущей позицией, а не дочерним bounded reader.
- NodeFile имеет отдельный bounded reader с EndOfStreamException, но helper-методы vegetation напрямую индексируют byte arrays; truncated tails требуют отдельной проверки.
- TemplateFileReader.Reader имеет Need/Count/Skip/Seek, но строгая граница codeSize/outer class wrapper остаётся открытой.
- XactGeometryParser.R использует BinaryReader; Seek ограничивает конечную позицию длиной файла, а Skip реализован через Seek и может маскировать отрицательный skip clamp-ом.
- SptFile содержит собственный ручной reader; XactParser.R наследуется от BinCursor. Их безопасность зависит от локальных guard-ов.
- Новые DEC-02 классы additive и не мигрировали ни один reader; тестов на них в репозитории пока нет.

### 8.5 Caller map — подтверждённые основные точки

| Caller | Используемые adapters | Роль |
|---|---|---|
| UI/WorldImportService.cs | NodeFile, WorldFile, SecDat, XactActor | Индексация world files и построение сцены |
| UI/SectorSaveService.cs | WorldFile, NodeFile, LrentdatExtractor, SectorDoor | Сбор/изменение/сохранение sector data |
| UI/WorldProxyImportService.cs | SecDat, WorldIndex, resource resolution | Импорт landscape/proxy/cell data |
| UI/ProjectContext.cs | WorldFile | Кэширование/повторное использование прочитанных слоёв |
| UI/PakStore.cs | G3PakArchive | Архивный каталог и чтение записей |
| UI/AssetImportService.cs | XMSH, XACT, XACT geometry, XNVMESH, XSHMAT, SPT | Импорт геометрии/ресурсов |
| UI/WpfResourceResolver.cs | XMSH, XACT, XACT geometry, XIMG, XSHMAT, SPT, PAK | Поиск и декодирование ресурсов для рендера |
| UI/MainWindow.Animation.cs | XmotParser | Просмотр/проигрывание анимаций |
| UI/MainWindow.Archives.cs | G3PakArchive, WorldIndex | UI архива/индекса |
| UI/MainWindow.EntityAdmin.cs / NativeEntityInspector.cs | EntityAdminSource / ProjectContext services | UI инспектора; прямого binary parsing в UI-коде не обнаружено при поверхностной проверке |

Caller map перечисляет подтверждённые основные сервисы; до закрытия DEC-00 требуется пройти все WPF partial classes и найти косвенные вызовы/старые альтернативные пути.

### 8.6 Оставшиеся задачи DEC-00

- DEC-GAP-01: caller map по всем 186 файлам, включая indirect delegates/resource callbacks, довести до полной таблицы.
- DEC-GAP-02: method-level audit каждого parser: versions, block bounds, catch/continue, trailing bytes, unknown blocks, offsets.
- DEC-GAP-03: локальные legacy источники вне текущего tree и Git history сопоставить с authoritative readers; не считать отсутствие Code/ в текущем checkout доказательством отсутствия старого локального кода.
- DEC-GAP-04: подтвердить test/fixture отсутствие локальным checkout; в Git tree тестового проекта нет.
- DEC-GAP-05: проследить PRJ → WRLDATASC → SECDAT → LRGEODAT/NODE/LRENTDAT с фактическими file opens и source provenance.
- DEC-GAP-06: по восьми падавшим LRENTDAT получить локальные sample hashes/diagnostics от Grok и сопоставить с WorldFile bounds.
- DEC-GAP-07: согласовать с Grok format passports и gap-only investigations; не запускать повторный реверс известных структур.
- DEC-GAP-08: DEC-02 contract создан как additive foundation, но его API/тесты/миграция первого reader ещё не прошли локальную сборку и regression validation.
- DEC-GAP-09: после закрытия DEC-00 начать DEC-01 corpus и затем DEC-02/03 integration по Roadmap.


### 8.7 Project load-chain trace — source-level findings

1. ProjectChain.Open(prjPath) requires a sibling .prjdat, extracts printable strings from it, finds a world-name string that also occurs in the raw .prj bytes, then selects the world directory. This is not a full semantic PRJ/PRJDAT decoder; it is a heuristic string-based resolver.
2. It constructs the sector-list path as <world>/<world>.wrldatasc and parses it as line-oriented text: name=true/false. Comment/section lines are skipped. This is a text parser, not a binary WRLDATASC reader.
3. It enumerates *.secdat recursively under the world directory and maps by file stem. Duplicate stems are resolved by comparing path string lengths, not by format identity or an explicit source priority. This behavior needs a deterministic-resolution review.
4. For each enabled/disabled sector entry, it calls SecDat.Read and populates NodeFiles/LrentdatFiles. Parse exceptions are caught and stored in Sector.Note; caller can continue with an incomplete sector chain. This is a partial-result path but it is not represented by ParseResult diagnostics.
5. The inspected ProjectChain source does not open LRGEODAT, NODE or LRENTDAT itself. Downstream WorldCompile/UncompiledProject and WorldImportService/SectorSaveService load these files through separate paths. Thus the intended chain exists across services, but is not yet a single provenance-aware graph.
6. WorldImportService.IndexFolder enumerates all files recursively and independently indexes .node/.lrentdat/.secdat. NODE goes through NodeFile.Read; .lrentdat/.lrent use LrentdatExtractor.ExtractRefs (not WorldFile); SECDAT uses SecDat.Read. The service can therefore produce an index without ProjectChain's active-world/sector enablement semantics.
7. For .lrentdat full entity editing/serialization, ProjectContext and SectorSaveService use WorldFile.Open. The lightweight index path and full-edit path intentionally have different parser depth; reconciliation of their entity counts and references remains open.
8. No dedicated reader for .wrl/.wrldat was found in the Formats tree. WRLDATASC is currently treated as text by ProjectChain. LRGEODAT-specific reader is not established by this pass; generated sector geometry helpers are not equivalent to a general reader.

### 8.8 High-priority structural risks (not yet patched)

- ProjectChain chooses the active world by substring presence in PRJ bytes. A coincidental occurrence can select a wrong world; no token/field boundary is validated.
- ProjectChain's SECDAT duplicate-stem winner uses path length as a proxy for priority. This is not a proven format rule.
- WorldFile.ReadEntities reads entity count and then a link list until a == -1; it has no explicit maximum link count or terminator pre-scan. Truncated files rely on lower-level exceptions; malformed long files can consume excessive work.
- WorldFile.ReadLrentEntity copies 20 creator GUID bytes by direct array indexing before calling a guarded Skip. A truncated creator GUID can throw IndexOutOfRangeException rather than a contextual parse exception.
- WorldFile.ReadClass / PropsBodyEnd calculate class end from a size field and validate it against total file length, but property sub-reads are not bounded to that class end. A malformed property length may move the cursor beyond its declared class body before the final position check.
- WorldFile.Open's lrentdat header property loop reads names, types, sizes and skips payloads through BinCursor; no per-property upper bound or explicit property-count maximum is visible in the inspected code.
- These are audit findings, not proof that valid game samples are parsed incorrectly. Fixes must be paired with malformed-input tests and parity on the existing corpus; do not change production parser behavior blindly.


### 8.9 Дополнительные UI entry points (проверены по текущим исходникам)

| UI entry point | Вызовы / форматы | Назначение |
|---|---|---|
| MainWindow.Projects.cs | ProjectChain.Open, WorldFile, NodeFile, SecDat, WorldIndex, SectorStamp, UncompiledProject, EntityCatalog | Открытие проекта, подготовка raw/decompile каталога, загрузка индексов и project context |
| EntityAdminSource.cs | ProjectChain.Open, SecDat.Read; взаимодействует с WorldFile/NodeFile/WorldIndex и EntityCatalog | Источник данных Entity Admin; не является самостоятельным binary parser |
| MainWindow.SectorData.cs | SecDat.Read, WorldFile.Open, NavExtract.ReadFiles | Список/анализ слоёв и navigation/free-point data |
| MainWindow.World.cs | WorldCompile.Run | Запуск world compiler из UI через Task.Run |
| MainWindow.Saving.cs | SectorSaveService.Write | Сохранение выбранных sector files |
| MainWindow.Landscapes.cs | LandscapePlane.Write, PlaneWorld.Write, WorldProxyImportService | Генерация/импорт ландшафтных данных |
| MainWindow.LandscapeSectors.cs | WorldProxyImportService.ImportSectorsByLandscape | Импорт секторных объектов по ландшафту |
| MainWindow.Archives.cs | G3PakArchive.Open | Открытие PAK в UI |
| PakBrowserWindow.xaml.cs | G3PakArchive-backed entries, XactGeometryParser, XmshParser, XimgParser | Просмотр содержимого PAK и preview ресурсов |
| DecompileWindow.cs | UncompiledProject.Write | Запуск decompile export |
| MainWindow.Animation.cs | XmotParser.Parse, XactActor | Загрузка/просмотр анимаций и actor data |

UI-код преимущественно делегирует parsing в Formats/services, но не все сценарии проходят один общий ProjectContext. Несколько путей (Project Admin, Sector Data, direct Data Browser/import) самостоятельно открывают одни и те же файлы разными adapters. Это объясняет необходимость отдельного DEC-04 World Graph, но не является основанием немедленно сводить все пути в один pipeline.


### 8.10 Method-level parser audit — second pass

This pass checked bounds, count limits, cursor semantics, catch/continue paths and partial reads in the principal world/template/mesh readers. Findings below are source-level; no parser behavior was changed.

| Reader | Confirmed safeguards | Remaining concrete risk / required follow-up |
|---|---|---|
| BinCursor | None centrally; primitive readers directly index the byte array | Skip/Seek accept arbitrary positions; U8/U16/I32/U32/F32 and Latin1 have no bounds checks. Any caller using this base directly must prove bounds locally. This is a shared high-priority risk. |
| GenomeReader | Has PayloadStart/PayloadEnd; Need/Skip/Seek validate against payload end; ArrayCount validates count and payload size | ReadObject catches property parse errors and advances to object end; ReadProperties catches and breaks. This preserves a usable partial object but silently drops diagnostic detail. Need return ParseResult/opaque spans rather than swallowing. |
| NodeFile | Bounded inner reader; entity/class count guards; class property size checks; wrapped exceptions include entity/class position | Vegetation helpers have independent raw-array indexing. They mostly return false on failed pattern match, but need fuzz/truncation coverage. |
| SecDat | Validates minimum length, counts, rough remaining bytes and entry lengths; writer emits normalized container | String table parser returns empty table on invalid offsets/entries and can silently degrade name resolution. Record a diagnostic rather than treating invalid table as valid empty table. |
| TemplateFileReader | Strong Need/Count checks; codeSize validation; G3Class objectEnd validation; property data sizes constrained to object end; seeks to declared object end | Header count/relationship validation and string table envelope assumptions need corpus tests. Unknown property payloads are retained/skipped, which is correct for non-destructive inspection. |
| XMSH | Element/stream counts capped at 10,000; payload end tracked; stream byte count checked; vertex indices validated | Products such as count*3/count*2 are passed to array readers as int; prove no overflow at extreme values and ensure unknown stream types are safely skipped only within payload. |
| XACT | Searches FXA chunk only when candidate end is within file; inner section end checked; individual malformed material parse can be skipped | Broad catch/continue paths can silently omit materials/sections; section parser must prove every read remains within the chunk end, not just file end. Candidate scanning can accept false-positive FXA signatures; expose candidate/selection diagnostics. |
| XACT geometry | File-level seeks clamp to file; declared section end is used to seek past unknown section tails | Skip(n) permits negative values and clamps at file boundaries. BinaryReader.ReadBytes(n) may return fewer bytes without throwing. Several uint counts loop without a configured maximum; validate count × stride against section remaining bytes before allocating/looping. Section-end arithmetic uses int and must be checked for overflow. |
| XMOT | G3 LMA and chunk sizes checked against parent end; exact end-position equality for parsed chunks; string lengths capped at 4096 | Reader uses BinaryReader without an explicit bounded stream per chunk; legacy reader and ReadBytes can accept truncated text as shorter strings. Validate all declared sizes against stream length and parent chunk end; report unknown chunk as partial rather than generic failure where safe. |
| XIMG | Minimum header size, dimensions capped at 8192, payload length checked before decode, at least one mip required | Legacy offset/length parsing uses int arithmetic (dataOffset + dataLength) that should be promoted to long/checked. DDS/G3IMG branches need fixture coverage for malformed mip chains and unsupported compression. |
| XNVMESH | Header bounds, vertex/triangle payload byte calculation and triangle index range checks | Index width/offset detection is heuristic; ReadIndex assumes caller has already proven bounds. Add explicit stride and multiplication overflow checks at the helper boundary. |
| XSHMAT | Top-level parse catches selected malformed-data exceptions and retains hints from byte scanning | Catch-all around GenomeReader and string scanning intentionally degrades to hints but currently has no diagnostic severity/source offset. Keep best-effort hints but distinguish parse failure from valid sparse material. |
| SPT | Token/count checks for branch, leaf, tex-map structures; bounded string length in the main reader | Main reader R has no Need checks on primitive reads; PeekI32/I32/F32/U8 directly index. Some later block parsing catches and continues, potentially losing a branch/light/LOD. BuildPreview catches all and returns null, hiding root cause. Needs diagnostics and malformed fixture suite. |

### 8.11 Priority ordering from the second pass

1. P0 shared primitive safety: do not make BinCursor globally strict without parity tests; introduce bounded readers at format boundaries and migrate call sites incrementally.
2. P0 partial parse visibility: replace silent catch/break/return-null paths in GenomeReader, XACT, XSHMAT and SPT with structured diagnostics while retaining current best-effort output.
3. P1 chunk-boundary correctness: XACT geometry, XMOT and XMSH must use child readers bounded to the declared chunk/element, not merely the whole file.
4. P1 count and arithmetic safety: validate uint counts, count × stride, offset + length and end-position arithmetic using checked/long operations before loops, allocation or seeks.
5. P2 evidence-driven validation: introduce test project and malformed/valid fixture corpus before behavior-changing refactors. Preserve hashes and parse summaries for the known eight failing LRENTDAT files.

No production parser was modified in this pass. These findings do not establish that valid game assets fail; they identify cases where malformed input, truncation or unknown versions may be misread or silently degraded.


### 8.12 Writer / compile pipeline audit — concrete findings

| Writer / pipeline | Source-level observation | Risk / required action |
|---|---|---|
| G3PakArchive.Pack | Directory entry name length is emitted with BinaryWriter.Write((ulong)nameBytes.Length), while the same file's Cursor.ReadString reads a 32-bit length followed by name bytes and a NUL byte. | **Potential self-incompatibility confirmed from the paired writer/reader code.** Before changing, build a tiny one-file archive and run it through this exact reader plus a known game archive/tool. This is a high-priority writer regression candidate. Also Pack currently emits uncompressed entries and no split-volume support; it must not be presented as a retail-compatible general writer until verified. |
| SecDat.Write | Entry references are serialized as ushort string-table indices, but names.Count is not capped to 65,535 before indices are cast to ushort. | More than 65,536 names wraps indices and corrupts references. Add an explicit count guard and tests; preserve the current output for valid counts. |
| WorldFile.Bytes | When rebuilding the string table, each Latin1 byte length is cast to ushort without checking; header/table offsets and output length are int/uint conversions. | A string over 65,535 bytes can be silently truncated in the length field while all bytes are written. Add a preflight validation and checked offset conversions. Also verify Raw/Deleted/Ents/Links cardinality invariants before serialization. |
| SectorStamp.Create | Template paths for .sec/.lrent/.lrentdat/.lrgeo/.lrgeodat are hard-coded to D:\\Data\\Data\\Projects_compiled\\... | The feature is machine- and installation-specific. Templates must be resolved from project/game configuration or explicit template source; do not silently substitute another game version. It also creates the destination directory and writes multiple files before enabling the world list, so failure midway can leave a partial sector; add transactional staging/rollback. |
| WorldCompile.Run | Per-source static compile catches generic exceptions, logs “Compile skip” and continues; InvalidDataException/InvalidOperationException are rethrown. | Output can be partial while pipeline still completes. Report must expose skipped source files and final status must distinguish complete from partial. Ensure no partial result can be mistaken for successful complete compilation. |
| UncompiledProject / EntityCatalog | GWEU/GWEI are derived project artifacts, not original game formats. | Keep provenance/version/schema explicit; never use their presence as proof of retail decompilation fidelity. |

### 8.13 Writer audit implications

- Writer existence is not evidence of format correctness. The PAK writer/read-back mismatch is a concrete reason to require round-trip gates.
- Before any destructive writer changes, establish fixtures and define invariants: byte-identical where possible; semantic equality where normalization is expected; retail tool/game acceptance as a separate gate.
- Writer fixes should be isolated from parser hardening. Do not mix PAK/SECDAT/WorldFile output changes into the first bounded-reader migration.


### 8.14 First low-risk writer hardening (2026-12-23)

Two silent-corruption cases were fixed without changing output for valid inputs:

- `SecDat.Write`: string table indices are UInt16. It now rejects more than 65,536 names before serialization and calculates the table offset with checked arithmetic. This preserves the full legal index range 0..65,535.
- `WorldFile.Bytes`: when rebuilding a string table, it now preflights every Latin1-encoded string and rejects entries longer than 65,535 bytes before writing the table. Previously the UInt16 length could wrap while the full payload was still emitted.

Commits:
- `396ae376` — SECDAT index range guard.
- `3ffe9627` — WorldFile string byte-length guard.

Validation status: source-level review only; no local .NET build or fixture tests were run in this session. These guards are intentionally narrow and preserve serialization for inputs within the existing on-disk limits.

### 8.15 PAK writer disposition

The current `G3PakArchive.Pack` must be treated as **experimental / unverified**, not as a retail PAK writer. It emits a flat count + entry sequence, while the paired reader's `ReadDir` expects a recursive directory record (FILETIME fields, attributes, directory name, child-directory count, file count, and per-file metadata). The writer's header layout also does not mirror the reader's parsed header fields. The previously noted UInt64-vs-UInt32 name-length discrepancy is only one part of this mismatch.

No attempt was made to patch the PAK writer from assumptions. Required next step is a minimal fixture generated by the writer, then an exact read-back attempt and comparison against a known retail PAK directory record. Until that is done, do not use `Pack` to create project/game archives.


### 8.16 WorldFile bounded-read hardening for truncated LRENTDAT (2026-12-23)

The local DEC-01 evidence report established that the eight tableOff=0 LRENTDAT samples are truncated/corrupt inputs, not evidence for a new valid tableless string encoding. Their missing string table must not be guessed from stringtable.bin or a neighboring NODE.

A narrow WorldFile-only hardening was committed:
- The private WorldFile cursor now checks remaining bytes before U8/U16/I32/U32/F32 reads.
- Its Skip rejects negative counts and reads beyond EOF.
- Length-prefixed string payloads are checked before decoding.
- Direct creator-GUID and entity-GUID array copies now validate the source range first.
- Truncated inputs now fail with InvalidDataException containing the absolute cursor offset, requested byte count and parsing context, instead of leaking IndexOutOfRangeException.

Commit: 3ce40956.

This does not claim that damaged samples are recoverable or semantically parseable. It improves failure determinism and diagnostics while leaving valid-file field decoding and the shared BinCursor behavior unchanged.

Validation status: source review only; no local .NET build or run against Grok's eight local sample files was performed in this session. Next regression check must run the eight SHA-256-pinned files and confirm a bounded InvalidDataException, then open the known-good CPT control sample and confirm the same entity/table counts as before.


Additional WorldFile writer preflight (commit 5e611952): when TableChanged, Bytes now also rejects more than 500,000 entries, matching the current reader's declared upper bound. This prevents writing a table that the same parser would later refuse. Source review only; regression/build still pending.


Additional WorldFile nested-boundary hardening (commit 5486d126): class property bodies now run under a temporary cursor limit derived with 64-bit offset arithmetic. Property payloads cannot cross the declared class body even when bytes remain later in the file; negative payload sizes and excessive property counts are rejected. The cursor restores its parent limit after the class body, then the existing class-end/sentinel check remains in force. This is source-reviewed only and must be checked against the known-good CPT sample plus the eight truncated samples before being treated as regression-safe.


### 8.17 G3V0 streamed-header consistency fix (2026-12-23)

DEC-01 records a retail PAK volume whose signature is at byte offset 4 (the first four bytes are the version field). The byte-array reader already expects this layout, but the path used by Read(string)/Read(Stream) called ValidateHeader with the opposite interpretation: it treated the first four bytes as the magic and rejected the retail sample. The stream path also read its directory-end bound from offset 48, while Read(byte[]) defines volumeSize at offset 40.

Commit `51920efd` aligns ValidateHeader with the existing byte-array reader (signature at offset 4) and makes Read(Stream) use the same UInt64 volumeSize at offset 40. It also rejects volume sizes outside the supported signed stream range or smaller than the bytes already read for the header. No directory record parsing or PAK writer behavior was changed.

Validation status: source-level consistency check only. The retail Projects_compiled.pak33 and a known-good smaller PAK must be opened through both Read(path) and Read(byte[]) and produce matching entry counts/logs before this is considered validated. The recursive ReadDir format and Pack writer remain separate unresolved audit items.
