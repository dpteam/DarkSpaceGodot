using System;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class InventoryTestKit
{
    public const ulong SiteSeed = 0x51A7UL;

    public static void Close(double expected, double actual, double tolerance = 1e-6)
    {
        Assert.True(
            Math.Abs(expected - actual) <= tolerance,
            $"Ожидалось {expected}, получено {actual} (допуск {tolerance}).");
    }

    public static int CountSlot(PlayerInventory inventory, int itemId)
    {
        int total = 0;
        for (int i = 0; i < inventory.Slots.Count; i++)
        {
            ItemStack? stack = inventory.Slots[i];
            if (stack is not null && stack.ItemId == itemId)
            {
                total += stack.Count;
            }
        }

        return total;
    }

    public static int FindSlot(PlayerInventory inventory, int itemId)
    {
        for (int i = 0; i < inventory.Slots.Count; i++)
        {
            ItemStack? stack = inventory.Slots[i];
            if (stack is not null && stack.ItemId == itemId)
            {
                return i;
            }
        }

        return -1;
    }
}
