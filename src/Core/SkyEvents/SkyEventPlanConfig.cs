using System;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Настройки планировщика событий неба: длина слота, окно планирования, вероятность события
/// в слоте и кулдауны повторов.
/// </summary>
/// <remarks>
/// Расписание строится по глобальной сетке слотов: слот <c>k</c> покрывает
/// <c>[k·SlotSeconds; (k+1)·SlotSeconds)</c> и содержит не более одного события. Поэтому одно и
/// то же событие появляется независимо от того, в каком окне его запросили.
/// </remarks>
public sealed record SkyEventPlanConfig
{
    /// <summary>Длительность слота по умолчанию, секунды.</summary>
    public const double DefaultSlotSeconds = 120.0;

    /// <summary>Длительность окна планирования по умолчанию, секунды.</summary>
    public const double DefaultWindowSeconds = 960.0;

    /// <summary>Вероятность события в слоте по умолчанию, базисные пункты (30 %).</summary>
    public const int DefaultEventChanceBasisPoints = 3000;

    /// <summary>Кулдаун одной категории событий по умолчанию, секунды (два слота).</summary>
    public const double DefaultCategoryCooldownSeconds = 240.0;

    /// <summary>Кулдаун редких/исключительных событий по умолчанию, секунды (шесть слотов).</summary>
    public const double DefaultRareCooldownSeconds = 720.0;

    /// <summary>Максимальный кулдаун планировщика, секунды.</summary>
    public const double MaxCooldownSeconds = 3600.0;

    /// <summary>Минимальная длительность слота, секунды.</summary>
    public const double MinSlotSeconds = 20.0;

    /// <summary>Максимальная длительность слота, секунды.</summary>
    public const double MaxSlotSeconds = 600.0;

    /// <summary>
    /// Максимальная длительность окна настроек, секунды: директор планирует «текущее окно + запас
    /// вперёд», поэтому окно вдвое длиннее упёрлось бы в предел <see cref="SkyEventPlanner.MaxPlanWindowSeconds"/>.
    /// </summary>
    public const double MaxWindowSeconds = SkyEventPlanner.MaxPlanWindowSeconds / 2.0;

    /// <summary>Длительность слота, секунды.</summary>
    public double SlotSeconds { get; init; } = DefaultSlotSeconds;

    /// <summary>Длительность окна планирования, секунды (кратна слоту, не длиннее <see cref="MaxWindowSeconds"/>).</summary>
    public double WindowSeconds { get; init; } = DefaultWindowSeconds;

    /// <summary>Вероятность появления события в слоте, базисные пункты 0..10000.</summary>
    public int EventChanceBasisPoints { get; init; } = DefaultEventChanceBasisPoints;

    /// <summary>
    /// Кулдаун одной категории событий, секунды: повтор той же категории раньше этого срока
    /// отбрасывается. 0 — без кулдауна.
    /// </summary>
    public double CategoryCooldownSeconds { get; init; } = DefaultCategoryCooldownSeconds;

    /// <summary>
    /// Кулдаун редких и исключительных событий, секунды: редкости не должны идти пачкой.
    /// 0 — без кулдауна.
    /// </summary>
    public double RareCooldownSeconds { get; init; } = DefaultRareCooldownSeconds;

    /// <summary>Настройки по умолчанию (слот 120 с, окно 960 с, шанс 30 %).</summary>
    public static SkyEventPlanConfig Default { get; } = new();

    /// <summary>Проверяет инварианты настроек.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если слот, окно или шанс вне диапазона.</exception>
    /// <exception cref="ArgumentException">Если окно не кратно слоту.</exception>
    public void Validate()
    {
        if (!double.IsFinite(SlotSeconds) || SlotSeconds < MinSlotSeconds || SlotSeconds > MaxSlotSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(SlotSeconds),
                SlotSeconds,
                $"Длительность слота должна быть {MinSlotSeconds}..{MaxSlotSeconds} с.");
        }

        if (!double.IsFinite(WindowSeconds) || WindowSeconds < SlotSeconds * 2.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(WindowSeconds),
                WindowSeconds,
                "Окно планирования должно быть не меньше двух слотов.");
        }

        if (WindowSeconds > MaxWindowSeconds)
        {
            // Директор планирует окно в две длины (текущее + запас вперёд), поэтому слишком
            // длинное окно настроек роняло бы SkyEventPlanner уже на первом шаге.
            throw new ArgumentOutOfRangeException(
                nameof(WindowSeconds),
                WindowSeconds,
                $"Окно планирования должно быть не длиннее {MaxWindowSeconds} с.");
        }

        double slots = WindowSeconds / SlotSeconds;
        if (Math.Abs(slots - Math.Round(slots)) > 1e-9)
        {
            throw new ArgumentException("Окно планирования должно быть кратно длительности слота.", nameof(WindowSeconds));
        }

        if (EventChanceBasisPoints is < 0 or > 10000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(EventChanceBasisPoints),
                EventChanceBasisPoints,
                "Шанс события в слоте задаётся в базисных пунктах 0..10000.");
        }

        if (!double.IsFinite(CategoryCooldownSeconds)
            || CategoryCooldownSeconds < 0.0
            || CategoryCooldownSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(CategoryCooldownSeconds),
                CategoryCooldownSeconds,
                $"Кулдаун категории должен быть 0..{MaxCooldownSeconds} с.");
        }

        if (!double.IsFinite(RareCooldownSeconds) || RareCooldownSeconds < 0.0 || RareCooldownSeconds > MaxCooldownSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(RareCooldownSeconds),
                RareCooldownSeconds,
                $"Кулдаун редких событий должен быть 0..{MaxCooldownSeconds} с.");
        }
    }

    /// <summary>
    /// Сколько прошлых слотов нужно просмотреть, чтобы проверить кулдаун (не меньше 0).
    /// </summary>
    /// <remarks>
    /// Заглядываем на максимальный из двух кулдаунов: редкое событие может блокироваться
    /// кулдауном редкости, а обычное — только кулдауном категории.
    /// </remarks>
    public int CooldownLookbackSlots()
    {
        double cooldown = Math.Max(CategoryCooldownSeconds, RareCooldownSeconds);
        if (cooldown <= 0.0 || !double.IsFinite(cooldown) || SlotSeconds <= 0.0)
        {
            return 0;
        }

        // +1 запас: событие могло начаться в конце прошлого слота и «дотянуться» до текущего.
        return (int)Math.Ceiling(cooldown / SlotSeconds) + 1;
    }

    /// <summary>Номер слота, содержащего момент времени.</summary>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public long SlotIndexAt(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        return (long)Math.Floor(timeSeconds / SlotSeconds);
    }
}