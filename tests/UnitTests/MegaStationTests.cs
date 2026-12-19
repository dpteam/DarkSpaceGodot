using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.StationGen;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class MegaStationTests
{
    private const ulong BaseWorld = 0x51A7UL;

    private static MegaStationPlan Generate(
        int i,
        string? stationType = null,
        MegaStationTier? tier = null,
        MegaStationConfig? config = null,
        FactionType? faction = null,
        SettlementCulture? culture = null,
        int? tech = null,
        int? wealth = null)
    {
        ulong world = BaseWorld + ((ulong)i * 7919UL);
        return MegaStationGenerator.Generate(new MegaStationRequest
        {
            WorldSeed = world,
            GalaxyIndex = i % 4,
            SystemIndex = (i * 13) % 4096,
            StationIndex = i % 7,
            StationTypeId = stationType,
            Tier = tier,
            Config = config,
            Faction = faction,
            Culture = culture,
            TechLevel = tech,
            Wealth = wealth,
        });
    }

    private static string Fingerprint(MegaStationPlan plan)
    {
        var sb = new StringBuilder(8192);
        sb.Append(plan.WorldSeed).Append('|').Append(plan.GalaxyIndex).Append('|').Append(plan.SystemIndex)
            .Append('|').Append(plan.StationIndex).Append('|').Append(plan.StationSeed).Append('|')
            .Append(plan.StationTypeId).Append('|').Append(plan.Tier).Append('|').Append(plan.Faction).Append('|')
            .Append(plan.Culture).Append('|').Append(plan.ReligionId).Append('|').Append(plan.TechLevel).Append('|')
            .Append(plan.Wealth).Append('|').Append(plan.Name).Append('|').Append(plan.RegistryCode).Append('|')
            .Append(plan.Description).Append('|').Append(plan.Population).Append('|').Append(plan.EntryRoomId).Append('\n');
        foreach (StationDeck deck in plan.Decks)
        {
            sb.Append("D:").Append(deck.Index).Append(',').Append(deck.Code).Append(',').Append(deck.Name).Append(',')
                .Append(deck.Theme).Append(',').Append(deck.GridWidth).Append('x').Append(deck.GridDepth).Append(',')
                .Append(deck.IsSecret).Append(',').Append(string.Join('.', deck.RoomIds)).Append('\n');
        }

        foreach (StationRoom room in plan.Rooms)
        {
            sb.Append("R:").Append(room.Id).Append(',').Append(room.Kind).Append(',').Append(room.TypeId).Append(',')
                .Append(room.DeckIndex).Append(',').Append(room.Name).Append(',').Append(room.Code).Append(',')
                .Append(room.X).Append(',').Append(room.Y).Append(',').Append(room.Width).Append('x').Append(room.Depth)
                .Append(',').Append(room.Service).Append(',').Append(room.IsSecret).Append(',').Append(room.IsHubAnchor)
                .Append(',').Append(room.HubRoomId).Append('|');
            foreach (StationSlot slot in room.Slots)
            {
                sb.Append(slot.Kind).Append(':').Append(slot.Label).Append(':').Append(slot.HubInteractableId).Append(';');
            }

            sb.Append('\n');
        }

        foreach (StationConnection c in plan.Connections)
        {
            sb.Append("C:").Append(c.Id).Append(',').Append(c.RoomAId).Append('-').Append(c.RoomBId).Append(',')
                .Append(c.Kind).Append(',').Append(c.IsLoop).Append(',').Append(c.IsVertical).Append(',')
                .Append(c.IsSecret).Append(',').Append(c.Label).Append('\n');
        }

        foreach (StationSecret s in plan.Secrets)
        {
            sb.Append("S:").Append(s.Id).Append(',').Append(s.Kind).Append(',').Append(s.RoomId).Append(',')
                .Append(s.EntryRoomId).Append(',').Append(s.DeckIndex).Append(',').Append(s.Name).Append(',')
                .Append(s.Detection).Append(',').Append(s.RequiredSkill).Append(',').Append(s.RequiredProfessionId)
                .Append(',').Append(s.RequiredItemId).Append(',').Append(s.RandomFindChanceBasisPoints).Append(',')
                .Append(s.RewardKind).Append(',').Append(s.RewardLabel).Append(',').Append(s.RewardCredits).Append(',')
                .Append(s.DangerLevel).Append(',').Append(s.LockDifficulty).Append(',').Append(s.KeyId).Append(',')
                .Append(s.IsHiddenRoom).Append(',').Append(s.ConnectionId).Append(',').Append(s.Hint).Append(',')
                .Append(s.RumorText).Append('\n');
        }

        foreach (StationSign sign in plan.Signs)
        {
            sb.Append("G:").Append(sign.Id).Append(',').Append(sign.DeckIndex).Append(',').Append(sign.RoomId).Append(',')
                .Append(sign.Text).Append(',').Append(sign.Direction).Append(',').Append(sign.IconKey).Append('\n');
        }

        foreach (StationRumor rumor in plan.Rumors)
        {
            sb.Append("U:").Append(rumor.Id).Append(',').Append(rumor.RoomId).Append(',').Append(rumor.SecretId).Append(',')
                .Append(rumor.Text).Append(',').Append(rumor.Source).Append('\n');
        }

        foreach (StationNewsItem news in plan.News)
        {
            sb.Append("N:").Append(news.Id).Append(',').Append(news.Headline).Append(',').Append(news.Tone).Append(',')
                .Append(news.Text).Append('\n');
        }

        sb.Append("ST:").Append(plan.Streaming.Quality).Append(',').Append(plan.Streaming.ActiveRoomBudget).Append(',')
            .Append(plan.Streaming.ActiveDeckBudget).Append(',').Append(plan.Streaming.MaxLoadedChunks).Append(',')
            .Append(plan.Streaming.ChunkSize).Append(',').Append(plan.Streaming.Lod0RoomLimit).Append('\n');
        foreach (MegaStationStreamChunk chunk in plan.Streaming.Chunks)
        {
            sb.Append("K:").Append(chunk.Index).Append(',').Append(chunk.DeckIndex).Append(',')
                .Append(string.Join('.', chunk.RoomIds)).Append(',').Append(chunk.EstimatedMeshUnits).Append(',')
                .Append(chunk.LodLevel).Append(',').Append(chunk.ContainsSecretRoom).Append('\n');
        }

        return sb.ToString();
    }

    private static HashSet<int> ReachableRooms(MegaStationPlan plan, int startRoomId)
    {
        var visited = new HashSet<int>();
        var queue = new Queue<int>();
        visited.Add(startRoomId);
        queue.Enqueue(startRoomId);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            foreach (StationConnection c in plan.Connections)
            {
                if (c.IsSecret)
                {
                    continue;
                }

                int next = c.RoomAId == current ? c.RoomBId : c.RoomBId == current ? c.RoomAId : -1;
                if (next >= 0 && visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }

    // ---------------- Каталог ----------------

    [Fact]
    public void Catalog_HasAtLeastFiftyRooms_WithUniqueIdsAndAllEnumKinds()
    {
        Assert.True(MegaStationCatalog.Rooms.Count >= 50);
        Assert.Equal(Enum.GetValues(typeof(MegaRoomKind)).Length, MegaStationCatalog.Rooms.Count);
        Assert.Equal(MegaStationCatalog.Rooms.Count, MegaStationCatalog.Rooms.Select(r => r.Id).Distinct(StringComparer.Ordinal).Count());
        foreach (MegaRoomKind kind in Enum.GetValues(typeof(MegaRoomKind)))
        {
            Assert.True(MegaStationCatalog.TryGetRoom(kind, out MegaRoomDefinition? def));
            Assert.NotNull(def);
            Assert.Equal(kind, def!.Kind);
            Assert.Same(def, MegaStationCatalog.FindRoomById(def.Id));
        }
    }

    [Fact]
    public void Catalog_AllRoomsHaveValidWeightsSlotsSignsAndColors()
    {
        foreach (MegaRoomDefinition def in MegaStationCatalog.Rooms)
        {
            Assert.False(string.IsNullOrWhiteSpace(def.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(def.Description));
            Assert.False(string.IsNullOrWhiteSpace(def.IconKey));
            Assert.False(string.IsNullOrWhiteSpace(def.AmbientSoundId));
            Assert.InRange(def.SizeWeight, 1, 3);
            Assert.InRange(def.MaxPerStation, 0, 64);
            Assert.InRange(def.BaseWeight, 0, 60);
            Assert.InRange(def.LightLevelPercent, 0, 100);
            Assert.True(def.LightColorHex.Length == 7 && def.LightColorHex[0] == '#');
            Assert.NotEmpty(def.Slots);
            Assert.NotEmpty(def.SignPatterns);
            Assert.All(def.SignPatterns, p => Assert.Contains("{0}", p));
            Assert.All(def.Slots, s => Assert.InRange(s.ChanceBasisPoints, 0, 10000));
            if (!def.HiddenOnly)
            {
                Assert.True(def.MaxPerStation != 0 || def.Kind == MegaRoomKind.TransitHub);
            }
        }
    }

    [Fact]
    public void Catalog_EveryMandatoryServiceHasMandatoryRoom()
    {
        Assert.Equal(10, MegaStationCatalog.MandatoryServices.Count);
        foreach (StationServiceKind service in MegaStationCatalog.MandatoryServices)
        {
            Assert.True(MegaStationCatalog.MandatoryServiceRooms.ContainsKey(service), $"Нет комнаты для службы {service}.");
            MegaRoomKind roomKind = MegaStationCatalog.MandatoryServiceRooms[service];
            MegaRoomDefinition def = MegaStationCatalog.GetRoom(roomKind);
            Assert.Equal(service, def.Service);
            Assert.False(def.HiddenOnly);
        }
    }

    [Fact]
    public void Catalog_HasHiddenOnlyRoomsAndKnownHubAnchors()
    {
        Assert.True(MegaStationCatalog.HiddenOnlyRooms.Count >= 5);
        foreach (MegaRoomKind kind in MegaStationCatalog.HiddenOnlyRooms)
        {
            Assert.True(MegaStationCatalog.GetRoom(kind).HiddenOnly);
            Assert.Equal(0, MegaStationCatalog.GetRoom(kind).BaseWeight);
        }

        Assert.NotEmpty(MegaStationCatalog.KnownHubInteractableIds);
        Assert.Contains("mission_terminal", MegaStationCatalog.KnownHubInteractableIds);
        Assert.Contains("boarding_gate", MegaStationCatalog.KnownHubInteractableIds);
        Assert.Contains("npc:clerk", MegaStationCatalog.KnownHubInteractableIds);
        Assert.Equal(MegaStationCatalog.KnownHubInteractableIds.Count,
            MegaStationCatalog.KnownHubInteractableIds.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Catalog_ProfilesCoverAllStationTypes_AndRequiredRoomsAreAllowed()
    {
        Assert.Equal(9, MegaStationCatalog.Profiles.Count);
        foreach (StationTypeDefinition typeDef in StationCatalog.StationTypes)
        {
            MegaStationProfile? profile = MegaStationCatalog.FindProfile(typeDef.Id);
            Assert.NotNull(profile);
            foreach (MegaRequiredRoom required in profile!.RequiredRooms)
            {
                MegaRoomDefinition def = MegaStationCatalog.GetRoom(required.Kind);
                Assert.True(MegaStationCatalog.IsRoomAllowedOnStation(def, typeDef.Id));
                Assert.False(def.HiddenOnly);
                Assert.InRange(required.Count, 1, 8);
                if (def.MaxPerStation > 0)
                {
                    Assert.True(required.Count <= def.MaxPerStation, $"{typeDef.Id}: {required.Kind} требует {required.Count} > лимита {def.MaxPerStation}.");
                }
            }

            foreach (MegaRoomWeight weight in profile.PreferredRooms)
            {
                Assert.True(weight.Weight > 0);
                Assert.True(MegaStationCatalog.IsRoomAllowedOnStation(MegaStationCatalog.GetRoom(weight.Kind), typeDef.Id));
            }
        }
    }

    [Fact]
    public void Catalog_ThemeAffinityMatchesPrimaryAndMismatch()
    {
        Assert.Equal(300, MegaStationCatalog.ThemeAffinityPercent(StationDeckTheme.Residential, StationRoomCategory.Habitation));
        Assert.Equal(160, MegaStationCatalog.ThemeAffinityPercent(StationDeckTheme.Residential, StationRoomCategory.Medical));
        Assert.Equal(100, MegaStationCatalog.ThemeAffinityPercent(StationDeckTheme.Technical, StationRoomCategory.Food));
        Assert.Equal(45, MegaStationCatalog.ThemeAffinityPercent(StationDeckTheme.Science, StationRoomCategory.Habitation));
        foreach (StationDeckTheme theme in Enum.GetValues(typeof(StationDeckTheme)))
        {
            foreach (StationRoomCategory category in Enum.GetValues(typeof(StationRoomCategory)))
            {
                int value = MegaStationCatalog.ThemeAffinityPercent(theme, category);
                Assert.InRange(value, 45, 300);
            }
        }
    }

    // ---------------- Сиды и детерминизм ----------------

    [Fact]
    public void Seeds_RootAndFor_AreDeterministicAndDomainSeparated()
    {
        ulong root = MegaStationSeeds.Root(BaseWorld);
        Assert.Equal(root, MegaStationSeeds.Root(BaseWorld));
        Assert.NotEqual(root, MegaStationSeeds.Root(BaseWorld + 1));
        ulong key = MegaStationSeeds.PackLocation(0, 1);
        ulong a = MegaStationSeeds.For(root, MegaStationDomain.Layout, key, MegaStationSeeds.PurposeStationSeed, 0);
        Assert.Equal(a, MegaStationSeeds.For(root, MegaStationDomain.Layout, key, MegaStationSeeds.PurposeStationSeed, 0));
        Assert.NotEqual(a, MegaStationSeeds.For(root, MegaStationDomain.Secrets, key, MegaStationSeeds.PurposeStationSeed, 0));
        Assert.NotEqual(a, MegaStationSeeds.For(root, MegaStationDomain.Layout, key, MegaStationSeeds.PurposeStationSeed, 1));
        Assert.NotEqual(a, MegaStationSeeds.For(root, MegaStationDomain.Layout, MegaStationSeeds.PackLocation(1, 1), MegaStationSeeds.PurposeStationSeed, 0));
    }

    [Fact]
    public void Seeds_TestVectorsAreStable()
    {
        ulong root = MegaStationSeeds.Root(0x51A7UL);
        Assert.Equal(0x7E55AA1DDF355895UL, root);
        ulong key = MegaStationSeeds.PackLocation(0, 1);
        Assert.Equal(
            0xB56F692EAE7241E9UL,
            MegaStationSeeds.For(root, MegaStationDomain.Layout, key, MegaStationSeeds.PurposeStationSeed, 0));
        Assert.Equal(
            0x9CC8186B6A615E88UL,
            MegaStationSeeds.For(root, MegaStationDomain.Layout, key, MegaStationSeeds.PurposeTypePick, 0));
        Assert.Equal(
            0x5F120EB52B5F202FUL,
            MegaStationSeeds.For(root, MegaStationDomain.Secrets, MegaStationSeeds.PackLocation(1, 0), 1, 3));
        Assert.Equal("megastation-v1", MegaStationSeeds.SeedTag);
        Assert.InRange(MegaStationSeeds.BasisPoints(123456789UL), 0, 9999);
    }

    [Fact]
    public void Generate_SameInputsAreDeterministic()
    {
        MegaStationPlan first = Generate(42);
        MegaStationPlan second = Generate(42);
        Assert.Equal(Fingerprint(first), Fingerprint(second));
        Assert.Equal(first.Rooms.Count, second.Rooms.Count);
        Assert.Equal(first.Secrets.Count, second.Secrets.Count);
    }

    [Fact]
    public void Generate_DifferentSeedsGiveDifferentStations()
    {
        MegaStationPlan a = Generate(1);
        MegaStationPlan b = Generate(2);
        Assert.NotEqual(a.StationSeed, b.StationSeed);
        Assert.NotEqual(Fingerprint(a), Fingerprint(b));
    }

    [Fact]
    public void Generate_StationIdOverrideChangesSeedDeterministically()
    {
        var baseReq = new MegaStationRequest { WorldSeed = BaseWorld, GalaxyIndex = 0, SystemIndex = 3, StationIndex = 1 };
        var withId = new MegaStationRequest { WorldSeed = BaseWorld, GalaxyIndex = 0, SystemIndex = 3, StationIndex = 1, StationId = "dock-alpha-7" };
        var withId2 = new MegaStationRequest { WorldSeed = BaseWorld, GalaxyIndex = 0, SystemIndex = 3, StationIndex = 1, StationId = "dock-alpha-7" };
        var otherId = new MegaStationRequest { WorldSeed = BaseWorld, GalaxyIndex = 0, SystemIndex = 3, StationIndex = 1, StationId = "dock-beta-8" };
        MegaStationPlan p0 = MegaStationGenerator.Generate(baseReq);
        MegaStationPlan p1 = MegaStationGenerator.Generate(withId);
        MegaStationPlan p2 = MegaStationGenerator.Generate(withId2);
        MegaStationPlan p3 = MegaStationGenerator.Generate(otherId);
        Assert.NotEqual(p0.StationSeed, p1.StationSeed);
        Assert.Equal(p1.StationSeed, p2.StationSeed);
        Assert.NotEqual(p1.StationSeed, p3.StationSeed);
        Assert.Equal(Fingerprint(p1), Fingerprint(p2));
    }

    [Fact]
    public void Generate_CultureIndependent()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ru = Fingerprint(Generate(9));
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            string en = Fingerprint(Generate(9));
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string de = Fingerprint(Generate(9));
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string inv = Fingerprint(Generate(9));
            Assert.Equal(ru, en);
            Assert.Equal(ru, de);
            Assert.Equal(ru, inv);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    // ---------------- Масштаб, тиры, конфиг ----------------

    [Fact]
    public void Generate_AllTiersAndTypesReachableAcrossFuzz()
    {
        var tiers = new HashSet<MegaStationTier>();
        var types = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < 160; i++)
        {
            MegaStationPlan plan = Generate(i);
            tiers.Add(plan.Tier);
            types.Add(plan.StationTypeId);
        }

        Assert.Equal(4, tiers.Count);
        Assert.Equal(StationCatalog.StationTypes.Count, types.Count);
    }

    [Fact]
    public void Fuzz_AllGeneratedPlansAreValidAndWithinGlobalBounds()
    {
        for (int i = 0; i < 220; i++)
        {
            MegaStationPlan plan = Generate(i);
            MegaStationValidationResult result = MegaStationValidator.Validate(plan);
            Assert.True(result.IsValid, $"Сид {i}: {string.Join("; ", result.Errors)}");
            Assert.InRange(plan.Decks.Count, 3, MegaStationConfig.MaxDecksSupported);
            Assert.InRange(plan.Rooms.Count, MegaStationConfig.MinRoomsSupported, MegaStationConfig.MaxRoomsSupported);
            Assert.InRange(plan.Population, 1, MegaStationConfig.MaxPopulationSupported);
            Assert.All(plan.Decks, d => Assert.InRange(d.RoomIds.Count, 1, MegaStationConfig.MaxRoomsPerDeck));
            Assert.InRange(plan.Secrets.Count, 1, MegaStationConfig.MaxSecretsSupported);
            Assert.InRange(plan.TechLevel, 1, 10);
            Assert.InRange(plan.Wealth, 1, 10);
        }
    }

    [Fact]
    public void ForcedTier_DeckAndRoomBoundsRespected()
    {
        var deckBounds = new Dictionary<MegaStationTier, (int MinDeck, int MaxDeck, int MinRooms)>
        {
            [MegaStationTier.Outpost] = (4, 6, 44),
            [MegaStationTier.Standard] = (7, 10, 76),
            [MegaStationTier.Grand] = (11, 15, 140),
            [MegaStationTier.Megastructure] = (16, 20, 250),
        };
        foreach (MegaStationTier tier in deckBounds.Keys)
        {
            var (minDeck, maxDeck, minRooms) = deckBounds[tier];
            for (int i = 0; i < 14; i++)
            {
                MegaStationPlan plan = Generate(i, tier: tier);
                Assert.Equal(tier, plan.Tier);
                int allowedExtraDeck = plan.Decks.Any(d => d.IsSecret) ? 1 : 0;
                Assert.InRange(plan.Decks.Count, minDeck, Math.Min(MegaStationConfig.MaxDecksSupported, maxDeck + allowedExtraDeck));
                Assert.True(plan.PublicRoomCount >= minRooms, $"{tier}: {plan.PublicRoomCount} < {minRooms}");
                Assert.True(plan.Rooms.Count <= MegaStationConfig.MaxRoomsSupported);
            }
        }
    }

    [Fact]
    public void ForcedTier_HigherTierHasMoreRoomsAndDecksOnAverage()
    {
        double AvgRooms(MegaStationTier tier)
        {
            int sum = 0;
            for (int i = 0; i < 12; i++)
            {
                sum += Generate(i + 100, tier: tier).Rooms.Count;
            }

            return sum / 12.0;
        }

        double outpost = AvgRooms(MegaStationTier.Outpost);
        double standard = AvgRooms(MegaStationTier.Standard);
        double grand = AvgRooms(MegaStationTier.Grand);
        double mega = AvgRooms(MegaStationTier.Megastructure);
        Assert.True(outpost < standard, $"{outpost} vs {standard}");
        Assert.True(standard < grand, $"{standard} vs {grand}");
        Assert.True(grand < mega, $"{grand} vs {mega}");
        Assert.True(mega >= 140.0, $"Средний размер мегаструктуры слишком мал: {mega}");
    }

    [Fact]
    public void ForcedMegastructure_ProducesHugeMultiDeckStation()
    {
        bool foundHuge = false;
        for (int i = 0; i < 12; i++)
        {
            MegaStationPlan plan = Generate(i, tier: MegaStationTier.Megastructure);
            if (plan.Rooms.Count >= 140 && plan.Decks.Count >= 9)
            {
                foundHuge = true;
                Assert.Contains(plan.Decks, d => d.IsSecret || d.RoomIds.Count > 10);
                break;
            }
        }

        Assert.True(foundHuge, "Не найдена мегаструктура с 140+ комнатами и 9+ палубами.");
    }

    [Fact]
    public void SmallStationTypes_StillHaveAtLeastThreeDecksAndThirtyRooms()
    {
        foreach (string type in new[] { "order_monastery", "free_pirate", "hydroponic_agri" })
        {
            for (int i = 0; i < 8; i++)
            {
                MegaStationPlan plan = Generate(i, type);
                Assert.Equal(type, plan.StationTypeId);
                Assert.True(plan.Decks.Count >= 3, $"{type}: палуб {plan.Decks.Count}");
                Assert.True(plan.Rooms.Count >= 30, $"{type}: комнат {plan.Rooms.Count}");
            }
        }
    }

    [Fact]
    public void Config_NarrowLimitsAreRespected()
    {
        var config = new MegaStationConfig { MinRooms = 30, MaxRooms = 64, MinDecks = 3, MaxDecks = 4 };
        for (int i = 0; i < 10; i++)
        {
            MegaStationPlan plan = Generate(i, stationType: "naval_police", tier: MegaStationTier.Grand, config: config);
            Assert.InRange(plan.Rooms.Count, 30, 64);
            Assert.InRange(plan.Decks.Count, 3, 4);
            Assert.True(MegaStationValidator.Validate(plan).IsValid);
            Assert.True(plan.Secrets.Count <= 16);
        }
    }

    [Fact]
    public void Config_ValidateRejectsInvalidValuesAndClampedIsIdempotent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaStationConfig { MinRooms = 10 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaStationConfig { MaxRooms = 500 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaStationConfig { MinRooms = 60, MaxRooms = 40 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaStationConfig { MaxDecks = 2 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaStationConfig { MinDecks = 9, MaxDecks = 5 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaStationConfig { MaxSecrets = 1 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MegaStationConfig { Quality = (StationQualityProfile)99 }.Validate());

        MegaStationConfig clamped = new MegaStationConfig
        {
            MinRooms = 1,
            MaxRooms = 9999,
            MinDecks = 0,
            MaxDecks = 99,
            MaxSecrets = 99,
            Quality = (StationQualityProfile)77,
        }.Clamped();
        Assert.Equal(MegaStationConfig.MinRoomsSupported, clamped.MinRooms);
        Assert.Equal(MegaStationConfig.MaxRoomsSupported, clamped.MaxRooms);
        Assert.Equal(MegaStationConfig.MinDecksSupported, clamped.MinDecks);
        Assert.Equal(MegaStationConfig.MaxDecksSupported, clamped.MaxDecks);
        Assert.Equal(MegaStationConfig.MaxSecretsSupported, clamped.MaxSecrets);
        Assert.Equal(StationQualityProfile.Balanced, clamped.Quality);
        MegaStationConfig twice = clamped.Clamped();
        Assert.Equal(clamped.MinRooms, twice.MinRooms);
        Assert.Equal(clamped.MaxRooms, twice.MaxRooms);
        Assert.Equal(clamped.MaxDecks, twice.MaxDecks);
    }

    [Fact]
    public void Generate_ExplicitOverridesAreApplied()
    {
        var request = new MegaStationRequest
        {
            WorldSeed = BaseWorld,
            GalaxyIndex = 0,
            SystemIndex = 5,
            StationIndex = 2,
            StationTypeId = "order_monastery",
            Tier = MegaStationTier.Grand,
            Faction = FactionType.OrderOfKeepers,
            Culture = SettlementCulture.Theocracy,
            TechLevel = 2,
            Wealth = 3,
        };
        MegaStationPlan plan = MegaStationGenerator.Generate(request);
        Assert.Equal("order_monastery", plan.StationTypeId);
        Assert.Equal(MegaStationTier.Grand, plan.Tier);
        Assert.Equal(FactionType.OrderOfKeepers, plan.Faction);
        Assert.Equal(SettlementCulture.Theocracy, plan.Culture);
        Assert.Equal(2, plan.TechLevel);
        Assert.Equal(3, plan.Wealth);
        Assert.NotEqual("science_atheism", plan.ReligionId);
        Assert.True(MegaStationValidator.Validate(plan).IsValid);
    }

    [Fact]
    public void Generate_InvalidArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => MegaStationGenerator.Generate((MegaStationRequest)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => MegaStationGenerator.Generate(BaseWorld, -1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MegaStationGenerator.Generate(BaseWorld, 0, 4096, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MegaStationGenerator.Generate(BaseWorld, 0, 0, 1024));
        Assert.Throws<ArgumentException>(() => MegaStationGenerator.Generate(new MegaStationRequest { StationTypeId = "no_such_type" }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MegaStationGenerator.Generate(
            BaseWorld, 0, 0, 0, new MegaStationConfig { MinRooms = 5 }));
    }

    // ---------------- Обязательные службы ----------------

    public static IEnumerable<object[]> MandatoryServicesData()
    {
        foreach (StationServiceKind service in MegaStationCatalog.MandatoryServices)
        {
            yield return new object[] { service };
        }
    }

    [Theory]
    [MemberData(nameof(MandatoryServicesData))]
    public void MandatoryService_IsPresentAndReachableForAllSeeds(StationServiceKind service)
    {
        for (int i = 0; i < 60; i++)
        {
            MegaStationPlan plan = Generate(i);
            List<int> rooms = plan.GetServiceRooms(service);
            Assert.True(rooms.Count > 0, $"Сид {i}: нет службы {service}.");
            Assert.Contains(rooms, id => plan.ComputeRoute(plan.EntryRoomId, id).Count > 0);
        }
    }

    [Fact]
    public void Generate_DockIsOnGroundDeckAndIsEntry()
    {
        for (int i = 0; i < 40; i++)
        {
            MegaStationPlan plan = Generate(i);
            StationRoom entry = plan.EntryRoom!;
            Assert.NotNull(entry);
            Assert.Equal(MegaRoomKind.Dock, entry.Kind);
            Assert.Equal(0, entry.DeckIndex);
            Assert.False(entry.IsSecret);
            Assert.True(entry.HasService(StationServiceKind.Dock));
        }
    }

    [Fact]
    public void Generate_EveryUpperDeckHasTransitHubAndGroundHasConcourse()
    {
        for (int i = 0; i < 40; i++)
        {
            MegaStationPlan plan = Generate(i);
            Assert.Contains(plan.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.Concourse && r.DeckIndex == 0);
            foreach (StationDeck deck in plan.Decks)
            {
                if (deck.IsSecret || deck.Index == 0)
                {
                    continue;
                }

                Assert.Contains(plan.Rooms, r => r.DeckIndex == deck.Index && !r.IsSecret && r.Kind == MegaRoomKind.TransitHub);
            }
        }
    }

    [Fact]
    public void Generate_TypeSpecificRequiredRoomsPresent()
    {
        foreach (StationTypeDefinition typeDef in StationCatalog.StationTypes)
        {
            MegaStationProfile profile = MegaStationCatalog.FindProfile(typeDef.Id)!;
            MegaStationPlan plan = Generate(3, typeDef.Id, MegaStationTier.Grand);
            foreach (MegaRequiredRoom required in profile.RequiredRooms)
            {
                int count = plan.Rooms.Count(r => !r.IsSecret && r.Kind == required.Kind);
                Assert.True(count >= required.Count, $"{typeDef.Id}: {required.Kind} {count} < {required.Count}.");
            }
        }
    }

    [Fact]
    public void Generate_CrewQuartersAndEscapeBayPresentAcrossFuzz()
    {
        for (int i = 0; i < 50; i++)
        {
            MegaStationPlan plan = Generate(i);
            Assert.Contains(plan.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.CrewQuarters);
            Assert.Contains(plan.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.EscapeBay && r.DeckIndex == 0);
            Assert.True(plan.HasService(StationServiceKind.Evacuation));
            Assert.True(plan.HasService(StationServiceKind.SaveNetwork));
            Assert.Contains(plan.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.CommsHub
                && r.Slots.Any(s => s.HubInteractableId == "save_terminal"));
        }
    }

    // ---------------- Связность, геометрия, петли ----------------

    [Fact]
    public void Fuzz_AllNonSecretRoomsReachableAndHaveConnections()
    {
        for (int i = 0; i < 70; i++)
        {
            MegaStationPlan plan = Generate(i + 200);
            HashSet<int> reached = ReachableRooms(plan, plan.EntryRoomId);
            for (int r = 0; r < plan.Rooms.Count; r++)
            {
                if (!plan.Rooms[r].IsSecret)
                {
                    Assert.Contains(r, reached);
                }
            }

            foreach (StationRoom room in plan.Rooms)
            {
                Assert.Contains(plan.Connections, c => c.RoomAId == room.Id || c.RoomBId == room.Id);
            }
        }
    }

    [Fact]
    public void Fuzz_EveryDeckWithThreePlusRoomsHasLoopAndVerticalElevators()
    {
        for (int i = 0; i < 50; i++)
        {
            MegaStationPlan plan = Generate(i + 300);
            foreach (StationDeck deck in plan.Decks)
            {
                if (deck.IsSecret)
                {
                    continue;
                }

                int normal = deck.RoomIds.Count(id => !plan.Rooms[id].IsSecret);
                if (normal >= 3)
                {
                    Assert.Contains(plan.Connections, c => !c.IsSecret && c.IsLoop && !c.IsVertical
                        && c.DeckA == deck.Index && c.DeckB == deck.Index);
                }
            }

            for (int d = 0; d + 1 < plan.Decks.Count; d++)
            {
                if (plan.Decks[d].IsSecret || plan.Decks[d + 1].IsSecret)
                {
                    continue;
                }

                Assert.Contains(plan.Connections, c => !c.IsSecret && c.IsVertical
                    && c.Kind == StationConnectionKind.Elevator
                    && ((c.DeckA == d && c.DeckB == d + 1) || (c.DeckA == d + 1 && c.DeckB == d)));
            }
        }
    }

    [Fact]
    public void Fuzz_ConnectionRulesHold_NoDuplicatesNoSelfLoopsVerticalAdjacent()
    {
        for (int i = 0; i < 40; i++)
        {
            MegaStationPlan plan = Generate(i + 400);
            var pairs = new HashSet<(int, int)>();
            foreach (StationConnection c in plan.Connections)
            {
                Assert.NotEqual(c.RoomAId, c.RoomBId);
                int low = Math.Min(c.RoomAId, c.RoomBId);
                int high = Math.Max(c.RoomAId, c.RoomBId);
                Assert.True(pairs.Add((low, high)), $"Дубликат связи {low}-{high}.");
                StationRoom a = plan.Rooms[c.RoomAId];
                StationRoom b = plan.Rooms[c.RoomBId];
                Assert.Equal(a.DeckIndex, c.DeckA);
                Assert.Equal(b.DeckIndex, c.DeckB);
                Assert.Equal(a.DeckIndex != b.DeckIndex, c.IsVertical);
                if (!c.IsVertical)
                {
                    Assert.NotEqual(StationConnectionKind.Elevator, c.Kind);
                    Assert.NotEqual(StationConnectionKind.Stairwell, c.Kind);
                }
                else
                {
                    Assert.Equal(1, Math.Abs(a.DeckIndex - b.DeckIndex));
                    Assert.Contains(c.Kind, new[]
                    {
                        StationConnectionKind.Elevator, StationConnectionKind.CargoLift, StationConnectionKind.Stairwell,
                    });
                }

                if (a.IsSecret || b.IsSecret)
                {
                    Assert.True(c.IsSecret);
                }
            }
        }
    }

    [Fact]
    public void Fuzz_RoomsDoNotOverlapAndStayWithinDeckGrid()
    {
        for (int i = 0; i < 40; i++)
        {
            MegaStationPlan plan = Generate(i + 500);
            foreach (StationDeck deck in plan.Decks)
            {
                for (int a = 0; a < deck.RoomIds.Count; a++)
                {
                    StationRoom ra = plan.Rooms[deck.RoomIds[a]];
                    Assert.True(ra.X >= 0 && ra.Y >= 0);
                    Assert.True(ra.X + ra.Width <= deck.GridWidth);
                    Assert.True(ra.Y + ra.Depth <= deck.GridDepth);
                    Assert.True(ra.Width >= 4 && ra.Depth >= 4);
                    for (int b = a + 1; b < deck.RoomIds.Count; b++)
                    {
                        StationRoom rb = plan.Rooms[deck.RoomIds[b]];
                        bool overlap = ra.X < rb.X + rb.Width && rb.X < ra.X + ra.Width
                            && ra.Y < rb.Y + rb.Depth && rb.Y < ra.Y + ra.Depth;
                        Assert.False(overlap, $"Комнаты {ra.Id} и {rb.Id} пересекаются.");
                    }
                }
            }
        }
    }

    [Fact]
    public void Validator_NullPlanIsInvalid()
    {
        MegaStationValidationResult result = MegaStationValidator.Validate(null);
        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Validator_DetectsBrokenConnectivity()
    {
        MegaStationPlan plan = Generate(7);
        StationRoom target = plan.Rooms.First(r => !r.IsSecret && r.Id != plan.EntryRoomId);
        plan.Connections = plan.Connections.Where(c => c.RoomAId != target.Id && c.RoomBId != target.Id).ToList();
        MegaStationValidationResult result = MegaStationValidator.Validate(plan);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("изолирована", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("недостижима", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_DetectsGeometryAndPlacementViolations()
    {
        MegaStationPlan plan = Generate(8);
        StationRoom first = plan.Rooms.First(r => !r.IsSecret);
        StationRoom second = plan.Rooms.First(r => r.Id != first.Id && r.DeckIndex == first.DeckIndex && !r.IsSecret);
        second.X = first.X;
        second.Y = first.Y;
        MegaStationValidationResult overlap = MegaStationValidator.Validate(plan);
        Assert.False(overlap.IsValid);
        Assert.Contains(overlap.Errors, e => e.Contains("пересекаются", StringComparison.Ordinal));

        MegaStationPlan plan2 = Generate(9);
        plan2.Rooms[0].X = -5;
        MegaStationValidationResult bounds = MegaStationValidator.Validate(plan2);
        Assert.False(bounds.IsValid);
        Assert.Contains(bounds.Errors, e => e.Contains("границы", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_DetectsMissingMandatoryServiceAndBrokenMetadata()
    {
        MegaStationPlan plan = Generate(10);
        StationRoom concourse = plan.Rooms.First(r => r.Kind == MegaRoomKind.Concourse);
        concourse.Service = null;
        concourse.Services = Array.Empty<StationServiceKind>();
        plan.Name = " ";
        plan.Population = -5;
        MegaStationValidationResult result = MegaStationValidator.Validate(plan);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("InfoNpc", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("Население", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("имя", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_DetectsSecretViolations()
    {
        MegaStationPlan plan = Generate(11);
        plan.Secrets[0].Detection = StationSecretDetection.None;
        plan.Secrets[0].RewardLabel = " ";
        plan.Rumors = plan.Rumors.Where(r => r.SecretId != 0).ToList();
        MegaStationValidationResult result = MegaStationValidator.Validate(plan);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("способа обнаружения", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("награда", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("слуха-подсказки", StringComparison.Ordinal));

        MegaStationPlan plan2 = Generate(12);
        StationSecret hidden = plan2.Secrets.First(s => s.IsHiddenRoom);
        plan2.Rooms[hidden.RoomId].IsSecret = false;
        MegaStationValidationResult result2 = MegaStationValidator.Validate(plan2);
        Assert.False(result2.IsValid);
    }

    [Fact]
    public void Validator_DetectsStreamingCoverageAndSignViolations()
    {
        MegaStationPlan plan = Generate(13);
        MegaStationStreamChunk first = plan.Streaming.Chunks[0];
        var chunks = plan.Streaming.Chunks.ToList();
        chunks[0] = first with { RoomIds = first.RoomIds.Take(first.RoomIds.Count - 1).ToArray() };
        plan.Streaming.Chunks = chunks;
        int marketRoomId = plan.Rooms.First(r => r.Service == StationServiceKind.Market).Id;
        plan.Signs = plan.Signs.Where(s => s.RoomId != marketRoomId).ToList();
        MegaStationValidationResult result = MegaStationValidator.Validate(plan);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("стриминга", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("указателя", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_ReportsBrokenReferencesInsteadOfThrowing()
    {
        // Валидатор обязан описывать повреждённый план, а не падать: битые ссылки палубы и комнаты
        // раньше приводили к IndexOutOfRangeException внутри проверки связности и тайн.
        MegaStationPlan deckPlan = Generate(14);
        var decks = deckPlan.Decks.ToList();
        var deckRoomIds = decks[0].RoomIds.ToList();
        deckRoomIds.Add(deckPlan.Rooms.Count + 5);
        decks[0].RoomIds = deckRoomIds;
        deckPlan.Decks = decks;
        MegaStationValidationResult deckResult = MegaStationValidator.Validate(deckPlan);
        Assert.False(deckResult.IsValid);
        Assert.Contains(deckResult.Errors, e => e.Contains("несуществующую комнату", StringComparison.Ordinal));

        MegaStationPlan secretDeckPlan = Generate(15);
        StationRoom secretRoom = secretDeckPlan.Rooms.First(r => r.IsSecret);
        secretRoom.DeckIndex = secretDeckPlan.Decks.Count + 3;
        MegaStationValidationResult secretResult = MegaStationValidator.Validate(secretDeckPlan);
        Assert.False(secretResult.IsValid);
        Assert.Contains(secretResult.Errors, e => e.Contains("DeckIndex", StringComparison.Ordinal));
    }

    [Fact]
    public void ComputeRoute_SkipsConnectionsWithBrokenRoomIds()
    {
        MegaStationPlan plan = Generate(16);
        int from = plan.EntryRoomId;
        int to = plan.Rooms.First(r => r.Id != from && !r.IsSecret).Id;
        List<int> healthy = plan.ComputeRoute(from, to);
        Assert.NotEmpty(healthy);

        var connections = plan.Connections.ToList();
        connections.Add(new StationConnection
        {
            Id = connections.Count,
            RoomAId = from,
            RoomBId = plan.Rooms.Count + 7,
            Kind = StationConnectionKind.Corridor,
            DeckA = plan.Rooms[from].DeckIndex,
            DeckB = plan.Rooms[from].DeckIndex,
            IsLoop = false,
            IsVertical = false,
            IsSecret = false,
        });
        plan.Connections = connections;
        List<int> broken = plan.ComputeRoute(from, to);
        Assert.Equal(healthy, broken);
    }

    // ---------------- Тайны ----------------

    [Fact]
    public void Fuzz_SecretsCountsScaleWithTierAndStayWithinLimits()
    {
        var minimum = new Dictionary<MegaStationTier, int>
        {
            [MegaStationTier.Outpost] = 3,
            [MegaStationTier.Standard] = 4,
            [MegaStationTier.Grand] = 6,
            [MegaStationTier.Megastructure] = 8,
        };
        for (int i = 0; i < 80; i++)
        {
            MegaStationPlan plan = Generate(i + 600);
            Assert.InRange(plan.Secrets.Count, minimum[plan.Tier], MegaStationConfig.MaxSecretsSupported);
        }
    }

    [Fact]
    public void Fuzz_SecretsAreFullyDescribedAndScaledByTier()
    {
        int outpostSecrets = 0;
        int megaSecrets = 0;
        for (int i = 0; i < 12; i++)
        {
            outpostSecrets += Generate(i, tier: MegaStationTier.Outpost).Secrets.Count;
            megaSecrets += Generate(i, tier: MegaStationTier.Megastructure).Secrets.Count;
        }

        Assert.True(megaSecrets > outpostSecrets, $"{megaSecrets} vs {outpostSecrets}");

        for (int i = 0; i < 40; i++)
        {
            MegaStationPlan plan = Generate(i + 700);
            foreach (StationSecret secret in plan.Secrets)
            {
                Assert.False(string.IsNullOrWhiteSpace(secret.Name));
                Assert.False(string.IsNullOrWhiteSpace(secret.Hint));
                Assert.False(string.IsNullOrWhiteSpace(secret.RumorText));
                Assert.False(string.IsNullOrWhiteSpace(secret.RewardLabel));
                Assert.NotEqual(StationSecretDetection.None, secret.Detection);
                Assert.InRange(secret.RequiredSkill, 0, 6);
                Assert.InRange(secret.LockDifficulty, 0, 5);
                Assert.InRange(secret.DangerLevel, 1, 5);
                Assert.InRange(secret.RewardCredits, 1, 100000);
                Assert.Contains(plan.Rumors, r => r.SecretId == secret.Id && r.Text == secret.RumorText);
                if (secret.Detection.HasFlag(StationSecretDetection.Profession))
                {
                    Assert.False(string.IsNullOrWhiteSpace(secret.RequiredProfessionId));
                }

                if (secret.Detection.HasFlag(StationSecretDetection.Item))
                {
                    Assert.False(string.IsNullOrWhiteSpace(secret.RequiredItemId));
                }

                if (secret.Detection.HasFlag(StationSecretDetection.RandomFind))
                {
                    Assert.InRange(secret.RandomFindChanceBasisPoints, 500, 2000);
                }
            }
        }
    }

    [Fact]
    public void Fuzz_HiddenRoomsAreMarkedSecretAndLinkedBySecretEdges()
    {
        int hiddenSeen = 0;
        for (int i = 0; i < 50; i++)
        {
            MegaStationPlan plan = Generate(i + 800);
            foreach (StationRoom room in plan.Rooms)
            {
                if (!room.IsSecret)
                {
                    continue;
                }

                hiddenSeen++;
                Assert.Contains(plan.Rooms, normal => !normal.IsSecret);
                Assert.Contains(plan.Connections, c => c.IsSecret && (c.RoomAId == room.Id || c.RoomBId == room.Id));
            }

            foreach (StationSecret secret in plan.Secrets)
            {
                if (!secret.IsHiddenRoom)
                {
                    continue;
                }

                Assert.True(plan.Rooms[secret.RoomId].IsSecret);
                Assert.False(plan.Rooms[secret.EntryRoomId].IsSecret);
                Assert.InRange(secret.ConnectionId, 0, plan.Connections.Count - 1);
                StationConnection link = plan.Connections[secret.ConnectionId];
                Assert.True(link.IsSecret);
                Assert.True((link.RoomAId == secret.RoomId && link.RoomBId == secret.EntryRoomId)
                    || (link.RoomBId == secret.RoomId && link.RoomAId == secret.EntryRoomId));
            }
        }

        Assert.True(hiddenSeen > 0);
    }

    [Fact]
    public void Fuzz_SecretKindsAndDetectionMethodsVary()
    {
        var kinds = new HashSet<StationSecretKind>();
        StationSecretDetection allFlags = StationSecretDetection.None;
        for (int i = 0; i < 60; i++)
        {
            foreach (StationSecret secret in Generate(i + 900).Secrets)
            {
                kinds.Add(secret.Kind);
                allFlags |= secret.Detection;
            }
        }

        Assert.True(kinds.Count >= 8, $"Видов тайн: {kinds.Count}");
        Assert.True(allFlags.HasFlag(StationSecretDetection.Perception));
        Assert.True(allFlags.HasFlag(StationSecretDetection.Profession));
        Assert.True(allFlags.HasFlag(StationSecretDetection.Item));
        Assert.True(allFlags.HasFlag(StationSecretDetection.Rumor));
        Assert.True(allFlags.HasFlag(StationSecretDetection.RandomFind));
        Assert.True(allFlags.HasFlag(StationSecretDetection.HiddenPassage));
        Assert.True(allFlags.HasFlag(StationSecretDetection.Puzzle));
    }

    [Fact]
    public void Secrets_EmptyContextFindsNothingAndMaxContextFindsEverything()
    {
        var empty = new SecretDetectionContext();
        var maxed = new SecretDetectionContext
        {
            PerceptionSkill = 10,
            LockpickSkill = 10,
            SearchingHiddenPassages = true,
            ProfessionId = "engineer",
            Items = new[] { "multitool", "master_key", "cipher_key" },
            KnownRumors = Enumerable.Range(0, 32).ToArray(),
            LuckBasisPoints = 0,
        };
        for (int i = 0; i < 4; i++)
        {
            MegaStationPlan plan = Generate(i + 1000);
            foreach (StationSecret secret in plan.Secrets)
            {
                Assert.False(MegaStationSecrets.EvaluateDetection(secret, empty).CanDiscover);
                Assert.False(MegaStationSecrets.EvaluateDetection(secret, null).CanDiscover);
                Assert.True(MegaStationSecrets.EvaluateDetection(secret, maxed).CanDiscover, $"Тайна {secret.Id} не найдена max-контекстом.");
            }
        }
    }

    private static StationSecret CraftedSecret(
        StationSecretDetection detection,
        int requiredSkill = 0,
        int lockDifficulty = 0,
        string profession = "",
        string item = "",
        string key = "",
        int chance = 0)
        => new()
        {
            Id = 5,
            Kind = StationSecretKind.HiddenRoom,
            Detection = detection,
            RequiredSkill = requiredSkill,
            LockDifficulty = lockDifficulty,
            RequiredProfessionId = profession,
            RequiredItemId = item,
            KeyId = key,
            RandomFindChanceBasisPoints = chance,
            RewardLabel = "x",
        };

    [Fact]
    public void Secrets_PerceptionDetectionRespectsSkillThreshold()
    {
        StationSecret secret = CraftedSecret(StationSecretDetection.Perception, requiredSkill: 3);
        Assert.False(MegaStationSecrets.EvaluateDetection(secret, new SecretDetectionContext { PerceptionSkill = 2 }).CanDiscover);
        SecretDiscoveryResult ok = MegaStationSecrets.EvaluateDetection(secret, new SecretDetectionContext { PerceptionSkill = 3 });
        Assert.True(ok.CanDiscover);
        Assert.Equal(StationSecretDetection.Perception, ok.Method);
    }

    [Fact]
    public void Secrets_ProfessionAndItemDetectionWork()
    {
        StationSecret prof = CraftedSecret(StationSecretDetection.Profession, profession: "engineer");
        Assert.True(MegaStationSecrets.EvaluateDetection(prof, new SecretDetectionContext { ProfessionId = "engineer" }).CanDiscover);
        Assert.False(MegaStationSecrets.EvaluateDetection(prof, new SecretDetectionContext { ProfessionId = "medic" }).CanDiscover);

        StationSecret item = CraftedSecret(StationSecretDetection.Item, item: "multitool");
        Assert.True(MegaStationSecrets.EvaluateDetection(item, new SecretDetectionContext { Items = new[] { "multitool" } }).CanDiscover);
        Assert.False(MegaStationSecrets.EvaluateDetection(item, new SecretDetectionContext { Items = new[] { "crowbar" } }).CanDiscover);
    }

    [Fact]
    public void Secrets_RumorAndRandomFindDetectionWork()
    {
        StationSecret rumor = CraftedSecret(StationSecretDetection.Rumor);
        Assert.True(MegaStationSecrets.EvaluateDetection(rumor, new SecretDetectionContext { KnownRumors = new[] { 5 } }).CanDiscover);
        Assert.False(MegaStationSecrets.EvaluateDetection(rumor, new SecretDetectionContext { KnownRumors = new[] { 4 } }).CanDiscover);

        StationSecret random = CraftedSecret(StationSecretDetection.RandomFind, chance: 1000);
        Assert.True(MegaStationSecrets.EvaluateDetection(random, new SecretDetectionContext { LuckBasisPoints = 999 }).CanDiscover);
        Assert.False(MegaStationSecrets.EvaluateDetection(random, new SecretDetectionContext { LuckBasisPoints = 1000 }).CanDiscover);
        Assert.False(MegaStationSecrets.EvaluateDetection(random, new SecretDetectionContext()).CanDiscover);
    }

    [Fact]
    public void Secrets_HiddenPassageAndPuzzleDetectionWork()
    {
        StationSecret passage = CraftedSecret(StationSecretDetection.HiddenPassage, requiredSkill: 2);
        Assert.True(MegaStationSecrets.EvaluateDetection(passage, new SecretDetectionContext
        {
            SearchingHiddenPassages = true,
            PerceptionSkill = 2,
        }).CanDiscover);
        Assert.False(MegaStationSecrets.EvaluateDetection(passage, new SecretDetectionContext
        {
            SearchingHiddenPassages = true,
            PerceptionSkill = 1,
        }).CanDiscover);
        Assert.False(MegaStationSecrets.EvaluateDetection(passage, new SecretDetectionContext
        {
            SearchingHiddenPassages = false,
            PerceptionSkill = 9,
        }).CanDiscover);

        StationSecret puzzle = CraftedSecret(StationSecretDetection.Puzzle, lockDifficulty: 3);
        Assert.Equal(StationSecretDetection.Puzzle,
            MegaStationSecrets.EvaluateDetection(puzzle, new SecretDetectionContext { LockpickSkill = 3 }).Method);
        Assert.False(MegaStationSecrets.EvaluateDetection(puzzle, new SecretDetectionContext { LockpickSkill = 2 }).CanDiscover);
    }

    [Fact]
    public void Secrets_CanOpenRespectsKeyLockpickProfessionAndItem()
    {
        StationSecret locked = CraftedSecret(StationSecretDetection.Puzzle, lockDifficulty: 2, profession: "engineer", item: "multitool", key: "master_key");
        Assert.False(MegaStationSecrets.CanOpen(locked, null));
        Assert.False(MegaStationSecrets.CanOpen(locked, new SecretDetectionContext { LockpickSkill = 1 }));
        Assert.True(MegaStationSecrets.CanOpen(locked, new SecretDetectionContext { LockpickSkill = 2 }));
        Assert.True(MegaStationSecrets.CanOpen(locked, new SecretDetectionContext { Items = new[] { "master_key" } }));
        Assert.True(MegaStationSecrets.CanOpen(locked, new SecretDetectionContext { ProfessionId = "engineer" }));
        Assert.True(MegaStationSecrets.CanOpen(locked, new SecretDetectionContext { Items = new[] { "multitool" } }));

        StationSecret open = CraftedSecret(StationSecretDetection.Perception);
        Assert.True(MegaStationSecrets.CanOpen(open, null));
    }

    // ---------------- Состояние и JSON ----------------

    [Fact]
    public void State_CreateMarksEntryVisitedAndNeighborsKnown()
    {
        MegaStationPlan plan = Generate(14);
        MegaStationState state = MegaStationState.Create(plan);
        Assert.Equal(MegaStationState.CurrentSchemaVersion, state.SchemaVersion);
        Assert.Equal(plan.StationSeed, state.StationSeed);
        Assert.Equal(plan.WorldSeed, state.WorldSeed);
        Assert.True(state.IsRoomKnown(plan.EntryRoomId));
        Assert.True(state.IsRoomVisited(plan.EntryRoomId));
        foreach (StationConnection c in plan.Connections)
        {
            if (c.IsSecret)
            {
                continue;
            }

            if (c.RoomAId == plan.EntryRoomId)
            {
                Assert.True(state.IsRoomKnown(c.RoomBId));
            }
            else if (c.RoomBId == plan.EntryRoomId)
            {
                Assert.True(state.IsRoomKnown(c.RoomAId));
            }
        }

        Assert.Empty(state.DiscoveredSecretIds);
        Assert.Empty(state.OpenedSecretIds);
        Assert.Empty(state.CollectedRewardIds);
    }

    [Fact]
    public void State_MutationsAreIdempotentAndQueriesWork()
    {
        MegaStationPlan plan = Generate(15);
        MegaStationState state = MegaStationState.Create(plan);
        state.DiscoverRoom(5);
        state.DiscoverRoom(5);
        state.MarkRoomVisited(5);
        state.MarkRoomVisited(5);
        state.HearRumor(0);
        state.HearRumor(0);
        state.DiscoverSecret(1);
        state.OpenSecret(1);
        state.CollectReward(1);
        state.CollectReward(1);
        Assert.Single(state.KnownRoomIds, id => id == 5);
        Assert.Single(state.VisitedRoomIds, id => id == 5);
        Assert.Single(state.HeardRumorSecretIds);
        Assert.True(state.IsSecretDiscovered(1));
        Assert.True(state.IsSecretOpened(1));
        Assert.True(state.IsRewardCollected(1));
        Assert.False(state.IsSecretOpened(0));
        Assert.True(state.IsRoomKnown(5));
        Assert.True(state.IsRoomVisited(5));
        Assert.True(state.IsRumorHeard(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.DiscoverRoom(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.MarkRoomVisited(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.DiscoverSecret(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.OpenSecret(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.CollectReward(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.HearRumor(-1));
    }

    [Fact]
    public void SaveState_RoundTripAndDeterministicJson()
    {
        MegaStationPlan plan = Generate(16);
        MegaStationState state = MegaStationState.Create(plan);
        state.MarkRoomVisited(7);
        state.DiscoverRoom(9);
        state.HearRumor(0);
        state.CollectReward(1);
        MegaStationStateSaveState dto = MegaStationStateSaveState.FromState(state);
        string json = dto.ToJson();
        Assert.Equal(json, dto.ToJson());
        Assert.DoesNotContain("\r", json);
        Assert.Contains("\"SchemaVersion\":1", json);
        MegaStationStateSaveState loaded = MegaStationStateSaveState.FromJson(json);
        Assert.Equal(json, loaded.ToJson());
        MegaStationState restored = loaded.ToState(plan);
        Assert.Equal(state.KnownRoomIds.OrderBy(x => x), restored.KnownRoomIds.OrderBy(x => x));
        Assert.Equal(state.VisitedRoomIds.OrderBy(x => x), restored.VisitedRoomIds.OrderBy(x => x));
        Assert.Equal(state.DiscoveredSecretIds.OrderBy(x => x), restored.DiscoveredSecretIds.OrderBy(x => x));
        Assert.Equal(state.OpenedSecretIds.OrderBy(x => x), restored.OpenedSecretIds.OrderBy(x => x));
        Assert.Equal(state.CollectedRewardIds.OrderBy(x => x), restored.CollectedRewardIds.OrderBy(x => x));
        Assert.Equal(state.HeardRumorSecretIds.OrderBy(x => x), restored.HeardRumorSecretIds.OrderBy(x => x));
        Assert.True(restored.IsRewardCollected(1));
        Assert.False(restored.IsSecretOpened(0));
        Assert.NotNull(loaded.ToState(plan));
    }

    [Fact]
    public void SaveState_FromJsonRejectsBrokenData()
    {
        Assert.Throws<ArgumentNullException>(() => MegaStationStateSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => MegaStationStateSaveState.FromJson(" "));
        Assert.Throws<InvalidDataException>(() => MegaStationStateSaveState.FromJson("{bad json"));
        Assert.Throws<InvalidDataException>(() => MegaStationStateSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => MegaStationStateSaveState.FromJson("{\"SchemaVersion\":2}"));

        MegaStationStateSaveState validDto = MegaStationStateSaveState.FromState(MegaStationState.Create(Generate(17)));
        MegaStationStateSaveState wrongSchema = MegaStationStateSaveState.FromJson(validDto.ToJson());
        wrongSchema.SchemaVersion = 2;
        Assert.Throws<InvalidDataException>(() => MegaStationStateSaveState.FromJson(wrongSchema.ToJson()));

        MegaStationStateSaveState nullList = MegaStationStateSaveState.FromJson(validDto.ToJson());
        nullList.VisitedRoomIds = null;
        Assert.Throws<InvalidDataException>(() => MegaStationStateSaveState.FromJson(nullList.ToJson()));

        MegaStationStateSaveState negative = MegaStationStateSaveState.FromJson(validDto.ToJson());
        negative.KnownRoomIds = new List<int> { -1 };
        Assert.Throws<InvalidDataException>(() => MegaStationStateSaveState.FromJson(negative.ToJson()));
    }

    [Fact]
    public void SaveState_ToStateClampsUnknownDuplicatesAndNegatives()
    {
        MegaStationPlan plan = Generate(18);
        var dto = new MegaStationStateSaveState
        {
            WorldSeed = plan.WorldSeed,
            GalaxyIndex = plan.GalaxyIndex,
            SystemIndex = plan.SystemIndex,
            StationIndex = plan.StationIndex,
            StationSeed = plan.StationSeed,
            KnownRoomIds = new List<int> { 3, 3, 99999, 1 },
            VisitedRoomIds = new List<int> { 2, 500, 2 },
            DiscoveredSecretIds = new List<int> { 0, 999, 0 },
            OpenedSecretIds = new List<int> { 2000 },
            CollectedRewardIds = new List<int> { 1, 1 },
            HeardRumorSecretIds = new List<int> { 0 },
        };
        string json = dto.ToJson();
        MegaStationState restored = MegaStationStateSaveState.FromJson(json).ToState(plan);
        Assert.Equal(new[] { 1, 3 }, restored.KnownRoomIds);
        Assert.Equal(new[] { 2 }, restored.VisitedRoomIds);
        Assert.Equal(new[] { 0 }, restored.DiscoveredSecretIds);
        Assert.Empty(restored.OpenedSecretIds);
        Assert.Equal(new[] { 1 }, restored.CollectedRewardIds);
        Assert.Equal(new[] { 0 }, restored.HeardRumorSecretIds);
        Assert.Equal(plan.StationSeed, restored.StationSeed);

        var raw = new MegaStationStateSaveState
        {
            KnownRoomIds = new List<int> { -5, 0, 0 },
            VisitedRoomIds = new List<int> { -1, 9999 },
            DiscoveredSecretIds = new List<int> { -1 },
            OpenedSecretIds = new List<int>(),
            CollectedRewardIds = new List<int>(),
            HeardRumorSecretIds = new List<int> { 9999 },
        };
        MegaStationState rawState = raw.ToState(plan);
        Assert.Equal(new[] { 0 }, rawState.KnownRoomIds);
        Assert.Empty(rawState.VisitedRoomIds);
        Assert.Empty(rawState.DiscoveredSecretIds);
        Assert.Empty(rawState.HeardRumorSecretIds);
        Assert.Throws<ArgumentNullException>(() => MegaStationStateSaveState.FromState(null!));
        Assert.Throws<ArgumentNullException>(() => dto.ToState(null!));
    }

    // ---------------- Стриминг, бюджеты, кэш, производительность ----------------

    [Fact]
    public void Streaming_CoversEveryRoomExactlyOnceAndRespectsChunkSize()
    {
        for (int i = 0; i < 30; i++)
        {
            MegaStationPlan plan = Generate(i + 1100);
            MegaStationStreamingPlan streaming = plan.Streaming;
            var seen = new HashSet<int>();
            foreach (MegaStationStreamChunk chunk in streaming.Chunks)
            {
                Assert.InRange(chunk.RoomIds.Count, 1, streaming.ChunkSize);
                foreach (int roomId in chunk.RoomIds)
                {
                    Assert.True(seen.Add(roomId), $"Комната {roomId} повторяется в чанках.");
                    Assert.Equal(plan.Rooms[roomId].DeckIndex, chunk.DeckIndex);
                }

                bool hasSecret = chunk.RoomIds.Any(id => plan.Rooms[id].IsSecret);
                Assert.Equal(hasSecret, chunk.ContainsSecretRoom);
                Assert.True(chunk.EstimatedMeshUnits > 0);
                Assert.InRange(chunk.LodLevel, 0, 3);
            }

            Assert.Equal(plan.Rooms.Count, seen.Count);
        }
    }

    [Fact]
    public void Streaming_LowSpecBudgetsAreTightAndQualityScales()
    {
        var low = new MegaStationConfig { Quality = StationQualityProfile.LowSpec };
        var balanced = new MegaStationConfig { Quality = StationQualityProfile.Balanced };
        var high = new MegaStationConfig { Quality = StationQualityProfile.High };
        MegaStationPlan lowPlan = Generate(19, config: low);
        MegaStationPlan balancedPlan = Generate(19, config: balanced);
        MegaStationPlan highPlan = Generate(19, config: high);
        Assert.Equal(StationQualityProfile.LowSpec, lowPlan.Streaming.Quality);
        Assert.True(lowPlan.Streaming.ActiveRoomBudget <= 12);
        Assert.Equal(1, lowPlan.Streaming.ActiveDeckBudget);
        Assert.True(lowPlan.Streaming.MaxLoadedChunks <= 3);
        Assert.True(lowPlan.Streaming.ChunkSize <= 6);
        Assert.True(lowPlan.Streaming.Lod0RoomLimit <= 4);
        Assert.True(balancedPlan.Streaming.ActiveRoomBudget > lowPlan.Streaming.ActiveRoomBudget);
        Assert.True(highPlan.Streaming.ActiveRoomBudget > balancedPlan.Streaming.ActiveRoomBudget);
        Assert.True(highPlan.Streaming.MaxLoadedChunks > lowPlan.Streaming.MaxLoadedChunks);
        Assert.Equal(lowPlan.Rooms.Count, highPlan.Rooms.Count);
    }

    [Fact]
    public void Streaming_EntryChunkIsLodZeroAndFirst()
    {
        for (int i = 0; i < 12; i++)
        {
            MegaStationPlan plan = Generate(i + 1200);
            MegaStationStreamChunk first = plan.Streaming.Chunks[0];
            Assert.Equal(0, first.LodLevel);
            Assert.Equal(0, first.DeckIndex);
            Assert.Contains(plan.EntryRoomId, first.RoomIds.Concat(plan.Streaming.Chunks.Take(2).SelectMany(c => c.RoomIds)));
            Assert.Equal(0, plan.Streaming.Chunks[0].Index);
        }
    }

    [Fact]
    public void Cache_ReturnsSameInstanceAndEvictsOldEntries()
    {
        MegaStationPlanCache.Clear();
        try
        {
            MegaStationPlan first = MegaStationPlanCache.GetOrGenerate(BaseWorld, 0, 2, 1);
            MegaStationPlan second = MegaStationPlanCache.GetOrGenerate(BaseWorld, 0, 2, 1);
            Assert.Same(first, second);
            Assert.Equal(1, MegaStationPlanCache.Count);
            MegaStationPlan other = MegaStationPlanCache.GetOrGenerate(BaseWorld, 0, 3, 1);
            Assert.NotSame(first, other);
            for (int i = 0; i < MegaStationPlanCache.DefaultCapacity + 3; i++)
            {
                MegaStationPlanCache.GetOrGenerate(BaseWorld, 0, 100 + i, 0);
            }

            Assert.Equal(MegaStationPlanCache.DefaultCapacity, MegaStationPlanCache.Count);
            MegaStationPlan oldAgain = MegaStationPlanCache.GetOrGenerate(BaseWorld, 0, 2, 1);
            Assert.NotSame(first, oldAgain);
            MegaStationPlan cachedA = MegaStationPlanCache.GetOrGenerate(BaseWorld, 0, 200, 0);
            MegaStationPlan cachedB = MegaStationPlanCache.GetOrGenerate(BaseWorld, 0, 200, 0);
            Assert.Same(cachedA, cachedB);
            MegaStationPlanCache.Clear();
            Assert.Equal(0, MegaStationPlanCache.Count);
        }
        finally
        {
            MegaStationPlanCache.Clear();
        }
    }

    [Fact]
    public void Generate_PerformanceSmokeTest()
    {
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 45; i++)
        {
            MegaStationPlan plan = Generate(i + 1300, tier: i % 2 == 0 ? MegaStationTier.Megastructure : MegaStationTier.Grand);
            Assert.True(MegaStationValidator.Validate(plan).IsValid);
        }

        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(15), $"Генерация 45 крупных станций заняла {sw.Elapsed}.");
    }

    // ---------------- Названия, навигация, тексты ----------------

    [Fact]
    public void Fuzz_NamesCodesAndTextsAreWellFormed()
    {
        for (int i = 0; i < 30; i++)
        {
            MegaStationPlan plan = Generate(i + 1400);
            Assert.False(string.IsNullOrWhiteSpace(plan.Name));
            Assert.False(string.IsNullOrWhiteSpace(plan.RegistryCode));
            Assert.False(string.IsNullOrWhiteSpace(plan.Description));
            Assert.False(string.IsNullOrWhiteSpace(plan.StationTypeName));
            Assert.False(string.IsNullOrWhiteSpace(plan.ReligionName));
            Assert.All(plan.Decks, d =>
            {
                Assert.False(string.IsNullOrWhiteSpace(d.Code));
                Assert.False(string.IsNullOrWhiteSpace(d.Name));
                Assert.False(string.IsNullOrWhiteSpace(d.Description));
            });
            Assert.Equal(plan.Rooms.Count, plan.Rooms.Select(r => r.Code).Distinct(StringComparer.Ordinal).Count());
            foreach (StationRoom room in plan.Rooms)
            {
                Assert.Matches("^[A-T]-[0-9]{2}$", room.Code);
                Assert.False(string.IsNullOrWhiteSpace(room.Name));
                Assert.False(string.IsNullOrWhiteSpace(room.SignText));
                Assert.False(string.IsNullOrWhiteSpace(room.Description));
                Assert.False(string.IsNullOrWhiteSpace(room.IconKey));
                Assert.False(string.IsNullOrWhiteSpace(room.AmbientSoundId));
                Assert.Matches("^#[0-9A-F]{6}$", room.LightColorHex);
                Assert.NotEmpty(room.Slots);
            }

            Assert.NotEmpty(plan.Signs);
            Assert.NotEmpty(plan.Rumors);
            Assert.NotEmpty(plan.News);
        }
    }

    [Fact]
    public void Fuzz_NamesReligionsAndCulturesVaryAcrossSeeds()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var religions = new HashSet<string>(StringComparer.Ordinal);
        var cultures = new HashSet<SettlementCulture>();
        var factions = new HashSet<FactionType>();
        for (int i = 0; i < 50; i++)
        {
            MegaStationPlan plan = Generate(i + 1500);
            names.Add(plan.Name);
            religions.Add(plan.ReligionId);
            cultures.Add(plan.Culture);
            factions.Add(plan.Faction);
        }

        Assert.True(names.Count >= 35, $"Уникальных имён: {names.Count}");
        Assert.True(religions.Count >= 3, $"Религий: {religions.Count}");
        Assert.True(cultures.Count >= 4, $"Культур: {cultures.Count}");
        Assert.True(factions.Count >= 3, $"Фракций: {factions.Count}");
    }

    [Fact]
    public void Generate_SignsCoverMandatoryRoomsAndHaveDirections()
    {
        string[] directions = { "←", "→", "↑", "↓", "↕", "•" };
        for (int i = 0; i < 30; i++)
        {
            MegaStationPlan plan = Generate(i + 1600);
            foreach (StationRoom room in plan.Rooms)
            {
                if (!room.IsSecret && room.Service.HasValue && MegaStationCatalog.MandatoryServices.Contains(room.Service.Value))
                {
                    Assert.Contains(plan.Signs, s => s.RoomId == room.Id && s.DeckIndex == room.DeckIndex);
                }
            }

            foreach (StationSign sign in plan.Signs)
            {
                Assert.Contains(sign.Direction, directions);
                Assert.False(string.IsNullOrWhiteSpace(sign.Text));
            }

            foreach (StationRoom hub in plan.Rooms.Where(r => !r.IsSecret && r.Kind == MegaRoomKind.TransitHub))
            {
                Assert.Contains(plan.Signs, s => s.RoomId == hub.Id && s.Text.Contains("ЛИФТ", StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void Generate_RumorsReferenceEverySecretAndNewsAreValid()
    {
        for (int i = 0; i < 25; i++)
        {
            MegaStationPlan plan = Generate(i + 1700);
            for (int s = 0; s < plan.Secrets.Count; s++)
            {
                Assert.Contains(plan.Rumors, r => r.SecretId == s && !string.IsNullOrWhiteSpace(r.Text));
            }

            Assert.True(plan.Rumors.Count > plan.Secrets.Count);
            Assert.InRange(plan.News.Count, 2, 3);
            foreach (StationNewsItem item in plan.News)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Headline));
                Assert.False(string.IsNullOrWhiteSpace(item.Text));
                Assert.Contains(item.Tone, new[] { "neutral", "rumor", "warning" });
            }

            Assert.Contains(plan.Rumors, r => r.SecretId == -1);
        }
    }

    [Fact]
    public void Generate_TypeFlavorRoomsArePresent()
    {
        MegaStationPlan monastery = Generate(4, "order_monastery", MegaStationTier.Grand);
        Assert.Contains(monastery.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.Chapel);
        Assert.Contains(monastery.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.Shrine);
        Assert.Contains(monastery.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.MonasteryCell);
        Assert.Contains(monastery.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.Observatory);

        MegaStationPlan science = Generate(4, "science_observatory", MegaStationTier.Grand);
        Assert.Contains(science.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.ResearchLab);
        Assert.Contains(science.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.Archive);
        Assert.Contains(science.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.QuarantineBay);

        MegaStationPlan pirate = Generate(4, "free_pirate", MegaStationTier.Grand);
        Assert.Contains(pirate.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.SmugglerDen);

        MegaStationPlan resort = Generate(4, "resort_hotel", MegaStationTier.Grand);
        Assert.Contains(resort.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.VipLounge);
        Assert.Contains(resort.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.VipCabin);
        Assert.Contains(resort.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.HotelAtrium);

        MegaStationPlan industrial = Generate(4, "orbital_industrial", MegaStationTier.Grand);
        Assert.Contains(industrial.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.ReactorCore);
        Assert.Contains(industrial.Rooms, r => !r.IsSecret && r.Kind == MegaRoomKind.Refinery);
    }

    // ---------------- Маршруты и адаптер хаба ----------------

    [Fact]
    public void Plan_ComputeRouteFindsMandatoryRoomsAndRespectsSecrets()
    {
        MegaStationPlan plan = Generate(20);
        Assert.Equal(new[] { plan.EntryRoomId }, plan.ComputeRoute(plan.EntryRoomId, plan.EntryRoomId));
        foreach (StationServiceKind service in MegaStationCatalog.MandatoryServices)
        {
            foreach (int roomId in plan.GetServiceRooms(service))
            {
                List<int> route = plan.ComputeRoute(plan.EntryRoomId, roomId);
                Assert.NotEmpty(route);
                Assert.Equal(plan.EntryRoomId, route[0]);
                Assert.Equal(roomId, route[^1]);
                var forward = plan.ComputeRoute(plan.EntryRoomId, roomId);
                var backward = plan.ComputeRoute(roomId, plan.EntryRoomId);
                Assert.Equal(forward.Count, backward.Count);
            }
        }

        Assert.Empty(plan.ComputeRoute(-1, plan.EntryRoomId));
        Assert.Empty(plan.ComputeRoute(plan.EntryRoomId, 99999));

        StationRoom? hidden = plan.Rooms.FirstOrDefault(r => r.IsSecret);
        if (hidden is not null)
        {
            Assert.Empty(plan.ComputeRoute(plan.EntryRoomId, hidden.Id, allowSecrets: false));
            Assert.NotEmpty(plan.ComputeRoute(plan.EntryRoomId, hidden.Id, allowSecrets: true));
        }
    }

    [Fact]
    public void HubAdapter_MapsZonesAnchorsAndSecretStatus()
    {
        MegaStationPlan plan = Generate(21);
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        Assert.True(hub.CanOpenCurrentHub);
        Assert.True(hub.CentralHubRoomId >= 0);
        Assert.Equal(plan.Name, hub.StationName);
        Assert.Equal(plan.StationSeed, hub.StationSeed);
        Assert.Equal(plan.Rooms.Count, hub.Rooms.Count);
        Assert.Equal(hub.MappedRoomCount + hub.AnchorRoomCount + hub.SecretRoomCount, hub.Rooms.Count);
        Assert.Equal(plan.SecretRoomCount, hub.SecretRoomCount);
        var zones = hub.Rooms.Where(m => m.Status == MegaHubMappingStatus.Mapped).Select(m => m.HubZoneId).ToList();
        Assert.Contains("concourse", zones);
        Assert.Contains("gate_hall", zones);
        Assert.Contains("mission_office", zones);
        Assert.Contains("bar", zones);
        Assert.Contains("crew_quarters", zones);
        Assert.Equal(zones.Count, zones.Distinct(StringComparer.Ordinal).Count());
        Assert.All(hub.Rooms.Where(m => m.Status == MegaHubMappingStatus.Secret), m => Assert.Equal(string.Empty, m.HubZoneId));
        Assert.All(hub.Rooms.Where(m => m.Status == MegaHubMappingStatus.Anchor), m => Assert.Equal(string.Empty, m.HubZoneId));
        Assert.NotEmpty(hub.Anchors);
        Assert.Contains(hub.Anchors, a => a.HubInteractableId == "boarding_gate" && a.IsKnownInCurrentHub);
        Assert.Contains(hub.Anchors, a => a.HubInteractableId == "mission_terminal" && a.IsKnownInCurrentHub);
        Assert.Contains(hub.Anchors, a => a.HubInteractableId == "npc:clerk" && a.IsKnownInCurrentHub);
        Assert.Contains(hub.Anchors, a => a.HubInteractableId == "refuel_kiosk" && a.IsKnownInCurrentHub);
    }

    [Fact]
    public void HubAdapter_AllAnchorIdsAreKnownAndDeterministic()
    {
        MegaStationPlan plan = Generate(22, tier: MegaStationTier.Grand);
        MegaStationHubPlan a = MegaStationHubAdapter.Build(plan);
        MegaStationHubPlan b = MegaStationHubAdapter.Build(plan);
        Assert.Equal(a.Anchors.Count, b.Anchors.Count);
        Assert.Equal(a.MappedRoomCount, b.MappedRoomCount);
        Assert.All(a.Anchors, anchor =>
        {
            Assert.Contains(anchor.HubInteractableId, MegaStationCatalog.KnownHubInteractableIds);
            Assert.InRange(anchor.RoomId, 0, plan.Rooms.Count - 1);
            Assert.InRange(anchor.SlotIndex, 0, plan.Rooms[anchor.RoomId].Slots.Count - 1);
        });
        Assert.True(a.KnownHubSlotCount > 0);
        Assert.True(a.KnownHubSlotCount <= a.Anchors.Count);
        for (int i = 0; i < a.Anchors.Count; i++)
        {
            Assert.Equal(a.Anchors[i].HubInteractableId, b.Anchors[i].HubInteractableId);
            Assert.Equal(a.Anchors[i].RoomId, b.Anchors[i].RoomId);
            Assert.Equal(a.Anchors[i].IsKnownInCurrentHub, b.Anchors[i].IsKnownInCurrentHub);
        }

        Assert.Throws<ArgumentNullException>(() => MegaStationHubAdapter.Build(null!));
    }

    [Fact]
    public void HubAdapter_SecretRoomsAreMappedToSecretStatus()
    {
        MegaStationPlan plan = Generate(23, tier: MegaStationTier.Grand);
        MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
        foreach (StationRoom room in plan.Rooms)
        {
            MegaHubRoomMapping mapping = hub.Rooms[room.Id];
            if (room.IsSecret)
            {
                Assert.Equal(MegaHubMappingStatus.Secret, mapping.Status);
            }
            else
            {
                Assert.NotEqual(MegaHubMappingStatus.Secret, mapping.Status);
                Assert.Equal(room.Code, mapping.Code);
            }
        }
    }

    // ---------------- Бесшовный мир (Seamless World) ----------------

    [Fact]
    public void Seamless_BindingAnchorsAreDeterministicAndUnique()
    {
        MegaStationPlan plan = Generate(30, tier: MegaStationTier.Grand);
        MegaStationSeamlessBinding a = MegaStationSeamlessBinding.Create(plan);
        MegaStationSeamlessBinding b = MegaStationSeamlessBinding.Create(plan);
        Assert.False(a.StationAnchorId.IsNone);
        Assert.Equal(a.StationAnchorId, b.StationAnchorId);
        Assert.Equal(a.InteriorRootAnchorId, b.InteriorRootAnchorId);
        Assert.Equal(a.DockAnchorId, b.DockAnchorId);
        Assert.NotEqual(a.StationAnchorId, a.InteriorRootAnchorId);
        Assert.NotEqual(a.StationAnchorId, a.DockAnchorId);
        Assert.Equal(plan.Rooms.Count, a.RoomAnchors.Count);
        Assert.Equal(plan.Decks.Count, a.DeckAnchors.Count);
        Assert.Equal(plan.Streaming.Chunks.Count, a.ChunkAnchors.Count);
        Assert.Equal(2 + 1 + plan.Decks.Count + plan.Rooms.Count + plan.Streaming.Chunks.Count, a.Anchors.Count);
        Assert.Equal(a.Anchors.Count, a.Anchors.Select(x => x.AnchorId).Distinct().Count());
        Assert.Equal(plan.Connections.Count, a.Links.Count);
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            Assert.Equal(a.RoomAnchorId(i), b.RoomAnchorId(i));
            int chunk = a.ChunkIndexForRoom(i);
            Assert.InRange(chunk, 0, plan.Streaming.Chunks.Count - 1);
            Assert.Contains(i, plan.Streaming.Chunks[chunk].RoomIds);
            Assert.Equal(a.ChunkAnchorId(chunk), b.ChunkAnchorId(chunk));
        }

        MegaStationPlan otherPlan = Generate(31, tier: MegaStationTier.Grand);
        MegaStationSeamlessBinding other = MegaStationSeamlessBinding.Create(otherPlan);
        Assert.NotEqual(a.StationAnchorId, other.StationAnchorId);
        Assert.Throws<ArgumentNullException>(() => MegaStationSeamlessBinding.Create(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => a.RoomAnchorId(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => a.DeckAnchorId(plan.Decks.Count));
        Assert.Throws<ArgumentOutOfRangeException>(() => a.ChunkAnchorId(plan.Streaming.Chunks.Count));
    }

    [Fact]
    public void Seamless_RegisterInGraphBuildsStationHierarchyAndMeterTransforms()
    {
        MegaStationPlan plan = Generate(32, tier: MegaStationTier.Standard);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        var graph = new WorldAnchorGraph();
        int added = binding.RegisterAnchors(graph);
        Assert.Equal(binding.Anchors.Count, added);
        Assert.Equal(added, graph.AnchorCount - 1);

        WorldAnchorInfo stationInfo = graph.GetAnchor(binding.StationAnchorId);
        Assert.Equal(AnchorKind.Station, stationInfo.Kind);
        Assert.Equal(graph.SystemRootId, stationInfo.ParentId);

        StationRoom entry = plan.Rooms[plan.EntryRoomId];
        WorldAnchorInfo roomInfo = graph.GetAnchor(binding.RoomAnchorId(entry.Id));
        Assert.Equal(AnchorKind.InteriorRoom, roomInfo.Kind);
        Assert.Equal(binding.StationAnchorId, roomInfo.ParentId);
        Assert.NotEqual(binding.DockAnchorId, binding.RoomAnchorId(entry.Id));
        Assert.Equal(binding.RoomLocalTransform(entry).PositionAu, binding.RoomLocalTransform(entry.Id).PositionAu);
        Assert.Equal(AnchorKind.InteriorRoom, graph.GetAnchor(binding.DeckAnchorId(2)).Kind);
        Assert.Equal(MegaStationSeamlessRole.Deck, binding.DeckAnchors[2].Role);
        double deckY = binding.DeckLocalTransform(plan.Decks[2]).PositionMeters.Y;
        Assert.Equal(plan.Decks[2].Index * MegaStationSeamlessBinding.DeckHeightMeters, deckY, 9);

        WorldTransform systemRoom = graph.ResolveSystemTransform(binding.RoomAnchorId(entry.Id), 0.0);
        AssertClose(binding.RoomLocalTransform(entry).PositionAu.X, systemRoom.PositionAu.X);
        AssertClose(binding.RoomLocalTransform(entry).PositionAu.Y, systemRoom.PositionAu.Y);
        AssertClose(binding.RoomLocalTransform(entry).PositionAu.Z, systemRoom.PositionAu.Z);

        Assert.Equal(0, binding.RegisterAnchors(graph));

        // Станция как ребёнок планеты и с локальным трансформом в км.
        var planetGraph = new WorldAnchorGraph();
        WorldAnchorId planetId = WorldAnchorId.FromStableKey("test:planet:0");
        planetGraph.AddAnchor(planetId, AnchorKind.Planet, planetGraph.SystemRootId, WorldTransform.FromKilometers(new Vector3D(1.0, 0.0, 0.0)));
        WorldTransform stationLocal = WorldTransform.FromKilometers(new Vector3D(0.0, 0.01, 0.0));
        int planetAdded = binding.RegisterAnchors(planetGraph, planetId, stationLocal);
        Assert.Equal(binding.Anchors.Count, planetAdded);
        WorldAnchorInfo stationUnderPlanet = planetGraph.GetAnchor(binding.StationAnchorId);
        Assert.Equal(planetId, stationUnderPlanet.ParentId);
        WorldTransform resolved = planetGraph.ResolveSystemTransform(binding.RoomAnchorId(entry.Id), 0.0);
        AssertClose(SeamlessUnits.KilometersToAu(1.0) + binding.RoomLocalTransform(entry).PositionAu.X, resolved.PositionAu.X, 1e-17);
        AssertClose(SeamlessUnits.KilometersToAu(0.01) + binding.RoomLocalTransform(entry).PositionAu.Y, resolved.PositionAu.Y, 1e-17);

        Assert.Equal(SeamlessFloatingOrigin.InteriorCellSizeAu, SeamlessUnits.MetersToAu(MegaStationSeamlessBinding.CellSizeMeters));
    }

    [Fact]
    public void Seamless_LinksMirrorConnectionsAndChunkGeometryIsConsistent()
    {
        MegaStationPlan plan = Generate(33, tier: MegaStationTier.Grand);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        Assert.Equal(plan.Connections.Count, binding.Links.Count);
        for (int i = 0; i < plan.Connections.Count; i++)
        {
            StationConnection c = plan.Connections[i];
            MegaStationSeamlessLink link = binding.Links[i];
            Assert.Equal(c.Id, link.ConnectionId);
            Assert.Equal(binding.RoomAnchorId(c.RoomAId), link.RoomAAnchorId);
            Assert.Equal(binding.RoomAnchorId(c.RoomBId), link.RoomBAnchorId);
            Assert.Equal(c.Kind, link.Kind);
            Assert.Equal(c.IsVertical, link.IsVertical);
            Assert.Equal(c.IsSecret, link.IsSecret);
        }

        for (int c = 0; c < plan.Streaming.Chunks.Count; c++)
        {
            MegaStationStreamChunk chunk = plan.Streaming.Chunks[c];
            WorldTransform local = binding.ChunkLocalTransform(c);
            Assert.True(local.IsFinite);
            Assert.True(binding.ChunkRadiusAu(c) > 0.0);
            Assert.True(double.IsFinite(binding.ChunkRadiusAu(c)));
            double expectedDeckY = chunk.DeckIndex * MegaStationSeamlessBinding.DeckHeightMeters;
            Assert.InRange(local.PositionMeters.Y, expectedDeckY - 0.0001, expectedDeckY + 0.0001);
        }

        for (int i = 0; i < binding.RoomAnchors.Count; i++)
        {
            MegaStationSeamlessAnchor anchor = binding.RoomAnchors[i];
            Assert.Equal(AnchorKind.InteriorRoom, anchor.Kind);
            Assert.Equal(MegaStationSeamlessRole.Room, anchor.Role);
            Assert.Equal(SeamlessLodClass.Interior, anchor.LodClass);
            Assert.True(anchor.RadiusAu > 0.0);
            Assert.StartsWith("megastation:", anchor.StableKey, StringComparison.Ordinal);
        }

        for (int i = 0; i < binding.ChunkTargets.Count; i++)
        {
            SeamlessStreamTarget target = binding.ChunkTargets[i];
            Assert.Equal(binding.ChunkAnchorId(i), target.AnchorId);
            Assert.Equal(SeamlessLodClass.Interior, target.LodClass);
            Assert.Equal(plan.Streaming.Chunks[i].RoomIds.Count, target.ChunkCount);
            Assert.True(target.RadiusAu > 0.0);
            Assert.InRange(target.Importance, 0.0, 1.0);
            Assert.True(target.Triangles > 0);
            Assert.True(target.MemoryBytes > 0);
        }

        SeamlessStreamTarget exterior = binding.CreateExteriorTarget();
        Assert.Equal(binding.StationAnchorId, exterior.AnchorId);
        Assert.Equal(SeamlessLodClass.Station, exterior.LodClass);
        Assert.True(exterior.RadiusAu > 0.0 && double.IsFinite(exterior.RadiusAu));
        SeamlessLodDecision nearDecision = SeamlessLodPolicy.Default.Evaluate(
            SeamlessLodClass.Station,
            SeamlessUnits.MetersToAu(500.0),
            exterior.RadiusAu);
        Assert.True(nearDecision.Visible);
        Assert.True(nearDecision.Detail > 0.0);
    }

    [Fact]
    public void Seamless_BudgetsAreClampedAndScaleWithQuality()
    {
        SeamlessStreamingBudget low = MegaStationSeamlessBinding.CreateBudget(StationQualityProfile.LowSpec);
        SeamlessStreamingBudget balanced = MegaStationSeamlessBinding.CreateBudget(StationQualityProfile.Balanced);
        SeamlessStreamingBudget high = MegaStationSeamlessBinding.CreateBudget(StationQualityProfile.High);
        Assert.Equal(low, low.Clamped());
        Assert.Equal(balanced, balanced.Clamped());
        Assert.Equal(high, high.Clamped());
        Assert.True(low.MaxObjectsPerFrame < balanced.MaxObjectsPerFrame);
        Assert.True(balanced.MaxObjectsPerFrame < high.MaxObjectsPerFrame);
        Assert.True(low.MaxCachedObjects < balanced.MaxCachedObjects);
        Assert.True(balanced.MaxCachedObjects < high.MaxCachedObjects);
        Assert.True(low.MaxCachedChunks < balanced.MaxCachedChunks);
        Assert.True(low.MaxCachedMemoryBytes <= SeamlessStreamingBudget.MaxCachedMemoryBytesCap);
        Assert.True(low.MaxMemoryBytesPerFrame <= SeamlessStreamingBudget.MaxMemoryBytesPerFrameCap);
        Assert.True(low.LodDetailScale <= 1.0);
        Assert.Equal(SeamlessQualityLevel.LowSpec, MegaStationSeamlessBinding.ToSeamlessQualityLevel(StationQualityProfile.LowSpec));
        Assert.Equal(SeamlessQualityLevel.Medium, MegaStationSeamlessBinding.ToSeamlessQualityLevel(StationQualityProfile.Balanced));
        Assert.Equal(SeamlessQualityLevel.High, MegaStationSeamlessBinding.ToSeamlessQualityLevel(StationQualityProfile.High));
        Assert.Throws<ArgumentOutOfRangeException>(() => MegaStationSeamlessBinding.CreateBudget((StationQualityProfile)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MegaStationSeamlessBinding.ToSeamlessQualityLevel((StationQualityProfile)99));
    }

    [Fact]
    public void Seamless_StreamingPlannerDrainsChunkTargetsWithinLowSpecBudget()
    {
        var lowConfig = new MegaStationConfig { Quality = StationQualityProfile.LowSpec };
        MegaStationPlan plan = Generate(34, tier: MegaStationTier.Standard, config: lowConfig);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        var graph = new WorldAnchorGraph();
        binding.RegisterAnchors(graph);
        WorldAnchorId cameraId = WorldAnchorId.FromStableKey("test:player:camera");
        graph.AddAnchor(cameraId, AnchorKind.Player, binding.StationAnchorId, binding.RoomLocalTransform(plan.EntryRoomId));

        var planner = new SeamlessStreamingPlanner(graph);
        int registered = binding.RegisterStreamTargets(planner, includeExterior: true);
        Assert.Equal(plan.Streaming.Chunks.Count + 1, registered);
        SeamlessStreamingBudget budget = MegaStationSeamlessBinding.CreateBudget(StationQualityProfile.LowSpec);

        bool generatedAny = false;
        for (int frame = 0; frame < 24; frame++)
        {
            SeamlessFramePlan framePlan = planner.PlanFrame(cameraId, 10.0, budget);
            Assert.InRange(framePlan.UsedObjects, 0, budget.MaxObjectsPerFrame);
            Assert.InRange(framePlan.UsedChunks, 0, budget.MaxChunksPerFrame);
            Assert.InRange(framePlan.UsedTriangles, 0, budget.MaxTrianglesPerFrame);
            Assert.InRange(framePlan.UsedMemoryBytes, 0, budget.MaxMemoryBytesPerFrame);
            Assert.True(planner.ResidentCount <= budget.MaxCachedObjects, $"Резидентов {planner.ResidentCount} > {budget.MaxCachedObjects}.");
            Assert.True(planner.PendingCount >= 0);
            if (framePlan.ToGenerate.Count > 0)
            {
                generatedAny = true;
            }
        }

        Assert.True(generatedAny, "Планировщик не сгенерировал ни одного чанка станции.");
        Assert.Contains(planner.ResidentEntries, e => e.AnchorId == binding.StationAnchorId
            || binding.ChunkTargets.Any(t => t.AnchorId == e.AnchorId));
        Assert.True(planner.CacheHits + planner.CacheMisses > 0);
    }

    [Fact]
    public void Seamless_AnchorKeysAndBudgetsAreCultureIndependent()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            MegaStationPlan plan = Generate(35, tier: MegaStationTier.Grand);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            MegaStationSeamlessBinding ru = MegaStationSeamlessBinding.Create(plan);
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            MegaStationSeamlessBinding en = MegaStationSeamlessBinding.Create(plan);
            Assert.Equal(ru.StationAnchorId, en.StationAnchorId);
            Assert.Equal(ru.Anchors.Select(a => a.StableKey), en.Anchors.Select(a => a.StableKey));
            Assert.Equal(ru.Anchors.Select(a => a.AnchorId), en.Anchors.Select(a => a.AnchorId));
            Assert.Equal(ru.ChunkTargets.Select(t => t.Triangles), en.ChunkTargets.Select(t => t.Triangles));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static void AssertClose(double expected, double actual, double tolerance = 1e-17)
    {
        Assert.InRange(actual, expected - tolerance, expected + tolerance);
    }

    // ---------------- Стартовая/текущая станция: крупный процедурный план ----------------

    private static MegaStationPlan StartingPlan(
        ulong worldSeed,
        int systemIndex,
        int stationIndex = 0,
        MegaStationConfig? config = null)
        => StationMegaIntegration.ResolveStartingPlan(worldSeed, systemIndex, stationIndex, config);

    [Fact]
    public void StartingStation_IsAlwaysLargeGrandOrMegastructure_AndValid()
    {
        for (int i = 0; i < 48; i++)
        {
            ulong world = BaseWorld + ((ulong)i * 7919UL);
            int system = (i * 13) % MegaStationGenerator.MaxSystemIndexExclusive;
            MegaStationPlan plan = StartingPlan(world, system);
            Assert.True(plan.Tier >= MegaStationTier.Grand, $"Сид {i}: тир {plan.Tier} меньше Grand.");
            Assert.Contains(plan.Tier, new[] { MegaStationTier.Grand, MegaStationTier.Megastructure });
            Assert.Equal(StationMegaIntegration.SelectTier(world, 0, system), plan.Tier);
            Assert.True(plan.PublicRoomCount >= 140, $"{plan.Tier}: обычных комнат {plan.PublicRoomCount} < 140");
            Assert.True(plan.Decks.Count >= 11, $"{plan.Tier}: палуб {plan.Decks.Count} < 11");
            if (plan.Tier == MegaStationTier.Megastructure)
            {
                Assert.True(plan.PublicRoomCount >= 250, $"{plan.Tier}: обычных комнат {plan.PublicRoomCount} < 250");
                Assert.True(plan.Decks.Count >= 16, $"{plan.Tier}: палуб {plan.Decks.Count} < 16");
            }

            int allowedSecretDeck = plan.Decks.Any(d => d.IsSecret) ? 1 : 0;
            int maxDecks = plan.Tier == MegaStationTier.Megastructure ? 20 : 15;
            Assert.InRange(
                plan.Decks.Count,
                plan.Tier == MegaStationTier.Megastructure ? 16 : 11,
                Math.Min(MegaStationConfig.MaxDecksSupported, maxDecks + allowedSecretDeck));
            Assert.True(plan.Rooms.Count <= MegaStationConfig.MaxRoomsSupported);
            Assert.True(plan.Population > 0);
            Assert.False(string.IsNullOrWhiteSpace(plan.Name));
            Assert.True(MegaStationValidator.Validate(plan).IsValid);
        }
    }

    [Fact]
    public void StartingStation_TierSelectionIsDeterministic_AndCoversBothLargeTiers()
    {
        var seen = new HashSet<MegaStationTier>();
        for (int i = 0; i < 80; i++)
        {
            ulong world = BaseWorld + ((ulong)i * 7919UL);
            int system = (i * 17) % MegaStationGenerator.MaxSystemIndexExclusive;
            MegaStationTier first = StationMegaIntegration.SelectTier(world, 0, system, 0);
            MegaStationTier second = StationMegaIntegration.SelectTier(world, 0, system, 0);
            Assert.Equal(first, second);
            Assert.True(first is MegaStationTier.Grand or MegaStationTier.Megastructure);
            Assert.Equal(first, StartingPlan(world, system).Tier);
            seen.Add(first);
        }

        Assert.Contains(MegaStationTier.Grand, seen);
        Assert.Contains(MegaStationTier.Megastructure, seen);

        // Закреплённый вектор: тир выводится из изолированного потока StartingTierPurpose.
        ulong root = MegaStationSeeds.Root(BaseWorld);
        ulong key = MegaStationSeeds.PackLocation(0, 0);
        ulong hash = MegaStationSeeds.For(root, MegaStationDomain.Layout, key, StationMegaIntegration.StartingTierPurpose, 0);
        MegaStationTier expected = new DeterministicRandom(hash).NextInt(100) < StationMegaIntegration.MegastructureChancePercent
            ? MegaStationTier.Megastructure
            : MegaStationTier.Grand;
        Assert.Equal(expected, StationMegaIntegration.SelectTier(BaseWorld, 0, 0, 0));
        Assert.Equal(expected, StationMegaIntegration.CreateStartingRequest(BaseWorld, 0).Tier);
    }

    [Fact]
    public void StartingStation_SameSeedAndLocation_AreIdentical_AndDifferAcrossSeeds()
    {
        const ulong world = BaseWorld + 12345UL;
        const int system = 137;
        MegaStationPlan a = StartingPlan(world, system);
        MegaStationPlan b = StartingPlan(world, system);
        Assert.Same(a, b);
        Assert.Equal(Fingerprint(a), Fingerprint(b));

        // Кэш — только оптимизация: прямая генерация по тому же запросу даёт тот же план.
        MegaStationRequest request = StationMegaIntegration.CreateStartingRequest(world, system);
        MegaStationPlan direct = MegaStationGenerator.Generate(request);
        Assert.Equal(Fingerprint(a), Fingerprint(direct));

        MegaStationPlan otherWorld = StartingPlan(world + 1UL, system);
        MegaStationPlan otherSystem = StartingPlan(world, system + 1);
        Assert.NotEqual(a.StationSeed, otherWorld.StationSeed);
        Assert.NotEqual(a.StationSeed, otherSystem.StationSeed);
        Assert.NotEqual(Fingerprint(a), Fingerprint(otherWorld));
        Assert.NotEqual(Fingerprint(a), Fingerprint(otherSystem));
    }

    [Fact]
    public void StartingStation_ContainsMandatoryServicesAnchorsAndSummary()
    {
        foreach (string? type in new[] { null, "coriolis_trade", "asteroid_mining", "order_monastery", "naval_police", "free_pirate", "hydroponic_agri" })
        {
            ulong world = BaseWorld + (type is null ? 0UL : (ulong)(type.Length * 7919));
            int system = type is null ? 0 : type.Length * 13 % MegaStationGenerator.MaxSystemIndexExclusive;
            MegaStationConfig? config = type is null ? null : new MegaStationConfig { MinRooms = 30, MaxRooms = 260 };
            MegaStationRequest request = StationMegaIntegration.CreateStartingRequest(world, system, 0, config);
            request = new MegaStationRequest
            {
                WorldSeed = request.WorldSeed,
                GalaxyIndex = request.GalaxyIndex,
                SystemIndex = request.SystemIndex,
                StationIndex = request.StationIndex,
                StationTypeId = type,
                Tier = request.Tier,
                Config = request.Config,
            };
            MegaStationPlan plan = MegaStationGenerator.Generate(request);
            Assert.True(plan.Tier >= MegaStationTier.Grand);
            Assert.Equal(StationMegaIntegration.TierTitle(plan.Tier), StationMegaIntegration.BuildSummary(plan).TierTitle);

            foreach (StationServiceKind service in MegaStationCatalog.MandatoryServices)
            {
                Assert.True(plan.HasService(service), $"{type ?? "seed"}: нет обязательной службы {service}.");
                List<int> serviceRooms = plan.GetServiceRooms(service);
                Assert.NotEmpty(serviceRooms);
                Assert.NotEmpty(plan.ComputeRoute(plan.EntryRoomId, serviceRooms[0]));
            }

            MegaStationHubPlan hub = MegaStationHubAdapter.Build(plan);
            Assert.True(hub.CanOpenCurrentHub);
            Assert.InRange(hub.CentralHubRoomId, 0, plan.Rooms.Count - 1);
            Assert.True(hub.MappedRoomCount >= 5);
            Assert.True(hub.AnchorRoomCount > 0);
            Assert.True(hub.KnownHubSlotCount > 0);
            Assert.Contains(hub.Anchors, a => a.HubInteractableId == "mission_terminal" && a.IsKnownInCurrentHub);
            Assert.Contains(hub.Anchors, a => a.HubInteractableId == "boarding_gate" && a.IsKnownInCurrentHub);
            Assert.Contains(hub.Anchors, a => a.HubInteractableId == "npc:clerk" && a.IsKnownInCurrentHub);
            Assert.Contains(hub.Anchors, a => a.HubInteractableId == "refuel_kiosk" && a.IsKnownInCurrentHub);
            foreach (MegaHubAnchor anchor in hub.Anchors)
            {
                Assert.InRange(anchor.RoomId, 0, plan.Rooms.Count - 1);
                Assert.InRange(anchor.SlotIndex, 0, plan.Rooms[anchor.RoomId].Slots.Count - 1);
                Assert.False(string.IsNullOrWhiteSpace(anchor.HubInteractableId));
            }

            foreach (StationRoom room in plan.Rooms)
            {
                if (room.IsHubAnchor)
                {
                    Assert.False(string.IsNullOrEmpty(room.HubRoomId));
                    Assert.False(room.IsSecret);
                }
            }

            StationMegaSummary summary = StationMegaIntegration.BuildSummary(plan, hub);
            Assert.Equal(plan.Name, summary.Name);
            Assert.Equal(plan.RegistryCode, summary.RegistryCode);
            Assert.Equal(plan.StationTypeId, summary.StationTypeId);
            Assert.Equal(plan.Tier, summary.Tier);
            Assert.Equal(plan.WorldSeed, summary.WorldSeed);
            Assert.Equal(plan.StationSeed, summary.StationSeed);
            Assert.Equal(plan.Population, summary.Population);
            Assert.Equal(plan.Decks.Count, summary.DeckCount);
            Assert.Equal(plan.Rooms.Count, summary.RoomCount);
            Assert.Equal(plan.PublicRoomCount, summary.PublicRoomCount);
            Assert.Equal(plan.SecretRoomCount, summary.HiddenRoomCount);
            Assert.Equal(plan.Secrets.Count, summary.SecretCount);
            Assert.True(summary.ServiceCount >= MegaStationCatalog.MandatoryServices.Count);
            Assert.Equal(MegaStationCatalog.MandatoryServices.Count, summary.MandatoryServiceCount);
            Assert.Equal(plan.EntryRoomId, summary.EntryRoomId);
            Assert.False(string.IsNullOrWhiteSpace(summary.EntryRoomCode));
            Assert.False(string.IsNullOrWhiteSpace(summary.EntryRoomName));
            Assert.Equal(hub.MappedRoomCount, summary.MappedRoomCount);
            Assert.Equal(hub.AnchorRoomCount, summary.AnchorRoomCount);
            Assert.Equal(hub.Anchors.Count, summary.AnchorSlotCount);
            Assert.Equal(hub.KnownHubSlotCount, summary.KnownAnchorSlotCount);
            Assert.True(summary.CanOpenCurrentHub);
            Assert.True(summary.ChunkCount > 0);
            Assert.Equal(plan.Streaming.Chunks.Count, summary.ChunkCount);
            Assert.Equal(plan.Streaming.ActiveRoomBudget, summary.ActiveRoomBudget);
            Assert.Equal(plan.Streaming.MaxLoadedChunks, summary.MaxLoadedChunks);
        }
    }

    [Fact]
    public void StartingStation_StreamingAndSeamlessAnchorsSupportLowSpec()
    {
        MegaStationConfig lowConfig = StationMegaIntegration.ConfigFor(lowSpec: true);
        Assert.Equal(StationQualityProfile.LowSpec, lowConfig.Quality);
        Assert.Equal(StationQualityProfile.Balanced, StationMegaIntegration.ConfigFor(lowSpec: false).Quality);
        MegaStationPlan plan = StartingPlan(BaseWorld + 4242UL, 77, 0, lowConfig);
        Assert.True(plan.Tier >= MegaStationTier.Grand);
        Assert.True(MegaStationValidator.Validate(plan).IsValid);
        Assert.Equal(StationQualityProfile.LowSpec, plan.Streaming.Quality);
        Assert.True(plan.Streaming.ActiveRoomBudget <= 12);
        Assert.Equal(1, plan.Streaming.ActiveDeckBudget);
        Assert.True(plan.Streaming.MaxLoadedChunks <= 3);
        Assert.True(plan.Streaming.ChunkSize <= 6);
        Assert.True(plan.Streaming.Lod0RoomLimit <= 4);

        var seen = new HashSet<int>();
        foreach (MegaStationStreamChunk chunk in plan.Streaming.Chunks)
        {
            Assert.InRange(chunk.RoomIds.Count, 1, plan.Streaming.ChunkSize);
            foreach (int roomId in chunk.RoomIds)
            {
                Assert.True(seen.Add(roomId));
                Assert.Equal(plan.Rooms[roomId].DeckIndex, chunk.DeckIndex);
            }
        }

        Assert.Equal(plan.Rooms.Count, seen.Count);
        StationMegaSummary summary = StationMegaIntegration.BuildSummary(plan);
        Assert.Equal(StationQualityProfile.LowSpec, summary.Quality);
        Assert.Equal(plan.Streaming.Chunks.Count, summary.ChunkCount);
        Assert.Equal(plan.Streaming.Lod0RoomLimit, summary.Lod0RoomLimit);

        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        Assert.Equal(plan.Rooms.Count, binding.RoomAnchors.Count);
        Assert.Equal(plan.Decks.Count, binding.DeckAnchors.Count);
        Assert.Equal(plan.Streaming.Chunks.Count, binding.ChunkAnchors.Count);
        var graph = new WorldAnchorGraph();
        Assert.Equal(binding.Anchors.Count, binding.RegisterAnchors(graph));
        var planner = new SeamlessStreamingPlanner(graph);
        Assert.Equal(plan.Streaming.Chunks.Count + 1, binding.RegisterStreamTargets(planner, includeExterior: true));
    }

    [Fact]
    public void StartingStation_CacheSeparatesOverrideRequests_AndReturnsSameInstance()
    {
        MegaStationPlanCache.Clear();
        try
        {
            ulong world = BaseWorld + 777UL;
            int system = 17;
            MegaStationPlan starting = StartingPlan(world, system);
            MegaStationPlan defaultPlan = MegaStationPlanCache.GetOrGenerate(world, 0, system, 0);
            Assert.NotSame(starting, defaultPlan);
            Assert.True(starting.Tier >= MegaStationTier.Grand);
            Assert.Equal(Fingerprint(MegaStationGenerator.Generate(world, 0, system, 0)), Fingerprint(defaultPlan));
            Assert.Same(starting, StartingPlan(world, system));

            MegaStationTier oppositeTier = starting.Tier == MegaStationTier.Grand
                ? MegaStationTier.Megastructure
                : MegaStationTier.Grand;
            MegaStationPlan opposite = MegaStationPlanCache.GetOrGenerate(new MegaStationRequest
            {
                WorldSeed = world,
                GalaxyIndex = 0,
                SystemIndex = system,
                StationIndex = 0,
                Tier = oppositeTier,
            });
            Assert.Equal(oppositeTier, opposite.Tier);
            Assert.NotSame(starting, opposite);

            MegaStationPlan byId = MegaStationPlanCache.GetOrGenerate(new MegaStationRequest
            {
                WorldSeed = world,
                GalaxyIndex = 0,
                SystemIndex = system,
                StationIndex = 0,
                Tier = starting.Tier,
                StationId = "start-dock",
            });
            Assert.NotSame(starting, byId);
            Assert.InRange(MegaStationPlanCache.Count, 2, MegaStationPlanCache.DefaultCapacity);
        }
        finally
        {
            MegaStationPlanCache.Clear();
        }
    }

    [Fact]
    public void StartingStation_StateJsonRoundTrip_IsStable()
    {
        MegaStationPlan plan = StartingPlan(BaseWorld + 9001UL, 5);
        MegaStationState state = MegaStationState.Create(plan);
        state.MarkRoomVisited(plan.Rooms[^1].Id);
        state.DiscoverSecret(0);
        state.HearRumor(plan.Secrets.Count - 1);
        state.CollectReward(plan.Secrets.Count - 1);
        MegaStationStateSaveState dto = MegaStationStateSaveState.FromState(state);
        string json = dto.ToJson();
        Assert.Equal(json, dto.ToJson());
        Assert.Contains("\"SchemaVersion\":1", json);
        MegaStationStateSaveState loaded = MegaStationStateSaveState.FromJson(json);
        Assert.Equal(json, loaded.ToJson());
        MegaStationState restored = loaded.ToState(plan);
        Assert.Equal(Fingerprint(plan), Fingerprint(StationMegaIntegration.ResolveStartingPlan(plan.WorldSeed, plan.SystemIndex)));
        Assert.Equal(plan.StationSeed, restored.StationSeed);
        Assert.True(restored.IsRoomVisited(plan.Rooms[^1].Id));
        Assert.True(restored.IsSecretDiscovered(0));
        Assert.True(restored.IsRewardCollected(plan.Secrets.Count - 1));
        Assert.True(restored.IsRumorHeard(plan.Secrets.Count - 1));
    }

    [Fact]
    public void StartingStation_InvalidInputsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StationMegaIntegration.SelectTier(BaseWorld, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StationMegaIntegration.SelectTier(BaseWorld, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => StationMegaIntegration.SelectTier(BaseWorld, 0, MegaStationGenerator.MaxSystemIndexExclusive));
        Assert.Throws<ArgumentOutOfRangeException>(() => StationMegaIntegration.SelectTier(BaseWorld, 0, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => StationMegaIntegration.SelectTier(BaseWorld, 0, 0, MegaStationGenerator.MaxStationIndexExclusive));
        Assert.Throws<ArgumentOutOfRangeException>(() => StationMegaIntegration.CreateStartingRequest(BaseWorld, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => StationMegaIntegration.ResolveStartingPlan(BaseWorld, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MegaStationPlanCache.GetOrGenerate(new MegaStationRequest { WorldSeed = BaseWorld, SystemIndex = -1 }));
        Assert.Throws<ArgumentNullException>(() => MegaStationPlanCache.GetOrGenerate((MegaStationRequest)null!));
        Assert.Throws<ArgumentNullException>(() => StationMegaIntegration.BuildSummary(null!));
        Assert.Throws<ArgumentNullException>(() => StationMegaIntegration.BuildSummary(StartingPlan(BaseWorld, 0), null!));
    }

    // ---------------- Запрещённые API ----------------

    [Fact]
    public void CoreMegaSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string megaDir = Path.Combine(root!, "src", "Core", "Station", "Mega");
        string[] files = Directory.GetFiles(megaDir, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTime.Today",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Environment.TickCount",
            "Stopwatch",
            "CurrentCulture",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
