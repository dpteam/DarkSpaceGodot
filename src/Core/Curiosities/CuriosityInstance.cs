using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Curiosities;

/// <summary>
/// Детерминированный экземпляр диковинки космоса, порождённый генератором.
/// </summary>
/// <remarks>
/// Экземпляр неизменяем и полностью выводим из семи параметров генерации и каталога.
/// Для космических объектов содержит кеплерову орбиту вокруг звезды и умеет считать позицию
/// и скорость в любой момент времени; для аномальной планеты привязан к телу-хозяину
/// (<see cref="HostBodyIndex"/>) и не имеет собственной орбиты вокруг звезды.
/// </remarks>
public sealed record CuriosityInstance
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра (уникален в пределах мира).</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра, из которого получены имя, радиус, орбита и тексты.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор типа из <see cref="CuriosityCatalog"/>.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Категория диковинки.</summary>
    public CuriosityKind Kind { get; init; }

    /// <summary>Редкость диковинки.</summary>
    public CuriosityRarity Rarity { get; init; }

    /// <summary>Уровень опасности.</summary>
    public CuriosityDanger Danger { get; init; }

    /// <summary>Привязка в системе: орбита вокруг звезды или тело-хозяин.</summary>
    public CuriosityAnchor Anchor { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы внутри галактики.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс планеты-хозяина для <see cref="CuriosityAnchor.PlanetBody"/>; −1 для орбитальных объектов.</summary>
    public int HostBodyIndex { get; init; } = -1;

    /// <summary>Базовый тип планеты-хозяина для аномальной планеты; <see langword="null"/> для космических объектов.</summary>
    public PlanetType? BasePlanetType { get; init; }

    /// <summary>Код модификатора аномальной планеты (пустая строка для космических объектов).</summary>
    public string ModifierCode { get; init; } = string.Empty;

    /// <summary>Процедурное имя экземпляра.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Краткое лорное описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Радиус объекта/зоны влияния в AU (для планеты — радиус планеты по её типу).</summary>
    public double RadiusAu { get; init; }

    /// <summary>Тип награды/эффекта при сканировании.</summary>
    public CuriosityRewardKind RewardKind { get; init; }

    /// <summary>Текст награды/эффекта при сканировании.</summary>
    public string RewardText { get; init; } = string.Empty;

    /// <summary>Кеплерова орбита вокруг звезды для <see cref="CuriosityAnchor.StarOrbit"/>; иначе <see langword="null"/>.</summary>
    public OrbitData? Orbit { get; init; }

    /// <summary>Есть ли у диковинки собственная кеплерова орбита вокруг звезды.</summary>
    public bool HasStarOrbit => Anchor == CuriosityAnchor.StarOrbit && Orbit is not null;

    /// <summary>
    /// Возвращает позицию диковинки на орбите вокруг звезды в момент времени <paramref name="timeSeconds"/>.
    /// </summary>
    /// <param name="timeSeconds">Время от начала отсчёта, игровые секунды.</param>
    /// <returns>Позиция в инерциальной системе, AU.</returns>
    /// <exception cref="InvalidOperationException">Если диковинка привязана к телу-хозяину и не имеет звёздной орбиты.</exception>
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
    /// Возвращает скорость диковинки на орбите вокруг звезды в момент времени <paramref name="timeSeconds"/>.
    /// </summary>
    /// <param name="timeSeconds">Время от начала отсчёта, игровые секунды.</param>
    /// <returns>Скорость в инерциальной системе, AU/с.</returns>
    /// <exception cref="InvalidOperationException">Если у диковинки нет звёздной орбиты.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D VelocityAt(double timeSeconds)
    {
        if (!HasStarOrbit || Orbit is null)
        {
            throw new InvalidOperationException(
                "Диковинка привязана к телу-хозяину и не имеет собственной орбитальной скорости.");
        }

        return OrbitalMechanics.VelocityAt(Orbit, timeSeconds);
    }

    /// <summary>
    /// Возвращает позицию диковинки с учётом позиции тела-хозяина.
    /// Для орбитального объекта возвращает результат <see cref="PositionAt(double)"/>,
    /// для аномальной планеты — позицию тела-хозяина.
    /// </summary>
    /// <param name="timeSeconds">Время от начала отсчёта, игровые секунды.</param>
    /// <param name="hostBodyPosition">Текущая позиция планеты-хозяина в AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D PositionAt(double timeSeconds, Vector3D hostBodyPosition)
    {
        RequireFiniteTime(timeSeconds);
        return HasStarOrbit ? PositionAt(timeSeconds) : hostBodyPosition;
    }

    /// <summary>Расстояние от точки до диковинки на звёздной орбите в заданный момент времени.</summary>
    /// <param name="position">Точка наблюдения (позиция корабля), AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <exception cref="InvalidOperationException">Если у диковинки нет звёздной орбиты.</exception>
    public double DistanceTo(Vector3D position, double timeSeconds)
        => (PositionAt(timeSeconds) - position).Length;

    /// <summary>Расстояние от точки до диковинки с учётом позиции тела-хозяина.</summary>
    /// <param name="position">Точка наблюдения (позиция корабля), AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <param name="hostBodyPosition">Текущая позиция планеты-хозяина в AU.</param>
    public double DistanceTo(Vector3D position, double timeSeconds, Vector3D hostBodyPosition)
        => (PositionAt(timeSeconds, hostBodyPosition) - position).Length;

    /// <summary>Проверяет, попадает ли диковинка в сферу сканера радиуса <paramref name="scannerRadiusAu"/>.</summary>
    /// <param name="position">Позиция сканера/корабля, AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <param name="scannerRadiusAu">Радиус действия сканера, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканера не положителен или не конечен.</exception>
    public bool IsWithinScannerRadius(Vector3D position, double timeSeconds, double scannerRadiusAu)
    {
        RequireScannerRadius(scannerRadiusAu);
        return DistanceTo(position, timeSeconds) <= scannerRadiusAu;
    }

    /// <summary>Проверяет попадание в сферу сканера с учётом позиции тела-хозяина.</summary>
    /// <param name="position">Позиция сканера/корабля, AU.</param>
    /// <param name="timeSeconds">Время, игровые секунды.</param>
    /// <param name="scannerRadiusAu">Радиус действия сканера, AU (положительный и конечный).</param>
    /// <param name="hostBodyPosition">Текущая позиция планеты-хозяина в AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканера не положителен или не конечен.</exception>
    public bool IsWithinScannerRadius(
        Vector3D position,
        double timeSeconds,
        double scannerRadiusAu,
        Vector3D hostBodyPosition)
    {
        RequireScannerRadius(scannerRadiusAu);
        return DistanceTo(position, timeSeconds, hostBodyPosition) <= scannerRadiusAu;
    }

    /// <summary>Создаёт неизменяемый снимок экземпляра для UI/сейва/сети.</summary>
    /// <param name="discovered">Отмечена ли диковинка как открытая.</param>
    public CuriositySnapshot ToSnapshot(bool discovered = false)
    {
        return new CuriositySnapshot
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
            Discovered = discovered,
        };
    }

    private static void RequireFiniteTime(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }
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
