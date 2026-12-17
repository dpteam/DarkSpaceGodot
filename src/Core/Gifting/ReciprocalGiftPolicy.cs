using System;

namespace DarkSpace.Core.Gifting;

/// <summary>
/// Политика ответных даров: задержка возврата, кулдаун очереди, лимиты записей,
/// забывание при долгом отсутствии и ухудшении отношений, стоимость ответного дара и бюджет.
/// </summary>
/// <remarks>
/// Все значения — целые числа (секунды, кредиты, промилле) и не зависят от культуры.
/// <see cref="Validate"/> бросает <see cref="ArgumentOutOfRangeException"/> на некорректные
/// настройки; <see cref="Clamped"/> возвращает копию в поддерживаемых пределах.
/// </remarks>
public sealed class ReciprocalGiftPolicy
{
    /// <summary>Максимальное поддерживаемое значение секундных интервалов.</summary>
    public const long MaxSupportedSeconds = 1_000_000_000L;

    /// <summary>Максимальный поддерживаемый лимит записей в коллекции.</summary>
    public const int MaxSupportedCollectionEntries = 512;

    /// <summary>Максимальный поддерживаемый лимит получателей.</summary>
    public const int MaxSupportedRecipients = 256;

    /// <summary>Максимальный поддерживаемый лимит очереди на получателя.</summary>
    public const int MaxSupportedPendingPerRecipient = 16;

    /// <summary>Максимальный поддерживаемый лимит истории на получателя.</summary>
    public const int MaxSupportedHistoryPerRecipient = 128;

    /// <summary>Задержка возврата по умолчанию: 15 минут игрового времени.</summary>
    public const long DefaultDelaySeconds = 900L;

    /// <summary>Кулдаун очереди по умолчанию: 10 минут игрового времени.</summary>
    public const long DefaultCooldownSeconds = 600L;

    /// <summary>Срок забывания при отсутствии по умолчанию: 30 игровых суток.</summary>
    public const long DefaultForgetAfterSeconds = 2_592_000L;

    /// <summary>Лимит очереди ответных даров на получателя по умолчанию.</summary>
    public const int DefaultMaxPendingPerRecipient = 4;

    /// <summary>Лимит получателей в журнале по умолчанию.</summary>
    public const int DefaultMaxRecipients = 64;

    /// <summary>Лимит истории событий на получателя по умолчанию.</summary>
    public const int DefaultMaxHistoryPerRecipient = 32;

    /// <summary>Лимит коллекции полученных даров по умолчанию.</summary>
    public const int DefaultMaxCollectionEntries = 128;

    /// <summary>Доля ценности подарка, возвращаемая в бюджет ответных даров (промилле).</summary>
    public const int DefaultBaseReturnPermille = 700;

    /// <summary>Базовый символический бонус к бюджету ответных даров, кредиты.</summary>
    public const int DefaultBaseBudgetBonusCredits = 20;

    /// <summary>Порог враждебной репутации по умолчанию (промилле).</summary>
    public const int DefaultHostileReputationThreshold = -600;

    /// <summary>Порог низкой репутации по умолчанию (промилле).</summary>
    public const int DefaultLowReputationThreshold = -300;

    /// <summary>Порог забывания по репутации по умолчанию (промилле).</summary>
    public const int DefaultForgetReputationThreshold = -400;

    /// <summary>Максимальный накопленный бюджет ответных даров по умолчанию, кредиты.</summary>
    public const int DefaultMaxBudgetCredits = 10_000;

    /// <summary>Стоимость одного ответного дара для примитивного уровня, кредиты бюджета.</summary>
    public const int DefaultQueueCostPrimitive = 16;

    /// <summary>Стоимость одного ответного дара для развивающегося уровня, кредиты бюджета.</summary>
    public const int DefaultQueueCostDeveloping = 80;

    /// <summary>Стоимость одного ответного дара для развитого уровня, кредиты бюджета.</summary>
    public const int DefaultQueueCostDeveloped = 200;

    /// <summary>Стоимость одного ответного дара для уровня Архитектора, кредиты бюджета.</summary>
    public const int DefaultQueueCostTranscendent = 400;

    private static readonly ReciprocalGiftPolicy DefaultValue = new();

    /// <summary>Настройки по умолчанию.</summary>
    public static ReciprocalGiftPolicy Default => DefaultValue;

    /// <summary>Срок забывания памяти о подарках при долгом отсутствии, с.</summary>
    public long ForgetAfterSeconds { get; init; } = DefaultForgetAfterSeconds;

    /// <summary>Задержка, после которой ответный дар готов к выдаче (следующий визит), с.</summary>
    public long DelaySeconds { get; init; } = DefaultDelaySeconds;

    /// <summary>Минимальный интервал между постановкой ответных даров в очередь, с.</summary>
    public long CooldownSeconds { get; init; } = DefaultCooldownSeconds;

    /// <summary>Максимум ответных даров в очереди одного получателя.</summary>
    public int MaxPendingPerRecipient { get; init; } = DefaultMaxPendingPerRecipient;

    /// <summary>Максимум получателей в журнале.</summary>
    public int MaxRecipients { get; init; } = DefaultMaxRecipients;

    /// <summary>Максимум событий истории на получателя.</summary>
    public int MaxHistoryPerRecipient { get; init; } = DefaultMaxHistoryPerRecipient;

    /// <summary>Максимум записей в коллекции полученных даров.</summary>
    public int MaxCollectionEntries { get; init; } = DefaultMaxCollectionEntries;

    /// <summary>Доля ценности подарка, возвращаемая в бюджет ответных даров, промилле (0…2000).</summary>
    public int BaseReturnPermille { get; init; } = DefaultBaseReturnPermille;

    /// <summary>Символический бонус к бюджету ответных даров, кредиты (0…1000).</summary>
    public int BaseBudgetBonusCredits { get; init; } = DefaultBaseBudgetBonusCredits;

    /// <summary>Порог враждебной репутации (−1000…0).</summary>
    public int HostileReputationThreshold { get; init; } = DefaultHostileReputationThreshold;

    /// <summary>Порог низкой репутации (−1000…0).</summary>
    public int LowReputationThreshold { get; init; } = DefaultLowReputationThreshold;

    /// <summary>Порог сброса памяти при ухудшении отношений (−1000…0).</summary>
    public int ForgetReputationThreshold { get; init; } = DefaultForgetReputationThreshold;

    /// <summary>Максимальный накопленный бюджет ответных даров, кредиты.</summary>
    public int MaxBudgetCredits { get; init; } = DefaultMaxBudgetCredits;

    /// <summary>Стоимость ответного дара для примитивного уровня.</summary>
    public int QueueCostPrimitive { get; init; } = DefaultQueueCostPrimitive;

    /// <summary>Стоимость ответного дара для развивающегося уровня.</summary>
    public int QueueCostDeveloping { get; init; } = DefaultQueueCostDeveloping;

    /// <summary>Стоимость ответного дара для развитого уровня.</summary>
    public int QueueCostDeveloped { get; init; } = DefaultQueueCostDeveloped;

    /// <summary>Стоимость ответного дара для уровня Архитектора.</summary>
    public int QueueCostTranscendent { get; init; } = DefaultQueueCostTranscendent;

    /// <summary>Проверяет корректность настроек политики.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если значение вне поддерживаемого диапазона.</exception>
    public void Validate()
    {
        RequireSeconds(ForgetAfterSeconds, nameof(ForgetAfterSeconds));
        RequireSeconds(DelaySeconds, nameof(DelaySeconds));
        RequireSeconds(CooldownSeconds, nameof(CooldownSeconds));
        RequireLimit(MaxPendingPerRecipient, MaxSupportedPendingPerRecipient, nameof(MaxPendingPerRecipient));
        RequireLimit(MaxRecipients, MaxSupportedRecipients, nameof(MaxRecipients));
        RequireLimit(MaxHistoryPerRecipient, MaxSupportedHistoryPerRecipient, nameof(MaxHistoryPerRecipient));
        RequireLimit(MaxCollectionEntries, MaxSupportedCollectionEntries, nameof(MaxCollectionEntries));
        RequireRange(BaseReturnPermille, 0, 2000, nameof(BaseReturnPermille));
        RequireRange(BaseBudgetBonusCredits, 0, 1000, nameof(BaseBudgetBonusCredits));
        RequireRange(HostileReputationThreshold, -1000, 0, nameof(HostileReputationThreshold));
        RequireRange(LowReputationThreshold, -1000, 0, nameof(LowReputationThreshold));
        RequireRange(ForgetReputationThreshold, -1000, 0, nameof(ForgetReputationThreshold));
        RequireRange(MaxBudgetCredits, 0, 1_000_000, nameof(MaxBudgetCredits));
        RequireRange(QueueCostPrimitive, 1, 100_000, nameof(QueueCostPrimitive));
        RequireRange(QueueCostDeveloping, 1, 100_000, nameof(QueueCostDeveloping));
        RequireRange(QueueCostDeveloped, 1, 100_000, nameof(QueueCostDeveloped));
        RequireRange(QueueCostTranscendent, 1, 100_000, nameof(QueueCostTranscendent));
        if (HostileReputationThreshold > LowReputationThreshold)
        {
            throw new ArgumentOutOfRangeException(
                nameof(HostileReputationThreshold),
                HostileReputationThreshold,
                "Порог враждебности не может быть выше порога низкой репутации.");
        }
    }

    /// <summary>Возвращает копию настроек с полями, прижатыми к поддерживаемым пределам.</summary>
    public ReciprocalGiftPolicy Clamped()
    {
        int hostile = Math.Clamp(HostileReputationThreshold, -1000, 0);
        int low = Math.Clamp(LowReputationThreshold, -1000, 0);
        if (hostile > low)
        {
            low = hostile;
        }

        return new ReciprocalGiftPolicy
        {
            ForgetAfterSeconds = Math.Clamp(ForgetAfterSeconds, 0L, MaxSupportedSeconds),
            DelaySeconds = Math.Clamp(DelaySeconds, 0L, MaxSupportedSeconds),
            CooldownSeconds = Math.Clamp(CooldownSeconds, 0L, MaxSupportedSeconds),
            MaxPendingPerRecipient = Math.Clamp(MaxPendingPerRecipient, 0, MaxSupportedPendingPerRecipient),
            MaxRecipients = Math.Clamp(MaxRecipients, 0, MaxSupportedRecipients),
            MaxHistoryPerRecipient = Math.Clamp(
                MaxHistoryPerRecipient,
                0,
                MaxSupportedHistoryPerRecipient),
            MaxCollectionEntries = Math.Clamp(
                MaxCollectionEntries,
                0,
                MaxSupportedCollectionEntries),
            BaseReturnPermille = Math.Clamp(BaseReturnPermille, 0, 2000),
            BaseBudgetBonusCredits = Math.Clamp(BaseBudgetBonusCredits, 0, 1000),
            HostileReputationThreshold = hostile,
            LowReputationThreshold = low,
            ForgetReputationThreshold = Math.Clamp(ForgetReputationThreshold, -1000, 0),
            MaxBudgetCredits = Math.Clamp(MaxBudgetCredits, 0, 1_000_000),
            QueueCostPrimitive = Math.Clamp(QueueCostPrimitive, 1, 100_000),
            QueueCostDeveloping = Math.Clamp(QueueCostDeveloping, 1, 100_000),
            QueueCostDeveloped = Math.Clamp(QueueCostDeveloped, 1, 100_000),
            QueueCostTranscendent = Math.Clamp(QueueCostTranscendent, 1, 100_000),
        };
    }

    /// <summary>Стоимость одного ответного дара для технологической полосы получателя.</summary>
    /// <param name="band">Технологическая полоса.</param>
    public int QueueCostFor(GiftTechBand band) => band switch
    {
        GiftTechBand.Primitive => QueueCostPrimitive,
        GiftTechBand.Developing => QueueCostDeveloping,
        GiftTechBand.Developed => QueueCostDeveloped,
        GiftTechBand.Transcendent => QueueCostTranscendent,
        _ => QueueCostPrimitive,
    };

    /// <summary>Прирост бюджета ответных даров от принятого подарка.</summary>
    /// <param name="effectiveValueCredits">Эффективная ценность подарка, кредиты.</param>
    /// <param name="generosityPermille">Щедрость получателя 0…1000.</param>
    public int BudgetIncrement(int effectiveValueCredits, int generosityPermille)
    {
        int value = Math.Max(0, effectiveValueCredits);
        int generosity = Math.Clamp(generosityPermille, 0, 1000);
        long returnPermille = BaseReturnPermille + (generosity * 250L / 1000L);
        long increment = BaseBudgetBonusCredits + ((long)value * returnPermille / 1000L);
        if (increment >= MaxBudgetCredits)
        {
            return MaxBudgetCredits;
        }

        return (int)Math.Max(0L, increment);
    }

    /// <summary>Ограничивает бюджет ответных даров пределами политики.</summary>
    /// <param name="budgetCredits">Текущий бюджет, кредиты.</param>
    public int ClampBudget(int budgetCredits)
        => Math.Clamp(budgetCredits, 0, Math.Max(0, MaxBudgetCredits));

    /// <summary>Вычисляет секунду готовности ответного дара к выдаче.</summary>
    /// <param name="gameSecond">Игровая секунда постановки в очередь.</param>
    public long ReadyAt(long gameSecond)
    {
        long start = Math.Max(0L, gameSecond);
        if (DelaySeconds <= 0)
        {
            return start;
        }

        if (start > long.MaxValue - DelaySeconds)
        {
            return long.MaxValue;
        }

        return start + DelaySeconds;
    }

    /// <summary>Пора ли забыть получателя из-за долгого отсутствия.</summary>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <param name="lastSeenSecond">Последняя игровая секунда контакта/визита.</param>
    public bool ShouldForgetByAbsence(long gameSecond, long lastSeenSecond)
    {
        if (gameSecond <= lastSeenSecond)
        {
            return false;
        }

        return gameSecond - lastSeenSecond > ForgetAfterSeconds;
    }

    /// <summary>Пора ли сбросить память из-за ухудшения отношений.</summary>
    /// <param name="reputationPermille">Текущая репутация, промилле.</param>
    public bool ShouldForgetByReputation(int reputationPermille)
        => reputationPermille < ForgetReputationThreshold;

    /// <summary>Считается ли репутация враждебной для даров.</summary>
    /// <param name="reputationPermille">Репутация, промилле.</param>
    public bool IsHostile(int reputationPermille)
        => reputationPermille <= HostileReputationThreshold;

    /// <summary>Считается ли репутация слишком низкой для даров.</summary>
    /// <param name="reputationPermille">Репутация, промилле.</param>
    public bool IsLowReputation(int reputationPermille)
        => reputationPermille <= LowReputationThreshold;

    /// <summary>Прошёл ли кулдаун между постановками даров в очередь.</summary>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <param name="lastQueuedSecond">Секунда последней постановки (−1 — ещё не было).</param>
    public bool CooldownElapsed(long gameSecond, long lastQueuedSecond)
    {
        if (lastQueuedSecond < 0)
        {
            return true;
        }

        return gameSecond - lastQueuedSecond >= CooldownSeconds;
    }

    private static void RequireSeconds(long value, string name)
    {
        if (value < 0 || value > MaxSupportedSeconds)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Интервал должен быть в диапазоне 0..{MaxSupportedSeconds}.");
        }
    }

    private static void RequireLimit(int value, int max, string name)
    {
        if (value < 0 || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Лимит должен быть в диапазоне 0..{max}.");
        }
    }

    private static void RequireRange(int value, int min, int max, string name)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Значение должно быть в диапазоне {min}..{max}.");
        }
    }
}
