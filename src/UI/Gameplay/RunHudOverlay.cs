using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Gameplay.Ship;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Постоянный HUD смены «Смена»: верхняя строка (номер смены, квота, таймер), трекер активного
/// контракта и лента уведомлений. Рисуется поверх 3D-полёта и приборной панели <c>ShipHud</c>.
/// </summary>
/// <remarks>
/// <para>
/// Дискретные поля M0 (<see cref="SimulationSnapshot.Run"/>, <see cref="SimulationSnapshot.Mission"/>,
/// <see cref="SimulationSnapshot.MissionOffers"/>, <see cref="SimulationSnapshot.Notices"/>) берутся из
/// <see cref="Snapshot"/> — последнего целого тика; плавные величины (дистанция до цели) — из
/// <see cref="Present"/> (интерполированного снимка). Никаких правил игры здесь нет: UI только рисует
/// данные ядра и отслеживает новые <c>Notices[].Id</c>.
/// </para>
/// <para>
/// Макет рассчитан на логическое разрешение 640×480 (далее <c>Ps1Overlay</c> пикселизует кадр ×2):
/// верхняя полоса 0..26, трекер справа под строкой цели (y = 54), лента уведомлений под трекером
/// (до y = 334, выше строки подсказок). Пока открыта модальная панель или «Полётный лист»,
/// <see cref="HudVisible"/> выключается — таймеры тостов при этом ставятся на паузу, а новые
/// уведомления продолжают накапливаться (последние 4).
/// </para>
/// </remarks>
public partial class RunHudOverlay : Control
{
    private const float StripHeight = 26f;
    private const float TrackerWidth = 306f;
    private const float TrackerRightMargin = 8f;
    private const float TrackerTop = 54f;
    private const float FeedWidth = 300f;
    private const float FeedRightMargin = 8f;
    private const float FeedBottomReserve = 146f; // приборная панель 104 + строка подсказок и зазор
    private const float TrackerToFeedGap = 6f;
    private const double NoticeLifetimeSeconds = 5.0;
    private const double NoticeFadeSeconds = 1.0;
    private const int MaxVisibleNotices = 4;
    private const int MaxNoticeLines = 3;
    private const int FeedFontSize = 10;
    private const float FeedTextPadX = 8f;
    private const float FeedPadY = 4f;
    private const float FeedEntryGap = 4f;
    private const float TimerBlinkPeriod = 0.5f;
    private const int TrackerFont = 11;
    private const int TrackerSmallFont = 10;

    private readonly List<NoticeEntry> _entries = new();
    private long _lastSeenNoticeId;
    private float _blinkTime;
    private float _feedTop = TrackerTop + 60f;

    private struct NoticeEntry
    {
        public long Id;
        public NoticeKind Kind;
        public string Text;
        public double Remaining;
    }

    /// <summary>Последний дискретный снимок (источник полей смены, контракта и уведомлений).</summary>
    public SimulationSnapshot? Snapshot { get; set; }

    /// <summary>Интерполированный снимок для плавной дистанции до цели.</summary>
    public SimulationSnapshot? Present { get; set; }

    /// <summary>Модель текущей системы (для дистанции до цели контракта).</summary>
    public StarSystemModel? Model { get; set; }

    /// <summary>Показывать ли HUD и тикать таймеры ленты (выключается на время модальных панелей и сводки).</summary>
    public bool HudVisible { get; set; } = true;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _blinkTime += (float)delta;
        if (Snapshot is { } snapshot)
        {
            IngestNotices(snapshot.Notices);
        }

        if (HudVisible)
        {
            double dt = Math.Max(0.0, delta);
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                NoticeEntry entry = _entries[i];
                entry.Remaining -= dt;
                if (entry.Remaining <= 0.0)
                {
                    _entries.RemoveAt(i);
                }
                else
                {
                    _entries[i] = entry;
                }
            }
        }

        QueueRedraw();
    }

    /// <summary>Добавляет локальный UI-тост (не из ядра), например подсказку «доска только на станции».</summary>
    /// <param name="kind">Важность для цвета.</param>
    /// <param name="text">Готовый текст.</param>
    public void PushLocalToast(NoticeKind kind, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        _entries.Add(new NoticeEntry
        {
            Id = 0,
            Kind = kind,
            Text = text,
            Remaining = NoticeLifetimeSeconds,
        });
        TrimEntries();
    }

    /// <summary>
    /// Сбрасывает видимую ленту перед новой сменой («Ещё рейс»). Последний увиденный
    /// <c>Notice.Id</c> сохраняется: ядро не сбрасывает нумерацию, поэтому старые уведомления
    /// не всплывут повторно, а новое <c>run-started</c> покажется как новое.
    /// </summary>
    public void ResetForNewRun()
    {
        _entries.Clear();
        _blinkTime = 0f;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? snapshot = Snapshot;
        if (!HudVisible || snapshot is null)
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

        DrawTopStrip(font, snapshot, size);
        DrawMissionTracker(font, snapshot, size);
        DrawFeed(font, size);
    }

    private void IngestNotices(IReadOnlyList<SimulationNotice> notices)
    {
        if (notices.Count == 0)
        {
            return;
        }

        bool added = false;
        for (int i = 0; i < notices.Count; i++)
        {
            SimulationNotice notice = notices[i];
            if (notice.Id <= _lastSeenNoticeId)
            {
                continue;
            }

            _lastSeenNoticeId = notice.Id;
            _entries.Add(new NoticeEntry
            {
                Id = notice.Id,
                Kind = notice.Kind,
                Text = notice.Text,
                Remaining = NoticeLifetimeSeconds,
            });
            added = true;
        }

        if (added)
        {
            TrimEntries();
        }
    }

    private void TrimEntries()
    {
        while (_entries.Count > MaxVisibleNotices)
        {
            _entries.RemoveAt(0);
        }
    }

    private void DrawTopStrip(Font font, SimulationSnapshot snapshot, Vector2 size)
    {
        RunSnapshot run = snapshot.Run;
        float w = size.X;
        DrawRect(new Rect2(0f, 0f, w, StripHeight), RunUiFormat.PanelBg);
        DrawLine(new Vector2(0f, StripHeight), new Vector2(w, StripHeight), RunUiFormat.Green, 1.5f);

        const float baseline = 18f;
        DrawString(
            font,
            new Vector2(8f, baseline),
            $"СМЕНА {run.RunIndex + 1}",
            HorizontalAlignment.Left,
            -1f,
            12,
            RunUiFormat.Green);

        string quotaText = $"Заработано {RunUiFormat.Integer(run.EarnedCredits)} / {RunUiFormat.Integer(run.QuotaCredits)} кр.";
        DrawString(
            font,
            new Vector2(84f, baseline),
            quotaText,
            HorizontalAlignment.Left,
            -1f,
            11,
            RunUiFormat.TextMain);

        // Шкала квоты: заполняется заработком контрактов; при выполнении целиком зелёная.
        const float barX = 246f;
        const float barY = 9f;
        const float barW = 176f;
        const float barH = 8f;
        DrawRect(new Rect2(barX, barY, barW, barH), new Color(0f, 0f, 0f, 0.65f));
        DrawRect(new Rect2(barX, barY, barW, barH), RunUiFormat.DimBorder, false, 1f);
        float quotaFraction = run.QuotaCredits > 0.0
            ? (float)Math.Clamp(run.EarnedCredits / run.QuotaCredits, 0.0, 1.0)
            : 1f;
        if (quotaFraction > 0f)
        {
            Color fill = run.EarnedCredits >= run.QuotaCredits ? RunUiFormat.Green : RunUiFormat.Cyan;
            DrawRect(new Rect2(barX + 1f, barY + 1f, (barW - 2f) * quotaFraction, barH - 2f), fill);
        }

        DrawString(
            font,
            new Vector2(w - 204f, baseline),
            "ДО КОНЦА СМЕНЫ",
            HorizontalAlignment.Right,
            124f,
            9,
            RunUiFormat.TextDim);

        double remaining = run.TimeRemainingSeconds;
        Color timerColor = remaining <= WorldSimulation.RunTimeWarning10Seconds
            ? RunUiFormat.Red
            : remaining <= WorldSimulation.RunTimeWarning60Seconds
                ? RunUiFormat.Yellow
                : RunUiFormat.Green;
        if (remaining <= WorldSimulation.RunTimeWarning10Seconds)
        {
            // Мигание красным на пороге 10 секунд: яркая/тёмная фаза, чтобы цифры оставались читаемыми.
            bool bright = (int)(_blinkTime / (float)TimerBlinkPeriod) % 2 == 0;
            timerColor = bright ? RunUiFormat.Red : new Color(0.48f, 0.1f, 0.1f);
        }

        DrawString(
            font,
            new Vector2(w - 72f, 20f),
            RunUiFormat.Time(remaining),
            HorizontalAlignment.Right,
            62f,
            16,
            timerColor);
    }

    private void DrawMissionTracker(Font font, SimulationSnapshot snapshot, Vector2 size)
    {
        float x = size.X - TrackerWidth - TrackerRightMargin;
        float y = TrackerTop;
        float w = TrackerWidth;

        if (snapshot.Mission is { } mission)
        {
            DrawMissionTrackerActive(font, snapshot, mission, x, y, w);
            return;
        }

        bool docked = snapshot.DockedStation;
        float h = 54f;
        DrawPanel(new Rect2(x, y, w, h));
        DrawString(
            font,
            new Vector2(x + 8f, y + 15f),
            "КОНТРАКТ НЕ ВЫБРАН",
            HorizontalAlignment.Left,
            -1f,
            TrackerFont,
            RunUiFormat.TextDim);

        if (docked)
        {
            DrawString(
                font,
                new Vector2(x + 8f, y + 30f),
                Controls.Format("{interact} — станция · {board} — доска · {market} — рынок"),
                HorizontalAlignment.Left,
                -1f,
                TrackerFont,
                RunUiFormat.TextMain);
            DrawString(
                font,
                new Vector2(x + 8f, y + 45f),
                RunUiFormat.FitSingleLine(font, Controls.Format("{refuel} — заправить (" + RefuelCostLabel(snapshot) + ") · {thrust_forward} — отход"), w - 16f, TrackerSmallFont),
                HorizontalAlignment.Left,
                -1f,
                TrackerSmallFont,
                RunUiFormat.Cyan);
        }
        else
        {
            DrawString(
                font,
                new Vector2(x + 8f, y + 30f),
                Controls.Format("Стыкуйтесь со станцией: {dock} → {board} — доска"),
                HorizontalAlignment.Left,
                -1f,
                TrackerSmallFont,
                RunUiFormat.TextMain);
            DrawString(
                font,
                new Vector2(x + 8f, y + 44f),
                Controls.Format("{board} — доска · {refuel} — заправка (на станции)"),
                HorizontalAlignment.Left,
                -1f,
                TrackerSmallFont,
                RunUiFormat.TextDim);
        }

        _feedTop = y + h + TrackerToFeedGap;
    }

    private void DrawMissionTrackerActive(
        Font font,
        SimulationSnapshot snapshot,
        MissionState mission,
        float x,
        float y,
        float w)
    {
        MissionOffer offer = mission.Offer;
        double deadlineRemaining = Math.Max(0.0, mission.DeadlineSimTime - snapshot.SimTime);
        bool surveyInProgress = offer.Type == MissionType.Survey
            && mission.Status is MissionStatus.Accepted or MissionStatus.InTransit;
        float h = surveyInProgress ? 86f : 74f;
        DrawPanel(new Rect2(x, y, w, h));

        DrawString(
            font,
            new Vector2(x + 8f, y + 15f),
            $"КОНТРАКТ · {RunUiFormat.TypeTitle(offer.Type)}",
            HorizontalAlignment.Left,
            -1f,
            TrackerFont,
            RunUiFormat.Green);
        DrawString(
            font,
            new Vector2(x + w - 88f, y + 15f),
            $"Срок {RunUiFormat.Time(deadlineRemaining)}",
            HorizontalAlignment.Right,
            80f,
            TrackerSmallFont,
            deadlineRemaining <= 30.0 ? RunUiFormat.Yellow : RunUiFormat.TextMain);

        double distance = 0.0;
        if (Model is not null && offer.TargetBodyIndex >= 0 && offer.TargetBodyIndex < Model.BodyCount)
        {
            SimulationSnapshot source = Present ?? snapshot;
            distance = Model.DistanceToBody(offer.TargetBodyIndex, source.Position, source.SimTime);
        }

        string targetLine = Model is not null
            ? $"Цель: {offer.TargetPlanetName} · {FlightScaleBands.FormatDistanceAu(distance)}"
            : $"Цель: {offer.TargetPlanetName}";
        DrawString(
            font,
            new Vector2(x + 8f, y + 29f),
            RunUiFormat.FitSingleLine(font, targetLine, w - 16f, TrackerFont),
            HorizontalAlignment.Left,
            -1f,
            TrackerFont,
            RunUiFormat.TextMain);

        string objective = BuildObjectiveLine(snapshot, mission);
        Color objectiveColor = mission.Status == MissionStatus.ReadyToReport
            ? RunUiFormat.Green
            : RunUiFormat.TextMain;
        DrawString(
            font,
            new Vector2(x + 8f, y + 43f),
            RunUiFormat.FitSingleLine(font, objective, w - 16f, TrackerSmallFont),
            HorizontalAlignment.Left,
            -1f,
            TrackerSmallFont,
            objectiveColor);

        float footerBaseline = y + 57f;
        if (surveyInProgress)
        {
            const float barX = 8f;
            const float barY = 49f;
            float barW = w - 16f;
            const float barH = 6f;
            double hold = Math.Max(1e-6, offer.HoldSeconds);
            float progress = (float)Math.Clamp(mission.ProgressSeconds / hold, 0.0, 1.0);
            DrawRect(new Rect2(x + barX, y + barY, barW, barH), new Color(0f, 0f, 0f, 0.65f));
            DrawRect(new Rect2(x + barX, y + barY, barW, barH), RunUiFormat.DimBorder, false, 1f);
            if (progress > 0f)
            {
                DrawRect(new Rect2(x + barX + 1f, y + barY + 1f, (barW - 2f) * progress, barH - 2f), RunUiFormat.Cyan);
            }

            footerBaseline = y + 68f;
        }

        string footer;
        if (snapshot.DockedStation)
        {
            footer = $"Награда {offer.RewardCredits} кр · L доска · R заправить ({RefuelCostLabel(snapshot)})";
        }
        else
        {
            footer = $"Награда {offer.RewardCredits} кр · Реп. +{offer.RewardReputation}";
        }

        DrawString(
            font,
            new Vector2(x + 8f, footerBaseline),
            RunUiFormat.FitSingleLine(font, footer, w - 16f, TrackerSmallFont),
            HorizontalAlignment.Left,
            -1f,
            TrackerSmallFont,
            RunUiFormat.TextDim);

        // Контекстные подсказки систем V2: посадка/стыковка/автонавигация/«Каскадёр» по близости цели.
        string hintLine = BuildContextHint(snapshot);
        DrawString(
            font,
            new Vector2(x + 8f, footerBaseline + 11f),
            RunUiFormat.FitSingleLine(font, hintLine, w - 16f, TrackerSmallFont),
            HorizontalAlignment.Left,
            -1f,
            TrackerSmallFont,
            RunUiFormat.Cyan);

        _feedTop = y + h + TrackerToFeedGap;
    }

    private string BuildContextHint(SimulationSnapshot snapshot)
    {
        if (snapshot.DockedStation)
        {
            return Controls.Format("{interact} — сойти на станцию · {thrust_forward} — отход");
        }

        var parts = new List<string>(3);
        if (Model is not null)
        {
            if (snapshot.TargetBodyIndex >= 0 && snapshot.TargetBodyIndex < Model.BodyCount)
            {
                double distance = Model.DistanceToBody(snapshot.TargetBodyIndex, snapshot.Position, snapshot.SimTime);
                if (distance <= Model.LandingApproachRadius(snapshot.TargetBodyIndex))
                {
                    parts.Add(Model.Body(snapshot.TargetBodyIndex).Planet.Type == PlanetType.GasGiant
                        ? "посадка невозможна"
                        : Controls.Format("{land} — посадка"));
                }
            }

            if (Model.HasStation && Model.DistanceToStation(snapshot.Position, snapshot.SimTime) <= Model.StationCaptureRadius)
            {
                parts.Add(Controls.Format("{dock} — стыковка"));
            }
        }

        bool hasTarget = snapshot.TargetBodyIndex >= 0 || snapshot.TargetBodyIndex == WorldSimulation.StationTargetIndex;
        if (hasTarget)
        {
            parts.Add(Controls.Format(snapshot.AutoNav.Active ? "{autonav} — отмена автопилота" : "{autonav} — автонавигация"));
            parts.Add(Controls.Format(snapshot.CascadeDrive.Phase == CascadeDrivePhase.Charging ? "{cascade} — отмена зарядки" : "{cascade} — Каскадёр"));
        }
        else
        {
            parts.Add(Controls.Format("{target_next} — выбрать цель"));
        }

        return string.Join(" · ", parts);
    }

    private static string BuildObjectiveLine(SimulationSnapshot snapshot, MissionState mission)
    {
        MissionOffer offer = mission.Offer;
        if (mission.Status == MissionStatus.ReadyToReport)
        {
            return Controls.Format("Готово к сдаче — пристыкуйтесь к станции ({dock})");
        }

        switch (offer.Type)
        {
            case MissionType.Delivery:
                return Controls.Format($"Доставить: {offer.Quantity} ед. «{RunUiFormat.CommodityName(offer.CommodityId)}» · {{land}} — посадка");

            case MissionType.Survey:
                string progress = RunUiFormat.Decimal1(mission.ProgressSeconds);
                string hold = RunUiFormat.Decimal1(offer.HoldSeconds);
                return $"Разведка: {progress} / {hold} с — держитесь в зоне";

            case MissionType.Supply:
                int have = snapshot.TradeCargo.GetValueOrDefault(offer.CommodityId);
                return Controls.Format($"Купить «{RunUiFormat.CommodityName(offer.CommodityId)}» ({{market}}) · в трюме {have} / {offer.Quantity}");

            default:
                return offer.Title;
        }
    }

    private static string RefuelCostLabel(SimulationSnapshot snapshot)
    {
        double missing = ShipPhysicsProfile.Default.FuelMass - snapshot.Fuel;
        if (missing <= 1e-9)
        {
            return "бак полон";
        }

        int cost = Math.Max(0, (int)Math.Ceiling((missing * WorldSimulation.RefuelPricePerUnit) - 1e-9));
        return $"{cost} кр.";
    }

    private void DrawPanel(Rect2 rect)
    {
        DrawRect(rect, RunUiFormat.HudBg);
        DrawRect(rect, RunUiFormat.DimBorder, false, 1f);
    }

    private void DrawFeed(Font font, Vector2 size)
    {
        if (_entries.Count == 0)
        {
            return;
        }

        float x = size.X - FeedWidth - FeedRightMargin;
        float y = _feedTop;
        float bottomLimit = size.Y - FeedBottomReserve;
        float textWidth = FeedWidth - FeedTextPadX - 6f;

        // Новые уведомления сверху; старые уходят вниз и плавно гаснут в последнюю секунду.
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            NoticeEntry entry = _entries[i];
            if (entry.Remaining <= 0.0)
            {
                continue;
            }

            float alpha = (float)Math.Clamp(entry.Remaining / NoticeFadeSeconds, 0.0, 1.0);
            string fitted = RunUiFormat.FitMultiline(
                font,
                entry.Text,
                textWidth,
                FeedFontSize,
                MaxNoticeLines,
                out _);
            float textHeight = font.GetMultilineStringSize(fitted, HorizontalAlignment.Left, textWidth, FeedFontSize).Y;
            float boxHeight = textHeight + (FeedPadY * 2f);
            if (y + boxHeight > bottomLimit)
            {
                break;
            }

            Color accent = RunUiFormat.NoticeColor(entry.Kind);
            DrawRect(new Rect2(x, y, FeedWidth, boxHeight), RunUiFormat.WithAlpha(RunUiFormat.HudBg, RunUiFormat.HudBg.A * alpha));
            DrawRect(new Rect2(x, y, 3f, boxHeight), RunUiFormat.WithAlpha(accent, alpha));
            DrawRect(new Rect2(x, y, FeedWidth, boxHeight), RunUiFormat.WithAlpha(accent, 0.4f * alpha), false, 1f);
            DrawMultilineString(
                font,
                new Vector2(x + FeedTextPadX, y + FeedPadY),
                fitted,
                HorizontalAlignment.Left,
                textWidth,
                FeedFontSize,
                MaxNoticeLines,
                RunUiFormat.WithAlpha(accent.Lerp(RunUiFormat.TextMain, 0.35f), alpha));
            y += boxHeight + FeedEntryGap;
        }
    }
}
