using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Utils;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Visuals;

/// <summary>
/// Процедурная планета для слоя представления: гладкая сфера с шейдером поверхности по типу планеты,
/// атмосферной оболочкой, кольцами (для газовых гигантов и «кольцевых» планет) и медленным вращением.
/// </summary>
/// <remarks>
/// <para>
/// Внешних текстур и моделей нет: рисунок целиком считает шейдер из <c>seed</c>, поэтому результат
/// детерминирован — одинаковые (тип, сид, параметры) дают одинаковую планету в любой момент времени.
/// </para>
/// <para>
/// Сфера мелкая по полигонам (по умолчанию 96×48 ≈ 9.2 тыс. треугольников), но силуэт гладкий:
/// PS1-оверлей всё равно пикселизует кадр. Освещение планетных шейдеров самодостаточно
/// (<c>unshaded</c> + <c>sun_direction</c>), поэтому сценарию не нужны дополнительные источники света.
/// </para>
/// <para>
/// Класс не зависит от станции и переиспользуется в других сценах (полёт, посадка, меню):
/// <see cref="Create"/> принимает тип планеты, сид, позицию, радиус и мировое направление на звезду.
/// </para>
/// </remarks>
public sealed partial class ProceduralPlanetView : Node3D
{
    private const string AtmosphereShaderPath = "res://assets/shaders/planet_atmosphere.gdshader";

    /// <summary>Модуль, в который приводится сид перед передачей в шейдер (как в <c>SystemFlightView</c>).</summary>
    private const ulong ShaderSeedModulo = 100000UL;

    /// <summary>Радиус атмосферной оболочки относительно радиуса планеты (тонкий слой газа).</summary>
    private const float AtmosphereScale = 1.035f;

    /// <summary>Число сегментов кольца по окружности.</summary>
    private const int RingSegments = 72;

    private Vector3 _sunDirection = Vector3.Back;

    private ShaderMaterial? _atmosphereMaterial;
    private float _spinRadiansPerSecond;

    /// <summary>Меш поверхности (его же вращает <see cref="Advance"/>).</summary>
    public MeshInstance3D Surface { get; private set; } = null!;

    /// <summary>Материал поверхности: сид, солнце и палитра выставляются при создании.</summary>
    public ShaderMaterial SurfaceMaterial { get; private set; } = null!;

    /// <summary>Аддитивная атмосферная оболочка (<see langword="null"/>, если атмосфера отключена).</summary>
    public MeshInstance3D? AtmosphereShell { get; private set; }

    /// <summary>Кольца планеты (<see langword="null"/>, если кольцевой системы нет).</summary>
    public MeshInstance3D? RingBand { get; private set; }

    /// <summary>Радиус планеты в единицах сцены.</summary>
    public float Radius { get; private set; }

    /// <summary>
    /// Создаёт планету и возвращает узел, готовый к <c>AddChild</c>.
    /// </summary>
    /// <param name="type">Тип планеты: выбирает шейдер поверхности и палитру.</param>
    /// <param name="seed">Сид: детерминированно задаёт рисунок поверхности, облака и кольца.</param>
    /// <param name="position">Позиция центра планеты в координатах родителя.</param>
    /// <param name="radius">Радиус планеты в единицах сцены (должен быть больше нуля).</param>
    /// <param name="sunDirection">Мировое направление НА звезду (не направление света).</param>
    /// <param name="options">Необязательные настройки качества, атмосферы, колец и вращения.</param>
    /// <returns>Узел планеты или <see langword="null"/>, если шейдер поверхности не загрузился.</returns>
    public static ProceduralPlanetView? Create(
        PlanetType type,
        ulong seed,
        Vector3 position,
        float radius,
        Vector3 sunDirection,
        PlanetViewOptions? options = null)
    {
        PlanetViewOptions opts = options ?? new PlanetViewOptions();
        radius = Mathf.Max(radius, 0.001f);
        float shaderSeed = (float)(seed % ShaderSeedModulo);
        PlanetVisuals.Palette palette = PlanetVisuals.For(type);
        ShaderMaterial? material = CreateSurfaceMaterial(type, palette, shaderSeed, opts.Quality);
        if (material is null)
        {
            return null;
        }

        var view = new ProceduralPlanetView
        {
            Name = $"Planet{type}",
            Position = position,
            Radius = radius,
            _spinRadiansPerSecond = opts.SpinRadiansPerSecond,
            SurfaceMaterial = material,
        };

        int radialSegments = Mathf.Max(opts.RadialSegments, 24);
        int latitudeRings = Mathf.Max(opts.LatitudeRings, 12);
        view.Surface = new MeshInstance3D
        {
            Name = "Surface",
            Mesh = new SphereMesh
            {
                Radius = 1.0f,
                Height = 2.0f,
                RadialSegments = radialSegments,
                Rings = latitudeRings,
                IsHemisphere = false,
            },
            MaterialOverride = material,
            Scale = Vector3.One * radius,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        view.AddChild(view.Surface);

        // Состав атмосферы (сид планеты) → оболочка: цвет ореола, закат/терминатор и сила.
        AtmosphereShaderLook atmosphereLook = LandingAtmosphereVisuals.Derive(
            PlanetPalettes.WithAtmosphere(type, seed).AtmosphereLook,
            TierForQuality(opts.Quality));
        view.BuildAtmosphere(type, radius, opts, atmosphereLook);
        if (opts.RingSystem)
        {
            view.BuildRings(seed, palette, radius, opts.RingTiltDegrees);
        }

        view.SetSunDirection(sunDirection);
        return view;
    }

    /// <summary>Тир визуала атмосферы по качеству шейдера планеты (0 — Low, 1 — Medium, 2+ — High).</summary>
    /// <param name="quality">Качество шейдера поверхности.</param>
    /// <returns>Тир LowSpec/Medium/High.</returns>
    public static AtmosphereVisualTier TierForQuality(int quality) => quality switch
    {
        <= 0 => AtmosphereVisualTier.Low,
        1 => AtmosphereVisualTier.Medium,
        _ => AtmosphereVisualTier.High,
    };

    /// <summary>Включает или выключает видимость планеты (поверхность, атмосфера и кольца).</summary>
    /// <param name="visible">Новое состояние видимости.</param>
    public void SetPlanetVisible(bool visible)
    {
        Visible = visible;
    }

    /// <summary>
    /// Задаёт мировое направление на звезду (освещение поверхности и терминатор).
    /// </summary>
    /// <param name="worldDirection">Направление НА звезду; нормализуется внутри.</param>
    public void SetSunDirection(Vector3 worldDirection)
    {
        Vector3 direction = worldDirection.LengthSquared() > 1e-8f ? worldDirection.Normalized() : Vector3.Back;
        _sunDirection = direction;
        SurfaceMaterial.SetShaderParameter("sun_direction", direction);
        _atmosphereMaterial?.SetShaderParameter("sun_direction", direction);
    }

    /// <summary>
    /// Прокручивает поверхность планеты на долю оборота, заданную <see cref="PlanetViewOptions.SpinRadiansPerSecond"/>.
    /// </summary>
    /// <param name="deltaSeconds">Прошедшее время, сек.</param>
    public void Advance(float deltaSeconds)
    {
        if (_spinRadiansPerSecond == 0.0f)
        {
            return;
        }

        Surface.RotateY(_spinRadiansPerSecond * deltaSeconds);
    }

    /// <summary>Палитра по типу планеты используется и снаружи (например, для подсветки подписи).</summary>
    /// <param name="type">Тип планеты.</param>
    /// <returns>Цветовая палитра из <see cref="PlanetVisuals"/>.</returns>
    public static PlanetVisuals.Palette PaletteFor(PlanetType type) => PlanetVisuals.For(type);

    private void BuildAtmosphere(
        PlanetType type,
        float radius,
        PlanetViewOptions opts,
        AtmosphereShaderLook atmosphereLook)
    {
        if (!opts.Atmosphere)
        {
            return;
        }

        float strength = opts.AtmosphereStrength >= 0.0f
            ? opts.AtmosphereStrength
            : DefaultAtmosphereStrength(type);
        if (strength <= 0.0f || !ResourceLoader.Exists(AtmosphereShaderPath))
        {
            return;
        }

        Shader? shader = GD.Load<Shader>(AtmosphereShaderPath);
        if (shader is null)
        {
            return;
        }

        var material = new ShaderMaterial { Shader = shader };
        AtmosphereShaderBinding.ApplyAtmosphereShell(material, atmosphereLook, strength);
        material.SetShaderParameter("rim_power", 2.6f);
        material.SetShaderParameter("sun_direction", _sunDirection);
        _atmosphereMaterial = material;

        AtmosphereShell = new MeshInstance3D
        {
            Name = "Atmosphere",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 64, Rings = 32 },
            MaterialOverride = material,
            Scale = Vector3.One * (radius * AtmosphereScale),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(AtmosphereShell);
    }

    private void BuildRings(ulong seed, PlanetVisuals.Palette palette, float radius, float tiltDegrees)
    {
        var rng = new DeterministicRandom(seed, 0x52494E4753UL);
        Color pale = palette.High.Lerp(new Color(0.96f, 0.94f, 0.88f), 0.55f);
        Color dusty = palette.Land.Lerp(palette.High, 0.35f);

        // Радиусы границ полос в единицах радиуса планеты: кольцо начинается выше атмосферы.
        float[] edges = { 1.34f, 1.45f, 1.56f, 1.68f, 1.80f, 1.91f, 2.00f };
        var bandColors = new Color[edges.Length];
        int gapA = rng.NextInt(0, edges.Length - 1);
        int gapB = rng.NextInt(0, edges.Length - 1);
        for (int i = 0; i < edges.Length; i++)
        {
            float tone = rng.NextFloat(0.25f, 1.0f);
            Color color = dusty.Lerp(pale, tone);
            // Полупрозрачные пылевые полосы: кольцо читается, но не выглядит плотным диском.
            float alpha = rng.NextFloat(0.24f, 0.52f);
            if (i == gapA || i == gapB)
            {
                // Щели Кассини: полоса почти прозрачна, но не исчезает полностью.
                alpha = 0.04f;
                color = color.Darkened(0.20f);
            }

            bandColors[i] = new Color(color.R, color.G, color.B, alpha);
        }

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Color>();

        void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb)
        {
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(b);
            vertices.Add(d);
            vertices.Add(c);
            for (int i = 0; i < 6; i++)
            {
                normals.Add(Vector3.Up);
            }

            colors.Add(ca);
            colors.Add(ca);
            colors.Add(cb);
            colors.Add(ca);
            colors.Add(cb);
            colors.Add(cb);
        }

        for (int band = 0; band < edges.Length - 1; band++)
        {
            Color inner = bandColors[band];
            Color outer = bandColors[band + 1];
            for (int s = 0; s < RingSegments; s++)
            {
                float a0 = Mathf.Tau * s / RingSegments;
                float a1 = Mathf.Tau * (s + 1) / RingSegments;
                Vector3 dir0 = new(Mathf.Cos(a0), 0.0f, Mathf.Sin(a0));
                Vector3 dir1 = new(Mathf.Cos(a1), 0.0f, Mathf.Sin(a1));
                AddQuad(
                    dir0 * edges[band],
                    dir1 * edges[band],
                    dir0 * edges[band + 1],
                    dir1 * edges[band + 1],
                    inner,
                    outer);
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        var material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };

        RingBand = new MeshInstance3D
        {
            Name = "Rings",
            Mesh = mesh,
            MaterialOverride = material,
            Scale = Vector3.One * radius,
            RotationDegrees = new Vector3(tiltDegrees, 0.0f, -tiltDegrees * 0.6f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(RingBand);
    }

    private static float DefaultAtmosphereStrength(PlanetType type) => type switch
    {
        PlanetType.Oceanic => 0.85f,
        PlanetType.Jungle => 0.80f,
        PlanetType.Ice => 0.60f,
        PlanetType.GasGiant => 0.75f,
        PlanetType.Toxic => 0.55f,
        PlanetType.Radioactive => 0.45f,
        PlanetType.Exotic => 0.60f,
        PlanetType.Volcanic => 0.32f,
        PlanetType.Desert => 0.20f,
        _ => 0.0f,
    };

    private static ShaderMaterial? CreateSurfaceMaterial(
        PlanetType type,
        PlanetVisuals.Palette palette,
        float shaderSeed,
        int quality)
    {
        // Карта шейдеров совпадает с SystemFlightView.CreatePlanetMaterial для «живых» типов:
        // вид планеты в хабе и в полёте должен читаться как один и тот же мир.
        // Исключение — «декоративные» типы (каменистые/ледяные/токсичные/…): для них берётся
        // самодостаточный station_planet.gdshader, потому что их полётные шейдеры освещаются
        // сценовыми источниками и в интерьере станции (за окном, без звезды) выглядят тёмным шаром.
        string path = type switch
        {
            PlanetType.GasGiant => "res://assets/shaders/gas_giant_storm.gdshader",
            PlanetType.Oceanic => "res://assets/shaders/earthlike_ocean.gdshader",
            PlanetType.Jungle => "res://assets/shaders/earthlike_planet.gdshader",
            PlanetType.Volcanic => "res://assets/shaders/boiling_planet.gdshader",
            _ => "res://assets/shaders/station_planet.gdshader",
        };

        if (!ResourceLoader.Exists(path))
        {
            return null;
        }

        Shader? shader = GD.Load<Shader>(path);
        if (shader is null)
        {
            return null;
        }

        int q = Mathf.Clamp(quality, 0, 2);
        Color lightColor = new(1.0f, 0.96f, 0.90f);
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("seed", shaderSeed);
        material.SetShaderParameter("sun_direction", Vector3.Back);

        switch (type)
        {
            case PlanetType.GasGiant:
                material.SetShaderParameter("speed", 0.55f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("color_storm", palette.Atmosphere.Darkened(0.25f));
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("light_color", lightColor);
                material.SetShaderParameter("fresnel_strength", 1.1f);
                material.SetShaderParameter("limb_glow", 0.35f);
                break;

            case PlanetType.Oceanic:
                material.SetShaderParameter("speed", 0.6f);
                material.SetShaderParameter("quality", q);
                material.SetShaderParameter("ocean_deep", palette.Deep);
                material.SetShaderParameter("ocean_shallow", palette.Deep.Lerp(palette.Atmosphere, 0.45f));
                material.SetShaderParameter("land_low", palette.Land);
                material.SetShaderParameter("land_high", palette.High);
                material.SetShaderParameter("desert_color", new Color(0.72f, 0.58f, 0.36f));
                material.SetShaderParameter("ice_color", new Color(0.9f, 0.94f, 0.99f));
                material.SetShaderParameter("cloud_color", new Color(0.9f, 0.9f, 0.9f));
                material.SetShaderParameter("cloud_coverage", Mathf.Clamp((palette.Clouds * 0.8f) + 0.30f, 0.30f, 0.70f));
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("light_color", lightColor);
                // Блик воды приглушён: при близком просмотре через окно дефолтные 1.8 и
                // закатный отблеск выжигали дневной бок в широкое белое пятно.
                material.SetShaderParameter("specular_strength", 1.0f);
                material.SetShaderParameter("sunset_strength", 0.55f);
                break;

            case PlanetType.Jungle:
                material.SetShaderParameter("speed", 0.6f);
                material.SetShaderParameter("octaves", q == 0 ? 1 : (q == 1 ? 2 : 3));
                material.SetShaderParameter("ocean_color", palette.Deep);
                material.SetShaderParameter("shallow_color", palette.Deep.Lerp(palette.Atmosphere, 0.4f));
                material.SetShaderParameter("land_color_1", palette.Land);
                material.SetShaderParameter("land_color_2", palette.High.Lerp(palette.Land, 0.5f));
                material.SetShaderParameter("cloud_amount", Mathf.Clamp((palette.Clouds * 1.2f) + 0.4f, 0.3f, 0.90f));
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Volcanic:
                material.SetShaderParameter("speed", 0.6f);
                material.SetShaderParameter("octaves", q == 0 ? 2 : 3);
                material.SetShaderParameter("heat", 1.0f);
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Ice:
                ConfigureStationSurface(material, q, new Color(0.55f, 0.72f, 0.92f), 0.55f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("sea_color", palette.Deep);
                material.SetShaderParameter("has_water", 1.0f);
                material.SetShaderParameter("sea_level", 0.42f);
                material.SetShaderParameter("ice_latitude", 0.60f);
                material.SetShaderParameter("cloud_color", new Color(0.93f, 0.96f, 1.0f));
                material.SetShaderParameter("cloud_amount", 0.26f);
                material.SetShaderParameter("ridge_amount", 0.45f);
                material.SetShaderParameter("specular_strength", 0.55f);
                break;

            case PlanetType.Rocky:
                ConfigureStationSurface(material, q, palette.Atmosphere, 0.12f);
                material.SetShaderParameter("color_low", palette.Deep.Darkened(0.35f));
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High.Lightened(0.10f));
                material.SetShaderParameter("ice_latitude", 0.96f);
                material.SetShaderParameter("ridge_amount", 0.78f);
                break;

            case PlanetType.Desert:
                ConfigureStationSurface(material, q, new Color(0.85f, 0.62f, 0.34f), 0.24f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("ice_latitude", 1.0f);
                material.SetShaderParameter("ridge_amount", 0.32f);
                material.SetShaderParameter("cloud_amount", 0.04f);
                break;

            case PlanetType.Toxic:
                ConfigureStationSurface(material, q, palette.Atmosphere, 0.50f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("ice_latitude", 1.0f);
                material.SetShaderParameter("ridge_amount", 0.52f);
                material.SetShaderParameter("cloud_color", new Color(0.74f, 0.86f, 0.42f));
                material.SetShaderParameter("cloud_amount", 0.34f);
                material.SetShaderParameter("emissive_color", palette.EmissiveColor);
                material.SetShaderParameter("emissive_strength", palette.Emissive);
                break;

            case PlanetType.Radioactive:
                ConfigureStationSurface(material, q, palette.Atmosphere, 0.45f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("ice_latitude", 1.0f);
                material.SetShaderParameter("ridge_amount", 0.60f);
                material.SetShaderParameter("cloud_amount", 0.10f);
                material.SetShaderParameter("emissive_color", palette.EmissiveColor);
                material.SetShaderParameter("emissive_strength", palette.Emissive);
                break;

            case PlanetType.Exotic:
                ConfigureStationSurface(material, q, palette.Atmosphere, 0.65f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("ice_latitude", 1.0f);
                material.SetShaderParameter("ridge_amount", 0.40f);
                material.SetShaderParameter("cloud_amount", 0.18f);
                material.SetShaderParameter("cloud_color", new Color(0.86f, 0.66f, 0.96f));
                material.SetShaderParameter("emissive_color", palette.EmissiveColor);
                material.SetShaderParameter("emissive_strength", palette.Emissive);
                break;

            default:
                ConfigureStationSurface(material, q, palette.Atmosphere, 0.20f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("ice_latitude", 0.94f);
                material.SetShaderParameter("ridge_amount", 0.45f);
                break;
        }

        return material;
    }

    // Общие параметры station_planet.gdshader для «декоративных» типов планет.
    private static void ConfigureStationSurface(
        ShaderMaterial material,
        int quality,
        Color atmosphereColor,
        float atmosphereStrength)
    {
        material.SetShaderParameter("quality", quality);
        material.SetShaderParameter("sun_direction", Vector3.Back);
        material.SetShaderParameter("light_color", new Color(1.0f, 0.96f, 0.90f));
        material.SetShaderParameter("atmosphere_color", atmosphereColor);
        material.SetShaderParameter("atmosphere_strength", atmosphereStrength);
        material.SetShaderParameter("emissive_strength", 0.0f);
        material.SetShaderParameter("cloud_amount", 0.0f);
        material.SetShaderParameter("has_water", 0.0f);
        material.SetShaderParameter("ice_latitude", 0.95f);
    }
}

/// <summary>
/// Настройки <see cref="ProceduralPlanetView"/>: качество шейдера, атмосфера, кольца и вращение.
/// </summary>
/// <param name="Atmosphere">Создавать ли аддитивную атмосферную оболочку.</param>
/// <param name="AtmosphereStrength">Сила ореола; отрицательное значение — автоматически по типу планеты.</param>
/// <param name="RingSystem">Создавать ли кольца (имеет смысл для газовых гигантов).</param>
/// <param name="Quality">Качество шейдера поверхности: 0 — экономно (RDP), 1 — сбалансированно, 2 — максимум.</param>
/// <param name="RadialSegments">Сегментов сферы по долготе (силуэт); по умолчанию 96.</param>
/// <param name="LatitudeRings">Колец сферы по широте; по умолчанию 48.</param>
/// <param name="SpinRadiansPerSecond">Скорость вращения поверхности, рад/с (0 — статично).</param>
/// <param name="RingTiltDegrees">Наклон кольцевой плоскости, градусы.</param>
public readonly record struct PlanetViewOptions(
    bool Atmosphere = true,
    float AtmosphereStrength = -1.0f,
    bool RingSystem = false,
    int Quality = 1,
    int RadialSegments = 96,
    int LatitudeRings = 48,
    float SpinRadiansPerSecond = 0.035f,
    float RingTiltDegrees = 18.0f);
