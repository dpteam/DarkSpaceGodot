using System;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Редакционная линия изданий: предвзятость, отношения фракций и готовая строка для UI.
/// </summary>
public sealed class MediaEditorialLineTests
{
    [Fact]
    public void SameFactionAndPropaganda_IsSupportive()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(
            MediaOutletKind.StateBroadcaster,
            FactionId.EmpireOfDawn,
            index: 2);
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.War, actorName: "Флот Зари")
            with { ActorFaction = FactionId.EmpireOfDawn };
        MediaEditorialView view = MediaEditorialLine.Describe(outlet, signal);
        Assert.Equal(MediaStance.Supportive, view.Stance);
        Assert.Contains("официальная линия", view.Frame, StringComparison.Ordinal);
        Assert.Contains("Линия:", view.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void RivalActor_FromPirateRadio_IsHostile()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(
            MediaOutletKind.PirateRadio,
            FactionId.VoidSyndicate,
            index: 3);
        MediaEventSignal signal = MediaTestKit.Signal(MediaEventKind.War) with { ActorFaction = FactionId.EmpireOfDawn };
        MediaStance stance = MediaEditorialLine.StanceOf(
            outlet.Bias,
            outlet.OwnerFaction,
            signal.ActorFaction,
            signal.Topic,
            outlet.Kind);
        Assert.Equal(MediaStance.Hostile, stance);
    }

    [Fact]
    public void OppositionChannel_IsSkepticalAboutPolitics()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(
            MediaOutletKind.OppositionLeaflet,
            FactionId.RustRaiders,
            index: 4);
        Assert.Equal(
            MediaStance.Hostile,
            MediaEditorialLine.StanceOf(outlet.Bias, outlet.OwnerFaction, null, MediaTopic.Politics, outlet.Kind));
        Assert.Equal(
            "недоверие к власти",
            MediaEditorialLine.FrameLabel(outlet.Bias, outlet.Tone, MediaTopic.Politics));
    }

    [Fact]
    public void DescribeArticle_UsesOwnerAndTopic()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.Tabloid, index: 5);
        MediaArticle article = MediaTestKit.Article(outlet, MediaEventKind.PlayerWanted, 41UL, 500);
        MediaEditorialView view = MediaEditorialLine.Describe(outlet, article);
        Assert.Contains(outlet.OwnerName, view.Line, StringComparison.Ordinal);
        Assert.Contains("сенсация", view.Frame, StringComparison.Ordinal);
    }

    [Fact]
    public void FactionRelation_IsSymmetricAndBounded()
    {
        foreach (FactionId left in Enum.GetValues<FactionId>())
        {
            foreach (FactionId right in Enum.GetValues<FactionId>())
            {
                int forward = MediaEditorialLine.FactionRelation(left, right);
                int backward = MediaEditorialLine.FactionRelation(right, left);
                Assert.Equal(forward, backward);
                Assert.InRange(forward, -2, 2);
                if (left == right)
                {
                    Assert.Equal(2, forward);
                }
            }
        }
    }

    [Fact]
    public void StanceLabels_CoverAllValues()
    {
        foreach (MediaStance stance in Enum.GetValues<MediaStance>())
        {
            Assert.False(string.IsNullOrWhiteSpace(MediaEditorialLine.StanceLabel(stance)));
        }
    }
}