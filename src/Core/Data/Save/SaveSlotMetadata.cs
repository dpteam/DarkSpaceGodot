using System;
using System.Globalization;
using DarkSpace.Core.CharacterCreation;

namespace DarkSpace.Core.Data.Save;

/// <summary>
/// Заголовок слота для списка сохранений: читается из самого файла сохранения, без запуска мира.
/// </summary>
/// <remarks>
/// Записи создаются <see cref="From"/> при чтении слота и <see cref="Missing"/> для пустого файла.
/// Отдельного файла-сайдкара нет: единственный источник истины — само сохранение, поэтому
/// метаданные не могут «разъехаться» с содержимым.
/// </remarks>
/// <param name="Slot">Слот, которому принадлежит файл.</param>
/// <param name="SavedAtUtc">Время записи (UTC) из <see cref="SaveMetadata.SavedAtUtc"/>.</param>
/// <param name="PlayTimeSeconds">Игровое время в секундах.</param>
/// <param name="GalaxyIndex">Индекс галактики.</param>
/// <param name="SystemIndex">Индекс звёздной системы.</param>
/// <param name="SystemName">Название системы (может быть пустым).</param>
/// <param name="PlanetIndex">Индекс планеты или -1, если корабль не на поверхности.</param>
/// <param name="PlanetName">Название планеты (может быть пустым).</param>
/// <param name="StationName">Название станции (может быть пустым).</param>
/// <param name="Credits">Кредиты пилота на момент записи.</param>
/// <param name="ShiftNumber">Номер смены (1..N, 0 — смена не начиналась).</param>
/// <param name="SchemaVersion">Версия схемы <see cref="SaveGame"/>.</param>
/// <param name="SnapshotFormat">Версия формата снимка (например, <c>darkspace-snapshot-v9</c>).</param>
/// <param name="SnapshotDigest">SHA-256 снимка на момент записи (может быть пустым).</param>
/// <param name="Reason">Почему сделана запись («стыковка», «F5», «ручное сохранение»).</param>
/// <param name="Exists">Файл слота существует.</param>
/// <param name="Corrupted">Файл существует, но не читается/не проходит миграцию.</param>
/// <param name="Error">Причина повреждения для панели слотов.</param>
public sealed record SaveSlotMetadata(
    SaveSlotId Slot,
    DateTimeOffset SavedAtUtc,
    double PlayTimeSeconds,
    int GalaxyIndex,
    int SystemIndex,
    string SystemName,
    int PlanetIndex,
    string PlanetName,
    string StationName,
    double Credits,
    int ShiftNumber,
    int SchemaVersion,
    string SnapshotFormat,
    string SnapshotDigest,
    string Reason,
    bool Exists,
    bool Corrupted,
    string? Error)
{
    /// <summary>
    /// Верхняя граница правдоподобного игрового времени, с (100 000 часов). Всё, что больше,
    /// считается битыми метаданными: <see cref="TimeSpan.FromSeconds"/> иначе переполняется.
    /// </summary>
    public const double MaxPlayTimeSeconds = 360_000_000.0;

    /// <summary>Короткое имя слота («СЛОТ 2», «АВТО 4», «БЫСТРЫЙ (F5)»).</summary>
    public string DisplayName => Slot.DisplayName;

    /// <summary>
    /// Слот записан в креативе/песочнице (<c>SaveGame.StartSetup</c> с включённой песочницей).
    /// Старые сейвы без блока старта и обычные игры дают <see langword="false"/>.
    /// </summary>
    public bool Sandbox { get; init; }

    /// <summary>Короткая подпись режима слота для панели сохранений.</summary>
    public string ModeLabel => Sandbox ? "креатив" : "обычный";

    /// <summary>Можно ли загружать слот (файл есть, не повреждён, есть путь).</summary>
    public bool CanLoad => Exists && !Corrupted;

    /// <summary>Пустой (незаписанный) слот.</summary>
    /// <param name="slot">Слот.</param>
    /// <returns>Метаданные без файла.</returns>
    public static SaveSlotMetadata Missing(SaveSlotId slot) => new(
        slot,
        DateTimeOffset.MinValue,
        0.0,
        0,
        0,
        string.Empty,
        -1,
        string.Empty,
        string.Empty,
        0.0,
        0,
        SaveGame.CurrentVersion,
        string.Empty,
        string.Empty,
        string.Empty,
        Exists: false,
        Corrupted: false,
        Error: null);

    /// <summary>Повреждённый слот (файл есть, но чтение/миграция не удались).</summary>
    /// <param name="slot">Слот.</param>
    /// <param name="error">Причина.</param>
    /// <returns>Метаданные с флагом <see cref="Corrupted"/>.</returns>
    public static SaveSlotMetadata Broken(SaveSlotId slot, string? error) => Missing(slot) with
    {
        Exists = true,
        Corrupted = true,
        Error = string.IsNullOrWhiteSpace(error) ? "Сохранение повреждено." : error,
    };

    /// <summary>Строит метаданные из загруженного сохранения.</summary>
    /// <param name="slot">Слот.</param>
    /// <param name="save">Сохранение.</param>
    /// <exception cref="ArgumentNullException">Сохранение равно <see langword="null"/>.</exception>
    public static SaveSlotMetadata From(SaveSlotId slot, SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(save);

        SaveMetadata meta = save.Metadata ?? new SaveMetadata();
        return new SaveSlotMetadata(
            slot,
            meta.SavedAtUtc,
            NormalizePlayTime(meta.PlayTimeSeconds),
            meta.GalaxyIndex,
            meta.SystemIndex,
            meta.SystemName ?? string.Empty,
            meta.PlanetIndex,
            meta.PlanetName ?? string.Empty,
            meta.StationName ?? string.Empty,
            double.IsFinite(meta.Credits) ? meta.Credits : save.Player.Credits,
            meta.ShiftNumber,
            save.Version,
            string.IsNullOrWhiteSpace(meta.SnapshotFormat) ? string.Empty : meta.SnapshotFormat,
            string.IsNullOrWhiteSpace(meta.SnapshotDigest) ? string.Empty : meta.SnapshotDigest,
            meta.Reason ?? string.Empty,
            Exists: true,
            Corrupted: false,
            Error: null)
        {
            // Режим читается из блока старта, а не из метаданных: единственный источник истины — сейв.
            Sandbox = StartSetupPersistence.IsSandbox(save.StartSetup),
        };
    }

    /// <summary>Игровое время в формате «чч:мм:сс».</summary>
    /// <remarks>
    /// Значение санитизируется повторно: метаданные могут прийти и не из <see cref="From"/>
    /// (например, из теста или старого кода), а NaN/∞/огромное время роняет
    /// <see cref="TimeSpan.FromSeconds"/> прямо во время отрисовки панели слотов.
    /// </remarks>
    public string PlayTimeLabel()
    {
        TimeSpan span = TimeSpan.FromSeconds(NormalizePlayTime(PlayTimeSeconds));
        int hours = (int)span.TotalHours;
        return string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{span.Minutes:00}:{span.Seconds:00}");
    }

    /// <summary>Приводит игровое время к правдоподобному неотрицательному значению.</summary>
    private static double NormalizePlayTime(double seconds)
        => double.IsFinite(seconds) ? Math.Clamp(seconds, 0.0, MaxPlayTimeSeconds) : 0.0;

    /// <summary>Короткий отпечаток снимка (8 символов) или пустая строка.</summary>
    public string ShortDigest => SnapshotDigest.Length <= 8 ? SnapshotDigest : SnapshotDigest[..8];
}