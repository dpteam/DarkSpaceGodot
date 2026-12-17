using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты ручных заметок Phase 1: CRUD, цвет, глава, закрепление, лимиты и главы.</summary>
public sealed class DiaryManualNotesTests
{
    private const ulong WorldSeed = 818_181UL;

    [Fact]
    public void Create_PopulatesTitleBodyTagsPinColorChapterAndIsDeterministic()
    {
        DiaryState first = NewState();
        DiaryState second = NewState();
        DiaryNoteDraft draft = new()
        {
            Title = "План на смену",
            Body = "Вернуть долг Архитектору до конца вахты",
            Tags = new[] { "План", "цель", "ПЛАН" },
            IsPinned = true,
            Color = DiaryNoteColor.Cyan,
            Chapter = "Глава 1. Начало",
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Proud,
            GameSecond = 1_500,
            Place = Place(7, 2),
            Participants = new[] { "Ксения" },
            ChatRef = "chat:42",
            MediaRef = "media:7",
            AchievementId = "first_steps",
        };

        DiaryEntry entry = DiaryManualNotes.Create(first, draft);

        Assert.Equal(1UL, entry.Id);
        Assert.Equal(DiaryEntryKind.Manual, entry.Kind);
        Assert.Equal(DiaryEventSource.Manual, entry.Source);
        Assert.Equal("План на смену", entry.Title);
        Assert.Equal("Вернуть долг Архитектору до конца вахты", entry.Text);
        Assert.Equal(new[] { "план", "цель" }, entry.Tags.ToArray());
        Assert.True(entry.IsPinned);
        Assert.Equal(DiaryNoteColor.Cyan, entry.Color);
        Assert.Equal("Глава 1. Начало", entry.Chapter);
        Assert.Equal(DiaryImportance.Notable, entry.Importance);
        Assert.Equal(55, entry.ImportanceScore);
        Assert.Equal(1_500L, entry.GameSecond);
        Assert.Equal("chat:42", entry.ChatRef);
        Assert.Equal("media:7", entry.MediaRef);
        Assert.Equal("first_steps", entry.AchievementId);
        Assert.NotEqual(0UL, entry.Seed);

        DiaryEntry copy = DiaryManualNotes.Create(second, draft);
        Assert.Equal(entry.Id, copy.Id);
        Assert.Equal(entry.Seed, copy.Seed);
        Assert.Equal(entry.Color, copy.Color);
        Assert.Equal(entry.Chapter, copy.Chapter);
        Assert.Equal(DiaryManualNotes.ListChapters(first)[0].Name, DiaryManualNotes.ListChapters(second)[0].Name);
    }

    [Fact]
    public void Create_NormalizesAndClampsLimitsAndMasksPrivateLinks()
    {
        DiaryState state = NewState();
        var tags = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            tags.Add("Тег" + i + new string('x', 30));
        }

        DiaryNoteDraft draft = new()
        {
            Title = "   Заголовок\tс   пробелами  ",
            Body = new string('я', DiaryEntry.MaxTextLength + 500),
            Tags = tags,
            Chapter = new string('г', DiaryEntry.MaxChapterLength + 20),
            GameSecond = -50,
            ChatRef = "C:\\Users\\Private\\chat.txt",
            MediaRef = "news:1",
            AchievementId = new string('a', DiaryEntry.MaxAchievementIdLength + 10),
            Participants = Enumerable.Range(0, 12).Select(i => "Участник" + i).ToArray(),
        };

        DiaryEntry entry = DiaryManualNotes.Create(state, draft);

        Assert.Equal("Заголовок с пробелами", entry.Title);
        Assert.Equal(DiaryEntry.MaxTextLength, entry.Text.Length);
        Assert.Equal(DiaryEntry.MaxTags, entry.Tags.Count);
        Assert.True(entry.Tags.All(t => t.Length <= DiaryEntry.MaxTagLength));
        Assert.Equal(DiaryEntry.MaxChapterLength, entry.Chapter.Length);
        Assert.Equal(0L, entry.GameSecond);
        Assert.DoesNotContain("C:\\Users", entry.ChatRef, StringComparison.Ordinal);
        Assert.Contains("путь", entry.ChatRef, StringComparison.Ordinal);
        Assert.Equal("news:1", entry.MediaRef);
        Assert.Equal(DiaryEntry.MaxAchievementIdLength, entry.AchievementId.Length);
        Assert.Equal(DiaryEntry.MaxParticipants, entry.Participants.Count);
        entry.Validate();
    }

    [Fact]
    public void Create_RejectsEmptyTitleAndUnknownColor()
    {
        DiaryState state = NewState();
        var empty = new DiaryNoteDraft { Title = "   ", Body = "текст" };
        Assert.False(empty.IsValid(out string error));
        Assert.Contains("Заголовок", error, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => empty.Validate());
        Assert.Throws<ArgumentException>(() => DiaryManualNotes.Create(state, empty));
        Assert.Equal(0, state.Store.Count);

        var badColor = new DiaryNoteDraft { Title = "Цвет", Color = (DiaryNoteColor)99 };
        Assert.False(badColor.IsValid(out _));
        Assert.Throws<ArgumentException>(() => DiaryManualNotes.Create(state, badColor));
        Assert.Equal(0, state.Store.Count);

        var badImportance = new DiaryNoteDraft { Title = "Важность", Importance = (DiaryImportance)99 };
        Assert.False(badImportance.IsValid(out _));
    }

    [Fact]
    public void Update_EditsFieldsPreservesIdKindAndCreationTime()
    {
        DiaryState state = NewState();
        DiaryEntry created = DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Старый заголовок",
            Body = "Старый текст",
            GameSecond = 100,
            Tags = new[] { "old" },
            Chapter = "Черновики",
            Color = DiaryNoteColor.Default,
        });

        DiaryNoteDraft draft = DiaryNoteDraft.FromEntry(created) with
        {
            Title = "Новый заголовок",
            Body = "Новый текст",
            Tags = new[] { "new", "план" },
            IsPinned = true,
            Color = DiaryNoteColor.Rose,
            Chapter = "Глава 2",
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Amused,
            ChatRef = "chat:9",
            GameSecond = 9_999,
        };

        bool ok = DiaryManualNotes.Update(state, created.Id, draft, out DiaryEntry? updated);

        Assert.True(ok);
        Assert.NotNull(updated);
        Assert.Equal(created.Id, updated!.Id);
        Assert.Equal(created.Kind, updated.Kind);
        Assert.Equal(created.Tone, updated.Tone);
        Assert.Equal(created.Seed, updated.Seed);
        Assert.Equal(100L, updated.GameSecond);
        Assert.Equal("Новый заголовок", updated.Title);
        Assert.Equal("Новый текст", updated.Text);
        Assert.Equal(new[] { "new", "план" }, updated.Tags.ToArray());
        Assert.True(updated.IsPinned);
        Assert.Equal(DiaryNoteColor.Rose, updated.Color);
        Assert.Equal("Глава 2", updated.Chapter);
        Assert.Equal(DiaryImportance.Major, updated.Importance);
        Assert.Equal(DiaryEntry.ImportanceToScore(DiaryImportance.Major), updated.ImportanceScore);
        Assert.Equal(DiaryMood.Amused, updated.Mood);
        Assert.Equal("chat:9", updated.ChatRef);
        Assert.Equal(1, state.Store.Count);

        Assert.False(DiaryManualNotes.Update(state, 999UL, draft, out DiaryEntry? missing));
        Assert.Null(missing);
    }

    [Fact]
    public void PinColorChapterAndDelete_MutateStoreAndValidateArguments()
    {
        DiaryState state = NewState();
        DiaryEntry entry = DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Заметка",
            Body = "Текст",
            GameSecond = 10,
        });

        Assert.True(DiaryManualNotes.SetPinned(state, entry.Id, true));
        Assert.True(state.Store.Get(entry.Id)!.IsPinned);

        Assert.True(DiaryManualNotes.SetColor(state, entry.Id, DiaryNoteColor.Amber));
        Assert.Equal(DiaryNoteColor.Amber, state.Store.Get(entry.Id)!.Color);
        Assert.Throws<ArgumentOutOfRangeException>(() => DiaryManualNotes.SetColor(state, entry.Id, (DiaryNoteColor)77));

        Assert.True(DiaryManualNotes.SetChapter(state, entry.Id, "  Новая глава  "));
        Assert.Equal("Новая глава", state.Store.Get(entry.Id)!.Chapter);
        Assert.True(DiaryManualNotes.SetChapter(state, entry.Id, null));
        Assert.Equal(string.Empty, state.Store.Get(entry.Id)!.Chapter);

        DiaryNoteDraft? draft = DiaryManualNotes.GetDraft(state, entry.Id);
        Assert.NotNull(draft);
        Assert.Equal(entry.Id, state.Store.Get(entry.Id)!.Id);
        Assert.Null(DiaryManualNotes.GetDraft(state, 404UL));

        Assert.True(DiaryManualNotes.Delete(state, entry.Id));
        Assert.Equal(0, state.Store.Count);
        Assert.False(DiaryManualNotes.Delete(state, entry.Id));
        Assert.False(DiaryManualNotes.SetPinned(state, entry.Id, true));
        Assert.False(DiaryManualNotes.SetColor(state, entry.Id, DiaryNoteColor.Green));
        Assert.False(DiaryManualNotes.SetChapter(state, entry.Id, "x"));
    }

    [Fact]
    public void ListChapters_GroupsCaseInsensitivelySortsAndPutsUntitledLast()
    {
        DiaryState state = NewState();
        DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "1", Chapter = "Бета", GameSecond = 1 });
        DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "2", Chapter = "Альфа", GameSecond = 2 });
        DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "3", Chapter = "альфа", GameSecond = 3 });
        DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "4", Chapter = string.Empty, GameSecond = 4 });
        DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "5", GameSecond = 5 });

        IReadOnlyList<DiaryChapterInfo> chapters = DiaryManualNotes.ListChapters(state);

        Assert.Equal(3, chapters.Count);
        Assert.Equal("Альфа", chapters[0].Name);
        Assert.Equal(2, chapters[0].Count);
        Assert.Equal("Бета", chapters[1].Name);
        Assert.Equal(1, chapters[1].Count);
        Assert.Equal(string.Empty, chapters[2].Name);
        Assert.Equal(DiaryManualNotes.UntitledChapter, chapters[2].Title);
        Assert.Equal(2, chapters[2].Count);
    }

    [Fact]
    public void Palette_CyclesParsesAndLabelsDeterministically()
    {
        Assert.Equal(DiaryNoteColor.Default, DiaryNotePalette.Cycle(DiaryNoteColor.Orange, 1));
        Assert.Equal(DiaryNoteColor.Orange, DiaryNotePalette.Cycle(DiaryNoteColor.Default, -1));
        Assert.Equal(DiaryNoteColor.Cyan, DiaryNotePalette.Cycle(DiaryNoteColor.Cyan, DiaryNotePalette.All.Count));
        foreach (DiaryNoteColor color in DiaryNotePalette.All)
        {
            Assert.True(DiaryNotePalette.TryParseHex(DiaryNotePalette.Hex(color), out DiaryNoteColor parsed));
            Assert.Equal(color, parsed);
            Assert.False(string.IsNullOrWhiteSpace(DiaryNotePalette.Label(color)));
            Assert.Contains("#", DiaryNotePalette.Hex(color), StringComparison.Ordinal);
        }

        Assert.False(DiaryNotePalette.TryParseHex("#123456", out DiaryNoteColor unknown));
        Assert.Equal(DiaryNoteColor.Default, unknown);
    }

    [Fact]
    public void Draft_FromEntryRoundTripsAllNewFields()
    {
        DiaryState state = NewState();
        DiaryEntry entry = DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Круговорот",
            Body = "Тело заметки",
            Tags = new[] { "тег" },
            IsPinned = true,
            Color = DiaryNoteColor.Violet,
            Chapter = "Глава",
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Tense,
            Place = Place(7, 2),
            Participants = new[] { "Пилот" },
            GameSecond = 42,
            ScreenshotRef = "shot:1",
            RecordingRef = "clip:2",
            ChatRef = "chat:3",
            MediaRef = "media:4",
            AchievementId = "ach:5",
        });

        DiaryNoteDraft draft = DiaryNoteDraft.FromEntry(entry);
        DiaryNoteDraft normalized = draft.Normalized();

        Assert.Equal(entry.Title, normalized.Title);
        Assert.Equal(entry.Text, normalized.Body);
        Assert.Equal(entry.Color, normalized.Color);
        Assert.Equal(entry.Chapter, normalized.Chapter);
        Assert.Equal(entry.IsPinned, normalized.IsPinned);
        Assert.Equal(entry.ScreenshotRef, normalized.ScreenshotRef);
        Assert.Equal(entry.RecordingRef, normalized.RecordingRef);
        Assert.Equal(entry.ChatRef, normalized.ChatRef);
        Assert.Equal(entry.MediaRef, normalized.MediaRef);
        Assert.Equal(entry.AchievementId, normalized.AchievementId);
        Assert.Equal(entry.GameSecond, normalized.GameSecond);
    }

    [Fact]
    public void CapacityRotation_KeepsPinnedManualNote()
    {
        DiaryState state = new(WorldSeed, new DiaryAutoWriterConfig { MaxEntriesPerHour = 0 }, DiaryStore.MinCapacity);
        DiaryEntry first = DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Важное",
            Body = "Не потерять",
            IsPinned = true,
            GameSecond = 1,
        });
        for (int i = 0; i < DiaryStore.MinCapacity + 5; i++)
        {
            DiaryManualNotes.Create(state, new DiaryNoteDraft
            {
                Title = "Заметка " + i,
                Body = "Текст",
                GameSecond = 100 + i,
            });
        }

        Assert.Equal(DiaryStore.MinCapacity, state.Store.Count);
        Assert.NotNull(state.Store.Get(first.Id));
        Assert.True(state.Store.DroppedTotal >= 5);
    }

    private static DiaryState NewState(int capacity = 64)
        => new(WorldSeed, new DiaryAutoWriterConfig { MaxEntriesPerHour = 0 }, capacity);

    private static DiaryPlace Place(int system, int planet)
        => new(1, 3, system, planet, -1, systemName: "Sol", planetName: "Земля");
}
