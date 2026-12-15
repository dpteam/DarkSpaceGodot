using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Inventory;

/// <summary>Стартовые наборы инвентаря и скафандра Phase 0.</summary>
public static class StarterKit
{
    /// <summary>
    /// Создаёт систему инвентаря «Новой игры»: мультитул Mk-I, аптечка, батарея скафандра,
    /// кислородный баллон и «Конвертор воздуха» (рекомендация плана — оба предмета сразу).
    /// </summary>
    public static InventorySystem CreateNewGame()
    {
        var system = new InventorySystem();
        Grant(system, ItemDefs.MultitoolMkIId, 1);
        Grant(system, 12, 1);
        Grant(system, ItemDefs.SuitBatteryId, 1);
        Grant(system, ItemDefs.OxygenTankSmallId, 1);
        Grant(system, ItemDefs.AirConverterId, 1);
        return system;
    }

    /// <summary>
    /// Создаёт набор для высадки на планету: на безвоздушных/barren — кислородный баллон,
    /// на землеподобных (пригодная атмосфера) — «Конвертор воздуха».
    /// </summary>
    /// <param name="destination">Тип планеты высадки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Для газового гиганта (посадка запрещена).</exception>
    public static InventorySystem CreateForSurface(PlanetType destination)
    {
        if (!EnvironmentTable.IsLandable(destination))
        {
            throw new ArgumentOutOfRangeException(nameof(destination), destination, "Газовые гиганты не сажаются.");
        }

        var system = new InventorySystem();
        Grant(system, ItemDefs.MultitoolMkIId, 1);
        Grant(system, 12, 1);
        Grant(system, ItemDefs.SuitBatteryId, 1);
        if (EnvironmentTable.IsBreathable(destination))
        {
            Grant(system, ItemDefs.AirConverterId, 1);
        }
        else
        {
            Grant(system, ItemDefs.OxygenTankSmallId, 1);
        }

        return system;
    }

    private static void Grant(InventorySystem system, int itemId, int count)
    {
        InventoryResult result = system.Personal.Add(itemId, count);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Стартовый набор не помещается в инвентарь: {result.Message}");
        }
    }
}
