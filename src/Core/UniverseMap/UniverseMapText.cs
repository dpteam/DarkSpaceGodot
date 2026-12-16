using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.UniverseMap;

/// <summary>Краткая сводка маршрута для информационной панели карты мироздания.</summary>
/// <param name="IsFeasible">Маршрут выполним при текущих характеристиках.</param>
/// <param name="Headline">Одна строка-вердикт («можно» или «нельзя» с причиной).</param>
/// <param name="Reason">Причина отказа из <see cref="RouteDenialReason"/> (пустая при успехе).</param>
/// <param name="Details">Строки деталей: участки маршрута, время, топливо, риск.</param>
public sealed record UniverseRouteSummary(
    bool IsFeasible,
    string Headline,
    string Reason,
    IReadOnlyList<string> Details);

/// <summary>
/// Форматирование чисел и текстов карты мироздания для интерфейса: дистанции, ETA, топливо, риск,
/// уровни, причины отказа и сводка маршрута.
/// </summary>
/// <remarks>
/// Все строки культура-инвариантны (десятичный разделитель — точка) и детерминированы: одинаковые
/// числа всегда дают одинаковый текст. Это важно и для тестов, и для кроссплатформенной сборки,
/// где системная локаль может быть русской.
/// </remarks>
public static class UniverseMapText
{
    /// <summary>Предел числа строк участков в сводке маршрута.</summary>
    public const int MaxRouteLegLines = 6;

    private const double ThousandLy = 1_000.0;
    private const double MillionLy = 1_000_000.0;

    /// <summary>Форматирует расстояние в световых годах человекочитаемо.</summary>
    /// <param name="lightYears">Расстояние, св. лет (отрицательные и NaN трактуются как 0).</param>
    /// <returns>Строка вида «0.83 св. лет», «12 св. лет», «1.5 тыс. св. лет», «2.5 млн св. лет».</returns>
    public static string Distance(double lightYears)
    {
        double value = double.IsNaN(lightYears) || lightYears < 0.0 ? 0.0 : lightYears;
        if (value < 10.0)
        {
            return Number(value, "0.##") + " св. лет";
        }

        if (value < ThousandLy)
        {
            return Number(value, "0.#") + " св. лет";
        }

        return value < MillionLy
            ? Number(value / ThousandLy, "0.##") + " тыс. св. лет"
            : Number(value / MillionLy, "0.##") + " млн св. лет";
    }

    /// <summary>Форматирует время маршрута в игровых секундах.</summary>
    /// <param name="seconds">Время, игровые секунды (отрицательные и NaN трактуются как 0).</param>
    /// <returns>Строка вида «45 с», «3 мин 20 с», «2 ч 05 мин», «3 сут 4 ч».</returns>
    public static string Eta(double seconds)
    {
        double value = double.IsNaN(seconds) || seconds < 0.0 ? 0.0 : seconds;
        if (value < 60.0)
        {
            return Number(Math.Round(value), "0") + " с";
        }

        if (value < 3_600.0)
        {
            int total = (int)Math.Round(value);
            int minutes = total / 60;
            int rest = total % 60;
            return Number(minutes, "0") + " мин " + Number(rest, "00") + " с";
        }

        if (value < 86_400.0)
        {
            int total = (int)Math.Round(value);
            int hours = total / 3_600;
            int minutes = (total % 3_600) / 60;
            return Number(hours, "0") + " ч " + Number(minutes, "00") + " мин";
        }

        int daysTotal = (int)Math.Round(value);
        int days = daysTotal / 86_400;
        int hoursRest = (daysTotal % 86_400) / 3_600;
        return Number(days, "0") + " сут " + Number(hoursRest, "0") + " ч";
    }

    /// <summary>Форматирует расход топлива в условных единицах.</summary>
    /// <param name="fuel">Топливо, условные единицы (отрицательные и NaN трактуются как 0).</param>
    /// <returns>Строка вида «34 ед.».</returns>
    public static string Fuel(double fuel)
    {
        double value = double.IsNaN(fuel) || fuel < 0.0 ? 0.0 : fuel;
        return (value < 100.0 ? Number(value, "0.#") : Number(value, "0")) + " ед.";
    }

    /// <summary>Форматирует риск маршрута в процентах.</summary>
    /// <param name="risk">Риск в диапазоне [0; 1] (значения вне диапазона прижимаются).</param>
    /// <returns>Строка вида «4.2%».</returns>
    public static string Risk(double risk)
    {
        double value = double.IsNaN(risk) ? 0.0 : Math.Clamp(risk, 0.0, 1.0);
        return Number(value * 100.0, "0.##") + "%";
    }

    /// <summary>Русское название уровня масштаба карты.</summary>
    /// <param name="level">Уровень масштаба.</param>
    /// <returns>Название для заголовка и легенды.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень неизвестен.</exception>
    public static string Level(UniverseMapLevel level) => level switch
    {
        UniverseMapLevel.Universe => "вселенная",
        UniverseMapLevel.Clusters => "скопления",
        UniverseMapLevel.LocalGroup => "местные группы",
        UniverseMapLevel.Galaxy => "галактики",
        UniverseMapLevel.LocalStars => "окрестности звёзд",
        UniverseMapLevel.System => "системы",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Неизвестный уровень карты мироздания."),
    };

    /// <summary>Русское название типа узла.</summary>
    /// <param name="kind">Тип узла.</param>
    /// <returns>Название в именительном падеже.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип узла неизвестен.</exception>
    public static string Kind(UniverseNodeKind kind) => kind switch
    {
        UniverseNodeKind.Universe => "вселенная",
        UniverseNodeKind.Cluster => "скопление",
        UniverseNodeKind.LocalGroup => "местная группа",
        UniverseNodeKind.Galaxy => "галактика",
        UniverseNodeKind.LocalStars => "окрестности звезды",
        UniverseNodeKind.Star => "звезда",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип узла карты."),
    };

    /// <summary>Короткая причина отказа (для строки статуса цели).</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <returns>Короткий текст без вводной фразы.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если причина неизвестна.</exception>
    public static string Denial(RouteDenialReason reason) => reason switch
    {
        RouteDenialReason.None => "доступно",
        RouteDenialReason.SameNode => "цель совпадает с текущим узлом",
        RouteDenialReason.UnknownNode => "узел не найден",
        RouteDenialReason.TechLocked => "нужна технология выше",
        RouteDenialReason.NoPath => "нет пути",
        RouteDenialReason.RangeExceeded => "дальность прыжка мала",
        RouteDenialReason.FuelInsufficient => "не хватает топлива",
        RouteDenialReason.TimeExceeded => "дольше лимита времени",
        RouteDenialReason.RiskTooHigh => "риск выше допустимого",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Неизвестная причина отказа."),
    };

    /// <summary>Строка статуса цели «куда можно, а куда пока нет».</summary>
    /// <param name="status">Статус цели из <see cref="UniverseRoutePlanner.Reachable"/>.</param>
    /// <returns>Строка вида «✓ 1 прыжок · 1 мин 20 с · 12 ед.» или «× не хватает топлива».</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="status"/> равен <see langword="null"/>.</exception>
    public static string Status(UniverseDestinationStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        if (!status.IsReachable)
        {
            return "× " + Denial(status.DenialReason);
        }

        return "✓ " + Distance(status.DistanceLy)
            + " · " + Eta(status.EtaSeconds)
            + " · " + Fuel(status.FuelCost);
    }

    /// <summary>
    /// Компактная строка цели для списка «куда можно, а куда пока нет» в информационной колонке.
    /// </summary>
    /// <param name="status">Статус цели.</param>
    /// <returns>
    /// Строка вида «✓ «Вега» · 12 св. лет» для достижимой цели или «× «Вега» · не хватает топлива».
    /// </returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="status"/> равен <see langword="null"/>.</exception>
    public static string TargetLine(UniverseDestinationStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        string mark = status.IsReachable ? "✓" : "×";
        string tail = status.IsReachable
            ? Distance(status.DistanceLy) + " · " + Eta(status.EtaSeconds)
            : Denial(status.DenialReason);
        return mark + " «" + status.Name + "» · " + tail;
    }

    /// <summary>Строит сводку маршрута для информационной панели (вердикт, причина, детали).</summary>
    /// <param name="plan">План маршрута из <see cref="UniverseRoutePlanner.Plan"/>.</param>
    /// <returns>Сводка с готовыми строками интерфейса.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static UniverseRouteSummary DescribePlan(UniverseRoutePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var details = new List<string>();
        if (plan.Route is not { } route)
        {
            details.Add("причина: " + Denial(plan.DenialReason));
            details.Add("технология: " + UniverseRouteRules.DescribeTech(plan.Capability.Tech));
            return new UniverseRouteSummary(
                false,
                "НЕЛЬЗЯ: " + Denial(plan.DenialReason),
                Denial(plan.DenialReason),
                details);
        }

        details.Add("участков: " + Number(route.Legs.Count, "0")
            + " · прыжков: " + Number(route.JumpCount, "0"));
        details.Add("дистанция: " + Distance(route.DistanceLy));
        details.Add("время: " + Eta(route.EtaSeconds) + " · топливо: " + Fuel(route.FuelCost));
        details.Add("риск: " + Risk(route.Risk) + " · лимит: " + Risk(plan.Capability.MaxRisk));

        int legs = Math.Min(route.Legs.Count, MaxRouteLegLines);
        for (int i = 0; i < legs; i++)
        {
            UniverseRouteLeg leg = route.Legs[i];
            details.Add(Number(i + 1, "0") + ". " + LegKind(leg.Kind) + ": " + Distance(leg.DistanceLy)
                + " · " + Number(leg.Jumps, "0") + " прыжк.");
        }

        if (route.Legs.Count > legs)
        {
            details.Add("… ещё участков: " + Number(route.Legs.Count - legs, "0"));
        }

        return new UniverseRouteSummary(
            true,
            "МОЖНО: " + Distance(route.DistanceLy) + " · " + Eta(route.EtaSeconds) + " · риск " + Risk(route.Risk),
            string.Empty,
            details);
    }

    /// <summary>Короткое название типа участка маршрута.</summary>
    /// <param name="kind">Тип участка.</param>
    /// <returns>Название для сводки маршрута.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип участка неизвестен.</exception>
    public static string LegKind(UniverseRouteLegKind kind) => kind switch
    {
        UniverseRouteLegKind.LocalStar => "локальный переход",
        UniverseRouteLegKind.Interstellar => "межзвёздный",
        UniverseRouteLegKind.Hierarchy => "иерархический",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип участка маршрута."),
    };

    /// <summary>Форматирует координаты узла в абсолютной системе карты.</summary>
    /// <param name="position">Позиция, св. лет.</param>
    /// <returns>Строка вида «X 12.3 · Y -4.5 · Z 0.2».</returns>
    public static string Coordinates(Vector3D position)
        => "X " + Number(position.X, "0.#") + " · Y " + Number(position.Y, "0.#")
           + " · Z " + Number(position.Z, "0.#");

    /// <summary>Число в инвариантной культуре с заданным форматом.</summary>
    /// <param name="value">Значение.</param>
    /// <param name="format">Строка формата .NET.</param>
    /// <returns>Текст без зависимости от системной локали.</returns>
    public static string Number(double value, string format)
        => value.ToString(format, CultureInfo.InvariantCulture);
}