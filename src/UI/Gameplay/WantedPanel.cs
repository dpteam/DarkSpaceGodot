using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Law;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-экран розыска (640×480): уровень и полоса 0–6, «что я сделал» (доказательства,
/// свидетели, камеры, срок жизни), «как исправить» (способы сброса с ценой/шансом/риском/
/// кулдауном и причиной отказа) и отладочные правонарушения, пока в игре нет оружия.
/// </summary>
/// <remarks>
/// <para>
/// Панель ничего не решает сама: она рисует <see cref="WantedUiModel"/> и поднимает события
/// <see cref="ResetRequested"/>/<see cref="DemoRequested"/>. Выполняет попытку и меняет розыск
/// хост (<c>SystemFlightView.Wanted</c> через <see cref="WantedSession"/>), после чего присылает
/// новую модель. Опасные способы (укрытие, взятка, транспондер, уход во фронтир) сначала требуют
/// подтверждения с явным риском провала.
/// </para>
/// <para>
/// Ввод: <c>W/S</c>/стрелки/D-pad — выбор, <c>Enter/Space/A</c> — применить,
/// <c>Esc/B</c> — закрыть (или отменить подтверждение). Мышь работает наведением и кликом.
/// </para>
/// </remarks>
public partial class WantedPanel : Control, IUiHandTarget
{
    private const float PanelMarginX = 20f;
    private const float PanelMarginY = 14f;
    private const float HeaderBaseline = 26f;
    private const float SubHeaderBaseline = 44f;
    private const float DividerOffset = 76f;
    private const float LeftColumnWidth = 286f;
    private const float ColumnGap = 10f;
    private const float ContentTop = 86f;
    private const float FooterFromBottom = 22f;
    private const float RowHeight = 21f;
    private const float SmallRowHeight = 15f;
    private const float EvidenceRowHeight = 27f;
    private const float SectionBaseline = 12f;
    private const int TitleFont = 16;
    private const int HeaderFont = 10;
    private const int RowFont = 10;
    private const int SmallFont = 9;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.74f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color RowBg = new(0.02f, 0.03f, 0.05f, 0.9f);

    private enum RowKind
    {
        Method,
        Demo,
    }

    private readonly List<Row> _rows = new();
    private WantedUiModel? _model;
    private int _selected;
    private bool _confirming;
    private WantedResetMethod _pendingMethod;
    private float _blink;

    private readonly struct Row
    {
        public Row(RowKind kind, WantedResetMethod method, WantedPlayerAction demo, string label, string? status, bool enabled, bool risky)
        {
            Kind = kind;
            Method = method;
            Demo = demo;
            Label = label;
            Status = status ?? string.Empty;
            Enabled = enabled;
            Risky = risky;
        }

        public RowKind Kind { get; }

        public WantedResetMethod Method { get; }

        public WantedPlayerAction Demo { get; }

        public string Label { get; }

        public string Status { get; }

        public bool Enabled { get; }

        public bool Risky { get; }
    }

    /// <summary>Панель открыта (логически; <c>Visible</c> может меняться на пике портального перехода).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Модель розыска для отрисовки; задаётся хостом.</summary>
    public WantedUiModel? Model
    {
        get => _model;
        set
        {
            _model = value;
            BuildRows();
            QueueRedraw();
        }
    }

    /// <summary>Разрешены ли отладочные правонарушения (одиночная/хостовая игра, без сети).</summary>
    public bool DemosEnabled { get; set; } = true;

    /// <summary>Игрок подтвердил способ сброса розыска.</summary>
    public event Action<WantedResetMethod>? ResetRequested;

    /// <summary>Игрок нажал отладочное правонарушение.</summary>
    public event Action<WantedPlayerAction>? DemoRequested;

    /// <summary>Игрок закрыл панель (Esc/B/повторный вызов).</summary>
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

    /// <summary>Открывает панель и ставит выбор на первый доступный способ.</summary>
    public void Open()
    {
        IsOpen = true;
        _confirming = false;
        BuildRows();
        _selected = FirstSelectable();
        AudioDirector.PlayUi(UiCue.PanelOpen);
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает панель (без анимации: её ведёт пауза-владелец).</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия.</param>
    public void Close(bool playSound = true)
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        _confirming = false;
        Visible = false;
        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _blink += (float)delta;
        if (!IsOpen || !Visible)
        {
            return;
        }

        if (_confirming)
        {
            if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
            {
                CancelConfirm();
                return;
            }

            if (Controls.PressedOnce(InputAction.UiConfirm))
            {
                Confirm();
                return;
            }

            QueueRedraw();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseRequested?.Invoke();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(1);
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            ActivateSelected();
            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!IsOpen || !Visible)
        {
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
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

                if (!_confirming)
                {
                    int hovered = HitTestRow(motion.Position);
                    if (hovered >= 0 && hovered != _selected)
                    {
                        _selected = hovered;
                        AudioDirector.PlayUi(UiCue.Hover, -6f);
                        QueueRedraw();
                    }
                }

                break;

            case InputEventMouseButton button:
                if (!button.Pressed)
                {
                    return;
                }

                if (button.ButtonIndex == MouseButton.Right)
                {
                    AcceptEvent();
                    if (_confirming)
                    {
                        CancelConfirm();
                    }
                    else
                    {
                        CloseRequested?.Invoke();
                    }

                    return;
                }

                if (button.ButtonIndex != MouseButton.Left)
                {
                    return;
                }

                AcceptEvent();
                if (_confirming)
                {
                    if (GetConfirmYesRect().Grow(4f).HasPoint(button.Position))
                    {
                        Confirm();
                    }
                    else if (GetConfirmNoRect().Grow(4f).HasPoint(button.Position))
                    {
                        CancelConfirm();
                    }

                    return;
                }

                int index = HitTestRow(button.Position);
                if (index >= 0)
                {
                    _selected = index;
                    ActivateSelected();
                }

                break;
        }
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
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        var panel = new Rect2(
            PanelMarginX,
            PanelMarginY,
            size.X - (PanelMarginX * 2f),
            size.Y - (PanelMarginY * 2f));
        DrawRect(panel, PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(4f, 4f), panel.Size - new Vector2(8f, 8f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        float x = panel.Position.X + 14f;
        float y = panel.Position.Y;
        float innerWidth = panel.Size.X - 28f;

        DrawString(font, new Vector2(x, y + HeaderBaseline), "РОЗЫСК", HorizontalAlignment.Left, -1f, TitleFont, RunUiFormat.Green);
        string jurisdiction = _model is null
            ? string.Empty
            : "Юрисдикция: " + _model.JurisdictionTitle;
        DrawString(
            font,
            new Vector2(x, y + HeaderBaseline),
            RunUiFormat.FitSingleLine(font, jurisdiction, innerWidth - 120f, HeaderFont),
            HorizontalAlignment.Right,
            innerWidth,
            HeaderFont,
            RunUiFormat.Cyan);

        if (_model is null)
        {
            DrawString(
                font,
                new Vector2(x, y + SubHeaderBaseline),
                "Нет данных розыска.",
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                RunUiFormat.TextDim);
            DrawFooter(font, panel);
            return;
        }

        DrawLevelBar(font, x, y, innerWidth);
        DrawLine(
            new Vector2(x, y + DividerOffset),
            new Vector2(x + innerWidth, y + DividerOffset),
            RunUiFormat.DimBorder,
            1f);

        float contentTop = y + ContentTop;
        float contentHeight = panel.Size.Y - ContentTop - FooterFromBottom - 8f;
        DrawEvidenceColumn(font, x, contentTop, LeftColumnWidth, contentHeight);
        float rightX = x + LeftColumnWidth + ColumnGap;
        float rightWidth = innerWidth - LeftColumnWidth - ColumnGap;
        DrawActionColumn(font, rightX, contentTop, rightWidth, contentHeight);

        if (_confirming)
        {
            DrawConfirmation(font, panel);
        }

        DrawFooter(font, panel);
    }

    private void DrawLevelBar(Font font, float x, float y, float innerWidth)
    {
        WantedUiModel model = _model!;
        bool chase = model.Chase;
        bool bright = WantedUiPolicy.BlinkOn(_blink);
        Color accent = chase
            ? (bright ? RunUiFormat.Red : new Color(0.5f, 0.12f, 0.1f))
            : model.HasWanted ? RunUiFormat.Yellow : RunUiFormat.Green;

        // Сегментная полоса 0…MaxLevel: заполненные сегменты — текущий уровень.
        const float segmentWidth = 22f;
        const float segmentHeight = 12f;
        const float segmentGap = 4f;
        float barY = y + 38f;
        for (int i = 0; i < model.MaxLevel; i++)
        {
            var cell = new Rect2(x + (i * (segmentWidth + segmentGap)), barY, segmentWidth, segmentHeight);
            bool filled = i < model.Level;
            DrawRect(cell, filled ? accent : RowBg);
            DrawRect(cell, filled ? accent : RunUiFormat.DimBorder, false, 1f);
        }

        float barEnd = x + (model.MaxLevel * (segmentWidth + segmentGap)) + 6f;
        string levelLine = model.HasWanted
            ? model.Level.ToString(CultureInfo.InvariantCulture) + "/"
                + model.MaxLevel.ToString(CultureInfo.InvariantCulture) + " · " + model.LevelTitle
            : "ЧИСТ · " + model.LevelTitle;
        DrawString(
            font,
            new Vector2(barEnd, barY + 11f),
            levelLine,
            HorizontalAlignment.Left,
            -1f,
            HeaderFont,
            accent);

        string caption;
        if (model.HasWanted)
        {
            string progress = model.NextLevelMilli > 0
                ? "до уровня " + (model.Level + 1).ToString(CultureInfo.InvariantCulture) + ": "
                    + (model.ProgressPermille / 10).ToString(CultureInfo.InvariantCulture) + "%"
                : "уровень максимальный";
            caption = "жар " + WantedUiPolicy.Heat(model.HeatMilli) + " · " + progress
                + " · штраф: " + model.FineLabel + " · " + model.SearchLabel;
        }
        else
        {
            caption = "вас не ищут: " + model.JurisdictionDescription;
        }

        DrawString(
            font,
            new Vector2(x, y + DividerOffset - 7f),
            RunUiFormat.FitSingleLine(font, caption, innerWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private void DrawEvidenceColumn(Font font, float x, float top, float width, float height)
    {
        WantedUiModel model = _model!;
        float y = top;
        DrawString(font, new Vector2(x, y), "ЧТО Я СДЕЛАЛ", HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.Cyan);
        y += SectionBaseline;

        IReadOnlyList<WantedUiEvidence> evidence = model.Evidence;
        if (evidence.Count == 0)
        {
            DrawString(font, new Vector2(x, y), "Правонарушений нет.", HorizontalAlignment.Left, -1f, RowFont, RunUiFormat.TextDim);
            y += SmallRowHeight + 4f;
        }
        else
        {
            int shown = 0;
            for (int i = 0; i < evidence.Count; i++)
            {
                if (y + EvidenceRowHeight > top + height - 58f)
                {
                    DrainEvidenceHint(font, x, y + 8f, width, evidence.Count - shown);
                    y += SmallRowHeight;
                    break;
                }

                WantedUiEvidence record = evidence[i];
                DrawRect(new Rect2(x, y - 10f, width, EvidenceRowHeight - 3f), RowBg);
                DrawRect(
                    new Rect2(x, y - 10f, width * (record.SharePermille / 1000f), 2f),
                    RunUiFormat.Yellow);
                DrawString(
                    font,
                    new Vector2(x + 4f, y),
                    RunUiFormat.FitSingleLine(font, record.Details, width - 54f, RowFont),
                    HorizontalAlignment.Left,
                    -1f,
                    RowFont,
                    RunUiFormat.TextMain);
                DrawString(
                    font,
                    new Vector2(x + width - 48f, y),
                    WantedUiPolicy.Clock(record.RemainingSeconds),
                    HorizontalAlignment.Right,
                    44f,
                    SmallFont,
                    RunUiFormat.TextDim);
                DrawString(
                    font,
                    new Vector2(x + 4f, y + 11f),
                    RunUiFormat.FitSingleLine(font, record.Place, width - 8f, SmallFont),
                    HorizontalAlignment.Left,
                    -1f,
                    SmallFont,
                    RunUiFormat.TextDim);
                y += EvidenceRowHeight;
                shown++;
            }

            y += 2f;
        }

        string[] summary =
        {
            "Прогноз: " + (model.DecayLabel.Length > 0 ? model.DecayLabel : "—"),
            "Доказательств: " + model.EvidenceCount.ToString(CultureInfo.InvariantCulture)
                + " · рецидивов: " + model.PrisonRecords.ToString(CultureInfo.InvariantCulture),
            model.Hidden ? "Вы скрыты: сканирование не срабатывает." : "Вас видно: патрули могут сканировать.",
            model.DockAllowed ? "Стыковка: разрешена." : "Стыковка: ЗАКРЫТА станцией.",
        };
        for (int i = 0; i < summary.Length; i++)
        {
            if (y + SmallRowHeight > top + height)
            {
                break;
            }

            Color color = i == 3
                ? (model.DockAllowed ? RunUiFormat.Green : RunUiFormat.Red)
                : RunUiFormat.TextDim;
            DrawString(
                font,
                new Vector2(x, y + 9f),
                RunUiFormat.FitSingleLine(font, summary[i], width, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                color);
            y += SmallRowHeight;
        }
    }

    private void DrainEvidenceHint(Font font, float x, float y, float width, int hidden)
    {
        DrawString(
            font,
            new Vector2(x, y),
            "…и ещё " + hidden.ToString(CultureInfo.InvariantCulture) + " записей",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private void DrawActionColumn(Font font, float x, float top, float width, float height)
    {
        float y = top;
        DrawString(font, new Vector2(x, y), "КАК ИСПРАВИТЬ", HorizontalAlignment.Left, -1f, SmallFont, RunUiFormat.Cyan);
        y += SectionBaseline;

        for (int i = 0; i < _rows.Count; i++)
        {
            Row row = _rows[i];
            if (row.Kind == RowKind.Demo && (i == 0 || _rows[i - 1].Kind != RowKind.Demo))
            {
                y += 4f;
                DrawString(
                    font,
                    new Vector2(x, y + 8f),
                    "ПРОВЕРКА (демо: оружия в игре пока нет)",
                    HorizontalAlignment.Left,
                    -1f,
                    SmallFont,
                    RunUiFormat.TextDim);
                y += 22f;
            }

            var rect = new Rect2(x, y - 10f, width, RowHeight - 3f);
            bool selected = i == _selected;
            if (selected)
            {
                DrawRect(rect, RunUiFormat.Highlight);
                DrawRect(rect, RunUiFormat.Green, false, 1f);
            }
            else
            {
                DrawRect(rect, RowBg);
            }

            Color labelColor = !row.Enabled
                ? RunUiFormat.TextDim
                : selected ? RunUiFormat.Green : row.Risky ? RunUiFormat.Yellow : RunUiFormat.TextMain;
            string label = (selected ? "▸ " : "  ") + row.Label;
            DrawString(
                font,
                new Vector2(x + 4f, y),
                RunUiFormat.FitSingleLine(font, label, width * 0.56f, RowFont),
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                labelColor);
            if (row.Status.Length > 0)
            {
                DrawString(
                    font,
                    new Vector2(x + (width * 0.56f), y),
                    RunUiFormat.FitSingleLine(font, row.Status, width * 0.44f - 4f, SmallFont),
                    HorizontalAlignment.Right,
                    width * 0.44f - 4f,
                    SmallFont,
                    row.Enabled ? RunUiFormat.Cyan : RunUiFormat.Red);
            }

            y += RowHeight;
        }
    }

    private void DrawConfirmation(Font font, Rect2 panel)
    {
        var box = new Rect2(
            panel.Position.X + 70f,
            panel.Position.Y + (panel.Size.Y * 0.5f) - 62f,
            panel.Size.X - 140f,
            124f);
        DrawRect(box, RowBg);
        DrawRect(box, RunUiFormat.Yellow, false, 2f);

        string title = WantedUiPolicy.MethodTitle(_pendingMethod).ToUpperInvariant() + "?";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 22f),
            title,
            HorizontalAlignment.Center,
            box.Size.X - 20f,
            TitleFont - 3,
            RunUiFormat.Yellow);

        string riskText = string.Empty;
        foreach (Row row in _rows)
        {
            if (row.Kind == RowKind.Method && row.Method == _pendingMethod)
            {
                riskText = row.Status;
                break;
            }
        }

        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 44f),
            RunUiFormat.FitSingleLine(font, riskText, box.Size.X - 20f, SmallFont),
            HorizontalAlignment.Center,
            box.Size.X - 20f,
            SmallFont,
            RunUiFormat.TextMain);

        string risk = _model is null ? string.Empty : MethodRiskText(_pendingMethod, _model);
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 60f),
            RunUiFormat.FitSingleLine(font, risk, box.Size.X - 20f, SmallFont),
            HorizontalAlignment.Center,
            box.Size.X - 20f,
            SmallFont,
            RunUiFormat.Red);

        Rect2 yes = GetConfirmYesRect();
        Rect2 no = GetConfirmNoRect();
        DrawRect(yes, RunUiFormat.Highlight);
        DrawRect(yes, RunUiFormat.Green, false, 1f);
        DrawRect(no, RowBg);
        DrawRect(no, RunUiFormat.Cyan, false, 1f);
        DrawString(font, new Vector2(yes.Position.X, yes.Position.Y + 16f), "Enter — да", HorizontalAlignment.Center, yes.Size.X, RowFont, RunUiFormat.Green);
        DrawString(font, new Vector2(no.Position.X, no.Position.Y + 16f), "Esc — нет", HorizontalAlignment.Center, no.Size.X, RowFont, RunUiFormat.Cyan);
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float y = panel.Position.Y + panel.Size.Y - 8f;
        DrawLine(
            new Vector2(panel.Position.X + 12f, y - FooterFromBottom + 8f),
            new Vector2(panel.Position.X + panel.Size.X - 12f, y - FooterFromBottom + 8f),
            RunUiFormat.DimBorder,
            1f);
        string hint = _confirming
            ? (Controls.HintDevice == InputDeviceKind.KeyboardMouse ? "Enter — подтвердить · Esc — отмена" : "A — подтвердить · B — отмена")
            : (Controls.HintDevice == InputDeviceKind.KeyboardMouse
                ? "W/S или ↑/↓ — выбор · Enter — применить · Esc — назад"
                : "D-pad — выбор · A — применить · B — назад");
        DrawString(
            font,
            new Vector2(panel.Position.X + 12f, panel.Position.Y + panel.Size.Y - 7f),
            hint,
            HorizontalAlignment.Center,
            panel.Size.X - 24f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private void BuildRows()
    {
        _rows.Clear();
        if (_model is null)
        {
            return;
        }

        foreach (WantedUiMethod method in _model.Methods)
        {
            string status = method.Available
                ? method.CostLabel + " · " + method.ChanceLabel
                : method.StatusLabel;
            _rows.Add(new Row(
                RowKind.Method,
                method.Method,
                WantedPlayerAction.StationWeaponFire,
                method.Title,
                status,
                method.Available,
                method.ConfirmRequired));
        }

        if (!DemosEnabled)
        {
            _selected = Math.Clamp(_selected, 0, Math.Max(0, _rows.Count - 1));
            return;
        }

        _rows.Add(new Row(RowKind.Demo, WantedResetMethod.Time, WantedPlayerAction.StationWeaponFire, "Выстрел в доке", "охрана · паника · штраф", true, true));
        _rows.Add(new Row(RowKind.Demo, WantedResetMethod.Time, WantedPlayerAction.StationNpcHit, "Попадание в NPC", "свидетели · розыск", true, true));
        _rows.Add(new Row(RowKind.Demo, WantedResetMethod.Time, WantedPlayerAction.CargoTheft, "Кража груза", "док · камеры", true, true));
        _rows.Add(new Row(RowKind.Demo, WantedResetMethod.Time, WantedPlayerAction.PiracyAttack, "Пиратство в космосе", "патруль · ордер", true, true));
        _selected = Math.Clamp(_selected, 0, _rows.Count - 1);
    }

    private static string MethodRiskText(WantedResetMethod method, WantedUiModel model)
    {
        foreach (WantedUiMethod candidate in model.Methods)
        {
            if (candidate.Method == method)
            {
                return candidate.RiskText;
            }
        }

        return string.Empty;
    }

    private int FirstSelectable()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].Enabled)
            {
                return i;
            }
        }

        return 0;
    }

    private void MoveSelection(int delta)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        int next = _selected;
        for (int step = 0; step < _rows.Count; step++)
        {
            next = ((next + delta) % _rows.Count + _rows.Count) % _rows.Count;
            if (_rows[next].Enabled)
            {
                break;
            }
        }

        if (next == _selected)
        {
            return;
        }

        _selected = next;
        AudioDirector.PlayUi(UiCue.Hover);
    }

    private void ActivateSelected()
    {
        if (_selected < 0 || _selected >= _rows.Count)
        {
            return;
        }

        Row row = _rows[_selected];
        if (!row.Enabled)
        {
            AudioDirector.PlayUi(UiCue.Denied);
            return;
        }

        if (row.Kind == RowKind.Demo)
        {
            AudioDirector.PlayUi(UiCue.Click);
            DemoRequested?.Invoke(row.Demo);
            return;
        }

        if (WantedUiPolicy.NeedsConfirmation(row.Method))
        {
            _confirming = true;
            _pendingMethod = row.Method;
            AudioDirector.PlayUi(UiCue.Click);
            QueueRedraw();
            return;
        }

        AudioDirector.PlayUi(UiCue.Confirm);
        ResetRequested?.Invoke(row.Method);
    }

    private void Confirm()
    {
        if (!_confirming)
        {
            return;
        }

        WantedResetMethod method = _pendingMethod;
        _confirming = false;
        AudioDirector.PlayUi(UiCue.Confirm);
        ResetRequested?.Invoke(method);
    }

    private void CancelConfirm()
    {
        if (!_confirming)
        {
            return;
        }

        _confirming = false;
        AudioDirector.PlayUi(UiCue.Back);
        QueueRedraw();
    }

    private Rect2 GetPanelRect()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        return new Rect2(
            PanelMarginX,
            PanelMarginY,
            size.X - (PanelMarginX * 2f),
            size.Y - (PanelMarginY * 2f));
    }

    private Rect2 GetConfirmYesRect()
    {
        Rect2 panel = GetPanelRect();
        float boxY = panel.Position.Y + (panel.Size.Y * 0.5f) - 62f;
        float width = 110f;
        float total = (width * 2f) + 12f;
        float left = panel.Position.X + ((panel.Size.X - total) * 0.5f);
        return new Rect2(left, boxY + 124f - 34f, width, 24f);
    }

    private Rect2 GetConfirmNoRect()
    {
        Rect2 yes = GetConfirmYesRect();
        return new Rect2(yes.Position.X + yes.Size.X + 12f, yes.Position.Y, yes.Size.X, yes.Size.Y);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!IsOpen || !Visible)
        {
            return false;
        }

        if (_confirming)
        {
            return GetConfirmYesRect().Grow(4f).HasPoint(localPosition)
                || GetConfirmNoRect().Grow(4f).HasPoint(localPosition);
        }

        return HitTestRow(localPosition) >= 0;
    }

    private int HitTestRow(Vector2 position)
    {
        Rect2 panel = GetPanelRect();
        if (!panel.HasPoint(position))
        {
            return -1;
        }

        float x = panel.Position.X + 14f + LeftColumnWidth + ColumnGap;
        float width = panel.Size.X - 28f - LeftColumnWidth - ColumnGap;
        float y = panel.Position.Y + ContentTop + SectionBaseline;

        for (int i = 0; i < _rows.Count; i++)
        {
            Row row = _rows[i];
            if (row.Kind == RowKind.Demo && (i == 0 || _rows[i - 1].Kind != RowKind.Demo))
            {
                y += 26f;
            }

            var rect = new Rect2(x, y - 10f, width, RowHeight - 3f);
            if (rect.HasPoint(position))
            {
                return i;
            }

            y += RowHeight;
        }

        return -1;
    }
}