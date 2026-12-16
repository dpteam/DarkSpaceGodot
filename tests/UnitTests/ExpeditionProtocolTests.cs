using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Проверки протокола действий и управления вылазкой.</summary>
public sealed class ExpeditionProtocolTests
{
    private const ulong Seed = 0x51A7UL;

    /// <summary>Кодек сохраняет все параметры, включая большие номера команд и отрицательные индексы.</summary>
    [Fact]
    public void ExpeditionAndSurfaceMove_RoundTrip()
    {
        foreach (ExpeditionAction action in Enum.GetValues<ExpeditionAction>())
        {
            var command = new ExpeditionCommand(3, long.MaxValue, action, -1, 42);
            Assert.Equal(command, CommandCodec.Decode(CommandCodec.Encode(command)));
        }

        var walk = new SurfaceMoveCommand(2, 5, new SurfaceWalkInput(-0.375, 1.0, Math.PI, true, true));
        Assert.Equal(walk, CommandCodec.Decode(CommandCodec.Encode(walk)));
    }

    /// <summary>Повреждённый пакет не превращается в действие со слотом 0.</summary>
    [Theory]
    [InlineData("\"index\":0,\"amount\":0")]
    [InlineData("\"action\":\"unknown\",\"index\":0,\"amount\":1")]
    [InlineData("\"action\":\"Collect, Use\",\"index\":1,\"amount\":1")]
    [InlineData("\"action\":\"Use\",\"amount\":1")]
    [InlineData("\"action\":\"Sell\",\"index\":1")]
    [InlineData("\"action\":\"Sell\",\"index\":0.5,\"amount\":1")]
    [InlineData("\"action\":\"Sell\",\"index\":2147483648,\"amount\":1")]
    public void Expedition_RejectsInvalidArguments(string fields)
    {
        string json = """{"type":"Expedition","playerId":1,"sequence":0,""" + fields + "}";
        Assert.Throws<FormatException>(() => CommandCodec.Decode(json));
    }

    /// <summary>Расход кислорода, движение, истощение узлов и индексы грузов входят в снимок v9.</summary>
    [Fact]
    public void Snapshot_RoundTripsSurfaceStateAndHashesEachChange()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        ExpeditionSnapshot starter = snapshot.Expedition;
        var hold = starter.ShipHold.Slots.ToArray();
        var ore = new ItemStack(ItemDefs.IronOreId, 3);
        hold[^1] = ore;
        ExpeditionSnapshot outside = starter with
        {
            Outside = true,
            Walker = new WalkerSnapshot(3.5, -0.5, 1.75, 0.4, 2.0, 0.0, true),
            CollectedMask = (1UL << 63) | 1,
            Survival = starter.Survival with { OxygenSeconds = 29.75 },
            ShipHold = starter.ShipHold with { Slots = hold, WeightKg = ore.TotalWeightKg },
            Environment = EnvironmentTable.Resolve(PlanetType.Ice, Seed, 30.0),
        };

        var actual = MessageCodec.DecodePayload<SimulationSnapshot>(
            MessageCodec.EncodePayload(snapshot with { Expedition = outside }));
        Assert.NotNull(actual);
        Assert.Equal(outside.Walker, actual.Expedition.Walker);
        Assert.Equal(outside.Survival, actual.Expedition.Survival);
        Assert.Equal(outside.Environment, actual.Expedition.Environment);
        Assert.Equal(outside.CollectedMask, actual.Expedition.CollectedMask);
        Assert.Null(actual.Expedition.ShipHold.Slots[0]);
        Assert.Equal(ore, actual.Expedition.ShipHold.Slots[^1]);

        string Hash(ExpeditionSnapshot state) => SnapshotDigest.Compute(snapshot with { Expedition = state });
        string hash = Hash(outside);
        Assert.Equal(hash, SnapshotDigest.Compute(actual));
        Assert.NotEqual(hash, Hash(outside with { Walker = default }));
        Assert.NotEqual(hash, Hash(outside with { Survival = starter.Survival }));
        Assert.NotEqual(hash, Hash(outside with { ShipHold = starter.ShipHold }));
        Assert.NotEqual(hash, Hash(outside with { CollectedMask = 1 }));
        Assert.NotEqual(hash, Hash(outside with { Environment = null }));
        Assert.NotEqual(hash, Hash(outside with { QuickSlots = new[] { 0, 1, 3, 2 } }));
    }

    /// <summary>При двух назначениях за один тик побеждает последняя команда в очереди, независимо от Sequence.</summary>
    [Fact]
    public void Replay_UsesEnqueueOrderForQuickSlots()
    {
        var medkit = new ReplayCommand(1, new ExpeditionCommand(1, 20, ExpeditionAction.BindQuick, 1, 3));
        var battery = new ReplayCommand(1, new ExpeditionCommand(1, 10, ExpeditionAction.BindQuick, 2, 3));
        static ReplayResult Run(params ReplayCommand[] commands) => SimulationReplay.Run(Seed, 1.0 / 60, 3, commands);

        ReplayResult original = Run(medkit, battery);
        ReplayResult reversed = Run(battery, medkit);
        Assert.Equal(2, original.Snapshot.Expedition.QuickSlots[3]);
        Assert.Equal(1, reversed.Snapshot.Expedition.QuickSlots[3]);
        Assert.Equal(original.SnapshotHash, Run(medkit, battery).SnapshotHash);
        Assert.NotEqual(original.SnapshotHash, reversed.SnapshotHash);
    }
}
