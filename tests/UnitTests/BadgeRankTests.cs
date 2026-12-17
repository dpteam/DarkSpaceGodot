using System;
using System.Collections.Generic;
using DarkSpace.Core.Sectants;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога знаков, степеней, баллов отличия и рангов.</summary>
public sealed class BadgeRankTests
{
    [Fact]
    public void Catalog_CountsAndValidate()
    {
        Assert.True(BadgeCatalog.Validate(out string? error), error);
        Assert.Equal(15, BadgeCatalog.Count);
        Assert.Equal(11, BadgeCatalog.StandardCount);
        Assert.Equal(4, BadgeCatalog.ExceptionalCount);
        Assert.Equal(BadgeCatalog.Count, BadgeCatalog.All.Count);
    }

    [Fact]
    public void Catalog_ExceptionalBadgesAreSingleDegree()
    {
        string[] exceptional =
        {
            BadgeCatalog.SharperBadgeId,
            BadgeCatalog.PlayingWithFireBadgeId,
            BadgeCatalog.EradicationBadgeId,
            BadgeCatalog.CaptainBadgeId,
        };

        foreach (string id in exceptional)
        {
            BadgeDefinition def = BadgeCatalog.Get(id);
            Assert.True(def.IsExceptional);
            Assert.Equal(1, def.MaxDegree);
            Assert.Single(def.DegreePoints);
            Assert.Equal(BadgeCategory.Special, def.Category);
        }
    }

    [Fact]
    public void Catalog_StandardBadgesHaveFiveDegreesAndPoints()
    {
        int standard = 0;
        for (int i = 0; i < BadgeCatalog.Count; i++)
        {
            BadgeDefinition def = BadgeCatalog.All[i];
            if (def.IsExceptional)
            {
                continue;
            }

            standard++;
            Assert.Equal(5, def.MaxDegree);
            Assert.Equal(5, def.DegreePoints.Length);
            for (int d = 1; d < def.DegreePoints.Length; d++)
            {
                Assert.True(def.DegreePoints[d] > def.DegreePoints[d - 1]);
            }

            Assert.True(def.PointsForDegree(0) == 0);
            Assert.Equal(def.DegreePoints[0], def.PointsForDegree(1));
            Assert.Equal(def.DegreePoints[^1], def.PointsForDegree(def.MaxDegree));
            Assert.Equal(0, def.PointsForDegree(def.MaxDegree + 1));
        }

        Assert.Equal(BadgeCatalog.StandardCount, standard);
    }

    [Fact]
    public void Catalog_LinksAchievementsAsData()
    {
        Assert.Equal("explore_curiosities_5", BadgeCatalog.Get("badge_pathfinder").LinkedAchievementId);
        Assert.Equal("trade_first_profit", BadgeCatalog.Get("badge_merchant").LinkedAchievementId);
        Assert.Equal("combat_wins_10", BadgeCatalog.Get("badge_pirate_hunter").LinkedAchievementId);
        Assert.Equal("explore_planets_10", BadgeCatalog.Get("badge_cartographer").LinkedAchievementId);
        Assert.Null(BadgeCatalog.Get(BadgeCatalog.CaptainBadgeId).LinkedAchievementId);
        Assert.Null(BadgeCatalog.Find("badge_unknown"));
        Assert.Throws<ArgumentOutOfRangeException>(() => BadgeCatalog.Get("badge_unknown"));
    }

    [Fact]
    public void Ranks_TenWithHighestName()
    {
        Assert.Equal(10, BadgeRanks.All.Count);
        Assert.Equal(10, BadgeRanks.MaxRank);
        Assert.Equal("Высшее существо", BadgeRanks.HighestRankName);
        Assert.Equal(BadgeRanks.HighestRankName, BadgeRanks.All[^1].Name);

        for (int i = 1; i < BadgeRanks.All.Count; i++)
        {
            Assert.True(BadgeRanks.All[i].MinPoints > BadgeRanks.All[i - 1].MinPoints);
            Assert.Equal(i, BadgeRanks.All[i - 1].Rank);
        }
    }

    [Fact]
    public void Ranks_ForPointsAndClamp()
    {
        Assert.Equal(1, BadgeRanks.ForPoints(-100).Rank);
        Assert.Equal(1, BadgeRanks.ForPoints(0).Rank);
        Assert.Equal(1, BadgeRanks.ForPoints(59).Rank);
        Assert.Equal(2, BadgeRanks.ForPoints(60).Rank);
        Assert.Equal(9, BadgeRanks.ForPoints(2199).Rank);
        Assert.Equal(10, BadgeRanks.ForPoints(2200).Rank);
        Assert.Equal(10, BadgeRanks.ForPoints(int.MaxValue).Rank);
        Assert.Equal(1, BadgeRanks.ByRank(0).Rank);
        Assert.Equal(10, BadgeRanks.ByRank(999).Rank);
        Assert.True(BadgeRanks.ForPoints(160).Contains(200));
    }

    [Fact]
    public void Award_StandardIncrementsAndAccumulatesPoints()
    {
        BadgeSystem badges = BadgeSystem.Create();

        BadgeAwardResult first = badges.Award("badge_warlord");
        BadgeAwardResult second = badges.AwardEvent(BadgeEventKind.WarDeclared)
            ?? throw new InvalidOperationException("Нет знака для события.");

        Assert.True(first.Changed);
        Assert.Equal(0, first.PreviousDegree);
        Assert.Equal(1, first.NewDegree);
        Assert.Equal(10, first.PointsAwarded);
        Assert.True(second.Changed);
        Assert.Equal(2, second.NewDegree);
        Assert.Equal(20, second.PointsAwarded);
        Assert.Equal(30, badges.TotalPoints);
        Assert.Equal(2, badges.GetDegree("badge_warlord"));
        Assert.Equal(1, badges.Rank.Rank);
    }

    [Fact]
    public void Award_StandardCapsAtFive()
    {
        BadgeSystem badges = BadgeSystem.Create();
        for (int i = 0; i < 5; i++)
        {
            badges.Award("badge_merchant");
        }

        BadgeAwardResult overflow = badges.Award("badge_merchant");

        Assert.Equal(5, badges.GetDegree("badge_merchant"));
        Assert.Equal(200, badges.TotalPoints);
        Assert.False(overflow.Changed);
        Assert.Equal(0, overflow.PointsAwarded);
        Assert.True(overflow.IsComplete);
    }

    [Fact]
    public void Award_ExceptionalCapsAtOne()
    {
        BadgeSystem badges = BadgeSystem.Create();
        BadgeAwardResult first = badges.Award(BadgeCatalog.CaptainBadgeId);
        BadgeAwardResult second = badges.Award(BadgeCatalog.CaptainBadgeId);

        Assert.True(first.IsExceptional);
        Assert.True(first.Changed);
        Assert.Equal(1, first.NewDegree);
        Assert.Equal(50, badges.TotalPoints);
        Assert.False(second.Changed);
        Assert.Equal(1, second.NewDegree);
        Assert.Equal(50, badges.TotalPoints);
    }

    [Fact]
    public void AwardEvent_MapsAndSpecial()
    {
        BadgeSystem badges = BadgeSystem.Create();

        Assert.Equal(BadgeCatalog.SharperBadgeId, badges.AwardEvent(BadgeEventKind.CheatUsed)?.BadgeId);
        Assert.Equal(
            BadgeCatalog.PlayingWithFireBadgeId,
            badges.AwardEvent(BadgeEventKind.SectantAllied)?.BadgeId);
        Assert.Equal(
            BadgeCatalog.EradicationBadgeId,
            badges.AwardEvent(BadgeEventKind.SectantEradicated)?.BadgeId);
        Assert.Equal(
            BadgeCatalog.CaptainBadgeId,
            badges.AwardEvent(BadgeEventKind.CaptainPromotion)?.BadgeId);
        Assert.Equal("badge_pirate_hunter", badges.AwardEvent(BadgeEventKind.CombatWon)?.BadgeId);
        Assert.Equal("badge_pirate_hunter", badges.AwardEvent(BadgeEventKind.PirateDefeated)?.BadgeId);
    }

    [Fact]
    public void AwardEvent_UnknownThrows()
    {
        BadgeSystem badges = BadgeSystem.Create();
        Assert.Throws<ArgumentOutOfRangeException>(() => badges.AwardEvent((BadgeEventKind)999));
    }

    [Fact]
    public void GetProgress_AndRankProgression()
    {
        BadgeSystem badges = BadgeSystem.Create();
        BadgeProgress empty = badges.GetProgress("badge_legend");
        Assert.Equal(0, empty.Degree);
        Assert.Equal(5, empty.MaxDegree);
        Assert.Equal(0.0, empty.Ratio, 3);
        Assert.False(empty.IsComplete);

        for (int i = 0; i < 5; i++)
        {
            badges.Award("badge_legend");
        }

        BadgeProgress complete = badges.GetProgress("badge_legend");
        Assert.Equal(5, complete.Degree);
        Assert.Equal(1.0, complete.Ratio, 3);
        Assert.True(complete.IsComplete);
        Assert.Equal(3, badges.Rank.Rank);
    }

    [Fact]
    public void StateNormalize_DropsUnknownDedupesAndClamps()
    {
        var state = new BadgeState
        {
            DistinctionPoints = -100,
            Degrees = new List<BadgeDegreeEntry>
            {
                new() { BadgeId = "badge_warlord", Degree = 2 },
                new() { BadgeId = "badge_warlord", Degree = 7 },
                new() { BadgeId = "badge_unknown", Degree = 3 },
                new() { BadgeId = BadgeCatalog.CaptainBadgeId, Degree = 4 },
                new() { BadgeId = string.Empty, Degree = 1 },
            },
        };

        state.Normalize();

        Assert.Equal(0, state.DistinctionPoints);
        Assert.Equal(2, state.Degrees.Count);
        Assert.Equal(5, state.GetDegree("badge_warlord"));
        Assert.Equal(1, state.GetDegree(BadgeCatalog.CaptainBadgeId));
        Assert.Equal(0, state.GetDegree("badge_unknown"));
    }

    [Fact]
    public void CaptureState_IsIndependentCopy()
    {
        BadgeSystem badges = BadgeSystem.Create();
        badges.Award("badge_warlord");
        BadgeState snapshot = badges.CaptureState();

        badges.Award("badge_warlord");

        Assert.Equal(1, snapshot.GetDegree("badge_warlord"));
        Assert.Equal(2, badges.GetDegree("badge_warlord"));
        Assert.NotSame(snapshot, badges.CaptureState());
    }
}