using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>Точка геометрии рамы кокпита в логических пикселях кадра 640×480.</summary>
/// <param name="X">Координата X.</param>
/// <param name="Y">Координата Y.</param>
public readonly record struct CockpitPoint(float X, float Y);

/// <summary>
/// Готовая геометрия процедурной рамы кокпита: верхняя балка, скошенные лобовые пилоны,
/// внутренние кромки и козырёк над приборной панелью.
/// </summary>
/// <remarks>
/// Все точки заданы в координатах фактического кадра (640×480 или его растянутого отображения),
/// поэтому рама всегда доходит до краёв окна. Массивы неизменяемы после создания.
/// </remarks>
public sealed class CockpitFrameShape
{
    /// <summary>Создаёт геометрию рамы кокпита.</summary>
    /// <param name="width">Ширина кадра, px.</param>
    /// <param name="height">Высота кадра, px.</param>
    /// <param name="dashboardTop">Верхняя граница приборной панели, px.</param>
    /// <param name="topBarHeight">Высота верхней балки фонаря, px.</param>
    /// <param name="visorHeight">Высота козырька над панелью, px.</param>
    /// <param name="visorTop">Верхняя граница козырька, px.</param>
    /// <param name="leftPillar">Полигон левого пилона (5 точек).</param>
    /// <param name="rightPillar">Полигон правого пилона (5 точек).</param>
    public CockpitFrameShape(
        float width,
        float height,
        float dashboardTop,
        float topBarHeight,
        float visorHeight,
        float visorTop,
        IReadOnlyList<CockpitPoint> leftPillar,
        IReadOnlyList<CockpitPoint> rightPillar)
    {
        Width = width;
        Height = height;
        DashboardTop = dashboardTop;
        TopBarHeight = topBarHeight;
        VisorHeight = visorHeight;
        VisorTop = visorTop;
        LeftPillar = leftPillar;
        RightPillar = rightPillar;
    }

    /// <summary>Ширина кадра, px.</summary>
    public float Width { get; }

    /// <summary>Высота кадра, px.</summary>
    public float Height { get; }

    /// <summary>Верхняя граница приборной панели, px.</summary>
    public float DashboardTop { get; }

    /// <summary>Высота верхней балки фонаря, px.</summary>
    public float TopBarHeight { get; }

    /// <summary>Высота козырька над приборной панелью, px.</summary>
    public float VisorHeight { get; }

    /// <summary>Верхняя граница козырька, px.</summary>
    public float VisorTop { get; }

    /// <summary>Полигон левого лобового пилона (5 точек, по часовой стрелке).</summary>
    public IReadOnlyList<CockpitPoint> LeftPillar { get; }

    /// <summary>Полигон правого лобового пилона (5 точек, по часовой стрелке).</summary>
    public IReadOnlyList<CockpitPoint> RightPillar { get; }
}

/// <summary>
/// Чистая геометрия рамы кокпита: одни и те же формулы для отрисовки и unit-тестов раскладки.
/// </summary>
/// <remarks>
/// Рама рисуется в координатах кадра HUD (640×480), который полётный HUD растягивает на всё окно
/// по выбранному режиму экрана. Поэтому пилоны всегда начинаются у x = 0 и заканчиваются у
/// x = ширины кадра, а приборная панель прижата к нижней границе.
/// </remarks>
public static class CockpitFrameLayout
{
    /// <summary>Высота приборной панели внизу кадра, px.</summary>
    public const float DashboardHeight = 104f;

    /// <summary>Максимальная высота верхней балки фонаря, px.</summary>
    private const float TopBarMaxHeight = 20f;

    /// <summary>Максимальная высота козырька над панелью, px.</summary>
    private const float VisorMaxHeight = 14f;

    /// <summary>Ширина лобового пилона у верха кадра, px (не больше 13% ширины).</summary>
    private const float PillarTopWidth = 78f;

    /// <summary>Ширина лобового пилона у приборной панели, px (не больше 9% ширины).</summary>
    private const float PillarBottomWidth = 56f;

    /// <summary>Горизонтальный излом кромки пилона, px.</summary>
    private const float PillarBend = 26f;

    /// <summary>Высота излома кромки пилона как доля высоты кадра.</summary>
    private const float PillarBendHeightRatio = 0.30f;

    /// <summary>Считает геометрию рамы под фактический кадр.</summary>
    /// <param name="width">Ширина кадра, px (неположительная даёт пустую раму).</param>
    /// <param name="height">Высота кадра, px (неположительная даёт пустую раму).</param>
    /// <returns>Геометрия рамы; для неположительного кадра — пустые полигоны.</returns>
    public static CockpitFrameShape Compute(float width, float height)
    {
        if (!(width > 0f) || !(height > 0f) || !float.IsFinite(width) || !float.IsFinite(height))
        {
            return new CockpitFrameShape(0f, 0f, 0f, 0f, 0f, 0f, Array.Empty<CockpitPoint>(), Array.Empty<CockpitPoint>());
        }

        // Панель занимает низ кадра, но на крошечном кадре не поднимается выше середины.
        float dashboardTop = Math.Max(height * 0.5f, height - DashboardHeight);
        float topBarHeight = Math.Min(TopBarMaxHeight, height * 0.06f);
        float visorHeight = Math.Min(VisorMaxHeight, height * 0.04f);
        float visorTop = dashboardTop - visorHeight;

        float pillarTop = Math.Min(PillarTopWidth, width * 0.13f);
        float pillarBottom = Math.Min(PillarBottomWidth, width * 0.09f);
        float bendY = height * PillarBendHeightRatio;

        var left = new[]
        {
            new CockpitPoint(0f, 0f),
            new CockpitPoint(pillarTop, 0f),
            new CockpitPoint(pillarTop + PillarBend, bendY),
            new CockpitPoint(pillarBottom, dashboardTop),
            new CockpitPoint(0f, dashboardTop),
        };
        var right = new[]
        {
            new CockpitPoint(width, 0f),
            new CockpitPoint(width - pillarTop, 0f),
            new CockpitPoint(width - pillarTop - PillarBend, bendY),
            new CockpitPoint(width - pillarBottom, dashboardTop),
            new CockpitPoint(width, dashboardTop),
        };

        return new CockpitFrameShape(
            width,
            height,
            dashboardTop,
            topBarHeight,
            visorHeight,
            visorTop,
            left,
            right);
    }
}