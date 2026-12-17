using System;
using DarkSpace.Core.CosmicEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Наблюдаемость, последствия, журнал и тексты космических событий: каналы, задержка света,
/// фазы, контракты последствий и форматирование.
/// </summary>
public sealed class CosmicEventObservationTests
{
    [Fact]
    public void SameSystemEvent_IsVisibleFromOrbitAndSky()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova");
        CosmicEventObservation observation = CosmicEventObservation.Build(
            item,
            CosmicEventTestKit.DefaultAddress,
            item.PeakSecond);
        Assert.True(observation.FromOrbit);
        Assert.True(observation.FromSky);
        Assert.True(observation.FromInstruments);
        Assert.True(observation.FromRumors);
        Assert.True(observation.IsDirect);
        Assert.Equal(0.0, observation.DistanceLy, 9);
        Assert.Equal(0L, observation.LightDelaySeconds);
    }

    [Fact]
    public void DistantEvent_IsKnownOnlyByRumors()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event(
            "supernova",
            CosmicEventAddress.System(0, 0, 200, 100, 1000));
        CosmicEventObservation observation = CosmicEventObservation.Build(
            item,
            CosmicEventTestKit.DefaultAddress,
            item.PeakSecond);
        Assert.False(observation.FromOrbit);
        Assert.False(observation.FromSky);
        Assert.False(observation.FromInstruments);
        Assert.True(observation.FromRumors);
        Assert.False(observation.IsDirect);
        Assert.True(observation.DistanceLy > 50_000.0);
    }

    [Fact]
    public void MidRangeEvent_IsSeenByInstrumentsButNotSky()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event(
            "supernova",
            CosmicEventAddress.System(0, 0, 1, 2, 300));
        CosmicEventObservation observation = CosmicEventObservation.Build(
            item,
            CosmicEventTestKit.DefaultAddress,
            item.PeakSecond,
            instrumentRangeLy: 50_000.0,
            skyRangeLy: 2_000.0);
        Assert.False(observation.FromSky);
        Assert.True(observation.FromInstruments);
        Assert.False(observation.FromOrbit);
    }

    [Fact]
    public void RumorsOnlyEvent_HasNoDirectChannels()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova") with
        {
            Observability = CosmicEventObservability.Rumors,
        };
        CosmicEventObservation observation = CosmicEventObservation.Build(
            item,
            CosmicEventTestKit.DefaultAddress,
            item.PeakSecond);
        Assert.False(observation.IsDirect);
        Assert.True(observation.FromRumors);
        Assert.True(observation.HasAnyChannel);
        Assert.Equal(CosmicEventObservability.Rumors, observation.Channels);
    }

    [Fact]
    public void LightDelay_ScalesWithDistance()
    {
        long oneYear = CosmicEventObservation.ComputeLightDelaySeconds(1.0);
        long twoYears = CosmicEventObservation.ComputeLightDelaySeconds(2.0);
        Assert.Equal(31_557_600L, oneYear);
        Assert.Equal(oneYear * 2L, twoYears);
        Assert.Throws<ArgumentOutOfRangeException>(() => CosmicEventObservation.ComputeLightDelaySeconds(-1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CosmicEventObservation.ComputeLightDelaySeconds(double.NaN));
    }

    [Fact]
    public void Observation_PreservesScannerTextsAndAddress()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("black-hole-merger");
        CosmicEventObservation observation = CosmicEventObservation.Build(
            item,
            CosmicEventTestKit.DefaultAddress,
            item.PeakSecond);
        Assert.Equal(item.Id, observation.EventId);
        Assert.Equal(item.TypeId, observation.TypeId);
        Assert.Equal(item.ScannerCode, observation.ScannerCode);
        Assert.Equal(item.ScannerLine, observation.ScannerLine);
        Assert.Contains("Слияние чёрных дыр", observation.Title, StringComparison.Ordinal);
        Assert.Contains("Галактика 1", observation.AddressText, StringComparison.Ordinal);
        Assert.True(observation.Intensity01 > 0.9);
    }

    [Fact]
    public void Observation_RejectsNullArguments()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova");
        Assert.Throws<ArgumentNullException>(() => CosmicEventObservation.Build(null!, CosmicEventTestKit.DefaultAddress, 0L));
        Assert.Throws<ArgumentNullException>(() => CosmicEventObservation.Build(item, null!, 0L));
    }

    [Fact]
    public void PhasesAndIntensity_FollowStartPeakEnd()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova", start: 1_000L, duration: 600L);
        Assert.Equal(CosmicEventPhase.Awaiting, item.PhaseAt(999L));
        Assert.Equal(CosmicEventPhase.BuildUp, item.PhaseAt(1_100L));
        Assert.Equal(CosmicEventPhase.Peak, item.PhaseAt(item.PeakSecond));
        Assert.Equal(CosmicEventPhase.Decay, item.PhaseAt(item.PeakSecond + 300L));
        Assert.Equal(CosmicEventPhase.Aftermath, item.PhaseAt(item.EndSecond));
        Assert.Equal(0.0, item.Intensity01(999L), 9);
        Assert.InRange(item.Intensity01(1_075L), 0.45, 0.55);
        Assert.Equal(1.0, item.Intensity01(item.PeakSecond), 9);
        Assert.Equal(0.0, item.Intensity01(item.EndSecond), 9);
        Assert.Equal(600L, item.DurationSeconds);
        Assert.True(item.IsActiveAt(item.StartSecond));
        Assert.False(item.IsActiveAt(item.EndSecond));
        Assert.True(item.HasEndedAt(item.EndSecond));
    }

    [Fact]
    public void Consequence_BlackHoleMerger_ChangesMassOrbitsAndDanger()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("black-hole-merger");
        CosmicEventConsequence consequence = CosmicEventConsequence.Build(item);
        Assert.True(consequence.Has(CosmicEventConsequenceKind.OrbitShift));
        Assert.True(consequence.Has(CosmicEventConsequenceKind.MassChange));
        Assert.True(consequence.Has(CosmicEventConsequenceKind.DangerZone));
        Assert.True(consequence.MassDeltaSolarMasses > 0.0);
        Assert.InRange(consequence.DangerRadiusAu, 0.0, 100.0);
        Assert.InRange(consequence.OrbitSemiMajorAxisDeltaAu, -10.0, 10.0);
        consequence.Validate();
    }

    [Fact]
    public void Consequence_SocialEvent_FillsEconomyPopulationAndFaction()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("revolt");
        CosmicEventConsequence consequence = CosmicEventConsequence.Build(item);
        Assert.True(consequence.Has(CosmicEventConsequenceKind.PriceShock));
        Assert.True(consequence.Has(CosmicEventConsequenceKind.PopulationChange));
        Assert.True(consequence.Has(CosmicEventConsequenceKind.ReputationShift));
        Assert.True(consequence.BoundaryChanged);
        Assert.InRange(consequence.AffectedCommodityId, 0, CosmicEventConsequence.MaxCommodityIndex);
        Assert.InRange(consequence.AffectedFactionIndex, 0, CosmicEventConsequence.MaxFactionIndex);
        Assert.InRange(consequence.ReputationDelta, -250, 250);
        Assert.InRange(consequence.PopulationDelta, -10_000, 10_000);
        consequence.Validate();
    }

    [Fact]
    public void Consequence_IsDeterministicForSameEvent()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("asteroid-impact", seed: 777UL);
        CosmicEventConsequence first = CosmicEventConsequence.Build(item);
        CosmicEventConsequence second = CosmicEventConsequence.Build(item);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Consequence_UsesOnlyDeclaredKinds()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("gravitational-lens");
        CosmicEventConsequence consequence = CosmicEventConsequence.Build(item);
        Assert.True(consequence.Has(CosmicEventConsequenceKind.SignalLoss));
        Assert.False(consequence.Has(CosmicEventConsequenceKind.OrbitShift));
        Assert.Equal(0.0, consequence.OrbitSemiMajorAxisDeltaAu);
        Assert.Equal(0, consequence.PriceShockPermille);
        Assert.False(consequence.BoundaryChanged);
    }

    [Fact]
    public void Consequence_RejectsEmptyKinds()
    {
        var consequence = new CosmicEventConsequence
        {
            EventId = 1UL,
            Kinds = CosmicEventConsequenceKind.None,
        };
        Assert.Throws<ArgumentException>(() => consequence.Validate());
    }

    [Fact]
    public void Log_DeduplicatesAndKeepsNewestEntries()
    {
        var log = new CosmicEventLog();
        CosmicEventAddress address = CosmicEventTestKit.DefaultAddress;
        var first = new CosmicEventLogEntry(
            1UL,
            "supernova",
            "Сверхновая",
            address,
            100L,
            110L,
            CosmicEventObservability.Instruments,
            4,
            "Тестовая запись");
        Assert.True(log.Add(first));
        Assert.False(log.Add(first));
        Assert.Equal(1, log.Count);
        for (ulong id = 2UL; id <= 200UL; id++)
        {
            Assert.True(log.Add(new CosmicEventLogEntry(
                id,
                "supernova",
                "Сверхновая",
                address,
                (long)id,
                (long)id + 1L,
                CosmicEventObservability.Rumors,
                3,
                "Запись " + id)));
        }

        Assert.Equal(CosmicEventLog.MaxEntries, log.Count);
        Assert.False(log.Contains(1UL));
        Assert.True(log.Contains(200UL));
        Assert.Equal(CosmicEventLog.MaxEntries, log.ToLines().Count);
    }

    [Fact]
    public void Log_RestoreRoundTripsEntries()
    {
        var log = new CosmicEventLog();
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova");
        CosmicEventObservation observation = CosmicEventObservation.Build(
            item,
            CosmicEventTestKit.DefaultAddress,
            item.PeakSecond);
        Assert.True(log.Record(item, observation, item.PeakSecond));
        CosmicEventLogEntry[] entries = log.CaptureEntries();
        var restored = new CosmicEventLog();
        restored.Restore(entries);
        Assert.Equal(log.Count, restored.Count);
        Assert.Equal(entries[0], restored.Entries[0]);
    }

    [Fact]
    public void TextLabels_CoverAllEnumValues()
    {
        foreach (CosmicEventRarity rarity in Enum.GetValues<CosmicEventRarity>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CosmicEventText.RarityLabel(rarity)));
        }

        foreach (CosmicEventCategory category in Enum.GetValues<CosmicEventCategory>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CosmicEventText.CategoryLabel(category)));
        }

        foreach (CosmicEventScale scale in Enum.GetValues<CosmicEventScale>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CosmicEventText.ScaleLabel(scale)));
        }

        foreach (CosmicEventPhase phase in Enum.GetValues<CosmicEventPhase>())
        {
            Assert.False(string.IsNullOrWhiteSpace(CosmicEventText.PhaseLabel(phase)));
        }

        string allChannels = CosmicEventText.ObservabilityLabel(CosmicEventObservability.All);
        Assert.Contains("ОРБИТА", allChannels, StringComparison.Ordinal);
        Assert.Contains("НЕБО", allChannels, StringComparison.Ordinal);
        Assert.Contains("ПРИБОРЫ", allChannels, StringComparison.Ordinal);
        Assert.Contains("СЛУХИ", allChannels, StringComparison.Ordinal);

        string allConsequences = CosmicEventText.ConsequenceLabel(
            CosmicEventConsequenceKind.OrbitShift | CosmicEventConsequenceKind.MassChange
            | CosmicEventConsequenceKind.PriceShock | CosmicEventConsequenceKind.PopulationChange
            | CosmicEventConsequenceKind.ReputationShift | CosmicEventConsequenceKind.Loot
            | CosmicEventConsequenceKind.BoundaryChange | CosmicEventConsequenceKind.DangerZone
            | CosmicEventConsequenceKind.SignalLoss | CosmicEventConsequenceKind.Radiation);
        Assert.Contains("ОРБИТЫ", allConsequences, StringComparison.Ordinal);
        Assert.Contains("РАДИАЦИЯ", allConsequences, StringComparison.Ordinal);
    }

    [Fact]
    public void TextFormatting_IsStableAndInvariant()
    {
        Assert.Equal("0 с", CosmicEventText.FormatDuration(0L));
        Assert.Equal("45 с", CosmicEventText.FormatDuration(45L));
        Assert.Equal("2 мин", CosmicEventText.FormatDuration(90L));
        Assert.Equal("2 ч", CosmicEventText.FormatDuration(7_200L));
        Assert.Equal("2 сут", CosmicEventText.FormatDuration(172_800L));
        Assert.Equal("T+0", CosmicEventText.FormatGameTime(0L));
        Assert.Contains("T+1 ч", CosmicEventText.FormatGameTime(3_600L), StringComparison.Ordinal);
        Assert.Equal("0 св. лет", CosmicEventText.FormatDistance(0.0));
        Assert.Contains("св. лет", CosmicEventText.FormatDistance(42.0), StringComparison.Ordinal);
    }

    [Fact]
    public void ObservationAndNewsLines_ContainAddressAndTitle()
    {
        CosmicEventInstance item = CosmicEventTestKit.Event("supernova");
        CosmicEventObservation observation = CosmicEventObservation.Build(
            item,
            CosmicEventTestKit.DefaultAddress,
            item.PeakSecond);
        string scanner = CosmicEventText.ObservationLine(observation);
        Assert.Contains(item.Title, scanner, StringComparison.Ordinal);
        Assert.Contains(item.ScannerCode, scanner, StringComparison.Ordinal);
        string news = CosmicEventText.NewsLine(observation);
        Assert.Contains(item.Title, news, StringComparison.Ordinal);
        Assert.Contains("Галактика 1", news, StringComparison.Ordinal);
    }
}
