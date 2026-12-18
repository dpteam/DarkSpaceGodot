using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Diary;
using DarkSpace.Core.Input;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-панель дневника пилота (640×480): вкладки «Записи/Поиск/Главы/Сводка», список с
/// группировкой, карточка чтения (текст, место, важность, тон, глава, теги, участники, связи)
/// и редактор ручной заметки (заголовок/текст/теги/глава/цвет/закрепление).
/// </summary>
/// <remarks>
/// <para>
/// Панель — самостоятельное тонкое представление чистой логики
/// <see cref="DiaryState"/>, <see cref="DiaryManualNotes"/>, <see cref="DiarySearchEngine"/>,
/// <see cref="DiaryVoice"/> и <see cref="DiaryExport"/>. Она не создаёт сцену/ассеты, не
/// зависит от <c>SystemFlightView</c> и не трогает состояние мира: хост открывает её из паузы,
/// меню, хаба или бортового компьютера и подписывается на <see cref="DiaryChanged"/> /
/// <see cref="Closed"/>, чтобы сохранить JSON дневника или вернуть ввод.
/// </para>
/// <para>
/// Управление: W/S или ↑/↓ — выбор записи (в «Сводке» — прокрутка); Tab/Shift+Tab, Q/E, 1–4 —
/// вкладки; Enter/Space — открыть заметку в редакторе; N — новая заметка; P — закрепить;
/// C — цвет; Delete — удалить (два нажатия); / — поиск; F/T/G — фильтр/сортировка/группировка;
/// Esc/ПКМ — закрыть или отменить ввод. Мышь: вкладки, строки (двойной клик — редактор),
/// кнопки карточки, колесо — прокрутка, ПКМ — назад. Тач: тап/двойной тап. Геймпад: D-pad —
/// выбор, L/R или Tab-кнопки — вкладки, A — редактор/сохранить, X — новая, Y — закрепить,
/// H/Select — цвет, B — назад; в редакторе D-pad переключает поля/цвет, A сохраняет, B отменяет.
/// </para>
/// </remarks>
public partial class DiaryPanel : Control, IUiHandTarget
{
    // Сетка логического кадра 640×480.
    private const int PanelX = 10;
    private const int PanelY = 8;
    private const int PanelWidth = 620;
    private const int PanelHeight = 464;
    private const int HeaderLeft = 20;
    private const int HeaderRight = 620;
    private const int HeaderTitleBaseline = 30;
    private const int HeaderSeparatorY = 38;
    private const int TabsTop = 42;
    private const int TabHeight = 18;
    private const int TabWidth = 146;
    private const int TabGap = 6;
    private const int InfoBaseline = 71;
    private const int ListLeft = 18;
    private const int ListTop = 76;
    private const int ListWidth = 292;
    private const int ListHeight = 340;
    private const int RowHeight = 22;
    private const int CardLeft = 316;
    private const int CardTop = 76;
    private const int CardWidth = 306;
    private const int CardHeight = 340;
    private const int CardPadding = 8;
    private const int SummaryLeft = 18;
    private const int SummaryTop = 76;
    private const int SummaryWidth = 604;
    private const int SummaryHeight = 340;
    private const int FooterSeparatorY = 422;
    private const int FooterHintBaseline = 436;
    private const int FooterHintBaselineSecond = 449;
    private const int FooterStatusBaseline = 463;
    private const int BodyFontSize = 11;
    private const int SmallFontSize = 9;
    private const int TinyFontSize = 8;
    private const int SectionFontSize = 12;
    private const int TitleFontSize = 16;
    private const float StatusSeconds = 4.0f;
    private const int DetailLineHeight = 12;
    private const int DetailTopOffset = 58;
    private const int DetailBottomOffset = 54;
    private const int EditorFieldCount = 6;
    private const int SearchMaxLength = 48;
    private const int TagsEditMaxLength = 160;

    private static readonly string[] TabTitles = { "ЗАПИСИ", "ПОИСК", "ГЛАВЫ", "СВОДКА" };
    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.82f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color PanelBorder = new(0.4f, 0.95f, 0.75f, 0.95f);
    private static readonly Color InnerBorder = new(0f, 0.9f, 0.9f, 0.28f);
    private static readonly Color ListBackground = new(0.005f, 0.012f, 0.026f, 0.96f);
    private static readonly Color CardBackground = new(0.022f, 0.032f, 0.052f, 0.96f);
    private static readonly Color ListBorder = new(0f, 0.9f, 0.9f, 0.42f);
    private static readonly Color SelectedBackground = new(1f, 0.85f, 0.3f, 0.18f);
    private static readonly Color HoverBackground = new(0.1f, 0.24f, 0.3f, 0.35f);
    private static readonly Color HeaderBackground = new(0.03f, 0.06f, 0.08f, 0.92f);
    private static readonly Color ButtonBackground = new(0.03f, 0.06f, 0.09f, 0.94f);
    private static readonly Color ModalBackground = new(0.012f, 0.022f, 0.04f, 0.99f);
    private static readonly Color FieldBackground = new(0.02f, 0.035f, 0.055f, 0.98f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color Accent = new(0f, 0.9f, 0.9f, 1f);
    private static readonly Color Yellow = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color Pink = new(1f, 0.55f, 0.85f, 1f);
    private static readonly Color ErrorColor = new(1f, 0.42f, 0.36f);
    private static readonly Color TextMain = new(0.92f, 0.96f, 1f, 1f);
    private static readonly Color TextDim = new(0.58f, 0.66f, 0.76f, 1f);

    private static readonly Rect2 PanelRect = new(PanelX, PanelY, PanelWidth, PanelHeight);
    private static readonly Rect2 NewButtonRect = new(532, 16, 88, 18);
    private static readonly Rect2 InfoRect = new(18, 62, 604, 11);
    private static readonly Rect2 ListRect = new(ListLeft, ListTop, ListWidth, ListHeight);
    private static readonly Rect2 CardRect = new(CardLeft, CardTop, CardWidth, CardHeight);
    private static readonly Rect2 SummaryRect = new(SummaryLeft, SummaryTop, SummaryWidth, SummaryHeight);
    private static readonly Rect2 EditButtonRect = new(CardLeft + CardPadding, CardTop + CardHeight - 48, 88, 19);
    private static readonly Rect2 PinButtonRect = new(CardLeft + CardPadding + 92, CardTop + CardHeight - 48, 88, 19);
    private static readonly Rect2 ColorButtonRect = new(CardLeft + CardPadding + 184, CardTop + CardHeight - 48, 104, 19);
    private static readonly Rect2 DeleteButtonRect = new(CardLeft + CardPadding, CardTop + CardHeight - 25, 88, 19);
    private static readonly Rect2 EditorRect = new(90, 88, 460, 304);
    private static readonly Rect2 SearchModalRect = new(130, 176, 380, 78);

    private enum Tab
    {
        List = 0,
        Search = 1,
        Chapters = 2,
        Summary = 3,
    }

    private enum EditKind
    {
        None = 0,
        Search = 1,
        Note = 2,
    }

    private readonly record struct RowEntry(bool IsHeader, string Header, DiaryEntry? Entry, int Score);

    private readonly List<RowEntry> _rows = new(64);
    private readonly PointerGestureTracker _touch = new();
    private DiaryState? _state;
    private ulong _worldSeed;
    private long _nowSecond;
    private DiaryPlace _place = DiaryPlace.Empty;
    private bool _open;
    private Tab _tab = Tab.List;
    private string _search = string.Empty;
    private int _filterIndex;
    private int _sortIndex;
    private int _groupIndex;
    private ulong _selectedId;
    private int _scroll;
    private int _detailScroll;
    private int _summaryScroll;
    private DiarySearchResult? _result;
    private string _summaryText = string.Empty;
    private string[] _summaryLines = Array.Empty<string>();
    private string[] _detailLines = Array.Empty<string>();
    private ulong _detailEntryId;
    private bool _detailDirty = true;
    private int _detailVisibleLines = 1;
    private int _summaryVisibleLines = 1;
    private Vector2 _hoverPos = new(-1f, -1f);
    private bool _suppressed;
    private string _statusText = string.Empty;
    private Color _statusColor = Green;
    private float _statusLeft;
    private readonly List<Rect2> _tabRects = new(4);

    // Редактор заметки и поиск.
    private EditKind _editKind;
    private ulong _editId;
    private DiaryNoteDraft _baseDraft = new();
    private string _editTitle = string.Empty;
    private string _editBody = string.Empty;
    private string _editTags = string.Empty;
    private string _editChapter = string.Empty;
    private DiaryNoteColor _editColor = DiaryNoteColor.Default;
    private bool _editPinned;
    private int _editField;
    private string _editError = string.Empty;
    private string _searchBuffer = string.Empty;
    private ulong _pendingDeleteId;

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _open;

    /// <summary>Текущая вкладка (0 — записи, 1 — поиск, 2 — главы, 3 — сводка).</summary>
    public int SelectedTab => (int)_tab;

    /// <summary>Текущая поисковая строка.</summary>
    public string SearchText => _search;

    /// <summary>Выбранная запись или <see langword="null"/>.</summary>
    public DiaryEntry? SelectedEntry => _state?.Store.Get(_selectedId);

    /// <summary>Открыт ли редактор/поиск.</summary>
    public bool EditModeOpen => _editKind != EditKind.None;

    /// <summary>Последняя строка статуса.</summary>
    public string StatusText => _statusText;

    /// <summary>Панель изменила дневник (хост сохраняет JSON).</summary>
    public event Action? DiaryChanged;

    /// <summary>Панель запросила закрытие (Esc/ПКМ/B/кнопка).</summary>
    public event Action? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetProcess(true);
        Visible = false;
    }

    /// <summary>Открывает дневник на текущем состоянии игрока.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    /// <param name="place">Текущее место (для новых заметок; необязательно).</param>
    public void Open(DiaryState state, long gameSecond, DiaryPlace? place = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        _worldSeed = state.WorldSeed;
        _nowSecond = Math.Max(0L, gameSecond);
        _place = place ?? DiaryPlace.Empty;
        _tab = Tab.List;
        _search = string.Empty;
        _filterIndex = 0;
        _sortIndex = 0;
        _groupIndex = 0;
        _selectedId = 0UL;
        _scroll = 0;
        _detailScroll = 0;
        _summaryScroll = 0;
        _pendingDeleteId = 0UL;
        _editKind = EditKind.None;
        _editError = string.Empty;
        _suppressed = false;
        _statusText = string.Empty;
        _statusLeft = 0f;
        _summaryText = string.Empty;
        _summaryLines = Array.Empty<string>();
        _detailDirty = true;
        _hoverPos = new Vector2(-1f, -1f);
        _open = true;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        SetProcess(true);
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.Diary);
        RebuildView();
        ShowStatus("ДНЕВНИК ПИЛОТА: " + DiaryManualNotes.FormatCount(state.Store.Count), Green);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        QueueRedraw();
    }

    /// <summary>Обновляет данные без сброса вкладки, поиска и выбранной записи.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="gameSecond">Текущая игровая секунда.</param>
    public void Refresh(DiaryState state, long gameSecond)
    {
        if (state is null || !_open)
        {
            return;
        }

        _state = state;
        _worldSeed = state.WorldSeed;
        _nowSecond = Math.Max(0L, gameSecond);
        RebuildView();
        QueueRedraw();
    }

    /// <summary>Подавляет ввод (например, пока поверх открыт системный диалог).</summary>
    /// <param name="suppressed">Подавить ввод.</param>
    public void SetInputSuppressed(bool suppressed) => _suppressed = suppressed;

    /// <summary>Закрывает панель без события <see cref="Closed"/>.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _editKind = EditKind.None;
        _pendingDeleteId = 0UL;
        _suppressed = false;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        _hoverPos = new Vector2(-1f, -1f);
        QueueRedraw();
    }

    /// <summary>Запрашивает закрытие; если хост не подписан — закрывается сама.</summary>
    public void RequestClose()
    {
        Closed?.Invoke();
        if (_open)
        {
            Close();
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition) => _open && Visible;

    /// <summary>Меняет тон дневника по кругу и сообщает хосту.</summary>
    /// <param name="delta">Сдвиг по списку тонов.</param>
    public void CycleTone(int delta)
    {
        if (_state is null)
        {
            return;
        }

        _state.Tone = DiaryVoice.CycleTone(_state.Tone, delta);
        RebuildView();
        NotifyChanged();
        ShowStatus("ТОН: " + DiaryText.ToneLabel(_state.Tone), Accent);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open)
        {
            return;
        }

        if (_statusLeft > 0f)
        {
            _statusLeft = Mathf.Max(0f, _statusLeft - Math.Max(0f, (float)delta));
            if (_statusLeft <= 0f)
            {
                _statusText = string.Empty;
            }
        }

        ProcessGamepadInput();
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || _suppressed)
        {
            return;
        }

        if (@event is InputEventKey { Pressed: true } keyEvent && !keyEvent.Echo)
        {
            if (_editKind == EditKind.Note)
            {
                HandleEditorKey(keyEvent);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_editKind == EditKind.Search)
            {
                HandleSearchKey(keyEvent);
                GetViewport().SetInputAsHandled();
                return;
            }

            HandleNormalKey(keyEvent);
            GetViewport().SetInputAsHandled();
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
                _hoverPos = motion.Position;
                QueueRedraw();
                break;
            case InputEventMouseButton button:
                HandleMouseButton(button);
                break;
            case InputEventScreenTouch touch:
                if (touch.Pressed)
                {
                    _hoverPos = touch.Position;
                    HandleTap(touch.Position, doubleTap: false);
                    AcceptEvent();
                }

                break;
        }
    }

    // ---------------------------------------------------------------------
    // Ввод: клавиатура, мышь, тач, геймпад
    // ---------------------------------------------------------------------

    private void HandleNormalKey(InputEventKey keyEvent)
    {
        Key key = ResolveKey(keyEvent);
        if (key != Key.Delete)
        {
            ClearPendingDelete();
        }

        if (key == Key.U)
        {
            // U — та же горячая клавиша, что открыла дневник: повторное нажатие закрывает панель.
            RequestClose();
            return;
        }

        if (_tab == Tab.Summary)
        {
            switch (key)
            {
                case Key.Escape:
                    RequestClose();
                    return;
                case Key.Tab:
                    SetTab((int)_tab + (keyEvent.ShiftPressed ? -1 : 1));
                    return;
                case Key.Q:
                    SetTab((int)_tab - 1);
                    return;
                case Key.E:
                    SetTab((int)_tab + 1);
                    return;
                case Key.Up:
                case Key.W:
                case Key.Pageup:
                    ScrollSummary(-(key == Key.Pageup ? 12 : 1));
                    return;
                case Key.Down:
                case Key.S:
                case Key.Pagedown:
                    ScrollSummary(key == Key.Pagedown ? 12 : 1);
                    return;
                case Key.Home:
                    _summaryScroll = 0;
                    return;
                case Key.End:
                    _summaryScroll = int.MaxValue / 2;
                    ClampSummaryScroll();
                    return;
                case Key.N:
                    BeginNewNote();
                    return;
                case Key.F:
                    CycleFilter(1);
                    return;
                case Key.T:
                    CycleSort();
                    return;
                case Key.G:
                    CycleGroup();
                    return;
                case Key.Slash:
                    BeginSearchEdit();
                    return;
            }

            if (key is >= Key.Key1 and <= Key.Key4)
            {
                SetTab((int)(key - Key.Key1));
            }

            return;
        }

        switch (key)
        {
            case Key.Escape:
                RequestClose();
                return;
            case Key.Tab:
                SetTab((int)_tab + (keyEvent.ShiftPressed ? -1 : 1));
                return;
            case Key.Q:
                SetTab((int)_tab - 1);
                return;
            case Key.E:
                SetTab((int)_tab + 1);
                return;
            case Key.Up:
            case Key.W:
                MoveSelection(-1);
                return;
            case Key.Down:
            case Key.S:
                MoveSelection(1);
                return;
            case Key.Pageup:
                ScrollList(-VisibleRowCount());
                return;
            case Key.Pagedown:
                ScrollList(VisibleRowCount());
                return;
            case Key.Home:
                SelectBoundary(first: true);
                return;
            case Key.End:
                SelectBoundary(first: false);
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                EditSelected();
                return;
            case Key.N:
                BeginNewNote();
                return;
            case Key.P:
                TogglePinSelected();
                return;
            case Key.C:
                CycleColorSelected(1);
                return;
            case Key.Delete:
                DeleteSelected();
                return;
            case Key.Slash:
                BeginSearchEdit();
                return;
            case Key.F:
                CycleFilter(1);
                return;
            case Key.T:
                CycleSort();
                return;
            case Key.G:
                CycleGroup();
                return;
        }

        if (key is >= Key.Key1 and <= Key.Key4)
        {
            SetTab((int)(key - Key.Key1));
        }
    }

    private void HandleEditorKey(InputEventKey keyEvent)
    {
        Key key = ResolveKey(keyEvent);
        switch (key)
        {
            case Key.Escape:
                CancelEditor();
                return;
            case Key.Enter:
            case Key.KpEnter:
                SaveEditor();
                return;
            case Key.Tab:
                MoveEditorField(keyEvent.ShiftPressed ? -1 : 1);
                return;
            case Key.Up:
                MoveEditorField(-1);
                return;
            case Key.Down:
                MoveEditorField(1);
                return;
            case Key.Left:
                AdjustEditorChoice(-1);
                return;
            case Key.Right:
                AdjustEditorChoice(1);
                return;
            case Key.Backspace:
                BackspaceEditorField();
                return;
        }

        if (_editField > (int)EditorField.Pinned || keyEvent.Unicode < 32 || char.IsControl((char)keyEvent.Unicode))
        {
            return;
        }

        string add = ((char)keyEvent.Unicode).ToString();
        switch ((EditorField)_editField)
        {
            case EditorField.Title:
                if (_editTitle.Length < DiaryEntry.MaxTitleLength)
                {
                    _editTitle += add;
                }

                break;
            case EditorField.Body:
                if (_editBody.Length < DiaryEntry.MaxTextLength)
                {
                    _editBody += add;
                }

                break;
            case EditorField.Tags:
                if (_editTags.Length < TagsEditMaxLength)
                {
                    _editTags += add;
                }

                break;
            case EditorField.Chapter:
                if (_editChapter.Length < DiaryEntry.MaxChapterLength)
                {
                    _editChapter += add;
                }

                break;
        }
    }

    private void HandleSearchKey(InputEventKey keyEvent)
    {
        Key key = ResolveKey(keyEvent);
        switch (key)
        {
            case Key.Escape:
                _editKind = EditKind.None;
                _searchBuffer = string.Empty;
                return;
            case Key.Enter:
            case Key.KpEnter:
                CommitSearch();
                return;
            case Key.Backspace:
                _searchBuffer = RemoveLastTextElement(_searchBuffer);
                return;
        }

        if (_searchBuffer.Length < SearchMaxLength && keyEvent.Unicode >= 32 && !char.IsControl((char)keyEvent.Unicode))
        {
            _searchBuffer += ((char)keyEvent.Unicode).ToString();
        }
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (_editKind == EditKind.Note)
        {
            if (button.Pressed && button.ButtonIndex == MouseButton.Left)
            {
                HandleEditorClick(button.Position);
            }
            else if (button.Pressed && button.ButtonIndex == MouseButton.Right)
            {
                CancelEditor();
            }

            AcceptEvent();
            return;
        }

        if (_editKind == EditKind.Search)
        {
            if (button.Pressed && button.ButtonIndex == MouseButton.Right)
            {
                _editKind = EditKind.None;
                _searchBuffer = string.Empty;
            }

            AcceptEvent();
            return;
        }

        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp:
                if (button.Pressed)
                {
                    ScrollByPosition(button.Position, -2);
                }

                AcceptEvent();
                return;
            case MouseButton.WheelDown:
                if (button.Pressed)
                {
                    ScrollByPosition(button.Position, 2);
                }

                AcceptEvent();
                return;
            case MouseButton.Right:
                if (button.Pressed)
                {
                    RequestClose();
                }

                AcceptEvent();
                return;
            case MouseButton.Left:
                if (button.Pressed)
                {
                    HandleTap(button.Position, button.DoubleClick);
                }

                AcceptEvent();
                return;
        }
    }

    private void HandleTap(Vector2 position, bool doubleTap)
    {
        if (_editKind != EditKind.None)
        {
            if (_editKind == EditKind.Note)
            {
                HandleEditorClick(position);
            }

            return;
        }

        if (NewButtonRect.HasPoint(position))
        {
            AudioDirector.PlayUi(UiCue.Click, -6f);
            BeginNewNote();
            return;
        }

        for (int i = 0; i < _tabRects.Count; i++)
        {
            if (_tabRects[i].HasPoint(position))
            {
                AudioDirector.PlayUi(UiCue.Click, -6f);
                SetTab(i);
                return;
            }
        }

        if (_tab == Tab.Search && InfoRect.HasPoint(position))
        {
            BeginSearchEdit();
            return;
        }

        if (_tab == Tab.Summary)
        {
            return;
        }

        bool isDeleteClick = DeleteButtonRect.HasPoint(position);
        if (!isDeleteClick)
        {
            ClearPendingDelete();
        }
        else
        {
            DeleteSelected();
            return;
        }

        if (EditButtonRect.HasPoint(position))
        {
            EditSelected();
            return;
        }

        if (PinButtonRect.HasPoint(position))
        {
            TogglePinSelected();
            return;
        }

        if (ColorButtonRect.HasPoint(position))
        {
            CycleColorSelected(1);
            return;
        }

        if (!ListRect.HasPoint(position))
        {
            return;
        }

        int row = _scroll + (int)((position.Y - ListTop) / RowHeight);
        if (row < 0 || row >= _rows.Count || _rows[row].IsHeader || _rows[row].Entry is null)
        {
            return;
        }

        DiaryEntry entry = _rows[row].Entry!;
        bool changed = SelectEntry(entry.Id);
        if (changed)
        {
            AudioDirector.PlayUi(UiCue.Hover, -8f);
        }

        if (doubleTap && entry.Kind == DiaryEntryKind.Manual)
        {
            BeginEditEntry(entry);
        }
    }

    private void ProcessGamepadInput()
    {
        if (!_open || _suppressed || Controls.LastDevice == InputDeviceKind.KeyboardMouse)
        {
            return;
        }

        if (_editKind == EditKind.Search)
        {
            if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
            {
                _editKind = EditKind.None;
                _searchBuffer = string.Empty;
            }
            else if (Controls.PressedOnce(InputAction.UiConfirm))
            {
                CommitSearch();
            }

            return;
        }

        if (_editKind == EditKind.Note)
        {
            if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
            {
                CancelEditor();
                return;
            }

            if (Controls.PressedOnce(InputAction.UiConfirm))
            {
                SaveEditor();
                return;
            }

            if (Controls.RepeatPressed(InputAction.UiUp))
            {
                MoveEditorField(-1);
            }
            else if (Controls.RepeatPressed(InputAction.UiDown))
            {
                MoveEditorField(1);
            }

            if (Controls.PressedOnce(InputAction.UiLeft))
            {
                AdjustEditorChoice(-1);
            }
            else if (Controls.PressedOnce(InputAction.UiRight))
            {
                AdjustEditorChoice(1);
            }

            if (Controls.PressedOnce(InputAction.MapSetTarget))
            {
                _editPinned = !_editPinned;
            }

            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            RequestClose();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiTabNext))
        {
            SetTab((int)_tab + 1);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiTabPrev))
        {
            SetTab((int)_tab - 1);
            return;
        }

        if (_tab == Tab.Summary)
        {
            if (Controls.RepeatPressed(InputAction.UiUp))
            {
                ScrollSummary(-1);
            }
            else if (Controls.RepeatPressed(InputAction.UiDown))
            {
                ScrollSummary(1);
            }

            if (Controls.PressedOnce(InputAction.MissionAbandon))
            {
                BeginNewNote();
            }

            if (Controls.PressedOnce(InputAction.FlightChat))
            {
                BeginSearchEdit();
            }

            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            MoveSelection(-1);
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            MoveSelection(1);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            EditSelected();
            return;
        }

        if (Controls.PressedOnce(InputAction.MissionAbandon))
        {
            BeginNewNote();
            return;
        }

        if (Controls.PressedOnce(InputAction.MapSetTarget))
        {
            TogglePinSelected();
            return;
        }

        if (Controls.PressedOnce(InputAction.GuideToggle))
        {
            CycleColorSelected(1);
            return;
        }

        if (Controls.PressedOnce(InputAction.ShipInterior))
        {
            CycleGroup();
            return;
        }

        if (_tab == Tab.Search)
        {
            if (Controls.PressedOnce(InputAction.UiLeft))
            {
                CycleFilter(-1);
                return;
            }

            if (Controls.PressedOnce(InputAction.UiRight))
            {
                CycleFilter(1);
                return;
            }
        }

        if (Controls.PressedOnce(InputAction.UiLeft))
        {
            SetTab((int)_tab - 1);
        }
        else if (Controls.PressedOnce(InputAction.UiRight))
        {
            SetTab((int)_tab + 1);
        }
    }

    // ---------------------------------------------------------------------
    // Действия с дневником
    // ---------------------------------------------------------------------

    private void SetTab(int index)
    {
        int count = TabTitles.Length;
        int next = ((index % count) + count) % count;
        if ((int)_tab == next)
        {
            return;
        }

        _tab = (Tab)next;
        _scroll = 0;
        _detailScroll = 0;
        _summaryScroll = 0;
        _editKind = EditKind.None;
        ClearPendingDelete();
        RebuildView();
        AudioDirector.PlayUi(UiCue.Click, -8f);
        QueueRedraw();
    }

    private void RebuildView()
    {
        _rows.Clear();
        _result = null;
        _detailDirty = true;
        if (_state is null)
        {
            return;
        }

        if (_tab == Tab.Summary)
        {
            RebuildSummary();
            return;
        }

        DiarySearchRequest request = BuildRequest();
        _result = DiarySearchEngine.Search(_state.Store, request);
        if (_result.Groups.Count > 0)
        {
            for (int g = 0; g < _result.Groups.Count; g++)
            {
                DiarySearchGroup group = _result.Groups[g];
                _rows.Add(new RowEntry(true, group.Title.ToUpperInvariant() + " (" + group.Count.ToString(CultureInfo.InvariantCulture) + ")", null, 0));
                for (int i = 0; i < group.Hits.Count; i++)
                {
                    DiarySearchHit hit = group.Hits[i];
                    _rows.Add(new RowEntry(false, string.Empty, hit.Entry, hit.Score));
                }
            }
        }
        else
        {
            for (int i = 0; i < _result.Hits.Count; i++)
            {
                DiarySearchHit hit = _result.Hits[i];
                _rows.Add(new RowEntry(false, string.Empty, hit.Entry, hit.Score));
            }
        }

        if (!ContainsEntry(_selectedId))
        {
            _selectedId = FirstEntryId();
            _detailScroll = 0;
        }

        ClampScroll();
        EnsureSelectedVisible();
    }

    private DiarySearchRequest BuildRequest()
    {
        switch (_tab)
        {
            case Tab.List:
            case Tab.Chapters:
                return new DiarySearchRequest
                {
                    Sort = DiarySortOrder.NewestFirst,
                    GroupBy = _tab == Tab.Chapters ? DiaryGroupBy.Chapter : DiaryGroupBy.None,
                    RankByRelevance = false,
                };
            default:
                return BuildSearchRequest();
        }
    }

    private DiarySearchRequest BuildSearchRequest()
    {
        DiaryEntryKind? kind = null;
        bool? pinned = null;
        DiaryImportance? minImportance = null;
        switch (_filterIndex)
        {
            case 1:
                kind = DiaryEntryKind.Manual;
                break;
            case 2:
                kind = DiaryEntryKind.Auto;
                break;
            case 3:
                pinned = true;
                break;
            case 4:
                minImportance = DiaryImportance.Notable;
                break;
        }

        return new DiarySearchRequest
        {
            Text = _search,
            Kind = kind,
            Pinned = pinned,
            MinImportance = minImportance,
            Sort = (DiarySortOrder)Math.Clamp(_sortIndex, 0, 3),
            GroupBy = (DiaryGroupBy)Math.Clamp(_groupIndex, 0, 7),
            RankByRelevance = _search.Trim().Length > 0,
            Limit = 0,
        };
    }

    private void RebuildSummary()
    {
        if (_state is null)
        {
            _summaryText = string.Empty;
            _summaryLines = Array.Empty<string>();
            return;
        }

        _summaryText = DiaryExport.BuildSummary(_state, new DiaryExportOptions
        {
            Format = DiaryExportFormat.PlainText,
            NowSecond = _nowSecond,
            MaxEntries = 80,
        });
        _summaryLines = Array.Empty<string>();
        _summaryScroll = 0;
    }

    private bool ContainsEntry(ulong id)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsHeader && _rows[i].Entry is { } entry && entry.Id == id)
            {
                return true;
            }
        }

        return false;
    }

    private ulong FirstEntryId()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsHeader && _rows[i].Entry is { } entry)
            {
                return entry.Id;
            }
        }

        return 0UL;
    }

    private int SelectedRowIndex()
    {
        if (_selectedId == 0UL)
        {
            return -1;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsHeader && _rows[i].Entry is { } entry && entry.Id == _selectedId)
            {
                return i;
            }
        }

        return -1;
    }

    private int VisibleRowCount() => Math.Max(1, ListHeight / RowHeight);

    private void ClampScroll()
    {
        int max = Math.Max(0, _rows.Count - VisibleRowCount());
        _scroll = Math.Clamp(_scroll, 0, max);
    }

    private void EnsureSelectedVisible()
    {
        int index = SelectedRowIndex();
        if (index < 0)
        {
            return;
        }

        int visible = VisibleRowCount();
        if (index < _scroll)
        {
            _scroll = index;
        }
        else if (index >= _scroll + visible)
        {
            _scroll = index - visible + 1;
        }

        ClampScroll();
    }

    private bool SelectEntry(ulong id)
    {
        if (_selectedId == id)
        {
            return false;
        }

        _selectedId = id;
        _detailScroll = 0;
        _detailDirty = true;
        _pendingDeleteId = 0UL;
        EnsureSelectedVisible();
        return true;
    }

    private void MoveSelection(int delta)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        int index = SelectedRowIndex();
        if (index < 0)
        {
            ulong first = FirstEntryId();
            if (first != 0UL)
            {
                SelectEntry(first);
            }

            return;
        }

        int next = index + delta;
        while (next >= 0 && next < _rows.Count)
        {
            if (!_rows[next].IsHeader && _rows[next].Entry is { } entry)
            {
                SelectEntry(entry.Id);
                return;
            }

            next += delta;
        }
    }

    private void SelectBoundary(bool first)
    {
        if (first)
        {
            ulong id = FirstEntryId();
            if (id != 0UL)
            {
                SelectEntry(id);
            }

            return;
        }

        for (int i = _rows.Count - 1; i >= 0; i--)
        {
            if (!_rows[i].IsHeader && _rows[i].Entry is { } entry)
            {
                SelectEntry(entry.Id);
                return;
            }
        }
    }

    private void ScrollList(int delta)
    {
        _scroll += delta;
        ClampScroll();
    }

    private void ScrollByPosition(Vector2 position, int delta)
    {
        if (_tab == Tab.Summary)
        {
            ScrollSummary(delta);
            return;
        }

        if (CardRect.HasPoint(position))
        {
            _detailScroll = Math.Max(0, _detailScroll + delta);
            return;
        }

        if (ListRect.HasPoint(position))
        {
            ScrollList(delta);
        }
    }

    private void ScrollSummary(int delta)
    {
        _summaryScroll = Math.Max(0, _summaryScroll + delta);
        ClampSummaryScroll();
    }

    private void ClampSummaryScroll()
    {
        int max = Math.Max(0, _summaryLines.Length - _summaryVisibleLines);
        _summaryScroll = Math.Clamp(_summaryScroll, 0, max);
    }

    private void CycleFilter(int delta)
    {
        const int count = 5;
        _filterIndex = ((_filterIndex + delta) % count + count) % count;
        _tab = Tab.Search;
        RebuildView();
        ShowStatus("ФИЛЬТР: " + FilterLabel(), Accent);
    }

    private void CycleSort()
    {
        _sortIndex = (_sortIndex + 1) % 4;
        _tab = Tab.Search;
        RebuildView();
        ShowStatus("СОРТИРОВКА: " + SortLabel(), Accent);
    }

    private void CycleGroup()
    {
        _groupIndex = (_groupIndex + 1) % 8;
        _tab = Tab.Search;
        RebuildView();
        ShowStatus("ГРУППИРОВКА: " + DiaryText.GroupLabel((DiaryGroupBy)_groupIndex), Accent);
    }

    private string FilterLabel() => _filterIndex switch
    {
        1 => "ручные",
        2 => "автозаписи",
        3 => "закреплённые",
        4 => "важные",
        _ => "все",
    };

    private string SortLabel() => _sortIndex switch
    {
        1 => "старые",
        2 => "по важности",
        3 => "по заголовку",
        _ => "новые",
    };

    private void EditSelected()
    {
        DiaryEntry? entry = SelectedEntry;
        if (entry is null)
        {
            ShowStatus("ЗАПИСЬ НЕ ВЫБРАНА", ErrorColor);
            return;
        }

        if (entry.Kind != DiaryEntryKind.Manual)
        {
            ShowStatus("АВТОЗАПИСЬ: ЧТЕНИЕ · P ЗАКРЕПИТЬ", Yellow);
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        BeginEditEntry(entry);
    }

    private void TogglePinSelected()
    {
        if (_state is null || SelectedEntry is not { } entry)
        {
            ShowStatus("ЗАПИСЬ НЕ ВЫБРАНА", ErrorColor);
            return;
        }

        DiaryManualNotes.SetPinned(_state, entry.Id, !entry.IsPinned);
        RebuildView();
        NotifyChanged();
        ShowStatus(entry.IsPinned ? "ЗАКРЕПЛЕНИЕ СНЯТО" : "ЗАКРЕПЛЕНО: «" + entry.Title + "»", Yellow);
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void CycleColorSelected(int delta)
    {
        if (_state is null || SelectedEntry is not { } entry)
        {
            ShowStatus("ЗАПИСЬ НЕ ВЫБРАНА", ErrorColor);
            return;
        }

        if (entry.Kind != DiaryEntryKind.Manual)
        {
            ShowStatus("ЦВЕТ ЕСТЬ ТОЛЬКО У РУЧНЫХ ЗАМЕТОК", Yellow);
            return;
        }

        DiaryNoteColor next = DiaryNotePalette.Cycle(entry.Color, delta);
        DiaryManualNotes.SetColor(_state, entry.Id, next);
        RebuildView();
        NotifyChanged();
        ShowStatus("ЦВЕТ: " + DiaryNotePalette.Label(next), ParseHexColor(DiaryNotePalette.Hex(next), Yellow));
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    private void DeleteSelected()
    {
        if (_state is null || SelectedEntry is not { } entry)
        {
            ShowStatus("ЗАПИСЬ НЕ ВЫБРАНА", ErrorColor);
            return;
        }

        if (_pendingDeleteId != entry.Id)
        {
            _pendingDeleteId = entry.Id;
            ShowStatus("УДАЛИТЬ «" + entry.Title + "»? НАЖМИТЕ DEL/КНОПКУ ЕЩЁ РАЗ", ErrorColor);
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        _pendingDeleteId = 0UL;
        if (DiaryManualNotes.Delete(_state, entry.Id))
        {
            _selectedId = 0UL;
            RebuildView();
            NotifyChanged();
            ShowStatus("УДАЛЕНО: «" + entry.Title + "»", TextDim);
            AudioDirector.PlayUi(UiCue.Back, -6f);
        }
    }

    private void ClearPendingDelete() => _pendingDeleteId = 0UL;

    private void BeginNewNote()
    {
        if (_state is null)
        {
            return;
        }

        ClearPendingDelete();
        _editKind = EditKind.Note;
        _editId = 0UL;
        _baseDraft = new DiaryNoteDraft
        {
            GameSecond = _nowSecond,
            Place = _place,
            Importance = DiaryImportance.Minor,
            Mood = DiaryMood.Neutral,
        };
        _editTitle = string.Empty;
        _editBody = string.Empty;
        _editTags = string.Empty;
        _editChapter = string.Empty;
        _editColor = DiaryNoteColor.Default;
        _editPinned = false;
        _editField = 0;
        _editError = string.Empty;
        AudioDirector.PlayUi(UiCue.PanelOpen, -8f);
    }

    private void BeginEditEntry(DiaryEntry entry)
    {
        ClearPendingDelete();
        _editKind = EditKind.Note;
        _editId = entry.Id;
        _baseDraft = DiaryNoteDraft.FromEntry(entry);
        _editTitle = entry.Title;
        _editBody = entry.Text;
        _editTags = FormatTags(entry.Tags);
        _editChapter = entry.Chapter;
        _editColor = entry.Color;
        _editPinned = entry.IsPinned;
        _editField = 0;
        _editError = string.Empty;
        AudioDirector.PlayUi(UiCue.Click, -8f);
    }

    private void CancelEditor()
    {
        _editKind = EditKind.None;
        _editError = string.Empty;
        AudioDirector.PlayUi(UiCue.Back, -8f);
    }

    private void SaveEditor()
    {
        if (_state is null)
        {
            return;
        }

        DiaryNoteDraft draft = (_baseDraft with
        {
            Title = _editTitle,
            Body = _editBody,
            Tags = ParseTags(_editTags),
            Chapter = _editChapter,
            Color = _editColor,
            IsPinned = _editPinned,
        }).Normalized();
        if (!draft.IsValid(out string error))
        {
            _editError = error;
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        bool ok;
        ulong savedId;
        if (_editId == 0UL)
        {
            DiaryEntry created = DiaryManualNotes.Create(_state, draft);
            savedId = created.Id;
            ok = true;
        }
        else
        {
            ok = DiaryManualNotes.Update(_state, _editId, draft, out DiaryEntry? updated);
            savedId = updated?.Id ?? _editId;
        }

        if (!ok)
        {
            _editError = "Запись не найдена в дневнике.";
            AudioDirector.PlayUi(UiCue.Denied, -8f);
            return;
        }

        _editKind = EditKind.None;
        _editError = string.Empty;
        _selectedId = savedId;
        _detailDirty = true;
        _detailScroll = 0;
        if (_tab == Tab.List || _tab == Tab.Search)
        {
            RebuildView();
        }
        else
        {
            _tab = Tab.List;
            RebuildView();
        }

        NotifyChanged();
        ShowStatus("ЗАМЕТКА СОХРАНЕНА: «" + draft.Title + "»", Green);
        AudioDirector.PlayUi(UiCue.Confirm, -6f);
    }

    private void MoveEditorField(int delta)
    {
        int count = EditorFieldCount;
        _editField = ((_editField + delta) % count + count) % count;
        _editError = string.Empty;
    }

    private void AdjustEditorChoice(int delta)
    {
        if ((EditorField)_editField == EditorField.Color)
        {
            _editColor = DiaryNotePalette.Cycle(_editColor, delta);
        }
        else if ((EditorField)_editField == EditorField.Pinned)
        {
            _editPinned = !_editPinned;
        }
    }

    private void BackspaceEditorField()
    {
        switch ((EditorField)_editField)
        {
            case EditorField.Title:
                _editTitle = RemoveLastTextElement(_editTitle);
                break;
            case EditorField.Body:
                _editBody = RemoveLastTextElement(_editBody);
                break;
            case EditorField.Tags:
                _editTags = RemoveLastTextElement(_editTags);
                break;
            case EditorField.Chapter:
                _editChapter = RemoveLastTextElement(_editChapter);
                break;
        }
    }

    private void HandleEditorClick(Vector2 position)
    {
        for (int i = 0; i < EditorFieldCount; i++)
        {
            if (EditorFieldRect(i).HasPoint(position))
            {
                if (_editField == i && (EditorField)i == EditorField.Color)
                {
                    AdjustEditorChoice(1);
                }
                else if (_editField == i && (EditorField)i == EditorField.Pinned)
                {
                    _editPinned = !_editPinned;
                }
                else
                {
                    _editField = i;
                }

                _editError = string.Empty;
                AudioDirector.PlayUi(UiCue.Click, -8f);
                return;
            }
        }

        if (EditorSaveRect().HasPoint(position))
        {
            SaveEditor();
        }
        else if (EditorCancelRect().HasPoint(position))
        {
            CancelEditor();
        }
    }

    private void BeginSearchEdit()
    {
        ClearPendingDelete();
        _tab = Tab.Search;
        _editKind = EditKind.Search;
        _searchBuffer = _search;
        RebuildView();
        AudioDirector.PlayUi(UiCue.Click, -8f);
    }

    private void CommitSearch()
    {
        _search = _searchBuffer.Trim();
        _editKind = EditKind.None;
        _searchBuffer = string.Empty;
        _scroll = 0;
        RebuildView();
        ShowStatus(_search.Length > 0 ? "ПОИСК: «" + _search + "»" : "ПОИСК ОЧИЩЕН", Accent);
    }

    private void NotifyChanged() => DiaryChanged?.Invoke();

    private void ShowStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _statusLeft = StatusSeconds;
        QueueRedraw();
    }

    // ---------------------------------------------------------------------
    // Отрисовка
    // ---------------------------------------------------------------------

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_open || _state is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, Size), Backdrop);
        DrawRect(PanelRect, PanelBackground);
        DrawRect(PanelRect, PanelBorder, false, 2f);
        DrawRect(new Rect2(PanelX + 3, PanelY + 3, PanelWidth - 6, PanelHeight - 6), InnerBorder, false, 1f);
        DrawRect(new Rect2(HeaderLeft, HeaderSeparatorY, HeaderRight - HeaderLeft, 1), new Color(0.49f, 0.99f, 0f, 0.5f));

        DrawHeader(font);
        DrawTabs(font);
        DrawInfoLine(font);
        if (_tab == Tab.Summary)
        {
            DrawSummary(font);
        }
        else
        {
            DrawList(font);
            DrawCard(font);
        }

        DrawFooter(font);
        if (_editKind == EditKind.Note)
        {
            DrawEditor(font);
        }
        else if (_editKind == EditKind.Search)
        {
            DrawSearchModal(font);
        }
    }

    private void DrawHeader(Font font)
    {
        DrawString(font, new Vector2(HeaderLeft, HeaderTitleBaseline), "ДНЕВНИК ПИЛОТА", HorizontalAlignment.Left, -1f, TitleFontSize, Green);
        string headerLine = DiaryVoice.Header(_state!.Tone, _worldSeed, _nowSecond);
        DrawString(
            font,
            new Vector2(200, HeaderTitleBaseline),
            FitText(font, headerLine, 318f, SmallFontSize),
            HorizontalAlignment.Right,
            318f,
            SmallFontSize,
            Accent);
        DrawButton(font, NewButtonRect, "+ ЗАМЕТКА [N]", Yellow, NewButtonRect.HasPoint(_hoverPos));
    }

    private void DrawTabs(Font font)
    {
        _tabRects.Clear();
        for (int i = 0; i < TabTitles.Length; i++)
        {
            Rect2 rect = TabRect(i);
            _tabRects.Add(rect);
            bool active = (int)_tab == i;
            bool hover = rect.HasPoint(_hoverPos);
            DrawRect(rect, active ? new Color(0.08f, 0.2f, 0.18f, 0.95f) : hover ? HoverBackground : ButtonBackground);
            DrawRect(rect, active ? Green : ListBorder, false, 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X + 2f, rect.Position.Y + 13f),
                FitText(font, TabTitles[i], rect.Size.X - 4f, SmallFontSize),
                HorizontalAlignment.Center,
                rect.Size.X - 4f,
                SmallFontSize,
                active ? Yellow : TextMain);
        }
    }

    private void DrawInfoLine(Font font)
    {
        string line;
        switch (_tab)
        {
            case Tab.Search:
                line = "ПОИСК [/]: " + (_search.Length > 0 ? "«" + _search + "»" : "—")
                    + " · ФИЛЬТР [F]: " + FilterLabel()
                    + " · СОРТ [T]: " + SortLabel()
                    + " · ГРУППА [G]: " + DiaryText.GroupLabel((DiaryGroupBy)_groupIndex);
                break;
            case Tab.Chapters:
                int chapters = DiaryManualNotes.ListChapters(_state!).Count;
                line = "ГЛАВЫ: " + chapters.ToString(CultureInfo.InvariantCulture) + " · сгруппировано по главам заметок";
                break;
            case Tab.Summary:
                line = "СВОДКА СМЕНЫ · тон: " + DiaryText.ToneLabel(_state!.Tone) + " · ↑↓/колесо — прокрутка";
                break;
            default:
                line = "ВСЕ ЗАПИСИ: " + _state!.Store.Count.ToString(CultureInfo.InvariantCulture)
                    + " · ручных " + _state.Statistics().Manual.ToString(CultureInfo.InvariantCulture)
                    + " · авто " + _state.Statistics().Auto.ToString(CultureInfo.InvariantCulture)
                    + " · [Tab] вкладки · [/] поиск";
                break;
        }

        DrawString(font, new Vector2(HeaderLeft, InfoBaseline), FitText(font, line, HeaderRight - HeaderLeft, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Accent);
    }

    private void DrawList(Font font)
    {
        DrawRect(ListRect, ListBackground);
        DrawRect(ListRect, ListBorder, false, 1f);
        int visible = VisibleRowCount();
        if (_rows.Count == 0)
        {
            string empty = _state!.Store.Count == 0
                ? DiaryVoice.EmptyHint(_state.Tone, _worldSeed, _nowSecond)
                : "ничего не найдено: измените поиск/фильтр/группу";
            var lines = WrapText(font, empty, ListWidth - 16f, BodyFontSize);
            for (int i = 0; i < lines.Count && i < 6; i++)
            {
                DrawString(font, new Vector2(ListLeft + 8, ListTop + 20 + i * 13), lines[i], HorizontalAlignment.Left, -1f, BodyFontSize, TextDim);
            }

            return;
        }

        for (int i = 0; i < visible; i++)
        {
            int rowIndex = _scroll + i;
            if (rowIndex >= _rows.Count)
            {
                break;
            }

            RowEntry row = _rows[rowIndex];
            float y = ListTop + i * RowHeight;
            var rect = new Rect2(ListLeft + 1, y, ListWidth - 2, RowHeight - 1);
            if (row.IsHeader)
            {
                DrawRect(rect, HeaderBackground);
                DrawString(font, new Vector2(ListLeft + 6, y + 14), FitText(font, row.Header, ListWidth - 12, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Green);
                continue;
            }

            DiaryEntry entry = row.Entry!;
            bool selected = entry.Id == _selectedId;
            if (selected)
            {
                DrawRect(rect, SelectedBackground);
            }
            else if (rect.HasPoint(_hoverPos))
            {
                DrawRect(rect, HoverBackground);
            }

            string glyph = entry.IsPinned ? "★" : entry.Kind == DiaryEntryKind.Manual ? "✎" : "•";
            Color color = selected ? Yellow : entry.IsPinned ? Yellow : entry.Kind == DiaryEntryKind.Manual ? TextMain : Accent;
            string title = glyph + " " + entry.Title;
            DrawString(font, new Vector2(ListLeft + 6, y + 10), FitText(font, title, ListWidth - 12, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, color);
            string meta = DiaryText.FormatDateShort(entry.GameSecond) + " · " + DiaryText.ImportanceLabel(entry.Importance);
            if (entry.Chapter.Length > 0)
            {
                meta += " · " + entry.Chapter;
            }

            if (entry.Tags.Count > 0)
            {
                meta += " · #" + entry.Tags[0];
            }

            if (row.Score > 0 && _tab == Tab.Search)
            {
                meta += " · " + row.Score.ToString(CultureInfo.InvariantCulture);
            }

            DrawString(font, new Vector2(ListLeft + 16, y + 20), FitText(font, meta, ListWidth - 24, TinyFontSize), HorizontalAlignment.Left, -1f, TinyFontSize, TextDim);
        }

        if (_rows.Count > visible)
        {
            float track = ListHeight - 4f;
            float thumb = Math.Max(14f, track * visible / _rows.Count);
            float max = Math.Max(1, _rows.Count - visible);
            float thumbY = ListTop + 2f + ((track - thumb) * _scroll / max);
            DrawRect(new Rect2(ListLeft + ListWidth - 4, ListTop + 2, 2, track), new Color(0.2f, 0.3f, 0.4f, 0.35f));
            DrawRect(new Rect2(ListLeft + ListWidth - 4, thumbY, 2, thumb), Accent);
        }
    }

    private void DrawCard(Font font)
    {
        DrawRect(CardRect, CardBackground);
        DrawRect(CardRect, ListBorder, false, 1f);
        DiaryEntry? entry = SelectedEntry;
        float x = CardLeft + CardPadding;
        float width = CardWidth - 2 * CardPadding;
        if (entry is null)
        {
            DrawString(font, new Vector2(x, CardTop + 18), "ЗАПИСЬ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
            DrawString(font, new Vector2(x, CardTop + 36), "выберите запись слева", HorizontalAlignment.Left, -1f, BodyFontSize, TextDim);
            DrawString(font, new Vector2(x, CardTop + 52), "или создайте новую [N]", HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
            return;
        }

        Color titleColor = entry.Color == DiaryNoteColor.Default ? Yellow : ParseHexColor(DiaryNotePalette.Hex(entry.Color), Yellow);
        string title = (entry.IsPinned ? "★ " : string.Empty) + entry.Title;
        DrawString(font, new Vector2(x, CardTop + 17), FitText(font, title, width, SectionFontSize), HorizontalAlignment.Left, -1f, SectionFontSize, titleColor);
        string meta1 = DiaryText.FormatDate(entry.GameSecond) + " · " + entry.Place.FormatShort();
        DrawString(font, new Vector2(x, CardTop + 30), FitText(font, meta1, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Accent);
        string meta2 = (entry.Kind == DiaryEntryKind.Manual ? "заметка" : "автозапись")
            + " · " + DiaryText.ImportanceLabel(entry.Importance)
            + " · " + DiaryText.ToneLabel(entry.Tone)
            + (entry.Chapter.Length > 0 ? " · глава: " + entry.Chapter : string.Empty);
        DrawString(font, new Vector2(x, CardTop + 42), FitText(font, meta2, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, entry.Color == DiaryNoteColor.Default ? TextDim : titleColor);
        DrawRect(new Rect2(x, CardTop + 48, width, 1), new Color(0f, 0.9f, 0.9f, 0.25f));

        EnsureDetailLines(font, entry, width);
        int bodyTop = CardTop + DetailTopOffset;
        int visible = Math.Max(1, (CardHeight - DetailTopOffset - DetailBottomOffset) / DetailLineHeight);
        _detailVisibleLines = visible;
        int maxScroll = Math.Max(0, _detailLines.Length - visible);
        _detailScroll = Math.Clamp(_detailScroll, 0, maxScroll);
        for (int i = 0; i < visible; i++)
        {
            int lineIndex = _detailScroll + i;
            if (lineIndex >= _detailLines.Length)
            {
                break;
            }

            DrawString(
                font,
                new Vector2(x, bodyTop + i * DetailLineHeight),
                _detailLines[lineIndex],
                HorizontalAlignment.Left,
                -1f,
                SmallFontSize + 1,
                TextMain);
        }

        if (_detailLines.Length > visible)
        {
            string more = (_detailScroll > 0 ? "▲ " : string.Empty)
                + (_detailScroll + visible < _detailLines.Length ? "▼ " + (_detailLines.Length - _detailScroll - visible).ToString(CultureInfo.InvariantCulture) : string.Empty);
            DrawString(font, new Vector2(CardLeft + CardWidth - 70, bodyTop - 2), more, HorizontalAlignment.Right, 62f, TinyFontSize, TextDim);
        }

        bool manual = entry.Kind == DiaryEntryKind.Manual;
        DrawButton(font, EditButtonRect, manual ? "ПРАВИТЬ [Enter]" : "ЧТЕНИЕ", manual ? Yellow : TextDim, EditButtonRect.HasPoint(_hoverPos));
        DrawButton(font, PinButtonRect, entry.IsPinned ? "ОТКРЕПИТЬ [P]" : "ЗАКРЕПИТЬ [P]", Yellow, PinButtonRect.HasPoint(_hoverPos));
        DrawButton(font, ColorButtonRect, "ЦВЕТ [C]: " + DiaryNotePalette.Label(entry.Color), ParseHexColor(DiaryNotePalette.Hex(entry.Color), Accent), ColorButtonRect.HasPoint(_hoverPos));
        bool pending = _pendingDeleteId == entry.Id;
        DrawButton(font, DeleteButtonRect, pending ? "ТОЧНО УДАЛИТЬ?" : "УДАЛИТЬ [Del]", pending ? ErrorColor : Pink, DeleteButtonRect.HasPoint(_hoverPos));
    }

    private void EnsureDetailLines(Font font, DiaryEntry entry, float width)
    {
        if (!_detailDirty && _detailEntryId == entry.Id)
        {
            return;
        }

        _detailDirty = false;
        _detailEntryId = entry.Id;
        var lines = new List<string>(32);
        if (entry.Text.Length > 0)
        {
            lines.AddRange(WrapText(font, entry.Text, width, SmallFontSize + 1));
        }
        else
        {
            lines.Add("(без текста)");
        }

        if (entry.Tags.Count > 0)
        {
            lines.Add(string.Empty);
            var builder = new System.Text.StringBuilder("Теги: ");
            for (int i = 0; i < entry.Tags.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append('#').Append(entry.Tags[i]);
            }

            lines.AddRange(WrapText(font, builder.ToString(), width, SmallFontSize));
        }

        if (entry.Participants.Count > 0)
        {
            lines.AddRange(WrapText(font, "Участники: " + string.Join(", ", entry.Participants), width, SmallFontSize));
        }

        if (entry.Chapter.Length > 0)
        {
            lines.AddRange(WrapText(font, "Глава: " + entry.Chapter, width, SmallFontSize));
        }

        if (DiaryLinks.HasAnyLink(entry))
        {
            lines.AddRange(WrapText(font, "Связи: " + DiaryLinks.Describe(entry), width, SmallFontSize));
        }

        if (entry.SourceNote.Length > 0)
        {
            lines.AddRange(WrapText(font, "Источник: " + entry.SourceNote, width, SmallFontSize));
        }

        _detailLines = lines.Count == 0 ? Array.Empty<string>() : lines.ToArray();
    }

    private void DrawSummary(Font font)
    {
        DrawRect(SummaryRect, ListBackground);
        DrawRect(SummaryRect, ListBorder, false, 1f);
        float width = SummaryWidth - 16f;
        if (_summaryLines.Length == 0)
        {
            _summaryLines = WrapText(font, _summaryText, width, SmallFontSize + 1).ToArray();
        }

        _summaryVisibleLines = Math.Max(1, SummaryHeight / DetailLineHeight);
        ClampSummaryScroll();
        var lines = _summaryLines;
        int start = _summaryScroll;
        for (int i = 0; i < _summaryVisibleLines; i++)
        {
            int index = start + i;
            if (index >= lines.Length)
            {
                break;
            }

            string line = lines[index];
            Color color = line.StartsWith("===", StringComparison.Ordinal) || line.StartsWith("---", StringComparison.Ordinal)
                ? Green
                : line.StartsWith("###", StringComparison.Ordinal) ? Yellow
                : line.StartsWith("Период:", StringComparison.Ordinal) || line.StartsWith("Записи:", StringComparison.Ordinal) ? Accent
                : line.StartsWith("Теги:", StringComparison.Ordinal) ? Pink
                : TextMain;
            DrawString(font, new Vector2(SummaryLeft + 8, SummaryTop + 14 + i * DetailLineHeight), line, HorizontalAlignment.Left, -1f, SmallFontSize + 1, color);
        }

        if (lines.Length > _summaryVisibleLines)
        {
            float track = SummaryHeight - 8f;
            float thumb = Math.Max(18f, track * _summaryVisibleLines / lines.Length);
            float max = Math.Max(1, lines.Length - _summaryVisibleLines);
            float thumbY = SummaryTop + 4f + ((track - thumb) * _summaryScroll / max);
            DrawRect(new Rect2(SummaryLeft + SummaryWidth - 5, SummaryTop + 4, 2, track), new Color(0.2f, 0.3f, 0.4f, 0.35f));
            DrawRect(new Rect2(SummaryLeft + SummaryWidth - 5, thumbY, 2, thumb), Accent);
        }
    }

    private void DrawFooter(Font font)
    {
        DrawRect(new Rect2(HeaderLeft, FooterSeparatorY, HeaderRight - HeaderLeft, 1), new Color(0.49f, 0.99f, 0f, 0.35f));
        bool gamepad = Controls.LastDevice != InputDeviceKind.KeyboardMouse;
        string first;
        string second;
        if (gamepad)
        {
            string confirm = Controls.Prompt(InputAction.UiConfirm);
            string back = Controls.Prompt(InputAction.UiBack);
            string up = Controls.Prompt(InputAction.UiUp);
            string down = Controls.Prompt(InputAction.UiDown);
            string left = Controls.Prompt(InputAction.UiLeft);
            string right = Controls.Prompt(InputAction.UiRight);
            string tabNext = Controls.Prompt(InputAction.UiTabNext);
            string tabPrev = Controls.Prompt(InputAction.UiTabPrev);
            string newNote = Controls.Prompt(InputAction.MissionAbandon);
            string pin = Controls.Prompt(InputAction.MapSetTarget);
            string color = Controls.Prompt(InputAction.GuideToggle);
            first = up + "/" + down + " выбор · " + confirm + " правка · " + newNote + " новая · " + pin + " закрепить · " + color + " цвет";
            second = tabPrev + "/" + tabNext + " вкладки · " + left + "/" + right + " вкладка/фильтр · " + back + " закрыть";
        }
        else
        {
            first = "↑↓/W S выбор · Enter правка · N новая · P закрепить · C цвет · Del удалить (2×)";
            second = "Tab/Q/E вкладки · 1–4 вкладки · / поиск · F фильтр · T сорт · G группа · Esc закрыть";
        }

        float width = HeaderRight - HeaderLeft;
        DrawString(font, new Vector2(HeaderLeft, FooterHintBaseline), FitText(font, first, width, TinyFontSize), HorizontalAlignment.Left, -1f, TinyFontSize, TextDim);
        if (_statusText.Length > 0)
        {
            DrawString(font, new Vector2(HeaderLeft, FooterStatusBaseline), FitText(font, _statusText, width, TinyFontSize + 1), HorizontalAlignment.Left, -1f, TinyFontSize + 1, _statusColor);
            return;
        }

        DrawString(font, new Vector2(HeaderLeft, FooterHintBaselineSecond), FitText(font, second, width, TinyFontSize), HorizontalAlignment.Left, -1f, TinyFontSize, TextDim);
    }

    private void DrawEditor(Font font)
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0f, 0f, 0f, 0.45f));
        DrawRect(EditorRect, ModalBackground);
        DrawRect(EditorRect, Yellow, false, 1.4f);
        float x = EditorRect.Position.X + 12f;
        float w = EditorRect.Size.X - 24f;
        string header = _editId == 0UL ? "НОВАЯ ЗАМЕТКА" : "ЗАМЕТКА №" + _editId.ToString(CultureInfo.InvariantCulture);
        DrawString(font, new Vector2(x, EditorRect.Position.Y + 20f), header, HorizontalAlignment.Left, -1f, SectionFontSize + 1, Green);
        DrawString(font, new Vector2(x, EditorRect.Position.Y + 34f), "Tab/↑↓ — поле · Enter — сохранить · Esc — отмена · текст с клавиатуры", HorizontalAlignment.Left, -1f, TinyFontSize + 1, TextDim);

        DrawEditorField(font, (int)EditorField.Title, "ЗАГОЛОВОК", _editTitle.Length > 0 ? _editTitle : "—", TextMain);
        DrawEditorField(font, (int)EditorField.Body, "ТЕКСТ", _editBody.Length > 0 ? TailFit(font, _editBody, w - 70f, SmallFontSize + 1) : "—", TextMain);
        DrawEditorField(font, (int)EditorField.Tags, "ТЕГИ (через запятую)", _editTags.Length > 0 ? _editTags : "—", TextMain);
        DrawEditorField(font, (int)EditorField.Chapter, "ГЛАВА", _editChapter.Length > 0 ? _editChapter : "—", TextMain);

        Rect2 colorRect = EditorFieldRect((int)EditorField.Color);
        DrawRect(colorRect, FieldBackground);
        DrawRect(colorRect, _editField == (int)EditorField.Color ? Yellow : ListBorder, false, _editField == (int)EditorField.Color ? 1.5f : 1f);
        Color swatch = ParseHexColor(DiaryNotePalette.Hex(_editColor), Accent);
        DrawRect(new Rect2(colorRect.Position.X + 98f, colorRect.Position.Y + 4f, 12f, 12f), swatch);
        DrawString(font, new Vector2(colorRect.Position.X + 4f, colorRect.Position.Y + 14f), "ЦВЕТ: " + DiaryNotePalette.Label(_editColor) + "  ◄ ►", HorizontalAlignment.Left, -1f, SmallFontSize, swatch);

        Rect2 pinRect = EditorFieldRect((int)EditorField.Pinned);
        DrawRect(pinRect, FieldBackground);
        DrawRect(pinRect, _editField == (int)EditorField.Pinned ? Yellow : ListBorder, false, _editField == (int)EditorField.Pinned ? 1.5f : 1f);
        DrawString(font, new Vector2(pinRect.Position.X + 4f, pinRect.Position.Y + 14f), _editPinned ? "★ ЗАКРЕПЛЕНА (◄ ►)" : "☆ НЕ ЗАКРЕПЛЕНА (◄ ►)", HorizontalAlignment.Left, -1f, SmallFontSize, _editPinned ? Yellow : TextDim);
        DrawString(font, new Vector2(x, EditorRect.Position.Y + 222f), "Глава: " + (_editChapter.Length > 0 ? _editChapter : "Без главы"), HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
        if (_editError.Length > 0)
        {
            DrawString(font, new Vector2(x, EditorRect.Position.Y + 240f), FitText(font, _editError, w, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, ErrorColor);
        }

        DrawButton(font, EditorSaveRect(), "СОХРАНИТЬ [Enter]", Green, EditorSaveRect().HasPoint(_hoverPos));
        DrawButton(font, EditorCancelRect(), "ОТМЕНА [Esc]", Pink, EditorCancelRect().HasPoint(_hoverPos));
    }

    private void DrawEditorField(Font font, int index, string label, string value, Color valueColor)
    {
        Rect2 rect = EditorFieldRect(index);
        DrawRect(rect, FieldBackground);
        DrawRect(rect, _editField == index ? Yellow : ListBorder, false, _editField == index ? 1.5f : 1f);
        DrawString(font, new Vector2(rect.Position.X + 4f, rect.Position.Y + 13f), label + ": ", HorizontalAlignment.Left, -1f, SmallFontSize, Accent);
        float labelWidth = Measure(font, label + ": ", SmallFontSize);
        string shown = value;
        if (_editField == index && index <= (int)EditorField.Chapter)
        {
            shown += "_";
        }

        DrawString(
            font,
            new Vector2(rect.Position.X + 6f + labelWidth, rect.Position.Y + 13f),
            FitText(font, shown, rect.Size.X - labelWidth - 10f, SmallFontSize + 1),
            HorizontalAlignment.Left,
            -1f,
            SmallFontSize + 1,
            valueColor);
    }

    private void DrawSearchModal(Font font)
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0f, 0f, 0f, 0.4f));
        DrawRect(SearchModalRect, ModalBackground);
        DrawRect(SearchModalRect, Yellow, false, 1.2f);
        float x = SearchModalRect.Position.X + 12f;
        DrawString(font, new Vector2(x, SearchModalRect.Position.Y + 20f), "ПОИСК ПО ДНЕВНИКУ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        string text = (_searchBuffer.Length > 0 ? _searchBuffer : string.Empty) + "_";
        DrawString(font, new Vector2(x, SearchModalRect.Position.Y + 44f), FitText(font, text, SearchModalRect.Size.X - 24f, BodyFontSize + 1), HorizontalAlignment.Left, -1f, BodyFontSize + 1, Yellow);
        DrawString(font, new Vector2(x, SearchModalRect.Position.Y + 64f), "Enter — искать · Esc — отмена · слова и \"фразы\"", HorizontalAlignment.Left, -1f, TinyFontSize + 1, TextDim);
    }

    private void DrawButton(Font font, Rect2 rect, string label, Color color, bool hover)
    {
        DrawRect(rect, hover ? HoverBackground : ButtonBackground);
        DrawRect(rect, color, false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 2f, rect.Position.Y + 13f),
            FitText(font, label, rect.Size.X - 4f, TinyFontSize + 1),
            HorizontalAlignment.Center,
            rect.Size.X - 4f,
            TinyFontSize + 1,
            color);
    }

    private static Rect2 TabRect(int index) => new(HeaderLeft + index * (TabWidth + TabGap), TabsTop, TabWidth, TabHeight);

    private static Rect2 EditorFieldRect(int index)
    {
        float x = EditorRect.Position.X + 12f;
        float w = EditorRect.Size.X - 24f;
        return index switch
        {
            0 => new Rect2(x, EditorRect.Position.Y + 48f, w, 19f),
            1 => new Rect2(x, EditorRect.Position.Y + 70f, w, 19f),
            2 => new Rect2(x, EditorRect.Position.Y + 112f, w, 19f),
            3 => new Rect2(x, EditorRect.Position.Y + 134f, w, 19f),
            4 => new Rect2(x, EditorRect.Position.Y + 162f, w, 19f),
            _ => new Rect2(x, EditorRect.Position.Y + 186f, w, 19f),
        };
    }

    private static Rect2 EditorSaveRect() => new(EditorRect.Position.X + 12f, EditorRect.Position.Y + 266f, 170f, 22f);

    private static Rect2 EditorCancelRect() => new(EditorRect.Position.X + 278f, EditorRect.Position.Y + 266f, 170f, 22f);

    private enum EditorField
    {
        Title = 0,
        Body = 1,
        Tags = 2,
        Chapter = 3,
        Color = 4,
        Pinned = 5,
    }

    // ---------------------------------------------------------------------
    // Вспомогательные функции
    // ---------------------------------------------------------------------

    private static Key ResolveKey(InputEventKey keyEvent)
    {
        uint code = keyEvent.PhysicalKeycode != Key.None ? (uint)keyEvent.PhysicalKeycode : (uint)keyEvent.Keycode;
        return (Key)code;
    }

    private static string RemoveLastTextElement(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        int cut = text.Length - 1;
        if (cut > 0 && char.IsLowSurrogate(text[cut]) && char.IsHighSurrogate(text[cut - 1]))
        {
            cut--;
        }

        return text[..cut];
    }

    private static IReadOnlyList<string> ParseTags(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        string[] parts = text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
        var result = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i].Trim();
            if (part.Length > 0)
            {
                result.Add(part);
            }
        }

        return result.Count == 0 ? Array.Empty<string>() : result.ToArray();
    }

    private static string FormatTags(IReadOnlyList<string> tags)
    {
        if (tags.Count == 0)
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(64);
        for (int i = 0; i < tags.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            builder.Append(tags[i]);
        }

        return builder.ToString();
    }

    private static Color ParseHexColor(string hex, Color fallback)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#')
        {
            return fallback;
        }

        if (!int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        {
            return fallback;
        }

        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    private static float Measure(Font font, string text, int size)
        => font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X;

    private static string FitText(Font font, string text, float maxWidth, int size)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (Measure(font, text, size) <= maxWidth)
        {
            return text;
        }

        const string Ellipsis = "…";
        int length = text.Length;
        while (length > 0 && Measure(font, text[..length] + Ellipsis, size) > maxWidth)
        {
            length--;
        }

        return length <= 0 ? Ellipsis : text[..length] + Ellipsis;
    }

    private static string TailFit(Font font, string text, float maxWidth, int size)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (Measure(font, text, size) <= maxWidth)
        {
            return text;
        }

        const string Ellipsis = "…";
        int start = text.Length;
        while (start > 0 && Measure(font, Ellipsis + text[start..], size) > maxWidth)
        {
            start--;
        }

        return start <= 0 ? Ellipsis : Ellipsis + text[start..];
    }

    private static List<string> WrapText(Font font, string text, float maxWidth, int size)
    {
        var lines = new List<string>(16);
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return lines;
        }

        string[] paragraphs = text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
        for (int p = 0; p < paragraphs.Length; p++)
        {
            string paragraph = paragraphs[p].TrimEnd();
            if (paragraph.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            string[] words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string current = string.Empty;
            for (int w = 0; w < words.Length; w++)
            {
                string word = words[w];
                string candidate = current.Length == 0 ? word : current + " " + word;
                if (Measure(font, candidate, size) <= maxWidth)
                {
                    current = candidate;
                    continue;
                }

                if (current.Length > 0)
                {
                    lines.Add(current);
                    current = string.Empty;
                }

                while (Measure(font, word, size) > maxWidth && word.Length > 1)
                {
                    int cut = word.Length - 1;
                    while (cut > 1 && Measure(font, word[..cut], size) > maxWidth)
                    {
                        cut--;
                    }

                    lines.Add(word[..cut]);
                    word = word[cut..];
                }

                current = word;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
            }
        }

        return lines;
    }
}
