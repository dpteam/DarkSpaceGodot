using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>Назначения stateless-сидов валютного модуля.</summary>
public enum CurrencySeedPurpose : ulong
{
    /// <summary>Код локальной валюты.</summary>
    LocalCode = 1,

    /// <summary>Название локальной валюты.</summary>
    LocalName = 2,

    /// <summary>Символ локальной валюты.</summary>
    LocalSymbol = 3,

    /// <summary>Базовая стоимость локальной валюты.</summary>
    LocalBaseValue = 4,

    /// <summary>Число знаков после запятой у локальной валюты.</summary>
    LocalDecimals = 5,

    /// <summary>Годовая инфляция локальной валюты.</summary>
    LocalInflation = 6,

    /// <summary>Признак конвертируемости локальной валюты.</summary>
    LocalConvertible = 7,

    /// <summary>Система-эмитент локальной валюты.</summary>
    LocalSystem = 8,

    /// <summary>Рыночный шум стоимости валюты.</summary>
    MarketValue = 9,

    /// <summary>Рыночный шум спреда.</summary>
    MarketSpread = 10,

    /// <summary>Рыночный шум комиссии.</summary>
    MarketFee = 11,

    /// <summary>Инфляционная волна периода.</summary>
    MarketInflation = 12,

    /// <summary>Влияние торговой связи на стоимость валюты.</summary>
    TradeLink = 13,

    /// <summary>Волатильность криптовалюты.</summary>
    CryptoVolatility = 14,

    /// <summary>Параметры торговой сети мира.</summary>
    TradeNetwork = 15,
}

/// <summary>
/// Иерархические stateless-сиды валютного модуля (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion)</c> и кортежа
/// <c>(purpose, key, epoch, index)</c>. Каталог, курсы, инфляция и торговые связи
/// воспроизводятся по мировому сиду без зависимости от порядка генерации, системных часов
/// и платформенных строковых хешей.
/// </remarks>
public static class CurrencySeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента валютного каталога (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Возвращает корневой сид валютного модуля.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид валютного модуля из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("currency"), safeContent);
    }

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (код валюты, система, станция).</param>
    /// <param name="epoch">Номер эпохи/дня/периода.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, CurrencySeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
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

        ulong range = (ulong)((long)maxExclusive - minInclusive);
        return minInclusive + (int)(hash % range);
    }

    /// <summary>Складывает пару ключей в симметричный ключ.</summary>
    /// <param name="first">Первый ключ.</param>
    /// <param name="second">Второй ключ.</param>
    public static ulong PackPair(ulong first, ulong second)
    {
        ulong low = first < second ? first : second;
        ulong high = first < second ? second : first;
        return Mix(low) ^ Mix(high + GoldenGamma);
    }

    /// <summary>Детерминированный хеш кода валюты (FNV-1a из <see cref="SeedHelper"/>).</summary>
    /// <param name="code">Код валюты.</param>
    public static ulong HashCode(string code) => SeedHelper.FromString(code);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
