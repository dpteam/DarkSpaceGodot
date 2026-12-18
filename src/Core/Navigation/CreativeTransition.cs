using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Navigation;

/// <summary>Вид креативного/песочного перехода к цели (без новых сцен и телепортов-сцен).</summary>
public enum CreativeTransitionKind
{
    /// <summary>Переход не определён.</summary>
    None = 0,

    /// <summary>Цель уже в текущей системе: переход не нужен, работает выбор цели/автопилот.</summary>
    Local = 1,

    /// <summary>Точная звёздная система (индексы галактики и системы известны).</summary>
    System = 2,

    /// <summary>Галактика/местная группа/скопление/вселенная: детерминированная порт-система.</summary>
    Galaxy = 3,

    /// <summary>Аттрактор (инвертированная галактика): детерминированная порт-система у якоря.</summary>
    Attractor = 4,

    /// <summary>Свободные координаты: детерминированная ближайшая звёздная система.</summary>
    Coordinates = 5,
}

/// <summary>
/// План прибытия креативного перехода: куда именно корабль попадает в бесшовном мире.
/// Чистые данные без ссылок на движок; мир не мутируется.
/// </summary>
/// <param name="Kind">Вид перехода.</param>
/// <param name="IsSupported">Переход поддерживается (иначе причина в <paramref name="Detail"/>).</param>
/// <param name="GalaxyIndex">Индекс целевой галактики или −1.</param>
/// <param name="SystemIndex">Индекс целевой системы или −1.</param>
/// <param name="SystemName">Имя целевой/порт-системы (может быть пустым).</param>
/// <param name="AnchorKey">Стабильный ключ якоря бесшовного мира.</param>
/// <param name="Detail">Пояснение для UI/логов: точная система, порт галактики, порт Аттрактора или ближайшая система.</param>
public sealed record CreativeTransition(
    CreativeTransitionKind Kind,
    bool IsSupported,
    int GalaxyIndex,
    int SystemIndex,
    string SystemName,
    string AnchorKey,
    string Detail)
{
    /// <summary>Строка прибытия для интерфейса и логов (без запятых — формат не зависит от культуры).</summary>
    public string ArrivalText
    {
        get
        {
            if (!IsSupported || GalaxyIndex < 0 || SystemIndex < 0)
            {
                return Detail;
            }

            string name = string.IsNullOrWhiteSpace(SystemName) ? string.Empty : " «" + SystemName + "»";
            return "галактика " + Index(GalaxyIndex) + " · система " + Index(SystemIndex) + name;
        }
    }

    /// <summary>Приводит ли переход к смене звёздной системы относительно текущей.</summary>
    /// <param name="galaxyIndex">Индекс текущей галактики.</param>
    /// <param name="systemIndex">Индекс текущей системы.</param>
    /// <returns><see langword="true"/>, если нужна смена системы на месте.</returns>
    public bool IsCrossSystem(int galaxyIndex, int systemIndex)
        => IsSupported
            && Kind is not (CreativeTransitionKind.None or CreativeTransitionKind.Local)
            && GalaxyIndex >= 0
            && SystemIndex >= 0
            && (GalaxyIndex != galaxyIndex || SystemIndex != systemIndex);

    private static string Index(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Чистый планировщик креативного прибытия: превращает любую цель навигации (система, галактика,
/// чёрная дыра как система, Аттрактор/отрицательный индекс, координаты) в конкретную звёздную
/// систему для переключения на месте. Не проверяет топливо, технологии, дальность и допуск
/// Архитектора — в креативе их нет; не создаёт сцены, загрузочные экраны и телепорты.
/// </summary>
/// <remarks>
/// <para>
/// Детерминизм: результат зависит только от мирового сида, цели и текущей системы; повторный
/// вызов даёт те же индексы. Порт-системы выбираются по тем же детерминированным координатам
/// <see cref="UniverseCosmology"/>/<see cref="StarSystemGenerator"/>, что и карта мироздания.
/// </para>
/// <para>
/// Бесшовность: переход описывается якорем <see cref="CreativeTransition.AnchorKey"/> и индексами
/// системы — хост/симуляция переключает систему на месте, без перезагрузки сцены. Порт-система
/// Аттрактора/координат — это реальная звезда, откуда Аттрактор стримится по LOD.
/// </para>
/// </remarks>
public static class CreativeTransitionPlanner
{
    private const string GalaxyGroupTag = "creative-galaxy-group";
    private const string GalaxyClusterTag = "creative-galaxy-cluster";
    private const string GalaxyUniverseTag = "creative-galaxy-universe";

    /// <summary>
    /// Строит план креативного прибытия к цели.
    /// </summary>
    /// <param name="worldSeed">Мировой сид (определяет галактики, системы и порт-системы).</param>
    /// <param name="target">Цель навигации.</param>
    /// <param name="currentGalaxyIndex">Индекс текущей галактики корабля или −1.</param>
    /// <param name="currentSystemIndex">Индекс текущей системы корабля или −1.</param>
    /// <returns>План прибытия; при неподдерживаемой цели — <see cref="CreativeTransition.IsSupported"/> = <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static CreativeTransition Plan(
        ulong worldSeed,
        NavigationTarget target,
        int currentGalaxyIndex,
        int currentSystemIndex)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Kind switch
        {
            NavigationTargetKind.None => Unsupported(target, "цель не выбрана"),
            NavigationTargetKind.MapNode or NavigationTargetKind.System
                or NavigationTargetKind.Planet or NavigationTargetKind.Body
                or NavigationTargetKind.Station => PlanSystemTarget(
                    worldSeed, target, currentGalaxyIndex, currentSystemIndex),
            NavigationTargetKind.Attractor or NavigationTargetKind.NegativeIndex => PlanAttractorTarget(
                worldSeed, target, currentGalaxyIndex, currentSystemIndex),
            NavigationTargetKind.Coordinates => PlanCoordinatesTarget(
                worldSeed, target, currentGalaxyIndex, currentSystemIndex),
            _ => Unsupported(target, "вид цели не поддерживается креативным переходом"),
        };
    }

    private static CreativeTransition PlanSystemTarget(
        ulong worldSeed,
        NavigationTarget target,
        int currentGalaxyIndex,
        int currentSystemIndex)
    {
        UniverseNodeAddress? address = TryParseAddress(target.NodeId ?? target.Id);
        int galaxyIndex = target.GalaxyIndex;
        int systemIndex = target.SystemIndex;
        if (galaxyIndex < 0 && address is not null)
        {
            galaxyIndex = address.GalaxyIndex;
            if (systemIndex < 0)
            {
                systemIndex = address.SystemIndex;
            }
        }

        if (galaxyIndex < 0)
        {
            galaxyIndex = PickGalaxyInScope(worldSeed, address);
        }

        if (galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount)
        {
            return Unsupported(target, "галактика цели не определена");
        }

        if (!TryGalaxy(worldSeed, galaxyIndex, out GalaxyData galaxy))
        {
            return Unsupported(target, "галактика цели " + Number(galaxyIndex) + " не сгенерирована");
        }

        if (systemIndex >= 0)
        {
            if (systemIndex >= galaxy.StarCount)
            {
                return Unsupported(
                    target,
                    "система " + Number(systemIndex) + " вне диапазона 0…"
                    + Number(galaxy.StarCount - 1) + " в галактике " + Number(galaxyIndex));
            }

            string systemName = StarSystemGenerator.GenerateSystem(galaxy, systemIndex).Name;
            bool local = galaxyIndex == currentGalaxyIndex && systemIndex == currentSystemIndex;
            return new CreativeTransition(
                local ? CreativeTransitionKind.Local : CreativeTransitionKind.System,
                true,
                galaxyIndex,
                systemIndex,
                systemName,
                target.StableKey(),
                local ? "цель в текущей системе: переход не нужен" : "точная звёздная система");
        }

        // Галактика/группа/скопление/вселенная: порт — детерминированная система у центра галактики.
        Vector3D anchor = UniverseCosmology.Galaxy(worldSeed, galaxyIndex).PositionLy;
        if (!TryNearestSystem(worldSeed, anchor, out int portGalaxy, out int portSystem, out string portName))
        {
            return Unsupported(target, "порт-система галактики " + Number(galaxyIndex) + " не найдена");
        }

        bool portLocal = portGalaxy == currentGalaxyIndex && portSystem == currentSystemIndex;
        return new CreativeTransition(
            portLocal ? CreativeTransitionKind.Local : CreativeTransitionKind.Galaxy,
            true,
            portGalaxy,
            portSystem,
            portName,
            target.StableKey(),
            "порт галактики " + Number(galaxyIndex));
    }

    private static CreativeTransition PlanAttractorTarget(
        ulong worldSeed,
        NavigationTarget target,
        int currentGalaxyIndex,
        int currentSystemIndex)
    {
        int signed = target.AttractorIndex != 0 ? target.AttractorIndex : ParseAttractorSigned(target.Id);
        if (!AttractorIndex.TryFromSigned(signed, out AttractorIndex attractor))
        {
            return Unsupported(
                target,
                "индекс Аттрактора " + Number(signed) + " вне диапазона −1…−256");
        }

        Vector3D point = target.HasCoordinates
            ? target.CoordinatesLy
            : AttractorPoint(worldSeed, signed);
        if (!TryNearestSystem(worldSeed, point, out int galaxyIndex, out int systemIndex, out string systemName))
        {
            return Unsupported(target, "порт-система Аттрактора −" + Number(attractor.Ordinal) + " не найдена");
        }

        bool local = galaxyIndex == currentGalaxyIndex && systemIndex == currentSystemIndex;
        return new CreativeTransition(
            local ? CreativeTransitionKind.Local : CreativeTransitionKind.Attractor,
            true,
            galaxyIndex,
            systemIndex,
            systemName,
            target.AnchorKey.Length > 0 ? target.AnchorKey : AttractorSeamless.AnchorStableKey(signed),
            "порт Аттрактора −" + Number(attractor.Ordinal) + ": ближайшая система к якорю");
    }

    private static CreativeTransition PlanCoordinatesTarget(
        ulong worldSeed,
        NavigationTarget target,
        int currentGalaxyIndex,
        int currentSystemIndex)
    {
        if (!target.HasCoordinates)
        {
            return Unsupported(target, "у цели нет координат для креативного перехода");
        }

        if (!TryNearestSystem(worldSeed, target.CoordinatesLy, out int galaxyIndex, out int systemIndex, out string systemName))
        {
            return Unsupported(target, "ближайшая к координатам система не найдена");
        }

        bool local = galaxyIndex == currentGalaxyIndex && systemIndex == currentSystemIndex;
        return new CreativeTransition(
            local ? CreativeTransitionKind.Local : CreativeTransitionKind.Coordinates,
            true,
            galaxyIndex,
            systemIndex,
            systemName,
            target.StableKey(),
            "ближайшая система к координатам");
    }

    /// <summary>
    /// Ищет детерминированную ближайшую звёздную систему к точке пространства: сначала ближайшая
    /// галактика по якорю, затем ближайшая система внутри неё по координатам карты.
    /// </summary>
    private static bool TryNearestSystem(
        ulong worldSeed,
        Vector3D point,
        out int galaxyIndex,
        out int systemIndex,
        out string systemName)
    {
        galaxyIndex = -1;
        systemIndex = -1;
        systemName = string.Empty;
        double bestGalaxyDistance = double.PositiveInfinity;
        Vector3D galaxyAnchor = Vector3D.Zero;
        for (int g = 0; g < UniverseMapConfig.GalaxyCount; g++)
        {
            Vector3D anchor = UniverseCosmology.Galaxy(worldSeed, g).PositionLy;
            double distance = SquaredDistance(anchor, point);
            if (distance < bestGalaxyDistance)
            {
                bestGalaxyDistance = distance;
                galaxyIndex = g;
                galaxyAnchor = anchor;
            }
        }

        if (galaxyIndex < 0 || !TryGalaxy(worldSeed, galaxyIndex, out GalaxyData galaxy) || galaxy.StarCount <= 0)
        {
            galaxyIndex = -1;
            return false;
        }

        double bestSystemDistance = double.PositiveInfinity;
        int bestSystem = -1;
        string bestName = string.Empty;
        for (int i = 0; i < galaxy.StarCount; i++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, i);
            var position = new Vector3D(
                galaxyAnchor.X + (system.X * UniverseMapConfig.GalacticUnitLy),
                galaxyAnchor.Y + (system.Y * UniverseMapConfig.GalacticUnitLy),
                galaxyAnchor.Z + (system.Z * UniverseMapConfig.GalacticUnitLy));
            double distance = SquaredDistance(position, point);
            if (distance < bestSystemDistance)
            {
                bestSystemDistance = distance;
                bestSystem = i;
                bestName = system.Name;
            }
        }

        if (bestSystem < 0)
        {
            galaxyIndex = -1;
            return false;
        }

        systemIndex = bestSystem;
        systemName = bestName;
        return true;
    }

    private static bool TryGalaxy(ulong worldSeed, int galaxyIndex, out GalaxyData galaxy)
    {
        if (galaxyIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount)
        {
            galaxy = null!;
            return false;
        }

        try
        {
            galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            galaxy = null!;
            return false;
        }
    }

    private static int PickGalaxyInScope(ulong worldSeed, UniverseNodeAddress? address)
    {
        if (address is null)
        {
            return -1;
        }

        if (address.GalaxyIndex >= 0 && address.GalaxyIndex < UniverseMapConfig.GalaxyCount)
        {
            return address.GalaxyIndex;
        }

        if (address.GroupIndex >= 0)
        {
            int[] galaxies = UniverseCosmology.GalaxiesInGroup(address.GroupIndex);
            return galaxies.Length == 0
                ? -1
                : galaxies[PickIndex(worldSeed, GalaxyGroupTag, galaxies.Length, address.GroupIndex)];
        }

        if (address.ClusterIndex >= 0)
        {
            var galaxies = new List<int>();
            int start = address.ClusterIndex * UniverseMapConfig.GroupsPerCluster;
            for (int i = 0; i < UniverseMapConfig.GroupsPerCluster; i++)
            {
                int[] group = UniverseCosmology.GalaxiesInGroup(start + i);
                for (int g = 0; g < group.Length; g++)
                {
                    galaxies.Add(group[g]);
                }
            }

            return galaxies.Count == 0
                ? -1
                : galaxies[PickIndex(worldSeed, GalaxyClusterTag, galaxies.Count, address.ClusterIndex)];
        }

        return PickIndex(worldSeed, GalaxyUniverseTag, UniverseMapConfig.GalaxyCount, 0);
    }

    private static int PickIndex(ulong worldSeed, string tag, int count, int salt)
    {
        if (count <= 0)
        {
            return -1;
        }

        var random = new DeterministicRandom(SeedHelper.Combine(worldSeed, tag, unchecked((ulong)(uint)salt)));
        return random.NextInt(0, count);
    }

    private static UniverseNodeAddress? TryParseAddress(string? nodeId)
        => !string.IsNullOrWhiteSpace(nodeId) && UniverseNodeId.TryParse(nodeId!, out UniverseNodeAddress? address)
            ? address
            : null;

    private static Vector3D AttractorPoint(ulong worldSeed, int signedIndex)
    {
        AttractorNode node = AttractorGenerator.Generate(worldSeed, signedIndex);
        return new Vector3D(node.X, node.Y, node.Z);
    }

    private static int ParseAttractorSigned(string id)
        => AttractorIndex.TryParse(id, out AttractorIndex index) ? index.Signed : 0;

    private static double SquaredDistance(Vector3D a, Vector3D b)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double dz = b.Z - a.Z;
        return (dx * dx) + (dy * dy) + (dz * dz);
    }

    private static CreativeTransition Unsupported(NavigationTarget target, string detail)
        => new(
            CreativeTransitionKind.None,
            false,
            -1,
            -1,
            string.Empty,
            target.StableKey(),
            detail);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}