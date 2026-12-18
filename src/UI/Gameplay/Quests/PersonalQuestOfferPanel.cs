using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Quests;

/// <summary>
/// PS1-панель предложения личного поручения NPC (640×480): имя/роль/раса жителя, тема,
/// просьба, цель, награда, отношение, подарок и выбор «Принять / Отказаться».
/// </summary>
/// <remarks>
/// <para>
/// Автономный компонент для интеграции в диалог NPC/хаб/город/поселение: панель не вызывает
/// <see cref="QuestService"/> сама, а поднимает <see cref="Accepted"/> / <see cref="Declined"/>
/// с выбранным <see cref="QuestOffer"/>; хост передаёт его в адаптер
/// <see cref="QuestDialogAdapter"/> (или напрямую в <see cref="QuestService"/>) и обновляет журнал.
/// Так сохраняется правило «UI шлёт намерения, мир решает».
/// </para>
/// <para>
/// Управление: W/S, ↑/↓, ←/→ — выбор кнопки; Enter/Space/E — подтвердить; Esc/ПКМ — отказаться;
/// мышь — наведение/клик; тач — тап, долгий тап — закрыть без решения. Пока панель открыта,
/// ввод перехватывается в <c>_Input</c> и помечается обработанным.
/// </para>
/// </remarks>
public partial class PersonalQuestOfferPanel : Control, IUiHandTarget
{
    private const float PanelX = 18f;
    private const float PanelY = 168f;
    private const float PanelW = 604f;
    private const float PanelH = 300f;
    private const float ButtonHeight = 26f;
    private const float ButtonGap = 10f;
    private const float ButtonBottomInset = 32f;
    private const int TitleFont = 15;
    private const int NameFont = 13;
    private const int InfoFont = 10;
    private const int BodyFont = 11;
    private const int SmallFont = 9;
    private const int ButtonFont = 11;
    private const int MaxObjectiveLines = 3;

    private static readonly Color Violet = new(0.70f, 0.53f, 1.0f);

    private QuestOffer? _offer;
    private bool _isOpen;
    private int _selected;
    private int _hoveredButton = -1;
    private string _relationLabel = string.Empty;
    private string _rewardSummary = string.Empty;
    private ulong _openedFrame;
    private readonly PointerGestureTracker _touch = new();
    private readonly Rect2[] _buttonRects = new Rect2[2];

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущее предложение или <see langword="null"/>.</summary>
    public QuestOffer? Offer => _offer;

    /// <summary>Выбранная кнопка: 0 — принять, 1 — отказаться.</summary>
    public int SelectedOption => _selected;

    /// <summary>Игрок принял поручение.</summary>
    public event Action<QuestOffer>? Accepted;

    /// <summary>Игрок отказался от поручения.</summary>
    public event Action<QuestOffer>? Declined;

    /// <summary>Панель закрыта без решения (долгий тап/закрытие хостом).</summary>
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

    /// <summary>Открывает панель предложения личного поручения.</summary>
    /// <param name="offer">Предложение (с заполненными репликами NPC).</param>
    /// <param name="relationLabel">Необязательная подпись отношения, например «отношение: друг».</param>
    /// <param name="rewardSummary">Необязательная строка награды (если хост хочет свою).</param>
    public void Open(QuestOffer offer, string? relationLabel = null, string? rewardSummary = null)
    {
        ArgumentNullException.ThrowIfNull(offer);
        _offer = offer.Clone();
        _offer.Normalize();
        _relationLabel = relationLabel ?? string.Empty;
        _rewardSummary = rewardSummary ?? string.Empty;
        _selected = 0;
        _hoveredButton = -1;
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        _touch.Reset();
        RebuildButtonRects();
        Visible = true;
        AudioDirector.PlayUi(UiCue.PanelOpen);
        QueueRedraw();
    }

    /// <summary>Закрывает панель без события решения.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _offer = null;
        _hoveredButton = -1;
        _touch.Reset();
        AudioDirector.PlayUi(UiCue.PanelClose);
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Подтверждает принятие предложения.</summary>
    public bool Accept()
    {
        if (!_isOpen || _offer is null)
        {
            return false;
        }

        QuestOffer offer = _offer;
        _isOpen = false;
        Visible = false;
        _offer = null;
        _touch.Reset();
        AudioDirector.PlayUi(UiCue.Confirm);
        QueueRedraw();
        Accepted?.Invoke(offer);
        return true;
    }

    /// <summary>Отклоняет предложение.</summary>
    public bool Decline()
    {
        if (!_isOpen || _offer is null)
        {
            return false;
        }

        QuestOffer offer = _offer;
        _isOpen = false;
        Visible = false;
        _offer = null;
        _touch.Reset();
        AudioDirector.PlayUi(UiCue.Back);
        QueueRedraw();
        Declined?.Invoke(offer);
        return true;
    }

    /// <summary>Переключает выбранную кнопку.</summary>
    /// <param name="index">0 — принять, 1 — отказаться.</param>
    public void SelectOption(int index)
    {
        int clamped = Math.Clamp(index, 0, 1);
        if (clamped == _selected)
        {
            return;
        }

        _selected = clamped;
        AudioDirector.PlayUi(UiCue.Hover, -8f);
        QueueRedraw();
    }

    /// <summary>Подтверждает текущий выбор.</summary>
    public void Confirm()
    {
        if (_selected == 0)
        {
            Accept();
        }
        else
        {
            Decline();
        }
    }

    /// <summary>Обрабатывает действие роутера.</summary>
    /// <param name="action">Действие.</param>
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
                Decline();
                return;
            case InputAction.UiLeft:
            case InputAction.UiUp:
            case InputAction.UiTabPrev:
                SelectOption(0);
                return;
            case InputAction.UiRight:
            case InputAction.UiDown:
            case InputAction.UiTabNext:
                SelectOption(1);
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                Confirm();
                return;
        }
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок.</summary>
    /// <param name="key">Клавиша Godot.</param>
    public void HandleKey(Key key)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape:
                Decline();
                return;
            case Key.Left:
            case Key.Up:
            case Key.A:
            case Key.W:
                SelectOption(0);
                return;
            case Key.Right:
            case Key.Down:
            case Key.D:
            case Key.S:
                SelectOption(1);
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.E:
                Confirm();
                return;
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

        if (Controls.RepeatPressed(InputAction.UiDown) || Controls.RepeatPressed(InputAction.UiRight))
        {
            SelectOption(1);
        }
        else if (Controls.RepeatPressed(InputAction.UiUp) || Controls.RepeatPressed(InputAction.UiLeft))
        {
            SelectOption(0);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            Confirm();
        }
        else if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            Decline();
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            Close();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            return;
        }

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
            Vector2 local = PointerGestureTracker.ToLocal(this, motion.Position);
            int hovered = HitTestButton(local);
            if (hovered != _hoveredButton)
            {
                _hoveredButton = hovered;
                if (hovered >= 0)
                {
                    SelectOption(hovered);
                }

                QueueRedraw();
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleClick(local);
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.Right)
            {
                Decline();
                ConsumeInput();
                return;
            }
        }

        if (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _offer is null)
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
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), RunUiFormat.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, RunUiFormat.PanelBg);
        DrawRect(panel, Violet, false, 2f);
        DrawRect(panel, RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.55f), false, 1f);
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), RunUiFormat.DimBorder, false, 1f);

        QuestOffer offer = _offer;
        QuestDefinition definition = offer.Definition;
        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;
        float left = x + 14f;
        float textWidth = w - 28f;

        DrawString(font, new Vector2(left, y + 24f), "ЛИЧНОЕ ПОРУЧЕНИЕ", HorizontalAlignment.Left, -1f, TitleFont, RunUiFormat.Green);

        string npcName = string.IsNullOrEmpty(offer.IssuerNpcName)
            ? (string.IsNullOrEmpty(definition.IssuerNpcName) ? "Житель" : definition.IssuerNpcName)
            : offer.IssuerNpcName;
        string role = offer.IssuerArchetype is { } archetype ? NpcCatalog.GetArchetype(archetype).Title : "житель";
        string header = npcName + " · " + role;
        if (!string.IsNullOrEmpty(offer.IssuerRaceName))
        {
            header += " · " + offer.IssuerRaceName;
        }

        if (!string.IsNullOrEmpty(offer.LocationName))
        {
            header += " · " + offer.LocationName;
        }

        DrawString(font, new Vector2(left, y + 42f), RunUiFormat.FitSingleLine(font, header, textWidth - 130f, NameFont), HorizontalAlignment.Left, -1f, NameFont, RunUiFormat.TextMain);
        string theme = offer.Theme is { } t ? QuestEnumText.ThemeTitle(t) : "поручение";
        DrawString(font, new Vector2(x + w - 190f, y + 42f), "Тема: " + theme, HorizontalAlignment.Right, 176f, InfoFont, Violet);
        DrawLine(new Vector2(left - 4f, y + 50f), new Vector2(left + textWidth + 4f, y + 50f), RunUiFormat.DimBorder, 1f);

        float line = y + 68f;
        string request = offer.RequestLine.Length > 0 ? offer.RequestLine : definition.IntroLine;
        if (request.Length > 0)
        {
            string fitted = RunUiFormat.FitSingleLine(font, "«" + request + "»", textWidth, BodyFont);
            DrawString(font, new Vector2(left, line), fitted, HorizontalAlignment.Left, -1f, BodyFont, RunUiFormat.TextMain);
            line += 16f;
        }

        string description = definition.Description.Length > 0 ? definition.Description : definition.Summary;
        if (description.Length > 0)
        {
            string fitted = RunUiFormat.FitSingleLine(font, description, textWidth, BodyFont);
            DrawString(font, new Vector2(left, line), fitted, HorizontalAlignment.Left, -1f, BodyFont, RunUiFormat.TextDim);
            line += 15f;
        }

        line += 2f;
        string objectivesHeader = definition.DeadlineSeconds > 0.0
            ? "ЦЕЛИ · срок " + QuestDeadline.FormatSpan(definition.DeadlineSeconds) + ":"
            : "ЦЕЛИ:";
        DrawString(font, new Vector2(left, line), objectivesHeader, HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.Cyan);
        line += 12f;
        int shown = 0;
        if (definition.Objectives is not null)
        {
            for (int i = 0; i < definition.Objectives.Count && shown < MaxObjectiveLines; i++)
            {
                QuestObjectiveDefinition objective = definition.Objectives[i];
                string text = (objective.Optional ? "◇ " : "• ") + objective.Description
                    + (objective.RequiredCount > 1 ? " ×" + objective.RequiredCount : string.Empty)
                    + (objective.Optional ? " (необяз.)" : string.Empty);
                DrawString(font, new Vector2(left, line), RunUiFormat.FitSingleLine(font, text, textWidth, SmallFont), HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.TextMain);
                line += 11f;
                shown++;
            }
        }

        float rewardY = y + PanelH - ButtonBottomInset - 56f;
        DrawLine(new Vector2(left - 4f, rewardY - 10f), new Vector2(left + textWidth + 4f, rewardY - 10f), RunUiFormat.DimBorder, 1f);
        string reward = string.IsNullOrEmpty(_rewardSummary) ? definition.Rewards.Describe() : _rewardSummary;
        DrawString(font, new Vector2(left, rewardY), RunUiFormat.FitSingleLine(font, "Награда: " + reward, textWidth, InfoFont), HorizontalAlignment.Left, -1f, InfoFont, RunUiFormat.Yellow);
        string relation = _relationLabel.Length > 0
            ? "Отношение: " + _relationLabel
            : "Отношение: " + (definition.Rewards.RelationDelta >= 0 ? "+" : string.Empty) + definition.Rewards.RelationDelta;
        string risk = "Риск: " + QuestEnumText.RiskTitle(definition.Risk) + " · Провал: " + definition.Penalty.Describe();
        DrawString(font, new Vector2(left, rewardY + 13f), RunUiFormat.FitSingleLine(font, relation + " · " + risk, textWidth, SmallFont), HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.Cyan);
        string thankPreview = offer.ReturnLine.Length > 0 ? "Возврат: " + offer.ReturnLine : "Возврат к NPC с отчётом";
        DrawString(font, new Vector2(left, rewardY + 25f), RunUiFormat.FitSingleLine(font, thankPreview, textWidth, SmallFont), HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.TextDim);

        RebuildButtonRects();
        for (int i = 0; i < 2; i++)
        {
            bool selected = i == _selected;
            bool hovered = i == _hoveredButton;
            Rect2 rect = _buttonRects[i];
            Color bg = i == 0
                ? (selected ? new Color(0.08f, 0.16f, 0.09f, 0.96f) : new Color(0.03f, 0.06f, 0.04f, 0.9f))
                : (selected ? new Color(0.14f, 0.08f, 0.07f, 0.96f) : new Color(0.05f, 0.035f, 0.035f, 0.9f));
            DrawRect(rect, bg);
            DrawRect(rect, selected || hovered ? (i == 0 ? RunUiFormat.Green : RunUiFormat.Yellow) : RunUiFormat.DimBorder, false, selected ? 2f : 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X + 4f, rect.Position.Y + 17f),
                i == 0 ? "ПРИНЯТЬ" : "ОТКАЗАТЬСЯ",
                HorizontalAlignment.Center,
                rect.Size.X - 8f,
                ButtonFont,
                selected ? (i == 0 ? RunUiFormat.Green : RunUiFormat.Yellow) : RunUiFormat.TextDim);
        }

        DrawString(
            font,
            new Vector2(left, y + PanelH - 9f),
            RunUiFormat.FitSingleLine(font, "W/S или ←/→ — выбор · Enter/Space/E — подтвердить · Esc/ПКМ — отказаться · долгий тап — закрыть", textWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, localPosition);
        return HitTestButton(local) >= 0;
    }

    private void RebuildButtonRects()
    {
        float w = PanelW - 28f;
        float buttonWidth = (w - ButtonGap) * 0.5f;
        float y = PanelY + PanelH - ButtonBottomInset - ButtonHeight - 8f;
        _buttonRects[0] = new Rect2(PanelX + 14f, y, buttonWidth, ButtonHeight);
        _buttonRects[1] = new Rect2(PanelX + 14f + buttonWidth + ButtonGap, y, buttonWidth, ButtonHeight);
    }

    private void HandleClick(Vector2 position)
    {
        int hit = HitTestButton(position);
        if (hit < 0)
        {
            return;
        }

        SelectOption(hit);
        Confirm();
    }

    private int HitTestButton(Vector2 position)
    {
        RebuildButtonRects();
        for (int i = 0; i < _buttonRects.Length; i++)
        {
            if (_buttonRects[i].HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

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
}
