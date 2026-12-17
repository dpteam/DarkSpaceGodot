using System;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Чистые правила модуля «Страх и кирпичи»: стадии, коэффициенты угрозы, дрожь, дыхание и шум.
/// </summary>
public static class FearBrickRules
{
    /// <summary>Базовый уровень шума, с которого дрожь/дыхание привлекают внимание.</summary>
    public const double AttentionNoiseThreshold = 0.35;

    /// <summary>Базовое дыхание в спокойствии, вдохов/мин.</summary>
    public const int CalmBreathPerMinute = 12;

    /// <summary>Максимальное дыхание при панике, вдохов/мин.</summary>
    public const int MaxBreathPerMinute = 40;

    /// <summary>Определяет стадию страха по значению 0..100 и порогам настроек.</summary>
    /// <param name="fearValue">Значение страха 0..100.</param>
    /// <param name="settings">Настройки или <see langword="null"/> — по умолчанию.</param>
    public static FearLevel LevelFor(double fearValue, FearBrickSettings? settings = null)
    {
        FearBrickSettings effective = (settings ?? FearBrickSettings.Default).Normalize();
        double value = double.IsFinite(fearValue) ? Math.Clamp(fearValue, 0.0, 100.0) : 0.0;
        if (value < effective.UneasyThreshold)
        {
            return FearLevel.Calm;
        }

        if (value < effective.ScaredThreshold)
        {
            return FearLevel.Uneasy;
        }

        if (value < effective.TerrifiedThreshold)
        {
            return FearLevel.Scared;
        }

        return value < effective.PanicThreshold ? FearLevel.Terrified : FearLevel.Panic;
    }

    /// <summary>Множитель драйверов встречи от уровня угрозы (1.0 = серьёзная).</summary>
    /// <param name="threat">Угроза расы или <see langword="null"/>.</param>
    public static double ThreatFactor(HorrorThreat? threat) => threat switch
    {
        HorrorThreat.Minor => 0.6,
        HorrorThreat.Severe => 1.0,
        HorrorThreat.Apocalyptic => 1.25,
        _ => 0.85,
    };

    /// <summary>Нормализованная сила угрозы 0..1 для разлёта и количества кирпичей.</summary>
    /// <param name="threat">Угроза расы или <see langword="null"/>.</param>
    public static double Threat01(HorrorThreat? threat) => threat switch
    {
        HorrorThreat.Minor => 0.25,
        HorrorThreat.Severe => 0.75,
        HorrorThreat.Apocalyptic => 1.0,
        _ => 0.5,
    };

    /// <summary>Базовый прирост страха в секунду от стадии хоррорной встречи.</summary>
    /// <param name="stage">Стадия встречи.</param>
    public static double StageGainPerSecond(HorrorEncounterStage stage) => stage switch
    {
        HorrorEncounterStage.Tracks => 0.6,
        HorrorEncounterStage.Whisper => 1.4,
        HorrorEncounterStage.Ambush => 3.2,
        HorrorEncounterStage.Chase => 5.5,
        HorrorEncounterStage.Captivity => 7.0,
        _ => 0.0,
    };

    /// <summary>Собирает флаги активных драйверов и модификаторов из входных данных.</summary>
    /// <param name="input">Входные данные тика.</param>
    /// <param name="drivers">Флаги драйверов.</param>
    /// <param name="modifiers">Флаги модификаторов.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="input"/> равен <see langword="null"/>.</exception>
    public static void DescribeFlags(FearBrickInput input, out FearDriverKind drivers, out FearModifierKind modifiers)
    {
        ArgumentNullException.ThrowIfNull(input);
        drivers = FearDriverKind.None;
        modifiers = FearModifierKind.None;

        if (input.EncounterStage.HasValue
            && Enum.IsDefined(typeof(HorrorEncounterStage), input.EncounterStage.Value))
        {
            drivers |= FearDriverKind.EncounterStage;
        }

        double darkness = Safe01(input.Darkness01);
        if (darkness > 0.0)
        {
            drivers |= FearDriverKind.Darkness;
        }

        if (input.Storm)
        {
            drivers |= FearDriverKind.Storm;
        }

        if (input.LightningFlash)
        {
            drivers |= FearDriverKind.LightningFlash;
        }

        if (input.SharpSound)
        {
            drivers |= FearDriverKind.SharpSound;
        }

        if (input.MonsterSeen)
        {
            drivers |= FearDriverKind.MonsterSight;
        }

        if (input.InChase)
        {
            drivers |= FearDriverKind.Chase;
        }

        if (input.LowSanity)
        {
            drivers |= FearDriverKind.LowSanity;
        }

        int allies = Math.Clamp(input.AllyCount, 0, 8);
        if (allies <= 0)
        {
            drivers |= FearDriverKind.Isolation;
        }
        else
        {
            modifiers |= FearModifierKind.AllyPresence;
        }

        if (input.InSafeZone)
        {
            modifiers |= FearModifierKind.SafeZone;
        }

        if (input.HasLight)
        {
            modifiers |= FearModifierKind.Light;
        }

        if (input.AvoidsEyeContact)
        {
            modifiers |= FearModifierKind.EyeContactAvoided;
        }

        if (input.SedativeActive)
        {
            modifiers |= FearModifierKind.Sedative;
        }

        if (input.CoopSupport)
        {
            modifiers |= FearModifierKind.CoopSupport;
        }

        if (input.InCover)
        {
            modifiers |= FearModifierKind.Cover;
        }
    }

    /// <summary>Дрожь 0..100 от значения страха с учётом интенсивности и успокоительного.</summary>
    /// <param name="fearValue">Страх 0..100.</param>
    /// <param name="settings">Настройки.</param>
    /// <param name="sedativeActive">Действует ли успокоительное.</param>
    public static int TremorPercent(double fearValue, FearBrickSettings settings, bool sedativeActive)
    {
        FearBrickSettings effective = settings.Normalize();
        if (effective.Intensity == HorrorIntensity.Off)
        {
            return 0;
        }

        double fear01 = Safe01(fearValue / 100.0);
        double value = fear01 * 85.0;
        if (effective.Intensity == HorrorIntensity.Soft)
        {
            value *= 0.8;
        }

        if (sedativeActive)
        {
            value *= 0.5;
        }

        return Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 100);
    }

    /// <summary>Частота дыхания 12..40 вдохов/мин от значения страха.</summary>
    /// <param name="fearValue">Страх 0..100.</param>
    /// <param name="settings">Настройки.</param>
    /// <param name="sedativeActive">Действует ли успокоительное.</param>
    public static int BreathPerMinute(double fearValue, FearBrickSettings settings, bool sedativeActive)
    {
        FearBrickSettings effective = settings.Normalize();
        if (effective.Intensity == HorrorIntensity.Off)
        {
            return CalmBreathPerMinute;
        }

        double fear01 = Safe01(fearValue / 100.0);
        double elevation = fear01 * (MaxBreathPerMinute - CalmBreathPerMinute);
        if (effective.Intensity == HorrorIntensity.Soft)
        {
            elevation *= 0.8;
        }

        if (sedativeActive)
        {
            elevation *= 0.5;
        }

        int value = CalmBreathPerMinute + (int)Math.Round(elevation, MidpointRounding.AwayFromZero);
        return Math.Clamp(value, CalmBreathPerMinute, MaxBreathPerMinute);
    }

    /// <summary>Уровень шума 0..1 от дрожи/дыхания, привлекающий внимание.</summary>
    /// <param name="fearValue">Страх 0..100.</param>
    /// <param name="tremorPercent">Дрожь 0..100.</param>
    /// <param name="breathPerMinute">Дыхание 12..40.</param>
    /// <param name="settings">Настройки.</param>
    /// <param name="sedativeActive">Действует ли успокоительное.</param>
    /// <param name="inSafeZone">Игрок в безопасной зоне.</param>
    public static double AttentionNoise01(
        double fearValue,
        int tremorPercent,
        int breathPerMinute,
        FearBrickSettings settings,
        bool sedativeActive,
        bool inSafeZone)
    {
        FearBrickSettings effective = settings.Normalize();
        if (effective.Intensity == HorrorIntensity.Off)
        {
            return 0.0;
        }

        double fear01 = Safe01(fearValue / 100.0);
        double tremor01 = Math.Clamp(tremorPercent, 0, 100) / 100.0;
        double breath01 = Math.Clamp(breathPerMinute - CalmBreathPerMinute, 0, MaxBreathPerMinute - CalmBreathPerMinute)
            / (double)(MaxBreathPerMinute - CalmBreathPerMinute);
        double noise = (0.5 * fear01) + (0.3 * tremor01) + (0.2 * breath01);
        if (effective.Intensity == HorrorIntensity.Soft)
        {
            noise *= 0.7;
        }

        if (sedativeActive)
        {
            noise *= 0.6;
        }

        if (inSafeZone)
        {
            noise *= 0.5;
        }

        return Math.Clamp(noise, 0.0, 1.0);
    }

    /// <summary>Приводит конечное число к диапазону 0..1 (нечисловое значение — 0).</summary>
    /// <param name="value">Входное значение.</param>
    internal static double Safe01(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}
