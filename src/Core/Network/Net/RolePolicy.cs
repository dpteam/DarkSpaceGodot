using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Network.Net;

/// <summary>Роль участника экипажа в сетевом слое (не влияет на ядро симуляции).</summary>
public enum NetRole
{
    /// <summary>Наблюдатель/экипаж без прав на команды корабля.</summary>
    Crew = 0,

    /// <summary>Пилот: ручное управление, док/посадка/взлёт, вылазка, цель, суперкруиз, «Каскадёр», автопилот.</summary>
    Pilot = 1,

    /// <summary>Штурман: цель, автопилот, «Каскадёр», бортовой ПК.</summary>
    Navigator = 2,

    /// <summary>Квартирмейстер: контракты, рынок, заправка, буфет.</summary>
    Quartermaster = 3,
}

/// <summary>Строковые значения ролей замороженного контракта.</summary>
internal static class NetRoleParserWire
{
    internal const string Crew = "crew";
}

/// <summary>Преобразование <see cref="NetRole"/> ↔ строки протокола.</summary>
public static class NetRoleParser
{
    /// <summary>Возвращает строковое имя роли для wire-контракта.</summary>
    /// <param name="role">Роль.</param>
    public static string ToWire(NetRole role)
    {
        return role switch
        {
            NetRole.Pilot => "pilot",
            NetRole.Navigator => "navigator",
            NetRole.Quartermaster => "quartermaster",
            _ => "crew",
        };
    }

    /// <summary>Разбирает строковое имя роли (без учёта регистра и пробелов по краям).</summary>
    /// <param name="value">Строка из сообщения <c>role</c>.</param>
    /// <param name="role">Разобранная роль.</param>
    /// <returns><see langword="true"/>, если строка соответствует одной из четырёх ролей.</returns>
    public static bool TryParse(string? value, out NetRole role)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "pilot":
                role = NetRole.Pilot;
                return true;
            case "navigator":
                role = NetRole.Navigator;
                return true;
            case "quartermaster":
                role = NetRole.Quartermaster;
                return true;
            case "crew":
                role = NetRole.Crew;
                return true;
            default:
                role = NetRole.Crew;
                return false;
        }
    }
}

/// <summary>
/// Политика ролей: маска допустимых <see cref="CommandType"/> для сетевых команд.
/// </summary>
/// <remarks>
/// Хост всегда может все команды (включая <see cref="CommandType.NextRun"/> и
/// <see cref="CommandType.AbandonRun"/>). При <c>freeAccess = true</c> любой клиент может отправлять
/// любые команды, кроме этих двух host-only команд. <see cref="CommandType.Chat"/> разрешён всем ролям.
/// </remarks>
public static class RolePolicy
{
    /// <summary>Команды, доступные роли <see cref="NetRole.Pilot"/>.</summary>
    public static readonly IReadOnlySet<CommandType> PilotCommands = new HashSet<CommandType>
    {
        CommandType.Move,
        CommandType.Rotate,
        CommandType.SetSupercruise,
        CommandType.SetCascadeDrive,
        CommandType.SetAutoNavigate,
        CommandType.Dock,
        CommandType.DockStation,
        CommandType.UndockStation,
        CommandType.TakeOff,
        CommandType.Expedition,
        CommandType.SurfaceMove,
        CommandType.SetTarget,
    };

    /// <summary>Команды, доступные роли <see cref="NetRole.Navigator"/>.</summary>
    public static readonly IReadOnlySet<CommandType> NavigatorCommands = new HashSet<CommandType>
    {
        CommandType.SetTarget,
        CommandType.SetAutoNavigate,
        CommandType.SetCascadeDrive,
        CommandType.ComputerLoad,
        CommandType.ComputerRun,
        CommandType.ComputerStop,
        CommandType.ComputerKey,
    };

    /// <summary>Команды, доступные роли <see cref="NetRole.Quartermaster"/>.</summary>
    public static readonly IReadOnlySet<CommandType> QuartermasterCommands = new HashSet<CommandType>
    {
        CommandType.AcceptMission,
        CommandType.AbandonMission,
        CommandType.Refuel,
        CommandType.BuyCommodity,
        CommandType.SellCommodity,
        CommandType.BuyItem,
        CommandType.SellItem,
        CommandType.BarOrder,
    };

    /// <summary>Команды роли <see cref="NetRole.Crew"/> (только универсальный чат).</summary>
    public static readonly IReadOnlySet<CommandType> CrewCommands = new HashSet<CommandType>();

    /// <summary>Команды, доступные только хосту (даже при freeAccess).</summary>
    public static readonly IReadOnlySet<CommandType> HostOnlyCommands = new HashSet<CommandType>
    {
        CommandType.NextRun,
        CommandType.AbandonRun,
    };

    /// <summary>Возвращает набор команд роли (для <see cref="NetRole.Crew"/> пуст).</summary>
    /// <param name="role">Роль.</param>
    public static IReadOnlySet<CommandType> CommandsFor(NetRole role)
    {
        return role switch
        {
            NetRole.Pilot => PilotCommands,
            NetRole.Navigator => NavigatorCommands,
            NetRole.Quartermaster => QuartermasterCommands,
            _ => CrewCommands,
        };
    }

    /// <summary>Является ли команда host-only (<see cref="CommandType.NextRun"/> / <see cref="CommandType.AbandonRun"/>).</summary>
    /// <param name="type">Тип команды.</param>
    public static bool IsHostOnly(CommandType type) => HostOnlyCommands.Contains(type);

    /// <summary>Разрешена ли команда отправителю с учётом роли, freeAccess и признака хоста.</summary>
    /// <param name="role">Роль отправителя.</param>
    /// <param name="type">Тип команды.</param>
    /// <param name="freeAccess">Включён ли свободный доступ для клиентов.</param>
    /// <param name="isHost">Является ли отправитель хостом.</param>
    public static bool IsAllowed(NetRole role, CommandType type, bool freeAccess, bool isHost)
    {
        if (isHost)
        {
            return true;
        }

        if (IsHostOnly(type))
        {
            return false;
        }

        if (type == CommandType.Chat)
        {
            return true;
        }

        if (freeAccess)
        {
            return true;
        }

        return CommandsFor(role).Contains(type);
    }
}
