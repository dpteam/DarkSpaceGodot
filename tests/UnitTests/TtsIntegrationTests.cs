using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Language;
using DarkSpace.Core.Simulation.Missions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class TtsQueueTests
{
    private static TtsAnnouncement Say(string key, TtsPriority priority, string text = "Текст")
        => new(key, text, priority);

    [Fact]
    public void Queue_OrdersCriticalBeforeImportantAndFlavor()
    {
        var queue = new TtsAnnouncementQueue();
        Assert.True(queue.TryEnqueue(Say("flavor", TtsPriority.Flavor), 0.0));
        Assert.True(queue.TryEnqueue(Say("important", TtsPriority.Important), 0.1));
        Assert.True(queue.TryEnqueue(Say("critical", TtsPriority.Critical), 0.2));

        Assert.True(queue.TryDequeue(out TtsAnnouncement? first));
        Assert.True(queue.TryDequeue(out TtsAnnouncement? second));
        Assert.True(queue.TryDequeue(out TtsAnnouncement? third));
        Assert.Equal("critical", first!.Key);
        Assert.Equal("important", second!.Key);
        Assert.Equal("flavor", third!.Key);
        Assert.False(queue.TryDequeue(out _));
    }

    [Fact]
    public void Queue_KeepsFifoWithinSamePriority()
    {
        var queue = new TtsAnnouncementQueue();
        queue.TryEnqueue(Say("a", TtsPriority.Important), 0.0);
        queue.TryEnqueue(Say("b", TtsPriority.Important), 0.1);
        queue.TryDequeue(out TtsAnnouncement? first);
        queue.TryDequeue(out TtsAnnouncement? second);
        Assert.Equal("a", first!.Key);
        Assert.Equal("b", second!.Key);
    }

    [Fact]
    public void Queue_DeduplicatesWithinCooldown()
    {
        var queue = new TtsAnnouncementQueue();
        Assert.True(queue.TryEnqueue(Say("fuel-low", TtsPriority.Critical), 10.0));
        queue.TryDequeue(out TtsAnnouncement? first);
        queue.MarkPlayed(first!, 10.0);

        Assert.False(queue.TryEnqueue(Say("fuel-low", TtsPriority.Critical), 10.5));
        Assert.True(queue.TryEnqueue(Say("fuel-low", TtsPriority.Critical), 12.5));
    }

    [Fact]
    public void Queue_ImportantOnlyDropsFlavor()
    {
        var queue = new TtsAnnouncementQueue { ImportantOnly = true };
        Assert.False(queue.TryEnqueue(Say("lore", TtsPriority.Flavor), 0.0));
        Assert.True(queue.TryEnqueue(Say("dock", TtsPriority.Important), 0.1));
        Assert.Equal(1, queue.RejectedCount);
    }

    [Fact]
    public void Queue_OverloadDropsFlavorButKeepsImportant()
    {
        var queue = new TtsAnnouncementQueue { Overloaded = true };
        Assert.False(queue.TryEnqueue(Say("lore", TtsPriority.Flavor), 0.0));
        Assert.True(queue.TryEnqueue(Say("dock", TtsPriority.Important), 0.1));
    }

    [Fact]
    public void Queue_OverflowEvictsLowestPriorityOnlyWhenNewIsHigher()
    {
        var queue = new TtsAnnouncementQueue(capacity: 2);
        Assert.True(queue.TryEnqueue(Say("f1", TtsPriority.Flavor), 0.0));
        Assert.True(queue.TryEnqueue(Say("f2", TtsPriority.Flavor), 0.1));
        Assert.True(queue.TryEnqueue(Say("crit", TtsPriority.Critical), 0.2));
        Assert.Equal(2, queue.Count);
        Assert.False(queue.TryEnqueue(Say("f3", TtsPriority.Flavor), 0.3));
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void Queue_RejectsEmptyTextAndNonFiniteTime()
    {
        var queue = new TtsAnnouncementQueue();
        Assert.False(queue.TryEnqueue(Say("empty", TtsPriority.Critical, "  "), 0.0));
        Assert.False(queue.TryEnqueue(Say("nan", TtsPriority.Critical), double.NaN));
    }

    [Fact]
    public void Queue_InterruptOnlyForStrictlyHigherPriority()
    {
        TtsAnnouncement important = Say("important", TtsPriority.Important);
        TtsAnnouncement critical = Say("critical", TtsPriority.Critical);
        TtsAnnouncement important2 = Say("important2", TtsPriority.Important);
        Assert.True(TtsAnnouncementQueue.ShouldInterrupt(important, critical));
        Assert.False(TtsAnnouncementQueue.ShouldInterrupt(critical, important));
        Assert.False(TtsAnnouncementQueue.ShouldInterrupt(important, important2));
        Assert.False(TtsAnnouncementQueue.ShouldInterrupt(null, important));
    }
}

public class TtsSettingsTests
{
    [Fact]
    public void GameSettings_DefaultTtsIsEnabledAndProcedural()
    {
        var settings = new GameSettings();
        Assert.NotNull(settings.Tts);
        Assert.True(settings.Tts.Enabled);
        Assert.Equal(TtsMode.Procedural, settings.Tts.Mode);
        Assert.Equal(TtsLanguage.Russian, settings.Tts.Language);
        Assert.True(settings.Tts.SubtitlesEnabled);
        Assert.True(settings.Tts.ImportantOnly);
    }

    [Fact]
    public void GameSettings_OldJsonWithoutTtsGetsDefaults()
    {
        const string json = "{\"masterVolume\": 0.5, \"adhdMode\": false}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.NotNull(settings.Tts);
        Assert.True(settings.Tts.Enabled);
        Assert.Equal(TtsMode.Procedural, settings.Tts.Mode);
    }

    [Fact]
    public void GameSettings_NullTtsSectionIsRepairedByNormalize()
    {
        const string json = "{\"tts\": null}";
        Assert.True(GameSettings.TryFromJson(json, out GameSettings settings));
        Assert.NotNull(settings.Tts);
        Assert.Equal("ship_ai", settings.Tts.VoiceId);
    }

    [Fact]
    public void GameSettings_TtsRoundTripsJson()
    {
        var settings = new GameSettings();
        settings.Tts.Mode = TtsMode.System;
        settings.Tts.Language = TtsLanguage.Polish;
        settings.Tts.VoiceId = "pl_voice";
        settings.Tts.Volume = 0.42f;
        settings.Tts.Rate = 1.35f;
        settings.Tts.Pitch = 0.8f;
        settings.Tts.SubtitleSize = TtsSubtitleSize.Large;
        settings.Tts.ImportantOnly = false;

        Assert.True(GameSettings.TryFromJson(settings.ToJson(), out GameSettings parsed));
        Assert.Equal(TtsMode.System, parsed.Tts.Mode);
        Assert.Equal(TtsLanguage.Polish, parsed.Tts.Language);
        Assert.Equal("pl_voice", parsed.Tts.VoiceId);
        Assert.Equal(0.42f, parsed.Tts.Volume, 3);
        Assert.Equal(TtsSubtitleSize.Large, parsed.Tts.SubtitleSize);
        Assert.False(parsed.Tts.ImportantOnly);
    }

    [Fact]
    public void TtsSettings_NormalizeClampsAndRepairs()
    {
        var tts = new TtsSettings
        {
            Volume = float.NaN,
            Rate = 99f,
            Pitch = -5f,
            VoiceId = "  ",
            Mode = (TtsMode)42,
            Language = (TtsLanguage)42,
            SubtitleSize = (TtsSubtitleSize)42,
        };
        tts.Normalize();
        Assert.Equal(TtsSettings.DefaultVolume, tts.Volume);
        Assert.Equal(2f, tts.Rate);
        Assert.Equal(0.5f, tts.Pitch);
        Assert.Equal("ship_ai", tts.VoiceId);
        Assert.Equal(TtsMode.Procedural, tts.Mode);
        Assert.Equal(TtsLanguage.Russian, tts.Language);
        Assert.Equal(TtsSubtitleSize.Normal, tts.SubtitleSize);
    }

    [Fact]
    public void TtsSettings_CloneIsIndependent()
    {
        var tts = new TtsSettings { Volume = 0.2f };
        TtsSettings clone = tts.Clone();
        clone.Volume = 0.9f;
        Assert.NotEqual(tts.Volume, clone.Volume);
    }
}

public class TtsVoiceSelectorTests
{
    private static readonly TtsSystemVoice[] Voices =
    {
        new("en_us", "en_US", "English US"),
        new("ru_ru", "ru_RU", "Русский"),
        new("pl_pl", "pl_PL", "Polski"),
    };

    [Fact]
    public void Select_PrefersSavedVoiceOfRequestedLanguage()
    {
        string? id = TtsVoiceSelector.Select(Voices, TtsLanguage.Russian, "ru_ru", out TtsVoiceMatch match);
        Assert.Equal("ru_ru", id);
        Assert.Equal(TtsVoiceMatch.Preferred, match);
    }

    [Fact]
    public void Select_FallsBackToSameLanguageWithoutSavedVoice()
    {
        string? id = TtsVoiceSelector.Select(Voices, TtsLanguage.Polish, "not-there", out TtsVoiceMatch match);
        Assert.Equal("pl_pl", id);
        Assert.Equal(TtsVoiceMatch.SameLanguage, match);
    }

    [Fact]
    public void Select_FallsBackToOtherLanguageWhenLanguageMissing()
    {
        string? id = TtsVoiceSelector.Select(Voices, TtsLanguage.Lithuanian, "lt_lt", out TtsVoiceMatch match);
        Assert.Equal("en_us", id);
        Assert.Equal(TtsVoiceMatch.FallbackOther, match);
    }

    [Fact]
    public void Select_ReturnsNoneForEmptyList()
    {
        Assert.Null(TtsVoiceSelector.Select(Array.Empty<TtsSystemVoice>(), TtsLanguage.Russian, null, out TtsVoiceMatch match));
        Assert.Equal(TtsVoiceMatch.None, match);
    }

    [Theory]
    [InlineData("ru_RU", TtsLanguage.Russian, true)]
    [InlineData("ru", TtsLanguage.Russian, true)]
    [InlineData("rus_RU", TtsLanguage.Russian, false)]
    [InlineData("en_US", TtsLanguage.Russian, false)]
    public void Matches_UsesLanguagePrefix(string code, TtsLanguage language, bool expected)
        => Assert.Equal(expected, TtsVoiceSelector.Matches(code, language));
}

public class TtsSubtitleFormatterTests
{
    [Fact]
    public void Format_WrapsOnWordBoundaries()
    {
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format(
            "Критическое предупреждение о топливе и корпусе корабля",
            20,
            2);
        Assert.Equal(2, subtitle.Lines.Length);
        Assert.All(subtitle.Lines, line => Assert.True(line.Length <= 20));
    }

    [Fact]
    public void Format_TruncatesWithEllipsis()
    {
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format(
            "Очень длинное сообщение бортового компьютера, которое не помещается в две строки",
            18,
            2);
        Assert.True(subtitle.Truncated);
        Assert.EndsWith("…", subtitle.Lines[^1]);
    }

    [Fact]
    public void Format_NormalizesWhitespaceAndEmpty()
    {
        Assert.Equal("два слова", TtsSubtitleFormatter.Normalize("  два\r\n\tслова  "));
        TtsSubtitle empty = TtsSubtitleFormatter.Format("   ");
        Assert.False(empty.HasText);
    }

    [Fact]
    public void Format_HardSplitsLongWord()
    {
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format("суперкалифраджилистикэкспиалидоция", 10, 2);
        Assert.True(subtitle.HasText);
        Assert.All(subtitle.Lines, line => Assert.True(line.Length <= 10));
    }

    [Fact]
    public void Format_SingleLineLongWord_IsTruncatedInsteadOfVanishing()
    {
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format("abcdefghijkl", 8, 1);
        Assert.True(subtitle.HasText);
        Assert.True(subtitle.Truncated);
        Assert.Single(subtitle.Lines);
        Assert.EndsWith("…", subtitle.Lines[0]);
        Assert.True(subtitle.Lines[0].Length <= 8);
    }

    [Fact]
    public void Format_LongWordFillsAllAvailableLinesBeforeTruncating()
    {
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format(new string('ж', 30), 10, 2);
        Assert.True(subtitle.Truncated);
        Assert.Equal(2, subtitle.Lines.Length);
        Assert.All(subtitle.Lines, line => Assert.True(line.Length <= 10));
        Assert.EndsWith("…", subtitle.Lines[^1]);
    }

    [Fact]
    public void Format_ClampsExtremeLimitsToProtectMemoryAndScreen()
    {
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format(new string('x', 2000), 10_000, 100_000);
        Assert.True(subtitle.HasText);
        Assert.True(subtitle.Lines.Length <= TtsSubtitleFormatter.MaxLines);
        Assert.All(subtitle.Lines, line => Assert.True(line.Length <= TtsSubtitleFormatter.MaxCharsPerLine));
    }

    [Fact]
    public void Format_KeepsTextWhenSingleLineCannotFitWord()
    {
        // Регрессия: при maxLines = 1 слово длиннее строки выбрасывалось целиком,
        // и субтитр исчезал без признака усечения.
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format("абракадабра", 8, 1);
        Assert.True(subtitle.Truncated);
        Assert.Single(subtitle.Lines);
        Assert.Equal("абракад…", subtitle.Lines[0]);
    }

    [Fact]
    public void Format_CountsRunesAndNeverSplitsSurrogatePairs()
    {
        string rockets = string.Concat(Enumerable.Repeat("🚀", 5));
        TtsSubtitle single = TtsSubtitleFormatter.Format(rockets, 8, 2);
        Assert.False(single.Truncated);
        Assert.Equal(rockets, single.Lines[0]);

        string longRockets = string.Concat(Enumerable.Repeat("🚀", 12));
        TtsSubtitle split = TtsSubtitleFormatter.Format(longRockets, 8, 2);
        Assert.Equal(2, split.Lines.Length);
        Assert.Equal(string.Concat(Enumerable.Repeat("🚀", 8)), split.Lines[0]);
        Assert.Equal(string.Concat(Enumerable.Repeat("🚀", 4)), split.Lines[1]);
        Assert.All(split.Lines, line => Assert.DoesNotContain(line, "\uFFFD"));
        Assert.All(split.Lines, line =>
        {
            for (int i = 0; i < line.Length; i++)
            {
                if (char.IsHighSurrogate(line[i]))
                {
                    Assert.True(i + 1 < line.Length && char.IsLowSurrogate(line[i + 1]), "Пара суррогатов разрезана.");
                }
            }
        });
    }

    [Fact]
    public void Format_TruncatesEmojiLineWithoutBrokenSurrogate()
    {
        string rockets = string.Concat(Enumerable.Repeat("🚀", 12));
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format(rockets, 8, 1);
        Assert.True(subtitle.Truncated);
        Assert.Single(subtitle.Lines);
        Assert.EndsWith("…", subtitle.Lines[0]);
        for (int i = 0; i < subtitle.Lines[0].Length; i++)
        {
            char symbol = subtitle.Lines[0][i];
            if (char.IsHighSurrogate(symbol))
            {
                Assert.True(i + 1 < subtitle.Lines[0].Length && char.IsLowSurrogate(subtitle.Lines[0][i + 1]));
            }
        }
    }
}

public class TtsNoticePolicyTests
{
    [Fact]
    public void PriorityFor_DangerIsCritical()
        => Assert.Equal(TtsPriority.Critical, TtsNoticePolicy.PriorityFor(NoticeKind.Danger, "hull"));

    [Fact]
    public void PriorityFor_FuelLowOverridesInfoKind()
        => Assert.Equal(TtsPriority.Critical, TtsNoticePolicy.PriorityFor(NoticeKind.Info, "fuel-low"));

    [Fact]
    public void PriorityFor_InfoIsFlavor()
        => Assert.Equal(TtsPriority.Flavor, TtsNoticePolicy.PriorityFor(NoticeKind.Info, "run-started"));

    [Fact]
    public void KeyFor_PrefersStableCode()
    {
        var notice = new SimulationNotice(7, NoticeKind.Info, "fuel-low", "Топливо");
        Assert.Equal("notice:fuel-low", TtsNoticePolicy.KeyFor(notice));
    }

    [Fact]
    public void Sanitize_RemovesControlCharacters()
        => Assert.Equal("Щит 20%", TtsNoticePolicy.Sanitize("  Щит\u0000\n 20%  "));
}

public class AlienTtsSpeechTests
{
    private static readonly Lazy<AlienLanguage> Language = new(() => AlienLanguage.Generate(0x1234_5678UL, 0x0BAD_F00DUL));

    [Fact]
    public void TryBuild_ProducesDeterministicPhonemes()
    {
        Assert.True(AlienTtsSpeech.TryBuild(Language.Value, "Стыковка завершена.", out AlienTtsSpeechResult? first));
        Assert.True(AlienTtsSpeech.TryBuild(Language.Value, "Стыковка завершена.", out AlienTtsSpeechResult? second));
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.AlienText, second!.AlienText);
        Assert.Equal(first.Phonemes, second.Phonemes);
        Assert.Contains("ˈ", first.Phonemes);
        Assert.False(string.IsNullOrWhiteSpace(first.AlienText));
    }

    [Fact]
    public void TryBuild_DifferentTextDifferentPhonemes()
    {
        Assert.True(AlienTtsSpeech.TryBuild(Language.Value, "Опасность.", out AlienTtsSpeechResult? first));
        Assert.True(AlienTtsSpeech.TryBuild(Language.Value, "Стыковка.", out AlienTtsSpeechResult? second));
        Assert.NotEqual(first!.Phonemes, second!.Phonemes);
    }

    [Fact]
    public void TryBuild_RejectsEmptyText()
    {
        Assert.False(AlienTtsSpeech.TryBuild(Language.Value, "   ", out AlienTtsSpeechResult? result));
        Assert.Null(result);
    }

    [Fact]
    public void ToVoiceProfile_StaysInSafeRanges()
    {
        VoiceProfile profile = AlienTtsSpeech.ToVoiceProfile(Language.Value.Voice);
        Assert.InRange(profile.BasePitchHz, 60f, 500f);
        Assert.InRange(profile.Speed, 0.4f, 2.5f);
        Assert.InRange(profile.Mouth, 0f, 1f);
        Assert.InRange(profile.Throat, 0f, 1f);
    }
}

public class TtsProceduralDeterminismTests
{
    [Fact]
    public void SpeechSynth_AnnouncementSeedIsStable()
    {
        VoiceProfile profile = VoicePresetCatalog.Find("ship_ai")!;
        SpeechResult first = SpeechSynth.Render(SpeechRequest.FromText("Топливо на исходе.", profile, 42UL));
        SpeechResult second = SpeechSynth.Render(SpeechRequest.FromText("Топливо на исходе.", profile, 42UL));
        Assert.Equal(first.Frames, second.Frames);
        Assert.Equal(first.Audio.Left, second.Audio.Left);
        Assert.True(first.DurationSeconds > 0.2);
    }
}
