using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>Режим сортировки/фильтра рынка (циклически переключается клавишами F / Tab / RB).</summary>
public enum MarketSortMode
{
    /// <summary>По названию товара (каталожный алфавит).</summary>
    Name,

    /// <summary>По цене покупки (дешевле сверху).</summary>
    BuyPrice,

    /// <summary>По цене продажи (дороже сверху).</summary>
    SellPrice,

    /// <summary>По запасу на станции (больше сверху).</summary>
    Stock,

    /// <summary>По разнице «продажа − покупка» за единицу (выгоднее сверху).</summary>
    Profit,

    /// <summary>Только товары «Снабжения» (активный контракт и предложения доски); если их нет — все по имени.</summary>
    Contract,
}

/// <summary>
/// Экран торговли на станции в духе Elite: таблица товаров с ценами покупки/продажи,
/// запасом, вашим трюмом, выбором количества x1/x10/макс, сортировкой/фильтром и прогнозом сделки.
/// </summary>
/// <remarks>
/// <para>
/// Рисуется в 2D поверх вида полёта. Данные берутся из <see cref="Snapshot"/> (котировки рынка,
/// трюм, лимит <c>TradeCargoCapacity</c>, смена, активный контракт и последнее уведомление ядра).
/// Выбор товара, количества и сортировки меняет вид полёта через методы панели
/// (<see cref="MoveSelection"/>, <see cref="CycleQuantity"/>, <see cref="CycleSort"/>), а команды
/// покупки/продажи отправляются с количеством из <see cref="BuyQuantityForCommand"/> /
/// <see cref="SellQuantityForCommand"/> (ядро уже поддерживает частичные сделки и отказы).
/// </para>
/// <para>
/// Макет рассчитан на 640×480: заголовок, строка сортировки/количества, 17 строк (или меньше
/// в режиме «Контракт»), блок прогноза на 3 строки (кредиты/трюм/запас после сделки, прибыль
/// на единицу, предупреждения «трюм полон»/«не хватает кредитов», прогресс «Снабжения») и
/// строка последнего уведомления ядра. Выбор количества сбрасывается на x1 при смене товара
/// или сортировки/фильтра.
/// </para>
/// <para>
/// Мышь (через <see cref="_GuiInput"/> панели): наведение/клик по строке выбирают товар,
/// колесо двигает выбор по списку. Покупка/продажа и закрытие по-прежнему обрабатываются
/// видом полёта (<c>SystemFlightView</c>), который владеет командами ядра.
/// </para>
/// </remarks>
public partial class MarketPanel : Control, IUiHandTarget
{
    /// <summary>Количество вариантов в селекторе количества (x1 / x10 / макс).</summary>
    public const int QuantityPresetCount = 3;

    /// <summary>Индекс пресета «x1».</summary>
    public const int QuantityPresetOne = 0;

    /// <summary>Индекс пресета «x10».</summary>
    public const int QuantityPresetTen = 1;

    /// <summary>Индекс пресета «макс».</summary>
    public const int QuantityPresetMax = 2;

    /// <summary>Индекс выбранного товара (идентификатор товара в каталоге/котировках).</summary>
    public int Selected;

    /// <summary>Текущий снимок симуляции (содержит котировки рынка, трюм, смену и уведомления).</summary>
    public SimulationSnapshot? Snapshot;

    /// <summary>Текущий режим сортировки/фильтра рынка.</summary>
    public MarketSortMode SortMode { get; private set; } = MarketSortMode.Name;

    /// <summary>Индекс выбранного пресета количества (0 — x1, 1 — x10, 2 — макс).</summary>
    public int QuantityPresetIndex { get; private set; } = QuantityPresetOne;

    private const float PanelX = 20f;
    private const float PanelY = 4f;
    private const float PanelW = 600f;
    private const float PanelH = 472f;
    private const float RowStartOffset = 92f;
    private const float RowHeight = 19f;
    private const float ForecastTop = 404f;
    private const float ForecastHeight = 52f;
    private const float HintsBaseline = 468f;
    private const int TitleFont = 15;
    private const int InfoFont = 11;
    private const int HeaderFont = 10;
    private const int RowFont = 12;
    private const int SmallFont = 10;

    private const float NameX = 14f;
    private const float BuyX = 264f;
    private const float SellX = 334f;
    private const float StockX = 404f;
    private const float OwnedX = 474f;
    private const float NumColumnW = 58f;
    private const float OwnedColumnW = 104f;

    /// <summary>
    /// Подготавливает панель к открытию: сбрасывает количество на x1 и при необходимости
    /// выбирает товар (например, из «Снабжения» на доске контрактов), гарантируя его видимость.
    /// </summary>
    /// <param name="commodityId">Идентификатор товара для предвыбора; -1 — оставить/сбросить на первый.</param>
    public void PrepareForOpen(int commodityId = -1)
    {
        QuantityPresetIndex = QuantityPresetOne;
        if (commodityId >= 0 && SortMode == MarketSortMode.Contract && Snapshot is { } snapshot
            && !IsContractCommodity(snapshot, commodityId))
        {
            // Предвыбранный товар (например, из доски) должен быть виден даже в фильтре «Контракт».
            SortMode = MarketSortMode.Name;
        }

        Selected = commodityId >= 0 ? commodityId : 0;
        EnsureSelectionValid();
    }

    /// <summary>Циклически меняет выбранное количество (x1 → x10 → макс → x1).</summary>
    /// <param name="delta">Направление (+1 вправо/вперёд, -1 влево/назад).</param>
    public void CycleQuantity(int delta)
    {
        int count = QuantityPresetCount;
        QuantityPresetIndex = ((QuantityPresetIndex + delta) % count + count) % count;
    }

    /// <summary>Циклически переключает сортировку/фильтр и сбрасывает количество на x1.</summary>
    /// <param name="delta">Направление (+1 вперёд, -1 назад).</param>
    public void CycleSort(int delta)
    {
        int count = Enum.GetValues<MarketSortMode>().Length;
        int next = ((int)SortMode + delta) % count;
        if (next < 0)
        {
            next += count;
        }

        SortMode = (MarketSortMode)next;
        QuantityPresetIndex = QuantityPresetOne;
        EnsureSelectionValid();
    }

    /// <summary>Перемещает выбор по видимому (отсортированному/отфильтрованному) списку товаров.</summary>
    /// <param name="delta">Шаг выбора (-1 вверх, +1 вниз).</param>
    public void MoveSelection(int delta)
    {
        if (Snapshot is not { } snapshot)
        {
            return;
        }

        List<CommodityQuote> visible = BuildVisible(snapshot);
        if (visible.Count == 0)
        {
            return;
        }

        int index = IndexOfCommodity(visible, Selected);
        if (index < 0)
        {
            Selected = visible[0].CommodityId;
            QuantityPresetIndex = QuantityPresetOne;
            return;
        }

        int next = Math.Clamp(index + delta, 0, visible.Count - 1);
        if (next != index)
        {
            Selected = visible[next].CommodityId;
            // Смена товара сбрасывает выбранное количество, чтобы x10 не «унаследовался» случайно.
            QuantityPresetIndex = QuantityPresetOne;
        }
    }

    /// <summary>Количество для команды покупки выбранного товара с учётом пресета (x1/x10/макс).</summary>
    /// <returns>Положительное количество; для «макс» при нулевой доступности возвращает 1, чтобы ядро дало точный отказ.</returns>
    public int BuyQuantityForCommand()
    {
        if (Snapshot is not { } snapshot)
        {
            return QuantityPresetIndex == QuantityPresetTen ? 10 : 1;
        }

        EnsureSelectionValid(snapshot);
        CommodityQuote? quote = FindQuote(snapshot, Selected);
        if (quote is null)
        {
            return 1;
        }

        if (QuantityPresetIndex == QuantityPresetMax)
        {
            return Math.Max(1, MaxBuyQuantity(snapshot, quote));
        }

        return QuantityPresetIndex == QuantityPresetTen ? 10 : 1;
    }

    /// <summary>Количество для команды продажи выбранного товара с учётом пресета (x1/x10/макс).</summary>
    /// <returns>Положительное количество; для «макс» при пустом трюме возвращает 1, чтобы ядро дало отказ.</returns>
    public int SellQuantityForCommand()
    {
        if (Snapshot is not { } snapshot)
        {
            return QuantityPresetIndex == QuantityPresetTen ? 10 : 1;
        }

        EnsureSelectionValid(snapshot);
        CommodityQuote? quote = FindQuote(snapshot, Selected);
        if (quote is null)
        {
            return 1;
        }

        if (QuantityPresetIndex == QuantityPresetMax)
        {
            int owned = snapshot.TradeCargo.GetValueOrDefault(quote.CommodityId);
            return Math.Max(1, owned);
        }

        return QuantityPresetIndex == QuantityPresetTen ? 10 : 1;
    }

    /// <summary>Возвращает текстовую подпись текущего пресета количества (x1 / x10 / МАКС).</summary>
    public string QuantityPresetLabel => QuantityPresetIndex switch
    {
        QuantityPresetTen => "x10",
        QuantityPresetMax => "МАКС",
        _ => "x1",
    };

    /// <summary>Возвращает подпись текущего режима сортировки для строки состояния.</summary>
    public string SortModeLabel => SortMode switch
    {
        MarketSortMode.BuyPrice => "Покупка ↑",
        MarketSortMode.SellPrice => "Продажа ↓",
        MarketSortMode.Stock => "Запас ↓",
        MarketSortMode.Profit => "Прибыль/ед ↓",
        MarketSortMode.Contract => "Контракт ★",
        _ => "Имя",
    };

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Рынок — панель кадра 640×480: при Expand/масштабе UI кадр центрируется.
        UiDesignFrame.Apply(this);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (Snapshot is not { } snapshot)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (motion.Relative.LengthSquared() > 0.01f)
                {
                    SelectByPointer(snapshot, motion.Position);
                }

                break;

            case InputEventMouseButton { Pressed: true } button:
                if (button.ButtonIndex == MouseButton.Left)
                {
                    SelectByPointer(snapshot, button.Position);
                    AcceptEvent();
                }
                else if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    MoveSelection(1);
                    AcceptEvent();
                }
                else if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    MoveSelection(-1);
                    AcceptEvent();
                }

                break;
        }
    }

    private void SelectByPointer(SimulationSnapshot snapshot, Vector2 position)
    {
        int index = HitTestRow(snapshot, position);
        if (index < 0)
        {
            return;
        }

        List<CommodityQuote> visible = BuildVisible(snapshot);
        int commodityId = visible[index].CommodityId;
        if (commodityId == Selected)
        {
            return;
        }

        Selected = commodityId;
        QuantityPresetIndex = QuantityPresetOne;
    }

    /// <summary>Возвращает индекс строки товара под указателем или −1.</summary>
    private int HitTestRow(SimulationSnapshot snapshot, Vector2 position)
    {
        List<CommodityQuote> visible = BuildVisible(snapshot);
        if (visible.Count == 0)
        {
            return -1;
        }

        float hitTop = PanelY + RowStartOffset - 13f;
        if (position.X < PanelX + 8f || position.X > PanelX + PanelW - 8f || position.Y < hitTop)
        {
            return -1;
        }

        int index = (int)MathF.Floor((position.Y - hitTop) / RowHeight);
        return index >= 0 && index < visible.Count ? index : -1;
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!Visible || Snapshot is not { } snapshot)
        {
            return false;
        }

        // Кликабельны только строки товаров: шапка, футер и подсказки — стрелка.
        return HitTestRow(snapshot, localPosition) >= 0;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? s = Snapshot;
        if (s is null)
        {
            return;
        }

        Font font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, size), RunUiFormat.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, RunUiFormat.PanelBg);
        DrawRect(panel, RunUiFormat.Green, false, 2f);
        DrawRect(panel, RunUiFormat.WithAlpha(RunUiFormat.Cyan, 0.55f), false, 1f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            RunUiFormat.DimBorder,
            false,
            1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;

        // Заголовок: станция слева, кредиты справа.
        string station = string.IsNullOrEmpty(s.StationName) ? "—" : s.StationName;
        string title = RunUiFormat.FitSingleLine(font, $"РЫНОК · СТАНЦИЯ «{station}»", w - 190f, TitleFont);
        DrawString(font, new Vector2(x + 16f, y + 23f), title, HorizontalAlignment.Left, -1f, TitleFont, RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(x + w - 174f, y + 23f),
            $"Кредиты: {QuickWinUi.Int(s.Credits)}",
            HorizontalAlignment.Right,
            158f,
            13,
            RunUiFormat.Cyan);

        // Строка смены и трюма: квота/таймер слева, занятость трюма и полоса заполнения справа.
        int used = CargoUsed(s);
        int capacity = s.TradeCargoCapacity;
        int freeCapacity = Math.Max(0, capacity - used);
        string runInfo =
            $"СМЕНА {s.Run.RunIndex + 1} · КВОТА {QuickWinUi.Int(s.Run.EarnedCredits)} / {QuickWinUi.Int(s.Run.QuotaCredits)} кр"
            + $" · ДО КОНЦА {RunUiFormat.Time(s.Run.TimeRemainingSeconds)}";
        DrawString(
            font,
            new Vector2(x + 16f, y + 38f),
            RunUiFormat.FitSingleLine(font, runInfo, w - 190f, InfoFont),
            HorizontalAlignment.Left,
            -1f,
            InfoFont,
            RunUiFormat.TextDim);
        bool cargoFull = used >= capacity && capacity > 0;
        bool cargoAlmostFull = capacity > 0 && !cargoFull && freeCapacity <= Math.Max(1, capacity / 10);
        Color cargoColor = cargoFull ? RunUiFormat.Red : cargoAlmostFull ? RunUiFormat.Yellow : RunUiFormat.Cyan;
        string cargoInfo = cargoFull
            ? $"ТРЮМ {used} / {capacity} (ПОЛОН)"
            : $"ТРЮМ {used} / {capacity} · свободно {freeCapacity}";
        DrawString(
            font,
            new Vector2(x + w - 214f, y + 38f),
            cargoInfo,
            HorizontalAlignment.Right,
            198f,
            InfoFont,
            cargoColor);
        const float cargoBarW = 158f;
        const float cargoBarH = 4f;
        var cargoBar = new Rect2(x + w - 174f, y + 42f, cargoBarW, cargoBarH);
        DrawRect(cargoBar, new Color(0f, 0f, 0f, 0.65f));
        float cargoFrac = capacity > 0 ? Math.Clamp((float)used / capacity, 0f, 1f) : 1f;
        if (cargoFrac > 0f)
        {
            DrawRect(new Rect2(cargoBar.Position.X + 1f, cargoBar.Position.Y + 1f, (cargoBarW - 2f) * cargoFrac, cargoBarH - 2f), cargoColor);
        }

        DrawLine(new Vector2(x + 12f, y + 49f), new Vector2(x + w - 12f, y + 49f), RunUiFormat.DimBorder, 1f);

        EnsureSelectionValid(s);
        List<CommodityQuote> visible = BuildVisible(s);
        CommodityQuote? selectedQuote = FindQuote(s, Selected);

        // Строка сортировки/количества: слева режим и счётчик, справа селектор количества.
        string sortInfo = $"Сортировка: {SortModeLabel} (F/Tab) · показано {visible.Count} из {s.Market.Count}";
        DrawString(
            font,
            new Vector2(x + 16f, y + 62f),
            RunUiFormat.FitSingleLine(font, sortInfo, (w * 0.5f) + 20f, InfoFont),
            HorizontalAlignment.Left,
            -1f,
            InfoFont,
            RunUiFormat.Cyan);
        string quantityLabel = $"КОЛ-ВО: ◀ {QuantityPresetLabel} ▶";
        DrawString(
            font,
            new Vector2(x + w - 214f, y + 62f),
            quantityLabel,
            HorizontalAlignment.Right,
            198f,
            InfoFont,
            RunUiFormat.Green);

        // Шапка таблицы.
        float headerY = y + 77f;
        DrawString(font, new Vector2(x + NameX, headerY), "Товар", HorizontalAlignment.Left, -1f, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + BuyX, headerY), "Покупка", HorizontalAlignment.Right, NumColumnW, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + SellX, headerY), "Продажа", HorizontalAlignment.Right, NumColumnW, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + StockX, headerY), "Запас", HorizontalAlignment.Right, NumColumnW, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + OwnedX, headerY), "В трюме", HorizontalAlignment.Right, OwnedColumnW, HeaderFont, RunUiFormat.TextDim);

        // Строки товаров (отсортированные/отфильтрованные; Selected всегда указывает на товар каталога).
        float rowY = y + RowStartOffset;
        for (int i = 0; i < visible.Count; i++)
        {
            CommodityQuote q = visible[i];
            float ry = rowY + (i * RowHeight);
            bool selected = q.CommodityId == Selected;
            if (selected)
            {
                DrawRect(new Rect2(x + 8f, ry - 13f, w - 16f, RowHeight), RunUiFormat.Highlight);
                DrawRect(new Rect2(x + 8f, ry - 13f, 3f, RowHeight), RunUiFormat.Green);
            }

            bool contractItem = IsContractCommodity(s, q.CommodityId);
            Color col = selected ? RunUiFormat.Green : contractItem ? RunUiFormat.Cyan : RunUiFormat.TextMain;
            int owned = s.TradeCargo.GetValueOrDefault(q.CommodityId);
            string displayName = contractItem ? "★ " + q.Name : q.Name;
            string name = RunUiFormat.FitSingleLine(font, $"{displayName} ({q.Unit})", 238f, RowFont);
            DrawString(font, new Vector2(x + NameX, ry), name, HorizontalAlignment.Left, -1f, RowFont, col);
            DrawString(font, new Vector2(x + BuyX, ry), $"{q.BuyPrice}", HorizontalAlignment.Right, NumColumnW, RowFont, col);
            DrawString(font, new Vector2(x + SellX, ry), $"{q.SellPrice}", HorizontalAlignment.Right, NumColumnW, RowFont, col);
            DrawString(font, new Vector2(x + StockX, ry), $"{q.Stock}", HorizontalAlignment.Right, NumColumnW, RowFont, col);
            DrawString(
                font,
                new Vector2(x + OwnedX, ry),
                $"{owned}",
                HorizontalAlignment.Right,
                OwnedColumnW,
                RowFont,
                owned > 0 ? RunUiFormat.Cyan : col);
        }

        if (visible.Count == 0)
        {
            DrawString(
                font,
                new Vector2(x + NameX, rowY + 12f),
                "Рынок пуст: на станции нет котировок.",
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                RunUiFormat.TextDim);
        }
        else if (SortMode == MarketSortMode.Contract && visible.Count < s.Market.Count)
        {
            float hintY = rowY + (visible.Count * RowHeight) + 3f;
            DrawString(
                font,
                new Vector2(x + NameX, hintY),
                RunUiFormat.FitSingleLine(
                    font,
                    "Фильтр «Контракт ★»: только товары «Снабжения» · F/Tab — показать все",
                    w - (NameX * 2f),
                    SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                RunUiFormat.TextDim);
        }

        // Блок прогноза сделки: 3 строки (покупка, продажа/прибыль, контракт/предупреждение) + уведомление ядра.
        float boxX = x + 12f;
        float boxY = y + ForecastTop;
        float boxW = w - 24f;
        DrawRect(new Rect2(boxX, boxY, boxW, ForecastHeight), new Color(0.02f, 0.03f, 0.05f, 0.88f));
        DrawRect(new Rect2(boxX, boxY, boxW, ForecastHeight), RunUiFormat.DimBorder, false, 1f);

        if (selectedQuote is { } quote)
        {
            DrawForecast(font, s, quote, boxX, boxY, boxW, used, capacity, freeCapacity);
        }
        else
        {
            DrawString(
                font,
                new Vector2(boxX + 10f, boxY + 16f),
                "Выберите товар в списке.",
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                RunUiFormat.TextDim);
        }

        DrawString(
            font,
            new Vector2(x + 15f, y + HintsBaseline),
            RunUiFormat.FitSingleLine(font, QuickWinUi.MarketHint(), w - 30f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private void DrawForecast(
        Font font,
        SimulationSnapshot s,
        CommodityQuote q,
        float boxX,
        float boxY,
        float boxW,
        int used,
        int capacity,
        int freeCapacity)
    {
        int preset = QuantityPresetIndex;
        int owned = s.TradeCargo.GetValueOrDefault(q.CommodityId);
        int affordable = q.BuyPrice > 0
            ? (int)Math.Min(int.MaxValue, Math.Floor((s.Credits + 1e-9) / q.BuyPrice))
            : int.MaxValue;
        int maxBuy = MaxBuyQuantity(s, q);
        int buyWanted = preset == QuantityPresetOne ? 1 : preset == QuantityPresetTen ? 10 : maxBuy;
        int buyActual = preset == QuantityPresetMax ? maxBuy : Math.Min(buyWanted, maxBuy);
        long buyCost = (long)q.BuyPrice * buyActual;
        double creditsAfterBuy = s.Credits - buyCost;
        int cargoAfterBuy = used + buyActual;
        int stockAfterBuy = Math.Max(0, q.Stock - buyActual);

        int sellWanted = preset == QuantityPresetOne ? 1 : preset == QuantityPresetTen ? 10 : owned;
        int sellActual = Math.Min(Math.Max(0, sellWanted), owned);
        long sellRevenue = (long)q.SellPrice * sellActual;
        double creditsAfterSell = s.Credits + sellRevenue;
        int cargoAfterSell = used - sellActual;
        int spread = q.SellPrice - q.BuyPrice;

        // Строка 1: прогноз покупки (кредиты, трюм, запас после).
        string buyQty = preset == QuantityPresetMax ? "МАКС" : preset == QuantityPresetTen ? "x10" : "x1";
        string buyCount = preset != QuantityPresetMax && buyActual < buyWanted
            ? $"{buyActual} из {buyWanted}"
            : $"{buyActual}";
        string buyLine =
            $"Купить {buyQty}: {buyCount}×{q.BuyPrice}={QuickWinUi.Int(buyCost)} кр → кредиты {QuickWinUi.Int(s.Credits)}→{QuickWinUi.Int(creditsAfterBuy)}"
            + $" · трюм {used}/{capacity}→{cargoAfterBuy}/{capacity} · запас {q.Stock}→{stockAfterBuy}";
        bool hasActiveSupply = TryGetSupplyRequirement(s, q.CommodityId, out int need, out int have, out bool active);
        if (hasActiveSupply && active)
        {
            buyLine = $"★ {have}/{need} · " + buyLine;
        }

        DrawString(
            font,
            new Vector2(boxX + 8f, boxY + 13f),
            RunUiFormat.FitSingleLine(font, buyLine, boxW - 16f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextMain);

        // Строка 2: прогноз продажи (выручка, кредиты, трюм) и прибыль/разница на единицу.
        string sellQty = preset == QuantityPresetMax ? "МАКС" : preset == QuantityPresetTen ? "x10" : "x1";
        string sellCount = preset != QuantityPresetMax && sellActual < sellWanted
            ? $"{sellActual} из {sellWanted}"
            : $"{sellActual}";
        string spreadText = spread >= 0
            ? "+" + spread.ToString(CultureInfo.InvariantCulture)
            : spread.ToString(CultureInfo.InvariantCulture);
        string sellLine =
            $"Продать {sellQty}: {sellCount}×{q.SellPrice}=+{QuickWinUi.Int(sellRevenue)} кр → кредиты {QuickWinUi.Int(s.Credits)}→{QuickWinUi.Int(creditsAfterSell)}"
            + $" · трюм {used}→{cargoAfterSell} · разница/ед {spreadText} кр";
        DrawString(
            font,
            new Vector2(boxX + 8f, boxY + 25f),
            RunUiFormat.FitSingleLine(font, sellLine, boxW - 16f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Cyan);

        // Строка 3: предупреждение о лимитах или строка контракта «Снабжение».
        (string status, Color statusColor) = BuildDealStatus(s, q, preset, buyWanted, buyActual, maxBuy, freeCapacity, owned, hasActiveSupply, need, have, active);
        DrawString(
            font,
            new Vector2(boxX + 8f, boxY + 37f),
            RunUiFormat.FitSingleLine(font, status, boxW - 16f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            statusColor);

        // Строка 4: последнее уведомление ядра (если есть) — всегда видно внизу блока.
        if (s.Notices.Count > 0)
        {
            SimulationNotice notice = s.Notices[^1];
            DrawString(
                font,
                new Vector2(boxX + 8f, boxY + 49f),
                RunUiFormat.FitSingleLine(font, "▸ " + notice.Text, boxW - 16f, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                RunUiFormat.NoticeColor(notice.Kind));
        }
    }

    private static (string Text, Color Color) BuildDealStatus(
        SimulationSnapshot s,
        CommodityQuote q,
        int preset,
        int buyWanted,
        int buyActual,
        int maxBuy,
        int freeCapacity,
        int owned,
        bool hasSupply,
        int need,
        int have,
        bool activeSupply)
    {
        if (q.Stock <= 0)
        {
            return ($"⚠ НЕТ В НАЛИЧИИ: «{q.Name}» закончился на станции.", RunUiFormat.Red);
        }

        if (freeCapacity <= 0)
        {
            return ($"⚠ ТРЮМ ПОЛОН: {CargoUsed(s)} / {s.TradeCargoCapacity} ед. — продайте товар или смените товар.", RunUiFormat.Red);
        }

        int affordable = q.BuyPrice > 0
            ? (int)Math.Min(int.MaxValue, Math.Floor((s.Credits + 1e-9) / q.BuyPrice))
            : int.MaxValue;
        if (preset == QuantityPresetMax && maxBuy <= 0 && affordable <= 0 && q.BuyPrice > 0)
        {
            return ($"⚠ НЕ ХВАТАЕТ КРЕДИТОВ: на 1 ед. нужно {q.BuyPrice} кр., есть {QuickWinUi.Int(s.Credits)}.", RunUiFormat.Red);
        }

        if (preset != QuantityPresetMax && buyActual <= 0 && q.BuyPrice > 0)
        {
            long needCredits = (long)q.BuyPrice * buyWanted;
            return ($"⚠ НЕ ХВАТАЕТ КРЕДИТОВ: нужно {QuickWinUi.Int(needCredits)} кр., есть {QuickWinUi.Int(s.Credits)}.", RunUiFormat.Red);
        }

        if (preset != QuantityPresetMax && buyActual < buyWanted)
        {
            long needCredits = (long)q.BuyPrice * buyWanted;
            if (affordable < buyWanted && q.Stock >= buyWanted && freeCapacity >= buyWanted)
            {
                return (
                    $"⚠ НЕ ХВАТАЕТ КРЕДИТОВ на {buyWanted} ед.: нужно {QuickWinUi.Int(needCredits)} кр., есть {QuickWinUi.Int(s.Credits)} — хватит на {buyActual}.",
                    RunUiFormat.Yellow);
            }

            if (freeCapacity < buyWanted && q.Stock >= buyWanted && affordable >= buyWanted)
            {
                return ($"⚠ ТРЮМ ПОЛОН: свободно {freeCapacity} ед. — войдёт {buyActual} из {buyWanted}.", RunUiFormat.Yellow);
            }

            if (q.Stock < buyWanted && freeCapacity >= buyWanted && affordable >= buyWanted)
            {
                return ($"⚠ НА СТАНЦИИ ОСТАЛОСЬ {q.Stock} ед. — войдёт {buyActual} из {buyWanted}.", RunUiFormat.Yellow);
            }

            return (
                $"⚠ ЧАСТИЧНО: войдёт {buyActual} из {buyWanted} (свободно {freeCapacity} ед., запас {q.Stock}, кредитов хватит на {affordable} ед.).",
                RunUiFormat.Yellow);
        }

        if (hasSupply)
        {
            int remaining = Math.Max(0, need - have);
            if (remaining <= 0)
            {
                return ($"★ Контракт «Снабжение»: в трюме {have}/{need} — норма готова, летите на планету.", RunUiFormat.Green);
            }

            long cost = (long)remaining * q.BuyPrice;
            string prefix = activeSupply ? "★ Контракт" : "★ Контракт на доске";
            return ($"{prefix}: в трюме {have}/{need} · докупить {remaining} ед. ≈ {QuickWinUi.Int(cost)} кр.", RunUiFormat.Cyan);
        }

        if (preset == QuantityPresetMax)
        {
            return ($"✓ Максимум сейчас: купить {maxBuy} ед. за {QuickWinUi.Int((long)maxBuy * q.BuyPrice)} кр. · продать {owned} ед.", RunUiFormat.Green);
        }

        if (owned > 0 && preset == QuantityPresetTen && owned < 10)
        {
            return ($"i В трюме {owned} ед. — продастся {Math.Min(owned, 10)} из 10.", RunUiFormat.Yellow);
        }

        return ("✓ Сделка возможна: лимиты трюма, кредитов и запаса соблюдены.", RunUiFormat.Green);
    }

    private int MaxBuyQuantity(SimulationSnapshot s, CommodityQuote q)
    {
        int used = CargoUsed(s);
        int freeCapacity = Math.Max(0, s.TradeCargoCapacity - used);
        int affordable = q.BuyPrice > 0
            ? (int)Math.Min(int.MaxValue, Math.Floor((s.Credits + 1e-9) / q.BuyPrice))
            : int.MaxValue;
        return Math.Max(0, Math.Min(q.Stock, Math.Min(freeCapacity, affordable)));
    }

    private static int CargoUsed(SimulationSnapshot s)
    {
        int used = 0;
        foreach (int count in s.TradeCargo.Values)
        {
            used += count;
        }

        return used;
    }

    private void EnsureSelectionValid()
    {
        if (Snapshot is { } snapshot)
        {
            EnsureSelectionValid(snapshot);
        }
    }

    private void EnsureSelectionValid(SimulationSnapshot s)
    {
        List<CommodityQuote> visible = BuildVisible(s);
        if (visible.Count == 0)
        {
            return;
        }

        if (IndexOfCommodity(visible, Selected) < 0)
        {
            Selected = visible[0].CommodityId;
        }
    }

    private static int IndexOfCommodity(List<CommodityQuote> list, int commodityId)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].CommodityId == commodityId)
            {
                return i;
            }
        }

        return -1;
    }

    private static CommodityQuote? FindQuote(SimulationSnapshot s, int commodityId)
    {
        for (int i = 0; i < s.Market.Count; i++)
        {
            if (s.Market[i].CommodityId == commodityId)
            {
                return s.Market[i];
            }
        }

        return commodityId >= 0 && commodityId < s.Market.Count ? s.Market[commodityId] : null;
    }

    private List<CommodityQuote> BuildVisible(SimulationSnapshot s)
    {
        var list = new List<CommodityQuote>(s.Market.Count);
        bool contractFilter = SortMode == MarketSortMode.Contract && HasAnyContract(s);
        for (int i = 0; i < s.Market.Count; i++)
        {
            CommodityQuote q = s.Market[i];
            if (contractFilter && !IsContractCommodity(s, q.CommodityId))
            {
                continue;
            }

            list.Add(q);
        }

        if (list.Count == 0)
        {
            for (int i = 0; i < s.Market.Count; i++)
            {
                list.Add(s.Market[i]);
            }
        }

        Comparison<CommodityQuote> comparison = SortMode switch
        {
            MarketSortMode.BuyPrice => (a, b) =>
            {
                int c = a.BuyPrice.CompareTo(b.BuyPrice);
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            },
            MarketSortMode.SellPrice => (a, b) =>
            {
                int c = b.SellPrice.CompareTo(a.SellPrice);
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            },
            MarketSortMode.Stock => (a, b) =>
            {
                int c = b.Stock.CompareTo(a.Stock);
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            },
            MarketSortMode.Profit => (a, b) =>
            {
                int c = (b.SellPrice - b.BuyPrice).CompareTo(a.SellPrice - a.BuyPrice);
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            },
            _ => (a, b) => string.CompareOrdinal(a.Name, b.Name),
        };
        list.Sort(comparison);
        return list;
    }

    private static bool HasAnyContract(SimulationSnapshot s)
    {
        if (s.Mission is { Offer.Type: MissionType.Supply })
        {
            return true;
        }

        for (int i = 0; i < s.MissionOffers.Count; i++)
        {
            if (s.MissionOffers[i].Type == MissionType.Supply)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Относится ли товар к «Снабжению»: активный контракт или предложение на доске.</summary>
    /// <param name="s">Снимок.</param>
    /// <param name="commodityId">Идентификатор товара.</param>
    public static bool IsContractCommodity(SimulationSnapshot s, int commodityId)
    {
        if (s.Mission is { Offer.Type: MissionType.Supply } active && active.Offer.CommodityId == commodityId)
        {
            return true;
        }

        for (int i = 0; i < s.MissionOffers.Count; i++)
        {
            MissionOffer offer = s.MissionOffers[i];
            if (offer.Type == MissionType.Supply && offer.CommodityId == commodityId)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetSupplyRequirement(
        SimulationSnapshot s,
        int commodityId,
        out int need,
        out int have,
        out bool active)
    {
        if (s.Mission is { Offer.Type: MissionType.Supply } mission && mission.Offer.CommodityId == commodityId)
        {
            need = mission.Offer.Quantity;
            have = s.TradeCargo.GetValueOrDefault(commodityId);
            active = true;
            return true;
        }

        for (int i = 0; i < s.MissionOffers.Count; i++)
        {
            MissionOffer offer = s.MissionOffers[i];
            if (offer.Type == MissionType.Supply && offer.CommodityId == commodityId)
            {
                need = offer.Quantity;
                have = s.TradeCargo.GetValueOrDefault(commodityId);
                active = false;
                return true;
            }
        }

        need = 0;
        have = 0;
        active = false;
        return false;
    }
}
