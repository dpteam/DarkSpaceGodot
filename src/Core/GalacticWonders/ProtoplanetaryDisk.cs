using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Данные протопланетного диска: стадия, массы, радиусы и вращение.</summary>
/// <remarks>
/// Диск вращается по кеплеровской скорости <c>v(r) = √(μ/r)</c>; период <c>T = 2πr/v</c>.
/// Температура убывает как <c>T(r) = T_inner·(r_inner/r)^0.75</c> (пылевой профиль), поверхностная
/// плотность — как <c>Σ(r) = Σ₀·(r/r_inner)^−1</c>. Значения — детерминированные данные: физика
/// используется как согласованный профиль, а не как численное решение уравнений аккреции.
/// </remarks>
public sealed record ProtoplanetaryDisk
{
    /// <summary>Сид, из которого построен диск.</summary>
    public ulong Seed { get; init; }

    /// <summary>Стадия эволюции диска.</summary>
    public ProtoplanetaryDiskStage Stage { get; init; }

    /// <summary>Вращается ли диск вокруг чёрной дыры (иначе — вокруг звезды).</summary>
    public bool AroundBlackHole { get; init; }

    /// <summary>Центральная масса, M☉ (звезда или чёрная дыра).</summary>
    public double CentralMassSolar { get; init; }

    /// <summary>Внутренний радиус диска, AU.</summary>
    public double InnerRadiusAu { get; init; }

    /// <summary>Внешний радиус диска, AU.</summary>
    public double OuterRadiusAu { get; init; }

    /// <summary>Масса газа, M☉.</summary>
    public double GasMassSolar { get; init; }

    /// <summary>Масса пыли, M☉.</summary>
    public double DustMassSolar { get; init; }

    /// <summary>Возраст диска, млн лет.</summary>
    public double AgeMillionYears { get; init; }

    /// <summary>Период обращения внутреннего края, игровые секунды.</summary>
    public double RotationPeriodAtInnerSeconds { get; init; }

    /// <summary>Температура внутреннего края, K.</summary>
    public double TemperatureAtInnerKelvin { get; init; }

    /// <summary>Ожидаемое число планет после коллапса.</summary>
    public int ResultingPlanetCount { get; init; }

    /// <summary>Цвет диска для будущего слоя представления.</summary>
    public WonderColor Color { get; init; }

    /// <summary>Может ли диск превратиться в звёздную систему на текущей стадии.</summary>
    public bool CanCollapse => Stage is ProtoplanetaryDiskStage.Planetesimal
        or ProtoplanetaryDiskStage.Protoplanet
        or ProtoplanetaryDiskStage.Collapse;

    /// <summary>Кеплерова скорость на радиусе диска, AU/игровую секунду.</summary>
    /// <param name="radiusAu">Радиус, AU; прижимается к [InnerRadiusAu, OuterRadiusAu].</param>
    public double OrbitalSpeedAt(double radiusAu)
    {
        double radius = Math.Clamp(radiusAu, InnerRadiusAu, Math.Max(InnerRadiusAu, OuterRadiusAu));
        return Math.Sqrt((ScaleModelV2.MuSun * CentralMassSolar) / radius);
    }

    /// <summary>Кеплеров период на радиусе диска, игровые секунды.</summary>
    /// <param name="radiusAu">Радиус, AU; прижимается к [InnerRadiusAu, OuterRadiusAu].</param>
    public double OrbitalPeriodAt(double radiusAu)
    {
        double radius = Math.Clamp(radiusAu, InnerRadiusAu, Math.Max(InnerRadiusAu, OuterRadiusAu));
        return Math.Tau * radius / OrbitalSpeedAt(radius);
    }

    /// <summary>Температура на радиусе диска, K (профиль <c>T_inner·(r_in/r)^0.75</c>).</summary>
    /// <param name="radiusAu">Радиус, AU; прижимается к [InnerRadiusAu, OuterRadiusAu].</param>
    public double TemperatureAt(double radiusAu)
    {
        double radius = Math.Clamp(radiusAu, InnerRadiusAu, Math.Max(InnerRadiusAu, OuterRadiusAu));
        return TemperatureAtInnerKelvin * Math.Pow(InnerRadiusAu / radius, 0.75);
    }
}

/// <summary>Результат коллапса протопланетного диска в звёздную систему (только данные).</summary>
/// <param name="Seed">Сид результата.</param>
/// <param name="Star">Спектральный класс/тип центрального тела.</param>
/// <param name="PlanetCount">Число планет будущей системы.</param>
/// <param name="GasGiantCount">Число газовых гигантов.</param>
/// <param name="HasAsteroidBelt">Останется ли астероидный пояс.</param>
/// <param name="AgeMillionYears">Возраст системы, млн лет.</param>
/// <param name="FinalStage">Итоговая стадия диска.</param>
public sealed record DiskCollapseResult(
    ulong Seed,
    SpectralClass Star,
    int PlanetCount,
    int GasGiantCount,
    bool HasAsteroidBelt,
    double AgeMillionYears,
    ProtoplanetaryDiskStage FinalStage);

/// <summary>Детерминированный генератор протопланетных дисков и их коллапса.</summary>
public static class ProtoplanetaryDiskGenerator
{
    /// <summary>Минимальная температура внутреннего края звезды, K.</summary>
    public const double MinStarDiskTemperatureKelvin = 1_200.0;

    /// <summary>Максимальная температура внутреннего края звезды, K.</summary>
    public const double MaxStarDiskTemperatureKelvin = 3_200.0;

    /// <summary>Генерирует диск вокруг звезды или чёрной дыры.</summary>
    /// <param name="seed">Детерминированный сид.</param>
    /// <param name="aroundBlackHole">Вращается ли диск вокруг чёрной дыры (реже и опаснее).</param>
    public static ProtoplanetaryDisk Generate(ulong seed, bool aroundBlackHole = false)
    {
        var random = new DeterministicRandom(GalacticWonderSeeds.For(
            seed,
            GalacticWonderDomain.Wonder,
            aroundBlackHole ? 1UL : 0UL,
            GalacticWonderSeeds.PurposeDisk,
            0));

        ProtoplanetaryDiskStage stage = PickStage(random, aroundBlackHole);
        double centralMass = aroundBlackHole ? 10.0 : 1.0;
        double inner = aroundBlackHole ? random.NextDouble(0.01, 0.20) : random.NextDouble(0.05, 0.80);
        double outer = aroundBlackHole ? random.NextDouble(0.50, 5.00) : random.NextDouble(2.00, 20.00);
        outer = Math.Max(outer, inner * 1.5);
        double gasMass = random.NextDouble(0.001, 0.120);
        double dustMass = gasMass * random.NextDouble(0.01, 0.15);
        double age = aroundBlackHole ? random.NextDouble(0.5, 40.0) : random.NextDouble(0.1, 10.0);
        double innerTemperature = aroundBlackHole
            ? random.NextDouble(4_000.0, 12_000.0)
            : random.NextDouble(MinStarDiskTemperatureKelvin, MaxStarDiskTemperatureKelvin);
        double innerPeriod = Math.Tau * inner / Math.Sqrt((ScaleModelV2.MuSun * centralMass) / inner);
        int planets = aroundBlackHole ? random.NextInt(0, 5) : random.NextInt(1, StarSystemPlanetLimit);
        WonderColor color = aroundBlackHole
            ? new WonderColor(170, 205, 255)
            : new WonderColor(255, 176, 110);

        return new ProtoplanetaryDisk
        {
            Seed = seed,
            Stage = stage,
            AroundBlackHole = aroundBlackHole,
            CentralMassSolar = centralMass,
            InnerRadiusAu = inner,
            OuterRadiusAu = outer,
            GasMassSolar = gasMass,
            DustMassSolar = dustMass,
            AgeMillionYears = age,
            RotationPeriodAtInnerSeconds = innerPeriod,
            TemperatureAtInnerKelvin = innerTemperature,
            ResultingPlanetCount = planets,
            Color = color,
        };
    }

    /// <summary>Превращает диск в данные будущей звёздной системы (без изменения мира).</summary>
    /// <param name="disk">Диск.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="disk"/> равен <see langword="null"/>.</exception>
    public static DiskCollapseResult Collapse(ProtoplanetaryDisk disk)
    {
        ArgumentNullException.ThrowIfNull(disk);
        var random = new DeterministicRandom(GalacticWonderSeeds.For(
            disk.Seed,
            GalacticWonderDomain.Wonder,
            disk.AroundBlackHole ? 1UL : 0UL,
            GalacticWonderSeeds.PurposeDiskCollapse,
            disk.ResultingPlanetCount));

        int planetCount = disk.AroundBlackHole
            ? Math.Clamp(disk.ResultingPlanetCount, 0, 4)
            : Math.Clamp(disk.ResultingPlanetCount, 1, StarSystemPlanetLimit);
        int gasGiants = planetCount == 0 ? 0 : random.NextInt(0, Math.Min(planetCount, 3) + 1);
        bool belt = random.NextBool(0.55);
        double age = disk.AgeMillionYears + random.NextDouble(1.0, 120.0);
        SpectralClass star = disk.AroundBlackHole
            ? SpectralClass.BlackHole
            : PickSpectralClass(random);

        return new DiskCollapseResult(
            disk.Seed,
            star,
            planetCount,
            gasGiants,
            belt,
            age,
            ProtoplanetaryDiskStage.Collapse);
    }

    private const int StarSystemPlanetLimit = 12;

    private static ProtoplanetaryDiskStage PickStage(DeterministicRandom random, bool aroundBlackHole)
    {
        int roll = random.NextInt(100);
        if (aroundBlackHole)
        {
            return roll switch
            {
                < 35 => ProtoplanetaryDiskStage.GasCloud,
                < 70 => ProtoplanetaryDiskStage.DustDisk,
                < 90 => ProtoplanetaryDiskStage.Planetesimal,
                _ => ProtoplanetaryDiskStage.Protoplanet,
            };
        }

        return roll switch
        {
            < 25 => ProtoplanetaryDiskStage.GasCloud,
            < 55 => ProtoplanetaryDiskStage.DustDisk,
            < 78 => ProtoplanetaryDiskStage.Planetesimal,
            < 95 => ProtoplanetaryDiskStage.Protoplanet,
            _ => ProtoplanetaryDiskStage.Collapse,
        };
    }

    private static SpectralClass PickSpectralClass(DeterministicRandom random)
    {
        int roll = random.NextInt(1000);
        return roll switch
        {
            < 3 => SpectralClass.O,
            < 15 => SpectralClass.B,
            < 45 => SpectralClass.A,
            < 100 => SpectralClass.F,
            < 250 => SpectralClass.G,
            < 450 => SpectralClass.K,
            _ => SpectralClass.M,
        };
    }
}