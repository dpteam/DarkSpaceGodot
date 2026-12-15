using System;
using System.Collections.Generic;
using System.Globalization;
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

    private const float CompassX = 8f;
    private const float CompassY = 104f;
    private const float CompassWidth = 308f;
    private const float CompassHeight = 38f;

    private readonly List<NoticeEntry> _entries = new();
    private long _lastSeenNoticeId;
    private string _deadlineWarnedMissionKey = string.Empty;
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
            CheckDeadlineWarning(snapshot);
        }
        else
        {
            _deadlineWarnedMissionKey = string.Empty;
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
        DrawContractCompass(font, snapshot);
        DrawMissionTracker(font, snapshot, size);
        DrawFeed(font, size);
    }

    /// <summary>
    /// C4: локальное предупреждение за 30 секунд до дедлайна контракта (один раз на контракт).
    /// Раньше игрок узнавал о штрафе только из уведомления ядра после провала.
    /// </summary>
    private void CheckDeadlineWarning(SimulationSnapshot snapshot)
    {
        if (snapshot.Mission is not { } mission)
        {
            _deadlineWarnedMissionKey = string.Empty;
            return;
        }

        string key = mission.Offer.OfferIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ":"
            + mission.AcceptedAtSimTime.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        if (key != _deadlineWarnedMissionKey)
        {
            _deadlineWarnedMissionKey = string.Empty;
        }

        if (_deadlineWarnedMissionKey.Length > 0)
        {
            return;
        }

        double remaining = Math.Max(0.0, mission.DeadlineSimTime - snapshot.SimTime);
        if (remaining <= QuickWinUi.DeadlineUrgentSeconds && remaining > 0.0)
        {
            _deadlineWarnedMissionKey = key;
            PushLocalToast(
                NoticeKind.Warning,
                $"Дедлайн контракта «{mission.Offer.Title}»: осталось {RunUiFormat.Time(remaining)} с! "
                + "Сдайте контракт на станции (G) — иначе репутация −"
                + QuickWinUi.Int(WorldSimulation.MissionExpiredReputationPenalty) + ".");
        }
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
        Color deadlineColor = QuickWinUi.DeadlineColor(deadlineRemaining);
        if (deadlineRemaining <= QuickWinUi.DeadlineUrgentSeconds)
        {
            // Красное мигание на пороге 30 секунд — как у таймера смены на 10 секундах.
            bool bright = (int)(_blinkTime / (float)TimerBlinkPeriod) % 2 == 0;
            deadlineColor = bright ? RunUiFormat.Red : new Color(0.48f, 0.1f, 0.1f);
        }

        DrawString(
            font,
            new Vector2(x + w - 88f, y + 15f),
            $"Срок {RunUiFormat.Time(deadlineRemaining)}",
            HorizontalAlignment.Right,
            80f,
            TrackerSmallFont,
            deadlineColor);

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
            double earnedAfter = snapshot.Run.EarnedCredits + offer.RewardCredits;
            double remainingAfter = Math.Max(0.0, snapshot.Run.QuotaCredits - earnedAfter);
            footer = $"+{offer.RewardCredits} кр → {QuickWinUi.Int(earnedAfter)}/{QuickWinUi.Int(snapshot.Run.QuotaCredits)} (ост. {QuickWinUi.Int(remainingAfter)}) · Реп. +{offer.RewardReputation}";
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
        int cost = QuickWinUi.RefuelCost(snapshot.Fuel);
        return cost <= 0 ? "бак полон" : $"{cost} кр.";
    }

    /// <summary>
    /// C6: компас цели контракта — компактная плашка слева под статусом полёта со стрелкой
    /// к цели (планете или станции сдачи), расстоянием в а.е./км, курсом и подсказкой N.
    /// Работает по интерполированному снимку (Present), поэтому одинаково ведёт себя в
    /// одиночной игре, у хоста и у сетевого клиента (снимки 20 Гц).
    /// </summary>
    private void DrawContractCompass(Font font, SimulationSnapshot snapshot)
    {
        if (snapshot.Mission is not { } mission || Model is null)
        {
            return;
        }

        MissionOffer offer = mission.Offer;
        SimulationSnapshot source = Present ?? snapshot;
        bool readyToReport = mission.Status == MissionStatus.ReadyToReport;
        Vector3D targetPosition;
        string targetName;
        int targetIndex;
        if (readyToReport)
        {
            if (!Model.HasStation)
            {
                return;
            }

            targetPosition = Model.StationPosition(source.SimTime);
            targetName = Model.Station?.Name is { Length: > 0 } stationName
                ? stationName
                : string.IsNullOrEmpty(snapshot.StationName) ? "станция" : snapshot.StationName;
            targetIndex = WorldSimulation.StationTargetIndex;
        }
        else
        {
            if (offer.TargetBodyIndex < 0 || offer.TargetBodyIndex >= Model.BodyCount)
            {
                return;
            }

            targetPosition = Model.BodyPosition(offer.TargetBodyIndex, source.SimTime);
            targetName = Model.Body(offer.TargetBodyIndex).Planet.Name;
            targetIndex = offer.TargetBodyIndex;
        }

        Vector3D relative = targetPosition - source.Position;
        double distanceAu = relative.Length;
        (double forward, double strafe, double lift) = ShipAxes.WorldToLocal(source.Orientation, relative);
        double yaw = Math.Atan2(strafe, forward);
        double yawDegrees = yaw * 180.0 / Math.PI;
        double bearing = (yawDegrees + 360.0) % 360.0;
        string sector = CompassSector(yawDegrees);
        _ = lift;

        float x = CompassX;
        float y = CompassY;
        float w = CompassWidth;
        float h = CompassHeight;
        var rect = new Rect2(x, y, w, h);
        Color accent = readyToReport ? RunUiFormat.Green : RunUiFormat.Yellow;
        DrawRect(rect, RunUiFormat.HudBg);
        DrawRect(rect, RunUiFormat.WithAlpha(accent, 0.75f), false, 1f);
        DrawRect(new Rect2(x, y, 3f, h), accent);

        // Стрелка компаса: вверх — цель прямо по носу, вправо — справа по борту, вниз — за кормой.
        var center = new Vector2(x + 21f, y + (h * 0.5f));
        DrawArc(center, 12f, 0f, Mathf.Tau, 24, RunUiFormat.WithAlpha(accent, 0.55f), 1f);
        var direction = new Vector2((float)Math.Sin(yaw), -(float)Math.Cos(yaw));
        if (direction.LengthSquared() < 1e-6f)
        {
            direction = Vector2.Up;
        }

        direction = direction.Normalized();
        Vector2 tip = center + (direction * 9f);
        Vector2 tail = center - (direction * 6f);
        DrawLine(tail, tip, accent, 2f);
        var perpendicular = new Vector2(-direction.Y, direction.X);
        DrawLine(tip, center + (direction * 3f) + (perpendicular * 4f), accent, 2f);
        DrawLine(tip, center + (direction * 3f) - (perpendicular * 4f), accent, 2f);
        DrawRect(new Rect2(center.X - 1.5f, center.Y - 1.5f, 3f, 3f), accent);

        string title = readyToReport
            ? $"СДАТЬ: СТАНЦИЯ · {targetName}"
            : $"ЦЕЛЬ КОНТРАКТА · {targetName}";
        DrawString(
            font,
            new Vector2(x + 38f, y + 15f),
            RunUiFormat.FitSingleLine(font, title, w - 44f, 11),
            HorizontalAlignment.Left,
            -1f,
            11,
            accent);

        bool targetSelected = snapshot.TargetBodyIndex == targetIndex
            || (readyToReport && snapshot.TargetBodyIndex == WorldSimulation.StationTargetIndex);
        string navHint = targetSelected || snapshot.AutoNav.Active
            ? Controls.Format(snapshot.AutoNav.Active ? "{autonav} — отмена" : "{autonav} — автонавигация")
            : Controls.Format("{target_next} — навести · {autonav} — авто");
        string line2 =
            $"{FlightScaleBands.FormatDistanceAu(distanceAu)} · {sector} {bearing.ToString("000", CultureInfo.InvariantCulture)}° · {navHint}";
        DrawString(
            font,
            new Vector2(x + 38f, y + 31f),
            RunUiFormat.FitSingleLine(font, line2, w - 44f, 10),
            HorizontalAlignment.Left,
            -1f,
            10,
            RunUiFormat.TextMain);
    }

    private static string CompassSector(double yawDegrees)
    {
        double normalized = ((yawDegrees + 360.0) % 360.0 + 360.0) % 360.0;
        return normalized switch
        {
            <= 45.0 or >= 315.0 => "СПЕРЕДИ",
            < 135.0 => "СПРАВА",
            <= 225.0 => "СЗАДИ",
            _ => "СЛЕВА",
        };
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
