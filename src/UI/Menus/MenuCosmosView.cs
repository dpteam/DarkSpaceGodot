using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Живой «игровой» космос в фоне главного меню и сетевого лобби.
/// </summary>
/// <remarks>
/// <para>
/// Внутри <see cref="SubViewport"/> собирается настоящая 3D-сцена того же типа, что и в полёте:
/// планета из <see cref="StarSystemModel"/> через общий <see cref="ProceduralPlanetView"/>
/// (шейдер по типу — <c>earthlike_ocean</c>, <c>gas_giant_storm</c>, <c>barren_planet</c>…,
/// атмосферная оболочка <c>planet_atmosphere.gdshader</c>), небо <c>space_sky</c>/<c>aurora_sky</c>
/// из сида системы, направленный свет цвета спектрального класса и вторая планета той же системы.
/// Никаких отдельных «артовых» сцен и текстур: меню показывает тот же процедурный космос, что игра.
/// </para>
/// <para>
/// Сцена детерминирована: все параметры берутся из <see cref="StarSystemModel"/> (мировой сид →
/// галактика → система → планеты), а не из <see cref="System.Random"/>. Анимация (медленный облёт
/// камеры, вращение планеты) идёт от игрового времени; рендер — фиксированные 640×480, MSAA
/// и постобработка выключены, сверху всё равно работает PS1-оверлей.
/// </para>
/// </remarks>
public partial class MenuCosmosView : Control
{
    /// <summary>Длительность затемнения при смене фона (вход в лобби/сетевой мир), с.</summary>
    private const float FadeOutSeconds = 0.18f;

    /// <summary>Длительность проявления новой планеты, с.</summary>
    private const float FadeInSeconds = 0.32f;

    /// <summary>Плотность звёзд неба по умолчанию у <c>space_sky</c> (совпадает с умолчанием шейдера).</summary>
    private const float SkyStarDensity = 0.055f;

    /// <summary>Яркость звёзд неба по умолчанию у <c>space_sky</c> (совпадает с умолчанием шейдера).</summary>
    private const float SkyStarBrightness = 1.35f;

    /// <summary>Плотность звёзд <c>aurora_sky</c> (у него собственное умолчание — реже).</summary>
    private const float AuroraStarDensity = 0.016f;

    /// <summary>Яркость звёзд <c>aurora_sky</c> (собственное умолчание).</summary>
    private const float AuroraStarBrightness = 1.0f;

    private SubViewport _viewport = null!;
    private Node3D _world = null!;
    private WorldEnvironment _worldEnvironment = null!;
    private DirectionalLight3D _starLight = null!;
    private Node3D _cameraRig = null!;
    private Camera3D _camera = null!;
    private TextureRect _display = null!;
    private ColorRect _curtain = null!;
    private ProceduralPlanetView? _hero;
    private Node3D? _secondary;
    private ShaderMaterial? _skyMaterial;
    private float _skyStarDensity = SkyStarDensity;
    private float _skyStarBrightness = SkyStarBrightness;
    private Action? _pendingBuild;
    private float _phase;
    private double _lowSpecClock;
    private float _curtainAlpha;
    private float _curtainTarget;
    private bool _built;
    private bool _spinEnabled = true;
    private bool _starsEnabled = true;
    private bool _paused;

    /// <summary>Есть ли в видовом окне реальная сцена (планета построена и показана).</summary>
    public bool HasContent { get; private set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        EnsureBuilt();
    }

    /// <summary>
    /// Строит (или перестраивает) космос из реальной модели системы.
    /// </summary>
    /// <param name="model">Модель звёздной системы из ядра (планеты, сид, спектральный класс).</param>
    /// <param name="heroBodyIndex">Индекс планеты-героя в кадре.</param>
    /// <param name="animate">
    /// <see langword="true"/> — смена через затемнение (вход в лобби/сетевой мир);
    /// <see langword="false"/> — сразу (первый кадр меню или возврат из хаба).
    /// </param>
    public void ShowSystem(StarSystemModel model, int heroBodyIndex, bool animate)
    {
        ArgumentNullException.ThrowIfNull(model);
        EnsureBuilt();

        if (model.BodyCount <= 0)
        {
            Log.Warning("MenuCosmosView", "В системе нет планет — фон меню остаётся на старом шейдере.");
            HasContent = false;
            return;
        }

        int index = Math.Clamp(heroBodyIndex, 0, model.BodyCount - 1);
        if (!HasContent || !animate)
        {
            BuildSystem(model, index);
            _pendingBuild = null;
            _curtainTarget = 0.0f;
            _curtainAlpha = 0.0f;
            ApplyCurtain();
            return;
        }

        // Старый кадр уходит в чёрное, под шторкой собирается новая система, затем проявление.
        _pendingBuild = () => BuildSystem(model, index);
        _curtainTarget = 1.0f;
    }

    /// <summary>Включает или выключает вращение планеты и медленный облёт камеры (настройка «ВИД»).</summary>
    /// <param name="enabled">Вращение включено.</param>
    public void SetSpinEnabled(bool enabled)
    {
        _spinEnabled = enabled;
        if (enabled)
        {
            RequestLowSpecRender();
        }
    }

    /// <summary>Включает или выключает звёзды процедурного неба (настройка «ВИД»).</summary>
    /// <param name="enabled">Звёзды включены.</param>
    public void SetStarsEnabled(bool enabled)
    {
        _starsEnabled = enabled;
        ApplyStarField();
        RequestLowSpecRender();
    }

    /// <summary>
    /// Останавливает рендер внутреннего видового окна, пока фон перекрыт 3D-хабом станции.
    /// </summary>
    /// <param name="paused">Рендер приостановлен.</param>
    public void SetPaused(bool paused)
    {
        _paused = paused;
        if (!_built)
        {
            return;
        }

        if (paused)
        {
            _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            return;
        }

        _lowSpecClock = 0.0;
        // LowSpec рисует 3D-вид по требованию (~15 кадров/с), обычный профиль — каждый кадр.
        _viewport.RenderTargetUpdateMode = PlatformProfile.LowSpec
            ? SubViewport.UpdateMode.Once
            : SubViewport.UpdateMode.Always;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_built)
        {
            return;
        }

        UpdateCurtain((float)delta);

        if (_paused)
        {
            return;
        }

        if (PlatformProfile.LowSpec)
        {
            if (_spinEnabled && MenuPlanetComposition.ConsumeLowSpecFrame(ref _lowSpecClock, delta))
            {
                _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            }

            if (!_spinEnabled)
            {
                return;
            }

            AdvanceAnimation(MenuPlanetComposition.SanitizeDelta(delta));
            return;
        }

        if (!_spinEnabled)
        {
            return;
        }

        AdvanceAnimation(MenuPlanetComposition.SanitizeDelta(delta));
    }

    private void AdvanceAnimation(double deltaSeconds)
    {
        if (deltaSeconds <= 0.0)
        {
            return;
        }

        _phase = (float)MenuPlanetComposition.AdvancePhase(_phase, deltaSeconds);
        (double yaw, double pitch) = MenuPlanetComposition.SwayAngles(_phase);
        _cameraRig.Rotation = new Vector3((float)pitch, (float)yaw, 0.0f);

        float dt = (float)deltaSeconds;
        if (_hero is not null)
        {
            _hero.Advance(dt);
        }

        if (_secondary is ProceduralPlanetView secondary)
        {
            secondary.Advance(dt);
        }
    }

    private void RequestLowSpecRender()
    {
        if (_built && !_paused && PlatformProfile.LowSpec)
        {
            _lowSpecClock = 0.0;
            _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
    }

    private static Vector3 ToGodot(Vector3D value) => new((float)value.X, (float)value.Y, (float)value.Z);

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;

        // Внутренний 3D-мир сцены меню: тот же рендер, что в игре, но изолирован от полёта.
        // На слабых ARM-консолях рендерим cosmos в 320×240 (в 4 раза меньше пикселей) и растягиваем
        // nearest-фильтром — в духе PS1 и приемлемый FPS на Mali-G31.
        int renderWidth = PlatformProfile.LowSpec ? 320 : MenuPlanetComposition.RenderWidth;
        int renderHeight = PlatformProfile.LowSpec ? 240 : MenuPlanetComposition.RenderHeight;
        _viewport = new SubViewport
        {
            Name = "CosmosViewport",
            Size = new Vector2I(renderWidth, renderHeight),
            OwnWorld3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = PlatformProfile.LowSpec
                ? SubViewport.UpdateMode.Once
                : SubViewport.UpdateMode.Always,
            Msaa3D = Viewport.Msaa.Disabled,
            ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled,
        };
        AddChild(_viewport);

        _world = new Node3D { Name = "Cosmos" };
        _viewport.AddChild(_world);

        _worldEnvironment = new WorldEnvironment { Name = "Environment" };
        _world.AddChild(_worldEnvironment);

        _starLight = new DirectionalLight3D
        {
            Name = "StarLight",
            ShadowEnabled = false,
            LightAngularDistance = 1.2f,
        };
        _world.AddChild(_starLight);
        AimStarLight();

        _cameraRig = new Node3D { Name = "CameraRig" };
        _world.AddChild(_cameraRig);

        _camera = new Camera3D
        {
            Name = "CosmosCamera",
            Current = true,
            Fov = MenuPlanetComposition.FieldOfViewDegrees,
            Near = 0.05f,
            Far = 220.0f,
        };
        _cameraRig.AddChild(_camera);
        _camera.LookAtFromPosition(
            ToGodot(MenuPlanetComposition.CameraEye),
            ToGodot(MenuPlanetComposition.CameraTarget),
            Vector3.Up);

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            BackgroundColor = new Color(0.004f, 0.005f, 0.014f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.18f, 0.20f, 0.28f),
            AmbientLightEnergy = 0.45f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            GlowEnabled = false,
            SsaoEnabled = false,
            SsilEnabled = false,
        };
        _worldEnvironment.Environment = environment;

        // Экран: текстура видового окна один-к-одному в дизайнерских 640×480.
        _display = new TextureRect
        {
            Name = "CosmosTexture",
            Texture = _viewport.GetTexture(),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _display.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_display);

        AddChild(BuildShade());

        _curtain = new ColorRect
        {
            Name = "Curtain",
            Color = new Color(0.0f, 0.0f, 0.0f, 0.0f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _curtain.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_curtain);
    }

    /// <summary>
    /// Градиентная затемняющая шторка меню: слева (логотип/кнопки) картинка притемнена сильнее,
    /// затемнение сходит на нет к лимбу планеты, чтобы крупный диск справа оставался ярким.
    /// </summary>
    private static TextureRect BuildShade() => CreateBackdropShade(0.90f, 0.56f, midOffset: 0.48f, clearOffset: 0.68f);

    /// <summary>
    /// Создаёт процедурную горизонтальную шторку (слева темнее, справа прозрачно) для фона меню
    /// и панелей сетевой игры — общий вид «живого космоса» за интерфейсом.
    /// </summary>
    /// <param name="leftAlpha">Непрозрачность затемнения у левого края (0..1).</param>
    /// <param name="midAlpha">Непрозрачность затемнения в середине градиента (0..1).</param>
    /// <param name="midOffset">Позиция среднего цвета градиента (0..1); по умолчанию 0.52, как у панелей.</param>
    /// <param name="clearOffset">Позиция полной прозрачности (0..1); по умолчанию 1.0, как у панелей.</param>
    /// <returns>Растянутый на весь экран <see cref="TextureRect"/> без перехвата ввода.</returns>
    public static TextureRect CreateBackdropShade(
        float leftAlpha,
        float midAlpha,
        float midOffset = 0.52f,
        float clearOffset = 1.0f)
    {
        float mid = Mathf.Clamp(midOffset, 0.02f, 0.98f);
        float clear = Mathf.Clamp(clearOffset, mid + 0.01f, 1.0f);
        Color dark = new(0.008f, 0.010f, 0.022f);
        var gradient = new Gradient
        {
            Offsets = new[] { 0.0f, mid, clear },
            Colors = new[]
            {
                dark with { A = Mathf.Clamp(leftAlpha, 0.0f, 1.0f) },
                dark with { A = Mathf.Clamp(midAlpha, 0.0f, 1.0f) },
                dark with { A = 0.0f },
            },
        };

        var texture = new GradientTexture2D
        {
            Gradient = gradient,
            Width = 256,
            Height = 4,
            Fill = GradientTexture2D.FillEnum.Linear,
            FillFrom = new Vector2(0.0f, 0.5f),
            FillTo = new Vector2(1.0f, 0.5f),
        };

        var shade = new TextureRect
        {
            Name = "Shade",
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        return shade;
    }

    private void BuildSystem(StarSystemModel model, int heroIndex)
    {
        StarSystemData system = model.System;
        (Color starColor, float energy) = PlanetVisuals.Star(system.Star);

        ClearPlanetNodes();

        BuildSky(system);
        _skyMaterial = _worldEnvironment.Environment?.Sky?.SkyMaterial as ShaderMaterial;
        ApplyStarField();

        _starLight.LightColor = starColor;
        _starLight.LightEnergy = energy;
        AimStarLight();

        // Планета-герой — общий с полётом процедурный вид планеты (тот же шейдер и палитра).
        // Камера стоит вплотную (1.67 радиуса), планета обрезана краем кадра: видно ~37 % диска.
        SystemBody heroBody = model.Body(heroIndex);
        Vector3 sunDirection = ToGodot(MenuPlanetComposition.SunDirection);
        bool ringSystem = MenuPlanetComposition.ShouldShowRings(heroBody.Planet.Type, heroBody.Planet.Seed);
        _hero = ProceduralPlanetView.Create(
            heroBody.Planet.Type,
            heroBody.Planet.Seed,
            ToGodot(MenuPlanetComposition.PlanetCenter),
            (float)MenuPlanetComposition.PlanetRadius,
            sunDirection,
            new PlanetViewOptions(
                Atmosphere: true,
                RingSystem: ringSystem,
                Quality: PlatformProfile.LowSpec ? 0 : 1,
                RadialSegments: PlatformProfile.LowSpec ? 64 : 96,
                LatitudeRings: PlatformProfile.LowSpec ? 32 : 48,
                SpinRadiansPerSecond: MenuPlanetComposition.PlanetSpinRadiansPerSecond));
        if (_hero is not null)
        {
            // Детерминированный разворот по сиду: один и тот же мир показывает одну и ту же сторону.
            _hero.Surface.Rotation = new Vector3(0.0f, (float)MenuPlanetComposition.InitialSpinAngle(heroBody.Planet.Seed), 0.0f);
            // Тот же оттенок света звезды, что в полёте (для unshaded-шейдеров планет).
            _hero.SurfaceMaterial.SetShaderParameter("light_color", starColor.Lightened(0.2f));
        }

        int secondaryIndex = PickSecondaryIndex(model, heroIndex);
        _secondary = null;
        if (secondaryIndex >= 0)
        {
            SystemBody secondaryBody = model.Body(secondaryIndex);
            float radiusRatio = (float)(secondaryBody.Radius / Math.Max(heroBody.Radius, double.Epsilon));
            float secondaryRadius = Mathf.Clamp(radiusRatio, 0.60f, 1.40f) * 0.50f;
            _secondary = ProceduralPlanetView.Create(
                secondaryBody.Planet.Type,
                secondaryBody.Planet.Seed,
                ToGodot(MenuPlanetComposition.SecondaryPosition),
                secondaryRadius,
                sunDirection,
                new PlanetViewOptions(
                    Atmosphere: false,
                    Quality: 0,
                    SpinRadiansPerSecond: MenuPlanetComposition.SecondarySpinRadiansPerSecond));
            if (_secondary is ProceduralPlanetView secondaryView)
            {
                secondaryView.SurfaceMaterial.SetShaderParameter("light_color", starColor.Lightened(0.2f));
            }
        }
        else
        {
            // Одно-планетная система: маленькая луна даёт масштаб кадра и второй терминатор.
            _secondary = BuildMoon();
        }

        if (_hero is not null)
        {
            _world.AddChild(_hero);
        }

        if (_secondary is not null)
        {
            _world.AddChild(_secondary);
        }

        HasContent = _hero is not null;
        if (!HasContent)
        {
            Log.Warning("MenuCosmosView", "Не удалось создать планету меню — остаётся 2D-шейдер.");
            return;
        }

        RequestLowSpecRender();
        Log.Info(
            "MenuCosmosView",
            $"Фон меню: 3D-система «{system.Name}» ({system.Star}), планета «{heroBody.Planet.Name}» "
            + $"({heroBody.Planet.Type}), тел: {model.BodyCount}.");
    }

    private void BuildSky(StarSystemData system)
    {
        // В открытом космосе полярных сияний не бывает: фон — всегда реальное space_sky.
        var skyMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/space_sky.gdshader"),
        };
        skyMaterial.SetShaderParameter("seed", (float)(system.Seed % 100000UL));
        skyMaterial.SetShaderParameter("low_spec", PlatformProfile.LowSpec ? 1.0f : 0.0f);
        _skyStarDensity = SkyStarDensity;
        _skyStarBrightness = SkyStarBrightness;

        var sky = new Sky
        {
            SkyMaterial = skyMaterial,
            RadianceSize = Sky.RadianceSizeEnum.Size256,
            ProcessMode = Sky.ProcessModeEnum.Realtime,
        };

        Godot.Environment? environment = _worldEnvironment.Environment;
        if (environment is not null)
        {
            environment.Sky = sky;
        }
    }

    private void ApplyStarField()
    {
        if (_skyMaterial is null)
        {
            return;
        }

        _skyMaterial.SetShaderParameter("star_density", _starsEnabled ? _skyStarDensity : 0.0f);
        _skyMaterial.SetShaderParameter("star_brightness", _starsEnabled ? _skyStarBrightness : 0.0f);
    }

    private static int PickSecondaryIndex(StarSystemModel model, int heroIndex)
    {
        PlanetType heroType = model.Body(heroIndex).Planet.Type;
        int fallback = -1;
        for (int offset = 1; offset < model.BodyCount; offset++)
        {
            int candidate = (heroIndex + offset) % model.BodyCount;
            if (candidate == heroIndex)
            {
                continue;
            }

            // Предпочитаем планету другого типа: кадр показывает не «клона», а реальную систему.
            if (model.Body(candidate).Planet.Type != heroType)
            {
                return candidate;
            }

            if (fallback < 0)
            {
                fallback = candidate;
            }
        }

        return fallback;
    }

    private static MeshInstance3D BuildMoon()
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.62f, 0.61f, 0.58f),
            Roughness = 0.95f,
            Metallic = 0.0f,
            EmissionEnabled = true,
            Emission = new Color(0.10f, 0.11f, 0.13f),
            EmissionEnergyMultiplier = 0.5f,
        };

        return new MeshInstance3D
        {
            Name = "Moon",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 32, Rings = 16 },
            MaterialOverride = material,
            Scale = Vector3.One * MenuPlanetComposition.MoonScale,
            Position = ToGodot(MenuPlanetComposition.SecondaryPosition),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private void ClearPlanetNodes()
    {
        if (_hero is not null)
        {
            _world.RemoveChild(_hero);
            _hero.QueueFree();
            _hero = null;
        }

        if (_secondary is not null)
        {
            _world.RemoveChild(_secondary);
            _secondary.QueueFree();
            _secondary = null;
        }
    }

    private void AimStarLight()
    {
        // DirectionalLight3D светит вдоль -Z: наводим -Z в сторону распространения света (-SunDirection из композиции).
        _starLight.LookAtFromPosition(Vector3.Zero, -ToGodot(MenuPlanetComposition.SunDirection), Vector3.Up);
    }

    private void UpdateCurtain(float delta)
    {
        if (Mathf.IsEqualApprox(_curtainAlpha, _curtainTarget))
        {
            return;
        }

        float duration = _curtainTarget > _curtainAlpha ? FadeOutSeconds : FadeInSeconds;
        float speed = duration > 0.0f ? 1.0f / duration : 1.0f;
        _curtainAlpha = Mathf.MoveToward(_curtainAlpha, _curtainTarget, delta * speed);
        ApplyCurtain();

        if (_curtainAlpha >= 1.0f && _pendingBuild is { } pending)
        {
            _pendingBuild = null;
            pending();
            _curtainTarget = 0.0f;
        }
    }

    private void ApplyCurtain()
    {
        if (_built && _curtain is not null)
        {
            _curtain.Color = new Color(0.0f, 0.0f, 0.0f, _curtainAlpha);
        }
    }
}