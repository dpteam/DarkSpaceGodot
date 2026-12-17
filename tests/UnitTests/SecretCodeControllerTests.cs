using System;
using System.Collections.Generic;
using DarkSpace.Core.Cheats.SecretCodes;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SecretCodeControllerTests
{
    [Fact]
    public void SinglePlayer_Konami_UnlocksUiThemeAndAudits()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(42UL, "pilot-1");
        SecretCodeDefinition konami = controller.Catalog.Require("konami");

        SecretCodeRedemption? redemption = PressSteps(controller, konami, 1.0, context);

        Assert.NotNull(redemption);
        Assert.True(redemption!.Accepted);
        Assert.Equal("konami", redemption.CodeId);
        Assert.Equal(SecretCodeKind.Sequence, redemption.Kind);
        Assert.True(redemption.FirstDiscovery);
        Assert.Equal(SecretCodeDenialReason.None, redemption.Reason);
        Assert.NotNull(redemption.Effect);
        Assert.Equal(SecretEffectKind.UiTheme, redemption.Effect!.Kind);
        Assert.Equal("theme_arcade_crt", redemption.Effect.Key);
        Assert.False(redemption.Effect.IsToggle);
        Assert.True(redemption.Effect.ToggleEnabled);
        Assert.False(redemption.Effect.DisablesAchievements);
        Assert.True(redemption.Effect.FirstUnlock);

        SecretCodesState state = controller.State;
        Assert.Equal(1, state.DiscoveredCount);
        Assert.True(state.IsDiscovered("KONAMI"));
        Assert.True(state.IsEffectUnlocked("theme_arcade_crt"));
        Assert.False(state.IsEffectActive("theme_arcade_crt"));
        Assert.False(state.AchievementsDisabled);
        Assert.Equal(1, state.RedeemedCount);
        Assert.Equal(42UL, state.WorldSeed);
        Assert.Empty(state.Validate());

        SecretCodeAuditEntry audit = Assert.Single(controller.Audit.Snapshot());
        Assert.Equal(1L, audit.Sequence);
        Assert.Equal("konami", audit.CodeId);
        Assert.True(audit.Allowed);
        Assert.Equal(SecretCodeDenialReason.None, audit.Reason);
        Assert.Equal(SecretEffectKind.UiTheme, audit.EffectKind);
        Assert.Equal("theme_arcade_crt", audit.EffectKey);
        Assert.Equal(42UL, audit.WorldSeed);
        Assert.Equal("pilot-1", audit.ActorId);
        Assert.Contains("first", audit.Detail, StringComparison.Ordinal);
        Assert.Contains("effect=theme_arcade_crt", audit.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Eligibility_MultiplayerDisabledAndBlocked_AreRejectedAndAudited()
    {
        var controller = new SecretCodeController();
        SecretCodeDefinition konami = controller.Catalog.Require("konami");

        SecretCodeRedemption? multiplayer = PressSteps(
            controller,
            konami,
            0.0,
            SecretCodeContext.Multiplayer(7UL, "host"));
        Assert.NotNull(multiplayer);
        Assert.False(multiplayer!.Accepted);
        Assert.Equal(SecretCodeDenialReason.MultiplayerNotAllowed, multiplayer.Reason);
        Assert.Null(multiplayer.Effect);
        Assert.False(multiplayer.FirstDiscovery);

        SecretCodeRedemption? disabled = PressSteps(
            controller,
            konami,
            10.0,
            SecretCodeContext.SinglePlayer() with { SecretCodesEnabled = false });
        Assert.False(disabled!.Accepted);
        Assert.Equal(SecretCodeDenialReason.DisabledBySettings, disabled.Reason);

        SecretCodeRedemption? blocked = PressSteps(
            controller,
            konami,
            20.0,
            SecretCodeContext.SinglePlayer() with { InputBlocked = true });
        Assert.False(blocked!.Accepted);
        Assert.Equal(SecretCodeDenialReason.InputBlocked, blocked.Reason);

        Assert.Equal(0, controller.State.DiscoveredCount);
        Assert.Empty(controller.State.UnlockedEffects);
        Assert.False(controller.State.AchievementsDisabled);
        Assert.Equal(3, controller.Audit.Count);
        IReadOnlyList<SecretCodeAuditEntry> entries = controller.Audit.Snapshot();
        Assert.All(entries, entry => Assert.False(entry.Allowed));
        Assert.Equal(SecretCodeDenialReason.MultiplayerNotAllowed, entries[0].Reason);
        Assert.Equal(SecretCodeDenialReason.DisabledBySettings, entries[1].Reason);
        Assert.Equal(SecretCodeDenialReason.InputBlocked, entries[2].Reason);
        Assert.All(entries, entry => Assert.Contains("denied=", entry.Detail, StringComparison.Ordinal));
        Assert.Empty(controller.State.Validate());
        Assert.False(SecretCodeEligibility.IsEligible(null));
        Assert.True(SecretCodeEligibility.IsEligible(SecretCodeContext.SinglePlayer()));
        Assert.Equal("Только одиночная игра", SecretCodeEligibility.DenialTitle(SecretCodeDenialReason.MultiplayerNotAllowed));
    }

    [Fact]
    public void FeedText_TypedWords_IgnoreCaseAndNonLetters()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(11UL, "pilot");

        Assert.Empty(controller.FeedText(null, 0.0, context));
        Assert.Empty(controller.FeedText(string.Empty, 0.0, context));
        Assert.Empty(controller.FeedText("MISSINGNO", -1.0, context));
        Assert.Empty(controller.FeedText("MISSINGNO", double.NaN, context));

        IReadOnlyList<SecretCodeRedemption> redemptions = controller.FeedText("  m!i?s@s#i$n%g^n&o Ж  ", 1.0, context);
        SecretCodeRedemption redemption = Assert.Single(redemptions);
        Assert.True(redemption.Accepted);
        Assert.Equal("missingno", redemption.CodeId);
        Assert.Equal(SecretCodeKind.TypedWord, redemption.Kind);
        Assert.Equal(SecretEffectKind.SpawnToy, redemption.Effect!.Kind);
        Assert.Equal("toy_missingno", redemption.Effect.Key);
        Assert.True(redemption.Effect.DisablesAchievements);
        Assert.True(controller.State.AchievementsDisabled);
        Assert.Empty(controller.State.Validate());
    }

    [Fact]
    public void DebugOverlayToggle_TogglesOnAndOff_AndMarksAchievements()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(5UL, "pilot");

        SecretCodeRedemption first = Assert.Single(controller.FeedText("id dqd", 1.0, context));
        Assert.True(first.Accepted);
        Assert.True(first.FirstDiscovery);
        Assert.Equal(SecretEffectKind.DebugOverlayToggle, first.Effect!.Kind);
        Assert.Equal("overlay_debug", first.Effect.Key);
        Assert.True(first.Effect.IsToggle);
        Assert.True(first.Effect.ToggleEnabled);
        Assert.True(first.Effect.DisablesAchievements);
        Assert.True(controller.State.IsEffectActive("overlay_debug"));
        Assert.Contains("overlay_debug", controller.State.ActiveToggles);
        Assert.True(controller.State.AchievementsDisabled);
        Assert.Empty(controller.State.Validate());

        // Перезарядка 2 с: повтор на 4.0 проходит, переключатель выключается.
        SecretCodeRedemption second = Assert.Single(controller.FeedText("IDDQD", 4.0, context));
        Assert.True(second.Accepted);
        Assert.False(second.FirstDiscovery);
        Assert.False(second.Effect!.FirstUnlock);
        Assert.False(second.Effect.ToggleEnabled);
        Assert.False(controller.State.IsEffectActive("overlay_debug"));
        Assert.Empty(controller.State.ActiveToggles);
        SecretCodeStateEntry? entry = controller.State.Find("iddqd");
        Assert.NotNull(entry);
        Assert.Equal(2, entry!.RedeemCount);
        Assert.Equal(1.0, entry.FirstRedeemedAtSeconds);
        Assert.Equal(4.0, entry.LastRedeemedAtSeconds);
        Assert.Equal(2, controller.State.RedeemedCount);
        Assert.Empty(controller.State.Validate());

        Assert.Equal(2, controller.Audit.Count);
        Assert.Contains("toggle=on", controller.Audit.Snapshot()[0].Detail, StringComparison.Ordinal);
        Assert.Contains("toggle=off", controller.Audit.Snapshot()[1].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void OverlappingCatalogWords_SharedPrefixDoesNotDoubleTrigger()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(1UL, "pilot");

        SecretCodeRedemption iddqd = Assert.Single(controller.FeedText("xxiddqd", 0.0, context));
        Assert.Equal("iddqd", iddqd.CodeId);

        SecretCodeRedemption idkfa = Assert.Single(controller.FeedText("idkfa", 5.0, context));
        Assert.Equal("idkfa", idkfa.CodeId);
        Assert.Equal(SecretEffectKind.SandboxFlag, idkfa.Effect!.Kind);
        Assert.Equal("sandbox.full_kit", idkfa.Effect.Key);
        Assert.True(idkfa.Effect.DisablesAchievements);
        Assert.True(controller.State.AchievementsDisabled);

        SecretCodeRedemption xyzzy = Assert.Single(controller.FeedText("xyzzy", 10.0, context));
        Assert.Equal("xyzzy", xyzzy.CodeId);
        Assert.Equal(SecretEffectKind.SecretMessage, xyzzy.Effect!.Kind);
        Assert.Equal("msg_xyzzy", xyzzy.Effect.Key);
        Assert.Empty(controller.State.Validate());
    }

    [Fact]
    public void CosmeticCombo_DoesNotDisableAchievements()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(3UL, "pilot");

        Assert.Null(controller.Press(SecretInputToken.ShoulderLeft, 0.0, context));
        SecretCodeRedemption? redemption = controller.Press(SecretInputToken.ShoulderRight, 0.1, context);
        Assert.NotNull(redemption);
        Assert.True(redemption!.Accepted);
        Assert.Equal("shoulder_chord", redemption.CodeId);
        Assert.Equal(SecretCodeKind.Combo, redemption.Kind);
        Assert.Equal(SecretEffectKind.Cosmetic, redemption.Effect!.Kind);
        Assert.Equal("secret_visor_moth", redemption.Effect.Key);
        Assert.False(redemption.Effect.DisablesAchievements);
        Assert.False(controller.State.AchievementsDisabled);
        Assert.True(controller.State.IsEffectUnlocked("secret_visor_moth"));
        Assert.Empty(controller.State.Validate());
    }

    [Fact]
    public void Hold_Select_TriggersThroughUpdate_AndRejectsOnCooldown()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(9UL, "pilot");

        Assert.Null(controller.Press(SecretInputToken.Select, 0.0, context));
        Assert.Empty(controller.Update(1.9, context));
        IReadOnlyList<SecretCodeRedemption> triggered = controller.Update(2.0, context);
        SecretCodeRedemption redemption = Assert.Single(triggered);
        Assert.True(redemption.Accepted);
        Assert.Equal("select_hold", redemption.CodeId);
        Assert.Equal(SecretEffectKind.UiTheme, redemption.Effect!.Kind);
        Assert.Equal("theme_amber_terminal", redemption.Effect.Key);
        Assert.True(redemption.FirstDiscovery);

        controller.Release(SecretInputToken.Select, 2.1);
        Assert.Null(controller.Press(SecretInputToken.Select, 2.2, context));
        IReadOnlyList<SecretCodeRedemption> cooldown = controller.Update(4.2, context);
        SecretCodeRedemption rejected = Assert.Single(cooldown);
        Assert.False(rejected.Accepted);
        Assert.Equal(SecretCodeDenialReason.OnCooldown, rejected.Reason);
        Assert.Null(rejected.Effect);
        Assert.True(controller.Audit.Last!.Allowed == false);
        Assert.Equal(SecretCodeDenialReason.OnCooldown, controller.Audit.Last!.Reason);
        Assert.Empty(controller.State.Validate());
    }

    [Fact]
    public void EveryDefaultCatalogCode_TriggersAndProducesContractIntent()
    {
        foreach (SecretCodeDefinition definition in SecretCodeCatalog.Default.All)
        {
            var controller = new SecretCodeController();
            SecretCodeContext context = SecretCodeContext.SinglePlayer(123UL, "tester");
            SecretCodeRedemption? redemption = Trigger(controller, definition, 0.0, context);

            Assert.NotNull(redemption);
            Assert.True(redemption!.Accepted, definition.Id);
            Assert.Equal(definition.Id, redemption.CodeId);
            Assert.Equal(definition.Kind, redemption.Kind);
            Assert.True(redemption.FirstDiscovery);
            Assert.NotNull(redemption.Effect);
            Assert.Equal(definition.Effect.Kind, redemption.Effect!.Kind);
            Assert.Equal(definition.Effect.Key, redemption.Effect.Key);
            Assert.Equal(definition.Effect.DisablesAchievements, redemption.Effect.DisablesAchievements);
            Assert.Equal(definition.Effect.IsToggle, redemption.Effect.IsToggle);
            Assert.True(controller.State.IsDiscovered(definition.Id));
            Assert.True(controller.State.IsEffectUnlocked(definition.Effect.Key));
            Assert.Equal(definition.Effect.DisablesAchievements, controller.State.AchievementsDisabled);
            Assert.Empty(controller.State.Validate());
            Assert.True(controller.Audit.Last!.Allowed);
            Assert.Equal(definition.Effect.Key, controller.Audit.Last!.EffectKey);
        }
    }

    [Fact]
    public void InvalidContextAndMissingToken_AreHandledSafely()
    {
        var controller = new SecretCodeController();
        Assert.Throws<ArgumentNullException>(() => controller.Press(SecretInputToken.Up, 0.0, null!));
        Assert.Throws<ArgumentNullException>(() => controller.FeedText("x", 0.0, null!));
        Assert.Throws<ArgumentNullException>(() => controller.Update(0.0, null!));
        Assert.Null(controller.Press(SecretInputToken.None, 0.0, SecretCodeContext.SinglePlayer()));
        Assert.Null(controller.Press(SecretInputToken.Up, double.NaN, SecretCodeContext.SinglePlayer()));
        Assert.Empty(controller.Update(double.NaN, SecretCodeContext.SinglePlayer()));
        Assert.Equal(0, controller.Audit.Count);
        Assert.Equal(0, controller.State.DiscoveredCount);
    }

    [Fact]
    public void Persistence_RoundTripsAndRestoresCooldowns()
    {
        var firstController = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(77UL, "pilot");
        SecretCodeDefinition konami = firstController.Catalog.Require("konami");
        Assert.NotNull(PressSteps(firstController, konami, 1.0, context));
        string json = SecretCodesState.ToJson(firstController.State);

        SecretCodesState loaded = SecretCodesState.FromJson(json);
        var secondController = new SecretCodeController(state: loaded);
        Assert.Equal(json, SecretCodesState.ToJson(secondController.State));
        secondController.RestoreCooldowns(2.0);

        SecretCodeRedemption? suppressed = PressSteps(secondController, konami, 2.0, context);
        Assert.NotNull(suppressed);
        Assert.False(suppressed!.Accepted);
        Assert.Equal(SecretCodeDenialReason.OnCooldown, suppressed.Reason);

        SecretCodeRedemption? accepted = PressSteps(secondController, konami, 4.5, context);
        Assert.NotNull(accepted);
        Assert.True(accepted!.Accepted);
        Assert.False(accepted.FirstDiscovery);
        Assert.Equal(2, secondController.State.Find("konami")!.RedeemCount);
        Assert.Empty(secondController.State.Validate());
    }

    [Fact]
    public void Determinism_SameScenarioProducesIdenticalStateAuditAndJson()
    {
        string firstJson = RunScenario(out string firstAudit, out string firstRedemptions);
        string secondJson = RunScenario(out string secondAudit, out string secondRedemptions);

        Assert.Equal(firstJson, secondJson);
        Assert.Equal(firstAudit, secondAudit);
        Assert.Equal(firstRedemptions, secondRedemptions);
        Assert.Contains("\"schemaVersion\": 1", firstJson, StringComparison.Ordinal);
        Assert.Contains("\"codes\":", firstJson, StringComparison.Ordinal);
        Assert.Contains("\"audit\":", firstJson, StringComparison.Ordinal);
    }

    private static string RunScenario(out string audit, out string redemptions)
    {
        var controller = new SecretCodeController();
        SecretCodeContext single = SecretCodeContext.SinglePlayer(555UL, "determinism");
        var log = new List<string>();

        SecretCodeDefinition konami = controller.Catalog.Require("konami");
        SecretCodeRedemption? first = PressSteps(controller, konami, 0.5, single);
        log.Add(Format(first));
        foreach (SecretCodeRedemption redemption in controller.FeedText("mIsSiNgNo", 4.0, single))
        {
            log.Add(Format(redemption));
        }

        SecretCodeRedemption? denied = PressSteps(controller, konami, 8.0, SecretCodeContext.Multiplayer(555UL, "other"));
        log.Add(Format(denied));
        IReadOnlyList<SecretCodeRedemption> toggles = controller.FeedText("iddqd", 12.0, single);
        foreach (SecretCodeRedemption redemption in toggles)
        {
            log.Add(Format(redemption));
        }

        SecretCodeRedemption? cooldown = PressSteps(controller, konami, 16.0, single);
        log.Add(Format(cooldown));

        audit = SecretCodeAuditLog.ToJson(controller.Audit);
        redemptions = string.Join("\n", log);
        return SecretCodesState.ToJson(controller.State);
    }

    private static string Format(SecretCodeRedemption? redemption)
    {
        if (redemption is null)
        {
            return "null";
        }

        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{redemption.CodeId}|{redemption.Accepted}|{redemption.Reason}|{redemption.FirstDiscovery}|{redemption.GameSeconds:0.###}|{redemption.Effect?.Kind}|{redemption.Effect?.Key}|{redemption.Effect?.ToggleEnabled}|{redemption.Effect?.FirstUnlock}");
    }

    private static SecretCodeRedemption? PressSteps(
        SecretCodeController controller,
        SecretCodeDefinition definition,
        double start,
        SecretCodeContext context,
        double step = 0.05)
    {
        SecretCodeRedemption? last = null;
        for (int i = 0; i < definition.Steps.Count; i++)
        {
            double time = start + (i * step);
            last = controller.Press(definition.Steps[i], time, context);
            if (definition.Kind != SecretCodeKind.Combo && definition.Kind != SecretCodeKind.Hold)
            {
                controller.Release(definition.Steps[i], time);
            }
        }

        return last;
    }

    private static SecretCodeRedemption? Trigger(
        SecretCodeController controller,
        SecretCodeDefinition definition,
        double start,
        SecretCodeContext context)
    {
        switch (definition.Kind)
        {
            case SecretCodeKind.Hold:
                controller.Press(definition.Steps[0], start, context);
                IReadOnlyList<SecretCodeRedemption> updates = controller.Update(start + definition.HoldSeconds, context);
                return updates.Count > 0 ? updates[^1] : null;
            case SecretCodeKind.Combo:
                return PressSteps(controller, definition, start, context, 0.01);
            default:
                return PressSteps(controller, definition, start, context, 0.05);
        }
    }
}
