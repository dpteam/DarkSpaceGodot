# Dark Space — струнная физика и квантовая гравитация: Phase 0 (ядро)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/PhysicsTheory/**`
(namespace `DarkSpace.Core.PhysicsTheory`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`,
golden, UI, сеть и сейвы **не интегрирована**; существующие файлы не изменялись.
**Основание:** `ROADMAP.md` → «Струнная физика, квантовая гравитация и математическое ядро (адаптация)»,
«Карта мироздания и межзвёздные путешествия» (пункт про «Взлом физики»), «Космос — действительно настоящий»;
`AGENT.md` §3 (детерминизм) и §4.1 (physics-first); `docs/exotic-physics-phase0.md`,
`docs/cosmos-study-physics.md`, `docs/universe-map-phase0.md`, `src/Core/Guide/GuideContent.cs` (стиль лора).
**Область изменений:** только новые файлы `src/Core/PhysicsTheory/*.cs`,
`tests/UnitTests/PhysicsTheory*Tests.cs`, `tests/UnitTests/PhysicsTheoryTestKit.cs`,
`docs/string-physics-phase0.md`.

---

## 1. Что реализовано

- **Кодекс теорий** `TheoryCatalog` — 18 записей `TheoryDefinition`:
  16 обязательных (струны, суперструны, бозонные, гетеротическая, полевая, квантовая струна, М-теория,
  браны, D-браны, голография, Калаби—Яу, Кац—Муди, E₈, суперсимметрия, супергравитация, квантовая
  гравитация) плюс петлевая квантовая гравитация и теория всего.
  Для каждой: название, краткое и «по-простому» объяснение, ветка, глубина/сложность 1..5, пререквизиты,
  уровни понимания 0..N, наблюдения/эксперименты, упрощённые формулы/константы, лорные заметки,
  связь с объектами (`TheoryLinkTarget`), риски и статьи кодекса (заголовок + абзацы).
- **Древо исследований** `TheoryTree` — 25 узлов `TheoryTechNode` в ветках
  `Strings → Superstrings → M-Theory / Holography / QuantumGravity`: пререквизиты-узлы, стоимость
  (кредиты/данные/артефакты/игровое время), эффекты `TheoryEffectFlags`, риск/авария, побочки и
  «что открывается». Разблокировка — `TheoryTree.Evaluate`/`TryUnlock`, прогресс — `TheoryProgress`.
- **Лаборатории/мини-игры (данные)** `TheoryLabCatalog` — 6 активностей: визуализация Калаби—Яу,
  струнный резонатор, настройка браны/D-браны, калибровка E₈, суперсимметричные пары,
  голографическая проекция. Сложность, фазы, допуск, длительность, награды/чертежи, шанс и штраф аварии,
  связь с теориями. Детерминированная оценка — `TheoryLabScoring`.
- **Состояние и сохранение** `PhysicsTheoryState` + `PhysicsTheorySaveState` (JSON camelCase, схема 1):
  понимание, узлы, записи лабораторий, активная сессия; клампы числовых полей и отбраковка битых данных.
- **Детерминированный риск** `TheoryHash` (FNV-1a 64) — без `System.Random`, времени и `Guid`.
- **Тесты** `tests/UnitTests/PhysicsTheoryCatalogTests.cs`, `PhysicsTheoryTreeTests.cs`,
  `PhysicsTheoryLabTests.cs`, `PhysicsTheoryPersistenceTests.cs` — 69 тест-кейсов (xUnit):
  каталог/уникальность/пререквизиты, прогресс/понимание/разблокировки/эффекты/отказы, ветки/стоимость/риски,
  лаборатории/награды, JSON round-trip/битые данные, детерминизм, запрещённые API.

### Файлы модуля

| Файл | Основные типы/методы |
|---|---|
| `src/Core/PhysicsTheory/PhysicsTheoryEnums.cs` | `TheoryBranch`, `TheoryLinkTarget`, `TheoryEffectFlags`, `TheoryRiskLevel`, `TheoryUnlockFailure`, `TheoryLabKind` |
| `src/Core/PhysicsTheory/TheoryModels.cs` | `TheoryConstant`, `TheoryFormula`, `TheoryUnderstandingLevel`, `TheoryArticle`, `TheoryDefinition` |
| `src/Core/PhysicsTheory/TheoryCatalog.cs` | константы 18 id, `All/ById/Count/Find/TryGet/Get/InBranch`, общие уровни |
| `src/Core/PhysicsTheory/TheoryCatalog.Strings.cs` | струны, бозонные, суперструны, гетеротическая, полевая, квантовая струна |
| `src/Core/PhysicsTheory/TheoryCatalog.MTheory.cs` | М-теория, браны, D-браны, голография, Калаби—Яу |
| `src/Core/PhysicsTheory/TheoryCatalog.MathPhysics.cs` | Кац—Муди, E₈, суперсимметрия, супергравитация, квантовая гравитация, петли, теория всего |
| `src/Core/PhysicsTheory/TheoryCost.cs` | `TheoryCost`, `TheoryBudget` (`Covers`, `Spend`, клампы) |
| `src/Core/PhysicsTheory/TheoryTechNode.cs` | `TheoryTechNode` |
| `src/Core/PhysicsTheory/TheoryTree.cs` | 25 id узлов, `All/Roots/InBranch/Find/TryGet/Get/Evaluate/TryUnlock/EffectsOf` |
| `src/Core/PhysicsTheory/TheoryTree.Nodes.cs` | данные 25 узлов |
| `src/Core/PhysicsTheory/TheoryProgress.cs` | `TheoryUnderstandingEntry`, `TheoryProgress` (`Study`, `UnderstandingOf`, `IsUnlocked`, `HasEffect`) |
| `src/Core/PhysicsTheory/TheoryUnlockResult.cs` | `TheoryUnlockResult` (успех/причина/эффекты/остаток бюджета/авария) |
| `src/Core/PhysicsTheory/TheoryLabModels.cs` | `TheoryLabReward`, `TheoryLabPenalty`, `TheoryLabActivity`, `TheoryLabOutcome`, `TheoryLabRecord`, `TheoryLabSession` |
| `src/Core/PhysicsTheory/TheoryLabCatalog.cs` | 6 активностей, `All/ById/ForTheory/Find/TryGet/Get` |
| `src/Core/PhysicsTheory/TheoryLabScoring.cs` | `GradeFor`, `Evaluate`, `ApplyUnderstanding` |
| `src/Core/PhysicsTheory/TheoryHash.cs` | `Fnv1a64`, `Unit`, `Roll` |
| `src/Core/PhysicsTheory/PhysicsTheoryState.cs` | состояние, сессии лабораторий, записи |
| `src/Core/PhysicsTheory/PhysicsTheorySaveState.cs` | DTO схемы 1, `FromState/ToState/ToJson/FromJson/TryFromJson/Validate` |
| `tests/UnitTests/PhysicsTheoryTestKit.cs` | общие помощники тестов |
| `tests/UnitTests/PhysicsTheoryCatalogTests.cs` | каталог, пререквизиты, формулы, статьи, запрещённые API |
| `tests/UnitTests/PhysicsTheoryTreeTests.cs` | ветки, стоимость, отказы, эффекты, детерминизм |
| `tests/UnitTests/PhysicsTheoryLabTests.cs` | каталог лабораторий, оценка, награды, сессии |
| `tests/UnitTests/PhysicsTheoryPersistenceTests.cs` | JSON round-trip, клампы, битые данные |

---

## 2. Каталог теорий

Все записи — чистые данные. Ветка задаёт положение в древе, глубина/сложность — ориентир для UI и
баланса, пререквизиты образуют ацикличный граф (проверяется тестом). Уровни идут подряд от 0
(«Не знаком») до максимума; у большинства теорий 4 уровня, у ключевых — 5.

| Id | Название | Ветка | Глубина | Сложность | Пререквизиты |
|---|---|---|---|---|---|
| `string-theory` | Теория струн | Strings | 3 | 4 | — |
| `bosonic-string-theory` | Бозонные струны | Strings | 2 | 3 | strings |
| `superstring-theory` | Суперструны | Superstrings | 4 | 5 | strings |
| `heterotic-string-theory` | Гетеротическая струна | Superstrings | 4 | 5 | superstrings, bosonic |
| `string-field-theory` | Полевая теория струн | Strings | 3 | 5 | strings, bosonic |
| `quantum-string-theory` | Квантовая струна | QuantumGravity | 4 | 5 | strings, bosonic |
| `m-theory` | М-теория | MTheory | 5 | 5 | superstrings, supergravity |
| `brane-theory` | Браны | MTheory | 4 | 4 | m-theory |
| `d-brane-theory` | D-браны | MTheory | 4 | 5 | branes |
| `holographic-principle` | Голографический принцип | Holography | 5 | 5 | d-branes, quantum-gravity |
| `calabi-yau-space` | Пространство Калаби—Яу | Superstrings | 4 | 5 | superstrings, supersymmetry |
| `kac-moody-algebra` | Алгебра Каца—Муди | Strings | 3 | 4 | bosonic |
| `e8-lie-group` | Группа Ли E₈ | Superstrings | 4 | 5 | heterotic, kac-moody |
| `supersymmetry` | Суперсимметрия | Superstrings | 3 | 4 | superstrings |
| `supergravity` | Супергравитация | MTheory | 4 | 5 | supersymmetry |
| `quantum-gravity` | Квантовая гравитация | QuantumGravity | 5 | 5 | quantum-string, supergravity |
| `loop-quantum-gravity` | Петлевая квантовая гравитация | QuantumGravity | 4 | 5 | quantum-gravity |
| `theory-of-everything` | Теория всего | QuantumGravity | 5 | 5 | m-theory, holography, e8, d-branes |

**Связи с объектами:** каждая теория объявляет `TheoryLinkTarget` (ЧД, червоточины, аномалии, браны,
планемо, двигатели, сканеры, мегаструктуры). Например, теория струн связана с ЧД/червоточинами/
аномалиями/двигателями/сканерами/планемо, голография — с ЧД и червоточинами, теория всего — со всеми
ключевыми системами. Это только данные для будущих экранов и гейтов.

---

## 3. Формулы и упрощения

Формулы хранятся как **строки и константы** (`TheoryFormula`, `TheoryConstant`) и нигде не исполняются.
Модуль не подставляет их в физику мира, не парсит выражения и не зависит от единиц симуляции.

Примеры данных:

- натяжение струны `T = 1 / (2π α′)`; спектр `M² = N / α′`;
- критические размерности `D = 26` (бозонная), `D = 10` (суперструна), `D = 11` (М-теория);
- гетеротическая калибровка `E₈ × E₈` или `SO(32)`, `dim E₈ = 248`, `|Φ| = 240`;
- голография `S ≤ A / (4 ℓ_P²)`, `AdS₅ × S⁵ ↔ N = 4 SYM`;
- Калаби—Яу `χ = 2(h^{1,1} − h^{2,1})`;
- квантовая гравитация `ℓ_P = √(ħG/c³)`, `S = k_B c³ A / (4 G ħ)`;
- объединение `M_GUT ~ 10¹⁶ ГэВ`, `α_GUT ≈ 1/40`.

**Сознательные упрощения:**

- `α′` в каталоге равен 1 в условных единицах: важен порядок мод, а не реальный масштаб 10⁻³⁸ м²;
- константы Планка/Больцмана/скорости света приведены в СИ как справочные данные, а не как рабочие
  параметры симуляции;
- «полевая» и «квантовая» струна описаны схематичными действиями без меры и регуляризации;
- «Взлом физики» в лоре — инженерный обход ограничений, а не доказательство теории всего.

---

## 4. Древо исследований

25 узлов, ветки: Strings (5), Superstrings (4), MTheory (7), Holography (3), QuantumGravity (6).
Узел требует: пререквизиты-узлы, минимальное понимание связанной теории, стоимость и бюджет.

| Узел | Ветка | Теория | Понимание | Стоимость (кр/данные/арт/с) | Эффект | Риск |
|---|---|---|---|---|---|---|
| `node-strings-basics` | Strings | strings | 1 | 200/20/0/600 | — | Low |
| `node-strings-tension` | Strings | strings | 2 | 400/40/0/900 | — | Low |
| `node-strings-modes` | Strings | strings | 2 | 450/45/1/900 | — | Low |
| `node-bosonic-spectrum` | Strings | bosonic | 2 | 500/60/0/1200 | — | Moderate |
| `node-super-strings` | Superstrings | superstring | 2 | 900/120/2/1800 | — | Low |
| `node-super-pairs` | Superstrings | supersymmetry | 2 | 1200/160/3/2100 | — | Moderate |
| `node-super-gravity` | MTheory | supergravity | 2 | 1600/220/4/2400 | — | Moderate |
| `node-m-theory` | MTheory | m-theory | 2 | 2600/360/6/3600 | BraneUnderstanding | High |
| `node-branes` | MTheory | branes | 2 | 3000/420/8/3900 | BraneUnderstanding | High |
| `node-d-branes` | MTheory | d-branes | 2 | 3400/480/9/4200 | BraneUnderstanding | High |
| `node-calabi-yau` | Superstrings | calabi-yau | 2 | 2800/400/5/3600 | CalabiYauUnderstanding | Moderate |
| `node-kac-moody` | Strings | kac-moody | 2 | 2200/300/3/3000 | — | Moderate |
| `node-e8-calibration` | Superstrings | e8 | 2 | 3800/560/10/4800 | ScannerUpgrade | High |
| `node-quantum-gravity` | QuantumGravity | quantum-gravity | 2 | 3600/520/9/4500 | — | High |
| `node-holography` | Holography | holography | 2 | 4200/640/12/5400 | HolographicInsight | High |
| `node-holographic-projection` | Holography | holography | 3 | 5200/820/15/6600 | HolographicInsight, ScannerUpgrade | High |
| `node-gravity-shield` | QuantumGravity | quantum-gravity | 3 | 4600/600/10/5400 | GravityShield | High |
| `node-tidal-shield` | QuantumGravity | quantum-gravity | 3 | 5200/700/12/6000 | TidalShield | High |
| `node-wormhole-stabilization` | Holography | holography | 3 | 6200/900/18/7800 | WormholeStabilization | Extreme |
| `node-partial-light` | MTheory | m-theory | 3 | 7000/1000/16/8400 | PartialLightSpeedCheat | High |
| `node-new-engines` | MTheory | m-theory | 3 | 8200/1200/20/9600 | EngineUpgrade | High |
| `node-brane-scanner` | MTheory | d-branes | 3 | 7600/1100/18/9000 | ScannerUpgrade | High |
| `node-megastructures` | QuantumGravity | quantum-gravity | 4 | 9500/1400/24/11000 | Megastructure | Extreme |
| `node-physics-hack` | QuantumGravity | theory-of-everything | 3 | 15000/2200/40/18000 | PhysicsHack | Extreme |
| `node-theory-of-everything` | QuantumGravity | theory-of-everything | 5 | 20000/3000/60/24000 | UnifiedField | Extreme |

**Семантика разблокировки:**

1. `Evaluate(nodeId, progress, budget)` проверяет по фиксированному порядку:
   неизвестный узел → уже открыт → пререквизиты → понимание → кредиты → данные → артефакты → время.
   При успехе возвращает остаток бюджета и будущие эффекты, **не меняя** прогресс.
2. `TryUnlock(...)` вызывает проверку, затем детерминированно решает судьбу аварии
   `TheoryHash.Roll(nodeId + ":accident", attemptIndex, AccidentChance)`, применяет узел к прогрессу и
   возвращает `TheoryUnlockResult` с флагами, остатком бюджета и признаком аварии.
3. Авария не отменяет разблокировку: это лорное/геймплейное последствие (побочки, ремонт, внимание
   фракций), а не скрытый бросок кубика. Одинаковый узел при одинаковом `attemptIndex` даёт одинаковый
   результат навсегда.
4. Эффекты **не сохраняются** отдельно: `TheoryProgress.Effects` пересчитывается из разблокированных
   узлов. Подделанный JSON не может выдать «Взлом физики» без узла.

**Ключевые гейты:**

- `PhysicsHack` требует `PartialLightSpeedCheat`, `WormholeStabilization`, `HolographicProjection`,
  `E8Calibration` и понимания теории всего на уровне 3;
- `PartialLightSpeedCheat` требует М-теории и квантовой гравитации (то есть длинной цепочки);
- `UnifiedField` — финальный узел после «Взлома физики», E₈ и Калаби—Яу.

---

## 5. Лаборатории и мини-игры

| Id | Вид | Сложность | Фазы | Допуск | Длительность | Успех с оценки | Награда | Чертежи |
|---|---|---|---|---|---|---|---|---|
| `lab-calabi-yau` | Калаби—Яу | 4 | 4 | 0.12 | 900 с | 3 | 900 кр / 120 дан / 2 арт / +2 | calabi-yau |
| `lab-string-resonator` | Резонатор | 2 | 3 | 0.20 | 420 с | 3 | 400 / 60 / 1 / +1 | strings-modes, strings-tension |
| `lab-brane-tuning` | Брана/D-брана | 4 | 4 | 0.10 | 780 с | 3 | 1000 / 140 / 2 / +2 | d-branes |
| `lab-e8-calibration` | E₈ | 5 | 5 | 0.08 | 1200 с | 4 | 1600 / 220 / 3 / +2 | e8-calibration |
| `lab-supersymmetric-pairs` | Суперпары | 3 | 4 | 0.15 | 600 с | 3 | 700 / 100 / 2 / +1 | super-pairs |
| `lab-holographic-projection` | Голография | 5 | 4 | 0.10 | 1000 с | 4 | 1400 / 200 / 3 / +2 | holography, holographic-projection |

**Оценка (детерминированная):**

- `p = clamp(performance, 0, 1)`, `Grade = min(5, floor(p·5))`, при `p = 1` — 5;
- успех, если `Grade ≥ MinimumGrade`; награда масштабируется
  `factor = (Grade − Min + 1) / (5 − Min + 1)`;
- кредиты/данные округляются до 2 знаков (`AwayFromZero`), понимание — минимум 1 при успехе;
- артефакты и чертежи — только на оценке 5;
- при провале авария решается `TheoryHash.Roll(labId + ":fail", attemptIndex, FailureChance)`;
  при срабатывании применяется `TheoryLabPenalty` и выставляется `TheoryRiskLevel`.

`PhysicsTheoryState` ведёт активную сессию (`StartLab`, `SetPerformance`, `AdvanceActiveLab`,
`CompleteLab`, `CancelLab`), хранит лучшую оценку/качество/число попыток и начисляет понимание
**первой** связанной теории активности. Кредиты/данные/артефакты возвращаются в `TheoryLabOutcome`:
модуль не трогает экономику мира.

---

## 6. Публичный API (кратко)

```csharp
using DarkSpace.Core.PhysicsTheory;

// Кодекс
TheoryDefinition strings = TheoryCatalog.Get(TheoryCatalog.StringTheoryId);
TheoryDefinition mTheory = TheoryCatalog.Get(TheoryCatalog.MTheoryId);
IReadOnlyList<TheoryDefinition> qg = TheoryCatalog.InBranch(TheoryBranch.QuantumGravity);
TheoryArticle article = strings.Articles[0];
int maxLevel = strings.MaxUnderstandingLevel; // 5

// Прогресс и понимание
var progress = new TheoryProgress();
int level = progress.Study(TheoryCatalog.StringTheoryId, 3); // кламп на максимум
bool knowsMTheory = progress.UnderstandingOf(TheoryCatalog.MTheoryId) >= 2;

// Древо
TheoryTechNode node = TheoryTree.Get(TheoryTree.StringsBasicsNodeId);
var budget = new TheoryBudget(5000.0, 1000.0, 20, 20_000.0);
TheoryUnlockResult check = TheoryTree.Evaluate(node.Id, progress, budget);
TheoryUnlockResult unlock = TheoryTree.TryUnlock(node.Id, progress, budget, attemptIndex: 0);
TheoryEffectFlags effects = progress.Effects;
bool physicsHack = progress.HasEffect(TheoryEffectFlags.PhysicsHack);

// Древо целиком: 25 узлов, 5 веток
IReadOnlyList<TheoryTechNode> roots = TheoryTree.Roots;
IReadOnlyList<TheoryTechNode> mTheoryNodes = TheoryTree.InBranch(TheoryBranch.MTheory);

// Лаборатории
TheoryLabActivity lab = TheoryLabCatalog.Get(TheoryLabCatalog.StringResonatorLabId);
TheoryLabOutcome outcome = TheoryLabScoring.Evaluate(lab, performance: 1.0, attemptIndex: 0);
var state = new PhysicsTheoryState(progress);
state.StartLab(lab.Id, gameSeconds: 120.0);
state.SetPerformance(0.8);
TheoryLabOutcome? finished = state.CompleteLab();

// Сохранение
PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(state);
string json = save.ToJson();
PhysicsTheorySaveState parsed = PhysicsTheorySaveState.FromJson(json);
PhysicsTheoryState restored = parsed.ToState();
```

`TheoryUnlockResult` — `readonly record struct`: `Success`, `Failure`, `NodeId`, `Effects`,
`RemainingBudget`, `AccidentTriggered`, `Risk`. `TheoryBudget` и `TheoryCost` — `readonly record struct`
с клампом отрицательных/неконечных значений; `Spend` бросает `InvalidOperationException` только при
прямом вызове без проверки.

---

## 7. JSON и детерминизм

`PhysicsTheorySaveState` (схема `1`, camelCase, `System.Text.Json`, invariant culture):

```json
{
  "schemaVersion": 1,
  "understanding": [{ "theoryId": "string-theory", "level": 3 }],
  "unlockedNodes": ["node-strings-basics", "node-strings-tension"],
  "labs": [{ "labId": "lab-string-resonator", "bestGrade": 5, "attempts": 2, "bestPerformance": 1.0, "lastSuccess": true }],
  "activeLab": { "labId": "lab-calabi-yau", "phaseIndex": 2, "performance": 0.6, "attemptIndex": 1, "elapsedGameSeconds": 500.0, "startedGameSeconds": 200.0 }
}
```

**Валидация при чтении:**

- версия схемы обязана быть 1; отсутствие списков — ошибка;
- неизвестные теории/узлы/лаборатории, пустые идентификаторы, `null`-записи и дубли — ошибка;
- узел без разблокированного пререквизита — ошибка (защита от подделки прогресса);
- неконечные `double` — ошибка;
- уровни понимания прижимаются к `0..Max`, оценки — к `0..5`, попытки/номера/время — к неотрицательным,
  фаза — к `0..PhaseCount−1`, качество — к `0..1`;
- эффекты в JSON не хранятся и не читаются: только из узлов.

**Детерминизм:** нет `DateTime.Now`, `System.Random`, `Guid.NewGuid`, `GetHashCode` и `Godot`-типов;
хеш — FNV-1a 64 по UTF-16; номер попытки форматируется через `CultureInfo.InvariantCulture`; порядок
списков стабилен (ordinal). Тест сканирует `src/Core/PhysicsTheory/*.cs` на запрещённые API.

---

## 8. Что НЕ входит в Phase 0

- Нет интеграции в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-hash, команды,
  сохранения `SaveGame`, сеть и экономику. Все награды/штрафы — данные для вызывающей стороны.
- Нет UI, сцен, 3D-визуализации Калаби—Яу, шейдеров, звука и LowSpec-режима: каталог лабораторий
  описывает активности, но не рисует их.
- Нет реального расчёта струнных амплитуд, интегралов по мировым листам, спектров Калаби—Яу,
  калибровок E₈ и голографических проекций: формулы — упрощённые строки/константы.
- Нет автоматического размещения теорий/лабораторий по станциям, генерации лекций и озвучки.
- Нет связи с `TravelCapability`/`JumpTech`: флаги `PartialLightSpeedCheat` и `PhysicsHack` пока не
  меняют маршруты, топливо или ETA.
- Нет интеграции с `ExoticPhysics`: щиты, стабилизация червоточин и сканеры не влияют на урон,
  приливы, дозу или линзирование.

---

## 9. План интеграции без ломки golden

1. **«Взлом физики» и путешествия.** В `UniverseMap`/`TravelCapability` добавить маппинг
   `TheoryEffectFlags.PartialLightSpeedCheat → JumpTech.PartialLightCheat`,
   `PhysicsHack → JumpTech.PhysicsHack` (или отдельный провайдер технологии). `TheoryProgress.Effects`
   читается на границе UI/команд, а `JumpCommand` получает уже готовую технологию, как сейчас.
2. **Экзотика и щиты.** `GravityShield`/`TidalShield` передавать в слой урона как множители к
   `ExoticPhysics.TidalAccelerationAcrossShip`/`GravityMagnitudeAt`; `WormholeStabilization` — как
   разрешение на проход и модификатор риска. Ядро экзотики не меняется: оно получает коэффициенты.
3. **Карта и сканеры.** `ScannerUpgrade` — уровень сенсоров в `UniverseMap`/`SystemFlightView`;
   `Megastructure`/`EngineUpgrade` — данные для верфей и новых модулей. Показывать причины отказа
   («нужна М-теория», «нет артефактов») через существующие паттерны `TravelCapability`/`BuildReason`.
4. **Путеводитель и кодекс.** `TheoryArticle` уже имеет заголовок и абзацы: адаптер может собрать
   `GuideSection`/`GuideEntry` из `TheoryCatalog.All` без копирования текста. Уровни понимания дают
   прогресс-блок «что вы знаете»; лорные заметки — врезки.
5. **Экономика и станции.** `TheoryCost`/`TheoryBudget` сопоставить с кредитами, данными и артефактами
   игрока на границе команды; `TheoryTree.TryUnlock` остаётся чистой функцией, а списание — в мире.
6. **Сохранение.** `PhysicsTheorySaveState` подключить как отдельный блок `SaveGame` (схема модуля
   версионируется независимо). Миграции — по `SchemaVersion`; golden снимка не затрагивается, пока
   эффекты не попадут в `SimulationSnapshot`.
7. **UI/3D.** Лаборатории получают представление (2D-панели, затем 3D-визуализации Калаби—Яу,
   резонатор, E₈-калибровка) с LowSpec-режимом; логика оценки уже отделена и детерминирована.
8. **Снимок мира.** Только после явного решения: добавить производные поля (эффекты/технологии) в
   `SimulationSnapshot`, поднять версию digest и вручную пересмотреть golden. До этого модуль живёт
   рядом и не влияет на воспроизводимость.

---

## 10. Проверки

Выполнено локально (Windows, .NET 8, Godot не запускался):

```text
dotnet build src/Core/DarkSpace.Core.csproj -v q          # 0 предупреждений, 0 ошибок
dotnet build tests/UnitTests/UnitTests.csproj -v q        # 0 предупреждений, 0 ошибок
dotnet test tests/UnitTests/UnitTests.csproj --no-build --filter "FullyQualifiedName~PhysicsTheory"
                                                          # 69 пройдено, 0 падений
```

Финальные проверки solution:

```text
dotnet build DarkSpace.sln -v q                           # 0/0
dotnet test tests/UnitTests/UnitTests.csproj              # все unit-тесты зелёные
dotnet test tests/IntegrationTests/IntegrationTests.csproj # все integration-тесты зелёные
```