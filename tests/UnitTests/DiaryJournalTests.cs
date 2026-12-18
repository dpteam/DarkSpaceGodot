using System;
using System.IO;
using System.Linq;
using DarkSpace.Core.Diary;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Интеграция дневника с хостом: загрузка/сохранение JSON, автосохранение по игровому времени
/// и автозаписи из событий полёта/хаба через <see cref="DiaryEventHooks"/>.
/// </summary>
public sealed class DiaryJournalTests : IDisposable
{
    private const ulong WorldSeed = 0xD1A7_2026UL;

    private readonly string _directory;

    public DiaryJournalTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-diary-journal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void MissingFile_LoadsEmptyJournal()
    {
        var store = new DiaryJournalFileStore(Path.Combine(_directory, "diary.json"));
        DiaryLoadStatus status = store.Load(WorldSeed);

        Assert.Equal(DiaryLoadStatus.Empty, status);
        Assert.True(store.Loaded);
        Assert.NotNull(store.Current);
        Assert.Empty(store.Current!.State.Store.CaptureEntries());
    }

    [Fact]
    public void SaveAndLoad_RoundTripsEntriesAndAutoWriteState()
    {
        string path = Path.Combine(_directory, "diary.json");
        var store = new DiaryJournalFileStore(path);
        store.Load(WorldSeed);
        DiaryJournal journal = store.Current!;

        DiaryPlace place = Place();
        Assert.True(journal.PlanetVisited("sol-3", "Земля", 1_000, place).Written);
        Assert.True(journal.ContractSigned("offer-7", "Доставить лёд", 1_100, place, reward: 240).Written);
        Assert.True(journal.Dirty);

        Assert.True(store.Save(journal, 1_200));
        Assert.True(File.Exists(path));
        Assert.False(journal.Dirty);
        Assert.Equal(1_200, journal.LastSaveSecond);
        Assert.Equal(1, store.SavedCount);

        var reloaded = new DiaryJournalFileStore(path);
        DiaryLoadStatus status = reloaded.Load(WorldSeed);
        Assert.Equal(DiaryLoadStatus.Ok, status);
        DiaryJournal restored = reloaded.Current!;
        Assert.Equal(2, restored.State.Store.Count);
        Assert.Equal(journal.State.Store.CaptureEntries().Select(e => e.Title), restored.State.Store.CaptureEntries().Select(e => e.Title));

        // Состояние антиспама переживает перезапуск: тот же визит не дублируется.
        Assert.False(restored.PlanetVisited("sol-3", "Земля", 1_000, place).Written);
        Assert.Equal(2, restored.State.Store.Count);
    }

    [Fact]
    public void CorruptFile_LoadsEmptyJournalWithoutThrowing()
    {
        string path = Path.Combine(_directory, "diary.json");
        File.WriteAllText(path, "{ not a diary }");

        var store = new DiaryJournalFileStore(path);
        DiaryLoadStatus status = store.Load(WorldSeed);

        Assert.Equal(DiaryLoadStatus.Corrupt, status);
        Assert.NotNull(store.Current);
        Assert.Empty(store.Current!.State.Store.CaptureEntries());
        Assert.False(store.Current.Dirty);
    }

    [Fact]
    public void ForeignWorldSeed_StartsEmptyChronicle()
    {
        string path = Path.Combine(_directory, "diary.json");
        var first = new DiaryJournalFileStore(path);
        first.Load(WorldSeed);
        Assert.True(first.Current!.PlanetVisited("sol-3", "Земля", 500, Place()).Written);
        Assert.True(first.Save(first.Current, 600));

        var second = new DiaryJournalFileStore(path);
        DiaryLoadStatus status = second.Load(WorldSeed + 1UL);

        Assert.Equal(DiaryLoadStatus.Empty, status);
        Assert.True(second.Current!.LoadedOtherWorld);
        Assert.Empty(second.Current.State.Store.CaptureEntries());
    }

    [Fact]
    public void ForeignWorldLoad_KeepsDiaryToneAndVerbosity()
    {
        var otherWorld = new DiaryJournal(WorldSeed + 1UL);
        Assert.True(otherWorld.PlanetVisited("sol-3", "Земля", 500, Place()).Written);

        var journal = new DiaryJournal(
            WorldSeed,
            new DiaryAutoWriterConfig { Verbosity = DiaryVerbosity.Gossipy });
        journal.State.Tone = DiaryTone.Pirate;

        DiaryLoadStatus status = journal.Load(otherWorld.ToJson());

        Assert.Equal(DiaryLoadStatus.Empty, status);
        Assert.True(journal.LoadedOtherWorld);
        Assert.Empty(journal.State.Store.CaptureEntries());
        Assert.Equal(DiaryTone.Pirate, journal.State.Tone);
        Assert.Equal(DiaryVerbosity.Gossipy, journal.State.Verbosity);
    }

    [Fact]
    public void AutoSave_UsesGameSecondsAndDirtyFlag()
    {
        var journal = new DiaryJournal(WorldSeed);
        Assert.False(journal.ShouldAutoSave(0));
        Assert.False(journal.ShouldAutoSave(10_000));

        Assert.True(journal.PlanetVisited("sol-3", "Земля", 100, Place()).Written);
        Assert.True(journal.Dirty);
        Assert.False(journal.ShouldAutoSave(100));
        Assert.True(journal.ShouldAutoSave(DiaryJournal.AutoSaveIntervalSeconds));
        Assert.True(journal.ShouldAutoSave(100 + DiaryJournal.AutoSaveIntervalSeconds));

        journal.MarkSaved(200);
        Assert.False(journal.Dirty);
        Assert.False(journal.ShouldAutoSave(1_000));

        // Откат игрового времени (загрузка слота) требует сохранения при первой возможности.
        Assert.True(journal.ContractSigned("offer-1", "Контракт", 5, Place()).Written);
        Assert.True(journal.ShouldAutoSave(50));
    }

    [Fact]
    public void FlightAndHubEvents_ShareOneChronicle()
    {
        var journal = new DiaryJournal(WorldSeed, new DiaryAutoWriterConfig { MaxEntriesPerHour = 100, Verbosity = DiaryVerbosity.Gossipy });
        DiaryPlace place = Place();

        Assert.True(journal.PlanetVisited("planet-0-3-2", "Земля", 1_000, place).Written);
        Assert.True(journal.VisitLogged("station-0-3-port", "Станция «Порт»", 3_000, place).Written);
        Assert.True(journal.FriendMet("npc-bartender", "Бармен Гоша", 5_000, place).Written);
        Assert.True(journal.ContractSigned("contract-3-4", "Доставить лёд", 8_000, place, reward: 300).Written);
        Assert.True(journal.ContractCompleted("contract-3-4", "Доставить лёд", 11_000, place, reward: 300).Written);
        Assert.True(journal.ContractFailed("contract-3-9", "Просроченный рейс", 15_000, place, penalty: 40).Written);
        Assert.True(journal.AchievementUnlocked("first_blood", "Первая кровь", 20_000, place).Written);

        IReadOnlyList<DiaryEntry> entries = journal.State.Store.CaptureEntries();
        Assert.Equal(7, entries.Count);
        Assert.Contains(entries, e => e.Source == DiaryEventSource.Exploration && e.Tags.Contains("планета"));
        Assert.Contains(entries, e => e.Source == DiaryEventSource.Npc && e.Participants.Contains("Бармен Гоша"));
        Assert.Contains(entries, e => e.Source == DiaryEventSource.Contract && e.Tags.Contains("контракт"));
        Assert.Contains(entries, e => e.AchievementId == "first_blood");

        // Конвейер дедупа/кулдаунов остаётся общим: повторное событие не плодит записи.
        DiaryWriteResult repeat = journal.PlanetVisited("planet-0-3-2", "Земля", 1_000, place);
        Assert.False(repeat.Written);
        Assert.Equal(7, journal.State.Store.CaptureEntries().Count);
    }

    [Fact]
    public void SameEvents_ProduceSameJson()
    {
        DiaryJournal first = BuildJournal();
        DiaryJournal second = BuildJournal();

        Assert.Equal(first.ToJson(), second.ToJson());
    }

    [Fact]
    public void Save_LeavesNoTemporaryFile()
    {
        string path = Path.Combine(_directory, "diary.json");
        var store = new DiaryJournalFileStore(path);
        store.Load(WorldSeed);
        DiaryJournal journal = store.Current!;
        journal.VisitLogged("system-0-1", "Сол", 10, Place());

        Assert.True(store.Save(journal, 10));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void DiaryHotkey_IsBoundToU_AndDiaryOverlayIsModal()
    {
        Assert.Equal("diary", InputAction.Diary.ToActionName());
        bool boundToU = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.Diary)
            .Any(b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.U);
        Assert.True(boundToU);
        Assert.Contains("[U]", PromptFormatter.Format("{diary} — дневник", InputDeviceKind.KeyboardMouse), StringComparison.Ordinal);
        Assert.True(HudOverlayPolicy.IsModal(HudOverlayKind.Diary));

        var stack = new OverlayStackModel();
        stack.Push(HudOverlayKind.Diary);
        Assert.True(stack.HasModal);
        Assert.False(HudOverlayPolicy.AmbientHudVisible(stack));
    }

    [Fact]
    public void ManualChanges_MarkDirtyForAutosave()
    {
        var journal = new DiaryJournal(WorldSeed);
        Assert.False(journal.Dirty);

        DiaryManualNotes.Create(journal.State, new DiaryNoteDraft
        {
            Title = "Проверить бак",
            Body = "Топливо на исходе",
            GameSecond = 100,
            Place = Place(),
        });
        journal.MarkDirty();

        Assert.True(journal.Dirty);
        Assert.True(journal.ShouldAutoSave(100 + DiaryJournal.AutoSaveIntervalSeconds));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Временная папка теста: сбой очистки не должен ронять набор.
        }
    }

    private static DiaryJournal BuildJournal()
    {
        var journal = new DiaryJournal(WorldSeed, new DiaryAutoWriterConfig { MaxEntriesPerHour = 100, Verbosity = DiaryVerbosity.Gossipy });
        DiaryPlace place = Place();
        journal.PlanetVisited("planet-0-3-2", "Земля", 1_000, place);
        journal.VisitLogged("station-0-3-port", "Станция «Порт»", 1_500, place);
        journal.ContractSigned("contract-3-4", "Доставить лёд", 1_700, place, reward: 300);
        journal.AchievementUnlocked("first_blood", "Первая кровь", 2_200, place);
        return journal;
    }

    private static DiaryPlace Place()
        => new(1, -1, 7, 2, -1, systemName: "Sol", planetName: "Земля");
}