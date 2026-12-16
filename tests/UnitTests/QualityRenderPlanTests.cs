using System;
using System.Collections.Generic;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистого отображения настроек качества мира в план рендера
/// (<see cref="QualityRenderPlan"/> → <see cref="SeamlessRenderSettings"/>):
/// сохранение эталонных значений High School, монотонность пресетов, клампы таблиц,
/// бюджеты генерации/ОЗУ и отсутствие побочных эффектов на настройках.
/// </summary>
public sealed class QualityRenderPlanTests
{
    /// <summary>Пресеты в порядке роста нагрузки.</summary>
    public static IEnumerable<object[]> PresetsInOrder => new[]
    {
        new object[] { WorldQualityPreset.PotatoPc },
        new object[] { WorldQualityPreset.IlyaAnbernic },
        new object[] { WorldQualityPreset.Easy },
        new object[] { WorldQualityPreset.Gadalka },
        new object[] { WorldQualityPreset.HighSchool },
        new object[] { WorldQualityPreset.SteamDeck },
        new object[] { WorldQualityPreset.DptQuantumPc2 },
    };

    [Fact]
    public void Default_IsHighSchoolReference()
    {
        SeamlessRenderSettings plan = QualityRenderPlan.Default;

        Assert.Equal(WorldQualityPreset.HighSchool, plan.Preset);
        Assert.Equal("High School", plan.PresetTitle);
        Assert.False(plan.LowSpec);
        Assert.Equal(QualityRenderPlan.Default, QualityRenderPlan.From((WorldQualitySettings?)null, lowSpec: false));
    }

    [Fact]
    public void NullSettings_OnLowSpec_ResolvesToAnbernic()
    {
        SeamlessRenderSettings plan = QualityRenderPlan.From((WorldQualitySettings?)null, lowSpec: true);

        Assert.Equal(WorldQualityPreset.IlyaAnbernic, plan.Preset);
        Assert.Equal("Илья Anbernic", plan.PresetTitle);
        Assert.True(plan.LowSpec);
        Assert.Equal(50, plan.RenderScalePercent);
        Assert.Equal(30, plan.FpsLimit);
        Assert.True(plan.PowerSaving);
    }

    [Fact]
    public void AutoPreset_ResolvesByPlatformProfile()
    {
        var settings = new WorldQualitySettings();
        Assert.Equal(WorldQualityPreset.Auto, settings.Preset);

        SeamlessRenderSettings desktop = QualityRenderPlan.From(settings, lowSpec: false);
        SeamlessRenderSettings handheld = QualityRenderPlan.From(settings, lowSpec: true);

        Assert.Equal(WorldQualityPreset.HighSchool, desktop.Preset);
        Assert.Equal(WorldQualityPreset.IlyaAnbernic, handheld.Preset);
    }

    [Fact]
    public void HighSchool_PreservesLegacyNormalAndHighShaderDefaults()
    {
        SeamlessRenderSettings plan = QualityRenderPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

        // Прежние значения шейдера неба: 800 звёзд ⇒ порог 0.972 и 0.993, пыль 1.0, 2/3 октавы.
        Assert.Equal(800, plan.StarCount);
        Assert.Equal(0.972, plan.StarPresenceThreshold, 10);
        Assert.Equal(0.993, plan.BrightStarPresenceThreshold, 10);
        Assert.Equal(1.0, plan.DustAmount);
        Assert.Equal(2, plan.NebulaOctaves);
        Assert.Equal(3, plan.CloudOctaves);
        Assert.False(plan.LowSpecShaders);

        // Прежний уровень «высокого» качества демо: 40/64/96 сегментов сфер, 4 октавы планет;
        // атмосфера High School (качество 2) = 40 сегментов, максимум (56) — у Steam Deck/Quantum.
        Assert.Equal(40, plan.FarSegments);
        Assert.Equal(20, plan.FarRings);
        Assert.Equal(64, plan.MidSegments);
        Assert.Equal(32, plan.MidRings);
        Assert.Equal(96, plan.NearSegments);
        Assert.Equal(48, plan.NearRings);
        Assert.Equal(40, plan.AtmosphereSegments);
        Assert.Equal(20, plan.AtmosphereRings);
        Assert.Equal(4, plan.PlanetOctaves);

        Assert.Equal(100, plan.RenderScalePercent);
        Assert.Equal(1.0, plan.RenderScale);
        Assert.Equal(120, plan.FpsLimit);
        Assert.Equal(2, plan.Shadows);
        Assert.Equal(2, plan.ShadowSplits);
        Assert.Equal(600.0f, plan.ShadowMaxDistance);

        Assert.Equal(38, plan.TerrainRings);
        Assert.Equal(102, plan.TerrainSegments);
        Assert.Equal(1.5, plan.TerrainPatchScale, 6);
        Assert.Equal(0.71, plan.TerrainDetailStrength, 6);
        Assert.Equal(96, plan.OrbitSamples);
        Assert.Equal(26, plan.RockCount);
        Assert.Equal(8, plan.PadLightCount);
        Assert.Equal(4, plan.StationBeaconCount);
        Assert.True(plan.BuildNearLod);
    }

    [Fact]
    public void Potato_LowersEveryHeavyKnob()
    {
        SeamlessRenderSettings potato = QualityRenderPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: false);
        SeamlessRenderSettings high = QualityRenderPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

        Assert.Equal(50, potato.RenderScalePercent);
        Assert.Equal(0.5, potato.RenderScale);
        Assert.Equal(30, potato.FpsLimit);
        Assert.Equal(0, potato.Shadows);
        Assert.Equal(0, potato.ShadowSplits);
        Assert.Equal(0.0f, potato.ShadowMaxDistance);
        Assert.Equal(100, potato.StarCount);
        Assert.Equal(0.9965, potato.StarPresenceThreshold, 10);
        Assert.Equal(0.0, potato.DustAmount);
        Assert.Equal(1, potato.NebulaOctaves);
        Assert.Equal(1, potato.CloudOctaves);
        Assert.True(potato.LowSpecShaders);
        Assert.Equal(24, potato.FarSegments);
        Assert.Equal(36, potato.MidSegments);
        Assert.Equal(48, potato.NearSegments);
        Assert.Equal(24, potato.AtmosphereSegments);
        Assert.Equal(2, potato.PlanetOctaves);
        Assert.Equal(12, potato.TerrainRings);
        Assert.Equal(24, potato.TerrainSegments);
        Assert.Equal(48, potato.OrbitSamples);
        Assert.Equal(0, potato.RockCount);
        Assert.Equal(0, potato.PadLightCount);
        Assert.Equal(0, potato.StationBeaconCount);
        Assert.False(potato.BuildNearLod);
        Assert.Equal(5, potato.MaxActiveBodies);

        Assert.True(potato.StarPresenceThreshold > high.StarPresenceThreshold);
        Assert.True(potato.NearSegments < high.NearSegments);
        Assert.True(potato.TerrainSegments < high.TerrainSegments);
    }

    [Fact]
    public void QuantumPc2_RaisesEveryHeavyKnob()
    {
        SeamlessRenderSettings ultra = QualityRenderPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false);
        SeamlessRenderSettings high = QualityRenderPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false);

        Assert.Equal(2000, ultra.StarCount);
        Assert.Equal(0.93, ultra.StarPresenceThreshold, 10);
        Assert.Equal(1.4, ultra.DustAmount);
        Assert.Equal(3, ultra.NebulaOctaves);
        Assert.Equal(3, ultra.CloudOctaves);
        Assert.Equal(3, ultra.Shadows);
        Assert.Equal(4, ultra.ShadowSplits);
        Assert.Equal(1500.0f, ultra.ShadowMaxDistance);
        Assert.Equal(0, ultra.FpsLimit);
        Assert.Equal(100, ultra.RenderScalePercent);
        Assert.Equal(48, ultra.TerrainRings);
        Assert.Equal(132, ultra.TerrainSegments);
        Assert.Equal(682, ultra.MaxActiveBodies);
        Assert.Equal(4096, ultra.RamBudgetMb);
        Assert.Equal(4096L * 1024L * 1024L, ultra.RamBudgetBytes);

        Assert.True(ultra.StarPresenceThreshold < high.StarPresenceThreshold);
        Assert.True(ultra.DustAmount > high.DustAmount);
        Assert.True(ultra.ShadowSplits >= high.ShadowSplits);
        Assert.True(ultra.MaxActiveBodies > high.MaxActiveBodies);
    }

    [Theory]
    [MemberData(nameof(PresetsInOrder))]
    public void Presets_AreMonotonic(WorldQualityPreset preset)
    {
        SeamlessRenderSettings plan = QualityRenderPlan.FromPreset(preset, lowSpec: false);
        Assert.Equal(preset, plan.Preset);
        Assert.InRange(plan.RenderScalePercent, WorldQualitySettings.MinRenderScale, WorldQualitySettings.MaxRenderScale);
        Assert.InRange(plan.FarSegments, SeamlessRenderSettings.MinPlanetSegments, SeamlessRenderSettings.MaxPlanetSegments);
        Assert.InRange(plan.TerrainRings, SeamlessRenderSettings.MinTerrainRings, SeamlessRenderSettings.MaxTerrainRings);
        Assert.InRange(plan.TerrainSegments, SeamlessRenderSettings.MinTerrainSegments, SeamlessRenderSettings.MaxTerrainSegments);
        Assert.InRange(plan.StarPresenceThreshold, SeamlessRenderSettings.MinStarPresence, SeamlessRenderSettings.MaxStarPresence);
        Assert.InRange(plan.MaxActiveBodies, 1, plan.MaxActiveObjects);
        Assert.InRange(plan.PlanetOctaves, 2, 5);
        Assert.InRange(plan.NebulaOctaves, 1, 3);
        Assert.InRange(plan.CloudOctaves, 1, 3);

        // Смена пресета не должна оставлять «нулевые» задачи в бюджете.
        SeamlessStreamingBudget budget = plan.ToStreamingBudget();
        Assert.True(budget.MaxChunksPerFrame >= 1);
        Assert.True(budget.MaxTrianglesPerFrame >= 4096);
        Assert.True(budget.MaxMemoryBytesPerFrame >= 1);
    }

    [Fact]
    public void Presets_GrowInLoadOrder()
    {
        var plans = new List<SeamlessRenderSettings>();
        foreach (WorldQualityPreset preset in WorldQualityPresets.ConcretePresets)
        {
            plans.Add(QualityRenderPlan.FromPreset(preset, lowSpec: false));
        }

        for (int i = 1; i < plans.Count; i++)
        {
            SeamlessRenderSettings previous = plans[i - 1];
            SeamlessRenderSettings current = plans[i];
            Assert.True(current.StarCount >= previous.StarCount, $"звёзды {current.Preset}");
            Assert.True(current.StarPresenceThreshold <= previous.StarPresenceThreshold, $"порог звёзд {current.Preset}");
            Assert.True(current.NearSegments >= previous.NearSegments, $"LOD {current.Preset}");
            Assert.True(current.AtmosphereSegments >= previous.AtmosphereSegments, $"атмосфера {current.Preset}");
            Assert.True(current.TerrainSegments >= previous.TerrainSegments, $"террейн {current.Preset}");
            Assert.True(current.Shadows >= previous.Shadows, $"тени {current.Preset}");
            Assert.True(current.MaxActiveObjects >= previous.MaxActiveObjects, $"лимит объектов {current.Preset}");
            Assert.True(current.GenerationRatePerSecond >= previous.GenerationRatePerSecond, $"генерация {current.Preset}");
        }
    }

    [Fact]
    public void StreamingBudget_UsesChunkBudgetSpeedAndRam()
    {
        SeamlessStreamingBudget potato = QualityRenderPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: false).ToStreamingBudget();
        Assert.Equal(1, potato.MaxObjectsPerFrame);
        Assert.Equal(1, potato.MaxChunksPerFrame);
        Assert.Equal(0.5, potato.GenerationSpeedMultiplier);
        Assert.Equal(SeamlessStreamingBudget.MinLodDetailScale, potato.LodDetailScale);
        Assert.Equal(16384, potato.MaxTrianglesPerFrame);
        Assert.Equal(32L * 1024L * 1024L / 64L, potato.MaxMemoryBytesPerFrame);

        SeamlessStreamingBudget ultra = QualityRenderPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false).ToStreamingBudget();
        Assert.Equal(32, ultra.MaxObjectsPerFrame);
        Assert.Equal(32, ultra.MaxChunksPerFrame);
        Assert.Equal(2.0, ultra.GenerationSpeedMultiplier);
        Assert.Equal(2.0, ultra.LodDetailScale);
        Assert.Equal(2_097_152, ultra.MaxTrianglesPerFrame);
        Assert.Equal(4096L * 1024L * 1024L / 64L, ultra.MaxMemoryBytesPerFrame);
    }

    [Theory]
    [InlineData(100, 0.9965)]
    [InlineData(800, 0.972)]
    [InlineData(2000, 0.93)]
    public void StarPresence_MatchesCalibration(int starCount, double expected)
        => Assert.Equal(expected, QualityRenderPlan.StarPresence(starCount), 6);

    [Fact]
    public void StarPresence_ClampsOutOfRangeInput()
    {
        Assert.Equal(0.93, QualityRenderPlan.StarPresence(100_000), 6);
        Assert.Equal(0.9965, QualityRenderPlan.StarPresence(-5), 6);

        WorldQualitySettings settings = WorldQualityPresets.Get(WorldQualityPreset.HighSchool).Values.Clone();
        settings.StarCount = 999_999;
        settings.Normalize();
        Assert.Equal(WorldQualitySettings.MaxStarCount, QualityRenderPlan.From(settings, lowSpec: false).StarCount);
    }

    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(1, 0.5)]
    [InlineData(2, 1.0)]
    [InlineData(3, 1.4)]
    public void DustAmount_MatchesTable(int dustDensity, double expected)
        => Assert.Equal(expected, QualityRenderPlan.DustAmount(dustDensity));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void NebulaOctaves_MatchesTable(int textureDetail, int expected)
        => Assert.Equal(expected, QualityRenderPlan.NebulaOctaves(textureDetail));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    public void CloudOctaves_MatchesTable(int atmosphereQuality, int expected)
        => Assert.Equal(expected, QualityRenderPlan.CloudOctaves(atmosphereQuality));

    [Theory]
    [InlineData(0, 0, 0.0f)]
    [InlineData(1, 1, 250.0f)]
    [InlineData(2, 2, 600.0f)]
    [InlineData(3, 4, 1500.0f)]
    public void ShadowTable_MatchesSettings(int shadows, int splits, float maxDistance)
    {
        Assert.Equal(splits, QualityRenderPlan.ShadowSplits(shadows));
        Assert.Equal(maxDistance, QualityRenderPlan.ShadowMaxDistance(shadows));
    }

    [Fact]
    public void PlanetSpheres_GrowWithDetailAndLod()
    {
        for (int lod = 0; lod < 3; lod++)
        {
            (int previousSegments, int previousRings) = QualityRenderPlan.PlanetSphere(0, lod);
            for (int detail = 1; detail <= WorldQualitySettings.MaxObjectDetail; detail++)
            {
                (int segments, int rings) = QualityRenderPlan.PlanetSphere(detail, lod);
                Assert.True(segments > previousSegments);
                Assert.True(rings > previousRings);
                previousSegments = segments;
                previousRings = rings;
            }
        }

        (int nearSegments, _) = QualityRenderPlan.PlanetSphere(3, 2);
        (int farSegments, _) = QualityRenderPlan.PlanetSphere(3, 0);
        Assert.True(nearSegments > farSegments);
    }

    [Fact]
    public void AtmosphereSphere_GrowsWithQuality()
    {
        (int previousSegments, int previousRings) = QualityRenderPlan.AtmosphereSphere(0);
        for (int quality = 1; quality <= WorldQualitySettings.MaxAtmosphereQuality; quality++)
        {
            (int segments, int rings) = QualityRenderPlan.AtmosphereSphere(quality);
            Assert.True(segments > previousSegments);
            Assert.True(rings > previousRings);
            previousSegments = segments;
            previousRings = rings;
        }
    }

    [Fact]
    public void From_DoesNotMutateSettingsAndIsDeterministic()
    {
        WorldQualitySettings settings = WorldQualityPresets.Get(WorldQualityPreset.SteamDeck).Values.Clone();
        WorldQualitySettings before = settings.Clone();

        SeamlessRenderSettings first = QualityRenderPlan.From(settings, lowSpec: false);
        SeamlessRenderSettings second = QualityRenderPlan.From(settings, lowSpec: false);

        Assert.Equal(first, second);
        Assert.True(WorldQualityPresets.Matches(before, settings));
        Assert.Equal(before.Preset, settings.Preset);
        Assert.Equal(before.RenderScale, settings.RenderScale);
        Assert.Equal(before.StarCount, settings.StarCount);
    }

    [Fact]
    public void ManualSettingsOverridePresetValues()
    {
        WorldQualitySettings settings = WorldQualityPresets.Get(WorldQualityPreset.HighSchool).Values.Clone();
        settings.Preset = WorldQualityPreset.Auto;
        settings.StarCount = 2000;
        settings.Shadows = 0;
        settings.RenderScale = 60;
        settings.FpsLimit = 45;
        settings.MaxActiveObjects = 16;

        SeamlessRenderSettings plan = QualityRenderPlan.From(settings, lowSpec: false);

        Assert.Equal(2000, plan.StarCount);
        Assert.Equal(0, plan.Shadows);
        Assert.Equal(60, plan.RenderScalePercent);
        Assert.Equal(45, plan.FpsLimit);
        Assert.Equal(5, plan.MaxActiveBodies);
        // Ручные значения при Auto сохраняются, пресет — авто-выбор платформы.
        Assert.Equal(WorldQualityPreset.HighSchool, plan.Preset);
    }

    [Fact]
    public void Describe_ContainsPresetAndKeyKnobs()
    {
        string text = QualityRenderPlan.FromPreset(WorldQualityPreset.SteamDeck, lowSpec: false).Describe();

        Assert.Contains("Steam Deck", text, StringComparison.Ordinal);
        Assert.Contains("render 100%", text, StringComparison.Ordinal);
        Assert.Contains("FPS 40", text, StringComparison.Ordinal);
        Assert.Contains("звёзды 1500", text, StringComparison.Ordinal);
        Assert.Contains("энергосбережение", text, StringComparison.Ordinal);
        Assert.DoesNotContain("NaN", text, StringComparison.Ordinal);

        string lowSpec = QualityRenderPlan.FromPreset(WorldQualityPreset.IlyaAnbernic, lowSpec: true).Describe();
        Assert.Contains("(LowSpec)", lowSpec, StringComparison.Ordinal);
        Assert.Contains("без лимита", QualityRenderPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false).Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void LowRamBudget_DisablesNearLod()
    {
        Assert.False(QualityRenderPlan.FromPreset(WorldQualityPreset.PotatoPc, lowSpec: false).BuildNearLod);
        Assert.False(QualityRenderPlan.FromPreset(WorldQualityPreset.Easy, lowSpec: false).BuildNearLod);
        Assert.True(QualityRenderPlan.FromPreset(WorldQualityPreset.Gadalka, lowSpec: false).BuildNearLod);
        Assert.True(QualityRenderPlan.FromPreset(WorldQualityPreset.HighSchool, lowSpec: false).BuildNearLod);
    }

    [Theory]
    [InlineData(WorldQualityPreset.SteamDeck)]
    [InlineData(WorldQualityPreset.DptQuantumPc2)]
    public void PowerSaving_ComesFromPreset(WorldQualityPreset preset)
    {
        bool expected = preset == WorldQualityPreset.SteamDeck;
        Assert.Equal(expected, QualityRenderPlan.FromPreset(preset, lowSpec: false).PowerSaving);
    }

    [Fact]
    public void GenerationBudgets_MatchEffectiveSettings()
    {
        SeamlessRenderSettings gadalka = QualityRenderPlan.FromPreset(WorldQualityPreset.Gadalka, lowSpec: false);
        Assert.Equal(6.0, gadalka.GenerationRatePerSecond, 6);
        Assert.Equal(48.0, gadalka.StreamingBudgetPerTick, 6);
        Assert.Equal(8, gadalka.ChunkBudget);

        SeamlessRenderSettings deck = QualityRenderPlan.FromPreset(WorldQualityPreset.SteamDeck, lowSpec: false);
        Assert.Equal(14 * 1.75, deck.GenerationRatePerSecond, 6);
        Assert.Equal(160 * 1.75, deck.StreamingBudgetPerTick, 6);

        SeamlessRenderSettings ultra = QualityRenderPlan.FromPreset(WorldQualityPreset.DptQuantumPc2, lowSpec: false);
        Assert.Equal(64.0, ultra.GenerationRatePerSecond, 6);
        Assert.Equal(512.0, ultra.StreamingBudgetPerTick, 6);
    }
}