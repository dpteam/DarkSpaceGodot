using System;

namespace DarkSpace.Core.Bases;

/// <summary>
/// Детерминированные команды редактора базы: постройка, снос и апгрейд модулей.
/// </summary>
/// <remarks>
/// Слой размещения не дублирует экономику Phase 0: после валидации он вызывает
/// <see cref="BaseSystem.StartConstruction"/>, <see cref="BaseSystem.Demolish"/> и
/// <see cref="BaseSystem.StartUpgrade"/>, поэтому модули остаются реальными объектами
/// <see cref="BaseState"/> в бесшовном мире, а не отдельной «схемой постройки».
/// </remarks>
public static class BasePlacementSystem
{
    /// <summary>Оценивает размещение без изменения базы (призрак в редакторе).</summary>
    /// <param name="placement">Состояние редактора.</param>
    /// <param name="candidate">Заявка на постройку.</param>
    public static BasePlacementPreview Preview(BasePlacementState placement, BasePlacementCandidate candidate)
        => BasePlacementValidator.Evaluate(placement, candidate);

    /// <summary>Строит модуль: валидирует размещение, списывает ресурсы и ставит стройку в очередь.</summary>
    /// <param name="placement">Состояние редактора.</param>
    /// <param name="candidate">Заявка на постройку.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="placement"/> или <paramref name="candidate"/> равны <see langword="null"/>.</exception>
    public static BasePlacementActionResult Build(BasePlacementState placement, BasePlacementCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(placement);
        ArgumentNullException.ThrowIfNull(candidate);
        BasePlacementPreview preview = BasePlacementValidator.Evaluate(placement, candidate);
        if (!preview.CanBuild)
        {
            return BasePlacementActionResult.Fail(preview.Code, preview.Message, preview, candidate.AnchorSlot);
        }

        BaseResult world = BaseSystem.StartConstruction(
            placement.Base,
            candidate.AnchorSlot,
            candidate.Type,
            candidate.Tier);
        if (!world.Success)
        {
            return BasePlacementActionResult.Fail(MapWorldError(world.Code), world.Message, preview, candidate.AnchorSlot);
        }

        placement.SetEntry(new BasePlacementEntry(
            candidate.AnchorSlot,
            candidate.Type,
            candidate.Tier,
            candidate.Rotation));
        return BasePlacementActionResult.Ok(preview, candidate.AnchorSlot);
    }

    /// <summary>Сносит модуль в слоте и удаляет его метаданные размещения.</summary>
    /// <param name="placement">Состояние редактора.</param>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="placement"/> равен <see langword="null"/>.</exception>
    public static BasePlacementActionResult Demolish(BasePlacementState placement, int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if ((uint)slotIndex >= (uint)placement.Base.Site.SlotCount)
        {
            return BasePlacementActionResult.Fail(
                BasePlacementErrorCode.SlotOutOfRange,
                BaseMessages.SlotOutOfRange(slotIndex, placement.Base.Site.SlotCount));
        }

        if (placement.Base.GetModule(slotIndex) is null)
        {
            return BasePlacementActionResult.Fail(BasePlacementErrorCode.SlotEmpty, BaseMessages.SlotEmpty(slotIndex));
        }

        BaseResult world = BaseSystem.Demolish(placement.Base, slotIndex);
        if (!world.Success)
        {
            return BasePlacementActionResult.Fail(MapWorldError(world.Code), world.Message, null, slotIndex);
        }

        placement.RemoveEntry(slotIndex);
        return BasePlacementActionResult.Ok(
            OperationPreview(placement, slotIndex, true, BasePlacementErrorCode.None, string.Empty),
            slotIndex);
    }

    /// <summary>Начинает апгрейд модуля в слоте до следующего тира.</summary>
    /// <param name="placement">Состояние редактора.</param>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="placement"/> равен <see langword="null"/>.</exception>
    public static BasePlacementActionResult Upgrade(BasePlacementState placement, int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if ((uint)slotIndex >= (uint)placement.Base.Site.SlotCount)
        {
            return BasePlacementActionResult.Fail(
                BasePlacementErrorCode.SlotOutOfRange,
                BaseMessages.SlotOutOfRange(slotIndex, placement.Base.Site.SlotCount));
        }

        BaseModuleState? module = placement.Base.GetModule(slotIndex);
        if (module is null)
        {
            return BasePlacementActionResult.Fail(BasePlacementErrorCode.SlotEmpty, BaseMessages.SlotEmpty(slotIndex));
        }

        BaseResult world = BaseSystem.StartUpgrade(placement.Base, slotIndex);
        if (!world.Success)
        {
            return BasePlacementActionResult.Fail(
                MapWorldError(world.Code),
                world.Message,
                OperationPreview(placement, slotIndex, false, MapWorldError(world.Code), world.Message),
                slotIndex);
        }

        return BasePlacementActionResult.Ok(
            OperationPreview(placement, slotIndex, true, BasePlacementErrorCode.None, string.Empty),
            slotIndex);
    }

    /// <summary>Синхронизирует метаданные размещения с завершёнными стройками/апгрейдами/сносом.</summary>
    /// <param name="placement">Состояние редактора.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="placement"/> равен <see langword="null"/>.</exception>
    public static void Sync(BasePlacementState placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        placement.Sync();
    }

    /// <summary>Переводит код отказа Phase 0 в код редактора размещения.</summary>
    /// <param name="code">Код <see cref="BaseErrorCode"/>.</param>
    public static BasePlacementErrorCode MapWorldError(BaseErrorCode code) => code switch
    {
        BaseErrorCode.None => BasePlacementErrorCode.None,
        BaseErrorCode.SiteNotAllowed => BasePlacementErrorCode.SiteNotAllowed,
        BaseErrorCode.InvalidParameter => BasePlacementErrorCode.InvalidParameter,
        BaseErrorCode.SlotOutOfRange => BasePlacementErrorCode.SlotOutOfRange,
        BaseErrorCode.SlotOccupied => BasePlacementErrorCode.SlotOccupied,
        BaseErrorCode.SlotEmpty => BasePlacementErrorCode.SlotEmpty,
        BaseErrorCode.UnknownModule => BasePlacementErrorCode.UnknownModule,
        BaseErrorCode.ModuleIncompatible => BasePlacementErrorCode.ModuleIncompatible,
        BaseErrorCode.ModuleLimitReached => BasePlacementErrorCode.ModuleLimitReached,
        BaseErrorCode.QueueFull => BasePlacementErrorCode.QueueFull,
        BaseErrorCode.InsufficientResources => BasePlacementErrorCode.InsufficientResources,
        BaseErrorCode.ModuleBusy => BasePlacementErrorCode.Busy,
        BaseErrorCode.ModuleUnderConstruction => BasePlacementErrorCode.Busy,
        BaseErrorCode.ModuleDestroyed => BasePlacementErrorCode.ModuleDestroyed,
        BaseErrorCode.MaxTierReached => BasePlacementErrorCode.MaxTierReached,
        _ => BasePlacementErrorCode.InvalidParameter,
    };

    private static BasePlacementPreview OperationPreview(
        BasePlacementState placement,
        int slotIndex,
        bool canBuild,
        BasePlacementErrorCode code,
        string message)
    {
        BaseModuleState? module = placement.Base.GetModule(slotIndex);
        if (module is null)
        {
            return BasePlacementPreview.Empty(message);
        }

        BasePlacementEntry? entry = placement.GetEntry(slotIndex);
        BaseRotation rotation = entry?.Rotation ?? BaseRotation.Deg0;
        BaseModuleDefinition definition = module.Definition;
        BasePlacementIssue[] issues = message.Length == 0
            ? Array.Empty<BasePlacementIssue>()
            : new[] { new BasePlacementIssue(code, message, true) };
        return new BasePlacementPreview(
            canBuild,
            code,
            message,
            module.Type,
            module.Tier,
            slotIndex,
            rotation,
            placement.GetCells(slotIndex),
            0.0,
            BasePlacementCatalog.GetMaxSlopeDegrees(module.Type),
            module.Powered,
            true,
            false,
            -1,
            -1,
            definition.Cost,
            -1,
            0,
            issues);
    }
}