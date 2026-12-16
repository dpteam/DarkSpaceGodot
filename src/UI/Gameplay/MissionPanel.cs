using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Gameplay.Ship;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Доска контрактов станции (клавиша L в доке): три предложения, выбранная карточка подсвечена,
/// брифинг выбранного контракта, блок активного контракта и строка последнего уведомления ядра.
/// </summary>
/// <remarks>
/// Чистое представление: панель ничего не мутирует и не шлёт команды. <see cref="Selected"/> —
/// индекс слота 0..2 на текущей доске; вид полёта отправляет <c>AcceptMissionCommand</c> с
/// <c>MissionOffer.OfferIndex</c> выбранного слота. Все данные (кроме расстояния до цели) берутся
/// из последнего дискретного снимка; расстояние считается по <see cref="Model"/> и снимку.
/// </remarks>
public partial class MissionPanel : Control
{
    private const float PanelX = 18f;
    private const float PanelY = 10f;
    private const float PanelW = 604f;
    private const float PanelH = 460f;
    private const float CardInsetX = 14f;
    private const float CardInsetY = 12f;
    private const float CardGap = 4f;
    private const int CardGapActive = 3;
    private const float ActiveBoxRelTop = 58f;
    private const float ActiveBoxHeight = 58f;
    private const float ActiveCardsRelTop = 120f;
    private const float PassiveCardsRelTop = 58f;
    private const float ActiveCardHeight = 56f;
    private const float PassiveCardHeight = 64f;
    private const float BriefGap = 6f;
    private const float BriefBottomInset = 42f;
    private const int TitleFont = 15;
    private const int InfoFont = 11;
    private const int CardTitleFont = 12;
    private const int CardSmallFont = 10;
    private const int BriefFont = 11;
    private const int SmallFont = 10;

    /// <summary>Текущий дискретный снимок симуляции (доска, активный контракт, смена, уведомления).</summary>
    public SimulationSnapshot? Snapshot { get; set; }

    /// <summary>Модель текущей системы (тип и дистанция до планеты-цели).</summary>
    public StarSystemModel? Model { get; set; }

    /// <summary>Индекс выбранного слота на доске (0..2).</summary>
    public int Selected;

    /// <summary>Прогресс удержания кнопки расторжения контракта 0..1 (0 — не показывать).</summary>
    public float AbandonHoldProgress { get; set; }

    /// <summary>
    /// Товар «Снабжения» для быстрого перехода на рынок: выбранное предложение-«Снабжение»,
    /// иначе активный контракт-«Снабжение»; -1, если такого нет.
    /// </summary>
    /// <param name="snapshot">Текущий снимок доски/контракта.</param>
    public int MarketShortcutCommodityId(SimulationSnapshot snapshot)
    {
        if (snapshot.MissionOffers.Count > 0 && Selected >= 0 && Selected < snapshot.MissionOffers.Count)
        {
            MissionOffer chosen = snapshot.MissionOffers[Selected];
            if (chosen.Type == MissionType.Supply)
            {
                return chosen.CommodityId;
            }
        }

        if (snapshot.Mission is { Offer.Type: MissionType.Supply } active)
        {
            return active.Offer.CommodityId;
        }

        return -1;
    }

    /// <inheritdoc />
    public override void _Process(double delta) => QueueRedraw();

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? snapshot = Snapshot;
        if (snapshot is null)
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
        // Внутренняя тонкая рамка, как у системной карты.
        DrawRect(new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)), RunUiFormat.DimBorder, false, 1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;
        RunSnapshot run = snapshot.Run;

        string station = string.IsNullOrEmpty(snapshot.StationName) ? "—" : snapshot.StationName;
        string title = RunUiFormat.FitSingleLine(
            font,
            $"ДОСКА КОНТРАКТОВ · СТАНЦИЯ «{station}»",
            w - 30f,
            TitleFont);
        DrawString(font, new Vector2(x + 16f, y + 26f), title, HorizontalAlignment.Left, -1f, TitleFont, RunUiFormat.Green);

        string info =
            $"СМЕНА {run.RunIndex + 1} · КВОТА {RunUiFormat.Integer(run.EarnedCredits)} / {RunUiFormat.Integer(run.QuotaCredits)} кр"
            + $" · ДО КОНЦА СМЕНЫ {RunUiFormat.Time(run.TimeRemainingSeconds)}";
        DrawString(font, new Vector2(x + 16f, y + 44f), info, HorizontalAlignment.Left, -1f, InfoFont, RunUiFormat.Cyan);
        DrawLine(new Vector2(x + 12f, y + 52f), new Vector2(x + w - 12f, y + 52f), RunUiFormat.DimBorder, 1f);

        bool hasActive = snapshot.Mission is not null;
        if (snapshot.Mission is { } active)
        {
            DrawActiveBox(font, snapshot, active, x, y, w);
        }

        float cardsTop = y + (hasActive ? ActiveCardsRelTop : PassiveCardsRelTop);
        float cardHeight = hasActive ? ActiveCardHeight : PassiveCardHeight;
        DrawOffers(font, snapshot, x, y, w, cardsTop, cardHeight);

        float cardsHeight = (cardHeight * MissionGenerator.OfferCount) + (CardGap * (MissionGenerator.OfferCount - 1));
        float briefTop = cardsTop + cardsHeight + BriefGap;
        float briefBottom = y + PanelH - BriefBottomInset;
        DrawBrief(font, snapshot, x, briefTop, w, briefBottom);

        DrawLatestNotice(font, snapshot, x, y, w, PanelH);
        DrawFooter(font, x, y, w, PanelH, hasActive);
    }

    private void DrawActiveBox(Font font, SimulationSnapshot snapshot, MissionState mission, float x, float y, float w)
    {
        var box = new Rect2(x + CardInsetX, y + ActiveBoxRelTop, w - (CardInsetX * 2f), ActiveBoxHeight);
        DrawRect(box, new Color(0.06f, 0.1f, 0.075f, 0.92f));
        DrawRect(box, RunUiFormat.Yellow, false, 1f);
        DrawRect(new Rect2(box.Position.X, box.Position.Y, 3f, box.Size.Y), RunUiFormat.Yellow);

        MissionOffer offer = mission.Offer;
        double deadlineRemaining = Math.Max(0.0, mission.DeadlineSimTime - snapshot.SimTime);
        string line1 = $"АКТИВЕН · {RunUiFormat.TypeTitle(offer.Type)} · {offer.Title}";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 16f),
            RunUiFormat.FitSingleLine(font, line1, box.Size.X - 86f, CardTitleFont),
            HorizontalAlignment.Left,
            -1f,
            CardTitleFont,
            RunUiFormat.Green);
        bool urgent = MissionDeadline.LevelFor(deadlineRemaining, offer.DeadlineSeconds) is
            MissionDeadline.Level.Urgent or MissionDeadline.Level.Expired;
        string deadlineText = (urgent ? "! " : "Срок ") + RunUiFormat.Deadline(deadlineRemaining);
        DrawString(
            font,
            new Vector2(box.Position.X + box.Size.X - 86f, box.Position.Y + 16f),
            deadlineText,
            HorizontalAlignment.Right,
            78f,
            SmallFont,
            QuickWinUi.DeadlineColor(deadlineRemaining, offer.DeadlineSeconds));

        string line2;
        if (mission.Status == MissionStatus.ReadyToReport)
        {
            line2 = Controls.Format("Статус: готово к сдаче — пристыкуйтесь к станции ({dock})");
        }
        else if (offer.Type == MissionType.Supply)
        {
            int have = snapshot.TradeCargo.GetValueOrDefault(offer.CommodityId);
            string commodity = RunUiFormat.CommodityName(offer.CommodityId);
            line2 = $"Снабжение: «{commodity}» {have}/{offer.Quantity} · {Controls.Format("{market}")} — рынок (докупить {Math.Max(0, offer.Quantity - have)} ед.)";
            if (urgent)
            {
                line2 = "СРОЧНО! " + line2;
            }
        }
        else
        {
            line2 = $"Статус: {RunUiFormat.StatusLabel(mission.Status)} · Цель: {offer.TargetPlanetName}"
                + $" · осталось {RunUiFormat.DeadlineSpan(deadlineRemaining)}";
            if (urgent)
            {
                line2 = "СРОЧНО! " + line2;
            }
        }

        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 31f),
            RunUiFormat.FitSingleLine(font, line2, box.Size.X - 20f, CardSmallFont),
            HorizontalAlignment.Left,
            -1f,
            CardSmallFont,
            urgent ? RunUiFormat.Red : RunUiFormat.TextMain);

        string abandonPenalty = QuickWinUi.Int(WorldSimulation.MissionAbandonedReputationPenalty);
        string expiredPenalty = QuickWinUi.Int(WorldSimulation.MissionExpiredReputationPenalty);
        string abandonHint = Controls.Settings.HoldToConfirm
            ? Controls.Format($"Удерживайте {{abandon}} — расторгнуть (реп. −{abandonPenalty}) · просрочка: реп. −{expiredPenalty} · {{market}}/{{board}} — рынок/доска")
            : Controls.Format($"{{abandon}} — расторгнуть (реп. −{abandonPenalty}) · просрочка: реп. −{expiredPenalty} · {{market}} — рынок");
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 46f),
            RunUiFormat.FitSingleLine(font, abandonHint, box.Size.X - 20f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Yellow);

        if (AbandonHoldProgress > 0.001f)
        {
            float barW = box.Size.X - 20f;
            var bar = new Rect2(box.Position.X + 10f, box.Position.Y + box.Size.Y - 5f, barW, 3f);
            DrawRect(bar, RunUiFormat.DimBorder);
            DrawRect(new Rect2(bar.Position, new Vector2(barW * Mathf.Clamp(AbandonHoldProgress, 0f, 1f), 3f)), RunUiFormat.Yellow);
        }
    }

    private void DrawOffers(
        Font font,
        SimulationSnapshot snapshot,
        float x,
        float y,
        float w,
        float cardsTop,
        float cardHeight)
    {
        IReadOnlyList<MissionOffer> offers = snapshot.MissionOffers;
        if (offers.Count == 0)
        {
            DrawRect(new Rect2(x + CardInsetX, cardsTop, w - (CardInsetX * 2f), cardHeight), new Color(0.025f, 0.035f, 0.055f, 0.88f));
            DrawRect(new Rect2(x + CardInsetX, cardsTop, w - (CardInsetX * 2f), cardHeight), RunUiFormat.DimBorder, false, 1f);
            DrawString(
                font,
                new Vector2(x + 24f, cardsTop + 24f),
                "Доска пуста: новых контрактов нет.",
                HorizontalAlignment.Left,
                -1f,
                CardTitleFont,
                RunUiFormat.TextDim);
            return;
        }

        int selected = Math.Clamp(Selected, 0, offers.Count - 1);
        float left = x + CardInsetX;
        float cardWidth = w - (CardInsetX * 2f);
        for (int i = 0; i < offers.Count && i < MissionGenerator.OfferCount; i++)
        {
            MissionOffer offer = offers[i];
            float top = cardsTop + (i * (cardHeight + CardGap));
            bool isSelected = i == selected;
            var rect = new Rect2(left, top, cardWidth, cardHeight);
            DrawRect(rect, isSelected ? RunUiFormat.Highlight : new Color(0.025f, 0.035f, 0.055f, 0.88f));
            DrawRect(rect, isSelected ? RunUiFormat.Green : RunUiFormat.DimBorder, false, isSelected ? 1.5f : 1f);
            if (isSelected)
            {
                DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 3f, rect.Size.Y), RunUiFormat.Green);
            }

            float baseline1 = top + (cardHeight >= 60f ? 18f : 16f);
            float baseline2 = baseline1 + (cardHeight >= 60f ? 16f : 14f);
            float baseline3 = baseline2 + (cardHeight >= 60f ? 15f : 13f);
            Color titleColor = isSelected ? RunUiFormat.Green : RunUiFormat.TextMain;
            Color detailColor = isSelected ? RunUiFormat.TextMain : RunUiFormat.TextDim;

            string marker = isSelected ? "▸" : " ";
            string titleLeft = $"{marker} {RunUiFormat.TypeTitle(offer.Type)} · планета {offer.TargetPlanetName}";
            DrawString(
                font,
                new Vector2(rect.Position.X + 9f, baseline1),
                RunUiFormat.FitSingleLine(font, titleLeft, cardWidth - 130f, CardTitleFont),
                HorizontalAlignment.Left,
                -1f,
                CardTitleFont,
                titleColor);
            DrawString(
                font,
                new Vector2(rect.Position.X + cardWidth - 122f, baseline1),
                $"{offer.RewardCredits} кр",
                HorizontalAlignment.Right,
                112f,
                CardTitleFont,
                isSelected ? RunUiFormat.Green : RunUiFormat.Cyan);

            string planetType = PlanetTypeNameFor(offer.TargetBodyIndex);
            string distance = DistanceTextFor(snapshot, offer.TargetBodyIndex);
            string targetLine = $"Цель: {offer.TargetPlanetName} ({planetType}) · {distance}";
            DrawString(
                font,
                new Vector2(rect.Position.X + 9f, baseline2),
                RunUiFormat.FitSingleLine(font, targetLine, cardWidth - 128f, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                detailColor);
            DrawString(
                font,
                new Vector2(rect.Position.X + cardWidth - 122f, baseline2),
                $"Реп. +{offer.RewardReputation}",
                HorizontalAlignment.Right,
                112f,
                CardSmallFont,
                isSelected ? RunUiFormat.Cyan : RunUiFormat.TextDim);

            DrawString(
                font,
                new Vector2(rect.Position.X + 9f, baseline3),
                RunUiFormat.FitSingleLine(font, BuildOfferObligation(snapshot, offer), cardWidth - 20f, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                isSelected ? RunUiFormat.TextMain : RunUiFormat.TextDim);
        }
    }

    private string BuildOfferObligation(SimulationSnapshot snapshot, MissionOffer offer) => offer.Type switch
    {
        MissionType.Delivery =>
            $"Доставить: {offer.Quantity} ед. «{RunUiFormat.CommodityName(offer.CommodityId)}» · {RunUiFormat.DeadlineLabel(offer.DeadlineSeconds)}",
        MissionType.Survey =>
            $"Сканирование: удержание {RunUiFormat.Decimal1(offer.HoldSeconds)} с у планеты · {RunUiFormat.DeadlineLabel(offer.DeadlineSeconds)}",
        MissionType.Supply => BuildSupplyObligation(snapshot, offer),
        _ => offer.Title,
    };

    private static string BuildSupplyObligation(SimulationSnapshot snapshot, MissionOffer offer)
    {
        int have = snapshot.TradeCargo.GetValueOrDefault(offer.CommodityId);
        string name = RunUiFormat.CommodityName(offer.CommodityId);
        int price = PriceFor(snapshot, offer.CommodityId);
        int missing = Math.Max(0, offer.Quantity - have);
        return $"Купить: {offer.Quantity} ед. «{name}» · в трюме {have}/{offer.Quantity} · докупить {missing} ≈ {QuickWinUi.Int((long)missing * price)} кр · {RunUiFormat.DeadlineLabel(offer.DeadlineSeconds)}";
    }

    private static int PriceFor(SimulationSnapshot snapshot, int commodityId)
    {
        IReadOnlyList<CommodityQuote> market = snapshot.Market;
        for (int i = 0; i < market.Count; i++)
        {
            if (market[i].CommodityId == commodityId)
            {
                return market[i].BuyPrice;
            }
        }

        return commodityId >= 0 && commodityId < market.Count ? market[commodityId].BuyPrice : 0;
    }

    private void DrawBrief(
        Font font,
        SimulationSnapshot snapshot,
        float x,
        float briefTop,
        float w,
        float briefBottom)
    {
        var box = new Rect2(x + CardInsetX, briefTop, w - (CardInsetX * 2f), Math.Max(24f, briefBottom - briefTop));
        DrawRect(box, new Color(0.02f, 0.03f, 0.05f, 0.88f));
        DrawRect(box, RunUiFormat.DimBorder, false, 1f);

        IReadOnlyList<MissionOffer> offers = snapshot.MissionOffers;
        if (offers.Count == 0)
        {
            DrawString(
                font,
                new Vector2(box.Position.X + 10f, box.Position.Y + 18f),
                "Брифингов нет: доска пуста.",
                HorizontalAlignment.Left,
                -1f,
                BriefFont,
                RunUiFormat.TextDim);
            return;
        }

        int selected = Math.Clamp(Selected, 0, offers.Count - 1);
        MissionOffer offer = offers[selected];
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 15f),
            RunUiFormat.FitSingleLine(font, $"БРИФИНГ · {offer.Title}", box.Size.X - 20f, CardSmallFont),
            HorizontalAlignment.Left,
            -1f,
            CardSmallFont,
            RunUiFormat.Cyan);

        bool supplyOffer = offer.Type == MissionType.Supply;
        float summaryTop = box.Position.Y + 26f;
        float detailReserve = supplyOffer ? 38f : 26f;
        float available = box.Size.Y - 26f - detailReserve;
        float lineHeight = Math.Max(1f, font.GetHeight(BriefFont));
        int maxLines = Math.Max(1, (int)Math.Floor(available / lineHeight));
        string summary = RunUiFormat.FitMultiline(font, offer.Summary, box.Size.X - 24f, BriefFont, maxLines, out _);
        DrawMultilineString(
            font,
            new Vector2(box.Position.X + 10f, summaryTop),
            summary,
            HorizontalAlignment.Left,
            box.Size.X - 20f,
            BriefFont,
            maxLines,
            RunUiFormat.TextMain);

        string faction = snapshot.Run.FactionName;
        string abandonPenalty = QuickWinUi.Int(WorldSimulation.MissionAbandonedReputationPenalty);
        string expiredPenalty = QuickWinUi.Int(WorldSimulation.MissionExpiredReputationPenalty);
        float detailsBaseline = box.Position.Y + box.Size.Y - (supplyOffer ? 29f : 15f);
        string details =
            $"Награда: {offer.RewardCredits} кр · Реп.: +{offer.RewardReputation} ({faction}) · {RunUiFormat.DeadlineLabel(offer.DeadlineSeconds)}"
            + $" · Просрочка: реп. −{expiredPenalty} · Расторжение: реп. −{abandonPenalty}";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, detailsBaseline),
            RunUiFormat.FitSingleLine(font, details, box.Size.X - 20f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.Cyan);

        // C9: прогноз квоты и репутации при сдаче контракта.
        double earnedAfter = snapshot.Run.EarnedCredits + offer.RewardCredits;
        double remainingAfter = Math.Max(0.0, snapshot.Run.QuotaCredits - earnedAfter);
        int repNow = snapshot.Reputation.TryGetValue(offer.Faction, out int currentRep) ? currentRep : 0;
        bool closesQuota = snapshot.Run.EarnedCredits < snapshot.Run.QuotaCredits && earnedAfter >= snapshot.Run.QuotaCredits;
        string forecast =
            $"Сдача: +{offer.RewardCredits} кр → {QuickWinUi.Int(earnedAfter)} / {QuickWinUi.Int(snapshot.Run.QuotaCredits)} кр"
            + $" (осталось {QuickWinUi.Int(remainingAfter)}) · Реп. +{offer.RewardReputation} → {repNow + offer.RewardReputation}";
        if (closesQuota)
        {
            forecast += " · закроет квоту!";
        }

        DrawString(
            font,
            new Vector2(box.Position.X + 10f, detailsBaseline + 12f),
            RunUiFormat.FitSingleLine(font, forecast, box.Size.X - 20f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            closesQuota ? RunUiFormat.Green : RunUiFormat.TextMain);

        if (supplyOffer)
        {
            int have = snapshot.TradeCargo.GetValueOrDefault(offer.CommodityId);
            int missing = Math.Max(0, offer.Quantity - have);
            int price = PriceFor(snapshot, offer.CommodityId);
            string commodity = RunUiFormat.CommodityName(offer.CommodityId);
            string marketHint = Controls.Format("{market}/{buy}");
            string supplyLine =
                $"★ Снабжение: в трюме {have}/{offer.Quantity} · докупить {missing} ед. ≈ {QuickWinUi.Int((long)missing * price)} кр"
                + $" · {marketHint} — рынок: «{commodity}»";
            DrawString(
                font,
                new Vector2(box.Position.X + 10f, detailsBaseline + 24f),
                RunUiFormat.FitSingleLine(font, supplyLine, box.Size.X - 20f, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                have >= offer.Quantity ? RunUiFormat.Green : RunUiFormat.Yellow);
        }
    }

    private void DrawLatestNotice(Font font, SimulationSnapshot snapshot, float x, float y, float w, float panelH)
    {
        if (snapshot.Notices.Count == 0)
        {
            return;
        }

        SimulationNotice notice = snapshot.Notices[^1];
        string line = RunUiFormat.FitSingleLine(font, "▸ " + notice.Text, w - 30f, SmallFont);
        DrawString(
            font,
            new Vector2(x + 15f, y + panelH - 26f),
            line,
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.NoticeColor(notice.Kind));
    }

    private void DrawFooter(Font font, float x, float y, float w, float panelH, bool hasActive)
    {
        SimulationSnapshot? snapshot = Snapshot;
        bool hasOffers = snapshot is { MissionOffers.Count: > 0 };
        string? supplyName = null;
        if (snapshot is not null)
        {
            int commodityId = MarketShortcutCommodityId(snapshot);
            if (commodityId >= 0)
            {
                supplyName = RunUiFormat.CommodityName(commodityId);
            }
        }

        string hints = QuickWinUi.MissionBoardHint(hasActive, hasOffers, supplyName);
        DrawString(
            font,
            new Vector2(x + 15f, y + panelH - 10f),
            RunUiFormat.FitSingleLine(font, hints, w - 30f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            RunUiFormat.TextDim);
    }

    private string PlanetTypeNameFor(int bodyIndex)
    {
        if (Model is not null && bodyIndex >= 0 && bodyIndex < Model.BodyCount)
        {
            return RunUiFormat.PlanetTypeName(Model.Body(bodyIndex).Planet.Type);
        }

        return "планета";
    }

    private string DistanceTextFor(SimulationSnapshot snapshot, int bodyIndex)
    {
        if (Model is null || bodyIndex < 0 || bodyIndex >= Model.BodyCount)
        {
            return "—";
        }

        double distance = Model.DistanceToBody(bodyIndex, snapshot.Position, snapshot.SimTime);
        return FlightScaleBands.FormatDistanceAu(distance);
    }
}
