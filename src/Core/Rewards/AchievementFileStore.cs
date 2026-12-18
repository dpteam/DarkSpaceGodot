using System;
using System.IO;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Файловый стор достижений: атомарная запись <c>achievements.json</c>, дебаунс и устойчивость к ошибкам.
/// </summary>
/// <remarks>
/// <para>
/// Не зависит от Godot: полный путь к файлу передаёт UI-граница (в слое движка —
/// <c>ProjectSettings.GlobalizePath("user://achievements.json")</c>). Формат — <see cref="RewardsSaveState"/>
/// (camelCase, <c>schemaVersion = 1</c>). Ошибки чтения/записи логируются и не бросаются наружу;
/// отсутствующий, пустой, повреждённый или несовместимый по версии файл заменяется пустым состоянием.
/// </para>
/// <para>
/// Запись идёт через временный файл <c>.tmp</c> и атомарную замену
/// <see cref="File.Move(string, string, bool)"/>. Дебаунс — по кадровому времени из UI (<see cref="Tick"/>),
/// системные часы не используются.
/// </para>
/// </remarks>
public sealed class AchievementFileStore
{
    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float DefaultDebounceSeconds = 0.35f;

    private const string LogCategory = "Achievements";

    private float _dirtyAge;

    /// <summary>Создаёт стор для указанного файла (загрузка выполняется вызовом <see cref="Load"/>).</summary>
    /// <param name="filePath">Полный путь к JSON-файлу достижений.</param>
    /// <exception cref="ArgumentException">Если путь пуст или состоит из пробелов.</exception>
    public AchievementFileStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
        Service = new AchievementService();
    }

    /// <summary>Полный путь к файлу достижений.</summary>
    public string FilePath { get; }

    /// <summary>Текущий сервис достижений (статистика, разблокировки, косметика).</summary>
    public AchievementService Service { get; private set; }

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public bool Dirty { get; private set; }

    /// <summary>Сколько раз состояние успешно записывалось в файл.</summary>
    public int SavedCount { get; private set; }

    /// <summary>Сколько раз файл был признан повреждённым или несовместимым при загрузке.</summary>
    public int CorruptedLoadCount { get; private set; }

    /// <summary>
    /// Загружает достижения с диска; при отсутствии, повреждении или ошибке чтения использует
    /// пустое состояние. Исключения наружу не выбрасываются.
    /// </summary>
    public void Load()
    {
        AchievementService service = new();
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (AchievementService.TryFromJson(json, out AchievementService parsed))
                {
                    service = parsed;
                }
                else
                {
                    CorruptedLoadCount++;
                    Log.Warning(LogCategory, $"Файл достижений повреждён или несовместим, прогресс сброшен: {FilePath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            CorruptedLoadCount++;
            Log.Warning(LogCategory, $"Не удалось прочитать файл достижений ({ex.Message}); используется пустое состояние.");
            service = new AchievementService();
        }

        Service = service;
        Loaded = true;
        Dirty = false;
        _dirtyAge = 0f;
    }

    /// <summary>Заменяет сервис состоянием из JSON и помечает файл изменённым.</summary>
    /// <param name="json">Текст JSON схемы наград.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран; иначе сервис сбрасывается в пустой.</returns>
    public bool ReplaceFromJson(string? json)
    {
        bool ok = AchievementService.TryFromJson(json, out AchievementService service);
        Service = service;
        Loaded = true;
        MarkDirty();
        return ok;
    }

    /// <summary>Полностью сбрасывает прогресс достижений и помечает файл изменённым.</summary>
    public void Reset()
    {
        Service = new AchievementService();
        Loaded = true;
        MarkDirty();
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
    /// Записывает достижения в файл атомарно (через временный файл). При ошибке не бросает исключение.
    /// </summary>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    public bool SaveNow()
    {
        string tempPath = AtomicJsonFile.TempPath(FilePath);
        try
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = Service.ToJson();
            AtomicJsonFile.Write(FilePath, json);
            SavedCount++;
            Dirty = false;
            _dirtyAge = 0f;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить достижения ({ex.Message}).");

            // Временный файл не должен остаться на диске: иначе следующая запись может
            // подхватить обрезанный JSON (атомарная запись чистит его сама, здесь — страховка).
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
