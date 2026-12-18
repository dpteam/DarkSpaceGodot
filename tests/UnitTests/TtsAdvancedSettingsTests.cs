using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Simulation.Missions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class TtsCategoryCatalogTests
{
    [Fact]
    public void Catalog_HasStableOrderAndUniqueKeys()
    {
        IReadOnlyList<TtsCategoryInfo> all = TtsCategoryCatalog.All;
        Assert.Equal(TtsCategoryCatalog.MaxCategoryCount, all.Count);
        Assert.Equal(TtsCategory.FlightCritical, all[0].Category);
        Assert.Equal(TtsCategory.NpcDialogue, all[^1].Category);
        Assert.Equal(all.Count, all.Select(info => info.Key).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(all.Count, all.Select(info => info.Title).Distinct(StringComparer.Ordinal).Count());
        foreach (TtsCategoryInfo info in all)
        {
            Assert.True(TtsCategoryCatalog.IsDefined(info.Category));
            Assert.False(string.IsNullOrWhiteSpace(info.Key));
            Assert.False(string.IsNullOrWhiteSpace(info.Title));
            Assert.False(string.IsNullOrWhiteSpace(info.Description));
            Assert.Equal(info, TtsCategoryCatalog.Get(info.Category));
        }
    }

    [Fact]
    public void Catalog_DefaultEnabledMatchesLegacyImportantOnly()
    {
        TtsCategoryInfo flavor = TtsCategoryCatalog.Get(TtsCategory.FlightFlavor);
        Assert.False(flavor.DefaultEnabled);
        foreach (TtsCategory category in Enum.GetValues<TtsCategory>())
        {
            if (category == TtsCategory.FlightFlavor)
            {
                continue;
            }

            Assert.True(TtsCategoryCatalog.Get(category).DefaultEnabled, category.ToString());
        }

        var settings = new TtsSettings();
        Assert.True(settings.ImportantOnly);
        Assert.False(settings.GetCategory(TtsCategory.FlightFlavor).Enabled);
        foreach (TtsCategory category in Enum.GetValues<TtsCategory>())
        {
            if (category != TtsCategory.FlightFlavor)
            {
                Assert.True(settings.GetCategory(category).Enabled, category.ToString());
            }

            Assert.Equal(TtsVoiceMode.Auto, settings.GetCategory(category).VoiceMode);
            Assert.Equal(string.Empty, settings.GetCategory(category).VoiceId);
        }
    }

    [Fact]
    public void Catalog_TryParseKey_AcceptsKeyEnumNameAndNumber()
    {
        foreach (TtsCategoryInfo info in TtsCategoryCatalog.All)
        {
            Assert.True(TtsCategoryCatalog.TryParseKey(info.Key, out TtsCategory byKey));
            Assert.Equal(info.Category, byKey);
            Assert.True(TtsCategoryCatalog.TryParseKey(info.Key.ToUpperInvariant(), out TtsCategory upper));
            Assert.Equal(info.Category, upper);
            Assert.True(TtsCategoryCatalog.TryParseKey(info.Category.ToString(), out TtsCategory byName));
            Assert.Equal(info.Category, byName);
            Assert.True(TtsCategoryCatalog.TryParseKey(((int)info.Category).ToString(), out TtsCategory byNumber));
            Assert.Equal(info.Category, byNumber);
            Assert.Equal(info.Key, TtsCategoryCatalog.Key(info.Category));
        }

        Assert.False(TtsCategoryCatalog.TryParseKey("bogus", out _));
        Assert.False(TtsCategoryCatalog.TryParseKey("  ", out _));
        Assert.False(TtsCategoryCatalog.TryParseKey(null, out _));
        Assert.False(TtsCategoryCatalog.TryParseKey("99", out _));
    }

    [Fact]
    public void Catalog_GetUnknownCategoryFallsBackSafely()
    {
        Assert.Equal(TtsCategory.FlightCritical, TtsCategoryCatalog.Get((TtsCategory)99).Category);
        Assert.False(TtsCategoryCatalog.IsDefined((TtsCategory)(-1)));
        Assert.False(TtsCategoryCatalog.IsDefined((TtsCategory)99));
        Assert.False(TtsCategoryCatalog.TryGet((TtsCategory)99, out TtsCategoryInfo? info));
        Assert.Null(info);
    }

    [Fact]
    public void Catalog_VoiceModeTitles()
    {
        Assert.Equal("Авто", TtsCategoryCatalog.VoiceModeTitle(TtsVoiceMode.Auto));
        Assert.Equal("Системный", TtsCategoryCatalog.VoiceModeTitle(TtsVoiceMode.System));
        Assert.Equal("Процедурный", TtsCategoryCatalog.VoiceModeTitle(TtsVoiceMode.Procedural));
        Assert.Equal("Инопланетный", TtsCategoryCatalog.VoiceModeTitle(TtsVoiceMode.Alien));
        Assert.Equal("Авто", TtsCategoryCatalog.VoiceModeTitle((TtsVoiceMode)42));
    }
}

public class TtsAdvancedSettingsJsonTests
{
    [Fact]
    public void OldJsonWithoutTts_GetsAllCategoryDefaults()
    {
        const string json = "{\"masterVolume\": 0.5}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.Equal(TtsCategoryCatalog.Count, settings.Tts.Categories.Count);
        Assert.True(settings.Tts.ImportantOnly);
        Assert.False(settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
        Assert.True(settings.Tts.GetCategory(TtsCategory.FlightCritical).Enabled);
    }

    [Fact]
    public void OldJson_ImportantOnlyFalse_EnablesFlavor()
    {
        const string json = "{\"tts\": {\"importantOnly\": false, \"voiceId\": \"dispatcher\"}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.False(settings.Tts.ImportantOnly);
        Assert.True(settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
        Assert.Equal("dispatcher", settings.Tts.VoiceId);
        Assert.Equal(TtsCategoryCatalog.Count, settings.Tts.Categories.Count);
    }

    [Fact]
    public void OldJson_ImportantOnlyTrue_KeepsFlavorDisabled()
    {
        const string json = "{\"tts\": {\"importantOnly\": true}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.True(settings.Tts.ImportantOnly);
        Assert.False(settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
    }

    [Fact]
    public void NewJson_CategoriesOverrideStaleImportantOnly()
    {
        const string json =
            "{\"tts\": {\"importantOnly\": true, \"categories\": {\"flightFlavor\": {\"enabled\": true}}}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.True(settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
        Assert.False(settings.Tts.ImportantOnly);
    }

    [Fact]
    public void NewJson_RoundTripsCategoryOverrides()
    {
        var settings = new GameSettings();
        TtsCategorySettings guidance = settings.Tts.GetCategory(TtsCategory.Guidance);
        guidance.VoiceMode = TtsVoiceMode.Procedural;
        guidance.VoiceId = "whisper";
        TtsCategorySettings wanted = settings.Tts.GetCategory(TtsCategory.Wanted);
        wanted.VoiceMode = TtsVoiceMode.Alien;
        TtsCategorySettings achievements = settings.Tts.GetCategory(TtsCategory.Achievements);
        achievements.VoiceMode = TtsVoiceMode.System;
        achievements.VoiceId = "ru_voice";
        settings.Tts.GetCategory(TtsCategory.Saves).Enabled = false;
        settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled = true;

        string json = settings.ToJson();
        Assert.Contains("\"categories\"", json, StringComparison.Ordinal);
        Assert.Contains("\"flightCritical\"", json, StringComparison.Ordinal);
        Assert.Contains("\"npcDialogue\"", json, StringComparison.Ordinal);
        Assert.True(GameSettings.TryFromJson(json, out GameSettings parsed));

        Assert.Equal(TtsVoiceMode.Procedural, parsed.Tts.GetCategory(TtsCategory.Guidance).VoiceMode);
        Assert.Equal("whisper", parsed.Tts.GetCategory(TtsCategory.Guidance).VoiceId);
        Assert.Equal(TtsVoiceMode.Alien, parsed.Tts.GetCategory(TtsCategory.Wanted).VoiceMode);
        Assert.Equal(TtsVoiceMode.System, parsed.Tts.GetCategory(TtsCategory.Achievements).VoiceMode);
        Assert.Equal("ru_voice", parsed.Tts.GetCategory(TtsCategory.Achievements).VoiceId);
        Assert.False(parsed.Tts.GetCategory(TtsCategory.Saves).Enabled);
        Assert.False(parsed.Tts.ImportantOnly);
        Assert.True(parsed.Tts.ValueEquals(settings.Tts));
    }

    [Fact]
    public void Json_UnknownCategoryKeysAreDropped()
    {
        const string json =
            "{\"tts\": {\"categories\": {\"bogus\": {\"enabled\": false}, "
            + "\"flightCritical\": {\"enabled\": false, \"voiceMode\": 2, \"voiceId\": \" old_robot \"}}}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.Equal(TtsCategoryCatalog.Count, settings.Tts.Categories.Count);
        Assert.DoesNotContain("bogus", settings.Tts.Categories.Keys);
        TtsCategorySettings critical = settings.Tts.GetCategory(TtsCategory.FlightCritical);
        Assert.False(critical.Enabled);
        Assert.Equal(TtsVoiceMode.Procedural, critical.VoiceMode);
        Assert.Equal("old_robot", critical.VoiceId);
    }

    [Fact]
    public void Json_UnknownVoiceModeAndOversizedVoiceIdAreRepaired()
    {
        string longId = new string('x', 90);
        string json =
            "{\"tts\": {\"categories\": {\"guidance\": {\"voiceMode\": 99, \"voiceId\": \"  "
            + longId + "  \"}, \"saves\": {\"voiceMode\": -3, \"voiceId\": \"   \"}}}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        TtsCategorySettings guidance = settings.Tts.GetCategory(TtsCategory.Guidance);
        Assert.Equal(TtsVoiceMode.Auto, guidance.VoiceMode);
        Assert.Equal(64, guidance.VoiceId.Length);
        TtsCategorySettings saves = settings.Tts.GetCategory(TtsCategory.Saves);
        Assert.Equal(TtsVoiceMode.Auto, saves.VoiceMode);
        Assert.Equal(string.Empty, saves.VoiceId);
    }

    [Fact]
    public void Json_NullCategoriesAreRepaired()
    {
        Assert.True(GameSettings.TryFromJson("{\"tts\": {\"categories\": null}}", out GameSettings settings));
        Assert.Equal(TtsCategoryCatalog.Count, settings.Tts.Categories.Count);
        Assert.False(settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
    }

    [Fact]
    public void Json_NullCategoryEntryIsRepairedWithDefault()
    {
        const string json = "{\"tts\": {\"categories\": {\"guidance\": null}}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        TtsCategorySettings guidance = settings.Tts.GetCategory(TtsCategory.Guidance);
        Assert.True(guidance.Enabled);
        Assert.Equal(TtsVoiceMode.Auto, guidance.VoiceMode);
        Assert.Equal(string.Empty, guidance.VoiceId);
    }

    [Fact]
    public void Json_DuplicateCaseVariantsPreferCanonicalKey()
    {
        const string json =
            "{\"tts\": {\"categories\": {\"FLIGHTFLAVOR\": {\"enabled\": true}, "
            + "\"flightFlavor\": {\"enabled\": false}}}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.Equal(TtsCategoryCatalog.Count, settings.Tts.Categories.Count);
        Assert.False(settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
        Assert.True(settings.Tts.ImportantOnly);
    }

    [Fact]
    public void Json_MissingCategoriesAreRecreatedWithDefaults()
    {
        const string json = "{\"tts\": {\"categories\": {\"saves\": {\"enabled\": false}}}}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.Equal(TtsCategoryCatalog.Count, settings.Tts.Categories.Count);
        Assert.False(settings.Tts.GetCategory(TtsCategory.Saves).Enabled);
        Assert.True(settings.Tts.GetCategory(TtsCategory.Wanted).Enabled);
        Assert.False(settings.Tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
    }

    [Fact]
    public void Settings_NormalizeCanonicalizesCategoriesAndIsIdempotent()
    {
        var tts = new TtsSettings
        {
            Categories = new Dictionary<string, TtsCategorySettings>
            {
                ["FlightFlavor"] = new() { Enabled = true, VoiceMode = (TtsVoiceMode)77, VoiceId = "  whisper  " },
                ["unknown"] = new() { Enabled = false },
            },
        };
        tts.Normalize();
        Assert.Equal(TtsCategoryCatalog.Count, tts.Categories.Count);
        Assert.DoesNotContain("unknown", tts.Categories.Keys);
        Assert.True(tts.GetCategory(TtsCategory.FlightFlavor).Enabled);
        Assert.False(tts.ImportantOnly);
        Assert.Equal(TtsVoiceMode.Auto, tts.GetCategory(TtsCategory.FlightFlavor).VoiceMode);
        Assert.Equal("whisper", tts.GetCategory(TtsCategory.FlightFlavor).VoiceId);
        Assert.True(tts.GetCategory(TtsCategory.FlightCritical).Enabled);

        var game = new GameSettings { Tts = tts };
        string first = game.ToJson();
        tts.Normalize();
        Assert.Equal(first, game.ToJson());
    }

    [Fact]
    public void Settings_CloneDeepCopiesCategories()
    {
        var original = new TtsSettings();
        TtsCategorySettings originalGuidance = original.GetCategory(TtsCategory.Guidance);
        originalGuidance.VoiceMode = TtsVoiceMode.Alien;
        originalGuidance.VoiceId = "alien_deep";
        originalGuidance.Enabled = false;

        TtsSettings clone = original.Clone();
        Assert.NotSame(originalGuidance, clone.GetCategory(TtsCategory.Guidance));
        clone.GetCategory(TtsCategory.Guidance).VoiceMode = TtsVoiceMode.System;
        clone.GetCategory(TtsCategory.Guidance).VoiceId = "ru_voice";
        clone.GetCategory(TtsCategory.Guidance).Enabled = true;
        clone.GetCategory(TtsCategory.Saves).Enabled = false;

        Assert.Equal(TtsVoiceMode.Alien, originalGuidance.VoiceMode);
        Assert.Equal("alien_deep", originalGuidance.VoiceId);
        Assert.False(originalGuidance.Enabled);
        Assert.True(original.GetCategory(TtsCategory.Saves).Enabled);
        Assert.False(original.ValueEquals(clone));
    }

    [Fact]
    public void Settings_ValueEqualsComparesScalarsAndCategories()
    {
        var a = new TtsSettings();
        var b = a.Clone();
        Assert.True(a.ValueEquals(b));
        Assert.True(TtsCategoryResolver.CategoriesEqual(a, b));

        b.GetCategory(TtsCategory.Wanted).VoiceMode = TtsVoiceMode.Procedural;
        Assert.False(a.ValueEquals(b));
        Assert.False(TtsCategoryResolver.CategoriesEqual(a, b));

        b = a.Clone();
        b.GetCategory(TtsCategory.Wanted).VoiceId = "dispatcher";
        Assert.False(TtsCategoryResolver.CategoriesEqual(a, b));

        b = a.Clone();
        b.GetCategory(TtsCategory.Wanted).Enabled = false;
        Assert.False(TtsCategoryResolver.CategoriesEqual(a, b));
        Assert.False(a.ValueEquals(null));
        Assert.False(TtsCategoryResolver.CategoriesEqual(a, null));
    }
}

public class TtsCategoryResolverTests
{
    [Fact]
    public void IsEnabled_RespectsGlobalAndCategorySwitches()
    {
        var settings = new TtsSettings();
        Assert.True(TtsCategoryResolver.IsEnabled(settings, TtsCategory.FlightCritical));
        Assert.False(TtsCategoryResolver.IsEnabled(settings, TtsCategory.FlightFlavor));

        settings.GetCategory(TtsCategory.Guidance).Enabled = false;
        Assert.False(TtsCategoryResolver.IsEnabled(settings, TtsCategory.Guidance));
        Assert.True(TtsCategoryResolver.IsEnabled(settings, TtsCategory.Achievements));

        settings.Enabled = false;
        Assert.False(TtsCategoryResolver.IsEnabled(settings, TtsCategory.FlightCritical));
        Assert.False(TtsCategoryResolver.IsEnabled(settings, TtsCategory.Achievements));
    }

    [Fact]
    public void ResolveMode_AutoUsesGlobalMode()
    {
        var settings = new TtsSettings { Mode = TtsMode.System };
        Assert.Equal(TtsMode.System, TtsCategoryResolver.ResolveMode(settings, TtsCategory.Saves));
        settings.Mode = TtsMode.Alien;
        Assert.Equal(TtsMode.Alien, TtsCategoryResolver.ResolveMode(settings, TtsCategory.Guidance));
    }

    [Fact]
    public void ResolveMode_CategoryOverrideWins()
    {
        var settings = new TtsSettings { Mode = TtsMode.Procedural };
        settings.GetCategory(TtsCategory.Achievements).VoiceMode = TtsVoiceMode.System;
        settings.GetCategory(TtsCategory.Guidance).VoiceMode = TtsVoiceMode.Alien;
        settings.GetCategory(TtsCategory.Wanted).VoiceMode = TtsVoiceMode.Procedural;

        Assert.Equal(TtsMode.System, TtsCategoryResolver.ResolveMode(settings, TtsCategory.Achievements));
        Assert.Equal(TtsMode.Alien, TtsCategoryResolver.ResolveMode(settings, TtsCategory.Guidance));
        Assert.Equal(TtsMode.Procedural, TtsCategoryResolver.ResolveMode(settings, TtsCategory.Wanted));
        Assert.Equal(TtsMode.Procedural, TtsCategoryResolver.ResolveMode(settings, TtsCategory.Saves));
    }

    [Fact]
    public void ResolveVoiceId_EmptyOverrideFallsBackToGlobal()
    {
        var settings = new TtsSettings { VoiceId = "dispatcher" };
        Assert.Equal("dispatcher", TtsCategoryResolver.ResolveVoiceId(settings, TtsCategory.Saves));
        settings.GetCategory(TtsCategory.Saves).VoiceId = "   ";
        Assert.Equal("dispatcher", TtsCategoryResolver.ResolveVoiceId(settings, TtsCategory.Saves));
        settings.GetCategory(TtsCategory.Saves).VoiceId = "  whisper  ";
        Assert.Equal("whisper", TtsCategoryResolver.ResolveVoiceId(settings, TtsCategory.Saves));
        settings.VoiceId = "   ";
        Assert.Equal("ship_ai", TtsCategoryResolver.ResolveVoiceId(settings, TtsCategory.Wanted));
    }

    [Fact]
    public void Resolve_ReturnsCombinedRoute()
    {
        var settings = new TtsSettings { Mode = TtsMode.Procedural, VoiceId = "ship_ai" };
        settings.GetCategory(TtsCategory.Guidance).VoiceMode = TtsVoiceMode.System;
        settings.GetCategory(TtsCategory.Guidance).VoiceId = "ru_voice";

        TtsVoiceRoute route = TtsCategoryResolver.Resolve(settings, TtsCategory.Guidance);
        Assert.True(route.Enabled);
        Assert.Equal(TtsMode.System, route.Mode);
        Assert.Equal("ru_voice", route.VoiceId);

        TtsVoiceRoute flavor = TtsCategoryResolver.Resolve(settings, TtsCategory.FlightFlavor);
        Assert.False(flavor.Enabled);
        Assert.Equal(TtsMode.Procedural, flavor.Mode);
        Assert.Equal("ship_ai", flavor.VoiceId);
    }

    [Fact]
    public void ResolveProceduralProfile_UsesCategoryPreset()
    {
        var settings = new TtsSettings { VoiceId = "ship_ai" };
        settings.GetCategory(TtsCategory.Guidance).VoiceId = "whisper";
        VoiceProfile profile = TtsCategoryResolver.ResolveProceduralProfile(settings, TtsCategory.Guidance, 123UL);
        Assert.Equal("whisper", profile.Id);
        Assert.True(profile.Breathiness >= 0.75f);

        VoiceProfile global = TtsCategoryResolver.ResolveProceduralProfile(settings, TtsCategory.Saves, 123UL);
        Assert.Equal("ship_ai", global.Id);
    }

    [Fact]
    public void ResolveProceduralProfile_CustomVoiceIdIsDeterministicFromWorldSeed()
    {
        var settings = new TtsSettings();
        settings.GetCategory(TtsCategory.Achievements).VoiceId = "race_kharr";

        VoiceProfile first = TtsCategoryResolver.ResolveProceduralProfile(settings, TtsCategory.Achievements, 42UL);
        VoiceProfile second = TtsCategoryResolver.ResolveProceduralProfile(settings, TtsCategory.Achievements, 42UL);
        VoiceProfile otherSeed = TtsCategoryResolver.ResolveProceduralProfile(settings, TtsCategory.Achievements, 43UL);

        Assert.Equal("race_kharr", first.Id);
        Assert.Equal(first.ToJson(), second.ToJson());
        Assert.NotEqual(first.ToJson(), otherSeed.ToJson());
    }
}

public class TtsCategoryQueueAndPolicyTests
{
    private static TtsAnnouncement Say(
        string key,
        TtsPriority priority,
        TtsCategory category = TtsCategory.FlightImportant)
        => new(key, "Текст", priority, null, category);

    [Fact]
    public void Announcement_DefaultCategoryIsFlightImportant()
    {
        var legacy = new TtsAnnouncement("k", "Текст", TtsPriority.Important);
        Assert.Equal(TtsCategory.FlightImportant, legacy.Category);
        var explicitCategory = new TtsAnnouncement("k", "Текст", TtsPriority.Important, null, TtsCategory.Saves);
        Assert.Equal(TtsCategory.Saves, explicitCategory.Category);
    }

    [Fact]
    public void Queue_DropsDisabledCategory()
    {
        var queue = new TtsAnnouncementQueue();
        queue.SetCategoryEnabled(TtsCategory.Saves, false);
        Assert.False(queue.IsCategoryEnabled(TtsCategory.Saves));
        Assert.True(queue.IsCategoryEnabled(TtsCategory.Wanted));

        Assert.False(queue.TryEnqueue(Say("save", TtsPriority.Critical, TtsCategory.Saves), 1.0));
        Assert.Equal(1, queue.RejectedCount);
        Assert.Equal(0, queue.Count);
        Assert.True(queue.TryEnqueue(Say("wanted", TtsPriority.Important, TtsCategory.Wanted), 1.0));
        Assert.Equal(1, queue.AcceptedCount);
    }

    [Fact]
    public void Queue_CategoryFilterCanBeReenabledAndReset()
    {
        var queue = new TtsAnnouncementQueue();
        queue.SetCategoryEnabled(TtsCategory.Guidance, false);
        Assert.False(queue.TryEnqueue(Say("g", TtsPriority.Important, TtsCategory.Guidance), 1.0));
        queue.SetCategoryEnabled(TtsCategory.Guidance, true);
        Assert.True(queue.TryEnqueue(Say("g", TtsPriority.Important, TtsCategory.Guidance), 1.0));

        queue.SetCategoryEnabled(TtsCategory.Saves, false);
        queue.ResetCategoryFilter();
        Assert.True(queue.IsCategoryEnabled(TtsCategory.Saves));
    }

    [Fact]
    public void Queue_PreservesCategoryOnDequeue()
    {
        var queue = new TtsAnnouncementQueue();
        Assert.True(queue.TryEnqueue(Say("wanted", TtsPriority.Critical, TtsCategory.Wanted), 1.0));
        Assert.True(queue.TryDequeue(out TtsAnnouncement? item));
        Assert.Equal(TtsCategory.Wanted, item!.Category);
    }

    [Fact]
    public void Queue_DropsDuplicateThatIsStillWaiting()
    {
        // Регрессия: пока фраза ждёт в очереди, кулдаун ещё не выставлен, и то же событие
        // ставилось второй раз — одна и та же новость звучала дважды подряд.
        var queue = new TtsAnnouncementQueue();
        Assert.True(queue.TryEnqueue(Say("fuel-low", TtsPriority.Critical), 0.0));
        Assert.False(queue.TryEnqueue(Say("fuel-low", TtsPriority.Critical), 0.0));
        Assert.Equal(1, queue.Count);
        Assert.Equal(1, queue.RejectedCount);
        Assert.Equal(1, queue.AcceptedCount);

        // Разные ключи с одинаковым текстом — разные события, их не склеиваем.
        Assert.True(queue.TryEnqueue(Say("hull-critical", TtsPriority.Critical), 0.0));
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void Queue_FlavorCategoryDisabledEvenWhenImportantOnlyOff()
    {
        var queue = new TtsAnnouncementQueue { ImportantOnly = false };
        queue.SetCategoryEnabled(TtsCategory.FlightFlavor, false);
        Assert.False(queue.TryEnqueue(Say("lore", TtsPriority.Flavor, TtsCategory.FlightFlavor), 1.0));
        Assert.True(queue.TryEnqueue(Say("lore2", TtsPriority.Flavor, TtsCategory.NpcDialogue), 1.0));
    }

    [Fact]
    public void Queue_ImportantOnlyStillDropsFlavorPriority()
    {
        var queue = new TtsAnnouncementQueue { ImportantOnly = true };
        Assert.False(queue.TryEnqueue(Say("lore", TtsPriority.Flavor, TtsCategory.NpcDialogue), 1.0));
        Assert.True(queue.TryEnqueue(Say("dock", TtsPriority.Important, TtsCategory.FlightImportant), 1.0));
    }

    [Theory]
    [InlineData("fuel-low")]
    [InlineData("ship-destroyed")]
    [InlineData("hull-critical")]
    [InlineData("danger-foo")]
    [InlineData("autonav-denied")]
    public void NoticePolicy_CriticalCodesMapToFlightCritical(string code)
    {
        Assert.Equal(TtsCategory.FlightCritical, TtsNoticePolicy.CategoryFor(NoticeKind.Info, code));
        Assert.Equal(TtsPriority.Critical, TtsNoticePolicy.PriorityFor(NoticeKind.Info, code));
    }

    [Fact]
    public void NoticePolicy_DangerKindAndCriticalCodesMapToFlightCritical()
    {
        Assert.Equal(TtsCategory.FlightCritical, TtsNoticePolicy.CategoryFor(NoticeKind.Danger, "hull"));
        Assert.Equal(TtsCategory.FlightCritical, TtsNoticePolicy.CategoryFor(NoticeKind.Danger, null));
        Assert.Equal(TtsCategory.FlightCritical, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "run-time-10"));
        Assert.Equal(TtsCategory.FlightCritical, TtsNoticePolicy.CategoryFor(NoticeKind.Warning, "takeoff-denied"));
    }

    [Theory]
    [InlineData("wanted-scan")]
    [InlineData("wanted-dock-refused")]
    public void NoticePolicy_WantedCodesMapToWanted(string code)
    {
        Assert.Equal(TtsCategory.Wanted, TtsNoticePolicy.CategoryFor(NoticeKind.Warning, code));
        Assert.Equal(TtsPriority.Critical, TtsNoticePolicy.PriorityFor(NoticeKind.Warning, code));
    }

    [Fact]
    public void NoticePolicy_WantedLevelCodeKeepsImportantPriority()
    {
        Assert.Equal(TtsCategory.Wanted, TtsNoticePolicy.CategoryFor(NoticeKind.Warning, "wanted-2"));
        Assert.Equal(TtsPriority.Important, TtsNoticePolicy.PriorityFor(NoticeKind.Warning, "wanted-2"));
    }

    [Fact]
    public void NoticePolicy_WarningAndSuccessMapToFlightImportant()
    {
        Assert.Equal(TtsCategory.FlightImportant, TtsNoticePolicy.CategoryFor(NoticeKind.Warning, "trade-denied"));
        Assert.Equal(TtsCategory.FlightImportant, TtsNoticePolicy.CategoryFor(NoticeKind.Success, "mission-accepted"));
        Assert.Equal(TtsCategory.FlightImportant, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "refuel-full"));
        Assert.Equal(TtsCategory.FlightImportant, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "takeoff-started"));
        Assert.Equal(TtsCategory.FlightImportant, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "mission-ready"));
    }

    [Fact]
    public void NoticePolicy_InfoMapsToFlavor()
    {
        Assert.Equal(TtsCategory.FlightFlavor, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "run-started"));
        Assert.Equal(TtsCategory.FlightFlavor, TtsNoticePolicy.CategoryFor(NoticeKind.Info, null));
        Assert.Equal(TtsCategory.FlightFlavor, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "   "));
    }

    [Fact]
    public void NoticePolicy_ReservedPrefixesMapToReservedCategories()
    {
        Assert.Equal(TtsCategory.HorrorFear, TtsNoticePolicy.CategoryFor(NoticeKind.Warning, "horror-panic"));
        Assert.Equal(TtsCategory.HorrorFear, TtsNoticePolicy.CategoryFor(NoticeKind.Warning, "fear-brick"));
        Assert.Equal(TtsCategory.DiaryMedia, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "diary-entry"));
        Assert.Equal(TtsCategory.DiaryMedia, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "media-news"));
        Assert.Equal(TtsCategory.DiaryMedia, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "news-flash"));
        Assert.Equal(TtsCategory.NpcDialogue, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "npc-greet"));
        Assert.Equal(TtsCategory.NpcDialogue, TtsNoticePolicy.CategoryFor(NoticeKind.Info, "dialogue-reply"));
    }
}
