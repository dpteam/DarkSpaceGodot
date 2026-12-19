using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Input;
using DarkSpace.Core.Population;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Панель населения населённого места в PS1-стиле (логическая сетка 640×480):
/// список NPC с фильтрами по расе/кварталу/роли/этажу, карточка выбранного NPC
/// (раса, имя, роль, квартал, язык, голос, отношение, расписание, реплика, внешность).
/// </summary>
/// <remarks>
/// <para>
/// Чистая логика списка/фильтров/выбора живёт в <see cref="PopulationRosterModel"/> и
/// тестируется без движка; панель лишь рисует её через <see cref="ThemeDB.FallbackFont"/> и
/// передаёт события <see cref="MemberConfirmed"/> / <see cref="Closed"/>. Внешних ассетов нет,
/// мини-портрет NPC рисуется процедурно по <see cref="PopulationAppearance"/>.
/// </para>
/// <para>
/// Управление: <c>W/S</c> или <c>↑/↓</c> — выбор NPC; <c>A/D</c> или <c>←/→</c> — значение фильтра;
/// <c>F</c> (или <c>Tab</c>/<c>Shift+Tab</c>, <c>Q</c>) — раздел фильтра (все/раса/квартал/роль/этаж);
/// <c>G</c> — следующее значение; <c>T</c> — переключить этаж; <c>V</c> — сбросить фильтр;
/// <c>PgUp/PgDn</c> — прокрутка; <c>Enter/Space/E</c> — подтвердить выбор; <c>Esc</c>/ПКМ — закрыть.
/// Мышь: клик по строкам и чипам фильтра, колесо — прокрутка. Тач: тап по строке/чипу, долгий тап — назад.
/// Геймпад: D-pad/Stick — выбор и значение фильтра, плечи (Tab/Shift+Tab) — раздел, Confirm — выбрать,
/// Back/B — закрыть, PageUp/PageDown — прокрутка.
/// </para>
/// </remarks>
public partial class PopulationRosterPanel : Control
{
    private const float PanelX = 10f;
    private const float PanelY = 8f;
    private const float PanelW = 620f;
    private const float PanelH = 464f;
    private const float ListX = 20f;
    private const float ListY = 72f;
    private const float ListW = 270f;
    private const float RowH = 34f;
    private const float CardX = 298f;
    private const float CardY = 72f;
    private const float CardW = 322f;
    private const float CardH = 352f;
    private const int VisibleRows = 10;
    private const int MaxMembersForPanel = 96;
    private const int TitleFont = 13;
    private const int SmallFont = 9;
    private const int BodyFont = 10;

    private static readonly Rect2 DimensionChip = new(20f, 40f, 148f, 24f);
    private static readonly Rect2 ValueChip = new(174f, 40f, 228f, 24f);
    private static readonly Rect2 FloorChip = new(408f, 40f, 212f, 24f);

    private readonly PointerGestureTracker _touch = new();
    private PopulationPlan? _plan;
    private PopulationRosterModel? _model;
    private Action? _onClosed;
    private bool _isOpen;
    private int _scrollTop;
    private ulong _openedFrame;

    /// <summary>Панель открыта (в том числе горячей клавишей <c>P</c>).</summary>
    public event Action? Opened;

    /// <summary>Панель закрыта (<c>Esc</c>, ПКМ, долгий тап, Back или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Игрок подтвердил выбор NPC (<c>Enter/Space/E</c>, Confirm, клик по строке).</summary>
    public event Action<NpcPopulationMember>? MemberConfirmed;

    /// <summary>Текущий выбранный NPC изменился (или стал <see langword="null"/> при пустом фильтре).</summary>
    public event Action<NpcPopulationMember?>? SelectionChanged;

    /// <summary>Открыта ли панель.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущая модель списка/фильтров (или <see langword="null"/>, если закрыта).</summary>
    public PopulationRosterModel? Model => _model;

    /// <summary>Выбранный NPC или <see langword="null"/>.</summary>
    public NpcPopulationMember? SelectedMember => _model?.SelectedMember;

    /// <summary>Текущее измерение фильтра.</summary>
    public PopulationFilterDimension FilterDimension => _model?.FilterDimension ?? PopulationFilterDimension.All;

    /// <summary>Подпись текущего фильтра.</summary>
    public string FilterLabel => _model?.FilterLabel ?? "все";

    /// <summary>Число NPC после фильтра.</summary>
    public int VisibleCount => _model?.VisibleCount ?? 0;

    /// <summary>Верхняя позиция окна списка.</summary>
    public int ScrollTop => _scrollTop;

    /// <summary>
    /// Закрытая панель перехватывает клавишу <c>P</c> (и RB на геймпаде), если заданы
    /// <see cref="PlanProvider"/> и <see cref="CanOpenShortcut"/>; контроллер хаба подписывается
    /// на <see cref="Opened"/>/<see cref="Closed"/>, чтобы заблокировать ввод 3D-хаба.
    /// </summary>
    public bool HandleShortcut { get; set; }

    /// <summary>Поставщик плана населения для открытия горячей клавишей.</summary>
    public Func<PopulationPlan?>? PlanProvider { get; set; }

    /// <summary>Поставщик кэшированной модели списка (необязательно).</summary>
    public Func<PopulationPlan, PopulationRosterModel>? RosterProvider { get; set; }

    /// <summary>Разрешено ли открывать панель с клавиатуры/геймпада (проверка модалок хаба).</summary>
    public Func<bool>? CanOpenShortcut { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Открывает панель по плану населения (модель строится по первым 96 слотам).</summary>
    /// <param name="plan">План населения.</param>
    /// <param name="model">Готовая модель (необязательно).</param>
    /// <param name="onClosed">Колбэк после <see cref="Closed"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public void Open(PopulationPlan plan, PopulationRosterModel? model = null, Action? onClosed = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        _plan = plan;
        _model = model ?? RosterProvider?.Invoke(plan) ?? PopulationRosterModel.ForPlan(plan, MaxMembersForPanel);
        _scrollTop = 0;
        _onClosed = onClosed;
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        _touch.Reset();
        _scrollTop = _model.EnsureVisible(0, VisibleRows);
        Visible = true;
        QueueRedraw();
        Opened?.Invoke();
    }

    /// <summary>Открывает панель по готовой модели.</summary>
    /// <param name="model">Модель списка населения.</param>
    /// <param name="onClosed">Колбэк после <see cref="Closed"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public void Open(PopulationRosterModel model, Action? onClosed = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        Open(model.Plan, model, onClosed);
    }

    /// <summary>Закрывает панель и вызывает <see cref="Closed"/> и колбэк ровно один раз.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _model = null;
        _plan = null;
        _scrollTop = 0;
        _touch.Reset();
        Action? callback = _onClosed;
        _onClosed = null;
        QueueRedraw();
        Closed?.Invoke();
        callback?.Invoke();
    }

    /// <summary>Переводит выбор на следующего NPC (по кругу).</summary>
    public void SelectNext()
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        _model.SelectNext();
        AfterSelectionChanged();
    }

    /// <summary>Переводит выбор на предыдущего NPC (по кругу).</summary>
    public void SelectPrevious()
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        _model.SelectPrevious();
        AfterSelectionChanged();
    }

    /// <summary>Переключает измерение фильтра по кругу.</summary>
    /// <param name="step">Шаг (+1 или −1).</param>
    public void CycleDimension(int step)
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        _model.CycleDimension(step);
        AfterFilterChanged();
    }

    /// <summary>Переключает значение текущего фильтра по кругу.</summary>
    /// <param name="step">Шаг (+1 или −1).</param>
    public void CycleFilterValue(int step)
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        _model.CycleFilterValue(step);
        AfterFilterChanged();
    }

    /// <summary>Переключает фильтр этажа/слоя (или его значение).</summary>
    public void CycleFloor()
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        if (_model.FilterDimension != PopulationFilterDimension.Floor)
        {
            IReadOnlyList<PopulationRosterFilterOption> options = _model.OptionsFor(PopulationFilterDimension.Floor);
            _model.SetFilter(PopulationFilterDimension.Floor, options.Count > 0 ? options[0].Key : -1);
        }
        else
        {
            _model.CycleFilterValue(1);
        }

        AfterFilterChanged();
    }

    /// <summary>Сбрасывает фильтр в «все».</summary>
    public void ResetFilter()
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        _model.ResetFilter();
        AfterFilterChanged();
    }

    /// <summary>Подтверждает выбранного NPC и поднимает <see cref="MemberConfirmed"/>.</summary>
    public void ConfirmSelected()
    {
        if (!_isOpen || _model?.SelectedMember is not { } member)
        {
            return;
        }

        MemberConfirmed?.Invoke(member);
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок.</summary>
    /// <param name="key">Клавиша Godot.</param>
    public void HandleKey(Key key)
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape:
            case Key.P:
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
            case Key.Left:
            case Key.A:
                CycleFilterValue(-1);
                return;
            case Key.Right:
            case Key.D:
                CycleFilterValue(1);
                return;
            case Key.Tab:
            case Key.F:
                CycleDimension(1);
                return;
            case Key.Q:
                CycleDimension(-1);
                return;
            case Key.G:
                CycleFilterValue(1);
                return;
            case Key.T:
                CycleFloor();
                return;
            case Key.V:
                ResetFilter();
                return;
            case Key.Pageup:
                MoveSelection(-VisibleRows);
                return;
            case Key.Pagedown:
                MoveSelection(VisibleRows);
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.E:
                ConfirmSelected();
                return;
        }
    }

    /// <summary>Обрабатывает каноническое действие роутера (клавиатура/геймпад).</summary>
    /// <param name="action">Действие ввода.</param>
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
            case InputAction.UiLeft:
                CycleFilterValue(-1);
                return;
            case InputAction.UiRight:
                CycleFilterValue(1);
                return;
            case InputAction.UiTabPrev:
                CycleDimension(-1);
                return;
            case InputAction.UiTabNext:
                CycleDimension(1);
                return;
            case InputAction.UiPageUp:
                MoveSelection(-VisibleRows);
                return;
            case InputAction.UiPageDown:
                MoveSelection(VisibleRows);
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                ConfirmSelected();
                return;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            PollGamepadShortcut();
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
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            if (HandleShortcut && @event is InputEventKey shortcutKey
                && shortcutKey.Pressed && !shortcutKey.Echo
                && (shortcutKey.Keycode == Key.P || shortcutKey.PhysicalKeycode == Key.P)
                && (CanOpenShortcut is null || CanOpenShortcut()))
            {
                PopulationPlan? plan = PlanProvider?.Invoke();
                if (plan is not null)
                {
                    Open(plan);
                    GetViewport()?.SetInputAsHandled();
                }
            }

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
            int hovered = HitTestRow(PointerGestureTracker.ToLocal(this, motion.Position));
            if (hovered >= 0 && _model is not null && hovered != _model.SelectedIndex)
            {
                _model.Select(hovered);
                _scrollTop = _model.EnsureVisible(_scrollTop, VisibleRows);
                QueueRedraw();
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
                return;
            }

            if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.WheelUp)
            {
                MoveSelection(-1);
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.WheelDown)
            {
                MoveSelection(1);
                ConsumeInput();
                return;
            }
        }

        if (@event is InputEventKey { Pressed: true, Echo: false } keyEvent)
        {
            Key code = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
            if (code is Key.F or Key.Q or Key.G or Key.T or Key.V or Key.P)
            {
                HandleKey(code);
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _model is null || _plan is null)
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

        DrawRect(new Rect2(Vector2.Zero, size), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Cyan, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            StationHubUiTheme.WithAlpha(StationHubUiTheme.Green, 0.35f),
            false,
            1f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(5f, 5f), panel.Size - new Vector2(10f, 10f)),
            StationHubUiTheme.DimBorder,
            false,
            1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;

        string title = StationHubUiTheme.FitSingleLine(font, "НАСЕЛЕНИЕ · " + _plan.SiteName, w - 250f, TitleFont);
        DrawString(font, new Vector2(x + 14f, y + 22f), title, HorizontalAlignment.Left, w - 250f, TitleFont, StationHubUiTheme.Green);
        string stats = string.Create(
            CultureInfo.InvariantCulture,
            $"рас {_plan.Races.Count} · кварталов {_plan.Districts.Count} · жителей {_plan.ResidentCount}");
        DrawString(font, new Vector2(x + w - 226f, y + 21f), stats, HorizontalAlignment.Right, 214f, SmallFont, StationHubUiTheme.Cyan);
        DrawLine(new Vector2(x + 10f, y + 30f), new Vector2(x + w - 10f, y + 30f), StationHubUiTheme.DimBorder, 1f);

        DrawChip(font, DimensionChip, "РАЗДЕЛ: " + DimensionLabel(_model.FilterDimension), _model.FilterDimension != PopulationFilterDimension.All, StationHubUiTheme.Cyan);
        DrawChip(font, ValueChip, "ЗНАЧЕНИЕ: " + _model.FilterLabel, _model.FilterKey >= 0, StationHubUiTheme.Green);
        string floorText = _model.FilterDimension == PopulationFilterDimension.Floor && _model.FilterKey >= 0
            ? "ЭТАЖ: " + (_model.FilterKey + 1).ToString(CultureInfo.InvariantCulture)
            : "ЭТАЖ: все";
        DrawChip(font, FloorChip, floorText, _model.FilterDimension == PopulationFilterDimension.Floor, StationHubUiTheme.Orange);

        DrawList(font);
        DrawCard(font);

        string footer = "W/S — выбор · A/D — фильтр · F — раздел · G — значение · T — этаж · V — сброс · Enter — диалог · P/Esc — закрыть";
        DrawString(
            font,
            new Vector2(x + 14f, y + 456f),
            StationHubUiTheme.FitSingleLine(font, footer, w - 28f, SmallFont),
            HorizontalAlignment.Left,
            w - 28f,
            SmallFont,
            StationHubUiTheme.TextDim);
    }

    private void DrawChip(Font font, Rect2 rect, string text, bool active, Color accent)
    {
        DrawRect(rect, active ? StationHubUiTheme.Highlight : StationHubUiTheme.ChoiceBg);
        DrawRect(rect, active ? accent : StationHubUiTheme.DimBorder, false, active ? 1.5f : 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 6f, rect.Position.Y + 16f),
            StationHubUiTheme.FitSingleLine(font, text, rect.Size.X - 12f, SmallFont),
            HorizontalAlignment.Left,
            rect.Size.X - 12f,
            SmallFont,
            active ? accent : StationHubUiTheme.TextDim);
    }

    private void DrawList(Font font)
    {
        var listRect = new Rect2(ListX, ListY, ListW, 348f);
        DrawRect(listRect, StationHubUiTheme.InsetBg);
        DrawRect(listRect, StationHubUiTheme.DimBorder, false, 1f);
        if (_model is null)
        {
            return;
        }

        IReadOnlyList<NpcPopulationMember> visible = _model.VisibleMembers;
        if (visible.Count == 0)
        {
            DrawString(
                font,
                new Vector2(ListX + 10f, ListY + 24f),
                "Нет NPC под фильтром",
                HorizontalAlignment.Left,
                ListW - 20f,
                BodyFont,
                StationHubUiTheme.TextDim);
            return;
        }

        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _scrollTop + row;
            if (index >= visible.Count)
            {
                break;
            }

            NpcPopulationMember member = visible[index];
            var rect = new Rect2(ListX + 3f, ListY + 4f + (row * RowH), ListW - 6f, RowH - 2f);
            bool selected = index == _model.SelectedIndex;
            if (selected)
            {
                DrawRect(rect, StationHubUiTheme.Highlight);
                DrawRect(new Rect2(rect.Position, new Vector2(3f, rect.Size.Y)), StationHubUiTheme.Green);
                DrawRect(rect, StationHubUiTheme.Green, false, 1f);
            }

            string marker = member.IsNotable ? "◆ " : member.IsHostile ? "! " : string.Empty;
            string line1 = marker + member.Name + " · " + member.RaceLabel;
            string line2 = member.RoleTitle + " · " + member.DistrictName;
            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 13f),
                StationHubUiTheme.FitSingleLine(font, line1, rect.Size.X - 12f, BodyFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12f,
                BodyFont,
                selected ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);
            DrawString(
                font,
                new Vector2(rect.Position.X + 8f, rect.Position.Y + 26f),
                StationHubUiTheme.FitSingleLine(font, line2, rect.Size.X - 12f, SmallFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12f,
                SmallFont,
                member.IsNotable ? StationHubUiTheme.Orange : StationHubUiTheme.Cyan);
        }

        if (visible.Count > VisibleRows)
        {
            string counter = string.Create(
                CultureInfo.InvariantCulture,
                $"{_model.SelectedIndex + 1}/{visible.Count}");
            DrawString(
                font,
                new Vector2(ListX + ListW - 58f, ListY + 348f - 6f),
                counter,
                HorizontalAlignment.Right,
                52f,
                SmallFont,
                StationHubUiTheme.TextDim);
        }
    }

    private void DrawCard(Font font)
    {
        if (_model is null)
        {
            return;
        }

        var cardRect = new Rect2(CardX, CardY, CardW, CardH);
        NpcPopulationMember? member = _model.SelectedMember;
        if (member is null)
        {
            DrawRect(cardRect, StationHubUiTheme.InsetBg);
            DrawRect(cardRect, StationHubUiTheme.DimBorder, false, 1f);
            DrawString(
                font,
                new Vector2(CardX + 14f, CardY + 30f),
                "Выберите NPC в списке",
                HorizontalAlignment.Left,
                CardW - 28f,
                BodyFont,
                StationHubUiTheme.TextDim);
            return;
        }

        Color accent = StationHubUiTheme.ToColor(member.Appearance.AccentRgb);
        DrawRect(cardRect, StationHubUiTheme.InsetBg);
        DrawRect(cardRect, accent, false, 1.5f);
        DrawMiniPortrait(new Rect2(CardX + 10f, CardY + 10f, 42f, 42f), member);

        float tx = CardX + 60f;
        float tw = CardW - 70f;
        DrawString(
            font,
            new Vector2(tx, CardY + 23f),
            StationHubUiTheme.FitSingleLine(font, member.Name, tw, TitleFont),
            HorizontalAlignment.Left,
            tw,
            TitleFont,
            accent.Lerp(StationHubUiTheme.TextMain, 0.25f));
        string raceRole = member.RaceLabel + " · " + member.RoleTitle;
        DrawString(
            font,
            new Vector2(tx, CardY + 38f),
            StationHubUiTheme.FitSingleLine(font, raceRole, tw, BodyFont),
            HorizontalAlignment.Left,
            tw,
            BodyFont,
            StationHubUiTheme.Cyan);
        string place = string.Create(
            CultureInfo.InvariantCulture,
            $"{member.DistrictName} · эт. {member.Floor + 1} · {member.FactionName}");
        DrawString(
            font,
            new Vector2(tx, CardY + 52f),
            StationHubUiTheme.FitSingleLine(font, place, tw, SmallFont),
            HorizontalAlignment.Left,
            tw,
            SmallFont,
            StationHubUiTheme.TextDim);
        DrawLine(new Vector2(CardX + 10f, CardY + 60f), new Vector2(CardX + CardW - 10f, CardY + 60f), StationHubUiTheme.DimBorder, 1f);

        float ix = CardX + 10f;
        float iw = CardW - 20f;
        string appearance1 = $"Внешность: {AppearanceLine(member)}";
        DrawString(
            font,
            new Vector2(ix, CardY + 74f),
            StationHubUiTheme.FitSingleLine(font, appearance1, iw, SmallFont),
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            StationHubUiTheme.Cyan);
        string appearance2 = "Аксессуары: " + string.Join(", ", member.Appearance.Accessories);
        DrawString(
            font,
            new Vector2(ix, CardY + 87f),
            StationHubUiTheme.FitSingleLine(font, appearance2, iw, SmallFont),
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            StationHubUiTheme.TextDim);
        DrawLine(new Vector2(ix, CardY + 94f), new Vector2(ix + iw, CardY + 94f), StationHubUiTheme.DimBorder, 1f);

        DrawString(font, new Vector2(ix, CardY + 109f), "ОТНОШЕНИЕ И ЯЗЫК", HorizontalAlignment.Left, iw, 8, StationHubUiTheme.TextDim);
        string relation = string.Create(
            CultureInfo.InvariantCulture,
            $"{PopulationCatalog.AttitudeLabel(member.PlayerAttitude)} ({member.PlayerStanding}) · {member.RaceName} · {member.LanguageName}");
        DrawString(
            font,
            new Vector2(ix, CardY + 122f),
            StationHubUiTheme.FitSingleLine(font, relation, iw, SmallFont),
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            StationHubUiTheme.Green);
        string voice = "Голос: " + member.Voice.Description + " · " + (member.SpeaksCommon ? "общий язык" : "нужен переводчик");
        DrawString(
            font,
            new Vector2(ix, CardY + 135f),
            StationHubUiTheme.FitSingleLine(font, voice, iw, SmallFont),
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            StationHubUiTheme.TextDim);

        DrawString(font, new Vector2(ix, CardY + 153f), "РЕПЛИКА", HorizontalAlignment.Left, iw, 8, StationHubUiTheme.TextDim);
        string line = member.Greeting + (member.Lines.Count > 0 ? " " + member.Lines[0] : string.Empty);
        DrawMultilineString(
            font,
            new Vector2(ix, CardY + 166f),
            line,
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            3,
            StationHubUiTheme.TextMain);

        DrawString(font, new Vector2(ix, CardY + 210f), "РАСПИСАНИЕ", HorizontalAlignment.Left, iw, 8, StationHubUiTheme.TextDim);
        int shown = Math.Min(2, member.Schedule.Count);
        for (int i = 0; i < shown; i++)
        {
            PopulationScheduleEntry entry = member.Schedule[i];
            string scheduleLine = string.Create(
                CultureInfo.InvariantCulture,
                $"{entry.HourStart:00}:00–{entry.HourEnd:00}:00 {entry.Activity} · {entry.PlaceName}");
            DrawString(
                font,
                new Vector2(ix, CardY + 223f + (i * 12f)),
                StationHubUiTheme.FitSingleLine(font, scheduleLine, iw, SmallFont),
                HorizontalAlignment.Left,
                iw,
                SmallFont,
                StationHubUiTheme.Cyan);
        }

        DrawString(font, new Vector2(ix, CardY + 253f), "СЛУХИ", HorizontalAlignment.Left, iw, 8, StationHubUiTheme.TextDim);
        string rumor = member.Rumors.Count > 0 ? member.Rumors[0] : member.ServiceNote;
        DrawMultilineString(
            font,
            new Vector2(ix, CardY + 266f),
            rumor,
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            2,
            StationHubUiTheme.TextMain);

        DrawString(font, new Vector2(ix, CardY + 298f), "УСЛУГИ / ТЕМЫ", HorizontalAlignment.Left, iw, 8, StationHubUiTheme.TextDim);
        string services = ServicesLine(member);
        DrawString(
            font,
            new Vector2(ix, CardY + 311f),
            StationHubUiTheme.FitSingleLine(font, services, iw, SmallFont),
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            StationHubUiTheme.Orange);
        DrawMultilineString(
            font,
            new Vector2(ix, CardY + 324f),
            member.ServiceNote,
            HorizontalAlignment.Left,
            iw,
            SmallFont,
            2,
            StationHubUiTheme.TextDim);
    }

    private void DrawMiniPortrait(Rect2 rect, NpcPopulationMember member)
    {
        PopulationAppearance appearance = member.Appearance;
        Color skin = StationHubUiTheme.ToColor(appearance.SkinRgb);
        Color eye = StationHubUiTheme.ToColor(appearance.EyeRgb);
        Color outfit = StationHubUiTheme.ToColor(appearance.OutfitRgb);
        Color accent = StationHubUiTheme.ToColor(appearance.AccentRgb);
        DrawRect(rect, new Color(0.02f, 0.03f, 0.055f, 1f));
        DrawRect(new Rect2(rect.Position.X + 3f, rect.Position.Y + rect.Size.Y - 13f, rect.Size.X - 6f, 11f), outfit);
        DrawRect(new Rect2(rect.Position.X + 3f, rect.Position.Y + rect.Size.Y - 13f, rect.Size.X - 6f, 2f), accent);
        float headWidth = appearance.HeadShape == 1 ? 22f : appearance.HeadShape == 2 ? 16f : 20f;
        float headX = rect.Position.X + ((rect.Size.X - headWidth) * 0.5f);
        float headY = rect.Position.Y + 6f;
        DrawRect(new Rect2(headX, headY, headWidth, 20f), skin);
        if (appearance.HasHorns)
        {
            DrawRect(new Rect2(headX - 2f, headY - 3f, 3f, 5f), accent);
            DrawRect(new Rect2(headX + headWidth - 1f, headY - 3f, 3f, 5f), accent);
        }
        else if (appearance.HeadOrnament == PopulationHeadOrnament.Crown)
        {
            DrawRect(new Rect2(headX, headY - 3f, headWidth, 3f), accent);
        }
        else if (appearance.HeadOrnament == PopulationHeadOrnament.Antennae)
        {
            DrawRect(new Rect2(headX + 4f, headY - 4f, 1.5f, 4f), accent);
            DrawRect(new Rect2(headX + headWidth - 5.5f, headY - 4f, 1.5f, 4f), accent);
        }

        if (appearance.Eyes == 1)
        {
            DrawRect(new Rect2(headX + 3f, headY + 7f, headWidth - 6f, 4f), eye);
        }
        else
        {
            DrawRect(new Rect2(headX + 4f, headY + 8f, 3f, 2f), eye);
            DrawRect(new Rect2(headX + headWidth - 7f, headY + 8f, 3f, 2f), eye);
            if (appearance.Eyes == 2)
            {
                DrawRect(new Rect2(headX + (headWidth * 0.5f) - 1.5f, headY + 4f, 3f, 2f), eye);
            }
        }

        if (appearance.Mask != PopulationMaskKind.None)
        {
            Color maskColor = appearance.Mask == PopulationMaskKind.RitualMask ? accent : StationHubUiTheme.Darken(outfit, 0.75f);
            DrawRect(new Rect2(headX + 2f, headY + 13f, headWidth - 4f, 6f), maskColor);
        }
        else if (appearance.HeadOrnament == PopulationHeadOrnament.Halo)
        {
            DrawRect(new Rect2(headX - 2f, headY - 4f, headWidth + 4f, 1.5f), accent);
        }

        DrawRect(rect, accent, false, 1f);
    }

    private static string AppearanceLine(NpcPopulationMember member)
    {
        PopulationAppearance a = member.Appearance;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{BuildLabel(a.Build)}, {a.HeightCm} см · {SurfaceLabel(a.Surface)} · {OutfitLabel(a.Outfit)} · {MaskLabel(a.Mask)}");
    }

    private static string ServicesLine(NpcPopulationMember member)
    {
        var parts = new List<string>();
        for (int i = 0; i < member.Services.Count && i < 2; i++)
        {
            parts.Add(PopulationCatalog.ServiceLabel(member.Services[i]));
        }

        if (member.Topics.Count > 0)
        {
            parts.Add("темы: " + member.Topics.Count.ToString(CultureInfo.InvariantCulture));
        }

        if (member.TradeGoods.Count > 0)
        {
            parts.Add("товар: " + member.TradeGoods[0]);
        }

        if (member.QuestHooks.Count > 0)
        {
            parts.Add("есть поручение");
        }

        return string.Join(" · ", parts);
    }

    private static string DimensionLabel(PopulationFilterDimension dimension) => dimension switch
    {
        PopulationFilterDimension.Race => "раса",
        PopulationFilterDimension.District => "квартал",
        PopulationFilterDimension.Role => "роль",
        PopulationFilterDimension.Floor => "этаж",
        _ => "все",
    };

    private static string BuildLabel(PopulationBodyBuild build) => build switch
    {
        PopulationBodyBuild.Slender => "худощавое",
        PopulationBodyBuild.Broad => "плотное",
        PopulationBodyBuild.Hulking => "массивное",
        PopulationBodyBuild.Small => "компактное",
        PopulationBodyBuild.Floating => "парящее",
        _ => "среднее",
    };

    private static string SurfaceLabel(PopulationSurfaceKind surface) => surface switch
    {
        PopulationSurfaceKind.Scaly => "чешуя",
        PopulationSurfaceKind.Chitin => "хитин",
        PopulationSurfaceKind.Fur => "мех",
        PopulationSurfaceKind.Feathers => "перья",
        PopulationSurfaceKind.Crystalline => "кристаллы",
        PopulationSurfaceKind.Synthetic => "синтетика",
        PopulationSurfaceKind.Energy => "энергия",
        PopulationSurfaceKind.Mycelial => "мицелий",
        PopulationSurfaceKind.Amphibian => "влажная кожа",
        _ => "гладкая кожа",
    };

    private static string OutfitLabel(PopulationOutfitKind outfit) => outfit switch
    {
        PopulationOutfitKind.Uniform => "униформа",
        PopulationOutfitKind.Robe => "роба",
        PopulationOutfitKind.MerchantCoat => "купеческое пальто",
        PopulationOutfitKind.Suit => "костюм",
        PopulationOutfitKind.Cloak => "плащ",
        PopulationOutfitKind.Apron => "фартук",
        PopulationOutfitKind.PilgrimWrap => "обмотки паломника",
        PopulationOutfitKind.DiplomaticDress => "одеяние дипломата",
        PopulationOutfitKind.Armor => "броня",
        PopulationOutfitKind.Hardsuit => "скафандр",
        PopulationOutfitKind.UtilitySuit => "комбинезон",
        _ => "рабочий жилет",
    };

    private static string MaskLabel(PopulationMaskKind mask) => mask switch
    {
        PopulationMaskKind.Respirator => "респиратор",
        PopulationMaskKind.Visor => "визор",
        PopulationMaskKind.RitualMask => "ритуальная маска",
        PopulationMaskKind.WeldingMask => "сварочная маска",
        PopulationMaskKind.Veil => "вуаль",
        PopulationMaskKind.Rebreather => "ребризер",
        _ => "без маски",
    };

    private void PollGamepadShortcut()
    {
        if (!HandleShortcut || !IsInsideTree() || (CanOpenShortcut is not null && !CanOpenShortcut()))
        {
            return;
        }

        if (Controls.LastDevice == InputDeviceKind.KeyboardMouse)
        {
            return;
        }

        if (!Controls.PressedOnce(InputAction.UiTabNext))
        {
            return;
        }

        PopulationPlan? plan = PlanProvider?.Invoke();
        if (plan is null)
        {
            return;
        }

        Controls.Consume(InputAction.UiTabNext);
        Open(plan);
        GetViewport()?.SetInputAsHandled();
    }

    private void HandleActions()
    {
        if (!_isOpen || _model is null || Engine.GetProcessFrames() == _openedFrame)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            Close();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            SelectNext();
        }
        else if (Controls.RepeatPressed(InputAction.UiUp))
        {
            SelectPrevious();
        }
        else if (Controls.RepeatPressed(InputAction.UiRight))
        {
            CycleFilterValue(1);
        }
        else if (Controls.RepeatPressed(InputAction.UiLeft))
        {
            CycleFilterValue(-1);
        }
        else if (Controls.PressedOnce(InputAction.UiTabNext))
        {
            CycleDimension(1);
        }
        else if (Controls.PressedOnce(InputAction.UiTabPrev))
        {
            CycleDimension(-1);
        }
        else if (Controls.PressedOnce(InputAction.UiPageDown))
        {
            MoveSelection(VisibleRows);
        }
        else if (Controls.PressedOnce(InputAction.UiPageUp))
        {
            MoveSelection(-VisibleRows);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            ConfirmSelected();
        }
    }

    private void MoveSelection(int delta)
    {
        if (!_isOpen || _model is null)
        {
            return;
        }

        _model.MoveSelection(delta);
        AfterSelectionChanged();
    }

    private void AfterSelectionChanged()
    {
        if (_model is null)
        {
            return;
        }

        _scrollTop = _model.EnsureVisible(_scrollTop, VisibleRows);
        QueueRedraw();
        SelectionChanged?.Invoke(_model.SelectedMember);
    }

    private void AfterFilterChanged()
    {
        if (_model is null)
        {
            return;
        }

        _scrollTop = _model.EnsureVisible(0, VisibleRows);
        QueueRedraw();
        SelectionChanged?.Invoke(_model.SelectedMember);
    }

    private void HandleClick(Vector2 local)
    {
        if (_model is null)
        {
            return;
        }

        if (DimensionChip.HasPoint(local))
        {
            CycleDimension(1);
            return;
        }

        if (ValueChip.HasPoint(local))
        {
            if (_model.FilterDimension == PopulationFilterDimension.All)
            {
                CycleDimension(1);
            }
            else
            {
                CycleFilterValue(1);
            }

            return;
        }

        if (FloorChip.HasPoint(local))
        {
            CycleFloor();
            return;
        }

        int row = HitTestRow(local);
        if (row >= 0 && row < _model.VisibleCount)
        {
            _model.Select(row);
            AfterSelectionChanged();
            ConfirmSelected();
        }
    }

    private int HitTestRow(Vector2 local)
    {
        if (_model is null || local.X < ListX || local.X > ListX + ListW || local.Y < ListY + 4f)
        {
            return -1;
        }

        float relative = local.Y - ListY - 4f;
        int row = (int)(relative / RowH);
        if (row < 0 || row >= VisibleRows)
        {
            return -1;
        }

        int index = _scrollTop + row;
        return index < _model.VisibleCount ? index : -1;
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
