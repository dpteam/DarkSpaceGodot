using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Shipyard;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Процедурные названия кораблей, бортовые номера и русские подписи состояний/редкости
/// для витрины верфи (без внешних ассетов и текстов).
/// </summary>
public static class ShipMarketNames
{
    /// <summary>Русское название состояния корпуса.</summary>
    /// <param name="condition">Состояние корпуса.</param>
    public static string ConditionName(ShipOfferCondition condition) => condition switch
    {
        ShipOfferCondition.Wreck => "хлам",
        ShipOfferCondition.Worn => "уставший",
        ShipOfferCondition.Used => "рабочий",
        ShipOfferCondition.Rebuilt => "восстановленный",
        ShipOfferCondition.Pristine => "с иглы",
        _ => "неизвестно",
    };

    /// <summary>Русское название редкости предложения.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityName(ShipOfferRarity rarity) => rarity switch
    {
        ShipOfferRarity.Common => "обычный",
        ShipOfferRarity.Uncommon => "нечастый",
        ShipOfferRarity.Rare => "редкий",
        ShipOfferRarity.Exotic => "экзотический",
        _ => "неизвестно",
    };

    /// <summary>Русское название класса корабля.</summary>
    /// <param name="shipClass">Класс корабля.</param>
    public static string ClassName(ShipType shipClass) => shipClass switch
    {
        ShipType.Scout => "разведчик",
        ShipType.Trader => "торговец",
        ShipType.Frigate => "фрегат",
        ShipType.Cruiser => "крейсер",
        ShipType.Battleship => "линкор",
        ShipType.Miner => "шахтёр",
        ShipType.Courier => "курьер",
        ShipType.Science => "научное судно",
        _ => "корабль",
    };

    /// <summary>Состояние корпуса по проценту прочности (пороги — константы витрины).</summary>
    /// <param name="conditionPercent">Прочность 0..100.</param>
    public static ShipOfferCondition ConditionFor(double conditionPercent)
    {
        double value = double.IsFinite(conditionPercent) ? Math.Clamp(conditionPercent, 0.0, 100.0) : 0.0;
        if (value < 40.0)
        {
            return ShipOfferCondition.Wreck;
        }

        if (value < 60.0)
        {
            return ShipOfferCondition.Worn;
        }

        if (value < 80.0)
        {
            return ShipOfferCondition.Used;
        }

        return value < 95.0 ? ShipOfferCondition.Rebuilt : ShipOfferCondition.Pristine;
    }

    /// <summary>
    /// Генерирует детерминированное название корабля для класса и сида предложения.
    /// </summary>
    /// <param name="shipClass">Класс корабля (выбирает словарь существительных).</param>
    /// <param name="random">Детерминированный генератор предложения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string GenerateName(ShipType shipClass, DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        IReadOnlyList<string> nouns = NounsFor(shipClass);
        string adjective = Pick(Adjectives, random);
        string noun = Pick(nouns, random);
        return $"{adjective} {noun}";
    }

    /// <summary>Генерирует бортовой номер вида «ДС-4712» (детерминированно).</summary>
    /// <param name="random">Детерминированный генератор предложения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string GenerateRegistryCode(DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        int number = random.NextInt(1000, 10000);
        return $"ДС-{number}";
    }

    /// <summary>Генерирует короткую строку-зазывалку витрины.</summary>
    /// <param name="random">Детерминированный генератор предложения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public static string GeneratePitch(DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return Pick(Pitches, random);
    }

    private static string Pick(IReadOnlyList<string> items, DeterministicRandom random)
        => items[random.NextInt(items.Count)];

    private static IReadOnlyList<string> NounsFor(ShipType shipClass) => shipClass switch
    {
        ShipType.Scout => ScoutNouns,
        ShipType.Trader => TraderNouns,
        ShipType.Frigate => FrigateNouns,
        ShipType.Cruiser => CruiserNouns,
        _ => TraderNouns,
    };

    private static readonly string[] Adjectives =
    {
        "Пепельный", "Ржавый", "Тихий", "Ледяной", "Угольный", "Немой", "Сонный", "Полый",
        "Дерзкий", "Пыльный", "Кислый", "Терпеливый", "Слепой", "Медный", "Стеклянный", "Последний",
    };

    private static readonly string[] ScoutNouns =
    {
        "Стриж", "Воробей", "Шёпот", "Игломёт", "Чижик", "Сверчок", "Овод", "Осколок",
    };

    private static readonly string[] TraderNouns =
    {
        "Смена", "Обоз", "Курган", "Барыга", "Складень", "Ящик", "Баржа", "Счёт",
    };

    private static readonly string[] FrigateNouns =
    {
        "Кадило", "Дозор", "Устав", "Патруль", "Кадильщик", "Пристав", "Молот", "Оклад",
    };

    private static readonly string[] CruiserNouns =
    {
        "Око", "Собор", "Архив", "Икона", "Хорал", "Амвон", "Столп", "Завет",
    };

    private static readonly string[] Pitches =
    {
        "Ходит тихо, скрипит громко.",
        "Трюм помнит больше, чем владелец.",
        "Корпус держит, совесть — нет.",
        "Проверен на трёх сменах без единой жалобы.",
        "Продаётся вместе с чужими долгами.",
        "Двигатель тянет, тормоза — по желанию.",
        "Изнутри пахнет сменой и кофе.",
        "Ни одного честного рейса, зато все — вовремя.",
    };
}
