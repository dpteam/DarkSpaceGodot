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
using DarkSpace.Core.UI;
using DarkSpace.Gameplay.Ship;
using DarkSpace.UI.Hud;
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
/// <para>
/// Раздел настроек «ИНТЕРФЕЙС / HUD» применяется здесь же, без переписывания вёрстки:
/// <see cref="HudVisibilityPolicy"/> решает, какие секции рисовать (минимальный режим, трекер,
/// лента), а <see cref="HudSettingsAccess.ApplyOpacity"/> задаёт общую непрозрачность узла.
/// </para>
/// </remarks>
public partial class RunHudOverlay : Control
{
    // Раскладка берётся из единой модели зон 640×480 (HudLayoutZones): верхняя полоса смены,
    // правая колонка трекера/ленты, левые плашки розыска и компаса не пересекаются.
    private static readonly HudRect TopBarZone = HudLayoutZones.TopBar;
    private static readonly HudRect TrackerZone = HudLayoutZones.RightTracker;
    private static readonly HudRect FeedZone = HudLayoutZones.RightFeed;
    private static readonly HudRect CompassZone = HudLayoutZones.LeftCompass;
    private static readonly HudRect WantedZone = HudLayoutZones.LeftWanted;
    private const float TrackerToFeedGap = 4f;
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
    private readonly HudTransientCard _dockHint = new();
    private long _lastSeenNoticeId;
    private string _deadlineWarnedMissionKey = string.Empty;
    private float _blinkTime;
    private float _feedTop = FeedZone.Y;
    private bool _lastDocked;

    /// <summary>
    /// Компактный индикатор розыска для полётного HUD: уровень, полоса 0–6 и мигание при погоне.
    /// <see langword="null"/> — розыска нет, плашка не рисуется (нулевой розыск ничего не занимает).
    /// </summary>
    public WantedBadge? Wanted { get; set; }

    private struct NoticeEntry
    {
        public long Id;
        public NoticeKind Kind;
        public string Text;
        public double Remaining;
    }

    /// <summary>Компактные данные индикатора розыска для HUD полёта.</summary>
    public readonly struct WantedBadge
    {
        /// <summary>Текущий уровень розыска (1…MaxLevel; 0 не отображается).</summary>
        public int Level { get; init; }

        /// <summary>Максимальный уровень (сегментов на полосе).</summary>
        public int MaxLevel { get; init; }

        /// <summary>Название уровня («В розыске»).</summary>
        public string Title { get; init; }

        /// <summary>Прогресс до следующего уровня в permille (0…1000).</summary>
        public int ProgressPermille { get; init; }

        /// <summary>Идёт ли погоня (плашка мигает красным).</summary>
        public bool Chase { get; init; }

        /// <summary>Скрыт ли игрок (укрытие/фронтир).</summary>
        public bool Hidden { get; init; }

        /// <summary>Задолженность по штрафам в кредитах.</summary>
        public int FineDueCredits { get; init; }

        /// <summary>Собирает индикатор из модели розыска; <see langword="null"/> — розыска нет.</summary>
        /// <param name="model">Модель розыска.</param>
        public static WantedBadge? FromModel(Core.Law.WantedUiModel? model)
        {
            if (model is null || !model.HasWanted)
            {
                return null;
            }

            return new WantedBadge
            {
                Level = model.Level,
                MaxLevel = Math.Max(1, model.MaxLevel),
                Title = model.LevelTitle,
                ProgressPermille = model.ProgressPermille,
                Chase = model.Chase,
                Hidden = model.Hidden,
                FineDueCredits = model.FineDueCredits,
            };
        }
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
        HudSettingsAccess.ApplyOpacity(this);
        _blinkTime += (float)delta;
        if (Snapshot is { } snapshot)
        {
            IngestNotices(snapshot.Notices);
            CheckDeadlineWarning(snapshot);
            TrackDockHint(snapshot);
        }
        else
        {
            _deadlineWarnedMissionKey = string.Empty;
            _dockHint.Hide();
            _lastDocked = false;
        }

        if (HudVisible)
        {
            double dt = Math.Max(0.0, delta);
            _dockHint.Tick(dt);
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

    /// <summary>
    /// Станционная подсказка «контракта нет» — событие стыковки, а не постоянная плашка: она
    /// показывается коротким окном после дока и не висит до конца смены. Пока HUD скрыт модалкой,
    /// окно не тикает, поэтому после закрытия панели подсказка ещё успевает вернуться.
    /// </summary>
    private void TrackDockHint(SimulationSnapshot snapshot)
    {
        bool docked = snapshot.DockedStation;
        if (docked != _lastDocked)
        {
            _lastDocked = docked;
            if (docked && snapshot.Mission is null)
            {
                _dockHint.Show();
            }
            else
            {
                _dockHint.Hide();
            }
        }

        if (snapshot.Mission is not null)
        {
            _dockHint.Hide();
        }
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

        // Настройки HUD читаются каждый кадр: панель «Графика и эффекты → HUD» меняет вид живьём.
        HudSettings hud = HudSettingsAccess.Current;
        DrawTopStrip(font, snapshot, size);
        if (HudVisibilityPolicy.ShowWantedBadge(hud))
        {
            DrawWantedBadge(font);
        }

        if (HudVisibilityPolicy.ShowContractCompass(hud))
        {
            DrawContractCompass(font, snapshot);
        }

        if (HudVisibilityPolicy.ShowContractTracker(hud))
        {
            DrawMissionTracker(font, snapshot, size);
        }
        else
        {
            // Трекера нет — лента поднимается к верхней границе своей зоны, а не к пустоте.
            _feedTop = TrackerZone.Y;
        }

        if (HudVisibilityPolicy.ShowNoticeFeed(hud))
        {
            DrawFeed(font, size);
        }
    }

    /// <summary>
    /// Индикатор розыска: полоса сегментов 0–6, название уровня, остаток до следующего и штраф.
    /// При погоне плашка мигает красным, в укрытии — приглушённая cyan-рамка. Нулевой розыск
    /// ничего не рисует: обычный HUD не сдвигается.
    /// </summary>
    private void DrawWantedBadge(Font font)
    {
        if (Wanted is not { } badge)
        {
            return;
        }

        bool bright = WantedUiBlink();
        Color accent = badge.Chase
            ? (bright ? RunUiFormat.Red : new Color(0.46f, 0.12f, 0.1f))
            : badge.Hidden ? RunUiFormat.Cyan : RunUiFormat.Yellow;
        var rect = new Rect2(WantedZone.X, WantedZone.Y, WantedZone.Width, WantedZone.Height);
        DrawRect(rect, RunUiFormat.HudBg);
        DrawRect(rect, RunUiFormat.WithAlpha(accent, 0.8f), false, 1f);
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 3f, rect.Size.Y), accent);

        string line = "РОЗЫСК " + badge.Level.ToString(CultureInfo.InvariantCulture) + "/"
            + badge.MaxLevel.ToString(CultureInfo.InvariantCulture)
            + (badge.Hidden ? " · СКРЫТ" : string.Empty);
        DrawString(
            font,
            new Vector2(rect.Position.X + 8f, rect.Position.Y + 11f),
            RunUiFormat.FitSingleLine(font, line, rect.Size.X - 14f, 10),
            HorizontalAlignment.Left,
            -1f,
            10,
            accent);

        const float cellWidth = 9f;
        const float cellHeight = 5f;
        const float cellGap = 2f;
        float cellY = rect.Position.Y + 15f;
        for (int i = 0; i < badge.MaxLevel; i++)
        {
            var cell = new Rect2(rect.Position.X + 8f + (i * (cellWidth + cellGap)), cellY, cellWidth, cellHeight);
            bool filled = i < badge.Level;
            DrawRect(cell, filled ? accent : new Color(0.1f, 0.14f, 0.2f, 0.9f));
            DrawRect(cell, RunUiFormat.WithAlpha(RunUiFormat.DimBorder, 0.7f), false, 1f);
        }

        string tail = badge.Chase
            ? "ПОГОНЯ"
            : badge.FineDueCredits > 0
                ? $"долг {badge.FineDueCredits.ToString("0", CultureInfo.InvariantCulture)} кр."
                : "до " + (badge.Level + 1).ToString(CultureInfo.InvariantCulture) + ": "
                    + (badge.ProgressPermille / 10).ToString(CultureInfo.InvariantCulture) + "%";
        DrawString(
            font,
            new Vector2(rect.Position.X + 8f + (badge.MaxLevel * (cellWidth + cellGap)) + 4f, cellY + 6f),
            RunUiFormat.FitSingleLine(font, tail, rect.Size.X - (badge.MaxLevel * (cellWidth + cellGap)) - 18f, 9),
            HorizontalAlignment.Left,
            -1f,
            9,
            badge.Chase ? accent : RunUiFormat.TextDim);
    }

    private bool WantedUiBlink()
        => (int)(_blinkTime / (float)Core.Law.WantedUiPolicy.ChaseBlinkPeriodSeconds) % 2 == 0;

    /// <summary>
    /// C4: локальное предупреждение о скором дедлайне контракта (один раз на контракт).
    /// Порог считается по доле срока (25 %, но не позже 60 с), иначе длинный контракт
    /// предупреждал бы игрока уже на последних секундах.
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
        if (remaining > 0.0
            && remaining <= MissionDeadline.WarningThreshold(mission.Offer.DeadlineSeconds))
        {
            _deadlineWarnedMissionKey = key;
            PushLocalToast(
                NoticeKind.Warning,
                $"Дедлайн контракта «{mission.Offer.Title}»: {RunUiFormat.RemainingLabel(remaining)}! "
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
            // Ядро не дублирует одинаковые записи, но повтор после истечения строки приходит с новым
            // Id: заменяем прежнюю строку с тем же текстом, чтобы в ленте она оставалась одна.
            for (int e = _entries.Count - 1; e >= 0; e--)
            {
                if (string.Equals(_entries[e].Text, notice.Text, StringComparison.Ordinal))
                {
                    _entries.RemoveAt(e);
                    break;
                }
            }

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
        float stripHeight = TopBarZone.Height;
        DrawRect(new Rect2(0f, 0f, w, stripHeight), RunUiFormat.PanelBg);
        DrawLine(new Vector2(0f, stripHeight), new Vector2(w, stripHeight), RunUiFormat.Green, 1.5f);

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
        // Правая колонка: координаты из модели зон (x=326..632, y=86..166), чтобы трекер не
        // залезал на верхний тост и строку цели.
        float x = TrackerZone.X;
        float y = TrackerZone.Y;
        float w = TrackerZone.Width;

        if (snapshot.Mission is { } mission)
        {
            DrawMissionTrackerActive(font, snapshot, mission, x, y, w);
            return;
        }

        // Без контракта постоянная плашка не нужна: в полёте она молчит, а на станции
        // достаточно одной короткой строки «где взять контракт» — коротким окном после дока.
        _feedTop = TrackerZone.Y;
        if (!snapshot.DockedStation || !_dockHint.IsVisible)
        {
            return;
        }

        const float height = 24f;
        DrawPanel(new Rect2(x, y, w, height));
        DrawString(
            font,
            new Vector2(x + 8f, y + 15f),
            Controls.Format("Контракта нет · {board} — доска на станции"),
            HorizontalAlignment.Left,
            -1f,
            TrackerFont,
            RunUiFormat.TextDim);
        _feedTop = y + height + TrackerToFeedGap;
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
        float h = surveyInProgress ? 74f : 62f;
        DrawPanel(new Rect2(x, y, w, h));

        RareContractKind rareKind = RareContractWrappers.Classify(offer);
        bool rare = rareKind != RareContractKind.None;
        string trackerTitle = rare
            ? $"{RareContractWrappers.ShortBadge} · {RareContractWrappers.DisplayName(rareKind)}"
            : $"КОНТРАКТ · {RunUiFormat.TypeTitle(offer.Type)}";
        DrawString(
            font,
            new Vector2(x + 8f, y + 15f),
            RunUiFormat.FitSingleLine(font, trackerTitle, w - 96f, TrackerFont),
            HorizontalAlignment.Left,
            -1f,
            TrackerFont,
            rare ? RunUiFormat.Yellow : RunUiFormat.Green);
        Color deadlineColor = QuickWinUi.DeadlineColor(deadlineRemaining, offer.DeadlineSeconds);
        bool deadlineUrgent = MissionDeadline.LevelFor(deadlineRemaining, offer.DeadlineSeconds)
            is MissionDeadline.Level.Urgent or MissionDeadline.Level.Expired;
        if (deadlineUrgent)
        {
            // Красное мигание на срочном пороге (10 % срока, но не позже 30 с) — как у таймера смены.
            bool bright = (int)(_blinkTime / (float)TimerBlinkPeriod) % 2 == 0;
            deadlineColor = bright ? RunUiFormat.Red : new Color(0.48f, 0.1f, 0.1f);
        }

        DrawString(
            font,
            new Vector2(x + w - 96f, y + 15f),
            $"Срок {RunUiFormat.Deadline(deadlineRemaining)}",
            HorizontalAlignment.Right,
            88f,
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
            footer = $"Награда {offer.RewardCredits} кр · {Controls.Format("{board}")} — доска";
        }
        else
        {
            // Квота и остаток уже в верхней строке смены: в трекере только награда и репутация.
            footer = $"+{offer.RewardCredits} кр · Реп. +{offer.RewardReputation}";
        }

        DrawString(
            font,
            new Vector2(x + 8f, footerBaseline),
            RunUiFormat.FitSingleLine(font, footer, w - 16f, TrackerSmallFont),
            HorizontalAlignment.Left,
            -1f,
            TrackerSmallFont,
            RunUiFormat.TextDim);

        // Контекстные подсказки (F/G/N/J) живут в строке цели и короткой подсказке Hud/Help;
        // трекер остаётся компактным и не дублирует их.
        _feedTop = y + h + TrackerToFeedGap;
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
        }
        else
        {
            if (offer.TargetBodyIndex < 0 || offer.TargetBodyIndex >= Model.BodyCount)
            {
                return;
            }

            targetPosition = Model.BodyPosition(offer.TargetBodyIndex, source.SimTime);
            targetName = Model.Body(offer.TargetBodyIndex).Planet.Name;
        }

        Vector3D relative = targetPosition - source.Position;
        double distanceAu = relative.Length;
        (double forward, double strafe, double lift) = ShipAxes.WorldToLocal(source.Orientation, relative);
        double yaw = Math.Atan2(strafe, forward);
        double yawDegrees = yaw * 180.0 / Math.PI;
        double bearing = (yawDegrees + 360.0) % 360.0;
        string sector = CompassSector(yawDegrees);
        _ = lift;

        // Компас живёт в собственной зоне под плашкой розыска и не сдвигается/не перекрывает её.
        float x = CompassZone.X;
        float y = CompassZone.Y;
        float w = CompassZone.Width;
        float h = CompassZone.Height;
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
            ? "СДАТЬ: " + targetName
            : targetName;
        DrawString(
            font,
            new Vector2(x + 38f, y + 15f),
            RunUiFormat.FitSingleLine(font, title, w - 44f, 11),
            HorizontalAlignment.Left,
            -1f,
            11,
            accent);

        // Курс/дистанция без постоянных подсказок клавиш: когда автопилот включён, об этом
        // говорит короткая метка «АВТО». Полные клавиши — в путеводителе (H/F1).
        string line2 = $"{FlightScaleBands.FormatDistanceAu(distanceAu)} · {sector} "
            + bearing.ToString("000", CultureInfo.InvariantCulture) + "°"
            + (snapshot.AutoNav.Active ? " · АВТО" : string.Empty);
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

        float x = FeedZone.X;
        float y = Math.Max(_feedTop, FeedZone.Y);
        float bottomLimit = FeedZone.Bottom;
        float feedWidth = FeedZone.Width;
        float textWidth = feedWidth - FeedTextPadX - 6f;

        // Новые уведомления сверху; старые уходят вниз и плавно гаснут в последнюю секунду.
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            NoticeEntry entry = _entries[i];
            if (entry.Remaining <= 0.0)
            {
                continue;
            }

            float alpha = (float)Math.Clamp(entry.Remaining / NoticeFadeSeconds, 0.0, 1.0);
            // Перенос по словам: два уведомления (стыковка/отстыковка) не обрезаются посреди
            // слова и не выходят за ширину ленты; в последней строке — многоточие.
            IReadOnlyList<string> lines = HudTextLayout.WrapWordsMeasured(
                entry.Text,
                text => font.GetStringSize(text, HorizontalAlignment.Left, -1f, FeedFontSize).X,
                textWidth,
                MaxNoticeLines);
            if (lines.Count == 0)
            {
                continue;
            }

            string fitted = string.Join("\n", lines);
            float textHeight = font.GetMultilineStringSize(fitted, HorizontalAlignment.Left, textWidth, FeedFontSize).Y;
            float boxHeight = textHeight + (FeedPadY * 2f);
            if (y + boxHeight > bottomLimit)
            {
                break;
            }

            Color accent = RunUiFormat.NoticeColor(entry.Kind);
            DrawRect(new Rect2(x, y, feedWidth, boxHeight), RunUiFormat.WithAlpha(RunUiFormat.HudBg, RunUiFormat.HudBg.A * alpha));
            DrawRect(new Rect2(x, y, 3f, boxHeight), RunUiFormat.WithAlpha(accent, alpha));
            DrawRect(new Rect2(x, y, feedWidth, boxHeight), RunUiFormat.WithAlpha(accent, 0.4f * alpha), false, 1f);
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
