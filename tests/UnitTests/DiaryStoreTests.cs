using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты хранилища дневника: CRUD, поиск, фильтры, закрепление, ротация и статистика.</summary>
public sealed class DiaryStoreTests
{
    [Fact]
    public void Add_NormalizesEntrySetsSeedAndAdvancesNextId()
    {
        var store = new DiaryStore();
        DiaryEntry stored = store.Add(Manual(
            1,
            "  Мой   заголовок  ",
            10,
            tags: new[] { "Sol", "sol", "  ", "Цель" }));

        Assert.Equal(1, store.Count);
        Assert.Equal("Мой заголовок", stored.Title);
        Assert.Equal(2, stored.Tags.Count);
        Assert.Equal("sol", stored.Tags[0]);
        Assert.Equal("цель", stored.Tags[1]);
        Assert.NotEqual(0UL, stored.Seed);
        Assert.Equal(2UL, store.NextId);
        Assert.Equal(1L, store.AddedTotal);
    }

    [Fact]
    public void Add_RejectsDuplicateIdAndEmptyTitle()
    {
        var store = new DiaryStore();
        store.Add(Manual(1, "Первая", 10));

        Assert.Throws<ArgumentException>(() => store.Add(Manual(1, "Дубль", 11)));
        Assert.Throws<ArgumentException>(() => store.Add(Manual(2, "   ", 12)));
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public void TryAdd_InvalidEntryReturnsFalseAndKeepsStoreIntact()
    {
        var store = new DiaryStore();
        Assert.False(store.TryAdd(null, out DiaryEntry? none));
        Assert.Null(none);
        Assert.False(store.TryAdd(Manual(0, "Без id", 10), out _));
        Assert.Equal(0, store.Count);
        Assert.True(store.TryAdd(Manual(1, "Годится", 10), out DiaryEntry? stored));
        Assert.NotNull(stored);
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public void Update_ReplacesFieldsAndKeepsId()
    {
        var store = new DiaryStore();
        store.Add(Manual(1, "Старый", 10, tags: new[] { "быт" }));

        Assert.True(store.Update(1, e => e with
        {
            Title = "Новый",
            Text = "Планы на смену",
            Tags = new[] { "План", "Цель" },
            Importance = DiaryImportance.Notable,
        }, out DiaryEntry? updated));

        Assert.NotNull(updated);
        Assert.Equal(1UL, updated!.Id);
        Assert.Equal("Новый", updated.Title);
        Assert.Equal(new[] { "план", "цель" }, updated.Tags.ToArray());
        Assert.Equal(DiaryImportance.Notable, updated.Importance);
        Assert.False(store.Update(99, e => e, out _));
    }

    [Fact]
    public void Update_RejectsIdentityChangeAndNullTransformResult()
    {
        var store = new DiaryStore();
        store.Add(Manual(1, "Запись", 10));

        Assert.Throws<ArgumentException>(() => store.Update(1, e => e with { Id = 2 }, out _));
        Assert.Throws<ArgumentException>(() => store.Update(1, _ => null!, out _));
    }

    [Fact]
    public void Remove_SetPinnedAndClearWorkAsExpected()
    {
        var store = new DiaryStore();
        store.Add(Manual(1, "Первая", 10));
        store.Add(Manual(2, "Вторая", 20));

        Assert.True(store.SetPinned(2, true));
        Assert.True(store.Get(2)!.IsPinned);
        Assert.Equal(1, store.PinnedCount);
        Assert.True(store.SetPinned(2, false));
        Assert.Equal(0, store.PinnedCount);
        Assert.False(store.SetPinned(99, true));

        Assert.True(store.Remove(1));
        Assert.False(store.Remove(1));
        Assert.Null(store.Get(1));
        Assert.Equal(1, store.Count);

        store.Clear();
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void Query_FiltersByKindTagImportancePlaceParticipantAndPinned()
    {
        var store = new DiaryStore();
        DiaryPlace sol = Place(7, 2);
        DiaryPlace vega = Place(9, 1);
        store.Add(Manual(
            1,
            "Встреча на Сол",
            10,
            DiaryImportance.Minor,
            place: sol,
            tags: new[] { "npc" },
            participants: new[] { "Ксения" }));
        store.Add(Manual(
            2,
            "Крупная находка",
            20,
            DiaryImportance.Major,
            place: vega,
            tags: new[] { "находка" }));
        DiaryEntry auto = DiaryEntry.CreateManual(3, "Авто", "Текст", 30, DiaryImportance.Notable, place: sol);
        store.Add(auto with
        {
            Kind = DiaryEntryKind.Auto,
            Source = DiaryEventSource.Npc,
            EventKind = DiaryEventKind.Meeting,
        });
        store.SetPinned(2, true);

        Assert.Equal(2, store.Query(new DiaryQuery { Kind = DiaryEntryKind.Manual }).Count);
        Assert.Single(store.Query(new DiaryQuery { Tag = "NPC" }).Select(e => e.Id));
        Assert.Single(store.Query(new DiaryQuery { MinImportance = DiaryImportance.Major }).Select(e => e.Id));
        Assert.Equal(2, store.Query(new DiaryQuery { SystemIndex = 7 }).Count);
        Assert.Single(store.Query(new DiaryQuery { PlanetIndex = 1 }).Select(e => e.Id));
        Assert.Single(store.Query(new DiaryQuery { Participant = "ксения" }).Select(e => e.Id));
        Assert.Single(store.Query(new DiaryQuery { PinnedOnly = true }).Select(e => e.Id));
        Assert.Single(store.Query(new DiaryQuery { EventKind = DiaryEventKind.Meeting }).Select(e => e.Id));
    }

    [Fact]
    public void Query_SearchCoversTitleTextTagsParticipantsAndPlace()
    {
        var store = new DiaryStore();
        store.Add(Manual(
            1,
            "Долг Архитектору",
            10,
            text: "вернуть до конца смены",
            place: Place(7, 2),
            participants: new[] { "Ксения" }));

        Assert.Single(store.Query(new DiaryQuery { Search = "архитектор" }).Select(e => e.Id));
        Assert.Single(store.Query(new DiaryQuery { Search = "до конца" }).Select(e => e.Id));
        Assert.Single(store.Query(new DiaryQuery { Search = "ксения" }).Select(e => e.Id));
        Assert.Single(store.Query(new DiaryQuery { Search = "Sol" }).Select(e => e.Id));
        Assert.Empty(store.Query(new DiaryQuery { Search = "пират" }));
    }

    [Fact]
    public void Query_SortsAndLimitsDeterministically()
    {
        var store = new DiaryStore();
        store.Add(Manual(1, "Бета", 20, DiaryImportance.Minor));
        store.Add(Manual(2, "Альфа", 10, DiaryImportance.Historic));
        store.Add(Manual(3, "Гамма", 20, DiaryImportance.Notable, tags: new[] { "цель" }));

        Assert.Equal(new ulong[] { 3, 1, 2 }, store.Query(new DiaryQuery()).Select(e => e.Id).ToArray());
        Assert.Equal(
            new ulong[] { 2, 1, 3 },
            store.Query(new DiaryQuery { Sort = DiarySortOrder.OldestFirst }).Select(e => e.Id).ToArray());
        Assert.Equal(
            new ulong[] { 2, 3, 1 },
            store.Query(new DiaryQuery { Sort = DiarySortOrder.ImportanceFirst }).Select(e => e.Id).ToArray());
        Assert.Equal(
            new ulong[] { 2, 1, 3 },
            store.Query(new DiaryQuery { Sort = DiarySortOrder.TitleFirst }).Select(e => e.Id).ToArray());
        Assert.Equal(new ulong[] { 3 }, store.Query(new DiaryQuery { Limit = 1 }).Select(e => e.Id).ToArray());
        Assert.Equal(new ulong[] { 3, 1 }, store.Query(new DiaryQuery { FromSecond = 15, ToSecond = 25 }).Select(e => e.Id).ToArray());
    }

    [Fact]
    public void Rotation_DropsOldestUnpinnedAndKeepsPinned()
    {
        var store = new DiaryStore(32);
        store.Add(Manual(1, "Самая старая", 1));
        store.Add(Manual(2, "Закреплённая", 2));
        store.SetPinned(2, true);
        for (int i = 3; i <= 40; i++)
        {
            store.Add(Manual((ulong)i, "Запись " + i, i * 10));
        }

        Assert.Equal(32, store.Count);
        Assert.NotNull(store.Get(2));
        Assert.True(store.Get(2)!.IsPinned);
        Assert.Null(store.Get(1));
        Assert.NotNull(store.Get(40));
        Assert.Equal(8L, store.DroppedTotal);
    }

    [Fact]
    public void Rotation_DropsOldestPinnedOnlyWhenAllEntriesArePinned()
    {
        var store = new DiaryStore(64);
        for (int i = 1; i <= 34; i++)
        {
            store.Add(Manual((ulong)i, "Закреп " + i, i));
            store.SetPinned((ulong)i, true);
        }

        Assert.Equal(34, store.Count);
        store.SetCapacity(32);
        Assert.Equal(32, store.Count);
        Assert.Null(store.Get(1));
        Assert.Null(store.Get(2));
        Assert.NotNull(store.Get(34));
        Assert.Equal(2L, store.DroppedTotal);
    }

    [Fact]
    public void Statistics_CountsKindsTagsAndSystems()
    {
        var store = new DiaryStore();
        store.Add(Manual(1, "Заметка", 10, DiaryImportance.Major, place: Place(7, 0), tags: new[] { "план" }));
        DiaryEntry auto = DiaryEntry.CreateManual(
            2,
            "Авто",
            string.Empty,
            20,
            DiaryImportance.Historic,
            place: Place(9, 1),
            tags: new[] { "план", "гибель" });
        store.Add(auto with { Kind = DiaryEntryKind.Auto, EventKind = DiaryEventKind.CrewDeath, Source = DiaryEventSource.World });
        store.SetPinned(1, true);

        DiaryStatistics stats = store.Statistics();
        Assert.Equal(2, stats.Total);
        Assert.Equal(1, stats.Manual);
        Assert.Equal(1, stats.Auto);
        Assert.Equal(1, stats.Pinned);
        Assert.Equal(2, stats.MajorOrHistoric);
        Assert.Equal(2, stats.DistinctSystems);
        Assert.Equal(10L, stats.OldestSecond);
        Assert.Equal(20L, stats.NewestSecond);
        Assert.Equal("план", stats.Tags[0].Tag);
        Assert.Equal(2, stats.Tags[0].Count);
        Assert.Single(stats.EventKinds);
        Assert.Equal(DiaryEventKind.CrewDeath, stats.EventKinds[0].Kind);
    }

    [Fact]
    public void Restore_SkipsBadEntriesAndRepairsNextId()
    {
        DiaryEntry[] entries =
        {
            Manual(5, "Пятая", 10),
            Manual(5, "Дубль", 11),
            Manual(0, "Без id", 12),
            Manual(8, "Восьмая", 13),
        };

        DiaryStore store = DiaryStore.Restore(entries, 64, 3, addedTotal: 12, droppedTotal: 4);
        Assert.Equal(2, store.Count);
        Assert.Equal(8UL, store.Get(8)!.Id);
        Assert.Equal(9UL, store.NextId);
        Assert.Equal(12L, store.AddedTotal);
        Assert.Equal(4L, store.DroppedTotal);
    }

    [Fact]
    public void IdsNearUlongMax_DoNotWrapAndReserveFreeId()
    {
        var store = new DiaryStore();
        store.Add(Manual(ulong.MaxValue, "Максимальный id", 10));

        ulong reserved = store.ReserveId();
        Assert.NotEqual(0UL, reserved);
        Assert.Null(store.Get(reserved));

        DiaryEntry stored = store.Add(Manual(reserved, "Следующая", 11));
        Assert.Equal(reserved, stored.Id);
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public void Restore_WithMaxAndSmallIds_ReservesUnusedIdForNewNotes()
    {
        DiaryEntry[] entries =
        {
            Manual(ulong.MaxValue, "Максимальный id", 10),
            Manual(1, "Первый id", 11),
        };

        DiaryStore store = DiaryStore.Restore(entries, 64, nextId: 0UL, addedTotal: 2, droppedTotal: 0);
        Assert.Equal(2, store.Count);
        Assert.Equal(2UL, store.NextId);

        ulong reserved = store.ReserveId();
        Assert.NotEqual(0UL, reserved);
        Assert.Null(store.Get(reserved));

        DiaryEntry stored = store.Add(Manual(reserved, "После восстановления", 12));
        Assert.Equal(reserved, stored.Id);
        Assert.Equal(3, store.Count);
    }

    [Fact]
    public void CaptureEntries_ReturnsIndependentSnapshot()
    {
        var store = new DiaryStore();
        store.Add(Manual(1, "Первая", 10));
        IReadOnlyList<DiaryEntry> snapshot = store.CaptureEntries();
        store.Remove(1);
        Assert.Single(snapshot);
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void EntryHelpers_MapImportanceTagsAndAge()
    {
        Assert.Equal(95, DiaryEntry.ImportanceToScore(DiaryImportance.Historic));
        Assert.Equal(DiaryImportance.Historic, DiaryEntry.ScoreToImportance(91));
        Assert.Equal(DiaryImportance.Minor, DiaryEntry.ScoreToImportance(25));

        DiaryEntry entry = DiaryEntry.CreateManual(
            1,
            "Запись",
            "Текст",
            100,
            tags: new[] { "Цель" },
            participants: new[] { "Ксения" });
        Assert.True(entry.HasTag("цель"));
        Assert.True(entry.HasParticipant("КСЕНИЯ"));
        Assert.False(entry.HasTag("нет"));
        Assert.Equal(50L, entry.AgeSeconds(150));
        Assert.Equal(0L, entry.AgeSeconds(90));
    }

    [Fact]
    public void Entry_ValidateRejectsOverlongTextAndUnknownEnums()
    {
        DiaryEntry entry = DiaryEntry.CreateManual(1, "Запись", new string('я', DiaryEntry.MaxTextLength + 1), 10);
        Assert.Throws<ArgumentException>(() => entry.Validate());

        DiaryEntry badTone = DiaryEntry.CreateManual(1, "Запись", "текст", 10) with { Tone = (DiaryTone)99 };
        Assert.Throws<ArgumentOutOfRangeException>(() => badTone.Validate());
    }

    [Fact]
    public void Place_FormatsParsesAndComparesLevels()
    {
        DiaryPlace place = Place(7, 2);
        Assert.Equal("u/x1/sec3/s7/p2", place.CanonicalId);
        Assert.Contains("система Sol", place.FormatFull(), StringComparison.Ordinal);
        Assert.Contains("Sol", place.FormatShort(), StringComparison.Ordinal);
        Assert.True(DiaryPlace.TryParse(place.CanonicalId, out DiaryPlace? parsed));
        Assert.Equal(place.CanonicalId, parsed!.CanonicalId);
        Assert.True(parsed.IsSameSystem(place));
        Assert.True(parsed.IsSamePlanet(place));
        Assert.False(parsed.IsSamePlanet(Place(7, 3)));
        Assert.False(DiaryPlace.TryParse("u/x1/s7/p99", out _));
        Assert.False(DiaryPlace.TryParse("u/s7", out _));
        Assert.Equal("вселенная", DiaryPlace.Empty.FormatShort());
    }

    private static DiaryPlace Place(int system, int planet)
        => new(1, 3, system, planet, -1, systemName: "Sol", planetName: "Земля");

    private static DiaryEntry Manual(
        ulong id,
        string title,
        long second,
        DiaryImportance importance = DiaryImportance.Minor,
        string? text = null,
        DiaryPlace? place = null,
        string[]? tags = null,
        string[]? participants = null)
        => DiaryEntry.CreateManual(
            id,
            title,
            text,
            second,
            importance,
            DiaryTone.DryLog,
            DiaryMood.Neutral,
            place,
            tags,
            participants);
}