using System;

namespace DarkSpace.Core.Audio;

/// <summary>Физическая среда прослушивания (где находится слушатель и как распространяется звук).</summary>
public enum AcousticSpace
{
    /// <summary>Космический вакуум: воздушного звука нет, слышны только корпус, радио и борт.</summary>
    Vacuum,

    /// <summary>Кабина корабля с атмосферой: внутренние звуки идут полным спектром, внешние — через корпус.</summary>
    Cockpit,

    /// <summary>Внутренние помещения станции/дока: воздух + заметная реверберация.</summary>
    StationInterior,

    /// <summary>Открытая атмосфера планеты: полный воздушный звук, слабое эхо.</summary>
    PlanetAtmosphere,

    /// <summary>Подводная среда: приглушение ВЧ, сдвиг скорости звука (~1480 м/с), гулкая реверберация.</summary>
    Underwater,
}

/// <summary>Маршрут (шина) распространения звука от источника к слушателю.</summary>
public enum SoundRoute
{
    /// <summary>Воздушный/атмосферный звук: в вакууме не распространяется (Gain = 0).</summary>
    Airborne,

    /// <summary>Структурные колебания корпуса: в вакууме «глухой» ФНЧ ~200–600 Гц + резонанс.</summary>
    HullStructural,

    /// <summary>Радио/шина экипажа: идёт напрямую, вакуумом не глушится.</summary>
    Radio,

    /// <summary>Бортовые системы и UI: идёт напрямую, вакуумом не глушится.</summary>
    Onboard,
}

/// <summary>
/// Параметры передачи звука для конкретной среды и маршрута (чистые данные, без состояния).
/// </summary>
/// <remarks>
/// <see cref="LowPassHz"/> ≤ 0 и <see cref="HighPassHz"/> ≤ 0 означают «без фильтра»;
/// <see cref="ReverbWet"/> = 0 — без реверберации. <see cref="SpeedOfSoundMps"/> = 0 —
/// мгновенная передача (радио/борт/корпус без задержки распространения).
/// </remarks>
public readonly struct AcousticTransmission
{
    /// <summary>Линейное усиление тракта 0..1 (0 — звук не слышен).</summary>
    public float Gain { get; init; }

    /// <summary>Срез ФНЧ (2 полюса), Гц; ≤ 0 — фильтр выключен.</summary>
    public float LowPassHz { get; init; }

    /// <summary>Срез ФВЧ (1 полюс), Гц; ≤ 0 — фильтр выключен.</summary>
    public float HighPassHz { get; init; }

    /// <summary>Центральная частота резонанса корпуса/среды, Гц.</summary>
    public float ResonanceHz { get; init; }

    /// <summary>Усиление резонанса, дБ (0 — выключен).</summary>
    public float ResonanceDb { get; init; }

    /// <summary>Доля влажного сигнала реверберации 0..1 (0 — без реверба).</summary>
    public float ReverbWet { get; init; }

    /// <summary>Обратная связь комб-фильтров реверба (0.7..0.88).</summary>
    public float ReverbFeedback { get; init; }

    /// <summary>Срез демпфирующего ФНЧ в петле реверба, Гц.</summary>
    public float ReverbDampingHz { get; init; }

    /// <summary>Скорость звука в среде, м/с (0 — мгновенно, без задержки).</summary>
    public float SpeedOfSoundMps { get; init; }

    /// <summary>Слышен ли звук вообще (усиление выше порога −80 дБ).</summary>
    public bool IsAudible => Gain > 0.0001f;

    /// <summary>Усиление тракта в dBFS (для тишины — −120).</summary>
    public float GainDb => Gain > 1e-6f ? 20f * MathF.Log10(Gain) : -120f;

    /// <summary>Полная тишина (звук не проходит).</summary>
    public static AcousticTransmission Silent => new() { Gain = 0f };

    /// <summary>Прямой тракт: усиление 1, без фильтров, реверба и задержки.</summary>
    public static AcousticTransmission Direct => new() { Gain = 1f };
}

/// <summary>
/// Модель акустической среды: коэффициенты передачи/приглушения/реверберации/скорости звука
/// и физически достоверная маршрутизация в вакууме.
/// </summary>
/// <remarks>
/// <para>
/// В вакууме (<see cref="AcousticSpace.Vacuum"/>) воздушный звук (<see cref="SoundRoute.Airborne"/>)
/// не слышен (<see cref="AcousticTransmission.Gain"/> = 0), но внешние события доходят до пилота
/// как структурные колебания корпуса (<see cref="SoundRoute.HullStructural"/>): «глухой» вид
/// с ФНЧ 200–600 Гц, небольшим резонансом и лёгким «подводным» хвостом. Радио и бортовые
/// системы (<see cref="SoundRoute.Radio"/>, <see cref="SoundRoute.Onboard"/>) идут напрямую и
/// вакуумом не глушатся. Внутри кабины/станции/атмосферы внутренние источники — полный спектр
/// (с реверберацией помещения для станции) и HRTF.
/// </para>
/// <para>Все пресеты неизменяемы и детерминированы; методы класса чистые.</para>
/// </remarks>
public sealed class AcousticEnvironment
{
    private const float AirSpeedMps = 343f;
    private const float WaterSpeedMps = 1480f;
    private const float VacuumHullLowPassHz = 320f;
    private const float VacuumHullResonanceHz = 190f;
    private const float VacuumHullResonanceDb = 3f;
    private const float VacuumHullGain = 0.42f;
    private const float VacuumHullHighPassHz = 35f;
    private const float VacuumHullReverbWet = 0.06f;
    private const float VacuumHullReverbFeedback = 0.78f;
    private const float VacuumHullReverbDampingHz = 900f;
    private const float CockpitAirReverbWet = 0.05f;
    private const float CockpitAirReverbFeedback = 0.72f;
    private const float CockpitAirReverbDampingHz = 3500f;
    private const float CockpitHullGain = 0.5f;
    private const float CockpitHullLowPassHz = 520f;
    private const float CockpitHullResonanceHz = 180f;
    private const float CockpitHullResonanceDb = 2.5f;
    private const float CockpitHullReverbWet = 0.05f;
    private const float StationAirReverbWet = 0.16f;
    private const float StationAirReverbFeedback = 0.84f;
    private const float StationAirReverbDampingHz = 2800f;
    private const float StationHullGain = 0.35f;
    private const float StationHullLowPassHz = 380f;
    private const float StationHullResonanceHz = 170f;
    private const float StationHullResonanceDb = 3f;
    private const float StationHullHighPassHz = 32f;
    private const float StationHullReverbWet = 0.1f;
    private const float StationHullReverbFeedback = 0.8f;
    private const float StationHullReverbDampingHz = 1400f;
    private const float PlanetAirReverbWet = 0.03f;
    private const float PlanetAirReverbFeedback = 0.7f;
    private const float PlanetAirReverbDampingHz = 4000f;
    private const float PlanetHullGain = 0.45f;
    private const float PlanetHullLowPassHz = 560f;
    private const float PlanetHullResonanceHz = 200f;
    private const float PlanetHullResonanceDb = 2f;
    private const float PlanetHullReverbWet = 0.04f;
    private const float PlanetHullReverbFeedback = 0.7f;
    private const float PlanetHullReverbDampingHz = 2000f;
    private const float UnderwaterAirGain = 0.85f;
    private const float UnderwaterAirLowPassHz = 800f;
    private const float UnderwaterAirHighPassHz = 70f;
    private const float UnderwaterAirReverbWet = 0.22f;
    private const float UnderwaterAirReverbFeedback = 0.86f;
    private const float UnderwaterAirReverbDampingHz = 1200f;
    private const float UnderwaterHullGain = 0.6f;
    private const float UnderwaterHullLowPassHz = 420f;
    private const float UnderwaterHullResonanceHz = 160f;
    private const float UnderwaterHullResonanceDb = 4f;
    private const float UnderwaterHullReverbWet = 0.15f;
    private const float UnderwaterHullReverbFeedback = 0.82f;
    private const float UnderwaterHullReverbDampingHz = 900f;
    private const float HullHighPassHz = 35f;

    private static readonly AcousticEnvironment VacuumInstance = new(AcousticSpace.Vacuum);
    private static readonly AcousticEnvironment CockpitInstance = new(AcousticSpace.Cockpit);
    private static readonly AcousticEnvironment StationInstance = new(AcousticSpace.StationInterior);
    private static readonly AcousticEnvironment PlanetInstance = new(AcousticSpace.PlanetAtmosphere);
    private static readonly AcousticEnvironment UnderwaterInstance = new(AcousticSpace.Underwater);

    private AcousticEnvironment(AcousticSpace space)
    {
        Space = space;
    }

    /// <summary>Тип среды.</summary>
    public AcousticSpace Space { get; }

    /// <summary>Скорость звука в среде, м/с (0 в вакууме).</summary>
    public float SpeedOfSoundMps => Space switch
    {
        AcousticSpace.Vacuum => 0f,
        AcousticSpace.Underwater => WaterSpeedMps,
        _ => AirSpeedMps,
    };

    /// <summary>Вакуум ли это (воздушный звук снаружи не распространяется).</summary>
    public bool IsVacuum => Space == AcousticSpace.Vacuum;

    /// <summary>Пресет вакуума.</summary>
    public static AcousticEnvironment Vacuum => VacuumInstance;

    /// <summary>Пресет кабины корабля.</summary>
    public static AcousticEnvironment Cockpit => CockpitInstance;

    /// <summary>Пресет помещений станции/дока.</summary>
    public static AcousticEnvironment StationInterior => StationInstance;

    /// <summary>Пресет открытой атмосферы планеты.</summary>
    public static AcousticEnvironment PlanetAtmosphere => PlanetInstance;

    /// <summary>Пресет подводной среды.</summary>
    public static AcousticEnvironment Underwater => UnderwaterInstance;

    /// <summary>Возвращает неизменяемый пресет среды по типу.</summary>
    /// <param name="space">Тип среды.</param>
    public static AcousticEnvironment ForSpace(AcousticSpace space) => space switch
    {
        AcousticSpace.Vacuum => VacuumInstance,
        AcousticSpace.Cockpit => CockpitInstance,
        AcousticSpace.StationInterior => StationInstance,
        AcousticSpace.PlanetAtmosphere => PlanetInstance,
        AcousticSpace.Underwater => UnderwaterInstance,
        _ => VacuumInstance,
    };

    /// <summary>
    /// Сопоставляет логическое состояние звука со средой: полёт — вакуум, док — станция,
    /// планета/меню — открытый воздух, под водой — вода; неизвестное состояние — вакуум.
    /// </summary>
    /// <param name="state">Логическое состояние звуковой картины.</param>
    public static AcousticEnvironment ForState(AudioState state) => state switch
    {
        AudioState.Flight => VacuumInstance,
        AudioState.Docked => StationInstance,
        AudioState.Planet => PlanetInstance,
        AudioState.Menu => PlanetInstance,
        AudioState.Underwater => UnderwaterInstance,
        _ => VacuumInstance,
    };

    /// <summary>
    /// Возвращает параметры передачи для маршрута в этой среде (детерминированно, без состояния).
    /// </summary>
    /// <param name="route">Маршрут распространения звука.</param>
    /// <param name="distanceMeters">Дистанция до источника, м (не влияет на коэффициенты, оставлено для расширения).</param>
    public AcousticTransmission Resolve(SoundRoute route, float distanceMeters = 0f)
    {
        _ = distanceMeters;
        switch (route)
        {
            case SoundRoute.Radio:
                return new AcousticTransmission { Gain = 1f, SpeedOfSoundMps = 0f };
            case SoundRoute.Onboard:
                return new AcousticTransmission { Gain = 1f, SpeedOfSoundMps = 0f };
            case SoundRoute.HullStructural:
                return ResolveHull();
            default:
                return ResolveAirborne();
        }
    }

    /// <summary>
    /// Задержка распространения звука на дистанции (0 в вакууме/для радио/борта).
    /// </summary>
    /// <param name="distanceMeters">Дистанция, м (отрицательные/NaN трактуются как 0).</param>
    public float PropagationDelaySeconds(float distanceMeters)
    {
        float speed = SpeedOfSoundMps;
        if (speed <= 0f || !float.IsFinite(distanceMeters) || distanceMeters <= 0f)
        {
            return 0f;
        }

        return distanceMeters / speed;
    }

    /// <summary>
    /// Применяет параметры передачи к буферу (усиление, ФНЧ/ФВЧ, резонанс, реверберация) и
    /// возвращает новый буфер того же формата. Детерминированно; при <c>Gain = 0</c> — тишина.
    /// </summary>
    /// <param name="source">Исходный буфер (моно или стерео).</param>
    /// <param name="transmission">Параметры тракта из <see cref="Resolve"/>.</param>
    /// <returns>Новый обработанный буфер.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> равен null.</exception>
    public static PcmBuffer Apply(PcmBuffer source, in AcousticTransmission transmission)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!transmission.IsAudible)
        {
            return PcmBuffer.Silence(source.SampleRate, source.Channels, source.Frames);
        }

        int frames = source.Frames;
        var left = new float[frames];
        var right = source.IsStereo ? new float[frames] : null;
        Array.Copy(source.Left, left, frames);
        if (right != null)
        {
            Array.Copy(source.Right, right, frames);
        }

        ProcessChannel(left, frames, source.SampleRate, transmission, 0);
        if (right != null)
        {
            ProcessChannel(right, frames, source.SampleRate, transmission, 23);
        }

        return new PcmBuffer(source.SampleRate, source.Channels, left, right);
    }

    private AcousticTransmission ResolveAirborne()
    {
        switch (Space)
        {
            case AcousticSpace.Vacuum:
                // В вакууме нет среды для механических волн давления: воздушный звук не доходит.
                return AcousticTransmission.Silent;
            case AcousticSpace.Cockpit:
                return new AcousticTransmission
                {
                    Gain = 1f,
                    ReverbWet = CockpitAirReverbWet,
                    ReverbFeedback = CockpitAirReverbFeedback,
                    ReverbDampingHz = CockpitAirReverbDampingHz,
                    SpeedOfSoundMps = AirSpeedMps,
                };
            case AcousticSpace.StationInterior:
                return new AcousticTransmission
                {
                    Gain = 1f,
                    ReverbWet = StationAirReverbWet,
                    ReverbFeedback = StationAirReverbFeedback,
                    ReverbDampingHz = StationAirReverbDampingHz,
                    SpeedOfSoundMps = AirSpeedMps,
                };
            case AcousticSpace.Underwater:
                return new AcousticTransmission
                {
                    Gain = UnderwaterAirGain,
                    LowPassHz = UnderwaterAirLowPassHz,
                    HighPassHz = UnderwaterAirHighPassHz,
                    ReverbWet = UnderwaterAirReverbWet,
                    ReverbFeedback = UnderwaterAirReverbFeedback,
                    ReverbDampingHz = UnderwaterAirReverbDampingHz,
                    SpeedOfSoundMps = WaterSpeedMps,
                };
            default:
                return new AcousticTransmission
                {
                    Gain = 1f,
                    ReverbWet = PlanetAirReverbWet,
                    ReverbFeedback = PlanetAirReverbFeedback,
                    ReverbDampingHz = PlanetAirReverbDampingHz,
                    SpeedOfSoundMps = AirSpeedMps,
                };
        }
    }

    private AcousticTransmission ResolveHull()
    {
        switch (Space)
        {
            case AcousticSpace.Cockpit:
                return new AcousticTransmission
                {
                    Gain = CockpitHullGain,
                    LowPassHz = CockpitHullLowPassHz,
                    HighPassHz = HullHighPassHz,
                    ResonanceHz = CockpitHullResonanceHz,
                    ResonanceDb = CockpitHullResonanceDb,
                    ReverbWet = CockpitHullReverbWet,
                    ReverbFeedback = CockpitAirReverbFeedback,
                    ReverbDampingHz = CockpitAirReverbDampingHz,
                    SpeedOfSoundMps = 0f,
                };
            case AcousticSpace.StationInterior:
                return new AcousticTransmission
                {
                    Gain = StationHullGain,
                    LowPassHz = StationHullLowPassHz,
                    HighPassHz = StationHullHighPassHz,
                    ResonanceHz = StationHullResonanceHz,
                    ResonanceDb = StationHullResonanceDb,
                    ReverbWet = StationHullReverbWet,
                    ReverbFeedback = StationHullReverbFeedback,
                    ReverbDampingHz = StationHullReverbDampingHz,
                    SpeedOfSoundMps = 0f,
                };
            case AcousticSpace.Underwater:
                return new AcousticTransmission
                {
                    Gain = UnderwaterHullGain,
                    LowPassHz = UnderwaterHullLowPassHz,
                    HighPassHz = HullHighPassHz,
                    ResonanceHz = UnderwaterHullResonanceHz,
                    ResonanceDb = UnderwaterHullResonanceDb,
                    ReverbWet = UnderwaterHullReverbWet,
                    ReverbFeedback = UnderwaterHullReverbFeedback,
                    ReverbDampingHz = UnderwaterHullReverbDampingHz,
                    SpeedOfSoundMps = WaterSpeedMps,
                };
            case AcousticSpace.PlanetAtmosphere:
                return new AcousticTransmission
                {
                    Gain = PlanetHullGain,
                    LowPassHz = PlanetHullLowPassHz,
                    HighPassHz = HullHighPassHz,
                    ResonanceHz = PlanetHullResonanceHz,
                    ResonanceDb = PlanetHullResonanceDb,
                    ReverbWet = PlanetHullReverbWet,
                    ReverbFeedback = PlanetHullReverbFeedback,
                    ReverbDampingHz = PlanetHullReverbDampingHz,
                    SpeedOfSoundMps = AirSpeedMps,
                };
            default:
                return new AcousticTransmission
                {
                    Gain = VacuumHullGain,
                    LowPassHz = VacuumHullLowPassHz,
                    HighPassHz = VacuumHullHighPassHz,
                    ResonanceHz = VacuumHullResonanceHz,
                    ResonanceDb = VacuumHullResonanceDb,
                    ReverbWet = VacuumHullReverbWet,
                    ReverbFeedback = VacuumHullReverbFeedback,
                    ReverbDampingHz = VacuumHullReverbDampingHz,
                    SpeedOfSoundMps = 0f,
                };
        }
    }

    private static void ProcessChannel(
        float[] data,
        int frames,
        int sampleRate,
        in AcousticTransmission transmission,
        int reverbChannelOffset)
    {
        float gain = float.IsFinite(transmission.Gain) ? Math.Clamp(transmission.Gain, 0f, 4f) : 0f;
        bool lowPass = float.IsFinite(transmission.LowPassHz) && transmission.LowPassHz > 0f;
        bool highPass = float.IsFinite(transmission.HighPassHz) && transmission.HighPassHz > 0f;
        double lpAlpha = lowPass ? OnePoleAlpha(sampleRate, transmission.LowPassHz) : 0.0;
        double hpAlpha = highPass ? OnePoleAlpha(sampleRate, transmission.HighPassHz) : 0.0;
        double lp1 = 0.0;
        double lp2 = 0.0;
        double hpState = 0.0;

        bool resonance = float.IsFinite(transmission.ResonanceDb)
            && MathF.Abs(transmission.ResonanceDb) > 0.001f
            && float.IsFinite(transmission.ResonanceHz)
            && transmission.ResonanceHz > 0f;
        PeakingBiquad peaking = default;
        if (resonance)
        {
            peaking.SetPeaking(sampleRate, transmission.ResonanceHz, 1.2f, transmission.ResonanceDb);
        }

        bool reverb = float.IsFinite(transmission.ReverbWet) && transmission.ReverbWet > 0.0001f && frames > 0;
        SchroederReverb? reverbInstance = null;
        float wet = 0f;
        if (reverb)
        {
            float feedback = float.IsFinite(transmission.ReverbFeedback)
                ? Math.Clamp(transmission.ReverbFeedback, 0.5f, 0.92f)
                : 0.78f;
            float damping = float.IsFinite(transmission.ReverbDampingHz) && transmission.ReverbDampingHz > 0f
                ? transmission.ReverbDampingHz
                : 2500f;
            wet = Math.Clamp(transmission.ReverbWet, 0f, 0.5f);
            reverbInstance = new SchroederReverb(sampleRate, feedback, reverbChannelOffset, damping);
        }

        for (int i = 0; i < frames; i++)
        {
            double v = data[i];
            if (!double.IsFinite(v))
            {
                v = 0.0;
            }

            if (lowPass)
            {
                lp1 += lpAlpha * (v - lp1);
                lp2 += lpAlpha * (lp1 - lp2);
                v = lp2;
            }

            if (highPass)
            {
                hpState += hpAlpha * (v - hpState);
                v -= hpState;
            }

            if (resonance)
            {
                v = peaking.Process(v);
            }

            v *= gain;
            if (reverbInstance != null)
            {
                float dry = double.IsFinite(v) ? (float)v : 0f;
                v = dry + (reverbInstance.Process(dry) * wet);
            }

            data[i] = double.IsFinite(v) ? (float)v : 0f;
        }
    }

    private static double OnePoleAlpha(int sampleRate, float cutoffHz)
    {
        double fs = sampleRate > 0 ? sampleRate : 44100.0;
        double fc = Math.Clamp(cutoffHz, 10.0, fs * 0.49);
        return 1.0 - Math.Exp(-2.0 * Math.PI * fc / fs);
    }
}
