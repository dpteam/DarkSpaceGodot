using System;

namespace DarkSpace.Core.Events;

/// <summary>
/// Настройки директора событий Phase 0. Отрицательные и выходящие за лимиты значения
/// нормализуются в <see cref="Normalize"/> (NaN-значений в конфиге нет — только целые).
/// </summary>
public sealed class EventDirectorConfig
{
    /// <summary>Максимальное число событий за одну смену (0 — тихая смена без событий).</summary>
    public const int MaxEventsPerShiftLimit = 256;

    /// <summary>Максимальное число одновременно активных событий.</summary>
    public const int MaxActiveEventsLimit = 4;

    /// <summary>Максимальная длительность паузы/тишины в секундах.</summary>
    public const int MaxSilenceSecondsLimit = 3600;

    /// <summary>Максимальный вес редкости.</summary>
    public const int MaxRarityWeight = 100000;

    /// <summary>Версия контента каталога; по умолчанию 1.</summary>
    public int ContentVersion { get; init; } = 1;

    /// <summary>Версия правил/формул директора; по умолчанию 1.</summary>
    public int RulesetVersion { get; init; } = 1;

    /// <summary>Лимит розыгрышей за смену; по умолчанию 6.</summary>
    public int MaxEventsPerShift { get; init; } = 6;

    /// <summary>Максимум одновременно активных карт; по умолчанию 1 («один кризис за раз»).</summary>
    public int MaxActiveEvents { get; init; } = 1;

    /// <summary>Минимальная тишина между розыгрышами в секундах; по умолчанию 45.</summary>
    public int MinGapSeconds { get; init; } = 45;

    /// <summary>Тишина после тяжёлой карты в секундах; по умолчанию 90.</summary>
    public int HeavySilenceSeconds { get; init; } = 90;

    /// <summary>Вес редкости <see cref="EventRarity.Common"/>; по умолчанию 1000.</summary>
    public int RarityWeightCommon { get; init; } = 1000;

    /// <summary>Вес редкости <see cref="EventRarity.Uncommon"/>; по умолчанию 420.</summary>
    public int RarityWeightUncommon { get; init; } = 420;

    /// <summary>Вес редкости <see cref="EventRarity.Rare"/>; по умолчанию 140.</summary>
    public int RarityWeightRare { get; init; } = 140;

    /// <summary>Возвращает нормализованную копию настроек с безопасными целочисленными значениями.</summary>
    public EventDirectorConfig Normalize() => new()
    {
        ContentVersion = ContentVersion < 1 ? 1 : ContentVersion,
        RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion,
        MaxEventsPerShift = Math.Clamp(MaxEventsPerShift, 0, MaxEventsPerShiftLimit),
        MaxActiveEvents = Math.Clamp(MaxActiveEvents, 1, MaxActiveEventsLimit),
        MinGapSeconds = Math.Clamp(MinGapSeconds, 0, MaxSilenceSecondsLimit),
        HeavySilenceSeconds = Math.Clamp(HeavySilenceSeconds, 0, MaxSilenceSecondsLimit),
        RarityWeightCommon = Math.Clamp(RarityWeightCommon, 1, MaxRarityWeight),
        RarityWeightUncommon = Math.Clamp(RarityWeightUncommon, 1, MaxRarityWeight),
        RarityWeightRare = Math.Clamp(RarityWeightRare, 1, MaxRarityWeight),
    };

    /// <summary>Возвращает вес редкости; для неизвестного значения — вес <see cref="EventRarity.Common"/>.</summary>
    /// <param name="rarity">Редкость карты.</param>
    public int GetRarityWeight(EventRarity rarity)
    {
        EventDirectorConfig normalized = this;
        return rarity switch
        {
            EventRarity.Common => normalized.RarityWeightCommon,
            EventRarity.Uncommon => normalized.RarityWeightUncommon,
            EventRarity.Rare => normalized.RarityWeightRare,
            _ => normalized.RarityWeightCommon,
        };
    }
}

/// <summary>
/// Параметры создания директора событий через <see cref="EventDirector.Configure"/>.
/// </summary>
public sealed class EventDirectorOptions
{
    /// <summary>Мировой сид (обязательный источник детерминизма).</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Номер смены/забега; отрицательные значения приводятся к 0.</summary>
    public int RunIndex { get; init; }

    /// <summary>Старковый тик смены в целых игровых секундах; отрицательные приводятся к 0.</summary>
    public long StartTickSeconds { get; init; }

    /// <summary>Настройки директора; <see langword="null"/> — настройки по умолчанию.</summary>
    public EventDirectorConfig? Config { get; init; }

    /// <summary>
    /// Необязательные внешние часы: возвращают текущую игровую секунду.
    /// Если заданы, <see cref="EventDirector.NowSeconds"/> читает время из них, а внутренние
    /// <see cref="EventDirector.AdvanceTo"/> остаются резервным/сохраняемым значением.
    /// </summary>
    public Func<long>? Clock { get; init; }
}
