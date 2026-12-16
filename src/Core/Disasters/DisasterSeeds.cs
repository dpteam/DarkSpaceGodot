using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Disasters;

/// <summary>Назначения детерминированных сидов подсистемы бедствий «Течи».</summary>
public enum DisasterSeedPurpose : ulong
{
    /// <summary>Корневой поток выбора бедствия директором.</summary>
    Spawn = 1,

    /// <summary>Детерминированный бросок удара метеорита.</summary>
    MeteorImpact = 2,

    /// <summary>Детерминированный бросок цепочки (например, пробоина от метеорита).</summary>
    ChainRoll = 3,
}

/// <summary>
/// Stateless-хеши и иерархические сиды подсистемы бедствий (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Решение определяется кортежем <c>(worldSeed, contentVersion, rulesetVersion, runIndex, tick, purpose, index)</c>
/// и не зависит от системных часов, недетерминированного ГСЧ или строковых хешей .NET.
/// Формула зафиксирована тест-векторами; изменение требует <c>RulesetVersion++</c>.
/// </remarks>
public static class DisasterSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Корневой сид бедствий из мирового сида и версий контента/правил.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="contentVersion">Версия контента (≥ 1).</param>
    /// <param name="rulesetVersion">Версия правил (≥ 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion, int rulesetVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion <= 0 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("disasters"),
            safeContent,
            safeRules);
    }

    /// <summary>Вычисляет независимый сид решения без аллокаций.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="runIndex">Номер смены/забега (отрицательные приводятся к 0).</param>
    /// <param name="tick">Тик/шаг симуляции (отрицательные приводятся к 0).</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="index">Номер броска/слота (отрицательные приводятся к 0).</param>
    public static ulong For(
        ulong root,
        int runIndex,
        long tick,
        DisasterSeedPurpose purpose,
        long index)
    {
        ulong safeRun = runIndex < 0 ? 0UL : (ulong)(uint)runIndex;
        ulong safeTick = tick < 0 ? 0UL : (ulong)tick;
        ulong safeIndex = index < 0 ? 0UL : (ulong)index;
        ulong hash = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        hash = Mix(hash ^ Mix(safeRun + GoldenGamma));
        hash = Mix(hash ^ Mix(safeTick + GoldenGamma));
        hash = Mix(hash ^ Mix(safeIndex + GoldenGamma));
        return hash;
    }

    /// <summary>Корневой сид выбора бедствия директором для заданного тика.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="runIndex">Номер смены.</param>
    /// <param name="tick">Тик симуляции.</param>
    public static ulong Spawn(ulong root, int runIndex, long tick)
        => For(root, runIndex, tick, DisasterSeedPurpose.Spawn, 0);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
