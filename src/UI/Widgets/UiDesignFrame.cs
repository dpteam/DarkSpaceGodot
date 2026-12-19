using DarkSpace.Core.UI;
using DarkSpace.UI.Display;
using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Сажает полноэкранную панель в логический кадр 640×480: панель продолжает рисовать себя в
/// координатах кадра, а хелпер выставляет позицию, размер и масштаб так, чтобы кадр был по центру
/// логического viewport (и ужимался, если тот меньше кадра).
/// </summary>
/// <remarks>
/// <para>
/// Зачем: Godot при <c>content_scale_aspect = Expand</c> (и при масштабе UI не 100%) отдаёт
/// Control-ам <b>логический</b> viewport другого размера (например 853×480 на 16:9). Панели,
/// которые рисуют себя абсолютными координатами 640×480 и берут размер из <c>Size</c>, при этом
/// съезжали влево-вверх и оставляли «чёрную полосу» справа. Здесь кадр центрируется, а
/// <c>Scale</c> контола учитывается движком и при отрисовке, и при пересчёте мыши
/// (<c>_GuiInput</c>/<c>GetLocalMousePosition</c>), поэтому попадание по кнопкам не разъезжается.
/// </para>
/// <para>
/// Полётный HUD использует <see cref="ApplyHud"/>: в режимах «Растянуть»/«Вручную (Expand/
/// KeepHeight/KeepWidth)» кадр отображается на весь viewport (<see cref="HudFrameFit.Fill"/>),
/// поэтому рама кокпита и безопасные зоны доходят до краёв окна без боковых полос мира.
/// </para>
/// <para>
/// Вызов дешёвый и идемпотентный: значения выставляются только при реальном изменении, поэтому
/// метод можно звать из <c>_Process</c> вместе с <c>QueueRedraw</c>.
/// </para>
/// </remarks>
public static class UiDesignFrame
{
    /// <summary>Выравнивает панель по центру логического кадра 640×480 (модалки, меню, карты).</summary>
    /// <param name="control">Полноэкранная панель, рисующая в координатах кадра.</param>
    /// <returns>Применённое преобразование кадра (для отрисовки фона за пределами кадра).</returns>
    public static HudViewportTransform Apply(Control control)
    {
        Vector2 viewport = ResolveViewportSize(control);
        HudViewportTransform transform = HudLayoutModel.ComputeTransform(viewport.X, viewport.Y);
        ApplyRect(
            control,
            new Vector2(transform.OffsetX, transform.OffsetY),
            new Vector2(transform.Scale, transform.Scale));
        return transform;
    }

    /// <summary>
    /// Растягивает кадр HUD на весь логический viewport по выбранному режиму экрана
    /// (в «Вписать»/«Пикселях» ведёт себя как <see cref="Apply"/>).
    /// </summary>
    /// <param name="control">Полноэкранный контейнер полётного HUD (640×480 в координатах кадра).</param>
    /// <returns>Применённое преобразование фактического кадра.</returns>
    public static HudFrameTransform ApplyHud(Control control)
    {
        HudFrameTransform frame = ResolveHudFrame(control);
        ApplyRect(control, new Vector2(frame.OffsetX, frame.OffsetY), new Vector2(frame.ScaleX, frame.ScaleY));
        return frame;
    }

    /// <summary>
    /// Возвращает фактический кадр HUD для текущего viewport и режима экрана (без изменения узла).
    /// </summary>
    /// <param name="control">Любой Control внутри HUD (нужен только его viewport).</param>
    /// <returns>Преобразование «кадр 640×480 → логический viewport».</returns>
    public static HudFrameTransform ResolveHudFrame(Control control)
    {
        Vector2 viewport = ResolveViewportSize(control);
        HudFrameFit fit = DisplayManager.HudFillsViewport ? HudFrameFit.Fill : HudFrameFit.Letterbox;
        return HudFrameLayout.Compute(viewport.X, viewport.Y, fit);
    }

    /// <summary>Переводит точку логического viewport в координаты кадра 640×480.</summary>
    /// <param name="control">Панель, к которой уже применён <see cref="Apply"/>.</param>
    /// <param name="viewportPosition">Точка в координатах логического viewport.</param>
    /// <returns>Точка в координатах кадра.</returns>
    public static Vector2 ToDesign(Control control, Vector2 viewportPosition)
        => control.GetGlobalTransformWithCanvas().AffineInverse() * viewportPosition;

    private static void ApplyRect(Control control, Vector2 position, Vector2 scale)
    {
        var size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);

        if (control.AnchorLeft != 0f || control.AnchorTop != 0f
            || control.AnchorRight != 0f || control.AnchorBottom != 0f)
        {
            control.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        }

        if (!control.Position.IsEqualApprox(position))
        {
            control.Position = position;
        }

        if (!control.Scale.IsEqualApprox(scale))
        {
            control.Scale = scale;
        }

        if (!control.Size.IsEqualApprox(size))
        {
            control.Size = size;
        }
    }

    private static Vector2 ResolveViewportSize(Control control)
    {
        Viewport? viewport = control.GetViewport();
        Vector2 size = viewport is not null ? viewport.GetVisibleRect().Size : Vector2.Zero;
        if (size.X < 1f || size.Y < 1f)
        {
            return new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        return size;
    }
}