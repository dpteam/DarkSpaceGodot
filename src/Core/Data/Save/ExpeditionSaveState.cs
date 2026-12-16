using DarkSpace.Core.Inventory;
using Newtonsoft.Json;

namespace DarkSpace.Core.Data.Save;

/// <summary>Снаряжение и выработка площадок для продолжения одиночной игры со станции.</summary>
public sealed class ExpeditionSaveState
{
    /// <summary>Слоты рюкзака, склад, снаряжение и состояние скафандра.</summary>
    [JsonProperty(Required = Required.Always)]
    public InventorySaveState Inventory { get; init; } = new();

    /// <summary>Сид площадки → битовая маска уже добытых узлов.</summary>
    [JsonProperty(Required = Required.Always)]
    public Dictionary<ulong, ulong> DepletedSites { get; init; } = new();

    // Сломанную структуру нужно отклонить ещё до открытия хаба, пока доступно восстановление из бэкапа.
    internal void Validate()
    {
        if (Inventory.SchemaVersion != InventorySaveState.CurrentSchemaVersion
            || Inventory.CatalogVersion != ItemDefs.CatalogVersion
            || Inventory.Survival is null
            || !ValidContainer(Inventory.Personal) || !ValidContainer(Inventory.ShipHold)
            || Inventory.QuickSlots?.Length != PlayerInventory.QuickSlotCount)
        {
            throw new SaveCorruptedException("Повреждены или несовместимы данные вылазки.");
        }
    }

    private static bool ValidContainer(ContainerSaveData? container)
        => container is { CapacitySlots: > 0 } && container.Slots?.Count == container.CapacitySlots;
}
