using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Karaoke;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>Команда управления панелью караоке (общая для клавиатуры, геймпада, мыши и API).</summary>
public enum KaraokeCommand
{
    /// <summary>Вверх / влево (W, ↑, A, ←, D-pad, стик).</summary>
    Up = 0,

    /// <summary>Вниз / вправо (S, ↓, D, →, D-pad, стик).</summary>
    Down = 1,

    /// <summary>Влево (←, A, D-pad ←, стик ←).</summary>
    Left = 2,

    /// <summary>Вправо (→, D, D-pad →, стик →).</summary>
    Right = 3,

    /// <summary>Подтверждение / основное действие (Enter / Space / A).</summary>
    Confirm = 4,

    /// <summary>Нажатие «в такт» в ритм-игре (Space / Enter / A / клик / геймпад A).</summary>
    Hit = 5,

    /// <summary>Назад / выход (Esc / B / ПКМ / Start).</summary>
    Back = 6,
}

/// <summary>Экран панели караоке-автомата.</summary>
public enum KaraokePanelMode
{
    /// <summary>Выбор песни (афиша).</summary>
    Menu = 0,

    /// <summary>Исполнение номера (ритм-дорожка, текст, счёт).</summary>
    Playing = 1,

    /// <summary>Итоги номера (оценка, аплодисменты, реплика).</summary>
    Results = 2,
}

/// <summary>
/// PS1-панель караоке-автомата «Хиты смены» (640×480): выбор из 5 детерминированных песен
/// в лоре Dark Space, ритм-дорожка с падающими нотами, нажатия «в такт» с клавиатуры, мыши и
/// геймпада, счёт/комбо/точность/аплодисменты, финальная оценка и шутливая реплика.
/// </summary>
/// <remarks>
/// <para>
/// Вся логика — в <see cref="DarkSpace.Core.Karaoke"/> (чистый C#, без Godot); панель только
/// вызывает правила и рисует состояние процедурно (переопределённый <c>_Draw</c>, без текстур и
/// звуковых файлов). Аккомпанемент и отклики синтезируются в <c>DarkSpace.Core.Audio</c>
/// (<see cref="KaraokeSynth"/>, <see cref="HubSynth"/>) и играются через <see cref="AudioDirector"/>.
/// </para>
/// <para>
/// Управление: в меню — стрелки/WASD/D-pad/стик/мышь (выбор песни), Enter/Space/A или клик
/// «ПЕТЬ» — начать, 1–5 — сразу запустить песню, Esc/B/ПКМ — закрыть панель. В номере —
/// Space/Enter/A (клавиша A), клик ЛКМ или A на геймпаде — удар в такт, Esc/B — прервать номер
/// и вернуться к выбору. На экране итогов — Enter/Space/A — спеть ещё раз, Esc/B — к выбору.
/// Мышь: клик по строке выбирает песню (наведение синхронизирует выбор), колесо листает песни,
/// ПКМ — назад. Тач: тап — выбор/удар в такт, долгий тап — назад.
/// Пока панель открыта, она поглощает весь ввод; событие открытия в том же кадре игнорируется.
/// Записи сессии (лучший счёт по песне) живут только в памяти панели.
/// </para>
/// </remarks>
public partial class KaraokePanel : Control, IUiHandTarget
{
    private const double MaxProcessDeltaSeconds = 0.25;
    private const float StickPressThreshold = 0.5f;
    private const float StickReleaseThreshold = 0.35f;

    private enum ClickAction
    {
        SelectSong,
        Start,
        Retry,
        Back,
    }

    private readonly struct ClickTarget
    {
        public ClickTarget(Rect2 rect, ClickAction action, int index)
        {
            Rect = rect;
            Action = action;
            Index = index;
        }

        public Rect2 Rect { get; }

        public ClickAction Action { get; }

        public int Index { get; }
    }

    private readonly KaraokeRecords _records = new();
    private readonly List<ClickTarget> _clickTargets = new();

    private ulong _worldSeed = 0x4855424B_4152414FUL;
    private string _stationName = string.Empty;
    private int _systemIndex;
    private bool _isOpen;
    private KaraokePanelMode _mode = KaraokePanelMode.Menu;
    private int _selectedSong;
    private KaraokeChart? _chart;
    private KaraokeGame? _game;
    private KaraokeResult? _result;
    private bool _newRecord;
    private double _pendingMs;
    private double _visualTime;
    private float _resultTime;
    private float _feedbackRemaining;
    private string _feedbackText = string.Empty;
    private Color _feedbackColor = Colors.White;
    private float _milestoneRemaining;
    private ulong _openedFrame;
    private int _hoverIndex = -1;
    private readonly PointerGestureTracker _touch = new();
    private Key _heldNavKey = Key.None;
    private float _stickX;
    private float _stickY;
    private KaraokeCommand? _stickDirection;
    private bool _pushedModalContext;
    private bool _mouseModeCaptured;
    private GodotInput.MouseModeEnum _previousMouseMode = GodotInput.MouseModeEnum.Visible;

    /// <summary>Панель закрыта (Esc/B в меню или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Номер окончен; аргумент — финальный итог (до показа экрана итогов).</summary>
    public event Action<KaraokeResult>? SongFinished;

    /// <summary>Открыта ли панель в данный момент.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущий экран панели (меню выбора, номер, итоги).</summary>
    public KaraokePanelMode Mode => _mode;

    /// <summary>Индекс выбранной/исполняемой песни (0..<see cref="KaraokeCatalog.SongCount"/>−1).</summary>
    public int SelectedSongIndex => _selectedSong;

    /// <summary>Активный чарт (меню — <see langword="null"/>; номер/итоги — чарт песни).</summary>
    public KaraokeChart? Chart => _chart;

    /// <summary>Текущая ритм-игра (в меню — <see langword="null"/>).</summary>
    public KaraokeGame? Game => _game;

    /// <summary>Финальный итог последнего номера (в меню/во время игры — <see langword="null"/>).</summary>
    public KaraokeResult? Result => _result;

    /// <summary>Сессионные рекорды по песням (только в памяти панели).</summary>
    public KaraokeRecords Records => _records;

    /// <summary>Мировой сид, из которого строятся чарты.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Нормализованное название станции для сида чарта.</summary>
    public string StationName => _stationName;

    /// <summary>Был ли последний номер новым рекордом сессии.</summary>
    public bool IsNewRecord => _newRecord;

    /// <summary>Включены ли процедурные звуки панели (отклики, аплодисменты, аккомпанемент).</summary>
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
        if (_isOpen)
        {
            AudioDirector.StopKaraokeLoop();
        }

        ReleasePointerState();
    }

    /// <summary>
    /// Открывает панель на экране выбора песни. Чарты будут строиться из
    /// (<paramref name="worldSeed"/>, <paramref name="stationName"/>, <paramref name="systemIndex"/>)
    /// детерминированно. Повторный вызов переоткрывает панель без события <see cref="Closed"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="stationName">Название станции (регистр и края не важны).</param>
    /// <param name="systemIndex">Индекс системы станции (отрицательный зажимается в 0).</param>
    /// <param name="initialSong">Начальная выбранная песня (нормализуется).</param>
    public void Open(ulong worldSeed, string? stationName = null, int systemIndex = 0, int initialSong = 0)
    {
        bool wasOpen = _isOpen;
        if (wasOpen)
        {
            AudioDirector.StopKaraokeLoop();
        }

        _worldSeed = worldSeed;
        _stationName = (stationName ?? string.Empty).Trim().ToUpperInvariant();
        _systemIndex = Math.Max(0, systemIndex);
        _selectedSong = KaraokeCatalog.NormalizeIndex(initialSong);
        _mode = KaraokePanelMode.Menu;
        _chart = null;
        _game = null;
        _result = null;
        _newRecord = false;
        _pendingMs = 0.0;
        _visualTime = 0.0;
        _resultTime = 0f;
        _feedbackRemaining = 0f;
        _feedbackText = string.Empty;
        _milestoneRemaining = 0f;
        _hoverIndex = -1;
        _clickTargets.Clear();
        _touch.Reset();
        _heldNavKey = Key.None;
        _stickX = 0f;
        _stickY = 0f;
        _stickDirection = null;
        _openedFrame = Engine.GetProcessFrames();
        _isOpen = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        if (!wasOpen)
        {
            AcquirePointerRelease();
        }

        QueueRedraw();
    }

    /// <summary>
    /// Закрывает панель, останавливает аккомпанемент, возвращает режим мыши/контекст и поднимает
    /// <see cref="Closed"/>. Повторный вызов — безопасный no-op.
    /// </summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        AudioDirector.StopKaraokeLoop();
        _isOpen = false;
        _mode = KaraokePanelMode.Menu;
        _game = null;
        _result = null;
        _feedbackRemaining = 0f;
        _milestoneRemaining = 0f;
        _hoverIndex = -1;
        _clickTargets.Clear();
        _touch.Reset();
        _heldNavKey = Key.None;
        _stickDirection = null;
        Visible = false;
        ReleasePointerState();
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Выбирает песню в меню (индекс нормализуется по кругу).</summary>
    /// <param name="index">Индекс песни.</param>
    public void SelectSong(int index)
    {
        if (!_isOpen || _mode != KaraokePanelMode.Menu)
        {
            return;
        }

        int normalized = KaraokeCatalog.NormalizeIndex(index);
        if (normalized == _selectedSong)
        {
            return;
        }

        _selectedSong = normalized;
        _hoverIndex = -1;
        PlayCue(UiCue.Hover, -6f);
        QueueRedraw();
    }

    /// <summary>Сдвигает выбор песни по кругу (стрелки/WASD/D-pad).</summary>
    /// <param name="delta">Сдвиг (+1 — вниз/вправо, −1 — вверх/влево).</param>
    public void MoveSelection(int delta)
    {
        if (!_isOpen || _mode != KaraokePanelMode.Menu)
        {
            return;
        }

        SelectSong(_selectedSong + delta);
    }

    /// <summary>
    /// Начинает выбранную песню: строит чарт из мирового сида/станции, запускает аккомпанемент
    /// и переводит панель на экран номера. Работает из меню и с экрана итогов (повтор).
    /// </summary>
    public void StartSelectedSong()
    {
        if (!_isOpen)
        {
            return;
        }

        if (_mode == KaraokePanelMode.Playing)
        {
            return;
        }

        if (_mode == KaraokePanelMode.Results && _result != null)
        {
            _selectedSong = KaraokeCatalog.NormalizeIndex(_result.SongIndex);
        }

        _chart = KaraokeCatalog.BuildChart(_selectedSong, _worldSeed, _systemIndex, _stationName);
        _game = new KaraokeGame(_chart);
        _result = null;
        _newRecord = false;
        _pendingMs = 0.0;
        _resultTime = 0f;
        _feedbackRemaining = 0f;
        _feedbackText = string.Empty;
        _milestoneRemaining = 0f;
        _hoverIndex = -1;
        _clickTargets.Clear();
        _mode = KaraokePanelMode.Playing;
        PlayCue(UiCue.Confirm, -2f);
        if (UiSoundsEnabled)
        {
            AudioDirector.PlayKaraokeLoop(_selectedSong, -3f);
            AudioDirector.PlayHubCue(HubCue.KaraokeStart, -2f);
        }

        QueueRedraw();
    }

    /// <summary>
    /// Нажатие «в такт» в текущем номере (то же, что Space/Enter/A/клик/геймпад A).
    /// Вне экрана номера — no-op.
    /// </summary>
    /// <returns><see langword="true"/>, если нажатие обработано ритм-игрой.</returns>
    public bool HandleHit()
    {
        if (!_isOpen || _mode != KaraokePanelMode.Playing || _game is null || _game.State != KaraokePlayState.Playing)
        {
            return false;
        }

        KaraokeHitResult hit = _game.Press();
        switch (hit.Grade)
        {
            case KaraokeHitGrade.Perfect:
                ShowFeedback("ИДЕАЛЬНО!", new Color(1f, 0.88f, 0.36f));
                PlayHub(HubCue.KaraokeHitPerfect, 0f);
                break;
            case KaraokeHitGrade.Great:
                ShowFeedback("ОТЛИЧНО!", new Color(0.42f, 0.98f, 0.46f));
                PlayHub(HubCue.KaraokeHitGreat, -1f);
                break;
            case KaraokeHitGrade.Good:
                ShowFeedback("НОРМАЛЬНО", new Color(0.32f, 0.86f, 1f));
                PlayHub(HubCue.KaraokeHitGood, -1f);
                break;
            case KaraokeHitGrade.Miss:
                ShowFeedback("МИМО", new Color(1f, 0.36f, 0.32f));
                PlayHub(HubCue.KaraokeMiss, -2f);
                break;
            case KaraokeHitGrade.OffBeat:
                ShowFeedback("НЕ В ТАКТ", new Color(1f, 0.55f, 0.28f));
                PlayHub(HubCue.KaraokeMiss, -5f, 0.8f);
                break;
            default:
                QueueRedraw();
                return false;
        }

        if (hit.ComboMilestone)
        {
            _milestoneRemaining = 1.0f;
            PlayHub(HubCue.KaraokeCombo, -3f);
        }

        QueueRedraw();
        return true;
    }

    /// <summary>
    /// Обрабатывает команду управления (как клавиша/геймпад/мышь). Возвращает <see langword="false"/>,
    /// если панель закрыта; открытая панель поглощает любую команду.
    /// </summary>
    /// <param name="command">Команда.</param>
    /// <returns><see langword="true"/>, если команда принята открытой панелью.</returns>
    public bool HandleCommand(KaraokeCommand command)
    {
        if (!_isOpen)
        {
            return false;
        }

        switch (_mode)
        {
            case KaraokePanelMode.Menu:
                switch (command)
                {
                    case KaraokeCommand.Up:
                    case KaraokeCommand.Left:
                        SelectSong(_selectedSong - 1);
                        break;
                    case KaraokeCommand.Down:
                    case KaraokeCommand.Right:
                        SelectSong(_selectedSong + 1);
                        break;
                    case KaraokeCommand.Confirm:
                        StartSelectedSong();
                        break;
                    case KaraokeCommand.Back:
                        Close();
                        break;
                }

                return true;

            case KaraokePanelMode.Playing:
                if (command is KaraokeCommand.Hit or KaraokeCommand.Confirm)
                {
                    HandleHit();
                }
                else if (command == KaraokeCommand.Back)
                {
                    AbortToMenu();
                }

                return true;

            case KaraokePanelMode.Results:
                if (command is KaraokeCommand.Confirm or KaraokeCommand.Hit)
                {
                    StartSelectedSong();
                }
                else if (command == KaraokeCommand.Back)
                {
                    ReturnToMenu();
                }

                return true;

            default:
                return true;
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
            HandleCommand(KaraokeCommand.Back);
        }

        if (!_isOpen)
        {
            return;
        }

        double dt = double.IsFinite(delta) ? Math.Clamp(delta, 0.0, MaxProcessDeltaSeconds) : 0.0;
        Tick(dt);
    }

    /// <summary>
    /// Продвигает визуальные таймеры и (в номере) ритм-игру на <paramref name="deltaSeconds"/>.
    /// Публичный метод для детерминированных тестов и интеграции без движка.
    /// </summary>
    /// <param name="deltaSeconds">Шаг времени, с (зажимается в [0; 0.25], NaN → 0).</param>
    public void Tick(double deltaSeconds)
    {
        if (!_isOpen)
        {
            return;
        }

        double dt = double.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0.0, MaxProcessDeltaSeconds) : 0.0;
        _visualTime += dt;
        if (_feedbackRemaining > 0f)
        {
            _feedbackRemaining = MathF.Max(0f, _feedbackRemaining - (float)dt);
        }

        if (_milestoneRemaining > 0f)
        {
            _milestoneRemaining = MathF.Max(0f, _milestoneRemaining - (float)dt);
        }

        if (_mode == KaraokePanelMode.Playing && _game != null)
        {
            _pendingMs += dt * 1000.0;
            int wholeMs = (int)Math.Floor(_pendingMs);
            if (wholeMs > 0)
            {
                _pendingMs -= wholeMs;
                KaraokeTickResult tick = _game.Tick(wholeMs);
                if (tick.NewMisses > 0)
                {
                    ShowFeedback("МИМО", new Color(1f, 0.36f, 0.32f));
                    PlayHub(HubCue.KaraokeMiss, -3f);
                }

                if (_game.State == KaraokePlayState.Finished)
                {
                    FinishSong();
                }
            }
        }
        else if (_mode == KaraokePanelMode.Results)
        {
            _resultTime += (float)dt;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            return;
        }

        // Событие, которым открыли панель (тот же кадр), не должно сразу управлять автоматом.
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
                    KaraokeCommand? command = MapJoyButton(joyButton.ButtonIndex);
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
                        if (_mode == KaraokePanelMode.Playing)
                        {
                            HandleHit();
                        }
                        else
                        {
                            ClickAt(local);
                        }
                    }
                    else if (mouseButton.ButtonIndex == MouseButton.Right)
                    {
                        HandleCommand(KaraokeCommand.Back);
                    }
                    else if (mouseButton.ButtonIndex == MouseButton.WheelDown && _mode == KaraokePanelMode.Menu)
                    {
                        HandleCommand(KaraokeCommand.Down);
                    }
                    else if (mouseButton.ButtonIndex == MouseButton.WheelUp && _mode == KaraokePanelMode.Menu)
                    {
                        HandleCommand(KaraokeCommand.Up);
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
                if (_mode == KaraokePanelMode.Playing)
                {
                    HandleHit();
                }
                else
                {
                    ClickAt(new Vector2(value.X, value.Y));
                }

                break;
            case PointerGestureKind.LongPress:
                HandleCommand(KaraokeCommand.Back);
                break;
        }
    }

    // ------------------------------------------------------------------ Ввод

    private void HandleKeyEvent(InputEventKey keyEvent)
    {
        Key heldKey = GetEffectiveKey(keyEvent);
        if (keyEvent.Pressed && !keyEvent.Echo)
        {
            HandleKeyDown(keyEvent, heldKey);
            return;
        }

        if (!keyEvent.Pressed && heldKey == _heldNavKey)
        {
            _heldNavKey = Key.None;
        }
    }

    private void HandleKeyDown(InputEventKey keyEvent, Key key)
    {
        if (key == Key.Escape)
        {
            HandleCommand(KaraokeCommand.Back);
            return;
        }

        switch (_mode)
        {
            case KaraokePanelMode.Menu:
                switch (key)
                {
                    case Key.Up:
                    case Key.W:
                    case Key.Left:
                    case Key.A:
                        HandleCommand(KaraokeCommand.Up);
                        return;
                    case Key.Down:
                    case Key.S:
                    case Key.Right:
                    case Key.D:
                        HandleCommand(KaraokeCommand.Down);
                        return;
                    case Key.Enter:
                    case Key.KpEnter:
                    case Key.Space:
                        HandleCommand(KaraokeCommand.Confirm);
                        return;
                    case Key.Key1:
                    case Key.Kp1:
                        StartSongByNumber(0);
                        return;
                    case Key.Key2:
                    case Key.Kp2:
                        StartSongByNumber(1);
                        return;
                    case Key.Key3:
                    case Key.Kp3:
                        StartSongByNumber(2);
                        return;
                    case Key.Key4:
                    case Key.Kp4:
                        StartSongByNumber(3);
                        return;
                    case Key.Key5:
                    case Key.Kp5:
                        StartSongByNumber(4);
                        return;
                }

                _ = keyEvent;
                return;

            case KaraokePanelMode.Playing:
                switch (key)
                {
                    case Key.Space:
                    case Key.Enter:
                    case Key.KpEnter:
                    case Key.A:
                        HandleCommand(KaraokeCommand.Hit);
                        return;
                }

                return;

            case KaraokePanelMode.Results:
                switch (key)
                {
                    case Key.Enter:
                    case Key.KpEnter:
                    case Key.Space:
                        HandleCommand(KaraokeCommand.Confirm);
                        return;
                }

                return;
        }
    }

    private void StartSongByNumber(int index)
    {
        if (!_isOpen || _mode != KaraokePanelMode.Menu)
        {
            return;
        }

        int normalized = KaraokeCatalog.NormalizeIndex(index);
        if (normalized != _selectedSong)
        {
            _selectedSong = normalized;
            PlayCue(UiCue.Hover, -6f);
        }

        StartSelectedSong();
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
        KaraokeCommand? direction = null;
        float absX = Math.Abs(_stickX);
        float absY = Math.Abs(_stickY);
        if (absX >= threshold || absY >= threshold)
        {
            if (absX >= absY)
            {
                direction = _stickX < 0f ? KaraokeCommand.Left : KaraokeCommand.Right;
            }
            else
            {
                direction = _stickY < 0f ? KaraokeCommand.Up : KaraokeCommand.Down;
            }
        }

        if (direction == _stickDirection)
        {
            return;
        }

        _stickDirection = direction;
        if (direction.HasValue && _mode == KaraokePanelMode.Menu)
        {
            HandleCommand(direction.Value);
        }
    }

    private void UpdateHover(Vector2 position)
    {
        if (_mode == KaraokePanelMode.Playing)
        {
            return;
        }

        int hovered = -1;
        for (int i = 0; i < _clickTargets.Count; i++)
        {
            if (_clickTargets[i].Rect.HasPoint(position))
            {
                hovered = i;
                break;
            }
        }

        bool changed = hovered != _hoverIndex;
        if (!changed && !(_mode == KaraokePanelMode.Menu && hovered >= 0
            && _clickTargets[hovered].Action == ClickAction.SelectSong
            && KaraokeCatalog.NormalizeIndex(_clickTargets[hovered].Index) != _selectedSong))
        {
            return;
        }

        if (changed)
        {
            _hoverIndex = hovered;
            if (hovered >= 0)
            {
                PlayCue(UiCue.Hover, -4f);
            }
        }

        if (hovered >= 0 && _mode == KaraokePanelMode.Menu)
        {
            ClickTarget target = _clickTargets[hovered];
            if (target.Action == ClickAction.SelectSong
                && KaraokeCatalog.NormalizeIndex(target.Index) != _selectedSong)
            {
                // Наведение на строку песни синхронизирует выбор с клавиатурой (SelectSong сам играет Hover).
                SelectSong(target.Index);
                _hoverIndex = hovered;
            }
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible || _mode == KaraokePanelMode.Playing)
        {
            return false;
        }

        Vector2 position = PointerGestureTracker.ToLocal(this, localPosition);
        for (int i = 0; i < _clickTargets.Count; i++)
        {
            if (_clickTargets[i].Rect.HasPoint(position))
            {
                return true;
            }
        }

        return false;
    }

    private void ClickAt(Vector2 position)
    {
        for (int i = 0; i < _clickTargets.Count; i++)
        {
            if (!_clickTargets[i].Rect.HasPoint(position))
            {
                continue;
            }

            ExecuteClick(_clickTargets[i]);
            return;
        }

        // В headless-режиме _Draw не вызывается и список целей пуст: раскладка фиксированная.
        for (int i = 0; i < KaraokeCatalog.SongCount; i++)
        {
            if (_mode == KaraokePanelMode.Menu && SongRowRect(i).HasPoint(position))
            {
                ExecuteClick(new ClickTarget(SongRowRect(i), ClickAction.SelectSong, i));
                return;
            }
        }

        if (_mode == KaraokePanelMode.Menu && StartButtonRect().HasPoint(position))
        {
            ExecuteClick(new ClickTarget(StartButtonRect(), ClickAction.Start, 0));
        }
        else if (_mode == KaraokePanelMode.Results && RetryButtonRect().HasPoint(position))
        {
            ExecuteClick(new ClickTarget(RetryButtonRect(), ClickAction.Retry, 0));
        }
        else if (_mode == KaraokePanelMode.Results && BackButtonRect().HasPoint(position))
        {
            ExecuteClick(new ClickTarget(BackButtonRect(), ClickAction.Back, 0));
        }
    }

    private void ExecuteClick(ClickTarget target)
    {
        switch (target.Action)
        {
            case ClickAction.SelectSong:
                if (_mode == KaraokePanelMode.Menu)
                {
                    SelectSong(target.Index);
                }

                break;
            case ClickAction.Start:
                if (_mode == KaraokePanelMode.Menu)
                {
                    StartSelectedSong();
                }

                break;
            case ClickAction.Retry:
                if (_mode == KaraokePanelMode.Results)
                {
                    StartSelectedSong();
                }

                break;
            case ClickAction.Back:
                HandleCommand(KaraokeCommand.Back);
                break;
        }
    }

    private static Key GetEffectiveKey(InputEventKey keyEvent)
        => keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;

    private static KaraokeCommand? MapJoyButton(JoyButton button) => button switch
    {
        JoyButton.A => KaraokeCommand.Confirm,
        JoyButton.B => KaraokeCommand.Back,
        JoyButton.Start => KaraokeCommand.Back,
        JoyButton.DpadUp => KaraokeCommand.Up,
        JoyButton.DpadDown => KaraokeCommand.Down,
        JoyButton.DpadLeft => KaraokeCommand.Left,
        JoyButton.DpadRight => KaraokeCommand.Right,
        _ => null,
    };

    // ------------------------------------------------------------------ Переходы экранов и звук

    private void AbortToMenu()
    {
        if (_mode != KaraokePanelMode.Playing)
        {
            return;
        }

        AudioDirector.StopKaraokeLoop();
        _mode = KaraokePanelMode.Menu;
        _game = null;
        _chart = null;
        _result = null;
        _pendingMs = 0.0;
        _feedbackRemaining = 0f;
        _milestoneRemaining = 0f;
        _hoverIndex = -1;
        _clickTargets.Clear();
        PlayCue(UiCue.Back, -4f);
        QueueRedraw();
    }

    private void ReturnToMenu()
    {
        if (_mode != KaraokePanelMode.Results)
        {
            return;
        }

        _mode = KaraokePanelMode.Menu;
        _game = null;
        _chart = null;
        _result = null;
        _newRecord = false;
        _feedbackRemaining = 0f;
        _milestoneRemaining = 0f;
        _hoverIndex = -1;
        _clickTargets.Clear();
        PlayCue(UiCue.Back, -4f);
        QueueRedraw();
    }

    private void FinishSong()
    {
        if (_game is null)
        {
            return;
        }

        KaraokeResult result = _game.BuildResult();
        _result = result;
        _newRecord = _records.Record(result);
        _mode = KaraokePanelMode.Results;
        _resultTime = 0f;
        _feedbackRemaining = 0f;
        _milestoneRemaining = 0f;
        _hoverIndex = -1;
        _clickTargets.Clear();
        AudioDirector.StopKaraokeLoop();
        switch (result.Applause)
        {
            case KaraokeApplause.Ovation:
                PlayHub(HubCue.KaraokeApplause, -1f);
                break;
            case KaraokeApplause.Applause:
                PlayHub(HubCue.KaraokeApplause, -5f);
                break;
            case KaraokeApplause.Sparse:
                PlayHub(HubCue.KaraokeApplause, -10f);
                break;
            default:
                PlayHub(HubCue.KaraokeMiss, -5f);
                break;
        }

        SongFinished?.Invoke(result);
        QueueRedraw();
    }

    private void ShowFeedback(string text, Color color)
    {
        _feedbackText = text;
        _feedbackColor = color;
        _feedbackRemaining = 0.55f;
    }

    private void PlayCue(UiCue cue, float volumeOffsetDb = 0f)
    {
        if (UiSoundsEnabled)
        {
            AudioDirector.PlayUi(cue, volumeOffsetDb);
        }
    }

    private void PlayHub(HubCue cue, float volumeDb = 0f, float pitchScale = 1f)
    {
        if (UiSoundsEnabled)
        {
            AudioDirector.PlayHubCue(cue, volumeDb, pitchScale);
        }
    }

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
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
