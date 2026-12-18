using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Pets;

/// <summary>Назначения stateless-сидов модуля боевых питомцев.</summary>
public enum PetSeedPurpose : ulong
{
    /// <summary>Идентификатор экземпляра питомца.</summary>
    InstanceSeed = 1,

    /// <summary>Выбор редкости при получении.</summary>
    RarityPick = 2,

    /// <summary>Выбор вида питомца.</summary>
    DefinitionPick = 3,

    /// <summary>Выбор имени питомца.</summary>
    NamePick = 4,

    /// <summary>Бросок цены покупки.</summary>
    PriceRoll = 5,

    /// <summary>Вариация внешности экземпляра.</summary>
    AppearanceRoll = 6,

    /// <summary>Количество предложений станционного питомника (2–3).</summary>
    ShopOfferCount = 7,

    /// <summary>Выбор редкости предложения питомника.</summary>
    ShopRarity = 8,

    /// <summary>Выбор вида в предложении питомника.</summary>
    ShopDefinition = 9,

    /// <summary>Выбор имени питомца в предложении питомника.</summary>
    ShopName = 10,

    /// <summary>Сид экземпляра, который выдаётся при покупке предложения.</summary>
    ShopInstanceSeed = 11,
}

/// <summary>
/// Иерархические stateless-сиды модуля боевых питомцев (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion)</c> и кортежа <c>(purpose, key, epoch, index)</c>.
/// Получение питомца полностью воспроизводится по <c>(worldSeed, источник, место, seed)</c>:
/// нет зависимости от порядка вызовов, глобального ГПСЧ, системных часов и хешей платформы.
/// </remarks>
public static class PetSeeds
{
    /// <summary>Золотая константа SplitMix64.</summary>
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталога питомцев (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Возвращает корневой сид модуля питомцев.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид модуля питомцев из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (значения меньше 1 приводятся к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("combat-pets"), safeContent);
    }

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (сид запроса, экземпляр).</param>
    /// <param name="epoch">Номер эпохи/источника.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, PetSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong hash = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        hash = Mix(hash ^ Mix(key + GoldenGamma));
        hash = Mix(hash ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        hash = Mix(hash ^ Mix((ulong)(uint)index + GoldenGamma));
        return hash;
    }

    /// <summary>Приводит хеш к целому в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="minInclusive">Нижняя граница включительно.</param>
    /// <param name="maxExclusive">Верхняя граница исключительно.</param>
    /// <remarks>Пустой диапазон (<paramref name="maxExclusive"/> ≤ <paramref name="minInclusive"/>) возвращает нижнюю границу.</remarks>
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
