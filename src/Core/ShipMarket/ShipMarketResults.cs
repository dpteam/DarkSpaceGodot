using System;
using DarkSpace.Core.Shipyard;

namespace DarkSpace.Core.ShipMarket;

/// <summary>Результат операции верфи/гаража (покупка, продажа, выбор, ремонт, сборка).</summary>
/// <param name="Accepted">Операция выполнена.</param>
/// <param name="Code">Код отказа или <see cref="ShipMarketIssueCode.None"/> при успехе.</param>
/// <param name="Message">Русское пояснение для игрока (причина отказа или подтверждение).</param>
/// <param name="Ship">Купленный/изменённый корабль, если операция его касается.</param>
public sealed record ShipMarketResult(
    bool Accepted,
    ShipMarketIssueCode Code,
    string Message,
    PurchasedShip? Ship = null)
{
    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="message">Подтверждение.</param>
    /// <param name="ship">Корабль, к которому относится операция.</param>
    public static ShipMarketResult Ok(string message, PurchasedShip? ship = null)
        => new(true, ShipMarketIssueCode.None, message, ship);

    /// <summary>Создаёт отказ.</summary>
    /// <param name="code">Код отказа.</param>
    /// <param name="message">Русская причина отказа.</param>
    /// <param name="ship">Корабль, если он известен.</param>
    public static ShipMarketResult Fail(ShipMarketIssueCode code, string message, PurchasedShip? ship = null)
        => new(false, code, message, ship);
}

/// <summary>
/// Купленный или собранный корабль в гараже игрока: сохранённая сборка, редкость,
/// цена приобретения и сведения о станции покупки.
/// </summary>
public sealed record PurchasedShip
{
    /// <summary>Стабильный идентификатор корабля (для покупки — id предложения витрины).</summary>
    public required string ShipId { get; init; }

    /// <summary>Название корабля (может быть изменено в редакторе).</summary>
    public required string Name { get; init; }

    /// <summary>Редкость, с которой корабль был получен.</summary>
    public required ShipOfferRarity Rarity { get; init; }

    /// <summary>Цена приобретения (покупки или сборки), кредиты.</summary>
    public required double PurchasePriceCredits { get; init; }

    /// <summary>Название станции, на которой корабль получен (информационно).</summary>
    public string StationName { get; init; } = string.Empty;

    /// <summary>Индекс предложения витрины; −1 для собранных в редакторе кораблей.</summary>
    public int OfferIndex { get; init; } = -1;

    /// <summary>Номер обновления витрины, в которой куплен корабль; −1 для сборки.</summary>
    public int RefreshIndex { get; init; } = -1;

    /// <summary>Сохранённая сборка корабля (DTO редактора кораблей).</summary>
    public required ShipyardSaveState Build { get; init; }

    /// <summary>Прочность корпуса 0..100 (дублируется из сборки для быстрого доступа).</summary>
    public required double ConditionPercent { get; init; }

    /// <summary>Восстанавливает сборку (валидную, с нормализацией битых данных).</summary>
    public ShipBuild ToBuild() => ShipyardSystem.FromSave(Build);

    /// <summary>Считает производные ТТХ по сохранённой сборке.</summary>
    public ShipDerivedStats ComputeStats() => ShipyardSystem.ComputeStats(ToBuild());

    /// <summary>Цена ремонта корпуса до 100 % при текущем состоянии.</summary>
    public double RepairPriceCredits => ShipMarketPricing.ComputeRepairPrice(ComputeStats(), ConditionPercent);

    /// <summary>Сумма, которую верфь вернёт при продаже корабля.</summary>
    public double SaleValueCredits => ShipMarketPricing.ComputeSaleValue(PurchasePriceCredits);

    /// <summary>Русское название класса корпуса приобретённого корабля.</summary>
    public string ClassName => ShipMarketNames.ClassName(ShipyardCatalog.FindHull(Build.HullId)?.ShipClass ?? Data.ShipType.Trader);
}
