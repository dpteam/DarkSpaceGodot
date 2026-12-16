using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Encounters;

/// <summary>
/// Детерминированный экземпляр встречи/сигнала в системе.
/// </summary>
/// <remarks>
/// <para>
/// Экземпляр неизменяем и выводится из сида, слота и каталога. Позиция зависит от привязки:
/// <see cref="EncounterAnchor.StarOrbit"/> движется по кеплеровой орбите вокруг звезды,
/// <see cref="EncounterAnchor.FixedPoint"/> стоит в статичной точке системы,
/// <see cref="EncounterAnchor.PlanetBody"/> смещена на фиксированный вектор от планеты-хозяина
/// (позицию тела нужно передать извне).
/// </para>
/// <para>
/// Методы с временем требуют конечного значения; для привязки к телу без позиции тела
/// бросается <see cref="InvalidOperationException"/>.
/// </para>
/// </remarks>
public sealed record EncounterInstance
{
    /// <summary>Стабильный детерминированный идентификатор экземпляра.</summary>
    public ulong Id { get; init; }

    /// <summary>Производный сид экземпляра (размещение, радиус, сигнатура, исходы).</summary>
    public ulong Seed { get; init; }

    /// <summary>Идентификатор типа из <see cref="EncounterCatalog"/>.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Название типа на русском.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Тип встречи.</summary>
    public EncounterKind Kind { get; init; }

    /// <summary>Редкость.</summary>
    public EncounterRarity Rarity { get; init; }

    /// <summary>Связанная фракция.</summary>
    public EncounterFaction Faction { get; init; }

    /// <summary>Привязка в координатах системы.</summary>
    public EncounterAnchor Anchor { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы внутри галактики.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс планеты-хозяина для <see cref="EncounterAnchor.PlanetBody"/>; иначе −1.</summary>
    public int HostBodyIndex { get; init; } = -1;

    /// <summary>Кеплерова орбита вокруг звезды для <see cref="EncounterAnchor.StarOrbit"/>; иначе <see langword="null"/>.</summary>
    public OrbitData? Orbit { get; init; }

    /// <summary>Статичная позиция в системе для <see cref="EncounterAnchor.FixedPoint"/>, AU.</summary>
    public Vector3D FixedPositionAu { get; init; }

    /// <summary>Локальное смещение от планеты-хозяина для <see cref="EncounterAnchor.PlanetBody"/>, AU.</summary>
    public Vector3D LocalOffsetAu { get; init; }

    /// <summary>Фиксированный курс (единичный вектор) для статичных привязок и фолбэка орбиты.</summary>
    public Vector3D FixedHeading { get; init; }

    /// <summary>Характерный радиус объекта/зоны, AU.</summary>
    public double RadiusAu { get; init; }

    /// <summary>Радиус обнаружения сигнала, AU.</summary>
    public double SignalRadiusAu { get; init; }

    /// <summary>Радиус сближения/взаимодействия, AU.</summary>
    public double InteractionRadiusAu { get; init; }

    /// <summary>Сила сигнатуры 0..100.</summary>
    public int Signature { get; init; }

    /// <summary>Текст завязки/телеграфа.</summary>
    public string TelegraphText { get; init; } = string.Empty;

    /// <summary>Игровая секунда появления.</summary>
    public long SpawnedAtSecond { get; init; }

    /// <summary>Игровая секунда истечения времени жизни.</summary>
    public long ExpiresAtSecond { get; init; }

    /// <summary>Индекс пассивного выбора при истечении времени жизни.</summary>
    public int TimeoutChoiceIndex { get; init; }

    /// <summary>Варианты выбора игрока для этого экземпляра.</summary>
    public IReadOnlyList<EncounterChoice> Choices { get; init; } = Array.Empty<EncounterChoice>();

    /// <summary>Есть ли у встречи собственная кеплерова орбита вокруг звезды.</summary>
    public bool HasStarOrbit => Anchor == EncounterAnchor.StarOrbit && Orbit is not null;

    /// <summary>Возвращает позицию встречи в момент времени <paramref name="timeSeconds"/> (AU).</summary>
    /// <param name="timeSeconds">Игровое время, секунды (конечное).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    /// <exception cref="InvalidOperationException">Если встреча привязана к планете и требует позицию тела.</exception>
    public Vector3D PositionAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds);
        return Anchor switch
        {
            EncounterAnchor.StarOrbit when Orbit is not null => OrbitalMechanics.PositionAt(Orbit, timeSeconds),
            EncounterAnchor.StarOrbit => throw new InvalidOperationException("У орбитальной встречи нет орбиты."),
            EncounterAnchor.FixedPoint => FixedPositionAu,
            EncounterAnchor.PlanetBody => throw new InvalidOperationException(
                "Встреча привязана к планете; используйте PositionAt(timeSeconds, hostBodyPosition)."),
            _ => throw new InvalidOperationException("Неизвестная привязка встречи."),
        };
    }

    /// <summary>Возвращает позицию встречи с учётом позиции планеты-хозяина.</summary>
    /// <param name="timeSeconds">Игровое время, секунды (конечное).</param>
    /// <param name="hostBodyPosition">Позиция планеты-хозяина в AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно или позиция тела не конечна.</exception>
    public Vector3D PositionAt(double timeSeconds, Vector3D hostBodyPosition)
    {
        RequireFiniteTime(timeSeconds);
        if (Anchor == EncounterAnchor.PlanetBody)
        {
            RequireFiniteVector(hostBodyPosition, nameof(hostBodyPosition));
            return hostBodyPosition + LocalOffsetAu;
        }

        return PositionAt(timeSeconds);
    }

    /// <summary>Возвращает скорость встречи в момент времени <paramref name="timeSeconds"/> (AU/с).</summary>
    /// <param name="timeSeconds">Игровое время, секунды (конечное).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    /// <exception cref="InvalidOperationException">Если встреча привязана к планете и требует скорость тела.</exception>
    public Vector3D VelocityAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds);
        return Anchor switch
        {
            EncounterAnchor.StarOrbit when Orbit is not null => OrbitalMechanics.VelocityAt(Orbit, timeSeconds),
            EncounterAnchor.StarOrbit => throw new InvalidOperationException("У орбитальной встречи нет орбиты."),
            EncounterAnchor.FixedPoint => Vector3D.Zero,
            EncounterAnchor.PlanetBody => throw new InvalidOperationException(
                "Встреча привязана к планете; используйте VelocityAt(timeSeconds, hostBodyVelocity)."),
            _ => throw new InvalidOperationException("Неизвестная привязка встречи."),
        };
    }

    /// <summary>Возвращает скорость встречи с учётом скорости планеты-хозяина.</summary>
    /// <param name="timeSeconds">Игровое время, секунды (конечное).</param>
    /// <param name="hostBodyVelocity">Скорость планеты-хозяина в AU/с.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно или скорость тела не конечна.</exception>
    public Vector3D VelocityAt(double timeSeconds, Vector3D hostBodyVelocity)
    {
        RequireFiniteTime(timeSeconds);
        if (Anchor == EncounterAnchor.PlanetBody)
        {
            RequireFiniteVector(hostBodyVelocity, nameof(hostBodyVelocity));
            return hostBodyVelocity;
        }

        return VelocityAt(timeSeconds);
    }

    /// <summary>Возвращает единичный курс встречи в момент времени <paramref name="timeSeconds"/>.</summary>
    /// <param name="timeSeconds">Игровое время, секунды (конечное).</param>
    public Vector3D HeadingAt(double timeSeconds)
    {
        RequireFiniteTime(timeSeconds);
        if (Anchor == EncounterAnchor.StarOrbit)
        {
            Vector3D velocity = VelocityAt(timeSeconds);
            Vector3D normalized = velocity.Normalized();
            if (normalized.Length > 0.0)
            {
                return normalized;
            }
        }

        Vector3D fallback = FixedHeading.Normalized();
        return fallback.Length > 0.0 ? fallback : new Vector3D(1.0, 0.0, 0.0);
    }

    /// <summary>Расстояние от точки до встречи в заданный момент времени.</summary>
    /// <param name="position">Точка наблюдения (позиция корабля), AU.</param>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    public double DistanceTo(Vector3D position, double timeSeconds)
        => (PositionAt(timeSeconds) - position).Length;

    /// <summary>Расстояние от точки до встречи с учётом позиции планеты-хозяина.</summary>
    /// <param name="position">Точка наблюдения (позиция корабля), AU.</param>
    /// <param name="timeSeconds">Игровое время, секунды.</param>
    /// <param name="hostBodyPosition">Позиция планеты-хозяина в AU.</param>
    public double DistanceTo(Vector3D position, double timeSeconds, Vector3D hostBodyPosition)
        => (PositionAt(timeSeconds, hostBodyPosition) - position).Length;

    /// <summary>Вычисляет уровень детализации (LOD) по расстоянию до игрока.</summary>
    /// <param name="distanceAu">Расстояние до встречи, AU (неотрицательное и конечное).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если расстояние не конечно или отрицательно.</exception>
    public EncounterLod ComputeLod(double distanceAu)
    {
        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(distanceAu),
                distanceAu,
                "Расстояние должно быть неотрицательным и конечным.");
        }

        if (distanceAu <= InteractionRadiusAu)
        {
            return EncounterLod.Detailed;
        }

        return distanceAu <= SignalRadiusAu ? EncounterLod.Signal : EncounterLod.Dormant;
    }

    /// <summary>Истекло ли время жизни встречи на указанной игровой секунде.</summary>
    /// <param name="tickSeconds">Текущая игровая секунда.</param>
    public bool IsExpiredAt(long tickSeconds) => tickSeconds > ExpiresAtSecond;

    /// <summary>Действует ли встреча (окно жизни включительно) на указанной игровой секунде.</summary>
    /// <param name="tickSeconds">Текущая игровая секунда.</param>
    public bool IsActiveAt(long tickSeconds) => tickSeconds >= SpawnedAtSecond && tickSeconds <= ExpiresAtSecond;

    /// <summary>Создаёт неизменяемый снимок экземпляра для UI, сети и сейва.</summary>
    /// <param name="playerPositionAu">Позиция игрока в AU.</param>
    /// <param name="timeSeconds">Игровое время расчёта позиции/курса, секунды.</param>
    /// <param name="currentTick">Текущая игровая секунда для флага истечения; <see langword="null"/> — не считать.</param>
    /// <param name="hostBodyPositionAu">Позиция планеты-хозяина для <see cref="EncounterAnchor.PlanetBody"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция или время не конечны.</exception>
    /// <exception cref="InvalidOperationException">Если для привязки к планете не передана её позиция.</exception>
    public EncounterSnapshot ToSnapshot(
        Vector3D playerPositionAu,
        double timeSeconds,
        long? currentTick = null,
        Vector3D? hostBodyPositionAu = null)
    {
        RequireFiniteTime(timeSeconds);
        RequireFiniteVector(playerPositionAu, nameof(playerPositionAu));
        Vector3D position;
        if (Anchor == EncounterAnchor.PlanetBody)
        {
            if (hostBodyPositionAu is null)
            {
                throw new InvalidOperationException(
                    "Для снимка встречи на планете нужна позиция планеты-хозяина.");
            }

            position = PositionAt(timeSeconds, hostBodyPositionAu.Value);
        }
        else
        {
            position = PositionAt(timeSeconds);
        }

        Vector3D heading = HeadingAt(timeSeconds);
        double distance = (position - playerPositionAu).Length;
        return new EncounterSnapshot
        {
            Id = Id,
            Seed = Seed,
            TypeId = TypeId,
            Title = Title,
            Kind = Kind,
            Rarity = Rarity,
            Faction = Faction,
            Anchor = Anchor,
            GalaxyIndex = GalaxyIndex,
            SystemIndex = SystemIndex,
            HostBodyIndex = HostBodyIndex,
            PositionAu = position,
            Heading = heading,
            RadiusAu = RadiusAu,
            SignalRadiusAu = SignalRadiusAu,
            InteractionRadiusAu = InteractionRadiusAu,
            Signature = Signature,
            TelegraphText = TelegraphText,
            SpawnedAtSecond = SpawnedAtSecond,
            ExpiresAtSecond = ExpiresAtSecond,
            Lod = ComputeLod(distance),
            DistanceAu = distance,
            Expired = currentTick.HasValue && IsExpiredAt(currentTick.Value),
            Choices = Choices,
        };
    }

    /// <summary>Форматирует экземпляр в стабильную строку инвариантной культуры (для логов и тестов).</summary>
    public string ToInvariantString()
    {
        var builder = new StringBuilder();
        builder.Append(Id.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(Seed.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(TypeId)
            .Append('|').Append(Anchor.ToString())
            .Append('|').Append(HostBodyIndex.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(FormatVector(FixedPositionAu))
            .Append('|').Append(FormatVector(LocalOffsetAu))
            .Append('|').Append(FormatVector(FixedHeading))
            .Append('|').Append(RadiusAu.ToString("G17", CultureInfo.InvariantCulture))
            .Append('|').Append(SignalRadiusAu.ToString("G17", CultureInfo.InvariantCulture))
            .Append('|').Append(InteractionRadiusAu.ToString("G17", CultureInfo.InvariantCulture))
            .Append('|').Append(Signature.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(SpawnedAtSecond.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(ExpiresAtSecond.ToString(CultureInfo.InvariantCulture));
        if (Orbit is not null)
        {
            builder.Append('|').Append(Orbit.SemiMajorAxis.ToString("G17", CultureInfo.InvariantCulture))
                .Append('|').Append(Orbit.Eccentricity.ToString("G17", CultureInfo.InvariantCulture))
                .Append('|').Append(Orbit.Inclination.ToString("G17", CultureInfo.InvariantCulture))
                .Append('|').Append(Orbit.LongitudeOfAscendingNode.ToString("G17", CultureInfo.InvariantCulture))
                .Append('|').Append(Orbit.ArgumentOfPeriapsis.ToString("G17", CultureInfo.InvariantCulture))
                .Append('|').Append(Orbit.MeanAnomalyAtEpoch.ToString("G17", CultureInfo.InvariantCulture))
                .Append('|').Append(Orbit.PeriodSeconds.ToString("G17", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    internal static string FormatVector(Vector3D vector)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{vector.X:G17},{vector.Y:G17},{vector.Z:G17}");

    internal static bool IsFiniteVector(Vector3D vector)
        => double.IsFinite(vector.X) && double.IsFinite(vector.Y) && double.IsFinite(vector.Z);

    internal static void RequireFiniteVector(Vector3D vector, string parameterName)
    {
        if (!IsFiniteVector(vector))
        {
            throw new ArgumentOutOfRangeException(parameterName, vector, "Вектор должен быть конечным.");
        }
    }

    private static void RequireFiniteTime(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }
    }
}
