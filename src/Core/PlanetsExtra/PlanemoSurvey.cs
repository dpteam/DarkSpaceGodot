using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Вид контракта, который можно взять на находку планеты-сироты.</summary>
public enum PlanemoContractKind
{
    /// <summary>Вывезти груз с поверхности или орбиты планеты-сироты.</summary>
    CargoRecovery = 0,

    /// <summary>Провести научную съёмку и передать данные лаборатории.</summary>
    Survey = 1,

    /// <summary>Найти и доставить артефакт неизвестного происхождения.</summary>
    RelicHunt = 2,

    /// <summary>Проверить мёртвый маяк и подтвердить, что сигнал не ложный.</summary>
    DeadBeacon = 3,
}

/// <summary>Детерминированный отчёт об исследовательской ценности планеты-сироты.</summary>
/// <remarks>
/// Отчёт выводится из отдельного домена <see cref="PlanetsExtraDomain.Survey"/> и не влияет
/// на генерацию самих планет-сирот: те же входные данные всегда дают тот же отчёт.
/// </remarks>
public sealed record PlanemoResearchReport
{
    /// <summary>Оценочная ценность данных, 0–100.</summary>
    public int Value { get; init; }

    /// <summary>Идентификатор направления исследования (латиница).</summary>
    public string FieldId { get; init; } = string.Empty;

    /// <summary>Русское название направления исследования.</summary>
    public string FieldTitle { get; init; } = string.Empty;

    /// <summary>Строки отчёта для журнала и карточки.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>Стоит ли публиковать данные в лаборатории (ценность не ниже 55).</summary>
    public bool IsWorthPublishing => Value >= PlanemoSurvey.PublishingThreshold;
}

/// <summary>Детерминированное предложение контракта на находку планеты-сироты.</summary>
public sealed record PlanemoContractOffer
{
    /// <summary>Стабильный идентификатор предложения.</summary>
    public ulong Id { get; init; }

    /// <summary>Вид контракта.</summary>
    public PlanemoContractKind Kind { get; init; }

    /// <summary>Заголовок контракта.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Описание условий контракта.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Оплата, кредиты.</summary>
    public double PayoutCredits { get; init; }

    /// <summary>Срок выполнения, часы игрового времени.</summary>
    public int DeadlineHours { get; init; }

    /// <summary>Сколько единиц груза/данных требуется доставить.</summary>
    public int RequiredQuantity { get; init; }
}

/// <summary>Детерминированная стоянка (база) на заявленной планете-сироте.</summary>
public sealed record PlanemoBaseSite
{
    /// <summary>Стабильный идентификатор стоянки.</summary>
    public ulong Id { get; init; }

    /// <summary>Название стоянки.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Широта площадки, ° (−90…90).</summary>
    public double LatitudeDeg { get; init; }

    /// <summary>Долгота площадки, ° (−180…180).</summary>
    public double LongitudeDeg { get; init; }

    /// <summary>Курс захода на площадку, ° (0…359).</summary>
    public double HeadingDeg { get; init; }

    /// <summary>Номер ячейки посадочной сетки (монотонный ключ lat/lon).</summary>
    public int SiteIndex { get; init; }
}

/// <summary>Детерминированная посадочная площадка на поверхности планеты-сироты.</summary>
/// <remarks>
/// Координаты квантованы тем же шагом 0.5°, что и <see cref="LandingSiteGenerator.GridStepDeg"/>,
/// а высота рельефа считается через <see cref="PlanetTerrain"/> по сиду планеты-сироты. Поэтому
/// площадка совместима с посадкой и посадочной сеткой существующих миров.
/// </remarks>
public sealed record PlanemoLandingSite
{
    /// <summary>Широта площадки, ° (−90…90).</summary>
    public double LatitudeDeg { get; init; }

    /// <summary>Долгота площадки, ° (−180…180).</summary>
    public double LongitudeDeg { get; init; }

    /// <summary>Курс посадки, ° (0…359).</summary>
    public double HeadingDeg { get; init; }

    /// <summary>Единичное направление от центра планеты к площадке.</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Высота рельефа над опорной сферой, км (0…0.35).</summary>
    public double ElevationKm { get; init; }

    /// <summary>Сид площадки из производного домена.</summary>
    public ulong Seed { get; init; }

    /// <summary>Нужна ли платформа: на океанических телах суши в ячейке может не быть.</summary>
    public bool UsesPad { get; init; }
}

/// <summary>Полный набор производных данных по планете-сироте (исследование, контракт, база, площадка).</summary>
/// <param name="Research">Отчёт об исследовательской ценности.</param>
/// <param name="Contract">Предложение контракта или <see langword="null"/> для пустышки.</param>
/// <param name="BaseSite">Стоянка для заявленной сажаемой находки или <see langword="null"/>.</param>
/// <param name="LandingSite">Посадочная площадка или <see langword="null"/> для несажаемых тел.</param>
public readonly record struct PlanemoSurveyResult(
    PlanemoResearchReport Research,
    PlanemoContractOffer? Contract,
    PlanemoBaseSite? BaseSite,
    PlanemoLandingSite? LandingSite);

/// <summary>
/// Детерминированные производные данные планеты-сироты для карты, скана, контрактов, стоянок и посадки.
/// </summary>
/// <remarks>
/// <para>
/// Все значения выводятся из мирового сида и стабильного <see cref="PlanemoInstance.Id"/> в отдельном
/// домене <see cref="PlanetsExtraDomain.Survey"/>. Это не меняет ни генерацию планет-сирот, ни
/// golden-снимок симуляции: домен дополняет уже сгенерированные объекты.
/// </para>
/// <para>
/// Награда (что именно лежит на планете) остаётся скрытой до заявки: сканирование показывает только
/// наличие сигнала, а <see cref="PlanemoSession"/> выдаёт награду при <c>TryClaimNearest</c>.
/// </para>
/// </remarks>
public static class PlanemoSurvey
{
    /// <summary>Минимальная ценность исследования.</summary>
    public const int MinResearchValue = 18;

    /// <summary>Максимальная ценность исследования.</summary>
    public const int MaxResearchValue = 100;

    /// <summary>Порог, начиная с которого данные считаются публикуемыми.</summary>
    public const int PublishingThreshold = 55;

    /// <summary>Минимальная оплата контракта, кредиты.</summary>
    public const double MinContractPayout = 700.0;

    /// <summary>Максимальная оплата контракта, кредиты.</summary>
    public const double MaxContractPayout = 12_400.0;

    private const ulong ContractDeadlineSalt = 0x5DEECE66DUL;

    private static readonly string[] ResearchFieldIds =
    [
        "cryo_geology",
        "subsurface_hydrology",
        "exotic_materials",
        "architect_traces",
        "drift_dynamics",
        "residual_heat",
    ];

    private static readonly string[] ResearchFieldTitles =
    [
        "криогеология",
        "подповерхностная гидрология",
        "экзотические материалы",
        "следы Архитектора",
        "динамика дрейфа",
        "остаточное тепло",
    ];

    private static readonly string[] ResearchNotes =
    [
        "Керн с {0} держит структуру лучше, чем лабораторные образцы.",
        "Фон {0} путает приборы, но даёт чистую линию в спектре.",
        "На {0} остались следы бурения — и не наши.",
        "Тепловой профиль {0} не сходится с возрастом тела.",
        "Образцы с {0} пахнут серой и считаются деликатесом у химиков.",
        "Данные по {0} просят и Синдикат, и лаборатории Империи.",
    ];

    private static readonly string[] BaseNamePatterns =
    [
        "Стоянка {0}",
        "Лагерь {0}",
        "Приют {0}",
        "Точка {0}",
    ];

    private const string BaseDesignationLetters = "АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯ";
    private const int BaseDesignationMin = 100;
    private const int BaseDesignationMaxExclusive = 1000;

    /// <summary>Строит полный набор производных данных по планете-сироте.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="planemo">Сгенерированная планета-сирота.</param>
    /// <param name="claimed">Заявлена ли находка (для стоянки базы).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    public static PlanemoSurveyResult Evaluate(ulong worldSeed, PlanemoInstance planemo, bool claimed = false)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        return new PlanemoSurveyResult(
            Research(worldSeed, planemo),
            Contract(worldSeed, planemo),
            claimed ? BaseSite(worldSeed, planemo) : null,
            LandingSite(planemo));
    }

    /// <summary>Строит отчёт об исследовательской ценности планеты-сироты.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="planemo">Сгенерированная планета-сирота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    public static PlanemoResearchReport Research(ulong worldSeed, PlanemoInstance planemo)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong valueHash = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Survey,
            planemo.Id,
            PlanetsExtraSeeds.PurposeSurveyResearchValue,
            0);
        ulong linesHash = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Survey,
            planemo.Id,
            PlanetsExtraSeeds.PurposeSurveyResearchLines,
            0);

        var random = new DeterministicRandom(linesHash);
        int field = random.NextInt(ResearchFieldIds.Length);
        int value = MinResearchValue
            + (int)(valueHash % (ulong)(MaxResearchValue - MinResearchValue + 1));

        int first = random.NextInt(ResearchNotes.Length);
        int second = (first + 1 + random.NextInt(ResearchNotes.Length - 1)) % ResearchNotes.Length;
        var notes = new List<string>(2)
        {
            string.Format(CultureInfo.InvariantCulture, ResearchNotes[first], planemo.Name),
            string.Format(CultureInfo.InvariantCulture, ResearchNotes[second], planemo.Name),
        };

        return new PlanemoResearchReport
        {
            Value = value,
            FieldId = ResearchFieldIds[field],
            FieldTitle = ResearchFieldTitles[field],
            Notes = notes,
        };
    }

    /// <summary>
    /// Строит предложение контракта для полезной находки; для пустышки возвращает <see langword="null"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="planemo">Сгенерированная планета-сирота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    public static PlanemoContractOffer? Contract(ulong worldSeed, PlanemoInstance planemo)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        if (!planemo.HasPayload)
        {
            return null;
        }

        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong hash = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Survey,
            planemo.Id,
            PlanetsExtraSeeds.PurposeSurveyContract,
            0);
        ulong id = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Survey,
            planemo.Id,
            PlanetsExtraSeeds.PurposeSurveyIdentity,
            0);

        var random = new DeterministicRandom(hash);
        PlanemoContractKind kind = planemo.RewardKind switch
        {
            PlanemoRewardKind.ContractLead => PlanemoContractKind.CargoRecovery,
            PlanemoRewardKind.Artifacts => PlanemoContractKind.RelicHunt,
            PlanemoRewardKind.ScienceData => PlanemoContractKind.Survey,
            _ => PlanemoContractKind.DeadBeacon,
        };

        double payout = Math.Round(
            random.NextDouble(MinContractPayout, MaxContractPayout)
            * RarityPayoutFactor(planemo.Rarity),
            0);
        // Срок берётся отдельным производным сидом: добавление полей не сдвигает уже выданный контракт.
        var deadlineRandom = new DeterministicRandom(hash ^ ContractDeadlineSalt);
        int deadline = deadlineRandom.NextInt(12, 73);

        return new PlanemoContractOffer
        {
            Id = id,
            Kind = kind,
            Title = ContractTitle(kind) + ": «" + planemo.Name + "»",
            Description = ContractDescription(kind, planemo),
            PayoutCredits = payout,
            DeadlineHours = deadline,
            RequiredQuantity = Math.Max(1, planemo.RewardQuantity),
        };
    }

    /// <summary>Строит стоянку (базу) на заявленной сажаемой планете-сироте.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="planemo">Сгенерированная планета-сирота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    public static PlanemoBaseSite BaseSite(ulong worldSeed, PlanemoInstance planemo)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        ulong root = PlanetsExtraSeeds.Root(worldSeed);
        ulong hash = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Survey,
            planemo.Id,
            PlanetsExtraSeeds.PurposeSurveyBaseSite,
            0);
        ulong id = PlanetsExtraSeeds.For(
            root,
            PlanetsExtraDomain.Survey,
            planemo.Id,
            PlanetsExtraSeeds.PurposeSurveyIdentity,
            1);
        var random = new DeterministicRandom(hash);
        int latKey = random.NextInt(-180, 181);
        int lonKey = random.NextInt(-360, 361);
        double latitude = latKey * LandingSiteGenerator.GridStepDeg;
        double longitude = lonKey * LandingSiteGenerator.GridStepDeg;
        string designation = string.Create(
            CultureInfo.InvariantCulture,
            $"{BaseDesignationLetters[random.NextInt(BaseDesignationLetters.Length)]}-{random.NextInt(BaseDesignationMin, BaseDesignationMaxExclusive):000}");

        return new PlanemoBaseSite
        {
            Id = id,
            Name = string.Format(
                CultureInfo.InvariantCulture,
                BaseNamePatterns[random.NextInt(BaseNamePatterns.Length)],
                designation),
            LatitudeDeg = latitude,
            LongitudeDeg = longitude,
            HeadingDeg = random.NextInt(0, 72) * 5.0,
            SiteIndex = (latKey + 180) * 720 + (lonKey + 360),
        };
    }

    /// <summary>
    /// Строит посадочную площадку на поверхности; для несажаемых тел возвращает <see langword="null"/>.
    /// </summary>
    /// <param name="planemo">Сгенерированная планета-сирота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    public static PlanemoLandingSite? LandingSite(PlanemoInstance planemo)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        if (!planemo.IsLandable)
        {
            return null;
        }

        // Площадка выводится из собственного сида планеты, а не из сида мира: она остаётся
        // той же при любом порядке обхода и совпадает с рельефом PlanetTerrain.
        ulong siteSeed = PlanetsExtraSeeds.For(
            planemo.Seed,
            PlanetsExtraDomain.Survey,
            planemo.Id,
            PlanetsExtraSeeds.PurposeSurveyLandingSite,
            0);
        var random = new DeterministicRandom(siteSeed);
        int latKey = random.NextInt(-180, 181);
        int lonKey = random.NextInt(-360, 361);
        double latitude = latKey * LandingSiteGenerator.GridStepDeg;
        double longitude = lonKey * LandingSiteGenerator.GridStepDeg;
        Vector3D direction = DirectionFrom(latitude, longitude);
        PlanetData planet = SyntheticPlanet(planemo);
        double elevation01 = PlanetTerrain.Elevation01(planet, direction);
        bool waterWorld = planemo.Biome is PlanetType.Oceanic or PlanetType.Jungle;
        bool usesPad = waterWorld && elevation01 < LandingSiteGenerator.WaterMinElevation01;
        double elevationKm = usesPad
            ? LandingSiteGenerator.WaterMinElevation01 * PlanetTerrain.MaxElevationKm
            : elevation01 * PlanetTerrain.MaxElevationKm;

        return new PlanemoLandingSite
        {
            LatitudeDeg = latitude,
            LongitudeDeg = longitude,
            HeadingDeg = random.NextInt(0, 72) * 5.0,
            Direction = direction,
            ElevationKm = elevationKm,
            Seed = random.NextUInt64(),
            UsesPad = usesPad,
        };
    }

    /// <summary>
    /// Создаёт минимальные <see cref="PlanetData"/> для рельефа и посадки по планете-сироте.
    /// </summary>
    /// <param name="planemo">Сгенерированная планета-сирота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planemo"/> равен <see langword="null"/>.</exception>
    public static PlanetData SyntheticPlanet(PlanemoInstance planemo)
    {
        ArgumentNullException.ThrowIfNull(planemo);
        return new PlanetData(
            planemo.Name,
            planemo.Biome,
            planemo.SurfaceGravityG,
            string.Empty,
            planemo.SurfaceTemperatureCelsius,
            HasLife: false,
            HasAggressiveFauna: false,
            HasFlora: false,
            Array.Empty<string>(),
            planemo.Description,
            planemo.Seed);
    }

    private static double RarityPayoutFactor(PlanemoRarity rarity) => rarity switch
    {
        PlanemoRarity.Legendary => 2.4,
        PlanemoRarity.Rare => 1.55,
        _ => 1.0,
    };

    private static string ContractTitle(PlanemoContractKind kind) => kind switch
    {
        PlanemoContractKind.CargoRecovery => "Вывоз груза",
        PlanemoContractKind.Survey => "Научная съёмка",
        PlanemoContractKind.RelicHunt => "Охота за артефактом",
        _ => "Проверка маяка",
    };

    private static string ContractDescription(PlanemoContractKind kind, PlanemoInstance planemo) => kind switch
    {
        PlanemoContractKind.CargoRecovery =>
            "Забрать груз с " + planemo.Name + " и доставить заказчику: никто не спрашивает, чей он.",
        PlanemoContractKind.Survey =>
            "Снять профиль " + planemo.Name + " и передать данные в лабораторию, не вдаваясь в детали.",
        PlanemoContractKind.RelicHunt =>
            "Найти на " + planemo.Name + " артефакт и не открывать его по дороге. Особенно по дороге.",
        _ => "Дойти до " + planemo.Name + " и подтвердить, что маяк мёртв. Или что он притворяется.",
    };

    private static Vector3D DirectionFrom(double latitudeDeg, double longitudeDeg)
    {
        // Формула совпадает с LandingSiteGenerator: широта/долгота → единичное направление.
        double latitude = latitudeDeg * (Math.PI / 180.0);
        double longitude = longitudeDeg * (Math.PI / 180.0);
        double cosLatitude = Math.Cos(latitude);
        return new Vector3D(
            cosLatitude * Math.Cos(longitude),
            cosLatitude * Math.Sin(longitude),
            Math.Sin(latitude));
    }
}