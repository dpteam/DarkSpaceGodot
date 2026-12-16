using System;
using DarkSpace.Core.Clans;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты модели клана: тег, эмблема, создание, уникальность, роспуск и детерминизм кодов.</summary>
public sealed class ClanModelTests
{
    [Theory]
    [InlineData("ab", "AB")]
    [InlineData("  a1 ", "A1")]
    [InlineData("арх", "АРХ")]
    [InlineData("ёж2", "ЁЖ2")]
    [InlineData("Z9", "Z9")]
    public void TagRules_NormalizeValidTags(string input, string expected)
    {
        Assert.True(ClanTagRules.TryNormalize(input, out string normalized));
        Assert.Equal(expected, normalized);
        Assert.True(ClanTagRules.IsValid(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("ABCDEF")]
    [InlineData("A B")]
    [InlineData("A-B")]
    [InlineData("A_B")]
    [InlineData("A!")]
    public void TagRules_RejectInvalidTags(string? input)
    {
        Assert.False(ClanTagRules.TryNormalize(input, out string normalized));
        Assert.Equal(string.Empty, normalized);
        Assert.False(ClanTagRules.IsValid(input));
    }

    [Theory]
    [InlineData("#abc", "#AABBCC")]
    [InlineData("abc", "#AABBCC")]
    [InlineData("#C0ffee", "#C0FFEE")]
    [InlineData("123456", "#123456")]
    public void ColorRules_NormalizeHex(string input, string expected)
    {
        Assert.True(ClanColorRules.TryNormalize(input, out string normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("##123456")]
    public void ColorRules_RejectInvalidHex(string? input)
    {
        Assert.False(ClanColorRules.TryNormalize(input, out _));
    }

    [Fact]
    public void Emblem_TryCreate_NormalizesAndValidates()
    {
        Assert.True(ClanEmblem.TryCreate(" ⚔ ", "#abc", "123456", "  За Архитектора!  ", out ClanEmblem? emblem, out ClanErrorCode error));
        Assert.Equal(ClanErrorCode.None, error);
        Assert.NotNull(emblem);
        Assert.Equal("⚔", emblem!.Glyph);
        Assert.Equal("#AABBCC", emblem.PrimaryColor);
        Assert.Equal("#123456", emblem.SecondaryColor);
        Assert.Equal("За Архитектора!", emblem.Motto);

        Assert.False(ClanEmblem.TryCreate("", "#abc", "#def", null, out _, out error));
        Assert.Equal(ClanErrorCode.EmblemInvalid, error);
        Assert.False(ClanEmblem.TryCreate("ab cd", "#abc", "#def", null, out _, out error));
        Assert.Equal(ClanErrorCode.EmblemInvalid, error);
        Assert.False(ClanEmblem.TryCreate("★", "nope", "#def", null, out _, out error));
        Assert.Equal(ClanErrorCode.EmblemInvalid, error);
        Assert.False(ClanEmblem.TryCreate("★", "#abc", "#def", new string('я', ClanRules.MaxMottoLength + 1), out _, out error));
        Assert.Equal(ClanErrorCode.MottoInvalid, error);
    }

    [Fact]
    public void CreateClan_InitializesLeaderProfileAndDefaults()
    {
        ClanSystem system = new(0x51A7UL);
        ClanEmblem emblem = ClanTestKit.Emblem("⚔", "#112233", "#445566", "Не отступать");
        ClanResult<ClanState> result = system.CreateClan(
            leaderPlayerId: 1,
            leaderName: "  Капитан  ",
            tag: "wolf",
            name: "  Волчья стая  ",
            kind: ClanKind.Order,
            emblem: emblem,
            description: "  Орден тихих рейсов  ",
            gameTick: 500,
            joinPolicy: ClanJoinPolicy.Application);

        Assert.True(result.Success, result.Message);
        Assert.Equal(ClanErrorCode.None, result.Code);
        ClanState clan = Assert.IsType<ClanState>(result.Value);
        Assert.Equal(1, clan.Id);
        Assert.Equal("WOLF", clan.Tag);
        Assert.Equal("Волчья стая", clan.Name);
        Assert.Equal(ClanKind.Order, clan.Kind);
        Assert.Equal("⚔", clan.Emblem.Glyph);
        Assert.Equal("#112233", clan.Emblem.PrimaryColor);
        Assert.Equal("#445566", clan.Emblem.SecondaryColor);
        Assert.Equal("Не отступать", clan.Emblem.Motto);
        Assert.Equal("Орден тихих рейсов", clan.Description);
        Assert.Equal(500L, clan.CreatedAtTick);
        Assert.Equal(ClanJoinPolicy.Application, clan.JoinPolicy);
        Assert.Equal(ClanRules.BaseMemberLimit, clan.MemberLimit);
        Assert.Equal(ClanRules.BaseStorageSlots, clan.StorageCapacitySlots);
        Assert.Equal(ClanRules.BaseStorageWeightKg, clan.StorageMaxWeightKg);
        Assert.Equal(0L, clan.Treasury.Credits);
        Assert.Empty(clan.Treasury.Resources);
        Assert.Empty(clan.Treasury.Journal);
        Assert.Equal(0L, clan.Points);
        Assert.Equal("Община", clan.Rank.Title);

        ClanMember leader = Assert.IsType<ClanMember>(clan.Leader);
        Assert.Equal(1, leader.PlayerId);
        Assert.Equal("Капитан", leader.DisplayName);
        Assert.Equal(ClanRole.Leader, leader.Role);
        Assert.Equal(500L, leader.JoinedAtTick);
        Assert.Equal(500L, leader.LastSeenTick);
        Assert.True(leader.IsOnline);
        Assert.Single(clan.Members);

        Assert.True(ClanJoinCodes.IsValidCode(clan.JoinCode));
        Assert.Equal(ClanRules.JoinCodeLength, clan.JoinCode.Length);
        Assert.NotEqual(0UL, clan.Seed);

        Assert.Same(clan, system.FindClanById(1));
        Assert.Same(clan, system.FindClanByTag(" wolf "));
        Assert.Same(clan, system.FindClanByPlayer(1));
        Assert.Same(clan, system.FindClanByJoinCode(clan.JoinCode.ToLowerInvariant()));
        Assert.Equal(1, system.Registry.ClanCount);
        Assert.Equal(500L, system.CurrentTick);
        Assert.Equal(2L, system.Registry.NextClanId);
    }

    [Fact]
    public void CreateClan_ValidatesArgumentsAndRejectsBadFields()
    {
        ClanSystem system = new(7UL);
        ClanEmblem good = ClanTestKit.Emblem();

        Assert.Equal(ClanErrorCode.InvalidParameter, system.CreateClan(0, "Л", "AB", "Клан", ClanKind.Order, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.PlayerNameInvalid, system.CreateClan(1, " ", "AB", "Клан", ClanKind.Order, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.PlayerNameInvalid, system.CreateClan(1, new string('x', 33), "AB", "Клан", ClanKind.Order, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.TagInvalid, system.CreateClan(1, "Л", "A", "Клан", ClanKind.Order, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.TagInvalid, system.CreateClan(1, "Л", "A-B", "Клан", ClanKind.Order, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.NameInvalid, system.CreateClan(1, "Л", "AB", "A", ClanKind.Order, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.NameInvalid, system.CreateClan(1, "Л", "AB", new string('Я', 41), ClanKind.Order, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.CreateClan(1, "Л", "AB", "Клан", (ClanKind)99, good, null, 1).Code);
        Assert.Equal(ClanErrorCode.InvalidParameter, system.CreateClan(1, "Л", "AB", "Клан", ClanKind.Order, good, null, 1, (ClanJoinPolicy)99).Code);
        Assert.Equal(ClanErrorCode.EmblemInvalid, system.CreateClan(1, "Л", "AB", "Клан", ClanKind.Order, new ClanEmblem("", "#fff", "#000"), null, 1).Code);
        Assert.Equal(ClanErrorCode.MottoInvalid, system.CreateClan(1, "Л", "AB", "Клан", ClanKind.Order, new ClanEmblem("★", "#fff", "#000", new string('м', 81)), null, 1).Code);
        Assert.Equal(ClanErrorCode.DescriptionInvalid, system.CreateClan(1, "Л", "AB", "Клан", ClanKind.Order, good, new string('д', 401), 1).Code);
        Assert.Equal(0, system.Registry.ClanCount);
        Assert.Equal(0L, system.CurrentTick);
    }

    [Fact]
    public void CreateClan_DefaultEmblem_AndDuplicateTagOrLeaderRejected()
    {
        ClanSystem system = new(9UL);
        ClanResult<ClanState> first = system.CreateClan(1, "Л", "AB", "Первый", ClanKind.Parish, null, null, 10, ClanJoinPolicy.Open);
        Assert.True(first.Success, first.Message);
        Assert.Equal("★", first.Value!.Emblem.Glyph);
        Assert.Equal(ClanColorRules.DefaultPrimaryColor, first.Value.Emblem.PrimaryColor);
        Assert.Equal(ClanColorRules.DefaultSecondaryColor, first.Value.Emblem.SecondaryColor);

        ClanResult<ClanState> duplicateTag = system.CreateClan(2, "Второй", "ab", "Второй клан", ClanKind.Order, null, null, 11);
        Assert.False(duplicateTag.Success);
        Assert.Equal(ClanErrorCode.TagTaken, duplicateTag.Code);
        Assert.False(string.IsNullOrWhiteSpace(duplicateTag.Message));

        ClanResult<ClanState> sameLeader = system.CreateClan(1, "Л", "CD", "Третий", ClanKind.Order, null, null, 12);
        Assert.False(sameLeader.Success);
        Assert.Equal(ClanErrorCode.AlreadyInClan, sameLeader.Code);
        Assert.Equal(1, system.Registry.ClanCount);
    }

    [Fact]
    public void JoinCodes_AreDeterministicAndValid()
    {
        string a = ClanJoinCodes.Generate(42UL, 1, 0, 0);
        string b = ClanJoinCodes.Generate(42UL, 1, 0, 0);
        Assert.Equal(a, b);
        Assert.True(ClanJoinCodes.IsValidCode(a));
        Assert.NotEqual(a, ClanJoinCodes.Generate(42UL, 1, 1, 0));
        Assert.NotEqual(a, ClanJoinCodes.Generate(42UL, 1, 0, 1));
        Assert.NotEqual(a, ClanJoinCodes.Generate(43UL, 1, 0, 0));
        Assert.True(ClanJoinCodes.TryNormalizeInput("  ab2c3d ", out string normalized));
        Assert.Equal("AB2C3D", normalized);
        Assert.False(ClanJoinCodes.IsValidCode("AB2C3"));
        Assert.False(ClanJoinCodes.IsValidCode("AB2C30"));
        Assert.False(ClanJoinCodes.IsValidCode("ab2c3d"));
    }

    [Fact]
    public void SameSeed_ProducesIdenticalClanAndJson_DifferentSeedDiffersInCode()
    {
        ClanSystem first = new(12345UL);
        ClanSystem second = new(12345UL);
        ClanResult<ClanState> a = first.CreateClan(1, "Лид", "STAR", "Звёздные", ClanKind.Brotherhood, ClanTestKit.Emblem(), "Описание", 100);
        ClanResult<ClanState> b = second.CreateClan(1, "Лид", "STAR", "Звёздные", ClanKind.Brotherhood, ClanTestKit.Emblem(), "Описание", 100);

        Assert.True(a.Success && b.Success);
        Assert.Equal(a.Value!.JoinCode, b.Value!.JoinCode);
        Assert.Equal(a.Value.Seed, b.Value.Seed);
        Assert.Equal(first.ToJson(), second.ToJson());

        ClanSystem other = new(54321UL);
        ClanResult<ClanState> c = other.CreateClan(1, "Лид", "STAR", "Звёздные", ClanKind.Brotherhood, ClanTestKit.Emblem(), "Описание", 100);
        Assert.True(c.Success);
        Assert.NotEqual(a.Value.JoinCode, c.Value!.JoinCode);
        Assert.NotEqual(a.Value.Seed, c.Value.Seed);
    }

    [Fact]
    public void DisbandClan_RequiresLeader_RemovesClanAndFreesTag()
    {
        ClanSystem system = new(5UL);
        ClanState clan = ClanTestKit.CreateClan(system, leaderId: 1, tag: "FREE", policy: ClanJoinPolicy.Open, tick: 10);
        ClanMember member = ClanTestKit.AddMember(system, clan.Id, 2, tick: 20, role: ClanRole.Officer);
        Assert.Equal(ClanRole.Officer, member.Role);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.DisbandClan(2, clan.Id, 30).Code);
        Assert.NotNull(system.FindClanById(clan.Id));

        Assert.True(system.DisbandClan(1, clan.Id, 40).Success);
        Assert.Null(system.FindClanById(clan.Id));
        Assert.Null(system.FindClanByPlayer(1));
        Assert.Null(system.FindClanByPlayer(2));
        Assert.Equal(0, system.Registry.ClanCount);
        Assert.Equal(40L, system.CurrentTick);

        ClanResult<ClanState> reused = system.CreateClan(2, "Новый", "FREE", "Возрождённые", ClanKind.Order, null, null, 50);
        Assert.True(reused.Success, reused.Message);
        Assert.Equal(2, reused.Value!.Id);
    }

    [Fact]
    public void ProfileAndEmblem_CanBeEditedByOfficer_NotByFighter()
    {
        ClanSystem system = new(11UL);
        ClanState clan = ClanTestKit.CreateClan(system, leaderId: 1, tag: "EDIT", policy: ClanJoinPolicy.Open);
        ClanTestKit.AddMember(system, clan.Id, 2);
        ClanTestKit.AddMember(system, clan.Id, 3);
        Assert.True(system.SetMemberRole(1, clan.Id, 2, ClanRole.Officer, 20).Success);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.UpdateIdentity(3, clan.Id, "Новое имя", ClanKind.Order, null, 30).Code);
        Assert.Equal(ClanErrorCode.PermissionDenied, system.UpdateEmblem(3, clan.Id, ClanTestKit.Emblem(), 30).Code);

        Assert.True(system.UpdateIdentity(2, clan.Id, "Новое имя", ClanKind.Syndicate, "Новое описание", 30).Success);
        Assert.Equal("Новое имя", clan.Name);
        Assert.Equal(ClanKind.Syndicate, clan.Kind);
        Assert.Equal("Новое описание", clan.Description);

        Assert.True(system.UpdateEmblem(2, clan.Id, ClanTestKit.Emblem("✦", "#aabbcc", "000", "Новый девиз"), 31).Success);
        Assert.Equal("✦", clan.Emblem.Glyph);
        Assert.Equal("#AABBCC", clan.Emblem.PrimaryColor);
        Assert.Equal("#000000", clan.Emblem.SecondaryColor);
        Assert.Equal("Новый девиз", clan.Emblem.Motto);

        Assert.Equal(ClanErrorCode.NameInvalid, system.UpdateIdentity(2, clan.Id, "A", ClanKind.Order, null, 32).Code);
        Assert.Equal(ClanErrorCode.DescriptionInvalid, system.UpdateIdentity(2, clan.Id, "Имя", ClanKind.Order, new string('x', 401), 32).Code);
        Assert.Equal(ClanErrorCode.EmblemInvalid, system.UpdateEmblem(2, clan.Id, new ClanEmblem("★", "zzz", "#fff"), 32).Code);
        Assert.Equal(1001L, system.CurrentTick);

        Assert.Equal(ClanErrorCode.PermissionDenied, system.SetJoinPolicy(2, clan.Id, ClanJoinPolicy.Closed, 33).Code);
        Assert.True(system.SetJoinPolicy(1, clan.Id, ClanJoinPolicy.Closed, 34).Success);
        Assert.Equal(ClanJoinPolicy.Closed, clan.JoinPolicy);
    }
}

/// <summary>Общие хелперы тестов кланового модуля (без запрещённых API).</summary>
internal static class ClanTestKit
{
    public const long Tick = 1000L;

    public static ClanEmblem Emblem(
        string glyph = "★",
        string primary = "#C8A24A",
        string secondary = "#1E2430",
        string motto = "За Архитектора")
        => new(glyph, primary, secondary, motto);

    public static ClanState CreateClan(
        ClanSystem system,
        int leaderId = 1,
        string tag = "WOLF",
        string name = "Волчья стая",
        ClanJoinPolicy policy = ClanJoinPolicy.Application,
        long tick = Tick,
        ClanKind kind = ClanKind.Order,
        string leaderName = "Лидер")
    {
        ClanResult<ClanState> result = system.CreateClan(
            leaderId,
            leaderName,
            tag,
            name,
            kind,
            Emblem(),
            "Тестовый клан",
            tick,
            policy);
        Assert.True(result.Success, result.Message);
        return result.Value!;
    }

    public static ClanMember AddMember(
        ClanSystem system,
        long clanId,
        int playerId,
        string name = "Участник",
        long tick = Tick + 1,
        ClanRole? role = null)
    {
        ClanState clan = system.FindClanById(clanId) ?? throw new InvalidOperationException("Клан не найден.");
        ClanMember? leader = clan.Leader;
        Assert.NotNull(leader);
        if (clan.JoinPolicy != ClanJoinPolicy.Open)
        {
            Assert.True(system.SetJoinPolicy(leader!.PlayerId, clanId, ClanJoinPolicy.Open, tick).Success);
        }

        ClanResult<ClanMember> joined = system.JoinOpenClan(playerId, name, clanId, tick);
        Assert.True(joined.Success, joined.Message);
        if (role is { } targetRole && targetRole != ClanRole.Novice)
        {
            ClanResult roleResult = system.SetMemberRole(leader!.PlayerId, clanId, playerId, targetRole, tick + 1);
            Assert.True(roleResult.Success, roleResult.Message);
        }

        return joined.Value!;
    }
}
