# Dark Space — «Сектанты, пираты, значки, артефакты и пряность»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована изолированно в `src/Core/Sectants/**` (namespace `DarkSpace.Core.Sectants`).
В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-снимки, рынок, миссии, сеть, UI и
`SaveGame` v1 **не интегрирована**; существующие файлы ядра, тестов и документов не изменялись.
**Основание:** `ROADMAP.md` («Секретные системы и адаптация идей Spore под лор Dark Space»: «Сектанты как
адаптация Гроксов», «Пираты как остатки уничтоженных империй», «Знаки отличия и ранги», «Артефакты и
„жёлтые радиоволны“», «Пряность/ресурс-валюта Spore-стиля»), `docs/factions-phase0.md`,
`docs/rewards-phase0.md`, `docs/law-npc-phase0.md`, `docs/curiosities-integration.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Sectants/*.cs`, новые тесты
`tests/UnitTests/Sectant*Tests.cs` / `PirateRemnantTests.cs` / `BadgeRankTests.cs` / `ArtifactSignalTests.cs` /
`SpiceCurrencyTests.cs` и этот документ.

---

## 1. Назначение и границы фазы

Phase 0 даёт **пять автономных детерминированных подсистем**, объединённых фасадом `SectantModule`:

1. **Империя Сектантов** — недружелюбная империя у центра галактики: отношение −70, фазы
   «игнор → кружение → атака», штрафы за оружие/корабль/артефакт, совет выключить автобластер,
   уникальные корабли/технологии/лут/диалоги, исходы «уничтожение» (+200 со всеми, знак
   «Искоренение зла») и «союз» (−200 со всеми, знак «Игра с огнём», галактическая война).
2. **Пираты как остатки уничтоженных империй** — недружелюбны всем, их нельзя полностью уничтожить
   или сделать союзниками; мародёрство поселений, грабёж ресурсов/пряности/артефактов, чёрные рынки,
   миграция и респавн, влияние на торговлю и риск розыска как данные.
3. **Знаки отличия и ранги** — 15 знаков (11 обычных по 5 степеней и 4 особых по одной: «Шулер»,
   «Игра с огнём», «Искоренение зла», «Капитан»), баллы отличия и ранги 1…10, десятый —
   «Высшее существо»; связь с `Rewards`/ачивками только как строковые id-данные.
4. **Артефакты и «жёлтые радиоволны»** — сигнал радара над неисследованной планетой (артефакт,
   инструмент окрашивания/терраформирования или засада пиратов с радиопомехами), кража у чужой
   империи (−3…−7; у Сектантов −100) с атакой кораблей без войны, продажа по разным оценкам рас,
   трофеи в колонии/базе.
5. **Пряность** — редкий галактический ресурс-валюта: добыча, покупка/продажа, кража, контрабанда,
   локальные названия и цены, эффекты на колонии/двигатели/миссии; отдельный слой, **не ломающий
   17 базовых товаров**.

**В эту фазу НЕ входит:**

- интеграция в `WorldSimulation`/`SimulationSnapshot`/`SnapshotDigest`/golden-снимки;
- изменения `StationMarket`/`MarketSystem`, реальные цены, запасы, контракты и миссии;
- сеть (`RoomHost`/`WorldMeta`), `SaveGame` v1/v2, загрузчик профиля, офлайн-catch-up;
- 3D-модели, HUD/UI, карта, звук, диалоговые окна, A-Life-интеграция и спавн кораблей в мире;
- изменение существующих `Faction*`, `Wanted*`, `Rewards*`, `Artifact*`, `Commodity*` и любых
  файлов вне `src/Core/Sectants/**`;
- превращение пряности в 18-й товар `CommodityCatalog` (id пряности строковые, `spice_*`).

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `SectantEnums.cs` | `SectantPhase`, `SectantActionKind`, `SectantOutcomeKind`, `PirateActivityKind`, `BadgeCategory`, `BadgeEventKind`, `ArtifactKind`, `RadarSignalKind`, `ArtifactOwnerKind`, `RaceValuationGroup`, `SpiceUseKind` |
| `SectantConfig.cs` | `SectantConfig` (пороги, штрафы/бонусы, респавн, лимиты, `Normalize`) |
| `SectantSeeds.cs` | `SectantSeedPurpose`, `SectantSeeds` (`Root`, `PackSystem`, `PackPlanet`, `For`, `Permille`, `Range`, `PackText`, `Mix`) |
| `SectantState.cs` | `SectantState` (отношение, агрессия, фаза, флаги, исход, знак) |
| `SectantEmpireCatalog.cs` | `SectantOutcomeDefinition`, `SectantEmpireCatalog` (лор, корабли/технологии/лут, диалоги, реакции, исходы) |
| `SectantEmpireSystem.cs` | `SectantActionResult`, `SectantOutcome`, `SectantEmpireSystem` (`ApplyAction`, `TryDeclareAlliance`, `TryEradicate`) |
| `PirateCatalog.cs` | `PirateActivityDefinition`, `PirateCatalog` (7 активностей, инварианты «нельзя уничтожить/союз») |
| `PirateState.cs` | `PirateState` (флот, базы, рынки, счётчики, таймер респавна) |
| `PirateSystem.cs` | `PirateRaidResult`, `PirateTradeImpact`, `PirateSystem` (`Execute`, `DefeatFleet`, `AdvanceTo`, `GetTradeImpact`, `TryDestroy`/`TryAlly`) |
| `BadgeCatalog.cs` | `BadgeDefinition`, `BadgeCatalog` (15 знаков, степени, баллы, id-связи с ачивками) |
| `BadgeRanks.cs` | `BadgeRankInfo`, `BadgeRanks` (10 рангов, `ForPoints`, `ByRank`) |
| `BadgeState.cs` | `BadgeDegreeEntry`, `BadgeState` (баллы, степени, `Normalize`) |
| `BadgeSystem.cs` | `BadgeProgress`, `BadgeAwardResult`, `BadgeSystem` (`Award`, `AwardEvent`, `GetProgress`, `Rank`) |
| `ArtifactCatalog.cs` | `ArtifactDefinition`, `ArtifactCatalog` (7 артефактов, оценки рас, правила «жёлтых радиоволн») |
| `ArtifactState.cs` | `ArtifactRecord`, `ArtifactState` (записи, трофеи, засады, сканы) |
| `ArtifactSystem.cs` | `ArtifactSignal`, `ArtifactResolution`, `ArtifactTheftResult`, `SurfaceChange`, `ArtifactSystem` (`ScanPlanet`, `ResolveSignal`, `TrySteal`, `Sell`, `PlaceTrophy`, `ApplySurfaceTool`) |
| `SpiceCatalog.cs` | `SpiceDefinition`, `SpiceCatalog` (5 сортов, локальные названия, эффекты) |
| `SpiceState.cs` | `SpiceStockEntry`, `SpiceState` (запасы, кража, сделки, изъятие) |
| `SpiceSystem.cs` | `SpiceTradeResult`, `SpiceSystem` (`GetLocalName`, `GetLocalPrice`, `Harvest`, `TryTrade`, `Steal`, `SeizeContraband`, эффекты) |
| `SectantSaveState.cs` | `SectantSaveState` (единый JSON схемы 1, `ToJson`/`FromJson`/`TryFromJson`, `Normalize`, `CloneNormalized`) |
| `SectantModule.cs` | `SectantModule` (фасад пяти систем, `Create`, `CaptureSave`, `ToJson`, `Restore`, `ReadJson`, `TryReadJson`) |

Тесты: `SectantEmpireTests` (14), `PirateRemnantTests` (12), `BadgeRankTests` (14),
`ArtifactSignalTests` (15), `SpiceCurrencyTests` (11), `SectantPersistenceTests` (11) — всего **77 тестов**.

---

## 3. Империя Сектантов

### 3.1. Лор и каталог

| Поле | Значение |
|---|---|
| Название | «Империя Сектантов» |
| Регион | центр галактики |
| Внешний вид | асимметричные киборги |
| Миры | бесплодные планеты |
| Стартовое отношение | −70 («мы не доверяем чужеземцам») |
| Совет | «выключить автобластер в их системах» |
| Уникальные корабли | 4 перехватчика/фрегата/носителя/корвета |
| Уникальные технологии | 4 (нейрошвы, адаптивная броня, гравитационный резак, протокол «Архитектор-эхо») |
| Уникальный лут | 4 (нейрошов, ядро киборгизации, ключ Архитектора, пряность центра) |
| Связь с розыском | запоминают выстрелы и передают данные пиратам |
| Связь с религией | Приход Архитектора считает их ересью |
| Связь с Архитектором | их коды отзываются на его имя |

Диалоги заданы по фазам (по 3 реплики), реакции — по типу действия (`SectantEmpireCatalog.ReactionFor`).

### 3.2. Формулы отношений и эскалации

```
relation = clamp(relation + delta, −1000, +1000)
aggression = clamp(aggression + aggressionDelta, 0, 10)

phase =
    Attack  если aggression >= 3 или relation <= −250
    Circle  иначе если aggression >= 1 или relation <= −120
    Ignore  иначе
```

| Действие | `delta` | Агрессия |
|---|---:|---:|
| `WeaponUse` | −40 | +1 |
| `ShipDestroyed` | −100 | +2 |
| `ArtifactTheft` | −100 | +2 |
| `Trespassing` | −25 | +1 |
| `Probe` | −10 | +1 |
| `Aid` | +60 | −1 |
| `Respect` | +15 | 0 |

Старт −70/0 → `Ignore`. Выстрел → −110/1 → `Circle`. Уничтожение корабля → −210/3 → `Attack`.
Кража артефакта → −170/2 → `Circle`; второе враждебное действие выводит в `Attack`.

### 3.3. Союз и уничтожение

- **Союз** (`TryDeclareAlliance`) требует `relation >= +250`, `aggression == 0`, империя не уничтожена
  и ещё не союзник. Успех: `SectantOutcomeKind.Allied`, `GalacticRelationDelta = −200`,
  `GalacticWar = true`, знак `badge_playing_with_fire` («Игра с огнём»).
- **Уничтожение** (`TryEradicate`) запрещено для союзника. Успех: `SectantOutcomeKind.Eradicated`,
  `GalacticRelationDelta = +200`, `GalacticWar = false`, знак `badge_eradication` («Искоренение зла»).
- Враждебное действие после союза **разрывает союз** (`BrokeAlliance = true`) и сбрасывает исход/знак.
- После уничтожения любые действия возвращают `Accepted = false` и не меняют отношение.

---

## 4. Пираты как остатки уничтоженных империй

Инварианты каталога: `PirateCatalog.CanBeDestroyed = false`, `PirateCatalog.CanAlly = false`,
базовое отношение `HostilityBaseline = −300`.

| Активность | Отношения | Кредиты | Пряность | Артефакт | Урон поселению | Торговля | Розыск |
|---|---:|---:|---:|---:|---:|---:|---:|
| `RaidSettlement` | −15 | 200…800 | — | — | 10…40 | −80‰ | +1 |
| `RaidResources` | −10 | 100…500 | — | — | — | −40‰ | 0 |
| `RaidSpice` | −12 | — | 5…20 | — | — | −30‰ | 0 |
| `RaidArtifact` | −18 | — | — | 60 % | — | −20‰ | +1 |
| `BlackMarketTrade` | 0 | — | — | — | — | +30‰ | +1 |
| `Migration` | 0 | — | — | — | — | 0 | 0 |
| `Respawn` | 0 | — | — | — | — | 0 | 0 |

- Успех налёта — `Permille(hash) < 800`; суммы берутся из независимых сидов.
- `DefeatFleet` не может опустить флот ниже 1: при «полном» разгроме флот становится 1,
  включается таймер `RespawnAtSecond = second + PirateRespawnSeconds`, `Respawns++`.
- `AdvanceTo(second)` и `Execute(Respawn)` восстанавливают флот на +4 (не выше `PirateFleetMax`).
- `GetTradeImpact()` возвращает `PriceBiasPermille`, `AvailabilityPermille`, `BlackMarketAvailable`,
  `WantedRisk`; реальные цены ядра не меняются.
- `TryDestroy`/`TryAlly` всегда возвращают `false` и текстовую причину.

---

## 5. Знаки отличия и ранги

### 5.1. Каталог (15 знаков)

| id | Название | Раздел | Степени | Связь с ачивкой |
|---|---|---|---:|---|
| `badge_warlord` | Разжигатель войны | Wars | 5 | — |
| `badge_peacemaker` | Миротворец | Alliances | 5 | — |
| `badge_pathfinder` | Первооткрыватель | Discoveries | 5 | `explore_curiosities_5` |
| `badge_merchant` | Купец | Trade | 5 | `trade_first_profit` |
| `badge_collector` | Коллекционер | Artifacts | 5 | `explore_first_curiosity` |
| `badge_pirate_hunter` | Гроза пиратов | Combat | 5 | `combat_wins_10` |
| `badge_cartographer` | Картограф | Exploration | 5 | `explore_planets_10` |
| `badge_legend` | Легенда сектора | Reputation | 5 | `contract_hundred` |
| `badge_smuggler` | Контрабандист | Trade | 5 | — |
| `badge_archaeologist` | Археолог | Artifacts | 5 | — |
| `badge_duelist` | Дуэлянт | Combat | 5 | — |
| `badge_sharper` | Шулер | Special | 1 | — |
| `badge_playing_with_fire` | Игра с огнём | Special | 1 | — |
| `badge_eradication` | Искоренение зла | Special | 1 | — |
| `badge_captain` | Капитан | Special | 1 | — |

Баллы обычного знака по степеням: `10, 20, 35, 55, 80` (максимум 200). Особый знак даёт `50` один раз.
Повторная выдача на максимуме не начисляет баллы и возвращает `Changed = false`.

### 5.2. Ранги 1…10

| Ранг | Название | Баллы |
|---:|---|---:|
| 1 | Новичок | 0…59 |
| 2 | Искатель | 60…159 |
| 3 | Ветеран | 160…299 |
| 4 | Офицер | 300…479 |
| 5 | Командор | 480…699 |
| 6 | Адмирал | 700…979 |
| 7 | Легенда флота | 980…1319 |
| 8 | Хранитель сектора | 1320…1719 |
| 9 | Просветлённый | 1720…2199 |
| 10 | **Высшее существо** | 2200+ |

`AwardEvent(BadgeEventKind)` отображает события на знаки: война → «Разжигатель войны», союз →
«Миротворец», открытие → «Первооткрыватель», сделка → «Купец», артефакт → «Коллекционер»,
бой/пиратский флот → «Гроза пиратов», планета → «Картограф», репутация → «Легенда сектора»,
уничтожение Сектантов → «Искоренение зла», союз с Сектантами → «Игра с огнём», уловка → «Шулер»,
признание капитаном → «Капитан».

---

## 6. Артефакты и «жёлтые радиоволны»

### 6.1. Сигнал радара

`ArtifactSystem.ScanPlanet(planetKey, alreadyExplored)`:

- для исследованной планеты возвращает `null`;
- `Permille(hash) < 500` → `RadarSignalKind.Artifact`;
- `< 750` → `RadarSignalKind.SurfaceTool`;
- иначе → `RadarSignalKind.PirateAmbush` (радиопомехи 40…90, флот 2…6);
- подпись содержит «Жёлтые радиоволны».

`ResolveSignal` добавляет артефакт в состояние либо запускает засаду (`AmbushCount++`) с флотом и
помехами.

### 6.2. Каталог и цены

| id | Название | База | Инструмент |
|---|---|---:|---|
| `artifact_science_folio` | Фолианты науки | 1200 | нет |
| `artifact_terraformer` | Терраформер | 4000 | да |
| `artifact_surface_painter` | Кисть окрашивания | 1800 | да |
| `artifact_ancient_relic` | Реликвия Предтеч | 2500 | нет |
| `artifact_weapon_fragment` | Обломок оружия Архитектора | 1500 | нет |
| `artifact_navigation_core` | Навигационное ядро | 3000 | нет |
| `artifact_spice_seed` | Семя пряности | 900 | нет |

```
salePrice = clamp(basePrice × valuationPermille / 1000, 1, 1_000_000)
```

Оценки заданы по группам рас (`RaceValuationGroup`): учёные платят **×2** за «Фолианты науки»
(2400 вместо 1200), воины — за обломок оружия, мистики — за реликвию, торговцы — за навигационное
ядро, Сектанты — за инструменты изменения мира.

### 6.3. Кража, продажа и трофеи

- Кража у обычной империи: `delta = −Range(hash, 3, 8)` → −3…−7; у Сектантов — фиксированно −100.
- Кража всегда `TriggersShipAttack = true` (атака кораблей без объявления войны).
- У ничейного артефакта владельца нет: кража невозможна.
- `Sell(artifactId, group)` продаёт один раз и возвращает цену; повторно — 0.
- `PlaceTrophy(artifactId, colonyId)` выставляет трофей; пустой `colonyId` отклоняется.
- `ApplySurfaceTool(artifactId, planetKey, colorHex)` принимает только `#RRGGBB`; «Кисть» красит,
  «Терраформер» дополнительно помечает `Terraformed = true`.

---

## 7. Пряность

| id | Название | База | Применение | Контрабанда | Двигатели | Колонии | Миссии |
|---|---|---:|---|---|---:|---:|---:|
| `spice_amber` | Янтарная пряность | 300 | Engines | нет | +120‰ | +40‰ | +30‰ |
| `spice_void` | Пустотная пряность | 450 | Contraband | **да** | 0 | 0 | +60‰ |
| `spice_ember` | Тлеющая пряность | 380 | Colonies | нет | +60‰ | +120‰ | +20‰ |
| `spice_frost` | Морозная пряность | 520 | Missions | нет | +80‰ | +50‰ | +100‰ |
| `spice_sun` | Солнечная пряность | 650 | Engines | нет | +180‰ | +90‰ | +40‰ |

```
localPrice = clamp(basePrice × (900 + Range(hash, 0, 201)) / 1000
                   × clamp(demandPermille, 100, 3000) / 1000, 1, 1_000_000)
```

- Локальное название выбирается детерминированно из списка сорта по региону.
- `Harvest`/`Steal` пополняют запас; `TryTrade` покупает или продаёт по локальной цене;
  `SeizeContraband` изымает только `spice_void`.
- Пряность — **отдельный** слой: идентификаторы `spice_*`, каталог из 17 товаров не меняется.
- `SpiceToCredits` — альтернативный пересчёт в кредиты; реальный кошелёк ядра не затрагивается.

---

## 8. Сиды и детерминизм

```
root = SeedHelper.Combine(worldSeed, SeedHelper.FromString("sectants"), ContentVersion, RulesetVersion)
For(root, purpose, key, epoch, index):
    h = Mix(root ^ Mix((ulong)purpose + φ))
    h = Mix(h ^ Mix(key + φ))
    h = Mix(h ^ Mix(unchecked((ulong)epoch) + φ))
    h = Mix(h ^ Mix((ulong)(uint)index + φ))
    return h
φ = 0x9E3779B97F4A7C15, Mix — финализатор SplitMix64
```

`SectantSeedPurpose`: `RadarScan = 1`, `RadarKind = 2`, `ArtifactPick = 3`, `AmbushRoll = 4`,
`TheftPenalty = 5`, `RaidRoll = 6`, `RaidPick = 7`, `SpiceName = 8`, `SpicePrice = 9`, `BadgeRoll = 10`.
`PackPlanet(galaxy, system, planet)` упаковывает ключ планеты. В коде модуля нет `DateTime.Now`,
`System.Random`, `Guid`, `GetHashCode`, `Godot` и `Console.WriteLine` (проверяется тестом).

---

## 9. JSON-сохранение

`SectantSaveState` (`CurrentSchemaVersion = 1`) содержит версии контента/правил, `WorldSeed` и пять
вложенных состояний: `Sectant`, `Pirates`, `Badges`, `Artifacts`, `Spice`.

- Сериализация — `System.Text.Json`, camelCase, строковые enum, инвариантная культура,
  `WriteIndented = true`, `AllowTrailingCommas`, чтение чисел из строк.
- `Normalize` зажимает отношения/агрессию/таймеры/счётчики, чинит флаги «уничтожена/союз», отбрасывает
  неизвестные знаки/артефакты/сорта, схлопывает дубликаты и сортирует записи в порядке каталога.
- `FromJson` бросает `InvalidDataException` на пустом/битом JSON и чужой версии схемы;
  `TryFromJson` и `SectantModule.TryReadJson` возвращают `false` без исключения.
- `SectantModule.Restore` дополнительно проверяет совпадение `ContentVersion`/`RulesetVersion` с
  настройками и бросает `InvalidDataException` при расхождении.
- Повторный `ToJson` после `ReadJson` даёт **байт-в-байт** тот же JSON; поведение после восстановления
  совпадает с исходным (проверено тестами).

---

## 10. Публичный API (кратко)

```csharp
using DarkSpace.Core.Sectants;

// Фасад
SectantModule module = SectantModule.Create(worldSeed, new SectantConfig());
string json = module.ToJson();
SectantModule restored = SectantModule.ReadJson(json);
if (SectantModule.TryReadJson(json, out SectantModule? maybe))
{
    // maybe != null
}

// Империя Сектантов
SectantActionResult action = module.Empire.ApplyAction(SectantActionKind.WeaponUse, second: 60);
// action.Relation, action.Phase, action.Aggression, action.Advice, action.Reaction
for (int i = 0; i < 6; i++) module.Empire.ApplyAction(SectantActionKind.Aid);
if (module.Empire.TryDeclareAlliance(out SectantOutcome alliance))
{
    // alliance.GalacticRelationDelta == -200, alliance.GalacticWar == true,
    // alliance.BadgeId == BadgeCatalog.PlayingWithFireBadgeId
}

// Пираты
PirateRaidResult raid = module.Pirates.Execute(PirateActivityKind.RaidSettlement, 120, planetKey);
bool suppressed = module.Pirates.DefeatFleet(8, second: 200);
module.Pirates.AdvanceTo(second: 2000);
PirateTradeImpact impact = module.Pirates.GetTradeImpact();

// Знаки и ранги
BadgeAwardResult award = module.Badges.Award("badge_merchant");
BadgeProgress progress = module.Badges.GetProgress("badge_merchant");
BadgeRankInfo rank = module.Badges.Rank; // 1…10, «Высшее существо»

// Артефакты
ArtifactSignal? signal = module.Artifacts.ScanPlanet(planetKey, alreadyExplored: false);
if (signal is { } found)
{
    ArtifactResolution resolved = module.Artifacts.ResolveSignal(found, second: 300);
    ArtifactTheftResult theft = module.Artifacts.TrySteal(
        resolved.ArtifactId, ArtifactOwnerKind.Empire, planetKey, second: 301);
    int price = module.Artifacts.GetSalePrice(resolved.ArtifactId, RaceValuationGroup.Scientists);
    bool trophy = module.Artifacts.PlaceTrophy(resolved.ArtifactId, "colony:ash");
}

// Пряность
module.Spice.Harvest("spice_amber", 10);
SpiceTradeResult sale = module.Spice.TryTrade("spice_amber", 4, sell: true, regionIndex: 2);
int localPrice = module.Spice.GetLocalPrice("spice_amber", 2);
string localName = module.Spice.GetLocalName("spice_amber", 2);
int seized = module.Spice.SeizeContraband();
```

---

## 11. Тесты и проверки

Новые unit-тесты (headless, xUnit, без Godot/сети/системных часов):

- `SectantEmpireTests` — старт −70/`Ignore`, выстрел → `Circle`, корабль → `Attack`, штраф за
  артефакт −100, помощь/уважение, вторжение/скан, клэмпы отношения, условия союза (отношение и
  агрессия), исходы союза/уничтожения, разрыв союза, запрет действий после уничтожения, пороги фаз,
  каталог и нормализация флагов.
- `PirateRemnantTests` — каталог 7 активностей, инварианты «нельзя уничтожить/союз», стартовый флот,
  диапазоны налётов, достижимость мародёрства/пряности/артефактов, чёрный рынок, миграция,
  «флот никогда не 0», таймер и восстановление, влияние на торговлю и кламп риска розыска,
  round-trip состояния.
- `BadgeRankTests` — 15 знаков (11 обычных + 4 особых), степени и баллы, id-связи с ачивками,
  10 рангов и «Высшее существо», границы `ForPoints`, накопление/кап степеней, особые знаки,
  отображение событий, прогресс и рост ранга, нормализация состояния, независимость копий.
- `ArtifactSignalTests` — каталог 7 артефактов, оценки рас (учёные ×2 за фолианты), исследованная
  планета → `null`, детерминизм и подпись «жёлтых радиоволн», покрытие всех трёх типов сигналов,
  разбор артефакта и засады, штрафы кражи (−3…−7 и −100), атака кораблей, продажа/трофей,
  окрашивание и терраформирование, валидация цвета и нормализация.
- `SpiceCurrencyTests` — 5 сортов, отдельные `spice_*` id, локальные названия и цены, влияние спроса,
  добыча, покупка/продажа, кража, изъятие контрабанды, эффекты и пересчёт в кредиты, нормализация.
- `SectantPersistenceTests` — байт-идентичный JSON round-trip, восстановление поведения, культуро-
  независимость (tr-TR/en-US), пустой/битый/будущий JSON, `TryFromJson`, расхождение версий,
  клампы и отбрасывание неизвестных, детерминизм двух модулей, `TryReadJson`, запрещённые API.

Проверки на момент коммита:

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — все тесты пройдены (включая 77 новых).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — все тесты пройдены.

---

## 12. Ограничения, риски и следующие фазы

1. **Нет интеграции в игру.** `WorldSimulation`, снимок, golden, рынок, контракты, сеть, сейв v2 и UI
   не используют модуль; изменения ядра не затронуты.
2. **Данные, а не мир.** Штрафы/бонусы отношений, влияние на торговлю, розыск, религию и Архитектора
   выдаются как поля результата; применять их к реальным системам будет интеграционная фаза.
3. **Пряность не 18-й товар.** Отдельные строковые id и каталог; связь с `CommodityCatalog`,
   `StationMarket` и миссиями — следующая фаза с обновлением golden/снимка.
4. **Артефакты не спавнятся в мире.** `ScanPlanet` работает по ключу планеты; привязка к реальным
   неисследованным планетам, радарным маркерам и 3D-объектам — следующая фаза.
5. **Пираты не летают.** Налёты, миграция и респавн — детерминированные данные; A-Life-флоты,
   базы и чёрные рынки в мире — отдельная фаза.
6. **Знаки не подключены к `Rewards`.** Связь с достижениями — строковые id; выдача, профиль,
   доска почёта и тосты — после интеграции.
7. **Баланс условный.** Числа подобраны для демонстрации причинно-следственных связей; все ключевые
   параметры вынесены в `SectantConfig`/каталоги и покрыты инвариантами.
8. **Лимиты сохранения.** Верхние границы записей/запасов защищают от повреждённых JSON; при длинных
   сессиях лимиты стоит пересмотреть вместе с сейвом v2.