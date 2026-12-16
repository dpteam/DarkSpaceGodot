using System;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Неизменяемое описание типа события в небе планеты: где бывает, как часто, как долго,
/// на какой высоте, чем грозит и какие строки получают сканер и журнал.
/// </summary>
/// <remarks>
/// Описания создаются только каталогом <see cref="SkyEventCatalog"/> и проверяются методом
/// <see cref="Validate"/>. Все числовые поля — подсказки для представления: они не влияют на
/// симуляцию и снимок мира.
/// </remarks>
public sealed record SkyEventDefinition
{
    /// <summary>Минимальная длительность события, секунды.</summary>
    public const double MinDurationSeconds = 3.0;

    /// <summary>Максимальная длительность события, секунды (слот планировщика — 110 с).</summary>
    public const double MaxDurationSeconds = 110.0;

    /// <summary>Минимальная высота над горизонтом, градусы.</summary>
    public const double MinAltitudeLimitDeg = 0.0;

    /// <summary>Максимальная высота над горизонтом, градусы.</summary>
    public const double MaxAltitudeLimitDeg = 90.0;

    /// <summary>Максимальная угловая скорость (для быстрых явлений), градусы в секунду.</summary>
    public const double MaxAngularSpeedDegPerSec = 90.0;

    /// <summary>Стабильный машиночитаемый идентификатор типа (например, <c>meteor-shower</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Тип события.</summary>
    public required SkyEventKind Kind { get; init; }

    /// <summary>Название на русском для HUD/журнала.</summary>
    public required string Title { get; init; }

    /// <summary>Категория (метеоры, рукотворное, атмосфера, небесная механика, обломки).</summary>
    public required SkyEventCategory Category { get; init; }

    /// <summary>Редкость (цвет в журнале и подсказка ценности).</summary>
    public required SkyEventRarity Rarity { get; init; }

    /// <summary>Базовый вес в детерминированном выборе, 1..100.</summary>
    public required int Weight { get; init; }

    /// <summary>Разрешённые типы планет (маска).</summary>
    public SkyBiomeMask Biomes { get; init; } = SkyBiomeMask.All;

    /// <summary>Где событие наблюдается (поверхность/орбита).</summary>
    public SkyEventSite Sites { get; init; } = SkyEventSite.All;

    /// <summary>Только ночью (сияние видно лишь в темноте).</summary>
    public bool RequiresNight { get; init; }

    /// <summary>Нужна атмосфера (болид, бури, капсула с торможением, обломки).</summary>
    public bool RequiresAtmosphere { get; init; }

    /// <summary>Нужна жидкость на поверхности (прилив).</summary>
    public bool RequiresSurfaceLiquid { get; init; }

    /// <summary>Нужна станция в системе (станция над горизонтом).</summary>
    public bool RequiresStation { get; init; }

    /// <summary>Нужен пояс астероидов в системе (пролетающий астероид).</summary>
    public bool RequiresAsteroidBelt { get; init; }

    /// <summary>Минимальная длительность окна события, секунды.</summary>
    public required double MinDuration { get; init; }

    /// <summary>Максимальная длительность окна события, секунды.</summary>
    public required double MaxDuration { get; init; }

    /// <summary>Минимальная высота над горизонтом, градусы.</summary>
    public required double MinAltitudeDeg { get; init; }

    /// <summary>Максимальная высота над горизонтом, градусы.</summary>
    public required double MaxAltitudeDeg { get; init; }

    /// <summary>Базовая яркость 0..1 (вспышки — к 1, бури — к 0).</summary>
    public float Brightness { get; init; } = 0.6f;

    /// <summary>Угловая скорость перемещения по небу, градусы в секунду (0 — неподвижное).</summary>
    public double AngularSpeedDegPerSec { get; init; }

    /// <summary>Характерный угловой размер, градусы (подсказка для представления).</summary>
    public double AngularSizeDeg { get; init; } = 1.0;

    /// <summary>Тип последствий.</summary>
    public required SkyConsequenceKind Consequence { get; init; }

    /// <summary>Уровень опасности 0..3 (0 — безопасно).</summary>
    public int DangerLevel { get; init; }

    /// <summary>Короткий код для сканера/HUD (например, <c>МЕТ</c>).</summary>
    public required string ScannerCode { get; init; }

    /// <summary>Строка сканера: что видит пилот.</summary>
    public required string ScannerLine { get; init; }

    /// <summary>Строка журнала наблюдений.</summary>
    public required string JournalText { get; init; }

    /// <summary>Подсказка, что делать (или чего не делать).</summary>
    public required string HintText { get; init; }

    /// <summary>Роль корабля для рукотворных событий (иначе <see langword="null"/>).</summary>
    public SkyEventShipRole? ShipRole { get; init; }

    /// <summary>Проверяет инварианты описания; бросает исключение при нарушении.</summary>
    /// <exception cref="ArgumentException">Если обязательные строки пусты или некорректны числовые поля.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если вес/длительность/высота/проценты вне диапазона.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > 64)
        {
            throw new ArgumentException("Идентификатор типа события не может быть пустым или длиннее 64 символов.", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(ScannerCode))
        {
            throw new ArgumentException("Название и код сканера события обязательны.", nameof(Title));
        }

        if (string.IsNullOrWhiteSpace(ScannerLine)
            || string.IsNullOrWhiteSpace(JournalText)
            || string.IsNullOrWhiteSpace(HintText))
        {
            throw new ArgumentException("Тексты сканера, журнала и подсказки обязательны.", nameof(ScannerLine));
        }

        if (Weight is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(Weight), Weight, "Вес события должен быть в диапазоне 1..100.");
        }

        if (Biomes == SkyBiomeMask.None || Sites == SkyEventSite.None)
        {
            throw new ArgumentException("Событие должно иметь хотя бы одно место и тип планеты.", nameof(Biomes));
        }

        if (MinDuration < MinDurationSeconds || MaxDuration > MaxDurationSeconds || MaxDuration < MinDuration)
        {
            throw new ArgumentOutOfRangeException(nameof(MinDuration), MinDuration, "Недопустимая длительность окна события.");
        }

        if (MinAltitudeDeg < MinAltitudeLimitDeg
            || MaxAltitudeDeg > MaxAltitudeLimitDeg
            || MaxAltitudeDeg < MinAltitudeDeg)
        {
            throw new ArgumentOutOfRangeException(nameof(MinAltitudeDeg), MinAltitudeDeg, "Недопустимая высота над горизонтом.");
        }

        if (!double.IsFinite(AngularSpeedDegPerSec)
            || AngularSpeedDegPerSec < 0.0
            || AngularSpeedDegPerSec > MaxAngularSpeedDegPerSec)
        {
            throw new ArgumentOutOfRangeException(
                nameof(AngularSpeedDegPerSec),
                AngularSpeedDegPerSec,
                "Недопустимая угловая скорость события.");
        }

        if (!double.IsFinite(AngularSizeDeg) || AngularSizeDeg <= 0.0 || AngularSizeDeg > 90.0)
        {
            throw new ArgumentOutOfRangeException(nameof(AngularSizeDeg), AngularSizeDeg, "Недопустимый угловой размер.");
        }

        if (!float.IsFinite(Brightness) || Brightness <= 0.0f || Brightness > 1.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(Brightness), Brightness, "Яркость должна быть в диапазоне (0..1].");
        }

        if (DangerLevel is < 0 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Уровень опасности должен быть 0..3.");
        }

        if (RequiresNight && Category != SkyEventCategory.Atmospheric)
        {
            throw new ArgumentException("Ночная видимость ожидается только у атмосферных явлений.", nameof(RequiresNight));
        }

        bool artificial = Kind is SkyEventKind.ShipTrade or SkyEventKind.ShipPatrol or SkyEventKind.ShipPirate
            or SkyEventKind.ShipCult;
        if (artificial != ShipRole.HasValue)
        {
            throw new ArgumentException("Роль корабля задаётся ровно у корабельных событий.", nameof(ShipRole));
        }
    }
}