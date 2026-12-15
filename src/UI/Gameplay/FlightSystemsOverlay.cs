using System;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Gameplay.Ship;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Игровой HUD систем полёта V2 (PS1, 640×480): режим скорости (импульс/суперкруиз/«Каскадёр»),
/// панель активной автонавигации (фаза, цель, дистанция, прогресс, ETA, топливо), статус
/// «Каскадёра» (зарядка, стадии транзита, кулдаун) и контекстные подсказки клавиш.
/// </summary>
/// <remarks>
/// <para>
/// Панель располагается слева под штатным блоком «Статус» (x = 8..288, y ≥ 104) и не пересекается
/// с трекером контракта/лентой уведомлений справа (x ≥ 326), прицелом в центре и приборной
/// панелью внизу. Все данные берутся из <see cref="SimulationSnapshot"/> (поля v7 <c>SpeedMode</c>,
/// <c>AutoNav</c>, <c>CascadeDrive</c>) и <see cref="StarSystemModel"/>; никаких правил игры здесь нет.
/// </para>
/// <para>
/// Ввод не перехватывается (<see cref="Control.MouseFilter"/> = <c>Ignore</c>); видимостью управляет
/// <c>SystemFlightView</c> (панель скрывается в модальных панелях и «Полётном листе»).
/// </para>
/// </remarks>
public partial class FlightSystemsOverlay : Control
{
    private const float PanelX = 8.0f;
    private const float PanelWidth = 280.0f;
    private const float PanelGap = 4.0f;
    private const float StartY = 104.0f;
    private const float PadX = 8.0f;
    private const int TitleFont = 11;
    private const int LineFont = 10;
    private const int SmallFont = 9;

    private static readonly Color Violet = new(0.78f, 0.55f, 1.0f);
    private static readonly Color ModeColor = new(0.95f, 0.97f, 1.0f);

    /// <summary>Последний дискретный снимок симуляции (состояние систем).</summary>
    public SimulationSnapshot? Snapshot { get; set; }

    /// <summary>Прогресс удержания выхода в меню 0..1 (0 — не показывать).</summary>
    public float HoldProgress { get; set; }

    /// <summary>Подпись удержания выхода в меню.</summary>
    public string HoldLabel { get; set; } = string.Empty;

    /// <summary>Интерполированный снимок (используется для согласованности с остальным HUD).</summary>
    public SimulationSnapshot? Present { get; set; }

    /// <summary>Модель текущей системы (имена целей, дистанция до станции).</summary>
    public StarSystemModel? Model { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        SimulationSnapshot? snapshot = Snapshot;
        if (snapshot is null)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(640.0f, 480.0f);
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        float y = StartY;
        y = DrawSpeedMode(font, snapshot, y);
        y += PanelGap;

        bool showAutoNav = snapshot.AutoNav.Active || snapshot.AutoNav.Phase == AutoNavPhase.Arrived;
        if (showAutoNav)
        {
            y = DrawAutoNav(font, snapshot, y);
            y += PanelGap;
        }

        y = DrawCascade(font, snapshot, y);
        y += PanelGap;
        DrawContextHints(font, snapshot, y);
        DrawHold(font);
    }

    private void DrawHold(Font font)
    {
        if (HoldProgress <= 0.001f)
        {
            return;
        }

        const float barX = 190.0f;
        const float barY = 392.0f;
        const float barW = 260.0f;
        const float barH = 6.0f;
        float progress = Mathf.Clamp(HoldProgress, 0.0f, 1.0f);
        if (!string.IsNullOrEmpty(HoldLabel) && font is not null)
        {
            DrawString(
                font,
                new Vector2(barX, barY - 5.0f),
                RunUiFormat.FitSingleLine(font, HoldLabel, barW, LineFont),
                HorizontalAlignment.Center,
                barW,
                LineFont,
                RunUiFormat.Cyan);
        }

        DrawRect(new Rect2(barX - 2.0f, barY - 2.0f, barW + 4.0f, barH + 4.0f), new Color(0.012f, 0.02f, 0.045f, 0.86f));
        DrawRect(new Rect2(barX, barY, barW, barH), new Color(0.10f, 0.14f, 0.22f, 1.0f));
        DrawRect(new Rect2(barX, barY, barW * progress, barH), RunUiFormat.Yellow);
    }

    private float DrawSpeedMode(Font font, SimulationSnapshot snapshot, float y)
    {
        const float height = 24.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        Color color = snapshot.SpeedMode switch
        {
            FlightSpeedMode.Supercruise => RunUiFormat.Cyan,
            FlightSpeedMode.Cascade => Violet,
            _ => RunUiFormat.Green,
        };
        string mode = snapshot.SpeedMode switch
        {
            FlightSpeedMode.Supercruise => "СУПЕРКРУИЗ",
            FlightSpeedMode.Cascade => "КАСКАДЁР",
            _ => "ИМПУЛЬС",
        };
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 16.0f),
            "РЕЖИМ: " + mode,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            color);
        string speed = snapshot.SpeedMode == FlightSpeedMode.Cascade
            ? CascadeShortStatus(snapshot.CascadeDrive)
            : FlightScaleBands.FormatSpeedAu(snapshot.Speed, snapshot.Supercruise);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 16.0f, speed, SmallFont, ModeColor);
        return y + height;
    }

    private float DrawAutoNav(Font font, SimulationSnapshot snapshot, float y)
    {
        AutoNavSnapshot auto = snapshot.AutoNav;
        const float height = 68.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        Color titleColor = auto.Phase == AutoNavPhase.Arrived ? RunUiFormat.Green : RunUiFormat.Cyan;
        string rightHint = Controls.Format(auto.Active ? "{autonav} — отмена" : "{autonav} — снова");
        float hintWidth = font.GetStringSize(rightHint, HorizontalAlignment.Left, -1.0f, SmallFont).X;
        string title = "АВТОНАВИГАЦИЯ · " + AutoNavPhaseTitle(auto.Phase);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 14.0f),
            RunUiFormat.FitSingleLine(font, title, PanelWidth - (PadX * 2.0f) - hintWidth - 6.0f, TitleFont),
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            titleColor);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 14.0f, rightHint, SmallFont, RunUiFormat.TextDim);

        string target = TargetName(auto.TargetKind, auto.TargetBodyIndex, snapshot);
        string targetLine = "Цель: " + target + " · " + FlightScaleBands.FormatDistanceAu(auto.DistanceAu);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 27.0f),
            RunUiFormat.FitSingleLine(font, targetLine, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.TextMain);

        double progress = Math.Clamp(auto.Progress, 0.0, 1.0);
        string progressLine = "Прогресс " + ((int)Math.Round(progress * 100.0)).ToString(CultureInfo.InvariantCulture)
            + "% · ETA " + RunUiFormat.Time(auto.EtaSeconds);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 40.0f),
            progressLine,
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.TextMain);

        string fuelLine = "Топливо: нужно " + auto.FuelRequired.ToString("0.00", CultureInfo.InvariantCulture)
            + " / есть " + snapshot.Fuel.ToString("0.0", CultureInfo.InvariantCulture);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 53.0f),
            RunUiFormat.FitSingleLine(font, fuelLine, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            auto.FuelSufficient ? RunUiFormat.TextDim : RunUiFormat.Red);

        DrawBar(new Rect2(PanelX + PadX, y + 58.0f, PanelWidth - (PadX * 2.0f), 6.0f), (float)progress, titleColor);
        return y + height;
    }

    private float DrawCascade(Font font, SimulationSnapshot snapshot, float y)
    {
        CascadeDriveSnapshot cascade = snapshot.CascadeDrive;
        switch (cascade.Phase)
        {
            case CascadeDrivePhase.Charging:
                return DrawCascadeCharging(font, snapshot, cascade, y);
            case CascadeDrivePhase.Stage1:
            case CascadeDrivePhase.Stage2:
            case CascadeDrivePhase.Stage3:
                return DrawCascadeTransit(font, snapshot, cascade, y);
            case CascadeDrivePhase.Cooldown:
                return DrawCascadeCooldown(font, cascade, y);
            default:
                return DrawCascadeIdle(font, snapshot, cascade, y);
        }
    }

    private float DrawCascadeIdle(Font font, SimulationSnapshot snapshot, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 24.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 16.0f),
            "КАСКАДЁР: ГОТОВ",
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            RunUiFormat.Green);
        bool hasTarget = snapshot.TargetBodyIndex >= 0 || snapshot.TargetBodyIndex == WorldSimulation.StationTargetIndex;
        string hint = hasTarget ? Controls.Format("{cascade} — прыжок") : Controls.Format("{cascade} — нужна цель ({target_next})");
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 16.0f, hint, SmallFont, RunUiFormat.Cyan);
        return y + height;
    }

    private float DrawCascadeCharging(Font font, SimulationSnapshot snapshot, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 52.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        double progress = Math.Clamp(cascade.ChargeProgress, 0.0, 1.0);
        string title = "КАСКАДЁР: ЗАРЯД " + ((int)Math.Round(progress * 100.0)).ToString(CultureInfo.InvariantCulture) + "%";
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 15.0f),
            title,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            RunUiFormat.Yellow);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 15.0f, Controls.Format("{cascade} — отмена"), SmallFont, RunUiFormat.Yellow);
        DrawBar(new Rect2(PanelX + PadX, y + 21.0f, PanelWidth - (PadX * 2.0f), 8.0f), (float)progress, RunUiFormat.Yellow);
        string line = "Цена " + cascade.FuelCost.ToString("0.00", CultureInfo.InvariantCulture)
            + " топл. · " + TargetName(cascade.TargetKind, cascade.TargetBodyIndex, snapshot);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 44.0f),
            RunUiFormat.FitSingleLine(font, line, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.TextMain);
        return y + height;
    }

    private float DrawCascadeTransit(Font font, SimulationSnapshot snapshot, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 52.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        int stage = Math.Clamp(cascade.Stage, 1, WorldSimulation.CascadeStageCount);
        string title = "КАСКАД " + stage.ToString(CultureInfo.InvariantCulture) + "/"
            + WorldSimulation.CascadeStageCount.ToString(CultureInfo.InvariantCulture)
            + " · " + CascadeStageTitle(cascade.Phase);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 15.0f),
            title,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            Violet);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 15.0f, "транзит", SmallFont, RunUiFormat.TextDim);
        DrawBar(
            new Rect2(PanelX + PadX, y + 21.0f, PanelWidth - (PadX * 2.0f), 8.0f),
            (float)Math.Clamp(cascade.StageProgress, 0.0, 1.0),
            Violet);
        string line = "Отмена недоступна · " + TargetName(cascade.TargetKind, cascade.TargetBodyIndex, snapshot);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 44.0f),
            RunUiFormat.FitSingleLine(font, line, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.TextMain);
        return y + height;
    }

    private float DrawCascadeCooldown(Font font, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 34.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        double total = Math.Max(1e-6, cascade.CooldownSeconds);
        double remaining = Math.Clamp(cascade.CooldownRemainingSeconds, 0.0, total);
        string title = "КУЛДАУН " + remaining.ToString("0.0", CultureInfo.InvariantCulture) + " с";
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 15.0f),
            title,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            RunUiFormat.Cyan);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 15.0f, "КАСКАДЁР", SmallFont, RunUiFormat.TextDim);
        DrawBar(
            new Rect2(PanelX + PadX, y + 21.0f, PanelWidth - (PadX * 2.0f), 6.0f),
            (float)(remaining / total),
            RunUiFormat.Cyan);
        return y + height;
    }

    private float DrawContextHints(Font font, SimulationSnapshot snapshot, float y)
    {
        const float height = 36.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        BuildContextHintLines(snapshot, out string first, out string second);
        float maxWidth = PanelWidth - (PadX * 2.0f);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 14.0f),
            RunUiFormat.FitSingleLine(font, first, maxWidth, LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.Cyan);
        if (second.Length > 0)
        {
            DrawString(
                font,
                new Vector2(PanelX + PadX, y + 27.0f),
                RunUiFormat.FitSingleLine(font, second, maxWidth, LineFont),
                HorizontalAlignment.Left,
                -1.0f,
                LineFont,
                RunUiFormat.Cyan);
        }

        return y + height;
    }

    private void BuildContextHintLines(SimulationSnapshot snapshot, out string first, out string second)
    {
        second = string.Empty;
        if (snapshot.Landing.Phase == LandingPhase.Descent || snapshot.Landing.Phase == LandingPhase.Takeoff)
        {
            first = "Идёт посадка/взлёт — управление заблокировано";
            return;
        }

        if (snapshot.Landing.Phase == LandingPhase.Landed)
        {
            first = snapshot.Fuel + 1e-9 < LandingProfile.LandingFuelCost + LandingProfile.TakeoffFuelCost
                ? Controls.Format("{land} — взлёт (мало топлива)")
                : Controls.Format("{land} — взлёт");
            return;
        }

        if (snapshot.DockedStation)
        {
            first = Controls.Format("{interact} — сойти на станцию · {thrust_forward} — отход");
            return;
        }

        var proximity = new System.Collections.Generic.List<string>(2);
        bool targetSelected = snapshot.TargetBodyIndex == WorldSimulation.StationTargetIndex
            || (snapshot.TargetBodyIndex >= 0 && Model is not null && snapshot.TargetBodyIndex < Model.BodyCount);
        if (Model is not null && snapshot.TargetBodyIndex >= 0 && snapshot.TargetBodyIndex < Model.BodyCount)
        {
            SystemBody body = Model.Body(snapshot.TargetBodyIndex);
            double distance = Model.DistanceToBody(snapshot.TargetBodyIndex, snapshot.Position, snapshot.SimTime);
            if (distance <= Model.LandingApproachRadius(snapshot.TargetBodyIndex))
            {
                proximity.Add(body.Planet.Type == PlanetType.GasGiant ? "посадка невозможна (газ. гигант)" : Controls.Format("{land} — посадка"));
            }
        }

        if (Model is not null && Model.HasStation)
        {
            double stationDistance = Model.DistanceToStation(snapshot.Position, snapshot.SimTime);
            if (stationDistance <= Model.StationCaptureRadius)
            {
                proximity.Add(Controls.Format("{dock} — стыковка"));
            }
        }

        first = proximity.Count > 0
            ? string.Join(" · ", proximity)
            : Controls.Format(targetSelected ? "{target_next} — сменить цель" : "{target_next} — выбрать цель");

        if (!targetSelected)
        {
            return;
        }

        AutoNavSnapshot auto = snapshot.AutoNav;
        string autoHint = Controls.Format(auto.Active ? "{autonav} — отмена автопилота" : "{autonav} — автонавигация");
        CascadeDriveSnapshot cascade = snapshot.CascadeDrive;
        string cascadeHint = cascade.Phase switch
        {
            CascadeDrivePhase.Charging => Controls.Format("{cascade} — отмена зарядки"),
            CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3 => Controls.Format("{cascade} — идёт транзит"),
            _ => Controls.Format("{cascade} — Каскадёр"),
        };
        second = autoHint + " · " + cascadeHint;
    }

    private string TargetName(NavigationTargetKind kind, int bodyIndex, SimulationSnapshot snapshot)
    {
        switch (kind)
        {
            case NavigationTargetKind.Station:
                if (Model?.Station is { } station)
                {
                    return station.Name;
                }

                return string.IsNullOrWhiteSpace(snapshot.StationName) ? "станция" : snapshot.StationName;

            case NavigationTargetKind.Body:
                if (Model is not null && bodyIndex >= 0 && bodyIndex < Model.BodyCount)
                {
                    return Model.Body(bodyIndex).Planet.Name;
                }

                return "планета";

            default:
                return snapshot.TargetBodyIndex >= 0 && Model is not null && snapshot.TargetBodyIndex < Model.BodyCount
                    ? Model.Body(snapshot.TargetBodyIndex).Planet.Name
                    : "нет цели";
        }
    }

    private static string AutoNavPhaseTitle(AutoNavPhase phase) => phase switch
    {
        AutoNavPhase.Align => "РАЗВОРОТ",
        AutoNavPhase.Cruise => "СУПЕРКРУИЗ",
        AutoNavPhase.Approach => "ЗАХОД",
        AutoNavPhase.Brake => "ТОРМОЖЕНИЕ",
        AutoNavPhase.Arrived => "ПРИБЫТИЕ",
        AutoNavPhase.Aborted => "ПРЕРВАНА",
        AutoNavPhase.Denied => "ОТКАЗ",
        _ => "ОЖИДАНИЕ",
    };

    private static string CascadeStageTitle(CascadeDrivePhase phase) => phase switch
    {
        CascadeDrivePhase.Stage1 => "ПОДЪЁМ",
        CascadeDrivePhase.Stage2 => "ПЕРЕНОС",
        CascadeDrivePhase.Stage3 => "СПУСК",
        _ => "ТРАНЗИТ",
    };

    private static string CascadeShortStatus(CascadeDriveSnapshot cascade) => cascade.Phase switch
    {
        CascadeDrivePhase.Charging => "ЗАРЯД " + ((int)Math.Round(Math.Clamp(cascade.ChargeProgress, 0.0, 1.0) * 100.0)).ToString(CultureInfo.InvariantCulture) + "%",
        CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3 => "КАСКАД " + Math.Clamp(cascade.Stage, 1, WorldSimulation.CascadeStageCount).ToString(CultureInfo.InvariantCulture) + "/" + WorldSimulation.CascadeStageCount.ToString(CultureInfo.InvariantCulture),
        CascadeDrivePhase.Cooldown => "КУЛДАУН " + cascade.CooldownRemainingSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " с",
        _ => "ГОТОВ",
    };

    private void DrawPanel(Rect2 rect)
    {
        DrawRect(rect, RunUiFormat.HudBg);
        DrawRect(rect, RunUiFormat.DimBorder, false, 1.0f);
    }

    private void DrawBar(Rect2 rect, float fraction, Color color)
    {
        DrawRect(rect, new Color(0.0f, 0.0f, 0.0f, 0.65f));
        DrawRect(rect, RunUiFormat.DimBorder, false, 1.0f);
        float clamped = Mathf.Clamp(fraction, 0.0f, 1.0f);
        if (clamped > 0.0f)
        {
            DrawRect(
                new Rect2(rect.Position.X + 1.0f, rect.Position.Y + 1.0f, Mathf.Max(0.0f, (rect.Size.X - 2.0f) * clamped), Mathf.Max(0.0f, rect.Size.Y - 2.0f)),
                color);
        }
    }

    private void DrawStringRight(Font font, float rightX, float baseline, string text, int fontSize, Color color)
    {
        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        DrawString(font, new Vector2(rightX - width, baseline), text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }
}
