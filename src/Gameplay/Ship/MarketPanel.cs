using System.Collections.Generic;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.UI.Gameplay;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Экран торговли на станции в духе Elite: таблица товаров с ценами покупки/продажи,
/// запасом, вашим трюмом и кредитами.
/// </summary>
/// <remarks>
/// Рисуется в 2D поверх вида полёта. Данные берутся из <see cref="Snapshot"/> (котировки рынка,
/// трюм, лимит <c>TradeCargoCapacity</c>, смена и последнее уведомление ядра). Выбор товара и
/// действия выполняет вид полёта (см. <see cref="Selected"/>). Макет рассчитан на 640×480:
/// все 17 строк помещаются без прокрутки, отказы ядра (трюм полон, нет денег, нет запаса)
/// видны в строке статуса внизу панели.
/// </remarks>
public partial class MarketPanel : Control
{
    /// <summary>Индекс выбранного товара.</summary>
    public int Selected;

    /// <summary>Текущий снимок симуляции (содержит котировки рынка, трюм, смену и уведомления).</summary>
    public SimulationSnapshot? Snapshot;

    private const float PanelX = 20f;
    private const float PanelY = 8f;
    private const float PanelW = 600f;
    private const float PanelH = 464f;
    private const float RowStartOffset = 82f;
    private const float RowHeight = 19f;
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

    /// <inheritdoc />
    public override void _Process(double delta) => QueueRedraw();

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
        DrawString(font, new Vector2(x + 16f, y + 25f), title, HorizontalAlignment.Left, -1f, TitleFont, RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(x + w - 174f, y + 25f),
            $"Кредиты: {RunUiFormat.Integer(s.Credits)}",
            HorizontalAlignment.Right,
            158f,
            13,
            RunUiFormat.Cyan);

        // Строка смены и трюма: квота/таймер слева, занятость трюма справа.
        int used = 0;
        foreach (int count in s.TradeCargo.Values)
        {
            used += count;
        }

        int capacity = s.TradeCargoCapacity;
        string runInfo =
            $"СМЕНА {s.Run.RunIndex + 1} · КВОТА {RunUiFormat.Integer(s.Run.EarnedCredits)} / {RunUiFormat.Integer(s.Run.QuotaCredits)} кр"
            + $" · ДО КОНЦА {RunUiFormat.Time(s.Run.TimeRemainingSeconds)}";
        DrawString(
            font,
            new Vector2(x + 16f, y + 42f),
            RunUiFormat.FitSingleLine(font, runInfo, w - 180f, InfoFont),
            HorizontalAlignment.Left,
            -1f,
            InfoFont,
            RunUiFormat.TextDim);
        bool cargoFull = used >= capacity && capacity > 0;
        string cargoInfo = cargoFull ? $"ТРЮМ {used} / {capacity} (ПОЛОН)" : $"ТРЮМ {used} / {capacity} ед.";
        DrawString(
            font,
            new Vector2(x + w - 174f, y + 42f),
            cargoInfo,
            HorizontalAlignment.Right,
            158f,
            InfoFont,
            cargoFull ? RunUiFormat.Red : RunUiFormat.Cyan);
        DrawLine(new Vector2(x + 12f, y + 50f), new Vector2(x + w - 12f, y + 50f), RunUiFormat.DimBorder, 1f);

        // Шапка таблицы.
        float headerY = y + 63f;
        DrawString(font, new Vector2(x + NameX, headerY), "Товар", HorizontalAlignment.Left, -1f, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + BuyX, headerY), "Покупка", HorizontalAlignment.Right, NumColumnW, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + SellX, headerY), "Продажа", HorizontalAlignment.Right, NumColumnW, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + StockX, headerY), "Запас", HorizontalAlignment.Right, NumColumnW, HeaderFont, RunUiFormat.TextDim);
        DrawString(font, new Vector2(x + OwnedX, headerY), "В трюме", HorizontalAlignment.Right, OwnedColumnW, HeaderFont, RunUiFormat.TextDim);

        // Строки товаров.
        IReadOnlyList<DarkSpace.Core.Systems.Economy.CommodityQuote> market = s.Market;
        float rowY = y + RowStartOffset;
        for (int i = 0; i < market.Count; i++)
        {
            DarkSpace.Core.Systems.Economy.CommodityQuote q = market[i];
            float ry = rowY + (i * RowHeight);
            bool selected = i == Selected;
            if (selected)
            {
                DrawRect(new Rect2(x + 8f, ry - 13f, w - 16f, RowHeight), RunUiFormat.Highlight);
                DrawRect(new Rect2(x + 8f, ry - 13f, 3f, RowHeight), RunUiFormat.Green);
            }

            Color col = selected ? RunUiFormat.Green : RunUiFormat.TextMain;
            int owned = s.TradeCargo.GetValueOrDefault(q.CommodityId);
            string name = RunUiFormat.FitSingleLine(font, $"{q.Name} ({q.Unit})", 238f, RowFont);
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

        // Строка последнего уведомления ядра (покупка/продажа/отказ: трюм полон, нет денег, нет запаса).
        float noticeBaseline = y + PanelH - 26f;
        if (s.Notices.Count > 0)
        {
            SimulationNotice notice = s.Notices[^1];
            string line = RunUiFormat.FitSingleLine(font, "▸ " + notice.Text, w - 30f, SmallFont);
            DrawString(
                font,
                new Vector2(x + 15f, noticeBaseline),
                line,
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                RunUiFormat.NoticeColor(notice.Kind));
        }

        DrawString(
            font,
            new Vector2(x + 15f, y + PanelH - 10f),
            "↑/↓ — выбор · B — купить 1 · N — продать 1 · M/Esc — выйти",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }
}
