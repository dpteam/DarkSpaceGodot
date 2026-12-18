using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Звёздное небо полёта: чистое ядро (StarfieldPlan) решает, сколько звёзд и какого размера/цвета
// живёт в каждой оболочке глубины, а этот partial только перекладывает план в юниформы
// assets/shaders/space_sky.gdshader и раз в кадр обновляет параллакс и минимальный след звезды.
// Правил симуляции здесь нет — только чтение снимка (AGENT.md §3: логика в Core, представление тонкое).
public partial class SystemFlightView
{
    private const string UniformSkySeed = "seed";
    private const string UniformStarDensity = "star_density";
    private const string UniformLowSpec = "low_spec";
    private const string UniformStarLayerDensity = "star_layer_density";
    private const string UniformStarLayerCells = "star_layer_cells";
    private const string UniformStarLayerSize = "star_layer_size";
    private const string UniformStarLayerBrightness = "star_layer_brightness";
    private const string UniformStarLayerTemperature = "star_layer_temperature";
    private const string UniformStarLayerParallax = "star_layer_parallax";
    private const string UniformStarParallax = "star_parallax";
    private const string UniformStarPixelAngle = "star_pixel_angle";
    private const string UniformStarMinPixels = "star_min_pixels";
    private const string StarfieldLogCategory = "Starfield";

    // Сид неба заворачивается в 100 000: шейдер считает хэши от дробной части, огромный WorldSeed
    // терял бы точность во float (прежнее поведение, вынесено в именованную константу).
    private const float SkySeedModulus = 100000.0f;
    private const float FallbackRenderHeight = 480.0f;
    private const float MinRenderHeight = 64.0f;
    // Порог публикации юниформ: не дёргаем материал неба (и радиационную карту) зря на слабых GPU.
    private const double PixelAnglePushRatio = 0.02;
    private const double ParallaxPushEpsilon = 0.0002;

    private StarfieldPlan? _starfield;
    private Vector3D _starParallax = Vector3D.Zero;
    private double _starPixelAngle = 0.0011;
    private bool _starPixelAnglePushed;

    /// <summary>
    /// Строит детерминированный план звёздного неба из мирового сида и выставляет его оболочки в
    /// материал неба. Вызывается из <see cref="BuildSpaceEnvironment"/> до первого кадра.
    /// </summary>
    /// <param name="skyMaterial">Материал <c>space_sky.gdshader</c>.</param>
    private void SetupStarfield(ShaderMaterial skyMaterial)
    {
        ArgumentNullException.ThrowIfNull(skyMaterial);
        _starfield = StarfieldPlan.Create(GameContext.GetOrCreate().WorldSeed, FlightQuality.LowSpecShaders);
        _starPixelAngle = StarfieldRenderMath.PixelAngleRadians(BaseFov, FallbackRenderHeight);
        skyMaterial.SetShaderParameter(UniformStarPixelAngle, (float)_starPixelAngle);
        skyMaterial.SetShaderParameter(
            UniformStarMinPixels,
            StarfieldRenderMath.MinPixelFootprint(FlightQuality.LowSpecShaders));
        _starPixelAnglePushed = true;
        PushStarfieldLayers(skyMaterial);
        Log.Info(StarfieldLogCategory, $"Небо: {_starfield.Describe()}.");
    }

    /// <summary>
    /// Пересобирает оболочки под изменившийся класс устройства (LowSpec) и применяет их к небу.
    /// План детерминирован, поэтому повторный вызов с теми же входами ничего не меняет по смыслу.
    /// </summary>
    /// <param name="lowSpec">true — щадящий режим шейдера неба (<c>low_spec</c>).</param>
    private void ApplyStarfieldPlan(bool lowSpec)
    {
        if (_skyMaterial is null)
        {
            return;
        }

        _starfield = StarfieldPlan.Create(GameContext.GetOrCreate().WorldSeed, lowSpec);
        _skyMaterial.SetShaderParameter(UniformStarMinPixels, StarfieldRenderMath.MinPixelFootprint(lowSpec));
        PushStarfieldLayers(_skyMaterial);
    }

    /// <summary>Выставляет оболочки плана в материал неба как векторы <c>star_layer_*</c>.</summary>
    /// <param name="material">Материал неба.</param>
    private void PushStarfieldLayers(ShaderMaterial material)
    {
        StarfieldPlan plan = _starfield
            ?? throw new InvalidOperationException("План звёздного неба не построен: сначала SetupStarfield.");
        StarfieldLayer near = LayerOrDefault(plan, 0);
        StarfieldLayer mid = LayerOrDefault(plan, 1);
        StarfieldLayer far = LayerOrDefault(plan, 2);
        material.SetShaderParameter(
            UniformStarLayerDensity,
            new Vector3(near.Density, mid.Density, far.Density));
        material.SetShaderParameter(
            UniformStarLayerCells,
            new Vector3(near.CellCount, mid.CellCount, far.CellCount));
        material.SetShaderParameter(
            UniformStarLayerSize,
            new Vector3(near.SizeScale, mid.SizeScale, far.SizeScale));
        material.SetShaderParameter(
            UniformStarLayerBrightness,
            new Vector3(near.Brightness, mid.Brightness, far.Brightness));
        material.SetShaderParameter(
            UniformStarLayerTemperature,
            new Vector3((float)near.TemperatureK, (float)mid.TemperatureK, (float)far.TemperatureK));
        material.SetShaderParameter(
            UniformStarLayerParallax,
            new Vector3(near.ParallaxWeight, mid.ParallaxWeight, far.ParallaxWeight));
    }

    /// <summary>Оболочка плана по индексу; отсутствующая (LowSpec) — выключенная.</summary>
    private static StarfieldLayer LayerOrDefault(StarfieldPlan plan, int index)
        => index >= 0 && index < plan.LayerCount
            ? plan.Layers[index]
            : default;

    /// <summary>
    /// Обновляет параллакс оболочек и минимальный след звезды по снимку мира: ближние звёзды
    /// смещаются против движения сильнее дальних (подсказка глубины), а субпиксельные звёзды
    /// получают след не тоньше <see cref="StarfieldRenderMath.MinPixelFootprint"/> пикселя.
    /// </summary>
    /// <remarks>
    /// Космическое небо живёт только в вакууме: в посадке/на поверхности окружение подменяется
    /// небом планеты, поэтому параллакс сбрасывается в ноль и в кадр поверхности не попадает.
    /// </remarks>
    /// <param name="s">Презентационный снимок текущего кадра.</param>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void UpdateStarfieldShading(SimulationSnapshot s, double delta)
    {
        if (_skyMaterial is null || _starfield is null || _camera is null)
        {
            return;
        }

        if (_currentBand == FlightRenderBand.Landing || s.Landing.Phase != LandingPhase.None)
        {
            if (_starParallax.Length > 0.0)
            {
                _starParallax = Vector3D.Zero;
                _skyMaterial.SetShaderParameter(UniformStarParallax, Vector3.Zero);
            }

            return;
        }

        double pixelAngle = StarfieldRenderMath.PixelAngleRadians(_camera.Fov, RenderHeightPixels());
        if (!_starPixelAnglePushed || Math.Abs(pixelAngle - _starPixelAngle) > _starPixelAngle * PixelAnglePushRatio)
        {
            _starPixelAngle = pixelAngle;
            _starPixelAnglePushed = true;
            _skyMaterial.SetShaderParameter(UniformStarPixelAngle, (float)pixelAngle);
        }

        Vector3D target = StarfieldRenderMath.Parallax(s.Velocity, ShipPhysicsProfile.Default.MaxSpeed);
        Vector3D next = StarfieldRenderMath.Smooth(_starParallax, target, delta);
        if ((next - _starParallax).Length > ParallaxPushEpsilon)
        {
            _starParallax = next;
            _skyMaterial.SetShaderParameter(UniformStarParallax, ToGodot(next));
        }
    }

    /// <summary>
    /// Высота 3D-буфера в пикселях рендера: экранная высота, умноженная на масштаб буфера
    /// (<c>Scaling3DScale</c>). При масштабе 0.5 пиксель вдвое крупнее — след звезды шире.
    /// </summary>
    private double RenderHeightPixels()
    {
        Viewport? viewport = GetViewport();
        if (viewport is null)
        {
            return FallbackRenderHeight;
        }

        double height = viewport.GetVisibleRect().Size.Y;
        double scale = Math.Clamp(viewport.Scaling3DScale, 0.25f, 1.0f);
        double renderHeight = height * scale;
        return renderHeight >= MinRenderHeight ? renderHeight : FallbackRenderHeight;
    }
}
