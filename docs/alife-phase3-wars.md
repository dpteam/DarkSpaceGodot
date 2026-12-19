# A-Life Phase 3a: звёздные войны и конфликты

> Статус: core-слой готов, по умолчанию **выключен**. Golden `darkspace-snapshot-v9`
> (`7dcd9848…`) и ALife Phase 0 digest не меняются.

## Что добавлено

`LivingUniverse` получил опциональный детерминированный подслой войн:

- объявление войн и заключение союзов по отношениям, агрессии и военной силе фракций;
- фронты: выбор системы, сражения, захват систем и смена контролирующей фракции;
- блокады фронтовых систем (влияют на цену и доступность поставок);
- потоки беженцев между материализованными системами (перенос населения по интервалам);
- военные заказы, производные от активных войн (оружие/продовольствие/сплавы);
- новости категорий `War`, `Diplomacy`, `Refugee` (СМИ/Галнет);
- публичные модификаторы отношений и репутации для верхних слоёв.

## Включение

```csharp
var config = new ALifeConfig
{
    Enabled = true,
    Wars = new ALifeWarsConfig { Enabled = true },
};

var universe = new LivingUniverse(config, worldSeed);
```

Готовая конфигурация: `ALifeConfig.Phase3WarsEnabled`.
Выключенный слой — полный no-op: нет войн, блокад, беженцев, заказов, новостей
и изменений цен/карты. Существующие тесты и golden остаются прежними.

## Детерминизм

- Вся случайность — stateless-хеши `ALifeSeeds` (домены `War` и `Refugee`).
- Нет `System.Random`, `DateTime.Now`, `Guid`, `GetHashCode`.
- Шаг войн совпадает с шагом фракций (`ALifeConfig.FactionStepSeconds`).
- Результат не зависит от разбиения `AdvanceTo` на вызовы: экономика клеток не
  мутируется войной, а перенос беженцев считается по интервалам социального шага.
- Снимок войн (`WorldWarSnapshot`) отдельный и **не входит** в `WorldMetaSnapshot`
  и его digest.

## Влияние на мир

| Область | Как проявляется |
|---|---|
| Карта | `SystemCellState.ControllingFaction` меняется при захвате фронта; захват переживает повторную материализацию клетки. |
| Цены | `BuildStationSnapshot` добавляет военную/блокадную добавку к `PriceModifierPermille`, `BuyPrice`, `SellPrice`. |
| Спрос/репутация | `GetWarDemandBiasPermille`, `GetWarRelationModifier`, `GetFactionWarReputationModifier` для верхних слоёв. |
| СМИ | Новости `war-start`, `war-end`, `blockade-start/end`, `front-captured`, `refugee-start/end`, `alliance-start/end`. |
| Население | Потоки беженцев переносят население и повышают спрос на еду/ткани в убежище. |

## Публичный API

- `GetWars(includeEnded)`, `GetAlliances()`, `GetRefugeeFlows()`, `GetBlockades()`,
  `GetMilitaryOrders(maxCount)`, `CaptureWarSnapshot(maxOrders)`.
- `AreAtWar`, `AreAllied`, `IsBlockaded`, `GetWarController`.
- `GetWarDemandBiasPermille`, `GetWarPriceBiasPermille`,
  `GetWarRelationModifier`, `GetFactionWarReputationModifier`.

## Сохранение

`ALifeSaveState.Wars` содержит историю войн, союзы, потоки беженцев, захваты и
счётчик новостей. Поле опциональное: старые сейвы без него читаются как пустое
состояние. Схема Phase 0 (`SchemaVersion = 1`) не менялась.

## Тесты

`tests/UnitTests/ALifeWarsTests.cs`:

- no-op при выключенном слое и совпадение digest с Phase 0;
- детерминизм двух прогонов;
- переходы «война → блокада → захват → мир»;
- беженцы, население, спрос;
- военные заказы, цены, репутация;
- союзы и дипломатические новости;
- save/load round-trip и отказ от повреждённого состояния;
- дефолтная `Phase3WarsEnabled` реально объявляет войны.

## Ограничения

- A-Life знает только материализованные (якорные) клетки; войны идут глобально,
  но фронты/беженцы/заказы привязаны к уже разбуженным системам. Для систем без
  клетки войны видны в новостях и состоянии фракций, но не меняют карту до визита.
- Захват системы одной войной не отменяет её участия в других войнах; контроль
  определяется последним захватом.
- Блокада влияет на цену через снимок, но не замораживает фактическое пополнение
  запаса в Phase 0-экономике (чтобы не ломать partition-independence digest).