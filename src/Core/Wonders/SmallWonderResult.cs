using System;
using System.Globalization;

namespace DarkSpace.Core.Wonders;

/// <summary>Правила преобразования игрового времени в секунды журнала.</summary>
public static class SmallWonderTime
{
    /// <summary>
    /// Преобразует игровое время в неотрицательную целую секунду.
    /// </summary>
    /// <param name="simTime">Игровое время, секунды (конечное и неотрицательное).</param>
    /// <returns>Целая секунда, не меньше нуля.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно или отрицательно.</exception>
    public static long GameSecond(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(simTime),
                simTime,
                "Игровое время должно быть конечным и неотрицательным.");
        }

        double floored = Math.Floor(simTime);
        return floored >= long.MaxValue ? long.MaxValue : (long)floored;
    }

    /// <summary>Форматирует секунды как <c>чч:мм:сс</c>; отрицательные значения приводятся к нулю.</summary>
    /// <param name="seconds">Игровые секунды.</param>
    public static string Clock(long seconds)
    {
        long safe = seconds < 0 ? 0 : seconds;
        long hours = safe / 3600;
        long minutes = (safe % 3600) / 60;
        long rest = safe % 60;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{hours:00}:{minutes:00}:{rest:00}");
    }
}

/// <summary>Результат попытки запустить маленькое чудо: исход, данные и признаки первой записи.</summary>
public sealed class SmallWonderTriggerResult
{
    private SmallWonderTriggerResult(
        SmallWonderTriggerOutcome outcome,
        SmallWonderDefinition? definition,
        SmallWonderInstance? instance,
        long gameSecond,
        bool journalEntryCreated,
        bool rewardGranted,
        double cooldownRemainingSeconds)
    {
        Outcome = outcome;
        Definition = definition;
        Instance = instance;
        GameSecond = gameSecond;
        JournalEntryCreated = journalEntryCreated;
        RewardGranted = rewardGranted;
        CooldownRemainingSeconds = cooldownRemainingSeconds;
    }

    /// <summary>Исход попытки.</summary>
    public SmallWonderTriggerOutcome Outcome { get; }

    /// <summary>Описание чуда, если оно известно.</summary>
    public SmallWonderDefinition? Definition { get; }

    /// <summary>Экземпляр на площадке, если попытка была привязана к точке интереса.</summary>
    public SmallWonderInstance? Instance { get; }

    /// <summary>Игровая секунда попытки.</summary>
    public long GameSecond { get; }

    /// <summary>Создана ли новая запись журнала (первое срабатывание).</summary>
    public bool JournalEntryCreated { get; }

    /// <summary>Выдана ли награда впервые.</summary>
    public bool RewardGranted { get; }

    /// <summary>Остаток кулдауна, секунды; ноль для успешной попытки и не-кулдаунных исходов.</summary>
    public double CooldownRemainingSeconds { get; }

    /// <summary>Успешно ли сработало чудо.</summary>
    public bool IsSuccess => Outcome == SmallWonderTriggerOutcome.Triggered;

    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="definition">Описание чуда.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="journalEntryCreated">Создана ли новая запись.</param>
    /// <param name="rewardGranted">Выдана ли награда впервые.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static SmallWonderTriggerResult Success(
        SmallWonderDefinition definition,
        long gameSecond,
        bool journalEntryCreated,
        bool rewardGranted)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new SmallWonderTriggerResult(
            SmallWonderTriggerOutcome.Triggered,
            definition,
            null,
            gameSecond,
            journalEntryCreated,
            rewardGranted,
            0.0);
    }

    /// <summary>Создаёт отклонённый результат.</summary>
    /// <param name="outcome">Исход (не <see cref="SmallWonderTriggerOutcome.Triggered"/>).</param>
    /// <param name="definition">Описание чуда, если известно.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="cooldownRemainingSeconds">Остаток кулдауна, если исход — кулдаун.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если исход неизвестен или равен <see cref="SmallWonderTriggerOutcome.Triggered"/>.</exception>
    public static SmallWonderTriggerResult Reject(
        SmallWonderTriggerOutcome outcome,
        SmallWonderDefinition? definition,
        long gameSecond,
        double cooldownRemainingSeconds = 0.0)
    {
        if (!Enum.IsDefined(typeof(SmallWonderTriggerOutcome), outcome) || outcome == SmallWonderTriggerOutcome.Triggered)
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Ожидался отклонённый исход маленького чуда.");
        }

        return new SmallWonderTriggerResult(
            outcome,
            definition,
            null,
            gameSecond,
            false,
            false,
            cooldownRemainingSeconds < 0.0 ? 0.0 : cooldownRemainingSeconds);
    }

    /// <summary>Возвращает копию результата с привязанным экземпляром площадки.</summary>
    /// <param name="instance">Экземпляр чуда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public SmallWonderTriggerResult WithInstance(SmallWonderInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return new SmallWonderTriggerResult(
            Outcome,
            Definition,
            instance,
            GameSecond,
            JournalEntryCreated,
            RewardGranted,
            CooldownRemainingSeconds);
    }
}
