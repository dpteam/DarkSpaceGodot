using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Buffet;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты канонизации снимка v8: поле буфета Buffet (счётчики смены и запас «с собой»).</summary>
public sealed class DigestV8Tests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Digest_FormatVersion_IsV9_AndBuffetFieldsAffectHash()
    {
        Assert.Equal("darkspace-snapshot-v9", SnapshotDigest.FormatVersion);
        Assert.Equal(12, SnapshotDigest.DecimalPlaces);
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();

        Assert.NotNull(snapshot.Buffet);
        Assert.Equal(0.0, snapshot.Buffet.SpentCredits);
        Assert.Equal(0, snapshot.Buffet.OrdersHere);
        Assert.Equal(0, snapshot.Buffet.OrdersTakeaway);
        Assert.Equal(BarMenu.Count, snapshot.Buffet.OrdersByItem.Count);
        Assert.Equal(BarMenu.Count, snapshot.Buffet.TakeawayItems.Count);
        for (int i = 0; i < BarMenu.Count; i++)
        {
            Assert.Equal(0, snapshot.Buffet.OrdersByItem[i]);
            Assert.Equal(0, snapshot.Buffet.TakeawayItems[i]);
        }

        string baseline = SnapshotDigest.Compute(snapshot);

        // SpentCredits.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Buffet = BuffetSnapshot.Empty with { SpentCredits = 8.0 },
        }));

        // OrdersHere.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Buffet = BuffetSnapshot.Empty with { OrdersHere = 1 },
        }));

        // OrdersTakeaway.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Buffet = BuffetSnapshot.Empty with { OrdersTakeaway = 1 },
        }));

        // OrdersByItem: каждый id и значение входят в hash.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Buffet = BuffetSnapshot.Empty with { OrdersByItem = Counters(tea: 1) },
        }));
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Buffet = BuffetSnapshot.Empty with { OrdersByItem = Counters(tea: 3) },
        }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Buffet = BuffetSnapshot.Empty with { OrdersByItem = Counters(tea: 1) } }),
            SnapshotDigest.Compute(snapshot with { Buffet = BuffetSnapshot.Empty with { OrdersByItem = Counters(kompot: 1) } }));

        // TakeawayItems: запас «с собой» входит в hash.
        Assert.NotEqual(baseline, SnapshotDigest.Compute(snapshot with
        {
            Buffet = BuffetSnapshot.Empty with { TakeawayItems = Counters(kompot: 1) },
        }));
        Assert.NotEqual(
            SnapshotDigest.Compute(snapshot with { Buffet = BuffetSnapshot.Empty with { TakeawayItems = Counters(tea: 1) } }),
            SnapshotDigest.Compute(snapshot with { Buffet = BuffetSnapshot.Empty with { TakeawayItems = Counters(kompot: 1) } }));
    }

    [Fact]
    public void SnapshotPayload_RoundTripsV8BuffetFieldThroughMessageCodec()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        BuffetSnapshot buffet = new(
            21.0,
            2,
            1,
            Counters(tea: 1, kompot: 1, borsch: 1),
            Counters(kompot: 1));
        SimulationSnapshot withBuffet = snapshot with { Buffet = buffet };

        string json = MessageCodec.EncodePayload(withBuffet);
        SimulationSnapshot? decoded = MessageCodec.DecodePayload<SimulationSnapshot>(json);
        Assert.NotNull(decoded);
        Assert.Equal(21.0, decoded!.Buffet.SpentCredits);
        Assert.Equal(2, decoded.Buffet.OrdersHere);
        Assert.Equal(1, decoded.Buffet.OrdersTakeaway);
        for (int i = 0; i < BarMenu.Count; i++)
        {
            Assert.Equal(buffet.OrdersByItem[i], decoded.Buffet.OrdersByItem[i]);
            Assert.Equal(buffet.TakeawayItems[i], decoded.Buffet.TakeawayItems[i]);
        }

        Assert.Equal(SnapshotDigest.Compute(withBuffet), SnapshotDigest.Compute(decoded));
    }

    [Fact]
    public void Digest_BuffetDictionaryOrderDoesNotMatter()
    {
        SimulationSnapshot snapshot = new WorldSimulation(Seed).CaptureSnapshot();
        var forward = new Dictionary<int, int> { [0] = 1, [1] = 2, [2] = 0, [3] = 0, [4] = 0 };
        var reversed = new Dictionary<int, int> { [4] = 0, [3] = 0, [2] = 0, [1] = 2, [0] = 1 };
        BuffetSnapshot a = BuffetSnapshot.Empty with { OrdersByItem = forward, TakeawayItems = forward };
        BuffetSnapshot b = BuffetSnapshot.Empty with { OrdersByItem = reversed, TakeawayItems = reversed };
        Assert.Equal(
            SnapshotDigest.Compute(snapshot with { Buffet = a }),
            SnapshotDigest.Compute(snapshot with { Buffet = b }));
    }

    private static Dictionary<int, int> Counters(int tea = 0, int kompot = 0, int coffee = 0, int rations = 0, int borsch = 0)
        => Enumerable.Range(0, BarMenu.Count).ToDictionary(
            i => i,
            i => i switch { 0 => tea, 1 => kompot, 2 => coffee, 3 => rations, _ => borsch });
}
