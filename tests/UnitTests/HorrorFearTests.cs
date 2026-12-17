using System;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты страха и рассудка: интенсивность, монотонность, контрмеры, клампы.</summary>
public sealed class HorrorFearTests
{
    [Fact]
    public void Fear_OffOrDisabledIsCalm()
    {
        HorrorFearInput input = new()
        {
            Race = HorrorCatalog.GetById(HorrorCatalog.VoidChildrenId),
            Distance01 = 0.0,
            Darkness01 = 1.0,
            InjuryLevel = 100,
            Stress = 100,
            Config = new HorrorConfig { Intensity = HorrorIntensity.Off },
        };
        Assert.Equal(FearState.Calm, HorrorFearModel.Compose(input));

        HorrorFearInput disabled = new()
        {
            Race = HorrorCatalog.GetById(HorrorCatalog.VoidChildrenId),
            Distance01 = 0.0,
            Darkness01 = 1.0,
            Stress = 100,
            Config = new HorrorConfig { FearEnabled = false },
        };
        Assert.True(HorrorFearModel.Compose(disabled).IsCalm);
    }

    [Fact]
    public void Fear_FullIntensityIsStrongerThanSoft()
    {
        HorrorFearInput soft = Build(HorrorIntensity.Soft, HorrorCatalog.VoidChildrenId);
        HorrorFearInput full = Build(HorrorIntensity.Full, HorrorCatalog.VoidChildrenId);

        FearState softState = HorrorFearModel.Compose(soft);
        FearState fullState = HorrorFearModel.Compose(full);

        Assert.True(fullState.PanicPercent > softState.PanicPercent);
        Assert.True(fullState.PulseBpm >= softState.PulseBpm);
        Assert.True(fullState.AccuracyPenaltyPercent >= softState.AccuracyPenaltyPercent);
        Assert.True(fullState.Hallucinating);
        Assert.False(softState.Hallucinating);
    }

    [Fact]
    public void Fear_CloserAndDarkerIsScarier()
    {
        FearState far = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, distance: 0.9, darkness: 0.5));
        FearState near = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, distance: 0.1, darkness: 0.5));
        Assert.True(near.PanicPercent > far.PanicPercent);

        FearState lightDark = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, distance: 0.1, darkness: 0.0));
        FearState dark = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, distance: 0.1, darkness: 1.0));
        Assert.True(dark.PanicPercent > lightDark.PanicPercent);
    }

    [Fact]
    public void Fear_LightCoverAndRelicReduceFear()
    {
        HorrorFearInput baseInput = Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, distance: 0.4, darkness: 0.5);
        FearState baseline = HorrorFearModel.Compose(baseInput);

        FearState lit = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, 0.4, 0.5, hasLight: true));
        FearState covered = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, 0.4, 0.5, inCover: true));
        FearState relic = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, 0.4, 0.5, relicHeld: true));

        Assert.True(lit.PanicPercent < baseline.PanicPercent);
        Assert.True(covered.PanicPercent < baseline.PanicPercent);
        Assert.True(relic.PanicPercent < baseline.PanicPercent);
    }

    [Fact]
    public void Fear_HigherDreadRaceIsScarier()
    {
        FearState whisper = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.WhisperKinId, 0.3, 0.5));
        FearState voidChild = HorrorFearModel.Compose(Build(HorrorIntensity.Full, HorrorCatalog.VoidChildrenId, 0.3, 0.5));
        Assert.True(voidChild.PanicPercent > whisper.PanicPercent);
        Assert.True(voidChild.PulseBpm >= whisper.PulseBpm);
    }

    [Fact]
    public void Fear_BandsFollowThresholds()
    {
        Assert.Equal(HorrorFearBand.Calm, HorrorFearModel.BandFor(0.0));
        Assert.Equal(HorrorFearBand.Calm, HorrorFearModel.BandFor(14.9));
        Assert.Equal(HorrorFearBand.Unease, HorrorFearModel.BandFor(15.0));
        Assert.Equal(HorrorFearBand.Unease, HorrorFearModel.BandFor(34.9));
        Assert.Equal(HorrorFearBand.Dread, HorrorFearModel.BandFor(35.0));
        Assert.Equal(HorrorFearBand.Dread, HorrorFearModel.BandFor(59.9));
        Assert.Equal(HorrorFearBand.Panic, HorrorFearModel.BandFor(60.0));
        Assert.Equal(HorrorFearBand.Panic, HorrorFearModel.BandFor(79.9));
        Assert.Equal(HorrorFearBand.Hallucination, HorrorFearModel.BandFor(80.0));
        Assert.Equal(HorrorFearBand.Hallucination, HorrorFearModel.BandFor(1000.0));
        Assert.Equal(HorrorFearBand.Calm, HorrorFearModel.BandFor(double.NaN));
        Assert.Equal(HorrorFearBand.Calm, HorrorFearModel.BandFor(-10.0));
    }

    [Fact]
    public void Fear_StateClampsValues()
    {
        var state = new FearState(HorrorFearBand.Panic, 500, 500, 500, true, 500, 500, 500);
        Assert.Equal(200, state.PulseBpm);
        Assert.Equal(100, state.TremorPercent);
        Assert.Equal(100, state.PanicPercent);
        Assert.Equal(100, state.AccuracyPenaltyPercent);
        Assert.Equal(100, state.SpeedPenaltyPercent);
        Assert.Equal(100, state.BreathPenaltyPercent);

        var calm = new FearState((HorrorFearBand)99, -10, -10, -10, false, -10, -10, -10);
        Assert.Equal(HorrorFearBand.Calm, calm.Band);
        Assert.Equal(40, calm.PulseBpm);
        Assert.Equal(0, calm.PanicPercent);
        Assert.True(FearState.Calm.IsCalm);
        Assert.Contains("Calm", FearState.Calm.Describe());
    }

    [Fact]
    public void Fear_HandlesNaNInfinityAndNull()
    {
        HorrorFearInput input = new()
        {
            Race = HorrorCatalog.GetById(HorrorCatalog.SideLurkerId),
            Distance01 = double.NaN,
            Darkness01 = double.PositiveInfinity,
            InjuryLevel = 999,
            Stress = -50,
            Config = HorrorConfig.Default,
        };

        FearState state = HorrorFearModel.Compose(input);
        Assert.InRange(state.PulseBpm, 40, 200);
        Assert.InRange(state.PanicPercent, 0, 100);
        Assert.InRange(state.AccuracyPenaltyPercent, 0, 100);

        FearState negative = HorrorFearModel.Compose(new HorrorFearInput
        {
            Race = null,
            Distance01 = -5.0,
            Darkness01 = -1.0,
            Config = HorrorConfig.Default,
        });
        Assert.True(negative.PanicPercent >= 0);

        Assert.Throws<ArgumentNullException>(() => HorrorFearModel.Compose(null));
    }

    private static HorrorFearInput Build(
        HorrorIntensity intensity,
        string raceId,
        double distance = 0.0,
        double darkness = 1.0,
        bool hasLight = false,
        bool inCover = false,
        bool relicHeld = false)
        => new()
        {
            Race = HorrorCatalog.GetById(raceId),
            Distance01 = distance,
            Darkness01 = darkness,
            HasLight = hasLight,
            InCover = inCover,
            RelicHeld = relicHeld,
            Stress = 50,
            Config = new HorrorConfig { Intensity = intensity },
        };
}