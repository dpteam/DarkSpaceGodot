using System;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkSpace.Core.Romance;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-схемы романтики, клампов, ремонта и запрещённых API.</summary>
public sealed class RomanceSaveStateTests
{
    private static RomanceSaveState Populated()
    {
        var state = new RomanceSaveState
        {
            WorldSeed = RomanceTestKit.WorldSeed,
            CurrentSecond = 5000L,
            TotalActions = 7,
            TotalGifts = 2,
            TotalDates = 1,
            TotalMarriages = 1,
        };
        RomanceRelationship bond = state.GetOrCreateBond(
            RomanceTestKit.OwnerId,
            RomanceTestKit.TargetId,
            RomanceTargetKind.Npc,
            "Лира",
            1000L);
        bond.Stats.Affection = 700;
        bond.Stats.Trust = 650;
        bond.Stats.Attraction = 560;
        bond.Stats.Attachment = 520;
        bond.CompatibilityScore = 720;
        bond.DateCount = 3;
        bond.Stage = RomanceStage.Couple;
        bond.AddGift(new RomanceGiftRecord
        {
            Second = 1200L,
            Kind = RomanceGiftKind.Flowers,
            ItemId = "flowers-1",
            Taste = RomanceGiftTaste.Loves,
            Value = 100,
        });
        bond.AddDate(new RomanceDateRecord
        {
            Second = 1300L,
            Venue = RomanceVenueKind.Planet,
            Activity = RomanceActivityKind.Stargazing,
            Quality = 800,
            Outcome = RomanceOutcome.Success,
        });
        bond.AddHistory(RomanceSource.Action, RomanceActionKind.Compliment, 1400L, "комплимент");

        state.Coop.OwnerId = RomanceTestKit.OwnerId;
        state.Coop.OwnerName = "Анна";
        state.Coop.CurrentSecond = 5000L;
        state.Coop.Peers.Add(new RomancePeerSettings
        {
            PeerId = 77UL,
            PeerName = "Боб",
            Tie = RomanceSocialTie.Friend,
            IsBlocked = false,
        });
        state.Coop.Invites.Add(new RomanceCoopInvite
        {
            InviteId = 9001UL,
            FromId = RomanceTestKit.OwnerId,
            ToId = 77UL,
            FromName = "Анна",
            ToName = "Боб",
            Kind = RomanceInviteKind.Courtship,
            State = RomanceInviteState.Pending,
            CreatedSecond = 4900L,
            ExpiresSecond = 5800L,
            Message = "предлагаю узнать друг друга ближе",
            Seed = 9001UL,
        });
        state.Coop.Pairs.Add(new RomancePair
        {
            PairId = 42UL,
            PlayerA = RomanceTestKit.OwnerId,
            PlayerB = 77UL,
            NameA = "Анна",
            NameB = "Боб",
            PairedTitle = "Тихая звезда",
            FormedSecond = 4000L,
            IsActive = true,
        });
        return state;
    }

    [Fact]
    public void Json_RoundTripPreservesBondsAndCoop()
    {
        RomanceSaveState state = Populated();
        string json = RomanceSaveState.ToJson(state);
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"bonds\"", json, StringComparison.Ordinal);
        Assert.Contains("\"coop\"", json, StringComparison.Ordinal);
        RomanceSaveState restored = RomanceSaveState.FromJson(json);
        Assert.Equal(json, RomanceSaveState.ToJson(restored));
        Assert.Single(restored.Bonds);
        Assert.Equal(700, restored.Bonds[0].Stats.Affection);
        Assert.Single(restored.Coop.Invites);
        Assert.Single(restored.Coop.Pairs);
        Assert.Equal("Анна", restored.Coop.OwnerName);
    }

    [Fact]
    public void Json_RejectsWrongSchemaVersion()
    {
        string json = RomanceSaveState.ToJson(Populated());
        string broken = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => RomanceSaveState.FromJson(broken));
    }

    [Fact]
    public void Json_RejectsCorruptData()
    {
        Assert.Throws<InvalidDataException>(() => RomanceSaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => RomanceSaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => RomanceSaveState.FromJson("{"));
        Assert.Throws<InvalidDataException>(() => RomanceSaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => RomanceSaveState.FromJson("[]"));
    }

    [Fact]
    public void TryFromJson_ReturnsFalseForGarbageAndTrueForValid()
    {
        Assert.False(RomanceSaveState.TryFromJson(null, out RomanceSaveState? broken));
        Assert.Null(broken);
        Assert.False(RomanceSaveState.TryFromJson("not json", out _));
        Assert.True(RomanceSaveState.TryFromJson(RomanceSaveState.ToJson(Populated()), out RomanceSaveState? valid));
        Assert.NotNull(valid);
    }

    [Fact]
    public void Normalize_ClampsCountersAndStats()
    {
        RomanceSaveState state = Populated();
        state.CurrentSecond = -10L;
        state.Coop.CurrentSecond = -10L;
        state.TotalActions = -1;
        state.TotalGifts = -2;
        state.Bonds[0].Stats.Affection = 5000;
        state.Bonds[0].Stats.Trust = -100;
        state.Bonds[0].CompatibilityScore = 9000;
        state.Normalize();
        Assert.Equal(0L, state.CurrentSecond);
        Assert.Equal(0, state.TotalActions);
        Assert.Equal(0, state.TotalGifts);
        Assert.Equal(1000, state.Bonds[0].Stats.Affection);
        Assert.Equal(0, state.Bonds[0].Stats.Trust);
        Assert.Equal(1000, state.Bonds[0].CompatibilityScore);
    }

    [Fact]
    public void Normalize_TrimsHistoryAndGiftCollections()
    {
        RomanceSaveState state = new();
        RomanceRelationship bond = state.GetOrCreateBond(
            RomanceTestKit.OwnerId,
            RomanceTestKit.TargetId,
            RomanceTargetKind.Npc,
            "Лира",
            1000L);
        for (int i = 0; i < 80; i++)
        {
            bond.History.Add(new RomanceHistoryEntry { Note = "запись " + i, Second = i });
            bond.Gifts.Add(new RomanceGiftRecord { ItemId = "gift-" + i, Second = i });
            bond.Dates.Add(new RomanceDateRecord { Second = i });
        }

        state.Normalize();
        Assert.True(bond.History.Count <= RomanceRelationship.MaxHistory);
        Assert.True(bond.Gifts.Count <= RomanceRelationship.MaxGifts);
        Assert.True(bond.Dates.Count <= RomanceRelationship.MaxDates);
    }

    [Fact]
    public void Json_NullCollectionsAreRepaired()
    {
        const string json = "{\"schemaVersion\":1,\"bonds\":null,\"coop\":null}";
        RomanceSaveState restored = RomanceSaveState.FromJson(json);
        Assert.Empty(restored.Bonds);
        Assert.NotNull(restored.Coop);
        Assert.Empty(restored.Coop.Invites);
        Assert.Empty(restored.Coop.Pairs);
        Assert.Empty(restored.Coop.Peers);
    }

    [Fact]
    public void Json_IsCultureIndependentAndDeterministic()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string russian = RomanceSaveState.ToJson(Populated());
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            string english = RomanceSaveState.ToJson(Populated());
            Assert.Equal(russian, english);
            Assert.Equal(russian, RomanceSaveState.ToJson(Populated()));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void CoreRomanceSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string romanceDir = Path.Combine(root!, "src", "Core", "Romance");
        string[] files = Directory.GetFiles(romanceDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CultureInfo.CurrentCulture",
            "CultureInfo.CurrentUICulture",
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

    [Fact]
    public void RomanceSources_HaveNoExplicitContentMarkers()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root));
        string[] files = Directory.GetFiles(Path.Combine(root!, "src", "Core", "Romance"), "*.cs");
        string[] banned = { "18+", "explicit", "NSFW", "обнаж", "эрот" };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in banned)
            {
                Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir != null)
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
