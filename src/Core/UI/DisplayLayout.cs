using System;

namespace DarkSpace.Core.UI;

/// <summary>Прямоугольник в физических пикселях окна.</summary>
/// <param name="X">Левая граница, px (может быть отрицательной при обрезке).</param>
/// <param name="Y">Верхняя граница, px (может быть отрицательной при обрезке).</param>
/// <param name="Width">Ширина, px.</param>
/// <param name="Height">Высота, px.</param>
public readonly record struct DisplayViewportRect(double X, double Y, double Width, double Height)
{
    /// <summary>Правая граница, px.</summary>
    public double Right => X + Width;

    /// <summary>Нижняя граница, px.</summary>
    public double Bottom => Y + Height;

    /// <summary>true, если прямоугольник вырожден.</summary>
    public bool IsEmpty => Width <= 0.0 || Height <= 0.0;
}

/// <summary>Точка в координатах окна или логического viewport (без зависимости от Godot).</summary>
/// <param name="X">Координата X.</param>
/// <param name="Y">Координата Y.</param>
public readonly record struct DisplayPoint(double X, double Y);

/// <summary>
/// Результат вписывания базового кадра в окно: положение содержимого, масштаб и логический
/// размер viewport.
/// </summary>
/// <param name="Content">Прямоугольник содержимого в пикселях окна (центрирован, может обрезаться).</param>
/// <param name="WindowWidth">Ширина окна, px.</param>
/// <param name="WindowHeight">Высота окна, px.</param>
/// <param name="ScaleX">Горизонтальный масштаб окно → viewport.</param>
/// <param name="ScaleY">Вертикальный масштаб окно → viewport.</param>
/// <param name="ViewportWidth">Логическая ширина viewport (в базовых пикселях).</param>
/// <param name="ViewportHeight">Логическая высота viewport (в базовых пикселях).</param>
public readonly record struct DisplayLayoutResult(
    DisplayViewportRect Content,
    int WindowWidth,
    int WindowHeight,
    double ScaleX,
    double ScaleY,
    double ViewportWidth,
    double ViewportHeight)
{
    /// <summary>Суммарная толщина видимых боковых полос (pillarbox), px.</summary>
    public double PillarboxWidth => Math.Max(0.0, Content.X) + Math.Max(0.0, WindowWidth - Content.Right);

    /// <summary>Суммарная толщина видимых полос сверху/снизу (letterbox), px.</summary>
    public double LetterboxHeight => Math.Max(0.0, Content.Y) + Math.Max(0.0, WindowHeight - Content.Bottom);

    /// <summary>true, если есть видимые чёрные полосы хотя бы с одной стороны.</summary>
    public bool HasBars => PillarboxWidth > 0.001 || LetterboxHeight > 0.001;

    /// <summary>true, если содержимое выходит за окно и обрезается.</summary>
    public bool IsCropped => Content.Width > WindowWidth + 0.001 || Content.Height > WindowHeight + 0.001;

    /// <summary>true, если масштаб по осям одинаковый (пропорции сохранены).</summary>
    public bool IsUniformScale => Math.Abs(ScaleX - ScaleY) < 1e-9;
}

/// <summary>
/// Чистая математика вписывания кадра 640×480 в окно произвольного размера: полосы
/// (letterbox/pillarbox), целочисленный масштаб и пересчёт координат мыши.
/// </summary>
/// <remarks>
/// Повторяет семантику Godot <c>content_scale_aspect</c>:
/// <see cref="DisplayStretchAspect.Keep"/> вписывает целиком, <see cref="DisplayStretchAspect.KeepWidth"/>
/// и <see cref="DisplayStretchAspect.KeepHeight"/> обрезают лишнее, <see cref="DisplayStretchAspect.Expand"/>
/// расширяет логический viewport, <see cref="DisplayStretchAspect.Ignore"/> растягивает без пропорций.
/// Целочисленный режим округляет масштаб вниз до целого (минимум 1) — UI остаётся пиксель-перфектным.
/// </remarks>
public static class DisplayLayout
{
    /// <summary>Допуск сравнения координат, px.</summary>
    public const double Epsilon = 0.001;

    /// <summary>Вычисляет раскладку для произвольного базового размера.</summary>
    /// <param name="baseWidth">Ширина базового кадра, px (&gt; 0).</param>
    /// <param name="baseHeight">Высота базового кадра, px (&gt; 0).</param>
    /// <param name="windowWidth">Ширина окна, px (значение не больше 0 трактуется как 1).</param>
    /// <param name="windowHeight">Высота окна, px (значение не больше 0 трактуется как 1).</param>
    /// <param name="aspect">Режим вписывания.</param>
    /// <param name="integerScale">true — целочисленный (пиксель-перфектный) масштаб.</param>
    /// <exception cref="ArgumentOutOfRangeException">Базовый размер не положительный.</exception>
    public static DisplayLayoutResult Compute(
        int baseWidth,
        int baseHeight,
        int windowWidth,
        int windowHeight,
        DisplayStretchAspect aspect,
        bool integerScale)
    {
        if (baseWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseWidth), baseWidth, "Базовая ширина должна быть положительной.");
        }

        if (baseHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseHeight), baseHeight, "Базовая высота должна быть положительной.");
        }

        int windowW = Math.Max(1, windowWidth);
        int windowH = Math.Max(1, windowHeight);
        double baseW = baseWidth;
        double baseH = baseHeight;

        if (aspect == DisplayStretchAspect.Ignore)
        {
            // Растяжение без сохранения пропорций: оси считаются независимо.
            return new DisplayLayoutResult(
                new DisplayViewportRect(0.0, 0.0, windowW, windowH),
                windowW,
                windowH,
                windowW / baseW,
                windowH / baseH,
                baseW,
                baseH);
        }

        if (aspect == DisplayStretchAspect.Expand)
        {
            // Полос нет: масштаб по меньшей оси, логический viewport расширяется до окна.
            double expandScale = IntegerOrFractional(Math.Min(windowW / baseW, windowH / baseH), integerScale);
            return new DisplayLayoutResult(
                new DisplayViewportRect(0.0, 0.0, windowW, windowH),
                windowW,
                windowH,
                expandScale,
                expandScale,
                windowW / expandScale,
                windowH / expandScale);
        }

        double scale;
        if (aspect == DisplayStretchAspect.KeepWidth)
        {
            scale = IntegerOrFractional(windowW / baseW, integerScale);
        }
        else if (aspect == DisplayStretchAspect.KeepHeight)
        {
            scale = IntegerOrFractional(windowH / baseH, integerScale);
        }
        else
        {
            scale = IntegerOrFractional(Math.Min(windowW / baseW, windowH / baseH), integerScale);
        }

        double contentWidth = baseW * scale;
        double contentHeight = baseH * scale;
        return new DisplayLayoutResult(
            new DisplayViewportRect(
                (windowW - contentWidth) / 2.0,
                (windowH - contentHeight) / 2.0,
                contentWidth,
                contentHeight),
            windowW,
            windowH,
            scale,
            scale,
            baseW,
            baseH);
    }

    /// <summary>Вычисляет раскладку для стандартного кадра 640×480.</summary>
    /// <param name="windowWidth">Ширина окна, px.</param>
    /// <param name="windowHeight">Высота окна, px.</param>
    /// <param name="aspect">Режим вписывания (по умолчанию <see cref="DisplayStretchAspect.Keep"/>).</param>
    /// <param name="integerScale">true — пиксель-перфектный целочисленный масштаб.</param>
    public static DisplayLayoutResult ComputeDefault(
        int windowWidth,
        int windowHeight,
        DisplayStretchAspect aspect = DisplayStretchAspect.Keep,
        bool integerScale = true)
        => Compute(DisplaySettings.BaseWidth, DisplaySettings.BaseHeight, windowWidth, windowHeight, aspect, integerScale);

    /// <summary>
    /// Вычисляет раскладку по настройкам экрана: учитывает режим подгонки
    /// (<see cref="DisplayScaleMode"/>), ось растяжения и целочисленность.
    /// </summary>
    /// <param name="settings">Настройки экрана (не изменяются).</param>
    /// <param name="windowWidth">Ширина окна/экрана, px.</param>
    /// <param name="windowHeight">Высота окна/экрана, px.</param>
    /// <exception cref="ArgumentNullException">Настройки не переданы.</exception>
    public static DisplayLayoutResult ComputeForSettings(DisplaySettings settings, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return ComputeDefault(
            windowWidth,
            windowHeight,
            settings.ResolveAspect(windowWidth, windowHeight),
            settings.ResolveIntegerScale());
    }

    /// <summary>Переводит точку окна в координаты логического viewport (учёт полос и масштаба).</summary>
    /// <param name="layout">Раскладка окна.</param>
    /// <param name="windowX">X в пикселях окна.</param>
    /// <param name="windowY">Y в пикселях окна.</param>
    /// <returns>Точка в координатах viewport.</returns>
    public static DisplayPoint WindowToViewport(DisplayLayoutResult layout, double windowX, double windowY)
        => new((windowX - layout.Content.X) / layout.ScaleX, (windowY - layout.Content.Y) / layout.ScaleY);

    /// <summary>Переводит точку логического viewport в координаты окна (обратное к <see cref="WindowToViewport"/>).</summary>
    /// <param name="layout">Раскладка окна.</param>
    /// <param name="viewportX">X в координатах viewport.</param>
    /// <param name="viewportY">Y в координатах viewport.</param>
    /// <returns>Точка в пикселях окна.</returns>
    public static DisplayPoint ViewportToWindow(DisplayLayoutResult layout, double viewportX, double viewportY)
        => new(layout.Content.X + viewportX * layout.ScaleX, layout.Content.Y + viewportY * layout.ScaleY);

    /// <summary>true, если точка окна попадает в область содержимого (не в чёрную полосу).</summary>
    /// <param name="layout">Раскладка окна.</param>
    /// <param name="windowX">X в пикселях окна.</param>
    /// <param name="windowY">Y в пикселях окна.</param>
    public static bool ContainsWindowPoint(DisplayLayoutResult layout, double windowX, double windowY)
        => windowX >= layout.Content.X - Epsilon
            && windowX <= layout.Content.Right + Epsilon
            && windowY >= layout.Content.Y - Epsilon
            && windowY <= layout.Content.Bottom + Epsilon;

    private static double IntegerOrFractional(double scale, bool integerScale)
    {
        if (!double.IsFinite(scale) || scale <= 0.0)
        {
            return 1.0;
        }

        return integerScale ? Math.Max(1.0, Math.Floor(scale)) : scale;
    }
}
