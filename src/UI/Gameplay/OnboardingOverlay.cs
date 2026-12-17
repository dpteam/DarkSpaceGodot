using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.Onboarding;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-оверлей онбординга (640×480): компактная карточка «Что дальше?» / короткий совет и
/// разворачиваемая панель краткой помощи с выбором профиля помощи (Новичок/Стандарт/Ветеран)
/// и включением/выключением подсказок.
/// </summary>
/// <remarks>
/// <para>
/// Чистые правила шага и выбора подсказки живут в <see cref="NextStepAdvisor"/>,
/// <see cref="GameplayHintDirector"/> и <see cref="QuickHelpCatalog"/> (Core). Оверлей только
/// рисует готовые данные и поднимает события — состояние меняет владелец
/// (<c>SystemFlightView.Onboarding</c> или <c>HubOnboardingCompanion</c>).
/// </para>
/// <para>
/// Компактная карточка по умолчанию не перекрывает верхний статус, трекер контракта, компас,
/// приборную панель и нижнюю строку подсказок; развёрнутая панель временно занимает центр экрана.
/// Ввод не перехватывается (кроме кликов/тапов по самой карточке и кнопкам панели).
/// </para>
/// </remarks>
public partial class OnboardingOverlay : Control
{
    private const float DesignWidth = 640.0f;
    private const float DesignHeight = 480.0f;

    private const int HeaderFont = 8;
    private const int TitleFont = 11;
    private const int ActionFont = 10;
    private const int DetailFont = 8;
    private const int PanelTitleFont = 12;
    private const int PanelTextFont = 9;
    private const int PanelSmallFont = 8;

    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.92f);
    private static readonly Color PanelBgSoft = new(0.012f, 0.017f, 0.032f, 0.78f);
    private static readonly Color TextMain = new(0.93f, 0.96f, 1.0f);
    private static readonly Color TextDim = new(0.62f, 0.72f, 0.84f);
    private static readonly Color Cyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color CyanSoft = new(0.58f, 0.92f, 1.0f);
    private static readonly Color Amber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color Warning = new(1.0f, 0.42f, 0.32f);
    private static readonly Color Shadow = new(0.0f, 0.01f, 0.04f, 0.88f);
    private static readonly Color ButtonBg = new(0.03f, 0.055f, 0.10f, 0.94f);
    private static readonly Color ButtonSelected = new(0.16f, 0.13f, 0.06f, 0.96f);

    private readonly Rect2[] _profileRects = new Rect2[3];
    private Rect2 _expandedRect;
    private Rect2 _hintsRect;
    private Rect2 _collapseRect;
    private Rect2 _closeRect;
    private Rect2 _cardRect;
    private Rect2 _dismissRect;
    private Rect2 _tabRect;
    private bool _layoutValid;

    private OnboardingStage _helpStage = (OnboardingStage)(-1);
    private IReadOnlyList<QuickHelpEntry> _helpEntries = Array.Empty<QuickHelpEntry>();

    /// <summary>Активен ли оверлей (видим и получает клики).</summary>
    public bool Active { get; private set; }

    /// <summary>Текущее сохраняемое состояние онбординга.</summary>
    public OnboardingState? State { get; set; }

    /// <summary>Текущий профиль помощи.</summary>
    public AssistProfile? Profile { get; set; }

    /// <summary>Текущий шаг «Что дальше?».</summary>
    public OnboardingStep? Step { get; set; }

    /// <summary>Текущая показываемая подсказка (шаг или короткий совет).</summary>
    public GameplayHint? Hint { get; set; }

    /// <summary>Развёрнута ли панель краткой помощи.</summary>
    public bool Expanded { get; set; }

    /// <summary>
    /// Временно скрыть компактную карточку, когда главный промпт/следующий шаг уже показывает
    /// более приоритетный оверлей (строка ведения «СДВГ» или навигация с карты).
    /// </summary>
    public bool SuppressedByPrimaryPrompt { get; set; }

    /// <summary>Этап игры (определяет список статей краткой помощи).</summary>
    public OnboardingStage Stage
    {
        get => _stage;
        set
        {
            if (_stage != value)
            {
                _stage = value;
                _helpStage = (OnboardingStage)(-1);
            }
        }
    }

    private OnboardingStage _stage = OnboardingStage.Flight;

    /// <summary>Левый край компактной карточки в логических пикселях 640×480.</summary>
    public float PanelX { get; set; } = 8.0f;

    /// <summary>Верхний край компактной карточки в логических пикселях 640×480.</summary>
    public float PanelY { get; set; } = 150.0f;

    /// <summary>Максимальная ширина компактной карточки.</summary>
    public float CardMaxWidth { get; set; } = 276.0f;

    /// <summary>Время пульсации рамки, секунды.</summary>
    public float PulseTime { get; set; }

    /// <summary>Остаток времени короткого совета, секунды (0 — не показывать полосу).</summary>
    public float TipTimeLeft { get; set; }

    /// <summary>Полная длительность короткого совета, секунды.</summary>
    public float TipTimeTotal { get; set; }

    /// <summary>Запрошено сворачивание/разворачивание панели помощи (F2 / клик).</summary>
    public event Action? ToggleExpandedRequested;

    /// <summary>Выбран профиль помощи.</summary>
    public event Action<AssistProfileKind>? ProfileSelected;

    /// <summary>Запрошено переключение подсказок вкл/выкл.</summary>
    public event Action? HintsEnabledToggled;

    /// <summary>Запрошено свернуть/развернуть компактную карточку.</summary>
    public event Action? CardCollapsedToggled;

    /// <summary>Запрошено скрыть текущую подсказку навсегда («не показывать снова»).</summary>
    public event Action? DismissRequested;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Visible && Active)
        {
            QueueRedraw();
        }
    }

    /// <summary>Передаёт кадр данных для отрисовки и показывает оверлей.</summary>
    /// <param name="state">Состояние онбординга.</param>
    /// <param name="profile">Профиль помощи.</param>
    /// <param name="step">Текущий шаг «Что дальше?».</param>
    /// <param name="hint">Текущая подсказка (шаг или совет).</param>
    /// <param name="expanded">Развёрнута ли панель помощи.</param>
    /// <param name="stage">Этап игры.</param>
    /// <param name="pulseTime">Время пульсации.</param>
    /// <param name="tipTimeLeft">Остаток времени совета.</param>
    /// <param name="tipTimeTotal">Полная длительность совета.</param>
    public void Present(
        OnboardingState state,
        AssistProfile profile,
        OnboardingStep? step,
        GameplayHint? hint,
        bool expanded,
        OnboardingStage stage,
        float pulseTime,
        float tipTimeLeft = 0f,
        float tipTimeTotal = 0f)
    {
        State = state;
        Profile = profile;
        Step = step;
        Hint = hint;
        Expanded = expanded;
        Stage = stage;
        PulseTime = pulseTime;
        TipTimeLeft = tipTimeLeft;
        TipTimeTotal = tipTimeTotal;
        Active = true;
        Visible = true;
        EnsureHelpEntries();
        ComputeRects();
        QueueRedraw();
    }

    /// <summary>Скрывает оверлей, не сбрасывая состояние онбординга.</summary>
    public void HideOverlay()
    {
        Active = false;
        Visible = false;
        Expanded = false;
    }

    /// <summary>Обрабатывает клик/тап в координатах логической сетки 640×480.</summary>
    /// <param name="x">X в логических пикселях.</param>
    /// <param name="y">Y в логических пикселях.</param>
    /// <returns><see langword="true"/>, если клик попал в элемент оверлея.</returns>
    public bool HandleClick(float x, float y)
    {
        if (!Active || State is null || SuppressedByPrimaryPrompt)
        {
            return false;
        }

        if (!_layoutValid)
        {
            ComputeRects();
        }

        var point = new Vector2(x, y);
        if (Expanded)
        {
            for (int i = 0; i < _profileRects.Length; i++)
            {
                if (_profileRects[i].HasPoint(point))
                {
                    ProfileSelected?.Invoke((AssistProfileKind)i);
                    return true;
                }
            }

            if (_hintsRect.HasPoint(point))
            {
                HintsEnabledToggled?.Invoke();
                return true;
            }

            if (_collapseRect.HasPoint(point))
            {
                CardCollapsedToggled?.Invoke();
                return true;
            }

            if (_closeRect.HasPoint(point) || _expandedRect.HasPoint(point))
            {
                ToggleExpandedRequested?.Invoke();
                return true;
            }

            return false;
        }

        if (State.CardCollapsed)
        {
            if (_tabRect.HasPoint(point))
            {
                CardCollapsedToggled?.Invoke();
                return true;
            }

            return false;
        }

        if (!State.HintsEnabled || Hint is null)
        {
            return false;
        }

        if (_dismissRect.HasPoint(point) && Hint is { Dismissible: true })
        {
            DismissRequested?.Invoke();
            return true;
        }

        if (_cardRect.HasPoint(point))
        {
            ToggleExpandedRequested?.Invoke();
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!Active || !IsVisibleInTree())
        {
            return;
        }

        Vector2? screen = null;
        bool allowMouse = GodotInput.MouseMode != GodotInput.MouseModeEnum.Captured;
        switch (@event)
        {
            case InputEventMouseButton mouseButton when mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left && allowMouse:
                screen = mouseButton.Position;
                break;
            case InputEventScreenTouch touch when touch.Pressed:
                screen = touch.Position;
                break;
        }

        if (screen is not { } position)
        {
            return;
        }

        Vector2 local = GetGlobalTransformWithCanvas().AffineInverse() * position;
        if (!TryToLogical(local, out Vector2 logical))
        {
            return;
        }

        if (HandleClick(logical.X, logical.Y))
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!Active || State is null || Profile is null || SuppressedByPrimaryPrompt)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        float scale = Mathf.Min(size.X / DesignWidth, size.Y / DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        ComputeRects();
        if (Expanded)
        {
            DrawExpanded(font);
            return;
        }

        if (!State.HintsEnabled)
        {
            return;
        }

        if (State.CardCollapsed)
        {
            DrawTab(font);
            return;
        }

        // Карточку рисуем только по актуальной подсказке режиссёра: если подсказка скрыта
        // («не показывать снова») или профиль её отключил, карточка не должна оставаться на экране.
        if (Hint is null)
        {
            return;
        }

        DrawCompactCard(font);
    }

    private void DrawCompactCard(Font font)
    {
        OnboardingState state = State!;
        AssistProfile profile = Profile!;
        GameplayHint hint = Hint!;
        Color accent = AccentFor(hint.Kind);
        bool showDetail = hint.Body.Length > 0 && profile.Detail != HintDetailLevel.Minimal;
        bool compactZone = UsesSafeZone();
        string tip = AssistProfiles.CardTip(profile);
        bool showTip = showDetail && tip.Length > 0 && !compactZone;
        Rect2 rect = ResolveCompactRect(showDetail, showTip);
        float x = rect.Position.X;
        float y = rect.Position.Y;
        float width = rect.Size.X;
        float height = rect.Size.Y;
        float pulse = 0.72f + (0.28f * Mathf.Sin((PulseTime * 3.6f) + 0.4f));
        if (hint.DurationSeconds > 0.0f)
        {
            // Совет не мигает агрессивно, только мягкая рамка.
            pulse = 0.85f + (0.15f * Mathf.Sin(PulseTime * 2.4f));
        }

        DrawRect(rect, PanelBg);
        DrawRect(new Rect2(x, y, width, 1.5f), WithA(accent, 0.9f * pulse));
        DrawRect(new Rect2(x, y + height - 1.5f, width, 1.5f), WithA(accent, 0.42f));
        DrawRect(new Rect2(x, y, 3.0f, height), WithA(accent, 0.95f));

        float textX = x + 8.0f;
        float maxTextWidth = width - 18.0f;
        string legend = AssistProfiles.CardLegend(profile, Controls.HintDevice);
        float legendWidth = font.GetStringSize(legend, HorizontalAlignment.Left, -1.0f, HeaderFont).X;
        string header = KindTag(hint.Kind) + " · " + profile.Label;
        float headerBaseline = compactZone ? y + 9.0f : y + 11.0f;
        float headerMax = Mathf.Max(56.0f, maxTextWidth - legendWidth - 8.0f);
        DrawText(font, new Vector2(textX, headerBaseline), Fit(font, header, headerMax, HeaderFont), HeaderFont, WithA(accent, 0.95f));
        DrawText(font, new Vector2(x + width - legendWidth - 8.0f, headerBaseline), legend, HeaderFont, TextDim);

        float titleBaseline = compactZone ? y + 21.0f : y + 25.0f;
        string title = Fit(font, hint.Title, maxTextWidth - 10.0f, TitleFont);
        DrawText(font, new Vector2(textX + 0.6f, titleBaseline + 0.6f), title, TitleFont, Shadow);
        DrawText(font, new Vector2(textX, titleBaseline), title, TitleFont, TextMain);

        string action = hint.ActionHint.Length > 0 ? hint.ActionHint : Step?.ActionHint ?? string.Empty;
        if (action.Length > 0)
        {
            action = Fit(font, action, maxTextWidth - 10.0f, ActionFont);
            DrawText(font, new Vector2(textX, compactZone ? y + 32.0f : y + 38.0f), action, ActionFont, CyanSoft);
        }

        if (showDetail)
        {
            string detail = Fit(font, hint.Body, maxTextWidth, DetailFont);
            DrawText(font, new Vector2(textX, compactZone ? y + 42.0f : y + 52.0f), detail, DetailFont, TextDim);
        }

        if (showTip)
        {
            DrawText(font, new Vector2(textX, y + 66.0f), Fit(font, tip, maxTextWidth, DetailFont), DetailFont, WithA(Amber, 0.88f));
        }

        if (hint.DurationSeconds > 0.0f && TipTimeTotal > 0.0f && TipTimeLeft > 0.0f)
        {
            float fraction = Mathf.Clamp(TipTimeLeft / TipTimeTotal, 0.0f, 1.0f);
            DrawRect(new Rect2(x + 3.0f, y + height - 2.5f, width - 3.0f, 1.0f), WithA(accent, 0.22f));
            DrawRect(new Rect2(x + 3.0f, y + height - 2.5f, (width - 3.0f) * fraction, 1.0f), WithA(accent, 0.86f));
        }

        if (hint.Dismissible && state.HintsEnabled)
        {
            Vector2 dismissCenter = new(x + width - 9.0f, y + height - 10.0f);
            DrawLine(dismissCenter + new Vector2(-3.0f, -3.0f), dismissCenter + new Vector2(3.0f, 3.0f), WithA(TextDim, 0.7f), 1.0f);
            DrawLine(dismissCenter + new Vector2(3.0f, -3.0f), dismissCenter + new Vector2(-3.0f, 3.0f), WithA(TextDim, 0.7f), 1.0f);
        }
    }

    private float CompactCardHeight()
    {
        if (Profile is null || Hint is null)
        {
            return 48.0f;
        }

        bool showDetail = Hint.Body.Length > 0 && Profile.Detail != HintDetailLevel.Minimal;
        if (!showDetail)
        {
            return 48.0f;
        }

        return AssistProfiles.CardTip(Profile).Length > 0 ? 76.0f : 62.0f;
    }

    private void DrawTab(Font font)
    {
        Rect2 rect = UsesSafeZone()
            ? ResolveCompactRect(showDetail: false)
            : new Rect2(
                Mathf.Clamp(Mathf.Round(PanelX), 4.0f, DesignWidth - 48.0f),
                Mathf.Clamp(Mathf.Round(PanelY), 28.0f, DesignHeight - 22.0f),
                44.0f,
                18.0f);
        float x = rect.Position.X;
        float y = rect.Position.Y;
        rect = new Rect2(x, y, 44.0f, 18.0f);
        DrawRect(rect, PanelBgSoft);
        DrawRect(new Rect2(x, y, rect.Size.X, 1.0f), WithA(Amber, 0.8f));
        DrawTextCentered(font, x + (rect.Size.X * 0.5f), y + 12.5f, "? F2", PanelSmallFont, Amber);
    }

    private void DrawExpanded(Font font)
    {
        OnboardingState state = State!;
        AssistProfile profile = Profile!;
        Rect2 rect = _expandedRect;
        float x = rect.Position.X;
        float y = rect.Position.Y;
        float w = rect.Size.X;
        float h = rect.Size.Y;
        DrawRect(new Rect2(0.0f, 0.0f, DesignWidth, DesignHeight), new Color(0.0f, 0.0f, 0.0f, 0.28f));
        DrawRect(rect, new Color(0.012f, 0.017f, 0.032f, 0.96f));
        DrawRect(new Rect2(x, y, w, 1.5f), Amber);
        DrawRect(new Rect2(x, y + h - 1.5f, w, 1.5f), WithA(Amber, 0.45f));
        DrawRect(new Rect2(x, y, 3.0f, h), Amber);

        DrawText(font, new Vector2(x + 12.0f, y + 20.0f), "ПОМОЩЬ · ЧТО ДЕЛАТЬ ДАЛЬШЕ?", PanelTitleFont, Amber);
        string close = "F2 — закрыть";
        float closeWidth = font.GetStringSize(close, HorizontalAlignment.Left, -1.0f, PanelSmallFont).X;
        DrawText(font, new Vector2(x + w - closeWidth - 10.0f, y + 19.0f), close, PanelSmallFont, TextDim);

        string stepLine = Step is not null
            ? Step.Title
            : Hint is not null ? Hint.Title : "Подсказка подскажет следующий шаг.";
        DrawText(font, new Vector2(x + 12.0f, y + 37.0f), Fit(font, stepLine, w - 24.0f, PanelTextFont), PanelTextFont, TextMain);

        string summary = Fit(font, profile.Summary, w - 24.0f, PanelSmallFont);
        DrawText(font, new Vector2(x + 12.0f, y + 50.0f), summary, PanelSmallFont, TextDim);

        string[] labels = { "1 Новичок", "2 Стандарт", "3 Ветеран" };
        for (int i = 0; i < _profileRects.Length; i++)
        {
            Rect2 button = _profileRects[i];
            bool selected = profile.Kind == (AssistProfileKind)i;
            DrawRect(button, selected ? ButtonSelected : ButtonBg);
            DrawRect(new Rect2(button.Position.X, button.Position.Y, button.Size.X, 1.0f), WithA(selected ? Amber : TextDim, selected ? 0.9f : 0.35f));
            DrawTextCentered(font, button.Position.X + (button.Size.X * 0.5f), button.Position.Y + 13.0f, labels[i], PanelSmallFont, selected ? Amber : TextDim);
        }

        Rect2 hints = _hintsRect;
        DrawRect(hints, state.HintsEnabled ? ButtonBg : ButtonSelected);
        DrawRect(new Rect2(hints.Position.X, hints.Position.Y, hints.Size.X, 1.0f), WithA(state.HintsEnabled ? Cyan : Amber, 0.7f));
        DrawText(font, new Vector2(hints.Position.X + 8.0f, hints.Position.Y + 13.0f),
            state.HintsEnabled ? "0 — Подсказки: ВКЛ" : "0 — Подсказки: ВЫКЛ", PanelSmallFont, state.HintsEnabled ? CyanSoft : Amber);

        Rect2 collapse = _collapseRect;
        DrawRect(collapse, ButtonBg);
        DrawRect(new Rect2(collapse.Position.X, collapse.Position.Y, collapse.Size.X, 1.0f), WithA(TextDim, 0.45f));
        DrawText(font, new Vector2(collapse.Position.X + 8.0f, collapse.Position.Y + 13.0f),
            state.CardCollapsed ? "C — Показать карточку" : "C — Свернуть карточку", PanelSmallFont, TextDim);

        float listY = y + 86.0f;
        for (int i = 0; i < _helpEntries.Count && i < 5; i++)
        {
            QuickHelpEntry entry = _helpEntries[i];
            DrawText(font, new Vector2(x + 12.0f, listY + 10.0f), Fit(font, entry.Title, w - 24.0f, PanelTextFont), PanelTextFont, CyanSoft);
            DrawText(font, new Vector2(x + 12.0f, listY + 22.0f), Fit(font, entry.ShortLine, w - 24.0f, PanelSmallFont), PanelSmallFont, TextMain);
            string keys = QuickHelpCatalog.KeysLine(entry, Controls.HintDevice, Controls.AsciiFallback);
            if (keys.Length > 0)
            {
                DrawText(font, new Vector2(x + 12.0f, listY + 33.0f), Fit(font, keys, w - 24.0f, PanelSmallFont), PanelSmallFont, TextDim);
            }

            listY += 38.0f;
        }

        string footer = Controls.HintDevice == InputDeviceKind.KeyboardMouse
            ? "1/2/3 или " + AssistProfiles.ProfileCycleKey + " — профиль · 0 — подсказки · C — карточка"
            : "D-pad ←/→ — профиль · ↓ — подсказки · F2/путеводитель";
        DrawText(font, new Vector2(x + 12.0f, y + h - 10.0f), Fit(font, footer, w - 24.0f, PanelSmallFont), PanelSmallFont, TextDim);
    }

    private void EnsureHelpEntries()
    {
        if (_helpStage == _stage && _helpEntries.Count > 0)
        {
            return;
        }

        _helpStage = _stage;
        _helpEntries = QuickHelpCatalog.ForStage(_stage);
    }

    private void ComputeRects()
    {
        if (Expanded)
        {
            float w = 384.0f;
            float h = 304.0f;
            float x = Mathf.Round((DesignWidth - w) * 0.5f);
            float y = 78.0f;
            _expandedRect = new Rect2(x, y, w, h);
            _closeRect = new Rect2(x + w - 86.0f, y + 6.0f, 78.0f, 18.0f);
            float buttonGap = 6.0f;
            float buttonW = (w - 24.0f - (buttonGap * 2.0f)) / 3.0f;
            for (int i = 0; i < 3; i++)
            {
                _profileRects[i] = new Rect2(x + 12.0f + (i * (buttonW + buttonGap)), y + 60.0f, buttonW, 20.0f);
            }

            _hintsRect = new Rect2(x + 12.0f, y + 84.0f, 176.0f, 20.0f);
            _collapseRect = new Rect2(x + 196.0f, y + 84.0f, 176.0f, 20.0f);
        }
        else
        {
            bool showDetail = Hint is not null && Hint.Body.Length > 0 && Profile is not null
                && Profile.Detail != HintDetailLevel.Minimal;
            bool showTip = showDetail && Profile is not null
                && AssistProfiles.CardTip(Profile).Length > 0 && !UsesSafeZone();
            Rect2 card = ResolveCompactRect(showDetail, showTip);
            float x = card.Position.X;
            float y = card.Position.Y;
            _tabRect = new Rect2(x, y, 44.0f, 18.0f);
            _cardRect = card;
            _dismissRect = new Rect2(x + card.Size.X - 18.0f, y + card.Size.Y - 24.0f, 18.0f, 18.0f);
        }

        _layoutValid = true;
    }

    private bool UsesSafeZone() => Stage is OnboardingStage.Flight or OnboardingStage.Surface;

    /// <summary>
    /// В полёте и на поверхности карточка привязана к своей безопасной зоне из
    /// <see cref="HudLayoutZones"/>, поэтому не ложится на панель систем/локатор/тосты.
    /// В хабе станции сохраняется заданная интегратором позиция (PanelX/PanelY).
    /// </summary>
    private Rect2 ResolveCompactRect(bool showDetail, bool showTip = false)
    {
        if (Stage == OnboardingStage.Flight)
        {
            HudRect zone = HudLayoutZones.LeftOnboarding;
            return new Rect2(zone.X, zone.Y, zone.Width, zone.Height);
        }

        if (Stage == OnboardingStage.Surface)
        {
            HudRect zone = HudLayoutZones.SurfaceOnboarding;
            return new Rect2(zone.X, zone.Y, zone.Width, zone.Height);
        }

        float height = !showDetail ? 48.0f : showTip ? 76.0f : 62.0f;
        float x = Mathf.Clamp(Mathf.Round(PanelX), 4.0f, DesignWidth - CardMaxWidth - 4.0f);
        float y = Mathf.Clamp(Mathf.Round(PanelY), 28.0f, DesignHeight - height - 4.0f);
        return new Rect2(x, y, CardMaxWidth, height);
    }

    private static GameplayHint StepToHint(OnboardingStep step) => new()
    {
        Id = step.Id,
        Kind = GameplayHintKind.NextStep,
        Title = step.Title,
        Body = step.Detail,
        ActionHint = step.ActionHint,
        Priority = step.Priority,
        Dismissible = false,
        GuideArticleId = step.GuideArticleId,
    };

    private static string KindTag(GameplayHintKind kind) => kind switch
    {
        GameplayHintKind.NextStep => "ЧТО ДАЛЬШЕ?",
        GameplayHintKind.Movement => "СОВЕТ · ДВИЖЕНИЕ",
        GameplayHintKind.Docking => "СОВЕТ · СТЫКОВКА",
        GameplayHintKind.Landing => "СОВЕТ · ПОСАДКА",
        GameplayHintKind.Surface => "СОВЕТ · ПОВЕРХНОСТЬ",
        GameplayHintKind.Warning => "ВНИМАНИЕ",
        _ => "ПОДСКАЗКА",
    };

    private static Color AccentFor(GameplayHintKind kind) => kind switch
    {
        GameplayHintKind.Warning => Warning,
        GameplayHintKind.NextStep => Amber,
        _ => Amber.Lerp(Cyan, 0.45f),
    };

    private bool TryToLogical(Vector2 local, out Vector2 logical)
    {
        logical = Vector2.Zero;
        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        float scale = Mathf.Min(size.X / DesignWidth, size.Y / DesignHeight);
        if (scale <= 0.0001f)
        {
            return false;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (DesignHeight * scale)) * 0.5f));
        logical = (local - offset) / scale;
        return logical.X >= 0.0f && logical.Y >= 0.0f && logical.X <= DesignWidth && logical.Y <= DesignHeight;
    }

    private static string Fit(Font font, string text, float maxWidth, int fontSize) =>
        RunUiFormat.FitSingleLine(font, text, Mathf.Max(24.0f, maxWidth), fontSize);

    private void DrawText(Font font, Vector2 position, string text, int fontSize, Color color)
    {
        DrawString(font, position + new Vector2(1.0f, 1.0f), text, HorizontalAlignment.Left, -1.0f, fontSize, Shadow);
        DrawString(font, position, text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private void DrawTextCentered(Font font, float centerX, float baselineY, string text, int fontSize, Color color)
    {
        Vector2 size = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize);
        DrawText(font, new Vector2(centerX - (size.X * 0.5f), baselineY), text, fontSize, color);
    }

    private static Color WithA(Color color, float alpha) => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what == NotificationResized)
        {
            _layoutValid = false;
        }
    }
}
