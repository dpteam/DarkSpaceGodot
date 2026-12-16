using System;
using System.Text.Json.Serialization;
using DarkSpace.Core.Exotic;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Детерминированный профиль мерцания и вспышек звезды (данные для модуляции её света во времени).
/// </summary>
/// <remarks>
/// <para>
/// Не содержит состояния и ГПСЧ: модуляция — сумма синусоидального мерцания и периодического
/// вспышечного импульса (полуволна синуса в окне длительности <see cref="FlareDuty01"/>).
/// Значение <see cref="ModulationFactor"/> периодично по каждому компоненту и всегда положительно.
/// </para>
/// <para>
/// Связь с модулем экзотических объектов — только чтение данных: <see cref="FromExoticKind"/>
/// сопоставляет <see cref="ExoticObjectKind"/> (активная звезда, пульсар, магнетар) типовые
/// параметры мерцания/вспышек, не изменяя сами объекты.
/// </para>
/// </remarks>
public readonly record struct StellarActivityProfile
{
    /// <summary>Минимальный множитель модуляции (свет не гаснет полностью).</summary>
    public const double MinimumFactor = 0.05;

    /// <summary>Максимальная допустимая амплитуда мерцания/вспышки после клампа.</summary>
    public const double MaxAmplitude01 = 10.0;

    /// <summary>Амплитуда мерцания (доля от базовой светимости, 0 — нет мерцания).</summary>
    public double FlickerAmplitude01 { get; init; }

    /// <summary>Период мерцания, с (≤ 0 — компонента отключена).</summary>
    public double FlickerPeriodSeconds { get; init; }

    /// <summary>Начальная фаза мерцания 0..1.</summary>
    public double FlickerPhase01 { get; init; }

    /// <summary>Амплитуда вспышки (добавка к базовой светимости в пике, 0 — вспышек нет).</summary>
    public double FlareAmplitude01 { get; init; }

    /// <summary>Период повторения вспышек, с (≤ 0 — компонента отключена).</summary>
    public double FlarePeriodSeconds { get; init; }

    /// <summary>Начальная фаза цикла вспышек 0..1.</summary>
    public double FlarePhase01 { get; init; }

    /// <summary>Скважность вспышки: доля периода, которую занимает импульс, 0..1.</summary>
    public double FlareDuty01 { get; init; }

    /// <summary>Спокойная звезда без мерцания и вспышек.</summary>
    public static StellarActivityProfile Quiet => default;

    /// <summary>Активная звезда главной последовательности: слабое мерцание и периодические вспышки.</summary>
    public static StellarActivityProfile ActiveStar => new()
    {
        FlickerAmplitude01 = 0.04,
        FlickerPeriodSeconds = 900.0,
        FlickerPhase01 = 0.0,
        FlareAmplitude01 = 0.6,
        FlarePeriodSeconds = 5400.0,
        FlarePhase01 = 0.0,
        FlareDuty01 = 0.02,
    };

    /// <summary>Пульсар: периодическая модуляция с периодом вращения.</summary>
    /// <param name="spinPeriodSeconds">Период вращения, с.</param>
    public static StellarActivityProfile Pulsar(double spinPeriodSeconds) => new()
    {
        FlickerAmplitude01 = 0.35,
        FlickerPeriodSeconds = spinPeriodSeconds,
        FlickerPhase01 = 0.0,
        FlareAmplitude01 = 0.0,
        FlarePeriodSeconds = 0.0,
        FlarePhase01 = 0.0,
        FlareDuty01 = 0.0,
    };

    /// <summary>
    /// Типовой профиль активности по виду экзотического объекта (только данные, без изменения объекта).
    /// </summary>
    /// <param name="kind">Вид экзотического объекта.</param>
    public static StellarActivityProfile FromExoticKind(ExoticObjectKind kind) => kind switch
    {
        ExoticObjectKind.ActiveStar => ActiveStar,
        ExoticObjectKind.Pulsar => Pulsar(0.5),
        ExoticObjectKind.Magnetar => new StellarActivityProfile
        {
            FlickerAmplitude01 = 0.25,
            FlickerPeriodSeconds = 2.0,
            FlickerPhase01 = 0.0,
            FlareAmplitude01 = 0.9,
            FlarePeriodSeconds = 7200.0,
            FlarePhase01 = 0.0,
            FlareDuty01 = 0.01,
        },
        ExoticObjectKind.QuarkStar => new StellarActivityProfile
        {
            FlickerAmplitude01 = 0.08,
            FlickerPeriodSeconds = 12.0,
            FlickerPhase01 = 0.0,
            FlareAmplitude01 = 0.2,
            FlarePeriodSeconds = 3600.0,
            FlarePhase01 = 0.0,
            FlareDuty01 = 0.015,
        },
        _ => Quiet,
    };

    /// <summary>Истина, если профиль не даёт ни мерцания, ни вспышек.</summary>
    [JsonIgnore]
    public bool IsQuiet
        => !(FlickerAmplitude01 > 0.0 && FlickerPeriodSeconds > 0.0)
            && !(FlareAmplitude01 > 0.0 && FlarePeriodSeconds > 0.0 && FlareDuty01 > 0.0);

    /// <summary>
    /// Множитель светимости звезды в момент <paramref name="timeSeconds"/> (1 — спокойная звезда).
    /// </summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public double ModulationFactor(double timeSeconds)
    {
        double t = double.IsFinite(timeSeconds) ? timeSeconds : 0.0;
        double factor = 1.0;

        if (FlickerAmplitude01 > 0.0 && FlickerPeriodSeconds > 0.0 && double.IsFinite(FlickerAmplitude01) && double.IsFinite(FlickerPeriodSeconds))
        {
            double phase = LightingMath.Fraction((t / FlickerPeriodSeconds) + FlickerPhase01);
            factor += Math.Clamp(FlickerAmplitude01, 0.0, MaxAmplitude01) * Math.Sin(Math.Tau * phase);
        }

        if (FlareAmplitude01 > 0.0 && FlarePeriodSeconds > 0.0 && FlareDuty01 > 0.0
            && double.IsFinite(FlareAmplitude01) && double.IsFinite(FlarePeriodSeconds) && double.IsFinite(FlareDuty01))
        {
            double duty = Math.Clamp(FlareDuty01, 0.0, 1.0);
            double phase = LightingMath.Fraction((t / FlarePeriodSeconds) + FlarePhase01);
            if (phase < duty)
            {
                double pulse = Math.Sin(Math.PI * phase / duty);
                factor += Math.Clamp(FlareAmplitude01, 0.0, MaxAmplitude01) * Math.Max(0.0, pulse);
            }
        }

        return Math.Max(MinimumFactor, factor);
    }

    /// <summary>Возвращает копию с конечными и допустимыми значениями полей.</summary>
    public StellarActivityProfile Clamped()
    {
        return new StellarActivityProfile
        {
            FlickerAmplitude01 = LightingMath.ClampFinite(FlickerAmplitude01, 0.0, MaxAmplitude01, 0.0),
            FlickerPeriodSeconds = LightingMath.ClampFinite(FlickerPeriodSeconds, 0.0, 1.0e12, 0.0),
            FlickerPhase01 = LightingMath.ClampFinite(FlickerPhase01, 0.0, 1.0, 0.0),
            FlareAmplitude01 = LightingMath.ClampFinite(FlareAmplitude01, 0.0, MaxAmplitude01, 0.0),
            FlarePeriodSeconds = LightingMath.ClampFinite(FlarePeriodSeconds, 0.0, 1.0e12, 0.0),
            FlarePhase01 = LightingMath.ClampFinite(FlarePhase01, 0.0, 1.0, 0.0),
            FlareDuty01 = LightingMath.ClampFinite(FlareDuty01, 0.0, 1.0, 0.0),
        };
    }
}
