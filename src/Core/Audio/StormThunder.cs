using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Процедурный синтез грома для грозы на поверхности: близкий удар — резкий треск и низкий удар,
/// далёкий раскат — длинный низкочастотный рокот без треска. Внешних сэмплов нет: 22050 Гц, моно,
/// детерминированно от варианта.
/// </summary>
/// <remarks>
/// <para>
/// Буферы бейкаются лениво в представлении (2–3 варианта) и пространственно обрабатываются
/// <see cref="HrtfSpatializer"/> по азимуту/дистанции удара; задержка грома считается в
/// <see cref="DarkSpace.Core.Atmosphere.Storms.LightningTimeline"/> (расстояние / скорость звука).
/// </para>
/// <para>
/// На LowSpec буфер короче и без полосового треска — тот же гром, но дешевле по CPU/памяти.
/// Громкость задаёт вызывающий, шина «Эффекты» применяет пользовательские настройки.
/// </para>
/// </remarks>
public static class StormThunder
{
    /// <summary>Частота дискретизации грома, Гц.</summary>
    public const int SampleRate = 22050;

    /// <summary>Число вариантов тембра грома.</summary>
    public const int VariantCount = 3;

    private const double TwoPi = Math.PI * 2.0;

    /// <summary>Рендерит гром (моно, 22050 Гц, нормализованный пик).</summary>
    /// <param name="variant">Вариант тембра (приводится по модулю <see cref="VariantCount"/>).</param>
    /// <param name="near01">Близость удара 0..1 (1 — рядом: треск и удар, 0 — далёкий раскат).</param>
    /// <param name="intensity01">Яркость разряда 0..1 (влияет на громкость и резкость).</param>
    /// <param name="lowSpec">Щадящий режим: короткий буфер без полосового треска.</param>
    public static PcmBuffer Render(int variant, float near01, float intensity01, bool lowSpec = false)
    {
        int v = NormalizeVariant(variant);
        float near = Clamp01(near01);
        float intensity = Clamp01(intensity01);
        float far = 1f - near;
        float duration = lowSpec ? 1.5f : 1.5f + (1.2f * far);
        int frames = Math.Max(64, (int)MathF.Round(duration * SampleRate));
        PcmBuffer buf = PcmBuffer.Silence(SampleRate, 1, frames);

        ulong seed = SeedHelper.Combine(AudioSeeds.Ui("storm_thunder", (ulong)v), "storm.thunder", (ulong)(int)(near * 10f));
        var noise = new NoiseGenerator(seed, SampleRate);
        var rng = new DeterministicRandom(SeedHelper.Combine(seed, "storm.thunder.claps"));
        int clapCount = rng.NextInt(2, 5);
        var clapTimes = new float[clapCount];
        var clapGains = new float[clapCount];
        for (int i = 0; i < clapCount; i++)
        {
            clapTimes[i] = duration * (0.06f + (0.62f * rng.NextFloat()));
            clapGains[i] = 0.55f + (0.45f * rng.NextFloat());
        }

        var lowA = new OnePole();
        var lowB = new OnePole();
        float cutoffA = OnePole.Coefficient(SampleRate, 360f - (150f * near));
        float cutoffB = OnePole.Coefficient(SampleRate, 120f);
        var band = default(Svf);
        double bandG = Svf.G(SampleRate, 2300.0 - (900.0 * near));
        double bandK = 1.0 / (1.0 + (3.5 * near));
        double phase = 0.0;
        float tau = 0.55f + (0.65f * far);
        float peakDb = -8f + (4f * intensity) + (2f * near);

        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)SampleRate;
            float u = t / duration;
            float attack = MathF.Min(1f, t / 0.012f);
            float decay = Envelopes.ExpDecay(t, tau);
            float claps = 0f;
            for (int c = 0; c < clapCount; c++)
            {
                float dt = t - clapTimes[c];
                if (dt < 0f)
                {
                    continue;
                }

                claps += clapGains[c] * Envelopes.ExpDecay(dt, 0.085f + (0.12f * far));
            }

            float envelope = attack * Envelopes.EdgeFade(u, 0.12f) * (0.30f + (0.85f * claps));
            float rumble = lowB.LowPass(lowA.LowPass(noise.NextBrown(), cutoffA), cutoffB);
            band.Process(noise.NextWhite(), bandG, bandK, out _, out float bp, out _);
            float crack = near > 0.15f ? bp * Envelopes.ExpDecay(t, 0.055f) * (near * 1.6f) : 0f;
            phase += (52.0 - (14.0 * near)) / SampleRate;
            float sub = Oscillators.Sine(phase) * Envelopes.ExpDecay(t, 0.32f) * (0.16f + (0.22f * near));
            float body = (rumble * 2.6f * decay) + (bp * 0.22f * decay * near);
            buf.Left[i] = (body * envelope) + crack + (sub * intensity);
        }

        PcmOps.RemoveDcByMean(buf);
        PcmOps.NormalizePeak(buf, peakDb);
        return buf;
    }

    private static int NormalizeVariant(int variant)
    {
        int v = variant % VariantCount;
        return v < 0 ? v + VariantCount : v;
    }

    private static float Clamp01(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}