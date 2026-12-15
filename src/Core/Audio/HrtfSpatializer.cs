using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Настройки бинаурального HRTF-спатиализатора (чистые данные, без состояния).
/// </summary>
/// <remarks>
/// Все поля санитизируются при расчёте параметров: нечисловые значения заменяются дефолтами,
/// силы ограничиваются диапазоном 0..1. Пресеты <see cref="Headphones"/>, <see cref="Speakers"/>
/// и <see cref="LowSpec"/> покрывают наушники, колонки и щадящий режим слабых устройств.
/// </remarks>
public sealed class HrtfSettings
{
    /// <summary>Включён ли спатиализатор; false — простое dual-mono копирование без фильтров и затухания.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Сила HRTF 0..1: масштабирует ITD, тень головы, pinna-фильтры и гребни (0 — обход).</summary>
    public float Strength { get; init; } = 1f;

    /// <summary>Максимальная межушная задержка (ITD) на боковом источнике, мс (реалистично ~0.65 мс).</summary>
    public float MaxItdMs { get; init; } = 0.65f;

    /// <summary>Минимальный срез ФНЧ тени головы (полностью затенённое ухо), Гц.</summary>
    public float HeadShadowMinCutoffHz { get; init; } = 1200f;

    /// <summary>Максимальный срез ФНЧ тени головы (открытое ухо), Гц.</summary>
    public float HeadShadowMaxCutoffHz { get; init; } = 18000f;

    /// <summary>Линейное усиление ВЧ на полностью затенённом ухе (ILD-полка, доля от 1; НЧ не глушатся).</summary>
    public float ShadowGainMin { get; init; } = 0.4f;

    /// <summary>Сила pinna/элевационных гребней и пика ушной раковины 0..1.</summary>
    public float PinnaStrength { get; init; } = 1f;

    /// <summary>Масштаб воздушного поглощения ВЧ на дистанции (0 — выключить, 1 — номинал).</summary>
    public float AirAbsorptionScale { get; init; } = 1f;

    /// <summary>Максимальное усиление в ближней зоне (доля от 1, ограничивает рост 1/r).</summary>
    public float NearFieldMaxGain { get; init; } = 2f;

    /// <summary>Минимальная дистанция как доля от <c>refDistance</c> (защита от деления на ноль).</summary>
    public float MinDistanceFactor { get; init; } = 0.1f;

    /// <summary>Потолок пика выходного стерео-буфера (линейный, ≤ 1).</summary>
    public float PeakCeiling { get; init; } = 0.98f;

    /// <summary>Допустимое превышение пика входного сигнала фильтрами до срабатывания нормализации.</summary>
    public float PreservePeakTolerance { get; init; } = 0.01f;

    /// <summary>Пресет по умолчанию: наушники, полная сила HRTF.</summary>
    public static HrtfSettings Headphones => new();

    /// <summary>Пресет для колонок: мягче ITD/pinna, чтобы стерео-база не разваливалась.</summary>
    public static HrtfSettings Speakers => new()
    {
        Strength = 0.65f,
        PinnaStrength = 0.6f,
        MaxItdMs = 0.55f,
    };

    /// <summary>Щадящий пресет слабых устройств (<c>PlatformProfile.LowSpec</c>): активен, но дешевле/мягче.</summary>
    public static HrtfSettings LowSpec => new()
    {
        Strength = 0.75f,
        PinnaStrength = 0.65f,
        MaxItdMs = 0.6f,
    };

    /// <summary>Полный обход спатиализации (dual-mono, без дистанционного затухания).</summary>
    public static HrtfSettings Bypass => new() { Enabled = false };
}

/// <summary>
/// Рассчитанные параметры спатиализации для одного источника (детерминированная чистая функция).
/// </summary>
/// <param name="AzimuthRad">Нормализованный азимут [−π; π], 0 — спереди, +π/2 — справа.</param>
/// <param name="ElevationRad">Ограниченная элевация [−π/2; π/2], 0 — горизонт, + — сверху.</param>
/// <param name="Lateral">Боковой фактор <c>sin(az)·cos(el)</c> [−1; 1].</param>
/// <param name="ItdLeftMs">Задержка левого уха, мс.</param>
/// <param name="ItdRightMs">Задержка правого уха, мс.</param>
/// <param name="ShadowLeft">Тень головы на левом ухе 0..1 (источник справа).</param>
/// <param name="ShadowRight">Тень головы на правом ухе 0..1 (источник слева).</param>
/// <param name="HeadCutoffLeftHz">Срез ФНЧ тени левого уха, Гц.</param>
/// <param name="HeadCutoffRightHz">Срез ФНЧ тени правого уха, Гц.</param>
/// <param name="ShadowGainLeft">Линейное усиление левого уха с учётом тени.</param>
/// <param name="ShadowGainRight">Линейное усиление правого уха с учётом тени.</param>
/// <param name="DistanceGain">Множитель дистанции (1/r с ограничением ближней зоны).</param>
/// <param name="AirCutoffHz">Срез воздушного поглощения ВЧ, Гц (≤ 0 — без фильтра).</param>
/// <param name="PinnaPeakHz">Частота пика ушной раковины, Гц.</param>
/// <param name="PinnaPeakGainDb">Усиление пика ушной раковины, дБ.</param>
/// <param name="NotchLowHz">Частота нижнего pinna-гребня, Гц.</param>
/// <param name="NotchLowDepthDb">Глубина нижнего pinna-гребня, дБ (≤ 0).</param>
/// <param name="NotchHighHz">Частота верхнего pinna-гребня, Гц.</param>
/// <param name="NotchHighDepthDb">Глубина верхнего pinna-гребня, дБ (≤ 0).</param>
/// <param name="EffectiveStrength">Итоговая сила HRTF 0..1 (0 — обход).</param>
public readonly record struct HrtfParams(
    float AzimuthRad,
    float ElevationRad,
    float Lateral,
    float ItdLeftMs,
    float ItdRightMs,
    float ShadowLeft,
    float ShadowRight,
    float HeadCutoffLeftHz,
    float HeadCutoffRightHz,
    float ShadowGainLeft,
    float ShadowGainRight,
    float DistanceGain,
    float AirCutoffHz,
    float PinnaPeakHz,
    float PinnaPeakGainDb,
    float NotchLowHz,
    float NotchLowDepthDb,
    float NotchHighHz,
    float NotchHighDepthDb,
    float EffectiveStrength);

/// <summary>
/// Детерминированный процедурный HRTF-спатиализатор: моно PCM → стерео (бинаурально).
/// </summary>
/// <remarks>
/// <para>
/// Модель без внешних импульсных откликов и файлов (всё считается в коде):
/// межушная задержка ITD (0…0.65 мс, дробная кубическая интерполяция), частотно-зависимая
/// тень головы (два однополюсных ФНЧ + широкополосный ILD на затенённое ухо), pinna/элевационные
/// cues (пик ушной раковины ~3 кГц и два гребня ~4–9 кГц, сдвигающихся по высоте),
/// дистанционное затухание 1/r с ограничением ближней зоны и воздушное поглощение ВЧ.
/// </para>
/// <para>
/// Соглашения: азимут 0 — спереди, <c>+π/2</c> — справа (источник справа приходит в правое ухо
/// раньше и громче на ВЧ); элевация 0 — горизонт, <c>+π/2</c> — сверху. Фронт и тыл симметричны
/// по L/R (lateral = sin(az)·cos(el) = 0). Сила HRTF масштабирует все эффекты; при
/// <see cref="HrtfSettings.Enabled"/> = false или <see cref="HrtfSettings.Strength"/> = 0
/// выполняется обход (dual-mono без затухания). Выход детерминирован, NaN/∞ на входе
/// трактуются как тишина/дефолты, пик ограничен <see cref="HrtfSettings.PeakCeiling"/>.
/// Экземпляр не потокобезопасен при смене <see cref="Settings"/> во время вызова.
/// </para>
/// </remarks>
public sealed class HrtfSpatializer
{
    private const float DefaultMaxItdMs = 0.65f;
    private const float DefaultShadowMinCutoffHz = 1200f;
    private const float DefaultShadowMaxCutoffHz = 18000f;
    private const float DefaultShadowGainMin = 0.4f;
    private const float DefaultNearFieldMaxGain = 2f;
    private const float DefaultMinDistanceFactor = 0.1f;
    private const float DefaultPeakCeiling = 0.98f;
    private const float DefaultPeakTolerance = 0.01f;
    private const float AirAbsorptionRate = 0.12f;
    private const float AirAbsorptionFloorHz = 1500f;
    private const float PinnaPeakBaseHz = 3000f;
    private const float PinnaPeakElevationSpanHz = 500f;
    private const float PinnaPeakGainDb = 2f;
    private const float NotchLowBaseHz = 4300f;
    private const float NotchLowElevationSpanHz = 1500f;
    private const float NotchHighBaseHz = 7000f;
    private const float NotchHighElevationSpanHz = 2300f;
    private const float PinnaMaxFractionOfRate = 0.42f;
    private const float TwoPi = (float)(Math.PI * 2.0);

    /// <summary>Текущие настройки спатиализатора; можно менять между вызовами.</summary>
    public HrtfSettings Settings { get; set; }

    /// <summary>Создаёт спатиализатор с заданными настройками (по умолчанию — наушники).</summary>
    /// <param name="settings">Настройки; null — <see cref="HrtfSettings.Headphones"/>.</param>
    public HrtfSpatializer(HrtfSettings? settings = null)
    {
        Settings = settings ?? HrtfSettings.Headphones;
    }

    /// <summary>
    /// Рассчитывает параметры спатиализации (чистая детерминированная функция, NaN-безопасна).
    /// </summary>
    /// <param name="azimuthRad">Азимут, рад (0 — спереди, + — справа).</param>
    /// <param name="elevationRad">Элевация, рад (0 — горизонт, + — сверху).</param>
    /// <param name="distance">Дистанция до источника, м.</param>
    /// <param name="refDistance">Опорная дистанция, м (на ней усиление 1; ≤ 0 или NaN → 1).</param>
    /// <param name="settings">Настройки; null — <see cref="HrtfSettings.Headphones"/>.</param>
    /// <param name="sampleRate">Частота дискретизации, Гц (&gt; 0; иначе 44100).</param>
    public static HrtfParams Compute(
        float azimuthRad,
        float elevationRad,
        float distance,
        float refDistance = 1f,
        HrtfSettings? settings = null,
        int sampleRate = 44100)
    {
        HrtfSettings s = settings ?? HrtfSettings.Headphones;
        int fs = sampleRate > 0 ? sampleRate : 44100;

        float strength = s.Enabled ? Clamp01(FiniteOr(s.Strength, 1f)) : 0f;
        float pinnaStrength = Clamp01(FiniteOr(s.PinnaStrength, 1f));
        float maxItdMs = Math.Clamp(FiniteOr(s.MaxItdMs, DefaultMaxItdMs), 0f, 2f) * strength;

        float minCut = Math.Clamp(FiniteOr(s.HeadShadowMinCutoffHz, DefaultShadowMinCutoffHz), 100f, fs * 0.45f);
        float maxCut = Math.Clamp(FiniteOr(s.HeadShadowMaxCutoffHz, DefaultShadowMaxCutoffHz), minCut, fs * 0.49f);
        float shadowGainMin = Math.Clamp(FiniteOr(s.ShadowGainMin, DefaultShadowGainMin), 0f, 1f);
        float nearFieldMaxGain = Math.Clamp(FiniteOr(s.NearFieldMaxGain, DefaultNearFieldMaxGain), 1f, 4f);
        float minDistanceFactor = Math.Clamp(FiniteOr(s.MinDistanceFactor, DefaultMinDistanceFactor), 0.01f, 1f);
        float airScale = Math.Clamp(FiniteOr(s.AirAbsorptionScale, 1f), 0f, 4f);

        float az = NormalizeAzimuth(FiniteOr(azimuthRad, 0f));
        float el = Math.Clamp(FiniteOr(elevationRad, 0f), -MathF.PI * 0.5f, MathF.PI * 0.5f);

        float reference = float.IsFinite(refDistance) && refDistance > 0f ? refDistance : 1f;
        float dist = float.IsFinite(distance) ? distance : reference;
        float effectiveDistance = MathF.Max(dist, reference * minDistanceFactor);
        float distanceGain = Math.Clamp(reference / effectiveDistance, 0f, nearFieldMaxGain);

        float lateral = Math.Clamp(MathF.Sin(az) * MathF.Cos(el), -1f, 1f);
        if (MathF.Abs(lateral) < 1e-5f)
        {
            // Точная симметрия L/R на срединной плоскости (фронт/тыл/зенит): sin(π) во float не равен нулю.
            lateral = 0f;
        }
        float itdLeftMs = 0.5f * maxItdMs * (1f + lateral);
        float itdRightMs = 0.5f * maxItdMs * (1f - lateral);

        float shadowLeft = Clamp01(lateral) * strength;
        float shadowRight = Clamp01(-lateral) * strength;
        float cutoffLeft = ShadowCutoff(minCut, maxCut, shadowLeft);
        float cutoffRight = ShadowCutoff(minCut, maxCut, shadowRight);
        float gainLeft = 1f + ((shadowGainMin - 1f) * shadowLeft);
        float gainRight = 1f + ((shadowGainMin - 1f) * shadowRight);

        float airCutoff = 0f;
        float ratio = effectiveDistance / reference;
        float extra = MathF.Max(0f, ratio - 1f);
        if (airScale > 0f && extra > 0.0001f)
        {
            float ceiling = fs * 0.45f;
            float floor = MathF.Min(AirAbsorptionFloorHz, ceiling);
            double attenuation = Math.Exp(-AirAbsorptionRate * airScale * extra);
            airCutoff = Math.Clamp((float)(ceiling * attenuation), floor, ceiling);
        }

        float elevSin = MathF.Sin(el);
        float pinna = strength * pinnaStrength;
        float peakHz = PinnaPeakBaseHz + (PinnaPeakElevationSpanHz * elevSin);
        float peakGainDb = PinnaPeakGainDb * pinna;
        float notchMaxHz = fs * PinnaMaxFractionOfRate;
        float notchLowHz = Math.Clamp(NotchLowBaseHz + (NotchLowElevationSpanHz * elevSin), 1800f, notchMaxHz);
        float notchHighHz = Math.Clamp(NotchHighBaseHz + (NotchHighElevationSpanHz * elevSin), 2500f, notchMaxHz);
        float notchLowDepthDb = -(2f + (2.5f * (0.5f - (0.5f * elevSin)))) * pinna;
        float notchHighDepthDb = -(3.5f + (3f * (0.5f + (0.5f * elevSin)))) * pinna;

        return new HrtfParams(
            az,
            el,
            lateral,
            itdLeftMs,
            itdRightMs,
            shadowLeft,
            shadowRight,
            cutoffLeft,
            cutoffRight,
            gainLeft,
            gainRight,
            distanceGain,
            airCutoff,
            peakHz,
            peakGainDb,
            notchLowHz,
            notchLowDepthDb,
            notchHighHz,
            notchHighDepthDb,
            strength);
    }

    /// <summary>
    /// Пространственно обрабатывает моно-буфер в новый стерео-буфер (детерминированно).
    /// </summary>
    /// <param name="mono">Входной буфер (моно; стерео микшируется в моно).</param>
    /// <param name="azimuthRad">Азимут, рад (0 — спереди, +π/2 — справа).</param>
    /// <param name="elevationRad">Элевация, рад (0 — горизонт, + — сверху).</param>
    /// <param name="distance">Дистанция, м.</param>
    /// <param name="refDistance">Опорная дистанция, м (по умолчанию 1).</param>
    /// <returns>Новый стерео-буфер той же частоты и длины.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mono"/> равен null.</exception>
    public PcmBuffer Spatialize(
        PcmBuffer mono,
        float azimuthRad,
        float elevationRad,
        float distance,
        float refDistance = 1f)
    {
        ArgumentNullException.ThrowIfNull(mono);
        var left = new float[mono.Frames];
        var right = new float[mono.Frames];
        SpatializeInto(mono, azimuthRad, elevationRad, distance, left, right, refDistance);
        return new PcmBuffer(mono.SampleRate, 2, left, right);
    }

    /// <summary>
    /// Пространственно обрабатывает буфер в переданные массивы каналов (без аллокации результата).
    /// </summary>
    /// <param name="mono">Входной буфер (моно; стерео микшируется в моно).</param>
    /// <param name="azimuthRad">Азимут, рад.</param>
    /// <param name="elevationRad">Элевация, рад.</param>
    /// <param name="distance">Дистанция, м.</param>
    /// <param name="left">Приёмник левого канала (длина ≥ <c>mono.Frames</c>).</param>
    /// <param name="right">Приёмник правого канала (длина ≥ <c>mono.Frames</c>).</param>
    /// <param name="refDistance">Опорная дистанция, м.</param>
    /// <exception cref="ArgumentNullException">Любой аргумент равен null.</exception>
    /// <exception cref="ArgumentException">Длина приёмника меньше числа кадров.</exception>
    public void SpatializeInto(
        PcmBuffer mono,
        float azimuthRad,
        float elevationRad,
        float distance,
        float[] left,
        float[] right,
        float refDistance = 1f)
    {
        ArgumentNullException.ThrowIfNull(mono);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        int frames = mono.Frames;
        if (left.Length < frames || right.Length < frames)
        {
            throw new ArgumentException("Приёмники каналов короче входного буфера.");
        }

        int sampleRate = mono.SampleRate;
        HrtfSettings settings = Settings ?? HrtfSettings.Headphones;
        HrtfParams p = Compute(azimuthRad, elevationRad, distance, refDistance, settings, sampleRate);

        if (p.EffectiveStrength <= 0f)
        {
            WriteBypass(mono, left, right);
            return;
        }

        var input = new float[frames];
        DownmixToMono(mono, input, out float inputPeak);
        if (frames == 0 || inputPeak <= 1e-9f)
        {
            Array.Clear(left, 0, frames);
            Array.Clear(right, 0, frames);
            return;
        }

        var tempLeft = new float[frames];
        var tempRight = new float[frames];
        double leftDelay = p.ItdLeftMs * 0.001 * sampleRate;
        double rightDelay = p.ItdRightMs * 0.001 * sampleRate;
        RenderEar(input, tempLeft, leftDelay, p.ShadowLeft, p.HeadCutoffLeftHz, p.ShadowGainLeft, p.AirCutoffHz, p, sampleRate);
        RenderEar(input, tempRight, rightDelay, p.ShadowRight, p.HeadCutoffRightHz, p.ShadowGainRight, p.AirCutoffHz, p, sampleRate);

        float tolerance = Math.Clamp(FiniteOr(settings.PreservePeakTolerance, DefaultPeakTolerance), 0f, 0.1f);
        float filterPeak = 0f;
        for (int i = 0; i < frames; i++)
        {
            float al = MathF.Abs(tempLeft[i]);
            if (al > filterPeak)
            {
                filterPeak = al;
            }

            float ar = MathF.Abs(tempRight[i]);
            if (ar > filterPeak)
            {
                filterPeak = ar;
            }
        }

        // Фильтры (пик pinna/резонансы) не должны поднимать пик выше входного: масштабируем оба канала.
        float filterScale = 1f;
        if (filterPeak > inputPeak * (1f + tolerance))
        {
            filterScale = inputPeak / filterPeak;
        }

        float distanceGain = p.DistanceGain;
        float totalGain = filterScale * distanceGain;
        float outputPeak = filterPeak * totalGain;
        float ceiling = Math.Clamp(FiniteOr(settings.PeakCeiling, DefaultPeakCeiling), 0.05f, 1f);
        if (outputPeak > ceiling && outputPeak > 1e-9f)
        {
            totalGain *= ceiling / outputPeak;
        }

        for (int i = 0; i < frames; i++)
        {
            float l = tempLeft[i] * totalGain;
            float r = tempRight[i] * totalGain;
            left[i] = float.IsFinite(l) ? l : 0f;
            right[i] = float.IsFinite(r) ? r : 0f;
        }
    }

    private static void WriteBypass(PcmBuffer mono, float[] left, float[] right)
    {
        int frames = mono.Frames;
        if (mono.IsStereo)
        {
            float[] ml = mono.Left;
            float[] mr = mono.Right;
            for (int i = 0; i < frames; i++)
            {
                float l = float.IsFinite(ml[i]) ? ml[i] : 0f;
                float r = float.IsFinite(mr[i]) ? mr[i] : 0f;
                float monoValue = l + r;
                monoValue = float.IsFinite(monoValue) ? monoValue * 0.5f : 0f;
                left[i] = monoValue;
                right[i] = monoValue;
            }

            return;
        }

        float[] src = mono.Left;
        for (int i = 0; i < frames; i++)
        {
            float v = float.IsFinite(src[i]) ? src[i] : 0f;
            left[i] = v;
            right[i] = v;
        }
    }

    private static void DownmixToMono(PcmBuffer mono, float[] destination, out float peak)
    {
        int frames = mono.Frames;
        peak = 0f;
        if (mono.IsStereo)
        {
            float[] l = mono.Left;
            float[] r = mono.Right;
            for (int i = 0; i < frames; i++)
            {
                float lv = float.IsFinite(l[i]) ? l[i] : 0f;
                float rv = float.IsFinite(r[i]) ? r[i] : 0f;
                float sum = lv + rv;
                float v = float.IsFinite(sum) ? sum * 0.5f : 0f;
                destination[i] = v;
                float a = MathF.Abs(v);
                if (a > peak)
                {
                    peak = a;
                }
            }
        }
        else
        {
            float[] src = mono.Left;
            for (int i = 0; i < frames; i++)
            {
                float v = float.IsFinite(src[i]) ? src[i] : 0f;
                destination[i] = v;
                float a = MathF.Abs(v);
                if (a > peak)
                {
                    peak = a;
                }
            }
        }
    }

    private static void RenderEar(
        float[] input,
        float[] output,
        double delaySamples,
        float shadow,
        float shadowCutoffHz,
        float shadowGain,
        float airCutoffHz,
        in HrtfParams p,
        int sampleRate)
    {
        int frames = input.Length;
        bool delayed = delaySamples > 1e-9;
        bool shadowed = shadow > 0.0001f;
        double shadowAlpha = shadowed ? OnePoleAlpha(sampleRate, shadowCutoffHz) : 0.0;
        double shadowState1 = 0.0;
        double shadowState2 = 0.0;
        bool airFilter = airCutoffHz > 0f;
        double airAlpha = airFilter ? OnePoleAlpha(sampleRate, airCutoffHz) : 0.0;
        double airState = 0.0;

        PeakingBiquad peak = default;
        PeakingBiquad notchLow = default;
        PeakingBiquad notchHigh = default;
        bool usePeak = MathF.Abs(p.PinnaPeakGainDb) > 0.001f;
        bool useNotchLow = MathF.Abs(p.NotchLowDepthDb) > 0.001f;
        bool useNotchHigh = MathF.Abs(p.NotchHighDepthDb) > 0.001f;
        if (usePeak)
        {
            peak.SetPeaking(sampleRate, p.PinnaPeakHz, 1.6f, p.PinnaPeakGainDb);
        }

        if (useNotchLow)
        {
            notchLow.SetPeaking(sampleRate, p.NotchLowHz, 2.5f, p.NotchLowDepthDb);
        }

        if (useNotchHigh)
        {
            notchHigh.SetPeaking(sampleRate, p.NotchHighHz, 3.0f, p.NotchHighDepthDb);
        }

        for (int n = 0; n < frames; n++)
        {
            double v = delayed ? DelayedSample(input, frames, n - delaySamples) : input[n];

            if (shadowed)
            {
                // Гибрид ФНЧ/полки: НЧ (ниже среза) проходят почти без ILD, ВЧ гасятся до shadowGain.
                shadowState1 += shadowAlpha * (v - shadowState1);
                shadowState2 += shadowAlpha * (shadowState1 - shadowState2);
                v = (v * shadowGain) + ((1.0 - shadowGain) * shadowState2);
            }

            if (usePeak)
            {
                v = peak.Process(v);
            }

            if (useNotchLow)
            {
                v = notchLow.Process(v);
            }

            if (useNotchHigh)
            {
                v = notchHigh.Process(v);
            }

            if (airFilter)
            {
                airState += airAlpha * (v - airState);
                v = airState;
            }

            output[n] = double.IsFinite(v) ? (float)v : 0f;
        }
    }

    private static double DelayedSample(float[] input, int frames, double position)
    {
        int i0 = (int)Math.Floor(position);
        double frac = position - i0;
        if (frac < 1e-9)
        {
            return At(input, frames, i0);
        }

        double y0 = At(input, frames, i0 - 1);
        double y1 = At(input, frames, i0);
        double y2 = At(input, frames, i0 + 1);
        double y3 = At(input, frames, i0 + 2);
        double t = frac;
        double t2 = t * t;
        double t3 = t2 * t;
        double value = 0.5 * ((2.0 * y1)
            + ((-y0 + y2) * t)
            + (((2.0 * y0) - (5.0 * y1) + (4.0 * y2) - y3) * t2)
            + ((-y0 + (3.0 * y1) - (3.0 * y2) + y3) * t3));
        return value;
    }

    private static double At(float[] input, int frames, int index) => index >= 0 && index < frames ? input[index] : 0.0;

    private static double OnePoleAlpha(int sampleRate, float cutoffHz)
    {
        double fs = sampleRate > 0 ? sampleRate : 44100.0;
        double fc = Math.Clamp(cutoffHz, 10.0, fs * 0.49);
        return 1.0 - Math.Exp(-2.0 * Math.PI * fc / fs);
    }

    private static float ShadowCutoff(float minCutoff, float maxCutoff, float shadow)
    {
        if (shadow <= 0f)
        {
            return maxCutoff;
        }

        double ratio = maxCutoff / Math.Max(minCutoff, 1f);
        return (float)(minCutoff * Math.Pow(ratio, 1.0 - shadow));
    }

    private static float NormalizeAzimuth(float azimuthRad)
    {
        double a = azimuthRad;
        double twoPi = Math.PI * 2.0;
        a %= twoPi;
        if (a > Math.PI)
        {
            a -= twoPi;
        }
        else if (a < -Math.PI)
        {
            a += twoPi;
        }

        return (float)a;
    }

    private static float FiniteOr(float value, float fallback) => float.IsFinite(value) ? value : fallback;

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}
