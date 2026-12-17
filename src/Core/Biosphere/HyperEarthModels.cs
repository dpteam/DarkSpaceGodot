using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Biosphere;

/// <summary>Массовый профиль планеты: радиус, масса, гравитация и класс (гиперземля/суперземля/гигант).</summary>
public sealed record PlanetMassProfile
{
    /// <summary>Тип планеты (биом).</summary>
    public PlanetType Biome { get; init; } = PlanetType.Rocky;

    /// <summary>Класс массы планеты.</summary>
    public PlanetMassClass MassClass { get; init; } = PlanetMassClass.Terrestrial;

    /// <summary>Радиус планеты, км.</summary>
    public double RadiusKm { get; init; }

    /// <summary>Масса в массах Земли.</summary>
    public double MassEarth { get; init; }

    /// <summary>Гравитация поверхности в земных g.</summary>
    public double GravityG { get; init; } = 1.0;

    /// <summary>Есть ли твёрдая поверхность (ложь для газовых/ледяных гигантов).</summary>
    public bool HasSolidSurface { get; init; } = true;

    /// <summary>Является ли планета суперземлёй (включая гиперземлю).</summary>
    public bool IsSuperEarth => MassClass is PlanetMassClass.SuperEarth or PlanetMassClass.HyperEarth;

    /// <summary>Является ли планета гиперземлёй.</summary>
    public bool IsHyperEarth => MassClass == PlanetMassClass.HyperEarth;

    /// <summary>Гравитационный стресс 0..1 (0 при 1g, 1 при 3g и выше).</summary>
    public double GravityStress01
    {
        get
        {
            double gravity = double.IsFinite(GravityG) ? GravityG : 1.0;
            return Math.Clamp((gravity - 1.0) / 2.0, 0.0, 1.0);
        }
    }

    /// <summary>Русское название класса.</summary>
    public string ClassTitle => MassClass switch
    {
        PlanetMassClass.SubTerrestrial => "малая планета",
        PlanetMassClass.Terrestrial => "планета земного класса",
        PlanetMassClass.SuperEarth => "суперземля",
        PlanetMassClass.HyperEarth => "гиперземля",
        PlanetMassClass.IceGiant => "ледяной гигант",
        PlanetMassClass.GasGiant => "газовый гигант",
        _ => "неизвестный класс",
    };

    /// <summary>Краткое описание для карты/сканера.</summary>
    public string Description
        => $"{ClassTitle}: R={RadiusKm.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} км, "
            + $"M={MassEarth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} M⊕, "
            + $"g={GravityG.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} g";
}

/// <summary>Правила и риски гиперземли (масштаб флоры/фауны, ярусы, риск падения).</summary>
public sealed record HyperEarthRules
{
    /// <summary>Применимы ли правила (планета — гиперземля).</summary>
    public bool Applies { get; init; }

    /// <summary>Множитель высоты гипердеревьев.</summary>
    public double HyperTreeHeightMultiplier { get; init; } = 1.0;

    /// <summary>Множитель размеров гигантской фауны.</summary>
    public double FaunaSizeMultiplier { get; init; } = 1.0;

    /// <summary>Максимум ярусов гипердерева.</summary>
    public int MaxTiers { get; init; }

    /// <summary>Максимум полостей/пещер в стволе.</summary>
    public int MaxCavitiesPerTree { get; init; }

    /// <summary>Множитель риска падения/травмы.</summary>
    public double FallRiskMultiplier { get; init; } = 1.0;

    /// <summary>Множитель расхода выносливости.</summary>
    public double StaminaDrainMultiplier { get; init; } = 1.0;

    /// <summary>Уровень риска гиперземли.</summary>
    public HyperEarthRiskLevel RiskLevel { get; init; }

    /// <summary>Давление гигантской фауны на поселения (0..1).</summary>
    public double SettlementPressure01 { get; init; }

    /// <summary>Краткое русское описание правил.</summary>
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Определение вида гипердерева.</summary>
/// <param name="Id">Стабильный ASCII-идентификатор.</param>
/// <param name="NameRu">Русское название.</param>
/// <param name="Weight">Вес выбора.</param>
/// <param name="PreferredBiomes">Предпочитаемые биомы.</param>
/// <param name="HeightMinMeters">Минимальная базовая высота (при 1g), м.</param>
/// <param name="HeightMaxMeters">Максимальная базовая высота (при 1g), м.</param>
/// <param name="TrunkDiameterMinMeters">Минимальный диаметр ствола, м.</param>
/// <param name="TrunkDiameterMaxMeters">Максимальный диаметр ствола, м.</param>
/// <param name="CrownRadiusMinMeters">Минимальный радиус кроны, м.</param>
/// <param name="CrownRadiusMaxMeters">Максимальный радиус кроны, м.</param>
/// <param name="MinTiers">Минимум ярусов.</param>
/// <param name="MaxTiers">Максимум ярусов.</param>
/// <param name="PlatformRadiusFactor">Доля радиуса кроны для платформ.</param>
/// <param name="UniqueResources">Уникальные ресурсы вида.</param>
/// <param name="SymbiontFaunaIds">Виды фауны-симбионтов.</param>
/// <param name="EpiphyteSpeciesIds">Виды эпифитов-симбионтов.</param>
/// <param name="SoundId">Профиль звука.</param>
/// <param name="ScentId">Профиль запаха.</param>
/// <param name="Description">Краткое описание.</param>
public sealed record HyperTreeSpeciesDefinition(
    string Id,
    string NameRu,
    int Weight,
    PlanetType[] PreferredBiomes,
    double HeightMinMeters,
    double HeightMaxMeters,
    double TrunkDiameterMinMeters,
    double TrunkDiameterMaxMeters,
    double CrownRadiusMinMeters,
    double CrownRadiusMaxMeters,
    int MinTiers,
    int MaxTiers,
    double PlatformRadiusFactor,
    string[] UniqueResources,
    string[] SymbiontFaunaIds,
    string[] EpiphyteSpeciesIds,
    string SoundId,
    string ScentId,
    string Description);

/// <summary>Ярус/платформа гипердерева.</summary>
public sealed record HyperTreeTier
{
    /// <summary>Номер яруса (снизу вверх).</summary>
    public int Index { get; init; }

    /// <summary>Тип яруса.</summary>
    public HyperTreeTierKind Kind { get; init; }

    /// <summary>Нижняя граница яруса, м.</summary>
    public double BaseHeightMeters { get; init; }

    /// <summary>Верхняя граница яруса, м.</summary>
    public double TopHeightMeters { get; init; }

    /// <summary>Радиус платформы/кроны яруса, м.</summary>
    public double PlatformRadiusMeters { get; init; }

    /// <summary>Покрытие кроной (0..1).</summary>
    public double CanopyCover01 { get; init; }

    /// <summary>Можно ли использовать как ходовую платформу.</summary>
    public bool IsWalkablePlatform { get; init; }

    /// <summary>Микробиом/экология яруса.</summary>
    public string MicroBiome { get; init; } = string.Empty;

    /// <summary>Ресурс яруса.</summary>
    public string ResourceId { get; init; } = string.Empty;

    /// <summary>Описание яруса.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>Пещера/полость в стволе гипердерева.</summary>
public sealed record HyperTreeCavity
{
    /// <summary>Идентификатор полости.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Тип полости.</summary>
    public HyperTreeCavityKind Kind { get; init; }

    /// <summary>Высота центра полости, м.</summary>
    public double HeightMeters { get; init; }

    /// <summary>Радиус полости, м.</summary>
    public double RadiusMeters { get; init; }

    /// <summary>Глубина/протяжённость внутрь ствола, м.</summary>
    public double DepthMeters { get; init; }

    /// <summary>Годится ли как укрытие.</summary>
    public bool IsShelter { get; init; }

    /// <summary>Есть ли вода/ цистерна.</summary>
    public bool HasWater { get; init; }

    /// <summary>Ресурс полости.</summary>
    public string ResourceId { get; init; } = string.Empty;

    /// <summary>Обитатель-симбионт (пусто, если нет).</summary>
    public string OccupantFaunaId { get; init; } = string.Empty;

    /// <summary>Опасность полости (0..1).</summary>
    public double Hazard01 { get; init; }

    /// <summary>Описание полости.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>Симбиотические связи гипердерева.</summary>
public sealed record HyperTreeSymbiosis
{
    /// <summary>Виды фауны-партнёров.</summary>
    public IReadOnlyList<string> PartnerFaunaIds { get; init; } = Array.Empty<string>();

    /// <summary>Виды эпифитов/растений-партнёров.</summary>
    public IReadOnlyList<string> EpiphyteSpeciesIds { get; init; } = Array.Empty<string>();

    /// <summary>Вид гриба-партнёра.</summary>
    public string FungalPartnerId { get; init; } = string.Empty;

    /// <summary>Опыление (0..1).</summary>
    public double PollinationService01 { get; init; }

    /// <summary>Распространение семян (0..1).</summary>
    public double SeedDispersal01 { get; init; }

    /// <summary>Обогащение почвы (0..1).</summary>
    public double SoilEnrichment01 { get; init; }

    /// <summary>Укрытие для фауны (0..1).</summary>
    public double ShelterForFauna01 { get; init; }

    /// <summary>Краткое описание симбиоза.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>Экземпляр гипердерева с ярусами, платформами, пещерами и симбиозом.</summary>
public sealed record HyperTreeInstance
{
    /// <summary>Идентификатор экземпляра.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Идентификатор вида.</summary>
    public string SpeciesId { get; init; } = string.Empty;

    /// <summary>Имя дерева.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Координата X, м.</summary>
    public double X { get; init; }

    /// <summary>Координата Z, м.</summary>
    public double Z { get; init; }

    /// <summary>Высота, м.</summary>
    public double HeightMeters { get; init; }

    /// <summary>Диаметр ствола, м.</summary>
    public double TrunkDiameterMeters { get; init; }

    /// <summary>Радиус кроны, м.</summary>
    public double CrownRadiusMeters { get; init; }

    /// <summary>Радиус коллизии ствола, м.</summary>
    public double CollisionRadiusMeters { get; init; }

    /// <summary>Радиус корневых контрфорсов, м.</summary>
    public double RootSpreadMeters { get; init; }

    /// <summary>Радиус тени, м.</summary>
    public double ShadowRadiusMeters { get; init; }

    /// <summary>Ярусы/платформы.</summary>
    public IReadOnlyList<HyperTreeTier> Tiers { get; init; } = Array.Empty<HyperTreeTier>();

    /// <summary>Пещеры/полости в стволе.</summary>
    public IReadOnlyList<HyperTreeCavity> Cavities { get; init; } = Array.Empty<HyperTreeCavity>();

    /// <summary>Симбиоз.</summary>
    public HyperTreeSymbiosis Symbiosis { get; init; } = new();

    /// <summary>Уникальные ресурсы дерева.</summary>
    public IReadOnlyList<string> UniqueResources { get; init; } = Array.Empty<string>();

    /// <summary>Идентификатор экосистемы/рощи.</summary>
    public string EcosystemId { get; init; } = string.Empty;

    /// <summary>Радиус влияния на поселения, м.</summary>
    public double SettlementInfluenceRadiusMeters { get; init; }

    /// <summary>Может ли поддерживать поселение/платформу.</summary>
    public bool CanSupportSettlement { get; init; }

    /// <summary>Влияние на биом (0..1).</summary>
    public double BiomeImpact01 { get; init; }

    /// <summary>Звуковой профиль.</summary>
    public string SoundId { get; init; } = string.Empty;

    /// <summary>Профиль запаха.</summary>
    public string ScentId { get; init; } = string.Empty;

    /// <summary>Сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Число ярусов.</summary>
    public int TierCount => Tiers.Count;

    /// <summary>Число пещер/полостей.</summary>
    public int CavityCount => Cavities.Count;

    /// <summary>Число ходовых платформ.</summary>
    public int PlatformCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Tiers.Count; i++)
            {
                if (Tiers[i].IsWalkablePlatform)
                {
                    count++;
                }
            }

            return count;
        }
    }
}

/// <summary>Результат генерации гипердеревьев планеты.</summary>
public sealed record HyperTreeGrove
{
    /// <summary>Массовый профиль планеты.</summary>
    public PlanetMassProfile Profile { get; init; } = new();

    /// <summary>Правила гиперземли.</summary>
    public HyperEarthRules Rules { get; init; } = new();

    /// <summary>Гипердеревья.</summary>
    public IReadOnlyList<HyperTreeInstance> Trees { get; init; } = Array.Empty<HyperTreeInstance>();

    /// <summary>Бюджет отрисовки/стриминга (High по умолчанию; см. <see cref="HyperEarthBudgetCatalog"/>).</summary>
    public HyperEarthBudget Budget { get; init; } = new(FloraQualityTier.High, 0, 0, false, 0, 0, false, 0, 0, 0);

    /// <summary>Есть ли гипердеревья.</summary>
    public bool IsHyperEarth => Profile.IsHyperEarth && Trees.Count > 0;

    /// <summary>Суммарное число ярусов.</summary>
    public int TotalTiers
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Trees.Count; i++)
            {
                total += Trees[i].TierCount;
            }

            return total;
        }
    }

    /// <summary>Суммарное число пещер.</summary>
    public int TotalCavities
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Trees.Count; i++)
            {
                total += Trees[i].CavityCount;
            }

            return total;
        }
    }

    /// <summary>Суммарное число ходовых платформ.</summary>
    public int TotalPlatforms
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Trees.Count; i++)
            {
                total += Trees[i].PlatformCount;
            }

            return total;
        }
    }

    /// <summary>Максимальная высота гипердерева, м.</summary>
    public double MaxHeightMeters
    {
        get
        {
            double max = 0.0;
            for (int i = 0; i < Trees.Count; i++)
            {
                if (Trees[i].HeightMeters > max)
                {
                    max = Trees[i].HeightMeters;
                }
            }

            return max;
        }
    }

    /// <summary>Уникальные ресурсы всех гипердеревьев (без дубликатов, в порядке появления).</summary>
    public IReadOnlyList<string> UniqueResources
    {
        get
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<string>();
            for (int i = 0; i < Trees.Count; i++)
            {
                for (int r = 0; r < Trees[i].UniqueResources.Count; r++)
                {
                    string resource = Trees[i].UniqueResources[r];
                    if (seen.Add(resource))
                    {
                        list.Add(resource);
                    }
                }
            }

            return list;
        }
    }
}

/// <summary>Бюджет отрисовки/стриминга гиперэкосистемы для тира качества.</summary>
/// <param name="Tier">Тир качества.</param>
/// <param name="MaxTreesRendered">Максимум отрисовываемых гипердеревьев.</param>
/// <param name="MaxTiersRendered">Максимум ярусов на дерево.</param>
/// <param name="RenderCavities">Отрисовывать ли пещеры.</param>
/// <param name="MaxHerdsRendered">Максимум стад фауны.</param>
/// <param name="MaxFaunaIndividualsRendered">Максимум особей фауны.</param>
/// <param name="ShadowsEnabled">Тени включены.</param>
/// <param name="CostPerTree">Стоимость гипердерева.</param>
/// <param name="CostPerHerd">Стоимость стада.</param>
/// <param name="BudgetCostPerFrame">Бюджет стоимости на кадр.</param>
public sealed record HyperEarthBudget(
    FloraQualityTier Tier,
    int MaxTreesRendered,
    int MaxTiersRendered,
    bool RenderCavities,
    int MaxHerdsRendered,
    int MaxFaunaIndividualsRendered,
    bool ShadowsEnabled,
    int CostPerTree,
    int CostPerHerd,
    int BudgetCostPerFrame);

/// <summary>Определение вида гигантской фауны (в духе динозавров).</summary>
/// <param name="Id">Стабильный ASCII-идентификатор.</param>
/// <param name="NameRu">Русское название.</param>
/// <param name="Role">Роль (травоядное/хищник/падальщик).</param>
/// <param name="DietRu">Краткое описание рациона.</param>
/// <param name="Weight">Вес выбора.</param>
/// <param name="PreferredBiomes">Предпочитаемые биомы.</param>
/// <param name="LengthMinMeters">Минимальная длина, м.</param>
/// <param name="LengthMaxMeters">Максимальная длина, м.</param>
/// <param name="HeightMinMeters">Минимальная высота, м.</param>
/// <param name="HeightMaxMeters">Максимальная высота, м.</param>
/// <param name="MassKgMin">Минимальная масса, кг.</param>
/// <param name="MassKgMax">Максимальная масса, кг.</param>
/// <param name="BaseAggression01">Базовая агрессия (0..1).</param>
/// <param name="BaseDanger01">Базовая опасность (0..1).</param>
/// <param name="HerdMin">Минимальный размер стада.</param>
/// <param name="HerdMax">Максимальный размер стада.</param>
/// <param name="HerdBehavior">Поведение стада.</param>
/// <param name="MigrationPattern">Паттерн миграции.</param>
/// <param name="TerritoryRadiusMeters">Радиус территории, м.</param>
/// <param name="PreyIds">Идентификаторы добычи.</param>
/// <param name="GrazingPressure01">Давление выпаса (0..1).</param>
/// <param name="Trampling01">Вытаптывание (0..1).</param>
/// <param name="Predation01">Хищничество (0..1).</param>
/// <param name="SeedDispersal01">Распространение семян (0..1).</param>
/// <param name="SettlementThreat01">Угроза поселениям (0..1).</param>
/// <param name="HuntItemId">Предмет добычи с охоты.</param>
/// <param name="HuntYieldMin">Минимальный выход добычи.</param>
/// <param name="HuntYieldMax">Максимальный выход добычи.</param>
/// <param name="SoundId">Профиль звука.</param>
/// <param name="Description">Описание вида.</param>
public sealed record GiantFaunaDefinition(
    string Id,
    string NameRu,
    GiantFaunaRole Role,
    string DietRu,
    int Weight,
    PlanetType[] PreferredBiomes,
    double LengthMinMeters,
    double LengthMaxMeters,
    double HeightMinMeters,
    double HeightMaxMeters,
    double MassKgMin,
    double MassKgMax,
    double BaseAggression01,
    double BaseDanger01,
    int HerdMin,
    int HerdMax,
    HerdBehavior HerdBehavior,
    MigrationPattern MigrationPattern,
    double TerritoryRadiusMeters,
    string[] PreyIds,
    double GrazingPressure01,
    double Trampling01,
    double Predation01,
    double SeedDispersal01,
    double SettlementThreat01,
    string HuntItemId,
    int HuntYieldMin,
    int HuntYieldMax,
    string SoundId,
    string Description);

/// <summary>Влияние стада/вида на биомы, флору и поселения (0..1).</summary>
public sealed record GiantFaunaImpact
{
    /// <summary>Давление выпаса (0..1).</summary>
    public double GrazingPressure01 { get; init; }

    /// <summary>Вытаптывание (0..1).</summary>
    public double Trampling01 { get; init; }

    /// <summary>Хищничество (0..1).</summary>
    public double Predation01 { get; init; }

    /// <summary>Распространение семян (0..1).</summary>
    public double SeedDispersal01 { get; init; }

    /// <summary>Угроза поселениям (0..1).</summary>
    public double SettlementThreat01 { get; init; }

    /// <summary>Итоговое изменение биома (0..1).</summary>
    public double BiomeModification01 { get; init; }

    /// <summary>Влияет ли на поселения.</summary>
    public bool AffectsSettlements => SettlementThreat01 >= 0.35;

    /// <summary>Привлекательность для охотников/контрактов (0..1).</summary>
    public double AttractsHunters01 { get; init; }

    /// <summary>Краткое русское описание влияния.</summary>
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Точка маршрута миграции гигантской фауны.</summary>
/// <param name="X">Координата X, м.</param>
/// <param name="Z">Координата Z, м.</param>
/// <param name="AtDay">День сезона/цикла, когда стадо в этой точке.</param>
public readonly record struct GiantFaunaWaypoint(double X, double Z, int AtDay);

/// <summary>Экземпляр стада/особи гигантской фауны.</summary>
public sealed record GiantFaunaInstance
{
    /// <summary>Идентификатор экземпляра.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Идентификатор вида.</summary>
    public string SpeciesId { get; init; } = string.Empty;

    /// <summary>Имя стада/особи.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Роль.</summary>
    public GiantFaunaRole Role { get; init; }

    /// <summary>Поведение стада.</summary>
    public HerdBehavior HerdBehavior { get; init; }

    /// <summary>Паттерн миграции.</summary>
    public MigrationPattern MigrationPattern { get; init; }

    /// <summary>Число особей в стаде.</summary>
    public int IndividualCount { get; init; }

    /// <summary>Длина особи, м.</summary>
    public double LengthMeters { get; init; }

    /// <summary>Высота особи, м.</summary>
    public double HeightMeters { get; init; }

    /// <summary>Масса особи, кг.</summary>
    public double MassKg { get; init; }

    /// <summary>Агрессия (0..1).</summary>
    public double Aggression01 { get; init; }

    /// <summary>Опасность (0..1).</summary>
    public double Danger01 { get; init; }

    /// <summary>Центр территории по X, м.</summary>
    public double TerritoryCenterX { get; init; }

    /// <summary>Центр территории по Z, м.</summary>
    public double TerritoryCenterZ { get; init; }

    /// <summary>Радиус территории, м.</summary>
    public double TerritoryRadiusMeters { get; init; }

    /// <summary>Маршрут миграции.</summary>
    public IReadOnlyList<GiantFaunaWaypoint> MigrationPath { get; init; } = Array.Empty<GiantFaunaWaypoint>();

    /// <summary>Период миграции, дней (0 — оседлый).</summary>
    public int MigrationPeriodDays { get; init; }

    /// <summary>Влияние на биомы и поселения.</summary>
    public GiantFaunaImpact Impact { get; init; } = new();

    /// <summary>Идентификаторы добычи хищника.</summary>
    public IReadOnlyList<string> PreyIds { get; init; } = Array.Empty<string>();

    /// <summary>Предмет добычи с охоты.</summary>
    public string HuntItemId { get; init; } = string.Empty;

    /// <summary>Количество предмета с охоты.</summary>
    public int HuntYield { get; init; }

    /// <summary>Звуковой профиль.</summary>
    public string SoundId { get; init; } = string.Empty;

    /// <summary>Сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Мигрирует ли стадо.</summary>
    public bool IsMigratory => MigrationPattern != MigrationPattern.Sedentary && MigrationPath.Count >= 2;

    /// <summary>Опасен ли вид для поселений.</summary>
    public bool IsDangerousToSettlements => Impact.SettlementThreat01 >= 0.45;
}

/// <summary>Совокупность стад гигантской фауны планеты.</summary>
public sealed record GiantFaunaPopulation
{
    /// <summary>Массовый профиль планеты.</summary>
    public PlanetMassProfile Profile { get; init; } = new();

    /// <summary>Правила гиперземли.</summary>
    public HyperEarthRules Rules { get; init; } = new();

    /// <summary>Стада/особи.</summary>
    public IReadOnlyList<GiantFaunaInstance> Herds { get; init; } = Array.Empty<GiantFaunaInstance>();

    /// <summary>Есть ли гигантская фауна.</summary>
    public bool IsHyperEarth => Profile.IsHyperEarth && Herds.Count > 0;

    /// <summary>Суммарное число особей.</summary>
    public int TotalIndividuals
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Herds.Count; i++)
            {
                total += Herds[i].IndividualCount;
            }

            return total;
        }
    }

    /// <summary>Суммарная биомасса, кг.</summary>
    public double TotalBiomassKg
    {
        get
        {
            double total = 0.0;
            for (int i = 0; i < Herds.Count; i++)
            {
                total += Herds[i].MassKg * Herds[i].IndividualCount;
            }

            return total;
        }
    }

    /// <summary>Число стад-травоядных.</summary>
    public int HerbivoreHerds => CountRole(GiantFaunaRole.Herbivore);

    /// <summary>Число стад-хищников.</summary>
    public int PredatorHerds => CountRole(GiantFaunaRole.Predator);

    /// <summary>Число стад-падальщиков.</summary>
    public int ScavengerHerds => CountRole(GiantFaunaRole.Scavenger);

    /// <summary>Есть ли травоядные.</summary>
    public bool HasHerbivores => HerbivoreHerds > 0;

    /// <summary>Есть ли хищники.</summary>
    public bool HasPredators => PredatorHerds > 0;

    /// <summary>Максимальная угроза поселениям (0..1).</summary>
    public double SettlementThreat01
    {
        get
        {
            double max = 0.0;
            for (int i = 0; i < Herds.Count; i++)
            {
                if (Herds[i].Impact.SettlementThreat01 > max)
                {
                    max = Herds[i].Impact.SettlementThreat01;
                }
            }

            return max;
        }
    }

    /// <summary>Уникальные предметы добычи с охоты.</summary>
    public IReadOnlyList<string> HuntItems
    {
        get
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<string>();
            for (int i = 0; i < Herds.Count; i++)
            {
                string item = Herds[i].HuntItemId;
                if (!string.IsNullOrEmpty(item) && seen.Add(item))
                {
                    list.Add(item);
                }
            }

            return list;
        }
    }

    /// <summary>Число стад указанной роли.</summary>
    /// <param name="role">Роль.</param>
    public int CountRole(GiantFaunaRole role)
    {
        int count = 0;
        for (int i = 0; i < Herds.Count; i++)
        {
            if (Herds[i].Role == role)
            {
                count++;
            }
        }

        return count;
    }
}

/// <summary>Сводная гиперэкосистема планеты (деревья + фауна + бюджеты).</summary>
public sealed record HyperEarthEcosystem
{
    /// <summary>Массовый профиль.</summary>
    public PlanetMassProfile Profile { get; init; } = new();

    /// <summary>Правила гиперземли.</summary>
    public HyperEarthRules Rules { get; init; } = new();

    /// <summary>Гипердеревья.</summary>
    public HyperTreeGrove Trees { get; init; } = new();

    /// <summary>Гигантская фауна.</summary>
    public GiantFaunaPopulation Fauna { get; init; } = new();

    /// <summary>Бюджет LowSpec.</summary>
    public HyperEarthBudget LowSpecBudget { get; init; } = new(FloraQualityTier.LowSpec, 0, 0, false, 0, 0, false, 0, 0, 0);

    /// <summary>Бюджет High.</summary>
    public HyperEarthBudget HighBudget { get; init; } = new(FloraQualityTier.High, 0, 0, false, 0, 0, false, 0, 0, 0);

    /// <summary>Применима ли гиперэкосистема.</summary>
    public bool IsHyperEarth => Profile.IsHyperEarth;
}
