using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.SkyEvents;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay;
using DarkSpace.UI.Gameplay;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// События неба планеты (Phase 0): детерминированные метеорные потоки, пролетающие корабли и
// астероиды, спутники/станции, сияния, бури, приливы, затмения, вспышки и падающие обломки.
// Расписание строится только из сида/времени (DarkSpace.Core.SkyEvents) и не попадает в
// SimulationSnapshot/digest/golden: это презентационный слой с собственным JSON-журналом.
public partial class SystemFlightView
{
    private const float SkyMeteorRadiusMeters = 900.0f;
    private const float SkyHeavyRadiusMeters = 1150.0f;
    private const float SkyAuroraRadiusMeters = 1600.0f;
    private const float SkyStormRadiusMeters = 26.0f;
    private const float SkyRigMarginMeters = 0.0f;
    private const double SkyResultSeconds = 6.0;
    private const double SkySuitProtection01 = 0.35;

    private readonly Dictionary<ulong, SkyEventState> _skyStates = new();
    private readonly List<string> _skyConsequenceDetails = new();
    private readonly List<string> _skyConsequenceResults = new();
    private SkyEventDirector? _skyDirector;
    private SkyEventConsequences? _skyConsequences;
    private SkyEventAnnouncer? _skyAnnouncer;
    private SkyConsequenceOverlay? _skyConsequenceHud;
    private string _skyWarnLine = string.Empty;
    private int _skyWarnSeverity;
    private double _skyResultTimer;
    private SkyEventState _skyState = new();
    private ulong _skyObservatoryKey;
    private double _skyClock;
    private bool _skyHasClock;
    private double _skyAnimTime;
    private string _skySurfaceLine = string.Empty;
    private string _skyFlightLine = string.Empty;
    private int _skyLineDanger;
    private Node3D? _skyRig;
    private Node3D? _skyMeteorRoot;
    private Node3D? _skyAuroraRoot;
    private Node3D? _skyStormRoot;
    private Node3D? _skyTideRoot;
    private readonly List<MeshInstance3D> _skyMeteors = new();
    private readonly List<MeshInstance3D> _skyAuroraBands = new();
    private readonly List<MeshInstance3D> _skyStormSheets = new();
    private readonly List<MeshInstance3D> _skyTideFoam = new();
    private MeshInstance3D? _skyShip;
    private MeshInstance3D? _skyRock;
    private MeshInstance3D? _skyPoint;
    private MeshInstance3D? _skyCapsule;
    private MeshInstance3D? _skyDisc;
    private MeshInstance3D? _skyFlash;

    /// <summary>
    /// Покадровое обслуживание событий неба: расписание, HUD-строка, уведомления и low-poly
    /// сцена в небе поверхности. Вызывается каждый кадр из <c>HandleLandingPhaseTransitions</c>.
    /// </summary>
    /// <param name="present">Презентационный снимок текущего кадра.</param>
    private void UpdateSkyEvents(SimulationSnapshot present)
    {
        double simTime = present.SimTime;
        double delta = SkyFrameDelta(simTime);
        _skyAnimTime += delta;
        EnsureSkyDirector(present);
        if (_skyDirector is null)
        {
            ClearSkyHud();
            HideSkyRig();
            HideSkyFlightRig();
            return;
        }

        SkyEventStepResult step = _skyDirector.Step(simTime);
        for (int i = 0; i < step.Started.Count; i++)
        {
            ObserveSkyEvent(step.Started[i], present);
        }

        SkyConsequenceStepResult consequence = StepSkyConsequences(step, present);
        _skyWarnLine = consequence.Warnings.Count > 0 ? consequence.Warnings[0] : string.Empty;
        _skyWarnSeverity = consequence.Modifiers.DangerLevel;

        bool surfaceVisible = _surfaceWorld is not null
            && (_surfaceWalking
                || present.Landing.Phase == LandingPhase.Landed
                || present.Landing.Phase == LandingPhase.Descent
                || present.Landing.Phase == LandingPhase.Takeoff);
        SkyEventInstance? primary = step.Primary;
        string line = ComposeSkyLine(primary, simTime);
        _skyLineDanger = primary?.DangerLevel ?? 0;
        if (surfaceVisible)
        {
            _skySurfaceLine = line;
            _skyFlightLine = string.Empty;
            HideSkyFlightRig();
            EnsureSkyRig();
            UpdateSkyVisuals(present, primary, simTime);
            UpdateSkyConsequenceHud(consequence, delta);
        }
        else
        {
            _skyFlightLine = line;
            _skySurfaceLine = string.Empty;
            HideSkyRig();
            // Космос настоящий: в полёте те же события видны процедурными объектами вокруг корабля,
            // а не только строкой HUD.
            UpdateSkyFlightVisuals(present, primary, simTime);
            _skyResultTimer = Math.Max(0.0, _skyResultTimer - delta);
            if (_skyResultTimer <= 0.0)
            {
                _skyConsequenceResults.Clear();
            }

            HideSkyConsequenceHud();
        }

        if (_surfaceHud is not null)
        {
            _surfaceHud.SkyLine = _skySurfaceLine;
            _surfaceHud.SkyDanger = _skyLineDanger;
        }

        _hud.SkyEventLine = _skyFlightLine;
        _hud.SkyEventDanger = _skyLineDanger;
    }

    /// <summary>Сбрасывает наблюдения и сцену неба (смена смены, выход в меню, разрыв).</summary>
    private void ResetSkyEvents()
    {
        _skyDirector = null;
        _skyConsequences = null;
        _skyAnnouncer = null;
        _skyStates.Clear();
        _skyState = new SkyEventState();
        _skyObservatoryKey = 0UL;
        _skyHasClock = false;
        _skySurfaceLine = string.Empty;
        _skyFlightLine = string.Empty;
        _skyLineDanger = 0;
        _skyWarnLine = string.Empty;
        _skyWarnSeverity = 0;
        _skyResultTimer = 0.0;
        _skyConsequenceDetails.Clear();
        _skyConsequenceResults.Clear();
        HideSkyRig();
        HideSkyFlightRig();
        HideSkyConsequenceHud();
        if (_surfaceHud is not null)
        {
            _surfaceHud.SkyLine = string.Empty;
            _surfaceHud.SkyDanger = 0;
        }

        _hud.SkyEventLine = string.Empty;
        _hud.SkyEventDanger = 0;
    }

    private double SkyFrameDelta(double simTime)
    {
        double delta;
        if (!_skyHasClock || !double.IsFinite(simTime) || simTime <= _skyClock || simTime - _skyClock > 0.5)
        {
            delta = 1.0 / 60.0;
        }
        else
        {
            delta = simTime - _skyClock;
        }

        _skyClock = double.IsFinite(simTime) ? simTime : _skyClock;
        _skyHasClock = true;
        return Math.Clamp(delta, 0.0, 0.1);
    }

    /// <summary>
    /// Поддерживает директор неба под текущее место наблюдения: поверхность выбранной площадки
    /// или орбита у ближайшей планеты. Контекст фиксируется, пока планета/место не сменились.
    /// </summary>
    private void EnsureSkyDirector(SimulationSnapshot present)
    {
        SkyEventPlanetContext? context = BuildSkyContext(present);
        if (context is null)
        {
            _skyDirector = null;
            return;
        }

        ulong observatoryKey = SkyObservatoryKey(context);
        if (_skyDirector is not null
            && _skyDirector.Context.Signature == context.Signature
            && _skyObservatoryKey == observatoryKey)
        {
            return;
        }

        if (_skyObservatoryKey != observatoryKey)
        {
            if (!_skyStates.TryGetValue(observatoryKey, out SkyEventState? stored))
            {
                stored = SkyEventState.Create(context);
                _skyStates[observatoryKey] = stored;
            }

            _skyState = stored;
        }

        // Смена планеты/площадки — новое накопление последствий; смена стороны дня или места
        // наблюдения на той же планете сохраняет дозу и заряд щита.
        bool observatoryChanged = _skyDirector is null || _skyObservatoryKey != observatoryKey;
        _skyObservatoryKey = observatoryKey;
        if (_skyDirector is null)
        {
            _skyDirector = new SkyEventDirector(context, simTime: present.SimTime);
        }
        else
        {
            _skyDirector.Reset(context, present.SimTime);
        }

        if (_skyConsequences is null || observatoryChanged)
        {
            _skyConsequences = new SkyEventConsequences(context);
        }
        else
        {
            _skyConsequences.Reconfigure(context, present.SimTime);
        }

        // Фильтр уведомлений привязан к месту наблюдения: на площадке сообщаем обо всех явлениях,
        // в полёте — только об опасных и редких. Смена места/планеты сбрасывает историю кулдаунов.
        _skyAnnouncer = new SkyEventAnnouncer(
            context.IsGround ? SkyAnnouncementScope.Ground : SkyAnnouncementScope.Flight);

        DarkSpace.Core.Utils.Logging.Log.Info(
            "SystemFlightView",
            $"Небо: планета {context.BodyIndex} ({context.PlanetType}), место {context.Site}, сторона дня {context.Daylight01:0.00}, событий в окне {_skyDirector.Plan.Count}.");
    }

    private SkyEventPlanetContext? BuildSkyContext(SimulationSnapshot present)
    {
        bool ground = _surfaceWalking
            || present.Landing.Phase == LandingPhase.Landed
            || present.Landing.Phase == LandingPhase.Descent
            || present.Landing.Phase == LandingPhase.Takeoff;
        int bodyIndex = ground && present.Landing.BodyIndex >= 0
            ? present.Landing.BodyIndex
            : _model.NearestBody(present.Position, present.SimTime);
        if (bodyIndex < 0 || bodyIndex >= _model.BodyCount)
        {
            return null;
        }

        SystemBody body = _model.Body(bodyIndex);
        PlanetData planet = body.Planet;
        if (ground)
        {
            double daylight = _surfaceVisual?.Sun.Daylight01 ?? 0.5;
            bool liquid = _surfaceLayout is not null && _surfaceLayout.Liquid != SurfaceLiquid.None;
            double gravity = _surfaceLayout?.GravityG ?? Math.Max(0.05, planet.Gravity);
            return SkyEventPlanetContext.Ground(
                _worldSeed,
                _model.System.GalaxyIndex,
                _model.System.Index,
                bodyIndex,
                planet,
                _model.System.Star,
                daylight,
                _model.HasStation,
                _model.System.HasAsteroidBelt,
                liquid,
                gravity);
        }

        return SkyEventPlanetContext.Orbit(
            _worldSeed,
            _model.System.GalaxyIndex,
            _model.System.Index,
            bodyIndex,
            planet,
            _model.System.Star,
            _model.HasStation,
            _model.System.HasAsteroidBelt,
            Math.Max(0.05, planet.Gravity));
    }

    private static ulong SkyObservatoryKey(SkyEventPlanetContext context)
        => SkyEventSeeds.Mix(
            SkyEventSeeds.Root(context.WorldSeed)
            ^ SkyEventSeeds.PackSystem(context.GalaxyIndex, context.SystemIndex)
            ^ context.PlanetSeed
            ^ (ulong)(uint)context.BodyIndex);

    private void ObserveSkyEvent(SkyEventInstance instance, SimulationSnapshot present)
    {
        // Журнал ведём всегда: «увидел» и «показали тост» — разные вещи.
        _skyState.Record(instance);

        DarkSpace.Core.Utils.Logging.Log.Info(
            "SystemFlightView",
            $"Небо: {instance.TypeId} «{instance.Title}» на {instance.StartSeconds:0} с, азимут {instance.AzimuthDeg:0}°, высота {instance.AltitudeDeg:0}°.");

        // Уведомление проходит детерминированный фильтр (зазор между сообщениями + кулдауны
        // категории/редкости): два события подряд не превращаются в очередь тостов.
        SkyEventAnnouncement? announcement = _skyAnnouncer?.Consider(instance, present.SimTime);
        if (announcement is null)
        {
            return;
        }

        SkyEventSnapshot snapshot = instance.ToSnapshot(present.SimTime);
        string toast = SkyEventText.ToastText(snapshot);
        if (_surfaceWalking)
        {
            _surfaceToast = toast;
            _surfaceToastTimer = SurfaceToastSeconds;
        }
        else
        {
            // В кокпите/полёте показываем сообщение только для того, что фильтр счёл важным:
            // торговая мелочь остаётся строкой HUD, а не всплывающим окном.
            ShowMessage(toast);
        }
    }

    private string ComposeSkyLine(SkyEventInstance? primary, double simTime)
    {
        if (primary is not null)
        {
            return SkyEventText.Line(primary.ToSnapshot(simTime), simTime);
        }

        SkyEventInstance? next = _skyDirector?.Plan.NextAfter(simTime);
        if (next is not null && next.StartSeconds - simTime <= 150.0)
        {
            return SkyEventText.Line(next.ToSnapshot(simTime), simTime);
        }

        return string.Empty;
    }

    /// <summary>
    /// Считает последствия активного события неба чистым ядром (<see cref="SkyEventConsequences"/>):
    /// урон/дозу/видимость/помехи и хуки наград. Мир не меняется — наружу идут только данные HUD.
    /// </summary>
    /// <param name="step">Результат шага директора неба.</param>
    /// <param name="present">Презентационный снимок текущего кадра.</param>
    private SkyConsequenceStepResult StepSkyConsequences(SkyEventStepResult step, SimulationSnapshot present)
    {
        if (_skyConsequences is null)
        {
            return default;
        }

        // Внутри корабля укрытие полное и щит работает; на прогулке защищает только скафандр.
        bool inShip = !_surfaceWalking;
        var input = new SkyConsequenceInput(
            inShip ? 1.0 : 0.0,
            _surfaceWalking ? SkySuitProtection01 : 0.0,
            inShip);
        return _skyConsequences.Step(step.Primary, present.SimTime, input);
    }

    /// <summary>
    /// Показывает предупреждение и карточку результата события неба в собственной зоне HUD.
    /// Результаты держатся <see cref="SkyResultSeconds"/> секунд и плавно гаснут.
    /// </summary>
    /// <param name="consequence">Последствия шага.</param>
    /// <param name="delta">Дельта времени кадра, секунды.</param>
    private void UpdateSkyConsequenceHud(SkyConsequenceStepResult consequence, double delta)
    {
        if (_skyConsequenceHud is null)
        {
            return;
        }

        if (consequence.Results.Count > 0)
        {
            _skyConsequenceResults.Clear();
            for (int i = 0; i < consequence.Results.Count && i < 2; i++)
            {
                _skyConsequenceResults.Add(consequence.Results[i]);
            }

            _skyResultTimer = SkyResultSeconds;
        }
        else if (_skyResultTimer > 0.0)
        {
            _skyResultTimer = Math.Max(0.0, _skyResultTimer - delta);
            if (_skyResultTimer <= 0.0)
            {
                _skyConsequenceResults.Clear();
            }
        }

        _skyConsequenceDetails.Clear();
        if (!string.IsNullOrEmpty(consequence.Summary))
        {
            _skyConsequenceDetails.Add(consequence.Summary);
        }

        _skyConsequenceHud.Active = true;
        _skyConsequenceHud.WarnLine = _skyWarnLine;
        _skyConsequenceHud.WarnSeverity = _skyWarnSeverity;
        _skyConsequenceHud.DetailLines = _skyConsequenceDetails;
        _skyConsequenceHud.ResultLines = _skyConsequenceResults;
        _skyConsequenceHud.ResultAlpha = _skyResultTimer <= 0.0
            ? 0.0f
            : _skyResultTimer < 1.0 ? (float)_skyResultTimer : 1.0f;
        _skyConsequenceHud.PulseTime = (float)_skyAnimTime;
        _skyConsequenceHud.QueueRedraw();
    }

    /// <summary>Скрывает оверлей последствий (полёт, смена сцены наблюдения, сброс).</summary>
    private void HideSkyConsequenceHud()
    {
        if (_skyConsequenceHud is null || !_skyConsequenceHud.Active)
        {
            return;
        }

        _skyConsequenceHud.Active = false;
        _skyConsequenceHud.WarnLine = string.Empty;
        _skyConsequenceHud.DetailLines = Array.Empty<string>();
        _skyConsequenceHud.ResultLines = Array.Empty<string>();
        _skyConsequenceHud.QueueRedraw();
    }

    private void ClearSkyHud()
    {
        _skySurfaceLine = string.Empty;
        _skyFlightLine = string.Empty;
        _skyLineDanger = 0;
        _skyWarnLine = string.Empty;
        _skyWarnSeverity = 0;
        _skyResultTimer = 0.0;
        _skyConsequenceDetails.Clear();
        _skyConsequenceResults.Clear();
        HideSkyConsequenceHud();
        if (_surfaceHud is not null)
        {
            _surfaceHud.SkyLine = string.Empty;
            _surfaceHud.SkyDanger = 0;
        }

        _hud.SkyEventLine = string.Empty;
        _hud.SkyEventDanger = 0;
    }

    // ----------------------------------------------------------------------------------------
    // Low-poly сцена неба (без тяжёлых частиц: только несколько мешей и аддитивные полосы)
    // ----------------------------------------------------------------------------------------

    private void EnsureSkyRig()
    {
        if (_surfaceWorld is null)
        {
            return;
        }

        if (_skyRig is not null && IsInstanceValid(_skyRig) && _skyRig.GetParent() == _surfaceWorld)
        {
            return;
        }

        if (_skyRig is not null && IsInstanceValid(_skyRig))
        {
            _skyRig.GetParent()?.RemoveChild(_skyRig);
            _skyRig.QueueFree();
        }

        _skyMeteors.Clear();
        _skyAuroraBands.Clear();
        _skyStormSheets.Clear();
        _skyTideFoam.Clear();
        bool lowSpec = PlatformProfile.LowSpec;
        // Материалы небесных тел берут щадящий режим из плана качества полёта (LowSpec выключает
        // блик/отражение), а геометрия — из профиля устройства, как раньше.
        bool themeLowSpec = FlightQuality.LowSpecShaders;

        _skyRig = new Node3D { Name = "SkyEvents" };
        _surfaceWorld.AddChild(_skyRig);

        var meteorMaterial = SkyMaterial(new Color(1.0f, 0.92f, 0.72f), 0.95f, additive: true, billboard: false);
        _skyMeteorRoot = new Node3D { Name = "Meteors", Visible = false };
        _skyRig.AddChild(_skyMeteorRoot);
        int meteors = SkyEventVisualRules.StreakCount(SkyEventKind.MeteorShower, lowSpec);
        for (int i = 0; i < meteors; i++)
        {
            var streak = new MeshInstance3D
            {
                Name = $"Meteor{i}",
                Mesh = new BoxMesh { Size = new Vector3(3.2f, 3.2f, 46.0f) },
                // Свой материал на штрих: прозрачность каждого гаснет по своей фазе, а не общей.
                MaterialOverride = (StandardMaterial3D)meteorMaterial.Duplicate(),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _skyMeteorRoot.AddChild(streak);
            _skyMeteors.Add(streak);
        }

        var auroraMaterial = SkyMaterial(new Color(0.35f, 1.0f, 0.78f), 0.55f, additive: true, billboard: true);
        _skyAuroraRoot = new Node3D { Name = "Aurora", Visible = false };
        _skyRig.AddChild(_skyAuroraRoot);
        int bands = SkyEventVisualRules.AuroraBandCount(lowSpec);
        for (int i = 0; i < bands; i++)
        {
            var band = new MeshInstance3D
            {
                Name = $"Aurora{i}",
                Mesh = new QuadMesh { Size = new Vector2(1.0f, 1.0f) },
                MaterialOverride = (StandardMaterial3D)auroraMaterial.Duplicate(),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            // Полосы чуть разного оттенка: зелёный у горизонта, фиолетовый к зениту.
            float shift = i / (float)Math.Max(1, bands - 1);
            ((StandardMaterial3D)band.MaterialOverride).AlbedoColor = new Color(
                0.28f + (0.32f * shift),
                1.0f - (0.15f * shift),
                0.80f - (0.25f * shift),
                0.5f);
            _skyAuroraRoot.AddChild(band);
            _skyAuroraBands.Add(band);
        }

        Color stormColor = new(0.55f, 0.46f, 0.32f);
        var stormMaterial = SkyMaterial(stormColor, 0.35f, additive: false, billboard: true);
        _skyStormRoot = new Node3D { Name = "Storms", Visible = false };
        _skyRig.AddChild(_skyStormRoot);
        int sheets = SkyEventVisualRules.StormSheetCount(lowSpec);
        for (int i = 0; i < sheets; i++)
        {
            var sheet = new MeshInstance3D
            {
                Name = $"Storm{i}",
                Mesh = new QuadMesh { Size = new Vector2(1.0f, 1.0f) },
                MaterialOverride = (StandardMaterial3D)stormMaterial.Duplicate(),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            _skyStormRoot.AddChild(sheet);
            _skyStormSheets.Add(sheet);
        }

        var tideMaterial = SkyMaterial(new Color(0.82f, 0.94f, 1.0f), 0.45f, additive: false, billboard: false);
        _skyTideRoot = new Node3D { Name = "Tide", Visible = false };
        _skyRig.AddChild(_skyTideRoot);
        int foamSheets = SkyEventVisualRules.TideFoamCount(lowSpec);
        for (int i = 0; i < foamSheets; i++)
        {
            var foam = new MeshInstance3D
            {
                Name = $"TideFoam{i}",
                Mesh = new QuadMesh { Size = new Vector2(1.0f, 1.0f) },
                MaterialOverride = (StandardMaterial3D)tideMaterial.Duplicate(),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(-90.0f, 0.0f, 0.0f),
            };
            _skyTideRoot.AddChild(foam);
            _skyTideFoam.Add(foam);
        }

        var shipMaterial = FlightMaterialTheme.Create(
            FlightSurfaceKind.ShipHull,
            new Color(0.55f, 0.58f, 0.62f),
            themeLowSpec,
            _worldSeed);
        _skyShip = new MeshInstance3D
        {
            Name = "PassingShip",
            Mesh = BuildSkyShipMesh(),
            MaterialOverride = shipMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyRig.AddChild(_skyShip);
        TrackThemedMesh(_skyShip, FlightSurfaceKind.ShipHull, new Color(0.55f, 0.58f, 0.62f));

        _skyRock = new MeshInstance3D
        {
            Name = "PassingRock",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 1.6f, RadialSegments = 6, Rings = 4 },
            // Проходящий астероид — пресет Detail: камень и грубая пыль поверх него.
            MaterialOverride = FlightMaterialTheme.Create(
                FlightSurfaceKind.Asteroid,
                new Color(0.36f, 0.33f, 0.30f),
                themeLowSpec,
                _worldSeed),
            Scale = new Vector3(1.0f, 0.72f, 1.15f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyRig.AddChild(_skyRock);
        TrackThemedMesh(_skyRock, FlightSurfaceKind.Asteroid, new Color(0.36f, 0.33f, 0.30f));

        _skyPoint = new MeshInstance3D
        {
            Name = "PassingPoint",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 6, Rings = 3 },
            MaterialOverride = SkyMaterial(new Color(0.85f, 0.95f, 1.0f), 0.95f, additive: true, billboard: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyRig.AddChild(_skyPoint);

        _skyCapsule = new MeshInstance3D
        {
            Name = "DescentCapsule",
            Mesh = new CapsuleMesh { Radius = 0.5f, Height = 2.2f, RadialSegments = 8, Rings = 3 },
            MaterialOverride = FlightMaterialTheme.Create(
                FlightSurfaceKind.ShipHull,
                new Color(0.72f, 0.72f, 0.70f),
                themeLowSpec,
                _worldSeed),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyRig.AddChild(_skyCapsule);
        TrackThemedMesh(_skyCapsule, FlightSurfaceKind.ShipHull, new Color(0.72f, 0.72f, 0.70f));

        _skyDisc = new MeshInstance3D
        {
            Name = "EclipseDisc",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 14, Rings = 6 },
            MaterialOverride = SkyMaterial(new Color(0.02f, 0.02f, 0.03f), 1.0f, additive: false, billboard: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyRig.AddChild(_skyDisc);

        _skyFlash = new MeshInstance3D
        {
            Name = "SolarFlash",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = SkyMaterial(new Color(1.0f, 0.94f, 0.72f), 0.8f, additive: true, billboard: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _skyRig.AddChild(_skyFlash);
    }

    private static Mesh BuildSkyShipMesh()
    {
        // Простой силуэт: корпус-призма и два крыла. Один меш — один вызов отрисовки.
        var hull = new BoxMesh { Size = new Vector3(5.0f, 1.6f, 14.0f) };
        var wing = new BoxMesh { Size = new Vector3(16.0f, 0.5f, 4.0f) };
        var tail = new BoxMesh { Size = new Vector3(0.8f, 3.0f, 3.0f) };
        var mesh = new ArrayMesh();
        AddMeshSurface(mesh, hull, Transform3D.Identity);
        AddMeshSurface(mesh, wing, new Transform3D(Basis.Identity, new Vector3(0.0f, 0.0f, 1.5f)));
        AddMeshSurface(mesh, tail, new Transform3D(Basis.Identity, new Vector3(0.0f, 1.6f, 5.0f)));
        return mesh;
    }

    private static void AddMeshSurface(ArrayMesh target, PrimitiveMesh source, Transform3D transform)
    {
        Godot.Collections.Array arrays = source.GetMeshArrays();
        Godot.Collections.Array transformed = new();
        transformed.Resize((int)Mesh.ArrayType.Max);
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = transform * vertices[i];
        }

        transformed[(int)Mesh.ArrayType.Vertex] = vertices;
        transformed[(int)Mesh.ArrayType.Normal] = arrays[(int)Mesh.ArrayType.Normal];
        transformed[(int)Mesh.ArrayType.Index] = arrays[(int)Mesh.ArrayType.Index];
        target.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, transformed);
    }

    private static StandardMaterial3D SkyMaterial(Color color, float alpha, bool additive, bool billboard)
    {
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(color.R, color.G, color.B, alpha),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            DisableReceiveShadows = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        if (billboard)
        {
            material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
            material.BillboardKeepScale = true;
        }

        if (additive)
        {
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = 1.4f;
        }

        return material;
    }

    private void HideSkyRig()
    {
        if (_skyRig is not null && IsInstanceValid(_skyRig))
        {
            _skyRig.Visible = false;
        }
    }

    private void UpdateSkyVisuals(SimulationSnapshot present, SkyEventInstance? primary, double simTime)
    {
        if (_skyRig is null || !IsInstanceValid(_skyRig))
        {
            return;
        }

        _skyRig.Visible = true;
        Vector3 player = new(
            (float)(present.Expedition.Walker.X + SkyRigMarginMeters),
            (float)present.Expedition.Walker.Y,
            (float)present.Expedition.Walker.Z);
        SkyEventSnapshot? snapshot = primary?.ToSnapshot(simTime);
        SkyEventKind kind = snapshot?.Kind ?? (SkyEventKind)(-1);
        bool active = snapshot is { IsActive: true } && snapshot.Intensity01 > 0.02;

        UpdateSkyMeteors(player, snapshot, kind, simTime, active);
        UpdateSkyAurora(player, snapshot, kind, active);
        UpdateSkyStorm(player, snapshot, kind, active);
        UpdateSkyTide(player, snapshot, kind, active);
        UpdateSkyHeavy(player, snapshot, kind, active);
    }

    private void UpdateSkyMeteors(
        Vector3 player,
        SkyEventSnapshot? snapshot,
        SkyEventKind kind,
        double simTime,
        bool active)
    {
        bool show = active && kind is SkyEventKind.MeteorShower or SkyEventKind.Bolide
            or SkyEventKind.DebrisFall;
        if (_skyMeteorRoot is null || !IsInstanceValid(_skyMeteorRoot))
        {
            return;
        }

        _skyMeteorRoot.Visible = show;
        if (!show || snapshot is null || _skyMeteors.Count == 0)
        {
            return;
        }

        int count = kind == SkyEventKind.DebrisFall ? Math.Min(_skyMeteors.Count, 4) : _skyMeteors.Count;
        double seedShift = (snapshot.Id % 4096UL) * 0.001;
        // Для метеоров угловая скорость — скорость самих штрихов, а не дрейф всего поля:
        // возвращаем базовый азимут начала окна, иначе поток за десяток секунд облетает всё небо.
        double baseAzimuth = snapshot.AzimuthDeg
            - (snapshot.AngularSpeedDegPerSec * Math.Max(0.0, simTime - snapshot.StartSeconds));
        for (int i = 0; i < _skyMeteors.Count; i++)
        {
            MeshInstance3D streak = _skyMeteors[i];
            bool visible = i < count;
            streak.Visible = visible;
            if (!visible)
            {
                continue;
            }

            double cycle = (kind == SkyEventKind.DebrisFall ? 2.4 : 1.5) + ((i % 3) * 0.35);
            double phase = ((simTime + seedShift) / cycle) + (i * 0.37);
            double t = phase - Math.Floor(phase);
            double azimuth = baseAzimuth + (i * 9.0) - 22.0 + (t * 16.0);
            double altitude = Math.Clamp(snapshot.AltitudeDeg + 8.0 - (i * 1.5) - (t * 14.0), 5.0, 88.0);
            Vector3 direction = SkyDirection(azimuth, altitude);
            Vector3 next = SkyDirection(azimuth + 1.2, altitude - 1.8);
            streak.Position = player + (direction * SkyMeteorRadiusMeters);
            float fade = (float)Math.Sin(t * Math.PI);
            float length = kind == SkyEventKind.DebrisFall ? 1.8f : 1.0f;
            streak.Scale = new Vector3(1.0f, 1.0f, Math.Max(0.15f, fade) * length);
            Vector3 target = player + (next * SkyMeteorRadiusMeters);
            if (streak.Position.DistanceSquaredTo(target) > 1e-4f)
            {
                streak.LookAt(target, Vector3.Up);
            }

            if (streak.MaterialOverride is StandardMaterial3D material)
            {
                Color color = material.AlbedoColor;
                material.AlbedoColor = new Color(color.R, color.G, color.B, 0.25f + (0.75f * fade));
            }
        }
    }

    private void UpdateSkyAurora(Vector3 player, SkyEventSnapshot? snapshot, SkyEventKind kind, bool active)
    {
        bool show = active && kind == SkyEventKind.Aurora;
        if (_skyAuroraRoot is null || !IsInstanceValid(_skyAuroraRoot))
        {
            return;
        }

        _skyAuroraRoot.Visible = show;
        if (!show || snapshot is null)
        {
            return;
        }

        int count = _skyAuroraBands.Count;
        for (int i = 0; i < count; i++)
        {
            MeshInstance3D band = _skyAuroraBands[i];
            double spread = count <= 1 ? 0.0 : (i / (double)(count - 1)) - 0.5;
            double sway = Math.Sin((_skyAnimTime * 0.35) + (i * 1.1)) * 4.0;
            double azimuth = snapshot.AzimuthDeg + (spread * 46.0) + sway;
            double altitude = Math.Clamp(snapshot.AltitudeDeg + (spread * 12.0), 10.0, 88.0);
            band.Position = player + (SkyDirection(azimuth, altitude) * SkyAuroraRadiusMeters);
            float pulse = 0.55f + (0.45f * (float)Math.Sin((_skyAnimTime * 0.9) + (i * 0.8)));
            float width = 420.0f * (0.7f + (0.3f * pulse));
            band.Scale = new Vector3(width, (float)(240.0 + (spread * 90.0)), 1.0f);
            if (band.MaterialOverride is StandardMaterial3D material)
            {
                Color color = material.AlbedoColor;
                material.AlbedoColor = new Color(color.R, color.G, color.B, (float)snapshot.Intensity01 * 0.42f * pulse);
            }
        }
    }

    private void UpdateSkyStorm(Vector3 player, SkyEventSnapshot? snapshot, SkyEventKind kind, bool active)
    {
        bool storm = active && kind is SkyEventKind.DustStorm or SkyEventKind.AcidStorm;
        if (_skyStormRoot is null || !IsInstanceValid(_skyStormRoot))
        {
            return;
        }

        _skyStormRoot.Visible = storm;
        if (!storm || snapshot is null)
        {
            return;
        }

        Color tint = kind == SkyEventKind.AcidStorm
            ? new Color(0.55f, 0.85f, 0.35f)
            : new Color(0.58f, 0.47f, 0.32f);
        int count = _skyStormSheets.Count;
        for (int i = 0; i < count; i++)
        {
            MeshInstance3D sheet = _skyStormSheets[i];
            double angle = (snapshot.AzimuthDeg + (i * 360.0 / count) + (_skyAnimTime * 9.0)) * Math.PI / 180.0;
            float radius = SkyStormRadiusMeters + ((i % 3) * 14.0f);
            float height = 9.0f + ((i % 4) * 6.0f);
            sheet.Position = new Vector3(
                player.X + ((float)Math.Sin(angle) * radius),
                player.Y + height,
                player.Z - ((float)Math.Cos(angle) * radius));
            float billow = 0.75f + (0.25f * (float)Math.Sin((_skyAnimTime * 1.7) + i));
            sheet.Scale = new Vector3(46.0f * billow, 34.0f * billow, 1.0f);
            if (sheet.MaterialOverride is StandardMaterial3D material)
            {
                material.AlbedoColor = new Color(tint.R, tint.G, tint.B, (float)snapshot.Intensity01 * 0.42f);
            }
        }
    }

    private void UpdateSkyTide(Vector3 player, SkyEventSnapshot? snapshot, SkyEventKind kind, bool active)
    {
        bool tide = active && kind == SkyEventKind.TideSurge;
        if (_skyTideRoot is null || !IsInstanceValid(_skyTideRoot))
        {
            return;
        }

        if (!tide || snapshot is null || _surfaceLayout is null)
        {
            _skyTideRoot.Visible = false;
            return;
        }

        _skyTideRoot.Visible = true;
        float level = (float)_surfaceLayout.LiquidLevelMeters + 0.12f;
        float surge = 0.6f + (0.4f * (float)snapshot.Progress01);
        int count = _skyTideFoam.Count;
        for (int i = 0; i < count; i++)
        {
            MeshInstance3D foam = _skyTideFoam[i];
            double angle = (snapshot.AzimuthDeg + (i * 360.0 / count)) * Math.PI / 180.0;
            float radius = (48.0f + (i * 26.0f)) * surge;
            foam.Position = new Vector3(
                player.X + ((float)Math.Sin(angle) * radius),
                level + ((i % 2) * 0.06f),
                player.Z - ((float)Math.Cos(angle) * radius));
            float size = 26.0f + (i * 6.0f);
            foam.Scale = new Vector3(size, size * 0.7f, 1.0f);
            if (foam.MaterialOverride is StandardMaterial3D material)
            {
                Color color = material.AlbedoColor;
                material.AlbedoColor = new Color(color.R, color.G, color.B, (float)snapshot.Intensity01 * 0.35f);
            }
        }
    }

    private void UpdateSkyHeavy(Vector3 player, SkyEventSnapshot? snapshot, SkyEventKind kind, bool active)
    {
        if (_skyShip is null || _skyRock is null || _skyPoint is null
            || _skyCapsule is null || _skyDisc is null || _skyFlash is null)
        {
            return;
        }

        _skyShip.Visible = false;
        _skyRock.Visible = false;
        _skyPoint.Visible = false;
        _skyCapsule.Visible = false;
        _skyDisc.Visible = false;
        _skyFlash.Visible = false;
        if (!active || snapshot is null)
        {
            return;
        }

        Vector3 direction = SkyDirection(snapshot.AzimuthDeg, snapshot.AltitudeDeg);
        Vector3 position = player + (direction * SkyHeavyRadiusMeters);
        float intensity = (float)snapshot.Intensity01;
        switch (kind)
        {
            case SkyEventKind.ShipTrade:
            case SkyEventKind.ShipPatrol:
            case SkyEventKind.ShipPirate:
            case SkyEventKind.ShipCult:
                PlaceSkyObject(_skyShip, position, 6.0f + (float)(snapshot.AngularSizeDeg * 4.0), snapshot.AzimuthDeg);
                break;

            case SkyEventKind.AsteroidPass:
                PlaceSkyObject(_skyRock, position, 10.0f + (float)(snapshot.AngularSizeDeg * 16.0), snapshot.AzimuthDeg);
                break;

            case SkyEventKind.SatellitePass:
                PlaceSkyObject(_skyPoint, position, 7.0f, snapshot.AzimuthDeg);
                break;

            case SkyEventKind.StationPass:
                PlaceSkyObject(_skyPoint, position, 16.0f, snapshot.AzimuthDeg);
                break;

            case SkyEventKind.DescentCapsule:
                PlaceSkyObject(_skyCapsule, position, 14.0f, snapshot.AzimuthDeg, vertical: true);
                break;

            case SkyEventKind.Eclipse:
                _skyDisc.Visible = true;
                _skyDisc.Position = position;
                float disc = 110.0f + (float)(snapshot.AngularSizeDeg * 14.0);
                _skyDisc.Scale = new Vector3(disc, disc, disc);
                break;

            case SkyEventKind.SolarFlare:
                _skyFlash.Visible = true;
                _skyFlash.Position = position;
                float flash = 55.0f + (75.0f * intensity);
                _skyFlash.Scale = new Vector3(flash, flash, flash);
                if (_skyFlash.MaterialOverride is StandardMaterial3D flashMaterial)
                {
                    flashMaterial.AlbedoColor = new Color(1.0f, 0.95f, 0.74f, 0.35f + (0.5f * intensity));
                }

                break;
        }
    }

    private static void PlaceSkyObject(
        MeshInstance3D node,
        Vector3 position,
        float scale,
        double azimuthDeg,
        bool vertical = false)
    {
        node.Visible = true;
        node.Position = position;
        node.Scale = Vector3.One * scale;
        node.RotationDegrees = vertical
            ? new Vector3(0.0f, 0.0f, 0.0f)
            : new Vector3(0.0f, (float)(90.0 - azimuthDeg), 0.0f);
    }

    private static Vector3 SkyDirection(double azimuthDeg, double altitudeDeg)
    {
        double azimuth = azimuthDeg * Math.PI / 180.0;
        double altitude = Math.Clamp(altitudeDeg, -89.0, 89.0) * Math.PI / 180.0;
        double horizontal = Math.Cos(altitude);
        // 0° — по носу корабля (−Z), 90° — вправо (+X): тот же кадр, что у камеры прогулки.
        return new Vector3(
            (float)(Math.Sin(azimuth) * horizontal),
            (float)Math.Sin(altitude),
            (float)(-Math.Cos(azimuth) * horizontal));
    }
}