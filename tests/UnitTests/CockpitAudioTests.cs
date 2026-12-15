using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Проверки коротких сигналов кабины до их загрузки в Godot.</summary>
public sealed class CockpitAudioTests
{
    /// <summary>Сигналы повторяемы и не дают скачка амплитуды при старте и остановке.</summary>
    [Theory]
    [InlineData(UiCue.FuelWarning)]
    [InlineData(UiCue.ScannerContact)]
    [InlineData(UiCue.DockingComplete)]
    public void Cue_IsDeterministicAndStartsAndEndsInSilence(UiCue cue)
    {
        PcmBuffer buffer = AudioBank.RenderUi(cue);
        Assert.Equal(0f, buffer.Left[0]);
        Assert.Equal(0f, buffer.Left[^1]);
        Assert.Equal(PcmEncoder.Encode16Le(buffer), PcmEncoder.Encode16Le(AudioBank.RenderUi(cue)));
    }

    /// <summary>Два импульса тревоги разделены паузой, контакт сканера успевает затихнуть до неё.</summary>
    [Fact]
    public void FuelWarning_HasTwoPulsesAndScannerHasOne()
    {
        var warning = AudioBank.RenderUi(UiCue.FuelWarning);
        var contact = AudioBank.RenderUi(UiCue.ScannerContact);
        Assert.True(PeakBetween(warning, 0, 100) > 0.1f);
        Assert.Equal(0f, PeakBetween(warning, 110, 140));
        Assert.True(PeakBetween(warning, 150, 250) > 0.1f);
        Assert.True(contact.Frames <= contact.SampleRate / 10);
    }

    /// <summary>У стыковки слышны и захват механизма, и последующее подтверждение.</summary>
    [Fact]
    public void DockingComplete_HasImpactThenChime()
    {
        var dock = AudioBank.RenderUi(UiCue.DockingComplete);
        Assert.True(PeakBetween(dock, 0, 80) > 0.1f);
        Assert.True(PeakBetween(dock, 180, 310) > 0.05f);
    }

    private static float PeakBetween(PcmBuffer sound, int fromMs, int toMs)
    {
        int start = fromMs * sound.SampleRate / 1000;
        int end = toMs * sound.SampleRate / 1000;
        return sound.Left[start..end].Max(value => Math.Abs(value));
    }
}
