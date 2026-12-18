using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>
/// Автономный детерминированный формантный синтезатор речи в духе SAM/TTSJS:
/// глоттальный источник + шум → четыре форманты → интонация/вибрато → PCM 22050 Гц моно.
/// </summary>
/// <remarks>
/// <para>
/// Синтез не зависит от движка, системного TTS, сети и времени. Один и тот же набор фонем,
/// профиль и сид дают побайтно одинаковый буфер. Случайность (микропросодия, джиттер, шум)
/// берётся только из <see cref="DeterministicRandom"/>.
/// </para>
/// <para>
/// Буфер ограничен <see cref="MaxFrames"/> (30 с) и <see cref="MaxPhonemes"/> фонемами;
/// при превышении хвост фразы отбрасывается, а <see cref="SpeechResult.Truncated"/> становится
/// <see langword="true"/>. Память — один float-массив на канал, без промежуточных буферов на фонему.
/// </para>
/// </remarks>
public static class SpeechSynth
{
    /// <summary>Частота дискретизации синтеза, Гц.</summary>
    public const int SampleRate = 22050;

    /// <summary>Максимум фонем в одной фразе.</summary>
    public const int MaxPhonemes = 512;

    /// <summary>Максимальная длительность фразы, с.</summary>
    public const float MaxDurationSeconds = 30f;

    /// <summary>Максимум кадров PCM на фразу.</summary>
    public const int MaxFrames = 661500;

    private const int ControlBlockSamples = 32;
    private const double TwoPi = Math.PI * 2.0;

    private const float MinSegmentSeconds = 0.012f;
    private const float MaxSegmentSeconds = 4f;

    /// <summary>Синтезирует фразу по запросу (текст/фонемы + профиль + интонация).</summary>
    /// <param name="request">Запрос; не может быть <see langword="null"/>.</param>
    /// <returns>Результат с PCM-буфером и метаданными.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> равен <see langword="null"/>.</exception>
    public static SpeechResult Render(SpeechRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        VoiceProfile voice = (request.Profile ?? VoicePresetCatalog.Neutral).Clone();
        voice.Normalize();

        IReadOnlyList<PhonemeToken> tokens = ResolveTokens(request);
        IntonationMode intonation = request.Intonation == IntonationMode.Auto
            ? DetectIntonation(request.Text)
            : request.Intonation;

        var options = new SpeechOptions
        {
            Seed = request.Seed,
            Intonation = intonation,
            RateOverride = request.RateOverride,
            PitchOverride = request.PitchOverride,
        };

        PcmBuffer audio = SynthesizeCore(tokens, voice, options, out int used, out bool truncated);

        SpeechLanguage language = request.Language;
        if (language == SpeechLanguage.Auto)
        {
            language = !string.IsNullOrWhiteSpace(request.Phonemes)
                ? SpeechLanguage.PhonemeCodes
                : DetectLanguage(request.Text);
        }

        return new SpeechResult(audio, voice.Id, request.Seed, used, truncated, language, intonation);
    }

    /// <summary>Синтезирует готовые фонемные токены.</summary>
    /// <param name="tokens">Токены; пустой список даёт пустой буфер.</param>
    /// <param name="profile">Профиль голоса; нормализуется внутри.</param>
    /// <param name="seed">Сид микропросодии/шума.</param>
    /// <returns>Моно-PCM 22050 Гц.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static PcmBuffer Synthesize(
        IReadOnlyList<PhonemeToken>? tokens,
        VoiceProfile profile,
        ulong seed = 0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        VoiceProfile voice = profile.Clone();
        voice.Normalize();
        var options = new SpeechOptions { Seed = seed, Intonation = IntonationMode.Statement };
        return SynthesizeCore(tokens, voice, options, out _, out _);
    }

    /// <summary>Синтезирует фразу из фонемной строки.</summary>
    /// <param name="phonemeText">Строка фонем (см. <see cref="PhonemeString"/>).</param>
    /// <param name="profile">Профиль голоса.</param>
    /// <param name="seed">Сид.</param>
    public static PcmBuffer Synthesize(string? phonemeText, VoiceProfile profile, ulong seed = 0)
        => Synthesize(PhonemeString.Parse(phonemeText, strict: false).Tokens, profile, seed);

    /// <summary>Определяет язык текста: кириллица — русский, латиница — английский, только цифры — русский.</summary>
    /// <param name="text">Текст.</param>
    public static SpeechLanguage DetectLanguage(string? text)
    {
        if (ContainsCyrillic(text))
        {
            return SpeechLanguage.Russian;
        }

        return ContainsLatinLetter(text) ? SpeechLanguage.English : SpeechLanguage.Russian;
    }

    private static bool ContainsLatinLetter(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        foreach (char c in text)
        {
            if (c is >= 'A' and <= 'Z' or >= 'a' and <= 'z')
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsCyrillic(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        foreach (char c in text)
        {
            if ((c is >= 'А' and <= 'я') || c is 'Ё' or 'ё')
            {
                return true;
            }
        }

        return false;
    }

    private static IntonationMode DetectIntonation(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return IntonationMode.Statement;
        }

        string trimmed = text.TrimEnd();
        if (trimmed.Length == 0)
        {
            return IntonationMode.Statement;
        }

        return trimmed[^1] switch
        {
            '?' => IntonationMode.Question,
            '!' => IntonationMode.Exclamation,
            _ => IntonationMode.Statement,
        };
    }

    private static IReadOnlyList<PhonemeToken> ResolveTokens(SpeechRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Phonemes))
        {
            return PhonemeString.Parse(request.Phonemes, strict: false).Tokens;
        }

        SpeechLanguage language = request.Language;
        if (language == SpeechLanguage.Auto)
        {
            language = DetectLanguage(request.Text);
        }

        string text = TtsNumberText.Expand(request.Text, language);
        return language switch
        {
            SpeechLanguage.Russian => RussianTransliterator.ToTokens(text),
            SpeechLanguage.English => EnglishTextToPhonemes.ToTokens(text),
            _ => Array.Empty<PhonemeToken>(),
        };
    }

    private static PcmBuffer SynthesizeCore(
        IReadOnlyList<PhonemeToken>? tokens,
        VoiceProfile voice,
        SpeechOptions options,
        out int usedTokens,
        out bool truncated)
    {
        usedTokens = 0;
        truncated = false;
        if (tokens is null || tokens.Count == 0)
        {
            return PcmBuffer.Silence(SampleRate, 1, 0);
        }

        float rate = Math.Clamp(options.RateOverride ?? 1f, 0.5f, 2f);
        float speed = Math.Clamp(voice.Speed * rate, 0.3f, 3f);
        List<VoiceSegment> segments = BuildSegments(tokens, voice, speed, out usedTokens, out truncated);
        if (segments.Count == 0)
        {
            return PcmBuffer.Silence(SampleRate, 1, 0);
        }

        int totalFrames = segments[^1].StartSample + segments[^1].LengthSamples;
        ApplyPitchContour(segments, totalFrames, voice, options);

        PcmBuffer buffer = PcmBuffer.Silence(SampleRate, 1, totalFrames);
        RenderSegments(buffer, segments, voice, options);
        PostProcess(buffer, voice, options);
        return buffer;
    }

    private static List<VoiceSegment> BuildSegments(
        IReadOnlyList<PhonemeToken> tokens,
        VoiceProfile voice,
        float speed,
        out int usedTokens,
        out bool truncated)
    {
        int limit = Math.Min(tokens.Count, MaxPhonemes);
        truncated = tokens.Count > MaxPhonemes;
        usedTokens = 0;

        int lastVowel = -1;
        for (int i = 0; i < limit; i++)
        {
            Phoneme? p = tokens[i].Phoneme;
            if (p is not null && p.IsVowel)
            {
                lastVowel = i;
            }
        }

        var segments = new List<VoiceSegment>(limit);
        int cursor = 0;
        for (int i = 0; i < limit; i++)
        {
            PhonemeToken token = tokens[i];
            Phoneme p = token.Phoneme;
            if (p is null)
            {
                continue;
            }

            float stress = token.Stress == 1 ? 1f : token.Stress == 2 ? 0.6f : 0f;
            float seconds = p.BaseDurationSeconds * Math.Clamp(token.LengthFactor, 0.5f, 3f) / speed;
            if (p.IsVowel)
            {
                seconds *= 1f + (0.38f * stress);
                if (i == lastVowel)
                {
                    seconds *= 1.25f;
                }
            }

            if (p.IsPause)
            {
                seconds *= voice.PauseScale;
            }

            seconds = Math.Clamp(seconds, MinSegmentSeconds, MaxSegmentSeconds);
            int length = Math.Max(1, (int)MathF.Round(seconds * SampleRate));
            if (cursor + length > MaxFrames)
            {
                int allowed = MaxFrames - cursor;
                if (allowed <= 0)
                {
                    truncated = true;
                    break;
                }

                length = allowed;
                truncated = true;
            }

            segments.Add(new VoiceSegment
            {
                Phoneme = p,
                StartSample = cursor,
                LengthSamples = length,
                Stress = stress,
                PitchOffset = 0f,
                FinalVowel = i == lastVowel,
            });
            cursor += length;
            usedTokens++;
            if (cursor >= MaxFrames)
            {
                truncated = truncated || i + 1 < limit;
                break;
            }
        }

        return segments;
    }

    private static void ApplyPitchContour(
        List<VoiceSegment> segments,
        int totalFrames,
        VoiceProfile voice,
        SpeechOptions options)
    {
        var rng = new DeterministicRandom(TtsSeeds.Prosody(options.Seed));
        float sing = voice.Sing;
        for (int i = 0; i < segments.Count; i++)
        {
            VoiceSegment segment = segments[i];
            if (segment.Phoneme.IsPause)
            {
                segment.PitchOffset = 0f;
                segments[i] = segment;
                continue;
            }

            double u = totalFrames > 0
                ? (segment.StartSample + (segment.LengthSamples * 0.5)) / (double)totalFrames
                : 0.0;

            double declination = options.Intonation switch
            {
                IntonationMode.Question => (-1.5 * u) + (voice.QuestionRise * SmoothRise(u)),
                IntonationMode.Exclamation => (2.2 * (1.0 - u)) - (voice.ExclamationFall * u * u),
                IntonationMode.Flat => 0.0,
                _ => -2.5 * u,
            };
            declination *= 1.0 - (0.85 * sing);

            float micro = rng.NextFloat(-0.5f, 0.5f) * (1f - (0.5f * sing));
            float offset = (float)declination + (voice.StressBoost * segment.Stress) + micro;
            if (segment.FinalVowel && options.Intonation != IntonationMode.Question)
            {
                offset -= 0.8f;
            }

            segment.PitchOffset = Math.Clamp(offset, -18f, 18f);
            segments[i] = segment;
        }
    }

    private static double SmoothRise(double u)
    {
        double v = Math.Clamp((u - 0.55) / 0.45, 0.0, 1.0);
        return v * v * (3.0 - (2.0 * v));
    }

    private static void RenderSegments(
        PcmBuffer buffer,
        List<VoiceSegment> segments,
        VoiceProfile voice,
        SpeechOptions options)
    {
        var prosodyRng = new DeterministicRandom(TtsSeeds.Prosody(options.Seed));
        double vibratoPhase = prosodyRng.NextDouble() * TwoPi;
        double jitterPhase1 = prosodyRng.NextDouble() * TwoPi;
        double jitterPhase2 = prosodyRng.NextDouble() * TwoPi;

        var noise = new NoiseGenerator(TtsSeeds.Noise(options.Seed, 0), SampleRate);

        var formant1 = default(Svf);
        var formant2 = default(Svf);
        var formant3 = default(Svf);
        var formant4 = default(Svf);
        var nasal = default(Svf);
        var noiseBand = default(Svf);

        double curF1 = 500.0;
        double curF2 = 1500.0;
        double curF3 = 2500.0;
        double curF4 = 3400.0;
        double smooth = 1.0 - Math.Exp(-1.0 / (0.018 * SampleRate));

        double mouthScale = 0.72 + (0.56 * voice.Mouth);
        float mouthWeight = (float)(0.72 + (0.56 * voice.Mouth));
        double throatScale = 1.08 - (0.24 * voice.Throat);
        double formantScale = voice.FormantScale;
        double pitchBase = Math.Clamp(options.PitchOverride ?? voice.BasePitchHz, 50f, 600f)
            * Math.Pow(2.0, voice.PitchSemitones / 12.0);
        double vibratoRate = voice.VibratoRateHz;
        float vibrato = voice.Vibrato;
        float roughness = voice.Roughness;
        float breath = voice.Breathiness;
        float growl = voice.Growl;
        float nasality = voice.Nasality;
        float sibilance = voice.Sibilance;
        float sing = voice.Sing;

        double a1 = 0.0, a2 = 0.0, a3 = 0.0, k1 = 0.1;
        double b1 = 0.0, b2 = 0.0, b3 = 0.0, k2 = 0.1;
        double c1 = 0.0, c2 = 0.0, c3 = 0.0, k3 = 0.1;
        double d1 = 0.0, d2 = 0.0, d3 = 0.0, k4 = 0.1;
        double n1 = 0.0, n2 = 0.0, n3 = 0.0;
        double m1 = 0.0, m2 = 0.0, m3 = 0.0;
        const double NoiseK = 0.5;
        const double NasalK = 0.35;
        double nasalCenter = Math.Clamp(260.0 * throatScale, 180.0, 400.0);

        double phase = 0.0;
        double subPhase = 0.0;

        foreach (VoiceSegment segment in segments)
        {
            Phoneme p = segment.Phoneme;
            if (p.IsPause)
            {
                continue;
            }

            double targetF1 = Math.Clamp(p.F1 * throatScale * formantScale, 180.0, 1200.0);
            double targetF2 = Math.Clamp(p.F2 * throatScale * mouthScale * formantScale, 500.0, 3500.0);
            double targetF3 = Math.Clamp(p.F3 * mouthScale * formantScale, 1200.0, 4500.0);
            double targetF4 = Math.Clamp(p.F4 * mouthScale * formantScale, 2500.0, 5500.0);
            double noiseCenter = p.NoiseCenterHz > 0f
                ? p.NoiseCenterHz * (0.9 + (0.2 * voice.Mouth))
                : 2000.0;
            noiseCenter = Math.Clamp(noiseCenter, 300.0, 9000.0);

            FormantWeights(p.Kind, out float w1, out float w2, out float w3, out float w4);

            for (int j = 0; j < segment.LengthSamples; j++)
            {
                int index = segment.StartSample + j;
                if (index >= buffer.Frames)
                {
                    break;
                }

                float u = (j + 0.5f) / segment.LengthSamples;

                curF1 += (targetF1 - curF1) * smooth;
                curF2 += (targetF2 - curF2) * smooth;
                curF3 += (targetF3 - curF3) * smooth;
                curF4 += (targetF4 - curF4) * smooth;

                if (j == 0 || (index & (ControlBlockSamples - 1)) == 0)
                {
                    k1 = Math.Clamp(p.B1 / curF1, 0.03, 0.9);
                    k2 = Math.Clamp(p.B2 / curF2, 0.03, 0.9);
                    k3 = Math.Clamp(p.B3 / curF3, 0.03, 0.9);
                    k4 = 0.12;
                    Svf.Prepare(Svf.G(SampleRate, curF1), k1, out a1, out a2, out a3);
                    Svf.Prepare(Svf.G(SampleRate, curF2), k2, out b1, out b2, out b3);
                    Svf.Prepare(Svf.G(SampleRate, curF3), k3, out c1, out c2, out c3);
                    Svf.Prepare(Svf.G(SampleRate, curF4), k4, out d1, out d2, out d3);
                    Svf.Prepare(Svf.G(SampleRate, noiseCenter), NoiseK, out n1, out n2, out n3);
                    Svf.Prepare(Svf.G(SampleRate, nasalCenter), NasalK, out m1, out m2, out m3);
                }

                double t = index / (double)SampleRate;
                double vibratoSemitones = vibrato > 0f
                    ? (0.18 + (1.5 * sing)) * vibrato * Math.Sin((TwoPi * vibratoRate * t) + vibratoPhase)
                    : 0.0;
                double jitterSemitones = roughness * (
                    (0.008 * Math.Sin((TwoPi * 3.7 * t) + jitterPhase1))
                    + (0.005 * Math.Sin((TwoPi * 7.9 * t) + jitterPhase2)));

                double shift = (segment.PitchOffset + vibratoSemitones + jitterSemitones) / 12.0;
                double f0 = pitchBase * Math.Pow(2.0, shift);
                f0 = Math.Clamp(f0, 40.0, 1000.0);
                double dt = f0 / SampleRate;
                phase += dt;
                phase -= Math.Floor(phase);

                float saw = Oscillators.Saw(phase, dt);
                float source = saw;
                if (growl > 0f)
                {
                    subPhase += (f0 * 0.5) / SampleRate;
                    subPhase -= Math.Floor(subPhase);
                    float sub = Oscillators.Sine(subPhase);
                    source = ((1f - growl) * saw) + (growl * ((0.55f * saw) + (0.55f * sub)));
                    source = MathF.Tanh(source * (1f + growl));
                }

                float white = noise.NextWhite();
                float voiceInput = (source * (1f - (breath * 0.85f))) + (white * breath * 0.6f);

                formant1.ProcessPrecomputed(voiceInput, a1, a2, a3, k1, out _, out float bp1, out _);
                formant2.ProcessPrecomputed(voiceInput, b1, b2, b3, k2, out _, out float bp2, out _);
                formant3.ProcessPrecomputed(voiceInput, c1, c2, c3, k3, out _, out float bp3, out _);
                formant4.ProcessPrecomputed(voiceInput, d1, d2, d3, k4, out _, out float bp4, out _);

                float formantOut = ((bp1 * (float)k1) * w1)
                    + (mouthWeight * (((bp2 * (float)k2) * w2)
                        + ((bp3 * (float)k3) * w3)
                        + ((bp4 * (float)k4) * w4)));

                if (nasality > 0f)
                {
                    nasal.ProcessPrecomputed(voiceInput, m1, m2, m3, NasalK, out _, out float bpNasal, out _);
                    formantOut += bpNasal * (float)NasalK * 0.5f * nasality;
                }

                float voiceEnvelope = VoiceEnvelope(p, u);
                float sample = formantOut * voiceEnvelope;

                float noiseEnvelope = NoiseEnvelope(p, u, segment.LengthSamples);
                if (noiseEnvelope > 0f)
                {
                    noiseBand.ProcessPrecomputed(white, n1, n2, n3, NoiseK, out _, out float bpNoise, out _);
                    float noiseLevel = p.NoiseAmount * (p.Sibilant ? 0.7f + (0.6f * sibilance) : 1f);
                    sample += bpNoise * (float)NoiseK * noiseEnvelope * noiseLevel;
                }

                if (!float.IsFinite(sample))
                {
                    sample = 0f;
                }

                buffer.Left[index] = sample;
            }
        }
    }

    private static void FormantWeights(PhonemeKind kind, out float w1, out float w2, out float w3, out float w4)
    {
        switch (kind)
        {
            case PhonemeKind.Vowel:
                w1 = 1f;
                w2 = 0.58f;
                w3 = 0.30f;
                w4 = 0.15f;
                break;
            case PhonemeKind.Nasal:
            case PhonemeKind.Liquid:
            case PhonemeKind.Glide:
                w1 = 0.9f;
                w2 = 0.42f;
                w3 = 0.22f;
                w4 = 0.10f;
                break;
            case PhonemeKind.Fricative:
                w1 = 0.5f;
                w2 = 0.3f;
                w3 = 0.18f;
                w4 = 0.08f;
                break;
            default:
                w1 = 0.42f;
                w2 = 0.22f;
                w3 = 0.12f;
                w4 = 0.06f;
                break;
        }
    }

    private static float VoiceEnvelope(Phoneme p, float u)
    {
        switch (p.Kind)
        {
            case PhonemeKind.Vowel:
            case PhonemeKind.Nasal:
            case PhonemeKind.Liquid:
            case PhonemeKind.Glide:
                return Envelopes.Smooth01(u / 0.08f) * Envelopes.Smooth01((1f - u) / 0.22f) * p.Amplitude;
            case PhonemeKind.Fricative:
                return p.Voiced
                    ? 0.35f * Envelopes.Smooth01(u / 0.10f) * Envelopes.Smooth01((1f - u) / 0.20f) * p.Amplitude
                    : 0f;
            case PhonemeKind.Plosive:
                if (!p.Voiced)
                {
                    return 0f;
                }

                return u < p.ClosureFraction ? 0.10f : 0.06f;
            case PhonemeKind.Affricate:
                if (!p.Voiced)
                {
                    return 0f;
                }

                return u < p.ClosureFraction
                    ? 0.08f
                    : 0.18f * Envelopes.Smooth01((1f - u) / 0.3f);
            default:
                return 0f;
        }
    }

    private static float NoiseEnvelope(Phoneme p, float u, int lengthSamples)
    {
        switch (p.Kind)
        {
            case PhonemeKind.Fricative:
                return Envelopes.Smooth01(u / 0.12f) * Envelopes.Smooth01((1f - u) / 0.20f) * p.Amplitude;
            case PhonemeKind.Plosive:
                if (u < p.ClosureFraction)
                {
                    return 0f;
                }

                return BurstEnvelope(u - p.ClosureFraction, lengthSamples);
            case PhonemeKind.Affricate:
                if (u < p.ClosureFraction)
                {
                    return 0f;
                }

                if (u < p.ClosureFraction + p.BurstFraction)
                {
                    return BurstEnvelope(u - p.ClosureFraction, lengthSamples);
                }

                return 0.7f * Envelopes.Smooth01((1f - u) / 0.30f) * p.Amplitude;
            default:
                return 0f;
        }
    }

    private static float BurstEnvelope(float secondsSinceClosure, int lengthSamples)
    {
        float seconds = secondsSinceClosure * lengthSamples / SampleRate;
        return MathF.Exp(-seconds / 0.012f);
    }

    private static void PostProcess(PcmBuffer buffer, VoiceProfile voice, SpeechOptions options)
    {
        if (buffer.Frames == 0)
        {
            return;
        }

        PcmOps.RemoveDc(buffer);
        ApplyEdgeFade(buffer, 0.004f);
        PcmOps.NormalizePeak(buffer, -6f);

        float gainDb = Math.Clamp(voice.GainDb + (options.GainDbOverride ?? 0f), -36f, 12f);
        PcmOps.ApplyGain(buffer, PcmOps.FromDb(gainDb));
        PcmOps.SoftLimitInPlace(buffer, 0.98f);
    }

    private static void ApplyEdgeFade(PcmBuffer buffer, float seconds)
    {
        int fade = Math.Min(buffer.Frames / 2, (int)MathF.Round(seconds * SampleRate));
        if (fade <= 0)
        {
            return;
        }

        for (int i = 0; i < fade; i++)
        {
            float gain = Envelopes.Smooth01(i / (float)fade);
            buffer.Left[i] *= gain;
            buffer.Left[buffer.Frames - 1 - i] *= gain;
        }
    }

    private struct VoiceSegment
    {
        public Phoneme Phoneme;
        public int StartSample;
        public int LengthSamples;
        public float Stress;
        public float PitchOffset;
        public bool FinalVowel;
    }
}