using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Npc.Sleep;

/// <summary>
/// Иерархические stateless-сиды модуля сна/пробуждения NPC (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// <para>
/// Все решения детерминированы кортежем <c>(worldSeed, purpose, npcKey/seed, placeSeed, slot, gameSecond)</c>:
/// расписание, джиттер, реплики, отказ проснуться, храп и записи дневника/СМИ воспроизводятся
/// один в один при одинаковых входах. Модуль не использует системные часы, ГПСЧ платформы,
/// генерацию идентификаторов и строковые хеши.
/// </para>
/// <para>
/// <c>npcKey</c> — детерминированный ключ NPC (обычно <see cref="NpcKey(string)"/> или
/// <c>NpcProfile.NpcId</c>); <c>placeSeed</c> — сид станции/города; <c>slot</c> — номер слоя/койки/слота;
/// <c>gameSecond</c> — игровые секунды.
/// </para>
/// </remarks>
public static class SleepSeeds
{
    /// <summary>Версия контента модуля (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Возвращает корневой сид модуля сна.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид модуля сна из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("npc_sleep"), safeContent);
    }

    /// <summary>Детерминированно выводит ключ NPC из строкового идентификатора.</summary>
    /// <param name="npcId">Идентификатор NPC (например, <c>sleeper</c> или <c>passenger</c>).</param>
    /// <returns>Ключ для <see cref="For"/>; пустая строка даёт 0.</returns>
    public static ulong NpcKey(string? npcId)
    {
        if (string.IsNullOrWhiteSpace(npcId))
        {
            return 0UL;
        }

        return SeedHelper.FromString("npc:" + npcId.Trim());
    }

    /// <summary>
    /// Вычисляет независимый сид решения по корню, назначению, ключу NPC, сиду места,
    /// слоту и игровой секунде.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="npcKey">Ключ NPC (id/сид).</param>
    /// <param name="placeSeed">Сид станции/города/поселения.</param>
    /// <param name="slot">Номер слота/койки/эпохи.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static ulong For(
        ulong root,
        SleepSeedPurpose purpose,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long gameSecond)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(npcKey + GoldenGamma));
        h = Mix(h ^ Mix(placeSeed + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)slot) + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)gameSecond) + GoldenGamma));
        return h;
    }

    /// <summary>Приводит хеш к вероятности 0..999 permille.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Приводит хеш к целому в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="minInclusive">Нижняя граница включительно.</param>
    /// <param name="maxExclusive">Верхняя граница исключительно.</param>
    public static int Range(ulong hash, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        ulong range = (ulong)(maxExclusive - minInclusive);
        return minInclusive + (int)(hash % range);
    }

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
