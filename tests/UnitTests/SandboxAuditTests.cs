using System;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxAuditTests
{
    [Fact]
    public void Record_StoresFieldsAndIncrementsSequence()
    {
        var log = new SandboxAuditLog();

        SandboxAuditEntry first = log.Record(new SandboxAuditDraft(
            10L,
            PlayerRole.Host,
            SandboxOperationKind.Enable,
            "host-1",
            "Хост",
            true,
            SandboxDenialReason.None,
            "включение песочницы",
            "rules=1",
            777UL,
            "0123456789abcdef0123456789abcdef",
            SandboxFeature.FreeCredits,
            "AB12"));
        SandboxAuditEntry second = log.Record(new SandboxAuditDraft(
            11L,
            PlayerRole.Admin,
            SandboxOperationKind.GrantCredits,
            "admin-2",
            "Админ",
            false,
            SandboxDenialReason.LimitExceeded,
            "превышен лимит",
            "amount=999999",
            777UL,
            "0123456789abcdef0123456789abcdef"));

        Assert.Equal(1L, first.Sequence);
        Assert.Equal(2L, second.Sequence);
        Assert.Equal(3L, log.NextSequence);
        Assert.Equal(2, log.Count);
        Assert.Same(second, log.Last);
        Assert.True(first.Allowed);
        Assert.Equal(SandboxFeature.FreeCredits, first.Feature);
        Assert.Equal("AB12", first.RoomCode);
        Assert.False(second.Allowed);
        Assert.Equal(SandboxDenialReason.LimitExceeded, second.Reason);
    }

    [Fact]
    public void Record_RotatesOldestAtCapacity()
    {
        var log = new SandboxAuditLog();

        for (int i = 0; i < SandboxAuditLog.MaxEntries + 5; i++)
        {
            log.Record(new SandboxAuditDraft(
                i,
                PlayerRole.Player,
                SandboxOperationKind.AuditWrite,
                "id",
                "Игрок",
                true,
                SandboxDenialReason.None,
                "запись",
                "detail",
                1UL,
                string.Empty));
        }

        Assert.Equal(SandboxAuditLog.MaxEntries, log.Count);
        Assert.Equal(6L, log.Entries[0].Sequence);
        Assert.Equal(SandboxAuditLog.MaxEntries + 5L, log.Entries[^1].Sequence);
        Assert.Equal(SandboxAuditLog.MaxEntries + 6L, log.NextSequence);
    }

    [Fact]
    public void Json_RoundTripIsDeterministicAndCultureInvariant()
    {
        var log = new SandboxAuditLog();
        log.Record(new SandboxAuditDraft(
            5L,
            PlayerRole.Developer,
            SandboxOperationKind.SpawnShip,
            "dev",
            "Разработчик",
            true,
            SandboxDenialReason.None,
            "спавн для QA",
            "ship=scout;count=1",
            99UL,
            "fedcba9876543210fedcba9876543210",
            SandboxFeature.SpawnShips));

        string json = SandboxAuditLog.ToJson(log);
        SandboxAuditLog restored = SandboxAuditLog.FromJson(json);
        string restoredJson = SandboxAuditLog.ToJson(restored);

        Assert.Equal(json, restoredJson);
        Assert.Equal(1, restored.Count);
        Assert.Equal(1L, restored.Entries[0].Sequence);
        Assert.DoesNotContain("\"count\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"last\"", json, StringComparison.Ordinal);
        Assert.Contains("\"gameSecond\": 5", json, StringComparison.Ordinal);

        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUi = CultureInfo.CurrentUICulture;
        try
        {
            foreach (string name in new[] { "ru-RU", "en-US", "de-DE" })
            {
                var culture = new CultureInfo(name);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                Assert.Equal(json, SandboxAuditLog.ToJson(log));
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }

    [Fact]
    public void Json_RejectsBrokenAndFutureData()
    {
        var log = new SandboxAuditLog();
        log.Record(new SandboxAuditDraft(
            1L,
            PlayerRole.Player,
            SandboxOperationKind.AuditWrite,
            "id",
            "Игрок",
            true,
            SandboxDenialReason.None,
            "запись",
            "detail",
            1UL,
            string.Empty));

        string json = SandboxAuditLog.ToJson(log);
        string future = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);

        Assert.Throws<ArgumentNullException>(() => SandboxAuditLog.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => SandboxAuditLog.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SandboxAuditLog.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => SandboxAuditLog.FromJson("{"));
        Assert.Throws<InvalidDataException>(() => SandboxAuditLog.FromJson(future));
        Assert.False(SandboxAuditLog.TryFromJson(null, out _));
        Assert.False(SandboxAuditLog.TryFromJson("{", out _));
        Assert.False(SandboxAuditLog.TryFromJson(future, out _));
    }

    [Fact]
    public void Normalize_DropsInvalidEntriesAndRenumbers()
    {
        var log = new SandboxAuditLog
        {
            Entries =
            {
                new SandboxAuditEntry
                {
                    Sequence = 10,
                    GameSecond = 5,
                    ActorId = "b",
                    ActorName = "B",
                    Role = PlayerRole.Player,
                    Operation = SandboxOperationKind.AuditWrite,
                    Allowed = true,
                    Reason = SandboxDenialReason.None,
                },
                new SandboxAuditEntry
                {
                    Sequence = 5,
                    GameSecond = 1,
                    ActorId = "a",
                    ActorName = "A",
                    Role = PlayerRole.Host,
                    Operation = SandboxOperationKind.Enable,
                    Allowed = true,
                    Reason = SandboxDenialReason.None,
                },
                new SandboxAuditEntry
                {
                    Sequence = 7,
                    Role = (PlayerRole)99,
                    Operation = SandboxOperationKind.Enable,
                    Reason = SandboxDenialReason.None,
                },
                new SandboxAuditEntry
                {
                    Sequence = 8,
                    Role = PlayerRole.Player,
                    Operation = (SandboxOperationKind)999,
                    Reason = SandboxDenialReason.None,
                },
                new SandboxAuditEntry
                {
                    Sequence = 9,
                    Role = PlayerRole.Player,
                    Operation = SandboxOperationKind.Enable,
                    Reason = (SandboxDenialReason)999,
                },
            },
        };

        log.Normalize();

        Assert.Equal(2, log.Count);
        Assert.Equal(1L, log.Entries[0].Sequence);
        Assert.Equal("a", log.Entries[0].ActorId);
        Assert.Equal(2L, log.Entries[1].Sequence);
        Assert.Equal("b", log.Entries[1].ActorId);
        Assert.Equal(3L, log.NextSequence);
    }
}