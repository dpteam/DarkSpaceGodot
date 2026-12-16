using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты модели состава атмосферы: виды, доли/нормализация/ppm, колонка, производные величины.</summary>
public sealed class AtmosphereCompositionModelTests
{
    [Fact]
    public void SpeciesTable_CoversAllSpecies_WithValidMetadata()
    {
        int enumCount = Enum.GetValues(typeof(AtmosphereSpecies)).Length;
        Assert.Equal(enumCount, AtmosphereSpeciesTable.Count);
        Assert.Equal(enumCount, AtmosphereSpeciesTable.AllSpecies.Count);
        foreach (AtmosphereSpecies species in AtmosphereSpeciesTable.AllSpecies)
        {
            AtmosphereSpeciesInfo info = AtmosphereSpeciesTable.Get(species);
            Assert.Equal(species, info.Species);
            Assert.False(string.IsNullOrWhiteSpace(info.Formula));
            Assert.False(string.IsNullOrWhiteSpace(info.NameRu));
            Assert.True(info.MolarMassGPerMol > 0.0);
            Assert.True(info.AdiabaticIndex >= 1.2 && info.AdiabaticIndex <= 1.67);
            Assert.True(info.RayleighWeight >= 0.0);
            Assert.True(info.HazeWeight >= 0.0);
            Assert.True(info.ToxicityWeight >= 0.0 && info.ToxicityWeight <= 1.0);
            Assert.True(info.GreenhouseWeight >= 0.0);
            if (info.IsAerosol)
            {
                Assert.Equal(0.0, info.RayleighWeight);
            }
        }

        Assert.True(AtmosphereSpeciesTable.IsDefined(AtmosphereSpecies.N2));
        Assert.False(AtmosphereSpeciesTable.IsDefined((AtmosphereSpecies)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereSpeciesTable.Get((AtmosphereSpecies)999));
    }

    [Fact]
    public void Composition_NormalizesFractions_AndIsOrderIndependent()
    {
        AtmosphereComposition composition = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.8),
            (AtmosphereSpecies.O2, 0.2));
        Assert.Equal(2, composition.Count);
        Assert.Equal(1.0, composition.TotalMoleFraction, 12);
        Assert.Equal(0.8, composition.GetFraction(AtmosphereSpecies.N2), 12);
        Assert.Equal(0.2, composition.GetFraction(AtmosphereSpecies.O2), 12);
        Assert.Equal(AtmosphereSpecies.N2, composition.MajorSpecies);
        Assert.Equal("n2-o2", composition.CompositionCode);
        Assert.Contains("N2", composition.Description);
        Assert.Contains("80", composition.Description);
        Assert.False(composition.IsEmpty);
        Assert.True(composition.Contains(AtmosphereSpecies.O2));
        Assert.False(composition.Contains(AtmosphereSpecies.CO2));
        Assert.Equal(0.0, composition.GetFraction(AtmosphereSpecies.CO2));

        // Ненормированные, отрицательные и нефинитные доли: нормализация с клампами.
        AtmosphereComposition rough = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, 3.0),
            (AtmosphereSpecies.N2, 1.0),
            (AtmosphereSpecies.O2, -5.0),
            (AtmosphereSpecies.Ar, double.NaN),
            (AtmosphereSpecies.CH4, double.PositiveInfinity));
        Assert.Equal(2, rough.Count);
        Assert.Equal(1.0, rough.TotalMoleFraction, 12);
        Assert.Equal(0.75, rough.GetFraction(AtmosphereSpecies.CO2), 12);
        Assert.Equal(0.25, rough.GetFraction(AtmosphereSpecies.N2), 12);
        Assert.Equal(0.0, rough.GetFraction(AtmosphereSpecies.O2));

        // Дубликаты суммируются, порядок входа не влияет на результат.
        AtmosphereComposition forward = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.CO2, 0.1),
            (AtmosphereSpecies.N2, 0.5),
            (AtmosphereSpecies.CO2, 0.2),
            (AtmosphereSpecies.O2, 0.2));
        AtmosphereComposition backward = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.O2, 0.2),
            (AtmosphereSpecies.CO2, 0.1),
            (AtmosphereSpecies.N2, 0.5),
            (AtmosphereSpecies.CO2, 0.2));
        Assert.Equal(3, forward.Count);
        Assert.Equal(0.3, forward.GetFraction(AtmosphereSpecies.CO2), 12);
        Assert.Equal(forward.Shares.Count, backward.Shares.Count);
        for (int i = 0; i < forward.Shares.Count; i++)
        {
            Assert.Equal(forward.Shares[i].Species, backward.Shares[i].Species);
            Assert.Equal(forward.Shares[i].MoleFraction, backward.Shares[i].MoleFraction, 12);
        }

        // Сортировка по виду детерминирована.
        for (int i = 1; i < forward.Shares.Count; i++)
        {
            Assert.True((int)forward.Shares[i - 1].Species < (int)forward.Shares[i].Species);
        }
    }

    [Fact]
    public void Composition_EmptyAndPpmConveniences_Work()
    {
        AtmosphereComposition empty = AtmosphereComposition.Empty;
        Assert.True(empty.IsEmpty);
        Assert.Equal(0, empty.Count);
        Assert.Equal(0.0, empty.TotalMoleFraction);
        Assert.Equal(0.0, empty.MeanMolarMassGPerMol);
        Assert.Null(empty.MajorSpecies);
        Assert.Equal(string.Empty, empty.CompositionCode);
        Assert.Equal("вакуум", empty.Description);
        Assert.Same(AtmosphereComposition.Empty, AtmosphereComposition.Create(Array.Empty<AtmosphereGasShare>()));
        Assert.Same(AtmosphereComposition.Empty, AtmosphereComposition.FromParts((AtmosphereSpecies.N2, 0.0), (AtmosphereSpecies.O2, -1.0)));

        // ppm-удобства: 400 ppm CO2 + 999600 ppm N2 = нормированная смесь.
        AtmosphereComposition ppm = AtmosphereComposition.FromPpm(
            (AtmosphereSpecies.CO2, 400.0),
            (AtmosphereSpecies.N2, 999600.0));
        Assert.Equal(0.0004, ppm.GetFraction(AtmosphereSpecies.CO2), 12);
        Assert.Equal(999600.0, ppm.GetPpm(AtmosphereSpecies.N2), 6);
        Assert.Equal(400.0, ppm.GetPpm(AtmosphereSpecies.CO2), 6);
        Assert.Equal(0.0, ppm.GetPpm(AtmosphereSpecies.Ar));

        AtmosphereComposition added = ppm.WithAdded(AtmosphereSpecies.CO2, 0.0001);
        Assert.Equal(1.0, added.TotalMoleFraction, 12);
        Assert.True(added.GetFraction(AtmosphereSpecies.CO2) > ppm.GetFraction(AtmosphereSpecies.CO2));
        Assert.Equal(ppm.Shares.Count, ppm.Clamped().Shares.Count);
        Assert.True(ppm.Equals(ppm.Clamped()));
        Assert.Throws<ArgumentOutOfRangeException>(() => ppm.GetFraction((AtmosphereSpecies)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => ppm.WithAdded((AtmosphereSpecies)999, 0.1));
    }

    [Fact]
    public void Column_EarthlikePreset_HasReferencePhysicalValues()
    {
        AtmosphereColumn earth = AtmospherePresets.Get(AtmospherePresetKind.Earthlike).ToColumn();
        Assert.True(earth.HasAtmosphere);
        Assert.False(earth.IsAirless);
        Assert.Equal(1.0, earth.PressureAtm, 3);
        Assert.InRange(earth.MeanMolarMassGPerMol, 28.8, 29.1);
        Assert.InRange(earth.ScaleHeightKm, 8.3, 8.6);
        Assert.InRange(earth.SurfaceDensityKgM3, 1.18, 1.26);
        Assert.InRange(earth.SoundSpeedMps, 330.0, 350.0);
        Assert.InRange(earth.SurfaceWindMps, 5.0, 10.0);
        Assert.InRange(earth.SurfaceTemperatureCelsius, 14.0, 16.0);
        Assert.InRange(earth.AdiabaticIndex, 1.38, 1.42);

        // Профиль по высоте: температура падает до пола, давление/плотность убывают.
        double at0 = earth.TemperatureAt(0.0);
        double at5 = earth.TemperatureAt(5.0);
        double at50 = earth.TemperatureAt(50.0);
        Assert.Equal(earth.SurfaceTemperatureK, at0, 12);
        Assert.True(at5 < at0);
        Assert.True(at50 >= earth.TemperatureFloorK - 1e-12);
        Assert.Equal(earth.SurfacePressureKPa, earth.PressureAt(0.0), 12);
        Assert.True(earth.PressureAt(5.0) < earth.SurfacePressureKPa && earth.PressureAt(5.0) > 0.0);
        Assert.True(earth.DensityAt(5.0) < earth.SurfaceDensityKgM3 && earth.DensityAt(5.0) > 0.0);
        Assert.True(earth.ScaleHeightAt(5.0) < earth.ScaleHeightKm);
        Assert.Equal(earth.TemperatureAt(-10.0), earth.TemperatureAt(0.0), 12);
        Assert.True(earth.PressureAt(double.NaN) == earth.SurfacePressureKPa);
        Assert.Equal(0.0, earth.PressureAt(100000.0));

        // Венера: давление ~90 атм, плотность ~65 кг/м³.
        AtmosphereColumn venus = AtmospherePresets.Get(AtmospherePresetKind.VenusianAcid).ToColumn();
        Assert.InRange(venus.PressureAtm, 85.0, 96.0);
        Assert.InRange(venus.SurfaceDensityKgM3, 55.0, 75.0);
        Assert.InRange(venus.ScaleHeightKm, 14.0, 18.0);
        Assert.True(venus.SurfaceTemperatureCelsius > 400.0);
    }

    [Fact]
    public void Column_AirlessAndGasGiant_AreConsistent()
    {
        AtmosphereColumn airless = AtmospherePresets.Get(AtmospherePresetKind.Airless).ToColumn();
        Assert.True(airless.IsAirless);
        Assert.False(airless.HasAtmosphere);
        Assert.Equal(0.0, airless.SurfacePressureKPa);
        Assert.Equal(0.0, airless.SurfaceDensityKgM3);
        Assert.Equal(0.0, airless.ScaleHeightKm);
        Assert.Equal(0.0, airless.SoundSpeedMps);
        Assert.Equal(0.0, airless.SurfaceWindMps);
        Assert.Equal(0.0, airless.PressureAt(0.0));
        Assert.Equal(0.0, airless.DensityAt(0.0));
        Assert.Equal(airless.SurfaceTemperatureK, airless.TemperatureAt(10.0), 12);

        AtmosphereColumn giant = AtmospherePresets.Get(AtmospherePresetKind.GasGiant).ToColumn();
        Assert.False(giant.HasSolidSurface);
        Assert.True(giant.HasAtmosphere);
        Assert.InRange(giant.ScaleHeightKm, 18.0, 26.0);
        Assert.InRange(giant.SurfaceWindMps, 10.0, 25.0);
        Assert.True(giant.MaxDepthKm > 0.0);

        // Мягкие клампы произвольной колонки.
        AtmosphereColumn broken = new()
        {
            Composition = AtmosphereComposition.FromParts((AtmosphereSpecies.N2, 0.5), (AtmosphereSpecies.O2, -1.0)),
            SurfacePressureKPa = double.NaN,
            SurfaceTemperatureK = -50.0,
            SurfaceGravityMps2 = 0.0,
            LapseRateKPerKm = 999.0,
            TemperatureFloorK = 5000.0,
            TopAltitudeKm = -10.0,
            TroposphereTopKm = 500.0,
            StratosphereTopKm = 10.0,
            MesosphereTopKm = 999999.0,
            RotationPeriodHours = -5.0,
            HasSolidSurface = true,
            MaxDepthKm = 100.0,
        };
        AtmosphereColumn clamped = broken.Clamped();
        Assert.True(clamped.IsAirless);
        Assert.Equal(0.0, clamped.SurfacePressureKPa);
        Assert.InRange(clamped.SurfaceTemperatureK, AtmosphereColumn.MinTemperatureK, 288.15);
        Assert.InRange(clamped.SurfaceGravityMps2, AtmosphereColumn.MinGravityMps2, AtmosphereColumn.MaxGravityMps2);
        Assert.Equal(0.0, clamped.MaxDepthKm);
        Assert.Equal(clamped, clamped.Clamped());
    }

    [Fact]
    public void Column_ToAtmosphereProfile_RoundTripsThroughExistingJson_ForAllPresets()
    {
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            AtmospherePreset preset = AtmospherePresets.Get(kind);
            AtmosphereColumn column = preset.ToColumn();
            AtmosphereProfile profile = column.ToAtmosphereProfile(preset.PlanetType);
            string json = AtmosphereJson.ProfileToJson(profile);
            AtmosphereProfile restored = AtmosphereJson.ProfileFromJson(json);
            Assert.Equal(profile, restored);

            if (column.IsAirless)
            {
                Assert.False(profile.HasAtmosphere);
                Assert.Equal(0.0, profile.SurfacePressureKPa);
                Assert.Equal(0.0, profile.EntryHeatCoefficient);
                Assert.Equal("vacuum", profile.CompositionCode);
            }
            else
            {
                Assert.True(profile.HasAtmosphere);
                Assert.Equal(column.SurfacePressureKPa, profile.SurfacePressureKPa, 9);
                Assert.Equal(column.MeanMolarMassGPerMol, profile.MeanMolarMassGPerMol, 9);
                Assert.Equal(column.SurfaceDensityKgM3, profile.SurfaceDensityKgM3, 9);
                Assert.Equal(column.ScaleHeightKm, profile.ScaleHeightKm, 9);
                Assert.True(profile.CompositionCode.Length <= 64);
                Assert.True(profile.CompositionDescription.Length <= 512);
                Assert.True(profile.EntryHeatCoefficient > 0.0 && profile.EntryHeatCoefficient < 1.0);
                Assert.InRange(profile.SurfaceToxicity, 0.0, 1.0);
                Assert.InRange(profile.TurbulenceFactor, 0.0, 1.0);
            }

            if (preset.PlanetType == PlanetType.GasGiant)
            {
                Assert.False(profile.HasSolidSurface);
                Assert.True(profile.MaxDepthKm > 0.0);
            }
        }
    }

    [Fact]
    public void CoreCompositionSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string compositionDir = Path.Combine(root!, "src", "Core", "Atmosphere", "Composition");
        string[] files = Directory.GetFiles(compositionDir, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
