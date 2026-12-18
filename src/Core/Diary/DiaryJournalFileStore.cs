using System;
using System.IO;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Файловое хранилище дневника пилота (JSON schema 1): атомарная запись через временный файл,
/// устойчивость к ошибкам и загрузка с восстановлением после повреждения.
/// </summary>
/// <remarks>
/// <para>
/// Не зависит от движка: полный путь передаёт UI-граница (<c>user://diary.json</c> через
/// <c>ProjectSettings.GlobalizePath</c>). Ошибки чтения/записи логируются и не бросаются наружу:
/// потеря дневника не должна ломать полёт или хаб.
/// </para>
/// <para>
/// Журнал одного мира: если файл принадлежит другому мировому сиду, <see cref="Load"/> возвращает
/// пустую летопись и <see cref="DiaryLoadStatus.Empty"/>, чтобы записи и сиды не смешивались.
/// </para>
/// </remarks>
public sealed class DiaryJournalFileStore
{
    private const string LogCategory = "Diary";
    private const string TempSuffix = ".tmp";

    private DiaryJournal? _current;

    /// <summary>Создаёт стор для указанного файла (загрузка выполняется вызовом <see cref="Load"/>).</summary>
    /// <param name="filePath">Полный путь к JSON-файлу дневника.</param>
    /// <exception cref="ArgumentException">Если путь пуст или состоит из пробелов.</exception>
    public DiaryJournalFileStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    /// <summary>Полный путь к файлу дневника.</summary>
    public string FilePath { get; }

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Сколько раз файл успешно записывался.</summary>
    public int SavedCount { get; private set; }

    /// <summary>Текущий журнал; до <see cref="Load"/> равен <see langword="null"/>.</summary>
    public DiaryJournal? Current => _current;

    /// <summary>Существует ли файл дневника.</summary>
    public bool Exists => File.Exists(FilePath);

    /// <summary>
    /// Загружает журнал с диска; при отсутствии или ошибке чтения создаёт пустую летопись.
    /// </summary>
    /// <param name="worldSeed">Мировой сид текущей вселенной.</param>
    /// <returns>Статус загрузки (пустой/битый файл не считается ошибкой).</returns>
    public DiaryLoadStatus Load(ulong worldSeed)
    {
        string? json = null;
        try
        {
            if (File.Exists(FilePath))
            {
                json = File.ReadAllText(FilePath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать дневник ({ex.Message}); начата пустая летопись.");
            json = null;
        }

        var journal = new DiaryJournal(worldSeed);
        DiaryLoadStatus status = journal.Load(json);
        if (status == DiaryLoadStatus.Corrupt)
        {
            Log.Warning(LogCategory, $"Файл дневника повреждён, начата пустая летопись: {FilePath}");
        }

        _current = journal;
        Loaded = true;
        return status;
    }

    /// <summary>Сохраняет журнал немедленно, если у него есть несохранённые изменения.</summary>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <returns><see langword="true"/>, если запись выполнена или сохранять было нечего.</returns>
    public bool SaveNowIfDirty(long gameSecond)
    {
        if (_current is null || !_current.Dirty)
        {
            return true;
        }

        return Save(_current, gameSecond);
    }

    /// <summary>Записывает журнал атомарно (через временный файл). При ошибке не бросает исключение.</summary>
    /// <param name="journal">Журнал для записи.</param>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="journal"/> равен <see langword="null"/>.</exception>
    public bool Save(DiaryJournal journal, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(journal);
        string tempPath = FilePath + TempSuffix;
        try
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, journal.ToJson());
            File.Move(tempPath, FilePath, overwrite: true);
            journal.MarkSaved(gameSecond);
            _current = journal;
            SavedCount++;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить дневник ({ex.Message}).");
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException)
            {
                // Очистка временного файла не должна маскировать исходную ошибку сохранения.
            }

            return false;
        }
    }
}