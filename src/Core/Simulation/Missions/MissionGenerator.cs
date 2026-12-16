using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Simulation.Missions;

/// <summary>
/// Детерминированный генератор контрактов смены.
/// </summary>
/// <remarks>
/// <para>
/// Результат зависит только от <c>(worldSeed, galaxyIndex, systemIndex, runIndex, offerIndex)</c>
/// и неизменяемых данных системы (<see cref="StarSystemModel"/>): планет, орбит, экономики и фракции.
/// Генератор не читает изменяемое состояние рынка (<see cref="StationMarket"/>) и не использует
/// <see cref="System.Random"/>, <see cref="DateTime"/> или текущую культуру.
/// </para>
/// <para>
/// Доска содержит <see cref="OfferCount"/> = 3 предложения подряд идущих абсолютных индексов
/// <c>offerCursor + slot</c>. Тип предложения определяется перестановкой трёх типов, зависящей от
/// сида смены, поэтому любые три подряд идущих индекса (при наличии хотя бы одной пригодной для
/// посадки планеты) содержат все три типа контрактов.
/// </para>
/// <para>
/// Срок предложения считается <see cref="DeadlineFor"/>: линейно по орбитальному радиусу цели и опорной
/// скорости пилота 0.1 AU/с плюс время на стыковку, посадку, вылазку, сканирование и закупку груза.
/// Поэтому дальняя планета получает заметно больший срок, чем соседняя, а не общий минимум «120 с».
/// </para>
/// </remarks>
public static class MissionGenerator
{
    /// <summary>Число предложений на доске станции.</summary>
    public const int OfferCount = 3;

    /// <summary>Максимальный индекс планеты-цели (1..6; при одной планете — 0).</summary>
    public const int MaxTargetBodyIndex = 6;

    /// <summary>Минимальная награда доставки, кр.</summary>
    public const int DeliveryMinReward = 500;

    /// <summary>Максимальная награда доставки, кр.</summary>
    public const int DeliveryMaxReward = 800;

    /// <summary>Минимальная награда разведки, кр.</summary>
    public const int SurveyMinReward = 400;

    /// <summary>Максимальная награда разведки, кр.</summary>
    public const int SurveyMaxReward = 650;

    /// <summary>Минимальная награда снабжения, кр.</summary>
    public const int SupplyMinReward = 650;

    /// <summary>Максимальная награда снабжения, кр.</summary>
    public const int SupplyMaxReward = 950;

    /// <summary>Верхняя граница закупки товара для контракта «Снабжение», кр. (стартовый капитал 1000).</summary>
    public const int SupplyPurchaseBudgetCredits = 600;

    /// <summary>Минимальная награда репутации за доставку/снабжение.</summary>
    public const int DeliveryRepMin = 6;

    /// <summary>Максимальная награда репутации за доставку/снабжение.</summary>
    public const int DeliveryRepMax = 10;

    /// <summary>Минимальная награда репутации за разведку.</summary>
    public const int SurveyRepMin = 5;

    /// <summary>Максимальная награда репутации за разведку.</summary>
    public const int SurveyRepMax = 8;

    private const int MinDeliveryQuantity = 4;
    private const int MaxDeliveryQuantity = 10;
    private const int MinSupplyQuantity = 5;
    private const int MaxSupplyQuantity = 10;
    /// <summary>Минимальный срок доставки, с (5 мин: даже ближняя планета с вылазкой).</summary>
    public const int DeliveryDeadlineMinSeconds = 300;

    /// <summary>Максимальный срок доставки, с (10 мин: дальние орбиты до ~10 AU).</summary>
    public const int DeliveryDeadlineMaxSeconds = 600;

    /// <summary>Минимальный срок разведки, с (снять телеметрию можно и без посадки).</summary>
    public const int SurveyDeadlineMinSeconds = 240;

    /// <summary>Максимальный срок разведки, с.</summary>
    public const int SurveyDeadlineMaxSeconds = 560;

    /// <summary>Минимальный срок снабжения, с (закупка на рынке отнимает время).</summary>
    public const int SupplyDeadlineMinSeconds = 360;

    /// <summary>Максимальный срок снабжения, с.</summary>
    public const int SupplyDeadlineMaxSeconds = 660;

    /// <summary>Опорная скорость пилота для расчёта срока, AU/с (0.1 — вдесятеро ниже суперкруиза).</summary>
    private const double DeadlineReferenceSpeedAuPerSecond = 0.1;

    /// <summary>Время на расстыковку, подход, посадку, взлёт и стыковку, с.</summary>
    private const int DeadlineGroundOpsSeconds = 45;

    /// <summary>Запас на вылазку к точкам интереса на поверхности планеты, с.</summary>
    private const int DeadlineSurfaceExcursionSeconds = 120;

    /// <summary>Запас на снятие телеметрии у планеты без вылазки, с.</summary>
    private const int DeadlineScanSeconds = 30;

    /// <summary>Запас на закупку груза на рынке станции перед вылетом, с.</summary>
    private const int DeadlineMarketStopSeconds = 40;

    /// <summary>Множитель запаса на ручной пилотаж и неизбежные перелёты (1.2).</summary>
    private const double DeadlineSlackFactor = 1.2;

    private const int DeadlineJitterMax = 30;

    private static readonly string[] DeliveryTemplates =
    {
        "Станция просит доставить {0} ед. «{1}» на планету {2} ({3}, {4} g). Там вас ждут. Там вас всегда ждут.",
        "Нужно доставить {0} ед. «{1}» на планету {2} ({3}, {4} g). Груз виртуальный, ответственность — вполне реальная.",
        "Доставка на планету {2} ({3}, {4} g): {0} ед. «{1}». Стыкуйтесь с планетой (F) и возвращайтесь за расчётом.",
    };

    private static readonly string[] SurveyTemplates =
    {
        "Снять показания с орбиты {0} ({1}, {2} g): держитесь в зоне сканирования {3} с. Если планета начнёт отвечать — вы не обязаны это слушать.",
        "Разведка {0} ({1}): пробудьте в зоне сканирования {3} с. Показания снимутся сами. Великий Архитектор уже подписал акт.",
        "Снять телеметрию с {0} ({1}, {2} g): {3} с в зоне сканирования или посадка на цель. Данные никуда не денутся. В отличие от вас.",
    };

    private static readonly string[] SupplyTemplates =
    {
        "Купите {0} ед. «{1}» на рынке станции (M) и доставьте на {2} ({3}, {4} g). Закупка — за ваш счёт: Великий Архитектор логистику не спонсирует.",
        "Снабжение {2} ({3}): {0} ед. «{1}». Купите на рынке (M), стыкуйтесь с планетой (F), вернитесь за наградой.",
        "Планета {2} ({3}, {4} g) ждёт {0} ед. «{1}». Купите на рынке станции (M) — и не спрашивайте, зачем им столько.",
    };

    /// <summary>
    /// Генерирует доску из <see cref="OfferCount"/> предложений начиная с абсолютного индекса <paramref name="offerCursor"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (неотрицательный).</param>
    /// <param name="systemIndex">Индекс системы (неотрицательный).</param>
    /// <param name="runIndex">Номер смены (неотрицательный).</param>
    /// <param name="offerCursor">Абсолютный индекс первого предложения доски (неотрицательный).</param>
    /// <param name="model">Модель текущей звёздной системы.</param>
    /// <returns>Список предложений (пустой, если в системе нет планет).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицательный.</exception>
    public static IReadOnlyList<MissionOffer> GenerateOffers(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int runIndex,
        int offerCursor,
        StarSystemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ValidateIndex(galaxyIndex, nameof(galaxyIndex));
        ValidateIndex(systemIndex, nameof(systemIndex));
        ValidateIndex(runIndex, nameof(runIndex));
        ValidateIndex(offerCursor, nameof(offerCursor));

        if (model.BodyCount == 0)
        {
            return Array.Empty<MissionOffer>();
        }

        var offers = new List<MissionOffer>(OfferCount);
        for (int slot = 0; slot < OfferCount; slot++)
        {
            offers.Add(GenerateOffer(worldSeed, galaxyIndex, systemIndex, runIndex, offerCursor + slot, model));
        }

        return offers;
    }

    /// <summary>
    /// Генерирует одно предложение по абсолютному индексу <paramref name="offerIndex"/>.
    /// Повторные вызовы с теми же аргументами возвращают идентичную запись.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (неотрицательный).</param>
    /// <param name="systemIndex">Индекс системы (неотрицательный).</param>
    /// <param name="runIndex">Номер смены (неотрицательный).</param>
    /// <param name="offerIndex">Абсолютный индекс предложения (неотрицательный).</param>
    /// <param name="model">Модель текущей звёздной системы.</param>
    /// <returns>Детерминированное предложение контракта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицательный или в системе нет планет.</exception>
    public static MissionOffer GenerateOffer(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int runIndex,
        int offerIndex,
        StarSystemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ValidateIndex(galaxyIndex, nameof(galaxyIndex));
        ValidateIndex(systemIndex, nameof(systemIndex));
        ValidateIndex(runIndex, nameof(runIndex));
        ValidateIndex(offerIndex, nameof(offerIndex));
        if (model.BodyCount == 0)
        {
            throw new ArgumentException("В системе нет планет для генерации контракта.", nameof(model));
        }

        ulong seed = SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("mission-offer"),
            (ulong)(uint)galaxyIndex,
            (ulong)(uint)systemIndex,
            (ulong)(uint)runIndex,
            (ulong)(uint)offerIndex);
        var random = new DeterministicRandom(seed);

        bool hasLandableBody = HasLandableBody(model);
        MissionType type = ChooseType(worldSeed, galaxyIndex, systemIndex, runIndex, offerIndex, hasLandableBody);
        List<int> targetCandidates = TargetCandidates(model, landableOnly: type != MissionType.Survey);
        if (targetCandidates.Count == 0)
        {
            // В системе только газовые гиганты: доставка/снабжение невозможны, остаётся разведка.
            type = MissionType.Survey;
            targetCandidates = TargetCandidates(model, landableOnly: false);
        }

        int targetBodyIndex = targetCandidates[random.NextInt(targetCandidates.Count)];
        SystemBody body = model.Body(targetBodyIndex);
        PlanetData planet = body.Planet;
        FactionType faction = model.System.ControllingFaction;
        string planetType = PlanetTypeName(planet.Type);
        string gravity = planet.Gravity.ToString("0.0", CultureInfo.InvariantCulture);
        double orbitRadius = Math.Max(0.0, body.Orbit.SemiMajorAxis);

        MissionOffer offer;
        switch (type)
        {
            case MissionType.Delivery:
            {
                int quantity = random.NextInt(MinDeliveryQuantity, MaxDeliveryQuantity + 1);
                int commodityId = random.NextInt(0, CommodityCatalog.Count);
                Commodity commodity = CommodityCatalog.GetById(commodityId);
                int reward = random.NextInt(DeliveryMinReward, DeliveryMaxReward + 1);
                int reputation = random.NextInt(DeliveryRepMin, DeliveryRepMax + 1);
                double deadline = DeadlineFor(
                    MissionType.Delivery,
                    orbitRadius,
                    random.NextInt(0, DeadlineJitterMax + 1));
                string summary = ComposeSummary(
                    DeliveryTemplates,
                    random,
                    planet,
                    quantity.ToString(CultureInfo.InvariantCulture),
                    commodity.Name,
                    planet.Name,
                    planetType,
                    gravity);
                offer = new MissionOffer(
                    offerIndex,
                    MissionType.Delivery,
                    "Доставка: «" + commodity.Name + "» → " + planet.Name,
                    summary,
                    targetBodyIndex,
                    planet.Name,
                    commodityId,
                    quantity,
                    reward,
                    reputation,
                    deadline,
                    0.0,
                    faction);
                break;
            }

            case MissionType.Survey:
            {
                int reward = random.NextInt(SurveyMinReward, SurveyMaxReward + 1);
                int reputation = random.NextInt(SurveyRepMin, SurveyRepMax + 1);
                double deadline = DeadlineFor(
                    MissionType.Survey,
                    orbitRadius,
                    random.NextInt(0, DeadlineJitterMax + 1));
                double hold = WorldSimulation.SurveyHoldSeconds;
                string summary = ComposeSummary(
                    SurveyTemplates,
                    random,
                    planet,
                    planet.Name,
                    planetType,
                    gravity,
                    InvariantText.Number(hold));
                offer = new MissionOffer(
                    offerIndex,
                    MissionType.Survey,
                    "Разведка: " + planet.Name,
                    summary,
                    targetBodyIndex,
                    planet.Name,
                    -1,
                    0,
                    reward,
                    reputation,
                    deadline,
                    hold,
                    faction);
                break;
            }

            default:
            {
                (int commodityId, int quantity) = PickSupplyCargo(random, model);
                Commodity commodity = CommodityCatalog.GetById(commodityId);
                int reward = random.NextInt(SupplyMinReward, SupplyMaxReward + 1);
                int reputation = random.NextInt(DeliveryRepMin, DeliveryRepMax + 1);
                double deadline = DeadlineFor(
                    MissionType.Supply,
                    orbitRadius,
                    random.NextInt(0, DeadlineJitterMax + 1));
                string summary = ComposeSummary(
                    SupplyTemplates,
                    random,
                    planet,
                    quantity.ToString(CultureInfo.InvariantCulture),
                    commodity.Name,
                    planet.Name,
                    planetType,
                    gravity);
                offer = new MissionOffer(
                    offerIndex,
                    MissionType.Supply,
                    "Снабжение: «" + commodity.Name + "» → " + planet.Name,
                    summary,
                    targetBodyIndex,
                    planet.Name,
                    commodityId,
                    quantity,
                    reward,
                    reputation,
                    deadline,
                    0.0,
                    faction);
                break;
            }
        }

        return ApplyRareWrapper(
            worldSeed,
            galaxyIndex,
            systemIndex,
            runIndex,
            offer,
            planet,
            planetType,
            gravity);
    }

    private static MissionOffer ApplyRareWrapper(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int runIndex,
        MissionOffer offer,
        PlanetData planet,
        string planetType,
        string gravity)
    {
        // Решение принимается отдельным производным сидом и не трогает базовый поток random:
        // обычные предложения остаются прежними, в том числе в golden-снимке.
        RareContractKind kind = RareContractWrappers.ChooseKind(
            worldSeed,
            galaxyIndex,
            systemIndex,
            runIndex,
            offer.OfferIndex,
            offer.Type);
        if (kind == RareContractKind.None)
        {
            return offer;
        }

        string commodityName = offer.CommodityId >= 0 && offer.CommodityId < CommodityCatalog.Count
            ? CommodityCatalog.GetById(offer.CommodityId).Name
            : string.Empty;
        string title = RareContractWrappers.ComposeTitle(kind, offer.Type, offer.TargetPlanetName);
        string summary = RareContractWrappers.ComposeSummary(
            kind,
            planet.Name,
            planetType,
            gravity,
            commodityName,
            offer.Quantity,
            planet.Description);
        double deadline = kind == RareContractKind.SpecialCake
            ? RareContractWrappers.ApplyCakeDeadline(offer.DeadlineSeconds, DeliveryDeadlineMinSeconds, DeliveryDeadlineMaxSeconds)
            : offer.DeadlineSeconds;
        return offer with
        {
            Title = title,
            Summary = summary,
            DeadlineSeconds = deadline,
        };
    }

    private static void ValidateIndex(int value, string name)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Индекс не может быть отрицательным.");
        }
    }

    private static bool HasLandableBody(StarSystemModel model)
    {
        for (int i = 0; i < model.BodyCount; i++)
        {
            if (model.Body(i).Planet.Type != PlanetType.GasGiant)
            {
                return true;
            }
        }

        return false;
    }

    private static MissionType ChooseType(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int runIndex,
        int offerIndex,
        bool hasLandableBody)
    {
        if (!hasLandableBody)
        {
            return MissionType.Survey;
        }

        // Перестановка типов зависит только от сида смены, а не от индекса предложения:
        // любые три подряд идущих offerIndex покрывают все три типа.
        ulong orderSeed = SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("mission-type-order"),
            (ulong)(uint)galaxyIndex,
            (ulong)(uint)systemIndex,
            (ulong)(uint)runIndex);
        var orderRandom = new DeterministicRandom(orderSeed);
        MissionType[] order =
        {
            MissionType.Delivery,
            MissionType.Survey,
            MissionType.Supply,
        };
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = orderRandom.NextInt(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        return order[offerIndex % order.Length];
    }

    private static List<int> TargetCandidates(StarSystemModel model, bool landableOnly)
    {
        var candidates = new List<int>();
        int maxPreferred = Math.Min(model.BodyCount - 1, MaxTargetBodyIndex);
        for (int i = 1; i <= maxPreferred; i++)
        {
            if (!landableOnly || model.Body(i).Planet.Type != PlanetType.GasGiant)
            {
                candidates.Add(i);
            }
        }

        if (candidates.Count > 0)
        {
            return candidates;
        }

        // Одна планета (индекс 0) или в диапазоне 1..6 нет подходящих тел: ищем по всей системе.
        for (int i = 0; i < model.BodyCount; i++)
        {
            if (!landableOnly || model.Body(i).Planet.Type != PlanetType.GasGiant)
            {
                candidates.Add(i);
            }
        }

        return candidates;
    }

    /// <summary>
    /// Считает срок контракта по типу, орбитальному радиусу цели и детерминированной добавке.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Формула: <c>clamp(round((2·a/v_оп + место(type) + jitter)·1.2), min(type), max(type))</c>,
    /// где <c>a</c> — большая полуось орбиты цели в AU (прокси пути «станция → цель»),
    /// <c>v_оп = 0.1 AU/с</c> — опорная скорость пилота (вдесятеро ниже суперкруиза 1 AU/с: запас на разгон,
    /// торможение, наведение и промахи), «место(type)» — время на стыковку, посадку, вылазку, сканирование
    /// и закупку груза.
    /// </para>
    /// <para>
    /// Зависит только от аргументов и потому детерминирована: одинаковая пара (тип, орбита) с тем же
    /// джиттером даёт тот же срок. Расстояние входит линейно до верхней границы типа, поэтому дальние
    /// планеты получают ощутимо больший срок, а не один и тот же «120-секундный» минимум.
    /// </para>
    /// </remarks>
    /// <param name="type">Тип контракта: задаёт время на месте и границы срока.</param>
    /// <param name="orbitAu">Большая полуось орбиты планеты-цели, AU; отрицательные и нечисловые значения трактуются как 0.</param>
    /// <param name="jitter">Детерминированная добавка 0..<see cref="DeadlineJitterMax"/> с (значения вне диапазона зажимаются).</param>
    /// <returns>Срок выполнения с момента принятия, игровые секунды.</returns>
    public static double DeadlineFor(MissionType type, double orbitAu, int jitter = 0)
    {
        (int min, int max, double ground) = type switch
        {
            MissionType.Delivery => (
                DeliveryDeadlineMinSeconds,
                DeliveryDeadlineMaxSeconds,
                DeadlineGroundOpsSeconds + DeadlineSurfaceExcursionSeconds),
            MissionType.Survey => (
                SurveyDeadlineMinSeconds,
                SurveyDeadlineMaxSeconds,
                DeadlineGroundOpsSeconds + DeadlineScanSeconds + WorldSimulation.SurveyHoldSeconds),
            _ => (
                SupplyDeadlineMinSeconds,
                SupplyDeadlineMaxSeconds,
                DeadlineGroundOpsSeconds + DeadlineSurfaceExcursionSeconds + DeadlineMarketStopSeconds),
        };

        double distance = double.IsFinite(orbitAu) ? Math.Max(0.0, orbitAu) : 0.0;
        double flight = 2.0 * distance / DeadlineReferenceSpeedAuPerSecond;
        double clampedJitter = Math.Clamp(jitter, 0, DeadlineJitterMax);
        double raw = (flight + ground + clampedJitter) * DeadlineSlackFactor;
        return Math.Clamp(Math.Round(raw, MidpointRounding.AwayFromZero), min, max);
    }

    private static (int CommodityId, int Quantity) PickSupplyCargo(DeterministicRandom random, StarSystemModel model)
    {
        // Свежий рынок по сиду системы: генератор не зависит от того, что игрок уже успел купить/продать.
        var market = new StationMarket(model.System.Economy, model.System.Seed);
        int desired = random.NextInt(MinSupplyQuantity, MaxSupplyQuantity + 1);
        var options = new List<(int Id, int Quantity)>();
        var fallback = new List<(int Id, int Quantity)>();
        for (int id = 0; id < CommodityCatalog.Count; id++)
        {
            int price = market.BuyPrice(id);
            int stock = market.Stock(id);
            if (price <= 0 || stock <= 0)
            {
                continue;
            }

            int affordable = SupplyPurchaseBudgetCredits / price;
            if (affordable <= 0)
            {
                continue;
            }

            int quantity = Math.Min(desired, Math.Min(stock, affordable));
            if (quantity >= 3)
            {
                options.Add((id, quantity));
            }
            else if (quantity >= 1)
            {
                fallback.Add((id, quantity));
            }
        }

        List<(int Id, int Quantity)> pool = options.Count > 0 ? options : fallback;
        if (pool.Count == 0)
        {
            // Аварийный вариант: первый товар с достаточным запасом (не должен встречаться на реальных рынках).
            Commodity fallbackCommodity = CommodityCatalog.GetById(0);
            int quantity = Math.Max(1, Math.Min(MinSupplyQuantity, Math.Min(market.Stock(fallbackCommodity.Id), SupplyPurchaseBudgetCredits / Math.Max(1, market.BuyPrice(fallbackCommodity.Id)))));
            return (fallbackCommodity.Id, quantity);
        }

        return pool[random.NextInt(pool.Count)];
    }

    private static string ComposeSummary(
        string[] templates,
        DeterministicRandom random,
        PlanetData planet,
        params string[] args)
    {
        string template = templates[random.NextInt(templates.Length)];
        string body = string.Format(CultureInfo.InvariantCulture, template, args);
        if (string.IsNullOrWhiteSpace(planet.Description))
        {
            return body;
        }

        return body + " " + planet.Description;
    }

    private static string PlanetTypeName(PlanetType type) => type switch
    {
        PlanetType.Rocky => "каменистая",
        PlanetType.GasGiant => "газовый гигант",
        PlanetType.Ice => "ледяная",
        PlanetType.Oceanic => "океаническая",
        PlanetType.Volcanic => "вулканическая",
        PlanetType.Toxic => "токсичная",
        PlanetType.Radioactive => "радиоактивная",
        PlanetType.Desert => "пустынная",
        PlanetType.Jungle => "джунглевая",
        PlanetType.Exotic => "экзотическая",
        _ => "неизвестная",
    };
}
