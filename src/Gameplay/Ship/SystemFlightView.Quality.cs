using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Seamless;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Core.Visuals;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Качество полёта: пресеты качества мира (SettingsStore.Current.WorldQuality) применяются к
// основному полёту, а не только к прототипу бесшовной сцены. Здесь живут:
//   * чтение плана (FlightRenderQualityPlan) из настроек/аргумента --preset, с фолбэком на прежний вид;
//   * применение плана к текущей сцене: масштаб 3D-буфера, лимит FPS, тени, небо, материалы планет,
//     сегменты сфер/тора, маяки станции, число частиц пыли;
//   * горячее переключение без перезапуска (опрос настроек раз в 0.5 с — панель в паузе их сохраняет);
//   * энергосбережение (фоновые юниформы обновляются через кадр).
// Физика, команды, SimulationSnapshot, сеть и детерминизм симуляции не затрагиваются: всё это
// только представление (узлы, юниформы шейдеров, Engine.MaxFps, Viewport.Scaling3DScale).
public partial class SystemFlightView
{
    private const string FlightQualityLogCategory = "FlightQuality";
    private const string PresetArgumentPrefix = "--preset=";
    private const string LegacyQualityArgumentPrefix = "--quality=";
    // Настройки меняются только через панель в паузе/меню; опрос 2 раза в секунду почти бесплатен
    // (Resolve делает копию из 19 полей) и не требует события Changed из SettingsStore.
    private const double FlightQualityPollSeconds = 0.5;
    private const float MaxStarDensityUniform = 0.2f;
    private const int MaxPlanetShaderOctaves = 4;
    private const int MaxOceanShaderQuality = 2;
    private const int MaxCraterShaderQuality = 4;
    // Порог чистки списка пресетов материалов: ссылки на освобождённые меши убираются пачкой.
    private const int ThemedMeshPruneThreshold = 64;

    private FlightQualitySettings _flightQuality = FlightRenderQualityPlan.Legacy(PlatformProfile.LowSpec);
    private SurfaceQualityPlan _surfaceQuality = SurfaceQualityPlan.Default;
    private readonly List<MeshInstance3D> _stationBeacons = new();
    private readonly List<PlanetType> _planetTypes = new();
    // Меши, которым пресеты материалов назначены явно (корпус/панели/кольцо станции, небесные
    // тела, пристыкованный корабль): при смене LowSpec материал переприменяется, геометрия — нет.
    private readonly List<(MeshInstance3D Node, FlightSurfaceKind Surface, Color Tint)> _themedMeshes = new();
    private ShaderMaterial? _skyMaterial;
    private double _qualityPollTimer;
    private ulong _qualityFrame;
    private bool _qualityFromArgument;
    private bool _qualityReadFailed;

    /// <summary>Действующий план качества полёта (до <see cref="SetupFlightQuality"/> — прежний вид).</summary>
    private FlightQualitySettings FlightQuality => _flightQuality;

    /// <summary>
    /// Читает план качества полёта и привязку бесшовного мира до <see cref="BuildScene"/>:
    /// аргумент <c>--preset=</c>/<c>--quality=</c> перекрывает настройки, ошибки чтения дают прежний вид.
    /// Может менять <c>_seamlessQuality</c>, поэтому вызывается до <see cref="SetupSeamlessWorld"/>.
    /// </summary>
    private void SetupFlightQuality()
    {
        _qualityFromArgument = TryReadQualityPresetArgument(out WorldQualityPreset argumentPreset);
        try
        {
            if (_qualityFromArgument)
            {
                var presetSettings = new WorldQualitySettings();
                presetSettings.ApplyPreset(argumentPreset, PlatformProfile.LowSpec);
                _seamlessQuality = SeamlessQualityBinding.Get(presetSettings, PlatformProfile.LowSpec);
            }
            else
            {
                _seamlessQuality = LoadSeamlessQuality();
            }

            _flightQuality = FlightRenderQualityPlan.From(_seamlessQuality);
            Log.Info(
                FlightQualityLogCategory,
                $"План качества полёта ({(_qualityFromArgument ? "аргумент" : "настройки")}): {_flightQuality.Describe()}");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _seamlessQuality = SeamlessQualityBinding.Fallback(PlatformProfile.LowSpec);
            _flightQuality = FlightRenderQualityPlan.Legacy(PlatformProfile.LowSpec);
            Log.Warning(
                FlightQualityLogCategory,
                $"Настройки качества недоступны ({ex.GetType().Name}: {ex.Message}); прежний вид полёта: "
                + _flightQuality.Describe());
        }
    }

    /// <summary>
    /// Разбирает стартовый пресет из пользовательских аргументов командной строки
    /// (<c>--preset=potato|high|…</c>, устаревший <c>--quality=0..2</c>). Для стенда кадров и QA.
    /// </summary>
    /// <param name="preset">Разобранный пресет (при отсутствии аргументов — <see cref="WorldQualityPreset.Auto"/>).</param>
    /// <returns>true — пресет задан аргументом и настройки пользователя не должны его перебивать.</returns>
    private static bool TryReadQualityPresetArgument(out WorldQualityPreset preset)
    {
        preset = WorldQualityPreset.Auto;
        bool found = false;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith(PresetArgumentPrefix, StringComparison.Ordinal))
            {
                if (FlightRenderQualityPlan.TryParsePreset(arg[PresetArgumentPrefix.Length..], out WorldQualityPreset parsed))
                {
                    preset = parsed;
                    found = true;
                }
                else
                {
                    Log.Warning(FlightQualityLogCategory, $"Неизвестный пресет качества «{arg}»; используется авто-выбор.");
                }
            }
            else if (arg.StartsWith(LegacyQualityArgumentPrefix, StringComparison.Ordinal)
                && int.TryParse(
                    arg[LegacyQualityArgumentPrefix.Length..],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int legacy))
            {
                // Устаревшая шкала демо: 0 — LowSpec, 1 — Normal, 2 — High.
                preset = Math.Clamp(legacy, 0, 2) switch
                {
                    0 => WorldQualityPreset.PotatoPc,
                    1 => WorldQualityPreset.Gadalka,
                    _ => WorldQualityPreset.HighSchool,
                };
                found = true;
            }
        }

        return found;
    }

    /// <summary>
    /// Опрос настроек качества: если пресет/ползунки изменились (панель в паузе сохраняет их в
    /// <c>SettingsStore.Current</c>), план применяется к живой сцене без перезапуска. Сравнение — по
    /// значению записи <see cref="FlightQualitySettings"/>, поэтому кадры без изменений ничего не делают.
    /// </summary>
    /// <param name="delta">Время кадра, с.</param>
    private void SyncFlightQuality(double delta)
    {
        if (_qualityFromArgument)
        {
            // План задан аргументом (стенд кадров/QA): настройки пользователя его не перебивают.
            return;
        }

        _qualityPollTimer += delta;
        if (_qualityPollTimer < FlightQualityPollSeconds)
        {
            return;
        }

        _qualityPollTimer = 0.0;
        FlightQualitySettings plan;
        SeamlessQualityBinding binding;
        try
        {
            WorldQualitySettings settings = SettingsStore.Current.WorldQuality;
            binding = SeamlessQualityBinding.Get(settings, PlatformProfile.LowSpec);
            plan = FlightRenderQualityPlan.From(binding);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!_qualityReadFailed)
            {
                _qualityReadFailed = true;
                Log.Warning(
                    FlightQualityLogCategory,
                    $"Не удалось перечитать настройки качества ({ex.GetType().Name}: {ex.Message}); план не изменён.");
            }

            return;
        }

        _qualityReadFailed = false;
        if (!plan.SettingsAvailable)
        {
            return;
        }

        // Поверхность читает свой план из того же снимка настроек: Land LOD/террейн/облака/тени
        // меняются в паузе, даже если план полёта по значению не изменился.
        _seamlessQuality = binding;
        SurfaceQualityPlan surfacePlan = SurfaceQualityPlan.From(binding);
        if (surfacePlan != _surfaceQuality && _surfaceWorld is not null && IsInstanceValid(_surfaceWorld))
        {
            _surfaceWorld.ApplyQuality(surfacePlan);
            _surfaceQuality = surfacePlan;
            if (_surfaceLayout is not null)
            {
                Log.Info(FlightQualityLogCategory, $"Применён план качества поверхности: {surfacePlan.Describe()}");
            }
        }

        if (plan == _flightQuality)
        {
            return;
        }

        ApplyFlightQuality(plan, rebuildGeometry: true, announce: true);
    }

    /// <summary>
    /// Применяет план качества к сцене полёта: viewport/FPS/тени, небо, материалы планет, тени-кастеры,
    /// видимость маяков/огней и (по необходимости) пересборку сфер планет, атмосфер и тора станции.
    /// </summary>
    /// <param name="plan">Новый план качества полёта.</param>
    /// <param name="rebuildGeometry">Пересобрать меши (план сменил сегменты) и поле пыли.</param>
    /// <param name="announce">Писать строку плана в журнал (первичное применение после сборки — без строки).</param>
    private void ApplyFlightQuality(FlightQualitySettings plan, bool rebuildGeometry, bool announce)
    {
        ArgumentNullException.ThrowIfNull(plan);
        FlightQualitySettings previous = _flightQuality;
        _flightQuality = plan;

        ApplyFlightViewport(plan);
        ApplyFlightSky(plan);
        ApplyFlightMaterials(plan);
        ApplyFlightShadowCasting(plan);
        ApplyFlightVisibility(plan);
        if (previous.LowSpecShaders != plan.LowSpecShaders)
        {
            // LowSpec выключает блик/отражение (Base+Specular, MultiLayer+Reflection) и вершинное
            // смещение лавы: материалы пересобираются по каталогу ядра, геометрия не трогается.
            ApplyFlightMaterialTheme(announce);
        }
        if (rebuildGeometry)
        {
            ApplyFlightPlanetMeshes(previous, plan);
            ApplyFlightDust(previous, plan);
        }

        if (announce)
        {
            Log.Info(FlightQualityLogCategory, $"Применён план качества полёта: {plan.Describe()}");
        }
    }

    /// <summary>
    /// Масштаб 3D-буфера (<c>Scaling3DScale</c> — HUD 640×480 не затрагивается), лимит FPS и тени
    /// направленного света звезды (каскады/дальность).
    /// </summary>
    /// <param name="plan">План качества полёта.</param>
    private void ApplyFlightViewport(FlightQualitySettings plan)
    {
        Viewport? viewport = GetViewport();
        if (viewport is not null)
        {
            // Билинейный апскейл 3D-буфера: UI/меню/оверлеи рисуются в полном 640×480 отдельно.
            viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
            viewport.Scaling3DScale = (float)Math.Clamp(plan.RenderScale, 0.5, 1.0);
        }

        Engine.MaxFps = Math.Clamp(plan.FpsLimit, WorldQualitySettings.MinFpsLimit, WorldQualitySettings.MaxFpsLimit);
        if (_sunLight is null)
        {
            return;
        }

        _sunLight.ShadowEnabled = plan.Shadows > 0;
        _sunLight.DirectionalShadowMode = plan.ShadowSplits switch
        {
            1 => DirectionalLight3D.ShadowMode.Orthogonal,
            4 => DirectionalLight3D.ShadowMode.Parallel4Splits,
            _ => DirectionalLight3D.ShadowMode.Parallel2Splits,
        };
        _sunLight.DirectionalShadowMaxDistance = Math.Max(1.0f, plan.ShadowMaxDistance);
    }

    /// <summary>Плотность звёзд неба (<c>star_density</c>) и щадящий режим шейдера (<c>low_spec</c>).</summary>
    /// <param name="plan">План качества полёта.</param>
    private void ApplyFlightSky(FlightQualitySettings plan)
    {
        if (_skyMaterial is null)
        {
            return;
        }

        _skyMaterial.SetShaderParameter(UniformStarDensity, (float)Math.Clamp(plan.StarDensity, 0.0, MaxStarDensityUniform));
        _skyMaterial.SetShaderParameter(UniformLowSpec, plan.LowSpecShaders ? 1.0f : 0.0f);
        // План неба оболочек зависит от класса устройства: LowSpec теряет дальний слой и мельче
        // распределяет звёзды, поэтому оболочки пересобираются вместе с пресетом.
        ApplyStarfieldPlan(plan.LowSpecShaders);
    }

    /// <summary>
    /// Процедурные материалы планет: октавы FBM (джунгли, вулканические), качество океана, качество
    /// кратеров. Шейдеры без соответствующих юниформ не трогаются (газовые гиганты, лёд, базовый).
    /// </summary>
    /// <param name="plan">План качества полёта.</param>
    private void ApplyFlightMaterials(FlightQualitySettings plan)
    {
        int octaves = Math.Clamp(plan.PlanetOctaves, 1, MaxPlanetShaderOctaves);
        int ocean = Math.Clamp(plan.OceanQuality, 0, MaxOceanShaderQuality);
        int craters = Math.Clamp(plan.CraterQuality, 1, MaxCraterShaderQuality);
        for (int i = 0; i < _planetMaterials.Count && i < _planetTypes.Count; i++)
        {
            ShaderMaterial material = _planetMaterials[i];
            switch (_planetTypes[i])
            {
                case PlanetType.Volcanic:
                case PlanetType.Jungle:
                    material.SetShaderParameter("octaves", octaves);
                    break;
                case PlanetType.Oceanic:
                    material.SetShaderParameter("quality", ocean);
                    break;
                case PlanetType.Rocky:
                case PlanetType.Desert:
                    material.SetShaderParameter("crater_quality", craters);
                    break;
            }
        }
    }

    /// <summary>
    /// Тени: отбрасывают только объекты станции (корпус, тор, док, маяки) и пристыкованный корабль.
    /// Планеты/атмосфера/звезда/пыль не отбрасывают тени никогда — их сфера заполнила бы карту теней
    /// целиком и «выключила» свет у станции (и это лишние треугольники в shadow pass).
    /// </summary>
    /// <param name="plan">План качества полёта.</param>
    private void ApplyFlightShadowCasting(FlightQualitySettings plan)
    {
        GeometryInstance3D.ShadowCastingSetting casters = plan.Shadows > 0
            ? GeometryInstance3D.ShadowCastingSetting.On
            : GeometryInstance3D.ShadowCastingSetting.Off;
        ApplyCastShadowRecursive(_stationNode, casters);
    }

    /// <summary>Рекурсивно выставляет <c>CastShadow</c> всем мешам поддерева (станция + докованный корабль).</summary>
    /// <param name="node">Корень поддерева (может быть <see langword="null"/> до сборки сцены).</param>
    /// <param name="setting">Режим отбрасывания теней.</param>
    private static void ApplyCastShadowRecursive(Node? node, GeometryInstance3D.ShadowCastingSetting setting)
    {
        if (node is null)
        {
            return;
        }

        if (node is GeometryInstance3D geometry)
        {
            geometry.CastShadow = setting;
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyCastShadowRecursive(child, setting);
        }
    }

    /// <summary>
    /// Запоминает меш, которому назначен пресет материала: при смене плана качества
    /// материал переприменяется (LowSpec вкл/выкл блик и отражение) без пересборки геометрии.
    /// </summary>
    /// <param name="node">Меш поверхности.</param>
    /// <param name="surface">Поверхность полёта (пресет).</param>
    /// <param name="tint">Тинт основного слоя.</param>
    private void TrackThemedMesh(MeshInstance3D node, FlightSurfaceKind surface, Color tint)
    {
        // Мир пересобирается (смена системы/поверхности) — список чистим от освобождённых узлов,
        // чтобы он не рос вместе с числом пересборок.
        if (_themedMeshes.Count >= ThemedMeshPruneThreshold)
        {
            PruneThemedMeshes();
        }

        _themedMeshes.Add((node, surface, tint));
    }

    /// <summary>Убирает из списка пресетов ссылки на уже освобождённые меши.</summary>
    private void PruneThemedMeshes()
    {
        for (int i = _themedMeshes.Count - 1; i >= 0; i--)
        {
            if (!GodotObject.IsInstanceValid(_themedMeshes[i].Node))
            {
                _themedMeshes.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Пересобирает материалы пресетов под текущий план качества: клик по пресету LowSpec
    /// выключает блик/отражение и лавовое смещение, возврат на обычный план их включает обратно.
    /// </summary>
    /// <param name="announce">Писать строку в журнал (смена пресета из панели — да).</param>
    private void ApplyFlightMaterialTheme(bool announce)
    {
        bool lowSpec = FlightQuality.LowSpecShaders;
        int applied = 0;
        PruneThemedMeshes();
        for (int i = _themedMeshes.Count - 1; i >= 0; i--)
        {
            (MeshInstance3D node, FlightSurfaceKind surface, Color tint) = _themedMeshes[i];
            if (FlightMaterialTheme.Apply(node, surface, tint, lowSpec, _worldSeed))
            {
                applied++;
            }
        }

        if (_flightDockedShipModel is { } docked)
        {
            applied += FlightMaterialTheme.ApplyToNamed(
                docked.Root,
                DockedShipHullParts,
                FlightSurfaceKind.ShipHull,
                lowSpec,
                _worldSeed);
        }

        if (announce)
        {
            Log.Info(
                FlightQualityLogCategory,
                $"Материалы полёта: пресетов применено {applied}, LowSpec {lowSpec} (блик/отражение {(!lowSpec ? "вкл" : "выкл")}).");
        }
    }

    /// <summary>Маяки станции (<c>Particles</c>) и мигающие огни пристыкованного корабля.</summary>
    /// <param name="plan">План качества полёта.</param>
    private void ApplyFlightVisibility(FlightQualitySettings plan)
    {
        for (int i = 0; i < _stationBeacons.Count; i++)
        {
            _stationBeacons[i].Visible = i < plan.StationBeacons;
        }

        if (_flightDockedShipModel is null)
        {
            return;
        }

        foreach (MeshInstance3D light in _flightDockedShipModel.BlinkLights)
        {
            light.Visible = plan.ShowShipBlinkLights;
        }
    }

    /// <summary>
    /// Пересборка мешей при смене пресета: сферы планет и атмосфер (сегменты/кольца) и тор станции.
    /// Трансформы (масштаб радиуса, позиции) выставляет <see cref="UpdateScene"/> каждый кадр, поэтому
    /// менять нужно только саму геометрию.
    /// </summary>
    /// <param name="previous">План, действовавший до смены.</param>
    /// <param name="plan">Новый план.</param>
    private void ApplyFlightPlanetMeshes(FlightQualitySettings previous, FlightQualitySettings plan)
    {
        if (previous.PlanetSegments != plan.PlanetSegments || previous.PlanetRings != plan.PlanetRings)
        {
            foreach (MeshInstance3D node in _planetNodes)
            {
                node.Mesh = new SphereMesh
                {
                    Radius = 1.0f,
                    Height = 2.0f,
                    RadialSegments = plan.PlanetSegments,
                    Rings = plan.PlanetRings,
                };
            }
        }

        if (previous.AtmosphereSegments != plan.AtmosphereSegments
            || previous.AtmosphereRings != plan.AtmosphereRings)
        {
            foreach ((int _, MeshInstance3D atmosphereNode, ShaderMaterial _) in _atmosphereMaterials)
            {
                atmosphereNode.Mesh = new SphereMesh
                {
                    Radius = 1.0f,
                    Height = 2.0f,
                    RadialSegments = plan.AtmosphereSegments,
                    Rings = plan.AtmosphereRings,
                };
            }
        }

        if (_stationRing is not null
            && (previous.StationRingRings != plan.StationRingRings
                || previous.StationRingSegments != plan.StationRingSegments))
        {
            _stationRing.Mesh = new TorusMesh
            {
                InnerRadius = StationBuildRadiusKm * 0.92f,
                OuterRadius = StationBuildRadiusKm * 1.12f,
                Rings = plan.StationRingRings,
                RingSegments = plan.StationRingSegments,
            };
        }
    }

    /// <summary>
    /// Пересоздаёт поле пыли под новое число частиц (MultiMesh + буфер позиций), детерминированно
    /// из сида мира. При 0 частиц узел скрывается в <see cref="UpdateStardust"/>.
    /// </summary>
    /// <param name="previous">План, действовавший до смены.</param>
    /// <param name="plan">Новый план.</param>
    private void ApplyFlightDust(FlightQualitySettings previous, FlightQualitySettings plan)
    {
        if (previous.DustParticles == plan.DustParticles || _dust is null)
        {
            return;
        }

        int count = Math.Clamp(plan.DustParticles, 0, FlightQualitySettings.MaxDustParticles);
        _dust.InstanceCount = count;
        _dustPositions = new Vector3[count];
        _dustSizes = new float[count];
        ResetDustField(_dustBand);
    }

    private void RestoreFlightViewportQuality()
    {
        // Выход из полёта в главное меню: возвращаем масштаб 3D-буфера и лимит FPS по умолчанию,
        // иначе меню (у него свой 3D-фон) осталось бы в 50% и с лимитом 30 FPS от Potato/Anbernic.
        Viewport? viewport = GetViewport();
        if (viewport is not null)
        {
            viewport.Scaling3DScale = 1.0f;
        }

        Engine.MaxFps = 0;
        // Материалы пресетов принадлежали этому миру: кэш и визуальные часы сбрасываются, а живые
        // узлы всё равно освобождаются вместе со сценой — ссылок на прошлую смену не остаётся.
        FlightMaterialTheme.Clear();
    }

    /// <summary>
    /// true — этот кадр пропускает фоновые обновления юниформ (энергосбережение, период 2).
    /// Позиции тел, камера, маркеры и пыль обновляются всегда: троттлинг касается только плавных
    /// величин (направление на звезду у планет/атмосфер).
    /// </summary>
    private bool SkipBackgroundUpdate()
        => _flightQuality.BackgroundUpdatePeriod > 1 && (_qualityFrame % 2UL) != 0UL;
}
