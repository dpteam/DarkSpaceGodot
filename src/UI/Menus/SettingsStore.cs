using System;
using System.IO;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Персистентность настроек игры: чтение/запись <c>user://settings.json</c> с дебаунсом,
/// атомарной заменой файла и устойчивостью к повреждённому JSON.
/// </summary>
/// <remarks>
/// Модель и (де)сериализация живут в <see cref="GameSettings"/> (Core, покрыты unit-тестами).
/// Этот класс — тонкая Godot-обёртка ввода-вывода: <c>EnsureLoaded</c> вызывается рано
/// (<c>AudioDirector._Ready</c>), <c>Tick</c> сохраняет изменения через 0.35 с после последнего,
/// а <c>SaveNow</c> — при закрытии панели настроек и выходе.
/// <para>
/// Настройки экрана — исключение из дебаунса: их пишут сразу (<c>SaveNow</c>) при смене режима,
/// разрешения или размера окна. Иначе выход в главное меню или закрытие игры в пределах 0.35 с
/// оставляли на диске старые значения, и окно «сбрасывалось».
/// </para>
/// </remarks>
public static class SettingsStore
{
    /// <summary>Путь к файлу настроек в <c>user://</c>.</summary>
    public const string DefaultPath = "user://settings.json";

    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float SaveDebounceSeconds = 0.35f;

    private const string LogCategory = "Settings";
    private const string TempSuffix = ".tmp";

    /// <summary>Текущие настройки (живой объект; изменяется панелью настроек и аудиодиректором).</summary>
    public static GameSettings Current { get; private set; } = new();

    /// <summary>Были ли настройки уже загружены с диска (или созданы дефолты).</summary>
    public static bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public static bool Dirty { get; private set; }

    /// <summary>Сколько раз настройки успешно записывались в файл.</summary>
    public static int SavedCount { get; private set; }

    private static float _dirtyAge;
    private static bool _displayChecked;

    /// <summary>Загружает настройки один раз за процесс; повторные вызовы ничего не делают.</summary>
    public static void EnsureLoaded()
    {
        if (Loaded)
        {
            return;
        }

        Load(DefaultPath);
    }

    /// <summary>
    /// Гарантирует, что настройки экрана соответствуют диску: если в памяти оказались дефолты,
    /// а в <c>settings.json</c> лежит пользовательский выбор, секция <c>display</c> восстанавливается.
    /// Вызывается перед применением экрана (старт, возврат в главное меню, пересоздание UI).
    /// </summary>
    public static void EnsureDisplayLoaded()
    {
        EnsureLoaded();
        if (_displayChecked)
        {
            return;
        }

        _displayChecked = true;
        string fullPath = ResolvePath(DefaultPath);
        try
        {
            if (!File.Exists(fullPath))
            {
                return;
            }

            DisplaySettings persisted = DisplaySettingsMigration.FromSettingsJson(File.ReadAllText(fullPath));
            if (!DisplaySettingsMigration.ShouldRestore(Current.Display, persisted))
            {
                return;
            }

            Current.Display = persisted.Clone();
            MarkDirty();
            Log.Warning(
                LogCategory,
                "Настройки экрана восстановлены с диска: в памяти были значения по умолчанию.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось сверить настройки экрана с диском ({ex.Message}).");
        }
    }

    /// <summary>Читает настройки из файла (при отсутствии/ошибке — дефолты).</summary>
    /// <param name="path">Путь Godot (<c>user://…</c>) или абсолютный путь ФС.</param>
    public static void Load(string path = DefaultPath)
    {
        string fullPath = ResolvePath(path);
        GameSettings settings = new();
        try
        {
            if (File.Exists(fullPath))
            {
                string json = File.ReadAllText(fullPath);
                bool parsedOk = GameSettings.TryFromJson(json, out GameSettings parsed);

                // Секцию display разбор восстанавливает даже из повреждённого файла — не выбрасываем её.
                settings = parsed;
                if (parsedOk)
                {
                    Log.Info(LogCategory, $"Настройки загружены: {fullPath}");
                }
                else
                {
                    Log.Warning(
                        LogCategory,
                        $"Файл настроек повреждён, используются значения по умолчанию (экран сохранён): {fullPath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать настройки ({ex.Message}); используются значения по умолчанию.");
            settings = new GameSettings();
        }

        Current = settings;
        Loaded = true;
        Dirty = false;
        _dirtyAge = 0f;
        _displayChecked = true;
    }

    /// <summary>Помечает настройки изменёнными (сохранение произойдёт после дебаунса или по <see cref="SaveNowIfDirty"/>).</summary>
    public static void MarkDirty()
    {
        Dirty = true;
        _dirtyAge = 0f;
    }

    /// <summary>Продвигает таймер дебаунса; вызывается из <c>_Process</c> (AudioDirector / SettingsPanel).</summary>
    /// <param name="delta">Кадровое время, с.</param>
    public static void Tick(double delta)
    {
        if (!Dirty)
        {
            return;
        }

        _dirtyAge += (float)delta;
        if (_dirtyAge >= SaveDebounceSeconds)
        {
            SaveNow();
        }
    }

    /// <summary>Сохраняет настройки немедленно, если есть изменения.</summary>
    public static void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>Записывает текущие настройки в файл атомарно (через временный файл).</summary>
    /// <param name="path">Путь Godot (<c>user://…</c>) или абсолютный путь ФС.</param>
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
            _dirtyAge = 0f;
            SavedCount++;
            Log.Info(LogCategory, $"Настройки сохранены: {fullPath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить настройки ({ex.Message}).");
            return false;
        }
    }

    /// <summary>Заменяет текущие настройки (например, после ручной загрузки из другого пути).</summary>
    /// <param name="settings">Новый объект настроек (нормализуется).</param>
    public static void Replace(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Normalize();
        Current = settings;
        Loaded = true;
        _displayChecked = true;
        MarkDirty();
    }

    /// <summary>Переводит <c>user://</c>-путь Godot в путь файловой системы.</summary>
    /// <param name="path">Путь Godot или обычный путь.</param>
    public static string ResolvePath(string path)
    {
        return path.StartsWith("user://", StringComparison.Ordinal) || path.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
    }
}
