using System;
using System.IO;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Social;

/// <summary>
/// Файловый стор локальной доски почёта: атомарная запись JSON, дебаунс и устойчивость к ошибкам.
/// </summary>
/// <remarks>
/// Не зависит от Godot: полный путь к файлу передаёт UI-граница (в слое движка —
/// <c>ProjectSettings.GlobalizePath("user://weekly-gathering.json")</c>). Ошибки чтения/записи
/// логируются и не бросают исключений наружу; повреждённый файл заменяется пустым состоянием.
/// </remarks>
public sealed class WeeklyBoardStore
{
    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float DefaultDebounceSeconds = 0.35f;

    private const string LogCategory = "WeeklyBoard";
    private const string TempSuffix = ".tmp";

    private float _dirtyAge;

    /// <summary>Создаёт стор для указанного файла (загрузка выполняется вызовом <see cref="Load"/>).</summary>
    /// <param name="filePath">Полный путь к JSON-файлу доски почёта.</param>
    /// <exception cref="ArgumentException">Если путь пуст или состоит из пробелов.</exception>
    public WeeklyBoardStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    /// <summary>Полный путь к файлу доски почёта.</summary>
    public string FilePath { get; }

    /// <summary>Текущее состояние доски.</summary>
    public WeeklyBoardState State { get; private set; } = new();

    /// <summary>Была ли выполнена загрузка.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public bool Dirty { get; private set; }

    /// <summary>Сколько раз состояние успешно записывалось в файл.</summary>
    public int SavedCount { get; private set; }

    /// <summary>
    /// Загружает состояние с диска; при отсутствии или повреждении файла использует пустую доску.
    /// </summary>
    public void Load()
    {
        WeeklyBoardState state = new();
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (WeeklyBoardState.TryFromJson(json, out WeeklyBoardState parsed))
                {
                    state = parsed;
                }
                else
                {
                    Log.Warning(LogCategory, $"Файл доски почёта повреждён, используется пустая доска: {FilePath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать доску почёта ({ex.Message}); используется пустая доска.");
            state = new WeeklyBoardState();
        }

        State = state;
        Loaded = true;
        Dirty = false;
        _dirtyAge = 0f;
    }

    /// <summary>Добавляет запись о рейсе и помечает состояние изменённым.</summary>
    /// <param name="record">Запись о закрытом рейсе.</param>
    /// <returns><see langword="true"/>, если запись добавлена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public bool RecordRun(WeeklyRunRecord record)
    {
        bool added = State.RecordRun(record);
        if (added)
        {
            MarkDirty();
        }

        return added;
    }

    /// <summary>Добавляет или заменяет запись о сходке и помечает состояние изменённым.</summary>
    /// <param name="record">Запись о сходке.</param>
    /// <returns><see langword="true"/> всегда.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public bool RecordGathering(WeeklyGatheringRecord record)
    {
        bool added = State.RecordGathering(record);
        if (added)
        {
            MarkDirty();
        }

        return added;
    }

    /// <summary>Помечает состояние изменённым: сохранение произойдёт после дебаунса или по <see cref="SaveNowIfDirty"/>.</summary>
    public void MarkDirty()
    {
        Dirty = true;
        _dirtyAge = 0f;
    }

    /// <summary>Продвигает таймер дебаунса; вызывается из <c>_Process</c> UI-панелей.</summary>
    /// <param name="delta">Кадровое время, с.</param>
    /// <param name="debounceSeconds">Задержка перед сохранением, с.</param>
    public void Tick(double delta, float debounceSeconds = DefaultDebounceSeconds)
    {
        if (!Dirty)
        {
            return;
        }

        if (delta > 0.0)
        {
            _dirtyAge += (float)delta;
        }

        if (_dirtyAge >= debounceSeconds)
        {
            SaveNow();
        }
    }

    /// <summary>Сохраняет состояние немедленно, если есть изменения.</summary>
    public void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>
    /// Записывает состояние в файл атомарно (через временный файл). При ошибке не бросает исключение.
    /// </summary>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    public bool SaveNow()
    {
        string tempPath = FilePath + TempSuffix;
        try
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, State.ToJson());
            File.Move(tempPath, FilePath, overwrite: true);
            Dirty = false;
            _dirtyAge = 0f;
            SavedCount++;
            Log.Info(LogCategory, $"Доска почёта сохранена: {FilePath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить доску почёта ({ex.Message}).");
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
