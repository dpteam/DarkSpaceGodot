using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Ranks;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога знаков, пререквизитов, рангов 1–10, наград и детерминированных сидов.</summary>
public sealed class RankCatalogTests
{
    private static readonly int[] StandardPoints = { 10, 20, 35, 55, 80 };

    [Fact]
    public void Catalog_Validates_WithAtLeastTwentyStandardFiveDegreeBadges()
    {
        Assert.True(RankBadgeCatalog.Validate(out string? error), error);
        Assert.True(RankTiers.Validate(out string? tierError), tierError);
        Assert.True(RankRewardCatalog.Validate(out string? rewardError), rewardError);

        Assert.True(RankBadgeCatalog.StandardCount >= 20);
        Assert.Equal(4, RankBadgeCatalog.ExceptionalCount);
        Assert.Equal(RankBadgeCatalog.StandardCount + RankBadgeCatalog.ExceptionalCount, RankBadgeCatalog.Count);
        Assert.Equal(RankBadgeCatalog.Count, RankBadgeCatalog.All.Count);
        Assert.Equal(Enum.GetValues<RankEventKind>().Length, RankBadgeCatalog.EventCount);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var glyphs = new HashSet<string>(StringComparer.Ordinal);
        var events = new HashSet<RankEventKind>();
        foreach (RankBadgeDefinition def in RankBadgeCatalog.All)
        {
            Assert.True(ids.Add(def.Id), def.Id);
            Assert.True(names.Add(def.Name), def.Name);
            Assert.True(glyphs.Add(def.Glyph), def.Glyph);
            Assert.True(events.Add(def.EventKind), def.EventKind.ToString());
            Assert.Equal(def, RankBadgeCatalog.Get(def.Id));
            Assert.Equal(def, RankBadgeCatalog.Find(def.Id));
            Assert.Equal(def, RankBadgeCatalog.ForEvent(def.EventKind));
            Assert.False(string.IsNullOrWhiteSpace(def.Description));
            Assert.False(string.IsNullOrWhiteSpace(def.RewardText));
            Assert.False(string.IsNullOrWhiteSpace(def.TitleId));
            Assert.Equal(def.Id + "_title", def.TitleId);
            Assert.Equal(def.MaxDegree, def.Thresholds.Length);
            Assert.Equal(def.MaxDegree, def.Points.Length);
            Assert.Equal(0, def.PointsForDegree(0));
            Assert.Equal(0, def.PointsForDegree(def.MaxDegree + 1));
            Assert.Equal(0, def.ThresholdForDegree(0));
            Assert.Equal(0, def.ThresholdForDegree(def.MaxDegree + 1));

            if (def.IsExceptional)
            {
                Assert.Equal(1, def.MaxDegree);
                Assert.Equal(RankBadgeCategory.Special, def.Category);
                Assert.Equal(new[] { 50 }, def.Points);
                Assert.Equal(50, def.PointsForDegree(1));
                Assert.True(def.Thresholds[0] >= 1);
            }
            else
            {
                Assert.Equal(5, def.MaxDegree);
                Assert.NotEqual(RankBadgeCategory.Special, def.Category);
                Assert.Equal(StandardPoints, def.Points);
                for (int d = 0; d < def.MaxDegree; d++)
                {
                    Assert.True(def.Thresholds[d] > 0);
                    if (d > 0)
                    {
                        Assert.True(def.Thresholds[d] > def.Thresholds[d - 1]);
                    }
                }

                Assert.Equal(0, def.DegreeForCounter(-1));
                Assert.Equal(0, def.DegreeForCounter(0));
                Assert.Equal(0, def.DegreeForCounter(def.Thresholds[0] - 1));
                for (int degree = 1; degree <= def.MaxDegree; degree++)
                {
                    Assert.Equal(degree, def.DegreeForCounter(def.Thresholds[degree - 1]));
                    Assert.Equal(def.Thresholds[degree - 1], def.ThresholdForDegree(degree));
                    Assert.Equal(StandardPoints[degree - 1], def.PointsForDegree(degree));
                }

                Assert.Equal(def.MaxDegree, def.DegreeForCounter(long.MaxValue));
            }
        }

        Assert.Equal(RankBadgeCatalog.Count, RankBadgeCatalog.EventOrder.Count);
        Assert.Equal(RankBadgeCatalog.EventOrder.OrderBy(kind => (int)kind).ToArray(), RankBadgeCatalog.EventOrder.ToArray());
        Assert.Null(RankBadgeCatalog.Find("unknown"));
        Assert.Null(RankBadgeCatalog.Find(null));
        Assert.Null(RankBadgeCatalog.ForEvent((RankEventKind)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => RankBadgeCatalog.Get("unknown"));
        Assert.Throws<ArgumentNullException>(() => RankBadgeCatalog.Get(null!));
    }

    [Fact]
    public void Catalog_CoversAllThemesAndNamedSpecialBadges()
    {
        var categories = new HashSet<RankBadgeCategory>();
        var perCategory = new Dictionary<RankBadgeCategory, int>();
        foreach (RankBadgeDefinition def in RankBadgeCatalog.All)
        {
            categories.Add(def.Category);
            perCategory[def.Category] = perCategory.TryGetValue(def.Category, out int count) ? count + 1 : 1;
        }

        foreach (RankBadgeCategory category in Enum.GetValues<RankBadgeCategory>())
        {
            Assert.Contains(category, categories);
            Assert.True(perCategory[category] >= 2, category.ToString());
        }

        Assert.Equal(RankBadgeCatalog.SharperBadgeId, "rank_sharper");
        Assert.Equal(RankBadgeCatalog.PlayingWithFireBadgeId, "rank_playing_with_fire");
        Assert.Equal(RankBadgeCatalog.EradicationBadgeId, "rank_eradication");
        Assert.Equal(RankBadgeCatalog.CaptainBadgeId, "rank_captain");
        Assert.Equal("Шулер", RankBadgeCatalog.Get(RankBadgeCatalog.SharperBadgeId).Name);
        Assert.Equal("Игра с огнём", RankBadgeCatalog.Get(RankBadgeCatalog.PlayingWithFireBadgeId).Name);
        Assert.Equal("Искоренение зла", RankBadgeCatalog.Get(RankBadgeCatalog.EradicationBadgeId).Name);
        Assert.Equal("Капитан", RankBadgeCatalog.Get(RankBadgeCatalog.CaptainBadgeId).Name);

        Assert.Equal(RankEventKind.WarDeclared, RankBadgeCatalog.Get("rank_warlord").EventKind);
        Assert.Equal(RankEventKind.WarWon, RankBadgeCatalog.Get("rank_war_hero").EventKind);
        Assert.Equal(RankEventKind.AllianceFormed, RankBadgeCatalog.Get("rank_peacemaker").EventKind);
        Assert.Equal(RankEventKind.DiscoveryMade, RankBadgeCatalog.Get("rank_pathfinder").EventKind);
        Assert.Equal(RankEventKind.TradeDealClosed, RankBadgeCatalog.Get("rank_merchant").EventKind);
        Assert.Equal(RankEventKind.TradeProfitEarned, RankBadgeCatalog.Get("rank_tycoon").EventKind);
        Assert.Equal(RankEventKind.PlanetCharted, RankBadgeCatalog.Get("rank_cartographer").EventKind);
        Assert.Equal(RankEventKind.PirateDefeated, RankBadgeCatalog.Get("rank_pirate_hunter").EventKind);
        Assert.Equal(RankEventKind.PilgrimageMade, RankBadgeCatalog.Get("rank_pilgrim").EventKind);
        Assert.Equal(RankEventKind.RitualPerformed, RankBadgeCatalog.Get("rank_ritual_keeper").EventKind);
        Assert.Equal(RankEventKind.CoopAssistGiven, RankBadgeCatalog.Get("rank_brother_in_arms").EventKind);
        Assert.Equal(RankEventKind.CoopRescueMade, RankBadgeCatalog.Get("rank_guardian_angel").EventKind);
        Assert.Equal(RankEventKind.AttractorGalaxyVisited, RankBadgeCatalog.Get("rank_attractor_walker").EventKind);
        Assert.Equal(RankEventKind.AttractorAnomalyFound, RankBadgeCatalog.Get("rank_anomaly_seeker").EventKind);
        Assert.Equal(RankEventKind.MegaStationDocked, RankBadgeCatalog.Get("rank_mega_docker").EventKind);
        Assert.Equal(RankEventKind.MegaStationSecretFound, RankBadgeCatalog.Get("rank_mega_pathfinder").EventKind);
        Assert.Equal(RankEventKind.SharperTrick, RankBadgeCatalog.Get(RankBadgeCatalog.SharperBadgeId).EventKind);
        Assert.Equal(RankEventKind.SectantAllied, RankBadgeCatalog.Get(RankBadgeCatalog.PlayingWithFireBadgeId).EventKind);
        Assert.Equal(RankEventKind.SectantEradicated, RankBadgeCatalog.Get(RankBadgeCatalog.EradicationBadgeId).EventKind);
        Assert.Equal(RankEventKind.CaptainPromoted, RankBadgeCatalog.Get(RankBadgeCatalog.CaptainBadgeId).EventKind);
    }

    [Fact]
    public void Catalog_Prerequisites_AreValidAcyclicAndExpected()
    {
        int count = 0;
        foreach (RankBadgeDefinition def in RankBadgeCatalog.All)
        {
            if (string.IsNullOrEmpty(def.PrerequisiteBadgeId))
            {
                Assert.Equal(0, def.PrerequisiteMinDegree);
                continue;
            }

            count++;
            RankBadgeDefinition prereq = RankBadgeCatalog.Get(def.PrerequisiteBadgeId);
            Assert.NotEqual(def.Id, prereq.Id);
            Assert.InRange(def.PrerequisiteMinDegree, 1, prereq.MaxDegree);
        }

        Assert.True(count >= 8);
        Assert.Equal("rank_merchant", RankBadgeCatalog.Get("rank_tycoon").PrerequisiteBadgeId);
        Assert.Equal(2, RankBadgeCatalog.Get("rank_tycoon").PrerequisiteMinDegree);
        Assert.Equal("rank_warlord", RankBadgeCatalog.Get("rank_war_hero").PrerequisiteBadgeId);
        Assert.Equal(1, RankBadgeCatalog.Get("rank_war_hero").PrerequisiteMinDegree);
        Assert.Equal("rank_peacemaker", RankBadgeCatalog.Get("rank_envoy").PrerequisiteBadgeId);
        Assert.Equal("rank_pathfinder", RankBadgeCatalog.Get("rank_relic_seeker").PrerequisiteBadgeId);
        Assert.Equal("rank_cartographer", RankBadgeCatalog.Get("rank_surveyor").PrerequisiteBadgeId);
        Assert.Equal("rank_pirate_hunter", RankBadgeCatalog.Get("rank_battle_veteran").PrerequisiteBadgeId);
        Assert.Equal("rank_pilgrim", RankBadgeCatalog.Get("rank_missionary").PrerequisiteBadgeId);
        Assert.Equal("rank_brother_in_arms", RankBadgeCatalog.Get("rank_guardian_angel").PrerequisiteBadgeId);
        Assert.Equal("rank_attractor_walker", RankBadgeCatalog.Get("rank_anomaly_seeker").PrerequisiteBadgeId);
        Assert.Equal("rank_attractor_walker", RankBadgeCatalog.Get("rank_abyss_diver").PrerequisiteBadgeId);
        Assert.Equal(2, RankBadgeCatalog.Get("rank_abyss_diver").PrerequisiteMinDegree);
        Assert.Equal("rank_mega_docker", RankBadgeCatalog.Get("rank_mega_pathfinder").PrerequisiteBadgeId);

        // Ни один пререквизит не образует цикл: подъём по ссылкам всегда завершается.
        foreach (RankBadgeDefinition def in RankBadgeCatalog.All)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string? current = def.Id;
            while (!string.IsNullOrEmpty(current))
            {
                Assert.True(seen.Add(current), "Цикл пререквизитов у " + def.Id);
                current = RankBadgeCatalog.Get(current).PrerequisiteBadgeId;
            }
        }
    }

    [Fact]
    public void Catalog_LinkedAchievements_ExistInRewardCatalog()
    {
        int linked = 0;
        foreach (RankBadgeDefinition def in RankBadgeCatalog.All)
        {
            if (string.IsNullOrEmpty(def.LinkedAchievementId))
            {
                continue;
            }

            linked++;
            Assert.NotNull(RewardCatalog.Get(def.LinkedAchievementId));
        }

        Assert.True(linked >= 5);
        Assert.Equal("explore_curiosities_5", RankBadgeCatalog.Get("rank_pathfinder").LinkedAchievementId);
        Assert.Equal("explore_first_curiosity", RankBadgeCatalog.Get("rank_curio_hunter").LinkedAchievementId);
        Assert.Equal("trade_first_profit", RankBadgeCatalog.Get("rank_merchant").LinkedAchievementId);
        Assert.Equal("explore_planets_10", RankBadgeCatalog.Get("rank_cartographer").LinkedAchievementId);
        Assert.Equal("combat_wins_10", RankBadgeCatalog.Get("rank_pirate_hunter").LinkedAchievementId);
        Assert.Null(RankBadgeCatalog.Get(RankBadgeCatalog.CaptainBadgeId).LinkedAchievementId);
    }

    [Fact]
    public void Ranks_TenTiers_WithExactThresholdsAndHighestTitle()
    {
        Assert.Equal(10, RankTiers.All.Count);
        Assert.Equal(10, RankTiers.Count);
        Assert.Equal(10, RankTiers.MaxRank);
        Assert.Equal(1, RankTiers.MinRank);
        Assert.Equal("Высшее существо", RankTiers.HighestRankName);
        Assert.Equal(RankTiers.HighestRankName, RankTiers.All[^1].Name);
        Assert.Equal(RankTiers.HighestRankName, RankTiers.ByRank(10).Title);

        int[] mins = { 0, 60, 160, 300, 480, 700, 980, 1320, 1720, 2200 };
        for (int i = 0; i < RankTiers.All.Count; i++)
        {
            RankTierInfo tier = RankTiers.All[i];
            Assert.Equal(i + 1, tier.Rank);
            Assert.Equal(mins[i], tier.MinPoints);
            Assert.False(string.IsNullOrWhiteSpace(tier.Title));
            Assert.False(string.IsNullOrWhiteSpace(tier.RewardText));
            Assert.Equal(tier, RankTiers.ByRank(tier.Rank));
            Assert.Equal(tier, RankTiers.ForPoints(tier.MinPoints));
            Assert.True(tier.Contains(tier.MinPoints));
            if (tier.MaxPoints != int.MaxValue)
            {
                Assert.Equal(tier, RankTiers.ForPoints(tier.MaxPoints));
                Assert.Equal(tier.MaxPoints + 1, RankTiers.All[i + 1].MinPoints);
                if (tier.Rank > 1)
                {
                    Assert.Equal(tier.Rank - 1, RankTiers.ForPoints(tier.MinPoints - 1).Rank);
                }
            }
        }

        Assert.Equal(1, RankTiers.ForPoints(-100).Rank);
        Assert.Equal(1, RankTiers.ForPoints(0).Rank);
        Assert.Equal(1, RankTiers.ForPoints(59).Rank);
        Assert.Equal(2, RankTiers.ForPoints(60).Rank);
        Assert.Equal(2, RankTiers.ForPoints(159).Rank);
        Assert.Equal(3, RankTiers.ForPoints(160).Rank);
        Assert.Equal(9, RankTiers.ForPoints(2199).Rank);
        Assert.Equal(10, RankTiers.ForPoints(2200).Rank);
        Assert.Equal(10, RankTiers.ForPoints(int.MaxValue).Rank);
        Assert.Equal(1, RankTiers.ByRank(0).Rank);
        Assert.Equal(1, RankTiers.ByRank(-5).Rank);
        Assert.Equal(10, RankTiers.ByRank(999).Rank);
        Assert.True(RankTiers.ByRank(10).Contains(int.MaxValue));
    }

    [Fact]
    public void Rewards_BadgeTitlesAndRankTitles_AreLinkedAndValidated()
    {
        int expectedCount = RankBadgeCatalog.Count + RankTiers.Count;
        Assert.Equal(expectedCount, RankRewardCatalog.Count);
        Assert.Equal(expectedCount, RankRewardCatalog.All.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var titles = new HashSet<string>(StringComparer.Ordinal);
        int badgeRewards = 0;
        int rankRewards = 0;
        foreach (RankRewardDefinition reward in RankRewardCatalog.All)
        {
            Assert.True(ids.Add(reward.Id), reward.Id);
            Assert.True(titles.Add(reward.Title), reward.Title);
            Assert.Equal(reward, RankRewardCatalog.Find(reward.Id));
            Assert.False(string.IsNullOrWhiteSpace(reward.Description));
            if (reward.Kind == RankRewardKind.BadgeTitle)
            {
                badgeRewards++;
                RankBadgeDefinition badge = RankBadgeCatalog.Get(reward.SourceId);
                Assert.Equal(badge.MaxDegree, reward.RequiredDegree);
                Assert.Equal(0, reward.RequiredRank);
                Assert.Equal(badge.TitleId, reward.Id);
                Assert.Equal(reward, RankRewardCatalog.ForBadge(badge));
            }
            else
            {
                rankRewards++;
                Assert.Equal(RankRewardKind.RankTitle, reward.Kind);
                Assert.InRange(reward.RequiredRank, 1, 10);
                Assert.Equal(0, reward.RequiredDegree);
                RankTierInfo tier = RankTiers.ByRank(reward.RequiredRank);
                Assert.Equal(tier.RewardId, reward.Id);
                Assert.Equal(tier.RewardText, reward.Description);
                Assert.Equal(reward, RankRewardCatalog.ForRank(tier));
            }
        }

        Assert.Equal(RankBadgeCatalog.Count, badgeRewards);
        Assert.Equal(RankTiers.Count, rankRewards);
        Assert.Null(RankRewardCatalog.Find("missing"));
        Assert.Null(RankRewardCatalog.Find(null));
        Assert.Null(RankRewardCatalog.Find(string.Empty));
    }

    [Fact]
    public void Seeds_AreDeterministic_AndSensitiveToInputs()
    {
        const ulong seed = 123456789UL;
        ulong root = RankSeeds.Root(seed);
        Assert.Equal(root, RankSeeds.Root(seed));
        Assert.Equal(root, RankSeeds.Root(seed));
        Assert.NotEqual(root, RankSeeds.Root(seed + 1UL));
        Assert.NotEqual(root, RankSeeds.Root(0UL));
        Assert.NotEqual(SeedHelper.Combine(seed, "quests"), root);
        Assert.NotEqual(SeedHelper.Combine(seed, "tribal-gifts"), root);
        Assert.Equal(RankSeeds.RootTag, "rank-badges");

        ulong a = RankSeeds.For(root, RankSeedPurpose.PromotionFlourish, RankSeeds.BadgeKey("rank_warlord"), 10UL, 2);
        ulong b = RankSeeds.For(root, RankSeedPurpose.PromotionFlourish, RankSeeds.BadgeKey("rank_warlord"), 10UL, 2);
        Assert.Equal(a, b);
        Assert.NotEqual(a, RankSeeds.For(root, RankSeedPurpose.Accent, RankSeeds.BadgeKey("rank_warlord"), 10UL, 2));
        Assert.NotEqual(a, RankSeeds.For(root, RankSeedPurpose.PromotionFlourish, RankSeeds.BadgeKey("rank_merchant"), 10UL, 2));
        Assert.NotEqual(a, RankSeeds.For(root, RankSeedPurpose.PromotionFlourish, RankSeeds.BadgeKey("rank_warlord"), 11UL, 2));
        Assert.NotEqual(a, RankSeeds.For(root, RankSeedPurpose.PromotionFlourish, RankSeeds.BadgeKey("rank_warlord"), 10UL, 3));
        Assert.NotEqual(RankSeeds.BadgeKey("rank_warlord"), RankSeeds.BadgeKey("rank_merchant"));
        Assert.Equal(RankSeeds.EventKey(RankEventKind.WarDeclared), RankSeeds.EventKey(RankEventKind.WarDeclared));
        Assert.NotEqual(RankSeeds.EventKey(RankEventKind.WarDeclared), RankSeeds.EventKey(RankEventKind.WarWon));

        ulong flourish = RankSeeds.PromotionFlourish(root, "rank_warlord", 3, 500);
        Assert.Equal(flourish, RankSeeds.PromotionFlourish(root, "rank_warlord", 3, 500));
        Assert.Equal(RankSeeds.PromotionFlourish(root, "rank_warlord", 3, 0), RankSeeds.PromotionFlourish(root, "rank_warlord", 3, -50));
        Assert.NotEqual(flourish, RankSeeds.PromotionFlourish(root, "rank_warlord", 4, 500));
        Assert.NotEqual(flourish, RankSeeds.PromotionFlourish(root, "rank_warlord", 3, 501));
        Assert.Equal(RankSeeds.RankFlourish(root, 5, 10), RankSeeds.RankFlourish(root, 5, 10));
        Assert.NotEqual(RankSeeds.RankFlourish(root, 5, 10), RankSeeds.RankFlourish(root, 6, 10));

        for (int i = 0; i < RankBadgeCatalog.Count; i++)
        {
            string badgeId = RankBadgeCatalog.All[i].Id;
            int accent = RankSeeds.AccentIndex(root, badgeId);
            Assert.InRange(accent, 0, RankLimits.AccentPaletteSize - 1);
            Assert.Equal(accent, RankSeeds.AccentIndex(root, badgeId));
        }

        Assert.Equal(0, RankSeeds.Choice(a, 0));
        Assert.Equal(0, RankSeeds.Choice(a, -3));
        Assert.InRange(RankSeeds.Choice(a, 7), 0, 6);
        Assert.Equal(a % 7UL, (ulong)RankSeeds.Choice(a, 7));
    }

    [Fact]
    public void Text_CoversAllCategoriesAndEventsWithoutUnknown()
    {
        foreach (RankBadgeCategory category in Enum.GetValues<RankBadgeCategory>())
        {
            Assert.False(string.IsNullOrWhiteSpace(RankText.CategoryTitle(category)));
            Assert.False(string.IsNullOrWhiteSpace(RankText.CategoryShortTitle(category)));
            Assert.NotEqual("Прочее", RankText.CategoryTitle(category));
            Assert.NotEqual("Проч.", RankText.CategoryShortTitle(category));
        }

        foreach (RankEventKind kind in RankBadgeCatalog.EventOrder)
        {
            string title = RankText.EventTitle(kind);
            Assert.False(string.IsNullOrWhiteSpace(title));
            Assert.NotEqual("неизвестное событие", title);
        }

        Assert.Equal("неизвестное событие", RankText.EventTitle((RankEventKind)999));
        Assert.Equal("титул знака", RankText.RewardKindTitle(RankRewardKind.BadgeTitle));
        Assert.Equal("титул ранга", RankText.RewardKindTitle(RankRewardKind.RankTitle));
        Assert.Equal("3 / 5", RankText.DegreeLabel(3, 5));
        Assert.Equal("5 / 5", RankText.DegreeLabel(9, 5));
        Assert.Equal("0 / 1", RankText.DegreeLabel(-2, 1));
    }
}
