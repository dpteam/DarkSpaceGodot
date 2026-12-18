using System;
using DarkSpace.Core.Input;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Input;

/// <summary>
/// Adapter тач-оверлея: подключает <see cref="TouchControlsOverlay"/> отдельным слоем канваса,
/// выбирает режим по контексту ввода (полёт/поверхность/хаб), прячет его на модальных панелях,
/// под экранной клавиатурой и без фокуса, отпускает касания при потере фокуса и хранит настройки
/// в секции <c>touchControls</c> файла <c>user://settings.json</c>.
/// </summary>
/// <remarks>
/// <para>
/// Узел создаётся autoload'ом <see cref="Controls"/> и живёт рядом с ним: контекст ввода, фокус
/// окна и настройки читаются у <see cref="Controls"/> и <see cref="SettingsStore"/>, а все решения
/// принимает чистый <see cref="TouchControlsPolicy"/> (покрыт unit-тестами без движка).
/// Новых сцен нет: оверлей — обычный <see cref="Control"/> в собственном <see cref="CanvasLayer"/>.
/// </para>
/// <para>
/// Оверлей не делит мир на сцены: полёт, посадка и хаб — состояния одной и той же сцены, поэтому
/// слой меняет только режим стиков, а не подменяет уровень (AGENT.md §3.2).
/// </para>
/// </remarks>
public partial class TouchControlsHost : Node
{
    /// <summary>Слой канваса оверлея: выше HUD и панелей хаба, ниже варп-перехода (90) и PS1 (100).</summary>
    public const int OverlayCanvasLayer = 40;

    private const int AppFocusOutNotification = 2018;
    private const string LogCategory = "Touch";
    private const string OverlayNodeName = "TouchControlsOverlay";

    private CanvasLayer? _layer;
    private TouchControlsOverlay? _overlay;
    private TouchControlsSettings _settings = new();
    private TouchPlatformInfo _platform = TouchPlatformInfo.Desktop;
    private bool _surfaceWalking;
    private bool _headless;
    private bool _virtualKeyboardSupported;

    /// <summary>Живой экземпляр адаптера (или <see langword="null"/> вне дерева Godot).</summary>
    public static TouchControlsHost? Instance { get; private set; }

    /// <summary>Признаки платформы, определённые при старте (тач/мобильная сборка/headless).</summary>
    public static TouchPlatformInfo Platform => Instance?._platform ?? TouchPlatformInfo.Desktop;

    /// <summary>Действующие настройки оверлея (сохранённые или авто-значение по платформе).</summary>
    public static TouchControlsSettings Settings => Instance?._settings ?? new TouchControlsSettings();

    /// <summary>Подключённый оверлей (или <see langword="null"/>, пока он не понадобился).</summary>
    public static TouchControlsOverlay? Overlay => Instance?._overlay;

    /// <summary>Показан ли оверлей прямо сейчас.</summary>
    public static bool OverlayVisible => Instance?._overlay is { Active: true };

    /// <summary>Текущий режим оверлея.</summary>
    public static TouchControlsMode CurrentMode => Instance?._overlay?.Mode ?? TouchControlsMode.Flight;

    /// <summary>Идёт ли прогулка по поверхности (по докладу полётного вида).</summary>
    public static bool SurfaceWalking => Instance is not null && Instance._surfaceWalking;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
        SetProcessInput(false);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        _headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless")
            || OS.HasFeature("server");
        _platform = new TouchPlatformInfo(
            !_headless && DisplayServer.IsTouchscreenAvailable(),
            OS.HasFeature("mobile"),
            _headless);

        // Экранная клавиатура есть только там, где её реализует дисплей-сервер (Android/iOS):
        // на ПК запрос высоты каждый кадр ругается в лог предупреждением.
        _virtualKeyboardSupported = !_headless
            && DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard);
        ApplySettings();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        TouchOverlayState state = ReadState();
        bool show = TouchControlsPolicy.ShouldActivate(state, _settings.Enabled, _platform);
        if (!show && _overlay is null)
        {
            return;
        }

        EnsureOverlay();
        Apply(state, show);
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what == AppFocusOutNotification)
        {
            // Касания не должны «залипнуть» на стиках, пока окно не в фокусе.
            _overlay?.ReleaseAll();
        }
    }

    /// <summary>
    /// Доклад полётного вида о прогулке по поверхности: режим переключается на
    /// <see cref="TouchControlsMode.Surface"/> в той же сцене (без подмены уровня).
    /// </summary>
    /// <param name="walking">Игрок вышел из корабля на поверхность.</param>
    public static void ReportSurfaceWalking(bool walking)
    {
        if (Instance is not null)
        {
            Instance._surfaceWalking = walking;
        }
    }

    /// <summary>Перечитывает секцию <c>touchControls</c> после изменения в панели настроек.</summary>
    public static void NotifySettingsChanged()
    {
        Instance?.ApplySettings();
    }

    /// <summary>
    /// Настройки оверлея для панели настроек: сохранённая секция или авто-значение по платформе.
    /// </summary>
    /// <returns>Копия действующих настроек.</returns>
    public static TouchControlsSettings ForUi()
    {
        SettingsStore.EnsureLoaded();
        return TouchControlsPolicy.Resolve(SettingsStore.Current.TouchControls, Platform);
    }

    private void ApplySettings()
    {
        SettingsStore.EnsureLoaded();
        _settings = TouchControlsPolicy.Resolve(SettingsStore.Current.TouchControls, _platform);
        if (_overlay is not null)
        {
            _overlay.Settings = _settings;
        }
    }

    /// <summary>
    /// Собирает снимок состояния экрана. Возврат в главное меню сбрасывает признак прогулки:
    /// если полётный вид выгрузили прямо на поверхности, новый рейс начнётся в кокпите.
    /// </summary>
    private TouchOverlayState ReadState()
    {
        InputContext context = Controls.Current;
        if (context == InputContext.Menu)
        {
            _surfaceWalking = false;
        }

        return new TouchOverlayState(
            context,
            _surfaceWalking,
            IsVirtualKeyboardVisible(),
            Controls.AppFocused);
    }

    private bool IsVirtualKeyboardVisible()
    {
        if (!_virtualKeyboardSupported)
        {
            return false;
        }

        return DisplayServer.VirtualKeyboardGetHeight() > 0;
    }

    private void EnsureOverlay()
    {
        if (_overlay is not null)
        {
            return;
        }

        _layer = new CanvasLayer { Name = "TouchControlsLayer", Layer = OverlayCanvasLayer };
        AddChild(_layer);
        _overlay = new TouchControlsOverlay { Name = OverlayNodeName, Settings = _settings };
        _layer.AddChild(_overlay);
        Log.Info(LogCategory, $"Тач-оверлей подключён: слой {OverlayCanvasLayer}, режим {_overlay.Mode}.");
    }

    private void Apply(in TouchOverlayState state, bool show)
    {
        if (_overlay is null)
        {
            return;
        }

        if (show
            && TouchControlsPolicy.TryResolveMode(state.Context, state.SurfaceWalking, out TouchControlsMode mode)
            && _overlay.Mode != mode)
        {
            _overlay.Mode = mode;
        }

        _overlay.Active = show;
    }
}