using System;
using System.Collections.Generic;
using Godot;

namespace DarkSpace.Gameplay.Companion;

/// <summary>
/// Процедурная 3D-модель «Фаната Архитектора» — маленького жёлто-оранжевого «колобка-фаната»
/// в фанатской кепке с пропеллером, с большими глазами, плакатом «АРХИТЕКТОР №1» и
/// оранжевым надувным пальцем. Ходит за игроком, покачивается, подпрыгивает на ходу и
/// смотрит на игрока.
/// </summary>
/// <remarks>
/// <para>
/// Внешних ассетов нет: все меши — примитивы Godot (<see cref="SphereMesh"/>, <see cref="BoxMesh"/>,
/// <see cref="CylinderMesh"/>, <see cref="CapsuleMesh"/>, <see cref="TorusMesh"/>) и <see cref="Label3D"/>.
/// Коллайдеров нет — персонаж «призрачный» и не мешает игроку/мебели. Все случайности выведены
/// из <see cref="Configure"/>; в анимации случайных чисел нет.
/// </para>
/// <para>
/// Использование в хабе/полёте: <c>Configure(seed)</c> → <c>PlaceAt(pos)</c> (тайник) →
/// каждый кадр <c>FollowTick(playerPos, delta)</c> (или <c>SetTarget(Transform3D)</c> + <c>Tick(delta)</c>).
/// Пока цель не задана, <see cref="_Process"/> сам проигрывает idle-покачивание на месте.
/// Видимость переключается унаследованными от <see cref="Node3D"/> методами <c>Show()</c>/<c>Hide()</c>.
/// </para>
/// </remarks>
public partial class FanCompanionView : Node3D
{
    /// <summary>Текст плаката на спине/руке фаната.</summary>
    public const string SignText = "АРХИТЕКТОР №1";

    /// <summary>Сколько фанат держится позади игрока по умолчанию, метры.</summary>
    public const float DefaultFollowDistance = 1.45f;

    /// <summary>Минимальная дистанция следования позади игрока, метры.</summary>
    public const float MinFollowDistance = 1.2f;

    /// <summary>Максимальная дистанция следования позади игрока, метры.</summary>
    public const float MaxFollowDistance = 1.8f;

    /// <summary>Боковое смещение фаната относительно игрока (влево от камеры), метры.</summary>
    public const float FollowSideOffset = 0.35f;

    /// <summary>Если фанат отстал дальше этой дистанции, он телепортируется к игроку, метры.</summary>
    public const float SnapDistance = 8.0f;

    /// <summary>Радиус, с которого фанат «замечает» игрока и смотрит на него (для взаимодействия), метры.</summary>
    public const float NoticeRadius = 3.0f;

    private const float MaxFrameDelta = 0.1f;
    private const float MoveBlendSpeed = 12.0f;
    private const float TurnSpeed = 10.0f;
    private const float WalkSpeedReference = 3.1f;
    private const float MaxFollowSpeed = 5.6f;
    private const float MinFollowSpeed = 1.4f;
    private const float FollowGain = 10.0f;
    private const float ArriveDistance = 0.10f;
    private const float ModelScale = 0.94f;

    private readonly record struct FanPalette(Color Body, Color Shirt, Color Cap, Color Propeller);

    private static readonly FanPalette[] Palettes =
    {
        new(new Color(1.0f, 0.76f, 0.16f), new Color(0.88f, 0.38f, 0.08f), new Color(0.96f, 0.34f, 0.10f), new Color(1.0f, 0.92f, 0.38f)),
        new(new Color(1.0f, 0.68f, 0.14f), new Color(0.72f, 0.26f, 0.10f), new Color(0.98f, 0.86f, 0.32f), new Color(0.25f, 0.85f, 0.95f)),
        new(new Color(1.0f, 0.82f, 0.22f), new Color(0.92f, 0.50f, 0.10f), new Color(0.58f, 0.34f, 0.76f), new Color(1.0f, 0.55f, 0.18f)),
    };

    private bool _built;
    private ulong _visualSeed;
    private int _variant;
    private float _phase;

    private Node3D _model = null!;
    private Node3D _torso = null!;
    private Node3D _eyeRoot = null!;
    private Node3D _armL = null!;
    private Node3D _armR = null!;
    private Node3D _legL = null!;
    private Node3D _legR = null!;
    private Node3D _sign = null!;
    private Node3D _propeller = null!;
    private Node3D _flag = null!;
    private MeshInstance3D _antennaLight = null!;

    private StandardMaterial3D _bodyMaterial = null!;
    private StandardMaterial3D _shirtMaterial = null!;
    private StandardMaterial3D _capMaterial = null!;
    private StandardMaterial3D _propellerMaterial = null!;
    private readonly Dictionary<string, StandardMaterial3D> _materials = new(StringComparer.Ordinal);

    private Vector3 _followPosition;
    private Vector3 _targetPosition;
    private float _targetYaw;
    private float _facingYaw;
    private bool _hasTarget;
    private float _followDistance = DefaultFollowDistance;
    private float _time;
    private float _walkPhase;
    private float _moveBlend;

    /// <summary>Сид, заданный последним <see cref="Configure"/> (влияет на палитру и фазу анимации).</summary>
    public ulong VisualSeed => _visualSeed;

    /// <summary>Построена ли процедурная модель.</summary>
    public bool IsBuilt => _built;

    /// <summary>Идёт ли сейчас следование за целью (<see cref="FollowTick(Vector3, double)"/> / <see cref="SetTarget(Vector3)"/>).</summary>
    public bool IsFollowing => _hasTarget;

    /// <summary>Текущая позиция модели в локальных координатах родителя.</summary>
    public Vector3 FollowPosition => _followPosition;

    /// <summary>Текущий поворот модели вокруг оси Y, радианы.</summary>
    public float FacingYaw => _facingYaw;

    /// <summary>Дистанция следования позади игрока, метры (клампится в 1.2–1.8 при расчёте).</summary>
    public float FollowDistance
    {
        get => _followDistance;
        set => _followDistance = Mathf.Clamp(value, MinFollowDistance, MaxFollowDistance);
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        EnsureBuilt();
        ApplyVariant();
        ApplyPose();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        // Когда цель не задана (фанат стоит в тайнике или ждёт), view сам проигрывает idle-покачивание.
        // При следовании анимацией управляет Tick/FollowTick, который вызывает интегратор.
        if (_hasTarget || !_built)
        {
            return;
        }

        float dt = Mathf.Clamp((float)delta, 0.0f, MaxFrameDelta);
        _time += dt;
        _moveBlend = Mathf.Lerp(_moveBlend, 0.0f, 1.0f - Mathf.Exp(-MoveBlendSpeed * dt));
        ApplyPose();
    }

    /// <summary>
    /// Настраивает внешний вид по сиду (детерминированно): вариант палитры (0–2), фазу анимации,
    /// сбрасывает таймеры и режим следования. Можно вызывать до или после добавления в дерево.
    /// </summary>
    /// <param name="seed">Сид (обычно мировой сид/сид станции).</param>
    public void Configure(ulong seed)
    {
        _visualSeed = seed;
        _variant = (int)(seed % (ulong)Palettes.Length);
        _phase = (((seed >> 8) & 0xFFUL) / 255.0f) * Mathf.Tau;
        _time = 0.0f;
        _walkPhase = 0.0f;
        _moveBlend = 0.0f;
        _hasTarget = false;
        EnsureBuilt();
        ApplyVariant();
        _followPosition = Position;
        _facingYaw = Rotation.Y;
        _targetPosition = _followPosition;
        _targetYaw = _facingYaw;
        ApplyPose();
    }

    /// <summary>
    /// Ставит фаната в точку (локальные координаты станции) и переводит в статичный idle-режим
    /// (следование выключается до следующего <see cref="SetTarget(Vector3)"/> /
    /// <see cref="FollowTick(Vector3, double)"/>). Видимость — унаследованные <c>Show()</c>/<c>Hide()</c>.
    /// </summary>
    /// <param name="position">Позиция на полу станции (метры).</param>
    public void PlaceAt(Vector3 position)
    {
        EnsureBuilt();
        _followPosition = position;
        _targetPosition = position;
        _hasTarget = false;
        _moveBlend = 0.0f;
        _walkPhase = 0.0f;
        Position = _followPosition;
        ApplyPose();
    }

    /// <summary>
    /// Ставит фаната в точку с заданным поворотом и переводит в статичный idle-режим.
    /// </summary>
    /// <param name="position">Позиция на полу станции (метры).</param>
    /// <param name="yawRadians">Поворот вокруг Y (радианы, 0 — взгляд на +Z).</param>
    public void PlaceAt(Vector3 position, float yawRadians)
    {
        PlaceAt(position);
        _facingYaw = yawRadians;
        _targetYaw = yawRadians;
        ApplyPose();
    }

    /// <summary>
    /// Задаёт цель-игрока позицией: направление взгляда цели выводится из смещения между
    /// последовательными вызовами (если игрок стоит на месте, сохраняется прежнее направление).
    /// После вызова нужно каждый кадр вызывать <see cref="Tick"/>.
    /// </summary>
    /// <param name="playerPosition">Позиция игрока в локальных координатах станции.</param>
    public void SetTarget(Vector3 playerPosition)
    {
        EnsureBuilt();
        if (_hasTarget)
        {
            float dx = playerPosition.X - _targetPosition.X;
            float dz = playerPosition.Z - _targetPosition.Z;
            if ((dx * dx) + (dz * dz) > 0.0025f)
            {
                _targetYaw = Mathf.Atan2(dx, dz);
            }
        }
        else
        {
            // Первая цель: фанат встаёт позади игрока, лицом к нему.
            _targetYaw = _facingYaw;
        }

        _targetPosition = playerPosition;
        _hasTarget = true;
    }

    /// <summary>
    /// Задаёт цель-игрока трансформом: позиция берётся из <see cref="Transform3D.Origin"/>,
    /// направление «вперёд» — из <c>-Basis.Z</c> (стандартная камера/контроллер Godot).
    /// Для моделей, смотрящих в +Z, используйте перегрузку с явным yaw.
    /// </summary>
    /// <param name="target">Трансформ игрока.</param>
    public void SetTarget(Transform3D target)
    {
        EnsureBuilt();
        Vector3 forward = -target.Basis.Z;
        float yaw = (forward.X * forward.X) + (forward.Z * forward.Z) > 1e-6f
            ? Mathf.Atan2(forward.X, forward.Z)
            : _facingYaw;
        _targetPosition = target.Origin;
        _targetYaw = yaw;
        _hasTarget = true;
    }

    /// <summary>
    /// Обновляет цель и делает один шаг следования: фанат держится в 1.2–1.8 м позади
    /// игрока, плавно догоняет (до 5.4 м/с), телепортируется при отрыве больше 8 м,
    /// покачивается/подпрыгивает на ходу и смотрит на игрока.
    /// </summary>
    /// <param name="playerPosition">Текущая позиция игрока.</param>
    /// <param name="delta">Шаг времени, секунды (клампится до 0.1 с).</param>
    public void FollowTick(Vector3 playerPosition, double delta)
    {
        SetTarget(playerPosition);
        Tick(delta);
    }

    /// <summary>
    /// Вариант <see cref="FollowTick(Vector3, double)"/> с явным направлением взгляда игрока
    /// (например, <c>hub.CameraYaw + Mathf.Pi</c> в 3D-хабе станции).
    /// </summary>
    /// <param name="playerPosition">Текущая позиция игрока.</param>
    /// <param name="playerFacingYaw">Направление «вперёд» игрока (радианы; 0 — +Z).</param>
    /// <param name="delta">Шаг времени, секунды.</param>
    public void FollowTick(Vector3 playerPosition, float playerFacingYaw, double delta)
    {
        EnsureBuilt();
        _targetPosition = playerPosition;
        _targetYaw = playerFacingYaw;
        _hasTarget = true;
        Tick(delta);
    }

    /// <summary>
    /// Продвигает следование/анимацию на <paramref name="delta"/> секунд. Если цель не задана —
    /// только idle-покачивание. Вызывается из <see cref="FollowTick(Vector3, double)"/>; при ручном управлении
    /// целью (<see cref="SetTarget(Vector3)"/> / <see cref="SetTarget(Transform3D)"/>) вызывайте
    /// <see cref="Tick"/> каждый кадр.
    /// </summary>
    /// <param name="delta">Шаг времени, секунды (отрицательный/NaN трактуется как 0, максимум 0.1 с).</param>
    public void Tick(double delta)
    {
        EnsureBuilt();
        if (double.IsNaN(delta) || delta < 0.0)
        {
            delta = 0.0;
        }

        float dt = Mathf.Clamp((float)delta, 0.0f, MaxFrameDelta);
        if (!_hasTarget)
        {
            _time += dt;
            _moveBlend = Mathf.Lerp(_moveBlend, 0.0f, 1.0f - Mathf.Exp(-MoveBlendSpeed * dt));
            ApplyPose();
            return;
        }

        _time += dt;
        float forwardX = Mathf.Sin(_targetYaw);
        float forwardZ = Mathf.Cos(_targetYaw);
        float rightX = Mathf.Cos(_targetYaw);
        float rightZ = -Mathf.Sin(_targetYaw);
        float back = Mathf.Clamp(_followDistance, MinFollowDistance, MaxFollowDistance);
        Vector3 followPoint = new(
            _targetPosition.X - (forwardX * back) + (rightX * -FollowSideOffset),
            _targetPosition.Y,
            _targetPosition.Z - (forwardZ * back) + (rightZ * -FollowSideOffset));

        Vector3 pos = _followPosition;
        Vector3 to = new(followPoint.X - pos.X, 0.0f, followPoint.Z - pos.Z);
        float dist = to.Length();
        float targetBlend = 0.0f;
        if (dist > SnapDistance)
        {
            // Телепорт при большом отрыве (потеряли из виду/вышли из другой комнаты).
            pos = followPoint;
            _walkPhase += 1.4f;
        }
        else if (dist > ArriveDistance)
        {
            float speed = Mathf.Min(MaxFollowSpeed, Mathf.Max(MinFollowSpeed, dist * FollowGain));
            float step = Mathf.Min(dist, speed * dt);
            Vector3 direction = to / dist;
            pos += direction * step;
            _walkPhase += step * 4.2f;
            targetBlend = Mathf.Clamp(speed / WalkSpeedReference, 0.5f, 1.3f);
        }

        pos.Y = _targetPosition.Y;
        _moveBlend = Mathf.Lerp(_moveBlend, targetBlend, 1.0f - Mathf.Exp(-MoveBlendSpeed * dt));
        _followPosition = pos;

        // Смотрит на игрока (или туда, где он только что был).
        float dx = _targetPosition.X - pos.X;
        float dz = _targetPosition.Z - pos.Z;
        float desiredYaw = (dx * dx) + (dz * dz) > 0.0025f ? Mathf.Atan2(dx, dz) : _targetYaw;
        _facingYaw = Mathf.LerpAngle(_facingYaw, desiredYaw, 1.0f - Mathf.Exp(-TurnSpeed * dt));
        ApplyPose();
    }

    // ---------------------------------------------------------------------------------------------
    // Процедурная модель
    // ---------------------------------------------------------------------------------------------

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        _model = new Node3D { Name = "FanModel", Scale = new Vector3(ModelScale, ModelScale, ModelScale) };
        AddChild(_model);

        _torso = new Node3D { Name = "Torso" };
        _model.AddChild(_torso);

        Color boot = new(0.93f, 0.88f, 0.74f);
        Color trouser = new(0.16f, 0.20f, 0.38f);
        Color glove = new(0.96f, 0.93f, 0.84f);
        Color dark = new(0.10f, 0.07f, 0.08f);
        Color cream = new(1.0f, 0.95f, 0.80f);

        _bodyMaterial = Lit(new Color(1.0f, 0.76f, 0.16f));
        _shirtMaterial = Lit(new Color(0.88f, 0.38f, 0.08f));
        _capMaterial = Lit(new Color(0.96f, 0.34f, 0.10f));
        _propellerMaterial = Unshaded(new Color(1.0f, 0.92f, 0.38f));

        // Тело-колобок, пояс и нагрудный бейдж «№1».
        AddSphere(_torso, "Body", new Vector3(0.0f, 0.62f, 0.0f), 0.36f, _bodyMaterial, 12, 6);
        AddTorus(_torso, "Belt", new Vector3(0.0f, 0.42f, 0.0f), 0.30f, 0.365f, _shirtMaterial, null, 12, 5);
        AddBox(_torso, "ChestPlate", new Vector3(0.0f, 0.47f, 0.33f), new Vector3(0.17f, 0.11f, 0.04f), Unshaded(cream));
        AddLabel(_torso, "ChestNumber", new Vector3(0.0f, 0.47f, 0.355f), "№1", 22, 0.0024f, new Color(0.55f, 0.20f, 0.04f), true);

        // Большие глаза (блинк — масштабом Y всей группы) и улыбка.
        _eyeRoot = new Node3D { Name = "Eyes", Position = new Vector3(0.0f, 0.74f, 0.0f) };
        _torso.AddChild(_eyeRoot);
        Color eyeWhite = new(0.98f, 0.98f, 0.95f);
        Color pupil = new(0.06f, 0.06f, 0.10f);
        AddSphere(_eyeRoot, "EyeL", new Vector3(-0.125f, 0.0f, 0.305f), 0.088f, Unshaded(eyeWhite), 10, 5, new Vector3(1.0f, 1.05f, 0.6f));
        AddSphere(_eyeRoot, "EyeR", new Vector3(0.125f, 0.0f, 0.305f), 0.088f, Unshaded(eyeWhite), 10, 5, new Vector3(1.0f, 1.05f, 0.6f));
        AddSphere(_eyeRoot, "PupilL", new Vector3(-0.12f, 0.005f, 0.36f), 0.044f, Unshaded(pupil), 8, 4, new Vector3(1.0f, 1.0f, 0.55f));
        AddSphere(_eyeRoot, "PupilR", new Vector3(0.12f, 0.005f, 0.36f), 0.044f, Unshaded(pupil), 8, 4, new Vector3(1.0f, 1.0f, 0.55f));
        AddSphere(_eyeRoot, "GlintL", new Vector3(-0.135f, 0.03f, 0.388f), 0.016f, Unshaded(eyeWhite), 6, 3);
        AddSphere(_eyeRoot, "GlintR", new Vector3(0.105f, 0.03f, 0.388f), 0.016f, Unshaded(eyeWhite), 6, 3);

        AddBox(_torso, "Smile", new Vector3(0.0f, 0.585f, 0.345f), new Vector3(0.14f, 0.032f, 0.03f), Unshaded(dark));
        AddBox(_torso, "SmileL", new Vector3(-0.085f, 0.60f, 0.335f), new Vector3(0.07f, 0.028f, 0.03f), Unshaded(dark), new Vector3(0.0f, 0.0f, -28.0f));
        AddBox(_torso, "SmileR", new Vector3(0.085f, 0.60f, 0.335f), new Vector3(0.07f, 0.028f, 0.03f), Unshaded(dark), new Vector3(0.0f, 0.0f, 28.0f));

        // Глупая кепка с пропеллером и антенной-мигалкой.
        AddSphere(_torso, "CapDome", new Vector3(0.0f, 1.00f, 0.0f), 0.24f, _capMaterial, 10, 5, new Vector3(1.0f, 0.5f, 1.0f));
        AddCylinder(_torso, "CapBrim", new Vector3(0.0f, 0.975f, 0.21f), 0.24f, 0.24f, 0.035f, _capMaterial, null, 10);
        AddCylinder(_torso, "PropStem", new Vector3(0.0f, 1.145f, 0.0f), 0.016f, 0.016f, 0.10f, Lit(new Color(0.30f, 0.38f, 0.55f)), null, 5);
        _propeller = new Node3D { Name = "Propeller", Position = new Vector3(0.0f, 1.205f, 0.0f) };
        _torso.AddChild(_propeller);
        AddBox(_propeller, "BladeA", Vector3.Zero, new Vector3(0.34f, 0.024f, 0.055f), _propellerMaterial);
        AddBox(_propeller, "BladeB", Vector3.Zero, new Vector3(0.055f, 0.024f, 0.34f), _propellerMaterial);

        // Антенна с мигающим огоньком (сбоку кепки, чтобы не мешала пропеллеру).
        AddCylinder(_torso, "Antenna", new Vector3(0.19f, 1.04f, -0.06f), 0.013f, 0.013f, 0.20f, Lit(new Color(0.30f, 0.38f, 0.55f)), new Vector3(0.0f, 0.0f, -16.0f), 5);
        _antennaLight = AddSphere(_torso, "AntennaLight", new Vector3(0.235f, 1.145f, -0.06f), 0.042f, Unshaded(new Color(1.0f, 0.30f, 0.28f)), 8, 4);

        // Рюкзак с фанатским флажком.
        AddBox(_torso, "Backpack", new Vector3(0.0f, 0.64f, -0.36f), new Vector3(0.26f, 0.26f, 0.14f), Lit(new Color(0.14f, 0.20f, 0.42f)));
        AddCylinder(_torso, "FlagPole", new Vector3(0.09f, 0.88f, -0.42f), 0.012f, 0.012f, 0.32f, Lit(new Color(0.30f, 0.38f, 0.55f)), null, 5);
        _flag = new Node3D { Name = "Flag", Position = new Vector3(0.09f, 1.0f, -0.42f) };
        _torso.AddChild(_flag);
        AddBox(_flag, "FlagCloth", new Vector3(0.10f, 0.0f, 0.0f), new Vector3(0.20f, 0.11f, 0.022f), Unshaded(new Color(1.0f, 0.84f, 0.22f)));

        // Руки: левая придерживает плакат, правая поднята с надувным пальцем.
        _armL = new Node3D { Name = "ArmL", Position = new Vector3(-0.36f, 0.74f, 0.0f) };
        _torso.AddChild(_armL);
        AddCapsule(_armL, "SleeveL", new Vector3(0.0f, -0.14f, 0.0f), 0.07f, 0.32f, _shirtMaterial);
        AddSphere(_armL, "GloveL", new Vector3(0.0f, -0.31f, 0.0f), 0.075f, Lit(glove), 8, 4);

        _armR = new Node3D { Name = "ArmR", Position = new Vector3(0.36f, 0.74f, 0.0f) };
        _torso.AddChild(_armR);
        AddCapsule(_armR, "SleeveR", new Vector3(0.0f, -0.14f, 0.0f), 0.07f, 0.32f, _shirtMaterial);
        AddSphere(_armR, "GloveR", new Vector3(0.0f, -0.31f, 0.0f), 0.075f, Lit(glove), 8, 4);

        // Оранжевый надувной палец «№1» (foam finger) в поднятой правой руке.
        Color foam = new(1.0f, 0.56f, 0.10f);
        AddSphere(_armR, "FoamPalm", new Vector3(0.0f, -0.40f, 0.0f), 0.098f, Unshaded(foam), 8, 4, new Vector3(1.0f, 0.95f, 0.7f));
        AddCapsule(_armR, "FoamFinger", new Vector3(0.0f, -0.565f, 0.0f), 0.045f, 0.26f, Unshaded(foam), 7);
        AddCapsule(_armR, "FoamThumb", new Vector3(0.085f, -0.43f, 0.01f), 0.036f, 0.14f, Unshaded(foam), 6);
        _armR.GetNode<MeshInstance3D>("FoamThumb").RotationDegrees = new Vector3(0.0f, 0.0f, -52.0f);

        // Ноги и ботинки.
        _legL = new Node3D { Name = "LegL", Position = new Vector3(-0.15f, 0.33f, 0.0f) };
        _torso.AddChild(_legL);
        AddCapsule(_legL, "LegMeshL", new Vector3(0.0f, -0.14f, 0.0f), 0.08f, 0.32f, Lit(trouser));
        AddBox(_legL, "BootL", new Vector3(0.0f, -0.275f, 0.05f), new Vector3(0.18f, 0.10f, 0.27f), Lit(boot));

        _legR = new Node3D { Name = "LegR", Position = new Vector3(0.15f, 0.33f, 0.0f) };
        _torso.AddChild(_legR);
        AddCapsule(_legR, "LegMeshR", new Vector3(0.0f, -0.14f, 0.0f), 0.08f, 0.32f, Lit(trouser));
        AddBox(_legR, "BootR", new Vector3(0.0f, -0.275f, 0.05f), new Vector3(0.18f, 0.10f, 0.27f), Lit(boot));

        // Плакат «АРХИТЕКТОР №1» на палке слева (прикреплён к торсу, чтобы текст читался).
        _sign = new Node3D { Name = "Sign", Position = new Vector3(-0.56f, 1.06f, 0.10f) };
        _torso.AddChild(_sign);
        AddCylinder(_sign, "SignStick", new Vector3(0.04f, -0.14f, -0.01f), 0.022f, 0.022f, 0.68f, Lit(new Color(0.45f, 0.30f, 0.16f)), null, 6);
        AddBox(_sign, "SignBorder", new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.74f, 0.23f, 0.035f), Unshaded(new Color(0.95f, 0.42f, 0.08f)));
        AddBox(_sign, "SignFace", new Vector3(0.0f, 0.24f, 0.022f), new Vector3(0.69f, 0.185f, 0.02f), Unshaded(cream));
        AddLabel(_sign, "SignLabel", new Vector3(0.0f, 0.24f, 0.040f), SignText, 36, 0.0023f, new Color(0.24f, 0.08f, 0.02f), true);

        // Вторая сторона плаката: в виде от третьего лица камера чаще смотрит фанату в спину,
        // поэтому надпись «АРХИТЕКТОР №1» продублирована на обороте (читается, а не зеркалится).
        AddBox(_sign, "SignFaceBack", new Vector3(0.0f, 0.24f, -0.022f), new Vector3(0.69f, 0.185f, 0.02f), Unshaded(cream));
        Label3D backLabel = AddLabel(_sign, "SignLabelBack", new Vector3(0.0f, 0.24f, -0.040f), SignText, 36, 0.0023f, new Color(0.24f, 0.08f, 0.02f), true);
        backLabel.RotationDegrees = new Vector3(0.0f, 180.0f, 0.0f);

        _followPosition = Position;
        _targetPosition = Position;
        _facingYaw = Rotation.Y;
        _targetYaw = _facingYaw;
        ApplyVariant();
        ApplyPose();
    }

    private void ApplyVariant()
    {
        if (!_built)
        {
            return;
        }

        FanPalette palette = Palettes[Mathf.Clamp(_variant, 0, Palettes.Length - 1)];
        _bodyMaterial.AlbedoColor = palette.Body;
        _shirtMaterial.AlbedoColor = palette.Shirt;
        _capMaterial.AlbedoColor = palette.Cap;
        _propellerMaterial.AlbedoColor = palette.Propeller;
    }

    private void ApplyPose()
    {
        if (!_built)
        {
            return;
        }

        Position = _followPosition;
        Rotation = new Vector3(0.0f, _facingYaw, 0.0f);
        float t = _time + _phase;

        if (_moveBlend > 0.04f)
        {
            float m = Mathf.Clamp(_moveBlend, 0.0f, 1.3f);
            float s = Mathf.Sin(_walkPhase);
            float c = Mathf.Cos(_walkPhase);
            _legL.Rotation = new Vector3(s * 0.72f * m, 0.0f, 0.0f);
            _legR.Rotation = new Vector3(-s * 0.72f * m, 0.0f, 0.0f);
            _armL.Rotation = new Vector3(0.25f - (s * 0.22f * m), 0.0f, -0.42f);
            _armR.Rotation = new Vector3(-2.35f - (s * 0.20f * m), 0.0f, 0.40f + (c * 0.12f * m));
            _torso.Position = new Vector3(0.0f, (0.05f * Mathf.Abs(c) * m) + (0.08f * Mathf.Abs(s) * m), 0.0f);
            _torso.Rotation = new Vector3(0.12f * m, 0.0f, s * 0.07f * m);
        }
        else
        {
            float bob = 0.035f * Mathf.Sin(t * 3.1f);
            float hop = 0.035f * Mathf.Pow(Mathf.Max(0.0f, Mathf.Sin(t * 2.3f)), 6.0f);
            float sway = Mathf.Sin(t * 2.6f);
            _legL.Rotation = new Vector3(0.0f, 0.0f, 0.0f);
            _legR.Rotation = new Vector3(0.0f, 0.0f, 0.0f);
            _armL.Rotation = new Vector3(0.25f + (sway * 0.04f), 0.0f, -0.42f);
            _armR.Rotation = new Vector3(-2.35f + (Mathf.Sin(t * 5.2f) * 0.22f), 0.0f, 0.40f + (Mathf.Cos(t * 5.2f) * 0.14f));
            _torso.Position = new Vector3(0.0f, bob + hop, 0.0f);
            _torso.Rotation = new Vector3(0.02f * sway, 0.05f * Mathf.Sin(t * 1.4f), 0.025f * sway);
        }

        // Плакат, пропеллер, флажок, антенна и blinking-глаза — детерминированно от времени.
        _sign.Rotation = new Vector3(Mathf.Sin(t * 2.1f) * 0.045f, Mathf.Sin(t * 1.3f) * 0.10f, Mathf.Sin(t * 2.7f) * 0.06f);
        float propSpeed = 5.0f + (_moveBlend * 9.0f);
        _propeller.Rotation = new Vector3(0.0f, t * propSpeed, 0.0f);
        _flag.Rotation = new Vector3(0.0f, Mathf.Sin(t * 3.4f) * 0.35f, Mathf.Sin(t * 2.8f) * 0.08f);
        bool lightOn = Mathf.Sin(t * 6.5f) > -0.25f;
        _antennaLight.Scale = lightOn ? Vector3.One : new Vector3(1.0f, 0.35f, 1.0f);

        float blink = Mathf.Pow(Mathf.Max(0.0f, Mathf.Sin(t * 1.9f)), 26.0f);
        _eyeRoot.Scale = new Vector3(1.0f, 1.0f - (0.82f * blink), 1.0f);
    }

    // ---------------------------------------------------------------------------------------------
    // Материалы и примитивы (паттерн StationHubView.World, локальные копии без внешних зависимостей)
    // ---------------------------------------------------------------------------------------------

    private StandardMaterial3D Lit(Color color, float emission = 0.0f)
    {
        string key = $"L|{color.ToHtml(false)}|{emission:F2}";
        if (_materials.TryGetValue(key, out StandardMaterial3D? cached))
        {
            return cached;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 1.0f,
            Metallic = 0.0f,
            MetallicSpecular = 0.05f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
        if (emission > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = emission;
        }

        _materials[key] = material;
        return material;
    }

    private StandardMaterial3D Unshaded(Color color)
    {
        string key = $"U|{color.ToHtml(true)}";
        if (_materials.TryGetValue(key, out StandardMaterial3D? cached))
        {
            return cached;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _materials[key] = material;
        return material;
    }

    private static MeshInstance3D AddMesh(Node3D parent, string name, Mesh mesh, Material material, Vector3 position, Vector3? rotationDegrees = null)
    {
        var instance = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
        };
        if (rotationDegrees.HasValue)
        {
            instance.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(instance);
        return instance;
    }

    private static MeshInstance3D AddBox(Node3D parent, string name, Vector3 position, Vector3 size, Material material, Vector3? rotationDegrees = null)
        => AddMesh(parent, name, new BoxMesh { Size = size }, material, position, rotationDegrees);

    private static MeshInstance3D AddSphere(Node3D parent, string name, Vector3 position, float radius, Material material, int segments = 10, int rings = 5, Vector3? scale = null)
    {
        MeshInstance3D instance = AddMesh(
            parent,
            name,
            new SphereMesh { Radius = radius, Height = radius * 2.0f, RadialSegments = segments, Rings = rings },
            material,
            position);
        if (scale.HasValue)
        {
            instance.Scale = scale.Value;
        }

        return instance;
    }

    private static MeshInstance3D AddCylinder(Node3D parent, string name, Vector3 position, float topRadius, float bottomRadius, float height, Material material, Vector3? rotationDegrees = null, int segments = 10)
        => AddMesh(
            parent,
            name,
            new CylinderMesh { TopRadius = topRadius, BottomRadius = bottomRadius, Height = height, RadialSegments = segments, Rings = 1 },
            material,
            position,
            rotationDegrees);

    private static MeshInstance3D AddCapsule(Node3D parent, string name, Vector3 position, float radius, float height, Material material, int segments = 8)
        => AddMesh(parent, name, new CapsuleMesh { Radius = radius, Height = height, RadialSegments = segments, Rings = 4 }, material, position);

    private static MeshInstance3D AddTorus(Node3D parent, string name, Vector3 position, float inner, float outer, Material material, Vector3? rotationDegrees = null, int rings = 14, int ringSegments = 6)
        => AddMesh(parent, name, new TorusMesh { InnerRadius = inner, OuterRadius = outer, Rings = rings, RingSegments = ringSegments }, material, position, rotationDegrees);

    private static Label3D AddLabel(Node3D parent, string name, Vector3 position, string text, int fontSize, float pixelSize, Color color, bool doubleSided)
    {
        var label = new Label3D
        {
            Name = name,
            Text = text,
            FontSize = fontSize,
            PixelSize = pixelSize,
            Modulate = color,
            OutlineSize = 0,
            Shaded = false,
            DoubleSided = doubleSided,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Position = position,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        parent.AddChild(label);
        return label;
    }
}
