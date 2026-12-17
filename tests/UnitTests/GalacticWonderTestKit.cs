using System;
using System.Globalization;
using System.IO;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.GalacticWonders;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие помощники тестов модуля редких галактических объектов.</summary>
internal static class GalacticWonderTestKit
{
    /// <summary>Мировой сид тестов.</summary>
    public const ulong DefaultWorldSeed = 0x7A11_2026_1217UL;

    /// <summary>Форматирует экземпляр редкого объекта для сравнения до/после JSON.</summary>
    public static string FormatWonder(WonderInstance wonder)
    {
        ArgumentNullException.ThrowIfNull(wonder);
        var builder = new StringBuilder();
        builder.Append(wonder.Id).Append('|')
            .Append(wonder.Seed).Append('|')
            .Append(wonder.DefinitionId).Append('|')
            .Append(wonder.GalaxyIndex).Append('|')
            .Append(wonder.SystemIndex).Append('|')
            .Append(Number(wonder.LocalPositionAu.X)).Append(',')
            .Append(Number(wonder.LocalPositionAu.Y)).Append(',')
            .Append(Number(wonder.LocalPositionAu.Z)).Append('|')
            .Append(Number(wonder.TimeOffsetSeconds)).Append('|')
            .Append(Number(wonder.VisualRadiusAu)).Append('|')
            .Append(Number(wonder.RotationPeriodSeconds)).Append('|')
            .Append(wonder.LinkedWonderId).Append('|')
            .Append(Number(wonder.BeltInnerAu)).Append('|')
            .Append(Number(wonder.BeltOuterAu)).Append('|')
            .Append(Number(wonder.TailLengthAu)).Append('|')
            .Append(wonder.BodyCount).Append('|')
            .Append(Number(wonder.CollisionRiskPerCrossing)).Append('|')
            .Append(wonder.Tint.ToHex()).Append('|')
            .Append(wonder.Discovered).Append('|')
            .Append(wonder.Rewarded).Append('|')
            .Append(wonder.IsFirstDiscoverer).Append('|')
            .Append(wonder.Badge).Append('|')
            .Append(Number(wonder.FirstSeenGameSecond));
        if (wonder.Orbit is { } orbit)
        {
            builder.Append("|orbit:")
                .Append(orbit.BodyIndex).Append(',')
                .Append(Number(orbit.SemiMajorAxis)).Append(',')
                .Append(Number(orbit.Eccentricity)).Append(',')
                .Append(Number(orbit.Inclination)).Append(',')
                .Append(Number(orbit.LongitudeOfAscendingNode)).Append(',')
                .Append(Number(orbit.ArgumentOfPeriapsis)).Append(',')
                .Append(Number(orbit.MeanAnomalyAtEpoch)).Append(',')
                .Append(Number(orbit.PeriodSeconds)).Append(',')
                .Append(orbit.Seed);
        }

        if (wonder.Disk is { } disk)
        {
            builder.Append("|disk:")
                .Append(disk.Stage).Append(',')
                .Append(disk.AroundBlackHole).Append(',')
                .Append(Number(disk.CentralMassSolar)).Append(',')
                .Append(Number(disk.InnerRadiusAu)).Append(',')
                .Append(Number(disk.OuterRadiusAu)).Append(',')
                .Append(Number(disk.GasMassSolar)).Append(',')
                .Append(Number(disk.DustMassSolar)).Append(',')
                .Append(Number(disk.AgeMillionYears)).Append(',')
                .Append(Number(disk.RotationPeriodAtInnerSeconds)).Append(',')
                .Append(Number(disk.TemperatureAtInnerKelvin)).Append(',')
                .Append(disk.ResultingPlanetCount).Append(',')
                .Append(disk.Color.ToHex());
        }

        return builder.ToString();
    }

    /// <summary>Форматирует категорию планеты для сравнения до/после JSON.</summary>
    public static string FormatPlanet(PlanetClass planet)
    {
        ArgumentNullException.ThrowIfNull(planet);
        return string.Join(
            '|',
            planet.Id.ToString(CultureInfo.InvariantCulture),
            planet.Seed.ToString(CultureInfo.InvariantCulture),
            planet.DefinitionId,
            planet.Tier.ToString(),
            planet.Subtype.ToString(),
            planet.Biome.ToString(),
            planet.AtmosphereKind.ToString(),
            Number(planet.PressureKPa),
            Number(planet.TemperatureC),
            planet.Habitability.ToString(CultureInfo.InvariantCulture),
            planet.FairyKind?.ToString() ?? "-",
            planet.GiantPalette?.ToString() ?? "-",
            planet.HostBodyIndex.ToString(CultureInfo.InvariantCulture),
            planet.Discovered.ToString(),
            planet.Terraformed.ToString(),
            planet.Atmosphere.CompositionCode,
            Number(planet.Atmosphere.TotalMoleFraction));
    }

    /// <summary>Форматирует двойную звезду для сравнения до/после JSON.</summary>
    public static string FormatBinary(BinaryStarOrbit binary)
    {
        ArgumentNullException.ThrowIfNull(binary);
        return string.Join(
            '|',
            binary.Seed.ToString(CultureInfo.InvariantCulture),
            binary.Type.ToString(),
            binary.Primary.ToString(),
            binary.Secondary.ToString(),
            Number(binary.PrimaryMassSolar),
            Number(binary.SecondaryMassSolar),
            Number(binary.PrimaryRadiusAu),
            Number(binary.SecondaryRadiusAu),
            Number(binary.SeparationAu),
            Number(binary.Eccentricity),
            Number(binary.InclinationRadians),
            Number(binary.PeriodSeconds),
            Number(binary.PrimaryBarycenterRadiusAu),
            Number(binary.SecondaryBarycenterRadiusAu),
            Number(binary.EclipseDepth),
            Number(binary.EclipseDurationSeconds),
            Number(binary.EclipseFraction),
            Number(binary.TidalAccelerationPrimaryG),
            Number(binary.TidalAccelerationSecondaryG),
            Number(binary.RocheLimitAu),
            binary.PrimaryColor.ToHex(),
            binary.SecondaryColor.ToHex(),
            binary.VisualContrast.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Создаёт синтетическую планету для проверки маппинга.</summary>
    public static PlanetData Planet(PlanetType type, bool hasLife = false, bool hasFlora = false, bool aggressive = false, double temperature = 20.0)
        => new(
            "Тест",
            type,
            1.0,
            "тестовая",
            temperature,
            hasLife,
            aggressive,
            hasFlora,
            Array.Empty<string>(),
            "тест",
            0x1234_5678_9ABC_DEF0UL);

    /// <summary>Находит корень репозитория (папку с DarkSpace.sln).</summary>
    public static string? FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static string Number(double value)
        => value.ToString("R", CultureInfo.InvariantCulture);
}