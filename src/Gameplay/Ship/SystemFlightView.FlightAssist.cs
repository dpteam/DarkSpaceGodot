using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Дружелюбные помощники ручного полёта и стыковки на уровне представления:
/// ретро-торможение в Frontier6DOF (Ctrl гасит дрейф по всем осям), сглаживание боковой/вертикальной
/// тяги и авто-доводка к станции по G из расширенного радиуса через существующую автонавигацию.
/// </summary>
/// <remarks>
/// <para>
/// Ядро симуляции и golden-сценарий не меняются: помощники только формируют обычные команды
/// <c>MoveCommand</c>/<c>RotateCommand</c>/<c>SetAutoNavigateCommand</c>/<c>DockStationCommand</c>.
/// В ClassicElite поведение тяги остаётся прежним; в Frontier6DOF сохраняется инерция, но Ctrl
/// превращается в «тормоз в ноль» (тяга против вектора скорости в локальных осях корабля).
/// </para>
/// </remarks>
public partial class SystemFlightView
{
    /// <summary>Радиус, в котором G запускает авто-доводку к станции (вне зоны захвата 0.05 а.е.).</summary>
    public const double StationDockAssistRadius = 0.5;

    /// <summary>Минимальная скорость дрейфа, при которой Ctrl в Frontier6DOF включает ретро-торможение, AU/с.</summary>
    private const double RetroBrakeMinSpeed = 5.0e-5;

    private bool _stationDockAssistRequested;
    private double _strafeLevel;
    private double _liftLevel;

    /// <summary>
    /// G в расширенном радиусе станции: в ClassicElite запускает авто-доводку (автонавигацию к станции
    /// с автоматической стыковкой по прибытии), в Frontier6DOF подсказывает зону стыковки и тормоз.
    /// Возвращает true, если нажатие обработано ассистентом (обычная стыковка не нужна).
    /// </summary>
    private bool TryHandleStationDockAssistKey(SimulationSnapshot latest)
    {
        if (latest.Destroyed || !_model.HasStation)
        {
            return false;
        }

        // Повторное G во время авто-доводки отменяет её.
        if (_stationDockAssistRequested && latest.AutoNav.Active)
        {
            _stationDockAssistRequested = false;
            SendCommand(new SetAutoNavigateCommand(1, _commandSequence++, false));
            ShowMessage("АВТО-ДОВОДКА К СТАНЦИИ ОТМЕНЕНА");
            return true;
        }

        double distance = _model.DistanceToStation(latest.Position, latest.SimTime);
        if (distance <= _model.StationCaptureRadius || distance > StationDockAssistRadius)
        {
            return false;
        }

        if (CurrentFlightMode != FlightMode.EliteAligned)
        {
            ShowMessage(
                $"FRONTIER6DOF: СТЫКОВКА В ЗОНЕ ≤ {FlightScaleBands.FormatDistanceAu(_model.StationCaptureRadius)} · CTRL — ТОРМОЗ");
            return true;
        }

        if (latest.CascadeDrive.Phase is CascadeDrivePhase.Charging
            or CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3)
        {
            ShowMessage("«КАСКАДЁР» ЗАНЯТ: ДОЖДИТЕСЬ ОКОНЧАНИЯ");
            return true;
        }

        _stationDockAssistRequested = true;
        ReleaseFlightControls();
        if (latest.TargetBodyIndex != WorldSimulation.StationTargetIndex)
        {
            SendCommand(new SetTargetCommand(1, _commandSequence++, WorldSimulation.StationTargetIndex));
        }

        SendCommand(new SetAutoNavigateCommand(1, _commandSequence++, true));
        ShowMessage("АВТО-ДОВОДКА К СТАНЦИИ · G — ОТМЕНА");
        return true;
    }

    /// <summary>
    /// Пост-обновление авто-доводки: по прибытии автопилота в зону захвата отправляет DockStationCommand.
    /// Сбрасывается при отмене/отказе автопилота, доке, посадке или гибели корабля.
    /// </summary>
    private void UpdateStationDockAssist(SimulationSnapshot latest)
    {
        if (!_stationDockAssistRequested)
        {
            return;
        }

        if (latest.Destroyed || latest.DockedStation || latest.Landing.Phase != LandingPhase.None)
        {
            _stationDockAssistRequested = false;
            return;
        }

        if (latest.AutoNav.Active)
        {
            return;
        }

        if (latest.AutoNav.Phase == AutoNavPhase.Denied)
        {
            // Мир отказал (например, тормозной путь больше дистанции): сообщаем причину, а не молчим.
            _stationDockAssistRequested = false;
            ShowMessage("АВТО-ДОВОДКА НЕДОСТУПНА: " + QuickWinUi.AutoNavReasonText(latest.AutoNav.Reason).ToUpperInvariant());
            return;
        }

        if (latest.AutoNav.Phase == AutoNavPhase.Arrived
            && _model.HasStation
            && _model.DistanceToStation(latest.Position, latest.SimTime) <= _model.StationCaptureRadius * 1.02)
        {
            _stationDockAssistRequested = false;
            ReleaseFlightControls();
            if (!PassWantedDockGate(latest))
            {
                return;
            }

            SendCommand(new DockStationCommand(1, _commandSequence++));
            return;
        }

        if (latest.AutoNav.Phase is AutoNavPhase.Idle or AutoNavPhase.Aborted)
        {
            _stationDockAssistRequested = false;
        }
    }

    /// <summary>
    /// Формирует команду тяги с учётом профиля: в Frontier6DOF боковая/вертикальная тяга сглаживается,
    /// а Ctrl (назад) при наличии скорости превращается в ретро-торможение против вектора скорости.
    /// </summary>
    private Vector3D ComputeManualThrust(bool sixDof, SimulationSnapshot? snapshot, double tickSeconds)
    {
        double forwardStrength = Controls.Strength(InputAction.FlightThrustForward);
        double backStrength = Controls.Strength(InputAction.FlightThrustBack);
        double target = FlightInputMath.ThrustTargetAnalog(forwardStrength, backStrength);
        if (!sixDof)
        {
            _strafeLevel = 0.0;
            _liftLevel = 0.0;
            _thrustLevel = FlightInputMath.SmoothThrust(_thrustLevel, target, ThrustResponse, tickSeconds);
            return new Vector3D(_thrustLevel, 0.0, 0.0);
        }

        double strafeTarget = ReadThrustAxis(InputAction.FlightStrafeLeft, InputAction.FlightStrafeRight);
        double liftTarget = ReadThrustAxis(InputAction.FlightLiftDown, InputAction.FlightLiftUp);
        Vector3D desired = new(target, strafeTarget, liftTarget);

        // Ctrl в 6DOF: если корабль дрейфует, тормозим по всем осям против вектора скорости.
        if (backStrength > 1.0e-4 && snapshot is not null && snapshot.Velocity.Length > RetroBrakeMinSpeed)
        {
            (double vf, double vs, double vl) = ShipAxes.WorldToLocal(snapshot.Orientation, snapshot.Velocity);
            Vector3D brake = FlightInputMath.RetroBrake(new Vector3D(vf, vs, vl), Math.Min(1.0, backStrength));
            if (brake.Length > 0.0)
            {
                desired = brake;
            }
        }

        _thrustLevel = FlightInputMath.SmoothThrust(_thrustLevel, desired.X, ThrustResponse, tickSeconds);
        _strafeLevel = FlightInputMath.SmoothThrust(_strafeLevel, desired.Y, ThrustResponse, tickSeconds);
        _liftLevel = FlightInputMath.SmoothThrust(_liftLevel, desired.Z, ThrustResponse, tickSeconds);
        return new Vector3D(_thrustLevel, _strafeLevel, _liftLevel);
    }
}
