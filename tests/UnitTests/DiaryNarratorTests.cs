using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты рассказчика: тона, детерминизм, подстановки, безопасность и лимиты.</summary>
public sealed class DiaryNarratorTests
{
    private const ulong WorldSeed = 3_141_592UL;

    [Fact]
    public void AllTonesAndKinds_ProduceNonEmptySafeNarration()
    {
        var narrator = new DiaryNarrator();
        foreach (DiaryTone tone in Enum.GetValues<DiaryTone>())
        {
            foreach (DiaryEventKind kind in Enum.GetValues<DiaryEventKind>())
            {
                DiaryEvent evt = DiaryEvent.Create(
                    kind,
                    5_000,
                    Place(),
                    participants: new[] { "Ксения" },
                    tags: new[] { "тест" },
                    itemName: "Гравюра",
                    numberA: 1_000,
                    sourceKey: "all:" + (int)kind);
                DiaryNarration narration = narrator.Narrate(evt, tone, WorldSeed);

                Assert.False(string.IsNullOrWhiteSpace(narration.Title));
                Assert.False(string.IsNullOrWhiteSpace(narration.Text));
                Assert.True(narration.Title.Length <= DiaryEntry.MaxTitleLength);
                Assert.True(narration.Text.Length <= DiaryEntry.MaxTextLength);
                Assert.InRange(narration.Tags.Count, 1, DiaryEntry.MaxTags);
                Assert.Equal(tone, narration.Tone);
                Assert.DoesNotContain("{", narration.Title, StringComparison.Ordinal);
                Assert.DoesNotContain("{", narration.Text, StringComparison.Ordinal);
                Assert.False(ContainsControl(narration.Title));
                Assert.False(ContainsControl(narration.Text));
            }
        }
    }

    [Fact]
    public void Narration_IsDeterministicForSameSeed()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.Artifact, 900, Place(), itemName: "Гравюра", sourceKey: "art:1");

        DiaryNarration first = narrator.Narrate(evt, DiaryTone.Tabloid, WorldSeed);
        DiaryNarration second = narrator.Narrate(evt, DiaryTone.Tabloid, WorldSeed);

        Assert.Equal(first.Title, second.Title);
        Assert.Equal(first.Text, second.Text);
        Assert.Equal(first.Seed, second.Seed);
    }

    [Fact]
    public void DifferentSeeds_ProduceTemplateVariants()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.Meeting, 100, Place(), sourceKey: "meet:1");
        var titles = new HashSet<string>(StringComparer.Ordinal);
        var texts = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 24; seed++)
        {
            DiaryNarration narration = narrator.Narrate(evt, DiaryTone.TiredPilot, seed);
            titles.Add(narration.Title);
            texts.Add(narration.Text);
        }

        Assert.True(titles.Count > 1, "Разные миры должны получать разные заголовки.");
        Assert.True(texts.Count > 1, "Разные миры должны получать разные тексты.");
    }

    [Fact]
    public void ToneChangesTitleAndText()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.Alliance, 500, Place(), sourceKey: "ally:1");

        DiaryNarration dry = narrator.Narrate(evt, DiaryTone.DryLog, WorldSeed);
        DiaryNarration tabloid = narrator.Narrate(evt, DiaryTone.Tabloid, WorldSeed);
        DiaryNarration pirate = narrator.Narrate(evt, DiaryTone.Pirate, WorldSeed);

        Assert.NotEqual(dry.Title, tabloid.Title);
        Assert.NotEqual(dry.Title, pirate.Title);
        Assert.NotEqual(dry.Text, tabloid.Text);
    }

    [Fact]
    public void SubstitutesSystemPlaceAndParticipant()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.Meeting,
            100,
            Place(),
            participants: new[] { "Ксения" },
            sourceKey: "meet:2");

        bool systemSeen = false;
        bool participantSeen = false;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            DiaryNarration narration = narrator.Narrate(evt, DiaryTone.DryLog, seed);
            string combined = narration.Title + "\n" + narration.Text;
            systemSeen |= combined.Contains("Sol", StringComparison.Ordinal);
            participantSeen |= combined.Contains("Ксения", StringComparison.Ordinal);
        }

        Assert.True(systemSeen, "Имя системы должно попадать в текст хотя бы в части вариантов.");
        Assert.True(participantSeen, "Имя участника должно попадать в текст хотя бы в части вариантов.");
    }

    [Fact]
    public void SubstitutesItemAndNumber()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.RareFind,
            700,
            Place(),
            itemName: "Фолиант науки",
            numberA: 125_000,
            sourceKey: "find:2");

        bool itemSeen = false;
        bool numberSeen = false;
        for (ulong seed = 1; seed <= 48; seed++)
        {
            DiaryNarration pirate = narrator.Narrate(evt, DiaryTone.Pirate, seed);
            DiaryNarration tabloid = narrator.Narrate(evt, DiaryTone.Tabloid, seed);
            itemSeen |= pirate.Text.Contains("Фолиант науки", StringComparison.Ordinal);
            numberSeen |= tabloid.Text.Contains("125000", StringComparison.Ordinal);
        }

        Assert.True(itemSeen);
        Assert.True(numberSeen);
    }

    [Fact]
    public void ArchitectTone_KeepsItsVoice()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.SecretSystem, 100, Place(), sourceKey: "secret:1");

        bool architectSeen = false;
        for (ulong seed = 1; seed <= 32; seed++)
        {
            DiaryNarration narration = narrator.Narrate(evt, DiaryTone.Architect, seed);
            architectSeen |= narration.Title.Contains("Архитектор", StringComparison.Ordinal)
                || narration.Text.Contains("Мы ", StringComparison.Ordinal);
        }

        Assert.True(architectSeen);
        Assert.Equal(DiaryTone.Architect, DiaryToneCatalog.Get(DiaryTone.Architect).Tone);
    }

    [Fact]
    public void SanitizesControlCharactersInSubjectAndParticipants()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.FunnyIncident,
            100,
            Place(),
            subject: "стыковка\n\tс грузовым   кораблём",
            participants: new[] { "Ксю\nша" },
            sourceKey: "funny:2");

        DiaryNarration narration = narrator.Narrate(evt, DiaryTone.DryLog, WorldSeed);
        Assert.False(ContainsControl(narration.Title));
        Assert.False(ContainsControl(narration.Text));
        Assert.DoesNotContain("  ", narration.Title, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", narration.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void MasksPrivatePathsMailAndTokens()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.Anomaly,
            100,
            Place(),
            subject: @"сигнал из C:\Users\bob\ship.log, почта bob@example.com, token=abc123",
            sourceKey: "anomaly:1");

        DiaryNarration narration = narrator.Narrate(evt, DiaryTone.DryLog, WorldSeed);
        string combined = narration.Title + "\n" + narration.Text;

        Assert.DoesNotContain("bob@example.com", combined, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token=abc123", combined, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\Users\bob", combined, StringComparison.OrdinalIgnoreCase);
        Assert.False(DiarySafety.ContainsPrivateData(combined));
    }

    [Fact]
    public void MergesTagsAndCapsTheirCount()
    {
        var narrator = new DiaryNarrator();
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.CrewDeath,
            100,
            Place(),
            tags: new[] { "a", "b", "c", "d", "e", "f", "g", "h" },
            sourceKey: "death:3");

        DiaryNarration narration = narrator.Narrate(evt, DiaryTone.DryLog, WorldSeed);
        Assert.Equal(DiaryEntry.MaxTags, narration.Tags.Count);
        Assert.Contains("a", narration.Tags);
        Assert.Contains("гибель", narration.Tags);
    }

    [Fact]
    public void MoodAndImportanceComeFromEventProfile()
    {
        var narrator = new DiaryNarrator();
        DiaryNarration death = narrator.Narrate(
            DiaryEvent.Create(DiaryEventKind.CrewDeath, 100, Place(), sourceKey: "death:4"),
            DiaryTone.DryLog,
            WorldSeed);
        DiaryNarration funny = narrator.Narrate(
            DiaryEvent.Create(DiaryEventKind.FunnyIncident, 100, Place(), sourceKey: "funny:4"),
            DiaryTone.DryLog,
            WorldSeed);

        Assert.Equal(DiaryImportance.Historic, death.Importance);
        Assert.Equal(DiaryMood.Grim, death.Mood);
        Assert.Equal(DiaryImportance.Minor, funny.Importance);
        Assert.Equal(DiaryMood.Amused, funny.Mood);
    }

    [Fact]
    public void LongSubject_IsTrimmedToTitleLimit()
    {
        var narrator = new DiaryNarrator();
        string subject = new string('я', DiaryEvent.MaxSubjectLength);
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.Discovery, 100, Place(), subject: subject, sourceKey: "long:1");

        DiaryNarration narration = narrator.Narrate(evt, DiaryTone.Propaganda, WorldSeed);
        Assert.True(narration.Title.Length <= DiaryEntry.MaxTitleLength);
        Assert.True(narration.Text.Length <= DiaryEntry.MaxTextLength);
    }

    [Fact]
    public void ToneCatalog_ContainsAllTonesWithDistinctCharacter()
    {
        Assert.Equal(6, DiaryToneCatalog.Profiles.Count);
        foreach (DiaryTone tone in Enum.GetValues<DiaryTone>())
        {
            Assert.True(DiaryToneCatalog.TryGet(tone, out DiaryToneProfile? profile));
            Assert.NotNull(profile);
            Assert.InRange(profile!.Sarcasm, 0, 100);
            Assert.False(string.IsNullOrWhiteSpace(profile.Label));
            Assert.False(string.IsNullOrWhiteSpace(profile.Description));
        }

        Assert.True(DiaryToneCatalog.Get(DiaryTone.Pirate).Sarcasm > DiaryToneCatalog.Get(DiaryTone.Propaganda).Sarcasm);
        Assert.True(DiaryToneCatalog.Get(DiaryTone.Propaganda).Formality > DiaryToneCatalog.Get(DiaryTone.Pirate).Formality);
    }

    private static bool ContainsControl(string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            if (char.IsControl(value[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static DiaryPlace Place(int system = 7)
        => new(1, 3, system, 2, -1, systemName: "Sol", planetName: "Земля");
}