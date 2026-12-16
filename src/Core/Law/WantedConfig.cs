using System;

namespace DarkSpace.Core.Law;

/// <summary>
/// Настройки детерминированного модуля права и розыска Phase 0.
/// </summary>
/// <remarks>
/// Все значения нормализуются в <see cref="Normalize"/>: пороги уровней приводятся к монотонному
/// виду, проценты/шансы — к допустимым диапазонам, отрицательные таймеры и стоимости отсекаются.
/// Версии контента и правил входят в корневой сид и проверяются при восстановлении сохранения.
/// </remarks>
public sealed class WantedConfig
{
    /// <summary>Максимально допустимый уровень розыска (в каталоге описаны уровни 0…6).</summary>
    public const int MaxLevelLimit = 6;

    /// <summary>Максимальное число хранимых записей доказательств.</summary>
    public const int MaxEvidenceLimit = 64;

    /// <summary>Максимальное значение суммарного «жара» розыска в милли-единицах (1 балл = 1000).</summary>
    public const long MaxHeatMilli = 2000000L;

    /// <summary>Максимальная длительность любого таймера в секундах (365 суток).</summary>
    public const int MaxTimerSeconds = 31536000;

    /// <summary>Версия контента каталога; по умолчанию 1.</summary>
    public int ContentVersion { get; init; } = LawSeeds.ContentVersion;

    /// <summary>Версия правил/формул розыска; по умолчанию 1.</summary>
    public int RulesetVersion { get; init; } = LawSeeds.RulesetVersion;

    /// <summary>Максимальный уровень розыска; по умолчанию 5 (уровень 6 — военный протокол).</summary>
    public int MaxLevel { get; init; } = 5;

    /// <summary>Пороги уровней в милли-единицах (7 значений: уровень 0…6); по умолчанию 0, 8, 25, 60, 140, 300, 600 баллов.</summary>
    public int[] LevelThresholdsMilli { get; init; } =
    {
        0,
        8000,
        25000,
        60000,
        140000,
        300000,
        600000,
    };

    /// <summary>Затухание «жара» в милли-единицах за игровую секунду; по умолчанию 120 (0.12 балла/с).</summary>
    public int EvidenceDecayMilliPerSecond { get; init; } = 120;

    /// <summary>Максимум записей доказательств; по умолчанию 32.</summary>
    public int MaxEvidenceRecords { get; init; } = 32;

    /// <summary>Базовый интервал сканирования патрулём в секундах; по умолчанию 180.</summary>
    public int ScanIntervalSeconds { get; init; } = 180;

    /// <summary>Базовая стоимость взятки в кредитах; по умолчанию 600.</summary>
    public int BribeBaseCredits { get; init; } = 600;

    /// <summary>Надбавка к взятке за каждый уровень розыска; по умолчанию 900.</summary>
    public int BribeLevelStepCredits { get; init; } = 900;

    /// <summary>Базовый шанс успешной взятки в permille; по умолчанию 880.</summary>
    public int BribeChanceBasePermille { get; init; } = 880;

    /// <summary>Штраф к шансу взятки за каждый уровень розыска в permille; по умолчанию 120.</summary>
    public int BribeChanceLevelPenalty { get; init; } = 120;

    /// <summary>Кулдаун взятки в секундах; по умолчанию 1800.</summary>
    public int BribeCooldownSeconds { get; init; } = 1800;

    /// <summary>Стоимость смены транспондера в кредитах; по умолчанию 4200.</summary>
    public int TransponderCostCredits { get; init; } = 4200;

    /// <summary>Базовый шанс успешной смены транспондера в permille; по умолчанию 940.</summary>
    public int TransponderChanceBasePermille { get; init; } = 940;

    /// <summary>Штраф к шансу смены транспондера за уровень розыска в permille; по умолчанию 130.</summary>
    public int TransponderChanceLevelPenalty { get; init; } = 130;

    /// <summary>Кулдаун смены транспондера в секундах; по умолчанию 3600.</summary>
    public int TransponderCooldownSeconds { get; init; } = 3600;

    /// <summary>Сколько секунд после смены транспондера сканирование не срабатывает; по умолчанию 900.</summary>
    public int TransponderGraceSeconds { get; init; } = 900;

    /// <summary>Сколько секунд тишины нужно для попытки укрытия; по умолчанию 180.</summary>
    public int HideoutQuietSeconds { get; init; } = 180;

    /// <summary>Базовый шанс успешного укрытия в permille; по умолчанию 820.</summary>
    public int HideoutChanceBasePermille { get; init; } = 820;

    /// <summary>Штраф к шансу укрытия за уровень розыска в permille; по умолчанию 110.</summary>
    public int HideoutChanceLevelPenalty { get; init; } = 110;

    /// <summary>Доля «жара», возвращаемая при провале укрытия, в permille; по умолчанию 180.</summary>
    public int HideoutFailHeatPermille { get; init; } = 180;

    /// <summary>Базовый шанс успешного ухода во фронтир в permille; по умолчанию 900.</summary>
    public int FrontierChanceBasePermille { get; init; } = 900;

    /// <summary>Штраф к шансу ухода во фронтир за уровень розыска в permille; по умолчанию 80.</summary>
    public int FrontierChanceLevelPenalty { get; init; } = 80;

    /// <summary>Порог репутации фракции для амнистии; по умолчанию 600.</summary>
    public int AmnestyReputationThreshold { get; init; } = 600;

    /// <summary>Кулдаун амнистии в секундах; по умолчанию 86400.</summary>
    public int AmnestyCooldownSeconds { get; init; } = 86400;

    /// <summary>Длительность тюремного срока за каждый уровень розыска в секундах; по умолчанию 300.</summary>
    public int PrisonSecondsPerLevel { get; init; } = 300;

    /// <summary>Надбавка к тяжести новых правонарушений за прошлый срок в permille; по умолчанию 100.</summary>
    public int PrisonRecordSeverityStepPermille { get; init; } = 100;

    /// <summary>Максимальная надбавка за прошлые сроки в permille; по умолчанию 500.</summary>
    public int PrisonRecordSeverityCapPermille { get; init; } = 500;

    /// <summary>Возвращает нормализованную копию настроек с безопасными значениями.</summary>
    public WantedConfig Normalize() => new()
    {
        ContentVersion = ContentVersion < 1 ? 1 : ContentVersion,
        RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion,
        MaxLevel = Math.Clamp(MaxLevel, 1, MaxLevelLimit),
        LevelThresholdsMilli = NormalizeThresholds(LevelThresholdsMilli),
        EvidenceDecayMilliPerSecond = Math.Clamp(EvidenceDecayMilliPerSecond, 0, 100000),
        MaxEvidenceRecords = Math.Clamp(MaxEvidenceRecords, 1, MaxEvidenceLimit),
        ScanIntervalSeconds = Math.Clamp(ScanIntervalSeconds, 10, 86400),
        BribeBaseCredits = Math.Clamp(BribeBaseCredits, 0, 1000000),
        BribeLevelStepCredits = Math.Clamp(BribeLevelStepCredits, 0, 1000000),
        BribeChanceBasePermille = Math.Clamp(BribeChanceBasePermille, 0, 1000),
        BribeChanceLevelPenalty = Math.Clamp(BribeChanceLevelPenalty, 0, 1000),
        BribeCooldownSeconds = Math.Clamp(BribeCooldownSeconds, 0, MaxTimerSeconds),
        TransponderCostCredits = Math.Clamp(TransponderCostCredits, 0, 1000000),
        TransponderChanceBasePermille = Math.Clamp(TransponderChanceBasePermille, 0, 1000),
        TransponderChanceLevelPenalty = Math.Clamp(TransponderChanceLevelPenalty, 0, 1000),
        TransponderCooldownSeconds = Math.Clamp(TransponderCooldownSeconds, 0, MaxTimerSeconds),
        TransponderGraceSeconds = Math.Clamp(TransponderGraceSeconds, 0, MaxTimerSeconds),
        HideoutQuietSeconds = Math.Clamp(HideoutQuietSeconds, 0, MaxTimerSeconds),
        HideoutChanceBasePermille = Math.Clamp(HideoutChanceBasePermille, 0, 1000),
        HideoutChanceLevelPenalty = Math.Clamp(HideoutChanceLevelPenalty, 0, 1000),
        HideoutFailHeatPermille = Math.Clamp(HideoutFailHeatPermille, 0, 1000),
        FrontierChanceBasePermille = Math.Clamp(FrontierChanceBasePermille, 0, 1000),
        FrontierChanceLevelPenalty = Math.Clamp(FrontierChanceLevelPenalty, 0, 1000),
        AmnestyReputationThreshold = Math.Clamp(AmnestyReputationThreshold, -1000, 1000),
        AmnestyCooldownSeconds = Math.Clamp(AmnestyCooldownSeconds, 0, MaxTimerSeconds),
        PrisonSecondsPerLevel = Math.Clamp(PrisonSecondsPerLevel, 0, 86400),
        PrisonRecordSeverityStepPermille = Math.Clamp(PrisonRecordSeverityStepPermille, 0, 1000),
        PrisonRecordSeverityCapPermille = Math.Clamp(PrisonRecordSeverityCapPermille, 0, 2000),
    };

    private static int[] NormalizeThresholds(int[]? source)
    {
        var result = new int[MaxLevelLimit + 1];
        if (source is null || source.Length == 0)
        {
            result[0] = 0;
            result[1] = 8000;
            result[2] = 25000;
            result[3] = 60000;
            result[4] = 140000;
            result[5] = 300000;
            result[6] = 600000;
            return result;
        }

        int previous = 0;
        for (int i = 0; i < result.Length; i++)
        {
            int value = i < source.Length ? source[i] : previous + 100000;
            value = Math.Clamp(value, 0, (int)MaxHeatMilli);
            if (i == 0)
            {
                value = 0;
            }
            else if (value <= previous)
            {
                // Строгая монотонность: уровень не может открыться раньше предыдущего.
                value = previous + 1;
            }

            result[i] = value;
            previous = value;
        }

        return result;
    }
}
