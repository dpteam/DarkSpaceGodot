using System;
using System.IO;

namespace DarkSpace.Core.Utils;

/// <summary>
/// Атомарная запись текстовых (JSON) файлов состояния: сначала временный файл, затем замена.
/// </summary>
/// <remarks>
/// <para>
/// Прямая запись поверх основного файла оставляет обрезанный JSON, если процесс/питание прервётся
/// посередине: читатель видит повреждённый файл и (в зависимости от подсистемы) сбрасывает прогресс.
/// Запись через <c>.tmp</c> + <see cref="File.Move(string, string, bool)"/> гарантирует, что
/// основной файл либо старый, либо новый целиком.
/// </para>
/// <para>
/// Класс не зависит от Godot и не логирует: решение «сообщить или промолчать» остаётся за
/// вызывающим слоем (<see cref="TryWrite"/> отдаёт исключение наружу как результат).
/// </para>
/// </remarks>
public static class AtomicJsonFile
{
    /// <summary>Суффикс временного файла рядом с целевым.</summary>
    public const string TempSuffix = ".tmp";

    /// <summary>
    /// Записывает текст атомарно: <c>&lt;path&gt;.tmp</c> → замена <paramref name="path"/> (UTF-8 без BOM).
    /// </summary>
    /// <param name="path">Полный путь к целевому файлу; каталог создаётся при необходимости.</param>
    /// <param name="content">Содержимое файла.</param>
    /// <exception cref="ArgumentException">Путь пуст или состоит из пробелов.</exception>
    /// <exception cref="ArgumentNullException">Содержимое равно <see langword="null"/>.</exception>
    /// <exception cref="IOException">Ошибка ввода-вывода (каталог недоступен, файл занят).</exception>
    /// <exception cref="UnauthorizedAccessException">Нет прав на запись.</exception>
    public static void Write(string path, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(content);

        string tempPath = TempPath(path);
        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, content);
            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            // Временный файл не должен пережить неудачную запись и попасть в следующую ротацию.
            TryDelete(tempPath);
            throw;
        }
    }

    /// <summary>
    /// Пытается записать текст атомарно, не бросая исключений наружу.
    /// </summary>
    /// <param name="path">Полный путь к целевому файлу.</param>
    /// <param name="content">Содержимое файла.</param>
    /// <param name="error">Исключение при неудаче или <see langword="null"/> при успехе.</param>
    /// <returns><see langword="true"/>, если файл записан.</returns>
    public static bool TryWrite(string path, string content, out Exception? error)
    {
        try
        {
            Write(path, content);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            error = ex;
            return false;
        }
    }

    /// <summary>Путь временного файла, который использует атомарная запись для целевого пути.</summary>
    /// <param name="path">Полный путь к целевому файлу.</param>
    public static string TempPath(string path) => path + TempSuffix;

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Очистка временного файла не должна маскировать исходную ошибку записи.
        }
    }
}