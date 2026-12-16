using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты слотов сохранений: раскладка, политика, ротация автосейвов и файловый каталог.</summary>
public sealed class SaveSlotsTests : IDisposable
{
    private readonly string _directory;

    public SaveSlotsTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-slots-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private SaveSlotCatalog NewCatalog(int maxBackups = 5) => new(new SaveManager(_directory, maxBackups));

    private static SaveGame NewSave(string name, double credits = 100, ulong seed = 42)
    {
        SaveGame save = SaveGame.CreateNew(name, seed);
        save.Player.Credits = credits;
        save.Metadata.Credits = credits;
        return save;
    }

    [Fact]
    public void Layout_HasThreeManualSlotsAndFiveAutosavesWithStableFileNames()
    {
        Assert.Equal(3, SaveSlotLayout.ManualSlotCount);
        Assert.Equal(5, SaveSlotLayout.AutoSlotCount);
        Assert.Equal("savegame-manual-1.json", SaveSlotId.Manual(1).FileName);
        Assert.Equal("savegame-manual-3.json", SaveSlotId.Manual(3).FileName);
        Assert.Equal("savegame-auto-5.json", SaveSlotId.Auto(5).FileName);
        Assert.Equal("savegame-quick.json", SaveSlotId.Quick.FileName);
        Assert.Equal("savegame.json", SaveSlotId.Legacy.FileName);
        Assert.True(SaveSlotId.Quick.IsOverwritableByAuto);
        Assert.False(SaveSlotId.Manual(2).IsOverwritableByAuto);

        Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlotId.Manual(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlotId.Auto(SaveSlotLayout.AutoSlotCount + 1));
    }

    [Theory]
    [InlineData("savegame-manual-2.json", SaveSlotKind.Manual, 2)]
    [InlineData("savegame-auto-4.json", SaveSlotKind.Auto, 4)]
    [InlineData("savegame-quick.json", SaveSlotKind.Quick, 0)]
    [InlineData("savegame.json", SaveSlotKind.Legacy, 0)]
    public void TryParseFileName_RoundTripsKnownSlots(string fileName, SaveSlotKind kind, int index)
    {
        Assert.True(SaveSlotLayout.TryParseFileName(fileName, out SaveSlotId slot));
        Assert.Equal(kind, slot.Kind);
        Assert.Equal(index, slot.Index);
        Assert.Equal(fileName, slot.FileName);
        Assert.True(slot.IsValid);
    }

    [Theory]
    [InlineData("savegame-manual-4.json")]
    [InlineData("savegame-auto-0.json")]
    [InlineData("backup.json")]
    [InlineData("savegame-manual-1.tmp.json")]
    public void TryParseFileName_RejectsForeignNames(string fileName)
    {
        Assert.False(SaveSlotLayout.TryParseFileName(fileName, out _));
    }

    [Fact]
    public void Policy_PeacefulSinglePlayerAllowsSaving()
    {
        SaveDecision decision = SavePolicy.Evaluate(SaveSituation.Peaceful);
        Assert.True(decision.Allowed);
        Assert.Equal(SaveBlockReason.None, decision.Reason);
        Assert.Empty(decision.Message);
    }

    [Theory]
    [InlineData("landing")]
    [InlineData("combat")]
    [InlineData("pursuit")]
    [InlineData("critical")]
    [InlineData("runclosed")]
    [InlineData("client")]
    [InlineData("host")]
    [InlineData("outside-danger")]
    public void Policy_DeniesWithReasonAndMessage(string scenario)
    {
        SaveSituation situation = SaveSituation.Peaceful;
        SaveBlockReason expected = scenario switch
        {
            "landing" => SaveBlockReason.LandingManeuver,
            "combat" => SaveBlockReason.Combat,
            "pursuit" => SaveBlockReason.Pursuit,
            "critical" => SaveBlockReason.CriticalHealth,
            "runclosed" => SaveBlockReason.RunClosed,
            "client" => SaveBlockReason.NetworkClient,
            "host" => SaveBlockReason.ServerOwnedWorld,
            _ => SaveBlockReason.ExpeditionDanger,
        };

        situation = scenario switch
        {
            "landing" => situation with { LandingManeuver = true },
            "combat" => situation with { InCombat = true },
            "pursuit" => situation with { UnderPursuit = true },
            "critical" => situation with { Health = 5.0 },
            "runclosed" => situation with { RunActive = false },
            "client" => situation with { NetworkClient = true },
            "host" => situation with { NetworkHost = true },
            _ => situation with { ExpeditionOutside = true, OxygenSeconds = 20.0 },
        };

        SaveDecision decision = SavePolicy.Evaluate(situation);
        Assert.False(decision.Allowed);
        Assert.Equal(expected, decision.Reason);
        Assert.False(string.IsNullOrWhiteSpace(decision.Message));
        Assert.False(string.IsNullOrWhiteSpace(decision.ShortReason));
    }

    [Fact]
    public void Policy_OutsideWithGoodSuitAllowsSaving()
    {
        SaveSituation situation = SaveSituation.Peaceful with
        {
            ExpeditionOutside = true,
            Health = 90.0,
            OxygenSeconds = 400.0,
            RadiationDose = 5.0,
        };
        Assert.True(SavePolicy.Evaluate(situation).Allowed);
    }

    [Fact]
    public void Policy_DetectsEventTriggers()
    {
        var idle = new SaveTriggerState(false, false, false, 1, 0, true, false);

        Assert.Equal(SaveTrigger.Docking, SavePolicy.DetectTrigger(idle, idle with { DockedStation = true }));
        Assert.Equal(SaveTrigger.Undocking,
            SavePolicy.DetectTrigger(idle with { DockedStation = true }, idle));
        Assert.Equal(SaveTrigger.Landing, SavePolicy.DetectTrigger(idle, idle with { Landed = true }));
        Assert.Equal(SaveTrigger.Takeoff,
            SavePolicy.DetectTrigger(idle with { Landed = true }, idle with { DescentOrTakeoff = true }));
        Assert.Equal(SaveTrigger.Jump, SavePolicy.DetectTrigger(idle, idle with { SystemIndex = 7 }));
        Assert.Equal(SaveTrigger.Contract, SavePolicy.DetectTrigger(idle, idle with { MissionActive = true }));
        Assert.Equal(SaveTrigger.ShiftEnd, SavePolicy.DetectTrigger(idle, idle with { RunActive = false }));
        Assert.Equal(SaveTrigger.None, SavePolicy.DetectTrigger(idle, idle));
    }

    [Fact]
    public void Policy_PickAutoSlotFillsFreeSlotsThenReplacesOldestAndIgnoresManual()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var slots = new List<SaveSlotMetadata>
        {
            SaveSlotMetadata.Missing(SaveSlotId.Manual(1)),
            SaveSlotMetadata.Missing(SaveSlotId.Auto(1)),
            SaveSlotMetadata.Missing(SaveSlotId.Auto(2)) with { Exists = true, SavedAtUtc = now.AddHours(-2) },
            SaveSlotMetadata.Missing(SaveSlotId.Auto(3)) with { Exists = true, SavedAtUtc = now.AddHours(-1) },
        };

        Assert.Equal(1, SavePolicy.PickAutoSlot(slots));

        slots[1] = slots[1] with { Exists = true, SavedAtUtc = now };
        Assert.Equal(4, SavePolicy.PickAutoSlot(slots));

        var full = new List<SaveSlotMetadata>();
        for (int i = 1; i <= SaveSlotLayout.AutoSlotCount; i++)
        {
            full.Add(SaveSlotMetadata.Missing(SaveSlotId.Auto(i)) with
            {
                Exists = true,
                SavedAtUtc = now.AddMinutes(-i),
            });
        }

        // Все автослоты заняты: перезаписывается самый старый (АВТО 5, пять минут назад).
        Assert.Equal(SaveSlotLayout.AutoSlotCount, SavePolicy.PickAutoSlot(full));
    }

    [Fact]
    public async Task Catalog_SavesManualSlotAndReturnsMetadata()
    {
        SaveSlotCatalog catalog = NewCatalog();
        SaveGame save = NewSave("Пилот", 1234);
        save.Metadata.SystemName = "Одаль";
        save.Metadata.StationName = "Приют грешников";
        save.Metadata.ShiftNumber = 3;
        save.Metadata.PlayTimeSeconds = 3725;
        save.Metadata.SnapshotFormat = "darkspace-snapshot-v9";
        save.Metadata.SnapshotDigest = "7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee";
        save.Metadata.Reason = "ручное сохранение";

        SaveSlotMetadata meta = await catalog.SaveAsync(SaveSlotId.Manual(2), save);

        Assert.Equal(SaveSlotId.Manual(2), meta.Slot);
        Assert.True(meta.CanLoad);
        Assert.Equal(1234, meta.Credits);
        Assert.Equal("Одаль", meta.SystemName);
        Assert.Equal("Приют грешников", meta.StationName);
        Assert.Equal(3, meta.ShiftNumber);
        Assert.Equal("7dcd9848", meta.ShortDigest);
        Assert.Equal("01:02:05", meta.PlayTimeLabel());

        SaveSlotMetadata read = await catalog.InspectAsync(SaveSlotId.Manual(2));
        Assert.True(read.CanLoad);
        Assert.Equal("darkspace-snapshot-v9", read.SnapshotFormat);
        Assert.Equal("ручное сохранение", read.Reason);
    }

    [Fact]
    public async Task Catalog_AutoRotationNeverOverwritesManualSlots()
    {
        SaveSlotCatalog catalog = NewCatalog();
        await catalog.SaveAsync(SaveSlotId.Manual(1), NewSave("Ручной", 500));

        for (int i = 0; i < SaveSlotLayout.AutoSlotCount + 2; i++)
        {
            await catalog.SaveAutoAsync(NewSave($"Авто {i}", 100 + i), "стыковка");
        }

        IReadOnlyList<SaveSlotMetadata> slots = await catalog.ListAsync();
        SaveSlotMetadata manual = slots.First(meta => meta.Slot.Equals(SaveSlotId.Manual(1)));
        Assert.True(manual.CanLoad);
        Assert.Equal(500, manual.Credits);

        int existingAuto = slots.Count(meta => meta.Slot.Kind == SaveSlotKind.Auto && meta.Exists);
        Assert.Equal(SaveSlotLayout.AutoSlotCount, existingAuto);

        SaveLoadResult loaded = await catalog.LoadAsync(SaveSlotId.Manual(1));
        Assert.Equal(SaveLoadStatus.Loaded, loaded.Status);
        Assert.Equal(500, loaded.Save!.Player.Credits);
    }

    [Fact]
    public async Task Catalog_QuickSaveOverwritesAndQuickLoadPrefersIt()
    {
        SaveSlotCatalog catalog = NewCatalog();
        Assert.Null(await catalog.FindQuickLoadSlotAsync());

        await catalog.SaveAutoAsync(NewSave("Авто", 10), "посадка");
        await catalog.QuickSaveAsync(NewSave("Быстрый 1", 20));
        await catalog.QuickSaveAsync(NewSave("Быстрый 2", 30));

        Assert.Equal(SaveSlotId.Quick, await catalog.FindQuickLoadSlotAsync());
        SaveLoadResult loaded = await catalog.LoadAsync(SaveSlotId.Quick);
        Assert.Equal(30, loaded.Save!.Player.Credits);
    }

    [Fact]
    public async Task Catalog_CorruptedSlotRecoversFromItsOwnBackup()
    {
        SaveSlotCatalog catalog = NewCatalog();
        await catalog.SaveAsync(SaveSlotId.Manual(1), NewSave("Первый", 111));
        await catalog.SaveAsync(SaveSlotId.Manual(1), NewSave("Второй", 222));

        string path = catalog.PathFor(SaveSlotId.Manual(1));
        await File.WriteAllTextAsync(path, "{ сломано намеренно");

        SaveSlotMetadata broken = await catalog.InspectAsync(SaveSlotId.Manual(1));
        Assert.True(broken.Corrupted);
        Assert.False(broken.CanLoad);
        Assert.False(string.IsNullOrWhiteSpace(broken.Error));

        SaveLoadResult recovered = await catalog.LoadAsync(SaveSlotId.Manual(1));
        Assert.Equal(SaveLoadStatus.Recovered, recovered.Status);
        Assert.Equal(111, recovered.Save!.Player.Credits);
    }

    [Fact]
    public async Task Catalog_ListIncludesLegacyFileAndFindNewestSeesIt()
    {
        SaveSlotCatalog catalog = NewCatalog();
        Directory.CreateDirectory(_directory);
        SaveGame legacy = NewSave("Старый формат", 42);
        legacy.Metadata.SavedAtUtc = DateTimeOffset.UtcNow.AddDays(-10);
        await File.WriteAllTextAsync(catalog.PathFor(SaveSlotId.Legacy), SaveSerializer.ToJson(legacy));

        await catalog.SaveAsync(SaveSlotId.Manual(1), NewSave("Свежий", 900));

        IReadOnlyList<SaveSlotMetadata> all = await catalog.ListAsync(includeLegacy: true);
        SaveSlotMetadata legacyMeta = all.First(meta => meta.Slot.Kind == SaveSlotKind.Legacy);
        Assert.True(legacyMeta.CanLoad);
        Assert.Equal(42, legacyMeta.Credits);

        SaveSlotMetadata? newest = await catalog.FindNewestAsync();
        Assert.NotNull(newest);
        Assert.Equal(SaveSlotId.Manual(1), newest!.Slot);
        Assert.True(SaveSlotCatalog.HasAnySave(_directory));
    }

    [Fact]
    public async Task Catalog_EmptyDirectoryListsAllSlotsAsMissing()
    {
        SaveSlotCatalog catalog = NewCatalog();
        IReadOnlyList<SaveSlotMetadata> slots = await catalog.ListAsync();
        Assert.Equal(SaveSlotLayout.VisibleSlots.Count, slots.Count);
        Assert.All(slots, meta => Assert.False(meta.Exists));
        Assert.Null(await catalog.FindNewestAsync());
    }

    [Fact]
    public async Task Catalog_MigratesVersionOneSlotAndKeepsCredits()
    {
        SaveSlotCatalog catalog = NewCatalog();
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(
            catalog.PathFor(SaveSlotId.Auto(1)),
            """{"Version":1,"Player":{"Credits":875,"Inventory":{"Лёд":7}},"World":{"WorldSeed":42}}""");

        SaveSlotMetadata meta = await catalog.InspectAsync(SaveSlotId.Auto(1));
        Assert.True(meta.CanLoad);
        Assert.Equal(SaveGame.CurrentVersion, meta.SchemaVersion);
        Assert.Equal(875, meta.Credits);

        SaveLoadResult loaded = await catalog.LoadAsync(SaveSlotId.Auto(1));
        Assert.Equal(SaveLoadStatus.Loaded, loaded.Status);
        Assert.Null(loaded.Save!.Expedition);
    }

    [Fact]
    public void QuickSaveBindings_UseF5AndF9WithoutConflict()
    {
        IReadOnlyList<Binding> save = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.QuickSave);
        IReadOnlyList<Binding> load = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.QuickLoad);
        Assert.Contains(save, b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.F5);
        Assert.Contains(load, b => b.Device == BindingDevice.Keyboard && b.Code == (int)KeyId.F9);
        Assert.Null(BindingTable.FindConflict(InputAction.QuickSave, Binding.Key(KeyId.F5)));
        Assert.Null(BindingTable.FindConflict(InputAction.QuickLoad, Binding.Key(KeyId.F9)));

        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.QuickSave));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.QuickLoad));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Menu, InputAction.QuickSave));
        Assert.Equal("[F5]", PromptFormatter.Prompt(InputAction.QuickSave, InputDeviceKind.KeyboardMouse));
        Assert.Equal("[F9]", PromptFormatter.Prompt(InputAction.QuickLoad, InputDeviceKind.KeyboardMouse));
        Assert.Equal("быстрое сохранение", PromptFormatter.ActionName(InputAction.QuickSave));
        Assert.Equal("быстрая загрузка", PromptFormatter.ActionName(InputAction.QuickLoad));
        Assert.Empty(BindingTable.Validate());
    }
}