using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты генератора (детерминизм, физическая согласованность) и JSON сохранения состава атмосферы.</summary>
public sealed class AtmosphereCompositionGeneratorTests
{
    private static readonly PlanetType[] AllTypes = (PlanetType[])Enum.GetValues(typeof(PlanetType));

    private static readonly AtmosphereBiome[] AllBiomes = (AtmosphereBiome[])Enum.GetValues(typeof(AtmosphereBiome));

    [Fact]
    public void Presets_AreCompleteUniqueAndValid()
    {
        Assert.Equal(11, AtmospherePresets.AllPresets.Count);
        var seen = new HashSet<AtmospherePresetKind>();
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            Assert.True(seen.Add(kind));
            Assert.NotEqual(AtmospherePresetKind.Custom, kind);
            AtmospherePreset preset = AtmospherePresets.Get(kind);
            Assert.Equal(kind, preset.Kind);
            AtmosphereColumn column = preset.ToColumn();
            Assert.Equal(column, column.Clamped());
            if (kind == AtmospherePresetKind.Airless)
            {
                Assert.True(column.IsAirless);
            }
            else
            {
                Assert.True(column.HasAtmosphere);
                Assert.Equal(1.0, column.Composition.TotalMoleFraction, 9);
                Assert.True(double.IsFinite(column.ScaleHeightKm) && column.ScaleHeightKm > 0.0);
                Assert.True(double.IsFinite(column.SoundSpeedMps) && column.SoundSpeedMps > 0.0);
                Assert.True(double.IsFinite(column.SurfaceDensityKgM3) && column.SurfaceDensityKgM3 > 0.0);
            }
        }

        foreach (PlanetType type in AllTypes)
        {
            double gravity = AtmosphereGenerator.ResolveGravity(type);
            Assert.InRange(gravity, AtmosphereColumn.MinGravityMps2, AtmosphereColumn.MaxGravityMps2);
            AtmosphereBiome biome = AtmosphereGenerator.ResolveBiome(type, AtmosphereBiome.Auto);
            Assert.NotEqual(AtmosphereBiome.Auto, biome);
            Assert.True(Enum.IsDefined(typeof(AtmosphereBiome), biome));
        }

        Assert.Equal(AtmosphereBiome.Barren, AtmosphereGenerator.ResolveBiome(PlanetType.Rocky, AtmosphereBiome.Auto));
        Assert.Equal(AtmosphereBiome.Acid, AtmosphereGenerator.ResolveBiome(PlanetType.Toxic, AtmosphereBiome.Auto));
        Assert.Equal(AtmosphereBiome.Ocean, AtmosphereGenerator.ResolveBiome(PlanetType.Oceanic, AtmosphereBiome.Auto));
        Assert.Equal(AtmosphereBiome.Lava, AtmosphereGenerator.ResolveBiome(PlanetType.Volcanic, AtmosphereBiome.Auto));
        Assert.Equal(AtmosphereBiome.Ocean, AtmosphereGenerator.ResolveBiome(PlanetType.Oceanic, AtmosphereBiome.Ocean));
    }

    [Fact]
    public void Generate_IsDeterministic_AndVariesAcrossSeeds()
    {
        foreach (PlanetType type in AllTypes)
        {
            AtmosphereEnvironment first = AtmosphereGenerator.Generate(1001UL, 2002UL, type);
            AtmosphereEnvironment second = AtmosphereGenerator.Generate(1001UL, 2002UL, type);
            AssertEnvironmentEqual(first, second);

            AtmosphereColumn column = AtmosphereGenerator.GenerateColumn(1001UL, 2002UL, type);
            AssertColumnEqual(first.Column, column);

            AtmosphereEnvironment otherPlanet = AtmosphereGenerator.Generate(1001UL, 2003UL, type);
            Assert.True(ColumnDiffers(first.Column, otherPlanet.Column), $"Сид планеты должен влиять на атмосферу ({type}).");

            AtmosphereEnvironment otherWorld = AtmosphereGenerator.Generate(1002UL, 2002UL, type);
            Assert.True(ColumnDiffers(first.Column, otherWorld.Column), $"Сид мира должен влиять на атмосферу ({type}).");
        }

        // Разные биомы дают разные атмосферы на одном типе и сиде.
        AtmosphereEnvironment ocean = AtmosphereGenerator.Generate(7UL, 8UL, PlanetType.Oceanic, AtmosphereBiome.Ocean);
        AtmosphereEnvironment acid = AtmosphereGenerator.Generate(7UL, 8UL, PlanetType.Oceanic, AtmosphereBiome.Acid);
        Assert.True(ColumnDiffers(ocean.Column, acid.Column));
        Assert.Equal(AtmospherePresetKind.Earthlike, ocean.Preset);
        Assert.Equal(AtmospherePresetKind.Earthlike, acid.Preset);

        Assert.NotEqual(
            AtmosphereGenerator.DeriveSeed(1UL, 2UL, PlanetType.Oceanic, AtmosphereBiome.Ocean),
            AtmosphereGenerator.DeriveSeed(1UL, 2UL, PlanetType.Oceanic, AtmosphereBiome.Acid));
        Assert.Equal(
            AtmosphereGenerator.DeriveSeed(1UL, 2UL, PlanetType.Oceanic, AtmosphereBiome.Ocean),
            AtmosphereGenerator.DeriveSeed(1UL, 2UL, PlanetType.Oceanic, AtmosphereBiome.Ocean));
    }

    [Fact]
    public void Generate_PhysicalConsistency_OverAllTypesBiomesAndSeeds()
    {
        for (int t = 0; t < AllTypes.Length; t++)
        {
            PlanetType type = AllTypes[t];
            for (int b = 0; b < AllBiomes.Length; b++)
            {
                AtmosphereBiome biome = AllBiomes[b];
                for (ulong s = 0; s < 8; s++)
                {
                    AtmosphereEnvironment env = AtmosphereGenerator.Generate(0xA1B2C3UL + s, 0x55AAUL + (s * 17UL), type, biome);
                    AssertEnvironmentConsistent(env, type);
                }
            }
        }
    }

    [Fact]
    public void Generate_RespectsBiomeOverrides()
    {
        // Каменистый тип всегда безвоздушный.
        AtmosphereEnvironment rocky = AtmosphereGenerator.Generate(1UL, 2UL, PlanetType.Rocky, AtmosphereBiome.Acid);
        Assert.Equal(AtmospherePresetKind.Airless, rocky.Preset);
        Assert.False(rocky.HasAtmosphere);

        // Газовый гигант остаётся газовым гигантом при любом биоме.
        AtmosphereEnvironment giant = AtmosphereGenerator.Generate(1UL, 2UL, PlanetType.GasGiant, AtmosphereBiome.Barren);
        Assert.Equal(AtmospherePresetKind.GasGiant, giant.Preset);
        Assert.False(giant.Column.HasSolidSurface);
        Assert.Equal(AtmosphereCloudType.Ammonia, giant.Clouds.PrimaryKind);
        Assert.True(giant.Clouds.ContainsKind(AtmosphereCloudType.Water));

        // Океанический мир: Barren → вакуум, Acid → закисленный землеподобный, Desert → тонкая пыльная, Ice → лёд, Lava → вулканизм.
        AtmosphereEnvironment barren = AtmosphereGenerator.Generate(11UL, 12UL, PlanetType.Oceanic, AtmosphereBiome.Barren);
        Assert.Equal(AtmospherePresetKind.Airless, barren.Preset);
        Assert.False(barren.HasAtmosphere);
        Assert.False(barren.Clouds.HasClouds);

        AtmosphereEnvironment acid = AtmosphereGenerator.Generate(11UL, 12UL, PlanetType.Oceanic, AtmosphereBiome.Acid);
        Assert.Equal(AtmospherePresetKind.Earthlike, acid.Preset);
        Assert.True(acid.Column.Composition.GetFraction(AtmosphereSpecies.O2) > 0.15);
        Assert.True(acid.Column.Composition.GetFraction(AtmosphereSpecies.SO2) >= 5e-5);
        Assert.True(acid.Column.Composition.GetFraction(AtmosphereSpecies.H2SO4) >= 1e-6);
        Assert.False(acid.Toxicity.IsBreathable);
        Assert.Equal(AtmospherePrecipitationKind.AcidRain, acid.Weather.Precipitation);
        Assert.True(acid.Weather.PrecipitationCorrosive);
        Assert.True(acid.Weather.PrecipitationReachesSurface);

        AtmosphereEnvironment desert = AtmosphereGenerator.Generate(11UL, 12UL, PlanetType.Oceanic, AtmosphereBiome.Desert);
        Assert.Equal(AtmospherePresetKind.ThinMartian, desert.Preset);
        Assert.Equal(AtmosphereCloudType.Dust, desert.Clouds.PrimaryKind);
        Assert.Equal(AtmosphereProtection.SealedSuit | AtmosphereProtection.ParticulateFilter, desert.Toxicity.RequiredProtection);
        Assert.True(desert.Column.Composition.GetFraction(AtmosphereSpecies.O2) <= 0.0021);

        AtmosphereEnvironment icy = AtmosphereGenerator.Generate(11UL, 12UL, PlanetType.Oceanic, AtmosphereBiome.Ice);
        Assert.Equal(AtmospherePresetKind.Icy, icy.Preset);
        Assert.Equal(AtmosphereProtection.SealedSuit, icy.Toxicity.RequiredProtection);
        Assert.True(icy.Column.Composition.GetFraction(AtmosphereSpecies.O2) <= 0.0021);

        AtmosphereEnvironment lava = AtmosphereGenerator.Generate(11UL, 12UL, PlanetType.Oceanic, AtmosphereBiome.Lava);
        Assert.Equal(AtmospherePresetKind.Volcanic, lava.Preset);
        Assert.Equal(AtmosphereCloudType.VolcanicAsh, lava.Clouds.PrimaryKind);
        Assert.Equal(AtmospherePrecipitationKind.AshFall, lava.Weather.Precipitation);

        // Экзотические биомы.
        AtmosphereEnvironment titan = AtmosphereGenerator.Generate(21UL, 22UL, PlanetType.Exotic, AtmosphereBiome.Ice);
        Assert.Equal(AtmospherePresetKind.TitanMethane, titan.Preset);
        Assert.Equal(AtmosphereCloudType.Methane, titan.Clouds.PrimaryKind);
        Assert.True(titan.Clouds.ContainsKind(AtmosphereCloudType.PhotochemicalHaze));
        Assert.Equal(AtmospherePrecipitationKind.MethaneRain, titan.Weather.Precipitation);
        Assert.True(titan.Weather.PrecipitationReachesSurface);

        AtmosphereEnvironment metal = AtmosphereGenerator.Generate(21UL, 22UL, PlanetType.Exotic, AtmosphereBiome.Lava);
        Assert.Equal(AtmospherePresetKind.ExoticMetalVapor, metal.Preset);
        Assert.Equal(AtmosphereCloudType.MetalSilicate, metal.Clouds.PrimaryKind);
        Assert.Equal(AtmospherePrecipitationKind.AshFall, metal.Weather.Precipitation);

        AtmosphereEnvironment chlorine = AtmosphereGenerator.Generate(21UL, 22UL, PlanetType.Exotic, AtmosphereBiome.Acid);
        Assert.Equal(AtmospherePresetKind.ExoticChlorine, chlorine.Preset);
        Assert.Equal(AtmosphereCloudType.PhotochemicalHaze, chlorine.Clouds.PrimaryKind);
        Assert.Equal(AtmospherePrecipitationKind.AcidRain, chlorine.Weather.Precipitation);
        Assert.Equal(AtmosphereToxicityClass.Lethal, chlorine.Toxicity.ToxicityClass);
    }

    [Fact]
    public void Generate_RejectsUnknownEnums()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereGenerator.Generate(1UL, 2UL, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereGenerator.Generate(1UL, 2UL, PlanetType.Oceanic, (AtmosphereBiome)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereGenerator.GenerateColumn(1UL, 2UL, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereGenerator.GenerateColumn(1UL, 2UL, PlanetType.Oceanic, (AtmosphereBiome)999));
    }

    [Fact]
    public void SaveState_JsonRoundTrip_IsExactAndDeterministic()
    {
        foreach (AtmospherePresetKind kind in AtmospherePresets.AllPresets)
        {
            AtmosphereEnvironment env = AtmosphereCompositionAnalyzer.AnalyzePreset(kind);
            AssertSaveRoundTrip(env.Column, env.Preset, env.PlanetType, AtmosphereBiome.Auto);
        }

        foreach (PlanetType type in AllTypes)
        {
            AtmosphereEnvironment env = AtmosphereGenerator.Generate(777UL, 888UL, type);
            AssertSaveRoundTrip(env.Column, env.Preset, env.PlanetType, env.Biome);
        }

        // Разные seed-варианты генератора.
        for (ulong seed = 0; seed < 5; seed++)
        {
            AtmosphereEnvironment env = AtmosphereGenerator.Generate(seed, seed * 31UL, PlanetType.Desert);
            AssertSaveRoundTrip(env.Column, env.Preset, env.PlanetType, env.Biome);
        }

        AtmosphereColumn earth = AtmospherePresets.Get(AtmospherePresetKind.Earthlike).ToColumn();
        AtmosphereSaveState state = AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, PlanetType.Oceanic, AtmosphereBiome.Ocean);
        string json = AtmosphereSaveState.ToJson(state);
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"surfacePressureKPa\":", json);
        Assert.Equal(AtmospherePresetKind.Earthlike, AtmosphereSaveState.FromJson(json).Preset);
        Assert.Equal(PlanetType.Oceanic, AtmosphereSaveState.FromJson(json).PlanetType);
        Assert.Equal(AtmosphereBiome.Ocean, AtmosphereSaveState.FromJson(json).Biome);
        Assert.Throws<ArgumentNullException>(() => AtmosphereSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereSaveState.FromJson(null!));
        Assert.Throws<ArgumentNullException>(() => AtmosphereSaveState.FromColumn(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereSaveState.FromColumn(earth, (AtmospherePresetKind)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, PlanetType.Oceanic, (AtmosphereBiome)999));
    }

    [Fact]
    public void SaveState_RejectsCorruptedAndInvalidData_WithTypedErrors()
    {
        AtmosphereColumn earth = AtmospherePresets.Get(AtmospherePresetKind.Earthlike).ToColumn();
        string valid = AtmosphereSaveState.ToJson(AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, PlanetType.Oceanic, AtmosphereBiome.Ocean));

        Assert.Equal(AtmosphereErrorCode.EmptyJson, CatchError("   ").Code);
        Assert.Equal(AtmosphereErrorCode.CorruptedJson, CatchError("{").Code);
        Assert.Equal(AtmosphereErrorCode.CorruptedJson, CatchError("null").Code);
        Assert.Equal(AtmosphereErrorCode.CorruptedJson, CatchError("{}").Code);
        Assert.Equal(AtmosphereErrorCode.CorruptedJson, CatchError(valid.Substring(0, valid.Length / 2)).Code);
        Assert.Equal(AtmosphereErrorCode.CorruptedJson, CatchError(RemoveJsonProperty(valid, "temperatureK")).Code);
        Assert.Equal(AtmosphereErrorCode.CorruptedJson, CatchError(SetJsonProperty(valid, "temperatureK", "\"NaN\"")).Code);

        Assert.Equal(AtmosphereErrorCode.UnsupportedVersion, CatchError(SetJsonProperty(valid, "schemaVersion", "2")).Code);
        Assert.Equal(AtmosphereErrorCode.UnknownPreset, CatchError(SetJsonProperty(valid, "preset", "999")).Code);
        Assert.Equal(AtmosphereErrorCode.UnknownPlanetType, CatchError(SetJsonProperty(valid, "planetType", "999")).Code);
        Assert.Equal(AtmosphereErrorCode.UnknownBiome, CatchError(SetJsonProperty(valid, "biome", "999")).Code);

        string unknownSpecies = ReplaceFirst(valid, "\"species\":", "999");
        Assert.Equal(AtmosphereErrorCode.UnknownSpecies, CatchError(unknownSpecies).Code);

        string negativeFraction = ReplaceFirst(valid, "\"moleFraction\":", "-0.5");
        Assert.Equal(AtmosphereErrorCode.InvalidFraction, CatchError(negativeFraction).Code);

        string duplicateSpecies = ReplaceFirst(valid, "\"species\":", "4");
        Assert.Equal(AtmosphereErrorCode.InvalidFraction, CatchError(duplicateSpecies).Code);

        string badSum = ReplaceFirst(valid, "\"moleFraction\":", "0.5");
        Assert.Equal(AtmosphereErrorCode.FractionsNotNormalized, CatchError(badSum).Code);

        Assert.Equal(AtmosphereErrorCode.InvalidPressure, CatchError(SetJsonProperty(valid, "surfacePressureKPa", "-1")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidPressure, CatchError(SetJsonProperty(valid, "surfacePressureKPa", "1e12")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidTemperature, CatchError(SetJsonProperty(valid, "temperatureK", "10")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidTemperature, CatchError(SetJsonProperty(valid, "temperatureK", "5000")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidGravity, CatchError(SetJsonProperty(valid, "gravityMps2", "0.1")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidColumn, CatchError(SetJsonProperty(valid, "rotationPeriodHours", "0")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidColumn, CatchError(SetJsonProperty(valid, "troposphereTopKm", "60")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidColumn, CatchError(SetJsonProperty(valid, "temperatureFloorK", "500")).Code);
        Assert.Equal(AtmosphereErrorCode.InvalidColumn, CatchError(SetJsonProperty(valid, "maxDepthKm", "5")).Code);
        Assert.Equal(AtmosphereErrorCode.InconsistentAirless, CatchError(SetJsonProperty(valid, "surfacePressureKPa", "0")).Code);

        string airlessJson = AtmosphereSaveState.ToJson(
            AtmosphereSaveState.FromColumn(AtmospherePresets.Get(AtmospherePresetKind.Airless).ToColumn(), AtmospherePresetKind.Airless, PlanetType.Rocky, AtmosphereBiome.Barren));
        Assert.Equal(AtmosphereErrorCode.InconsistentAirless, CatchError(SetJsonProperty(airlessJson, "topAltitudeKm", "10")).Code);
        Assert.Equal(AtmosphereErrorCode.InconsistentAirless, CatchError(airlessJson.Replace("\"composition\":[]", "\"composition\":[{\"species\":8,\"moleFraction\":1}]", StringComparison.Ordinal)).Code);

        string giantJson = AtmosphereSaveState.ToJson(
            AtmosphereSaveState.FromColumn(AtmospherePresets.Get(AtmospherePresetKind.GasGiant).ToColumn(), AtmospherePresetKind.GasGiant, PlanetType.GasGiant, AtmosphereBiome.Temperate));
        Assert.Equal(AtmosphereErrorCode.InvalidColumn, CatchError(SetJsonProperty(giantJson, "hasSolidSurface", "true")).Code);

        Assert.Throws<ArgumentNullException>(() => AtmosphereSaveState.FromJson(null!));
        Assert.False(AtmosphereSaveState.TryFromJson("   ", out AtmosphereSaveState? badState, out AtmosphereCompositionException? badError));
        Assert.Null(badState);
        Assert.NotNull(badError);
        Assert.Equal(AtmosphereErrorCode.EmptyJson, badError!.Code);
        Assert.False(AtmosphereSaveState.TryFromJson(null, out _, out AtmosphereCompositionException? nullError));
        Assert.Equal(AtmosphereErrorCode.EmptyJson, nullError!.Code);
        Assert.True(AtmosphereSaveState.TryFromJson(valid, out AtmosphereSaveState? goodState, out AtmosphereCompositionException? goodError));
        Assert.NotNull(goodState);
        Assert.Null(goodError);
    }

    [Fact]
    public void SaveState_Clamped_SoftNormalizesBrokenData()
    {
        AtmosphereColumn earth = AtmospherePresets.Get(AtmospherePresetKind.Earthlike).ToColumn();
        AtmosphereSaveState state = AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, PlanetType.Oceanic, AtmosphereBiome.Ocean);
        state.SchemaVersion = 99;
        state.Preset = (AtmospherePresetKind)999;
        state.PlanetType = (PlanetType)999;
        state.Biome = (AtmosphereBiome)999;
        state.Composition = new List<AtmosphereSpeciesShareSave>
        {
            new() { Species = AtmosphereSpecies.N2, MoleFraction = 2.0 },
            new() { Species = AtmosphereSpecies.O2, MoleFraction = 1.0 },
            new() { Species = AtmosphereSpecies.O2, MoleFraction = -5.0 },
            new() { Species = AtmosphereSpecies.Ar, MoleFraction = double.NaN },
            new() { Species = (AtmosphereSpecies)999, MoleFraction = 0.4 },
        };
        state.SurfacePressureKPa = 101.325;
        state.TemperatureK = double.NaN;
        state.GravityMps2 = 0.0;
        state.LapseRateKPerKm = 500.0;
        state.TemperatureFloorK = 5000.0;
        state.TopAltitudeKm = 99999.0;
        state.TroposphereTopKm = 300.0;
        state.StratosphereTopKm = 200.0;
        state.MesosphereTopKm = 100.0;
        state.RotationPeriodHours = -5.0;
        state.HasSolidSurface = true;
        state.MaxDepthKm = 50.0;

        AtmosphereSaveState clamped = state.Clamped();
        Assert.Equal(AtmosphereSaveState.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.True(Enum.IsDefined(typeof(AtmospherePresetKind), clamped.Preset));
        Assert.True(Enum.IsDefined(typeof(PlanetType), clamped.PlanetType));
        Assert.True(Enum.IsDefined(typeof(AtmosphereBiome), clamped.Biome));
        Assert.True(clamped.Composition is { Count: 2 });
        Assert.Equal(AtmosphereSpecies.N2, clamped.Composition![0].Species);
        Assert.Equal(AtmosphereSpecies.O2, clamped.Composition[1].Species);
        Assert.InRange(clamped.Composition[0].MoleFraction, 0.66, 0.67);
        Assert.InRange(clamped.TemperatureK, AtmosphereColumn.MinTemperatureK, AtmosphereColumn.MaxTemperatureK);
        Assert.InRange(clamped.GravityMps2, AtmosphereColumn.MinGravityMps2, AtmosphereColumn.MaxGravityMps2);
        Assert.InRange(clamped.RotationPeriodHours, AtmosphereColumn.MinRotationPeriodHours, AtmosphereColumn.MaxRotationPeriodHours);
        Assert.Equal(0.0, clamped.MaxDepthKm);
        string json = AtmosphereSaveState.ToJson(clamped);
        AtmosphereSaveState restored = AtmosphereSaveState.FromJson(json);
        Assert.Equal(json, AtmosphereSaveState.ToJson(restored));
        AssertColumnEqual(clamped.ToColumn(), restored.ToColumn());
        Assert.Equal(json, AtmosphereSaveState.ToJson(clamped.Clamped()));

        // Отрицательное давление мягко прижимается к 0 → согласованный вакуум.
        AtmosphereSaveState negativePressure = AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, PlanetType.Oceanic, AtmosphereBiome.Ocean);
        negativePressure.SurfacePressureKPa = -10.0;
        AtmosphereSaveState negativeClamped = negativePressure.Clamped();
        Assert.Equal(0.0, negativeClamped.SurfacePressureKPa);
        Assert.Empty(negativeClamped.Composition!);
        Assert.True(negativeClamped.ToColumn().IsAirless);

        // Мягкий кламп безвоздушной несогласованности: давление 0 → чистый вакуум.
        AtmosphereSaveState zero = AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, PlanetType.Oceanic, AtmosphereBiome.Ocean);
        zero.SurfacePressureKPa = 0.0;
        AtmosphereSaveState zeroClamped = zero.Clamped();
        Assert.Empty(zeroClamped.Composition!);
        Assert.Equal(0.0, zeroClamped.TopAltitudeKm);
        Assert.Equal(0.0, zeroClamped.LapseRateKPerKm);
        Assert.Equal(zeroClamped.TemperatureK, zeroClamped.TemperatureFloorK);
        AtmosphereColumn zeroColumn = zeroClamped.ToColumn();
        Assert.True(zeroColumn.IsAirless);

        // Газовый гигант с твёрдой поверхностью → мягко без твёрдой поверхности.
        AtmosphereSaveState giant = AtmosphereSaveState.FromColumn(
            AtmospherePresets.Get(AtmospherePresetKind.GasGiant).ToColumn(),
            AtmospherePresetKind.GasGiant,
            PlanetType.GasGiant,
            AtmosphereBiome.Temperate);
        giant.HasSolidSurface = true;
        AtmosphereSaveState giantClamped = giant.Clamped();
        Assert.False(giantClamped.HasSolidSurface);
        Assert.True(giantClamped.MaxDepthKm > 0.0);
        Assert.Equal(AtmosphereSaveState.ToJson(giantClamped), AtmosphereSaveState.ToJson(giantClamped.Clamped()));
    }

    [Fact]
    public void SaveState_IsCultureInvariant()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            AtmosphereColumn earth = AtmospherePresets.Get(AtmospherePresetKind.Earthlike).ToColumn();
            AtmosphereSaveState state = AtmosphereSaveState.FromColumn(earth, AtmospherePresetKind.Earthlike, PlanetType.Oceanic, AtmosphereBiome.Ocean);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            string en = AtmosphereSaveState.ToJson(state);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
            string ru = AtmosphereSaveState.ToJson(state);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            string de = AtmosphereSaveState.ToJson(AtmosphereSaveState.FromJson(en));

            Assert.Equal(en, ru);
            Assert.Equal(en, de);
            Assert.Contains(".", en, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    private static void AssertEnvironmentConsistent(AtmosphereEnvironment env, PlanetType type)
    {
        AtmosphereColumn column = env.Column;
        Assert.Equal(column, column.Clamped());
        Assert.Equal(env.Clouds.HasClouds, env.Clouds.Primary is not null);

        AtmosphereComposition comp = column.Composition;
        if (column.IsAirless)
        {
            Assert.True(comp.IsEmpty);
            Assert.Equal(0.0, column.SurfacePressureKPa);
            Assert.Equal(0.0, env.Entry.HeatingSeverity01);
            Assert.Equal(0.0, env.Greenhouse.GreenhouseDeltaTK);
            Assert.False(env.Clouds.HasClouds);
            Assert.Equal(AtmosphereColor.Black, env.Optics.SkyColorZenith);
            Assert.Equal(AtmosphereProtection.SealedSuit, env.Toxicity.RequiredProtection);
            Assert.Equal(AtmosphereGreenhouseClass.Negligible, env.Greenhouse.GreenhouseClass);
            Assert.Equal(0.0, env.Weather.WindSpeedMps);
            return;
        }

        Assert.Equal(1.0, comp.TotalMoleFraction, 9);
        Assert.True(column.SurfacePressureKPa > 0.0);
        Assert.True(double.IsFinite(column.ScaleHeightKm) && column.ScaleHeightKm > 0.0);
        Assert.True(double.IsFinite(column.SurfaceDensityKgM3) && column.SurfaceDensityKgM3 > 0.0);
        Assert.InRange(env.Greenhouse.GreenhouseDeltaTK, 0.0, column.SurfaceTemperatureK);
        Assert.InRange(env.Optics.SkyLuminance01, 0.0, 1.0);
        Assert.InRange(env.Toxicity.ToxicityIndex01, 0.0, 1.0);
        Assert.InRange(env.Weather.StormIntensity01, 0.0, 1.0);

        // Кислород: значимый (> 1 %) только на мирах с жизнью/фотосинтезом (океанические/джунгли).
        double o2 = comp.GetFraction(AtmosphereSpecies.O2);
        if (type is PlanetType.Oceanic or PlanetType.Jungle)
        {
            Assert.True(o2 < 0.4);
        }
        else
        {
            Assert.True(o2 <= 0.0021, $"На {type} не должно быть значимого кислорода (получено {o2}).");
        }

        // Кислотные облака: только при SO2 + H2O + H2SO4 в холодном облачном слое, и наоборот.
        double fSO2 = comp.GetFraction(AtmosphereSpecies.SO2);
        double fH2O = comp.GetFraction(AtmosphereSpecies.H2O);
        double fH2SO4 = comp.GetFraction(AtmosphereSpecies.H2SO4);
        if (env.Clouds.HasAcidClouds)
        {
            Assert.True(fH2SO4 >= 1.0e-6);
            Assert.True(fSO2 >= 3.0e-5);
            Assert.True(fH2O >= 5.0e-6);
            Assert.True(column.SurfacePressureKPa >= 20.0);
        }
        else if (fH2SO4 >= 1.0e-6 && fSO2 >= 3.0e-5 && fH2O >= 5.0e-6 && column.SurfacePressureKPa >= 20.0)
        {
            double baseKm = Math.Clamp(2.8 * column.ScaleHeightKm, 8.0, 60.0);
            double cloudTemperature = column.TemperatureAt(baseKm);
            if (cloudTemperature >= 260.0 && cloudTemperature <= 450.0)
            {
                Assert.True(env.Clouds.HasAcidClouds, "При SO2 + парах воды + H2SO4 в холодном слое должны быть кислотные облака.");
            }
        }

        if (env.Clouds.ContainsKind(AtmosphereCloudType.Methane))
        {
            Assert.True(comp.GetFraction(AtmosphereSpecies.CH4) >= 0.01);
            Assert.InRange(column.SurfaceTemperatureK, 70.0, 120.0);
            Assert.True(column.SurfacePressureKPa >= 20.0);
        }

        if (env.Clouds.ContainsKind(AtmosphereCloudType.Ammonia))
        {
            Assert.True(comp.GetFraction(AtmosphereSpecies.NH3) >= 5.0e-4);
            Assert.False(column.HasSolidSurface);
        }

        for (int i = 0; i < env.Clouds.Layers.Count; i++)
        {
            AtmosphereCloudLayer layer = env.Clouds.Layers[i];
            Assert.True(layer.TopAltitudeKm > layer.BaseAltitudeKm);
            if (i > 0)
            {
                Assert.True(env.Clouds.Layers[i - 1].BaseAltitudeKm <= layer.BaseAltitudeKm);
            }
        }

        // Требования к защите согласованы с дыханием и давлением.
        if (env.Toxicity.IsBreathable)
        {
            Assert.Equal(AtmosphereProtection.None, env.Toxicity.RequiredProtection);
            Assert.Equal(AtmosphereToxicityClass.Safe, env.Toxicity.ToxicityClass);
            Assert.True(env.Habitability.HumanBreathable);
            Assert.True(env.Toxicity.SupportsAirConverter);
            Assert.True(env.Toxicity.RespiratoryBurn01 <= 0.05);
            Assert.True(env.Toxicity.Corrosivity01 <= 0.02);
        }
        else
        {
            Assert.True(env.Toxicity.RequiresAirConverter || env.Toxicity.RequiresSealedSuit);
            if (column.SurfacePressureKPa < AtmosphereHazards.AirConverterMinPressureKPa)
            {
                Assert.True(env.Toxicity.RequiresSealedSuit);
                Assert.False(env.Toxicity.RequiresAirConverter);
            }
            else
            {
                Assert.True(env.Toxicity.RequiresAirConverter);
            }

            if (env.Toxicity.Corrosivity01 >= AtmosphereHazards.AcidFilterThreshold || env.Toxicity.RespiratoryBurn01 >= 0.5)
            {
                Assert.True(env.Toxicity.RequiresAcidFilter);
                Assert.True(env.Toxicity.RequiresCorrosionProtection);
            }

            if (env.Toxicity.ParticulateLoad01 >= AtmosphereHazards.ParticulateFilterThreshold)
            {
                Assert.True(env.Toxicity.RequiresParticulateFilter);
            }
        }

        // Согласованность по пресетам.
        switch (env.Preset)
        {
            case AtmospherePresetKind.Earthlike:
                Assert.True(
                    env.Clouds.PrimaryKind == AtmosphereCloudType.Water,
                    $"Ожидались водные облака (type={type}, biome={env.Biome}, T={column.SurfaceTemperatureK:F2}, p={column.SurfacePressureKPa:F2}, "
                    + $"H2O={comp.GetFraction(AtmosphereSpecies.H2O):F5}, SO2={comp.GetFraction(AtmosphereSpecies.SO2):E2}, H2SO4={comp.GetFraction(AtmosphereSpecies.H2SO4):E2}, "
                    + $"primary={env.Clouds.PrimaryKind}).");
                Assert.True(env.Optics.SkyColorZenith.B > env.Optics.SkyColorZenith.R * 1.3);
                Assert.InRange(env.Greenhouse.GreenhouseDeltaTK, 15.0, 50.0);
                if (env.Biome == AtmosphereBiome.Acid)
                {
                    // Закисленный землеподобный мир: кислород от жизни остаётся, но кислоты делают атмосферу непригодной.
                    Assert.True(comp.GetFraction(AtmosphereSpecies.O2) > 0.15);
                    Assert.False(env.Toxicity.IsBreathable);
                    Assert.Equal(AtmospherePrecipitationKind.AcidRain, env.Weather.Precipitation);
                    Assert.True(env.Weather.PrecipitationCorrosive);
                    Assert.True(env.Toxicity.ToxicityIndex01 > 0.5);
                }
                else
                {
                    Assert.True(
                        env.Toxicity.IsBreathable,
                        $"Сгенерированный землеподобный мир должен быть пригоден для дыхания (type={type}, biome={env.Biome}, p={column.SurfacePressureKPa:F3}, "
                        + $"T={column.SurfaceTemperatureK:F2}, pO2={env.Toxicity.OxygenPartialPressureKPa:F2}, pCO2={env.Toxicity.CarbonDioxidePartialPressureKPa:F3}, "
                        + $"tox={env.Toxicity.ToxicityIndex01:F3}, resp={env.Toxicity.RespiratoryBurn01:F3}, corr={env.Toxicity.Corrosivity01:F4}, part={env.Toxicity.ParticulateLoad01:F3}).");
                    Assert.Equal(AtmospherePrecipitationKind.WaterRain, env.Weather.Precipitation);
                    Assert.True(env.Habitability.HabitabilityScore01 > 0.8);
                }

                break;
            case AtmospherePresetKind.VenusianAcid:
                Assert.True(env.Clouds.HasAcidClouds);
                Assert.Equal(AtmosphereCloudType.SulfuricAcid, env.Clouds.PrimaryKind);
                Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
                Assert.True(env.Toxicity.ToxicityIndex01 > 0.9);
                Assert.True(env.Optics.SkyColorZenith.R > env.Optics.SkyColorZenith.B);
                Assert.True(env.Optics.HazeOpticalDepth > 5.0);
                Assert.Equal(AtmospherePrecipitationKind.AcidRain, env.Weather.Precipitation);
                Assert.True(env.Weather.PrecipitationCorrosive);
                Assert.True(env.Greenhouse.GreenhouseDeltaTK > 400.0);
                Assert.True(env.Toxicity.RequiresAcidFilter);
                Assert.True(env.Toxicity.RequiresSealedSuit);
                break;
            case AtmospherePresetKind.ThinMartian:
                Assert.Equal(AtmosphereCloudType.Dust, env.Clouds.PrimaryKind);
                Assert.Equal(AtmosphereProtection.SealedSuit | AtmosphereProtection.ParticulateFilter, env.Toxicity.RequiredProtection);
                Assert.True(env.Entry.HeatingSeverity01 < 0.02);
                Assert.True(env.Greenhouse.GreenhouseDeltaTK < 15.0);
                break;
            case AtmospherePresetKind.Icy:
                Assert.Equal(AtmosphereProtection.SealedSuit, env.Toxicity.RequiredProtection);
                Assert.True(env.Clouds.Layers.Count <= 1);
                if (env.Clouds.HasClouds)
                {
                    Assert.Equal(AtmosphereCloudType.IceCirrus, env.Clouds.PrimaryKind);
                }

                Assert.True(env.Greenhouse.GreenhouseDeltaTK < 3.0);
                Assert.True(env.Optics.VisibilityKm > 30.0);
                break;
            case AtmospherePresetKind.Volcanic:
                Assert.Equal(AtmosphereCloudType.VolcanicAsh, env.Clouds.PrimaryKind);
                Assert.Equal(AtmospherePrecipitationKind.AshFall, env.Weather.Precipitation);
                Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
                Assert.True(env.Toxicity.RequiresParticulateFilter);
                Assert.True(env.Toxicity.RequiresAcidFilter);
                Assert.True(env.Toxicity.RequiresAirConverter);
                Assert.True(env.Toxicity.RequiresSealedSuit);
                Assert.True(env.Greenhouse.GreenhouseDeltaTK > 200.0);
                Assert.True(env.Optics.VisibilityKm < 3.0);
                break;
            case AtmospherePresetKind.GasGiant:
                Assert.False(column.HasSolidSurface);
                Assert.Equal(AtmosphereCloudType.Ammonia, env.Clouds.PrimaryKind);
                Assert.True(env.Clouds.ContainsKind(AtmosphereCloudType.Water));
                Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
                Assert.True(env.Toxicity.RequiresAirConverter);
                Assert.True(env.Toxicity.RequiresAcidFilter);
                Assert.True(env.Toxicity.RequiresCorrosionProtection);
                Assert.True(env.Toxicity.RequiresSealedSuit);
                Assert.True(env.Weather.LightningActivity01 > 0.6);
                break;
            case AtmospherePresetKind.ExoticChlorine:
                Assert.Equal(AtmosphereCloudType.PhotochemicalHaze, env.Clouds.PrimaryKind);
                Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
                Assert.Equal(AtmospherePrecipitationKind.AcidRain, env.Weather.Precipitation);
                Assert.True(env.Weather.PrecipitationCorrosive);
                Assert.True(env.Toxicity.RequiresParticulateFilter);
                Assert.True(env.Toxicity.RequiresAcidFilter);
                Assert.True(env.Toxicity.RequiresAirConverter);
                Assert.True(env.Toxicity.RequiresSealedSuit);
                break;
            case AtmospherePresetKind.ExoticMetalVapor:
                Assert.Equal(AtmosphereCloudType.MetalSilicate, env.Clouds.PrimaryKind);
                Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
                Assert.Equal(AtmospherePrecipitationKind.AshFall, env.Weather.Precipitation);
                Assert.True(env.Toxicity.RequiresParticulateFilter);
                Assert.True(env.Toxicity.RequiresAcidFilter);
                Assert.True(env.Toxicity.RequiresSealedSuit);
                break;
            case AtmospherePresetKind.TitanMethane:
                Assert.Equal(AtmosphereCloudType.Methane, env.Clouds.PrimaryKind);
                Assert.True(env.Clouds.ContainsKind(AtmosphereCloudType.PhotochemicalHaze));
                Assert.Equal(AtmospherePrecipitationKind.MethaneRain, env.Weather.Precipitation);
                Assert.True(env.Weather.PrecipitationReachesSurface);
                Assert.Equal(AtmosphereProtection.AirConverter | AtmosphereProtection.ParticulateFilter, env.Toxicity.RequiredProtection);
                Assert.True(env.Optics.HazeOpticalDepth > 0.15);
                Assert.InRange(env.Greenhouse.GreenhouseDeltaTK, 5.0, 20.0);
                break;
            case AtmospherePresetKind.Radioactive:
                Assert.Equal(AtmosphereCloudType.Dust, env.Clouds.PrimaryKind);
                Assert.Equal(AtmosphereToxicityClass.Lethal, env.Toxicity.ToxicityClass);
                Assert.True(env.Toxicity.RequiresSealedSuit);
                Assert.True(env.Toxicity.RequiresAirConverter);
                Assert.True(env.Toxicity.RequiresParticulateFilter);
                break;
        }
    }

    private static void AssertSaveRoundTrip(AtmosphereColumn column, AtmospherePresetKind preset, PlanetType planetType, AtmosphereBiome biome)
    {
        AtmosphereSaveState state = AtmosphereSaveState.FromColumn(column, preset, planetType, biome);
        string json = AtmosphereSaveState.ToJson(state);
        AtmosphereSaveState restored = AtmosphereSaveState.FromJson(json);
        Assert.Equal(json, AtmosphereSaveState.ToJson(restored));
        Assert.Equal(json, AtmosphereSaveState.ToJson(restored.Clamped()));
        Assert.Equal(preset, restored.Preset);
        Assert.Equal(planetType, restored.PlanetType);
        Assert.Equal(biome, restored.Biome);
        AtmosphereColumn roundTripped = restored.ToColumn();
        AssertColumnEqual(column, roundTripped);
        Assert.True(AtmosphereSaveState.TryFromJson(json, out AtmosphereSaveState? tryState, out AtmosphereCompositionException? tryError));
        Assert.NotNull(tryState);
        Assert.Null(tryError);
        Assert.Equal(json, AtmosphereSaveState.ToJson(tryState!));
    }

    private static AtmosphereCompositionException CatchError(string json)
    {
        AtmosphereCompositionException? caught = null;
        try
        {
            AtmosphereSaveState.FromJson(json);
        }
        catch (AtmosphereCompositionException ex)
        {
            caught = ex;
        }

        Assert.NotNull(caught);
        Assert.False(string.IsNullOrWhiteSpace(caught!.Message));
        return caught;
    }

    private static string ReplaceFirst(string json, string token, string replacement)
    {
        int start = json.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Токен {token} не найден в JSON.");
        int valueStart = start + token.Length;
        int end = valueStart;
        while (end < json.Length && json[end] != ',' && json[end] != '}' && json[end] != ']')
        {
            end++;
        }

        return json.Remove(valueStart, end - valueStart).Insert(valueStart, replacement);
    }

    private static string RemoveJsonProperty(string json, string propertyName)
    {
        string token = "\"" + propertyName + "\":";
        int start = json.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Свойство {propertyName} не найдено в JSON.");
        int end = start + token.Length;
        while (end < json.Length && json[end] != ',' && json[end] != '}')
        {
            end++;
        }

        if (end < json.Length && json[end] == ',')
        {
            end++;
        }

        return json.Remove(start, end - start);
    }

    private static string SetJsonProperty(string json, string propertyName, string rawValue)
    {
        string token = "\"" + propertyName + "\":";
        int start = json.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Свойство {propertyName} не найдено в JSON.");
        int valueStart = start + token.Length;
        int end = valueStart;
        while (end < json.Length && json[end] != ',' && json[end] != '}')
        {
            end++;
        }

        return json.Remove(valueStart, end - valueStart).Insert(valueStart, rawValue);
    }

    private static void AssertEnvironmentEqual(AtmosphereEnvironment expected, AtmosphereEnvironment actual)
    {
        Assert.Equal(expected.Preset, actual.Preset);
        Assert.Equal(expected.PlanetType, actual.PlanetType);
        Assert.Equal(expected.Biome, actual.Biome);
        AssertColumnEqual(expected.Column, actual.Column);
        Assert.Equal(expected.Optics.SkyColorZenith, actual.Optics.SkyColorZenith);
        Assert.Equal(expected.Optics.SkyColorHorizon, actual.Optics.SkyColorHorizon);
        Assert.Equal(expected.Optics.SunsetColor, actual.Optics.SunsetColor);
        Assert.Equal(expected.Optics.VisibilityKm, actual.Optics.VisibilityKm);
        Assert.Equal(expected.Clouds.PrimaryKind, actual.Clouds.PrimaryKind);
        Assert.Equal(expected.Clouds.PrimaryColor, actual.Clouds.PrimaryColor);
        Assert.Equal(expected.Clouds.Layers.Count, actual.Clouds.Layers.Count);
        Assert.Equal(expected.Weather.Precipitation, actual.Weather.Precipitation);
        Assert.Equal(expected.Weather.StormIntensity01, actual.Weather.StormIntensity01);
        Assert.Equal(expected.Weather.LightningActivity01, actual.Weather.LightningActivity01);
        Assert.Equal(expected.Toxicity.ToxicityIndex01, actual.Toxicity.ToxicityIndex01);
        Assert.Equal(expected.Toxicity.Corrosivity01, actual.Toxicity.Corrosivity01);
        Assert.Equal(expected.Toxicity.RequiredProtection, actual.Toxicity.RequiredProtection);
        Assert.Equal(expected.Toxicity.ToxicityClass, actual.Toxicity.ToxicityClass);
        Assert.Equal(expected.Habitability.HabitabilityScore01, actual.Habitability.HabitabilityScore01);
        Assert.Equal(expected.Habitability.Class, actual.Habitability.Class);
        Assert.Equal(expected.Greenhouse.GreenhouseDeltaTK, actual.Greenhouse.GreenhouseDeltaTK);
        Assert.Equal(expected.Radiation.ShieldingIndex01, actual.Radiation.ShieldingIndex01);
        Assert.Equal(expected.Radiation.UltravioletAbsorption01, actual.Radiation.UltravioletAbsorption01);
        Assert.Equal(expected.Entry.HeatingSeverity01, actual.Entry.HeatingSeverity01);
        Assert.Equal(expected.Entry.EntryHeatCoefficient, actual.Entry.EntryHeatCoefficient);
    }

    private static void AssertColumnEqual(AtmosphereColumn expected, AtmosphereColumn actual)
    {
        Assert.Equal(expected.Composition.Shares.Count, actual.Composition.Shares.Count);
        for (int i = 0; i < expected.Composition.Shares.Count; i++)
        {
            Assert.Equal(expected.Composition.Shares[i].Species, actual.Composition.Shares[i].Species);
            Assert.Equal(expected.Composition.Shares[i].MoleFraction, actual.Composition.Shares[i].MoleFraction);
        }

        Assert.Equal(expected.SurfacePressureKPa, actual.SurfacePressureKPa);
        Assert.Equal(expected.SurfaceTemperatureK, actual.SurfaceTemperatureK);
        Assert.Equal(expected.SurfaceGravityMps2, actual.SurfaceGravityMps2);
        Assert.Equal(expected.LapseRateKPerKm, actual.LapseRateKPerKm);
        Assert.Equal(expected.TemperatureFloorK, actual.TemperatureFloorK);
        Assert.Equal(expected.TopAltitudeKm, actual.TopAltitudeKm);
        Assert.Equal(expected.TroposphereTopKm, actual.TroposphereTopKm);
        Assert.Equal(expected.StratosphereTopKm, actual.StratosphereTopKm);
        Assert.Equal(expected.MesosphereTopKm, actual.MesosphereTopKm);
        Assert.Equal(expected.RotationPeriodHours, actual.RotationPeriodHours);
        Assert.Equal(expected.HasSolidSurface, actual.HasSolidSurface);
        Assert.Equal(expected.MaxDepthKm, actual.MaxDepthKm);
    }

    private static bool ColumnDiffers(AtmosphereColumn a, AtmosphereColumn b)
    {
        if (a.Composition.Shares.Count != b.Composition.Shares.Count)
        {
            return true;
        }

        for (int i = 0; i < a.Composition.Shares.Count; i++)
        {
            if (a.Composition.Shares[i].Species != b.Composition.Shares[i].Species
                || a.Composition.Shares[i].MoleFraction != b.Composition.Shares[i].MoleFraction)
            {
                return true;
            }
        }

        return a.SurfacePressureKPa != b.SurfacePressureKPa
            || a.SurfaceTemperatureK != b.SurfaceTemperatureK
            || a.SurfaceGravityMps2 != b.SurfaceGravityMps2
            || a.LapseRateKPerKm != b.LapseRateKPerKm
            || a.TemperatureFloorK != b.TemperatureFloorK
            || a.TopAltitudeKm != b.TopAltitudeKm
            || a.TroposphereTopKm != b.TroposphereTopKm
            || a.StratosphereTopKm != b.StratosphereTopKm
            || a.MesosphereTopKm != b.MesosphereTopKm
            || a.RotationPeriodHours != b.RotationPeriodHours
            || a.HasSolidSurface != b.HasSolidSurface
            || a.MaxDepthKm != b.MaxDepthKm;
    }
}
