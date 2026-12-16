using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Shipyard;

namespace DarkSpace.Core.ShipMarket;

/// <summary>Сохранение и восстановление счёта верфи и гаража.</summary>
public sealed partial class ShipMarketLedger
{
    private const int MaxRestoredNameLength = 32;

    /// <summary>Создаёт DTO сохраняемого состояния счёта и гаража.</summary>
    public ShipMarketSaveState CaptureSave()
    {
        var ships = new List<ShipMarketShipState>(Garage.Count);
        for (int i = 0; i < Garage.Count; i++)
        {
            PurchasedShip ship = Garage.Ships[i];
            ships.Add(new ShipMarketShipState
            {
                ShipId = ship.ShipId,
                Name = ship.Name,
                Rarity = ship.Rarity.ToString(),
                PurchasePriceCredits = ship.PurchasePriceCredits,
                StationName = ship.StationName,
                OfferIndex = ship.OfferIndex,
                RefreshIndex = ship.RefreshIndex,
                ConditionPercent = ship.ConditionPercent,
                BuildJson = ShipyardSystem.ToJson(ship.ToBuild()),
            });
        }

        return new ShipMarketSaveState
        {
            SchemaVersion = ShipMarketSaveState.CurrentSchemaVersion,
            CatalogVersion = ShipyardCatalog.CatalogVersion,
            Credits = Credits,
            GarageCapacity = Garage.Capacity,
            NextCustomNumber = _nextCustomNumber,
            SelectedShipId = Garage.SelectedShipId,
            Ships = ships,
        };
    }

    /// <summary>Сериализует счёт и гараж в JSON camelCase с инвариантной культурой.</summary>
    public string ToJson() => ShipMarketSaveState.ToJson(CaptureSave());

    /// <summary>
    /// Восстанавливает счёт и гараж из DTO с нормализацией битых данных.
    /// </summary>
    /// <remarks>
    /// Несовместимая <see cref="ShipMarketSaveState.SchemaVersion"/> отвергается исключением.
    /// Отрицательные/нечисловые кредиты и цена приобретения обнуляются, вместимость клампится,
    /// записи с отсутствующей или нечитаемой сборкой пропускаются, лишние корабли отбрасываются,
    /// дубликаты идентификаторов переименовываются, неизвестная редкость становится
    /// <see cref="ShipOfferRarity.Common"/>, несуществующий активный корабль сбрасывает выбор.
    /// </remarks>
    /// <param name="state">Состояние гаража.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима.</exception>
    public static ShipMarketLedger FromSave(ShipMarketSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        // Автономное восстановление: кредиты берутся из сохранения (legacy-файл гаража).
        return FromSave(state, new LocalShipyardWallet(state.Credits));
    }

    /// <summary>
    /// Восстанавливает гараж из DTO поверх общего кошелька игры: сохранённые кредиты
    /// игнорируются (источник истины — <paramref name="wallet"/>), гараж нормализуется.
    /// </summary>
    /// <param name="state">Состояние гаража.</param>
    /// <param name="wallet">Кошелёк игры (предрейсовый хаб или кредиты текущей смены).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> или <paramref name="wallet"/> равны <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима.</exception>
    public static ShipMarketLedger FromSave(ShipMarketSaveState state, IShipyardWallet wallet)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(wallet);
        if (state.SchemaVersion != ShipMarketSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы гаража верфи: {state.SchemaVersion}."));
        }

        int capacity = state.GarageCapacity <= 0 ? ShipMarketGarage.DefaultCapacity : state.GarageCapacity;
        var ledger = new ShipMarketLedger(wallet, capacity)
        {
            _nextCustomNumber = Math.Max(1, state.NextCustomNumber),
        };

        if (state.Ships is not null)
        {
            for (int i = 0; i < state.Ships.Count; i++)
            {
                if (!ledger.Garage.HasSpace)
                {
                    break;
                }

                ShipMarketShipState? entry = state.Ships[i];
                if (entry is null || !ShipyardSystem.TryReadJson(entry.BuildJson, out ShipBuild? build) || build is null)
                {
                    continue;
                }

                string shipId = string.IsNullOrWhiteSpace(entry.ShipId)
                    ? string.Create(CultureInfo.InvariantCulture, $"restored-{i + 1}")
                    : entry.ShipId!.Trim();
                if (ledger.Garage.Contains(shipId))
                {
                    shipId = string.Create(CultureInfo.InvariantCulture, $"{shipId}-{i + 1}");
                }

                string fallbackName = string.IsNullOrWhiteSpace(build.Name) ? "Корабль" : build.Name.Trim();
                string name = string.IsNullOrWhiteSpace(entry.Name) ? fallbackName : entry.Name!.Trim();
                if (name.Length > MaxRestoredNameLength)
                {
                    name = name[..MaxRestoredNameLength].TrimEnd();
                }

                if (name.Length == 0)
                {
                    name = fallbackName;
                }

                double price = double.IsFinite(entry.PurchasePriceCredits) && entry.PurchasePriceCredits > 0.0
                    ? entry.PurchasePriceCredits
                    : 0.0;
                // Прочность берём из сборки: она нормализована редактором и является источником истины.
                double condition = build.HullConditionPercent;
                ShipOfferRarity rarity = Enum.TryParse(entry.Rarity, ignoreCase: true, out ShipOfferRarity parsed)
                    && Enum.IsDefined(parsed)
                    ? parsed
                    : ShipOfferRarity.Common;

                ledger.Garage.TryAdd(new PurchasedShip
                {
                    ShipId = shipId,
                    Name = name,
                    Rarity = rarity,
                    PurchasePriceCredits = price,
                    StationName = (entry.StationName ?? string.Empty).Trim(),
                    OfferIndex = entry.OfferIndex,
                    RefreshIndex = entry.RefreshIndex,
                    Build = ShipyardSystem.CaptureSave(build),
                    ConditionPercent = condition,
                });
            }
        }

        ledger.Garage.RestoreSelection(state.SelectedShipId);
        return ledger;
    }

    /// <summary>Разбирает JSON счёта и гаража; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версия схемы несовместима.</exception>
    public static ShipMarketLedger ReadJson(string json)
        => FromSave(ShipMarketSaveState.FromJson(json));

    /// <summary>Пытается восстановить счёт и гараж из JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="ledger">Восстановленный счёт или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON разобран и версия схемы совместима.</returns>
    public static bool TryReadJson(string? json, out ShipMarketLedger? ledger)
    {
        ledger = null;
        if (!ShipMarketSaveState.TryFromJson(json, out ShipMarketSaveState? state) || state is null)
        {
            return false;
        }

        try
        {
            ledger = FromSave(state);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>
    /// Пытается восстановить гараж из JSON поверх общего кошелька игры без исключения
    /// (legacy-файл гаража; кредиты файла не применяются).
    /// </summary>
    /// <param name="json">JSON состояния гаража.</param>
    /// <param name="wallet">Кошелёк игры.</param>
    /// <param name="ledger">Восстановленный счёт или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON разобран и версия схемы совместима.</returns>
    public static bool TryReadJson(string? json, IShipyardWallet wallet, out ShipMarketLedger? ledger)
    {
        ledger = null;
        ArgumentNullException.ThrowIfNull(wallet);
        if (!ShipMarketSaveState.TryFromJson(json, out ShipMarketSaveState? state) || state is null)
        {
            return false;
        }

        return TryFromSave(state, wallet, out ledger);
    }

    /// <summary>Пытается восстановить счёт из DTO без исключения (несовместимая схема — <see langword="false"/>).</summary>
    /// <param name="state">Состояние гаража.</param>
    /// <param name="ledger">Восстановленный счёт или <see langword="null"/>.</param>
    public static bool TryFromSave(ShipMarketSaveState? state, out ShipMarketLedger? ledger)
    {
        ledger = null;
        if (state is null)
        {
            return false;
        }

        try
        {
            ledger = FromSave(state);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>
    /// Пытается восстановить гараж из DTO поверх кошелька игры без исключения
    /// (несовместимая схема — <see langword="false"/>).
    /// </summary>
    /// <param name="state">Состояние гаража.</param>
    /// <param name="wallet">Кошелёк игры.</param>
    /// <param name="ledger">Восстановленный счёт или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если состояние совместимо.</returns>
    public static bool TryFromSave(ShipMarketSaveState? state, IShipyardWallet wallet, out ShipMarketLedger? ledger)
    {
        ledger = null;
        ArgumentNullException.ThrowIfNull(wallet);
        if (state is null)
        {
            return false;
        }

        try
        {
            ledger = FromSave(state, wallet);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
