using System;
using System.IO;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Файловый стор счёта верфи и гаража: атомарная запись JSON через временный файл,
/// устойчивость к ошибкам чтения/записи.
/// </summary>
/// <remarks>
/// Не зависит от движка: полный путь к файлу передаёт UI-граница (в слое движка —
/// <c>ProjectSettings.GlobalizePath("user://saves/shipyard-garage.json")</c>). Повреждённый
/// файл заменяется чистым счётом со стартовыми кредитами; ошибки логируются и не бросаются наружу.
/// </remarks>
public sealed class ShipMarketLedgerFileStore
{
    private const string LogCategory = "ShipMarket";
    private const string TempSuffix = ".tmp";

    /// <summary>Создаёт стор для указанного файла (загрузка выполняется вызовом <see cref="Load"/>).</summary>
    /// <param name="filePath">Полный путь к JSON-файлу гаража.</param>
    /// <exception cref="ArgumentException">Если путь пуст или состоит из пробелов.</exception>
    public ShipMarketLedgerFileStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
        Current = new ShipMarketLedger();
    }

    /// <summary>Полный путь к файлу гаража.</summary>
    public string FilePath { get; }

    /// <summary>Текущий счёт верфи (живой объект; меняется операциями покупки/продажи).</summary>
    public ShipMarketLedger Current { get; private set; }

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Сколько раз счёт успешно записывался в файл.</summary>
    public int SavedCount { get; private set; }

    /// <summary>
    /// Загружает счёт с диска; при отсутствии, повреждении или ошибке чтения создаёт чистый
    /// счёт со стартовыми кредитами. Исключения наружу не выбрасываются.
    /// </summary>
    public void Load()
    {
        ShipMarketLedger ledger = new();
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (ShipMarketLedger.TryReadJson(json, out ShipMarketLedger? parsed) && parsed is not null)
                {
                    ledger = parsed;
                }
                else
                {
                    Log.Warning(LogCategory, $"Файл гаража верфи повреждён, создан чистый счёт: {FilePath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать гараж верфи ({ex.Message}); создан чистый счёт.");
            ledger = new ShipMarketLedger();
        }

        Current = ledger;
        Loaded = true;
    }

    /// <summary>Заменяет текущий счёт (например, после сброса) и сохраняет его на диск.</summary>
    /// <param name="ledger">Новый счёт верфи.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="ledger"/> равен <see langword="null"/>.</exception>
    public void Replace(ShipMarketLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        Current = ledger;
        Loaded = true;
    }

    /// <summary>
    /// Записывает счёт в файл атомарно (через временный файл). При ошибке не бросает исключение.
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

            File.WriteAllText(tempPath, Current.ToJson());
            File.Move(tempPath, FilePath, overwrite: true);
            SavedCount++;
            Log.Info(LogCategory, $"Гараж верфи сохранён: {FilePath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить гараж верфи ({ex.Message}).");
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
