using System;
using System.Collections.Generic;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Точка в мире для расчёта дистанции и направления голоса.</summary>
/// <param name="X">Координата X.</param>
/// <param name="Y">Координата Y (вверх).</param>
/// <param name="Z">Координата Z (вперёд при повороте 0).</param>
public readonly record struct AudioPoint(double X, double Y, double Z)
{
    /// <summary>Начало координат.</summary>
    public static AudioPoint Origin => new(0.0, 0.0, 0.0);

    /// <summary>Евклидова дистанция между точками, м.</summary>
    /// <param name="a">Первая точка.</param>
    /// <param name="b">Вторая точка.</param>
    public static double Distance(AudioPoint a, AudioPoint b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        double dz = a.Z - b.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    /// <summary>Нормализует угол в диапазон [−π; π].</summary>
    /// <param name="radians">Угол в радианах.</param>
    public static float NormalizeRadians(float radians)
    {
        if (!float.IsFinite(radians))
        {
            return 0f;
        }

        double twoPi = Math.PI * 2.0;
        double value = radians % twoPi;
        if (value > Math.PI)
        {
            value -= twoPi;
        }
        else if (value < -Math.PI)
        {
            value += twoPi;
        }

        return (float)value;
    }

    /// <summary>
    /// Направление на источник относительно слушателя: 0 — вперёд, +π/2 — справа.
    /// </summary>
    /// <param name="listener">Позиция слушателя.</param>
    /// <param name="yawRad">Поворот слушателя (0 — вперёд по +Z).</param>
    /// <param name="source">Позиция источника.</param>
    public static float BearingRadians(AudioPoint listener, float yawRad, AudioPoint source)
    {
        double dx = source.X - listener.X;
        double dz = source.Z - listener.Z;
        double absolute = Math.Atan2(dx, dz);
        return NormalizeRadians((float)absolute - (float.IsFinite(yawRad) ? yawRad : 0f));
    }

    /// <summary>Возвышение источника: 0 — горизонт, +π/2 — сверху.</summary>
    /// <param name="listener">Позиция слушателя.</param>
    /// <param name="source">Позиция источника.</param>
    public static float ElevationRadians(AudioPoint listener, AudioPoint source)
    {
        double dx = source.X - listener.X;
        double dy = source.Y - listener.Y;
        double dz = source.Z - listener.Z;
        double horizontal = Math.Sqrt((dx * dx) + (dz * dz));
        if (horizontal < 1e-9)
        {
            return dy > 0.0 ? MathF.PI * 0.5f : dy < 0.0 ? -MathF.PI * 0.5f : 0f;
        }

        return Math.Clamp((float)Math.Atan2(dy, horizontal), -MathF.PI * 0.5f, MathF.PI * 0.5f);
    }
}

/// <summary>Акустический контекст слушателя: среда, шлем, толпа, стены, лимит голосов.</summary>
public sealed class ProximityAudioContext
{
    /// <summary>Позиция слушателя.</summary>
    public AudioPoint ListenerPosition { get; set; }

    /// <summary>Поворот слушателя (рад, 0 — вперёд по +Z).</summary>
    public float ListenerYawRad { get; set; }

    /// <summary>Надет ли шлем (глушит внешние голоса).</summary>
    public bool HelmetOn { get; set; }

    /// <summary>Вакуум/космос: воздушный звук не распространяется.</summary>
    public bool InVacuum { get; set; }

    /// <summary>Окклюзия 0…1 (стены, перегородки, корпус).</summary>
    public float Occlusion { get; set; }

    /// <summary>Число стен между слушателем и источником (0…8).</summary>
    public int WallCount { get; set; }

    /// <summary>Число людей вокруг (маскировка толпой, 0…128).</summary>
    public int CrowdCount { get; set; }

    /// <summary>Фоновый шум, дБ (0…120).</summary>
    public int AmbientNoiseDb { get; set; } = 40;

    /// <summary>Максимум одновременно слышимых голосов.</summary>
    public int MaxVoices { get; set; } = 4;

    /// <summary>Опорная дистанция, м (на ней усиление 1).</summary>
    public float ReferenceDistanceMeters { get; set; } = 1.5f;

    /// <summary>Нормализует контекст.</summary>
    public void Normalize()
    {
        ListenerYawRad = AudioPoint.NormalizeRadians(ListenerYawRad);
        Occlusion = Math.Clamp(float.IsFinite(Occlusion) ? Occlusion : 0f, 0f, 1f);
        WallCount = Math.Clamp(WallCount, 0, 8);
        CrowdCount = Math.Clamp(CrowdCount, 0, 128);
        AmbientNoiseDb = Math.Clamp(AmbientNoiseDb, 0, 120);
        MaxVoices = Math.Clamp(MaxVoices, 1, 16);
        ReferenceDistanceMeters = Math.Clamp(
            float.IsFinite(ReferenceDistanceMeters) ? ReferenceDistanceMeters : 1.5f,
            0.25f,
            10f);
    }
}

/// <summary>Источник голоса: кто, где и как громко говорит.</summary>
public sealed class ProximityVoiceSource
{
    /// <summary>Идентификатор говорящего.</summary>
    public ulong SpeakerId { get; set; }

    /// <summary>Позиция говорящего.</summary>
    public AudioPoint Position { get; set; }

    /// <summary>Громкость речи.</summary>
    public SpeechVolume Volume { get; set; } = SpeechVolume.Normal;

    /// <summary>Важность голоса 0…1000 (сюжетный NPC, охрана, торговец).</summary>
    public int Importance { get; set; } = 500;

    /// <summary>Идёт ли голос по радио (не глушится вакуумом и стенами).</summary>
    public bool Radio { get; set; }

    /// <summary>Понимание языка 0…1000 (влияет на приоритет субтитров).</summary>
    public int LanguageUnderstanding { get; set; } = 1000;

    /// <summary>Нормализует источник.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Volume))
        {
            Volume = SpeechVolume.Normal;
        }

        Importance = Math.Clamp(Importance, 0, 1000);
        LanguageUnderstanding = Math.Clamp(LanguageUnderstanding, 0, 1000);
    }
}

/// <summary>Результат расчёта слышимости одного голоса (данные для HRTF-спатиализатора).</summary>
public sealed class ProximityVoiceResult
{
    /// <summary>Идентификатор говорящего.</summary>
    public ulong SpeakerId { get; set; }

    /// <summary>Дистанция, м.</summary>
    public float DistanceMeters { get; set; }

    /// <summary>Азимут относительно слушателя, рад.</summary>
    public float AzimuthRad { get; set; }

    /// <summary>Возвышение, рад.</summary>
    public float ElevationRad { get; set; }

    /// <summary>Линейное усиление тракта 0…2.</summary>
    public float Gain { get; set; }

    /// <summary>Усиление в дБ (для отладки/микшера).</summary>
    public float GainDb => Gain > 1e-6f ? 20f * MathF.Log10(Gain) : -120f;

    /// <summary>Слышимость 0…1000.</summary>
    public int AudibilityPermille { get; set; }

    /// <summary>Срез ФНЧ тракта, Гц (≤ 0 — без фильтра).</summary>
    public float LowPassHz { get; set; }

    /// <summary>Разборчивость.</summary>
    public AudioClarity Clarity { get; set; }

    /// <summary>Приоритет голоса 0…1000.</summary>
    public int Priority { get; set; }

    /// <summary>Слышен ли голос.</summary>
    public bool Audible { get; set; }

    /// <summary>Идёт ли голос по радио.</summary>
    public bool ViaRadio { get; set; }

    /// <summary>Итоговая окклюзия 0…1.</summary>
    public float Occlusion { get; set; }
}

/// <summary>План слышимых голосов: приоритетный список и число подавленных.</summary>
public sealed class ProximityAudioPlan
{
    /// <summary>Слышимые голоса по убыванию приоритета.</summary>
    public List<ProximityVoiceResult> Voices { get; set; } = new();

    /// <summary>Сколько слышимых голосов подавлено лимитом.</summary>
    public int SuppressedCount { get; set; }
}

/// <summary>
/// Модель слышимости разговоров NPC: дистанция, стены/окклюзия, вакуум, шлем, толпа,
/// HRTF-параметры (азимут/высота/дистанция/усиление/фильтр) и приоритеты голосов.
/// </summary>
/// <remarks>
/// <para>
/// Реального аудио нет: модель отдаёт параметры, которые будущий звуковой слой передаст
/// в <c>HrtfSpatializer.Compute</c> (азимут/высота/дистанция/усиление/ФНЧ). В вакууме
/// воздушный голос почти не слышен, но радио и бортовые каналы проходят; шлем глушит
/// внешние голоса и срезает ВЧ; толпа поднимает шумовой порог и снижает разборчивость.
/// </para>
/// <para>Все функции чистые, NaN/∞ нормализуются в безопасные значения.</para>
/// </remarks>
public static class ProximityAudioModel
{
    /// <summary>Порог слышимости 0…1000.</summary>
    public const int AudibleThresholdPermille = 60;

    private const float DefaultLowPassHz = 16000f;
    private const float HelmetLowPassHz = 2600f;
    private const float VacuumLowPassHz = 280f;
    private const float RadioLowPassHz = 6000f;

    /// <summary>Рассчитывает слышимость голоса.</summary>
    /// <param name="source">Источник голоса.</param>
    /// <param name="context">Акустический контекст.</param>
    /// <exception cref="ArgumentNullException">Если источник или контекст равны <see langword="null"/>.</exception>
    public static ProximityVoiceResult EvaluateVoice(
        ProximityVoiceSource source,
        ProximityAudioContext context)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(context);
        source.Normalize();
        context.Normalize();

        double rawDistance = AudioPoint.Distance(context.ListenerPosition, source.Position);
        float distance = (float)Math.Clamp(rawDistance, 0.1, 10000.0);
        float volume = VolumeGain(source.Volume);
        float gain = volume * (context.ReferenceDistanceMeters / distance);
        float lowPass = DefaultLowPassHz;
        float occlusion = context.Occlusion;

        if (source.Radio)
        {
            gain *= 0.95f;
            lowPass = Math.Min(lowPass, RadioLowPassHz);
            occlusion *= 0.1f;
        }
        else
        {
            if (context.WallCount > 0)
            {
                gain *= MathF.Pow(0.72f, context.WallCount);
                lowPass *= MathF.Pow(0.86f, context.WallCount);
            }

            gain *= 1f - (0.65f * occlusion);
            lowPass *= 1f - (0.55f * occlusion);

            if (context.InVacuum)
            {
                gain *= 0.002f;
                lowPass = Math.Min(lowPass, VacuumLowPassHz);
            }

            if (context.HelmetOn)
            {
                gain *= 0.6f;
                lowPass = Math.Min(lowPass, HelmetLowPassHz);
            }
        }

        gain = Math.Clamp(gain, 0f, 2f);
        lowPass = Math.Clamp(lowPass, 120f, DefaultLowPassHz);

        float noiseDb = context.AmbientNoiseDb + (context.CrowdCount * 0.35f);
        float speechDb = gain > 1e-6f ? 60f + (20f * MathF.Log10(gain)) : -120f;
        float snr = speechDb - noiseDb;
        int audibility = (int)Math.Clamp((snr + 15f) * 20f, 0f, 1000f);
        audibility = Math.Min(audibility, (int)Math.Clamp(gain * 1000f, 0f, 1000f));

        int understanding = source.LanguageUnderstanding;
        int priority = (int)Math.Clamp(
            (audibility * (300 + source.Importance)) / 1300f,
            0f,
            1000f);
        priority = Math.Clamp((priority * (400 + understanding)) / 1400, 0, 1000);
        AudioClarity clarity = ResolveClarity(audibility, lowPass);

        return new ProximityVoiceResult
        {
            SpeakerId = source.SpeakerId,
            DistanceMeters = distance,
            AzimuthRad = AudioPoint.BearingRadians(context.ListenerPosition, context.ListenerYawRad, source.Position),
            ElevationRad = AudioPoint.ElevationRadians(context.ListenerPosition, source.Position),
            Gain = gain,
            AudibilityPermille = audibility,
            LowPassHz = lowPass,
            Clarity = clarity,
            Priority = priority,
            Audible = clarity != AudioClarity.Silent && audibility >= AudibleThresholdPermille,
            ViaRadio = source.Radio,
            Occlusion = occlusion,
        };
    }

    /// <summary>Строит приоритетный план слышимых голосов.</summary>
    /// <param name="sources">Источники голосов.</param>
    /// <param name="context">Акустический контекст (задаёт лимит голосов).</param>
    /// <exception cref="ArgumentNullException">Если источники или контекст равны <see langword="null"/>.</exception>
    public static ProximityAudioPlan Evaluate(
        IReadOnlyList<ProximityVoiceSource> sources,
        ProximityAudioContext context)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(context);
        context.Normalize();
        var results = new List<ProximityVoiceResult>(sources.Count);
        for (int i = 0; i < sources.Count; i++)
        {
            ProximityVoiceSource? source = sources[i];
            if (source is null)
            {
                continue;
            }

            ProximityVoiceResult result = EvaluateVoice(source, context);
            if (result.Audible)
            {
                results.Add(result);
            }
        }

        results.Sort(static (left, right) =>
        {
            int byPriority = right.Priority.CompareTo(left.Priority);
            if (byPriority != 0)
            {
                return byPriority;
            }

            int byDistance = left.DistanceMeters.CompareTo(right.DistanceMeters);
            return byDistance != 0 ? byDistance : left.SpeakerId.CompareTo(right.SpeakerId);
        });

        var plan = new ProximityAudioPlan();
        for (int i = 0; i < results.Count; i++)
        {
            if (i < context.MaxVoices)
            {
                plan.Voices.Add(results[i]);
            }
            else
            {
                plan.SuppressedCount++;
            }
        }

        return plan;
    }

    /// <summary>Линейное усиление для громкости речи.</summary>
    /// <param name="volume">Громкость.</param>
    public static float VolumeGain(SpeechVolume volume) => volume switch
    {
        SpeechVolume.Whisper => 0.35f,
        SpeechVolume.Quiet => 0.6f,
        SpeechVolume.Loud => 1.6f,
        SpeechVolume.Shout => 2.4f,
        _ => 1f,
    };

    /// <summary>Определяет разборчивость по слышимости и срезу ФНЧ.</summary>
    /// <param name="audibilityPermille">Слышимость 0…1000.</param>
    /// <param name="lowPassHz">Срез ФНЧ, Гц.</param>
    public static AudioClarity ResolveClarity(int audibilityPermille, float lowPassHz)
    {
        int audibility = Math.Clamp(audibilityPermille, 0, 1000);
        float lowPass = float.IsFinite(lowPassHz) ? lowPassHz : 0f;
        if (audibility < AudibleThresholdPermille || lowPass < 150f)
        {
            return AudioClarity.Silent;
        }

        if (audibility < 250)
        {
            return AudioClarity.Unintelligible;
        }

        if (audibility < 500 || lowPass < 1800f)
        {
            return AudioClarity.Muffled;
        }

        return audibility < 750 ? AudioClarity.Dull : AudioClarity.Clear;
    }
}