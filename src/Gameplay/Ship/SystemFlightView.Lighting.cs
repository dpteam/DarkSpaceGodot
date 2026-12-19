using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Lighting;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.MultiStar;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Visuals;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Phase 1: подключение чистого космического освещения (src/Core/Lighting/**) к рендеру полёта.
//
// Слой presentation-only: источники света, цвет/энергия DirectionalLight3D/OmniLight3D, ambient,
// униформы планетных шейдеров и space_sky. SimulationSnapshot, digest v9, golden, физика, команды,
// сеть и сохранения не затрагиваются: всё считается из уже существующих данных системы/снимка.
public partial class SystemFlightView
{
    private const string CosmicLightingLogCategory = "CosmicLighting";

    /// <summary>Как часто пересобирается сцена освещения (позиции тел/станции), секунды.</summary>
    private const double CosmicLightingContextRefreshSeconds = 0.5;

    /// <summary>Как часто пересчитывается план освещения интерьера (корабли/станции), секунды.</summary>
    private const double InteriorLightingRefreshSeconds = 0.35;

    /// <summary>Период обновления униформ планет (High): направление на звезду меняется медленно.</summary>
    private const int PlanetLightingUpdateFrames = 6;

    /// <summary>Период обновления униформ планет на LowSpec (ещё реже, один источник).</summary>
    private const int PlanetLightingUpdateFramesLow = 10;

    /// <summary>Радиус действия посадочного прожектора станции в полосе P, км.</summary>
    private const float StationLocalLightRangeKm = 6.0f;

    /// <summary>Сила света станции (канделы): прожекторы дока/окна, видимые на корпусе в P-полосе.</summary>
    private const double StationLuminousIntensityCandela = 6.0e8;

    /// <summary>Юниформа числа дополнительных солнечных дисков на небе.</summary>
    private const string UniformMultiSunCount = "multi_sun_count";

    /// <summary>Усиление дисков компаньонов на небе (компенсация малой площади диска).</summary>
    private const float MultiSunSkyGain = 1.6f;

    /// <summary>Минимальный угловой радиус диска на небе, рад (иначе звезда субпиксельная и мигает).</summary>
    private const double MultiSunMinAngularRadius = 0.0015;

    /// <summary>Максимальный угловой радиус диска на небе, рад (презентационный предел тесных пар).</summary>
    private const double MultiSunMaxAngularRadius = 0.06;

    /// <summary>Юниформы направлений/цвета/размера/яркости дисков (слоты 0..2).</summary>
    private static readonly string[] MultiSunDirectionUniforms = { "multi_sun_direction_0", "multi_sun_direction_1", "multi_sun_direction_2" };
    private static readonly string[] MultiSunColorUniforms = { "multi_sun_color_0", "multi_sun_color_1", "multi_sun_color_2" };
    private static readonly string[] MultiSunRadiusUniforms = { "multi_sun_radius_0", "multi_sun_radius_1", "multi_sun_radius_2" };
    private static readonly string[] MultiSunEnergyUniforms = { "multi_sun_energy_0", "multi_sun_energy_1", "multi_sun_energy_2" };

    private CosmicLightingModel? _cosmicLightingModel;
    private IReadOnlyList<StarLightSource> _cosmicStars = Array.Empty<StarLightSource>();
    private IReadOnlyList<ReflectedLightSource> _cosmicReflectors = Array.Empty<ReflectedLightSource>();
    private AtmosphereProfile?[] _cosmicAtmospheres = Array.Empty<AtmosphereProfile?>();
    private RenderPlanetLighting[] _planetLightPlans = Array.Empty<RenderPlanetLighting>();
    private LightingRenderBudget _lightingBudget = LightingRenderBudget.Default;
    private MultiStarRenderBudget _multiStarBudget = MultiStarRenderBudget.Full;
    private MultiStarSystem? _multiStarSystem;
    private IReadOnlyList<MultiStarSkyDisc> _multiStarSkyDiscs = Array.Empty<MultiStarSkyDisc>();
    private ulong _multiStarSeed;
    private ulong _lightingSystemSeed;
    private int _lightingBodyCount = -1;
    private double _lightingContextTimer;
    private double _interiorLightingTimer;
    private ulong _lightingPlanetFrame;
    private OmniLight3D? _stationLocalLight;
    private DirectionalLight3D? _secondarySunLight;
    private bool _lightingReady;

    /// <summary>
    /// Создаёт источники/контекст освещения и дополнительные узлы света (второе солнце, прожектор
    /// станции). Вызывается после <c>BuildScene</c>/<c>ApplyFlightQuality</c> в <c>_Ready</c>.
    /// </summary>
    private void SetupCosmicLighting()
    {
        if (_lightingReady || _model is null)
        {
            return;
        }

        _lightingBudget = ComputeLightingBudget();
        _multiStarBudget = MultiStarRenderBudget.From(PlatformProfile.LowSpec);
        EnsureMultiStarSystem();
        EnsureSecondarySunLight();
        EnsureStationLocalLight();
        RebuildCosmicLightingScene(0.0);
        _lightingPlanetFrame = (ulong)(PlanetLightingUpdateFrames - 1);
        _lightingReady = true;
        string star = _model.System.Star.ToString();
        string primary = _cosmicStars.Count > 0 && _cosmicStars[0].Profile is { } profile
            ? $"{profile.SurfaceTemperatureK:0} K, {profile.ColorTemperatureK:0} K"
            : "нет";
        string multi = _multiStarSystem is { } multiStar
            ? $"кратность {multiStar.HierarchyNotation} ({multiStar.StarCount})"
            : "одиночная";
        Log.Info(
            CosmicLightingLogCategory,
            $"Космическое освещение: звезда {star}, {multi}, источников {_cosmicStars.Count} ({primary}), "
            + $"профиль {_lightingBudget.Describe()}, дисков {_multiStarSkyDiscs.Count}, LowSpec={PlatformProfile.LowSpec}.");
    }

    /// <summary>Второй направленный свет для бинарных/тройных систем (тени выключены, энергия из модели).</summary>
    private void EnsureSecondarySunLight()
    {
        if (_secondarySunLight is not null)
        {
            return;
        }

        _secondarySunLight = new DirectionalLight3D
        {
            Name = "SecondSunLight",
            LightColor = Colors.White,
            LightEnergy = 0.0f,
            Visible = false,
            ShadowEnabled = false,
        };
        AddChild(_secondarySunLight);
    }

    /// <summary>Тёплый прожектор станции в полосе P (один локальный источник, затухание по расстоянию).</summary>
    private void EnsureStationLocalLight()
    {
        if (_stationNode is null || _stationLocalLight is not null)
        {
            return;
        }

        _stationLocalLight = new OmniLight3D
        {
            Name = "StationFloodlight",
            LightColor = new Color(1.0f, 0.74f, 0.44f),
            LightEnergy = 0.0f,
            OmniRange = StationLocalLightRangeKm,
            OmniAttenuation = 1.0f,
            ShadowEnabled = false,
            Visible = false,
        };
        _stationNode.AddChild(_stationLocalLight);
    }

    /// <summary>
    /// Пересобирает сцену освещения (звёзды, планеты/луны, локальные источники станции и атмосферы)
    /// из <c>StarSystemModel</c>. Позиции тел берутся на текущий момент снимка.
    /// </summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    private void RebuildCosmicLightingScene(double timeSeconds)
    {
        if (_model is null)
        {
            return;
        }

        _cosmicStars = _multiStarSystem is { } multiStar
            ? MultiStarRender.BuildLightSources(multiStar, timeSeconds, _multiStarBudget)
            : BuildSingleStarSources(_model.System.Star);
        int bodyCount = _model.BodyCount;
        var reflectors = new ReflectedLightSource[bodyCount];
        var atmospheres = new AtmosphereProfile?[bodyCount];
        for (int i = 0; i < bodyCount; i++)
        {
            SystemBody body = _model.Body(i);
            Vector3D position = _model.BodyPosition(i, timeSeconds);
            reflectors[i] = new ReflectedLightSource
            {
                Name = body.Planet.Name,
                PositionAu = position,
                RadiusAu = Math.Max(0.0, body.Radius),
                Albedo = RenderLightPlan.PlanetAlbedo(body.Planet.Type),
                IsRing = false,
            };
            try
            {
                atmospheres[i] = AtmosphereProfile.FromPlanet(body.Planet);
            }
            catch (ArgumentOutOfRangeException)
            {
                atmospheres[i] = null;
            }
        }

        var locals = new List<LocalLightSource>(1);
        if (_model.HasStation)
        {
            locals.Add(new LocalLightSource
            {
                Name = "Station",
                Kind = LocalLightKind.Station,
                PositionAu = _model.StationPosition(timeSeconds),
                LuminousIntensityCandela = StationLuminousIntensityCandela,
                Color = new LightingRgb(1.0, 0.64, 0.34),
                RangeAu = 0.01,
            });
        }

        var context = new LightingContext
        {
            Stars = _cosmicStars,
            Reflectors = reflectors,
            LocalLights = locals,
            AmbientBaseColor = LightingContext.DeepSpaceAmbient,
            Settings = new LightingSettings
            {
                TwilightWidthDegrees = RenderLightPlan.TwilightWidthDegrees(_lightingBudget),
                NightAmbientScale01 = 1.0,
                ExposureBiasEv = 0.0,
                EnableAtmosphericScattering = _lightingBudget.AtmosphericScatterEnabled,
                EnableEclipses = _lightingBudget.EclipsesEnabled,
                EnableReflectedLight = _lightingBudget.ReflectedLightEnabled,
                MaxContributions = Math.Max(8, _lightingBudget.MaxStarSources + _lightingBudget.MaxLocalLights + 6),
            },
        };
        _cosmicReflectors = reflectors;
        _cosmicAtmospheres = atmospheres;
        _cosmicLightingModel = new CosmicLightingModel(context);
        _planetLightPlans = new RenderPlanetLighting[bodyCount];
        _lightingSystemSeed = _model.System.Seed;
        _lightingBodyCount = bodyCount;
        _lightingContextTimer = CosmicLightingContextRefreshSeconds;
        _multiStarSkyDiscs = Array.Empty<MultiStarSkyDisc>();
    }

    /// <summary>
    /// Готовит производную кратную систему (детерминированно от сида golden-системы) и логирует
    /// иерархию. Golden-снимок/симуляция не меняются: это слой представления.
    /// </summary>
    private void EnsureMultiStarSystem()
    {
        if (_model is null)
        {
            return;
        }

        ulong seed = _model.System.Seed;
        if (_multiStarSystem is not null && _multiStarSeed == seed)
        {
            return;
        }

        _multiStarSeed = seed;
        _multiStarSkyDiscs = Array.Empty<MultiStarSkyDisc>();
        _multiStarSystem = MultiStarComposition.TryCreate(seed, _model.System.Index, _model.System.Star);
        if (_multiStarSystem is { } multiStar)
        {
            Log.Info(
                CosmicLightingLogCategory,
                $"Кратная система {multiStar.HierarchyNotation}: {multiStar.StarCount} светил, "
                + $"M {multiStar.TotalMassSolar:0.00} M☉, L {multiStar.TotalLuminositySolar:0.###} L☉.");
        }
    }

    /// <summary>
    /// Звёздные источники одиночной системы (одна звезда в начале координат). Для кратных систем
    /// используются источники <see cref="MultiStarRender"/> с реальными позициями компаньонов.
    /// </summary>
    /// <param name="starClass">Спектральный класс/тип звезды системы.</param>
    private static IReadOnlyList<StarLightSource> BuildSingleStarSources(SpectralClass starClass)
        => new[]
        {
            new StarLightSource
            {
                Name = "primary",
                Profile = StarLightProfile.FromSpectralClass(starClass),
                PositionAu = Vector3D.Zero,
            },
        };

    /// <summary>
    /// Пересчитывает диски компаньонов на небе (главная звезда — 3D-меш сцены) из текущей позиции
    /// наблюдателя. Позиции звёзд — в системе координат звезды A, как и golden-модель системы.
    /// </summary>
    /// <param name="snapshot">Презентационный снимок.</param>
    private void UpdateMultiStarSky(SimulationSnapshot snapshot)
    {
        if (_multiStarSystem is not { } multiStar)
        {
            _multiStarSkyDiscs = Array.Empty<MultiStarSkyDisc>();
            return;
        }

        var observer = new MultiStarVec3(snapshot.Position.X, snapshot.Position.Y, snapshot.Position.Z);
        _multiStarSkyDiscs = MultiStarRender.BuildSkyDiscs(multiStar, snapshot.SimTime, observer, _multiStarBudget);
    }

    /// <summary>Бюджет освещения из текущего плана полёта (совместим с FlightRenderQualityPlan).</summary>
    private LightingRenderBudget ComputeLightingBudget() => LightingRenderBudget.From(_flightQuality);

    /// <summary>
    /// Обновляет космическое освещение кадра: выборку точки, звёздные/локальные источники,
    /// ambient, space_sky и (через кадр при энергосбережении) униформы планет/атмосфер/облаков.
    /// </summary>
    /// <param name="snapshot">Презентационный снимок.</param>
    /// <param name="delta">Шаг кадра, с.</param>
    /// <param name="band">Текущая полоса масштаба.</param>
    /// <param name="planetBand">Полоса P (планета/станция).</param>
    private void UpdateCosmicLighting(SimulationSnapshot snapshot, double delta, FlightRenderBand band, bool planetBand)
    {
        if (_model is null)
        {
            return;
        }

        if (!_lightingReady)
        {
            SetupCosmicLighting();
        }

        LightingRenderBudget budget = ComputeLightingBudget();
        if (budget != _lightingBudget)
        {
            _lightingBudget = budget;
            Log.Info(CosmicLightingLogCategory, $"Бюджет космического освещения: {budget.Describe()}.");
        }

        _lightingContextTimer -= delta;
        if (_cosmicLightingModel is null
            || _lightingSystemSeed != _model.System.Seed
            || _lightingBodyCount != _model.BodyCount
            || _lightingContextTimer <= 0.0)
        {
            RebuildCosmicLightingScene(snapshot.SimTime);
        }

        if (_cosmicLightingModel is null)
        {
            return;
        }

        LightingSample sample = _cosmicLightingModel.Sample(snapshot.Position, Vector3D.Zero, snapshot.SimTime);
        RenderLightPlan plan = RenderLightPlan.FromSample(sample, _lightingBudget);
        ApplySpaceLighting(plan, planetBand);
        _lightingPlanetFrame++;
        int planetUpdateFrames = _lightingBudget.SimplifiedTerminator
            ? PlanetLightingUpdateFramesLow
            : PlanetLightingUpdateFrames;
        if (_lightingPlanetFrame % (ulong)planetUpdateFrames == 0UL)
        {
            ApplyPlanetLighting(snapshot, band, planetBand);
            UpdateMultiStarSky(snapshot);
        }

        ApplyStationLocalLight(plan);
    }

    /// <summary>Применяет план пространства к звезде, направленным светам, ambient и туманности.</summary>
    private void ApplySpaceLighting(in RenderLightPlan plan, bool planetBand)
    {
        if (plan.Primary is { } primary)
        {
            Color starColor = ToColor(primary.Color);
            if (_starNode.MaterialOverride is ShaderMaterial starMaterial)
            {
                starMaterial.SetShaderParameter("star_color", starColor);
                starMaterial.SetShaderParameter("hot_color", starColor.Lightened(0.22f));
                starMaterial.SetShaderParameter(
                    "energy",
                    Mathf.Clamp(0.65f + (0.35f * (float)(primary.Energy / RenderLightPlan.ReferenceStarEnergy)), 0.5f, 1.4f));
            }

            if (_starCorona?.MaterialOverride is ShaderMaterial coronaMaterial)
            {
                coronaMaterial.SetShaderParameter("corona_color", starColor);
            }

            if (_starOrbitLight is not null)
            {
                _starOrbitLight.LightColor = starColor;
                _starOrbitLight.LightEnergy = (float)Math.Clamp(primary.Energy, 0.0, RenderLightPlan.MaxStarEnergy);
                _starOrbitLight.OmniAttenuation = 1.0f;
            }

            if (!LandingLightOverridden && _sunLight is not null)
            {
                _sunLight.LightColor = starColor;
                _sunLight.LightEnergy = (float)Math.Clamp(primary.Energy, 0.0, RenderLightPlan.MaxStarEnergy);
                Vector3 toStar = ToGodot(primary.Direction);
                if (toStar.LengthSquared() > 1e-12f)
                {
                    toStar = toStar.Normalized();
                    Vector3 upRef = Mathf.Abs(toStar.Y) > 0.98f ? Vector3.Right : Vector3.Up;
                    _sunLight.LookAtFromPosition(Vector3.Zero, -toStar, upRef);
                }
            }

            if (_secondarySunLight is not null)
            {
                bool secondaryVisible = !LandingLightOverridden
                    && planetBand
                    && _lightingBudget.SupportsSecondaryStar
                    && plan.Secondary is { } secondary;
                _secondarySunLight.Visible = secondaryVisible;
                if (secondaryVisible && plan.Secondary is { } second)
                {
                    _secondarySunLight.LightColor = ToColor(second.Color);
                    _secondarySunLight.LightEnergy = (float)Math.Clamp(second.Energy, 0.0, RenderLightPlan.MaxStarEnergy);
                    Vector3 toSecond = ToGodot(second.Direction);
                    if (toSecond.LengthSquared() > 1e-12f)
                    {
                        toSecond = toSecond.Normalized();
                        Vector3 upRef = Mathf.Abs(toSecond.Y) > 0.98f ? Vector3.Right : Vector3.Up;
                        _secondarySunLight.LookAtFromPosition(Vector3.Zero, -toSecond, upRef);
                    }
                }
            }
        }
        else
        {
            if (_sunLight is not null && !LandingLightOverridden)
            {
                _sunLight.LightEnergy = 0.0f;
            }

            if (_starOrbitLight is not null)
            {
                _starOrbitLight.LightEnergy = 0.0f;
            }

            if (_secondarySunLight is not null)
            {
                _secondarySunLight.Visible = false;
            }
        }

        if (SkipBackgroundUpdate())
        {
            return;
        }

        if (_flightSpaceEnvironment is not null)
        {
            // Ambient-пол читаемости: физически честный deep-space ambient (≈0.09) в Filmic-
            // тонмаппинге даёт чёрные корпус и станцию (детали не читаются), хотя планета
            // светится своим шейдером. Пол поднимает только фон, диффуз звезды не меняется.
            LightingRgb ambient = SpaceAmbientFloor.Apply(plan.AmbientColor);
            _flightSpaceEnvironment.AmbientLightColor = ToColor(ambient);
            _flightSpaceEnvironment.AmbientLightEnergy = 1.0f;
        }

        if (_skyMaterial is not null)
        {
            _skyMaterial.SetShaderParameter("nebula_color", ToColor(plan.NebulaColor));
            _skyMaterial.SetShaderParameter("nebula_secondary_color", ToColor(plan.NebulaSecondaryColor));
            _skyMaterial.SetShaderParameter("nebula_warmth", (float)Math.Clamp(plan.NebulaWarmth, 0.0, 1.0));
            _skyMaterial.SetShaderParameter("star_brightness", (float)Math.Clamp(plan.StarBrightness, 0.5, 2.5));
        }

        ApplyMultiSunSky();
    }

    /// <summary>
    /// Пишет в <c>space_sky</c> диски компаньонов кратной системы: направление, цвет, угловой радиус
    /// и относительную яркость (с учётом затмений). Главную звезду рисует 3D-меш сцены, поэтому её
    /// в списке нет; LowSpec получает один диск вместо трёх.
    /// </summary>
    private void ApplyMultiSunSky()
    {
        if (_skyMaterial is null)
        {
            return;
        }

        int count = Math.Min(_multiStarSkyDiscs.Count, MultiSunDirectionUniforms.Length);
        if (count <= 0)
        {
            _skyMaterial.SetShaderParameter(UniformMultiSunCount, 0);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            MultiStarSkyDisc disc = _multiStarSkyDiscs[i];
            Vector3 direction = new((float)disc.DirectionX, (float)disc.DirectionZ, (float)disc.DirectionY);
            if (direction.LengthSquared() > 1e-12f)
            {
                direction = direction.Normalized();
            }
            else
            {
                direction = Vector3.Forward;
            }

            float radius = (float)Math.Clamp(
                disc.AngularRadiusRadians,
                MultiSunMinAngularRadius,
                MultiSunMaxAngularRadius);
            float energy = Mathf.Clamp((float)disc.RelativeBrightness * MultiSunSkyGain, 0.0f, 1.0f);
            _skyMaterial.SetShaderParameter(MultiSunDirectionUniforms[i], direction);
            _skyMaterial.SetShaderParameter(MultiSunColorUniforms[i], ToColor(disc.ColorRgb));
            _skyMaterial.SetShaderParameter(MultiSunRadiusUniforms[i], radius);
            _skyMaterial.SetShaderParameter(MultiSunEnergyUniforms[i], energy);
        }

        _skyMaterial.SetShaderParameter(UniformMultiSunCount, count);
    }

    /// <summary>Обновляет униформы планет/атмосфер/грозового слоя из планов соответствующих тел.</summary>
    private void ApplyPlanetLighting(SimulationSnapshot snapshot, FlightRenderBand band, bool planetBand)
    {
        if (_planetMaterials.Count == 0 || _cosmicStars.Count == 0)
        {
            return;
        }

        bool orbitBand = band == FlightRenderBand.Orbit;
        for (int i = 0; i < _planetMaterials.Count && i < _model.BodyCount; i++)
        {
            if (!orbitBand && (!planetBand || i != _bandPlanet))
            {
                continue;
            }

            Vector3D bodyPosition = _model.BodyPosition(i, snapshot.SimTime);
            AtmosphereProfile? atmosphere = i < _cosmicAtmospheres.Length ? _cosmicAtmospheres[i] : null;
            RenderPlanetLighting plan = RenderLightPlan.ForPlanet(
                _cosmicStars,
                bodyPosition,
                snapshot.SimTime,
                _lightingBudget,
                atmosphere,
                surfaceAltitudeKm: 0.0,
                occludingBodies: _cosmicReflectors,
                selfReflectorIndex: i);
            if (i < _planetLightPlans.Length)
            {
                _planetLightPlans[i] = plan;
            }

            ApplyPlanetMaterial(i, plan);
            ApplyAtmosphereMaterial(i, plan);
            ApplyStormMaterial(i, plan);
        }
    }

    /// <summary>Униформы одной планеты: главное/второе солнце, ambient, сумерки и терминатор.</summary>
    private void ApplyPlanetMaterial(int bodyIndex, in RenderPlanetLighting plan)
    {
        ShaderMaterial material = _planetMaterials[bodyIndex];
        if (plan.Primary is not { } primary)
        {
            material.SetShaderParameter("light_energy", 0.0f);
            material.SetShaderParameter("sun2_strength", 0.0f);
            material.SetShaderParameter("ambient", 0.02f);
            return;
        }

        material.SetShaderParameter("sun_direction", ToGodot(primary.Direction));
        bool landingOverride = LandingLightOverridden && bodyIndex == _flightPlanetMaterialIndex;
        if (!landingOverride)
        {
            material.SetShaderParameter("light_color", ToColor(primary.Color));
        }

        float energyRatio = Mathf.Clamp(
            (float)(primary.Energy / RenderLightPlan.ReferenceStarEnergy),
            0.18f,
            2.0f);
        material.SetShaderParameter("light_energy", energyRatio);
        float ambient = Mathf.Clamp(
            (float)(0.025 + (plan.NightBounce * 0.18) + Math.Min(0.06, plan.AdditionalFillEnergy * 0.02)),
            0.02f,
            0.22f);
        material.SetShaderParameter("ambient", ambient);
        material.SetShaderParameter("terminator_softness", (float)Math.Clamp(plan.TerminatorSoftness, 0.25, 3.0));
        material.SetShaderParameter("sunset_color", ToColor(plan.SunsetColor));
        material.SetShaderParameter("atmosphere_dusk_color", ToColor(plan.SunsetColor));
        material.SetShaderParameter("night_bounce", (float)Math.Clamp(plan.NightBounce, 0.0, 0.5));

        if (_lightingBudget.SupportsSecondaryStar && plan.Secondary is { } secondary)
        {
            material.SetShaderParameter("sun2_direction", ToGodot(secondary.Direction));
            double ratio = primary.RelativeIntensity > 1.0e-9
                ? secondary.RelativeIntensity / primary.RelativeIntensity
                : 0.0;
            material.SetShaderParameter("sun2_strength", (float)Math.Clamp(ratio, 0.0, 2.0));
            material.SetShaderParameter("sun2_color", ToColor(secondary.Color));
        }
        else
        {
            material.SetShaderParameter("sun2_strength", 0.0f);
        }
    }

    /// <summary>Униформы атмосферной оболочки планеты: направление, оттенок звезды и закат.</summary>
    private void ApplyAtmosphereMaterial(int bodyIndex, in RenderPlanetLighting plan)
    {
        if (_atmosphereMaterials.Count == 0 || plan.Primary is not { } primary)
        {
            return;
        }

        for (int i = 0; i < _atmosphereMaterials.Count; i++)
        {
            (int index, MeshInstance3D _, ShaderMaterial atmosphere) = _atmosphereMaterials[i];
            if (index != bodyIndex)
            {
                continue;
            }

            atmosphere.SetShaderParameter("sun_direction", ToGodot(primary.Direction));
            atmosphere.SetShaderParameter("light_tint", ToColor(primary.Color));
            atmosphere.SetShaderParameter(
                "light_energy",
                Mathf.Clamp((float)(primary.Energy / RenderLightPlan.ReferenceStarEnergy), 0.20f, 2.0f));

            // Свет звезды задаёт оттенок, но терминатор сохраняет химию атмосферы (кислота/метан/пыль).
            Color sunset = ToColor(plan.SunsetColor);
            if (_atmosphereLooks.TryGetValue(bodyIndex, out AtmosphereShaderLook? look) && look is not null)
            {
                sunset = AtmosphereShaderBinding.ToColor(look.Terminator).Lerp(sunset, 0.5f);
            }

            atmosphere.SetShaderParameter("sunset_color", sunset);
        }
    }

    /// <summary>Униформы грозового облачного слоя: тот же свет, что у поверхности планеты.</summary>
    private void ApplyStormMaterial(int bodyIndex, in RenderPlanetLighting plan)
    {
        if (_stormVisuals.Count == 0 || plan.Primary is not { } primary)
        {
            return;
        }

        for (int i = 0; i < _stormVisuals.Count; i++)
        {
            OrbitalStormVisual visual = _stormVisuals[i];
            if (visual.BodyIndex != bodyIndex)
            {
                continue;
            }

            visual.CloudMaterial.SetShaderParameter("sun_direction", ToGodot(primary.Direction));
            visual.CloudMaterial.SetShaderParameter("light_color", ToColor(primary.Color));
            visual.CloudMaterial.SetShaderParameter(
                "ambient",
                Mathf.Clamp((float)(0.03 + (plan.NightBounce * 0.15)), 0.02f, 0.20f));
            visual.CloudMaterial.SetShaderParameter("night_bounce", (float)Math.Clamp(plan.NightBounce, 0.0, 0.5));
            visual.CloudMaterial.SetShaderParameter("sunset_color", ToColor(plan.SunsetColor));
        }
    }

    /// <summary>Прожектор станции: один локальный источник в P-полосе, яркость из модели.</summary>
    private void ApplyStationLocalLight(in RenderLightPlan plan)
    {
        if (_stationLocalLight is null)
        {
            return;
        }

        bool visible = _stationNode.Visible
            && _lightingBudget.LocalLightsEnabled
            && plan.LocalSourceCount > 0;
        _stationLocalLight.Visible = visible;
        if (!visible)
        {
            return;
        }

        _stationLocalLight.LightColor = plan.LocalColor.MaxChannel > 0.0
            ? ToColor(plan.LocalColor)
            : new Color(1.0f, 0.74f, 0.44f);
        _stationLocalLight.LightEnergy = (float)Math.Clamp(plan.LocalEnergy, 0.0, 2.5);
    }

    /// <summary>
    /// Применяет план освещения к 3D-сцене поверхности (солнце/небо/ambient). Вызывается из
    /// <c>UpdateScene</c> в ветке поверхности; направление дня и лава остаются как были.
    /// </summary>
    /// <param name="snapshot">Презентационный снимок.</param>
    private void UpdateSurfaceCosmicLighting(SimulationSnapshot snapshot)
    {
        if (_surfaceWorld is null || _surfaceAnchor is null || _model is null)
        {
            return;
        }

        if (!_lightingReady)
        {
            SetupCosmicLighting();
        }

        int bodyIndex = snapshot.Landing.BodyIndex;
        if (bodyIndex < 0 || bodyIndex >= _model.BodyCount || _cosmicStars.Count == 0)
        {
            return;
        }

        SystemBody body = _model.Body(bodyIndex);
        Vector3D bodyPosition = _model.BodyPosition(bodyIndex, snapshot.SimTime);
        AtmosphereProfile? atmosphere = bodyIndex < _cosmicAtmospheres.Length
            ? _cosmicAtmospheres[bodyIndex]
            : AtmosphereProfile.FromPlanet(body.Planet);
        RenderPlanetLighting plan = RenderLightPlan.ForPlanet(
            _cosmicStars,
            bodyPosition,
            snapshot.SimTime,
            _lightingBudget,
            atmosphere,
            _surfaceAnchor.SiteElevationKm,
            _cosmicReflectors,
            bodyIndex,
            _surfaceAnchor.UpDirection);
        _surfaceWorld.ApplyCosmicLighting(plan);
    }

    /// <summary>Линейный цвет ядра освещения → Godot <see cref="Color"/> (display-referred 1:1).</summary>
    private static Color ToColor(LightingRgb color) => new((float)color.R, (float)color.G, (float)color.B);

    /// <summary>
    /// Строит план освещения интерьера (корабль/станция) из той же выборки, что полёт и поверхность:
    /// светило/затмение/сумерки снаружи, стыковка и бюджет качества. Чистая математика ядра, без
    /// изменения снимка/физики.
    /// </summary>
    /// <param name="snapshot">Презентационный снимок (позиция/время/док).</param>
    /// <param name="docked">Интерьер станции в доке (тёплый свет дока).</param>
    private InteriorLightingPlan BuildInteriorLighting(SimulationSnapshot snapshot, bool docked)
    {
        if (!_lightingReady)
        {
            SetupCosmicLighting();
        }

        if (_cosmicStars.Count == 0)
        {
            return InteriorLightingPlan.From(default, _lightingBudget, docked);
        }

        RenderPlanetLighting outside = RenderLightPlan.ForPlanet(
            _cosmicStars,
            snapshot.Position,
            snapshot.SimTime,
            _lightingBudget,
            atmosphere: null,
            surfaceAltitudeKm: 0.0,
            occludingBodies: _cosmicReflectors,
            selfReflectorIndex: -1);
        return InteriorLightingPlan.From(outside, _lightingBudget, docked);
    }

    /// <summary>
    /// Обновляет освещение 3D-интерьера корабля по плану (ambient/окно/лампы) с троттлингом по бюджету.
    /// </summary>
    /// <param name="view">3D-интерьер корабля.</param>
    /// <param name="snapshot">Презентационный снимок.</param>
    /// <param name="delta">Шаг кадра, с.</param>
    private void UpdateShipInteriorLighting(ShipInteriorView view, SimulationSnapshot snapshot, double delta)
    {
        if (_model is null)
        {
            return;
        }

        _interiorLightingTimer -= delta;
        if (_interiorLightingTimer > 0.0 && view.LastInteriorLighting is not null)
        {
            return;
        }

        InteriorLightingPlan plan = BuildInteriorLighting(snapshot, snapshot.DockedStation);
        view.ApplyInteriorLighting(plan);
        _interiorLightingTimer = InteriorLightingRefreshSeconds * Math.Max(1, plan.UpdatePeriodFrames);
    }

    /// <summary>Применяет план освещения интерьера к доку станции (та же единая модель).</summary>
    /// <param name="snapshot">Презентационный снимок.</param>
    private void ApplyDockedHubLighting(SimulationSnapshot snapshot)
    {
        if (_dockedHub is null)
        {
            return;
        }

        InteriorLightingPlan plan = BuildInteriorLighting(snapshot, docked: true);
        _dockedHub.ApplyCosmicInteriorLighting(plan);
        Log.Info(CosmicLightingLogCategory, $"Интерьер дока: {plan.Describe()}.");
    }

    /// <summary>Packed RGB (0xRRGGBB) → Godot <see cref="Color"/> (sRGB-байты, как в палитре).</summary>
    private static Color ToColor(uint packedRgb)
    {
        (byte r, byte g, byte b) = MultiStarPalette.Unpack(packedRgb);
        return new Color(r / 255f, g / 255f, b / 255f);
    }
}
