using DarkSpace.Core.ALife;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Npc.Sleep;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии сна/пробуждения NPC и детерминированных сидов: поиск по нормализованному id и
/// пустой диапазон <c>Range</c> (раньше падал с <see cref="System.DivideByZeroException"/>).
/// </summary>
public sealed class NpcSleepAndSeedsRegressionTests
{
    [Fact]
    public void NpcSleep_LongId_CanBeFoundForcedAndWoken()
    {
        var simulation = new NpcSleepSimulation(0x51A7UL, 0xBEEFUL, "станция", 0);
        string id = new string('N', NpcSleepRecord.MaxIdLength + 20);
        NpcSleepRecord record = simulation.Register(id, "Долгое имя", SleepRole.Passenger, slot: 1);
        string stored = record.NpcId;
        Assert.Equal(NpcSleepRecord.MaxIdLength, stored.Length);

        // Id нормализуется одинаково в Register/Unregister/TryGet: иначе зарегистрированный
        // NPC «теряется» и его нельзя ни найти, ни уложить спать, ни разбудить.
        Assert.True(simulation.Contains(id));
        Assert.True(simulation.TryGet(id, out NpcSleepRecord? found));
        Assert.Same(record, found);
        Assert.True(simulation.ForceSleep(id, 3600));
        Assert.True(record.IsAsleep);

        WakeResult wake = simulation.Wake(new WakeRequest
        {
            NpcId = id,
            Method = WakeMethod.Interactive,
            GameSecond = simulation.GameSecond + 30,
        });
        Assert.NotEqual(WakeOutcome.NotSleeping, wake.Outcome);
        Assert.Equal(stored, wake.NpcId);

        SleepSocialResult social = simulation.Social(id, SleepSocialAction.Apology, simulation.GameSecond + 1);
        Assert.True(social.Accepted);
        Assert.True(simulation.Unregister(id));
        Assert.False(simulation.Contains(id));
    }

    [Fact]
    public void Seeds_Range_EmptyRangeReturnsMinInsteadOfThrowing()
    {
        Assert.Equal(5, PetSeeds.Range(123UL, 5, 5));
        Assert.Equal(5, PetSeeds.Range(123UL, 5, 4));
        Assert.Equal(0, NpcSeeds.Range(123UL, 0, 0));
        Assert.Equal(7, ALifeSeeds.Range(123UL, 7, 3));

        int petRoll = PetSeeds.Range(99UL, 0, 10);
        Assert.InRange(petRoll, 0, 9);
        int npcRoll = NpcSeeds.Range(99UL, -60, 61);
        Assert.InRange(npcRoll, -60, 60);
        int alifeRoll = ALifeSeeds.Range(99UL, 10, 100);
        Assert.InRange(alifeRoll, 10, 99);
    }
}