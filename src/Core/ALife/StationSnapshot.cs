using DarkSpace.Core.Data;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Наблюдаемый снимок станции/клетки для UI, сети и тестов (Phase 0 placeholder).
/// </summary>
/// <remarks>
/// Все массивы имеют длину <see cref="StationState.CommodityCount"/> (17 товаров QQ23)
/// и отсортированы по возрастанию id товара. Снимок не мутирует состояние мира.
/// </remarks>
public sealed class StationSnapshot
{
    /// <summary>Ключ системы.</summary>
    public SystemKey Key { get; init; }

    /// <summary>Индекс станции (в Phase 0 всегда 0).</summary>
    public int StationIndex { get; init; }

    /// <summary>Имя системы.</summary>
    public string SystemName { get; init; } = string.Empty;

    /// <summary>Тип экономики.</summary>
    public EconomyType Economy { get; init; }

    /// <summary>Контролирующая фракция.</summary>
    public FactionType ControllingFaction { get; init; }

    /// <summary>Флаги станции.</summary>
    public StationFlags Flags { get; init; }

    /// <summary>Безопасность, permille.</summary>
    public int SecurityPermille { get; init; }

    /// <summary>Пиратская активность, permille.</summary>
    public int PirateHeatPermille { get; init; }

    /// <summary>Настроение населения, permille.</summary>
    public int HappinessPermille { get; init; }

    /// <summary>Процветание, permille.</summary>
    public int ProsperityPermille { get; init; }

    /// <summary>Население, условные единицы.</summary>
    public int Population { get; init; }

    /// <summary>Секунда, до которой просчитана клетка.</summary>
    public long LastEvaluatedSecond { get; init; }

    /// <summary>Базовый запас QQ23, единицы.</summary>
    public int[] BaseTarget { get; init; } = System.Array.Empty<int>();

    /// <summary>Текущий запас, единицы.</summary>
    public int[] Stock { get; init; } = System.Array.Empty<int>();

    /// <summary>Целевой запас с учётом спроса, единицы.</summary>
    public int[] TargetStock { get; init; } = System.Array.Empty<int>();

    /// <summary>Спрос, permille.</summary>
    public int[] DemandPermille { get; init; } = System.Array.Empty<int>();

    /// <summary>Давление сделок игрока, permille.</summary>
    public int[] TradeBiasPermille { get; init; } = System.Array.Empty<int>();

    /// <summary>Событийный модификатор цены, permille.</summary>
    public int[] EventBiasPermille { get; init; } = System.Array.Empty<int>();

    /// <summary>Множитель цены, permille.</summary>
    public int[] PriceModifierPermille { get; init; } = System.Array.Empty<int>();

    /// <summary>Цена покупки игроком, кредиты.</summary>
    public int[] BuyPrice { get; init; } = System.Array.Empty<int>();

    /// <summary>Цена продажи игроком, кредиты.</summary>
    public int[] SellPrice { get; init; } = System.Array.Empty<int>();

    /// <summary>Локальный заголовок/новость станции с причиной изменения состояния.</summary>
    public string Headline { get; init; } = string.Empty;
}
