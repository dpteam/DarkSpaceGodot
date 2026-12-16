using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Bases;

/// <summary>Сериализация и восстановление состояния базы Phase 0.</summary>
public static partial class BaseSystem
{
    private const double WeightEpsilon = 1e-9;

    /// <summary>Создаёт DTO сохраняемого состояния базы.</summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseSaveState CaptureSave(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var modules = new List<BaseModuleSaveData>();
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is null)
            {
                continue;
            }

            modules.Add(new BaseModuleSaveData
            {
                SlotIndex = module.SlotIndex,
                Type = module.Type,
                Tier = module.Tier,
                Status = module.Status,
                Enabled = module.Enabled,
                Durability = module.Durability,
                BuildProgressTicks = module.BuildProgressTicks,
                BuildTicksRequired = module.BuildTicksRequired,
                UpgradeTier = module.UpgradeTier,
                UpgradeProgressTicks = module.UpgradeProgressTicks,
                WorkTicks = module.WorkTicks,
                CycleCount = module.CycleCount,
            });
        }

        var queue = new List<BaseOrderSaveData>(state.QueueList.Count);
        for (int i = 0; i < state.QueueList.Count; i++)
        {
            BaseWorkOrder order = state.QueueList[i];
            queue.Add(new BaseOrderSaveData
            {
                Kind = order.Kind,
                SlotIndex = order.SlotIndex,
                Type = order.Type,
                TargetTier = order.TargetTier,
                ProgressTicks = order.ProgressTicks,
                RequiredTicks = order.RequiredTicks,
            });
        }

        var contributors = new List<BaseContributorSaveData>(state.ContributorList.Count);
        for (int i = 0; i < state.ContributorList.Count; i++)
        {
            BaseContributor contributor = state.ContributorList[i];
            contributors.Add(new BaseContributorSaveData
            {
                ContributorId = contributor.ContributorId,
                ItemsContributed = contributor.ItemsContributed,
                ValueCredited = contributor.ValueCredited,
            });
        }

        return new BaseSaveState
        {
            SchemaVersion = BaseSaveState.CurrentSchemaVersion,
            Name = state.Name,
            WorldSeed = state.Site.WorldSeed,
            GalaxyIndex = state.Site.GalaxyIndex,
            SystemIndex = state.Site.SystemIndex,
            BodyIndex = state.Site.BodyIndex,
            Anchor = state.Site.Anchor,
            Kind = state.Site.Kind,
            PlanetType = state.Site.PlanetType.HasValue ? (int)state.Site.PlanetType.Value : -1,
            TickCount = state.TickCount,
            Population = state.Population,
            Morale = state.Morale,
            Fuel = state.Fuel,
            ShieldCharge = state.ShieldCharge,
            GrowthProgressTicks = state.GrowthProgressTicks,
            RationTimerTicks = state.RationTimerTicks,
            Modules = modules,
            Queue = queue,
            Stockpile = CaptureContainer(state.Stockpile),
            Contributors = contributors,
        };
    }

    /// <summary>Сериализует состояние базы в JSON (camelCase, инвариантная культура).</summary>
    /// <param name="state">Состояние базы.</param>
    public static string ToJson(BaseState state)
        => BaseSaveState.ToJson(CaptureSave(state));

    /// <summary>
    /// Восстанавливает состояние базы из DTO с валидацией, клампами и отбрасыванием повреждённых данных.
    /// Площадка перегенерируется детерминированно из сохранённых параметров.
    /// </summary>
    /// <param name="save">Сохранённое состояние модуля.</param>
    /// <returns>Восстановленное состояние с проверенными инвариантами.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима или площадка/сохранение некорректны.</exception>
    public static BaseState FromSave(BaseSaveState save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.SchemaVersion != BaseSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы баз: {save.SchemaVersion}."));
        }

        if (save.GalaxyIndex < 0 || save.SystemIndex < 0 || save.BodyIndex < 0)
        {
            throw new InvalidDataException("Отрицательный индекс галактики, системы или тела в сохранении базы.");
        }

        if (!Enum.IsDefined(typeof(BaseSiteKind), save.Kind) || save.Kind == BaseSiteKind.Star)
        {
            throw new InvalidDataException("Некорректный или запрещённый тип площадки в сохранении базы.");
        }

        BaseSite site;
        if (save.PlanetType >= 0)
        {
            if (!Enum.IsDefined(typeof(PlanetType), save.PlanetType))
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Неизвестный тип планеты в сохранении базы: {save.PlanetType}."));
            }

            PlanetType planetType = (PlanetType)save.PlanetType;
            if (planetType == PlanetType.GasGiant)
            {
                throw new InvalidDataException(BaseSiteGenerator.GasGiantRestrictionReason);
            }

            if (save.Kind != BaseSiteKind.Planetary)
            {
                throw new InvalidDataException("Планетарный тип планеты несовместим с космическим типом площадки.");
            }

            site = BaseSiteGenerator.GeneratePlanetary(save.WorldSeed, save.GalaxyIndex, save.SystemIndex, save.BodyIndex, planetType, save.Anchor);
        }
        else
        {
            if (save.Kind == BaseSiteKind.Planetary)
            {
                throw new InvalidDataException("Для планетарной базы в сохранении не указан тип планеты.");
            }

            if (save.Kind != BaseSiteKind.Orbital && save.Kind != BaseSiteKind.Asteroid && save.Kind != BaseSiteKind.Lagrange)
            {
                throw new InvalidDataException("Неизвестный тип космической площадки в сохранении базы.");
            }

            site = BaseSiteGenerator.GenerateOrbital(save.WorldSeed, save.GalaxyIndex, save.SystemIndex, save.BodyIndex, save.Anchor);
        }

        if (!site.CanBuild)
        {
            throw new InvalidDataException(BaseMessages.SiteNotAllowed(site.RestrictionReason));
        }

        if (site.Kind != save.Kind)
        {
            throw new InvalidDataException("Тип площадки в сохранении не совпадает с детерминированной генерацией.");
        }

        string name = NormalizeName(save.Name, site);
        var state = new BaseState(site, name, Math.Clamp(save.Population, 0, MaxPopulation))
        {
            TickCount = Math.Clamp(save.TickCount, 0, MaxCounterValue),
            Morale = Math.Clamp(FiniteOr(save.Morale, InitialMorale), 0.0, 100.0),
            GrowthProgressTicks = Math.Clamp(save.GrowthProgressTicks, 0, GrowthPeriodTicks),
            RationTimerTicks = Math.Clamp(save.RationTimerTicks, 0, RationPeriodTicks),
        };

        if (save.Modules is not null)
        {
            for (int i = 0; i < save.Modules.Count; i++)
            {
                RestoreModule(state, save.Modules[i]);
            }
        }

        if (save.Queue is not null)
        {
            for (int i = 0; i < save.Queue.Count && state.QueueList.Count < MaxQueueLength; i++)
            {
                TryRestoreOrder(state, save.Queue[i]);
            }
        }

        NormalizeRestoredModules(state);
        EnsureStockpileCapacity(state);
        RestoreStockpile(state, save.Stockpile);
        RestoreContributors(state, save.Contributors);
        RecalculatePower(state);
        double fuelCapacity = GetFuelCapacity(state);
        state.Fuel = Math.Clamp(FiniteOr(save.Fuel, 0.0), 0.0, fuelCapacity);
        double shieldCapacity = GetShieldCapacity(state);
        state.ShieldCharge = Math.Clamp(FiniteOr(save.ShieldCharge, 0.0), 0.0, shieldCapacity);
        return state;
    }

    /// <summary>Разбирает JSON и восстанавливает состояние базы с валидацией.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён, версия схемы несовместима или данные некорректны.</exception>
    public static BaseState ReadJson(string json)
        => FromSave(BaseSaveState.FromJson(json));

    /// <summary>Пытается разобрать JSON и восстановить состояние базы без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON корректен и состояние восстановлено.</returns>
    public static bool TryReadJson(string? json, out BaseState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = ReadJson(json);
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
            slots.Add(stack is null
                ? null
                : new StackSaveData
                {
                    ItemId = stack.ItemId,
                    Count = stack.Count,
                    DurabilityPercent = stack.DurabilityPercent,
                    Energy = stack.Energy,
                    GiftId = stack.GiftId,
                    ExtraWeightKg = stack.ExtraWeightKg,
                });
        }

        return new ContainerSaveData
        {
            CapacitySlots = container.CapacitySlots,
            MaxWeightKg = container.MaxWeightKg,
            Slots = slots,
        };
    }

    private static void RestoreModule(BaseState state, BaseModuleSaveData? dto)
    {
        if (dto is null)
        {
            return;
        }

        int slot = dto.SlotIndex;
        if ((uint)slot >= (uint)state.ModuleArray.Length || state.ModuleArray[slot] is not null)
        {
            return;
        }

        if (!Enum.IsDefined(typeof(BaseModuleType), dto.Type))
        {
            return;
        }

        if (dto.Tier < BaseCatalog.MinTier || dto.Tier > BaseCatalog.MaxTier)
        {
            return;
        }

        if (!BaseCatalog.TryGet(dto.Type, dto.Tier, out BaseModuleDefinition? definition) || definition is null)
        {
            return;
        }

        if (!BaseCatalog.IsCompatible(dto.Type, state.Site.Kind))
        {
            return;
        }

        BaseModuleStatus status = Enum.IsDefined(typeof(BaseModuleStatus), dto.Status)
            ? dto.Status
            : BaseModuleStatus.Operational;
        double durability;
        if (status == BaseModuleStatus.Destroyed)
        {
            durability = 0.0;
        }
        else
        {
            durability = Math.Clamp(FiniteOr(dto.Durability, definition.MaxDurability), 0.0, definition.MaxDurability);
            if (status == BaseModuleStatus.Operational && durability <= 0.0)
            {
                status = BaseModuleStatus.Destroyed;
            }
        }

        int buildRequired = GetEffectiveBuildTicks(state.Site, definition.BuildTicks);
        int buildProgress = status == BaseModuleStatus.UnderConstruction
            ? Math.Clamp(dto.BuildProgressTicks, 0, buildRequired)
            : buildRequired;
        int upgradeTier = dto.UpgradeTier;
        int upgradeRequired = 0;
        int upgradeProgress = 0;
        if (upgradeTier > 0)
        {
            if (status == BaseModuleStatus.Operational
                && upgradeTier == dto.Tier + 1
                && upgradeTier <= BaseCatalog.MaxTier
                && BaseCatalog.TryGet(dto.Type, upgradeTier, out BaseModuleDefinition? upgradeDefinition)
                && upgradeDefinition is not null)
            {
                upgradeRequired = GetEffectiveBuildTicks(state.Site, upgradeDefinition.BuildTicks);
                upgradeProgress = Math.Clamp(dto.UpgradeProgressTicks, 0, upgradeRequired);
            }
            else
            {
                upgradeTier = 0;
            }
        }

        state.ModuleArray[slot] = new BaseModuleState
        {
            SlotIndex = slot,
            Type = dto.Type,
            Tier = dto.Tier,
            Status = status,
            Enabled = dto.Enabled,
            Durability = durability,
            BuildProgressTicks = buildProgress,
            BuildTicksRequired = buildRequired,
            UpgradeTier = upgradeTier,
            UpgradeProgressTicks = upgradeProgress,
            UpgradeTicksRequired = upgradeRequired,
            WorkTicks = Math.Clamp(dto.WorkTicks, 0, 100000),
            CycleCount = Math.Clamp(dto.CycleCount, 0, MaxCounterValue),
            Powered = false,
        };
    }

    private static void TryRestoreOrder(BaseState state, BaseOrderSaveData? dto)
    {
        if (dto is null || !Enum.IsDefined(typeof(BaseWorkOrderKind), dto.Kind))
        {
            return;
        }

        int slot = dto.SlotIndex;
        if ((uint)slot >= (uint)state.ModuleArray.Length)
        {
            return;
        }

        if (state.QueueList.Exists(order => order.SlotIndex == slot))
        {
            return;
        }

        BaseModuleState? module = state.ModuleArray[slot];
        if (module is null)
        {
            return;
        }

        if (dto.Kind == BaseWorkOrderKind.Construct)
        {
            if (!Enum.IsDefined(typeof(BaseModuleType), dto.Type))
            {
                return;
            }

            if (dto.TargetTier < BaseCatalog.MinTier || dto.TargetTier > BaseCatalog.MaxTier)
            {
                return;
            }

            if (module.Status != BaseModuleStatus.UnderConstruction || module.Type != dto.Type || module.Tier != dto.TargetTier)
            {
                return;
            }

            int required = GetEffectiveBuildTicks(state.Site, module.Definition.BuildTicks);
            int progress = Math.Clamp(dto.ProgressTicks, 0, required);
            module.BuildTicksRequired = required;
            module.BuildProgressTicks = progress;
            state.QueueList.Add(new BaseWorkOrder
            {
                Kind = BaseWorkOrderKind.Construct,
                SlotIndex = slot,
                Type = module.Type,
                TargetTier = module.Tier,
                ProgressTicks = progress,
                RequiredTicks = required,
            });
        }
        else
        {
            if (module.Status != BaseModuleStatus.Operational || module.UpgradeTier <= 0 || dto.TargetTier != module.UpgradeTier)
            {
                return;
            }

            if (!BaseCatalog.TryGet(module.Type, module.UpgradeTier, out BaseModuleDefinition? target) || target is null)
            {
                return;
            }

            int required = GetEffectiveBuildTicks(state.Site, target.BuildTicks);
            int progress = Math.Clamp(dto.ProgressTicks, 0, required);
            module.UpgradeTicksRequired = required;
            module.UpgradeProgressTicks = progress;
            state.QueueList.Add(new BaseWorkOrder
            {
                Kind = BaseWorkOrderKind.Upgrade,
                SlotIndex = slot,
                Type = module.Type,
                TargetTier = module.UpgradeTier,
                ProgressTicks = progress,
                RequiredTicks = required,
            });
        }
    }

    private static void NormalizeRestoredModules(BaseState state)
    {
        for (int slot = 0; slot < state.ModuleArray.Length; slot++)
        {
            BaseModuleState? module = state.ModuleArray[slot];
            if (module is null)
            {
                continue;
            }

            if (module.Status == BaseModuleStatus.UnderConstruction)
            {
                bool hasConstructOrder = false;
                for (int i = 0; i < state.QueueList.Count; i++)
                {
                    BaseWorkOrder order = state.QueueList[i];
                    if (order.SlotIndex == slot && order.Kind == BaseWorkOrderKind.Construct)
                    {
                        hasConstructOrder = true;
                        break;
                    }
                }

                if (!hasConstructOrder)
                {
                    state.ModuleArray[slot] = null;
                    continue;
                }
            }

            if (module.UpgradeTier > 0)
            {
                bool hasUpgradeOrder = false;
                for (int i = 0; i < state.QueueList.Count; i++)
                {
                    BaseWorkOrder order = state.QueueList[i];
                    if (order.SlotIndex == slot && order.Kind == BaseWorkOrderKind.Upgrade)
                    {
                        hasUpgradeOrder = true;
                        break;
                    }
                }

                if (!hasUpgradeOrder)
                {
                    module.UpgradeTier = 0;
                    module.UpgradeProgressTicks = 0;
                    module.UpgradeTicksRequired = 0;
                }
            }
        }
    }

    private static void RestoreStockpile(BaseState state, ContainerSaveData? data)
    {
        if (data?.Slots is null)
        {
            return;
        }

        ItemContainer container = state.Stockpile;
        for (int i = 0; i < container.CapacitySlots && i < data.Slots.Count; i++)
        {
            StackSaveData? dto = data.Slots[i];
            if (!TryBuildStack(dto, out ItemStack? stack) || stack is null)
            {
                continue;
            }

            ItemDef definition = ItemDefs.GetById(stack.ItemId);
            if (definition.Kind == InventoryItemKind.GiftBox)
            {
                if (stack.GiftId > 0 && stack.ExtraWeightKg > 0.0)
                {
                    stack = stack with { ExtraWeightKg = stack.ExtraWeightKg };
                }
                else
                {
                    stack = stack with { GiftId = 0, ExtraWeightKg = 0.0 };
                }
            }
            else
            {
                stack = stack with { GiftId = 0, ExtraWeightKg = 0.0 };
            }

            if (container.WeightKg + stack.TotalWeightKg > container.MaxWeightKg + WeightEpsilon)
            {
                continue;
            }

            container.LoadSlot(i, stack);
        }
    }

    private static bool TryBuildStack(StackSaveData? dto, out ItemStack? stack)
    {
        stack = null;
        if (dto is null)
        {
            return false;
        }

        if (!ItemDefs.TryGet(dto.ItemId, out ItemDef? definition) || definition is null || dto.Count <= 0)
        {
            return false;
        }

        int count = Math.Clamp(dto.Count, 1, Math.Max(1, definition.StackMax));
        if (definition.Kind == InventoryItemKind.GiftBox)
        {
            count = 1;
        }

        int durability = Math.Clamp(dto.DurabilityPercent, 0, 100);
        int energy = definition.MaxEnergy > 0 ? Math.Clamp(dto.Energy, 0, definition.MaxEnergy) : 0;
        int giftId = definition.Kind == InventoryItemKind.GiftBox ? Math.Max(0, dto.GiftId) : 0;
        double extraWeight = definition.Kind == InventoryItemKind.GiftBox
            && giftId > 0
            && double.IsFinite(dto.ExtraWeightKg)
            && dto.ExtraWeightKg > 0.0
                ? dto.ExtraWeightKg
                : 0.0;
        stack = new ItemStack(dto.ItemId, count, durability, energy, giftId, extraWeight);
        return true;
    }

    private static void RestoreContributors(BaseState state, List<BaseContributorSaveData>? data)
    {
        if (data is null)
        {
            return;
        }

        for (int i = 0; i < data.Count && state.ContributorList.Count < MaxContributors; i++)
        {
            BaseContributorSaveData? dto = data[i];
            if (dto is null || dto.ContributorId < 0)
            {
                continue;
            }

            bool duplicate = false;
            for (int j = 0; j < state.ContributorList.Count; j++)
            {
                if (state.ContributorList[j].ContributorId == dto.ContributorId)
                {
                    duplicate = true;
                    break;
                }
            }

            if (duplicate)
            {
                continue;
            }

            double value = double.IsFinite(dto.ValueCredited)
                ? Math.Clamp(dto.ValueCredited, 0.0, 1e15)
                : 0.0;
            state.ContributorList.Add(new BaseContributor
            {
                ContributorId = dto.ContributorId,
                ItemsContributed = Math.Clamp(dto.ItemsContributed, 0, int.MaxValue),
                ValueCredited = value,
            });
        }

        state.ContributorList.Sort(static (left, right) => left.ContributorId.CompareTo(right.ContributorId));
    }

    private static double FiniteOr(double value, double fallback)
        => double.IsFinite(value) ? value : fallback;
}
