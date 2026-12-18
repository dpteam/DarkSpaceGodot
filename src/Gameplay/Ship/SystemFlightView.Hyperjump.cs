using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.UI;
using DarkSpace.Core.UniverseMap;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Гиперпрыжок как представление уже существующего перехода SystemTravel: длинный коридор
// играется оверлеем (полосы/туннель/счётчик дистанции), а смена системы на месте происходит
// на вспышке прибытия. Это не загрузочный экран и не смена сцены: симуляция продолжает идти,
// полётный ввод заблокирован, ESC/Space/Enter (и J/X на геймпаде) пропускают переход.
public partial class SystemFlightView
{
    private const string HyperjumpLogCategory = "Hyperjump";

    private HyperjumpOverlay _hyperjumpOverlay = null!;
    private readonly HyperjumpTimeline _hyperjumpTimeline = new();
    private PendingHyperjump? _pendingHyperjump;
    private CreativeTravelOutcome _hyperjumpOutcome = CreativeTravelOutcome.ContractOnly;
    private string _hyperjumpResultMessage = string.Empty;
    private string _hyperjumpTargetName = string.Empty;

    /// <summary>Идёт ли сейчас визуальный гиперпрыжок (полётный ввод и команды заблокированы).</summary>
    private bool IsHyperjumping => _hyperjumpTimeline.IsActive;

    private sealed record PendingHyperjump(
        NavigationIntent Intent,
        TravelPlan Plan,
        SimulationSnapshot? Latest,
        NavigationLocalResolution Local,
        int TargetGalaxy,
        int TargetSystem);

    /// <summary>Создаёт оверлей гиперпрыжка в полётном HUD (выше HUD, ниже WarpOverlay/PS1).</summary>
    private void SetupHyperjumpUi()
    {
        _hyperjumpOverlay = new HyperjumpOverlay { Name = "HyperjumpOverlay", Visible = false };
        _hudLayer.AddChild(_hyperjumpOverlay);
        _hyperjumpOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// <summary>
    /// Пытается начать визуальный гиперпрыжок для межсистемного плана. Возвращает <see langword="false"/>,
    /// если переход нужно выполнить мгновенно как раньше: локальная цель, клиент, headless-рендер,
    /// неизвестная система прибытия или уже идущий переход.
    /// </summary>
    /// <param name="intent">Принятый навигационный интент (для сообщения и прибытия).</param>
    /// <param name="plan">План полёта; гиперпрыжок играется только для креативного межсистемного перехода.</param>
    /// <param name="latest">Последний снимок мира на момент старта.</param>
    /// <param name="local">Локальное разрешение цели (для выбора цели после прибытия).</param>
    /// <param name="reason">Причина отказа от анимации для лога; пустая при успехе.</param>
    /// <returns><see langword="true"/>, если оверлей запущен и прибытие отложено до вспышки.</returns>
    private bool TryBeginHyperjump(
        NavigationIntent intent,
        TravelPlan plan,
        SimulationSnapshot? latest,
        NavigationLocalResolution local,
        out string reason)
    {
        reason = string.Empty;
        if (!plan.IsCreative)
        {
            reason = "план не креативный";
            return false;
        }

        if (_netMode == NetSessionMode.Client)
        {
            reason = "клиент не меняет систему";
            return false;
        }

        if (IsHyperjumping || _leaving || _surfaceWalking || _interiorOpen || _dockedHubOpen || _pauseOpen)
        {
            reason = "переход уже идёт или открыт модальный режим";
            return false;
        }

        if (!TryResolveArrivalSystem(plan, intent.Target, out int targetGalaxy, out int targetSystem))
        {
            reason = "система прибытия не определена";
            return false;
        }

        if (targetGalaxy == _galaxyIndex && targetSystem == _systemIndex)
        {
            reason = "цель уже в текущей системе";
            return false;
        }

        if (!IsSystemIndexValid(targetGalaxy, targetSystem))
        {
            reason = "система прибытия вне диапазона";
            return false;
        }

        if (IsHeadlessDisplay())
        {
            // В headless/dummy-рендере нет смысла ждать анимацию: переход применяется сразу.
            reason = "headless-рендер";
            return false;
        }

        double distance = HyperjumpDistance.Between(
            _worldSeed,
            _galaxyIndex,
            _systemIndex,
            targetGalaxy,
            targetSystem);
        HyperjumpDuration duration = HyperjumpDuration.For(
            distance,
            plan.RequiredTech,
            creative: true,
            lowSpec: PlatformProfile.LowSpec);

        _pendingHyperjump = new PendingHyperjump(intent, plan, latest, local, targetGalaxy, targetSystem);
        _hyperjumpOutcome = CreativeTravelOutcome.ContractOnly;
        _hyperjumpResultMessage = string.Empty;
        _hyperjumpTargetName = intent.Target.Name;
        _hyperjumpTimeline.Start(duration, HandleHyperjumpArrival);

        ReleaseFlightControls();
        _flightInputSuppressed = true;
        RequireHyperjumpKeysReleased();
        _hyperjumpOverlay.Present(
            _hyperjumpTimeline,
            _hyperjumpTargetName,
            HyperjumpText.DriveLabel(duration.DriveSpeedMultiplier),
            creative: true,
            delta: 0.0);

        // Звук портала повторяет его таймлайн: всасывание (раскрутка+разгон) → пик/гул (коридор) →
        // раскрытие (торможение+вспышка) → снятие приглушения (конец).
        AudioDirector.PlayPortalAbsorb(duration.SpoolSeconds + duration.AccelSeconds);
        ShowMessage(
            "ГИПЕРПРЫЖОК: «" + _hyperjumpTargetName + "» · " + HyperjumpText.Distance(distance)
            + " · " + HyperjumpText.Clock(duration.TotalSeconds) + " · ESC — ПРОПУСТИТЬ");
        Log.Info(
            HyperjumpLogCategory,
            $"Старт гиперпрыжка: галактика {_galaxyIndex}:{_systemIndex} → {targetGalaxy}:{targetSystem}; "
            + $"дистанция {distance:0.###} св. лет; привод {duration.Drive}; "
            + $"длительность {duration.TotalSeconds:0.00} с.");
        return true;
    }

    /// <summary>Продвигает оверлей на кадр и обрабатывает пропуск (Esc/Space/Enter/J/X).</summary>
    private void AdvanceHyperjump(double delta)
    {
        if (!_hyperjumpTimeline.IsActive)
        {
            return;
        }

        if (HyperjumpSkipPressed())
        {
            _hyperjumpTimeline.SkipToArrival();
            EndHyperjump();
            return;
        }

        HyperjumpPhase previousPhase = _hyperjumpTimeline.Phase;
        bool completed = _hyperjumpTimeline.Advance((float)Math.Clamp(delta, 0.0, 0.1));
        HyperjumpPhase phase = _hyperjumpTimeline.Phase;
        if (previousPhase != HyperjumpPhase.Cruising && phase == HyperjumpPhase.Cruising)
        {
            AudioDirector.PlayPortalReachPeak();
        }
        else if (previousPhase != HyperjumpPhase.Decelerating && phase == HyperjumpPhase.Decelerating)
        {
            HyperjumpDuration duration = _hyperjumpTimeline.Duration;
            AudioDirector.PlayPortalBeginRelease(duration.DecelSeconds + duration.FlashSeconds);
        }

        if (completed)
        {
            EndHyperjump();
            return;
        }

        if (_hyperjumpTimeline.IsActive)
        {
            _hyperjumpOverlay.Present(
                _hyperjumpTimeline,
                _hyperjumpTargetName,
                HyperjumpText.DriveLabel(_hyperjumpTimeline.Duration.DriveSpeedMultiplier),
                creative: true,
                delta);
        }
    }

    /// <summary>
    /// Прибытие: выполняется ровно один раз на вспышке (или при пропуске). Смена системы и
    /// пересборка мира происходят на месте, под уже непрозрачным оверлеем.
    /// </summary>
    private void HandleHyperjumpArrival()
    {
        PendingHyperjump? pending = _pendingHyperjump;
        if (pending is null)
        {
            return;
        }

        _pendingHyperjump = null;
        _hyperjumpOutcome = ExecuteCreativeTravel(
            pending.Intent,
            pending.Plan,
            pending.Latest,
            pending.Local,
            out string message);
        _hyperjumpResultMessage = message;
        Log.Info(
            HyperjumpLogCategory,
            $"Прибытие гиперпрыжка: {pending.TargetGalaxy}:{pending.TargetSystem}; итог {_hyperjumpOutcome}.");
    }

    /// <summary>Завершает переход: скрывает оверлей, возвращает управление и показывает итог.</summary>
    private void EndHyperjump()
    {
        _hyperjumpTimeline.Cancel();
        _hyperjumpOverlay.Clear();
        _pendingHyperjump = null;
        _flightInputSuppressed = false;
        ReleaseFlightControls();
        AudioDirector.PlayPortalEnd();

        if (_hyperjumpResultMessage.Length == 0)
        {
            return;
        }

        string message = _hyperjumpResultMessage;
        CreativeTravelOutcome outcome = _hyperjumpOutcome;
        _hyperjumpResultMessage = string.Empty;
        ShowMessage(message);
        if (outcome == CreativeTravelOutcome.Denied)
        {
            _runHud.PushLocalToast(NoticeKind.Warning, "КРЕАТИВ: ПЕРЕХОД НЕ ВЫПОЛНЕН");
            AudioDirector.PlayUi(UiCue.Denied);
        }
        else
        {
            _runHud.PushLocalToast(NoticeKind.Success, "КРЕАТИВ: ПЕРЕХОД ВЫПОЛНЕН · «" + _hyperjumpTargetName + "»");
            AudioDirector.PlayUi(UiCue.Confirm);
        }
    }

    /// <summary>Аварийно снимает гиперпрыжок (выход в меню, смена режима) без callback прибытия.</summary>
    private void AbortHyperjump()
    {
        if (_hyperjumpOverlay is not null)
        {
            _hyperjumpOverlay.Clear();
        }

        _pendingHyperjump = null;
        _hyperjumpResultMessage = string.Empty;
        if (_hyperjumpTimeline.IsActive)
        {
            _hyperjumpTimeline.Cancel();
            AudioDirector.PlayPortalCancel();
            ReleaseFlightControls();
            _flightInputSuppressed = false;
        }
    }

    private bool HyperjumpSkipPressed()
    {
        bool pressed = Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.UiPause)
            || Controls.PressedOnce(InputAction.UiConfirm)
            || Controls.PressedOnce(InputAction.FlightCascade)
            || Controls.PressedOnce(InputAction.FlightSupercruise)
            || Controls.PressedOnce(InputAction.Jump);
        if (pressed)
        {
            RequireHyperjumpKeysReleased();
        }

        return pressed;
    }

    private static void RequireHyperjumpKeysReleased()
    {
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.FlightCascade);
        Controls.RequireRelease(InputAction.FlightSupercruise);
        Controls.RequireRelease(InputAction.Jump);
    }

    private static bool IsHeadlessDisplay()
        => string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless");
}