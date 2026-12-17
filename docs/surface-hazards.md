# Опасности поверхности: жара, лава, ожоги, токсины и радиация

**Дата:** 2026-12-16. **Ветка:** `zz/surface-hazards`.
**Причина:** жалоба игрока «почему я не сгораю в лаве и почему мне "не жарко" на лавовой планете».
Раньше профиль среды и HUD существовали, но: урон жарой отменялся любым активным охлаждением, лава
под ногами ничем не отличалась от камня, радиация/токсичность были только данными, а HUD не показывал
причину урона и защиту. Теперь среда реально действует в вылазке.

**Схема снимка не менялась:** `SimulationSnapshot`, `ExpeditionSnapshot`, `EnvironmentProfile`,
`SnapshotDigest` v9 и golden `7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee`
нетронуты. Опасность — вход тика (`Expedition.Advance`) и вычисляемые presentation-данные HUD.

---

## 1. Модель

`src/Core/Surface/SurfaceHazardModel.cs` — чистая детерминированная функция:

```csharp
SurfaceHazardState Evaluate(
    EnvironmentProfile ambient, SurfaceLayout layout, double x, double z,
    double suitEnergy, double bodyTemperatureC, double radiationDose, SuitHazardGear gear);
```

`Expedition.Advance` берёт `EnvironmentTable.Resolve(...)`, считает `Evaluate`, пишет в снимок и в тик
**локальный** профиль `hazard.Environment` и передаёт `hazard` в `SurvivalSystem.Tick`. HUD
(`SystemFlightView.Surface.EvaluateSurfaceHazard`) вызывает ту же функцию по данным снимка, поэтому
показания и урон не расходятся.

`SuitHazardGear` определяется сканированием рюкзака (`DetectGear`): охладитель, обогреватель, фильтр,
радиационная защита, дозиметр.

### 1.1. Лава (`SurfaceLiquid.Lava`)

| Величина | Формула / константа |
|---|---|
| Контакт (`SurfaceGroundModel.KindAt == Lava`) | `LavaContact01 = clamp01(1 − зазор/0.35 м)` (`LavaContactRangeMeters`) |
| Близость | `proximity = clamp01(1 − зазор/6 м)` (`LavaHeatRangeMeters`) |
| Температура | `ambient + contact·750 + proximity²·280`, кламп до `1200 °C` |
| Ожог | `contact · 16 /с` (`LavaBurnDamagePerSecond`), с охладителем ×0.5 |
| Просачивание жары при активном охлаждении | `HeatDamageRate(temp)·0.12`, с охладителем ×0.05 |
| Охлаждение | `EnvironmentTable`: `min(4, (temp − 45)·0.01)` энергии/с, охладитель ×0.5 |

На вулканическом мире (база ~400 °C) площадка тоже горячая (зазор до уровня лавы 0.65 м): статус
«ЖАРКО», энергия тает на охлаждение, здоровье медленно падает от просачивания жары. Шаг в лаву —
статус «ОЖОГ», красная мигающая полоса и тон тревоги.

### 1.2. Кислота (`SurfaceLiquid.Acid`)

У разлива (5 м) `toxicity + 0.35`, на `Radioactive` ещё `radiation + 0.2`; под ногами — `AcidContact`.
Урон токсинов: `toxicity · 1.5/с` без фильтра, `· 0.08` с фильтром (`ToxicityDamageFactor`/`FilterToxicityFactor`).

### 1.3. Холод

`Ice`/ночь: обогрев тратит энергию `min(4, (−10 − temp)·0.012)`/с (обогреватель ×0.5). При нулевой
энергии — урон `0.4 + Δ·0.02`/с; статус «ХОЛОД»/«ПЕРЕОХЛАЖДЕНИЕ».

### 1.4. Радиация и дозиметр

- Набор дозы: `level · 0.25 · dt` (`RadiationGainFactor`), с модулем `RadiationShieldId` ×0.35
  (`RadiationShieldGainFactor`).
- Урон: выше 30 единиц — `(dose − 30)·0.025/с` (`RadiationDoseDamageThreshold`/`RadiationHealthDamageFactor`).
- Дозиметр (`ItemDefs.DosimeterId`): мощность дозы `RadiationUnits.ToMicroSvPerHour(
  RadiationUnits.DoseRateFromLevel01(level) · 6e-4)` → уровень 1.0 = 600 мкЗв/ч; тревога по порогу
  `DosimeterModel.AlarmThresholdMicroSvPerHour = 100 мкЗв/ч`. Накопленная доза: 1 единица = 10 мЗв
  (`DoseUnitMilliSv`), стадия лучевой болезни — `RadiationDoseModel.ClassifyAcuteDose` (химическое ядро).
- Шкала дозиметра — **игровая**: время на поверхности сжато относительно реального, поэтому фон
  показывается в правдоподобных мкЗв/ч, а доза растёт быстрее (документировано, чтобы не путать с
  физическим расчётом `docs/chemistry-radiation-phase0.md`).

---

## 2. Пороги и предупреждения

| Флаг | Когда | HUD |
|---|---|---|
| `Hot` | локальная температура > +45 °C | статус «ЖАРКО» |
| `Overheat` | температура тела ≥ 39.5 °C | «ПЕРЕГРЕВ», мигание/тон |
| `Burn` + `LavaContact` | контакт с лавой | «ОЖОГ», красное мигание |
| `Cold` | < −10 °C | «ХОЛОД» |
| `Hypothermia` | тело ≤ 35 °C | «ПЕРЕОХЛАЖДЕНИЕ» |
| `Toxicity` | токсичность ≥ 0.25 | «ТОКСИНЫ» |
| `AcidContact` | под ногами/рядом кислота | «КИСЛОТА РЯДОМ/ПОД НОГАМИ» |
| `Radiation` | дозиметр ≥ 100 мкЗв/ч | «РАДИАЦИЯ» |
| `RadiationSickness` | доза ≥ 30 ед. (300 мЗв) | «ЛУЧЕВАЯ БОЛЕЗНЬ» (тост), статус «РАДИАЦИЯ» |

Статус (`SurfaceHazardStatus`) выбирается по приоритету: `Burn > Overheat > Hypothermia > Radiation
(≥0.5 или порог дозы) > Toxicity (≥0.5) > Hot > Cold > Toxicity > Radiation > None`.

HUD-полоса (`SurfaceHudOverlay.DrawHazard`, `SurfaceHudFormatter`):
1. `ОЖОГ +812°C · ЛАВА 1 м · ДОЗИМЕТР 540 мкЗв/ч · ДОЗА 120 мЗв` (без прибора — `дозиметра нет`);
2. `УРОН: ожог 8.0/с · жара 1.2/с · ЗАЩИТА: охлаждение, фильтр`.

При опасности полоса мигает (синус от `PulseTime`), звучит процедурный тон 880 Гц (`AudioStreamGenerator`,
без ассетов) и при первом переходе в новую опасность показывается тост с причиной. После эвакуации
уведомление `expedition-evacuated` начинается с причины (`SurvivalSystem.DeathCauseLabel`).

---

## 3. Баланс (стартовый скафандр)

| Мир | 20 с на площадке | Защита |
|---|---|---|
| Barren (умеренный ~10 °C) | здоровье 100, доза < порога, энергия почти не тратится | — |
| Вулканический (~400 °C) | энергия < 60, здоровье < 100 (жара просачивается); контакт с лавой — ожог 16/с | охладитель: энергия ×0.5, ожог ×0.5, просачивание ×0.42 |
| Токсичный (~120 °C) | здоровье падает (токсины ~1.2/с + жара) | фильтр: токсины ×0.08 |
| Радиоактивный (~200 °C) | доза растёт (~4.5 за 20 с), жара + радиация | антирад-модуль: доза ×0.35 |
| Ледяной (~−160 °C) | обогрев тратит энергию; при нуле — переохлаждение | обогреватель: энергия ×0.5 |

Это не мгновенная смерть: без защиты на вулкане есть ~50 с (энергия охлаждения кончается ~25 с,
затем урон жарой ~4/с у площадки), с охладителем ~80–90 с; контакт с лавой убивает за ~6 с (с
охладителем ~12 с). Игрок успевает добежать до ближайших точек и вернуться.

---

## 4. Предметы и крафт (аддитивно)

| Id | Предмет | Вид | Эффект | Рецепт |
|---|---|---|---|---|
| 64 | Дозиметр скафандра | `SuitModule` | показания мкЗв/ч и дозы в HUD/инвентаре | `dosimeter`: кварц×2, медь×1, редкоземы×1 |
| 65 | Радиационная защита скафандра | `SuitModule` | набор дозы ×0.35 | `radiation-shield`: железо×3, уранит×1, криосоли×1 |

`ItemDefs.Count` 64 → 66, существующие id/сейвы/стартовый набор не менялись. `Crafting` добавил два
рецепта в конец списка.

---

## 5. Файлы

| Файл | Что |
|---|---|
| `src/Core/Surface/SurfaceHazardModel.cs` | новый: `SurfaceHazardState/Status/Warning`, `SuitHazardGear`, `Evaluate`, `DetectGear`, `RadiationStageLabel` |
| `src/Core/Inventory/SurvivalSystem.cs` | опциональный `hazard` в `Tick`, публичные `HeatDamageRate/Cold/Toxicity/Radiation/Burn/HeatSoak/DoseGain`, `DeathCauseLabel`, порог `RadiationShieldGainFactor`, `HeatDamagePerDegree 0.006` (щадящий нагрев), `HeatSoak*` |
| `src/Core/Inventory/InventorySystem.cs` | опциональный `hazard` в `TickSurvival` |
| `src/Core/Inventory/ItemDefs.cs`, `Crafting.cs` | дозиметр и радиационная защита + рецепты |
| `src/Core/Surface/SurfaceHudFormatter.cs` | `HazardStatusLine`, `HazardDetailLine`, `HazardStatusLabel`, `GearSummary`, `DoseRate`, `Dose` |
| `src/Core/Simulation/Expedition.cs` | `Advance` считает `SurfaceHazardModel.Evaluate`, в снимок/тик идёт локальный профиль |
| `src/Core/Simulation/WorldSimulation.Expedition.cs` | причина эвакуации в тексте уведомления |
| `src/UI/Gameplay/Landing/SurfaceHudOverlay.cs` | полоса опасностей, мигание, процедурный тон тревоги |
| `src/UI/Gameplay/InventoryPanel.Draw.cs` | строка среды/защиты в шапке |
| `src/Gameplay/Ship/SystemFlightView.Surface.cs` | расчёт `Hazard` для HUD и тосты при новых опасностях |
| `tests/UnitTests/SurfaceHazardTests.cs` | pure-тесты и сценарии вылазки |
| `tests/UnitTests/InventoryTests.cs` | `ItemDefs.Count` 64 → 66 |
| `docs/expedition-inventory.md` | разделы 5/10 про среду, урон, дозиметр и HUD |

---

## 6. Проверки

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — 3050/3050 (включая 7 новых `SurfaceHazardTests`
  и golden `SimulationReplayTests` с `7dcd9848…`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 42/42.
- Headless smoke (Godot 4.7.1 mono, `--headless`):
  - `MainMenu.tscn --quit-after 150` — exit 0, «Главное меню загружено»;
  - `SystemFlightView.tscn --quit-after 300` — exit 0, полёт запущен, без утечек ObjectDB;
  - LowSpec (`DARKSPACE_LOW_SPEC=1`, preset `IlyaAnbernic`, LowSpec=True) — exit 0.
- Визуальный прогон (Godot 4.7.1 mono, `--rendering-method gl_compatibility`, ANGLE, 640×480):
  временная QA-сцена рисовала `SurfaceHudOverlay` с реальными `SurfaceLayout`/`EnvironmentProfile`/
  `SurfaceHazardModel` и сохраняла PNG в `%TEMP%\opencode\qa-hazard`. Проверенные кадры и строки:
  - `volcanic-lava`: `ОЖОГ +1200°C · ЛАВА 0 м · дозиметра нет` / `УРОН: ожог 16.0/с · жара 0.9/с ·
    токсины 0.6/с · ЗАЩИТА: модулей нет`; красная мигающая рамка;
  - `volcanic-pad-cooler`: `ЖАРКО +414°C · ЛАВА 5.2 м · ДОЗИМЕТР 48 мкЗв/ч · ДОЗА 0 мЗв` /
    `УРОН: жара 0.1/с · токсины 0.6/с · ЗАЩИТА: охлаждение, дозиметр`;
  - `volcanic-overheat` (энергия 0, тело 41.5 °C): `ПЕРЕГРЕВ +414°C` / `УРОН: жара 2.7/с …`;
  - `toxic-acid-nofilter`: `ТОКСИНЫ +125°C · КИСЛОТА ПОД НОГАМИ · ДОЗИМЕТР 36 мкЗв/ч · ДОЗА 120 мЗв` /
    `УРОН: жара 0.1/с · токсины 1.5/с · ЗАЩИТА: дозиметр`;
  - `radioactive-pad`: `РАДИАЦИЯ +207°C · ДОЗИМЕТР 540 мкЗв/ч · ДОЗА 440 мЗв` / `УРОН: жара 0.2/с ·
    радиация 0.4/с`;
  - `ice-cold`: `ПЕРЕОХЛАЖДЕНИЕ -163°C · ДОЗИМЕТР 18 мкЗв/ч` / `УРОН: нет · ЗАЩИТА: обогрев, дозиметр`;
  - `barren-pad`: `НОРМА +22°C · ДОЗИМЕТР 12 мкЗв/ч · ДОЗА 2 мЗв` / `УРОН: нет`.
  HUD-полоса не перекрывает приборы/подсказки, при опасности мигает, строки читаемы в 640×480.

---

## 7. Риски и ограничения

1. **Нет отдельных фумарол-объектов**: жар «у фумарол» моделируется той же лавой/низинами (видимая лава
   и её кромка); новых POI/мешей не добавляли, чтобы не трогать `SurfaceLayoutGenerator` и `src/Gameplay/Landing/**`.
2. **Шкала дозиметра игровая** (см. 1.4): быстрый набор дозы при правдоподобных мкЗв/ч; при желании
   можно синхронизировать `RadiationGainFactor` с реальными Зв/ч отдельной задачей.
3. **Баланс**: `HeatDamagePerDegree` снижен с 0.025 до 0.006, чтобы вулкан не убивал за 11 с после
   разряда охладителя; существующий тест `Survival_VolcanicCooling_OverheatsWithoutEnergy` (урон > 2/с
   при 320 °C) проходит.
4. **Стартовый набор** не содержит охладитель/фильтр/антирад/дозиметр: на опасных мирах нужен крафт
   (`filter`, `dosimeter`, `radiation-shield`) или быстрый визит; рецепта охладителя/обогревателя нет
   (модули уже в каталоге, но не выдаются стартом).
5. **Звук тревоги** — один тон 880 Гц на `AudioStreamGenerator`; в headless-режиме аудио-заглушка,
   сигнал не проверяется по звуку.
6. **Золотой digest** не менялся, потому что сценарий golden не выходит на поверхность и форма снимка
   сохранена; сценарии вылазки в тестах сравнивают поведение по полям снимка.
