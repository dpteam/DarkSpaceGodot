using System;
using System.Globalization;
using DarkSpace.Core.Shipyard;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Кошелёк и гараж верфи: покупка предложений витрины, сборка своего корабля, продажа,
/// выбор активного корабля и ремонт. Чистое детерминированное состояние без слоя движка и файлов.
/// </summary>
/// <remarks>
/// <para>
/// Счёт верфи в этой фазе отдельный от предрейсового кошелька хаба (<c>GameContext.HubCredits</c>)
/// и стартует с <see cref="StartingCredits"/>; продажа возвращает <see cref="ShipMarketPricing.SaleFraction"/>
/// цены приобретения (см. <see cref="ShipMarketPricing.ComputeSaleValue"/>). Состояние сериализуется
/// в JSON через <see cref="CaptureSave"/> / <see cref="FromSave"/> и совместимо с файловым стором
/// <see cref="ShipMarketLedgerFileStore"/>.
/// </para>
/// <para>
/// Все операции транзакционны: при отказе кредиты, гараж и выбор не меняются.
/// </para>
/// </remarks>
public sealed partial class ShipMarketLedger
{
    /// <summary>Стартовый капитал счёта верфи, кредиты.</summary>
    public const double StartingCredits = 26000.0;

    /// <summary>Сбор за обновление витрины станции, кредиты.</summary>
    public const double RefreshFeeCredits = 100.0;

    private const int FallbackNameLength = ShipyardRules.MaxNameLength;

    /// <summary>Создаёт счёт верфи с указанными кредитами и вместимостью гаража.</summary>
    /// <param name="credits">Кредиты (отрицательные и нечисловые приравниваются к нулю).</param>
    /// <param name="garageCapacity">Вместимость гаража (клампится в 1..<see cref="ShipMarketGarage.MaxCapacity"/>).</param>
    public ShipMarketLedger(double credits = StartingCredits, int garageCapacity = ShipMarketGarage.DefaultCapacity)
    {
        Credits = NormalizeCredits(credits);
        Garage = new ShipMarketGarage(garageCapacity);
        _nextCustomNumber = 1;
    }

    /// <summary>Кредиты на счёте верфи.</summary>
    public double Credits { get; private set; }

    /// <summary>Гараж приобретённых кораблей.</summary>
    public ShipMarketGarage Garage { get; }

    /// <summary>Номер, с которого нумеруются будущие собранные корабли (<c>custom-N</c>).</summary>
    public int NextCustomNumber => _nextCustomNumber;

    private int _nextCustomNumber;

    /// <summary>Хватает ли кредитов на покупку по указанной цене.</summary>
    /// <param name="priceCredits">Цена, кредиты.</param>
    public bool CanAfford(double priceCredits)
        => double.IsFinite(priceCredits) && priceCredits >= 0.0 && Credits + 1e-9 >= priceCredits;

    /// <summary>Есть ли уже в гараже корабль из этого предложения витрины.</summary>
    /// <param name="shipId">Идентификатор предложения (<see cref="ShipOffer.ShipId"/>).</param>
    public bool IsOfferOwned(string? shipId) => Garage.Contains(shipId);

    /// <summary>
    /// Списывает сбор за обновление витрины (<see cref="RefreshFeeCredits"/>); при нехватке
    /// кредитов возвращает отказ и не меняет счёт.
    /// </summary>
    public ShipMarketResult TryPayRefreshFee()
    {
        if (!CanAfford(RefreshFeeCredits))
        {
            double shortfall = Math.Max(0.0, RefreshFeeCredits - Credits);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.InsufficientCredits,
                string.Create(CultureInfo.InvariantCulture, $"Не хватает {shortfall:0} кр. на обновление витрины."));
        }

        Deduct(RefreshFeeCredits);
        return ShipMarketResult.Ok(
            string.Create(CultureInfo.InvariantCulture, $"Сбор за обновление витрины: {RefreshFeeCredits:0} кр."));
    }

    /// <summary>
    /// Покупает корабль из витрины: проверяет наличие предложения, дубликат, место в гараже
    /// и кредиты, списывает цену и добавляет корабль в гараж.
    /// </summary>
    /// <param name="catalog">Витрина верфи.</param>
    /// <param name="offerIndex">Индекс предложения в витрине.</param>
    /// <param name="stationName">Название станции покупки (информационно).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="catalog"/> равен <see langword="null"/>.</exception>
    public ShipMarketResult TryPurchase(ShipMarketCatalog catalog, int offerIndex, string? stationName = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ShipOffer? offer = catalog.Find(offerIndex);
        if (offer is null)
        {
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.UnknownOffer,
                string.Create(CultureInfo.InvariantCulture, $"Предложение №{offerIndex} уже снято с продажи."));
        }

        if (Garage.Contains(offer.ShipId))
        {
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.AlreadyOwned,
                $"Корабль «{offer.Name}» уже стоит в гараже.");
        }

        if (!Garage.HasSpace)
        {
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.GarageFull,
                string.Create(CultureInfo.InvariantCulture, $"Гараж заполнен ({Garage.Count} / {Garage.Capacity})."));
        }

        if (!CanAfford(offer.PriceCredits))
        {
            double shortfall = Math.Max(0.0, offer.PriceCredits - Credits);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.InsufficientCredits,
                string.Create(CultureInfo.InvariantCulture, $"Не хватает {shortfall:0} кр. на «{offer.Name}»."));
        }

        ShipBuild build = offer.ToBuild();
        var ship = new PurchasedShip
        {
            ShipId = offer.ShipId,
            Name = offer.Name,
            Rarity = offer.Rarity,
            PurchasePriceCredits = offer.PriceCredits,
            StationName = (stationName ?? string.Empty).Trim(),
            OfferIndex = offer.OfferIndex,
            RefreshIndex = catalog.Key.RefreshIndex,
            Build = ShipyardSystem.CaptureSave(build),
            ConditionPercent = build.HullConditionPercent,
        };
        if (!Garage.TryAdd(ship))
        {
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.GarageFull,
                string.Create(CultureInfo.InvariantCulture, $"Гараж заполнен ({Garage.Count} / {Garage.Capacity})."));
        }

        Deduct(offer.PriceCredits);
        return ShipMarketResult.Ok(
            string.Create(CultureInfo.InvariantCulture, $"Куплен корабль «{offer.Name}» за {offer.PriceCredits:0} кр."),
            ship);
    }

    /// <summary>
    /// Принимает в гараж корабль, собранный игроком в редакторе: списывает стоимость модулей
    /// по каталогу и сохраняет сборку как есть (с текущей прочностью).
    /// </summary>
    /// <param name="build">Собранная сборка.</param>
    /// <param name="stationName">Название станции (информационно).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public ShipMarketResult TryCommission(ShipBuild build, string? stationName = null)
    {
        ArgumentNullException.ThrowIfNull(build);
        ShipyardEvaluation evaluation = ShipyardSystem.Evaluate(build);
        if (evaluation.Stats is null)
        {
            string reason = evaluation.Validation.Errors.Count > 0
                ? evaluation.Validation.Errors[0].Message
                : "Сборка невалидна.";
            return ShipMarketResult.Fail(ShipMarketIssueCode.InvalidBuild, reason);
        }

        if (!Garage.HasSpace)
        {
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.GarageFull,
                string.Create(CultureInfo.InvariantCulture, $"Гараж заполнен ({Garage.Count} / {Garage.Capacity})."));
        }

        double price = ShipMarketPricing.ComputeCommissionPrice(evaluation.Stats);
        if (!CanAfford(price))
        {
            double shortfall = Math.Max(0.0, price - Credits);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.InsufficientCredits,
                string.Create(CultureInfo.InvariantCulture, $"Не хватает {shortfall:0} кр. на сборку."));
        }

        ShipBuild copy = build.Clone();
        if (string.IsNullOrWhiteSpace(copy.Name))
        {
            ShipyardSystem.Rename(copy, "Сборка");
        }

        string shipId = NextCustomId();
        var ship = new PurchasedShip
        {
            ShipId = shipId,
            Name = copy.Name,
            Rarity = ShipOfferRarity.Common,
            PurchasePriceCredits = price,
            StationName = (stationName ?? string.Empty).Trim(),
            OfferIndex = -1,
            RefreshIndex = -1,
            Build = ShipyardSystem.CaptureSave(copy),
            ConditionPercent = copy.HullConditionPercent,
        };
        if (!Garage.TryAdd(ship))
        {
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.GarageFull,
                string.Create(CultureInfo.InvariantCulture, $"Гараж заполнен ({Garage.Count} / {Garage.Capacity})."));
        }

        Deduct(price);
        return ShipMarketResult.Ok(
            string.Create(CultureInfo.InvariantCulture, $"Сборка «{copy.Name}» принята в гараж за {price:0} кр."),
            ship);
    }

    /// <summary>
    /// Продаёт корабль из гаража: возвращает <see cref="ShipMarketPricing.ComputeSaleValue"/> цены
    /// приобретения и освобождает место. Если продан активный корабль, активным становится первый оставшийся.
    /// </summary>
    /// <param name="shipId">Идентификатор корабля.</param>
    public ShipMarketResult TrySell(string? shipId)
    {
        PurchasedShip? ship = Garage.Find(shipId);
        if (ship is null)
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.");
        }

        double value = ship.SaleValueCredits;
        if (!Garage.Remove(ship.ShipId))
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.");
        }

        Credits = NormalizeCredits(Credits + value);
        return ShipMarketResult.Ok(
            string.Create(CultureInfo.InvariantCulture, $"Корабль «{ship.Name}» продан за {value:0} кр."),
            ship);
    }

    /// <summary>Делает корабль из гаража активным.</summary>
    /// <param name="shipId">Идентификатор корабля.</param>
    public ShipMarketResult TrySelect(string? shipId)
    {
        PurchasedShip? ship = Garage.Find(shipId);
        if (ship is null)
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.");
        }

        if (string.Equals(Garage.SelectedShipId, ship.ShipId, StringComparison.Ordinal))
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.AlreadySelected, $"Корабль «{ship.Name}» уже активный.", ship);
        }

        Garage.Select(ship.ShipId);
        return ShipMarketResult.Ok($"Активный корабль: «{ship.Name}».", ship);
    }

    /// <summary>
    /// Ремонтирует корпус корабля до 100 % за <see cref="ShipMarketPricing.ComputeRepairPrice"/>.
    /// </summary>
    /// <param name="shipId">Идентификатор корабля.</param>
    public ShipMarketResult TryRepair(string? shipId)
    {
        PurchasedShip? ship = Garage.Find(shipId);
        if (ship is null)
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.");
        }

        ShipBuild build = ship.ToBuild();
        if (build.HullConditionPercent >= 100.0 - 1e-6)
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.AlreadyPristine, $"Корпус «{ship.Name}» уже целый.", ship);
        }

        double price = ShipMarketPricing.ComputeRepairPrice(ShipyardSystem.ComputeStats(build), build.HullConditionPercent);
        if (!CanAfford(price))
        {
            double shortfall = Math.Max(0.0, price - Credits);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.InsufficientCredits,
                string.Create(CultureInfo.InvariantCulture, $"Не хватает {shortfall:0} кр. на ремонт «{ship.Name}»."),
                ship);
        }

        ShipyardOperationResult repaired = ShipyardSystem.SetCondition(build, 100.0);
        if (!repaired.Accepted)
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.InvalidData, repaired.Message, ship);
        }

        var updated = ship with
        {
            Build = ShipyardSystem.CaptureSave(build),
            ConditionPercent = build.HullConditionPercent,
        };
        if (!Garage.Replace(updated))
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.", ship);
        }

        Deduct(price);
        return ShipMarketResult.Ok(
            string.Create(CultureInfo.InvariantCulture, $"Корпус «{ship.Name}» отремонтирован за {price:0} кр."),
            updated);
    }

    /// <summary>
    /// Заменяет сборку корабля в гараже (например, после доработки в редакторе); id, редкость
    /// и цена приобретения сохраняются.
    /// </summary>
    /// <param name="shipId">Идентификатор корабля в гараже.</param>
    /// <param name="build">Новая валидная сборка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public ShipMarketResult TryUpdateBuild(string? shipId, ShipBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        PurchasedShip? ship = Garage.Find(shipId);
        if (ship is null)
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.");
        }

        ShipyardEvaluation evaluation = ShipyardSystem.Evaluate(build);
        if (evaluation.Stats is null)
        {
            string reason = evaluation.Validation.Errors.Count > 0
                ? evaluation.Validation.Errors[0].Message
                : "Сборка невалидна.";
            return ShipMarketResult.Fail(ShipMarketIssueCode.InvalidBuild, reason, ship);
        }

        ShipBuild copy = build.Clone();
        var updated = ship with
        {
            Name = string.IsNullOrWhiteSpace(copy.Name) ? ship.Name : Truncate(copy.Name.Trim()),
            Build = ShipyardSystem.CaptureSave(copy),
            ConditionPercent = copy.HullConditionPercent,
        };
        if (!Garage.Replace(updated))
        {
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.", ship);
        }

        return ShipMarketResult.Ok($"Сборка «{updated.Name}» обновлена в гараже.", updated);
    }

    private string NextCustomId()
    {
        string candidate;
        do
        {
            candidate = string.Create(CultureInfo.InvariantCulture, $"custom-{_nextCustomNumber}");
            _nextCustomNumber++;
        }
        while (Garage.Contains(candidate));

        return candidate;
    }

    private void Deduct(double amount)
    {
        Credits = NormalizeCredits(Credits - amount);
    }

    private static double NormalizeCredits(double value)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return 0.0;
        }

        return Math.Abs(value) < 1e-9 ? 0.0 : value;
    }

    private static string Truncate(string value)
        => value.Length <= FallbackNameLength ? value : value[..FallbackNameLength];
}
