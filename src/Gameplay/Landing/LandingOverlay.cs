using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Landing;

/// <summary>
/// Процедурный полноэкранный оверлей посадки/взлёта (полоса L): снижение <c>landing_descent.gdshader</c>
/// и биомный пейзаж касания <c>landing_*_terrain.gdshader</c> без внешних текстур. На поверхности
/// (<see cref="LandingPhase.Landed"/>) оверлей скрыт — показывается 3D-сцена участка.
/// </summary>
/// <remarks>
/// <para>
/// Живёт на <see cref="CanvasLayer"/> с layer = 0: выше 3D-вида, ниже HUD (layer 1), WarpOverlay (90)
/// и PS1-постобработки. Все параметры процедурные: сид планеты/площадки, палитра <see cref="PlanetVisuals"/>,
/// прогресс из <see cref="LandingSnapshot"/>. Материалы создаются один раз и переиспользуются.
/// </para>
/// <para>
/// Шейдеры полностью непрозрачны и сами пишут <c>COLOR</c>, поэтому модуляция альфы ColorRect их не
/// затемняет. Переходы между 3D-видом, снижением и пейзажем сделаны «шторкой» (чёрный ColorRect поверх):
/// плавное затемнение → смена слоя → плавное проявление. Это надёжно работает в Compatibility/ANGLE
/// и не требует правок шейдеров.
/// </para>
/// </remarks>
public partial class LandingOverlay : CanvasLayer
{
    /// <summary>Слой CanvasLayer: выше 3D, ниже HUD (1), Warp (90) и PS1.</summary>
    public const int OverlayCanvasLayer = 0;

    private static int ShaderQuality => PlatformProfile.LowSpec ? 0 : 1;
    private const float TerrainSpeed = 0.35f;
    private const float DescentSpeed = 0.35f;
    private const float HeatTintAlpha = 0.22f;
    private const float AlphaEpsilon = 0.004f;

    // Пороги шторок, шейдеров и 3D-поверхности живут в чистом Core:
    // LandingTransitionPolicy (src/Core/Landing/LandingTransition.cs). Здесь только отрисовка.

    private const string DescentShaderPath = "res://assets/shaders/landing_descent.gdshader";

    private static readonly Dictionary<string, Shader> ShaderCache = new();

    private ColorRect _descentRect = null!;
    private ColorRect _terrainRect = null!;
    private ColorRect _blackRect = null!;
    private ColorRect _heatRect = null!;
    private ShaderMaterial _descentMaterial = null!;
    private ShaderMaterial _terrainMaterial = null!;
    private string _terrainShaderPath = string.Empty;
    private LandingTerrainVisual _terrainVisual = (LandingTerrainVisual)(-1);
    private string _visualKey = string.Empty;
    private LandingVisualIdentity? _identity;
    private LandingVisualIdentity? _appliedDescentIdentity;
    private LandingVisualIdentity? _appliedTerrainIdentity;

    /// <summary>
    /// Занимает ли оверлей экран полностью в данный момент (3D-сцену полосы P можно скрывать).
    /// На шторке входа/выхода 3D-вид остаётся позади для бесшовного перехода.
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности [0, 1].</param>
    public static bool IsOverlayOpaque(LandingPhase phase, double progress)
        => LandingTransitionPolicy.Evaluate(phase, progress).OverlayOpaque;

    /// <summary>
    /// Должна ли быть видна 3D-сцена поверхности: на площадке (<see cref="LandingPhase.Landed"/>)
    /// и в самом начале взлёта до перехода на шейдерный оверлей (Liftoff, прогресс &lt; 0.08).
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности [0, 1].</param>
    public static bool ShowsSurfaceWorld(LandingPhase phase, double progress)
        => LandingTransitionPolicy.Evaluate(phase, progress).SurfaceVisible;

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = OverlayCanvasLayer;
        Visible = false;

        _descentMaterial = new ShaderMaterial { Shader = LoadShader(DescentShaderPath) };
        _descentMaterial.SetShaderParameter("auto_animate", false);
        _descentMaterial.SetShaderParameter("speed", DescentSpeed);
        _descentMaterial.SetShaderParameter("quality", ShaderQuality);

        _descentRect = CreateFullRect("Descent", _descentMaterial);
        _descentRect.Visible = false;
        AddChild(_descentRect);

        _terrainRect = CreateFullRect("Terrain", null);
        _terrainRect.Visible = false;
        AddChild(_terrainRect);

        _blackRect = CreateFullRect("Curtain", null);
        _blackRect.Color = Colors.Black;
        _blackRect.Visible = false;
        AddChild(_blackRect);

        _heatRect = CreateFullRect("Heat", null);
        _heatRect.Visible = false;
        AddChild(_heatRect);
    }

    /// <summary>
    /// Обновляет оверлей по текущему (интерполированному) снимку; при <see cref="LandingPhase.None"/>
    /// прячет его и возвращает 3D-вид.
    /// </summary>
    /// <param name="snapshot">Презентационный снимок симуляции.</param>
    /// <param name="model">Модель системы (планеты, сиды, типы).</param>
    public void UpdateLanding(SimulationSnapshot snapshot, StarSystemModel model)
    {
        LandingSnapshot landing = snapshot.Landing;
        if (landing.Phase == LandingPhase.None || landing.BodyIndex < 0 || landing.BodyIndex >= model.BodyCount)
        {
            HideOverlay();
            return;
        }

        SystemBody body = model.Body(landing.BodyIndex);
        PlanetData planet = body.Planet;
        LandingVisualIdentity identity = ResolveIdentity(planet, body, landing, snapshot.SimTime);

        // Все пороги, шторки и режимы перехода вычисляются чистым Core-сервисом.
        LandingTransitionFrame frame = LandingTransitionPolicy.Evaluate(landing);
        bool showOverlay = frame.DescentShaderVisible || frame.TerrainShaderVisible || frame.CurtainOpacity01 > AlphaEpsilon;
        if (!showOverlay)
        {
            // Орбита/подход/поверхность без шейдерного слоя: 3D-мир рисуется напрямую.
            HideOverlay();
            return;
        }

        double curtain = Clamp01(frame.CurtainOpacity01);
        double descentProgress = Clamp01(frame.ShaderProgress01);
        double heat = frame.DescentShaderVisible ? Clamp01(landing.EntryHeat) : 0.0;
        Visible = true;
        float resolutionWidth = (float)GetViewport().GetVisibleRect().Size.X;
        float resolutionHeight = (float)GetViewport().GetVisibleRect().Size.Y;
        var resolution = new Vector2(
            resolutionWidth > 1.0f ? resolutionWidth : 640.0f,
            resolutionHeight > 1.0f ? resolutionHeight : 480.0f);

        _descentRect.Visible = frame.DescentShaderVisible;
        _terrainRect.Visible = frame.TerrainShaderVisible;

        if (_descentRect.Visible)
        {
            if (!ReferenceEquals(_appliedDescentIdentity, identity))
            {
                _appliedDescentIdentity = identity;
                ApplyDescentVisual(identity);
            }

            _descentMaterial.SetShaderParameter("progress", (float)descentProgress);
            _descentMaterial.SetShaderParameter("seed", (float)identity.OverlaySeed);
            _descentMaterial.SetShaderParameter("resolution", resolution);
            _descentMaterial.SetShaderParameter("quality", ShaderQuality);
        }

        if (_terrainRect.Visible)
        {
            EnsureTerrainMaterial(identity);
            if (_terrainMaterial is not null)
            {
                if (!ReferenceEquals(_appliedTerrainIdentity, identity))
                {
                    _appliedTerrainIdentity = identity;
                    ApplyTerrainPalette(_terrainMaterial, identity);
                }

                // Тот же канонический сид, что и у снижения/3D-поверхности: рисунок рельефа и
                // палитра не подменяются при касании.
                _terrainMaterial.SetShaderParameter("seed", (float)identity.OverlaySeed);
                _terrainMaterial.SetShaderParameter("resolution", resolution);
                _terrainMaterial.SetShaderParameter("quality", ShaderQuality);
                _terrainMaterial.SetShaderParameter("speed", TerrainSpeed);
                _terrainMaterial.SetShaderParameter("time_override", -1.0f);
            }
        }

        _blackRect.Visible = curtain > AlphaEpsilon;
        if (_blackRect.Visible)
        {
            _blackRect.Color = new Color(0.0f, 0.0f, 0.0f, (float)curtain);
        }

        float heatAlpha = (float)(Clamp01(heat) * HeatTintAlpha);
        _heatRect.Visible = frame.DescentShaderVisible && heatAlpha > AlphaEpsilon;
        if (_heatRect.Visible)
        {
            _heatRect.Color = new Color(1.0f, 0.42f, 0.12f, heatAlpha);
        }
    }

    /// <summary>Прячет оверлей и сбрасывает видимость слоёв.</summary>
    public void HideOverlay()
    {
        if (!Visible)
        {
            return;
        }

        Visible = false;
        _descentRect.Visible = false;
        _terrainRect.Visible = false;
        _blackRect.Visible = false;
        _heatRect.Visible = false;
    }

    /// <summary>
    /// Возвращает единый паспорт визуала посадки для текущей планеты/площадки. Кэшируется по полному
    /// ключу (индекс тела, сид и тип планеты, сид/тип площадки), поэтому смена планеты или новая
    /// посадка на тот же индекс в другой системе не оставляют чужую палитру/сид.
    /// </summary>
    private LandingVisualIdentity ResolveIdentity(
        PlanetData planet,
        SystemBody body,
        LandingSnapshot landing,
        double simTime)
    {
        string key = string.Join(
            "|",
            landing.BodyIndex,
            planet.Seed,
            (int)planet.Type,
            landing.SiteSeed,
            (int)landing.SiteKind);
        if (_identity is not null && string.Equals(_visualKey, key, StringComparison.Ordinal))
        {
            return _identity;
        }

        // Позиция центра планеты (звезда в начале координат) задаёт ту же мировую сторону дня,
        // что видит орбитальная 3D-сфера; проекция на базис площадки синхронизирует солнце/небо.
        Vector3D bodyPosition = OrbitalMechanics.PositionAt(body.Orbit, simTime);
        Vector3D worldToSun = bodyPosition.Length > 1e-12 ? bodyPosition * -1.0 : new Vector3D(0.0, 0.0, 1.0);
        SurfaceAnchor anchor = SurfaceAnchor.Create(landing.BodyIndex, body, bodyPosition, landing);
        LandingVisualIdentity identity = LandingVisualIdentity.Create(planet, landing, worldToSun, anchor);
        _identity = identity;
        _visualKey = key;
        _appliedDescentIdentity = null;
        _appliedTerrainIdentity = null;
        return identity;
    }

    private void EnsureTerrainMaterial(LandingVisualIdentity identity)
    {
        string path = TerrainShaderPath(identity.TerrainVisual);
        if (_terrainMaterial is not null && _terrainVisual == identity.TerrainVisual && _terrainShaderPath == path)
        {
            return;
        }

        _terrainVisual = identity.TerrainVisual;
        _terrainShaderPath = path;
        _terrainMaterial = new ShaderMaterial { Shader = LoadShader(path) };
        _appliedTerrainIdentity = null;
        _terrainRect.Material = _terrainMaterial;
    }

    /// <summary>
    /// Красит шейдер снижения палитрой целевой планеты (тот же <see cref="PlanetPalette"/>, что у
    /// орбитальной сферы и 3D-поверхности), задаёт биомные параметры и фиксирует сторону дня.
    /// </summary>
    private void ApplyDescentVisual(LandingVisualIdentity identity)
    {
        RgbColor deep = identity.Palette.Deep;
        RgbColor land = identity.Palette.Land;
        RgbColor high = identity.Palette.High;
        RgbColor atmosphere = identity.Palette.Atmosphere;
        Color air = ToColor(atmosphere).Lightened(0.08f);
        Color deepColor = ToColor(deep);
        Color landColor = ToColor(land);
        Color highColor = ToColor(high);
        _descentMaterial.SetShaderParameter("col_air", air);
        _descentMaterial.SetShaderParameter("col_zenith", ToColor(atmosphere).Darkened(0.55f));
        _descentMaterial.SetShaderParameter("col_sea", deepColor);
        _descentMaterial.SetShaderParameter("col_sea_sss", deepColor.Lerp(air, 0.5f));
        _descentMaterial.SetShaderParameter("col_ice", landColor.Lerp(highColor, 0.35f));
        _descentMaterial.SetShaderParameter("col_snow", highColor);
        _descentMaterial.SetShaderParameter("col_cloud", ToColor(atmosphere).Lerp(Colors.White, 0.55f));
        _descentMaterial.SetShaderParameter("col_ambient", ToColor(atmosphere).Darkened(0.35f));
        _descentMaterial.SetShaderParameter("emissive_color", ToColor(identity.Palette.EmissiveColor));
        _descentMaterial.SetShaderParameter("emissive_amount", identity.Palette.Emissive);
        _descentMaterial.SetShaderParameter("cloud_amount", Math.Clamp(identity.Palette.Clouds * 1.6f, 0.05f, 1.0f));
        float waterAmount = identity.Biome switch
        {
            LandingBiome.Oceanic or LandingBiome.Jungle => 1.0f,
            LandingBiome.Ice => 0.55f,
            _ => 0.0f,
        };
        _descentMaterial.SetShaderParameter("water_amount", waterAmount);
        _descentMaterial.SetShaderParameter("fixed_sun", true);
        _descentMaterial.SetShaderParameter(
            "sun_dir",
            new Vector3(
                (float)identity.Sun.LocalDirection.X,
                (float)identity.Sun.LocalDirection.Y,
                (float)identity.Sun.LocalDirection.Z));
    }

    /// <summary>
    /// Красит выбранный биомный 2D-шейдер касания палитрой и производными цветами той же планеты:
    /// после снижения продолжается тот же мир (тип/палитра/сид/сторона дня), а не другой биом.
    /// </summary>
    private static void ApplyTerrainPalette(ShaderMaterial material, LandingVisualIdentity identity)
    {
        PlanetPalette p = identity.Palette;
        LandingSurfaceLook look = identity.Look;
        float dayLight = 0.35f + (0.65f * (float)identity.Sun.Daylight01);
        switch (identity.TerrainVisual)
        {
            case LandingTerrainVisual.Coast:
                material.SetShaderParameter("rock_color", ToColor(p.Land.Lerp(p.High, 0.35f).Lightened(0.10f)));
                material.SetShaderParameter("sky_tint", ToColor(p.Atmosphere.Lerp(p.High, 0.35f).Lightened(0.15f)));
                material.SetShaderParameter("shore_glow_color", ToColor(look.Accent));
                material.SetShaderParameter("specular_color", ToColor(p.High.Lerp(p.Atmosphere, 0.2f)));
                material.SetShaderParameter("base_color", ToColor(p.Deep.Darkened(0.20f)));
                material.SetShaderParameter("exposure", dayLight);
                break;

            case LandingTerrainVisual.Forest:
                material.SetShaderParameter("sky_zenith_color", ToColor(look.SkyTop));
                material.SetShaderParameter("sky_horizon_color", ToColor(look.SkyHorizon));
                material.SetShaderParameter("sun_color", ToColor(look.SunColor));
                material.SetShaderParameter("sun_glow_color", ToColor(look.SunColor.Lerp(p.Atmosphere, 0.35f)));
                material.SetShaderParameter("ambient_sky", ToColor(look.SkyTop.Lerp(look.SkyHorizon, 0.45f)));
                material.SetShaderParameter("ground_green", ToColor(p.Land.Darkened(0.10f)));
                material.SetShaderParameter("ground_dry", ToColor(p.High.Lerp(p.Land, 0.35f)));
                material.SetShaderParameter("tree_green", ToColor(p.Land.Darkened(0.30f).Lerp(p.Deep, 0.30f)));
                material.SetShaderParameter("tree_gold", ToColor(p.High.Lerp(p.Land, 0.30f)));
                material.SetShaderParameter("water_deep", ToColor(p.Deep));
                material.SetShaderParameter("foam_color", ToColor(p.High.Lerp(RgbColor.White, 0.25f)));
                material.SetShaderParameter("cloud_light", ToColor(p.High.Lerp(RgbColor.White, 0.45f)));
                material.SetShaderParameter("cloud_dark", ToColor(p.Atmosphere.Darkened(0.35f).Lerp(p.Deep, 0.35f)));
                material.SetShaderParameter("exposure", dayLight);
                break;

            case LandingTerrainVisual.Red:
                material.SetShaderParameter("hor_col", ToColor(look.SkyHorizon.Lerp(p.Atmosphere, 0.40f)));
                material.SetShaderParameter("sky_col", ToColor(p.Atmosphere.Darkened(0.62f).Lerp(p.Deep, 0.30f)));
                material.SetShaderParameter("sun_col", ToColor(look.SunColor));
                material.SetShaderParameter("bou_col", ToColor(p.Deep.Lerp(p.Land, 0.50f)));
                material.SetShaderParameter("cloud_amount", Math.Clamp(p.Clouds * 1.5f, 0.05f, 0.80f));
                material.SetShaderParameter("exposure", dayLight);
                break;

            case LandingTerrainVisual.Sand:
                material.SetShaderParameter("sun_color", ToColor(look.SunColor));
                material.SetShaderParameter("sun_deep_color", ToColor(look.SunLightColor.Lerp(p.Atmosphere, 0.45f)));
                material.SetShaderParameter("sand_light", ToColor(p.High));
                material.SetShaderParameter("sand_dark", ToColor(p.Land.Lerp(p.Deep, 0.25f)));
                material.SetShaderParameter("sky_horizon", ToColor(look.SkyHorizon));
                material.SetShaderParameter("sky_zenith", ToColor(look.SkyTop));
                material.SetShaderParameter("ambient_color", ToColor(look.SkyHorizon.Darkened(0.55f).Lerp(p.Land, 0.20f)));
                material.SetShaderParameter("fog_color", ToColor(look.Fog));
                material.SetShaderParameter("exposure", 1.05f * dayLight);
                break;

            case LandingTerrainVisual.IceMoon:
                // Лунный raymarch-шейдер — только форма рельефа; цвет/небо задаются ледяной палитрой,
                // чтобы касание не показывало серую Луну вместо ледяной планеты.
                material.SetShaderParameter("sun_color", ToColor(p.Land.Lerp(p.Atmosphere, 0.35f)));
                material.SetShaderParameter("sky_top_color", ToColor(look.SkyTop));
                material.SetShaderParameter("sky_horizon_color", ToColor(look.SkyHorizon));
                material.SetShaderParameter("surface_grey", 1.0f);
                material.SetShaderParameter("exposure", 1.35f * dayLight);
                material.SetShaderParameter("grain_amount", 0.08f);
                material.SetShaderParameter("fast_detail", true);
                break;

            case LandingTerrainVisual.Mountain:
                material.SetShaderParameter("rock_light_color", ToColor(p.High.Lerp(p.Land, 0.35f)));
                material.SetShaderParameter("rock_dark_color", ToColor(p.Deep.Lerp(p.Land, 0.35f)));
                material.SetShaderParameter("grass_green", ToColor(p.Land.Lerp(p.High, 0.35f)));
                material.SetShaderParameter("sky_color", ToColor(look.SkyTop));
                material.SetShaderParameter("sky_horizon_color", ToColor(look.SkyHorizon));
                material.SetShaderParameter("sun_color", ToColor(look.SunColor));
                material.SetShaderParameter("fog_color", ToColor(look.Fog));
                material.SetShaderParameter("cloud_light_color", ToColor(p.High.Lerp(RgbColor.White, 0.35f)));
                material.SetShaderParameter("cloud_dark_color", ToColor(p.Atmosphere.Darkened(0.35f).Lerp(p.Deep, 0.40f)));
                material.SetShaderParameter("exposure", dayLight);
                break;

            default:
                material.SetShaderParameter("rock_color", ToColor(p.Land.Lerp(p.High, 0.25f).Darkened(0.12f)));
                material.SetShaderParameter("curvature_color", ToColor(p.High.Lerp(p.Atmosphere, 0.35f)));
                material.SetShaderParameter("ambient_color", ToColor(look.SkyHorizon.Darkened(0.52f).Lerp(p.Deep, 0.35f)));
                material.SetShaderParameter("backlight_color", ToColor(p.Land.Darkened(0.35f)));
                material.SetShaderParameter("sun_color", ToColor(look.SunColor.Scaled(1.90f)));
                material.SetShaderParameter("fog_color_a", ToColor(look.Fog.Darkened(0.20f)));
                material.SetShaderParameter("fog_color_b", ToColor(look.Fog.Lerp(p.High, 0.35f).Scaled(1.40f)));
                material.SetShaderParameter("space_color", ToColor(look.SkyTop.Darkened(0.60f)));
                material.SetShaderParameter("star_color", ToColor(p.High.Lerp(RgbColor.White, 0.30f)));
                material.SetShaderParameter("exposure", dayLight);
                break;
        }
    }

    private static Color ToColor(RgbColor color) => PlanetVisuals.ToColor(color);

    private static string TerrainShaderPath(LandingTerrainVisual visual) => visual switch
    {
        LandingTerrainVisual.Coast => "res://assets/shaders/landing_coast_terrain.gdshader",
        LandingTerrainVisual.Forest => "res://assets/shaders/landing_forest_terrain.gdshader",
        LandingTerrainVisual.Red => "res://assets/shaders/landing_red_terrain.gdshader",
        LandingTerrainVisual.Sand => "res://assets/shaders/landing_sand_terrain.gdshader",
        LandingTerrainVisual.IceMoon => "res://assets/shaders/landing_moon_terrain.gdshader",
        LandingTerrainVisual.Mountain => "res://assets/shaders/landing_mountain_terrain.gdshader",
        _ => "res://assets/shaders/landing_barren_terrain.gdshader",
    };

    private static ColorRect CreateFullRect(string name, ShaderMaterial? material)
    {
        var rect = new ColorRect
        {
            Name = name,
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        if (material is not null)
        {
            rect.Material = material;
        }

        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        rect.OffsetLeft = 0.0f;
        rect.OffsetTop = 0.0f;
        rect.OffsetRight = 0.0f;
        rect.OffsetBottom = 0.0f;
        return rect;
    }

    private static Shader LoadShader(string path)
    {
        if (!ShaderCache.TryGetValue(path, out Shader? shader))
        {
            shader = GD.Load<Shader>(path);
            ShaderCache[path] = shader;
        }

        return shader;
    }

    private static double Clamp01(double value) => value <= 0.0 ? 0.0 : value >= 1.0 ? 1.0 : value;
}
