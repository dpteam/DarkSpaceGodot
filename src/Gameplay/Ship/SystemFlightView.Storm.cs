using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Phase 1: грозовые облака и молнии на сфере планеты (вид с орбиты/в полёте).
//
// Слой presentation-only: шейдеры assets/shaders/orbital_storm_clouds.gdshader и
// orbital_cloud_shadow.gdshader, данные — чистый модуль src/Core/Atmosphere/Storms/**.
// SimulationSnapshot, digest v9, golden, сеть, сохранения и симуляция не затрагиваются:
// облака строятся из (planetSeed, тип) тем же генератором состава атмосферы, что и посадка,
// а расписание вспышек — детерминированная функция (сид, SimTime, качественный тир).
public partial class SystemFlightView
{
    private const string StormLogCategory = "OrbitalStorm";

    /// <summary>Радиус облачной оболочки относительно сферы планеты (над поверхностью).</summary>
    private const float StormCloudShellScale = 1.018f;

    /// <summary>Радиус сферы теней облаков (чуть выше поверхности, ниже облаков).</summary>
    private const float StormShadowShellScale = 1.004f;

    /// <summary>Сколько ячеек бурь передаётся в шейдер максимум (ограничение uniform-ов).</summary>
    private const int MaxShaderStormCells = 4;

    /// <summary>Одна планета с грозовым слоем: узлы, материалы, профиль и бюджет.</summary>
    private sealed class OrbitalStormVisual
    {
        public int BodyIndex;

        public MeshInstance3D CloudNode = null!;

        public ShaderMaterial CloudMaterial = null!;

        public MeshInstance3D? ShadowNode;

        public ShaderMaterial? ShadowMaterial;

        public OrbitalStormProfile Profile = OrbitalStormProfile.None;

        public OrbitalStormQuality Quality;

        public int CellsUsed;

        public bool ShadowEnabled;
    }

    private readonly List<OrbitalStormVisual> _stormVisuals = new();

    /// <summary>
    /// Строит грозовые облачные слои для всех планет системы с облачной атмосферой.
    /// Вызывается из <see cref="BuildScene"/> сразу после создания сфер планет.
    /// </summary>
    private void BuildOrbitalStormLayers()
    {
        _stormVisuals.Clear();
        OrbitalStormQuality quality = OrbitalStormQuality.From(
            SeamlessQuality.AtmosphereQuality,
            SeamlessQuality.TextureDetail,
            PlatformProfile.LowSpec,
            SeamlessQuality.PowerSaving);
        if (!quality.Enabled)
        {
            Log.Info(StormLogCategory, "Грозовой слой выключен настройками качества.");
            return;
        }

        Shader? cloudShader = GD.Load<Shader>("res://assets/shaders/orbital_storm_clouds.gdshader");
        Shader? shadowShader = quality.CloudShadows
            ? GD.Load<Shader>("res://assets/shaders/orbital_cloud_shadow.gdshader")
            : null;
        if (cloudShader is null)
        {
            Log.Warning(StormLogCategory, "Шейдер грозовых облаков не загрузился — слой пропущен.");
            return;
        }

        Color starColor = PlanetVisuals.Star(_model.System.Star).Color.Lightened(0.2f);
        int stormyWorlds = 0;
        int lightningWorlds = 0;
        int cellSegments = quality.Tier >= OrbitalStormTier.High ? 48 : 32;
        int cellRings = quality.Tier >= OrbitalStormTier.High ? 24 : 16;

        for (int i = 0; i < _planetNodes.Count; i++)
        {
            SystemBody body = _model.Body(i);
            OrbitalStormProfile profile;
            try
            {
                AtmosphereEnvironment environment = AtmosphereGenerator.Generate(
                    body.Planet.Seed,
                    body.Planet.Seed,
                    body.Planet.Type);
                profile = OrbitalStormModel.Derive(body.Planet.Seed, environment);
            }
            catch (ArgumentOutOfRangeException)
            {
                // Неизвестный тип планеты: без облачного слоя, но без падения полёта.
                continue;
            }

            if (!profile.HasClouds)
            {
                continue;
            }

            int cellsUsed = Math.Min(MaxShaderStormCells, Math.Max(1, profile.Cells.Count));
            if (quality.Tier <= OrbitalStormTier.Low)
            {
                cellsUsed = 1;
            }
            else if (quality.Tier == OrbitalStormTier.Medium)
            {
                cellsUsed = Math.Min(2, cellsUsed);
            }

            var material = new ShaderMaterial { Shader = cloudShader };
            ApplyStormShapeUniforms(material, profile, quality, cellsUsed);
            material.SetShaderParameter("light_color", starColor);
            material.SetShaderParameter("bolt_power", 1.55f);
            material.SetShaderParameter("bolt_width", (float)quality.BoltWidth);
            material.SetShaderParameter("glow_quality", quality.GlowQuality);
            material.SetShaderParameter("night_bounce", 0.16f + (0.10f * (float)profile.CloudOpacity01));

            var cloudNode = new MeshInstance3D
            {
                Name = "StormClouds",
                Mesh = new SphereMesh
                {
                    Radius = 1.0f,
                    Height = 2.0f,
                    RadialSegments = cellSegments,
                    Rings = cellRings,
                },
                MaterialOverride = material,
                Scale = Vector3.One * StormCloudShellScale,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _planetNodes[i].AddChild(cloudNode);

            MeshInstance3D? shadowNode = null;
            ShaderMaterial? shadowMaterial = null;
            if (shadowShader is not null && quality.CloudShadows)
            {
                shadowMaterial = new ShaderMaterial { Shader = shadowShader };
                ApplyStormShapeUniforms(shadowMaterial, profile, quality, cellsUsed);
                shadowMaterial.SetShaderParameter("shadow_strength", (float)quality.ShadowStrength);
                shadowNode = new MeshInstance3D
                {
                    Name = "StormCloudShadow",
                    Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 32, Rings = 16 },
                    MaterialOverride = shadowMaterial,
                    Scale = Vector3.One * StormShadowShellScale,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                _planetNodes[i].AddChild(shadowNode);
            }

            _stormVisuals.Add(new OrbitalStormVisual
            {
                BodyIndex = i,
                CloudNode = cloudNode,
                CloudMaterial = material,
                ShadowNode = shadowNode,
                ShadowMaterial = shadowMaterial,
                Profile = profile,
                Quality = quality,
                CellsUsed = cellsUsed,
                ShadowEnabled = shadowNode is not null,
            });

            stormyWorlds++;
            if (profile.HasLightning && profile.FlashesPerMinute > 0.0)
            {
                lightningWorlds++;
                Log.Info(
                    StormLogCategory,
                    $"Планета {i} «{body.Planet.Name}» ({profile.StormCode}): "
                    + $"облака {profile.CloudCoverage01:0.00}/{profile.CloudOpacity01:0.00}, "
                    + $"разряды до {profile.FlashesPerMinute:0}/мин, ячеек {cellsUsed}, ячеек профиля {profile.Cells.Count}.");
            }
        }

        Log.Info(
            StormLogCategory,
            $"Грозовой слой: миров с облаками {stormyWorlds}, с молниями {lightningWorlds}, "
            + $"бюджет [{quality.Describe()}], LowSpec={PlatformProfile.LowSpec}.");
    }

    /// <summary>
    /// Выставляет общие uniform-ы формы слоя (одинаковые для облаков и теней: иначе тень
    /// «съедет» с облаком).
    /// </summary>
    private static void ApplyStormShapeUniforms(
        ShaderMaterial material,
        OrbitalStormProfile profile,
        OrbitalStormQuality quality,
        int cellsUsed)
    {
        material.SetShaderParameter("oc_seed", (float)(profile.Seed % 9973UL) * 0.0137f);
        material.SetShaderParameter("oc_speed", (float)(0.006 + (0.010 * profile.Storm01)));
        material.SetShaderParameter("oc_band_speed", (float)(0.004 + (0.010 * profile.CloudOpacity01)));
        material.SetShaderParameter("oc_coverage", (float)profile.CloudCoverage01);
        material.SetShaderParameter("oc_density", (float)Math.Clamp(0.45 + (0.65 * profile.CloudDensity01), 0.2, 1.0));
        material.SetShaderParameter("oc_opacity", (float)Math.Clamp(0.25 + (0.80 * profile.CloudOpacity01), 0.1, 1.0));
        material.SetShaderParameter("oc_storm", (float)profile.Storm01);
        material.SetShaderParameter("oc_style", profile.CloudStyle);
        material.SetShaderParameter("oc_detail", Math.Clamp(quality.CloudOctaves - 2, 0, 2));
        material.SetShaderParameter("oc_layers", quality.CloudLayers);
        material.SetShaderParameter("oc_cell_count", cellsUsed);
        material.SetShaderParameter("oc_cell_spin", 0.02f + (0.06f * (float)profile.Storm01));
        material.SetShaderParameter("cloud_color", StormColor(profile.CloudColor));
        material.SetShaderParameter("cloud_base_color", StormColor(profile.CloudBaseColor));
        material.SetShaderParameter("sunset_color", StormColor(profile.SunsetColor));
        material.SetShaderParameter("bolt_color", StormColor(profile.BoltColor));

        for (int cellIndex = 0; cellIndex < MaxShaderStormCells; cellIndex++)
        {
            OrbitalStormCell cell = cellIndex < cellsUsed && cellIndex < profile.Cells.Count
                ? profile.Cells[cellIndex]
                : default;
            var packed = new Vector4(
                Mathf.DegToRad((float)cell.LatitudeDeg),
                Mathf.DegToRad((float)cell.LongitudeDeg),
                Mathf.DegToRad((float)cell.RadiusDeg),
                (float)cell.Strength01);
            string name = cellIndex switch
            {
                0 => "oc_cell_a",
                1 => "oc_cell_b",
                2 => "oc_cell_c",
                _ => "oc_cell_d",
            };
            material.SetShaderParameter(name, packed);
        }
    }

    /// <summary>Переводит цвет ядра атмосферы в Godot <see cref="Color"/> (display-referred 1:1).</summary>
    private static Color StormColor(AtmosphereColor color)
        => new((float)color.R, (float)color.G, (float)color.B);

    /// <summary>
    /// Обновляет облачный слой и молнии каждый кадр: сторона дня, видимость по LOD/полосе,
    /// текущий кадр разрядов из чистого расписания.
    /// </summary>
    /// <param name="time">Время мира, секунды (из снимка).</param>
    /// <param name="band">Текущая полоса рендера.</param>
    /// <param name="planetFarKm">Дальняя плоскость полосы P (для отсечения сжатых планет).</param>
    private void UpdateOrbitalStormLayers(double time, FlightRenderBand band, double planetFarKm)
    {
        if (_stormVisuals.Count == 0)
        {
            return;
        }

        bool orbitBand = band == FlightRenderBand.Orbit;
        bool planetBand = band == FlightRenderBand.Planet;
        for (int index = 0; index < _stormVisuals.Count; index++)
        {
            OrbitalStormVisual visual = _stormVisuals[index];
            int bodyIndex = visual.BodyIndex;
            if (bodyIndex < 0 || bodyIndex >= _planetNodes.Count || bodyIndex >= _model.BodyCount)
            {
                continue;
            }

            bool visible = orbitBand ? SeamlessBodyVisible(bodyIndex) : planetBand && bodyIndex == _bandPlanet;
            if (visible && planetBand)
            {
                // Та же логика, что у атмосферной оболочки: у сжатой/далёкой планеты слой
                // даёт z-fighting и лишний fill-rate — прячем его.
                Vector3D bodyAu = _model.BodyPosition(bodyIndex, time);
                Vector3D shipAu = _seamlessFocusShipAu;
                double distanceKm = (bodyAu - shipAu).Length * FlightScaleBands.AuKm;
                double radiusKm = _model.BodyRadius(bodyIndex) * FlightScaleBands.AuKm;
                BodyPlacement placement = FlightScaleBands.PlanetPlacement(distanceKm, radiusKm, planetFarKm);
                visible = !placement.Compressed && distanceKm < 60.0 * radiusKm;
            }

            visual.CloudNode.Visible = visible;
            if (visual.ShadowNode is not null)
            {
                visual.ShadowNode.Visible = visible;
            }

            if (!visible)
            {
                continue;
            }

            Vector3D bodyPositionAu = _model.BodyPosition(bodyIndex, time);
            Vector3 sunDirection = ToGodot((Vector3D.Zero - bodyPositionAu).Normalized());
            visual.CloudMaterial.SetShaderParameter("sun_direction", sunDirection);
            if (visual.ShadowMaterial is not null)
            {
                // Тень считается в пространстве объекта: переводим мировое направление на звезду.
                Basis basis = _planetNodes[bodyIndex].GlobalTransform.Basis.Orthonormalized();
                Vector3 sunObject = (basis.Inverse() * sunDirection).Normalized();
                visual.ShadowMaterial.SetShaderParameter("sun_object", sunObject);
            }

            OrbitalLightningFrame frame = OrbitalStormModel.SampleLightning(visual.Profile, time, visual.Quality);
            visual.CloudMaterial.SetShaderParameter("oc_bolt_count", frame.BoltCount);
            visual.CloudMaterial.SetShaderParameter("sheet_glow", (float)frame.Sheet01);
            for (int bolt = 0; bolt < OrbitalStormModel.MaxBoltsPerFrame; bolt++)
            {
                OrbitalLightningBolt data = frame.BoltAt(bolt);
                var packed = new Vector4(
                    Mathf.DegToRad((float)data.LatitudeDeg),
                    Mathf.DegToRad((float)data.LongitudeDeg),
                    (float)data.Intensity01,
                    (float)data.Seed01);
                string name = bolt switch
                {
                    0 => "oc_bolt_a",
                    1 => "oc_bolt_b",
                    _ => "oc_bolt_c",
                };
                visual.CloudMaterial.SetShaderParameter(name, packed);
            }
        }
    }

    /// <summary>
    /// Профиль грозы планеты для сканера/HUD (индекс тела в модели системы).
    /// </summary>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <returns>Профиль или <see langword="null"/>, если у тела нет грозового слоя.</returns>
    public OrbitalStormProfile? StormProfile(int bodyIndex)
    {
        for (int i = 0; i < _stormVisuals.Count; i++)
        {
            if (_stormVisuals[i].BodyIndex == bodyIndex)
            {
                return _stormVisuals[i].Profile;
            }
        }

        return null;
    }

    /// <summary>Добавляет к строке цели короткий бейдж грозы (опасная погода для сканера/HUD).</summary>
    /// <param name="bodyIndex">Индекс тела-цели.</param>
    /// <param name="text">Текущая строка цели.</param>
    /// <returns>Строка с бейджем или без изменений.</returns>
    private string AppendStormBadge(int bodyIndex, string text)
    {
        string badge = OrbitalStormHud.Badge(StormProfile(bodyIndex));
        return badge.Length == 0 ? text : text + " · " + badge;
    }
}
