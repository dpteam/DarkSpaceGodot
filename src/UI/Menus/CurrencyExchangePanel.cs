using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Автономная PS1-панель валютной биржи (640×480): вкладки «Кошелёк», «Курсы», «Обмен»
/// и «Архикоин». Рисует себя сама через <c>_Draw</c>, без сцен, ассетов и
/// внешних шрифтов (<see cref="ThemeDB.FallbackFont"/>); в игре её открывает обменный
/// терминал хаба станции (тонкая интеграция <c>StationHubCurrency</c>).
/// </summary>
/// <remarks>
/// <para>
/// Панель — тонкое представление: она не меняет кошельки, реестр и историю курсов сама.
/// Она показывает данные привязанных моделей ядра (<see cref="CurrencyCatalog"/>,
/// <see cref="CurrencyWallet"/>, <see cref="CurrencyExchangeService"/>,
/// <see cref="ArchicoinLedger"/>) и поднимает события <see cref="ExchangeRequested"/> и
/// <see cref="ArchicoinMineRequested"/>; выполняет операцию хост (например, станционный
/// контроллер в бесшовном мире) и обновляет панель вызовом <see cref="Bind"/> / <see cref="Refresh"/>.
/// </para>
/// <para>
/// Управление: <c>W/S</c>/<c>↑/↓</c>/D-pad/левый стик — выбор строки; <c>A/D</c>/<c>←/→</c> —
/// изменить значение (валюту, сумму); <c>Enter/Space</c>/<c>A</c> — действие; <c>Q/E</c>,
/// <c>Tab</c>, <c>PageUp/PageDown</c>, <c>1–4</c>, <c>LB/RB</c>, <c>X/Y</c> — вкладки;
/// <c>Esc</c>/<c>B</c>/ПКМ — закрыть. Мышь: наведение, клик по вкладкам/строкам/кнопкам,
/// колесо — переключение вкладок; тач-события не требуются.
/// </para>
/// </remarks>
public partial class CurrencyExchangePanel : Control, IUiHandTarget
{
    /// <summary>Индекс вкладки «Кошелёк».</summary>
    public const int WalletTab = 0;

    /// <summary>Индекс вкладки «Курсы».</summary>
    public const int RatesTab = 1;

    /// <summary>Индекс вкладки «Обмен».</summary>
    public const int ExchangeTab = 2;

    /// <summary>Индекс вкладки «Архикоин».</summary>
    public const int ArchicoinTab = 3;

    /// <summary>Число вкладок панели.</summary>
    public const int TabCount = 4;

    private const float PanelMarginX = 14f;
    private const float PanelMarginY = 12f;
    private const float HeaderBaseline = 20f;
    private const float TabsTopOffset = 34f;
    private const float TabHeight = 22f;
    private const float TabsPaddingX = 8f;
    private const float TabGap = 4f;
    private const float ContentTopOffset = 64f;
    private const float ContentPaddingX = 10f;
    private const float ContentPadTop = 16f;
    private const float RowHeight = 21f;
    private const float SplitGap = 10f;
    private const float FooterFromBottom = 24f;
    private const float LeftSplitRatio = 0.54f;
    private const int TitleFont = 15;
    private const int HeaderFont = 10;
    private const int TabFont = 11;
    private const int RowFont = 11;
    private const int SmallFont = 9;

    private const string WalletTabTitle = "КОШЕЛЁК";
    private const string RatesTabTitle = "КУРСЫ";
    private const string ExchangeTabTitle = "ОБМЕН";
    private const string ArchicoinTabTitle = "АРХИКОИН";

    private static readonly string[] TabTitles = { WalletTabTitle, RatesTabTitle, ExchangeTabTitle, ArchicoinTabTitle };

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelBg = new(0.012f, 0.017f, 0.032f, 0.96f);
    private static readonly Color RowBg = new(0.025f, 0.035f, 0.055f, 0.88f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f);
    private static readonly Color Cyan = new(0f, 0.9f, 0.9f);
    private static readonly Color TextMain = new(0.86f, 0.91f, 0.96f);
    private static readonly Color TextDim = new(0.5f, 0.6f, 0.75f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color Red = new(1f, 0.32f, 0.28f);
    private static readonly Color Highlight = new(0.1f, 0.2f, 0.11f, 0.92f);
    private static readonly Color DimBorder = new(0.22f, 0.38f, 0.26f, 0.85f);
    private static readonly Color ActiveTabText = new(0.04f, 0.08f, 0.03f, 1f);

    private readonly record struct RateRow(string From, string To, ExchangeQuote? Quote, string Error);

    private readonly record struct ExchangePreview(
        bool Ok,
        string Message,
        ExchangeQuote? Quote,
        long GrossMinor,
        long FeeMinor,
        long NetMinor);

    private CurrencyCatalog? _catalog;
    private CurrencyWallet? _wallet;
    private CurrencyExchangeService? _service;
    private CurrencyMarketContext? _context;
    private ArchicoinLedger? _archicoin;

    private bool _isOpen;
    private int _tab;
    private int _selectedWallet;
    private int _selectedRates;
    private int _selectedExchange;
    private int _selectedArchicoin;
    private int _exchangeFromIndex;
    private int _exchangeToIndex;
    private long _exchangeAmountMinor = 100_00L;
    private int _hoverTab = -1;
    private int _joyXState;
    private int _joyYState;
    private ulong _openedFrame;
    private string _notice = string.Empty;
    private bool _noticeError;

    /// <summary>Панель закрыта (<c>Esc</c>, <c>B</c>, ПКМ или кнопка закрытия).</summary>
    public event Action? Closed;

    /// <summary>Игрок попросил обменять валюту (код источника, код цели, сумма в минорных единицах).</summary>
    public event Action<string, string, long>? ExchangeRequested;

    /// <summary>Игрок попросил добыть блок Архикоина (адрес майнера).</summary>
    public event Action<string>? ArchicoinMineRequested;

    /// <summary>Открыта ли панель логически.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Активная вкладка (<see cref="WalletTab"/>..<see cref="ArchicoinTab"/>).</summary>
    public int ActiveTab => _tab;

    /// <summary>Выбранная строка текущей вкладки.</summary>
    public int SelectedRow => CurrentSelection;

    /// <summary>Текущая сумма обмена в минорных единицах исходной валюты.</summary>
    public long ExchangeAmountMinor => _exchangeAmountMinor;

    /// <summary>Привязанный каталог валют (может быть <see langword="null"/>).</summary>
    public CurrencyCatalog? Catalog => _catalog;

    /// <summary>Привязанный кошелёк (может быть <see langword="null"/>).</summary>
    public CurrencyWallet? Wallet => _wallet;

    /// <summary>Привязанный реестр Архикоина (может быть <see langword="null"/>).</summary>
    public ArchicoinLedger? Archicoin => _archicoin;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(false);
    }

    /// <summary>
    /// Привязывает модели ядра для отображения. Панель не копирует и не мутирует их.
    /// </summary>
    /// <param name="catalog">Каталог валют.</param>
    /// <param name="wallet">Кошелёк игрока.</param>
    /// <param name="service">Сервис обмена (правила, связи, флаги песочницы).</param>
    /// <param name="context">Контекст рынка для котировок.</param>
    /// <param name="archicoin">Реестр Архикоина (необязательно).</param>
    public void Bind(
        CurrencyCatalog? catalog,
        CurrencyWallet? wallet,
        CurrencyExchangeService? service,
        CurrencyMarketContext? context,
        ArchicoinLedger? archicoin = null)
    {
        _catalog = catalog;
        _wallet = wallet;
        _service = service;
        _context = context?.Clone();
        _archicoin = archicoin;
        _selectedWallet = 0;
        _selectedRates = 0;
        _selectedExchange = 0;
        _selectedArchicoin = 0;
        _exchangeFromIndex = 0;
        _exchangeToIndex = 0;
        ClampExchangeIndices();
        _exchangeAmountMinor = DefaultExchangeAmount();
        QueueRedraw();
    }

    /// <summary>Перерисовывает панель после изменения моделей хостом.</summary>
    public void Refresh() => QueueRedraw();

    /// <summary>
    /// Показывает строку результата операции (успех/отказ) под содержимым вкладки.
    /// </summary>
    /// <param name="text">Текст строки; пустая строка убирает её.</param>
    /// <param name="error"><see langword="true"/> — отказ (красный), <see langword="false"/> — успех (зелёный).</param>
    public void SetNotice(string? text, bool error = false)
    {
        _notice = string.IsNullOrWhiteSpace(text) ? string.Empty : text!.Trim();
        _noticeError = error;
        QueueRedraw();
    }

    /// <summary>Текущая строка результата операции (пустая, если её нет).</summary>
    public string Notice => _notice;

    /// <summary>Открывает панель и ставит фокус на текущую вкладку.</summary>
    public void Open()
    {
        _isOpen = true;
        _openedFrame = Engine.GetProcessFrames();
        _notice = string.Empty;
        _noticeError = false;
        Visible = true;
        ClampAllSelections();
        QueueRedraw();
    }

    /// <summary>Закрывает панель без события <see cref="Closed"/> (например, при смене сцены/оверлея).</summary>
    public void Close()
    {
        _isOpen = false;
        _hoverTab = -1;
        _joyXState = 0;
        _joyYState = 0;
        Visible = false;
    }

    /// <summary>Переключает вкладку по индексу (с зацикливанием) и сбрасывает hover.</summary>
    /// <param name="tab">Индекс вкладки.</param>
    public void SetTab(int tab)
    {
        int normalized = ((tab % TabCount) + TabCount) % TabCount;
        if (_tab == normalized)
        {
            return;
        }

        _tab = normalized;
        _hoverTab = -1;
        ClampAllSelections();
        QueueRedraw();
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        Vector2 size = ViewportSize();
        Rect2 panel = GetPanelRect(size);
        for (int i = 0; i < TabCount; i++)
        {
            if (GetTabRect(panel, i).Grow(2f).HasPoint(localPosition))
            {
                return true;
            }
        }

        if (_tab == ExchangeTab)
        {
            Rect2 content = GetContentRect(panel);
            Rect2 minus = GetAdjustRect(content, 0);
            Rect2 plus = GetAdjustRect(content, 1);
            if (minus.Grow(2f).HasPoint(localPosition) || plus.Grow(2f).HasPoint(localPosition))
            {
                return true;
            }
        }

        int row = HitTestRow(localPosition);
        return row >= 0;
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen || !Visible)
        {
            return;
        }

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            return;
        }

        switch (@event)
        {
            case InputEventKey key:
                HandleKey(key);
                break;
            case InputEventJoypadButton button:
                if (button.Pressed)
                {
                    HandleJoyButton(button.ButtonIndex);
                    GetViewport()?.SetInputAsHandled();
                }

                break;
            case InputEventJoypadMotion motion:
                if (HandleJoyMotion(motion))
                {
                    GetViewport()?.SetInputAsHandled();
                }

                break;
            case InputEventMouseMotion mouseMotion:
                HandleMouseMotion(mouseMotion.Position);
                break;
            case InputEventMouseButton mouseButton:
                HandleMouseButton(mouseButton);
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

        Vector2 size = ViewportSize();
        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        Rect2 panel = GetPanelRect(size);
        DrawRect(panel, PanelBg);
        DrawRect(panel, Green, false, 2f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(4f, 4f), panel.Size - new Vector2(8f, 8f)),
            DimBorder,
            false,
            1f);

        float innerX = panel.Position.X + ContentPaddingX;
        float innerWidth = panel.Size.X - (ContentPaddingX * 2f);
        float panelTop = panel.Position.Y;

        DrawString(font, new Vector2(innerX, panelTop + HeaderBaseline), "ВАЛЮТНАЯ БИРЖА", HorizontalAlignment.Left, -1f, TitleFont, Green);
        string marketLine = BuildMarketLine();
        DrawString(
            font,
            new Vector2(innerX, panelTop + HeaderBaseline),
            marketLine,
            HorizontalAlignment.Right,
            innerWidth,
            HeaderFont,
            _context is null ? TextDim : Cyan);

        for (int i = 0; i < TabCount; i++)
        {
            Rect2 tabRect = GetTabRect(panel, i);
            bool active = i == _tab;
            bool hover = i == _hoverTab;
            DrawRect(tabRect, active ? Green : RowBg);
            DrawRect(tabRect, active ? Green : (hover ? Cyan : DimBorder), false, 1f);
            DrawString(
                font,
                new Vector2(tabRect.Position.X, tabRect.Position.Y + 15f),
                TabTitles[i],
                HorizontalAlignment.Center,
                tabRect.Size.X,
                TabFont,
                active ? ActiveTabText : (hover ? Cyan : TextDim));
        }

        Rect2 content = GetContentRect(panel);
        DrawString(font, new Vector2(content.Position.X, content.Position.Y + 10f), SectionTitle(), HorizontalAlignment.Left, -1f, SmallFont, Cyan);

        switch (_tab)
        {
            case WalletTab:
                DrawWalletTab(font, content);
                break;
            case RatesTab:
                DrawRatesTab(font, content);
                break;
            case ExchangeTab:
                DrawExchangeTab(font, content);
                break;
            case ArchicoinTab:
                DrawArchicoinTab(font, content);
                break;
        }

        if (_notice.Length > 0)
        {
            DrawString(
                font,
                new Vector2(content.Position.X, content.Position.Y + content.Size.Y - 4f),
                FitShort(_notice, 96),
                HorizontalAlignment.Left,
                content.Size.X,
                SmallFont,
                _noticeError ? Red : Green);
        }

        float footerLineY = panel.Position.Y + panel.Size.Y - FooterFromBottom;
        DrawLine(
            new Vector2(innerX, footerLineY),
            new Vector2(innerX + innerWidth, footerLineY),
            DimBorder,
            1f);
        DrawString(
            font,
            new Vector2(innerX, footerLineY + 15f),
            FooterHint(),
            HorizontalAlignment.Left,
            innerWidth,
            SmallFont,
            TextDim);
    }

    private void DrawWalletTab(Font font, Rect2 content)
    {
        float leftWidth = content.Size.X * LeftSplitRatio;
        float rightX = content.Position.X + leftWidth + SplitGap;
        float rightWidth = content.Size.X - leftWidth - SplitGap;
        float top = content.Position.Y + ContentPadTop;

        if (_wallet is null || _catalog is null)
        {
            DrawString(font, new Vector2(content.Position.X, top + 10f), "Кошелёк не привязан.", HorizontalAlignment.Left, -1f, RowFont, TextDim);
            return;
        }

        List<CurrencyDefinition> currencies = WalletCurrencies();
        if (currencies.Count == 0)
        {
            DrawString(font, new Vector2(content.Position.X, top + 10f), "Балансы пусты: получите награду или обменяйте валюту.", HorizontalAlignment.Left, -1f, RowFont, TextDim);
        }
        else
        {
            int selected = Math.Clamp(_selectedWallet, 0, currencies.Count - 1);
            for (int i = 0; i < currencies.Count; i++)
            {
                CurrencyDefinition definition = currencies[i];
                Rect2 row = GetLeftRowRect(content, i);
                DrawRowBackground(font, row, i == selected, "▸ ");
                string label = definition.Code + " · " + definition.Name;
                DrawString(font, new Vector2(row.Position.X + 4f, row.Position.Y + 14f), label, HorizontalAlignment.Left, -1f, RowFont, i == selected ? Green : TextMain);
                DrawString(
                    font,
                    new Vector2(row.Position.X, row.Position.Y + 14f),
                    definition.Format(_wallet.GetBalance(definition.Code)),
                    HorizontalAlignment.Right,
                    row.Size.X - 4f,
                    RowFont,
                    Cyan);
            }
        }

        float y = top + 10f;
        DrawString(font, new Vector2(rightX, y), "Кошелёк: " + _wallet.Id, HorizontalAlignment.Left, -1f, RowFont, TextMain);
        y += 18f;
        DrawString(
            font,
            new Vector2(rightX, y),
            _wallet.IsSandbox ? "Режим: ПЕСОЧНИЦА (изолирован)" : "Режим: обычный",
            HorizontalAlignment.Left,
            -1f,
            RowFont,
            _wallet.IsSandbox ? Yellow : TextDim);
        y += 18f;
        DrawString(font, new Vector2(rightX, y), "Хеш журнала: " + ShortHash(_wallet.LedgerHash), HorizontalAlignment.Left, -1f, SmallFont, TextDim);
        y += 15f;
        DrawString(
            font,
            new Vector2(rightX, y),
            "Записей: " + _wallet.Ledger.Count.ToString(CultureInfo.InvariantCulture) + " · целостность: " + (_wallet.VerifyLedger() ? "OK" : "НАРУШЕНА"),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            _wallet.VerifyLedger() ? Green : Red);
        y += 22f;
        DrawString(font, new Vector2(rightX, y), "ПОСЛЕДНИЕ ОПЕРАЦИИ", HorizontalAlignment.Left, -1f, SmallFont, Cyan);
        y += 15f;
        int shown = 0;
        for (int i = _wallet.Ledger.Count - 1; i >= 0 && shown < 6; i--)
        {
            WalletLedgerEntry entry = _wallet.Ledger[i];
            CurrencyDefinition? currency = _catalog.Find(entry.Currency);
            string amount = currency is null
                ? entry.AmountMinor.ToString(CultureInfo.InvariantCulture)
                : (entry.AmountMinor >= 0 ? "+" : "−") + currency.Format(Math.Abs(entry.AmountMinor));
            string counter = string.Empty;
            if (!string.IsNullOrEmpty(entry.CounterCurrency))
            {
                CurrencyDefinition? other = _catalog.Find(entry.CounterCurrency);
                counter = " → " + (other is null ? entry.CounterCurrency : other.Format(entry.CounterAmountMinor));
            }

            string line = "#" + entry.Sequence.ToString(CultureInfo.InvariantCulture) + " " + KindTitle(entry.Kind) + " " + amount + counter;
            DrawString(
                font,
                new Vector2(rightX, y),
                FitShort(line, 46),
                HorizontalAlignment.Left,
                rightWidth,
                SmallFont,
                entry.AmountMinor >= 0 ? Green : TextMain);
            y += 14f;
            shown++;
        }

        if (shown == 0)
        {
            DrawString(font, new Vector2(rightX, y), "Журнал пуст.", HorizontalAlignment.Left, -1f, SmallFont, TextDim);
        }
    }

    private void DrawRatesTab(Font font, Rect2 content)
    {
        float leftWidth = content.Size.X * LeftSplitRatio;
        float rightX = content.Position.X + leftWidth + SplitGap;
        float rightWidth = content.Size.X - leftWidth - SplitGap;
        float top = content.Position.Y + ContentPadTop;
        List<RateRow> rows = RateRows();
        if (rows.Count == 0)
        {
            DrawString(font, new Vector2(content.Position.X, top + 10f), "Нет котировок: привяжите каталог и контекст рынка.", HorizontalAlignment.Left, -1f, RowFont, TextDim);
            return;
        }

        int count = Math.Min(rows.Count, MaxVisibleRows);
        int selected = Math.Clamp(_selectedRates, 0, count - 1);
        for (int i = 0; i < count; i++)
        {
            RateRow row = rows[i];
            Rect2 rect = GetLeftRowRect(content, i);
            DrawRowBackground(font, rect, i == selected, "▸ ");
            string pair = row.From + " → " + row.To;
            DrawString(font, new Vector2(rect.Position.X + 4f, rect.Position.Y + 14f), pair, HorizontalAlignment.Left, -1f, RowFont, i == selected ? Green : TextMain);
            string value = row.Quote is null ? "—" : FormatRate(row.Quote.MidRate);
            DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + 14f), value, HorizontalAlignment.Right, rect.Size.X - 4f, RowFont, row.Quote is null ? Red : Cyan);
        }

        RateRow selectedRow = rows[selected];
        float y = top + 10f;
        DrawString(font, new Vector2(rightX, y), "ПАРА: " + selectedRow.From + " → " + selectedRow.To, HorizontalAlignment.Left, -1f, RowFont, TextMain);
        y += 19f;
        if (selectedRow.Quote is null)
        {
            DrawString(font, new Vector2(rightX, y), FitShort(selectedRow.Error, 52), HorizontalAlignment.Left, rightWidth, SmallFont, Red);
        }
        else
        {
            ExchangeQuote quote = selectedRow.Quote;
            DrawString(font, new Vector2(rightX, y), "Средний курс: " + FormatRate(quote.MidRate), HorizontalAlignment.Left, -1f, RowFont, TextMain);
            y += 17f;
            DrawString(font, new Vector2(rightX, y), "Курс со спредом: " + FormatRate(quote.EffectiveRate), HorizontalAlignment.Left, -1f, RowFont, Green);
            y += 17f;
            DrawString(font, new Vector2(rightX, y), "Спред: " + quote.SpreadBps.ToString(CultureInfo.InvariantCulture) + " б.п. · комиссия: " + quote.FeeBps.ToString(CultureInfo.InvariantCulture) + " б.п.", HorizontalAlignment.Left, -1f, SmallFont, Yellow);
            y += 15f;
            DrawString(font, new Vector2(rightX, y), "Инфляция: " + quote.InflationFromBps.ToString(CultureInfo.InvariantCulture) + " / " + quote.InflationToBps.ToString(CultureInfo.InvariantCulture) + " б.п.", HorizontalAlignment.Left, -1f, SmallFont, TextDim);
            y += 15f;
            DrawString(font, new Vector2(rightX, y), "Торговля: " + quote.TradeVolumeBps.ToString(CultureInfo.InvariantCulture) + " б.п. · пошлина: " + quote.TariffBps.ToString(CultureInfo.InvariantCulture) + " б.п.", HorizontalAlignment.Left, -1f, SmallFont, TextDim);
            y += 20f;
            DrawString(font, new Vector2(rightX, y), "День " + quote.EpochDay.ToString(CultureInfo.InvariantCulture) + " · система " + quote.SystemIndex.ToString(CultureInfo.InvariantCulture) + " · " + EconomyTitle(quote.Economy), HorizontalAlignment.Left, -1f, SmallFont, TextDim);
        }

        y += 24f;
        RateHistory? history = _service?.History;
        if (history is not null)
        {
            DrawString(font, new Vector2(rightX, y), "ИСТОРИЯ КОТИРОВОК: " + history.Count.ToString(CultureInfo.InvariantCulture) + " снимков", HorizontalAlignment.Left, -1f, SmallFont, Cyan);
            y += 15f;
            for (int i = history.Count - 1; i >= 0 && i >= history.Count - 4; i--)
            {
                RateSnapshot snapshot = history.Snapshots[i];
                string line = "#" + snapshot.Sequence.ToString(CultureInfo.InvariantCulture) + " " + snapshot.From + "→" + snapshot.To + " " + FormatRate(snapshot.MidRate) + " (день " + snapshot.EpochDay.ToString(CultureInfo.InvariantCulture) + ")";
                DrawString(font, new Vector2(rightX, y), FitShort(line, 52), HorizontalAlignment.Left, rightWidth, SmallFont, TextDim);
                y += 14f;
            }
        }
    }

    private void DrawExchangeTab(Font font, Rect2 content)
    {
        float leftWidth = content.Size.X * LeftSplitRatio;
        float rightX = content.Position.X + leftWidth + SplitGap;
        float rightWidth = content.Size.X - leftWidth - SplitGap;
        float top = content.Position.Y + ContentPadTop;

        List<CurrencyDefinition> currencies = ConvertibleCurrencies();
        if (_catalog is null || currencies.Count == 0)
        {
            DrawString(font, new Vector2(content.Position.X, top + 10f), "Каталог валют пуст или не привязан.", HorizontalAlignment.Left, -1f, RowFont, TextDim);
            return;
        }

        ClampExchangeIndices();
        CurrencyDefinition from = currencies[_exchangeFromIndex];
        CurrencyDefinition to = currencies[_exchangeToIndex];
        ExchangePreview preview = PreviewExchange();
        int selected = Math.Clamp(_selectedExchange, 0, 3);
        for (int i = 0; i < 4; i++)
        {
            Rect2 rect = GetLeftRowRect(content, i);
            bool isButton = i == 3;
            bool active = i == selected;
            DrawRect(rect, active ? Highlight : RowBg);
            DrawRect(rect, isButton ? (preview.Ok ? Green : Red) : (active ? Green : DimBorder), false, 1f);
            string text;
            switch (i)
            {
                case 0:
                    text = (active ? "▸ " : "  ") + "ОТДАЮ: " + from.Code + " · " + from.Name;
                    break;
                case 1:
                    text = (active ? "▸ " : "  ") + "ПОЛУЧАЮ: " + to.Code + " · " + to.Name;
                    break;
                case 2:
                    text = (active ? "▸ " : "  ") + "СУММА: " + from.Format(_exchangeAmountMinor);
                    break;
                default:
                    text = (active ? "▸ " : "  ") + (preview.Ok ? "ОБМЕНИТЬ" : "ОБМЕН НЕДОСТУПЕН");
                    break;
            }

            float textWidth = i == 2 ? rect.Size.X - 62f : rect.Size.X - 8f;
            DrawString(
                font,
                new Vector2(rect.Position.X + 4f, rect.Position.Y + 14f),
                text,
                HorizontalAlignment.Left,
                textWidth,
                RowFont,
                isButton ? (preview.Ok ? Green : Red) : (active ? Green : TextMain));
        }

        // Кнопки изменения суммы «−» и «+» на строке суммы.
        for (int b = 0; b < 2; b++)
        {
            Rect2 adjust = GetAdjustRect(content, b);
            DrawRect(adjust, RowBg);
            DrawRect(adjust, DimBorder, false, 1f);
            DrawString(font, new Vector2(adjust.Position.X, adjust.Position.Y + 13f), b == 0 ? "−" : "+", HorizontalAlignment.Center, adjust.Size.X, RowFont, Cyan);
        }

        float y = top + 10f;
        if (_wallet is null)
        {
            DrawString(font, new Vector2(rightX, y), "Кошелёк не привязан.", HorizontalAlignment.Left, -1f, RowFont, TextDim);
            return;
        }

        DrawString(font, new Vector2(rightX, y), "Баланс: " + from.Format(_wallet.GetBalance(from.Code)), HorizontalAlignment.Left, -1f, RowFont, Cyan);
        y += 19f;
        if (preview.Quote is not null)
        {
            ExchangeQuote quote = preview.Quote;
            DrawString(font, new Vector2(rightX, y), "Курс со спредом: " + FormatRate(quote.EffectiveRate), HorizontalAlignment.Left, -1f, RowFont, TextMain);
            y += 17f;
            DrawString(font, new Vector2(rightX, y), "Спред: " + quote.SpreadBps.ToString(CultureInfo.InvariantCulture) + " б.п. · комиссия: " + quote.FeeBps.ToString(CultureInfo.InvariantCulture) + " б.п.", HorizontalAlignment.Left, -1f, SmallFont, Yellow);
            y += 16f;
            DrawString(font, new Vector2(rightX, y), "До комиссии: " + to.Format(preview.GrossMinor), HorizontalAlignment.Left, -1f, SmallFont, TextDim);
            y += 15f;
            DrawString(font, new Vector2(rightX, y), "Комиссия: " + to.Format(preview.FeeMinor), HorizontalAlignment.Left, -1f, SmallFont, TextDim);
            y += 15f;
            DrawString(font, new Vector2(rightX, y), "К зачислению: " + to.Format(preview.NetMinor), HorizontalAlignment.Left, -1f, RowFont, preview.Ok ? Green : TextMain);
            y += 20f;
        }

        if (!preview.Ok && preview.Message.Length > 0)
        {
            DrawString(font, new Vector2(rightX, y), FitShort(preview.Message, 52), HorizontalAlignment.Left, rightWidth, SmallFont, Red);
        }
        else if (preview.Ok)
        {
            DrawString(font, new Vector2(rightX, y), "Нажмите Enter/A или «ОБМЕНИТЬ» для подтверждения.", HorizontalAlignment.Left, -1f, SmallFont, TextDim);
        }
    }

    private void DrawArchicoinTab(Font font, Rect2 content)
    {
        float leftWidth = content.Size.X * LeftSplitRatio;
        float rightX = content.Position.X + leftWidth + SplitGap;
        float rightWidth = content.Size.X - leftWidth - SplitGap;
        float top = content.Position.Y + ContentPadTop;
        if (_archicoin is null)
        {
            DrawString(font, new Vector2(content.Position.X, top + 10f), "Реестр Архикоина не привязан.", HorizontalAlignment.Left, -1f, RowFont, TextDim);
            return;
        }

        List<string> addresses = ArchiAddresses();
        int rowCount = addresses.Count + 1;
        int selected = Math.Clamp(_selectedArchicoin, 0, rowCount - 1);
        string miner = _wallet?.Id ?? "miner";
        for (int i = 0; i < rowCount; i++)
        {
            Rect2 rect = GetLeftRowRect(content, i);
            bool active = i == selected;
            if (i == 0)
            {
                DrawRect(rect, active ? Highlight : RowBg);
                DrawRect(rect, active ? Green : DimBorder, false, 1f);
                DrawString(
                    font,
                    new Vector2(rect.Position.X + 4f, rect.Position.Y + 14f),
                    (active ? "▸ " : "  ") + "ДОБЫТЬ БЛОК · майнер " + miner,
                    HorizontalAlignment.Left,
                    rect.Size.X - 8f,
                    RowFont,
                    active ? Green : TextMain);
                continue;
            }

            string address = addresses[i - 1];
            DrawRowBackground(font, rect, active, "  ");
            long balance = _archicoin.GetBalance(address);
            long staked = _archicoin.GetStaked(address);
            string line = address + (staked > 0 ? " · стейк " + FormatArchi(staked) : string.Empty);
            DrawString(font, new Vector2(rect.Position.X + 4f, rect.Position.Y + 14f), FitShort(line, 24), HorizontalAlignment.Left, rect.Size.X - 72f, SmallFont, active ? Green : TextMain);
            DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + 14f), FormatArchi(balance), HorizontalAlignment.Right, rect.Size.X - 4f, SmallFont, Cyan);
        }

        float y = top + 10f;
        ArchicoinRules rules = _archicoin.Rules;
        DrawString(font, new Vector2(rightX, y), "СЕТЬ АРХИКОИНА", HorizontalAlignment.Left, -1f, RowFont, Cyan);
        y += 18f;
        DrawString(font, new Vector2(rightX, y), "Блоков: " + _archicoin.Blocks.Count.ToString(CultureInfo.InvariantCulture) + " · в пуле: " + _archicoin.Mempool.Count.ToString(CultureInfo.InvariantCulture), HorizontalAlignment.Left, -1f, SmallFont, TextMain);
        y += 16f;
        DrawString(font, new Vector2(rightX, y), "Добыто: " + FormatArchi(_archicoin.MintedMinor) + " из " + FormatArchi(rules.MaxSupplyMinor), HorizontalAlignment.Left, -1f, SmallFont, TextMain);
        y += 16f;
        DrawString(font, new Vector2(rightX, y), "Награда блока: " + FormatArchi(_archicoin.NextBlockRewardMinor) + " · халвинг: " + rules.HalvingIntervalBlocks.ToString(CultureInfo.InvariantCulture), HorizontalAlignment.Left, -1f, SmallFont, Yellow);
        y += 16f;
        DrawString(font, new Vector2(rightX, y), "В стейке: " + FormatArchi(_archicoin.TotalStakedMinor) + " · сложность: " + rules.MiningDifficultyBits.ToString(CultureInfo.InvariantCulture) + " бит", HorizontalAlignment.Left, -1f, SmallFont, TextDim);
        y += 16f;
        DrawString(font, new Vector2(rightX, y), "Хеш реестра: " + ShortHash(_archicoin.LedgerHash), HorizontalAlignment.Left, -1f, SmallFont, TextDim);
        y += 22f;
        DrawString(font, new Vector2(rightX, y), "ПОСЛЕДНИЕ БЛОКИ", HorizontalAlignment.Left, -1f, SmallFont, Cyan);
        y += 15f;
        int shown = 0;
        for (int i = _archicoin.Blocks.Count - 1; i >= 0 && shown < 5; i--)
        {
            ArchicoinBlock block = _archicoin.Blocks[i];
            string line = "#" + block.Index.ToString(CultureInfo.InvariantCulture) + " · " + FormatArchi(block.RewardMinor) + " · tx " + block.Transactions.Count.ToString(CultureInfo.InvariantCulture) + " · fees " + FormatArchi(block.FeesMinor);
            DrawString(font, new Vector2(rightX, y), FitShort(line, 52), HorizontalAlignment.Left, rightWidth, SmallFont, TextDim);
            y += 14f;
            shown++;
        }
    }

    private void DrawRowBackground(Font font, Rect2 rect, bool selected, string prefix)
    {
        _ = font;
        if (selected)
        {
            DrawRect(rect, Highlight);
            DrawRect(rect, Green, false, 1f);
        }
        else
        {
            DrawRect(rect, RowBg);
        }

        _ = prefix;
    }

    private string SectionTitle() => _tab switch
    {
        WalletTab => "БАЛАНСЫ И ЖУРНАЛ",
        RatesTab => "КУРСЫ ОБМЕНА",
        ExchangeTab => "ОБМЕН ВАЛЮТЫ",
        ArchicoinTab => "РЕЕСТР АРХИКОИНА",
        _ => string.Empty,
    };

    private string FooterHint() => _tab switch
    {
        WalletTab => "W/S — выбор · Q/E или 1–4 — вкладки · Esc/B — закрыть",
        RatesTab => "W/S — выбор · Q/E — вкладки · мышь: колесо — вкладки · Esc/B — закрыть",
        ExchangeTab => "W/S — строка · A/D — изменить валюту/сумму · Enter/A — обменять · Q/E — вкладки · Esc/B — закрыть",
        ArchicoinTab => "W/S — выбор · Enter/A — добыть блок · Q/E — вкладки · Esc/B — закрыть",
        _ => "Esc/B — закрыть",
    };

    private string BuildMarketLine()
    {
        string sandbox = _service is not null && _service.IsSandbox ? " · ПЕСОЧНИЦА" : string.Empty;
        if (_context is null)
        {
            return "РЫНОК НЕ ПОДКЛЮЧЁН" + sandbox;
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"СИСТЕМА {_context.SystemIndex} · {EconomyTitle(_context.Economy)} · {CurrencyCatalog.FactionTitle(_context.Faction)} · ДЕНЬ {_context.EpochDay}{sandbox}");
    }

    private Vector2 ViewportSize()
    {
        Vector2 size = Size;
        return size.X < 1f || size.Y < 1f ? new Vector2(640f, 480f) : size;
    }

    private static Rect2 GetPanelRect(Vector2 size)
        => new(PanelMarginX, PanelMarginY, size.X - (PanelMarginX * 2f), size.Y - (PanelMarginY * 2f));

    private static Rect2 GetTabRect(Rect2 panel, int index)
    {
        float innerWidth = panel.Size.X - (TabsPaddingX * 2f);
        float tabWidth = (innerWidth - (TabGap * (TabCount - 1))) / TabCount;
        return new Rect2(
            panel.Position.X + TabsPaddingX + (index * (tabWidth + TabGap)),
            panel.Position.Y + TabsTopOffset,
            tabWidth,
            TabHeight);
    }

    private static Rect2 GetContentRect(Rect2 panel)
        => new(
            panel.Position.X + ContentPaddingX,
            panel.Position.Y + ContentTopOffset,
            panel.Size.X - (ContentPaddingX * 2f),
            panel.Size.Y - ContentTopOffset - FooterFromBottom);

    private Rect2 GetLeftRowRect(Rect2 content, int index)
    {
        float leftWidth = content.Size.X * LeftSplitRatio;
        return new Rect2(
            content.Position.X,
            content.Position.Y + ContentPadTop + (index * RowHeight),
            leftWidth,
            RowHeight - 2f);
    }

    private static Rect2 GetAdjustRect(Rect2 content, int buttonIndex)
    {
        Rect2 row = new(
            content.Position.X,
            content.Position.Y + ContentPadTop + (2 * RowHeight),
            content.Size.X * LeftSplitRatio,
            RowHeight - 2f);
        float width = 22f;
        float x = buttonIndex == 0
            ? row.Position.X + row.Size.X - 52f
            : row.Position.X + row.Size.X - 27f;
        return new Rect2(x, row.Position.Y + 1f, width, row.Size.Y - 2f);
    }

    private int HitTestRow(Vector2 position)
    {
        int count = RowCount();
        if (count <= 0)
        {
            return -1;
        }

        Rect2 panel = GetPanelRect(ViewportSize());
        Rect2 content = GetContentRect(panel);
        for (int i = 0; i < count && i < MaxVisibleRows; i++)
        {
            if (GetLeftRowRect(content, i).Grow(1f).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private const int MaxVisibleRows = 11;

    private int RowCount() => _tab switch
    {
        WalletTab => WalletCurrencies().Count,
        RatesTab => Math.Min(RateRows().Count, MaxVisibleRows),
        ExchangeTab => 4,
        ArchicoinTab => ArchiAddresses().Count + 1,
        _ => 0,
    };

    private int CurrentSelection
    {
        get => _tab switch
        {
            WalletTab => _selectedWallet,
            RatesTab => _selectedRates,
            ExchangeTab => _selectedExchange,
            ArchicoinTab => _selectedArchicoin,
            _ => 0,
        };
        set
        {
            switch (_tab)
            {
                case WalletTab:
                    _selectedWallet = value;
                    break;
                case RatesTab:
                    _selectedRates = value;
                    break;
                case ExchangeTab:
                    _selectedExchange = value;
                    break;
                case ArchicoinTab:
                    _selectedArchicoin = value;
                    break;
            }
        }
    }

    private void ClampAllSelections()
    {
        _selectedWallet = Math.Clamp(_selectedWallet, 0, Math.Max(0, WalletCurrencies().Count - 1));
        _selectedRates = Math.Clamp(_selectedRates, 0, Math.Max(0, Math.Min(RateRows().Count, MaxVisibleRows) - 1));
        _selectedExchange = Math.Clamp(_selectedExchange, 0, 3);
        _selectedArchicoin = Math.Clamp(_selectedArchicoin, 0, Math.Max(0, ArchiAddresses().Count));
        ClampExchangeIndices();
    }

    private List<CurrencyDefinition> ConvertibleCurrencies()
    {
        var result = new List<CurrencyDefinition>();
        if (_catalog is null)
        {
            return result;
        }

        for (int i = 0; i < _catalog.Count; i++)
        {
            CurrencyDefinition definition = _catalog.Currencies[i];
            if (definition.IsConvertibleToCredits)
            {
                result.Add(definition);
            }
        }

        return result;
    }

    private List<CurrencyDefinition> WalletCurrencies()
    {
        var result = new List<CurrencyDefinition>();
        if (_catalog is null || _wallet is null)
        {
            return result;
        }

        for (int i = 0; i < _catalog.Count; i++)
        {
            CurrencyDefinition definition = _catalog.Currencies[i];
            if (_wallet.GetBalance(definition.Code) != 0L)
            {
                result.Add(definition);
            }
        }

        return result;
    }

    private List<string> ArchiAddresses()
    {
        var result = new List<string>();
        if (_archicoin is null)
        {
            return result;
        }

        foreach (KeyValuePair<string, long> pair in _archicoin.Balances)
        {
            if (pair.Value != 0 && result.Count < 5)
            {
                result.Add(pair.Key);
            }
        }

        foreach (KeyValuePair<string, long> pair in _archicoin.Staked)
        {
            if (pair.Value != 0 && result.Count < 6 && !result.Contains(pair.Key))
            {
                result.Add(pair.Key);
            }
        }

        return result;
    }

    private List<RateRow> RateRows()
    {
        var rows = new List<RateRow>();
        if (_catalog is null || _context is null)
        {
            return rows;
        }

        string baseCode = string.Empty;
        CurrencyDefinition? credits = _catalog.Find(CurrencyCatalog.CreditsCode);
        if (credits is not null && credits.IsConvertibleToCredits)
        {
            baseCode = credits.Code;
        }

        for (int i = 0; i < _catalog.Count && baseCode.Length == 0; i++)
        {
            if (_catalog.Currencies[i].IsConvertibleToCredits)
            {
                baseCode = _catalog.Currencies[i].Code;
            }
        }

        if (baseCode.Length == 0)
        {
            return rows;
        }

        for (int i = 0; i < _catalog.Count && rows.Count < MaxVisibleRows; i++)
        {
            CurrencyDefinition definition = _catalog.Currencies[i];
            if (!definition.IsConvertibleToCredits
                || string.Equals(definition.Code, baseCode, StringComparison.Ordinal))
            {
                continue;
            }

            CurrencyResult<ExchangeQuote> quote = ExchangeRateEngine.Quote(
                _catalog,
                baseCode,
                definition.Code,
                _context,
                _service?.TradeLinks,
                _service?.Rules,
                _service?.SandboxFlags ?? CurrencySandboxFlags.None);
            rows.Add(quote.Success && quote.Value is not null
                ? new RateRow(baseCode, definition.Code, quote.Value, string.Empty)
                : new RateRow(baseCode, definition.Code, null, quote.Message));
        }

        return rows;
    }

    private void ClampExchangeIndices()
    {
        List<CurrencyDefinition> currencies = ConvertibleCurrencies();
        if (currencies.Count == 0)
        {
            _exchangeFromIndex = 0;
            _exchangeToIndex = 0;
            return;
        }

        _exchangeFromIndex = ((_exchangeFromIndex % currencies.Count) + currencies.Count) % currencies.Count;
        _exchangeToIndex = ((_exchangeToIndex % currencies.Count) + currencies.Count) % currencies.Count;
        if (currencies.Count > 1 && _exchangeFromIndex == _exchangeToIndex)
        {
            _exchangeToIndex = (_exchangeToIndex + 1) % currencies.Count;
        }
    }

    private long DefaultExchangeAmount()
    {
        List<CurrencyDefinition> currencies = ConvertibleCurrencies();
        CurrencyDefinition? from = currencies.Count == 0 ? null : currencies[_exchangeFromIndex];
        long step = StepFor(from);
        long cap = ExchangeCap();
        long amount;
        try
        {
            amount = checked(step * 100L);
        }
        catch (OverflowException)
        {
            amount = cap;
        }

        return Math.Clamp(amount, step, Math.Max(step, cap));
    }

    private long ExchangeCap()
    {
        long cap = _service?.Rules.MaxExchangeMinor ?? CurrencyLimits.MaxAmountMinor;
        cap = Math.Min(cap, CurrencyLimits.MaxAmountMinor);
        return Math.Max(1L, cap);
    }

    private static long StepFor(CurrencyDefinition? definition)
    {
        int decimals = definition is null ? 2 : Math.Clamp(definition.Decimals, 0, CurrencyLimits.MaxDecimals);
        return (long)CurrencyMath.Pow10(decimals);
    }

    private void AdjustExchangeAmount(int direction)
    {
        List<CurrencyDefinition> currencies = ConvertibleCurrencies();
        CurrencyDefinition? from = currencies.Count == 0 ? null : currencies[_exchangeFromIndex];
        long step = StepFor(from);
        long cap = Math.Max(step, ExchangeCap());
        long current = Math.Clamp(_exchangeAmountMinor, step, cap);
        if (direction > 0)
        {
            current = current > cap - step ? cap : current + step;
        }
        else
        {
            current = current <= step ? step : current - step;
        }

        _exchangeAmountMinor = current;
    }

    private void CycleExchangeCurrency(int row, int direction)
    {
        List<CurrencyDefinition> currencies = ConvertibleCurrencies();
        if (currencies.Count <= 1)
        {
            return;
        }

        if (row == 0)
        {
            _exchangeFromIndex = ((_exchangeFromIndex + direction) % currencies.Count + currencies.Count) % currencies.Count;
            if (_exchangeFromIndex == _exchangeToIndex)
            {
                _exchangeToIndex = (_exchangeToIndex + 1) % currencies.Count;
            }

            _exchangeAmountMinor = DefaultExchangeAmount();
        }
        else if (row == 1)
        {
            _exchangeToIndex = ((_exchangeToIndex + direction) % currencies.Count + currencies.Count) % currencies.Count;
            if (_exchangeToIndex == _exchangeFromIndex)
            {
                _exchangeToIndex = (_exchangeToIndex + 1) % currencies.Count;
            }
        }
    }

    private ExchangePreview PreviewExchange()
    {
        List<CurrencyDefinition> currencies = ConvertibleCurrencies();
        if (_wallet is null || _catalog is null || _service is null || _context is null || currencies.Count == 0)
        {
            return new ExchangePreview(false, "Рынок или кошелёк не привязан.", null, 0L, 0L, 0L);
        }

        ClampExchangeIndices();
        CurrencyDefinition from = currencies[_exchangeFromIndex];
        CurrencyDefinition to = currencies[_exchangeToIndex];
        if (_wallet.IsSandbox != _service.IsSandbox)
        {
            return new ExchangePreview(false, "Режим кошелька и обменника не совпадает.", null, 0L, 0L, 0L);
        }

        if (string.Equals(from.Code, to.Code, StringComparison.Ordinal))
        {
            return new ExchangePreview(false, "Выберите разные валюты.", null, 0L, 0L, 0L);
        }

        if (_exchangeAmountMinor <= 0L)
        {
            return new ExchangePreview(false, "Сумма должна быть положительной.", null, 0L, 0L, 0L);
        }

        CurrencyResult<ExchangeQuote> quoteResult = ExchangeRateEngine.Quote(
            _catalog,
            from.Code,
            to.Code,
            _context,
            _service.TradeLinks,
            _service.Rules,
            _service.SandboxFlags);
        if (!quoteResult.Success || quoteResult.Value is null)
        {
            return new ExchangePreview(false, quoteResult.Message, null, 0L, 0L, 0L);
        }

        ExchangeQuote quote = quoteResult.Value;
        try
        {
            decimal majorFrom = CurrencyMath.MinorToMajor(_exchangeAmountMinor, from.Decimals);
            long gross = CurrencyMath.MajorToMinor(majorFrom * quote.EffectiveRate, to.Decimals);
            long fee = quote.FeeBps > 0 ? CurrencyMath.MulDivCeiling(gross, quote.FeeBps, 10000L) : 0L;
            long net = gross - fee;
            if (net <= 0L)
            {
                return new ExchangePreview(false, "Сумма слишком мала: комиссия съедает всё.", quote, Math.Max(0L, gross), fee, Math.Max(0L, net));
            }

            if (_exchangeAmountMinor > _service.Rules.MaxExchangeMinor)
            {
                return new ExchangePreview(false, "Сумма превышает лимит обмена.", quote, gross, fee, net);
            }

            if (_wallet.GetBalance(from.Code) < _exchangeAmountMinor)
            {
                return new ExchangePreview(false, "Недостаточно средств на кошельке.", quote, gross, fee, net);
            }

            return new ExchangePreview(true, string.Empty, quote, gross, fee, net);
        }
        catch (OverflowException)
        {
            return new ExchangePreview(false, "Переполнение при расчёте суммы.", quote, 0L, 0L, 0L);
        }
    }

    private void HandleKey(InputEventKey key)
    {
        if (key.Echo || !key.Pressed)
        {
            return;
        }

        Key code = key.PhysicalKeycode is Key.W or Key.A or Key.S or Key.D or Key.Q or Key.E
            ? key.PhysicalKeycode
            : key.Keycode;
        bool consumed = true;
        switch (code)
        {
            case Key.Escape:
                RequestClose();
                break;
            case Key.Tab:
                SetTab(_tab + (key.ShiftPressed ? -1 : 1));
                break;
            case Key.Pageup:
            case Key.Q:
                SetTab(_tab - 1);
                break;
            case Key.Pagedown:
            case Key.E:
                SetTab(_tab + 1);
                break;
            case Key.Key1:
                SetTab(WalletTab);
                break;
            case Key.Key2:
                SetTab(RatesTab);
                break;
            case Key.Key3:
                SetTab(ExchangeTab);
                break;
            case Key.Key4:
                SetTab(ArchicoinTab);
                break;
            case Key.W:
            case Key.Up:
                MoveSelection(-1);
                break;
            case Key.S:
            case Key.Down:
                MoveSelection(1);
                break;
            case Key.A:
            case Key.Left:
                Adjust(-1);
                break;
            case Key.D:
            case Key.Right:
                Adjust(1);
                break;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                Activate();
                break;
            default:
                consumed = false;
                break;
        }

        if (consumed)
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.A:
                Activate();
                break;
            case JoyButton.B:
                RequestClose();
                break;
            case JoyButton.X:
            case JoyButton.LeftShoulder:
                SetTab(_tab - 1);
                break;
            case JoyButton.Y:
            case JoyButton.RightShoulder:
                SetTab(_tab + 1);
                break;
            case JoyButton.DpadUp:
                MoveSelection(-1);
                break;
            case JoyButton.DpadDown:
                MoveSelection(1);
                break;
            case JoyButton.DpadLeft:
                Adjust(-1);
                break;
            case JoyButton.DpadRight:
                Adjust(1);
                break;
        }
    }

    private bool HandleJoyMotion(InputEventJoypadMotion motion)
    {
        const float Threshold = 0.6f;
        if (motion.Axis == JoyAxis.LeftX)
        {
            int state = motion.AxisValue > Threshold ? 1 : motion.AxisValue < -Threshold ? -1 : 0;
            if (state != _joyXState)
            {
                _joyXState = state;
                if (state != 0)
                {
                    Adjust(state);
                }

                return true;
            }

            return false;
        }

        if (motion.Axis == JoyAxis.LeftY)
        {
            int state = motion.AxisValue > Threshold ? 1 : motion.AxisValue < -Threshold ? -1 : 0;
            if (state != _joyYState)
            {
                _joyYState = state;
                if (state != 0)
                {
                    MoveSelection(state);
                }

                return true;
            }

            return false;
        }

        return false;
    }

    private void HandleMouseMotion(Vector2 position)
    {
        Vector2 size = ViewportSize();
        Rect2 panel = GetPanelRect(size);
        int hoveredTab = -1;
        for (int i = 0; i < TabCount; i++)
        {
            if (GetTabRect(panel, i).Grow(2f).HasPoint(position))
            {
                hoveredTab = i;
                break;
            }
        }

        bool changed = hoveredTab != _hoverTab;
        _hoverTab = hoveredTab;
        if (hoveredTab < 0)
        {
            int row = HitTestRow(position);
            if (row >= 0 && row != CurrentSelection)
            {
                CurrentSelection = row;
                changed = true;
            }
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (!button.Pressed)
        {
            return;
        }

        if (button.ButtonIndex == MouseButton.Right)
        {
            RequestClose();
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelUp)
        {
            SetTab(_tab - 1);
            return;
        }

        if (button.ButtonIndex == MouseButton.WheelDown)
        {
            SetTab(_tab + 1);
            return;
        }

        if (button.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        Vector2 size = ViewportSize();
        Rect2 panel = GetPanelRect(size);
        for (int i = 0; i < TabCount; i++)
        {
            if (GetTabRect(panel, i).Grow(2f).HasPoint(button.Position))
            {
                SetTab(i);
                return;
            }
        }

        if (_tab == ExchangeTab)
        {
            Rect2 content = GetContentRect(panel);
            if (GetAdjustRect(content, 0).Grow(2f).HasPoint(button.Position))
            {
                _selectedExchange = 2;
                Adjust(-1);
                QueueRedraw();
                return;
            }

            if (GetAdjustRect(content, 1).Grow(2f).HasPoint(button.Position))
            {
                _selectedExchange = 2;
                Adjust(1);
                QueueRedraw();
                return;
            }
        }

        int row = HitTestRow(button.Position);
        if (row < 0)
        {
            return;
        }

        CurrentSelection = row;
        if (_tab == ExchangeTab)
        {
            if (row == 0 || row == 1)
            {
                CycleExchangeCurrency(row, 1);
            }
            else if (row == 2)
            {
                Adjust(1);
            }
            else if (row == 3)
            {
                Activate();
            }
        }
        else if (_tab == ArchicoinTab && row == 0)
        {
            Activate();
        }

        QueueRedraw();
    }

    private void MoveSelection(int delta)
    {
        int count = RowCount();
        if (count <= 0)
        {
            return;
        }

        int current = CurrentSelection;
        int next = ((current + delta) % count + count) % count;
        CurrentSelection = next;
        QueueRedraw();
    }

    private void Adjust(int direction)
    {
        if (_tab != ExchangeTab)
        {
            return;
        }

        int selected = Math.Clamp(_selectedExchange, 0, 3);
        if (selected == 0 || selected == 1)
        {
            CycleExchangeCurrency(selected, direction);
        }
        else if (selected == 2)
        {
            AdjustExchangeAmount(direction);
        }

        QueueRedraw();
    }

    private void Activate()
    {
        if (_tab == ExchangeTab)
        {
            int selected = Math.Clamp(_selectedExchange, 0, 3);
            if (selected == 0 || selected == 1)
            {
                CycleExchangeCurrency(selected, 1);
            }
            else if (selected == 2)
            {
                AdjustExchangeAmount(1);
            }
            else if (selected == 3)
            {
                RaiseExchange();
            }

            QueueRedraw();
            return;
        }

        if (_tab == ArchicoinTab && Math.Clamp(_selectedArchicoin, 0, int.MaxValue) == 0)
        {
            ArchicoinMineRequested?.Invoke(_wallet?.Id ?? "miner");
        }
    }

    private void RaiseExchange()
    {
        ExchangePreview preview = PreviewExchange();
        if (!preview.Ok)
        {
            return;
        }

        List<CurrencyDefinition> currencies = ConvertibleCurrencies();
        if (currencies.Count == 0)
        {
            return;
        }

        ClampExchangeIndices();
        ExchangeRequested?.Invoke(currencies[_exchangeFromIndex].Code, currencies[_exchangeToIndex].Code, _exchangeAmountMinor);
    }

    private void RequestClose()
    {
        Close();
        Closed?.Invoke();
    }

    private static string FormatRate(decimal value)
    {
        string format = value >= 1000m ? "0.##" : "0.########";
        return value.ToString(format, CultureInfo.InvariantCulture);
    }

    private static string FormatArchi(long minor)
        => CurrencyMath.MinorToMajor(minor, 8).ToString("0.########", CultureInfo.InvariantCulture) + " AC";

    private static string ShortHash(string? hash)
    {
        if (string.IsNullOrEmpty(hash))
        {
            return "—";
        }

        return hash!.Length <= 16 ? hash : hash[..16] + "…";
    }

    private static string FitShort(string text, int maxChars)
        => text.Length <= maxChars ? text : text[..Math.Max(0, maxChars - 1)] + "…";

    private static string KindTitle(WalletLedgerEntryKind kind) => kind switch
    {
        WalletLedgerEntryKind.Genesis => "генезис",
        WalletLedgerEntryKind.Grant => "начисление",
        WalletLedgerEntryKind.Exchange => "обмен",
        WalletLedgerEntryKind.TransferOut => "перевод исх.",
        WalletLedgerEntryKind.TransferIn => "перевод вх.",
        WalletLedgerEntryKind.SandboxGrant => "песочница",
        _ => kind.ToString(),
    };

    private static string EconomyTitle(EconomyType economy) => economy switch
    {
        EconomyType.Agricultural => "аграрная",
        EconomyType.Industrial => "индустриальная",
        EconomyType.Technocratic => "технократическая",
        EconomyType.Religious => "религиозная",
        EconomyType.Military => "военная",
        EconomyType.Pirate => "пиратская",
        _ => economy.ToString(),
    };
}
