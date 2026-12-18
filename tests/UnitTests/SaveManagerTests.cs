using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Network;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты менеджера сохранений и системы бэкапов.</summary>
public sealed class SaveManagerTests : IDisposable
{
    private readonly string _directory;

    public SaveManagerTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-tests-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task LoadAsync_WhenNoSave_ReturnsNotFound()
    {
        var manager = new SaveManager(_directory);
        SaveLoadResult result = await manager.LoadAsync();
        Assert.Equal(SaveLoadStatus.NotFound, result.Status);
        Assert.Null(result.Save);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTrips()
    {
        var manager = new SaveManager(_directory);
        SaveGame save = SaveGame.CreateNew("Пилот", 42);
        save.Player.Credits = 999;

        await manager.SaveAsync(save);
        SaveLoadResult result = await manager.LoadAsync();

        Assert.Equal(SaveLoadStatus.Loaded, result.Status);
        Assert.NotNull(result.Save);
        Assert.Equal("Пилот", result.Save!.Metadata.PlayerName);
        Assert.Equal(999, result.Save.Player.Credits);
    }

    [Fact]
    public async Task SaveAsync_SecondSave_CreatesBackup()
    {
        var manager = new SaveManager(_directory);
        await manager.SaveAsync(SaveGame.CreateNew("Первый", 1));
        await manager.SaveAsync(SaveGame.CreateNew("Второй", 1));

        Assert.Single(manager.ListBackups());
    }

    /// <summary>После «Продолжить» сервер получает прежние слоты, скафандр и маски выработки без повторной выдачи.</summary>
    [Fact]
    public async Task Expedition_ContinuesAtStationWithLootAndDepletedSites()
    {
        var manager = new SaveManager(_directory);
        var kit = StarterKit.CreateNewGame();
        Assert.True(kit.Personal.Remove(1, 1).Success);
        Assert.True(kit.Personal.EquipQuickSlot(2, 3).Success);
        Assert.True(kit.Personal.Add(ItemDefs.CopperId, 2).Success);
        Assert.True(kit.Personal.MoveSlot(1, 8, 2).Success);
        Assert.True(kit.ShipHold.TryAdd(ItemDefs.IronOreId, 4).Success);
        kit.Survival.Health = 79.5;
        kit.Survival.OxygenSeconds = 150.25;
        kit.Survival.SuitEnergy = 48;
        kit.Survival.RadiationDose = 23;
        kit.Survival.EvacuationCount = 1;
        var save = SaveGame.CreateNew("Пилот", 42);
        save.Player.Credits = 1245;
        save.Expedition = new ExpeditionSaveState
        {
            Inventory = kit.CaptureSave(),
            DepletedSites = new() { [ulong.MaxValue] = 0b101, [7] = 0b110 },
        };
        await manager.SaveAsync(save);
        var loaded = Assert.IsType<SaveGame>((await manager.LoadAsync()).Save);
        var server = new GameServer(loaded.World.WorldSeed, startingCredits: loaded.Player.Credits,
            initialExpedition: loaded.Expedition);
        ExpeditionSaveState restored = server.CaptureExpeditionSave();
        Assert.Equal(kit.ToJson(), InventorySaveState.ToJson(restored.Inventory));
        Assert.Equal(save.Expedition.DepletedSites, restored.DepletedSites);
        Assert.Equal(save.Player.Credits, server.CurrentSnapshot.Credits);
        Assert.False(server.CurrentSnapshot.Expedition.Outside);
    }

    /// <summary>Быстрые записи инвентаря не вытесняют сохранение предыдущего мира.</summary>
    [Fact]
    public async Task NewWorld_ArchivesPreviousGameSeparatelyFromAutosaveRotation()
    {
        var manager = new SaveManager(_directory, maxBackups: 1);
        await manager.SaveAsync(SaveGame.CreateNew("Старый", 42));
        var next = SaveGame.CreateNew("Новый", 77);
        await manager.SaveAsync(next, newWorld: true);
        await manager.SaveAsync(next);

        string archive = Path.Combine(_directory, SaveManager.PreviousWorldsDirectoryName);
        string oldFile = Assert.Single(Directory.GetFiles(archive));
        Assert.Equal(42UL, SaveSerializer.FromJson(await File.ReadAllTextAsync(oldFile))!.World.WorldSeed);
        Assert.Equal(77UL, (await manager.LoadAsync()).Save!.World.WorldSeed);
    }

    /// <summary>Старый формат не использовал слоты, поэтому он получает обычный стартовый комплект.</summary>
    [Fact]
    public async Task Expedition_V1PreservesLegacyPlayerAndStartsWithFreshKit()
    {
        var manager = new SaveManager(_directory);
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(manager.SavePath, """
            {"Version":1,"Player":{"Credits":875,"Inventory":{"Лёд":7}},"World":{"WorldSeed":42}}
            """);
        var migrated = Assert.IsType<SaveGame>((await manager.LoadAsync()).Save);
        Assert.Equal(SaveGame.CurrentVersion, migrated.Version);
        Assert.Equal(875, migrated.Player.Credits);
        Assert.Equal(7, migrated.Player.Inventory["Лёд"]);
        Assert.Null(migrated.Expedition);
        var server = new GameServer(migrated.World.WorldSeed, initialExpedition: migrated.Expedition);
        var kit = InventorySystem.FromSave(server.CaptureExpeditionSave().Inventory);
        Assert.Equal(1, kit.Personal.Container.CountOf(ItemDefs.MultitoolMkIId));
    }

    /// <summary>Повреждённая схема не должна тихо заменять рюкзак новым.</summary>
    [Fact]
    public async Task Expedition_BrokenSchemaRecoversBackup()
    {
        var manager = new SaveManager(_directory);
        var save = SaveGame.CreateNew("Пилот", 42);
        save.Expedition = new ExpeditionSaveState { Inventory = StarterKit.CreateNewGame().CaptureSave() };
        await manager.SaveAsync(save);
        await manager.CreateBackupAsync();
        save.Expedition.Inventory.SchemaVersion++;
        await File.WriteAllTextAsync(manager.SavePath, SaveSerializer.ToJson(save));
        SaveLoadResult recovered = await manager.LoadAsync();
        Assert.Equal(SaveLoadStatus.Recovered, recovered.Status);
        Assert.Equal(InventorySaveState.CurrentSchemaVersion, recovered.Save!.Expedition!.Inventory.SchemaVersion);
    }

    [Fact]
    public async Task LoadAsync_CorruptedPrimary_RecoversFromBackup()
    {
        var manager = new SaveManager(_directory);
        await manager.SaveAsync(SaveGame.CreateNew("Старый", 7));   // A
        await manager.SaveAsync(SaveGame.CreateNew("Новый", 7));   // B (бэкап A создан)

        // Портим основной файл.
        await File.WriteAllTextAsync(manager.SavePath, "{ повреждено намеренно");

        SaveLoadResult result = await manager.LoadAsync();

        Assert.Equal(SaveLoadStatus.Recovered, result.Status);
        Assert.NotNull(result.Save);
        Assert.Equal("Старый", result.Save!.Metadata.PlayerName);
        Assert.NotNull(result.SourcePath);

        // Основной файл должен быть восстановлен: следующий Load даёт Loaded.
        SaveLoadResult second = await manager.LoadAsync();
        Assert.Equal(SaveLoadStatus.Loaded, second.Status);
    }

    [Fact]
    public async Task LoadAsync_RecoveryFromBackup_IsAtomicAndLeavesNoTempFile()
    {
        // Регресс: восстановление из бэкапа писало файл напрямую, и прерванная запись могла
        // оставить обрезанный savegame.json. Теперь восстановление идёт через .tmp + замену.
        var manager = new SaveManager(_directory);
        await manager.SaveAsync(SaveGame.CreateNew("Старый", 7));
        await manager.SaveAsync(SaveGame.CreateNew("Новый", 7));

        await File.WriteAllTextAsync(manager.SavePath, "{ повреждено намеренно");

        SaveLoadResult result = await manager.LoadAsync();
        Assert.Equal(SaveLoadStatus.Recovered, result.Status);
        Assert.Equal("Старый", result.Save!.Metadata.PlayerName);

        Assert.True(File.Exists(manager.SavePath));
        Assert.False(File.Exists(DarkSpace.Core.Utils.AtomicJsonFile.TempPath(manager.SavePath)));
        Assert.Equal("Старый", SaveSerializer.FromJson(await File.ReadAllTextAsync(manager.SavePath))!.Metadata.PlayerName);
    }

    [Fact]
    public async Task SaveAsync_IsAtomic_NoTempFileLeftBehind()
    {
        var manager = new SaveManager(_directory);
        await manager.SaveAsync(SaveGame.CreateNew("A", 1));
        Assert.True(File.Exists(manager.SavePath));
        Assert.False(File.Exists(Path.Combine(_directory, "savegame.tmp.json")));
    }

    [Fact]
    public async Task BackupRotation_KeepsAtMostMaxBackups()
    {
        const int max = 3;
        var manager = new SaveManager(_directory, maxBackups: max);
        for (int i = 0; i < 10; i++)
        {
            await manager.SaveAsync(SaveGame.CreateNew($"Игрок {i}", 1));
        }

        Assert.True(manager.ListBackups().Count <= max,
            $"Бэкапов {manager.ListBackups().Count}, ожидалось не больше {max}.");
    }

    [Fact]
    public async Task BackupManager_ListIsSortedNewestFirst()
    {
        var backupManager = new SaveBackupManager(maxBackups: 5);
        string source = Path.Combine(_directory, "source.json");
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(source, "{}");

        string backupDir = Path.Combine(_directory, "backups");
        var baseTime = DateTimeOffset.UtcNow;
        await backupManager.CreateBackupAsync(source, backupDir, baseTime);
        await backupManager.CreateBackupAsync(source, backupDir, baseTime.AddMinutes(1));

        var backups = backupManager.ListBackups(backupDir);
        Assert.Equal(2, backups.Count);
        Assert.True(string.CompareOrdinal(backups[0], backups[1]) > 0, "Свежий бэкап должен идти первым.");
    }

    [Fact]
    public async Task CreateBackupAsync_ReturnsNull_WhenNoSource()
    {
        var backupManager = new SaveBackupManager();
        string missing = Path.Combine(_directory, "nope.json");
        string? result = await backupManager.CreateBackupAsync(missing, Path.Combine(_directory, "backups"));
        Assert.Null(result);
    }
}
