using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Simulation;

public sealed partial class WorldSimulation
{
    private readonly Expedition _expedition;

    /// <summary>Копирует состояние снаряжения и добытых узлов для продолжения со станции.</summary>
    public ExpeditionSaveState CaptureExpeditionSave() => _expedition.Save();

    private void AdvanceExpedition(double dt)
    {
        SurvivalTickResult tick = _expedition.Advance(SimTime, dt);
        if (tick.Evacuated)
        {
            AddNotice(
                NoticeKind.Danger,
                "expedition-evacuated",
                "Причина: " + SurvivalSystem.DeathCauseLabel(tick.DeathCause) + ". " + tick.Message);
        }
    }

    private void DenyExpedition(string reason) => AddNotice(NoticeKind.Warning, "expedition-denied", reason);

    private void ApplyExpedition(ExpeditionCommand command)
    {
        if (Destroyed || _runStatus != RunStatus.Active)
        {
            DenyExpedition("Смена закрыта.");
            return;
        }

        if (LandingPhase is LandingPhase.Descent or LandingPhase.Takeoff)
        {
            DenyExpedition("Дождитесь завершения посадки или взлёта.");
            return;
        }

        if (_expedition.Outside && command.Action is ExpeditionAction.Stow or ExpeditionAction.Retrieve
            or ExpeditionAction.Craft or ExpeditionAction.Sell)
        {
            DenyExpedition("Сначала вернитесь на корабль.");
            return;
        }

        InventorySystem items = _expedition.Items;
        PlayerInventory pack = items.Personal;
        int index = command.Index;
        int amount = command.Amount;
        InventoryResult result;
        string operation;
        switch (command.Action)
        {
            case ExpeditionAction.ExitShip:
                if (LandingPhase != LandingPhase.Landed || !_expedition.TryExitShip())
                {
                    DenyExpedition("Выйти можно только после посадки.");
                }
                return;

            case ExpeditionAction.BoardShip:
                if (!_expedition.TryBoard())
                {
                    DenyExpedition("Подойдите к люку корабля.");
                    return;
                }

                AddNotice(NoticeKind.Success, "expedition-boarded", "Вы на борту. Кислород и заряд восстановлены.");
                return;

            case ExpeditionAction.Collect:
                result = _expedition.Collect(index);
                operation = "В рюкзак";
                break;

            case ExpeditionAction.QuickUse:
            case ExpeditionAction.Use:
                if (command.Action == ExpeditionAction.QuickUse)
                {
                    if ((uint)index >= PlayerInventory.QuickSlotCount || pack.QuickSlots[index] < 0)
                    {
                        DenyExpedition("Быстрый слот пуст. Назначьте предмет в рюкзаке (I).");
                        return;
                    }

                    index = pack.QuickSlots[index];
                }

                if (pack.Container.TryGetSlot(index, out ItemStack? stack) && ItemDefs.GetById(stack.ItemId).IsMultitool)
                {
                    result = pack.EquipTool(index);
                    operation = "Выбрано";
                }
                else
                {
                    result = items.UseSlot(index);
                    operation = "Использовано";
                }
                break;

            case ExpeditionAction.BindQuick:
                result = pack.EquipQuickSlot(index, amount);
                operation = $"Слот {amount + 1}";
                break;

            case ExpeditionAction.Stow:
                result = items.MoveToShip(index, amount);
                operation = "На склад";
                break;

            case ExpeditionAction.Retrieve:
                result = items.MoveFromShip(index, amount);
                operation = "В рюкзак";
                break;

            case ExpeditionAction.Craft:
                if ((uint)index >= (uint)RecipeCatalog.All.Count)
                {
                    DenyExpedition("Рецепт не найден.");
                    return;
                }

                result = items.Craft(RecipeCatalog.All[index].Id);
                if (result.Success && ItemDefs.GetById(result.ItemId).IsMultitool)
                {
                    pack.EquipTool(pack.Container.FindSlot(result.ItemId));
                }
                operation = "Изготовлено";
                break;

            case ExpeditionAction.Sell:
                if (!DockedStation)
                {
                    DenyExpedition("Продать добычу можно на станции после стыковки.");
                    return;
                }

                if (!pack.Container.TryGetSlot(index, out ItemStack? goods)
                    || ItemDefs.GetById(goods.ItemId) is not { Kind: InventoryItemKind.Resource } resource)
                {
                    DenyExpedition("Станция принимает только сырьё из рюкзака.");
                    return;
                }

                result = pack.Remove(index, amount);
                double revenue = resource.BaseValue * amount;
                if (result.Success)
                {
                    Credits += revenue;
                    _tradeRevenueCredits += revenue;
                }
                operation = FormattableString.Invariant($"Продано за {revenue:0.##} кр");
                break;

            default:
                DenyExpedition("Неизвестное действие со снаряжением.");
                return;
        }

        if (!result.Success)
        {
            DenyExpedition(result.Message);
            return;
        }

        _expedition.Changed();
        AddNotice(NoticeKind.Success, "expedition-item",
            $"{operation} · {ItemDefs.GetById(result.ItemId).Name} ×{result.Count}");
    }
}
