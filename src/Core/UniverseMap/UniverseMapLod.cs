using System;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Параметры видимого окна карты мироздания: уровень детализации, радиус и бюджет узлов.
/// </summary>
/// <param name="Level">Минимальный (самый крупный) уровень, который показывается.</param>
/// <param name="VisibleRadiusLy">Радиус видимой области вокруг фокуса, св. лет.</param>
/// <param name="MaxNodes">Максимальное число узлов, возвращаемых выборкой.</param>
public readonly record struct UniverseMapView(UniverseMapLevel Level, double VisibleRadiusLy, int MaxNodes)
{
    /// <summary>Создаёт окно по видимому радиусу: уровень LOD подбирается автоматически.</summary>
    /// <param name="visibleRadiusLy">Видимый радиус, св. лет (нечисловые и отрицательные значения прижимаются).</param>
    /// <param name="maxNodes">Бюджет узлов (не меньше 1).</param>
    /// <returns>Детерминированное описание окна карты.</returns>
    public static UniverseMapView FromRadius(double visibleRadiusLy, int maxNodes = UniverseMapConfig.MaxVisibleNodes)
    {
        double radius = UniverseMapLod.SanitizeRadius(visibleRadiusLy);
        return new UniverseMapView(UniverseMapLod.SelectLevel(radius), radius, SanitizeBudget(maxNodes));
    }

    /// <summary>Создаёт окно для заданного уровня LOD с типовым радиусом и бюджетом.</summary>
    /// <param name="level">Уровень масштаба карты.</param>
    /// <param name="maxNodes">Бюджет узлов; 0 и меньше — типовой бюджет уровня.</param>
    /// <returns>Детерминированное описание окна карты.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="level"/> не является известным уровнем.</exception>
    public static UniverseMapView ForLevel(UniverseMapLevel level, int maxNodes = 0)
    {
        double radius = UniverseMapLod.RadiusForLevel(level);
        int budget = maxNodes > 0 ? maxNodes : UniverseMapLod.NodeBudgetForLevel(level);
        return new UniverseMapView(level, radius, budget);
    }

    private static int SanitizeBudget(int maxNodes) => maxNodes < 1 ? 1 : maxNodes;
}

/// <summary>
/// LOD/зум карты мироздания: выбор уровня детализации по видимому радиусу и обратное отображение.
/// </summary>
/// <remarks>
/// Правила чисто детерминированные и не зависят от разрешения экрана: уровень выбирается только
/// по видимому радиусу в световых годах. Порог «не больше» включителен: радиус ровно
/// <see cref="UniverseMapConfig.LocalStarsZoomLy"/> даёт уровень <see cref="UniverseMapLevel.LocalStars"/>.
/// </remarks>
public static class UniverseMapLod
{
    private const double MinRadiusLy = 0.001;

    /// <summary>Прижимает видимый радиус к допустимому диапазону [0.001; <see cref="UniverseMapConfig.UniverseRadiusLy"/>].</summary>
    /// <param name="visibleRadiusLy">Исходный радиус, св. лет.</param>
    /// <returns>Конечный радиус, св. лет.</returns>
    public static double SanitizeRadius(double visibleRadiusLy)
    {
        if (double.IsNaN(visibleRadiusLy) || visibleRadiusLy < MinRadiusLy)
        {
            return MinRadiusLy;
        }

        return double.IsPositiveInfinity(visibleRadiusLy) || visibleRadiusLy > UniverseMapConfig.UniverseRadiusLy
            ? UniverseMapConfig.UniverseRadiusLy
            : visibleRadiusLy;
    }

    /// <summary>Выбирает уровень детализации по видимому радиусу.</summary>
    /// <param name="visibleRadiusLy">Видимый радиус, св. лет.</param>
    /// <returns>Уровень LOD карты.</returns>
    public static UniverseMapLevel SelectLevel(double visibleRadiusLy)
    {
        double radius = SanitizeRadius(visibleRadiusLy);
        if (radius <= UniverseMapConfig.SystemZoomLy)
        {
            return UniverseMapLevel.System;
        }

        if (radius <= UniverseMapConfig.LocalStarsZoomLy)
        {
            return UniverseMapLevel.LocalStars;
        }

        if (radius <= UniverseMapConfig.GalaxyZoomLy)
        {
            return UniverseMapLevel.Galaxy;
        }

        if (radius <= UniverseMapConfig.GroupZoomLy)
        {
            return UniverseMapLevel.LocalGroup;
        }

        if (radius <= UniverseMapConfig.ClusterZoomLy)
        {
            return UniverseMapLevel.Clusters;
        }

        return UniverseMapLevel.Universe;
    }

    /// <summary>Типовой видимый радиус для уровня детализации.</summary>
    /// <param name="level">Уровень масштаба карты.</param>
    /// <returns>Видимый радиус, св. лет.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень неизвестен.</exception>
    public static double RadiusForLevel(UniverseMapLevel level) => level switch
    {
        UniverseMapLevel.Universe => UniverseMapConfig.UniverseRadiusLy,
        UniverseMapLevel.Clusters => UniverseMapConfig.ClusterZoomLy,
        UniverseMapLevel.LocalGroup => UniverseMapConfig.GroupZoomLy,
        UniverseMapLevel.Galaxy => UniverseMapConfig.GalaxyZoomLy,
        UniverseMapLevel.LocalStars => UniverseMapConfig.LocalStarsZoomLy,
        UniverseMapLevel.System => UniverseMapConfig.SystemZoomLy,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Неизвестный уровень карты мироздания."),
    };

    /// <summary>Типовой бюджет узлов для уровня детализации (для будущей карты/стриминга).</summary>
    /// <param name="level">Уровень масштаба карты.</param>
    /// <returns>Максимальное число видимых узлов.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если уровень неизвестен.</exception>
    public static int NodeBudgetForLevel(UniverseMapLevel level) => level switch
    {
        UniverseMapLevel.Universe => UniverseMapConfig.MaxVisibleNodes,
        UniverseMapLevel.Clusters => UniverseMapConfig.MaxVisibleNodes,
        UniverseMapLevel.LocalGroup => UniverseMapConfig.MaxVisibleNodes,
        UniverseMapLevel.Galaxy => UniverseMapConfig.MaxVisibleNodes,
        UniverseMapLevel.LocalStars => 128,
        UniverseMapLevel.System => 16,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Неизвестный уровень карты мироздания."),
    };
}
