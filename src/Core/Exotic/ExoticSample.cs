using DarkSpace.Core.Data;

namespace DarkSpace.Core.Exotic;

/// <summary>
/// Полный детерминированный срез физики экзотического объекта в точке пространства и момент времени.
/// </summary>
/// <remarks>
/// Результат <see cref="ExoticPhysics.SampleAt(ExoticObjectDefinition, Vector3D, double)"/>:
/// содержит гравитацию, приливный тензор, радиацию и дозу, пульсарную фазу/луч, параметры диска,
/// атмосферы и ветра, а также итоговые флаги и уровень опасности. Все поля — чистые значения
/// (record с value equality), пригодные для HUD, тестов и будущего снимка без привязки к движку.
/// </remarks>
public sealed record ExoticSample
{
    /// <summary>Идентификатор определения из каталога.</summary>
    public string DefinitionId { get; init; } = string.Empty;

    /// <summary>Тип объекта.</summary>
    public ExoticObjectKind Kind { get; init; }

    /// <summary>Позиция точки относительно центра объекта, AU.</summary>
    public Vector3D RelativePositionAu { get; init; }

    /// <summary>Расстояние до центра объекта, AU.</summary>
    public double DistanceAu { get; init; }

    /// <summary>Высота над опорной поверхностью (<see cref="SurfaceRadiusAu"/>), AU; может быть отрицательной.</summary>
    public double AltitudeAu { get; init; }

    /// <summary>Опорный радиус поверхности (для чёрной дыры — горизонт), AU.</summary>
    public double SurfaceRadiusAu { get; init; }

    /// <summary>Вектор гравитационного ускорения в точке (к центру объекта), AU/с².</summary>
    public Vector3D GravityAcceleration { get; init; }

    /// <summary>Модуль гравитационного ускорения, AU/с².</summary>
    public double GravityMagnitudeAuS2 { get; init; }

    /// <summary>Гравитационное ускорение в земных g (g⊕ = 0.1816013 AU/с²).</summary>
    public double GravityG { get; init; }

    /// <summary>Приливный тензор в точке.</summary>
    public ExoticTidalTensor TidalTensor { get; init; }

    /// <summary>Максимальное приливное ускорение поперёк корабля длиной по умолчанию, AU/с².</summary>
    public double TidalAccelerationAuS2 { get; init; }

    /// <summary>Приливное ускорение поперёк корабля в земных g.</summary>
    public double TidalAccelerationG { get; init; }

    /// <summary>Полный поток радиации с учётом модуляции вспышкой/лучом, Вт/м².</summary>
    public double RadiationFluxWPerM2 { get; init; }

    /// <summary>Мощность поглощённой дозы, Зв за игровую секунду.</summary>
    public double DoseRateSvPerGameSecond { get; init; }

    /// <summary>Фаза вращения компактного объекта 0..1 (0 — если объект не вращается).</summary>
    public double PulsePhase { get; init; }

    /// <summary>Видимость луча для наблюдателя в данной точке 0..1.</summary>
    public double BeamVisibility { get; init; }

    /// <summary>Интенсивность вспышки активной звезды 0..1.</summary>
    public double FlareIntensity01 { get; init; }

    /// <summary>Индукция магнитного поля в точке (диполь), тесла.</summary>
    public double MagneticFieldTesla { get; init; }

    /// <summary>Локальная температура аккреционного диска в точке (0 вне диска), К.</summary>
    public double DiskTemperatureKelvin { get; init; }

    /// <summary>Пиковая температура аккреционного диска (0 без диска), К.</summary>
    public double DiskPeakTemperatureKelvin { get; init; }

    /// <summary>Цвет аккреционного диска по локальной температуре (чёрный вне диска).</summary>
    public ExoticColor DiskColor { get; init; } = ExoticColor.Black;

    /// <summary>Плотность атмосферы газового гиганта в точке, кг/м³ (0 вне атмосферы).</summary>
    public double AtmosphereDensityKgM3 { get; init; }

    /// <summary>Давление атмосферы газового гиганта в точке, Па.</summary>
    public double AtmospherePressurePascal { get; init; }

    /// <summary>Плотность звёздного ветра в точке, кг/м³.</summary>
    public double StellarWindDensityKgM3 { get; init; }

    /// <summary>Динамическое давление звёздного ветра ρ·v², Па.</summary>
    public double StellarWindPressurePascal { get; init; }

    /// <summary>Точка находится внутри атмосферы газового гиганта (в пределах внешней границы).</summary>
    public bool InsideAtmosphere { get; init; }

    /// <summary>Точка находится на горизонте событий или внутри него.</summary>
    public bool InsideHorizon { get; init; }

    /// <summary>Набор действующих опасностей в точке.</summary>
    public ExoticHazardFlags HazardFlags { get; init; }

    /// <summary>Итоговый уровень опасности в точке.</summary>
    public ExoticHazardLevel HazardLevel { get; init; }
}
