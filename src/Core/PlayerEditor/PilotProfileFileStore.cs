using System;
using System.IO;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>
/// Файловый стор локального профиля пилота: атомарная запись JSON, дебаунс и устойчивость к ошибкам.
/// </summary>
/// <remarks>
/// Не зависит от Godot: полный путь к файлу передаёт UI-граница (в слое движка —
/// <c>ProjectSettings.GlobalizePath("user://player_profile.json")</c>). Ошибки чтения/записи
/// логируются и не бросают исключений наружу; повреждённый файл заменяется пресетом «Пилот».
/// Запись идёт через временный файл <c>.tmp</c> и атомарную замену <see cref="File.Move(string, string, bool)"/>.
/// </remarks>
public sealed class PilotProfileFileStore
{
    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float DefaultDebounceSeconds = 0.35f;

    private const string LogCategory = "PlayerProfile";
    private const string TempSuffix = ".tmp";

    private float _dirtyAge;

    /// <summary>Создаёт стор для указанного файла (загрузка выполняется вызовом <see cref="Load"/>).</summary>
    /// <param name="filePath">Полный путь к JSON-файлу профиля пилота.</param>
    /// <exception cref="ArgumentException">Если путь пуст или состоит из пробелов.</exception>
    public PilotProfileFileStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
        Current = PilotPresetCatalog.Create(PilotPresetId.Pilot);
    }

    /// <summary>Полный путь к файлу профиля.</summary>
    public string FilePath { get; }

    /// <summary>Текущая внешность пилота (живой объект; изменяется через <see cref="Replace"/>).</summary>
    public PilotAppearance Current { get; private set; }

    /// <summary>
    /// Коллекция найденных секретных предметов и надетый набор. Читается из аддитивного поля
    /// <c>secretCosmetics</c> того же файла профиля и меняется через <see cref="ReplaceSecrets"/>,
    /// <see cref="AcquireSecret"/> и <see cref="SetSecretWorn"/>.
    /// </summary>
    public SecretCosmeticsState Secrets { get; private set; } = new();

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public bool Dirty { get; private set; }

    /// <summary>Сколько раз профиль успешно записывался в файл.</summary>
    public int SavedCount { get; private set; }

    /// <summary>
    /// Загружает профиль с диска; при отсутствии, повреждении или ошибке чтения использует
    /// пресет «Пилот». Исключения наружу не выбрасываются.
    /// </summary>
    public void Load()
    {
        PilotAppearance appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        SecretCosmeticsState secrets = new();
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (PilotAppearance.TryFromJson(json, out PilotAppearance parsed))
                {
                    appearance = parsed;
                }
                else
                {
                    Log.Warning(LogCategory, $"Файл профиля пилота повреждён, используется пресет «Пилот»: {FilePath}");
                }

                // Блок находок аддитивен: его отсутствие/порча не мешает читать внешность.
                secrets = SecretCosmeticsState.FromProfileJson(json);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось прочитать профиль пилота ({ex.Message}); используется пресет «Пилот».");
            appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
            secrets = new SecretCosmeticsState();
        }

        Current = appearance;
        Secrets = secrets;
        Loaded = true;
        Dirty = false;
        _dirtyAge = 0f;
    }

    /// <summary>
    /// Заменяет текущую внешность нормализованной копией и помечает профиль изменённым.
    /// </summary>
    /// <param name="appearance">Новая внешность.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public void Replace(PilotAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        var copy = appearance.Clone();
        copy.Normalize();
        Current = copy;
        Loaded = true;
        MarkDirty();
    }

    /// <summary>Сбрасывает профиль к пресету «Пилот» и помечает его изменённым.</summary>
    public void ResetToDefault()
        => Replace(PilotPresetCatalog.Create(PilotPresetId.Pilot));

    /// <summary>
    /// Заменяет коллекцию находок нормализованной копией (внешность не меняется) и помечает
    /// профиль изменённым.
    /// </summary>
    /// <param name="secrets">Новое состояние находок.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="secrets"/> равен <see langword="null"/>.</exception>
    public void ReplaceSecrets(SecretCosmeticsState secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        var copy = secrets.Clone();
        copy.Normalize();
        Secrets = copy;
        Loaded = true;
        MarkDirty();
    }

    /// <summary>
    /// Пытается выдать найденный в мире секретный предмет. Дубликат превращается в осколки.
    /// </summary>
    /// <param name="key">Ключ предмета из <see cref="SecretCosmeticsCatalog"/>.</param>
    /// <returns>Результат выдачи; неизвестный ключ состояние не меняет.</returns>
    public SecretAcquireResult AcquireSecret(string? key)
    {
        SecretAcquireResult result = Secrets.TryAcquire(key);
        if (result != SecretAcquireResult.Unknown)
        {
            MarkDirty();
        }

        return result;
    }

    /// <summary>Надевает (или снимает пустым ключом) найденный секретный предмет слота.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <param name="key">Ключ предмета либо пустая строка для снятия.</param>
    /// <returns><see langword="true"/>, если состояние слота изменилось.</returns>
    public bool SetSecretWorn(SecretCosmeticSlot slot, string? key)
    {
        if (!Secrets.SetWorn(slot, key))
        {
            return false;
        }

        MarkDirty();
        return true;
    }

    /// <summary>Снимает секретный предмет слота.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns><see langword="true"/>, если что-то было снято.</returns>
    public bool UnwearSecret(SecretCosmeticSlot slot)
    {
        if (!Secrets.Unwear(slot))
        {
            return false;
        }

        MarkDirty();
        return true;
    }

    /// <summary>Помечает профиль изменённым: сохранение произойдёт после дебаунса или по <see cref="SaveNowIfDirty"/>.</summary>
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

    /// <summary>Сохраняет профиль немедленно, если есть изменения.</summary>
    public void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>
    /// Записывает профиль в файл атомарно (через временный файл). При ошибке не бросает исключение.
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

            File.WriteAllText(tempPath, PlayerProfileJson.Compose(Current.ToJson(), Secrets.ToJson()));
            File.Move(tempPath, FilePath, overwrite: true);
            Dirty = false;
            _dirtyAge = 0f;
            SavedCount++;
            Log.Info(LogCategory, $"Профиль пилота сохранён: {FilePath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить профиль пилота ({ex.Message}).");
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
