using System;

namespace DarkSpace.Core.Sectants;

/// <summary>
/// Настройки детерминированного модуля «Сектанты, пираты, значки, артефакты и пряность».
/// </summary>
/// <remarks>
/// <para>
/// Значения нормализуются в <see cref="Normalize"/>: отношения и штрафы зажимаются в
/// <see cref="MinRelation"/>…<see cref="MaxRelation"/>, длительности и лимиты — в безопасные
/// диапазоны. Версии контента и правил входят в корневой сид и проверяются при восстановлении.
/// </para>
/// <para>
/// Настройки предназначены для демонстрации причинно-следственных связей, а не для финального
/// баланса: числа вынесены в конфигурацию и покрыты инвариантами тестов.
/// </para>
/// </remarks>
public sealed class SectantConfig
{
    /// <summary>Минимальное отношение (полная вражда).</summary>
    public const int MinRelation = -1000;

    /// <summary>Максимальное отношение (полное доверие).</summary>
    public const int MaxRelation = 1000;

    /// <summary>Максимальный уровень агрессии Сектантов.</summary>
    public const int MaxAggression = 10;

    /// <summary>Максимальный штраф/бонус за одно действие.</summary>
    public const int MaxActionDelta = 250;

    /// <summary>Минимальный интервал респавна пиратского флота в секундах.</summary>
    public const int MinPirateRespawnSeconds = 60;

    /// <summary>Максимальный интервал респавна пиратского флота в секундах.</summary>
    public const int MaxPirateRespawnSeconds = 86400;

    /// <summary>Версия контента каталога; по умолчанию 1.</summary>
    public int ContentVersion { get; init; } = SectantSeeds.ContentVersion;

    /// <summary>Версия правил и формул; по умолчанию 1.</summary>
    public int RulesetVersion { get; init; } = SectantSeeds.RulesetVersion;

    /// <summary>Стартовое отношение Сектантов к игроку; по умолчанию −70.</summary>
    public int StartRelation { get; init; } = -70;

    /// <summary>Порог отношения для фазы кружения; по умолчанию −120.</summary>
    public int CircleRelationThreshold { get; init; } = -120;

    /// <summary>Порог отношения для фазы атаки; по умолчанию −250.</summary>
    public int AttackRelationThreshold { get; init; } = -250;

    /// <summary>Порог отношения для союза; по умолчанию +250.</summary>
    public int AllianceRelationThreshold { get; init; } = 250;

    /// <summary>Штраф за применение оружия; по умолчанию −40.</summary>
    public int WeaponUsePenalty { get; init; } = -40;

    /// <summary>Штраф за уничтоженный корабль; по умолчанию −100.</summary>
    public int ShipDestroyedPenalty { get; init; } = -100;

    /// <summary>Штраф за похищение артефакта; по умолчанию −100.</summary>
    public int ArtifactTheftPenalty { get; init; } = -100;

    /// <summary>Штраф за вторжение; по умолчанию −25.</summary>
    public int TrespassPenalty { get; init; } = -25;

    /// <summary>Штраф за сканирование; по умолчанию −10.</summary>
    public int ProbePenalty { get; init; } = -10;

    /// <summary>Бонус за помощь; по умолчанию +60.</summary>
    public int AidBonus { get; init; } = 60;

    /// <summary>Бонус за уважение; по умолчанию +15.</summary>
    public int RespectBonus { get; init; } = 15;

    /// <summary>Бонус отношений со всеми за уничтожение империи; по умолчанию +200.</summary>
    public int EradicationGalacticBonus { get; init; } = 200;

    /// <summary>Штраф отношений со всеми за союз с империей; по умолчанию −200.</summary>
    public int AllianceGalacticPenalty { get; init; } = -200;

    /// <summary>Пауза респавна пиратского флота в секундах; по умолчанию 1800.</summary>
    public int PirateRespawnSeconds { get; init; } = 1800;

    /// <summary>Максимальная сила пиратского флота; по умолчанию 12.</summary>
    public int PirateFleetMax { get; init; } = 12;

    /// <summary>Базовое число пиратских баз; по умолчанию 3.</summary>
    public int PirateBaseCount { get; init; } = 3;

    /// <summary>Базовое число чёрных рынков; по умолчанию 2.</summary>
    public int PirateBlackMarketCount { get; init; } = 2;

    /// <summary>Возвращает нормализованную копию настроек с безопасными значениями.</summary>
    public SectantConfig Normalize()
    {
        int circle = Math.Clamp(CircleRelationThreshold, MinRelation, MaxRelation);
        int attack = Math.Clamp(AttackRelationThreshold, MinRelation, circle);
        return new SectantConfig
        {
            ContentVersion = ContentVersion < 1 ? 1 : ContentVersion,
            RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion,
            StartRelation = Math.Clamp(StartRelation, MinRelation, MaxRelation),
            CircleRelationThreshold = circle,
            AttackRelationThreshold = attack,
            AllianceRelationThreshold = Math.Clamp(AllianceRelationThreshold, MinRelation, MaxRelation),
            WeaponUsePenalty = ClampDelta(WeaponUsePenalty),
            ShipDestroyedPenalty = ClampDelta(ShipDestroyedPenalty),
            ArtifactTheftPenalty = ClampDelta(ArtifactTheftPenalty),
            TrespassPenalty = ClampDelta(TrespassPenalty),
            ProbePenalty = ClampDelta(ProbePenalty),
            AidBonus = ClampDelta(AidBonus),
            RespectBonus = ClampDelta(RespectBonus),
            EradicationGalacticBonus = ClampDelta(EradicationGalacticBonus),
            AllianceGalacticPenalty = ClampDelta(AllianceGalacticPenalty),
            PirateRespawnSeconds = Math.Clamp(
                PirateRespawnSeconds,
                MinPirateRespawnSeconds,
                MaxPirateRespawnSeconds),
            PirateFleetMax = Math.Clamp(PirateFleetMax, 2, 64),
            PirateBaseCount = Math.Clamp(PirateBaseCount, 1, 16),
            PirateBlackMarketCount = Math.Clamp(PirateBlackMarketCount, 0, 16),
        };
    }

    private static int ClampDelta(int value) => Math.Clamp(value, -MaxActionDelta, MaxActionDelta);
}