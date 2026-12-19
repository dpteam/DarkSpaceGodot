using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Input;
using DarkSpace.Core.Media;
using DarkSpace.Core.Media.Reader;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Media;

/// <summary>
/// Автономная PS1-панель инопланетных СМИ (640×480): лента, 16 изданий, фильтры и поиск,
/// закладки, подписки, развёрнутая статья с версиями/слухами, координатами и датой, режим
/// «перевод ↔ инопланетный оригинал» и TTS read-along.
/// </summary>
/// <remarks>
/// <para>
/// Панель рисует себя сама в <see cref="_Draw"/> и не требует сцены <c>.tscn</c>, текстур и
/// звуковых файлов. Вся логика отбора, сортировки, версий и озвучки живёт в
/// <see cref="MediaReaderModel"/> (ядро без Godot), поэтому панель — тонкий адаптер ввода и
/// рисования. Состояние мира панель не меняет: подписки идут в ленту СМИ, закладки — в
/// настройки игрока.
/// </para>
/// <para>
/// Управление: клавиатура (↑/↓ — выбор, ←/→ — тема, Tab/Shift+Tab — вкладка, Enter — открыть,
/// Space — читать вслух, B — закладка, R — подписка, P — приоритет, T — перевод/оригинал,
/// O — сортировка, U/F/G — фильтры, M — архив, / — поиск, Esc — закрыть), мышь (ЛКМ — вкладки,
/// строки, бейджи и поиск, колесо — прокрутка, ПКМ — назад), геймпад (D-pad/стик — выбор,
/// A — открыть, X — закладка, Y — чтение вслух, LB/RB — вкладки, B — закрыть) и тач
/// (тап, долгий тап, перетаскивание списка/текста).
/// </para>
/// <para>
/// Бесшовный мир: панель открывается поверх любой сцены/хаба без загрузки, подмены сцены и
/// телепортов. Она получает <see cref="MediaState"/> из мира (<see cref="Configure"/>) или
/// строит детерминированное демо (<see cref="MediaReaderDemo"/>) и не является отдельным
/// уровнем — это обычный оверлей в общей сцене.
/// </para>
/// </remarks>
public partial class AlienMediaPanel : Control
{
    private const float DesignWidth = 640f;
    private const float DesignHeight = 480f;
    private const float PanelX = 8f;
    private const float PanelY = 8f;
    private const float PanelW = 624f;
    private const float PanelH = 464f;

    private const float TitleBaselineOffset = 24f;
    private const float SubtitleBaselineOffset = 44f;
    private const float HeaderLineOffset = 51f;

    private const float TabsY = 58f;
    private const float TabsHeight = 22f;
    private const float TabX = 20f;
    private const float TabWidth = 104f;
    private const float TabGap = 6f;
    private const float ModeBadgeX = 352f;
    private const float ModeBadgeW = 132f;
    private const float ArchiveBadgeX = 490f;
    private const float ArchiveBadgeW = 126f;

    private const float SearchY = 86f;
    private const float SearchH = 18f;
    private const float SearchX = 20f;
    private const float SearchW = 300f;
    private const float FilterX = 326f;
    private const float FilterW = 290f;

    private const float ListX = 20f;
    private const float ListY = 118f;
    private const float ListW = 228f;
    private const float ListH = 312f;
    private const float RowHeight = 22f;
    private const int VisibleRows = 14;

    private const float DetailX = 256f;
    private const float DetailY = 118f;
    private const float DetailW = 356f;
    private const float DetailH = 312f;
    private const float DetailPad = 10f;

    private const float FooterLine1Baseline = 442f;
    private const float FooterLine2Baseline = 459f;

    private const float BodyTop = 156f;
    private const float BodyHeight = 96f;
    private const float BodyLineHeight = 12f;
    private const int BodyFontSize = 9;

    private const int TitleFont = 15;
    private const int TabFont = 9;
    private const int BadgeFont = 8;
    private const int ListTitleFont = 9;
    private const int ListMetaFont = 7;
    private const int DetailHeaderFont = 8;
    private const int DetailTitleFont = 12;
    private const int DetailBodyFont = 9;
    private const int ChipFont = 7;
    private const int FooterFont = 8;

    private const float ChipHeight = 13f;
    private const float ChipGap = 4f;
    private const float ChipPadX = 5f;
    private const float StickThreshold = 0.55f;
    private const float StickReleaseThreshold = 0.3f;
    private const float ScrollWheelStep = 2f;
    private const float TouchRowDragStep = RowHeight;

    private static readonly Color RowBackground = new(0.025f, 0.035f, 0.055f, 0.88f);
    private static readonly Color RowHover = new(0.05f, 0.08f, 0.11f, 0.92f);
    private static readonly Color DetailBackground = new(0.02f, 0.028f, 0.046f, 0.9f);
    private static readonly Color Amber = new(1.0f, 0.82f, 0.28f);
    private static readonly Color DimText = new(0.5f, 0.6f, 0.75f);
    private static readonly Color MainText = new(0.86f, 0.91f, 0.96f);

    private readonly PointerGestureTracker _gestures = new();
    private MediaState? _state;
    private MediaReaderModel? _model;
    private MediaReaderPreferences? _preferences;
    private MediaReadAlongSession? _readAlong;
    private ulong _readAlongArticleId;
    private string _readAlongTitle = string.Empty;
    private bool _isOpen;
    private bool _searchMode;
    private bool _stickLatched;
    private float _stickX;
    private float _stickY;
    private float _dragAccumulator;
    private Vector2 _pointer = new(-1f, -1f);
    private int _hoverTab = -1;
    private int _hoverRow = -1;
    private bool _hoverModeBadge;
    private bool _hoverArchiveBadge;
    private bool _hoverSearch;
    private int _listScroll;
    private int _bodyScroll;
    private int _bodyLineCount;
    private int _bodyDimFrom;
    private readonly List<string> _bodyLines = new(32);

    /// <summary>Текущее состояние СМИ или <see langword="null"/> до настройки.</summary>
    public MediaState? State => _state;

    /// <summary>View-model панели (ядро без Godot).</summary>
    public MediaReaderModel? Model => _model;

    /// <summary>Настройки игрока (закладки и режимы).</summary>
    public MediaReaderPreferences? Preferences => _preferences;

    /// <summary>Открыта ли панель.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Активен ли ввод поискового запроса.</summary>
    public bool IsSearchMode => _searchMode;

    /// <summary>Игрок запросил закрытие (Esc/B/ПКМ).</summary>
    public event Action? CloseRequested;

    /// <summary>Статья отмечена прочитанной/открыта (Enter/A).</summary>
    public event Action<MediaArticle>? ArticleOpened;

    /// <summary>Подписка на издание изменилась (S/A в списке изданий).</summary>
    public event Action<MediaOutlet, bool>? SubscriptionChanged;

    /// <summary>Закладка изменилась (B/X).</summary>
    public event Action<MediaArticle, bool>? BookmarkChanged;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        if (_model == null)
        {
            Configure(MediaReaderDemo.CreateState());
        }

        _isOpen = true;
        Visible = true;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible || !_isOpen)
        {
            return;
        }

        if (_model != null && _state != null)
        {
            _model.AdvanceClock(_state.ClockSecond);
            SyncReadAlong();
        }

        if (_readAlong is { IsPlaying: true })
        {
            _readAlong.Advance((long)Math.Round(delta * 1_000.0, MidpointRounding.AwayFromZero));
        }

        if (_gestures.Poll(PointerGestureTracker.NowMs) is { } gesture)
        {
            HandleGesture(gesture);
        }

        QueueRedraw();
    }

    /// <summary>Настраивает панель на состояние СМИ и настройки игрока.</summary>
    /// <param name="state">Состояние СМИ (не <see langword="null"/>).</param>
    /// <param name="preferences">Настройки или <see langword="null"/> для новых.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если настройки относятся к другому миру.</exception>
    public void Configure(MediaState state, MediaReaderPreferences? preferences = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        _preferences = preferences ?? new MediaReaderPreferences(state.WorldSeed);
        _model = new MediaReaderModel(state, _preferences);
        _listScroll = 0;
        _bodyScroll = 0;
        _hoverTab = -1;
        _hoverRow = -1;
        _searchMode = false;
        _gestures.Reset();
        SyncReadAlong();
        QueueRedraw();
    }

    /// <summary>Показывает панель (при первом открытии строит демонстрационный мир).</summary>
    public void Open()
    {
        if (_model == null)
        {
            Configure(MediaReaderDemo.CreateState());
        }

        _isOpen = true;
        Visible = true;
        _gestures.Reset();
        QueueRedraw();
    }

    /// <summary>Скрывает панель и сбрасывает ввод.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _searchMode = false;
        _hoverTab = -1;
        _hoverRow = -1;
        _gestures.Reset();
        if (_readAlong != null)
        {
            _readAlong.Reset();
        }

        QueueRedraw();
    }

    /// <summary>Переключает вкладку панели.</summary>
    /// <param name="tab">Нужная вкладка.</param>
    public void SelectTab(MediaReaderTab tab) => ChangeModel(model => model.SetTab(tab));

    /// <summary>Переключает вкладку на шаг.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void SwitchTab(int step) => ChangeModel(model => model.CycleTab(step));

    /// <summary>Переключает режим заголовка: перевод ↔ инопланетный оригинал.</summary>
    public void CycleTitleMode() => ChangeModel(model => model.CycleTitleMode());

    /// <summary>Переключает тему ленты по кругу.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleTopic(int step) => ChangeModel(model => model.CycleTopic(step));

    /// <summary>Переключает порядок сортировки.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleSort(int step) => ChangeModel(model => model.CycleSort(step));

    /// <summary>Двигает выбор в списке.</summary>
    /// <param name="delta">Шаг (+1 вниз / −1 вверх).</param>
    public void MoveSelection(int delta) => ChangeModel(model => model.MoveSelection(delta));

    /// <summary>Открывает выбранную статью или переключает подписку в списке изданий.</summary>
    public void ActivateSelected()
    {
        if (_model == null)
        {
            return;
        }

        MediaArticle? before = _model.SelectedArticle;
        ulong? outletBefore = _model.SelectedOutletId;
        bool subscribedBefore = outletBefore.HasValue && _state != null && _state.Feed.IsSubscribed(outletBefore.Value);
        bool activated = _model.ActivateSelection();
        SyncReadAlong();
        QueueRedraw();
        if (_model.Tab == MediaReaderTab.Outlets && outletBefore.HasValue && _state != null)
        {
            bool subscribed = _state.Feed.IsSubscribed(outletBefore.Value);
            MediaOutlet? outlet = _state.FindOutlet(outletBefore.Value);
            if (outlet != null && subscribed != subscribedBefore)
            {
                SubscriptionChanged?.Invoke(outlet, subscribed);
            }

            return;
        }

        if (activated && before != null)
        {
            ArticleOpened?.Invoke(before);
        }
    }

    /// <summary>Переключает закладку текущей статьи.</summary>
    public void ToggleBookmark()
    {
        if (_model?.SelectedArticle is not { } article)
        {
            return;
        }

        bool bookmarked = _model.ToggleBookmark();
        SyncReadAlong();
        BookmarkChanged?.Invoke(article, bookmarked);
        QueueRedraw();
    }

    /// <summary>Переключает подписку на издание выбранной статьи/строки.</summary>
    public void ToggleSubscription()
    {
        if (_model == null || _state == null)
        {
            return;
        }

        ulong? outletId = _model.SelectedOutletId;
        bool subscribed = _model.ToggleSubscription();
        SyncReadAlong();
        if (outletId.HasValue && _state.FindOutlet(outletId.Value) is { } outlet)
        {
            SubscriptionChanged?.Invoke(outlet, subscribed);
        }

        QueueRedraw();
    }

    /// <summary>Переключает приоритет подписки выбранного издания.</summary>
    /// <param name="step">Шаг (+1 / −1).</param>
    public void CycleSubscriptionPriority(int step) => ChangeModel(model => model.CycleSubscriptionPriority(step));

    /// <summary>Включает или выключает фильтр «только непрочитанные».</summary>
    public void ToggleUnreadOnly() => ChangeModel(model => model.ToggleUnreadOnly());

    /// <summary>Включает или выключает фильтр «только подписки».</summary>
    public void ToggleSubscribedOnly() => ChangeModel(model => model.ToggleSubscribedOnly());

    /// <summary>Включает или выключает фильтр «только закладки».</summary>
    public void ToggleBookmarksOnly() => ChangeModel(model => model.ToggleBookmarksOnly());

    /// <summary>Включает или выключает показ устаревших выпусков.</summary>
    public void ToggleArchive() => ChangeModel(model => model.ToggleArchive());

    /// <summary>Открывает поле поиска.</summary>
    public void BeginSearch()
    {
        _searchMode = true;
        QueueRedraw();
    }

    /// <summary>Закрывает поле поиска, сохраняя запрос.</summary>
    public void EndSearch()
    {
        _searchMode = false;
        QueueRedraw();
    }

    /// <summary>Очищает поисковый запрос.</summary>
    public void ClearSearch() => ChangeModel(model => model.ClearSearch());

    /// <summary>Запускает, ставит на паузу или перезапускает чтение статьи вслух.</summary>
    public void ToggleReadAlong()
    {
        SyncReadAlong();
        _readAlong?.TogglePlay();
        QueueRedraw();
    }

    /// <summary>Обрабатывает клавишу (для хоста/тестов; поиск обрабатывается отдельно).</summary>
    /// <param name="code">Клавиша Godot.</param>
    public void HandleKey(Key code)
    {
        if (!_isOpen || _model == null)
        {
            return;
        }

        switch (code)
        {
            case Key.Escape:
                RequestClose();
                return;
            case Key.Tab:
                SwitchTab(1);
                return;
            case Key.E:
                SwitchTab(1);
                return;
            case Key.Q:
                SwitchTab(-1);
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
                ChangeModel(model => model.PageSelection(-1));
                return;
            case Key.Pagedown:
                ChangeModel(model => model.PageSelection(1));
                return;
            case Key.Home:
                ChangeModel(model => model.SelectRow(0));
                return;
            case Key.End:
                ChangeModel(model => model.SelectRow(int.MaxValue));
                return;
            case Key.Left:
            case Key.A:
                CycleTopic(-1);
                return;
            case Key.Right:
            case Key.D:
                CycleTopic(1);
                return;
            case Key.Enter:
            case Key.KpEnter:
                ActivateSelected();
                return;
            case Key.Space:
                ToggleReadAlong();
                return;
            case Key.B:
                ToggleBookmark();
                return;
            case Key.R:
                ToggleSubscription();
                return;
            case Key.P:
                CycleSubscriptionPriority(1);
                return;
            case Key.T:
                CycleTitleMode();
                return;
            case Key.O:
                CycleSort(1);
                return;
            case Key.U:
                ToggleUnreadOnly();
                return;
            case Key.F:
                ToggleSubscribedOnly();
                return;
            case Key.G:
                ToggleBookmarksOnly();
                return;
            case Key.M:
                ToggleArchive();
                return;
            case Key.Slash:
            case Key.KpDivide:
                BeginSearch();
                return;
            case Key.V:
                ChangeModel(model => model.CycleVerification(1));
                return;
            case Key.L:
                ChangeModel(model => model.CycleLanguage(1));
                return;
            case Key.N:
                ChangeModel(model => model.CycleOwnerFaction(1));
                return;
            case Key.C:
                ChangeModel(model => model.CycleBias(1));
                return;
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || !Visible || _model == null)
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = @event is InputEventScreenTouch touch
                ? PointerGestureTracker.ToLocal(this, touch.Position)
                : PointerGestureTracker.ToLocal(this, ((InputEventScreenDrag)@event).Position);
            if (_gestures.ProcessTouch(@event, local, PointerGestureTracker.NowMs) is { } gesture)
            {
                HandleGesture(gesture);
            }

            GetViewport()?.SetInputAsHandled();
            return;
        }

        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
            {
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                HandleKeyEvent(key, code);
                GetViewport()?.SetInputAsHandled();
                break;
            }

            case InputEventMouseMotion motion when !PointerGestureTracker.IsEmulatedMouse(motion):
                HandleMouseMotion(PointerGestureTracker.ToLocal(this, motion.Position));
                break;

            case InputEventMouseButton button when button.Pressed && !PointerGestureTracker.IsEmulatedMouse(button):
                HandleMouseButton(button, PointerGestureTracker.ToLocal(this, button.Position));
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventJoypadButton joy when joy.Pressed:
                HandleJoyButton(joy.ButtonIndex);
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventJoypadMotion motion:
                HandleJoyAxis(motion);
                GetViewport()?.SetInputAsHandled();
                break;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        if (!_isOpen || _model == null || font == null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(DesignWidth, DesignHeight);
        }

        DrawRect(new Rect2(Vector2.Zero, size), RunUiFormat.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, RunUiFormat.PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        DrawHeader(font);
        DrawTabs(font);
        DrawSearchRow(font);
        DrawList(font);
        DrawDetail(font);
        DrawFooter(font);
    }

    private void ChangeModel(Action<MediaReaderModel> action)
    {
        if (_model == null)
        {
            return;
        }

        action(_model);
        SyncReadAlong();
        QueueRedraw();
    }

    private void SyncReadAlong()
    {
        MediaReaderDetail? detail = _model?.Detail;
        if (detail == null)
        {
            _readAlong = null;
            _readAlongArticleId = 0UL;
            _readAlongTitle = string.Empty;
            _bodyScroll = 0;
            return;
        }

        if (_readAlong == null
            || _readAlongArticleId != detail.Article.Id
            || !string.Equals(_readAlongTitle, detail.Title, StringComparison.Ordinal))
        {
            _readAlong = new MediaReadAlongSession(detail.ReadAlong);
            _readAlongArticleId = detail.Article.Id;
            _readAlongTitle = detail.Title;
            _bodyScroll = 0;
        }
    }

    private void HandleKeyEvent(InputEventKey key, Key code)
    {
        if (_searchMode)
        {
            switch (code)
            {
                case Key.Escape:
                case Key.Enter:
                case Key.KpEnter:
                    EndSearch();
                    return;
                case Key.Backspace:
                    ChangeModel(model => model.BackspaceSearch());
                    return;
                case Key.Up:
                    MoveSelection(-1);
                    return;
                case Key.Down:
                    MoveSelection(1);
                    return;
                case Key.Pageup:
                    ChangeModel(model => model.PageSelection(-1));
                    return;
                case Key.Pagedown:
                    ChangeModel(model => model.PageSelection(1));
                    return;
            }

            long unicode = key.Unicode;
            if (unicode >= 32 && unicode != 127)
            {
                char symbol = (char)unicode;
                if (!char.IsControl(symbol))
                {
                    ChangeModel(model => model.AppendSearch(symbol));
                }
            }

            return;
        }

        if (key.ShiftPressed && code == Key.Tab)
        {
            SwitchTab(-1);
            return;
        }

        HandleKey(code);
    }

    private void HandleMouseMotion(Vector2 position)
    {
        _pointer = position;
        int hoverTab = HitTestTab(position);
        int hoverRow = HitTestRow(position);
        bool hoverMode = GetModeBadgeRect().HasPoint(position);
        bool hoverArchive = GetArchiveBadgeRect().HasPoint(position);
        bool hoverSearch = GetSearchRect().HasPoint(position);
        if (hoverTab != _hoverTab
            || hoverRow != _hoverRow
            || hoverMode != _hoverModeBadge
            || hoverArchive != _hoverArchiveBadge
            || hoverSearch != _hoverSearch)
        {
            _hoverTab = hoverTab;
            _hoverRow = hoverRow;
            _hoverModeBadge = hoverMode;
            _hoverArchiveBadge = hoverArchive;
            _hoverSearch = hoverSearch;
            QueueRedraw();
        }
    }

    private void HandleMouseButton(InputEventMouseButton button, Vector2 position)
    {
        _pointer = position;
        if (button.ButtonIndex == MouseButton.Right)
        {
            if (_searchMode)
            {
                EndSearch();
                return;
            }

            RequestClose();
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelUp)
        {
            ScrollAt(position, -ScrollWheelStep);
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelDown)
        {
            ScrollAt(position, ScrollWheelStep);
            return;
        }

        if (button.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        HandlePointerTap(position, secondary: false, doubleClick: button.DoubleClick);
    }

    private void HandlePointerTap(Vector2 position, bool secondary, bool doubleClick = false)
    {
        if (_model == null)
        {
            return;
        }

        if (secondary)
        {
            if (_searchMode)
            {
                EndSearch();
            }
            else
            {
                RequestClose();
            }

            return;
        }

        int tab = HitTestTab(position);
        if (tab >= 0)
        {
            SelectTab((MediaReaderTab)tab);
            return;
        }

        if (GetModeBadgeRect().HasPoint(position))
        {
            CycleTitleMode();
            return;
        }

        if (GetArchiveBadgeRect().HasPoint(position))
        {
            ToggleArchive();
            return;
        }

        if (GetSearchRect().HasPoint(position))
        {
            BeginSearch();
            return;
        }

        int row = HitTestRow(position);
        if (row < 0)
        {
            return;
        }

        bool alreadySelected = row == _model.SelectedRow;
        SelectRow(row);
        if (alreadySelected || doubleClick)
        {
            ActivateSelected();
        }
    }

    private void SelectRow(int row) => ChangeModel(model => model.SelectRow(row));

    private void ScrollAt(Vector2 position, float steps)
    {
        if (_model == null)
        {
            return;
        }

        if (GetDetailRect().HasPoint(position))
        {
            ScrollBody(steps);
            return;
        }

        MoveSelection(steps < 0f ? -1 : 1);
    }

    private void ScrollBody(float steps)
    {
        int max = Math.Max(0, _bodyLineCount - (int)(BodyHeight / BodyLineHeight));
        _bodyScroll = Math.Clamp(_bodyScroll + (int)MathF.Round(steps), 0, max);
        QueueRedraw();
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.A:
                ActivateSelected();
                break;
            case JoyButton.B:
            case JoyButton.Back:
            case JoyButton.Start:
                if (_searchMode)
                {
                    EndSearch();
                }
                else
                {
                    RequestClose();
                }

                break;
            case JoyButton.X:
                ToggleBookmark();
                break;
            case JoyButton.Y:
                ToggleReadAlong();
                break;
            case JoyButton.DpadUp:
                MoveSelection(-1);
                break;
            case JoyButton.DpadDown:
                MoveSelection(1);
                break;
            case JoyButton.DpadLeft:
            case JoyButton.LeftShoulder:
                SwitchTab(-1);
                break;
            case JoyButton.DpadRight:
            case JoyButton.RightShoulder:
                SwitchTab(1);
                break;
        }
    }

    private void HandleJoyAxis(InputEventJoypadMotion motion)
    {
        if (motion.Axis == JoyAxis.TriggerLeft && motion.AxisValue >= 0.5f)
        {
            ChangeModel(model => model.PageSelection(-1));
            return;
        }

        if (motion.Axis == JoyAxis.TriggerRight && motion.AxisValue >= 0.5f)
        {
            ChangeModel(model => model.PageSelection(1));
            return;
        }

        if (motion.Axis == JoyAxis.LeftX)
        {
            _stickX = motion.AxisValue;
        }
        else if (motion.Axis == JoyAxis.LeftY)
        {
            _stickY = motion.AxisValue;
        }
        else
        {
            return;
        }

        float absX = MathF.Abs(_stickX);
        float absY = MathF.Abs(_stickY);
        if (!_stickLatched)
        {
            if (absY >= StickThreshold)
            {
                _stickLatched = true;
                MoveSelection(_stickY < 0f ? -1 : 1);
            }
            else if (absX >= StickThreshold)
            {
                _stickLatched = true;
                CycleTopic(_stickX < 0f ? -1 : 1);
            }
        }
        else if (absX < StickReleaseThreshold && absY < StickReleaseThreshold)
        {
            _stickLatched = false;
        }
    }

    private void HandleGesture(PointerGestureEvent gesture)
    {
        var point = new Vector2(gesture.X, gesture.Y);
        switch (gesture.Kind)
        {
            case PointerGestureKind.Tap:
                HandlePointerTap(point, secondary: false);
                break;
            case PointerGestureKind.LongPress:
                HandlePointerTap(point, secondary: true);
                break;
            case PointerGestureKind.DragBegin:
                _dragAccumulator = 0f;
                break;
            case PointerGestureKind.Drag:
            {
                _dragAccumulator += gesture.DeltaY;
                if (MathF.Abs(_dragAccumulator) < TouchRowDragStep)
                {
                    return;
                }

                int steps = (int)(_dragAccumulator / TouchRowDragStep);
                _dragAccumulator -= steps * TouchRowDragStep;
                if (GetDetailRect().HasPoint(point))
                {
                    ScrollBody(steps);
                }
                else if (steps != 0)
                {
                    MoveSelection(steps > 0 ? 1 : -1);
                }

                break;
            }
            case PointerGestureKind.DragEnd:
            case PointerGestureKind.Cancel:
                _dragAccumulator = 0f;
                break;
        }
    }

    private void RequestClose()
    {
        if (CloseRequested != null)
        {
            CloseRequested.Invoke();
            return;
        }

        Close();
    }

    private void DrawHeader(Font font)
    {
        MediaReaderModel model = _model!;
        string title = RunUiFormat.FitSingleLine(
            font,
            "ИНОПЛАНЕТНЫЕ СМИ · " + model.OutletCount + " изданий",
            PanelW - 190f,
            TitleFont);
        DrawString(
            font,
            new Vector2(PanelX + 14f, PanelY + TitleBaselineOffset),
            title,
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(PanelX + PanelW - 176f, PanelY + TitleBaselineOffset),
            "НЕПРОЧИТАНО " + model.UnreadCount + " · ЗАКЛАДКИ " + model.BookmarkCount,
            HorizontalAlignment.Right,
            164f,
            8,
            Amber);

        string subtitle =
            "СИД " + (_state?.WorldSeed ?? 0UL).ToString("X8")
            + " · " + MediaAddressFormatter.FormatDate(model.NowSecond)
            + " · версии, слухи, координаты и озвучка";
        DrawString(
            font,
            new Vector2(PanelX + 14f, PanelY + SubtitleBaselineOffset),
            RunUiFormat.FitSingleLine(font, subtitle, PanelW - 28f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            RunUiFormat.Cyan);
        DrawLine(
            new Vector2(PanelX + 12f, PanelY + HeaderLineOffset),
            new Vector2(PanelX + PanelW - 12f, PanelY + HeaderLineOffset),
            RunUiFormat.DimBorder,
            1f);
    }

    private void DrawTabs(Font font)
    {
        MediaReaderModel model = _model!;
        string[] titles = { "ЛЕНТА", "ИЗДАНИЯ", "ЗАКЛАДКИ" };
        int[] counts = { model.Rows.Count, model.OutletCount, model.BookmarkCount };
        for (int index = 0; index < titles.Length; index++)
        {
            Rect2 rect = GetTabRect(index);
            bool selected = (int)model.Tab == index;
            bool hovered = _hoverTab == index;
            DrawRect(rect, selected ? RunUiFormat.Highlight : hovered ? RowHover : RowBackground);
            DrawRect(rect, selected ? RunUiFormat.Green : RunUiFormat.DimBorder, false, selected ? 1.5f : 1f);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 15f),
                titles[index] + " " + counts[index],
                HorizontalAlignment.Center,
                rect.Size.X,
                TabFont,
                selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : DimText);
        }

        Rect2 modeRect = GetModeBadgeRect();
        bool modeHover = _hoverModeBadge || modeRect.HasPoint(_pointer);
        DrawRect(modeRect, modeHover ? RowHover : RowBackground);
        DrawRect(modeRect, modeHover ? RunUiFormat.Cyan : RunUiFormat.DimBorder, false, 1f);
        DrawString(
            font,
            new Vector2(modeRect.Position.X, modeRect.Position.Y + 15f),
            "ЗАГОЛОВОК: " + (model.TitleMode == MediaReaderTitleMode.Alien ? "ОРИГИНАЛ" : "ПЕРЕВОД"),
            HorizontalAlignment.Center,
            modeRect.Size.X,
            BadgeFont,
            model.TitleMode == MediaReaderTitleMode.Alien ? RunUiFormat.Cyan : RunUiFormat.Green);

        Rect2 archiveRect = GetArchiveBadgeRect();
        bool archiveHover = _hoverArchiveBadge || archiveRect.HasPoint(_pointer);
        DrawRect(archiveRect, archiveHover ? RowHover : RowBackground);
        DrawRect(archiveRect, archiveHover ? RunUiFormat.Cyan : RunUiFormat.DimBorder, false, 1f);
        DrawString(
            font,
            new Vector2(archiveRect.Position.X, archiveRect.Position.Y + 15f),
            "АРХИВ: " + (model.Filter.IncludeExpired ? "ВКЛ" : "ВЫКЛ"),
            HorizontalAlignment.Center,
            archiveRect.Size.X,
            BadgeFont,
            model.Filter.IncludeExpired ? RunUiFormat.Green : DimText);
    }

    private void DrawSearchRow(Font font)
    {
        MediaReaderModel model = _model!;
        Rect2 searchRect = GetSearchRect();
        bool hover = _hoverSearch || searchRect.HasPoint(_pointer);
        DrawRect(searchRect, _searchMode ? RunUiFormat.Highlight : hover ? RowHover : RowBackground);
        DrawRect(searchRect, _searchMode ? RunUiFormat.Green : RunUiFormat.DimBorder, false, _searchMode ? 1.5f : 1f);
        string query = string.IsNullOrEmpty(model.SearchText) ? "введите слово и Enter" : model.SearchText;
        string searchLine = "ПОИСК: " + query + (_searchMode ? "_" : string.Empty);
        DrawString(
            font,
            new Vector2(searchRect.Position.X + 6f, searchRect.Position.Y + 13f),
            RunUiFormat.FitSingleLine(font, searchLine, searchRect.Size.X - 12f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            string.IsNullOrEmpty(model.SearchText) ? DimText : MainText);

        var filterRect = new Rect2(FilterX, SearchY, FilterW, SearchH);
        DrawRect(filterRect, RowBackground);
        DrawRect(filterRect, RunUiFormat.DimBorder, false, 1f);
        string topic = model.Filter.Topic.HasValue ? MediaText.TopicLabel(model.Filter.Topic.Value) : "все";
        string verification = model.Filter.Verification.HasValue
            ? MediaText.VerificationLabel(model.Filter.Verification.Value)
            : "любой";
        string outlet = "все";
        if (model.Filter.OutletId.HasValue && _state?.FindOutlet(model.Filter.OutletId.Value) is { } found)
        {
            outlet = found.Name;
        }

        string filterLine = "ТЕМА: " + topic + " · СТАТУС: " + verification + " · ИСТОЧНИК: " + outlet;
        if (model.Filter.Language.HasValue)
        {
            filterLine += " · ЯЗЫК: " + MediaText.LanguageLabel(model.Filter.Language.Value);
        }

        if (model.Filter.OwnerFaction.HasValue)
        {
            filterLine += " · ВЛАДЕЛЕЦ: " + MediaText.FactionLabel(model.Filter.OwnerFaction.Value);
        }

        if (model.Filter.Bias.HasValue)
        {
            filterLine += " · ЛИНИЯ: " + MediaText.BiasLabel(model.Filter.Bias.Value);
        }
        DrawString(
            font,
            new Vector2(filterRect.Position.X + 6f, filterRect.Position.Y + 13f),
            RunUiFormat.FitSingleLine(font, filterLine, filterRect.Size.X - 12f, BadgeFont),
            HorizontalAlignment.Left,
            -1f,
            BadgeFont,
            RunUiFormat.Cyan);

        string modeFlags = SortLabel(model.Sort)
            + (model.Filter.UnreadOnly ? " · НЕПРОЧИТАННЫЕ" : string.Empty)
            + (model.Filter.OnlySubscribed ? " · ПОДПИСКИ" : string.Empty)
            + (model.Filter.OnlyBookmarked ? " · ЗАКЛАДКИ" : string.Empty);
        DrawString(
            font,
            new Vector2(ListX, ListY - 6f),
            RunUiFormat.FitSingleLine(font, modeFlags, ListW, 7),
            HorizontalAlignment.Left,
            -1f,
            7,
            DimText);
    }

    private void DrawList(Font font)
    {
        MediaReaderModel model = _model!;
        var listRect = new Rect2(ListX, ListY, ListW, ListH);
        DrawRect(listRect, DetailBackground);
        DrawRect(listRect, RunUiFormat.DimBorder, false, 1f);

        int count = model.Tab == MediaReaderTab.Outlets ? model.OutletRows.Count : model.Rows.Count;
        if (count == 0)
        {
            DrawString(
                font,
                new Vector2(ListX + 10f, ListY + 24f),
                model.Tab == MediaReaderTab.Bookmarks ? "Закладок нет — нажмите B на статье" : "Ничего не найдено",
                HorizontalAlignment.Left,
                ListW - 20f,
                9,
                DimText);
            return;
        }

        int selected = model.SelectedRow;
        _listScroll = ScrollStart(selected, count, _listScroll);
        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _listScroll + row;
            if (index >= count)
            {
                break;
            }

            Rect2 rect = GetRowRect(row);
            bool isSelected = index == selected;
            bool hovered = index == _hoverRow;
            DrawRect(rect, isSelected ? RunUiFormat.Highlight : hovered ? RowHover : new Color(0f, 0f, 0f, 0f));
            if (isSelected)
            {
                DrawRect(new Rect2(rect.Position, new Vector2(2f, rect.Size.Y)), RunUiFormat.Green);
            }

            if (model.Tab == MediaReaderTab.Outlets)
            {
                DrawOutletRow(font, model.OutletRows[index], rect, isSelected, hovered);
            }
            else
            {
                DrawArticleRow(font, model.Rows[index], rect, isSelected, hovered);
            }
        }

        DrawListScrollbar(count, _listScroll);
    }

    private void DrawArticleRow(Font font, MediaReaderRow row, Rect2 rect, bool selected, bool hovered)
    {
        string markers = (selected ? "▸" : " ") + (row.IsUnread ? "●" : " ") + (row.IsBookmarked ? "★" : " ");
        Color titleColor = selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : row.IsUnread ? MainText : DimText;
        string title = markers + " " + row.Title;
        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 12f),
            RunUiFormat.FitSingleLine(font, title, rect.Size.X - 10f, ListTitleFont),
            HorizontalAlignment.Left,
            -1f,
            ListTitleFont,
            titleColor);
        string meta = row.BadgeLine.Length > 0 ? row.Meta + " · " + row.BadgeLine : row.Meta;
        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 20f),
            RunUiFormat.FitSingleLine(font, meta, rect.Size.X - 10f, ListMetaFont),
            HorizontalAlignment.Left,
            -1f,
            ListMetaFont,
            row.Verification == MediaVerification.Rumor ? RunUiFormat.Yellow : DimText);
    }

    private void DrawOutletRow(Font font, MediaReaderOutletRow row, Rect2 rect, bool selected, bool hovered)
    {
        string marker = (selected ? "▸" : " ") + (row.IsSubscribed ? "◆" : " ");
        Color titleColor = selected ? RunUiFormat.Green : hovered ? RunUiFormat.Cyan : MainText;
        string title = marker + " " + row.Name;
        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 12f),
            RunUiFormat.FitSingleLine(font, title, rect.Size.X - 10f, ListTitleFont),
            HorizontalAlignment.Left,
            -1f,
            ListTitleFont,
            titleColor);
        string meta = row.KindLabel + " · статей " + row.ArticleCount + " · новых " + row.UnreadCount;
        if (row.IsSubscribed)
        {
            meta += " · P" + row.SubscriptionPriority;
        }

        DrawString(
            font,
            new Vector2(rect.Position.X + 5f, rect.Position.Y + 20f),
            RunUiFormat.FitSingleLine(font, meta, rect.Size.X - 10f, ListMetaFont),
            HorizontalAlignment.Left,
            -1f,
            ListMetaFont,
            row.IsSubscribed ? RunUiFormat.Green : DimText);
    }

    private void DrawDetail(Font font)
    {
        MediaReaderModel model = _model!;
        var detailRect = new Rect2(DetailX, DetailY, DetailW, DetailH);
        DrawRect(detailRect, DetailBackground);
        DrawRect(detailRect, RunUiFormat.DimBorder, false, 1f);

        MediaReaderDetail? detail = model.Detail;
        if (detail == null)
        {
            DrawString(
                font,
                new Vector2(DetailX + DetailPad, DetailY + 28f),
                "Выберите статью слева.",
                HorizontalAlignment.Left,
                DetailW - (DetailPad * 2f),
                10,
                DimText);
            return;
        }

        float x = DetailX + DetailPad;
        float w = DetailW - (DetailPad * 2f);
        DrawString(
            font,
            new Vector2(x, DetailY + 16f),
            RunUiFormat.FitSingleLine(font, detail.OutletLine, w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            RunUiFormat.Cyan);
        DrawString(
            font,
            new Vector2(x, DetailY + 30f),
            RunUiFormat.FitSingleLine(font, detail.DateLine, w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            DimText);

        string coordinates = detail.CoordinatesLine;
        string firstLine = WrapFirst(font, coordinates, w, DetailHeaderFont, out string rest);
        DrawString(font, new Vector2(x, DetailY + 44f), firstLine, HorizontalAlignment.Left, -1f, DetailHeaderFont, DimText);
        DrawString(
            font,
            new Vector2(x, DetailY + 56f),
            RunUiFormat.FitSingleLine(font, rest, w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            DimText);
        DrawString(
            font,
            new Vector2(x, DetailY + 70f),
            RunUiFormat.FitSingleLine(font, detail.StatusLine, w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            detail.Article.Verification is MediaVerification.Rumor or MediaVerification.Retracted
                ? RunUiFormat.Yellow
                : DimText);

        DrawBadges(font, detail.Badges, new Vector2(x, DetailY + 78f), w);

        Color titleColor = model.TitleMode == MediaReaderTitleMode.Alien ? RunUiFormat.Cyan : RunUiFormat.Green;
        string fittedTitle = RunUiFormat.FitMultiline(font, detail.Title, w, DetailTitleFont, 2, out _);
        DrawMultilineString(
            font,
            new Vector2(x, DetailY + 108f),
            fittedTitle,
            HorizontalAlignment.Left,
            w,
            DetailTitleFont,
            2,
            titleColor);
        DrawString(
            font,
            new Vector2(x, DetailY + 140f),
            RunUiFormat.FitSingleLine(font, detail.SubtitleLine, w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            model.TitleMode == MediaReaderTitleMode.Alien ? DimText : RunUiFormat.Cyan);
        DrawLine(
            new Vector2(x, DetailY + 147f),
            new Vector2(x + w, DetailY + 147f),
            RunUiFormat.DimBorder,
            1f);

        DrawBody(font, detail, x, w);
        DrawVersions(font, detail, x, w);
        DrawReadAlong(font, x, w);
    }

    private void DrawBadges(Font font, IReadOnlyList<MediaReaderBadge> badges, Vector2 origin, float width)
    {
        float x = origin.X;
        float y = origin.Y;
        for (int i = 0; i < badges.Count; i++)
        {
            MediaReaderBadge badge = badges[i];
            float textWidth = font.GetStringSize(badge.Label, HorizontalAlignment.Left, -1, ChipFont).X;
            float chipWidth = textWidth + (ChipPadX * 2f);
            if (x + chipWidth > origin.X + width)
            {
                break;
            }

            var rect = new Rect2(x, y, chipWidth, ChipHeight);
            Color color = BadgeColor(badge.Kind);
            DrawRect(rect, new Color(color.R, color.G, color.B, 0.12f));
            DrawRect(rect, RunUiFormat.WithAlpha(color, 0.75f), false, 1f);
            DrawString(
                font,
                new Vector2(x + ChipPadX, y + 10f),
                badge.Label,
                HorizontalAlignment.Left,
                -1f,
                ChipFont,
                color);
            x += chipWidth + ChipGap;
        }
    }

    private void DrawBody(Font font, MediaReaderDetail detail, float x, float w)
    {
        BuildBodyLines(font, detail, w);
        _bodyLineCount = _bodyLines.Count;
        int visible = (int)(BodyHeight / BodyLineHeight);
        int max = Math.Max(0, _bodyLineCount - visible);
        if (_bodyScroll > max)
        {
            _bodyScroll = max;
        }

        for (int line = 0; line < visible; line++)
        {
            int index = _bodyScroll + line;
            if (index >= _bodyLines.Count)
            {
                break;
            }

            DrawString(
                font,
                new Vector2(x, DetailY + BodyTop + (line * BodyLineHeight)),
                _bodyLines[index],
                HorizontalAlignment.Left,
                -1f,
                BodyFontSize,
                BodyLineColor(index));
        }

        if (max > 0)
        {
            float trackX = x + w - 4f;
            var track = new Rect2(trackX, DetailY + BodyTop, 3f, BodyHeight);
            DrawRect(track, new Color(0f, 0f, 0f, 0.5f));
            float thumbHeight = Math.Max(10f, BodyHeight * (visible / (float)_bodyLineCount));
            float thumbY = DetailY + BodyTop + ((BodyHeight - thumbHeight) * (_bodyScroll / (float)max));
            DrawRect(new Rect2(trackX, thumbY, 3f, thumbHeight), RunUiFormat.Cyan);
        }
    }

    private void BuildBodyLines(Font font, MediaReaderDetail detail, float width)
    {
        _bodyLines.Clear();
        AppendWrapped(font, "Лид: " + detail.Lead, width, BodyFontSize);
        _bodyLines.Add(string.Empty);
        for (int i = 0; i < detail.Paragraphs.Count; i++)
        {
            AppendWrapped(font, detail.Paragraphs[i], width, BodyFontSize);
            _bodyLines.Add(string.Empty);
        }

        AppendWrapped(font, "«" + detail.Quote + "»", width, BodyFontSize);
        AppendWrapped(font, "Мнение: " + detail.Opinion, width, BodyFontSize);
        AppendWrapped(font, detail.EditorialLine, width, BodyFontSize);
        AppendWrapped(font, detail.StandingLine, width, BodyFontSize);
        AppendWrapped(font, detail.AccessLine, width, BodyFontSize);
        if (!string.IsNullOrEmpty(detail.CorrectionLine))
        {
            AppendWrapped(font, detail.CorrectionLine, width, BodyFontSize);
        }

        if (!string.IsNullOrEmpty(detail.MissionLine))
        {
            AppendWrapped(font, detail.MissionLine, width, BodyFontSize);
        }

        if (!string.IsNullOrEmpty(detail.Translation.LiteralLine))
        {
            AppendWrapped(font, "Словарь: " + detail.Translation.LiteralLine, width, BodyFontSize);
        }

        _bodyDimFrom = _bodyLines.Count;
        AppendWrapped(font, "Источник: " + detail.SourceLine, width, BodyFontSize);
    }

    private Color BodyLineColor(int index)
    {
        return index >= _bodyDimFrom ? DimText : MainText;
    }

    private void DrawVersions(Font font, MediaReaderDetail detail, float x, float w)
    {
        if (!detail.HasVersions)
        {
            return;
        }

        var builder = new StringBuilder(96);
        builder.Append("ВЕРСИЙ: ").Append(detail.VersionCount).Append(" · ");
        for (int i = 0; i < detail.Versions.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            MediaReaderVersion version = detail.Versions[i];
            builder.Append(version.OutletName);
            if (version.IsCurrent)
            {
                builder.Append('*');
            }
        }

        DrawString(
            font,
            new Vector2(x, DetailY + 258f),
            RunUiFormat.FitSingleLine(font, builder.ToString(), w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            RunUiFormat.Cyan);
    }

    private void DrawReadAlong(Font font, float x, float w)
    {
        MediaReaderDetail? detail = _model?.Detail;
        if (detail == null || _readAlong == null || !detail.ReadAlong.HasSpeech)
        {
            return;
        }

        DrawLine(
            new Vector2(x, DetailY + 266f),
            new Vector2(x + w, DetailY + 266f),
            RunUiFormat.DimBorder,
            1f);
        string seconds = Math.Round(_readAlong.Script.TotalDurationMs / 1_000.0)
            .ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        string stateLabel = _readAlong.IsPlaying ? "ИДЁТ" : _readAlong.IsFinished ? "ЗАВЕРШЕНО" : "ПАУЗА";
        string label = "ЧТЕНИЕ ВСЛУХ · " + _readAlong.Script.WordCount + " слов · " + seconds + " с · " + stateLabel;
        DrawString(
            font,
            new Vector2(x, DetailY + 278f),
            RunUiFormat.FitSingleLine(font, label, w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            _readAlong.IsPlaying ? RunUiFormat.Green : DimText);

        var bar = new Rect2(x, DetailY + 284f, w, 6f);
        DrawRect(bar, new Color(0f, 0f, 0f, 0.6f));
        DrawRect(bar, RunUiFormat.DimBorder, false, 1f);
        float progress = (float)_readAlong.Progress01;
        if (progress > 0f)
        {
            DrawRect(new Rect2(x + 1f, DetailY + 285f, (w - 2f) * progress, 4f), RunUiFormat.Cyan);
        }

        MediaReadAlongSegment? segment = _readAlong.Current ?? detail.ReadAlong.Segments[0];
        DrawString(
            font,
            new Vector2(x, DetailY + 296f),
            RunUiFormat.FitSingleLine(font, segment.Text, w, DetailHeaderFont),
            HorizontalAlignment.Left,
            -1f,
            DetailHeaderFont,
            MainText);
    }

    private void DrawFooter(Font font)
    {
        InputDeviceKind device = Controls.HintDevice;
        string line1 = PromptFormatter.Format(
            "{pad_v} — выбор · {tab_prev}/{tab_next} — вкладка · {confirm} — открыть · {back} — закрыть",
            device);
        DrawString(
            font,
            new Vector2(PanelX + 14f, FooterLine1Baseline),
            RunUiFormat.FitSingleLine(font, line1, PanelW - 28f, FooterFont),
            HorizontalAlignment.Left,
            -1f,
            FooterFont,
            RunUiFormat.Cyan);
        string line2 =
            "←/→ тема · T оригинал · O сорт · U/F/G/M фильтры · L/N/C среда · R подписка · / поиск";
        DrawString(
            font,
            new Vector2(PanelX + 14f, FooterLine2Baseline),
            RunUiFormat.FitSingleLine(font, line2, PanelW - 28f, FooterFont),
            HorizontalAlignment.Left,
            -1f,
            FooterFont,
            DimText);
    }

    private void DrawListScrollbar(int count, int scroll)
    {
        if (count <= VisibleRows)
        {
            return;
        }

        float x = ListX + ListW - 5f;
        var track = new Rect2(x, ListY + 4f, 3f, ListH - 8f);
        DrawRect(track, new Color(0f, 0f, 0f, 0.5f));
        float thumb = Math.Max(12f, track.Size.Y * (VisibleRows / (float)count));
        float max = Math.Max(1, count - VisibleRows);
        float y = track.Position.Y + ((track.Size.Y - thumb) * (scroll / max));
        DrawRect(new Rect2(x, y, 3f, thumb), RunUiFormat.Cyan);
    }

    private static int ScrollStart(int selected, int count, int scroll)
    {
        if (count <= VisibleRows)
        {
            return 0;
        }

        int start = scroll;
        if (selected < start)
        {
            start = selected;
        }
        else if (selected >= start + VisibleRows)
        {
            start = selected - VisibleRows + 1;
        }

        return Math.Clamp(start, 0, count - VisibleRows);
    }

    private static string SortLabel(MediaReaderSort sort) => sort switch
    {
        MediaReaderSort.Newest => "СОРТ: НОВЫЕ",
        MediaReaderSort.Importance => "СОРТ: ВАЖНЫЕ",
        MediaReaderSort.Outlet => "СОРТ: ИЗДАНИЕ",
        _ => "СОРТ: ЛЕНТА",
    };

    private static Color BadgeColor(MediaReaderBadgeKind kind) => kind switch
    {
        MediaReaderBadgeKind.Priority => RunUiFormat.Red,
        MediaReaderBadgeKind.Rumor => RunUiFormat.Yellow,
        MediaReaderBadgeKind.Retraction => RunUiFormat.Red,
        MediaReaderBadgeKind.Verification => RunUiFormat.Green,
        MediaReaderBadgeKind.Version => RunUiFormat.Cyan,
        MediaReaderBadgeKind.Subscription => RunUiFormat.Green,
        MediaReaderBadgeKind.Bookmark => Amber,
        MediaReaderBadgeKind.Unread => RunUiFormat.Cyan,
        MediaReaderBadgeKind.Freshness => DimText,
        _ => RunUiFormat.Cyan,
    };

    private static string WrapFirst(Font font, string text, float width, int fontSize, out string rest)
    {
        rest = string.Empty;
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var current = new StringBuilder(text.Length);
        for (int i = 0; i < words.Length; i++)
        {
            string candidate = current.Length == 0 ? words[i] : current + " " + words[i];
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X > width && current.Length > 0)
            {
                rest = string.Join(' ', words, i, words.Length - i);
                return current.ToString();
            }

            current.Clear();
            current.Append(candidate);
        }

        rest = string.Empty;
        return current.ToString();
    }

    private void AppendWrapped(Font font, string? text, float width, int fontSize)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var current = new StringBuilder(text.Length);
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= width)
            {
                current.Clear();
                current.Append(candidate);
                continue;
            }

            if (current.Length > 0)
            {
                _bodyLines.Add(current.ToString());
                current.Clear();
            }

            string remaining = word;
            while (font.GetStringSize(remaining, HorizontalAlignment.Left, -1, fontSize).X > width && remaining.Length > 1)
            {
                int take = Math.Max(1, remaining.Length - 1);
                while (take > 1 && font.GetStringSize(remaining[..take], HorizontalAlignment.Left, -1, fontSize).X > width)
                {
                    take--;
                }

                _bodyLines.Add(remaining[..take]);
                remaining = remaining[take..];
            }

            current.Append(remaining);
        }

        if (current.Length > 0)
        {
            _bodyLines.Add(current.ToString());
        }
    }

    private Rect2 GetTabRect(int index)
        => new(TabX + (index * (TabWidth + TabGap)), TabsY, TabWidth, TabsHeight);

    private Rect2 GetModeBadgeRect() => new(ModeBadgeX, TabsY, ModeBadgeW, TabsHeight);

    private Rect2 GetArchiveBadgeRect() => new(ArchiveBadgeX, TabsY, ArchiveBadgeW, TabsHeight);

    private Rect2 GetSearchRect() => new(SearchX, SearchY, SearchW, SearchH);

    private Rect2 GetListRect() => new(ListX, ListY, ListW, ListH);

    private Rect2 GetDetailRect() => new(DetailX, DetailY, DetailW, DetailH);

    private Rect2 GetRowRect(int row) => new(ListX + 3f, ListY + 4f + (row * RowHeight), ListW - 9f, RowHeight - 1f);

    private int HitTestTab(Vector2 position)
    {
        for (int index = 0; index < 3; index++)
        {
            if (GetTabRect(index).HasPoint(position))
            {
                return index;
            }
        }

        return -1;
    }

    private int HitTestRow(Vector2 position)
    {
        if (_model == null || !GetListRect().HasPoint(position))
        {
            return -1;
        }

        int count = _model.Tab == MediaReaderTab.Outlets ? _model.OutletRows.Count : _model.Rows.Count;
        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _listScroll + row;
            if (index >= count)
            {
                break;
            }

            if (GetRowRect(row).HasPoint(position))
            {
                return index;
            }
        }

        return -1;
    }
}
