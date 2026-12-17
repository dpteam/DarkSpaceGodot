using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Input;
using DarkSpace.Core.Naming;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Автономная PS1-панель (640×480) «Названия построек»: фильтры по видам, детерминированное
/// превью по сиду, карточка выбранного имени с шаблоном/грамматикой и копирование в буфер.
/// </summary>
/// <remarks>
/// <para>
/// Панель рисует себя сама через <see cref="ThemeDB.FallbackFont"/>, не требует сцены, ассетов и
/// не подключена к миру. Вся логика имён живёт в <see cref="StructureNameGenerator"/> и
/// <see cref="StructureNamingService"/>; панель лишь вызывает детерминированный запрос
/// <see cref="StructureNameGenerator.Query"/> и ничего не меняет в реестре мира.
/// </para>
/// <para>
/// Клавиатура: W/S или ↑/↓ — выбор строки; A/D или ←/→ — фильтр вида; Q/E, PgUp/PgDn — страница;
/// Tab / Shift+Tab — фильтр; Enter/Space/C — скопировать имя; T — следующий сид; R — вернуть
/// исходный сид; Esc — закрыть. Мышь: наведение, клик по чипу/строке/кнопке, колесо — страница,
/// ПКМ — закрыть. Геймпад: D-pad/стик — выбор и фильтр, LB/RB — фильтр, LT/RT — страница,
/// A/X — копировать, Y — следующий сид, B/Back/Start — закрыть.
/// </para>
/// </remarks>
public partial class StructureNamesPanel : Control
{
    private const float PanelMarginX = 14f;
    private const float PanelMarginY = 10f;
    private const float InnerPadding = 14f;
    private const float TitleBaseline = 23f;
    private const float SubBaseline = 42f;
    private const float HeaderDividerY = 56f;
    private const float ChipsTop = 66f;
    private const float ChipHeight = 20f;
    private const float ChipGap = 4f;
    private const float ChipRowGap = 4f;
    private const int ChipsPerRow = 7;
    private const float ListTop = 124f;
    private const float ListWidth = 356f;
    private const float ColumnGap = 8f;
    private const float RowHeight = 32f;
    private const float RowGap = 2f;
    private const float ListHeight = (PreviewPageSize * RowHeight) + ((PreviewPageSize - 1) * RowGap);
    private const float CopyButtonHeight = 24f;
    private const float CopyButtonInset = 10f;
    private const float DetailInset = 10f;
    private const float StatusFromBottom = 28f;
    private const float FooterDividerFromBottom = 20f;
    private const float FooterBaselineFromBottom = 6f;
    private const int PreviewPageSize = 8;
    private const int PreviewPageCount = 8;
    private const int TitleFont = 15;
    private const int NameFont = 11;
    private const int BodyFont = 9;
    private const int SmallFont = 8;
    private const int DetailNameFont = 14;
    private const int DetailHeadingFont = 9;
    private const float ReferenceWidth = 640f;
    private const float ReferenceHeight = 480f;
    private const float JoyStickThreshold = 0.55f;
    private const float JoyTriggerThreshold = 0.55f;
    private const float JoyNavCooldownSeconds = 0.22f;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.97f);
    private static readonly Color RowBg = new(0.02f, 0.03f, 0.05f, 0.9f);
    private static readonly Color ChipBg = new(0.03f, 0.045f, 0.07f, 0.92f);

    private readonly List<StructureNamePreview> _items = new();
    private ulong _baseSeed;
    private int _seedVariant;
    private int _filterIndex;
    private int _selected;
    private int _page;
    private bool _isOpen;
    private bool _usingGamepad;
    private bool _statusIsNotice;
    private string _status = string.Empty;
    private int _hoveredChip = -1;
    private int _hoveredRow = -1;
    private bool _hoveredCopy;
    private float _joyCooldown;
    private ulong _openedFrame;

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Базовый мировой сид, заданный при открытии.</summary>
    public ulong WorldSeed => _baseSeed;

    /// <summary>Эффективный сид превью с учётом смены сида клавишей T.</summary>
    public ulong PreviewSeed => unchecked(_baseSeed + (ulong)_seedVariant);

    /// <summary>Индекс выбранного фильтра: 0 — все виды, 1..13 — виды в порядке <see cref="StructureKindInfo.All"/>.</summary>
    public int FilterIndex => _filterIndex;

    /// <summary>Выбранный фильтр вида или <see langword="null"/> для «все».</summary>
    public StructureKind? SelectedKindFilter
        => _filterIndex <= 0 ? null : StructureKindInfo.All[_filterIndex - 1];

    /// <summary>Индекс выбранной строки превью.</summary>
    public int SelectedIndex => _selected;

    /// <summary>Текущая страница превью (с нуля).</summary>
    public int CurrentPage => _page;

    /// <summary>Число строк на странице превью.</summary>
    public int PageSize => PreviewPageSize;

    /// <summary>Число страниц превью (по кругу).</summary>
    public int PageCount => PreviewPageCount;

    /// <summary>Строки текущего превью.</summary>
    public IReadOnlyList<StructureNamePreview> PreviewItems => _items;

    /// <summary>Выбранная строка превью или <see langword="null"/>.</summary>
    public StructureNamePreview? SelectedItem
        => _items.Count == 0 ? null : _items[Math.Clamp(_selected, 0, _items.Count - 1)];

    /// <summary>Имя выбранной строки или пустая строка.</summary>
    public string SelectedName => SelectedItem?.Name ?? string.Empty;

    /// <summary>Текущая строка статуса/подсказки под списком.</summary>
    public string StatusText => _status;

    /// <summary>Подсказка по управлению для текущего устройства ввода.</summary>
    public string Hint => BuildControlHint();

    /// <summary>Панель закрыта (Esc, ПКМ, B/Back/Start или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Имя скопировано в буфер обмена.</summary>
    public event Action<StructureNamePreview>? NameCopied;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>Открывает панель для мирового сида и необязательного начального фильтра вида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="kindFilter">Начальный вид или <see langword="null"/> для «все виды».</param>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    public void Open(ulong worldSeed, StructureKind? kindFilter = null)
    {
        int filterIndex = 0;
        if (kindFilter is { } kind)
        {
            if (!StructureKindInfo.IsDefined(kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kindFilter), kind, "Неизвестный вид постройки.");
            }

            filterIndex = IndexOfKind(kind) + 1;
        }

        _baseSeed = worldSeed;
        _seedVariant = 0;
        _filterIndex = filterIndex;
        _page = 0;
        _selected = 0;
        _status = string.Empty;
        _statusIsNotice = false;
        _hoveredChip = -1;
        _hoveredRow = -1;
        _hoveredCopy = false;
        _joyCooldown = 0f;
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        RefreshPreview();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает панель и поднимает <see cref="Closed"/> ровно один раз.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _items.Clear();
        _hoveredChip = -1;
        _hoveredRow = -1;
        _hoveredCopy = false;
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Задаёт новый базовый сид и сбрасывает смену сида/страницу/выбор.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public void SetWorldSeed(ulong worldSeed)
    {
        _baseSeed = worldSeed;
        _seedVariant = 0;
        _page = 0;
        _selected = 0;
        _status = string.Empty;
        _statusIsNotice = false;
        if (_isOpen)
        {
            RefreshPreview();
            QueueRedraw();
        }
    }

    /// <summary>Выбирает фильтр вида (или «все виды» при <see langword="null"/>).</summary>
    /// <param name="kind">Вид постройки или <see langword="null"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    public void SelectKindFilter(StructureKind? kind)
    {
        int index = 0;
        if (kind is { } value)
        {
            if (!StructureKindInfo.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(kind), value, "Неизвестный вид постройки.");
            }

            index = IndexOfKind(value) + 1;
        }

        ApplyFilter(index);
    }

    /// <summary>Сдвигает фильтр вида по кругу.</summary>
    /// <param name="delta">Сдвиг (±1).</param>
    public void CycleKindFilter(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        int count = StructureKindInfo.All.Count + 1;
        int next = (((_filterIndex + delta) % count) + count) % count;
        ApplyFilter(next);
    }

    /// <summary>Переводит выбор на следующую строку превью (по кругу).</summary>
    public void SelectNext() => MoveSelection(1);

    /// <summary>Переводит выбор на предыдущую строку превью (по кругу).</summary>
    public void SelectPrevious() => MoveSelection(-1);

    /// <summary>Переключает страницу превью по кругу.</summary>
    /// <param name="delta">Сдвиг страницы (±1).</param>
    public void ChangePage(int delta)
    {
        if (!_isOpen || delta == 0)
        {
            return;
        }

        int next = (((_page + delta) % PreviewPageCount) + PreviewPageCount) % PreviewPageCount;
        if (next == _page)
        {
            return;
        }

        _page = next;
        _selected = 0;
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Меняет сид превью на следующий вариант (+1) или возвращает базовый (0).</summary>
    /// <param name="delta">Сдвиг варианта сида; отрицательный сдвиг ограничивается нулём.</param>
    public void ShiftSeed(int delta)
    {
        if (!_isOpen)
        {
            return;
        }

        int next = Math.Max(0, _seedVariant + delta);
        if (next == _seedVariant)
        {
            return;
        }

        _seedVariant = next;
        _page = 0;
        _selected = 0;
        _status = "Сид превью: " + PreviewSeed.ToString(CultureInfo.InvariantCulture)
            + (_seedVariant == 0 ? " (исходный)" : " (вариант " + _seedVariant.ToString(CultureInfo.InvariantCulture) + ")");
        _statusIsNotice = true;
        RefreshPreview();
        QueueRedraw();
    }

    /// <summary>Копирует имя выбранной строки в буфер обмена и поднимает <see cref="NameCopied"/>.</summary>
    /// <returns><see langword="true"/>, если имя было скопировано.</returns>
    public bool CopySelectedName()
    {
        StructureNamePreview? item = SelectedItem;
        if (item is null)
        {
            return false;
        }

        DisplayServer.ClipboardSet(item.Name);
        _status = "Скопировано: «" + item.Name + "»";
        _statusIsNotice = true;
        NameCopied?.Invoke(item);
        QueueRedraw();
        return true;
    }

    /// <summary>Обрабатывает каноническое действие UI (для будущего роутера ввода).</summary>
    /// <param name="action">Действие управления.</param>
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
                MoveSelection(-1);
                return;
            case InputAction.UiDown:
                MoveSelection(1);
                return;
            case InputAction.UiLeft:
            case InputAction.UiTabPrev:
                CycleKindFilter(-1);
                return;
            case InputAction.UiRight:
            case InputAction.UiTabNext:
                CycleKindFilter(1);
                return;
            case InputAction.UiPageUp:
                ChangePage(-1);
                return;
            case InputAction.UiPageDown:
                ChangePage(1);
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                CopySelectedName();
                return;
        }
    }

    /// <summary>Обрабатывает клавишу напрямую (как если бы её нажал игрок).</summary>
    /// <param name="key">Клавиша Godot.</param>
    /// <param name="shift">Зажата ли Shift.</param>
    public void HandleKey(Key key, bool shift = false)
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
                MoveSelection(-1);
                return;
            case Key.Down:
            case Key.S:
                MoveSelection(1);
                return;
            case Key.Left:
            case Key.A:
                CycleKindFilter(-1);
                return;
            case Key.Right:
            case Key.D:
                CycleKindFilter(1);
                return;
            case Key.Tab:
                CycleKindFilter(shift ? -1 : 1);
                return;
            case Key.Pageup:
            case Key.Q:
                ChangePage(-1);
                return;
            case Key.Pagedown:
            case Key.E:
                ChangePage(1);
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.C:
                CopySelectedName();
                return;
            case Key.T:
                ShiftSeed(1);
                return;
            case Key.R:
                if (_seedVariant != 0)
                {
                    ShiftSeed(-_seedVariant);
                }

                return;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_joyCooldown > 0f)
        {
            _joyCooldown = Math.Max(0f, _joyCooldown - (float)delta);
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

        bool handled = false;
        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
                _usingGamepad = false;
                HandleKey(ResolveKey(key), key.ShiftPressed);
                handled = true;
                break;

            case InputEventMouseMotion motion:
                HandlePointer(PointerGestureTracker.ToLocal(this, motion.Position));
                handled = true;
                break;

            case InputEventMouseButton button:
                HandleMouseButton(button);
                handled = true;
                break;

            case InputEventJoypadButton joy when joy.Pressed:
                _usingGamepad = true;
                HandleJoyButton(joy.ButtonIndex);
                handled = true;
                break;

            case InputEventJoypadMotion motion:
                if (HandleJoyMotion(motion))
                {
                    handled = true;
                }

                break;
        }

        if (handled)
        {
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = CurrentSize();
        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        Rect2 panel = GetPanelRect();
        DrawRect(panel, PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(4f, 4f), panel.Size - new Vector2(8f, 8f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        DrawHeader(font, panel);
        DrawChips(font, panel);
        DrawList(font, panel);
        DrawDetail(font, panel);
        DrawStatusAndFooter(font, panel);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float x = panel.Position.X + InnerPadding;
        float y = panel.Position.Y;
        float innerWidth = panel.Size.X - (InnerPadding * 2f);
        DrawString(
            font,
            new Vector2(x, y + TitleBaseline),
            "НАЗВАНИЯ ПОСТРОЕК",
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            RunUiFormat.Green);

        string info = string.Create(
            CultureInfo.InvariantCulture,
            $"сид {PreviewSeed} · стр. {_page + 1}/{PreviewPageCount}");
        DrawString(
            font,
            new Vector2(x, y + TitleBaseline),
            RunUiFormat.FitSingleLine(font, info, innerWidth * 0.45f, BodyFont),
            HorizontalAlignment.Right,
            innerWidth,
            BodyFont,
            RunUiFormat.Cyan);

        string filterTitle = _filterIndex <= 0 ? "все виды" : StructureKindInfo.Title(SelectedKindFilter!.Value);
        string sub = "Детерминированное превью · фильтр: " + filterTitle + " · T — сменить сид";
        DrawString(
            font,
            new Vector2(x, y + SubBaseline),
            RunUiFormat.FitSingleLine(font, sub, innerWidth, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            RunUiFormat.TextDim);

        DrawLine(
            new Vector2(panel.Position.X + 12f, y + HeaderDividerY),
            new Vector2(panel.Position.X + panel.Size.X - 12f, y + HeaderDividerY),
            RunUiFormat.DimBorder,
            1f);
    }

    private void DrawChips(Font font, Rect2 panel)
    {
        int count = StructureKindInfo.All.Count + 1;
        for (int i = 0; i < count; i++)
        {
            Rect2 rect = GetChipRect(panel, i);
            bool active = i == _filterIndex;
            bool hovered = i == _hoveredChip;
            DrawRect(rect, active ? RunUiFormat.Highlight : ChipBg);
            DrawRect(
                rect,
                active ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : RunUiFormat.DimBorder,
                false,
                active ? 2f : 1f);
            string label = FilterLabel(i);
            DrawString(
                font,
                new Vector2(rect.Position.X + 2f, rect.Position.Y + 14f),
                RunUiFormat.FitSingleLine(font, label, rect.Size.X - 4f, SmallFont),
                HorizontalAlignment.Center,
                rect.Size.X - 4f,
                SmallFont,
                active ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : RunUiFormat.TextMain);
        }
    }

    private void DrawList(Font font, Rect2 panel)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            StructureNamePreview item = _items[i];
            Rect2 rect = GetRowRect(panel, i);
            bool selected = i == _selected;
            bool hovered = i == _hoveredRow;
            DrawRect(rect, selected ? RunUiFormat.Highlight : RowBg);
            DrawRect(
                rect,
                selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : RunUiFormat.DimBorder,
                false,
                selected ? 2f : 1f);

            string number = (i + 1).ToString("00", CultureInfo.InvariantCulture);
            DrawString(
                font,
                new Vector2(rect.Position.X + 6f, rect.Position.Y + 20f),
                number,
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                selected ? RunUiFormat.Green : RunUiFormat.TextDim);

            DrawString(
                font,
                new Vector2(rect.Position.X + 26f, rect.Position.Y + 21f),
                RunUiFormat.FitSingleLine(font, item.Name, rect.Size.X - 118f, NameFont),
                HorizontalAlignment.Left,
                -1f,
                NameFont,
                RunUiFormat.TextMain);

            DrawString(
                font,
                new Vector2(rect.Position.X + rect.Size.X - 88f, rect.Position.Y + 20f),
                RunUiFormat.FitSingleLine(font, item.KindTitle, 82f, SmallFont),
                HorizontalAlignment.Right,
                82f,
                SmallFont,
                selected ? RunUiFormat.Cyan : RunUiFormat.TextDim);
        }

        if (_items.Count == 0)
        {
            DrawString(
                font,
                new Vector2(panel.Position.X + InnerPadding, panel.Position.Y + ListTop + 18f),
                "Нет строк превью для выбранного фильтра.",
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                RunUiFormat.TextDim);
        }
    }

    private void DrawDetail(Font font, Rect2 panel)
    {
        Rect2 rect = GetDetailRect(panel);
        DrawRect(rect, RowBg);
        DrawRect(rect, RunUiFormat.DimBorder, false, 1f);

        float x = rect.Position.X + DetailInset;
        float y = rect.Position.Y;
        float width = rect.Size.X - (DetailInset * 2f);
        DrawString(
            font,
            new Vector2(x, y + 16f),
            "ВЫБРАННОЕ ИМЯ",
            HorizontalAlignment.Left,
            -1f,
            DetailHeadingFont,
            RunUiFormat.Cyan);

        StructureNamePreview? item = SelectedItem;
        if (item is null)
        {
            DrawString(
                font,
                new Vector2(x, y + 40f),
                "Выберите строку слева.",
                HorizontalAlignment.Left,
                -1f,
                BodyFont,
                RunUiFormat.TextDim);
            return;
        }

        DrawString(
            font,
            new Vector2(x, y + 38f),
            RunUiFormat.FitSingleLine(font, item.Name, width, DetailNameFont),
            HorizontalAlignment.Left,
            -1f,
            DetailNameFont,
            RunUiFormat.Green);
        DrawLine(
            new Vector2(x, y + 48f),
            new Vector2(x + width, y + 48f),
            RunUiFormat.DimBorder,
            1f);

        float lineY = y + 64f;
        DrawString(
            font,
            new Vector2(x, lineY),
            RunUiFormat.FitSingleLine(font, "Вид: " + item.KindTitle, width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            RunUiFormat.TextMain);
        lineY += 15f;
        DrawString(
            font,
            new Vector2(x, lineY),
            RunUiFormat.FitSingleLine(font, "Шаблон: " + item.PatternTitle, width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            RunUiFormat.TextMain);
        lineY += 15f;
        DrawString(
            font,
            new Vector2(x, lineY),
            RunUiFormat.FitSingleLine(font, "Каркас: " + item.PatternTemplate, width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            RunUiFormat.TextMain);
        lineY += 15f;
        DrawString(
            font,
            new Vector2(x, lineY),
            "Длина: " + item.DisplayLength.ToString(CultureInfo.InvariantCulture) + " / "
                + StructureNamingLimits.MaxDisplayLength.ToString(CultureInfo.InvariantCulture),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            RunUiFormat.TextDim);
        lineY += 17f;
        DrawWrapped(
            font,
            StructureNameCatalog.PatternInfo(item.Pattern).Grammar,
            x,
            lineY,
            width,
            3,
            SmallFont,
            RunUiFormat.TextDim,
            12f);

        Rect2 copy = GetCopyRect(panel);
        DrawRect(copy, _hoveredCopy ? RunUiFormat.Highlight : ChipBg);
        DrawRect(copy, _hoveredCopy ? RunUiFormat.Cyan : RunUiFormat.Green, false, 1f);
        DrawString(
            font,
            new Vector2(copy.Position.X, copy.Position.Y + 16f),
            "СКОПИРОВАТЬ",
            HorizontalAlignment.Center,
            copy.Size.X,
            BodyFont,
            _hoveredCopy ? RunUiFormat.Cyan : RunUiFormat.Green);
    }

    private void DrawStatusAndFooter(Font font, Rect2 panel)
    {
        float x = panel.Position.X + InnerPadding;
        float width = panel.Size.X - (InnerPadding * 2f);
        float statusBaseline = panel.Position.Y + panel.Size.Y - StatusFromBottom;
        string status = _status.Length > 0
            ? _status
            : "Подсказка: выберите имя и нажмите Enter — оно скопируется в буфер обмена.";
        DrawString(
            font,
            new Vector2(x, statusBaseline),
            RunUiFormat.FitSingleLine(font, status, width, BodyFont),
            HorizontalAlignment.Left,
            -1f,
            BodyFont,
            _status.Length > 0 && _statusIsNotice ? RunUiFormat.Green : RunUiFormat.TextDim);

        float dividerY = panel.Position.Y + panel.Size.Y - FooterDividerFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + 12f, dividerY),
            new Vector2(panel.Position.X + panel.Size.X - 12f, dividerY),
            RunUiFormat.DimBorder,
            1f);
        DrawString(
            font,
            new Vector2(x, panel.Position.Y + panel.Size.Y - FooterBaselineFromBottom),
            RunUiFormat.FitSingleLine(font, BuildControlHint(), width, SmallFont),
            HorizontalAlignment.Center,
            width,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private string BuildControlHint()
    {
        return _usingGamepad
            ? "D-pad/стик — выбор и фильтр · LB/RB — фильтр · LT/RT — стр. · A/X — копировать · Y — сид · B — закрыть"
            : "W/S — выбор · A/D или ←/→ — фильтр · Q/E — стр. · Enter — копировать · T — сид · R — сброс · Esc — закрыть";
    }

    private void RefreshPreview()
    {
        _items.Clear();
        IReadOnlyList<StructureNamePreview> result = StructureNameGenerator.Query(
            PreviewSeed,
            SelectedKindFilter,
            PreviewPageSize,
            _page);
        for (int i = 0; i < result.Count; i++)
        {
            _items.Add(result[i]);
        }

        _selected = _items.Count == 0 ? 0 : Math.Clamp(_selected, 0, _items.Count - 1);
        _hoveredRow = -1;
    }

    private void ApplyFilter(int index)
    {
        if (!_isOpen)
        {
            _filterIndex = index;
            return;
        }

        if (index == _filterIndex)
        {
            return;
        }

        _filterIndex = index;
        _page = 0;
        _selected = 0;
        _status = string.Empty;
        _statusIsNotice = false;
        RefreshPreview();
        QueueRedraw();
    }

    private void MoveSelection(int delta)
    {
        if (_items.Count == 0 || delta == 0)
        {
            return;
        }

        int next = (((_selected + delta) % _items.Count) + _items.Count) % _items.Count;
        if (next == _selected)
        {
            return;
        }

        _selected = next;
        _status = string.Empty;
        _statusIsNotice = false;
        QueueRedraw();
    }

    private void HandlePointer(Vector2 local)
    {
        Rect2 panel = GetPanelRect();
        int chip = HitTestChip(panel, local);
        int row = HitTestRow(panel, local);
        bool copy = GetCopyRect(panel).HasPoint(local);
        bool changed = false;
        if (chip != _hoveredChip)
        {
            _hoveredChip = chip;
            changed = true;
        }

        if (row != _hoveredRow)
        {
            _hoveredRow = row;
            changed = true;
        }

        if (row >= 0 && row < _items.Count && row != _selected)
        {
            _selected = row;
            _status = string.Empty;
            _statusIsNotice = false;
            changed = true;
        }

        if (copy != _hoveredCopy)
        {
            _hoveredCopy = copy;
            changed = true;
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (button.ButtonIndex == MouseButton.Right)
        {
            if (button.Pressed)
            {
                Close();
            }

            return;
        }

        if (!button.Pressed)
        {
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelDown)
        {
            ChangePage(1);
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelUp)
        {
            ChangePage(-1);
            return;
        }

        if (button.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, button.Position);
        Rect2 panel = GetPanelRect();
        int chip = HitTestChip(panel, local);
        if (chip >= 0)
        {
            ApplyFilter(chip);
            return;
        }

        if (GetCopyRect(panel).HasPoint(local))
        {
            CopySelectedName();
            return;
        }

        int row = HitTestRow(panel, local);
        if (row >= 0 && row < _items.Count)
        {
            if (_selected == row)
            {
                CopySelectedName();
            }
            else
            {
                _selected = row;
                _status = string.Empty;
                _statusIsNotice = false;
                QueueRedraw();
            }
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.DpadUp:
                MoveSelection(-1);
                break;
            case JoyButton.DpadDown:
                MoveSelection(1);
                break;
            case JoyButton.DpadLeft:
            case JoyButton.LeftShoulder:
                CycleKindFilter(-1);
                break;
            case JoyButton.DpadRight:
            case JoyButton.RightShoulder:
                CycleKindFilter(1);
                break;
            case JoyButton.A:
            case JoyButton.X:
                CopySelectedName();
                break;
            case JoyButton.Y:
                ShiftSeed(1);
                break;
            case JoyButton.B:
            case JoyButton.Back:
            case JoyButton.Start:
                Close();
                break;
        }
    }

    private bool HandleJoyMotion(InputEventJoypadMotion motion)
    {
        if (_joyCooldown > 0f)
        {
            return false;
        }

        if (motion.Axis == JoyAxis.LeftY && Math.Abs(motion.AxisValue) >= JoyStickThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            MoveSelection(motion.AxisValue > 0f ? 1 : -1);
            return true;
        }

        if (motion.Axis == JoyAxis.LeftX && Math.Abs(motion.AxisValue) >= JoyStickThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            CycleKindFilter(motion.AxisValue > 0f ? 1 : -1);
            return true;
        }

        if (motion.Axis == JoyAxis.TriggerLeft && motion.AxisValue >= JoyTriggerThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            ChangePage(-1);
            return true;
        }

        if (motion.Axis == JoyAxis.TriggerRight && motion.AxisValue >= JoyTriggerThreshold)
        {
            _joyCooldown = JoyNavCooldownSeconds;
            ChangePage(1);
            return true;
        }

        return false;
    }

    private Vector2 CurrentSize()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(ReferenceWidth, ReferenceHeight);
        }

        return size;
    }

    private Rect2 GetPanelRect()
    {
        Vector2 size = CurrentSize();
        return new Rect2(
            PanelMarginX,
            PanelMarginY,
            size.X - (PanelMarginX * 2f),
            size.Y - (PanelMarginY * 2f));
    }

    private Rect2 GetChipRect(Rect2 panel, int index)
    {
        float innerWidth = panel.Size.X - (InnerPadding * 2f);
        float chipWidth = (innerWidth - ((ChipsPerRow - 1) * ChipGap)) / ChipsPerRow;
        int row = index / ChipsPerRow;
        int column = index % ChipsPerRow;
        float x = panel.Position.X + InnerPadding + (column * (chipWidth + ChipGap));
        float y = panel.Position.Y + ChipsTop + (row * (ChipHeight + ChipRowGap));
        return new Rect2(x, y, chipWidth, ChipHeight);
    }

    private Rect2 GetRowRect(Rect2 panel, int index)
    {
        float x = panel.Position.X + InnerPadding;
        float y = panel.Position.Y + ListTop + (index * (RowHeight + RowGap));
        return new Rect2(x, y, ListWidth, RowHeight);
    }

    private Rect2 GetDetailRect(Rect2 panel)
    {
        float innerWidth = panel.Size.X - (InnerPadding * 2f);
        float x = panel.Position.X + InnerPadding + ListWidth + ColumnGap;
        float width = innerWidth - ListWidth - ColumnGap;
        return new Rect2(x, panel.Position.Y + ListTop, width, ListHeight);
    }

    private Rect2 GetCopyRect(Rect2 panel)
    {
        Rect2 detail = GetDetailRect(panel);
        return new Rect2(
            detail.Position.X + 8f,
            detail.Position.Y + detail.Size.Y - CopyButtonHeight - 8f,
            detail.Size.X - 16f,
            CopyButtonHeight);
    }

    private int HitTestChip(Rect2 panel, Vector2 position)
    {
        int count = StructureKindInfo.All.Count + 1;
        for (int i = 0; i < count; i++)
        {
            if (GetChipRect(panel, i).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private int HitTestRow(Rect2 panel, Vector2 position)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (GetRowRect(panel, i).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private static string FilterLabel(int index)
    {
        if (index <= 0)
        {
            return "ВСЕ";
        }

        return StructureKindInfo.Title(StructureKindInfo.All[index - 1]).ToUpperInvariant();
    }

    private static int IndexOfKind(StructureKind kind)
    {
        IReadOnlyList<StructureKind> all = StructureKindInfo.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] == kind)
            {
                return i;
            }
        }

        return -1;
    }

    private static Key ResolveKey(InputEventKey keyEvent)
    {
        Key physical = keyEvent.PhysicalKeycode;
        if (physical != Key.None)
        {
            return physical;
        }

        return keyEvent.Keycode;
    }

    private void DrawWrapped(
        Font font,
        string text,
        float x,
        float y,
        float width,
        int maxLines,
        int fontSize,
        Color color,
        float lineHeight)
    {
        if (string.IsNullOrWhiteSpace(text) || maxLines <= 0 || width <= 0f)
        {
            return;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        int line = 0;
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= width)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                DrawString(
                    font,
                    new Vector2(x, y + (line * lineHeight)),
                    current,
                    HorizontalAlignment.Left,
                    -1f,
                    fontSize,
                    color);
                line++;
                if (line >= maxLines)
                {
                    return;
                }
            }

            current = word;
        }

        if (current.Length > 0 && line < maxLines)
        {
            DrawString(
                font,
                new Vector2(x, y + (line * lineHeight)),
                FitLastLine(font, current, width, fontSize),
                HorizontalAlignment.Left,
                -1f,
                fontSize,
                color);
        }
    }

    private static string FitLastLine(Font font, string text, float width, int fontSize)
    {
        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X <= width)
        {
            return text;
        }

        const string Ellipsis = "…";
        int length = text.Length;
        while (length > 1)
        {
            length--;
            string candidate = text[..length].TrimEnd() + Ellipsis;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= width)
            {
                return candidate;
            }
        }

        return Ellipsis;
    }

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }
}
