using System;

namespace DarkSpace.Core.Audio;

/// <summary>Событие шага или приземления локального игрока в хабе.</summary>
/// <param name="Variant">Вариант тембра шага 0..3 (чередуется детерминированно).</param>
/// <param name="IsLanding">true — приземление после падения/прыжка (более низкий «тук»).</param>
/// <param name="PitchScale">Множитель высоты (0.8..1.2).</param>
/// <param name="VolumeOffsetDb">Добавка громкости в dB относительно базового уровня шага.</param>
public readonly record struct HubFootstepEvent(int Variant, bool IsLanding, float PitchScale, float VolumeOffsetDb);

/// <summary>
/// Чистая детерминированная логика шагов локального игрока: считает пройденную по полу
/// дистанцию, выдаёт шаг каждые ~0.7 м и отдельный «тук» приземления. Без Godot и таймеров:
/// вызывающий передаёт dt, горизонтальную скорость и состояние пола.
/// </summary>
public sealed class HubFootstepTracker
{
    /// <summary>Минимальная горизонтальная скорость для шагов, м/с.</summary>
    public const float MinMoveSpeed = 0.35f;

    /// <summary>Эталонная скорость ходьбы, м/с (как в хабе).</summary>
    public const float WalkSpeedReference = 3.1f;

    /// <summary>Эталонная скорость бега, м/с (как в хабе).</summary>
    public const float SprintSpeedReference = 5.0f;

    /// <summary>Длина шага на минимальной скорости, м.</summary>
    public const float MinStrideMeters = 0.58f;

    /// <summary>Максимальная длина шага (на бегу), м.</summary>
    public const float MaxStrideMeters = 0.82f;

    /// <summary>Минимальная скорость падения для «тука» приземления, м/с (отрицательная по знаку).</summary>
    public const float LandingMinFallSpeed = 1.6f;

    /// <summary>Число вариантов тембра шага.</summary>
    public const int VariantCount = 4;

    private float _distance;
    private bool _wasGrounded = true;

    /// <summary>Сколько шагов/приземлений уже выдано с последнего сброса.</summary>
    public int StepCount { get; private set; }

    /// <summary>Накопленная дистанция с последнего шага, м (для отладки/тестов).</summary>
    public float PendingDistance => _distance;

    /// <summary>Сбрасывает накопленную дистанцию и счётчик (при спавне/телепорте/старте сцены).</summary>
    public void Reset()
    {
        _distance = 0f;
        _wasGrounded = true;
        StepCount = 0;
    }

    /// <summary>Длина шага для горизонтальной скорости: растёт от <see cref="MinStrideMeters"/> до <see cref="MaxStrideMeters"/>.</summary>
    /// <param name="planarSpeed">Горизонтальная скорость, м/с.</param>
    /// <returns>Длина шага в метрах.</returns>
    public static float StrideForSpeed(float planarSpeed)
    {
        if (!float.IsFinite(planarSpeed) || planarSpeed <= MinMoveSpeed)
        {
            return MinStrideMeters;
        }

        float t = Math.Clamp((planarSpeed - MinMoveSpeed) / (SprintSpeedReference - MinMoveSpeed), 0f, 1f);
        return MinStrideMeters + ((MaxStrideMeters - MinStrideMeters) * t);
    }

    /// <summary>
    /// Обновляет трекер за кадр. Возвращает <see langword="true"/>, если в этом кадре нужно
    /// проиграть шаг или приземление (не более одного события за кадр).
    /// </summary>
    /// <param name="dt">Шаг времени, с (неположительный/NaN игнорируется).</param>
    /// <param name="planarSpeed">Горизонтальная скорость игрока после MoveAndSlide, м/с.</param>
    /// <param name="grounded">Стоит ли игрок на полу.</param>
    /// <param name="verticalSpeedBeforeMove">Вертикальная скорость до MoveAndSlide, м/с (для силы приземления).</param>
    /// <param name="step">Событие шага/приземления при возврате true.</param>
    /// <returns><see langword="true"/>, если есть событие.</returns>
    public bool Update(float dt, float planarSpeed, bool grounded, float verticalSpeedBeforeMove, out HubFootstepEvent step)
    {
        step = default;
        if (!float.IsFinite(dt) || dt <= 0f)
        {
            return false;
        }

        if (!float.IsFinite(planarSpeed))
        {
            planarSpeed = 0f;
        }

        planarSpeed = Math.Max(0f, planarSpeed);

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
                step = new HubFootstepEvent(0, true, 0.86f, 1.5f);
                return true;
            }

            if (planarSpeed < MinMoveSpeed)
            {
                return false;
            }
        }

        if (planarSpeed < MinMoveSpeed)
        {
            _distance = 0f;
            return false;
        }

        float stride = StrideForSpeed(planarSpeed);
        _distance += planarSpeed * dt;
        if (_distance < stride)
        {
            return false;
        }

        _distance -= stride;
        // Защита от гигантского dt: не копим «долг» шагов на будущие кадры.
        if (_distance >= stride)
        {
            _distance = 0f;
        }

        int variant = StepCount % VariantCount;
        StepCount++;
        float walkNorm = Math.Clamp(planarSpeed / WalkSpeedReference, 0f, 1f);
        float sprintNorm = Math.Clamp((planarSpeed - WalkSpeedReference) / (SprintSpeedReference - WalkSpeedReference), 0f, 1f);
        float pitch = planarSpeed > WalkSpeedReference
            ? 1.0f + (0.06f * sprintNorm)
            : 0.94f + (0.06f * walkNorm);
        float volumeDb = -4.0f + (4.0f * walkNorm) + (1.5f * sprintNorm);
        step = new HubFootstepEvent(variant, false, pitch, volumeDb);
        return true;
    }
}

/// <summary>Тип дверного/шлюзового звука хаба.</summary>
public enum HubDoorSoundKind
{
    /// <summary>Без звука.</summary>
    None,

    /// <summary>Мягкий проход в комнату (коридор → комната).</summary>
    DoorOpen,

    /// <summary>Мягкий проход в коридор (комната → коридор).</summary>
    DoorClose,

    /// <summary>Створки шлюза «ШЛЮЗ 3» открываются.</summary>
    GateOpen,

    /// <summary>Створки шлюза «ШЛЮЗ 3» закрываются.</summary>
    GateClose,
}

/// <summary>Чистые правила дверных звуков хаба: классификация переходов между зонами и створками шлюза.</summary>
public static class HubRoomAudio
{
    /// <summary>Минимальный интервал между дверными звуками, с (антиспам на границе зон).</summary>
    public const float MinCueIntervalSeconds = 0.9f;

    /// <summary>Является ли зона коридором (id начинается с <c>corridor_</c>).</summary>
    /// <param name="roomId">Идентификатор зоны.</param>
    /// <returns><see langword="true"/> для коридора.</returns>
    public static bool IsCorridor(string? roomId)
        => !string.IsNullOrEmpty(roomId) && roomId.StartsWith("corridor_", StringComparison.Ordinal);

    /// <summary>Классифицирует переход между зонами: вход в комнату — открытие, выход в коридор — закрытие.</summary>
    /// <param name="previousRoomId">Предыдущая зона (пусто — старт/телепорт).</param>
    /// <param name="nextRoomId">Новая зона.</param>
    /// <returns>Дверной звук или <see cref="HubDoorSoundKind.None"/>.</returns>
    public static HubDoorSoundKind ClassifyTransition(string? previousRoomId, string? nextRoomId)
    {
        if (string.IsNullOrEmpty(previousRoomId) || string.IsNullOrEmpty(nextRoomId)
            || string.Equals(previousRoomId, nextRoomId, StringComparison.Ordinal))
        {
            return HubDoorSoundKind.None;
        }

        bool previousCorridor = IsCorridor(previousRoomId);
        bool nextCorridor = IsCorridor(nextRoomId);
        if (previousCorridor && !nextCorridor)
        {
            return HubDoorSoundKind.DoorOpen;
        }

        if (!previousCorridor && nextCorridor)
        {
            return HubDoorSoundKind.DoorClose;
        }

        return HubDoorSoundKind.None;
    }

    /// <summary>Классифицирует смену цели створок шлюза (открыть/закрыть).</summary>
    /// <param name="wasOpenTarget">Створки должны были быть открыты в прошлом кадре.</param>
    /// <param name="isOpenTarget">Створки должны быть открыты сейчас.</param>
    /// <returns>Звук створок или <see cref="HubDoorSoundKind.None"/>.</returns>
    public static HubDoorSoundKind GateMotionCue(bool wasOpenTarget, bool isOpenTarget)
    {
        if (!wasOpenTarget && isOpenTarget)
        {
            return HubDoorSoundKind.GateOpen;
        }

        if (wasOpenTarget && !isOpenTarget)
        {
            return HubDoorSoundKind.GateClose;
        }

        return HubDoorSoundKind.None;
    }
}

/// <summary>
/// Шлюз антиспама для дверных звуков хаба: не чаще одного звука за
/// <see cref="HubRoomAudio.MinCueIntervalSeconds"/> секунд; кулдаун общий для переходов и створок.
/// </summary>
public sealed class HubDoorAudioGate
{
    private float _cooldown;

    /// <summary>Оставшийся кулдаун, с.</summary>
    public float CooldownSeconds => _cooldown;

    /// <summary>Сбрасывает кулдаун (при спавне/старте прогулки).</summary>
    public void Reset() => _cooldown = 0f;

    /// <summary>Продвигает кулдаун на <paramref name="dt"/> секунд.</summary>
    /// <param name="dt">Шаг времени, с.</param>
    public void Advance(float dt)
    {
        if (!float.IsFinite(dt) || dt <= 0f)
        {
            return;
        }

        _cooldown = Math.Max(0f, _cooldown - dt);
    }

    /// <summary>Пытается получить дверной звук для перехода между зонами (с учётом кулдауна).</summary>
    /// <param name="previousRoomId">Предыдущая зона.</param>
    /// <param name="nextRoomId">Новая зона.</param>
    /// <returns>Звук или <see cref="HubDoorSoundKind.None"/>.</returns>
    public HubDoorSoundKind TryTransition(string? previousRoomId, string? nextRoomId)
        => Claim(HubRoomAudio.ClassifyTransition(previousRoomId, nextRoomId));

    /// <summary>Пытается получить звук смены состояния створок шлюза (с учётом кулдауна).</summary>
    /// <param name="wasOpenTarget">Прошлая цель створок.</param>
    /// <param name="isOpenTarget">Новая цель створок.</param>
    /// <returns>Звук или <see cref="HubDoorSoundKind.None"/>.</returns>
    public HubDoorSoundKind TryGateMotion(bool wasOpenTarget, bool isOpenTarget)
        => Claim(HubRoomAudio.GateMotionCue(wasOpenTarget, isOpenTarget));

    /// <summary>Пытается занять кулдаун под конкретный звук (например, посадку в шлюз).</summary>
    /// <param name="candidate">Желаемый звук.</param>
    /// <returns>Тот же звук, если кулдаун свободен, иначе <see cref="HubDoorSoundKind.None"/>.</returns>
    public HubDoorSoundKind TryCue(HubDoorSoundKind candidate) => Claim(candidate);

    private HubDoorSoundKind Claim(HubDoorSoundKind cue)
    {
        if (cue == HubDoorSoundKind.None || _cooldown > 0f)
        {
            return HubDoorSoundKind.None;
        }

        _cooldown = HubRoomAudio.MinCueIntervalSeconds;
        return cue;
    }
}
