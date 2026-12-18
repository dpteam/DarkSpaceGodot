using System;
using System.Collections.Generic;
using DarkSpace.Core.Cheats.SecretCodes;
using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// Standalone PS1-стиль (640×480) оверлей секретных кодов: буфер ввода, подсказки, найденные
/// коды, последние попытки и тост сработавшего эффекта.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей рисуется процедурно (без сцен, текстур и шейдеров) через <see cref="_Draw"/> и
/// использует только встроенный шрифт движка. Логика целиком в
/// <see cref="DarkSpace.Core.Cheats.SecretCodes"/>: оверлей — тонкий адаптер ввода/вывода.
/// </para>
/// <para>
/// Управление: клавиатура (стрелки, Enter/Space, Backspace, F1..F4, PgUp/PgDn, буквы A–Z,
/// F5 — сетка букв, F9 — открыть/закрыть, Esc — закрыть), геймпад (D-pad/левый стик,
/// A/B/X/Y, Start/Back, LB/RB, R3 — сетка букв), мышь (закрыть, экранные кнопки, сетка букв).
/// </para>
/// <para>
/// Технический долг: оверлей — представление без правил мира; в полёте/хабе его ставит и
/// настраивает <see cref="SecretCodeBridge"/> (тот же мир, без смены сцены), а эффекты
/// возвращаются как <see cref="SecretEffectIntent"/>, маршрутизируются
/// <see cref="SecretEffectRouting"/> и применяются мостом через
/// <see cref="RedemptionResolved"/>. Сам оверлей мир не мутирует.
/// </para>
/// </remarks>
public partial class SecretCodeOverlay : Control
{
    /// <summary>Z-индекс оверлея поверх обычного HUD (ниже порталов и PS1-постобработки).</summary>
    public const int OverlayZIndex = 40;

    /// <summary>Ширина виртуального экрана PS1.</summary>
    public const float PanelWidth = 640f;

    /// <summary>Высота виртуального экрана PS1.</summary>
    public const float PanelHeight = 480f;

    /// <summary>Сколько секунд показывается тост сработавшего кода.</summary>
    public const float ToastSeconds = 2.5f;

    private const int GridColumns = 7;
    private const float GridX = 466f;
    private const float GridY = 358f;
    private const float GridCellWidth = 19f;
    private const float GridCellHeight = 17f;
    private const float StickPressThreshold = 0.6f;
    private const float StickReleaseThreshold = 0.3f;
    private const int MaxHintRows = 10;

    private static readonly Rect2 CloseButtonRect = new(584f, 8f, 44f, 20f);
    private static readonly Rect2 GridToggleRect = new(552f, 316f, 68f, 18f);
    private static readonly Rect2 PadSelectRect = new(384f, 316f, 52f, 18f);
    private static readonly Rect2 PadStartRect = new(440f, 316f, 48f, 18f);
    private static readonly Rect2 PadLeftShoulderRect = new(492f, 316f, 26f, 18f);
    private static readonly Rect2 PadRightShoulderRect = new(522f, 316f, 26f, 18f);
    private static readonly Rect2 PadConfirmRect = new(384f, 340f, 32f, 18f);
    private static readonly Rect2 PadCancelRect = new(420f, 340f, 32f, 18f);
    private static readonly Rect2 PadActionXRect = new(456f, 340f, 32f, 18f);
    private static readonly Rect2 PadActionYRect = new(492f, 340f, 32f, 18f);
    private static readonly Rect2 PadUpRect = new(404f, 362f, 34f, 18f);
    private static readonly Rect2 PadLeftRect = new(384f, 382f, 34f, 18f);
    private static readonly Rect2 PadDownRect = new(404f, 382f, 34f, 18f);
    private static readonly Rect2 PadRightRect = new(424f, 382f, 34f, 18f);

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelBg = new(0.025f, 0.04f, 0.07f, 0.97f);
    private static readonly Color InnerBg = new(0.04f, 0.065f, 0.105f, 0.96f);
    private static readonly Color Border = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color DimBorder = new(0.18f, 0.34f, 0.46f, 1f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color Cyan = new(0.3f, 0.9f, 1f, 1f);
    private static readonly Color TextMain = new(0.83f, 0.9f, 0.96f, 1f);
    private static readonly Color TextDim = new(0.5f, 0.6f, 0.72f, 1f);
    private static readonly Color Highlight = new(0.07f, 0.16f, 0.17f, 0.92f);
    private static readonly Color Yellow = new(1f, 0.78f, 0.3f, 1f);
    private static readonly Color Scanline = new(1f, 1f, 1f, 0.035f);

    private SecretCodeController _controller = new();
    private SecretCodeTheme _theme = SecretCodeTheme.Default;
    private bool _open;
    private double _gameSeconds;
    private string _toastTitle = string.Empty;
    private string _toastBody = string.Empty;
    private double _toastUntil;
    private bool _gridFocused;
    private int _gridCursor;
    private SecretInputToken _mouseHeldToken = SecretInputToken.None;
    private bool _stickLeft;
    private bool _stickRight;
    private bool _stickUp;
    private bool _stickDown;

    /// <summary>Открыт ли оверлей.</summary>
    public bool IsOpen => _open;

    /// <summary>Активный каталог секретных кодов.</summary>
    public SecretCodeCatalog Catalog => _controller.Catalog;

    /// <summary>
    /// Событие разрешённой или отклонённой попытки ввода: внешний слой (мост полёта/хаба)
    /// превращает <see cref="SecretCodeRedemption.Effect"/> в применение эффекта.
    /// </summary>
    public event Action<SecretCodeRedemption>? RedemptionResolved;

    /// <summary>Тема акцента оверлея (переключается кодами-эффектами, только представление).</summary>
    public SecretCodeTheme AccentTheme
    {
        get => _theme;
        set
        {
            if (_theme == value)
            {
                return;
            }

            _theme = value;
            QueueRedraw();
        }
    }

    /// <summary>Контроллер ввода/состояния/аудита.</summary>
    public SecretCodeController Controller => _controller;

    /// <summary>Состояние найденных кодов.</summary>
    public SecretCodesState State => _controller.State;

    /// <summary>Мировой сид для контекста и аудита.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Идентификатор игрока/актора для аудита.</summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>Одиночная ли игра (в мультиплеере коды отклоняются правилами).</summary>
    public bool SinglePlayer { get; set; } = true;

    /// <summary>Разрешены ли секретные коды настройками.</summary>
    public bool SecretCodesEnabled { get; set; } = true;

    /// <summary>Заблокирован ли ввод (например, открыт чат).</summary>
    public bool InputBlocked { get; set; }

    /// <summary>Активна ли песочница (информационный флаг контекста).</summary>
    public bool SandboxActive { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ZIndex = OverlayZIndex;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        SetProcess(true);
        SetProcessInput(true);
        Visible = _open;
    }

    /// <summary>
    /// Перенастраивает оверлей на загруженное состояние/мир (например, после загрузки сейва).
    /// </summary>
    /// <param name="state">Состояние секретных кодов (может быть <see langword="null"/> — новое).</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="actorId">Идентификатор игрока/актора.</param>
    public void Configure(SecretCodesState? state, ulong worldSeed = 0UL, string actorId = "")
    {
        WorldSeed = worldSeed;
        ActorId = actorId ?? string.Empty;
        _controller = new SecretCodeController(SecretCodeCatalog.Default, state);
        _toastTitle = string.Empty;
        _toastBody = string.Empty;
        _toastUntil = 0.0;
        _gridFocused = false;
        _gridCursor = 0;
        _mouseHeldToken = SecretInputToken.None;
        _stickLeft = false;
        _stickRight = false;
        _stickUp = false;
        _stickDown = false;
        _gameSeconds = 0.0;
        QueueRedraw();
    }

    /// <summary>Открывает оверлей.</summary>
    public void Open()
    {
        if (_open)
        {
            return;
        }

        _open = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        _gridFocused = false;
        QueueRedraw();
    }

    /// <summary>Закрывает оверлей, отпуская зажатые кнопки в детекторе.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        IReadOnlyList<SecretInputToken> held = _controller.Detector.HeldTokensSnapshot();
        for (int i = 0; i < held.Count; i++)
        {
            _controller.Release(held[i], _gameSeconds);
        }

        _mouseHeldToken = SecretInputToken.None;
        _stickLeft = false;
        _stickRight = false;
        _stickUp = false;
        _stickDown = false;
        _gridFocused = false;
        _open = false;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Переключает оверлей (открыть/закрыть).</summary>
    public void Toggle()
    {
        if (_open)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open)
        {
            return;
        }

        _gameSeconds += Math.Max(0.0, delta);
        IReadOnlyList<SecretCodeRedemption> redemptions = _controller.Update(_gameSeconds, BuildContext());
        for (int i = 0; i < redemptions.Count; i++)
        {
            Apply(redemptions[i]);
        }

        if (_toastTitle.Length > 0 && _gameSeconds >= _toastUntil)
        {
            _toastTitle = string.Empty;
            _toastBody = string.Empty;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        bool handled = false;
        switch (@event)
        {
            case InputEventKey key:
                handled = HandleKey(key);
                break;
            case InputEventJoypadButton joy:
                handled = HandleJoyButton(joy);
                break;
            case InputEventJoypadMotion motion:
                handled = HandleJoyMotion(motion);
                break;
            case InputEventMouseButton mouse:
                handled = HandleMouseButton(mouse);
                break;
            case InputEventMouseMotion when _open:
                handled = false;
                break;
        }

        if (handled)
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_open)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(PanelWidth, PanelHeight);
        }

        Vector2 origin = PanelOrigin();
        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        var panel = new Rect2(origin.X, origin.Y, PanelWidth, PanelHeight);
        DrawRect(panel, PanelBg);
        DrawRect(panel, ThemeAccent, false, 2f);
        DrawRect(panel.Grow(-3f), DimBorder, false, 1f);
        for (float y = 4f; y < PanelHeight; y += 4f)
        {
            DrawLine(new Vector2(origin.X + 4f, origin.Y + y), new Vector2(origin.X + PanelWidth - 4f, origin.Y + y), Scanline, 1f);
        }

        DrawHeader(font, origin);
        DrawHintList(font, origin);
        DrawRightColumn(font, origin);
        DrawFooter(font, origin);
    }

    private SecretCodeContext BuildContext() => new()
    {
        IsSinglePlayer = SinglePlayer,
        SecretCodesEnabled = SecretCodesEnabled,
        InputBlocked = InputBlocked,
        SandboxActive = SandboxActive,
        WorldSeed = WorldSeed,
        ActorId = ActorId,
    };

    private Color ThemeAccent
    {
        get
        {
            (byte red, byte green, byte blue) = SecretCodeThemes.Accent(_theme);
            return Color.Color8(red, green, blue);
        }
    }

    private Vector2 PanelOrigin()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(PanelWidth, PanelHeight);
        }

        return new Vector2(Mathf.Round((size.X - PanelWidth) * 0.5f), Mathf.Round((size.Y - PanelHeight) * 0.5f));
    }

    private bool HandleKey(InputEventKey key)
    {
        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (!key.Pressed)
        {
            if (!_open)
            {
                return false;
            }

            if (!SecretInputTokens.IsLetter(TokenForLetterKey(code)) && TryMapKey(code, out SecretInputToken releaseToken))
            {
                ReleaseToken(releaseToken);
            }

            return true;
        }

        if (key.Echo)
        {
            return _open;
        }

        if (code == Key.F9)
        {
            // Открытие не отбирает клавишу у чата/диалога/паузы; закрытие разрешено всегда.
            if (!SecretCodeOverlayInput.AllowsToggle(_open, InputBlocked))
            {
                return false;
            }

            Toggle();
            return true;
        }

        if (!_open)
        {
            return false;
        }

        if (code == Key.Escape)
        {
            if (_gridFocused)
            {
                _gridFocused = false;
            }
            else
            {
                Close();
            }

            return true;
        }

        if (code == Key.F5)
        {
            ToggleGridFocus();
            return true;
        }

        if (_gridFocused)
        {
            HandleGridKey(code);
            return true;
        }

        if (TryMapKey(code, out SecretInputToken token))
        {
            PressToken(token);
        }

        return true;
    }

    private void HandleGridKey(Key code)
    {
        switch (code)
        {
            case Key.Up:
                MoveGridCursor(0, -1);
                break;
            case Key.Down:
                MoveGridCursor(0, 1);
                break;
            case Key.Left:
                MoveGridCursor(-1, 0);
                break;
            case Key.Right:
                MoveGridCursor(1, 0);
                break;
            case Key.Enter:
            case Key.Space:
                TypeGridLetter();
                break;
            case Key.Backspace:
                _gridFocused = false;
                break;
            default:
                SecretInputToken letter = TokenForLetterKey(code);
                if (letter != SecretInputToken.None)
                {
                    PressToken(letter);
                }

                break;
        }
    }

    private bool HandleJoyButton(InputEventJoypadButton joy)
    {
        if (!_open)
        {
            return false;
        }

        if (joy.ButtonIndex == JoyButton.RightStick && joy.Pressed)
        {
            ToggleGridFocus();
            return true;
        }

        if (_gridFocused)
        {
            if (joy.Pressed)
            {
                switch (joy.ButtonIndex)
                {
                    case JoyButton.DpadUp:
                        MoveGridCursor(0, -1);
                        break;
                    case JoyButton.DpadDown:
                        MoveGridCursor(0, 1);
                        break;
                    case JoyButton.DpadLeft:
                        MoveGridCursor(-1, 0);
                        break;
                    case JoyButton.DpadRight:
                        MoveGridCursor(1, 0);
                        break;
                    case JoyButton.A:
                        TypeGridLetter();
                        break;
                    case JoyButton.B:
                        _gridFocused = false;
                        break;
                }
            }

            return true;
        }

        if (TryMapJoyButton(joy.ButtonIndex, out SecretInputToken token))
        {
            if (joy.Pressed)
            {
                PressToken(token);
            }
            else
            {
                ReleaseToken(token);
            }
        }

        return true;
    }

    private bool HandleJoyMotion(InputEventJoypadMotion motion)
    {
        if (!_open)
        {
            return false;
        }

        if (_gridFocused)
        {
            return false;
        }

        if (motion.Axis == JoyAxis.LeftX)
        {
            UpdateStickAxis(motion.AxisValue, ref _stickLeft, ref _stickRight, SecretInputToken.Left, SecretInputToken.Right);
            return true;
        }

        if (motion.Axis == JoyAxis.LeftY)
        {
            UpdateStickAxis(motion.AxisValue, ref _stickUp, ref _stickDown, SecretInputToken.Up, SecretInputToken.Down);
            return true;
        }

        return false;
    }

    private void UpdateStickAxis(
        float value,
        ref bool negativeActive,
        ref bool positiveActive,
        SecretInputToken negativeToken,
        SecretInputToken positiveToken)
    {
        if (value <= -StickPressThreshold)
        {
            if (!negativeActive)
            {
                negativeActive = true;
                PressToken(negativeToken);
            }
        }
        else if (negativeActive && value > -StickReleaseThreshold)
        {
            negativeActive = false;
            ReleaseToken(negativeToken);
        }

        if (value >= StickPressThreshold)
        {
            if (!positiveActive)
            {
                positiveActive = true;
                PressToken(positiveToken);
            }
        }
        else if (positiveActive && value < StickReleaseThreshold)
        {
            positiveActive = false;
            ReleaseToken(positiveToken);
        }
    }

    private bool HandleMouseButton(InputEventMouseButton mouse)
    {
        if (!_open || mouse.ButtonIndex != MouseButton.Left)
        {
            return false;
        }

        Vector2 local = mouse.Position - PanelOrigin();
        if (mouse.Pressed)
        {
            if (CloseButtonRect.HasPoint(local))
            {
                Close();
                return true;
            }

            if (GridToggleRect.HasPoint(local))
            {
                ToggleGridFocus();
                return true;
            }

            for (int index = 0; index < 26; index++)
            {
                if (LetterCellRect(index).HasPoint(local))
                {
                    _gridFocused = true;
                    _gridCursor = index;
                    PressToken(SecretInputTokens.ForLetter((char)('A' + index)));
                    return true;
                }
            }

            if (TryHitPadButton(local, out SecretInputToken token))
            {
                if (_mouseHeldToken != SecretInputToken.None && _mouseHeldToken != token)
                {
                    ReleaseToken(_mouseHeldToken);
                }

                _mouseHeldToken = token;
                PressToken(token);
            }

            return true;
        }

        if (_mouseHeldToken != SecretInputToken.None)
        {
            SecretInputToken token = _mouseHeldToken;
            _mouseHeldToken = SecretInputToken.None;
            ReleaseToken(token);
        }

        return true;
    }

    private void PressToken(SecretInputToken token)
    {
        SecretCodeRedemption? redemption = _controller.Press(token, _gameSeconds, BuildContext());
        if (redemption is not null)
        {
            Apply(redemption);
        }
    }

    private void ReleaseToken(SecretInputToken token) => _controller.Release(token, _gameSeconds);

    private void Apply(SecretCodeRedemption redemption)
    {
        string title = _controller.Catalog.Find(redemption.CodeId)?.Title ?? redemption.CodeId;
        if (redemption.Accepted && redemption.Effect is not null)
        {
            _toastTitle = (redemption.FirstDiscovery ? "★ НОВЫЙ КОД: " : "КОД СРАБОТАЛ: ") + title;
            _toastBody = SecretCodeFormatter.FormatEffectLine(redemption.Effect);
        }
        else
        {
            _toastTitle = "ОТКЛОНЕНО: " + title;
            _toastBody = SecretCodeEligibility.DenialTitle(redemption.Reason);
        }

        _toastUntil = _gameSeconds + ToastSeconds;
        RedemptionResolved?.Invoke(redemption);
    }

    private void ToggleGridFocus()
    {
        _gridFocused = !_gridFocused;
        if (_gridFocused)
        {
            _gridCursor = Math.Clamp(_gridCursor, 0, 25);
        }
    }

    private void MoveGridCursor(int dx, int dy)
    {
        int next = _gridCursor + dx + (dy * GridColumns);
        if (next >= 0 && next < 26)
        {
            _gridCursor = next;
        }
    }

    private void TypeGridLetter()
    {
        int index = Math.Clamp(_gridCursor, 0, 25);
        PressToken(SecretInputTokens.ForLetter((char)('A' + index)));
    }

    private static Rect2 LetterCellRect(int index)
    {
        int column = index % GridColumns;
        int row = index / GridColumns;
        return new Rect2(GridX + (column * GridCellWidth), GridY + (row * GridCellHeight), GridCellWidth - 1f, GridCellHeight - 1f);
    }

    private static bool TryHitPadButton(Vector2 local, out SecretInputToken token)
    {
        token = SecretInputToken.None;
        if (PadSelectRect.HasPoint(local))
        {
            token = SecretInputToken.Select;
            return true;
        }

        if (PadStartRect.HasPoint(local))
        {
            token = SecretInputToken.Start;
            return true;
        }

        if (PadLeftShoulderRect.HasPoint(local))
        {
            token = SecretInputToken.ShoulderLeft;
            return true;
        }

        if (PadRightShoulderRect.HasPoint(local))
        {
            token = SecretInputToken.ShoulderRight;
            return true;
        }

        if (PadConfirmRect.HasPoint(local))
        {
            token = SecretInputToken.Confirm;
            return true;
        }

        if (PadCancelRect.HasPoint(local))
        {
            token = SecretInputToken.Cancel;
            return true;
        }

        if (PadActionXRect.HasPoint(local))
        {
            token = SecretInputToken.ActionX;
            return true;
        }

        if (PadActionYRect.HasPoint(local))
        {
            token = SecretInputToken.ActionY;
            return true;
        }

        if (PadUpRect.HasPoint(local))
        {
            token = SecretInputToken.Up;
            return true;
        }

        if (PadLeftRect.HasPoint(local))
        {
            token = SecretInputToken.Left;
            return true;
        }

        if (PadDownRect.HasPoint(local))
        {
            token = SecretInputToken.Down;
            return true;
        }

        if (PadRightRect.HasPoint(local))
        {
            token = SecretInputToken.Right;
            return true;
        }

        return false;
    }

    private static SecretInputToken TokenForLetterKey(Key code)
    {
        int value = (int)code;
        int first = (int)Key.A;
        int last = (int)Key.Z;
        return value >= first && value <= last
            ? SecretInputTokens.ForLetter((char)('A' + (value - first)))
            : SecretInputToken.None;
    }

    private static bool TryMapKey(Key code, out SecretInputToken token)
    {
        SecretInputToken letter = TokenForLetterKey(code);
        if (letter != SecretInputToken.None)
        {
            token = letter;
            return true;
        }

        switch (code)
        {
            case Key.Up:
                token = SecretInputToken.Up;
                return true;
            case Key.Down:
                token = SecretInputToken.Down;
                return true;
            case Key.Left:
                token = SecretInputToken.Left;
                return true;
            case Key.Right:
                token = SecretInputToken.Right;
                return true;
            case Key.Enter:
            case Key.Space:
                token = SecretInputToken.Confirm;
                return true;
            case Key.Backspace:
                token = SecretInputToken.Cancel;
                return true;
            case Key.F1:
                token = SecretInputToken.Select;
                return true;
            case Key.F2:
            case Key.Tab:
                token = SecretInputToken.Start;
                return true;
            case Key.F3:
                token = SecretInputToken.ActionX;
                return true;
            case Key.F4:
                token = SecretInputToken.ActionY;
                return true;
            case Key.Pageup:
                token = SecretInputToken.ShoulderLeft;
                return true;
            case Key.Pagedown:
                token = SecretInputToken.ShoulderRight;
                return true;
            default:
                token = SecretInputToken.None;
                return false;
        }
    }

    private static bool TryMapJoyButton(JoyButton button, out SecretInputToken token)
    {
        switch (button)
        {
            case JoyButton.DpadUp:
                token = SecretInputToken.Up;
                return true;
            case JoyButton.DpadDown:
                token = SecretInputToken.Down;
                return true;
            case JoyButton.DpadLeft:
                token = SecretInputToken.Left;
                return true;
            case JoyButton.DpadRight:
                token = SecretInputToken.Right;
                return true;
            case JoyButton.A:
                token = SecretInputToken.Confirm;
                return true;
            case JoyButton.B:
                token = SecretInputToken.Cancel;
                return true;
            case JoyButton.X:
                token = SecretInputToken.ActionX;
                return true;
            case JoyButton.Y:
                token = SecretInputToken.ActionY;
                return true;
            case JoyButton.Start:
                token = SecretInputToken.Start;
                return true;
            case JoyButton.Back:
                token = SecretInputToken.Select;
                return true;
            case JoyButton.LeftShoulder:
                token = SecretInputToken.ShoulderLeft;
                return true;
            case JoyButton.RightShoulder:
                token = SecretInputToken.ShoulderRight;
                return true;
            default:
                token = SecretInputToken.None;
                return false;
        }
    }

    private void DrawHeader(Font font, Vector2 origin)
    {
        Vector2 at = origin + new Vector2(16f, 27f);
        DrawString(font, at, "СЕКРЕТНЫЕ КОДЫ", HorizontalAlignment.Left, -1f, 16, ThemeAccent);
        DrawString(
            font,
            origin + new Vector2(16f, 43f),
            "Буфер ввода, подсказки, найденные коды и контракты эффектов · PS1 640×480",
            HorizontalAlignment.Left,
            -1f,
            8,
            TextDim);

        var close = new Rect2(origin.X + CloseButtonRect.Position.X, origin.Y + CloseButtonRect.Position.Y, CloseButtonRect.Size.X, CloseButtonRect.Size.Y);
        DrawRect(close, InnerBg);
        DrawRect(close, DimBorder, false, 1f);
        DrawString(
            font,
            origin + new Vector2(CloseButtonRect.Position.X, CloseButtonRect.Position.Y + 13f),
            "ЗАКРЫТЬ",
            HorizontalAlignment.Center,
            CloseButtonRect.Size.X,
            8,
            TextMain);

        DrawLine(origin + new Vector2(12f, 49f), origin + new Vector2(PanelWidth - 12f, 49f), DimBorder, 1f);
    }

    private void DrawHintList(Font font, Vector2 origin)
    {
        SecretCodesState state = _controller.State;
        int found = state.DiscoveredCount;
        int total = _controller.Catalog.Count;
        DrawString(
            font,
            origin + new Vector2(16f, 64f),
            "ПОДСКАЗКИ И НАЙДЕННОЕ (" + found.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/"
                + total.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")",
            HorizontalAlignment.Left,
            -1f,
            10,
            Cyan);

        int rows = Math.Min(total, MaxHintRows);
        for (int i = 0; i < rows; i++)
        {
            SecretCodeDefinition definition = _controller.Catalog.All[i];
            bool discovered = state.IsDiscovered(definition.Id, _controller.Catalog);
            string line1;
            string line2;
            Color color1;
            Color color2;
            if (discovered)
            {
                line1 = "✓ " + definition.Title + " · " + SecretCodeFormatter.FormatInput(definition);
                line2 = definition.Effect.Summary;
                color1 = Green;
                color2 = TextDim;
            }
            else if (found >= SecretCodeCatalog.HintRevealThreshold)
            {
                line1 = "? " + definition.Hint;
                line2 = "не найден · " + KindTitle(definition.Kind);
                color1 = TextMain;
                color2 = TextDim;
            }
            else
            {
                line1 = SecretCodeFormatter.HiddenHint;
                line2 = "не найден · " + KindTitle(definition.Kind);
                color1 = TextDim;
                color2 = TextDim;
            }

            float rowY = 72f + (i * 35f);
            var row = new Rect2(origin.X + 12f, origin.Y + rowY, 356f, 33f);
            if (discovered)
            {
                DrawRect(row, Highlight);
                DrawRect(row, Border, false, 1f);
            }
            else
            {
                DrawRect(row, DimBorder, false, 1f);
            }

            DrawString(
                font,
                origin + new Vector2(18f, rowY + 13f),
                Fit(line1, 60),
                HorizontalAlignment.Left,
                -1f,
                9,
                color1);
            DrawString(
                font,
                origin + new Vector2(18f, rowY + 26f),
                Fit(line2, 68),
                HorizontalAlignment.Left,
                -1f,
                8,
                color2);
        }
    }

    private void DrawRightColumn(Font font, Vector2 origin)
    {
        SecretCodesState state = _controller.State;
        SecretCodeDetector detector = _controller.Detector;

        DrawBox(origin, 376f, 56f, 252f, 62f);
        DrawString(font, origin + new Vector2(384f, 69f), "БУФЕР ВВОДА", HorizontalAlignment.Left, -1f, 9, Cyan);
        string bufferText = SecretCodeFormatter.FormatBuffer(detector.BufferSnapshot());
        DrawString(font, origin + new Vector2(384f, 88f), Fit(bufferText, 30), HorizontalAlignment.Left, -1f, 12, Green);
        string heldText = FormatHeld(detector.HeldTokensSnapshot());
        DrawString(font, origin + new Vector2(384f, 106f), Fit("Зажато: " + heldText, 44), HorizontalAlignment.Left, -1f, 8, TextDim);

        DrawBox(origin, 376f, 124f, 252f, 66f);
        int total = _controller.Catalog.Count;
        DrawString(
            font,
            origin + new Vector2(384f, 138f),
            "Открыто: " + state.DiscoveredCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + " / "
                + total.ToString(System.Globalization.CultureInfo.InvariantCulture),
            HorizontalAlignment.Left,
            -1f,
            10,
            Green);
        DrawString(
            font,
            origin + new Vector2(384f, 152f),
            state.AchievementsDisabled ? "Достижения: флаг «без достижений»" : "Достижения: чисто",
            HorizontalAlignment.Left,
            -1f,
            8,
            state.AchievementsDisabled ? Yellow : TextDim);
        DrawString(
            font,
            origin + new Vector2(384f, 165f),
            Fit("Переключатели: " + FormatList(state.ActiveToggles), 44),
            HorizontalAlignment.Left,
            -1f,
            8,
            TextDim);
        DrawString(
            font,
            origin + new Vector2(384f, 178f),
            Fit("Эффекты: " + state.UnlockedEffects.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " · Ввод: " + (SinglePlayer ? "одиночная игра" : "мультиплеер запрещён"), 46),
            HorizontalAlignment.Left,
            -1f,
            8,
            SinglePlayer ? TextDim : Yellow);

        DrawBox(origin, 376f, 196f, 252f, 92f);
        bool toastActive = _toastTitle.Length > 0;
        DrawString(
            font,
            origin + new Vector2(384f, 209f),
            toastActive ? "СООБЩЕНИЕ" : "ПОСЛЕДНИЕ ПОПЫТКИ",
            HorizontalAlignment.Left,
            -1f,
            9,
            Cyan);
        if (toastActive)
        {
            DrawString(font, origin + new Vector2(384f, 228f), Fit(_toastTitle, 38), HorizontalAlignment.Left, -1f, 10, Yellow);
            SplitTwoLines(_toastBody, 48, out string body1, out string body2);
            DrawString(font, origin + new Vector2(384f, 246f), body1, HorizontalAlignment.Left, -1f, 8, TextMain);
            if (body2.Length > 0)
            {
                DrawString(font, origin + new Vector2(384f, 260f), body2, HorizontalAlignment.Left, -1f, 8, TextDim);
            }
        }
        else
        {
            IReadOnlyList<SecretCodeAuditEntry> entries = state.Audit.Snapshot();
            int start = Math.Max(0, entries.Count - 3);
            int line = 0;
            for (int i = start; i < entries.Count && line < 3; i++, line++)
            {
                SecretCodeAuditEntry entry = entries[i];
                string status = entry.Allowed ? "OK" : "ОТКАЗ:" + entry.Reason;
                string text = "#" + entry.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture) + " "
                    + entry.CodeId + " " + status + " @ " + SecretCodesJson.FormatSeconds(entry.GameSecond);
                DrawString(
                    font,
                    origin + new Vector2(384f, 226f + (line * 15f)),
                    Fit(text, 44),
                    HorizontalAlignment.Left,
                    -1f,
                    8,
                    entry.Allowed ? Green : Yellow);
            }

            if (entries.Count == 0)
            {
                DrawString(font, origin + new Vector2(384f, 226f), "Пока пусто — введите код.", HorizontalAlignment.Left, -1f, 8, TextDim);
            }
        }

        DrawPad(font, origin);
    }

    private void DrawPad(Font font, Vector2 origin)
    {
        DrawBox(origin, 376f, 294f, 252f, 144f);
        DrawString(font, origin + new Vector2(384f, 307f), "ЭКРАННЫЕ КНОПКИ · МЫШЬ / ГЕЙМПАД", HorizontalAlignment.Left, -1f, 8, TextDim);

        IReadOnlyList<SecretInputToken> held = _controller.Detector.HeldTokensSnapshot();
        DrawPadButton(font, origin, PadSelectRect, "SELECT", Contains(held, SecretInputToken.Select));
        DrawPadButton(font, origin, PadStartRect, "START", Contains(held, SecretInputToken.Start));
        DrawPadButton(font, origin, PadLeftShoulderRect, "L", Contains(held, SecretInputToken.ShoulderLeft));
        DrawPadButton(font, origin, PadRightShoulderRect, "R", Contains(held, SecretInputToken.ShoulderRight));

        var gridToggle = new Rect2(origin.X + GridToggleRect.Position.X, origin.Y + GridToggleRect.Position.Y, GridToggleRect.Size.X, GridToggleRect.Size.Y);
        DrawRect(gridToggle, _gridFocused ? Highlight : InnerBg);
        DrawRect(gridToggle, _gridFocused ? Yellow : DimBorder, false, 1f);
        DrawString(
            font,
            origin + new Vector2(GridToggleRect.Position.X, GridToggleRect.Position.Y + 13f),
            _gridFocused ? "ABC: ВКЛ" : "ABC",
            HorizontalAlignment.Center,
            GridToggleRect.Size.X,
            8,
            _gridFocused ? Yellow : TextMain);

        DrawPadButton(font, origin, PadConfirmRect, "A", Contains(held, SecretInputToken.Confirm));
        DrawPadButton(font, origin, PadCancelRect, "B", Contains(held, SecretInputToken.Cancel));
        DrawPadButton(font, origin, PadActionXRect, "X", Contains(held, SecretInputToken.ActionX));
        DrawPadButton(font, origin, PadActionYRect, "Y", Contains(held, SecretInputToken.ActionY));

        DrawPadButton(font, origin, PadUpRect, "↑", Contains(held, SecretInputToken.Up));
        DrawPadButton(font, origin, PadLeftRect, "←", Contains(held, SecretInputToken.Left));
        DrawPadButton(font, origin, PadDownRect, "↓", Contains(held, SecretInputToken.Down));
        DrawPadButton(font, origin, PadRightRect, "→", Contains(held, SecretInputToken.Right));

        for (int index = 0; index < 26; index++)
        {
            Rect2 rect = LetterCellRect(index);
            var cell = new Rect2(origin.X + rect.Position.X, origin.Y + rect.Position.Y, rect.Size.X, rect.Size.Y);
            bool selected = _gridFocused && index == _gridCursor;
            DrawRect(cell, selected ? Highlight : InnerBg);
            DrawRect(cell, selected ? Yellow : DimBorder, false, 1f);
            char letter = (char)('A' + index);
            DrawString(
                font,
                origin + new Vector2(rect.Position.X, rect.Position.Y + 12f),
                letter.ToString(),
                HorizontalAlignment.Center,
                rect.Size.X,
                8,
                selected ? Yellow : TextMain);
        }
    }

    private void DrawPadButton(Font font, Vector2 origin, Rect2 rect, string label, bool active)
    {
        var box = new Rect2(origin.X + rect.Position.X, origin.Y + rect.Position.Y, rect.Size.X, rect.Size.Y);
        DrawRect(box, active ? Highlight : InnerBg);
        DrawRect(box, active ? Border : DimBorder, false, 1f);
        DrawString(
            font,
            origin + new Vector2(rect.Position.X, rect.Position.Y + 13f),
            label,
            HorizontalAlignment.Center,
            rect.Size.X,
            8,
            active ? Green : TextMain);
    }

    private void DrawBox(Vector2 origin, float x, float y, float width, float height)
    {
        var box = new Rect2(origin.X + x, origin.Y + y, width, height);
        DrawRect(box, InnerBg);
        DrawRect(box, DimBorder, false, 1f);
    }

    private void DrawFooter(Font font, Vector2 origin)
    {
        DrawLine(origin + new Vector2(12f, 443f), origin + new Vector2(PanelWidth - 12f, 443f), DimBorder, 1f);
        DrawString(
            font,
            origin + new Vector2(16f, 455f),
            Fit("Клавиатура: стрелки · Enter A · Backspace B · F1 SELECT · F2 START · F3 X · F4 Y · PgUp/PgDn L/R · буквы A–Z — слова", 110),
            HorizontalAlignment.Left,
            -1f,
            8,
            Cyan);
        DrawString(
            font,
            origin + new Vector2(16f, 468f),
            Fit("Геймпад: D-pad/стик · A/B/X/Y · Start/Back · LB/RB · R3 — сетка букв · мышь: экранные кнопки · F5 — сетка · F9 — открыть/закрыть · Esc — закрыть", 124),
            HorizontalAlignment.Left,
            -1f,
            8,
            TextDim);
    }

    private static string FormatHeld(IReadOnlyList<SecretInputToken> held)
    {
        if (held.Count == 0)
        {
            return "—";
        }

        var parts = new string[held.Count];
        for (int i = 0; i < held.Count; i++)
        {
            parts[i] = SecretInputTokens.Describe(held[i]);
        }

        return string.Join(" ", parts);
    }

    private static string FormatList(IReadOnlyList<string> values)
    {
        if (values is null || values.Count == 0)
        {
            return "нет";
        }

        return string.Join(", ", values);
    }

    private static bool Contains(IReadOnlyList<SecretInputToken> tokens, SecretInputToken token)
    {
        for (int i = 0; i < tokens.Count; i++)
        {
            if (tokens[i] == token)
            {
                return true;
            }
        }

        return false;
    }

    private static string KindTitle(SecretCodeKind kind) => kind switch
    {
        SecretCodeKind.Sequence => "последовательность",
        SecretCodeKind.TypedWord => "слово",
        SecretCodeKind.Hold => "удержание",
        SecretCodeKind.Combo => "комбинация",
        _ => "код",
    };

    private static string Fit(string? text, int maxChars)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (text.Length <= maxChars)
        {
            return text;
        }

        return text[..Math.Max(0, maxChars - 1)] + "…";
    }

    private static void SplitTwoLines(string? text, int width, out string first, out string second)
    {
        if (string.IsNullOrEmpty(text))
        {
            first = string.Empty;
            second = string.Empty;
            return;
        }

        if (text.Length <= width)
        {
            first = text;
            second = string.Empty;
            return;
        }

        first = text[..width];
        second = Fit(text[width..], width);
    }
}
