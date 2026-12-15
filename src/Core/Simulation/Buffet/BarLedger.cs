using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Simulation.Buffet;

/// <summary>
/// Изменяемый учёт буфета: счётчики смены (траты, заказы «здесь/с собой», по позициям)
/// и личный запас «с собой», который переносится между сменами.
/// </summary>
/// <remarks>
/// Класс не зависит от Godot и не проверяет кредиты/условия станции — это делает
/// <see cref="BarOrderRules.Evaluate"/> и вызывающий код (<see cref="WorldSimulation"/> или
/// предрейсовый кошелёк хаба). <see cref="ResetRunCounters"/> обнуляет счётчики смены,
/// но сохраняет запас «с собой».
/// </remarks>
public sealed class BarLedger
{
    private readonly int[] _ordersByItem = new int[BarMenu.Count];
    private readonly int[] _takeawayItems = new int[BarMenu.Count];
    private double _spentCredits;
    private int _ordersHere;
    private int _ordersTakeaway;

    /// <summary>Потрачено в буфете за смену, кр.</summary>
    public double SpentCredits => _spentCredits;

    /// <summary>Заказов «здесь» за смену.</summary>
    public int OrdersHere => _ordersHere;

    /// <summary>Заказов «с собой» за смену.</summary>
    public int OrdersTakeaway => _ordersTakeaway;

    /// <summary>Число заказов указанной позиции за смену (здесь + с собой).</summary>
    /// <param name="itemId">Стабильный id позиции 0..4.</param>
    public int OrderCount(int itemId)
        => itemId >= 0 && itemId < _ordersByItem.Length ? _ordersByItem[itemId] : 0;

    /// <summary>Число позиций «с собой» в личном запасе.</summary>
    /// <param name="itemId">Стабильный id позиции 0..4.</param>
    public int TakeawayCount(int itemId)
        => itemId >= 0 && itemId < _takeawayItems.Length ? _takeawayItems[itemId] : 0;

    /// <summary>Записывает успешный заказ (после списания кредитов вызывающим).</summary>
    /// <param name="item">Позиция меню.</param>
    /// <param name="takeaway"><see langword="true"/> — «с собой».</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="item"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если id позиции вне диапазона меню.</exception>
    /// <exception cref="InvalidOperationException">Если «с собой» запрошено для позиции, которую нельзя унести.</exception>
    public void Record(BarMenuItem item, bool takeaway)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Id < 0 || item.Id >= BarMenu.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(item), item.Id, "Неизвестная позиция меню буфета.");
        }

        if (takeaway && !item.TakeawayAllowed)
        {
            throw new InvalidOperationException($"Позицию «{item.Name}» нельзя взять с собой.");
        }

        _spentCredits += item.PriceCredits;
        _ordersByItem[item.Id]++;
        if (takeaway)
        {
            _ordersTakeaway++;
            _takeawayItems[item.Id]++;
        }
        else
        {
            _ordersHere++;
        }
    }

    /// <summary>Сбрасывает счётчики текущей смены, сохраняя личный запас «с собой».</summary>
    public void ResetRunCounters()
    {
        _spentCredits = 0.0;
        _ordersHere = 0;
        _ordersTakeaway = 0;
        Array.Clear(_ordersByItem, 0, _ordersByItem.Length);
    }

    /// <summary>Создаёт неизменяемый снимок текущего состояния буфета (все 5 ключей в порядке 0..4).</summary>
    public BuffetSnapshot Capture()
    {
        var orders = new Dictionary<int, int>(BarMenu.Count);
        var takeaway = new Dictionary<int, int>(BarMenu.Count);
        for (int i = 0; i < BarMenu.Count; i++)
        {
            orders[i] = _ordersByItem[i];
            takeaway[i] = _takeawayItems[i];
        }

        return new BuffetSnapshot(_spentCredits, _ordersHere, _ordersTakeaway, orders, takeaway);
    }

    /// <summary>
    /// Восстанавливает счётчики и запас из снимка (предрейсовые заказы, сохранения).
    /// </summary>
    /// <param name="snapshot">Снимок буфета; отсутствующие ключи считаются нулём.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если снимок содержит отрицательные/нефинитные значения, неизвестные id или запрещённый навынос.</exception>
    public void Restore(BuffetSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!double.IsFinite(snapshot.SpentCredits) || snapshot.SpentCredits < 0.0)
        {
            throw new ArgumentException("Сумма трат буфета должна быть конечной и неотрицательной.", nameof(snapshot));
        }

        if (snapshot.OrdersHere < 0 || snapshot.OrdersTakeaway < 0)
        {
            throw new ArgumentException("Счётчики заказов буфета не могут быть отрицательными.", nameof(snapshot));
        }

        int[] orders = ReadCounters(snapshot.OrdersByItem, nameof(snapshot));
        int[] takeaway = ReadCounters(snapshot.TakeawayItems, nameof(snapshot));
        if (takeaway[BarMenu.BorschId] != 0)
        {
            throw new ArgumentException("Борщ «Орбита» нельзя взять с собой.", nameof(snapshot));
        }

        _spentCredits = snapshot.SpentCredits;
        _ordersHere = snapshot.OrdersHere;
        _ordersTakeaway = snapshot.OrdersTakeaway;
        Array.Copy(orders, _ordersByItem, BarMenu.Count);
        Array.Copy(takeaway, _takeawayItems, BarMenu.Count);
    }

    private static int[] ReadCounters(IReadOnlyDictionary<int, int>? source, string paramName)
    {
        var result = new int[BarMenu.Count];
        if (source is null)
        {
            throw new ArgumentException("Словарь счётчиков буфета не может быть null.", paramName);
        }

        foreach (KeyValuePair<int, int> pair in source)
        {
            if (pair.Key < 0 || pair.Key >= BarMenu.Count)
            {
                throw new ArgumentException($"Неизвестная позиция меню буфета: {pair.Key}.", paramName);
            }

            if (pair.Value < 0)
            {
                throw new ArgumentException("Счётчик позиции буфета не может быть отрицательным.", paramName);
            }

            result[pair.Key] = pair.Value;
        }

        return result;
    }
}
