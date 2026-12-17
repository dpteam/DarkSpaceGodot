using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Biosphere;

/// <summary>Сохранённая сводка лесного патча (DTO для JSON).</summary>
public sealed class FloraPatchSave
{
    /// <summary>Идентификатор патча.</summary>
    [JsonRequired]
    public string Id { get; set; } = string.Empty;

    /// <summary>Тип патча.</summary>
    [JsonRequired]
    public FloraPatchKind Kind { get; set; }

    /// <summary>Центр по X, м.</summary>
    [JsonRequired]
    public double CenterX { get; set; }

    /// <summary>Центр по Z, м.</summary>
    [JsonRequired]
    public double CenterZ { get; set; }

    /// <summary>Радиус, м.</summary>
    [JsonRequired]
    public double RadiusMeters { get; set; }

    /// <summary>Число деревьев.</summary>
    [JsonRequired]
    public int TreeCount { get; set; }

    /// <summary>Число экземпляров подлеска.</summary>
    [JsonRequired]
    public int UnderstoryCount { get; set; }

    /// <summary>Доминирующий вид (может быть пустым для поляны/тропы).</summary>
    [JsonRequired]
    public string DominantSpeciesId { get; set; } = string.Empty;
}

/// <summary>Сохранённый оазис (DTO для JSON).</summary>
public sealed class OasisSiteSave
{
    /// <summary>Идентификатор.</summary>
    [JsonRequired]
    public string Id { get; set; } = string.Empty;

    /// <summary>Тип оазиса.</summary>
    [JsonRequired]
    public OasisKind Kind { get; set; }

    /// <summary>Имя.</summary>
    [JsonRequired]
    public string Name { get; set; } = string.Empty;

    /// <summary>Координата X, м.</summary>
    [JsonRequired]
    public double X { get; set; }

    /// <summary>Координата Z, м.</summary>
    [JsonRequired]
    public double Z { get; set; }

    /// <summary>Радиус, м.</summary>
    [JsonRequired]
    public double RadiusMeters { get; set; }

    /// <summary>Источник воды.</summary>
    [JsonRequired]
    public OasisWaterSource WaterSource { get; set; }

    /// <summary>Есть ли открытый водоём.</summary>
    [JsonRequired]
    public bool HasOpenWater { get; set; }

    /// <summary>Флаги функций.</summary>
    [JsonRequired]
    public OasisFeature Features { get; set; }

    /// <summary>Ресурсы.</summary>
    [JsonRequired]
    public List<string>? Resources { get; set; } = new();

    /// <summary>События.</summary>
    [JsonRequired]
    public List<OasisEventKind>? Events { get; set; } = new();

    /// <summary>Товары.</summary>
    [JsonRequired]
    public List<string>? TradeGoods { get; set; } = new();

    /// <summary>Контракты.</summary>
    [JsonRequired]
    public List<string>? ContractIds { get; set; } = new();

    /// <summary>Виды флоры.</summary>
    [JsonRequired]
    public List<string>? FloraSpeciesIds { get; set; } = new();

    /// <summary>Притяжение фракций (0..1).</summary>
    [JsonRequired]
    public double FactionAttraction01 { get; set; }

    /// <summary>Притяжение караванов (0..1).</summary>
    [JsonRequired]
    public double CaravanAttraction01 { get; set; }

    /// <summary>Опасность (0..1).</summary>
    [JsonRequired]
    public double Danger01 { get; set; }

    /// <summary>Население.</summary>
    [JsonRequired]
    public int PopulationEstimate { get; set; }

    /// <summary>Радиус посадочной площадки, м.</summary>
    [JsonRequired]
    public double LandingPadRadiusMeters { get; set; }

    /// <summary>Сигнал сканера (0..1).</summary>
    [JsonRequired]
    public double ScannerSignal01 { get; set; }

    /// <summary>Широта, градусы.</summary>
    [JsonRequired]
    public double LatitudeDegrees { get; set; }

    /// <summary>Долгота, градусы.</summary>
    [JsonRequired]
    public double LongitudeDegrees { get; set; }

    /// <summary>Сид.</summary>
    [JsonRequired]
    public ulong Seed { get; set; }
}

/// <summary>Сохранённое гипердерево (DTO для JSON).</summary>
public sealed class HyperTreeSave
{
    /// <summary>Идентификатор.</summary>
    [JsonRequired]
    public string Id { get; set; } = string.Empty;

    /// <summary>Идентификатор вида.</summary>
    [JsonRequired]
    public string SpeciesId { get; set; } = string.Empty;

    /// <summary>Имя.</summary>
    [JsonRequired]
    public string Name { get; set; } = string.Empty;

    /// <summary>Координата X, м.</summary>
    [JsonRequired]
    public double X { get; set; }

    /// <summary>Координата Z, м.</summary>
    [JsonRequired]
    public double Z { get; set; }

    /// <summary>Высота, м.</summary>
    [JsonRequired]
    public double HeightMeters { get; set; }

    /// <summary>Диаметр ствола, м.</summary>
    [JsonRequired]
    public double TrunkDiameterMeters { get; set; }

    /// <summary>Радиус кроны, м.</summary>
    [JsonRequired]
    public double CrownRadiusMeters { get; set; }

    /// <summary>Число ярусов.</summary>
    [JsonRequired]
    public int TierCount { get; set; }

    /// <summary>Число пещер.</summary>
    [JsonRequired]
    public int CavityCount { get; set; }

    /// <summary>Есть ли симбиоз.</summary>
    [JsonRequired]
    public bool IsSymbiotic { get; set; }

    /// <summary>Уникальные ресурсы.</summary>
    [JsonRequired]
    public List<string>? UniqueResources { get; set; } = new();

    /// <summary>Сид.</summary>
    [JsonRequired]
    public ulong Seed { get; set; }
}

/// <summary>Сохранённое стадо гигантской фауны (DTO для JSON).</summary>
public sealed class HyperFaunaSave
{
    /// <summary>Идентификатор.</summary>
    [JsonRequired]
    public string Id { get; set; } = string.Empty;

    /// <summary>Идентификатор вида.</summary>
    [JsonRequired]
    public string SpeciesId { get; set; } = string.Empty;

    /// <summary>Имя.</summary>
    [JsonRequired]
    public string Name { get; set; } = string.Empty;

    /// <summary>Роль.</summary>
    [JsonRequired]
    public GiantFaunaRole Role { get; set; }

    /// <summary>Поведение стада.</summary>
    [JsonRequired]
    public HerdBehavior HerdBehavior { get; set; }

    /// <summary>Паттерн миграции.</summary>
    [JsonRequired]
    public MigrationPattern MigrationPattern { get; set; }

    /// <summary>Размер стада.</summary>
    [JsonRequired]
    public int HerdSize { get; set; }

    /// <summary>Число особей.</summary>
    [JsonRequired]
    public int IndividualCount { get; set; }

    /// <summary>Длина, м.</summary>
    [JsonRequired]
    public double LengthMeters { get; set; }

    /// <summary>Высота, м.</summary>
    [JsonRequired]
    public double HeightMeters { get; set; }

    /// <summary>Масса, кг.</summary>
    [JsonRequired]
    public double MassKg { get; set; }

    /// <summary>Агрессия (0..1).</summary>
    [JsonRequired]
    public double Aggression01 { get; set; }

    /// <summary>Опасность (0..1).</summary>
    [JsonRequired]
    public double Danger01 { get; set; }

    /// <summary>Радиус территории, м.</summary>
    [JsonRequired]
    public double TerritoryRadiusMeters { get; set; }

    /// <summary>Выпас (0..1).</summary>
    [JsonRequired]
    public double GrazingPressure01 { get; set; }

    /// <summary>Вытаптывание (0..1).</summary>
    [JsonRequired]
    public double Trampling01 { get; set; }

    /// <summary>Хищничество (0..1).</summary>
    [JsonRequired]
    public double Predation01 { get; set; }

    /// <summary>Распространение семян (0..1).</summary>
    [JsonRequired]
    public double SeedDispersal01 { get; set; }

    /// <summary>Угроза поселениям (0..1).</summary>
    [JsonRequired]
    public double SettlementThreat01 { get; set; }

    /// <summary>Предмет добычи.</summary>
    [JsonRequired]
    public string HuntItemId { get; set; } = string.Empty;

    /// <summary>Количество добычи.</summary>
    [JsonRequired]
    public int HuntYield { get; set; }

    /// <summary>Сид.</summary>
    [JsonRequired]
    public ulong Seed { get; set; }
}

/// <summary>
/// Сохраняемое состояние биосферы планеты (версия схемы 1): сводка флоры, массовый профиль,
/// оазисы, гипердеревья и гигантская фауна.
/// </summary>
/// <remarks>
/// <para>
/// JSON — camelCase, инвариантная культура, числовые enum, без дат и генераторов случайных чисел.
/// Все поля обязательны ([JsonRequired]); <see cref="FromJson"/> строго проверяет версию, enum,
/// конечность/диапазоны чисел, списки, уникальность идентификаторов и согласованность флагов
/// гиперземли/дюнного мира. <see cref="Clamped"/> мягко чинит внешние данные (клампит числа,
/// отбрасывает битые записи, приводит флаги/списки к согласованному виду) и идемпотентен.
/// </para>
/// </remarks>
public sealed class BiosphereState
{
    /// <summary>Текущая версия схемы сохранения биосферы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимум оазисов в сохранении.</summary>
    public const int MaxOasisSites = 8;

    /// <summary>Максимум лесных патчей в сохранении.</summary>
    public const int MaxFloraPatches = 64;

    /// <summary>Максимум гипердеревьев в сохранении.</summary>
    public const int MaxHyperTrees = 64;

    /// <summary>Максимум стад фауны в сохранении.</summary>
    public const int MaxHyperFauna = 64;

    /// <summary>Максимум счётчиков флоры.</summary>
    public const int MaxFloraCount = 5000;

    /// <summary>Максимум населения оазиса.</summary>
    public const int MaxOasisPopulation = 10_000_000;

    /// <summary>Максимум элементов в строковом списке оазиса/дерева.</summary>
    public const int MaxListItems = 64;

    private const int MaxCoordinateAbs = 100_000;

    private static readonly OasisFeature AllOasisFeatures =
        OasisFeature.Water | OasisFeature.Garden | OasisFeature.Shade | OasisFeature.Trade
        | OasisFeature.Contracts | OasisFeature.Shelter | OasisFeature.Clinic
        | OasisFeature.LandingPad | OasisFeature.FactionHub | OasisFeature.CaravanStop;

    private static readonly string[] KnownDensityClasses = { "barren", "sparse", "woodland", "forest", "dense-forest" };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        NumberHandling = JsonNumberHandling.Strict,
    };

    /// <summary>Версия схемы структуры сохранения.</summary>
    [JsonRequired]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид.</summary>
    [JsonRequired]
    public ulong WorldSeed { get; set; }

    /// <summary>Сид планеты.</summary>
    [JsonRequired]
    public ulong PlanetSeed { get; set; }

    /// <summary>Тип планеты.</summary>
    [JsonRequired]
    public PlanetType PlanetType { get; set; }

    /// <summary>Климатический биом.</summary>
    [JsonRequired]
    public AtmosphereBiome Biome { get; set; }

    /// <summary>Сезон флоры.</summary>
    [JsonRequired]
    public FloraSeason Season { get; set; }

    /// <summary>Плотность флоры (0..1).</summary>
    [JsonRequired]
    public double FloraDensity01 { get; set; }

    /// <summary>Класс плотности (barren/sparse/woodland/forest/dense-forest).</summary>
    [JsonRequired]
    public string FloraDensityClass { get; set; } = "barren";

    /// <summary>Число лесных патчей (равно длине <see cref="FloraPatches"/>).</summary>
    [JsonRequired]
    public int FloraPatchCount { get; set; }

    /// <summary>Число деревьев в регионе.</summary>
    [JsonRequired]
    public int FloraTreeCount { get; set; }

    /// <summary>Число экземпляров подлеска в регионе.</summary>
    [JsonRequired]
    public int FloraUnderstoryCount { get; set; }

    /// <summary>Радиус планеты, км.</summary>
    [JsonRequired]
    public double RadiusKm { get; set; }

    /// <summary>Масса в массах Земли.</summary>
    [JsonRequired]
    public double MassEarth { get; set; }

    /// <summary>Гравитация поверхности в земных g.</summary>
    [JsonRequired]
    public double GravityG { get; set; }

    /// <summary>Является ли планета суперземлёй.</summary>
    [JsonRequired]
    public bool IsSuperEarth { get; set; }

    /// <summary>Является ли планета гиперземлёй.</summary>
    [JsonRequired]
    public bool IsHyperEarth { get; set; }

    /// <summary>Является ли планета дюнной для оазисов.</summary>
    [JsonRequired]
    public bool OasisIsDuneWorld { get; set; }

    /// <summary>Экстремальность условий для оазисов (0..1).</summary>
    [JsonRequired]
    public double OasisExtremity01 { get; set; }

    /// <summary>Пригодность для оазисов (0..1).</summary>
    [JsonRequired]
    public double OasisSuitability01 { get; set; }

    /// <summary>Сводка лесных патчей.</summary>
    [JsonRequired]
    public List<FloraPatchSave>? FloraPatches { get; set; } = new();

    /// <summary>Оазисы планеты.</summary>
    [JsonRequired]
    public List<OasisSiteSave>? OasisSites { get; set; } = new();

    /// <summary>Гипердеревья.</summary>
    [JsonRequired]
    public List<HyperTreeSave>? HyperTrees { get; set; } = new();

    /// <summary>Гигантская фауна.</summary>
    [JsonRequired]
    public List<HyperFaunaSave>? HyperFauna { get; set; } = new();

    /// <summary>Создаёт состояние из сгенерированной биосферы планеты.</summary>
    /// <param name="planet">Сводный результат генерации.</param>
    /// <returns>Состояние для сериализации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static BiosphereState FromPlanet(BiospherePlanet planet)
    {
        ArgumentNullException.ThrowIfNull(planet);
        var patches = new List<FloraPatchSave>();
        for (int i = 0; i < planet.Flora.Patches.Count; i++)
        {
            FloraPatch patch = planet.Flora.Patches[i];
            patches.Add(new FloraPatchSave
            {
                Id = patch.Id,
                Kind = patch.Kind,
                CenterX = patch.CenterX,
                CenterZ = patch.CenterZ,
                RadiusMeters = patch.RadiusMeters,
                TreeCount = patch.TreeCount,
                UnderstoryCount = patch.UnderstoryCount,
                DominantSpeciesId = patch.DominantSpeciesId,
            });
        }

        var sites = new List<OasisSiteSave>();
        for (int i = 0; i < planet.Oases.Sites.Count; i++)
        {
            OasisSite site = planet.Oases.Sites[i];
            sites.Add(new OasisSiteSave
            {
                Id = site.Id,
                Kind = site.Kind,
                Name = site.Name,
                X = site.X,
                Z = site.Z,
                RadiusMeters = site.RadiusMeters,
                WaterSource = site.WaterSource,
                HasOpenWater = site.HasOpenWater,
                Features = site.Features,
                Resources = new List<string>(site.Resources),
                Events = new List<OasisEventKind>(site.Events),
                TradeGoods = new List<string>(site.TradeGoods),
                ContractIds = new List<string>(site.ContractIds),
                FloraSpeciesIds = new List<string>(site.FloraSpeciesIds),
                FactionAttraction01 = site.FactionAttraction01,
                CaravanAttraction01 = site.CaravanAttraction01,
                Danger01 = site.Danger01,
                PopulationEstimate = site.PopulationEstimate,
                LandingPadRadiusMeters = site.LandingPadRadiusMeters,
                ScannerSignal01 = site.ScannerSignal01,
                LatitudeDegrees = site.LatitudeDegrees,
                LongitudeDegrees = site.LongitudeDegrees,
                Seed = site.Seed,
            });
        }

        var hyperTrees = new List<HyperTreeSave>();
        for (int i = 0; i < planet.HyperTrees.Trees.Count; i++)
        {
            HyperTreeInstance tree = planet.HyperTrees.Trees[i];
            hyperTrees.Add(new HyperTreeSave
            {
                Id = tree.Id,
                SpeciesId = tree.SpeciesId,
                Name = tree.Name,
                X = tree.X,
                Z = tree.Z,
                HeightMeters = tree.HeightMeters,
                TrunkDiameterMeters = tree.TrunkDiameterMeters,
                CrownRadiusMeters = tree.CrownRadiusMeters,
                TierCount = tree.TierCount,
                CavityCount = tree.CavityCount,
                IsSymbiotic = tree.Symbiosis.PartnerFaunaIds.Count > 0 || tree.Symbiosis.EpiphyteSpeciesIds.Count > 0,
                UniqueResources = new List<string>(tree.UniqueResources),
                Seed = tree.Seed,
            });
        }

        var hyperFauna = new List<HyperFaunaSave>();
        for (int i = 0; i < planet.GiantFauna.Herds.Count; i++)
        {
            GiantFaunaInstance herd = planet.GiantFauna.Herds[i];
            hyperFauna.Add(new HyperFaunaSave
            {
                Id = herd.Id,
                SpeciesId = herd.SpeciesId,
                Name = herd.Name,
                Role = herd.Role,
                HerdBehavior = herd.HerdBehavior,
                MigrationPattern = herd.MigrationPattern,
                HerdSize = herd.IndividualCount,
                IndividualCount = herd.IndividualCount,
                LengthMeters = herd.LengthMeters,
                HeightMeters = herd.HeightMeters,
                MassKg = herd.MassKg,
                Aggression01 = herd.Aggression01,
                Danger01 = herd.Danger01,
                TerritoryRadiusMeters = herd.TerritoryRadiusMeters,
                GrazingPressure01 = herd.Impact.GrazingPressure01,
                Trampling01 = herd.Impact.Trampling01,
                Predation01 = herd.Impact.Predation01,
                SeedDispersal01 = herd.Impact.SeedDispersal01,
                SettlementThreat01 = herd.Impact.SettlementThreat01,
                HuntItemId = herd.HuntItemId,
                HuntYield = herd.HuntYield,
                Seed = herd.Seed,
            });
        }

        return new BiosphereState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = planet.WorldSeed,
            PlanetSeed = planet.PlanetSeed,
            PlanetType = planet.PlanetType,
            Biome = planet.Biome,
            Season = planet.Flora.Season,
            FloraDensity01 = planet.Flora.Density01,
            FloraDensityClass = FloraGenerator.DensityClassFor(planet.Flora.Density01),
            FloraPatchCount = patches.Count,
            FloraTreeCount = planet.Flora.TreeCount,
            FloraUnderstoryCount = planet.Flora.UnderstoryCount,
            RadiusKm = planet.MassProfile.RadiusKm,
            MassEarth = planet.MassProfile.MassEarth,
            GravityG = planet.MassProfile.GravityG,
            IsSuperEarth = planet.MassProfile.IsSuperEarth,
            IsHyperEarth = planet.MassProfile.IsHyperEarth,
            OasisIsDuneWorld = planet.Oases.IsDuneWorld,
            OasisExtremity01 = planet.Oases.Evaluation.Extremity01,
            OasisSuitability01 = planet.Oases.Evaluation.Suitability01,
            FloraPatches = patches,
            OasisSites = sites,
            HyperTrees = hyperTrees,
            HyperFauna = hyperFauna,
        };
    }

    /// <summary>
    /// Мягко нормализует состояние: чинит enum/числа, отбрасывает битые записи, синхронизирует счётчики
    /// и флаги гиперземли/дюнного мира. Идемпотентно; исходное состояние не изменяется.
    /// </summary>
    /// <returns>Новое корректное состояние.</returns>
    public BiosphereState Clamped()
    {
        PlanetType planetType = Enum.IsDefined(typeof(PlanetType), PlanetType) ? PlanetType : PlanetType.Rocky;
        AtmosphereBiome biome = Enum.IsDefined(typeof(AtmosphereBiome), Biome) ? Biome : AtmosphereBiome.Auto;
        FloraSeason season = Enum.IsDefined(typeof(FloraSeason), Season) ? Season : FloraSeason.Summer;
        double density = ClampFinite(FloraDensity01, 0.0, 1.0, 0.0);
        string densityClass = FloraGenerator.DensityClassFor(density);
        int treeCount = ClampInt(FloraTreeCount, 0, MaxFloraCount, 0);
        int understoryCount = ClampInt(FloraUnderstoryCount, 0, MaxFloraCount, 0);

        List<FloraPatchSave> patches = ClampPatches(FloraPatches);
        double radius = ClampFinite(RadiusKm, 100.0, 200_000.0, 6371.0);
        double mass = ClampFinite(MassEarth, 0.001, 1_000_000.0, 1.0);
        double gravity = ClampFinite(GravityG, 0.05, 50.0, 1.0);

        bool dune = OasisGenerator.IsDuneWorld(planetType);
        double extremity = ClampFinite(OasisExtremity01, 0.0, 1.0, 0.0);
        double suitability = ClampFinite(OasisSuitability01, 0.0, 1.0, 0.0);
        List<OasisSiteSave> sites = dune ? ClampOasisSites(OasisSites) : new List<OasisSiteSave>();

        List<HyperTreeSave> trees = ClampHyperTrees(HyperTrees);
        List<HyperFaunaSave> fauna = ClampHyperFauna(HyperFauna);
        bool hyper = IsHyperEarth
            && trees.Count > 0
            && fauna.Count > 0
            && radius >= HyperEarthClassifier.MinSuperEarthRadiusKm
            && radius < HyperEarthClassifier.MaxSuperEarthRadiusKm
            && mass >= HyperEarthClassifier.MinHyperEarthMassEarth
            && gravity >= HyperEarthClassifier.MinHyperEarthGravityG;
        bool super = hyper
            || (IsSuperEarth && radius >= HyperEarthClassifier.MinSuperEarthRadiusKm && radius < HyperEarthClassifier.MaxSuperEarthRadiusKm);
        if (!hyper)
        {
            trees.Clear();
            fauna.Clear();
        }

        return new BiosphereState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = WorldSeed,
            PlanetSeed = PlanetSeed,
            PlanetType = planetType,
            Biome = biome,
            Season = season,
            FloraDensity01 = density,
            FloraDensityClass = densityClass,
            FloraPatchCount = patches.Count,
            FloraTreeCount = treeCount,
            FloraUnderstoryCount = understoryCount,
            RadiusKm = radius,
            MassEarth = mass,
            GravityG = gravity,
            IsSuperEarth = super,
            IsHyperEarth = hyper,
            OasisIsDuneWorld = dune,
            OasisExtremity01 = extremity,
            OasisSuitability01 = suitability,
            FloraPatches = patches,
            OasisSites = sites,
            HyperTrees = trees,
            HyperFauna = fauna,
        };
    }

    /// <summary>Сериализует состояние в детерминированный JSON (camelCase, инвариантная культура).</summary>
    /// <param name="state">Состояние.</param>
    /// <returns>JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(BiosphereState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Десериализует и строго проверяет состояние из JSON.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Восстановленное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="BiosphereException">Если JSON пуст, повреждён, неполон или содержит некорректные данные.</exception>
    public static BiosphereState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new BiosphereException(BiosphereErrorCode.EmptyJson, "Пустой JSON сохранения биосферы.", "json");
        }

        BiosphereState? state;
        try
        {
            state = JsonSerializer.Deserialize<BiosphereState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new BiosphereException(BiosphereErrorCode.CorruptedJson, "Повреждённый JSON сохранения биосферы.", "json", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new BiosphereException(BiosphereErrorCode.CorruptedJson, "Неподдерживаемый формат JSON сохранения биосферы.", "json", ex);
        }

        if (state is null)
        {
            throw new BiosphereException(BiosphereErrorCode.CorruptedJson, "JSON не содержит состояния биосферы.", "json");
        }

        Validate(state);
        return state;
    }

    /// <summary>Пытается разобрать и проверить JSON состояния без выбрасывания исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <param name="error">Типизированная ошибка или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON корректен.</returns>
    public static bool TryFromJson(string? json, out BiosphereState? state, out BiosphereException? error)
    {
        state = null;
        error = null;
        if (json is null)
        {
            error = new BiosphereException(BiosphereErrorCode.EmptyJson, "JSON сохранения биосферы равен null.", "json");
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (BiosphereException ex)
        {
            error = ex;
            return false;
        }
    }

    private static void Validate(BiosphereState state)
    {
        if (state.SchemaVersion != CurrentSchemaVersion)
        {
            throw new BiosphereException(
                BiosphereErrorCode.UnsupportedVersion,
                $"Неподдерживаемая версия схемы сохранения биосферы: {state.SchemaVersion}.",
                "schemaVersion");
        }

        RequireEnum(state.PlanetType, BiosphereErrorCode.UnknownPlanetType, "planetType");
        RequireEnum(state.Biome, BiosphereErrorCode.UnknownBiome, "biome");
        RequireEnum(state.Season, BiosphereErrorCode.UnknownSeason, "season");

        RequireFinite(state.FloraDensity01, "floraDensity01");
        RequireRange(state.FloraDensity01, 0.0, 1.0, "floraDensity01");
        if (string.IsNullOrWhiteSpace(state.FloraDensityClass) || Array.IndexOf(KnownDensityClasses, state.FloraDensityClass) < 0)
        {
            throw new BiosphereException(BiosphereErrorCode.UnknownLabel, "Неизвестный класс плотности флоры.", "floraDensityClass");
        }

        RequireCount(state.FloraTreeCount, MaxFloraCount, "floraTreeCount");
        RequireCount(state.FloraUnderstoryCount, MaxFloraCount, "floraUnderstoryCount");

        if (state.FloraPatches is null)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidList, "Список лесных патчей отсутствует.", "floraPatches");
        }

        if (state.FloraPatches.Count > MaxFloraPatches)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Слишком много лесных патчей.", "floraPatches");
        }

        if (state.FloraPatchCount != state.FloraPatches.Count)
        {
            throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Число патчей не совпадает со списком.", "floraPatchCount");
        }

        RequireCount(state.FloraPatchCount, MaxFloraPatches, "floraPatchCount");
        ValidatePatches(state.FloraPatches);

        RequireFinite(state.RadiusKm, "radiusKm");
        RequireRange(state.RadiusKm, 100.0, 200_000.0, "radiusKm");
        RequireFinite(state.MassEarth, "massEarth");
        RequireRange(state.MassEarth, 0.001, 1_000_000.0, "massEarth");
        RequireFinite(state.GravityG, "gravityG");
        RequireRange(state.GravityG, 0.05, 50.0, "gravityG");

        if (state.IsHyperEarth)
        {
            if (!state.IsSuperEarth)
            {
                throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Гиперземля должна быть суперземлёй.", "isSuperEarth");
            }

            if (state.RadiusKm < HyperEarthClassifier.MinSuperEarthRadiusKm || state.RadiusKm >= HyperEarthClassifier.MaxSuperEarthRadiusKm
                || state.MassEarth < HyperEarthClassifier.MinHyperEarthMassEarth || state.GravityG < HyperEarthClassifier.MinHyperEarthGravityG)
            {
                throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Параметры не соответствуют классу гиперземли.", "isHyperEarth");
            }
        }

        if (state.IsSuperEarth && (state.RadiusKm < HyperEarthClassifier.MinSuperEarthRadiusKm || state.RadiusKm >= HyperEarthClassifier.MaxSuperEarthRadiusKm))
        {
            throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Радиус не соответствует классу суперземли.", "isSuperEarth");
        }

        if (state.HyperTrees is null || state.HyperFauna is null)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidList, "Списки гиперэкосистемы отсутствуют.", "hyperTrees");
        }

        if (state.HyperTrees.Count > MaxHyperTrees || state.HyperFauna.Count > MaxHyperFauna)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Слишком много записей гиперэкосистемы.", "hyperTrees");
        }

        if (!state.IsHyperEarth && (state.HyperTrees.Count > 0 || state.HyperFauna.Count > 0))
        {
            throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Гипердеревья/фауна допустимы только на гиперземле.", "hyperTrees");
        }

        if (state.IsHyperEarth && (state.HyperTrees.Count == 0 || state.HyperFauna.Count == 0))
        {
            throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Гиперземля должна иметь гипердеревья и гигантскую фауну.", "hyperTrees");
        }

        ValidateHyperTrees(state.HyperTrees);
        ValidateHyperFauna(state.HyperFauna);

        RequireFinite(state.OasisExtremity01, "oasisExtremity01");
        RequireRange(state.OasisExtremity01, 0.0, 1.0, "oasisExtremity01");
        RequireFinite(state.OasisSuitability01, "oasisSuitability01");
        RequireRange(state.OasisSuitability01, 0.0, 1.0, "oasisSuitability01");
        bool expectedDune = OasisGenerator.IsDuneWorld(state.PlanetType);
        if (state.OasisIsDuneWorld != expectedDune)
        {
            throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Флаг дюнного мира не соответствует типу планеты.", "oasisIsDuneWorld");
        }

        if (state.OasisSites is null)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidList, "Список оазисов отсутствует.", "oasisSites");
        }

        if (state.OasisSites.Count > MaxOasisSites)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Слишком много оазисов.", "oasisSites");
        }

        if (!expectedDune && state.OasisSites.Count > 0)
        {
            throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Оазисы допустимы только на дюнной планете.", "oasisSites");
        }

        ValidateOasisSites(state.OasisSites);
    }

    private static void ValidatePatches(List<FloraPatchSave> patches)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < patches.Count; i++)
        {
            FloraPatchSave? item = patches[i];
            if (item is null)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidList, "Нулевая запись патча.", "floraPatches");
            }

            RequireNonEmptyString(item.Id, "floraPatches");
            if (!ids.Add(item.Id))
            {
                throw new BiosphereException(BiosphereErrorCode.DuplicateId, $"Дублирующийся идентификатор патча: {item.Id}.", "floraPatches");
            }

            RequireEnum(item.Kind, BiosphereErrorCode.UnknownFloraValue, "floraPatches");
            RequireFinite(item.CenterX, "centerX");
            RequireFinite(item.CenterZ, "centerZ");
            RequireRange(item.CenterX, -MaxCoordinateAbs, MaxCoordinateAbs, "centerX");
            RequireRange(item.CenterZ, -MaxCoordinateAbs, MaxCoordinateAbs, "centerZ");
            RequireFinite(item.RadiusMeters, "radiusMeters");
            RequireRange(item.RadiusMeters, 1.0, 2000.0, "radiusMeters");
            RequireCount(item.TreeCount, 10_000, "treeCount");
            RequireCount(item.UnderstoryCount, 10_000, "understoryCount");
            if (item.DominantSpeciesId is null)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidList, "Пустой доминирующий вид патча.", "floraPatches");
            }

            if (item.DominantSpeciesId.Length > 0 && FloraCatalog.Find(item.DominantSpeciesId) is null)
            {
                throw new BiosphereException(BiosphereErrorCode.UnknownFloraValue, $"Неизвестный вид флоры: {item.DominantSpeciesId}.", "floraPatches");
            }
        }
    }

    private static void ValidateOasisSites(List<OasisSiteSave> sites)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < sites.Count; i++)
        {
            OasisSiteSave? site = sites[i];
            if (site is null)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidList, "Нулевая запись оазиса.", "oasisSites");
            }

            RequireNonEmptyString(site.Id, "oasisSites");
            if (!ids.Add(site.Id))
            {
                throw new BiosphereException(BiosphereErrorCode.DuplicateId, $"Дублирующийся идентификатор оазиса: {site.Id}.", "oasisSites");
            }

            RequireEnum(site.Kind, BiosphereErrorCode.UnknownOasisValue, "oasisSites");
            RequireNonEmptyString(site.Name, "oasisSites");
            RequireFinite(site.X, "x");
            RequireFinite(site.Z, "z");
            RequireRange(site.X, -MaxCoordinateAbs, MaxCoordinateAbs, "x");
            RequireRange(site.Z, -MaxCoordinateAbs, MaxCoordinateAbs, "z");
            RequireFinite(site.RadiusMeters, "radiusMeters");
            RequireRange(site.RadiusMeters, 1.0, 2000.0, "radiusMeters");
            RequireEnum(site.WaterSource, BiosphereErrorCode.UnknownOasisValue, "oasisSites");
            if ((site.Features & ~AllOasisFeatures) != 0)
            {
                throw new BiosphereException(BiosphereErrorCode.UnknownOasisValue, "Неизвестные флаги функций оазиса.", "features");
            }

            if (site.Kind == OasisKind.Natural)
            {
                if (!site.HasOpenWater)
                {
                    throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Природный оазис должен иметь открытый водоём.", "hasOpenWater");
                }

                if (site.LandingPadRadiusMeters != 0.0 || (site.Features & OasisFeature.LandingPad) != 0)
                {
                    throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Природный оазис не имеет посадочной площадки.", "landingPadRadiusMeters");
                }
            }
            else
            {
                if ((site.Features & OasisFeature.Water) == 0)
                {
                    throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Купольный оазис должен иметь воду.", "features");
                }

                RequireFinite(site.LandingPadRadiusMeters, "landingPadRadiusMeters");
                if (site.LandingPadRadiusMeters <= 0.0)
                {
                    throw new BiosphereException(BiosphereErrorCode.InconsistentState, "Купольный оазис должен иметь посадочную площадку.", "landingPadRadiusMeters");
                }
            }

            RequireFinite(site.LandingPadRadiusMeters, "landingPadRadiusMeters");
            RequireRange(site.LandingPadRadiusMeters, 0.0, 200.0, "landingPadRadiusMeters");
            ValidateStringList(site.Resources, "resources", allowEmpty: true);
            ValidateStringList(site.TradeGoods, "tradeGoods", allowEmpty: true);
            ValidateStringList(site.ContractIds, "contractIds", allowEmpty: true);
            ValidateStringList(site.FloraSpeciesIds, "floraSpeciesIds", allowEmpty: true);
            if (site.Events is null)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidList, "Список событий оазиса отсутствует.", "events");
            }

            if (site.Events.Count > MaxListItems)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Слишком много событий оазиса.", "events");
            }

            for (int e = 0; e < site.Events.Count; e++)
            {
                RequireEnum(site.Events[e], BiosphereErrorCode.UnknownOasisValue, "events");
            }

            RequireFinite(site.FactionAttraction01, "factionAttraction01");
            RequireRange(site.FactionAttraction01, 0.0, 1.0, "factionAttraction01");
            RequireFinite(site.CaravanAttraction01, "caravanAttraction01");
            RequireRange(site.CaravanAttraction01, 0.0, 1.0, "caravanAttraction01");
            RequireFinite(site.Danger01, "danger01");
            RequireRange(site.Danger01, 0.0, 1.0, "danger01");
            if (site.PopulationEstimate < 0 || site.PopulationEstimate > MaxOasisPopulation)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Население оазиса вне диапазона.", "populationEstimate");
            }

            RequireFinite(site.ScannerSignal01, "scannerSignal01");
            RequireRange(site.ScannerSignal01, 0.0, 1.0, "scannerSignal01");
            RequireFinite(site.LatitudeDegrees, "latitudeDegrees");
            RequireRange(site.LatitudeDegrees, -90.0, 90.0, "latitudeDegrees");
            RequireFinite(site.LongitudeDegrees, "longitudeDegrees");
            RequireRange(site.LongitudeDegrees, -180.0, 180.0, "longitudeDegrees");
        }
    }

    private static void ValidateHyperTrees(List<HyperTreeSave> trees)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < trees.Count; i++)
        {
            HyperTreeSave? tree = trees[i];
            if (tree is null)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidList, "Нулевая запись гипердерева.", "hyperTrees");
            }

            RequireNonEmptyString(tree.Id, "hyperTrees");
            if (!ids.Add(tree.Id))
            {
                throw new BiosphereException(BiosphereErrorCode.DuplicateId, $"Дублирующийся идентификатор гипердерева: {tree.Id}.", "hyperTrees");
            }

            RequireNonEmptyString(tree.SpeciesId, "hyperTrees");
            if (HyperTreeCatalog.Find(tree.SpeciesId) is null)
            {
                throw new BiosphereException(BiosphereErrorCode.UnknownFloraValue, $"Неизвестный вид гипердерева: {tree.SpeciesId}.", "hyperTrees");
            }

            RequireNonEmptyString(tree.Name, "hyperTrees");
            RequireFinite(tree.X, "x");
            RequireFinite(tree.Z, "z");
            RequireRange(tree.X, -MaxCoordinateAbs, MaxCoordinateAbs, "x");
            RequireRange(tree.Z, -MaxCoordinateAbs, MaxCoordinateAbs, "z");
            RequireFinite(tree.HeightMeters, "heightMeters");
            RequireRange(tree.HeightMeters, 10.0, 1000.0, "heightMeters");
            RequireFinite(tree.TrunkDiameterMeters, "trunkDiameterMeters");
            RequireRange(tree.TrunkDiameterMeters, 0.5, 100.0, "trunkDiameterMeters");
            RequireFinite(tree.CrownRadiusMeters, "crownRadiusMeters");
            RequireRange(tree.CrownRadiusMeters, 2.0, 300.0, "crownRadiusMeters");
            if (tree.TierCount < 1 || tree.TierCount > 16)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Число ярусов гипердерева вне диапазона.", "tierCount");
            }

            if (tree.CavityCount < 0 || tree.CavityCount > 16)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Число пещер гипердерева вне диапазона.", "cavityCount");
            }

            ValidateStringList(tree.UniqueResources, "uniqueResources", allowEmpty: true);
        }
    }

    private static void ValidateHyperFauna(List<HyperFaunaSave> fauna)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < fauna.Count; i++)
        {
            HyperFaunaSave? herd = fauna[i];
            if (herd is null)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidList, "Нулевая запись фауны.", "hyperFauna");
            }

            RequireNonEmptyString(herd.Id, "hyperFauna");
            if (!ids.Add(herd.Id))
            {
                throw new BiosphereException(BiosphereErrorCode.DuplicateId, $"Дублирующийся идентификатор стада: {herd.Id}.", "hyperFauna");
            }

            RequireNonEmptyString(herd.SpeciesId, "hyperFauna");
            if (GiantFaunaCatalog.Find(herd.SpeciesId) is null)
            {
                throw new BiosphereException(BiosphereErrorCode.UnknownFaunaValue, $"Неизвестный вид фауны: {herd.SpeciesId}.", "hyperFauna");
            }

            RequireNonEmptyString(herd.Name, "hyperFauna");
            RequireEnum(herd.Role, BiosphereErrorCode.UnknownFaunaValue, "hyperFauna");
            RequireEnum(herd.HerdBehavior, BiosphereErrorCode.UnknownFaunaValue, "hyperFauna");
            RequireEnum(herd.MigrationPattern, BiosphereErrorCode.UnknownFaunaValue, "hyperFauna");
            if (herd.HerdSize < 1 || herd.HerdSize > 500 || herd.IndividualCount < 1 || herd.IndividualCount > 500)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Размер стада вне диапазона.", "hyperFauna");
            }

            RequireFinite(herd.LengthMeters, "lengthMeters");
            RequireRange(herd.LengthMeters, 0.5, 500.0, "lengthMeters");
            RequireFinite(herd.HeightMeters, "heightMeters");
            RequireRange(herd.HeightMeters, 0.2, 300.0, "heightMeters");
            RequireFinite(herd.MassKg, "massKg");
            RequireRange(herd.MassKg, 1.0, 1.0e9, "massKg");
            RequireFinite(herd.Aggression01, "aggression01");
            RequireRange(herd.Aggression01, 0.0, 1.0, "aggression01");
            RequireFinite(herd.Danger01, "danger01");
            RequireRange(herd.Danger01, 0.0, 1.0, "danger01");
            RequireFinite(herd.TerritoryRadiusMeters, "territoryRadiusMeters");
            RequireRange(herd.TerritoryRadiusMeters, 10.0, 5000.0, "territoryRadiusMeters");
            RequireFinite(herd.GrazingPressure01, "grazingPressure01");
            RequireRange(herd.GrazingPressure01, 0.0, 1.0, "grazingPressure01");
            RequireFinite(herd.Trampling01, "trampling01");
            RequireRange(herd.Trampling01, 0.0, 1.0, "trampling01");
            RequireFinite(herd.Predation01, "predation01");
            RequireRange(herd.Predation01, 0.0, 1.0, "predation01");
            RequireFinite(herd.SeedDispersal01, "seedDispersal01");
            RequireRange(herd.SeedDispersal01, 0.0, 1.0, "seedDispersal01");
            RequireFinite(herd.SettlementThreat01, "settlementThreat01");
            RequireRange(herd.SettlementThreat01, 0.0, 1.0, "settlementThreat01");
            if (herd.HuntItemId is null)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidList, "Пустой предмет добычи.", "huntItemId");
            }

            if (herd.HuntYield < 0 || herd.HuntYield > 1000)
            {
                throw new BiosphereException(BiosphereErrorCode.InvalidRange, "Выход добычи вне диапазона.", "huntYield");
            }

            if (herd.HuntYield > 0 && string.IsNullOrWhiteSpace(herd.HuntItemId))
            {
                throw new BiosphereException(BiosphereErrorCode.InconsistentState, "При положительной добыче нужен предмет.", "huntItemId");
            }
        }
    }

    private static List<FloraPatchSave> ClampPatches(List<FloraPatchSave>? source)
    {
        var result = new List<FloraPatchSave>();
        if (source is null)
        {
            return result;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < source.Count && result.Count < MaxFloraPatches; i++)
        {
            FloraPatchSave? item = source[i];
            if (item is null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id))
            {
                continue;
            }

            if (!Enum.IsDefined(typeof(FloraPatchKind), item.Kind))
            {
                continue;
            }

            string dominant = item.DominantSpeciesId ?? string.Empty;
            if (dominant.Length > 0 && FloraCatalog.Find(dominant) is null)
            {
                dominant = string.Empty;
            }

            result.Add(new FloraPatchSave
            {
                Id = item.Id,
                Kind = item.Kind,
                CenterX = ClampFinite(item.CenterX, -MaxCoordinateAbs, MaxCoordinateAbs, 0.0),
                CenterZ = ClampFinite(item.CenterZ, -MaxCoordinateAbs, MaxCoordinateAbs, 0.0),
                RadiusMeters = ClampFinite(item.RadiusMeters, 1.0, 2000.0, 10.0),
                TreeCount = ClampInt(item.TreeCount, 0, 10_000, 0),
                UnderstoryCount = ClampInt(item.UnderstoryCount, 0, 10_000, 0),
                DominantSpeciesId = dominant,
            });
        }

        return result;
    }

    private static List<OasisSiteSave> ClampOasisSites(List<OasisSiteSave>? source)
    {
        var result = new List<OasisSiteSave>();
        if (source is null)
        {
            return result;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < source.Count && result.Count < MaxOasisSites; i++)
        {
            OasisSiteSave? site = source[i];
            if (site is null || string.IsNullOrWhiteSpace(site.Id) || !ids.Add(site.Id))
            {
                continue;
            }

            OasisKind kind = Enum.IsDefined(typeof(OasisKind), site.Kind) ? site.Kind : OasisKind.Domed;
            OasisWaterSource waterSource = Enum.IsDefined(typeof(OasisWaterSource), site.WaterSource)
                ? site.WaterSource
                : (kind == OasisKind.Domed ? OasisWaterSource.Condenser : OasisWaterSource.Spring);
            string name = string.IsNullOrWhiteSpace(site.Name)
                ? (kind == OasisKind.Domed ? "Купол" : "Оазис")
                : site.Name;
            OasisFeature features = site.Features & AllOasisFeatures;
            double pad = ClampFinite(site.LandingPadRadiusMeters, 0.0, 200.0, kind == OasisKind.Domed ? 9.0 : 0.0);
            bool openWater = site.HasOpenWater;
            if (kind == OasisKind.Natural)
            {
                features &= ~OasisFeature.LandingPad;
                features |= OasisFeature.Water;
                pad = 0.0;
                openWater = true;
            }
            else
            {
                features |= OasisFeature.Water;
                if (pad <= 0.0)
                {
                    pad = 9.0;
                }
            }

            var events = new List<OasisEventKind>();
            if (site.Events is not null)
            {
                for (int e = 0; e < site.Events.Count && events.Count < MaxListItems; e++)
                {
                    if (Enum.IsDefined(typeof(OasisEventKind), site.Events[e]) && !events.Contains(site.Events[e]))
                    {
                        events.Add(site.Events[e]);
                    }
                }
            }

            result.Add(new OasisSiteSave
            {
                Id = site.Id,
                Kind = kind,
                Name = name,
                X = ClampFinite(site.X, -MaxCoordinateAbs, MaxCoordinateAbs, 0.0),
                Z = ClampFinite(site.Z, -MaxCoordinateAbs, MaxCoordinateAbs, 0.0),
                RadiusMeters = ClampFinite(site.RadiusMeters, 1.0, 2000.0, kind == OasisKind.Domed ? 45.0 : 24.0),
                WaterSource = waterSource,
                HasOpenWater = openWater,
                Features = features,
                Resources = ClampStringList(site.Resources),
                Events = events,
                TradeGoods = ClampStringList(site.TradeGoods),
                ContractIds = ClampStringList(site.ContractIds),
                FloraSpeciesIds = ClampStringList(site.FloraSpeciesIds),
                FactionAttraction01 = ClampFinite(site.FactionAttraction01, 0.0, 1.0, kind == OasisKind.Domed ? 0.75 : 0.35),
                CaravanAttraction01 = ClampFinite(site.CaravanAttraction01, 0.0, 1.0, kind == OasisKind.Domed ? 0.8 : 0.6),
                Danger01 = ClampFinite(site.Danger01, 0.0, 1.0, 0.2),
                PopulationEstimate = ClampInt(site.PopulationEstimate, 0, MaxOasisPopulation, 0),
                LandingPadRadiusMeters = Math.Round(pad, 2, MidpointRounding.AwayFromZero),
                ScannerSignal01 = ClampFinite(site.ScannerSignal01, 0.0, 1.0, 0.5),
                LatitudeDegrees = ClampFinite(site.LatitudeDegrees, -90.0, 90.0, 0.0),
                LongitudeDegrees = ClampFinite(site.LongitudeDegrees, -180.0, 180.0, 0.0),
                Seed = site.Seed,
            });
        }

        return result;
    }

    private static List<HyperTreeSave> ClampHyperTrees(List<HyperTreeSave>? source)
    {
        var result = new List<HyperTreeSave>();
        if (source is null)
        {
            return result;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < source.Count && result.Count < MaxHyperTrees; i++)
        {
            HyperTreeSave? tree = source[i];
            if (tree is null || string.IsNullOrWhiteSpace(tree.Id) || !ids.Add(tree.Id))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(tree.SpeciesId) || HyperTreeCatalog.Find(tree.SpeciesId) is null)
            {
                continue;
            }

            HyperTreeSpeciesDefinition definition = HyperTreeCatalog.Get(tree.SpeciesId);
            result.Add(new HyperTreeSave
            {
                Id = tree.Id,
                SpeciesId = tree.SpeciesId,
                Name = string.IsNullOrWhiteSpace(tree.Name) ? definition.NameRu : tree.Name,
                X = ClampFinite(tree.X, -MaxCoordinateAbs, MaxCoordinateAbs, 0.0),
                Z = ClampFinite(tree.Z, -MaxCoordinateAbs, MaxCoordinateAbs, 0.0),
                HeightMeters = ClampFinite(tree.HeightMeters, 10.0, 1000.0, 80.0),
                TrunkDiameterMeters = ClampFinite(tree.TrunkDiameterMeters, 0.5, 100.0, 5.0),
                CrownRadiusMeters = ClampFinite(tree.CrownRadiusMeters, 2.0, 300.0, 18.0),
                TierCount = ClampInt(tree.TierCount, 1, 16, 3),
                CavityCount = ClampInt(tree.CavityCount, 0, 16, 1),
                IsSymbiotic = tree.IsSymbiotic,
                UniqueResources = ClampStringList(tree.UniqueResources),
                Seed = tree.Seed,
            });
        }

        return result;
    }

    private static List<HyperFaunaSave> ClampHyperFauna(List<HyperFaunaSave>? source)
    {
        var result = new List<HyperFaunaSave>();
        if (source is null)
        {
            return result;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < source.Count && result.Count < MaxHyperFauna; i++)
        {
            HyperFaunaSave? herd = source[i];
            if (herd is null || string.IsNullOrWhiteSpace(herd.Id) || !ids.Add(herd.Id))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(herd.SpeciesId) || GiantFaunaCatalog.Find(herd.SpeciesId) is null)
            {
                continue;
            }

            GiantFaunaDefinition definition = GiantFaunaCatalog.Get(herd.SpeciesId);
            GiantFaunaRole role = Enum.IsDefined(typeof(GiantFaunaRole), herd.Role) ? herd.Role : definition.Role;
            HerdBehavior behavior = Enum.IsDefined(typeof(HerdBehavior), herd.HerdBehavior) ? herd.HerdBehavior : definition.HerdBehavior;
            MigrationPattern migration = Enum.IsDefined(typeof(MigrationPattern), herd.MigrationPattern)
                ? herd.MigrationPattern
                : definition.MigrationPattern;
            int herdSize = ClampInt(herd.HerdSize, 1, 500, 1);
            int individualCount = ClampInt(herd.IndividualCount, 1, 500, herdSize);
            string huntItem = herd.HuntItemId ?? string.Empty;
            int huntYield = ClampInt(herd.HuntYield, 0, 1000, 0);
            if (string.IsNullOrWhiteSpace(huntItem))
            {
                huntItem = string.Empty;
                huntYield = 0;
            }

            result.Add(new HyperFaunaSave
            {
                Id = herd.Id,
                SpeciesId = herd.SpeciesId,
                Name = string.IsNullOrWhiteSpace(herd.Name) ? definition.NameRu : herd.Name,
                Role = role,
                HerdBehavior = behavior,
                MigrationPattern = migration,
                HerdSize = herdSize,
                IndividualCount = individualCount,
                LengthMeters = ClampFinite(herd.LengthMeters, 0.5, 500.0, 10.0),
                HeightMeters = ClampFinite(herd.HeightMeters, 0.2, 300.0, 4.0),
                MassKg = ClampFinite(herd.MassKg, 1.0, 1.0e9, 5000.0),
                Aggression01 = ClampFinite(herd.Aggression01, 0.0, 1.0, 0.2),
                Danger01 = ClampFinite(herd.Danger01, 0.0, 1.0, 0.2),
                TerritoryRadiusMeters = ClampFinite(herd.TerritoryRadiusMeters, 10.0, 5000.0, definition.TerritoryRadiusMeters),
                GrazingPressure01 = ClampFinite(herd.GrazingPressure01, 0.0, 1.0, definition.GrazingPressure01),
                Trampling01 = ClampFinite(herd.Trampling01, 0.0, 1.0, definition.Trampling01),
                Predation01 = ClampFinite(herd.Predation01, 0.0, 1.0, definition.Predation01),
                SeedDispersal01 = ClampFinite(herd.SeedDispersal01, 0.0, 1.0, definition.SeedDispersal01),
                SettlementThreat01 = ClampFinite(herd.SettlementThreat01, 0.0, 1.0, definition.SettlementThreat01),
                HuntItemId = huntItem,
                HuntYield = huntYield,
                Seed = herd.Seed,
            });
        }

        return result;
    }

    private static List<string> ClampStringList(List<string>? source)
    {
        var result = new List<string>();
        if (source is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < source.Count && result.Count < MaxListItems; i++)
        {
            string? item = source[i];
            if (!string.IsNullOrWhiteSpace(item) && seen.Add(item))
            {
                result.Add(item);
            }
        }

        return result;
    }

    private static void ValidateStringList(List<string>? list, string field, bool allowEmpty)
    {
        if (list is null)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidList, $"Список {field} отсутствует.", field);
        }

        if (!allowEmpty && list.Count == 0)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidList, $"Список {field} пуст.", field);
        }

        if (list.Count > MaxListItems)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidRange, $"Слишком много элементов в списке {field}.", field);
        }

        for (int i = 0; i < list.Count; i++)
        {
            RequireNonEmptyString(list[i], field);
        }
    }

    private static void RequireNonEmptyString(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidList, $"Пустое строковое значение в поле {field}.", field);
        }
    }

    private static void RequireFinite(double value, string field)
    {
        if (!double.IsFinite(value))
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidNumericValue, $"Нефинитное значение поля {field}.", field);
        }
    }

    private static void RequireRange(double value, double min, double max, string field)
    {
        if (value < min || value > max)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidRange, $"Значение поля {field} вне диапазона [{min}; {max}].", field);
        }
    }

    private static void RequireCount(int value, int max, string field)
    {
        if (value < 0 || value > max)
        {
            throw new BiosphereException(BiosphereErrorCode.InvalidRange, $"Счётчик {field} вне диапазона [0; {max}].", field);
        }
    }

    private static void RequireEnum<T>(T value, BiosphereErrorCode code, string field)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(typeof(T), value))
        {
            throw new BiosphereException(code, $"Неизвестное значение enum в поле {field}.", field);
        }
    }

    private static double ClampFinite(double value, double min, double max, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, min, max) : Math.Clamp(fallback, min, max);

    private static int ClampInt(int value, int min, int max, int fallback)
    {
        _ = fallback;
        return Math.Clamp(value, min, max);
    }
}
