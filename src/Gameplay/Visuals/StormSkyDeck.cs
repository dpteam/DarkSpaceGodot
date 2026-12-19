using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.Gameplay.Visuals;

/// <summary>
/// Гроза на поверхности: объёмный штормовой слой (купол с <c>storm_clouds.gdshader</c>),
/// процедурные каналы молний (<c>storm_bolt.gdshader</c>), вспышка-свет и гром.
/// </summary>
/// <remarks>
/// <para>
/// Всё строится по детерминированному <see cref="StormProfile"/> из состава атмосферы и сида
/// представления: расписание ударов — <see cref="StormSchedule"/> (ядро), точки/типы/гром — в
/// <see cref="LightningStrike"/>, рисунок канала — процедурная ломаная по <c>JitterSeed</c>.
/// Ни снимок мира, ни digest/golden не затрагиваются: это presentation-слой.
/// </para>
/// <para>
/// Бюджеты: на High облака идут луч-маршем (12…32 шага, до 6 шагов тени), на LowSpec — слоисто-
/// спрайтовым режимом шейдера (4…8 сэмплов 2D-шума, без тени) и одним мешем разряда; число
/// одновременно активных разрядов — 2 (High) / 1 (LowSpec). Канал разряда — две скрещённые
/// ленты на сегмент, поэтому он читается с любой камеры; ширина ленты масштабируется по
/// расстоянию до камеры, чтобы на 640×480 ядро было видно и вблизи, и у горизонта.
/// </para>
/// <para>
/// Вспышка освещает облака (uniform <c>lightning_glow</c>/<c>lightning_position</c>), рельеф,
/// скафандр и лаву (<see cref="OmniLight3D"/> без теней) и HUD (<see cref="State"/> →
/// <see cref="StormHudState.Flash01"/>). Звук — <see cref="StormAudio"/> с задержкой по расстоянию.
/// </para>
/// </remarks>
public partial class StormSkyDeck : Node3D
{
    /// <summary>Радиус купола: должен быть внутри дальних плоскостей сцены (2500/3000 м).</summary>
    private const float DomeRadiusMeters = 2300.0f;

    private const float BoltLifetimeSeconds = 0.42f;
    private const int BoltPoolSizeNormal = 2;
    private const int BoltPoolSizeLowSpec = 1;
    private const int BoltSegmentsNormal = 12;
    private const int BoltSegmentsLowSpec = 7;
    private const int BranchSegments = 4;
    private const float FlashLightBaseEnergy = 7.5f;
    private const float FlashLightRangeMeters = 600.0f;
    private const float CloudGlowGain = 0.30f;
    private const float LowSpecBoltBrightness = 0.9f;
    private const float HighBoltBrightness = 1.0f;

    private sealed class BoltSlot
    {
        public MeshInstance3D Node = null!;
        public ShaderMaterial Material = null!;
        public bool Active;
        public double StartTime;
        public float Intensity;
        public Vector3 FlashPosition;
        public float DistanceMeters;
    }

    private readonly List<BoltSlot> _bolts = new();
    private StormProfile _profile;
    private StormSchedule? _schedule;
    private StormAudio? _audio;
    private ShaderMaterial? _domeMaterial;
    private MeshInstance3D? _dome;
    private OmniLight3D? _flashLight;
    private Color _flashColor = new(0.30f, 0.60f, 1.0f);
    private ulong _seed;
    private bool _active;
    private bool _lowSpec;
    private float _flash01;
    private LightningStrike? _lastStrike;
    private double _lastStrikeTime = double.NegativeInfinity;
    private int _nextBolt;

    /// <summary>Профиль грозы на участке (или <see cref="StormProfile.None"/>).</summary>
    public StormProfile Profile => _profile;

    /// <summary>Активна ли гроза (облака/разряды построены).</summary>
    public bool Active => _active;

    /// <summary>Сид расписания разрядов (для модели опасностей/QA).</summary>
    public ulong Seed => _seed;

    /// <summary>Активное расписание ударов (для QA/логов) или <see langword="null"/>.</summary>
    public StormSchedule? Schedule => _schedule;

    /// <summary>Состояние грозы для HUD: профиль, текущая вспышка, последний удар.</summary>
    public StormHudState State
    {
        get
        {
            double age = _lastStrike is null ? 0.0 : Math.Max(0.0, _lastTimeSeconds - _lastStrikeTime);
            return new StormHudState(_profile, _flash01, _lastStrike, age);
        }
    }

    /// <summary>Звук грома (для QA/логов) или <see langword="null"/>.</summary>
    public StormAudio? Audio => _audio;

    private double _lastTimeSeconds;

    /// <summary>
    /// Строит штормовой слой, разряды, вспышку и звук по профилю грозы. Если гроза не активна
    /// (<see cref="StormProfile.IsActive"/> = false), ничего не создаёт — сцена остаётся как была.
    /// </summary>
    /// <param name="profile">Профиль грозы из <see cref="StormModel.Derive"/>.</param>
    /// <param name="visualSeed">Сид представления участка (расписание ударов/рисунок облаков).</param>
    /// <param name="lowSpec">Щадящий режим рендера.</param>
    /// <param name="skyHorizon">Цвет горизонта (ночной/дневной, из паспорта поверхности).</param>
    /// <param name="sunColor">Цвет света солнца/звезды на поверхности.</param>
    /// <param name="sunDirection">Направление НА солнце в локальном кадре площадки.</param>
    /// <param name="sunEnergy">Энергия солнечного света на поверхности (ночью меньше).</param>
    public void Build(
        in StormProfile profile,
        ulong visualSeed,
        bool lowSpec,
        Color skyHorizon,
        Color sunColor,
        Vector3 sunDirection,
        float sunEnergy)
    {
        _profile = profile;
        _lowSpec = lowSpec;
        _active = false;
        if (!profile.IsActive)
        {
            return;
        }

        _seed = LightningTimeline.ScheduleSeed(visualSeed, profile);
        _flashColor = ToColor(profile.FlashColor);
        _schedule = new StormSchedule(_seed, profile);
        _lastStrike = null;
        _lastStrikeTime = double.NegativeInfinity;
        _lastTimeSeconds = 0.0;
        _flash01 = 0f;

        BuildDome(profile, skyHorizon, sunColor, sunDirection, sunEnergy);
        BuildBolts(profile);
        BuildFlashLight(profile);
        BuildAudio(lowSpec);
        _active = true;
        Log.Info(
            "StormSkyDeck",
            $"Гроза на участке: {profile.Kind} · интенсивность {profile.Intensity01:0.00} · молнии {profile.Lightning01:0.00} · "
            + $"ударов/мин {profile.StrikeRatePerMinute:0.00} · слой {profile.CloudBaseMeters:0}–{profile.CloudTopMeters:0} м · "
            + $"шагов {profile.SuggestedRaymarchSteps(lowSpec)} (тень {profile.SuggestedLightSteps(lowSpec)}, октав {profile.SuggestedOctaves(lowSpec)}), LowSpec {lowSpec}.");
    }

    /// <summary>
    /// Продвигает грозу на кадр: выдаёт новые разряды по расписанию, обновляет вспышку, каналы,
    /// uniforms облачного слоя, свет и гром.
    /// </summary>
    /// <param name="simTime">Модельное время, секунды.</param>
    /// <param name="deltaSeconds">Шаг кадра, секунды (не используется для детерминизма, оставлен для сигнатуры).</param>
    public void Advance(double simTime, double deltaSeconds)
    {
        if (!_active || _schedule is null)
        {
            return;
        }

        double time = double.IsFinite(simTime) ? simTime : _lastTimeSeconds;
        _lastTimeSeconds = time;
        IReadOnlyList<LightningStrike> strikes = _schedule.Advance(time, 4.0, 2);
        for (int i = 0; i < strikes.Count; i++)
        {
            SpawnStrike(strikes[i], time);
        }

        float flash = 0f;
        Vector3 flashPosition = _flashLight?.Position ?? Vector3.Up;
        for (int i = 0; i < _bolts.Count; i++)
        {
            BoltSlot bolt = _bolts[i];
            if (!bolt.Active)
            {
                continue;
            }

            double age = time - bolt.StartTime;
            if (age < 0.0 || age > BoltLifetimeSeconds)
            {
                bolt.Active = false;
                if (IsInstanceValid(bolt.Node))
                {
                    bolt.Node.Visible = false;
                }

                continue;
            }

            float envelope = FlashEnvelope((float)age) * bolt.Intensity;
            float brightness = envelope * (_lowSpec ? LowSpecBoltBrightness : HighBoltBrightness) * 2.6f;
            if (IsInstanceValid(bolt.Node))
            {
                bolt.Node.Visible = brightness > 0.03f;
                bolt.Material.SetShaderParameter("intensity", brightness);
            }

            if (envelope > flash)
            {
                flash = envelope;
                flashPosition = bolt.FlashPosition;
            }
        }

        // Засветка облачного слоя: зажечь тучу вокруг канала и слегка подсветить весь слой.
        if (_domeMaterial is not null)
        {
            _domeMaterial.SetShaderParameter("time_seconds", (float)(time % 7200.0));
            _domeMaterial.SetShaderParameter("lightning_glow", flash * CloudGlowGain);
            _domeMaterial.SetShaderParameter("lightning_position", flashPosition);
        }

        if (_flashLight is not null && IsInstanceValid(_flashLight))
        {
            float energy = flash * FlashLightBaseEnergy;
            _flashLight.Visible = energy > 0.05f;
            _flashLight.LightEnergy = energy;
            if (energy > 0.05f)
            {
                _flashLight.Position = flashPosition;
            }
        }

        _audio?.Advance(time);
        _flash01 = Mathf.Clamp(flash, 0.0f, 1.0f);
    }

    /// <summary>Глушит гром и очищает ссылки (сцена участка пересоздаётся/закрывается).</summary>
    public void Clear()
    {
        _audio?.StopAll();
        _audio = null;
        _schedule = null;
        _dome = null;
        _domeMaterial = null;
        _flashLight = null;
        _bolts.Clear();
        _profile = StormProfile.None;
        _active = false;
        _flash01 = 0f;
        _lastStrike = null;
    }

    private void BuildDome(in StormProfile profile, Color skyHorizon, Color sunColor, Vector3 sunDirection, float sunEnergy)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/storm_clouds.gdshader"),
        };
        _domeMaterial = material;
        Color cloud = ToColor(profile.CloudColor);
        material.SetShaderParameter("cloud_color", cloud);
        material.SetShaderParameter("shadow_color", ToColor(profile.ShadowColor));
        material.SetShaderParameter("flash_color", _flashColor);
        material.SetShaderParameter("sky_horizon", skyHorizon);
        material.SetShaderParameter("sun_color", sunColor);
        Vector3 sun = sunDirection.LengthSquared() > 1e-6f ? sunDirection.Normalized() : Vector3.Up;
        material.SetShaderParameter("sun_direction", sun);
        material.SetShaderParameter(
            "box_center",
            new Vector3(0.0f, profile.CloudBaseMeters + (profile.CloudLayerMeters * 0.5f), 0.0f));
        material.SetShaderParameter(
            "box_half_size",
            new Vector3(profile.ExtentMeters, profile.CloudLayerMeters * 0.5f, profile.ExtentMeters));
        material.SetShaderParameter("density", profile.Density01);
        material.SetShaderParameter("coverage", profile.Coverage01);
        material.SetShaderParameter("density_multiplier", profile.DensityMultiplier);
        material.SetShaderParameter("steps", (float)profile.SuggestedRaymarchSteps(_lowSpec));
        material.SetShaderParameter("light_steps", (float)profile.SuggestedLightSteps(_lowSpec));
        material.SetShaderParameter("octaves", (float)profile.SuggestedOctaves(_lowSpec));
        material.SetShaderParameter("low_spec", _lowSpec ? 1.0f : 0.0f);
        material.SetShaderParameter("wind", new Vector2(profile.WindX, profile.WindZ) * 0.14f);
        material.SetShaderParameter("storm_darkness", Mathf.Clamp(0.20f + (0.80f * profile.Intensity01), 0.0f, 1.0f));
        material.SetShaderParameter("seed", (float)((_seed >> 40) * (1.0 / 16777216.0)));
        material.SetShaderParameter("sun_energy", Mathf.Clamp(sunEnergy, 0.10f, 1.25f));
        material.SetShaderParameter("aces_strength", _lowSpec ? 0.7f : 1.0f);
        material.SetShaderParameter("lightning_glow", 0.0f);
        material.SetShaderParameter("lightning_position", new Vector3(0.0f, profile.CloudBaseMeters + profile.CloudLayerMeters, 0.0f));

        var sphere = new SphereMesh
        {
            Radius = DomeRadiusMeters,
            Height = DomeRadiusMeters * 2.0f,
            RadialSegments = _lowSpec ? 20 : 36,
            Rings = _lowSpec ? 10 : 18,
        };
        _dome = new MeshInstance3D
        {
            Name = "StormDome",
            Mesh = sphere,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = 8.0f,
        };
        AddChild(_dome);
    }

    private void BuildBolts(in StormProfile profile)
    {
        var shader = GD.Load<Shader>("res://assets/shaders/storm_bolt.gdshader");
        int count = _lowSpec ? BoltPoolSizeLowSpec : BoltPoolSizeNormal;
        Color flush = _flashColor;
        for (int i = 0; i < count; i++)
        {
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("core_color", flush.Lerp(Colors.White, 0.72f));
            material.SetShaderParameter("glow_color", flush);
            material.SetShaderParameter("intensity", 0.0f);
            material.SetShaderParameter("flicker", 0.55f);
            var node = new MeshInstance3D
            {
                Name = $"StormBolt{i}",
                MaterialOverride = material,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(node);
            _bolts.Add(new BoltSlot { Node = node, Material = material });
        }
    }

    private void BuildFlashLight(in StormProfile profile)
    {
        _flashLight = new OmniLight3D
        {
            Name = "StormFlashLight",
            LightColor = _flashColor,
            LightEnergy = 0.0f,
            OmniRange = FlashLightRangeMeters,
            OmniAttenuation = 1.1f,
            ShadowEnabled = false,
            Visible = false,
        };
        AddChild(_flashLight);
    }

    private void BuildAudio(bool lowSpec)
    {
        _audio = new StormAudio { Name = "StormAudio" };
        _audio.Configure(lowSpec);
        AddChild(_audio);
    }

    private void SpawnStrike(in LightningStrike strike, double time)
    {
        _lastStrike = strike;
        _lastStrikeTime = time;
        _audio?.Schedule(strike, time + strike.ThunderDelaySeconds);

        Vector3 ground = new((float)strike.Position.X, (float)strike.Position.Y, (float)strike.Position.Z);
        float cloudBase = (float)strike.CloudBaseMeters;
        float cloudTop = Mathf.Max(cloudBase + 40.0f, _profile.CloudTopMeters);
        Vector3 flashPosition;
        if (strike.Kind == LightningStrikeKind.CloudToGround)
        {
            flashPosition = new Vector3(ground.X, Mathf.Lerp(cloudBase, cloudTop, 0.45f), ground.Z);
        }
        else
        {
            flashPosition = new Vector3(ground.X, Mathf.Clamp(ground.Y, cloudBase, cloudTop), ground.Z);
        }

        if (strike.Danger01 > 0.0)
        {
            Log.Info(
                "StormSkyDeck",
                $"Удар рядом: {strike.DistanceMeters:0} м, опасность {strike.Danger01:0.00}, гром через {strike.ThunderDelaySeconds:0.00} с, индекс {strike.Index}.");
        }

        if (_bolts.Count == 0 || strike.Kind == LightningStrikeKind.Sheet)
        {
            return;
        }

        BoltSlot slot = _bolts[_nextBolt % _bolts.Count];
        _nextBolt++;
        slot.Active = true;
        slot.StartTime = time;
        slot.Intensity = (float)Math.Clamp(strike.Intensity01, 0.25, 1.0);
        slot.FlashPosition = flashPosition;

        Vector3 camera = Vector3.Zero;
        Camera3D? view = GetViewport()?.GetCamera3D();
        if (view is not null)
        {
            camera = view.GlobalPosition;
        }

        float distance = camera.DistanceTo(flashPosition);
        slot.DistanceMeters = distance;
        float halfWidth = Mathf.Clamp(distance * 0.009f, 1.1f, 18.0f);
        ArrayMesh mesh = BuildBoltMesh(strike, cloudBase, cloudTop, halfWidth);
        if (IsInstanceValid(slot.Node))
        {
            slot.Node.Mesh = mesh;
            slot.Node.Visible = true;
        }

        slot.Material.SetShaderParameter("intensity", slot.Intensity * 2.6f);
    }

    private ArrayMesh BuildBoltMesh(in LightningStrike strike, float cloudBase, float cloudTop, float halfWidth)
    {
        var rng = new DeterministicRandom(SeedHelper.Combine(strike.JitterSeed, "storm-bolt"));
        int segments = _lowSpec ? BoltSegmentsLowSpec : BoltSegmentsNormal;
        Vector3 start;
        Vector3 end;
        float brightnessStart;
        float brightnessEnd;
        if (strike.Kind == LightningStrikeKind.CloudToGround)
        {
            start = new Vector3((float)strike.Position.X, Mathf.Lerp(cloudBase, cloudTop, 0.35f), (float)strike.Position.Z);
            // Канал бьёт в землю чуть в стороне от точки удара — ломаная не вертикальная.
            end = new Vector3((float)strike.Position.X, 0.0f, (float)strike.Position.Z);
            brightnessStart = 0.85f;
            brightnessEnd = 1.0f;
        }
        else
        {
            start = new Vector3((float)strike.Position.X, Mathf.Clamp((float)strike.Position.Y, cloudBase, cloudTop), (float)strike.Position.Z);
            float span = (float)strike.BoltLengthMeters * 0.55f;
            float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
            end = start + new Vector3(Mathf.Cos(angle) * span, (float)((rng.NextDouble() - 0.5) * 40.0), Mathf.Sin(angle) * span);
            brightnessStart = 0.7f;
            brightnessEnd = 0.9f;
        }

        float length = start.DistanceTo(end);
        float jitter = Mathf.Max(6.0f, length * 0.11f);
        List<Vector3> path = BuildJaggedPath(start, end, segments, jitter, rng);

        var vertices = new List<Vector3>(512);
        var normals = new List<Vector3>(512);
        var uvs = new List<Vector2>(512);
        var colors = new List<Color>(512);
        var indices = new List<int>(768);
        AppendRibbon(vertices, normals, uvs, colors, indices, path, halfWidth, brightnessStart, brightnessEnd);

        // Боковые ветви: короткие ломаные от середины канала в сторону и вниз.
        int branches = Math.Max(0, Math.Min(strike.BranchCount, _lowSpec ? 1 : 3));
        for (int b = 0; b < branches; b++)
        {
            int anchor = Math.Clamp(1 + rng.NextInt(0, Math.Max(1, path.Count - 2)), 1, path.Count - 1);
            Vector3 from = path[anchor];
            float side = rng.NextDouble() < 0.5 ? -1.0f : 1.0f;
            float branchLength = Mathf.Max(18.0f, length * (0.18f + (0.16f * (float)rng.NextDouble())));
            Vector3 to = from + new Vector3(side * branchLength * (0.55f + (0.25f * (float)rng.NextDouble())), -branchLength * 0.72f, (float)(rng.NextDouble() - 0.5) * branchLength * 0.6f);
            if (strike.Kind != LightningStrikeKind.CloudToGround)
            {
                to.Y = from.Y + ((float)(rng.NextDouble() - 0.5) * 16.0f);
            }

            List<Vector3> branch = BuildJaggedPath(from, to, BranchSegments, branchLength * 0.16f, rng);
            AppendRibbon(vertices, normals, uvs, colors, indices, branch, halfWidth * 0.6f, 0.8f, 0.0f);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static List<Vector3> BuildJaggedPath(Vector3 start, Vector3 end, int segments, float jitter, DeterministicRandom rng)
    {
        int count = Math.Max(2, segments);
        var path = new List<Vector3>(count + 1) { start };
        for (int i = 1; i < count; i++)
        {
            float t = i / (float)count;
            // Смещение максимально в середине и затухает у концов: классическая ломаная разряда.
            float envelope = Mathf.Sin(t * Mathf.Pi);
            var offset = new Vector3(
                (float)((rng.NextDouble() - 0.5) * 2.0) * jitter * envelope,
                (float)((rng.NextDouble() - 0.5) * 0.8) * jitter * envelope,
                (float)((rng.NextDouble() - 0.5) * 2.0) * jitter * envelope);
            path.Add(start.Lerp(end, t) + offset);
        }

        path.Add(end);
        return path;
    }

    private static void AppendRibbon(
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color> colors,
        List<int> indices,
        List<Vector3> path,
        float halfWidth,
        float brightnessStart,
        float brightnessEnd)
    {
        if (path.Count < 2)
        {
            return;
        }

        int segmentCount = path.Count - 1;
        for (int i = 0; i < segmentCount; i++)
        {
            Vector3 a = path[i];
            Vector3 b = path[i + 1];
            Vector3 dir = b - a;
            float length = dir.Length();
            if (length < 0.01f)
            {
                continue;
            }

            dir /= length;
            Vector3 up = Mathf.Abs(dir.Y) > 0.92f ? Vector3.Right : Vector3.Up;
            Vector3 sideA = dir.Cross(up).Normalized();
            Vector3 sideB = dir.Cross(sideA).Normalized();
            float t0 = i / (float)segmentCount;
            float t1 = (i + 1) / (float)segmentCount;
            float c0 = Mathf.Lerp(brightnessStart, brightnessEnd, t0);
            float c1 = Mathf.Lerp(brightnessStart, brightnessEnd, t1);
            AppendQuad(vertices, normals, uvs, colors, indices, a, b, sideA, halfWidth, t0, t1, c0, c1);
            AppendQuad(vertices, normals, uvs, colors, indices, a, b, sideB, halfWidth, t0, t1, c0, c1);
        }
    }

    private static void AppendQuad(
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color> colors,
        List<int> indices,
        Vector3 a,
        Vector3 b,
        Vector3 side,
        float halfWidth,
        float t0,
        float t1,
        float c0,
        float c1)
    {
        int baseIndex = vertices.Count;
        Vector3 offset = side * halfWidth;
        Vector3 normal = side.Cross(b - a).Normalized();
        vertices.Add(a - offset);
        vertices.Add(a + offset);
        vertices.Add(b + offset);
        vertices.Add(b - offset);
        for (int i = 0; i < 4; i++)
        {
            normals.Add(normal);
        }

        uvs.Add(new Vector2(0.0f, t0));
        uvs.Add(new Vector2(1.0f, t0));
        uvs.Add(new Vector2(1.0f, t1));
        uvs.Add(new Vector2(0.0f, t1));
        colors.Add(new Color(c0, c0, c0, 1.0f));
        colors.Add(new Color(c0, c0, c0, 1.0f));
        colors.Add(new Color(c1, c1, c1, 1.0f));
        colors.Add(new Color(c1, c1, c1, 1.0f));
        indices.Add(baseIndex);
        indices.Add(baseIndex + 1);
        indices.Add(baseIndex + 2);
        indices.Add(baseIndex);
        indices.Add(baseIndex + 2);
        indices.Add(baseIndex + 3);
    }

    /// <summary>Огибающая вспышки разряда: двойной импульс + быстрое мерцание (в долях от интенсивности).</summary>
    private static float FlashEnvelope(float age)
    {
        float main = Mathf.Exp(-age / 0.085f);
        float tail = Mathf.Exp(-age / 0.26f) * 0.38f;
        float repeat = age > 0.085f ? Mathf.Exp(-(age - 0.085f) / 0.14f) * 0.55f : 0.0f;
        float flicker = 0.78f + (0.22f * Mathf.Sin(age * 6.2831853f * 27.0f));
        return Mathf.Clamp((main + tail + repeat) * flicker, 0.0f, 1.35f);
    }

    private static Color ToColor(RgbColor color) => new(color.R, color.G, color.B);
}