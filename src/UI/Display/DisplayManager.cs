using System;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Display;

/// <summary>
/// Автозагрузка экрана: применяет <see cref="DisplaySettings"/> при старте и при возврате
/// в главное меню, переключает полноэкранный режим по <c>Alt+Enter</c> (и <c>F11</c>, если
/// клавишу не занял питомец) и поддерживает content scale 640×480 при живом изменении окна.
/// </summary>
/// <remarks>
/// <para>
/// Режим/разрешение/аспект живут в <c>user://settings.json</c> (секция <c>display</c>) и
/// сохраняются через <see cref="SettingsStore"/> сразу при изменении экрана.
/// </para>
/// <para>
/// Реальный размер окна тоже пользовательский выбор: <see cref="SyncFromWindow"/> запоминает
/// его в настройках, поэтому перетаскивание рамки или maximize не «сбрасываются» при
/// пересоздании UI/возврате в меню. Применение настроек никогда не заменяет сохранённые
/// значения дефолтами — только зажимает их под текущий монитор.
/// </para>
/// <para>
/// Позиция окна сохраняется там же (<see cref="DisplaySettings.WindowX"/>/<c>WindowY</c>):
/// движение окна отслеживается опросом раз в <see cref="PositionPollSeconds"/> секунд
/// (у <see cref="Window"/> нет сигнала о перемещении), а также по уведомлению
/// <c>NotificationWMPositionChanged</c> там, где платформа его присылает. Поэтому выход в меню
/// возвращает окно на место игрока, а не в угол экрана.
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

    /// <summary>
    /// Интервал опроса позиции окна, с. У <see cref="Window"/> нет сигнала о перемещении, а
    /// собственное применение настроек позицию не меняет — 0.5 с достаточно и почти бесплатно.
    /// </summary>
    private const double PositionPollSeconds = 0.5;

    /// <summary>Единственный экземпляр автозагрузки (может отсутствовать в юнит-контексте).</summary>
    public static DisplayManager? Instance { get; private set; }

    /// <summary>
    /// Настройки экрана применены и изменились (F11/Alt+Enter или панель настроек).
    /// Подписчики обязаны отписаться в <c>_ExitTree</c>.
    /// </summary>
    public static event Action<DisplaySettings>? DisplayChanged;

    private static bool _applying;
    private static bool _settingsApplied;

    private bool _connected;
    private double _positionPollAge;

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
        ApplyPersisted();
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
                + ", scale=" + layout.ScaleX.ToString("0.###") + "/" + layout.ScaleY.ToString("0.###")
                + ", viewport=" + layout.ViewportWidth.ToString("0") + "×" + layout.ViewportHeight.ToString("0")
                + ", кадр UI=" + layout.DesignScale.ToString("0.###")
                + " в (" + layout.DesignX.ToString("0") + "," + layout.DesignY.ToString("0") + ")"
                + ", полосы=" + layout.HasBars);
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        // Выход из игры: успеваем запомнить живой размер окна и дописать отложенные настройки.
        SyncFromWindow();
        SettingsStore.SaveNowIfDirty();
        DisconnectResize();
        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what == (int)NotificationWMCloseRequest)
        {
            // Закрытие окна крестиком: сохраняем экран до того, как процесс завершится.
            SyncFromWindow();
            SettingsStore.SaveNowIfDirty();
            return;
        }

        if (what == (int)NotificationWMPositionChanged && !_applying)
        {
            // Сигнала о перемещении окна в Window нет; платформа может присылать уведомление.
            SyncFromWindow();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_applying || DisplaySettingsApplier.IsHeadless)
        {
            return;
        }

        // Страховка для платформ без NotificationWMPositionChanged: опрос вместо сигнала.
        _positionPollAge += delta;
        if (_positionPollAge < PositionPollSeconds)
        {
            return;
        }

        _positionPollAge = 0.0;
        SyncFromWindow();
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

    /// <summary>
    /// Применяет настройки экрана к корневому окну и уведомляет подписчиков.
    /// </summary>
    /// <param name="settings">Живой объект настроек (нормализуется).</param>
    public static void Apply(DisplaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Normalize();
        _applying = true;
        try
        {
            DisplaySettingsApplier.ApplyAll(RootWindow, settings);
        }
        finally
        {
            _applying = false;
        }

        // Окно могло зажаться под рабочий стол (разрешение больше монитора) — запоминаем реальность.
        if (_settingsApplied)
        {
            SyncFromWindow();
        }

        DisplayChanged?.Invoke(settings);
    }

    /// <summary>
    /// Применяет сохранённые настройки экрана перед показом меню/после пересоздания UI:
    /// сначала сверяет память с диском, затем запоминает живой размер окна и применяет его.
    /// </summary>
    public static void ApplyPersisted()
    {
        SettingsStore.EnsureDisplayLoaded();
        if (_settingsApplied)
        {
            // Игрок мог изменить размер рамкой — забираем это до применения настроек,
            // иначе меню вернуло бы старый (или дефолтный) размер.
            SyncFromWindow();
        }

        Apply(SettingsStore.Current.Display);
        _settingsApplied = true;
        SettingsStore.SaveNowIfDirty();
    }

    /// <summary>
    /// Запоминает реальные размер и позицию окна в настройках экрана (только оконный режим;
    /// полноэкранный рапортует размер монитора, а минимизированное окно — нули/служебные
    /// координаты). Позиция сохраняется, чтобы выход в меню и перезапуск не уводили окно.
    /// </summary>
    /// <returns><see langword="true"/>, если сохранённое состояние окна изменилось.</returns>
    public static bool SyncFromWindow()
    {
        SettingsStore.EnsureDisplayLoaded();
        if (DisplaySettingsApplier.IsHeadless)
        {
            return false;
        }

        Window? window = RootWindow;
        if (window is null || !IsOsWindowed(window))
        {
            return false;
        }

        DisplaySettings display = SettingsStore.Current.Display;
        bool changed = display.CaptureWindowedSize(window.Size.X, window.Size.Y);
        Vector2I position = DisplayServer.WindowGetPosition(window.GetWindowId());
        changed |= display.CaptureWindowedPosition(position.X, position.Y);
        if (changed)
        {
            SettingsStore.MarkDirty();
        }

        return changed;
    }

    /// <summary>
    /// true, если окно действительно в обычном оконном состоянии: borderless тоже сообщает
    /// <see cref="DisplayServer.WindowMode.Windowed"/>, но его координаты (0,0 монитора) и размер
    /// (весь монитор) нельзя запоминать как место оконного режима — их отсекает проверка режима
    /// в <see cref="DisplaySettings.CaptureWindowedSize"/>.
    /// </summary>
    private static bool IsOsWindowed(Window window)
        => DisplayServer.WindowGetMode(window.GetWindowId()) == DisplayServer.WindowMode.Windowed;

    /// <summary>
    /// Переключает полноэкранный режим (F11/Alt+Enter), сразу сохраняет выбор в
    /// <c>settings.json</c> и применяет его.
    /// </summary>
    /// <returns>Новый режим окна.</returns>
    public static DisplayWindowMode ToggleFullscreen()
    {
        SettingsStore.EnsureLoaded();
        DisplayWindowMode mode = DisplaySettingsApplier.ToggleFullscreen(SettingsStore.Current.Display);
        Apply(SettingsStore.Current.Display);

        // Без дебаунса: иначе быстрый выход в меню вернул бы прежний режим с диска.
        SettingsStore.SaveNow();
        Log.Info(LogCategory, "Переключение: " + Describe(SettingsStore.Current.Display));
        return mode;
    }

    /// <summary>Текущая раскладка окна по живым настройкам (полосы, масштаб, логический размер).</summary>
    public static DisplayLayoutResult CurrentLayout
        => DisplaySettingsApplier.ResolveLayout(SettingsStore.Current.Display, RootWindow);

    /// <summary>
    /// true, если HUD должен занимать весь логический viewport (Stretch/Expand/KeepHeight/KeepWidth),
    /// а не центрированный кадр 640×480. Читается <see cref="DarkSpace.UI.Widgets.UiDesignFrame"/> каждый кадр.
    /// </summary>
    public static bool HudFillsViewport
    {
        get
        {
            SettingsStore.EnsureDisplayLoaded();
            return SettingsStore.Current.Display.HudFillsViewport;
        }
    }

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
            + (display.HasWindowPosition ? " @" + display.WindowX + "," + display.WindowY : " @авто")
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
        if (_applying)
        {
            return;
        }

        // Размер окна — часть настроек: запоминаем его, чтобы следующая сцена не откатила окно.
        SyncFromWindow();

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
