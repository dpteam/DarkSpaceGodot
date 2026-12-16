namespace DarkSpace.Core.Exotic;

/// <summary>
/// Физические и игровые параметры экзотического объекта.
/// </summary>
/// <remarks>
/// <para>
/// Значения по умолчанию — нули/нейтральные (кроме коэффициента эффективности диска и множителя
/// вспышки), поэтому для каждого типа объекта заполняются только относящиеся к нему параметры.
/// Единицы: массы — массы Солнца, радиусы — AU, время — игровые секунды (κ-масштаб V2),
/// температуры — кельвины, светимость — солнечные светимости, плотность — кг/м³.
/// </para>
/// </remarks>
public sealed record ExoticParameters
{
    /// <summary>Собственная (изотропная до модуляции) светимость объекта в солнечных светимостях.</summary>
    public double LuminositySolar { get; init; }

    /// <summary>Эффективная температура поверхности/диска в кельвинах (0 — не задана).</summary>
    public double TemperatureKelvin { get; init; }

    /// <summary>Период вращения в игровых секундах (0 — объект не вращается).</summary>
    public double SpinPeriodGameSeconds { get; init; }

    /// <summary>Начальная фаза вращения 0..1 (доля оборота на эпохе t = 0).</summary>
    public double SpinPhaseAtEpoch { get; init; }

    /// <summary>Наклон магнитной оси к оси вращения, радианы (0..π).</summary>
    public double MagneticAxisTiltRadians { get; init; }

    /// <summary>Полуугол конуса луча, радианы; 0 — лучей нет.</summary>
    public double BeamHalfAngleRadians { get; init; }

    /// <summary>Дополнительный вклад луча в поток в единицах базовой светимости (0 — без луча).</summary>
    public double BeamLuminosityFactor { get; init; }

    /// <summary>Магнитное поле на поверхности, тесла (0 — нет магнитного поля).</summary>
    public double MagneticFieldTesla { get; init; }

    /// <summary>Темп аккреции чёрной дыры, масс Солнца за игровую секунду.</summary>
    public double AccretionRateSolarPerGameSecond { get; init; }

    /// <summary>Внешний радиус аккреционного диска в радиусах Шварцшильда (≥ 3 для ненулевого диска).</summary>
    public double DiskOuterRadiusRs { get; init; }

    /// <summary>Радиационная эффективность аккреции η (доля энергии покоя, уходящая в излучение).</summary>
    public double DiskEfficiency { get; init; } = 0.1;

    /// <summary>Скорость звёздного ветра, км/с.</summary>
    public double StellarWindSpeedKmPerSec { get; init; }

    /// <summary>Плотность звёздного ветра на расстоянии 1 AU, кг/м³.</summary>
    public double StellarWindDensity1AuKgM3 { get; init; }

    /// <summary>Интервал между вспышками звезды, игровые секунды (0 — вспышек нет).</summary>
    public double FlareIntervalGameSeconds { get; init; }

    /// <summary>Длительность вспышки, игровые секунды.</summary>
    public double FlareDurationGameSeconds { get; init; }

    /// <summary>Начальная фаза цикла вспышек 0..1.</summary>
    public double FlarePhase { get; init; }

    /// <summary>Пиковый множитель светимости во время вспышки (1 — без усиления).</summary>
    public double FlareMultiplier { get; init; } = 1.0;

    /// <summary>Плотность атмосферы на опорном радиусе газового гиганта, кг/м³.</summary>
    public double AtmosphereSurfaceDensityKgM3 { get; init; }

    /// <summary>Высота однородной атмосферы газового гиганта, км.</summary>
    public double AtmosphereScaleHeightKm { get; init; }

    /// <summary>Внешняя граница атмосферы в долях радиуса объекта (1 — без атмосферы).</summary>
    public double AtmosphereTopRadiusFactor { get; init; } = 1.0;
}
