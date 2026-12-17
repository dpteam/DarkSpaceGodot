using System;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты хуков автозаписи Phase 1: сущности, связи, кулдауны, дедуп, лимиты и интересность.</summary>
public sealed class DiaryEventHooksTests
{
    private const ulong WorldSeed = 626_262UL;

    [Fact]
    public void FriendMet_RecordsEntryAndLinksToEntity()
    {
        DiaryState state = NewState();
        var hooks = new DiaryEventHooks(state);

        DiaryWriteResult result = hooks.FriendMet("f-42", "Ксения", 1_000, Place(7, 2));

        Assert.True(result.Written);
        DiaryEntry entry = result.Entry!;
        Assert.Equal(DiaryEntryKind.Auto, entry.Kind);
        Assert.Equal(DiaryEventKind.Meeting, entry.EventKind);
        Assert.Equal(DiaryEventSource.Npc, entry.Source);
        Assert.Contains("друг", entry.Tags);
        Assert.Contains("знакомство", entry.Tags);
        Assert.Contains("Ксения", entry.Participants);
        Assert.Equal("friend:f-42:met", entry.SourceNote);
        Assert.False(string.IsNullOrWhiteSpace(entry.Title));

        DiaryEntry[] linked = DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Friend, "f-42").ToArray();
        Assert.Single(linked);
        Assert.Equal(entry.Id, linked[0].Id);
        Assert.Empty(DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Friend, "f-99"));
        Assert.Empty(DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Contract, "f-42"));
    }

    [Fact]
    public void FriendBetrayed_MapsToBetrayalEvent()
    {
        DiaryState state = NewState();
        var hooks = new DiaryEventHooks(state);

        DiaryWriteResult result = hooks.FriendBetrayed("friend:7", "Рок", 2_000, Place(8, 1));

        Assert.True(result.Written);
        Assert.Equal(DiaryEventKind.Betrayal, result.Entry!.EventKind);
        Assert.Equal(DiaryEventSource.Npc, result.Entry.Source);
        Assert.Equal(DiaryImportance.Major, result.Entry.Importance);
        Assert.Equal("friend:friend_7:betrayal", result.Entry.SourceNote);
        Assert.Single(DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Friend, "friend:7"));
    }

    [Fact]
    public void PlanetVisited_RecordsFirstRepeatAndSecretWithDedup()
    {
        DiaryState state = NewState();
        var hooks = new DiaryEventHooks(state);
        DiaryPlace place = Place(7, 2);

        DiaryWriteResult first = hooks.PlanetVisited("sol-3", "Земля", 1_000, place);
        Assert.True(first.Written);
        Assert.Equal(DiaryEventKind.Discovery, first.Entry!.EventKind);
        Assert.Equal(DiaryEventSource.Exploration, first.Entry.Source);
        Assert.Contains("планета", first.Entry.Tags);
        Assert.Equal("planet:sol-3:first", first.Entry.SourceNote);

        DiaryWriteResult duplicate = hooks.PlanetVisited("sol-3", "Земля", 1_000, place);
        Assert.Equal(DiaryWriteStatus.Duplicate, duplicate.Status);
        Assert.Null(duplicate.Entry);

        DiaryWriteResult secret = hooks.PlanetVisited("sol-3", "Земля", 5_000, place, secret: true);
        Assert.True(secret.Written);
        Assert.Equal(DiaryEventKind.SecretSystem, secret.Entry!.EventKind);
        Assert.Contains("секрет", secret.Entry.Tags);
        Assert.Equal("planet:sol-3:secret", secret.Entry.SourceNote);

        DiaryWriteResult repeat = hooks.PlanetVisited("sol-3", "Земля", 9_000, place, firstVisit: false);
        Assert.Equal("planet:sol-3:visit", repeat.Entry?.SourceNote ?? "planet:sol-3:visit");
        Assert.Equal(DiaryWriteStatus.Written, repeat.Status);

        DiaryEntry[] linked = DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Planet, "sol-3").ToArray();
        Assert.Equal(3, linked.Length);
    }

    [Fact]
    public void ContractHooks_RecordSignedCompletedAndFailedAndLinkAll()
    {
        DiaryState state = NewState();
        var hooks = new DiaryEventHooks(state);
        DiaryPlace place = Place(7, 2);

        DiaryWriteResult signed = hooks.ContractSigned("12", "Доставка руды", 1_000, place, reward: 5_000, employer: "Гильдия");
        Assert.True(signed.Written, "Signed: " + signed.Status);
        Assert.Equal(DiaryEventKind.ContractSigned, signed.Entry!.EventKind);
        Assert.Equal(DiaryEventSource.Contract, signed.Entry.Source);
        Assert.Equal("contract:12:signed", signed.Entry.SourceNote);
        Assert.Contains("контракт", signed.Entry.Tags);
        Assert.Contains("Гильдия", signed.Entry.Participants);

        DiaryWriteResult completed = hooks.ContractCompleted("12", "Доставка руды", 5_000, place, reward: 5_000);
        Assert.True(completed.Written, "Completed: " + completed.Status);
        Assert.Equal(DiaryEventKind.ContractSigned, completed.Entry!.EventKind);
        Assert.Equal("contract:12:done", completed.Entry.SourceNote);
        Assert.True(completed.Entry.Importance >= DiaryImportance.Notable);

        DiaryWriteResult failed = hooks.ContractFailed("12", "Доставка руды", 9_000, place, penalty: 1_000);
        Assert.True(failed.Written, "Failed: " + failed.Status);
        Assert.Equal(DiaryEventKind.ContractFailed, failed.Entry!.EventKind);
        Assert.Equal("contract:12:failed", failed.Entry.SourceNote);

        DiaryEntry[] linked = DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Contract, "12").ToArray();
        Assert.Equal(3, linked.Length);
        Assert.All(linked, entry => Assert.Equal(DiaryEventSource.Contract, entry.Source));
    }

    [Fact]
    public void VisitAchievementCoopAndCompanion_HooksRecordAndLink()
    {
        DiaryState state = NewState();
        var hooks = new DiaryEventHooks(state);
        DiaryPlace place = Place(7, 2);

        DiaryWriteResult secretVisit = hooks.VisitLogged("v-1", "Туманность", 1_000, place, secret: true);
        Assert.True(secretVisit.Written, "Visit: " + secretVisit.Status);
        Assert.Equal(DiaryEventKind.SecretSystem, secretVisit.Entry!.EventKind);
        Assert.Equal(DiaryEventSource.Exploration, secretVisit.Entry.Source);
        Assert.Contains("визит", secretVisit.Entry.Tags);
        Assert.Equal("visit:v-1:secret", secretVisit.Entry.SourceNote);

        DiaryWriteResult achievement = hooks.AchievementUnlocked("first_blood", "Первая кровь", 6_000, place);
        Assert.True(achievement.Written, "Achievement: " + achievement.Status);
        Assert.Equal(DiaryEventKind.Achievement, achievement.Entry!.EventKind);
        Assert.Equal(DiaryEventSource.Rewards, achievement.Entry.Source);
        Assert.Equal("first_blood", achievement.Entry.AchievementId);
        Assert.Equal("achievement:first_blood", achievement.Entry.SourceNote);
        Assert.Equal(DiaryLinkKind.Achievement, DiaryLinks.LinksOf(achievement.Entry)[0].Kind);
        Assert.Single(DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Achievement, "first_blood"));
        Assert.Single(DiaryLinks.FindLinked(state.Store, DiaryLinkKind.Achievement, "first_blood"));

        DiaryWriteResult coop = hooks.CoopEvent("op-1", "Совместная стыковка", 11_000, new[] { "Пилот", "Напарник" }, place);
        Assert.True(coop.Written, "Coop: " + coop.Status);
        Assert.Equal(DiaryEventKind.CoopEvent, coop.Entry!.EventKind);
        Assert.Equal(DiaryEventSource.Coop, coop.Entry.Source);
        Assert.Equal("coop:op-1", coop.Entry.SourceNote);
        Assert.Equal(2, coop.Entry.Participants.Count);

        DiaryWriteResult joined = hooks.CompanionJoined("pet-1", "Утка", 16_000, place);
        Assert.True(joined.Written, "Joined: " + joined.Status);
        Assert.Equal(DiaryEventKind.Meeting, joined.Entry!.EventKind);
        Assert.Equal(DiaryEventSource.Companion, joined.Entry.Source);
        Assert.Contains("спутник", joined.Entry.Tags);
        Assert.Contains("питомец", joined.Entry.Tags);
        Assert.Equal("companion:pet-1:joined", joined.Entry.SourceNote);

        DiaryWriteResult died = hooks.CompanionDied("pet-1", "Утка", 21_000, place, isPet: true, dangerLevel: 3);
        Assert.True(died.Written, "Died: " + died.Status);
        Assert.Equal(DiaryEventKind.PetDeath, died.Entry!.EventKind);
        Assert.Equal(DiaryImportance.Major, died.Entry.Importance);
        Assert.Equal("companion:pet-1:death", died.Entry.SourceNote);

        DiaryWriteResult allyDied = hooks.CompanionDied("ally-2", "Бортстрелок", 26_000, place, isPet: false);
        Assert.True(allyDied.Written, "AllyDied: " + allyDied.Status);
        Assert.Equal(DiaryEventKind.AllyDeath, allyDied.Entry!.EventKind);

        DiaryWriteResult custom = hooks.CompanionEvent("pet-1", "Утка", DiaryEventKind.FunnyIncident, 31_000, place, action: "trick");
        Assert.True(custom.Written, "Custom: " + custom.Status);
        Assert.Equal(DiaryEventKind.FunnyIncident, custom.Entry!.EventKind);
        Assert.Equal("companion:pet-1:trick", custom.Entry.SourceNote);

        DiaryEntry[] petEntries = DiaryEventHooks.FindEntityEntries(state.Store, DiaryEntityKind.Companion, "pet-1").ToArray();
        Assert.Equal(3, petEntries.Length);
    }

    [Fact]
    public void AntiSpam_DuplicateCooldownRateLimitAndDisabled()
    {
        DiaryState state = NewState();
        var hooks = new DiaryEventHooks(state);

        Assert.True(hooks.ContractSigned("c1", "Контракт", 1_000, Place(7, 2)).Written);
        DiaryWriteResult duplicate = hooks.ContractSigned("c1", "Контракт", 1_000, Place(7, 2));
        Assert.Equal(DiaryWriteStatus.Duplicate, duplicate.Status);

        DiaryWriteResult firstFriend = hooks.FriendMet("f1", "Ася", 10_000, Place(7, 2));
        Assert.True(firstFriend.Written, "Friend: " + firstFriend.Status);
        DiaryWriteResult cooldown = hooks.FriendMet("f2", "Борис", 10_010, Place(7, 2));
        Assert.Equal(DiaryWriteStatus.Cooldown, cooldown.Status);

        var limited = new DiaryEventHooks(new DiaryState(
            WorldSeed,
            new DiaryAutoWriterConfig { MaxEntriesPerHour = 1, Verbosity = DiaryVerbosity.Gossipy },
            64));
        Assert.True(limited.CoopEvent("r1", "Первое", 1_000, null, Place(7, 2)).Written);
        DiaryWriteResult rate = limited.CoopEvent("r2", "Второе", 1_600, null, Place(7, 2));
        Assert.Equal(DiaryWriteStatus.RateLimited, rate.Status);

        var disabled = new DiaryEventHooks(new DiaryState(
            WorldSeed,
            new DiaryAutoWriterConfig { Enabled = false },
            64));
        Assert.Equal(DiaryWriteStatus.Disabled, disabled.FriendMet("f1", "Ася", 1_000, Place(7, 2)).Status);
    }

    [Fact]
    public void Interestingness_QuietDiaryFiltersNoisyCoopEvents()
    {
        DiaryState state = new DiaryState(
            WorldSeed,
            new DiaryAutoWriterConfig { MaxEntriesPerHour = 0, Verbosity = DiaryVerbosity.Quiet },
            64);
        var hooks = new DiaryEventHooks(state);

        DiaryWriteStatus first = hooks.CoopEvent("q0", "Совместная стыковка", 1_000, null, Place(7, 2)).Status;
        Assert.Equal(DiaryWriteStatus.Written, first);

        bool suppressed = false;
        for (int i = 1; i <= 6 && !suppressed; i++)
        {
            DiaryWriteResult result = hooks.CoopEvent("q" + i, "Совместная стыковка", 1_000 + i * 1_000, null, Place(7, 2));
            suppressed = result.Status == DiaryWriteStatus.NotInteresting;
            Assert.True(result.Written || result.Status == DiaryWriteStatus.NotInteresting, "Неожиданный статус: " + result.Status);
        }

        Assert.True(suppressed, "Молчаливый дневник должен отсечь повторяющиеся кооп-события.");
        Assert.True(state.Store.Count < 7);
    }

    [Fact]
    public void CleanId_AndSourceKey_AreSafeAndDeterministic()
    {
        Assert.Equal("unknown", DiaryHookCatalog.CleanId(null));
        Assert.Equal("unknown", DiaryHookCatalog.CleanId("   "));
        Assert.Equal("f_42", DiaryHookCatalog.CleanId("f:42"));
        Assert.Equal("a_b_c", DiaryHookCatalog.CleanId("a b\tc"));
        Assert.DoesNotContain(":", DiaryHookCatalog.CleanId("x:y:z"), StringComparison.Ordinal);
        Assert.DoesNotContain(" ", DiaryHookCatalog.CleanId("a b"), StringComparison.Ordinal);
        Assert.Equal(DiaryHookCatalog.CleanId("same"), DiaryHookCatalog.CleanId("same"));
        Assert.NotEqual(DiaryHookCatalog.CleanId("a"), DiaryHookCatalog.CleanId("b"));

        Assert.Equal("friend:f_42:met", DiaryHookCatalog.SourceKey(DiaryEntityKind.Friend, "f:42", "met"));
        Assert.Equal("planet:sol-3", DiaryHookCatalog.SourceKey(DiaryEntityKind.Planet, "sol-3"));
        Assert.Equal("achievement:first_blood", DiaryHookCatalog.SourceKey(DiaryEntityKind.Achievement, "first_blood"));
        foreach (DiaryEntityKind kind in Enum.GetValues<DiaryEntityKind>())
        {
            string prefix = DiaryHookCatalog.Prefix(kind);
            string key = DiaryHookCatalog.SourceKey(kind, "id:1", "act");
            Assert.StartsWith(prefix + ":id_1:act", key, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(DiaryHookCatalog.Tag(kind)));
            Assert.False(string.IsNullOrWhiteSpace(DiaryHookCatalog.Label(kind)));
            Assert.True(Enum.IsDefined(typeof(DiaryEventSource), DiaryHookCatalog.Source(kind)));
        }
    }

    [Fact]
    public void Hooks_AreDeterministicForSameSeedAndDifferByWorldSeed()
    {
        DiaryState first = NewState();
        DiaryState second = NewState();
        DiaryEntry a = new DiaryEventHooks(first).ContractSigned("7", "Курьер", 1_234, Place(7, 2), 777L).Entry!;
        DiaryEntry b = new DiaryEventHooks(second).ContractSigned("7", "Курьер", 1_234, Place(7, 2), 777L).Entry!;

        Assert.Equal(a.Id, b.Id);
        Assert.Equal(a.Seed, b.Seed);
        Assert.Equal(a.Fingerprint, b.Fingerprint);
        Assert.Equal(a.Title, b.Title);
        Assert.Equal(a.Text, b.Text);
        Assert.Equal(a.SourceNote, b.SourceNote);
        Assert.Equal(first.ToJson(), second.ToJson());

        DiaryState otherWorld = new(WorldSeed + 1UL, new DiaryAutoWriterConfig { MaxEntriesPerHour = 0, Verbosity = DiaryVerbosity.Gossipy }, 64);
        DiaryEntry c = new DiaryEventHooks(otherWorld).ContractSigned("7", "Курьер", 1_234, Place(7, 2), 777L).Entry!;
        Assert.NotEqual(a.Fingerprint, c.Fingerprint);
        Assert.NotEqual(a.Seed, c.Seed);
    }

    private static DiaryState NewState()
        => new(
            WorldSeed,
            new DiaryAutoWriterConfig
            {
                MaxEntriesPerHour = 0,
                Verbosity = DiaryVerbosity.Gossipy,
            },
            64);

    private static DiaryPlace Place(int system, int planet)
        => new(1, 3, system, planet, -1, systemName: "Sol", planetName: "Земля");
}
