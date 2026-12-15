using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Curiosities;

/// <summary>
/// Неизменяемый снимок диковинки космоса для отображения, сети и будущего сейва.
/// </summary>
/// <remarks>
/// Содержит те же данные, что и <see cref="CuriosityInstance"/>, плюс флаг <see cref="Discovered"/>.
/// Позиция вычисляется по тем же правилам (Кеплер для звёздной орбиты, тело-хозяин для планеты),
/// поэтому снимок не хранит производные координаты.
/// </remarks>
public sealed record CuriositySnapshot
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор типа из каталога.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Категория диковинки.</summary>
    public CuriosityKind Kind { get; init; }

    /// <summary>Редкость.</summary>
    public CuriosityRarity Rarity { get; init; }

    /// <summary>Уровень опасности.</summary>
    public CuriosityDanger Danger { get; init; }

    /// <summary>Привязка в системе.</summary>
    public CuriosityAnchor Anchor { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс планеты-хозяина; −1 для орбитальных объектов.</summary>
    public int HostBodyIndex { get; init; } = -1;

    /// <summary>Базовый тип планеты-хозяина для аномальной планеты.</summary>
    public PlanetType? BasePlanetType { get; init; }

    /// <summary>Код модификатора аномальной планеты.</summary>
    public string ModifierCode { get; init; } = string.Empty;

    /// <summary>Имя экземпляра.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Лорное описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Радиус объекта/зоны влияния, AU.</summary>
    public double RadiusAu { get; init; }

    /// <summary>Тип награды при сканировании.</summary>
    public CuriosityRewardKind RewardKind { get; init; }

    /// <summary>Текст награды при сканировании.</summary>
    public string RewardText { get; init; } = string.Empty;

    /// <summary>Кеплерова орбита вокруг звезды (для орбитальных объектов).</summary>
    public OrbitData? Orbit { get; init; }

    /// <summary>Признак того, что диковинка уже открыта/просканирована.</summary>
    public bool Discovered { get; init; }

    /// <summary>Есть ли у снимка собственная звёздная орбита.</summary>
    public bool HasStarOrbit => Anchor == CuriosityAnchor.StarOrbit && Orbit is not null;

    /// <summary>
    /// Возвращает позицию диковинки на звёздной орбите в заданный момент времени.
    /// </summary>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <exception cref="InvalidOperationException">Если диковинка привязана к телу-хозяину.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D PositionAt(double timeSeconds)
    {
        if (!HasStarOrbit || Orbit is null)
        {
            throw new InvalidOperationException(
                "Диковинка привязана к телу-хозяину; используйте PositionAt(timeSeconds, hostBodyPosition).");
        }

        return OrbitalMechanics.PositionAt(Orbit, timeSeconds);
    }

    /// <summary>
    /// Возвращает позицию диковинки с учётом позиции тела-хозяина.
    /// </summary>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <param name="hostBodyPosition">Текущая позиция планеты-хозяина в AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D PositionAt(double timeSeconds, Vector3D hostBodyPosition)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        return HasStarOrbit ? PositionAt(timeSeconds) : hostBodyPosition;
    }

    /// <summary>Расстояние от точки до диковинки на звёздной орбите.</summary>
    /// <param name="position">Точка наблюдения, AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    public double DistanceTo(Vector3D position, double timeSeconds)
        => (PositionAt(timeSeconds) - position).Length;

    /// <summary>Расстояние от точки до диковинки с учётом позиции тела-хозяина.</summary>
    /// <param name="position">Точка наблюдения, AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <param name="hostBodyPosition">Текущая позиция планеты-хозяина в AU.</param>
    public double DistanceTo(Vector3D position, double timeSeconds, Vector3D hostBodyPosition)
        => (PositionAt(timeSeconds, hostBodyPosition) - position).Length;

    /// <summary>Проверяет попадание диковинки в сферу сканера заданного радиуса.</summary>
    /// <param name="position">Позиция сканера, AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <param name="scannerRadiusAu">Радиус сканера, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканера некорректен.</exception>
    public bool IsWithinScannerRadius(Vector3D position, double timeSeconds, double scannerRadiusAu)
    {
        RequireScannerRadius(scannerRadiusAu);
        return DistanceTo(position, timeSeconds) <= scannerRadiusAu;
    }

    /// <summary>Проверяет попадание в сферу сканера с учётом позиции тела-хозяина.</summary>
    /// <param name="position">Позиция сканера, AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <param name="scannerRadiusAu">Радиус сканера, AU (положительный и конечный).</param>
    /// <param name="hostBodyPosition">Текущая позиция планеты-хозяина в AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканера некорректен.</exception>
    public bool IsWithinScannerRadius(
        Vector3D position,
        double timeSeconds,
        double scannerRadiusAu,
        Vector3D hostBodyPosition)
    {
        RequireScannerRadius(scannerRadiusAu);
        return DistanceTo(position, timeSeconds, hostBodyPosition) <= scannerRadiusAu;
    }

    /// <summary>Восстанавливает экземпляр из снимка (без изменения данных).</summary>
    public CuriosityInstance ToInstance()
    {
        return new CuriosityInstance
        {
            Id = Id,
            Seed = Seed,
            TypeId = TypeId,
            Kind = Kind,
            Rarity = Rarity,
            Danger = Danger,
            Anchor = Anchor,
            GalaxyIndex = GalaxyIndex,
            SystemIndex = SystemIndex,
            HostBodyIndex = HostBodyIndex,
            BasePlanetType = BasePlanetType,
            ModifierCode = ModifierCode,
            Name = Name,
            Description = Description,
            RadiusAu = RadiusAu,
            RewardKind = RewardKind,
            RewardText = RewardText,
            Orbit = Orbit,
        };
    }

    private static void RequireScannerRadius(double scannerRadiusAu)
    {
        if (!double.IsFinite(scannerRadiusAu) || scannerRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(scannerRadiusAu),
                scannerRadiusAu,
                "Радиус сканера должен быть положительным и конечным.");
        }
    }
}
