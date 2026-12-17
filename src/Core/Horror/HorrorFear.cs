using System;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Входные данные для расчёта страха: раса, дистанция, темнота, травмы и контрмеры.
/// </summary>
/// <remarks>
/// Все значения — чистые числа; расчёт не зависит от системных часов и культуры.
/// Настройки (<see cref="Config"/>) нормализуются внутри <see cref="HorrorFearModel.Compose"/>.
/// </remarks>
public sealed class HorrorFearInput
{
    /// <summary>Раса рядом (или <see langword="null"/>, если угроза не опознана).</summary>
    public HorrorRaceDefinition? Race { get; init; }

    /// <summary>Дистанция до угрозы, нормализованная 0..1 (0 — вплотную, 1 — далеко).</summary>
    public double Distance01 { get; init; } = 1.0;

    /// <summary>Темнота вокруг, 0..1.</summary>
    public double Darkness01 { get; init; }

    /// <summary>Есть ли источник света.</summary>
    public bool HasLight { get; init; }

    /// <summary>Игрок в укрытии.</summary>
    public bool InCover { get; init; }

    /// <summary>Игрок держит реликвию.</summary>
    public bool RelicHeld { get; init; }

    /// <summary>Уровень травм 0..100.</summary>
    public int InjuryLevel { get; init; }

    /// <summary>Накопленный стресс 0..100.</summary>
    public int Stress { get; init; }

    /// <summary>Настройки; <see langword="null"/> — по умолчанию.</summary>
    public HorrorConfig? Config { get; init; }
}

/// <summary>
/// Состояние страха игрока: полоса, пульс, дрожь, паника и штрафы к точности/скорости/дыханию.
/// </summary>
/// <remarks>
/// Значения клампятся в конструкторе; <see cref="Calm"/> — нейтральное состояние с пульсом 62.
/// </remarks>
public readonly struct FearState
{
    /// <summary>Нейтральное состояние: спокойствие и нормальный пульс.</summary>
    public static FearState Calm { get; } = new(HorrorFearBand.Calm, 62, 0, 0, false, 0, 0, 0);

    /// <summary>Создаёт состояние страха с клампами.</summary>
    /// <param name="band">Полоса страха.</param>
    /// <param name="pulseBpm">Пульс, уд/мин.</param>
    /// <param name="tremorPercent">Дрожь 0..100.</param>
    /// <param name="panicPercent">Паника 0..100.</param>
    /// <param name="hallucinating">Есть ли галлюцинации.</param>
    /// <param name="accuracyPenaltyPercent">Штраф к точности 0..100.</param>
    /// <param name="speedPenaltyPercent">Штраф к скорости 0..100.</param>
    /// <param name="breathPenaltyPercent">Штраф к дыханию 0..100.</param>
    public FearState(
        HorrorFearBand band,
        int pulseBpm,
        int tremorPercent,
        int panicPercent,
        bool hallucinating,
        int accuracyPenaltyPercent,
        int speedPenaltyPercent,
        int breathPenaltyPercent)
    {
        Band = Enum.IsDefined(typeof(HorrorFearBand), band) ? band : HorrorFearBand.Calm;
        PulseBpm = Math.Clamp(pulseBpm, 40, 200);
        TremorPercent = Math.Clamp(tremorPercent, 0, 100);
        PanicPercent = Math.Clamp(panicPercent, 0, 100);
        Hallucinating = hallucinating;
        AccuracyPenaltyPercent = Math.Clamp(accuracyPenaltyPercent, 0, 100);
        SpeedPenaltyPercent = Math.Clamp(speedPenaltyPercent, 0, 100);
        BreathPenaltyPercent = Math.Clamp(breathPenaltyPercent, 0, 100);
    }

    /// <summary>Полоса страха.</summary>
    public HorrorFearBand Band { get; }

    /// <summary>Пульс, уд/мин (40..200).</summary>
    public int PulseBpm { get; }

    /// <summary>Дрожь 0..100.</summary>
    public int TremorPercent { get; }

    /// <summary>Паника 0..100.</summary>
    public int PanicPercent { get; }

    /// <summary>Есть ли галлюцинации.</summary>
    public bool Hallucinating { get; }

    /// <summary>Штраф к точности 0..100 %.</summary>
    public int AccuracyPenaltyPercent { get; }

    /// <summary>Штраф к скорости 0..100 %.</summary>
    public int SpeedPenaltyPercent { get; }

    /// <summary>Штраф к дыханию 0..100 %.</summary>
    public int BreathPenaltyPercent { get; }

    /// <summary>Спокоен ли игрок.</summary>
    public bool IsCalm => Band == HorrorFearBand.Calm;

    /// <summary>Возвращает культуронезависимое описание состояния.</summary>
    public string Describe()
        => $"{Band}: пульс {PulseBpm}, паника {PanicPercent}, точность -{AccuracyPenaltyPercent}%";
}

/// <summary>
/// Детерминированная модель страха/рассудка: превращает близость угрозы, темноту, травмы,
/// стресс и контрмеры в <see cref="FearState"/>.
/// </summary>
/// <remarks>
/// <para>
/// Интенсивность <see cref="HorrorIntensity.Off"/> и <see cref="HorrorConfig.FearEnabled"/> = false
/// всегда дают <see cref="FearState.Calm"/>; <see cref="HorrorIntensity.Soft"/> приглушает страх,
/// галлюцинации возможны только при полной интенсивности.
/// </para>
/// <para>
/// Свет, укрытие и реликвия снижают страх; страх всегда монотонен по ужасу расы и близости.
/// </para>
/// </remarks>
public static class HorrorFearModel
{
    private const double UneaseThreshold = 15.0;
    private const double DreadThreshold = 35.0;
    private const double PanicThreshold = 60.0;
    private const double HallucinationThreshold = 80.0;

    /// <summary>Рассчитывает состояние страха по входным данным.</summary>
    /// <param name="input">Входные данные.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="input"/> равен <see langword="null"/>.</exception>
    public static FearState Compose(HorrorFearInput? input)
    {
        ArgumentNullException.ThrowIfNull(input);
        HorrorConfig config = (input.Config ?? HorrorConfig.Default).Normalize();
        if (!config.FearEnabled || config.Intensity == HorrorIntensity.Off || config.EffectiveFearScalePermille <= 0)
        {
            return FearState.Calm;
        }

        int dread = input.Race?.Dread ?? 30;
        double distance = Normalize01(input.Distance01, 1.0);
        double closeness = 1.0 - distance;
        double darkness = Normalize01(input.Darkness01, 0.0);
        double injury = Math.Clamp(input.InjuryLevel, 0, 100) / 100.0;
        double stress = Math.Clamp(input.Stress, 0, 100) / 100.0;

        double raw = (dread * closeness * (0.6 + (0.4 * darkness))) + (injury * 25.0) + (stress * 20.0);
        if (input.HasLight)
        {
            raw -= 8.0;
        }

        if (input.InCover)
        {
            raw -= 12.0;
        }

        if (input.RelicHeld)
        {
            bool relicFearing = input.Race is not null && input.Race.HasTrait(HorrorTraits.RelicFearing);
            raw -= relicFearing ? 18.0 : 9.0;
        }

        raw = Math.Clamp(raw, 0.0, 100.0);
        double scaled = raw * config.EffectiveFearScalePermille / 1000.0;
        HorrorFearBand band = BandFor(scaled);
        bool hallucinating = band == HorrorFearBand.Hallucination && config.Intensity == HorrorIntensity.Full;

        int pulse = (int)Math.Clamp(62.0 + Math.Round(scaled * 0.9), 40.0, 200.0);
        int tremor = (int)Math.Round(scaled * 0.8);
        int panic = (int)Math.Round(scaled);
        int accuracy = (int)Math.Round(scaled * 0.35);
        int speed = (int)Math.Round(scaled * 0.25);
        int breath = (int)Math.Round(scaled * 0.20);

        return new FearState(band, pulse, tremor, panic, hallucinating, accuracy, speed, breath);
    }

    /// <summary>Возвращает полосу страха для значения 0..100.</summary>
    /// <param name="value">Сила страха 0..100.</param>
    public static HorrorFearBand BandFor(double value)
    {
        double safe = double.IsFinite(value) ? Math.Clamp(value, 0.0, 100.0) : 0.0;
        if (safe < UneaseThreshold)
        {
            return HorrorFearBand.Calm;
        }

        if (safe < DreadThreshold)
        {
            return HorrorFearBand.Unease;
        }

        if (safe < PanicThreshold)
        {
            return HorrorFearBand.Dread;
        }

        return safe < HallucinationThreshold ? HorrorFearBand.Panic : HorrorFearBand.Hallucination;
    }

    private static double Normalize01(double value, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : fallback;
}