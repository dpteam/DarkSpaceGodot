using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Surface;

/// <summary>Тип цели взаимодействия на поверхности.</summary>
public enum SurfaceInteractKind
{
    /// <summary>Корабль (люк/корпус): вход обратно в кокпит.</summary>
    Ship = 0,

    /// <summary>Интерактивная точка участка (кристалл, валун, ящик, маяк).</summary>
    PointOfInterest = 1,

    /// <summary>Крупный объект участка: руина или поселение.</summary>
    Feature = 2,
}

/// <summary>Кандидат взаимодействия, выбранный для игрока.</summary>
/// <param name="Kind">Тип цели.</param>
/// <param name="Id">Идентификатор точки или <c>ship</c>.</param>
/// <param name="PoiKind">Тип точки (для <see cref="SurfaceInteractKind.Ship"/> — <see cref="SurfacePoiKind.Crystal"/> как заглушка).</param>
/// <param name="X">Координата X, метры.</param>
/// <param name="Z">Координата Z, метры.</param>
/// <param name="Title">Название цели.</param>
/// <param name="Prompt">Подсказка действия без клавиши.</param>
/// <param name="Message">Текст результата взаимодействия.</param>
/// <param name="Collectible">Исчезает ли цель после взаимодействия.</param>
public readonly record struct SurfaceInteractTarget(
    SurfaceInteractKind Kind,
    string Id,
    SurfacePoiKind PoiKind,
    double X,
    double Z,
    string Title,
    string Prompt,
    string Message,
    bool Collectible);

/// <summary>Результат взаимодействия с кандидатом.</summary>
/// <param name="EnterShip">Нужно ли вернуться в корабль (кокпит).</param>
/// <param name="CollectedNow">Точка собрана впервые на этом вызове.</param>
/// <param name="FirstInteraction">Взаимодействие с точкой произошло впервые.</param>
/// <param name="Message">Текст для уведомления игрока.</param>
public readonly record struct SurfaceInteractResult(
    bool EnterShip,
    bool CollectedNow,
    bool FirstInteraction,
    string Message);

/// <summary>Состояние исследования участка: какие точки уже собраны/осмотрены (локально, без снимка мира).</summary>
public sealed class SurfaceSessionState
{
    private readonly HashSet<string> _collected = new(StringComparer.Ordinal);
    private readonly HashSet<string> _inspected = new(StringComparer.Ordinal);

    /// <summary>Идентификаторы собранных (исчезнувших) точек.</summary>
    public IReadOnlySet<string> CollectedIds => _collected;

    /// <summary>Идентификаторы осмотренных/собранных точек.</summary>
    public IReadOnlySet<string> InspectedIds => _inspected;

    /// <summary>Сколько коллекционных находок собрано.</summary>
    public int CollectedCount => _collected.Count;

    /// <summary>Собрана ли точка.</summary>
    /// <param name="id">Идентификатор точки.</param>
    public bool IsCollected(string id) => _collected.Contains(id);

    /// <summary>Осмотрена ли точка (включая собранные).</summary>
    /// <param name="id">Идентификатор точки.</param>
    public bool IsInspected(string id) => _inspected.Contains(id);

    /// <summary>Отмечает точку собранной; возвращает <see langword="true"/>, если это произошло впервые.</summary>
    /// <param name="id">Идентификатор точки.</param>
    public bool MarkCollected(string id)
    {
        _inspected.Add(id);
        return _collected.Add(id);
    }

    /// <summary>Отмечает точку осмотренной; возвращает <see langword="true"/>, если это произошло впервые.</summary>
    /// <param name="id">Идентификатор точки.</param>
    public bool MarkInspected(string id) => _inspected.Add(id);

    /// <summary>Сбрасывает состояние (новая посадка/новая смена).</summary>
    public void Clear()
    {
        _collected.Clear();
        _inspected.Clear();
    }
}

/// <summary>
/// Чистый поиск кандидата взаимодействия рядом с колобком и применение взаимодействия.
/// </summary>
public static class SurfaceInteraction
{
    /// <summary>Зазор у корпуса корабля, в пределах которого доступна посадка в корабль, метры.</summary>
    public const double ShipHullUseMarginMeters = 1.15;

    /// <summary>Идентификатор цели «корабль».</summary>
    public const string ShipId = "ship";

    /// <summary>Находит ближайшую доступную цель взаимодействия рядом с позицией игрока.</summary>
    /// <param name="layout">Участок поверхности.</param>
    /// <param name="state">Состояние собранных/осмотренных точек.</param>
    /// <param name="x">Координата X игрока, метры.</param>
    /// <param name="z">Координата Z игрока, метры.</param>
    public static SurfaceInteractTarget? FindCandidate(SurfaceLayout layout, SurfaceSessionState state, double x, double z)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(state);

        SurfaceInteractTarget? best = null;
        double bestDistance = double.MaxValue;

        double hullDistance = layout.DistanceToShipHull(x, z);
        double hatchDx = x - layout.HatchX;
        double hatchDz = z - layout.HatchZ;
        double hatchDistance = Math.Sqrt((hatchDx * hatchDx) + (hatchDz * hatchDz));
        if (hullDistance <= ShipHullUseMarginMeters || hatchDistance <= layout.HatchRadiusMeters)
        {
            double shipDistance = Math.Min(hullDistance, hatchDistance);
            best = new SurfaceInteractTarget(
                SurfaceInteractKind.Ship,
                ShipId,
                SurfacePoiKind.Crate,
                layout.HatchX,
                layout.HatchZ,
                "«Утренняя Звезда»",
                "Сесть в корабль",
                string.Empty,
                false);
            bestDistance = shipDistance;
        }

        for (int i = 0; i < layout.Points.Count; i++)
        {
            SurfacePointOfInterest point = layout.Points[i];
            if (point.Collectible && state.IsCollected(point.Id))
            {
                continue;
            }

            double dx = x - point.X;
            double dz = z - point.Z;
            double distance = Math.Sqrt((dx * dx) + (dz * dz));
            if (distance > point.InteractRadius || distance >= bestDistance)
            {
                continue;
            }

            bestDistance = distance;
            best = new SurfaceInteractTarget(
                SurfaceInteractKind.PointOfInterest,
                point.Id,
                point.Kind,
                point.X,
                point.Z,
                point.Title,
                point.Prompt,
                point.Message,
                point.Collectible);
        }

        for (int i = 0; i < layout.Features.Count; i++)
        {
            SurfaceFeature feature = layout.Features[i];
            double dx = x - feature.X;
            double dz = z - feature.Z;
            double distance = Math.Sqrt((dx * dx) + (dz * dz));
            if (distance > feature.InteractRadius || distance >= bestDistance)
            {
                continue;
            }

            bestDistance = distance;
            best = new SurfaceInteractTarget(
                SurfaceInteractKind.Feature,
                feature.Id,
                SurfacePoiKind.Beacon,
                feature.X,
                feature.Z,
                feature.Title,
                feature.Prompt,
                feature.Description,
                false);
        }

        return best;
    }

    /// <summary>
    /// Применяет взаимодействие: корабль — сигнал входа; точка — сбор/осмотр; крупный объект —
    /// отметка осмотра. Полный сценарий руин/поселений (лут, реплики, журнал) ведёт
    /// <see cref="SurfaceFeatureSession"/> в представлении.
    /// </summary>
    /// <param name="layout">Участок поверхности.</param>
    /// <param name="state">Состояние исследования (изменяется).</param>
    /// <param name="target">Выбранная цель.</param>
    public static SurfaceInteractResult Interact(
        SurfaceLayout layout,
        SurfaceSessionState state,
        SurfaceInteractTarget target)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(state);
        if (target.Kind == SurfaceInteractKind.Ship)
        {
            return new SurfaceInteractResult(true, false, false, string.Empty);
        }

        if (target.Kind == SurfaceInteractKind.Feature)
        {
            bool firstFeature = state.MarkInspected(target.Id);
            return firstFeature
                ? new SurfaceInteractResult(false, false, true, target.Message)
                : new SurfaceInteractResult(false, false, false, "Здесь уже всё осмотрено.");
        }

        if (target.Collectible)
        {
            bool first = state.MarkCollected(target.Id);
            return first
                ? new SurfaceInteractResult(false, true, true, target.Message)
                : new SurfaceInteractResult(false, false, false, "Образец уже собран.");
        }

        bool firstInspect = state.MarkInspected(target.Id);
        return new SurfaceInteractResult(false, false, firstInspect, target.Message);
    }

    /// <summary>Число коллекционных находок на участке (для счётчика HUD).</summary>
    /// <param name="layout">Участок поверхности.</param>
    public static int TotalCollectibles(SurfaceLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        int total = 0;
        for (int i = 0; i < layout.Points.Count; i++)
        {
            if (layout.Points[i].Collectible)
            {
                total++;
            }
        }

        return total;
    }
}
