using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Data.Save;

/// <summary>
/// Менеджер сохранений: атомарная запись, резервное копирование и восстановление после повреждений.
/// </summary>
/// <remarks>
/// <para>
/// Все операции ввода-вывода асинхронны. Запись атомарна: данные сначала пишутся во временный
/// файл, затем заменяют основной, что исключает появление «полузаписанного» сохранения.
/// </para>
/// <para>
/// Класс не зависит от Godot: каталог сохранений передаётся извне (в слое движка —
/// <c>ProjectSettings.GlobalizePath("user://saves")</c>).
/// </para>
/// </remarks>
public sealed class SaveManager
{
    /// <summary>Имя основного файла сохранения.</summary>
    public const string SaveFileName = "savegame.json";

    /// <summary>Имя подкаталога для бэкапов.</summary>
    public const string BackupDirectoryName = "backups";

    /// <summary>Отдельная ротация предшествующих миров, чтобы их не вытеснили автосохранения одной вылазки.</summary>
    public const string PreviousWorldsDirectoryName = "previous-worlds";

    private const string TempFileName = "savegame.tmp.json";

    private readonly SaveBackupManager _backupManager;

    /// <summary>Каталог, в котором хранятся сохранения.</summary>
    public string BaseDirectory { get; }

    /// <summary>Полный путь к основному файлу сохранения.</summary>
    public string SavePath { get; }

    /// <summary>Полный путь к каталогу бэкапов.</summary>
    public string BackupDirectory { get; }

    /// <summary>
    /// Создаёт менеджер сохранений.
    /// </summary>
    /// <param name="baseDirectory">Каталог сохранений. Создаётся при необходимости.</param>
    /// <param name="maxBackups">Сколько последних бэкапов хранить.</param>
    /// <exception cref="ArgumentException">Если <paramref name="baseDirectory"/> пуст.</exception>
    public SaveManager(string baseDirectory, int maxBackups = SaveBackupManager.DefaultMaxBackups)
    {
        ArgumentException.ThrowIfNullOrEmpty(baseDirectory);

        BaseDirectory = baseDirectory;
        SavePath = Path.Combine(baseDirectory, SaveFileName);
        BackupDirectory = Path.Combine(baseDirectory, BackupDirectoryName);
        _backupManager = new SaveBackupManager(maxBackups);
    }

    /// <summary>
    /// Сохраняет игру: создаёт бэкап текущего файла, затем атомарно записывает новое сохранение.
    /// </summary>
    /// <param name="save">Состояние игры для записи.</param>
    /// <param name="newWorld">При первой записи новой игры дополнительно архивировать предыдущий мир.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    public async Task SaveAsync(SaveGame save, bool newWorld = false)
    {
        ArgumentNullException.ThrowIfNull(save);

        Directory.CreateDirectory(BaseDirectory);

        // Бэкап предыдущего сохранения перед перезаписью.
        if (File.Exists(SavePath))
        {
            if (newWorld)
            {
                string archive = Path.Combine(BaseDirectory, PreviousWorldsDirectoryName);
                await _backupManager.CreateBackupAsync(SavePath, archive).ConfigureAwait(false);
            }

            await _backupManager.CreateBackupAsync(SavePath, BackupDirectory).ConfigureAwait(false);
        }

        save.Metadata.SavedAtUtc = DateTimeOffset.UtcNow;
        string json = SaveSerializer.ToJson(save);

        string tempPath = Path.Combine(BaseDirectory, TempFileName);
        await File.WriteAllTextAsync(tempPath, json).ConfigureAwait(false);

        // Атомарная замена основного файла.
        File.Move(tempPath, SavePath, overwrite: true);
    }

    /// <summary>
    /// Загружает игру, при повреждении основного файла автоматически откатываясь к бэкапу.
    /// </summary>
    /// <returns>Результат загрузки со статусом, сохранением и источником.</returns>
    public async Task<SaveLoadResult> LoadAsync()
    {
        if (!File.Exists(SavePath))
        {
            return new SaveLoadResult(SaveLoadStatus.NotFound, null, null, null);
        }

        // 1) Пытаемся прочитать основной файл.
        string? lastError = null;
        try
        {
            if (await TryLoadFileAsync(SavePath).ConfigureAwait(false) is { } primary)
            {
                return new SaveLoadResult(SaveLoadStatus.Loaded, primary, SavePath, null);
            }
        }
        catch (Exception ex)
        {
            lastError = ex.Message;
        }

        // 2) Основной файл повреждён — откатываемся по бэкапам от новых к старым.
        foreach (string backup in _backupManager.ListBackups(BackupDirectory))
        {
            try
            {
                if (await TryLoadFileAsync(backup).ConfigureAwait(false) is { } recovered)
                {
                    // Восстанавливаем основной файл из рабочего бэкапа так же атомарно, как и обычное
                    // сохранение: обрыв записи не должен превратить восстановление в новый обрезанный файл.
                    await WriteAtomicAsync(SavePath, SaveSerializer.ToJson(recovered)).ConfigureAwait(false);
                    return new SaveLoadResult(SaveLoadStatus.Recovered, recovered, backup, null);
                }
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
        }

        return new SaveLoadResult(
            SaveLoadStatus.AllFailed,
            null,
            null,
            lastError ?? "Все доступные сохранения повреждены.");
    }

    /// <summary>
    /// Создаёт бэкап текущего сохранения вручную (например, перед важным событием или при выходе).
    /// </summary>
    /// <returns>Путь к созданному бэкапу или <see langword="null"/>, если сохранять нечего.</returns>
    public Task<string?> CreateBackupAsync()
        => _backupManager.CreateBackupAsync(SavePath, BackupDirectory);

    /// <summary>Список доступных бэкапов (от новых к старым).</summary>
    public IReadOnlyList<string> ListBackups() => _backupManager.ListBackups(BackupDirectory);

    /// <summary>Удаляет все сохранения и бэкапы (для тестов и сброса прогресса).</summary>
    public void DeleteAll()
    {
        if (File.Exists(SavePath))
        {
            File.Delete(SavePath);
        }

        if (Directory.Exists(BackupDirectory))
        {
            Directory.Delete(BackupDirectory, recursive: true);
        }
    }

    /// <summary>Полный путь к файлу слота внутри каталога сохранений.</summary>
    /// <param name="slot">Слот сохранения.</param>
    /// <exception cref="ArgumentOutOfRangeException">Слот некорректен.</exception>
    public string SlotPath(SaveSlotId slot) => Path.Combine(BaseDirectory, slot.FileName);

    /// <summary>Каталог бэкапов конкретного слота (<c>backups/&lt;имя слота&gt;</c>).</summary>
    /// <param name="slot">Слот сохранения.</param>
    public string SlotBackupDirectory(SaveSlotId slot)
        => Path.Combine(BackupDirectory, Path.GetFileNameWithoutExtension(slot.FileName));

    /// <summary>
    /// Атомарно записывает сохранение в слот: бэкап прежнего файла, временный файл, замена.
    /// </summary>
    /// <param name="slot">Слот назначения (ручной, авто, быстрое или прежний файл).</param>
    /// <param name="save">Состояние игры.</param>
    /// <remarks>
    /// В отличие от <see cref="SaveAsync"/> файл слота живёт отдельно, а его бэкапы лежат в
    /// собственном подкаталоге — ротация автосейвов не вытесняет бэкапы ручных слотов.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    public async Task SaveToSlotAsync(SaveSlotId slot, SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(save);
        Directory.CreateDirectory(BaseDirectory);

        string path = SlotPath(slot);
        string backupDirectory = SlotBackupDirectory(slot);
        if (File.Exists(path))
        {
            await _backupManager.CreateBackupAsync(path, backupDirectory).ConfigureAwait(false);
        }

        save.Metadata.SavedAtUtc = DateTimeOffset.UtcNow;
        string json = SaveSerializer.ToJson(save);

        string tempPath = Path.Combine(BaseDirectory, Path.GetFileNameWithoutExtension(slot.FileName) + ".tmp.json");
        await File.WriteAllTextAsync(tempPath, json).ConfigureAwait(false);

        // Атомарная замена файла слота.
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>
    /// Читает слот, при повреждении откатываясь к бэкапам этого слота.
    /// </summary>
    /// <param name="slot">Слот сохранения.</param>
    /// <returns>Результат загрузки со статусом, сохранением и источником.</returns>
    public async Task<SaveLoadResult> LoadFromSlotAsync(SaveSlotId slot)
    {
        string path = SlotPath(slot);
        if (!File.Exists(path))
        {
            return new SaveLoadResult(SaveLoadStatus.NotFound, null, null, null);
        }

        string? lastError = null;
        try
        {
            if (await TryLoadFileAsync(path).ConfigureAwait(false) is { } primary)
            {
                return new SaveLoadResult(SaveLoadStatus.Loaded, primary, path, null);
            }
        }
        catch (Exception ex)
        {
            lastError = ex.Message;
        }

        foreach (string backup in _backupManager.ListBackups(SlotBackupDirectory(slot)))
        {
            try
            {
                if (await TryLoadFileAsync(backup).ConfigureAwait(false) is { } recovered)
                {
                    await WriteAtomicAsync(path, SaveSerializer.ToJson(recovered)).ConfigureAwait(false);
                    return new SaveLoadResult(SaveLoadStatus.Recovered, recovered, backup, null);
                }
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
        }

        return new SaveLoadResult(
            SaveLoadStatus.AllFailed,
            null,
            null,
            lastError ?? "Слот сохранения повреждён, бэкапов нет.");
    }

    /// <summary>
    /// Архивирует прежний мир (<c>savegame.json</c>) перед первой записью новой игры.
    /// </summary>
    /// <returns>Путь к архиву или <see langword="null"/>, если архивировать нечего.</returns>
    public Task<string?> ArchivePreviousWorldAsync()
    {
        string archive = Path.Combine(BaseDirectory, PreviousWorldsDirectoryName);
        return _backupManager.CreateBackupAsync(SavePath, archive);
    }

    private static async Task<SaveGame?> TryLoadFileAsync(string path)
    {
        string json = await File.ReadAllTextAsync(path).ConfigureAwait(false);
        SaveGame? save = SaveSerializer.FromJson(json);

        if (save is null)
        {
            return null;
        }

        return SaveMigrations.Migrate(save);
    }

    /// <summary>
    /// Атомарно пишет JSON в файл сохранения/слота: временный файл рядом, затем замена.
    /// </summary>
    /// <param name="path">Полный путь к целевому файлу.</param>
    /// <param name="json">Содержимое сохранения.</param>
    private static async Task WriteAtomicAsync(string path, string json)
    {
        string tempPath = AtomicJsonFile.TempPath(path);
        await File.WriteAllTextAsync(tempPath, json).ConfigureAwait(false);
        File.Move(tempPath, path, overwrite: true);
    }
}
