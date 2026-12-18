using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Labs;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Автономная PS1-панель «Научные лаборатории» (640×480): выбор одной из четырёх лабораторий
/// (ускоритель частиц, спектрометр, титрование, телескоп-астрометрия), интерактивная игра,
/// отображение счёта, открытий и данных-хуков наград.
/// </summary>
/// <remarks>
/// <para>
/// Панель рисует себя сама (<see cref="_Draw"/>, без сцен/ассетов/текстур) и работает поверх
/// <see cref="LabService"/> из детерминированного ядра: ввод (клавиатура, мышь, геймпад) превращается
/// в команды <see cref="LabActionKind"/> и шаги фиксированного кадра <see cref="LabConstants.FixedDeltaSeconds"/>,
/// представление не мутирует симуляцию напрямую. Панель подключена к научному посту хаба станции
/// (<c>StationHubController.Labs.cs</c>): хост открывает её через <see cref="Open"/>, закрывает по
/// <see cref="Closed"/> и принимает данные наград через <see cref="SessionCompleted"/>.
/// </para>
/// <para>
/// Управление: выбор — ↑/↓ (W/S) или мышь, ←/→ сложность, Enter/Space/клик «Начать», 1–4 — прямая
/// лаборатория, Esc — закрыть. В игре — направления (стрелки/WASD/D-pad/стик) управляют параметрами
/// лаборатории, Enter/Space/A — основное действие, R/X — дополнительное, Esc/B — прервать.
/// В результате Enter/Space/A/клик — вернуться к выбору. Мышь также нажимает экранные кнопки.
/// </para>
/// </remarks>
public partial class LabMinigamePanel : Control
{
    private const float CanvasWidth = 640.0f;
    private const float CanvasHeight = 480.0f;
    private const double MaxAccumulatedDelta = 0.25;
    private const int MaxCatchUpSteps = 6;
    private const int MaxPhSamples = 400;
    private const float RowHeightValue = 13.0f;

    private const int TitleFont = 17;
    private const int HeaderFont = 13;
    private const int SectionFont = 11;
    private const int BodyFont = 10;
    private const int SmallFont = 8;
    private const int TinyFont = 7;
    private const int BigFont = 22;

    private static readonly Color Backdrop = new(0.012f, 0.016f, 0.03f, 0.97f);
    private static readonly Color PanelBg = new(0.03f, 0.045f, 0.075f, 0.96f);
    private static readonly Color PanelBgAlt = new(0.045f, 0.065f, 0.105f, 0.96f);
    private static readonly Color CardBg = new(0.035f, 0.055f, 0.085f, 0.94f);
    private static readonly Color CardSelected = new(0.06f, 0.11f, 0.13f, 0.96f);
    private static readonly Color BorderCyan = new(0.0f, 0.85f, 0.85f, 0.55f);
    private static readonly Color BorderDim = new(0.25f, 0.35f, 0.45f, 0.6f);
    private static readonly Color Green = new(0.49f, 0.99f, 0.0f);
    private static readonly Color Cyan = new(0.0f, 0.9f, 0.9f);
    private static readonly Color Yellow = new(1.0f, 0.82f, 0.3f);
    private static readonly Color Orange = new(1.0f, 0.58f, 0.2f);
    private static readonly Color Red = new(1.0f, 0.38f, 0.32f);
    private static readonly Color Pink = new(1.0f, 0.45f, 0.75f);
    private static readonly Color TextMain = new(0.86f, 0.94f, 1.0f);
    private static readonly Color TextDim = new(0.52f, 0.62f, 0.74f);
    private static readonly Color GridLine = new(0.3f, 0.4f, 0.5f, 0.25f);

    private readonly LabService _service;
    private readonly List<(double Volume, double Ph)> _phHistory = new();
    private readonly Rect2[] _labRects = new Rect2[LabCatalog.Count];
    private bool _isOpen;
    private bool _showingResult;
    private int _selectedLab;
    private int _difficulty = LabConstants.DefaultDifficulty;
    private int _hoveredLab = -1;
    private int _hoveredButton = -1;
    private Rect2 _startRect;
    private Rect2 _difficultyRect;
    private Rect2 _primaryRect;
    private Rect2 _secondaryRect;
    private Rect2 _abortRect;
    private Rect2 _resultContinueRect;
    private double _accumulator;
    private ulong _openFrame;
    private ulong _resultFrame;
    private bool _stickXLatched;
    private bool _stickYLatched;

    /// <summary>Создаёт панель с собственным пустым состоянием лабораторий (автономный запуск).</summary>
    public LabMinigamePanel()
        : this(new LabService())
    {
    }

    /// <summary>
    /// Создаёт панель поверх внешнего сервиса: хаб станции передаёт тот же <see cref="LabService"/>,
    /// что и <see cref="LabTerminalBridge"/>, чтобы очки, открытия и сохранённая история не расходились.
    /// </summary>
    /// <param name="service">Сервис лабораторий (состояние и активная сессия).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="service"/> равен <see langword="null"/>.</exception>
    public LabMinigamePanel(LabService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        _service = service;
    }

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Сервис лабораторий, через который панель ведёт активную сессию и сохраняемое состояние.</summary>
    public LabService Service => _service;

    /// <summary>Игрок завершил сессию (результат уже зафиксирован сервисом; хост может применить данные наград).</summary>
    public event Action<LabResult>? SessionCompleted;

    /// <summary>Панель закрыта (Esc/ПКМ/кнопка «Назад»).</summary>
    public event Action? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Открывает панель на экране выбора лаборатории.</summary>
    public void Open()
    {
        _isOpen = true;
        _showingResult = false;
        _hoveredLab = -1;
        _hoveredButton = -1;
        _accumulator = 0.0;
        _openFrame = Engine.GetProcessFrames();
        ResetStickLatches();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает панель (активная сессия при этом не прерывается до явного Esc/abort; см. <see cref="AbortSession"/>).</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        Closed?.Invoke();
    }

    /// <summary>Запускает выбранную лабораторию с текущей сложностью (аналог Enter на экране выбора).</summary>
    public void StartSelectedLab()
    {
        if (_service.ActiveSession is not null)
        {
            return;
        }

        _showingResult = false;
        _accumulator = 0.0;
        _phHistory.Clear();
        ResetStickLatches();
        LabSession session = _service.StartSession((LabKind)_selectedLab, _difficulty);
        if (session is ChemistryTitrationLab chem)
        {
            RecordPhSample(chem);
        }

        QueueRedraw();
    }

    /// <summary>Прерывает активную сессию без фиксации результата и возвращает экран выбора.</summary>
    public void AbortSession()
    {
        if (_service.ActiveSession is null)
        {
            return;
        }

        _service.AbortActiveSession();
        _showingResult = false;
        _accumulator = 0.0;
        _phHistory.Clear();
        ResetStickLatches();
        QueueRedraw();
    }

    /// <summary>Применяет игровую команду к активной сессии (как от клавиатуры/мыши/геймпада).</summary>
    /// <param name="kind">Вид команды.</param>
    public void ApplyGameAction(LabActionKind kind)
    {
        LabSession? session = _service.ActiveSession;
        if (session is null || session.IsFinished || _showingResult)
        {
            return;
        }

        bool applied = _service.ApplyActiveAction(LabAction.Of(kind));
        if (_service.ActiveSession is ChemistryTitrationLab chem && !chem.IsFinished)
        {
            RecordPhSample(chem);
        }

        if (applied && _service.ActiveSession is null && _service.LastResult is not null)
        {
            OnSessionFinished();
        }
        else if (_service.ActiveSession is null && _service.LastResult is not null)
        {
            OnSessionFinished();
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            return;
        }

        LabSession? session = _service.ActiveSession;
        if (session is not null && !session.IsFinished && !_showingResult)
        {
            _accumulator = Math.Min(_accumulator + Math.Max(0.0, delta), MaxAccumulatedDelta);
            const double step = LabConstants.FixedDeltaSeconds;
            int steps = 0;
            while (_accumulator >= step && steps < MaxCatchUpSteps)
            {
                LabSession? active = _service.ActiveSession;
                if (active is null || active.IsFinished)
                {
                    break;
                }

                _service.StepActiveFrame();
                _accumulator -= step;
                steps++;
                if (_service.ActiveSession is ChemistryTitrationLab chem)
                {
                    RecordPhSample(chem);
                }
            }

            if (steps >= MaxCatchUpSteps)
            {
                _accumulator = 0.0;
            }

            if (_service.ActiveSession is null && _service.LastResult is not null)
            {
                OnSessionFinished();
            }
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

        if (Engine.GetProcessFrames() == _openFrame)
        {
            ConsumeInput();
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
                UpdateHover(motion.Position);
                ConsumeInput();
                return;
            case InputEventMouseButton { Pressed: true } button:
                if (button.ButtonIndex == MouseButton.Left)
                {
                    HandleClick(button.Position);
                }
                else if (button.ButtonIndex == MouseButton.Right)
                {
                    HandleBack();
                }

                ConsumeInput();
                return;
            case InputEventKey key when key.Pressed:
                HandleKey(key.Keycode, key.Echo);
                ConsumeInput();
                return;
            case InputEventJoypadButton joy when joy.Pressed:
                HandleJoyButton(joy.ButtonIndex);
                ConsumeInput();
                return;
            case InputEventJoypadMotion motion:
                HandleJoyAxis(motion.Axis, motion.AxisValue);
                ConsumeInput();
                return;
            case InputEventKey or InputEventJoypadButton or InputEventJoypadMotion or InputEventMouseButton:
                ConsumeInput();
                return;
        }
    }

    private enum ScreenMode
    {
        Select,
        Play,
        Result,
    }

    private ScreenMode Mode
    {
        get
        {
            if (_service.ActiveSession is not null)
            {
                return ScreenMode.Play;
            }

            return _showingResult && _service.LastResult is not null ? ScreenMode.Result : ScreenMode.Select;
        }
    }

    private void OnSessionFinished()
    {
        _showingResult = true;
        _accumulator = 0.0;
        _resultFrame = Engine.GetProcessFrames();
        _phHistory.Clear();
        ResetStickLatches();
        if (_service.LastResult is { } result)
        {
            SessionCompleted?.Invoke(result);
        }
    }

    private void DismissResult()
    {
        if (!_showingResult)
        {
            return;
        }

        _showingResult = false;
        _hoveredButton = -1;
        ResetStickLatches();
        QueueRedraw();
    }

    private void RecordPhSample(ChemistryTitrationLab chem)
    {
        double volume = chem.AddedVolumeMl;
        double ph = chem.CurrentPh;
        if (_phHistory.Count > 0)
        {
            (double lastVolume, double lastPh) = _phHistory[^1];
            if (Math.Abs(lastVolume - volume) < 1e-6 && Math.Abs(lastPh - ph) < 1e-4)
            {
                return;
            }
        }

        if (_phHistory.Count >= MaxPhSamples)
        {
            _phHistory.RemoveAt(0);
        }

        _phHistory.Add((volume, ph));
    }

    private void HandleKey(Key key, bool echo)
    {
        ScreenMode mode = Mode;
        if (mode == ScreenMode.Result)
        {
            if (echo || Engine.GetProcessFrames() <= _resultFrame)
            {
                return;
            }

            if (key is Key.Enter or Key.KpEnter or Key.Space or Key.Escape or Key.R or Key.A)
            {
                DismissResult();
            }

            return;
        }

        if (mode == ScreenMode.Select)
        {
            if (echo)
            {
                return;
            }

            switch (key)
            {
                case Key.Escape:
                    Close();
                    return;
                case Key.Up:
                case Key.W:
                    MoveLab(-1);
                    return;
                case Key.Down:
                case Key.S:
                    MoveLab(1);
                    return;
                case Key.Left:
                case Key.A:
                    ChangeDifficulty(-1);
                    return;
                case Key.Right:
                case Key.D:
                    ChangeDifficulty(1);
                    return;
                case Key.Enter:
                case Key.KpEnter:
                case Key.Space:
                    StartSelectedLab();
                    return;
                case Key.Key1:
                case Key.Kp1:
                    SelectLab(0);
                    return;
                case Key.Key2:
                case Key.Kp2:
                    SelectLab(1);
                    return;
                case Key.Key3:
                case Key.Kp3:
                    SelectLab(2);
                    return;
                case Key.Key4:
                case Key.Kp4:
                    SelectLab(3);
                    return;
            }

            return;
        }

        // Режим игры.
        switch (key)
        {
            case Key.Escape:
                if (!echo)
                {
                    AbortSession();
                }

                return;
            case Key.Up:
            case Key.W:
                ApplyGameAction(LabActionKind.Up);
                return;
            case Key.Down:
            case Key.S:
                ApplyGameAction(LabActionKind.Down);
                return;
            case Key.Left:
            case Key.A:
                ApplyGameAction(LabActionKind.Left);
                return;
            case Key.Right:
            case Key.D:
                ApplyGameAction(LabActionKind.Right);
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                if (!echo)
                {
                    ApplyGameAction(LabActionKind.Primary);
                }

                return;
            case Key.R:
            case Key.Tab:
                if (!echo)
                {
                    ApplyGameAction(LabActionKind.Secondary);
                }

                return;
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        ScreenMode mode = Mode;
        if (mode == ScreenMode.Result)
        {
            if (Engine.GetProcessFrames() <= _resultFrame)
            {
                return;
            }

            if (button is JoyButton.A or JoyButton.B or JoyButton.Start or JoyButton.Y)
            {
                DismissResult();
            }

            return;
        }

        if (mode == ScreenMode.Select)
        {
            switch (button)
            {
                case JoyButton.DpadUp:
                    MoveLab(-1);
                    break;
                case JoyButton.DpadDown:
                    MoveLab(1);
                    break;
                case JoyButton.DpadLeft:
                    ChangeDifficulty(-1);
                    break;
                case JoyButton.DpadRight:
                    ChangeDifficulty(1);
                    break;
                case JoyButton.A:
                case JoyButton.Start:
                    StartSelectedLab();
                    break;
                case JoyButton.B:
                case JoyButton.Back:
                    Close();
                    break;
            }

            return;
        }

        switch (button)
        {
            case JoyButton.DpadUp:
                ApplyGameAction(LabActionKind.Up);
                break;
            case JoyButton.DpadDown:
                ApplyGameAction(LabActionKind.Down);
                break;
            case JoyButton.DpadLeft:
                ApplyGameAction(LabActionKind.Left);
                break;
            case JoyButton.DpadRight:
                ApplyGameAction(LabActionKind.Right);
                break;
            case JoyButton.A:
                ApplyGameAction(LabActionKind.Primary);
                break;
            case JoyButton.X:
            case JoyButton.Y:
                ApplyGameAction(LabActionKind.Secondary);
                break;
            case JoyButton.B:
            case JoyButton.Back:
            case JoyButton.Start:
                AbortSession();
                break;
        }
    }

    private void HandleJoyAxis(JoyAxis axis, float value)
    {
        if (axis == JoyAxis.LeftX)
        {
            if (Mathf.Abs(value) < 0.3f)
            {
                _stickXLatched = false;
            }
            else if (Mathf.Abs(value) > 0.6f && !_stickXLatched)
            {
                _stickXLatched = true;
                TriggerHorizontal(value > 0f ? 1 : -1);
            }
        }
        else if (axis == JoyAxis.LeftY)
        {
            if (Mathf.Abs(value) < 0.3f)
            {
                _stickYLatched = false;
            }
            else if (Mathf.Abs(value) > 0.6f && !_stickYLatched)
            {
                _stickYLatched = true;
                TriggerVertical(value < 0f ? -1 : 1);
            }
        }
    }

    private void TriggerHorizontal(int direction)
    {
        ScreenMode mode = Mode;
        if (mode == ScreenMode.Select)
        {
            ChangeDifficulty(direction);
        }
        else if (mode == ScreenMode.Play)
        {
            ApplyGameAction(direction > 0 ? LabActionKind.Right : LabActionKind.Left);
        }
    }

    private void TriggerVertical(int direction)
    {
        ScreenMode mode = Mode;
        if (mode == ScreenMode.Select)
        {
            MoveLab(direction);
        }
        else if (mode == ScreenMode.Play)
        {
            ApplyGameAction(direction > 0 ? LabActionKind.Down : LabActionKind.Up);
        }
    }

    private void ResetStickLatches()
    {
        _stickXLatched = false;
        _stickYLatched = false;
    }

    private void ConsumeInput()
    {
        if (IsInsideTree())
        {
            GetViewport().SetInputAsHandled();
        }
    }

    private void SelectLab(int index)
    {
        _selectedLab = Math.Clamp(index, 0, LabCatalog.Count - 1);
        QueueRedraw();
    }

    private void MoveLab(int delta)
    {
        _selectedLab = ((_selectedLab + delta) % LabCatalog.Count + LabCatalog.Count) % LabCatalog.Count;
        QueueRedraw();
    }

    private void ChangeDifficulty(int delta)
    {
        _difficulty = ((_difficulty - 1 + delta + 3) % 3) + 1;
        QueueRedraw();
    }

    private void HandleClick(Vector2 position)
    {
        if (!TryToLogical(position, out Vector2 point))
        {
            return;
        }

        ScreenMode mode = Mode;
        if (mode == ScreenMode.Result)
        {
            if (Engine.GetProcessFrames() > _resultFrame)
            {
                DismissResult();
            }

            return;
        }

        if (mode == ScreenMode.Select)
        {
            for (int i = 0; i < _labRects.Length; i++)
            {
                if (_labRects[i].HasPoint(point))
                {
                    SelectLab(i);
                    return;
                }
            }

            if (_startRect.HasPoint(point))
            {
                StartSelectedLab();
                return;
            }

            if (_difficultyRect.HasPoint(point))
            {
                ChangeDifficulty(1);
            }

            return;
        }

        if (_primaryRect.HasPoint(point))
        {
            ApplyGameAction(LabActionKind.Primary);
        }
        else if (_secondaryRect.HasPoint(point))
        {
            ApplyGameAction(LabActionKind.Secondary);
        }
        else if (_abortRect.HasPoint(point))
        {
            AbortSession();
        }
    }

    private void HandleBack()
    {
        ScreenMode mode = Mode;
        if (mode == ScreenMode.Result)
        {
            DismissResult();
        }
        else if (mode == ScreenMode.Play)
        {
            AbortSession();
        }
        else
        {
            Close();
        }
    }

    private void UpdateHover(Vector2 position)
    {
        int hoveredLab = -1;
        int hoveredButton = -1;
        if (TryToLogical(position, out Vector2 point))
        {
            ScreenMode mode = Mode;
            if (mode == ScreenMode.Select)
            {
                for (int i = 0; i < _labRects.Length; i++)
                {
                    if (_labRects[i].HasPoint(point))
                    {
                        hoveredLab = i;
                        break;
                    }
                }

                if (_startRect.HasPoint(point))
                {
                    hoveredButton = ButtonStart;
                }
                else if (_difficultyRect.HasPoint(point))
                {
                    hoveredButton = ButtonDifficulty;
                }
            }
            else if (mode == ScreenMode.Play)
            {
                if (_primaryRect.HasPoint(point))
                {
                    hoveredButton = ButtonPrimary;
                }
                else if (_secondaryRect.HasPoint(point))
                {
                    hoveredButton = ButtonSecondary;
                }
                else if (_abortRect.HasPoint(point))
                {
                    hoveredButton = ButtonAbort;
                }
            }
            else if (_resultContinueRect.HasPoint(point))
            {
                hoveredButton = ButtonContinue;
            }
        }

        if (hoveredLab != _hoveredLab || hoveredButton != _hoveredButton)
        {
            _hoveredLab = hoveredLab;
            _hoveredButton = hoveredButton;
        }
    }

    private const int ButtonPrimary = 1;
    private const int ButtonSecondary = 2;
    private const int ButtonAbort = 3;
    private const int ButtonStart = 4;
    private const int ButtonDifficulty = 5;
    private const int ButtonContinue = 6;

    private bool TryToLogical(Vector2 screenPosition, out Vector2 logical)
    {
        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(CanvasWidth, CanvasHeight);
        }

        float scale = Mathf.Min(size.X / CanvasWidth, size.Y / CanvasHeight);
        if (scale <= 0.0001f)
        {
            logical = default;
            return false;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (CanvasWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (CanvasHeight * scale)) * 0.5f));
        logical = (screenPosition - offset) / scale;
        return true;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(CanvasWidth, CanvasHeight);
        }

        float scale = Mathf.Min(size.X / CanvasWidth, size.Y / CanvasHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (CanvasWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (CanvasHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));
        DrawRect(new Rect2(0.0f, 0.0f, CanvasWidth, CanvasHeight), Backdrop);

        ScreenMode mode = Mode;
        if (mode == ScreenMode.Select)
        {
            DrawSelect(font);
        }
        else if (mode == ScreenMode.Play)
        {
            DrawPlay(font, _service.ActiveSession!);
        }
        else
        {
            DrawResult(font, _service.LastResult!);
        }
    }

    private void DrawSelect(Font font)
    {
        DrawString(font, new Vector2(24.0f, 30.0f), "НАУЧНЫЕ ЛАБОРАТОРИИ", HorizontalAlignment.Left, -1.0f, TitleFont, Cyan);
        DrawString(
            font,
            new Vector2(24.0f, 46.0f),
            "Phase 1 · детерминированные мини-лаборатории: физика, спектры, химия, астрометрия",
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);

        const float cardWidth = 290.0f;
        const float cardHeight = 146.0f;
        const float leftX = 24.0f;
        const float secondX = 326.0f;
        const float topY = 58.0f;
        const float secondY = 212.0f;
        for (int i = 0; i < LabCatalog.Count; i++)
        {
            int column = i % 2;
            int row = i / 2;
            var rect = new Rect2(column == 0 ? leftX : secondX, row == 0 ? topY : secondY, cardWidth, cardHeight);
            _labRects[i] = rect;
            LabInfo info = LabCatalog.All[i];
            bool selected = i == _selectedLab;
            bool hovered = i == _hoveredLab;
            Color background = selected ? CardSelected : CardBg;
            Color border = selected ? Green : hovered ? Cyan : BorderDim;
            DrawRect(rect, background);
            DrawRect(rect, border, false, selected ? 2.0f : 1.0f);

            float x = rect.Position.X + 10.0f;
            float y = rect.Position.Y + 20.0f;
            DrawString(font, new Vector2(x, y), $"{i + 1}. {info.Title}", HorizontalAlignment.Left, -1.0f, HeaderFont, selected ? Green : TextMain);
            DrawString(font, new Vector2(x, y + 15.0f), Fit(font, info.Subtitle, cardWidth - 20.0f, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, Yellow);

            DrawWrapped(font, info.Description, x, y + 31.0f, cardWidth - 20.0f, SmallFont, 3, RowHeightValue - 2.0f, TextDim);

            LabBestScore? best = _service.GetBest(info.Kind);
            string bestLine = best is null || best.Sessions == 0
                ? "Лучший счёт: —"
                : string.Create(CultureInfo.InvariantCulture, $"Лучший счёт: {best.BestScore} · успехов {best.Successes}/{best.Sessions}");
            DrawString(font, new Vector2(x, rect.Position.Y + cardHeight - 22.0f), Fit(font, bestLine, cardWidth - 20.0f, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, TextMain);
            bool unlocked = _service.IsUnlocked(info.UnlockId);
            DrawString(
                font,
                new Vector2(x, rect.Position.Y + cardHeight - 9.0f),
                unlocked ? $"Чертёж получен: {Fit(font, info.UnlockTitle, cardWidth - 115.0f, TinyFont)}" : "Чертёж: не получен",
                HorizontalAlignment.Left,
                -1.0f,
                TinyFont,
                unlocked ? Green : TextDim);
        }

        // Панель сложности и запуска.
        var bar = new Rect2(24.0f, 366.0f, 592.0f, 44.0f);
        DrawRect(bar, PanelBg);
        DrawRect(bar, BorderCyan, false, 1.0f);

        _difficultyRect = new Rect2(32.0f, 376.0f, 196.0f, 24.0f);
        DrawRect(_difficultyRect, _hoveredButton == ButtonDifficulty ? CardSelected : PanelBgAlt);
        DrawRect(_difficultyRect, _hoveredButton == ButtonDifficulty ? Cyan : BorderDim, false, 1.0f);
        string diffText = $"Сложность: {_difficulty}/3  (←/→)";
        DrawString(font, new Vector2(_difficultyRect.Position.X + 8.0f, _difficultyRect.Position.Y + 16.0f), diffText, HorizontalAlignment.Left, -1.0f, BodyFont, TextMain);

        _startRect = new Rect2(238.0f, 376.0f, 170.0f, 24.0f);
        bool startHovered = _hoveredButton == ButtonStart;
        DrawRect(_startRect, startHovered ? new Color(0.1f, 0.22f, 0.12f, 0.96f) : new Color(0.07f, 0.14f, 0.09f, 0.96f));
        DrawRect(_startRect, Green, false, startHovered ? 2.0f : 1.5f);
        DrawString(font, new Vector2(_startRect.Position.X, _startRect.Position.Y + 16.0f), "НАЧАТЬ  [Enter]", HorizontalAlignment.Center, _startRect.Size.X, BodyFont, Green);

        DrawString(
            font,
            new Vector2(418.0f, 384.0f),
            $"Открытий: {_service.State.DiscoveredIds.Count}/{LabDiscoveryCatalog.All.Count}",
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);
        DrawString(
            font,
            new Vector2(418.0f, 398.0f),
            $"Очки исследований: {_service.State.TotalResearchPoints}",
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);

        LabInfo selectedInfo = LabCatalog.Get((LabKind)_selectedLab);
        DrawString(font, new Vector2(24.0f, 430.0f), Fit(font, selectedInfo.ControlsHint, 592.0f, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, Yellow);
        DrawString(font, new Vector2(24.0f, 446.0f), Fit(font, selectedInfo.LowSpecHint, 592.0f, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, TextDim);
        DrawString(
            font,
            new Vector2(24.0f, 464.0f),
            "↑↓/W S — лаборатория · ←→/A D — сложность · 1–4 — выбор · Enter/A — начать · Esc/B — закрыть",
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);
    }

    private void DrawPlay(Font font, LabSession session)
    {
        LabInfo info = session.Info;
        DrawString(font, new Vector2(24.0f, 28.0f), info.Title.ToUpperInvariant(), HorizontalAlignment.Left, -1.0f, TitleFont, Cyan);
        DrawString(
            font,
            new Vector2(24.0f, 46.0f),
            $"Сложность {session.Difficulty}/3 · кадр {session.Frame}/{session.MaxFrames}",
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);

        // Таймер.
        const float timerX = 420.0f;
        const float timerY = 24.0f;
        const float timerW = 196.0f;
        const float timerH = 9.0f;
        double fraction = session.TimeLimitSeconds <= 0.0 ? 0.0 : Math.Clamp(session.RemainingSeconds / session.TimeLimitSeconds, 0.0, 1.0);
        Color timerColor = fraction > 0.5 ? Green : fraction > 0.2 ? Yellow : Red;
        DrawRect(new Rect2(timerX, timerY, timerW, timerH), new Color(0.08f, 0.1f, 0.14f, 0.95f));
        DrawRect(new Rect2(timerX, timerY, timerW * (float)fraction, timerH), timerColor);
        DrawRect(new Rect2(timerX, timerY, timerW, timerH), BorderDim, false, 1.0f);
        DrawString(
            font,
            new Vector2(timerX, 47.0f),
            Fmt("Осталось {0:F1} / {1:F1} с", session.RemainingSeconds, session.TimeLimitSeconds),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            timerColor);

        var stage = new Rect2(20.0f, 58.0f, 600.0f, 326.0f);
        DrawRect(stage, PanelBg);
        DrawRect(stage, BorderCyan, false, 1.0f);

        switch (session)
        {
            case ParticleAcceleratorLab accelerator:
                DrawAccelerator(font, accelerator, stage);
                break;
            case SpectrometerLab spectrometer:
                DrawSpectrometer(font, spectrometer, stage);
                break;
            case ChemistryTitrationLab chemistry:
                DrawChemistry(font, chemistry, stage);
                break;
            case TelescopeAstrometryLab telescope:
                DrawTelescope(font, telescope, stage);
                break;
        }

        DrawString(font, new Vector2(22.0f, 398.0f), Fit(font, session.StatusText, 596.0f, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, TextMain);

        _primaryRect = new Rect2(20.0f, 406.0f, 252.0f, 26.0f);
        _secondaryRect = new Rect2(280.0f, 406.0f, 190.0f, 26.0f);
        _abortRect = new Rect2(478.0f, 406.0f, 142.0f, 26.0f);
        DrawButton(font, _primaryRect, $"{info.PrimaryLabel} [Enter/A]", Green, _hoveredButton == ButtonPrimary);
        DrawButton(font, _secondaryRect, $"{info.SecondaryLabel} [R/X]", Yellow, _hoveredButton == ButtonSecondary);
        DrawButton(font, _abortRect, "ПРЕРВАТЬ [Esc/B]", Red, _hoveredButton == ButtonAbort);

        DrawString(font, new Vector2(22.0f, 448.0f), Fit(font, info.ControlsHint, 596.0f, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, Yellow);
        DrawString(font, new Vector2(22.0f, 464.0f), Fit(font, info.LowSpecHint, 596.0f, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, TextDim);
    }

    private void DrawButton(Font font, Rect2 rect, string label, Color accent, bool hovered)
    {
        DrawRect(rect, hovered ? new Color(0.07f, 0.11f, 0.14f, 0.98f) : PanelBgAlt);
        DrawRect(rect, accent, false, hovered ? 2.0f : 1.0f);
        DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + 17.0f), Fit(font, label, rect.Size.X - 8.0f, SmallFont), HorizontalAlignment.Center, rect.Size.X, SmallFont, accent);
    }

    private void DrawAccelerator(Font font, ParticleAcceleratorLab lab, Rect2 stage)
    {
        float left = stage.Position.X + 18.0f;
        float y = stage.Position.Y + 22.0f;

        // Энергия.
        DrawString(font, new Vector2(left, y), "ЭНЕРГИЯ ПУЧКА", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        DrawString(
            font,
            new Vector2(left, y + 20.0f),
            Fmt("E = {0:F2} / {1:F2} ГэВ  (ошибка {2:F1}%)", lab.EnergyGeV, lab.TargetEnergyGeV, lab.EnergyErrorRelative * 100.0),
            HorizontalAlignment.Left,
            -1.0f,
            BodyFont,
            TextMain);
        double ceiling = lab.EnergyCeilingGeV * 1.05;
        var energyBar = new Rect2(left, y + 28.0f, 262.0f, 16.0f);
        double tolGeV = lab.TargetEnergyGeV * lab.EnergyToleranceRelative;
        float targetX = energyBar.Position.X + (float)((lab.TargetEnergyGeV - tolGeV) / ceiling * energyBar.Size.X);
        float targetW = (float)((2.0 * tolGeV) / ceiling * energyBar.Size.X);
        DrawRect(new Rect2(energyBar.Position.X, energyBar.Position.Y, (float)(Math.Clamp(lab.EnergyGeV / ceiling, 0.0, 1.0) * energyBar.Size.X), energyBar.Size.Y), new Color(0.0f, 0.55f, 0.6f, 0.85f));
        DrawRect(new Rect2(targetX, energyBar.Position.Y, Math.Max(2.0f, targetW), energyBar.Size.Y), new Color(0.49f, 0.99f, 0.0f, 0.28f));
        DrawRect(energyBar, BorderDim, false, 1.0f);
        float targetLine = energyBar.Position.X + (float)(lab.TargetEnergyGeV / ceiling * energyBar.Size.X);
        DrawLine(new Vector2(targetLine, energyBar.Position.Y - 2.0f), new Vector2(targetLine, energyBar.Position.Y + energyBar.Size.Y + 2.0f), Green, 2.0f);
        DrawString(
            font,
            new Vector2(left, y + 60.0f),
            Fmt("Цель {0:F2} ± {1:F2} ГэВ · потолок {2:F2} ГэВ", lab.TargetEnergyGeV, tolGeV, lab.EnergyCeilingGeV),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);

        // Разброс.
        y += 78.0f;
        DrawString(font, new Vector2(left, y), "ПОПЕРЕЧНЫЙ РАЗБРОС", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        Color spreadColor = lab.BeamSpread <= lab.CollisionSpreadLimit ? Green : lab.BeamSpread <= ParticleAcceleratorLab.SpreadLossLimit ? Yellow : Red;
        DrawString(
            font,
            new Vector2(left, y + 20.0f),
            Fmt("σ = {0:F3}  (допуск столкновения {1:F2}, стенка {2:F2})", lab.BeamSpread, lab.CollisionSpreadLimit, ParticleAcceleratorLab.SpreadLossLimit),
            HorizontalAlignment.Left,
            -1.0f,
            BodyFont,
            spreadColor);
        float spreadScale = (float)(ParticleAcceleratorLab.SpreadLossLimit * 1.05);
        var spreadBar = new Rect2(left, y + 28.0f, 262.0f, 14.0f);
        float limitW = (float)(lab.CollisionSpreadLimit / spreadScale * spreadBar.Size.X);
        float lossX = spreadBar.Position.X + (float)(ParticleAcceleratorLab.SpreadLossLimit / spreadScale * spreadBar.Size.X);
        DrawRect(new Rect2(spreadBar.Position.X, spreadBar.Position.Y, limitW, spreadBar.Size.Y), new Color(0.49f, 0.99f, 0.0f, 0.22f));
        DrawRect(new Rect2(spreadBar.Position.X, spreadBar.Position.Y, (float)(Math.Clamp(lab.BeamSpread / spreadScale, 0.0, 1.0) * spreadBar.Size.X), spreadBar.Size.Y), spreadColor);
        DrawRect(spreadBar, BorderDim, false, 1.0f);
        DrawLine(new Vector2(lossX, spreadBar.Position.Y - 2.0f), new Vector2(lossX, spreadBar.Position.Y + spreadBar.Size.Y + 2.0f), Red, 2.0f);

        // ВЧ и фокус.
        y += 66.0f;
        DrawString(font, new Vector2(left, y), Fmt("ВЧ-НАПРЯЖЕНИЕ: {0:F1} / {1:F1} ГэВ/с  (↑/↓)", lab.RfGainGeVPerSecond, ParticleAcceleratorLab.MaxRfGain), HorizontalAlignment.Left, -1.0f, BodyFont, TextMain);
        int rfSteps = (int)Math.Round(ParticleAcceleratorLab.MaxRfGain / ParticleAcceleratorLab.RfGainStep, MidpointRounding.AwayFromZero);
        int rfFilled = (int)Math.Round(lab.RfGainGeVPerSecond / ParticleAcceleratorLab.RfGainStep, MidpointRounding.AwayFromZero);
        for (int i = 0; i < rfSteps; i++)
        {
            var box = new Rect2(left + (i * 18.0f), y + 8.0f, 14.0f, 10.0f);
            DrawRect(box, i < rfFilled ? Yellow : new Color(0.1f, 0.13f, 0.18f, 0.95f));
            DrawRect(box, BorderDim, false, 1.0f);
        }

        y += 36.0f;
        DrawString(font, new Vector2(left, y), Fmt("ФОКУС: {0:F2}  (←/→)", lab.FocusStrength), HorizontalAlignment.Left, -1.0f, BodyFont, TextMain);
        var focusBar = new Rect2(left, y + 8.0f, 262.0f, 10.0f);
        DrawRect(focusBar, new Color(0.1f, 0.13f, 0.18f, 0.95f));
        DrawRect(new Rect2(focusBar.Position.X, focusBar.Position.Y, (float)(lab.FocusStrength * focusBar.Size.X), focusBar.Size.Y), Cyan);
        DrawRect(focusBar, BorderDim, false, 1.0f);
        float overX = focusBar.Position.X + (0.8f * focusBar.Size.X);
        DrawLine(new Vector2(overX, focusBar.Position.Y - 2.0f), new Vector2(overX, focusBar.Position.Y + focusBar.Size.Y + 2.0f), Red, 1.5f);

        y += 34.0f;
        DrawString(
            font,
            new Vector2(left, y),
            Fit(font, $"Частица: {lab.Species.Title} · кольцо R={Fmt("{0:F0}", lab.RingRadiusMeters)} м · ток {Fmt("{0:F2}", lab.BeamCurrent)} · B={Fmt("{0:F3}", lab.MagneticFieldTesla)} Тл", 270.0f, SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);

        // Кольцо/камера справа.
        Vector2 center = new(stage.Position.X + 478.0f, stage.Position.Y + 118.0f);
        const float chamberRadius = 72.0f;
        DrawCircle(center, chamberRadius, new Color(0.05f, 0.08f, 0.12f, 0.95f));
        DrawArc(center, chamberRadius, 0.0f, Mathf.Tau, 48, BorderCyan, 2.0f);
        DrawArc(center, chamberRadius * 0.72f, 0.0f, Mathf.Tau, 48, new Color(0.3f, 0.4f, 0.5f, 0.25f), 1.0f);
        float envelope = (float)Math.Clamp(lab.BeamSpread / ParticleAcceleratorLab.SpreadLossLimit, 0.0, 1.0) * chamberRadius;
        Color envelopeColor = lab.BeamSpread <= lab.CollisionSpreadLimit ? new Color(0.0f, 0.9f, 0.9f, 0.28f) : lab.BeamSpread <= ParticleAcceleratorLab.SpreadLossLimit ? new Color(1.0f, 0.82f, 0.3f, 0.3f) : new Color(1.0f, 0.38f, 0.32f, 0.4f);
        DrawCircle(center, Math.Max(2.0f, envelope), envelopeColor);
        DrawArc(center, Math.Max(2.0f, envelope), 0.0f, Mathf.Tau, 32, spreadColor, 1.5f);
        float angle = (lab.Frame % 900) * 0.09f;
        Vector2 dot = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 46.0f;
        DrawCircle(dot, 3.5f, Green);
        DrawLine(center - new Vector2(6.0f, 0.0f), center + new Vector2(6.0f, 0.0f), TextDim, 1.0f);
        DrawLine(center - new Vector2(0.0f, 6.0f), center + new Vector2(0.0f, 6.0f), TextDim, 1.0f);
        DrawString(font, new Vector2(center.X - 90.0f, center.Y + chamberRadius + 20.0f), "Камера: огибающая пучка", HorizontalAlignment.Center, 180.0f, SmallFont, TextDim);
        DrawString(
            font,
            new Vector2(center.X - 110.0f, center.Y + chamberRadius + 36.0f),
            "Зелёная зона энергии + разброс ниже предела -> Enter",
            HorizontalAlignment.Center,
            220.0f,
            TinyFont,
            Yellow);
    }

    private void DrawSpectrometer(Font font, SpectrometerLab lab, Rect2 stage)
    {
        float left = stage.Position.X + 24.0f;
        float right = stage.Position.X + stage.Size.X - 24.0f;
        float axisWidth = right - left;

        // Калибровочная лампа.
        float y = stage.Position.Y + 22.0f;
        DrawString(font, new Vector2(left, y), Fmt("КАЛИБРОВКА: {0:F2} нм  (←/→, шаг 0.25)", lab.CalibrationNm), HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        DrawString(
            font,
            new Vector2(left, y + 17.0f),
            Fmt("Эталон лампы {0:F1} нм · пик {1:F2} нм · сканов {2}/{3} (шум ±{4:F2} нм, R — скан)",
                lab.LampTrueWavelengthNm,
                lab.LampCorrectedNm,
                lab.ScanCount,
                SpectrometerLab.MaxScans,
                lab.NoiseAmplitudeNm),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);
        float lampStripY = y + 30.0f;
        var lampRect = new Rect2(left, lampStripY, axisWidth, 26.0f);
        DrawRect(lampRect, new Color(0.02f, 0.03f, 0.05f, 0.95f));
        DrawRect(lampRect, BorderDim, false, 1.0f);
        float lampTrueX = MapWavelength(lab.LampTrueWavelengthNm, left, axisWidth);
        float lampObservedX = MapWavelength(lab.LampCorrectedNm, left, axisWidth);
        DrawLine(new Vector2(lampTrueX, lampStripY + 2.0f), new Vector2(lampTrueX, lampStripY + 24.0f), Cyan, 2.0f);
        DrawLine(new Vector2(lampObservedX, lampStripY + 2.0f), new Vector2(lampObservedX, lampStripY + 24.0f), Yellow, 2.0f);
        DrawString(font, new Vector2(lampTrueX - 30.0f, lampStripY + 38.0f), "эталон", HorizontalAlignment.Center, 60.0f, TinyFont, Cyan);
        DrawString(font, new Vector2(lampObservedX - 30.0f, lampStripY + 38.0f), "пик лампы", HorizontalAlignment.Center, 60.0f, TinyFont, Yellow);

        // Спектр образца (исправленный).
        float spectrumTop = stage.Position.Y + 110.0f;
        float spectrumBaseline = spectrumTop + 112.0f;
        DrawString(font, new Vector2(left, spectrumTop - 8.0f), "СПЕКТР ОБРАЗЦА (исправленный калибровкой)", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        DrawLine(new Vector2(left, spectrumBaseline), new Vector2(right, spectrumBaseline), BorderDim, 1.0f);
        IReadOnlyList<double> lines = lab.CorrectedLinesNm;
        for (int i = 0; i < lines.Count; i++)
        {
            float x = MapWavelength(lines[i], left, axisWidth);
            Color color = WavelengthColor(lines[i]);
            DrawLine(new Vector2(x, spectrumTop + 12.0f), new Vector2(x, spectrumBaseline), color, 3.0f);
            DrawString(font, new Vector2(x - 22.0f, spectrumTop + 8.0f), Fmt("{0:F1}", lines[i]), HorizontalAlignment.Center, 44.0f, TinyFont, color);
        }

        // Эталон кандидата.
        float referenceTop = spectrumBaseline + 20.0f;
        DrawString(
            font,
            new Vector2(left, referenceTop),
            Fmt("ЭТАЛОН КАНДИДАТА: {0} — {1}  (↑/↓, {2}-й из {3})", lab.CandidateElement.Symbol, lab.CandidateElement.Title, lab.CandidateIndex + 1, lab.CandidateCount),
            HorizontalAlignment.Left,
            -1.0f,
            SectionFont,
            Yellow);
        DrawLine(new Vector2(left, referenceTop + 34.0f), new Vector2(right, referenceTop + 34.0f), BorderDim, 1.0f);
        IReadOnlyList<double> candidateLines = lab.CandidateElement.LinesNm;
        for (int i = 0; i < candidateLines.Count; i++)
        {
            float x = MapWavelength(candidateLines[i], left, axisWidth);
            DrawLine(new Vector2(x, referenceTop + 10.0f), new Vector2(x, referenceTop + 34.0f), Yellow, 2.0f);
        }

        DrawString(
            font,
            new Vector2(left, referenceTop + 50.0f),
            Fit(font, "Линии эталона, нм: " + string.Join(", ", FormatLines(candidateLines)), axisWidth, SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);

        // Шкала длин волн.
        float scaleY = referenceTop + 68.0f;
        DrawLine(new Vector2(left, scaleY), new Vector2(right, scaleY), BorderDim, 1.0f);
        for (int nm = 380; nm <= 780; nm += 20)
        {
            float x = MapWavelength(nm, left, axisWidth);
            float tick = nm % 100 == 0 ? 7.0f : 4.0f;
            DrawLine(new Vector2(x, scaleY), new Vector2(x, scaleY + tick), BorderDim, 1.0f);
            if (nm % 100 == 0 || nm == 380 || nm == 780)
            {
                DrawString(font, new Vector2(x - 20.0f, scaleY + 18.0f), Fmt("{0}", nm), HorizontalAlignment.Center, 40.0f, TinyFont, TextDim);
            }
        }

        DrawString(
            font,
            new Vector2(left, scaleY + 36.0f),
            Fit(font, "Совместите жёлтый пик лампы с голубым эталоном, затем выберите элемент, чьи штрихи совпадают с линиями образца.", axisWidth, SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            Yellow);
    }

    private void DrawChemistry(Font font, ChemistryTitrationLab lab, Rect2 stage)
    {
        float x0 = stage.Position.X + 18.0f;
        float top = stage.Position.Y + 22.0f;

        // Бюретка.
        DrawString(font, new Vector2(x0, top), "БЮРЕТКА (NaOH 0.1 М)", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        var burette = new Rect2(x0 + 6.0f, top + 14.0f, 22.0f, 210.0f);
        DrawRect(burette, new Color(0.02f, 0.03f, 0.05f, 0.95f));
        double fill = lab.BuretteFillFraction;
        if (fill > 0.0)
        {
            float liquidHeight = (float)(fill * burette.Size.Y);
            DrawRect(new Rect2(burette.Position.X + 2.0f, burette.Position.Y, burette.Size.X - 4.0f, liquidHeight), Cyan);
        }

        DrawRect(burette, BorderCyan, false, 1.0f);
        for (int i = 0; i <= 3; i++)
        {
            float tickY = burette.Position.Y + (burette.Size.Y * i / 3.0f);
            DrawLine(new Vector2(burette.Position.X + burette.Size.X, tickY), new Vector2(burette.Position.X + burette.Size.X + 6.0f, tickY), BorderDim, 1.0f);
            DrawString(font, new Vector2(burette.Position.X + burette.Size.X + 8.0f, tickY + 3.0f), Fmt("{0}", i * 20), HorizontalAlignment.Left, -1.0f, TinyFont, TextDim);
        }

        DrawString(font, new Vector2(x0, burette.Position.Y + burette.Size.Y + 18.0f), Fmt("{0:F2} / 60 мл", lab.AddedVolumeMl), HorizontalAlignment.Left, -1.0f, BodyFont, TextMain);
        DrawString(font, new Vector2(x0, burette.Position.Y + burette.Size.Y + 33.0f), Fmt("Капель: {0}", lab.DropCount), HorizontalAlignment.Left, -1.0f, SmallFont, TextDim);

        // Кран.
        float valveY = burette.Position.Y + burette.Size.Y + 46.0f;
        DrawString(font, new Vector2(x0, valveY), Fmt("Кран {0}/{1}: {2:F2} мл/с", lab.ValveLevel, lab.MaxValveLevel, lab.ValveRateMlPerSecond), HorizontalAlignment.Left, -1.0f, SmallFont, TextMain);
        for (int i = 0; i <= lab.MaxValveLevel; i++)
        {
            var box = new Rect2(x0 + (i * 20.0f), valveY + 8.0f, 16.0f, 10.0f);
            DrawRect(box, i <= lab.ValveLevel && lab.ValveLevel > 0 ? Yellow : new Color(0.1f, 0.13f, 0.18f, 0.95f));
            DrawRect(box, BorderDim, false, 1.0f);
        }

        // Стакан и pH.
        float beakerX = stage.Position.X + 152.0f;
        double ph = lab.CurrentPh;
        DrawString(font, new Vector2(beakerX, top), "РАСТВОР", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        DrawString(font, new Vector2(beakerX, top + 34.0f), Fmt("pH {0:F2}", ph), HorizontalAlignment.Left, -1.0f, BigFont, PhColor(ph));
        DrawString(font, new Vector2(beakerX, top + 52.0f), Fmt("Индикатор: {0}", lab.IndicatorTitle), HorizontalAlignment.Left, -1.0f, SmallFont, PhColor(ph));
        var beaker = new Rect2(beakerX, top + 72.0f, 128.0f, 150.0f);
        DrawRect(beaker, new Color(0.03f, 0.04f, 0.06f, 0.95f));
        float liquidTop = beaker.Position.Y + 14.0f;
        DrawRect(new Rect2(beaker.Position.X + 4.0f, liquidTop, beaker.Size.X - 8.0f, beaker.Size.Y - 18.0f), PhColor(ph, 0.55f));
        DrawRect(beaker, BorderCyan, false, 1.5f);
        DrawLine(new Vector2(beaker.Position.X + 4.0f, liquidTop), new Vector2(beaker.Position.X + beaker.Size.X - 4.0f, liquidTop), PhColor(ph, 0.9f), 1.5f);
        DrawLine(new Vector2(beaker.Position.X + beaker.Size.X * 0.5f, burette.Position.Y + burette.Size.Y), new Vector2(beaker.Position.X + beaker.Size.X * 0.5f, beaker.Position.Y + 2.0f), new Color(0.3f, 0.4f, 0.5f, 0.35f), 1.0f);

        DrawString(
            font,
            new Vector2(beakerX, beaker.Position.Y + beaker.Size.Y + 18.0f),
            Fit(font, $"{lab.Analyte.Title} ({lab.Analyte.Formula})", 150.0f, SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextMain);
        DrawString(
            font,
            new Vector2(beakerX, beaker.Position.Y + beaker.Size.Y + 32.0f),
            Fit(font, lab.Analyte.ReactionEquation, 150.0f, TinyFont),
            HorizontalAlignment.Left,
            -1.0f,
            TinyFont,
            TextDim);

        // Кривая pH.
        float chartX = stage.Position.X + 318.0f;
        float chartW = 264.0f;
        float chartTop = stage.Position.Y + 36.0f;
        float chartH = 204.0f;
        DrawString(font, new Vector2(chartX, top), "КРИВАЯ ТИТРОВАНИЯ (pH от объёма)", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        var chart = new Rect2(chartX, chartTop, chartW, chartH);
        DrawRect(chart, new Color(0.02f, 0.03f, 0.05f, 0.95f));
        DrawRect(chart, BorderDim, false, 1.0f);
        for (int phTick = 2; phTick <= 12; phTick += 2)
        {
            float lineY = MapPh(phTick, chartTop, chartH);
            DrawLine(new Vector2(chart.Position.X, lineY), new Vector2(chart.Position.X + chartW, lineY), GridLine, 1.0f);
            DrawString(font, new Vector2(chart.Position.X - 22.0f, lineY + 3.0f), Fmt("{0}", phTick), HorizontalAlignment.Left, -1.0f, TinyFont, TextDim);
        }

        // Розовая зона индикатора 8.2..10.0.
        float pinkTop = MapPh(ChemistryTitrationLab.IndicatorMagentaPh, chartTop, chartH);
        float pinkBottom = MapPh(ChemistryTitrationLab.IndicatorPinkPh, chartTop, chartH);
        DrawRect(new Rect2(chart.Position.X, pinkTop, chartW, pinkBottom - pinkTop), new Color(1.0f, 0.45f, 0.75f, 0.12f));
        for (int mlTick = 20; mlTick <= 60; mlTick += 20)
        {
            float lineX = chart.Position.X + (chartW * mlTick / 60.0f);
            DrawLine(new Vector2(lineX, chart.Position.Y), new Vector2(lineX, chart.Position.Y + chartH), GridLine, 1.0f);
            DrawString(font, new Vector2(lineX - 14.0f, chart.Position.Y + chartH + 12.0f), Fmt("{0} мл", mlTick), HorizontalAlignment.Center, 28.0f, TinyFont, TextDim);
        }

        if (_phHistory.Count >= 2)
        {
            var points = new Vector2[_phHistory.Count];
            for (int i = 0; i < _phHistory.Count; i++)
            {
                double volume = Math.Clamp(_phHistory[i].Volume, 0.0, ChemistryTitrationLab.BuretteCapacityMl);
                double value = Math.Clamp(_phHistory[i].Ph, 0.0, 14.0);
                points[i] = new Vector2(
                    chart.Position.X + (float)(volume / ChemistryTitrationLab.BuretteCapacityMl * chartW),
                    MapPh(value, chartTop, chartH));
            }

            DrawPolyline(points, Yellow, 1.5f);
        }
        else
        {
            DrawString(font, new Vector2(chart.Position.X + 10.0f, chart.Position.Y + 22.0f), "Откройте кран (↑) — кривая появится здесь.", HorizontalAlignment.Left, chartW - 20.0f, TinyFont, TextDim);
        }

        DrawString(
            font,
            new Vector2(chartX, chart.Position.Y + chartH + 28.0f),
            Fit(font, "Розовая полоса — область фенолфталеина (pH 8.2–10.0). Остановите подачу у скачка pH.", chartW, TinyFont),
            HorizontalAlignment.Left,
            -1.0f,
            TinyFont,
            TextDim);
    }

    private void DrawTelescope(Font font, TelescopeAstrometryLab lab, Rect2 stage)
    {
        float chartLeft = stage.Position.X + 56.0f;
        float chartRight = stage.Position.X + stage.Size.X - 22.0f;
        float chartTop = stage.Position.Y + 28.0f;
        float chartBottom = stage.Position.Y + 264.0f;
        float chartW = chartRight - chartLeft;
        float chartH = chartBottom - chartTop;
        const double minFlux = 0.975;
        const double maxFlux = 1.005;

        DrawString(font, new Vector2(stage.Position.X + 18.0f, stage.Position.Y + 16.0f), "КРИВАЯ БЛЕСКА (поток от времени)", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        DrawString(
            font,
            new Vector2(chartRight - 240.0f, stage.Position.Y + 16.0f),
            Fmt("t = {0:F2} сут · темп x{1:F0} · точек {2}", lab.SimTimeDays, lab.Warp, lab.Samples.Count),
            HorizontalAlignment.Right,
            240.0f,
            SmallFont,
            TextMain);

        var chart = new Rect2(chartLeft, chartTop, chartW, chartH);
        DrawRect(chart, new Color(0.02f, 0.03f, 0.05f, 0.95f));
        DrawRect(chart, BorderDim, false, 1.0f);

        // Сетка по потоку.
        for (int i = 0; i <= 6; i++)
        {
            double flux = 1.0 - (0.005 * i);
            float lineY = MapFlux(flux, chartTop, chartH, minFlux, maxFlux);
            Color lineColor = i == 0 ? new Color(0.0f, 0.9f, 0.9f, 0.45f) : GridLine;
            DrawLine(new Vector2(chart.Position.X, lineY), new Vector2(chart.Position.X + chartW, lineY), lineColor, 1.0f);
            DrawString(font, new Vector2(stage.Position.X + 8.0f, lineY + 3.0f), Fmt("{0:F3}", flux), HorizontalAlignment.Left, -1.0f, TinyFont, TextDim);
        }

        double timeMax = Math.Max(2.0, lab.SimTimeDays * 1.02);
        double dayStep = timeMax > 12.0 ? 2.0 : 1.0;
        for (double day = 0.0; day <= timeMax + 1e-9; day += dayStep)
        {
            float lineX = chart.Position.X + (float)(day / timeMax * chartW);
            DrawLine(new Vector2(lineX, chart.Position.Y), new Vector2(lineX, chart.Position.Y + chartH), GridLine, 1.0f);
            DrawString(font, new Vector2(lineX - 16.0f, chart.Position.Y + chartH + 12.0f), Fmt("{0:F0}", day), HorizontalAlignment.Center, 32.0f, TinyFont, TextDim);
        }

        DrawString(font, new Vector2(stage.Position.X + 8.0f, chart.Position.Y + chartH + 12.0f), "сут", HorizontalAlignment.Left, -1.0f, TinyFont, TextDim);

        IReadOnlyList<LabFluxSample> samples = lab.Samples;
        if (samples.Count >= 2)
        {
            var points = new Vector2[samples.Count];
            for (int i = 0; i < samples.Count; i++)
            {
                double time = Math.Clamp(samples[i].TimeDays, 0.0, timeMax);
                double flux = Math.Clamp(samples[i].Flux, minFlux, maxFlux);
                points[i] = new Vector2(
                    chart.Position.X + (float)(time / timeMax * chartW),
                    MapFlux(flux, chartTop, chartH, minFlux, maxFlux));
            }

            DrawPolyline(points, Green, 1.5f);
        }

        // Маркер текущего измерения.
        if (samples.Count > 0)
        {
            LabFluxSample last = samples[^1];
            float markerX = chart.Position.X + (float)(Math.Clamp(last.TimeDays, 0.0, timeMax) / timeMax * chartW);
            float markerY = MapFlux(Math.Clamp(last.Flux, minFlux, maxFlux), chartTop, chartH, minFlux, maxFlux);
            DrawCircle(new Vector2(markerX, markerY), 2.5f, Yellow);
        }

        // Приборные оценки.
        float infoY = chart.Position.Y + chartH + 34.0f;
        DrawString(
            font,
            new Vector2(chartLeft, infoY),
            Fmt("ПЕРИОД: {0:F2} сут  (↑/↓, шаг 0.02)", lab.PeriodEstimateDays),
            HorizontalAlignment.Left,
            -1.0f,
            BodyFont,
            Yellow);
        DrawString(
            font,
            new Vector2(chartLeft + 286.0f, infoY),
            Fmt("ГЛУБИНА: {0:F2}%  (←/→, шаг 0.025%)", lab.DepthEstimate * 100.0),
            HorizontalAlignment.Left,
            250.0f,
            BodyFont,
            Yellow);
        DrawString(
            font,
            new Vector2(chartLeft, infoY + 18.0f),
            Fit(font, "Расстояние между минимумами = период; 1 − поток в минимуме = глубина. R — ускорить время (x1/x4/x10).", chartW, SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            TextDim);
    }

    private void DrawResult(Font font, LabResult result)
    {
        LabInfo info = LabCatalog.Get(result.Kind);
        Color accent = result.Outcome switch
        {
            LabOutcome.Success => Green,
            LabOutcome.Partial => Yellow,
            _ => Red,
        };
        string outcomeTitle = result.Outcome switch
        {
            LabOutcome.Success => "УСПЕХ",
            LabOutcome.Partial => "ЧАСТИЧНЫЙ РЕЗУЛЬТАТ",
            _ => "ПРОВАЛ",
        };

        var panel = new Rect2(72.0f, 54.0f, 496.0f, 372.0f);
        DrawRect(panel, PanelBg);
        DrawRect(panel, accent, false, 2.0f);
        DrawRect(new Rect2(panel.Position + new Vector2(3.0f, 3.0f), panel.Size - new Vector2(6.0f, 6.0f)), BorderDim, false, 1.0f);

        float x = panel.Position.X + 22.0f;
        float w = panel.Size.X - 44.0f;
        float y = panel.Position.Y + 32.0f;
        DrawString(font, new Vector2(x, y), outcomeTitle, HorizontalAlignment.Left, -1.0f, 20, accent);
        DrawString(font, new Vector2(x, y + 17.0f), $"{info.Title} · сложность {result.Difficulty}/3 · {Fmt("{0:F1} с", result.ElapsedSeconds)}", HorizontalAlignment.Left, -1.0f, SmallFont, TextDim);

        DrawString(font, new Vector2(x, y + 52.0f), Fmt("СЧЁТ: {0} / {1}", result.Score, LabConstants.MaxScore), HorizontalAlignment.Left, -1.0f, HeaderFont, TextMain);
        var scoreBar = new Rect2(x, y + 60.0f, w, 10.0f);
        DrawRect(scoreBar, new Color(0.08f, 0.1f, 0.14f, 0.95f));
        DrawRect(new Rect2(scoreBar.Position.X, scoreBar.Position.Y, (float)Math.Clamp((double)result.Score / LabConstants.MaxScore, 0.0, 1.0) * scoreBar.Size.X, scoreBar.Size.Y), accent);
        DrawRect(scoreBar, BorderDim, false, 1.0f);

        y += 92.0f;
        List<string> summaryLines = WrapLines(font, result.Summary, w, BodyFont, 3);
        for (int i = 0; i < summaryLines.Count; i++)
        {
            DrawString(font, new Vector2(x, y + (i * 13.0f)), summaryLines[i], HorizontalAlignment.Left, -1.0f, BodyFont, TextMain);
        }

        y += 46.0f;
        DrawString(font, new Vector2(x, y), "ОТКРЫТИЯ", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        y += 15.0f;
        if (result.Discoveries.Count == 0)
        {
            DrawString(font, new Vector2(x, y), "— новых открытий нет", HorizontalAlignment.Left, -1.0f, SmallFont, TextDim);
            y += 13.0f;
        }
        else
        {
            for (int i = 0; i < result.Discoveries.Count && i < 3; i++)
            {
                DrawString(font, new Vector2(x, y), Fit(font, "• " + LabDiscoveryCatalog.Title(result.Discoveries[i]), w, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, Green);
                y += 13.0f;
            }
        }

        y += 8.0f;
        DrawString(font, new Vector2(x, y), "НАГРАДЫ (данные-хуки, применяет мир)", HorizontalAlignment.Left, -1.0f, SectionFont, Cyan);
        y += 15.0f;
        if (result.Rewards.Count == 0)
        {
            DrawString(font, new Vector2(x, y), "—", HorizontalAlignment.Left, -1.0f, SmallFont, TextDim);
        }
        else
        {
            for (int i = 0; i < result.Rewards.Count && i < 5; i++)
            {
                LabRewardHook hook = result.Rewards[i];
                string line = hook.Kind switch
                {
                    LabRewardKinds.ResearchPoints => $"+{hook.Amount} {hook.Description}",
                    LabRewardKinds.Resource => $"+{hook.Amount} {hook.Description} ({hook.Id})",
                    _ => $"{hook.Description} [{hook.Kind}]",
                };
                DrawString(font, new Vector2(x, y), Fit(font, "• " + line, w, SmallFont), HorizontalAlignment.Left, -1.0f, SmallFont, Yellow);
                y += 13.0f;
            }
        }

        _resultContinueRect = new Rect2(panel.Position.X + 140.0f, panel.Position.Y + panel.Size.Y - 42.0f, 216.0f, 26.0f);
        DrawButton(font, _resultContinueRect, "ПРОДОЛЖИТЬ [Enter/A/клик]", accent, _hoveredButton == ButtonContinue);
    }

    private static float MapWavelength(double wavelengthNm, float left, float width)
    {
        double clamped = Math.Clamp(wavelengthNm, 380.0, 780.0);
        return left + (float)((clamped - 380.0) / 400.0 * width);
    }

    private static float MapPh(double ph, float top, float height)
    {
        double clamped = Math.Clamp(ph, 0.0, 14.0);
        return top + (float)((1.0 - (clamped / 14.0)) * height);
    }

    private static float MapFlux(double flux, float top, float height, double minFlux, double maxFlux)
    {
        double normalized = (flux - minFlux) / (maxFlux - minFlux);
        return top + (float)((1.0 - Math.Clamp(normalized, 0.0, 1.0)) * height);
    }

    private static Color WavelengthColor(double wavelengthNm)
    {
        if (wavelengthNm < 440.0)
        {
            return new Color(0.55f, 0.35f, 1.0f);
        }

        if (wavelengthNm < 490.0)
        {
            return new Color(0.2f, 0.65f, 1.0f);
        }

        if (wavelengthNm < 510.0)
        {
            return Cyan;
        }

        if (wavelengthNm < 580.0)
        {
            return Green;
        }

        if (wavelengthNm < 620.0)
        {
            return Yellow;
        }

        return Red;
    }

    private static Color PhColor(double ph, double alpha = 1.0)
    {
        if (ph < 6.0)
        {
            return new Color(0.75f, 0.85f, 0.95f, (float)alpha);
        }

        if (ph < ChemistryTitrationLab.IndicatorPinkPh)
        {
            return new Color(0.86f, 0.94f, 1.0f, (float)alpha);
        }

        if (ph <= ChemistryTitrationLab.IndicatorMagentaPh)
        {
            return new Color(1.0f, 0.55f, 0.8f, (float)alpha);
        }

        return new Color(0.95f, 0.2f, 0.62f, (float)alpha);
    }

    private static string[] FormatLines(IReadOnlyList<double> lines)
    {
        var result = new string[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            result[i] = lines[i].ToString("F1", CultureInfo.InvariantCulture);
        }

        return result;
    }

    private static string Fmt(string format, params object[] args)
        => string.Format(CultureInfo.InvariantCulture, format, args);

    private static string Fit(Font font, string text, float maxWidth, int size)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0.0f)
        {
            return string.Empty;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, size).X <= maxWidth)
        {
            return text;
        }

        string trimmed = text;
        while (trimmed.Length > 1 && font.GetStringSize(trimmed + "…", HorizontalAlignment.Left, -1.0f, size).X > maxWidth)
        {
            trimmed = trimmed[..^1];
        }

        return trimmed + "…";
    }

    private static List<string> WrapLines(Font font, string text, float maxWidth, int size, int maxLines)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || maxLines <= 0)
        {
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string candidate = current.Length == 0 ? words[i] : current + " " + words[i];
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1.0f, size).X <= maxWidth)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
                current = string.Empty;
            }

            if (lines.Count >= maxLines - 1)
            {
                break;
            }

            current = Fit(font, words[i], maxWidth, size);
        }

        if (lines.Count < maxLines && current.Length > 0)
        {
            lines.Add(current);
        }
        else if (lines.Count == maxLines && current.Length > 0)
        {
            string last = lines[^1];
            lines[^1] = Fit(font, last + " " + current, maxWidth, size);
        }

        return lines;
    }

    private void DrawWrapped(Font font, string text, float x, float y, float maxWidth, int size, int maxLines, float lineHeight, Color color)
    {
        List<string> lines = WrapLines(font, text, maxWidth, size, maxLines);
        for (int i = 0; i < lines.Count; i++)
        {
            DrawString(font, new Vector2(x, y + (i * lineHeight)), lines[i], HorizontalAlignment.Left, -1.0f, size, color);
        }
    }
}
