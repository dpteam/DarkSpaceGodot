using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Input;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Travel;
using DarkSpace.Core.UniverseMap;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// PS1-панель «Посещённые места» (640×480): автоматические метки визитов, поиск/фильтр/группировка,
/// карточка места («что там есть/осталось», визиты, заметка), «Вернуться»/«Пункт назначения»/«Удалить»
/// и быстрый возврат в полёт через <see cref="NavigationIntent"/>. Тонкое представление чистой логики
/// <see cref="VisitedPlaceLedger"/> и <see cref="TravelPlanner"/>.
/// </summary>
public partial class VisitedPlacesPanel : Control
{
    /// <summary>Сцена панели для загрузки из кода (если используется .tscn).</summary>
    public const string ScenePath = "res://src/UI/Menus/VisitedPlacesPanel.tscn";

    /// <summary>Игрок выбрал возврат/полёт к месту: заказ навигации для хоста.</summary>
    public event Action<NavigationIntent>? TravelRequested;

    /// <summary>Панель просит закрыться (Esc/B/кнопка).</summary>
    public event Action? CloseRequested;

    /// <summary>Журнал изменён (визит/заметка/пин/удаление) — хосту нужно сохранить JSON.</summary>
    public event Action? LedgerChanged;

    // Сетка логического кадра 640×480.
    private const int PanelX = 10;
    private const int PanelY = 10;
    private const int PanelWidth = 620;
    private const int PanelHeight = 460;
    private const int HeaderLeft = 22;
    private const int HeaderRight = 618;
    private const int HeaderTitleBaseline = 33;
    private const int HeaderSeparatorY = 46;
    private const int SearchBaseline = 61;
    private const int FilterBaseline = 72;
    private const int ListLeft = 22;
    private const int ListTop = 80;
    private const int ListWidth = 300;
    private const int ListHeight = 332;
    private const int RowHeight = 18;
    private const int CardLeft = 332;
    private const int CardTop = 80;
    private const int CardWidth = 290;
    private const int CardHeight = 332;
    private const int CardPadding = 8;
    private const int FooterSeparatorY = 423;
    private const int FooterHintBaseline = 436;
    private const int FooterHintBaselineSecond = 448;
    private const int FooterStatusBaseline = 462;
    private const int BodyFontSize = 11;
    private const int SmallFontSize = 10;
    private const int SectionFontSize = 12;
    private const int TitleFontSize = 16;
    private const float StatusSeconds = 3.5f;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.82f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color PanelBorder = new(0.4f, 0.95f, 0.75f, 0.95f);
    private static readonly Color InnerBorder = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color ListBackground = new(0.005f, 0.012f, 0.026f, 0.96f);
    private static readonly Color CardBackground = new(0.022f, 0.032f, 0.052f, 0.96f);
    private static readonly Color ListBorder = new(0f, 0.9f, 0.9f, 0.45f);
    private static readonly Color SelectedBackground = new(1f, 0.85f, 0.3f, 0.18f);
    private static readonly Color HeaderBackground = new(0.03f, 0.06f, 0.08f, 0.9f);
    private static readonly Color ButtonBackground = new(0.03f, 0.06f, 0.09f, 0.94f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color Accent = new(0f, 0.9f, 0.9f, 1f);
    private static readonly Color Yellow = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Color ReachableColor = new(0.4f, 1f, 0.8f, 1f);
    private static readonly Color ErrorColor = new(1f, 0.42f, 0.36f);
    private static readonly Color TextMain = new(0.92f, 0.96f, 1f, 1f);
    private static readonly Color TextDim = new(0.58f, 0.66f, 0.76f, 1f);
    private static readonly Color VisitedColor = new(0.35f, 0.95f, 1f, 1f);
    private static readonly Color ReturnPinColor = new(1f, 0.55f, 0.85f, 1f);

    private static readonly Rect2 PanelRect = new(PanelX, PanelY, PanelWidth, PanelHeight);
    private static readonly Rect2 ListRect = new(ListLeft, ListTop, ListWidth, ListHeight);
    private static readonly Rect2 CardRect = new(CardLeft, CardTop, CardWidth, CardHeight);
    private static readonly Rect2 ReturnButtonRect = new(CardLeft + CardPadding, CardTop + CardHeight - 46, 88, 18);
    private static readonly Rect2 PinButtonRect = new(CardLeft + CardPadding + 90, CardTop + CardHeight - 46, 88, 18);
    private static readonly Rect2 DeleteButtonRect = new(CardLeft + CardPadding + 180, CardTop + CardHeight - 46, 94, 18);
    private static readonly Rect2 NoteButtonRect = new(CardLeft + CardPadding, CardTop + CardHeight - 24, 135, 18);
    private static readonly Rect2 RenameButtonRect = new(CardLeft + CardPadding + 139, CardTop + CardHeight - 24, 135, 18);

    private enum EditKind
    {
        None = 0,
        Search = 1,
        Note = 2,
        Rename = 3,
    }

    private readonly record struct RowEntry(bool IsHeader, string Header, VisitedPlace? Place);

    private readonly List<RowEntry> _rows = new();
    private bool _open;
    private bool _suppressed;
    private VisitedPlaceLedger? _ledger;
    private UniverseMap? _map;
    private ulong _worldSeed;
    private int _galaxyIndex;
    private int _systemIndex;
    private JumpTech _tech = JumpTech.Standard;
    private TravelCapability _capability = TravelCapabilityCatalog.Starter;
    private TravelProgress? _travelProgress;
    private double _currentFuel = double.NaN;
    private double _gameTime;
    private bool _creativeMode;
    private NavigationCurrentSystem? _currentSystemContext;
    private VisitedPlacesResult? _result;
    private string _selectedPlaceId = string.Empty;
    private int _scroll;
    private string _search = string.Empty;
    private int _filterIndex;
    private int _sortIndex;
    private int _groupIndex;
    private EditKind _editKind;
    private string _editBuffer = string.Empty;
    private string _statusText = string.Empty;
    private Color _statusColor = Green;
    private float _statusLeft;
    private float _animTime;
    private TravelPlan? _plan;
    private string _planKey = string.Empty;

    /// <summary>Панель открыта.</summary>
    public bool IsOpen => _open;

    /// <summary>Выбранное место или <see langword="null"/>.</summary>
    public VisitedPlace? SelectedPlace => _ledger?.Find(_selectedPlaceId);

    /// <summary>Текущий результат запроса (для отладки/тестов).</summary>
    public VisitedPlacesResult? Result => _result;

    /// <summary>Текст последнего действия.</summary>
    public string StatusText => _statusText;

    /// <summary>Открыт ли режим редактирования текста.</summary>
    public bool EditModeOpen => _editKind != EditKind.None;

    /// <summary>Открывает панель поверх журнала посещённых мест.</summary>
    /// <param name="ledger">Журнал.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Текущая галактика корабля.</param>
    /// <param name="systemIndex">Текущая система корабля.</param>
    /// <param name="tech">Технология путешествий.</param>
    /// <param name="currentFuel">Текущее топливо или <see langword="null"/>.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <param name="creativeMode">Креативный режим.</param>
    /// <param name="travelProgress">Профиль путешествий (технология/топливо) или <see langword="null"/>.</param>
    public void Open(
        VisitedPlaceLedger ledger,
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        JumpTech tech = JumpTech.Standard,
        double? currentFuel = null,
        double gameTime = 0.0,
        bool creativeMode = false,
        TravelProgress? travelProgress = null)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        _ledger = ledger;
        _worldSeed = worldSeed;
        _galaxyIndex = galaxyIndex;
        _systemIndex = systemIndex;
        _tech = tech;
        _capability = TravelCapabilityCatalog.For(tech).Normalized();
        _travelProgress = travelProgress?.Normalized(worldSeed, out _);
        if (_travelProgress is not null)
        {
            _tech = _travelProgress.Tech;
            _capability = _travelProgress.Capability;
        }

        _currentFuel = currentFuel ?? double.NaN;
        _gameTime = gameTime;
        _creativeMode = creativeMode;
        _currentSystemContext = null;
        if (_map is null || _map.WorldSeed != worldSeed)
        {
            _map = new UniverseMap(worldSeed);
        }

        _search = string.Empty;
        _filterIndex = 0;
        _sortIndex = 0;
        _groupIndex = 0;
        _editKind = EditKind.None;
        _editBuffer = string.Empty;
        _scroll = 0;
        _selectedPlaceId = ledger.ReturnPinId;
        if (ledger.Find(_selectedPlaceId) is null)
        {
            _selectedPlaceId = ledger.Places.Count > 0 ? ledger.Places[0].Id : string.Empty;
        }

        _plan = null;
        _planKey = string.Empty;
        _open = true;
        _suppressed = false;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        SetProcess(true);
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        Controls.RequireRelease(InputAction.UiConfirm);
        RebuildView();
        ShowStatus("ПОСЕЩЁННЫЕ МЕСТА: " + (ledger.Places.Count.ToString(CultureInfo.InvariantCulture) + " меток"), Green);
    }

    /// <summary>Закрывает панель.</summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _editKind = EditKind.None;
        _suppressed = false;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        QueueRedraw();
    }

    /// <summary>Подавляет ввод (например, пока поверх открыт диалог).</summary>
    /// <param name="suppressed">Подавить ввод.</param>
    public void SetInputSuppressed(bool suppressed)
    {
        _suppressed = suppressed;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        SetProcess(true);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open)
        {
            return;
        }

        _animTime = (_animTime + Math.Max(0f, (float)delta)) % 3600f;
        if (_statusLeft > 0f)
        {
            _statusLeft = Mathf.Max(0f, _statusLeft - (float)delta);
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

        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (_editKind != EditKind.None)
        {
            HandleEditKey(key);
            GetViewport().SetInputAsHandled();
            return;
        }

        switch (key.PhysicalKeycode)
        {
            case Key.Escape:
                RequestClose();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Up:
            case Key.W:
                MoveSelection(-1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Down:
            case Key.S:
                MoveSelection(1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Pageup:
                ScrollBy(-VisibleRowCount());
                GetViewport().SetInputAsHandled();
                break;
            case Key.Pagedown:
                ScrollBy(VisibleRowCount());
                GetViewport().SetInputAsHandled();
                break;
            case Key.Home:
                SelectBoundary(first: true);
                GetViewport().SetInputAsHandled();
                break;
            case Key.End:
                SelectBoundary(first: false);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Enter:
            case Key.KpEnter:
                ReturnSelected();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Slash:
                BeginEdit(EditKind.Search, _search);
                GetViewport().SetInputAsHandled();
                break;
            case Key.N:
                BeginEdit(EditKind.Note, SelectedPlace?.Note ?? string.Empty);
                GetViewport().SetInputAsHandled();
                break;
            case Key.R:
                BeginEdit(EditKind.Rename, SelectedPlace?.Name ?? string.Empty);
                GetViewport().SetInputAsHandled();
                break;
            case Key.P:
                ToggleReturnPinSelected();
                GetViewport().SetInputAsHandled();
                break;
            case Key.B:
                TogglePinnedSelected();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Delete:
                DeleteSelected();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Tab:
                CycleFilter(key.ShiftPressed ? -1 : 1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.G:
                CycleGroup();
                GetViewport().SetInputAsHandled();
                break;
            case Key.T:
                CycleSort();
                GetViewport().SetInputAsHandled();
                break;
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
            case InputEventMouseButton button:
                HandleMouseButton(button);
                break;
            case InputEventScreenTouch touch:
                if (touch.Pressed)
                {
                    HandleTap(touch.Position, doubleTap: false);
                    AcceptEvent();
                }

                break;
        }
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (_editKind != EditKind.None)
        {
            return;
        }

        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp:
                if (button.Pressed)
                {
                    ScrollBy(-2);
                }

                AcceptEvent();
                break;
            case MouseButton.WheelDown:
                if (button.Pressed)
                {
                    ScrollBy(2);
                }

                AcceptEvent();
                break;
            case MouseButton.Left:
                if (button.Pressed)
                {
                    HandleTap(button.Position, button.DoubleClick);
                }

                AcceptEvent();
                break;
        }
    }

    private void HandleTap(Vector2 position, bool doubleTap)
    {
        if (ReturnButtonRect.HasPoint(position))
        {
            ReturnSelected();
            return;
        }

        if (PinButtonRect.HasPoint(position))
        {
            ToggleReturnPinSelected();
            return;
        }

        if (DeleteButtonRect.HasPoint(position))
        {
            DeleteSelected();
            return;
        }

        if (NoteButtonRect.HasPoint(position))
        {
            BeginEdit(EditKind.Note, SelectedPlace?.Note ?? string.Empty);
            return;
        }

        if (RenameButtonRect.HasPoint(position))
        {
            BeginEdit(EditKind.Rename, SelectedPlace?.Name ?? string.Empty);
            return;
        }

        if (!ListRect.HasPoint(position))
        {
            return;
        }

        int row = _scroll + (int)((position.Y - ListTop) / RowHeight);
        if (row < 0 || row >= _rows.Count || _rows[row].IsHeader || _rows[row].Place is null)
        {
            return;
        }

        string id = _rows[row].Place!.Id;
        SelectPlace(id);
        if (doubleTap)
        {
            ReturnSelected();
        }
    }

    private void ProcessGamepadInput()
    {
        if (!_open || _suppressed || _editKind != EditKind.None)
        {
            if (_editKind != EditKind.None && (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause)))
            {
                CancelEdit();
            }

            return;
        }

        if (Controls.LastDevice == InputDeviceKind.KeyboardMouse)
        {
            if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
            {
                RequestClose();
            }

            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            RequestClose();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            ReturnSelected();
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

        if (Controls.PressedOnce(InputAction.MissionAbandon))
        {
            ToggleReturnPinSelected();
        }

        if (Controls.PressedOnce(InputAction.UiTabNext) || Controls.PressedOnce(InputAction.FlightChat))
        {
            CycleFilter(1);
        }
        else if (Controls.PressedOnce(InputAction.UiTabPrev))
        {
            CycleFilter(-1);
        }

        if (Controls.PressedOnce(InputAction.ShipInterior) || Controls.PressedOnce(InputAction.GuideToggle))
        {
            CycleGroup();
        }

        if (Controls.PressedOnce(InputAction.MapSetTarget))
        {
            TogglePinnedSelected();
        }
    }

    private void HandleEditKey(InputEventKey key)
    {
        switch (key.PhysicalKeycode)
        {
            case Key.Escape:
                CancelEdit();
                return;
            case Key.Enter:
            case Key.KpEnter:
                CommitEdit();
                return;
            case Key.Backspace:
                if (_editBuffer.Length > 0)
                {
                    _editBuffer = _editBuffer[..^1];
                }

                return;
        }

        int maxLength = _editKind switch
        {
            EditKind.Search => 40,
            EditKind.Note => PlaceVisitRules.MaxNoteLength,
            EditKind.Rename => PlaceVisitRules.MaxNameLength,
            _ => 0,
        };
        if (maxLength <= 0 || _editBuffer.Length >= maxLength)
        {
            return;
        }

        string add = string.Empty;
        if (key.Unicode >= 32 && !char.IsControl((char)key.Unicode))
        {
            add = ((char)key.Unicode).ToString();
        }

        if (add.Length > 0)
        {
            _editBuffer += add;
        }
    }

    private void BeginEdit(EditKind kind, string initial)
    {
        if (_ledger is null)
        {
            return;
        }

        if (kind != EditKind.Search && SelectedPlace is null)
        {
            ShowStatus("МЕСТО НЕ ВЫБРАНО", ErrorColor);
            return;
        }

        _editKind = kind;
        _editBuffer = initial ?? string.Empty;
        if (_editBuffer.Length > PlaceVisitRules.MaxNoteLength)
        {
            _editBuffer = _editBuffer[..PlaceVisitRules.MaxNoteLength];
        }
    }

    private void CancelEdit()
    {
        _editKind = EditKind.None;
        _editBuffer = string.Empty;
    }

    private void CommitEdit()
    {
        EditKind kind = _editKind;
        string text = _editBuffer;
        _editKind = EditKind.None;
        _editBuffer = string.Empty;
        if (_ledger is null)
        {
            return;
        }

        if (kind == EditKind.Search)
        {
            _search = text.Trim();
            RebuildView();
            ShowStatus(_search.Length > 0 ? "ПОИСК: «" + _search + "»" : "ПОИСК ОЧИЩЕН", Accent);
            return;
        }

        VisitedPlace? place = SelectedPlace;
        if (place is null)
        {
            return;
        }

        if (kind == EditKind.Note)
        {
            _ledger.SetNote(place.Id, text);
            NotifyLedgerChanged();
            ShowStatus("ЗАМЕТКА СОХРАНЕНА", Green);
            return;
        }

        if (kind == EditKind.Rename)
        {
            if (_ledger.Rename(place.Id, text))
            {
                NotifyLedgerChanged();
                RebuildView();
                ShowStatus("ПЕРЕИМЕНОВАНО: «" + place.Name + "»", Green);
            }
            else
            {
                ShowStatus("ИМЯ НЕ МОЖЕТ БЫТЬ ПУСТЫМ", ErrorColor);
            }
        }
    }

    private void RebuildView()
    {
        _rows.Clear();
        if (_ledger is null)
        {
            _result = null;
            return;
        }

        var query = new VisitedPlacesQuery
        {
            Search = _search,
            Sort = (VisitedPlacesSort)Math.Clamp(_sortIndex, 0, 3),
            GroupBy = (VisitedPlacesGroupBy)Math.Clamp(_groupIndex, 0, 2),
            MaxResults = PlaceVisitRules.MaxPlaces,
        };
        if (_filterIndex == 1)
        {
            query = query with { ReturnOnly = true };
        }
        else if (_filterIndex == 2)
        {
            query = query with { PinnedOnly = true };
        }
        else if (_filterIndex == 3)
        {
            query = query with { WithOffersOnly = true };
        }
        else if (_filterIndex >= 4)
        {
            int kindIndex = _filterIndex - 4;
            if (Enum.IsDefined(typeof(VisitedPlaceKind), kindIndex))
            {
                query = query with { Kind = (VisitedPlaceKind)kindIndex };
            }
        }

        _result = _ledger.Query(query);
        if (_result.Groups.Count > 0)
        {
            for (int g = 0; g < _result.Groups.Count; g++)
            {
                VisitedPlaceGroup group = _result.Groups[g];
                _rows.Add(new RowEntry(true, group.Title.ToUpperInvariant() + " (" + group.Places.Count.ToString(CultureInfo.InvariantCulture) + ")", null));
                for (int i = 0; i < group.Places.Count; i++)
                {
                    _rows.Add(new RowEntry(false, string.Empty, group.Places[i]));
                }
            }
        }
        else
        {
            for (int i = 0; i < _result.Places.Count; i++)
            {
                _rows.Add(new RowEntry(false, string.Empty, _result.Places[i]));
            }
        }

        if (_ledger.Find(_selectedPlaceId) is null || !ContainsPlace(_selectedPlaceId))
        {
            _selectedPlaceId = _result.Places.Count > 0 ? _result.Places[0].Id : string.Empty;
            _plan = null;
            _planKey = string.Empty;
        }

        ClampScroll();
        EnsureSelectedVisible();
    }

    private bool ContainsPlace(string id)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsHeader && _rows[i].Place is { } place && string.Equals(place.Id, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private int SelectedRowIndex()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsHeader && _rows[i].Place is { } place
                && string.Equals(place.Id, _selectedPlaceId, StringComparison.Ordinal))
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

    private void SelectPlace(string id)
    {
        if (string.Equals(id, _selectedPlaceId, StringComparison.Ordinal))
        {
            return;
        }

        _selectedPlaceId = id;
        _plan = null;
        _planKey = string.Empty;
        EnsureSelectedVisible();
    }

    private void MoveSelection(int delta)
    {
        int index = SelectedRowIndex();
        if (_rows.Count == 0)
        {
            return;
        }

        if (index < 0)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (!_rows[i].IsHeader)
                {
                    SelectPlace(_rows[i].Place!.Id);
                    return;
                }
            }

            return;
        }

        int next = index + delta;
        while (next >= 0 && next < _rows.Count)
        {
            if (!_rows[next].IsHeader && _rows[next].Place is not null)
            {
                SelectPlace(_rows[next].Place!.Id);
                return;
            }

            next += delta;
        }
    }

    private void SelectBoundary(bool first)
    {
        if (first)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (!_rows[i].IsHeader)
                {
                    SelectPlace(_rows[i].Place!.Id);
                    return;
                }
            }
        }
        else
        {
            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                if (!_rows[i].IsHeader)
                {
                    SelectPlace(_rows[i].Place!.Id);
                    return;
                }
            }
        }
    }

    private void ScrollBy(int delta)
    {
        _scroll += delta;
        ClampScroll();
    }

    private void CycleFilter(int direction)
    {
        int count = 4 + Enum.GetValues<VisitedPlaceKind>().Length;
        _filterIndex = ((_filterIndex + direction) % count + count) % count;
        RebuildView();
        ShowStatus("ФИЛЬТР: " + FilterLabel(), Accent);
    }

    private void CycleSort()
    {
        _sortIndex = (_sortIndex + 1) % 4;
        RebuildView();
        ShowStatus("СОРТИРОВКА: " + SortLabel(), Accent);
    }

    private void CycleGroup()
    {
        _groupIndex = (_groupIndex + 1) % 3;
        RebuildView();
        ShowStatus("ГРУППИРОВКА: " + GroupLabel(), Accent);
    }

    private string FilterLabel()
    {
        if (_filterIndex == 1)
        {
            return "возврат";
        }

        if (_filterIndex == 2)
        {
            return "булавки";
        }

        if (_filterIndex == 3)
        {
            return "есть/осталось";
        }

        if (_filterIndex >= 4 && Enum.IsDefined(typeof(VisitedPlaceKind), _filterIndex - 4))
        {
            return PlaceVisitRules.KindTitle((VisitedPlaceKind)(_filterIndex - 4));
        }

        return "все";
    }

    private string SortLabel() => _sortIndex switch
    {
        1 => "по визитам",
        2 => "по имени",
        3 => "по типу",
        _ => "по последнему визиту",
    };

    private string GroupLabel() => _groupIndex switch
    {
        1 => "по типу",
        2 => "по региону",
        _ => "без групп",
    };

    private void ToggleReturnPinSelected()
    {
        if (_ledger is null || SelectedPlace is not { } place)
        {
            ShowStatus("МЕСТО НЕ ВЫБРАНО", ErrorColor);
            return;
        }

        if (string.Equals(_ledger.ReturnPinId, place.Id, StringComparison.Ordinal))
        {
            _ledger.SetReturnPin(string.Empty);
            ShowStatus("ПУНКТ ВОЗВРАТА СНЯТ", TextDim);
        }
        else
        {
            _ledger.SetReturnPin(place.Id);
            ShowStatus("КУДА ВЕРНУТЬСЯ: «" + place.Name + "»", ReturnPinColor);
        }

        NotifyLedgerChanged();
        RebuildView();
    }

    private void TogglePinnedSelected()
    {
        if (_ledger is null || SelectedPlace is not { } place)
        {
            ShowStatus("МЕСТО НЕ ВЫБРАНО", ErrorColor);
            return;
        }

        _ledger.SetPinned(place.Id, !place.IsPinned);
        NotifyLedgerChanged();
        ShowStatus(place.IsPinned ? "БУЛАВКА: «" + place.Name + "»" : "БУЛАВКА СНЯТА", Yellow);
    }

    private void DeleteSelected()
    {
        if (_ledger is null || SelectedPlace is not { } place)
        {
            ShowStatus("МЕСТО НЕ ВЫБРАНО", ErrorColor);
            return;
        }

        if (!_ledger.Delete(place.Id))
        {
            return;
        }

        _selectedPlaceId = string.Empty;
        _plan = null;
        _planKey = string.Empty;
        NotifyLedgerChanged();
        RebuildView();
        ShowStatus("УДАЛЕНО: «" + place.Name + "»", TextDim);
    }

    private void ReturnSelected()
    {
        if (_ledger is null || _map is null || SelectedPlace is not { } place)
        {
            ShowStatus("МЕСТО НЕ ВЫБРАНО", ErrorColor);
            return;
        }

        NavigationTarget target = ResolveTravelTarget(NavigationTarget.FromVisitedPlace(place));
        MapTravelOrder order = BuildOrder(target, "visited");
        TravelPlan plan = TravelPlanner.Plan(_map, order);
        _plan = plan;
        _planKey = string.Empty;
        if (!plan.IsFeasible)
        {
            string hint = plan.DenialHint.Length > 0 ? " · " + plan.DenialHint : string.Empty;
            ShowStatus("ЦЕЛЬ НЕДОСТУПНА: " + plan.Message + hint, ErrorColor);
            return;
        }

        _ledger.SetReturnPin(place.Id);
        NotifyLedgerChanged();
        NavigationIntent intent = NavigationIntent.FromOrder(order, plan, "visited");
        ShowStatus("ВОЗВРАТ: «" + place.Name + "» · " + plan.Steps.Count.ToString(CultureInfo.InvariantCulture) + " шаг.", Green);
        bool hasHost = TravelRequested is not null;
        TravelRequested?.Invoke(intent);
        if (hasHost && _open)
        {
            RequestClose();
        }
    }

    private MapTravelOrder BuildOrder(NavigationTarget target, string source)
    {
        string? shipNodeId = null;
        if (_galaxyIndex >= 0 && _systemIndex >= 0 && _galaxyIndex < UniverseMapConfig.GalaxyCount)
        {
            string candidate = NavigationTarget.SystemNodeId(_galaxyIndex, _systemIndex);
            if (_map is null || _map.GetNode(candidate) is not null)
            {
                shipNodeId = candidate;
            }
        }

        return new MapTravelOrder
        {
            Target = target,
            Capability = _capability,
            ShipNodeId = shipNodeId,
            GalaxyIndex = _galaxyIndex,
            SystemIndex = _systemIndex,
            CurrentFuel = _currentFuel,
            GameTime = _gameTime,
            Source = source,
            AutoPilot = true,
            Creative = _creativeMode,
            WorldSeed = _worldSeed,
        };
    }

    private TravelPlan? EnsurePlan(VisitedPlace? place)
    {
        if (place is null || _ledger is null || _map is null)
        {
            _plan = null;
            return null;
        }

        string key = place.Id + "|" + _ledger.ReturnPinId + "|" + _galaxyIndex.ToString(CultureInfo.InvariantCulture)
            + "|" + _systemIndex.ToString(CultureInfo.InvariantCulture) + "|" + ((int)_tech).ToString(CultureInfo.InvariantCulture)
            + "|" + (_creativeMode ? "c" : "n")
            + "|" + (double.IsNaN(_currentFuel) ? "nan" : _currentFuel.ToString("0.###", CultureInfo.InvariantCulture));
        if (_plan is not null && string.Equals(key, _planKey, StringComparison.Ordinal))
        {
            return _plan;
        }

        _planKey = key;
        NavigationTarget target = ResolveTravelTarget(NavigationTarget.FromVisitedPlace(place));
        _plan = TravelPlanner.Plan(_map, BuildOrder(target, "visited"));
        return _plan;
    }

    private NavigationCurrentSystem GetCurrentSystemContext()
    {
        if (_currentSystemContext is { } cached)
        {
            return cached;
        }

        NavigationCurrentSystem context = new(_galaxyIndex, _systemIndex, string.Empty, 0, false);
        try
        {
            if (_galaxyIndex >= 0 && _galaxyIndex < UniverseMapConfig.GalaxyCount && _systemIndex >= 0)
            {
                GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(_worldSeed, _galaxyIndex);
                if (_systemIndex < galaxy.StarCount)
                {
                    StarSystemModel model = StarSystemModel.Create(galaxy, _systemIndex);
                    string? stationName = model.Station?.Name;
                    string? firstBodyName = model.BodyCount > 0 ? model.Bodies[0].Planet.Name : null;
                    context = new NavigationCurrentSystem(
                        _galaxyIndex,
                        _systemIndex,
                        model.System.Name,
                        model.BodyCount,
                        model.HasStation,
                        stationName,
                        firstBodyName);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            DarkSpace.Core.Utils.Logging.Log.Warning("VisitedPlaces", $"Контекст текущей системы недоступен: {ex.Message}");
        }

        _currentSystemContext = context;
        return context;
    }

    private NavigationTarget ResolveTravelTarget(NavigationTarget target)
    {
        if (target.Kind == NavigationTargetKind.None)
        {
            return target;
        }

        string? currentNodeId = null;
        if (_galaxyIndex >= 0 && _systemIndex >= 0 && _galaxyIndex < UniverseMapConfig.GalaxyCount)
        {
            try
            {
                currentNodeId = NavigationTarget.SystemNodeId(_galaxyIndex, _systemIndex);
            }
            catch (ArgumentOutOfRangeException)
            {
                currentNodeId = null;
            }
        }

        NavigationLocalResolution local = NavigationContextRules.ResolveLocalTarget(
            target,
            GetCurrentSystemContext(),
            currentNodeId);
        return local.IsLocal && local.HasConcreteTarget ? local.Target : target;
    }

    private void NotifyLedgerChanged()
    {
        LedgerChanged?.Invoke();
    }

    private void ShowStatus(string text, Color color)
    {
        _statusText = text;
        _statusColor = color;
        _statusLeft = StatusSeconds;
        QueueRedraw();
    }

    /// <summary>Запрашивает закрытие; если хост не подписан — закрывается сама.</summary>
    public void RequestClose()
    {
        CloseRequested?.Invoke();
        if (_open)
        {
            Close();
        }
    }

    // ---------------------------------------------------------------------
    // Отрисовка
    // ---------------------------------------------------------------------

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_open || _ledger is null)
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

        DrawString(font, new Vector2(HeaderLeft, HeaderTitleBaseline), "ПОСЕЩЁННЫЕ МЕСТА", HorizontalAlignment.Left, -1f, TitleFontSize, Green);
        string summary = _result?.Summary ?? string.Empty;
        DrawString(
            font,
            new Vector2(HeaderLeft, HeaderTitleBaseline),
            FitText(font, summary, 360f, SmallFontSize),
            HorizontalAlignment.Right,
            HeaderRight - HeaderLeft,
            SmallFontSize,
            TextDim);

        DrawSearchAndFilter(font);
        DrawList(font);
        DrawCard(font);
        DrawFooter(font);

        if (_editKind != EditKind.None)
        {
            DrawEditOverlay(font);
        }
    }

    private void DrawSearchAndFilter(Font font)
    {
        string searchLine = "ПОИСК [/]: " + (_search.Length > 0 ? _search : "—");
        DrawString(font, new Vector2(HeaderLeft, SearchBaseline), FitText(font, searchLine, 280f, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, _search.Length > 0 ? Yellow : TextDim);
        string filterLine = "ФИЛЬТР [Tab]: " + FilterLabel() + " · СОРТ [T]: " + SortLabel() + " · ГРУППА [G]: " + GroupLabel();
        DrawString(font, new Vector2(HeaderLeft, FilterBaseline), FitText(font, filterLine, HeaderRight - HeaderLeft, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Accent);
    }

    private void DrawList(Font font)
    {
        DrawRect(ListRect, ListBackground);
        DrawRect(ListRect, ListBorder, false, 1f);
        int visible = VisibleRowCount();
        if (_rows.Count == 0)
        {
            string empty = _ledger!.Places.Count == 0
                ? "пока пусто: летайте — места появятся сами"
                : "ничего не найдено: измените поиск/фильтр";
            DrawString(font, new Vector2(ListLeft + 8, ListTop + 18), FitText(font, empty, ListWidth - 16, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, TextDim);
            return;
        }

        for (int i = 0; i < visible; i++)
        {
            int rowIndex = _scroll + i;
            if (rowIndex >= _rows.Count)
            {
                break;
            }

            RowEntry entry = _rows[rowIndex];
            float y = ListTop + (i * RowHeight);
            if (entry.IsHeader)
            {
                DrawRect(new Rect2(ListLeft + 1, y, ListWidth - 2, RowHeight - 1), HeaderBackground);
                DrawString(font, new Vector2(ListLeft + 5, y + 13), FitText(font, entry.Header, ListWidth - 10, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Green);
                continue;
            }

            VisitedPlace place = entry.Place!;
            bool selected = string.Equals(place.Id, _selectedPlaceId, StringComparison.Ordinal);
            bool returnPin = string.Equals(_ledger?.ReturnPinId, place.Id, StringComparison.Ordinal);
            if (selected)
            {
                DrawRect(new Rect2(ListLeft + 1, y, ListWidth - 2, RowHeight - 1), SelectedBackground);
            }

            Color color = selected ? Yellow : returnPin ? ReturnPinColor : place.IsPinned ? Accent : TextMain;
            string glyph = PlaceVisitRules.DefaultIconKey(place.Kind) switch
            {
                "sys" => "✦",
                "pln" => "●",
                "stn" => "▣",
                "ruin" => "☠",
                "mine" => "⛏",
                "poi" => "✧",
                "npc" => "☻",
                "shop" => "$",
                "trm" => "▤",
                "att" => "⊘",
                _ => "•",
            };
            string name = (place.IsPinned ? "★ " : string.Empty) + (returnPin ? "↩ " : string.Empty) + place.Name;
            string label = glyph + " " + name + "  [" + PlaceVisitRules.KindTitle(place.Kind) + " · " + place.VisitCount.ToString(CultureInfo.InvariantCulture) + "]";
            DrawString(font, new Vector2(ListLeft + 6, y + 13), FitText(font, label, ListWidth - 12, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, color);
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
        VisitedPlace? place = SelectedPlace;
        float x = CardLeft + CardPadding;
        float y = CardTop + 16f;
        float width = CardWidth - (2 * CardPadding);
        if (place is null)
        {
            DrawString(font, new Vector2(x, y), "МЕСТО", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
            DrawString(font, new Vector2(x, y + 16f), "выберите место слева", HorizontalAlignment.Left, -1f, BodyFontSize, TextDim);
            return;
        }

        DrawString(font, new Vector2(x, y), FitText(font, place.Name, width, SectionFontSize + 1), HorizontalAlignment.Left, -1f, SectionFontSize + 1, place.ColorHex.Length == 7 ? ParseHexColor(place.ColorHex, Yellow) : Yellow);
        y += 15f;
        DrawString(font, new Vector2(x, y), FitText(font, "тип: " + PlaceVisitRules.KindTitle(place.Kind) + " · регион: " + place.RegionKey, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Accent);
        y += 13f;
        string visits = "визитов: " + place.VisitCount.ToString(CultureInfo.InvariantCulture)
            + " · впервые: " + FormatTime(place.FirstVisitGameTime)
            + " · последний: " + FormatTime(place.LastVisitGameTime);
        DrawString(font, new Vector2(x, y), FitText(font, visits, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
        y += 13f;
        string flags = (string.Equals(_ledger?.ReturnPinId, place.Id, StringComparison.Ordinal) ? "↩ КУДА ВЕРНУТЬСЯ · " : string.Empty)
            + (place.IsPinned ? "★ БУЛАВКА" : "булавки нет");
        DrawString(font, new Vector2(x, y), FitText(font, flags, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, ReturnPinColor);
        y += 13f;
        string note = place.Note.Length > 0 ? "заметка: " + place.Note : "заметка: — (N — добавить)";
        DrawString(font, new Vector2(x, y), FitText(font, note, width, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, place.Note.Length > 0 ? TextMain : TextDim);
        y += 15f;
        DrawString(font, new Vector2(x, y), "ЧТО ТАМ ЕСТЬ / ОСТАЛОСЬ", HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        y += 14f;
        if (place.Offers.Count == 0)
        {
            DrawString(font, new Vector2(x, y), "— данных нет (хуки заданий/торговцев/ресурсов)", HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
            y += 13f;
        }
        else
        {
            int shown = Math.Min(place.Offers.Count, 5);
            for (int i = 0; i < shown; i++)
            {
                VisitedPlaceOffer offer = place.Offers[i];
                string line = (offer.IsRemaining ? "[+] " : "[–] ") + PlaceVisitRules.OfferKindTitle(offer.Kind) + ": " + offer.Text;
                DrawString(font, new Vector2(x, y), FitText(font, line, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, offer.IsRemaining ? Yellow : TextDim);
                y += 12f;
            }

            if (place.Offers.Count > shown)
            {
                DrawString(font, new Vector2(x, y), "+ ещё " + (place.Offers.Count - shown).ToString(CultureInfo.InvariantCulture), HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
                y += 12f;
            }
        }

        y += 2f;
        TravelPlan? plan = EnsurePlan(place);
        if (plan is not null && y <= CardTop + CardHeight - 52f)
        {
            string planLine = "ПЛАН: " + NavigationText.PlanSummary(plan);
            DrawString(font, new Vector2(x, y), FitText(font, planLine, width, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, plan.IsFeasible ? ReachableColor : ErrorColor);
            y += 13f;
            if (!plan.IsFeasible && plan.DenialHint.Length > 0 && y <= CardTop + CardHeight - 52f)
            {
                DrawString(font, new Vector2(x, y), FitText(font, plan.DenialHint, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, Yellow);
            }
        }

        DrawCardButton(font, ReturnButtonRect, "ВЕРНУТЬСЯ", ReachableColor);
        DrawCardButton(font, PinButtonRect, string.Equals(_ledger?.ReturnPinId, place.Id, StringComparison.Ordinal) ? "СНЯТЬ ПУНКТ" : "ПУНКТ", ReturnPinColor);
        DrawCardButton(font, DeleteButtonRect, "УДАЛИТЬ", ErrorColor);
        DrawCardButton(font, NoteButtonRect, "ЗАМЕТКА [N]", Accent);
        DrawCardButton(font, RenameButtonRect, "ИМЯ [R]", Accent);
    }

    private void DrawCardButton(Font font, Rect2 rect, string label, Color color)
    {
        DrawRect(rect, ButtonBackground);
        DrawRect(rect, color, false, 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 2f, rect.Position.Y + 13f),
            FitText(font, label, rect.Size.X - 4f, SmallFontSize),
            HorizontalAlignment.Center,
            rect.Size.X - 4f,
            SmallFontSize,
            color);
    }

    private void DrawFooter(Font font)
    {
        DrawRect(new Rect2(HeaderLeft, FooterSeparatorY, HeaderRight - HeaderLeft, 1), new Color(0.49f, 0.99f, 0f, 0.35f));
        bool gamepad = Controls.LastDevice != InputDeviceKind.KeyboardMouse;
        string first = gamepad
            ? "D-pad выбор · {confirm} вернуться · {abandon} пункт · {tab_next} фильтр · {back} закрыть"
            : "↑↓/W S выбор · Enter вернуться · P пункт · B булавка · N заметка · R имя · Del удалить";
        string second = gamepad
            ? "{tab_prev}/{guide} группа · {map_target} булавка · {back} назад"
            : "Tab фильтр · T сортировка · G группировка · / поиск · Esc закрыть";
        if (gamepad)
        {
            first = Controls.Format(first);
            second = Controls.Format(second);
        }

        float width = HeaderRight - HeaderLeft;
        DrawString(font, new Vector2(HeaderLeft, FooterHintBaseline), FitText(font, first, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
        if (_statusText.Length > 0)
        {
            DrawString(font, new Vector2(HeaderLeft, FooterStatusBaseline), FitText(font, _statusText, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, _statusColor);
            return;
        }

        DrawString(font, new Vector2(HeaderLeft, FooterStatusBaseline), FitText(font, second, width, SmallFontSize), HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
    }

    private void DrawEditOverlay(Font font)
    {
        string title = _editKind switch
        {
            EditKind.Search => "ПОИСК ПО МЕСТАМ",
            EditKind.Note => "ЗАМЕТКА",
            EditKind.Rename => "ПЕРЕИМЕНОВАНИЕ МЕСТА",
            _ => "ВВОД",
        };
        var rect = new Rect2(120, 170, 400, 86);
        DrawRect(rect, new Color(0.01f, 0.02f, 0.04f, 0.98f));
        DrawRect(rect, Yellow, false, 1.2f);
        DrawString(font, new Vector2(rect.Position.X + 12, rect.Position.Y + 20), title, HorizontalAlignment.Left, -1f, SectionFontSize, Green);
        string text = _editBuffer.Length > 0 ? _editBuffer + "_" : "_";
        DrawString(font, new Vector2(rect.Position.X + 12, rect.Position.Y + 44), FitText(font, text, rect.Size.X - 24, BodyFontSize), HorizontalAlignment.Left, -1f, BodyFontSize, Yellow);
        DrawString(font, new Vector2(rect.Position.X + 12, rect.Position.Y + 68), "Enter — сохранить · Esc — отмена · Backspace — стереть", HorizontalAlignment.Left, -1f, SmallFontSize, TextDim);
    }

    private static string FormatTime(double time)
    {
        int total = (int)Math.Clamp(Math.Floor(time), 0.0, int.MaxValue);
        int seconds = total % 60;
        int minutes = (total / 60) % 60;
        int hours = total / 3600;
        return hours > 0
            ? hours.ToString(CultureInfo.InvariantCulture) + "ч " + minutes.ToString("00", CultureInfo.InvariantCulture) + "м"
            : minutes.ToString(CultureInfo.InvariantCulture) + "м " + seconds.ToString("00", CultureInfo.InvariantCulture) + "с";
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
}
