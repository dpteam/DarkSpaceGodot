using System;
using System.IO;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.CharacterCreation;

/// <summary>
/// Файловый стор настроек новой игры (<c>user://character_setup.json</c>): атомарная запись,
/// дебаунс и устойчивость к ошибкам, по образцу <c>PilotProfileFileStore</c>.
/// </summary>
/// <remarks>
/// Не зависит от движка: полный путь передаёт UI-граница. При отсутствии или повреждении файла
/// загружаются настройки по умолчанию, ошибки чтения/записи логируются и не бросаются наружу.
/// Запись идёт через временный файл <c>.tmp</c> и атомарную замену.
/// </remarks>
public sealed class CharacterSetupFileStore
{
    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float DefaultDebounceSeconds = 0.35f;

    private const string LogCategory = "CharacterSetup";
    private const string TempSuffix = ".tmp";

    private float _dirtyAge;

    /// <summary>Создаёт стор для указанного файла (загрузка выполняется вызовом <see cref="Load"/>).</summary>
    /// <param name="filePath">Полный путь к JSON-файлу настроек.</param>
    /// <exception cref="ArgumentException">Если путь пуст или состоит из пробелов.</exception>
    public CharacterSetupFileStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
        Current = NewGameSetup.CreateDefault();
    }

    /// <summary>Полный путь к файлу настроек.</summary>
    public string FilePath { get; }

    /// <summary>Текущие настройки (живой объект; изменяется через <see cref="Replace"/>).</summary>
    public NewGameSetup Current { get; private set; }

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public bool Dirty { get; private set; }

    /// <summary>Сколько раз файл успешно записывался.</summary>
    public int SavedCount { get; private set; }

    /// <summary>
    /// Загружает настройки с диска; при отсутствии, повреждении или ошибке чтения использует
    /// значения по умолчанию. Исключения наружу не выбрасываются.
    /// </summary>
    public void Load()
    {
        NewGameSetup setup = NewGameSetup.CreateDefault();
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (CharacterCreationJson.TryFromJson(json, out NewGameSetup? parsed) && parsed is not null)
                {
                    setup = parsed;
                }
                else
                {
                    Log.Warning(LogCategory, $"Файл настроек новой игры повреждён, используются значения по умолчанию: {FilePath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать настройки новой игры ({ex.Message}); используются значения по умолчанию.");
            setup = NewGameSetup.CreateDefault();
        }

        Current = setup;
        Loaded = true;
        Dirty = false;
        _dirtyAge = 0f;
    }

    /// <summary>Заменяет текущие настройки нормализованной копией и помечает файл изменённым.</summary>
    /// <param name="setup">Новые настройки.</param>
    /// <exception cref="ArgumentNullException">Настройки равны <see langword="null"/>.</exception>
    public void Replace(NewGameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        var copy = setup.Clone();
        copy.Normalize();
        Current = copy;
        Loaded = true;
        MarkDirty();
    }

    /// <summary>Сбрасывает настройки к значениям по умолчанию и помечает файл изменённым.</summary>
    public void ResetToDefault() => Replace(NewGameSetup.CreateDefault());

    /// <summary>Помечает настройки изменёнными: сохранение произойдёт после дебаунса или по <see cref="SaveNowIfDirty"/>.</summary>
    public void MarkDirty()
    {
        Dirty = true;
        _dirtyAge = 0f;
    }

    /// <summary>Продвигает таймер дебаунса; вызывается из <c>_Process</c> UI-панели.</summary>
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

    /// <summary>Сохраняет настройки немедленно, если есть изменения.</summary>
    public void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>
    /// Записывает настройки в файл атомарно (через временный файл). При ошибке не бросает исключение.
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

            File.WriteAllText(tempPath, CharacterCreationJson.ToJson(Current));
            File.Move(tempPath, FilePath, overwrite: true);
            Dirty = false;
            _dirtyAge = 0f;
            SavedCount++;
            Log.Info(LogCategory, $"Настройки новой игры сохранены: {FilePath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить настройки новой игры ({ex.Message}).");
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
