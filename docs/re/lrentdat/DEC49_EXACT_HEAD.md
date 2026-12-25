# DEC-49 — exact-HEAD writer verification after a83567a

**Дата:** 2026-12-25
**Ветка:** `gwe_projectStruct`
**Владелец evidence:** Grok
**HEAD измерения:** `ba34d798d54d6b43cab6b7cdf766fc8c179d4ba9`
**Тикет:** Active DEC-49 verification
**Правило:** writer, Formats.Tests, fixtures и original game files не редактировались.

Этот файл измеряет exact HEAD `ba34d79`. Код writer/tests совпадает с `a83567a`. После `a83567a` изменились только `AGENTS.md`, `docs/DECOMPILATION_ROADMAP.md` и `gwe_changelog.txt`.

## 1. Сборка и harness

- `dotnet build GenomeWorldEditor.Vortice.sln -c Debug --no-incremental` — exit 0, 0 ошибок, 90 предупреждений.
- Formats.Tests `--no-incremental` — exit 0, 0 ошибок, 44 предупреждения.
- Полный harness — exit 0, восемь passed suite lines, ноль skip.

Host SDK `11.0.101`. Runtime `Microsoft.NETCore.App 8.0.34`.

Harness проверяет оба append path: CurrentTask/LastTask равны TPLE, все 16 world-matrix components сохраняются после reopen, seed-tail `0x7F` отвергается без мутации пустой оболочки.

## 2. Disposable copy

Источник: `D:\Data\Data\Projects_compiled\G3_World_01\Myrtana\Vangard_City\G3_Myrtana_01_Vangard_NPC_01`.
Копия: `%TEMP%\gwe-dec49-retail-copy`.
TPLE: `D:\Data\Data\Templates\NPC\_NPCs\Rebells_Paladin_02.tple`.

До и после записи:

- Paladin `.lrentdat` SHA-256 `D4ED28FCAF026262C84E59E84EC36638D598679339B7B75C20C87B72F9298A6B`
- TPLE SHA-256 `B230B0D9C838316C61D78011D7E7F93155A1E973F662F7F41527C94453F6E1F0`
- Loose `D:\Gothic 3\Data\Projects_compiled\...\G3_Myrtana_01_Vangard_NPC_01.lrentdat` отсутствует

На копии:

- same-document append entity `GWE_Test_Paladin_Instance`, world `1,0,0,0,0,1,0,0,0,0,1,0,125,0,0,1`, CurrentTask/LastTask dest idx 112 empty
- empty-shell append entity `GWE_Empty_Shell_Paladin`, world `...,250,0,0,1`, CurrentTask/LastTask dest idx 105 empty
- оба `Bytes()` reopen и повторный `Bytes()` стабильны
- исходные байты копии `.lrentdat` не менялись; generated files писались только в TEMP

`FAILS=0`.

## 3. Что не выполнялось

Процесс Gothic 3 не запускался. Retail playtest generated `.lrentdat` не выполнялся. Writer не подключён к WPF / Save world. DEC-50 не начинался. Original Genome не запускался.
