using System;
using System.IO;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Контракт раздела настроек «ИНТЕРФЕЙС / HUD»: дефолты минимальны и ненавязчивы, JSON
/// версионируется и переживает старые файлы (миграция масштаба из секции эффектов), а политика
/// видимости одинаково отвечает на вопросы оверлеев полёта, поверхности и хаба.
/// </summary>
public sealed class HudSettingsTests
{
    [Fact]
    public void Defaults_AreMinimalAndUnobtrusive()
    {
        var hud = new HudSettings();

        Assert.Equal(HudSettings.CurrentVersion, hud.Version);
        // Полный HUD по умолчанию, но ambient-строки сами прячутся после паузы.
        Assert.False(hud.MinimalHud);
        Assert.True(hud.AutoHideAmbient);
        Assert.Equal(HudSettings.DefaultAmbientIdleSeconds, hud.AmbientIdleSeconds);
        Assert.True(hud.ShowQuestTracker);
        Assert.True(hud.ShowStationCard);
        Assert.True(hud.ShowNews);
        Assert.Equal(HudSettings.DefaultOpacityPercent, hud.OpacityPercent);
        Assert.Equal(HudSettings.DefaultScalePercent, hud.ScalePercent);
        Assert.Equal(1f, hud.OpacityFactor, 3);
        Assert.Equal(1f, hud.ScaleFactor, 3);
    }

    [Fact]
    public void Normalize_ClampsRangesAndResetsVersion()
    {
        var hud = new HudSettings
        {
            Version = 999,
            AmbientIdleSeconds = 10_000,
            OpacityPercent = -50,
            ScalePercent = 5_000,
        };

        hud.Normalize();

        Assert.Equal(HudSettings.CurrentVersion, hud.Version);
        Assert.Equal(HudSettings.MaxAmbientIdleSeconds, hud.AmbientIdleSeconds);
        Assert.Equal(HudSettings.MinOpacityPercent, hud.OpacityPercent);
        Assert.Equal(HudSettings.MaxScalePercent, hud.ScalePercent);

        hud.AmbientIdleSeconds = -1;
        hud.OpacityPercent = 1000;
        hud.ScalePercent = 1;
        hud.Normalize();
        Assert.Equal(HudSettings.MinAmbientIdleSeconds, hud.AmbientIdleSeconds);
        Assert.Equal(HudSettings.MaxOpacityPercent, hud.OpacityPercent);
        Assert.Equal(HudSettings.MinScalePercent, hud.ScalePercent);
    }

    [Fact]
    public void Json_RoundTripKeepsEveryFlag()
    {
        var original = new HudSettings
        {
            MinimalHud = true,
            AutoHideAmbient = false,
            AmbientIdleSeconds = 12,
            ShowQuestTracker = false,
            ShowStationCard = false,
            ShowNews = false,
            OpacityPercent = 75,
            ScalePercent = 125,
        };

        string json = original.ToJson();
        Assert.Contains("\"minimalHud\": true", json, StringComparison.Ordinal);
        Assert.Contains("\"opacityPercent\": 75", json, StringComparison.Ordinal);
        // Вычисляемые множители в файл не попадают.
        Assert.DoesNotContain("opacityFactor", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("scaleFactor", json, StringComparison.OrdinalIgnoreCase);

        Assert.True(HudSettings.TryFromJson(json, out HudSettings parsed));
        Assert.True(parsed.MinimalHud);
        Assert.False(parsed.AutoHideAmbient);
        Assert.Equal(12, parsed.AmbientIdleSeconds);
        Assert.False(parsed.ShowQuestTracker);
        Assert.False(parsed.ShowStationCard);
        Assert.False(parsed.ShowNews);
        Assert.Equal(75, parsed.OpacityPercent);
        Assert.Equal(125, parsed.ScalePercent);
    }

    [Fact]
    public void Json_PartialAndBrokenFallsBackSafely()
    {
        Assert.False(HudSettings.TryFromJson(null, out HudSettings fromNull));
        Assert.True(fromNull.AutoHideAmbient);

        Assert.False(HudSettings.TryFromJson("{ not json", out _));

        Assert.True(HudSettings.TryFromJson("{}", out HudSettings empty));
        Assert.Equal(HudSettings.DefaultOpacityPercent, empty.OpacityPercent);
        Assert.Equal(HudSettings.DefaultScalePercent, empty.ScalePercent);

        Assert.True(HudSettings.TryFromJson(
            "{\"version\": 7, \"opacityPercent\": 10, \"ambientIdleSeconds\": 1, \"scalePercent\": 900}",
            out HudSettings clamped));
        Assert.Equal(HudSettings.CurrentVersion, clamped.Version);
        Assert.Equal(HudSettings.MinOpacityPercent, clamped.OpacityPercent);
        Assert.Equal(HudSettings.MinAmbientIdleSeconds, clamped.AmbientIdleSeconds);
        Assert.Equal(HudSettings.MaxScalePercent, clamped.ScalePercent);
    }

    [Fact]
    public void GameSettings_LegacyFileWithoutHudSectionMigratesScale()
    {
        // Старый settings.json: секции hud нет, масштаб HUD жил только в visualEffects.
        const string legacy = "{\"visualEffects\": {\"hudScalePercent\": 130}, \"masterVolume\": 0.5}";

        Assert.True(GameSettings.TryFromJson(legacy, out GameSettings settings));

        Assert.Equal(130, settings.Hud.ScalePercent);
        Assert.Equal(130, settings.VisualEffects.HudScalePercent);
        Assert.Equal(0.5f, settings.MasterVolume, 4);
        Assert.True(settings.Hud.AutoHideAmbient);
        Assert.False(settings.Hud.MinimalHud);
    }

    [Fact]
    public void GameSettings_NewHudSectionWinsOverLegacyMirror()
    {
        const string json = "{\"visualEffects\": {\"hudScalePercent\": 130},"
            + "\"hud\": {\"scalePercent\": 110, \"minimalHud\": true, \"showNews\": false}}";

        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));

        Assert.Equal(110, settings.Hud.ScalePercent);
        Assert.Equal(110, settings.VisualEffects.HudScalePercent);
        Assert.True(settings.Hud.MinimalHud);
        Assert.False(settings.Hud.ShowNews);
    }

    [Fact]
    public void GameSettings_NormalizeMirrorsHudScaleIntoSettings()
    {
        var settings = new GameSettings();
        settings.Hud.ScalePercent = 145;

        settings.Normalize();

        Assert.Equal(145, settings.VisualEffects.HudScalePercent);
        // Секция эффектов больше не может разойтись с разделом HUD.
        settings.VisualEffects.HudScalePercent = 90;
        settings.Normalize();
        Assert.Equal(145, settings.Hud.ScalePercent);
        Assert.Equal(145, settings.VisualEffects.HudScalePercent);
    }

    [Fact]
    public void GameSettings_CloneCopiesHudSection()
    {
        var settings = new GameSettings();
        settings.Hud.MinimalHud = true;
        settings.Hud.OpacityPercent = 70;

        GameSettings clone = settings.Clone();
        clone.Hud.OpacityPercent = 95;

        Assert.True(clone.Hud.MinimalHud);
        Assert.Equal(70, settings.Hud.OpacityPercent);
        Assert.Equal(95, clone.Hud.OpacityPercent);
        Assert.NotSame(settings.Hud, clone.Hud);
    }

    [Fact]
    public void Policy_MinimalHudLeavesOneLineAndDashboard()
    {
        var hud = new HudSettings { MinimalHud = true };

        Assert.False(HudVisibilityPolicy.ShowSystemsPanel(hud));
        Assert.False(HudVisibilityPolicy.ShowWantedBadge(hud));
        Assert.False(HudVisibilityPolicy.ShowContractCompass(hud));
        Assert.False(HudVisibilityPolicy.ShowContractTracker(hud));
        Assert.False(HudVisibilityPolicy.ShowNoticeFeed(hud));
        Assert.False(HudVisibilityPolicy.ShowQuestTracker(hud));
        Assert.False(HudVisibilityPolicy.ShowStationCard(hud));
        Assert.False(HudVisibilityPolicy.ShowNewsLine(hud));
        Assert.False(HudVisibilityPolicy.ShowOnboardingCard(hud));
        Assert.False(HudVisibilityPolicy.ShowTransientHints(hud));
        Assert.False(HudVisibilityPolicy.ShowAmbientChat(hud, 0.0));
    }

    [Fact]
    public void Policy_FlagsDisableOnlyTheirOwnBlock()
    {
        var hud = new HudSettings
        {
            ShowQuestTracker = false,
            ShowStationCard = false,
            ShowNews = false,
        };

        Assert.False(HudVisibilityPolicy.ShowQuestTracker(hud));
        Assert.False(HudVisibilityPolicy.ShowStationCard(hud));
        Assert.False(HudVisibilityPolicy.ShowNewsLine(hud));

        // Остальной HUD не страдает.
        Assert.True(HudVisibilityPolicy.ShowContractTracker(hud));
        Assert.True(HudVisibilityPolicy.ShowNoticeFeed(hud));
        Assert.True(HudVisibilityPolicy.ShowSystemsPanel(hud));
        Assert.True(HudVisibilityPolicy.ShowTransientHints(hud));
    }

    [Fact]
    public void Policy_AmbientIdleRespectsThreshold()
    {
        var hud = new HudSettings { AutoHideAmbient = true, AmbientIdleSeconds = 6 };

        Assert.False(HudVisibilityPolicy.AmbientIdle(hud, 5.9));
        Assert.True(HudVisibilityPolicy.AmbientIdle(hud, 6.0));
        Assert.False(HudVisibilityPolicy.AmbientIdle(hud, double.NaN));
        Assert.True(HudVisibilityPolicy.ShowAmbientChat(hud, 1.0));
        Assert.False(HudVisibilityPolicy.ShowAmbientChat(hud, 60.0));

        hud.AutoHideAmbient = false;
        Assert.False(HudVisibilityPolicy.AmbientIdle(hud, 3600.0));
        Assert.True(HudVisibilityPolicy.ShowAmbientChat(hud, 3600.0));
    }

    [Fact]
    public void Policy_OpacityIsClampedToOne()
    {
        var hud = new HudSettings { OpacityPercent = 1000 };
        Assert.Equal(1f, HudVisibilityPolicy.Opacity(hud), 3);

        hud.OpacityPercent = 0;
        Assert.Equal(HudSettings.MinOpacityPercent / 100f, HudVisibilityPolicy.Opacity(hud), 3);

        hud.OpacityPercent = 80;
        Assert.Equal(0.8f, HudVisibilityPolicy.Opacity(hud), 3);
    }

    [Fact]
    public void HudSectionIsWiredIntoOverlays()
    {
        // UI — тонкий слой: оверлеи спрашивают политику/доступ, а не пересчитывают условия.
        string runHud = ReadSource("src/UI/Gameplay/RunHudOverlay.cs");
        Assert.Contains("HudVisibilityPolicy.ShowContractTracker", runHud, StringComparison.Ordinal);
        Assert.Contains("HudVisibilityPolicy.ShowNoticeFeed", runHud, StringComparison.Ordinal);
        Assert.Contains("HudVisibilityPolicy.ShowWantedBadge", runHud, StringComparison.Ordinal);
        Assert.Contains("HudSettingsAccess.ApplyOpacity(this)", runHud, StringComparison.Ordinal);

        string questHud = ReadSource("src/UI/Gameplay/Quests/QuestHudPrompt.cs");
        Assert.Contains("HudVisibilityPolicy.ShowQuestTracker", questHud, StringComparison.Ordinal);

        string stationCard = ReadSource("src/UI/Gameplay/Hub/StationHubInfoOverlay.cs");
        Assert.Contains("HudVisibilityPolicy.ShowStationCard", stationCard, StringComparison.Ordinal);
        Assert.Contains("HudVisibilityPolicy.ShowNewsLine", stationCard, StringComparison.Ordinal);

        string crew = ReadSource("src/UI/Gameplay/CrewOverlay.cs");
        Assert.Contains("HudVisibilityPolicy.AmbientIdle", crew, StringComparison.Ordinal);
        Assert.Contains("CompactLineLifeSeconds", crew, StringComparison.Ordinal);

        string hubChat = ReadSource("src/UI/Gameplay/Hub/HubChatOverlay.cs");
        Assert.Contains("CompactVisible", hubChat, StringComparison.Ordinal);
        // Видимость компактной плашки считает чистая политика: пустой активный канал её прячет.
        Assert.Contains("HubChatCompactPolicy.ShouldShowCompact", hubChat, StringComparison.Ordinal);

        string flight = ReadSource("src/Gameplay/Ship/SystemFlightView.cs");
        Assert.Contains("HudVisibilityPolicy.ShowSystemsPanel", flight, StringComparison.Ordinal);
        Assert.Contains("HudVisibilityPolicy.ShowOnboardingCard", flight, StringComparison.Ordinal);
        Assert.Contains("HudVisibilityPolicy.ShowTransientHints", flight, StringComparison.Ordinal);

        string panel = ReadSource("src/UI/Menus/VisualEffectsPanel.cs");
        Assert.Contains("Hud.ResetToDefaults", panel, StringComparison.Ordinal);

        string access = ReadSource("src/UI/HUD/HudSettingsAccess.cs");
        Assert.Contains("SettingsStore.Current.Hud", access, StringComparison.Ordinal);
        Assert.Contains("ApplyOpacity", access, StringComparison.Ordinal);
    }

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Core", "UI")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/Core/UI.");
    }
}