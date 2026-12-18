using System;
using System.Collections.Generic;
using DarkSpace.Core.UI;
using DarkSpace.Core.Wonders;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Автономная PS1-панель «Маленькие чудеса» на логической сетке 640×480: журнал наблюдений
/// по вкладкам «Всё/Космос/Станция/Поверхность», карточка находки и компактный тост.
/// </summary>
/// <remarks>
/// <para>
/// Панель целиком рисуется кодом шрифтом <see cref="ThemeDB.FallbackFont"/>: без сцен, ассетов,
/// загрузочных экранов и телепортов. Она не меняет состояние мира — только читает
/// <see cref="SmallWonderJournal"/> и рисует строки <see cref="SmallWonderJournalModel"/>.
/// Хост (полёт, хаб или поверхность) вызывает <see cref="Bind"/>, <see cref="Open"/> и
/// <see cref="ShowToast"/>; закрытие сообщается сигналом <see cref="CloseRequested"/>.
/// </para>
/// <para>
/// Управление: W/S или ↑/↓ — выбор, Tab/Q/E — вкладки, 1–4 — раздел, Home/End — край,
/// PgUp/PgDn — быстрый сдвиг, Esc/ПКМ — закрыть. Мышь: вкладки и строки, колесо — прокрутка.
/// <see cref="Suppressed"/> замораживает тост и скрывает панель во время боя, посадки, диалога
/// или другой модальной панели.
/// </para>
/// </remarks>
public partial class SmallWondersPanel : Control, IUiHandTarget
{
    /// <summary>Сигнал: хост должен вернуть ввод и закрыть панель.</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const float PanelX = 10f;
    private const float PanelY = 8f;
    private const float PanelWidth = 620f;
    private const float PanelHeight = 464f;
    private const int TitleFontSize = 16;
    private const int HeaderFontSize = 9;
    private const int TabFontSize = 10;
    private const int InfoFontSize = 8;
    private const int RowFontSize = 10;
    private const int RowMetaFontSize = 8;
    private const int DetailMetaFontSize = 8;
    private const int DetailTitleFontSize = 13;
    private const int DetailFontSize = 10;
    private const int DetailSmallFontSize = 9;
    private const int ToastTitleFontSize = 10;
    private const int ToastLineFontSize = 9;
    private const int ToastRewardFontSize = 8;

    private const float ListX = 18f;
    private const float ListY = 88f;
    private const float ListWidth = 296f;
    private const float ListHeight = 318f;
    private const float RowHeight = 26f;
    private const float DetailX = 326f;
    private const float DetailY = 88f;
    private const float DetailWidth = 296f;
    private const float DetailHeight = 318f;
    private const float DetailPad = 10f;
    private const float FooterLineY = 424f;
    private const float FooterBaseline = 440f;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.82f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color PanelBorder = new(0.49f, 0.99f, 0f, 0.95f);
    private static readonly Color InnerBorder = new(0f, 0.9f, 0.9f, 0.28f);
    private static readonly Color HeaderLine = new(0.49f, 0.99f, 0f, 0.5f);
    private static readonly Color ListBackground = new(0.005f, 0.012f, 0.026f, 0.96f);
    private static readonly Color CardBackground = new(0.022f, 0.032f, 0.052f, 0.96f);
    private static readonly Color ListBorder = new(0f, 0.9f, 0.9f, 0.42f);
    private static readonly Color SelectedBackground = new(1f, 0.85f, 0.3f, 0.16f);
    private static readonly Color HoverBackground = new(0.1f, 0.24f, 0.3f, 0.32f);
    private static readonly Color TabBackground = new(0.03f, 0.06f, 0.09f, 0.94f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color Cyan = new(0f, 0.9f, 0.9f, 1f);
    private static readonly Color Yellow = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color Pink = new(1f, 0.55f, 0.85f, 1f);
    private static readonly Color TextMain = new(0.92f, 0.96f, 1f, 1f);
    private static readonly Color TextDim = new(0.58f, 0.66f, 0.76f, 1f);

    private static readonly Rect2 PanelRect = new(PanelX, PanelY, PanelWidth, PanelHeight);
    private static readonly Rect2 ListRect = new(ListX, ListY, ListWidth, ListHeight);
    private static readonly Rect2 DetailRect = new(DetailX, DetailY, DetailWidth, DetailHeight);
    private static readonly Rect2 ToastRect = new(184f, 84f, 272f, 58f);
    private static readonly Rect2[] TabRects =
    {
        new(18f, 46f, 92f, 18f),
        new(116f, 46f, 106f, 18f),
        new(228f, 46f, 118f, 18f),
        new(352f, 46f, 146f, 18f),
    };

    private static readonly string[] TabTitles = { "ВСЁ", "КОСМОС", "СТАНЦИЯ", "ПОВЕРХНОСТЬ" };

    private SmallWonderSession? _session;
    private SmallWonderJournalModel _journalModel = new();
    private readonly SmallWonderToastModel _toastModel = new();
    private bool _open;
    private bool _suppressed;
    private int _scrollRow;
    private Vector2 _hoverPos = new(-1f, -1f);

    /// <summary>Открыта ли панель журнала.</summary>
    public bool IsOpen => _open;

    /// <summary>Подавлена ли панель и очередь тостов (бой, посадка, диалог, другая модальная панель).</summary>
    public bool Suppressed
    {
        get => _suppressed;
        set
        {
            if (_suppressed == value)
            {
                return;
            }

            _suppressed = value;
            MouseFilter = !value && _open ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            QueueRedraw();
        }
    }

    /// <summary>Модель тостов (для тестов и хоста).</summary>
    public SmallWonderToastModel ToastModel => _toastModel;

    /// <summary>Модель журнала (для тестов и хоста).</summary>
    public SmallWonderJournalModel JournalModel => _journalModel;

    /// <summary>Текущая привязанная сессия или <see langword="null"/>.</summary>
    public SmallWonderSession? Session => _session;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 40;
        SetProcess(true);
    }

    /// <summary>Привязывает панель к сессии маленьких чудес.</summary>
    /// <param name="session">Сессия; должна быть не <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="session"/> равен <see langword="null"/>.</exception>
    public void Bind(SmallWonderSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _journalModel.Bind(session.Journal);
        _scrollRow = 0;
        QueueRedraw();
    }

    /// <summary>Открывает журнал и обновляет привязку к текущему журналу сессии.</summary>
    public void Open()
    {
        if (_session is not null)
        {
            _journalModel.Bind(_session.Journal);
        }

        _open = true;
        _scrollRow = 0;
        MouseFilter = _suppressed ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
        EnsureSelectionVisible();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает журнал, оставляя тосты работать.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        MouseFilter = MouseFilterEnum.Ignore;
        _hoverPos = new Vector2(-1f, -1f);
        QueueRedraw();
    }

    /// <summary>Переключает журнал.</summary>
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

    /// <summary>Ставит успешное первое открытие в очередь тостов.</summary>
    /// <param name="result">Результат срабатывания чуда.</param>
    /// <returns>Истина, если тост принят.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="result"/> равен <see langword="null"/>.</exception>
    public bool ShowToast(SmallWonderTriggerResult result)
    {
        bool accepted = _toastModel.Enqueue(result);
        if (accepted)
        {
            QueueRedraw();
        }

        return accepted;
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition) => _open && Visible && !_suppressed;

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_suppressed || _open)
        {
            return;
        }

        if (!_toastModel.IsShowing && _toastModel.QueuedCount == 0)
        {
            return;
        }

        _toastModel.Tick(delta);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || _suppressed || @event is not InputEventKey { Pressed: true } keyEvent || keyEvent.Echo)
        {
            return;
        }

        Key key = ResolveKey(keyEvent);
        switch (key)
        {
            case Key.Escape:
                Close();
                GetViewport().SetInputAsHandled();
                EmitSignal(SignalName.CloseRequested);
                return;
            case Key.Tab:
                CycleTab(keyEvent.ShiftPressed ? -1 : 1);
                GetViewport().SetInputAsHandled();
                return;
            case Key.Q:
                CycleTab(-1);
                GetViewport().SetInputAsHandled();
                return;
            case Key.E:
                CycleTab(1);
                GetViewport().SetInputAsHandled();
                return;
            case Key.W:
            case Key.Up:
                MoveSelection(-1);
                GetViewport().SetInputAsHandled();
                return;
            case Key.S:
            case Key.Down:
                MoveSelection(1);
                GetViewport().SetInputAsHandled();
                return;
            case Key.Pageup:
                MoveSelection(-RowsPerPage());
                GetViewport().SetInputAsHandled();
                return;
            case Key.Pagedown:
                MoveSelection(RowsPerPage());
                GetViewport().SetInputAsHandled();
                return;
            case Key.Home:
                _journalModel.SelectRow(0);
                EnsureSelectionVisible();
                QueueRedraw();
                GetViewport().SetInputAsHandled();
                return;
            case Key.End:
                _journalModel.SelectRow(_journalModel.Rows.Count - 1);
                EnsureSelectionVisible();
                QueueRedraw();
                GetViewport().SetInputAsHandled();
                return;
            case Key.Key1:
                SetTab(SmallWonderTab.All);
                GetViewport().SetInputAsHandled();
                return;
            case Key.Key2:
                SetTab(SmallWonderTab.Space);
                GetViewport().SetInputAsHandled();
                return;
            case Key.Key3:
                SetTab(SmallWonderTab.Station);
                GetViewport().SetInputAsHandled();
                return;
            case Key.Key4:
                SetTab(SmallWonderTab.Surface);
                GetViewport().SetInputAsHandled();
                return;
            default:
                return;
        }
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || _suppressed)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hoverPos = ToLogical(motion.Position);
                QueueRedraw();
                break;
            case InputEventMouseButton button:
                HandleMouseButton(button);
                break;
            case InputEventScreenTouch touch when touch.Pressed:
                HandleTap(ToLogical(touch.Position));
                AcceptEvent();
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (_suppressed)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        HudViewportTransform transform = HudLayoutModel.ComputeTransform(viewport.X, viewport.Y);
        if (transform.Scale <= 0.0001f)
        {
            return;
        }

        if (_open)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport), Backdrop);
        }

        DrawSetTransform(
            new Vector2(transform.OffsetX, transform.OffsetY),
            0f,
            new Vector2(transform.Scale, transform.Scale));

        if (_open)
        {
            DrawJournal(font);
        }
        else
        {
            DrawToast(font);
        }
    }

    private void DrawJournal(Font font)
    {
        DrawRect(PanelRect, PanelBackground);
        DrawRect(PanelRect, PanelBorder, false, 2f);
        DrawRect(new Rect2(PanelX + 3f, PanelY + 3f, PanelWidth - 6f, PanelHeight - 6f), InnerBorder, false, 1f);
        DrawRect(new Rect2(18f, 38f, 604f, 1f), HeaderLine);

        DrawString(
            font,
            new Vector2(18f, 33f),
            "МАЛЕНЬКИЕ ЧУДЕСА",
            HorizontalAlignment.Left,
            -1f,
            TitleFontSize,
            Green);
        DrawString(
            font,
            new Vector2(18f, 33f),
            "Esc — закрыть",
            HorizontalAlignment.Right,
            604f,
            HeaderFontSize,
            TextDim);

        DrawTabs(font);
        DrawString(
            font,
            new Vector2(18f, 81f),
            _journalModel.HeaderLine,
            HorizontalAlignment.Left,
            604f,
            InfoFontSize,
            TextDim);

        DrawRect(ListRect, ListBackground);
        DrawRect(ListRect, ListBorder, false, 1f);
        DrawRect(DetailRect, CardBackground);
        DrawRect(DetailRect, ListBorder, false, 1f);

        IReadOnlyList<SmallWonderRecord> rows = _journalModel.Rows;
        if (rows.Count == 0)
        {
            DrawString(
                font,
                new Vector2(ListX, ListY + 24f),
                "Здесь пока тихо.",
                HorizontalAlignment.Center,
                ListWidth,
                RowFontSize,
                TextDim);
            DrawString(
                font,
                new Vector2(ListX, ListY + 42f),
                "Чудеса любят терпеливых.",
                HorizontalAlignment.Center,
                ListWidth,
                RowMetaFontSize,
                TextDim);
        }
        else
        {
            DrawRows(font, rows);
        }

        SmallWonderRecord? selected = _journalModel.SelectedRecord;
        if (selected is null)
        {
            DrawString(
                font,
                new Vector2(DetailX, DetailY + (DetailHeight * 0.5f) - 6f),
                "Выберите находку слева.",
                HorizontalAlignment.Center,
                DetailWidth,
                DetailFontSize,
                TextDim);
        }
        else
        {
            DrawDetail(font, selected);
        }

        DrawRect(new Rect2(18f, FooterLineY, 604f, 1f), HeaderLine);
        DrawString(
            font,
            new Vector2(18f, FooterBaseline),
            "W/S ↑/↓ — выбор · Tab/Q/E — вкладки · 1–4 — раздел · Esc — закрыть",
            HorizontalAlignment.Left,
            604f,
            InfoFontSize,
            TextDim);
    }

    private void DrawTabs(Font font)
    {
        for (int i = 0; i < TabRects.Length; i++)
        {
            bool active = (int)_journalModel.Tab == i;
            bool hover = TabRects[i].HasPoint(_hoverPos);
            Color background = active
                ? new Color(0.12f, 0.26f, 0.14f, 0.96f)
                : (hover ? HoverBackground : TabBackground);
            Color border = active ? Green : new Color(0f, 0.9f, 0.9f, 0.4f);
            DrawRect(TabRects[i], background);
            DrawRect(TabRects[i], border, false, 1f);
            DrawString(
                font,
                new Vector2(TabRects[i].Position.X + 6f, TabRects[i].Position.Y + 13f),
                SmallWonderUiText.Fit(TabTitles[i], 20),
                HorizontalAlignment.Left,
                TabRects[i].Size.X - 10f,
                TabFontSize,
                active ? Green : TextMain);
        }
    }

    private void DrawRows(Font font, IReadOnlyList<SmallWonderRecord> rows)
    {
        int visible = RowsPerPage();
        int first = Math.Clamp(_scrollRow, 0, Math.Max(0, rows.Count - visible));
        int selected = Math.Clamp(_journalModel.SelectedIndex, 0, rows.Count - 1);
        for (int i = 0; i < visible && first + i < rows.Count; i++)
        {
            int index = first + i;
            SmallWonderRecord record = rows[index];
            SmallWonderDefinition? definition = SmallWonderCatalog.Find(record.Id);
            var rowRect = new Rect2(ListX + 1f, ListY + 1f + (i * RowHeight), ListWidth - 2f, RowHeight - 1f);
            bool isSelected = index == selected;
            bool hover = rowRect.HasPoint(_hoverPos);
            if (isSelected)
            {
                DrawRect(rowRect, SelectedBackground);
            }
            else if (hover)
            {
                DrawRect(rowRect, HoverBackground);
            }

            Color accent = RarityColor(definition?.Rarity);
            DrawRect(new Rect2(rowRect.Position.X, rowRect.Position.Y, 3f, rowRect.Size.Y - 1f), accent);
            string catalogId = definition?.CatalogId ?? record.Id;
            string title = definition?.Title ?? "Неизвестное чудо";
            bool rare = definition is not null && definition.HasRareReward;
            DrawString(
                font,
                new Vector2(rowRect.Position.X + 8f, rowRect.Position.Y + 10f),
                catalogId + " · " + SmallWonderUiText.RarityLabel(definition?.Rarity ?? SmallWonderRarity.Common),
                HorizontalAlignment.Left,
                rowRect.Size.X - 24f,
                RowMetaFontSize,
                accent);
            DrawString(
                font,
                new Vector2(rowRect.Position.X + 8f, rowRect.Position.Y + 21f),
                FitSingleLine(font, title, rowRect.Size.X - 26f, RowFontSize),
                HorizontalAlignment.Left,
                rowRect.Size.X - 20f,
                RowFontSize,
                isSelected ? TextMain : new Color(0.8f, 0.86f, 0.94f, 1f));
            if (rare)
            {
                DrawString(
                    font,
                    new Vector2(rowRect.Position.X, rowRect.Position.Y + 16f),
                    "★",
                    HorizontalAlignment.Right,
                    rowRect.Size.X - 6f,
                    RowMetaFontSize + 1,
                    Yellow);
            }
        }

        if (rows.Count > visible)
        {
            float trackY = ListY + 4f;
            float trackHeight = ListHeight - 8f;
            DrawRect(new Rect2(ListX + ListWidth - 4f, trackY, 2f, trackHeight), new Color(0f, 0.9f, 0.9f, 0.18f));
            float thumbHeight = Math.Max(10f, trackHeight * visible / rows.Count);
            float thumbY = trackY + ((trackHeight - thumbHeight) * first / Math.Max(1, rows.Count - visible));
            DrawRect(new Rect2(ListX + ListWidth - 4f, thumbY, 2f, thumbHeight), Green);
        }
    }

    private void DrawDetail(Font font, SmallWonderRecord record)
    {
        IReadOnlyList<SmallWonderDetailLine> lines = _journalModel.BuildDetailLines(record);
        float x = DetailX + DetailPad;
        float width = DetailWidth - (DetailPad * 2f);
        float y = DetailY + 14f;
        for (int i = 0; i < lines.Count; i++)
        {
            SmallWonderDetailLine line = lines[i];
            switch (line.Kind)
            {
                case SmallWonderDetailKind.Meta:
                    DrawString(font, new Vector2(x, y), FitSingleLine(font, line.Text, width, DetailMetaFontSize), HorizontalAlignment.Left, width, DetailMetaFontSize, Cyan);
                    y += 14f;
                    break;
                case SmallWonderDetailKind.Title:
                    foreach (string part in Wrap(font, line.Text, width, DetailTitleFontSize, 2))
                    {
                        DrawString(font, new Vector2(x, y), part, HorizontalAlignment.Left, width, DetailTitleFontSize, Green);
                        y += DetailTitleFontSize + 2f;
                    }

                    y += 2f;
                    break;
                case SmallWonderDetailKind.Journal:
                    y = DrawSection(font, "ЖУРНАЛ", line.Text, x, y, width, DetailFontSize, TextMain, 4);
                    break;
                case SmallWonderDetailKind.Behavior:
                    y = DrawSection(font, "КАК ЭТО РАБОТАЕТ", line.Text, x, y, width, DetailSmallFontSize, TextDim, 4);
                    break;
                case SmallWonderDetailKind.Humor:
                    y = DrawSection(font, "НА ПОЛЯХ", line.Text, x, y, width, DetailSmallFontSize, Yellow, 3);
                    break;
                case SmallWonderDetailKind.Reward:
                    foreach (string part in Wrap(font, line.Text, width, DetailSmallFontSize, 2))
                    {
                        DrawString(font, new Vector2(x, y), part, HorizontalAlignment.Left, width, DetailSmallFontSize, Green);
                        y += DetailSmallFontSize + 1f;
                    }

                    y += 2f;
                    break;
                case SmallWonderDetailKind.Time:
                    DrawString(font, new Vector2(x, y), FitSingleLine(font, line.Text, width, DetailMetaFontSize), HorizontalAlignment.Left, width, DetailMetaFontSize, TextDim);
                    y += DetailMetaFontSize + 2f;
                    break;
            }
        }
    }

    private float DrawSection(
        Font font,
        string caption,
        string text,
        float x,
        float y,
        float width,
        int fontSize,
        Color color,
        int maxLines)
    {
        DrawString(font, new Vector2(x, y), caption, HorizontalAlignment.Left, width, DetailMetaFontSize, TextDim);
        y += DetailMetaFontSize + 2f;
        foreach (string part in Wrap(font, text, width, fontSize, maxLines))
        {
            DrawString(font, new Vector2(x, y), part, HorizontalAlignment.Left, width, fontSize, color);
            y += fontSize + 1f;
        }

        return y + 3f;
    }

    private void DrawToast(Font font)
    {
        if (!_toastModel.IsShowing || _toastModel.Current is not { } item)
        {
            return;
        }

        float alpha = _toastModel.Alpha01;
        if (alpha <= 0.01f)
        {
            return;
        }

        SmallWonderDefinition definition = item.Definition;
        Color accent = RarityColor(definition.Rarity).Lerp(Colors.Transparent, 1f - alpha);
        DrawRect(ToastRect, new Color(0.012f, 0.017f, 0.032f, 0.94f * alpha));
        DrawRect(ToastRect, accent, false, 1f);
        DrawRect(new Rect2(ToastRect.Position.X, ToastRect.Position.Y, 3f, ToastRect.Size.Y), accent);

        float x = ToastRect.Position.X + 10f;
        float width = ToastRect.Size.X - 18f;
        DrawString(
            font,
            new Vector2(x, ToastRect.Position.Y + 12f),
            SmallWonderUiText.ToastTitle(definition),
            HorizontalAlignment.Left,
            width,
            ToastTitleFontSize,
            accent);
        DrawString(
            font,
            new Vector2(x, ToastRect.Position.Y + 24f),
            FitSingleLine(font, definition.Title, width, ToastLineFontSize),
            HorizontalAlignment.Left,
            width,
            ToastLineFontSize,
            TextMain.Lerp(Colors.Transparent, 1f - alpha));
        DrawString(
            font,
            new Vector2(x, ToastRect.Position.Y + 36f),
            FitSingleLine(font, definition.JournalLine, width, ToastRewardFontSize),
            HorizontalAlignment.Left,
            width,
            ToastRewardFontSize,
            TextDim.Lerp(Colors.Transparent, 1f - alpha));
        DrawString(
            font,
            new Vector2(x, ToastRect.Position.Y + 48f),
            FitSingleLine(font, item.RewardLine, width, ToastRewardFontSize),
            HorizontalAlignment.Left,
            width,
            ToastRewardFontSize,
            Green.Lerp(Colors.Transparent, 1f - alpha));
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (!button.Pressed)
        {
            return;
        }

        Vector2 logical = ToLogical(button.Position);
        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp:
                MoveSelection(-1);
                AcceptEvent();
                return;
            case MouseButton.WheelDown:
                MoveSelection(1);
                AcceptEvent();
                return;
            case MouseButton.Right:
                Close();
                AcceptEvent();
                EmitSignal(SignalName.CloseRequested);
                return;
            case MouseButton.Left:
                HandleTap(logical);
                AcceptEvent();
                return;
        }
    }

    private void HandleTap(Vector2 logical)
    {
        for (int i = 0; i < TabRects.Length; i++)
        {
            if (TabRects[i].HasPoint(logical))
            {
                SetTab((SmallWonderTab)i);
                return;
            }
        }

        IReadOnlyList<SmallWonderRecord> rows = _journalModel.Rows;
        int visible = RowsPerPage();
        int first = Math.Clamp(_scrollRow, 0, Math.Max(0, rows.Count - visible));
        for (int i = 0; i < visible && first + i < rows.Count; i++)
        {
            var rowRect = new Rect2(ListX + 1f, ListY + 1f + (i * RowHeight), ListWidth - 2f, RowHeight - 1f);
            if (rowRect.HasPoint(logical))
            {
                _journalModel.SelectRow(first + i);
                QueueRedraw();
                return;
            }
        }
    }

    private void CycleTab(int delta)
    {
        int count = 4;
        int next = (((int)_journalModel.Tab + delta) % count + count) % count;
        SetTab((SmallWonderTab)next);
    }

    private void SetTab(SmallWonderTab tab)
    {
        _journalModel.SetTab(tab);
        _scrollRow = 0;
        QueueRedraw();
    }

    private void MoveSelection(int delta)
    {
        _journalModel.MoveSelection(delta);
        EnsureSelectionVisible();
        QueueRedraw();
    }

    private void EnsureSelectionVisible()
    {
        int count = _journalModel.Rows.Count;
        int visible = RowsPerPage();
        if (count <= visible)
        {
            _scrollRow = 0;
            return;
        }

        if (_journalModel.SelectedIndex < _scrollRow)
        {
            _scrollRow = _journalModel.SelectedIndex;
        }
        else if (_journalModel.SelectedIndex >= _scrollRow + visible)
        {
            _scrollRow = _journalModel.SelectedIndex - visible + 1;
        }

        _scrollRow = Math.Clamp(_scrollRow, 0, count - visible);
    }

    private static int RowsPerPage() => (int)(ListHeight / RowHeight);

    private Vector2 ToLogical(Vector2 screen)
    {
        HudViewportTransform transform = HudLayoutModel.ComputeTransform(Size.X, Size.Y);
        if (transform.Scale <= 0.0001f)
        {
            return screen;
        }

        return new Vector2(
            (screen.X - transform.OffsetX) / transform.Scale,
            (screen.Y - transform.OffsetY) / transform.Scale);
    }

    private static Color RarityColor(SmallWonderRarity? rarity) => rarity switch
    {
        SmallWonderRarity.Common => new Color(0.55f, 0.72f, 0.86f, 1f),
        SmallWonderRarity.Uncommon => new Color(0f, 0.9f, 0.9f, 1f),
        SmallWonderRarity.Rare => new Color(1f, 0.85f, 0.3f, 1f),
        SmallWonderRarity.Legendary => new Color(1f, 0.55f, 0.85f, 1f),
        _ => TextDim,
    };

    private static Key ResolveKey(InputEventKey keyEvent)
    {
        uint code = keyEvent.PhysicalKeycode != Key.None ? (uint)keyEvent.PhysicalKeycode : (uint)keyEvent.Keycode;
        return (Key)code;
    }

    private static string FitSingleLine(Font font, string text, float maxWidth, int fontSize)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
        {
            return text;
        }

        int length = text.Length;
        while (length > 2)
        {
            length--;
            string candidate = text[..length].TrimEnd() + "…";
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
            {
                return candidate;
            }
        }

        return "…";
    }

    private static IReadOnlyList<string> Wrap(Font font, string text, float maxWidth, int fontSize, int maxLines)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || maxLines <= 0 || maxWidth <= 0f)
        {
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int index = 0;
        while (index < words.Length && lines.Count < maxLines)
        {
            string line = words[index];
            index++;
            while (index < words.Length)
            {
                string candidate = line + " " + words[index];
                if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, fontSize).X > maxWidth)
                {
                    break;
                }

                line = candidate;
                index++;
            }

            lines.Add(line);
        }

        if (index < words.Length && lines.Count > 0)
        {
            int last = lines.Count - 1;
            string suffix = " …";
            while (lines[last].Length > 2
                && font.GetStringSize(lines[last] + suffix, HorizontalAlignment.Left, -1f, fontSize).X > maxWidth)
            {
                lines[last] = lines[last][..^1].TrimEnd();
            }

            lines[last] += suffix;
        }

        return lines;
    }
}
