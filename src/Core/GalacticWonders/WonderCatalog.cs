using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Стабильные строковые константы модуля.</summary>
public static class WonderConstants
{
    /// <summary>Идентификатор достижения-маркера «Первооткрыватель».</summary>
    public const string PioneerBadgeId = "pioneer";

    /// <summary>Идентификатор достижения-маркера «Картограф ядра».</summary>
    public const string CoreCartographerBadgeId = "core-cartographer";

    /// <summary>Идентификатор награды-артефакта Архитектора из центра галактики.</summary>
    public const string ArchitectGiftId = "architect-gift";
}

/// <summary>Неизменяемое описание редкого галактического объекта из каталога.</summary>
/// <remarks>
/// Определение не содержит состояния мира и позиции: оно задаёт вид, редкость, шанс появления,
/// диапазон расстояний/радиуса, наблюдаемость, опасность и награду. Позиция и рантайм-флаги
/// задаются отдельно <see cref="WonderInstance"/>.
/// </remarks>
public sealed record WonderDefinition
{
    /// <summary>Стабильный ASCII-идентификатор вида для сейва и сети.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое имя объекта.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Краткое лорное/физическое описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Вид редкого объекта.</summary>
    public WonderKind Kind { get; init; }

    /// <summary>Редкость объекта.</summary>
    public WonderRarity Rarity { get; init; }

    /// <summary>Вес появления в базисных пунктах (относительно других объектов модуля).</summary>
    public int SpawnWeight { get; init; }

    /// <summary>Максимальное число объектов этого вида в одной системе.</summary>
    public int MaxPerSystem { get; init; } = 1;

    /// <summary>Является ли объект фоновым (декорация/антураж, а не основная цель).</summary>
    public bool IsBackground { get; init; }

    /// <summary>Одноразовый ли объект (награда выдаётся только при первом посещении).</summary>
    public bool IsOneTime { get; init; }

    /// <summary>Уникален ли объект для галактики (центр галактики).</summary>
    public bool IsUnique { get; init; }

    /// <summary>Минимальное расстояние от центра системы/точки появления, AU.</summary>
    public double MinDistanceAu { get; init; }

    /// <summary>Максимальное расстояние от центра системы/точки появления, AU.</summary>
    public double MaxDistanceAu { get; init; }

    /// <summary>Минимальный визуальный радиус объекта, AU.</summary>
    public double RadiusMinAu { get; init; }

    /// <summary>Максимальный визуальный радиус объекта, AU.</summary>
    public double RadiusMaxAu { get; init; }

    /// <summary>Базовая видимость 0..1 на минимальной дистанции.</summary>
    public double BaseVisibility { get; init; } = 1.0;

    /// <summary>Масштаб падения видимости с расстоянием, AU (0 — видимость не падает).</summary>
    public double VisibilityFalloffAu { get; init; }

    /// <summary>Требуется ли глубокое сканирование для обнаружения.</summary>
    public bool RequiresDeepScan { get; init; }

    /// <summary>Уровень опасности объекта.</summary>
    public WonderHazardLevel Hazard { get; init; }

    /// <summary>Виды опасностей объекта.</summary>
    public WonderHazardFlags HazardFlags { get; init; }

    /// <summary>Вид награды за первое исследование.</summary>
    public WonderRewardKind RewardKind { get; init; }

    /// <summary>Минимальное количество награды.</summary>
    public int RewardMin { get; init; }

    /// <summary>Максимальное количество награды.</summary>
    public int RewardMax { get; init; }

    /// <summary>Идентификатор предмета награды (пустая строка — без предмета).</summary>
    public string RewardId { get; init; } = string.Empty;

    /// <summary>Связанный идентификатор экзотического объекта (данные, без жёсткой зависимости).</summary>
    public string LinkedExoticId { get; init; } = string.Empty;

    /// <summary>Может ли объект быть концом червоточины.</summary>
    public bool AllowsWormholeLink { get; init; }

    /// <summary>Может ли объект сталкиваться с кораблём (кометы и пояса).</summary>
    public bool CanCollide { get; init; }

    /// <summary>Фоновая ли это декорация без награды.</summary>
    public bool IsScenery => IsBackground && RewardKind == WonderRewardKind.None;

    /// <summary>Видимость объекта на заданной дистанции, 0..1.</summary>
    /// <param name="distanceAu">Расстояние до объекта, AU.</param>
    /// <param name="deepScan">Есть ли у сканера режим глубокого сканирования.</param>
    public double VisibilityAt(double distanceAu, bool deepScan = false)
    {
        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            return 0.0;
        }

        if (RequiresDeepScan && !deepScan)
        {
            return 0.0;
        }

        double baseVisibility = Math.Clamp(BaseVisibility, 0.0, 1.0);
        if (VisibilityFalloffAu <= 0.0)
        {
            return baseVisibility;
        }

        double distance = Math.Max(0.0, distanceAu - MinDistanceAu);
        double falloff = 1.0 / (1.0 + (distance / VisibilityFalloffAu));
        return Math.Clamp(baseVisibility * falloff, 0.0, 1.0);
    }

    /// <summary>Попадает ли объект в радиус сканера и достаточно ли он ярок.</summary>
    /// <param name="distanceAu">Расстояние до объекта, AU.</param>
    /// <param name="scannerRadiusAu">Радиус сканера, AU.</param>
    /// <param name="deepScan">Есть ли режим глубокого сканирования.</param>
    public bool IsObservableAt(double distanceAu, double scannerRadiusAu, bool deepScan = false)
    {
        if (!double.IsFinite(scannerRadiusAu) || scannerRadiusAu <= 0.0 || distanceAu > scannerRadiusAu)
        {
            return false;
        }

        return VisibilityAt(distanceAu, deepScan) > 0.0;
    }
}

/// <summary>Детерминированный каталог редких галактических объектов Phase 0.</summary>
public static class WonderCatalog
{
    /// <summary>Идентификатор чёрной дыры.</summary>
    public const string BlackHoleId = "wonder-black-hole";

    /// <summary>Идентификатор червоточины.</summary>
    public const string WormholeId = "wonder-wormhole";

    /// <summary>Идентификатор протопланетного диска вокруг звезды.</summary>
    public const string ProtostarDiskId = "wonder-protostar-disk";

    /// <summary>Идентификатор протопланетного диска вокруг чёрной дыры.</summary>
    public const string BlackHoleDiskId = "wonder-black-hole-disk";

    /// <summary>Идентификатор центра галактики.</summary>
    public const string GalacticCenterId = "wonder-galactic-center";

    /// <summary>Идентификатор кометы.</summary>
    public const string CometId = "wonder-comet";

    /// <summary>Идентификатор астероидного пояса.</summary>
    public const string AsteroidBeltId = "wonder-asteroid-belt";

    /// <summary>Идентификатор далёкой галактики.</summary>
    public const string DistantGalaxyId = "wonder-distant-galaxy";

    /// <summary>Идентификатор туманности.</summary>
    public const string NebulaId = "wonder-nebula";

    private static readonly IReadOnlyList<WonderDefinition> AllValue = Build();
    private static readonly IReadOnlyDictionary<string, WonderDefinition> ByIdValue = BuildIndex();

    /// <summary>Все определения каталога в стабильном порядке.</summary>
    public static IReadOnlyList<WonderDefinition> All => AllValue;

    /// <summary>Индекс определений по идентификатору (ordinal, только чтение).</summary>
    public static IReadOnlyDictionary<string, WonderDefinition> ById => ByIdValue;

    /// <summary>Число определений в каталоге.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Возвращает вес вида в базисных пунктах.</summary>
    /// <param name="id">Идентификатор вида.</param>
    public static int WeightOf(string id) => Get(id).SpawnWeight;

    /// <summary>Находит определение по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static WonderDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out WonderDefinition? definition) ? definition : null;
    }

    /// <summary>Пытается найти определение по идентификатору.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <param name="definition">Найденное определение или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static bool TryGet(string id, out WonderDefinition? definition)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out definition);
    }

    /// <summary>Возвращает определение по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public static WonderDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!ByIdValue.TryGetValue(id, out WonderDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Редкий объект '{id}' не найден в каталоге.");
        }

        return definition;
    }

    /// <summary>Возвращает первый объект указанного вида (или <see langword="null"/>).</summary>
    /// <param name="kind">Вид объекта.</param>
    public static WonderDefinition? FindByKind(WonderKind kind)
    {
        foreach (WonderDefinition definition in AllValue)
        {
            if (definition.Kind == kind)
            {
                return definition;
            }
        }

        return null;
    }

    private static IReadOnlyDictionary<string, WonderDefinition> BuildIndex()
    {
        var index = new Dictionary<string, WonderDefinition>(AllValue.Count, StringComparer.Ordinal);
        foreach (WonderDefinition definition in AllValue)
        {
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор редкого объекта: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, WonderDefinition>(index);
    }

    private static IReadOnlyList<WonderDefinition> Build()
    {
        var list = new List<WonderDefinition>
        {
            new()
            {
                Id = BlackHoleId,
                Name = "Чёрная дыра",
                Description = "Горизонт событий и приливная зона; без червоточины прыжок опасен для корпуса.",
                Kind = WonderKind.BlackHole,
                Rarity = WonderRarity.Rare,
                SpawnWeight = 240,
                MaxPerSystem = 1,
                MinDistanceAu = 5.0,
                MaxDistanceAu = 60.0,
                RadiusMinAu = 2.0e-7,
                RadiusMaxAu = 2.0e-6,
                BaseVisibility = 0.9,
                VisibilityFalloffAu = 40.0,
                RequiresDeepScan = true,
                Hazard = WonderHazardLevel.Lethal,
                HazardFlags = WonderHazardFlags.Gravity | WonderHazardFlags.Tidal | WonderHazardFlags.Radiation,
                RewardKind = WonderRewardKind.ScienceData,
                RewardMin = 2,
                RewardMax = 5,
                LinkedExoticId = "bh-stellar",
                AllowsWormholeLink = true,
                CanCollide = false,
            },
            new()
            {
                Id = WormholeId,
                Name = "Червоточина",
                Description = "Проход к другой чёрной дыре: перелёт без урона корпусу, но с гравитационным шумом.",
                Kind = WonderKind.Wormhole,
                Rarity = WonderRarity.VeryRare,
                SpawnWeight = 90,
                MaxPerSystem = 1,
                MinDistanceAu = 10.0,
                MaxDistanceAu = 120.0,
                RadiusMinAu = 1.0e-6,
                RadiusMaxAu = 5.0e-5,
                BaseVisibility = 0.75,
                VisibilityFalloffAu = 60.0,
                RequiresDeepScan = true,
                Hazard = WonderHazardLevel.High,
                HazardFlags = WonderHazardFlags.Wormhole | WonderHazardFlags.Gravity,
                RewardKind = WonderRewardKind.None,
                AllowsWormholeLink = true,
                CanCollide = false,
            },
            new()
            {
                Id = ProtostarDiskId,
                Name = "Протопланетный диск",
                Description = "Вращающийся диск газа и пыли вокруг новорождённой звезды; через эпохи станет системой.",
                Kind = WonderKind.ProtoplanetaryDisk,
                Rarity = WonderRarity.Rare,
                SpawnWeight = 150,
                MaxPerSystem = 1,
                MinDistanceAu = 0.5,
                MaxDistanceAu = 8.0,
                RadiusMinAu = 0.5,
                RadiusMaxAu = 4.0,
                BaseVisibility = 0.95,
                VisibilityFalloffAu = 20.0,
                RequiresDeepScan = false,
                Hazard = WonderHazardLevel.Moderate,
                HazardFlags = WonderHazardFlags.Thermal | WonderHazardFlags.Collision,
                RewardKind = WonderRewardKind.ScienceData,
                RewardMin = 1,
                RewardMax = 4,
                CanCollide = true,
            },
            new()
            {
                Id = BlackHoleDiskId,
                Name = "Диск вокруг чёрной дыры",
                Description = "Редкий газовый диск вокруг чёрной дыры: будущая система или вечная ловушка.",
                Kind = WonderKind.ProtoplanetaryDisk,
                Rarity = WonderRarity.VeryRare,
                SpawnWeight = 40,
                MaxPerSystem = 1,
                MinDistanceAu = 2.0,
                MaxDistanceAu = 20.0,
                RadiusMinAu = 0.2,
                RadiusMaxAu = 2.0,
                BaseVisibility = 0.8,
                VisibilityFalloffAu = 30.0,
                RequiresDeepScan = true,
                Hazard = WonderHazardLevel.Critical,
                HazardFlags = WonderHazardFlags.Gravity | WonderHazardFlags.Tidal | WonderHazardFlags.Radiation,
                RewardKind = WonderRewardKind.ScienceData,
                RewardMin = 3,
                RewardMax = 6,
                LinkedExoticId = "bh-massive",
                CanCollide = false,
            },
            new()
            {
                Id = GalacticCenterId,
                Name = "Центр галактики",
                Description = "Особое существо в сердце галактики: один разговор, одна награда и событие «конец игры».",
                Kind = WonderKind.GalacticCenter,
                Rarity = WonderRarity.Unique,
                SpawnWeight = 0,
                MaxPerSystem = 0,
                IsOneTime = true,
                IsUnique = true,
                MinDistanceAu = 0.0,
                MaxDistanceAu = 0.0,
                RadiusMinAu = 0.05,
                RadiusMaxAu = 0.10,
                BaseVisibility = 1.0,
                RequiresDeepScan = false,
                Hazard = WonderHazardLevel.High,
                HazardFlags = WonderHazardFlags.GalacticCore | WonderHazardFlags.Gravity,
                RewardKind = WonderRewardKind.EndGame,
                RewardMin = 1,
                RewardMax = 1,
                RewardId = WonderConstants.ArchitectGiftId,
                CanCollide = false,
            },
            new()
            {
                Id = CometId,
                Name = "Комета",
                Description = "Ледяное тело с хвостом; фоновый объект и источник риска столкновения на орбите.",
                Kind = WonderKind.Comet,
                Rarity = WonderRarity.Common,
                SpawnWeight = 1400,
                MaxPerSystem = 3,
                IsBackground = true,
                MinDistanceAu = 0.5,
                MaxDistanceAu = 14.0,
                RadiusMinAu = 1.0e-6,
                RadiusMaxAu = 4.0e-5,
                BaseVisibility = 1.0,
                VisibilityFalloffAu = 8.0,
                RequiresDeepScan = false,
                Hazard = WonderHazardLevel.Moderate,
                HazardFlags = WonderHazardFlags.Collision,
                RewardKind = WonderRewardKind.ScienceData,
                RewardMin = 1,
                RewardMax = 3,
                CanCollide = true,
            },
            new()
            {
                Id = AsteroidBeltId,
                Name = "Астероидный пояс",
                Description = "Кольцо обломков: навигационная опасность и дешёвый источник минералов.",
                Kind = WonderKind.AsteroidBelt,
                Rarity = WonderRarity.Common,
                SpawnWeight = 1200,
                MaxPerSystem = 1,
                IsBackground = true,
                MinDistanceAu = 1.5,
                MaxDistanceAu = 5.0,
                RadiusMinAu = 0.0,
                RadiusMaxAu = 0.0,
                BaseVisibility = 1.0,
                VisibilityFalloffAu = 25.0,
                RequiresDeepScan = false,
                Hazard = WonderHazardLevel.Low,
                HazardFlags = WonderHazardFlags.Collision,
                RewardKind = WonderRewardKind.ScienceData,
                RewardMin = 1,
                RewardMax = 2,
                CanCollide = true,
            },
            new()
            {
                Id = DistantGalaxyId,
                Name = "Далёкая галактика",
                Description = "Фоновое скопление звёзд за пределами карты: только наблюдение и навигационный ориентир.",
                Kind = WonderKind.DistantGalaxy,
                Rarity = WonderRarity.Uncommon,
                SpawnWeight = 700,
                MaxPerSystem = 1,
                IsBackground = true,
                MinDistanceAu = 8_000.0,
                MaxDistanceAu = 60_000.0,
                RadiusMinAu = 200.0,
                RadiusMaxAu = 900.0,
                BaseVisibility = 0.7,
                VisibilityFalloffAu = 20_000.0,
                RequiresDeepScan = true,
                Hazard = WonderHazardLevel.None,
                HazardFlags = WonderHazardFlags.None,
                RewardKind = WonderRewardKind.None,
                CanCollide = false,
            },
            new()
            {
                Id = NebulaId,
                Name = "Туманность",
                Description = "Облако газа и пыли на фоне: ориентир, укрытие и источник научных данных.",
                Kind = WonderKind.Nebula,
                Rarity = WonderRarity.Uncommon,
                SpawnWeight = 700,
                MaxPerSystem = 1,
                IsBackground = true,
                MinDistanceAu = 3_000.0,
                MaxDistanceAu = 20_000.0,
                RadiusMinAu = 100.0,
                RadiusMaxAu = 500.0,
                BaseVisibility = 0.8,
                VisibilityFalloffAu = 8_000.0,
                RequiresDeepScan = false,
                Hazard = WonderHazardLevel.Low,
                HazardFlags = WonderHazardFlags.Radiation,
                RewardKind = WonderRewardKind.ScienceData,
                RewardMin = 1,
                RewardMax = 2,
                CanCollide = false,
            },
        };
        return new ReadOnlyCollection<WonderDefinition>(list);
    }
}