using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>Сезон северного полушария планеты, определённый по наклону оси и направлению на светило.</summary>
public enum PlanetSeason
{
    /// <summary>Сезон не выражен: ось почти перпендикулярна орбите, полушария освещены одинаково.</summary>
    None,

    /// <summary>Весна в северном полушарии (после весеннего равноденствия).</summary>
    Spring,

    /// <summary>Лето в северном полушарии (подсолнечная точка к северу от экватора).</summary>
    Summer,

    /// <summary>Осень в северном полушарии (после осеннего равноденствия).</summary>
    Autumn,

    /// <summary>Зима в северном полушарии (подсолнечная точка к югу от экватора).</summary>
    Winter,
}

/// <summary>
/// Осевое вращение планеты: наклон оси (obliquity), сидерические сутки, фаза на эпоху и производные
/// величины (солнечные сутки, направление оси, угол поворота).
/// </summary>
/// <remarks>
/// <para>
/// Единицы: углы — радианы (кроме явно градусных полей), время — игровые секунды (κ = 52 596,
/// один земной год = 600 игровых секунд), расстояния не хранятся. Модель чистая и детерминированная:
/// создаётся <see cref="PlanetRotationGenerator"/> из сида планеты, без <see cref="System.Random"/>,
/// дат и обращений к рендеру.
/// </para>
/// <para>
/// Наклон <see cref="ObliquityDegrees"/> измеряется от нормали к орбите. Значения больше 90°
/// означают обратное вращение (как у Венеры 177.4° или Урана 97.8°), поэтому отдельный флаг
/// <see cref="IsRetrograde"/> не хранится, а вычисляется. Ось вращения в эклиптических координатах:
/// <c>n = (sin ε·cos λ, sin ε·sin λ, cos ε)</c>, где λ — <see cref="AxisAzimuthRadians"/>.
/// </para>
/// <para>
/// <see cref="SolarDaySeconds"/> — средние солнечные сутки по проекции угловой скорости на нормаль
/// орбиты: <c>ω_solar = (2π/T_sid)·cos ε − 2π/T_orb</c>. Для приливного захвата
/// (<see cref="TidallyLocked"/>) солнечные сутки бесконечны. Для эллиптической орбиты это средняя
/// величина; мгновенная скорость движения Солнца по небу меняется вместе с истинной аномалией.
/// </para>
/// </remarks>
/// <param name="BodyIndex">Индекс планеты в системе.</param>
/// <param name="Type">Тип планеты (влияет на архетип вращения).</param>
/// <param name="ObliquityDegrees">Наклон оси к нормали орбиты, градусы (0–180).</param>
/// <param name="RotationPeriodSeconds">Сидерический период вращения, игровые секунды (&gt; 0).</param>
/// <param name="EpochRotationRadians">Угол поворота вокруг оси на эпоху t = 0, радианы.</param>
/// <param name="AxisAzimuthRadians">Азимут проекции оси на плоскость орбиты λ, радианы.</param>
/// <param name="OrbitalPeriodSeconds">Период обращения вокруг звезды, игровые секунды (&gt; 0).</param>
/// <param name="SolarDaySeconds">Средние солнечные сутки, игровые секунды; <see cref="double.PositiveInfinity"/> при захвате.</param>
/// <param name="TidallyLocked">Планета приливно захвачена: одно полушарие постоянно обращено к звезде.</param>
/// <param name="Seed">Сид, из которого сгенерировано вращение.</param>
public sealed record PlanetRotationData(
    int BodyIndex,
    PlanetType Type,
    double ObliquityDegrees,
    double RotationPeriodSeconds,
    double EpochRotationRadians,
    double AxisAzimuthRadians,
    double OrbitalPeriodSeconds,
    double SolarDaySeconds,
    bool TidallyLocked,
    ulong Seed)
{
    /// <summary>Обратное вращение: наклон оси больше 90°.</summary>
    public bool IsRetrograde => ObliquityDegrees > 90.0;

    /// <summary>Наклон оси в радианах.</summary>
    public double ObliquityRadians => ObliquityDegrees * (Math.PI / 180.0);

    /// <summary>Угловая скорость собственного вращения, радиан/игровую секунду (всегда положительная).</summary>
    public double RotationRateRadiansPerSecond => Math.Tau / RotationPeriodSeconds;

    /// <summary>
    /// Ось вращения в эклиптических координатах (единичный вектор):
    /// <c>n = (sin ε·cos λ, sin ε·sin λ, cos ε)</c>.
    /// </summary>
    public Vector3D SpinAxis
    {
        get
        {
            double tilt = ObliquityRadians;
            double sinTilt = Math.Sin(tilt);
            return new Vector3D(
                sinTilt * Math.Cos(AxisAzimuthRadians),
                sinTilt * Math.Sin(AxisAzimuthRadians),
                Math.Cos(tilt));
        }
    }

    /// <summary>Угол поворота планеты вокруг собственной оси в момент <paramref name="timeSeconds"/>.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <returns>Угол в радианах, приведённый к [0; 2π).</returns>
    public double RotationAngleAt(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        double angle = EpochRotationRadians + (RotationRateRadiansPerSecond * timeSeconds);
        double wrapped = angle % Math.Tau;
        return wrapped < 0.0 ? wrapped + Math.Tau : wrapped;
    }

    /// <summary>Сидерические сутки в физических часах (умножаем игровые секунды на κ).</summary>
    public double RotationPeriodPhysicalHours
        => RotationPeriodSeconds * ScaleModelV2.SecondsPerGameSecond / 3600.0;

    /// <summary>Средние солнечные сутки в физических часах; бесконечность при захвате.</summary>
    public double SolarDayPhysicalHours
        => double.IsFinite(SolarDaySeconds)
            ? SolarDaySeconds * ScaleModelV2.SecondsPerGameSecond / 3600.0
            : double.PositiveInfinity;
}