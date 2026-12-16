using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Гараж игрока: упорядоченный список приобретённых кораблей и выбранный активный корабль.
/// </summary>
/// <remarks>
/// Чистая коллекция без знания о деньгах и витрине: операции <see cref="ShipMarketLedger"/>
/// меняют её через <see cref="TryAdd"/>, <see cref="Remove"/>, <see cref="Replace"/> и
/// <see cref="Select"/>. Идентификаторы кораблей уникальны.
/// </remarks>
public sealed class ShipMarketGarage
{
    /// <summary>Вместимость гаража по умолчанию.</summary>
    public const int DefaultCapacity = 6;

    /// <summary>Максимальная вместимость гаража (защита сохранения от абсурдных значений).</summary>
    public const int MaxCapacity = 24;

    private readonly List<PurchasedShip> _ships = new();

    /// <summary>Создаёт гараж заданной вместимости.</summary>
    /// <param name="capacity">Число мест (клампится в 1..<see cref="MaxCapacity"/>).</param>
    public ShipMarketGarage(int capacity = DefaultCapacity)
    {
        Capacity = Math.Clamp(capacity, 1, MaxCapacity);
    }

    /// <summary>Вместимость гаража, мест.</summary>
    public int Capacity { get; }

    /// <summary>Корабли в порядке приобретения.</summary>
    public IReadOnlyList<PurchasedShip> Ships => _ships;

    /// <summary>Число занятых мест.</summary>
    public int Count => _ships.Count;

    /// <summary>Свободно ли хотя бы одно место.</summary>
    public bool HasSpace => _ships.Count < Capacity;

    /// <summary>Идентификатор активного корабля или <see langword="null"/>.</summary>
    public string? SelectedShipId { get; private set; }

    /// <summary>Активный корабль или <see langword="null"/>, если гараж пуст/выбор сброшен.</summary>
    public PurchasedShip? Selected => SelectedShipId is null ? null : Find(SelectedShipId);

    /// <summary>Находит корабль по идентификатору.</summary>
    /// <param name="shipId">Идентификатор корабля.</param>
    public PurchasedShip? Find(string? shipId)
    {
        if (string.IsNullOrWhiteSpace(shipId))
        {
            return null;
        }

        for (int i = 0; i < _ships.Count; i++)
        {
            if (string.Equals(_ships[i].ShipId, shipId, StringComparison.Ordinal))
            {
                return _ships[i];
            }
        }

        return null;
    }

    /// <summary>Индекс корабля в списке или −1.</summary>
    /// <param name="shipId">Идентификатор корабля.</param>
    public int IndexOf(string? shipId)
    {
        if (string.IsNullOrWhiteSpace(shipId))
        {
            return -1;
        }

        for (int i = 0; i < _ships.Count; i++)
        {
            if (string.Equals(_ships[i].ShipId, shipId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Есть ли корабль с указанным идентификатором.</summary>
    /// <param name="shipId">Идентификатор корабля.</param>
    public bool Contains(string? shipId) => IndexOf(shipId) >= 0;

    /// <summary>
    /// Добавляет корабль в гараж; при полном гараже или дубликате id возвращает <see langword="false"/>.
    /// Первый добавленный корабль автоматически становится активным.
    /// </summary>
    /// <param name="ship">Корабль.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="ship"/> равен <see langword="null"/>.</exception>
    public bool TryAdd(PurchasedShip ship)
    {
        ArgumentNullException.ThrowIfNull(ship);
        if (!HasSpace || string.IsNullOrWhiteSpace(ship.ShipId) || Contains(ship.ShipId))
        {
            return false;
        }

        _ships.Add(ship);
        if (SelectedShipId is null)
        {
            SelectedShipId = ship.ShipId;
        }

        return true;
    }

    /// <summary>Удаляет корабль; если он был активным, выбор переходит к первому оставшемуся.</summary>
    /// <param name="shipId">Идентификатор корабля.</param>
    public bool Remove(string? shipId)
    {
        int index = IndexOf(shipId);
        if (index < 0)
        {
            return false;
        }

        string removedId = _ships[index].ShipId;
        _ships.RemoveAt(index);
        if (string.Equals(SelectedShipId, removedId, StringComparison.Ordinal))
        {
            SelectedShipId = _ships.Count > 0 ? _ships[0].ShipId : null;
        }

        return true;
    }

    /// <summary>Заменяет корабль с тем же id (например, после ремонта или переименования).</summary>
    /// <param name="ship">Новая версия корабля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="ship"/> равен <see langword="null"/>.</exception>
    /// <returns><see langword="true"/>, если корабль найден и заменён.</returns>
    public bool Replace(PurchasedShip ship)
    {
        ArgumentNullException.ThrowIfNull(ship);
        int index = IndexOf(ship.ShipId);
        if (index < 0)
        {
            return false;
        }

        _ships[index] = ship;
        return true;
    }

    /// <summary>
    /// Делает корабль активным; <see langword="null"/> сбрасывает выбор.
    /// </summary>
    /// <param name="shipId">Идентификатор корабля или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если выбор изменён.</returns>
    public bool Select(string? shipId)
    {
        if (shipId is null)
        {
            bool had = SelectedShipId is not null;
            SelectedShipId = null;
            return had;
        }

        if (!Contains(shipId))
        {
            return false;
        }

        SelectedShipId = shipId;
        return true;
    }

    /// <summary>Восстанавливает активный корабль из сохранения (с проверкой наличия).</summary>
    /// <param name="shipId">Идентификатор или <see langword="null"/>.</param>
    internal void RestoreSelection(string? shipId)
    {
        SelectedShipId = shipId is not null && Contains(shipId) ? shipId : null;
    }

    /// <summary>Строка вида «3 / 6» для UI.</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{_ships.Count} / {Capacity}");
}
