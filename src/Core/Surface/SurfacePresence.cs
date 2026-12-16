using System;

namespace DarkSpace.Core.Surface;

/// <summary>Режим присутствия игрока на посадочном участке.</summary>
public enum SurfacePresenceMode
{
    /// <summary>Игрок в кокпите корабля на поверхности (прогулки нет).</summary>
    Cockpit = 0,

    /// <summary>Игрок вышел из корабля и ходит колобком по участку.</summary>
    Walking = 1,
}

/// <summary>
/// Чистое состояние присутствия на поверхности: режим «кокпит/прогулка», обзор камеры, очередь
/// прыжка, контроллер ходьбы <see cref="SurfaceWalker"/> и состояние исследования
/// <see cref="SurfaceSessionState"/>. Не зависит от Godot и сцены — представление только
/// читает/обновляет его и рисует; позже этот же сервис можно использовать в едином 3D-мире.
/// </summary>
public sealed class SurfacePresence
{
    /// <summary>Минимальный наклон камеры прогулки (взгляд вверх), радианы.</summary>
    public const double MinCameraPitchRadians = -0.32;

    /// <summary>Максимальный наклон камеры прогулки (взгляд вниз), радианы.</summary>
    public const double MaxCameraPitchRadians = 1.05;

    /// <summary>Начальный наклон камеры при выходе из корабля, радианы.</summary>
    public const double DefaultCameraPitchRadians = 0.18;

    /// <summary>Текущий режим присутствия.</summary>
    public SurfacePresenceMode Mode { get; private set; } = SurfacePresenceMode.Cockpit;

    /// <summary>Идёт ли прогулка по поверхности.</summary>
    public bool IsWalking => Mode == SurfacePresenceMode.Walking;

    /// <summary>Рыскание камеры прогулки, радианы (0 — взгляд на +Z/−Z по правилу камеры).</summary>
    public double CameraYaw { get; private set; }

    /// <summary>Наклон камеры прогулки, радианы (положительный — камера смотрит вниз).</summary>
    public double CameraPitch { get; private set; } = DefaultCameraPitchRadians;

    /// <summary>Отложенный запрос прыжка (ставится вводом, потребляется на шаге прогулки).</summary>
    public bool JumpQueued { get; set; }

    /// <summary>Контроллер движения колобка (позиция/скорость/заземление/разворот).</summary>
    public SurfaceWalker Walker { get; } = new();

    /// <summary>Состояние исследования участка (собранные/осмотренные точки).</summary>
    public SurfaceSessionState Exploration { get; } = new();

    /// <summary>
    /// Выходит из корабля: ставит колобка в точку выхода, камеру — на взгляд к кораблю,
    /// сбрасывает очередь прыжка. Если прогулка уже идёт — возвращает <see langword="false"/>.
    /// </summary>
    /// <param name="layout">Участок поверхности.</param>
    public bool EnterWalk(SurfaceLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (IsWalking)
        {
            return false;
        }

        Walker.Reset(layout);
        CameraYaw = layout.SpawnYawRadians;
        CameraPitch = DefaultCameraPitchRadians;
        JumpQueued = false;
        Mode = SurfacePresenceMode.Walking;
        return true;
    }

    /// <summary>Возвращает игрока в кокпит; сбрасывает очередь прыжка.</summary>
    public bool ExitWalk()
    {
        if (!IsWalking)
        {
            return false;
        }

        JumpQueued = false;
        Mode = SurfacePresenceMode.Cockpit;
        return true;
    }

    /// <summary>Сбрасывает состояние исследования (новая посадка/новая смена).</summary>
    public void ResetExploration()
    {
        Exploration.Clear();
    }

    /// <summary>Применяет приращение обзора камеры прогулки с ограничением наклона.</summary>
    /// <param name="yawDeltaRadians">Приращение рыскания, радианы.</param>
    /// <param name="pitchDeltaRadians">Приращение наклона, радианы.</param>
    public void ApplyLook(double yawDeltaRadians, double pitchDeltaRadians)
    {
        if (!IsWalking)
        {
            return;
        }

        if (double.IsFinite(yawDeltaRadians))
        {
            CameraYaw += yawDeltaRadians;
        }

        if (double.IsFinite(pitchDeltaRadians))
        {
            CameraPitch = Math.Clamp(CameraPitch + pitchDeltaRadians, MinCameraPitchRadians, MaxCameraPitchRadians);
        }
    }

    /// <summary>Ставит прыжок в очередь, если игрок в прогулке.</summary>
    public bool QueueJump()
    {
        if (!IsWalking)
        {
            return false;
        }

        JumpQueued = true;
        return true;
    }

    /// <summary>Ищет ближайшую цель взаимодействия рядом с колобком (только в прогулке).</summary>
    /// <param name="layout">Участок поверхности.</param>
    public SurfaceInteractTarget? FindCandidate(SurfaceLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return IsWalking
            ? SurfaceInteraction.FindCandidate(layout, Exploration, Walker.X, Walker.Z)
            : null;
    }

    /// <summary>
    /// Применяет взаимодействие: корабль возвращает в кокпит (<see cref="ExitWalk"/>), точка —
    /// собирается/осматривается. Вне прогулки возвращает пустой отказ.
    /// </summary>
    /// <param name="layout">Участок поверхности.</param>
    /// <param name="target">Выбранная цель взаимодействия.</param>
    public SurfaceInteractResult Interact(SurfaceLayout layout, SurfaceInteractTarget target)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!IsWalking)
        {
            return new SurfaceInteractResult(false, false, false, string.Empty);
        }

        if (target.Kind == SurfaceInteractKind.Ship)
        {
            ExitWalk();
            return new SurfaceInteractResult(true, false, false, string.Empty);
        }

        return SurfaceInteraction.Interact(layout, Exploration, target);
    }

    /// <summary>Делает шаг прогулки: потребляет очередь прыжка и двигает колобка.</summary>
    /// <param name="layout">Участок поверхности.</param>
    /// <param name="input">Вход управления (без прыжка — он берётся из <see cref="JumpQueued"/> или <see cref="SurfaceWalkInput.JumpPressed"/>).</param>
    /// <param name="deltaSeconds">Длительность шага, секунды.</param>
    public void Step(SurfaceLayout layout, in SurfaceWalkInput input, double deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!IsWalking)
        {
            JumpQueued = false;
            return;
        }

        bool jump = JumpQueued || input.JumpPressed;
        JumpQueued = false;
        SurfaceWalkInput effective = input with { JumpPressed = jump };
        Walker.Step(effective, deltaSeconds, layout, Exploration.CollectedIds);
    }
}
