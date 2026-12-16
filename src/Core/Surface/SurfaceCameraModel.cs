using System;

namespace DarkSpace.Core.Surface;

/// <summary>Режим обзора в прогулке по поверхности.</summary>
public enum SurfaceViewMode
{
    /// <summary>Третье лицо: камера за плечом колобка (по умолчанию).</summary>
    ThirdPerson = 0,

    /// <summary>Первое лицо: камера в визоре скафандра, модель колобка скрыта.</summary>
    FirstPerson = 1,
}

/// <summary>
/// Кадр камеры прогулки: высота глаз, доля приседа, доля перехода в первое лицо и
/// покачивание (head bob). Представление строит из него трансформацию камеры.
/// </summary>
/// <param name="EyeHeightMeters">Высота глаз над точкой опоры колобка, метры.</param>
/// <param name="Crouch01">Доля приседа 0..1 (красться).</param>
/// <param name="ViewBlend01">Переход третье→первое лицо 0..1 (0 — третье).</param>
/// <param name="BobVerticalMeters">Вертикальное покачивание, метры.</param>
/// <param name="BobLateralMeters">Боковое покачивание, метры.</param>
/// <param name="BobRollRadians">Крен покачивания, радианы.</param>
public readonly record struct SurfaceCameraPose(
    double EyeHeightMeters,
    double Crouch01,
    double ViewBlend01,
    double BobVerticalMeters,
    double BobLateralMeters,
    double BobRollRadians)
{
    /// <summary>Камера практически в первом лице (модель колобка можно скрыть).</summary>
    public bool IsFirstPersonView => ViewBlend01 >= SurfaceCameraModel.FirstPersonHideThreshold;
}

/// <summary>
/// Чистая детерминированная модель камеры прогулки: переключение первого/третьего лица с плавным
/// переходом, присед при крадущейся ходьбе, покачивание камеры (head bob) от скорости, которое
/// можно отключить. Не зависит от Godot: представление читает <see cref="Pose"/> и ставит камеру.
/// </summary>
/// <remarks>
/// Модель не хранит время кадра и не использует <see cref="System.Random"/>: единственный вход —
/// <c>dt</c>, скорость и состояние опоры, поэтому одинаковые шаги дают одинаковый кадр.
/// Режим (<see cref="Mode"/>) переживает выход из прогулки и сохраняется в течение сессии.
/// </remarks>
public sealed class SurfaceCameraModel
{
    /// <summary>Длительность плавного перехода между видами, секунды.</summary>
    public const double TransitionSeconds = 0.32;

    /// <summary>Длительность перехода в присед и обратно, секунды.</summary>
    public const double CrouchSeconds = 0.18;

    /// <summary>Высота глаз стоя (визор), метры.</summary>
    public const double StandEyeHeightMeters = 1.62;

    /// <summary>Высота глаз в приседе (красться), метры.</summary>
    public const double CrouchEyeHeightMeters = 1.02;

    /// <summary>Порог перехода, после которого первое лицо считается включённым (скрытие модели).</summary>
    public const double FirstPersonHideThreshold = 0.85;

    /// <summary>Амплитуда покачивания на скорости ходьбы, метры.</summary>
    public const double WalkBobMeters = 0.035;

    /// <summary>Амплитуда покачивания на бегу, метры.</summary>
    public const double SprintBobMeters = 0.058;

    /// <summary>Множитель амплитуды покачивания в приседе.</summary>
    public const double CrouchBobScale = 0.45;

    /// <summary>Боковое покачивание относительно вертикального (доля).</summary>
    public const double LateralBobScale = 0.55;

    /// <summary>Максимальный крен камеры от покачивания, радианы.</summary>
    public const double MaxBobRollRadians = 0.014;

    /// <summary>Минимальная скорость для покачивания, м/с.</summary>
    public const double MinBobSpeed = 0.35;

    /// <summary>Частота шагов на скорости ходьбы, шагов в секунду.</summary>
    public const double WalkBobFrequency = 1.55;

    /// <summary>Частота шагов на бегу, шагов в секунду.</summary>
    public const double SprintBobFrequency = 2.30;

    /// <summary>Скорость нарастания/затухания покачивания при старте/остановке, 1/с.</summary>
    public const double BobEnergyRate = 5.0;

    private const double TwoPi = Math.PI * 2.0;

    private double _viewBlend;
    private double _crouch;
    private double _bobPhase;
    private double _bobEnergy;

    /// <summary>Текущий режим обзора (переживает сессию прогулки).</summary>
    public SurfaceViewMode Mode { get; private set; } = SurfaceViewMode.ThirdPerson;

    /// <summary>Включено ли покачивание камеры (настройка сессии; по умолчанию включено).</summary>
    public bool HeadBobEnabled { get; set; } = true;

    /// <summary>Текущая доля перехода в первое лицо 0..1.</summary>
    public double ViewBlend01 => _viewBlend;

    /// <summary>Текущая доля приседа 0..1.</summary>
    public double Crouch01 => _crouch;

    /// <summary>Фаза покачивания, радианы (для тестов/отладки).</summary>
    public double BobPhase => _bobPhase;

    /// <summary>Энергия покачивания 0..1 (для тестов/отладки).</summary>
    public double BobEnergy => _bobEnergy;

    /// <summary>Переключает режим обзора; возвращает <see langword="true"/>, если режим изменился.</summary>
    public bool ToggleView()
    {
        Mode = Mode == SurfaceViewMode.FirstPerson ? SurfaceViewMode.ThirdPerson : SurfaceViewMode.FirstPerson;
        return true;
    }

    /// <summary>Задаёт режим обзора явно.</summary>
    /// <param name="mode">Нужный режим.</param>
    /// <returns><see langword="true"/>, если режим изменился.</returns>
    public bool SetView(SurfaceViewMode mode)
    {
        if (!Enum.IsDefined(mode) || Mode == mode)
        {
            return false;
        }

        Mode = mode;
        return true;
    }

    /// <summary>Немедленно ставит переход/присед/покачивание в целевое состояние (вход в прогулку).</summary>
    public void SnapToMode()
    {
        _viewBlend = Mode == SurfaceViewMode.FirstPerson ? 1.0 : 0.0;
        _crouch = 0.0;
        _bobPhase = 0.0;
        _bobEnergy = 0.0;
    }

    /// <summary>Продвигает переходы и покачивание на шаг времени.</summary>
    /// <param name="deltaSeconds">Шаг времени, секунды (неположительный/NaN игнорируется).</param>
    /// <param name="horizontalSpeed">Горизонтальная скорость колобка, м/с.</param>
    /// <param name="grounded">Стоит ли колобок на поверхности.</param>
    /// <param name="sneaking">Крадётся ли игрок (присед).</param>
    public void Advance(double deltaSeconds, double horizontalSpeed, bool grounded, bool sneaking)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        double dt = Math.Min(deltaSeconds, SurfaceWalker.MaxStepSeconds);
        double targetBlend = Mode == SurfaceViewMode.FirstPerson ? 1.0 : 0.0;
        _viewBlend = MoveToward(_viewBlend, targetBlend, dt / TransitionSeconds);
        _crouch = MoveToward(_crouch, sneaking ? 1.0 : 0.0, dt / CrouchSeconds);

        double speed = double.IsFinite(horizontalSpeed) ? Math.Max(0.0, horizontalSpeed) : 0.0;
        bool bobbing = HeadBobEnabled && grounded && speed >= MinBobSpeed;
        double targetEnergy = bobbing ? Math.Clamp(speed / SurfaceWalker.WalkSpeed, 0.25, 1.6) : 0.0;
        _bobEnergy = MoveToward(_bobEnergy, targetEnergy, dt * BobEnergyRate);
        if (!bobbing && _bobEnergy <= 0.0)
        {
            _bobPhase = 0.0;
            return;
        }

        double sprintNorm = Math.Clamp(
            (speed - SurfaceWalker.WalkSpeed) / Math.Max(1e-6, SurfaceWalker.SprintSpeed - SurfaceWalker.WalkSpeed),
            0.0,
            1.0);
        double frequency = WalkBobFrequency + ((SprintBobFrequency - WalkBobFrequency) * sprintNorm);
        _bobPhase += TwoPi * frequency * dt;
        if (_bobPhase > TwoPi * 1024.0)
        {
            // Держим фазу в компактном диапазоне: без потери точности на длинных прогулках.
            _bobPhase -= TwoPi * 1024.0;
        }
    }

    /// <summary>Собирает текущий кадр камеры (высота глаз, присед, переход и покачивание).</summary>
    public SurfaceCameraPose Pose()
    {
        double crouch = Math.Clamp(_crouch, 0.0, 1.0);
        double eye = StandEyeHeightMeters + ((CrouchEyeHeightMeters - StandEyeHeightMeters) * crouch);
        double speedAmplitude = WalkBobMeters + ((SprintBobMeters - WalkBobMeters) * Math.Clamp((_bobEnergy - 1.0) / 0.6, 0.0, 1.0));
        double amplitude = speedAmplitude
            * _bobEnergy
            * (1.0 + ((CrouchBobScale - 1.0) * crouch))
            * (HeadBobEnabled ? 1.0 : 0.0);
        double vertical = amplitude * Math.Cos(_bobPhase * 2.0) * 0.5;
        double lateral = amplitude * LateralBobScale * Math.Sin(_bobPhase);
        double roll = MaxBobRollRadians * _bobEnergy * Math.Sin(_bobPhase) * (1.0 - (crouch * 0.5));
        return new SurfaceCameraPose(eye, crouch, Math.Clamp(_viewBlend, 0.0, 1.0), vertical, lateral, roll);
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