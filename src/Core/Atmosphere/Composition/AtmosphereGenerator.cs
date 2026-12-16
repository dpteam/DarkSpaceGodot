using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Биом/климатическая поправка к атмосфере планеты (уточняет пресет по типу планеты).</summary>
public enum AtmosphereBiome
{
    /// <summary>Автоматически по типу планеты.</summary>
    Auto = 0,

    /// <summary>Умеренный (базовый климат типа планеты).</summary>
    Temperate = 1,

    /// <summary>Океанический/влажный (повышенные пары воды).</summary>
    Ocean = 2,

    /// <summary>Джунгли (тёплый влажный, повышенные O2/H2O/CO2).</summary>
    Jungle = 3,

    /// <summary>Пустынный/засушливый (тонкая CO2-атмосфера с пылью).</summary>
    Desert = 4,

    /// <summary>Ледяной/криогенный (холодная тонкая атмосфера, ледяные облака).</summary>
    Ice = 5,

    /// <summary>Лавовый/вулканический (SO2, пепел, пеплопад).</summary>
    Lava = 6,

    /// <summary>Кислотный (сернокислотные облака и кислотные дожди либо закисленный землеподобный мир).</summary>
    Acid = 7,

    /// <summary>Бесплодный (безвоздушный мир).</summary>
    Barren = 8,

    /// <summary>Экзотический (фотохимические дымки, метан, пары металлов).</summary>
    Exotic = 9,
}

/// <summary>
/// Детерминированный генератор состава атмосферы по сидам, типу планеты и биому.
/// </summary>
/// <remarks>
/// <para>
/// Генерация зависит только от <c>(worldSeed, planetSeed, planetType, biome)</c>: сиды смешиваются
/// через <see cref="SeedHelper"/> и <see cref="DeterministicRandom"/> (SplitMix64), без состояния,
/// часов и системного генератора случайных чисел. Одинаковые входы всегда дают одинаковую колонку.
/// </para>
/// <para>
/// Физическая согласованность: значимый кислород (≥ 15 %) бывает только на мирах с жизнью/фотосинтезом
/// (океанические и джунглевые типы), на остальных O2 — не более следовых 0.2 %; сернокислотные облака
/// появляются лишь при SO2 + парах воды и H2SO4 в холодном облачном слое; метановые облака — при холоде
/// и CH4 ≥ 1 %; аммиачные — на газовых гигантах; высокое давление даёт плотную дымку и парниковый разогрев.
/// Гравитация берётся из типа планеты (<see cref="ScaleModelV2.PlanetSurfaceGravityG"/>), а параметры
/// давления/температуры/состава варьируются вокруг пресета-архетипа.
/// </para>
/// </remarks>
public static class AtmosphereGenerator
{
    private const string Salt = "atmosphere-composition";
    private const int MaxGaussianSigmas = 3;

    /// <summary>
    /// Генерирует полный детерминированный вывод атмосферы для планеты.
    /// </summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Биом (по умолчанию — по типу планеты).</param>
    /// <returns>Детерминированный полный вывод атмосферы.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static AtmosphereEnvironment Generate(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto)
    {
        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }

        AtmosphereBiome effectiveBiome = ResolveBiome(planetType, biome);
        ulong seed = DeriveSeed(worldSeed, planetSeed, planetType, effectiveBiome);
        var rng = new DeterministicRandom(seed);
        double gravity = ResolveGravity(planetType);
        AtmospherePresetKind preset = ResolvePreset(planetType, effectiveBiome, rng);
        AtmosphereColumn column = BuildColumn(planetType, effectiveBiome, preset, gravity, rng);
        return AtmosphereCompositionAnalyzer.Analyze(column, planetType, preset, effectiveBiome);
    }

    /// <summary>
    /// Генерирует только колонку атмосферы (без полного анализа) — удобно для сохранений и тестов.
    /// </summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Биом (по умолчанию — по типу планеты).</param>
    /// <returns>Детерминированная колонка атмосферы.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты или биом не определены.</exception>
    public static AtmosphereColumn GenerateColumn(
        ulong worldSeed,
        ulong planetSeed,
        PlanetType planetType,
        AtmosphereBiome biome = AtmosphereBiome.Auto)
    {
        if (!Enum.IsDefined(typeof(PlanetType), planetType))
        {
            throw new ArgumentOutOfRangeException(nameof(planetType), planetType, "Неизвестный тип планеты.");
        }

        if (!Enum.IsDefined(typeof(AtmosphereBiome), biome))
        {
            throw new ArgumentOutOfRangeException(nameof(biome), biome, "Неизвестный биом атмосферы.");
        }

        AtmosphereBiome effectiveBiome = ResolveBiome(planetType, biome);
        ulong seed = DeriveSeed(worldSeed, planetSeed, planetType, effectiveBiome);
        var rng = new DeterministicRandom(seed);
        double gravity = ResolveGravity(planetType);
        AtmospherePresetKind preset = ResolvePreset(planetType, effectiveBiome, rng);
        return BuildColumn(planetType, effectiveBiome, preset, gravity, rng);
    }

    /// <summary>Вычисляет производный сид генератора атмосферы (без побочных эффектов).</summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="planetSeed">Сид планеты.</param>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Эффективный биом (после <see cref="ResolveBiome"/>).</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    public static ulong DeriveSeed(ulong worldSeed, ulong planetSeed, PlanetType planetType, AtmosphereBiome biome)
        => SeedHelper.Combine(
            worldSeed,
            planetSeed,
            SeedHelper.FromString(Salt),
            (ulong)(int)planetType,
            (ulong)(int)biome);

    /// <summary>Разрешает биом: <see cref="AtmosphereBiome.Auto"/> превращается в биом по типу планеты.</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="biome">Запрошенный биом.</param>
    /// <returns>Эффективный биом.</returns>
    public static AtmosphereBiome ResolveBiome(PlanetType planetType, AtmosphereBiome biome)
    {
        if (biome != AtmosphereBiome.Auto)
        {
            return biome;
        }

        return planetType switch
        {
            PlanetType.Rocky => AtmosphereBiome.Barren,
            PlanetType.Ice => AtmosphereBiome.Ice,
            PlanetType.Oceanic => AtmosphereBiome.Ocean,
            PlanetType.Jungle => AtmosphereBiome.Jungle,
            PlanetType.Desert => AtmosphereBiome.Desert,
            PlanetType.Volcanic => AtmosphereBiome.Lava,
            PlanetType.Toxic => AtmosphereBiome.Acid,
            PlanetType.Radioactive => AtmosphereBiome.Desert,
            PlanetType.Exotic => AtmosphereBiome.Exotic,
            _ => AtmosphereBiome.Temperate,
        };
    }

    /// <summary>Гравитация поверхности по типу планеты из <see cref="ScaleModelV2"/>, м/с².</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <returns>Ускорение свободного падения, м/с² (в допустимых пределах колонки).</returns>
    public static double ResolveGravity(PlanetType planetType)
    {
        double gravity = ScaleModelV2.PlanetSurfaceGravityG(planetType) * AtmosphereColumn.StandardGravityMps2;
        if (!double.IsFinite(gravity))
        {
            return AtmosphereColumn.StandardGravityMps2;
        }

        return Math.Clamp(gravity, AtmosphereColumn.MinGravityMps2, AtmosphereColumn.MaxGravityMps2);
    }

    private static AtmospherePresetKind ResolvePreset(PlanetType planetType, AtmosphereBiome biome, DeterministicRandom rng)
    {
        if (planetType == PlanetType.Rocky)
        {
            return AtmospherePresetKind.Airless;
        }

        if (planetType == PlanetType.GasGiant)
        {
            return AtmospherePresetKind.GasGiant;
        }

        if (biome == AtmosphereBiome.Barren)
        {
            return AtmospherePresetKind.Airless;
        }

        if (biome == AtmosphereBiome.Acid)
        {
            if (planetType is PlanetType.Oceanic or PlanetType.Jungle)
            {
                return AtmospherePresetKind.Earthlike;
            }

            if (planetType == PlanetType.Exotic)
            {
                return AtmospherePresetKind.ExoticChlorine;
            }

            if (planetType == PlanetType.Radioactive)
            {
                return AtmospherePresetKind.Radioactive;
            }

            if (planetType == PlanetType.Toxic)
            {
                return rng.NextDouble() < 0.65 ? AtmospherePresetKind.VenusianAcid : AtmospherePresetKind.ExoticChlorine;
            }

            return AtmospherePresetKind.VenusianAcid;
        }

        if (biome == AtmosphereBiome.Lava)
        {
            if (planetType == PlanetType.Exotic)
            {
                return AtmospherePresetKind.ExoticMetalVapor;
            }

            if (planetType == PlanetType.Radioactive)
            {
                return AtmospherePresetKind.Radioactive;
            }

            return AtmospherePresetKind.Volcanic;
        }

        if (biome == AtmosphereBiome.Ice)
        {
            if (planetType == PlanetType.Exotic)
            {
                return AtmospherePresetKind.TitanMethane;
            }

            if (planetType == PlanetType.Radioactive)
            {
                return AtmospherePresetKind.Radioactive;
            }

            return AtmospherePresetKind.Icy;
        }

        if (biome == AtmosphereBiome.Desert)
        {
            if (planetType == PlanetType.Exotic)
            {
                return AtmospherePresetKind.ExoticMetalVapor;
            }

            if (planetType == PlanetType.Radioactive)
            {
                return AtmospherePresetKind.Radioactive;
            }

            return AtmospherePresetKind.ThinMartian;
        }

        if (biome is AtmosphereBiome.Ocean or AtmosphereBiome.Jungle)
        {
            if (planetType is PlanetType.Oceanic or PlanetType.Jungle)
            {
                return AtmospherePresetKind.Earthlike;
            }

            if (planetType == PlanetType.Exotic)
            {
                return AtmospherePresetKind.TitanMethane;
            }

            if (planetType == PlanetType.Radioactive)
            {
                return AtmospherePresetKind.Radioactive;
            }

            if (planetType == PlanetType.Ice)
            {
                return AtmospherePresetKind.Icy;
            }

            // Для остальных типов (вулканические, токсичные, пустынные) климат определяет тип планеты.
        }

        return planetType switch
        {
            PlanetType.Volcanic => AtmospherePresetKind.Volcanic,
            PlanetType.Radioactive => AtmospherePresetKind.Radioactive,
            PlanetType.Toxic => rng.NextDouble() < 0.65 ? AtmospherePresetKind.VenusianAcid : AtmospherePresetKind.ExoticChlorine,
            PlanetType.Exotic => RollExotic(rng),
            PlanetType.Ice => AtmospherePresetKind.Icy,
            PlanetType.Desert => AtmospherePresetKind.ThinMartian,
            _ => AtmospherePresetKind.Earthlike,
        };
    }

    private static AtmospherePresetKind RollExotic(DeterministicRandom rng)
    {
        double roll = rng.NextDouble();
        if (roll < 0.4)
        {
            return AtmospherePresetKind.TitanMethane;
        }

        return roll < 0.7 ? AtmospherePresetKind.ExoticChlorine : AtmospherePresetKind.ExoticMetalVapor;
    }

    private static AtmosphereColumn BuildColumn(
        PlanetType planetType,
        AtmosphereBiome biome,
        AtmospherePresetKind preset,
        double gravity,
        DeterministicRandom rng)
    {
        return preset switch
        {
            AtmospherePresetKind.Airless => BuildAirless(planetType, biome, gravity, rng),
            AtmospherePresetKind.Earthlike => BuildEarthlike(planetType, biome, gravity, rng),
            AtmospherePresetKind.ThinMartian => BuildThinMartian(gravity, rng),
            AtmospherePresetKind.Icy => BuildIcy(gravity, rng),
            AtmospherePresetKind.Volcanic => BuildVolcanic(gravity, rng),
            AtmospherePresetKind.VenusianAcid => BuildVenusianAcid(gravity, rng),
            AtmospherePresetKind.ExoticChlorine => BuildExoticChlorine(gravity, rng),
            AtmospherePresetKind.ExoticMetalVapor => BuildExoticMetalVapor(gravity, rng),
            AtmospherePresetKind.GasGiant => BuildGasGiant(gravity, rng),
            AtmospherePresetKind.Radioactive => BuildRadioactive(gravity, rng),
            AtmospherePresetKind.TitanMethane => BuildTitanMethane(gravity, rng),
            _ => BuildAirless(planetType, biome, gravity, rng),
        };
    }

    private static AtmosphereColumn BuildAirless(PlanetType planetType, AtmosphereBiome biome, double gravity, DeterministicRandom rng)
    {
        bool cold = planetType == PlanetType.Ice || biome == AtmosphereBiome.Ice;
        double temperature = cold
            ? Math.Clamp(150.0 + Jitter(rng, 15.0), 110.0, 190.0)
            : Math.Clamp(283.15 + Jitter(rng, 20.0), 220.0, 340.0);
        double rotation = Math.Clamp(24.0 + Jitter(rng, 4.0), 12.0, 40.0);
        return AtmosphereColumn.Create(
            AtmosphereComposition.Empty,
            0.0,
            temperature,
            gravity,
            0.0,
            temperature,
            0.0,
            0.0,
            0.0,
            0.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildEarthlike(PlanetType planetType, AtmosphereBiome biome, double gravity, DeterministicRandom rng)
    {
        bool jungle = planetType == PlanetType.Jungle || biome == AtmosphereBiome.Jungle;
        bool acid = biome == AtmosphereBiome.Acid;
        bool ocean = biome == AtmosphereBiome.Ocean;
        double pressure = Math.Clamp(101.325 * Math.Exp(Jitter(rng, 0.055)), 88.0, 116.0);
        double baseTemperature = jungle ? 300.0 : 288.15;
        double temperature = baseTemperature + Jitter(rng, 4.5);
        temperature = jungle
            ? Math.Clamp(temperature, 288.0, 314.0)
            : Math.Clamp(temperature, 272.0, 304.0);

        double oxygen = jungle ? rng.NextDouble(0.205, 0.25) : rng.NextDouble(0.19, 0.225);
        double water = jungle
            ? rng.NextDouble(0.015, 0.035)
            : (ocean ? rng.NextDouble(0.008, 0.02) : rng.NextDouble(0.0025, 0.010));
        if (acid)
        {
            water = rng.NextDouble(0.004, 0.012);
        }

        double argon = rng.NextDouble(0.006, 0.012);
        double carbonDioxide = jungle ? rng.NextDouble(0.0004, 0.0012) : rng.NextDouble(0.0002, 0.0007);
        if (acid)
        {
            carbonDioxide = rng.NextDouble(0.0005, 0.002);
        }

        double methane = rng.NextDouble(0.000001, 0.000004);
        double ozone = 0.00000004;
        double neon = 0.000018;
        double helium = 0.000005;
        double krypton = 0.000001;
        double hydrogen = 0.0000005;
        double carbonMonoxide = 0.0000002;
        double nitrogen = 1.0 - (oxygen + argon + water + carbonDioxide + methane + ozone + neon + helium + krypton + hydrogen + carbonMonoxide);
        nitrogen = Math.Max(0.70, nitrogen);

        var parts = new System.Collections.Generic.List<(AtmosphereSpecies Species, double Fraction)>
        {
            (AtmosphereSpecies.N2, nitrogen),
            (AtmosphereSpecies.O2, oxygen),
            (AtmosphereSpecies.Ar, argon),
            (AtmosphereSpecies.H2O, water),
            (AtmosphereSpecies.CO2, carbonDioxide),
            (AtmosphereSpecies.Ne, neon),
            (AtmosphereSpecies.He, helium),
            (AtmosphereSpecies.CH4, methane),
            (AtmosphereSpecies.Kr, krypton),
            (AtmosphereSpecies.O3, ozone),
            (AtmosphereSpecies.H2, hydrogen),
            (AtmosphereSpecies.CO, carbonMonoxide),
        };

        if (acid)
        {
            parts.Add((AtmosphereSpecies.SO2, rng.NextDouble(0.00005, 0.00015)));
            parts.Add((AtmosphereSpecies.H2SO4, rng.NextDouble(0.000001, 0.000004)));
            parts.Add((AtmosphereSpecies.HCl, rng.NextDouble(0.000001, 0.000005)));
        }
        else
        {
            parts.Add((AtmosphereSpecies.SO2, 0.0000001));
        }

        double lapse = jungle ? 6.0 : 6.5;
        double floor = jungle ? 225.0 : 216.65;
        double top = 100.0;
        double troposphere = jungle ? 13.0 : 11.0;
        double stratosphere = jungle ? 52.0 : 50.0;
        double mesosphere = 85.0;
        double rotation = jungle
            ? Math.Clamp(28.0 + Jitter(rng, 2.0), 16.0, 48.0)
            : Math.Clamp(24.0 + Jitter(rng, 2.0), 14.0, 48.0);

        return AtmosphereColumn.Create(
            AtmosphereComposition.FromParts(parts.ToArray()),
            pressure,
            temperature,
            gravity,
            lapse,
            floor,
            top,
            troposphere,
            stratosphere,
            mesosphere,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildThinMartian(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(0.636 * Math.Exp(Jitter(rng, 0.5)), 0.18, 4.0);
        double temperature = Math.Clamp(210.0 + Jitter(rng, 22.0), 185.0, 295.0);
        double co2 = rng.NextDouble(0.93, 0.965);
        double n2 = rng.NextDouble(0.02, 0.035);
        double ar = rng.NextDouble(0.01, 0.025);
        double o2 = rng.NextDouble(0.0005, 0.0015);
        double co = rng.NextDouble(0.0003, 0.001);
        double h2o = rng.NextDouble(0.00005, 0.0004);
        double so2 = rng.NextDouble(0.000001, 0.000015);
        double dust = rng.NextDouble(0.0015, 0.008);
        double ne = 0.000002;
        double kr = 0.0000001;

        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, co2),
            (AtmosphereSpecies.N2, n2),
            (AtmosphereSpecies.Ar, ar),
            (AtmosphereSpecies.O2, o2),
            (AtmosphereSpecies.CO, co),
            (AtmosphereSpecies.H2O, h2o),
            (AtmosphereSpecies.SO2, so2),
            (AtmosphereSpecies.Dust, dust),
            (AtmosphereSpecies.Ne, ne),
            (AtmosphereSpecies.Kr, kr));

        double floor = Math.Clamp(Math.Min(130.0, temperature - 5.0), 40.0, temperature);
        double rotation = Math.Clamp(24.6 + Jitter(rng, 3.0), 12.0, 60.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            2.5,
            floor,
            80.0,
            25.0,
            50.0,
            70.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildIcy(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(0.35 * Math.Exp(Jitter(rng, 0.6)), 0.06, 1.2);
        double temperature = Math.Clamp(160.0 + Jitter(rng, 20.0), 110.0, 215.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, rng.NextDouble(0.86, 0.92)),
            (AtmosphereSpecies.CH4, rng.NextDouble(0.03, 0.09)),
            (AtmosphereSpecies.CO, rng.NextDouble(0.01, 0.03)),
            (AtmosphereSpecies.Ar, rng.NextDouble(0.008, 0.018)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.00005, 0.0008)),
            (AtmosphereSpecies.H2, rng.NextDouble(0.001, 0.004)),
            (AtmosphereSpecies.He, rng.NextDouble(0.0002, 0.001)),
            (AtmosphereSpecies.Ne, rng.NextDouble(0.00005, 0.0002)));

        double floor = Math.Clamp(Math.Min(70.0, temperature - 5.0), 40.0, temperature);
        double rotation = Math.Clamp(40.0 + Jitter(rng, 8.0), 12.0, 80.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            0.8,
            floor,
            60.0,
            10.0,
            25.0,
            45.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildVolcanic(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(180.0 * Math.Exp(Jitter(rng, 0.22)), 110.0, 320.0);
        double temperature = Math.Clamp(680.0 + Jitter(rng, 35.0), 600.0, 760.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, rng.NextDouble(0.55, 0.68)),
            (AtmosphereSpecies.N2, rng.NextDouble(0.07, 0.13)),
            (AtmosphereSpecies.SO2, rng.NextDouble(0.10, 0.18)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.04, 0.09)),
            (AtmosphereSpecies.H2S, rng.NextDouble(0.01, 0.03)),
            (AtmosphereSpecies.CO, rng.NextDouble(0.008, 0.02)),
            (AtmosphereSpecies.HCl, rng.NextDouble(0.004, 0.015)),
            (AtmosphereSpecies.H2, rng.NextDouble(0.004, 0.012)),
            (AtmosphereSpecies.HF, rng.NextDouble(0.001, 0.006)),
            (AtmosphereSpecies.Ash, rng.NextDouble(0.0008, 0.004)),
            (AtmosphereSpecies.CH4, rng.NextDouble(0.0003, 0.0015)),
            (AtmosphereSpecies.MetalVapor, rng.NextDouble(0.0001, 0.0008)),
            (AtmosphereSpecies.SilicateVapor, rng.NextDouble(0.0001, 0.0008)));

        double floor = Math.Clamp(Math.Min(350.0, temperature - 10.0), 40.0, temperature);
        double rotation = Math.Clamp(30.0 + Jitter(rng, 5.0), 16.0, 60.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            3.0,
            floor,
            120.0,
            10.0,
            45.0,
            90.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildVenusianAcid(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(9200.0 * Math.Exp(Jitter(rng, 0.18)), 4500.0, 15000.0);
        double temperature = Math.Clamp(737.0 + Jitter(rng, 18.0), 700.0, 780.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, rng.NextDouble(0.955, 0.972)),
            (AtmosphereSpecies.N2, rng.NextDouble(0.025, 0.040)),
            (AtmosphereSpecies.SO2, rng.NextDouble(0.00015, 0.00050)),
            (AtmosphereSpecies.Ar, rng.NextDouble(0.00004, 0.00012)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.00001, 0.00004)),
            (AtmosphereSpecies.H2SO4, rng.NextDouble(0.000005, 0.00004)),
            (AtmosphereSpecies.CO, rng.NextDouble(0.00001, 0.00003)),
            (AtmosphereSpecies.He, rng.NextDouble(0.000005, 0.00002)),
            (AtmosphereSpecies.Ne, 0.000004),
            (AtmosphereSpecies.HCl, rng.NextDouble(0.0000002, 0.000001)),
            (AtmosphereSpecies.HF, 0.00000003),
            (AtmosphereSpecies.Kr, 0.0000001));

        double rotation = Math.Clamp(2802.4 + Jitter(rng, 60.0), 2000.0, 3500.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            8.0,
            350.0,
            250.0,
            65.0,
            130.0,
            190.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildExoticChlorine(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(220.0 * Math.Exp(Jitter(rng, 0.18)), 130.0, 340.0);
        double temperature = Math.Clamp(393.0 + Jitter(rng, 14.0), 370.0, 420.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, rng.NextDouble(0.38, 0.50)),
            (AtmosphereSpecies.N2, rng.NextDouble(0.15, 0.24)),
            (AtmosphereSpecies.Cl2, rng.NextDouble(0.08, 0.15)),
            (AtmosphereSpecies.HCl, rng.NextDouble(0.05, 0.11)),
            (AtmosphereSpecies.SO2, rng.NextDouble(0.055, 0.09)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.03, 0.07)),
            (AtmosphereSpecies.H2S, rng.NextDouble(0.01, 0.03)),
            (AtmosphereSpecies.CH4, rng.NextDouble(0.008, 0.02)),
            (AtmosphereSpecies.CO, rng.NextDouble(0.003, 0.008)));

        double floor = Math.Clamp(Math.Min(230.0, temperature - 5.0), 40.0, temperature);
        double rotation = Math.Clamp(36.0 + Jitter(rng, 5.0), 18.0, 60.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            5.0,
            floor,
            110.0,
            12.0,
            50.0,
            90.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildExoticMetalVapor(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(60.0 * Math.Exp(Jitter(rng, 0.2)), 30.0, 120.0);
        double temperature = Math.Clamp(780.0 + Jitter(rng, 30.0), 700.0, 850.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, rng.NextDouble(0.38, 0.52)),
            (AtmosphereSpecies.CO, rng.NextDouble(0.15, 0.25)),
            (AtmosphereSpecies.MetalVapor, rng.NextDouble(0.08, 0.16)),
            (AtmosphereSpecies.SilicateVapor, rng.NextDouble(0.06, 0.14)),
            (AtmosphereSpecies.SO2, rng.NextDouble(0.052, 0.09)),
            (AtmosphereSpecies.N2, rng.NextDouble(0.03, 0.08)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.01, 0.03)));

        double rotation = Math.Clamp(30.0 + Jitter(rng, 5.0), 14.0, 60.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            2.0,
            300.0,
            120.0,
            15.0,
            55.0,
            95.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildGasGiant(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(100.0 * Math.Exp(Jitter(rng, 0.12)), 70.0, 140.0);
        double temperature = Math.Clamp(153.15 + Jitter(rng, 9.0), 132.0, 175.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.H2, rng.NextDouble(0.84, 0.88)),
            (AtmosphereSpecies.He, rng.NextDouble(0.12, 0.15)),
            (AtmosphereSpecies.CH4, rng.NextDouble(0.002, 0.008)),
            (AtmosphereSpecies.NH3, rng.NextDouble(0.0015, 0.003)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.0005, 0.002)),
            (AtmosphereSpecies.H2S, rng.NextDouble(0.00005, 0.0002)),
            (AtmosphereSpecies.CO, rng.NextDouble(0.0001, 0.0005)),
            (AtmosphereSpecies.Ne, rng.NextDouble(0.0001, 0.0003)),
            (AtmosphereSpecies.Ar, rng.NextDouble(0.00005, 0.0002)),
            (AtmosphereSpecies.Kr, 0.00001),
            (AtmosphereSpecies.Xe, 0.000001));

        double rotation = Math.Clamp(9.9 + Jitter(rng, 0.8), 7.0, 14.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            0.5,
            85.0,
            1500.0,
            50.0,
            350.0,
            900.0,
            rotation,
            false,
            300.0);
    }

    private static AtmosphereColumn BuildRadioactive(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(85.0 * Math.Exp(Jitter(rng, 0.2)), 45.0, 130.0);
        double temperature = Math.Clamp(455.0 + Jitter(rng, 25.0), 410.0, 500.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.Ar, rng.NextDouble(0.35, 0.50)),
            (AtmosphereSpecies.N2, rng.NextDouble(0.18, 0.28)),
            (AtmosphereSpecies.CO2, rng.NextDouble(0.12, 0.22)),
            (AtmosphereSpecies.Kr, rng.NextDouble(0.03, 0.06)),
            (AtmosphereSpecies.Xe, rng.NextDouble(0.02, 0.05)),
            (AtmosphereSpecies.CO, rng.NextDouble(0.01, 0.03)),
            (AtmosphereSpecies.He, rng.NextDouble(0.005, 0.02)),
            (AtmosphereSpecies.Dust, rng.NextDouble(0.001, 0.005)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.00001, 0.0001)),
            (AtmosphereSpecies.SO2, rng.NextDouble(0.000001, 0.000015)),
            (AtmosphereSpecies.Rn, rng.NextDouble(0.000000001, 0.0000001)));

        double rotation = Math.Clamp(28.0 + Jitter(rng, 5.0), 12.0, 60.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            4.0,
            240.0,
            100.0,
            12.0,
            48.0,
            85.0,
            rotation,
            true,
            0.0);
    }

    private static AtmosphereColumn BuildTitanMethane(double gravity, DeterministicRandom rng)
    {
        double pressure = Math.Clamp(146.7 * Math.Exp(Jitter(rng, 0.15)), 100.0, 200.0);
        double temperature = Math.Clamp(94.0 + Jitter(rng, 5.0), 84.0, 102.0);
        var composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, rng.NextDouble(0.92, 0.955)),
            (AtmosphereSpecies.CH4, rng.NextDouble(0.04, 0.065)),
            (AtmosphereSpecies.H2, rng.NextDouble(0.0008, 0.0025)),
            (AtmosphereSpecies.Ar, rng.NextDouble(0.0001, 0.0004)),
            (AtmosphereSpecies.NH3, rng.NextDouble(0.000001, 0.00002)),
            (AtmosphereSpecies.H2O, rng.NextDouble(0.0000005, 0.000005)));

        double floor = Math.Clamp(Math.Min(70.0, temperature - 5.0), 40.0, temperature);
        double rotation = Math.Clamp(382.0 + Jitter(rng, 30.0), 250.0, 500.0);
        return AtmosphereColumn.Create(
            composition,
            pressure,
            temperature,
            gravity,
            1.3,
            floor,
            300.0,
            40.0,
            120.0,
            220.0,
            rotation,
            true,
            0.0);
    }

    private static double Jitter(DeterministicRandom rng, double sigma)
    {
        double value = rng.NextGaussian(0.0, sigma);
        double limit = MaxGaussianSigmas * sigma;
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, -limit, limit);
    }
}
