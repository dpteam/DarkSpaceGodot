using System;

namespace DarkSpace.Core.Gifting;

/// <summary>
/// Рантайм-состояние модуля подарков: журнал получателей, коллекция полученных даров,
/// счётчики и текущее игровое время.
/// </summary>
/// <remarks>
/// Не зависит от движка, сети и сохранений мира. Сериализуется через <see cref="GiftSaveState"/>
/// (JSON schema 1); клампы и лимиты применяет <see cref="Normalize"/>.
/// </remarks>
public sealed class GiftState
{
    /// <summary>Мировой сид, к которому относится состояние.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Последняя обработанная игровая секунда.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Журнал подарков по получателям.</summary>
    public GiftLedger Ledger { get; set; } = new();

    /// <summary>Коллекция полученных ответных даров.</summary>
    public GiftCollection Collection { get; set; } = new();

    /// <summary>Счётчики модуля.</summary>
    public GiftStats Stats { get; set; } = new();

    /// <summary>Создаёт пустое состояние для мира.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static GiftState Create(ulong worldSeed) => new() { WorldSeed = worldSeed };

    /// <summary>Нормализует состояние и применяет лимиты политики.</summary>
    /// <param name="policy">Политика ответных даров.</param>
    /// <returns>Сколько записей получателей удалено из-за лимита.</returns>
    public int Normalize(ReciprocalGiftPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        CurrentSecond = Math.Max(0L, CurrentSecond);
        Ledger ??= new GiftLedger();
        Collection ??= new GiftCollection();
        Stats ??= new GiftStats();
        int pruned = Ledger.Normalize(policy);
        Collection.Normalize(policy.MaxCollectionEntries);
        Stats.Normalize();
        return pruned;
    }

    /// <summary>Возвращает глубокую копию состояния.</summary>
    public GiftState Clone()
    {
        GiftLedger ledger = Ledger ?? new GiftLedger();
        GiftCollection sourceCollection = Collection ?? new GiftCollection();
        GiftStats stats = Stats ?? new GiftStats();
        var copy = new GiftState
        {
            WorldSeed = WorldSeed,
            CurrentSecond = CurrentSecond,
            Ledger = ledger.Clone(),
            Collection = new GiftCollection(),
            Stats = stats.Clone(),
        };
        for (int i = 0; i < sourceCollection.Count; i++)
        {
            copy.Collection.Add(sourceCollection.Gifts[i], int.MaxValue);
        }

        return copy;
    }
}
