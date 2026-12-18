using DarkSpace.Core.Data.Save;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессии устойчивости сохранений к битым данным: огромное/NaN игровое время, порядок бэкапов
/// с одинаковой меткой времени и атомарная перезапись файла при восстановлении из бэкапа.
/// </summary>
public sealed class SaveRobustnessTests : IDisposable
{
    private readonly string _directory;

    public SaveRobustnessTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-robust-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    /// <summary>
    /// NaN/∞/огромное время из битого (или правленого руками) сейва раньше роняли отрисовку
    /// панели слотов: <see cref="TimeSpan.FromSeconds"/> бросал ArgumentException/OverflowException.
    /// </summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-5.0)]
    [InlineData(1e30)]
    public void PlayTimeLabel_NonFiniteOrAbsurdValue_DoesNotThrow(double seconds)
    {
        SaveSlotMetadata meta = SaveSlotMetadata.Missing(SaveSlotId.Manual(1)) with { PlayTimeSeconds = seconds };

        string label = meta.PlayTimeLabel();

        Assert.False(string.IsNullOrWhiteSpace(label));
        Assert.Contains(":", label);
    }

    /// <summary>Метаданные слота из сейва с битым игровым временем остаются пригодными для UI.</summary>
    [Theory]
    [InlineData("NaN")]
    [InlineData("null")]
    [InlineData("1e30")]
    public void From_AbsurdPlayTime_ProducesLabelableMetadata(string jsonNumber)
    {
        string json = "{\"Version\":2,\"Player\":{\"Credits\":1}," +
            "\"Metadata\":{\"PlayTimeSeconds\":" + jsonNumber + "}}";
        SaveGame save = SaveMigrations.Migrate(SaveSerializer.FromJson(json)!);

        SaveSlotMetadata meta = SaveSlotMetadata.From(SaveSlotId.Auto(1), save);

        Assert.InRange(meta.PlayTimeSeconds, 0.0, SaveSlotMetadata.MaxPlayTimeSeconds);
        Assert.Matches(@"^\d{2,}:\d{2}:\d{2}$", meta.PlayTimeLabel());
    }

    /// <summary>Обычное время по-прежнему форматируется как «чч:мм:сс».</summary>
    [Fact]
    public void PlayTimeLabel_NormalValue_KeepsFormat()
    {
        SaveSlotMetadata meta = SaveSlotMetadata.Missing(SaveSlotId.Manual(1)) with { PlayTimeSeconds = 3725 };

        Assert.Equal("01:02:05", meta.PlayTimeLabel());
    }

    /// <summary>
    /// Бэкапы одной миллисекунды: возраст определяется временем записи файла, а не именем.
    /// Раньше при равной метке времени ротация удаляла самый свежий бэкап, а восстановление
    /// брало более старый.
    /// </summary>
    [Fact]
    public void BackupRotation_SameTimestamp_KeepsNewestAndDeletesOldest()
    {
        var backups = new SaveBackupManager(maxBackups: 1);
        string backupDir = Path.Combine(_directory, "backups");
        Directory.CreateDirectory(backupDir);
        DateTime written = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        WriteBackup(backupDir, "20261219T120000000", 0, "A", written);
        WriteBackup(backupDir, "20261219T120000000", 1, "B", written.AddTicks(1));
        WriteBackup(backupDir, "20261219T120000000", 0, "C", written.AddTicks(2));

        Assert.Equal(1, backups.Rotate(backupDir));

        string remaining = Assert.Single(backups.ListBackups(backupDir));
        Assert.Equal("C", File.ReadAllText(remaining));
    }

    /// <summary>При равной метке времени новые файлы идут первыми, включая повторно занятое базовое имя.</summary>
    [Fact]
    public void ListBackups_SameTimestamp_OrdersByWriteTime()
    {
        var backups = new SaveBackupManager(maxBackups: 10);
        string backupDir = Path.Combine(_directory, "backups");
        Directory.CreateDirectory(backupDir);
        DateTime written = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        WriteBackup(backupDir, "20261219T120000000", 0, "старый", written);
        WriteBackup(backupDir, "20261219T120000000", 1, "средний", written.AddTicks(1));
        WriteBackup(backupDir, "20261219T120000000", 2, "свежий", written.AddTicks(2));

        IReadOnlyList<string> list = backups.ListBackups(backupDir);

        Assert.Equal(3, list.Count);
        Assert.EndsWith("savebackup-20261219T120000000-2.json", list[0]);
        Assert.EndsWith("savebackup-20261219T120000000-1.json", list[1]);
        Assert.EndsWith("savebackup-20261219T120000000.json", list[2]);
    }

    /// <summary>
    /// Имя файла не задаёт возраст: после ротации базовое имя используется повторно, поэтому
    /// файл без суффикса может быть свежее файла <c>-1</c>. Восстановление должно брать свежий.
    /// </summary>
    [Fact]
    public async Task ListBackups_RecycledBaseName_UsesWriteTimeNotName()
    {
        var backups = new SaveBackupManager(maxBackups: 5);
        string backupDir = Path.Combine(_directory, "backups");
        Directory.CreateDirectory(backupDir);
        DateTime written = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        WriteBackup(backupDir, "20261219T120000000", 1, "старый", written);
        WriteBackup(backupDir, "20261219T120000000", 0, "свежий", written.AddTicks(1));

        string latest = Assert.IsType<string>(backups.GetLatestBackup(backupDir));

        Assert.EndsWith("savebackup-20261219T120000000.json", latest);
        Assert.Equal("свежий", await File.ReadAllTextAsync(latest));
    }

    /// <summary>Создаёт файл бэкапа вручную: имя и время записи под контролем теста.</summary>
    private static void WriteBackup(string directory, string stamp, int suffix, string payload, DateTime writtenUtc)
    {
        string name = suffix == 0
            ? $"savebackup-{stamp}.json"
            : $"savebackup-{stamp}-{suffix}.json";
        string path = Path.Combine(directory, name);
        File.WriteAllText(path, payload);
        File.SetLastWriteTimeUtc(path, writtenUtc);
    }

    /// <summary>Восстановление основного файла из бэкапа пишет через временный файл и не оставляет мусора.</summary>
    [Fact]
    public async Task LoadAsync_Recovery_LeavesNoTempFileAndKeepsValidPrimary()
    {
        var manager = new SaveManager(_directory);
        await manager.SaveAsync(SaveGame.CreateNew("Старый", 7));
        await manager.SaveAsync(SaveGame.CreateNew("Новый", 7));
        await File.WriteAllTextAsync(manager.SavePath, "{ сломано намеренно");

        SaveLoadResult result = await manager.LoadAsync();

        Assert.Equal(SaveLoadStatus.Recovered, result.Status);
        Assert.False(File.Exists(manager.SavePath + ".tmp"), "после восстановления не должно оставаться временных файлов");
        Assert.NotNull(SaveSerializer.FromJson(await File.ReadAllTextAsync(manager.SavePath)));
    }

    /// <summary>Повреждённый слот с огромным временем остаётся читаемым для панели, без исключений.</summary>
    [Fact]
    public async Task InspectAsync_AbsurdPlayTime_ReturnsLoadableMetadata()
    {
        var catalog = new SaveSlotCatalog(new SaveManager(_directory));
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(
            catalog.PathFor(SaveSlotId.Manual(1)),
            "{\"Version\":2,\"Player\":{\"Credits\":10},\"Metadata\":{\"PlayTimeSeconds\":1e30}}");

        SaveSlotMetadata meta = await catalog.InspectAsync(SaveSlotId.Manual(1));

        Assert.True(meta.CanLoad);
        Assert.Equal("100000:00:00", meta.PlayTimeLabel());
    }
}