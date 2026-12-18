using System;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.UI;

/// <summary>Фаза визуального гиперпрыжка.</summary>
public enum HyperjumpPhase
{
    /// <summary>Переход не идёт (до старта или после прибытия).</summary>
    Idle,

    /// <summary>Раскрутка привода: звёзды начинают вытягиваться.</summary>
    Spooling,

    /// <summary>Разгон до FTL: полосы скорости и туннель набирают силу.</summary>
    Accelerating,

    /// <summary>Сверхсветовой коридор: максимальная скорость, тикает счётчик дистанции.</summary>
    Cruising,

    /// <summary>Торможение: туннель схлопывается, полосы укорачиваются.</summary>
    Decelerating,

    /// <summary>Вспышка прибытия и выход из FTL.</summary>
    Arriving,
}

/// <summary>
/// Чистая детерминированная временная шкала гиперпрыжка: фазы, общий прогресс, счётчик
/// пройденной дистанции, сила полос/туннеля и вспышка прибытия.
/// </summary>
/// <remarks>
/// <para>
/// Не содержит Godot-типов, случайности и системного времени: продвигается только явным
/// <see cref="Advance"/>, поэтому одинаковые шаги дают одинаковые значения на любой машине.
/// Длительности приходят из <see cref="HyperjumpDuration"/> (дистанция + класс привода).
/// </para>
/// <para>
/// Прибытие объявляется ровно один раз, когда шкала входит в <see cref="HyperjumpPhase.Arriving"/>
/// (начало вспышки): вызывающий код меняет систему под белой вспышкой, без загрузочного экрана.
/// <see cref="SkipToArrival"/> доводит шкалу до конца и тоже вызывает прибытие ровно один раз —
/// так работает пропуск длинного перехода.
/// </para>
/// </remarks>
public sealed class HyperjumpTimeline
{
    private const float CompleteEpsilon = 1e-5f;

    private HyperjumpDuration _duration = HyperjumpDuration.For(0.0, JumpTech.Standard, creative: false);
    private float _elapsed;
    private double _distanceTravelled;
    private bool _arriveNotified;
    private Action? _onArrive;

    /// <summary>Текущая фаза перехода.</summary>
    public HyperjumpPhase Phase { get; private set; } = HyperjumpPhase.Idle;

    /// <summary>Санитизированные длительности текущего (или последнего) перехода.</summary>
    public HyperjumpDuration Duration => _duration;

    /// <summary>Полная длительность перехода, секунды.</summary>
    public float TotalSeconds => _duration.TotalSeconds;

    /// <summary>Время с момента <see cref="Start"/>, секунды (не превышает <see cref="TotalSeconds"/>).</summary>
    public float ElapsedSeconds => _elapsed;

    /// <summary>Общий прогресс перехода [0, 1], монотонный.</summary>
    public float Progress { get; private set; }

    /// <summary>Прогресс текущей фазы [0, 1].</summary>
    public float PhaseProgress { get; private set; }

    /// <summary>
    /// Пролетённая дистанция, св. лет (монотонно растёт до <see cref="HyperjumpDuration.DistanceLy"/>).
    /// </summary>
    public double DistanceTravelledLy => _distanceTravelled;

    /// <summary>Оставшаяся дистанция, св. лет.</summary>
    public double DistanceRemainingLy => Math.Max(0.0, _duration.DistanceLy - _distanceTravelled);

    /// <summary>Сила полос скорости [0, 1]: максимум в крейсерском коридоре.</summary>
    public float SpeedFactor { get; private set; }

    /// <summary>Сила туннеля/затемнения [0, 1]; плавно нарастает и гаснет.</summary>
    public float Intensity { get; private set; }

    /// <summary>Вспышка прибытия [0, 1]; ненулевая только в фазе <see cref="HyperjumpPhase.Arriving"/>.</summary>
    public float Flash { get; private set; }

    /// <summary>Идёт ли переход сейчас.</summary>
    public bool IsActive => Phase != HyperjumpPhase.Idle;

    /// <summary>Можно ли пропустить переход (любая активная фаза).</summary>
    public bool IsSkippable => IsActive;

    /// <summary>Прибытие уже объявлено (система/цель могут быть подменены).</summary>
    public bool ArrivalNotified => _arriveNotified;

    /// <summary>Запускает переход (или перезапускает его с нуля).</summary>
    /// <param name="duration">Длительности фаз; санитизируются.</param>
    /// <param name="onArrive">Callback прибытия; вызывается ровно один раз.</param>
    public void Start(HyperjumpDuration duration, Action? onArrive = null)
    {
        _duration = HyperjumpDuration.Sanitize(duration);
        _elapsed = 0.0f;
        _distanceTravelled = 0.0;
        _arriveNotified = false;
        _onArrive = onArrive;
        Phase = HyperjumpPhase.Spooling;
        UpdateValues();
    }

    /// <summary>
    /// Продвигает переход на <paramref name="delta"/> секунд. Отрицательные/NaN/∞ значения
    /// игнорируются (как 0). Callback прибытия вызывается один раз.
    /// </summary>
    /// <param name="delta">Шаг времени, секунды.</param>
    /// <returns><see langword="true"/>, если переход полностью завершён этим вызовом.</returns>
    public bool Advance(float delta)
    {
        if (!IsActive)
        {
            return false;
        }

        float step = float.IsFinite(delta) && delta > 0.0f ? delta : 0.0f;
        float total = _duration.TotalSeconds;
        if (total <= 0.0f)
        {
            Finish();
            return true;
        }

        _elapsed = MathF.Min(total, _elapsed + step);
        UpdateValues();
        if (_elapsed >= total - CompleteEpsilon)
        {
            Finish();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Пропускает переход: мгновенно доводит шкалу до прибытия (callback вызывается один раз)
    /// и сбрасывает фазу в <see cref="HyperjumpPhase.Idle"/>.
    /// </summary>
    /// <returns><see langword="true"/>, если переход был активен и завершён.</returns>
    public bool SkipToArrival()
    {
        if (!IsActive)
        {
            return false;
        }

        _elapsed = _duration.TotalSeconds;
        UpdateValues();
        Finish();
        return true;
    }

    /// <summary>Отменяет переход без вызова callback прибытия и сбрасывает состояние.</summary>
    public void Cancel()
    {
        _elapsed = 0.0f;
        _distanceTravelled = 0.0;
        _arriveNotified = false;
        _onArrive = null;
        Phase = HyperjumpPhase.Idle;
        PhaseProgress = 0.0f;
        Progress = 0.0f;
        SpeedFactor = 0.0f;
        Intensity = 0.0f;
        Flash = 0.0f;
    }

    private void Finish()
    {
        Phase = HyperjumpPhase.Idle;
        PhaseProgress = 1.0f;
        Progress = 1.0f;
        _distanceTravelled = _duration.DistanceLy;
        SpeedFactor = 0.0f;
        Intensity = 0.0f;
        Flash = 0.0f;
        _onArrive = null;
    }

    private void UpdateValues()
    {
        HyperjumpDuration d = _duration;
        float total = d.TotalSeconds;
        _elapsed = Math.Clamp(_elapsed, 0.0f, total);
        Progress = total > 0.0f ? Math.Clamp(_elapsed / total, 0.0f, 1.0f) : 1.0f;

        float spoolEnd = d.SpoolSeconds;
        float accelEnd = spoolEnd + d.AccelSeconds;
        float cruiseEnd = accelEnd + d.CruiseSeconds;
        float decelEnd = cruiseEnd + d.DecelSeconds;

        if (_elapsed < spoolEnd)
        {
            Phase = HyperjumpPhase.Spooling;
            PhaseProgress = spoolEnd > 0.0f ? _elapsed / spoolEnd : 1.0f;
        }
        else if (_elapsed < accelEnd)
        {
            Phase = HyperjumpPhase.Accelerating;
            PhaseProgress = d.AccelSeconds > 0.0f ? (_elapsed - spoolEnd) / d.AccelSeconds : 1.0f;
        }
        else if (_elapsed < cruiseEnd)
        {
            Phase = HyperjumpPhase.Cruising;
            PhaseProgress = d.CruiseSeconds > 0.0f ? (_elapsed - accelEnd) / d.CruiseSeconds : 1.0f;
        }
        else if (_elapsed < decelEnd)
        {
            Phase = HyperjumpPhase.Decelerating;
            PhaseProgress = d.DecelSeconds > 0.0f ? (_elapsed - cruiseEnd) / d.DecelSeconds : 1.0f;
        }
        else
        {
            Phase = HyperjumpPhase.Arriving;
            PhaseProgress = d.FlashSeconds > 0.0f ? (_elapsed - decelEnd) / d.FlashSeconds : 1.0f;
        }

        PhaseProgress = Math.Clamp(PhaseProgress, 0.0f, 1.0f);
        _distanceTravelled = d.DistanceLy * DistanceFraction(Phase, PhaseProgress);
        SpeedFactor = SpeedAt(Phase, PhaseProgress);
        Intensity = IntensityAt(Phase, PhaseProgress);
        Flash = Phase == HyperjumpPhase.Arriving ? 1.0f - Smooth01(PhaseProgress) : 0.0f;

        if (Phase == HyperjumpPhase.Arriving && !_arriveNotified)
        {
            _arriveNotified = true;
            Action? arrive = _onArrive;
            _onArrive = null;
            arrive?.Invoke();
        }
    }

    private static double DistanceFraction(HyperjumpPhase phase, float progress) => phase switch
    {
        HyperjumpPhase.Spooling => 0.0,
        HyperjumpPhase.Accelerating => HyperjumpDuration.AccelDistanceFraction * Smooth01(progress),
        HyperjumpPhase.Cruising => HyperjumpDuration.AccelDistanceFraction
            + ((HyperjumpDuration.DecelDistanceFraction - HyperjumpDuration.AccelDistanceFraction) * progress),
        HyperjumpPhase.Decelerating => HyperjumpDuration.DecelDistanceFraction
            + ((1.0 - HyperjumpDuration.DecelDistanceFraction) * Smooth01(progress)),
        HyperjumpPhase.Arriving => 1.0,
        _ => 0.0,
    };

    private static float SpeedAt(HyperjumpPhase phase, float progress) => phase switch
    {
        HyperjumpPhase.Spooling => 0.18f * progress,
        HyperjumpPhase.Accelerating => 0.18f + (0.82f * Smooth01(progress)),
        HyperjumpPhase.Cruising => 1.0f,
        HyperjumpPhase.Decelerating => 1.0f - Smooth01(progress),
        _ => 0.0f,
    };

    private static float IntensityAt(HyperjumpPhase phase, float progress) => phase switch
    {
        HyperjumpPhase.Spooling => 0.55f * Smooth01(progress),
        HyperjumpPhase.Accelerating => 0.55f + (0.45f * Smooth01(progress)),
        HyperjumpPhase.Cruising => 1.0f,
        HyperjumpPhase.Decelerating => 1.0f - (0.72f * Smooth01(progress)),
        HyperjumpPhase.Arriving => 0.28f * (1.0f - Smooth01(progress)),
        _ => 0.0f,
    };

    /// <summary>Сглаживание smoothstep на отрезке [0, 1] с зажимом входа.</summary>
    /// <param name="value">Входное значение.</param>
    /// <returns>Значение в [0, 1].</returns>
    public static float Smooth01(float value)
    {
        if (!float.IsFinite(value))
        {
            return 0.0f;
        }

        float x = Math.Clamp(value, 0.0f, 1.0f);
        return x * x * (3.0f - (2.0f * x));
    }
}