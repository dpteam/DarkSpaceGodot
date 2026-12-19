using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Детерминированный генератор осевого вращения планет: наклон оси, сидерические и солнечные сутки.
/// </summary>
/// <remarks>
/// <para>
/// Архетипы вращения взяты из реальных тел Солнечной системы: газовые гиганты вращаются быстро
/// (Юпитер ≈ 9.9 ч, Сатурн ≈ 10.7 ч), каменистые планеты — умеренно (Земля ≈ 23.9 ч, Марс ≈ 24.6 ч),
/// часть планет — медленно или обратно (Венера ≈ 243 сут обратно, Уран ≈ 17.2 ч при наклоне 97.8°).
/// Периоды задаются в физических часах и переводятся в игровые секунды делением на κ
/// (<see cref="ScaleModelV2.SecondsPerGameSecond"/>), поэтому сутки и орбиты остаются в одной
/// системе времени: один земной год = 600 игровых секунд.
/// </para>
/// <para>
/// Детерминирован: зависит только от сида планеты, её типа, периода обращения и большой полуоси.
/// Никаких <see cref="System.Random"/>, <c>DateTime</c>, <see cref="Guid"/> и <c>GetHashCode</c>.
/// Генерация не участвует в снимке симуляции и не меняет golden.
/// </para>
/// <para>
/// Приливный захват (<see cref="TidallyLockedMaxSemiMajorAxisAu"/>) включается только для близких
/// планет: сидерические сутки равны периоду обращения, наклон близок к нулю, солнечные сутки
/// бесконечны (постоянный день на одном полушарии и постоянная ночь на другом).
/// </para>
/// </remarks>
public static class PlanetRotationGenerator
{
    /// <summary>Тег сида вращения планеты (производный от сида планеты).</summary>
    public const string RotationSeedTag = "planet-rotation-v1";

    /// <summary>
    /// Большая полуось, ниже которой планета считается приливно захваченной, AU.
    /// </summary>
    public const double TidallyLockedMaxSemiMajorAxisAu = 0.35;

    /// <summary>Минимальный наклон оси, градусы.</summary>
    public const double MinObliquityDegrees = 0.0;

    /// <summary>Максимальный наклон оси, градусы.</summary>
    public const double MaxObliquityDegrees = 180.0;

    /// <summary>
    /// Создаёт вращение для тела системы. Для приливного захвата фаза вращения совпадает со средней
    /// аномалией орбиты, чтобы на эпоху к звезде было обращено одно и то же полушарие.
    /// </summary>
    /// <param name="body">Тело системы (планета, орбита, сид).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="body"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры орбиты или планеты некорректны.</exception>
    public static PlanetRotationData Generate(SystemBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Generate(
            body.Index,
            body.Planet.Type,
            body.Planet.Seed,
            body.Orbit.PeriodSeconds,
            body.Orbit.SemiMajorAxis,
            body.Orbit.MeanAnomalyAtEpoch);
    }

    /// <summary>
    /// Создаёт вращение по явным параметрам (удобно для тестов и процедурных тел без полной модели).
    /// </summary>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <param name="type">Тип планеты.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="orbitalPeriodSeconds">Период обращения, игровые секунды (&gt; 0).</param>
    /// <param name="semiMajorAxisAu">Большая полуось, AU (&gt; 0).</param>
    /// <param name="meanAnomalyAtEpoch">Средняя аномалия на эпоху, радианы (для приливного захвата).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если период, полуось или аномалия некорректны.</exception>
    public static PlanetRotationData Generate(
        int bodyIndex,
        PlanetType type,
        ulong planetSeed,
        double orbitalPeriodSeconds,
        double semiMajorAxisAu,
        double meanAnomalyAtEpoch = 0.0)
    {
        if (bodyIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bodyIndex), bodyIndex, "Индекс тела не может быть отрицательным.");
        }

        if (!double.IsFinite(orbitalPeriodSeconds) || orbitalPeriodSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(orbitalPeriodSeconds), orbitalPeriodSeconds, "Период обращения должен быть положительным и конечным.");
        }

        if (!double.IsFinite(semiMajorAxisAu) || semiMajorAxisAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(semiMajorAxisAu), semiMajorAxisAu, "Большая полуось должна быть положительной и конечной.");
        }

        if (!double.IsFinite(meanAnomalyAtEpoch))
        {
            throw new ArgumentOutOfRangeException(nameof(meanAnomalyAtEpoch), meanAnomalyAtEpoch, "Средняя аномалия должна быть конечной.");
        }

        ulong seed = SeedHelper.Combine(planetSeed, RotationSeedTag, (ulong)bodyIndex);
        var random = new DeterministicRandom(seed);

        bool tidallyLocked = semiMajorAxisAu <= TidallyLockedMaxSemiMajorAxisAu;
        double obliquityDegrees = tidallyLocked
            ? 0.0
            : GenerateObliquityDegrees(type, random);
        double rotationPeriodSeconds = tidallyLocked
            ? orbitalPeriodSeconds
            : PhysicalHoursToGameSeconds(GenerateSiderealHours(type, random));
        double axisAzimuth = Math.Round(random.NextDouble(0.0, Math.Tau), 6);
        double epochRotation = tidallyLocked
            ? WrapTwoPi(meanAnomalyAtEpoch)
            : Math.Round(random.NextDouble(0.0, Math.Tau), 6);
        double solarDay = ComputeSolarDaySeconds(obliquityDegrees, rotationPeriodSeconds, orbitalPeriodSeconds);

        return new PlanetRotationData(
            bodyIndex,
            type,
            obliquityDegrees,
            rotationPeriodSeconds,
            epochRotation,
            axisAzimuth,
            orbitalPeriodSeconds,
            solarDay,
            tidallyLocked,
            seed);
    }

    /// <summary>
    /// Создаёт вращение для всех тел модели системы (детерминированно, в порядке индексов).
    /// </summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public static PlanetRotationSet GenerateAll(StarSystemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var items = new PlanetRotationData[model.BodyCount];
        for (int i = 0; i < model.BodyCount; i++)
        {
            items[i] = Generate(model.Body(i));
        }

        return new PlanetRotationSet(items);
    }

    /// <summary>
    /// Средние солнечные сутки по наклону, сидерическому и орбитальному периодам, игровые секунды.
    /// </summary>
    /// <param name="obliquityDegrees">Наклон оси, градусы.</param>
    /// <param name="rotationPeriodSeconds">Сидерический период, игровые секунды.</param>
    /// <param name="orbitalPeriodSeconds">Период обращения, игровые секунды.</param>
    /// <returns>Солнечные сутки; <see cref="double.PositiveInfinity"/>, если вращение синхронно орбите.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если периоды не положительны или наклон не конечен.</exception>
    public static double ComputeSolarDaySeconds(
        double obliquityDegrees,
        double rotationPeriodSeconds,
        double orbitalPeriodSeconds)
    {
        if (!double.IsFinite(obliquityDegrees))
        {
            throw new ArgumentOutOfRangeException(nameof(obliquityDegrees), obliquityDegrees, "Наклон оси должен быть конечным.");
        }

        if (!double.IsFinite(rotationPeriodSeconds) || rotationPeriodSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(rotationPeriodSeconds), rotationPeriodSeconds, "Сидерический период должен быть положительным и конечным.");
        }

        if (!double.IsFinite(orbitalPeriodSeconds) || orbitalPeriodSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(orbitalPeriodSeconds), orbitalPeriodSeconds, "Период обращения должен быть положительным и конечным.");
        }

        // Проекция собственной угловой скорости на нормаль орбиты: cos ε · 2π/T_sid.
        double spinProjected = Math.Cos(obliquityDegrees * (Math.PI / 180.0)) * (Math.Tau / rotationPeriodSeconds);
        double orbital = Math.Tau / orbitalPeriodSeconds;
        double relative = spinProjected - orbital;
        if (Math.Abs(relative) < 1.0e-12)
        {
            return double.PositiveInfinity;
        }

        return Math.Tau / Math.Abs(relative);
    }

    private static double GenerateObliquityDegrees(PlanetType type, DeterministicRandom random)
    {
        (double min, double max) = type switch
        {
            PlanetType.GasGiant => (0.5, 30.0),
            PlanetType.Ice => (5.0, 45.0),
            PlanetType.Oceanic => (10.0, 32.0),
            PlanetType.Jungle => (5.0, 30.0),
            PlanetType.Desert => (8.0, 35.0),
            PlanetType.Volcanic => (0.0, 25.0),
            PlanetType.Toxic => (3.0, 40.0),
            PlanetType.Radioactive => (2.0, 30.0),
            PlanetType.Rocky => (0.0, 35.0),
            _ => (0.0, 60.0),
        };

        double value = random.NextDouble(min, max);

        // Редкие экстремальные наклоны: Уран (газовый гигант) и Венера (каменистая, обратное вращение).
        double extremeChance = type switch
        {
            PlanetType.GasGiant => 0.04,
            PlanetType.Rocky or PlanetType.Desert or PlanetType.Toxic => 0.04,
            PlanetType.Exotic => 0.12,
            _ => 0.02,
        };

        if (random.NextDouble() < extremeChance)
        {
            value = type == PlanetType.GasGiant
                ? random.NextDouble(85.0, 110.0)
                : random.NextDouble(145.0, 179.0);
        }

        return Math.Round(Math.Clamp(value, MinObliquityDegrees, MaxObliquityDegrees), 2);
    }

    private static double GenerateSiderealHours(PlanetType type, DeterministicRandom random)
    {
        double hours = type switch
        {
            PlanetType.GasGiant => LogUniform(random, 8.0, 18.0),
            PlanetType.Ice => LogUniform(random, 10.0, 40.0),
            PlanetType.Oceanic => LogUniform(random, 16.0, 30.0),
            PlanetType.Jungle => LogUniform(random, 18.0, 36.0),
            PlanetType.Desert => LogUniform(random, 20.0, 42.0),
            PlanetType.Volcanic => LogUniform(random, 28.0, 120.0),
            PlanetType.Radioactive => LogUniform(random, 18.0, 60.0),
            PlanetType.Exotic => LogUniform(random, 6.0, 200.0),
            PlanetType.Toxic => LogUniform(random, 80.0, 900.0),
            PlanetType.Rocky => RockyHours(random),
            _ => LogUniform(random, 18.0, 60.0),
        };

        return Math.Round(hours, 3);
    }

    private static double RockyHours(DeterministicRandom random)
    {
        // Большинство каменистых планет похожи на Землю/Марс, редкие — на Венеру (очень медленно).
        double roll = random.NextDouble();
        if (roll < 0.02)
        {
            return LogUniform(random, 500.0, 5000.0);
        }

        if (roll < 0.08)
        {
            return LogUniform(random, 100.0, 500.0);
        }

        return LogUniform(random, 16.0, 50.0);
    }

    private static double LogUniform(DeterministicRandom random, double min, double max)
        => Math.Exp(Math.Log(min) + (random.NextDouble() * (Math.Log(max) - Math.Log(min))));

    private static double PhysicalHoursToGameSeconds(double hours)
        => hours * 3600.0 / ScaleModelV2.SecondsPerGameSecond;

    private static double WrapTwoPi(double radians)
    {
        double wrapped = radians % Math.Tau;
        return wrapped < 0.0 ? wrapped + Math.Tau : wrapped;
    }
}

/// <summary>Набор вращений всех тел одной звёздной системы (чистые данные, без Godot).</summary>
public sealed class PlanetRotationSet
{
    private readonly PlanetRotationData[] _bodies;

    /// <summary>Создаёт набор из готового массива (по индексу тела).</summary>
    /// <param name="bodies">Вращения тел.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="bodies"/> равен <see langword="null"/>.</exception>
    public PlanetRotationSet(PlanetRotationData[] bodies)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        _bodies = bodies;
    }

    /// <summary>Количество тел в наборе.</summary>
    public int Count => _bodies.Length;

    /// <summary>Все вращения в порядке индексов тел.</summary>
    public IReadOnlyList<PlanetRotationData> Bodies => _bodies;

    /// <summary>Возвращает вращение тела по индексу.</summary>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public PlanetRotationData Body(int bodyIndex)
    {
        if (bodyIndex < 0 || bodyIndex >= _bodies.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bodyIndex), bodyIndex, $"Нет вращения для тела {bodyIndex}.");
        }

        return _bodies[bodyIndex];
    }
}