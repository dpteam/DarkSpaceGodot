using System;

namespace DarkSpace.Core.Surface;

/// <summary>Событие шага/приземления на поверхности планеты.</summary>
/// <param name="Variant">Вариант тембра 0..3 (чередуется детерминированно).</param>
/// <param name="Ground">Тип грунта под ногой (тембр, пыль/брызги, громкость).</param>
/// <param name="IsLanding"><see langword="true"/> — приземление после прыжка/падения.</param>
/// <param name="VolumeOffsetDb">Добавка громкости в dB относительно базового уровня шага.</param>
/// <param name="PitchScale">Множитель высоты шага (0.8..1.2).</param>
/// <param name="Sneaking">Шаг сделан крадучись (тише и ниже).</param>
/// <param name="Sprinting">Шаг сделан на бегу.</param>
public readonly record struct SurfaceStepEvent(
    int Variant,
    SurfaceGroundKind Ground,
    bool IsLanding,
    float VolumeOffsetDb,
    float PitchScale,
    bool Sneaking,
    bool Sprinting);

/// <summary>
/// Чистая детерминированная логика шагов на поверхности: копит пройденную дистанцию и выдаёт
/// событие шага по длине шага от скорости (шаг/бег/красться) и отдельный «тук» приземления.
/// Без Godot и таймеров: вызывающий передаёт <c>dt</c>, скорость, опору и тип грунта.
/// </summary>
/// <remarks>
/// Длина шага растёт от <see cref="SneakStrideMeters"/> (красться) до
/// <see cref="MaxStrideMeters"/> (бег), поэтому частота шагов и звук совпадают с реальной скоростью
/// <see cref="SurfaceWalker"/>. Одинаковая последовательность кадров даёт одинаковые события.
/// </remarks>
public sealed class SurfaceFootstepTracker
{
    /// <summary>Минимальная горизонтальная скорость для шагов, м/с.</summary>
    public const float MinMoveSpeed = 0.25f;

    /// <summary>Длина шага в приседе (красться), м.</summary>
    public const float SneakStrideMeters = 0.42f;

    /// <summary>Длина шага на скорости ходьбы, м.</summary>
    public const float WalkStrideMeters = 0.62f;

    /// <summary>Максимальная длина шага на бегу, м.</summary>
    public const float MaxStrideMeters = 0.92f;

    /// <summary>Минимальная скорость падения для «тука» приземления, м/с (по модулю).</summary>
    public const float LandingMinFallSpeed = 1.6f;

    /// <summary>Число вариантов тембра шага.</summary>
    public const int VariantCount = 4;

    private float _distance;
    private bool _wasGrounded = true;

    /// <summary>Сколько шагов/приземлений выдано с последнего сброса.</summary>
    public int StepCount { get; private set; }

    /// <summary>Накопленная дистанция с последнего шага, м (для тестов/отладки).</summary>
    public float PendingDistance => _distance;

    /// <summary>Сбрасывает накопленную дистанцию и счётчик (вход в прогулку/телепорт/посадка).</summary>
    public void Reset()
    {
        _distance = 0f;
        _wasGrounded = true;
        StepCount = 0;
    }

    /// <summary>Длина шага для скорости и режима: присед — короткий, бег — длинный.</summary>
    /// <param name="planarSpeed">Горизонтальная скорость, м/с.</param>
    /// <param name="sneaking">Идёт ли игрок крадучись.</param>
    /// <returns>Длина шага в метрах.</returns>
    public static float StrideForSpeed(float planarSpeed, bool sneaking)
    {
        float speed = float.IsFinite(planarSpeed) ? Math.Max(0f, planarSpeed) : 0f;
        if (sneaking)
        {
            float sneakT = Math.Clamp(speed / (float)SurfaceWalker.SneakSpeed, 0f, 1f);
            return SneakStrideMeters * (0.85f + (0.15f * sneakT));
        }

        if (speed <= MinMoveSpeed)
        {
            return WalkStrideMeters;
        }

        float sprintT = Math.Clamp(
            (speed - (float)SurfaceWalker.WalkSpeed) / (float)(SurfaceWalker.SprintSpeed - SurfaceWalker.WalkSpeed),
            0f,
            1f);
        return WalkStrideMeters + ((MaxStrideMeters - WalkStrideMeters) * sprintT);
    }

    /// <summary>Обновляет трекер за кадр: не более одного события шага/приземления на кадр.</summary>
    /// <param name="dt">Шаг времени, с (неположительный/NaN игнорируется).</param>
    /// <param name="planarSpeed">Горизонтальная скорость после шага симуляции, м/с.</param>
    /// <param name="grounded">Стоит ли колобок на поверхности.</param>
    /// <param name="verticalSpeedBeforeMove">Вертикальная скорость до шага, м/с (сила приземления).</param>
    /// <param name="sneaking">Крадётся ли игрок.</param>
    /// <param name="ground">Тип грунта под ногой.</param>
    /// <param name="step">Событие шага/приземления, если метод вернул <see langword="true"/>.</param>
    /// <returns><see langword="true"/>, если в этом кадре есть событие.</returns>
    public bool Update(
        float dt,
        float planarSpeed,
        bool grounded,
        float verticalSpeedBeforeMove,
        bool sneaking,
        SurfaceGroundKind ground,
        out SurfaceStepEvent step)
    {
        step = default;
        if (!float.IsFinite(dt) || dt <= 0f)
        {
            return false;
        }

        float speed = float.IsFinite(planarSpeed) ? Math.Max(0f, planarSpeed) : 0f;
        if (!grounded)
        {
            // В воздухе шаги не считаем: после прыжка дистанция начинается заново.
            _distance = 0f;
            _wasGrounded = false;
            return false;
        }

        bool justLanded = !_wasGrounded;
        _wasGrounded = true;
        if (justLanded)
        {
            _distance = 0f;
            if (float.IsFinite(verticalSpeedBeforeMove) && verticalSpeedBeforeMove <= -LandingMinFallSpeed)
            {
                StepCount++;
                step = new SurfaceStepEvent(0, ground, true, 1.5f, 0.84f, sneaking, false);
                return true;
            }
        }

        if (speed < MinMoveSpeed)
        {
            _distance = 0f;
            return false;
        }

        float stride = StrideForSpeed(speed, sneaking);
        _distance += speed * dt;
        if (_distance < stride)
        {
            return false;
        }

        _distance -= stride;
        if (_distance >= stride)
        {
            // Защита от гигантского dt: не копим «долг» шагов на будущие кадры.
            _distance = 0f;
        }

        bool sprinting = !sneaking && speed > (float)SurfaceWalker.WalkSpeed + 0.15f;
        float walkNorm = Math.Clamp(speed / (float)SurfaceWalker.WalkSpeed, 0f, 1f);
        float sprintNorm = Math.Clamp(
            (speed - (float)SurfaceWalker.WalkSpeed) / (float)(SurfaceWalker.SprintSpeed - SurfaceWalker.WalkSpeed),
            0f,
            1f);
        float loudness = (float)SurfaceGroundModel.LoudnessFactor(ground);
        float volumeDb;
        if (sneaking)
        {
            volumeDb = -13.0f + (1.5f * walkNorm);
        }
        else if (sprinting)
        {
            volumeDb = -1.0f + (3.0f * sprintNorm);
        }
        else
        {
            volumeDb = -6.0f + (4.0f * walkNorm);
        }

        volumeDb *= loudness;
        float pitch = sneaking
            ? 0.88f
            : sprinting ? 1.05f + (0.04f * sprintNorm) : 0.95f + (0.05f * walkNorm);
        int variant = StepCount % VariantCount;
        StepCount++;
        step = new SurfaceStepEvent(variant, ground, false, volumeDb, pitch, sneaking, sprinting);
        return true;
    }
}