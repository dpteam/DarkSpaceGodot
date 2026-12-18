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
    private const string ListHintText = "↑↓ выбор · ←→ раздел/статья · Enter читать · H/Esc выход";
    private const string ArticleHintText = "↑↓ прокрутка · ← назад · H/Esc выход";
    private const string TeaserHintText = "↑↓ прокрутка · ← назад · Enter — предзаказ · H/Esc выход";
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
    // Размеры шрифтов
    // ---------------------------------------------------------------------

    private const int HeaderTitleFontSize = 18;
    private const int HeaderSubtitleFontSize = 11;
    private const int ListFontSize = 12;
    private const int ListCaptionFontSize = 10;
    private const int ScrollHintFontSize = 10;
    private const int TitleFontSize = 16;
    private const int BodyFontSize = 12;
    private const int MetaFontSize = 11;
    private const int LoadingFontSize = 14;
    private const int PromptFontSize = 12;
    private const int FinePrintFontSize = 10;
    private const int DisclaimerFontSize = 10;
    private const int HintFontSize = 11;

    // ---------------------------------------------------------------------
    // Геометрия (логическое разрешение 640x480)
    // ---------------------------------------------------------------------

    private const float PanelMargin = 14f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float InnerBorderWidth = 1f;
    private const float HeaderPaddingX = 10f;
    private const float HeaderBaselineOffset = 28f;
    private const float HeaderSubtitleBaselineOffset = 26f;
    private const float HeaderLineOffset = 38f;
    private const float ContentTopOffset = 48f;
    private const float FooterLineFromBottom = 40f;
    private const float DisclaimerBaselineFromFooter = 15f;
    private const float HintsBaselineFromFooter = 29f;

    private const float ListColumnInsetLeft = 8f;
    private const float SectionColumnWidth = 170f;
    private const float ColumnDividerOffset = 184f;
    private const float ColumnDividerBottomGap = 6f;
    private const float EntriesColumnOffset = 194f;
    private const float ListInsetRight = 10f;
    private const float ListRowInsetX = 7f;
    private const float ListBaselineOffset = 15f;
    private const float SectionRowHeight = 24f;
    private const float EntryRowHeight = 23f;
    private const float RowRectInsetY = 2f;
    private const float EntryCaptionHeight = 18f;
    private const float ScrollHintHeight = 16f;
    private const float ListBottomGap = 4f;
    private const float ScrollHintBaselineOffset = 12f;

    private const float ArticlePaddingX = 14f;
    private const float TitleBaselineOffset = 16f;
    private const float TitleLineHeight = 21f;
    private const float TitleSeparatorGap = 7f;
    private const float BodyTopGap = 8f;
    private const float BodyBaselineOffset = 12f;
    private const float BodyLineHeight = 16f;
    // Нижняя зона статьи (под телом) отведена под DlcNote, кнопку предзаказа,
    // сообщение о предзаказе, счётчик и подпись статьи.
    private const float BodyReserveHeight = 100f;
    private const float TrayStatusOffsetY = 13f;
    private const float TrayNoteLineHeight = 14f;
    private const float TrayPromptOffsetY = 44f;
    private const float PromptHeight = 20f;
    private const float PromptTextBaselineOffset = 14f;
    private const float PromptPaddingX = 8f;
    private const float TrayMessageOffsetY = 78f;
    private const float TrayFooterOffsetY = 8f;
    private const float FooterTextGap = 12f;
    private const int MaxTeaserNoteLines = 2;

    private const float LoadingBarWidth = 300f;
    private const float LoadingBarHeight = 16f;
    private const float LoadingBarInnerInset = 2f;
    private const float LoadingTextOffsetY = -8f;
    private const float LoadingBarOffsetY = 6f;
    private const float LoadingNoteOffsetY = 36f;

    // ---------------------------------------------------------------------
    // Логика и анимация
    // ---------------------------------------------------------------------

    private const int PageScrollLines = 8;
    private const int WheelScrollLines = 2;
    private const float TeaserLoadSeconds = 1.2f;
    private const float TeaserMaxProgress = 0.97f;
    private const int TeaserMaxPercent = 97;
    private const float FallbackCharWidthRatio = 0.6f;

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
    private int _scroll;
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

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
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
    /// В статье: Up/W, Down/S, Right, PageUp/PageDown прокручивают текст, Left/Backspace возвращают
    /// к списку, Enter/Пробел в DLC-тизере после окончания шуточной загрузки оформляют «предзаказ».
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
                    ScrollArticle(-PageScrollLines);
                    return true;
                case InputAction.UiPageDown:
                    ScrollArticle(PageScrollLines);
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
                return MoveListSelection(-GetFocusedPageSize());
            case InputAction.UiPageDown:
                return MoveListSelection(GetFocusedPageSize());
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

    /// <summary>Текущее смещение прокрутки статьи в строках (0 — начало).</summary>
    public int ArticleScrollOffset => _scroll;

    /// <inheritdoc />
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), BackdropColor);

        Rect2 panel = GetPanelRect();
        if (panel.Size.X < 1f || panel.Size.Y < 1f)
        {
            return;
        }

        DrawRect(panel, PanelBackground);
        DrawRect(panel, PsxMenuTheme.Green, false, BorderWidth);
        DrawRect(
            new Rect2(
                panel.Position.X + InnerBorderInset,
                panel.Position.Y + InnerBorderInset,
                panel.Size.X - (InnerBorderInset * 2f),
                panel.Size.Y - (InnerBorderInset * 2f)),
            InnerBorderColor,
            false,
            InnerBorderWidth);

        float footerLineY = GetFooterLineY(panel);
        DrawChrome(panel, footerLineY);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        if (_mode == GuideMode.Article && _currentEntry is not null)
        {
            DrawArticle(font, panel, footerLineY);
        }
        else
        {
            DrawList(font, panel, footerLineY);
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
                            int lines = _dragScroll.Accumulate(-value.DeltaY, BodyLineHeight);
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
                && !_promptRect.Equals(default(Rect2)) && _promptRect.Grow(6f).HasPoint(position))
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
            && !_promptRect.Equals(default(Rect2)) && _promptRect.Grow(6f).HasPoint(position);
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
                && !_promptRect.Equals(default(Rect2)) && _promptRect.Grow(6f).HasPoint(localPosition);
        }

        return TryHitSection(localPosition, out _) || TryHitEntry(localPosition, out _);
    }

    private bool TryHitSection(Vector2 position, out int index)
    {
        index = -1;
        IReadOnlyList<GuideSection> sections = GetSections();
        int count = sections.Count;
        if (count <= 0)
        {
            return false;
        }

        Rect2 panel = GetPanelRect();
        float contentTop = panel.Position.Y + ContentTopOffset;
        int visible = GetSectionVisibleRows();
        int scroll = _sectionScroll;
        EnsureInWindow(_selectedSection, count, visible, ref scroll);
        float x = panel.Position.X + ListColumnInsetLeft;
        for (int row = 0; row < visible; row++)
        {
            int candidate = scroll + row;
            if (candidate >= count)
            {
                break;
            }

            var rect = new Rect2(x, contentTop + (row * SectionRowHeight), SectionColumnWidth, SectionRowHeight - RowRectInsetY);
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

        Rect2 panel = GetPanelRect();
        float panelRight = panel.Position.X + panel.Size.X;
        float entriesX = panel.Position.X + EntriesColumnOffset;
        float entriesWidth = Mathf.Max(1f, panelRight - ListInsetRight - entriesX);
        float entriesTop = panel.Position.Y + ContentTopOffset + EntryCaptionHeight;
        int visible = GetEntryVisibleRows();
        int scroll = _entryScroll;
        EnsureInWindow(_selectedEntry, count, visible, ref scroll);
        for (int row = 0; row < visible; row++)
        {
            int candidate = scroll + row;
            if (candidate >= count)
            {
                break;
            }

            var rect = new Rect2(entriesX, entriesTop + (row * EntryRowHeight), entriesWidth, EntryRowHeight - RowRectInsetY);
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
                return MoveListSelection(-GetFocusedPageSize());
            case Key.Pagedown:
                return MoveListSelection(GetFocusedPageSize());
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
                ScrollArticle(-PageScrollLines);
                return true;
            case Key.Down:
            case Key.S:
            case Key.Right:
                ScrollArticle(1);
                return true;
            case Key.Pagedown:
                ScrollArticle(PageScrollLines);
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
        _scroll = Math.Clamp(_scroll + delta, 0, GetMaxScroll());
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
        _scroll = 0;
        _preorderMessage = string.Empty;
        _teaserElapsed = 0f;
        _teaserLoading = false;
        _promptRect = default;
        _promptHover = false;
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

    private int GetFocusedPageSize() => _focusEntries ? GetEntryVisibleRows() : GetSectionVisibleRows();

    private void EnsureSectionVisible()
    {
        int count = GetSections().Count;
        int visible = GetSectionVisibleRows();
        int scroll = _sectionScroll;
        EnsureInWindow(_selectedSection, count, visible, ref scroll);
        _sectionScroll = scroll;
    }

    private void EnsureEntryVisible()
    {
        int count = GetEntryCount(GetSection(_selectedSection));
        int visible = GetEntryVisibleRows();
        int scroll = _entryScroll;
        EnsureInWindow(_selectedEntry, count, visible, ref scroll);
        _entryScroll = scroll;
    }

    private static void EnsureInWindow(int selected, int count, int visible, ref int scroll)
    {
        if (count <= 0)
        {
            scroll = 0;
            return;
        }

        int maxScroll = Math.Max(0, count - visible);
        if (selected < scroll)
        {
            scroll = selected;
        }
        else if (selected >= scroll + visible)
        {
            scroll = selected - visible + 1;
        }

        scroll = Math.Clamp(scroll, 0, maxScroll);
    }

    private int GetMaxScroll()
    {
        GuideEntry? entry = _currentEntry;
        if (entry is null || _mode != GuideMode.Article)
        {
            return 0;
        }

        // Пока идёт шуточная загрузка, тело тизера скрыто — прокручивать нечего.
        if (entry.Kind == GuideEntryKind.Teaser && _teaserLoading)
        {
            return 0;
        }

        int total = entry.Body?.Length ?? 0;
        Rect2 panel = GetPanelRect();
        ArticleMetrics metrics = GetArticleMetrics(ThemeDB.FallbackFont, entry, panel, GetFooterLineY(panel));
        return Math.Max(0, total - metrics.VisibleBodyLines);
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
    // Геометрия
    // ---------------------------------------------------------------------

    private Rect2 GetPanelRect()
    {
        float width = Mathf.Max(0f, Size.X - (PanelMargin * 2f));
        float height = Mathf.Max(0f, Size.Y - (PanelMargin * 2f));
        return new Rect2(PanelMargin, PanelMargin, width, height);
    }

    private static float GetFooterLineY(Rect2 panel)
        => panel.Position.Y + panel.Size.Y - FooterLineFromBottom;

    private int GetSectionVisibleRows()
    {
        Rect2 panel = GetPanelRect();
        float rowsTop = panel.Position.Y + ContentTopOffset;
        float rowsBottom = GetFooterLineY(panel) - ListBottomGap - ScrollHintHeight;
        return Math.Max(1, (int)((rowsBottom - rowsTop) / SectionRowHeight));
    }

    private int GetEntryVisibleRows()
    {
        Rect2 panel = GetPanelRect();
        float rowsTop = panel.Position.Y + ContentTopOffset + EntryCaptionHeight;
        float rowsBottom = GetFooterLineY(panel) - ListBottomGap - ScrollHintHeight;
        return Math.Max(1, (int)((rowsBottom - rowsTop) / EntryRowHeight));
    }

    private ArticleMetrics GetArticleMetrics(Font? font, GuideEntry entry, Rect2 panel, float footerLineY)
    {
        float left = panel.Position.X + ArticlePaddingX;
        float width = Mathf.Max(1f, panel.Size.X - (ArticlePaddingX * 2f));
        float contentTop = panel.Position.Y + ContentTopOffset;
        float titleStartBaseline = contentTop + TitleBaselineOffset;

        string prefix = GetTitlePrefix(entry);
        int titleLineCount = WrapTitle(font, entry.Title ?? string.Empty, prefix, width).Count;
        if (titleLineCount < 1)
        {
            titleLineCount = 1;
        }

        float separatorY = titleStartBaseline + ((titleLineCount - 1) * TitleLineHeight) + TitleSeparatorGap;
        float bodyTop = separatorY + BodyTopGap;
        float bodyBottom = footerLineY - BodyReserveHeight;
        int visibleBodyLines = Mathf.Max(1, Mathf.FloorToInt((bodyBottom - bodyTop) / BodyLineHeight));

        return new ArticleMetrics(
            left,
            width,
            titleStartBaseline,
            separatorY,
            bodyTop,
            bodyBottom,
            visibleBodyLines);
    }

    // ---------------------------------------------------------------------
    // Отрисовка: каркас панели
    // ---------------------------------------------------------------------

    private void DrawChrome(Rect2 panel, float footerLineY)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float headerLineY = panel.Position.Y + HeaderLineOffset;

        DrawLine(new Vector2(left, headerLineY), new Vector2(right, headerLineY), HeaderLineColor, 1f);
        DrawLine(new Vector2(left, footerLineY), new Vector2(right, footerLineY), FooterLineColor, 1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawString(
            font,
            new Vector2(left, panel.Position.Y + HeaderBaselineOffset),
            HeaderTitle,
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFontSize,
            PsxMenuTheme.Green);
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + HeaderSubtitleBaselineOffset),
            HeaderSubtitle,
            HorizontalAlignment.Right,
            panel.Size.X - (HeaderPaddingX * 2f),
            HeaderSubtitleFontSize,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left, footerLineY + DisclaimerBaselineFromFooter),
            DisclaimerText,
            HorizontalAlignment.Left,
            -1f,
            DisclaimerFontSize,
            PsxMenuTheme.TextDisabled);
        DrawString(
            font,
            new Vector2(left, footerLineY + HintsBaselineFromFooter),
            GetHintText(),
            HorizontalAlignment.Left,
            -1f,
            HintFontSize,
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

    private void DrawList(Font font, Rect2 panel, float footerLineY)
    {
        float panelLeft = panel.Position.X;
        float panelRight = panelLeft + panel.Size.X;
        float contentTop = panel.Position.Y + ContentTopOffset;

        float sectionX = panelLeft + ListColumnInsetLeft;
        float dividerX = panelLeft + ColumnDividerOffset;
        float entriesX = panelLeft + EntriesColumnOffset;
        float entriesWidth = Mathf.Max(1f, panelRight - ListInsetRight - entriesX);

        DrawLine(
            new Vector2(dividerX, contentTop),
            new Vector2(dividerX, footerLineY - ColumnDividerBottomGap),
            ColumnDividerColor,
            1f);

        IReadOnlyList<GuideSection> sections = GetSections();
        int sectionCount = sections.Count;
        if (sectionCount == 0)
        {
            DrawString(
                font,
                new Vector2(entriesX, contentTop + 14f),
                EmptyCatalogText,
                HorizontalAlignment.Left,
                -1f,
                ListFontSize,
                PsxMenuTheme.TextDim);
            return;
        }

        int sectionVisible = GetSectionVisibleRows();
        // Локальная копия прокрутки: отрисовка не меняет состояние панели.
        int sectionScroll = _sectionScroll;
        EnsureInWindow(_selectedSection, sectionCount, sectionVisible, ref sectionScroll);

        float sectionTextWidth = SectionColumnWidth - (ListRowInsetX * 2f);
        for (int row = 0; row < sectionVisible; row++)
        {
            int index = sectionScroll + row;
            if (index >= sectionCount)
            {
                break;
            }

            GuideSection? section = sections[index];
            bool selected = index == _selectedSection;
            float rowTop = contentTop + (row * SectionRowHeight);
            var rowRect = new Rect2(sectionX, rowTop, SectionColumnWidth, SectionRowHeight - RowRectInsetY);
            Color textColor = DrawRowBackground(rowRect, selected, !_focusEntries);
            string title = FitText(font, section?.Title ?? FallbackTitle, ListFontSize, sectionTextWidth);
            DrawString(
                font,
                new Vector2(rowRect.Position.X + ListRowInsetX, rowTop + ListBaselineOffset),
                title,
                HorizontalAlignment.Left,
                -1f,
                ListFontSize,
                textColor);
        }

        string sectionIndicator = FormatListScrollHint(sectionScroll, sectionCount, sectionVisible);
        if (sectionIndicator.Length > 0)
        {
            float sectionIndicatorY = contentTop + (sectionVisible * SectionRowHeight) + ScrollHintBaselineOffset;
            DrawString(
                font,
                new Vector2(sectionX, sectionIndicatorY),
                sectionIndicator,
                HorizontalAlignment.Right,
                SectionColumnWidth,
                ScrollHintFontSize,
                PsxMenuTheme.TextDim);
        }

        GuideSection? currentSection = GetSection(_selectedSection);
        GuideEntry[] entries = GetEntries(currentSection);
        int entryCount = entries.Length;
        float entriesTop = contentTop + EntryCaptionHeight;

        string caption = FitText(
            font,
            $"Раздел «{currentSection?.Title ?? FallbackTitle}» · статей: {entryCount}",
            ListCaptionFontSize,
            entriesWidth);
        DrawString(
            font,
            new Vector2(entriesX, contentTop + 11f),
            caption,
            HorizontalAlignment.Left,
            -1f,
            ListCaptionFontSize,
            PsxMenuTheme.TextDim);

        if (entryCount == 0)
        {
            DrawString(
                font,
                new Vector2(entriesX, entriesTop + 12f),
                EmptySectionText,
                HorizontalAlignment.Left,
                -1f,
                ListFontSize,
                PsxMenuTheme.TextDim);
            return;
        }

        int entryVisible = GetEntryVisibleRows();
        int entryScroll = _entryScroll;
        EnsureInWindow(_selectedEntry, entryCount, entryVisible, ref entryScroll);

        float entryTextWidth = entriesWidth - (ListRowInsetX * 2f);
        for (int row = 0; row < entryVisible; row++)
        {
            int index = entryScroll + row;
            if (index >= entryCount)
            {
                break;
            }

            GuideEntry? entry = entries[index];
            bool selected = index == _selectedEntry;
            float rowTop = entriesTop + (row * EntryRowHeight);
            var rowRect = new Rect2(entriesX, rowTop, entriesWidth, EntryRowHeight - RowRectInsetY);
            Color titleColor = DrawRowBackground(rowRect, selected, _focusEntries);
            (string prefix, Color prefixColor) = GetEntryPrefix(entry, selected && _focusEntries);

            float baseline = rowTop + ListBaselineOffset;
            float textX = rowRect.Position.X + ListRowInsetX;
            float prefixWidth = prefix.Length > 0 ? MeasureText(font, prefix, ListFontSize) : 0f;
            if (prefix.Length > 0)
            {
                DrawString(
                    font,
                    new Vector2(textX, baseline),
                    prefix,
                    HorizontalAlignment.Left,
                    -1f,
                    ListFontSize,
                    prefixColor);
            }

            float titleWidth = Mathf.Max(1f, entryTextWidth - prefixWidth);
            string title = FitText(font, entry?.Title ?? FallbackTitle, ListFontSize, titleWidth);
            DrawString(
                font,
                new Vector2(textX + prefixWidth, baseline),
                title,
                HorizontalAlignment.Left,
                -1f,
                ListFontSize,
                titleColor);
        }

        string entriesIndicator = FormatListScrollHint(entryScroll, entryCount, entryVisible);
        if (entriesIndicator.Length > 0)
        {
            float entriesIndicatorY = entriesTop + (entryVisible * EntryRowHeight) + ScrollHintBaselineOffset;
            DrawString(
                font,
                new Vector2(entriesX, entriesIndicatorY),
                entriesIndicator,
                HorizontalAlignment.Right,
                entriesWidth,
                ScrollHintFontSize,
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

    private void DrawArticle(Font font, Rect2 panel, float footerLineY)
    {
        GuideEntry? entry = _currentEntry;
        if (entry is null)
        {
            return;
        }

        ArticleMetrics metrics = GetArticleMetrics(font, entry, panel, footerLineY);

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

        List<string> titleLines = WrapTitle(font, entry.Title ?? string.Empty, prefix, metrics.Width);
        float prefixWidth = prefix.Length > 0 ? MeasureText(font, prefix, TitleFontSize) : 0f;
        for (int i = 0; i < titleLines.Count; i++)
        {
            float baseline = metrics.TitleStartBaseline + (i * TitleLineHeight);
            if (i == 0 && prefix.Length > 0)
            {
                DrawString(
                    font,
                    new Vector2(metrics.Left, baseline),
                    prefix,
                    HorizontalAlignment.Left,
                    -1f,
                    TitleFontSize,
                    prefixColor);
                DrawString(
                    font,
                    new Vector2(metrics.Left + prefixWidth, baseline),
                    titleLines[i],
                    HorizontalAlignment.Left,
                    -1f,
                    TitleFontSize,
                    titleColor);
            }
            else
            {
                DrawString(
                    font,
                    new Vector2(metrics.Left, baseline),
                    titleLines[i],
                    HorizontalAlignment.Left,
                    -1f,
                    TitleFontSize,
                    titleColor);
            }
        }

        DrawLine(
            new Vector2(metrics.Left, metrics.SeparatorY),
            new Vector2(metrics.Left + metrics.Width, metrics.SeparatorY),
            TitleSeparatorColor,
            1f);

        bool isTeaser = entry.Kind == GuideEntryKind.Teaser;
        if (isTeaser && _teaserLoading)
        {
            DrawTeaserLoading(font, metrics);
            return;
        }

        DrawBody(font, entry, metrics);
        if (isTeaser)
        {
            DrawTeaserTray(font, entry, metrics, footerLineY);
        }
        else
        {
            DrawPlainTray(font, entry, metrics, footerLineY);
        }
    }

    private void DrawBody(Font font, GuideEntry entry, ArticleMetrics metrics)
    {
        string[]? body = entry.Body;
        if (body is null)
        {
            return;
        }

        int total = body.Length;
        int maxScroll = Math.Max(0, total - metrics.VisibleBodyLines);
        int scroll = Math.Clamp(_scroll, 0, maxScroll);
        Color color = entry.Kind == GuideEntryKind.Redacted ? RedactedTextColor : PsxMenuTheme.TextMain;

        for (int row = 0; row < metrics.VisibleBodyLines; row++)
        {
            int lineIndex = scroll + row;
            if (lineIndex >= total)
            {
                break;
            }

            float baseline = metrics.BodyTop + BodyBaselineOffset + (row * BodyLineHeight);
            string line = FitText(font, body[lineIndex] ?? string.Empty, BodyFontSize, metrics.Width);
            DrawString(
                font,
                new Vector2(metrics.Left, baseline),
                line,
                HorizontalAlignment.Left,
                -1f,
                BodyFontSize,
                color);
        }
    }

    private void DrawPlainTray(Font font, GuideEntry entry, ArticleMetrics metrics, float footerLineY)
    {
        int total = entry.Body?.Length ?? 0;
        int maxScroll = Math.Max(0, total - metrics.VisibleBodyLines);
        int scroll = Math.Clamp(_scroll, 0, maxScroll);
        int linesBelow = Math.Max(0, total - (scroll + metrics.VisibleBodyLines));
        string indicator = FormatArticleScrollHint(scroll, linesBelow);
        float indicatorWidth = indicator.Length > 0 ? MeasureText(font, indicator, ScrollHintFontSize) : 0f;
        float baseline = footerLineY - TrayFooterOffsetY;

        if (indicator.Length > 0)
        {
            DrawString(
                font,
                new Vector2(metrics.Left, baseline),
                indicator,
                HorizontalAlignment.Right,
                metrics.Width,
                ScrollHintFontSize,
                linesBelow > 0 ? PsxMenuTheme.Cyan : PsxMenuTheme.TextDim);
        }

        string? footer = entry.Footer;
        if (!string.IsNullOrWhiteSpace(footer))
        {
            float reserved = indicatorWidth > 0f ? indicatorWidth + FooterTextGap : 0f;
            float footerWidth = Mathf.Max(1f, metrics.Width - reserved);
            string footerText = FooterPrefix + footer;
            DrawString(
                font,
                new Vector2(metrics.Left, baseline),
                FitText(font, footerText, MetaFontSize, footerWidth),
                HorizontalAlignment.Left,
                -1f,
                MetaFontSize,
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
    private void DrawTeaserLoading(Font font, ArticleMetrics metrics)
    {
        float centerY = (metrics.BodyTop + metrics.BodyBottom) * 0.5f;
        float centerX = metrics.Left + (metrics.Width * 0.5f);

        float progress = Mathf.Clamp(GetTeaserProgress(), 0f, 1f);
        int percent = Math.Clamp(Mathf.FloorToInt((progress * 100f) + 0.0001f), 0, TeaserMaxPercent);

        DrawString(
            font,
            new Vector2(metrics.Left, centerY + LoadingTextOffsetY),
            $"ЗАГРУЗКА… {percent}%",
            HorizontalAlignment.Center,
            metrics.Width,
            LoadingFontSize,
            PsxMenuTheme.Green);

        float barWidth = Mathf.Min(LoadingBarWidth, Mathf.Max(1f, metrics.Width - 20f));
        float barX = centerX - (barWidth * 0.5f);
        float barY = centerY + LoadingBarOffsetY;
        var barRect = new Rect2(barX, barY, barWidth, LoadingBarHeight);
        DrawRect(barRect, LoadingBarTrack);
        DrawRect(barRect, LoadingBarBorder, false, 1f);

        float innerWidth = (barWidth - (LoadingBarInnerInset * 2f)) * progress;
        float innerHeight = LoadingBarHeight - (LoadingBarInnerInset * 2f);
        if (innerWidth > 0f)
        {
            DrawRect(
                new Rect2(barX + LoadingBarInnerInset, barY + LoadingBarInnerInset, innerWidth, innerHeight),
                PsxMenuTheme.Green);
        }

        DrawString(
            font,
            new Vector2(metrics.Left, centerY + LoadingNoteOffsetY),
            TeaserServerNote,
            HorizontalAlignment.Center,
            metrics.Width,
            FinePrintFontSize,
            PsxMenuTheme.TextDisabled);
    }

    /// <summary>Нижняя зона завершённого DLC-тизера: обрыв связи, DlcNote, «предзаказ» и счётчик.</summary>
    private void DrawTeaserTray(Font font, GuideEntry entry, ArticleMetrics metrics, float footerLineY)
    {
        float statusBaseline = metrics.BodyBottom + TrayStatusOffsetY;
        DrawString(
            font,
            new Vector2(metrics.Left, statusBaseline),
            FitText(font, TeaserInterruptedText, MetaFontSize, metrics.Width),
            HorizontalAlignment.Left,
            -1f,
            MetaFontSize,
            WarningOrange);

        string? dlcNote = entry.DlcNote;
        if (!string.IsNullOrWhiteSpace(dlcNote))
        {
            List<string> noteLines = WrapText(font, dlcNote, MetaFontSize, metrics.Width, metrics.Width);
            int shownLines = Math.Min(noteLines.Count, MaxTeaserNoteLines);
            for (int i = 0; i < shownLines; i++)
            {
                string line = noteLines[i];
                if (i == shownLines - 1 && noteLines.Count > MaxTeaserNoteLines)
                {
                    line += "…";
                }

                float baseline = statusBaseline + TrayNoteLineHeight + (i * TrayNoteLineHeight);
                DrawString(
                    font,
                    new Vector2(metrics.Left, baseline),
                    FitText(font, line, MetaFontSize, metrics.Width),
                    HorizontalAlignment.Left,
                    -1f,
                    MetaFontSize,
                    Amber);
            }
        }

        // Псевдокнопка предзаказа и мелкий шрифт с оговоркой.
        float promptTop = metrics.BodyBottom + TrayPromptOffsetY;
        float promptWidth = MeasureText(font, TeaserPromptText, PromptFontSize) + (PromptPaddingX * 2f);
        var promptRect = new Rect2(metrics.Left, promptTop, promptWidth, PromptHeight);
        _promptRect = promptRect;
        DrawRect(promptRect, _promptHover ? AmberTint.Lerp(Amber, 0.22f) : AmberTint);
        DrawRect(promptRect, _promptHover ? PsxMenuTheme.Green : Amber, false, _promptHover ? 2f : 1f);
        DrawString(
            font,
            new Vector2(promptRect.Position.X, promptRect.Position.Y + PromptTextBaselineOffset),
            TeaserPromptText,
            HorizontalAlignment.Center,
            promptRect.Size.X,
            PromptFontSize,
            _promptHover ? PsxMenuTheme.Green : Amber);
        DrawString(
            font,
            new Vector2(metrics.Left, promptRect.Position.Y + PromptTextBaselineOffset),
            TeaserFinePrint,
            HorizontalAlignment.Right,
            metrics.Width,
            FinePrintFontSize,
            PsxMenuTheme.TextDisabled);

        if (_preorderMessage.Length > 0)
        {
            DrawString(
                font,
                new Vector2(metrics.Left, metrics.BodyBottom + TrayMessageOffsetY),
                FitText(font, _preorderMessage, MetaFontSize, metrics.Width),
                HorizontalAlignment.Left,
                -1f,
                MetaFontSize,
                PsxMenuTheme.Cyan);
        }

        float footerBaseline = footerLineY - TrayFooterOffsetY;
        string counterText = $"Предзаказов оформлено: {_preorders}";
        float counterWidth = MeasureText(font, counterText, MetaFontSize);
        DrawString(
            font,
            new Vector2(metrics.Left, footerBaseline),
            counterText,
            HorizontalAlignment.Left,
            -1f,
            MetaFontSize,
            _preorders > 0 ? Amber : PsxMenuTheme.TextDim);

        string? footer = entry.Footer;
        if (!string.IsNullOrWhiteSpace(footer))
        {
            float footerWidth = Mathf.Max(1f, metrics.Width - counterWidth - FooterTextGap);
            string footerText = FooterPrefix + footer;
            DrawString(
                font,
                new Vector2(metrics.Left, footerBaseline),
                FitText(font, footerText, MetaFontSize, footerWidth),
                HorizontalAlignment.Right,
                metrics.Width,
                MetaFontSize,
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

    private static float MeasureText(Font? font, string text, int fontSize)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0f;
        }

        if (font is null)
        {
            // Без шрифта (например, до инициализации темы) — грубая оценка ширины.
            return text.Length * fontSize * FallbackCharWidthRatio;
        }

        return font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X;
    }

    private static string FitText(Font? font, string text, int fontSize, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (MeasureText(font, text, fontSize) <= maxWidth)
        {
            return text;
        }

        const string Ellipsis = "…";
        for (int length = text.Length - 1; length > 0; length--)
        {
            string candidate = text[..length].TrimEnd() + Ellipsis;
            if (MeasureText(font, candidate, fontSize) <= maxWidth)
            {
                return candidate;
            }
        }

        return Ellipsis;
    }

    private static List<string> WrapTitle(Font? font, string title, string prefix, float width)
    {
        float prefixWidth = prefix.Length > 0 ? MeasureText(font, prefix, TitleFontSize) : 0f;
        float firstLineWidth = Mathf.Max(1f, width - prefixWidth);
        return WrapText(font, title, TitleFontSize, firstLineWidth, width);
    }

    /// <summary>
    /// Разбивает текст на строки по словам: первая строка ограничена <paramref name="firstLineWidth"/>
    /// (место занимает префикс заголовка), остальные — <paramref name="restLineWidth"/>.
    /// </summary>
    private static List<string> WrapText(
        Font? font,
        string text,
        int fontSize,
        float firstLineWidth,
        float restLineWidth)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            lines.Add(string.Empty);
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        foreach (string rawWord in words)
        {
            float lineWidth = Mathf.Max(1f, lines.Count == 0 ? firstLineWidth : restLineWidth);
            string word = rawWord;

            // Слишком длинное слово режем по символам, чтобы оно не вылезло за колонку.
            while (word.Length > 0 && MeasureText(font, word, fontSize) > lineWidth)
            {
                if (current.Length > 0)
                {
                    lines.Add(current);
                    current = string.Empty;
                }

                lineWidth = Mathf.Max(1f, restLineWidth);
                int take = word.Length;
                while (take > 1 && MeasureText(font, word[..take], fontSize) > lineWidth)
                {
                    take--;
                }

                lines.Add(word[..take]);
                word = word[take..];
            }

            if (word.Length == 0)
            {
                continue;
            }

            string candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && MeasureText(font, candidate, fontSize) > lineWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        if (lines.Count == 0)
        {
            lines.Add(string.Empty);
        }

        return lines;
    }

    private readonly record struct ArticleMetrics(
        float Left,
        float Width,
        float TitleStartBaseline,
        float SeparatorY,
        float BodyTop,
        float BodyBottom,
        int VisibleBodyLines);
}
