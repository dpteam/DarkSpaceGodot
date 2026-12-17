using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>
/// Иерархические stateless-сиды модуля инопланетных языков (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, contentVersion)</c> и кортежа <c>(purpose, key, epoch, index)</c>,
/// поэтому язык, письменность и голос полностью воспроизводятся по сиду и не зависят от порядка
/// генерации, глобального ГПСЧ, системных часов и строковых хешей платформы.
/// </para>
/// <para>
/// Сид языка для расы выводится тем же способом, что и сид расы в <c>RaceGenerator</c>
/// (<c>SeedHelper.Combine(galaxySeed, "race", archetype * 131 + index)</c>), а затем смешивается
/// с тегом <c>"language"</c>. Это даёт согласованность с существующими данными рас без изменения
/// их модулей.
/// </para>
/// </remarks>
public static class AlienLanguageSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента языкового каталога (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Множитель индекса расы, совместимый с сидом расы в <c>RaceGenerator</c>.</summary>
    public const int RaceSeedStride = 131;

    /// <summary>Возвращает корневой сид языкового модуля.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид языкового модуля из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("language"), safeContent);
    }

    /// <summary>
    /// Возвращает производный сид языка для расы.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="raceIndex">Индекс расы в галактике (0+).</param>
    public static ulong ForRace(ulong worldSeed, Data.RaceArchetype archetype, int raceIndex)
    {
        int safeIndex = raceIndex < 0 ? 0 : raceIndex;
        ulong raceSeed = SeedHelper.Combine(
            worldSeed,
            "race",
            (ulong)(((int)archetype * RaceSeedStride) + safeIndex));
        return SeedHelper.Combine(raceSeed, SeedHelper.FromString("language"));
    }

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (язык, глиф, слово).</param>
    /// <param name="epoch">Номер эпохи/варианта.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, AlienSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Приводит хеш к вероятности 0…999 промилле.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Приводит хеш к целому в диапазоне [min; max).</summary>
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

    /// <summary>Приводит хеш к вещественному числу в диапазоне [0; 1).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static float Unit(ulong hash) => (float)((hash >> 11) * (1.0 / 9007199254740992.0));

    /// <summary>Приводит хеш к числу в диапазоне [min; max).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static float Range(ulong hash, float min, float max) => min + (Unit(hash) * (max - min));

    /// <summary>
    /// Детерминированно выбирает <paramref name="count"/> различных индексов из <paramref name="total"/>.
    /// </summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности.</param>
    /// <param name="total">Общее число вариантов (0 — пустой результат).</param>
    /// <param name="count">Сколько индексов нужно (клампится в 0…<paramref name="total"/>).</param>
    public static int[] Select(ulong root, AlienSeedPurpose purpose, ulong key, int total, int count)
    {
        if (total <= 0 || count <= 0)
        {
            return Array.Empty<int>();
        }

        int pick = Math.Min(count, total);
        var used = new bool[total];
        var result = new int[pick];
        for (int slot = 0; slot < pick; slot++)
        {
            int index = Range(For(root, purpose, key, 0L, slot), 0, total);
            while (used[index])
            {
                index = (index + 1) % total;
            }

            used[index] = true;
            result[slot] = index;
        }

        return result;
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