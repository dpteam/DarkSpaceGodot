using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DarkSpace.Core.Clans;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения кланов: round-trip, camelCase, культура, битые данные, клампы и детерминизм.</summary>
public sealed class ClanPersistenceTests
{
    [Fact]
    public void Json_RoundTrip_PreservesFullStateAndIsDetached()
    {
        ClanSystem rich = BuildRichSystem(0xDEADBEEFUL);
        ClanSaveState save = rich.CaptureSave();
        string json = ClanSaveState.ToJson(save);

        ClanSystem restored = ClanSystem.ReadJson(json);
        Assert.Equal(0xDEADBEEFUL, restored.WorldSeed);
        Assert.Equal(rich.CurrentTick, restored.CurrentTick);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(json, ClanSystem.FromSave(save).ToJson());

        Assert.Equal(2, restored.Clans.Count);
        ClanState clan = restored.FindClanByTag("RICH")!;
        Assert.NotNull(clan);
        Assert.Equal("Богатый клан", clan.Name);
        Assert.Equal(ClanKind.Parish, clan.Kind);
        Assert.Equal("Лидер", clan.Leader!.DisplayName);
        Assert.Equal(ClanRole.Leader, clan.Leader.Role);
        Assert.Equal(4, clan.MemberCount);
        Assert.Equal(ClanRole.Officer, clan.FindMember(2)!.Role);
        Assert.Equal(ClanRole.Master, clan.FindMember(3)!.Role);
        Assert.Equal(ClanRole.Fighter, clan.FindMember(4)!.Role);
        Assert.Equal(ClanJoinPolicy.Application, clan.JoinPolicy);
        Assert.Equal(3900L, clan.Treasury.Credits);
        Assert.Equal(50L, clan.Treasury.GetResourceAmount(28));
        Assert.Equal(20L, clan.Treasury.GetResourceAmount(33));
        Assert.Equal(5, clan.Treasury.Journal.Count);
        Assert.Equal(2, clan.Storage.Stacks.Count);
        Assert.Equal(40, clan.Storage.FindStack(28)!.Count);
        Assert.Equal(10, clan.Storage.FindStack(28)!.ReservedCount);
        Assert.Single(clan.Storage.Reserves);
        Assert.Single(clan.Bases);
        Assert.Equal(2, clan.Goals.Count);
        Assert.Equal(300L, clan.FindGoal(1)!.CurrentAmount);
        Assert.Equal(40L, clan.FindGoal(2)!.CurrentAmount);
        Assert.Equal(1, clan.GetUpgradeLevel(ClanUpgradeCatalog.VaultId));
        Assert.Equal(18, clan.StorageCapacitySlots);
        Assert.Equal(2, clan.Chat.Count);
        Assert.Single(clan.Invites);
        Assert.Single(clan.Applications);
        Assert.Single(clan.Meetings);
        Assert.NotNull(restored.FindClanByTag("ENEM"));
        ClanWar war = Assert.Single(restored.Wars);
        Assert.Equal(ClanWarStatus.Active, war.Status);
        Assert.Equal(30L, war.AttackerScore);
        Assert.Equal(20L, war.DefenderScore);

        string beforeMutation = ClanSaveState.ToJson(save);
        Assert.True(rich.DepositCredits(1, clan.Id, 100, 1400).Success);
        Assert.Equal(beforeMutation, ClanSaveState.ToJson(save));
        Assert.NotEqual(beforeMutation, rich.ToJson());
    }

    [Fact]
    public void Json_CamelCaseInvariantCulture_AndNoComputedFields()
    {
        ClanSystem rich = BuildRichSystem(123UL);
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string invariantJson = rich.ToJson();

            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            string turkishJson = rich.ToJson();
            Assert.Equal(invariantJson, turkishJson);

            Assert.Contains("\"schemaVersion\": 1", invariantJson, StringComparison.Ordinal);
            Assert.Contains("\"worldSeed\"", invariantJson, StringComparison.Ordinal);
            Assert.Contains("\"nextClanId\"", invariantJson, StringComparison.Ordinal);
            Assert.Contains("\"joinCode\"", invariantJson, StringComparison.Ordinal);
            Assert.Contains("\"unitWeightKg\": 0.5", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"SchemaVersion\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"memberLimit\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"storageCapacitySlots\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"marketDiscountPercent\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"clanPointsBonusPercent\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"rank\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"availableCount\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"remainingAmount\"", invariantJson, StringComparison.Ordinal);
            Assert.DoesNotContain("\"leader\":", invariantJson, StringComparison.Ordinal);

            ClanSystem restored = ClanSystem.ReadJson(turkishJson);
            Assert.Equal(invariantJson, restored.ToJson());
            Assert.Equal(0.5, restored.FindClanByTag("RICH")!.Storage.FindStack(28)!.UnitWeightKg);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void ReadJson_RejectsCorruptedUnsupportedAndNullInputs()
    {
        var system = new ClanSystem(1UL);
        Assert.Equal(0, system.Registry.ClanCount);

        string?[] invalid =
        {
            null,
            string.Empty,
            "   ",
            "{ broken json",
            "null",
            "[]",
            "{\"schemaVersion\":0}",
            "{\"schemaVersion\":2}",
            "{\"schemaVersion\":999}",
            "{\"schemaVersion\":\"abc\"}",
            "{\"schemaVersion\":1,\"clans\":{}}",
            "{\"schemaVersion\":1,\"wars\":\"nope\"}",
        };

        foreach (string? json in invalid)
        {
            Assert.False(ClanSaveState.TryFromJson(json, out ClanSaveState? state));
            Assert.Null(state);
            Assert.False(ClanSystem.TryReadJson(json, out ClanSystem? restored));
            Assert.Null(restored);
            if (json is not null)
            {
                if (string.IsNullOrWhiteSpace(json))
                {
                    Assert.Throws<InvalidDataException>(() => ClanSaveState.FromJson(json));
                    Assert.Throws<InvalidDataException>(() => ClanSystem.ReadJson(json));
                }
                else
                {
                    Assert.Throws<InvalidDataException>(() => ClanSaveState.FromJson(json));
                    Assert.Throws<InvalidDataException>(() => ClanSystem.ReadJson(json));
                }
            }
        }

        Assert.Throws<ArgumentNullException>(() => ClanSaveState.FromJson(null!));
        Assert.Throws<ArgumentNullException>(() => ClanSaveState.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => ClanSystem.FromSave(null!));
        Assert.Throws<ArgumentNullException>(() => ClanSystem.ReadJson(null!));
        Assert.Throws<InvalidDataException>(() => ClanSystem.FromSave(new ClanSaveState { SchemaVersion = 2 }));

        Assert.True(ClanSaveState.TryFromJson("{\"schemaVersion\":1,\"clans\":null,\"wars\":null}", out ClanSaveState? partial));
        Assert.NotNull(partial);
        Assert.Empty(partial!.Clans);
        Assert.Empty(partial.Wars);
        Assert.Equal(ClanSaveState.CurrentSchemaVersion, partial.SchemaVersion);

        Assert.True(ClanSaveState.TryFromJson("{}", out ClanSaveState? defaulted));
        Assert.NotNull(defaulted);
        Assert.Empty(defaulted!.Clans);
        Assert.Equal(ClanSaveState.CurrentSchemaVersion, defaulted.SchemaVersion);
    }

    [Fact]
    public void FromJson_NormalizesBrokenFieldsAndRestoresInvariants()
    {
        string raw = BuildCorruptJson();
        Assert.True(ClanSaveState.TryFromJson(raw, out ClanSaveState? save));
        Assert.NotNull(save);
        Assert.Equal(ClanSaveState.CurrentSchemaVersion, save!.SchemaVersion);
        Assert.Equal(77UL, save.WorldSeed);
        Assert.Equal(0L, save.LastTick);
        Assert.True(save.NextClanId >= 6L);
        Assert.True(save.NextWarId >= 5L);

        ClanSystem restored = ClanSystem.FromSave(save);
        Assert.Equal(2, restored.Clans.Count);
        ClanState wolf = restored.Clans[0];
        Assert.Equal(1L, wolf.Id);
        Assert.Equal("WOLF", wolf.Tag);
        Assert.Equal("Волки", wolf.Name);
        Assert.Equal(ClanKind.Order, wolf.Kind);
        Assert.Equal(ClanJoinPolicy.Application, wolf.JoinPolicy);
        Assert.True(ClanJoinCodes.IsValidCode(wolf.JoinCode));
        Assert.NotEqual(0UL, wolf.Seed);
        Assert.Equal(0L, wolf.Points);
        Assert.Equal(0, wolf.WarsWon);
        Assert.Equal(0, wolf.GoalsCompleted);
        Assert.Equal(0, wolf.MeetingsCompleted);
        Assert.Equal(ClanRules.MaxMottoLength, wolf.Emblem.Motto.Length);
        Assert.Equal(ClanColorRules.DefaultPrimaryColor, wolf.Emblem.PrimaryColor);
        Assert.Equal("#112233", wolf.Emblem.SecondaryColor);
        Assert.Equal("★", wolf.Emblem.Glyph);
        Assert.True(wolf.Description.Length <= ClanRules.MaxDescriptionLength);
        Assert.Equal(3, wolf.MemberCount);
        Assert.NotNull(wolf.Leader);
        Assert.Equal(1, wolf.Leader!.PlayerId);
        Assert.False(string.IsNullOrWhiteSpace(wolf.Leader.DisplayName));
        Assert.Equal(ClanRole.Officer, wolf.FindMember(2)!.Role);
        Assert.Equal(ClanRole.Novice, wolf.FindMember(3)!.Role);
        Assert.Null(wolf.FindMember(99));
        Assert.Equal(0L, wolf.Leader.JoinedAtTick);
        Assert.Equal(0L, wolf.Leader.ContributedCredits);
        Assert.Equal(0L, wolf.Leader.ContributionPoints);
        Assert.Equal(ClanRules.MaxMemberLimit, wolf.MemberLimit);
        Assert.Equal(ClanRules.BaseStorageSlots, wolf.StorageCapacitySlots);
        Assert.Single(wolf.Upgrades);
        Assert.Equal(ClanUpgradeCatalog.HallId, wolf.Upgrades[0].UpgradeId);
        Assert.Equal(3, wolf.Upgrades[0].Level);

        Assert.Single(wolf.Invites);
        ClanInvite invite = wolf.Invites[0];
        Assert.Equal(1L, invite.InviteId);
        Assert.Equal(5, invite.PlayerId);
        Assert.Equal(0, invite.IssuedAtTick);
        Assert.True(invite.ExpiresAtTick > invite.IssuedAtTick);
        Assert.False(string.IsNullOrWhiteSpace(invite.DisplayName));

        Assert.Single(wolf.Applications);
        ClanApplication application = wolf.Applications[0];
        Assert.Equal(8, application.PlayerId);
        Assert.Equal(ClanRules.MaxNoteLength, application.Message.Length);
        Assert.Equal(0L, application.SubmittedAtTick);
        Assert.True(application.ExpiresAtTick > application.SubmittedAtTick);

        Assert.Equal(0L, wolf.Treasury.Credits);
        Assert.Equal(2, wolf.Treasury.Resources.Count);
        Assert.Equal(5, wolf.Treasury.Resources[0].ItemId);
        Assert.Equal(7L, wolf.Treasury.Resources[0].Amount);
        Assert.Equal(28, wolf.Treasury.Resources[1].ItemId);
        Assert.Equal(13L, wolf.Treasury.Resources[1].Amount);
        Assert.Equal(2, wolf.Treasury.Journal.Count);
        Assert.Equal(1L, wolf.Treasury.Journal[0].EntryId);
        Assert.Equal(0L, wolf.Treasury.Journal[0].Tick);
        Assert.Equal(ClanTransactionKind.Adjustment, wolf.Treasury.Journal[0].Kind);
        Assert.Equal(-ClanRules.MaxTreasuryCredits, wolf.Treasury.Journal[0].CreditsDelta);
        Assert.Equal(-1, wolf.Treasury.Journal[0].ItemId);
        Assert.Equal(ClanRules.MaxResourceAmount, wolf.Treasury.Journal[0].ResourceDelta);
        Assert.Equal(ClanRules.MaxNoteLength, wolf.Treasury.Journal[0].Note.Length);
        Assert.Equal(2L, wolf.Treasury.Journal[1].EntryId);
        Assert.Equal(ClanTransactionKind.GoalReward, wolf.Treasury.Journal[1].Kind);
        Assert.Equal(50L, wolf.Treasury.Journal[1].CreditsDelta);
        Assert.True(wolf.Treasury.NextEntryId > wolf.Treasury.Journal[^1].EntryId);

        Assert.Single(wolf.Bases);
        ClanBaseRef baseRef = wolf.Bases[0];
        Assert.Equal("base-1", baseRef.BaseId);
        Assert.Equal("container-1", baseRef.ContainerRef);
        Assert.Equal("База клана", baseRef.Name);
        Assert.Equal(ClanBaseKind.Station, baseRef.Kind);
        Assert.Equal(0, baseRef.ReservedSlots);
        Assert.Equal(0.0, baseRef.ReservedWeightKg);
        Assert.Equal(0L, baseRef.ClaimedAtTick);

        Assert.Equal(ClanRules.BaseStorageSlots, wolf.Storage.Stacks.Count);
        Assert.True(wolf.StorageUsedWeightKg <= wolf.StorageMaxWeightKg + ClanRules.WeightEpsilon);
        ClanStorageStack? iron = wolf.Storage.FindStack(28);
        Assert.NotNull(iron);
        Assert.Equal(7, iron!.Count);
        Assert.Equal(3, iron.ReservedCount);
        Assert.Equal(4, iron.AvailableCount);
        Assert.Equal(0.0, iron.UnitWeightKg);
        Assert.DoesNotContain(wolf.Storage.Stacks, stack => stack.ItemId == 999);
        Assert.Single(wolf.Storage.Reserves);
        Assert.Equal(1L, wolf.Storage.Reserves[0].ReserveId);
        Assert.Equal("base-1", wolf.Storage.Reserves[0].BaseId);
        Assert.Equal(3, wolf.Storage.Reserves[0].Count);
        Assert.Equal(0L, wolf.Storage.Reserves[0].CreatedAtTick);
        Assert.True(wolf.Storage.NextReserveId > wolf.Storage.Reserves[0].ReserveId);

        Assert.Single(wolf.Goals);
        ClanGoal goal = wolf.Goals[0];
        Assert.Equal(1L, goal.Id);
        Assert.Equal("Цель клана", goal.Title);
        Assert.True(goal.Description.Length <= 240);
        Assert.Equal(ClanGoalKind.Resource, goal.Kind);
        Assert.Equal(28, goal.ItemId);
        Assert.Equal(100L, goal.TargetAmount);
        Assert.Equal(100L, goal.CurrentAmount);
        Assert.True(goal.IsCompleted);
        Assert.Equal(0L, goal.CompletedAtTick);
        Assert.Equal(0L, goal.RewardCredits);
        Assert.Equal(0L, goal.RewardPoints);
        Assert.True(wolf.NextGoalId > goal.Id);

        Assert.Single(wolf.Meetings);
        ClanMeeting meeting = wolf.Meetings[0];
        Assert.Equal(1L, meeting.Id);
        Assert.Equal("Сходка клана", meeting.Title);
        Assert.Equal(ClanMeetingStatus.Scheduled, meeting.Status);
        Assert.Equal(50L, meeting.ScheduledAtTick);
        Assert.Equal(51L, meeting.EndsAtTick);
        Assert.Equal(0L, meeting.Score);
        Assert.Equal(0L, meeting.RewardCredits);
        Assert.Equal(0L, meeting.RewardPoints);
        Assert.Equal(0L, meeting.FinishedAtTick);
        Assert.True(wolf.NextMeetingId > meeting.Id);

        Assert.Equal(ClanRules.MaxChatMessages, wolf.Chat.Count);
        Assert.Equal(7L, wolf.Chat[0].Id);
        Assert.Equal(107L, wolf.Chat[^1].Id);
        Assert.Equal(ClanRules.MaxChatMessageLength, wolf.Chat[^1].Text.Length);
        Assert.Equal("Игрок 1", wolf.Chat[^1].AuthorName);
        Assert.Equal(0L, wolf.Chat[0].Tick);
        Assert.True(wolf.NextChatId > wolf.Chat[^1].Id);
        Assert.All(wolf.Chat, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Text)));
        Assert.True(wolf.NextInviteId > invite.InviteId);
        Assert.True(wolf.NextApplicationId > application.ApplicationId);
        Assert.True(wolf.NextBaseId >= 2L);

        ClanState second = restored.Clans[1];
        Assert.Equal(5L, second.Id);
        Assert.Equal("GOOD", second.Tag);
        Assert.Equal("Второй", second.Name);
        Assert.Equal(1, second.MemberCount);
        Assert.Equal(ClanRole.Leader, second.FindMember(10)!.Role);
        Assert.NotEqual(0UL, second.Seed);
        Assert.True(ClanJoinCodes.IsValidCode(second.JoinCode));
        Assert.Empty(second.Invites);
        Assert.Empty(second.Applications);
        Assert.NotEqual(wolf.JoinCode, second.JoinCode);

        Assert.Equal(2, restored.Wars.Count);
        ClanWar firstWar = restored.Wars[0];
        Assert.Equal(1L, firstWar.Id);
        Assert.Equal(ClanWarStatus.Finished, firstWar.Status);
        Assert.Equal(0L, firstWar.WinnerClanId);
        Assert.Equal(0L, firstWar.StartedAtTick);
        Assert.Equal(1L, firstWar.EndsAtTick);
        Assert.Equal(0L, firstWar.AttackerScore);
        Assert.Equal(ClanRules.MaxScore, firstWar.DefenderScore);
        Assert.Equal(0L, firstWar.RewardCredits);
        Assert.Equal(0L, firstWar.RewardPoints);
        Assert.Equal(0L, firstWar.FinishedAtTick);
        ClanWar activeWar = restored.Wars[1];
        Assert.Equal(4L, activeWar.Id);
        Assert.Equal(ClanWarStatus.Active, activeWar.Status);
        Assert.Equal(0L, activeWar.WinnerClanId);
        Assert.Equal(0L, activeWar.FinishedAtTick);
        Assert.Equal(10L, activeWar.StartedAtTick);
        Assert.Equal(11L, activeWar.EndsAtTick);

        string normalizedJson = restored.ToJson();
        ClanSystem secondPass = ClanSystem.ReadJson(normalizedJson);
        Assert.Equal(normalizedJson, secondPass.ToJson());
    }

    [Fact]
    public void RoundTrip_ContinuationScenario_MatchesOriginalAndIsIndependent()
    {
        ClanSystem original = BuildRichSystem(0xCAFEUL);
        string baseline = original.ToJson();
        ClanSystem restored = ClanSystem.ReadJson(baseline);
        Assert.Equal(baseline, restored.ToJson());

        ClanSystem detached = ClanSystem.ReadJson(baseline);
        Assert.True(detached.DepositCredits(1, 1, 50, 1400).Success);
        Assert.Equal(baseline, original.ToJson());

        RunContinuation(original);
        RunContinuation(restored);

        Assert.Equal(original.ToJson(), restored.ToJson());
        ClanState originalClan = original.FindClanByTag("RICH")!;
        ClanState restoredClan = restored.FindClanByTag("RICH")!;
        Assert.Equal(5350L, originalClan.Treasury.Credits);
        Assert.Equal(originalClan.Treasury.Credits, restoredClan.Treasury.Credits);
        Assert.Equal(originalClan.Points, restoredClan.Points);
        Assert.Equal(originalClan.Goals.Count, restoredClan.Goals.Count);
        Assert.Equal(originalClan.Id, original.Wars[0].WinnerClanId);
        Assert.Equal(original.Wars[0].WinnerClanId, restored.Wars[0].WinnerClanId);
        Assert.Equal(ClanWarStatus.Finished, restored.Wars[0].Status);
    }

    [Fact]
    public void Determinism_SameSeedAndScenario_ProducesIdenticalJson()
    {
        ClanSystem first = BuildRichSystem(0x12345678UL);
        ClanSystem second = BuildRichSystem(0x12345678UL);
        Assert.Equal(first.ToJson(), second.ToJson());

        ClanSystem other = BuildRichSystem(0x87654321UL);
        Assert.NotEqual(first.ToJson(), other.ToJson());
        Assert.NotEqual(first.FindClanByTag("RICH")!.JoinCode, other.FindClanByTag("RICH")!.JoinCode);
        Assert.Equal(ClanJoinCodes.Generate(0x12345678UL, 1, 0, 0), ClanJoinCodes.Generate(0x12345678UL, 1, 0, 0));
    }

    [Fact]
    public void CoreClanSources_DoNotUseForbiddenApisOrInventoryDependency()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string clansDir = Path.Combine(root!, "src", "Core", "Clans");
        string[] files = Directory.GetFiles(clansDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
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
            "using DarkSpace.Core.Inventory",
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

    private static void RunContinuation(ClanSystem system)
    {
        ClanState clan = system.FindClanByTag("RICH")!;
        Assert.True(system.DepositCredits(1, clan.Id, 1000, 2000, "продолжение").Success);
        ClanResult<ClanGoal> goal = system.CreateGoal(3, clan.Id, "Новая цель", null, ClanGoalKind.Discovery, 50, -1, 0, 20, 2001);
        Assert.True(goal.Success, goal.Message);
        Assert.True(system.ContributeToGoal(1, clan.Id, goal.Value!.Id, 50, 2002).Success);
        Assert.True(system.PostChatMessage(2, clan.Id, "После загрузки", 2003).Success);
        ClanResult<ClanMeeting> meeting = system.AnnounceMeeting(2, clan.Id, "Сходка после загрузки", null, null, 2100, 50, 50, 10, 2004);
        Assert.True(meeting.Success, meeting.Message);
        ClanTickResult started = system.Tick(2100);
        Assert.Equal(2, started.StartedMeetings);
        Assert.True(system.CompleteMeeting(2, clan.Id, meeting.Value!.Id, 7, 2101).Success);
        Assert.True(system.RecordWarScore(1, 1, 15, 2102).Success);
        ClanTickResult finished = system.Tick(2300);
        Assert.Contains(1L, finished.FinishedWars);
    }

    private static ClanSystem BuildRichSystem(ulong worldSeed)
    {
        ClanSystem system = new(worldSeed);
        ClanResult<ClanState> created = system.CreateClan(
            1,
            "Лидер",
            "rich",
            "  Богатый клан  ",
            ClanKind.Parish,
            ClanTestKit.Emblem("✦", "#abc", "123456", "  Девиз  "),
            "  Описание клана  ",
            1000,
            ClanJoinPolicy.Open);
        Assert.True(created.Success, created.Message);
        ClanState clan = created.Value!;

        ClanTestKit.AddMember(system, clan.Id, 2, "Офицер", 1010, ClanRole.Officer);
        ClanTestKit.AddMember(system, clan.Id, 3, "Мастер", 1011, ClanRole.Master);
        ClanTestKit.AddMember(system, clan.Id, 4, "Боец", 1012, ClanRole.Fighter);
        Assert.True(system.SetJoinPolicy(1, clan.Id, ClanJoinPolicy.Application, 1020).Success);

        Assert.True(system.DepositCredits(1, clan.Id, 5000, 1100, "взнос").Success);
        Assert.True(system.DepositResource(1, clan.Id, 28, 50, 1101).Success);
        Assert.True(system.DepositResource(1, clan.Id, 33, 20, 1102).Success);
        Assert.True(system.DepositToStorage(4, clan.Id, 28, 40, 0.5, 1103).Success);
        Assert.True(system.DepositToStorage(4, clan.Id, 33, 10, 2.0, 1104).Success);
        Assert.True(system.RegisterBase(3, clan.Id, "Главный док", ClanBaseKind.Station, "station-1", "Одиалют", 4, 25.5, 1105).Success);
        Assert.True(system.ReserveFromStorage(3, clan.Id, 28, 10, "base-1", "ремонт", 1106).Success);

        ClanResult<ClanGoal> creditsGoal = system.CreateGoal(3, clan.Id, "Ремонт дока", null, ClanGoalKind.Credits, 1000, -1, 200, 100, 1110);
        Assert.True(creditsGoal.Success, creditsGoal.Message);
        Assert.True(system.ContributeToGoal(2, clan.Id, creditsGoal.Value!.Id, 300, 1111).Success);
        ClanResult<ClanGoal> discoveryGoal = system.CreateGoal(3, clan.Id, "Карта аномалий", null, ClanGoalKind.Discovery, 100, -1, 10, 5, 1112);
        Assert.True(discoveryGoal.Success, discoveryGoal.Message);
        Assert.True(system.ContributeToGoal(4, clan.Id, discoveryGoal.Value!.Id, 40, 1113).Success);
        Assert.True(system.PurchaseUpgrade(1, clan.Id, ClanUpgradeCatalog.VaultId, 1114).Success);
        Assert.True(system.PostChatMessage(2, clan.Id, "Привет, клан!", 1115).Success);
        Assert.True(system.PostChatMessage(1, clan.Id, "Курс на Одиалют", 1116).Success);
        Assert.True(system.AnnounceMeeting(2, clan.Id, "Сбор", "У шлюза", "Одиалют", 2000, 100, 100, 50, 1120).Success);
        Assert.True(system.InvitePlayer(2, clan.Id, 5, "Гость", 1130).Success);
        Assert.True(system.ApplyToClan(6, "Гость-2", clan.Id, "Хочу в клан", 1131).Success);

        ClanResult<ClanState> createdEnemy = system.CreateClan(
            10,
            "Враг",
            "enem",
            "Вражеский клан",
            ClanKind.Syndicate,
            ClanTestKit.Emblem("☠", "#330000", "#000000", "Война"),
            "Враги",
            1200,
            ClanJoinPolicy.Open);
        Assert.True(createdEnemy.Success, createdEnemy.Message);
        ClanState enemy = createdEnemy.Value!;
        ClanTestKit.AddMember(system, enemy.Id, 11, "Боец врага", 1210, ClanRole.Fighter);

        ClanResult<ClanWar> war = system.DeclareWar(1, clan.Id, enemy.Id, 1000, 400, 150, 1300);
        Assert.True(war.Success, war.Message);
        Assert.True(system.RecordWarScore(1, war.Value!.Id, 30, 1310).Success);
        Assert.True(system.RecordWarScore(11, war.Value.Id, 20, 1311).Success);
        return system;
    }

    private static string BuildCorruptJson()
    {
        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append("\"schemaVersion\":1,\"worldSeed\":77,\"nextClanId\":0,\"nextWarId\":0,\"lastTick\":-5,");
        sb.Append("\"clans\":[");

        sb.Append("{\"id\":1,\"tag\":\"wolf\",\"name\":\"  Волки  \",\"kind\":99,\"joinPolicy\":99,");
        sb.Append("\"joinCode\":\"bad!\",\"joinCodeRotation\":-3,\"joinCodeExpiresAtTick\":-1,");
        sb.Append("\"emblem\":{\"glyph\":\"\",\"primaryColor\":\"zzz\",\"secondaryColor\":\"123\",\"motto\":\"");
        sb.Append(new string('m', 100));
        sb.Append("\"},\"description\":\"");
        sb.Append(new string('d', 500));
        sb.Append("\",\"createdAtTick\":-5,\"points\":-10,\"warsWon\":-3,\"goalsCompleted\":-2,\"meetingsCompleted\":-1,\"seed\":0,");
        sb.Append("\"members\":[");
        sb.Append("{\"playerId\":1,\"displayName\":\"\",\"role\":0,\"joinedAtTick\":-5,\"lastSeenTick\":-1,\"contributedCredits\":-2,\"contributedItems\":-3,\"contributionPoints\":-4},");
        sb.Append("{\"playerId\":2,\"displayName\":\"Дубль\",\"role\":0,\"joinedAtTick\":10},");
        sb.Append("{\"playerId\":3,\"displayName\":\"Новичок\",\"role\":99,\"joinedAtTick\":5},");
        sb.Append("{\"playerId\":1,\"displayName\":\"Дубликат\",\"role\":4},");
        sb.Append("null],");
        sb.Append("\"invites\":[null,");
        sb.Append("{\"inviteId\":1,\"playerId\":5,\"displayName\":\"\",\"issuedByPlayerId\":-1,\"issuedAtTick\":-2,\"expiresAtTick\":0},");
        sb.Append("{\"inviteId\":1,\"playerId\":6,\"displayName\":\"Дубль\",\"issuedByPlayerId\":1,\"issuedAtTick\":1,\"expiresAtTick\":2}],");
        sb.Append("\"applications\":[null,");
        sb.Append("{\"applicationId\":1,\"playerId\":8,\"displayName\":\"\",\"message\":\"");
        sb.Append(new string('a', 200));
        sb.Append("\",\"submittedAtTick\":-1,\"expiresAtTick\":0}],");
        sb.Append("\"treasury\":{\"credits\":-100,\"nextEntryId\":0,\"resources\":[");
        sb.Append("{\"itemId\":28,\"amount\":10},{\"itemId\":28,\"amount\":-5},{\"itemId\":5,\"amount\":7},");
        sb.Append("{\"itemId\":-1,\"amount\":10},{\"itemId\":28,\"amount\":3}],\"journal\":[");
        sb.Append("{\"entryId\":1,\"tick\":-1,\"actorPlayerId\":-2,\"kind\":99,\"creditsDelta\":-999999999999999,");
        sb.Append("\"itemId\":-99,\"resourceDelta\":999999999999,\"note\":\"");
        sb.Append(new string('n', 200));
        sb.Append("\"},null,{\"entryId\":2,\"tick\":3,\"actorPlayerId\":2,\"kind\":6,\"creditsDelta\":50,\"itemId\":-1,\"resourceDelta\":0,\"note\":\"ok\"},");
        sb.Append("{\"entryId\":1,\"tick\":5,\"actorPlayerId\":1,\"kind\":0,\"creditsDelta\":5,\"itemId\":-1,\"resourceDelta\":0,\"note\":\"dup\"}]},");
        sb.Append("\"upgrades\":[{\"upgradeId\":\"hall\",\"level\":99},{\"upgradeId\":\"hall\",\"level\":2},");
        sb.Append("{\"upgradeId\":\"vault\",\"level\":-1},{\"upgradeId\":\"unknown\",\"level\":2},null],");
        sb.Append("\"bases\":[{\"baseId\":\"\",\"name\":\"\",\"kind\":99,\"containerRef\":\"container-1\",\"systemName\":\"\",");
        sb.Append("\"reservedSlots\":-5,\"reservedWeightKg\":-2,\"claimedAtTick\":-4},");
        sb.Append("{\"baseId\":\"base-1\",\"name\":\"Дубль\",\"kind\":0,\"containerRef\":\"container-1\",\"systemName\":\"x\",");
        sb.Append("\"reservedSlots\":1,\"reservedWeightKg\":1,\"claimedAtTick\":1}],");
        sb.Append("\"storage\":{\"nextReserveId\":-1,\"stacks\":[");
        sb.Append("{\"itemId\":28,\"count\":5,\"reservedCount\":99,\"unitWeightKg\":-1},");
        sb.Append("{\"itemId\":28,\"count\":2,\"reservedCount\":-5,\"unitWeightKg\":0},");
        sb.Append("{\"itemId\":999,\"count\":-1,\"unitWeightKg\":1}");
        for (int item = 100; item <= 113; item++)
        {
            sb.Append(",{\"itemId\":");
            sb.Append(item);
            sb.Append(",\"count\":1,\"unitWeightKg\":0}");
        }

        sb.Append("],\"reserves\":[");
        sb.Append("{\"reserveId\":1,\"baseId\":\"base-1\",\"itemId\":28,\"count\":3,\"reservedByPlayerId\":-1,\"createdAtTick\":-1,\"note\":\"\"},");
        sb.Append("{\"reserveId\":2,\"baseId\":\"missing\",\"itemId\":28,\"count\":2},");
        sb.Append("{\"reserveId\":3,\"baseId\":\"base-1\",\"itemId\":999,\"count\":1},");
        sb.Append("{\"reserveId\":1,\"baseId\":\"base-1\",\"itemId\":28,\"count\":1}]},");

        sb.Append("\"goals\":[{\"id\":1,\"title\":\"\",\"description\":\"");
        sb.Append(new string('g', 300));
        sb.Append("\",\"kind\":1,\"itemId\":28,\"targetAmount\":100,\"currentAmount\":150,\"rewardCredits\":-5,");
        sb.Append("\"rewardPoints\":-5,\"createdByPlayerId\":-1,\"createdAtTick\":-2,\"isCompleted\":false,\"completedAtTick\":-3},");
        sb.Append("{\"id\":2,\"title\":\"Плохая\",\"targetAmount\":0},{\"id\":1,\"title\":\"Дубль\",\"targetAmount\":10},null,");
        sb.Append("{\"id\":3,\"title\":\"Без ресурса\",\"kind\":1,\"itemId\":-1,\"targetAmount\":10}],");

        sb.Append("\"meetings\":[null,{\"id\":1,\"title\":\"\",\"description\":\"\",\"location\":\"\",");
        sb.Append("\"scheduledAtTick\":50,\"endsAtTick\":10,\"status\":99,\"score\":-1,\"rewardCredits\":-1,");
        sb.Append("\"rewardPoints\":-1,\"createdByPlayerId\":-1,\"createdAtTick\":-2,\"finishedAtTick\":5},");
        sb.Append("{\"id\":1,\"title\":\"Дубль\"}],");

        sb.Append("\"chat\":[");
        for (int i = 1; i <= 105; i++)
        {
            if (i > 1)
            {
                sb.Append(',');
            }

            sb.Append("{\"id\":");
            sb.Append(i);
            sb.Append(",\"authorPlayerId\":1,\"authorName\":\"\",\"tick\":-1,\"text\":\"m");
            sb.Append(i);
            sb.Append("\"}");
        }

        sb.Append(",{\"id\":106,\"authorPlayerId\":1,\"text\":\"   \"},");
        sb.Append("{\"id\":107,\"authorPlayerId\":1,\"authorName\":\"\",\"tick\":1,\"text\":\"");
        sb.Append(new string('t', 300));
        sb.Append("\"}],");
        sb.Append("\"nextInviteId\":-1,\"nextApplicationId\":0,\"nextGoalId\":-2,\"nextBaseId\":0,");
        sb.Append("\"nextMeetingId\":-1,\"nextChatId\":0},");

        sb.Append("{\"id\":2,\"tag\":\"wolF\",\"name\":\"Дубль тега\",\"members\":[{\"playerId\":20,\"role\":0}]},");
        sb.Append("{\"id\":3,\"tag\":\"BAD-TAG\",\"name\":\"Плохой тег\",\"members\":[{\"playerId\":21,\"role\":0}]},");
        sb.Append("{\"id\":4,\"tag\":\"DUPL\",\"name\":\"Дубль игрока\",\"members\":[{\"playerId\":1,\"role\":0}]},");
        sb.Append("{\"id\":5,\"tag\":\"good\",\"name\":\"Второй\",\"joinPolicy\":0,\"joinCode\":\"\",");
        sb.Append("\"members\":[{\"playerId\":10,\"displayName\":\"Десятый\",\"role\":4,\"joinedAtTick\":10}],");
        sb.Append("\"invites\":[{\"inviteId\":1,\"playerId\":1,\"displayName\":\"Лидер\",\"issuedAtTick\":10,\"expiresAtTick\":20}],");
        sb.Append("\"applications\":[{\"applicationId\":1,\"playerId\":1,\"displayName\":\"Лидер\"}]}");

        sb.Append("],\"wars\":[");
        sb.Append("{\"id\":1,\"attackerClanId\":1,\"defenderClanId\":5,\"startedAtTick\":-1,\"endsAtTick\":0,\"status\":99,");
        sb.Append("\"attackerScore\":-5,\"defenderScore\":999999999999,\"winnerClanId\":999,\"rewardCredits\":-1,");
        sb.Append("\"rewardPoints\":-1,\"finishedAtTick\":-2},");
        sb.Append("{\"id\":2,\"attackerClanId\":1,\"defenderClanId\":1,\"startedAtTick\":0,\"endsAtTick\":10,\"status\":0},");
        sb.Append("{\"id\":3,\"attackerClanId\":1,\"defenderClanId\":999,\"startedAtTick\":0,\"endsAtTick\":10,\"status\":0},");
        sb.Append("{\"id\":1,\"attackerClanId\":5,\"defenderClanId\":1,\"startedAtTick\":0,\"endsAtTick\":10,\"status\":0},");
        sb.Append("{\"id\":4,\"attackerClanId\":5,\"defenderClanId\":1,\"startedAtTick\":10,\"endsAtTick\":5,\"status\":0,");
        sb.Append("\"winnerClanId\":5,\"finishedAtTick\":99}]}");
        return sb.ToString();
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
