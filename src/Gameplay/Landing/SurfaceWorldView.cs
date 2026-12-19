using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay.Ship;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Landing;

/// <summary>
/// Процедурная 3D-сцена посадочной площадки на поверхности планеты: низкополигональный рельеф
/// по <see cref="SurfaceLayout"/>, небо/горизонт по типу планеты, жидкость/лава, корабль
/// «Утренняя Звезда», посадочная площадка, интерактивные точки (маяк, ящик, кристаллы, валуны)
/// и модель колобка для прогулки. Внешних ассетов и текстур нет.
/// </summary>
/// <remarks>
/// Живёт внутри <c>SystemFlightView</c> и переключается вместе с посадочным HUD: в кокпите
/// на поверхности камера стоит у фонаря корабля, в прогулке — третье лицо за колобком.
/// Координаты локальные, метры; площадка и корабль в начале координат (нос — в −Z).
/// </remarks>
public partial class SurfaceWorldView : Node3D
{
    private const float ShipGroundOffset = 0.44f;
    private const float PlayerPivotHeight = 1.30f;
    private const float PlayerCrouchPivotDrop = 0.16f;
    private const float PlayerCameraDistance = 3.3f;
    private const float PlayerCameraMinDistance = 0.85f;
    private const float PlayerCameraShoulder = 0.34f;
    private const float PlayerWalkBlendSpeed = 3.4f;
    private const float FirstPersonForwardOffset = 0.10f;
    private const float ThirdPersonFov = 68.0f;
    private const float FirstPersonFov = 76.0f;
    private const float ThirdPersonNear = 0.10f;
    private const float FirstPersonNear = 0.04f;
    private const int StepPuffPoolSize = 8;
    private const float StepPuffSeconds = 0.55f;
    private const float TerrainNormalEpsilon = 1.2f;
    private const double ShipVisibleCameraThreshold = 0.02;
    private const float HighAltitudeFogDensity = 0.0004f;
    private const float LavaLightEnergy = 3.0f;
    private const float LavaLightRange = 20.0f;

    // Атмосфера: низкополигональные облака над площадкой и простые линии осадков (без частиц/текстур).
    // Высоты сцены берутся из данных атмосферы (CloudVisualBaseMeters), число объектов уменьшается на LowSpec.
    private const float PrecipitationTopMeters = 70.0f;
    private const float PrecipitationSpanMeters = 90.0f;

    /// <summary>Базовый сдвиг камеры от порыва в кокпите, метры (при максимальном порыве).</summary>
    private const float StormCameraShakeBaseMeters = 0.02f;

    /// <summary>Прибавка сдвига камеры на метр высоты захода (болтанка на снижении заметнее).</summary>
    private const float StormCameraShakePerAltitude = 0.00025f;

    /// <summary>Потолок сдвига камеры от грозы, метры.</summary>
    private const float StormCameraMaxShakeMeters = 0.35f;

    /// <summary>Крен камеры от бокового порыва, радианы (при максимальном порыве).</summary>
    private const float StormCameraRollRadians = 0.018f;

    /// <summary>Условное экранирование корпуса корабля для расчёта опасностей, [0, 1].</summary>
    private const double StormCockpitHullShielding = 0.35;

    /// <summary>Условная воздушная скорость автопилота на снижении, м/с.</summary>
    private const double StormDescentAirspeedMps = 120.0;

    // Дальний план участка: тот же рельеф SurfaceLayout.HeightAt, но с шагом сетки, растянутым
    // от подробной зоны вокруг площадки (±HalfExtentMeters) до горизонта захода/взлёта.
    private const float TerrainOuterExtentMeters = 1600.0f;
    private const float SurfaceFarPlane = 2500.0f;
    private const float DescentFarPlane = 3000.0f;

    private sealed class PlayerRig
    {
        public Node3D Root = null!;
        public Node3D Torso = null!;
        public Node3D ArmL = null!;
        public Node3D ArmR = null!;
        public Node3D LegL = null!;
        public Node3D LegR = null!;
        public MeshInstance3D AntennaLight = null!;
    }

    private sealed class PoiNode
    {
        public SurfacePointOfInterest Point;
        public Node3D Root = null!;
        public Label3D? Label;
    }

    private sealed class FeatureNode
    {
        public SurfaceFeature Feature = null!;
        public Node3D Root = null!;
        public Label3D? Label;
        public MeshInstance3D? Marker;
    }

    private sealed class StepPuff
    {
        public MeshInstance3D Node = null!;
        public Vector3 Origin;
        public Vector3 Drift;
        public float Scale;
        public float Life;
    }

    private sealed class CloudBlob
    {
        public Node3D Node = null!;
        public Vector3 Origin;
        public float Phase;
        public float Drift;
    }

    private sealed class PrecipitationDrop
    {
        public Vector3 Base;
        public float OffsetSeconds;
        public float Speed;
        public float CycleMeters;
        public float SwayMeters;
        public Vector3 Scale;
        public float TiltRadians;
    }

    private Node3D? _builtRoot;
    private SurfaceLayout? _layout;
    private SurfaceAnchor? _anchor;
    private Godot.Environment? _environment;
    private ShaderMaterial? _skyMaterial;
    private DirectionalLight3D? _surfaceSun;
    private RenderPlanetLighting _lastCosmicLighting;
    private ShaderMaterial? _terrainMaterial;
    private Node3D? _shipNode;
    private readonly List<MeshInstance3D> _blinkLights = new();
    private readonly List<(MeshInstance3D Node, float Phase)> _pulseLights = new();
    private readonly List<(OmniLight3D Light, float Phase, float Energy)> _lavaLights = new();
    private readonly List<(MeshInstance3D Node, float Phase, float Cycle, float Height, float Drift, Vector3 Base)> _embers = new();
    private readonly Dictionary<string, PoiNode> _poiNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FeatureNode> _featureNodes = new(StringComparer.Ordinal);
    private readonly List<(MeshInstance3D Node, float Phase)> _featureMarkers = new();
    private Node3D? _playerRoot;
    private PlayerRig? _playerRig;
    private int _playerLookRevision = -1;
    private float _walkPhase;
    private float _moveBlend;
    private float _animTime;
    private bool _lowSpec;
    private bool _hasLook;
    private SurfaceLook _look;
    private SurfaceQualityPlan _quality = SurfaceQualityPlan.Default;
    private ulong _qualityFrame;
    private double _surfaceCamera01;
    private float _spaceBlend;
    private Vector3 _sunDirection = new(0.45f, 0.55f, -0.65f);
    private Color _crystalColor = new(0.45f, 0.92f, 1.0f);
    private float _cameraDistance = PlayerCameraDistance;
    private bool _playerVisibleRequested;
    private float _crouchBlend;
    private SurfaceFootstepAudio? _footstepAudio;
    private readonly List<StepPuff> _puffs = new();
    private readonly Dictionary<SurfaceGroundKind, StandardMaterial3D> _puffMaterials = new();
    private readonly List<CloudBlob> _clouds = new();
    private readonly List<PrecipitationDrop> _drops = new();
    private Node3D? _cloudRoot;
    private Node3D? _overcastPlane;
    private MultiMeshInstance3D? _precipitationNode;
    private MultiMesh? _precipitationMesh;
    private ulong _atmosphereSeed;
    private bool _precipitationReachesSurface;
    private int _puffIndex;
    private StormSkyDeck? _stormDeck;
    private StormHazardTracker? _stormHazards;
    private StormProfile _stormProfile;
    private double _stormSimTime;

    /// <inheritdoc />
    public override void _Ready()
    {
        // Звук шагов создаётся один раз на всю жизнь сцены участка (в headless — self-disabled).
        _footstepAudio = new SurfaceFootstepAudio { Name = "SurfaceFootstepAudio" };
        AddChild(_footstepAudio);
    }

    /// <summary>Построенный детерминированный участок поверхности (или <see langword="null"/>).</summary>
    public SurfaceLayout? Layout => _layout;

    /// <summary>
    /// Мировой якорь участка (локальные метры ↔ AU на орбите планеты). Сцена пока строится
    /// в локальных координатах вокруг начала координат; якорь хранится для будущего бесшовного
    /// встраивания в единый 3D-мир (позиционирование по мировым координатам без переписывания логики).
    /// </summary>
    public SurfaceAnchor? Anchor => _anchor;

    /// <summary>Окружение (небо/свет/туман) для поверхности; подменяется в общем WorldEnvironment полёта.</summary>
    public Godot.Environment? Environment => _environment;

    /// <summary>Профиль грозы текущего участка (или <see cref="StormProfile.None"/>): данные для HUD/QA.</summary>
    public StormProfile StormProfile => _stormProfile;

    /// <summary>Состояние грозы для HUD (профиль, вспышка, последний удар); вне грозы — пустое.</summary>
    public StormHudState StormState
        => _stormDeck is not null && IsInstanceValid(_stormDeck)
            ? _stormDeck.State
            : new StormHudState(_stormProfile, 0.0f, null, 0.0);

    /// <summary>Узел грозы участка (облака/молнии/гром) или <see langword="null"/> вне грозы — для QA/логов.</summary>
    public StormSkyDeck? StormDeck => _stormDeck;

    /// <summary>Сид расписания разрядов участка (0 — грозы нет): совпадает с облачным слоем.</summary>
    public ulong StormSeed => _stormHazards?.Seed ?? 0UL;

    /// <summary>
    /// Текущее воздействие грозы для контекста (высота/скорость/курс/укрытие/защита):
    /// видимость, болтанка, ослепление, урон, риск посадки и предупреждение. Вне грозы — пусто.
    /// </summary>
    /// <param name="context">Контекст корабля или пешехода.</param>
    public StormHazardSample SampleStormHazard(in StormHazardContext context)
        => _stormHazards?.Sample(context)
            ?? StormHazardModel.Sample(_stormProfile, 0UL, _stormSimTime, context, null, double.PositiveInfinity, _lowSpec);

    /// <summary>Цвет акцента биома (для HUD/подсветки).</summary>
    public Color AccentColor => _crystalColor;

    /// <summary>
    /// (Пере)строит процедурную сцену поверхности под участок и планету. Старые узлы снимаются
    /// и освобождаются; материалы и меши создаются заново (без кэша текстур).
    /// </summary>
    /// <param name="layout">Детерминированный участок поверхности.</param>
    /// <param name="planet">Данные планеты (тип, сид, температура).</param>
    /// <param name="lowSpec">Щадящий режим рендера (меньше сегментов и шума).</param>
    /// <param name="anchor">Мировой якорь участка (может быть <see langword="null"/> для локального стенда).</param>
    /// <param name="visual">
    /// Единый паспорт визуала посадки (палитра/сиды/сторона дня) из <see cref="LandingVisualIdentity"/>;
    /// если не задан, строится из планеты, участка и якоря тем же детерминированным способом.
    /// </param>
    /// <param name="quality">
    /// План качества поверхности из пресетов мира (<see cref="SurfaceQualityPlan"/>). Если не задан,
    /// берётся авто-пресет устройства — High School на ПК и Илья Anbernic на LowSpec (прежние константы).
    /// </param>
    public void Build(
        SurfaceLayout layout,
        PlanetData planet,
        bool lowSpec,
        SurfaceAnchor? anchor = null,
        LandingVisualIdentity? visual = null,
        SurfaceQualityPlan? quality = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(planet);
        _layout = layout;
        _anchor = anchor;
        _lowSpec = lowSpec;
        _quality = quality ?? SurfaceQualityPlan.From((DarkSpace.Core.UI.WorldQualitySettings?)null, lowSpec);
        LandingVisualIdentity identity = visual ?? LandingVisualIdentity.Create(
            planet.Type,
            planet.Seed,
            layout.SiteSeed,
            layout.SiteKind,
            Vector3D.Zero,
            anchor,
            anchor?.BodyIndex ?? -1);

        if (_builtRoot != null && IsInstanceValid(_builtRoot))
        {
            RemoveChild(_builtRoot);
            _builtRoot.QueueFree();
        }

        _blinkLights.Clear();
        _pulseLights.Clear();
        _lavaLights.Clear();
        _embers.Clear();
        _poiNodes.Clear();
        _featureNodes.Clear();
        _featureMarkers.Clear();
        _skyMaterial = null;
        _terrainMaterial = null;
        _shipNode = null;
        _playerRoot = null;
        _playerRig = null;
        _puffs.Clear();
        _puffMaterials.Clear();
        _puffIndex = 0;
        _crouchBlend = 0.0f;
        _walkPhase = 0f;
        _moveBlend = 0f;
        _surfaceCamera01 = 0.0;
        ResetAtmosphereVisuals();

        _builtRoot = new Node3D { Name = "SurfaceScenery" };
        AddChild(_builtRoot);

        SurfaceLook look = LookFor(identity);
        _look = look;
        _hasLook = true;
        _crystalColor = look.Accent;
        _sunDirection = new Vector3(
            (float)identity.Sun.LocalDirection.X,
            (float)identity.Sun.LocalDirection.Y,
            (float)identity.Sun.LocalDirection.Z);
        _lastCosmicLighting = default;
        _atmosphereSeed = identity.VisualSeed;
        _stormProfile = StormModel.Derive(identity.Atmosphere, identity.VisualSeed);
        _environment = BuildEnvironment(identity, look);

        BuildSun(look);
        BuildTerrain(layout, identity, look);
        BuildLiquid(layout, look, identity.VisualSeed);
        BuildCloudDeck(identity, look);
        BuildPrecipitation(look);
        BuildStormDeck(identity, look);
        BuildPad(look);
        BuildShip(layout);
        BuildPoints(layout, look);
        BuildFeatures(layout, look);
        BuildPlayerRig();
        BuildStepPuffs(look);
        ApplyTransition(LandingTransitionPolicy.Evaluate(LandingPhase.Landed, 1.0));
        PlayerProfileStore.Changed -= OnPlayerProfileChanged;
        PlayerProfileStore.Changed += OnPlayerProfileChanged;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        PlayerProfileStore.Changed -= OnPlayerProfileChanged;
        base._ExitTree();
    }

    /// <summary>Убирает построенную сцену и освобождает узлы (вызывается при пересоздании/выходе).</summary>
    public void Clear()
    {
        if (_builtRoot != null && IsInstanceValid(_builtRoot))
        {
            RemoveChild(_builtRoot);
            _builtRoot.QueueFree();
        }

        _builtRoot = null;
        _layout = null;
        _anchor = null;
        _environment = null;
        _skyMaterial = null;
        _surfaceSun = null;
        _terrainMaterial = null;
        _shipNode = null;
        _hasLook = false;
        _lastCosmicLighting = default;
        _surfaceCamera01 = 0.0;
        _blinkLights.Clear();
        _pulseLights.Clear();
        _lavaLights.Clear();
        _embers.Clear();
        _poiNodes.Clear();
        _featureNodes.Clear();
        _featureMarkers.Clear();
        _playerRoot = null;
        _playerRig = null;
        _puffs.Clear();
        _puffMaterials.Clear();
        _crouchBlend = 0.0f;
        ResetAtmosphereVisuals();
    }

    /// <summary>Сбрасывает ссылки на облака/осадки/грозу при пересоздании или очистке сцены.</summary>
    private void ResetAtmosphereVisuals()
    {
        _stormDeck?.Clear();
        _stormDeck = null;
        _stormHazards = null;
        _stormProfile = StormProfile.None;
        _cloudRoot = null;
        _overcastPlane = null;
        _precipitationNode = null;
        _precipitationMesh = null;
        _precipitationReachesSurface = false;
        _clouds.Clear();
        _drops.Clear();
    }

    /// <summary>
    /// Применяет кадр перехода посадки/взлёта: высоту посадочной камеры, видимость корабля,
    /// атмосферную дымку 3D-сцены и долю «космоса» в небе. Вызывается каждый кадр, пока сцена
    /// поверхности на экране.
    /// </summary>
    /// <param name="frame">Чистый кадр <see cref="LandingTransitionPolicy"/>.</param>
    public void ApplyTransition(LandingTransitionFrame frame)
    {
        double camera01 = double.IsFinite(frame.SurfaceCamera01) ? Math.Clamp(frame.SurfaceCamera01, 0.0, 1.0) : 0.0;
        _surfaceCamera01 = camera01;
        float c = (float)camera01;
        float eased = c * c * (3.0f - (2.0f * c));
        _spaceBlend = (float)(double.IsFinite(frame.SkySpaceBlend01) ? Math.Clamp(frame.SkySpaceBlend01, 0.0, 1.0) : 0.0);

        // Корабль в кадре только когда камера уже в кокпите: на заходе и взлёте мы сами летим.
        if (_shipNode is not null && IsInstanceValid(_shipNode))
        {
            _shipNode.Visible = camera01 <= ShipVisibleCameraThreshold;
        }

        if (!_hasLook)
        {
            return;
        }

        if (_terrainMaterial is not null)
        {
            // Вверху захода дымка разрежена (видимость ~1.5 км, дальний план растворяется в дымке
            // цвета горизонта, а не в плотной пелене); у площадки возвращается палитровая плотность.
            Color fogColor = _look.Fog.Lerp(_look.SkyHorizon, eased * 0.5f);
            float baseDensity = _lowSpec ? _look.FogDensity * 1.3f : _look.FogDensity;
            float density = Mathf.Lerp(baseDensity, HighAltitudeFogDensity, eased);
            _terrainMaterial.SetShaderParameter("fog_color", fogColor);
            _terrainMaterial.SetShaderParameter("fog_density", density);
        }

        if (_skyMaterial is not null)
        {
            // Нижняя полусфера неба (земля/дымка) сливается с цветом дымки на высоте захода.
            _skyMaterial.SetShaderParameter("ground_color", _look.GroundColor.Lerp(_look.SkyHorizon, eased));
            // Небо переходит из космоса в атмосферу непрерывно: на стыке слоёв посадки небо ещё
            // «космическое», поэтому подмена 3D-мира не выглядит другой картинкой/другим светом.
            _skyMaterial.SetShaderParameter("space_blend", _spaceBlend);
        }
    }

    /// <summary>Показывает/прячет модель колобка (в кокпите скрыта, в прогулке видна).</summary>
    /// <param name="visible">Видимость.</param>
    public void SetPlayerVisible(bool visible)
    {
        _playerVisibleRequested = visible;
        if (_playerRoot != null && IsInstanceValid(_playerRoot))
        {
            _playerRoot.Visible = visible;
        }
    }

    /// <summary>Проигрывает процедурный шаг по грунту и рисует пыль/брызги/искры у ноги.</summary>
    /// <param name="x">Координата X колобка, метры.</param>
    /// <param name="y">Высота колобка, метры.</param>
    /// <param name="z">Координата Z колобка, метры.</param>
    /// <param name="facingYaw">Разворот модели, радианы (направление разлёта пыли).</param>
    /// <param name="step">Событие шага из <see cref="SurfaceFootstepTracker"/>.</param>
    public void PlayStep(double x, double y, double z, double facingYaw, in SurfaceStepEvent step)
    {
        _footstepAudio?.PlayStep(step);
        if (step.IsLanding)
        {
            return;
        }

        SpawnStepPuff(x, y, z, facingYaw, step.Ground, step.Variant, step.Sprinting);
    }

    /// <summary>Проигрывает тяжёлый вдох скафандра.</summary>
    /// <param name="intensity">Тяжесть дыхания 0..1.</param>
    public void PlayBreath(float intensity)
    {
        _footstepAudio?.PlayBreath(intensity);
    }

    /// <summary>Глушит шаги/дыхание (пауза, выход из прогулки, сводка).</summary>
    public void StopSurfaceAudio()
    {
        _footstepAudio?.StopAll();
    }

    /// <summary>Обновляет позицию и процедурную анимацию колобка.</summary>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="y">Высота, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <param name="facingYaw">Разворот модели, радианы.</param>
    /// <param name="horizontalSpeed">Горизонтальная скорость, м/с.</param>
    /// <param name="grounded">Стоит ли на поверхности.</param>
    /// <param name="verticalVelocity">Вертикальная скорость, м/с.</param>
    /// <param name="deltaSeconds">Шаг кадра, секунды.</param>
    /// <param name="crouch01">Доля приседа 0..1 (красться): поза ниже, шаги короче.</param>
    public void UpdatePlayer(
        double x,
        double y,
        double z,
        double facingYaw,
        double horizontalSpeed,
        bool grounded,
        double verticalVelocity,
        double deltaSeconds,
        double crouch01 = 0.0)
    {
        if (_playerRoot == null || _playerRig == null || !IsInstanceValid(_playerRoot))
        {
            return;
        }

        _playerRoot.Position = new Vector3((float)x, (float)y, (float)z);
        _playerRoot.Rotation = new Vector3(0.0f, (float)facingYaw, 0.0f);
        float dt = Mathf.Clamp((float)deltaSeconds, 0.0f, 0.05f);
        float targetBlend = Mathf.Clamp((float)horizontalSpeed / PlayerWalkBlendSpeed, 0.0f, 1.35f);
        _moveBlend = Mathf.Lerp(_moveBlend, targetBlend, 1.0f - Mathf.Exp(-14.0f * dt));
        _walkPhase += (float)horizontalSpeed * dt * 3.4f;
        float crouch = float.IsFinite((float)crouch01) ? Mathf.Clamp((float)crouch01, 0.0f, 1.0f) : 0.0f;
        _crouchBlend = Mathf.Lerp(_crouchBlend, crouch, 1.0f - Mathf.Exp(-16.0f * dt));
        PosePlayer(grounded, (float)verticalVelocity);
    }

    /// <summary>Анимирует огни корабля, маяка и кристаллов от модельного времени.</summary>
    /// <param name="simTime">Модельное время, секунды.</param>
    /// <param name="deltaSeconds">Шаг кадра, секунды.</param>
    public void Advance(double simTime, double deltaSeconds)
    {
        _stormSimTime = double.IsFinite(simTime) ? Math.Max(simTime, 0.0) : _stormSimTime;
        _stormHazards?.Advance(_stormSimTime);
        _animTime += (float)Math.Max(0.0, deltaSeconds);
        for (int i = 0; i < _blinkLights.Count; i++)
        {
            MeshInstance3D light = _blinkLights[i];
            if (!IsInstanceValid(light))
            {
                continue;
            }

            float pulse = Math.Sin((simTime * 2.6) + (i * 1.7)) > -0.1 ? 1.0f : 0.35f;
            light.Scale = Vector3.One * pulse;
        }

        for (int i = 0; i < _pulseLights.Count; i++)
        {
            (MeshInstance3D node, float phase) = _pulseLights[i];
            if (!IsInstanceValid(node))
            {
                continue;
            }

            float pulse = 0.72f + (0.28f * Mathf.Sin((_animTime * 3.2f) + phase));
            node.Scale = Vector3.One * pulse;
        }

        // Маркеры руин/поселений: мягкая пульсация, чтобы объект было видно на фоне рельефа.
        for (int i = 0; i < _featureMarkers.Count; i++)
        {
            (MeshInstance3D marker, float phase) = _featureMarkers[i];
            if (!IsInstanceValid(marker))
            {
                continue;
            }

            float pulse = 0.78f + (0.22f * Mathf.Sin((_animTime * 2.1f) + phase));
            marker.Scale = Vector3.One * pulse;
        }

        // Лава: неровное мерцание локального света и поднимающиеся искры/угольки (детерминированно от времени).
        for (int i = 0; i < _lavaLights.Count; i++)
        {
            (OmniLight3D light, float phase, float energy) = _lavaLights[i];
            if (!IsInstanceValid(light))
            {
                continue;
            }

            float flicker = 0.80f
                + (0.14f * Mathf.Sin((_animTime * 5.7f) + phase))
                + (0.06f * Mathf.Sin((_animTime * 13.1f) + (phase * 2.3f)));
            // Ночью эмиссия лавы читается сильнее, днём рассеянный свет её «перебивает»
            // (единая модель: фактор дня приходит из RenderPlanetLighting, см. cosmic-lighting).
            float nightScale = (float)RenderLightPlan.EmissiveNightScale(_lastCosmicLighting.DayFactor01);
            light.LightEnergy = energy * flicker * nightScale;
        }

        for (int i = 0; i < _embers.Count; i++)
        {
            (MeshInstance3D ember, float phase, float cycle, float height, float drift, Vector3 origin) = _embers[i];
            if (!IsInstanceValid(ember))
            {
                continue;
            }

            float t = Mathf.PosMod((_animTime / cycle) + phase, 1.0f);
            float sway = Mathf.Sin((t * 6.2831f) + (phase * 9.0f));
            float lift = (t * t) + (0.35f * t);
            ember.Position = origin + new Vector3(sway * drift * t, height * lift, Mathf.Cos((t * 5.1f) + (phase * 5.0f)) * drift * 0.6f * t);
            float size = Mathf.Clamp(Mathf.Sin(t * Mathf.Pi) * 1.25f, 0.0f, 1.0f);
            ember.Scale = Vector3.One * Mathf.Max(0.05f, size);
            ember.Visible = size > 0.06f;
        }

        _qualityFrame++;
        // Энергосбережение: облака и осадки — чистая визуальная анимация, их можно обновлять
        // через кадр без влияния на симуляцию, физику и детерминизм снимков.
        bool throttleBackground = _quality.PowerSaving && (_qualityFrame & 1UL) == 0UL;
        if (!throttleBackground)
        {
            AdvanceClouds();
            AdvancePrecipitation();
        }

        _stormDeck?.Advance(simTime, deltaSeconds);
        AdvanceStepPuffs((float)Math.Max(0.0, deltaSeconds));
    }

    /// <summary>Двигает и гасит пыль/брызги/искры от шагов (короткая процедурная анимация).</summary>
    /// <param name="dt">Шаг кадра, секунды.</param>
    private void AdvanceStepPuffs(float dt)
    {
        for (int i = 0; i < _puffs.Count; i++)
        {
            StepPuff puff = _puffs[i];
            if (!IsInstanceValid(puff.Node))
            {
                continue;
            }

            if (puff.Life <= 0.0f)
            {
                puff.Node.Visible = false;
                continue;
            }

            puff.Life = Mathf.Max(0.0f, puff.Life - dt);
            float t = 1.0f - (puff.Life / StepPuffSeconds);
            puff.Node.Position = puff.Origin + (puff.Drift * t) + (Vector3.Up * 0.28f * t * t);
            float scale = puff.Scale * (0.7f + (0.8f * t)) * Mathf.Clamp(1.0f - ((t - 0.55f) / 0.45f), 0.0f, 1.0f);
            puff.Node.Scale = Vector3.One * Mathf.Max(0.001f, scale);
            puff.Node.Visible = puff.Life > 0.0f;
        }
    }

    /// <summary>Скрывает/показывает собранную интерактивную точку.</summary>
    /// <param name="id">Идентификатор точки.</param>
    /// <param name="collected">Собрана ли точка.</param>
    public void SetPoiCollected(string id, bool collected)
    {
        if (_poiNodes.TryGetValue(id, out PoiNode? node) && IsInstanceValid(node.Root))
        {
            node.Root.Visible = !collected;
        }
    }

    /// <summary>Возвращает видимыми все интерактивные точки и маркеры объектов (новая посадка/смена).</summary>
    public void ShowAllPoints()
    {
        foreach (PoiNode node in _poiNodes.Values)
        {
            if (IsInstanceValid(node.Root))
            {
                node.Root.Visible = true;
            }
        }

        foreach (FeatureNode node in _featureNodes.Values)
        {
            if (IsInstanceValid(node.Root))
            {
                node.Root.Visible = true;
            }

            if (node.Marker is not null && IsInstanceValid(node.Marker))
            {
                node.Marker.Visible = true;
            }
        }
    }

    /// <summary>
    /// Обновляет маркер и подпись крупного объекта по локальному статусу осмотра:
    /// разграбленная/посещённая руина тускнеет, маркер лута скрывается.
    /// </summary>
    /// <param name="id">Идентификатор объекта.</param>
    /// <param name="status">Локальный статус осмотра.</param>
    public void SetFeatureStatus(string id, SurfaceFeatureStatus status)
    {
        if (!_featureNodes.TryGetValue(id, out FeatureNode? node) || !IsInstanceValid(node.Root))
        {
            return;
        }

        bool dimmed = status is SurfaceFeatureStatus.Looted or SurfaceFeatureStatus.Contacted;
        if (node.Label is not null && IsInstanceValid(node.Label))
        {
            node.Label.Modulate = dimmed
                ? new Color(0.68f, 0.76f, 0.86f)
                : new Color(1.0f, 0.92f, 0.72f);
        }

        if (node.Marker is not null && IsInstanceValid(node.Marker))
        {
            node.Marker.Visible = status != SurfaceFeatureStatus.Looted;
        }
    }

    /// <summary>
    /// Ставит камеру в кокпит корабля на поверхности: чуть выше фонаря, взгляд вдоль носа (−Z)
    /// с небольшим наклоном к горизонту. Если идёт снижение или взлёт (см. <see cref="ApplyTransition"/>),
    /// камера занимает промежуточную позу единой траектории <see cref="LandingCameraRig"/> над площадкой.
    /// Возвращает управление камере полёта (общая <c>Camera3D</c>).
    /// </summary>
    /// <param name="camera">Камера полёта.</param>
    public void ApplyCockpitCamera(Camera3D camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (_surfaceCamera01 > 0.0001)
        {
            LandingCameraPose pose = LandingCameraRig.ForSurfaceCamera(_surfaceCamera01);
            Vector3 forward = new((float)pose.Forward.X, (float)pose.Forward.Y, (float)pose.Forward.Z);
            forward = forward.LengthSquared() > 1e-8f ? forward.Normalized() : new Vector3(0.0f, 0.0f, -1.0f);
            var position = new Vector3((float)pose.Position.X, (float)pose.Position.Y, (float)pose.Position.Z);
            camera.GlobalTransform = new Transform3D(Basis.LookingAt(forward, Vector3.Up), position);
            camera.Fov = (float)pose.Fov;
            camera.Near = 0.25f;
            camera.Far = DescentFarPlane;
            ApplyStormCameraShake(camera, LandingCameraRig.HeightMeters(_surfaceCamera01), landed: false);
            return;
        }

        Vector3 cockpitForward = new(0.0f, -0.035f, -1.0f);
        cockpitForward = cockpitForward.Normalized();
        var transform = new Transform3D(Basis.LookingAt(cockpitForward, Vector3.Up), new Vector3(0.0f, 1.16f, -0.28f));
        camera.GlobalTransform = transform;
        camera.Fov = 72.0f;
        camera.Near = 0.10f;
        camera.Far = SurfaceFarPlane;
        ApplyStormCameraShake(camera, 0.0, landed: true);
    }

    /// <summary>
    /// Добавляет детерминированную болтанку к камере кокпита: сдвиг и крен от порывов грозы.
    /// Презентация: симуляция/снимок не меняются, на LowSpec шум порывов дешевле.
    /// </summary>
    /// <param name="camera">Камера полёта (уже выставлена).</param>
    /// <param name="altitudeMeters">Высота над площадкой, метры.</param>
    /// <param name="landed">Камера на земле (скорость нулевая).</param>
    private void ApplyStormCameraShake(Camera3D camera, double altitudeMeters, bool landed)
    {
        if (_stormHazards is null)
        {
            return;
        }

        var context = new StormHazardContext(
            AltitudeMeters: altitudeMeters,
            AirspeedMps: landed ? 0.0 : StormDescentAirspeedMps,
            Landed: landed,
            Shelter: StormShelterKind.Cockpit,
            HullShielding01: StormCockpitHullShielding);
        StormHazardSample hazard = _stormHazards.Sample(context);
        if (hazard.Turbulence01 <= 0.01)
        {
            return;
        }

        float nx = (float)(hazard.GustX_Mps2 / StormHazardModel.MaxGustMps2);
        float ny = (float)(hazard.GustY_Mps2 / StormHazardModel.MaxGustMps2);
        float nz = (float)(hazard.GustZ_Mps2 / StormHazardModel.MaxGustMps2);
        float amplitude = Mathf.Min(
            StormCameraMaxShakeMeters,
            StormCameraShakeBaseMeters + (StormCameraShakePerAltitude * (float)altitudeMeters));
        var local = new Vector3(nx * amplitude, ny * amplitude * 0.7f, nz * amplitude);
        Transform3D transform = camera.GlobalTransform;
        Basis basis = transform.Basis.Rotated(transform.Basis.Z, nx * StormCameraRollRadians);
        Vector3 worldOffset = (basis.X * local.X) + (basis.Y * local.Y) + (basis.Z * local.Z);
        camera.GlobalTransform = new Transform3D(basis, transform.Origin + worldOffset);
    }

    /// <summary>
    /// Ставит камеру прогулки по чистому кадру <see cref="SurfaceCameraModel"/>: третье лицо за
    /// плечом (камера не опускается ниже рельефа и поджимается к склону) или первое лицо из визора,
    /// с плавным переходом между ними, приседом и покачиванием (head bob). Модель колобка в первом
    /// лице скрывается, чтобы визор и шлем не перекрывали обзор.
    /// </summary>
    /// <param name="camera">Камера полёта.</param>
    /// <param name="x">Координата X колобка, метры.</param>
    /// <param name="y">Высота колобка, метры.</param>
    /// <param name="z">Координата Z колобка, метры.</param>
    /// <param name="yaw">Рыскание камеры, радианы.</param>
    /// <param name="pitch">Наклон камеры (положительный — смотрит вниз), радианы.</param>
    /// <param name="pose">Кадр камеры (высота глаз, присед, переход вида, покачивание).</param>
    /// <param name="deltaSeconds">Шаг кадра, секунды.</param>
    public void ApplyWalkCamera(
        Camera3D camera,
        double x,
        double y,
        double z,
        double yaw,
        double pitch,
        in SurfaceCameraPose pose,
        double deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(camera);
        float fYaw = (float)yaw;
        float fPitch = (float)pitch;
        float cosPitch = Mathf.Cos(fPitch);
        float sinPitch = Mathf.Sin(fPitch);
        Vector3 forward = new(-Mathf.Sin(fYaw) * cosPitch, -sinPitch, -Mathf.Cos(fYaw) * cosPitch);
        forward = forward.LengthSquared() > 1e-8f ? forward.Normalized() : new Vector3(0.0f, 0.0f, -1.0f);
        Vector3 right = new(Mathf.Cos(fYaw), 0.0f, -Mathf.Sin(fYaw));
        float dt = Mathf.Clamp((float)deltaSeconds, 0.0f, 0.05f);
        float crouch = Mathf.Clamp((float)pose.Crouch01, 0.0f, 1.0f);

        // Третье лицо: плечо + поджатие к рельефу (как в хабе станции).
        Vector3 pivot = new((float)x, (float)y + PlayerPivotHeight - (PlayerCrouchPivotDrop * crouch), (float)z);
        Vector3 target = pivot + (right * PlayerCameraShoulder);
        Vector3 desired = target - (forward * PlayerCameraDistance);
        float allowed = PlayerCameraDistance;
        if (_layout != null)
        {
            const int steps = 6;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 sample = target.Lerp(desired, t);
                double ground = _layout.WalkableHeight(sample.X, sample.Z) + 0.35;
                if (sample.Y < ground)
                {
                    float safe = Mathf.Clamp((i - 1) / (float)steps, PlayerCameraMinDistance / PlayerCameraDistance, 1.0f);
                    allowed = Mathf.Min(allowed, PlayerCameraDistance * safe);
                    break;
                }
            }
        }

        _cameraDistance = allowed < _cameraDistance
            ? allowed
            : Mathf.Lerp(_cameraDistance, allowed, 1.0f - Mathf.Exp(-6.0f * dt));
        Vector3 thirdPerson = target - (forward * _cameraDistance);
        if (_layout != null)
        {
            float groundAtCamera = (float)_layout.WalkableHeight(thirdPerson.X, thirdPerson.Z) + 0.32f;
            if (thirdPerson.Y < groundAtCamera)
            {
                thirdPerson.Y = groundAtCamera;
            }
        }

        // Первое лицо: глаза в визоре, небольшой вынос вперёд и покачивание от скорости.
        var eyeBase = new Vector3((float)x, (float)y + (float)pose.EyeHeightMeters, (float)z);
        Vector3 eye = eyeBase
            + (forward * FirstPersonForwardOffset)
            + (Vector3.Up * (float)pose.BobVerticalMeters)
            + (right * (float)pose.BobLateralMeters);
        if (_layout != null)
        {
            float groundAtEye = (float)_layout.WalkableHeight(eye.X, eye.Z) + 0.20f;
            if (eye.Y < groundAtEye)
            {
                eye.Y = groundAtEye;
            }
        }

        // Покачивание головы слегка переносится и на третье лицо (меньше: камера дальше от головы).
        Vector3 bobbed = thirdPerson + (Vector3.Up * (float)(pose.BobVerticalMeters * 0.45))
            + (right * (float)(pose.BobLateralMeters * 0.45));
        float blend = Mathf.Clamp((float)pose.ViewBlend01, 0.0f, 1.0f);
        float eased = blend * blend * (3.0f - (2.0f * blend));
        Vector3 position = bobbed.Lerp(eye, eased);

        Basis thirdBasis = Basis.LookingAt(forward, Vector3.Up);
        Basis firstBasis = thirdBasis.Rotated(forward, (float)pose.BobRollRadians);
        Quaternion rotation = thirdBasis.GetRotationQuaternion()
            .Slerp(firstBasis.GetRotationQuaternion(), eased);
        camera.GlobalTransform = new Transform3D(new Basis(rotation), position);
        camera.Fov = Mathf.Lerp(ThirdPersonFov, FirstPersonFov, eased);
        camera.Near = Mathf.Lerp(ThirdPersonNear, FirstPersonNear, eased);
        camera.Far = SurfaceFarPlane;

        if (_playerRoot != null && IsInstanceValid(_playerRoot))
        {
            // В первом лице модель заслоняет визор: прячем её, как только вид почти переключился.
            _playerRoot.Visible = _playerVisibleRequested && !pose.IsFirstPersonView;
        }
    }

    /// <summary>Сбрасывает сглаживание камеры прогулки (при входе в режим).</summary>
    public void ResetWalkCamera()
    {
        _cameraDistance = PlayerCameraDistance;
    }

    // ----------------------------------------------------------------------------------------
    // Окружение и свет
    // ----------------------------------------------------------------------------------------

    private readonly record struct SurfaceLook(
        Color Low,
        Color Mid,
        Color High,
        Color Accent,
        Color Emissive,
        float EmissiveStrength,
        Color SkyTop,
        Color SkyHorizon,
        Color Fog,
        Color GroundColor,
        Color SunColor,
        Color SunLightColor,
        float StarDensity,
        float CloudAmount,
        float FogDensity,
        float AmbientEnergy,
        float SunLightEnergy,
        Color CloudColor,
        float CloudCoverage,
        float CloudDensity,
        float CloudOpacity,
        float CloudBaseMeters,
        Color PrecipitationColor,
        int PrecipitationKind,
        float PrecipitationIntensity,
        bool PrecipitationReachesSurface,
        float VisibilityKm,
        float WindSpeedMps);

    /// <summary>
    /// Преобразует производные цвета поверхности из чистого ядра (<see cref="LandingSurfaceLook"/>)
    /// в Godot-цвета. Единственный источник цветов — палитра планеты и сторона дня, поэтому
    /// 3D-поверхность визуально совпадает со снижением и орбитальной сферой.
    /// </summary>
    private static SurfaceLook LookFor(LandingVisualIdentity identity)
    {
        LandingSurfaceLook look = identity.Look;
        LandingAtmosphereLook atmosphere = identity.Atmosphere;
        return new SurfaceLook(
            ToColor(look.Low),
            ToColor(look.Mid),
            ToColor(look.High),
            ToColor(look.Accent),
            ToColor(look.Emissive),
            look.EmissiveStrength,
            ToColor(look.SkyTop),
            ToColor(look.SkyHorizon),
            ToColor(look.Fog),
            ToColor(look.GroundColor),
            ToColor(look.SunColor),
            ToColor(look.SunLightColor),
            look.StarDensity,
            look.CloudAmount,
            look.FogDensity,
            look.AmbientEnergy,
            look.SunLightEnergy,
            ToColor(atmosphere.CloudColor),
            atmosphere.CloudCoverage01,
            atmosphere.CloudDensity01,
            atmosphere.CloudOpacity01,
            atmosphere.CloudVisualBaseMeters,
            ToColor(atmosphere.PrecipitationColor),
            (int)atmosphere.Precipitation,
            atmosphere.PrecipitationIntensity01,
            atmosphere.PrecipitationReachesSurface,
            atmosphere.VisibilityKm,
            atmosphere.WindSpeedMps);
    }

    private static Color ToColor(RgbColor color) => PlanetVisuals.ToColor(color);

    /// <summary>Линейный цвет ядра освещения → Godot <see cref="Color"/> (display-referred 1:1, как остальные шейдеры).</summary>
    private static Color ToColor(LightingRgb color) => new((float)color.R, (float)color.G, (float)color.B);

    private Godot.Environment BuildEnvironment(LandingVisualIdentity identity, SurfaceLook look)
    {
        var skyMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/surface_sky.gdshader"),
        };
        _skyMaterial = skyMaterial;
        // Цвет горизонта подмешивает облачный слой: кислотная пелена Венеры/пепел вулкана читаются
        // уже на уровне неба, тонкие водные облака почти не меняют голубой горизонт.
        Color horizon = look.CloudCoverage > 0.01f && look.CloudDensity > 0.01f
            ? look.SkyHorizon.Lerp(look.CloudColor, Mathf.Clamp(look.CloudOpacity * 0.35f, 0.0f, 0.50f))
            : look.SkyHorizon;
        skyMaterial.SetShaderParameter("sky_top", look.SkyTop);
        skyMaterial.SetShaderParameter("sky_horizon", horizon);
        skyMaterial.SetShaderParameter("ground_color", look.GroundColor);
        skyMaterial.SetShaderParameter("sun_color", look.SunColor);
        skyMaterial.SetShaderParameter("sun_direction", _sunDirection);
        skyMaterial.SetShaderParameter("star_density", look.StarDensity);
        skyMaterial.SetShaderParameter("cloud_amount", look.CloudAmount);
        skyMaterial.SetShaderParameter("seed", (float)identity.SkySeed01);
        skyMaterial.SetShaderParameter("low_spec", _lowSpec ? 1.0f : 0.0f);

        // Состав → небо: дымка, терминатор, оттенок облаков и осадки (те же данные, что HUD и облачный слой).
        AtmosphereShaderLook atmosphereShader = LandingAtmosphereVisuals.Derive(
            identity.Atmosphere,
            _lowSpec ? AtmosphereVisualTier.Low : AtmosphereVisualTier.High);
        AtmosphereShaderBinding.ApplySurfaceSky(skyMaterial, atmosphereShader, _lowSpec);

        var sky = new Sky
        {
            SkyMaterial = skyMaterial,
            RadianceSize = _lowSpec ? Sky.RadianceSizeEnum.Size128 : Sky.RadianceSizeEnum.Size256,
            ProcessMode = Sky.ProcessModeEnum.Realtime,
        };

        return new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            BackgroundColor = horizon,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = horizon.Lerp(look.SkyTop, 0.35f),
            AmbientLightEnergy = look.AmbientEnergy,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
    }

    private void BuildSun(SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        // Ортогональный каскад теней (дёшево для Compatibility/ANGLE): длинные тени от низкого солнца
        // на лавовых и ледяных мирах читаются, а сам свет не пересвечивает сцену. Уровень/дальность
        // берутся из пресета качества мира (0 — карта теней не считается).
        var sun = new DirectionalLight3D
        {
            Name = "SurfaceSun",
            LightColor = look.SunLightColor,
            LightEnergy = look.SunLightEnergy,
            ShadowEnabled = _quality.Shadows > 0,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowMaxDistance = Math.Max(1.0f, _quality.ShadowMaxDistance),
            DirectionalShadowFadeStart = 0.86f,
            ShadowBias = 0.05f,
            ShadowNormalBias = 1.4f,
            Visible = true,
        };
        Vector3 target = -_sunDirection;
        Vector3 up = Mathf.Abs(target.Y) > 0.98f ? Vector3.Right : Vector3.Up;
        sun.LookAtFromPosition(Vector3.Zero, target, up);
        _builtRoot.AddChild(sun);
        _surfaceSun = sun;
    }

    /// <summary>
    /// Применяет новый план качества к уже построенной поверхности без пересборки участка:
    /// сразу меняются тени (карта/дальность), режим шейдера террейна и троттлинг облаков/осадков.
    /// Сетка рельефа и число облачных блобов зависят от геометрии — они обновляются при следующей
    /// посадке/пересборке площадки (иначе пришлось бы телепортировать игрока и ломать прогулку).
    /// </summary>
    /// <param name="quality">Новый план качества поверхности.</param>
    public void ApplyQuality(SurfaceQualityPlan quality)
    {
        ArgumentNullException.ThrowIfNull(quality);
        _quality = quality;
        if (_surfaceSun is not null && IsInstanceValid(_surfaceSun))
        {
            _surfaceSun.ShadowEnabled = quality.Shadows > 0;
            _surfaceSun.DirectionalShadowMaxDistance = Math.Max(1.0f, quality.ShadowMaxDistance);
        }

        if (_terrainMaterial is not null && IsInstanceValid(_terrainMaterial))
        {
            _terrainMaterial.SetShaderParameter("low_spec", quality.LowSpecShaders ? 1.0f : 0.0f);
        }
    }

    /// <summary>
    /// Согласует солнце/небо/ambient поверхности с космической моделью освещения
    /// (<see cref="RenderPlanetLighting"/>): цвет звезды, её относительная энергия, закатный
    /// оттенок сумерек и ночная подсветка. Направление дня и локальные лавовые источники не
    /// меняются — их уже задаёт <see cref="LandingVisualIdentity"/>.
    /// </summary>
    /// <param name="plan">План освещения поверхности из чистого ядра.</param>
    public void ApplyCosmicLighting(in RenderPlanetLighting plan)
    {
        _lastCosmicLighting = plan;
        if (!_hasLook || _builtRoot is null || plan.Primary is not { } primary)
        {
            return;
        }

        Color starColor = ToColor(primary.Color);
        float energyRatio = Mathf.Clamp(
            (float)(primary.Energy / RenderLightPlan.ReferenceStarEnergy),
            0.25f,
            1.75f);
        if (_surfaceSun is not null && IsInstanceValid(_surfaceSun))
        {
            _surfaceSun.LightColor = _look.SunLightColor.Lerp(starColor, 0.40f);
            _surfaceSun.LightEnergy = Mathf.Clamp(_look.SunLightEnergy * energyRatio, 0.05f, 2.8f);
        }

        if (_environment is not null)
        {
            Color baselineAmbient = _look.SkyHorizon.Lerp(_look.SkyTop, 0.35f);
            _environment.AmbientLightColor = baselineAmbient.Lerp(starColor, 0.12f);
            _environment.AmbientLightEnergy = _look.AmbientEnergy
                * Mathf.Clamp(0.75f + (0.25f * energyRatio), 0.60f, 1.20f);
        }

        if (_skyMaterial is not null)
        {
            _skyMaterial.SetShaderParameter("sun_color", _look.SunColor.Lerp(starColor, 0.45f));
            float twilight = Mathf.Clamp((float)plan.Twilight01, 0.0f, 1.0f);
            Color sunset = ToColor(plan.SunsetColor);
            _skyMaterial.SetShaderParameter("sky_horizon", _look.SkyHorizon.Lerp(sunset, 0.18f * twilight));
            _skyMaterial.SetShaderParameter("sky_top", _look.SkyTop.Lerp(sunset, 0.06f * twilight));
        }
    }

    /// <summary>Последний применённый план космического освещения поверхности (для QA/HUD).</summary>
    public RenderPlanetLighting LastCosmicLighting => _lastCosmicLighting;

    // ----------------------------------------------------------------------------------------
    // Атмосфера: низкополигональные облака и осадки (без текстур/частиц, LowSpec — меньше объектов)
    // ----------------------------------------------------------------------------------------

    /// <summary>
    /// Строит облачный слой над площадкой из данных <see cref="LandingAtmosphereLook"/>: цвет/плотность/
    /// покрытие/высота основного слоя. Кислотная пелена Венеры и пепел вулкана дают почти сплошной
    /// потолок, тонкие водные/ледяные облака — редкие низкополигональные блобы. Число блобов зависит
    /// от LowSpec и покрытия, а не от разрешения экрана.
    /// </summary>
    private void BuildCloudDeck(LandingVisualIdentity identity, SurfaceLook look)
    {
        if (_builtRoot is null || look.CloudCoverage <= 0.02f || look.CloudDensity <= 0.02f)
        {
            return;
        }

        // Активная гроза рисует облака объёмным штормовым слоем (StormSkyDeck): низкополигональные
        // блобы и плоскость-потолок в этом случае не дублируют слой. Для ясной погоды, дождя без
        // грозы и «тихих» облаков прежний низкополигональный CloudDeck остаётся как был.
        if (_stormProfile.IsActive)
        {
            return;
        }

        _cloudRoot = new Node3D { Name = "CloudDeck" };
        _builtRoot.AddChild(_cloudRoot);

        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = look.CloudColor,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.OpaqueOnly,
            DisableReceiveShadows = true,
        };
        var mesh = new SphereMesh
        {
            Radius = 1.0f,
            Height = 2.0f,
            RadialSegments = _quality.LowSpecShaders ? 5 : 7,
            Rings = 2,
        };

        float fill = Mathf.Clamp(look.CloudCoverage * (0.45f + (0.55f * look.CloudDensity)), 0.0f, 1.0f);
        int baseCount = _quality.CloudCount;
        int count = Mathf.Clamp(
            Mathf.RoundToInt(baseCount * Mathf.Max(0.20f, fill)),
            _quality.LowSpec ? 4 : 6,
            baseCount);
        float alpha = Mathf.Clamp(0.22f + (0.55f * look.CloudOpacity), 0.18f, 0.82f);
        float baseAltitude = Mathf.Clamp(look.CloudBaseMeters, 340.0f, 950.0f);
        for (int i = 0; i < count; i++)
        {
            float angle = (i * 2.3999632f) + (Hash01(_atmosphereSeed, i, 1) * 0.9f);
            float radius = 180.0f + (Hash01(_atmosphereSeed, i, 2) * 460.0f);
            float height = baseAltitude + ((Hash01(_atmosphereSeed, i, 3) - 0.5f) * 80.0f);
            var wide = 46.0f + (Hash01(_atmosphereSeed, i, 4) * 86.0f);
            var blob = new MeshInstance3D
            {
                Name = $"Cloud{i}",
                Mesh = mesh,
                MaterialOverride = material,
                Position = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius),
                Scale = new Vector3(wide, 8.0f + (Hash01(_atmosphereSeed, i, 5) * 14.0f), wide * 0.62f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transparency = 1.0f - alpha,
            };
            _cloudRoot.AddChild(blob);
            _clouds.Add(new CloudBlob
            {
                Node = blob,
                Origin = blob.Position,
                Phase = Hash01(_atmosphereSeed, i, 6) * 6.2831853f,
                Drift = 3.0f + (Hash01(_atmosphereSeed, i, 7) * 5.0f),
            });
        }

        // Непрозрачный слой (Венера/вулкан, плотность×покрытие ≥ 0.85): сплошной потолок из одной
        // плоскости — небо и облака читаются как одна пелена, но геометрия остаётся одной.
        if (look.CloudOpacity >= AtmosphereCloudProfile.OpaqueThreshold)
        {
            var ceilingMaterial = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new Color(look.CloudColor.R, look.CloudColor.G, look.CloudColor.B, 0.62f),
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                DisableReceiveShadows = true,
            };
            _overcastPlane = new MeshInstance3D
            {
                Name = "CloudCeiling",
                Mesh = new PlaneMesh
                {
                    Size = new Vector2(6000.0f, 6000.0f),
                    SubdivideWidth = 1,
                    SubdivideDepth = 1,
                },
                MaterialOverride = ceilingMaterial,
                Position = new Vector3(0.0f, baseAltitude + 110.0f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _cloudRoot.AddChild(_overcastPlane);
        }
    }

    /// <summary>
    /// Строит простые визуальные осадки по данным атмосферы: кислотный/водный/метановый дождь —
    /// тонкие вытянутые линии, снег — хлопья, пеплопад — медленные тёмные частицы. Один
    /// <see cref="MultiMesh"/> на всю сцену; число линий зависит от интенсивности и LowSpec.
    /// На Венере (кислота испаряется) линии гаснут выше поверхности.
    /// </summary>
    private void BuildPrecipitation(SurfaceLook look)
    {
        if (_builtRoot is null
            || look.PrecipitationKind == (int)AtmospherePrecipitationKind.None
            || look.PrecipitationIntensity < 0.04f)
        {
            return;
        }

        var kind = (AtmospherePrecipitationKind)look.PrecipitationKind;
        int baseCount = _quality.PrecipitationCount;
        int count = Mathf.Clamp(
            Mathf.RoundToInt(baseCount * Mathf.Clamp(look.PrecipitationIntensity, 0.05f, 1.0f)),
            6,
            baseCount);

        float speed;
        float cycle;
        float sway;
        Vector3 scale;
        float alpha;
        switch (kind)
        {
            case AtmospherePrecipitationKind.AcidRain:
                speed = 26.0f;
                cycle = 72.0f;
                sway = 0.0f;
                scale = new Vector3(0.055f, 1.45f, 0.055f);
                alpha = 0.80f;
                break;
            case AtmospherePrecipitationKind.MethaneRain:
                speed = 15.0f;
                cycle = 72.0f;
                sway = 0.0f;
                scale = new Vector3(0.050f, 0.95f, 0.050f);
                alpha = 0.66f;
                break;
            case AtmospherePrecipitationKind.Snow:
                speed = 1.9f;
                cycle = 72.0f;
                sway = 1.6f;
                scale = new Vector3(0.11f, 0.11f, 0.11f);
                alpha = 0.85f;
                break;
            case AtmospherePrecipitationKind.AshFall:
                speed = 2.7f;
                cycle = 72.0f;
                sway = 2.2f;
                scale = new Vector3(0.15f, 0.15f, 0.15f);
                alpha = 0.88f;
                break;
            default:
                speed = 19.0f;
                cycle = 72.0f;
                sway = 0.0f;
                scale = new Vector3(0.040f, 1.0f, 0.040f);
                alpha = 0.62f;
                break;
        }

        float tilt = Mathf.Clamp(look.WindSpeedMps / 90.0f, 0.0f, 0.45f);
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(
                look.PrecipitationColor.R,
                look.PrecipitationColor.G,
                look.PrecipitationColor.B,
                alpha),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DisableReceiveShadows = true,
        };

        _precipitationMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = false,
            Mesh = new BoxMesh { Size = Vector3.One },
            InstanceCount = count,
        };
        _precipitationNode = new MultiMeshInstance3D
        {
            Name = "Precipitation",
            Multimesh = _precipitationMesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _builtRoot.AddChild(_precipitationNode);
        _precipitationReachesSurface = look.PrecipitationReachesSurface;
        _drops.Clear();
        for (int i = 0; i < count; i++)
        {
            var drop = new PrecipitationDrop
            {
                Base = new Vector3(
                    (Hash01(_atmosphereSeed, i, 11) - 0.5f) * PrecipitationSpanMeters,
                    0.0f,
                    (Hash01(_atmosphereSeed, i, 12) - 0.5f) * PrecipitationSpanMeters),
                OffsetSeconds = Hash01(_atmosphereSeed, i, 13) * cycle,
                Speed = speed * (0.85f + (Hash01(_atmosphereSeed, i, 14) * 0.3f)),
                CycleMeters = cycle + (Hash01(_atmosphereSeed, i, 15) * 8.0f),
                SwayMeters = sway,
                Scale = scale,
                TiltRadians = tilt,
            };
            _drops.Add(drop);
            _precipitationMesh.SetInstanceTransform(i, HiddenTransform);
        }
    }

    /// <summary>
    /// Строит грозу над площадкой по составу атмосферы: объёмный штормовой слой, процедурные
    /// разряды, вспышку-свет и гром (<see cref="StormSkyDeck"/>). В вакууме, ясную погоду и на
    /// «тихих» облаках профиль равен <see cref="StormProfile.None"/> — ничего не добавляется.
    /// Осадки (<see cref="BuildPrecipitation"/>) остаются на месте; низкополигональный облачный
    /// слой при активной грозе не строится — его заменяет объёмный штормовой слой.
    /// </summary>
    private void BuildStormDeck(LandingVisualIdentity identity, SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        if (!_stormProfile.IsActive)
        {
            return;
        }

        _stormDeck = new StormSkyDeck { Name = "StormDeck" };
        _builtRoot.AddChild(_stormDeck);
        _stormDeck.Build(
            _stormProfile,
            identity.VisualSeed,
            _lowSpec,
            look.SkyHorizon,
            look.SunLightColor,
            _sunDirection,
            look.SunLightEnergy);
        // Курсор опасностей использует то же расписание, что и видимые разряды (сид/тип/покрытие).
        _stormHazards = new StormHazardTracker(identity.VisualSeed, _stormProfile, _lowSpec);
    }

    /// <summary>Прячет экземпляр MultiMesh (нулевой базис) без удаления из списка.</summary>
    private static Transform3D HiddenTransform => new(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), Vector3.Zero);

    /// <summary>Медленный дрейф облачных блобов (детерминированно от модельного времени).</summary>
    private void AdvanceClouds()
    {
        for (int i = 0; i < _clouds.Count; i++)
        {
            CloudBlob cloud = _clouds[i];
            if (!IsInstanceValid(cloud.Node))
            {
                continue;
            }

            float sway = Mathf.Sin((_animTime * 0.05f) + cloud.Phase) * cloud.Drift;
            float along = Mathf.Cos((_animTime * 0.037f) + cloud.Phase) * cloud.Drift * 0.6f;
            cloud.Node.Position = cloud.Origin + new Vector3(sway, 0.0f, along);
        }
    }

    /// <summary>Падение осадков: линии/хлопья/пепел в одном MultiMesh, с обрывом выше поверхности там,
    /// где осадки испаряются (Венера). Детерминированно от времени, без частиц и аллокаций на кадр.</summary>
    private void AdvancePrecipitation()
    {
        if (_precipitationMesh is null || _precipitationNode is null || !IsInstanceValid(_precipitationNode))
        {
            return;
        }

        int count = Math.Min(_drops.Count, _precipitationMesh.InstanceCount);
        for (int i = 0; i < count; i++)
        {
            PrecipitationDrop drop = _drops[i];
            float fallen = Mathf.PosMod((_animTime * drop.Speed) + drop.OffsetSeconds, drop.CycleMeters);
            float y = PrecipitationTopMeters - fallen;
            if (!_precipitationReachesSurface && y < 26.0f)
            {
                _precipitationMesh.SetInstanceTransform(i, HiddenTransform);
                continue;
            }

            float sway = drop.SwayMeters > 0.0f
                ? Mathf.Sin((_animTime * 0.7f) + (i * 1.7f)) * drop.SwayMeters
                : 0.0f;
            var origin = new Vector3(drop.Base.X + sway, Mathf.Max(0.0f, y), drop.Base.Z);
            var basis = new Basis(Vector3.Right, drop.TiltRadians).Scaled(drop.Scale);
            _precipitationMesh.SetInstanceTransform(i, new Transform3D(basis, origin));
        }
    }

    /// <summary>Детерминированный хэш [0, 1) для раскладки облаков/осадков (без Random и времени).</summary>
    private static float Hash01(ulong seed, int index, int salt)
    {
        ulong x = seed + (ulong)(uint)index * 0x9E3779B97F4A7C15UL + (ulong)(uint)salt * 0xD1B54A32D192ED03UL;
        x ^= x >> 30;
        x *= 0xBF58476D1CE4E5B9UL;
        x ^= x >> 27;
        x *= 0x94D049BB133111EBUL;
        x ^= x >> 31;
        return (x >> 40) * (1.0f / 16777216.0f);
    }

    // ----------------------------------------------------------------------------------------
    // Рельеф, жидкость, площадка
    // ----------------------------------------------------------------------------------------

    private void BuildTerrain(SurfaceLayout layout, LandingVisualIdentity identity, SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        int segments = _quality.TerrainSegments;
        float half = (float)layout.HalfExtentMeters;
        int side = segments + 1;
        var vertices = new Vector3[side * side];
        var normals = new Vector3[side * side];
        var colors = new Color[side * side];
        for (int iz = 0; iz < side; iz++)
        {
            float z = TerrainWarp((2.0f * iz / segments) - 1.0f, half, TerrainOuterExtentMeters);
            for (int ix = 0; ix < side; ix++)
            {
                float x = TerrainWarp((2.0f * ix / segments) - 1.0f, half, TerrainOuterExtentMeters);
                double h = layout.HeightAt(x, z);
                double hx0 = layout.HeightAt(x - TerrainNormalEpsilon, z);
                double hx1 = layout.HeightAt(x + TerrainNormalEpsilon, z);
                double hz0 = layout.HeightAt(x, z - TerrainNormalEpsilon);
                double hz1 = layout.HeightAt(x, z + TerrainNormalEpsilon);
                double dhdx = (hx1 - hx0) / (2.0 * TerrainNormalEpsilon);
                double dhdz = (hz1 - hz0) / (2.0 * TerrainNormalEpsilon);
                var normal = new Vector3((float)-dhdx, 1.0f, (float)-dhdz);
                normal = normal.LengthSquared() > 1e-8f ? normal.Normalized() : Vector3.Up;
                float slope = Mathf.Sqrt((float)((dhdx * dhdx) + (dhdz * dhdz)));
                float r = Mathf.Sqrt((x * x) + (z * z));
                float rim = Mathf.Exp(-((r - ((float)layout.PadRadiusMeters + 0.5f)) * (r - ((float)layout.PadRadiusMeters + 0.5f))) / 5.0f);
                float accent = Mathf.Clamp((slope * 1.55f) + (rim * 0.35f), 0.0f, 1.0f);
                float variation = Mathf.Clamp(0.5f + ((float)h * 0.035f), 0.0f, 1.0f);
                int index = (iz * side) + ix;
                vertices[index] = new Vector3(x, (float)h, z);
                normals[index] = normal;
                colors[index] = new Color(accent, variation, 0.0f, 1.0f);
            }
        }

        var indices = new int[segments * segments * 6];
        int cursor = 0;
        for (int iz = 0; iz < segments; iz++)
        {
            for (int ix = 0; ix < segments; ix++)
            {
                int a = (iz * side) + ix;
                int b = (iz * side) + ix + 1;
                int c = ((iz + 1) * side) + ix + 1;
                int d = ((iz + 1) * side) + ix;
                indices[cursor++] = a;
                indices[cursor++] = b;
                indices[cursor++] = c;
                indices[cursor++] = a;
                indices[cursor++] = c;
                indices[cursor++] = d;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/surface_terrain.gdshader"),
        };
        _terrainMaterial = material;
        material.SetShaderParameter("color_low", look.Low);
        material.SetShaderParameter("color_mid", look.Mid);
        material.SetShaderParameter("color_high", look.High);
        material.SetShaderParameter("color_accent", look.Accent);
        // У лавового мира рельеф — остывший тёмный базальт с тлеющими прожилками: свечение коры
        // приглушено (Emissive.Darkened), а ярко светится сама лава (жидкость, источники, искры).
        Color crustEmissive = identity.Biome == LandingBiome.Volcanic ? look.Emissive.Darkened(0.50f) : look.Emissive;
        material.SetShaderParameter("emissive_color", crustEmissive);
        material.SetShaderParameter("emissive_strength", look.EmissiveStrength);
        material.SetShaderParameter("fog_color", look.Fog);
        material.SetShaderParameter("fog_density", _lowSpec ? look.FogDensity * 1.3f : look.FogDensity);
        material.SetShaderParameter("seed", (float)identity.TerrainSeed01);
        material.SetShaderParameter("low_spec", _quality.LowSpecShaders ? 1.0f : 0.0f);

        var terrain = new MeshInstance3D
        {
            Name = "Terrain",
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        _builtRoot.AddChild(terrain);
    }

    /// <summary>
    /// Нелинейная координата сетки рельефа: около площадки шаг равен подробной зоне
    /// (<paramref name="half"/>), к краю растягивается до <paramref name="outer"/> тем же рельефом
    /// <see cref="SurfaceLayout.HeightAt"/> — один непрерывный мир без «острова» под камерой захода.
    /// </summary>
    private static float TerrainWarp(float u, float half, float outer)
    {
        float clamped = Mathf.Clamp(u, -1.0f, 1.0f);
        float magnitude = Mathf.Abs(clamped);
        float stretch = Mathf.Max(0.0f, outer - half) * clamped * magnitude * magnitude * magnitude;
        return (half * clamped) + stretch;
    }

    private void BuildLiquid(SurfaceLayout layout, SurfaceLook look, ulong visualSeed)
    {
        if (_builtRoot is null || layout.Liquid == SurfaceLiquid.None)
        {
            return;
        }

        // Цвета жидкости/лав — только из палитры планеты (Look проецирует PlanetPalette):
        // лава светится Emissive-цветом палитры, кислота — своим свечением, вода — тоном океана.
        bool lava = layout.Liquid == SurfaceLiquid.Lava;
        bool glowing = lava || layout.Liquid == SurfaceLiquid.Acid;
        Color color;
        float emissionEnergy;
        switch (layout.Liquid)
        {
            case SurfaceLiquid.Lava:
                color = look.Emissive;
                emissionEnergy = 2.6f + (look.EmissiveStrength * 1.2f);
                break;
            case SurfaceLiquid.Acid:
                color = look.Emissive;
                emissionEnergy = 0.55f + (look.EmissiveStrength * 0.4f);
                break;
            default:
                color = look.Low.Lerp(look.SkyHorizon, 0.45f);
                emissionEnergy = 0.0f;
                break;
        }

        // Лава — пресет LavaDisplace: вершинная рябь от time_seconds и горящая эмиссия вместо
        // расчёта света. На LowSpec амплитуда приходит нулевой, подразбиения — 1 (плоская
        // светящаяся жидкость): план качества не трогает ни рельеф, ни симуляцию поверхности.
        Material material;
        int subdivisions;
        if (lava)
        {
            FlightMaterialPlan plan = FlightMaterialCatalog.For(FlightSurfaceKind.Lava, _lowSpec);
            subdivisions = plan.VertexSubdivisions;
            material = FlightMaterialTheme.Create(
                FlightSurfaceKind.Lava,
                color,
                _lowSpec,
                visualSeed,
                color.Lightened(0.35f));
        }
        else
        {
            subdivisions = 1;
            var standard = new StandardMaterial3D
            {
                AlbedoColor = glowing ? color.Darkened(0.25f) : color,
                Roughness = layout.Liquid == SurfaceLiquid.Water ? 0.22f : 0.55f,
                Metallic = 0.0f,
                ShadingMode = glowing ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded,
            };
            if (emissionEnergy > 0.0f)
            {
                standard.EmissionEnabled = true;
                standard.Emission = look.Emissive;
                standard.EmissionEnergyMultiplier = emissionEnergy;
            }

            material = standard;
        }

        float size = Mathf.Max((float)layout.HalfExtentMeters * 2.8f, TerrainOuterExtentMeters * 2.4f);
        var plane = new MeshInstance3D
        {
            Name = "SurfaceLiquid",
            Mesh = new PlaneMesh
            {
                Size = new Vector2(size, size),
                SubdivideWidth = subdivisions,
                SubdivideDepth = subdivisions,
            },
            MaterialOverride = material,
            Position = new Vector3(0.0f, (float)layout.LiquidLevelMeters, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _builtRoot.AddChild(plane);

        if (lava)
        {
            BuildLavaGlow(layout, look, visualSeed);
        }
    }

    /// <summary>
    /// Локальное освещение от лавы: в найденных низинах-лужах ставятся мерцающие оранжево-красные
    /// источники света (светят на скалы, площадку, корабль и скафандр) и поднимаются искры/угольки.
    /// Цвет — <see cref="PlanetPalette.EmissiveColor"/> через <see cref="LandingSurfaceLook.Emissive"/>.
    /// </summary>
    private void BuildLavaGlow(SurfaceLayout layout, SurfaceLook look, ulong visualSeed)
    {
        if (_builtRoot is null)
        {
            return;
        }

        float liquid = (float)layout.LiquidLevelMeters;
        var pools = FindLavaPools(layout, liquid, _lowSpec ? 2 : 4, _lowSpec ? 16.0f : 22.0f);
        DarkSpace.Core.Utils.Logging.Log.Info(
            "SurfaceWorldView",
            $"Лава: луж {pools.Count}, локальных источников света {pools.Count}, цвет свечения {look.Emissive}.");
        if (pools.Count == 0)
        {
            return;
        }

        // Искры/угольки — пресет Add: аддитивное свечение без расчёта света (как маяки станции).
        Material emberMaterial = FlightMaterialTheme.Create(
            FlightSurfaceKind.Glow,
            look.Emissive.Lightened(0.45f),
            _lowSpec,
            visualSeed);
        int embersPerPool = _lowSpec ? 2 : 4;
        for (int i = 0; i < pools.Count; i++)
        {
            Vector2 pool = pools[i];
            var light = new OmniLight3D
            {
                Name = $"LavaGlow{i}",
                LightColor = look.Emissive,
                LightEnergy = LavaLightEnergy,
                OmniRange = LavaLightRange,
                OmniAttenuation = 1.1f,
                Position = new Vector3(pool.X, liquid + 1.0f, pool.Y),
                ShadowEnabled = false,
            };
            _builtRoot.AddChild(light);
            _lavaLights.Add((light, i * 1.9f, LavaLightEnergy));

            for (int e = 0; e < embersPerPool; e++)
            {
                float phase = (i * 0.37f) + (e * 0.23f);
                var ember = AddMesh(
                    _builtRoot,
                    $"LavaEmber{i}_{e}",
                    new SphereMesh { Radius = 0.06f, Height = 0.12f, RadialSegments = 4, Rings = 2 },
                    emberMaterial,
                    new Vector3(pool.X, liquid + 0.15f, pool.Y));
                ember.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                _embers.Add((
                    ember,
                    phase,
                    2.2f + (e * 0.45f),
                    4.5f + (e * 1.1f),
                    1.6f + (e * 0.35f),
                    new Vector3(pool.X, liquid + 0.15f, pool.Y)));
            }
        }
    }

    /// <summary>
    /// Ищет детерминированные лавовые лужи (низины рельефа ниже уровня лавы) в пределах участка,
    /// предпочитая более глубокие и находящиеся впереди по курсу корабля (в −Z).
    /// </summary>
    private static List<Vector2> FindLavaPools(SurfaceLayout layout, float liquidLevel, int maxCount, float minSpacing)
    {
        const float limit = 105.0f;
        const float step = 5.0f;
        float padClearance = (float)layout.PadRadiusMeters + 3.5f;
        var candidates = new List<(Vector2 Position, float Score)>();
        for (float z = -limit; z <= limit; z += step)
        {
            for (float x = -limit; x <= limit; x += step)
            {
                float r = Mathf.Sqrt((x * x) + (z * z));
                if (r < padClearance)
                {
                    continue;
                }

                float h = (float)layout.HeightAt(x, z);
                if (h >= liquidLevel - 0.02f)
                {
                    continue;
                }

                float depth = liquidLevel - h;
                // Глубокие и близкие к площадке лужи важнее (их свет достаёт до площадки/корабля);
                // лужи впереди по курсу (−Z) видны из кокпита.
                float score = (r * 0.015f) + (z > 0.0f ? 0.30f : 0.0f) - (depth * 0.35f);
                candidates.Add((new Vector2(x, z), score));
            }
        }

        candidates.Sort((a, b) => a.Score.CompareTo(b.Score));
        var chosen = new List<Vector2>();
        float minSpacingSquared = minSpacing * minSpacing;
        for (int i = 0; i < candidates.Count && chosen.Count < maxCount; i++)
        {
            Vector2 position = candidates[i].Position;
            bool tooClose = false;
            for (int j = 0; j < chosen.Count; j++)
            {
                if (position.DistanceSquaredTo(chosen[j]) < minSpacingSquared)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                chosen.Add(position);
            }
        }

        return chosen;
    }

    private void BuildPad(SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        var padRoot = new Node3D { Name = "LandingPad" };
        _builtRoot.AddChild(padRoot);

        StandardMaterial3D plate = Lit(new Color(0.17f, 0.20f, 0.25f));
        StandardMaterial3D trim = Lit(new Color(0.86f, 0.58f, 0.18f), 0.35f);
        StandardMaterial3D dark = Lit(new Color(0.08f, 0.10f, 0.14f));
        StandardMaterial3D lampWarm = Unshaded(new Color(1.0f, 0.72f, 0.28f));
        StandardMaterial3D lampCyan = Unshaded(new Color(0.40f, 0.92f, 1.0f));

        AddMesh(
            padRoot,
            "PadDeck",
            new CylinderMesh { TopRadius = 7.3f, BottomRadius = 7.6f, Height = 0.05f, RadialSegments = 16, Rings = 1 },
            plate,
            new Vector3(0.0f, 0.015f, 0.0f));
        AddMesh(
            padRoot,
            "PadInner",
            new CylinderMesh { TopRadius = 5.4f, BottomRadius = 5.4f, Height = 0.03f, RadialSegments = 12, Rings = 1 },
            dark,
            new Vector3(0.0f, 0.045f, 0.0f));

        // Разметка площадки: 8 радиальных штрихов и центральный «Н»-ориентир.
        for (int i = 0; i < 8; i++)
        {
            float angle = Mathf.Tau * i / 8.0f;
            Vector3 position = new(Mathf.Cos(angle) * 6.35f, 0.055f, Mathf.Sin(angle) * 6.35f);
            MeshInstance3D stripe = AddBox(
                padRoot,
                $"PadStripe{i}",
                position,
                new Vector3(1.05f, 0.02f, 0.22f),
                trim,
                new Vector3(0.0f, -Mathf.RadToDeg(angle), 0.0f));
            stripe.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        AddBox(padRoot, "PadMarkL", new Vector3(-0.75f, 0.06f, 0.0f), new Vector3(0.18f, 0.02f, 2.2f), trim);
        AddBox(padRoot, "PadMarkR", new Vector3(0.75f, 0.06f, 0.0f), new Vector3(0.18f, 0.02f, 2.2f), trim);
        AddBox(padRoot, "PadMarkC", new Vector3(0.0f, 0.06f, 0.0f), new Vector3(1.6f, 0.02f, 0.18f), trim);

        for (int i = 0; i < 4; i++)
        {
            float angle = (Mathf.Pi * 0.25f) + (Mathf.Tau * i / 4.0f);
            Vector3 position = new(Mathf.Cos(angle) * 7.0f, 0.28f, Mathf.Sin(angle) * 7.0f);
            AddMesh(
                padRoot,
                $"PadPost{i}",
                new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.09f, Height = 0.56f, RadialSegments = 6, Rings = 1 },
                dark,
                position);
            MeshInstance3D lamp = AddMesh(
                padRoot,
                $"PadLamp{i}",
                new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 6, Rings = 3 },
                i % 2 == 0 ? lampWarm : lampCyan,
                position + new Vector3(0.0f, 0.36f, 0.0f));
            _pulseLights.Add((lamp, i * 1.6f));
        }

        // Небольшой ориентир-полоса у края площадки в цвет акцента биома.
        AddBox(padRoot, "PadBeaconStrip", new Vector3(0.0f, 0.07f, -6.2f), new Vector3(2.2f, 0.02f, 0.12f), Unshaded(look.Accent));
    }

    private void BuildShip(SurfaceLayout layout)
    {
        if (_builtRoot is null)
        {
            return;
        }

        var shipRoot = new Node3D { Name = "MorningStar", Position = new Vector3(0.0f, ShipGroundOffset, 0.0f) };
        _builtRoot.AddChild(shipRoot);
        _shipNode = shipRoot;
        DockedShipModel model = DockedShipModel.Create(includeNameLabel: true);
        // Нос модели направлен вдоль −X; поворачиваем в −Z (вперёд по локальной оси поверхности).
        model.Root.RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f);
        shipRoot.AddChild(model.Root);
        for (int i = 0; i < model.BlinkLights.Count; i++)
        {
            _blinkLights.Add(model.BlinkLights[i]);
        }

        StandardMaterial3D strut = Lit(new Color(0.20f, 0.24f, 0.32f));
        StandardMaterial3D foot = Lit(new Color(0.10f, 0.12f, 0.16f));
        foreach ((float x, float z) in new[] { (-1.35f, -0.50f), (1.35f, -0.50f), (-1.35f, 1.05f), (1.35f, 1.05f) })
        {
            AddMesh(
                shipRoot,
                "LandingStrut",
                new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.06f, Height = 0.26f, RadialSegments = 6, Rings = 1 },
                strut,
                new Vector3(x, -0.30f, z));
            AddBox(shipRoot, "LandingFoot", new Vector3(x, -0.43f, z), new Vector3(0.24f, 0.05f, 0.24f), foot);
        }

        // Мягкая подсветка под кораблём (без теней, дёшево для Compatibility/ANGLE).
        var glow = new OmniLight3D
        {
            Name = "PadGlow",
            LightColor = new Color(1.0f, 0.72f, 0.36f),
            LightEnergy = 0.7f,
            OmniRange = 8.5f,
            OmniAttenuation = 1.4f,
            Position = new Vector3(0.0f, 1.1f, 0.0f),
            ShadowEnabled = false,
        };
        shipRoot.AddChild(glow);
    }

    // ----------------------------------------------------------------------------------------
    // Интерактивные точки и колобок
    // ----------------------------------------------------------------------------------------

    private void BuildPoints(SurfaceLayout layout, SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        StandardMaterial3D rock = Lit(look.High.Lerp(look.Mid, 0.45f));
        StandardMaterial3D rockDark = Lit(look.Mid.Darkened(0.25f));
        StandardMaterial3D steel = Lit(new Color(0.22f, 0.26f, 0.34f));
        StandardMaterial3D amber = Unshaded(new Color(1.0f, 0.72f, 0.28f));
        StandardMaterial3D crystal = CrystalMaterial(look.Accent, look.Accent * 2.0f);
        StandardMaterial3D crate = Lit(new Color(0.62f, 0.48f, 0.24f));
        StandardMaterial3D crateTrim = Lit(new Color(0.86f, 0.42f, 0.16f), 0.2f);
        StandardMaterial3D sign = Lit(new Color(0.14f, 0.17f, 0.23f));

        foreach (SurfacePointOfInterest point in layout.Points)
        {
            var root = new Node3D
            {
                Name = $"Poi_{point.Id}",
                Position = new Vector3((float)point.X, (float)point.HeightMeters, (float)point.Z),
            };
            _builtRoot.AddChild(root);

            switch (point.Kind)
            {
                case SurfacePoiKind.Crystal:
                    AddMesh(root, "CrystalBase", new SphereMesh { Radius = 0.56f, Height = 0.72f, RadialSegments = 7, Rings = 3 }, rockDark, new Vector3(0.0f, 0.15f, 0.0f));
                    AddCrystalShard(root, crystal, new Vector3(0.0f, 0.98f, 0.0f), 1.65f, new Vector3(8.0f, 20.0f, 6.0f));
                    AddCrystalShard(root, crystal, new Vector3(0.36f, 0.66f, 0.14f), 1.12f, new Vector3(-12.0f, 50.0f, -22.0f));
                    AddCrystalShard(root, crystal, new Vector3(-0.30f, 0.58f, -0.20f), 0.92f, new Vector3(18.0f, -35.0f, 24.0f));
                    _pulseLights.Add((AddMesh(root, "CrystalGlow", new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 6, Rings = 3 }, crystal, new Vector3(0.0f, 1.45f, 0.0f)), (float)(point.X * 0.11)));
                    if (!_lowSpec)
                    {
                        var crystalLight = new OmniLight3D
                        {
                            Name = "CrystalLight",
                            LightColor = look.Accent,
                            LightEnergy = 1.1f,
                            OmniRange = 5.5f,
                            OmniAttenuation = 1.6f,
                            Position = new Vector3(0.0f, 1.1f, 0.0f),
                            ShadowEnabled = false,
                        };
                        root.AddChild(crystalLight);
                    }

                    break;

                case SurfacePoiKind.Rock:
                    AddMesh(root, "BoulderA", new SphereMesh { Radius = 0.86f, Height = 1.10f, RadialSegments = 8, Rings = 4 }, rock, new Vector3(0.0f, 0.42f, 0.0f)).Scale = new Vector3(1.0f, 0.82f, 0.86f);
                    AddMesh(root, "BoulderB", new SphereMesh { Radius = 0.48f, Height = 0.62f, RadialSegments = 7, Rings = 3 }, rockDark, new Vector3(0.62f, 0.19f, 0.22f));
                    AddMesh(root, "BoulderC", new SphereMesh { Radius = 0.34f, Height = 0.44f, RadialSegments = 6, Rings = 3 }, rock, new Vector3(-0.55f, 0.14f, -0.28f));
                    break;

                case SurfacePoiKind.Crate:
                    AddBox(root, "CrateBody", new Vector3(0.0f, 0.36f, 0.0f), new Vector3(0.95f, 0.72f, 0.95f), crate);
                    AddBox(root, "CrateBandA", new Vector3(0.0f, 0.36f, 0.0f), new Vector3(1.0f, 0.14f, 0.98f), crateTrim);
                    AddBox(root, "CrateBandB", new Vector3(0.0f, 0.36f, 0.0f), new Vector3(0.98f, 0.14f, 1.0f), crateTrim);
                    AddBox(root, "CrateLatch", new Vector3(0.0f, 0.55f, -0.49f), new Vector3(0.20f, 0.16f, 0.05f), steel);
                    break;

                case SurfacePoiKind.Beacon:
                    AddCylinder(root, "BeaconPole", new Vector3(0.0f, 1.0f, 0.0f), 0.06f, 0.08f, 2.0f, steel, null, 6);
                    AddBox(root, "BeaconPanel", new Vector3(0.0f, 1.75f, 0.0f), new Vector3(0.42f, 0.34f, 0.10f), sign, new Vector3(0.0f, 0.0f, 0.0f));
                    AddMesh(root, "BeaconLamp", new SphereMesh { Radius = 0.19f, Height = 0.38f, RadialSegments = 8, Rings = 4 }, amber, new Vector3(0.0f, 2.08f, 0.0f));
                    AddBox(root, "BeaconFoot", new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.50f, 0.16f, 0.50f), steel);
                    _pulseLights.Add((AddMesh(root, "BeaconHalo", new SphereMesh { Radius = 0.26f, Height = 0.52f, RadialSegments = 6, Rings = 3 }, amber, new Vector3(0.0f, 2.08f, 0.0f)), 0.7f));
                    break;
            }

            var label = new Label3D
            {
                Name = "PoiLabel",
                Text = point.Title,
                FontSize = 28,
                PixelSize = 0.0075f,
                Modulate = point.Kind == SurfacePoiKind.Beacon ? new Color(1.0f, 0.86f, 0.48f) : new Color(0.88f, 0.96f, 1.0f),
                OutlineSize = 7,
                OutlineModulate = new Color(0.02f, 0.03f, 0.06f, 0.95f),
                Shaded = false,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Position = new Vector3(0.0f, point.Kind == SurfacePoiKind.Beacon ? 2.9f : 2.55f, 0.0f),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Visible = !_lowSpec,
            };
            root.AddChild(label);
            _poiNodes[point.Id] = new PoiNode { Point = point, Root = root, Label = label };
        }
    }

    // ----------------------------------------------------------------------------------------
    // Руины и поселения (крупные объекты участка)
    // ----------------------------------------------------------------------------------------

    private void BuildFeatures(SurfaceLayout layout, SurfaceLook look)
    {
        if (_builtRoot is null || layout.Features.Count == 0)
        {
            return;
        }

        var featureRoot = new Node3D { Name = "SurfaceFeatures" };
        _builtRoot.AddChild(featureRoot);
        StandardMaterial3D ruinMarker = Unshaded(new Color(1.0f, 0.72f, 0.28f));
        StandardMaterial3D settlementMarker = Unshaded(new Color(0.34f, 0.94f, 1.0f));

        foreach (SurfaceFeature feature in layout.Features)
        {
            var root = new Node3D
            {
                Name = $"Feature_{feature.Id}",
                Position = new Vector3(
                    (float)feature.X,
                    (float)feature.GroundHeightMeters,
                    (float)feature.Z),
            };
            featureRoot.AddChild(root);

            if (feature.IsSettlement)
            {
                BuildSettlementFeature(root, feature, look);
            }
            else
            {
                BuildRuinFeature(root, feature, look);
            }

            StandardMaterial3D markerMaterial = feature.IsSettlement ? settlementMarker : ruinMarker;
            MeshInstance3D marker = AddFeatureMarker(root, feature, markerMaterial);

            var label = new Label3D
            {
                Name = "FeatureLabel",
                Text = feature.Title + "\n" + feature.TypeTitle,
                FontSize = 34,
                PixelSize = 0.0110f,
                Modulate = feature.IsSettlement
                    ? new Color(0.72f, 0.98f, 1.0f)
                    : new Color(1.0f, 0.92f, 0.72f),
                OutlineSize = 9,
                OutlineModulate = new Color(0.02f, 0.03f, 0.06f, 0.95f),
                Shaded = false,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Position = new Vector3(0.0f, (float)feature.MarkerHeightMeters + 0.55f, 0.0f),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            };
            root.AddChild(label);
            _featureNodes[feature.Id] = new FeatureNode
            {
                Feature = feature,
                Root = root,
                Label = label,
                Marker = marker,
            };
        }
    }

    private void BuildRuinFeature(Node3D root, SurfaceFeature feature, SurfaceLook look)
    {
        float f = (float)feature.FootprintMeters;
        float h = Mathf.Clamp((float)feature.HeightMeters, 3.0f, 12.0f);
        int variant = feature.VisualVariant;
        StructureKind kind = feature.Structure?.Kind ?? StructureKind.AbandonedBuilding;

        Color stoneTint = look.Mid.Lerp(new Color(0.56f, 0.54f, 0.50f), 0.45f);
        Color accentTint = look.Accent;
        Material stone = Lit(stoneTint);
        Material dark = Lit(stoneTint.Darkened(0.35f));
        Material trim = Lit(stoneTint.Lightened(0.18f));

        switch (kind)
        {
            case StructureKind.FrozenRuin:
            {
                var ice = new Color(0.50f, 0.72f, 0.90f);
                stone = Lit(ice.Lerp(new Color(0.24f, 0.42f, 0.62f), 0.45f));
                dark = Lit(new Color(0.14f, 0.26f, 0.44f));
                trim = Lit(new Color(0.80f, 0.94f, 1.0f));
                accentTint = new Color(0.68f, 0.94f, 1.0f);
                AddRuinShell(root, f, h, stone, dark, trim, variant);
                StandardMaterial3D crystal = CrystalMaterial(accentTint, accentTint * 1.8f);
                for (int i = 0; i < 4; i++)
                {
                    float angle = (Mathf.Tau * i / 4.0f) + 0.4f;
                    AddCrystalShard(
                        root,
                        crystal,
                        new Vector3(Mathf.Cos(angle) * f * 0.72f, 0.55f + (i * 0.08f), Mathf.Sin(angle) * f * 0.72f),
                        1.1f + (i * 0.22f),
                        new Vector3(10.0f, i * 25.0f, -6.0f));
                    AddMesh(
                        root,
                        $"IceBlock{i}",
                        new BoxMesh { Size = new Vector3(f * 0.42f, 0.35f + (i * 0.12f), f * 0.30f) },
                        trim,
                        new Vector3(Mathf.Cos(angle + 0.6f) * f * 0.5f, 0.18f, Mathf.Sin(angle + 0.6f) * f * 0.5f),
                        new Vector3(0.0f, i * 17.0f, i % 2 == 0 ? 4.0f : -5.0f));
                }

                break;
            }

            case StructureKind.BurntRuin:
            {
                stone = Lit(new Color(0.27f, 0.24f, 0.22f));
                dark = Lit(new Color(0.14f, 0.12f, 0.11f));
                trim = Unshaded(new Color(1.0f, 0.46f, 0.14f));
                accentTint = new Color(1.0f, 0.42f, 0.12f);
                AddRuinShell(root, f, h, stone, dark, trim, variant);
                for (int i = 0; i < 5; i++)
                {
                    float angle = (Mathf.Tau * i / 5.0f) + 0.7f;
                    AddBox(
                        root,
                        $"CharredBeam{i}",
                        new Vector3(Mathf.Cos(angle) * f * 0.75f, 0.24f, Mathf.Sin(angle) * f * 0.75f),
                        new Vector3(0.16f, 0.48f, f * 0.9f),
                        dark,
                        new Vector3(56.0f, Mathf.RadToDeg(angle), 8.0f));
                }

                MeshInstance3D embers = AddMesh(
                    root,
                    "BurntEmbers",
                    new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 6, Rings = 3 },
                    trim,
                    new Vector3(0.0f, 0.18f, 0.0f));
                _pulseLights.Add((embers, 1.7f));
                AddFeatureGlow(root, new Color(1.0f, 0.44f, 0.16f), 1.4f, 9.0f, new Vector3(0.0f, 0.6f, 0.0f));
                break;
            }

            case StructureKind.OvergrownRuin:
            {
                stone = Lit(new Color(0.44f, 0.48f, 0.40f));
                dark = Lit(new Color(0.24f, 0.30f, 0.24f));
                trim = Lit(new Color(0.28f, 0.62f, 0.30f));
                accentTint = new Color(0.42f, 0.86f, 0.42f);
                AddRuinShell(root, f, h, stone, dark, trim, variant);
                StandardMaterial3D moss = Lit(new Color(0.24f, 0.58f, 0.26f));
                for (int i = 0; i < 5; i++)
                {
                    float side = i % 2 == 0 ? -1.0f : 1.0f;
                    AddBox(
                        root,
                        $"Vine{i}",
                        new Vector3(side * f * (0.22f + ((i % 3) * 0.18f)), h * 0.28f, -f * 0.38f),
                        new Vector3(0.16f, h * (0.34f + ((i % 3) * 0.10f)), 0.10f),
                        moss);
                }

                for (int i = 0; i < 7; i++)
                {
                    float angle = (Mathf.Tau * i / 7.0f) + 0.3f;
                    float radius = f * (0.46f + ((i % 3) * 0.11f));
                    AddMesh(
                        root,
                        $"Foliage{i}",
                        new SphereMesh { Radius = 0.34f + ((i % 3) * 0.12f), Height = 0.9f, RadialSegments = 6, Rings = 3 },
                        moss,
                        new Vector3(Mathf.Cos(angle) * radius, 0.42f + ((i % 2) * 0.28f), Mathf.Sin(angle) * radius)).Scale = new Vector3(1.0f, 0.7f, 1.0f);
                }

                break;
            }

            case StructureKind.Mine:
            {
                stone = Lit(new Color(0.34f, 0.30f, 0.26f));
                dark = Lit(new Color(0.08f, 0.07f, 0.06f));
                trim = Lit(new Color(0.48f, 0.42f, 0.30f));
                AddMesh(
                    root,
                    "MineShaft",
                    new CylinderMesh { TopRadius = f * 0.52f, BottomRadius = f * 0.62f, Height = 0.10f, RadialSegments = 8, Rings = 1 },
                    dark,
                    new Vector3(0.0f, 0.06f, 0.0f));
                AddBox(root, "MineLegA", new Vector3(-f * 0.42f, h * 0.38f, 0.0f), new Vector3(0.22f, h * 0.76f, 0.24f), trim, new Vector3(0.0f, 0.0f, 11.0f));
                AddBox(root, "MineLegB", new Vector3(f * 0.42f, h * 0.38f, 0.0f), new Vector3(0.22f, h * 0.76f, 0.24f), trim, new Vector3(0.0f, 0.0f, -11.0f));
                AddBox(root, "MineBeam", new Vector3(0.0f, h * 0.74f, 0.0f), new Vector3(f * 1.05f, 0.20f, 0.30f), stone);
                AddMesh(
                    root,
                    "MineWheel",
                    new TorusMesh { InnerRadius = f * 0.18f, OuterRadius = f * 0.26f, Rings = 10, RingSegments = 4 },
                    dark,
                    new Vector3(0.0f, h * 0.86f, 0.0f),
                    new Vector3(90.0f, 0.0f, 0.0f));
                AddBox(root, "MineCart", new Vector3(f * 0.55f, 0.28f, f * 0.45f), new Vector3(0.9f, 0.55f, 0.7f), stone);
                AddBox(root, "MineRail", new Vector3(0.0f, 0.04f, f * 0.65f), new Vector3(0.18f, 0.05f, f * 1.0f), dark);
                break;
            }

            case StructureKind.Crater:
            {
                stone = Lit(look.Low.Lerp(new Color(0.34f, 0.30f, 0.28f), 0.4f));
                dark = Lit(new Color(0.08f, 0.07f, 0.07f));
                AddMesh(
                    root,
                    "CraterBowl",
                    new CylinderMesh { TopRadius = f * 0.72f, BottomRadius = f * 0.52f, Height = 0.10f, RadialSegments = 10, Rings = 1 },
                    dark,
                    new Vector3(0.0f, 0.06f, 0.0f));
                for (int i = 0; i < 9; i++)
                {
                    float angle = (Mathf.Tau * i / 9.0f) + 0.2f;
                    float radius = f * (0.72f + ((i % 3) * 0.09f));
                    AddMesh(
                        root,
                        $"CraterRock{i}",
                        new SphereMesh { Radius = 0.42f + ((i % 3) * 0.14f), Height = 0.85f, RadialSegments = 6, Rings = 3 },
                        i % 2 == 0 ? stone : dark,
                        new Vector3(Mathf.Cos(angle) * radius, 0.22f, Mathf.Sin(angle) * radius)).Scale = new Vector3(1.0f, 0.62f, 1.0f);
                }

                break;
            }

            case StructureKind.Wreckage:
            {
                stone = Lit(new Color(0.30f, 0.34f, 0.40f));
                dark = Lit(new Color(0.12f, 0.14f, 0.18f));
                trim = Unshaded(new Color(1.0f, 0.52f, 0.18f));
                for (int i = 0; i < 8; i++)
                {
                    float angle = (Mathf.Tau * i / 8.0f) + 0.5f;
                    float radius = f * (0.22f + ((i % 4) * 0.18f));
                    AddBox(
                        root,
                        $"WreckPanel{i}",
                        new Vector3(Mathf.Cos(angle) * radius, 0.20f + ((i % 2) * 0.18f), Mathf.Sin(angle) * radius),
                        new Vector3(1.2f + (i * 0.14f), 0.12f, 0.7f),
                        i % 3 == 0 ? trim : stone,
                        new Vector3(8.0f * i, Mathf.RadToDeg(angle), 13.0f * (i % 2)));
                }

                AddCylinder(root, "WreckStrut", new Vector3(0.0f, 0.55f, 0.0f), 0.08f, 0.12f, 1.1f, dark, new Vector3(0.0f, 0.0f, 62.0f), 6);
                break;
            }

            case StructureKind.Beacon:
            {
                stone = Lit(new Color(0.30f, 0.34f, 0.42f));
                dark = Lit(new Color(0.12f, 0.14f, 0.20f));
                trim = Unshaded(new Color(1.0f, 0.74f, 0.30f));
                AddCylinder(root, "BeaconMast", new Vector3(0.0f, h * 0.5f, 0.0f), 0.10f, 0.16f, h, stone, null, 6);
                for (int i = 0; i < 3; i++)
                {
                    AddBox(
                        root,
                        $"BeaconPanel{i}",
                        new Vector3(Mathf.Cos(i * 2.09f) * 0.45f, h * (0.34f + (i * 0.18f)), Mathf.Sin(i * 2.09f) * 0.45f),
                        new Vector3(0.62f, 0.42f, 0.12f),
                        dark,
                        new Vector3(0.0f, Mathf.RadToDeg(i * 2.09f), 0.0f));
                }

                MeshInstance3D lamp = AddMesh(
                    root,
                    "BeaconLamp",
                    new SphereMesh { Radius = 0.32f, Height = 0.64f, RadialSegments = 7, Rings = 3 },
                    trim,
                    new Vector3(0.0f, h + 0.12f, 0.0f));
                _blinkLights.Add(lamp);
                AddFeatureGlow(root, new Color(1.0f, 0.72f, 0.30f), 1.6f, 14.0f, new Vector3(0.0f, h, 0.0f));
                break;
            }

            case StructureKind.Temple:
            {
                stone = Lit(new Color(0.62f, 0.54f, 0.38f));
                dark = Lit(new Color(0.34f, 0.28f, 0.20f));
                trim = Lit(new Color(0.78f, 0.64f, 0.34f), 0.15f);
                AddBox(root, "TempleStep0", new Vector3(0.0f, 0.08f, 0.0f), new Vector3(f * 1.7f, 0.16f, f * 1.45f), stone);
                AddBox(root, "TempleStep1", new Vector3(0.0f, 0.26f, -f * 0.08f), new Vector3(f * 1.45f, 0.20f, f * 1.2f), stone);
                for (int i = 0; i < 6; i++)
                {
                    float angle = (Mathf.Tau * i / 6.0f) + 0.25f;
                    AddCylinder(
                        root,
                        $"TempleColumn{i}",
                        new Vector3(Mathf.Cos(angle) * f * 0.55f, h * 0.42f, Mathf.Sin(angle) * f * 0.55f),
                        0.18f,
                        0.24f,
                        h * 0.82f,
                        trim,
                        null,
                        7);
                }

                AddBox(root, "TempleRoof", new Vector3(0.0f, h * 0.88f, 0.0f), new Vector3(f * 1.35f, 0.28f, f * 1.2f), dark, new Vector3(0.0f, 0.0f, 4.0f));
                AddBox(root, "TempleAltar", new Vector3(0.0f, 0.62f, f * 0.18f), new Vector3(1.1f, 0.7f, 0.9f), stone);
                AddMesh(
                    root,
                    "TempleRelic",
                    new BoxMesh { Size = new Vector3(0.35f, 0.45f, 0.35f) },
                    Unshaded(new Color(0.95f, 0.78f, 0.32f)),
                    new Vector3(0.0f, 1.15f, f * 0.18f),
                    new Vector3(0.0f, 30.0f, 0.0f));
                break;
            }

            case StructureKind.Laboratory:
            {
                stone = Lit(new Color(0.70f, 0.74f, 0.78f));
                dark = Lit(new Color(0.28f, 0.34f, 0.42f));
                trim = Unshaded(new Color(0.30f, 0.92f, 1.0f));
                AddBox(root, "LabModuleA", new Vector3(-f * 0.28f, h * 0.26f, 0.0f), new Vector3(f * 0.85f, h * 0.52f, f * 0.9f), stone);
                AddBox(root, "LabModuleB", new Vector3(f * 0.38f, h * 0.18f, f * 0.18f), new Vector3(f * 0.55f, h * 0.36f, f * 0.62f), dark);
                AddCylinder(root, "LabTank", new Vector3(f * 0.42f, h * 0.45f, -f * 0.38f), f * 0.18f, f * 0.18f, h * 0.55f, trim, null, 7);
                AddCylinder(root, "LabAntenna", new Vector3(-f * 0.28f, h * 0.72f, 0.0f), 0.04f, 0.06f, h * 0.36f, trim, null, 5);
                MeshInstance3D labBlink = AddMesh(
                    root,
                    "LabBlink",
                    new SphereMesh { Radius = 0.14f, Height = 0.28f, RadialSegments = 5, Rings = 2 },
                    trim,
                    new Vector3(-f * 0.28f, h * 0.92f, 0.0f));
                _blinkLights.Add(labBlink);
                break;
            }

            case StructureKind.Outpost:
            {
                stone = Lit(new Color(0.36f, 0.38f, 0.31f));
                dark = Lit(new Color(0.18f, 0.20f, 0.16f));
                trim = Unshaded(new Color(1.0f, 0.48f, 0.22f));
                AddBox(root, "OutpostBunker", new Vector3(0.0f, h * 0.22f, 0.0f), new Vector3(f * 1.1f, h * 0.44f, f * 0.9f), stone);
                AddBox(root, "OutpostTower", new Vector3(f * 0.45f, h * 0.62f, -f * 0.18f), new Vector3(0.48f, h * 0.9f, 0.48f), dark);
                AddBox(root, "OutpostDeck", new Vector3(f * 0.45f, h * 0.86f, -f * 0.18f), new Vector3(1.0f, 0.16f, 1.0f), stone);
                AddCylinder(root, "OutpostAntenna", new Vector3(f * 0.45f, h * 1.02f, -f * 0.18f), 0.035f, 0.05f, h * 0.34f, trim, null, 5);
                AddBox(root, "OutpostBarrier", new Vector3(-f * 0.18f, 0.32f, f * 0.72f), new Vector3(f * 0.8f, 0.22f, 0.22f), dark, new Vector3(0.0f, 0.0f, 7.0f));
                break;
            }

            case StructureKind.Vault:
            {
                stone = Lit(new Color(0.26f, 0.30f, 0.36f));
                dark = Lit(new Color(0.08f, 0.10f, 0.14f));
                trim = Unshaded(new Color(0.42f, 0.90f, 1.0f));
                AddBox(root, "VaultBody", new Vector3(0.0f, h * 0.32f, 0.0f), new Vector3(f * 1.15f, h * 0.64f, f * 0.8f), stone);
                AddBox(root, "VaultDoor", new Vector3(0.0f, h * 0.30f, f * 0.42f), new Vector3(f * 0.55f, h * 0.46f, 0.16f), dark);
                AddBox(root, "VaultFrameL", new Vector3(-f * 0.34f, h * 0.32f, f * 0.45f), new Vector3(0.18f, h * 0.60f, 0.24f), trim);
                AddBox(root, "VaultFrameR", new Vector3(f * 0.34f, h * 0.32f, f * 0.45f), new Vector3(0.18f, h * 0.60f, 0.24f), trim);
                AddBox(root, "VaultLamp", new Vector3(0.0f, h * 0.58f, f * 0.50f), new Vector3(0.28f, 0.12f, 0.06f), trim);
                break;
            }

            default:
            {
                AddRuinShell(root, f, h, stone, dark, trim, variant);
                break;
            }
        }
    }

    private void BuildSettlementFeature(Node3D root, SurfaceFeature feature, SurfaceLook look)
    {
        float f = (float)feature.FootprintMeters;
        float h = Mathf.Clamp((float)feature.HeightMeters, 3.0f, 11.0f);
        int variant = feature.VisualVariant;
        SettlementKind kind = feature.Settlement?.Kind ?? SettlementKind.RuinedSettlement;

        switch (kind)
        {
            case SettlementKind.Tribal:
            {
                Material hut = Lit(new Color(0.46f, 0.36f, 0.24f));
                Material roof = Lit(new Color(0.58f, 0.44f, 0.24f));
                Material rope = Lit(new Color(0.70f, 0.62f, 0.42f));
                Material fire = Unshaded(new Color(1.0f, 0.58f, 0.18f));
                for (int i = 0; i < 3; i++)
                {
                    float angle = (Mathf.Tau * i / 3.0f) + 0.35f;
                    Vector3 position = new(Mathf.Cos(angle) * f * 0.58f, 0.0f, Mathf.Sin(angle) * f * 0.58f);
                    AddCylinder(root, $"HutBody{i}", position + new Vector3(0.0f, 0.85f, 0.0f), f * 0.30f, f * 0.34f, 1.7f, hut, null, 7);
                    AddMesh(
                        root,
                        $"HutRoof{i}",
                        new CylinderMesh { TopRadius = 0.04f, BottomRadius = f * 0.42f, Height = 1.25f, RadialSegments = 7, Rings = 1 },
                        roof,
                        position + new Vector3(0.0f, 2.32f, 0.0f));
                }

                AddCylinder(root, "Totem", new Vector3(0.0f, 1.35f, -f * 0.25f), 0.10f, 0.14f, 2.7f, rope, null, 5);
                AddMesh(
                    root,
                    "TotemHead",
                    new SphereMesh { Radius = 0.30f, Height = 0.52f, RadialSegments = 6, Rings = 3 },
                    roof,
                    new Vector3(0.0f, 2.8f, -f * 0.25f));
                MeshInstance3D flame = AddMesh(
                    root,
                    "CampFire",
                    new SphereMesh { Radius = 0.26f, Height = 0.56f, RadialSegments = 6, Rings = 3 },
                    fire,
                    new Vector3(0.0f, 0.30f, 0.0f));
                _pulseLights.Add((flame, 0.5f));
                AddFeatureGlow(root, new Color(1.0f, 0.58f, 0.18f), 1.1f, 10.0f, new Vector3(0.0f, 0.5f, 0.0f));
                break;
            }

            case SettlementKind.DomeHabitat:
            {
                Material baseMaterial = Lit(new Color(0.34f, 0.38f, 0.46f));
                Material glass = GlassMaterial(new Color(0.22f, 0.66f, 0.90f));
                Material trim = Unshaded(new Color(0.52f, 0.96f, 1.0f));
                for (int i = 0; i < 2; i++)
                {
                    float angle = i * Mathf.Pi;
                    Vector3 position = new(Mathf.Cos(angle) * f * 0.38f, 0.0f, Mathf.Sin(angle) * f * 0.38f);
                    AddCylinder(root, $"DomeBase{i}", position + new Vector3(0.0f, 0.22f, 0.0f), f * 0.5f, f * 0.55f, 0.44f, baseMaterial, null, 8);
                    MeshInstance3D dome = AddMesh(
                        root,
                        $"DomeGlass{i}",
                        new SphereMesh { Radius = f * 0.48f, Height = f * 0.95f, RadialSegments = 10, Rings = 5 },
                        glass,
                        position + new Vector3(0.0f, 0.44f, 0.0f));
                    dome.Scale = new Vector3(1.0f, 0.72f, 1.0f);
                    AddCylinder(root, $"DomeConnector{i}", position + new Vector3(0.0f, 0.46f, 0.0f), 0.16f, 0.16f, f * 0.7f, trim, null, 5);
                }

                AddBox(root, "DomeSolarA", new Vector3(-f * 0.62f, 0.55f, f * 0.18f), new Vector3(1.6f, 0.08f, 0.9f), trim, new Vector3(0.0f, 0.0f, -28.0f));
                AddBox(root, "DomeSolarB", new Vector3(f * 0.62f, 0.55f, -f * 0.18f), new Vector3(1.6f, 0.08f, 0.9f), trim, new Vector3(0.0f, 0.0f, 28.0f));
                AddFeatureGlow(root, new Color(0.44f, 0.92f, 1.0f), 1.2f, 13.0f, new Vector3(0.0f, 0.8f, 0.0f));
                break;
            }

            case SettlementKind.RuinedSettlement:
            {
                Material stone = Lit(new Color(0.34f, 0.32f, 0.30f));
                Material dark = Lit(new Color(0.16f, 0.15f, 0.14f));
                Material glass = Unshaded(new Color(0.52f, 0.66f, 0.72f));
                for (int i = 0; i < 5; i++)
                {
                    float angle = (Mathf.Tau * i / 5.0f) + 0.2f;
                    float radius = f * (0.25f + ((i % 3) * 0.19f));
                    float height = 1.8f + ((i % 4) * 1.15f);
                    AddBox(
                        root,
                        $"GhostTower{i}",
                        new Vector3(Mathf.Cos(angle) * radius, height * 0.5f, Mathf.Sin(angle) * radius),
                        new Vector3(0.9f + ((i % 2) * 0.35f), height, 0.9f),
                        i % 2 == 0 ? stone : dark,
                        new Vector3(0.0f, Mathf.RadToDeg(angle), (i % 3) * 7.0f));
                    AddBox(
                        root,
                        $"GhostWindow{i}",
                        new Vector3(Mathf.Cos(angle) * radius, height * 0.66f, Mathf.Sin(angle) * radius),
                        new Vector3(0.34f, 0.24f, 0.05f),
                        glass,
                        new Vector3(0.0f, Mathf.RadToDeg(angle), 0.0f));
                }

                for (int i = 0; i < 6; i++)
                {
                    float angle = (Mathf.Tau * i / 6.0f) + 0.9f;
                    AddMesh(
                        root,
                        $"GhostRubble{i}",
                        new SphereMesh { Radius = 0.30f + ((i % 3) * 0.10f), Height = 0.6f, RadialSegments = 5, Rings = 2 },
                        stone,
                        new Vector3(Mathf.Cos(angle) * f * 0.7f, 0.18f, Mathf.Sin(angle) * f * 0.7f)).Scale = new Vector3(1.0f, 0.6f, 1.0f);
                }

                break;
            }

            case SettlementKind.FloatingCity:
            {
                Material platform = Lit(new Color(0.34f, 0.38f, 0.46f));
                Material glow = Unshaded(new Color(0.44f, 0.90f, 1.0f));
                AddCylinder(root, "FloatPlatform", new Vector3(0.0f, h * 0.7f, 0.0f), f * 0.72f, f * 0.60f, 0.45f, platform, null, 10);
                for (int i = 0; i < 3; i++)
                {
                    float angle = (Mathf.Tau * i / 3.0f) + 0.4f;
                    AddBox(
                        root,
                        $"FloatTower{i}",
                        new Vector3(Mathf.Cos(angle) * f * 0.32f, h * 0.7f + 1.1f, Mathf.Sin(angle) * f * 0.32f),
                        new Vector3(0.8f, 2.2f, 0.8f),
                        platform);
                    AddMesh(
                        root,
                        $"FloatGlow{i}",
                        new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 6, Rings = 2 },
                        glow,
                        new Vector3(Mathf.Cos(angle) * f * 0.32f, h * 0.7f + 2.3f, Mathf.Sin(angle) * f * 0.32f));
                }

                AddCylinder(root, "FloatBeam", new Vector3(0.0f, h * 0.35f, 0.0f), 0.22f, 0.30f, h * 0.7f, glow, null, 6);
                break;
            }

            default:
            {
                Material tower = Lit(new Color(0.42f, 0.46f, 0.54f));
                Material dark = Lit(new Color(0.20f, 0.24f, 0.30f));
                Material windows = Unshaded(new Color(0.52f, 0.94f, 1.0f));
                int towers = kind == SettlementKind.SpacerMegacity ? 5 : 4;
                for (int i = 0; i < towers; i++)
                {
                    float angle = (Mathf.Tau * i / towers) + (variant * 0.18f);
                    float radius = f * (0.20f + ((i % 3) * 0.16f));
                    float height = h * (0.46f + ((i % 3) * 0.18f)) + 1.2f;
                    AddBuildTower(
                        root,
                        $"CityTower{i}",
                        new Vector3(Mathf.Cos(angle) * radius, 0.0f, Mathf.Sin(angle) * radius),
                        new Vector3(1.0f + ((i % 2) * 0.35f), height, 1.0f + ((i % 2) * 0.35f)),
                        i % 2 == 0 ? tower : dark,
                        windows,
                        2 + (i % 3));
                }

                AddCylinder(root, "CityAntenna", new Vector3(0.0f, h * 0.62f, 0.0f), 0.05f, 0.08f, h * 0.55f, windows, null, 5);
                AddBox(root, "CityPad", new Vector3(f * 0.62f, 0.12f, -f * 0.55f), new Vector3(f * 0.9f, 0.14f, f * 0.6f), dark);
                AddFeatureGlow(root, new Color(0.46f, 0.92f, 1.0f), 1.0f, 12.0f, new Vector3(0.0f, h * 0.5f, 0.0f));
                break;
            }
        }
    }

    /// <summary>
    /// Общая низкополигональная оболочка руины: три стены, колонны, капители и арка.
    /// </summary>
    private static void AddRuinShell(
        Node3D root,
        float footprint,
        float height,
        Material stone,
        Material dark,
        Material trim,
        int variant)
    {
        float f = footprint;
        float h = height;
        AddBox(root, "RuinWallLeft", new Vector3(-f * 0.40f, h * 0.24f, -f * 0.55f), new Vector3(f * 0.58f, h * 0.48f, 0.35f), stone);
        AddBox(root, "RuinWallRight", new Vector3(f * 0.40f, h * 0.20f, -f * 0.55f), new Vector3(f * 0.58f, h * 0.40f, 0.35f), stone);
        AddBox(root, "RuinWallB", new Vector3(f * 0.55f, h * 0.24f, 0.0f), new Vector3(0.35f, h * 0.48f, f * 1.18f), stone);
        AddBox(root, "RuinWallC", new Vector3(-f * 0.52f, h * 0.18f, f * 0.26f), new Vector3(0.35f, h * 0.36f, f * 0.92f), dark);

        int columns = 3 + (variant % 3);
        for (int i = 0; i < columns; i++)
        {
            float angle = (Mathf.Tau * i / columns) + (variant * 0.31f);
            var position = new Vector3(Mathf.Cos(angle) * f * 0.64f, h * 0.40f, Mathf.Sin(angle) * f * 0.64f);
            AddCylinder(root, $"RuinColumn{i}", position, 0.16f, 0.22f, h * 0.80f, stone, null, 6);
            AddBox(root, $"RuinCapital{i}", position + new Vector3(0.0f, h * 0.42f, 0.0f), new Vector3(0.56f, 0.18f, 0.56f), trim);
        }

        AddBox(root, "RuinArchTop", new Vector3(0.0f, h * 0.72f, -f * 0.55f), new Vector3(f * 1.0f, 0.22f, 0.42f), dark);
        AddBox(root, "RuinArchLeft", new Vector3(-f * 0.44f, h * 0.36f, -f * 0.55f), new Vector3(0.28f, h * 0.72f, 0.42f), stone);
        AddBox(root, "RuinArchRight", new Vector3(f * 0.44f, h * 0.36f, -f * 0.55f), new Vector3(0.28f, h * 0.72f, 0.42f), stone);
    }

    private static void AddBuildTower(
        Node3D root,
        string name,
        Vector3 basePosition,
        Vector3 size,
        Material body,
        Material windows,
        int floors)
    {
        AddBox(root, name, basePosition + new Vector3(0.0f, size.Y * 0.5f, 0.0f), size, body);
        for (int i = 0; i < floors; i++)
        {
            float y = 0.55f + ((size.Y - 1.0f) * i / Mathf.Max(1, floors));
            AddBox(
                root,
                name + "Win" + i,
                basePosition + new Vector3(0.0f, y, (size.Z * 0.5f) + 0.02f),
                new Vector3(size.X * 0.62f, 0.14f, 0.04f),
                windows);
        }
    }

    private MeshInstance3D AddFeatureMarker(Node3D root, SurfaceFeature feature, Material material)
    {
        float f = (float)feature.FootprintMeters;
        float markerHeight = Mathf.Max(3.5f, (float)feature.MarkerHeightMeters);
        AddMesh(
            root,
            "FeatureRing",
            new TorusMesh { InnerRadius = f + 0.55f, OuterRadius = f + 0.76f, Rings = 14, RingSegments = 4 },
            material,
            new Vector3(0.0f, 0.06f, 0.0f));
        AddCylinder(root, "FeaturePole", new Vector3(0.0f, markerHeight * 0.5f, 0.0f), 0.035f, 0.045f, markerHeight, material, null, 5);
        MeshInstance3D marker = AddMesh(
            root,
            "FeatureMarker",
            new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 6, Rings = 3 },
            material,
            new Vector3(0.0f, markerHeight, 0.0f));
        _featureMarkers.Add((marker, (float)feature.X * 0.07f));
        return marker;
    }

    private void AddFeatureGlow(Node3D root, Color color, float energy, float range, Vector3 position)
    {
        if (_lowSpec)
        {
            return;
        }

        root.AddChild(new OmniLight3D
        {
            Name = "FeatureGlow",
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
            OmniAttenuation = 1.5f,
            Position = position,
            ShadowEnabled = false,
        });
    }

    private static StandardMaterial3D GlassMaterial(Color color) => new()
    {
        AlbedoColor = new Color(color.R, color.G, color.B, 0.72f),
        Roughness = 0.30f,
        Metallic = 0.15f,
        MetallicSpecular = 0.4f,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        EmissionEnabled = true,
        Emission = color,
        EmissionEnergyMultiplier = 0.85f,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
    };

    private void BuildStepPuffs(SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        var puffRoot = new Node3D { Name = "StepPuffs" };
        _builtRoot.AddChild(puffRoot);
        _puffs.Clear();
        _puffIndex = 0;
        int pool = _lowSpec ? 4 : StepPuffPoolSize;
        for (int i = 0; i < pool; i++)
        {
            var node = new MeshInstance3D
            {
                Name = $"StepPuff{i}",
                Mesh = new SphereMesh { Radius = 0.5f, Height = 1.0f, RadialSegments = 5, Rings = 2 },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            puffRoot.AddChild(node);
            _puffs.Add(new StepPuff { Node = node });
        }

        _puffMaterials.Clear();
        foreach (SurfaceGroundKind kind in Enum.GetValues<SurfaceGroundKind>())
        {
            _puffMaterials[kind] = Unshaded(PuffColor(kind, look));
        }
    }

    /// <summary>Цвет пыли/брызг/искр для грунта: берётся из палитры биома, а не из констант.</summary>
    private static Color PuffColor(SurfaceGroundKind kind, SurfaceLook look) => kind switch
    {
        SurfaceGroundKind.Sand => look.High.Lerp(new Color(0.85f, 0.76f, 0.52f), 0.55f),
        SurfaceGroundKind.Ice => new Color(0.86f, 0.94f, 1.0f),
        SurfaceGroundKind.Grass => look.Mid.Lerp(new Color(0.45f, 0.78f, 0.36f), 0.45f),
        SurfaceGroundKind.Water => look.Low.Lerp(new Color(0.82f, 0.92f, 1.0f), 0.60f),
        SurfaceGroundKind.Metal => new Color(1.0f, 0.82f, 0.42f),
        SurfaceGroundKind.Lava => look.Emissive.Lightened(0.35f),
        SurfaceGroundKind.Acid => look.Emissive.Lightened(0.15f),
        _ => look.High.Lerp(new Color(0.62f, 0.58f, 0.54f), 0.55f),
    };

    private void SpawnStepPuff(
        double x,
        double y,
        double z,
        double facingYaw,
        SurfaceGroundKind ground,
        int variant,
        bool sprinting)
    {
        if (_puffs.Count == 0 || !_puffMaterials.TryGetValue(ground, out StandardMaterial3D? material))
        {
            return;
        }

        StepPuff puff = _puffs[_puffIndex % _puffs.Count];
        _puffIndex++;
        // Разлёт — назад-вбок от носка: пыль уходит за идущим, брызги/искры взлетают выше.
        float side = (variant % 2 == 0) ? 1.0f : -1.0f;
        Vector3 back = new(-Mathf.Sin((float)facingYaw), 0.0f, -Mathf.Cos((float)facingYaw));
        Vector3 lateral = new(Mathf.Cos((float)facingYaw), 0.0f, -Mathf.Sin((float)facingYaw));
        bool splash = SurfaceGroundModel.IsSplash(ground);
        float spread = (float)SurfaceGroundModel.LoudnessFactor(ground);
        float drift = (sprinting ? 0.42f : 0.26f) * spread;
        puff.Origin = new Vector3((float)x, (float)y + 0.04f, (float)z) + (back * 0.18f);
        puff.Drift = (back * drift) + (lateral * (0.12f * side)) + (Vector3.Up * (splash ? 0.9f : 0.18f));
        puff.Scale = (sprinting ? 0.20f : 0.15f) * (splash ? 0.85f : 1.0f) * (0.85f + (0.1f * variant));
        puff.Life = StepPuffSeconds;
        puff.Node.MaterialOverride = material;
        puff.Node.Position = puff.Origin;
        puff.Node.Scale = Vector3.One * puff.Scale;
        puff.Node.Visible = true;
    }

    private void BuildPlayerRig()
    {
        if (_builtRoot is null)
        {
            return;
        }

        var root = new Node3D { Name = "Kolobok", Visible = false };
        _builtRoot.AddChild(root);
        _playerRoot = root;

        var rig = new PlayerRig { Root = root };
        var torso = new Node3D { Name = "Torso" };
        root.AddChild(torso);
        rig.Torso = torso;

        Color suit = new(1.0f, 0.58f, 0.20f);
        Color suitDark = new(0.72f, 0.33f, 0.10f);
        Color suitLight = new(1.0f, 0.78f, 0.45f);
        Color accent = new(0.15f, 0.89f, 1.0f);
        Color visor = new(0.03f, 0.065f, 0.16f);
        Color boot = new(0.09f, 0.12f, 0.22f);
        Color glove = new(0.90f, 0.86f, 0.74f);

        AddMesh(torso, "Body", new SphereMesh { Radius = 0.34f, Height = 0.68f, RadialSegments = 10, Rings = 5 }, Lit(suit), new Vector3(0.0f, 0.64f, 0.0f));
        AddMesh(torso, "Belt", new TorusMesh { InnerRadius = 0.30f, OuterRadius = 0.355f, Rings = 10, RingSegments = 5 }, Lit(suitDark), new Vector3(0.0f, 0.42f, 0.0f));
        AddBox(torso, "Badge", new Vector3(0.0f, 0.74f, 0.33f), new Vector3(0.13f, 0.08f, 0.05f), Unshaded(accent));
        AddBox(torso, "Visor", new Vector3(0.0f, 0.68f, 0.275f), new Vector3(0.36f, 0.19f, 0.11f), Unshaded(visor));
        AddBox(torso, "Glint", new Vector3(-0.08f, 0.735f, 0.335f), new Vector3(0.10f, 0.05f, 0.02f), Unshaded(accent));
        AddBox(torso, "Glint2", new Vector3(0.03f, 0.72f, 0.335f), new Vector3(0.04f, 0.03f, 0.02f), Unshaded(new Color(0.93f, 0.97f, 1.0f)));
        AddBox(torso, "Backpack", new Vector3(0.0f, 0.66f, -0.35f), new Vector3(0.26f, 0.30f, 0.16f), Lit(new Color(0.55f, 0.63f, 0.80f)));
        AddBox(torso, "PackLamp", new Vector3(-0.08f, 0.66f, -0.438f), new Vector3(0.05f, 0.09f, 0.02f), Unshaded(accent));
        AddCylinder(torso, "Antenna", new Vector3(0.11f, 1.0f, -0.05f), 0.014f, 0.014f, 0.20f, Lit(new Color(0.30f, 0.38f, 0.55f)), null, 5);
        rig.AntennaLight = AddMesh(torso, "AntennaLight", new SphereMesh { Radius = 0.045f, Height = 0.09f, RadialSegments = 6, Rings = 3 }, Unshaded(new Color(1.0f, 0.30f, 0.28f)), new Vector3(0.11f, 1.12f, -0.05f));

        rig.ArmL = new Node3D { Name = "ArmL", Position = new Vector3(-0.34f, 0.76f, 0.0f) };
        torso.AddChild(rig.ArmL);
        AddCapsule(rig.ArmL, "ArmMesh", new Vector3(0.0f, -0.15f, 0.0f), 0.07f, 0.34f, Lit(suitDark));
        AddMesh(rig.ArmL, "Glove", new SphereMesh { Radius = 0.078f, Height = 0.156f, RadialSegments = 6, Rings = 3 }, Lit(glove), new Vector3(0.0f, -0.33f, 0.0f));

        rig.ArmR = new Node3D { Name = "ArmR", Position = new Vector3(0.34f, 0.76f, 0.0f) };
        torso.AddChild(rig.ArmR);
        AddCapsule(rig.ArmR, "ArmMesh", new Vector3(0.0f, -0.15f, 0.0f), 0.07f, 0.34f, Lit(suit));
        AddMesh(rig.ArmR, "Glove", new SphereMesh { Radius = 0.078f, Height = 0.156f, RadialSegments = 6, Rings = 3 }, Lit(glove), new Vector3(0.0f, -0.33f, 0.0f));

        rig.LegL = new Node3D { Name = "LegL", Position = new Vector3(-0.145f, 0.34f, 0.0f) };
        torso.AddChild(rig.LegL);
        AddCapsule(rig.LegL, "LegMesh", new Vector3(0.0f, -0.16f, 0.0f), 0.085f, 0.36f, Lit(suitDark));
        AddBox(rig.LegL, "Boot", new Vector3(0.0f, -0.305f, 0.05f), new Vector3(0.18f, 0.10f, 0.28f), Lit(boot));

        rig.LegR = new Node3D { Name = "LegR", Position = new Vector3(0.145f, 0.34f, 0.0f) };
        torso.AddChild(rig.LegR);
        AddCapsule(rig.LegR, "LegMesh", new Vector3(0.0f, -0.16f, 0.0f), 0.085f, 0.36f, Lit(suit));
        AddBox(rig.LegR, "Boot", new Vector3(0.0f, -0.305f, 0.05f), new Vector3(0.18f, 0.10f, 0.28f), Lit(boot));

        _playerRig = rig;
        ApplyPlayerAppearance(force: true);
    }

    /// <summary>
    /// Применяет сохранённый профиль пилота (<see cref="PlayerProfileStore.Current"/>) к колобку
    /// прогулки по поверхности планеты; без изменения профиля модель не пересобирается.
    /// </summary>
    /// <param name="force">Пересобрать модель даже при том же номере версии профиля.</param>
    private void ApplyPlayerAppearance(bool force = false)
    {
        if (_playerRig is null || _playerRig.Torso is null || _playerRig.ArmL is null || _playerRig.ArmR is null
            || _playerRig.LegL is null || _playerRig.LegR is null)
        {
            return;
        }

        PlayerProfileStore.EnsureLoaded();
        int revision = PlayerProfileStore.Revision;
        if (!force && revision == _playerLookRevision)
        {
            return;
        }

        var parts = new PilotRigParts
        {
            Torso = _playerRig.Torso,
            ArmL = _playerRig.ArmL,
            ArmR = _playerRig.ArmR,
            LegL = _playerRig.LegL,
            LegR = _playerRig.LegR,
        };
        PilotAppearance appearance = PlayerProfileStore.Current;
        _playerRig.AntennaLight = PilotRigAppearance.Apply(parts, appearance, _lowSpec);
        _playerLookRevision = revision;
    }

    private void OnPlayerProfileChanged()
    {
        ApplyPlayerAppearance(force: true);
        if (_playerRig is not null)
        {
            PosePlayer(true, 0.0f);
        }
    }

    private void PosePlayer(bool grounded, float verticalVelocity)
    {
        if (_playerRig is null)
        {
            return;
        }

        PlayerRig rig = _playerRig;
        float time = _animTime;
        if (!grounded)
        {
            float fall = Mathf.Clamp(-verticalVelocity / 6.0f, 0.0f, 1.0f);
            rig.LegL.Rotation = new Vector3(Mathf.Lerp(0.55f, -0.18f, fall), 0.0f, 0.0f);
            rig.LegR.Rotation = new Vector3(Mathf.Lerp(-0.35f, 0.22f, fall), 0.0f, 0.0f);
            rig.ArmL.Rotation = new Vector3(Mathf.Lerp(-2.30f, -1.25f, fall), 0.0f, -0.55f + (0.30f * fall));
            rig.ArmR.Rotation = new Vector3(Mathf.Lerp(-2.30f, -1.25f, fall), 0.0f, 0.55f - (0.30f * fall));
            rig.Torso.Position = new Vector3(0.0f, 0.02f, 0.0f);
            rig.Torso.Rotation = new Vector3(-0.06f + (0.14f * fall), 0.0f, 0.0f);
        }
        else if (_moveBlend > 0.03f)
        {
            float m = Mathf.Clamp(_moveBlend, 0.0f, 1.25f);
            float s = Mathf.Sin(_walkPhase);
            float c = Mathf.Cos(_walkPhase);
            rig.LegL.Rotation = new Vector3(s * 0.66f * m, 0.0f, 0.0f);
            rig.LegR.Rotation = new Vector3(-s * 0.66f * m, 0.0f, 0.0f);
            rig.ArmL.Rotation = new Vector3(-s * 0.58f * m, 0.0f, -0.20f);
            rig.ArmR.Rotation = new Vector3(s * 0.58f * m, 0.0f, 0.20f);
            rig.Torso.Position = new Vector3(0.0f, 0.035f * Mathf.Abs(c) * m, 0.0f);
            float lean = (0.11f + (0.04f * Mathf.Max(0.0f, m - 1.0f))) * Mathf.Min(1.0f, m);
            rig.Torso.Rotation = new Vector3(lean, 0.0f, s * 0.055f * m);
        }
        else
        {
            float bob = 0.035f * Mathf.Sin(time * 2.4f);
            float sway = Mathf.Sin(time * 2.0f);
            rig.LegL.Rotation = Vector3.Zero;
            rig.LegR.Rotation = Vector3.Zero;
            rig.ArmL.Rotation = new Vector3(sway * 0.10f, 0.0f, -0.20f - (0.04f * Mathf.Sin(time * 1.9f)));
            rig.ArmR.Rotation = new Vector3(-sway * 0.10f, 0.0f, 0.20f + (0.04f * Mathf.Sin(time * 1.9f)));
            rig.Torso.Position = new Vector3(0.0f, bob, 0.0f);
            rig.Torso.Rotation = new Vector3(0.015f * sway, 0.06f * Mathf.Sin(time * 0.9f), 0.02f * sway);
        }

        bool lightOn = Mathf.Sin(time * 6.5f) > -0.25f;
        rig.AntennaLight.Scale = lightOn ? Vector3.One : new Vector3(1.0f, 0.35f, 1.0f);

        if (_crouchBlend > 0.01f)
        {
            // Присед: корпус ниже, ноги короче (шаг мелкий), руки чуть вперёд — «крадётся».
            float c = Mathf.Clamp(_crouchBlend, 0.0f, 1.0f);
            rig.Torso.Position -= new Vector3(0.0f, 0.16f * c, 0.0f);
            rig.Torso.Rotation = new Vector3(rig.Torso.Rotation.X + (0.16f * c), rig.Torso.Rotation.Y, rig.Torso.Rotation.Z);
            rig.LegL.Scale = new Vector3(1.0f, 1.0f - (0.38f * c), 1.0f);
            rig.LegR.Scale = rig.LegL.Scale;
            rig.ArmL.Rotation = new Vector3(rig.ArmL.Rotation.X - (0.22f * c), rig.ArmL.Rotation.Y, rig.ArmL.Rotation.Z);
            rig.ArmR.Rotation = new Vector3(rig.ArmR.Rotation.X - (0.22f * c), rig.ArmR.Rotation.Y, rig.ArmR.Rotation.Z);
        }
        else
        {
            rig.LegL.Scale = Vector3.One;
            rig.LegR.Scale = Vector3.One;
        }
    }

    // ----------------------------------------------------------------------------------------
    // Мелкие помощники материалов и примитивов
    // ----------------------------------------------------------------------------------------

    private void AddCrystalShard(Node3D parent, Material material, Vector3 position, float height, Vector3 rotationDegrees)
    {
        AddMesh(
            parent,
            "Shard",
            new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.22f, Height = height, RadialSegments = 6, Rings = 1 },
            material,
            position,
            rotationDegrees);
    }

    private static StandardMaterial3D CrystalMaterial(Color color, Color emission)
        => new()
        {
            AlbedoColor = color.Lerp(Colors.White, 0.24f),
            Roughness = 0.2f,
            Metallic = 0.1f,
            MetallicSpecular = 0.5f,
            EmissionEnabled = true,
            Emission = emission.Lerp(Colors.White, 0.10f),
            EmissionEnergyMultiplier = 1.5f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };

    private static StandardMaterial3D Lit(Color color, float emission = 0.0f)
    {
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

        return material;
    }

    private static StandardMaterial3D Unshaded(Color color) => new()
    {
        AlbedoColor = color,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    private static MeshInstance3D AddMesh(
        Node3D parent,
        string name,
        Mesh mesh,
        Material material,
        Vector3 position,
        Vector3? rotationDegrees = null)
    {
        var instance = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (rotationDegrees.HasValue)
        {
            instance.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(instance);
        return instance;
    }

    private static MeshInstance3D AddBox(
        Node3D parent,
        string name,
        Vector3 position,
        Vector3 size,
        Material material,
        Vector3? rotationDegrees = null)
        => AddMesh(parent, name, new BoxMesh { Size = size }, material, position, rotationDegrees);

    private static MeshInstance3D AddCylinder(
        Node3D parent,
        string name,
        Vector3 position,
        float topRadius,
        float bottomRadius,
        float height,
        Material material,
        Vector3? rotationDegrees = null,
        int segments = 8)
        => AddMesh(
            parent,
            name,
            new CylinderMesh { TopRadius = topRadius, BottomRadius = bottomRadius, Height = height, RadialSegments = segments, Rings = 1 },
            material,
            position,
            rotationDegrees);

    private static MeshInstance3D AddCapsule(
        Node3D parent,
        string name,
        Vector3 position,
        float radius,
        float height,
        Material material,
        int segments = 6)
        => AddMesh(
            parent,
            name,
            new CapsuleMesh { Radius = radius, Height = height, RadialSegments = segments, Rings = 2 },
            material,
            position);
}
