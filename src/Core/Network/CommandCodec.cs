using System;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DarkSpace.Core.Network;

/// <summary>
/// Кодек игровых команд: сериализует полиморфные <see cref="IGameCommand"/> в JSON с явным дискриминатором.
/// </summary>
/// <remarks>
/// В отличие от <c>TypeNameHandling</c>, дискриминатор — собственное поле <c>type</c>,
/// сопоставляемое с <see cref="CommandType"/>. Это безопаснее (нет сборки произвольных типов
/// из данных) и явно управляемо.
/// </remarks>
public static class CommandCodec
{
    private const string TypeField = "type";
    private const string PlayerField = "playerId";
    private const string SequenceField = "sequence";

    /// <summary>Кодирует команду в JSON-строку.</summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="command"/> равен <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">Если тип команды неизвестен.</exception>
    public static string Encode(IGameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var obj = new JObject
        {
            [TypeField] = command.Type.ToString(),
            [PlayerField] = command.PlayerId,
            [SequenceField] = command.Sequence,
        };

        switch (command)
        {
            case MoveCommand move:
                obj["forward"] = move.Forward;
                obj["strafe"] = move.Strafe;
                obj["lift"] = move.Lift;
                break;
            case RotateCommand rotate:
                obj["pitch"] = rotate.Pitch;
                obj["yaw"] = rotate.Yaw;
                obj["roll"] = rotate.Roll;
                break;
            case SetTargetCommand target:
                obj["bodyIndex"] = target.BodyIndex;
                break;
            case DockCommand:
                break;
            case DockStationCommand:
                break;
            case UndockStationCommand:
                break;
            case BuyCommodityCommand buyCommodity:
                obj["commodityId"] = buyCommodity.CommodityId;
                obj["quantity"] = buyCommodity.Quantity;
                break;
            case SellCommodityCommand sellCommodity:
                obj["commodityId"] = sellCommodity.CommodityId;
                obj["quantity"] = sellCommodity.Quantity;
                break;
            case JumpCommand jump:
                obj["targetGalaxy"] = jump.TargetGalaxyIndex;
                break;
            case BuyItemCommand buy:
                obj["itemId"] = buy.ItemId;
                obj["quantity"] = buy.Quantity;
                break;
            case SellItemCommand sell:
                obj["itemId"] = sell.ItemId;
                obj["quantity"] = sell.Quantity;
                break;
            case ChatCommand chat:
                obj["text"] = chat.Text;
                break;
            case ComputerLoadCommand computerLoad:
                obj["programId"] = computerLoad.ProgramId;
                break;
            case ComputerRunCommand:
                break;
            case ComputerStopCommand:
                break;
            case ComputerKeyCommand computerKey:
                obj["key"] = computerKey.Key;
                break;
            case SetSupercruiseCommand supercruise:
                obj["engage"] = supercruise.Engage;
                break;
            case TakeOffCommand:
                break;
            case AcceptMissionCommand acceptMission:
                obj["offerIndex"] = acceptMission.OfferIndex;
                break;
            case AbandonMissionCommand:
                break;
            case RefuelCommand:
                break;
            case NextRunCommand:
                break;
            case AbandonRunCommand:
                break;
            case SetAutoNavigateCommand autoNavigate:
                obj["engage"] = autoNavigate.Engage;
                break;
            case SetCascadeDriveCommand cascadeDrive:
                obj["engage"] = cascadeDrive.Engage;
                break;
            case BarOrderCommand barOrder:
                obj["itemId"] = barOrder.ItemId;
                obj["takeaway"] = barOrder.Takeaway;
                break;
            case ExpeditionCommand expedition:
                obj["action"] = expedition.Action.ToString();
                obj["index"] = expedition.Index;
                obj["amount"] = expedition.Amount;
                break;
            case SurfaceMoveCommand surface:
                obj["moveX"] = surface.Input.MoveX;
                obj["moveForward"] = surface.Input.MoveForward;
                obj["cameraYaw"] = surface.Input.CameraYaw;
                obj["sprint"] = surface.Input.Sprint;
                obj["jumpPressed"] = surface.Input.JumpPressed;
                // Красться (присед): поле добавлено для шагов/скорости на поверхности; старые клиенты
                // без поля декодируются как Sneak=false (обратная совместимость протокола).
                obj["sneak"] = surface.Input.Sneak;
                break;
            default:
                throw new NotSupportedException($"Неизвестный тип команды: {command.GetType().Name}.");
        }

        return obj.ToString(Formatting.None);
    }

    /// <summary>Декодирует команду из JSON-строки.</summary>
    /// <exception cref="ArgumentException">Если строка пуста.</exception>
    /// <exception cref="FormatException">Если строка некорректна.</exception>
    public static IGameCommand Decode(string json)
    {
        ArgumentException.ThrowIfNullOrEmpty(json);

        JObject obj;
        try
        {
            obj = JObject.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException("Некорректная команда.", ex);
        }

        try
        {
            var type = Enum.Parse<CommandType>((string?)obj[TypeField] ?? throw new FormatException("Нет поля type."));
            int playerId = (int?)obj[PlayerField] ?? throw new FormatException("Нет поля playerId.");
            long sequence = (long?)obj[SequenceField] ?? throw new FormatException("Нет поля sequence.");

            return type switch
            {
                CommandType.Move => new MoveCommand(
                    playerId,
                    sequence,
                    (double?)obj["forward"] ?? 0.0,
                    (double?)obj["strafe"] ?? 0.0,
                    (double?)obj["lift"] ?? 0.0),
                CommandType.Rotate => new RotateCommand(
                    playerId,
                    sequence,
                    (double?)obj["pitch"] ?? 0.0,
                    (double?)obj["yaw"] ?? 0.0,
                    (double?)obj["roll"] ?? 0.0),
                CommandType.SetTarget => new SetTargetCommand(playerId, sequence, (int?)obj["bodyIndex"] ?? -1),
                CommandType.Dock => new DockCommand(playerId, sequence),
                CommandType.DockStation => new DockStationCommand(playerId, sequence),
                CommandType.UndockStation => new UndockStationCommand(playerId, sequence),
                CommandType.BuyCommodity => new BuyCommodityCommand(playerId, sequence, (int?)obj["commodityId"] ?? -1, (int?)obj["quantity"] ?? 0),
                CommandType.SellCommodity => new SellCommodityCommand(playerId, sequence, (int?)obj["commodityId"] ?? -1, (int?)obj["quantity"] ?? 0),
                CommandType.Jump => new JumpCommand(playerId, sequence, (int?)obj["targetGalaxy"] ?? 0),
                CommandType.BuyItem => new BuyItemCommand(playerId, sequence, (int?)obj["itemId"] ?? -1, (int?)obj["quantity"] ?? 0),
                CommandType.SellItem => new SellItemCommand(playerId, sequence, (int?)obj["itemId"] ?? -1, (int?)obj["quantity"] ?? 0),
                CommandType.Chat => new ChatCommand(playerId, sequence, (string?)obj["text"] ?? string.Empty),
                CommandType.ComputerLoad => new ComputerLoadCommand(playerId, sequence, (int?)obj["programId"] ?? -1),
                CommandType.ComputerRun => new ComputerRunCommand(playerId, sequence),
                CommandType.ComputerStop => new ComputerStopCommand(playerId, sequence),
                CommandType.ComputerKey => new ComputerKeyCommand(playerId, sequence, (int?)obj["key"] ?? 0),
                CommandType.SetSupercruise => new SetSupercruiseCommand(playerId, sequence, (bool?)obj["engage"] ?? false),
                CommandType.TakeOff => new TakeOffCommand(playerId, sequence),
                CommandType.AcceptMission => new AcceptMissionCommand(playerId, sequence, (int?)obj["offerIndex"] ?? -1),
                CommandType.AbandonMission => new AbandonMissionCommand(playerId, sequence),
                CommandType.Refuel => new RefuelCommand(playerId, sequence),
                CommandType.NextRun => new NextRunCommand(playerId, sequence),
                CommandType.AbandonRun => new AbandonRunCommand(playerId, sequence),
                CommandType.SetAutoNavigate => new SetAutoNavigateCommand(playerId, sequence, (bool?)obj["engage"] ?? false),
                CommandType.SetCascadeDrive => new SetCascadeDriveCommand(playerId, sequence, (bool?)obj["engage"] ?? false),
                CommandType.BarOrder => new BarOrderCommand(playerId, sequence, (int?)obj["itemId"] ?? -1, (bool?)obj["takeaway"] ?? false),
                CommandType.Expedition => DecodeExpedition(obj, playerId, sequence),
                CommandType.SurfaceMove => new SurfaceMoveCommand(playerId, sequence, new SurfaceWalkInput(
                    (double?)obj["moveX"] ?? 0.0,
                    (double?)obj["moveForward"] ?? 0.0,
                    (double?)obj["cameraYaw"] ?? 0.0,
                    (bool?)obj["sprint"] ?? false,
                    (bool?)obj["jumpPressed"] ?? false,
                    (bool?)obj["sneak"] ?? false)),
                _ => throw new FormatException($"Неизвестный тип команды: {type}."),
            };
        }
        catch (FormatException)
        {
            throw;
        }
        catch (Exception ex) when (ex is InvalidCastException or ArgumentException or OverflowException)
        {
            throw new FormatException("Не удалось разобрать команду.", ex);
        }
    }

    private static ExpeditionCommand DecodeExpedition(JObject obj, int playerId, long sequence)
    {
        // Не подставляем действие или слот 0 при повреждённом пакете — можно списать чужой предмет.
        string? name = (string?)obj["action"];
        if (!Enum.TryParse(name, out ExpeditionAction action) || Enum.GetName(action) != name
            || obj["index"]?.Type != JTokenType.Integer || obj["amount"]?.Type != JTokenType.Integer)
        {
            throw new FormatException("Некорректное действие вылазки.");
        }

        return new ExpeditionCommand(playerId, sequence, action, (int)obj["index"]!, (int)obj["amount"]!);
    }
}
