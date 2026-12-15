using DarkSpace.Core.Audio;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты процедурных «голосовых» блипов диалога NPC (тембр по виду NPC, вариант 0..3).</summary>
public sealed class VoiceBlipTests
{
    [Theory]
    [InlineData(VoiceBlipKind.Human)]
    [InlineData(VoiceBlipKind.Cyborg)]
    [InlineData(VoiceBlipKind.Reptilian)]
    [InlineData(VoiceBlipKind.Insectoid)]
    [InlineData(VoiceBlipKind.EnergyBeing)]
    public void RenderVoiceBlip_AllVariantsAreQuietDeterministicMonoBuffers(VoiceBlipKind kind)
    {
        var distinct = new HashSet<string>(StringComparer.Ordinal);
        for (int variant = 0; variant < UiSynth.VoiceVariantCount; variant++)
        {
            PcmBuffer buffer = UiSynth.RenderVoiceBlip(kind, variant);
            Assert.Equal(UiSynth.SampleRate, buffer.SampleRate);
            Assert.Equal(1, buffer.Channels);
            Assert.InRange(buffer.Frames, (int)(0.028f * UiSynth.SampleRate), (int)(0.060f * UiSynth.SampleRate));
            Assert.True(buffer.Rms() > 1e-4f, $"{kind}/{variant}: silent");
            Assert.True(buffer.DcOffset() < 0.02f, $"{kind}/{variant}: DC {buffer.DcOffset()}");
            double peakDb = PcmOps.ToDb(buffer.Peak());
            Assert.InRange(peakDb, -21.2, -20.8);
            for (int i = 0; i < buffer.Frames; i++)
            {
                Assert.True(float.IsFinite(buffer.Left[i]), $"{kind}/{variant}: non-finite sample");
            }

            byte[] first = PcmEncoder.Encode16Le(UiSynth.RenderVoiceBlip(kind, variant));
            byte[] second = PcmEncoder.Encode16Le(AudioBank.RenderVoiceBlip(kind, variant));
            Assert.Equal(first, second);
            distinct.Add(Convert.ToHexString(first));
        }

        Assert.Equal(UiSynth.VoiceVariantCount, distinct.Count);
    }

    [Fact]
    public void RenderVoiceBlip_DifferentKindsHaveDifferentTimbre()
    {
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (VoiceBlipKind kind in Enum.GetValues<VoiceBlipKind>())
        {
            PcmBuffer buffer = AudioBank.RenderVoiceBlip(kind, 0);
            signatures.Add(Convert.ToHexString(PcmEncoder.Encode16Le(buffer)));
        }

        Assert.Equal(Enum.GetValues<VoiceBlipKind>().Length, signatures.Count);
    }

    [Fact]
    public void RenderVoiceBlip_NormalizesNegativeAndLargeVariants()
    {
        byte[] baseline = PcmEncoder.Encode16Le(UiSynth.RenderVoiceBlip(VoiceBlipKind.Human, 1));
        byte[] wrapped = PcmEncoder.Encode16Le(UiSynth.RenderVoiceBlip(VoiceBlipKind.Human, 1 + UiSynth.VoiceVariantCount));
        byte[] negative = PcmEncoder.Encode16Le(UiSynth.RenderVoiceBlip(VoiceBlipKind.Human, 1 - UiSynth.VoiceVariantCount));
        Assert.Equal(baseline, wrapped);
        Assert.Equal(baseline, negative);
        byte[] fallback = PcmEncoder.Encode16Le(UiSynth.RenderVoiceBlip((VoiceBlipKind)99, 0));
        byte[] human = PcmEncoder.Encode16Le(UiSynth.RenderVoiceBlip(VoiceBlipKind.Human, 0));
        Assert.Equal(human, fallback);
    }
}
