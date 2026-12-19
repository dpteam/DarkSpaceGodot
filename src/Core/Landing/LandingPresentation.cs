using System;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Landing;

/// <summary>Готовое наблюдаемое состояние HUD посадки/взлёта/поверхности (чистые строки и числа).</summary>
/// <param name="Visible">Показывать ли посадочный HUD.</param>
/// <param name="Phase">Фаза посадки/взлёта ядра.</param>
/// <param name="Stage">Стадия для баннера и подсказок.</param>
/// <param name="Title">Крупный заголовок стадии.</param>
/// <param name="Subtitle">Строка под заголовком (высота/скорость/планета).</param>
/// <param name="StatusLine">Текст левого верхнего блока статуса.</param>
/// <param name="TargetLine">Текст строки цели (верхний правый блок).</param>
/// <param name="HelpLine">Контекстная подсказка управления.</param>
/// <param name="PromptLine">Заметная подсказка действия (отмена/выход/взлёт).</param>
/// <param name="HeatLine">Строка нагрева/перегрева обшивки (пустая, если нагрева нет).</param>
/// <param name="Progress01">Прогресс последовательности [0, 1].</param>
/// <param name="Heat01">Нагрев обшивки [0, 1].</param>
/// <param name="Cancellable">Можно ли отменить заход на посадку (ранняя фаза Approach).</param>
/// <param name="Landed">Корабль на поверхности.</param>
public sealed record LandingHudState(
    bool Visible,
    LandingPhase Phase,
    LandingStage Stage,
    string Title,
    string Subtitle,
    string StatusLine,
    string TargetLine,
    string HelpLine,
    string PromptLine,
    string HeatLine,
    double Progress01,
    double Heat01,
    bool Cancellable,
    bool Landed)
{
    /// <summary>
    /// Строка грозы (видимость/болтанка/риск захода) из <see cref="DarkSpace.Core.Atmosphere.Storms.StormHazardHud"/>.
    /// Пусто, если грозы нет; заполняется представлением, а не снимком мира.
    /// </summary>
    public string StormLine { get; init; } = string.Empty;
}

/// <summary>
/// Чистое представление стадий и подсказок посадки/взлёта: единый источник заголовков HUD,
/// правил отмены захода и текстов для клавиатуры/геймпада. Не зависит от Godot.
/// </summary>
public static class LandingPresentation
{
    /// <summary>Порог конца фазы Approach в доле прогресса Descent (2 с / 8 с = 0.25).</summary>
    public const double ApproachEndProgress = LandingProfile.ApproachEnd / LandingProfile.DescentDuration;

    /// <summary>Порог конца фазы Entry в доле прогресса Descent (4 с / 8 с = 0.5).</summary>
    public const double EntryEndProgress = LandingProfile.EntryEnd / LandingProfile.DescentDuration;

    /// <summary>Порог начала Touchdown в доле прогресса Descent (6.5 с / 8 с = 0.8125).</summary>
    public const double TouchdownStartProgress = LandingProfile.TouchdownStart / LandingProfile.DescentDuration;

    /// <summary>Порог конца фазы Liftoff в доле прогресса Takeoff (1 с / 4 с = 0.25).</summary>
    public const double LiftoffEndProgress = 1.0 / LandingProfile.TakeoffDuration;

    /// <summary>Порог конца фазы Ascent в доле прогресса Takeoff (2.5 с / 4 с = 0.625).</summary>
    public const double AscentEndProgress = 2.5 / LandingProfile.TakeoffDuration;

    /// <summary>Порог предупреждения о перегреве обшивки (доля нагрева).</summary>
    public const double OverheatThreshold = 0.7;

    /// <summary>Возвращает стадию по фазе ядра и прогрессу [0, 1].</summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности.</param>
    public static LandingStage StageFor(LandingPhase phase, double progress)
    {
        double p = Clamp01(progress);
        return phase switch
        {
            LandingPhase.Descent => p < ApproachEndProgress ? LandingStage.Approach
                : p < EntryEndProgress ? LandingStage.Entry
                : p < TouchdownStartProgress ? LandingStage.Descent
                : LandingStage.Touchdown,
            LandingPhase.Landed => LandingStage.Landed,
            LandingPhase.Takeoff => p < LiftoffEndProgress ? LandingStage.Liftoff
                : p < AscentEndProgress ? LandingStage.Ascent
                : LandingStage.Exit,
            _ => LandingStage.None,
        };
    }

    /// <summary>Заголовок стадии для баннера HUD.</summary>
    /// <param name="stage">Стадия посадки/взлёта.</param>
    public static string StageTitle(LandingStage stage) => stage switch
    {
        LandingStage.Approach => "ЗАХОД НА ПОСАДКУ",
        LandingStage.Entry => "ВХОД В АТМОСФЕРУ",
        LandingStage.Descent => "СНИЖЕНИЕ",
        LandingStage.Touchdown => "КАСАНИЕ",
        LandingStage.Landed => "НА ПОВЕРХНОСТИ",
        LandingStage.Liftoff => "ОТРЫВ ОТ ПОВЕРХНОСТИ",
        LandingStage.Ascent => "ВЗЛЁТ",
        LandingStage.Exit => "ВЫХОД НА ОРБИТУ",
        _ => string.Empty,
    };

    /// <summary>
    /// Можно ли отменить заход на посадку: только в фазе Descent до конца Approach (2 с, прогресс &lt; 0.25).
    /// После входа в атмосферу действует точка невозврата.
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности.</param>
    public static bool IsCancellable(LandingPhase phase, double progress)
        => phase == LandingPhase.Descent && Clamp01(progress) < ApproachEndProgress - 1e-12;

    /// <summary>
    /// Собирает полное состояние HUD посадки/взлёта/поверхности для текущего снимка.
    /// </summary>
    /// <param name="landing">Снимок посадки из ядра.</param>
    /// <param name="planetName">Название планеты (для Landed).</param>
    /// <param name="fuel">Остаток топлива.</param>
    /// <param name="verticalSpeedKmPerSec">Сглаженная вертикальная скорость, км/с (0, если неизвестна).</param>
    /// <param name="canTakeOff">Достаточно ли топлива для взлёта (только для Landed).</param>
    /// <param name="device">Устройство ввода для глифов подсказок.</param>
    /// <param name="asciiOnly">Использовать ли ASCII-глифы (fallback шрифта).</param>
    public static LandingHudState Describe(
        LandingSnapshot landing,
        string planetName,
        double fuel,
        double verticalSpeedKmPerSec,
        bool canTakeOff,
        InputDeviceKind device,
        bool asciiOnly)
    {
        if (landing.Phase == LandingPhase.None)
        {
            return new LandingHudState(
                false,
                LandingPhase.None,
                LandingStage.None,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                0.0,
                0.0,
                false,
                false);
        }

        double progress = Clamp01(landing.Progress);
        double heat = Clamp01(landing.EntryHeat);
        LandingStage stage = StageFor(landing.Phase, progress);
        string title = StageTitle(stage);
        string pauseHint = PromptFormatter.Format("{pause} — пауза", device, asciiOnly);
        string percent = LandingFormat.Percent(progress);
        string altitude = LandingFormat.AltitudeKm(landing.AltitudeKm);

        if (landing.Phase == LandingPhase.Descent)
        {
            bool cancellable = IsCancellable(landing.Phase, progress);
            string verticalSpeed = LandingFormat.VerticalSpeedKmPerSec(verticalSpeedKmPerSec);
            string heatLine = BuildHeatLine(heat);
            string heatWarning = heat > OverheatThreshold ? " · ПЕРЕГРЕВ ОБШИВКИ" : string.Empty;
            string statusLine =
                $"АВТОПОСАДКА · {title}\n" +
                $"Высота {altitude} · {verticalSpeed}\n" +
                $"Топливо {LandingFormat.Fuel(fuel)}";
            string targetLine = $"{title} · ВЫСОТА {altitude} · {percent}%{heatWarning}";
            string helpLine = cancellable
                ? PromptFormatter.Format("{land} — отменить заход · {pause} — пауза", device, asciiOnly)
                : "АВТОПИЛОТ · точка невозврата пройдена · " + pauseHint;
            string promptLine = cancellable
                ? "АВТОПОСАДКА · " + PromptFormatter.Format("{land} — отменить заход", device, asciiOnly)
                : "АВТОПОСАДКА · снижение до касания";
            return new LandingHudState(
                true,
                landing.Phase,
                stage,
                title,
                $"ВЫСОТА {altitude} · {verticalSpeed}",
                statusLine,
                targetLine,
                helpLine,
                promptLine,
                heatLine,
                progress,
                heat,
                cancellable,
                false);
        }

        if (landing.Phase == LandingPhase.Takeoff)
        {
            string statusLine =
                $"АВТОПИЛОТ · {title}\n" +
                $"Высота {altitude}\n" +
                $"Топливо {LandingFormat.Fuel(fuel)}";
            string targetLine = $"{title} · ВЫСОТА {altitude} · {percent}%";
            string helpLine = "АВТОПИЛОТ · " + pauseHint;
            return new LandingHudState(
                true,
                landing.Phase,
                stage,
                title,
                $"ВЫСОТА {altitude} · {percent}%",
                statusLine,
                targetLine,
                helpLine,
                "АВТОПИЛОТ · выход на орбиту",
                string.Empty,
                progress,
                0.0,
                false,
                false);
        }

        // Landed: корабль на поверхности; выход из корабля и взлёт — явные действия.
        string promptLineLanded = BuildLandedPrompt(canTakeOff, device, asciiOnly);
        string coords = LandingFormat.Coordinates(landing.SiteLatitudeDeg, landing.SiteLongitudeDeg);
        string gravity = LandingFormat.Gravity(landing.SurfaceGravityG);
        string landedStatus =
            "НА ПОВЕРХНОСТИ\n" +
            gravity + "\n" +
            $"Топливо {LandingFormat.Fuel(fuel)}";
        string landedTarget = $"ПОСАДКА: {planetName} · {coords} · {gravity} · {promptLineLanded}";
        return new LandingHudState(
            true,
            landing.Phase,
            stage,
            title,
            planetName + " · " + coords,
            landedStatus,
            landedTarget,
            pauseHint,
            promptLineLanded,
            string.Empty,
            1.0,
            0.0,
            false,
            true);
    }

    /// <summary>
    /// Строка подсказок в кокпите на поверхности: выход из корабля и взлёт; на геймпаде взлёт
    /// назначен на кнопку X (действие <see cref="InputAction.FlightSupercruise"/>) в фазе Landed.
    /// </summary>
    /// <param name="canTakeOff">Достаточно ли топлива для взлёта.</param>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">ASCII-глифы.</param>
    public static string BuildLandedPrompt(bool canTakeOff, InputDeviceKind device, bool asciiOnly)
    {
        string exitPrompt = PromptFormatter.Format("{interact} — выйти из корабля", device, asciiOnly);
        InputAction takeOffAction = device == InputDeviceKind.KeyboardMouse
            ? InputAction.FlightLand
            : InputAction.FlightSupercruise;
        string takeOffGlyph = PromptFormatter.Prompt(takeOffAction, device, asciiOnly);
        string takeOffText = canTakeOff ? takeOffGlyph + " — взлёт" : takeOffGlyph + " — взлёт (мало топлива)";
        return exitPrompt + " · " + takeOffText;
    }

    private static string BuildHeatLine(double heat01)
    {
        if (heat01 <= 0.02)
        {
            return string.Empty;
        }

        string prefix = heat01 > OverheatThreshold ? "ПЕРЕГРЕВ ОБШИВКИ " : "НАГРЕВ ОБШИВКИ ";
        return prefix + LandingFormat.Percent(heat01) + "%";
    }

    private static double Clamp01(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}
