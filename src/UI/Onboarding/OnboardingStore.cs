using System;
using System.IO;
using DarkSpace.Core.Onboarding;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Onboarding;

/// <summary>
/// Персистентность состояния онбординга и профиля помощи (<c>user://onboarding.json</c>).
/// Отдельный от <c>SettingsStore</c> файл, чтобы не конфликтовать с настройками звука/TTS/управления.
/// </summary>
/// <remarks>
/// Модель и JSON живут в чистом <see cref="OnboardingState"/> (Core); этот класс только читает и
/// атомарно пишет файл, а при повреждённом/чужом файле безопасно откатывается к дефолтам.
/// </remarks>
public static class OnboardingStore
{
    /// <summary>Путь к файлу состояния онбординга в <c>user://</c>.</summary>
    public const string DefaultPath = "user://onboarding.json";

    private const string LogCategory = "Onboarding";
    private const string TempSuffix = ".tmp";

    /// <summary>Текущее состояние онбординга (живой объект).</summary>
    public static OnboardingState Current { get; private set; } = new();

    /// <summary>Было ли состояние уже загружено с диска (или созданы дефолты).</summary>
    public static bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public static bool Dirty { get; private set; }

    /// <summary>Событие изменения состояния (профиль, подсказки, карточка).</summary>
    public static event Action? Changed;

    /// <summary>Загружает состояние один раз за процесс; повторные вызовы ничего не делают.</summary>
    public static void EnsureLoaded()
    {
        if (Loaded)
        {
            return;
        }

        Load(DefaultPath);
    }

    /// <summary>Читает состояние из файла (при отсутствии/ошибке — значения по умолчанию).</summary>
    /// <param name="path">Путь Godot (<c>user://…</c>) или абсолютный путь файловой системы.</param>
    public static void Load(string path = DefaultPath)
    {
        string fullPath = ResolvePath(path);
        var state = new OnboardingState();
        try
        {
            if (File.Exists(fullPath))
            {
                string json = File.ReadAllText(fullPath);
                if (OnboardingState.TryFromJson(json, out OnboardingState parsed))
                {
                    state = parsed;
                    Log.Info(LogCategory, $"Состояние онбординга загружено: {fullPath}");
                }
                else
                {
                    Log.Warning(LogCategory, $"Файл онбординга повреждён или от другой версии, взяты значения по умолчанию: {fullPath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать онбординг ({ex.Message}); используются значения по умолчанию.");
            state = new OnboardingState();
        }

        Current = state;
        Loaded = true;
        Dirty = false;
        Changed?.Invoke();
    }

    /// <summary>Помечает состояние изменённым (запись произойдёт при следующем <see cref="SaveNowIfDirty"/> или <see cref="SaveNow"/>).</summary>
    public static void MarkDirty()
    {
        Dirty = true;
        Changed?.Invoke();
    }

    /// <summary>Записывает состояние немедленно, если есть изменения.</summary>
    public static void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>Атомарно записывает текущее состояние в файл JSON.</summary>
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
            Log.Warning(LogCategory, $"Не удалось сохранить онбординг ({ex.Message}).");
            return false;
        }
    }

    /// <summary>Заменяет текущее состояние (нормализует и помечает изменённым).</summary>
    /// <param name="state">Новое состояние.</param>
    public static void Replace(OnboardingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        Current = state;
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
