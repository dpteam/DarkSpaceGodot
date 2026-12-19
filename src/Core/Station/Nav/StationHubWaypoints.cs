using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Station.Mega;

namespace DarkSpace.Core.Station.Nav;

/// <summary>Waypoint 3D-хаба: реальная точка маршрута на полу палубы/галереи.</summary>
/// <param name="Order">Порядковый номер точки в маршруте.</param>
/// <param name="AreaId">Идентификатор зоны схемы «как построено».</param>
/// <param name="Code">Короткий код зоны для подписи.</param>
/// <param name="Title">Название зоны для HUD.</param>
/// <param name="X">Мировая X точки, метры.</param>
/// <param name="Y">Мировая высота маркера (пол + высота глаз), метры.</param>
/// <param name="Z">Мировая Z точки, метры.</param>
/// <param name="Level">Ярус зоны (0 — нижний, 1 — галерея).</param>
/// <param name="DistanceMeters">Накопленное расстояние от первой точки маршрута, метры.</param>
/// <param name="StepLabel">Подпись шага (зона, ярус, проём).</param>
public sealed record StationHubWaypoint(
    int Order,
    string AreaId,
    string Code,
    string Title,
    float X,
    float Y,
    float Z,
    int Level,
    float DistanceMeters,
    string StepLabel);

/// <summary>
/// Построение waypoint-маршрута по схеме хаба «как построено» для подсказок и 3D-маркера.
/// </summary>
/// <remarks>
/// Маршрут строится по тем же зонам и проёмам, что и геометрия сцены: точки — центры реальных
/// комнат/коридоров на их высоте пола. Никаких абстрактных сеток и телепортов: 3D-маркер ведёт
/// игрока пешком по существующим проходам, включая пандус на верхнюю галерею.
/// </remarks>
public static class StationHubWaypoints
{
    /// <summary>Высота маркера над полом зоны, метры (уровень глаз игрока хаба).</summary>
    public const float MarkerHeightMeters = 1.25f;

    /// <summary>
    /// Строит waypoint-маршрут между зонами схемы.
    /// </summary>
    /// <param name="scheme">Схема хаба «как построено».</param>
    /// <param name="fromAreaId">Стартовая зона.</param>
    /// <param name="toAreaId">Целевая зона.</param>
    /// <returns>Точки маршрута от стартовой до целевой; пусто, если маршрута нет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="scheme"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<StationHubWaypoint> Build(HubAsBuiltScheme scheme, string fromAreaId, string toAreaId)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        List<string> route = scheme.Route(fromAreaId, toAreaId);
        if (route.Count == 0)
        {
            return Array.Empty<StationHubWaypoint>();
        }

        var waypoints = new List<StationHubWaypoint>(route.Count);
        float distance = 0f;
        float previousX = 0f;
        float previousY = 0f;
        float previousZ = 0f;
        for (int i = 0; i < route.Count; i++)
        {
            HubAreaSpec? area = scheme.FindArea(route[i]);
            if (area is null)
            {
                continue;
            }

            float x = area.CenterX;
            float y = area.FloorY + MarkerHeightMeters;
            float z = area.CenterZ;
            if (i > 0)
            {
                distance += DistanceMeters(previousX, previousY, previousZ, x, y, z);
            }

            string kind = area.Kind switch
            {
                HubAreaKind.Hall => "ЗАЛ",
                HubAreaKind.Corridor => "КОРИДОР",
                HubAreaKind.Ramp => "ПАНДУС",
                HubAreaKind.Gallery => "ГАЛЕРЕЯ",
                _ => "КОМНАТА",
            };
            waypoints.Add(new StationHubWaypoint(
                waypoints.Count,
                area.AreaId,
                area.Code,
                area.Title,
                x,
                y,
                z,
                area.Level,
                distance,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{kind} · {area.Code} · ярус {area.Level + 1}")));
            previousX = x;
            previousY = y;
            previousZ = z;
        }

        return waypoints;
    }

    /// <summary>
    /// Выбирает следующую точку для маркера по позиции игрока: если он стоит в зоне маршрута —
    /// следующая за ней, иначе ближайшая по горизонтали на своём ярусе.
    /// </summary>
    /// <param name="waypoints">Маршрут из <see cref="Build"/>.</param>
    /// <param name="x">Мировая X игрока.</param>
    /// <param name="z">Мировая Z игрока.</param>
    /// <param name="level">Ярус игрока (0/1).</param>
    public static StationHubWaypoint? Next(IReadOnlyList<StationHubWaypoint> waypoints, float x, float z, int level)
    {
        if (waypoints.Count == 0)
        {
            return null;
        }

        for (int i = 0; i < waypoints.Count - 1; i++)
        {
            StationHubWaypoint point = waypoints[i];
            if (point.Level == level && Math.Abs(point.X - x) <= 1.2f && Math.Abs(point.Z - z) <= 1.2f)
            {
                return waypoints[i + 1];
            }
        }

        StationHubWaypoint? best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < waypoints.Count; i++)
        {
            StationHubWaypoint point = waypoints[i];
            if (point.Level != level)
            {
                continue;
            }

            float distance = DistanceMeters(x, point.Y, z, point.X, point.Y, point.Z);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = point;
            }
        }

        return best ?? waypoints[0];
    }

    /// <summary>Расстояние между точками в 3D, метры.</summary>
    /// <param name="x0">X первой точки.</param>
    /// <param name="y0">Y первой точки.</param>
    /// <param name="z0">Z первой точки.</param>
    /// <param name="x1">X второй точки.</param>
    /// <param name="y1">Y второй точки.</param>
    /// <param name="z1">Z второй точки.</param>
    public static float DistanceMeters(float x0, float y0, float z0, float x1, float y1, float z1)
    {
        float dx = x1 - x0;
        float dy = y1 - y0;
        float dz = z1 - z0;
        return MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    /// <summary>Компасная подпись направления по мировым координатам (X — восток, Z — юг).</summary>
    /// <param name="fromX">X игрока.</param>
    /// <param name="fromZ">Z игрока.</param>
    /// <param name="toX">X цели.</param>
    /// <param name="toZ">Z цели.</param>
    public static string DirectionLabel(float fromX, float fromZ, float toX, float toZ)
    {
        float dx = toX - fromX;
        float dz = toZ - fromZ;
        if (MathF.Abs(dx) < 0.4f && MathF.Abs(dz) < 0.4f)
        {
            return "•";
        }

        if (MathF.Abs(dx) >= MathF.Abs(dz))
        {
            return dx >= 0f ? "ВОСТОК" : "ЗАПАД";
        }

        return dz >= 0f ? "ЮГ" : "СЕВЕР";
    }
}