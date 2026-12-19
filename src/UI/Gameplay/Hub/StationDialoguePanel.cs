using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Модальная панель диалога с NPC станции в PS1-стиле (логическое разрешение 640×480):
/// затемнение фона, рамка с процедурным пиксельным портретом 16×16, имя/должность/«штука»,
/// печатающийся текст, ветвящиеся выборы (1–4) и строка статуса.
/// </summary>
/// <remarks>
/// <para>
/// Панель полностью самостоятельна: рисует себя в <see cref="_Draw"/> через <see cref="ThemeDB.FallbackFont"/>,
/// не использует внешние текстуры/шрифты и не зависит от полётных панелей или <c>GameClient</c>.
/// Пока панель открыта, она перехватывает весь ввод (<see cref="_Input"/>) и помечает его обработанным,
/// поэтому хаб под ней не получает нажатий; интегратору достаточно выставить <c>hub.SetInputBlocked(true)</c>
/// на время <see cref="IsOpen"/> (см. <see cref="Closed"/>).
/// </para>
/// <para>
/// Управление: <c>W/S</c> или <c>↑/↓</c> — выбор; <c>Enter/Space/E</c> — докрутить текст / подтвердить выбор;
/// <c>1–4</c> — сразу выбрать пункт; <c>Esc</c>/ПКМ — закрыть; мышь — наведение и клик по строке выбора
/// (первый клик докручивает текст); тач — тап вместо клика, долгий тап — назад. <c>Closed</c> вызывается ровно один раз при закрытии (включая
/// выбор с действием <see cref="StationNpcAction.Close"/> и выбор без следующего узла).
/// </para>
/// </remarks>
public partial class StationDialoguePanel : Control, IUiHandTarget
{
    // Геометрия панели живёт в чистом ядре (DialoguePanelLayout): те же константы проверяются
    // unit-тестами на безопасные зоны 640×480 без запуска движка.
    private const float PanelX = DialoguePanelLayout.PanelX;
    private const float PanelY = DialoguePanelLayout.PanelY;
    private const float PanelW = DialoguePanelLayout.PanelWidth;
    private const float PanelH = DialoguePanelLayout.PanelHeight;
    private const float PortraitInsetX = 12f;
    private const float PortraitInsetY = 8f;
    private const float PortraitFrameSize = 68f;
    private const float PortraitPixelSize = 4f;
    private const int PortraitGrid = 16;
    private const float HeaderTextX = DialoguePanelLayout.HeaderInsetX;
    private const float HeaderBaselineY = 24f;
    private const float RoleBaselineY = 41f;
    private const float ShtukaBaselineY = 56f;
    private const float DividerY = 78f;
    // DrawMultilineString трактует Y как базовую линию первой строки: 98 даёт зазор под разделителем.
    private const float TextTopY = 98f;
    private const float TextInsetX = DialoguePanelLayout.BodyInsetX;
    private const float FooterBaselineInset = 8f;
    private const int NameFontSize = 15;
    private const int RoleFontSize = 11;
    private const int ShtukaFontSize = 10;
    private const int StatusFontSize = 10;
    private const int TextFontSize = 12;
    private const int ChoiceFontSize = 11;
    private const int FooterFontSize = 9;
    private const int MaxTextLines = DialoguePanelLayout.BodyMaxLines;
    private const int MaxVisibleChoices = 4;
    private const double RevealCharsPerSecond = 75.0;
    private const float BlipEveryChars = 3f;
    private const string FooterHints = "W/S или ↑/↓ — выбор · Enter/Space/E — далее · 1–4 — пункт · Esc — закрыть";

    private static readonly Color PixelDark = new(0.035f, 0.045f, 0.07f, 1f);
    private static readonly Color PixelBeard = new(0.86f, 0.87f, 0.9f, 1f);

    private readonly Rect2[] _choiceRects = new Rect2[MaxVisibleChoices];
    private bool _isOpen;
    private StationNpc? _npc;
    private StationDialogueNode? _node;
    private string _fullText = string.Empty;
    private string _fittedText = string.Empty;
    private float _revealChars;
    private float _lastBlipReveal;
    private int _selected;
    private int _choiceCount;
    private string _statusLine = string.Empty;
    private Action? _onClosed;
    private ulong _openedFrame;
    private readonly PointerGestureTracker _touch = new();
    private int _generation;

    /// <summary>Диалог закрыт (любым способом: Esc, выбор «Уйти», выбор без следующего узла).</summary>
    public event Action? Closed;

    /// <summary>Выбран вариант ответа; аргумент — стабильный <see cref="StationDialogueChoice.Id"/>.</summary>
    public event Action<string>? ChoiceSelected;

    /// <summary>Выбран вариант с смысловым действием (дублирует <see cref="ChoiceSelected"/> для интегратора).</summary>
    public event Action<string, StationNpcAction>? ChoiceActivated;

    /// <summary>
    /// Тик печати текста (примерно каждые 3 символа, ~40 мс): интегратор играет короткий
    /// процедурный «голосовой» блип под вид текущего NPC (см. <c>AudioDirector.PlayVoiceBlip</c>).
    /// </summary>
    public event Action? TextBlip;

    /// <summary>Открыта ли панель в данный момент.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущий NPC или <see langword="null"/>, если панель закрыта.</summary>
    public StationNpc? CurrentNpc => _npc;

    /// <summary>Текущий узел диалога или <see langword="null"/>, если панель закрыта.</summary>
    public StationDialogueNode? CurrentNode => _node;

    /// <summary>id текущего узла или пустая строка, если панель закрыта.</summary>
    public string CurrentNodeId => _node?.Id ?? string.Empty;

    /// <summary>Индекс выбранного варианта ответа (0..3).</summary>
    public int SelectedChoice => _selected;

    /// <summary>Докручен ли текст текущего узла (true — можно подтверждать выбор).</summary>
    public bool IsTextFullyRevealed => _revealChars >= _fittedText.Length;

    /// <summary>
    /// Необязательная строка статуса в правом верхнем углу рамки (например,
    /// «Кредиты: 1000 · Топливо: 49.5 / 50.0»). Пустая строка скрывает её.
    /// </summary>
    public string StatusLine
    {
        get => _statusLine;
        set
        {
            _statusLine = value ?? string.Empty;
            if (_isOpen)
            {
                QueueRedraw();
            }
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>
    /// Открывает диалог с NPC с корневого узла. Повторный вызов заменяет текущий диалог без
    /// события <see cref="Closed"/>; <see langword="null"/> или NPC без узлов закрывают панель.
    /// </summary>
    /// <param name="npc">NPC из <see cref="StationNpcCatalog"/>.</param>
    /// <param name="onClosed">Необязательный колбэк, вызываемый после <see cref="Closed"/> при закрытии.</param>
    public void Open(StationNpc? npc, Action? onClosed = null)
    {
        StationDialogueNode? root = npc?.RootNode;
        if (npc is null || root is null)
        {
            Close();
            return;
        }

        _generation++;
        _npc = npc;
        _onClosed = onClosed;
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        Visible = true;
        EnterNode(root);
        QueueRedraw();
    }

    /// <summary>
    /// Закрывает диалог: скрывает панель, освобождает ссылки и вызывает <see cref="Closed"/> и колбэк
    /// <c>onClosed</c> (ровно один раз). Повторный вызов — безопасный no-op.
    /// </summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _generation++;
        _isOpen = false;
        Visible = false;
        _npc = null;
        _node = null;
        _fullText = string.Empty;
        _fittedText = string.Empty;
        _revealChars = 0f;
        _selected = 0;
        _choiceCount = 0;
        _touch.Reset();
        Action? callback = _onClosed;
        _onClosed = null;
        QueueRedraw();
        Closed?.Invoke();
        callback?.Invoke();
    }

    /// <summary>Выбирает вариант ответа по индексу (с зажимом по числу доступных пунктов).</summary>
    /// <param name="index">Индекс строки выбора (0..3).</param>
    public void SelectChoice(int index)
    {
        if (!_isOpen || !TryGetVisibleChoiceCount(out int count))
        {
            return;
        }

        int clamped = Math.Clamp(index, 0, count - 1);
        if (clamped != _selected)
        {
            _selected = clamped;
            QueueRedraw();
        }
    }

    /// <summary>Переводит выбор на следующий вариант (по кругу).</summary>
    public void SelectNext()
    {
        if (!_isOpen || !TryGetVisibleChoiceCount(out int count))
        {
            return;
        }

        _selected = (_selected + 1) % count;
        QueueRedraw();
    }

    /// <summary>Переводит выбор на предыдущий вариант (по кругу).</summary>
    public void SelectPrevious()
    {
        if (!_isOpen || !TryGetVisibleChoiceCount(out int count))
        {
            return;
        }

        _selected = (_selected - 1 + count) % count;
        QueueRedraw();
    }

    /// <summary>
    /// Докрутить печатающийся текст; если текст уже докручен — подтвердить выбранный вариант.
    /// Соответствует <c>Enter/Space/E</c> и клику мышью.
    /// </summary>
    public void Advance()
    {
        if (!_isOpen || _node is null || _npc is null)
        {
            return;
        }

        if (!IsTextFullyRevealed)
        {
            RevealAll();
            return;
        }

        ActivateSelected();
    }

    /// <summary>Докрутить текст узла немедленно (без подтверждения выбора).</summary>
    public void RevealAll()
    {
        if (!_isOpen)
        {
            return;
        }

        _revealChars = _fittedText.Length;
        QueueRedraw();
    }

    /// <summary>
    /// Обрабатывает клавишу, как если бы её нажал игрок (удобно для хоста и синтетических тестов).
    /// </summary>
    /// <param name="key">Клавиша Godot (поддерживаются W/S/↑/↓, Enter/KP Enter/Space/E, 1–4, Esc).</param>
    public void HandleKey(Key key)
    {
        if (!_isOpen)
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
                SelectPrevious();
                return;

            case Key.Down:
            case Key.S:
                SelectNext();
                return;

            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.E:
                Advance();
                return;

            case Key.Key1:
            case Key.Kp1:
                HandleChoiceIndex(0);
                return;

            case Key.Key2:
            case Key.Kp2:
                HandleChoiceIndex(1);
                return;

            case Key.Key3:
            case Key.Kp3:
                HandleChoiceIndex(2);
                return;

            case Key.Key4:
            case Key.Kp4:
                HandleChoiceIndex(3);
                return;
        }
    }

    /// <summary>
    /// Обрабатывает каноническое действие роутера (клавиатура и геймпад): навигация, подтверждение,
    /// цифровой выбор и закрытие.
    /// </summary>
    public void HandleAction(InputAction action)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (action)
        {
            case InputAction.UiBack:
            case InputAction.UiPause:
                Close();
                return;
            case InputAction.UiUp:
                SelectPrevious();
                return;
            case InputAction.UiDown:
                SelectNext();
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                Advance();
                return;
            case InputAction.DialogueChoice1:
                HandleChoiceIndex(0);
                return;
            case InputAction.DialogueChoice2:
                HandleChoiceIndex(1);
                return;
            case InputAction.DialogueChoice3:
                HandleChoiceIndex(2);
                return;
            case InputAction.DialogueChoice4:
                HandleChoiceIndex(3);
                return;
        }
    }

    private void HandleActions()
    {
        if (!_isOpen)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack))
        {
            Close();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            SelectNext();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            SelectPrevious();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            Advance();
            return;
        }

        if (Controls.PressedOnce(InputAction.DialogueChoice1))
        {
            HandleChoiceIndex(0);
        }
        else if (Controls.PressedOnce(InputAction.DialogueChoice2))
        {
            HandleChoiceIndex(1);
        }
        else if (Controls.PressedOnce(InputAction.DialogueChoice3))
        {
            HandleChoiceIndex(2);
        }
        else if (Controls.PressedOnce(InputAction.DialogueChoice4))
        {
            HandleChoiceIndex(3);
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

        HandleActions();
        if (!_isOpen)
        {
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            Close();
            return;
        }

        if (IsTextFullyRevealed)
        {
            return;
        }

        float step = (float)Math.Max(0.0, delta) * (float)RevealCharsPerSecond;
        _revealChars = MathF.Min(_fittedText.Length, _revealChars + step);
        if (_revealChars - _lastBlipReveal >= BlipEveryChars)
        {
            _lastBlipReveal = _revealChars;
            TextBlip?.Invoke();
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

        // Событие, которым открыли диалог (тот же кадр), не должно сразу докрутить текст или выбрать пункт.
        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { } value)
            {
                if (value.Kind == PointerGestureKind.Tap)
                {
                    HandleClick(new Vector2(value.X, value.Y));
                }
                else if (value.Kind == PointerGestureKind.LongPress)
                {
                    Close();
                }
            }

            ConsumeInput();
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (IsTextFullyRevealed && TryGetVisibleChoiceCount(out _))
            {
                int hovered = HitTestChoice(PointerGestureTracker.ToLocal(this, motion.Position));
                if (hovered >= 0 && hovered != _selected)
                {
                    _selected = hovered;
                    QueueRedraw();
                }
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleClick(PointerGestureTracker.ToLocal(this, button.Position));
                ConsumeInput();
            }
            else if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
                ConsumeInput();
            }

            return;
        }

        // Клавиатура и геймпад обрабатываются действиями роутера в _Process; здесь только гасим
        // события, чтобы они не проваливались в сцену/нижние слои.
        if (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _npc is null || _node is null)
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
            size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        float scale = Mathf.Min(size.X / HudLayoutZones.DesignWidth, size.Y / HudLayoutZones.DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        // Как и остальные панели хаба, рисуем в логической сетке 640×480: при другом размере
        // контрола панель центрируется и масштабируется целиком, а не уезжает в угол, оставляя
        // HUD хаба просвечивать справа/сверху.
        Vector2 offset = new(
            Mathf.Round((size.X - (HudLayoutZones.DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (HudLayoutZones.DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        DrawRect(
            new Rect2(0f, 0f, HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight),
            StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        Color accent = StationHubUiTheme.ToColor(_npc.AccentRgb);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, accent, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.42f),
            false,
            1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;
        float h = panel.Size.Y;

        // Портрет в акцентной рамке.
        var portraitFrame = new Rect2(x + PortraitInsetX, y + PortraitInsetY, PortraitFrameSize, PortraitFrameSize);
        DrawRect(portraitFrame, new Color(0.02f, 0.03f, 0.05f, 0.96f));
        DrawPortrait(portraitFrame.Position + new Vector2(2f, 2f), _npc.Portrait, accent);
        DrawRect(portraitFrame, accent, false, 2f);
        DrawRect(
            new Rect2(portraitFrame.Position + new Vector2(2f, 2f), portraitFrame.Size - new Vector2(4f, 4f)),
            StationHubUiTheme.WithAlpha(accent, 0.35f),
            false,
            1f);

        // Имя, должность и «штука»: сначала резервируем колонку статуса (если он есть),
        // остаток получает левая колонка. Всё обрезается по границе слова, а не по символу.
        IReadOnlyList<string> statusLines = string.IsNullOrEmpty(_statusLine)
            ? Array.Empty<string>()
            : DialoguePanelLayout.StatusLines(
                _statusLine,
                text => Measure(font, text, StatusFontSize),
                w);
        bool hasStatus = statusLines.Count > 0;
        float headerWidth = DialoguePanelLayout.HeaderTextWidth(w, hasStatus);
        string name = HudTextLayout.FitWordsMeasured(
            _npc.DisplayName,
            text => Measure(font, text, NameFontSize),
            headerWidth);
        DrawString(
            font,
            new Vector2(x + HeaderTextX, y + HeaderBaselineY),
            name,
            HorizontalAlignment.Left,
            headerWidth,
            NameFontSize,
            accent.Lerp(StationHubUiTheme.TextMain, 0.25f));

        string roleLine = $"{_npc.RoleTitle} · {_npc.SpeciesLabel}";
        DrawString(
            font,
            new Vector2(x + HeaderTextX, y + RoleBaselineY),
            HudTextLayout.FitWordsMeasured(
                roleLine,
                text => Measure(font, text, RoleFontSize),
                headerWidth),
            HorizontalAlignment.Left,
            headerWidth,
            RoleFontSize,
            StationHubUiTheme.Cyan);

        DrawString(
            font,
            new Vector2(x + HeaderTextX, y + ShtukaBaselineY),
            HudTextLayout.FitWordsMeasured(
                _npc.Shtuka,
                text => Measure(font, text, ShtukaFontSize),
                headerWidth),
            HorizontalAlignment.Left,
            headerWidth,
            ShtukaFontSize,
            StationHubUiTheme.TextDim);

        if (hasStatus)
        {
            float statusWidth = DialoguePanelLayout.StatusWidth(w);
            float statusRight = x + w - DialoguePanelLayout.HeaderInsetRight;
            float statusLeft = statusRight - statusWidth;
            for (int i = 0; i < statusLines.Count; i++)
            {
                DrawString(
                    font,
                    new Vector2(
                        statusLeft,
                        y + DialoguePanelLayout.StatusFirstBaselineY
                            + (i * DialoguePanelLayout.StatusLineHeight)),
                    statusLines[i],
                    HorizontalAlignment.Right,
                    statusWidth,
                    StatusFontSize,
                    StationHubUiTheme.Cyan);
            }
        }

        DrawLine(
            new Vector2(x + 10f, y + DividerY),
            new Vector2(x + w - 10f, y + DividerY),
            StationHubUiTheme.DimBorder,
            1f);

        // Печатающийся текст.
        string full = _fittedText;
        int visibleChars = Math.Clamp((int)_revealChars, 0, full.Length);
        string revealed = visibleChars > 0 ? full[..visibleChars] : string.Empty;
        float textWidth = DialoguePanelLayout.BodyTextWidth;
        DrawMultilineString(
            font,
            new Vector2(x + TextInsetX, y + TextTopY),
            revealed,
            HorizontalAlignment.Left,
            textWidth,
            TextFontSize,
            MaxTextLines,
            StationHubUiTheme.TextMain);

        // Строки выбора (снизу вверх от подвала).
        IReadOnlyList<StationDialogueChoice> choices = _node.Choices;
        int visibleCount = Math.Min(choices.Count, MaxVisibleChoices);
        _choiceCount = visibleCount;
        int selected = visibleCount > 0 ? Math.Clamp(_selected, 0, visibleCount - 1) : 0;
        for (int i = 0; i < visibleCount; i++)
        {
            StationDialogueChoice choice = choices[i];
            HudRect rowBox = DialoguePanelLayout.ChoiceRow(i, visibleCount);
            var row = new Rect2(rowBox.X, rowBox.Y, rowBox.Width, rowBox.Height);
            _choiceRects[i] = row;
            bool isSelected = i == selected;
            DrawRect(row, isSelected ? StationHubUiTheme.Highlight : StationHubUiTheme.ChoiceBg);
            DrawRect(
                row,
                isSelected ? accent : StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, 0.7f),
                false,
                isSelected ? 1.5f : 1f);
            if (isSelected)
            {
                DrawRect(new Rect2(row.Position.X, row.Position.Y, 3f, row.Size.Y), accent);
            }

            string marker = isSelected ? "▸" : " ";
            string label = $"{marker} {i + 1}. {choice.Text}";
            Color actionColor = StationHubUiTheme.ActionColor(choice.Action);
            Color textColor = isSelected
                ? actionColor == StationHubUiTheme.TextDim ? StationHubUiTheme.TextMain : actionColor.Lerp(StationHubUiTheme.TextMain, 0.25f)
                : actionColor == StationHubUiTheme.TextDim ? StationHubUiTheme.TextDim : StationHubUiTheme.TextMain;
            DrawString(
                font,
                new Vector2(row.Position.X + 10f, row.Position.Y + 13f),
                HudTextLayout.FitWordsMeasured(
                    label,
                    text => Measure(font, text, ChoiceFontSize),
                    row.Size.X - DialoguePanelLayout.ChoiceTextInset),
                HorizontalAlignment.Left,
                row.Size.X - DialoguePanelLayout.ChoiceTextInset,
                ChoiceFontSize,
                textColor);
        }

        // Нижняя подсказка по управлению (зависит от последнего устройства).
        string footerHint = Controls.DialogueHint();
        float footerWidth = DialoguePanelLayout.FooterTextWidth;
        DrawString(
            font,
            new Vector2(x + DialoguePanelLayout.FooterInset, y + h - FooterBaselineInset),
            HudTextLayout.FitWordsMeasured(
                footerHint,
                text => Measure(font, text, FooterFontSize),
                footerWidth),
            HorizontalAlignment.Left,
            footerWidth,
            FooterFontSize,
            StationHubUiTheme.TextDim);
    }

    private void EnterNode(StationDialogueNode node)
    {
        _node = node;
        _fullText = string.Join("\n", node.Lines);
        Font? font = ThemeDB.FallbackFont;
        // Текст узла переносится по словам заранее: при печати по символам строки не «прыгают»,
        // а длинное описание обрывается многоточием по границе слова, не выходя за панель.
        IReadOnlyList<string> lines = font is null
            ? Array.Empty<string>()
            : DialoguePanelLayout.BodyLines(
                _fullText,
                text => Measure(font, text, TextFontSize));
        _fittedText = lines.Count == 0 ? _fullText : string.Join("\n", lines);
        _revealChars = 0f;
        _lastBlipReveal = 0f;
        _selected = 0;
        _choiceCount = Math.Min(node.Choices.Count, MaxVisibleChoices);
        QueueRedraw();
    }

    private void ActivateSelected()
    {
        if (_npc is null || _node is null)
        {
            Close();
            return;
        }

        IReadOnlyList<StationDialogueChoice> choices = _node.Choices;
        if (choices.Count == 0)
        {
            Close();
            return;
        }

        int index = Math.Clamp(_selected, 0, Math.Min(choices.Count, MaxVisibleChoices) - 1);
        StationDialogueChoice choice = choices[index];
        StationDialogueNode? next = choice.NextNodeId is null ? null : _npc.FindNode(choice.NextNodeId);
        int generation = _generation;

        ChoiceSelected?.Invoke(choice.Id);
        if (choice.Action != StationNpcAction.None)
        {
            ChoiceActivated?.Invoke(choice.Id, choice.Action);
        }

        // Обработчик мог закрыть панель или открыть другой диалог — тогда не трогаем состояние.
        if (!_isOpen || generation != _generation)
        {
            return;
        }

        if (next is not null)
        {
            EnterNode(next);
        }
        else
        {
            Close();
        }
    }

    private void HandleChoiceIndex(int index)
    {
        if (!_isOpen || !TryGetVisibleChoiceCount(out int count) || index < 0 || index >= count)
        {
            return;
        }

        _selected = index;
        if (!IsTextFullyRevealed)
        {
            RevealAll();
            QueueRedraw();
            return;
        }

        ActivateSelected();
    }

    private bool TryGetVisibleChoiceCount(out int count)
    {
        count = _node is null ? 0 : Math.Min(_node.Choices.Count, MaxVisibleChoices);
        return count > 0;
    }

    private int HitTestChoice(Vector2 localPosition)
    {
        // Панель рисуется в логической сетке 640×480 (см. _Draw); клики приходят в координатах
        // контрола, поэтому перед проверкой переводим их обратно в пространство дизайна.
        Vector2 point = ToDesignSpace(localPosition);
        for (int i = 0; i < _choiceCount && i < MaxVisibleChoices; i++)
        {
            if (_choiceRects[i].HasPoint(point))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Измеряет ширину строки шрифтом панели (для чистого переноса по словам).</summary>
    private static float Measure(Font font, string text, int fontSize)
        => string.IsNullOrEmpty(text)
            ? 0f
            : font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;

    /// <summary>Переводит координаты контрола в логическую сетку 640×480.</summary>
    private Vector2 ToDesignSpace(Vector2 localPosition)
    {
        GetDesignTransform(out Vector2 offset, out float scale);
        return (localPosition - offset) / scale;
    }

    /// <summary>Смещение и масштаб логической сетки 640×480 внутри фактического размера контрола.</summary>
    private void GetDesignTransform(out Vector2 offset, out float scale)
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        scale = Mathf.Min(size.X / HudLayoutZones.DesignWidth, size.Y / HudLayoutZones.DesignHeight);
        if (scale <= 0.0001f)
        {
            scale = 1f;
        }

        offset = new Vector2(
            Mathf.Round((size.X - (HudLayoutZones.DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (HudLayoutZones.DesignHeight * scale)) * 0.5f));
    }

    private void HandleClick(Vector2 position)
    {
        if (_node is null)
        {
            return;
        }

        if (!IsTextFullyRevealed)
        {
            RevealAll();
            return;
        }

        int hit = HitTestChoice(position);
        if (hit >= 0)
        {
            _selected = hit;
            ActivateSelected();
        }
        else if (_node.Choices.Count == 0)
        {
            Close();
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible || !IsTextFullyRevealed || !TryGetVisibleChoiceCount(out _))
        {
            return false;
        }

        // Кликабельны только варианты ответа; «продолжить» по пустому месту — стрелка.
        return HitTestChoice(PointerGestureTracker.ToLocal(this, localPosition)) >= 0;
    }

    private static Key ResolveKey(InputEventKey keyEvent)
    {
        Key code = keyEvent.Keycode;
        if (IsHandledKey(code))
        {
            return code;
        }

        Key physical = keyEvent.PhysicalKeycode;
        return IsHandledKey(physical) ? physical : Key.None;
    }

    private static bool IsHandledKey(Key key) => key switch
    {
        Key.Escape or Key.Up or Key.Down or Key.W or Key.S or Key.E => true,
        Key.Enter or Key.KpEnter or Key.Space => true,
        Key.Key1 or Key.Key2 or Key.Key3 or Key.Key4 => true,
        Key.Kp1 or Key.Kp2 or Key.Kp3 or Key.Kp4 => true,
        _ => false,
    };

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }

    private void DrawPortrait(Vector2 origin, NpcPortrait portrait, Color accent)
    {
        Color skin = StationHubUiTheme.ToColor(portrait.SkinRgb);
        Color skinShade = StationHubUiTheme.Darken(skin, 0.7f);
        Color skinLight = skin.Lerp(Colors.White, 0.22f);
        Color hair = StationHubUiTheme.ToColor(portrait.HairRgb);
        Color eye = StationHubUiTheme.ToColor(portrait.EyeRgb);
        Color outfit = StationHubUiTheme.Darken(accent, 0.55f);
        Color hood = StationHubUiTheme.Darken(accent, 0.48f);

        // Фон портрета: тёмная комната с акцентной подсветкой и «полом».
        DrawRect(new Rect2(origin, new Vector2(PortraitGrid * PortraitPixelSize, PortraitGrid * PortraitPixelSize)), new Color(0.02f, 0.03f, 0.055f, 1f));
        DrawRect(new Rect2(origin.X, origin.Y + 44f, PortraitGrid * PortraitPixelSize, 20f), StationHubUiTheme.WithAlpha(StationHubUiTheme.Darken(accent, 0.35f), 0.45f));

        void Pixel(int col, int row, Color color)
        {
            if (col < 0 || col >= PortraitGrid || row < 0 || row >= PortraitGrid)
            {
                return;
            }

            DrawRect(
                new Rect2(origin.X + (col * PortraitPixelSize), origin.Y + (row * PortraitPixelSize), PortraitPixelSize, PortraitPixelSize),
                color);
        }

        void FillRow(int row, int left, int right, Color color)
        {
            for (int col = left; col <= right; col++)
            {
                Pixel(col, row, color);
            }
        }

        // Головной убор сзади (куколь/капюшон) и плечи.
        if (portrait.Headgear == 1)
        {
            FillRow(1, 5, 10, hood);
            FillRow(2, 4, 11, hood);
            for (int row = 3; row <= 12; row++)
            {
                Pixel(3, row, hood);
                Pixel(12, row, hood);
            }

            FillRow(13, 4, 11, StationHubUiTheme.Darken(accent, 0.32f));
            Pixel(4, 2, accent);
            Pixel(11, 2, accent);
        }

        // Плечи/одежда.
        FillRow(14, 3, 12, outfit);
        FillRow(15, 2, 13, outfit);
        Pixel(6, 14, accent);
        Pixel(9, 14, accent);
        Pixel(7, 13, skinShade);
        Pixel(8, 13, skinShade);

        // Волосы/верх головы (если не закрыты головным убором).
        bool headCovered = portrait.Headgear is 1 or 2 or 4;
        if (!headCovered && portrait.Species is StationNpcSpecies.Human or StationNpcSpecies.Reptilian or StationNpcSpecies.Insectoid or StationNpcSpecies.Cyborg)
        {
            FillRow(2, 5, 10, hair);
            Pixel(4, 3, hair);
            Pixel(5, 3, hair);
            Pixel(10, 3, hair);
            Pixel(11, 3, hair);
        }

        // Голова по форме.
        for (int row = 0; row < PortraitGrid; row++)
        {
            if (!HeadSpan(row, portrait.HeadShape, out int left, out int right))
            {
                continue;
            }

            for (int col = left; col <= right; col++)
            {
                Color color = skin;
                if (col == right || row >= 12)
                {
                    color = skinShade;
                }
                else if (row <= 4 && col >= left + 2 && col <= right - 2)
                {
                    color = skinLight;
                }

                if (portrait.Species == StationNpcSpecies.EnergyBeing)
                {
                    bool core = col >= left + 2 && col <= right - 2 && row >= 5 && row <= 10;
                    color = core ? skinLight : skinShade;
                }

                Pixel(col, row, color);
            }
        }

        // Детали вида.
        if (portrait.Species == StationNpcSpecies.Reptilian)
        {
            Pixel(5, 5, skinShade);
            Pixel(10, 6, skinShade);
            Pixel(5, 9, skinShade);
            Pixel(6, 4, skinLight);
        }
        else if (portrait.Species == StationNpcSpecies.Insectoid)
        {
            Pixel(5, 1, hair);
            Pixel(5, 2, hair);
            Pixel(10, 1, hair);
            Pixel(10, 2, hair);
            Pixel(5, 0, accent);
            Pixel(10, 0, accent);
        }
        else if (portrait.Species == StationNpcSpecies.Cyborg)
        {
            Pixel(4, 5, skinShade);
            Pixel(5, 5, skinShade);
            Pixel(11, 5, skinShade);
            Pixel(4, 6, accent);
            Pixel(11, 6, accent);
            FillRow(12, 5, 6, skinShade);
        }
        else if (portrait.Species == StationNpcSpecies.EnergyBeing)
        {
            Pixel(7, 4, Colors.White);
            Pixel(8, 5, eye);
            Pixel(6, 11, accent);
            Pixel(9, 9, accent);
        }

        // Глаза.
        switch (portrait.Eyes)
        {
            case 1:
                FillRow(6, 5, 10, PixelDark);
                FillRow(7, 5, 10, StationHubUiTheme.Darken(eye, 0.72f));
                Pixel(6, 7, eye);
                Pixel(9, 7, eye);
                Pixel(6, 6, StationHubUiTheme.WithAlpha(eye, 0.45f));
                break;

            case 2:
                Pixel(5, 7, eye);
                Pixel(8, 7, eye);
                Pixel(10, 7, eye);
                Pixel(5, 6, hair);
                Pixel(8, 6, hair);
                Pixel(10, 6, hair);
                break;

            case 3:
                FillRow(7, 5, 6, PixelDark);
                FillRow(7, 9, 10, PixelDark);
                Pixel(6, 8, eye);
                Pixel(9, 8, eye);
                FillRow(6, 5, 6, hair);
                FillRow(6, 9, 10, hair);
                break;

            default:
                Pixel(6, 7, eye);
                Pixel(9, 7, eye);
                FillRow(6, 5, 6, hair);
                FillRow(6, 9, 10, hair);
                if (portrait.Species == StationNpcSpecies.Reptilian)
                {
                    Pixel(6, 8, eye);
                    Pixel(9, 8, eye);
                }

                break;
        }

        // Рот / борода / жвалы.
        switch (portrait.Mouth)
        {
            case 1:
                FillRow(10, 7, 9, PixelDark);
                Pixel(9, 9, PixelDark);
                break;

            case 2:
                FillRow(9, 6, 9, PixelBeard);
                FillRow(10, 5, 10, PixelBeard);
                FillRow(11, 5, 10, PixelBeard);
                FillRow(12, 6, 9, PixelBeard);
                FillRow(13, 7, 8, PixelBeard);
                FillRow(11, 7, 8, PixelDark);
                Pixel(5, 10, skinShade);
                Pixel(10, 10, skinShade);
                break;

            case 3:
                Pixel(5, 10, PixelDark);
                Pixel(4, 11, hair);
                Pixel(5, 11, hair);
                Pixel(10, 10, PixelDark);
                Pixel(11, 11, hair);
                Pixel(10, 11, hair);
                FillRow(10, 7, 8, PixelDark);
                break;

            default:
                FillRow(10, 7, 8, PixelDark);
                break;
        }

        // Головные уборы поверх головы.
        switch (portrait.Headgear)
        {
            case 1:
                // Капюшон уже нарисован сзади; добавляем золотую кайму.
                Pixel(5, 1, accent);
                Pixel(10, 1, accent);
                break;

            case 2:
                FillRow(1, 5, 10, accent);
                FillRow(2, 4, 11, accent);
                FillRow(3, 4, 11, StationHubUiTheme.Darken(accent, 0.82f));
                FillRow(4, 3, 12, StationHubUiTheme.Darken(accent, 0.62f));
                Pixel(8, 1, StationHubUiTheme.Yellow);
                Pixel(8, 2, StationHubUiTheme.Yellow);
                break;

            case 3:
                Pixel(9, 2, accent);
                Pixel(9, 1, accent);
                Pixel(10, 0, accent);
                Pixel(11, 0, StationHubUiTheme.Yellow);
                Pixel(4, 2, StationHubUiTheme.Darken(accent, 0.7f));
                Pixel(3, 2, StationHubUiTheme.Darken(accent, 0.7f));
                break;

            case 4:
                FillRow(0, 7, 8, StationHubUiTheme.Yellow);
                FillRow(1, 6, 9, accent);
                FillRow(2, 4, 11, accent);
                FillRow(3, 3, 12, StationHubUiTheme.Darken(accent, 0.58f));
                break;

            case 5:
                FillRow(0, 4, 11, StationHubUiTheme.Yellow);
                Pixel(3, 1, StationHubUiTheme.Yellow);
                Pixel(12, 1, StationHubUiTheme.Yellow);
                Pixel(4, 1, StationHubUiTheme.WithAlpha(StationHubUiTheme.Yellow, 0.45f));
                Pixel(11, 1, StationHubUiTheme.WithAlpha(StationHubUiTheme.Yellow, 0.45f));
                break;
        }

        // Лёгкие скан-линии PS1 поверх портрета.
        for (int row = 1; row < PortraitGrid; row += 2)
        {
            DrawRect(
                new Rect2(origin.X, origin.Y + (row * PortraitPixelSize), PortraitGrid * PortraitPixelSize, 1f),
                new Color(0f, 0f, 0f, 0.14f));
        }
    }

    private static bool HeadSpan(int row, int shape, out int left, out int right)
    {
        switch (shape)
        {
            case 1:
                if (row >= 3 && row <= 12)
                {
                    left = 4;
                    right = 11;
                    return true;
                }

                break;

            case 2:
                if (row is 2 or 3 or 12 or 13)
                {
                    left = 5;
                    right = 10;
                    return true;
                }

                if (row >= 4 && row <= 11)
                {
                    left = 4;
                    right = 11;
                    return true;
                }

                break;

            default:
                if (row is 3 or 12)
                {
                    left = 5;
                    right = 10;
                    return true;
                }

                if (row >= 4 && row <= 11)
                {
                    left = 4;
                    right = 11;
                    return true;
                }

                break;
        }

        left = 0;
        right = -1;
        return false;
    }
}
