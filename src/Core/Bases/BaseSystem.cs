using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Bases;

/// <summary>
/// Детерминированная система баз: постройка, апгрейды, снос, ремонт, энергобаланс, добыча,
/// производство, крафт/переработка, экипаж, урон, ангар и совместный вклад ресурсов.
/// </summary>
/// <remarks>
/// Модуль автономен: не зависит от симуляции мира, снимка, UI и сети. Все операции меняют
/// <see cref="BaseState"/> детерминированно, без системного времени и системного ГПСЧ; отказы
/// возвращают <see cref="BaseResult"/> с кодом и русским текстом. Для детерминизма добычи
/// используется производный сид <see cref="SeedHelper"/>, привязанный к площадке, слоту и номеру цикла.
/// </remarks>
public static partial class BaseSystem
{
    /// <summary>Базовое число слотов склада без складов-модулей.</summary>
    public const int DefaultStockpileSlots = 8;

    /// <summary>Базовый лимит веса склада без складов-модулей, кг.</summary>
    public const double DefaultStockpileWeightKg = 200.0;

    /// <summary>Максимальная длина очереди строительства.</summary>
    public const int MaxQueueLength = 4;

    /// <summary>Максимальная вместимость склада после всех модулей.</summary>
    public const int MaxStockpileSlots = 512;

    /// <summary>Максимальный лимит веса склада после всех модулей, кг.</summary>
    public const double MaxStockpileWeightKg = 100000.0;

    /// <summary>Период цикла питания экипажа в тиках.</summary>
    public const int RationPeriodTicks = 20;

    /// <summary>Период роста населения (сумма успешных циклов питания) в тиках.</summary>
    public const int GrowthPeriodTicks = 100;

    /// <summary>Период выработки топлива из льда ангаром в тиках.</summary>
    public const int HangarFuelPeriodTicks = 20;

    /// <summary>Начальная мораль новой базы.</summary>
    public const double InitialMorale = 60.0;

    /// <summary>Минимальный комфорт для роста морали и населения.</summary>
    public const double MinComfortForGrowth = 30.0;

    /// <summary>Минимальная мораль для роста населения.</summary>
    public const double MinMoraleForGrowth = 60.0;

    /// <summary>Штраф морали за нехватку еды/воды за цикл питания.</summary>
    public const double MoraleShortagePenalty = 5.0;

    /// <summary>Штраф морали за перенаселение (население больше вместимости жилья).</summary>
    public const double MoraleOvercrowdPenalty = 3.0;

    /// <summary>Прирост морали за сытый и не переполненный цикл при достаточном комфорте.</summary>
    public const double MoraleGain = 1.0;

    /// <summary>Дополнительный прирост морали при работающем медотсеке.</summary>
    public const double MoraleMedbayGain = 1.0;

    /// <summary>Штраф морали за низкий комфорт (при отсутствии других штрафов).</summary>
    public const double MoraleLowComfortPenalty = 1.0;

    /// <summary>Базовый комфорт базы (до модулей).</summary>
    public const double BaseComfort = 10.0;

    /// <summary>Снижение урона защитным рейтингом: 1 % за единицу рейтинга.</summary>
    public const double DefenseDamageReductionPerPoint = 0.01;

    /// <summary>Максимальное снижение урона защитой (доля).</summary>
    public const double MaxDefenseDamageReduction = 0.75;

    /// <summary>Восстановление щита за тик, ед.</summary>
    public const double ShieldRechargePerTick = 0.5;

    /// <summary>Максимальное население базы.</summary>
    public const int MaxPopulation = 1000;

    /// <summary>Максимальное число записей вклада участников.</summary>
    public const int MaxContributors = 64;

    /// <summary>Максимальная длина названия базы.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Максимальное значение счётчиков тиков/циклов в сохранении.</summary>
    public const int MaxCounterValue = 1_000_000_000;

    /// <summary>Проверяет, можно ли основать базу на площадке.</summary>
    /// <param name="site">Площадка.</param>
    /// <returns>Успех или отказ <see cref="BaseErrorCode.SiteNotAllowed"/> с русской причиной.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public static BaseResult ValidateSite(BaseSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (!site.CanBuild)
        {
            return BaseResult.Fail(
                BaseErrorCode.SiteNotAllowed,
                BaseMessages.SiteNotAllowed(site.RestrictionReason));
        }

        if (site.SlotCount <= 0)
        {
            return BaseResult.Fail(BaseErrorCode.SiteNotAllowed, "На площадке нет слотов под модули.");
        }

        return BaseResult.Ok();
    }

    /// <summary>
    /// Пытается основать базу на площадке. Для газового гиганта/звезды возвращает отказ без исключения.
    /// </summary>
    /// <param name="site">Площадка.</param>
    /// <param name="state">Созданное состояние базы или <see langword="null"/>.</param>
    /// <param name="result">Результат операции.</param>
    /// <param name="name">Название базы; пусто — детерминированное имя по площадке.</param>
    /// <param name="initialPopulation">Начальное население (клампится 0..MaxPopulation).</param>
    /// <returns><see langword="true"/>, если база основана.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public static bool TryCreateState(
        BaseSite site,
        out BaseState? state,
        out BaseResult result,
        string? name = null,
        int initialPopulation = 0)
    {
        ArgumentNullException.ThrowIfNull(site);
        result = ValidateSite(site);
        if (!result.Success)
        {
            state = null;
            return false;
        }

        string normalizedName = NormalizeName(name, site);
        state = new BaseState(site, normalizedName, initialPopulation);
        result = BaseResult.Ok();
        return true;
    }

    /// <summary>Создаёт состояние базы на пригодной площадке.</summary>
    /// <param name="site">Площадка.</param>
    /// <param name="name">Название базы; пусто — детерминированное имя.</param>
    /// <param name="initialPopulation">Начальное население (клампится 0..MaxPopulation).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если на площадке строить нельзя (с русской причиной).</exception>
    public static BaseState CreateState(BaseSite site, string? name = null, int initialPopulation = 0)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (!TryCreateState(site, out BaseState? state, out BaseResult result, name, initialPopulation) || state is null)
        {
            throw new ArgumentException(result.Message, nameof(site));
        }

        return state;
    }

    /// <summary>
    /// Устанавливает население базы (прибытие/убыль жителей) с клампом 0..MaxPopulation;
    /// сбрасывает накопленный прогресс роста.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="population">Новое население (≥ 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult SetPopulation(BaseState state, int population)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (population < 0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidParameter, "Население не может быть отрицательным.");
        }

        state.Population = Math.Min(population, MaxPopulation);
        state.GrowthProgressTicks = 0;
        return BaseResult.Ok(count: state.Population);
    }

    /// <summary>Эффективное время постройки/апгрейда с учётом скорости площадки (в тиках).</summary>
    /// <param name="site">Площадка.</param>
    /// <param name="baseTicks">Базовое время из каталога.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public static int GetEffectiveBuildTicks(BaseSite site, int baseTicks)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (baseTicks <= 0)
        {
            return 1;
        }

        int speed = Math.Clamp(site.Restrictions.BuildSpeedPercent, 25, 200);
        long numerator = ((long)baseTicks * 100L) + speed - 1L;
        return (int)Math.Max(1L, numerator / speed);
    }

    /// <summary>Текущее число слотов склада базы с учётом построенных складов.</summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static int GetStockpileSlots(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        int slots = DefaultStockpileSlots;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is null || module.Status != BaseModuleStatus.Operational || !module.Enabled)
            {
                continue;
            }

            slots += module.Definition.StorageSlots;
        }

        return Math.Clamp(slots, DefaultStockpileSlots, MaxStockpileSlots);
    }

    /// <summary>Текущий лимит веса склада базы с учётом построенных складов, кг.</summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static double GetStockpileWeightKg(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        double weight = DefaultStockpileWeightKg;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is null || module.Status != BaseModuleStatus.Operational || !module.Enabled)
            {
                continue;
            }

            weight += module.Definition.StorageWeightKg;
        }

        return Math.Clamp(weight, DefaultStockpileWeightKg, MaxStockpileWeightKg);
    }

    /// <summary>
    /// Начинает постройку модуля в слоте: проверяет совместимость, лимиты, очередь и стоимость,
    /// атомарно списывает ресурсы со склада и ставит задание в очередь.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="type">Тип модуля.</param>
    /// <param name="tier">Тир модуля 1..3.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult StartConstruction(
        BaseState state,
        int slotIndex,
        BaseModuleType type,
        int tier = 1)
    {
        ArgumentNullException.ThrowIfNull(state);
        if ((uint)slotIndex >= (uint)state.ModuleArray.Length)
        {
            return BaseResult.Fail(BaseErrorCode.SlotOutOfRange, BaseMessages.SlotOutOfRange(slotIndex, state.ModuleArray.Length));
        }

        if (state.ModuleArray[slotIndex] is not null)
        {
            return BaseResult.Fail(BaseErrorCode.SlotOccupied, BaseMessages.SlotOccupied(slotIndex));
        }

        if (!Enum.IsDefined(typeof(BaseModuleType), type) || !BaseCatalog.TryGet(type, tier, out BaseModuleDefinition? definition) || definition is null)
        {
            return BaseResult.Fail(BaseErrorCode.UnknownModule, BaseMessages.UnknownModule(type, tier));
        }

        if (!BaseCatalog.IsCompatible(type, state.Site.Kind))
        {
            return BaseResult.Fail(BaseErrorCode.ModuleIncompatible, BaseMessages.ModuleIncompatible(definition, state.Site.Kind));
        }

        if (state.CountModules(type) >= definition.MaxPerBase)
        {
            return BaseResult.Fail(BaseErrorCode.ModuleLimitReached, BaseMessages.ModuleLimitReached(type, definition.MaxPerBase));
        }

        if (state.QueueList.Count >= MaxQueueLength)
        {
            return BaseResult.Fail(BaseErrorCode.QueueFull, BaseMessages.QueueFull(MaxQueueLength));
        }

        if (!CheckResources(state.Stockpile, definition.Cost, out string missing))
        {
            return BaseResult.Fail(BaseErrorCode.InsufficientResources, BaseMessages.InsufficientResources(definition, missing));
        }

        if (!TryTakeResources(state.Stockpile, definition.Cost))
        {
            return BaseResult.Fail(BaseErrorCode.InsufficientResources, BaseMessages.InsufficientResources(definition, missing));
        }

        int requiredTicks = GetEffectiveBuildTicks(state.Site, definition.BuildTicks);
        var module = new BaseModuleState
        {
            SlotIndex = slotIndex,
            Type = type,
            Tier = tier,
            Status = BaseModuleStatus.UnderConstruction,
            Enabled = true,
            Durability = definition.MaxDurability,
            BuildProgressTicks = 0,
            BuildTicksRequired = requiredTicks,
            Powered = false,
        };
        state.ModuleArray[slotIndex] = module;
        state.QueueList.Add(new BaseWorkOrder
        {
            Kind = BaseWorkOrderKind.Construct,
            SlotIndex = slotIndex,
            Type = type,
            TargetTier = tier,
            ProgressTicks = 0,
            RequiredTicks = requiredTicks,
        });
        return BaseResult.Ok(slotIndex);
    }

    /// <summary>
    /// Начинает апгрейд модуля в слоте до следующего тира: проверяет занятость, максимальный тир,
    /// стоимость и ставит задание в очередь. Модуль продолжает работать на старом тире до завершения.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult StartUpgrade(BaseState state, int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(state);
        if ((uint)slotIndex >= (uint)state.ModuleArray.Length)
        {
            return BaseResult.Fail(BaseErrorCode.SlotOutOfRange, BaseMessages.SlotOutOfRange(slotIndex, state.ModuleArray.Length));
        }

        BaseModuleState? module = state.ModuleArray[slotIndex];
        if (module is null)
        {
            return BaseResult.Fail(BaseErrorCode.SlotEmpty, BaseMessages.SlotEmpty(slotIndex));
        }

        if (module.Status == BaseModuleStatus.UnderConstruction)
        {
            return BaseResult.Fail(BaseErrorCode.ModuleUnderConstruction, BaseMessages.ModuleUnderConstruction(slotIndex));
        }

        if (module.Status == BaseModuleStatus.Destroyed)
        {
            return BaseResult.Fail(BaseErrorCode.ModuleDestroyed, $"Модуль в слоте {slotIndex} разрушен: сначала отремонтируйте или снесите его.");
        }

        if (module.UpgradeTier > 0 || HasOrderForSlot(state, slotIndex))
        {
            return BaseResult.Fail(BaseErrorCode.ModuleBusy, BaseMessages.ModuleBusy(slotIndex));
        }

        BaseModuleDefinition current = module.Definition;
        if (module.Tier >= BaseCatalog.MaxTier
            || !BaseCatalog.TryGet(module.Type, module.Tier + 1, out BaseModuleDefinition? target)
            || target is null)
        {
            return BaseResult.Fail(BaseErrorCode.MaxTierReached, BaseMessages.MaxTierReached(current));
        }

        if (state.QueueList.Count >= MaxQueueLength)
        {
            return BaseResult.Fail(BaseErrorCode.QueueFull, BaseMessages.QueueFull(MaxQueueLength));
        }

        if (!CheckResources(state.Stockpile, target.Cost, out string missing))
        {
            return BaseResult.Fail(BaseErrorCode.InsufficientResources, BaseMessages.InsufficientResources(target, missing));
        }

        if (!TryTakeResources(state.Stockpile, target.Cost))
        {
            return BaseResult.Fail(BaseErrorCode.InsufficientResources, BaseMessages.InsufficientResources(target, missing));
        }

        int requiredTicks = GetEffectiveBuildTicks(state.Site, target.BuildTicks);
        module.UpgradeTier = target.Tier;
        module.UpgradeProgressTicks = 0;
        module.UpgradeTicksRequired = requiredTicks;
        state.QueueList.Add(new BaseWorkOrder
        {
            Kind = BaseWorkOrderKind.Upgrade,
            SlotIndex = slotIndex,
            Type = module.Type,
            TargetTier = target.Tier,
            ProgressTicks = 0,
            RequiredTicks = requiredTicks,
        });
        return BaseResult.Ok(slotIndex);
    }

    /// <summary>Сносит модуль из слота (без возврата ресурсов). Слот, занятый стройкой/апгрейдом, не сносится.</summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult Demolish(BaseState state, int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(state);
        if ((uint)slotIndex >= (uint)state.ModuleArray.Length)
        {
            return BaseResult.Fail(BaseErrorCode.SlotOutOfRange, BaseMessages.SlotOutOfRange(slotIndex, state.ModuleArray.Length));
        }

        BaseModuleState? module = state.ModuleArray[slotIndex];
        if (module is null)
        {
            return BaseResult.Fail(BaseErrorCode.SlotEmpty, BaseMessages.SlotEmpty(slotIndex));
        }

        if (HasOrderForSlot(state, slotIndex))
        {
            return BaseResult.Fail(BaseErrorCode.ModuleBusy, BaseMessages.ModuleBusy(slotIndex));
        }

        state.ModuleArray[slotIndex] = null;
        if (module.Type == BaseModuleType.Storage)
        {
            EnsureStockpileCapacity(state);
        }

        RecalculatePower(state);
        state.Fuel = Math.Min(state.Fuel, GetFuelCapacity(state));
        return BaseResult.Ok(slotIndex);
    }

    /// <summary>
    /// Ремонтирует модуль: восстанавливает 25 % максимальной прочности (минимум 1 ед.) за 1 железную руду
    /// со склада. Разрушенный модуль возвращается в строй, если прочность стала больше нуля.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult RepairModule(BaseState state, int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(state);
        if ((uint)slotIndex >= (uint)state.ModuleArray.Length)
        {
            return BaseResult.Fail(BaseErrorCode.SlotOutOfRange, BaseMessages.SlotOutOfRange(slotIndex, state.ModuleArray.Length));
        }

        BaseModuleState? module = state.ModuleArray[slotIndex];
        if (module is null)
        {
            return BaseResult.Fail(BaseErrorCode.SlotEmpty, BaseMessages.SlotEmpty(slotIndex));
        }

        if (module.Status == BaseModuleStatus.UnderConstruction)
        {
            return BaseResult.Fail(BaseErrorCode.ModuleUnderConstruction, BaseMessages.ModuleUnderConstruction(slotIndex));
        }

        BaseModuleDefinition definition = module.Definition;
        if (module.Durability >= definition.MaxDurability - 1e-9)
        {
            return BaseResult.Fail(BaseErrorCode.NotDamaged, BaseMessages.NotDamaged(slotIndex));
        }

        int iron = state.Stockpile.CountOf(ItemDefs.IronOreId);
        if (iron < BaseCatalog.RepairIronCost)
        {
            string detail = string.Create(
                CultureInfo.InvariantCulture,
                $"Железная руда ×{BaseCatalog.RepairIronCost - iron}");
            return BaseResult.Fail(
                BaseErrorCode.InsufficientResources,
                BaseMessages.InsufficientResources(definition, detail));
        }

        if (!RemoveItemFromStockpile(state.Stockpile, ItemDefs.IronOreId, BaseCatalog.RepairIronCost))
        {
            return BaseResult.Fail(BaseErrorCode.InsufficientResources, BaseMessages.InsufficientResources(definition, "Железная руда ×1"));
        }

        double restore = Math.Max(1.0, Math.Ceiling(definition.MaxDurability * BaseCatalog.RepairDurabilityFraction));
        module.Durability = Math.Min(definition.MaxDurability, module.Durability + restore);
        if (module.Status == BaseModuleStatus.Destroyed && module.Durability > 0.0)
        {
            module.Status = BaseModuleStatus.Operational;
        }

        RecalculatePower(state);
        return BaseResult.Ok(slotIndex);
    }

    /// <summary>
    /// Вносит ресурсы на склад базы в рамках совместной стройки и учитывает вклад участника.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="contributorId">Абстрактный идентификатор участника (≥ 0).</param>
    /// <param name="itemId">Идентификатор предмета из <see cref="ItemDefs"/>.</param>
    /// <param name="count">Количество (больше 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult Contribute(BaseState state, int contributorId, int itemId, int count)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (contributorId < 0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidParameter, BaseMessages.InvalidContributor);
        }

        if (!ItemDefs.TryGet(itemId, out ItemDef? definition) || definition is null)
        {
            return BaseResult.Fail(BaseErrorCode.UnknownItem, BaseMessages.UnknownItem(itemId));
        }

        if (count <= 0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidCount, BaseMessages.InvalidCount);
        }

        InventoryResult add = state.Stockpile.TryAdd(itemId, count);
        if (!add.Success)
        {
            return MapInventoryFailure(add);
        }

        RecordContribution(state, contributorId, itemId, count, definition.BaseValue);
        return BaseResult.Ok(itemId: itemId, count: count);
    }

    /// <summary>
    /// Переносит предметы из личного инвентаря игрока на склад базы атомарно (совместный вклад
    /// из инвентаря, без сети). При отказе инвентарь и склад не меняются.
    /// </summary>
    /// <param name="inventory">Система инвентаря игрока.</param>
    /// <param name="state">Состояние базы.</param>
    /// <param name="personalSlot">Индекс слота личного инвентаря.</param>
    /// <param name="count">Количество (больше 0).</param>
    /// <param name="contributorId">Абстрактный идентификатор участника (≥ 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="inventory"/> или <paramref name="state"/> равны <see langword="null"/>.</exception>
    public static BaseResult DepositFromInventory(
        InventorySystem inventory,
        BaseState state,
        int personalSlot,
        int count,
        int contributorId)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(state);
        if (contributorId < 0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidParameter, BaseMessages.InvalidContributor);
        }

        if (count <= 0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidCount, BaseMessages.InvalidCount);
        }

        PlayerInventory personal = inventory.Personal;
        if ((uint)personalSlot >= (uint)personal.CapacitySlots)
        {
            return BaseResult.Fail(BaseErrorCode.SlotOutOfRange, BaseMessages.SlotOutOfRange(personalSlot, personal.CapacitySlots));
        }

        ItemStack? stack = personal.Container.GetSlot(personalSlot);
        if (stack is null)
        {
            return BaseResult.Fail(BaseErrorCode.SlotEmpty, BaseMessages.SlotEmpty(personalSlot));
        }

        if (count > stack.Count)
        {
            return BaseResult.Fail(BaseErrorCode.NotEnoughItems, BaseMessages.NotEnoughItems);
        }

        int itemId = stack.ItemId;
        if (!ItemDefs.TryGet(itemId, out ItemDef? definition) || definition is null)
        {
            return BaseResult.Fail(BaseErrorCode.UnknownItem, BaseMessages.UnknownItem(itemId));
        }

        ItemStack?[] stockSnapshot = state.Stockpile.CloneSlots();
        InventoryResult add = state.Stockpile.TryAdd(itemId, count);
        if (!add.Success)
        {
            return MapInventoryFailure(add);
        }

        ItemStack?[] personalSnapshot = personal.Container.CloneSlots();
        var quickSnapshot = new int[PlayerInventory.QuickSlotCount];
        for (int i = 0; i < quickSnapshot.Length; i++)
        {
            quickSnapshot[i] = personal.QuickSlots[i];
        }

        int activeSlotSnapshot = personal.ActiveToolSlot;
        ToolMode activeModeSnapshot = personal.ActiveToolMode;
        InventoryResult remove = personal.Remove(personalSlot, count);
        if (!remove.Success)
        {
            state.Stockpile.RestoreSlots(stockSnapshot);
            personal.Container.RestoreSlots(personalSnapshot);
            personal.RestoreQuickState(quickSnapshot, activeSlotSnapshot, activeModeSnapshot);
            return MapInventoryFailure(remove);
        }

        RecordContribution(state, contributorId, itemId, count, definition.BaseValue);
        return BaseResult.Ok(personalSlot, itemId, count);
    }

    /// <summary>
    /// Крафт на фабрикаторе базы по рецептам <see cref="RecipeCatalog"/> (<see cref="CraftingRules"/>):
    /// проверяет работающий фабрикатор, списывает ингредиенты со склада и кладёт результат атомарно.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="recipeId">Идентификатор рецепта <see cref="RecipeCatalog"/>.</param>
    /// <param name="count">Количество повторов (больше 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult Craft(BaseState state, string recipeId, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (count <= 0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidCount, BaseMessages.InvalidCount);
        }

        RecalculatePower(state);
        if (!HasActiveModule(state, BaseModuleType.Fabricator))
        {
            return BaseResult.Fail(BaseErrorCode.FabricatorUnavailable, BaseMessages.FabricatorUnavailable);
        }

        if (!RecipeCatalog.TryGet(recipeId, out RecipeDef? recipe) || recipe is null)
        {
            return BaseResult.Fail(BaseErrorCode.UnknownRecipe, BaseMessages.UnknownRecipe(recipeId ?? string.Empty));
        }

        var outputs = new[]
        {
            new RecipeIngredient(recipe.OutputItemId, recipe.OutputCount),
        };
        return ExecuteCraft(state, recipe.Ingredients, outputs, count, recipe.Name);
    }

    /// <summary>
    /// Переработка ресурсов на фабрикаторе базы по правилам <see cref="BaseRefiningCatalog"/>
    /// (атомарно, с проверкой питания фабрикатора).
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="recipeId">Идентификатор рецепта переработки.</param>
    /// <param name="count">Количество повторов (больше 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult Refine(BaseState state, string recipeId, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (count <= 0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidCount, BaseMessages.InvalidCount);
        }

        RecalculatePower(state);
        if (!HasActiveModule(state, BaseModuleType.Fabricator))
        {
            return BaseResult.Fail(BaseErrorCode.FabricatorUnavailable, BaseMessages.FabricatorUnavailable);
        }

        if (!BaseRefiningCatalog.TryGet(recipeId, out BaseRefineRecipe? recipe) || recipe is null)
        {
            return BaseResult.Fail(BaseErrorCode.UnknownRecipe, BaseMessages.UnknownRecipe(recipeId ?? string.Empty));
        }

        return ExecuteCraft(state, recipe.Inputs, recipe.Outputs, count, recipe.Name);
    }

    /// <summary>
    /// Пересчитывает энергобаланс: генераторы дают энергию с КПД площадки, потребители получают
    /// питание по приоритету (жильё → защита → медотсек → сенсор → оранжерея → ангар → фабрикатор →
    /// буровая → склад → генератор); при дефиците низкоприоритетные отключаются. Заодно
    /// синхронизирует слоты/вес склада с текущим набором включённых складов.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BasePowerReport RecalculatePower(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        EnsureStockpileCapacity(state);
        double efficiency = Math.Clamp(state.Site.Restrictions.PowerEfficiencyPercent, 25, 200) / 100.0;
        double generatedRaw = 0.0;
        var consumers = new List<PowerConsumer>();

        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is null)
            {
                continue;
            }

            if (module.Status != BaseModuleStatus.Operational || !module.Enabled)
            {
                module.Powered = false;
                continue;
            }

            BaseModuleDefinition definition = module.Definition;
            if (definition.PowerOutput > 0.0)
            {
                generatedRaw += definition.PowerOutput;
            }

            if (definition.PowerConsumption > 0.0)
            {
                consumers.Add(new PowerConsumer(
                    module,
                    definition.PowerConsumption,
                    BaseCatalog.GetPowerPriority(module.Type),
                    module.SlotIndex));
            }
            else
            {
                module.Powered = true;
            }
        }

        // Сначала отключаем наименее важные потребители (при равном приоритете — с большим индексом слота),
        // пока оставшаяся нагрузка не поместится в выработку. Так высокоприоритетные модули не гаснут
        // из-за того, что низкоприоритетный «влез» в остаток энергии.
        consumers.Sort(static (left, right) =>
        {
            int byPriority = left.Priority.CompareTo(right.Priority);
            return byPriority != 0 ? byPriority : right.Slot.CompareTo(left.Slot);
        });

        double generated = generatedRaw * efficiency;
        double demand = 0.0;
        for (int i = 0; i < consumers.Count; i++)
        {
            consumers[i].Module.Powered = true;
            demand += consumers[i].Demand;
        }

        double remaining = demand;
        var unpowered = new List<int>();
        for (int i = 0; i < consumers.Count; i++)
        {
            if (remaining <= generated + 1e-9)
            {
                break;
            }

            PowerConsumer consumer = consumers[i];
            consumer.Module.Powered = false;
            remaining = Math.Max(0.0, remaining - consumer.Demand);
            unpowered.Add(consumer.Slot);
        }

        double consumed = Math.Min(remaining, generated);
        unpowered.Sort();
        double deficit = Math.Max(0.0, demand - generated);
        double surplus = Math.Max(0.0, generated - consumed);
        return new BasePowerReport(generated, demand, consumed, surplus, deficit, unpowered);
    }

    /// <summary>
    /// Выполняет указанное число детерминированных тиков базы: очередь строительства, энергобаланс,
    /// добыча/производство/топливо, питание и рост экипажа, заряд щита.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="ticks">Число тиков (больше 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseTickResult Tick(BaseState state, int ticks = 1)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (ticks <= 0)
        {
            return BaseTickResult.Invalid(BaseMessages.InvalidTicks);
        }

        var mined = new SortedDictionary<int, int>();
        var produced = new SortedDictionary<int, int>();
        var consumed = new SortedDictionary<int, int>();
        var completedSlots = new List<int>();
        int overflow = 0;
        int rationShortages = 0;
        int constructions = 0;
        int upgrades = 0;
        BasePowerReport power = RecalculatePower(state);

        for (int tick = 0; tick < ticks; tick++)
        {
            power = TickOne(
                state,
                mined,
                produced,
                consumed,
                completedSlots,
                ref overflow,
                ref rationShortages,
                ref constructions,
                ref upgrades);
        }

        RecalculatePower(state);
        return new BaseTickResult(
            true,
            string.Empty,
            ticks,
            state.TickCount,
            power,
            ToFlows(mined),
            ToFlows(produced),
            ToFlows(consumed),
            completedSlots,
            constructions,
            upgrades,
            overflow,
            rationShortages,
            state.Population,
            state.Morale,
            GetMaxCrew(state),
            GetComfort(state));
    }

    /// <summary>Возвращает сводку характеристик и состояния базы (пересчитывает энергобаланс).</summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseStatsSummary GetStats(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        BasePowerReport power = RecalculatePower(state);

        int moduleCount = 0;
        int operational = 0;
        int active = 0;
        int underConstruction = 0;
        int destroyed = 0;
        int maxCrew = 0;
        double comfortBonus = 0.0;
        double defenseRaw = 0.0;
        double shieldCapacity = 0.0;
        double sensorRange = 0.0;
        bool hasFabricator = false;
        bool hasHangar = false;
        bool hasDrill = false;

        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is null)
            {
                continue;
            }

            moduleCount++;
            if (module.Status == BaseModuleStatus.UnderConstruction)
            {
                underConstruction++;
                continue;
            }

            if (module.Status == BaseModuleStatus.Destroyed)
            {
                destroyed++;
                continue;
            }

            operational++;
            if (!module.IsActive)
            {
                continue;
            }

            active++;
            BaseModuleDefinition definition = module.Definition;
            maxCrew += definition.CrewCapacity;
            comfortBonus += definition.Comfort;
            defenseRaw += definition.DefenseRating;
            shieldCapacity += definition.ShieldCapacity;
            if (definition.SensorRangeKm > sensorRange)
            {
                sensorRange = definition.SensorRangeKm;
            }

            if (module.Type == BaseModuleType.Fabricator)
            {
                hasFabricator = true;
            }
            else if (module.Type == BaseModuleType.Hangar)
            {
                hasHangar = true;
            }
            else if (module.Type == BaseModuleType.Drill)
            {
                hasDrill = true;
            }
        }

        double comfort = Math.Clamp(BaseComfort + comfortBonus, 0.0, 100.0);
        double defenseBonusPercent = Math.Clamp(state.Site.Restrictions.DefenseBonusPercent, 0, 50) / 100.0;
        double defenseRating = defenseRaw * (1.0 + defenseBonusPercent);
        double fuelCapacity = GetFuelCapacity(state);
        return new BaseStatsSummary(
            moduleCount,
            operational,
            active,
            power.UnpoweredSlots.Count,
            underConstruction,
            destroyed,
            maxCrew,
            state.Population,
            comfort,
            state.Morale,
            power.Generated,
            power.Demand,
            power.Deficit,
            defenseRating,
            shieldCapacity,
            Math.Clamp(state.ShieldCharge, 0.0, shieldCapacity),
            sensorRange,
            state.Stockpile.CapacitySlots,
            state.Stockpile.MaxWeightKg,
            fuelCapacity,
            Math.Clamp(state.Fuel, 0.0, fuelCapacity),
            hasFabricator,
            hasHangar,
            hasDrill);
    }

    /// <summary>
    /// Применяет урон к базе: защитный рейтинг срезает часть урона, щит поглощает остаток,
    /// оставшееся делится поровну между работоспособными модулями. Разрушенные модули (прочность 0)
    /// не работают до ремонта.
    /// </summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="amount">Входящий урон (конечное положительное число).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseDamageResult ApplyDamage(BaseState state, double amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return new BaseDamageResult(false, BaseMessages.InvalidDamage, 0.0, 0.0, 0.0, 0.0, 0, Array.Empty<int>());
        }

        RecalculatePower(state);
        var targets = new List<BaseModuleState>();
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is not null && module.Status == BaseModuleStatus.Operational)
            {
                targets.Add(module);
            }
        }

        if (targets.Count == 0)
        {
            return new BaseDamageResult(false, BaseMessages.NoDamageTargets, amount, 0.0, 0.0, 0.0, 0, Array.Empty<int>());
        }

        double defenseRating = GetDefenseRating(state);
        double reduction = Math.Clamp(defenseRating * DefenseDamageReductionPerPoint, 0.0, MaxDefenseDamageReduction);
        double afterDefense = amount * (1.0 - reduction);
        double absorbedByDefense = amount - afterDefense;

        double shieldCapacity = GetShieldCapacity(state);
        state.ShieldCharge = Math.Clamp(state.ShieldCharge, 0.0, shieldCapacity);
        double absorbedByShield = Math.Min(state.ShieldCharge, afterDefense);
        state.ShieldCharge -= absorbedByShield;
        double remaining = afterDefense - absorbedByShield;
        double share = remaining / targets.Count;

        int destroyedCount = 0;
        bool storageDestroyed = false;
        var damagedSlots = new List<int>(targets.Count);
        if (remaining > 0.0)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                BaseModuleState target = targets[i];
                damagedSlots.Add(target.SlotIndex);
                double after = target.Durability - share;
                if (after <= 1e-9)
                {
                    target.Durability = 0.0;
                    target.Status = BaseModuleStatus.Destroyed;
                    target.Powered = false;
                    destroyedCount++;
                    if (target.Type == BaseModuleType.Storage)
                    {
                        storageDestroyed = true;
                    }
                }
                else
                {
                    target.Durability = after;
                }
            }
        }

        if (storageDestroyed)
        {
            EnsureStockpileCapacity(state);
        }

        RecalculatePower(state);
        state.ShieldCharge = Math.Min(state.ShieldCharge, GetShieldCapacity(state));
        state.Fuel = Math.Min(state.Fuel, GetFuelCapacity(state));
        return new BaseDamageResult(
            true,
            string.Empty,
            amount,
            absorbedByDefense,
            absorbedByShield,
            remaining,
            destroyedCount,
            damagedSlots);
    }

    /// <summary>Возвращает сводку по причалу/ангару базы (док, ремонт корабля, бак, топливо из льда).</summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseDockInfo GetDockInfo(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RecalculatePower(state);
        bool hasDock = false;
        int dockCapacity = 0;
        double repairPerTick = 0.0;
        double fuelPerCycle = 0.0;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is null || module.Type != BaseModuleType.Hangar || !module.IsActive)
            {
                continue;
            }

            BaseModuleDefinition definition = module.Definition;
            hasDock = true;
            dockCapacity += definition.DockCapacity;
            repairPerTick += definition.ShipRepairPerTick;
            fuelPerCycle += definition.FuelPerCycle;
        }

        double capacity = GetFuelCapacity(state);
        return new BaseDockInfo(
            hasDock,
            dockCapacity,
            repairPerTick,
            capacity,
            Math.Clamp(state.Fuel, 0.0, capacity),
            fuelPerCycle);
    }

    /// <summary>Заливает топливо в бак ангара базы (без расхода ресурсов; для заправки от корабля/станции).</summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="amount">Количество топлива (конечное положительное число).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseResult AddFuel(BaseState state, double amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return BaseResult.Fail(BaseErrorCode.InvalidParameter, BaseMessages.InvalidParameter);
        }

        RecalculatePower(state);
        if (!HasActiveModule(state, BaseModuleType.Hangar))
        {
            return BaseResult.Fail(BaseErrorCode.HangarUnavailable, BaseMessages.HangarUnavailable);
        }

        double capacity = GetFuelCapacity(state);
        if (state.Fuel >= capacity - 1e-9)
        {
            return BaseResult.Fail(BaseErrorCode.AlreadyAtMaximum, BaseMessages.FuelTankFull);
        }

        double added = Math.Min(amount, capacity - Math.Max(0.0, state.Fuel));
        state.Fuel = Math.Min(capacity, state.Fuel + added);
        return BaseResult.Ok(count: (int)Math.Round(added));
    }

    /// <summary>Заправляет корабль из бака ангара базы (нужен работающий ангар с питанием).</summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="shipFuel">Текущее топливо корабля.</param>
    /// <param name="shipMaxFuel">Максимальный бак корабля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BaseRefuelResult RefuelShip(BaseState state, double shipFuel, double shipMaxFuel)
    {
        ArgumentNullException.ThrowIfNull(state);
        double capacity = GetFuelCapacity(state);
        if (!double.IsFinite(shipMaxFuel) || shipMaxFuel <= 0.0 || !double.IsFinite(shipFuel))
        {
            return new BaseRefuelResult(
                false,
                BaseMessages.InvalidParameter,
                0.0,
                double.IsFinite(shipFuel) ? shipFuel : 0.0,
                Math.Clamp(state.Fuel, 0.0, capacity),
                capacity);
        }

        double current = Math.Clamp(shipFuel, 0.0, shipMaxFuel);
        RecalculatePower(state);
        if (!HasActiveModule(state, BaseModuleType.Hangar))
        {
            return new BaseRefuelResult(false, BaseMessages.HangarUnavailable, 0.0, current, Math.Clamp(state.Fuel, 0.0, capacity), capacity);
        }

        if (current >= shipMaxFuel - 1e-9)
        {
            return new BaseRefuelResult(false, BaseMessages.ShipTankFull, 0.0, current, Math.Clamp(state.Fuel, 0.0, capacity), capacity);
        }

        double available = Math.Clamp(state.Fuel, 0.0, capacity);
        if (available <= 1e-9)
        {
            return new BaseRefuelResult(false, BaseMessages.NoFuelInHangar, 0.0, current, 0.0, capacity);
        }

        double added = Math.Min(shipMaxFuel - current, available);
        state.Fuel = Math.Max(0.0, available - added);
        return new BaseRefuelResult(true, string.Empty, added, current + added, state.Fuel, capacity);
    }

    private static BasePowerReport TickOne(
        BaseState state,
        SortedDictionary<int, int> mined,
        SortedDictionary<int, int> produced,
        SortedDictionary<int, int> consumed,
        List<int> completedSlots,
        ref int overflow,
        ref int rationShortages,
        ref int constructions,
        ref int upgrades)
    {
        state.TickCount++;

        if (state.QueueList.Count > 0)
        {
            BaseWorkOrder order = state.QueueList[0];
            order.ProgressTicks++;
            BaseModuleState? activeModule = state.GetModule(order.SlotIndex);
            if (activeModule is not null)
            {
                if (order.Kind == BaseWorkOrderKind.Construct && activeModule.Status == BaseModuleStatus.UnderConstruction)
                {
                    activeModule.BuildProgressTicks = Math.Min(order.ProgressTicks, activeModule.BuildTicksRequired);
                }
                else if (order.Kind == BaseWorkOrderKind.Upgrade && activeModule.UpgradeTier > 0)
                {
                    activeModule.UpgradeProgressTicks = Math.Min(order.ProgressTicks, activeModule.UpgradeTicksRequired);
                }
            }

            if (order.ProgressTicks >= order.RequiredTicks)
            {
                state.QueueList.RemoveAt(0);
                BaseModuleState? module = state.GetModule(order.SlotIndex);
                if (order.Kind == BaseWorkOrderKind.Construct)
                {
                    if (module is not null && module.Status == BaseModuleStatus.UnderConstruction)
                    {
                        module.Status = BaseModuleStatus.Operational;
                        module.BuildProgressTicks = module.BuildTicksRequired;
                        if (module.Durability <= 0.0)
                        {
                            module.Durability = module.Definition.MaxDurability;
                        }

                        module.Powered = false;
                        if (module.Type == BaseModuleType.Storage)
                        {
                            EnsureStockpileCapacity(state);
                        }

                        constructions++;
                        completedSlots.Add(order.SlotIndex);
                    }
                }
                else if (order.Kind == BaseWorkOrderKind.Upgrade)
                {
                    if (module is not null && module.Status != BaseModuleStatus.UnderConstruction && module.Tier < order.TargetTier)
                    {
                        module.Tier = order.TargetTier;
                        module.UpgradeTier = 0;
                        module.UpgradeProgressTicks = 0;
                        module.UpgradeTicksRequired = 0;
                        module.Durability = module.Definition.MaxDurability;
                        if (module.Type == BaseModuleType.Storage)
                        {
                            EnsureStockpileCapacity(state);
                        }

                        upgrades++;
                        completedSlots.Add(order.SlotIndex);
                    }
                }
            }
        }

        BasePowerReport power = RecalculatePower(state);

        for (int slot = 0; slot < state.ModuleArray.Length; slot++)
        {
            BaseModuleState? module = state.ModuleArray[slot];
            if (module is null || !module.IsActive)
            {
                continue;
            }

            BaseModuleDefinition definition = module.Definition;
            if (module.Type == BaseModuleType.Drill)
            {
                TickDrill(state, module, definition, mined, ref overflow);
            }
            else if (module.Type == BaseModuleType.Greenhouse)
            {
                TickGreenhouse(state, module, definition, produced, ref overflow);
            }
            else if (module.Type == BaseModuleType.Hangar)
            {
                TickHangar(state, module, definition, consumed);
            }
        }

        TickCrew(state, consumed, ref rationShortages);

        double shieldCapacity = GetShieldCapacity(state);
        if (shieldCapacity <= 0.0)
        {
            state.ShieldCharge = 0.0;
        }
        else
        {
            state.ShieldCharge = Math.Min(shieldCapacity, Math.Max(0.0, state.ShieldCharge) + ShieldRechargePerTick);
        }

        state.Fuel = Math.Min(Math.Max(0.0, state.Fuel), GetFuelCapacity(state));
        return power;
    }

    private static void TickDrill(
        BaseState state,
        BaseModuleState module,
        BaseModuleDefinition definition,
        SortedDictionary<int, int> mined,
        ref int overflow)
    {
        if (definition.MiningUnitsPerCycle <= 0 || definition.MiningPeriodTicks <= 0)
        {
            return;
        }

        module.WorkTicks++;
        if (module.WorkTicks < definition.MiningPeriodTicks)
        {
            return;
        }

        module.WorkTicks = 0;
        int cycleIndex = module.CycleCount;
        module.CycleCount++;
        IReadOnlyList<BaseResourceVein> veins = state.Site.ResourceVeins;
        if (veins.Count == 0)
        {
            return;
        }

        int eligibleCount = 0;
        for (int i = 0; i < veins.Count; i++)
        {
            if ((int)veins[i].RequiredTier <= module.Tier)
            {
                eligibleCount++;
            }
        }

        if (eligibleCount <= 0)
        {
            return;
        }

        var random = new DeterministicRandom(SeedHelper.Combine(
            state.Site.SiteSeed,
            SeedHelper.FromString("base-mining"),
            unchecked((ulong)(uint)module.SlotIndex),
            unchecked((ulong)(uint)cycleIndex),
            unchecked((ulong)(uint)module.Tier)));
        int pick = random.NextInt(eligibleCount);
        BaseResourceVein chosen = veins[0];
        int seen = 0;
        for (int i = 0; i < veins.Count; i++)
        {
            if ((int)veins[i].RequiredTier > module.Tier)
            {
                continue;
            }

            if (seen == pick)
            {
                chosen = veins[i];
                break;
            }

            seen++;
        }

        int amount = Math.Max(1, (chosen.Richness * definition.MiningUnitsPerCycle) / 30);
        InventoryResult add = state.Stockpile.TryAdd(chosen.ItemId, amount);
        if (add.Success)
        {
            AddFlow(mined, chosen.ItemId, amount);
        }
        else
        {
            overflow += amount;
        }
    }

    private static void TickGreenhouse(
        BaseState state,
        BaseModuleState module,
        BaseModuleDefinition definition,
        SortedDictionary<int, int> produced,
        ref int overflow)
    {
        if (definition.ProductionItemId < 0 || definition.ProductionUnitsPerCycle <= 0 || definition.ProductionPeriodTicks <= 0)
        {
            return;
        }

        module.WorkTicks++;
        if (module.WorkTicks < definition.ProductionPeriodTicks)
        {
            return;
        }

        module.WorkTicks = 0;
        int units = definition.ProductionUnitsPerCycle;
        InventoryResult add = state.Stockpile.TryAdd(definition.ProductionItemId, units);
        if (add.Success)
        {
            AddFlow(produced, definition.ProductionItemId, units);
        }
        else
        {
            overflow += units;
        }
    }

    private static void TickHangar(
        BaseState state,
        BaseModuleState module,
        BaseModuleDefinition definition,
        SortedDictionary<int, int> consumed)
    {
        if (definition.FuelPerCycle <= 0.0)
        {
            return;
        }

        module.WorkTicks++;
        if (module.WorkTicks < HangarFuelPeriodTicks)
        {
            return;
        }

        module.WorkTicks = 0;
        double capacity = GetFuelCapacity(state);
        if (state.Fuel >= capacity - 1e-9)
        {
            return;
        }

        if (state.Stockpile.CountOf(ItemDefs.IceId) < 1)
        {
            return;
        }

        if (RemoveItemFromStockpile(state.Stockpile, ItemDefs.IceId, 1))
        {
            state.Fuel = Math.Min(capacity, Math.Max(0.0, state.Fuel) + definition.FuelPerCycle);
            AddFlow(consumed, ItemDefs.IceId, 1);
        }
    }

    private static void TickCrew(BaseState state, SortedDictionary<int, int> consumed, ref int rationShortages)
    {
        state.RationTimerTicks++;
        if (state.RationTimerTicks < RationPeriodTicks)
        {
            return;
        }

        state.RationTimerTicks = 0;
        if (state.Population <= 0)
        {
            state.GrowthProgressTicks = 0;
            return;
        }

        int maxCrew = GetMaxCrew(state);
        double comfort = GetComfort(state);
        bool medbayActive = HasActiveModule(state, BaseModuleType.Medbay);
        int population = state.Population;
        int foodNeed = population;
        int waterNeed = population;
        bool shortage = state.Stockpile.CountOf(ItemDefs.PlantFoodId) < foodNeed
            || state.Stockpile.CountOf(ItemDefs.WaterId) < waterNeed;

        if (!shortage)
        {
            if (RemoveItemFromStockpile(state.Stockpile, ItemDefs.PlantFoodId, foodNeed)
                && RemoveItemFromStockpile(state.Stockpile, ItemDefs.WaterId, waterNeed))
            {
                AddFlow(consumed, ItemDefs.PlantFoodId, foodNeed);
                AddFlow(consumed, ItemDefs.WaterId, waterNeed);
            }
            else
            {
                shortage = true;
            }
        }

        if (shortage)
        {
            rationShortages++;
        }

        double morale = state.Morale;
        bool overcrowded = population > maxCrew;
        if (shortage)
        {
            morale -= MoraleShortagePenalty;
        }

        if (overcrowded)
        {
            morale -= MoraleOvercrowdPenalty;
        }

        if (!shortage && !overcrowded)
        {
            if (comfort >= MinComfortForGrowth)
            {
                morale += MoraleGain + (medbayActive ? MoraleMedbayGain : 0.0);
            }
            else
            {
                morale -= MoraleLowComfortPenalty;
            }
        }

        state.Morale = Math.Clamp(morale, 0.0, 100.0);
        bool canGrow = !shortage
            && population < maxCrew
            && comfort >= MinComfortForGrowth
            && state.Morale >= MinMoraleForGrowth
            && population < MaxPopulation;
        if (canGrow)
        {
            state.GrowthProgressTicks += RationPeriodTicks;
            if (state.GrowthProgressTicks >= GrowthPeriodTicks)
            {
                state.Population = Math.Min(MaxPopulation, population + 1);
                state.GrowthProgressTicks = 0;
            }
        }
        else
        {
            state.GrowthProgressTicks = 0;
        }
    }

    private static int GetMaxCrew(BaseState state)
    {
        int capacity = 0;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is not null && module.IsActive && module.Type == BaseModuleType.Habitat)
            {
                capacity += module.Definition.CrewCapacity;
            }
        }

        return capacity;
    }

    private static double GetComfort(BaseState state)
    {
        double bonus = 0.0;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is not null && module.IsActive)
            {
                bonus += module.Definition.Comfort;
            }
        }

        return Math.Clamp(BaseComfort + bonus, 0.0, 100.0);
    }

    private static double GetDefenseRating(BaseState state)
    {
        double raw = 0.0;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is not null && module.IsActive && module.Type == BaseModuleType.Defense)
            {
                raw += module.Definition.DefenseRating;
            }
        }

        double bonusPercent = Math.Clamp(state.Site.Restrictions.DefenseBonusPercent, 0, 50) / 100.0;
        return raw * (1.0 + bonusPercent);
    }

    private static double GetShieldCapacity(BaseState state)
    {
        double capacity = 0.0;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is not null && module.IsActive && module.Type == BaseModuleType.Defense)
            {
                capacity += module.Definition.ShieldCapacity;
            }
        }

        return capacity;
    }

    private static double GetFuelCapacity(BaseState state)
    {
        double capacity = 0.0;
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is not null
                && module.Type == BaseModuleType.Hangar
                && module.Status == BaseModuleStatus.Operational
                && module.Enabled)
            {
                capacity += module.Definition.FuelCapacity;
            }
        }

        return capacity;
    }

    private static bool HasActiveModule(BaseState state, BaseModuleType type)
    {
        for (int i = 0; i < state.ModuleArray.Length; i++)
        {
            BaseModuleState? module = state.ModuleArray[i];
            if (module is not null && module.Type == type && module.IsActive)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasOrderForSlot(BaseState state, int slotIndex)
    {
        for (int i = 0; i < state.QueueList.Count; i++)
        {
            if (state.QueueList[i].SlotIndex == slotIndex)
            {
                return true;
            }
        }

        return false;
    }

    private static BaseResult ExecuteCraft(
        BaseState state,
        IReadOnlyList<RecipeIngredient> inputs,
        IReadOnlyList<RecipeIngredient> outputs,
        int count,
        string displayName)
    {
        var scaledInputs = new int[inputs.Count];
        for (int i = 0; i < inputs.Count; i++)
        {
            long total = (long)inputs[i].Count * count;
            if (total <= 0 || total > int.MaxValue)
            {
                return BaseResult.Fail(BaseErrorCode.InvalidCount, BaseMessages.InvalidCount);
            }

            scaledInputs[i] = (int)total;
        }

        var scaledOutputs = new int[outputs.Count];
        for (int i = 0; i < outputs.Count; i++)
        {
            long total = (long)outputs[i].Count * count;
            if (total <= 0 || total > int.MaxValue)
            {
                return BaseResult.Fail(BaseErrorCode.InvalidCount, BaseMessages.InvalidCount);
            }

            scaledOutputs[i] = (int)total;
        }

        var missing = new List<string>();
        for (int i = 0; i < inputs.Count; i++)
        {
            int have = state.Stockpile.CountOf(inputs[i].ItemId);
            if (have < scaledInputs[i])
            {
                string name = ItemDefs.TryGet(inputs[i].ItemId, out ItemDef? definition) && definition is not null
                    ? definition.Name
                    : string.Create(CultureInfo.InvariantCulture, $"id={inputs[i].ItemId}");
                missing.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{name} ×{scaledInputs[i] - have}"));
            }
        }

        if (missing.Count > 0)
        {
            return BaseResult.Fail(
                BaseErrorCode.MissingIngredients,
                BaseMessages.MissingIngredients(displayName, string.Join("; ", missing)));
        }

        ItemStack?[] snapshot = state.Stockpile.CloneSlots();
        for (int i = 0; i < inputs.Count; i++)
        {
            if (!RemoveItemFromStockpile(state.Stockpile, inputs[i].ItemId, scaledInputs[i]))
            {
                state.Stockpile.RestoreSlots(snapshot);
                return BaseResult.Fail(BaseErrorCode.MissingIngredients, BaseMessages.MissingIngredients(displayName, string.Empty));
            }
        }

        for (int i = 0; i < outputs.Count; i++)
        {
            InventoryResult add = state.Stockpile.TryAdd(outputs[i].ItemId, scaledOutputs[i]);
            if (!add.Success)
            {
                state.Stockpile.RestoreSlots(snapshot);
                return BaseResult.Fail(BaseErrorCode.CraftOutputNoRoom, BaseMessages.CraftOutputNoRoom(displayName, add.Message));
            }
        }

        return BaseResult.Ok(itemId: outputs[0].ItemId, count: scaledOutputs[0]);
    }

    private static void EnsureStockpileCapacity(BaseState state)
    {
        int targetSlots = GetStockpileSlots(state);
        double targetWeight = GetStockpileWeightKg(state);
        ItemContainer old = state.Stockpile;
        if (old.CapacitySlots == targetSlots && Math.Abs(old.MaxWeightKg - targetWeight) < 1e-9)
        {
            return;
        }

        int slots = Math.Max(targetSlots, old.UsedSlots);
        double weight = Math.Max(targetWeight, old.WeightKg);
        if (!double.IsFinite(weight) || weight <= 0.0)
        {
            weight = targetWeight;
        }

        var fresh = new ItemContainer(StorageKind.ShipHold, slots, weight);
        int write = 0;
        for (int i = 0; i < old.CapacitySlots; i++)
        {
            ItemStack? stack = old.GetSlot(i);
            if (stack is null)
            {
                continue;
            }

            if (write < slots)
            {
                fresh.LoadSlot(write, stack);
                write++;
            }
        }

        state.Stockpile = fresh;
    }

    private static bool CheckResources(ItemContainer container, IReadOnlyList<BaseResourceCost> costs, out string missing)
    {
        var parts = new List<string>();
        for (int i = 0; i < costs.Count; i++)
        {
            int have = container.CountOf(costs[i].ItemId);
            if (have < costs[i].Count)
            {
                string name = ItemDefs.TryGet(costs[i].ItemId, out ItemDef? definition) && definition is not null
                    ? definition.Name
                    : string.Create(CultureInfo.InvariantCulture, $"id={costs[i].ItemId}");
                parts.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{name} ×{costs[i].Count - have}"));
            }
        }

        missing = string.Join("; ", parts);
        return parts.Count == 0;
    }

    private static bool TryTakeResources(ItemContainer container, IReadOnlyList<BaseResourceCost> costs)
    {
        ItemStack?[] snapshot = container.CloneSlots();
        for (int i = 0; i < costs.Count; i++)
        {
            if (!RemoveItemFromStockpile(container, costs[i].ItemId, costs[i].Count))
            {
                container.RestoreSlots(snapshot);
                return false;
            }
        }

        return true;
    }

    private static bool RemoveItemFromStockpile(ItemContainer container, int itemId, int count)
    {
        if (count <= 0)
        {
            return false;
        }

        if (container.CountOf(itemId) < count)
        {
            return false;
        }

        int remaining = count;
        for (int slot = 0; slot < container.CapacitySlots && remaining > 0; slot++)
        {
            ItemStack? stack = container.GetSlot(slot);
            if (stack is null || stack.ItemId != itemId)
            {
                continue;
            }

            int take = Math.Min(remaining, stack.Count);
            InventoryResult result = container.Remove(slot, take);
            if (!result.Success)
            {
                return false;
            }

            remaining -= take;
        }

        return remaining == 0;
    }

    private static void RecordContribution(
        BaseState state,
        int contributorId,
        int itemId,
        int count,
        double baseValue)
    {
        BaseContributor? existing = null;
        for (int i = 0; i < state.ContributorList.Count; i++)
        {
            if (state.ContributorList[i].ContributorId == contributorId)
            {
                existing = state.ContributorList[i];
                break;
            }
        }

        if (existing is null)
        {
            existing = new BaseContributor { ContributorId = contributorId };
            int insertAt = 0;
            while (insertAt < state.ContributorList.Count && state.ContributorList[insertAt].ContributorId < contributorId)
            {
                insertAt++;
            }

            state.ContributorList.Insert(insertAt, existing);
        }

        long items = (long)existing.ItemsContributed + count;
        existing.ItemsContributed = items > int.MaxValue ? int.MaxValue : (int)items;
        existing.ValueCredited += baseValue * count;
    }

    private static BaseResult MapInventoryFailure(InventoryResult result)
    {
        BaseErrorCode code = result.Code switch
        {
            InventoryErrorCode.UnknownItem => BaseErrorCode.UnknownItem,
            InventoryErrorCode.InvalidCount => BaseErrorCode.InvalidCount,
            InventoryErrorCode.TooHeavy or InventoryErrorCode.NoFreeSlot or InventoryErrorCode.StackLimitExceeded => BaseErrorCode.StorageFull,
            InventoryErrorCode.NotEnoughItems => BaseErrorCode.NotEnoughItems,
            InventoryErrorCode.SlotOutOfRange => BaseErrorCode.SlotOutOfRange,
            InventoryErrorCode.EmptySlot => BaseErrorCode.SlotEmpty,
            _ => BaseErrorCode.InvalidParameter,
        };
        string message = code == BaseErrorCode.StorageFull
            ? BaseMessages.StorageFull(result.Message)
            : string.IsNullOrEmpty(result.Message) ? BaseMessages.InvalidParameter : result.Message;
        return BaseResult.Fail(code, message);
    }

    private static void AddFlow(SortedDictionary<int, int> flows, int itemId, int count)
    {
        if (count <= 0)
        {
            return;
        }

        flows.TryGetValue(itemId, out int current);
        long total = (long)current + count;
        flows[itemId] = total > int.MaxValue ? int.MaxValue : (int)total;
    }

    private static BaseItemFlow[] ToFlows(SortedDictionary<int, int> flows)
    {
        if (flows.Count == 0)
        {
            return Array.Empty<BaseItemFlow>();
        }

        var list = new BaseItemFlow[flows.Count];
        int index = 0;
        foreach (KeyValuePair<int, int> pair in flows)
        {
            list[index] = new BaseItemFlow(pair.Key, pair.Value);
            index++;
        }

        return list;
    }

    private static string NormalizeName(string? name, BaseSite site)
    {
        string value = string.IsNullOrWhiteSpace(name) ? BaseMessages.DefaultBaseName(site) : name.Trim();
        if (value.Length > MaxNameLength)
        {
            value = value.Substring(0, MaxNameLength);
        }

        return value;
    }

    private readonly record struct PowerConsumer(
        BaseModuleState Module,
        double Demand,
        int Priority,
        int Slot);
}
