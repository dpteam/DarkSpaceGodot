using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Display;

/// <summary>
/// Тонкий адаптер между чистыми <see cref="DisplaySettings"/> и Godot: режим окна,
/// разрешение, stretch/aspect 640×480, пиксель-перфект масштаб, VSync и масштаб UI.
/// </summary>
/// <remarks>
/// Никакой игровой логики: только маппинг enum-ов Core на <see cref="DisplayServer"/> и
/// <see cref="Window"/>. Мышь при включённом content scale пересчитывает сам Godot, поэтому
/// координаты кликов остаются в логических 640×480; чистая математика полос и пересчёта
/// координат лежит в <see cref="DisplayLayout"/> и покрыта unit-тестами.
/// </remarks>
public static class DisplaySettingsApplier
{
    /// <summary>Имя headless-драйвера дисплея.</summary>
    public const string HeadlessDisplayName = "headless";

    /// <summary>true, если игра запущена без окна/дисплея (CI, smoke-тест).</summary>
    public static bool IsHeadless
        => string.Equals(DisplayServer.GetName(), HeadlessDisplayName, StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless");

    /// <summary>Применяет все настройки экрана: режим окна, content scale и VSync.</summary>
    /// <param name="window">Корневое окно (может быть <see langword="null"/> в юнит-контексте).</param>
    /// <param name="settings">Настройки экрана (нормализуются на месте).</param>
    public static void ApplyAll(Window? window, DisplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Normalize();

        if (window is not null)
        {
            ApplyWindowMode(settings);
            ApplyContentScale(window, settings);
        }

        ApplyVsync(settings);
    }

    /// <summary>Применяет режим окна и разрешение (в оконном режиме — сохранённый размер).</summary>
    /// <param name="settings">Настройки экрана.</param>
    public static void ApplyWindowMode(DisplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (IsHeadless)
        {
            return;
        }

        switch (settings.WindowMode)
        {
            case DisplayWindowMode.Borderless:
                ApplyBorderless(settings);
                break;

            case DisplayWindowMode.Fullscreen:
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                break;

            case DisplayWindowMode.ExclusiveFullscreen:
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.ExclusiveFullscreen);
                break;

            default:
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                Vector2I windowedSize = ResolveWindowedSize(settings);
                DisplayServer.WindowSetSize(windowedSize);
                // Позицию ставим после размера: иначе ОС может «поправить» окно при ресайзе
                // (именно из-за этого выход в меню уводил окно с места игрока).
                ApplyWindowedPosition(settings, windowedSize);
                break;
        }
    }

    /// <summary>
    /// Применяет stretch-настройки 640×480: базовый размер, режим, аспект, целочисленность
    /// и масштаб интерфейса. Godot пересчитывает раскладку сам при каждом изменении размера окна.
    /// </summary>
    /// <param name="window">Корневое окно.</param>
    /// <param name="settings">Настройки экрана.</param>
    /// <remarks>
    /// Аспект и целочисленность берутся из режима экрана
    /// (<see cref="DisplaySettings.ResolveAspect"/> / <see cref="DisplaySettings.ResolveIntegerScale"/>),
    /// поэтому «Растянуть» заливает окно и в полноэкранном режиме, а «Пиксели» оставляет целый
    /// масштаб с чёрными полями. Размер окна нужен только оси «Авто» в режиме «Растянуть».
    /// </remarks>
    public static void ApplyContentScale(Window window, DisplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(settings);

        // Размер берём у DisplayServer: сразу после смены режима Window.Size может быть ещё старым,
        // и аспект (KeepWidth/KeepHeight/Expand) посчитался бы по прошлому окну.
        Vector2I size = ResolveWindowSize(window);
        window.ContentScaleSize = new Vector2I(DisplaySettings.BaseWidth, DisplaySettings.BaseHeight);
        window.ContentScaleMode = settings.StretchMode switch
        {
            DisplayStretchMode.Disabled => Window.ContentScaleModeEnum.Disabled,
            DisplayStretchMode.Viewport => Window.ContentScaleModeEnum.Viewport,
            _ => Window.ContentScaleModeEnum.CanvasItems,
        };
        window.ContentScaleAspect = settings.ResolveAspect(size.X, size.Y) switch
        {
            DisplayStretchAspect.Ignore => Window.ContentScaleAspectEnum.Ignore,
            DisplayStretchAspect.KeepWidth => Window.ContentScaleAspectEnum.KeepWidth,
            DisplayStretchAspect.KeepHeight => Window.ContentScaleAspectEnum.KeepHeight,
            DisplayStretchAspect.Expand => Window.ContentScaleAspectEnum.Expand,
            _ => Window.ContentScaleAspectEnum.Keep,
        };
        window.ContentScaleStretch = settings.ResolveIntegerScale()
            ? Window.ContentScaleStretchEnum.Integer
            : Window.ContentScaleStretchEnum.Fractional;
        window.ContentScaleFactor = settings.ContentScaleFactor;
    }

    /// <summary>
    /// Реальный размер окна в пикселях: у DisplayServer (актуальный после смены режима),
    /// с откатом на <see cref="Window.Size"/> и дефолт вне движка.
    /// </summary>
    /// <param name="window">Корневое окно или <see langword="null"/>.</param>
    public static Vector2I ResolveWindowSize(Window? window)
    {
        if (window is null)
        {
            return new Vector2I(DisplaySettings.DefaultWindowWidth, DisplaySettings.DefaultWindowHeight);
        }

        if (!IsHeadless)
        {
            Vector2I size = DisplayServer.WindowGetSize(window.GetWindowId());
            if (size.X > 0 && size.Y > 0)
            {
                return size;
            }
        }

        return new Vector2I(Math.Max(1, window.Size.X), Math.Max(1, window.Size.Y));
    }

    /// <summary>Применяет режим вертикальной синхронизации.</summary>
    /// <param name="settings">Настройки экрана.</param>
    public static void ApplyVsync(DisplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (IsHeadless)
        {
            return;
        }

        DisplayServer.WindowSetVsyncMode(settings.VSync
            ? DisplayServer.VSyncMode.Enabled
            : DisplayServer.VSyncMode.Disabled);
    }

    /// <summary>
    /// Переключает полноэкранный режим: из любого оконного/borderless состояния — в
    /// <see cref="DisplayWindowMode.Fullscreen"/>, обратно — в <see cref="DisplayWindowMode.Windowed"/>.
    /// </summary>
    /// <param name="settings">Настройки экрана (изменяются на месте).</param>
    /// <returns>Новый режим окна.</returns>
    public static DisplayWindowMode ToggleFullscreen(DisplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.ToggleFullscreen();
        return settings.WindowMode;
    }

    /// <summary>Возвращает текущую раскладку окна по сохранённым настройкам (для диагностики и тестов).</summary>
    /// <param name="settings">Настройки экрана.</param>
    /// <param name="window">Корневое окно; при <see langword="null"/> берётся базовое разрешение.</param>
    public static DisplayLayoutResult ResolveLayout(DisplaySettings settings, Window? window)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Vector2I size = window is null
            ? new Vector2I(DisplaySettings.DefaultWindowWidth, DisplaySettings.DefaultWindowHeight)
            : ResolveWindowSize(window);
        return DisplayLayout.ComputeForSettings(settings, size.X, size.Y);
    }

    /// <summary>
    /// Восстанавливает сохранённую позицию оконного режима: возвращает окно на место игрока и
    /// «спасает» его на видимом мониторе, если прежний монитор отключён или раскладка изменилась.
    /// </summary>
    /// <param name="settings">Настройки экрана (позиция не изменяется; кламп — в <see cref="DisplayWindowPlacement"/>).</param>
    /// <param name="windowSize">Итоговый размер окна, px (по нему проверяется видимость).</param>
    /// <returns><see langword="true"/>, если позиция была применена.</returns>
    /// <remarks>
    /// Позиция применяется только в оконном режиме: полноэкранные режимы занимают монитор целиком,
    /// а borderless сам выставляет окно в его начало. Сохранённое место при этом не теряется.
    /// </remarks>
    public static bool ApplyWindowedPosition(DisplaySettings settings, Vector2I windowSize)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (IsHeadless || !settings.TryGetWindowPosition(out int savedX, out int savedY))
        {
            return false;
        }

        if (DisplayWindowPlacement.TryResolve(
                savedX,
                savedY,
                windowSize.X,
                windowSize.Y,
                CollectScreenRects(),
                out int x,
                out int y))
        {
            DisplayServer.WindowSetPosition(new Vector2I(x, y));
            return true;
        }

        return false;
    }

    /// <summary>
    /// Текущая раскладка мониторов в экранных координатах. Используются полные экраны (не
    /// <c>ScreenGetUsableRect</c>): позиция рабочей области на разных платформах трактуется
    /// по-разному, а для проверки «окно видно» достаточно границ монитора.
    /// </summary>
    public static IReadOnlyList<DisplayScreenRect> CollectScreenRects()
    {
        if (IsHeadless)
        {
            return Array.Empty<DisplayScreenRect>();
        }

        int count = Math.Max(1, DisplayServer.GetScreenCount());
        var screens = new List<DisplayScreenRect>(count);
        for (int i = 0; i < count; i++)
        {
            Vector2I position = DisplayServer.ScreenGetPosition(i);
            Vector2I size = DisplayServer.ScreenGetSize(i);
            if (size.X > 0 && size.Y > 0)
            {
                screens.Add(new DisplayScreenRect(position.X, position.Y, size.X, size.Y));
            }
        }

        return screens;
    }

    private static void ApplyBorderless(DisplaySettings settings)
    {
        int screen = DisplayServer.WindowGetCurrentScreen();
        Vector2I screenSize = DisplayServer.ScreenGetSize(screen);
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        if (screenSize.X > 0 && screenSize.Y > 0)
        {
            DisplayServer.WindowSetPosition(DisplayServer.ScreenGetPosition(screen));
            DisplayServer.WindowSetSize(screenSize);
        }
        else
        {
            DisplayServer.WindowSetSize(ResolveWindowedSize(settings));
        }
    }

    private static Vector2I ResolveWindowedSize(DisplaySettings settings)
    {
        int width = Math.Clamp(settings.WindowWidth, DisplayResolutions.MinWidth, DisplayResolutions.MaxWidth);
        int height = Math.Clamp(settings.WindowHeight, DisplayResolutions.MinHeight, DisplayResolutions.MaxHeight);
        int screen = DisplayServer.WindowGetCurrentScreen();
        Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
        if (usable.Size.X > 0 && usable.Size.Y > 0)
        {
            // Окно больше рабочего стола не помещается и превращается в «рамку за экраном».
            width = Math.Min(width, usable.Size.X);
            height = Math.Min(height, usable.Size.Y);
        }

        return new Vector2I(width, height);
    }
}
