using System;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Сведения о текущей системе корабля для разрешения локальных целей навигации.</summary>
/// <param name="GalaxyIndex">Индекс текущей галактики.</param>
/// <param name="SystemIndex">Индекс текущей системы.</param>
/// <param name="SystemName">Имя текущей системы (может быть пустым).</param>
/// <param name="BodyCount">Количество тел (планет) в текущей системе.</param>
/// <param name="HasStation">Есть ли в текущей системе станция.</param>
/// <param name="StationName">Имя станции (необязательно).</param>
/// <param name="FirstBodyName">Имя первого тела системы (необязательно).</param>
public readonly record struct NavigationCurrentSystem(
    int GalaxyIndex,
    int SystemIndex,
    string SystemName,
    int BodyCount,
    bool HasStation,
    string? StationName = null,
    string? FirstBodyName = null)
{
    /// <summary>Индексы галактики и системы пригодны для построения идентификатора узла.</summary>
    public bool HasValidIndices
        => GalaxyIndex >= 0 && GalaxyIndex < UniverseMapConfig.GalaxyCount && SystemIndex >= 0;
}

/// <summary>Результат разрешения цели относительно текущей системы корабля.</summary>
/// <param name="IsLocal">Цель относится к текущей системе корабля.</param>
/// <param name="IsCurrentSystemNode">Цель была узлом/системой текущей системы и заменена конкретной целью.</param>
/// <param name="Target">Итоговая цель (конкретная планета/тело/станция или исходная цель).</param>
/// <param name="TargetIndex">Индекс тела/станции для команды выбора цели или <see cref="NavigationContextRules.NoTargetIndex"/>.</param>
public sealed record NavigationLocalResolution(
    bool IsLocal,
    bool IsCurrentSystemNode,
    NavigationTarget Target,
    int TargetIndex)
{
    /// <summary>Есть ли конкретная цель (тело или станция) для выбора в симуляции.</summary>
    public bool HasConcreteTarget => TargetIndex != NavigationContextRules.NoTargetIndex;

    /// <summary>Конкретная цель — станция текущей системы.</summary>
    public bool IsStation => TargetIndex == WorldSimulation.StationTargetIndex;
}

/// <summary>
/// Чистые правила контекста навигации: определение креативного режима по плану старта,
/// разрешение локальных целей текущей системы (включая узел текущей системы) и определение
/// целевой системы для межсистемного перехода. Не зависят от движка и не мутируют мир.
/// </summary>
public static class NavigationContextRules
{
    /// <summary>Индекс «нет конкретной цели» в результате разрешения.</summary>
    public const int NoTargetIndex = -1;

    /// <summary>
    /// Определяет фактический креативный режим игры по планам старта: текущему плану
    /// <c>GameContext.CurrentStartPlan</c> и плану сессии <c>GameSession.StartPlan</c>.
    /// </summary>
    /// <param name="currentStartPlan">План последней новой игры или <see langword="null"/>.</param>
    /// <param name="sessionStartPlan">План старта активной сессии или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если хотя бы один план включает креатив-песочницу.</returns>
    public static bool ResolveCreativeMode(NewGameStartPlan? currentStartPlan, NewGameStartPlan? sessionStartPlan)
        => (currentStartPlan?.IsCreative ?? false) || (sessionStartPlan?.IsCreative ?? false);

    /// <summary>
    /// Проверяет, относится ли цель к текущей системе корабля. Для узла карты/системы
    /// сравнивается идентификатор узла текущей системы (если он известен).
    /// </summary>
    /// <param name="target">Цель навигации.</param>
    /// <param name="current">Сведения о текущей системе.</param>
    /// <param name="currentSystemNodeId">Идентификатор узла текущей системы (необязательно).</param>
    /// <returns><see langword="true"/>, если цель локальна для текущей системы.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static bool IsLocalTarget(
        NavigationTarget target,
        NavigationCurrentSystem current,
        string? currentSystemNodeId = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station)
        {
            return current.GalaxyIndex == target.GalaxyIndex && current.SystemIndex == target.SystemIndex;
        }

        if (target.Kind is not (NavigationTargetKind.MapNode or NavigationTargetKind.System))
        {
            return false;
        }

        string? currentNodeId = ResolveCurrentSystemNodeId(current, currentSystemNodeId);
        string? targetNodeId = !string.IsNullOrWhiteSpace(target.NodeId) ? target.NodeId : target.Id;
        if (!string.IsNullOrWhiteSpace(currentNodeId) && !string.IsNullOrWhiteSpace(targetNodeId))
        {
            return string.Equals(currentNodeId, targetNodeId, StringComparison.Ordinal);
        }

        return target.GalaxyIndex >= 0 && target.SystemIndex >= 0
            && target.GalaxyIndex == current.GalaxyIndex && target.SystemIndex == current.SystemIndex;
    }

    /// <summary>
    /// Разрешает цель относительно текущей системы: для планеты/тела/станции возвращает индекс
    /// для команды выбора цели (с безопасным запасным вариантом), а узел/систему текущей системы
    /// заменяет осмысленной конкретной целью — станцией, если она есть, иначе первым телом системы.
    /// </summary>
    /// <param name="target">Цель навигации.</param>
    /// <param name="current">Сведения о текущей системе.</param>
    /// <param name="currentSystemNodeId">Идентификатор узла текущей системы (необязательно).</param>
    /// <returns>Результат разрешения локальной цели.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static NavigationLocalResolution ResolveLocalTarget(
        NavigationTarget target,
        NavigationCurrentSystem current,
        string? currentSystemNodeId = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!IsLocalTarget(target, current, currentSystemNodeId))
        {
            return new NavigationLocalResolution(false, false, target, NoTargetIndex);
        }

        bool systemNode = target.Kind is NavigationTargetKind.MapNode or NavigationTargetKind.System;
        if (!systemNode)
        {
            if (target.Kind == NavigationTargetKind.Station
                && current.HasStation)
            {
                return new NavigationLocalResolution(true, false, target, WorldSimulation.StationTargetIndex);
            }

            if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body
                && target.BodyIndex >= 0 && target.BodyIndex < current.BodyCount)
            {
                return new NavigationLocalResolution(true, false, target, target.BodyIndex);
            }

            return BuildFallback(current, systemNode: false, target);
        }

        return BuildFallback(current, systemNode: true, target);
    }

    /// <summary>
    /// Пытается определить систему, в которую ведёт цель (узел карты, система, планета, тело
    /// или станция с индексами галактики и системы).
    /// </summary>
    /// <param name="target">Цель навигации.</param>
    /// <param name="galaxyIndex">Индекс целевой галактики или −1.</param>
    /// <param name="systemIndex">Индекс целевой системы или −1.</param>
    /// <returns><see langword="true"/>, если цель привязана к конкретной звёздной системе.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static bool TryResolveTargetSystem(NavigationTarget target, out int galaxyIndex, out int systemIndex)
    {
        ArgumentNullException.ThrowIfNull(target);
        galaxyIndex = -1;
        systemIndex = -1;
        if (target.Kind is not (NavigationTargetKind.MapNode or NavigationTargetKind.System
            or NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station))
        {
            return false;
        }

        if (target.GalaxyIndex < 0 || target.GalaxyIndex >= UniverseMapConfig.GalaxyCount || target.SystemIndex < 0)
        {
            return false;
        }

        galaxyIndex = target.GalaxyIndex;
        systemIndex = target.SystemIndex;
        return true;
    }

    /// <summary>Проверяет, ведёт ли цель в другую звёздную систему.</summary>
    /// <param name="target">Цель навигации.</param>
    /// <param name="currentGalaxyIndex">Индекс текущей галактики корабля.</param>
    /// <param name="currentSystemIndex">Индекс текущей системы корабля.</param>
    /// <returns><see langword="true"/>, если цель привязана к другой системе.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static bool IsCrossSystemTarget(NavigationTarget target, int currentGalaxyIndex, int currentSystemIndex)
        => TryResolveTargetSystem(target, out int galaxyIndex, out int systemIndex)
            && (galaxyIndex != currentGalaxyIndex || systemIndex != currentSystemIndex);

    private static string? ResolveCurrentSystemNodeId(NavigationCurrentSystem current, string? currentSystemNodeId)
    {
        if (!string.IsNullOrWhiteSpace(currentSystemNodeId))
        {
            return currentSystemNodeId;
        }

        if (!current.HasValidIndices)
        {
            return null;
        }

        try
        {
            return NavigationTarget.SystemNodeId(current.GalaxyIndex, current.SystemIndex);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static NavigationLocalResolution BuildFallback(
        NavigationCurrentSystem current,
        bool systemNode,
        NavigationTarget original)
    {
        if (current.HasStation)
        {
            NavigationTarget station = NavigationTarget.FromStation(
                current.GalaxyIndex,
                current.SystemIndex,
                string.IsNullOrWhiteSpace(current.StationName) ? "станция" : current.StationName!);
            return new NavigationLocalResolution(true, systemNode, station, WorldSimulation.StationTargetIndex);
        }

        if (current.BodyCount > 0)
        {
            string name = string.IsNullOrWhiteSpace(current.FirstBodyName)
                ? "планета 1"
                : current.FirstBodyName!;
            NavigationTarget body = NavigationTarget.FromPlanet(current.GalaxyIndex, current.SystemIndex, 0, name);
            return new NavigationLocalResolution(true, systemNode, body, 0);
        }

        return new NavigationLocalResolution(true, systemNode, original, NoTargetIndex);
    }
}
