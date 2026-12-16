using System;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Чистое состояние орбитальной камеры 3D-превью корабля: yaw/наклон/дистанция и авто-вращение.
/// </summary>
/// <remarks>
/// Не зависит от движка и тестируется отдельно. Углы — в радианах, дистанция — в условных
/// единицах сцены превью; <see cref="OrbitOffset"/> возвращает смещение камеры от цели взгляда.
/// </remarks>
public struct ShipyardPreviewCamera
{
    /// <summary>Начальный yaw камеры (ракурс 3/4 спереди), радианы.</summary>
    public const float DefaultYaw = 0.62f;

    /// <summary>Начальный наклон камеры, радианы.</summary>
    public const float DefaultPitch = 0.30f;

    /// <summary>Начальная дистанция камеры до цели.</summary>
    public const float DefaultDistance = 5.6f;

    /// <summary>Минимальная дистанция приближения.</summary>
    public const float MinDistance = 3.0f;

    /// <summary>Максимальная дистанция отдаления.</summary>
    public const float MaxDistance = 14.0f;

    /// <summary>Минимальный наклон камеры (чуть снизу), радианы.</summary>
    public const float MinPitch = -0.35f;

    /// <summary>Максимальный наклон камеры (почти сверху), радианы.</summary>
    public const float MaxPitch = 1.10f;

    /// <summary>Шаг зума за один щелчок колеса/ступень (множитель дистанции).</summary>
    public const float ZoomStepFactor = 0.9f;

    /// <summary>Скорость авто-вращения, радиан в секунду.</summary>
    public const float AutoRotateSpeed = 0.55f;

    /// <summary>Текущий yaw, радианы.</summary>
    public float Yaw { get; set; }

    /// <summary>Текущий наклон, радианы.</summary>
    public float Pitch { get; set; }

    /// <summary>Текущая дистанция камеры до цели.</summary>
    public float Distance { get; set; }

    /// <summary>Включено ли автоматическое медленное вращение модели.</summary>
    public bool AutoRotate { get; set; }

    /// <summary>Создаёт камеру в ракурсе по умолчанию (3/4 спереди, без авто-вращения).</summary>
    public static ShipyardPreviewCamera CreateDefault() => new()
    {
        Yaw = DefaultYaw,
        Pitch = DefaultPitch,
        Distance = DefaultDistance,
        AutoRotate = false,
    };

    /// <summary>Сбрасывает камеру в ракурс по умолчанию (авто-вращение выключается).</summary>
    public void Reset()
    {
        Yaw = DefaultYaw;
        Pitch = DefaultPitch;
        Distance = DefaultDistance;
        AutoRotate = false;
    }

    /// <summary>Вращает камеру вокруг цели с закольцовыванием yaw и ограничением наклона.</summary>
    /// <param name="deltaYaw">Приращение yaw, радианы.</param>
    /// <param name="deltaPitch">Приращение наклона, радианы.</param>
    public void OrbitBy(float deltaYaw, float deltaPitch)
    {
        if (!float.IsFinite(deltaYaw) || !float.IsFinite(deltaPitch))
        {
            return;
        }

        float yaw = Yaw + deltaYaw;
        const float twoPi = MathF.PI * 2f;
        yaw = (((yaw + MathF.PI) % twoPi) + twoPi) % twoPi - MathF.PI;
        Yaw = yaw;
        Pitch = Math.Clamp(Pitch + deltaPitch, MinPitch, MaxPitch);
    }

    /// <summary>Приближает (положительные шаги) или отдаляет (отрицательные) камеру.</summary>
    /// <param name="steps">Число шагов зума.</param>
    public void ZoomBy(float steps)
    {
        if (!float.IsFinite(steps))
        {
            return;
        }

        Distance = Math.Clamp(Distance * MathF.Pow(ZoomStepFactor, steps), MinDistance, MaxDistance);
    }

    /// <summary>Продвигает авто-вращение на заданное время.</summary>
    /// <param name="deltaSeconds">Время, с.</param>
    public void Advance(float deltaSeconds)
    {
        if (!AutoRotate || !float.IsFinite(deltaSeconds) || deltaSeconds <= 0f)
        {
            return;
        }

        OrbitBy(AutoRotateSpeed * deltaSeconds, 0f);
    }

    /// <summary>Смещение камеры относительно цели взгляда.</summary>
    public (float X, float Y, float Z) OrbitOffset()
    {
        float cosPitch = MathF.Cos(Pitch);
        return (
            Distance * cosPitch * MathF.Sin(Yaw),
            Distance * MathF.Sin(Pitch),
            Distance * cosPitch * MathF.Cos(Yaw));
    }
}
