using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Lighting;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Детерминированная геометрия освещения планеты: подсолнечная точка, высота светила, день/ночь,
/// терминатор, местное солнечное время и сезон.
/// </summary>
/// <remarks>
/// <para>
/// Модель чистая и не зависит от Godot. На вход — <see cref="PlanetRotationData"/>, положение планеты
/// в инерциальной системе (AU, звезда в начале координат) и игровое время. На выход — углы и факторы
/// для света, шейдеров, карты и поверхности. Одинаковые входы всегда дают одинаковый результат.
/// </para>
/// <para>
/// Соглашения: широта +90° — северный полюс (положительное направление оси вращения), долгота
/// отсчитывается на восток, местное солнечное время 12:00 в подсолнечной точке. Высота светила
/// <c>e = asin(dot(n, s))</c>, где <c>n</c> — нормаль поверхности, <c>s</c> — единичное направление
/// на звезду. Терминатор — множество точек с <c>e = 0</c>; фаза и фактор дня переиспользуют
/// <see cref="AtmosphericLighting"/>, чтобы свет на карте и на поверхности считался одинаково.
/// </para>
/// </remarks>
public static class PlanetIllumination
{
    /// <summary>Ширина сумеречной полосы по умолчанию, градусы (как в планетных шейдерах).</summary>
    public const double DefaultTwilightWidthDegrees = 6.0;

    private const double DegreesPerRadian = 180.0 / Math.PI;
    private const double RadiansPerDegree = Math.PI / 180.0;
    private const double MinDirectionLength = 1.0e-12;

    /// <summary>Единичное направление от центра планеты на звезду (звезда в начале координат).</summary>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <returns>Единичный вектор; если планета в начале координат, возвращается (1, 0, 0).</returns>
    public static Vector3D SunDirection(Vector3D planetPositionAu)
    {
        double length = planetPositionAu.Length;
        if (!double.IsFinite(length) || length <= MinDirectionLength)
        {
            return new Vector3D(1.0, 0.0, 0.0);
        }

        return new Vector3D(
            -planetPositionAu.X / length,
            -planetPositionAu.Y / length,
            -planetPositionAu.Z / length);
    }

    /// <summary>Единичная нормаль поверхности в заданной точке планеты в инерциальных координатах.</summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="latitudeDegrees">Планетографическая широта, градусы (−90…+90).</param>
    /// <param name="longitudeDegrees">Планетографическая долгота, градусы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="rotation"/> равен <see langword="null"/>.</exception>
    public static Vector3D SurfaceNormal(
        PlanetRotationData rotation,
        double timeSeconds,
        double latitudeDegrees,
        double longitudeDegrees)
    {
        ArgumentNullException.ThrowIfNull(rotation);
        double latitude = (double.IsFinite(latitudeDegrees) ? Math.Clamp(latitudeDegrees, -90.0, 90.0) : 0.0) * RadiansPerDegree;
        double longitude = double.IsFinite(longitudeDegrees) ? longitudeDegrees * RadiansPerDegree : 0.0;
        GetEquatorBasis(rotation.SpinAxis, out Vector3D east, out Vector3D north);

        double cosLatitude = Math.Cos(latitude);
        double spin = rotation.RotationAngleAt(timeSeconds);
        double angle = longitude + spin;
        double x = cosLatitude * Math.Cos(angle);
        double y = cosLatitude * Math.Sin(angle);
        double z = Math.Sin(latitude);
        return ((east * x) + (north * y) + (rotation.SpinAxis * z)).Normalized();
    }

    /// <summary>Высота светила над местным горизонтом в точке, градусы (−90…+90).</summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="latitudeDegrees">Широта, градусы.</param>
    /// <param name="longitudeDegrees">Долгота, градусы.</param>
    public static double SolarElevationDegrees(
        PlanetRotationData rotation,
        Vector3D planetPositionAu,
        double timeSeconds,
        double latitudeDegrees,
        double longitudeDegrees)
    {
        Vector3D normal = SurfaceNormal(rotation, timeSeconds, latitudeDegrees, longitudeDegrees);
        Vector3D sun = SunDirection(planetPositionAu);
        double cosine = Math.Clamp(Vector3D.Dot(normal, sun), -1.0, 1.0);
        return Math.Asin(cosine) * DegreesPerRadian;
    }

    /// <summary>Фаза суток по высоте светила (ночь, сумерки, день).</summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="latitudeDegrees">Широта, градусы.</param>
    /// <param name="longitudeDegrees">Долгота, градусы.</param>
    public static DayPhase PhaseAt(
        PlanetRotationData rotation,
        Vector3D planetPositionAu,
        double timeSeconds,
        double latitudeDegrees,
        double longitudeDegrees)
        => AtmosphericLighting.PhaseForElevation(
            SolarElevationDegrees(rotation, planetPositionAu, timeSeconds, latitudeDegrees, longitudeDegrees));

    /// <summary>Фактор дня 0..1 по высоте светила и ширине сумерек (0 — ночь, 1 — день).</summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="latitudeDegrees">Широта, градусы.</param>
    /// <param name="longitudeDegrees">Долгота, градусы.</param>
    /// <param name="twilightWidthDegrees">Ширина сумерек, градусы.</param>
    public static double DayFactorAt(
        PlanetRotationData rotation,
        Vector3D planetPositionAu,
        double timeSeconds,
        double latitudeDegrees,
        double longitudeDegrees,
        double twilightWidthDegrees = DefaultTwilightWidthDegrees)
        => AtmosphericLighting.SurfaceDayFactor01(
            SolarElevationDegrees(rotation, planetPositionAu, timeSeconds, latitudeDegrees, longitudeDegrees),
            twilightWidthDegrees);

    /// <summary>Подсолнечная широта, градусы: <c>asin(dot(s, n))</c>, где n — ось вращения.</summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <returns>Широта в диапазоне [−ε; +ε], где ε — наклон оси.</returns>
    public static double SubsolarLatitudeDegrees(PlanetRotationData rotation, Vector3D planetPositionAu)
    {
        ArgumentNullException.ThrowIfNull(rotation);
        Vector3D sun = SunDirection(planetPositionAu);
        double sine = Math.Clamp(Vector3D.Dot(sun, rotation.SpinAxis), -1.0, 1.0);
        return Math.Asin(sine) * DegreesPerRadian;
    }

    /// <summary>Подсолнечная долгота в системе планеты, градусы [0; 360).</summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static double SubsolarLongitudeDegrees(
        PlanetRotationData rotation,
        Vector3D planetPositionAu,
        double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(rotation);
        Vector3D sun = SunDirection(planetPositionAu);
        GetEquatorBasis(rotation.SpinAxis, out Vector3D east, out Vector3D north);
        double angle = Math.Atan2(Vector3D.Dot(sun, north), Vector3D.Dot(sun, east));
        angle -= rotation.RotationAngleAt(timeSeconds);
        return WrapDegrees(angle * DegreesPerRadian);
    }

    /// <summary>
    /// Местное солнечное время в точке, часы [0; 24). 12:00 — подсолнечная точка, 00:00 — полночь.
    /// </summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="longitudeDegrees">Долгота точки, градусы.</param>
    public static double LocalSolarTimeHours(
        PlanetRotationData rotation,
        Vector3D planetPositionAu,
        double timeSeconds,
        double longitudeDegrees)
    {
        double subsolar = SubsolarLongitudeDegrees(rotation, planetPositionAu, timeSeconds);
        double hourAngle = WrapSignedDegrees((double.IsFinite(longitudeDegrees) ? longitudeDegrees : 0.0) - subsolar);
        double hours = 12.0 + (hourAngle / 15.0);
        double wrapped = hours % 24.0;
        return wrapped < 0.0 ? wrapped + 24.0 : wrapped;
    }

    /// <summary>
    /// Сезон северного полушария по фазе подсолнечной точки относительно оси вращения.
    /// </summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <returns>
    /// <see cref="PlanetSeason.None"/>, если наклон меньше 2°; иначе весна/лето/осень/зима
    /// северного полушария.
    /// </returns>
    public static PlanetSeason NorthernSeason(PlanetRotationData rotation, Vector3D planetPositionAu)
    {
        ArgumentNullException.ThrowIfNull(rotation);
        double tilt = Math.Abs(Math.Sin(rotation.ObliquityRadians));
        if (tilt < 0.035)
        {
            // Наклон меньше ~2°: сезоны неразличимы, не выдаём ложную точность.
            return PlanetSeason.None;
        }

        Vector3D sun = SunDirection(planetPositionAu);
        Vector3D axis = rotation.SpinAxis;
        Vector3D projected = axis - new Vector3D(0.0, 0.0, axis.Z);
        if (projected.Length <= MinDirectionLength)
        {
            return PlanetSeason.None;
        }

        Vector3D meridian = projected.Normalized();
        Vector3D quadrature = Vector3D.Cross(new Vector3D(0.0, 0.0, 1.0), meridian).Normalized();
        double phase = Math.Atan2(Vector3D.Dot(sun, quadrature), Vector3D.Dot(sun, meridian));
        double wrapped = phase % Math.Tau;
        if (wrapped < 0.0)
        {
            wrapped += Math.Tau;
        }

        // 0 — летнее солнцестояние северного полушария, π/2 — осеннее равноденствие,
        // π — зимнее солнцестояние, 3π/2 — весеннее равноденствие.
        if (wrapped < Math.PI * 0.5)
        {
            return PlanetSeason.Summer;
        }

        if (wrapped < Math.PI)
        {
            return PlanetSeason.Autumn;
        }

        return wrapped < Math.PI * 1.5 ? PlanetSeason.Winter : PlanetSeason.Spring;
    }

    /// <summary>
    /// Строит низкодетальную карту день/ночь (широта × долгота) для карты планеты и отладки.
    /// </summary>
    /// <param name="rotation">Модель вращения планеты.</param>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="width">Ширина сетки по долготе (≥ 1).</param>
    /// <param name="height">Высота сетки по широте (≥ 1).</param>
    /// <param name="twilightWidthDegrees">Ширина сумерек, градусы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="rotation"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если размеры сетки меньше 1.</exception>
    public static PlanetDayNightGrid BuildDayNightGrid(
        PlanetRotationData rotation,
        Vector3D planetPositionAu,
        double timeSeconds,
        int width,
        int height,
        double twilightWidthDegrees = DefaultTwilightWidthDegrees)
    {
        ArgumentNullException.ThrowIfNull(rotation);
        if (width < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "Ширина сетки должна быть не меньше 1.");
        }

        if (height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "Высота сетки должна быть не меньше 1.");
        }

        var cells = new double[width * height];
        double illuminated = 0.0;
        double totalWeight = 0.0;
        for (int row = 0; row < height; row++)
        {
            // Строка 0 — северный полюс, последняя — южный.
            double latitude = 90.0 - (180.0 * row / Math.Max(1, height - 1));
            double weight = Math.Max(0.0, Math.Cos(latitude * RadiansPerDegree));
            for (int column = 0; column < width; column++)
            {
                double longitude = 360.0 * column / width;
                double dayFactor = DayFactorAt(
                    rotation,
                    planetPositionAu,
                    timeSeconds,
                    latitude,
                    longitude,
                    twilightWidthDegrees);
                cells[(row * width) + column] = dayFactor;
                illuminated += dayFactor * weight;
                totalWeight += weight;
            }
        }

        double fraction = totalWeight > 0.0 ? illuminated / totalWeight : 0.0;
        return new PlanetDayNightGrid(
            width,
            height,
            cells,
            SubsolarLatitudeDegrees(rotation, planetPositionAu),
            SubsolarLongitudeDegrees(rotation, planetPositionAu, timeSeconds),
            fraction);
    }

    /// <summary>
    /// Направление на звезду в плоскости карты (X вправо, Y вверх) для терминатора на маркере.
    /// </summary>
    /// <param name="planetPositionAu">Положение планеты, AU.</param>
    /// <returns>Единичный вектор; если планета в начале координат, возвращается (1, 0).</returns>
    public static Vector2D MapSunDirection(Vector3D planetPositionAu)
    {
        Vector3D sun = SunDirection(planetPositionAu);
        double length = Math.Sqrt((sun.X * sun.X) + (sun.Y * sun.Y));
        return length > MinDirectionLength
            ? new Vector2D(sun.X / length, sun.Y / length)
            : new Vector2D(1.0, 0.0);
    }

    private static void GetEquatorBasis(Vector3D axis, out Vector3D east, out Vector3D north)
    {
        // east = Z × n (линия узлов), north = n × east. При наклоне 0/180° базис вырождается,
        // поэтому берём произвольное, но детерминированное направление.
        Vector3D cross = Vector3D.Cross(new Vector3D(0.0, 0.0, 1.0), axis);
        east = cross.Length > MinDirectionLength ? cross.Normalized() : new Vector3D(1.0, 0.0, 0.0);
        north = Vector3D.Cross(axis, east).Normalized();
    }

    private static double WrapDegrees(double degrees)
    {
        double wrapped = degrees % 360.0;
        return wrapped < 0.0 ? wrapped + 360.0 : wrapped;
    }

    private static double WrapSignedDegrees(double degrees)
    {
        double wrapped = WrapDegrees(degrees);
        return wrapped > 180.0 ? wrapped - 360.0 : wrapped;
    }
}

/// <summary>
/// Низкодетальная карта день/ночь планеты: фактор дня 0..1 по узлам сетки широта × долгота.
/// </summary>
/// <remarks>
/// Строка 0 — северный полюс (+90°), последняя строка — южный (−90°), столбцы идут с запада на
/// восток (0…360°). Значения 0 — ночь, 1 — день, промежуточные — сумерки. Это чистые данные для
/// карты планеты, мини-терминатора в UI и проверок в тестах; на снимок симуляции они не влияют.
/// </remarks>
public sealed class PlanetDayNightGrid
{
    private readonly double[] _cells;

    /// <summary>Создаёт карту день/ночь из готовых значений.</summary>
    /// <param name="width">Ширина по долготе.</param>
    /// <param name="height">Высота по широте.</param>
    /// <param name="cells">Значения факторов дня (width × height).</param>
    /// <param name="subsolarLatitudeDegrees">Подсолнечная широта, градусы.</param>
    /// <param name="subsolarLongitudeDegrees">Подсолнечная долгота, градусы.</param>
    /// <param name="illuminatedFraction01">Средняя доля освещённой площади 0..1.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="cells"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если длина массива не равна width × height.</exception>
    public PlanetDayNightGrid(
        int width,
        int height,
        double[] cells,
        double subsolarLatitudeDegrees,
        double subsolarLongitudeDegrees,
        double illuminatedFraction01)
    {
        ArgumentNullException.ThrowIfNull(cells);
        if (width < 1 || height < 1 || cells.Length != width * height)
        {
            throw new ArgumentException("Размер массива карты день/ночь не совпадает с width × height.", nameof(cells));
        }

        Width = width;
        Height = height;
        _cells = cells;
        SubsolarLatitudeDegrees = subsolarLatitudeDegrees;
        SubsolarLongitudeDegrees = subsolarLongitudeDegrees;
        IlluminatedFraction01 = illuminatedFraction01;
    }

    /// <summary>Ширина сетки по долготе.</summary>
    public int Width { get; }

    /// <summary>Высота сетки по широте.</summary>
    public int Height { get; }

    /// <summary>Подсолнечная широта, градусы.</summary>
    public double SubsolarLatitudeDegrees { get; }

    /// <summary>Подсолнечная долгота, градусы.</summary>
    public double SubsolarLongitudeDegrees { get; }

    /// <summary>Средняя доля освещённой площади 0..1 (взвешена по cos широты; для сферы ≈ 0.5).</summary>
    public double IlluminatedFraction01 { get; }

    /// <summary>Фактор дня в узле сетки (0 — ночь, 1 — день).</summary>
    /// <param name="row">Строка (0 — север).</param>
    /// <param name="column">Столбец (0 — долгота 0°).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне сетки.</exception>
    public double Cell(int row, int column)
    {
        if (row < 0 || row >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(row), row, "Строка вне сетки.");
        }

        if (column < 0 || column >= Width)
        {
            throw new ArgumentOutOfRangeException(nameof(column), column, "Столбец вне сетки.");
        }

        return _cells[(row * Width) + column];
    }
}