using System.Collections.Generic;

namespace DarkSpace.Core.Simulation.Buffet;

/// <summary>
/// Наблюдаемое состояние буфета «Усталый штурман» в снимке (data-only запись; добавлено в v8).
/// </summary>
/// <param name="SpentCredits">Потрачено в буфете за текущую смену (и предрейсовые заказы), кр.</param>
/// <param name="OrdersHere">Заказов «здесь» за смену.</param>
/// <param name="OrdersTakeaway">Заказов «с собой» за смену.</param>
/// <param name="OrdersByItem">Счётчик заказов (здесь + с собой) по id позиции 0..4; все 5 ключей присутствуют.</param>
/// <param name="TakeawayItems">Личный запас «с собой» по id позиции 0..4 (переносится между сменами; продать нельзя).</param>
public sealed record BuffetSnapshot(
    double SpentCredits,
    int OrdersHere,
    int OrdersTakeaway,
    IReadOnlyDictionary<int, int> OrdersByItem,
    IReadOnlyDictionary<int, int> TakeawayItems)
{
    /// <summary>Пустое состояние буфета (все счётчики нулевые, запас «с собой» пуст).</summary>
    public static BuffetSnapshot Empty { get; } = CreateEmpty();

    private static BuffetSnapshot CreateEmpty()
    {
        var orders = new Dictionary<int, int>(BarMenu.Count);
        var takeaway = new Dictionary<int, int>(BarMenu.Count);
        for (int i = 0; i < BarMenu.Count; i++)
        {
            orders[i] = 0;
            takeaway[i] = 0;
        }

        return new BuffetSnapshot(0.0, 0, 0, orders, takeaway);
    }
}
