using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Events;

/// <summary>Домены назначений сидов директора событий.</summary>
public enum EventSeedPurpose : ulong
{
    /// <summary>Перемешивание колоды «Чернильницы».</summary>
    DeckShuffle = 1,

    /// <summary>Детерминированный выбор варианта текста/исхода (задел на вариации).</summary>
    FlavorRoll = 2,

    /// <summary>Идентификатор события/записи в журнале.</summary>
    EventId = 3,
}

/// <summary>
/// Stateless-хеши и иерархические сиды директора событий.
/// </summary>
/// <remarks>
/// Решение полностью определяется кортежем <c>(worldSeed, contentVersion, rulesetVersion, runIndex, startTick)</c>
/// и номером перемешивания; строковые хеши .NET и глобальный RNG не используются.
/// Формула зафиксирована тест-векторами; изменение требует увеличения <c>RulesetVersion</c>.
/// </remarks>
public static class EventSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Корневой сид подсистемы событий из мирового сида и версий контента/правил.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="contentVersion">Версия контента (≥ 1).</param>
    /// <param name="rulesetVersion">Версия правил (≥ 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion, int rulesetVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion <= 0 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("events"),
            safeContent,
            safeRules);
    }

    /// <summary>Вычисляет независимый сид решения без аллокаций.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="runIndex">Номер смены/забега (отрицательные приводятся к 0).</param>
    /// <param name="startTickSeconds">Старковый тик/время смены (отрицательные приводятся к 0).</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(
        ulong root,
        int runIndex,
        long startTickSeconds,
        EventSeedPurpose purpose,
        long index)
    {
        ulong safeRun = runIndex < 0 ? 0UL : (ulong)(uint)runIndex;
        ulong safeTick = startTickSeconds < 0 ? 0UL : (ulong)startTickSeconds;
        ulong safeIndex = index < 0 ? 0UL : (ulong)index;
        ulong hash = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        hash = Mix(hash ^ Mix(safeRun + GoldenGamma));
        hash = Mix(hash ^ Mix(safeTick + GoldenGamma));
        hash = Mix(hash ^ Mix(safeIndex + GoldenGamma));
        return hash;
    }

    /// <summary>Сид перемешивания колоды для заданного номера перемешивания (1 — первичное).</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="runIndex">Номер смены.</param>
    /// <param name="startTickSeconds">Старковый тик.</param>
    /// <param name="shuffleNumber">Номер перемешивания (≥ 1).</param>
    public static ulong DeckShuffle(
        ulong root,
        int runIndex,
        long startTickSeconds,
        long shuffleNumber)
        => For(root, runIndex, startTickSeconds, EventSeedPurpose.DeckShuffle, shuffleNumber);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
