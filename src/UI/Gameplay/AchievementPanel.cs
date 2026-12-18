using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-экран «Достижения» (640×480): вкладки категорий с прогрессом, прокручиваемый список
/// достижений с тирами, условиями, описаниями, наградами и отметкой открытия, скрытые «???».
/// </summary>
/// <remarks>
/// <para>
/// Панель только отображает и переключает косметику через <see cref="Achievements"/>: открытие
/// достижений происходит из игровых событий, а здесь можно надеть/снять открытый титул или рамку.
/// Секретные достижения до разблокировки показываются как «???» (название, описание, условие и награда
/// скрыты). Сброс прогресса — удержание <c>R</c> или кнопки «СБРОС» 10 секунд с анимированной
/// загрузкой внутри кнопки; отпускание/<c>Esc</c>/закрытие панели отменяют сброс.
/// </para>
/// <para>
/// Управление: <c>W/S</c> / стрелки / D-pad — выбор строки, <c>A/D</c> / <c>Q/E</c> / LB/RB —
/// вкладки, <c>P</c> / <c>N</c> / PgUp/PgDn — листание, <c>Enter/Space/A</c> — надеть/снять
/// награду, <c>Esc/B/ПКМ</c> — закрыть. Мышь и касания работают наведением/кликом и прокруткой.
/// </para>
/// </remarks>
public partial class AchievementPanel : Control, IUiHandTarget
{
    private const float PanelMaxWidth = 612f;
    private const float PanelMaxHeight = 460f;
    private const float HeaderHeight = 66f;
    private const float RowHeight = 58f;
    private const float RowStride = 60f;
    private const float RowGap = 2f;
    private const float FooterHeight = 36f;
    private const int VisibleRows = 5;
    private const int TitleFontSize = 16;
    private const int TabFontSize = 9;
    private const int RowTitleFontSize = 11;
    private const int RowSmallFontSize = 8;
    private const int RowGlyphFontSize = 18;
    private const int FooterFontSize = 8;

    private const float ResetHoldSeconds = (float)DangerCooldown.DestructiveDurationSeconds;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color RowBg = new(0.02f, 0.03f, 0.05f, 0.92f);
    private static readonly Color Border = new(0.22f, 0.38f, 0.26f, 0.85f);
    private static readonly Color TextMain = new(0.86f, 0.91f, 0.96f);
    private static readonly Color TextDim = new(0.5f, 0.6f, 0.75f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f);
    private static readonly Color Cyan = new(0f, 0.9f, 0.9f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color Red = new(1f, 0.32f, 0.28f);

    private HonorBoard _board = new(new List<HonorBoardEntry>(), new List<MemoryRecord>());
    private readonly List<HonorBoardEntry> _visible = new();
    private readonly List<(AchievementCategoryGroup? Group, string Label)> _tabs = new();
    private int _revision = -1;
    private int _tabIndex;
    private int _selected;
    private int _scrollRow;
    private readonly DangerCooldown _resetCooldown = new();
    private float _animTime;
    private bool _resetMouseHeld;
    private bool _resetTouchHeld;
    private int _hoveredRow = -1;
    private int _hoveredTab = -1;
    private bool _hoveredClose;
    private bool _hoveredReset;
    private bool _touchActive;
    private Vector2 _touchStart;
    private float _touchDrag;
    private Vector2 _lastTouchPos;

    /// <summary>Панель открыта (логически).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Игрок закрыл панель (Esc/B/ПКМ/кнопка «×»); владелец вызывает <see cref="Close"/>.</summary>
    public event Action? CloseRequested;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        Theme = PsxMenuTheme.Create();
        Visible = false;
        SetProcess(true);
    }

    /// <summary>Открывает экран достижений, загружая актуальную доску почёта.</summary>
    public void Open()
    {
        Achievements.EnsureLoaded();
        IsOpen = true;
        _resetCooldown.Cancel();
        _resetMouseHeld = false;
        _resetTouchHeld = false;
        _animTime = 0f;
        _hoveredRow = -1;
        _hoveredTab = -1;
        _hoveredClose = false;
        _hoveredReset = false;
        _touchActive = false;
        RefreshBoard(force: true);
        ClampScroll();
        AudioDirector.PlayUi(UiCue.PanelOpen);
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает экран достижений и сохраняет отложенные изменения.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия.</param>
    public void Close(bool playSound = true)
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        _resetCooldown.Cancel();
        _resetMouseHeld = false;
        _resetTouchHeld = false;
        _touchActive = false;
        Visible = false;
        Achievements.SaveNowIfDirty();
        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!IsOpen || !Visible)
        {
            return;
        }

        float dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _animTime += dt;

        Rect2 resetRect = GetResetRect(GetPanelRect(GetViewportSize()));
        if (_resetMouseHeld
            && (!Godot.Input.IsMouseButtonPressed(MouseButton.Left)
                || !resetRect.Grow(6f).HasPoint(GetLocalMousePosition())))
        {
            _resetMouseHeld = false;
        }

        bool resetHeld = Godot.Input.IsPhysicalKeyPressed(Key.R) || _resetMouseHeld || _resetTouchHeld;
        if (resetHeld)
        {
            if (!_resetCooldown.IsActive)
            {
                _resetCooldown.Begin(ResetHoldSeconds);
                AudioDirector.PlayUi(UiCue.Click, -6f);
            }

            if (_resetCooldown.Advance(dt, held: true))
            {
                _resetMouseHeld = false;
                _resetTouchHeld = false;
                CompleteReset();
            }
        }
        else if (_resetCooldown.IsActive)
        {
            _resetCooldown.Cancel();
            AudioDirector.PlayUi(UiCue.Back, -8f);
            QueueRedraw();
        }

        RefreshBoard(force: false);

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseRequested?.Invoke();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiLeft) || Controls.PressedOnce(InputAction.UiTabPrev))
        {
            ChangeTab(-1);
        }
        else if (Controls.PressedOnce(InputAction.UiRight) || Controls.PressedOnce(InputAction.UiTabNext))
        {
            ChangeTab(1);
        }
        else if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(1);
        }
        else if (Controls.PressedOnce(InputAction.UiPageUp))
        {
            PageMove(-VisibleRows);
        }
        else if (Controls.PressedOnce(InputAction.UiPageDown))
        {
            PageMove(VisibleRows);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            ActivateSelected();
            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!IsOpen || !Visible)
        {
            return;
        }

        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed)
            {
                Rect2 resetRect = GetResetRect(GetPanelRect(GetViewportSize()));
                if (resetRect.Grow(8f).HasPoint(touch.Position))
                {
                    GetViewport().SetInputAsHandled();
                    _resetTouchHeld = true;
                    _touchActive = false;
                    return;
                }
            }
            else if (_resetTouchHeld)
            {
                GetViewport().SetInputAsHandled();
                _resetTouchHeld = false;
                _touchActive = false;
                return;
            }

            GetViewport().SetInputAsHandled();
            if (touch.Pressed)
            {
                _touchActive = true;
                _touchStart = touch.Position;
                _lastTouchPos = touch.Position;
                _touchDrag = 0f;
            }
            else if (_touchActive)
            {
                _touchActive = false;
                Vector2 delta = touch.Position - _touchStart;
                if (delta.Length() < 14f && Mathf.Abs(_touchDrag) < 6f)
                {
                    HandleTap(touch.Position, touch: true, secondary: false);
                }
            }
        }
        else if (@event is InputEventScreenDrag drag)
        {
            if (_resetTouchHeld)
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (!_touchActive)
            {
                return;
            }

            GetViewport().SetInputAsHandled();
            float dy = drag.Position.Y - _lastTouchPos.Y;
            _lastTouchPos = drag.Position;
            _touchDrag += Mathf.Abs(dy);
            float rows = -dy / RowStride;
            if (_touchDrag >= 6f && Mathf.Abs(rows) >= 0.05f)
            {
                ScrollByRows((int)MathF.Round(rows));
            }
        }
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!IsOpen || !Visible || PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (motion.Relative.LengthSquared() < 0.01f)
                {
                    return;
                }

                UpdateHover(motion.Position);
                break;

            case InputEventMouseButton button:
                if (!button.Pressed)
                {
                    if (button.ButtonIndex == MouseButton.Left)
                    {
                        _resetMouseHeld = false;
                    }

                    return;
                }

                if (button.ButtonIndex == MouseButton.Right)
                {
                    AcceptEvent();
                    CloseRequested?.Invoke();
                    return;
                }

                if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    AcceptEvent();
                    ScrollByRows(-1);
                    return;
                }

                if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    AcceptEvent();
                    ScrollByRows(1);
                    return;
                }

                if (button.ButtonIndex == MouseButton.Left)
                {
                    AcceptEvent();
                    Rect2 resetRect = GetResetRect(GetPanelRect(GetViewportSize()));
                    if (resetRect.Grow(4f).HasPoint(button.Position))
                    {
                        _resetMouseHeld = true;
                        QueueRedraw();
                        return;
                    }

                    HandleTap(button.Position, touch: false, secondary: false);
                }

                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, viewport), Backdrop);
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Rect2 panel = GetPanelRect(viewport);
        DrawRect(panel, PanelBg);
        DrawRect(panel, Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(4f, 4f), panel.Size - new Vector2(8f, 8f)),
            new Color(Cyan.R, Cyan.G, Cyan.B, 0.45f),
            false,
            1f);

        RefreshBoard(force: false);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;
        float h = panel.Size.Y;

        DrawString(font, new Vector2(x + 16f, y + 25f), "ДОСТИЖЕНИЯ", HorizontalAlignment.Left, -1f, TitleFontSize, Green);
        int unlocked = _board.UnlockedCount;
        int total = _board.TotalCount;
        string summary = AchievementText.FormatCategoryCounter(unlocked, total) + " · " + AchievementText.FormatPercent(unlocked, total);
        DrawString(font, new Vector2(x + w - 230f, y + 24f), summary, HorizontalAlignment.Right, 170f, 10, Cyan);

        Rect2 closeRect = GetCloseRect(panel);
        DrawRect(closeRect, _hoveredClose ? RunUiFormat.Highlight : RowBg);
        DrawRect(closeRect, _hoveredClose ? Green : Border, false, 1f);
        DrawString(font, new Vector2(closeRect.Position.X, closeRect.Position.Y + 14f), "×", HorizontalAlignment.Center, closeRect.Size.X, 12, _hoveredClose ? Green : TextDim);

        float barX = x + 16f;
        float barY = y + 32f;
        float barW = w - 32f;
        DrawRect(new Rect2(barX, barY, barW, 4f), new Color(0.04f, 0.07f, 0.1f, 0.95f));
        float ratio = total <= 0 ? 0f : Mathf.Clamp((float)unlocked / total, 0f, 1f);
        if (ratio > 0f)
        {
            DrawRect(new Rect2(barX, barY, barW * ratio, 4f), Green);
        }

        DrawTabs(font, panel);
        DrawLine(
            new Vector2(x + 12f, y + HeaderHeight - 2f),
            new Vector2(x + w - 12f, y + HeaderHeight - 2f),
            Border,
            1f);

        float listTop = y + HeaderHeight + 4f;
        float listHeight = h - HeaderHeight - FooterHeight - 8f;
        DrawList(font, panel, listTop, listHeight);

        float footerLineY = y + h - FooterHeight;
        DrawLine(new Vector2(x + 12f, footerLineY), new Vector2(x + w - 12f, footerLineY), Border, 1f);
        DrawFooter(font, panel);
    }

    private void DrawTabs(Font font, Rect2 panel)
    {
        BuildTabs();
        List<(int Index, Rect2 Rect)> rects = LayoutTabs(font, panel);
        for (int i = 0; i < rects.Count && i < _tabs.Count; i++)
        {
            (int index, Rect2 rect) = rects[i];
            bool active = index == _tabIndex;
            bool hover = index == _hoveredTab;
            DrawRect(rect, active ? RunUiFormat.Highlight : (hover ? new Color(0.04f, 0.07f, 0.1f, 0.92f) : RowBg));
            DrawRect(rect, active ? Green : (hover ? Cyan : Border), false, active ? 1.5f : 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 13f),
                RunUiFormat.FitSingleLine(font, TabLabel(index), rect.Size.X - 8f, TabFontSize),
                HorizontalAlignment.Center,
                rect.Size.X,
                TabFontSize,
                active ? Green : (hover ? Cyan : TextMain));
        }
    }

    private void DrawList(Font font, Rect2 panel, float listTop, float listHeight)
    {
        if (_visible.Count == 0)
        {
            DrawString(
                font,
                new Vector2(panel.Position.X + 16f, listTop + 24f),
                "В этой категории пока нет достижений.",
                HorizontalAlignment.Left,
                -1f,
                10,
                TextDim);
            return;
        }

        float rowX = panel.Position.X + 12f;
        float rowW = panel.Size.X - 34f;
        float listBottom = listTop + listHeight;
        for (int i = 0; i < _visible.Count; i++)
        {
            int rowIndex = i - _scrollRow;
            if (rowIndex < 0 || rowIndex >= VisibleRows)
            {
                continue;
            }

            float rowY = listTop + (rowIndex * RowStride);
            if (rowY + RowHeight > listBottom + 1f)
            {
                continue;
            }

            DrawRow(font, _visible[i], i, new Rect2(rowX, rowY, rowW, RowHeight), i == _selected, i == _hoveredRow);
        }

        // Полоса прокрутки справа: показывает окно из VisibleRows строк.
        int count = _visible.Count;
        if (count > VisibleRows)
        {
            float trackX = panel.Position.X + panel.Size.X - 16f;
            float trackH = listHeight - 2f;
            DrawRect(new Rect2(trackX, listTop, 5f, trackH), new Color(0.04f, 0.07f, 0.1f, 0.95f));
            float thumbH = Mathf.Max(18f, trackH * VisibleRows / count);
            float maxScroll = count - VisibleRows;
            float t = maxScroll <= 0 ? 0f : (float)Math.Clamp(_scrollRow, 0, maxScroll) / maxScroll;
            DrawRect(new Rect2(trackX, listTop + ((trackH - thumbH) * t), 5f, thumbH), Cyan);
        }
    }

    private void DrawRow(Font font, HonorBoardEntry entry, int listIndex, Rect2 rect, bool selected, bool hovered)
    {
        Color tierColor = AchievementToastOverlay.TierColor(entry.Tier);
        DrawRect(rect, selected ? RunUiFormat.Highlight : (hovered ? RowBg.Lerp(Cyan, 0.08f) : RowBg));
        Color rowBorder = selected ? Green : (entry.IsUnlocked ? new Color(tierColor.R, tierColor.G, tierColor.B, 0.55f) : Border);
        DrawRect(rect, rowBorder, false, selected ? 1.5f : 1f);
        if (selected)
        {
            DrawRect(new Rect2(rect.Position.X + 2f, rect.Position.Y + 2f, 3f, rect.Size.Y - 4f), Green);
        }

        bool hidden = AchievementText.IsHidden(entry);
        AchievementDefinition? definition = RewardCatalog.Get(entry.AchievementId);

        var glyphBox = new Rect2(rect.Position.X + 9f, rect.Position.Y + 11f, 34f, 34f);
        DrawRect(glyphBox, new Color(0.03f, 0.05f, 0.08f, 0.95f));
        DrawRect(glyphBox, entry.IsUnlocked ? tierColor : Border, false, 1f);
        DrawString(
            font,
            new Vector2(glyphBox.Position.X, glyphBox.Position.Y + 24f),
            hidden ? "?" : entry.Glyph,
            HorizontalAlignment.Center,
            glyphBox.Size.X,
            RowGlyphFontSize,
            entry.IsUnlocked ? tierColor : TextDim);

        float left = rect.Position.X + 52f;
        float rightColumnX = rect.Position.X + rect.Size.X - 148f;
        float leftWidth = Mathf.Max(80f, rightColumnX - left - 6f);

        string title = hidden ? "???" : entry.Title;
        DrawString(
            font,
            new Vector2(left, rect.Position.Y + 16f),
            RunUiFormat.FitSingleLine(font, title, leftWidth, RowTitleFontSize),
            HorizontalAlignment.Left,
            -1f,
            RowTitleFontSize,
            entry.IsUnlocked ? Green : TextMain);

        string criterion = hidden ? "???" : "Условие: " + (definition is null ? "—" : definition.Criterion);
        DrawString(
            font,
            new Vector2(left, rect.Position.Y + 29f),
            RunUiFormat.FitSingleLine(font, criterion, leftWidth, RowSmallFontSize),
            HorizontalAlignment.Left,
            -1f,
            RowSmallFontSize,
            hidden ? TextDim : Cyan);

        string description = hidden
            ? "???"
            : definition is null ? entry.Description : AchievementText.DisplayDescription(definition, entry.IsUnlocked);
        DrawString(
            font,
            new Vector2(left, rect.Position.Y + 41f),
            RunUiFormat.FitSingleLine(font, description, leftWidth, RowSmallFontSize),
            HorizontalAlignment.Left,
            -1f,
            RowSmallFontSize,
            hidden ? TextDim : TextMain);

        string reward = hidden
            ? "???"
            : definition is null ? "—" : AchievementText.DisplayReward(definition, entry.IsUnlocked);
        DrawString(
            font,
            new Vector2(left, rect.Position.Y + 53f),
            RunUiFormat.FitSingleLine(font, "Награда: " + reward, leftWidth, RowSmallFontSize),
            HorizontalAlignment.Left,
            -1f,
            RowSmallFontSize,
            entry.IsUnlocked ? Yellow : TextDim);

        string tier = AchievementText.TierGlyph(entry.Tier) + " " + AchievementText.TierName(entry.Tier);
        DrawString(
            font,
            new Vector2(rightColumnX, rect.Position.Y + 15f),
            RunUiFormat.FitSingleLine(font, tier, 140f, RowSmallFontSize),
            HorizontalAlignment.Right,
            140f,
            RowSmallFontSize,
            entry.IsUnlocked ? tierColor : TextDim);

        string progress = hidden ? "???" : AchievementText.FormatProgress(entry);
        DrawString(
            font,
            new Vector2(rightColumnX, rect.Position.Y + 30f),
            progress,
            HorizontalAlignment.Right,
            140f,
            10,
            entry.IsUnlocked ? Green : TextMain);

        string stamp = hidden ? "Секрет" : (entry.IsUnlocked ? AchievementText.FormatUnlockedStamp(entry) : "Закрыто");
        DrawString(
            font,
            new Vector2(rightColumnX, rect.Position.Y + 43f),
            RunUiFormat.FitSingleLine(font, stamp, 140f, RowSmallFontSize),
            HorizontalAlignment.Right,
            140f,
            RowSmallFontSize,
            entry.IsUnlocked ? Cyan : TextDim);

        if (!hidden && entry.IsUnlocked && definition is not null && IsActiveReward(definition.Reward))
        {
            DrawString(
                font,
                new Vector2(rightColumnX, rect.Position.Y + 55f),
                "АКТИВНО",
                HorizontalAlignment.Right,
                140f,
                RowSmallFontSize,
                Green);
        }

        // Сохраняем индекс строки в списке в имени узла не требуется; он передаётся в обработчик по rect.
        _ = listIndex;
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float x = panel.Position.X + 14f;
        float w = panel.Size.X - 28f;
        float baseline = panel.Position.Y + panel.Size.Y - 13f;
        bool cooling = _resetCooldown.IsActive;
        string hint;
        if (cooling)
        {
            string remaining = _resetCooldown.RemainingSeconds.ToString("0.0", CultureInfo.InvariantCulture);
            hint = $"УДЕРЖИВАЙТЕ «СБРОС» ({remaining} с) · отпустите — отмена";
        }
        else if (Controls.HintDevice == InputDeviceKind.KeyboardMouse)
        {
            hint = "W/S — выбор · A/D — вкладки · Enter — надеть/снять · PgUp/PgDn — листать · Esc — назад";
        }
        else
        {
            hint = "D-pad — выбор · LB/RB — вкладки · A — надеть/снять · PgUp/PgDn — листать · B — назад";
        }

        Rect2 resetRect = GetResetRect(panel);
        DrawString(
            font,
            new Vector2(x, baseline),
            RunUiFormat.FitSingleLine(font, hint, resetRect.Position.X - x - 8f, FooterFontSize),
            HorizontalAlignment.Left,
            -1f,
            FooterFontSize,
            cooling ? Red : TextDim);

        Color resetColor = cooling ? Red : (_hoveredReset ? Yellow : TextDim);
        DrawRect(resetRect, _hoveredReset || cooling ? new Color(0.12f, 0.03f, 0.03f, 0.9f) : RowBg);
        DrawRect(resetRect, resetColor, false, 1f);
        string resetLabel = cooling ? DangerButtonFx.BusyLabel("ДЕРЖИ", _resetCooldown.Percent) : "СБРОС";
        if (cooling)
        {
            DangerButtonFx.DrawCooldownFill(this, resetRect, _resetCooldown.Progress01, _animTime, Red);
        }

        DrawString(
            font,
            new Vector2(resetRect.Position.X + 2f, resetRect.Position.Y + 12f),
            RunUiFormat.FitSingleLine(font, resetLabel, resetRect.Size.X - 4f, FooterFontSize),
            HorizontalAlignment.Center,
            resetRect.Size.X - 4f,
            FooterFontSize,
            resetColor);
    }

    private void RefreshBoard(bool force)
    {
        int revision = Achievements.Revision;
        if (!force && revision == _revision && _board.TotalCount > 0)
        {
            return;
        }

        _revision = revision;
        _board = Achievements.BuildBoard();
        BuildTabs();
        RebuildVisible();
        ClampScroll();
    }

    private void BuildTabs()
    {
        if (_tabs.Count > 0)
        {
            return;
        }

        _tabs.Add((null, "Все"));
        IReadOnlyList<AchievementCategoryGroup> groups = AchievementText.Groups;
        for (int i = 0; i < groups.Count; i++)
        {
            _tabs.Add((groups[i], groups[i].Name));
        }
    }

    private List<(int Index, Rect2 Rect)> LayoutTabs(Font font, Rect2 panel)
    {
        var rects = new List<(int Index, Rect2 Rect)>();
        float x = panel.Position.X + 12f;
        float y = panel.Position.Y + 40f;
        float available = panel.Size.X - 24f;
        float gap = 4f;
        var widths = new float[_tabs.Count];
        float total = 0f;
        for (int i = 0; i < _tabs.Count; i++)
        {
            string label = TabLabel(i);
            float width = font.GetStringSize(label, HorizontalAlignment.Left, -1f, TabFontSize).X + 12f;
            widths[i] = Mathf.Max(36f, width);
            total += widths[i];
        }

        total += gap * Math.Max(0, _tabs.Count - 1);
        float scale = total > available ? available / total : 1f;
        float cursor = x;
        for (int i = 0; i < _tabs.Count; i++)
        {
            float width = Mathf.Max(24f, widths[i] * scale);
            float height = 21f;
            rects.Add((i, new Rect2(cursor, y, width, height)));
            cursor += width + (gap * scale);
        }

        return rects;
    }

    private string TabLabel(int tabIndex)
    {
        if (tabIndex < 0 || tabIndex >= _tabs.Count)
        {
            return string.Empty;
        }

        (AchievementCategoryGroup? group, string name) = _tabs[tabIndex];
        int unlocked = group is null
            ? AchievementText.CountUnlocked(_board.Entries)
            : AchievementText.CountUnlocked(_board.Entries, group);
        int total = group is null
            ? AchievementText.CountTotal(_board.Entries)
            : AchievementText.CountTotal(_board.Entries, group);
        return $"{name} {unlocked}/{total}";
    }

    private void RebuildVisible()
    {
        AchievementCategoryGroup? filter = _tabIndex > 0 && _tabIndex < _tabs.Count ? _tabs[_tabIndex].Group : null;
        IReadOnlyList<HonorBoardEntry> filtered = AchievementText.FilterByGroup(_board.Entries, filter);
        IReadOnlyList<HonorBoardEntry> sorted = AchievementText.Sort(filtered, AchievementSortMode.Catalog);
        _visible.Clear();
        for (int i = 0; i < sorted.Count; i++)
        {
            _visible.Add(sorted[i]);
        }

        if (_visible.Count == 0)
        {
            _selected = 0;
            _scrollRow = 0;
            return;
        }

        _selected = Math.Clamp(_selected, 0, _visible.Count - 1);
        ClampScroll();
    }

    private void ClampScroll()
    {
        int maxScroll = Math.Max(0, _visible.Count - VisibleRows);
        _scrollRow = Math.Clamp(_scrollRow, 0, maxScroll);
        if (_selected >= _visible.Count)
        {
            _selected = Math.Max(0, _visible.Count - 1);
        }

        if (_selected >= 0 && _visible.Count > 0)
        {
            if (_selected < _scrollRow)
            {
                _scrollRow = _selected;
            }
            else if (_selected >= _scrollRow + VisibleRows)
            {
                _scrollRow = _selected - VisibleRows + 1;
            }

            _scrollRow = Math.Clamp(_scrollRow, 0, maxScroll);
        }
    }

    private void MoveSelection(int delta)
    {
        if (_visible.Count == 0)
        {
            return;
        }

        int next = Math.Clamp(_selected + delta, 0, _visible.Count - 1);
        if (next == _selected)
        {
            return;
        }

        _selected = next;
        ClampScroll();
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
    }

    private void PageMove(int delta)
    {
        if (_visible.Count == 0)
        {
            return;
        }

        _selected = Math.Clamp(_selected + delta, 0, _visible.Count - 1);
        ClampScroll();
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
    }

    private void ScrollByRows(int rows)
    {
        if (_visible.Count == 0)
        {
            return;
        }

        int maxScroll = Math.Max(0, _visible.Count - VisibleRows);
        int next = Math.Clamp(_scrollRow + rows, 0, maxScroll);
        if (next == _scrollRow)
        {
            return;
        }

        _scrollRow = next;
        _selected = Math.Clamp(_selected, _scrollRow, Math.Min(_visible.Count - 1, _scrollRow + VisibleRows - 1));
        QueueRedraw();
    }

    private void ChangeTab(int delta)
    {
        BuildTabs();
        int next = ((_tabIndex + delta) % _tabs.Count + _tabs.Count) % _tabs.Count;
        if (next == _tabIndex)
        {
            return;
        }

        _tabIndex = next;
        _selected = 0;
        _scrollRow = 0;
        RebuildVisible();
        AudioDirector.PlayUi(UiCue.Click, -6f);
        QueueRedraw();
    }

    private void ActivateSelected()
    {
        if (_selected < 0 || _selected >= _visible.Count)
        {
            return;
        }

        HonorBoardEntry entry = _visible[_selected];
        if (!entry.IsUnlocked)
        {
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        AchievementDefinition? definition = RewardCatalog.Get(entry.AchievementId);
        if (definition is null || definition.Reward.Kind == RewardKind.Record)
        {
            AudioDirector.PlayUi(UiCue.Click, -8f);
            return;
        }

        RewardsSystem rewards = Achievements.Service.Rewards;
        bool changed;
        if (definition.Reward.Kind == RewardKind.Title)
        {
            bool active = rewards.ActiveTitleId == definition.Reward.Id;
            changed = rewards.TrySetActiveTitle(active ? null : definition.Reward.Id);
        }
        else
        {
            bool active = rewards.ActiveFrameId == definition.Reward.Id;
            changed = rewards.TrySetActiveFrame(active ? null : definition.Reward.Id);
        }

        if (!changed)
        {
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        Achievements.NotifyChanged();
        Achievements.SaveNow();
        AudioDirector.PlayUi(UiCue.Confirm, -3f);
        QueueRedraw();
    }

    private bool IsActiveReward(AchievementReward reward)
    {
        RewardsSystem rewards = Achievements.Service.Rewards;
        return reward.Kind switch
        {
            RewardKind.Title => rewards.ActiveTitleId == reward.Id,
            RewardKind.Frame => rewards.ActiveFrameId == reward.Id,
            _ => false,
        };
    }

    private void CompleteReset()
    {
        _resetCooldown.Cancel();
        _resetMouseHeld = false;
        _resetTouchHeld = false;
        Achievements.ResetAll();
        _revision = -1;
        RefreshBoard(force: true);
        _selected = 0;
        _scrollRow = 0;
        AudioDirector.PlayUi(UiCue.Back, -3f);
        QueueRedraw();
    }

    private void HandleTap(Vector2 position, bool touch, bool secondary)
    {
        Rect2 panel = GetPanelRect(GetViewportSize());
        if (GetCloseRect(panel).Grow(touch ? 8f : 4f).HasPoint(position))
        {
            CloseRequested?.Invoke();
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is not null)
        {
            List<(int Index, Rect2 Rect)> tabs = LayoutTabs(font, panel);
            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i].Rect.Grow(touch ? 6f : 2f).HasPoint(position))
                {
                    if (tabs[i].Index != _tabIndex)
                    {
                        _tabIndex = tabs[i].Index;
                        _selected = 0;
                        _scrollRow = 0;
                        RebuildVisible();
                        AudioDirector.PlayUi(UiCue.Click, -6f);
                        QueueRedraw();
                    }

                    return;
                }
            }
        }

        int row = HitTestRow(position);
        if (row >= 0)
        {
            if (row == _selected)
            {
                ActivateSelected();
            }
            else
            {
                _selected = row;
                ClampScroll();
                AudioDirector.PlayUi(UiCue.Hover, -6f);
                QueueRedraw();
            }
        }
    }

    private void UpdateHover(Vector2 position)
    {
        Rect2 panel = GetPanelRect(GetViewportSize());
        bool close = GetCloseRect(panel).Grow(2f).HasPoint(position);
        bool reset = GetResetRect(panel).Grow(2f).HasPoint(position);
        int row = HitTestRow(position);
        int tab = -1;
        Font? font = ThemeDB.FallbackFont;
        if (font is not null)
        {
            List<(int Index, Rect2 Rect)> tabs = LayoutTabs(font, panel);
            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i].Rect.HasPoint(position))
                {
                    tab = tabs[i].Index;
                    break;
                }
            }
        }

        if (close == _hoveredClose && reset == _hoveredReset && row == _hoveredRow && tab == _hoveredTab)
        {
            return;
        }

        _hoveredClose = close;
        _hoveredReset = reset;
        _hoveredRow = row;
        _hoveredTab = tab;
        if (row >= 0)
        {
            AudioDirector.PlayUi(UiCue.Hover, -8f);
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!Visible)
        {
            return false;
        }

        // UpdateHover — та же синхронизация, что и по движению мыши: вкладки, строка,
        // «×» и сброс подсвечиваются ровно тогда, когда по ним можно кликнуть.
        UpdateHover(localPosition);
        return _hoveredClose || _hoveredReset || _hoveredRow >= 0 || _hoveredTab >= 0;
    }

    private int HitTestRow(Vector2 position)
    {
        Rect2 panel = GetPanelRect(GetViewportSize());
        float listTop = panel.Position.Y + HeaderHeight + 4f;
        float rowX = panel.Position.X + 12f;
        float rowW = panel.Size.X - 34f;
        for (int i = 0; i < _visible.Count; i++)
        {
            int screenIndex = i - _scrollRow;
            if (screenIndex < 0 || screenIndex >= VisibleRows)
            {
                continue;
            }

            var rect = new Rect2(rowX, listTop + (screenIndex * RowStride), rowW, RowHeight);
            if (rect.HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private Vector2 GetViewportSize()
    {
        Vector2 size = Size;
        return size.X < 1f || size.Y < 1f ? new Vector2(640f, 480f) : size;
    }

    private static Rect2 GetPanelRect(Vector2 viewport)
    {
        float width = Mathf.Min(PanelMaxWidth, Mathf.Max(320f, viewport.X - 16f));
        float height = Mathf.Min(PanelMaxHeight, Mathf.Max(240f, viewport.Y - 12f));
        return new Rect2((viewport.X - width) * 0.5f, (viewport.Y - height) * 0.5f, width, height);
    }

    private static Rect2 GetCloseRect(Rect2 panel)
        => new(panel.Position.X + panel.Size.X - 34f, panel.Position.Y + 8f, 22f, 18f);

    private static Rect2 GetResetRect(Rect2 panel)
        => new(panel.Position.X + panel.Size.X - 90f, panel.Position.Y + panel.Size.Y - 25f, 76f, 17f);
}
