using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Cheats.SecretCodes;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Проводка секретных кодов в полёт/хаб: маршрутизация эффектов, допуск (одиночная игра/сеть),
/// политика открытия оверлея и темы акцента. Всё — чистое ядро, без запуска движка.
/// </summary>
public sealed class SecretCodesWiringTests
{
    public static IEnumerable<object[]> AllEffectKinds()
    {
        yield return new object[] { SecretEffectKind.Cosmetic };
        yield return new object[] { SecretEffectKind.UiTheme };
        yield return new object[] { SecretEffectKind.DebugOverlayToggle };
        yield return new object[] { SecretEffectKind.SandboxFlag };
        yield return new object[] { SecretEffectKind.SecretMessage };
        yield return new object[] { SecretEffectKind.SpawnToy };
    }

    [Fact]
    public void Route_CosmeticIntent_AllowsKnownContractKey()
    {
        var intent = new SecretEffectIntent(
            SecretEffectKind.Cosmetic,
            "secret_visor_moth",
            "Косметика: визор мотылька.",
            IsToggle: false,
            ToggleEnabled: true,
            DisablesAchievements: false,
            CodeId: "shoulder_chord",
            FirstUnlock: true);

        SecretEffectCommand command = SecretEffectRouting.Route(
            intent,
            SecretCodeContext.SinglePlayer(42UL, "pilot-1"));

        Assert.True(command.IsAllowed);
        Assert.Equal(SecretEffectTarget.Cosmetic, command.Target);
        Assert.Equal("secret_visor_moth", command.Key);
        Assert.Equal("shoulder_chord", command.CodeId);
        Assert.True(command.Enabled);
        Assert.Equal(SecretCodeDenialReason.None, command.Reason);
        Assert.Contains("визор", command.Text, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(AllEffectKinds))]
    public void Route_MultiplayerHost_RejectsEveryTarget(SecretEffectKind kind)
    {
        var intent = new SecretEffectIntent(
            kind,
            KeyFor(kind),
            "summary",
            IsToggle: kind == SecretEffectKind.DebugOverlayToggle,
            ToggleEnabled: true,
            DisablesAchievements: true,
            CodeId: "code",
            FirstUnlock: false);

        // Хост мультиплеера — не одиночная игра: эффект не должен попасть в общий мир.
        SecretEffectCommand command = SecretEffectRouting.Route(intent, SecretCodeContext.Multiplayer(7UL, "host"));

        Assert.False(command.IsAllowed);
        Assert.False(command.Enabled);
        Assert.Equal(SecretCodeDenialReason.MultiplayerNotAllowed, command.Reason);
        Assert.NotEqual(SecretEffectTarget.None, command.Target);
    }

    [Fact]
    public void Route_DisabledOrBlockedOrNoContext_Rejects()
    {
        var intent = new SecretEffectIntent(
            SecretEffectKind.SecretMessage,
            "msg_xyzzy",
            "«Ничего не происходит.»",
            IsToggle: false,
            ToggleEnabled: true,
            DisablesAchievements: false,
            CodeId: "xyzzy",
            FirstUnlock: true);

        SecretEffectCommand disabled = SecretEffectRouting.Route(
            intent,
            SecretCodeContext.SinglePlayer() with { SecretCodesEnabled = false });
        Assert.Equal(SecretCodeDenialReason.DisabledBySettings, disabled.Reason);
        Assert.False(disabled.IsAllowed);

        SecretEffectCommand blocked = SecretEffectRouting.Route(
            intent,
            SecretCodeContext.SinglePlayer() with { InputBlocked = true });
        Assert.Equal(SecretCodeDenialReason.InputBlocked, blocked.Reason);

        SecretEffectCommand noContext = SecretEffectRouting.Route(intent, null);
        Assert.Equal(SecretCodeDenialReason.MultiplayerNotAllowed, noContext.Reason);
        Assert.False(noContext.IsAllowed);
    }

    [Fact]
    public void Route_InvalidKeys_AreRejectedAsInvalidInput()
    {
        SecretCodeContext context = SecretCodeContext.SinglePlayer();

        Assert.Equal(
            SecretCodeDenialReason.InvalidInput,
            SecretEffectRouting.Route(null, context).Reason);

        var emptyKey = new SecretEffectIntent(
            SecretEffectKind.Cosmetic,
            "   ",
            "summary",
            false,
            true,
            false,
            "code",
            false);
        Assert.Equal(SecretCodeDenialReason.InvalidInput, SecretEffectRouting.Route(emptyKey, context).Reason);
        Assert.False(SecretEffectRouting.Route(emptyKey, context).IsAllowed);

        // Ключ чужого контракта не должен уходить в косметику.
        var wrongPrefix = emptyKey with { Key = "toy_paper_ship" };
        Assert.Equal(SecretCodeDenialReason.InvalidInput, SecretEffectRouting.Route(wrongPrefix, context).Reason);

        var unknownKind = emptyKey with { Key = "secret_visor_moth", Kind = SecretEffectKind.None };
        SecretEffectCommand unknown = SecretEffectRouting.Route(unknownKind, context);
        Assert.Equal(SecretEffectTarget.None, unknown.Target);
        Assert.False(unknown.IsAllowed);
    }

    [Fact]
    public void Route_NormalizesKeyAndToggleState()
    {
        SecretCodeContext context = SecretCodeContext.SinglePlayer();

        var toggleOn = new SecretEffectIntent(
            SecretEffectKind.DebugOverlayToggle,
            "  overlay_debug  ",
            "Переключатель отладочного оверлея.",
            IsToggle: true,
            ToggleEnabled: true,
            DisablesAchievements: true,
            CodeId: "iddqd",
            FirstUnlock: true);
        SecretEffectCommand enabled = SecretEffectRouting.Route(toggleOn, context);
        Assert.True(enabled.IsAllowed);
        Assert.Equal("overlay_debug", enabled.Key);
        Assert.Equal(SecretEffectTarget.DebugOverlay, enabled.Target);
        Assert.True(enabled.Toggle);
        Assert.True(enabled.Enabled);
        Assert.True(enabled.DisablesAchievements);

        SecretEffectCommand disabled = SecretEffectRouting.Route(toggleOn with { ToggleEnabled = false }, context);
        Assert.True(disabled.IsAllowed);
        Assert.False(disabled.Enabled);

        // Непереключаемый эффект всегда «включён», даже если ядро прислало ToggleEnabled = false.
        var message = toggleOn with
        {
            Kind = SecretEffectKind.SecretMessage,
            Key = "msg_ab",
            IsToggle = false,
            ToggleEnabled = false,
            DisablesAchievements = false,
        };
        SecretEffectCommand applied = SecretEffectRouting.Route(message, context);
        Assert.True(applied.Enabled);
        Assert.False(applied.Toggle);
        Assert.False(applied.DisablesAchievements);
        Assert.Equal(SecretEffectTarget.Message, applied.Target);
    }

    [Theory]
    [InlineData(SecretEffectTarget.Cosmetic, "secret_helm_ash_crown", true)]
    [InlineData(SecretEffectTarget.Cosmetic, "theme_arcade_crt", false)]
    [InlineData(SecretEffectTarget.Theme, "theme_amber_terminal", true)]
    [InlineData(SecretEffectTarget.SandboxFlag, "sandbox.full_kit", true)]
    [InlineData(SecretEffectTarget.SandboxFlag, "sandbox", false)]
    [InlineData(SecretEffectTarget.Message, "msg_xyzzy", true)]
    [InlineData(SecretEffectTarget.Toy, "toy_missingno", true)]
    [InlineData(SecretEffectTarget.Toy, "", false)]
    [InlineData(SecretEffectTarget.DebugOverlay, "overlay_debug", true)]
    [InlineData(SecretEffectTarget.None, "anything", false)]
    public void HasContractPrefix_ValidatesTargetContracts(SecretEffectTarget target, string key, bool expected)
        => Assert.Equal(expected, SecretEffectRouting.HasContractPrefix(target, key));

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void OverlayInput_AllowsToggle_ClosesAlwaysOpensOnlyWithFreeInput(
        bool isOpen,
        bool inputBlocked,
        bool expected)
    {
        Assert.Equal(expected, SecretCodeOverlayInput.AllowsToggle(isOpen, inputBlocked));
        Assert.Equal(isOpen && !inputBlocked, SecretCodeOverlayInput.AllowsCodeEntry(isOpen, inputBlocked));
    }

    [Fact]
    public void Themes_MapKeysAndFallBackToDefault()
    {
        Assert.Equal(SecretCodeTheme.ArcadeCrt, SecretCodeThemes.FromKey("theme_arcade_crt"));
        Assert.Equal(SecretCodeTheme.AmberTerminal, SecretCodeThemes.FromKey(" theme_amber_terminal "));
        Assert.Equal(SecretCodeTheme.Default, SecretCodeThemes.FromKey("theme_unknown"));
        Assert.Equal(SecretCodeTheme.Default, SecretCodeThemes.FromKey(null));
        Assert.Equal(SecretCodeTheme.Default, SecretCodeThemes.FromKey(string.Empty));

        Assert.Equal(SecretCodeThemes.ArcadeCrtKey, SecretCodeThemes.KeyOf(SecretCodeTheme.ArcadeCrt));
        Assert.Equal(SecretCodeThemes.AmberTerminalKey, SecretCodeThemes.KeyOf(SecretCodeTheme.AmberTerminal));
        Assert.Equal(SecretCodeThemes.DefaultKey, SecretCodeThemes.KeyOf(SecretCodeTheme.Default));
        Assert.NotEqual(
            SecretCodeThemes.Accent(SecretCodeTheme.Default),
            SecretCodeThemes.Accent(SecretCodeTheme.AmberTerminal));
        Assert.NotEqual(SecretCodeThemes.Title(SecretCodeTheme.ArcadeCrt), SecretCodeThemes.Title(SecretCodeTheme.Default));
    }

    [Fact]
    public void ControllerTypedWord_RoutesToMessage_AndStaysRejectedInMultiplayer()
    {
        var controller = new SecretCodeController();
        SecretCodeContext single = SecretCodeContext.SinglePlayer(99UL, "pilot");
        IReadOnlyList<SecretCodeRedemption> singleResult = controller.FeedText("xyzzy", 1.0, single);

        SecretCodeRedemption redemption = Assert.Single(singleResult);
        Assert.True(redemption.Accepted);
        Assert.NotNull(redemption.Effect);
        SecretEffectCommand command = SecretEffectRouting.Route(redemption.Effect, single);
        Assert.True(command.IsAllowed);
        Assert.Equal(SecretEffectTarget.Message, command.Target);
        Assert.Equal("msg_xyzzy", command.Key);
        Assert.False(command.DisablesAchievements);

        var hostController = new SecretCodeController();
        SecretCodeContext host = SecretCodeContext.Multiplayer(99UL, "host");
        IReadOnlyList<SecretCodeRedemption> hostResult = hostController.FeedText("xyzzy", 1.0, host);
        SecretCodeRedemption rejected = Assert.Single(hostResult);
        Assert.False(rejected.Accepted);
        Assert.Null(rejected.Effect);
        Assert.Equal(SecretCodeDenialReason.MultiplayerNotAllowed, rejected.Reason);
        Assert.Equal(0, hostController.State.DiscoveredCount);
    }

    [Fact]
    public void CheatCode_SetsAchievementsFlag_AndRoutesSafely()
    {
        var controller = new SecretCodeController();
        SecretCodeContext context = SecretCodeContext.SinglePlayer(5UL, "pilot");

        IReadOnlyList<SecretCodeRedemption> result = controller.FeedText("iddqd", 3.0, context);
        SecretCodeRedemption redemption = Assert.Single(result);
        Assert.True(redemption.Accepted);
        Assert.True(controller.State.AchievementsDisabled);

        SecretEffectCommand command = SecretEffectRouting.Route(redemption.Effect, context);
        Assert.True(command.IsAllowed);
        Assert.Equal(SecretEffectTarget.DebugOverlay, command.Target);
        Assert.True(command.Enabled);
        Assert.True(command.DisablesAchievements);
        Assert.True(controller.State.IsEffectActive("overlay_debug"));
    }

    [Fact]
    public void IntegrationSources_WireBridgeIntoFlightAndHub()
    {
        string root = FindRepoRoot();

        string bridgePath = Path.Combine(root, "src", "UI", "Overlays", "SecretCodeBridge.cs");
        Assert.True(File.Exists(bridgePath), "Мост секретных кодов не найден.");
        string bridge = File.ReadAllText(bridgePath);
        Assert.Contains("public partial class SecretCodeBridge : Node", bridge, StringComparison.Ordinal);
        Assert.Contains("SecretEffectRouting.Route(", bridge, StringComparison.Ordinal);
        Assert.Contains("EnsureInstalled(", bridge, StringComparison.Ordinal);
        Assert.Contains("Achievements.Suppressed", bridge, StringComparison.Ordinal);
        Assert.Contains("NetSessionMode.Off", bridge, StringComparison.Ordinal);

        string overlay = File.ReadAllText(Path.Combine(root, "src", "UI", "Overlays", "SecretCodeOverlay.cs"));
        Assert.Contains("RedemptionResolved", overlay, StringComparison.Ordinal);
        Assert.Contains("SecretCodeOverlayInput.AllowsToggle", overlay, StringComparison.Ordinal);
        Assert.Contains("Key.F9", overlay, StringComparison.Ordinal);

        string flight = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.SecretCodes.cs"));
        Assert.Contains("SecretCodeBridge.EnsureInstalled", flight, StringComparison.Ordinal);
        Assert.Contains("SetupSecretCodes", flight, StringComparison.Ordinal);
        Assert.Contains(
            "SetupSecretCodes();",
            File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Ship", "SystemFlightView.cs")),
            StringComparison.Ordinal);

        string hub = File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Station", "StationHubView.SecretCodes.cs"));
        Assert.Contains("SecretCodeBridge.EnsureInstalled", hub, StringComparison.Ordinal);
        Assert.Contains("ConfigureSecretCodes", hub, StringComparison.Ordinal);
        Assert.Contains(
            "ConfigureSecretCodes(worldSeed);",
            File.ReadAllText(Path.Combine(root, "src", "Gameplay", "Station", "StationHubView.cs")),
            StringComparison.Ordinal);
    }

    [Fact]
    public void CoreIntegrationSources_KeepForbiddenApisOut()
    {
        string root = FindRepoRoot();
        string text = File.ReadAllText(Path.Combine(root, "src", "Core", "Cheats", "SecretCodes", "SecretCodesIntegration.cs"));
        string[] forbidden =
        {
            "DateTime",
            "System.Random",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CultureInfo.CurrentCulture",
        };
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        }
    }

    private static string KeyFor(SecretEffectKind kind) => kind switch
    {
        SecretEffectKind.Cosmetic => "secret_visor_moth",
        SecretEffectKind.UiTheme => "theme_arcade_crt",
        SecretEffectKind.DebugOverlayToggle => "overlay_debug",
        SecretEffectKind.SandboxFlag => "sandbox.full_kit",
        SecretEffectKind.SecretMessage => "msg_xyzzy",
        SecretEffectKind.SpawnToy => "toy_missingno",
        _ => "overlay_debug",
    };

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}