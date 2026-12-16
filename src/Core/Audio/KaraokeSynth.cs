using System;
using DarkSpace.Core.Karaoke;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Процедурный аккомпанемент караоке-автомата «Хиты смены»: 4-тактовый (16 долей) бесшовный
/// луп на песню — ударные, бас, аккорды и ведущая мелодия по рецепту из
/// <see cref="KaraokeSongDefinition"/>. Моно, 22050 Гц, детерминированно, без внешних файлов.
/// </summary>
public static class KaraokeSynth
{
    /// <summary>Частота дискретизации лупов караоке, Гц.</summary>
    public const int SampleRate = 22050;

    /// <summary>Число долей в лупе (4 такта по 4/4).</summary>
    public const int LoopBeats = 16;

    private const double TwoPi = Math.PI * 2.0;
    private const int RestSemitone = -99;

    /// <summary>
    /// Рендерит бесшовный луп аккомпанемента для песни (длительность = 16 долей при темпе песни).
    /// Одинаковый индекс песни всегда даёт побайтно одинаковый PCM.
    /// </summary>
    /// <param name="songIndex">Индекс песни (нормализуется по каталогу).</param>
    /// <returns>Моно-буфер 22050 Гц с пиком около −9 dBFS.</returns>
    public static PcmBuffer SongLoop(int songIndex)
    {
        KaraokeSongDefinition song = KaraokeCatalog.Get(songIndex);
        double beatSeconds = 60.0 / Math.Max(40, song.Bpm);
        int loopFrames = Math.Max(1, (int)Math.Round(LoopBeats * beatSeconds * SampleRate));
        int tailFrames = (int)(1.2 * SampleRate);
        PcmBuffer raw = PcmBuffer.Silence(SampleRate, 1, loopFrames + tailFrames);

        var drums = new DeterministicRandom(0x4B415241_4F4B4553UL ^ (ulong)(KaraokeCatalog.NormalizeIndex(songIndex) * 7919));
        RenderDrums(raw, drums, beatSeconds);
        RenderBass(raw, song, beatSeconds);
        RenderChords(raw, song, beatSeconds);
        RenderLead(raw, song, beatSeconds);

        PcmBuffer loop = LoopTools.FoldTail(raw, loopFrames);
        PcmOps.RemoveDcByMean(loop);
        PcmOps.NormalizePeak(loop, -9f);
        return loop;
    }

    private static int ToSample(double seconds) => (int)Math.Round(seconds * SampleRate);

    private static void RenderDrums(PcmBuffer buffer, DeterministicRandom rng, double beatSeconds)
    {
        for (int beat = 0; beat < LoopBeats; beat++)
        {
            int beatInBar = beat % 4;
            double t = beat * beatSeconds;
            if (beatInBar == 0 || beatInBar == 2)
            {
                AddKick(buffer, t, 0.95f);
            }
            else
            {
                AddSnare(buffer, rng, t, 0.55f);
            }

            AddHat(buffer, rng, t, 0.22f, open: false);
            AddHat(buffer, rng, t + (beatSeconds * 0.5), 0.14f, open: (beat % 8) == 7);
            if (beat % 4 == 2)
            {
                AddHat(buffer, rng, t + (beatSeconds * 0.75), 0.10f, open: false);
            }
        }
    }

    private static void AddKick(PcmBuffer buffer, double startSeconds, float amp)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(0.20);
        double phase = 0.0;
        for (int i = 0; i < length && start + i < buffer.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float freq = Envelopes.ExpGlide(132f, 46f, MathF.Min(1f, t / 0.11f));
            phase += freq / SampleRate;
            float env = MathF.Min(1f, t / 0.002f) * Envelopes.ExpDecay(t, 0.065f);
            buffer.Left[start + i] += MathF.Sin((float)(TwoPi * phase)) * env * amp * 0.72f;
        }
    }

    private static void AddSnare(PcmBuffer buffer, DeterministicRandom rng, double startSeconds, float amp)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(0.14);
        double phase = 0.0;
        float prevNoise = 0f;
        for (int i = 0; i < length && start + i < buffer.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (rng.NextFloat() * 2f) - 1f;
            float bright = noise - (prevNoise * 0.82f);
            prevNoise = noise;
            phase += 185.0 / SampleRate;
            float env = MathF.Min(1f, t / 0.0015f) * Envelopes.ExpDecay(t, 0.045f);
            float body = (bright * 0.5f) + (MathF.Sin((float)(TwoPi * phase)) * 0.28f);
            buffer.Left[start + i] += body * env * amp * 0.5f;
        }
    }

    private static void AddHat(PcmBuffer buffer, DeterministicRandom rng, double startSeconds, float amp, bool open)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(open ? 0.11 : 0.035);
        float prev = 0f;
        float decay = open ? 0.04f : 0.012f;
        for (int i = 0; i < length && start + i < buffer.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (rng.NextFloat() * 2f) - 1f;
            float hp = noise - prev;
            prev = noise;
            float env = MathF.Min(1f, t / 0.001f) * Envelopes.ExpDecay(t, decay);
            buffer.Left[start + i] += hp * env * amp * 0.35f;
        }
    }

    private static void RenderBass(PcmBuffer buffer, KaraokeSongDefinition song, double beatSeconds)
    {
        for (int beat = 0; beat < LoopBeats; beat++)
        {
            int bar = beat / 4;
            int rootOffset = song.BassSemitones.Count > 0 ? song.BassSemitones[bar % song.BassSemitones.Count] : 0;
            int midi = song.RootMidi - 24 + rootOffset;
            double start = beat * beatSeconds;
            double eighth = beatSeconds * 0.5;
            AddBassNote(buffer, start, eighth * 0.88, MidiToHz(midi), 0.42f);
            AddBassNote(buffer, start + eighth, eighth * 0.82, MidiToHz(midi + ((beat % 2 == 1) ? 7 : 0)), 0.35f);
        }
    }

    private static void AddBassNote(PcmBuffer buffer, double startSeconds, double durationSeconds, double freq, float amp)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(durationSeconds);
        double phase = 0.0;
        double subPhase = 0.0;
        for (int i = 0; i < length && start + i < buffer.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelopes.Adsrr(t, (float)durationSeconds, 0.006f, 0.11f, 0.55f, 0.045f);
            phase += freq / SampleRate;
            subPhase += (freq * 0.5) / SampleRate;
            float wave = (Oscillators.Triangle(phase) * 0.75f) + (Oscillators.Sine(subPhase) * 0.3f);
            buffer.Left[start + i] += wave * env * amp;
        }
    }

    private static void RenderChords(PcmBuffer buffer, KaraokeSongDefinition song, double beatSeconds)
    {
        for (int bar = 0; bar < 4; bar++)
        {
            int rootOffset = song.BassSemitones.Count > 0 ? song.BassSemitones[bar % song.BassSemitones.Count] : 0;
            int root = song.RootMidi + rootOffset;
            int third = song.MinorScale ? 3 : 4;
            int[] chord = { root, root + third, root + 7 };
            for (int half = 0; half < 2; half++)
            {
                double start = ((bar * 4) + (half * 2)) * beatSeconds;
                double duration = beatSeconds * 1.8;
                foreach (int note in chord)
                {
                    AddPadNote(buffer, start, duration, MidiToHz(note), 0.115f);
                }
            }
        }
    }

    private static void AddPadNote(PcmBuffer buffer, double startSeconds, double durationSeconds, double freq, float amp)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(durationSeconds);
        double phase = 0.0;
        double phase2 = 0.0;
        for (int i = 0; i < length && start + i < buffer.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelopes.Adsrr(t, (float)durationSeconds, 0.018f, 0.24f, 0.42f, 0.16f);
            phase += freq / SampleRate;
            phase2 += (freq * 2.0) / SampleRate;
            float tremolo = 0.9f + (0.1f * MathF.Sin((float)(TwoPi * 3.1 * t)));
            float wave = (Oscillators.Triangle(phase) * 0.7f) + (Oscillators.Sine(phase2) * 0.12f);
            buffer.Left[start + i] += wave * env * tremolo * amp;
        }
    }

    private static void RenderLead(PcmBuffer buffer, KaraokeSongDefinition song, double beatSeconds)
    {
        for (int beat = 0; beat < LoopBeats; beat++)
        {
            if (beat >= song.MelodySemitones.Count)
            {
                break;
            }

            int semitone = song.MelodySemitones[beat];
            if (semitone == RestSemitone)
            {
                continue;
            }

            double start = beat * beatSeconds;
            double duration = beatSeconds * 0.86;
            AddLeadNote(buffer, start, duration, MidiToHz(song.RootMidi + 12 + semitone), 0.32f);
        }
    }

    private static void AddLeadNote(PcmBuffer buffer, double startSeconds, double durationSeconds, double freq, float amp)
    {
        int start = ToSample(startSeconds);
        int length = ToSample(durationSeconds);
        double phase = 0.0;
        double phase2 = 0.0;
        for (int i = 0; i < length && start + i < buffer.Frames; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelopes.Adsrr(t, (float)durationSeconds, 0.012f, 0.13f, 0.58f, 0.075f);
            float vibrato = 1f + (0.006f * MathF.Sin((float)(TwoPi * 5.4 * t)));
            phase += (freq * vibrato) / SampleRate;
            phase2 += (freq * 2.0 * vibrato) / SampleRate;
            float wave = (Oscillators.Triangle(phase) * 0.76f) + (Oscillators.Sine(phase2) * 0.16f);
            buffer.Left[start + i] += wave * env * amp;
        }
    }

    private static double MidiToHz(int midi)
        => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);
}
