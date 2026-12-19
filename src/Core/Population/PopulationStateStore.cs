using System;
using System.IO;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Population;

/// <summary>
/// Файловое хранилище открытого игроком населения и отношений с жителями
/// (<c>population_memory.json</c>): атомарная запись через временный файл.
/// </summary>
/// <remarks>
/// Полный путь передаёт UI-граница (в игре — <c>user://population_memory.json</c>).
/// Хранилище не входит в основной сейв и не меняет детерминированную генерацию: оно лишь
/// запоминает встречи, разговоры и личные отношения. При отсутствии/повреждении файла
/// состояние создаётся заново; ошибки чтения/записи логируются и не бросаются наружу.
/// </remarks>
public sealed class PopulationStateStore
{
    private const string LogCategory = "Population";
    private const string TempSuffix = ".tmp";

    /// <summary>Создаёт хранилище для указанного JSON-файла.</summary>
    /// <param name="filePath">Полный путь к файлу.</param>
    /// <exception cref="ArgumentException">Если путь пуст.</exception>
    public PopulationStateStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
        Current = new PopulationState();
    }

    /// <summary>Полный путь к файлу состояния.</summary>
    public string FilePath { get; }

    /// <summary>Текущее состояние (живой объект; изменяется методами населения).</summary>
    public PopulationState Current { get; private set; }

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public bool Dirty { get; private set; }

    /// <summary>Сколько раз файл успешно записывался.</summary>
    public int SavedCount { get; private set; }

    /// <summary>
    /// Загружает состояние с диска. Если файл отсутствует или повреждён, создаётся новое состояние
    /// с указанным мировым сидом (0 — сохраняется прежнее значение/ноль).
    /// </summary>
    /// <param name="worldSeed">Мировой сид; при несовпадении с файлом состояние сбрасывается.</param>
    public void Load(ulong worldSeed = 0UL)
    {
        PopulationState state = new() { WorldSeed = worldSeed };
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (PopulationState.TryFromJson(json, out PopulationState? parsed) && parsed is not null)
                {
                    if (worldSeed != 0UL && parsed.WorldSeed != 0UL && parsed.WorldSeed != worldSeed)
                    {
                        Log.Warning(LogCategory, "Файл населения относится к другому мировому сиду; состояние сброшено.");
                    }
                    else
                    {
                        state = parsed;
                        if (worldSeed != 0UL)
                        {
                            state.WorldSeed = worldSeed;
                        }
                    }
                }
                else
                {
                    Log.Warning(LogCategory, $"Файл населения повреждён, состояние создано заново: {FilePath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать состояние населения ({ex.Message}); создано новое.");
            state = new PopulationState { WorldSeed = worldSeed };
        }

        Current = state;
        Loaded = true;
        Dirty = false;
    }

    /// <summary>Заменяет состояние нормализованной копией и помечает файл изменённым.</summary>
    /// <param name="state">Новое состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public void Replace(PopulationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        PopulationState copy = state.Clone();
        copy.Normalize();
        Current = copy;
        Loaded = true;
        MarkDirty();
    }

    /// <summary>Помечает состояние изменённым (запись выполнит <see cref="SaveNow"/>).</summary>
    public void MarkDirty() => Dirty = true;

    /// <summary>Сохраняет состояние, если есть изменения.</summary>
    public void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>Атомарно записывает состояние в файл.</summary>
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

            File.WriteAllText(tempPath, Current.ToJson());
            File.Move(tempPath, FilePath, overwrite: true);
            Dirty = false;
            SavedCount++;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить состояние населения ({ex.Message}).");
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException)
            {
                // Очистка временного файла не должна маскировать исходную ошибку.
            }

            return false;
        }
    }
}