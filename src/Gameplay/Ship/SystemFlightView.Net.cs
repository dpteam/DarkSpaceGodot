using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Сетевые/входные помощники <see cref="SystemFlightView"/>: проверка прав роли перед отправкой
/// команд, одноразовая подсказка «Управляет Пилот · ваша роль…» и сглаживание телепорта
/// презентации при стыковке (общее для хоста и клиента).
/// </summary>
public partial class SystemFlightView
{
    private const double DockTeleportBlendSeconds = 0.18;

    private string _roleHintKey = string.Empty;
    private bool _initialRoleHintShown;
    private bool _hasLastPresentationPosition;
    private Vector3D _lastPresentationTargetPosition;
    private bool _lastPresentationDocked;
    private bool _dockTeleportBlendActive;
    private Vector3D _dockTeleportFromPosition;
    private double _dockTeleportElapsed;

    /// <summary>Сбрасывает локальное состояние сетевой презентации (новый полёт/смена).</summary>
    private void ResetNetworkPresentationState()
    {
        _roleHintKey = string.Empty;
        _initialRoleHintShown = false;
        _hasLastPresentationPosition = false;
        _lastPresentationTargetPosition = Vector3D.Zero;
        _lastPresentationDocked = false;
        _dockTeleportBlendActive = false;
        _dockTeleportFromPosition = Vector3D.Zero;
        _dockTeleportElapsed = 0.0;
    }

    /// <summary>
    /// Фильтр команд для удалённого клиента: не даёт спамить хосту командами вне его роли
    /// (если хост явно не включил «Свободный доступ»). Для хоста/соло всегда разрешает.
    /// </summary>
    private bool AllowNetworkCommand(IGameCommand command)
    {
        CommandType type = command.Type;
        if (_netMode != NetSessionMode.Client || _netSession is null || !_netSession.IsActive)
        {
            return true;
        }

        if (_netSession.CanLocalPlayerUse(type))
        {
            return true;
        }

        // Нейтральные команды сброса (0,0,0) при открытии панелей/чате не считаем попыткой
        // управления и не показываем по ним подсказку.
        bool neutral = command is MoveCommand { Forward: 0.0, Strafe: 0.0, Lift: 0.0 }
            or RotateCommand { Pitch: 0.0, Yaw: 0.0, Roll: 0.0 }
            or SurfaceMoveCommand { Input: { MoveX: 0.0, MoveForward: 0.0, JumpPressed: false } };
        if (!neutral)
        {
            ShowRoleDeniedHint(type);
        }

        return false;
    }

    private void ShowRoleDeniedHint(CommandType type)
    {
        if (_netMode != NetSessionMode.Client || _netSession is null)
        {
            return;
        }

        NetRole role = _netSession.LocalRole;
        bool freeAccess = _netSession.FreeAccess;
        bool flightControl = type is CommandType.Move or CommandType.Rotate or CommandType.SetSupercruise
            or CommandType.SetCascadeDrive or CommandType.SetAutoNavigate or CommandType.Dock
            or CommandType.DockStation or CommandType.UndockStation or CommandType.TakeOff
            or CommandType.Expedition or CommandType.SurfaceMove;
        string key = $"{role}|{freeAccess}|{(flightControl ? "flight" : "other")}";
        if (string.Equals(_roleHintKey, key, StringComparison.Ordinal))
        {
            return;
        }

        _roleHintKey = key;
        string roleLabel = MultiplayerText.RoleLabel(role).ToUpperInvariant();
        ShowMessage(flightControl
            ? $"УПРАВЛЯЕТ ПИЛОТ · ВАША РОЛЬ: {roleLabel}"
            : $"КОМАНДА НЕДОСТУПНА ВАШЕЙ РОЛИ: {roleLabel}");
    }

    /// <summary>
    /// Показывает один раз подсказку о роли при входе в сетевой полёт, если локальный клиент
    /// не Пилот и «Свободный доступ» выключен.
    /// </summary>
    private void UpdateRoleControlHint()
    {
        if (_initialRoleHintShown || _netMode != NetSessionMode.Client || _netSession is null || !_netSession.IsActive)
        {
            return;
        }

        if (_currSnapshot is null)
        {
            return;
        }

        _initialRoleHintShown = true;
        if (_netSession.IsLocalPlayerPilotOrFreeAccess)
        {
            return;
        }

        NetRole role = _netSession.LocalRole;
        string key = $"{role}|{_netSession.FreeAccess}|flight";
        _roleHintKey = key;
        ShowMessage($"УПРАВЛЯЕТ ПИЛОТ · ВАША РОЛЬ: {MultiplayerText.RoleLabel(role).ToUpperInvariant()}");
    }

    /// <summary>
    /// Сглаживает визуальный переход позиции при телепорте стыковки: симуляция ставит корабль в
    /// док-точку за один тик, а презентация плавно подтягивает позицию за ~0.18 с (и у хоста,
    /// и у клиента). Обычный полёт и отстыковка не затрагиваются.
    /// </summary>
    private SimulationSnapshot SmoothDockTeleport(SimulationSnapshot present, double delta)
    {
        if (!_hasLastPresentationPosition)
        {
            _hasLastPresentationPosition = true;
            _lastPresentationTargetPosition = present.Position;
            _lastPresentationDocked = present.DockedStation;
            return present;
        }

        if (present.DockedStation && !_lastPresentationDocked)
        {
            double jump = (present.Position - _lastPresentationTargetPosition).Length;
            if (jump > 1e-12)
            {
                _dockTeleportBlendActive = true;
                _dockTeleportFromPosition = _lastPresentationTargetPosition;
                _dockTeleportElapsed = 0.0;
            }
        }

        _lastPresentationTargetPosition = present.Position;
        _lastPresentationDocked = present.DockedStation;

        if (!_dockTeleportBlendActive)
        {
            return present;
        }

        if (!present.DockedStation)
        {
            _dockTeleportBlendActive = false;
            return present;
        }

        _dockTeleportElapsed += Math.Max(0.0, delta);
        double t = Math.Clamp(_dockTeleportElapsed / DockTeleportBlendSeconds, 0.0, 1.0);
        float smooth = (float)(t * t * (3.0 - 2.0 * t));
        if (t >= 1.0)
        {
            _dockTeleportBlendActive = false;
            return present;
        }

        Vector3D from = _dockTeleportFromPosition;
        Vector3D to = present.Position;
        Vector3D blended = new(
            from.X + ((to.X - from.X) * smooth),
            from.Y + ((to.Y - from.Y) * smooth),
            from.Z + ((to.Z - from.Z) * smooth));
        return present with { Position = blended };
    }

    /// <summary>Плавно смешивает направления взгляда камеры (без рывка на 180° при стыковке/отстыковке).</summary>
    private static Vector3 SlerpDirection(Vector3 from, Vector3 to, float t)
    {
        Vector3 a = from.Normalized();
        Vector3 b = to.Normalized();
        if (a.LengthSquared() < 1e-8f || b.LengthSquared() < 1e-8f || t <= 0f)
        {
            return a.LengthSquared() < 1e-8f ? Vector3.Forward : a;
        }

        if (t >= 1f)
        {
            return b;
        }

        float dot = Mathf.Clamp(a.Dot(b), -1f, 1f);
        if (dot > 0.9995f)
        {
            Vector3 lerped = a.Lerp(b, t);
            return lerped.LengthSquared() > 1e-8f ? lerped.Normalized() : b;
        }

        if (dot < -0.9995f)
        {
            Vector3 axis = a.Cross(Vector3.Up);
            if (axis.LengthSquared() < 1e-6f)
            {
                axis = a.Cross(Vector3.Right);
            }

            axis = axis.Normalized();
            return a.Rotated(axis, Mathf.Pi * t).Normalized();
        }

        float theta = Mathf.Acos(dot);
        float sinTheta = Mathf.Sin(theta);
        float wa = Mathf.Sin((1f - t) * theta) / sinTheta;
        float wb = Mathf.Sin(t * theta) / sinTheta;
        return (a * wa + b * wb).Normalized();
    }
}
