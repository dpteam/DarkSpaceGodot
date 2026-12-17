using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Cheats.SecretCodes;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SecretCodesStateTests
{
    [Fact]
    public void ToJson_IsDeterministicCamelCaseAndRoundTrips()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(123UL, "pilot");
        SecretCodeDefinition konami = controller.Catalog.Require("konami");
        for (int i = 0; i < konami.Steps.Count; i++)
        {
            double time = 1.0 + (i * 0.05);
            controller.Press(konami.Steps[i], time, context);
            controller.Release(konami.Steps[i], time);
        }

        Assert.Single(controller.FeedText("iddqd", 2.0, context));
        Assert.Single(controller.FeedText("IDDQD", 5.0, context));

        string json = SecretCodesState.ToJson(controller.State);
        string again = SecretCodesState.ToJson(controller.State);
        Assert.Equal(json, again);
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"worldSeed\": 123", json, StringComparison.Ordinal);
        Assert.Contains("\"achievementsDisabled\": true", json, StringComparison.Ordinal);
        Assert.Contains("\"redeemedCount\": 3", json, StringComparison.Ordinal);
        Assert.Contains("\"codeId\": \"konami\"", json, StringComparison.Ordinal);
        Assert.Contains("\"unlockedEffects\":", json, StringComparison.Ordinal);
        Assert.Contains("\"activeToggles\":", json, StringComparison.Ordinal);
        Assert.Contains("\"audit\":", json, StringComparison.Ordinal);
        Assert.Contains("\"gameSecond\":", json, StringComparison.Ordinal);
        Assert.Contains("\"effectKey\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"CodeId\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("discoveredCodes", json, StringComparison.Ordinal);

        SecretCodesState loaded = SecretCodesState.FromJson(json);
        Assert.Equal(2, loaded.DiscoveredCount);
        Assert.Equal(3, loaded.RedeemedCount);
        Assert.True(loaded.AchievementsDisabled);
        Assert.Equal(2, loaded.Find("IDDQD")!.RedeemCount);
        Assert.Equal(1.45, loaded.Find("konami")!.FirstRedeemedAtSeconds);
        Assert.Equal(5.0, loaded.Find("iddqd")!.LastRedeemedAtSeconds);
        Assert.Equal(3, loaded.Audit.Count);
        Assert.Empty(loaded.ActiveToggles);
        Assert.Equal(
            new[] { "theme_arcade_crt", "overlay_debug" },
            loaded.UnlockedEffects);
        Assert.Empty(loaded.Validate());
        Assert.Equal(json, SecretCodesState.ToJson(loaded));
    }

    [Fact]
    public void ActiveToggle_PersistsAcrossJsonRoundTrip()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(321UL, "pilot");
        Assert.Single(controller.FeedText("iddqd", 1.0, context));
        Assert.True(controller.State.IsEffectActive("overlay_debug"));

        string json = SecretCodesState.ToJson(controller.State);
        SecretCodesState loaded = SecretCodesState.FromJson(json);
        Assert.True(loaded.IsEffectActive("overlay_debug"));
        Assert.Equal(new[] { "overlay_debug" }, loaded.ActiveToggles);
        Assert.True(loaded.AchievementsDisabled);
        Assert.Empty(loaded.Validate());
        Assert.Equal(json, SecretCodesState.ToJson(loaded));
    }

    [Fact]
    public void FromJson_Schema0_MigratesLegacyDiscoveredCodes()
    {
        const string json = """
            {
              "schemaVersion": 0,
              "worldSeed": 77,
              "discoveredCodes": ["konami", "IDDQD", "unknown_code", "konami"]
            }
            """;

        SecretCodesState state = SecretCodesState.FromJson(json);
        Assert.Equal(1, state.SchemaVersion);
        Assert.Equal(77UL, state.WorldSeed);
        Assert.Null(state.DiscoveredCodes);
        Assert.Equal(2, state.DiscoveredCount);
        Assert.Equal("konami", state.Codes[0].CodeId);
        Assert.Equal("iddqd", state.Codes[1].CodeId);
        Assert.All(state.Codes, entry =>
        {
            Assert.Equal(1, entry.RedeemCount);
            Assert.Equal(0.0, entry.FirstRedeemedAtSeconds);
            Assert.Equal(0.0, entry.LastRedeemedAtSeconds);
        });
        Assert.Equal(new[] { "theme_arcade_crt", "overlay_debug" }, state.UnlockedEffects);
        Assert.True(state.AchievementsDisabled);
        Assert.Equal(2, state.RedeemedCount);
        Assert.Empty(state.ActiveToggles);
        Assert.Empty(state.Validate());

        string migrated = SecretCodesState.ToJson(state);
        Assert.DoesNotContain("discoveredCodes", migrated, StringComparison.Ordinal);
        Assert.Contains("\"schemaVersion\": 1", migrated, StringComparison.Ordinal);
        Assert.Equal(migrated, SecretCodesState.ToJson(SecretCodesState.FromJson(migrated)));
    }

    [Fact]
    public void FromJson_Schema0_CosmeticOnlyKeepsAchievementsClean()
    {
        SecretCodesState state = SecretCodesState.FromJson("""{"schemaVersion":0,"discoveredCodes":["konami"]}""");
        Assert.Equal(1, state.SchemaVersion);
        Assert.Single(state.Codes);
        Assert.False(state.AchievementsDisabled);
        Assert.Equal(new[] { "theme_arcade_crt" }, state.UnlockedEffects);
        Assert.Empty(state.Validate());
    }

    [Fact]
    public void FromJson_MinimalSchema1_NormalizesToValidEmptyState()
    {
        SecretCodesState state = SecretCodesState.FromJson("""{"schemaVersion":1}""");
        Assert.Equal(1, state.SchemaVersion);
        Assert.Equal(0, state.DiscoveredCount);
        Assert.Equal(0, state.RedeemedCount);
        Assert.False(state.AchievementsDisabled);
        Assert.Null(state.DiscoveredCodes);
        Assert.NotNull(state.Audit);
        Assert.Empty(state.Validate());
    }

    [Fact]
    public void FromJson_RejectsMalformedNewerAndNegativeSchemas()
    {
        string[] invalid =
        {
            string.Empty,
            "   ",
            "{bad json",
            "null",
            "[]",
            """{"schemaVersion": 2}""",
            """{"schemaVersion": -1}""",
            """{"schemaVersion": 99}""",
        };

        foreach (string json in invalid)
        {
            Assert.Throws<InvalidDataException>(() => SecretCodesState.FromJson(json));
            Assert.False(SecretCodesState.TryFromJson(json, out SecretCodesState? state));
            Assert.Null(state);
        }

        Assert.Throws<ArgumentNullException>(() => SecretCodesState.FromJson(null!));
        Assert.False(SecretCodesState.TryFromJson(null, out SecretCodesState? nullState));
        Assert.Null(nullState);
        Assert.Throws<ArgumentNullException>(() => SecretCodesState.ToJson(null!));
    }

    [Fact]
    public void Normalize_DropsUnknownMergesDuplicatesSortsAndRebuildsDerivedFields()
    {
        var raw = new SecretCodesState
        {
            SchemaVersion = 0,
            AchievementsDisabled = true,
            RedeemedCount = 999,
            Codes = new List<SecretCodeStateEntry>
            {
                new() { CodeId = "unknown", RedeemCount = 5, FirstRedeemedAtSeconds = 1.0, LastRedeemedAtSeconds = 2.0 },
                new() { CodeId = "xyzzy", RedeemCount = 2, FirstRedeemedAtSeconds = 5.0, LastRedeemedAtSeconds = 3.0 },
                new() { CodeId = "KONAMI", RedeemCount = 0, FirstRedeemedAtSeconds = -4.0, LastRedeemedAtSeconds = -1.0 },
                new() { CodeId = "xyzzy", RedeemCount = 3, FirstRedeemedAtSeconds = 1.0, LastRedeemedAtSeconds = 9.0 },
                null!,
            },
            UnlockedEffects = new List<string> { "bogus" },
            ActiveToggles = new List<string> { "bogus", "overlay_debug" },
            Audit = null!,
            DiscoveredCodes = new List<string> { "konami" },
        };

        raw.Normalize();

        Assert.Equal(1, raw.SchemaVersion);
        Assert.Equal(2, raw.DiscoveredCount);
        Assert.Equal("konami", raw.Codes[0].CodeId);
        Assert.Equal(1, raw.Codes[0].RedeemCount);
        Assert.Equal(0.0, raw.Codes[0].FirstRedeemedAtSeconds);
        Assert.Equal(0.0, raw.Codes[0].LastRedeemedAtSeconds);
        Assert.Equal("xyzzy", raw.Codes[1].CodeId);
        Assert.Equal(5, raw.Codes[1].RedeemCount);
        Assert.Equal(1.0, raw.Codes[1].FirstRedeemedAtSeconds);
        Assert.Equal(9.0, raw.Codes[1].LastRedeemedAtSeconds);
        Assert.Equal(6, raw.RedeemedCount);
        Assert.Equal(new[] { "theme_arcade_crt", "msg_xyzzy" }, raw.UnlockedEffects);
        Assert.Empty(raw.ActiveToggles);
        Assert.False(raw.AchievementsDisabled);
        Assert.Null(raw.DiscoveredCodes);
        Assert.NotNull(raw.Audit);
        Assert.Empty(raw.Validate());
    }

    [Fact]
    public void Validate_DetectsTamperedState()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(1UL, "pilot");
        Assert.Single(controller.FeedText("iddqd", 1.0, context));
        SecretCodesState baseline = controller.State.Clone();
        Assert.Empty(baseline.Validate());

        AssertInvalid(state => state.SchemaVersion = 2);
        AssertInvalid(state => state.DiscoveredCodes = new List<string> { "konami" });
        AssertInvalid(state => state.Codes.Add(new SecretCodeStateEntry
        {
            CodeId = "iddqd",
            RedeemCount = 1,
            FirstRedeemedAtSeconds = 1.0,
            LastRedeemedAtSeconds = 1.0,
        }));
        AssertInvalid(state => state.Codes[0]!.CodeId = "nope");
        AssertInvalid(state => state.Codes[0] = null!);
        AssertInvalid(state => state.Codes[0]!.RedeemCount = 0);
        AssertInvalid(state => state.Codes[0]!.FirstRedeemedAtSeconds = double.NaN);
        AssertInvalid(state => state.Codes[0]!.LastRedeemedAtSeconds = -1.0);
        AssertInvalid(state =>
        {
            state.Codes[0]!.FirstRedeemedAtSeconds = 5.0;
            state.Codes[0]!.LastRedeemedAtSeconds = 1.0;
        });
        AssertInvalid(state => state.RedeemedCount = 99);
        AssertInvalid(state => state.UnlockedEffects.Clear());
        AssertInvalid(state => state.UnlockedEffects.Add("bogus"));
        AssertInvalid(state => state.ActiveToggles.Add("not_unlocked"));
        AssertInvalid(state => state.ActiveToggles.Add("overlay_debug"));
        AssertInvalid(state => state.AchievementsDisabled = false);
        AssertInvalid(state => state.Audit = null!);
        AssertInvalid(state =>
        {
            state.Codes.Insert(0, new SecretCodeStateEntry
            {
                CodeId = "xyzzy",
                RedeemCount = 1,
                FirstRedeemedAtSeconds = 1.0,
                LastRedeemedAtSeconds = 1.0,
            });
        });

        AssertInvalid(state =>
        {
            // Нарушение порядка каталога: konami (индекс 0) после iddqd (индекс 2).
            state.Codes.Add(new SecretCodeStateEntry
            {
                CodeId = "konami",
                RedeemCount = 1,
                FirstRedeemedAtSeconds = 1.0,
                LastRedeemedAtSeconds = 1.0,
            });
        });
    }

    [Fact]
    public void Clone_IsIndependentDeepCopy()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(2UL, "pilot");
        Assert.Single(controller.FeedText("iddqd", 1.0, context));
        SecretCodesState original = controller.State;
        string originalJson = SecretCodesState.ToJson(original);

        SecretCodesState clone = original.Clone();
        clone.Codes[0].RedeemCount = 50;
        clone.UnlockedEffects.Clear();
        clone.ActiveToggles.Clear();
        clone.Audit.Record(new SecretCodeAuditDraft(
            9.0,
            "konami",
            SecretCodeKind.Sequence,
            true,
            SecretCodeDenialReason.None,
            SecretEffectKind.UiTheme,
            "theme_arcade_crt",
            "manual",
            2UL,
            "clone"));

        Assert.Equal(originalJson, SecretCodesState.ToJson(original));
        Assert.Equal(1, original.Audit.Count);
        Assert.Equal(1, original.Codes[0].RedeemCount);
        Assert.True(original.IsEffectActive("overlay_debug"));
    }

    [Fact]
    public void AuditLog_RecordsSearchesClonesAndRoundTrips()
    {
        var log = new SecretCodeAuditLog();
        SecretCodeAuditEntry first = log.Record(new SecretCodeAuditDraft(
            1.5,
            "konami",
            SecretCodeKind.Sequence,
            true,
            SecretCodeDenialReason.None,
            SecretEffectKind.UiTheme,
            "theme_arcade_crt",
            "result=ok;first",
            42UL,
            "pilot"));
        SecretCodeAuditEntry second = log.Record(new SecretCodeAuditDraft(
            2.0,
            "konami",
            SecretCodeKind.Sequence,
            false,
            SecretCodeDenialReason.OnCooldown,
            SecretEffectKind.UiTheme,
            "theme_arcade_crt",
            "denied=OnCooldown",
            42UL,
            "pilot"));
        SecretCodeAuditEntry third = log.Record(new SecretCodeAuditDraft(
            3.0,
            "iddqd",
            SecretCodeKind.TypedWord,
            true,
            SecretCodeDenialReason.OnCooldown,
            SecretEffectKind.DebugOverlayToggle,
            "overlay_debug",
            "  detail  ",
            42UL,
            "pilot"));

        Assert.Equal(1L, first.Sequence);
        Assert.Equal(2L, second.Sequence);
        Assert.Equal(3L, third.Sequence);
        Assert.Equal(4L, log.NextSequence);
        Assert.Equal(3, log.Count);
        Assert.Same(third, log.Last);
        Assert.Equal(SecretCodeDenialReason.None, third.Reason);
        Assert.Equal("detail", third.Detail);
        Assert.Equal(2, log.Find("konami").Count);
        Assert.Single(log.Find("IDDQD"));
        Assert.Empty(log.Find("nope"));
        Assert.Empty(log.Validate());

        string json = SecretCodeAuditLog.ToJson(log);
        Assert.Equal(json, SecretCodeAuditLog.ToJson(log));
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"nextSequence\": 4", json, StringComparison.Ordinal);
        Assert.Contains("\"codeId\": \"konami\"", json, StringComparison.Ordinal);
        SecretCodeAuditLog loaded = SecretCodeAuditLog.FromJson(json);
        Assert.Equal(json, SecretCodeAuditLog.ToJson(loaded));
        Assert.Equal(3, loaded.Count);
        Assert.Empty(loaded.Validate());

        SecretCodeAuditLog clone = log.Clone();
        clone.Record(new SecretCodeAuditDraft(
            4.0,
            "xyzzy",
            SecretCodeKind.TypedWord,
            true,
            SecretCodeDenialReason.None,
            SecretEffectKind.SecretMessage,
            "msg_xyzzy",
            "ok",
            42UL,
            "pilot"));
        Assert.Equal(3, log.Count);
        Assert.Equal(4, clone.Count);

        log.Clear();
        Assert.Equal(0, log.Count);
        Assert.Null(log.Last);
        Assert.Equal(1L, log.NextSequence);
    }

    [Fact]
    public void AuditLog_RotatesAtCapacityAndNormalizesInvalidEntries()
    {
        var log = new SecretCodeAuditLog();
        for (int i = 0; i < SecretCodeAuditLog.MaxEntries + 5; i++)
        {
            log.Record(new SecretCodeAuditDraft(
                i,
                "konami",
                SecretCodeKind.Sequence,
                true,
                SecretCodeDenialReason.None,
                SecretEffectKind.UiTheme,
                "theme_arcade_crt",
                "ok",
                1UL,
                "pilot"));
        }

        Assert.Equal(SecretCodeAuditLog.MaxEntries, log.Count);
        Assert.Equal(6L, log.Entries[0].Sequence);
        Assert.Equal(SecretCodeAuditLog.MaxEntries + 5L, log.Entries[^1].Sequence);
        Assert.Equal(SecretCodeAuditLog.MaxEntries + 6L, log.NextSequence);

        log.Normalize();
        Assert.Equal(SecretCodeAuditLog.MaxEntries, log.Count);
        Assert.Equal(1L, log.Entries[0].Sequence);
        Assert.Equal(SecretCodeAuditLog.MaxEntries, log.Entries[^1].Sequence);
        Assert.Equal(SecretCodeAuditLog.MaxEntries + 1L, log.NextSequence);
        Assert.Empty(log.Validate());

        var dirty = new SecretCodeAuditLog
        {
            SchemaVersion = 0,
            NextSequence = 0,
            Entries = new List<SecretCodeAuditEntry>
            {
                null!,
                new() { Sequence = 5, CodeId = "  ", CodeKind = SecretCodeKind.Sequence, Allowed = true },
                new() { Sequence = 4, CodeId = "konami", CodeKind = SecretCodeKind.Unknown, Allowed = true },
                new() { Sequence = 3, CodeId = "iddqd", CodeKind = SecretCodeKind.TypedWord, Allowed = false, Reason = SecretCodeDenialReason.None, GameSecond = double.NaN },
                new() { Sequence = 2, CodeId = "konami", CodeKind = SecretCodeKind.Sequence, Allowed = true, Reason = SecretCodeDenialReason.OnCooldown, GameSecond = -5.0, EffectKind = (SecretEffectKind)99 },
                new() { Sequence = 2, CodeId = "xyzzy", CodeKind = SecretCodeKind.TypedWord, Allowed = true, Reason = SecretCodeDenialReason.None, GameSecond = 2.0 },
            },
        };

        dirty.Normalize();
        Assert.Equal(1, dirty.SchemaVersion);
        Assert.Equal(3, dirty.Count);
        Assert.Equal(1L, dirty.Entries[0].Sequence);
        Assert.Equal("konami", dirty.Entries[0].CodeId);
        Assert.Equal(0.0, dirty.Entries[0].GameSecond);
        Assert.Equal(SecretCodeDenialReason.None, dirty.Entries[0].Reason);
        Assert.Equal(SecretEffectKind.None, dirty.Entries[0].EffectKind);
        Assert.Equal(2L, dirty.Entries[1].Sequence);
        Assert.Equal("xyzzy", dirty.Entries[1].CodeId);
        Assert.Equal(3L, dirty.Entries[2].Sequence);
        Assert.Equal("iddqd", dirty.Entries[2].CodeId);
        Assert.All(dirty.Entries, entry => Assert.True(entry.Sequence >= 1));
        Assert.All(dirty.Entries.Where(entry => !entry.Allowed), entry => Assert.NotEqual(SecretCodeDenialReason.None, entry.Reason));
        Assert.Equal(4L, dirty.NextSequence);
        Assert.Empty(dirty.Validate());
    }

    [Fact]
    public void AuditLog_RejectsMalformedAndNewerSchema()
    {
        SecretCodeAuditLog log = new();
        log.Record(new SecretCodeAuditDraft(
            1.0,
            "konami",
            SecretCodeKind.Sequence,
            true,
            SecretCodeDenialReason.None,
            SecretEffectKind.UiTheme,
            "theme_arcade_crt",
            "ok",
            1UL,
            "pilot"));
        string json = SecretCodeAuditLog.ToJson(log);
        string newer = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => SecretCodeAuditLog.FromJson(newer));
        Assert.False(SecretCodeAuditLog.TryFromJson(newer, out SecretCodeAuditLog? parsed));
        Assert.Null(parsed);

        foreach (string invalid in new[] { string.Empty, "  ", "{bad", "null", "[]" })
        {
            Assert.Throws<InvalidDataException>(() => SecretCodeAuditLog.FromJson(invalid));
            Assert.False(SecretCodeAuditLog.TryFromJson(invalid, out _));
        }

        Assert.Throws<ArgumentNullException>(() => SecretCodeAuditLog.FromJson(null!));
        Assert.False(SecretCodeAuditLog.TryFromJson(null, out _));
    }

    private static void AssertInvalid(Action<SecretCodesState> mutate)
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(1UL, "pilot");
        Assert.Single(controller.FeedText("iddqd", 1.0, context));
        SecretCodesState copy = controller.State.Clone();
        mutate(copy);
        Assert.NotEmpty(copy.Validate());
    }
}
