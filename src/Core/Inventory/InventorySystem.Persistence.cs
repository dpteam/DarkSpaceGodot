using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DarkSpace.Core.Inventory;

/// <summary>Сериализация и восстановление состояния <see cref="InventorySystem"/> Phase 0.</summary>
public sealed partial class InventorySystem
{
    private const double WeightEpsilon = 1e-9;
    private const int MaxPersonalSlots = 48;
    private const int MaxShipHoldSlots = 64;
    private const int MaxRoverSlots = 32;
    private const double MinContainerWeightKg = 1.0;
    private const double MaxContainerWeightKg = 2000.0;

    /// <summary>Создаёт DTO сохраняемого состояния модуля.</summary>
    public InventorySaveState CaptureSave()
    {
        return new InventorySaveState
        {
            SchemaVersion = InventorySaveState.CurrentSchemaVersion,
            CatalogVersion = ItemDefs.CatalogVersion,
            Personal = CaptureContainer(Personal.Container),
            ShipHold = CaptureContainer(ShipHold),
            Rover = CaptureContainer(Rover),
            QuickSlots = CopyQuickSlots(),
            ActiveToolSlot = Personal.ActiveToolSlot,
            ActiveToolMode = Personal.ActiveToolMode,
            Gifts = CaptureGifts(),
            NextGiftId = Gifts.NextGiftId,
            Survival = CaptureSurvival(),
        };
    }

    /// <summary>Сериализует состояние модуля в JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => InventorySaveState.ToJson(CaptureSave());

    /// <summary>
    /// Восстанавливает систему из DTO с валидацией и клампами (неизвестные предметы и
    /// некорректные ссылки отбрасываются, количества/статы клампятся).
    /// </summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима.</exception>
    public static InventorySystem FromSave(InventorySaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.SchemaVersion != InventorySaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы инвентаря: {state.SchemaVersion}."));
        }

        int personalSlots = ResolveCapacity(state.Personal, PlayerInventory.DefaultCapacitySlots, MaxPersonalSlots);
        double personalWeight = ResolveWeight(state.Personal, PlayerInventory.DefaultMaxWeightKg);
        int shipSlots = ResolveCapacity(state.ShipHold, DefaultShipHoldSlots, MaxShipHoldSlots);
        double shipWeight = ResolveWeight(state.ShipHold, DefaultShipHoldWeightKg);
        int roverSlots = ResolveCapacity(state.Rover, DefaultRoverSlots, MaxRoverSlots);
        double roverWeight = ResolveWeight(state.Rover, DefaultRoverWeightKg);

        var system = new InventorySystem(personalSlots, personalWeight, shipSlots, shipWeight, roverSlots, roverWeight);
        RestoreGifts(system, state);

        var usedGiftIds = new HashSet<int>();
        RestoreContainer(system, system.Personal.Container, state.Personal, usedGiftIds);
        RestoreContainer(system, system.ShipHold, state.ShipHold, usedGiftIds);
        RestoreContainer(system, system.Rover, state.Rover, usedGiftIds);
        system.Personal.RestoreQuickState(state.QuickSlots, state.ActiveToolSlot, state.ActiveToolMode);
        RestoreSurvival(system, state.Survival);
        return system;
    }

    /// <summary>Разбирает JSON и восстанавливает систему с валидацией.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версия схемы несовместима.</exception>
    public static InventorySystem ReadJson(string json)
    {
        InventorySaveState state = InventorySaveState.FromJson(json);
        return FromSave(state);
    }

    /// <summary>Пытается разобрать JSON и восстановить систему без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="system">Восстановленная система или <see langword="null"/>.</param>
    public static bool TryReadJson(string? json, out InventorySystem? system)
    {
        system = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            system = ReadJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static ContainerSaveData CaptureContainer(ItemContainer container)
    {
        var slots = new List<StackSaveData?>(container.CapacitySlots);
        for (int i = 0; i < container.CapacitySlots; i++)
        {
            ItemStack? stack = container.GetSlot(i);
            slots.Add(stack is null ? null : CaptureStack(stack));
        }

        return new ContainerSaveData
        {
            CapacitySlots = container.CapacitySlots,
            MaxWeightKg = container.MaxWeightKg,
            Slots = slots,
        };
    }

    private static StackSaveData CaptureStack(ItemStack stack) => new()
    {
        ItemId = stack.ItemId,
        Count = stack.Count,
        DurabilityPercent = stack.DurabilityPercent,
        Energy = stack.Energy,
        GiftId = stack.GiftId,
        ExtraWeightKg = stack.ExtraWeightKg,
    };

    private List<GiftBoxSaveData> CaptureGifts()
    {
        var result = new List<GiftBoxSaveData>(Gifts.Count);
        foreach (GiftBoxData gift in Gifts.All)
        {
            var contents = new List<StackSaveData>(gift.Contents.Count);
            for (int i = 0; i < gift.Contents.Count; i++)
            {
                contents.Add(CaptureStack(gift.Contents[i]));
            }

            result.Add(new GiftBoxSaveData
            {
                GiftId = gift.GiftId,
                Wrap = gift.Wrap,
                Note = gift.Note,
                Contents = contents,
            });
        }

        return result;
    }

    private SurvivalSaveData CaptureSurvival() => new()
    {
        Health = Survival.Health,
        OxygenSeconds = Survival.OxygenSeconds,
        MaxOxygenSeconds = Survival.MaxOxygenSeconds,
        SuitEnergy = Survival.SuitEnergy,
        MaxSuitEnergy = Survival.MaxSuitEnergy,
        RadiationDose = Survival.RadiationDose,
        ContaminationBq = Survival.ContaminationBq,
        BodyTemperatureC = Survival.BodyTemperatureC,
        AirConverterActive = Survival.AirConverterActive,
        SuitSealed = Survival.SuitSealed,
        EvacuationCount = Survival.EvacuationCount,
        LastDeathCause = Survival.LastDeathCause,
    };

    private static void RestoreGifts(InventorySystem system, InventorySaveState state)
    {
        if (state.Gifts is not null)
        {
            foreach (GiftBoxSaveData? dto in state.Gifts)
            {
                if (dto is null || dto.GiftId <= 0 || system.Gifts.Contains(dto.GiftId))
                {
                    continue;
                }

                var contents = new List<ItemStack>();
                if (dto.Contents is not null)
                {
                    foreach (StackSaveData? contentDto in dto.Contents)
                    {
                        if (TryBuildStack(contentDto, allowGiftBox: false, out ItemStack? content) && content is not null)
                        {
                            contents.Add(content);
                        }
                    }
                }

                string note = dto.Note ?? string.Empty;
                if (note.Length > InventoryMessages.MaxGiftNoteLength)
                {
                    note = note.Substring(0, InventoryMessages.MaxGiftNoteLength);
                }

                GiftWrapKind wrap = Enum.IsDefined(dto.Wrap) ? dto.Wrap : GiftWrapKind.Neutral;
                system.Gifts.InsertRestored(new GiftBoxData(dto.GiftId, wrap, note, contents));
            }
        }

        system.Gifts.SetNextGiftId(state.NextGiftId);
    }

    private static void RestoreContainer(
        InventorySystem system,
        ItemContainer container,
        ContainerSaveData? data,
        HashSet<int> usedGiftIds)
    {
        if (data?.Slots is null)
        {
            return;
        }

        for (int i = 0; i < container.CapacitySlots; i++)
        {
            StackSaveData? dto = i < data.Slots.Count ? data.Slots[i] : null;
            if (!TryBuildStack(dto, allowGiftBox: true, out ItemStack? stack) || stack is null)
            {
                continue;
            }

            ItemDef def = ItemDefs.GetById(stack.ItemId);
            if (def.Kind == InventoryItemKind.GiftBox)
            {
                if (stack.GiftId > 0)
                {
                    if (!system.Gifts.TryGet(stack.GiftId, out GiftBoxData? gift) || gift is null)
                    {
                        continue;
                    }

                    if (!usedGiftIds.Add(stack.GiftId))
                    {
                        continue;
                    }

                    stack = stack with { ExtraWeightKg = gift.ContentsWeightKg };
                }
                else
                {
                    stack = stack with { ExtraWeightKg = 0 };
                }
            }
            else if (stack.ExtraWeightKg != 0)
            {
                stack = stack with { ExtraWeightKg = 0 };
            }

            double projectedWeight = container.WeightKg + stack.TotalWeightKg;
            if (projectedWeight > container.MaxWeightKg + WeightEpsilon)
            {
                continue;
            }

            container.LoadSlot(i, stack);
        }
    }

    private static bool TryBuildStack(StackSaveData? dto, bool allowGiftBox, out ItemStack? stack)
    {
        stack = null;
        if (dto is null)
        {
            return false;
        }

        if (!ItemDefs.TryGet(dto.ItemId, out ItemDef? def) || def is null)
        {
            return false;
        }

        if (!allowGiftBox && def.Kind == InventoryItemKind.GiftBox)
        {
            return false;
        }

        if (dto.Count <= 0)
        {
            return false;
        }

        int count = Math.Clamp(dto.Count, 1, Math.Max(1, def.StackMax));
        if (def.Kind == InventoryItemKind.GiftBox)
        {
            count = 1;
        }

        int durability = Math.Clamp(dto.DurabilityPercent, 0, 100);
        int energy = def.MaxEnergy > 0 ? Math.Clamp(dto.Energy, 0, def.MaxEnergy) : 0;
        int giftId = def.Kind == InventoryItemKind.GiftBox ? Math.Max(0, dto.GiftId) : 0;
        double extraWeight = def.Kind == InventoryItemKind.GiftBox
            && giftId > 0
            && double.IsFinite(dto.ExtraWeightKg)
            && dto.ExtraWeightKg > 0
                ? dto.ExtraWeightKg
                : 0;
        stack = new ItemStack(dto.ItemId, count, durability, energy, giftId, extraWeight);
        return true;
    }

    private static int ResolveCapacity(ContainerSaveData? data, int defaultCapacity, int maxCapacity)
    {
        if (data is null || data.CapacitySlots <= 0)
        {
            return defaultCapacity;
        }

        return Math.Min(data.CapacitySlots, maxCapacity);
    }

    private static double ResolveWeight(ContainerSaveData? data, double defaultWeight)
    {
        if (data is null || !double.IsFinite(data.MaxWeightKg) || data.MaxWeightKg <= 0)
        {
            return defaultWeight;
        }

        return Math.Clamp(data.MaxWeightKg, MinContainerWeightKg, MaxContainerWeightKg);
    }

    private static void RestoreSurvival(InventorySystem system, SurvivalSaveData? dto)
    {
        SurvivalState state = system.Survival;
        if (dto is not null)
        {
            state.Health = dto.Health;
            state.OxygenSeconds = dto.OxygenSeconds;
            state.MaxOxygenSeconds = dto.MaxOxygenSeconds;
            state.SuitEnergy = dto.SuitEnergy;
            state.MaxSuitEnergy = dto.MaxSuitEnergy;
            state.RadiationDose = dto.RadiationDose;
            state.ContaminationBq = dto.ContaminationBq;
            state.BodyTemperatureC = dto.BodyTemperatureC;
            state.AirConverterActive = dto.AirConverterActive;
            state.SuitSealed = dto.SuitSealed;
            state.EvacuationCount = dto.EvacuationCount;
            state.LastDeathCause = dto.LastDeathCause;
        }

        state.Clamp();
    }
}
