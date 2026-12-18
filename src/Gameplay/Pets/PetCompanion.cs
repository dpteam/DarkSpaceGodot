using System;
using DarkSpace.Core.Pets;
using Godot;

namespace DarkSpace.Gameplay.Pets;

/// <summary>
/// Тонкое 3D-представление активного питомца: держит модель <see cref="PetVisualRig"/>,
/// сглаживает визуальную позицию и проигрывает процедурную анимацию.
/// </summary>
/// <remarks>
/// Авторитетная позиция/скорость/режим живут в <see cref="PetRuntime"/>; этот узел только
/// читает их и не принимает решений. Поэтому симуляция остаётся детерминированной, а
/// представление можно пересоздать (LOD/стриминг/смена якоря) без потери состояния.
/// </remarks>
public partial class PetCompanion : Node3D
{
    private const float SnapDistance = 4.0f;
    private const float SmoothRate = 11.0f;
    private const float MotionSpeedThreshold = 0.15f;

    private PetVisualRig? _rig;
    private PetRuntime? _runtime;
    private bool _hasPosition;
    private float _yaw;
    private double _specialPulse;
    private string _lastLabelName = string.Empty;
    private string _lastLabelMood = string.Empty;
    private Color _lastLabelColor;

    /// <summary>Привязанный runtime (или <see langword="null"/> до <see cref="Bind"/>).</summary>
    public PetRuntime? Runtime => _runtime;

    /// <summary>Построенная модель (или <see langword="null"/>).</summary>
    public PetVisualRig? Rig => _rig;

    /// <summary>Высота пола в локальных координатах родителя (обновляется владельцем каждый кадр).</summary>
    public float GroundY { get; set; }

    /// <summary>Привязывает runtime и пересобирает модель, если сменился вид или сид экземпляра.</summary>
    /// <param name="runtime">Runtime активного питомца.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="runtime"/> равен <see langword="null"/>.</exception>
    public void Bind(PetRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (ReferenceEquals(_runtime, runtime) && _rig is not null)
        {
            return;
        }

        _runtime = runtime;
        Rebuild();
    }

    /// <summary>Запускает пульс особой способности (короткая декоративная вспышка модели).</summary>
    public void PulseSpecial()
    {
        _specialPulse = 1.0;
    }

    /// <summary>Показывает/скрывает питомца вместе с моделью.</summary>
    /// <param name="visible">Видимость.</param>
    public void SetPetVisible(bool visible)
    {
        Visible = visible;
        if (_rig is not null)
        {
            _rig.Root.Visible = true;
        }
    }

    /// <summary>Сбрасывает сглаживание и ставит модель ровно в позицию runtime (спавн/телепорт).</summary>
    public void SnapToRuntime()
    {
        _hasPosition = false;
    }

    /// <summary>
    /// Синхронизирует модель с runtime: позиция (со сглаживанием), разворот по скорости,
    /// подпись имени/настроения и анимация. Вызывается владельцем раз в кадр.
    /// </summary>
    /// <param name="delta">Шаг кадра, секунды.</param>
    /// <param name="time">Модельное время, секунды.</param>
    /// <param name="moodColor">Цвет подписи настроения.</param>
    public void Sync(double delta, double time, Color moodColor)
    {
        if (_runtime is null || _rig is null)
        {
            return;
        }

        PetState state = _runtime.State;
        var target = new Vector3(
            (float)state.Position.X,
            GroundY + (float)state.Position.Y,
            (float)state.Position.Z);
        float dt = Mathf.Clamp((float)delta, 0.0f, 0.1f);
        if (!_hasPosition || Position.DistanceTo(target) > SnapDistance)
        {
            Position = target;
            _hasPosition = true;
        }
        else
        {
            float blend = 1.0f - Mathf.Exp(-SmoothRate * dt);
            Position = Position.Lerp(target, blend);
        }

        float speed = Mathf.Sqrt((float)((state.Velocity.X * state.Velocity.X) + (state.Velocity.Z * state.Velocity.Z)));
        if (speed > MotionSpeedThreshold)
        {
            float targetYaw = Mathf.Atan2((float)state.Velocity.X, (float)state.Velocity.Z);
            _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1.0f - Mathf.Exp(-10.0f * dt));
        }

        Rotation = new Vector3(0.0f, _yaw, 0.0f);
        double maxSpeed = Math.Max(0.5, _runtime.Definition.Stats.MoveSpeed);
        _rig.Animate(time, speed / maxSpeed, _runtime.IsDowned, _specialPulse);
        _specialPulse = Math.Max(0.0, _specialPulse - (Math.Max(0.0, delta) * 1.6));

        string name = _runtime.Name;
        string mood = _runtime.MoodLabel;
        if (name != _lastLabelName || mood != _lastLabelMood || moodColor != _lastLabelColor)
        {
            _rig.SetLabel(name, mood, moodColor);
            _lastLabelName = name;
            _lastLabelMood = mood;
            _lastLabelColor = moodColor;
        }
    }

    private void Rebuild()
    {
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        _rig = null;
        if (_runtime is null)
        {
            return;
        }

        PetVisualPlan plan = PetVisualPlan.For(_runtime.Definition, _runtime.InstanceSeed);
        _rig = PetVisualFactory.Build(plan);
        AddChild(_rig.Root);
        _hasPosition = false;
        _lastLabelName = string.Empty;
        _lastLabelMood = string.Empty;
    }
}