using System;

namespace DarkSpace.Core.Encounters;

/// <summary>
/// Настройки генератора и директора встреч Phase 0.
/// </summary>
/// <remarks>
/// Все значения нормализуются в <see cref="Normalize"/>: отрицательные и запредельные числа
/// клампятся, <see langword="double.NaN"/> и бесконечности заменяются значениями по умолчанию.
/// Шансы задаются в базисных пунктах 0..10000, поэтому формулы остаются целочисленными
/// и культуронезависимыми.
/// </remarks>
public sealed class EncounterDirectorConfig
{
    /// <summary>Длительность слота расписания по умолчанию, секунды.</summary>
    public const int DefaultSpawnSlotSeconds = 90;

    /// <summary>Минимальная длительность слота расписания, секунды.</summary>
    public const int MinSpawnSlotSeconds = 10;

    /// <summary>Максимальная длительность слота расписания, секунды.</summary>
    public const int MaxSpawnSlotSeconds = 3600;

    /// <summary>Шанс появления встречи в слоте по умолчанию (35 %).</summary>
    public const int DefaultSpawnChanceBasisPoints = 3500;

    /// <summary>Максимум встреч за один слот по умолчанию.</summary>
    public const int DefaultMaxEncountersPerSlot = 1;

    /// <summary>Максимально допустимое число встреч за слот.</summary>
    public const int MaxEncountersPerSlotLimit = 3;

    /// <summary>Максимум одновременно активных встреч по умолчанию.</summary>
    public const int DefaultMaxActiveEncounters = 3;

    /// <summary>Максимально допустимое число одновременно активных встреч.</summary>
    public const int MaxActiveEncountersLimit = 8;

    /// <summary>Минимальный интервал между появлениями по умолчанию, секунды.</summary>
    public const int DefaultMinSpawnGapSeconds = 45;

    /// <summary>Максимальная допустимая пауза между появлениями, секунды.</summary>
    public const int MaxGapSecondsLimit = 3600;

    /// <summary>Вес редкости <see cref="EncounterRarity.Common"/> по умолчанию.</summary>
    public const int DefaultRarityWeightCommon = 1000;

    /// <summary>Вес редкости <see cref="EncounterRarity.Uncommon"/> по умолчанию.</summary>
    public const int DefaultRarityWeightUncommon = 420;

    /// <summary>Вес редкости <see cref="EncounterRarity.Rare"/> по умолчанию.</summary>
    public const int DefaultRarityWeightRare = 140;

    /// <summary>Вес редкости <see cref="EncounterRarity.Legendary"/> по умолчанию.</summary>
    public const int DefaultRarityWeightLegendary = 40;

    /// <summary>Максимальный вес редкости.</summary>
    public const int MaxRarityWeight = 100000;

    /// <summary>Минимальный радиус размещения (орбита/точка) по умолчанию, AU.</summary>
    public const double DefaultMinSpawnRadiusAu = 0.8;

    /// <summary>Максимальный радиус размещения (орбита/точка) по умолчанию, AU.</summary>
    public const double DefaultMaxSpawnRadiusAu = 28.0;

    /// <summary>Минимально допустимый радиус размещения, AU.</summary>
    public const double MinSpawnRadiusAuLimit = 0.05;

    /// <summary>Максимально допустимый радиус размещения, AU.</summary>
    public const double MaxSpawnRadiusAuLimit = 40.0;

    /// <summary>Версия контента каталога; по умолчанию 1.</summary>
    public int ContentVersion { get; init; } = EncounterSeeds.ContentVersion;

    /// <summary>Версия правил/формул; по умолчанию 1.</summary>
    public int RulesetVersion { get; init; } = EncounterSeeds.RulesetVersion;

    /// <summary>Длительность слота расписания, секунды (10..3600).</summary>
    public int SpawnSlotSeconds { get; init; } = DefaultSpawnSlotSeconds;

    /// <summary>Шанс появления встречи в слоте, базисные пункты 0..10000.</summary>
    public int SpawnChanceBasisPoints { get; init; } = DefaultSpawnChanceBasisPoints;

    /// <summary>Максимум встреч за слот (1..3); дополнительные встречи реже.</summary>
    public int MaxEncountersPerSlot { get; init; } = DefaultMaxEncountersPerSlot;

    /// <summary>Максимум одновременно активных встреч (1..8).</summary>
    public int MaxActiveEncounters { get; init; } = DefaultMaxActiveEncounters;

    /// <summary>Минимальный интервал между появлениями, секунды (0..3600).</summary>
    public int MinSpawnGapSeconds { get; init; } = DefaultMinSpawnGapSeconds;

    /// <summary>Вес редкости <see cref="EncounterRarity.Common"/>.</summary>
    public int RarityWeightCommon { get; init; } = DefaultRarityWeightCommon;

    /// <summary>Вес редкости <see cref="EncounterRarity.Uncommon"/>.</summary>
    public int RarityWeightUncommon { get; init; } = DefaultRarityWeightUncommon;

    /// <summary>Вес редкости <see cref="EncounterRarity.Rare"/>.</summary>
    public int RarityWeightRare { get; init; } = DefaultRarityWeightRare;

    /// <summary>Вес редкости <see cref="EncounterRarity.Legendary"/>.</summary>
    public int RarityWeightLegendary { get; init; } = DefaultRarityWeightLegendary;

    /// <summary>Минимальный радиус орбиты/точки размещения, AU (0.05..30).</summary>
    public double MinSpawnRadiusAu { get; init; } = DefaultMinSpawnRadiusAu;

    /// <summary>Максимальный радиус орбиты/точки размещения, AU (0.1..40).</summary>
    public double MaxSpawnRadiusAu { get; init; } = DefaultMaxSpawnRadiusAu;

    /// <summary>Конфигурация по умолчанию.</summary>
    public static EncounterDirectorConfig Default { get; } = new();

    /// <summary>Возвращает нормализованную копию настроек с безопасными значениями.</summary>
    public EncounterDirectorConfig Normalize()
    {
        double minRadius = double.IsFinite(MinSpawnRadiusAu)
            ? Math.Clamp(MinSpawnRadiusAu, MinSpawnRadiusAuLimit, 30.0)
            : DefaultMinSpawnRadiusAu;
        double maxRadius = double.IsFinite(MaxSpawnRadiusAu)
            ? Math.Clamp(MaxSpawnRadiusAu, 0.1, MaxSpawnRadiusAuLimit)
            : DefaultMaxSpawnRadiusAu;
        if (maxRadius <= minRadius)
        {
            maxRadius = Math.Min(MaxSpawnRadiusAuLimit, minRadius + 0.5);
        }

        return new EncounterDirectorConfig
        {
            ContentVersion = ContentVersion < 1 ? 1 : ContentVersion,
            RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion,
            SpawnSlotSeconds = Math.Clamp(SpawnSlotSeconds, MinSpawnSlotSeconds, MaxSpawnSlotSeconds),
            SpawnChanceBasisPoints = Math.Clamp(SpawnChanceBasisPoints, 0, 10000),
            MaxEncountersPerSlot = Math.Clamp(MaxEncountersPerSlot, 1, MaxEncountersPerSlotLimit),
            MaxActiveEncounters = Math.Clamp(MaxActiveEncounters, 1, MaxActiveEncountersLimit),
            MinSpawnGapSeconds = Math.Clamp(MinSpawnGapSeconds, 0, MaxGapSecondsLimit),
            RarityWeightCommon = Math.Clamp(RarityWeightCommon, 1, MaxRarityWeight),
            RarityWeightUncommon = Math.Clamp(RarityWeightUncommon, 1, MaxRarityWeight),
            RarityWeightRare = Math.Clamp(RarityWeightRare, 1, MaxRarityWeight),
            RarityWeightLegendary = Math.Clamp(RarityWeightLegendary, 1, MaxRarityWeight),
            MinSpawnRadiusAu = minRadius,
            MaxSpawnRadiusAu = maxRadius,
        };
    }

    /// <summary>Возвращает вес редкости; для неизвестного значения — вес <see cref="EncounterRarity.Common"/>.</summary>
    /// <param name="rarity">Редкость встречи.</param>
    public int GetRarityWeight(EncounterRarity rarity) => rarity switch
    {
        EncounterRarity.Common => RarityWeightCommon,
        EncounterRarity.Uncommon => RarityWeightUncommon,
        EncounterRarity.Rare => RarityWeightRare,
        EncounterRarity.Legendary => RarityWeightLegendary,
        _ => RarityWeightCommon,
    };
}

/// <summary>Параметры создания директора встреч через <see cref="EncounterDirector.Configure"/>.</summary>
public sealed class EncounterDirectorOptions
{
    /// <summary>Мировой сид (обязательный источник детерминизма).</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики (0–255).</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы внутри галактики.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Старковый тик в целых игровых секундах; отрицательные приводятся к 0.</summary>
    public long StartTickSeconds { get; init; }

    /// <summary>Настройки директора; <see langword="null"/> — настройки по умолчанию.</summary>
    public EncounterDirectorConfig? Config { get; init; }

    /// <summary>
    /// Необязательные внешние часы: возвращают текущую игровую секунду.
    /// Если заданы, <see cref="EncounterDirector.NowSeconds"/> читает время из них, а внутренние
    /// <see cref="EncounterDirector.AdvanceTo"/> остаются резервным/сохраняемым значением.
    /// </summary>
    public Func<long>? Clock { get; init; }
}
