using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Romance;

/// <summary>Назначения stateless-сидов модуля романтики.</summary>
public enum RomanceSeedPurpose : ulong
{
    /// <summary>Генерация профиля.</summary>
    Profile = 1,

    /// <summary>Совместимость и её мелкие вариации.</summary>
    Compatibility = 2,

    /// <summary>Бросок действия.</summary>
    Action = 3,

    /// <summary>Оценка подарка.</summary>
    Gift = 4,

    /// <summary>Оценка свидания.</summary>
    Date = 5,

    /// <summary>Реакция NPC.</summary>
    Reaction = 6,

    /// <summary>Текст письма.</summary>
    Letter = 7,

    /// <summary>Сердечное поручение.</summary>
    Quest = 8,

    /// <summary>Кооперативное приглашение.</summary>
    CoopInvite = 9,

    /// <summary>Парный титул.</summary>
    PairTitle = 10,

    /// <summary>Идентичность состояния.</summary>
    StateIdentity = 11,

    /// <summary>Дрейф отношений во времени.</summary>
    TimeDrift = 12,
}

/// <summary>
/// Иерархические stateless-сиды модуля романтики (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// Корень выводится из <c>(worldSeed, contentVersion, rulesetVersion)</c>, все броски —
/// из кортежа <c>(purpose, key, epoch, index)</c>. Модуль не использует системные часы,
/// ГПСЧ платформы, глобальные идентификаторы и строковые хеши.
/// </remarks>
public static class RomanceSeeds
{
    /// <summary>Версия контента (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил (веса и формулы входят в корневой сид).</summary>
    public const int RulesetVersion = 1;

    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Возвращает корневой сид модуля романтики.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion, RulesetVersion);

    /// <summary>Возвращает корневой сид модуля из мирового сида и версий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    /// <param name="rulesetVersion">Версия правил (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion, int rulesetVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion <= 0 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("romance"), safeContent, safeRules);
    }

    /// <summary>Вычисляет независимый сид решения.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (NPC, игрок, пара).</param>
    /// <param name="epoch">Номер эпохи/секунды.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, RomanceSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Смешивает два идентификатора в ключ пары (порядок не важен).</summary>
    /// <param name="first">Первый идентификатор.</param>
    /// <param name="second">Второй идентификатор.</param>
    public static ulong Pair(ulong first, ulong second)
    {
        ulong low = first < second ? first : second;
        ulong high = first < second ? second : first;
        return SeedHelper.Combine(low, high, SeedHelper.FromString("romance-pair"));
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
