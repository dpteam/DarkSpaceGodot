using DarkSpace.Core.ALife;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Золотой ALife-digest Phase 0: фиксированный сценарий и seed должны давать стабильный hash.
/// Изменение формул/сидов требует ручного обновления константы и <c>RulesetVersion++</c>.
/// </summary>
public sealed class ALifeGoldenTests
{
    [Fact]
    public void Phase0Scenario_MatchesReviewedGoldenDigest()
    {
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled(0x51A7UL);
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);
        for (int day = 1; day <= 30; day++)
        {
            universe.AdvanceTo(day * 300L);
        }

        universe.RecordTrade(new StationKey(a), 4, 20, ALifeTradeSide.Buy);
        universe.AdvanceTo(32 * 300L);
        string digest = universe.ComputeMetaDigest();
        Assert.Equal("ce72ac7bb7a529b95919f5305c04d4d1ba3060ffee9d68009ca16c9bd1f84b89", digest);
    }
}
