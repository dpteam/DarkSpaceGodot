using System;
using System.IO;
using DarkSpace.Core.Labs;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Godot-граница сохранения лабораторий: путь <c>user://laboratories.json</c> и атомарная запись
/// состояния <see cref="LabSaveState"/> (история результатов, очки исследований, открытия, чертежи).
/// </summary>
/// <remarks>
/// Ядро (<see cref="LabTerminalBridge"/>, <see cref="LabSaveState"/>) не знает про <c>user://</c>;
/// путь передаётся отсюда через <see cref="ProjectSettings.GlobalizePath"/>. Состояние привязано
/// к мировому сиду: файл от другого мира не подмешивается (мост начинает новую историю), поэтому
/// прогресс лабораторий не «переезжает» между вселенными. Все вызовы — в главном потоке.
/// </remarks>
public static class LabTerminalStore
{
    /// <summary>Путь к файлу состояния лабораторий в <c>user://</c>.</summary>
    public const string DefaultPath = "user://laboratories.json";

    private const string LogCategory = "Labs";
    private const string TempSuffix = ".tmp";

    /// <summary>
    /// Загружает состояние лабораторий мира и оборачивает его в мост станционного терминала.
    /// Отсутствующий/повреждённый файл не считается ошибкой: возвращается пустое состояние.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной (задаёт корневой сид сессий).</param>
    /// <param name="creditSink">Приёмник кредитов для наград (см. <see cref="LabTerminalBridge"/>).</param>
    /// <param name="path">Путь Godot (<c>user://…</c>) или обычный путь файловой системы.</param>
    /// <returns>Мост с восстановленной историей или с чистым состоянием.</returns>
    public static LabTerminalBridge Load(ulong worldSeed, Func<double, bool>? creditSink = null, string path = DefaultPath)
    {
        string fullPath = ResolvePath(path);
        try
        {
            if (File.Exists(fullPath))
            {
                string json = File.ReadAllText(fullPath);
                if (LabSaveState.TryFromJson(json, out LabSaveState? state) && state is not null)
                {
                    var bridge = new LabTerminalBridge(worldSeed, state, creditSink);
                    Log.Info(LogCategory, $"Состояние лабораторий загружено: {fullPath} (история {bridge.HistoryCount}).");
                    return bridge;
                }

                Log.Warning(LogCategory, $"Файл лабораторий повреждён или устарел, начинаем новую историю: {fullPath}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать состояние лабораторий ({ex.Message}); начинаем новую историю.");
        }

        return new LabTerminalBridge(worldSeed, null, creditSink);
    }

    /// <summary>Атомарно записывает состояние лабораторий моста в JSON-файл.</summary>
    /// <param name="bridge">Мост терминала (источник состояния).</param>
    /// <param name="path">Путь Godot (<c>user://…</c>) или обычный путь файловой системы.</param>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="bridge"/> равен <see langword="null"/>.</exception>
    public static bool Save(LabTerminalBridge bridge, string path = DefaultPath)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        string fullPath = ResolvePath(path);
        string tempPath = fullPath + TempSuffix;
        try
        {
            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, bridge.ToJson());
            File.Move(tempPath, fullPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить состояние лабораторий ({ex.Message}).");
            return false;
        }
    }

    /// <summary>Переводит <c>user://</c>/<c>res://</c> путь Godot в путь файловой системы.</summary>
    /// <param name="path">Путь Godot или обычный путь.</param>
    /// <returns>Абсолютный путь.</returns>
    public static string ResolvePath(string path)
    {
        return path.StartsWith("user://", StringComparison.Ordinal) || path.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
    }
}