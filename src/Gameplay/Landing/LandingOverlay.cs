using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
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

    // Descent (8 с): Approach 0..0.25 → Entry 0.25..0.50 → Descent 0.50..0.8125 → Touchdown 0.8125..1.
    // Шторка входа в атмосферу: 0.22..0.27 (3D→чёрный), 0.27..0.30 (чёрный→снижение).
    private const double FadeInStart = 0.22;
    private const double FadeInSwitch = 0.27;
    private const double FadeInEnd = 0.30;
    private const double DescentShaderStart = 0.25;
    // Шторка перехода к пейзажу: 0.88..0.92 (снижение→чёрный), 0.92..0.97 (чёрный→пейзаж).
    private const double TerrainFadeStart = 0.88;
    private const double TerrainSwitch = 0.92;
    private const double TerrainFadeEnd = 0.97;
    // Takeoff (4 с): Liftoff 0..0.25, Ascent 0.25..0.625, Exit 0.625..1.
    // Первые 0.08 прогресса (≈0.32 с) видна 3D-сцена поверхности (корабль отрывается от площадки),
    // затем шторка 0.08..0.13, снижение прокручивается назад 0.13..0.52 до Progress=1,
    // шторка 0.52..0.625, проявление 3D-вида планеты на орбите 0.625..0.70.
    private const double TakeoffSurfaceEnd = 0.08;
    private const double TakeoffDescentStart = 0.13;
    private const double TakeoffShaderEnd = 0.625;
    private const double TakeoffFadeStart = 0.52;
    private const double TakeoffFadeEnd = 0.70;

    private const string DescentShaderPath = "res://assets/shaders/landing_descent.gdshader";

    private enum OverlayMode
    {
        Hidden = 0,
        Descent = 1,
        Terrain = 2,
    }

    private static readonly Dictionary<string, Shader> ShaderCache = new();

    private ColorRect _descentRect = null!;
    private ColorRect _terrainRect = null!;
    private ColorRect _blackRect = null!;
    private ColorRect _heatRect = null!;
    private ShaderMaterial _descentMaterial = null!;
    private ShaderMaterial _terrainMaterial = null!;
    private string _terrainShaderPath = string.Empty;
    private PlanetType _terrainType = (PlanetType)(-1);
    private int _tintedBody = -1;
    private float _seed;

    /// <summary>
    /// Занимает ли оверлей экран полностью в данный момент (3D-сцену полосы P можно скрывать).
    /// На шторке входа/выхода 3D-вид остаётся позади для бесшовного перехода.
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности [0, 1].</param>
    public static bool IsOverlayOpaque(LandingPhase phase, double progress) => phase switch
    {
        LandingPhase.Descent => progress >= FadeInSwitch,
        LandingPhase.Landed => false,
        LandingPhase.Takeoff => progress >= TakeoffDescentStart && progress < TakeoffShaderEnd,
        _ => false,
    };

    /// <summary>
    /// Должна ли быть видна 3D-сцена поверхности: на площадке (<see cref="LandingPhase.Landed"/>)
    /// и в самом начале взлёта до перехода на шейдерный оверлей (Liftoff, прогресс &lt; 0.08).
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности [0, 1].</param>
    public static bool ShowsSurfaceWorld(LandingPhase phase, double progress)
        => phase == LandingPhase.Landed || (phase == LandingPhase.Takeoff && progress < TakeoffSurfaceEnd);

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
        double progress = landing.Progress;

        OverlayMode mode;
        double curtain = 0.0;
        double descentProgress = 0.0;
        double heat = 0.0;

        switch (landing.Phase)
        {
            case LandingPhase.Descent:
                heat = Clamp01(landing.EntryHeat);
                if (progress < FadeInStart)
                {
                    HideOverlay();
                    return;
                }

                if (progress < FadeInSwitch)
                {
                    // 3D-вид планеты плавно закрывается чёрной шторкой.
                    mode = OverlayMode.Hidden;
                    curtain = SmoothStep(FadeInStart, FadeInSwitch, progress);
                }
                else if (progress < FadeInEnd)
                {
                    mode = OverlayMode.Descent;
                    descentProgress = (progress - DescentShaderStart) / (1.0 - DescentShaderStart);
                    curtain = 1.0 - SmoothStep(FadeInSwitch, FadeInEnd, progress);
                }
                else if (progress < TerrainFadeStart)
                {
                    mode = OverlayMode.Descent;
                    descentProgress = (progress - DescentShaderStart) / (1.0 - DescentShaderStart);
                }
                else if (progress < TerrainSwitch)
                {
                    mode = OverlayMode.Descent;
                    descentProgress = (progress - DescentShaderStart) / (1.0 - DescentShaderStart);
                    curtain = SmoothStep(TerrainFadeStart, TerrainSwitch, progress);
                }
                else if (progress < TerrainFadeEnd)
                {
                    mode = OverlayMode.Terrain;
                    curtain = 1.0 - SmoothStep(TerrainSwitch, TerrainFadeEnd, progress);
                }
                else
                {
                    mode = OverlayMode.Terrain;
                }

                break;

            case LandingPhase.Landed:
                // На поверхности показывает настоящая 3D-сцена участка (SurfaceWorldView), а не 2D-пейзаж.
                HideOverlay();
                return;

            case LandingPhase.Takeoff:
                if (progress < TakeoffSurfaceEnd)
                {
                    // 3D-поверхность видна позади, плавно закрывается чёрной шторкой.
                    mode = OverlayMode.Hidden;
                    curtain = SmoothStep(0.0, TakeoffSurfaceEnd, progress);
                }
                else if (progress < TakeoffDescentStart)
                {
                    mode = OverlayMode.Descent;
                    descentProgress = 1.0;
                    curtain = 1.0 - SmoothStep(TakeoffSurfaceEnd, TakeoffDescentStart, progress);
                }
                else if (progress < TakeoffFadeStart)
                {
                    mode = OverlayMode.Descent;
                    descentProgress = 1.0 - ((progress - TakeoffDescentStart) / (TakeoffShaderEnd - TakeoffDescentStart));
                }
                else if (progress < TakeoffShaderEnd)
                {
                    mode = OverlayMode.Descent;
                    descentProgress = 1.0 - ((progress - TakeoffDescentStart) / (TakeoffShaderEnd - TakeoffDescentStart));
                    curtain = SmoothStep(TakeoffFadeStart, TakeoffShaderEnd, progress);
                }
                else if (progress < TakeoffFadeEnd)
                {
                    // Шторка уходит, открывая 3D-вид планеты в полосе P.
                    mode = OverlayMode.Hidden;
                    curtain = 1.0 - SmoothStep(TakeoffShaderEnd, TakeoffFadeEnd, progress);
                }
                else
                {
                    HideOverlay();
                    return;
                }

                break;

            default:
                HideOverlay();
                return;
        }

        descentProgress = Clamp01(descentProgress);
        curtain = Clamp01(curtain);
        Visible = true;
        float resolutionWidth = (float)GetViewport().GetVisibleRect().Size.X;
        float resolutionHeight = (float)GetViewport().GetVisibleRect().Size.Y;
        var resolution = new Vector2(
            resolutionWidth > 1.0f ? resolutionWidth : 640.0f,
            resolutionHeight > 1.0f ? resolutionHeight : 480.0f);

        _descentRect.Visible = mode == OverlayMode.Descent;
        _terrainRect.Visible = mode == OverlayMode.Terrain;

        if (_descentRect.Visible)
        {
            if (_tintedBody != landing.BodyIndex)
            {
                _tintedBody = landing.BodyIndex;
                _seed = (float)(planet.Seed % 100000UL) + ((float)(landing.SiteSeed % 1000UL) * 0.001f);
                ApplyDescentTint(planet);
            }

            _descentMaterial.SetShaderParameter("progress", (float)descentProgress);
            _descentMaterial.SetShaderParameter("seed", _seed);
            _descentMaterial.SetShaderParameter("resolution", resolution);
            _descentMaterial.SetShaderParameter("quality", ShaderQuality);
        }

        if (_terrainRect.Visible)
        {
            EnsureTerrainMaterial(planet.Type, landing.SiteKind);
            if (_terrainMaterial is not null)
            {
                _seed = (float)(planet.Seed % 100000UL) + ((float)(landing.SiteSeed % 1000UL) * 0.001f);
                _terrainMaterial.SetShaderParameter("seed", _seed);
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
        _heatRect.Visible = mode == OverlayMode.Descent && heatAlpha > AlphaEpsilon;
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

    private void EnsureTerrainMaterial(PlanetType type, LandingSiteKind siteKind)
    {
        string path = TerrainShaderPath(type, siteKind);
        if (_terrainMaterial is not null && _terrainType == type && _terrainShaderPath == path)
        {
            return;
        }

        _terrainType = type;
        _terrainShaderPath = path;
        _terrainMaterial = new ShaderMaterial { Shader = LoadShader(path) };
        ApplyTerrainVariant(_terrainMaterial, type);
        _terrainRect.Material = _terrainMaterial;
    }

    private void ApplyDescentTint(PlanetData planet)
    {
        PlanetVisuals.Palette palette = PlanetVisuals.For(planet.Type);
        _descentMaterial.SetShaderParameter("col_air", palette.Atmosphere.Lightened(0.08f));
        _descentMaterial.SetShaderParameter("col_zenith", palette.Atmosphere.Darkened(0.55f));
        _descentMaterial.SetShaderParameter("col_sea", palette.Deep);
        _descentMaterial.SetShaderParameter("col_sea_sss", palette.Deep.Lerp(palette.Atmosphere, 0.5f));
        _descentMaterial.SetShaderParameter("col_ice", palette.Land.Lerp(palette.High, 0.35f));
        _descentMaterial.SetShaderParameter("col_snow", palette.High);
        _descentMaterial.SetShaderParameter("col_cloud", palette.Atmosphere.Lerp(Colors.White, 0.55f));
        _descentMaterial.SetShaderParameter("col_ambient", palette.Atmosphere.Darkened(0.35f));
    }

    private static void ApplyTerrainVariant(ShaderMaterial material, PlanetType type)
    {
        // Для токсичных и радиоактивных миров перекрашиваем «бесплодный» шейдер в зелёно-жёлтую гамму.
        switch (type)
        {
            case PlanetType.Ice:
                // Лунный шейдер по умолчанию тёмный; для ледяного мира подсвечиваем светлее и мягче.
                material.SetShaderParameter("surface_grey", 1.0f);
                material.SetShaderParameter("exposure", 1.35f);
                material.SetShaderParameter("grain_amount", 0.08f);
                material.SetShaderParameter("fast_detail", true);
                break;

            case PlanetType.Toxic:
                material.SetShaderParameter("rock_color", new Color(0.16f, 0.24f, 0.10f));
                material.SetShaderParameter("curvature_color", new Color(0.35f, 0.55f, 0.15f));
                material.SetShaderParameter("fog_color_a", new Color(0.25f, 0.35f, 0.10f));
                material.SetShaderParameter("fog_color_b", new Color(0.55f, 0.65f, 0.25f));
                material.SetShaderParameter("sun_color", new Color(0.85f, 0.95f, 0.55f));
                material.SetShaderParameter("star_color", new Color(0.80f, 1.00f, 0.60f));
                break;

            case PlanetType.Radioactive:
                material.SetShaderParameter("rock_color", new Color(0.12f, 0.16f, 0.08f));
                material.SetShaderParameter("curvature_color", new Color(0.50f, 0.65f, 0.20f));
                material.SetShaderParameter("fog_color_a", new Color(0.20f, 0.30f, 0.10f));
                material.SetShaderParameter("fog_color_b", new Color(0.50f, 0.70f, 0.25f));
                material.SetShaderParameter("sun_color", new Color(0.90f, 1.00f, 0.55f));
                material.SetShaderParameter("star_color", new Color(0.75f, 1.00f, 0.65f));
                break;
        }
    }

    private static string TerrainShaderPath(PlanetType type, LandingSiteKind siteKind) => type switch
    {
        PlanetType.Oceanic => "res://assets/shaders/landing_coast_terrain.gdshader",
        PlanetType.Jungle => "res://assets/shaders/landing_forest_terrain.gdshader",
        PlanetType.Volcanic => "res://assets/shaders/landing_red_terrain.gdshader",
        PlanetType.Desert => "res://assets/shaders/landing_sand_terrain.gdshader",
        PlanetType.Rocky => "res://assets/shaders/landing_barren_terrain.gdshader",
        PlanetType.Ice => "res://assets/shaders/landing_moon_terrain.gdshader",
        PlanetType.Exotic => "res://assets/shaders/landing_mountain_terrain.gdshader",
        PlanetType.Toxic or PlanetType.Radioactive => "res://assets/shaders/landing_barren_terrain.gdshader",
        _ => siteKind == LandingSiteKind.Pad
            ? "res://assets/shaders/landing_barren_terrain.gdshader"
            : "res://assets/shaders/landing_barren_terrain.gdshader",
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

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        double x = Clamp01((value - edge0) / (edge1 - edge0));
        return x * x * (3.0 - (2.0 * x));
    }

    private static double Clamp01(double value) => value <= 0.0 ? 0.0 : value >= 1.0 ? 1.0 : value;
}
