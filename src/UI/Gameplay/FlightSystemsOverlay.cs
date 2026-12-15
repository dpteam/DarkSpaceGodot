using System;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Gameplay.Ship;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Игровой HUD систем полёта V2 (PS1, 640×480): режим скорости (импульс/суперкруиз/«Каскадёр»),
/// топливо с числом и ценой заправки, панель активной автонавигации (фаза, цель, дистанция,
/// прогресс, ETA, топливо и прогноз остатка), статус «Каскадёра» (зарядка, стадии транзита,
/// кулдаун, причина отказа, цена прыжка в массе и % бака), предупреждение об автосбросе
/// суперкруиза у тела и контекстные подсказки клавиш.
/// </summary>
/// <remarks>
/// <para>
/// Панель располагается слева под компасом цели контракта (x = 8..288, y ≥ 146) и не пересекается
/// с компасом (y 104..142), трекером контракта/лентой уведомлений справа (x ≥ 326), прицелом
/// в центре, строкой помощи (y ≥ 330) и приборной панелью внизу. Все данные берутся из
/// <see cref="SimulationSnapshot"/> (поля v7 <c>SpeedMode</c>, <c>AutoNav</c>, <c>CascadeDrive</c>)
/// и <see cref="StarSystemModel"/>; никаких правил игры здесь нет.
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
    private const float PanelGap = 3.0f;
    private const float StartY = 146.0f;
    private const float PadX = 8.0f;
    private const int TitleFont = 11;
    private const int LineFont = 10;
    private const int SmallFont = 10;

    private const float AutoDropHorizonSeconds = 4.0f;
    private const float AutoDropProbeStepSeconds = 0.25f;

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
        y = DrawSpeedAndFuel(font, snapshot, y);
        y += PanelGap;

        bool cascadeBusy = snapshot.CascadeDrive.Phase is CascadeDrivePhase.Charging
            or CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3;
        AutoNavSnapshot auto = snapshot.AutoNav;
        bool showAutoNav = auto.Active
            || auto.Phase == AutoNavPhase.Arrived
            || (auto.Phase == AutoNavPhase.Denied && !cascadeBusy);
        if (showAutoNav)
        {
            y = DrawAutoNav(font, snapshot, y);
            y += PanelGap;
        }

        y = DrawCascade(font, snapshot, y);
        y += PanelGap;

        string autoDropWarning = ComputeAutoDropWarning(snapshot);
        if (autoDropWarning.Length > 0)
        {
            DrawAutoDropWarning(font, autoDropWarning, y);
        }
        else
        {
            DrawContextHints(font, snapshot, y);
        }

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

    /// <summary>Режим скорости и топливо: числовая масса, процент бака, шкала и цена заправки.</summary>
    private float DrawSpeedAndFuel(Font font, SimulationSnapshot snapshot, float y)
    {
        const float height = 36.0f;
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
            new Vector2(PanelX + PadX, y + 14.0f),
            "РЕЖИМ: " + mode,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            color);
        string speed = snapshot.SpeedMode == FlightSpeedMode.Cascade
            ? CascadeShortStatus(snapshot.CascadeDrive)
            : FlightScaleBands.FormatSpeedAu(snapshot.Speed, snapshot.Supercruise);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 14.0f, speed, SmallFont, ModeColor);

        double maxFuel = ShipPhysicsProfile.Default.FuelMass;
        double fuel = snapshot.Fuel;
        double fraction = QuickWinUi.FuelFraction(fuel);
        Color fuelColor = QuickWinUi.FuelColor(fuel);
        int percent = (int)Math.Round(fraction * 100.0);
        int refuelCost = QuickWinUi.RefuelCost(fuel);
        string refuelText = refuelCost > 0
            ? Controls.Format("{refuel}: ") + refuelCost.ToString(CultureInfo.InvariantCulture) + " кр."
            : "бак полон";
        string fuelLine = $"ТОПЛИВО {QuickWinUi.Number1(fuel)}/{QuickWinUi.Number1(maxFuel)} ед · {percent}% · {refuelText}";
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 27.0f),
            RunUiFormat.FitSingleLine(font, fuelLine, PanelWidth - (PadX * 2.0f), SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            fuelColor);
        DrawBar(new Rect2(PanelX + PadX, y + 30.0f, PanelWidth - (PadX * 2.0f), 4.0f), (float)fraction, fuelColor);
        return y + height;
    }

    /// <summary>Панель автонавигации: фаза, цель, прогресс, ETA, топливо с резервом и прогноз остатка.</summary>
    private float DrawAutoNav(Font font, SimulationSnapshot snapshot, float y)
    {
        AutoNavSnapshot auto = snapshot.AutoNav;
        const float height = 72.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        Color titleColor = auto.Phase switch
        {
            AutoNavPhase.Arrived => RunUiFormat.Green,
            AutoNavPhase.Denied => RunUiFormat.Red,
            _ => RunUiFormat.Cyan,
        };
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
            new Vector2(PanelX + PadX, y + 26.0f),
            RunUiFormat.FitSingleLine(font, targetLine, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.TextMain);

        double progress = Math.Clamp(auto.Progress, 0.0, 1.0);
        string progressLine = auto.Phase == AutoNavPhase.Denied
            ? "Отказ: " + QuickWinUi.AutoNavReasonText(auto.Reason)
            : "Прогресс " + ((int)Math.Round(progress * 100.0)).ToString(CultureInfo.InvariantCulture)
                + "% · ETA " + RunUiFormat.Time(auto.EtaSeconds);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 38.0f),
            RunUiFormat.FitSingleLine(font, progressLine, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            auto.Phase == AutoNavPhase.Denied ? RunUiFormat.Red : RunUiFormat.TextMain);

        string fuelLine = "Топливо: нужно " + QuickWinUi.Number1(auto.FuelRequired)
            + " · резерв " + QuickWinUi.Number1(WorldSimulation.AutoNavFuelReserve)
            + " · есть " + QuickWinUi.Number1(snapshot.Fuel);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 50.0f),
            RunUiFormat.FitSingleLine(font, fuelLine, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            auto.FuelSufficient ? RunUiFormat.TextMain : RunUiFormat.Red);

        double requiredWithReserve = auto.FuelRequired + WorldSimulation.AutoNavFuelReserve;
        double remaining = snapshot.Fuel - requiredWithReserve;
        int refuelCost = QuickWinUi.RefuelCost(snapshot.Fuel);
        string refuelHint = refuelCost > 0
            ? Controls.Format("{refuel}: ") + refuelCost.ToString(CultureInfo.InvariantCulture) + " кр."
            : "бак полон";
        string forecastLine;
        Color forecastColor;
        if (remaining < -1e-9)
        {
            forecastLine = "Не хватит " + QuickWinUi.Number1(-remaining)
                + " ед. — заправка на станции (" + refuelHint + ")";
            forecastColor = RunUiFormat.Red;
        }
        else
        {
            double remainingPct = QuickWinUi.FuelFraction(remaining) * 100.0;
            forecastLine = "Останется " + QuickWinUi.Number1(remaining) + " ед (" + ((int)Math.Round(remainingPct)).ToString(CultureInfo.InvariantCulture)
                + "% бака) · " + refuelHint;
            forecastColor = QuickWinUi.FuelColor(remaining);
        }

        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 62.0f),
            RunUiFormat.FitSingleLine(font, forecastLine, PanelWidth - (PadX * 2.0f), SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            forecastColor);

        DrawBar(new Rect2(PanelX + PadX, y + 65.0f, PanelWidth - (PadX * 2.0f), 5.0f), (float)progress, titleColor);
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
                return DrawCascadeCooldown(font, snapshot, cascade, y);
            default:
                return DrawCascadeIdle(font, snapshot, cascade, y);
        }
    }

    /// <summary>«Каскадёр» готов: цена прыжка в массе и % бака или причина последнего отказа.</summary>
    private float DrawCascadeIdle(Font font, SimulationSnapshot snapshot, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 32.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 14.0f),
            "КАСКАДЁР: ГОТОВ",
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            RunUiFormat.Green);
        bool hasTarget = snapshot.TargetBodyIndex >= 0 || snapshot.TargetBodyIndex == WorldSimulation.StationTargetIndex;
        string hint = hasTarget ? Controls.Format("{cascade} — прыжок") : Controls.Format("{cascade} — нужна цель ({target_next})");
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 14.0f, hint, SmallFont, RunUiFormat.Cyan);

        string reason = cascade.Reason;
        bool hasDenialReason = reason.Length > 0
            && reason is not ("charging" or "arrived" or "jump" or "cancelled" or "target-changed" or "dock-command" or "system-changed" or "run-abandoned");
        string secondLine;
        Color secondColor;
        if (hasDenialReason)
        {
            secondLine = "Причина: " + QuickWinUi.CascadeReasonText(reason);
            if (reason == "mass-lock")
            {
                secondLine += " · отойдите от тела (≥ 0.05 а.е.)";
            }
            else if (reason == "insufficient-fuel")
            {
                secondLine += " · заправка на станции (" + Controls.Format("{refuel}") + ")";
            }

            secondColor = RunUiFormat.Yellow;
        }
        else if (hasTarget && Model is not null && TryEstimateCascadeCost(snapshot, out double cost, out string targetName))
        {
            double maxFuel = ShipPhysicsProfile.Default.FuelMass;
            int costPct = (int)Math.Round(Math.Clamp(cost / Math.Max(1e-9, maxFuel), 0.0, 1.0) * 100.0);
            double after = snapshot.Fuel - cost;
            if (after < -1e-9)
            {
                secondLine = "Цена ≈" + QuickWinUi.Number1(cost) + " ед (" + costPct.ToString(CultureInfo.InvariantCulture)
                    + "% бака) · НЕ ХВАТИТ " + QuickWinUi.Number1(Math.Max(0.0, -after)) + " ед — нужна заправка";
                secondColor = RunUiFormat.Red;
            }
            else
            {
                secondLine = "Цена ≈" + QuickWinUi.Number1(cost) + " ед (" + costPct.ToString(CultureInfo.InvariantCulture)
                    + "% бака) · останется " + QuickWinUi.Number1(after) + " ед · " + targetName;
                secondColor = costPct >= 25 ? RunUiFormat.Yellow : RunUiFormat.TextMain;
            }
        }
        else if (hasTarget)
        {
            secondLine = "Цена прыжка зависит от дистанции до цели.";
            secondColor = RunUiFormat.TextDim;
        }
        else
        {
            secondLine = "Выберите цель (" + Controls.Format("{target_next}") + " / карта) — покажу цену и % бака.";
            secondColor = RunUiFormat.TextDim;
        }

        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 27.0f),
            RunUiFormat.FitSingleLine(font, secondLine, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            secondColor);
        return y + height;
    }

    private float DrawCascadeCharging(Font font, SimulationSnapshot snapshot, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 48.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        double progress = Math.Clamp(cascade.ChargeProgress, 0.0, 1.0);
        double remainingCharge = Math.Max(0.0, WorldSimulation.CascadeChargeSeconds * (1.0 - progress));
        string title = "КАСКАДЁР: ЗАРЯД " + ((int)Math.Round(progress * 100.0)).ToString(CultureInfo.InvariantCulture)
            + "% · " + QuickWinUi.Number1(remainingCharge) + " с";
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 14.0f),
            RunUiFormat.FitSingleLine(font, title, PanelWidth - (PadX * 2.0f) - 96.0f, TitleFont),
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            RunUiFormat.Yellow);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 14.0f, Controls.Format("{cascade} — отмена"), SmallFont, RunUiFormat.Yellow);
        DrawBar(new Rect2(PanelX + PadX, y + 19.0f, PanelWidth - (PadX * 2.0f), 7.0f), (float)progress, RunUiFormat.Yellow);

        double maxFuel = ShipPhysicsProfile.Default.FuelMass;
        int costPct = (int)Math.Round(Math.Clamp(cascade.FuelCost / Math.Max(1e-9, maxFuel), 0.0, 1.0) * 100.0);
        double after = snapshot.Fuel - cascade.FuelCost;
        string line = "Цена " + QuickWinUi.Number1(cascade.FuelCost) + " ед (" + costPct.ToString(CultureInfo.InvariantCulture)
            + "% бака) · останется " + QuickWinUi.Number1(Math.Max(0.0, after)) + " ед · "
            + TargetName(cascade.TargetKind, cascade.TargetBodyIndex, snapshot);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 41.0f),
            RunUiFormat.FitSingleLine(font, line, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            after < -1e-9 ? RunUiFormat.Red : RunUiFormat.TextMain);
        return y + height;
    }

    private float DrawCascadeTransit(Font font, SimulationSnapshot snapshot, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 48.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        int stage = Math.Clamp(cascade.Stage, 1, WorldSimulation.CascadeStageCount);
        string title = "КАСКАД " + stage.ToString(CultureInfo.InvariantCulture) + "/"
            + WorldSimulation.CascadeStageCount.ToString(CultureInfo.InvariantCulture)
            + " · " + CascadeStageTitle(cascade.Phase);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 14.0f),
            title,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            Violet);
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 14.0f, "транзит", SmallFont, RunUiFormat.TextDim);
        DrawBar(
            new Rect2(PanelX + PadX, y + 19.0f, PanelWidth - (PadX * 2.0f), 7.0f),
            (float)Math.Clamp(cascade.StageProgress, 0.0, 1.0),
            Violet);
        string line = "Отмена недоступна · " + TargetName(cascade.TargetKind, cascade.TargetBodyIndex, snapshot);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 41.0f),
            RunUiFormat.FitSingleLine(font, line, PanelWidth - (PadX * 2.0f), LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.TextMain);
        return y + height;
    }

    private float DrawCascadeCooldown(Font font, SimulationSnapshot snapshot, CascadeDriveSnapshot cascade, float y)
    {
        const float height = 32.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        double total = Math.Max(1e-6, cascade.CooldownSeconds);
        double remaining = Math.Clamp(cascade.CooldownRemainingSeconds, 0.0, total);
        string title = "КАСКАДЁР: КУЛДАУН " + QuickWinUi.Number1(remaining) + " с";
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 14.0f),
            title,
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            RunUiFormat.Cyan);
        string right = Controls.Format("{cascade} — ждите");
        DrawStringRight(font, PanelX + PanelWidth - PadX, y + 14.0f, right, SmallFont, RunUiFormat.TextDim);
        DrawBar(
            new Rect2(PanelX + PadX, y + 19.0f, PanelWidth - (PadX * 2.0f), 6.0f),
            (float)(remaining / total),
            RunUiFormat.Cyan);
        _ = snapshot;
        return y + height;
    }

    private void DrawContextHints(Font font, SimulationSnapshot snapshot, float y)
    {
        const float height = 30.0f;
        DrawPanel(new Rect2(PanelX, y, PanelWidth, height));
        BuildContextHintLines(snapshot, out string first, out string second);
        float maxWidth = PanelWidth - (PadX * 2.0f);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 12.0f),
            RunUiFormat.FitSingleLine(font, first, maxWidth, LineFont),
            HorizontalAlignment.Left,
            -1.0f,
            LineFont,
            RunUiFormat.Cyan);
        if (second.Length > 0)
        {
            DrawString(
                font,
                new Vector2(PanelX + PadX, y + 25.0f),
                RunUiFormat.FitSingleLine(font, second, maxWidth, LineFont),
                HorizontalAlignment.Left,
                -1.0f,
                LineFont,
                RunUiFormat.Cyan);
        }
    }

    /// <summary>
    /// Предупреждение об автосбросе суперкруиза у тела/станции: прогноз по текущей позиции и
    /// скорости до 4 секунд вперёд (тот же порог <c>SpeedLimitAt &lt; MaxSpeed</c>, что и в ядре).
    /// </summary>
    private string ComputeAutoDropWarning(SimulationSnapshot snapshot)
    {
        if (!snapshot.Supercruise || snapshot.SpeedMode != FlightSpeedMode.Supercruise || Model is null)
        {
            return string.Empty;
        }

        SimulationSnapshot source = Present ?? snapshot;
        double maxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        int probes = (int)Math.Round(AutoDropHorizonSeconds / AutoDropProbeStepSeconds);
        for (int step = 0; step <= probes; step++)
        {
            double dt = step * AutoDropProbeStepSeconds;
            double time = source.SimTime + dt;
            Vector3D predicted = source.Position + (source.Velocity * dt);
            if (Model.SpeedLimitAt(predicted, time, maxSpeed) >= maxSpeed - 1e-12)
            {
                continue;
            }

            string? bodyName = NearestEnvelopeBodyName(predicted, time);
            if (bodyName is null)
            {
                return string.Empty;
            }

            string when = step == 0
                ? "сейчас"
                : "~" + QuickWinUi.Number1(dt) + " с";
            return "АВТОСБРОС У «" + bodyName + "» · " + when;
        }

        return string.Empty;
    }

    private string? NearestEnvelopeBodyName(Vector3D position, double time)
    {
        if (Model is null)
        {
            return null;
        }

        double bestClearance = position.Length - Model.StarRadius;
        string bestName = "звезда";
        for (int i = 0; i < Model.BodyCount; i++)
        {
            double clearance = Model.DistanceToBody(i, position, time) - Model.BodyRadius(i);
            if (clearance < bestClearance)
            {
                bestClearance = clearance;
                bestName = Model.Body(i).Planet.Name;
            }
        }

        if (Model.HasStation)
        {
            double clearance = Model.DistanceToStation(position, time) - Model.StationRadius;
            if (clearance < bestClearance)
            {
                bestClearance = clearance;
                bestName = Model.Station?.Name is { Length: > 0 } stationName ? stationName : "станция";
            }
        }

        return bestName;
    }

    private void DrawAutoDropWarning(Font font, string warning, float y)
    {
        const float height = 30.0f;
        var rect = new Rect2(PanelX, y, PanelWidth, height);
        DrawRect(rect, new Color(0.12f, 0.06f, 0.02f, 0.9f));
        DrawRect(rect, RunUiFormat.Yellow, false, 1.5f);
        DrawRect(new Rect2(PanelX, y, 3.0f, height), RunUiFormat.Yellow);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 13.0f),
            RunUiFormat.FitSingleLine(font, "⚠ " + warning, PanelWidth - (PadX * 2.0f), TitleFont),
            HorizontalAlignment.Left,
            -1.0f,
            TitleFont,
            RunUiFormat.Yellow);
        DrawString(
            font,
            new Vector2(PanelX + PadX, y + 25.0f),
            RunUiFormat.FitSingleLine(font, "Тормозите или сверните — иначе сброс", PanelWidth - (PadX * 2.0f), SmallFont),
            HorizontalAlignment.Left,
            -1.0f,
            SmallFont,
            RunUiFormat.TextMain);
    }

    private bool TryEstimateCascadeCost(SimulationSnapshot snapshot, out double cost, out string targetName)
    {
        cost = 0.0;
        targetName = string.Empty;
        if (Model is null)
        {
            return false;
        }

        SimulationSnapshot source = Present ?? snapshot;
        if (snapshot.TargetBodyIndex == WorldSimulation.StationTargetIndex && Model.HasStation)
        {
            double distance = Model.DistanceToStation(source.Position, source.SimTime);
            double standoff = WorldSimulation.AutoNavStationStandoff(Model);
            cost = WorldSimulation.CascadeFuelCost(Math.Max(0.0, distance - standoff));
            targetName = Model.Station?.Name is { Length: > 0 } stationName ? stationName : "станция";
            return true;
        }

        if (snapshot.TargetBodyIndex >= 0 && snapshot.TargetBodyIndex < Model.BodyCount)
        {
            double distance = Model.DistanceToBody(snapshot.TargetBodyIndex, source.Position, source.SimTime);
            double standoff = WorldSimulation.AutoNavPlanetStandoff(Model, snapshot.TargetBodyIndex);
            cost = WorldSimulation.CascadeFuelCost(Math.Max(0.0, distance - standoff));
            targetName = Model.Body(snapshot.TargetBodyIndex).Planet.Name;
            return true;
        }

        return false;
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
        CascadeDrivePhase.Cooldown => "КУЛДАУН " + QuickWinUi.Number1(cascade.CooldownRemainingSeconds) + " с",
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
