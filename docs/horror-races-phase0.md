# Dark Space — «Хоррорные расы и элементы»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована изолированно в `src/Core/Horror/**` (namespace `DarkSpace.Core.Horror`).
В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden, сеть, UI и сейв `SaveGame` v1
**не интегрирована**; существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` («Профессии, кукинг, романтика и хоррор» → «Хоррорные расы и элементы»),
`AGENT.md`, `docs/encounters-phase0.md`, `docs/sectant-empire-phase0.md`,
`docs/events-disasters-story-ideas.md` и исходники `src/Core/Encounters/**`, `src/Core/Sectants/**`,
`src/Core/PlanetsExtra/**`, `src/Core/CosmicEvents/**`, `src/Core/Law/**` (только чтение).
**Область изменений:** только новые файлы `src/Core/Horror/*.cs`,
`tests/UnitTests/Horror*Tests.cs` и этот документ.

---

## 1. Что реализовано

Phase 0 — автономное детерминированное ядро жутких рас и элементов без влияния на игру:

- **каталог из 10 рас/существ** (`HorrorCatalog`): Шёпотники, Тот-кто-сбоку, Подменыши, Иглостая стая,
  Червь-в-кишках, Красный хор, Дети пустоты, Ржавый святой, Счётчик, Пожиратель фонарей. Внешность,
  поведение, звуки, запах, следы, лор, черты, иерархия/стая/вожак, слабые места, страхи и реакции на
  свет/огонь/шум/запах/крест/реликвии/укрытие — чистые данные. **Все расы агрессивны (агрессия ≥ 80),
  жестоки, враждебны ко всем и к Сектантам (score ≤ −500), союз невозможен**;
- **редкий детерминированный спавн** (`HorrorSpawner`, `HorrorSiteDescriptor`): места — поверхность,
  пещеры, руины, дрейфующие корабли, аномальные сигналы; биомы — 10 (включая `Void`); ночь, буря и
  руины умножают шанс; безопасные зоны и защитное время (`GraceSeconds`) исключают появление;
- **стадийная эскалация встречи** (`HorrorEncounter`): `Tracks → Whisper → Ambush → Chase → Captivity`
  с предупреждениями «не смотри в глаза», шёпотом и расчётным шансом захвата по стадии;
- **плен, «мучения», побег, выкуп, спасение и эвакуация** (`HorrorCaptivity`, `HorrorCaptivityRules`):
  травмы/страх/потеря снаряжения и кредитов, но **без мгновенной смерти без шанса**; летальный исход
  возможен только при полной интенсивности, включённой летальности и исчерпанных попытках; всегда
  доступна аварийная эвакуация как fail-forward;
- **страх/рассудок** (`FearState`, `HorrorFearModel`, `HorrorFearInput`): пульс, дрожь, паника,
  галлюцинации, штрафы к точности/скорости/дыханию; отключаемо (`FearEnabled`, `HorrorIntensity`);
  настройка интенсивности «выкл / мягко / полно»;
- **контрмеры, награды и лор** (`HorrorCountermeasureCatalog`, `HorrorRewardCatalog`): 10 контрмер и
  6 материальных наград + запись кодекса расы; эффективность контрмер выводится из реакции расы;
  награды детерминированы от сида и слага расы;
- **директор** (`HorrorDirector`): слоты, лимит активных, минимальный интервал, кулдауны места/расы,
  переходы стадий, плен, стресс, кодекс, сохранение/восстановление;
- **состояние и JSON** (`HorrorState`, schema 1): инвариантная культура, детерминированный порядок
  списков, полная валидация при восстановлении, клампы и обработка битых данных;
- **74 unit-теста** в `tests/UnitTests/Horror*Tests.cs`.

### Файлы

| Файл | Основные типы |
|---|---|
| `HorrorEnums.cs` | `HorrorRaceKind`, `HorrorThreat`, `HorrorSiteKind`, `HorrorBiome`, `HorrorTraits`, `HorrorStimulus`, `HorrorReaction`, `HorrorEncounterStage`, `HorrorEncounterVerdict`, `HorrorCaptivityAction`, `HorrorCaptivityOutcomeKind`, `HorrorInjuries`, `HorrorCountermeasureKind`, `HorrorRewardKind`, `HorrorFearBand`, `HorrorIntensity` |
| `HorrorSeeds.cs` | `HorrorDomain`, `HorrorSeeds` (`Root`, `PackSite`, `For`, `BasisPoints`, `Permille`, `Mix`) |
| `HorrorRaceDefinition.cs` | `HorrorReactionEntry`, `HorrorRaceDefinition` |
| `HorrorCatalog.cs` | `HorrorCatalog` — 10 рас, id-константы, `Validate` |
| `HorrorConfig.cs` | `HorrorConfig` (`Normalize`, эффективные множители стадий/страха) |
| `HorrorSite.cs` | `HorrorSiteDescriptor` (`Validate`, `Describe`) |
| `HorrorEncounter.cs` | `HorrorEncounter`, `HorrorEncounterSnapshot` |
| `HorrorSpawner.cs` | `HorrorSpawner` (`SpawnChancePermille`, `TryPlan`, `PickRace`) |
| `HorrorCaptivity.cs` | `HorrorCaptivity`, `HorrorCaptivityOutcome`, `HorrorCaptivityRules` |
| `HorrorFear.cs` | `HorrorFearInput`, `FearState`, `HorrorFearModel` |
| `HorrorCountermeasures.cs` | `HorrorCountermeasureDefinition`, `HorrorCountermeasureCatalog` |
| `HorrorRewards.cs` | `HorrorRewardDefinition`, `HorrorReward`, `HorrorRewardCatalog` |
| `HorrorDirector.cs` | `HorrorStageChange`, `HorrorDirector` |
| `HorrorState.cs` | `HorrorState` + вложенные DTO, JSON invariant, schema 1 |

---

## 2. Каталог рас (10)

Сокращения реакций: **Отг** — `Repelled`, **Прит** — `Attracted`, **Яр** — `Enraged`,
**Ужас** — `Terrified`, **Игн** — `Ignored`, **Нейтр** — `Neutral`; в скобках — сила 0..1000.
Черты: `HorrorTraits` (асимметрия, «не смотри в глаза», шёпот, мимикрия, стая, паразит, культ,
дитя пустоты, счёт, охотник на свет, страх реликвий, вожак, игра с жертвой, идёт по запаху, копирует голоса).

| Id | Название | Kind | Угроза | Ужас/Агр/Жест/Хит | Вес | Стая | Вожак | Места | Биомы | Ночь/Буря | Скор. | Захват/Убийство/Побег/Выкуп | Вражда все/Сектанты |
|---|---|---|---|---:|---:|---|---|---|---|---:|---:|---|---|
| `whisper_kin` | Шёпотники | Whisperer | Severe | 78/86/82/90 | 60 | 3–9 | Первый голос | Cave, Ruins, Surface, Anomaly | Rocky, Ice, Toxic, Void | 2200/1400 | 900 | 380/350/420/0 | −1000/−1000 |
| `side_lurker` | Тот, кто сбоку | Stalker | Severe | 90/93/96/70 | 45 | 1 | — | Surface, Ruins, Cave | Rocky, Desert, Jungle, Volcanic | 2600/1500 | 1100 | 520/650/350/0 | −1000/−1000 |
| `skin_wearer` | Подменыши | Mimic | Severe | 84/88/90/96 | 50 | 1–2 | — | Drift, Ruins, Surface | Rocky, Oceanic, Jungle, Void | 1800/1200 | 1000 | 450/400/380/100 | −900/−1000 |
| `needle_swarm` | Иглостая стая | Swarm | Serious | 72/95/84/50 | 70 | 12–60 | Матка | Cave, Surface, Ruins | Jungle, Desert, Toxic, Volcanic | 1700/1900 | 1300 | 300/700/450/0 | −1000/−1000 |
| `gut_worm` | Червь-в-кишках | Parasite | Severe | 92/84/78/88 | 35 | 1–3 | — | Drift, Surface, Cave | Toxic, Jungle, Oceanic, Radioactive | 1400/1200 | 800 | 420/300/400/0 | −1000/−900 |
| `red_choir` | Красный хор | CannibalCult | Severe | 86/91/100/65 | 55 | 4–12 | Запевала | Ruins, Cave, Surface | Jungle, Desert, Volcanic, Rocky | 2000/1300 | 950 | 500/600/340/50 | −1000/−1000 |
| `void_children` | Дети пустоты | VoidChild | Apocalyptic | 96/88/88/75 | 30 | 2–6 | — | Anomaly, Drift, Cave, Surface | Void, Ice, Radioactive, Exotic | 2800/2400 | 1000 | 480/550/300/0 | −1000/−1000 |
| `rust_saint` | Ржавый святой | HollowSaint | Severe | 88/89/94/70 | 40 | 3–7 | Настоятель | Ruins, Cave, Drift | Radioactive, Volcanic, Rocky, Void | 2100/1600 | 1050 | 460/600/330/0 | −1000/−1000 |
| `tally_man` | Счётчик | Tallyman | Serious | 82/87/86/100 | 35 | 1 | — | Drift, Ruins, Surface | Void, Ice, Rocky, Desert | 1700/1300 | 900 | 560/250/320/350 | −900/−950 |
| `lantern_eater` | Пожиратель фонарей | LanternEater | Severe | 84/94/90/75 | 55 | 1–2 | — | Cave, Surface, Drift | Rocky, Volcanic, Ice, Toxic | 2600/1600 | 1200 | 440/650/360/0 | −1000/−1000 |

### 2.1. Реакции на раздражители

| Раса | Свет | Огонь | Шум | Запах | Крест | Реликвия | Укрытие |
|---|---|---|---|---|---|---|---|
| Шёпотники | Отг 650 | Отг 800 | Прит 500 | Нейтр 300 | Отг 700 | Отг 900 | Нейтр 300 |
| Тот, кто сбоку | Нейтр 400 | Отг 600 | Прит 350 | Прит 600 | Яр 400 | Ужас 650 | Игн 350 |
| Подменыши | Отг 450 | Отг 700 | Нейтр 300 | Игн 500 | Отг 350 | Отг 400 | Прит 400 |
| Иглостая стая | Прит 500 | Отг 900 | Нейтр 350 | Прит 700 | Игн 400 | Отг 450 | Игн 400 |
| Червь-в-кишках | Отг 250 | Ужас 800 | Игн 400 | Нейтр 350 | Отг 550 | Отг 600 | Игн 400 |
| Красный хор | Яр 400 | Отг 550 | Прит 600 | Прит 500 | Яр 600 | Прит 400 | Нейтр 300 |
| Дети пустоты | Ужас 750 | Отг 650 | Прит 400 | Игн 500 | Ужас 550 | Отг 850 | Игн 400 |
| Ржавый святой | Нейтр 350 | Прит 300 | Отг 550 | Отг 450 | Яр 850 | Прит 600 | Отг 300 |
| Счётчик | Прит 250 | Отг 650 | Отг 350 | Нейтр 300 | Нейтр 300 | Отг 500 | Отг 400 |
| Пожиратель фонарей | Прит 950 | Прит 700 | Прит 350 | Прит 500 | Отг 250 | Отг 350 | Игн 300 |

Каждая раса дополнительно имеет 3 слабых места, 1–2 страха и 5 предупреждений — по одному на стадию
(`Tracks`, `Whisper`, `Ambush`, `Chase`, `Captivity`), включая «не смотри в глаза» у Того-кто-сбоку,
шёпот чужим голосом у Шёпотников/Подменышей/Червя, счёт у Счётчика и т.д.

### 2.2. Контрмеры (`HorrorCountermeasureCatalog`, 10 видов)

| Id | Вид | База (‰) | Риск (‰) | Смысл |
|---|---|---:|---:|---|
| `floodlight` | Light | 700 | 200 | Свет отгоняет большинство, но приманивает Пожирателя фонарей |
| `incinerator` | Fire | 850 | 400 | Лучшее средство против стай, Червя и Шёпотников |
| `decoy_siren` | Noise | 650 | 250 | Уводит слухачей; бесполезна против Игнорирующих |
| `scent_mask` | Scent | 600 | 100 | Сбивает след; бесполезна против идущих по запаху |
| `order_seal` | Cross | 600 | 150 | Помогает против религиозных страхов, злит Ржавого святого и Хор |
| `relic_dust` | Relic | 800 | 300 | Сильна против Реликвиебоязни, приманивает Ржавого святого |
| `kinetic_rifle` | Weapon | 500 | 600 | Эффективна против стаи и паразитов, слаба против остальных |
| `voice_parser` | Translator | 600 | 200 | Работает по шёпоту/мимикрии/копированию голосов |
| `sealed_cover` | Cover | 500 | 100 | Тишина и закрытая дверь |
| `silence_rite` | Ritual | 700 | 350 | Обряд против культов, святых и реликвиебоязни |

### 2.3. Награды (`HorrorRewardCatalog`, 6 + кодекс)

`trophy_carved_eye`, `trophy_rust_halo`, `relic_void_lens`, `data_specimen`, `bounty_credits`,
`order_thanks` (Trophy/Artifact/ResearchData/Credits/Reputation). Каждая выдача всегда включает
`lore_<raceId>` (`HorrorRewardKind.Lore`) и 0–2 материальные награды; число наград зависит от
`HorrorEncounterVerdict`: `Fought`/`Killed` → 3, `Rescued`/`Ransomed` → 2, остальные → 1.

---

## 3. Детерминизм и формулы

### 3.1. Сиды (`HorrorSeeds`)

```
root = SeedHelper.Combine(worldSeed, FNV1a("horror"), max(1, contentVersion), max(1, rulesetVersion))
siteKey = ((ulong)(uint)max(0, bodyIndex) << 32) | (uint)max(0, siteIndex)   // PackSite

For(root, domain, key, purpose, index):
    h = Mix(root ^ Mix(domain + φ))
    h = Mix(h ^ Mix(key + φ))
    h = Mix(h ^ Mix(purpose + φ))
    h = Mix(h ^ Mix(max(0, index) + φ))
    return h

φ = 0x9E3779B97F4A7C15, Mix — финализатор SplitMix64
Permille(hash) = hash % 1000, BasisPoints(hash) = hash % 10000
```

Домены: `Schedule = 1`, `Placement = 2`, `Escalation = 3`, `Captivity = 4`, `Reward = 5`, `Flavor = 6`.
Назначения (`Purpose*`): `SpawnRoll = 1`, `RacePick = 2`, `InstanceSeed = 3`, `Identity = 4`,
`StageRoll = 5`, `CaptivityRoll = 10`, `RewardRoll = 11`. `ContentVersion = 1`, `RulesetVersion = 1`.
`System.DateTime*`, `System.Random`, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`, `Thread.Sleep`,
`Stopwatch`, `CultureInfo.Current*` в `src/Core/Horror/**` не используются (проверено тестом).

### 3.2. Редкость появления (`HorrorSpawner`)

```
slot = max(0, nowSeconds) / SpawnSlotSeconds          // по умолчанию 600 с

chance = 0, если Intensity == Off
chance = 0, если SafeZone && !AllowSafeZones
chance = 0, если nowSeconds < GraceSeconds            // по умолчанию 1200 с — защита начала игры
иначе:
  chance = BaseSpawnChancePermille                    // по умолчанию 8 ‰
  chance = chance * KindMultiplier(Kind) / 1000       // Surface 1000, Cave 1300, RuinsSite 1600, Drift 1200, Anomaly 1400
  если Night:  chance = chance * NightChancePermille / 1000     // 1800
  если Storm:  chance = chance * StormChancePermille / 1000     // 1500
  если Ruins:  chance = chance * RuinsChancePermille / 1000     // 1600
  chance = min(chance, MaxSpawnChancePermille)                   // 4000
```

`TryPlan` (stateless, детерминирован от `(worldSeed, SiteKey, now)`):

1. `roll = Permille(For(root, Schedule, SiteKey, PurposeSpawnRoll, slot))`; появление при `roll < chance`.
2. Выбор расы: `For(root, Schedule, SiteKey, PurposeRacePick, slot) % Σ W`; кандидаты — только расы,
   поддерживающие `Kind` и `Biome`; `W = Weight`, умноженный на `NightAffinityPermille` при ночи и на
   `StormAffinityPermille` при буре (деление на 1000, порядок каталога фиксирован).
3. `seed = For(root, Placement, SiteKey, PurposeInstanceSeed, slot)`,
   `id = For(root, Placement, SiteKey, PurposeIdentity, slot)` (0 → 1).
4. Размер группы: `PackMin + seed % (PackMax − PackMin + 1)`.

По умолчанию шанс на слот — 0,8 % на поверхности днём и до ~4 % в пещере ночью в бурю среди руин.

### 3.3. Стадии и эскалация (`HorrorEncounter`)

```
duration(stage) = clamp(1, BaseSeconds(stage) * 1000 / max(200, EscalationPermille) * EffectiveStageScalePermille / 1000)
BaseSeconds: Tracks 180, Whisper 120, Ambush 90, Chase 120; Linger 120
EffectiveStageScalePermille: Soft → max(StageScalePermille, 1500), иначе StageScalePermille (1000)
ExpiresAtSecond = SpawnedAtSecond + Σ duration(Tracks..Chase) + LingerSeconds
```

- `StageAt(now)` — чистая функция: идёт по границам от текущей зафиксированной стадии.
- `AdvanceTo(now)` фиксирует переходы, увеличивает `WarningsShown`; `HorrorDirector.AdvanceEncounters()`
  возвращает `HorrorStageChange` (EncounterId, RaceId, SiteKey, From, To, Warning, AtSecond).
- Шанс захвата: `Tracks`/`Whisper` — 0; `Ambush` — `CaptureChancePermille / 2`; `Chase` и далее —
  `CaptureChancePermille` расы.
- Встреча считается истёкшей при `now > ExpiresAtSecond` (`ResolveExpired` убирает её).
- `HorrorEncounterSnapshot` (данные для будущего UI): стадия, предупреждение, размер группы, сроки,
  шанс захвата, флаг истечения.

### 3.4. Директор (`HorrorDirector`)

`TrySpawn(site)` отклоняет появление, если: `Intensity == Off`; активных встреч ≥ `MaxActiveEncounters`
(по умолчанию 2, максимум 4); `now < NextSpawnAllowedSecond` (`MinSpawnGapSeconds`, по умолчанию 300 с);
`slot <= LastProcessedSlot` (не более одного появления на слот); место на кулдауне
(`SiteCooldownSeconds`, 5400 с); `TryPlan` не дал встречи; раса на кулдауне (`RaceCooldownSeconds`, 3600 с).
При успехе обновляются `LastProcessedSlot`, `NextSpawnAllowedSecond`, кулдауны места и расы, `SpawnCount++`.

`Capture(encounter)` переводит активную встречу на стадии ≥ `Chase` в `HorrorCaptivity`
(`ActiveEncounters` → `Captivities`, `ResolvedCount++`); до погони бросает `InvalidOperationException`.
`ResolveOverdueCaptivities()` автоматически эвакуирует плен старше `CaptivityMaxSeconds` (fail-forward).
`ResolveCaptivity` применяет правила плена, добавляет `FearAdded` к стрессу (0..100), при завершении
убирает плен из списка. `AwardRewards` записывает лор в `KnownLore` без дублей.

### 3.5. Плен (`HorrorCaptivityRules`)

Бросок действия: `seed = For(captivity.Seed, Captivity, captivity.Id, PurposeCaptivityRoll, action*100 + (TormentCount + FailedAttempts))`,
`roll = Permille(seed)`, `secondRoll = Permille(Mix(seed ^ 0x5DEECE66D))`.

| Действие | Формула | Итог |
|---|---|---|
| `Observe` | без броска | `TormentCount++`, `FearTrauma`, страх +8; при `roll < 300` открывается слабое место (`WeaknessRevealed`) |
| `Escape` | `chance = clamp(EscapeBase + EscapeBonus − 50·FailedAttempts, 0, 900)` | `roll < chance` → `Escaped` (`Wounds + FearTrauma`); иначе `FailedAttempts++`, `TormentCount++`, `Wounds`, страх +18; гибель только если `AllowLethalOutcomes && Full && FailedAttempts ≥ MaxFailedAttemptsBeforeDeath && secondRoll < KillAppetite` |
| `Ransom` | `RansomInterestPermille == 0` → отказ; иначе `roll < interest` | `Ransomed` (списано `100 + secondRoll % 400` кредитов; при `secondRoll < RansomBetrayalPermille` — ещё `Marked`); иначе половина суммы и `TormentCount++` (плен продолжается) |
| `Rescue` | `chance = clamp(RescueBase + allies · AllyRescueBonus, 0, 1000)` | `roll < chance` → `Rescued` (`Wounds`); иначе `FailedAttempts++`, `TormentCount++`, `Wounds` |
| `Evacuate` | всегда | `Evacuated`: потеря `1 + roll % 3` ед. снаряжения и `50 + secondRoll % 200` кредитов, `Wounds + FearTrauma + LostGear + LostCredits`; плен закончен |

Гарантии: `Evacuate` и `ForceFailForward` (по таймауту `CaptivityMaxSeconds`) завершают плен с потерями,
но живым; при `AllowLethalOutcomes = false` (по умолчанию) исход `Killed` недостижим ни при какой
интенсивности. `Injuries` в исходе — абсолютный накопленный набор флагов
(`Wounds`, `Fractures`, `FearTrauma`, `DrugDependence`, `LostGear`, `LostCredits`, `Marked`, `ParasiteInfection`).

### 3.6. Страх и рассудок (`HorrorFearModel`)

```
если !FearEnabled || Intensity == Off || EffectiveFearScale == 0 → FearState.Calm (пульс 62)
raw = Dread · (1 − clamp01(distance)) · (0.6 + 0.4 · clamp01(darkness))
      + clamp(injury,0,100)/100 · 25 + clamp(stress,0,100)/100 · 20
      − 8·hasLight − 12·inCover − (RelicFearing ? 18 : 9)·relicHeld
raw = clamp(raw, 0, 100)
scaled = raw · EffectiveFearScalePermille / 1000     // Soft ≤ 500, Full = FearScale (1000)
band: <15 Calm, <35 Unease, <60 Dread, <80 Panic, ≥80 Hallucination
hallucinating = band == Hallucination && Intensity == Full
pulse = 62 + round(scaled · 0.9);  tremor = round(scaled · 0.8);  panic = round(scaled)
accuracyPenalty = round(scaled · 0.35); speedPenalty = 0.25; breathPenalty = 0.20
```

`NaN`/`∞` в дистанции и темноте заменяются безопасными значениями (дистанция 1, темнота 0);
`FearState` клампит пульс 40..200 и проценты 0..100. `FearModel.BandFor(value)` — чистая функция полосы.

### 3.7. Контрмеры и награды

- Контрмера-стимул: `Repelled → base·strength/1000`, `Terrified → base·min(1000, strength+200)/1000`,
  `Enraged → base/4`, `Attracted → base/10`, `Neutral → base/2`, `Ignored → 0`.
- `Weapon`: +200 к базе против `Swarm`/`Parasite`, −150 против остальных.
  `Translator`: +300 против `Whispers`/`Mimicry`/`CopiesVoices`, иначе /6.
  `Ritual`: +100 против `CannibalCult`/`HollowSaint`/`RelicFearing`, иначе /4.
- `BestAgainst(race)` — первая по порядку каталога контрмера с максимальной эффективностью.
- Награды: `raceHash = Mix(seed ^ FNV1a(raceId))`; для каждого слота
  `For(raceHash, Reward, raceHash, PurposeRewardRoll, pick) % Σ weight`; при равенстве весов порядок
  каталога фиксирован.

---

## 4. Настройки (`HorrorConfig.Normalize`)

| Параметр | По умолчанию | Диапазон |
|---|---:|---|
| `Intensity` | `Full` | `Off` / `Soft` / `Full` (неизвестное → `Full`) |
| `ContentVersion` / `RulesetVersion` | 1 / 1 | ≥ 1 |
| `SpawnSlotSeconds` | 600 | 60..86400 |
| `BaseSpawnChancePermille` | 8 | 0..1000 |
| `MaxSpawnChancePermille` | 4000 | 0..10000 |
| `GraceSeconds` | 1200 | 0..604800 |
| `MaxActiveEncounters` | 2 | 1..4 |
| `MinSpawnGapSeconds` | 300 | 0..86400 |
| `SiteCooldownSeconds` / `RaceCooldownSeconds` | 5400 / 3600 | 0..604800 |
| `TracksSeconds` / `WhisperSeconds` / `AmbushSeconds` / `ChaseSeconds` | 180 / 120 / 90 / 120 | 10..86400 |
| `LingerSeconds` | 120 | 0..86400 |
| `StageScalePermille` | 1000 | 250..4000 (Soft → эффективно ≥ 1500) |
| `NightChancePermille` / `StormChancePermille` / `RuinsChancePermille` | 1800 / 1500 / 1600 | 100..5000 |
| `Surface` / `Cave` / `RuinsSite` / `DriftShip` / `Anomaly` `ChancePermille` | 1000 / 1300 / 1600 / 1200 / 1400 | 100..5000 |
| `AllowSafeZones` | `false` | bool |
| `FearEnabled` / `FearScalePermille` | `true` / 1000 | bool / 0..2000 (Soft → ≤ 500) |
| `AllowLethalOutcomes` | `false` | bool (только с `Full`) |
| `MaxFailedAttemptsBeforeDeath` | 3 | 1..10 |
| `CaptivityMaxSeconds` / `CaptivityTormentIntervalSeconds` | 7200 / 300 | 300..604800 / 60..3600 |
| `EscapeBonusPermille` | 0 | 0..500 |
| `RescueBaseChancePermille` / `AllyRescueBonusPermille` | 250 / 150 | 0..1000 / 0..500 |
| `RansomBetrayalPermille` | 350 | 0..1000 |

**Интенсивность:** `Off` — нет появлений и страха; `Soft` — эскалация медленнее (×1,5), страх ≤ 50 %,
гибель недостижима; `Full` — штатные значения, гибель только при `AllowLethalOutcomes = true`.

---

## 5. Публичный API (кратко)

```csharp
using DarkSpace.Core.Horror;

// Каталог:
HorrorRaceDefinition race = HorrorCatalog.GetById(HorrorCatalog.SideLurkerId);
// race.Appearance / Behavior / Sounds / Smell / Tracks / Lore / AlphaTitle / Weaknesses / Fears
// race.ReactionFor(HorrorStimulus.Light) / ReactionStrengthPermille / Warnings / PackMin..PackMax / Traits

// Настройки и место:
HorrorConfig config = new HorrorConfig
{
    Intensity = HorrorIntensity.Full,   // Off / Soft / Full
    BaseSpawnChancePermille = 8,
    GraceSeconds = 1200,
    AllowLethalOutcomes = false,        // fail-forward по умолчанию
}.Normalize();
HorrorSiteDescriptor site = new HorrorSiteDescriptor
{
    SiteKey = HorrorSeeds.PackSite(bodyIndex: 3, siteIndex: 1),
    Kind = HorrorSiteKind.Ruins,
    Biome = HorrorBiome.Rocky,
    Night = true,
    Storm = false,
    Ruins = true,
    SafeZone = false,
    Label = "Старый храм",
};

// Stateless-план:
bool spawn = HorrorSpawner.TryPlan(worldSeed, site, nowSeconds: 7200, config, out HorrorEncounter? planned);
HorrorRaceDefinition? pick = HorrorSpawner.PickRace(worldSeed, site, nowSeconds: 7200, config);

// Директор:
HorrorDirector director = HorrorDirector.Create(worldSeed: 0x51A7UL, config);
director.AdvanceTo(7200);
if (director.TrySpawn(site, out HorrorEncounter? encounter) && encounter is not null)
{
    HorrorEncounterSnapshot snapshot = encounter.ToSnapshot(7200);   // стадия, предупреждение, шанс захвата
    IReadOnlyList<HorrorStageChange> changes = director.AdvanceEncounters();
    FearState fear = director.ComposeFear(HorrorCatalog.SideLurkerId, 0.2, 0.9, hasLight: true);

    director.AdvanceTo(encounter.ExpiresAtSecond);
    HorrorCaptivity? captivity = director.Capture(encounter);         // нужно дойти до Chase
    if (captivity is not null)
    {
        HorrorCaptivityOutcome outcome = director.ResolveCaptivity(
            captivity, HorrorCaptivityAction.Escape, alliesAvailable: 1);
        // outcome.Kind (Escaped/Rescued/Ransomed/Evacuated/Killed/StillCaptive),
        // outcome.Injuries, LostGearUnits, LostCredits, FearAdded, TormentCount, WeaknessRevealed, Text, Ended
        IReadOnlyList<HorrorReward> rewards = director.AwardRewards(encounter, outcome.ToVerdict());
    }
}

// Страх напрямую:
FearState state = HorrorFearModel.Compose(new HorrorFearInput
{
    Race = race,
    Distance01 = 0.2,
    Darkness01 = 0.9,
    HasLight = false,
    InCover = true,
    RelicHeld = false,
    InjuryLevel = 10,
    Stress = director.Stress,
    Config = config,
});
// state.Band, PulseBpm, TremorPercent, PanicPercent, Hallucinating,
// AccuracyPenaltyPercent, SpeedPenaltyPercent, BreathPenaltyPercent

// Контрмеры:
int value = HorrorCountermeasureCatalog.EffectivenessAgainst(race, HorrorCountermeasureKind.Fire);
HorrorCountermeasureDefinition best = HorrorCountermeasureCatalog.BestAgainst(race);

// Состояние (schema 1):
string json = director.WriteState();                       // = HorrorState.ToJson(director.CaptureSave())
HorrorDirector restored = HorrorDirector.ReadState(json, config);
HorrorState raw = HorrorState.FromJson(json);
```

Наблюдатели директора: `WorldSeed`, `RootSeed`, `Config`, `NowSeconds`, `LastProcessedSlot`,
`NextSpawnAllowedSecond`, `SpawnCount`, `ResolvedCount`, `Stress`, `ActiveEncounters`, `Captivities`,
`KnownLore`. Время — `AdvanceTo(long)` / `AdvanceSeconds(double)` (нечисловые и неположительные
значения игнорируются) либо внешний `Func<long>`-клок, переданный в `Create`/`Restore`.

---

## 6. Сохранение (`HorrorState`, schema 1)

`HorrorState` (`SchemaVersion = 1`, JSON `Formatting.None`, `CultureInfo.InvariantCulture`,
`TypeNameHandling.None`):

- `SchemaVersion`, `ContentVersion`, `RulesetVersion`, `WorldSeed`, `ClockSeconds`, `LastProcessedSlot`
  (−1 — слоты не обрабатывались), `NextSpawnAllowedSecond`, `SpawnCount`, `ResolvedCount`, `Stress`;
- `SiteCooldowns` (`SiteKey`, `LastSpawnSecond`) — сортировка по ключу;
- `RaceCooldowns` (`RaceId`, `LastSpawnSecond`) — сортировка по ординалу;
- `ActiveEncounters` (`Id`, `Seed`, `RaceId`, `SiteKey`, `SiteKind`, `Biome`, `SpawnedAtSecond`,
  `ExpiresAtSecond`, `Stage`, `StageEnteredAtSecond`, `WarningsShown`) — в порядке появления;
- `Captivities` (`Id`, `Seed`, `EncounterId`, `RaceId`, `SiteKey`, `CapturedAtSecond`, `TormentCount`,
  `FailedAttempts`, `Injuries`, `LostGearUnits`, `LostCredits`) — в порядке захвата;
- `KnownLore` — слаги записей кодекса без дублей.

`WriteState` детерминирован: одинаковое состояние даёт одинаковую строку, round-trip сохраняет
продолжение (те же кулдауны, слот, стадии, плен и дальнейшие исходы). `HorrorState.FromJson` бросает
`ArgumentNullException` на `null`, `InvalidDataException` на пустой/битый JSON, `null`-корень и массивы.
`HorrorDirector.Restore`/`ReadState` дополнительно отклоняют (`InvalidDataException`): неизвестную схему,
версии < 1 или несовпадение с настройками, отрицательные времена/счётчики, стресс вне 0..100,
отсутствующие списки, нулевые/повторные ключи кулдаунов, неизвестные расы/типы/биомы/стадии, стадию
`Captivity` у активной встречи, нарушения временных границ, `WarningsShown` вне 0..5, дубли id,
превышение `MaxActiveEncounters`, некорректные поля плена, неизвестные флаги `HorrorInjuries`,
пустые/слишком длинные записи кодекса. В `SaveGame` v1 Phase 0 не встраивается.

---

## 7. Что НЕ входит в Phase 0

- **3D/рендер и анимации:** моделей, шейдеров, силуэтов, анимаций существ, пещер и логов нет; наружу
  отдаются только данные (`HorrorRaceDefinition`, `HorrorEncounterSnapshot`, `FearState`).
- **Звук:** тексты звуков и запахов — данные для будущего синтеза/TTS; аудио не генерируется.
- **UI/HUD/журнал/кодекс:** нет экранов, иконок, предупреждающих плашек, шкалы страха, экранов плена;
  тексты и флаги подготовлены как данные.
- **Снимок и golden:** `SimulationSnapshot`, `SnapshotDigest`, golden и `SaveGame` не изменялись.
- **Сеть:** нет сообщений, хост-авторитарной синхронизации, keyframe/late join.
- **Интеграция в тик:** `WorldSimulation` не вызывает `HorrorDirector`; нет привязки к профессиям
  (Солдат/Священник/Ксенобиолог), инвентарю, репутации, СМИ, религиям, Сектантам, A-Life и розыску.
- **Мир и последствия:** исходы не мутируют кредиты/снаряжение/травмы/репутацию и не выдают предметы;
  применение — задача интегратора следующей фазы с его клампами.
- **Религии/СМИ/Сектанты/A-Life:** связь ограничена лором и числами враждебности (включая Сектантов);
  общих типов и зависимостей с `Religion`, `Media`, `Sectants`, `ALife` нет.
- **Безопасные зоны/начало:** учтены флагами `SafeZone` и `GraceSeconds`; глобального списка зон Phase 0
  не знает — его передаёт интегратор.
- **Доп. контент:** уникальные сюжетные цепочки, боссы, кооп-механики плена, торговля трофеями и
  полноценные ритуалы — следующие фазы.

---

## 8. Тесты и проверка

`tests/UnitTests/HorrorTestKit.cs` — общие помощники (принудительные настройки, места, плен).

| Файл | Тестов | Покрытие |
|---|---:|---|
| `HorrorCatalogTests.cs` | 10 | 10 рас, уникальные ASCII-слаги, `Validate`, архетипы, агрессия/жестокость/вражда ко всем и к Сектантам, 5 предупреждений, покрытие всех стимулов, уникальность внешности/звуков/запахов/следов, иерархия и черты, клампы помощников |
| `HorrorSpawnTests.cs` | 11 | детерминизм `TryPlan`, редкость по умолчанию (достижима, но редка), защитное время, безопасные зоны и `AllowSafeZones`, ночь/буря/руины/типы мест, кламп `MaxSpawnChancePermille`, метаданные и размер стаи, выбор расы по месту и биому, ошибки места, нулевой шанс и `Off` |
| `HorrorEncounterTests.cs` | 12 | стадии `Tracks→Captivity`, чистота `StageAt`, `AdvanceTo` и счётчик предупреждений, замедление в `Soft`, сроки и истечение, рост шанса захвата, снимок, слоты/лимит активных, минимальный интервал, `HorrorStageChange`, `ResolveExpired`, детерминизм последовательности директора |
| `HorrorCaptivityTests.cs` | 11 | захват только с `Chase`, перенос в плен и стресс, успешный побег с травмами, провал побега, летальность только при `Full` + `AllowLethalOutcomes`, эвакуация с потерями и запрет повтора, отказ в выкупе, выкуп Счётчика (успех и отказ), наблюдение и раскрытие слабости, просрочка → fail-forward, чужие объекты |
| `HorrorFearTests.cs` | 8 | `Off` и `FearEnabled=false` → `Calm`, `Full` сильнее `Soft`, близость/темнота, свет/укрытие/реликвия, ужас расы, пороги полос `BandFor`, клампы `FearState`, `NaN`/`∞`/`null` |
| `HorrorRewardTests.cs` | 9 | каталог и полнота контрмер, свет против Детей пустоты и Пожирателя фонарей, огонь/оружие против стаи, переводчик/ритуал по чертам, `BestAgainst`, каталог наград, детерминизм `Roll` с обязательным лором, число наград по вердикту и клампы, запись кодекса без дублей |
| `HorrorStateTests.cs` | 10 | round-trip директора с пленом, round-trip активных встреч и кулдаунов, битый JSON, схема/версии, отрицательные времена/счётчики/стресс, null-списки, кулдауны, некорректные встречи и превышение лимита, некорректный плен, записи кодекса |
| `HorrorForbiddenApiTests.cs` | 3 | запрещённые API в `src/Core/Horror/**`, `CultureInfo.InvariantCulture` в `HorrorState`, детерминированные сиды без `GetHashCode` |
| **Итого** | **74** | |

**Результаты (2026-12-17):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~DarkSpace.Tests.Unit.Horror"` — **74/74 пройдено**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **4840/4840 пройдено**.
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44/44 пройдено**.
- `SimulationSnapshot`, `SnapshotDigest`, golden, `SaveGame`, UI, сеть и существующие модули не изменялись.

---

## 9. План интеграции следующих фаз

1. **Флаг и владелец (Phase 1, ядро симуляции):** хост/`WorldSimulation` создаёт `HorrorDirector` на
   профиль/мир при `Intensity != Off`; `worldSeed` — мировой сид; конфиг — из настроек сложности/хоррора
   (`Off` по умолчанию для игроков, выбравших «без хоррора»). События идут через существующие команды,
   не из UI напрямую.
2. **Тик и места (Phase 1):** на шаге симуляции `AdvanceTo(tick)`; `TrySpawn` вызывается для мест,
   которые посещает/сканирует игрок (`HorrorSiteDescriptor` из планеты/биома/структуры/дрейфующего
   корабля/аномального сигнала, `SiteKey = HorrorSeeds.PackSite(bodyIndex, siteIndex)`); `SafeZone`
   из поселений/станций/стартовой зоны; `GraceSeconds` от начала партии. `AdvanceEncounters` →
   предупреждения в ленту/журнал; `ResolveExpired` — тихое исчезновение.
3. **Страх и контрмеры (Phase 1):** `ComposeFear` вызывается при близости встречи; `FearState` влияет
   на точность/скорость/дыхание через существующие модификаторы; активные контрмеры меняют
   `TrySpawn`/эскалацию и шанс захвата (по `EffectivenessAgainst` и реакциям расы).
4. **Плен (Phase 2):** экран/меню действий `Observe/Escape/Ransom/Rescue/Evacuate` поверх
   `ResolveCaptivity`; травмы/потеря снаряжения/кредитов/зависимость применяются интегратором через
   инвентарь/медицину/репутацию; `Marked` возвращает расу в пул спавна; кооп — спасение передаёт
   `alliesAvailable`, синхронизация действий через хост.
5. **Награды, религии, СМИ, Сектанты, A-Life (Phase 2–3):** `AwardRewards` → трофеи/артефакты/данные/
   репутация Ордена/записи кодекса; новости СМИ о выживших; религии получают повод для проповедей и
   «обрядов тишины»; Сектанты остаются враждебны/бесполезны против хоррора (по лору); A-Life учитывает
   «заражённые»/«помеченные» места и миграцию рас.
6. **Снимок и сейв (Phase 2):** data-only блок `HorrorState` в `SimulationSnapshot` с ручным обновлением
   golden (сценарий без хоррора сохраняет прежний hash); миграция `SaveGame` к `HorrorState` схемы 1;
   `WriteState`/`ReadState` готовы как DTO-основа.
7. **Сеть (Phase 2–3):** сообщения появления/эскалации/плена/исхода (reliable), проверка лимитов и
   кулдаунов на хосте, keyframe для late join; `HorrorState` покрывает активные встречи и плен.
8. **Представление (Phase 3):** 3D-модели и анимации существ, пещеры и логова, звук (шёпот, хор,
   щелчки, хлопки фонарей) и UI (плашки предупреждений, шкала страха, экран плена) — по данным
   `HorrorEncounterSnapshot`, `FearState`, `HorrorRaceDefinition`; процедурная генерация по сиду.
9. **Контент:** новые расы добавляются в `HorrorCatalog` с уникальным слагом, 5 предупреждениями и
   полным набором реакций; изменение каталога требует `HorrorSeeds.ContentVersion++` и обновления
   тест-ожиданий.
