using System;

namespace DarkSpace.Core.Factions;

/// <summary>
/// Настройки детерминированного модуля фракций и политики Phase 0.
/// </summary>
/// <remarks>
/// Отрицательные и выходящие за лимиты значения нормализуются в <see cref="Normalize"/>.
/// Версии контента и правил входят в корневой сид и проверяются при восстановлении сохранения.
/// </remarks>
public sealed class FactionConfig
{
    /// <summary>Максимальное число одновременно ожидающих события.</summary>
    public const int MaxActiveEventsLimit = 8;

    /// <summary>Максимальное число событий за бюджетное окно.</summary>
    public const int MaxEventsPerWindowLimit = 32;

    /// <summary>Максимальная длительность бюджетного окна в секундах.</summary>
    public const int BudgetWindowSecondsLimit = 86400;

    /// <summary>Максимальное число проверок событий за один вызов Advance.</summary>
    public const int MaxEventChecksPerAdvanceLimit = 4096;

    /// <summary>Максимальный интервал проверки событий в секундах.</summary>
    public const int EventCheckIntervalLimit = 3600;

    /// <summary>Версия контента каталога; по умолчанию 1.</summary>
    public int ContentVersion { get; init; } = FactionSeeds.ContentVersion;

    /// <summary>Версия правил/формул политики; по умолчанию 1.</summary>
    public int RulesetVersion { get; init; } = FactionSeeds.RulesetVersion;

    /// <summary>Интервал проверки появления событий в секундах; по умолчанию 60.</summary>
    public int EventCheckIntervalSeconds { get; init; } = 60;

    /// <summary>Шанс появления события на проверке в permille (0..1000); по умолчанию 350.</summary>
    public int EventChancePermille { get; init; } = 350;

    /// <summary>Максимум одновременно ожидающих события; по умолчанию 3.</summary>
    public int MaxActiveEvents { get; init; } = 3;

    /// <summary>Максимум событий за бюджетное окно; по умолчанию 3.</summary>
    public int MaxEventsPerWindow { get; init; } = 3;

    /// <summary>Длительность бюджетного окна в секундах; по умолчанию 900 (смена).</summary>
    public int BudgetWindowSeconds { get; init; } = 900;

    /// <summary>Бюджет проверок событий за один вызов Advance; по умолчанию 64.</summary>
    public int MaxEventChecksPerAdvance { get; init; } = 64;

    /// <summary>Возвращает нормализованную копию настроек с безопасными значениями.</summary>
    public FactionConfig Normalize() => new()
    {
        ContentVersion = ContentVersion < 1 ? 1 : ContentVersion,
        RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion,
        EventCheckIntervalSeconds = Math.Clamp(EventCheckIntervalSeconds, 1, EventCheckIntervalLimit),
        EventChancePermille = Math.Clamp(EventChancePermille, 0, 1000),
        MaxActiveEvents = Math.Clamp(MaxActiveEvents, 1, MaxActiveEventsLimit),
        MaxEventsPerWindow = Math.Clamp(MaxEventsPerWindow, 0, MaxEventsPerWindowLimit),
        BudgetWindowSeconds = Math.Clamp(BudgetWindowSeconds, 1, BudgetWindowSecondsLimit),
        MaxEventChecksPerAdvance = Math.Clamp(MaxEventChecksPerAdvance, 1, MaxEventChecksPerAdvanceLimit),
    };
}
