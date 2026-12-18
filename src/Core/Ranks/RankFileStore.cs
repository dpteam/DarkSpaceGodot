using System;
using System.IO;
using DarkSpace.Core.Sandbox;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Ranks;

/// <summary>
/// Файловое хранилище прогресса знаков отличия: JSON <c>ranks.json</c>, отложенная запись
/// и устойчивость к повреждённым данным.
/// </summary>
/// <remarks>
/// <para>
/// Хранилище не знает про движок: путь приходит от UI-границы (там <c>user://ranks.json</c>
/// разворачивается через <c>ProjectSettings.GlobalizePath</c>). Формат — <see cref="RankSaveState"/>
/// (camelCase, <c>schemaVersion = 1</c>), поэтому состояние совместимо с
/// <see cref="RankService.ToJson"/> и переносимо между версиями каталога.
/// </para>
/// <para>
/// Запись атомарна: сначала <c>.tmp</c>, затем <see cref="File.Move(string, string, bool)"/>.
/// Повреждённый файл не ломает игру: сервис создаётся пустым, а счётчик
/// <see cref="CorruptedLoadCount"/> растёт для диагностики. Постоянного автосохранения нет:
/// <see cref="Tick"/> вызывает UI, а повышения степеней записываются сразу.
/// </para>
/// <para>
/// Изоляция песочницы проверяется при загрузке: песочный сейв не подхватится обычной игрой и
/// наоборот (<see cref="RankService.TryFromJson(string?, out RankService?, SandboxConfig?)"/>).
/// </para>
/// </remarks>
public sealed class RankFileStore
{
    /// <summary>Задержка отложенной записи по умолчанию, с.</summary>
    public const float DefaultDebounceSeconds = 0.35f;

    private const string LogCategory = "Ranks";
    private const string TempSuffix = ".tmp";

    private readonly ulong _worldSeed;
    private readonly SandboxConfig? _sandbox;
    private float _dirtyAge;

    /// <summary>Создаёт хранилище для файла и мирового сида (загрузка выполняется отдельно).</summary>
    /// <param name="filePath">Путь к JSON-файлу прогресса знаков.</param>
    /// <param name="worldSeed">Мировой сид для пустого состояния (косметика знаков зависит от сида).</param>
    /// <param name="sandbox">Конфигурация песочницы или <see langword="null"/> (обычная игра).</param>
    /// <exception cref="ArgumentException">Если путь пуст или состоит из пробелов.</exception>
    public RankFileStore(string filePath, ulong worldSeed, SandboxConfig? sandbox = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
        _worldSeed = worldSeed;
        _sandbox = sandbox;
        Service = RankService.Create(worldSeed, sandbox);
    }

    /// <summary>Путь к файлу прогресса знаков.</summary>
    public string FilePath { get; }

    /// <summary>Текущий сервис знаков (пустой до <see cref="Load"/>).</summary>
    public RankService Service { get; private set; }

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public bool Loaded { get; private set; }

    /// <summary>Есть ли несохранённые изменения.</summary>
    public bool Dirty { get; private set; }

    /// <summary>Сколько раз файл успешно записывался.</summary>
    public int SavedCount { get; private set; }

    /// <summary>Сколько раз файл оказался повреждённым или несовместимым при загрузке.</summary>
    public int CorruptedLoadCount { get; private set; }

    /// <summary>Мировой сид, использованный для пустого состояния хранилища.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>
    /// Загружает прогресс с диска; при повреждении, несовместимости песочницы или ошибке ввода-вывода
    /// оставляет пустой сервис и увеличивает <see cref="CorruptedLoadCount"/>. Идемпотентна.
    /// </summary>
    public void Load()
    {
        RankService service = RankService.Create(_worldSeed, _sandbox);
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                if (RankService.TryFromJson(json, out RankService? parsed, _sandbox) && parsed is not null)
                {
                    service = parsed;
                }
                else
                {
                    CorruptedLoadCount++;
                    Log.Warning(LogCategory, $"Не удалось прочитать прогресс знаков, начинаем с пустого: {FilePath}");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            CorruptedLoadCount++;
            Log.Warning(LogCategory, $"Не удалось загрузить прогресс знаков ({ex.Message}); начинаем с пустого.");
            service = RankService.Create(_worldSeed, _sandbox);
        }

        Service = service;
        Loaded = true;
        Dirty = false;
        _dirtyAge = 0f;
    }

    /// <summary>Принимает готовый сервис (например, восстановленный из сейва мира) и помечает состояние изменённым.</summary>
    /// <param name="service">Сервис знаков отличия.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="service"/> равен <see langword="null"/>.</exception>
    public void Adopt(RankService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        Service = service;
        Loaded = true;
        MarkDirty();
    }

    /// <summary>Сбрасывает прогресс к пустому состоянию и помечает файл изменённым.</summary>
    public void Reset()
    {
        Service = RankService.Create(_worldSeed, _sandbox);
        Loaded = true;
        MarkDirty();
    }

    /// <summary>Помечает состояние изменённым: запись выполнит <see cref="SaveNowIfDirty"/> по дебаунсу.</summary>
    public void MarkDirty()
    {
        Dirty = true;
        _dirtyAge = 0f;
    }

    /// <summary>Продвигает дебаунс записи; вызывается из <c>_Process</c> UI-границы.</summary>
    /// <param name="delta">Кадровое время, с.</param>
    /// <param name="debounceSeconds">Задержка записи, с.</param>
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

    /// <summary>Сохраняет прогресс, если есть несохранённые изменения.</summary>
    public void SaveNowIfDirty()
    {
        if (Dirty)
        {
            SaveNow();
        }
    }

    /// <summary>Записывает прогресс на диск атомарно (через <c>.tmp</c>).</summary>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    public bool SaveNow()
    {
        try
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = FilePath + TempSuffix;
            string json = Service.ToJson();
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, FilePath, overwrite: true);
            SavedCount++;
            Dirty = false;
            _dirtyAge = 0f;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(LogCategory, $"Не удалось сохранить прогресс знаков ({ex.Message}).");
            return false;
        }
    }
}