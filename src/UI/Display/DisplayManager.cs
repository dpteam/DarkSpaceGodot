using System;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Display;

/// <summary>
/// Автозагрузка экрана: применяет <see cref="DisplaySettings"/> при старте, переключает
/// полноэкранный режим по <c>Alt+Enter</c> (и <c>F11</c>, если клавишу не занял питомец) и
/// поддерживает content scale 640×480 при живом изменении размера окна.
/// </summary>
/// <remarks>
/// <para>
/// Режим/разрешение/аспект живут в <c>user://settings.json</c> (секция <c>display</c>) и
/// сохраняются через <see cref="SettingsStore"/> с тем же дебаунсом, что и остальные настройки.
/// </para>
/// <para>
/// F11 намеренно обрабатывается в <see cref="Node._UnhandledInput"/>: в поверхности планеты
/// питомник (<c>PetCompanionHost</c>) забирает F11 в <c>_Input</c> и помечает событие
/// обработанным, поэтому полноэкранное переключение доступно там по Alt+Enter.
/// </para>
/// <para>
/// Мышь пересчитывается движком вместе с content scale: клики попадают в логические 640×480
/// без ручной коррекции. Чистая математика полос — <see cref="DisplayLayout"/>.
/// </para>
/// </remarks>
public partial class DisplayManager : Node
{
    private const string LogCategory = "Display";

    /// <summary>Единственный экземпляр автозагрузки (может отсутствовать в юнит-контексте).</summary>
    public static DisplayManager? Instance { get; private set; }

    /// <summary>
    /// Настройки экрана применены и изменились (F11/Alt+Enter или панель настроек).
    /// Подписчики обязаны отписаться в <c>_ExitTree</c>.
    /// </summary>
    public static event Action<DisplaySettings>? DisplayChanged;

    private bool _connected;

    /// <summary>Корневое окно дерева сцены или <see langword="null"/> вне запущенного движка.</summary>
    public static Window? RootWindow => Engine.GetMainLoop() is SceneTree tree ? tree.Root : null;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        SettingsStore.EnsureLoaded();
        Apply(SettingsStore.Current.Display);
        ConnectResize();
        Log.Info(LogCategory, Describe(SettingsStore.Current.Display));
        Window? window = RootWindow;
        if (window is not null)
        {
            DisplayLayoutResult layout = DisplaySettingsApplier.ResolveLayout(SettingsStore.Current.Display, window);
            Log.Info(
                LogCategory,
                "content scale: mode=" + window.ContentScaleMode
                + ", aspect=" + window.ContentScaleAspect
                + ", stretch=" + window.ContentScaleStretch
                + ", base=" + window.ContentScaleSize.X + "×" + window.ContentScaleSize.Y
                + ", factor=" + window.ContentScaleFactor);
            Log.Info(
                LogCategory,
                "layout: окно=" + layout.WindowWidth + "×" + layout.WindowHeight
                + ", кадр=" + layout.Content.Width.ToString("0") + "×" + layout.Content.Height.ToString("0")
                + " в (" + layout.Content.X.ToString("0") + "," + layout.Content.Y.ToString("0") + ")"
                + ", scale=" + layout.ScaleX.ToString("0.###")
                + ", полосы=" + layout.HasBars);
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        DisconnectResize();
        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (DisplaySettingsApplier.IsHeadless || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (IsAltEnter(key))
        {
            GetViewport()?.SetInputAsHandled();
            ToggleFullscreen();
        }
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (DisplaySettingsApplier.IsHeadless || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (key.Keycode != Key.F11 && key.PhysicalKeycode != Key.F11)
        {
            return;
        }

        GetViewport()?.SetInputAsHandled();
        ToggleFullscreen();
    }

    /// <summary>Применяет настройки экрана к корневому окну и уведомляет подписчиков.</summary>
    /// <param name="settings">Живой объект настроек (нормализуется).</param>
    public static void Apply(DisplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Normalize();
        DisplaySettingsApplier.ApplyAll(RootWindow, settings);
        DisplayChanged?.Invoke(settings);
    }

    /// <summary>
    /// Переключает полноэкранный режим (F11/Alt+Enter), сохраняет выбор в <c>settings.json</c>
    /// и применяет его сразу.
    /// </summary>
    /// <returns>Новый режим окна.</returns>
    public static DisplayWindowMode ToggleFullscreen()
    {
        SettingsStore.EnsureLoaded();
        DisplayWindowMode mode = DisplaySettingsApplier.ToggleFullscreen(SettingsStore.Current.Display);
        Apply(SettingsStore.Current.Display);
        SettingsStore.MarkDirty();
        Log.Info(LogCategory, "Переключение: " + Describe(SettingsStore.Current.Display));
        return mode;
    }

    /// <summary>Текущая раскладка окна по живым настройкам (полосы, масштаб, логический размер).</summary>
    public static DisplayLayoutResult CurrentLayout
        => DisplaySettingsApplier.ResolveLayout(SettingsStore.Current.Display, RootWindow);

    private static bool IsAltEnter(InputEventKey key)
    {
        if (!key.AltPressed)
        {
            return false;
        }

        return key.Keycode is Key.Enter or Key.KpEnter || key.PhysicalKeycode is Key.Enter or Key.KpEnter;
    }

    private static string Describe(DisplaySettings display)
        => "экран: режим=" + display.WindowMode
            + ", окно=" + display.WindowWidth + "×" + display.WindowHeight
            + ", экран-режим=" + display.ScaleMode + "/" + display.StretchAxis
            + ", stretch=" + display.StretchMode + "/" + display.Aspect
            + ", pixelPerfect=" + display.PixelPerfect
            + ", vsync=" + display.VSync
            + ", ui=" + display.UiScale + "%";

    private void ConnectResize()
    {
        Window? window = RootWindow;
        if (window is null || _connected)
        {
            return;
        }

        window.SizeChanged += OnWindowSizeChanged;
        _connected = true;
    }

    private void DisconnectResize()
    {
        Window? window = RootWindow;
        if (window is null || !_connected)
        {
            return;
        }

        window.SizeChanged -= OnWindowSizeChanged;
        _connected = false;
    }

    private void OnWindowSizeChanged()
    {
        // Godot пересчитывает content scale сам; повторное применение фиксирует live-resize
        // (в т.ч. смену целочисленного множителя) и не меняет размер окна.
        Window? window = RootWindow;
        if (window is null)
        {
            return;
        }

        DisplaySettingsApplier.ApplyContentScale(window, SettingsStore.Current.Display);
    }
}
