using System;
using System.IO;
using DarkSpace.Core.Npc.Sleep;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Персистентность настроек микрофона/сна NPC (<c>user://npc_sleep.json</c>).
/// Отдельный от <c>SettingsStore</c> файл, чтобы не трогать <c>SettingsPanel</c> и не
/// конфликтовать с настройками звука/TTS/управления.
/// </summary>
/// <remarks>
/// Модель и JSON живут в чистом <see cref="NpcSleepSettings"/>; этот класс только читает и
/// атомарно пишет файл, а при повреждённом/чужом файле безопасно откатывается к дефолтам.
/// </remarks>
public static class NpcSleepSettingsStore
{
    /// <summary>Путь к файлу настроек в <c>user://</c>.</summary>
    public const string DefaultPath = "user://npc_sleep.json";

    private const string LogCategory = "NpcSleep";
    private const string TempSuffix = ".tmp";

    /// <summary>Текущие настройки (живой объект).</summary>
    public static NpcSleepSettings Current { get; private set; } = new();

    /// <summary>Были ли настройки уже загружены с диска (или созданы дефолты).</summary>
    public static bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public static bool Dirty { get; private set; }

    /// <summary>Событие изменения настроек.</summary>
    public static event Action? Changed;

    /// <summary>Загружает настройки один раз за процесс; повторные вызовы ничего не делают.</summary>
    public static void EnsureLoaded()
    {
        if (Loaded)
        {
            return;
        }

        Load(DefaultPath);
    }

    /// <summary>Читает настройки из файла (при отсутствии/ошибке — значения по умолчанию).</summary>
    /// <param name="path">Путь Godot (<c>user://…</c>) или абсолютный путь файловой системы.</param>
    public static void Load(string path = DefaultPath)
    {
        string fullPath = ResolvePath(path);
        var settings = new NpcSleepSettings();
        try
        {
            if (File.Exists(fullPath))
            {
                string json = File.ReadAllText(fullPath);
                if (NpcSleepSettings.TryFromJson(json, out NpcSleepSettings? parsed) && parsed is not null)
                {
                    settings = parsed;
                    Log.Info(LogCategory, $"Настройки сна NPC загружены: {fullPath}");
                }
                else
                {
                    Log.Warning(LogCategory, $"Файл настроек сна NPC повреждён или от другой версии, взяты значения по умолчанию: {fullPath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать настройки сна NPC ({ex.Message}); используются значения по умолчанию.");
            settings = new NpcSleepSettings();
        }

        Current = settings;
        Loaded = true;
        Dirty = false;
        Changed?.Invoke();
    }

    /// <summary>Помечает настройки изменёнными (запись произойдёт при следующем сохранении).</summary>
    public static void MarkDirty()
    {
        Dirty = true;
        Changed?.Invoke();
    }

    /// <summary>Записывает настройки немедленно, если есть изменения.</summary>
    public static void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>Атомарно записывает текущие настройки в файл JSON.</summary>
    /// <param name="path">Путь Godot (<c>user://…</c>) или абсолютный путь файловой системы.</param>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    public static bool SaveNow(string path = DefaultPath)
    {
        string fullPath = ResolvePath(path);
        string tempPath = fullPath + TempSuffix;
        try
        {
            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, Current.ToJson());
            File.Move(tempPath, fullPath, overwrite: true);
            Dirty = false;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить настройки сна NPC ({ex.Message}).");
            return false;
        }
    }

    /// <summary>Заменяет текущие настройки (нормализует и помечает изменёнными).</summary>
    /// <param name="settings">Новые настройки.</param>
    public static void Replace(NpcSleepSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Normalize();
        Current = settings;
        Loaded = true;
        MarkDirty();
    }

    /// <summary>Переводит <c>user://</c>-путь Godot в путь файловой системы.</summary>
    /// <param name="path">Путь Godot или обычный путь.</param>
    /// <returns>Абсолютный путь.</returns>
    public static string ResolvePath(string path)
    {
        return path.StartsWith("user://", StringComparison.Ordinal) || path.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
    }
}
