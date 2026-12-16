namespace DarkSpace.Core.Lighting;

/// <summary>Настройки расчёта освещения и рекомендаций экспозиции (необязательные переключатели и ширины).</summary>
public sealed record LightingSettings
{
    /// <summary>Минимальная ширина терминатора/сумеречной зоны, градусы.</summary>
    public const double MinTwilightWidthDegrees = 0.01;

    /// <summary>Максимальная ширина терминатора/сумеречной зоны, градусы.</summary>
    public const double MaxTwilightWidthDegrees = 90.0;

    /// <summary>Максимальное число вкладов в выборке (после сортировки по яркости).</summary>
    public const int MaxContributionsLimit = 64;

    /// <summary>Настройки по умолчанию.</summary>
    public static LightingSettings Default { get; } = new();

    /// <summary>Ширина мягкой зоны день/ночь (терминатора) в градусах высоты светила, 0.01..90.</summary>
    public double TwilightWidthDegrees { get; init; } = 6.0;

    /// <summary>Множитель базового (глубокий космос/интерьер) ambient-света, 0..10.</summary>
    public double NightAmbientScale01 { get; init; } = 1.0;

    /// <summary>Творческая поправка рекомендации экспозиции, EV (−30..30).</summary>
    public double ExposureBiasEv { get; init; }

    /// <summary>Учитывать атмосферное ослабление/рассеяние (если в контексте задана атмосфера).</summary>
    public bool EnableAtmosphericScattering { get; init; } = true;

    /// <summary>Учитывать затмения/окклюзию (если в контексте заданы окклюдеры).</summary>
    public bool EnableEclipses { get; init; } = true;

    /// <summary>Учитывать отражённый свет тел (планеты, луны, кольца).</summary>
    public bool EnableReflectedLight { get; init; } = true;

    /// <summary>Максимальное число вкладов, возвращаемых в выборке, 1..64.</summary>
    public int MaxContributions { get; init; } = 16;

    /// <summary>Возвращает копию с конечными и допустимыми значениями полей.</summary>
    public LightingSettings Clamped()
    {
        return new LightingSettings
        {
            TwilightWidthDegrees = LightingMath.ClampFinite(TwilightWidthDegrees, MinTwilightWidthDegrees, MaxTwilightWidthDegrees, 6.0),
            NightAmbientScale01 = LightingMath.ClampFinite(NightAmbientScale01, 0.0, 10.0, 1.0),
            ExposureBiasEv = LightingMath.ClampFinite(ExposureBiasEv, -30.0, 30.0, 0.0),
            EnableAtmosphericScattering = EnableAtmosphericScattering,
            EnableEclipses = EnableEclipses,
            EnableReflectedLight = EnableReflectedLight,
            MaxContributions = System.Math.Clamp(MaxContributions, 1, MaxContributionsLimit),
        };
    }
}
