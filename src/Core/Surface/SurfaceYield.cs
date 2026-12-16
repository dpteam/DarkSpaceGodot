using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Surface;

/// <summary>Предпросмотр находки. Стоимость добычи списывается с энергии скафандра.</summary>
public sealed record SurfaceYield(int ItemId, int Count, ToolTier Tier, ToolMode Mode, int EnergyCost)
{
    private const int HarvestCost = 6;
    private const int MiningCost = 12;
    private const int DrillCost = 18;

    /// <summary>Определяет содержимое собираемой точки по биому, сиду площадки и индексу.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Индекс не указывает на собираемую точку.</exception>
    /// <exception cref="InvalidOperationException">Для биома нет ресурсов.</exception>
    public static SurfaceYield Resolve(SurfaceLayout site, int index)
    {
        if ((uint)index >= (uint)site.Points.Count || !site.Points[index].Collectible)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        // Первый источник редкоземов до Mk-III: без него невозможно собрать даже Mk-II.
        if (site.Points[index].Kind == SurfacePoiKind.Crate)
        {
            return new SurfaceYield(ItemDefs.RareEarthMetalsId, 1, ToolTier.None, ToolMode.None, 0);
        }

        BiomeResourceRoll roll = BiomeResourceTable.RollNode(site.PlanetType, site.SiteSeed, index)
            ?? throw new InvalidOperationException("На этом теле нет добычи.");
        int cost = roll.Mode switch
        {
            ToolMode.Harvest => HarvestCost,
            ToolMode.Drill => DrillCost,
            _ => MiningCost,
        };
        return new SurfaceYield(roll.ItemId, roll.Amount, roll.RequiredTier, roll.Mode, cost);
    }

    internal InventoryResult TryCollect(InventorySystem items)
    {
        PlayerInventory pack = items.Personal;
        if (Tier != ToolTier.None)
        {
            if (!pack.Container.TryGetSlot(pack.ActiveToolSlot, out ItemStack? stack)
                || ItemDefs.GetById(stack.ItemId) is not { IsMultitool: true } tool)
            {
                return InventoryResult.Fail(InventoryErrorCode.NoToolEquipped, "Выберите мультитул в рюкзаке (I).");
            }

            if (tool.Tier < Tier || !tool.SupportsToolMode(Mode))
            {
                return InventoryResult.Fail(InventoryErrorCode.ToolModeUnavailable,
                    $"Нужен мультитул {Tier}. Улучшите инструмент на корабле.");
            }

            if (items.Survival.SuitEnergy < EnergyCost)
            {
                return InventoryResult.Fail(InventoryErrorCode.ItemNotUsable,
                    "Мало энергии. Используйте батарею или вернитесь на корабль.");
            }
        }

        InventoryResult result = pack.Add(ItemId, Count);
        if (result.Success && Tier != ToolTier.None)
        {
            pack.SelectToolMode(Mode);
            items.Survival.SuitEnergy -= EnergyCost;
        }

        return result;
    }
}
