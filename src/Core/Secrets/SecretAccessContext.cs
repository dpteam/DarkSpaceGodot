using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Текущие возможности игрока для проверки входа: ранг, предметы, завершённые квесты и
/// читерский флаг песочницы.
/// </summary>
/// <remarks>
/// Контекст не сохраняется: это снимок «здесь и сейчас». Знания о самом секрете (слухи,
/// координаты, визиты) живут в <see cref="SecretAccessState"/>.
/// </remarks>
public sealed record SecretAccessContext
{
    /// <summary>Пустой контекст: нулевой ранг, нет предметов и квестов, песочница выключена.</summary>
    public static SecretAccessContext Empty { get; } = new();

    /// <summary>Ранг игрока 0..10.</summary>
    public int Rank { get; init; }

    /// <summary>Включён ли читерский/отладочный флаг песочницы.</summary>
    public bool CheatFlagEnabled { get; init; }

    /// <summary>Идентификаторы предметов в трюме.</summary>
    public IReadOnlyList<string> InventoryItems { get; init; } = Array.Empty<string>();

    /// <summary>Идентификаторы завершённых квестов.</summary>
    public IReadOnlyList<string> CompletedQuests { get; init; } = Array.Empty<string>();

    /// <summary>Есть ли предмет в трюме (сравнение ordinal).</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    public bool HasItem(string itemId) => ContainsOrdinal(InventoryItems, itemId);

    /// <summary>Завершён ли квест (сравнение ordinal).</summary>
    /// <param name="questId">Идентификатор квеста.</param>
    public bool HasQuest(string questId) => ContainsOrdinal(CompletedQuests, questId);

    /// <summary>Возвращает исправленную копию: ранг клампится, пустые идентификаторы отбрасываются.</summary>
    public SecretAccessContext Clamped()
    {
        return new SecretAccessContext
        {
            Rank = Math.Clamp(Rank, 0, SecretAccessRule.MaxRequiredRank),
            CheatFlagEnabled = CheatFlagEnabled,
            InventoryItems = Normalize(InventoryItems),
            CompletedQuests = Normalize(CompletedQuests),
        };
    }

    private static bool ContainsOrdinal(IReadOnlyList<string>? list, string? value)
    {
        if (list == null || string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        for (int i = 0; i < list.Count; i++)
        {
            string? candidate = list[i];
            if (candidate != null && string.Equals(candidate.Trim(), value.Trim(), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<string> Normalize(IReadOnlyList<string>? source)
    {
        if (source == null || source.Count == 0)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>(source.Count);
        for (int i = 0; i < source.Count; i++)
        {
            string? value = source[i];
            if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
            {
                continue;
            }

            string trimmed = value.Trim();
            if (!result.Contains(trimmed, StringComparer.Ordinal))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }
}

/// <summary>
/// Решение о входе в секретную систему: разрешено ли, какие условия выполнены и почему отказано.
/// </summary>
public sealed record SecretAccessDecision
{
    /// <summary>Вход разрешён.</summary>
    public bool Granted { get; init; }

    /// <summary>Причина отказа или <see cref="SecretAccessRefusal.None"/>.</summary>
    public SecretAccessRefusal Refusal { get; init; }

    /// <summary>Условия, которые уже выполнены.</summary>
    public SecretAccessGateKind SatisfiedGates { get; init; }

    /// <summary>Вход открыт читерским флагом, а не обычными условиями.</summary>
    public bool IsSandbox { get; init; }

    /// <summary>Текст решения для журнала и UI.</summary>
    public required string Reason { get; init; }

    /// <summary>Создаёт разрешающее решение.</summary>
    /// <param name="satisfiedGates">Выполненные условия.</param>
    /// <param name="isSandbox">Вход открыт песочницей.</param>
    /// <param name="reason">Текст решения.</param>
    public static SecretAccessDecision Allow(
        SecretAccessGateKind satisfiedGates,
        bool isSandbox,
        string reason)
    {
        return new SecretAccessDecision
        {
            Granted = true,
            Refusal = SecretAccessRefusal.None,
            SatisfiedGates = satisfiedGates,
            IsSandbox = isSandbox,
            Reason = reason,
        };
    }

    /// <summary>Создаёт отказ.</summary>
    /// <param name="refusal">Причина отказа.</param>
    /// <param name="satisfiedGates">Уже выполненные условия.</param>
    /// <param name="reason">Текст отказа.</param>
    public static SecretAccessDecision Deny(
        SecretAccessRefusal refusal,
        SecretAccessGateKind satisfiedGates,
        string reason)
    {
        return new SecretAccessDecision
        {
            Granted = false,
            Refusal = refusal,
            SatisfiedGates = satisfiedGates,
            IsSandbox = false,
            Reason = reason,
        };
    }
}
