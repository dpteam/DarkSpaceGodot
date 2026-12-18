using System;
using System.Collections.Generic;
using DarkSpace.Core.Guide;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Guide;

/// <summary>
/// Внутриигровой «Путеводитель»: полноэкранная панель с разделами, статьями, DLC-тизерами
/// и «изъятыми» материалами, оформленная в духе PS1-терминала.
/// </summary>
/// <remarks>
/// <para>
/// Панель только отображает <see cref="Catalog"/> и хранит собственное состояние навигации:
/// выбранный раздел и статью, режим (список или статья), прокрутку и шуточный счётчик предзаказов.
/// В мир она ничего не отправляет и ничего не сохраняет.
/// </para>
/// <para>
/// Вёрстка не хранит координат: сетку, перенос текста и прокрутку считает
/// <see cref="GuideLayout"/>/<see cref="GuideTextLayout"/>/<see cref="GuideScrollState"/> из
/// <c>DarkSpace.Core</c> по фактическому размеру Control. Поэтому панель одинаково аккуратно
/// выглядит и на базовом кадре 640×480, и при масштабе интерфейса 75–200 %, когда логический
/// кадр становится меньше или больше базового: текст переносится по словам, длинные слова
/// режутся, а нижняя зона статьи ужимается по приоритету.
/// </para>
/// <para>
/// Хост передаёт в <see cref="HandleKey"/> свежие нажатия клавиш. Клавиши закрытия
/// (H, F1, Escape) панель не обрабатывает: их ловит хост и вызывает <see cref="Close"/>.
/// Клавиша путеводителя работает как переключатель: хост закрывает уже открытую панель, а не
/// вызывает <see cref="Open"/> повторно (иначе навигация и прокрутка сбрасывались бы вместо
/// закрытия; см. <c>PanelToggleModel</c>).
/// </para>
/// <para>
/// Вся графика рисуется процедурно в <c>_Draw</c> через <see cref="ThemeDB.FallbackFont"/>
/// и палитру <see cref="PsxMenuTheme"/>; внешние ассеты и случайность не используются.
/// </para>
/// <para>
/// Мышь и тач: наведение синхронизирует выбор строки, клик/тап по разделу выбирает его,
/// по статье — сразу открывает статью; колесо и перетаскивание прокручивают статью (в списке
/// колесо двигает выбор); ПКМ/долгий тап в статье возвращают к списку, в списке — просят хост
/// закрыть путеводитель.
/// </para>
/// </remarks>
public partial class GuidePanel : Control, IUiHandTarget
{
    private enum GuideMode
    {
        List,
        Article,
    }

    // ---------------------------------------------------------------------
    // Тексты интерфейса
    // ---------------------------------------------------------------------

    private const string HeaderTitle = "ПУТЕВОДИТЕЛЬ";
    private const string HeaderSubtitle = "Архитектор-16 · отдел пропаганды · вер. 0.1.0";
    private const string DisclaimerText = "Путеводитель может ошибаться. Данные предоставлены отделом пропаганды.";
    private const string TeaserServerNote = "сервер: подвал отдела пропаганды · пинг 9999 мс";
    private const string TeaserInterruptedText = "СОЕДИНЕНИЕ ПРЕРВАНО. Проверьте наличие DLC в вашем кошельке.";
    private const string TeaserPromptText = "[ ПРЕДЗАКАЗ — 999 кр. ]";
    private const string TeaserFinePrint = "* предзаказ невозвратный, как и ваши надежды";
    private const string PreorderAcceptedText = "Предзаказ принят. Кредиты списаны. (шутка) …или нет.";
    private const string EmptyCatalogText = "Путеводитель пуст.";
    private const string EmptySectionText = "В разделе нет статей.";
    private const string TeaserPrefix = "[DLC] ";
    private const string RedactedPrefix = "[ИЗЪЯТО] ";
    private const string FooterPrefix = "— ";
    private const string FallbackTitle = "—";

    // ---------------------------------------------------------------------
    // Логика, отрисовка и анимация
    // ---------------------------------------------------------------------

    private const int WheelScrollLines = 2;
    private const float TeaserLoadSeconds = 1.2f;
    private const float TeaserMaxProgress = 0.97f;
    private const int TeaserMaxPercent = 97;
    private const float FallbackCharWidthRatio = 0.6f;

    // Отступы отрисовки строк списка (масштабируются вместе с сеткой).
    private const float ListTextInsetXBase = 7f;
    private const float ListRowInsetYBase = 2f;
    private const float ListBaselineOffsetBase = 15f;

    // Отступы кнопки предзаказа (масштабируются вместе с сеткой).
    private const float PromptPaddingXBase = 8f;
    private const float PromptTextBaselineBase = 14f;
    private const float PromptHoverGrowBase = 6f;

    // Шуточная «загрузка» DLC.
    private const float LoadingBarWidthBase = 300f;
    private const float LoadingBarHeightBase = 16f;
    private const float LoadingBarInnerInsetBase = 2f;
    private const float LoadingTextOffsetYBase = -8f;
    private const float LoadingBarOffsetYBase = 6f;
    private const float LoadingNoteOffsetYBase = 36f;

    // ---------------------------------------------------------------------
    // Палитра (производная от PsxMenuTheme)
    // ---------------------------------------------------------------------

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color ColumnDividerColor = new(0f, 0.9f, 0.9f, 0.25f);
    private static readonly Color TitleSeparatorColor = new(0.49f, 0.99f, 0f, 0.35f);
    private static readonly Color SelectionTint = new(0.49f, 0.99f, 0f, 0.16f);
    private static readonly Color ScrollTrackColor = new(0f, 0.9f, 0.9f, 0.12f);
    private static readonly Color ScrollThumbColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color Amber = new(1f, 0.85f, 0.3f);
    private static readonly Color AmberTint = new(1f, 0.85f, 0.3f, 0.14f);
    private static readonly Color WarningOrange = new(1f, 0.55f, 0.3f);
    private static readonly Color RedactedTitleColor = new(0.78f, 0.38f, 0.38f);
    private static readonly Color RedactedTextColor = new(0.68f, 0.44f, 0.44f);
    private static readonly Color DarkAmberText = new(0.28f, 0.2f, 0.02f);
    private static readonly Color DarkRedText = new(0.32f, 0.06f, 0.06f);
    private static readonly Color LoadingBarTrack = new(0f, 0f, 0f, 0.55f);
    private static readonly Color LoadingBarBorder = new(0f, 0.9f, 0.9f, 0.55f);

    private GuideCatalog _catalog = GuideCatalog.Default;
    private GuideMode _mode = GuideMode.List;
    private bool _focusEntries = true;
    private int _selectedSection;
    private int _selectedEntry;
    private int _sectionScroll;
    private int _entryScroll;
    private GuideEntry? _currentEntry;
    private GuideScrollState _scroll = GuideScrollState.Empty;
    private int _preorders;
    private string _preorderMessage = string.Empty;
    private float _teaserElapsed;
    private bool _teaserLoading;
    private bool _open;
    private readonly PointerGestureTracker _touch = new();
    private readonly DragScrollModel _dragScroll = new();
    private Rect2 _promptRect;
    private bool _promptHover;
    private bool _pendingHostBack;
    private long _releaseHostBackFrame = -1;

    // Сетка пересчитывается только при изменении размера Control.
    private GuideLayout _layout = GuideLayout.Compute(GuideLayout.DesignWidth, GuideLayout.DesignHeight);
    private float _layoutWidth = -1f;
    private float _layoutHeight = -1f;

    // Замер шрифта и кэш переноса тела открытой статьи.
    private Font? _font;
    private GuideTextMeasure? _measure;
    private IReadOnlyList<string> _bodyLines = Array.Empty<string>();
    private string? _bodyCacheId;
    private float _bodyCacheWidth = -1f;
    private int _bodyCacheFont = -1;

    /// <summary>
    /// Каталог, который показывает панель. По умолчанию — <see cref="GuideCatalog.Default"/>.
    /// </summary>
    /// <remarks>
    /// Присвоение нового каталога сбрасывает навигацию в режим списка и выбирает первый раздел;
    /// счётчик шуточных предзаказов при этом сохраняется.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Значение равно <see langword="null"/>.</exception>
    public GuideCatalog Catalog
    {
        get => _catalog;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(_catalog, value))
            {
                return;
            }

            _catalog = value;
            ResetForCatalogChange();
        }
    }

    /// <summary>
    /// Открыта ли панель логически (сразу после <c>Open</c>; во время портального
    /// закрытия <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Текущая сетка панели (пересчитывается при изменении размера Control).</summary>
    internal GuideLayout Layout
    {
        get
        {
            if (!Mathf.IsEqualApprox(_layoutWidth, Size.X) || !Mathf.IsEqualApprox(_layoutHeight, Size.Y))
            {
                _layout = GuideLayout.Compute(Size.X, Size.Y);
                _layoutWidth = Size.X;
                _layoutHeight = Size.Y;
                // Ширина колонки и кегль могли измениться — перенос тела пересоберётся при отрисовке.
                _bodyCacheId = null;
                _bodyLines = Array.Empty<string>();
            }

            return _layout;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Путеводитель рисуется в кадре 640×480: при Expand/масштабе UI кадр центрируется.
        UiDesignFrame.Apply(this);

        long frame = (long)Engine.GetProcessFrames();
        if (_releaseHostBackFrame >= 0 && frame >= _releaseHostBackFrame)
        {
            _releaseHostBackFrame = -1;
            Godot.Input.ParseInputEvent(new InputEventKey
            {
                Keycode = Key.Escape,
                PhysicalKeycode = Key.Escape,
                Pressed = false,
            });
        }

        if (_pendingHostBack)
        {
            _pendingHostBack = false;
            _releaseHostBackFrame = frame + 2;
            Godot.Input.ParseInputEvent(new InputEventKey
            {
                Keycode = Key.Escape,
                PhysicalKeycode = Key.Escape,
                Pressed = true,
            });
        }

        if (!Visible)
        {
            _touch.Reset();
            _dragScroll.Reset();
            return;
        }

        if (!_open)
        {
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            HandlePointerBack();
        }

        if (_mode == GuideMode.Article && _teaserLoading && _currentEntry is { Kind: GuideEntryKind.Teaser })
        {
            _teaserElapsed += (float)Math.Max(0.0, delta);
            if (_teaserElapsed >= TeaserLoadSeconds)
            {
                _teaserElapsed = TeaserLoadSeconds;
                _teaserLoading = false;
            }
        }

        QueueRedraw();
    }

    /// <summary>
    /// Показывает панель и переводит её в режим списка разделов, сбрасывая прокрутку и состояние
    /// загрузки текущей статьи.
    /// </summary>
    /// <remarks>
    /// Выбранные раздел, статья и позиция фокуса сохраняются; счётчик предзаказов не сбрасывается.
    /// Повторный вызов на уже открытой панели — no-op: так «двойной тап» по H/F1 не сбрасывает
    /// навигацию (хост сначала закрывает панель, а не открывает её заново).
    /// </remarks>
    public void Open()
    {
        if (_open)
        {
            return;
        }

        _mode = GuideMode.List;
        _currentEntry = null;
        ResetArticleState();
        ClampSelection();
        EnsureSectionVisible();
        EnsureEntryVisible();
        _touch.Reset();
        _dragScroll.Reset();
        _promptHover = false;
        _pendingHostBack = false;
        _open = true;
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            QueueRedraw();
        });
    }

    /// <summary>
    /// Скрывает панель. Состояние навигации и счётчик предзаказов сохраняются до следующего
    /// <see cref="Open"/>.
    /// </summary>
    /// <remarks>Скрытие происходит на пике короткого портального перехода.</remarks>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _touch.Reset();
        _dragScroll.Reset();
        _promptHover = false;
        _pendingHostBack = false;
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            QueueRedraw();
        });
    }

    /// <summary>
    /// Обрабатывает нажатие клавиши навигации, пока панель видима.
    /// </summary>
    /// <param name="key">Клавиша свежего нажатия (хост вызывает метод один раз на нажатие).</param>
    /// <returns>
    /// <see langword="true"/>, если клавиша обработана панелью; <see langword="false"/>, если панель
    /// скрыта или клавиша не относится к навигации (например, H, F1, Escape — их обрабатывает хост).
    /// </returns>
    /// <remarks>
    /// В списке: Up/W и Down/S (и PageUp/PageDown) двигают выбор в активной колонке,
    /// Left/Right/Tab переключают колонку, Enter/Пробел открывают статью или переходят к списку статей.
    /// В статье: Up/W, Down/S, Right, PageUp/PageDown прокручивают текст по визуальным строкам,
    /// Left/Backspace возвращают к списку, Enter/Пробел в DLC-тизере после окончания шуточной
    /// загрузки оформляют «предзаказ».
    /// </remarks>
    public bool HandleKey(Key key)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        return _mode == GuideMode.Article ? HandleArticleKey(key) : HandleListKey(key);
    }

    /// <summary>
    /// Обрабатывает каноническое действие роутера (клавиатура и геймпад).
    /// Возвращает <see langword="true"/>, если действие обработано панелью; <see langword="false"/>
    /// для <see cref="InputAction.UiBack"/> в списке — тогда хост закрывает путеводитель.
    /// </summary>
    public bool HandleAction(InputAction action)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        if (_mode == GuideMode.Article)
        {
            switch (action)
            {
                case InputAction.GuideBackToList:
                case InputAction.UiBack:
                    BackToList();
                    return true;
                case InputAction.UiUp:
                    ScrollArticle(-1);
                    return true;
                case InputAction.UiDown:
                case InputAction.UiRight:
                    ScrollArticle(1);
                    return true;
                case InputAction.UiPageUp:
                    ScrollArticle(-GetPageStep());
                    return true;
                case InputAction.UiPageDown:
                    ScrollArticle(GetPageStep());
                    return true;
                case InputAction.UiConfirm:
                    TryPreorder();
                    return true;
                default:
                    return false;
            }
        }

        switch (action)
        {
            case InputAction.UiUp:
                return MoveListSelection(-1);
            case InputAction.UiDown:
                return MoveListSelection(1);
            case InputAction.UiPageUp:
                return MoveListSelection(-GetPageStep());
            case InputAction.UiPageDown:
                return MoveListSelection(GetPageStep());
            case InputAction.UiLeft:
                return SetFocus(false);
            case InputAction.UiRight:
                return SetFocus(true);
            case InputAction.UiTabPrev:
            case InputAction.UiTabNext:
                return SetFocus(!_focusEntries);
            case InputAction.UiConfirm:
                return ActivateListSelection();
            case InputAction.UiBack:
            case InputAction.GuideBackToList:
                return false;
            default:
                return false;
        }
    }

    /// <summary>Режим статьи (true) или списка (false) — для контекстных подсказок хоста.</summary>
    public bool IsArticleMode => _mode == GuideMode.Article;

    /// <summary>Индекс выбранного раздела (0 — первый раздел каталога).</summary>
    public int SelectedSectionIndex => _selectedSection;

    /// <summary>Индекс выбранной статьи в текущем разделе.</summary>
    public int SelectedEntryIndex => _selectedEntry;

    /// <summary>Фокус в колонке статей (true) или разделов (false).</summary>
    public bool IsEntryColumnFocused => _focusEntries;

    /// <summary>Текущее смещение прокрутки статьи в визуальных строках (0 — начало).</summary>
    public int ArticleScrollOffset => _scroll.Offset;

    /// <inheritdoc />
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), BackdropColor);

        GuideLayout layout = Layout;
        Rect2 panel = ToRect(layout.Panel);
        if (panel.Size.X < 1f || panel.Size.Y < 1f)
        {
            return;
        }

        DrawRect(panel, PanelBackground);
        DrawRect(panel, PsxMenuTheme.Green, false, layout.BorderWidth);
        float inner = layout.InnerBorderInset;
        DrawRect(
            new Rect2(
                panel.Position.X + inner,
                panel.Position.Y + inner,
                panel.Size.X - (inner * 2f),
                panel.Size.Y - (inner * 2f)),
            InnerBorderColor,
            false,
            Mathf.Max(1f, layout.Scale));

        EnsureMeasure();
        DrawChrome(layout);

        Font? font = _font;
        if (font is null)
        {
            return;
        }

        if (_mode == GuideMode.Article && _currentEntry is not null)
        {
            DrawArticle(font, layout);
        }
        else
        {
            DrawList(font, layout);
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { } value)
            {
                switch (value.Kind)
                {
                    case PointerGestureKind.Tap:
                        HandlePointerTap(new Vector2(value.X, value.Y));
                        break;
                    case PointerGestureKind.LongPress:
                        HandlePointerBack();
                        break;
                    case PointerGestureKind.DragBegin:
                        _promptHover = false;
                        if (_mode == GuideMode.Article && _currentEntry is not null)
                        {
                            _dragScroll.Begin();
                        }

                        break;
                    case PointerGestureKind.Drag:
                        if (_dragScroll.IsDragging)
                        {
                            int lines = _dragScroll.Accumulate(-value.DeltaY, Layout.ArticleBodyLineHeight);
                            if (lines != 0)
                            {
                                ScrollArticle(lines);
                            }
                        }

                        break;
                    case PointerGestureKind.DragEnd:
                        _dragScroll.End();
                        break;
                }
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            if (_mode == GuideMode.Article)
            {
                UpdatePromptHover(motion.Position);
            }
            else
            {
                HandleListHover(motion.Position);
            }

            return;
        }

        if (@event is not InputEventMouseButton { Pressed: true } mouse)
        {
            return;
        }

        switch (mouse.ButtonIndex)
        {
            case MouseButton.WheelUp:
                GetViewport().SetInputAsHandled();
                HandlePointerWheel(-1);
                break;
            case MouseButton.WheelDown:
                GetViewport().SetInputAsHandled();
                HandlePointerWheel(1);
                break;
            case MouseButton.Left:
                GetViewport().SetInputAsHandled();
                HandlePointerTap(mouse.Position);
                break;
            case MouseButton.Right:
                GetViewport().SetInputAsHandled();
                HandlePointerBack();
                break;
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void HandlePointerWheel(int direction)
    {
        if (_mode == GuideMode.Article)
        {
            ScrollArticle(direction * WheelScrollLines);
        }
        else
        {
            MoveListSelection(direction);
        }
    }

    private void HandlePointerTap(Vector2 position)
    {
        if (_mode == GuideMode.Article)
        {
            if (_currentEntry is { Kind: GuideEntryKind.Teaser } && !_teaserLoading
                && !_promptRect.Equals(default(Rect2)) && _promptRect.Grow(PromptHoverGrow()).HasPoint(position))
            {
                TryPreorder();
            }

            return;
        }

        if (TryHitSection(position, out int section))
        {
            FocusSection(section);
            return;
        }

        if (TryHitEntry(position, out int entry))
        {
            FocusEntry(entry);
            GuideEntry? selected = GetSelectedEntry();
            if (selected is not null)
            {
                OpenEntry(selected);
            }
        }
    }

    private void HandlePointerBack()
    {
        if (_mode == GuideMode.Article)
        {
            BackToList();
            return;
        }

        RequestHostBack();
    }

    private void RequestHostBack()
    {
        if (_pendingHostBack || _releaseHostBackFrame >= 0)
        {
            return;
        }

        if (Controls.Instance is null)
        {
            Close();
            return;
        }

        // Хост сам управляет закрытием (снимает контекст ввода и возвращает фокус),
        // поэтому просим его нажатием Esc на следующем кадре, а не закрываемся в обход хоста.
        _pendingHostBack = true;
    }

    private void HandleListHover(Vector2 position)
    {
        if (TryHitSection(position, out int section))
        {
            FocusSection(section);
            return;
        }

        if (TryHitEntry(position, out int entry))
        {
            FocusEntry(entry);
        }
    }

    private void FocusSection(int section)
    {
        int count = GetSections().Count;
        if (count <= 0)
        {
            return;
        }

        int clamped = Math.Clamp(section, 0, count - 1);
        if (!_focusEntries && _selectedSection == clamped)
        {
            return;
        }

        _focusEntries = false;
        _selectedSection = clamped;
        _selectedEntry = 0;
        _entryScroll = 0;
        EnsureSectionVisible();
        QueueRedraw();
    }

    private void FocusEntry(int entry)
    {
        int count = GetEntryCount(GetSection(_selectedSection));
        if (count <= 0)
        {
            return;
        }

        int clamped = Math.Clamp(entry, 0, count - 1);
        if (_focusEntries && _selectedEntry == clamped)
        {
            return;
        }

        _focusEntries = true;
        _selectedEntry = clamped;
        EnsureEntryVisible();
        QueueRedraw();
    }

    private void UpdatePromptHover(Vector2 position)
    {
        bool hover = _currentEntry is { Kind: GuideEntryKind.Teaser } && !_teaserLoading
            && !_promptRect.Equals(default(Rect2)) && _promptRect.Grow(PromptHoverGrow()).HasPoint(position);
        if (hover != _promptHover)
        {
            _promptHover = hover;
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        if (_mode == GuideMode.Article)
        {
            // В статье кликабельна только кнопка предзаказа у тизера; текст и прокрутка — нет.
            return _currentEntry is { Kind: GuideEntryKind.Teaser } && !_teaserLoading
                && !_promptRect.Equals(default(Rect2)) && _promptRect.Grow(PromptHoverGrow()).HasPoint(localPosition);
        }

        return TryHitSection(localPosition, out _) || TryHitEntry(localPosition, out _);
    }

    private bool TryHitSection(Vector2 position, out int index)
    {
        index = -1;
        int count = GetSections().Count;
        if (count <= 0)
        {
            return false;
        }

        GuideLayout layout = Layout;
        HudRect column = layout.List.SectionsColumn;
        int visible = layout.List.SectionVisibleRows;
        if (visible <= 0)
        {
            return false;
        }

        int scroll = GuideListWindow.EnsureVisible(_selectedSection, count, visible, _sectionScroll);
        float insetY = ListRowInsetYBase * layout.Scale;
        for (int row = 0; row < visible; row++)
        {
            int candidate = scroll + row;
            if (candidate >= count)
            {
                break;
            }

            var rect = new Rect2(
                column.X,
                column.Y + (row * layout.List.SectionRowHeight),
                column.Width,
                Mathf.Max(1f, layout.List.SectionRowHeight - insetY));
            if (rect.HasPoint(position))
            {
                index = candidate;
                return true;
            }
        }

        return false;
    }

    private bool TryHitEntry(Vector2 position, out int index)
    {
        index = -1;
        GuideEntry[] entries = GetEntries(GetSection(_selectedSection));
        int count = entries.Length;
        if (count <= 0)
        {
            return false;
        }

        GuideLayout layout = Layout;
        HudRect column = layout.List.EntriesColumn;
        int visible = layout.List.EntryVisibleRows;
        if (visible <= 0)
        {
            return false;
        }

        int scroll = GuideListWindow.EnsureVisible(_selectedEntry, count, visible, _entryScroll);
        float insetY = ListRowInsetYBase * layout.Scale;
        for (int row = 0; row < visible; row++)
        {
            int candidate = scroll + row;
            if (candidate >= count)
            {
                break;
            }

            var rect = new Rect2(
                column.X,
                column.Y + (row * layout.List.EntryRowHeight),
                column.Width,
                Mathf.Max(1f, layout.List.EntryRowHeight - insetY));
            if (rect.HasPoint(position))
            {
                index = candidate;
                return true;
            }
        }

        return false;
    }

    // ---------------------------------------------------------------------
    // Обработка клавиш
    // ---------------------------------------------------------------------

    private bool HandleListKey(Key key)
    {
        switch (key)
        {
            case Key.Up:
            case Key.W:
                return MoveListSelection(-1);
            case Key.Down:
            case Key.S:
                return MoveListSelection(1);
            case Key.Pageup:
                return MoveListSelection(-GetPageStep());
            case Key.Pagedown:
                return MoveListSelection(GetPageStep());
            case Key.Left:
                return SetFocus(false);
            case Key.Right:
                return SetFocus(true);
            case Key.Tab:
                return SetFocus(!_focusEntries);
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                return ActivateListSelection();
            default:
                return false;
        }
    }

    private bool HandleArticleKey(Key key)
    {
        switch (key)
        {
            case Key.Left:
            case Key.Backspace:
                BackToList();
                return true;
            case Key.Up:
            case Key.W:
                ScrollArticle(-1);
                return true;
            case Key.Pageup:
                ScrollArticle(-GetPageStep());
                return true;
            case Key.Down:
            case Key.S:
            case Key.Right:
                ScrollArticle(1);
                return true;
            case Key.Pagedown:
                ScrollArticle(GetPageStep());
                return true;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                TryPreorder();
                return true;
            default:
                return false;
        }
    }

    private bool MoveListSelection(int delta)
    {
        if (!_focusEntries)
        {
            int sectionCount = GetSections().Count;
            if (sectionCount == 0)
            {
                return true;
            }

            int nextSection = Math.Clamp(_selectedSection + delta, 0, sectionCount - 1);
            if (nextSection != _selectedSection)
            {
                _selectedSection = nextSection;
                // При смене раздела выбор статьи всегда начинается с первой.
                _selectedEntry = 0;
                _entryScroll = 0;
            }

            EnsureSectionVisible();
            QueueRedraw();
            return true;
        }

        int entryCount = GetEntryCount(GetSection(_selectedSection));
        if (entryCount == 0)
        {
            _selectedEntry = 0;
            return true;
        }

        int current = Math.Clamp(_selectedEntry, 0, entryCount - 1);
        _selectedEntry = Math.Clamp(current + delta, 0, entryCount - 1);
        EnsureEntryVisible();
        QueueRedraw();
        return true;
    }

    private bool SetFocus(bool toEntries)
    {
        _focusEntries = toEntries;
        ClampSelection();
        if (toEntries)
        {
            EnsureEntryVisible();
        }
        else
        {
            EnsureSectionVisible();
        }

        QueueRedraw();
        return true;
    }

    private bool ActivateListSelection()
    {
        if (!_focusEntries)
        {
            _focusEntries = true;
            ClampSelection();
            EnsureEntryVisible();
            QueueRedraw();
            return true;
        }

        GuideEntry? entry = GetSelectedEntry();
        if (entry is not null)
        {
            OpenEntry(entry);
        }

        return true;
    }

    private void OpenEntry(GuideEntry entry)
    {
        _currentEntry = entry;
        _mode = GuideMode.Article;
        ResetArticleState();
        _dragScroll.Reset();
        _teaserLoading = entry.Kind == GuideEntryKind.Teaser;
        QueueRedraw();
    }

    private void BackToList()
    {
        _mode = GuideMode.List;
        _currentEntry = null;
        ResetArticleState();
        _dragScroll.Reset();
        EnsureSectionVisible();
        EnsureEntryVisible();
        QueueRedraw();
    }

    private void ScrollArticle(int delta)
    {
        GuideLayout layout = Layout;
        EnsureBodyLines(layout);
        GuideArticleLayout article = GetArticleLayout(layout);
        GuideScrollState state = CreateScrollState(article);
        _scroll = state.ScrollBy(delta);
        QueueRedraw();
    }

    private void TryPreorder()
    {
        if (_currentEntry is not { Kind: GuideEntryKind.Teaser } || _teaserLoading)
        {
            return;
        }

        _preorders++;
        _preorderMessage = PreorderAcceptedText;
        QueueRedraw();
    }

    private void ResetArticleState()
    {
        _scroll = GuideScrollState.Empty;
        _preorderMessage = string.Empty;
        _teaserElapsed = 0f;
        _teaserLoading = false;
        _promptRect = default;
        _promptHover = false;
        _bodyLines = Array.Empty<string>();
        _bodyCacheId = null;
    }

    private void ResetForCatalogChange()
    {
        _mode = GuideMode.List;
        _currentEntry = null;
        _focusEntries = true;
        _selectedSection = 0;
        _selectedEntry = 0;
        _sectionScroll = 0;
        _entryScroll = 0;
        ResetArticleState();
        QueueRedraw();
    }

    // ---------------------------------------------------------------------
    // Состояние и навигация
    // ---------------------------------------------------------------------

    private IReadOnlyList<GuideSection> GetSections() => _catalog.Sections ?? Array.Empty<GuideSection>();

    private GuideSection? GetSection(int index)
    {
        IReadOnlyList<GuideSection> sections = GetSections();
        return index >= 0 && index < sections.Count ? sections[index] : null;
    }

    private static GuideEntry[] GetEntries(GuideSection? section)
        => section?.Entries ?? Array.Empty<GuideEntry>();

    private int GetEntryCount(GuideSection? section) => GetEntries(section).Length;

    private GuideEntry? GetSelectedEntry()
    {
        GuideEntry[] entries = GetEntries(GetSection(_selectedSection));
        return _selectedEntry >= 0 && _selectedEntry < entries.Length ? entries[_selectedEntry] : null;
    }

    private void ClampSelection()
    {
        int sectionCount = GetSections().Count;
        if (sectionCount == 0)
        {
            _selectedSection = 0;
            _selectedEntry = 0;
            return;
        }

        _selectedSection = Math.Clamp(_selectedSection, 0, sectionCount - 1);
        int entryCount = GetEntryCount(GetSection(_selectedSection));
        _selectedEntry = entryCount == 0 ? 0 : Math.Clamp(_selectedEntry, 0, entryCount - 1);
    }

    /// <summary>Шаг страницы: одна страница минус строка контекста, но не меньше одной строки.</summary>
    private int GetPageStep()
    {
        GuideLayout layout = Layout;
        int visible = _mode == GuideMode.Article
            ? GetArticleLayout(layout).VisibleBodyLines
            : (_focusEntries ? layout.List.EntryVisibleRows : layout.List.SectionVisibleRows);
        return Math.Max(1, visible - 1);
    }

    private void EnsureSectionVisible()
    {
        GuideLayout layout = Layout;
        int count = GetSections().Count;
        _sectionScroll = GuideListWindow.EnsureVisible(
            _selectedSection,
            count,
            layout.List.SectionVisibleRows,
            _sectionScroll);
    }

    private void EnsureEntryVisible()
    {
        GuideLayout layout = Layout;
        int count = GetEntryCount(GetSection(_selectedSection));
        _entryScroll = GuideListWindow.EnsureVisible(
            _selectedEntry,
            count,
            layout.List.EntryVisibleRows,
            _entryScroll);
    }

    /// <summary>Состояние прокрутки статьи с учётом текущей вёрстки и числа визуальных строк.</summary>
    private GuideScrollState CreateScrollState(GuideArticleLayout article)
    {
        int total = GetBodyLineCount();
        int visible = article.VisibleBodyLines;
        return GuideScrollState.Create(total, visible).WithOffset(_scroll.Offset);
    }

    private int GetBodyLineCount()
    {
        if (_mode != GuideMode.Article || _currentEntry is null)
        {
            return 0;
        }

        // Пока идёт шуточная загрузка, тело тизера скрыто — прокручивать нечего.
        if (_currentEntry.Kind == GuideEntryKind.Teaser && _teaserLoading)
        {
            return 0;
        }

        return _bodyLines.Count;
    }

    private float GetTeaserProgress()
    {
        if (!_teaserLoading || TeaserLoadSeconds <= 0f)
        {
            return TeaserMaxProgress;
        }

        float t = Mathf.Clamp(_teaserElapsed / TeaserLoadSeconds, 0f, 1f);
        return t * TeaserMaxProgress;
    }

    // ---------------------------------------------------------------------
    // Шрифт, перенос и сетка статьи
    // ---------------------------------------------------------------------

    private void EnsureMeasure()
    {
        Font? font = ThemeDB.FallbackFont;
        if (_measure is not null && ReferenceEquals(font, _font))
        {
            return;
        }

        _font = font;
        _measure = font is null
            ? static (text, size) => text.Length * size * FallbackCharWidthRatio
            : (text, size) => font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X;
    }

    private GuideTextMeasure Measure
        => _measure ?? throw new InvalidOperationException("Шрифт ещё не инициализирован.");

    private void EnsureBodyLines(GuideLayout layout)
    {
        GuideEntry? entry = _currentEntry;
        if (entry?.Body is null)
        {
            _bodyLines = Array.Empty<string>();
            _bodyCacheId = null;
            return;
        }

        if (_bodyCacheId == entry.Id
            && Mathf.IsEqualApprox(_bodyCacheWidth, layout.ArticleWidth)
            && _bodyCacheFont == layout.Fonts.Body)
        {
            return;
        }

        EnsureMeasure();
        _bodyLines = GuideTextLayout.BuildBody(entry.Body, layout.Fonts.Body, layout.ArticleWidth, Measure);
        _bodyCacheId = entry.Id;
        _bodyCacheWidth = layout.ArticleWidth;
        _bodyCacheFont = layout.Fonts.Body;
    }

    private IReadOnlyList<string> GetTitleLines(GuideEntry entry, GuideLayout layout)
    {
        EnsureMeasure();
        string prefix = GetTitlePrefix(entry);
        int size = layout.Fonts.Title;
        float width = layout.ArticleWidth;
        float prefixWidth = prefix.Length > 0 ? GuideTextLayout.Measure(prefix, size, Measure) : 0f;
        IReadOnlyList<string> lines = GuideTextLayout.WrapWithFirstLineWidth(
            entry.Title ?? string.Empty,
            size,
            Mathf.Max(1f, width - prefixWidth),
            width,
            Measure);
        return GuideTextLayout.ClampLines(lines, GuideLayout.MaxTitleLines, size, width, Measure);
    }

    private GuideArticleLayout GetArticleLayout(GuideLayout layout)
    {
        GuideEntry? entry = _currentEntry;
        if (entry is null)
        {
            return layout.Article(1, false, false, false);
        }

        bool teaser = entry.Kind == GuideEntryKind.Teaser;
        int titleLines = GetTitleLines(entry, layout).Count;
        return layout.Article(titleLines, teaser, !string.IsNullOrWhiteSpace(entry.DlcNote), teaser);
    }

    // ---------------------------------------------------------------------
    // Отрисовка: каркас панели
    // ---------------------------------------------------------------------

    private void DrawChrome(GuideLayout layout)
    {
        Font? font = _font;
        if (font is null)
        {
            return;
        }

        float left = layout.InnerLeft;
        float right = layout.InnerRight;
        float width = Mathf.Max(1f, right - left);

        DrawLine(new Vector2(left, layout.HeaderLineY), new Vector2(right, layout.HeaderLineY), HeaderLineColor, 1f);
        DrawLine(new Vector2(left, layout.FooterLineY), new Vector2(right, layout.FooterLineY), FooterLineColor, 1f);

        DrawString(
            font,
            new Vector2(left, layout.TitleBaseline),
            Fit(HeaderTitle, layout.Fonts.HeaderTitle, width),
            HorizontalAlignment.Left,
            -1f,
            layout.Fonts.HeaderTitle,
            PsxMenuTheme.Green);
        DrawString(
            font,
            new Vector2(left, layout.SubtitleBaseline),
            Fit(HeaderSubtitle, layout.Fonts.HeaderSubtitle, width),
            HorizontalAlignment.Right,
            width,
            layout.Fonts.HeaderSubtitle,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left, layout.DisclaimerBaseline),
            Fit(DisclaimerText, layout.Fonts.Disclaimer, width),
            HorizontalAlignment.Left,
            -1f,
            layout.Fonts.Disclaimer,
            PsxMenuTheme.TextDisabled);
        DrawString(
            font,
            new Vector2(left, layout.HintsBaseline),
            Fit(GetHintText(), layout.Fonts.Hint, width),
            HorizontalAlignment.Left,
            -1f,
            layout.Fonts.Hint,
            PsxMenuTheme.TextDim);
    }

    private string GetHintText()
    {
        if (_mode != GuideMode.Article || _currentEntry is null)
        {
            return Controls.GuideListHint();
        }

        return Controls.GuideArticleHint(_currentEntry.Kind == GuideEntryKind.Teaser);
    }

    // ---------------------------------------------------------------------
    // Отрисовка: режим списка
    // ---------------------------------------------------------------------

    private void DrawList(Font font, GuideLayout layout)
    {
        GuideListLayout list = layout.List;
        float rowInsetX = ListTextInsetXBase * layout.Scale;
        float rowInsetY = ListRowInsetYBase * layout.Scale;
        float rowBaseline = ListBaselineOffsetBase * layout.Scale;
        float textInset = rowInsetX * 2f;

        DrawLine(
            new Vector2(list.DividerX, list.DividerTop),
            new Vector2(list.DividerX, list.DividerBottom),
            ColumnDividerColor,
            1f);

        IReadOnlyList<GuideSection> sections = GetSections();
        int sectionCount = sections.Count;
        if (sectionCount == 0)
        {
            DrawString(
                font,
                new Vector2(list.EntriesColumn.X, list.EntriesColumn.Y + 14f * layout.Scale),
                Fit(EmptyCatalogText, layout.Fonts.List, list.EntriesColumn.Width),
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.List,
                PsxMenuTheme.TextDim);
            return;
        }

        int sectionVisible = list.SectionVisibleRows;
        // Локальная копия прокрутки: отрисовка не меняет состояние панели.
        int sectionScroll = GuideListWindow.EnsureVisible(
            _selectedSection,
            sectionCount,
            sectionVisible,
            _sectionScroll);

        float sectionTextWidth = Mathf.Max(1f, list.SectionsColumn.Width - textInset);
        for (int row = 0; row < sectionVisible; row++)
        {
            int index = sectionScroll + row;
            if (index >= sectionCount)
            {
                break;
            }

            GuideSection? section = sections[index];
            bool selected = index == _selectedSection;
            float rowTop = list.SectionsColumn.Y + (row * list.SectionRowHeight);
            var rowRect = new Rect2(
                list.SectionsColumn.X,
                rowTop,
                list.SectionsColumn.Width,
                Mathf.Max(1f, list.SectionRowHeight - rowInsetY));
            Color textColor = DrawRowBackground(rowRect, selected, !_focusEntries);
            string title = Fit(section?.Title ?? FallbackTitle, layout.Fonts.List, sectionTextWidth);
            DrawString(
                font,
                new Vector2(rowRect.Position.X + rowInsetX, rowTop + rowBaseline),
                title,
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.List,
                textColor);
        }

        string sectionIndicator = FormatListScrollHint(sectionScroll, sectionCount, sectionVisible);
        if (sectionIndicator.Length > 0)
        {
            DrawString(
                font,
                new Vector2(list.SectionsColumn.X, list.SectionHintBaseline),
                Fit(sectionIndicator, layout.Fonts.ScrollHint, list.SectionsColumn.Width),
                HorizontalAlignment.Right,
                list.SectionsColumn.Width,
                layout.Fonts.ScrollHint,
                PsxMenuTheme.TextDim);
        }

        GuideSection? currentSection = GetSection(_selectedSection);
        GuideEntry[] entries = GetEntries(currentSection);
        int entryCount = entries.Length;

        string caption = Fit(
            $"Раздел «{currentSection?.Title ?? FallbackTitle}» · статей: {entryCount}",
            layout.Fonts.ListCaption,
            list.EntriesColumn.Width);
        DrawString(
            font,
            new Vector2(list.EntriesColumn.X, list.CaptionBaseline),
            caption,
            HorizontalAlignment.Left,
            -1f,
            layout.Fonts.ListCaption,
            PsxMenuTheme.TextDim);

        if (entryCount == 0)
        {
            DrawString(
                font,
                new Vector2(list.EntriesColumn.X, list.EntriesColumn.Y + 12f * layout.Scale),
                Fit(EmptySectionText, layout.Fonts.List, list.EntriesColumn.Width),
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.List,
                PsxMenuTheme.TextDim);
            return;
        }

        int entryVisible = list.EntryVisibleRows;
        int entryScroll = GuideListWindow.EnsureVisible(_selectedEntry, entryCount, entryVisible, _entryScroll);

        float entryTextWidth = Mathf.Max(1f, list.EntriesColumn.Width - textInset);
        for (int row = 0; row < entryVisible; row++)
        {
            int index = entryScroll + row;
            if (index >= entryCount)
            {
                break;
            }

            GuideEntry? entry = entries[index];
            bool selected = index == _selectedEntry;
            float rowTop = list.EntriesColumn.Y + (row * list.EntryRowHeight);
            var rowRect = new Rect2(
                list.EntriesColumn.X,
                rowTop,
                list.EntriesColumn.Width,
                Mathf.Max(1f, list.EntryRowHeight - rowInsetY));
            Color titleColor = DrawRowBackground(rowRect, selected, _focusEntries);
            (string prefix, Color prefixColor) = GetEntryPrefix(entry, selected && _focusEntries);

            float baseline = rowTop + rowBaseline;
            float textX = rowRect.Position.X + rowInsetX;
            float prefixWidth = prefix.Length > 0 ? MeasureText(prefix, layout.Fonts.List) : 0f;
            if (prefix.Length > 0)
            {
                DrawString(
                    font,
                    new Vector2(textX, baseline),
                    prefix,
                    HorizontalAlignment.Left,
                    -1f,
                    layout.Fonts.List,
                    prefixColor);
            }

            float titleWidth = Mathf.Max(1f, entryTextWidth - prefixWidth);
            string title = Fit(entry?.Title ?? FallbackTitle, layout.Fonts.List, titleWidth);
            DrawString(
                font,
                new Vector2(textX + prefixWidth, baseline),
                title,
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.List,
                titleColor);
        }

        string entriesIndicator = FormatListScrollHint(entryScroll, entryCount, entryVisible);
        if (entriesIndicator.Length > 0)
        {
            DrawString(
                font,
                new Vector2(list.EntriesColumn.X, list.EntryHintBaseline),
                Fit(entriesIndicator, layout.Fonts.ScrollHint, list.EntriesColumn.Width),
                HorizontalAlignment.Right,
                list.EntriesColumn.Width,
                layout.Fonts.ScrollHint,
                PsxMenuTheme.TextDim);
        }
    }

    /// <summary>Рисует подложку строки списка и возвращает цвет текста для этой строки.</summary>
    private Color DrawRowBackground(Rect2 rect, bool selected, bool columnFocused)
    {
        if (!selected)
        {
            return columnFocused ? PsxMenuTheme.TextMain : PsxMenuTheme.TextDim;
        }

        if (columnFocused)
        {
            DrawRect(rect, PsxMenuTheme.Green);
            return PsxMenuTheme.PanelBg;
        }

        DrawRect(rect, SelectionTint);
        return PsxMenuTheme.Green;
    }

    private static (string Text, Color Tint) GetEntryPrefix(GuideEntry? entry, bool darkHighlight)
    {
        if (entry is null)
        {
            return (string.Empty, PsxMenuTheme.TextMain);
        }

        string prefix = GetTitlePrefix(entry);
        switch (entry.Kind)
        {
            case GuideEntryKind.Teaser:
                return (prefix, darkHighlight ? DarkAmberText : Amber);
            case GuideEntryKind.Redacted:
                return (prefix, darkHighlight ? DarkRedText : RedactedTitleColor);
            default:
                return (string.Empty, PsxMenuTheme.TextMain);
        }
    }

    private static string FormatListScrollHint(int scroll, int total, int visible)
    {
        bool hasAbove = scroll > 0;
        bool hasBelow = scroll + visible < total;
        if (hasAbove && hasBelow)
        {
            return "▲▼ прокрутка";
        }

        if (hasBelow)
        {
            return "▼ ещё";
        }

        return hasAbove ? "▲ вверх" : string.Empty;
    }

    // ---------------------------------------------------------------------
    // Отрисовка: статья
    // ---------------------------------------------------------------------

    private void DrawArticle(Font font, GuideLayout layout)
    {
        GuideEntry? entry = _currentEntry;
        if (entry is null)
        {
            return;
        }

        EnsureBodyLines(layout);
        GuideArticleLayout article = GetArticleLayout(layout);

        string prefix = GetTitlePrefix(entry);
        Color prefixColor;
        Color titleColor;
        switch (entry.Kind)
        {
            case GuideEntryKind.Teaser:
                prefixColor = Amber;
                titleColor = PsxMenuTheme.Cyan;
                break;
            case GuideEntryKind.Redacted:
                prefixColor = RedactedTitleColor;
                titleColor = RedactedTitleColor;
                break;
            default:
                prefixColor = PsxMenuTheme.Cyan;
                titleColor = PsxMenuTheme.Cyan;
                break;
        }

        IReadOnlyList<string> titleLines = GetTitleLines(entry, layout);
        float prefixWidth = prefix.Length > 0 ? MeasureText(prefix, layout.Fonts.Title) : 0f;
        for (int i = 0; i < titleLines.Count; i++)
        {
            float baseline = article.TitleBaseline + (i * article.TitleLineHeight);
            if (i == 0 && prefix.Length > 0)
            {
                DrawString(
                    font,
                    new Vector2(article.Left, baseline),
                    prefix,
                    HorizontalAlignment.Left,
                    -1f,
                    layout.Fonts.Title,
                    prefixColor);
                DrawString(
                    font,
                    new Vector2(article.Left + prefixWidth, baseline),
                    titleLines[i],
                    HorizontalAlignment.Left,
                    -1f,
                    layout.Fonts.Title,
                    titleColor);
            }
            else
            {
                DrawString(
                    font,
                    new Vector2(article.Left, baseline),
                    titleLines[i],
                    HorizontalAlignment.Left,
                    -1f,
                    layout.Fonts.Title,
                    titleColor);
            }
        }

        DrawLine(
            new Vector2(article.Left, article.SeparatorY),
            new Vector2(article.Left + article.Width, article.SeparatorY),
            TitleSeparatorColor,
            1f);

        bool isTeaser = entry.Kind == GuideEntryKind.Teaser;
        if (isTeaser && _teaserLoading)
        {
            DrawTeaserLoading(font, layout, article);
            return;
        }

        GuideScrollState scroll = CreateScrollState(article);
        // Держим публичное состояние в синхроне с фактической сеткой (после ресайза окна).
        _scroll = scroll;
        DrawBody(font, layout, entry, article, scroll);
        if (isTeaser)
        {
            DrawTeaserTray(font, layout, entry, article);
        }
        else
        {
            DrawPlainTray(font, layout, entry, article, scroll);
        }
    }

    private void DrawBody(
        Font font,
        GuideLayout layout,
        GuideEntry entry,
        GuideArticleLayout article,
        GuideScrollState scroll)
    {
        int total = _bodyLines.Count;
        Color color = entry.Kind == GuideEntryKind.Redacted ? RedactedTextColor : PsxMenuTheme.TextMain;

        for (int row = 0; row < article.VisibleBodyLines; row++)
        {
            int lineIndex = scroll.Offset + row;
            if (lineIndex >= total)
            {
                break;
            }

            float baseline = article.BodyTop + article.BodyBaselineOffset + (row * article.BodyLineHeight);
            string line = Fit(_bodyLines[lineIndex], layout.Fonts.Body, article.Width);
            DrawString(
                font,
                new Vector2(article.Left, baseline),
                line,
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.Body,
                color);
        }

        DrawScrollGutter(layout, article, scroll);
    }

    /// <summary>Индикатор прокрутки справа от текста: дорожка и ползунок.</summary>
    private void DrawScrollGutter(GuideLayout layout, GuideArticleLayout article, GuideScrollState scroll)
    {
        HudRect track = article.ScrollGutter;
        if (track.Width < 1f || track.Height < 1f || scroll.MaxOffset <= 0)
        {
            return;
        }

        DrawRect(new Rect2(track.X, track.Y, track.Width, track.Height), ScrollTrackColor);
        HudRect? thumb = GuideScrollBar.Thumb(track, scroll, 10f * layout.Scale);
        if (thumb is { } box)
        {
            DrawRect(new Rect2(box.X, box.Y, box.Width, box.Height), ScrollThumbColor);
        }
    }

    private void DrawPlainTray(
        Font font,
        GuideLayout layout,
        GuideEntry entry,
        GuideArticleLayout article,
        GuideScrollState scroll)
    {
        float baseline = article.Tray.FooterBaseline;
        string indicator = FormatArticleScrollHint(scroll.LinesAbove, scroll.LinesBelow);
        float indicatorWidth = indicator.Length > 0
            ? GuideTextLayout.Measure(indicator, layout.Fonts.ScrollHint, Measure)
            : 0f;

        if (indicator.Length > 0)
        {
            DrawString(
                font,
                new Vector2(article.Left, baseline),
                Fit(indicator, layout.Fonts.ScrollHint, article.Width),
                HorizontalAlignment.Right,
                article.Width,
                layout.Fonts.ScrollHint,
                scroll.HasBelow ? PsxMenuTheme.Cyan : PsxMenuTheme.TextDim);
        }

        string? footer = entry.Footer;
        if (!string.IsNullOrWhiteSpace(footer))
        {
            float reserved = indicatorWidth > 0f ? indicatorWidth + (layout.Scale * 12f) : 0f;
            float footerWidth = Mathf.Max(1f, article.Width - reserved);
            DrawString(
                font,
                new Vector2(article.Left, baseline),
                Fit(FooterPrefix + footer, layout.Fonts.Meta, footerWidth),
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.Meta,
                PsxMenuTheme.TextDim);
        }
    }

    private static string FormatArticleScrollHint(int linesAbove, int linesBelow)
    {
        if (linesAbove > 0 && linesBelow > 0)
        {
            return $"▲ {linesAbove} · ▼ ещё {linesBelow}";
        }

        if (linesBelow > 0)
        {
            return $"▼ ещё {linesBelow}";
        }

        return linesAbove > 0 ? $"▲ выше {linesAbove}" : string.Empty;
    }

    /// <summary>Шуточная «загрузка» DLC-тизера: текст с процентами и полоса прогресса.</summary>
    private void DrawTeaserLoading(Font font, GuideLayout layout, GuideArticleLayout article)
    {
        float areaHeight = Mathf.Max(1f, article.BodyBottom - article.BodyTop);
        float centerY = (article.BodyTop + article.BodyBottom) * 0.5f;
        float centerX = article.Left + (article.Width * 0.5f);

        float progress = Mathf.Clamp(GetTeaserProgress(), 0f, 1f);
        int percent = Math.Clamp(Mathf.FloorToInt((progress * 100f) + 0.0001f), 0, TeaserMaxPercent);

        DrawString(
            font,
            new Vector2(article.Left, centerY + (LoadingTextOffsetYBase * layout.Scale)),
            Fit($"ЗАГРУЗКА… {percent}%", layout.Fonts.Loading, article.Width),
            HorizontalAlignment.Center,
            article.Width,
            layout.Fonts.Loading,
            PsxMenuTheme.Green);

        float barWidth = Mathf.Min(
            LoadingBarWidthBase * layout.Scale,
            Mathf.Max(1f, article.Width - (20f * layout.Scale)));
        float barHeight = Mathf.Min(LoadingBarHeightBase * layout.Scale, Mathf.Max(1f, areaHeight * 0.2f));
        float inner = Mathf.Min(LoadingBarInnerInsetBase * layout.Scale, barHeight * 0.25f);
        float barX = centerX - (barWidth * 0.5f);
        float barY = centerY + (LoadingBarOffsetYBase * layout.Scale);
        var barRect = new Rect2(barX, barY, barWidth, barHeight);
        if (barY + barHeight <= article.BodyBottom)
        {
            DrawRect(barRect, LoadingBarTrack);
            DrawRect(barRect, LoadingBarBorder, false, 1f);

            float innerWidth = (barWidth - (inner * 2f)) * progress;
            if (innerWidth > 0f)
            {
                DrawRect(
                    new Rect2(barX + inner, barY + inner, innerWidth, barHeight - (inner * 2f)),
                    PsxMenuTheme.Green);
            }
        }

        float noteY = centerY + (LoadingNoteOffsetYBase * layout.Scale);
        if (noteY + layout.Fonts.FinePrint <= article.BodyBottom)
        {
            DrawString(
                font,
                new Vector2(article.Left, noteY),
                Fit(TeaserServerNote, layout.Fonts.FinePrint, article.Width),
                HorizontalAlignment.Center,
                article.Width,
                layout.Fonts.FinePrint,
                PsxMenuTheme.TextDisabled);
        }
    }

    /// <summary>Нижняя зона завершённого DLC-тизера: обрыв связи, DlcNote, «предзаказ» и счётчик.</summary>
    private void DrawTeaserTray(Font font, GuideLayout layout, GuideEntry entry, GuideArticleLayout article)
    {
        GuideTrayLayout tray = article.Tray;

        if (tray.ShowStatus)
        {
            DrawString(
                font,
                new Vector2(article.Left, tray.StatusBaseline),
                Fit(TeaserInterruptedText, layout.Fonts.Meta, article.Width),
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.Meta,
                WarningOrange);
        }

        string? dlcNote = entry.DlcNote;
        if (tray.NoteLines > 0 && !string.IsNullOrWhiteSpace(dlcNote))
        {
            IReadOnlyList<string> noteLines = GuideTextLayout.Wrap(dlcNote, layout.Fonts.Meta, article.Width, Measure);
            int shownLines = Math.Min(noteLines.Count, tray.NoteLines);
            for (int i = 0; i < shownLines; i++)
            {
                string line = noteLines[i];
                if (i == shownLines - 1 && noteLines.Count > shownLines)
                {
                    line += "…";
                }

                float baseline = tray.NoteBaseline + (i * tray.NoteLineHeight);
                DrawString(
                    font,
                    new Vector2(article.Left, baseline),
                    Fit(line, layout.Fonts.Meta, article.Width),
                    HorizontalAlignment.Left,
                    -1f,
                    layout.Fonts.Meta,
                    Amber);
            }
        }

        _promptRect = default;
        if (tray.ShowPrompt)
        {
            float promptWidth = Mathf.Min(
                MeasureText(TeaserPromptText, layout.Fonts.Prompt) + (PromptPaddingXBase * 2f * layout.Scale),
                article.Width);
            var promptRect = new Rect2(article.Left, tray.PromptTop, promptWidth, tray.PromptHeight);
            _promptRect = promptRect;
            DrawRect(promptRect, _promptHover ? AmberTint.Lerp(Amber, 0.22f) : AmberTint);
            DrawRect(promptRect, _promptHover ? PsxMenuTheme.Green : Amber, false, _promptHover ? 2f : 1f);
            DrawString(
                font,
                new Vector2(promptRect.Position.X, tray.PromptTop + (PromptTextBaselineBase * layout.Scale)),
                Fit(TeaserPromptText, layout.Fonts.Prompt, promptWidth - (PromptPaddingXBase * layout.Scale)),
                HorizontalAlignment.Center,
                promptWidth,
                layout.Fonts.Prompt,
                _promptHover ? PsxMenuTheme.Green : Amber);

            // Оговорка рисуется справа от кнопки только если реально влезает: иначе не рисуется.
            float freeWidth = article.Width - promptWidth - (12f * layout.Scale);
            float finePrintWidth = GuideTextLayout.Measure(TeaserFinePrint, layout.Fonts.FinePrint, Measure);
            if (freeWidth >= finePrintWidth)
            {
                DrawString(
                    font,
                    new Vector2(article.Left, tray.PromptTop + (PromptTextBaselineBase * layout.Scale)),
                    TeaserFinePrint,
                    HorizontalAlignment.Right,
                    article.Width,
                    layout.Fonts.FinePrint,
                    PsxMenuTheme.TextDisabled);
            }
        }

        if (tray.ReserveMessage && _preorderMessage.Length > 0)
        {
            DrawString(
                font,
                new Vector2(article.Left, tray.MessageBaseline),
                Fit(_preorderMessage, layout.Fonts.Meta, article.Width),
                HorizontalAlignment.Left,
                -1f,
                layout.Fonts.Meta,
                PsxMenuTheme.Cyan);
        }

        float counterMaxWidth = article.Width * 0.6f;
        string counterText = Fit(
            $"Предзаказов оформлено: {_preorders}",
            layout.Fonts.Meta,
            counterMaxWidth);
        float counterWidth = MeasureText(counterText, layout.Fonts.Meta);
        DrawString(
            font,
            new Vector2(article.Left, tray.FooterBaseline),
            counterText,
            HorizontalAlignment.Left,
            -1f,
            layout.Fonts.Meta,
            _preorders > 0 ? Amber : PsxMenuTheme.TextDim);

        string? footer = entry.Footer;
        if (!string.IsNullOrWhiteSpace(footer))
        {
            float footerWidth = Mathf.Max(1f, article.Width - counterWidth - (layout.Scale * 12f));
            DrawString(
                font,
                new Vector2(article.Left, tray.FooterBaseline),
                Fit(FooterPrefix + footer, layout.Fonts.Meta, footerWidth),
                HorizontalAlignment.Right,
                article.Width,
                layout.Fonts.Meta,
                PsxMenuTheme.TextDim);
        }
    }

    // ---------------------------------------------------------------------
    // Работа с текстом
    // ---------------------------------------------------------------------

    private static string GetTitlePrefix(GuideEntry entry)
    {
        // Если заголовок уже начинается с «DLC», не дублируем метку [DLC].
        return entry.Kind switch
        {
            GuideEntryKind.Teaser => StartsWithTag(entry.Title, "DLC") ? string.Empty : TeaserPrefix,
            GuideEntryKind.Redacted => StartsWithTag(entry.Title, "[ ИЗЪЯТО ]") ? string.Empty : RedactedPrefix,
            _ => string.Empty,
        };
    }

    private static bool StartsWithTag(string? title, string tag)
        => title is not null && title.TrimStart().StartsWith(tag, System.StringComparison.OrdinalIgnoreCase);

    private float PromptHoverGrow() => PromptHoverGrowBase * Layout.Scale;

    private float MeasureText(string text, int fontSize)
    {
        EnsureMeasure();
        return GuideTextLayout.Measure(text, fontSize, Measure);
    }

    private string Fit(string? text, int fontSize, float maxWidth)
    {
        EnsureMeasure();
        return GuideTextLayout.Fit(text, fontSize, Mathf.Max(0f, maxWidth), Measure);
    }

    private static Rect2 ToRect(HudRect box) => new(box.X, box.Y, box.Width, box.Height);
}