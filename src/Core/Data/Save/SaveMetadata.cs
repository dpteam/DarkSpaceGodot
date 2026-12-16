using System;

namespace DarkSpace.Core.Data.Save;

/// <summary>
/// Метаданные сохранения (заголовок, читаемый без полной загрузки).
/// </summary>
/// <remarks>
/// Поля после <see cref="PlayTimeSeconds"/> добавлены аддитивно для слотов: старые файлы
/// читаются как есть, отсутствующие значения остаются значениями по умолчанию. Схема
/// <see cref="SaveGame"/> при этом не менялась (<see cref="SaveGame.CurrentVersion"/> = 2).
/// </remarks>
public sealed class SaveMetadata
{
    /// <summary>Имя игрока.</summary>
    public string PlayerName { get; set; } = "Пилот без имени";

    /// <summary>Дата и время создания сохранения (UTC).</summary>
    public DateTimeOffset SavedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Индекс текущей галактики (0–255).</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс текущей звёздной системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс текущей планеты (-1, если корабль не на поверхности).</summary>
    public int PlanetIndex { get; set; } = -1;

    /// <summary>Игровое время в секундах (для статистики и событий).</summary>
    public double PlayTimeSeconds { get; set; }

    /// <summary>Название звёздной системы на момент записи.</summary>
    public string SystemName { get; set; } = string.Empty;

    /// <summary>Название планеты под кораблём (пусто, если корабль в космосе).</summary>
    public string PlanetName { get; set; } = string.Empty;

    /// <summary>Название станции (пусто, если станции нет).</summary>
    public string StationName { get; set; } = string.Empty;

    /// <summary>Кредиты пилота на момент записи.</summary>
    public double Credits { get; set; }

    /// <summary>Номер смены (1..N; 0 — смена ещё не начиналась).</summary>
    public int ShiftNumber { get; set; }

    /// <summary>Версия схемы канонизации снимка (например, <c>darkspace-snapshot-v9</c>).</summary>
    public string SnapshotFormat { get; set; } = string.Empty;

    /// <summary>SHA-256 снимка мира на момент записи (пусто, если снимка не было).</summary>
    public string SnapshotDigest { get; set; } = string.Empty;

    /// <summary>Почему сделана запись: «стыковка», «F5», «ручное сохранение».</summary>
    public string Reason { get; set; } = string.Empty;
}