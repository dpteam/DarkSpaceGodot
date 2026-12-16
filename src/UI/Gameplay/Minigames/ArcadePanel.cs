using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Gameplay.Minigames;

/// <summary>Команда управления аркадной панелью (общая для клавиатуры, геймпада, мыши и API).</summary>
public enum ArcadeCommand
{
    /// <summary>Вверх (W / ↑ / D-pad ↑ / стик ↑).</summary>
    Up = 0,

    /// <summary>Вниз (S / ↓ / D-pad ↓ / стик ↓).</summary>
    Down = 1,

    /// <summary>Влево (A / ← / D-pad ← / стик ←).</summary>
    Left = 2,

    /// <summary>Вправо (D / → / D-pad → / стик →).</summary>
    Right = 3,

    /// <summary>Подтверждение / основное действие (Enter / Space / A).</summary>
    Confirm = 4,

    /// <summary>Дополнительное действие (X; в «Очке 21» также S/↓ — «хватит»).</summary>
    Secondary = 5,

    /// <summary>Начать заново (R / Y).</summary>
    Restart = 6,

    /// <summary>Пауза/меню (Esc / Start / B): в игре открывает меню паузы, в меню — закрывает панель.</summary>
    Pause = 7,

    /// <summary>Следующая игра (Tab / E / RB).</summary>
    TabNext = 8,

    /// <summary>Предыдущая игра (Shift+Tab / Q / LB).</summary>
    TabPrev = 9,

    /// <summary>Прямой выбор игры 1 («Змейка»).</summary>
    SelectGame1 = 10,

    /// <summary>Прямой выбор игры 2 («Дартс»).</summary>
    SelectGame2 = 11,

    /// <summary>Прямой выбор игры 3 («Очко 21»).</summary>
    SelectGame3 = 12,

    /// <summary>Сетевой стол / мультиплеер в буфете (M / Back / кнопка «СТОЛ [M]»).</summary>
    Multiplayer = 13,
}

/// <summary>
/// Самостоятельная PS1-панель аркадного автомата «Аркада Архимандита-16» (640×480):
/// три вкладки-игры — «Змейка на Archi-16», «Дартс колобка» и «Очко 21» — с сессионными
/// рекордами, паузой, управлением с клавиатуры/мыши/геймпада и процедурной отрисовкой без
/// внешних ассетов.
/// </summary>
/// <remarks>
/// <para>
/// Панель полностью автономна: не зависит от сети, экипажа, снимка мира, кредитов и хаба.
/// Вся логика находится в <see cref="DarkSpace.Core.Minigames"/> (чистый C#), панель лишь
/// вызывает её и рисует состояние. «Фишки Аркады» в «Очке 21» и рекорды существуют только
/// в памяти текущей сессии и нигде не сохраняются.
/// </para>
/// <para>
/// Интеграция: добавьте панель на <see cref="CanvasLayer"/> (или используйте
/// <see cref="ArcadePanelFactory.Open"/>) и вызовите <see cref="Open"/>. Пока панель открыта,
/// она перехватывает весь ввод и помечает события обработанными, поэтому родительские сцены
/// не получают нажатий; при наличии autoload'а <c>Controls</c> панель кладёт
/// <see cref="InputContext.StationModal"/> на стек контекстов (освобождая мышь) и снимает его
/// при закрытии. Событие <see cref="Closed"/> поднимается ровно один раз при закрытии.
/// </para>
/// <para>
/// Управление: <c>Tab/E</c> / <c>Shift+Tab/Q</c> / <c>1–3</c> или клик по вкладке — выбор игры;
/// <c>Esc</c> — меню паузы (повторный <c>Esc</c> в меню — закрыть автомат);
/// <c>Enter/Space</c> — подтверждение; <c>R</c> — заново; стрелки/<c>WASD</c> — игровые действия.
/// Геймпад: D-pad/левый стик, <c>A</c> — подтверждение, <c>X</c> — дополнительно, <c>Y</c> — заново,
/// <c>Start/B</c> — пауза/назад, <c>LB/RB</c> — вкладки. Мышь: вкладки, кнопки действий, ПКМ — пауза;
/// тач: тап — клик по кнопке, долгий тап — пауза.
/// </para>
/// </remarks>
public partial class ArcadePanel : Control
{
    /// <summary>Количество игр в автомате.</summary>
    public const int GameCount = 3;

    private const double NavRepeatDelay = 0.28;
    private const double NavRepeatInterval = 0.055;
    private const double MaxProcessDeltaSeconds = 1.0;
    private const int MaxSnakeStepsPerFrame = 8;
    private const int MaxRepeatStepsPerFrame = 6;
    private const float StickPressThreshold = 0.5f;
    private const float StickReleaseThreshold = 0.35f;

    private ArcadeSession _session = new(ArcadeSeeds.DefaultRootSeed);
    private SnakeGame _snake = null!;
    private DartsGame _darts = null!;
    private TwentyOneGame _cards = null!;
    private int _activeGame;
    private bool _isOpen;
    private bool _pauseMenuOpen;
    private bool _snakePausedByMenu;
    private ulong _openedFrame;
    private double _snakeAccumulatorMs;
    private double _dartsAimDegrees = DartsRules.DefaultAimDegrees;
    private double _dartsPower = DartsRules.DefaultPower;
    private DartThrow? _lastThrow;
    private bool _hasLastLanding;
    private double _lastLandedAngle;
    private double _lastLandedRadius;
    private readonly List<DartSegment> _dartsTurnDarts = new();
    private Key _heldNavKey = Key.None;
    private ArcadeCommand? _stickDirection;
    private float _stickX;
    private float _stickY;
    private double _repeatCountdown;
    private int _hoverIndex = -1;
    private readonly PointerGestureTracker _touch = new();
    private bool _pushedModalContext;
    private bool _mouseModeCaptured;
    private GodotInput.MouseModeEnum _previousMouseMode = GodotInput.MouseModeEnum.Visible;

    private readonly List<ClickTarget> _clickTargets = new();

    private readonly struct ClickTarget
    {
        public ClickTarget(Rect2 rect, ArcadeCommand command)
        {
            Rect = rect;
            Command = command;
        }

        public Rect2 Rect { get; }

        public ArcadeCommand Command { get; }
    }

    /// <summary>Панель закрыта (по <c>Esc</c> в меню паузы, <see cref="Close"/> или клику «Закрыть автомат»).</summary>
    public event Action? Closed;

    /// <summary>Активная игра сменилась (аргумент — индекс 0..2: змейка, дартс, очко 21).</summary>
    public event Action<int>? GameChanged;

    /// <summary>
    /// Запрошен переход к сетевым столам (клавиша <c>M</c>, геймпад <c>Back</c>, кнопка
    /// «СТОЛ [M]» или пункт меню паузы). Панель остаётся открытой — закрытием и открытием
    /// <see cref="ArcadeMatchPanel"/> управляет владелец (например, <c>StationHubController</c>).
    /// </summary>
    public event Action? MultiplayerRequested;

    /// <summary>Открыта ли панель в данный момент.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Индекс активной игры (0 — змейка, 1 — дартс, 2 — очко 21).</summary>
    public int ActiveGameIndex => _activeGame;

    /// <summary>Активная игра.</summary>
    public ArcadeGameKind ActiveGame => (ArcadeGameKind)_activeGame;

    /// <summary>Открыто ли меню паузы поверх игры.</summary>
    public bool IsPauseMenuOpen => _pauseMenuOpen;

    /// <summary>Текущая сессия (рекорды и счётчики сидов).</summary>
    public ArcadeSession Session => _session;

    /// <summary>Текущее состояние «Змейки».</summary>
    public SnakeGame Snake => _snake;

    /// <summary>Текущее состояние «Дартса».</summary>
    public DartsGame Darts => _darts;

    /// <summary>Текущее состояние «Очка 21».</summary>
    public TwentyOneGame Cards => _cards;

    /// <summary>Текущий угол прицела в «Дартсе», градусы (0° — центр сектора 20, по часовой).</summary>
    public double DartsAimAngle => _dartsAimDegrees;

    /// <summary>Текущая сила броска в «Дартсе» (0..1).</summary>
    public double DartsPower => _dartsPower;

    /// <summary>Включены ли короткие процедурные UI-звуки через <see cref="AudioDirector.PlayUi"/>.</summary>
    public bool UiSoundsEnabled { get; set; } = true;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
        SetProcessInput(true);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        ReleasePointerState();
    }

    /// <summary>
    /// Открывает автомат на выбранной игре и начинает новую сессию с указанным корневым сидом
    /// (или <see cref="ArcadeSeeds.DefaultRootSeed"/>). Повторный вызов переоткрывает панель
    /// без события <see cref="Closed"/>.
    /// </summary>
    /// <param name="initialGame">Индекс начальной игры 0..2 (0 — змейка, 1 — дартс, 2 — очко 21).</param>
    /// <param name="seed">Корневой сид сессии; <see langword="null"/> — детерминированный сид по умолчанию.</param>
    public void Open(int initialGame = 0, ulong? seed = null)
    {
        bool wasOpen = _isOpen;
        ulong rootSeed = seed ?? ArcadeSeeds.DefaultRootSeed;
        _session = new ArcadeSession(rootSeed);
        _snake = SnakeGame.Create(_session.NextSeed(ArcadeGameKind.Snake));
        _darts = DartsGame.Create(_session.NextSeed(ArcadeGameKind.Darts));
        _cards = TwentyOneGame.Create(_session.NextSeed(ArcadeGameKind.Cards));
        _session.RecordCardsChips(TwentyOneRules.StartingChips);
        if (_cards.Phase == TwentyOnePhase.RoundOver)
        {
            _session.RecordCardsChips(_cards.Chips);
        }

        _activeGame = Math.Clamp(initialGame, 0, GameCount - 1);
        _pauseMenuOpen = false;
        _snakePausedByMenu = false;
        _snakeAccumulatorMs = 0.0;
        _dartsAimDegrees = DartsRules.DefaultAimDegrees;
        _dartsPower = DartsRules.DefaultPower;
        _lastThrow = null;
        _hasLastLanding = false;
        _lastLandedAngle = 0.0;
        _lastLandedRadius = 0.0;
        _dartsTurnDarts.Clear();
        _heldNavKey = Key.None;
        _stickDirection = null;
        _stickX = 0f;
        _stickY = 0f;
        _repeatCountdown = 0.0;
        _hoverIndex = -1;
        _clickTargets.Clear();
        _touch.Reset();
        _openedFrame = Engine.GetProcessFrames();
        _isOpen = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        if (!wasOpen)
        {
            AcquirePointerRelease();
            PlayCue(UiCue.PanelOpen);
        }

        QueueRedraw();
    }

    /// <summary>
    /// Закрывает панель, возвращает режим мыши/контекст ввода и поднимает <see cref="Closed"/>.
    /// Повторный вызов — безопасный no-op.
    /// </summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        _pauseMenuOpen = false;
        _snakePausedByMenu = false;
        _heldNavKey = Key.None;
        _stickDirection = null;
        _repeatCountdown = 0.0;
        _hoverIndex = -1;
        _clickTargets.Clear();
        _touch.Reset();
        Visible = false;
        ReleasePointerState();
        PlayCue(UiCue.PanelClose);
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>
    /// Переключает активную игру (без меню паузы); «Змейка» при уходе с неё ставится на паузу.
    /// </summary>
    /// <param name="gameIndex">Индекс игры 0..2.</param>
    public void SelectGame(int gameIndex)
    {
        if (!_isOpen || _pauseMenuOpen || gameIndex < 0 || gameIndex >= GameCount)
        {
            return;
        }

        SwitchGame(gameIndex);
    }

    /// <summary>
    /// Обрабатывает команду управления (то же, что делают клавиатура, геймпад и мышь).
    /// Удобно для headless-тестов и интеграции; возвращает <see langword="true"/>, если панель
    /// открыта и команда принята (поглощена).
    /// </summary>
    /// <param name="command">Команда.</param>
    /// <returns><see langword="true"/>, если команда обработана открытой панелью.</returns>
    public bool HandleCommand(ArcadeCommand command)
    {
        if (!_isOpen)
        {
            return false;
        }

        if (_pauseMenuOpen)
        {
            return HandlePauseMenuCommand(command);
        }

        switch (command)
        {
            case ArcadeCommand.TabNext:
                SwitchGame((_activeGame + 1) % GameCount);
                return true;
            case ArcadeCommand.TabPrev:
                SwitchGame((_activeGame + GameCount - 1) % GameCount);
                return true;
            case ArcadeCommand.SelectGame1:
                SwitchGame(0);
                return true;
            case ArcadeCommand.SelectGame2:
                SwitchGame(1);
                return true;
            case ArcadeCommand.SelectGame3:
                SwitchGame(2);
                return true;
            case ArcadeCommand.Pause:
                OpenPauseMenu();
                return true;
            case ArcadeCommand.Multiplayer:
                RequestMultiplayer();
                return true;
        }

        switch ((ArcadeGameKind)_activeGame)
        {
            case ArcadeGameKind.Snake:
                return HandleSnakeCommand(command);
            case ArcadeGameKind.Darts:
                return HandleDartsCommand(command);
            default:
                return HandleCardsCommand(command);
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            _touch.Reset();
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            HandleCommand(ArcadeCommand.Pause);
        }

        double dt = double.IsFinite(delta) ? Math.Clamp(delta, 0.0, MaxProcessDeltaSeconds) : 0.0;
        UpdateHeldNavigation(dt);
        if (_activeGame == (int)ArcadeGameKind.Snake && !_pauseMenuOpen && _snake.Status == SnakeStatus.Running)
        {
            TickSnake(dt);
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            return;
        }

        // Событие, которым открыли панель (тот же кадр), не должно сразу управлять игрой.
        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        switch (@event)
        {
            case InputEventKey keyEvent:
                HandleKeyEvent(keyEvent);
                ConsumeInput();
                return;

            case InputEventJoypadButton joyButton:
                if (joyButton.Pressed)
                {
                    ArcadeCommand? command = MapJoyButton(joyButton.ButtonIndex);
                    if (command.HasValue)
                    {
                        HandleCommand(command.Value);
                    }
                }

                ConsumeInput();
                return;

            case InputEventJoypadMotion joyMotion:
                HandleJoyAxis(joyMotion);
                ConsumeInput();
                return;

            case InputEventScreenTouch:
            case InputEventScreenDrag:
                HandleTouchEvent(@event);
                ConsumeInput();
                return;

            case InputEventMouseMotion mouseMotion:
                if (PointerGestureTracker.IsEmulatedMouse(mouseMotion))
                {
                    ConsumeInput();
                    return;
                }

                UpdateHover(PointerGestureTracker.ToLocal(this, mouseMotion.Position));
                ConsumeInput();
                return;

            case InputEventMouseButton mouseButton:
                if (PointerGestureTracker.IsEmulatedMouse(mouseButton))
                {
                    ConsumeInput();
                    return;
                }

                if (mouseButton.Pressed)
                {
                    Vector2 local = PointerGestureTracker.ToLocal(this, mouseButton.Position);
                    if (mouseButton.ButtonIndex == MouseButton.Left)
                    {
                        ClickAt(local);
                    }
                    else if (mouseButton.ButtonIndex == MouseButton.Right)
                    {
                        HandleCommand(ArcadeCommand.Pause);
                    }
                }

                ConsumeInput();
                return;
        }
    }

    private void HandleTouchEvent(InputEvent @event)
    {
        Vector2 viewportPosition = @event switch
        {
            InputEventScreenTouch touch => touch.Position,
            InputEventScreenDrag drag => drag.Position,
            _ => Vector2.Zero,
        };
        Vector2 local = PointerGestureTracker.ToLocal(this, viewportPosition);
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        if (gesture is not { } value)
        {
            return;
        }

        switch (value.Kind)
        {
            case PointerGestureKind.Tap:
                ClickAt(new Vector2(value.X, value.Y));
                break;
            case PointerGestureKind.LongPress:
                HandleCommand(ArcadeCommand.Pause);
                break;
        }
    }

    // ------------------------------------------------------------------ Ввод

    private void HandleKeyEvent(InputEventKey keyEvent)
    {
        Key heldKey = GetEffectiveKey(keyEvent);
        if (keyEvent.Pressed && !keyEvent.Echo)
        {
            ArcadeCommand? command = MapKey(keyEvent, heldKey);
            if (command.HasValue)
            {
                if (heldKey != Key.None && MapNavKey(heldKey).HasValue && !_pauseMenuOpen)
                {
                    _heldNavKey = heldKey;
                    _repeatCountdown = NavRepeatDelay;
                }

                HandleCommand(command.Value);
            }

            return;
        }

        if (!keyEvent.Pressed && heldKey == _heldNavKey)
        {
            _heldNavKey = Key.None;
        }
    }

    private void HandleJoyAxis(InputEventJoypadMotion motion)
    {
        if (motion.Axis == JoyAxis.LeftX)
        {
            _stickX = motion.AxisValue;
        }
        else if (motion.Axis == JoyAxis.LeftY)
        {
            _stickY = motion.AxisValue;
        }
        else
        {
            return;
        }

        float threshold = _stickDirection.HasValue ? StickReleaseThreshold : StickPressThreshold;
        ArcadeCommand? direction = null;
        float absX = Math.Abs(_stickX);
        float absY = Math.Abs(_stickY);
        if (absX >= threshold || absY >= threshold)
        {
            if (absX >= absY)
            {
                direction = _stickX < 0f ? ArcadeCommand.Left : ArcadeCommand.Right;
            }
            else
            {
                direction = _stickY < 0f ? ArcadeCommand.Up : ArcadeCommand.Down;
            }
        }

        if (direction == _stickDirection)
        {
            return;
        }

        _stickDirection = direction;
        if (direction.HasValue && !_pauseMenuOpen)
        {
            _repeatCountdown = NavRepeatDelay;
            HandleCommand(direction.Value);
        }
    }

    private void UpdateHover(Vector2 position)
    {
        int hovered = -1;
        for (int i = 0; i < _clickTargets.Count; i++)
        {
            if (_clickTargets[i].Rect.HasPoint(position))
            {
                hovered = i;
                break;
            }
        }

        if (hovered == _hoverIndex)
        {
            return;
        }

        _hoverIndex = hovered;
        if (hovered >= 0)
        {
            PlayCue(UiCue.Hover);
        }

        QueueRedraw();
    }

    private void ClickAt(Vector2 position)
    {
        for (int i = 0; i < _clickTargets.Count; i++)
        {
            if (!_clickTargets[i].Rect.HasPoint(position))
            {
                continue;
            }

            _hoverIndex = i;
            HandleCommand(_clickTargets[i].Command);
            return;
        }

        // В headless-режиме _Draw не вызывается и список целей пуст; вкладки и строки меню паузы
        // имеют фиксированную раскладку, поэтому обрабатываем их напрямую.
        ArcadeCommand? fallback = HitTestStaticTarget(position);
        if (fallback.HasValue)
        {
            HandleCommand(fallback.Value);
        }
    }

    private ArcadeCommand? HitTestStaticTarget(Vector2 position)
    {
        if (_pauseMenuOpen)
        {
            for (int i = 0; i < 4; i++)
            {
                var row = new Rect2(164f, 218f + (i * 28f), 312f, 25f);
                if (row.HasPoint(position))
                {
                    return i switch
                    {
                        0 => ArcadeCommand.Confirm,
                        1 => ArcadeCommand.TabNext,
                        2 => ArcadeCommand.Multiplayer,
                        _ => ArcadeCommand.Pause,
                    };
                }
            }

            return null;
        }

        if (new Rect2(326f, 15f, 104f, 18f).HasPoint(position))
        {
            return ArcadeCommand.Multiplayer;
        }

        for (int i = 0; i < GameCount; i++)
        {
            var tab = new Rect2(TabStartX + (i * (TabW + TabGap)), TabY, TabW, TabH);
            if (tab.HasPoint(position))
            {
                return i switch
                {
                    0 => ArcadeCommand.SelectGame1,
                    1 => ArcadeCommand.SelectGame2,
                    _ => ArcadeCommand.SelectGame3,
                };
            }
        }

        return null;
    }

    private static Key GetEffectiveKey(InputEventKey keyEvent)
        => keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;

    private static ArcadeCommand? MapKey(InputEventKey keyEvent, Key key)
    {
        // Если в событии задана только Keycode (синтетические события/некоторые раскладки),
        // используем её; для Shift+Tab проверяем модификатор.
        Key code = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;
        switch (code)
        {
            case Key.Up:
            case Key.W:
                return ArcadeCommand.Up;
            case Key.Down:
            case Key.S:
                return ArcadeCommand.Down;
            case Key.Left:
            case Key.A:
                return ArcadeCommand.Left;
            case Key.Right:
            case Key.D:
                return ArcadeCommand.Right;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                return ArcadeCommand.Confirm;
            case Key.X:
                return ArcadeCommand.Secondary;
            case Key.R:
                return ArcadeCommand.Restart;
            case Key.Escape:
                return ArcadeCommand.Pause;
            case Key.Tab:
                return keyEvent.ShiftPressed ? ArcadeCommand.TabPrev : ArcadeCommand.TabNext;
            case Key.Q:
                return ArcadeCommand.TabPrev;
            case Key.E:
                return ArcadeCommand.TabNext;
            case Key.Key1:
                return ArcadeCommand.SelectGame1;
            case Key.Key2:
                return ArcadeCommand.SelectGame2;
            case Key.Key3:
                return ArcadeCommand.SelectGame3;
            case Key.M:
                return ArcadeCommand.Multiplayer;
            default:
                return null;
        }
    }

    private static ArcadeCommand? MapNavKey(Key key) => key switch
    {
        Key.Up or Key.W => ArcadeCommand.Up,
        Key.Down or Key.S => ArcadeCommand.Down,
        Key.Left or Key.A => ArcadeCommand.Left,
        Key.Right or Key.D => ArcadeCommand.Right,
        _ => null,
    };

    private static ArcadeCommand? MapJoyButton(JoyButton button) => button switch
    {
        JoyButton.A => ArcadeCommand.Confirm,
        JoyButton.B => ArcadeCommand.Pause,
        JoyButton.X => ArcadeCommand.Secondary,
        JoyButton.Y => ArcadeCommand.Restart,
        JoyButton.Start => ArcadeCommand.Pause,
        JoyButton.LeftShoulder => ArcadeCommand.TabPrev,
        JoyButton.RightShoulder => ArcadeCommand.TabNext,
        JoyButton.DpadUp => ArcadeCommand.Up,
        JoyButton.DpadDown => ArcadeCommand.Down,
        JoyButton.DpadLeft => ArcadeCommand.Left,
        JoyButton.DpadRight => ArcadeCommand.Right,
        JoyButton.Back => ArcadeCommand.Multiplayer,
        _ => null,
    };

    private void UpdateHeldNavigation(double dt)
    {
        ArcadeCommand? held = GetHeldNavigationCommand();
        if (!held.HasValue || !IsNavigationRepeatable(held.Value))
        {
            _repeatCountdown = NavRepeatDelay;
            return;
        }

        _repeatCountdown -= dt;
        int guard = 0;
        while (_repeatCountdown <= 0.0 && guard < MaxRepeatStepsPerFrame)
        {
            _repeatCountdown += NavRepeatInterval;
            guard++;
            HandleCommand(held.Value);
            if (!_isOpen || _pauseMenuOpen)
            {
                return;
            }
        }

        if (_repeatCountdown <= 0.0)
        {
            _repeatCountdown = NavRepeatInterval;
        }
    }

    private ArcadeCommand? GetHeldNavigationCommand()
    {
        if (_heldNavKey != Key.None)
        {
            return MapNavKey(_heldNavKey);
        }

        return _stickDirection;
    }

    private bool IsNavigationRepeatable(ArcadeCommand command)
    {
        if (_pauseMenuOpen)
        {
            return false;
        }

        if (command is not (ArcadeCommand.Up or ArcadeCommand.Down or ArcadeCommand.Left or ArcadeCommand.Right))
        {
            return false;
        }

        return (ArcadeGameKind)_activeGame switch
        {
            ArcadeGameKind.Darts => true,
            ArcadeGameKind.Cards => command is ArcadeCommand.Left or ArcadeCommand.Right,
            _ => false,
        };
    }

    // ------------------------------------------------------------------ Меню паузы и вкладки

    private void OpenPauseMenu()
    {
        _pauseMenuOpen = true;
        _snakePausedByMenu = false;
        if (_activeGame == (int)ArcadeGameKind.Snake && _snake.Status == SnakeStatus.Running)
        {
            _snake = _snake.TogglePause();
            _snakePausedByMenu = true;
        }

        _heldNavKey = Key.None;
        _stickDirection = null;
        _repeatCountdown = 0.0;
        _hoverIndex = -1;
        PlayCue(UiCue.PanelOpen);
        QueueRedraw();
    }

    private bool HandlePauseMenuCommand(ArcadeCommand command)
    {
        switch (command)
        {
            case ArcadeCommand.Confirm:
                ClosePauseMenu(resume: true);
                return true;
            case ArcadeCommand.TabNext:
                ClosePauseMenu(resume: true);
                SwitchGame((_activeGame + 1) % GameCount);
                return true;
            case ArcadeCommand.TabPrev:
                ClosePauseMenu(resume: true);
                SwitchGame((_activeGame + GameCount - 1) % GameCount);
                return true;
            case ArcadeCommand.SelectGame1:
                ClosePauseMenu(resume: true);
                SwitchGame(0);
                return true;
            case ArcadeCommand.SelectGame2:
                ClosePauseMenu(resume: true);
                SwitchGame(1);
                return true;
            case ArcadeCommand.SelectGame3:
                ClosePauseMenu(resume: true);
                SwitchGame(2);
                return true;
            case ArcadeCommand.Multiplayer:
                ClosePauseMenu(resume: true);
                RequestMultiplayer();
                return true;
            case ArcadeCommand.Pause:
                Close();
                return true;
            default:
                return true;
        }
    }

    private void RequestMultiplayer()
    {
        PlayCue(UiCue.Click);
        MultiplayerRequested?.Invoke();
    }

    private void ClosePauseMenu(bool resume)
    {
        _pauseMenuOpen = false;
        if (resume && _snakePausedByMenu && _snake.Status == SnakeStatus.Paused)
        {
            _snake = _snake.TogglePause();
        }

        _snakePausedByMenu = false;
        _heldNavKey = Key.None;
        _stickDirection = null;
        _repeatCountdown = 0.0;
        _hoverIndex = -1;
        PlayCue(UiCue.PanelClose);
        QueueRedraw();
    }

    private void SwitchGame(int target)
    {
        target = ((target % GameCount) + GameCount) % GameCount;
        if (target == _activeGame)
        {
            return;
        }

        if (_activeGame == (int)ArcadeGameKind.Snake && _snake.Status == SnakeStatus.Running)
        {
            _snake = _snake.TogglePause();
        }

        _activeGame = target;
        _hoverIndex = -1;
        _heldNavKey = Key.None;
        _stickDirection = null;
        _repeatCountdown = 0.0;
        PlayCue(UiCue.Hover);
        QueueRedraw();
        GameChanged?.Invoke(_activeGame);
    }

    // ------------------------------------------------------------------ Команды игр

    private bool HandleSnakeCommand(ArcadeCommand command)
    {
        switch (command)
        {
            case ArcadeCommand.Up:
                _snake = _snake.QueueDirection(SnakeDirection.Up);
                QueueRedraw();
                return true;
            case ArcadeCommand.Down:
                _snake = _snake.QueueDirection(SnakeDirection.Down);
                QueueRedraw();
                return true;
            case ArcadeCommand.Left:
                _snake = _snake.QueueDirection(SnakeDirection.Left);
                QueueRedraw();
                return true;
            case ArcadeCommand.Right:
                _snake = _snake.QueueDirection(SnakeDirection.Right);
                QueueRedraw();
                return true;
            case ArcadeCommand.Confirm:
                if (_snake.IsGameOver)
                {
                    RestartSnake();
                }
                else
                {
                    bool wasRunning = _snake.Status == SnakeStatus.Running;
                    _snake = _snake.TogglePause();
                    PlayCue(wasRunning ? UiCue.ToggleOff : UiCue.ToggleOn);
                    QueueRedraw();
                }

                return true;
            case ArcadeCommand.Secondary:
                if (_snake.IsGameOver)
                {
                    RestartSnake();
                }

                return true;
            case ArcadeCommand.Restart:
                RestartSnake();
                return true;
            default:
                return true;
        }
    }

    private void RestartSnake()
    {
        _snake = _snake.Restart(_session.NextSeed(ArcadeGameKind.Snake));
        _snakeAccumulatorMs = 0.0;
        _snakePausedByMenu = false;
        PlayCue(UiCue.Click);
        QueueRedraw();
    }

    private bool HandleDartsCommand(ArcadeCommand command)
    {
        switch (command)
        {
            case ArcadeCommand.Left:
                _dartsAimDegrees = DartsRules.NormalizeAngle(_dartsAimDegrees - DartsRules.AimStepDegrees);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;
            case ArcadeCommand.Right:
                _dartsAimDegrees = DartsRules.NormalizeAngle(_dartsAimDegrees + DartsRules.AimStepDegrees);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;
            case ArcadeCommand.Up:
                _dartsPower = SnapPower(_dartsPower + DartsRules.PowerStep);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;
            case ArcadeCommand.Down:
                _dartsPower = SnapPower(_dartsPower - DartsRules.PowerStep);
                PlayCue(UiCue.Slider);
                QueueRedraw();
                return true;
            case ArcadeCommand.Secondary:
                _dartsAimDegrees = DartsRules.SnapAngleToSectorCenter(_dartsAimDegrees);
                PlayCue(UiCue.Click);
                QueueRedraw();
                return true;
            case ArcadeCommand.Confirm:
                ThrowDart();
                return true;
            case ArcadeCommand.Restart:
                RestartDarts();
                return true;
            default:
                return true;
        }
    }

    private void ThrowDart()
    {
        if (_darts.TurnComplete)
        {
            _dartsTurnDarts.Clear();
        }

        DartsThrowResult result = _darts.Throw(_dartsAimDegrees, _dartsPower);
        _darts = result.Next;
        _lastThrow = result.Throw;
        _dartsTurnDarts.Add(result.Throw.Segment);
        _hasLastLanding = true;
        _lastLandedAngle = result.Throw.LandedAngleDegrees;
        _lastLandedRadius = result.Throw.LandedRadius;
        if (result.Throw.TurnCompleted)
        {
            _session.RecordDartsTurn(result.Throw.TurnScore);
            PlayCue(result.Throw.Outcome == DartsTurnOutcome.BelowTarget ? UiCue.Back : UiCue.Confirm);
        }
        else
        {
            PlayCue(UiCue.Click);
        }

        QueueRedraw();
    }

    private void RestartDarts()
    {
        _darts = _darts.Restart(_session.NextSeed(ArcadeGameKind.Darts));
        _dartsAimDegrees = DartsRules.DefaultAimDegrees;
        _dartsPower = DartsRules.DefaultPower;
        _lastThrow = null;
        _hasLastLanding = false;
        _lastLandedAngle = 0.0;
        _lastLandedRadius = 0.0;
        _dartsTurnDarts.Clear();
        PlayCue(UiCue.Click);
        QueueRedraw();
    }

    private bool HandleCardsCommand(ArcadeCommand command)
    {
        switch (command)
        {
            case ArcadeCommand.Left:
                AdjustBet(-TwentyOneRules.BetStep);
                return true;
            case ArcadeCommand.Right:
                AdjustBet(TwentyOneRules.BetStep);
                return true;
            case ArcadeCommand.Confirm:
                if (_cards.Phase == TwentyOnePhase.PlayerTurn)
                {
                    HitCards();
                }
                else if (_cards.CanNextRound)
                {
                    _cards = _cards.NextRound();
                    PlayCue(UiCue.Click);
                    QueueRedraw();
                }
                else
                {
                    PlayCue(UiCue.Denied);
                }

                return true;
            case ArcadeCommand.Secondary:
            case ArcadeCommand.Down:
                if (_cards.Phase == TwentyOnePhase.PlayerTurn)
                {
                    StandCards();
                }
                else
                {
                    PlayCue(UiCue.Click);
                }

                return true;
            case ArcadeCommand.Restart:
                RestartCards();
                return true;
            default:
                return true;
        }
    }

    private void AdjustBet(int delta)
    {
        TwentyOneGame before = _cards;
        TwentyOneGame after = _cards.SetBet(_cards.Bet + delta);
        bool changed = !ReferenceEquals(before, after) && before.Bet != after.Bet;
        _cards = after;
        PlayCue(changed ? UiCue.Slider : UiCue.Denied);
        QueueRedraw();
    }

    private void HitCards()
    {
        _cards = _cards.Hit();
        if (_cards.Phase == TwentyOnePhase.RoundOver)
        {
            _session.RecordCardsChips(_cards.Chips);
            PlayCue(UiCue.Denied);
        }
        else
        {
            PlayCue(UiCue.Click);
        }

        QueueRedraw();
    }

    private void StandCards()
    {
        _cards = _cards.Stand();
        _session.RecordCardsChips(_cards.Chips);
        UiCue cue = _cards.Outcome switch
        {
            TwentyOneOutcome.PlayerWin or TwentyOneOutcome.PlayerBlackjack or TwentyOneOutcome.DealerBust => UiCue.Confirm,
            TwentyOneOutcome.Push => UiCue.Back,
            _ => UiCue.Denied,
        };
        PlayCue(cue);
        QueueRedraw();
    }

    private void RestartCards()
    {
        _cards = _cards.Restart(_session.NextSeed(ArcadeGameKind.Cards));
        _session.RecordCardsChips(_cards.Chips);
        PlayCue(UiCue.Click);
        QueueRedraw();
    }

    private static double SnapPower(double power)
        => Math.Clamp(Math.Round(power, 4), 0.0, 1.0);

    private void TickSnake(double dtSeconds)
    {
        _snakeAccumulatorMs += dtSeconds * 1000.0;
        bool changed = false;
        int guard = 0;
        while (_snakeAccumulatorMs >= _snake.TickIntervalMs && _snake.Status == SnakeStatus.Running && guard < MaxSnakeStepsPerFrame)
        {
            int interval = _snake.TickIntervalMs;
            _snakeAccumulatorMs -= interval;
            int foodBefore = _snake.FoodEaten;
            _snake = _snake.Step();
            changed = true;
            guard++;
            if (_snake.FoodEaten > foodBefore)
            {
                _session.RecordSnakeScore(_snake.Score);
                PlayCue(UiCue.Confirm);
            }

            if (_snake.IsGameOver)
            {
                _snakeAccumulatorMs = 0.0;
                _session.RecordSnakeScore(_snake.Score);
                PlayCue(_snake.Won ? UiCue.ToggleOn : UiCue.Denied);
                break;
            }
        }

        if (_snake.IsGameOver)
        {
            _snakeAccumulatorMs = 0.0;
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    // ------------------------------------------------------------------ Служебное

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }

    private void PlayCue(UiCue cue)
    {
        if (UiSoundsEnabled)
        {
            AudioDirector.PlayUi(cue);
        }
    }

    private void AcquirePointerRelease()
    {
        if (Controls.Instance != null)
        {
            if (!Controls.Current.IsModal())
            {
                Controls.Push(InputContext.StationModal);
                _pushedModalContext = true;
            }

            return;
        }

        if (IsHeadlessDisplay())
        {
            return;
        }

        _previousMouseMode = GodotInput.MouseMode;
        if (_previousMouseMode != GodotInput.MouseModeEnum.Visible)
        {
            GodotInput.MouseMode = GodotInput.MouseModeEnum.Visible;
            _mouseModeCaptured = true;
        }
    }

    private void ReleasePointerState()
    {
        if (_pushedModalContext)
        {
            _pushedModalContext = false;
            if (Controls.Instance != null && Controls.Current == InputContext.StationModal)
            {
                Controls.Pop(InputContext.StationModal);
            }
        }

        if (_mouseModeCaptured)
        {
            _mouseModeCaptured = false;
            if (!IsHeadlessDisplay())
            {
                GodotInput.MouseMode = _previousMouseMode;
            }
        }
    }

    private static bool IsHeadlessDisplay()
        => string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
}
