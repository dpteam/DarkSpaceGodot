using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Награда за первое исследование редкого объекта.</summary>
/// <param name="Kind">Вид награды.</param>
/// <param name="Amount">Количество.</param>
/// <param name="ItemId">Идентификатор предмета (пустая строка — без предмета).</param>
/// <param name="Badge">Достижение-маркер, если выдаётся.</param>
/// <param name="EndsGame">Завершает ли награда игру событием «конец игры».</param>
public sealed record WonderReward(
    WonderRewardKind Kind,
    int Amount,
    string ItemId,
    DiscoveryBadge Badge,
    bool EndsGame)
{
    /// <summary>Пустая награда.</summary>
    public static WonderReward None => new(WonderRewardKind.None, 0, string.Empty, DiscoveryBadge.None, false);

    /// <summary>Есть ли у награды ненулевой эффект.</summary>
    public bool HasReward => Kind != WonderRewardKind.None && (Amount > 0 || EndsGame);
}

/// <summary>Экземпляр редкого галактического объекта в мире.</summary>
/// <remarks>
/// <para>
/// Положение задаётся кеплеровой орбитой (<see cref="Orbit"/>) либо фиксированной локальной
/// позицией <see cref="LocalPositionAu"/>. Экземпляр неизменяем; позиция и скорость вычисляются
/// чистыми функциями <see cref="OrbitalMechanics"/> от времени.
/// </para>
/// <para>
/// Рантайм-флаги <see cref="Discovered"/>, <see cref="Rewarded"/>, <see cref="IsFirstDiscoverer"/>
/// меняются только через методы <c>With*</c>/<see cref="Discover"/>, что упрощает сейв и сеть.
/// Модуль не интегрирован в <c>WorldSimulation</c> и <c>SimulationSnapshot</c> Phase 0.
/// </para>
/// </remarks>
public sealed record WonderInstance
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор определения из <see cref="WonderCatalog"/>.</summary>
    public string DefinitionId { get; init; } = string.Empty;

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс звёздной системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Фиксированная локальная позиция в AU (если <see cref="Orbit"/> равен <see langword="null"/>).</summary>
    public Vector3D LocalPositionAu { get; init; }

    /// <summary>Кеплерова орбита; <see langword="null"/> для фиксированной позиции.</summary>
    public OrbitData? Orbit { get; init; }

    /// <summary>Постоянный сдвиг времени, игровые секунды.</summary>
    public double TimeOffsetSeconds { get; init; }

    /// <summary>Визуальный радиус объекта, AU.</summary>
    public double VisualRadiusAu { get; init; }

    /// <summary>Период вращения/пульсации, игровые секунды (0 — не вращается).</summary>
    public double RotationPeriodSeconds { get; init; }

    /// <summary>Идентификатор связанного объекта (парная червоточина) или 0.</summary>
    public ulong LinkedWonderId { get; init; }

    /// <summary>Протопланетный диск, если объект его содержит.</summary>
    public ProtoplanetaryDisk? Disk { get; init; }

    /// <summary>Внутренний радиус астероидного пояса, AU (0 — не пояс).</summary>
    public double BeltInnerAu { get; init; }

    /// <summary>Внешний радиус астероидного пояса, AU (0 — не пояс).</summary>
    public double BeltOuterAu { get; init; }

    /// <summary>Длина хвоста кометы, AU (0 — не комета).</summary>
    public double TailLengthAu { get; init; }

    /// <summary>Число тел в поясе (0 — не пояс).</summary>
    public int BodyCount { get; init; }

    /// <summary>Вероятность столкновения за одно пересечение пояса, 0..1.</summary>
    public double CollisionRiskPerCrossing { get; init; }

    /// <summary>Цвет объекта (детерминированный оттенок от сида).</summary>
    public WonderColor Tint { get; init; } = WonderColor.White;

    /// <summary>Обнаружен ли объект.</summary>
    public bool Discovered { get; init; }

    /// <summary>Получена ли награда за первое исследование.</summary>
    public bool Rewarded { get; init; }

    /// <summary>Является ли текущий игрок первооткрывателем.</summary>
    public bool IsFirstDiscoverer { get; init; }

    /// <summary>Достижение-маркер, выданное за открытие.</summary>
    public DiscoveryBadge Badge { get; init; }

    /// <summary>Игровая секунда первого обнаружения (0 — не обнаружен).</summary>
    public double FirstSeenGameSecond { get; init; }

    /// <summary>Определение объекта из каталога.</summary>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public WonderDefinition Definition => WonderCatalog.Get(DefinitionId);

    /// <summary>Вид объекта.</summary>
    public WonderKind Kind => Definition.Kind;

    /// <summary>Есть ли у экземпляра кеплерова орбита.</summary>
    public bool HasOrbit => Orbit is not null;

    /// <summary>Является ли объект концом червоточины.</summary>
    public bool IsWormholeMouth => Kind == WonderKind.Wormhole;

    /// <summary>Есть ли у объекта связанная пара.</summary>
    public bool HasLink => LinkedWonderId != 0UL;

    /// <summary>Можно ли получить награду (объект не награждён и награда не пустая).</summary>
    public bool IsClaimable => !Rewarded && Definition.RewardKind != WonderRewardKind.None;

    /// <summary>Радиус зоны опасности объекта, AU (0 — объект безопасен).</summary>
    public double DangerRadiusAu => Kind switch
    {
        WonderKind.BlackHole => 5.0,
        WonderKind.Wormhole => 1.0,
        WonderKind.ProtoplanetaryDisk => Math.Max(1.0, (Disk?.OuterRadiusAu ?? 1.0) * 2.0),
        WonderKind.GalacticCenter => 2.0,
        WonderKind.Comet => Math.Max(0.01, TailLengthAu),
        WonderKind.AsteroidBelt => Math.Max(0.1, BeltOuterAu - BeltInnerAu),
        WonderKind.Nebula => 20.0,
        _ => 0.5,
    };

    /// <summary>Позиция экземпляра в инерциальной системе в момент времени <paramref name="timeSeconds"/>, AU.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D PositionAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        if (Orbit is not null)
        {
            return OrbitalMechanics.PositionAt(Orbit, timeSeconds);
        }

        return LocalPositionAu;
    }

    /// <summary>Скорость экземпляра в инерциальной системе в момент времени <paramref name="timeSeconds"/>, AU/с.</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public Vector3D VelocityAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        return Orbit is not null ? OrbitalMechanics.VelocityAt(Orbit, timeSeconds) : Vector3D.Zero;
    }

    /// <summary>Расстояние от мировой точки до объекта в заданный момент, AU.</summary>
    /// <param name="worldPositionAu">Мировая позиция, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public double DistanceTo(Vector3D worldPositionAu, double timeSeconds)
        => (PositionAt(timeSeconds) - worldPositionAu).Length;

    /// <summary>Находится ли объект в радиусе сканера и видим ли он на этой дистанции.</summary>
    /// <param name="worldPositionAu">Позиция корабля, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="scannerRadiusAu">Радиус сканера, AU.</param>
    /// <param name="deepScan">Есть ли режим глубокого сканирования.</param>
    public bool IsWithinScannerRadius(Vector3D worldPositionAu, double timeSeconds, double scannerRadiusAu, bool deepScan = false)
    {
        if (!double.IsFinite(scannerRadiusAu) || scannerRadiusAu <= 0.0)
        {
            return false;
        }

        double distance = DistanceTo(worldPositionAu, timeSeconds);
        return Definition.IsObservableAt(distance, scannerRadiusAu, deepScan);
    }

    /// <summary>Уровень опасности объекта на заданной дистанции.</summary>
    /// <param name="distanceAu">Расстояние до объекта, AU.</param>
    public WonderHazardLevel HazardLevelAt(double distanceAu)
    {
        if (Kind == WonderKind.DistantGalaxy)
        {
            return WonderHazardLevel.None;
        }

        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            return WonderHazardLevel.None;
        }

        double danger = DangerRadiusAu;
        if (danger <= 0.0 || distanceAu > danger)
        {
            return WonderHazardLevel.None;
        }

        if (distanceAu > danger * 0.5)
        {
            return WonderHazardLevel.Low;
        }

        return Definition.Hazard;
    }

    /// <summary>Помечает объект обнаруженным; при первом открытии выдаёт маркер «Первооткрыватель».</summary>
    /// <param name="gameSecond">Игровая секунда обнаружения.</param>
    /// <param name="isFirstDiscoverer">Является ли игрок первооткрывателем.</param>
    public WonderInstance Discover(double gameSecond, bool isFirstDiscoverer)
    {
        if (!double.IsFinite(gameSecond) || gameSecond < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(gameSecond), gameSecond, "Игровая секунда должна быть неотрицательной и конечной.");
        }

        DiscoveryBadge badge = Badge;
        if (isFirstDiscoverer)
        {
            badge = Kind == WonderKind.GalacticCenter ? DiscoveryBadge.CoreCartographer : DiscoveryBadge.Pioneer;
        }

        return this with
        {
            Discovered = true,
            IsFirstDiscoverer = IsFirstDiscoverer || isFirstDiscoverer,
            Badge = badge,
            FirstSeenGameSecond = FirstSeenGameSecond > 0.0 ? FirstSeenGameSecond : gameSecond,
        };
    }

    /// <summary>Помечает объект как награждённый.</summary>
    public WonderInstance WithRewarded() => this with { Rewarded = true };

    /// <summary>Возвращает награду за первое исследование (пустую, если объект уже награждён).</summary>
    public WonderReward ClaimReward()
    {
        WonderDefinition definition = Definition;
        if (Rewarded || definition.RewardKind == WonderRewardKind.None)
        {
            return WonderReward.None;
        }

        int min = Math.Max(0, Math.Min(definition.RewardMin, definition.RewardMax));
        int max = Math.Max(min, Math.Max(definition.RewardMin, definition.RewardMax));
        int amount = max == min ? min : min + (int)(Seed % (ulong)(max - min + 1));
        DiscoveryBadge badge = IsFirstDiscoverer ? DiscoveryBadge.Pioneer : DiscoveryBadge.None;
        if (Kind == WonderKind.GalacticCenter)
        {
            badge = DiscoveryBadge.CoreCartographer;
        }

        return new WonderReward(
            definition.RewardKind,
            amount,
            definition.RewardId,
            badge,
            definition.RewardKind == WonderRewardKind.EndGame);
    }

    private static void RequireFiniteTime(double timeSeconds, string parameterName)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(parameterName, timeSeconds, "Время должно быть конечным.");
        }
    }
}