# DEC-52 — Production Diego factory API

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `a8f3486c45dfcf6e6c18a9a6ffbeb7473abf1814`
**Тикет:** DEC-52 Production Diego factory API
**Правило:** WPF UI, Save world и original game files не редактировались. Gothic 3 запускал пользователь после копирования disposable мира.

Связанные документы: [DEC51_DIEGO_NPC.md](DEC51_DIEGO_NPC.md), [README.md](README.md), [../lrentdat/DEC49_EXACT_HEAD.md](../lrentdat/DEC49_EXACT_HEAD.md), [../proxy/README.md](../proxy/README.md).

Этот файл измеряет factory/tests, добавленные поверх exact HEAD `a8f3486`. Назначение DEC-52 пришло docs-only коммитами `524d1d6`/`5f5d6e9`/`a8f3486`.

## 1. Сборка и harness

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 ошибок, 90 предупреждений.
- Formats.Tests `--no-incremental` — exit 0, 0 ошибок, 44 предупреждения.
- Полный harness — exit 0, девять passed suite lines, ноль skip.

Suite lines:

1. Proxy parser/resolver tests passed.
2. PropertyID candidate index tests passed.
3. Synthetic format-gap rejection tests passed.
4. Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed.
5. DEC-52 Diego factory tests passed.
6. Local corpus format-gap tests passed.
7. Runtime Game.dll control tests passed.
8. Runtime SharedBase.dll control tests passed.
9. Runtime Engine.dll control tests passed.

Host SDK `11.0.101`. Runtime `Microsoft.NETCore.App 8.0.34`.

## 2. Production API

Файл: `GenomeWorldEditor.Vortice.Formats/World/WorldFile.DiegoFactory.cs`.

Публичный контракт:

- `WorldFile.TryCreateDiegoBundle(WorldFile destination, DiegoFactoryCatalog catalog, float[] worldMatrix, out DiegoBundleResult result)`
- `WorldFile.TryCreateDiegoBundle(string destinationPath, DiegoFactoryCatalog catalog, float[] worldMatrix, out DiegoBundleResult result)`

`DiegoFactoryCatalog` принимает только `DataRoot` и сам находит измеренные TPLE/seed пути. Пользователь не выбирает seed, TPLE, FreePoint или child objects.

`DiegoBundleResult` возвращает индексы и GUID Diego/Stand/Head/Body плюс diagnostics.

Создание атомарно: работа идёт на snapshot/working copy; destination `WorldFile` или файл меняется только после полного успеха. Неуспех оставляет destination byte-for-byte unchanged.

## 3. Измеренные источники

- Diego TPLE `Templates\NPC\Welt_Charaktere\Vier_Freunde_Diego.tple`, stamp `AF238290D40B354793440B9BD0F5144800000000`, 16 NPC sets.
- Stand TPLE `Templates\Navigation\Navigation\Nav_Freepoints_Stand.tple`, stamp `8B5872C18FD4F24BBA2EA6BA8BC3C4C900000000`, 2 sets.
- Head TPLE `Templates\NPC\__Master_Humans\HumanBodyParts__Heros_Head_Diego.tple`, stamp `E2B57C4F8F3A0B40B4D4F3B76171341400000000`, sets `gCItem_PS,gCInteraction_PS,eCVisualAnimation_PS`.
- Body TPLE `Templates\NPC\__Master_Humans\HumanBodyParts_Body_Body_Out_Novice_02.tple`, stamp `26BF147E4688B546977F6C6F377EC31C00000000`, те же 3 sets.
- NPC seed: Paladin `.lrentdat` entity stamp `8DC4D83E7F43C6488D13B2A08B1A2CC400000000`.
- Stand/Head/Body seeds: SysDyn `.lrentdat`, поиск по creator stamp и ordered Property Sets. TEMP probe нашёл Stand seed index 1651, Head 364, Body 365.

Retail Head/Body: world совпадает с Diego, local identity, parent Diego, Owner `01 00 01` + Diego GUID + tail `00000000`.

Diego TPLE navigation:

- `WorkingPoint` `6D62C61F...` tail `00000000`
- `RelaxingPoint` `EF0EBC55...` tail `00000000`
- `SleepingPoint` `AEF515F1...` tail `00000000`
- массивы по 2 элемента; второй ID `3EEC87AF...` tail `1BF40800`
- `LastUseableNavigationZoneID` `9F6F36FD...` не является FreePoint и не remapped

## 4. Writer extensions

Type-aware remap ходит только по `gCNavigation_PS` полям `WorkingPoint`, `RelaxingPoint`, `SleepingPoint`, `WorkingPoints`, `RelaxingPoints`, `SleepingPoints`. Заменяется 16-byte GUID, измеренный DWORD tail сохраняется. Произвольные 16-byte последовательности не ищутся.

Head/Body `gCInteraction_PS.Owner` расширяется с пустого `010000` до измеренного 23-byte proxy. Class size и property size обновляются. Parent links: Head/Body -> Diego. Если в destination есть `RootEntity`, Diego и Stand parentятся к нему. Пустой `testLevel01.lrentdat` не содержит `RootEntity`, поэтому Diego и Stand остаются roots.

Stand ставится в requested transform с Z-10, как в DEC-51 prototype. Head/Body получают world Diego и identity local после parent.

## 5. Disposable testLevel_DEC23

Источник не открывался на запись:

- `D:\Data\testLevel_DEC23\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrentdat` SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`
- `.lrent` / `.secdat` не менялись
- `D:\Data\testLevel` не открывался

Постоянный тест копирует слой в `%TEMP%\gwe-dec52-factory-tests\testLevel01.lrentdat`, вызывает file API, reopen проверяет 4 GUID, stamps, 16/2/3/3 classes, navigation links, Owner/parent, transforms и atomic failure. Source hashes после factory совпадают с baseline.

Дополнительный in-memory тест на копии Paladin подтверждает parent Diego/Stand -> `RootEntity`.

Новые `.lrent`/`.secdat` metadata не создавались.

## 6. Gothic 3

Этот чат не перезаписывал live `D:\Gothic 3\Data\Projects_compiled`. Пользователь скопировал disposable мир сам.

Собранная копия: `D:\Data\testLevel_DEC52`. Factory записала Diego bundle в `testLevel01.lrentdat`:

- размер 21215 байт, SHA-256 `000119EF345177F70BC362F65E1173C3402C0A789111680480147F01EA5A6B20`
- Diego `-1400,0,50`, Stand `-1400,0,40`
- GUID Diego `7DC5A62A26EF604ABC7829E2E1DD5007`, Stand `AA9E41C11E89F6489D3EEA4AD1C72F8E`
- `.lrent` / `.secdat` не менялись
- `D:\Data\testLevel` и `D:\Data\testLevel_DEC23` `testLevel01.lrentdat` остались SHA-256 `76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E`

После копирования пользователя live game `D:\Gothic 3\Data\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrentdat` совпал с этой копией: 21215 байт, тот же SHA-256. Игровой ландшафтный меш остался 8734 байта.

Пользователь прислал скриншот Gothic 3: NPC с именем «Диего», голова и тело на месте, мир testLevel загружен. Затем пользователь подтвердил: «со спавно порядок». Runtime spawn Diego в Gothic 3 принят по этой пользовательской проверке.

GWE WPF / Save world по-прежнему не вызывают `TryCreateDiegoBundle`. DEC-50 UI не начинался.

## 7. Что не выполнялось

Interactive WPF UI не запускался. Original Genome не запускался. DEC-17 не закрывался. NODE `0x38`/`0x48` не интегрировались.
