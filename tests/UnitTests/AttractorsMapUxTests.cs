using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты интеграции Аттракторов в UX карты: фильтр слоя, карточка, креатив, координаты.</summary>
public sealed class AttractorsMapUxTests
{
    private const ulong Seed = 0x51A7UL;

    private static AttractorSaveState ProgressedState(int level = 10)
    {
        var state = new AttractorSaveState { WorldSeed = Seed };
        state.SetArchitectProgress(new ArchitectProgress
        {
            DevelopmentLevel = level,
            HasArchitectLicense = true,
            ResearchPoints = 100000,
        });
        return state;
    }

    [Fact]
    public void Filter_Attractors_IsAvailableButOffByDefault()
    {
        Assert.Equal(13, MapUxFilters.Catalog.Count);
        Assert.False(MapUxFilters.IsEnabled(MapUxFilters.Default, MapUxFilter.Attractors));
        Assert.Equal(7, MapUxFilters.CountEnabled(MapUxFilters.Default));
        Assert.True(MapUxFilters.HasData(MapUxFilter.Attractors));
        Assert.Equal(MapUxFilters.AttractorsInfo, MapUxFilters.Find(MapUxFilter.Attractors));
        Assert.Equal("аттракторы", MapUxFilters.AttractorsInfo.Title);
        Assert.True(MapUxFilters.AttractorsInfo.HasData);
        Assert.Contains("−1…−256", MapUxFilters.AttractorsInfo.Note);
        Assert.Contains("ХАРДКОР", MapUxFilters.AttractorsInfo.Note);
        Assert.Null(MapUxFilters.Find(MapUxFilter.None));
    }

    [Fact]
    public void Filter_Attractors_ToggleAndSanitize()
    {
        MapUxFilter on = MapUxFilters.Toggle(MapUxFilters.Default, MapUxFilter.Attractors);
        Assert.True(MapUxFilters.IsEnabled(on, MapUxFilter.Attractors));
        Assert.Equal(8, MapUxFilters.CountEnabled(on));
        Assert.Equal(on, MapUxFilters.Sanitize(on));
        MapUxFilter off = MapUxFilters.Toggle(on, MapUxFilter.Attractors);
        Assert.False(MapUxFilters.IsEnabled(off, MapUxFilter.Attractors));
        Assert.Equal(MapUxFilters.Default, off);
        Assert.True(MapUxFilters.HasData(MapUxFilter.Attractors | MapUxFilter.Routes));
        Assert.False(MapUxFilters.HasData(MapUxFilter.None));
        Assert.Equal(MapUxFilter.Attractors, MapUxFilters.Sanitize(MapUxFilter.Attractors) & MapUxFilter.Attractors);
    }

    [Fact]
    public void Filter_Attractors_DoesNotAffectNavigatorLayers()
    {
        MapUxFilter withAttractors = MapUxFilters.Default | MapUxFilter.Attractors;
        Assert.Equal(MapUxFilters.ToLayers(MapUxFilters.Default), MapUxFilters.ToLayers(withAttractors));
        Assert.Equal(UniverseMapLayer.Universe | UniverseMapLayer.Clusters | UniverseMapLayer.LocalGroups
            | UniverseMapLayer.Galaxies | UniverseMapLayer.Stars, MapUxFilters.ToLayers(withAttractors));
    }

    [Fact]
    public void Preferences_KeepAttractorsFilter_RoundTrip()
    {
        var preferences = new MapUxPreferences
        {
            WorldSeed = Seed,
            Filters = MapUxFilters.Default | MapUxFilter.Attractors,
        };
        MapUxPreferences normalized = preferences.Normalize(null, out MapUxPreferencesReport report);
        Assert.False(report.FiltersSanitized);
        Assert.True(MapUxFilters.IsEnabled(normalized.Filters, MapUxFilter.Attractors));
        MapUxPreferences restored = MapUxPreferences.FromJson(preferences.ToJson()).Normalize(null, out _);
        Assert.True(MapUxFilters.IsEnabled(restored.Filters, MapUxFilter.Attractors));
    }

    [Fact]
    public void Card_Denied_ShowsHardcoreGateAndAnomalies()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -100);
        var card = AttractorCardBuilder.Build(node, new AttractorSaveState { WorldSeed = Seed });
        Assert.Equal(node.Name, card.Title);
        Assert.Contains("индекс -100", card.Subtitle);
        Assert.Contains("инвертированная галактика", card.Subtitle);
        Assert.Contains("АТТРАКТОРЫ", card.Breadcrumb);
        Assert.True(card.IsKnown);
        Assert.Contains(card.Sections, s => s.Title == "АТТРАКТОР");
        Assert.Contains(card.Sections, s => s.Title == "АНОМАЛИИ");
        Assert.Contains(card.Sections, s => s.Title == "ДОСТУП");
        Assert.Contains(card.Sections, s => s.Title == "РЕКОРДЫ");
        Assert.Contains(card.Sections, s => s.Title == "НАГРАДЫ");
        Assert.DoesNotContain(card.Sections, s => s.Title == "КРЕАТИВ-ХАОС");

        MapUxCardSection gate = card.Sections.Single(s => s.Title == "ДОСТУП");
        Assert.Contains(gate.Lines, l => l.Label == "допуск" && l.Value.StartsWith("ОТКАЗ", StringComparison.Ordinal));
        Assert.Contains(gate.Lines, l => l.Label == "требуется" && l.Value.Contains("Архитектор"));
        Assert.Contains(gate.Lines, l => l.Label == "маршрут" && l.Value.Contains("ОТКАЗ"));

        MapUxCardSection obj = card.Sections.Single(s => s.Title == "АТТРАКТОР");
        Assert.Contains(obj.Lines, l => l.Label == "индекс" && l.Value == "-100");
        Assert.Contains(obj.Lines, l => l.Label == "опасность" && l.Value.Contains("/10"));
        Assert.Contains(obj.Lines, l => l.Label == "режим" && l.Value.Contains("ХАРДКОР · уровень Архитектора"));
        Assert.Contains(obj.Lines, l => l.Label == "режим" && l.Value.Contains("ВХОД ЗАКРЫТ"));
        Assert.Contains(obj.Lines, l => l.Label == "статус" && l.Value == "не исследовано");
    }

    [Fact]
    public void Card_Allowed_ShowsAdmissionAndRequirement()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -256);
        AttractorSaveState state = ProgressedState();
        var card = AttractorCardBuilder.Build(node, state);
        MapUxCardSection gate = card.Sections.Single(s => s.Title == "ДОСТУП");
        Assert.Contains(gate.Lines, l => l.Label == "допуск" && l.Value == "разрешён");
        Assert.Contains(gate.Lines, l => l.Label == "допуск" && l.Tone == MapUxCardTone.Good);
        Assert.Contains(gate.Lines, l => l.Label == "требуется" && l.Value.StartsWith("ур. 10", StringComparison.Ordinal));
        Assert.Contains(gate.Lines, l => l.Label == "вход" && l.Value.Contains("2660"));
        MapUxCardSection obj = card.Sections.Single(s => s.Title == "АТТРАКТОР");
        Assert.Contains(obj.Lines, l => l.Label == "режим" && l.Value == "ХАРДКОР · уровень Архитектора");
    }

    [Fact]
    public void Card_Creative_ShowsChaosAndBypassedGate()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -42);
        var card = AttractorCardBuilder.Build(node, new AttractorSaveState { WorldSeed = Seed }, creativeMode: true);
        Assert.Contains(card.Sections, s => s.Title == "КРЕАТИВ-ХАОС");
        MapUxCardSection chaos = card.Sections.Single(s => s.Title == "КРЕАТИВ-ХАОС");
        Assert.Contains(chaos.Lines, l => l.Label == "безопасность" && l.Value.Contains("сейв в порядке"));
        Assert.Contains(chaos.Lines, l => l.Label == "безопасность" && l.Value.Contains("рекорды и ачивки отключены"));
        MapUxCardSection gate = card.Sections.Single(s => s.Title == "ДОСТУП");
        Assert.Contains(gate.Lines, l => l.Label == "допуск" && l.Value == "разрешён (креатив)");
        Assert.Contains(gate.Lines, l => l.Label == "хаос" && l.Value.Contains("КРЕАТИВ"));
        MapUxCardSection obj = card.Sections.Single(s => s.Title == "АТТРАКТОР");
        Assert.Contains(obj.Lines, l => l.Label == "режим" && l.Value.Contains("КРЕАТИВ"));
        Assert.All(chaos.Lines, l => Assert.False(string.IsNullOrWhiteSpace(l.Value)));
    }

    [Fact]
    public void Card_WithRecord_ShowsRecordsAndVisitedStatus()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -10);
        AttractorSaveState state = ProgressedState();
        state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -10,
            ElapsedSeconds = 42.5,
            Deaths = 0,
            DepthReached = -10,
            LootCredits = 777,
            IsCompleted = true,
        });
        var card = AttractorCardBuilder.Build(node, state);
        MapUxCardSection records = card.Sections.Single(s => s.Title == "РЕКОРДЫ");
        Assert.Contains(records.Lines, l => l.Label == "лучшее время" && l.Value.Contains("42.5"));
        Assert.Contains(records.Lines, l => l.Label == "без смертей" && l.Value.Contains("42.5"));
        Assert.Contains(records.Lines, l => l.Label == "глубина" && l.Value.Contains("-10"));
        Assert.Contains(records.Lines, l => l.Label == "лут" && l.Value.Contains("777"));
        MapUxCardSection obj = card.Sections.Single(s => s.Title == "АТТРАКТОР");
        Assert.Contains(obj.Lines, l => l.Label == "статус" && l.Value.Contains("посещён"));
    }

    [Fact]
    public void Card_EmptyRecords_ShowPlaceholder()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -2);
        var card = AttractorCardBuilder.Build(node, new AttractorSaveState { WorldSeed = Seed });
        MapUxCardSection records = card.Sections.Single(s => s.Title == "РЕКОРДЫ");
        Assert.Contains(records.Lines, l => l.Label == "рекорд" && l.Value.Contains("нет"));
        Assert.Contains(records.Lines, l => l.Label == "без смертей" && l.Value == "нет");
    }

    [Fact]
    public void Card_DangerBands_MapToMapUxDanger()
    {
        Assert.Equal(MapUxDangerLevel.Low, AttractorCardBuilder.MapDanger(AttractorDangerBand.Unstable));
        Assert.Equal(MapUxDangerLevel.Moderate, AttractorCardBuilder.MapDanger(AttractorDangerBand.Perilous));
        Assert.Equal(MapUxDangerLevel.High, AttractorCardBuilder.MapDanger(AttractorDangerBand.Lethal));
        Assert.Equal(MapUxDangerLevel.Extreme, AttractorCardBuilder.MapDanger(AttractorDangerBand.Abyssal));
        Assert.Equal(MapUxDangerLevel.Extreme, AttractorCardBuilder.MapDanger(AttractorDangerBand.Singular));
    }

    [Fact]
    public void Card_AnomaliesSection_ListsTitlesAndRewards()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -128);
        var card = AttractorCardBuilder.Build(node, ProgressedState());
        MapUxCardSection anomalies = card.Sections.Single(s => s.Title == "АНОМАЛИИ");
        Assert.Contains(anomalies.Lines, l => l.Label == "аномалий" && l.Value == node.Anomalies.Count.ToString());
        Assert.Contains(anomalies.Lines, l => l.Label == "лут" && l.Value.Contains("кр."));
        MapUxCardSection rewards = card.Sections.Single(s => s.Title == "НАГРАДЫ");
        Assert.Contains(rewards.Lines, l => l.Label == "твист");
        Assert.Contains(rewards.Lines, l => l.Label == "лут");
    }

    [Fact]
    public void Card_ThrowsOnNullArguments()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -1);
        var state = new AttractorSaveState { WorldSeed = Seed };
        Assert.Throws<ArgumentNullException>(() => AttractorCardBuilder.Build(null!, state));
        Assert.Throws<ArgumentNullException>(() => AttractorCardBuilder.Build(node, null!));
        Assert.Throws<ArgumentNullException>(() => AttractorCardBuilder.Build(node, null!, state));
    }

    [Fact]
    public void CreativeChaos_VariesOverStepsAndNodes()
    {
        var titles = new HashSet<string>();
        var effects = new HashSet<string>();
        for (int step = 0; step < 24; step++)
        {
            CreativeChaosSample sample = AttractorCreativeChaos.Sample(Seed, -7, step);
            titles.Add(sample.Title);
            effects.Add(sample.Effect);
            Assert.True(sample.IsSafeForSaves);
        }

        Assert.True(titles.Count >= 3);
        Assert.True(effects.Count >= 2);
    }

    [Fact]
    public void Layer_Coordinates_AreFiniteDeterministicAndMostlyDistinct()
    {
        AttractorNode[] nodes = AttractorGenerator.GenerateAll(Seed);
        foreach (AttractorNode node in nodes)
        {
            Assert.True(double.IsFinite(node.X));
            Assert.True(double.IsFinite(node.Y));
            Assert.True(double.IsFinite(node.Z));
            int ring = (node.Index.Ordinal - 1) / 16;
            Assert.Equal((char)('A' + ring), node.Sector[0]);
        }

        Assert.Equal(256, nodes.Select(n => (n.X, n.Z)).Distinct().Count());
        AttractorNode[] again = AttractorGenerator.GenerateAll(Seed);
        Assert.Equal(nodes.Select(n => (n.X, n.Y, n.Z)), again.Select(n => (n.X, n.Y, n.Z)));
    }

    [Fact]
    public void NormalUniverseMap_RemainsSeparateFromAttractors()
    {
        var map = new UniverseMap(Seed);
        Assert.Equal(UniverseMapConfig.GalaxyCount, AttractorIndex.Count);
        for (int i = 0; i < 4; i++)
        {
            UniverseNode? galaxy = map.GetGalaxy(i);
            Assert.NotNull(galaxy);
            Assert.False(AttractorIndex.TryParse(galaxy!.Id, out _));
        }

        Assert.Null(map.GetNode("attractor:-1"));
        AttractorNode node = AttractorGenerator.Generate(Seed, -1);
        Assert.False(UniverseNodeId.TryParse(node.Id, out _));
    }

    [Fact]
    public void FullFlow_StateToCard_ShowsUnlockedOptionalAchievementDoesNotAffectPlatinum()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -256);
        AttractorSaveState state = ProgressedState();
        AttractorRunSubmitResult submit = state.SubmitRun(new AttractorRunResult
        {
            SignedIndex = -256,
            ElapsedSeconds = 100.0,
            Deaths = 0,
            DepthReached = -256,
            LootCredits = 6000,
            AnomaliesCleared = 5,
            IsCompleted = true,
        });
        Assert.True(submit.Outcome.Accepted);
        Assert.Contains("attr_depth_256", submit.NewlyUnlockedAchievements);
        Assert.Contains("attr_depth_100", submit.NewlyUnlockedAchievements);
        Assert.Contains("attr_loot_5000", submit.NewlyUnlockedAchievements);
        var card = AttractorCardBuilder.Build(node, state);
        Assert.Contains(card.Sections.Single(s => s.Title == "РЕКОРДЫ").Lines, l => l.Label == "лучшее время" && l.Value.Contains("100"));
        Assert.False(PlatinumCompletion.IsComplete(state.UnlockedAchievementIds));
        Assert.True(PlatinumCompletion.IsComplete(AchievementCatalog.All.Select(d => d.Id)));
    }
}
