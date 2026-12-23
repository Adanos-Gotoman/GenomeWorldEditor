# docs/re — reverse engineering GWE

Рабочая ветка: `gwe_projectStruct`.

Этот каталог хранит восстановленные знания, паспорта форматов и evidence. Игровые бинарники, PAK, DLL, PDB и пользовательские проекты сюда не копируются.

## Текущий статус

- **DEC-00R Knowledge Recovery** — собран 2026-12-23. См. [DEC-00R.md](DEC-00R.md).
- **DEC-01 sample manifest** — локальный корпус SHA-256 без бинарников в git. См. [DEC-01_SAMPLE_MANIFEST.md](DEC-01_SAMPLE_MANIFEST.md).
- **LRENTDAT tableless/truncated gap** — разобраны 8 файлов, на которых `WorldFile.Open` бросал `IndexOutOfRangeException`. См. [lrentdat/LRENTDAT_TABLELESS_GAP.md](lrentdat/LRENTDAT_TABLELESS_GAP.md).
- Полные паспорта форматов по шаблону roadmap ещё не закрыты: текущий DEC-01 даёт корпус и первый gap-отчёт, не статус A/B.

## Правила

- Статусы доказанности A/B/C/R/U задаются в `docs/DECOMPILATION_ROADMAP.md`.
- Одно успешное чтение файла не повышает статус до A/B.
- Неизвестные поля остаются RAW/opaque.
- Локальные пути Data/игры указываются как источники; содержимое файлов в git не кладётся.