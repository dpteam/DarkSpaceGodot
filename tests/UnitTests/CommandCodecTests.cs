using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты кодека игровых команд.</summary>
public sealed class CommandCodecTests
{
    public static IEnumerable<object[]> AllCommands()
    {
        yield return new object[] { new MoveCommand(1, 10, 0.5, -0.5) };
        yield return new object[] { new MoveCommand(1, 11, 0.5, -0.5, 0.25) };
        yield return new object[] { new RotateCommand(1, 12, 0.3, -0.4, 0.5) };
        yield return new object[] { new SetTargetCommand(2, 12, 3) };
        yield return new object[] { new DockCommand(2, 13) };
        yield return new object[] { new JumpCommand(2, 20, 42) };
        yield return new object[] { new BuyItemCommand(3, 30, 7, 5) };
        yield return new object[] { new SellItemCommand(4, 40, 9, 2) };
        yield return new object[] { new ChatCommand(5, 50, "Привет, пилот!") };
        yield return new object[] { new ComputerLoadCommand(1, 60, 0) };
        yield return new object[] { new ComputerRunCommand(1, 61) };
        yield return new object[] { new ComputerStopCommand(1, 62) };
        yield return new object[] { new ComputerKeyCommand(1, 63, 'A') };
        yield return new object[] { new ComputerKeyCommand(1, 64, 13) };
        yield return new object[] { new ComputerKeyCommand(1, 65, -1) };
        yield return new object[] { new SetSupercruiseCommand(1, 70, true) };
        yield return new object[] { new SetSupercruiseCommand(1, 71, false) };
        yield return new object[] { new TakeOffCommand(1, 72) };
        yield return new object[] { new DockStationCommand(1, 73) };
        yield return new object[] { new UndockStationCommand(1, 73) };
        yield return new object[] { new AcceptMissionCommand(1, 74, 5) };
        yield return new object[] { new AbandonMissionCommand(1, 75) };
        yield return new object[] { new RefuelCommand(1, 76) };
        yield return new object[] { new NextRunCommand(1, 77) };
        yield return new object[] { new AbandonRunCommand(1, 78) };
        yield return new object[] { new SetAutoNavigateCommand(1, 79, true) };
        yield return new object[] { new SetAutoNavigateCommand(1, 80, false) };
        yield return new object[] { new SetCascadeDriveCommand(1, 81, true) };
        yield return new object[] { new SetCascadeDriveCommand(1, 82, false) };
        yield return new object[] { new BarOrderCommand(1, 83, 0, false) };
        yield return new object[] { new BarOrderCommand(2, 84, 1, true) };
        yield return new object[] { new BarOrderCommand(3, 85, 4, false) };
    }

    [Fact]
    public void BarOrder_RoundTripsItemAndTakeaway()
    {
        var command = new BarOrderCommand(1, 90, 2, true);
        string json = CommandCodec.Encode(command);
        Assert.Contains("\"type\":\"BarOrder\"", json);
        Assert.Contains("\"itemId\":2", json);
        Assert.Contains("\"takeaway\":true", json);
        Assert.Equal(command, CommandCodec.Decode(json));
    }

    [Fact]
    public void ComputerKeyCommand_RoundTripsKey()
    {
        var command = new ComputerKeyCommand(1, 91, 'Z');
        string json = CommandCodec.Encode(command);
        Assert.Contains("\"type\":\"ComputerKey\"", json);
        Assert.Contains("\"key\":90", json);
        Assert.Equal(command, CommandCodec.Decode(json));

        var special = new ComputerKeyCommand(2, 92, -5);
        Assert.Equal(special, CommandCodec.Decode(CommandCodec.Encode(special)));
    }

    [Theory]
    [MemberData(nameof(AllCommands))]
    public void RoundTrip_PreservesCommand(IGameCommand command)
    {
        string json = CommandCodec.Encode(command);
        IGameCommand decoded = CommandCodec.Decode(json);
        Assert.Equal(command, decoded);
    }

    [Fact]
    public void Encode_ContainsDiscriminator()
    {
        string json = CommandCodec.Encode(new MoveCommand(1, 2, 0.1, 0.2));
        Assert.Contains("\"type\":\"Move\"", json);
        Assert.Contains("\"lift\"", json);
    }

    [Fact]
    public void MoveCommand_DefaultsLiftToZero()
    {
        var command = new MoveCommand(1, 0, 0.5, 0.5);
        Assert.Equal(0.0, command.Lift);
        Assert.Equal(command, CommandCodec.Decode(CommandCodec.Encode(command)));
    }

    [Fact]
    public void RotateCommand_RoundTrips()
    {
        var command = new RotateCommand(1, 3, 0.4, -0.2, 0.6);
        Assert.Contains("\"type\":\"Rotate\"", CommandCodec.Encode(command));
        Assert.Equal(command, CommandCodec.Decode(CommandCodec.Encode(command)));
    }

    [Fact]
    public void Decode_Invalid_Throws()
    {
        Assert.Throws<ArgumentException>(() => CommandCodec.Decode(string.Empty));
        Assert.Throws<FormatException>(() => CommandCodec.Decode("{ это не json"));
        Assert.Throws<FormatException>(() => CommandCodec.Decode("{\"type\":\"Unknown\",\"playerId\":1,\"sequence\":0}"));
    }

    [Fact]
    public void Null_Encode_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CommandCodec.Encode(null!));
    }
}
