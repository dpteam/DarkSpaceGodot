using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты ролей и маски команд сетевого слоя.</summary>
public sealed class NetRolePolicyTests
{
    [Fact]
    public void RoleParser_RoundTripsWireNames()
    {
        Assert.Equal("pilot", NetRoleParser.ToWire(NetRole.Pilot));
        Assert.Equal("navigator", NetRoleParser.ToWire(NetRole.Navigator));
        Assert.Equal("quartermaster", NetRoleParser.ToWire(NetRole.Quartermaster));
        Assert.Equal("crew", NetRoleParser.ToWire(NetRole.Crew));

        Assert.True(NetRoleParser.TryParse("pilot", out NetRole pilot));
        Assert.Equal(NetRole.Pilot, pilot);
        Assert.True(NetRoleParser.TryParse(" Navigator ", out NetRole navigator));
        Assert.Equal(NetRole.Navigator, navigator);
        Assert.True(NetRoleParser.TryParse("QUARTERMASTER", out NetRole quartermaster));
        Assert.Equal(NetRole.Quartermaster, quartermaster);
        Assert.True(NetRoleParser.TryParse("crew", out NetRole crew));
        Assert.Equal(NetRole.Crew, crew);

        Assert.False(NetRoleParser.TryParse("captain", out _));
        Assert.False(NetRoleParser.TryParse("", out _));
        Assert.False(NetRoleParser.TryParse(null, out _));
    }

    [Fact]
    public void Pilot_HasHelmCommands_ButNotTradeOrHostOnly()
    {
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.Move, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.Rotate, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.SetSupercruise, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.SetCascadeDrive, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.SetAutoNavigate, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.Dock, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.DockStation, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.UndockStation, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.TakeOff, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.SetTarget, false, false));

        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.BuyItem, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.AcceptMission, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.ComputerRun, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.Jump, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.NextRun, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.AbandonRun, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.Chat, false, false));
    }

    [Fact]
    public void Navigator_AndQuartermaster_HaveExpectedAllowLists()
    {
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.SetTarget, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.SetAutoNavigate, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.SetCascadeDrive, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.ComputerLoad, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.ComputerRun, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.ComputerStop, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.Move, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.Dock, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.Refuel, false, false));

        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.AcceptMission, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.AbandonMission, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.Refuel, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.BuyCommodity, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.SellCommodity, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.BuyItem, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.SellItem, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.BarOrder, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.BarOrder, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.BarOrder, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.Move, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.SetTarget, false, false));

        Assert.False(RolePolicy.IsAllowed(NetRole.Crew, CommandType.Move, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Crew, CommandType.SetTarget, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Crew, CommandType.Chat, false, false));
    }

    [Fact]
    public void Host_CanEverything_AndFreeAccess_AllowsAllButHostOnly()
    {
        foreach (CommandType type in System.Enum.GetValues<CommandType>())
        {
            Assert.True(RolePolicy.IsAllowed(NetRole.Crew, type, false, isHost: true));

            if (type is CommandType.NextRun or CommandType.AbandonRun)
            {
                Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, type, freeAccess: true, isHost: false));
            }
            else
            {
                Assert.True(RolePolicy.IsAllowed(NetRole.Crew, type, freeAccess: true, isHost: false));
            }
        }

        Assert.True(RolePolicy.IsHostOnly(CommandType.NextRun));
        Assert.True(RolePolicy.IsHostOnly(CommandType.AbandonRun));
        Assert.False(RolePolicy.IsHostOnly(CommandType.Move));
        Assert.Equal(RolePolicy.PilotCommands, RolePolicy.CommandsFor(NetRole.Pilot));
        Assert.Equal(RolePolicy.NavigatorCommands, RolePolicy.CommandsFor(NetRole.Navigator));
        Assert.Equal(RolePolicy.QuartermasterCommands, RolePolicy.CommandsFor(NetRole.Quartermaster));
        Assert.Empty(RolePolicy.CommandsFor(NetRole.Crew));
    }

    [Fact]
    public void SeparateControl_DefaultsToRolePolicy_AndFreeAccessAllowsSharedFlight()
    {
        // Без свободного доступа штурвал только у Пилота; Штурман управляет курсом, но не тягой/вращением.
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.Rotate, freeAccess: false, isHost: false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.SetSupercruise, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.SetTarget, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.SetAutoNavigate, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.SetCascadeDrive, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.Move, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.Rotate, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.Move, false, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Crew, CommandType.Rotate, false, false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Quartermaster, CommandType.BuyItem, false, false));

        // Явно включённый хостом свободный доступ разрешает общее управление, но NextRun/AbandonRun остаются хосту.
        Assert.True(RolePolicy.IsAllowed(NetRole.Navigator, CommandType.Move, freeAccess: true, isHost: false));
        Assert.True(RolePolicy.IsAllowed(NetRole.Crew, CommandType.Rotate, true, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.NextRun, true, false));
        Assert.False(RolePolicy.IsAllowed(NetRole.Pilot, CommandType.AbandonRun, true, false));
    }

    [Fact]
    public void Sanitizer_CleansNamesAndChat()
    {
        Assert.Equal("Bob", NetTextSanitizer.SanitizeName("  Bob  "));
        Assert.Equal("Bob Smith", NetTextSanitizer.SanitizeName("Bob\t\n  Smith"));
        Assert.Equal(string.Empty, NetTextSanitizer.SanitizeName(" \t\r\n "));
        Assert.Equal(string.Empty, NetTextSanitizer.SanitizeName(null));
        string longName = NetTextSanitizer.SanitizeName(new string('A', 50));
        Assert.Equal(NetDefaults.MaxNameLength, longName.Length);

        Assert.Equal("hello world", NetTextSanitizer.SanitizeChat(" hello\nworld "));
        Assert.Equal(string.Empty, NetTextSanitizer.SanitizeChat("\n\t"));
        Assert.Equal(NetDefaults.MaxChatLength, NetTextSanitizer.SanitizeChat(new string('x', 500)).Length);
    }
}
