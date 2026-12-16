using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Clans;

/// <summary>Стоимость покупки уровня улучшения клана.</summary>
/// <param name="Credits">Стоимость в кредитах казны.</param>
/// <param name="ItemId">Идентификатор требуемого ресурса или −1, если ресурс не нужен.</param>
/// <param name="ResourceAmount">Количество требуемого ресурса.</param>
public readonly record struct ClanUpgradeCost(long Credits, int ItemId = -1, long ResourceAmount = 0)
{
    /// <summary>Нужен ли ресурс для оплаты.</summary>
    public bool RequiresResource => ItemId >= 0 && ResourceAmount > 0;
}

/// <summary>Определение улучшения/перка клана из каталога.</summary>
public sealed class ClanUpgradeDef
{
    private readonly ClanUpgradeCost[] _levelCosts;

    /// <summary>Создаёт определение улучшения.</summary>
    /// <param name="id">Стабильный строковый идентификатор.</param>
    /// <param name="name">Русское название.</param>
    /// <param name="description">Описание эффекта.</param>
    /// <param name="maxLevel">Максимальный уровень (≥ 1).</param>
    /// <param name="effectKind">Вид эффекта.</param>
    /// <param name="effectPerLevel">Значение эффекта за уровень.</param>
    /// <param name="levelCosts">Стоимость для уровней 1..maxLevel.</param>
    public ClanUpgradeDef(
        string id,
        string name,
        string description,
        int maxLevel,
        ClanUpgradeEffectKind effectKind,
        double effectPerLevel,
        params ClanUpgradeCost[] levelCosts)
    {
        Id = id;
        Name = name;
        Description = description;
        MaxLevel = maxLevel;
        EffectKind = effectKind;
        EffectPerLevel = effectPerLevel;
        _levelCosts = levelCosts ?? Array.Empty<ClanUpgradeCost>();
    }

    /// <summary>Стабильный идентификатор улучшения.</summary>
    public string Id { get; }

    /// <summary>Русское название улучшения.</summary>
    public string Name { get; }

    /// <summary>Описание эффекта.</summary>
    public string Description { get; }

    /// <summary>Максимальный уровень.</summary>
    public int MaxLevel { get; }

    /// <summary>Вид эффекта.</summary>
    public ClanUpgradeEffectKind EffectKind { get; }

    /// <summary>Значение эффекта за один уровень.</summary>
    public double EffectPerLevel { get; }

    /// <summary>Стоимости уровней 1..MaxLevel.</summary>
    public IReadOnlyList<ClanUpgradeCost> LevelCosts => _levelCosts;

    /// <summary>Возвращает стоимость покупки указанного (1-based) уровня.</summary>
    /// <param name="level">Покупаемый уровень от 1 до <see cref="MaxLevel"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень вне диапазона.</exception>
    public ClanUpgradeCost GetCost(int level)
    {
        if (level < 1 || level > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Уровень улучшения вне диапазона.");
        }

        if (level <= _levelCosts.Length)
        {
            return _levelCosts[level - 1];
        }

        return _levelCosts.Length > 0
            ? _levelCosts[_levelCosts.Length - 1]
            : new ClanUpgradeCost(0, -1, 0);
    }
}

/// <summary>Детерминированный каталог улучшений/перков клана Phase 0.</summary>
/// <remarks>
/// Идентификаторы ресурсов совпадают с id предметов <c>DarkSpace.Core.Inventory.ItemDefs</c>
/// (28 — железная руда, 33 — дерево, 30 — медь, 31 — редкоземельные металлы, 32 — кварц),
/// но модуль не ссылается на инвентарь и хранит только целочисленные id.
/// </remarks>
public static class ClanUpgradeCatalog
{
    /// <summary>Id улучшения «Зал Прихода» (+4 слота участников за уровень).</summary>
    public const string HallId = "hall";

    /// <summary>Id улучшения «Общий склад» (+6 слотов склада за уровень).</summary>
    public const string VaultId = "vault";

    /// <summary>Id улучшения «Грузовой кран» (+100 кг веса склада за уровень).</summary>
    public const string CraneId = "crane";

    /// <summary>Id улучшения «Торговая грамота» (+3% рыночной скидки за уровень).</summary>
    public const string TradeCharterId = "trade-charter";

    /// <summary>Id улучшения «Летопись славы» (+10% очков клана за уровень).</summary>
    public const string ChronicleId = "chronicle";

    private const int IronOreItemId = 28;
    private const int CopperItemId = 30;
    private const int RareEarthItemId = 31;
    private const int QuartzItemId = 32;
    private const int WoodItemId = 33;

    private static readonly ClanUpgradeDef[] Entries =
    {
        new ClanUpgradeDef(
            HallId,
            "Зал Прихода",
            "Расширяет зал собраний: +4 слота участников за уровень.",
            3,
            ClanUpgradeEffectKind.MemberSlots,
            4.0,
            new ClanUpgradeCost(1000, -1, 0),
            new ClanUpgradeCost(2500, IronOreItemId, 10),
            new ClanUpgradeCost(5000, IronOreItemId, 25)),
        new ClanUpgradeDef(
            VaultId,
            "Общий склад",
            "Новые стеллажи общего склада: +6 слотов за уровень.",
            3,
            ClanUpgradeEffectKind.StorageSlots,
            6.0,
            new ClanUpgradeCost(800, -1, 0),
            new ClanUpgradeCost(2000, WoodItemId, 10),
            new ClanUpgradeCost(4000, WoodItemId, 20)),
        new ClanUpgradeDef(
            CraneId,
            "Грузовой кран",
            "Усиленный кран и тележка: +100 кг лимита веса склада за уровень.",
            3,
            ClanUpgradeEffectKind.StorageWeightKg,
            100.0,
            new ClanUpgradeCost(700, -1, 0),
            new ClanUpgradeCost(1800, CopperItemId, 10),
            new ClanUpgradeCost(3600, CopperItemId, 20)),
        new ClanUpgradeDef(
            TradeCharterId,
            "Торговая грамота",
            "Клановая скидка на рынке: +3% за уровень (суммируется с уровнем).",
            3,
            ClanUpgradeEffectKind.MarketDiscountPercent,
            3.0,
            new ClanUpgradeCost(1200, -1, 0),
            new ClanUpgradeCost(3000, RareEarthItemId, 4),
            new ClanUpgradeCost(6000, RareEarthItemId, 10)),
        new ClanUpgradeDef(
            ChronicleId,
            "Летопись славы",
            "Хроникёр лучше считает заслуги: +10% очков клана за уровень.",
            3,
            ClanUpgradeEffectKind.ClanPointsPercent,
            10.0,
            new ClanUpgradeCost(1500, -1, 0),
            new ClanUpgradeCost(3500, QuartzItemId, 8),
            new ClanUpgradeCost(7000, QuartzItemId, 20)),
    };

    /// <summary>Количество улучшений в каталоге.</summary>
    public static int Count => Entries.Length;

    /// <summary>Все улучшения в порядке каталога.</summary>
    public static IReadOnlyList<ClanUpgradeDef> All => Entries;

    /// <summary>Находит улучшение по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор улучшения.</param>
    public static ClanUpgradeDef? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Entries.Length; i++)
        {
            if (string.Equals(Entries[i].Id, id, StringComparison.Ordinal))
            {
                return Entries[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает улучшение по идентификатору.</summary>
    /// <param name="id">Идентификатор улучшения.</param>
    /// <exception cref="ArgumentException">Если улучшение не найдено.</exception>
    public static ClanUpgradeDef Get(string id)
    {
        ClanUpgradeDef? def = Find(id);
        if (def is null)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"Неизвестное улучшение клана: «{id}»."),
                nameof(id));
        }

        return def;
    }

    /// <summary>Возвращает индекс улучшения в каталоге или −1.</summary>
    /// <param name="id">Идентификатор улучшения.</param>
    public static int IndexOf(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return -1;
        }

        for (int i = 0; i < Entries.Length; i++)
        {
            if (string.Equals(Entries[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>Ступень известности (ранга) клана по очкам.</summary>
/// <param name="Level">Номер ступени (с 1).</param>
/// <param name="Title">Русское название ступени.</param>
/// <param name="MinPoints">Минимум очков клана для ступени.</param>
public readonly record struct ClanRankTier(int Level, string Title, long MinPoints);

/// <summary>Детерминированная таблица рангов клана по очкам.</summary>
public static class ClanRanks
{
    private static readonly ClanRankTier[] Tiers =
    {
        new(1, "Община", 0L),
        new(2, "Братство", 500L),
        new(3, "Орден", 2000L),
        new(4, "Дом", 6000L),
        new(5, "Великий Приход", 15000L),
    };

    /// <summary>Все ступени в порядке возрастания.</summary>
    public static IReadOnlyList<ClanRankTier> All => Tiers;

    /// <summary>Возвращает ступень известности для указанного количества очков.</summary>
    /// <param name="points">Очки клана (отрицательные трактуются как 0).</param>
    public static ClanRankTier Resolve(long points)
    {
        if (points < 0L)
        {
            points = 0L;
        }

        ClanRankTier result = Tiers[0];
        for (int i = 0; i < Tiers.Length; i++)
        {
            if (points >= Tiers[i].MinPoints)
            {
                result = Tiers[i];
            }
        }

        return result;
    }
}
