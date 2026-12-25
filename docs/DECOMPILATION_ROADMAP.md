# Gothic 3 Decompiler — единый технический план

**Рабочая ветка:** `gwe_projectStruct`  
**Владельцы:** ChatGPT — архитектура/интеграция/Entity Admin; Grok — локальный reverse engineering оригинальной игры; пользователь — владелец среды и acceptance.  
**Правило:** существующие результаты и знания сохраняются. Никакой повторный реверс «с нуля» без конкретного пробела или противоречия.

## 0. Цель продукта

GenomeWorldEditor должен стать полноценным инструментом декомпиляции, исследования, изменения и обратной сборки миров Gothic 3.

Под «декомпиляцией» понимаем не только отображение сцены, но все уровни:
1. Извлечение и каталогизация оригинальных файлов/ресурсов.
2. Структурный разбор контейнеров, блоков, версий, таблиц и ссылок.
3. Семантическое декодирование Entity, Property Sets, шаблонов и ресурсов.
4. Построение единого связанного графа мира.
5. Безопасное редактирование с сохранением неизвестных данных.
6. Обратная сериализация в оригинальные форматы.
7. Проверка повторным открытием GWE и оригинальной игрой.

Не ставить искусственную цель «100%» без определения знаменателя. Неизвестные/редкие варианты формата могут оставаться явно помеченными RAW.

## 1. Принципы и правила достоверности

### 1.1 Статусы доказанности
Статус назначается отдельно для контейнера, структуры блока и семантики каждого поля:
- **A — независимо подтверждено:** сверено с независимой реализацией/документацией или известным оригинальным кодом, плюс регрессионный тест.
- **B — подтверждено образцами:** повторяемо на нескольких реальных игровых файлах/вариантах и покрыто тестом.
- **C — гипотеза:** есть объяснение, но недостаточно независимых доказательств или образцов.
- **R — RAW/opaque:** границы/размер известны, смысл неизвестен; байты сохраняются точно.
- **U — неизвестно:** структура или границы не установлены.

Успешное чтение одного файла само по себе не доказывает правильность формата. Статус A/B должен иметь ссылки на evidence и тесты.

### 1.2 Обязательные запреты
- Не выдавать частичный разбор за полный.
- Не пропускать неизвестные поля/хвосты молча.
- Не угадывать enum/type/смысл поля по одному значению.
- Не разрешать ambiguous GUID выбором первого результата.
- Не терять порядок блоков, padding, sentinels, opaque bytes и повторяющиеся поля.
- Не изменять оригинальные игровые Data/PAK/DLL/проекты.
- Не переписывать уже работающий parser без доказанной причины и сравнения поведения.
- Не коммитить игровые бинарники, PAK, DLL, пользовательские проекты или большие sample-файлы.

### 1.3 Метрики качества
Для каждого формата вести отдельно:
- coverage: число файлов/вариантов/классов, которые распознаны;
- structural correctness: число структур, прошедших инварианты и тесты;
- semantic coverage: доля полей с доказанным типом/значением;
- opaque coverage: объём и число блоков, сохранённых RAW;
- round-trip: byte-identical либо структурно эквивалентная запись без изменений;
- mutation validation: изменённые копии успешно читаются;
- game validation: результат проверен оригинальной игрой.
Не сводить это к одному проценту.

## 2. Распределение ответственности

### 2.1 ChatGPT — архитектор, интегратор, Entity/Project Admin
- Ведёт архитектуру общей модели мира/Entity/Template/Resource.
- Аудирует существующие реализации и связывает их с evidence Grok и предыдущими результатами.
- Определяет reader/writer contracts, DTO и API, не дублируя format-specific reverse engineering.
- Реализует общую модель, индексы/разрешение ссылок, диагностику, интеграцию и Entity/Project Admin.
- Разрабатывает тестовую стратегию, differential/round-trip тесты и проверяет изменения Grok.
- Отвечает за сохранение работающих world import/save/render/terrain/collision pipelines.
- Не меняет подтверждённые форматы на основании догадок.

### 2.2 Grok — локальный reverse engineering оригинальной игры
Grok работает на пользовательской машине и имеет доступ к установленной Gothic 3, Data, PAK, DLL, ресурсам, оригинальным инструментам и локальным исходным проектам. Это его основное преимущество.

Его задачи:
- Систематизировать уже выполненный reverse engineering, заметки, найденные структуры, исходные ссылки и существующие реализации. **Не начинать известные форматы заново.**
- Сопоставлять код GWE с оригинальными DLL/классами/методами, g3dit и другими доступными независимыми реализациями.
- Использовать реальные игровые образцы разных классов/версий, а не только синтетические данные.
- Исследовать только конкретные пробелы, конфликты, неизвестные Property Sets, типы, tails, ссылки и варианты сериализации, выявленные DEC-00/аудитом.
- Готовить паспорта форматов и таблицы доказательств, указывать offsets, размеры, версии, примеры и неопределённости.
- При согласованном контракте реализовывать назначенные format-specific парсеры/декодеры/тесты в выделенных файлах.
- Не менять общую Entity model, writer contracts, UI и файлы, назначенные ChatGPT, без координации.

Grok не должен просто присылать выводы в чат: результаты исследований и ссылки на evidence должны попадать в репозиторий в `docs/re/<format>/`. Игровые бинарники и проприетарный контент в репозиторий не копировать.

### 2.3 Пользователь — владелец среды и acceptance
- Предоставляет локальный путь Data/игры и выполняет скрипты/тесты Grok при необходимости.
- Запускает локальные сборки GWE, проверяет UI, реальные игровые файлы и поведение в Gothic 3.
- Передаёт логи, скриншоты и итоги проверок.
- Подтверждает acceptance для операций, которые нельзя достоверно проверить без локальной игры.
- Все эксперименты с записью — на копиях проекта.

### 2.4 Координация
- Одна рабочая ветка: `gwe_projectStruct`.
- Перед параллельной работой назначать владельца и точные файлы/папки.
- Два агента не редактируют один файл одновременно.
- ChatGPT сначала публикует контракт/задачу; Grok исследует/реализует назначенную часть; ChatGPT интегрирует и проверяет.
- Если Grok обнаружил архитектурную проблему, сначала evidence + предложение, затем согласование, а не скрытая перестройка общего кода.
- Все выводы и статусы фиксируются в документах, а не только в чатах.

## 3. Архитектура декомпилятора

### 3.1 Binary/container core
Единые безопасные примитивы:
- bounded reader/writer и ограниченные sub-readers;
- endian, offsets, relative/absolute pointers;
- строки, string tables и remapping;
- GenomeFile/container wrappers;
- version gates, magic, sizes, sentinels;
- диагностические ошибки с file, format, offset, version, block path;
- opaque payload с исходными bytes, offsets, sizes и порядком.

Вложенный reader не может читать за границей своего блока. При ошибке парсер сообщает точную позицию и не маскирует потерю синхронизации.

### 3.2 Format adapters
Отдельные оригинальные readers/writers для PRJ, WRLDATASC, SECDAT, LRGEODAT, NODE, LRENTDAT, TPLE, PAK и ресурсных форматов. DTO допускаются только как in-memory representation; экспорт остаётся в оригинальные форматы игры.

### 3.3 Semantic model
Независимая от WPF/рендерера модель:
- Project, World, Sector, Layer;
- Entity, EntityHeader, Transform;
- Component/PropertySet/Property;
- Template и TemplateReference;
- Resource/Material/Texture/Animation/Collision;
- Reference, Provenance, ParseDiagnostic, OpaqueBlock.

Каждое поле хранит source file, version, byte range (где применимо), исходные bytes, decoded value, decoder/status и diagnostics.

### 3.4 Индексы и resolution
Централизованные индексы GUID, Parent/Children, Creator, Template, Resource, Sector, source layer. Состояния ссылок: resolved / missing / ambiguous / invalid. Индексы имеют явную инвалидацию при смене проекта, изменении, Undo/Redo и обновлении слоя.

### 3.5 UI
Entity Admin и Project Admin — представления общей модели. Никакой независимой бинарной интерпретации в UI. RAW и гипотезы видны пользователю и не выглядят как подтверждённые свойства. Долгие операции async, cancellable, с прогрессом.

### 3.6 Writer и validation
Reader и writer используют согласованные схемы. Сохранение неизменённого файла проверяется отдельно от изменения. Неизвестные данные должны переживать round-trip. Для редактирования использовать копии и атомарную запись.

## 4. Этапы работ

### PHASE 0 — Сохранение знаний и аудит (DEC-00)
**ChatGPT lead; Grok consulted**
- Инвентаризировать все существующие parser/writer классы, проекты, точки вызова, версии и тесты.
- Связать каждую реализацию с прежними исследованиями, коммитами, тикетами и известными оригинальными реализациями.
- Отметить подтверждённые/неподтверждённые места; выявить дубли и несовпадения.
- Никакого повторного реверса, пока не найдена конкретная неизвестность/противоречие.
**Выход:** Parser Inventory и Gap List.

### PHASE 1 — Evidence corpus и паспорта форматов (DEC-01)
**Grok lead; пользователь предоставляет локальную среду; ChatGPT задаёт схему**
- Сформировать manifest образцов из локальных Data/PAK/проектов: относительный путь, формат, размер, SHA-256, версия/класс, ожидаемый parser.
- Не копировать содержимое в репозиторий.
- Создать паспорта: структура, offsets, sizes, version gates, string table, sentinels, ссылки, opaque ranges, evidence, confidence, тест.
- Переиспользовать прежние знания и ссылки на g3dit/оригинальные DLL; повторное исследование только по gap list.
**Выход:** evidence matrix и format passports.

### PHASE 2 — Parse diagnostics и бинарные контракты (DEC-02/03)
**ChatGPT lead; Grok исследует конкретные спорные структуры**
- Единый parse result: success/partial/failure, consumed bytes, opaque bytes, warnings/errors.
- Проверить bounded reads, wrapper, string tables, offsets, version gates.
- Исключить silent catch/break и ложный статус success.
- Unit/regression tests на обрезанные файлы, неправильные размеры, неизвестные версии и вложенные блоки.
**Выход:** надёжное ядро без скрытых потерь.

### PHASE 3 — Полный граф мира (DEC-04)
**ChatGPT lead; Grok проверяет оригинальные ссылки/форматы при gap**
- Доказать цепочку PRJ → WRLDATASC → SECDAT → LRGEODAT/NODE/LRENTDAT.
- Установить provenance каждой сущности и слоя.
- Сверить количества сущностей, распределение по секторам/слоям, disabled/missing layers.
- Сохранить уже работающие вставку, сохранение, повторное открытие, terrain и collision.
**Выход:** точный World Graph и отчёт несоответствий.

### PHASE 4 — Универсальная Entity schema (DEC-05)
**ChatGPT lead; Grok reverse engineer unknown Property Sets**
- Разделить структурный Entity Header и семантику компонентов.
- Доказать базовые типы и контейнеры, массивы, GUID, строки, vectors, enums.
- Неизвестные поля сохранять RAW.
- Разрешать Parent/Children/Creator и resource links с явным состоянием.
- Проверить статические, динамические объекты, NPC и объекты без visual.
**Выход:** единая Entity model, property registry и evidence.

### PHASE 5 — Template Engine и наследование (DEC-06)
**ChatGPT интегрирует; Grok исследует специфичные оригинальные правила**
- Проверить GENOMFLE/GENOMETP wrapper, string tables, G3Class, helper/reference headers.
- Установить различия шаблона и экземпляра.
- Разделить фактическую RefTemplate chain и семантическое наследование значений.
- Разрешать canonical GUID только при уникальном результате.
- Сравнить template и instance: inherited/overridden/missing только после доказательства правил.
- Проверить NPC, static, dynamic и helper/editor templates.
**Выход:** Template Engine с происхождением каждого значения; Entity Factory пока не пишет в мир без проверенного writer.

### PHASE 6 — Ресурсы и игровые подсистемы (DEC-07)
**Grok исследует оригинальные зависимости; ChatGPT интегрирует**
- Mesh, collision, material, texture, animation, SpeedTree, navigation и эффекты.
- Связи Entity → resource → material → texture/animation.
- Разделить форматный парсер и runtime rendering.
- Анимированные материалы проверять отдельно от наличия текстуры.
- Сохранить существующий collision pipeline и оригинальные collision shapes.
**Выход:** проверенный resource dependency graph.

### PHASE 7 — Lossless round-trip pilot (DEC-08)
**ChatGPT lead; Grok проверяет оригинальную сериализацию**
- Выбрать реальные NODE, LRENTDAT и TPLE.
- read → write unchanged → reopen.
- Требовать byte-identical там, где формат это допускает; иначе формально описать нормализацию и сравнить семантическую/структурную эквивалентность.
- Проверить unknown chunks, порядок, padding, sentinels, string remapping и offsets.
- Любой потерянный байт/блок блокирует объявление writer готовым.
**Выход:** первые доказанные round-trip writers.

### PHASE 8 — Entity Factory и безопасное редактирование
**ChatGPT lead; Grok помогает с неизвестной сериализацией**
- Создавать Entity из оригинального TPLE/шаблона, не использовать случайные donor entities.
- Формировать GUID, header, component blocks, string refs и внутренние ссылки по доказанным правилам.
- Начать с простого static entity, затем dynamic, затем NPC.
- Вставка в выбранный sector/layer и оригинальный NODE/LRENTDAT.
- Undo/Redo, атомарное сохранение, повторное открытие, проверка игрой.
**Выход:** поддержанные классы Entity Factory с тестами.

### PHASE 9 — Entity Admin / Project Admin
**ChatGPT lead**
- Inspector поверх semantic model: Header, GUID, Parent, Creator, Source, Template, Transform, Components.
- Навигация по ссылкам и шаблонам, поиск по GUID/имени/типу/сектору.
- Статусы decoded/RAW/hypothesis и происхождение данных.
- Редактирование только подтверждённых полей.
- Интеграция выбора viewport/tree/inspector без отдельного парсинга.
**Выход:** UI как полноценная оболочка декомпилированной модели.

### PHASE 10 — Полная валидация и release gates
- Регрессионный корпус по форматам/вариантам.
- Сравнение с независимыми реализациями там, где доступны.
- Сценарии полного мира, сложных NPC, статических/динамических объектов, ресурсов и коллизий.
- Проверка исходного мира, изменённой копии и запуска в оригинальной игре.
- Публиковать coverage, semantic coverage, RAW, errors, round-trip и game validation раздельно.
**Выход:** честная матрица возможностей и ограничений GWE.

## 5. Первые задачи (актуальный старт)

1. **DEC-00 — Parser Inventory (ChatGPT):** список всех существующих reader/writer, файлов, форматов, вызовов, статуса, тестов и известных ограничений.
2. **DEC-00R — Knowledge Recovery (Grok):** собрать уже выполненный reverse engineering и ссылки на оригинальные DLL/классы/методы; не повторять исследование, а найти только пробелы/противоречия.
3. **DEC-01 — Local Corpus Manifest (Grok + user):** инвентаризация реальных образцов локально, SHA-256, размер, тип/вариант; никаких бинарников в git.
4. **DEC-02 — Parse Diagnostics Design (ChatGPT):** предложить общий контракт результатов разбора и диагностики, не ломая существующие API до согласования.
5. **DEC-03 — Binary Contract Audit (ChatGPT + Grok):** сверить общий reader/wrapper/string tables с уже известными доказательствами.
6. После DEC-00/01 утвердить Gap List и назначить точечный reverse engineering.

## 6. Format passport — обязательный шаблон

Каждый `docs/re/<format>/README.md` должен содержать:
- Scope и версии/варианты.
- Источники знаний: прежние коммиты/тикеты, независимые реализации, оригинальные DLL/методы.
- Локальные sample manifest: относительный путь, SHA-256, размер, класс/вариант.
- Структуру блоков: offset, size, type, endian, alignment, sentinel.
- String tables и remapping.
- References/GUID semantics.
- Known fields и decoder status (A/B/C/R/U).
- Opaque/unknown ranges.
- Parse invariants и failure cases.
- Regression tests и round-trip status.
- Open questions / gaps.
- История изменений.

## 7. Definition of Done

Форматный тикет можно закрыть только если:
1. Есть format passport и перечисленные реальные образцы.
2. Есть тесты на нормальный, граничный и ошибочный случаи.
3. Нет молчаливой потери/пропуска данных.
4. Статус каждого спорного поля указан.
5. Round-trip заявлен только после отдельного теста.
6. Build выполнен; результаты и ограничения записаны.
7. При необходимости пользователь подтвердил GWE/game behavior.

Функциональный тикет Entity Admin закрывается только после корректной модели, навигации, сохранения/Undo при изменениях и регрессии на реальных сущностях.

## 8. Безопасность и совместимость
- Data/PAK/DLL и пользовательские проекты локальны и read-only.
- Любая запись выполняется только в копию.
- Не коммитить игровые бинарники, дампы, DLL и приватные проекты.
- Не менять .sln/.csproj/NuGet без отдельного согласования.
- Не удалять legacy parser до доказательства parity на корпусе.
- Не менять работающие terrain/collision/world-save механизмы без отдельных тестов.
- Рабочая ветка — `gwe_projectStruct`.

## 9. Актуальные подзадачи DEC-04 (2026-12-23)
| ID | Владелец | Статус | Результат |
|---|---|---|---|
| DEC-04-PRJ-01 | Grok | Первый проход готов | `docs/re/prj/README.md`: один уникальный комплект PRJ/PRJDAT, измеренные offsets и SHA-256. Не повторять. |
| DEC-04-PRJ-02 | ChatGPT | OPEN | Структурно читать gCProject.ActiveWorld и список миров PRJDAT через GENOMFLE; проверять границы, индексы, класс, тип свойства и неоднозначность; сравнить с контрольным комплектом и malformed cases. Не объявлять общий формат доказанным. |
| DEC-04-PRJ-03 | Grok | BACKLOG | После текущей работы ВКС: только поиск независимых вариантов и retail PAK, если доступны; локальная проверка нового reader. |
| DEC-04-WORLD | ChatGPT + Grok | OPEN | WRL/WRLDAT/WRLDATASC: сверить существующие паспорта перед назначением gaps; интегрировать подтвержденные связи в World Graph. |

PRJ-02 не требует повторного исследования PRJ-01. До acceptance сохранять ограничения первого прохода и не менять writer по догадкам.

DEC-04-PRJ-02 implementation update: commit `3c45aa9` replaces ASCII scanning with bounded structural reading for the measured compiled variant. Status: implemented, acceptance pending (build, real control pair, malformed cases). Unknown variants fail explicitly. Writer unchanged.


### INS-09 — Logical NPC grouping in Sector Data (2026-12-23)
- Implementation: commit `b0e892e` groups renderable items under the nearest ancestor carrying `gCNPC_PS`, using GUIDs and parent links from the source layer.
- NPC row displays the entity name (or GUID-based fallback), component count and source entity transform; render assets are indented one level below.
- Non-NPC rows remain unchanged. No relationship is inferred when GUID resolution is missing or ambiguous.
- Status: IMPLEMENTED, acceptance pending local build and visual check against a known NPC with body/head components.

### INS-09b — Collapsible NPC component groups (2026-12-23)
- Commit `7869337` makes logical NPC rows expandable with the existing folder disclosure arrow.
- Component rows are not inserted into the visible list until the NPC is expanded; collapsed state is the default.
- Toggling uses the already cached payload and does not reread the source file.
- Status: IMPLEMENTED, acceptance pending local build and UI check.

### INS-09c — Class-agnostic multi-part entity groups (2026-12-23)
- Commit `f5205d3` generalizes the collapsed group row from `gCNPC_PS` to any logical owner with confirmed parent links and decoded property sets.
- Requires at least two renderable scene items per owner; single-item entities remain flat.
- Missing/ambiguous GUID or parent relationships are not guessed. Expansion remains lazy and reads from the existing payload cache.
- Status: IMPLEMENTED, acceptance pending local build and representative checks for NPC and at least one non-NPC multi-part entity.

 
## 10. Координация после template/workspace passports (2026-12-23)
| ID | Владелец | Статус | Результат / следующий шаг |
|---|---|---|---|
| DEC-01-WKS | Grok | Первый проход готов | `docs/re/wks/README.md`; один локальный WKS, общий формат не доказан. |
| DEC-01-WKSDAT | Grok | Первый проход готов | `docs/re/wksdat/README.md`; один 30-byte sample + byte-identical Workspace.pak copy. |
| DEC-01-DB | Grok | Первый проход готов | `docs/re/db/README.md`; loose/pak DB + DBDAT evidence; различие списков остаётся open. |
| DEC-06-LRTPL-PASSPORT | Grok | Первый проход готов | `docs/re/lrtpl/README.md`; 325 LRTPL/LRTPLDAT и 328 LRTPLDATASC, без reader и round-trip. |
| DEC-06-LRTPL-EVIDENCE | Grok | COMPLETE — commit `1715c83` | Независимая сверка: 6124 GUID совпали с helper header 0, 2 mismatch, 17 нечитаемых TPLE, 4 missing filename; duplicate/case/Latin1 варианты задокументированы. См. `docs/re/lrtpl/LRTPL_GUID_EVIDENCE.md`. |
| DEC-06-LRTPL-CATALOG | ChatGPT | IMPLEMENTED / ACCEPTANCE OPEN | `LrtplTemplateCatalog.Read`: read-only разбор строк, UTF-8/Latin-1, сохранение raw GUID/N/filename/line, проверка имени вместе с helper GUID, диагностика missing/mismatch/unreadable/ambiguous и duplicate list refs. Commit `8cf22ba`. Build + контрольный корпус + malformed regression pending. UI integration remains separate.
| DEC-04-PRJ-02 | ChatGPT | IMPLEMENTED / ACCEPTANCE OPEN | Структурный reader в `ProjectChain`; build, контрольные PRJ/PRJDAT и malformed regression ещё не подтверждены пользователем. |

Паспорта WKS/WKSDAT/DB/LRTPL — это результаты первого прохода, не завершённые форматные реализации. Для LRTPL GUID evidence завершён, но reader/writer и round-trip отсутствуют; смысл N остаётся неизвестным. Grok после завершения GUID evidence перешёл к первому проходу `.lrgeo`; ChatGPT независимо делает read-only LRTPL catalog. Не блокировать Grok повторным PRJ-реверсом.


### DEC-07-LRGEO (Grok, active)
- По синхронизации с пользователем на 2026-12-23 Grok завершил DEC-06-LRTPL-EVIDENCE (commit `1715c83`) и перешёл к первому проходу паспорта `.lrgeo` с локальным корпусом.
- Не дублировать исследование `.lrgeo`. После появления паспорта проверить его выводы против `SectorDoor` / `SectorStamp` и назначить только конкретные integration gaps.


### DEC-06-LRTPL-CATALOG implementation (2026-12-23)
- Added `GenomeWorldEditor.Vortice.Formats/World/LrtplTemplateCatalog.cs` in commit `8cf22ba`.
- Read-only parser for `[TemplateList]` / `{guid}:N=file.tple`; strict UTF-8 with Latin-1 fallback; preserves raw line, source line number, GUID, raw and parsed N, filename and source path.
- Resolves only when listed filename and helper-header GUID agree. Filename/GUID mismatch, unreadable file, missing name, name-mismatch candidate, ambiguous GUID and duplicate list references are surfaced as diagnostics; no arbitrary candidate is selected.
- `N` is retained but its meaning is not interpreted. No writer and no existing TPLE loading path was replaced.
- Status: implementation present; build and corpus/malformed acceptance pending. UI integration is a later task.

- Performance refinement, commit `8d6b0ba`: catalog now parses listed sibling TPLE files first and builds the full folder GUID index lazily only when a listed filename is absent. This avoids eagerly parsing every unrelated / `_deleted` TPLE for normal layers. Build and corpus acceptance remain pending.

- VFS/PAK source overload added in commit `dedfeec` (resolver correction `a7f8ce9`): callers can supply list bytes, sibling template path keys and an on-demand byte reader. The catalog is no longer restricted to loose filesystem paths; WPF/PakStore wiring is still pending.

### DEC-06-LRTPL-CATALOG — browser UI first pass
- Added `TemplateLayerBrowserWindow` and `MainWindow.TemplateLayers.cs`; menu entry `Tools → Template Layers...` opens a read-only layer/reference browser using current loose Data and loaded PAK indexes.
- The window lists `.lrtpldatasc` layers, displays filename/N/status/GUID/diagnostics, and uses the source-agnostic catalog API. Layer parsing runs off the UI thread and is serialized to avoid concurrent archive reads; stale selection results are discarded.
- Commits `70dd54e`, `7abf81a`, `fd06380`, `9326d4a` (plus filename qualification fix `b00fa09`). Status remains IMPLEMENTED / ACCEPTANCE OPEN until Windows build and real Data/PAK visual checks.

- Follow-up `Template Layers → TPLE` inspection, commits `a4d64fa` / `ca7ddf6` / `d427ddd`: selecting a verified list entry now parses and caches its TPLE off the UI thread, then displays each header, GUID/reference, flags, property-set names, decoded property values/previews, raw payload sizes and parser warnings. Unverified/mismatched/missing entries remain non-openable and show advisory candidates only. Details are scrollable.
- `TemplateFileReader.Header` now preserves incoming sub-entity parent indices as well as outgoing child indices (commit `6d1b83e`); browser shows both link directions (`eecfbc3`). Multiple parents are preserved rather than normalized. This is still a read-only template inspection surface, not an Entity factory or writer. Build/corpus acceptance remains open.

### DEC-06-LRTPL-CATALOG — Entity Admin entry point (2026-12-23)
- Added `Browse template layers (.lrtpldatasc)` inside the existing Entity Admin → Templates panel (commits `745ad96`, `0eab3ca`). It opens the same read-only `TemplateLayerBrowserWindow` with the already attached project `WpfResourceResolver`; no second parser or separate resource index is introduced.
- Existing `Audit templates` remains unchanged and continues to audit loose `.tple` files. The new browser covers layer lists and verified TPLE references from the resolver's loose Data / loaded PAK sources. These are complementary views, not yet a unified Template Engine.
- Status: UI entry point implemented; local Windows build and loose/PAK interaction acceptance pending.

### DEC-06-TEMPLATE-GRAPH — separate TPLE identities and RefTemplate links (2026-12-23)
- Added `TemplateGraphIndex` (`7ad8036`, `c596592`): compact read-only descriptors keep two GUID namespaces separate. `CatalogGuid` is derived from the helper header's first 16 bytes (the identity matched by `.lrtpldatasc`); `EntityGuid` preserves the full non-helper 20-byte header GUID; `BaseTemplateGuid` preserves the non-helper header's `RefTemplate` link.
- `RefTemplate` resolves only against unique non-helper entity GUID definitions. Missing, invalid and ambiguous references remain explicit; duplicate catalog/helper GUIDs are reported separately. Chain traversal detects cycles and enforces a depth limit. No property inheritance/merge or writer is implemented.
- `TemplateFileReader.Document` now exposes `CatalogHeader` and `EntityHeader`; `ReferenceHeader` remains a compatibility alias for `EntityHeader` (`3dbfab8`).
- Entity Admin's template audit builds and uses this graph for RefTemplate chain inspection, displays both identities and reports duplicate catalog/helper GUIDs (`0cd4765`, `3d01ab5`). Existing per-header audit and raw property display remain.
- Status: implementation present; Windows build, full 6k-template audit and representative loose/PAK cross-check remain acceptance gates. Do not treat the graph as proof of value inheritance semantics.

- Template Layers TPLE detail pane now explicitly labels the helper/catalog GUID (the `.lrtpldatasc` key) separately from the non-helper entity-definition GUID (the `RefTemplate` target identity); commit `e0420dc`. The Entity Admin action is labelled `RefTemplate chain`, avoiding an unsupported claim that the link itself proves value inheritance (`9fbcae4`).

- Audit summary now reports graph-level `RefTemplate` resolved/missing/ambiguous/invalid counts separately from the legacy per-header reference counters; ambiguous candidate paths are shown only for genuinely ambiguous edges (`55fb60b`, `ec2223e`).

### DEC-06-LRTPL-GRAPH — cross-layer catalog joins (2026-12-23)
- Added `TemplateLayerGraphIndex` (`530e779`) to join each parsed `.lrtpldatasc` row to the corresponding parsed TPLE definition. The join requires the catalog GUID and resolved source path to match the TPLE helper/catalog identity; unresolved catalog rows remain unresolved.
- The index retains source layer, line number, raw row, N text, catalog status and diagnostics; it reports repeated catalog GUID references and TPLE definitions used from multiple layers. It does not infer a placed-instance → template relation and does not interpret N.
- Template Layers browser now has opt-in **Audit all layers** (`86e9b5e`): scans current loose Data / loaded PAK TPLE definitions and all discovered template lists, builds the two GUID indexes and reports resolved/problem joins plus bounded read-failure samples.
- Status: implementation present; Windows build and full local audit against the user's loose Data + retail PAK are acceptance gates. This is a catalog-to-template graph, not yet an instantiated world/entity graph.

### DEC-06-LRTPL-GRAPH — audit correction (2026-12-23)
- First Windows audit exposed a resource-enumeration alias: the same retail corpus was indexed twice through `Data/Templates/...` and `Templates/...` paths. The exact 2× counts match the previously documented loose/PAK corpus: 656 vs 328 layers, 12,590 vs 6,295 TPLE, 12,294 vs 6,147 catalog rows, 12,488 vs 6,244 parsed TPLE, 102 vs 51 parser failures, and 12,248 vs 6,124 joined rows.
- The initial 6,146 “duplicate catalog GUID groups” is therefore a source-alias artifact, not evidence of 6,146 in-game duplicate GUIDs. The independent evidence passport reports no repeated GUIDs within a single list and one GUID shared by the two Küstenregion encoding-copy lists; 66 helper GUIDs are duplicated across parsed TPLE files, including deleted/alternate copies.
- Commit `0c14c02` canonicalizes the known `Data/Templates/` root alias to `Templates/` before indexing, with disk-first precedence inherited from `EnumerateEntries()`. This avoids counting the same loose/PAK resource twice while retaining the loose Data copy as authoritative.
- Status: correction implemented; rerun the Windows audit to verify the expected single-corpus counts. Do not treat the first audit's duplicate metrics as format evidence.

### DEC-06-LRTPL-GRAPH — corrected Windows corpus acceptance (2026-12-23)
- User reran the audit after path canonicalization; observed counts match the independent passport exactly: 328/328 layers, 6,295 TPLE paths, 6,244 parsed, 51 failures, 6,147 catalog rows, 6,124 verified joins, 23 problem rows, one repeated catalog GUID group, zero TPLE definitions joined from multiple layers, zero layer-read failures.
- The 23 problem rows are accounted for by existing evidence: 17 catalog entries point to `.tple` files with `02 00 00 00` prefix and unsupported layout; 2 `GuidMismatch` rows are the duplicate TimeBubble filename with stale/unrecognized GUIDs; 2 `NameMismatchGuidCandidate` rows are the Küstenregion Ortega encoding/name variants; 2 `Missing` rows are MCMax/SCMax potions absent from loose Data and Templates.pak. No row should be auto-resolved by guessing.
- The 51 TPLE parser failures comprise 50 files with `02 00 00 00` prefix (25 under `_deleted`) plus the known waterfall wrapped-string-table length/desync case. This is format coverage debt, not evidence that all 51 files are corrupt.
- The single repeated catalog GUID group is `{11255c8b-9617-49d5-9df0-1db2ec019bae}` shared by the two byte-identical Küstenregion encoding-copy lists; there are no repeated GUIDs within one list. It must not be reported as a duplicate template definition.
- Follow-up commits `5132bf5` and `75a0ed2` preserve each row's original catalog diagnostic in `TemplateLayerGraphIndex` and expand the UI audit with failure-signature counts, status breakdown, every unresolved row, and repeated-GUID provenance. Windows rebuild/audit of this diagnostic enhancement is pending.
- Acceptance: catalog-to-TPLE join and source de-duplication PASS on user's retail corpus. TPLE parser completeness and instance-to-template mapping remain OPEN.


- Audit diagnostic follow-up: graph references now retain the catalog parser's original diagnostic; the browser lists all unresolved rows grouped by catalog status, reports repeated-GUID source paths, and separates the 50 `02 00 00 00` parse failures from the single other failure (`5132bf5`, `75a0ed2`). Tuple declaration corrected for the expanded result (`f3a7e86`). Awaiting user Windows rebuild and rerun.

### DEC-08-NODE-CREATOR-EVIDENCE — preserve instance-side GUID fields (2026-12-23)
- `NodeFile.Entity.Read` previously consumed and discarded the 20-byte creator stamp following its entity-level creator flag; the outer NODE record also consumed and discarded a 20-byte creator stamp when `hasOuterCreator && !disablePatch`.
- `NodeFile.EntityPose` now preserves both fields independently as uppercase raw hex (`EntityCreatorStamp`, `OuterCreatorStamp`), their presence flags, and `DisablePatch` (`1232fcc`). The names describe byte positions/flags only; their semantic role is intentionally not inferred.
- Existing entity GUID and matrix-offset behavior is unchanged. No `CreatorGuid` is equated with TPLE `CatalogGuid`, TPLE `EntityGuid`, or `RefTemplate`; instance-to-template mapping remains unproven.
- Acceptance still required: Windows build, representative `.node` parse comparison against source bytes, and corpus census of the two GUID fields before any join rule is proposed.

- Follow-up `f14b515`: `EntityPose` also retains the NODE entity ordinal and name, and distinguishes the outer creator flag from whether an outer 20-byte creator stamp is actually present (`disablePatch` can suppress the GUID read). This prevents conflating flag presence with GUID presence.

- Correction from source-level cross-check (`a0e9c7d`, `cd43d0a`): `WorldFile.ReadNodeEntity` and `ReadLrentEntity` consume 20 bytes for creator stamps, while the actual entity GUID remains 16 bytes. `NodeFile` now reads both creator stamps as 20 raw bytes and retains them under `EntityCreatorStamp` / `OuterCreatorStamp`; ordinary entity `Guid` remains 16 bytes. This fixes a four-byte cursor drift in each present creator stamp. Windows build and corpus comparison remain pending.

- `LrentdatExtractor` was aligned with the authoritative `WorldFile` framing (`5072041`, `f64a68a`): LRENTDAT's creator stamp is 20 bytes; NODE consumes outer flags, spatial version, inner 20-byte creator stamp, entity body, then the optional outer 20-byte stamp only when `hasOuterCreator && !disablePatch`. The extractor now records entity ordinal and both raw stamps instead of skipping/misaligning them. Entity GUID remains 16 bytes. Build and corpus comparison are still required.

### DEC-08 — shared world entity core (2026-12-23)
- `WorldFile.Entity` is now the normalized source for instance framing metadata: entity GUID (16 bytes), inner/entity creator stamp (20 bytes), NODE outer creator flag, `DisablePatch`, and optional outer creator stamp (20 bytes). LRENTDAT's legacy `CreatorGuid` remains populated for compatibility (`05f464e`).
- `WorldFile.EntityBody` exposes both creator-stamp positions and flags alongside the parsed property sets (`087e93a`).
- Standard `GENOMFLE` input in `NodeFile.Read` now first uses `WorldFile.Open` + `BodyOf` for entity framing, GUIDs, matrices, and ordinary mesh/SpeedTree references. Its specialized vegetation-tail decoder is reused over the canonical raw entity slice; the old NODE reader remains a fallback for variants rejected by WorldFile (`c8592c4`).
- Standard `GENOMFLE` input in `LrentdatExtractor.Extract` now uses the same `WorldFile.Open` + `BodyOf` path for entity framing and resource references. The previous lightweight reader remains a recovery fallback for malformed/tableless variants (`647726b`).
- Architecture target is therefore separate file/container entry points with one shared `WorldFile` entity core; format-specific outer headers and NODE vegetation payload handling remain specialized. Do not remove fallback readers until corpus parity is measured.
- Status: code integration present; Windows build, full-corpus count parity, per-entity GUID/matrix/resource-ref parity and malformed/tableless fallback tests are pending. Not yet accepted.

- Follow-up guards `3398a12` / `7a23dbb`: if `WorldFile.BodyOf` does not yield one property-body per parsed class header, the adapters throw into the legacy recovery reader instead of silently returning incomplete resource references. This is a structural parity guard, not a full property-value parity test.

- Compile-review follow-up `a1c6f09`: added the LINQ import required by the NODE adapter's string-table snapshot. No local Windows build is available from the GitHub editing session; compile and corpus acceptance remain explicitly pending.

### DEC-09 — typed Property Set values and raw payload preservation (2026-12-23)
- WorldFile.Field now retains the exact property payload in RawData, together with DataOffset, DataSize, source type/name, a conservative FieldValueKind, and typed scalar slots (BooleanValue, FloatValue, SignedValue, EnumValue). Commits 2c93884, b666d91.
- Exact primitive decoding is limited to known widths: bool/bCBool (first byte), float/bCFloat (4-byte IEEE-754), short (2-byte signed), int/bCInt (4-byte signed), long (8-byte signed). Float text uses invariant G9 notation and explicitly preserves NaN/infinities rather than coercing non-finite values to zero.
- Enum-like bTPropertyContainer<enum ...> values are retained as their numeric 32-bit payload at offset +2 and tagged Enumeration; symbolic enum names are not guessed.
- eCEntityProxy and eCTemplateEntityProxy are explicitly tagged as proxy kinds but remain raw hex payloads. Their internal structure / target resolution is still OPEN; no GUID or template identity is inferred.
- Vector/struct-like fields retain exact raw bytes and current numeric preview. Unknown types remain OpaqueBytes. No source bytes are rewritten.
- This improves Entity Admin display (bool values as true/false; large finite floats in scientific notation) and lays groundwork for reference resolution. It does not yet resolve proxy values or inherit missing values from TPLE.
- Acceptance pending: Windows build, compare displayed values with raw bytes for representative bool/float/int/enum fields, confirm no regressions in all 96 rows of the sample entity, and add an automated test project before broad refactoring.

- DEC-09 follow-up `c606184` removes the obsolete duplicate FloatList/F3 formatter left by the initial refactor; `29c98d1` restricts scalar float decoding to exactly four bytes. Other sizes stay raw rather than being partially interpreted. Entity Admin already displays Field.Text, so the safer bool/float formatting flows through without a UI-specific decoder change.

- Entity Admin now exposes the selected property's exact raw payload (up to 64 bytes, with total length) in the bottom detail pane; the property model carries a RAW preview alongside the formatted value (`a8d17a5`, `b0b69cf`). This is diagnostic display only and does not change file bytes.

- Build feedback follow-up: commit f9e3707 fixes two compile errors in typed field decoding: CreateField is now an instance method so it can resolve string-table references through StrAtValue, and the 16-bit string-table index is explicitly widened to ulong. RawData remains declared on WorldFile.Field and is used by EntityAdminSource; if a local build still reports CS1061 for RawData after pulling this commit, check that the working tree is on gwe_projectStruct and rebuild the Formats project to eliminate stale binaries.

### DEC-09-PROXY-EVIDENCE — next corpus task (Grok)
- Measure eCEntityProxy and eCTemplateEntityProxy payloads separately in NODE/LRENTDAT and TPLE, including versions, flags, exact lengths, null candidates and non-null candidates. Preserve unknown bytes. Verify candidate GUID offsets against actual entity and template GUID indexes, report ambiguous and unresolved cases, and provide reproducible samples and counts before enabling a decoder. UI screenshots show 01 00 00 and a longer Owner payload, but these alone do not establish the layout.
- ChatGPT owns decoder and UI integration after evidence; do not introduce a second parser. NPC selection fixes 7cc002c and 6629885 await the next combined user acceptance build; RAW and bool display were confirmed by user screenshot.

### Batched acceptance / small test world
- Accumulate manual acceptance tickets in the roadmap; do not request full world rebuild for isolated UI changes. Close only after user confirmation.
- Pending batch: NPC single/double LMB on head/body, logical NPC selection in Sector Data, explicit component selection (Alt/tree), gizmo and selection synchronization (7cc002c, 6629885); DEC-09 typed field/raw display regression and corpus parity.
- Prioritize a minimal native-format test project: empty world with PRJ/sector/layer chain, create static Entity and dynamic Entity, instantiate TPLE with unique GUID, edit transform/properties, save and reopen original formats. Validate in editor and game separately. No invented persistent format. Use this small project for fast regression tests before full-world acceptance.

### Test world — user acceptance clarification
- User confirms new world creation, loading that world in Gothic 3, and adding static objects in GWE already work. Do not reimplement these capabilities.
- Dynamic entity creation is unavailable to the user. Entity Admin completion and native dynamic entity creation are the blockers for small-world dynamic regression tests. Prioritize these; keep pending manual tests batched until then.

### DEC-09-PROXY-EVIDENCE — Grok evidence complete (2026-12-23)
- Evidence passport committed at `ed08428`: scalar proxy payloads measured across NODE/LRENTDAT/TPLE (494,207 proxy records on successful reader corpus); empty scalar is 3 bytes `01 00 00`, non-empty scalar is 23 bytes `01 00 01` + 16-byte GUID + 4-byte opaque tail. `bTObjArray` uses U32 count and 23-byte elements. `bTPtrArray<class eCEntityProxy *>` has only zero-length samples and remains unknown.
- Type-correct resolution: `eCEntityProxy` -> entity GUID index; `eCTemplateEntityProxy` -> non-helper TPLE header GUID index. 10,331 unique entity hits, 28 missing, 8 ambiguous; 4,102/4,102 template proxy hits; 1,955/1,955 TeachSkills array elements resolve to non-helper TPLE headers. Ambiguous results must stay Ambiguous; missing targets must not be guessed.
- This closes the evidence/research ticket only. No runtime decoder, writer, or round-trip was added. Next implementation ticket: add conservative typed proxy decoding over RawData and a reusable resolver with Unique/Missing/Ambiguous/Invalid states; preserve four-byte tail raw; leave unknown sizes/prefixes and non-empty pointer arrays opaque. Add automated fixture tests before enabling in Entity Admin.
- SPT passport `4e9b95b`: first-pass structure and corpus check for 98/98; BuildPreview succeeds 98/98; Speedtrees.pak hashes match loose 98/98. It is not a full native SpeedTree decode: token 12000 tail remains opaque and preview is generated rather than retail-identical.

### DOCS-USER-01 — human documentation and zero-to-world learning path (required final deliverable)
- After core editing/decompilation workflows are implemented and accepted, write user-facing documentation for creators, not reverse engineers. Explain concepts in editor language; keep binary layouts, GUID offsets, parser internals and reverse-engineering evidence in developer docs only.
- Deliver a complete step-by-step instruction/course for this user to create a Gothic 3 world from absolute zero: create project/world, sectors/layers, terrain/landscape, static objects, dynamic entities, NPCs, templates/archetypes, starts and freepoints, navigation, vegetation/SpeedTree, materials/textures, lighting/lightmaps, collision, interactive objects/barriers, effects/PFX preview and packaging/testing in game. Include screenshots/annotated UI, prerequisites, expected results, common mistakes, recovery steps and small exercises. Do not write it prematurely against unfinished UI; maintain a living outline and finalize after workflows stabilize.
- The user explicitly says the learning material is for later training because the volume of project information is overwhelming; do not interrupt current engineering pace with questions or ask the user to learn internals.

### TEST-WORLD-CATALOG-01 — representative content coverage
- The final small native-format test world must contain at least one representative instance of every supported entity/content family, not merely a few generic meshes: static prop; dynamic entity; NPC; start point; freepoint; navigation zone/path; vegetation/SpeedTree; lights/lightmaps; interactive furniture/container/door; custom barrier with collision and any supported interaction; particle/PFX effect with preview; materials/textures; plus any further families discovered during implementation.
- Include at least one user-created visual asset bound to a new entity/archetype, and a barrier created/configured by the user. For content that cannot be persisted in the world format (e.g. editor-only PFX preview), include a reproducible preview/test scene and document that distinction.
- Keep the existing accepted ability to create a new world, load it in Gothic 3, and add static objects; do not reimplement it. Expand the existing test-world workflow when Entity Factory, static/dynamic creation, and resource binding are ready. Validate save/reopen and in-game behavior separately.

### DEC-09-PROXY-IMPL — conservative decoder and resolver foundation (2026-12-23)
- Added `EntityProxyReference` parser for only measured scalar forms: exact 3-byte null `01 00 00` and exact 23-byte non-null `01 00 01` + 16-byte GUID + 4-byte opaque tail. Original payload and tail are retained. Other sizes/prefixes fail parsing and remain RAW.
- Added `EntityProxyArray` for measured `bTObjArray` form: version byte 1, little-endian U32 count, exactly count × 23-byte non-null elements. Zero-count arrays are supported. Unknown forms remain RAW. Non-empty `bTPtrArray` remains unsupported/opaque.
- Added `EntityProxyResolver` with separate entity and non-helper TPLE indexes; it returns Unique/Missing/Ambiguous/Invalid and never chooses the first duplicate. Helper template headers are excluded. Commits `84ed0bc`, `f2a8bf4`, `589d533`.
- Added dependency-free executable test harness for null/non-null payloads, exact GUID offset, opaque-tail preservation, malformed sizes/prefixes, arrays, type-correct lookup, helper exclusion, and ambiguity (`883a9dd`, `bc388b1`). Run from repo root: `dotnet run --project tests/GenomeWorldEditor.Vortice.Formats.Tests/GenomeWorldEditor.Vortice.Formats.Tests.csproj`.
- Regression coverage lives in the existing dependency-free executable harness at `tests/GenomeWorldEditor.Vortice.Formats.Tests/`; do not create a duplicate test project. The harness now also checks array count/length mismatch, null array-element rejection, `Resolve(null) == Invalid`, and missing entity references. Commit `1a9d3d6`.
- User confirmed the dependency-free harness passes and `dotnet build GenomeWorldEditor.Vortice.sln` succeeds with 0 errors (46 existing warnings). This closes the local compile/test gate for the decoder foundation; full corpus parity remains open.
- Project-wide index and Entity Admin integration are implemented: project `.secdat` manifests enumerate NODE/LRENTDAT layers; the VFS exposes exact disk/PAK entry reads; all non-helper TPLE headers are indexed by the first 16 bytes of their measured 20-byte GUID; duplicate paths/GUIDs are retained for Ambiguous; Entity Admin displays status and unique target while preserving RAW (`6e804e9`, `62b8cdf`, `08d2a1c`, `d887a40`, `3ea6229`, `c26ab7d`, `2e45c5b`, `c3d870c`).
- Next acceptance: build locally, open a real `.prj`, wait for the proxy index summary, and compare the Ardea, KapDun, missing entity, template proxy and TeachSkills results with `docs/re/proxy/README.md`. Full corpus parity and the 13 NODE / 18 LRENTDAT / 51 TPLE parser failures remain explicit coverage gaps.


### NAVZONE-SELECTION-01 — selectable logical NavZones (ChatGPT implementation pass)
- NavExtract retains per-zone identity (entity GUID/name/source NODE) and transformed polygon vertices in ZoneRecords while keeping aggregate NavMap buffers intact.
- Sector Data double-click resolves a row GUID to its NavZone, requests a background NODE scan when needed, focuses that polygon's own bounds, and publishes a distinct selected-zone outline. Selection can draw without enabling the full NavMap.
- Commits: ad8ab71, 395f061, 901e1a0, 5743cd5, 98e6cf2, 6d6109b, f4b0881.
- Status: implementation pass complete; local build and in-editor acceptance still required. Test first-click lazy indexing, per-zone focus/highlight, switching between zones, and unchanged ordinary entity/file focus. Do not mark accepted until verified on the user's full project.

### Optional media scope — BIK
- BIK/Bink is a media playback concern, not a dependency of world decompilation, Entity/Property Set reconstruction, World Graph or world serialization. Keep it outside critical path; revisit only for a dedicated media browser/cutscene workflow.


### DEC-12-CREATOR-STAMP-UI — Entity Admin integration (2026-12-24)
- The project-wide `EntityProxyCatalog` now builds `TemplateCreatorStampResolver` from the same de-duplicated non-helper TPLE headers already parsed for template proxies; no second TPLE scan is performed (`fbbcb39`).
- Entity Admin shows the entity-level 20-byte creator stamp resolution (Unique/Missing/Ambiguous/Invalid), unique TPLE name/path or ambiguous candidate count, and outer creator stamp separately as RAW (`983fbfa`). The 4-byte tail remains opaque; this is not a simulation of runtime `PatchWithTemplate` and does not infer field override policy.
- Corpus regression covers one unique target and the CPT Goblin duplicate/ambiguous stamp (`68d30ef`). Local build, full harness and UI acceptance remain pending.


### DEC-13-NODE-1E-READER — bounded structural reader (2026-12-24)
- Added separate read-only `UnwrappedNodeFile.Read` for measured unwrapped NODE `0x1E`; it does not change `WorldFile.Open`, `NodeFile.Read`, or the `0x53` writer (`f10c595`). It preserves original file bytes, per-entity raw records, matrices, GUID tails, flags, bounds/trailer, property payloads, and opaque property-set tails.
- Reader checks class/property boundaries, inter-entity separators, `DEADC0DE`, link indices/terminator and exact EOF (`5b2a298`, `4e104bd`, `c4459ba`).
- Tests include a synthetic entity/property fixture (`68c329b`) plus local Faring dummy water and Landscape_03 corpus assertions (`483b6ce`). Execution still requires local Windows build and harness; no acceptance claim yet.
- Not yet connected to `NodeFile.Read`, scene rendering, Entity Admin or saving. Do not extend this path to `0x38` / `0x48` until their runtime load contract is established.


### DEC-13-NODE-1E-READER — acceptance blocked (2026-12-24)
- The independent runtime-shaped measurement walk reaches EOF on all six `0x1E` samples, but the new C# `UnwrappedNodeFile.Read` does not: local full harness stops at Faring Dummy Water with `truncated property-set name; need 17253, have 2114 at 0x3AA`.
- Root-cause assignment to Grok is recorded in `AGENTS.md` (`f0a1a581`). The failure is now explicitly recorded in `docs/re/node/NODE_UNWRAPPED_GAP.md` (`676d879`).
- No integration into `NodeFile.Read`, Entity Admin or scene import until all six actual reader cases and the unmodified full harness pass. Do not conflate the independent walk's success with C# reader acceptance.


### DEC-14-SECTORDATA-UNWRAPPED-1E — first UI inspection path (2026-12-24)
- Added a version-specific `.node` dispatch in Sector Data to `UnwrappedNodeFile.Read` (`c8c1049`). Displays entity identity, position, ordered classes, RAW field previews and link-derived hierarchy.
- Scope is read-only inspection. No changes to `WorldFile` `0x53`, `NodeFile` writer offsets, scene import, mesh resolution or saving. WPF build and user UI acceptance pending.


### DEC-15-NAVZONE-ENTITY-FOCUS-FALLBACK
- Sector Data now preserves source Entity camera focus when NavZone polygon lookup is pending, missing or ambiguous (`d84f6d5`); asynchronous polygon lookup remains active. No NavZone geometry decoder was added.


### DEC-16-NAVEXTRACT-UNWRAPPED-1E — navigation reader parity
- Added bounded unwrapped `0x1E` input path to existing NavExtract, using `UnwrappedNodeFile` and exact typed Point vector arrays; retained the existing `0x53` path unchanged (`404ebd0`).
- Synthetic triangle and actual corpus invariants added (`4975acd`, `a9c7f12`). Awaiting Grok full harness/build and per-file retail NavZone/NavPath/freepoint counts before claiming the user's empty NavZone issue is fixed.


### Grok result — DEC-14 verification and NODE 0x38/0x48 passport (2026-12-24)
- WPF Debug build: 0 errors, 90 existing warnings; Formats.Tests exit 0 on the pre-DEC-16 HEAD. Interactive Sector Data acceptance remains open (`docs/re/node/NODE_1E_SECTORDATA_VERIFY.md`).
- Seven unwrapped NODE `0x38` / `0x48` samples independently walked to EOF, leftover 0. Passport status B; nested collision layout and unknown fields recorded in `NODE_3848_PASSPORT.md`, `NODE_3848_CORPUS.md`, `NODE_3848_UNKNOWN.md`. No reader or editor integration.
- New DEC-16 NavExtract 0x1E implementation was committed after this build/test; it requires a fresh validation run.


### DEC-17-NODE-3848-BOUNDED-READER — first read-only parser pass (2026-12-24)
- Added a distinct bounded `UnwrappedNode3848File.Read` for versions `0x38` / `0x48`, preserving raw entity/property data and links; `0x1E` and `0x53` readers remain separate and unchanged (`5ecc077`, `327e039`, `7f7b683`).
- Added synthetic fixtures and seven-file corpus count/EOF assertions (`6e2cf86`, `9938692`). Nested collision shapes remain opaque. No Sector Data, scene, runtime loading, or writer integration.
- Grok validation pending. Even a structurally passing reader does not establish retail runtime compatibility: the passport's `ReadNodesV56` / `bCPOStream::ReadFile` framing mismatch remains open.


### DEC-18 / DEC-19 — initial runtime evidence delivered (2026-12-24)
- Grok measured dynamic TPLE instantiate/patch/GUID/creator-stamp/save primitives and static spatial entity construction/geometry-layer save primitives. Passports: `docs/re/entity_factory/README.md` and `docs/re/static_entity_factory/README.md`.
- Dynamic production writer and save/reopen/original-game load remain unproven. Static no-donor mesh placement remains unproven; retail `CreateSpatialEntity` caller measured so far is save-time Root creation.
- ChatGPT design contract: `docs/architecture/ENTITY_FACTORY_CONTRACTS.md`. Static and dynamic factories are separate. Existing donor-clone insertion must remain intact.

### DEC-20 — Dynamic writer / editor PE32+ parity (Grok)
- Close the gap between measured runtime instantiate and native persisted entity: editor PE32+ call path, wrappers, creator stamp, root/parent, dynamic layer registration and exact `.secdat` / `.lrent` / `.lrentdat` changes.
- Require uniquely resolved TPLE, copied-project save/reopen and original-game load where possible. Do not treat runtime in-memory patch as serialization. No production GWE code edits by Grok.

### DEC-21 — Static editor placement / no-donor creation (Grok)
- Find the actual editor placement path for a static mesh/resource, if one exists, in editor PE32+ binaries and controlled copied-project experiments.
- Establish new spatial entity/property sets, transform/bounds, geometry-layer/sector registration, resource dependencies and collision. A donor clone or existing corpus record does not satisfy this task.
- If no-donor creation cannot be reproduced, record the blocker and keep Static Factory blocked. No production GWE code edits by Grok.

### DEC-22 — NODE 0x38/0x48 runtime framing and writer parity (Grok)
- Seven-file bounded reader corpus passes after `f6277ac` / `de43c2c`, but runtime `ReadNodesV56` / `bCPOStream::ReadFile` framing, nested collision tails and native writer remain open.
- No production Sector Data/world loading integration or writer changes until runtime parity and round-trip are demonstrated.



### DEC-23 — Dynamic TPLE save/reopen experiment (Grok)
- Controlled disposable-copy test using uniquely resolved `Rebells_Paladin_02.tple`; capture changed files/hashes, GUID/stamp/parent/layer/sector, close/reopen and original-game load where possible. No production code.

### DEC-24 — Static mesh placement command discovery (Grok)
- Trace Genome UI command/event chain and test `G3_Object_Crystal_01.xcmsh` in a disposable copy. Prove no-donor construction or document exact clone/dynamic fallback. Keep static Factory blocked until proven.

### DEC-25 — NODE 0x38/0x48 outer-open framing (Grok)
- Trace full open/decompression/seek/substream path before `ReadNodesV56`; reconcile Faring, Nordmar ADD and Landscape_02. Do not integrate the bounded reader or implement writer until the stream boundary is proven.

### Factory implementation ownership and acceptance
- ChatGPT owns model/layer/save code audit, service boundaries and implementation after the relevant evidence gate. Grok owns local-binary/runtime evidence only.
- Dynamic and static creation must be implemented and validated separately; share low-level helpers only where identical semantics are proven.
- The copied native test world must contain one no-donor static object and one no-donor dynamic TPLE instance. Both must survive save/close/reopen and load in original Gothic 3; collision-bearing static objects require a separate collision test.
- Preserve existing Data Browser/static donor-clone insertion. A visible mesh or successful runtime in-memory instantiate is not acceptance.

- Follow-up `697f6db` exposes measured second/inner Property Set names; `8d9e349` adds string-table mapping and duplicate-name invariants against Landscape_02. Grok's post-fix seven-file reader validation is recorded in `docs/re/node/NODE_3848_READER_VERIFY.md` §8; runtime framing/writer parity remains open under DEC-22.


### DEC-26 — Dynamic writer prefix / creator-stamp semantics (Grok)
- Resolve whether the editor gCEntity::Write 0x40 prefix is an outer stream object or persisted LRENTDAT data; reconcile Paladin_02 and an editor-produced record. Resolve the 20-byte creator stamp tail without normalizing it.

### DEC-27 — Static no-donor runtime/API search (Grok)
- Search beyond measured Genome UI paths for a real compiled-mesh-to-eCSpatialEntity constructor and disposable save/reopen/game-load proof. Clone/retarget and save-time Root are not constructors.

### DEC-28 — Runtime acceptance of unwrapped NODE 0x38/0x48 (Grok)
- Continue from DEC-25's offset-2 ReadFile boundary; determine why copied payload cannot satisfy V56 entity count and whether another runtime path accepts these files. No production reader/writer changes before proof.


### DEC-29 — Execute current Formats.Tests suite (Grok)
- Pull exact current `gwe_projectStruct` HEAD after c8512b9; verify branch/head and clean status.
- Run full Formats.Tests against configured Gothic 3 data root. Report command, SDK/runtime, exit code, test count, skipped tests and reasons. No source/fixture edits.
- DEC-27 static no-donor search and DEC-28 NODE runtime acceptance remain active.


### DEC-30 — Validate prepared Dynamic Entity input (Grok)
- Pull current `gwe_projectStruct` HEAD after 9a3642e and run full Formats.Tests with local Gothic 3 corpus/runtime DLLs.
- Report command, SDK/runtime, exit code, compile diagnostics, suite lines, skips and confirmation the new preparation tests executed. No source/fixture edits.
- DEC-28 runtime load remains unproven; do not integrate 0x38/0x48 into Sector Data. Static Factory remains blocked.


### DEC-31 — Validate transactional destination-aware preparation (Grok)
- Pull exact latest `gwe_projectStruct` HEAD and run full Formats.Tests with local Gothic 3 corpus/runtime DLLs.
- Report command, SDK/runtime, exit code, compile diagnostics, suite lines, skips, and explicitly confirm destination-aware preparation success plus full-table no-partial-mutation failure tests.
- No source/fixture edits. This API remains preparation-only, not a record writer.


### DEC-32 — Validate destination string-table preflight (Grok)
- Pull exact current `gwe_projectStruct` HEAD and run full Formats.Tests against local Gothic 3 corpus/runtime DLLs.
- Report command, SDK/runtime, exit code, compile diagnostics, suite lines, skips, and explicitly confirm success adds missing strings, static NODE destination rejects unchanged, inconsistent StrIdx rejects unchanged, and full-capacity failure leaves no partial strings.
- No source/fixture edits. This remains Dynamic preparation only, not a record writer.


### DEC-33 — Validate TPLE defaults retained in prepared Dynamic model (Grok)
- Pull exact current `gwe_projectStruct` HEAD and run full Formats.Tests against local Gothic 3 corpus/runtime DLLs.
- Report command, SDK/runtime, exit code, compile diagnostics, suite lines, skips, and confirm local matrix, behavior flags, render alpha, insert type and render priority assertions ran.
- No source/fixture edits. These retained values remain evidence/defaults, not proven serialized common-body fields.


### DEC-34 — Validate all Dynamic preparation hardening (Grok)
- Pull exact latest `gwe_projectStruct` HEAD after bd162e9 and run full Formats.Tests against the local Gothic 3 corpus and retail DLLs.
- Report command, SDK/runtime, exit code, compile diagnostics, all suite lines/skips and explicit execution of destination preflight, template-default retention and LocalMatrix defensive-copy assertions.
- Do not modify source or fixtures. This remains preparation, not a record writer.


### DEC-35 — Capture a native editor-created Dynamic record (Grok)
- On a disposable copy/project, instantiate a known TPLE in Genome as a genuinely new Dynamic Entity, save, close and reopen in Genome; attempt retail runtime load if practical.
- Preserve original/result `.lrentdat`, `.lrent`, `.secdat`, TPLE and logs. Record hashes/sizes, GUID/name, template identity, parent, transform, sector, counts/link changes and exact new record byte span.
- Compare against no-edit control and current parser/native writer evidence; classify bytes measured/copied/derived/unresolved. Never modify original game data or synthesize missing bytes. If blocked, document blocker and repeatable manual procedure.
- DEC-34 full Formats.Tests validation remains separate. No writer code until evidence is captured.


### DEC-36 — Revalidate preparation tests and diagnose Genome launch (Grok)
- Pull exact HEAD after 3d80e51; run full Formats.Tests and no-incremental build; report SDK/runtime, command, exit code, diagnostics, suite lines/skips, and explicit DEC-32/33/34 assertion coverage. No source/fixture edits.
- Diagnose original Genome launch crash (`0xe0434352` / `0xc000041d`, dump HRESULT `E_INVALIDARG`) through reversible checks of working directory, command line, config, dependencies, logs and dump stack. Do not patch/inject/replace Genome or modify original game data.
- If Genome stays open safely, perform DEC-35 only on disposable `testLevel_DEC23`; otherwise report blocker, no claims of success.


### DEC-37 — GWE Formats.Tests independent validation (Grok)
- This task is strictly the GWE workstream. The user's separate original-Genome assignment is not a GWE dependency or blocker.
- Pull exact current `gwe_projectStruct` HEAD and run no-incremental build plus full Formats.Tests. Report commands, SDK/runtime, exit codes, diagnostics, complete suite lines/skips, and explicit coverage of DEC-32/33/34 assertions.
- No source/fixture edits. Report failures verbatim; do not silently fix them. `TryPrepareDynamicEntity` remains preparation-only.


### DEC-38 — Audit persisted Dynamic envelope and creator stamp (Grok)
- Continue GWE-only reverse engineering using local retail/editor DLLs and existing real `.lrentdat` corpus; separate original-Genome assignment is not a dependency.
- Reconcile `gCEntity` 0x40, `eCDynamicEntity` 0x53, optional 20-byte `bCPropertyID`, shared-body boundary, native read/write byte order and conditional presence. Compare multiple real Dynamic records (Paladin/CPT), show exact offsets/lengths/hex evidence, and label measured vs inferred.
- Establish final four creator-stamp bytes semantics or explicitly mark unknown; do not normalize or select a generation policy without evidence. No production writer or fixture edits. Keep Static Factory and NODE runtime acceptance separate.


### DEC-39 — Validate Dynamic instance identity preflight (Grok)
- Pull exact current `gwe_projectStruct` HEAD after `6fe936d` / `5b54cca` and run no-incremental build plus full Formats.Tests.
- Explicitly confirm all-zero GUID rejection, existing destination GUID collision rejection, and unchanged destination Table/StrIdx on collision. Report command, SDK/runtime, exit codes, diagnostics, complete suite output and skips.
- No source/fixture edits. This is preparation-input validation only; no Dynamic record writer is implied.


### DEC-40 — Make Sector Data inventory authoritative from game files (Grok audit)
- Audit all `MainWindow.SectorData.cs` dependencies on `MeshViewport.CurrentScene` / `LoadedScene` and classify counts, hidden flags, loose rows, entity identity, focus, selection, inserted overlays and refresh behavior.
- Target architecture: authoritative disk-backed inventory from `.secdat` manifests and referenced `.node` / `.lrentdat` records; optional scene overlay only for rendered/inserted/hidden state. Opening, closing or rebuilding the viewport must never change disk inventory or disk-derived counts.
- Reconcile at least one real manifest with referenced files and parsed record counts; record missing/duplicate references and parse failures explicitly.
- Deliver exact source-line audit, data-flow diagram and safe implementation/test plan. No production source edits in this audit. No invented parser behavior.

- Follow-up regression `da9f323`: destination-aware preparation also rejects a GUID found in a record marked deleted; verifies the destination string table remains unchanged. This tests the intentionally conservative identity-lifecycle policy.


### DEC-41 — Validate native Dynamic creator-flag parity (Grok)
- Pull exact current `gwe_projectStruct` HEAD after `8ec76d7` / `4f5e596`; run no-incremental build and full Formats.Tests.
- Confirm creator flag `2` takes no-stamp branch, preserves GUID offset and byte-identical round-trip; confirm zero/duplicate/deleted GUID rejection, unchanged destination Table/StrIdx, and DEC-32/33/34 preparation assertions.
- Report commands, SDK/runtime, exit codes, diagnostics, full suite output and skips. No source/fixture edits.


### Dynamic preparation follow-up — retain source creator identity
- Prepared model retains the exact 20-byte non-helper TPLE header identity as `TemplateCreatorStamp`, based on DEC-38 native `SetCreator` behavior and Paladin's measured TPLE-header / LRENTDAT-stamp byte equality.
- This is source provenance only; optional stamp presence and serialization policy remain unresolved. No writer code added.
- Regression checks: 20-byte preservation, Paladin TPLE-to-record byte equality, defensive copy. Commits `19043ea`, `33073f5`, `2fa8b79`.

- DEC-41 scope update: validation target is the exact current branch HEAD, including `TemplateCreatorStamp` provenance commits `19043ea` / `33073f5` / `2fa8b79`. Explicitly verify 20-byte retention, Paladin TPLE-to-record stamp equality and defensive copy in addition to the creator flag 2 test and GUID collision tests.


### Sector Data — strict disk-authoritative payload rows
- `ReadPayloadRows` parses selected source-file bytes. Removed the subsequent merge of session-inserted `LoadedScene` items (`MergeAssigned`), which previously made the displayed file tree contain unsaved scene-only objects.
- Sector Data now represents records physically present in the selected file. Session insertions become visible after successful save and payload refresh. Commit `3ecaa25`.
- Grok DEC-40 audit remains read-only and must verify exact-HEAD behavior, source path selection, all supported file formats, and any remaining scene-derived display path.


### Sector Data follow-up — remove legacy scene payload builder
- Removed the unused `ScenePayload` implementation, which constructed a parallel hierarchy from scene items and ProjectContext rather than source-file bytes. No call sites existed. Commit `84fde71`.
- Disk inventory is now built from `ReadPayloadRows` only; Grok DEC-40 must audit the latest HEAD for any other scene-derived inventory paths.


### Sector Data — disk identity vs viewport overlay
- File and folder labels no longer append counts derived from `LoadedScene`. The primary tree shows disk-backed path/name identity only. The optional loose-object row is explicitly marked `unassigned (viewport: N)`; hidden-eye state remains an optional viewport overlay.
- Commit `451132d`. This avoids presenting scene counts as file-record counts; actual parsed record counts remain in the expanded file payload diagnostics.


### Sector Data — remove unused scene source indexes
- Removed unused per-source `LoadedScene.Item` indexes and accessors after their only payload consumers were removed. The remaining scene-derived state is limited to viewport overlays (hidden/visibility and unassigned-object indication), not file inventory membership or payload construction. Commit `6854e73`.


### Sector Data — expose `.sec` and `.lrent`
- Added `.sec` and `.lrent` to the file-tree filter, expandability, and sector-payload classification. The existing readers are reused: `.sec` through `SecDat.Read`, `.lrent` through `WorldFile.Open` / LrentdatExtractor metadata. No new parser semantics introduced. Commit `071dc0d`.
- Grok DEC-43 assigned to validate exact latest HEAD, build/tests, and remaining scene-overlay boundaries. UI acceptance remains open.


### Sector Data — report broken index reads
- `ReadStems` now logs `.secdat` parse failures with file path and exception; `EnsureStemMap` logs directory enumeration failures with root and exception. Previously both were silently swallowed. Commit `d1d4eb6`.
- This is diagnostic visibility only; structured parse status in the disk inventory remains open.


### Sector Data — manifest and legacy read diagnostics
- `DescribePayloadRead` summaries now log for `.sec`, `.secdat`, and `.lrent` alongside `.node` and `.lrentdat`, so manifest counts and legacy payload outcomes are visible. Commit `7094b08`.
- This is not yet a claim that manifest entries are navigable file rows or that `.lrent` is fully validated. Grok DEC-44 owns exact-HEAD validation and corpus evidence.


### Correction — `.sec` metadata vs `.secdat` layer manifest
- Retail-runtime evidence in `docs/re/secdat/SECDAT_RUNTIME.md` shows `.sec` is the sector metadata extension; `GetDataFileExt@gCSector` is `.secdat`, and `DoLoadData@gCSector` reads dynamic/geometry stem lists from `.secdat`. `.sec` is not a `SecDat` list.
- GWE now lists `.sec` as non-expandable metadata and only parses `.secdat` via `SecDat.Read`. Sibling label disambiguation includes `.sec` and `.lrent`. Commits `8c24f37`, `04f6178`, `260df64`.
- Earlier `.sec`-through-`SecDat.Read` exposure from `071dc0d` was incorrect and is corrected. Grok DEC-45 must verify archive `.lrent` versus data `.lrentdat` semantics and exact-HEAD tests.


### Correction — `.lrent` header vs `.lrentdat` entity payload
- Retail format evidence in `docs/re/lrent/README.md` shows `.lrent` is a `gCDynamicLayer` header/properties object; the adjacent `.lrentdat` stores entities. `WorldFile.Open` rejects the measured `.lrent` controls. Sector Data now lists `.lrent` as non-expandable metadata and only parses `.lrentdat` as entity payload. Commit `2a52483`.
- Current extension roles: `.sec` metadata; `.secdat` layer manifest; `.lrent` dynamic layer header; `.node` static geometry/entity payload; `.lrentdat` dynamic entity payload. Grok DEC-46 to validate and assess manifest navigation from corpus evidence.


### Sector Data — geometry header visibility
- `.lrgeo` is the `gCGeometryLayer` header and `.lrgeodat` is its separate spatial-context/ContextBox data file. Both are now visible in the disk-authoritative Sector Data tree; neither is expandable pending a validated reader. Commit `3f724d7`.
- Grok DEC-47 assigned to reconcile `.secdat` stem lists with retail `.lrent/.lrentdat` and `.lrgeo/.lrgeodat` paths, census missing/ambiguous/Unicode cases, and recommend manifest navigation model.


## DEC-49 — Template-backed Dynamic Entity record append (constrained first writer)
- Source implementation is in `WorldFile.TryAppendDynamicEntityFromTemplate`.
- It currently requires a same-document seed record with envelope `gCEntity 0x40` / `eCDynamicEntity 0x53` and an exact ordered Property Set-name match to the selected TPLE. It replaces the class blocks with converted TPLE data and patches instance GUID, name string index and world/local transform. The seed's existing creator-stamp presence controls whether the TPLE 20-byte identity is written.
- Non-template common-body fields are copied from the seed. Therefore this is not yet a universal TPLE writer, empty-layer factory, or game-accepted placement. The Paladin round-trip harness and exact-HEAD build are pending.
- Next: verify writer, separate donor seed from destination, create a valid empty `.lrentdat` shell, then expose a minimal Entity Admin creation action and test a disposable world copy.


### DEC-49 update — empty dynamic shell and external seed (2026-12-25)
- `NewLrentShell` now preserves the measured LRENTDAT header while starting with zero entities and an empty string table.
- `TryAppendDynamicEntityFromTemplate` has an overload that accepts a seed file separate from the destination shell. External seed records become unparented roots; donor links are not copied.
- This makes a one-entity `.lrentdat` file constructible without retaining donor entities in the destination. Exact-HEAD harness and retail runtime load are pending; UI placement and full template-driven common-field serialization remain open.


### DEC-49 review hardening (2026-12-25)
- Appended in-memory entity bounds are now copied from the shifted raw record, ensuring the inspector/model sees exactly the values that serialization will persist. Harness compares all four bounds arrays against the reopened record.
- Exact-HEAD build/harness and disposable retail runtime acceptance remain pending.


### DEC-49 seed-tail safety (2026-12-25)
- Writer validates aligned entity/raw/deleted collections and reparses the entire seed class tail from raw bytes using the donor string table. It refuses to replace a class tail if any trailing or inconsistent bytes remain outside the measured layout.
- A negative harness case verifies such rejection leaves the empty destination unchanged. Exact-HEAD build/harness remains pending.


## DEC-50 — Entity Admin Dynamic creation vertical slice (planned; blocked by DEC-49 gate)
- Current state: Entity Admin supports browsing/inspection of existing NODE/LRENTDAT records, TPLE catalog/audit, template-chain inspection, show-in-world and GUID copy. It has no creation UI.
- Current save pipeline: `SectorSaveService` saves scene-selected objects through donor cloning/adoption. It does not yet call `TryAppendDynamicEntityFromTemplate`.
- First target: a constrained create action that selects a TPLE, a compatible measured seed (including external donor), a target sector `.lrentdat`, instance name and world transform; calls the DEC-49 writer; saves to a disposable project copy; reopens and verifies the new record in Entity Admin and viewport.
- For a genuinely new layer, use `NewLrentShell` only after confirming the target sector's required `.lrent`/`.secdat` registration from measured files. Never invent metadata or overwrite original game data.
- Gate: no DEC-50 code until exact-HEAD DEC-49 solution build, Formats.Tests build and full harness pass. Retail game acceptance is a separate later check.


### DEC-49 follow-up — world matrix and TPLE string references (2026-12-25)
- Fixed missing world-matrix serialization: the writer now writes all 16 requested world floats at the start of the transform block; local matrix remains separately written at offset +64.
- Harness now checks all 16 reopened world-matrix components.
- TPLE `CurrentTask`/`LastTask` string references still fail the reopened destination-table assertion. Investigate source indices, raw PropertySetBlob/type, mapped indices, pre/post-Bytes table and reopened raw index before modifying conversion logic. Retail load remains blocked until harness passes.


### DEC-49 string investigation resolved
- Grok's diagnostic report confirms the remap preserves source TPLE values; the old assertion incorrectly expected a world-instance value. `a83567a` corrects both append-path tests. Matrix probes passed; full harness rerun and retail acceptance remain pending. DEC-50 gate unchanged.


### DEC-50 UX decision — viewport-first placement
- Primary creation workflow is in the viewport. The user chooses a TPLE from the catalogue/Create menu and places it by clicking in the scene; transform gizmo handles adjustments. Name can default from template, GUID is automatic.
- Entity Admin is the catalogue and advanced inspector, not a required multi-step technical wizard. Compatible seed resolution, sector/layer routing, string-table handling and TryAppendDynamicEntityFromTemplate are internal implementation details.
- First slice targets an existing Dynamic layer. New-layer creation is allowed only after its `.lrent`/`.secdat` registration is supported by measured source files. Verify save/reopen on a disposable project copy.


### DEC-50 interaction — RMB Create Entity
- RMB in viewport -> Create Entity -> Dynamic or Static.
- First Dynamic path creates NPCs directly. The user chooses an NPC TPLE from a filtered chooser (identified by parsed `gCNPC_PS`), then receives a preview in front of the camera and places it in the viewport. No separate NPC classification step.
- Editor automatically generates name/GUID, chooses compatible seed and target sector Dynamic layer, then persists through the original LRENTDAT format. First slice targets an existing Dynamic layer.
- Static placement is a separate branch and format path, not a call to the Dynamic writer.


## DEC-51 — One-click Diego NPC (assigned to Grok; runtime-first acceptance)
- Goal: a single user action creates a new Diego NPC in the open disposable test world, including complete inherited NPC Property Sets and any proven required FreePoint/link. User does not choose templates, seeds, GUIDs, layers or edit files.
- Grok uses local game access to measure the canonical Diego TPLE/base chain, known-good instance, complete class list, FreePoint TPLE/instance and exact relation. Compare with other NPCs. Clone/adapt through DEC-49 or a documented extension, regenerate identifiers and remap references.
- Required proof: build, harness, save/reopen, unique GUID/link checks, then launch Gothic 3 with disposable world and observe the new Diego. Viewport visibility or binary round-trip alone is insufficient.
- Assistant implements one-button UI only after Grok returns a measured API/data contract. Retail originals must remain unchanged.


## DEC-52 — Production Diego bundle factory API
- Convert DEC-51's measured TEMP prototype into an atomic production Formats API creating Diego + Stand FreePoint + Head + Body with fresh GUIDs, remapped NPC PropertyIDs, parent links and Owner proxies.
- Add permanent regression tests for structure, references, transforms, uniqueness, atomic failure, save/reopen and source immutability. Test on disposable testLevel_DEC23 using its already registered Dynamic layer.
- Grok owns production Formats API, tests and local Gothic 3 runtime check; no WPF UI. ChatGPT integrates one-button UI after API contract is stable.


## DEC-53 — One-click Diego viewport command (first UI slice)
- RMB -> Create Entity -> Dynamic -> Diego (NPC) invokes `WorldFile.TryCreateDiegoBundle` with the open project's existing SysDyn layer and configured game Data root.
- Action creates a timestamped backup automatically, refuses missing/ambiguous Dynamic layers, and does not invent sector metadata. Initial transform is near camera target. Static branch remains disabled pending its own writer/factory.
- Current scene index invalidation is requested; project reopen refreshes viewport. Build and interactive WPF validation remain outstanding. Only use a disposable project copy, never retail game world.


### DEC-54 — sector-aware Dynamic destination
- One-click Create Diego now has a destination picker populated from enabled `.wrldatasc` sectors and their `.secdat`-registered `.lrentdat` files. It does not infer a target from `SysDyn` folder names.
- Sector/layer storage selection is independent of the NPC's world transform. Paths must resolve uniquely inside the active project's world directory. A timestamped backup is made before writing; retail game Data is never modified.
- WPF build and manual interaction verification remain pending.


### DEC-55 — safe destination and initial camera placement
- Initial Diego transform follows the active camera view direction (25 world units from eye), not a fixed X-axis offset.
- `.lrentdat` resolution is restricted to the active world's canonical root and ambiguous leaf matches are rejected. Build and runtime verification remain pending.


### DEC-56 — Create Diego UI re-verification
- Addressed DEC55 blockers: missing `MeshViewport` namespace import, `.secdat` registered stem extension, mismatched configured vs indexed game Data roots, and render/file coordinate axis conversion.
- Grok must verify full Debug solution, Formats.Tests, full harness, exact DataRoot and registered sector destination on disposable `testLevel_DEC52`, then test UI write/save/reopen on disposable copy. No user testing until these pass.
