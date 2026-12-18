using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Процедурный синтез музыкальных лупов встроенного проигрывателя (22050 Гц, стерео).
/// </summary>
/// <remarks>
/// <para>
/// Каждый трек — 8 тактов 4/4: гармония, бас, арпеджио/пэд и (для хаба/полёта/тревоги) простые
/// ударные. Структура берётся из <see cref="MusicCatalog"/>, вариации — из
/// <see cref="DeterministicRandom"/> по сиду <see cref="AudioSeeds.Music"/>; внешних файлов нет.
/// </para>
/// <para>
/// Рендер рассчитан на фоновый поток (десятки секунд аудио, но 22050 Гц и LowSpec-набор слоёв).
/// Хвосты нот и шум заворачиваются кроссфейдом <see cref="LoopTools.MakeSeamless"/>, поэтому
/// луп бесшовный по кругу.
/// </para>
/// </remarks>
public static class MusicSynth
{
    /// <summary>Частота дискретизации музыкальных лупов, Гц.</summary>
    public const int SampleRate = 22050;

    /// <summary>Число долей в такте (4/4).</summary>
    public const int BeatsPerBar = 4;

    private const double TwoPi = Math.PI * 2.0;
    private const float MinTailSeconds = 2f;

    private enum Voice
    {
        Sine,
        Triangle,
        Saw,
        Square,
    }

    /// <summary>
    /// Рендерит бесшовный луп трека. Одинаковые <paramref name="track"/> и <paramref name="seed"/>
    /// всегда дают побайтно одинаковый PCM.
    /// </summary>
    /// <param name="track">Трек каталога.</param>
    /// <param name="seed">Дополнительный сид (0 — корневой сид каталога).</param>
    /// <returns>Стерео-буфер 22050 Гц с уровнем из <see cref="MusicTrackDefinition"/>.</returns>
    public static PcmBuffer Render(MusicTrackId track, ulong seed = 0)
    {
        MusicTrackDefinition definition = MusicCatalog.Get(track);
        double beatSeconds = 60.0 / Math.Max(40, definition.Bpm);
        int bars = Math.Max(1, definition.Bars);
        int loopFrames = Math.Max(1, (int)Math.Round(bars * BeatsPerBar * beatSeconds * SampleRate));
        int tailFrames = (int)Math.Round(Math.Max(MinTailSeconds, 2.0 * beatSeconds) * SampleRate);
        PcmBuffer raw = PcmBuffer.Silence(SampleRate, 2, loopFrames + tailFrames);
        var rng = new DeterministicRandom(AudioSeeds.Music(definition.Id, seed) ^ definition.StyleSalt);

        switch (definition.Id)
        {
            case MusicTrackId.Hub:
                RenderHub(raw, definition, beatSeconds, bars, rng);
                break;
            case MusicTrackId.Flight:
                RenderFlight(raw, definition, beatSeconds, bars, rng);
                break;
            case MusicTrackId.Alarm:
                RenderAlarm(raw, definition, beatSeconds, bars, rng);
                break;
            default:
                RenderMenu(raw, definition, beatSeconds, bars, rng);
                break;
        }

        PcmBuffer loop = LoopTools.MakeSeamless(raw, loopFrames, Math.Max(1, (int)Math.Round(0.3 * SampleRate)));
        PcmOps.RemoveDcByMean(loop);
        PcmOps.NormalizeRmsWithPeakLimit(loop, definition.TargetRmsDb, definition.PeakCeilingDb);
        return loop;
    }

    // ------------------------------------------------------------------ Настроения

    private static void RenderMenu(
        PcmBuffer buffer,
        MusicTrackDefinition definition,
        double beat,
        int bars,
        DeterministicRandom rng)
    {
        double barSeconds = BeatsPerBar * beat;
        for (int bar = 0; bar < bars; bar++)
        {
            int chord = ProgressionAt(definition, bar);
            double start = bar * barSeconds;
            AddChord(buffer, start, barSeconds * 1.06, definition, chord, 0.052f, 0.55f, 0.95f, 0.35f);
            AddTone(
                buffer,
                start,
                barSeconds * 1.02,
                MidiToHz(definition.RootMidi - 12 + chord),
                0.14f,
                0f,
                Voice.Triangle,
                0.06f,
                0.4f,
                0.7f,
                0.9f);

            int bellNote = definition.RootMidi + 12 + chord + ((bar % 2 == 0) ? 7 : 12);
            float pan = (bar % 2 == 0) ? 0.45f : -0.45f;
            AddBell(buffer, start + (2 * beat), 2.6, MidiToHz(bellNote), 0.06f, pan, rng);
        }

        AddNoiseWash(buffer, 0.0, bars * barSeconds, 0.020f, 520f, 0.4f, rng);
    }

    private static void RenderHub(
        PcmBuffer buffer,
        MusicTrackDefinition definition,
        double beat,
        int bars,
        DeterministicRandom rng)
    {
        double barSeconds = BeatsPerBar * beat;
        int[] walk = { 0, 5, 3, 7 };
        for (int bar = 0; bar < bars; bar++)
        {
            int chord = ProgressionAt(definition, bar);
            double start = bar * barSeconds;
            for (int step = 0; step < BeatsPerBar; step++)
            {
                int midi = definition.RootMidi - 12 + chord + walk[(step + bar) % walk.Length];
                AddTone(
                    buffer,
                    start + (step * beat),
                    beat * 0.74,
                    MidiToHz(midi),
                    0.16f,
                    -0.15f,
                    Voice.Triangle,
                    0.008f,
                    0.12f,
                    0.45f,
                    0.09f);

                AddHat(buffer, start + (step * beat), 0.05f, 0.5f, rng);
            }

            AddKick(buffer, start, 0.55f);
            AddKick(buffer, start + (2 * beat), 0.4f);

            AddChord(buffer, start + (1.5 * beat), beat * 0.55, definition, chord + 12, 0.045f, 0.02f, 0.08f, 0.55f);
            AddChord(buffer, start + (3.5 * beat), beat * 0.5, definition, chord + 12, 0.038f, 0.02f, 0.08f, 0.55f);

            int melody = definition.RootMidi + 12 + chord + ((bar % 2 == 0) ? 7 : 10);
            AddTone(
                buffer,
                start + (2.5 * beat),
                beat * 0.9,
                MidiToHz(melody),
                0.075f,
                0.4f,
                Voice.Sine,
                0.03f,
                0.2f,
                0.55f,
                0.18f,
                0.004,
                5.2);
        }
    }

    private static void RenderFlight(
        PcmBuffer buffer,
        MusicTrackDefinition definition,
        double beat,
        int bars,
        DeterministicRandom rng)
    {
        double barSeconds = BeatsPerBar * beat;
        int[] arpPattern = { 0, 1, 2, 1, 0, 2, 1, 2 };
        for (int bar = 0; bar < bars; bar++)
        {
            int chord = ProgressionAt(definition, bar);
            double start = bar * barSeconds;
            AddChord(buffer, start, barSeconds * 0.98, definition, chord, 0.032f, 0.18f, 0.3f, 0.45f);

            for (int eighth = 0; eighth < 8; eighth++)
            {
                int midi = definition.RootMidi - 12 + chord + ((eighth % 2 == 0) ? 0 : 7);
                AddTone(
                    buffer,
                    start + (eighth * beat * 0.5),
                    beat * 0.42,
                    MidiToHz(midi),
                    0.11f,
                    0f,
                    Voice.Saw,
                    0.006f,
                    0.08f,
                    0.5f,
                    0.06f);
            }

            int[] intervals = ChordIntervals(definition.Minor);
            for (int step = 0; step < 16; step++)
            {
                int note = intervals[arpPattern[step % arpPattern.Length] % intervals.Length] + 12;
                float pan = ((step % 2) == 0) ? -0.55f : 0.55f;
                AddTone(
                    buffer,
                    start + (step * beat * 0.25),
                    beat * 0.2,
                    MidiToHz(definition.RootMidi + chord + note),
                    0.055f,
                    pan,
                    Voice.Triangle,
                    0.004f,
                    0.06f,
                    0.38f,
                    0.04f);
            }

            AddKick(buffer, start, 0.62f);
            AddKick(buffer, start + (2 * beat), 0.5f);
            for (int eighth = 0; eighth < 8; eighth++)
            {
                AddHat(buffer, start + (eighth * beat * 0.5), eighth % 2 == 0 ? 0.07f : 0.035f, 0.55f, rng);
            }
        }
    }

    private static void RenderAlarm(
        PcmBuffer buffer,
        MusicTrackDefinition definition,
        double beat,
        int bars,
        DeterministicRandom rng)
    {
        double barSeconds = BeatsPerBar * beat;
        for (int bar = 0; bar < bars; bar++)
        {
            int chord = ProgressionAt(definition, bar);
            double start = bar * barSeconds;

            for (int step = 0; step < BeatsPerBar; step++)
            {
                AddTone(
                    buffer,
                    start + (step * beat),
                    beat * 0.55,
                    MidiToHz(definition.RootMidi - 12 + chord),
                    0.10f,
                    0f,
                    Voice.Square,
                    0.004f,
                    0.07f,
                    0.35f,
                    0.05f);

                int stab = definition.RootMidi + chord + ((step % 2 == 0) ? 1 : 6);
                AddTone(
                    buffer,
                    start + (step * beat) + (beat * 0.5),
                    beat * 0.22,
                    MidiToHz(stab),
                    0.075f,
                    (step % 2 == 0) ? -0.35f : 0.35f,
                    Voice.Saw,
                    0.003f,
                    0.03f,
                    0.2f,
                    0.03f);
            }

            AddKick(buffer, start, 0.7f);
            AddKick(buffer, start + (2 * beat), 0.55f);
            for (int step = 0; step < 8; step++)
            {
                AddHat(buffer, start + (step * beat * 0.5), 0.04f, 0.45f, rng);
            }

            if (bar % 2 == 0)
            {
                AddNoiseRise(buffer, start + (2 * beat), beat * 1.8, 0.055f, rng);
            }

            AddChord(buffer, start + (3 * beat), beat * 0.75, definition, chord + 12, 0.035f, 0.02f, 0.08f, 0.5f);
        }
    }

    // ------------------------------------------------------------------ Голоса и слои

    private static void AddChord(
        PcmBuffer buffer,
        double startSeconds,
        double durationSeconds,
        MusicTrackDefinition definition,
        int offset,
        float amp,
        float attack,
        float release,
        float panSpread)
    {
        int[] intervals = ChordIntervals(definition.Minor);
        for (int i = 0; i < intervals.Length; i++)
        {
            float pan = intervals.Length == 1
                ? 0f
                : (((i / (float)(intervals.Length - 1)) * 2f) - 1f) * panSpread;
            AddTone(
                buffer,
                startSeconds,
                durationSeconds,
                MidiToHz(definition.RootMidi + offset + intervals[i]),
                amp,
                pan,
                Voice.Triangle,
                attack,
                0.3f,
                0.65f,
                release);
        }
    }

    private static int[] ChordIntervals(bool minor) => minor ? new[] { 0, 3, 7 } : new[] { 0, 4, 7 };

    private static int ProgressionAt(MusicTrackDefinition definition, int bar)
    {
        int[] progression = definition.Progression;
        if (progression.Length == 0)
        {
            return 0;
        }

        return progression[bar % progression.Length];
    }

    private static void AddTone(
        PcmBuffer buffer,
        double startSeconds,
        double durationSeconds,
        double frequencyHz,
        float amp,
        float pan,
        Voice voice,
        float attack,
        float decay,
        float sustain,
        float release,
        double vibratoDepth = 0.0,
        double vibratoHz = 0.0)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(durationSeconds);
        if (start >= buffer.Frames || length <= 0 || frequencyHz <= 0.0)
        {
            return;
        }

        length = Math.Min(length, buffer.Frames - start);
        double panAngle = (pan + 1.0) * Math.PI * 0.25;
        float panLeft = (float)Math.Cos(panAngle);
        float panRight = (float)Math.Sin(panAngle);
        double phase = 0.0;
        double dt = frequencyHz / SampleRate;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)SampleRate;
            float envelope = Envelopes.Adsrr(t, (float)durationSeconds, attack, decay, sustain, release);
            double vibrato = vibratoDepth > 0.0 && vibratoHz > 0.0
                ? 1.0 + (vibratoDepth * Math.Sin(TwoPi * vibratoHz * t))
                : 1.0;
            double increment = dt * vibrato;
            float sample = voice switch
            {
                Voice.Sine => Oscillators.Sine(phase),
                Voice.Triangle => Oscillators.Triangle(phase),
                Voice.Saw => Oscillators.Saw(phase, increment),
                _ => Oscillators.Square(phase, increment),
            };

            phase += increment;
            if (phase >= 1.0)
            {
                phase -= Math.Floor(phase);
            }

            float value = sample * envelope * amp;
            int index = start + i;
            buffer.Left[index] += value * panLeft;
            buffer.Right[index] += value * panRight;
        }
    }

    private static void AddBell(
        PcmBuffer buffer,
        double startSeconds,
        double durationSeconds,
        double frequencyHz,
        float amp,
        float pan,
        DeterministicRandom rng)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(durationSeconds);
        if (start >= buffer.Frames || length <= 0)
        {
            return;
        }

        length = Math.Min(length, buffer.Frames - start);
        double cents = rng.NextDouble(-4.0, 4.0);
        double frequency = frequencyHz * Math.Pow(2.0, cents / 1200.0);
        double carrier = 0.0;
        double modulator = 0.0;
        double carrierStep = frequency / SampleRate;
        double modulatorStep = (frequency * 2.01) / SampleRate;
        double panAngle = (pan + 1.0) * Math.PI * 0.25;
        float panLeft = (float)Math.Cos(panAngle);
        float panRight = (float)Math.Sin(panAngle);
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)SampleRate;
            double index = 1.7 * Math.Exp(-t / 0.22);
            float sample = Oscillators.Fm(carrier, modulator, index)
                * Envelopes.ExpDecay(t, 0.9f)
                * amp;
            carrier += carrierStep;
            modulator += modulatorStep;
            if (carrier >= 1.0)
            {
                carrier -= 1.0;
            }

            if (modulator >= 1.0)
            {
                modulator -= 1.0;
            }

            buffer.Left[start + i] += sample * panLeft;
            buffer.Right[start + i] += sample * panRight;
        }
    }

    private static void AddKick(PcmBuffer buffer, double startSeconds, float amp)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(0.18);
        if (start >= buffer.Frames)
        {
            return;
        }

        length = Math.Min(length, buffer.Frames - start);
        double phase = 0.0;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)SampleRate;
            float frequency = Envelopes.ExpGlide(120f, 44f, MathF.Min(1f, t / 0.09f));
            phase += frequency / SampleRate;
            float envelope = MathF.Min(1f, t / 0.003f) * Envelopes.ExpDecay(t, 0.055f);
            float sample = MathF.Sin((float)(TwoPi * phase)) * envelope * amp;
            buffer.Left[start + i] += sample;
            buffer.Right[start + i] += sample;
        }
    }

    private static void AddHat(
        PcmBuffer buffer,
        double startSeconds,
        float amp,
        float pan,
        DeterministicRandom rng)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(0.035);
        if (start >= buffer.Frames)
        {
            return;
        }

        length = Math.Min(length, buffer.Frames - start);
        float previous = 0f;
        double panAngle = (pan + 1.0) * Math.PI * 0.25;
        float panLeft = (float)Math.Cos(panAngle);
        float panRight = (float)Math.Sin(panAngle);
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (rng.NextFloat() * 2f) - 1f;
            float high = noise - previous;
            previous = noise;
            float sample = high * MathF.Min(1f, t / 0.001f) * Envelopes.ExpDecay(t, 0.012f) * amp;
            buffer.Left[start + i] += sample * panLeft;
            buffer.Right[start + i] += sample * panRight;
        }
    }

    private static void AddNoiseWash(
        PcmBuffer buffer,
        double startSeconds,
        double durationSeconds,
        float amp,
        float cutoffHz,
        float stereoSpread,
        DeterministicRandom rng)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(durationSeconds);
        if (start >= buffer.Frames || length <= 0)
        {
            return;
        }

        length = Math.Min(length, buffer.Frames - start);
        var left = new NoiseGenerator(rng.NextUInt64(), SampleRate);
        var right = new NoiseGenerator(rng.NextUInt64(), SampleRate);
        var filterLeft = new OnePole();
        var filterRight = new OnePole();
        float coefficient = OnePole.Coefficient(SampleRate, cutoffHz);
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)SampleRate;
            float lfo = 0.7f + (0.3f * MathF.Sin((float)(TwoPi * 0.04 * t)));
            float leftSample = filterLeft.LowPass(left.NextPink(), coefficient) * lfo * amp;
            float rightSample = filterRight.LowPass(right.NextPink(), coefficient) * lfo * amp;
            float spread = 1f - (0.15f * stereoSpread);
            buffer.Left[start + i] += leftSample * spread;
            buffer.Right[start + i] += rightSample * spread;
        }
    }

    private static void AddNoiseRise(
        PcmBuffer buffer,
        double startSeconds,
        double durationSeconds,
        float amp,
        DeterministicRandom rng)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(durationSeconds);
        if (start >= buffer.Frames || length <= 0)
        {
            return;
        }

        length = Math.Min(length, buffer.Frames - start);
        var noise = new NoiseGenerator(rng.NextUInt64(), SampleRate);
        var filter = new Svf();
        double a1 = 0.0, a2 = 0.0, a3 = 0.0;
        const double k = 1.0 / 2.5;
        for (int i = 0; i < length; i++)
        {
            float u = i / (float)length;
            if ((i % 128) == 0)
            {
                double cutoff = 400.0 + (3200.0 * u * u);
                Svf.Prepare(Svf.G(SampleRate, cutoff), k, out a1, out a2, out a3);
            }

            filter.ProcessPrecomputed(noise.NextPink(), a1, a2, a3, k, out _, out float band, out _);
            float envelope = Envelopes.Smooth01(u) * amp;
            float sample = band * envelope;
            buffer.Left[start + i] += sample;
            buffer.Right[start + i] += sample;
        }
    }

    private static int ToSample(double seconds)
        => seconds <= 0.0 ? 0 : (int)Math.Round(Math.Min(seconds, 600.0) * SampleRate);

    private static double MidiToHz(int midi)
        => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);
}