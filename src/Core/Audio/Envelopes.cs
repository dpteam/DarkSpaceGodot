using System;

namespace DarkSpace.Core.Audio;

/// <summary>Огибающие, окна и вспомогательные кривые для синтеза.</summary>
public static class Envelopes
{
    private const float TwoPi = MathF.PI * 2f;

    /// <summary>Кривая сглаживания smoothstep: <c>u²·(3 − 2u)</c> с клампом в [0; 1].</summary>
    /// <param name="u">Нормированное время.</param>
    public static float Smooth01(float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    /// <summary>Окно Ханна: <c>0.5·(1 − cos(2πu))</c> с клампом в [0; 1].</summary>
    /// <param name="u">Нормированное время.</param>
    public static float Hann(float u)
    {
        if (u <= 0f || u >= 1f)
        {
            return 0f;
        }

        return 0.5f * (1f - MathF.Cos(TwoPi * u));
    }

    /// <summary>Экспоненциальное затухание <c>exp(−t/τ)</c>.</summary>
    /// <param name="seconds">Время, с.</param>
    /// <param name="tau">Постоянная времени, с.</param>
    public static float ExpDecay(float seconds, float tau)
    {
        if (tau <= 0f)
        {
            return seconds <= 0f ? 1f : 0f;
        }

        return seconds <= 0f ? 1f : MathF.Exp(-seconds / tau);
    }

    /// <summary>Экспоненциальное глиссандо по октавам: <c>f0·(f1/f0)^u</c>.</summary>
    /// <param name="fromHz">Начальная частота, Гц.</param>
    /// <param name="toHz">Конечная частота, Гц.</param>
    /// <param name="u">Нормированное время.</param>
    public static float ExpGlide(float fromHz, float toHz, float u)
    {
        if (fromHz <= 0f || toHz <= 0f)
        {
            return fromHz;
        }

        return fromHz * MathF.Pow(toHz / fromHz, u);
    }

    /// <summary>Линейная атака с последующим экспоненциальным спадом к sustain (без release).</summary>
    /// <param name="t">Время от начала ноты, с.</param>
    /// <param name="attack">Длительность атаки, с.</param>
    /// <param name="decay">Постоянная времени спада, с.</param>
    /// <param name="sustain">Уровень sustain [0; 1].</param>
    public static float AdsrHold(float t, float attack, float decay, float sustain)
    {
        if (t < 0f)
        {
            return 0f;
        }

        if (attack > 0f && t < attack)
        {
            return t / attack;
        }

        if (decay <= 0f)
        {
            return sustain;
        }

        float sinceAttack = t - MathF.Max(attack, 0f);
        return sustain + ((1f - sustain) * MathF.Exp(-sinceAttack / decay));
    }

    /// <summary>ADSR-огибающая: атака, экспоненциальный спад к sustain, линейный release к нулю.</summary>
    /// <param name="t">Время от начала ноты, с.</param>
    /// <param name="duration">Полная длительность ноты, с.</param>
    /// <param name="attack">Длительность атаки, с.</param>
    /// <param name="decay">Постоянная времени спада, с.</param>
    /// <param name="sustain">Уровень sustain [0; 1].</param>
    /// <param name="release">Длительность release, с.</param>
    public static float Adsrr(float t, float duration, float attack, float decay, float sustain, float release)
    {
        if (t < 0f || t >= duration)
        {
            return 0f;
        }

        float releaseStart = MathF.Max(0f, duration - MathF.Max(release, 0f));
        if (t >= releaseStart && release > 0f)
        {
            float hold = AdsrHold(releaseStart, attack, decay, sustain);
            float u = (t - releaseStart) / release;
            return hold * Math.Clamp(1f - u, 0f, 1f);
        }

        return AdsrHold(t, attack, decay, sustain);
    }

    /// <summary>Косинусное окно fade-in/fade-out на краях буфера (в долях длительности 0..0.5).</summary>
    /// <param name="u">Нормированная позиция [0; 1].</param>
    /// <param name="fadeFraction">Доля длительности на каждый край (0..0.5).</param>
    public static float EdgeFade(float u, float fadeFraction)
    {
        if (fadeFraction <= 0f)
        {
            return 1f;
        }

        if (u < fadeFraction)
        {
            return Smooth01(u / fadeFraction);
        }

        if (u > 1f - fadeFraction)
        {
            return Smooth01((1f - u) / fadeFraction);
        }

        return 1f;
    }
}
