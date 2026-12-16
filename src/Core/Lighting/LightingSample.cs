using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>Один вклад в освещённость точки (звезда, отражённый свет тела или локальный источник).</summary>
public sealed record LightContribution
{
    /// <summary>Вид вклада.</summary>
    public LightContributionKind Kind { get; init; }

    /// <summary>Имя источника/тела.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Единичное направление от точки наблюдения на источник.</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Линейный цвет вклада (нормирован по максимуму).</summary>
    public LightingRgb Color { get; init; } = LightingRgb.White;

    /// <summary>Относительная интенсивность (1 — солнечный полдень на 1 AU) с учётом видимости и атмосферы.</summary>
    public double Intensity { get; init; }

    /// <summary>Освещённость от вклада с учётом видимости и атмосферы, лк.</summary>
    public double IlluminanceLux { get; init; }

    /// <summary>Видимость источника 0..1 (1 — не затмён; для локальных источников всегда 1).</summary>
    public double Visibility01 { get; init; } = 1.0;
}

/// <summary>
/// Результат выборки освещения в точке: направление/цвет/интенсивность света, ambient, тени и
/// фазы день-ночь, атмосферная передача, отражённый свет и рекомендации экспозиции.
/// </summary>
/// <remarks>
/// <para>Все величины детерминированы и конечны; <see cref="Empty"/> — валидная «тёмная» выборка.</para>
/// <para>
/// <see cref="Intensity"/> нормирована так, что 1.0 соответствует прямому солнечному свету на 1 AU
/// (<see cref="StarLightProfile.SolarIlluminanceLux"/>); <see cref="IlluminanceLux"/> — абсолютная
/// освещённость в люксах (удобна для UI/экспозиции).
/// </para>
/// </remarks>
public sealed record LightingSample
{
    /// <summary>Пустая выборка: света нет, только фоновый ambient глубокого космоса.</summary>
    public static LightingSample Empty { get; } = new()
    {
        Direction = new Vector3D(0.0, 1.0, 0.0),
        Color = LightingRgb.White,
        AmbientColor = LightingContext.DeepSpaceAmbient,
        AmbientIntensity = LightingContext.DeepSpaceAmbient.Luminance,
        AtmosphericTransmission = LightingRgb.White,
        AirMass = 1.0,
        Phase = DayPhase.Night,
        Contributions = Array.Empty<LightContribution>(),
    };

    /// <summary>Истина, если в точке есть хотя бы один источник света (интенсивность &gt; 0).</summary>
    public bool HasLight { get; init; }

    /// <summary>Направление на доминирующий источник света (единичный вектор).</summary>
    public Vector3D Direction { get; init; }

    /// <summary>Линейный цвет доминирующего света (нормирован по максимуму).</summary>
    public LightingRgb Color { get; init; } = LightingRgb.White;

    /// <summary>Суммарная относительная интенсивность (1 — солнечный полдень на 1 AU).</summary>
    public double Intensity { get; init; }

    /// <summary>Суммарная освещённость, лк (прямой + отражённый свет с атмосферой + локальные источники).</summary>
    public double IlluminanceLux { get; init; }

    /// <summary>Прямая энергетическая облучённость от звёзд (с затмениями и атмосферой), Вт/м².</summary>
    public double IrradianceWPerM2 { get; init; }

    /// <summary>Цвет фонового/рассеянного ambient (линейный RGB).</summary>
    public LightingRgb AmbientColor { get; init; } = LightingContext.DeepSpaceAmbient;

    /// <summary>Яркость ambient (линейная светимость <see cref="AmbientColor"/>).</summary>
    public double AmbientIntensity { get; init; } = 0.094;

    /// <summary>Высота главного светила над горизонтом (по нормали точки), градусы.</summary>
    public double SunElevationDegrees { get; init; }

    /// <summary>Фактор дня 0..1 (0 — ночь, 1 — день, 0.5 — геометрический терминатор).</summary>
    public double DayFactor01 { get; init; }

    /// <summary>Фаза суток по высоте главного светила.</summary>
    public DayPhase Phase { get; init; }

    /// <summary>Сила теней от главного светила 0..1 (видимость с учётом затмений × фактор дня).</summary>
    public double ShadowStrength01 { get; init; }

    /// <summary>Направление падения тени (против направления на главное светило).</summary>
    public Vector3D ShadowDirection { get; init; }

    /// <summary>Спектральное пропускание атмосферы для главного светила (1,1,1 — вакуум).</summary>
    public LightingRgb AtmosphericTransmission { get; init; } = LightingRgb.White;

    /// <summary>Оптическая толща атмосферы вдоль луча к главному светилу.</summary>
    public double OpticalDepth { get; init; }

    /// <summary>Атмосферная масса (1 — зенит).</summary>
    public double AirMass { get; init; } = 1.0;

    /// <summary>Упрощённая рефракция у горизонта, градусы.</summary>
    public double RefractionDegrees { get; init; }

    /// <summary>Цвет рассеянного неба (линейный RGB).</summary>
    public LightingRgb SkyColor { get; init; }

    /// <summary>Яркость рассеянного неба 0..1 (с учётом яркости светила).</summary>
    public double SkyBrightness01 { get; init; }

    /// <summary>Фактор сумерек 0..1 (0 — день/глубокая ночь).</summary>
    public double Twilight01 { get; init; }

    /// <summary>Рекомендуемая экспозиционная величина EV100 по освещённости: <c>log₂(Ev / 2.5)</c>.</summary>
    public double RecommendedExposureEv { get; init; }

    /// <summary>Рекомендуемая поправка экспозиции относительно солнечного полдня (положительная — ярче).</summary>
    public double ExposureCompensationEv { get; init; }

    /// <summary>Цветовая температура доминирующего звёздного света, К (0 — доминирует локальный источник).</summary>
    public double DominantColorTemperatureK { get; init; }

    /// <summary>Вклады источников, отсортированные по убыванию интенсивности (не более лимита настроек).</summary>
    public IReadOnlyList<LightContribution> Contributions { get; init; } = Array.Empty<LightContribution>();
}
