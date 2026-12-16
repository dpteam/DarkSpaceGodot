using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Surface;

/// <summary>Вход управления колобком на поверхности на один шаг.</summary>
/// <param name="MoveX">Боковое намерение −1..1 (вправо положительно), относительно камеры.</param>
/// <param name="MoveForward">Продольное намерение −1..1 (вперёд положительно), относительно камеры.</param>
/// <param name="CameraYaw">Рыскание камеры, радианы (вперёд = (−sin, −cos) по XZ).</param>
/// <param name="Sprint">Бежит ли игрок.</param>
/// <param name="JumpPressed">Нажат ли прыжок на этом шаге.</param>
/// <param name="Sneak">
/// Крадётся ли игрок (присед): скорость ниже ходьбы, шаг тише. Бег и присед взаимоисключающи —
/// при обоих флагах приоритет у приседа.
/// </param>
public readonly record struct SurfaceWalkInput(
    double MoveX,
    double MoveForward,
    double CameraYaw,
    bool Sprint,
    bool JumpPressed,
    bool Sneak = false);

/// <summary>
/// Чистый детерминированный контроллер прогулки по рельефу участка: разгон/трение, прыжок с
/// гравитацией типа планеты, следование высоте рельефа, коллизии корабля/точек и границ участка.
/// </summary>
/// <remarks>
/// Не зависит от Godot и физического движка: представление читает позицию/скорость и двигает
/// модель колобка и камеру. Шаг ограничен 0.05 с для устойчивости при просадках кадров.
/// </remarks>
public sealed class SurfaceWalker
{
    /// <summary>Скорость ходьбы, м/с.</summary>
    public const double WalkSpeed = 3.4;

    /// <summary>Скорость бега, м/с.</summary>
    public const double SprintSpeed = 5.8;

    /// <summary>Скорость крадущейся ходьбы (присед), м/с.</summary>
    public const double SneakSpeed = 1.55;

    /// <summary>Ускорение на земле, м/с².</summary>
    public const double GroundAcceleration = 22.0;

    /// <summary>Трение на земле, м/с².</summary>
    public const double GroundFriction = 28.0;

    /// <summary>Ускорение в воздухе, м/с².</summary>
    public const double AirAcceleration = 9.0;

    /// <summary>Трение в воздухе, м/с².</summary>
    public const double AirFriction = 1.5;

    /// <summary>Радиус колобка для коллизий, метры.</summary>
    public const double PlayerRadius = 0.32;

    /// <summary>Окно coyote-time после схода с уступа, секунды.</summary>
    public const double CoyoteTime = 0.10;

    /// <summary>Максимальный шаг вниз, который колобок «прилипает» к рельефу (а не падает), метры.</summary>
    public const double StepDownMax = 0.45;

    /// <summary>Максимальный шаг симуляции за кадр, секунды.</summary>
    public const double MaxStepSeconds = 0.05;

    private double _coyoteTimer;

    /// <summary>Локальная координата X, метры.</summary>
    public double X { get; private set; }

    /// <summary>Локальная координата Z, метры.</summary>
    public double Z { get; private set; }

    /// <summary>Высота над уровнем площадки (по рельефу/жидкости), метры.</summary>
    public double Y { get; private set; }

    /// <summary>Горизонтальная скорость по X, м/с.</summary>
    public double VelocityX { get; private set; }

    /// <summary>Вертикальная скорость, м/с.</summary>
    public double VelocityY { get; private set; }

    /// <summary>Горизонтальная скорость по Z, м/с.</summary>
    public double VelocityZ { get; private set; }

    /// <summary>Стоит ли колобок на поверхности.</summary>
    public bool Grounded { get; private set; }

    /// <summary>Разворот модели колобка, радианы (направление = (sin yaw, cos yaw)).</summary>
    public double FacingYaw { get; private set; }

    /// <summary>Модуль горизонтальной скорости, м/с.</summary>
    public double HorizontalSpeed => Math.Sqrt((VelocityX * VelocityX) + (VelocityZ * VelocityZ));

    /// <summary>Помещает колобка в точку выхода из корабля (или в заданную точку) с нулевой скоростью.</summary>
    /// <param name="layout">Участок поверхности.</param>
    /// <param name="x">Координата X; по умолчанию — точка выхода из корабля.</param>
    /// <param name="z">Координата Z; по умолчанию — точка выхода из корабля.</param>
    public void Reset(SurfaceLayout layout, double? x = null, double? z = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        X = x ?? layout.SpawnX;
        Z = z ?? layout.SpawnZ;
        Y = layout.WalkableHeight(X, Z);
        VelocityX = 0.0;
        VelocityY = 0.0;
        VelocityZ = 0.0;
        Grounded = true;
        _coyoteTimer = CoyoteTime;
        FacingYaw = layout.SpawnFacingYawRadians;
    }

    /// <summary>Выполняет один шаг прогулки.</summary>
    /// <param name="input">Вход управления за шаг.</param>
    /// <param name="deltaSeconds">Длительность шага, секунды (ограничивается <see cref="MaxStepSeconds"/>).</param>
    /// <param name="layout">Участок поверхности.</param>
    /// <param name="collectedIds">Собранные точки, чьи коллайдеры убраны (может быть <see langword="null"/>).</param>
    public void Step(
        in SurfaceWalkInput input,
        double deltaSeconds,
        SurfaceLayout layout,
        IReadOnlySet<string>? collectedIds = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        double dt = Math.Min(deltaSeconds, MaxStepSeconds);
        double moveX = double.IsFinite(input.MoveX) ? Math.Clamp(input.MoveX, -1.0, 1.0) : 0.0;
        double moveForward = double.IsFinite(input.MoveForward) ? Math.Clamp(input.MoveForward, -1.0, 1.0) : 0.0;
        double magnitude = Math.Sqrt((moveX * moveX) + (moveForward * moveForward));
        if (magnitude > 1.0)
        {
            moveX /= magnitude;
            moveForward /= magnitude;
        }

        double yaw = double.IsFinite(input.CameraYaw) ? input.CameraYaw : 0.0;
        double sinYaw = Math.Sin(yaw);
        double cosYaw = Math.Cos(yaw);
        double wishX = ((-sinYaw) * moveForward) + (cosYaw * moveX);
        double wishZ = ((-cosYaw) * moveForward) + (-sinYaw * moveX);
        double wishMagnitude = Math.Sqrt((wishX * wishX) + (wishZ * wishZ));
        if (wishMagnitude > 1.0)
        {
            wishX /= wishMagnitude;
            wishZ /= wishMagnitude;
        }

        double targetSpeed = input.Sneak
            ? SneakSpeed
            : input.Sprint ? SprintSpeed : WalkSpeed;
        double targetVx = wishX * targetSpeed;
        double targetVz = wishZ * targetSpeed;
        bool hasInput = wishMagnitude > 1e-4;
        if (hasInput)
        {
            double acceleration = (Grounded ? GroundAcceleration : AirAcceleration) * dt;
            VelocityX = MoveToward(VelocityX, targetVx, acceleration);
            VelocityZ = MoveToward(VelocityZ, targetVz, acceleration);
        }
        else
        {
            double friction = (Grounded ? GroundFriction : AirFriction) * dt;
            VelocityX = MoveToward(VelocityX, 0.0, friction);
            VelocityZ = MoveToward(VelocityZ, 0.0, friction);
        }

        if (Grounded)
        {
            _coyoteTimer = CoyoteTime;
            VelocityY = 0.0;
            if (input.JumpPressed)
            {
                VelocityY = SurfacePhysics.JumpSpeedMetersPerSecond;
                Grounded = false;
                _coyoteTimer = 0.0;
            }
        }
        else
        {
            if (input.JumpPressed && _coyoteTimer > 0.0)
            {
                VelocityY = SurfacePhysics.JumpSpeedMetersPerSecond;
                _coyoteTimer = 0.0;
            }

            _coyoteTimer = Math.Max(0.0, _coyoteTimer - dt);
            double gravity = SurfacePhysics.GravityMetersPerSecondSquared(layout.GravityG);
            VelocityY -= gravity * dt;
        }

        double vx = VelocityX;
        double vz = VelocityZ;
        double nx = X + (vx * dt);
        double nz = Z + (vz * dt);
        layout.ResolveWalkCollision(ref nx, ref nz, ref vx, ref vz, PlayerRadius, collectedIds);
        X = nx;
        Z = nz;
        VelocityX = vx;
        VelocityZ = vz;

        double ground = layout.WalkableHeight(X, Z);
        if (Grounded)
        {
            if (Y - ground > StepDownMax)
            {
                Grounded = false;
            }
            else
            {
                Y = ground;
                VelocityY = 0.0;
            }
        }

        if (!Grounded)
        {
            double newY = Y + (VelocityY * dt);
            if (newY <= ground)
            {
                Y = ground;
                VelocityY = 0.0;
                Grounded = true;
            }
            else
            {
                Y = newY;
            }
        }

        double horizontalSpeed = HorizontalSpeed;
        if (horizontalSpeed > 0.25)
        {
            FacingYaw = Math.Atan2(VelocityX, VelocityZ);
        }
    }

    private static double MoveToward(double current, double target, double maxDelta)
    {
        double delta = target - current;
        if (Math.Abs(delta) <= maxDelta)
        {
            return target;
        }

        return current + (Math.Sign(delta) * maxDelta);
    }
}
