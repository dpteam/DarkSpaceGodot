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
/// Кредиты берутся из переданного <see cref="IShipyardWallet"/>: слой игры подключает общий
/// кошелёк (предрейсовый хаб или кредиты текущей смены), поэтому покупка/продажа/ремонт/сбор
/// тратят те же кредиты, что и остальная игра. Без кошелька счёт работает автономно
/// (<see cref="LocalShipyardWallet"/>, стартовый капитал <see cref="StartingCredits"/>).
/// Продажа возвращает <see cref="ShipMarketPricing.SaleFraction"/> цены приобретения
/// (см. <see cref="ShipMarketPricing.ComputeSaleValue"/>). Состояние сериализуется в JSON через
/// <see cref="CaptureSave"/> / <see cref="FromSave(ShipMarketSaveState)"/> и совместимо с файловым
/// стором <see cref="ShipMarketLedgerFileStore"/>.
/// </para>
/// <para>
/// Все операции транзакционны: при отказе кредиты, гараж и выбор не меняются. Списание идёт
/// через кошелёк: сначала проверяется баланс, затем деньги списываются, затем меняется гараж
/// (при сбое гаражного шага сумма возвращается).
/// </para>
/// </remarks>
public sealed partial class ShipMarketLedger
{
    /// <summary>Стартовый капитал автономного счёта верфи, кредиты.</summary>
    public const double StartingCredits = 26000.0;

    /// <summary>Сбор за обновление витрины станции, кредиты.</summary>
    public const double RefreshFeeCredits = 100.0;

    private const int FallbackNameLength = ShipyardRules.MaxNameLength;

    private readonly IShipyardWallet _wallet;

    /// <summary>Создаёт автономный счёт верфи с указанными кредитами и вместимостью гаража.</summary>
    /// <param name="credits">Кредиты (отрицательные и нечисловые приравниваются к нулю).</param>
    /// <param name="garageCapacity">Вместимость гаража (клампится в 1..<see cref="ShipMarketGarage.MaxCapacity"/>).</param>
    public ShipMarketLedger(double credits = StartingCredits, int garageCapacity = ShipMarketGarage.DefaultCapacity)
        : this(new LocalShipyardWallet(credits), garageCapacity)
    {
    }

    /// <summary>Создаёт счёт верфи поверх общего кошелька игры.</summary>
    /// <param name="wallet">Кошелёк, из которого тратятся и в который начисляются кредиты.</param>
    /// <param name="garageCapacity">Вместимость гаража (клампится в 1..<see cref="ShipMarketGarage.MaxCapacity"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="wallet"/> равен <see langword="null"/>.</exception>
    public ShipMarketLedger(IShipyardWallet wallet, int garageCapacity = ShipMarketGarage.DefaultCapacity)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        _wallet = wallet;
        Garage = new ShipMarketGarage(garageCapacity);
        _nextCustomNumber = 1;
    }

    /// <summary>Кошелёк, которым пользуется счёт верфи.</summary>
    public IShipyardWallet Wallet => _wallet;

    /// <summary>Кредиты на общем кошельке верфи (живое значение).</summary>
    public double Credits => _wallet.BalanceCredits;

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
        if (!CanAfford(RefreshFeeCredits) || !Deduct(RefreshFeeCredits))
        {
            double shortfall = Math.Max(0.0, RefreshFeeCredits - Credits);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.InsufficientCredits,
                string.Create(CultureInfo.InvariantCulture, $"Не хватает {shortfall:0} кр. на обновление витрины."));
        }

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
        // Сначала деньги, затем гараж: при сбое гаражного шага сумма честно возвращается.
        if (!Deduct(offer.PriceCredits))
        {
            double shortfall = Math.Max(0.0, offer.PriceCredits - Credits);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.InsufficientCredits,
                string.Create(CultureInfo.InvariantCulture, $"Не хватает {shortfall:0} кр. на «{offer.Name}»."));
        }

        if (!Garage.TryAdd(ship))
        {
            _wallet.Receive(offer.PriceCredits);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.GarageFull,
                string.Create(CultureInfo.InvariantCulture, $"Гараж заполнен ({Garage.Count} / {Garage.Capacity})."));
        }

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
        if (!CanAfford(price) || !Deduct(price))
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
            _wallet.Receive(price);
            return ShipMarketResult.Fail(
                ShipMarketIssueCode.GarageFull,
                string.Create(CultureInfo.InvariantCulture, $"Гараж заполнен ({Garage.Count} / {Garage.Capacity})."));
        }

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

        _wallet.Receive(value);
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
        if (!CanAfford(price) || !Deduct(price))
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
            _wallet.Receive(price);
            return ShipMarketResult.Fail(ShipMarketIssueCode.InvalidData, repaired.Message, ship);
        }

        var updated = ship with
        {
            Build = ShipyardSystem.CaptureSave(build),
            ConditionPercent = build.HullConditionPercent,
        };
        if (!Garage.Replace(updated))
        {
            _wallet.Receive(price);
            return ShipMarketResult.Fail(ShipMarketIssueCode.UnknownShip, "Корабль не найден в гараже.", ship);
        }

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

    private bool Deduct(double amount) => _wallet.TrySpend(amount);

    /// <summary>Нормализует денежную сумму: нечисловые и отрицательные значения → 0.</summary>
    /// <param name="value">Сумма, кредиты.</param>
    internal static double NormalizeCredits(double value)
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
