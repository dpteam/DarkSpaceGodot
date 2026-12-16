using System;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>
/// Чистое состояние орбитальной камеры 3D-превью пилота в редакторе: yaw/pitch с ограничением
/// наклона, дистанция (зум), медленное авто-вращение (turntable) и экспоненциальное сглаживание.
/// </summary>
/// <remarks>
/// <para>
/// Не зависит от Godot-типов и системного времени: используется <c>PlayerEditorPreview3D</c> и
/// покрыт unit-тестами. Все методы устойчивы к <see cref="float.NaN"/>, бесконечностям и
/// отрицательному/нулевому шагу времени; yaw нормализуется в диапазон <c>[-π, π)</c>.
/// </para>
/// <para>
/// Угол <see cref="Yaw"/> = 0 соответствует взгляду спереди (камера на +Z смотрит на -Z),
/// положительный yaw уводит камеру вправо (к +X), положительный <see cref="Pitch"/> поднимает
/// камеру над персонажем. <see cref="OrbitOffset"/> возвращает смещение камеры от цели.
/// </para>
/// </remarks>
public sealed class PilotPreviewCamera
{
    /// <summary>Минимальный наклон камеры (радианы, взгляд чуть снизу).</summary>
    public const float MinPitch = -0.30f;

    /// <summary>Максимальный наклон камеры (радианы, взгляд сверху).</summary>
    public const float MaxPitch = 1.10f;

    /// <summary>Наклон камеры по умолчанию (радианы, лёгкий взгляд сверху).</summary>
    public const float DefaultPitch = 0.20f;

    /// <summary>Yaw камеры по умолчанию (радианы, ракурс 3/4 спереди).</summary>
    public const float DefaultYaw = 0.62f;

    /// <summary>Минимальная дистанция до цели (максимальное приближение).</summary>
    public const float MinDistance = 2.3f;

    /// <summary>Максимальная дистанция до цели (максимальное отдаление).</summary>
    public const float MaxDistance = 6.8f;

    /// <summary>Дистанция по умолчанию (радианы не при чём — мировые единицы сцены).</summary>
    public const float DefaultDistance = 4.4f;

    /// <summary>Скорость медленного авто-вращения (радиан в секунду, ~31.5°/с).</summary>
    /// <remarks>Пока авто-вращение выключено тумблером (мышь/<c>T</c>/<c>R</c>/геймпад), шаг равен нулю.</remarks>
    public const float AutoRotateSpeed = 0.55f;

    /// <summary>Состояние авто-вращения по умолчанию при первом открытии панели редактора.</summary>
    public const bool DefaultAutoRotate = true;

    /// <summary>Скорость вращения клавишами Q/E или правым стиком (радиан в секунду).</summary>
    public const float RotateSpeed = 1.8f;

    /// <summary>Множитель дистанции на один шаг колеса мыши (внутрь — ближе).</summary>
    public const float ZoomStepFactor = 0.90f;

    /// <summary>Скорость экспоненциального сглаживания камеры (чем больше — тем резче).</summary>
    public const float Smoothing = 14.0f;

    /// <summary>Чувствительность перетаскивания мышью: радиан на пиксель.</summary>
    public const float DragSensitivity = 0.012f;

    /// <summary>Максимальный шаг времени за один вызов <see cref="Advance"/> (защита от скачков), с.</summary>
    public const float MaxDeltaSeconds = 0.25f;

    private const float SnapEpsilon = 0.0001f;

    /// <summary>Текущий yaw камеры (радианы, <c>[-π, π)</c>).</summary>
    public float Yaw { get; private set; } = DefaultYaw;

    /// <summary>Текущий наклон камеры (радианы, <see cref="MinPitch"/>..<see cref="MaxPitch"/>).</summary>
    public float Pitch { get; private set; } = DefaultPitch;

    /// <summary>Текущая дистанция до цели.</summary>
    public float Distance { get; private set; } = DefaultDistance;

    /// <summary>Целевой yaw (к нему плавно подтягивается <see cref="Yaw"/>).</summary>
    public float TargetYaw { get; private set; } = DefaultYaw;

    /// <summary>Целевой наклон (к нему плавно подтягивается <see cref="Pitch"/>).</summary>
    public float TargetPitch { get; private set; } = DefaultPitch;

    /// <summary>Целевая дистанция (к ней плавно подтягивается <see cref="Distance"/>).</summary>
    public float TargetDistance { get; private set; } = DefaultDistance;

    /// <summary>
    /// Включено ли медленное авто-вращение (turntable) вокруг персонажа. Единое состояние для
    /// тумблера в панели, клавиш <c>T</c>/<c>R</c> и кнопки геймпада; выключение замораживает
    /// <see cref="TargetYaw"/>, и камера плавно останавливается на текущем угле.
    /// </summary>
    public bool AutoRotate { get; private set; } = DefaultAutoRotate;

    /// <summary>Нормализует угол в диапазон <c>[-π, π)</c>; нечисловые значения дают 0.</summary>
    /// <param name="radians">Угол в радианах.</param>
    /// <returns>Нормализованный угол.</returns>
    public static float NormalizeAngle(float radians)
    {
        if (!float.IsFinite(radians))
        {
            return 0.0f;
        }

        float wrapped = (radians + MathF.PI) % MathF.Tau;
        if (wrapped < 0.0f)
        {
            wrapped += MathF.Tau;
        }

        return wrapped - MathF.PI;
    }

    /// <summary>Разворачивает разницу углов в ближайшую сторону в диапазон <c>[-π, π)</c>.</summary>
    /// <param name="delta">Разность углов в радианах.</param>
    /// <returns>Кратчайшая разность.</returns>
    public static float WrapAngleDelta(float delta) => NormalizeAngle(delta);

    /// <summary>Зажимает наклон в <see cref="MinPitch"/>..<see cref="MaxPitch"/>; нечисловые значения дают значение по умолчанию.</summary>
    /// <param name="pitch">Наклон в радианах.</param>
    /// <returns>Безопасный наклон.</returns>
    public static float ClampPitch(float pitch)
    {
        if (!float.IsFinite(pitch))
        {
            return DefaultPitch;
        }

        return Math.Clamp(pitch, MinPitch, MaxPitch);
    }

    /// <summary>Зажимает дистанцию в <see cref="MinDistance"/>..<see cref="MaxDistance"/>; нечисловые значения дают значение по умолчанию.</summary>
    /// <param name="distance">Дистанция камеры.</param>
    /// <returns>Безопасная дистанция.</returns>
    public static float ClampDistance(float distance)
    {
        if (!float.IsFinite(distance))
        {
            return DefaultDistance;
        }

        return Math.Clamp(distance, MinDistance, MaxDistance);
    }

    /// <summary>
    /// Возвращает смещение камеры от точки взгляда для текущих углов и дистанции:
    /// <c>x = sin(yaw)·cos(pitch)·distance</c>, <c>y = sin(pitch)·distance</c>,
    /// <c>z = cos(yaw)·cos(pitch)·distance</c>.
    /// </summary>
    /// <returns>Смещение камеры относительно цели в мировых единицах.</returns>
    public (float X, float Y, float Z) OrbitOffset()
    {
        float cosPitch = MathF.Cos(Pitch);
        return (
            MathF.Sin(Yaw) * cosPitch * Distance,
            MathF.Sin(Pitch) * Distance,
            MathF.Cos(Yaw) * cosPitch * Distance);
    }

    /// <summary>Сбрасывает углы и дистанцию к приятному ракурсу 3/4 спереди и мгновенно применяет их.</summary>
    /// <remarks>Режим <see cref="AutoRotate"/> не меняется.</remarks>
    public void Reset()
    {
        TargetYaw = DefaultYaw;
        TargetPitch = DefaultPitch;
        TargetDistance = DefaultDistance;
        Yaw = DefaultYaw;
        Pitch = DefaultPitch;
        Distance = DefaultDistance;
    }

    /// <summary>Поворачивает камеру на заданный шаг (например, от перетаскивания мышью).</summary>
    /// <param name="deltaYaw">Приращение yaw в радианах (положительное — камера вправо).</param>
    /// <param name="deltaPitch">Приращение наклона в радианах (положительное — камера выше).</param>
    public void OrbitBy(float deltaYaw, float deltaPitch)
    {
        if (float.IsFinite(deltaYaw) && deltaYaw != 0.0f)
        {
            TargetYaw = NormalizeAngle(TargetYaw + deltaYaw);
        }

        if (float.IsFinite(deltaPitch) && deltaPitch != 0.0f)
        {
            TargetPitch = ClampPitch(TargetPitch + deltaPitch);
        }
    }

    /// <summary>Вращает камеру от удерживаемого ввода (Q/E, правый стик) за шаг времени.</summary>
    /// <param name="yawInput">Ввод по yaw: −1..+1 (положительный — вправо).</param>
    /// <param name="pitchInput">Ввод по наклону: −1..+1 (положительный — выше).</param>
    /// <param name="deltaSeconds">Шаг времени, с.</param>
    public void RotateInput(float yawInput, float pitchInput, float deltaSeconds)
    {
        if (!float.IsFinite(deltaSeconds) || deltaSeconds <= 0.0f)
        {
            return;
        }

        float dt = MathF.Min(deltaSeconds, MaxDeltaSeconds);
        float yaw = float.IsFinite(yawInput) ? Math.Clamp(yawInput, -1.0f, 1.0f) : 0.0f;
        float pitch = float.IsFinite(pitchInput) ? Math.Clamp(pitchInput, -1.0f, 1.0f) : 0.0f;
        OrbitBy(yaw * RotateSpeed * dt, pitch * RotateSpeed * dt);
    }

    /// <summary>Приближает (положительный шаг) или отдаляет (отрицательный) камеру на число шагов колеса.</summary>
    /// <param name="steps">Число шагов зума (например, +1 — колесо вверх/приблизить).</param>
    public void ZoomBy(float steps)
    {
        if (!float.IsFinite(steps) || steps == 0.0f)
        {
            return;
        }

        float factor = MathF.Pow(ZoomStepFactor, steps);
        TargetDistance = ClampDistance(TargetDistance * factor);
    }

    /// <summary>
    /// Переключает авто-вращение и возвращает новое состояние. Единственный способ смены
    /// состояния для тумблера, <c>T</c>, <c>R</c> и геймпад-кнопки — противоположных состояний
    /// не возникает. Текущие углы, наклон и дистанция не сбрасываются; при выключении
    /// <see cref="TargetYaw"/> замораживается и <see cref="Advance"/> плавно доводит до него камеру.
    /// </summary>
    /// <returns><see langword="true"/>, если авто-вращение включено.</returns>
    public bool ToggleAutoRotate()
    {
        AutoRotate = !AutoRotate;
        return AutoRotate;
    }

    /// <summary>Включает или выключает авто-вращение явно, не сбрасывая ракурс и зум.</summary>
    /// <param name="enabled">Новое состояние.</param>
    public void SetAutoRotate(bool enabled)
    {
        AutoRotate = enabled;
    }

    /// <summary>
    /// Продвигает авто-вращение и сглаживает текущие углы/дистанцию к целевым.
    /// </summary>
    /// <param name="deltaSeconds">Шаг времени, с (нечисловой/отрицательный игнорируется).</param>
    /// <param name="suspendAutoRotate">
    /// Приостановить авто-вращение на этот шаг (например, пока пользователь тянет мышь или жмёт Q/E).
    /// </param>
    public void Advance(float deltaSeconds, bool suspendAutoRotate = false)
    {
        if (!float.IsFinite(deltaSeconds) || deltaSeconds <= 0.0f)
        {
            return;
        }

        float dt = MathF.Min(deltaSeconds, MaxDeltaSeconds);
        if (AutoRotate && !suspendAutoRotate)
        {
            TargetYaw = NormalizeAngle(TargetYaw + (AutoRotateSpeed * dt));
        }

        float alpha = 1.0f - MathF.Exp(-Smoothing * dt);
        float yawDelta = WrapAngleDelta(TargetYaw - Yaw);
        Yaw = NormalizeAngle(Yaw + (yawDelta * alpha));
        if (MathF.Abs(WrapAngleDelta(TargetYaw - Yaw)) < SnapEpsilon && MathF.Abs(yawDelta) < SnapEpsilon)
        {
            Yaw = TargetYaw;
        }

        Pitch = SmoothScalar(Pitch, TargetPitch, alpha);
        Distance = SmoothScalar(Distance, TargetDistance, alpha);
    }

    /// <summary>Мгновенно доводит текущие значения до целевых (для тестов и первого кадра).</summary>
    public void SnapToTarget()
    {
        Yaw = TargetYaw;
        Pitch = TargetPitch;
        Distance = TargetDistance;
    }

    private static float SmoothScalar(float current, float target, float alpha)
    {
        float diff = target - current;
        if (MathF.Abs(diff) < SnapEpsilon)
        {
            return target;
        }

        float next = current + (diff * alpha);
        if (MathF.Abs(target - next) < SnapEpsilon)
        {
            return target;
        }

        return next;
    }
}
