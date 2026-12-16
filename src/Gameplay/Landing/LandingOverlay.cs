using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Landing;

/// <summary>
/// Атмосферный оверлей посадки/взлёта: полупрозрачная дымка стыка «полёт ↔ площадка» и тепловой
/// тинт входа в атмосферу. Цвета берутся из <see cref="LandingVisualIdentity"/> (единая палитра
/// планеты), поэтому оверлей не рисует собственную планету и не подменяет мир.
/// </summary>
/// <remarks>
/// <para>
/// Живёт на <see cref="CanvasLayer"/> с layer = 0: выше 3D-вида, ниже HUD (layer 1), WarpOverlay (90)
/// и PS1-постобработки.
/// </para>
/// <para>
/// Раньше оверлей показывал полноэкранные 2D-пейзажи (<c>landing_descent.gdshader</c> и
/// <c>landing_*_terrain.gdshader</c>) и переключал их чёрной шторкой. Из-за этого игрок видел
/// три разные «планеты» подряд (сфера полёта → 2D-снижение → 2D-пейзаж касания → 3D-площадка).
/// Теперь единственная «картинка планеты» — 3D-мир (<c>SurfaceWorldView</c> или сцена полёта),
/// а оверлей лишь проявляет/рассеивает дымку цвета палитры ровно в момент стыка слоёв
/// (см. <see cref="LandingTransitionPolicy"/>).
/// </para>
/// </remarks>
public partial class LandingOverlay : CanvasLayer
{
    /// <summary>Слой CanvasLayer: выше 3D, ниже HUD (1), Warp (90) и PS1.</summary>
    public const int OverlayCanvasLayer = 0;

    private const float HeatTintAlpha = 0.22f;
    private const float AlphaEpsilon = 0.004f;

    private ColorRect _hazeRect = null!;
    private ColorRect _heatRect = null!;
    private string _visualKey = string.Empty;
    private LandingVisualIdentity? _identity;

    /// <summary>
    /// Полностью ли дымка перекрывает экран в данный момент (3D-сцену под ней можно не рисовать).
    /// Вне пика дымки 3D-вид всегда остаётся позади.
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности [0, 1].</param>
    public static bool IsOverlayOpaque(LandingPhase phase, double progress)
        => LandingTransitionPolicy.Evaluate(phase, progress).OverlayOpaque;

    /// <summary>
    /// Должна ли быть видна 3D-сцена поверхности: от входа в атмосферу (<see cref="LandingTransitionPolicy.DescentHandoffProgress"/>)
    /// через касание и поверхность до начала выхода на орбиту (<see cref="LandingTransitionPolicy.TakeoffHandoffProgress"/>).
    /// </summary>
    /// <param name="phase">Фаза посадки/взлёта.</param>
    /// <param name="progress">Прогресс последовательности [0, 1].</param>
    public static bool ShowsSurfaceWorld(LandingPhase phase, double progress)
        => LandingTransitionPolicy.Evaluate(phase, progress).ShowsSurface3D;

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = OverlayCanvasLayer;
        Visible = false;

        // Тепловой тинт снизу, атмосферная дымка поверх него.
        _heatRect = CreateFullRect("Heat", null);
        _heatRect.Visible = false;
        AddChild(_heatRect);

        _hazeRect = CreateFullRect("Haze", null);
        _hazeRect.Visible = false;
        AddChild(_hazeRect);
    }

    /// <summary>
    /// Обновляет атмосферный слой по текущему (интерполированному) снимку; при отсутствии дымки и
    /// нагрева прячет его, оставляя 3D-мир открытым.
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

        // Все пороги, дымка и режимы перехода вычисляются чистым Core-сервисом.
        LandingTransitionFrame frame = LandingTransitionPolicy.Evaluate(landing);
        float haze = (float)Clamp01(frame.HazeOpacity01);
        float heat = landing.Phase == LandingPhase.Descent && frame.SurfaceVisible
            ? (float)Clamp01(landing.EntryHeat)
            : 0.0f;
        float heatAlpha = heat * HeatTintAlpha;
        bool showHaze = haze > AlphaEpsilon;
        bool showHeat = heatAlpha > AlphaEpsilon;
        if (!showHaze && !showHeat)
        {
            HideOverlay();
            return;
        }

        Visible = true;

        _heatRect.Visible = showHeat;
        if (showHeat)
        {
            Color heatColor = ToColor(identity.Look.EntryHeatColor);
            _heatRect.Color = new Color(heatColor.R, heatColor.G, heatColor.B, heatAlpha);
        }

        _hazeRect.Visible = showHaze;
        if (showHaze)
        {
            Color hazeColor = ToColor(identity.Look.Haze);
            _hazeRect.Color = new Color(hazeColor.R, hazeColor.G, hazeColor.B, haze);
        }
    }

    /// <summary>Прячет атмосферный слой и сбрасывает видимость.</summary>
    public void HideOverlay()
    {
        if (!Visible)
        {
            return;
        }

        Visible = false;
        _hazeRect.Visible = false;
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
        return identity;
    }

    private static Color ToColor(RgbColor color) => PlanetVisuals.ToColor(color);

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

    private static double Clamp01(double value) => value <= 0.0 ? 0.0 : value >= 1.0 ? 1.0 : value;
}
