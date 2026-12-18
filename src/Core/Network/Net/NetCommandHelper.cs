using System;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Network.Net;

/// <summary>Вспомогательные операции над игровыми командами для сетевого слоя.</summary>
internal static class NetCommandHelper
{
    /// <summary>Возвращает копию команды с подменённым <c>PlayerId</c> (или исходную, если он совпадает).</summary>
    internal static IGameCommand WithPlayerId(IGameCommand command, int playerId)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.PlayerId == playerId)
        {
            return command;
        }

        return command switch
        {
            MoveCommand c => new MoveCommand(playerId, c.Sequence, c.Forward, c.Strafe, c.Lift),
            RotateCommand c => new RotateCommand(playerId, c.Sequence, c.Pitch, c.Yaw, c.Roll),
            SetTargetCommand c => new SetTargetCommand(playerId, c.Sequence, c.BodyIndex),
            DockCommand c => new DockCommand(playerId, c.Sequence),
            DockStationCommand c => new DockStationCommand(playerId, c.Sequence),
            UndockStationCommand c => new UndockStationCommand(playerId, c.Sequence),
            BuyCommodityCommand c => new BuyCommodityCommand(playerId, c.Sequence, c.CommodityId, c.Quantity),
            SellCommodityCommand c => new SellCommodityCommand(playerId, c.Sequence, c.CommodityId, c.Quantity),
            JumpCommand c => new JumpCommand(playerId, c.Sequence, c.TargetGalaxyIndex),
            BuyItemCommand c => new BuyItemCommand(playerId, c.Sequence, c.ItemId, c.Quantity),
            SellItemCommand c => new SellItemCommand(playerId, c.Sequence, c.ItemId, c.Quantity),
            ChatCommand c => new ChatCommand(playerId, c.Sequence, c.Text),
            ComputerLoadCommand c => new ComputerLoadCommand(playerId, c.Sequence, c.ProgramId),
            ComputerRunCommand c => new ComputerRunCommand(playerId, c.Sequence),
            ComputerStopCommand c => new ComputerStopCommand(playerId, c.Sequence),
            ComputerKeyCommand c => new ComputerKeyCommand(playerId, c.Sequence, c.Key),
            SetSupercruiseCommand c => new SetSupercruiseCommand(playerId, c.Sequence, c.Engage),
            TakeOffCommand c => new TakeOffCommand(playerId, c.Sequence),
            AcceptMissionCommand c => new AcceptMissionCommand(playerId, c.Sequence, c.OfferIndex),
            AbandonMissionCommand c => new AbandonMissionCommand(playerId, c.Sequence),
            RefuelCommand c => new RefuelCommand(playerId, c.Sequence),
            NextRunCommand c => new NextRunCommand(playerId, c.Sequence),
            AbandonRunCommand c => new AbandonRunCommand(playerId, c.Sequence),
            SetAutoNavigateCommand c => new SetAutoNavigateCommand(playerId, c.Sequence, c.Engage),
            SetCascadeDriveCommand c => new SetCascadeDriveCommand(playerId, c.Sequence, c.Engage),
            BarOrderCommand c => new BarOrderCommand(playerId, c.Sequence, c.ItemId, c.Takeaway),
            ExpeditionCommand c => c with { PlayerId = playerId },
            SurfaceMoveCommand c => c with { PlayerId = playerId },
            _ => throw new NotSupportedException($"Неизвестный тип команды: {command.GetType().Name}."),
        };
    }

    /// <summary>Проверяет, что числовые аргументы команды конечны (не NaN/Inf).</summary>
    internal static bool HasFiniteNumbers(IGameCommand command)
    {
        return command switch
        {
            MoveCommand c => double.IsFinite(c.Forward) && double.IsFinite(c.Strafe) && double.IsFinite(c.Lift),
            RotateCommand c => double.IsFinite(c.Pitch) && double.IsFinite(c.Yaw) && double.IsFinite(c.Roll),
            SurfaceMoveCommand c => double.IsFinite(c.Input.MoveX) && double.IsFinite(c.Input.MoveForward)
                && double.IsFinite(c.Input.CameraYaw),
            _ => true,
        };
    }
}
