using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class TtsSynthTests
{
    private static VoiceProfile Neutral() => VoiceProfile.CreateNeutral();

    private static SpeechResult RenderPhonemes(
        string phonemes,
        VoiceProfile? profile = null,
        ulong seed = 0,
        IntonationMode intonation = IntonationMode.Statement)
    {
        SpeechRequest request = SpeechRequest.FromPhonemes(phonemes, profile, seed);
        request.Intonation = intonation;
        return SpeechSynth.Render(request);
    }

    private static SpeechResult RenderText(
        string text,
        VoiceProfile? profile = null,
        ulong seed = 0)
        => SpeechSynth.Render(SpeechRequest.FromText(text, profile, seed));

    private static float WindowRms(PcmBuffer buffer, int start, int count)
    {
        int safeStart = Math.Clamp(start, 0, buffer.Frames);
        int safeCount = Math.Clamp(count, 0, buffer.Frames - safeStart);
        if (safeCount <= 0)
        {
            return 0f;
        }

        double sum = 0.0;
        for (int i = 0; i < safeCount; i++)
        {
            double value = buffer.Left[safeStart + i];
            sum += value * value;
        }

        return (float)Math.Sqrt(sum / safeCount);
    }

    private static float HighFrequencyEnergy(PcmBuffer buffer, int start, int count)
    {
        int safeStart = Math.Clamp(start, 1, buffer.Frames - 1);
        int end = Math.Min(buffer.Frames, safeStart + Math.Max(1, count));
        double sum = 0.0;
        for (int i = safeStart; i < end; i++)
        {
            double diff = buffer.Left[i] - buffer.Left[i - 1];
            sum += diff * diff;
        }

        return (float)sum;
    }

    private static float EstimateF0(PcmBuffer buffer, int start, int count)
    {
        int safeStart = Math.Clamp(start, 0, buffer.Frames);
        int safeCount = Math.Clamp(count, 0, buffer.Frames - safeStart);
        Assert.True(safeCount > 1000, "Окно слишком короткое для оценки F0.");

        var lowPass = new OnePole();
        float coefficient = OnePole.Coefficient(buffer.SampleRate, 650f);
        var samples = new float[safeCount];
        double mean = 0.0;
        for (int i = 0; i < safeCount; i++)
        {
            samples[i] = lowPass.LowPass(buffer.Left[safeStart + i], coefficient);
            mean += samples[i];
        }

        mean /= safeCount;
        for (int i = 0; i < safeCount; i++)
        {
            samples[i] -= (float)mean;
        }

        int minLag = buffer.SampleRate / 500;
        int maxLag = Math.Min(buffer.SampleRate / 60, safeCount / 2);
        int bestLag = minLag;
        double best = double.NegativeInfinity;
        for (int lag = minLag; lag <= maxLag; lag++)
        {
            double sum = 0.0;
            for (int i = 0; i + lag < safeCount; i++)
            {
                sum += samples[i] * samples[i + lag];
            }

            if (sum > best)
            {
                best = sum;
                bestLag = lag;
            }
        }

        return buffer.SampleRate / (float)bestLag;
    }

    [Fact]
    public void Synthesize_VowelIsNotEmpty()
    {
        PcmBuffer buffer = SpeechSynth.Synthesize("aː", Neutral());
        Assert.True(buffer.Frames > 1000);
        Assert.Equal(22050, buffer.SampleRate);
        Assert.Equal(1, buffer.Channels);
        Assert.True(buffer.Peak() > 0.05f);
        Assert.True(buffer.Rms() > 0.01f);
    }

    [Fact]
    public void Synthesize_EmptyInputIsEmpty()
    {
        Assert.Equal(0, SpeechSynth.Synthesize("", Neutral()).Frames);
        Assert.Equal(0, SpeechSynth.Synthesize(Array.Empty<PhonemeToken>(), Neutral()).Frames);
        SpeechResult result = SpeechSynth.Render(new SpeechRequest());
        Assert.Equal(0, result.Frames);
        Assert.False(result.Truncated);

        PcmBuffer pauses = SpeechSynth.Synthesize("_ _ _", Neutral());
        Assert.True(pauses.Frames > 0);
        Assert.Equal(0f, pauses.Peak());
    }

    [Fact]
    public void Synthesize_DeterministicForSameSeed()
    {
        VoiceProfile profile = VoicePresetCatalog.Find("ship_ai")!;
        PcmBuffer first = SpeechSynth.Synthesize("h ɛ l oʊ", profile, 12345UL);
        PcmBuffer second = SpeechSynth.Synthesize("h ɛ l oʊ", profile, 12345UL);
        Assert.Equal(first.Frames, second.Frames);
        Assert.Equal(first.Left, second.Left);
    }

    [Fact]
    public void Synthesize_DifferentSeedsDiffer()
    {
        VoiceProfile profile = Neutral();
        PcmBuffer first = SpeechSynth.Synthesize("h ɛ l oʊ", profile, 1UL);
        PcmBuffer second = SpeechSynth.Synthesize("h ɛ l oʊ", profile, 2UL);
        Assert.False(first.Left.SequenceEqual(second.Left));
    }

    [Fact]
    public void Synthesize_PitchChangesFundamental()
    {
        var low = Neutral();
        low.BasePitchHz = 100f;
        var high = Neutral();
        high.BasePitchHz = 200f;

        var tokens = new List<PhonemeToken> { new(PhonemeSet.Get("a"), 4f, 1) };
        PcmBuffer lowBuffer = SpeechSynth.Synthesize(tokens, low);
        PcmBuffer highBuffer = SpeechSynth.Synthesize(tokens, high);

        float lowF0 = EstimateF0(lowBuffer, lowBuffer.Frames / 4, lowBuffer.Frames / 2);
        float highF0 = EstimateF0(highBuffer, highBuffer.Frames / 4, highBuffer.Frames / 2);
        Assert.InRange(highF0 / lowF0, 1.6f, 2.4f);
    }

    [Fact]
    public void Synthesize_SpeedChangesDuration()
    {
        var slow = Neutral();
        slow.Speed = 0.5f;
        var fast = Neutral();
        fast.Speed = 1.5f;

        int slowFrames = SpeechSynth.Synthesize("h ɛ l oʊ", slow).Frames;
        int fastFrames = SpeechSynth.Synthesize("h ɛ l oʊ", fast).Frames;
        Assert.True(slowFrames > fastFrames * 2.2f);
    }

    [Fact]
    public void Synthesize_MouthChangesBrightness()
    {
        var dark = Neutral();
        dark.Mouth = 0.2f;
        var bright = Neutral();
        bright.Mouth = 0.9f;

        PcmBuffer darkBuffer = SpeechSynth.Synthesize("iː", dark);
        PcmBuffer brightBuffer = SpeechSynth.Synthesize("iː", bright);
        float darkHigh = HighFrequencyEnergy(darkBuffer, darkBuffer.Frames / 4, darkBuffer.Frames / 2);
        float brightHigh = HighFrequencyEnergy(brightBuffer, brightBuffer.Frames / 4, brightBuffer.Frames / 2);
        Assert.True(brightHigh > darkHigh, $"dark={darkHigh}, bright={brightHigh}");
    }

    [Fact]
    public void Synthesize_VibratoChangesSignal()
    {
        var steady = Neutral();
        var vibrato = Neutral();
        vibrato.Vibrato = 0.6f;
        vibrato.VibratoRateHz = 6f;
        PcmBuffer a = SpeechSynth.Synthesize("aː", steady);
        PcmBuffer b = SpeechSynth.Synthesize("aː", vibrato);
        Assert.False(a.Left.SequenceEqual(b.Left));
    }

    [Fact]
    public void Synthesize_WhisperIsBreathyButAudible()
    {
        var whisper = Neutral();
        whisper.Breathiness = 0.9f;
        PcmBuffer buffer = SpeechSynth.Synthesize("aː", whisper);
        Assert.True(buffer.Rms() > 0.01f);
        PcmBuffer plain = SpeechSynth.Synthesize("aː", Neutral());
        Assert.False(buffer.Left.SequenceEqual(plain.Left));
    }

    [Fact]
    public void Synthesize_PlosiveHasClosureAndBurst()
    {
        PcmBuffer buffer = SpeechSynth.Synthesize("p a", Neutral());
        int closureStart = (int)(0.005f * 22050f);
        int closureCount = (int)(0.030f * 22050f);
        int burstStart = (int)(0.058f * 22050f);
        int burstCount = (int)(0.012f * 22050f);
        float closure = WindowRms(buffer, closureStart, closureCount);
        float burst = WindowRms(buffer, burstStart, burstCount);
        Assert.True(burst > closure * 1.5f);
        Assert.True(burst > 0.01f);
    }

    [Fact]
    public void Synthesize_FricativeContainsHighFrequencyNoise()
    {
        PcmBuffer buffer = SpeechSynth.Synthesize("sː", Neutral());
        int start = buffer.Frames / 4;
        int count = buffer.Frames / 2;
        Assert.True(WindowRms(buffer, start, count) > 0.01f);
        Assert.True(HighFrequencyEnergy(buffer, start, count) > 0.01f);
    }

    [Fact]
    public void Synthesize_StressIncreasesDuration()
    {
        var tokensPlain = new List<PhonemeToken> { new(PhonemeSet.Get("a"), 1f, 0) };
        var tokensStressed = new List<PhonemeToken> { new(PhonemeSet.Get("a"), 1f, 1) };
        int plain = SpeechSynth.Synthesize(tokensPlain, Neutral()).Frames;
        int stressed = SpeechSynth.Synthesize(tokensStressed, Neutral()).Frames;
        Assert.True(stressed > plain * 1.15f);
    }

    [Fact]
    public void Synthesize_QuestionRisesAtEnd()
    {
        var profile = Neutral();
        profile.QuestionRise = 8f;
        PcmBuffer buffer = SpeechSynth.Render(new SpeechRequest
        {
            Phonemes = "ˈaː _ ˈaː",
            Language = SpeechLanguage.PhonemeCodes,
            Profile = profile,
            Intonation = IntonationMode.Question,
        }).Audio;

        int firstStart = (int)(0.05f * 22050f);
        int firstCount = (int)(0.18f * 22050f);
        int lastStart = (int)(0.60f * 22050f);
        int lastCount = (int)(0.18f * 22050f);
        float firstF0 = EstimateF0(buffer, firstStart, firstCount);
        float lastF0 = EstimateF0(buffer, lastStart, lastCount);
        Assert.True(lastF0 > firstF0 * 1.05f, $"first={firstF0}, last={lastF0}");
    }

    [Fact]
    public void Synthesize_ExclamationDiffersFromStatement()
    {
        PcmBuffer statement = SpeechSynth.Synthesize(
            new List<PhonemeToken> { new(PhonemeSet.Get("a"), 3f, 1) },
            Neutral());
        PcmBuffer exclamation = SpeechSynth.Render(new SpeechRequest
        {
            Phonemes = "aː",
            Language = SpeechLanguage.PhonemeCodes,
            Profile = Neutral(),
            Intonation = IntonationMode.Exclamation,
            RateOverride = 0.5f,
        }).Audio;
        Assert.False(statement.Left.SequenceEqual(exclamation.Left));
    }

    [Fact]
    public void Render_TruncatesVeryLongPhrase()
    {
        string longPhrase = string.Join(" ", Enumerable.Repeat("a", 400));
        SpeechResult result = RenderPhonemes(longPhrase);
        Assert.True(result.Truncated);
        Assert.InRange(result.DurationSeconds, 0.0, SpeechSynth.MaxDurationSeconds + 0.05);
        Assert.True(result.PhonemeCount <= SpeechSynth.MaxPhonemes);
    }

    [Fact]
    public void Render_DetectsLanguageAndIntonation()
    {
        SpeechResult english = RenderText("warning?");
        Assert.Equal(SpeechLanguage.English, english.Language);
        Assert.Equal(IntonationMode.Question, english.Intonation);

        SpeechResult russian = RenderText("привет!");
        Assert.Equal(SpeechLanguage.Russian, russian.Language);
        Assert.Equal(IntonationMode.Exclamation, russian.Intonation);

        SpeechResult phonemes = RenderPhonemes("a");
        Assert.Equal(SpeechLanguage.PhonemeCodes, phonemes.Language);
    }

    [Fact]
    public void Render_ResultMetadataMatchesAudio()
    {
        SpeechResult result = RenderText("hello world", VoicePresetCatalog.Find("ship_ai"), 77UL);
        Assert.True(result.Frames > 0);
        Assert.Equal(result.Frames, result.Audio.Frames);
        Assert.Equal(result.Frames / 22050.0, result.DurationSeconds, 6);
        Assert.Equal("ship_ai", result.VoiceId);
        Assert.Equal(77UL, result.Seed);
        Assert.True(result.PhonemeCount > 0);
    }

    [Fact]
    public void Render_EnglishSentenceHasReasonableDuration()
    {
        SpeechResult result = RenderText("Dark space is cold and quiet.");
        Assert.InRange(result.DurationSeconds, 0.5, 6.0);
        Assert.True(result.Audio.Rms() > 0.01f);
    }

    [Fact]
    public void Wav_HasValidHeaderAndSize()
    {
        SpeechResult result = RenderText("hello");
        byte[] wav = result.ToWavBytes();
        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal("fmt ", Encoding.ASCII.GetString(wav, 12, 4));
        Assert.Equal("data", Encoding.ASCII.GetString(wav, 36, 4));
        Assert.Equal(22050, BitConverter.ToInt32(wav, 24));
        Assert.Equal(1, BitConverter.ToInt16(wav, 22));
        Assert.Equal(16, BitConverter.ToInt16(wav, 34));
        int dataSize = BitConverter.ToInt32(wav, 40);
        Assert.Equal(result.Frames * 2, dataSize);
        Assert.Equal(44 + dataSize, wav.Length);

        byte[] empty = SpeechSynth.Render(new SpeechRequest()).ToWavBytes();
        Assert.Equal(44, empty.Length);
        Assert.Equal(0, BitConverter.ToInt32(empty, 40));
    }

    [Fact]
    public void Synthesize_AllSamplesAreFinite()
    {
        SpeechResult result = RenderText("warning: hull breach", VoicePresetCatalog.Find("alien_deep"), 5UL);
        foreach (float sample in result.Audio.Left)
        {
            Assert.True(float.IsFinite(sample));
        }
    }

    [Fact]
    public void Synthesize_NaNProfileFallsBackAndStaysFinite()
    {
        var broken = new VoiceProfile
        {
            BasePitchHz = float.NaN,
            Mouth = float.NaN,
            Throat = float.NaN,
            Speed = float.NaN,
            Vibrato = float.NaN,
            GainDb = float.NaN,
        };
        PcmBuffer buffer = SpeechSynth.Synthesize("aː", broken);
        Assert.True(buffer.Frames > 0);
        foreach (float sample in buffer.Left)
        {
            Assert.True(float.IsFinite(sample));
        }
    }

    [Fact]
    public void Synthesize_AllPhonemeKindsProduceAudio()
    {
        string phrase = "a p s m l j tʃ ts ŋ ʂ ɕ";
        PcmBuffer buffer = SpeechSynth.Synthesize(phrase, Neutral(), 11UL);
        Assert.True(buffer.Frames > 0);
        Assert.True(buffer.Rms() > 0.005f);
        Assert.True(buffer.Peak() <= 1f);
    }

    [Fact]
    public void Synthesize_RateOverrideChangesDuration()
    {
        var request = SpeechRequest.FromPhonemes("h ɛ l oʊ", Neutral(), 0UL);
        request.RateOverride = 0.5f;
        int slow = SpeechSynth.Render(request).Frames;
        request.RateOverride = 1.8f;
        int fast = SpeechSynth.Render(request).Frames;
        Assert.True(slow > fast * 1.5f);
    }

    [Fact]
    public void Synthesize_PitchOverrideChangesFundamental()
    {
        var request = SpeechRequest.FromPhonemes("aː", Neutral(), 0UL);
        request.PitchOverride = 90f;
        PcmBuffer low = SpeechSynth.Render(request).Audio;
        request.PitchOverride = 220f;
        PcmBuffer high = SpeechSynth.Render(request).Audio;
        float lowF0 = EstimateF0(low, low.Frames / 4, low.Frames / 2);
        float highF0 = EstimateF0(high, high.Frames / 4, high.Frames / 2);
        Assert.InRange(highF0 / lowF0, 1.8f, 3.2f);
    }

    [Fact]
    public void Synthesize_GainAffectsPeak()
    {
        var quiet = Neutral();
        quiet.GainDb = -18f;
        var loud = Neutral();
        loud.GainDb = 0f;
        PcmBuffer quietBuffer = SpeechSynth.Synthesize("aː", quiet);
        PcmBuffer loudBuffer = SpeechSynth.Synthesize("aː", loud);
        Assert.True(loudBuffer.Peak() > quietBuffer.Peak() * 2f);
    }
}