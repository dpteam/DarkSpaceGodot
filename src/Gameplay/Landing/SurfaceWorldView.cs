using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Surface;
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
    private const float PlayerCameraDistance = 3.3f;
    private const float PlayerCameraMinDistance = 0.85f;
    private const float PlayerCameraShoulder = 0.34f;
    private const float PlayerWalkBlendSpeed = 3.4f;
    private const int TerrainSegments = 60;
    private const int TerrainSegmentsLowSpec = 34;
    private const float TerrainNormalEpsilon = 1.2f;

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

    private Node3D? _builtRoot;
    private SurfaceLayout? _layout;
    private SurfaceAnchor? _anchor;
    private Godot.Environment? _environment;
    private readonly List<MeshInstance3D> _blinkLights = new();
    private readonly List<(MeshInstance3D Node, float Phase)> _pulseLights = new();
    private readonly Dictionary<string, PoiNode> _poiNodes = new(StringComparer.Ordinal);
    private Node3D? _playerRoot;
    private PlayerRig? _playerRig;
    private int _playerLookRevision = -1;
    private float _walkPhase;
    private float _moveBlend;
    private float _animTime;
    private bool _lowSpec;
    private Vector3 _sunDirection = new(0.45f, 0.55f, -0.65f);
    private Color _crystalColor = new(0.45f, 0.92f, 1.0f);
    private float _cameraDistance = PlayerCameraDistance;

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
    public void Build(SurfaceLayout layout, PlanetData planet, bool lowSpec, SurfaceAnchor? anchor = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(planet);
        _layout = layout;
        _anchor = anchor;
        _lowSpec = lowSpec;

        if (_builtRoot != null && IsInstanceValid(_builtRoot))
        {
            RemoveChild(_builtRoot);
            _builtRoot.QueueFree();
        }

        _blinkLights.Clear();
        _pulseLights.Clear();
        _poiNodes.Clear();
        _playerRoot = null;
        _playerRig = null;
        _walkPhase = 0f;
        _moveBlend = 0f;

        _builtRoot = new Node3D { Name = "SurfaceScenery" };
        AddChild(_builtRoot);

        PlanetVisuals.Palette palette = PlanetVisuals.For(planet.Type);
        SurfaceLook look = LookFor(planet.Type, palette);
        _crystalColor = look.Accent;
        _sunDirection = SunDirectionFor(layout.SiteSeed);
        _environment = BuildEnvironment(layout, planet, look);

        BuildSun(look);
        BuildTerrain(layout, look);
        BuildLiquid(layout, palette);
        BuildPad(look);
        BuildShip(layout);
        BuildPoints(layout, look);
        BuildPlayerRig();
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
        _blinkLights.Clear();
        _pulseLights.Clear();
        _poiNodes.Clear();
        _playerRoot = null;
        _playerRig = null;
    }

    /// <summary>Показывает/прячет модель колобка (в кокпите скрыта, в прогулке видна).</summary>
    /// <param name="visible">Видимость.</param>
    public void SetPlayerVisible(bool visible)
    {
        if (_playerRoot != null && IsInstanceValid(_playerRoot))
        {
            _playerRoot.Visible = visible;
        }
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
    public void UpdatePlayer(
        double x,
        double y,
        double z,
        double facingYaw,
        double horizontalSpeed,
        bool grounded,
        double verticalVelocity,
        double deltaSeconds)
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
        PosePlayer(grounded, (float)verticalVelocity);
    }

    /// <summary>Анимирует огни корабля, маяка и кристаллов от модельного времени.</summary>
    /// <param name="simTime">Модельное время, секунды.</param>
    /// <param name="deltaSeconds">Шаг кадра, секунды.</param>
    public void Advance(double simTime, double deltaSeconds)
    {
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

    /// <summary>Возвращает видимыми все интерактивные точки (новая посадка/новая смена).</summary>
    public void ShowAllPoints()
    {
        foreach (PoiNode node in _poiNodes.Values)
        {
            if (IsInstanceValid(node.Root))
            {
                node.Root.Visible = true;
            }
        }
    }

    /// <summary>
    /// Ставит камеру в кокпит корабля на поверхности: чуть выше фонаря, взгляд вдоль носа (−Z)
    /// с небольшим наклоном к горизонту. Возвращает управление камере полёта (общая <c>Camera3D</c>).
    /// </summary>
    /// <param name="camera">Камера полёта.</param>
    public void ApplyCockpitCamera(Camera3D camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        Vector3 forward = new(0.0f, -0.035f, -1.0f);
        forward = forward.Normalized();
        var transform = new Transform3D(Basis.LookingAt(forward, Vector3.Up), new Vector3(0.0f, 1.16f, -0.28f));
        camera.GlobalTransform = transform;
        camera.Fov = 72.0f;
        camera.Near = 0.05f;
        camera.Far = 400.0f;
    }

    /// <summary>
    /// Ставит камеру от третьего лица за колобком по рысканию/тангажу камеры; камера не опускается
    /// ниже рельефа и плавно поджимается, если упирается в склон.
    /// </summary>
    /// <param name="camera">Камера полёта.</param>
    /// <param name="x">Координата X колобка, метры.</param>
    /// <param name="y">Высота колобка, метры.</param>
    /// <param name="z">Координата Z колобка, метры.</param>
    /// <param name="yaw">Рыскание камеры, радианы.</param>
    /// <param name="pitch">Наклон камеры (положительный — смотрит вниз), радианы.</param>
    /// <param name="deltaSeconds">Шаг кадра, секунды.</param>
    public void ApplyWalkCamera(
        Camera3D camera,
        double x,
        double y,
        double z,
        double yaw,
        double pitch,
        double deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(camera);
        float fYaw = (float)yaw;
        float fPitch = (float)pitch;
        float cosPitch = Mathf.Cos(fPitch);
        float sinPitch = Mathf.Sin(fPitch);
        Vector3 forward = new(-Mathf.Sin(fYaw) * cosPitch, -sinPitch, -Mathf.Cos(fYaw) * cosPitch);
        forward = forward.Normalized();
        Vector3 right = new(Mathf.Cos(fYaw), 0.0f, -Mathf.Sin(fYaw));
        Vector3 pivot = new((float)x, (float)y + PlayerPivotHeight, (float)z);
        Vector3 target = pivot + (right * PlayerCameraShoulder);
        Vector3 desired = target - (forward * PlayerCameraDistance);

        float allowed = PlayerCameraDistance;
        if (_layout != null)
        {
            // Та же логика, что у стен в хабе: не даём камере уйти под рельеф по лучу от плеча.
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

        float dt = Mathf.Clamp((float)deltaSeconds, 0.0f, 0.05f);
        _cameraDistance = allowed < _cameraDistance
            ? allowed
            : Mathf.Lerp(_cameraDistance, allowed, 1.0f - Mathf.Exp(-6.0f * dt));
        Vector3 position = target - (forward * _cameraDistance);
        if (_layout != null)
        {
            float groundAtCamera = (float)_layout.WalkableHeight(position.X, position.Z) + 0.32f;
            if (position.Y < groundAtCamera)
            {
                position.Y = groundAtCamera;
            }
        }

        camera.GlobalTransform = new Transform3D(Basis.LookingAt(forward, Vector3.Up), position);
        camera.Fov = 68.0f;
        camera.Near = 0.05f;
        camera.Far = 400.0f;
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
        float StarDensity,
        float CloudAmount);

    private static SurfaceLook LookFor(PlanetType type, PlanetVisuals.Palette palette)
    {
        return type switch
        {
            PlanetType.Oceanic => new(
                new Color(0.10f, 0.22f, 0.12f), new Color(0.16f, 0.42f, 0.20f), new Color(0.45f, 0.50f, 0.36f),
                new Color(0.62f, 0.56f, 0.38f), new Color(0f, 0f, 0f), 0f,
                new Color(0.14f, 0.36f, 0.70f), new Color(0.62f, 0.79f, 0.93f), new Color(0.62f, 0.78f, 0.92f),
                0.05f, 0.55f),
            PlanetType.Jungle => new(
                new Color(0.06f, 0.18f, 0.09f), new Color(0.10f, 0.36f, 0.14f), new Color(0.40f, 0.52f, 0.26f),
                new Color(0.26f, 0.34f, 0.16f), new Color(0f, 0f, 0f), 0f,
                new Color(0.10f, 0.34f, 0.38f), new Color(0.56f, 0.78f, 0.72f), new Color(0.56f, 0.76f, 0.72f),
                0.05f, 0.50f),
            PlanetType.Desert => new(
                new Color(0.42f, 0.26f, 0.14f), new Color(0.72f, 0.55f, 0.30f), new Color(0.88f, 0.78f, 0.55f),
                new Color(0.50f, 0.32f, 0.18f), new Color(0f, 0f, 0f), 0f,
                new Color(0.24f, 0.40f, 0.64f), new Color(0.86f, 0.72f, 0.50f), new Color(0.82f, 0.70f, 0.50f),
                0.12f, 0.12f),
            PlanetType.Ice => new(
                new Color(0.24f, 0.36f, 0.52f), new Color(0.56f, 0.70f, 0.85f), new Color(0.94f, 0.97f, 1.0f),
                new Color(0.42f, 0.60f, 0.84f), new Color(0.35f, 0.55f, 0.85f), 0.15f,
                new Color(0.18f, 0.34f, 0.62f), new Color(0.80f, 0.88f, 0.96f), new Color(0.78f, 0.86f, 0.95f),
                0.20f, 0.35f),
            PlanetType.Volcanic => new(
                new Color(0.08f, 0.045f, 0.035f), new Color(0.22f, 0.10f, 0.07f), new Color(0.42f, 0.20f, 0.12f),
                new Color(1.0f, 0.32f, 0.06f), new Color(1.0f, 0.30f, 0.05f), 1.25f,
                new Color(0.10f, 0.05f, 0.06f), new Color(0.65f, 0.24f, 0.10f), new Color(0.46f, 0.20f, 0.12f),
                0.32f, 0.45f),
            PlanetType.Toxic => new(
                new Color(0.10f, 0.16f, 0.05f), new Color(0.32f, 0.42f, 0.12f), new Color(0.58f, 0.66f, 0.20f),
                new Color(0.65f, 0.92f, 0.22f), new Color(0.65f, 0.92f, 0.22f), 0.55f,
                new Color(0.12f, 0.20f, 0.10f), new Color(0.55f, 0.68f, 0.28f), new Color(0.48f, 0.60f, 0.26f),
                0.10f, 0.50f),
            PlanetType.Radioactive => new(
                new Color(0.08f, 0.14f, 0.06f), new Color(0.16f, 0.30f, 0.10f), new Color(0.36f, 0.56f, 0.18f),
                new Color(0.50f, 1.0f, 0.25f), new Color(0.50f, 1.0f, 0.25f), 0.65f,
                new Color(0.08f, 0.18f, 0.08f), new Color(0.42f, 0.64f, 0.24f), new Color(0.34f, 0.50f, 0.22f),
                0.15f, 0.25f),
            PlanetType.Exotic => new(
                new Color(0.14f, 0.06f, 0.20f), new Color(0.34f, 0.12f, 0.40f), new Color(0.72f, 0.42f, 0.82f),
                new Color(0.90f, 0.40f, 1.0f), new Color(0.90f, 0.35f, 1.0f), 0.65f,
                new Color(0.10f, 0.04f, 0.20f), new Color(0.62f, 0.36f, 0.72f), new Color(0.48f, 0.28f, 0.60f),
                0.30f, 0.25f),
            PlanetType.Rocky => new(
                new Color(0.12f, 0.11f, 0.10f), new Color(0.38f, 0.33f, 0.28f), new Color(0.60f, 0.58f, 0.54f),
                new Color(0.24f, 0.20f, 0.18f), new Color(0f, 0f, 0f), 0f,
                new Color(0.012f, 0.018f, 0.045f), new Color(0.16f, 0.22f, 0.34f), new Color(0.18f, 0.23f, 0.34f),
                0.75f, 0.03f),
            _ => new(
                new Color(0.12f, 0.11f, 0.10f), palette.Land, palette.High,
                new Color(0.24f, 0.20f, 0.18f), new Color(0f, 0f, 0f), 0f,
                new Color(0.012f, 0.018f, 0.045f), new Color(0.16f, 0.22f, 0.34f), new Color(0.18f, 0.23f, 0.34f),
                0.75f, 0.03f),
        };
    }

    private static Vector3 SunDirectionFor(ulong siteSeed)
    {
        double angle = ((siteSeed % 360UL) * Math.PI) / 180.0;
        float cos = (float)Math.Cos(angle);
        float sin = (float)Math.Sin(angle);
        const float x = 0.45f;
        const float z = -0.65f;
        Vector3 rotated = new((x * cos) - (z * sin), 0.55f, (x * sin) + (z * cos));
        return rotated.LengthSquared() > 1e-6f ? rotated.Normalized() : new Vector3(0.45f, 0.55f, -0.65f).Normalized();
    }

    private Godot.Environment BuildEnvironment(SurfaceLayout layout, PlanetData planet, SurfaceLook look)
    {
        var skyMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/surface_sky.gdshader"),
        };
        skyMaterial.SetShaderParameter("sky_top", look.SkyTop);
        skyMaterial.SetShaderParameter("sky_horizon", look.SkyHorizon);
        skyMaterial.SetShaderParameter("ground_color", look.Fog.Darkened(0.35f));
        skyMaterial.SetShaderParameter("sun_color", new Color(1.0f, 0.93f, 0.78f).Lerp(look.Accent, 0.15f));
        skyMaterial.SetShaderParameter("sun_direction", _sunDirection);
        skyMaterial.SetShaderParameter("star_density", look.StarDensity);
        skyMaterial.SetShaderParameter("cloud_amount", look.CloudAmount);
        skyMaterial.SetShaderParameter("seed", (float)((layout.SiteSeed % 9973UL) / 9973.0) + ((float)(planet.Seed % 131UL) * 0.01f));
        skyMaterial.SetShaderParameter("low_spec", _lowSpec ? 1.0f : 0.0f);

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
            BackgroundColor = look.SkyHorizon,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = look.SkyHorizon.Lerp(look.SkyTop, 0.35f),
            AmbientLightEnergy = 0.62f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
    }

    private void BuildSun(SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        var sun = new DirectionalLight3D
        {
            Name = "SurfaceSun",
            LightColor = new Color(1.0f, 0.94f, 0.84f).Lerp(look.Accent, 0.12f),
            LightEnergy = 1.35f,
            ShadowEnabled = false,
            Visible = true,
        };
        Vector3 target = -_sunDirection;
        Vector3 up = Mathf.Abs(target.Y) > 0.98f ? Vector3.Right : Vector3.Up;
        sun.LookAtFromPosition(Vector3.Zero, target, up);
        _builtRoot.AddChild(sun);
    }

    // ----------------------------------------------------------------------------------------
    // Рельеф, жидкость, площадка
    // ----------------------------------------------------------------------------------------

    private void BuildTerrain(SurfaceLayout layout, SurfaceLook look)
    {
        if (_builtRoot is null)
        {
            return;
        }

        int segments = _lowSpec ? TerrainSegmentsLowSpec : TerrainSegments;
        float half = (float)layout.HalfExtentMeters;
        int side = segments + 1;
        var vertices = new Vector3[side * side];
        var normals = new Vector3[side * side];
        var colors = new Color[side * side];
        for (int iz = 0; iz < side; iz++)
        {
            float z = -half + ((2.0f * half) * iz / segments);
            for (int ix = 0; ix < side; ix++)
            {
                float x = -half + ((2.0f * half) * ix / segments);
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
        material.SetShaderParameter("color_low", look.Low);
        material.SetShaderParameter("color_mid", look.Mid);
        material.SetShaderParameter("color_high", look.High);
        material.SetShaderParameter("color_accent", look.Accent);
        material.SetShaderParameter("emissive_color", look.Emissive);
        material.SetShaderParameter("emissive_strength", look.EmissiveStrength);
        material.SetShaderParameter("fog_color", look.Fog);
        material.SetShaderParameter("fog_density", _lowSpec ? 0.012f : 0.009f);
        material.SetShaderParameter("seed", (float)((layout.SiteSeed % 1009UL) / 1009.0));
        material.SetShaderParameter("low_spec", _lowSpec ? 1.0f : 0.0f);

        var terrain = new MeshInstance3D
        {
            Name = "Terrain",
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _builtRoot.AddChild(terrain);
    }

    private void BuildLiquid(SurfaceLayout layout, PlanetVisuals.Palette palette)
    {
        if (_builtRoot is null || layout.Liquid == SurfaceLiquid.None)
        {
            return;
        }

        Color color;
        Color emission;
        float emissionEnergy;
        switch (layout.Liquid)
        {
            case SurfaceLiquid.Lava:
                color = new Color(1.0f, 0.32f, 0.05f);
                emission = new Color(1.0f, 0.28f, 0.04f);
                emissionEnergy = 1.4f;
                break;
            case SurfaceLiquid.Acid:
                color = new Color(0.55f, 0.86f, 0.20f);
                emission = new Color(0.45f, 0.80f, 0.16f);
                emissionEnergy = 0.55f;
                break;
            default:
                color = palette.Deep.Lerp(new Color(0.08f, 0.30f, 0.55f), 0.45f);
                emission = Colors.Black;
                emissionEnergy = 0.0f;
                break;
        }

        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = layout.Liquid == SurfaceLiquid.Water ? 0.22f : 0.65f,
            Metallic = 0.0f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        if (emissionEnergy > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = emission;
            material.EmissionEnergyMultiplier = emissionEnergy;
        }

        float size = (float)layout.HalfExtentMeters * 2.8f;
        var plane = new MeshInstance3D
        {
            Name = "SurfaceLiquid",
            Mesh = new PlaneMesh { Size = new Vector2(size, size), SubdivideWidth = 1, SubdivideDepth = 1 },
            MaterialOverride = material,
            Position = new Vector3(0.0f, (float)layout.LiquidLevelMeters, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _builtRoot.AddChild(plane);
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
