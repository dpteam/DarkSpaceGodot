using System;
using System.IO;
using DarkSpace.Core.Media.Reader;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Gameplay.Media;

/// <summary>
/// Файловое хранилище настроек панели чтения СМИ (<c>user://alien_media_reader.json</c>).
/// </summary>
/// <remarks>
/// Ядро СМИ не знает про файлы и Godot: сессия получает только интерфейс
/// <see cref="IMediaReaderPreferencesStore"/>. Этот класс — тонкий адаптер: читает и атомарно
/// пишет готовый JSON, а при отсутствии или повреждении файла возвращает <see langword="null"/>,
/// чтобы сессия создала свежие настройки и осталась рабочей.
/// </remarks>
public sealed class AlienMediaPreferencesStore : IMediaReaderPreferencesStore
{
    /// <summary>Путь по умолчанию в <c>user://</c>.</summary>
    public const string DefaultPath = "user://alien_media_reader.json";

    private const string LogCategory = "AlienMedia";
    private const string TempSuffix = ".tmp";

    private readonly string _path;

    /// <summary>Создаёт хранилище настроек по указанному пути.</summary>
    /// <param name="path">Путь Godot (<c>user://…</c>) или путь файловой системы.</param>
    public AlienMediaPreferencesStore(string path = DefaultPath)
    {
        _path = string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
    }

    /// <summary>Полный путь файла (для диагностики и тестов).</summary>
    public string Path => _path;

    /// <inheritdoc />
    public string? Read()
    {
        string fullPath = ResolvePath(_path);
        try
        {
            return File.Exists(fullPath) ? File.ReadAllText(fullPath) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать настройки читателя СМИ ({ex.Message}); взяты значения по умолчанию.");
            return null;
        }
    }

    /// <inheritdoc />
    public bool Write(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        string fullPath = ResolvePath(_path);
        string tempPath = fullPath + TempSuffix;
        try
        {
            string? directory = System.IO.Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, json);
            File.Move(tempPath, fullPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить настройки читателя СМИ ({ex.Message}).");
            return false;
        }
    }

    /// <summary>Переводит <c>user://</c>-путь Godot в путь файловой системы.</summary>
    /// <param name="path">Путь Godot или обычный путь.</param>
    /// <returns>Абсолютный путь файловой системы.</returns>
    public static string ResolvePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.StartsWith("user://", StringComparison.Ordinal) || path.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
    }
}