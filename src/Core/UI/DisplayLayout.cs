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
/// Результат вписывания базового кадра 640×480 в окно: положение содержимого, масштаб,
/// логический размер viewport и положение кадра 640×480 внутри этого viewport.
/// </summary>
/// <param name="Content">Прямоугольник содержимого в пикселях окна (центрирован, может обрезаться).</param>
/// <param name="WindowWidth">Ширина окна, px.</param>
/// <param name="WindowHeight">Высота окна, px.</param>
/// <param name="ScaleX">Горизонтальный масштаб кадр → окно (px окна на 1 px кадра).</param>
/// <param name="ScaleY">Вертикальный масштаб кадр → окно (px окна на 1 px кадра).</param>
/// <param name="ViewportWidth">Логическая ширина viewport (то, что видят Control-ы).</param>
/// <param name="ViewportHeight">Логическая высота viewport.</param>
/// <param name="DesignScale">Масштаб кадра 640×480 внутри логического viewport (0 &lt; s ≤ 1).</param>
/// <param name="DesignX">Левый край кадра 640×480 в логических px (центрирован).</param>
/// <param name="DesignY">Верхний край кадра 640×480 в логических px (центрирован).</param>
public readonly record struct DisplayLayoutResult(
    DisplayViewportRect Content,
    int WindowWidth,
    int WindowHeight,
    double ScaleX,
    double ScaleY,
    double ViewportWidth,
    double ViewportHeight,
    double DesignScale,
    double DesignX,
    double DesignY)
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

    /// <summary>Кадр 640×480 в логических координатах viewport.</summary>
    public DisplayViewportRect DesignFrame
        => new(DesignX, DesignY, DisplaySettings.BaseWidth * DesignScale, DisplaySettings.BaseHeight * DesignScale);

    /// <summary>Видимый (не обрезанный краем viewport) кусок кадра в координатах самого кадра.</summary>
    /// <remarks>Для всех режимов Godot кадр вписывается целиком, поэтому обычно совпадает с 0..640×0..480.</remarks>
    public DisplayViewportRect SafeDesignRect
    {
        get
        {
            double left = Math.Max(0.0, -DesignX / Math.Max(DesignScale, 1e-9));
            double top = Math.Max(0.0, -DesignY / Math.Max(DesignScale, 1e-9));
            double right = Math.Min(DisplaySettings.BaseWidth, (ViewportWidth - DesignX) / Math.Max(DesignScale, 1e-9));
            double bottom = Math.Min(DisplaySettings.BaseHeight, (ViewportHeight - DesignY) / Math.Max(DesignScale, 1e-9));
            return new DisplayViewportRect(left, top, Math.Max(0.0, right - left), Math.Max(0.0, bottom - top));
        }
    }
}

/// <summary>
/// Чистая математика вписывания кадра 640×480 в окно произвольного размера: полосы
/// (letterbox/pillarbox), целочисленный масштаб, логический viewport и пересчёт координат мыши.
/// </summary>
/// <remarks>
/// <para>
/// Повторяет <c>Window::_update_viewport_size</c> Godot 4 для <c>canvas_items</c>: то же
/// разбиение <c>Keep</c>/<c>KeepWidth</c>/<c>KeepHeight</c>/<c>Expand</c>/<c>Ignore</c>, тот же
/// целочисленный масштаб (минимум 1) и тот же <c>content_scale_factor</c>. Важное следствие:
/// <b>кадр никогда не обрезается</b> — Godot либо добавляет поля (<c>Keep</c>), либо расширяет
/// логический viewport (<c>Expand</c>/<c>KeepWidth</c>/<c>KeepHeight</c>), либо растягивает кадр
/// (<c>Ignore</c>). Раскладка UI считается по логическому viewport, а не по окну.
/// </para>
/// <para>
/// Кадр 640×480 центрируется внутри логического viewport с масштабом не больше 1
/// (<see cref="DisplayLayoutResult.DesignScale"/>): при «растянутом» viewport интерфейс остаётся
/// пиксель-в-пиксель по центру, а при уменьшенном (масштаб UI &gt; 100%) ужимается целиком, чтобы
/// ни одна панель не уехала за край. Мышь пересчитывается через
/// <see cref="WindowToViewport"/> / <see cref="ViewportToWindow"/> с учётом полей и этого кадра.
/// </para>
/// </remarks>
public static class DisplayLayout
{
    /// <summary>Допуск сравнения координат, px.</summary>
    public const double Epsilon = 0.001;

    /// <summary>Допуск сравнения соотношений сторон.</summary>
    private const double AspectEpsilon = 1e-6;

    /// <summary>Вычисляет раскладку для произвольного базового размера.</summary>
    /// <param name="baseWidth">Ширина базового кадра, px (&gt; 0).</param>
    /// <param name="baseHeight">Высота базового кадра, px (&gt; 0).</param>
    /// <param name="windowWidth">Ширина окна, px (значение не больше 0 трактуется как 1).</param>
    /// <param name="windowHeight">Высота окна, px (значение не больше 0 трактуется как 1).</param>
    /// <param name="aspect">Режим вписывания.</param>
    /// <param name="integerScale">true — целочисленный (пиксель-перфектный) масштаб.</param>
    /// <param name="contentScaleFactor">Масштаб интерфейса (1.0 — 100%); при целочисленном режиме округляется вниз.</param>
    /// <exception cref="ArgumentOutOfRangeException">Базовый размер не положительный.</exception>
    public static DisplayLayoutResult Compute(
        int baseWidth,
        int baseHeight,
        int windowWidth,
        int windowHeight,
        DisplayStretchAspect aspect,
        bool integerScale,
        double contentScaleFactor = 1.0)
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

        // Godot округляет content_scale_factor вниз в целочисленном режиме: иначе пиксели «плывут».
        double factor = contentScaleFactor;
        if (!double.IsFinite(factor) || factor <= 0.0)
        {
            factor = 1.0;
        }

        if (integerScale)
        {
            factor = Math.Max(1.0, Math.Floor(factor));
        }

        double aspectBase = baseW / baseH;
        double aspectWindow = (double)windowW / windowH;

        double viewportW;
        double viewportH;
        double screenW;
        double screenH;

        if (aspect == DisplayStretchAspect.Ignore || Math.Abs(aspectBase - aspectWindow) < AspectEpsilon)
        {
            // Растяжение без пропорций или совпадающие пропорции: кадр занимает всё окно.
            viewportW = baseW;
            viewportH = baseH;
            screenW = windowW;
            screenH = windowH;
        }
        else if (aspectBase < aspectWindow)
        {
            // Окно шире кадра.
            if (aspect is DisplayStretchAspect.KeepHeight or DisplayStretchAspect.Expand)
            {
                viewportW = baseH * aspectWindow;
                viewportH = baseH;
                screenW = windowW;
                screenH = windowH;
            }
            else
            {
                viewportW = baseW;
                viewportH = baseH;
                screenW = windowH * aspectBase;
                screenH = windowH;
            }
        }
        else
        {
            // Окно уже (выше) кадра.
            if (aspect is DisplayStretchAspect.KeepWidth or DisplayStretchAspect.Expand)
            {
                viewportW = baseW;
                viewportH = baseW / aspectWindow;
                screenW = windowW;
                screenH = windowH;
            }
            else
            {
                viewportW = baseW;
                viewportH = baseH;
                screenW = windowW;
                screenH = windowW / aspectBase;
            }
        }

        viewportW = Math.Floor(viewportW);
        viewportH = Math.Floor(viewportH);
        screenW = Math.Floor(screenW);
        screenH = Math.Floor(screenH);

        if (integerScale)
        {
            // Целый множитель общий для осей: минимальный из отношений, но не меньше 1.
            double scale = Math.Min(Math.Floor(screenW / viewportW), Math.Floor(screenH / viewportH));
            scale = Math.Max(1.0, scale);
            screenW = viewportW * scale;
            screenH = viewportH * scale;
        }

        double marginX = screenW < windowW ? Math.Round((windowW - screenW) / 2.0) : 0.0;
        double marginY = screenH < windowH ? Math.Round((windowH - screenH) / 2.0) : 0.0;

        // Логический размер: то, что видят Control-ы (canvas_items делит без округления вниз).
        double logicalW = viewportW / factor;
        double logicalH = viewportH / factor;

        // Кадр 640×480 всегда целиком внутри логического viewport и по центру.
        double designScale = Math.Min(1.0, Math.Min(logicalW / baseW, logicalH / baseH));
        if (!double.IsFinite(designScale) || designScale <= 0.0)
        {
            designScale = 1.0;
        }

        double designX = Math.Round((logicalW - (baseW * designScale)) / 2.0);
        double designY = Math.Round((logicalH - (baseH * designScale)) / 2.0);

        // Окно на пиксель кадра: масштаб отрисовки viewport × масштаб кадра внутри viewport.
        double windowPerLogicalX = screenW / logicalW;
        double windowPerLogicalY = screenH / logicalH;

        return new DisplayLayoutResult(
            new DisplayViewportRect(marginX, marginY, screenW, screenH),
            windowW,
            windowH,
            windowPerLogicalX * designScale,
            windowPerLogicalY * designScale,
            logicalW,
            logicalH,
            designScale,
            designX,
            designY);
    }

    /// <summary>Вычисляет раскладку для стандартного кадра 640×480.</summary>
    /// <param name="windowWidth">Ширина окна, px.</param>
    /// <param name="windowHeight">Высота окна, px.</param>
    /// <param name="aspect">Режим вписывания (по умолчанию <see cref="DisplayStretchAspect.Keep"/>).</param>
    /// <param name="integerScale">true — пиксель-перфектный целочисленный масштаб.</param>
    /// <param name="contentScaleFactor">Масштаб интерфейса (1.0 — 100%).</param>
    public static DisplayLayoutResult ComputeDefault(
        int windowWidth,
        int windowHeight,
        DisplayStretchAspect aspect = DisplayStretchAspect.Keep,
        bool integerScale = true,
        double contentScaleFactor = 1.0)
        => Compute(
            DisplaySettings.BaseWidth,
            DisplaySettings.BaseHeight,
            windowWidth,
            windowHeight,
            aspect,
            integerScale,
            contentScaleFactor);

    /// <summary>
    /// Вычисляет раскладку по настройкам экрана: учитывает режим подгонки
    /// (<see cref="DisplayScaleMode"/>), ось растяжения, целочисленность и масштаб UI.
    /// </summary>
    /// <param name="settings">Настройки экрана (не изменяются).</param>
    /// <param name="windowWidth">Ширина окна/экрана, px.</param>
    /// <param name="windowHeight">Высота окна/экрана, px.</param>
    /// <exception cref="ArgumentNullException">Настройки не переданы.</exception>
    public static DisplayLayoutResult ComputeForSettings(DisplaySettings settings, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.StretchMode == DisplayStretchMode.Disabled)
        {
            // «1:1 без масштаба»: Godot игнорирует content_scale_size, логический viewport = окно / factor,
            // а кадр 640×480 рисуется один-в-один (не растягивается).
            return ComputeUnscaled(windowWidth, windowHeight, settings.ContentScaleFactor);
        }

        return ComputeDefault(
            windowWidth,
            windowHeight,
            settings.ResolveAspect(windowWidth, windowHeight),
            settings.ResolveIntegerScale(),
            settings.ContentScaleFactor);
    }

    private static DisplayLayoutResult ComputeUnscaled(int windowWidth, int windowHeight, double contentScaleFactor)
    {
        int windowW = Math.Max(1, windowWidth);
        int windowH = Math.Max(1, windowHeight);
        double factor = contentScaleFactor;
        if (!double.IsFinite(factor) || factor <= 0.0)
        {
            factor = 1.0;
        }

        double logicalW = windowW / factor;
        double logicalH = windowH / factor;
        double designScale = Math.Min(
            1.0,
            Math.Min(logicalW / DisplaySettings.BaseWidth, logicalH / DisplaySettings.BaseHeight));
        if (!double.IsFinite(designScale) || designScale <= 0.0)
        {
            designScale = 1.0;
        }

        double designX = Math.Round((logicalW - (DisplaySettings.BaseWidth * designScale)) / 2.0);
        double designY = Math.Round((logicalH - (DisplaySettings.BaseHeight * designScale)) / 2.0);
        return new DisplayLayoutResult(
            new DisplayViewportRect(0.0, 0.0, windowW, windowH),
            windowW,
            windowH,
            factor * designScale,
            factor * designScale,
            logicalW,
            logicalH,
            designScale,
            designX,
            designY);
    }

    /// <summary>Переводит точку окна в координаты кадра 640×480 (учёт полей, масштаба и центрирования).</summary>
    /// <param name="layout">Раскладка окна.</param>
    /// <param name="windowX">X в пикселях окна.</param>
    /// <param name="windowY">Y в пикселях окна.</param>
    /// <returns>Точка в координатах кадра (может быть за пределами 0..640×0..480 в полях).</returns>
    public static DisplayPoint WindowToViewport(DisplayLayoutResult layout, double windowX, double windowY)
    {
        double scale = Math.Max(layout.DesignScale, 1e-9);
        double pxX = Math.Max(layout.Content.Width / Math.Max(layout.ViewportWidth, 1e-9), 1e-9);
        double pxY = Math.Max(layout.Content.Height / Math.Max(layout.ViewportHeight, 1e-9), 1e-9);
        double logicalX = (windowX - layout.Content.X) / pxX;
        double logicalY = (windowY - layout.Content.Y) / pxY;
        return new DisplayPoint((logicalX - layout.DesignX) / scale, (logicalY - layout.DesignY) / scale);
    }

    /// <summary>Переводит точку кадра 640×480 в координаты окна (обратное к <see cref="WindowToViewport"/>).</summary>
    /// <param name="layout">Раскладка окна.</param>
    /// <param name="viewportX">X в координатах кадра.</param>
    /// <param name="viewportY">Y в координатах кадра.</param>
    /// <returns>Точка в пикселях окна.</returns>
    public static DisplayPoint ViewportToWindow(DisplayLayoutResult layout, double viewportX, double viewportY)
    {
        double scale = layout.DesignScale;
        double pxX = layout.Content.Width / Math.Max(layout.ViewportWidth, 1e-9);
        double pxY = layout.Content.Height / Math.Max(layout.ViewportHeight, 1e-9);
        return new DisplayPoint(
            layout.Content.X + ((layout.DesignX + (viewportX * scale)) * pxX),
            layout.Content.Y + ((layout.DesignY + (viewportY * scale)) * pxY));
    }

    /// <summary>true, если точка окна попадает в область содержимого (не в чёрную полосу).</summary>
    /// <param name="layout">Раскладка окна.</param>
    /// <param name="windowX">X в пикселях окна.</param>
    /// <param name="windowY">Y в пикселях окна.</param>
    public static bool ContainsWindowPoint(DisplayLayoutResult layout, double windowX, double windowY)
        => windowX >= layout.Content.X - Epsilon
            && windowX <= layout.Content.Right + Epsilon
            && windowY >= layout.Content.Y - Epsilon
            && windowY <= layout.Content.Bottom + Epsilon;
}