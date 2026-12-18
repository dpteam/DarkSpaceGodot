using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Widgets;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Input;

/// <summary>
/// Autoload «Controls» — единый владелец ввода: стек контекстов, захват/видимость мыши,
/// регистрация InputMap из <see cref="BindingTable"/>, определение последнего устройства,
/// фронты/повторы действий, удержания, вибрация и подсказки.
/// </summary>
/// <remarks>
/// Игровые сцены не трогают <c>GodotInput.MouseMode</c> и не читают <c>GodotInput.IsKeyPressed</c>:
/// они вызывают статические методы этого класса. В headless-режиме режим мыши не переключается.
/// </remarks>
public partial class Controls : Node
{
    private const int AppFocusInNotification = 2019;
    private const int AppFocusOutNotification = 2018;

    private static readonly InputAction[] ReleaseGateActions =
    {
        InputAction.UiConfirm,
        InputAction.UiBack,
        InputAction.UiPause,
        InputAction.UiInteract,
        InputAction.FlightContext,
        InputAction.PaletteOpen,
        InputAction.MissionAbandon,
        InputAction.UiRetryNextRun,
        InputAction.PhotoMode,
        InputAction.QuickSave,
        InputAction.QuickLoad,
        InputAction.ShipInterior,
        InputAction.Inventory,
        InputAction.Diary,
        InputAction.SurfaceView,
        InputAction.SurfaceSneak,
        InputAction.SurfaceHeadBob,
        InputAction.OnboardingHelp,
        InputAction.FlightView,
    };

    private readonly ContextResolver _resolver = new();
    private readonly Dictionary<InputAction, bool> _isDown = new();
    private readonly Dictionary<InputAction, bool> _pressedThisFrame = new();
    private readonly HashSet<InputAction> _consumed = new();
    private readonly HashSet<InputAction> _requireRelease = new();
    private readonly Dictionary<InputAction, double> _repeatElapsed = new();
    private readonly Dictionary<InputAction, double> _repeatAccum = new();
    private readonly HashSet<InputAction> _repeatFired = new();
    private readonly HashSet<InputAction> _repeatThisFrame = new();
    private readonly HashSet<InputAction> _shiftShadowedDown = new();

    private ControlsSettings _settings = new();
    private FlightMode _flightMode;
    private InputDeviceKind _lastDevice = InputDeviceKind.KeyboardMouse;
    private InputDeviceKind _hintDevice = InputDeviceKind.KeyboardMouse;
    private int _lastJoyDevice = -1;
    private bool _appFocused = true;
    private bool _headless;
    private bool _asciiFallback;
    private GodotInput.MouseModeEnum _appliedMouseMode = GodotInput.MouseModeEnum.Visible;

    /// <summary>Экземпляр autoload'а (или <see langword="null"/> вне дерева Godot).</summary>
    public static Controls? Instance { get; private set; }

    /// <summary>Событие смены устройства подсказок (клавиатура/геймпад/раскладка).</summary>
    public static event Action? DeviceChanged;

    /// <summary>Текущий контекст ввода (вершина стека).</summary>
    public static InputContext Current => Instance is not null ? Instance._resolver.Top : InputContext.Menu;

    /// <summary>Режим указателя для текущего контекста.</summary>
    public static PointerMode CurrentPointerMode => ContextResolver.MouseModeFor(Current);

    /// <summary>Последнее использованное устройство.</summary>
    public static InputDeviceKind LastDevice => Instance is not null ? Instance._lastDevice : InputDeviceKind.KeyboardMouse;

    /// <summary>Устройство, под которое сейчас строятся глифы/подсказки (с учётом HintLayout).</summary>
    public static InputDeviceKind HintDevice => Instance is not null ? Instance._hintDevice : InputDeviceKind.KeyboardMouse;

    /// <summary>Текущие настройки управления.</summary>
    public static ControlsSettings Settings => Instance is not null ? Instance._settings : new ControlsSettings();

    /// <summary>В фокусе ли окно приложения (после alt-tab ввод отпускается).</summary>
    public static bool AppFocused => Instance is null || Instance._appFocused;

    /// <summary>Показывать ли подсказки (настройка showHints).</summary>
    public static bool ShowHints => Settings.ShowHints;

    /// <summary>Находится ли вершина стека в указанном контексте.</summary>
    public static bool In(InputContext context) => Current == context;

    /// <summary>Есть ли контекст где-либо в стеке.</summary>
    public static bool Contains(InputContext context) => Instance is not null && Instance._resolver.Contains(context);

    /// <inheritdoc />
    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
        SetProcessInput(true);
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            _isDown[action] = false;
            _pressedThisFrame[action] = false;
        }

        SettingsStore.EnsureLoaded();
        _settings = SettingsStore.Current.Controls;
        _headless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless");
        _asciiFallback = !_headless && !GamepadLayouts.FallbackFontSupportsPsGlyphs();

        // Единая политика курсора: «рука» на всех кнопках/кликабельных элементах, стрелка на disabled.
        UiCursor.Install(this);
        InputBindings.RegisterAll(_settings);
        GodotInput.JoyConnectionChanged += OnJoyConnectionChanged;
        UpdateHintDevice(raiseEvent: false);
        _resolver.Reset(InputContext.Menu);

        // Тач-оверлей живёт отдельным узлом рядом с вводом: он читает контекст/фокус у Controls
        // и сам решает, когда подключиться (тач-устройство или тумблер в настройках).
        AddChild(new TouchControlsHost { Name = "TouchControls" });
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        GodotInput.JoyConnectionChanged -= OnJoyConnectionChanged;
        StopVibration();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // ------------------------------------------------------------------ Стек контекстов и мышь

    /// <summary>Кладёт контекст на стек (повторный push той же вершины — no-op).</summary>
    /// <returns>
    /// <see langword="true"/>, если слой действительно добавлен. Владелец модалки сохраняет результат,
    /// чтобы снимать только свой контекст: парный Push/Pop при повторных открытиях не «съедает»
    /// контекст нижней панели (иначе после серии Esc ввод остаётся заблокированным).
    /// </returns>
    public static bool Push(InputContext context) => Instance?.PushInternal(context) ?? false;

    /// <summary>Снимает контекст с вершины стека (несовпадение — предупреждение в лог и игнор).</summary>
    public static void Pop(InputContext context) => Instance?.PopInternal(context);

    /// <summary>Заменяет вершину стека.</summary>
    public static void Replace(InputContext context) => Instance?.ReplaceInternal(context);

    /// <summary>Сбрасывает стек в указанный контекст (смена сцены/портала).</summary>
    public static void Reset(InputContext context) => Instance?.ResetInternal(context);

    private bool PushInternal(InputContext context)
    {
        if (!_resolver.Push(context))
        {
            return false;
        }

        OnContextChanged();
        return true;
    }

    private void PopInternal(InputContext context)
    {
        if (!_resolver.Pop(context))
        {
            Log.Warning("Controls", $"Pop({context}) при вершине {_resolver.Top} проигнорирован.");
            return;
        }

        OnContextChanged();
    }

    private void ReplaceInternal(InputContext context)
    {
        if (!_resolver.Replace(context))
        {
            return;
        }

        OnContextChanged();
    }

    private void ResetInternal(InputContext context)
    {
        _resolver.Reset(context);
        OnContextChanged();
    }

    private void OnContextChanged()
    {
        ArmReleaseGate();
        ApplyPointerMode(force: true);
    }

    private void ArmReleaseGate()
    {
        foreach (InputAction action in ReleaseGateActions)
        {
            RequireReleaseInternal(action);
        }
    }

    private static void RequireReleaseInternal(InputAction action)
    {
        if (Instance is null)
        {
            return;
        }

        Instance._requireRelease.Add(action);
        Instance._isDown[action] = false;
        Instance._pressedThisFrame[action] = false;
    }

    /// <summary>Блокирует действие до отпускания кнопки (защита от «эха» на границе контекста).</summary>
    public static void RequireRelease(InputAction action) => RequireReleaseInternal(action);

    /// <summary>Применяет режим мыши, производный от вершины стека (единственное место записи GodotInput.MouseMode).</summary>
    public static void ApplyPointerMode(bool force = false)
    {
        Instance?.ApplyPointerModeInternal(force);
    }

    private void ApplyPointerModeInternal(bool force)
    {
        GodotInput.MouseModeEnum desired = ContextResolver.MouseModeFor(_resolver.Top) == PointerMode.Captured
            ? GodotInput.MouseModeEnum.Captured
            : GodotInput.MouseModeEnum.Visible;
        if (_headless)
        {
            _appliedMouseMode = desired;
            return;
        }

        if (!force && _appliedMouseMode == desired)
        {
            return;
        }

        // При потере фокуса принудительно не захватываем мышь до возврата в окно.
        if (desired == GodotInput.MouseModeEnum.Captured && !_appFocused)
        {
            return;
        }

        _appliedMouseMode = desired;
        GodotInput.MouseMode = desired;
    }

    // ------------------------------------------------------------------ Наблюдение за событиями

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
                SetLastDevice(InputDeviceKind.KeyboardMouse, -1);
                break;

            case InputEventMouseButton mouseButton:
                if (mouseButton.Pressed)
                {
                    SetLastDevice(InputDeviceKind.KeyboardMouse, -1);
                }

                break;

            case InputEventMouseMotion motion:
                if (motion.Relative.LengthSquared() > 0.01f)
                {
                    SetLastDevice(InputDeviceKind.KeyboardMouse, -1);
                }

                break;

            case InputEventScreenTouch touch:
                if (touch.Pressed)
                {
                    SetLastDevice(InputDeviceKind.KeyboardMouse, -1);
                }

                break;

            case InputEventScreenDrag:
                SetLastDevice(InputDeviceKind.KeyboardMouse, -1);
                break;

            case InputEventJoypadButton padButton:
                if (padButton.Pressed)
                {
                    SetLastDevice(GamepadLayouts.Detect((int)padButton.Device), (int)padButton.Device);
                }

                break;

            case InputEventJoypadMotion padMotion:
                if (Mathf.Abs(padMotion.AxisValue) >= InputTuning.DeviceSwitchAxisThreshold)
                {
                    SetLastDevice(GamepadLayouts.Detect((int)padMotion.Device), (int)padMotion.Device);
                }

                break;
        }

        // Возврат захвата мыши после alt-tab/потери фокуса: ЛКМ, касание или любая кнопка геймпада.
        if (_appFocused
            && ContextResolver.MouseModeFor(_resolver.Top) == PointerMode.Captured
            && (!_headless && GodotInput.MouseMode != GodotInput.MouseModeEnum.Captured || _headless))
        {
            bool recapture = @event switch
            {
                InputEventMouseButton mb => mb.Pressed && mb.ButtonIndex == MouseButton.Left,
                InputEventScreenTouch st => st.Pressed,
                InputEventJoypadButton jb => jb.Pressed,
                _ => false,
            };
            if (recapture)
            {
                ApplyPointerModeInternal(force: true);
            }
        }
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what == AppFocusOutNotification)
        {
            _appFocused = false;
            ForceReleaseAll();
            StopVibration();
        }
        else if (what == AppFocusInNotification)
        {
            _appFocused = true;
            ForceReleaseAll();
            ApplyPointerModeInternal(force: true);
        }
    }

    private void ForceReleaseAll()
    {
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            bool wasDown = _isDown.TryGetValue(action, out bool down) && down;
            if (wasDown)
            {
                _requireRelease.Add(action);
            }

            _isDown[action] = false;
            _pressedThisFrame[action] = false;
            _repeatElapsed[action] = 0.0;
            _repeatAccum[action] = 0.0;
            _repeatFired.Remove(action);
            _repeatThisFrame.Remove(action);
        }
    }

    private void SetLastDevice(InputDeviceKind device, int joyDevice)
    {
        if (joyDevice >= 0)
        {
            _lastJoyDevice = joyDevice;
        }

        if (_lastDevice != device)
        {
            _lastDevice = device;
        }

        UpdateHintDevice(raiseEvent: true);
    }

    private void UpdateHintDevice(bool raiseEvent)
    {
        InputDeviceKind resolved = GamepadLayouts.ResolveHintDevice(_lastDevice, _settings.HintLayout);
        if (resolved == _hintDevice)
        {
            return;
        }

        _hintDevice = resolved;
        if (raiseEvent)
        {
            DeviceChanged?.Invoke();
        }
    }

    private void OnJoyConnectionChanged(long device, bool connected)
    {
        if (connected)
        {
            InputDeviceKind layout = GamepadLayouts.Detect((int)device);
            Log.Info("Controls", $"Геймпад подключён: устройство {device} ({layout}).");
            return;
        }

        Log.Info("Controls", $"Геймпад отключён: устройство {device}.");
        if (_lastJoyDevice == (int)device || _lastJoyDevice < 0)
        {
            _lastJoyDevice = -1;
            SetLastDevice(InputDeviceKind.KeyboardMouse, -1);
        }

        ForceReleaseAll();
        StopVibration();
    }

    // ------------------------------------------------------------------ Покадровое состояние действий

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _consumed.Clear();
        foreach (InputAction action in InputRepeatRules.RepeatableActions)
        {
            _repeatThisFrame.Remove(action);
        }

        double dt = Math.Max(0.0, delta);
        bool shiftHeld = GodotInput.IsPhysicalKeyPressed(Key.Shift);
        foreach (InputAction action in Enum.GetValues<InputAction>())
        {
            string name = action.ToActionName();
            bool physical = _appFocused && GodotInput.IsActionPressed(name);
            bool shadowed = physical && shiftHeld && KeyboardChordRules.IsShadowedByShift(action);
            if (!physical)
            {
                // Клавиша физически отпущена: тень снимается, повторное нажатие снова даёт фронт.
                _shiftShadowedDown.Remove(action);
            }
            else if (shadowed)
            {
                // Держим «тень» до физического отпускания: иначе отпускание Shift при зажатом Tab
                // выдало бы ложный фронт UiTabNext/MapToggle.
                _shiftShadowedDown.Add(action);
            }

            bool raw = physical && !shadowed;
            if (_requireRelease.Contains(action))
            {
                if (!raw)
                {
                    _requireRelease.Remove(action);
                }

                raw = false;
            }

            bool wasDown = _isDown.TryGetValue(action, out bool previous) && previous;
            bool fresh = raw && !wasDown && !_shiftShadowedDown.Contains(action);
            _isDown[action] = raw;
            _pressedThisFrame[action] = fresh;

            if (InputRepeatRules.IsRepeatable(action))
            {
                UpdateRepeat(action, raw, fresh, dt);
            }
        }
    }

    private void UpdateRepeat(InputAction action, bool down, bool fresh, double dt)
    {
        if (!down)
        {
            _repeatElapsed[action] = 0.0;
            _repeatAccum[action] = 0.0;
            _repeatFired.Remove(action);
            return;
        }

        if (fresh)
        {
            _repeatElapsed[action] = 0.0;
            _repeatAccum[action] = 0.0;
            _repeatFired.Remove(action);
            return;
        }

        double elapsed = _repeatElapsed.GetValueOrDefault(action) + dt;
        _repeatElapsed[action] = elapsed;
        if (!_repeatFired.Contains(action))
        {
            if (elapsed >= InputTuning.RepeatDelaySeconds)
            {
                _repeatFired.Add(action);
                _repeatAccum[action] = 0.0;
                _repeatThisFrame.Add(action);
            }

            return;
        }

        double accum = _repeatAccum.GetValueOrDefault(action) + dt;
        if (accum >= InputTuning.RepeatRateSeconds)
        {
            accum -= InputTuning.RepeatRateSeconds;
            _repeatThisFrame.Add(action);
        }

        _repeatAccum[action] = accum;
    }

    /// <summary>Нажато ли действие (с учётом фокуса и release-гейта).</summary>
    public static bool IsPressed(InputAction action) =>
        Instance is not null && Instance._isDown.TryGetValue(action, out bool down) && down;

    /// <summary>Фронт нажатия действия в текущем кадре.</summary>
    public static bool PressedOnce(InputAction action) => Instance is not null && Instance.PressedOnceInternal(action);

    /// <summary>Синоним <see cref="PressedOnce"/> для панелей (один фронт на кадр).</summary>
    public static bool JustPressed(InputAction action) => PressedOnce(action);

    private bool PressedOnceInternal(InputAction action) =>
        _pressedThisFrame.TryGetValue(action, out bool fresh) && fresh && !_consumed.Contains(action);

    /// <summary>Повтор для списков: на клавиатуре один шаг на нажатие, на геймпаде — автоповтор.</summary>
    public static bool RepeatPressed(InputAction action)
    {
        if (Instance is null)
        {
            return false;
        }

        if (Instance.PressedOnceInternal(action))
        {
            return true;
        }

        if (GamepadLayouts.ResolveHintDevice(Instance._lastDevice, Instance._settings.HintLayout) == InputDeviceKind.KeyboardMouse)
        {
            return false;
        }

        return Instance._repeatThisFrame.Contains(action) && !Instance._consumed.Contains(action);
    }

    /// <summary>Помечает фронт действия использованным до конца кадра.</summary>
    public static bool Consume(InputAction action)
    {
        if (Instance is null)
        {
            return false;
        }

        bool was = Instance.PressedOnceInternal(action) || Instance._repeatThisFrame.Contains(action);
        Instance._consumed.Add(action);
        Instance._pressedThisFrame[action] = false;
        Instance._repeatThisFrame.Remove(action);
        return was;
    }

    /// <summary>Сила действия 0..1 (клавиша = 1, стик/триггер — аналог с мёртвой зоной InputMap).</summary>
    public static float Strength(InputAction action)
    {
        if (Instance is null || !Instance._appFocused)
        {
            return 0f;
        }

        return GodotInput.GetActionStrength(action.ToActionName());
    }

    /// <summary>Ось из двух действий: positive − negative, диапазон −1..1.</summary>
    public static float Axis(InputAction negative, InputAction positive) => Strength(positive) - Strength(negative);

    /// <summary>Устанавливает раскладку текущей сессии, в том числе при подключении к хосту.</summary>
    public static void SetFlightMode(FlightMode mode)
    {
        if (Instance is null || Instance._flightMode == mode)
        {
            return;
        }

        Instance._flightMode = mode;
        ReloadBindings();
    }

    /// <summary>Цифровая часть полётной оси (клавиатура и кнопки геймпада).</summary>
    public static bool FlightButton(InputAction action) =>
        Instance is { _appFocused: true } && GodotInput.IsActionPressed(InputBindings.AxisNames(action).Buttons);

    /// <summary>Значение стика без порога InputMap. Пользовательская мёртвая зона применяется в ядре.</summary>
    public static double FlightStick(InputAction negative, InputAction positive) =>
        Instance is { _appFocused: true }
            ? GodotInput.GetActionRawStrength(InputBindings.AxisNames(positive).Stick)
                - GodotInput.GetActionRawStrength(InputBindings.AxisNames(negative).Stick)
            : 0.0;

    /// <summary>Проверяет, является ли событие нажатием указанного действия (для Control/_Input).</summary>
    public static bool EventIsActionPressed(InputEvent @event, InputAction action) =>
        @event.IsActionPressed(action.ToActionName());

    /// <summary>Проверяет, является ли событие отпусканием указанного действия.</summary>
    public static bool EventIsActionReleased(InputEvent @event, InputAction action) =>
        @event.IsActionReleased(action.ToActionName());

    // ------------------------------------------------------------------ Настройки, подсказки, вибрация

    /// <summary>Перечитывает настройки управления (после изменения в панели настроек).</summary>
    public static void NotifySettingsChanged()
    {
        if (Instance is null)
        {
            return;
        }

        Instance._settings = SettingsStore.Current.Controls;
        Instance.UpdateHintDevice(raiseEvent: true);
        DeviceChanged?.Invoke();
    }

    /// <summary>Полная перерегистрация InputMap из настроек (сброс/override привязок).</summary>
    public static void ReloadBindings()
    {
        if (Instance is null)
        {
            return;
        }

        Instance._settings = SettingsStore.Current.Controls;
        InputBindings.RegisterAll(Instance._settings, Instance._flightMode);
        Instance.UpdateHintDevice(raiseEvent: true);
        DeviceChanged?.Invoke();
    }

    /// <summary>Глиф действия под текущее устройство подсказок: «[E]», «(A)», «✕».</summary>
    public static string Prompt(InputAction action) =>
        PromptFormatter.Prompt(action, HintDevice, Instance is not null && Instance._asciiFallback);

    /// <summary>Глиф без обёртки (для клавиши-бокса или компактной строки).</summary>
    public static string Glyph(InputAction action) =>
        PromptFormatter.Glyph(action, HintDevice, Instance is not null && Instance._asciiFallback);

    /// <summary>Подставляет глифы действий в шаблон под текущее устройство.</summary>
    public static string Format(string template) =>
        PromptFormatter.Format(template, HintDevice, Instance is not null && Instance._asciiFallback);

    /// <summary>Подсказка главного меню (пусто, если подсказки выключены).</summary>
    public static string MainMenuHint() => HintOrEmpty(PromptFormatter.MainMenuHint(HintDevice, Ascii));

    /// <summary>Длинная подсказка полёта для HUD.</summary>
    public static string FlightHelp() => HintOrEmpty(PromptFormatter.FlightHelp(
        HintDevice, Ascii, Instance?._flightMode ?? FlightMode.EliteAligned));

    /// <summary>Короткая контекстная подсказка полёта для HUD (полный список — в путеводителе).</summary>
    public static string FlightHelpCompact() => HintOrEmpty(PromptFormatter.FlightHelpCompact(
        HintDevice, Ascii, Instance?._flightMode ?? FlightMode.EliteAligned));

    /// <summary>Короткая подсказка полёта.</summary>
    public static string FlightHintShort() => HintOrEmpty(PromptFormatter.FlightHintShort(HintDevice, Ascii));

    /// <summary>Фрагмент подсказки «дневник пилота» (« · [U] — дневник»; на геймпаде — пусто).</summary>
    public static string DiaryHint() => HintOrEmpty(PromptFormatter.DiaryHint(HintDevice, Ascii));

    /// <summary>Подсказка фоторежима полёта (обзор, зум, фильтр, скриншот).</summary>
    public static string PhotoModeHint() => PromptFormatter.PhotoModeHint(HintDevice, Ascii);

    /// <summary>Короткая подсказка управления текстовым чатом.</summary>
    public static string ChatHint() => PromptFormatter.ChatHint(HintDevice, Ascii);

    /// <summary>Подсказка станции.</summary>
    /// <param name="firstPerson">Включён ли вид от первого лица (Z / R3).</param>
    public static string StationHint(bool firstPerson = false) =>
        HintOrEmpty(PromptFormatter.StationHint(HintDevice, Ascii, firstPerson));

    /// <summary>Подсказка прогулки внутри корабля.</summary>
    /// <param name="firstPerson">Включён ли вид от первого лица (Z / R3).</param>
    public static string ShipInteriorHint(bool firstPerson = false) =>
        HintOrEmpty(PromptFormatter.ShipInteriorHint(HintDevice, Ascii, firstPerson));

    /// <summary>Подсказка информационной панели интерьера корабля.</summary>
    public static string ShipInteriorPanelHint() => PromptFormatter.ShipInteriorPanelHint(HintDevice, Ascii);

    /// <summary>Подсказка сцены старта.</summary>
    public static string StationLaunchHint() => PromptFormatter.StationLaunchHint(HintDevice, Ascii);

    /// <summary>Подсказка интро.</summary>
    public static string IntroHint(bool airlock) => PromptFormatter.IntroHint(HintDevice, airlock, Ascii);

    /// <summary>Подсказка доски контрактов.</summary>
    public static string MissionBoardHint(bool hasActive, bool hasOffers) =>
        PromptFormatter.MissionBoardHint(HintDevice, hasActive, hasOffers, Ascii);

    /// <summary>Подсказка рынка.</summary>
    public static string MarketHint() => PromptFormatter.MarketHint(HintDevice, Ascii);

    /// <summary>Подсказка карты.</summary>
    public static string MapHint() => PromptFormatter.MapHint(HintDevice, Ascii);

    /// <summary>Подсказка бортового ПК.</summary>
    public static string ComputerHint(int selectedProgram) =>
        PromptFormatter.ComputerHint(HintDevice, selectedProgram, Ascii);

    /// <summary>Подсказка путеводителя (список).</summary>
    public static string GuideListHint() => PromptFormatter.GuideListHint(HintDevice, Ascii);

    /// <summary>Подсказка путеводителя (статья).</summary>
    public static string GuideArticleHint(bool teaser) => PromptFormatter.GuideArticleHint(HintDevice, teaser, Ascii);

    /// <summary>Подсказка диалога.</summary>
    public static string DialogueHint() => PromptFormatter.DialogueHint(HintDevice, Ascii);

    /// <summary>Подсказка доски контрактов хаба.</summary>
    public static string HubBoardHint(bool hasOffers, bool hasActive) =>
        PromptFormatter.HubBoardHint(HintDevice, hasOffers, hasActive, Ascii);

    /// <summary>Подпись кнопки «Ещё рейс».</summary>
    public static string SummaryNextLabel() => PromptFormatter.SummaryNextLabel(HintDevice, Ascii);

    /// <summary>Подпись кнопки выхода с «Полётного листа».</summary>
    public static string SummaryExitLabel() => PromptFormatter.SummaryExitLabel(HintDevice, Ascii);

    /// <summary>Подсказка палитры команд.</summary>
    public static string PaletteHint() => PromptFormatter.PaletteHint(HintDevice, Ascii);

    /// <summary>Подсказка футера настроек.</summary>
    public static string SettingsFooterHint() => PromptFormatter.SettingsFooterHint(HintDevice, Ascii);

    /// <summary>Подпись удержания расторжения контракта.</summary>
    public static string HoldAbandonLabel() => PromptFormatter.HoldAbandonLabel(HintDevice, Ascii);

    /// <summary>Подпись удержания выхода в меню.</summary>
    public static string HoldExitLabel() => PromptFormatter.HoldExitLabel(HintDevice, Ascii);

    /// <summary>Короткое имя действия по-русски.</summary>
    public static string ActionName(InputAction action) => PromptFormatter.ActionName(action);

    /// <summary>ASCII-fallback для PS-глифов (если в шрифте нет символов).</summary>
    public static bool AsciiFallback => Instance is not null && Instance._asciiFallback;

    private static bool Ascii => Instance is not null && Instance._asciiFallback;

    private static string HintOrEmpty(string text) => ShowHints ? text : string.Empty;

    /// <summary>Короткая вибрация геймпада (если включена в настройках и есть устройство).</summary>
    public static void Vibrate(float weak, float strong, float seconds = 0.15f)
    {
        if (Instance is null || !Instance._settings.VibrationEnabled || Instance._headless)
        {
            return;
        }

        if (!PromptFormatter.IsGamepad(Instance._lastDevice))
        {
            return;
        }

        int device = Instance._lastJoyDevice >= 0 ? Instance._lastJoyDevice : 0;
        try
        {
            GodotInput.StartJoyVibration(device, Mathf.Clamp(weak, 0f, 1f), Mathf.Clamp(strong, 0f, 1f), Mathf.Max(0.01f, seconds));
        }
        catch (Exception)
        {
            // Вибрация — необязательная функция; отсутствие поддержки не должно ломать игру.
        }
    }

    /// <summary>Останавливает вибрацию геймпада.</summary>
    public static void StopVibration()
    {
        if (Instance is null || Instance._headless)
        {
            return;
        }

        int device = Instance._lastJoyDevice >= 0 ? Instance._lastJoyDevice : 0;
        try
        {
            GodotInput.StopJoyVibration(device);
        }
        catch (Exception)
        {
            // См. Vibrate.
        }
    }
}
