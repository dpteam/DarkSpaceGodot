using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Cameras;
using DarkSpace.Core.Computers;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using DarkSpace.Core.Emotes;
using DarkSpace.Core.Input;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Simulation.Start;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Core.Visuals;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Diagnostics;
using DarkSpace.Gameplay.Landing;
using DarkSpace.Gameplay.Station;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Gameplay.Emotes;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Gameplay.Ranks;
using DarkSpace.UI.Guide;
using DarkSpace.UI.Hud;
using DarkSpace.UI.Input;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Полёт по звёздной системе в духе Elite: <b>вид от первого лица</b> из кабины, звёздная пыль,
/// летящая мимо (ощущение скорости), прицел по центру и приборная панель со сканером.
/// </summary>
/// <remarks>
/// <para>
/// В ClassicElite скорость направлена вдоль носа, в Frontier6DOF корабль сохраняет инерцию
/// и маневрирует по трём осям. Камера стоит в носу корабля и смотрит вперёд, поэтому при
/// манёвре вращается всё звёздное окружение.
/// </para>
/// <para>
/// Звёздная пыль — облако частиц вокруг корабля с заворачиванием (wrap) по границам бокса: корабль
/// «пролетает» сквозь бесконечное поле пыли, что и даёт ощущение скорости.
/// </para>
/// <para>
/// Управление (как в Elite): W/S — тангаж, A/D — крен, Q/E — рыскание, Shift — разгон, Ctrl — торможение,
/// В Frontier6DOF стрелки и правый стик задают боковую и вертикальную тягу, Ctrl — реверс.
/// T — цель, F — посадка, G — стыковка, Esc — пауза.
/// </para>
/// </remarks>
public partial class SystemFlightView : Node3D
{
    private const double FixedDelta = 1.0 / 60.0;
    // Полоса O (орбита, 1 ед. = 1 а.е.): бокс пыли 0.5 а.е. Размер пылинки задаётся её угловым
    // радиусом от камеры — это КРУГЛАЯ искра, а не штрих: вытянутые «белые линии» в космосе
    // читались как артефакт рендера.
    private const float DustOrbitBoxHalfAu = 0.25f;
    private const float DustOrbitNearAu = 0.012f;
    // Полоса P (планета, 1 ед. = 1 км): бокс 2 км; вблизи камеры пыль скрывается.
    private const float DustPlanetBoxHalfKm = 2.0f;
    private const float DustPlanetNearKm = 0.04f;
    // Угловой радиус пылинки (рад): ~1 px на 640×480 при любой дистанции — точка, не полоса.
    private const float DustAngularRadius = 0.0022f;
    // Разброс размера пылинок (множитель радиуса): ближние/дальние искры не одинаковы.
    private const float DustSizeMin = 0.65f;
    private const float DustSizeMax = 1.35f;
    private const float OrbitSunLightRangeAu = 500.0f;
    private const float BaseFov = 78.0f;
    private const float SpeedFovKick = 14.0f;
    // Калибровка под тиковый ввод: импульс мыши теперь применяется и затухает на фиксированном шаге 1/60,
    // поэтому 0.035 * 0.92 даёт тот же суммарный угол поворота, что и прежняя 60-fps схема.
    private const float MouseSensitivity = 0.0322f;
    private const double VelocityMarkerThreshold = 0.0002;
    private const double ThrustResponse = 9.0;
    // Не больше ~83 мс симуляции за кадр: после хитча отбрасываем задолженность,
    // иначе телепорт-рывок и риск спирали смерти (тик дороже бюджета кадра).
    private const int MaxSimStepsPerFrame = 5;
    // Полоса L: оверлей посадки проявляется на входе в атмосферу (Progress 0.18..0.28).
    private const double LandingFuelReserve = LandingProfile.LandingFuelCost + LandingProfile.TakeoffFuelCost;
    private const double TransientMessageSeconds = 3.0;
    private const float MarkerMargin = 16.0f;
    private const float StationBuildRadiusKm = (float)ScaleModelV2.StationRadiusKm;
    // На стыковке камера отходит на 2 км назад от центра корабля (модель 20 м стоит на 0.51 км
    // снаружи швартовного порта, т.е. в 1.49 км от камеры): станция радиусом 2 км закрывает ~80 %
    // обзора, а корабль читается маленькой песчинкой (~0.8°) на её фоне.
    private const float DockCameraBackoffKm = 2.0f;
    private const float DockCameraBlendSeconds = 0.35f;
    private const string HubScenePath = "res://src/Gameplay/Station/StationHubView.tscn";
    private const double EngineBoostThreshold = 0.78;
    // Выход из игры из паузы: короткий фейд аудио и задержка перед Quit (как в главном меню).
    private const float QuitFadeSeconds = 0.15f;
    private const double QuitDelaySeconds = 0.16;

    private GameServer _server = null!;
    private GameClient _client = null!;
    private StarSystemModel _model = null!;

    // Сетевой режим (autoload NetSession): Off — прежний локальный путь, Host — RoomHost, Client — RoomClient.
    private NetSession? _netSession;
    private NetSessionMode _netMode = NetSessionMode.Off;
    private NetworkSnapshotTimeline? _netTimeline;
    private CrewOverlay? _crewOverlay;
    private EmoteWheelPanel? _emoteWheel;
    private bool _emoteWheelWasOpen;
    private float _emoteGuardTimer;
    private PingWheelPanel? _pingWheel;
    private PingMarkersOverlay? _pingOverlay;
    private bool _pingWheelWasOpen;
    private float _pingGuardTimer;
    private long _pingMarkerSequence;
    private double _netClock;
    private bool _netSynced;
    private bool _netDisconnected;
    private int _galaxyIndex;

    private Camera3D _camera = null!;
    private MeshInstance3D _starNode = null!;
    private MeshInstance3D? _starCorona;
    private OmniLight3D? _starOrbitLight;
    private DirectionalLight3D _sunLight = null!;
    private Node3D _stationNode = null!;
    private MeshInstance3D? _stationRing;
    private Basis _stationRingBaseBasis = Basis.Identity;
    private LandingOverlay _landingOverlay = null!;
    private ShipHud _hud = null!;
    private MarketPanel _marketPanel = null!;
    private ComputerPanel _computerPanel = null!;
    private GuidePanel _guidePanel = null!;
    private SystemMapOverlay _mapOverlay = null!;
    private UniverseMapPanel? _universeMap;
    private bool _universeMapOpen;
    private bool _universeMapPushedModal;
    private RunHudOverlay _runHud = null!;
    private MissionPanel _missionPanel = null!;
    private RunSummaryPanel _summaryPanel = null!;
    private FlightSystemsOverlay _systemsHud = null!;
    private FlightWarpEffects _warpEffects = null!;
    private PalettePanel _palettePanel = null!;
    private PauseMenuPanel _pauseMenu = null!;
    private CanvasLayer _hudLayer = null!;
    // Единый контейнер полётного HUD в координатах кадра 640×480: в «Растянуть» растягивается на
    // всё окно (рама кокпита и safe zones по фактическому кадру), в «Вписать»/«Пикселях» — центр.
    private Control _hudFrame = null!;
    private readonly OverlayStackModel _overlayStack = new();
    private readonly List<HudOverlayKind> _overlayOpenBuffer = new(16);
    private WorldEnvironment _flightEnvironment = null!;
    private StationHubView? _dockedHub;
    private StationHubController? _hubController;
    private bool _dockedHubOpen;
    private RunStartPlan? _startPlan;
    private bool _currDockedAtStart;
    private bool _hasInitialMission;
    private ulong _worldSeed;
    private int _systemIndex;
    private AudioState _audioState = AudioState.None;
    private long _lastAudioNoticeId;
    private bool _hasFlightAudioSample;
    private uint _scannerContactMask;
    private StarSystemModel? _scannerModel;
    private WarpOverlay _warp = null!;
    private bool _leaving;
    private bool _marketOpen;
    private bool _computerOpen;
    private bool _guideOpen;
    // Переключатель путеводителя: первое нажатие открывает, второе закрывает, а «двойной тап»
    // во время закрывающего перехода не открывает панель заново (см. ModalContextModel).
    private readonly ModalContextModel _guideModal = new();
    private bool _mapOpen;
    private bool _missionOpen;
    private bool _summaryOpen;
    private bool _paletteOpen;
    private bool _pauseOpen;
    private bool _quitting;
    private bool _nextRunRequested;
    private int _summaryRunIndex = -1;
    private bool _prevDockedStation;
    private Label _status = null!;
    private Label _targetInfo = null!;
    private Label _help = null!;

    private readonly List<MeshInstance3D> _planetNodes = new();
    private readonly List<ShaderMaterial> _planetMaterials = new();
    private readonly List<(int BodyIndex, MeshInstance3D Node, ShaderMaterial Material)> _atmosphereMaterials = new();

    /// <summary>Облик атмосферы по телу: химия для терминатора/дымки, чтобы свет звезды не стирал её.</summary>
    private readonly Dictionary<int, AtmosphereShaderLook> _atmosphereLooks = new();

    private MultiMesh _dust = null!;
    private MultiMeshInstance3D _dustNode = null!;
    private Vector3[] _dustPositions = null!;
    private float[] _dustSizes = null!;
    private DeterministicRandom _dustRandom = null!;
    private FlightRenderBand _dustBand = FlightRenderBand.Orbit;

    private FlightRenderBand _band = FlightRenderBand.Orbit;
    private FlightRenderBand _currentBand = FlightRenderBand.Orbit;
    private int _bandPlanet = -1;
    private bool _flightInputSuppressed;
    private string _message = string.Empty;
    private double _messageTimer;
    private double _lastLandingAltitudeKm;
    private double _verticalSpeedKmPerSec;
    private bool _hasLandingAltitudeSample;
    private float _dockCameraBlend;

    private double _accumulator;
    private long _commandSequence;
    private Vector3D _lastThrust = new(123.0, 123.0, 123.0);
    private Vector3D _lastRotation = new(123.0, 123.0, 123.0);
    private Vector3D _mouseRotation = Vector3D.Zero;
    private Vector2 _mouseDelta = Vector2.Zero;
    private double _thrustLevel;
    private SimulationSnapshot? _prevSnapshot;
    private SimulationSnapshot? _currSnapshot;
    private readonly HoldTracker _exitHold = new();
    private readonly HoldTracker _abandonHold = new();
    private string _lastHelpText = string.Empty;

    // Краткие подсказки HUD живут 4–6 с и не повторяются в той же ситуации (см. HudHintLifetime):
    // постоянных строк помощи больше нет — полный список клавиш в «Путеводителе» (H/F1).
    private const string FlightPromptHintId = "flight.prompt";
    private const string FlightGuideHintId = "flight.guide";
    private const string FlightGuideHintContext = "flight-start";
    private readonly HudHintSchedule _hudHints = new();
    private double _hudHintClock;
    private bool _statusZoneApplied;
    private bool _statusZoneLanding;
    private static readonly InputAction[] GuideActions =
    {
        InputAction.UiLeft, InputAction.UiRight, InputAction.UiPageUp, InputAction.UiPageDown,
        InputAction.UiTabPrev, InputAction.UiTabNext, InputAction.UiConfirm, InputAction.GuideBackToList,
    };

    /// <inheritdoc />
    public override void _Ready()
    {
        Log.AddSink(new GodotLogSink());
        GameContext.EnsureSaveDirectory();

        _hud = GetNode<ShipHud>("Hud/Scanner");
        _marketPanel = GetNode<MarketPanel>("Hud/Market");
        _computerPanel = GetNode<ComputerPanel>("Hud/Computer");
        _guidePanel = GetNode<GuidePanel>("Hud/Guide");
        _mapOverlay = GetNode<SystemMapOverlay>("Hud/MapOverlay");
        _status = GetNode<Label>("Hud/Status");
        _targetInfo = GetNode<Label>("Hud/TargetInfo");
        _help = GetNode<Label>("Hud/Help");
        _marketPanel.Visible = false;
        _computerPanel.Visible = false;
        _guidePanel.Visible = false;
        _mapOverlay.Visible = false;

        // Постоянный autoload-оверлей перехода (переживает смену сцены под непрозрачным порталом).
        _warp = GetNode<WarpOverlay>("/root/WarpOverlay");
        Controls.Reset(InputContext.Flight);
        SetupM0Ui();
        SetupGuidanceUi();
        SetupNavigationUi();
        SetupOnboardingUi();
        SetupShipInteriorUi();

        _netSession = NetSession.Instance;
        _netMode = _netSession?.Mode ?? NetSessionMode.Off;
        // План бесшовного старта забираем один раз на сцену: главное меню просит начать смену
        // в доке станции (3D-хаб поверх этого же полёта), без отдельной сцены и карточки.
        _startPlan = GameContext.ConsumeStartPlan();
        if (_netMode == NetSessionMode.Off)
        {
            StartLocalHost();
        }
        else
        {
            StartNetworkSession();
        }

        Controls.SetFlightMode(CurrentFlightMode);
        // Розыск Phase 1: локальная сессия после выбора системы/сети (сид и юрисдикция уже известны).
        InitializeWanted();
        // Журнал заданий: общий рантайм с хабом, HUD-плашка и F3/пункт паузы.
        SetupQuestUi();
        _lastHelpText = string.Empty;
        _help.Text = string.Empty;
        SetupFlightQuality();
        SetupSeamlessWorld();
        BuildScene();
        BuildStardust();
        // Вид корабля — представление поверх той же сцены: модель-«Утренняя Звезда» и выбор из настроек.
        SetupFlightView();
        ApplyFlightQuality(_flightQuality, rebuildGeometry: false, announce: false);
        SetupCosmicLighting();
        SetupCuriosities();
        SetupPlanemos();
        _landingOverlay = new LandingOverlay { Name = "LandingOverlay" };
        AddChild(_landingOverlay);
        SetupSurfaceUi();

        // Компаньон-питомец для пешей прогулки по поверхности (issue #3): standalone-узел,
        // сам находит Kolobok и переживает перестройку участка, не меняя логику полёта.
        if (FindChild("PetCompanion", recursive: false, owned: false) is null)
        {
            AddChild(new DarkSpace.Gameplay.Pets.PetCompanionHost { Name = "PetCompanion" });
        }

        SetupInventory();

        SetupCrewOverlay();
        SetupTtsUi();

        // Цель по умолчанию — тело 0, но контракт из хаба уже мог выставить свою цель с тика 0.
        // Клиент не шлёт автоцель: её выставит хост, а команда может быть запрещена ролью.
        if (_netMode != NetSessionMode.Client && _model.BodyCount > 0 && !_hasInitialMission)
        {
            SendCommand(new SetTargetCommand(1, _commandSequence++, 0));
        }

        UpdateFlightAudio(_currSnapshot ?? LatestSnapshot, 0.0);
        // Бесшовный старт смены: первая же сцена — мир в доке станции с 3D-хабом поверх полёта.
        TryOpenSeamlessStartHub();
        Log.Info("SystemFlightView", $"Полёт запущен. Модель: {CurrentFlightMode}. Режим сети: {_netMode}.");
        SetupDiagnostics();
        SetupSecretCodes();
    }

    /// <summary>
    /// Сетевая ветка запуска полёта: хост использует уже стартовавший <c>RoomHost</c>
    /// (<see cref="NetSession.Host"/>), клиент — <c>RoomClient</c> без локальной симуляции.
    /// Модель системы строится из сида комнаты (первая система со станцией), как в одиночном старте.
    /// </summary>
    private void StartNetworkSession()
    {
        NetSession net = _netSession!;
        ulong worldSeed = net.WorldSeed;
        if (worldSeed == 0UL)
        {
            worldSeed = GameContext.GetOrCreate().WorldSeed;
        }

        GameContext.StartNew(worldSeed);
        _worldSeed = worldSeed;
ConfigureDiary(worldSeed);
        SetupRanksUi();
        _commandSequence = 0;
        _accumulator = 0.0;
        _prevSnapshot = null;
        _currSnapshot = null;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _thrustLevel = 0.0;
        _strafeLevel = 0.0;
        _liftLevel = 0.0;
        _stationDockAssistRequested = false;
        _band = FlightRenderBand.Orbit;
        _bandPlanet = -1;
        _dustBand = FlightRenderBand.Orbit;
        _flightInputSuppressed = false;
        _hasInitialMission = false;
        _message = string.Empty;
        _messageTimer = 0.0;
        _hasLandingAltitudeSample = false;
        _verticalSpeedKmPerSec = 0.0;
        _dockCameraBlend = 0.0f;
        _lastAudioNoticeId = 0;
        _hasFlightAudioSample = false;
        _scannerContactMask = 0u;
        _scannerModel = null;
        _audioState = AudioState.None;
        _netClock = 0.0;
        // Часы сети обнулились: защитная пауза путеводителя тоже начинается с нуля,
        // иначе метка закрытия из прошлой сессии сделала бы H/F1 «мёртвой».
        _guideModal.Reset();
        _netDisconnected = false;
        _netSynced = false;
        ResetNetworkPresentationState();

        int stationSystem = GameContext.FindFirstStationSystemIndex(worldSeed);
        _galaxyIndex = 0;
        _systemIndex = stationSystem;
        SimulationSnapshot? initial = _netMode == NetSessionMode.Client ? net.Client?.LatestSnapshot : net.Host?.LatestSnapshot;
        if (initial is not null && initial.SystemIndex == stationSystem && initial.GalaxyIndex == _galaxyIndex)
        {
            _currSnapshot = initial;
            _prevSnapshot = initial;
            _netSynced = true;
        }

        if (_netMode == NetSessionMode.Client && initial is not null && !_netSynced)
        {
            // Тик-0 мог быть снят до SetCurrentSystem на хосте — ждём первый снимок нужной системы.
            _currSnapshot = null;
        }

        _model = StarSystemModel.Create(GameContext.GetOrCreate().GetGalaxy(_galaxyIndex), _systemIndex);
        _netTimeline = new NetworkSnapshotTimeline();
        if (_netMode == NetSessionMode.Client && _currSnapshot is not null)
        {
            _netTimeline.Add(_currSnapshot, 0.0);
        }

        if (net is not null)
        {
            net.SnapshotReceived += OnNetSnapshot;
            net.Disconnected += OnNetDisconnected;
        }
    }

    private void SetupCrewOverlay()
    {
        _crewOverlay = new CrewOverlay { Name = "CrewOverlay" };
        _crewOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudFrame.AddChild(_crewOverlay);
        _crewOverlay.DisconnectConfirmed += OnNetDisconnectConfirmed;
        SetupFlightChatContext();
    }

    private void SetupEmoteWheel()
    {
        var wheel = new EmoteWheelPanel
        {
            Name = "EmoteWheel",
            BannerPlacement = EmoteBannerPlacement.FlightLeft,
        };
        _hudLayer.AddChild(wheel);
        wheel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        wheel.EmoteChosen += OnFlightEmoteChosen;
        _emoteWheel = wheel;
    }

    private bool EmoteWheelOpen => _emoteWheel is { IsOpen: true };

    private bool PingWheelOpen => _pingWheel is { IsOpen: true };

    private bool WheelOpen => EmoteWheelOpen || PingWheelOpen;

    private float WheelGuardTimer => MathF.Max(_emoteGuardTimer, _pingGuardTimer);

    private void UpdateEmoteWheel(double delta)
    {
        if (_emoteGuardTimer > 0f)
        {
            _emoteGuardTimer = MathF.Max(0f, _emoteGuardTimer - (float)delta);
        }

        if (_emoteWheel is not { } wheel)
        {
            return;
        }

        bool open = wheel.IsOpen;
        if (_emoteWheelWasOpen && !open)
        {
            _emoteGuardTimer = 0.18f;
        }

        if (open)
        {
            if (!Controls.IsPressed(InputAction.EmoteWheel))
            {
                wheel.Confirm();
            }
        }
        else if (_emoteGuardTimer <= 0f && !_pauseOpen && !_summaryOpen && !_dockedHubOpen
            && !_leaving && !_warp.IsTransitioning && !_netDisconnected && !AnyModalOpen()
            && Controls.AppFocused && Controls.Current == InputContext.Flight
            && Controls.PressedOnce(InputAction.EmoteWheel))
        {
            ReleaseFlightControls();
            wheel.Open();
            _hudLayer.MoveChild(wheel, _hudLayer.GetChildCount() - 1);
            AudioDirector.PlayUi(UiCue.PanelOpen, -6f);
        }

        _emoteWheelWasOpen = wheel.IsOpen;
    }

    private void OnFlightEmoteChosen(EmoteDefinition emote)
    {
        if (_netMode != NetSessionMode.Off && _netSession is { IsActive: true } session)
        {
            session.SendChat(EmoteCatalog.NetChatLine(emote));
        }
    }

    private void DismissEmoteWheel()
    {
        if (_emoteWheel is { IsOpen: true } wheel)
        {
            wheel.Dismiss();
        }

        _emoteWheelWasOpen = false;
        _emoteGuardTimer = 0f;
    }

    private void SetupPingUi()
    {
        _pingOverlay = new PingMarkersOverlay { Name = "PingMarkers" };
        _pingOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudFrame.AddChild(_pingOverlay);

        var wheel = new PingWheelPanel { Name = "PingWheel" };
        _hudLayer.AddChild(wheel);
        wheel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        wheel.PingChosen += OnFlightPingChosen;
        _pingWheel = wheel;
    }

    private void UpdatePingWheel(double delta)
    {
        if (_pingGuardTimer > 0f)
        {
            _pingGuardTimer = MathF.Max(0f, _pingGuardTimer - (float)delta);
        }

        if (_pingWheel is not { } wheel)
        {
            return;
        }

        bool open = wheel.IsOpen;
        if (_pingWheelWasOpen && !open)
        {
            _pingGuardTimer = 0.18f;
        }

        if (!open && _pingGuardTimer <= 0f && !_pauseOpen && !_summaryOpen && !_dockedHubOpen
            && !_leaving && !_warp.IsTransitioning && !_netDisconnected && !AnyModalOpen()
            && Controls.AppFocused && Controls.Current == InputContext.Flight
            && Controls.PressedOnce(InputAction.FlightPing))
        {
            if (_netMode == NetSessionMode.Off || _netSession is not { IsActive: true })
            {
                ShowMessage("ПИНГ-МАЯКИ ДОСТУПНЫ В СЕТЕВОЙ ИГРЕ");
            }
            else
            {
                ReleaseFlightControls();
                wheel.Open();
                _hudLayer.MoveChild(wheel, _hudLayer.GetChildCount() - 1);
                AudioDirector.PlayUi(UiCue.PanelOpen, -6f);
            }
        }

        _pingWheelWasOpen = wheel.IsOpen;
    }

    private void OnFlightPingChosen(PingMarkerKind kind)
    {
        if (_netMode == NetSessionMode.Off || _netSession is not { IsActive: true } session)
        {
            ShowMessage("ПИНГ-МАЯКИ ДОСТУПНЫ В СЕТЕВОЙ ИГРЕ");
            return;
        }

        SimulationSnapshot? snapshot = LatestSnapshot ?? _currSnapshot;
        if (snapshot is null)
        {
            return;
        }

        long id = ++_pingMarkerSequence;
        bool sent = session.SendPingMarker(kind, snapshot.Position, snapshot.TargetBodyIndex, snapshot.SimTime, id);
        if (!sent)
        {
            ShowMessage("ПИНГ НЕ ОТПРАВЛЕН: ПОДОЖДИТЕ ПОЛСЕКУНДЫ");
        }
        else
        {
            RecordAchievementPing(snapshot.SimTime);
        }
    }

    private void DismissPingWheel()
    {
        if (_pingWheel is { IsOpen: true } wheel)
        {
            wheel.Dismiss();
        }

        _pingWheelWasOpen = false;
        _pingGuardTimer = 0f;
    }

    private void UpdatePingMarkers(SimulationSnapshot present)
    {
        if (_pingOverlay is null)
        {
            return;
        }

        bool visible = !_leaving && !_photoOpen && !_interiorOpen
            && present.Landing.Phase == LandingPhase.None
            && HudOverlayPolicy.FlightMarkersVisible(_overlayStack);
        _pingOverlay.Visible = visible;
        if (!visible)
        {
            return;
        }

        _pingOverlay.Present(present, _model, _camera, _currentBand, UiDesignFrame.ResolveHudFrame(_pingOverlay));
    }

    private void OnNetSnapshot(SimulationSnapshot snapshot)
    {
        if (_netMode != NetSessionMode.Client || _netTimeline is null || _leaving)
        {
            return;
        }

        if (!_netSynced)
        {
            if (snapshot.GalaxyIndex != _galaxyIndex || snapshot.SystemIndex != _systemIndex)
            {
                return;
            }

            _netSynced = true;
        }
        else if (snapshot.GalaxyIndex != _galaxyIndex || snapshot.SystemIndex != _systemIndex)
        {
            // Хост перевёл мир в другую систему (креативный переход/смена на месте): клиент
            // пересобирает визуал в той же сцене, без загрузочного экрана и смены сцены.
            if (RebuildSystemInPlace(snapshot.GalaxyIndex, snapshot.SystemIndex, out string error))
            {
                _netTimeline = new NetworkSnapshotTimeline();
                _prevSnapshot = snapshot;
                _currSnapshot = snapshot;
                _lastPresentSnapshot = snapshot;
                _netTimeline.Add(snapshot, _netClock);
                UpdateVisitedPlaces(snapshot, snapshot);
            }
            else
            {
                Log.Warning("SystemFlightView", $"Клиент не смог перестроить систему {snapshot.GalaxyIndex}:{snapshot.SystemIndex}: {error}");
            }

            return;
        }

        _netTimeline.Add(snapshot, _netClock);
        _currSnapshot = snapshot;
    }

    private void OnNetDisconnected(string message)
    {
        if (_netMode == NetSessionMode.Off || _leaving)
        {
            return;
        }

        _netDisconnected = true;
        ResetSurfaceForEnding();
        DismissPingWheel();
        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        // Пауза/фоторежим уступают модальному окну потери связи: иначе их пункты остались бы кликабельными.
        ClosePauseMenu(playSound: false);
        ClosePhotoMode(playSound: false);
        CloseShipInterior(playSound: false, fadeToFlight: false);
        CloseDockedHubPause(playSound: false);
        if (_dockedHubOpen)
        {
            // Хаб станции прятал HUD — возвращаем полёт, чтобы существующее окно «СВЯЗЬ ПОТЕРЯНА» было видно.
            CloseDockedHubCore(fadeToFlight: false);
        }

        _crewOverlay?.ShowDisconnected(message);
        Log.Warning("SystemFlightView", $"Сетевая сессия прервана: {message}");
    }

    private void OnNetDisconnectConfirmed()
    {
        if (_leaving)
        {
            return;
        }

        LeaveToMenu();
    }

    /// <summary>
    /// Создаёт M0-элементы «Смены» поверх полёта: HUD смены (строка/трекер/лента), доску контрактов
    /// и «Полётный лист». Узлы создаются кодом, чтобы не менять сцену и не плодить внешние ресурсы.
    /// </summary>
    private void SetupM0Ui()
    {
        // Полётный HUD живёт в одном контейнере кадра 640×480: базовые узлы сцены (ShipHud и
        // подписи статуса/цели/помощи) переезжают внутрь, а сам кадр растягивается на всё окно
        // или центрируется по выбранному режиму экрана (UiDesignFrame.ApplyHud). Так рама
        // кокпита, safe zones и подписи используют один и тот же фактический кадр.
        _hudLayer = GetNode<CanvasLayer>("Hud");
        _hudFrame = new Control
        {
            Name = "HudFrame",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _hudFrame.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _hudFrame.Size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        _hudLayer.AddChild(_hudFrame);
        _hudLayer.MoveChild(_hudFrame, 0);
        _hud.Reparent(_hudFrame, keepGlobalTransform: false);
        _status.Reparent(_hudFrame, keepGlobalTransform: false);
        _targetInfo.Reparent(_hudFrame, keepGlobalTransform: false);
        _help.Reparent(_hudFrame, keepGlobalTransform: false);

        // Сдвигаем штатные подписи ниже верхней строки смены (y 0..26), чтобы не пересекались с ней.
        // Читаемость на 640×480: чуть крупнее шрифт, ярче цвет и тёмная обводка — HUD не тонет
        // в звёздной пыли. Постоянных строк помощи нет: полный список клавиш — в путеводителе (H/F1),
        // а краткие подсказки появляются на 4–6 с и сами исчезают (HudHintLifetime).
        // Раскладка 640×480 из HudLayoutZones: статус, цель и главный контекстный промпт
        // занимают свои непересекающиеся зоны (раньше цель шириной 436 px залезала на тост,
        // а подсказка — на чат/субтитры).
        _status.AddThemeFontSizeOverride("font_size", 11);
        _status.AddThemeColorOverride("font_color", new Color(0.58f, 1.0f, 0.30f));
        _status.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.92f));
        _status.AddThemeConstantOverride("outline_size", 2);
        ApplyStatusZone(landing: false);
        var targetZone = DarkSpace.Core.UI.HudLayoutZones.RightTarget;
        _targetInfo.OffsetLeft = targetZone.X - 640f;
        _targetInfo.OffsetTop = targetZone.Y;
        _targetInfo.OffsetRight = targetZone.Right - 640f;
        _targetInfo.OffsetBottom = targetZone.Bottom;
        _targetInfo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _targetInfo.ClipText = true;
        _targetInfo.AddThemeFontSizeOverride("font_size", 10);
        _targetInfo.AddThemeColorOverride("font_color", new Color(0.96f, 0.98f, 1f));
        _targetInfo.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.92f));
        _targetInfo.AddThemeConstantOverride("outline_size", 2);
        // Единственный главный контекстный промпт над приборной панелью: зона BottomCenterPrompt
        // (x=96..544, y=300..334). При активном ведении/навигации подсказка уступает зону им.
        var helpZone = DarkSpace.Core.UI.HudLayoutZones.BottomCenterPrompt;
        _help.OffsetLeft = helpZone.X;
        _help.OffsetRight = helpZone.Right - 640f;
        _help.OffsetTop = helpZone.Y - 480f;
        _help.OffsetBottom = helpZone.Bottom - 480f;
        _help.HorizontalAlignment = HorizontalAlignment.Center;
        _help.VerticalAlignment = VerticalAlignment.Center;
        _help.AddThemeFontSizeOverride("font_size", 9);
        _help.AddThemeColorOverride("font_color", new Color(0.78f, 0.86f, 0.94f));
        _help.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.95f));
        _help.AddThemeConstantOverride("outline_size", 2);

        SetupEmoteWheel();

        // Эффекты «Каскадёра» — первым ребёнком слоя HUD: поверх 3D, но под прицелом и панелями.
        _warpEffects = new FlightWarpEffects { Name = "WarpEffects" };
        _hudLayer.AddChild(_warpEffects);
        _hudLayer.MoveChild(_warpEffects, 0);

        // Гиперпрыжок — тоже эффект того же слоя HUD; при старте поднимается наверх и
        // перехватывает мышь, чтобы клики не уходили в панели под ним.
        SetupHyperjumpUi();

        _systemsHud = new FlightSystemsOverlay { Name = "SystemsHud" };
        _systemsHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudFrame.AddChild(_systemsHud);

        _runHud = new RunHudOverlay { Name = "RunHud" };
        _runHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudFrame.AddChild(_runHud);

        SetupPingUi();

        _missionPanel = new MissionPanel { Name = "Mission", Visible = false };
        _missionPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudLayer.AddChild(_missionPanel);

        _summaryPanel = new RunSummaryPanel { Name = "Summary", Visible = false };
        _summaryPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudLayer.AddChild(_summaryPanel);

        _palettePanel = new PalettePanel { Name = "CommandPalette", Visible = false };
        _hudLayer.AddChild(_palettePanel);
        _palettePanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Карта мироздания: поднимается из карты системы (Shift+Tab или плашка «мироздание ›»),
        // рисует себя сама и сама читает ввод.
        var universeMapScene = GD.Load<PackedScene>(UniverseMapPanel.ScenePath);
        if (universeMapScene is not null)
        {
            _universeMap = universeMapScene.Instantiate<UniverseMapPanel>();
            _universeMap.Name = "UniverseMap";
            _hudLayer.AddChild(_universeMap);
            _universeMap.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _universeMap.CloseRequested += OnUniverseMapCloseRequested;
            // Подписка на заказы «ЛЕТЕТЬ СЮДА»/«КРЕАТИВ: К ЦЕЛИ»/«ПОСЕЩЁННЫЕ МЕСТА» сразу после создания панели.
            WireUniverseMapEvents();
        }

        // Пауза — верхний слой HUD: при открытии переставляется последней, чтобы быть выше экипажа/чата.
        _pauseMenu = new PauseMenuPanel { Name = "PauseMenu", Visible = false };
        _hudLayer.AddChild(_pauseMenu);
        _pauseMenu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _pauseMenu.ResumeRequested += () => ClosePauseMenu();
        _pauseMenu.LeaveRequested += OnPauseLeaveRequested;
        _pauseMenu.FinishRunRequested += OnPauseFinishRunRequested;
        SetupAchievementsUi();
        SetupRanksUi();
        SetupPhotoModeUi();
        SetupDiaryUi();
    }

    private void StartLocalHost()
    {
        GameSession session = GameContext.GetOrCreate();
        ulong worldSeed = session.WorldSeed;
        _worldSeed = worldSeed;
ConfigureDiary(worldSeed);
        SetupRanksUi();
        int? pendingOfferIndex = GameContext.ConsumePendingMissionOffer();
        PreRunHubState hubState = GameContext.ConsumeHubStateForFlight();

        _commandSequence = 0;
        _accumulator = 0.0;
        _prevSnapshot = null;
        _currSnapshot = null;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _thrustLevel = 0.0;
        _strafeLevel = 0.0;
        _liftLevel = 0.0;
        _stationDockAssistRequested = false;
        _band = FlightRenderBand.Orbit;
        _bandPlanet = -1;
        _dustBand = FlightRenderBand.Orbit;
        _flightInputSuppressed = false;
        _hasInitialMission = false;
        _message = string.Empty;
        _messageTimer = 0.0;
        _hasLandingAltitudeSample = false;
        _verticalSpeedKmPerSec = 0.0;
        _dockCameraBlend = 0.0f;
        _lastAudioNoticeId = 0;
        _hasFlightAudioSample = false;
        _scannerContactMask = 0u;
        _scannerModel = null;
        _audioState = AudioState.None;
        _hudHints.Clear();
        _hudHintClock = 0.0;
        ResetNetworkPresentationState();

        // Стартовая система — та же, что выбрал хаб «Новой игры» (профиль старта по мировому сиду).
        GalaxyData galaxy = session.GetGalaxy(0);
        int systemIndex = GameContext.FindFirstStationSystemIndex(worldSeed);

        _systemIndex = systemIndex;
        _model = StarSystemModel.Create(galaxy, systemIndex);

        // Контракт из 3D-хаба: ядро принимает initialMissionOfferIndex только для доски системы 0
        // (до звонка SetCurrentSystem). Если станция в системе 0 — контракт активен уже с тика 0;
        // иначе (система 0 без станции) доска станции — это доска системы станции, и контракт
        // принимается AcceptMissionCommand на первом же тике.
        bool initialInConstructor = pendingOfferIndex.HasValue && systemIndex == 0;
        _server = new GameServer(
            worldSeed,
            runIndex: 0,
            initialMissionOfferIndex: initialInConstructor ? pendingOfferIndex : null,
            startingCredits: hubState.Credits,
            initialBuffet: hubState.Buffet,
            initialExpedition: session.InitialExpedition);
        _server.FlightMode = Controls.Settings.FlightProfile.ToFlightMode();
        if (!initialInConstructor)
        {
            _server.SetCurrentSystem(0, systemIndex);
        }

        // Бесшовный старт смены: корабль сразу в доке станции, а 3D-хаб откроется поверх этого же
        // полёта (см. TryOpenSeamlessStartHub). Ни сцены, ни карточки «СМЕНА НАЧАЛАСЬ» здесь нет.
        ApplySeamlessStartDock(systemIndex);

        LoopbackTransport.CreatePair(out LoopbackTransport clientEnd, out LoopbackTransport serverEnd);
        _client = new GameClient(clientEnd);
        _server.AddConnection(1, serverEnd);
        _prevSnapshot = LatestSnapshot;
        _currSnapshot = LatestSnapshot;

        if (initialInConstructor)
        {
            _hasInitialMission = LatestSnapshot?.Mission is not null || (LatestSnapshot?.TargetBodyIndex ?? -1) >= 0;
            if (LatestSnapshot?.Mission is { } mission)
            {
                Log.Info(
                    "SystemFlightView",
                    $"Контракт из хаба активен с тика 0: «{mission.Offer.Title}» (OfferIndex {mission.Offer.OfferIndex}), цель {mission.Offer.TargetPlanetName}.");
            }
        }
        else if (pendingOfferIndex is int offerIndex)
        {
            // Обход ограничения ядра (система станции != 0): AcceptMissionCommand принимается только
            // в доке, а initialMissionOfferIndex конструктора действует лишь на доску системы 0.
            // В одном тике: стыкуемся (спавн и так в зоне захвата станции), принимаем контракт и
// Явно стыкуемся, принимаем контракт и детерминированно отстыковываемся.
            // При бесшовном старте корабль уже в доке и должен в нём остаться: без Dock/Undock.
            bool alreadyDocked = _startPlan is { StartDocked: true } && _currDockedAtStart;
            if (!alreadyDocked)
            {
                SendCommand(new DockStationCommand(1, _commandSequence++));
            }

            SendCommand(new AcceptMissionCommand(1, _commandSequence++, offerIndex));
            if (!alreadyDocked)
            {
                SendCommand(new UndockStationCommand(1, _commandSequence++));
            }
            _hasInitialMission = true;
            Log.Info(
                "SystemFlightView",
                $"Контракт из хаба передаётся в системе {systemIndex} (не 0) через DockStation + AcceptMission + UndockStation (OfferIndex {offerIndex}).");
        }
    }

    private void BuildScene()
    {
        BuildSpaceEnvironment();
        BuildSystemVisuals();
    }

    /// <summary>
    /// Создаёт общее для всего мира окружение полёта (процедурное небо и WorldEnvironment).
    /// Переживает смену звёздной системы на месте: небо зависит от сида мира, а не от системы.
    /// </summary>
    private void BuildSpaceEnvironment()
    {
        // Процедурное небо: звёзды и галактическая полоса считаются из сида мира,
        // поэтому фон детерминирован и не требует текстур/скайбоксов.
        // В вакууме полярного сияния не бывает: полёт всегда использует space_sky (aurora_sky
        // остаётся для атмосферных сцен/меню), иначе у M-карликов в космосе висели «шторы».
        var skyMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/space_sky.gdshader"),
        };
        _skyMaterial = skyMaterial;
        float skySeed = (float)(GameContext.GetOrCreate().WorldSeed % (ulong)SkySeedModulus);
        skyMaterial.SetShaderParameter(UniformSkySeed, skySeed);
        // Щадящий режим и плотность звёзд — из плана качества полёта: при 800 звёздах и High School
        // это прежние 0.055, на LowSpec шейдер остаётся в low_spec, как раньше.
        skyMaterial.SetShaderParameter(UniformLowSpec, FlightQuality.LowSpecShaders ? 1.0f : 0.0f);
        skyMaterial.SetShaderParameter(UniformStarDensity, (float)Math.Clamp(FlightQuality.StarDensity, 0.0, MaxStarDensityUniform));
        // Оболочки глубины (плотность/размер/цвет/параллакс) — из детерминированного плана ядра.
        SetupStarfield(skyMaterial);

        var sky = new Sky
        {
            SkyMaterial = skyMaterial,
            RadianceSize = Sky.RadianceSizeEnum.Size256,
            ProcessMode = Sky.ProcessModeEnum.Realtime,
        };

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            BackgroundColor = new Color(0.004f, 0.005f, 0.014f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            // Ambient-пол читаемости (SpaceAmbientFloor): deep-space ambient сам по себе слишком
            // тёмен — корабль и станция превращаются в чёрный силуэт на фоне светящейся планеты.
            // Реальную подсветку каждый кадр ставит ApplySpaceLighting из плана освещения.
            AmbientLightColor = new Color(0.27f, 0.30f, 0.42f),
            AmbientLightEnergy = 1.0f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
        _flightEnvironment = new WorldEnvironment { Name = "Environment", Environment = environment };
        AddChild(_flightEnvironment);
        StoreFlightSpaceEnvironment(environment);
    }

    /// <summary>
    /// Строит зависящие от текущей системы визуальные узлы: звезду с короной и светом,
    /// планеты с атмосферами, грозовые слои, станцию и камеру. Вызывается из <see cref="BuildScene"/>
    /// и из <see cref="RebuildSystemInPlace"/> после замены <see cref="_model"/>.
    /// </summary>
    private void BuildSystemVisuals()
    {
        (Color starColor, float energy) = PlanetVisuals.Star(_model.System.Star);

        // Звезда: лимб-затемнение и грануляция вместо плоского залитого круга.
        var starMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/star_surface.gdshader"),
        };
        starMaterial.SetShaderParameter("star_color", starColor);
        starMaterial.SetShaderParameter("hot_color", starColor.Lightened(0.22f));
        starMaterial.SetShaderParameter("energy", 0.95f);
        starMaterial.SetShaderParameter("granulation", 0.6f);
        starMaterial.SetShaderParameter("seed", (float)(GameContext.GetOrCreate().WorldSeed % 997UL));

        // Единичная сфера: радиус задаётся масштабом узла в единицах полосы (AU в O, км в P).
        _starNode = new MeshInstance3D
        {
            Name = "Star",
            Mesh = new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 64, Rings = 32 },
            MaterialOverride = starMaterial,
            Scale = Vector3.One * (float)_model.StarRadius,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_starNode);

        // Корона: аддитивный билборд с процедурными лучами (6 радиусов звезды; масштаб наследуется от узла).
        var coronaMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/star_corona.gdshader"),
        };
        coronaMaterial.SetShaderParameter("corona_color", starColor);
        coronaMaterial.SetShaderParameter("core_ratio", 1.0f / 6.0f);
        coronaMaterial.SetShaderParameter("seed", (float)(GameContext.GetOrCreate().WorldSeed % 997UL));
        var corona = new MeshInstance3D
        {
            Name = "StarCorona",
            Mesh = new QuadMesh { Size = new Vector2(6.0f, 6.0f) },
            MaterialOverride = coronaMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _starNode.AddChild(corona);
        _starCorona = corona;

        if (_model.System.Star != SpectralClass.BlackHole)
        {
            // Свет — ребёнок звезды: при floating origin звезда смещается на -ship,
            // и источник света должен следовать за ней, а не висеть у корабля.
            var orbitLight = new OmniLight3D
            {
                Name = "StarLight",
                LightColor = starColor,
                LightEnergy = energy,
                OmniRange = OrbitSunLightRangeAu,
                OmniAttenuation = 0.4f,
            };
            _starNode.AddChild(orbitLight);
            _starOrbitLight = orbitLight;
        }

        // В планетарной полосе звезда за пределами far-плоскости: её заменяет направленный свет.
        _sunLight = new DirectionalLight3D
        {
            Name = "SunLight",
            LightColor = starColor,
            LightEnergy = energy,
            Visible = false,
            ShadowEnabled = false,
        };
        AddChild(_sunLight);

        for (int i = 0; i < _model.BodyCount; i++)
        {
            SystemBody body = _model.Body(i);
            PlanetType planetType = body.Planet.Type;
            PlanetVisuals.Palette palette = PlanetVisuals.For(planetType);
            float planetSeed = (float)(body.Planet.Seed % 100000UL);

            // Процедурная сфера: свой шейдер на тип планеты (газовые гиганты, океанические,
            // джунгли, вулканические, каменистые/пустынные); остальные — базовый planet_surface.
            ShaderMaterial material = CreatePlanetMaterial(planetType, palette, planetSeed, starColor);
            _planetMaterials.Add(material);
            _planetTypes.Add(planetType);

            // Сегменты сферы — из детализации объектов плана качества (High School = прежние 48×24).
            var mesh = new MeshInstance3D
            {
                Name = $"Planet_{i}",
                Mesh = new SphereMesh
                {
                    Radius = 1.0f,
                    Height = 2.0f,
                    RadialSegments = FlightQuality.PlanetSegments,
                    Rings = FlightQuality.PlanetRings,
                },
                MaterialOverride = material,
                Scale = Vector3.One * (float)body.Radius,
                // Планета не участвует в карте теней: её сфера закрыла бы весь диапазон теней станции.
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(mesh);
            _planetNodes.Add(mesh);

            // Атмосфера: только у планет, которым она физически уместна (единичная сфера, масштаб 1.05).
            if (palette.HasWater || palette.Clouds > 0.15f)
            {
                var atmosphereMaterial = new ShaderMaterial
                {
                    Shader = GD.Load<Shader>("res://assets/shaders/planet_atmosphere.gdshader"),
                };
                // Состав атмосферы (сид планеты): закат/терминатор, дымка и сила ореола вместо только палитры.
                AtmosphereShaderLook atmosphereLook = AtmosphereVisuals.ForPlanet(
                    body.Planet.Seed,
                    body.Planet.Seed,
                    planetType,
                    AtmosphereBiome.Auto,
                    FlightQuality.LowSpecShaders ? AtmosphereVisualTier.Low : AtmosphereVisualTier.High);
                AtmosphereShaderBinding.ApplyAtmosphereShell(atmosphereMaterial, atmosphereLook, 0.75f);
                atmosphereMaterial.SetShaderParameter("rim_power", 2.6f);
                _atmosphereLooks[i] = atmosphereLook;

                var atmosphereNode = new MeshInstance3D
                {
                    Name = "Atmosphere",
                    Mesh = new SphereMesh
                    {
                        Radius = 1.0f,
                        Height = 2.0f,
                        RadialSegments = FlightQuality.AtmosphereSegments,
                        Rings = FlightQuality.AtmosphereRings,
                    },
                    MaterialOverride = atmosphereMaterial,
                    Scale = Vector3.One * 1.05f,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                mesh.AddChild(atmosphereNode);
                _atmosphereMaterials.Add((i, atmosphereNode, atmosphereMaterial));
            }
        }

        BuildOrbitalStormLayers();
        BuildStation();
        _camera = new Camera3D
        {
            Name = "Camera",
            Current = true,
            Fov = BaseFov,
            Near = (float)FlightScaleBands.OrbitNearMinAu,
            Far = (float)FlightScaleBands.OrbitFarAu,
        };
        AddChild(_camera);
    }

    private static ShaderMaterial CreatePlanetMaterial(
        PlanetType type,
        PlanetVisuals.Palette palette,
        float planetSeed,
        Color starColor)
    {
        string shaderPath = type switch
        {
            PlanetType.GasGiant => "res://assets/shaders/gas_giant_storm.gdshader",
            PlanetType.Oceanic => "res://assets/shaders/earthlike_ocean.gdshader",
            PlanetType.Jungle => "res://assets/shaders/earthlike_planet.gdshader",
            PlanetType.Volcanic => "res://assets/shaders/boiling_planet.gdshader",
            PlanetType.Ice => "res://assets/shaders/ice_planet.gdshader",
            PlanetType.Rocky or PlanetType.Desert => "res://assets/shaders/barren_planet.gdshader",
            _ => "res://assets/shaders/planet_surface.gdshader",
        };

        var material = new ShaderMaterial { Shader = GD.Load<Shader>(shaderPath) };
        Color lightColor = starColor.Lightened(0.2f);
        material.SetShaderParameter("seed", planetSeed);
        material.SetShaderParameter("sun_direction", new Vector3(0f, 0f, 1f));

        switch (type)
        {
            case PlanetType.GasGiant:
                material.SetShaderParameter("speed", 0.7f);
                material.SetShaderParameter("color_low", palette.Deep);
                material.SetShaderParameter("color_mid", palette.Land);
                material.SetShaderParameter("color_high", palette.High);
                material.SetShaderParameter("color_storm", palette.Atmosphere.Darkened(0.25f));
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Oceanic:
                material.SetShaderParameter("speed", 1.0f);
                material.SetShaderParameter("quality", PlatformProfile.LowSpec ? 0 : 2);
                material.SetShaderParameter("ocean_deep", palette.Deep);
                material.SetShaderParameter("ocean_shallow", palette.Deep.Lerp(palette.Atmosphere, 0.45f));
                material.SetShaderParameter("land_low", palette.Land);
                material.SetShaderParameter("land_high", palette.High);
                material.SetShaderParameter("desert_color", new Color(0.72f, 0.58f, 0.36f));
                material.SetShaderParameter("ice_color", new Color(0.9f, 0.94f, 0.99f));
                material.SetShaderParameter("cloud_color", new Color(0.9f, 0.9f, 0.9f));
                material.SetShaderParameter("cloud_coverage", Mathf.Clamp(palette.Clouds + 0.15f, 0.25f, 0.7f));
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Jungle:
                material.SetShaderParameter("speed", 1.0f);
                material.SetShaderParameter("ocean_color", palette.Deep);
                material.SetShaderParameter("shallow_color", palette.Deep.Lerp(palette.Atmosphere, 0.4f));
                material.SetShaderParameter("land_color_1", palette.Land);
                material.SetShaderParameter("land_color_2", palette.High.Lerp(palette.Land, 0.5f));
                material.SetShaderParameter("cloud_amount", Mathf.Clamp((palette.Clouds * 1.2f) + 0.4f, 0.3f, 0.95f));
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Volcanic:
                material.SetShaderParameter("speed", 1.0f);
                material.SetShaderParameter("heat", 1.0f);
                material.SetShaderParameter("light_color", lightColor);
                break;

            case PlanetType.Ice:
                material.SetShaderParameter("speed", 0.03f);
                material.SetShaderParameter("snow_color", palette.High);
                material.SetShaderParameter("ice_color", palette.Land);
                material.SetShaderParameter("sea_color", palette.Deep);
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("cloud_amount", palette.Clouds);
                break;

            case PlanetType.Rocky:
            case PlanetType.Desert:
                material.SetShaderParameter("color_light", palette.High.Lerp(palette.Land, 0.35f));
                material.SetShaderParameter("color_dark", palette.Deep);
                material.SetShaderParameter("light_color", lightColor);
                break;

            default:
                material.SetShaderParameter("base_color", palette.Land);
                material.SetShaderParameter("accent_color", palette.Deep);
                material.SetShaderParameter("high_color", palette.High);
                material.SetShaderParameter("atmosphere_color", palette.Atmosphere);
                material.SetShaderParameter("emission_color", palette.EmissiveColor);
                material.SetShaderParameter("emission_strength", palette.Emissive);
                material.SetShaderParameter("bands", palette.GasBands ? 1.0f : 0.0f);
                material.SetShaderParameter("sea_level", palette.SeaLevel);
                material.SetShaderParameter("has_water", palette.HasWater ? 1.0f : 0.0f);
                material.SetShaderParameter("clouds_amount", palette.Clouds);
                break;
        }

        return material;
    }

    private void BuildStation()
    {
        if (!_model.HasStation)
        {
            _stationNode = new MeshInstance3D { Visible = false };
            AddChild(_stationNode);
            return;
        }

        // Геометрия станции строится в километрах: в полосе P 1 единица = 1 км (радиус 2 км).
        float r = StationBuildRadiusKm;
        // Пресеты Serious-стиля (FlightMaterialCatalog): корпус — Base+Specular, панели/док —
        // Detail, кольцо — MultiLayer+Reflection, маяки — Add. LowSpec из плана качества полёта
        // выключает блик/отражение и мельчит текстуры; цвет и геометрия остаются прежними.
        bool lowSpec = FlightQuality.LowSpecShaders;
        // Тинты совпадают с FlightMaterialTheme.DefaultTint (иначе смена пресета качества
        // перекрашивала бы станцию) и подобраны так, чтобы корпус/кольцо читались с ночной
        // стороны: прежние 0.52/0.42 в deep-space ambient давали почти чёрный силуэт.
        Color hullTint = new(0.62f, 0.68f, 0.78f);
        Color panelTint = new(0.36f, 0.40f, 0.46f);
        Color ringTint = new(0.50f, 0.54f, 0.62f);
        Color beaconTint = new(1.0f, 0.55f, 0.2f);
        Material hull = FlightMaterialTheme.Create(FlightSurfaceKind.ShipHull, hullTint, lowSpec, _worldSeed);
        Material panel = FlightMaterialTheme.Create(FlightSurfaceKind.StationPanel, panelTint, lowSpec, _worldSeed);
        Material ringMaterial = FlightMaterialTheme.Create(FlightSurfaceKind.Ring, ringTint, lowSpec, _worldSeed);
        Material light = FlightMaterialTheme.Create(FlightSurfaceKind.Glow, beaconTint, lowSpec, _worldSeed);

        // Корпус — «Кориолис»: сплющенный октаэдр из двух пирамид плюс вращающийся тор.
        _stationNode = new Node3D { Name = "Station" };

        var core = new MeshInstance3D
        {
            Name = "Hull",
            Mesh = new PrismMesh { Size = new Vector3(r * 1.6f, r * 1.1f, r * 1.6f) },
            MaterialOverride = hull,
        };
        core.RotateX(Mathf.Pi * 0.5f);
        _stationNode.AddChild(core);

        var lower = new MeshInstance3D
        {
            Name = "HullLower",
            Mesh = new PrismMesh { Size = new Vector3(r * 1.6f, r * 1.1f, r * 1.6f) },
            MaterialOverride = hull,
        };
        lower.RotateX(-Mathf.Pi * 0.5f);
        _stationNode.AddChild(lower);

        // Вращающийся тор — главный визуальный признак станции. Кольца/сегменты — из детализации
        // объектов плана качества полёта (High School = прежние 48×12).
        var ring = new MeshInstance3D
        {
            Name = "Ring",
            Mesh = new TorusMesh
            {
                InnerRadius = r * 0.92f,
                OuterRadius = r * 1.12f,
                Rings = FlightQuality.StationRingRings,
                RingSegments = FlightQuality.StationRingSegments,
            },
            MaterialOverride = ringMaterial,
        };
        ring.RotateX(Mathf.Pi * 0.5f);
        _stationNode.AddChild(ring);
        _stationRing = ring;
        _stationRingBaseBasis = ring.Basis;

        // Доковый коридор и огни.
        var dock = new MeshInstance3D
        {
            Name = "Dock",
            Mesh = new BoxMesh { Size = new Vector3(r * 0.5f, r * 0.9f, r * 0.5f) },
            MaterialOverride = panel,
        };
        dock.Position = new Vector3(0f, 0f, r * 1.15f);
        _stationNode.AddChild(dock);

        for (int i = 0; i < 4; i++)
        {
            float angle = Mathf.Tau * i / 4f;
            var beacon = new MeshInstance3D
            {
                Name = $"Beacon{i}",
                Mesh = new SphereMesh { Radius = r * 0.06f, Height = r * 0.12f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = light,
                // Число видимых маяков — из плотности частиц (0/2/4). Строим всегда 4, чтобы
                // переключение пресета не пересобирало станцию.
                Visible = i < FlightQuality.StationBeacons,
            };
            beacon.Position = new Vector3(Mathf.Cos(angle) * r * 1.15f, 0f, Mathf.Sin(angle) * r * 1.15f);
            _stationNode.AddChild(beacon);
            _stationBeacons.Add(beacon);
        }

        BuildFlightDockedShip();
        // Пресеты запоминаются: при смене плана качества материал переприменяется без пересборки
        // геометрии (LowSpec вкл/выкл блик и отражение). Симуляция и снимки не затрагиваются.
        TrackThemedMesh(core, FlightSurfaceKind.ShipHull, hullTint);
        TrackThemedMesh(lower, FlightSurfaceKind.ShipHull, hullTint);
        TrackThemedMesh(ring, FlightSurfaceKind.Ring, ringTint);
        TrackThemedMesh(dock, FlightSurfaceKind.StationPanel, panelTint);
        for (int i = 0; i < _stationBeacons.Count; i++)
        {
            TrackThemedMesh(_stationBeacons[i], FlightSurfaceKind.Glow, beaconTint);
        }

        AddChild(_stationNode);
    }

    // Пыль: число частиц — из плана качества полёта (DustDensity × LowSpec-минимум):
    // High School → 420, как раньше; Potato/Easy — меньше, Ultra — больше, LowSpec — не ниже 240.
    private int ActiveDustCount => FlightQuality.DustParticles;

    private void BuildStardust()
    {
        // Круглая искра: единичная сфера, масштаб — угловой радиус от камеры в единицах полосы
        // (AU в O, км в P). Геометрия процедурная, без текстур; вытянутых «штрихов» нет.
        var mote = new SphereMesh { Radius = 0.5f, Height = 1.0f, RadialSegments = 6, Rings = 3 };
        mote.Material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.78f, 0.86f, 0.96f, 0.42f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DisableReceiveShadows = true,
        };

        int dustCount = ActiveDustCount;
        _dust = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mote,
            InstanceCount = dustCount,
        };

        _dustNode = new MultiMeshInstance3D { Name = "Stardust", Multimesh = _dust };
        AddChild(_dustNode);

        _dustPositions = new Vector3[dustCount];
        _dustSizes = new float[dustCount];
        ResetDustField(FlightRenderBand.Orbit);
    }

    /// <summary>Детерминированно пересоздаёт поле пыли в боксе выбранной полосы (O — а.е., P — км).</summary>
    private void ResetDustField(FlightRenderBand band)
    {
        _dustBand = band;
        _dustRandom = new DeterministicRandom(GameContext.GetOrCreate().WorldSeed, 0x5DA57UL);
        float half = band == FlightRenderBand.Orbit ? DustOrbitBoxHalfAu : DustPlanetBoxHalfKm;
        // Floating origin: корабль в начале координат, поэтому пыль строится вокруг нуля.
        for (int i = 0; i < _dustPositions.Length; i++)
        {
            _dustPositions[i] = RandomInBox(_dustRandom, half);
            _dustSizes[i] = _dustRandom.NextFloat(DustSizeMin, DustSizeMax);
            _dust.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * _dustSizes[i]), _dustPositions[i]));
        }
    }

    private static Vector3 RandomInBox(DeterministicRandom rng, float half) => new(
        rng.NextFloat(-half, half),
        rng.NextFloat(-half, half),
        rng.NextFloat(-half, half));

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _netClock += delta;
        _qualityFrame++;
        // Фактический кадр полётного HUD: в «Растянуть»/Expand доходит до краёв окна, в
        // «Вписать»/«Пикселях» остаётся центрированным 640×480. Применяется до раскладки HUD.
        if (_hudFrame is not null)
        {
            UiDesignFrame.ApplyHud(_hudFrame);
        }
        // Визуальные часы материалов (рябь лавы, «дыхание» маяков): только презентация,
        // в снимки/детерминизм не попадает. Один тик на кадр для всех вложенных видов.
        FlightMaterialTheme.Advance(delta);
        SyncFlightQuality(delta);
        TrackAchievements(LatestSnapshot ?? _currSnapshot);
        Ranks.Tick(delta);
        DiagnosticsRuntime.TrackSnapshot(LatestSnapshot ?? _currSnapshot);
        SyncHudOverlayPolicy();
        UpdateTts(delta);
        SyncGuidanceVisibility();
        SyncOnboardingFrame(delta);

        // F10 на поверхности/в интерьере: фотосессия поверх текущей непрерывной сцены.
        TryOpenOutsidePhoto();
        if (_outsidePhotoOpen && _netMode == NetSessionMode.Off)
        {
            // Одиночная игра: кадр мира заморожен (как в полётном фоторежиме), камера/HUD живут
            // в слое фотосессии; в сети симуляция обязана продолжаться.
            HideFlightChaseShip();
            return;
        }

        // Открыт оверлей станции в доке: ввод и Esc принадлежат хабу, полётные команды не шлём.
        if (_dockedHubOpen)
        {
            _exitHold.Reset();
            DismissEmoteWheel();
            DismissPingWheel();
            HideFlightChaseShip();
            ProcessDockedHub(delta);
            return;
        }

        // Открыта прогулка внутри корабля: ввод и Esc принадлежат интерьеру, полётные команды не шлём.
        if (_interiorOpen)
        {
            _exitHold.Reset();
            DismissEmoteWheel();
            DismissPingWheel();
            HideFlightChaseShip();
            ProcessShipInterior(delta);
            return;
        }

        UpdateDockFade(delta);
        UpdateEmoteWheel(delta);
        UpdatePingWheel(delta);

        // Гиперпрыжок: оверлей живёт поверх HUD, но мир продолжает тикать. Пропуск обрабатывается
        // здесь же до общих команд, чтобы Esc не открывал паузу посреди коридора.
        bool hyperjumpActive = IsHyperjumping;
        if (hyperjumpActive)
        {
            AdvanceHyperjump(delta);
            hyperjumpActive = IsHyperjumping;
        }

        // Вход в прогулку по кораблю (K/L3) с корня полёта: только вне посадки/дока-хаба/паузы/фото/сводки.
        if (!_leaving && !_warp.IsTransitioning && !hyperjumpActive && !_pauseOpen && !_summaryOpen
            && !_dockedHubOpen && !_photoOpen
            && !_netDisconnected && !AnyModalOpen() && !WheelOpen && WheelGuardTimer <= 0f
            && Controls.AppFocused && Controls.Current == InputContext.Flight
            && Controls.PressedOnce(InputAction.ShipInterior))
        {
            SimulationSnapshot? interiorLatest = LatestSnapshot ?? _currSnapshot;
            if (CanOpenShipInterior(interiorLatest))
            {
                OpenShipInterior(interiorLatest!);
                return;
            }
        }

        // Фоторежим (F9): вход с корня полёта; в одиночной игре мир замирает, в сети идёт дальше.
        if (!_photoOpen && !_outsidePhotoOpen && !_leaving && !_warp.IsTransitioning && !hyperjumpActive
            && !_pauseOpen && !_summaryOpen && !_dockedHubOpen
            && !_netDisconnected && !AnyModalOpen() && !WheelOpen && WheelGuardTimer <= 0f
            && Controls.AppFocused && Controls.Current == InputContext.Flight
            && Controls.PressedOnce(InputAction.PhotoMode))
        {
            OpenPhotoMode();
        }

        if (_photoOpen)
        {
            UpdatePhotoMode(delta);
            if (_netMode == NetSessionMode.Off)
            {
                // Одиночная игра: кадр мира заморожен (как пауза), но фото-камера/панель живут.
                return;
            }
        }

        // Дискретные поля M0 (Run/Mission/MissionOffers/Notices) берём из последнего целого снимка.
        SimulationSnapshot? latestDiscrete = LatestSnapshot ?? _currSnapshot;
        if (_pauseOpen && latestDiscrete is { } pausedState && pausedState.Run.Status != RunStatus.Active)
        {
            // Смена закрылась, пока открыта пауза (в сети симуляция продолжается): пауза уступает
            // «Полётному листу», иначе сводка оказалась бы под затемнением и без ввода.
            ClosePauseMenu(playSound: false);
        }

        if (latestDiscrete is not null)
        {
            if (latestDiscrete.Run.Status != RunStatus.Active)
            {
                EnterSummary(latestDiscrete);
            }
            else if (_summaryOpen)
            {
                CloseSummaryForActiveRun(latestDiscrete);
            }
        }

        // Одиночная игра: пауза замораживает мир — пропускаем симуляцию, интерполяцию, эффекты и HUD.
        // Кадр остаётся на экране (панель рисует затемнение поверх), а свою клавиатуру/мышь/пад
        // панель обрабатывает сама в собственном _Process. В сети симуляция обязана продолжаться
        // (иначе у клиентов встанет мир), поэтому ниже идём обычным путём без полётного ввода.
        if (_pauseOpen && _netMode == NetSessionMode.Off)
        {
            return;
        }

        // Розыск идёт по тем же игровым секундам, что и мир (на паузе в одиночной игре часы стоят).
        AdvanceWanted(delta);

        // Выход в главное меню с корня полёта/«Полётного листа»: Esc на клавиатуре — сразу (легаси),
        // на геймпаде (и на клавиатуре при HoldToExitKeyboard) — удержание 0.6 с с полоской.
        // Esc/B/Start в модальных панелях закрывают только панель (обрабатывается в HandleCommands),
        // а на корне полёта открывают паузу (выход — только из её пунктов с подтверждением).
        if (!_leaving && !_warp.IsTransitioning && !hyperjumpActive && !_pauseOpen
            && !_photoOpen && !_outsidePhotoOpen)
        {
            bool rootModalOpen = AnyModalOpen();
            if (_summaryOpen)
            {
                if (UpdateExitHold(delta))
                {
                    LeaveToMenu();
                    return;
                }
            }
            else if (!rootModalOpen && Controls.In(InputContext.Flight) && !WheelOpen && WheelGuardTimer <= 0f)
            {
                _exitHold.Reset();
                SetHoldVisuals(0f, string.Empty);
                if (Controls.PressedOnce(InputAction.UiPause))
                {
                    OpenPauseMenu();
                    return;
                }
            }
            else
            {
                _exitHold.Reset();
                SetHoldVisuals(0f, string.Empty);
            }
        }

        if (_leaving)
        {
            return;
        }

        if (_messageTimer > 0.0)
        {
            _messageTimer = Math.Max(0.0, _messageTimer - delta);
        }

        if (!DiagnosticsOverlay.IsOpen && !_pauseOpen && !_photoOpen && !_outsidePhotoOpen
            && !hyperjumpActive && !WheelOpen && WheelGuardTimer <= 0f)
        {
            HandleCommands(delta);
            // Панель могла открыться в этом кадре: скрываем чат/тост/пинги до отрисовки.
            SyncHudOverlayPolicy();
        }

        UpdateDiaryTracking(LatestSnapshot);

        if (_dockedHubOpen)
        {
            return;
        }

        bool modalOpen = AnyModalOpen();
        bool inputBlocked = modalOpen || _summaryOpen || WheelOpen || WheelGuardTimer > 0f || _photoOpen
            || _outsidePhotoOpen || hyperjumpActive;

        // Фиксированный шаг симуляции: затухание мыши и сглаживание тяги выполняются
        // внутри каждого тика (ApplyTickInput), поэтому отклик не зависит от FPS.
        // В сетевом режиме клиент не симулирует мир (только сглаживает свой ввод для отправки команд),
        // хост тикает RoomHost (StepFixed по нашему фиксированному аккумулятору), локальный путь — GameServer.
        _accumulator += delta;
        double maxBacklog = FixedDelta * MaxSimStepsPerFrame;
        if (_accumulator > maxBacklog)
        {
            // Хитч длиннее бюджета кадра: отбрасываем задолженность, симуляция чуть замедляется
            // вместо многотыкового телепорта и спирали смерти.
            _accumulator = maxBacklog;
        }

        int steps = 0;
        while (_accumulator >= FixedDelta && steps < MaxSimStepsPerFrame)
        {
            if (!inputBlocked && !_netDisconnected && !_pauseOpen && !_photoOpen && !_outsidePhotoOpen)
            {
                SimulationSnapshot? latest = LatestSnapshot;
                bool flightBlocked = latest is not null
                    && (latest.Landing.Phase != LandingPhase.None || latest.Destroyed);
                if (flightBlocked)
                {
                    // В посадке/взлёте/на поверхности/после разрушения полётные команды не шлём;
                    // один раз сбрасываем залипшую тягу и вращение.
                    if (!_flightInputSuppressed)
                    {
                        ReleaseFlightControls();
                        _flightInputSuppressed = true;
                    }
                }
                else
                {
                    _flightInputSuppressed = false;
                    ApplyTickInput(FixedDelta);
                }
            }

            if (_netMode != NetSessionMode.Client)
            {
                StepSimulation(FixedDelta);
                CaptureLatestSnapshot();
            }

            _accumulator -= FixedDelta;
            steps++;
            if (_currSnapshot is { } tickSnapshot && tickSnapshot.Run.Status != RunStatus.Active)
            {
                // Смена закрылась на этом тике (квота/таймер/гибель): дальше в кадре ввод заблокирован.
                EnterSummary(tickSnapshot);
                inputBlocked = true;
            }
        }

        if (_accumulator >= FixedDelta)
        {
            _accumulator %= FixedDelta;
        }

        if (_crewOverlay is not null && _netMode == NetSessionMode.Client && _netTimeline is not null)
        {
            // Буфер голодает > 0.5 с — показываем «связь с хостом…» (без экстраполяции сквозь мир).
            _crewOverlay.LinkWarning = _netTimeline.SnapshotAgeSeconds(_netClock) > 0.5;
        }

        SimulationSnapshot? currentSnapshot = _netMode == NetSessionMode.Client
            ? (_netTimeline?.Latest ?? _currSnapshot)
            : _currSnapshot;
        if (currentSnapshot is null)
        {
            return;
        }

        // Синхронизируем сводку/панели с состоянием после тиков этого кадра.
        if (currentSnapshot.Run.Status != RunStatus.Active)
        {
            EnterSummary(currentSnapshot);
        }
        else if (_summaryOpen)
        {
            CloseSummaryForActiveRun(currentSnapshot);
        }

        modalOpen = AnyModalOpen();
        inputBlocked = modalOpen || _summaryOpen || WheelOpen || WheelGuardTimer > 0f || _photoOpen
            || hyperjumpActive;

        // Интерполяция представления между двумя последними тиками: alpha — остаток аккумулятора.
        // present отстаёт от последнего тика на (1 − alpha)·dt (в среднем полтика) и растёт линейно
        // с реальным временем кадра независимо от того, сколько тиков выполнилось в кадре.
        // Клиент берёт пару из jitter-буфера 20 Гц снимков (задержка ~120 мс).
        double alpha;
        SimulationSnapshot previousSnapshot;
        if (_netMode == NetSessionMode.Client)
        {
            if (_netTimeline is null
                || !_netTimeline.TrySample(_netClock, out previousSnapshot, out SimulationSnapshot sampledCurrent, out alpha))
            {
                ShowNetSyncing();
                return;
            }

            currentSnapshot = sampledCurrent;
        }
        else
        {
            alpha = FlightPresentationInterpolator.ComputeAlpha(_accumulator, FixedDelta);
            previousSnapshot = _prevSnapshot ?? currentSnapshot;
            if (previousSnapshot.Tick != currentSnapshot.Tick - 1
                || FlightPresentationInterpolator.IsDiscontinuity(previousSnapshot, currentSnapshot, FixedDelta))
            {
                // Первый снимок, телепорт, смена системы или аномальный скачок — без смешивания.
                previousSnapshot = currentSnapshot;
                alpha = 1.0;
            }
        }

        SimulationSnapshot present = FlightPresentationInterpolator.Interpolate(previousSnapshot, currentSnapshot, alpha);
        present = SmoothDockTeleport(present, delta);
        _lastPresentSnapshot = present;
        UpdateRoleControlHint();
        HandleLandingPhaseTransitions(present, delta);
        SyncExpedition(currentSnapshot);
        if (_surfaceWalking)
        {
            if (_outsidePhotoOpen)
            {
                // Фоторежим поверхности: сцена/симуляция заморожены, камеру и HUD ведёт слой фотосессии.
                HideFlightChaseShip();
                return;
            }

            // Прогулка по поверхности: симуляция/смена продолжают идти (в соло и у хоста),
            // но полётный ввод уже отключён; камера, мир и HUD принадлежат SurfaceWorldView/SurfaceHudOverlay.
            HideFlightChaseShip();
            UpdateSurfaceWalking(present, currentSnapshot, delta);
            UpdateOnboarding(present, currentSnapshot);
            SyncHudPrimaryPrompt();
            return;
        }

        // ПК и M0-панели — дискретное состояние без интерполяции; мир, камера, пыль и HUD — от present.
        _computerPanel.Snapshot = currentSnapshot;
        _mapOverlay.Snapshot = present;
        _mapOverlay.Model = _model;
        _runHud.Snapshot = currentSnapshot;
        _runHud.Present = present;
        _runHud.Model = _model;
        _runHud.HudVisible = !inputBlocked && !_leaving && !AtmosphericFlightVisible;
        _systemsHud.Snapshot = currentSnapshot;
        _systemsHud.Present = present;
        _systemsHud.Model = _model;
        // Минимальный HUD («ИНТЕРФЕЙС / HUD») оставляет только верхнюю строку и приборную панель.
        // В ручном полёте в атмосфере приборная панель уступает место HUD полёта в атмосфере (Phase 1B).
        _systemsHud.Visible = !inputBlocked && !_leaving && !AtmosphericFlightVisible
            && HudVisibilityPolicy.ShowSystemsPanel(HudSettingsAccess.Current);

        UpdateWantedHud(delta);
        UpdateFlightChat(currentSnapshot);

        _warpEffects.UpdateEffect(currentSnapshot, delta);
        _summaryPanel.Snapshot = currentSnapshot;
        _summaryPanel.Visible = _summaryOpen && !_leaving;
        _missionPanel.Snapshot = currentSnapshot;
        _missionPanel.Model = _model;
        UpdateScene(present, delta);
        UpdateCamera(present, delta);
        UpdateStardust(present, delta);
        UpdateStarfieldShading(present, delta);
        UpdateSkyMarkers(present);
        UpdatePingMarkers(present);
        UpdateHud(present, currentSnapshot, delta);
        UpdateCuriosities(present);
        UpdatePlanemos(present);
        UpdateGuidance(present, currentSnapshot);
        UpdateNavigationOverlay(present, currentSnapshot);
        UpdateVisitedPlaces(present, currentSnapshot);
        UpdateOnboarding(present, currentSnapshot);
        SyncHudPrimaryPrompt();
        _landingOverlay.UpdateLanding(present, _model);
        UpdateFlightAudio(currentSnapshot, delta);
    }

    /// <summary>Открыта ли хоть одна модальная панель (рынок, карта, ПК, путеводитель, доска, палитра, чат).</summary>
    private bool AnyModalOpen() => _marketOpen || _computerOpen || _guideOpen || _mapOpen || _missionOpen || _paletteOpen
        || _universeMapOpen || _visitedPlacesOpen || DiaryOpen
        || _inventoryPanel.IsOpen || EmoteWheelOpen || PingWheelOpen
        || (_questJournal is not null && _questJournal.IsOpen)
        || (_crewOverlay is { } crew && (crew.ChatOpen || crew.DisconnectModalVisible));

    /// <summary>
    /// Синхронизирует чистый стек HUD-оверлеев с фактическими флагами панелей и применяет
    /// политику видимости: чат/сетевой бейдж/ведение/пинги/тосты уступают модалке, а при её
    /// закрытии возвращаются без сброса истории и непрочитанных.
    /// </summary>
    private void SyncHudOverlayPolicy()
    {
        _overlayOpenBuffer.Clear();
        AddOpenOverlay(HudOverlayKind.Chat, _crewOverlay is { ChatOpen: true });
        AddOpenOverlay(HudOverlayKind.DisconnectModal, _crewOverlay is { DisconnectModalVisible: true });
        // Путеводитель — и самостоятельная модалка полёта, и дочерний экран паузы: оба случая
        // поднимают один и тот же слой HudOverlayKind.Guide над PauseMenu.
        AddOpenOverlay(HudOverlayKind.Guide, _guideOpen || _pauseMenu is { GuideOpen: true });
        AddOpenOverlay(HudOverlayKind.SystemMap, _mapOpen);
        AddOpenOverlay(HudOverlayKind.UniverseMap, _universeMapOpen || _visitedPlacesOpen);
        AddOpenOverlay(HudOverlayKind.Market, _marketOpen);
        AddOpenOverlay(HudOverlayKind.MissionBoard, _missionOpen);
        AddOpenOverlay(HudOverlayKind.Computer, _computerOpen);
        AddOpenOverlay(HudOverlayKind.CommandPalette, _paletteOpen);
        AddOpenOverlay(HudOverlayKind.Inventory, _inventoryPanel.IsOpen);
        AddOpenOverlay(HudOverlayKind.PauseMenu, _pauseOpen);
        AddOpenOverlay(HudOverlayKind.RunSummary, _summaryOpen);
        AddOpenOverlay(HudOverlayKind.EmoteWheel, EmoteWheelOpen);
        AddOpenOverlay(HudOverlayKind.PingWheel, PingWheelOpen);
        AddOpenOverlay(HudOverlayKind.DockedHub, _dockedHubOpen);
        AddOpenOverlay(HudOverlayKind.ShipInterior, _interiorOpen);
        AddOpenOverlay(HudOverlayKind.PhotoMode, _photoOpen || _outsidePhotoOpen);
        AddOpenOverlay(HudOverlayKind.Diagnostics, DiagnosticsOverlay.IsOpen);
        AddOpenOverlay(HudOverlayKind.Diary, DiaryOpen);
        _overlayStack.SetOpen(_overlayOpenBuffer);

        if (_crewOverlay is not null)
        {
            _crewOverlay.AmbientSuppressed = !HudOverlayPolicy.CrewChromeVisible(_overlayStack);
        }

        if (_achievementToast is not null)
        {
            _achievementToast.Suppressed = !HudOverlayPolicy.AchievementToastVisible(_overlayStack);
        }

        if (!HudOverlayPolicy.AmbientHudVisible(_overlayStack))
        {
            if (_pingOverlay is not null)
            {
                _pingOverlay.Visible = false;
            }

            if (_curiosityOverlay is not null)
            {
                _curiosityOverlay.Visible = false;
            }

            _guidanceOverlay?.Clear();
            _navigationOverlay?.Clear();
        }

        SyncHudPrimaryPrompt();
    }

    /// <summary>
    /// Единый главный контекстный промпт и подавление вторичных подсказок: модалка/развёрнутый чат
    /// скрывают подписи, ведение «СДВГ» уступает место только модалке и владеет зоной промпта,
    /// навигация с карты уступает ведению, онбординг уступает обоим (не дублируем «следующий шаг»).
    /// </summary>
    private void SyncHudPrimaryPrompt()
    {
        if (_hudLayer is null || _help is null || _status is null || _targetInfo is null)
        {
            return;
        }

        LandingPhase phase = _lastPresentSnapshot?.Landing.Phase ?? LandingPhase.None;
        bool landing = !_surfaceWalking && phase != LandingPhase.None && !LandingOverlay.ShowsSurfaceWorld(phase, _lastPresentSnapshot?.Landing.Progress ?? 0.0);
        bool guidanceBar = _guidanceOverlay?.State is { Visible: true } guidanceState
            && !string.IsNullOrEmpty(guidanceState.BarText);
        var context = new DarkSpace.Core.UI.HudLayoutContext(
            InFlight: !_surfaceWalking && !landing,
            Landing: landing,
            Surface: _surfaceWalking,
            StationHub: false,
            GuidanceBarActive: guidanceBar,
            NavigationActive: _navigationOverlay?.HasBarContent == true,
            OnboardingActive: _onboardingOverlay is { Active: true });
        DarkSpace.Core.UI.HudPromptOwner owner =
            DarkSpace.Core.UI.HudLayoutRules.ResolvePromptOwner(context, _overlayStack);
        bool ambient = HudOverlayPolicy.AmbientHudVisible(_overlayStack) && !_leaving && _hudLayer.Visible;
        bool navigationActive = context.NavigationActive;
        _navigationOverlay?.SetPrimarySuppressed(navigationActive
            && !DarkSpace.Core.UI.HudLayoutRules.ShowNavigationBar(context, owner));
        if (_onboardingOverlay is not null)
        {
            bool showCard = DarkSpace.Core.UI.HudLayoutRules.ShowOnboardingCard(context, owner)
                && HudVisibilityPolicy.ShowOnboardingCard(HudSettingsAccess.Current);
            if (_onboardingOverlay.SuppressedByPrimaryPrompt != !showCard)
            {
                _onboardingOverlay.SuppressedByPrimaryPrompt = !showCard;
                _onboardingOverlay.QueueRedraw();
            }
        }

        _status.Visible = ambient;
        _targetInfo.Visible = ambient;
        _help.Visible = ambient && DarkSpace.Core.UI.HudLayoutRules.ShowContextHelp(owner);
    }

    private void AddOpenOverlay(HudOverlayKind kind, bool open)
    {
        if (open)
        {
            _overlayOpenBuffer.Add(kind);
        }
    }

    /// <summary>
    /// Последний доступный снимок мира: локальный <c>GameClient</c>, <c>RoomHost.LatestSnapshot</c>
    /// (хост) или последний снимок от хоста (клиент).
    /// </summary>
    private SimulationSnapshot? LatestSnapshot => _netMode switch
    {
        NetSessionMode.Client => _currSnapshot,
        NetSessionMode.HostingRelay or NetSessionMode.HostingDirect => _netSession?.Host?.LatestSnapshot ?? _currSnapshot,
        _ => _client.Latest,
    };

    /// <summary>
    /// Единая точка отправки игровых команд: локальный loopback (<c>GameClient</c>), хост
    /// (<c>RoomHost.SubmitLocalCommand</c>, PlayerId нормализуется к 1) или клиент
    /// (<c>RoomClient.SubmitCommand</c>, PlayerId заменяется на LocalPlayerId, Sequence остаётся нашим).
    /// </summary>
    private void SendCommand(IGameCommand command)
    {
        if (_netDisconnected || !AllowNetworkCommand(command))
        {
            return;
        }

        try
        {
            switch (_netMode)
            {
                case NetSessionMode.HostingRelay:
                case NetSessionMode.HostingDirect:
                    _netSession?.Host?.SubmitLocalCommand(command);
                    break;

                case NetSessionMode.Client:
                    if (_netSession?.Client is { State: RoomClientState.Playing } client)
                    {
                        client.SubmitCommand(command);
                    }

                    break;

                default:
                    _client.Send(command);
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Warning("SystemFlightView", $"Не удалось отправить команду {command.Type}: {ex.Message}");
        }
    }

    /// <summary>Шаг симуляции для текущего режима: локальный сервер, <c>RoomHost.StepFixed</c> или ничего у клиента.</summary>
    private void StepSimulation(double dt)
    {
        switch (_netMode)
        {
            case NetSessionMode.HostingRelay:
            case NetSessionMode.HostingDirect:
                _netSession?.Host?.StepFixed();
                break;

            case NetSessionMode.Client:
                break;

            default:
                _server.Step(dt);
                if (_client.Latest is { } snapshot)
                {
                    CheckpointExpedition(snapshot);
                }

                break;
        }
    }

    /// <summary>Режим текущей игры. В сети выбор хоста действует для всех участников.</summary>
    private FlightMode CurrentFlightMode => _netMode switch
    {
        NetSessionMode.HostingRelay or NetSessionMode.HostingDirect => _netSession?.Host?.FlightMode ?? FlightMode.EliteAligned,
        NetSessionMode.Client => _netSession?.Client?.FlightMode ?? FlightMode.EliteAligned,
        _ => _server.FlightMode,
    };

    /// <summary>Клиент ждёт первый согласованный снимок системы от хоста после смены сцены.</summary>
    private void ShowNetSyncing()
    {
        if (_messageTimer <= 0.0)
        {
            ShowMessage("СИНХРОНИЗАЦИЯ С ХОСТОМ…");
        }
    }

    private bool UpdateExitHold(double delta)
    {
        bool exitPressed = Controls.IsPressed(InputAction.UiPause);
        bool holdRequired = Controls.Settings.HoldToConfirm
            && (Controls.LastDevice != InputDeviceKind.KeyboardMouse || Controls.Settings.HoldToExitKeyboard);
        if (!holdRequired)
        {
            _exitHold.Reset();
            SetHoldVisuals(0f, string.Empty);
            return Controls.PressedOnce(InputAction.UiPause);
        }

        if (_exitHold.Advance(delta, exitPressed, InputTuning.HoldSeconds))
        {
            _exitHold.Reset();
            SetHoldVisuals(0f, string.Empty);
            Controls.Vibrate(0.3f, 0.2f, 0.1f);
            return true;
        }

        SetHoldVisuals(
            exitPressed ? (float)_exitHold.Progress01(InputTuning.HoldSeconds) : 0f,
            exitPressed ? Controls.HoldExitLabel() : string.Empty);
        return false;
    }

    private void SetHoldVisuals(float progress, string label)
    {
        if (_summaryOpen)
        {
            _summaryPanel.HoldProgress = progress;
            _systemsHud.HoldProgress = 0f;
            _systemsHud.HoldLabel = string.Empty;
        }
        else
        {
            _summaryPanel.HoldProgress = 0f;
            _systemsHud.HoldProgress = progress;
            _systemsHud.HoldLabel = label;
        }
    }

    // ------------------------------------------------------------------ Станция в доке (E) и звук полёта

    /// <summary>
    /// Кадр при открытом оверлее станции в доке: симуляция продолжает тикать (таймер смены и
    /// орбиты идут), но полётные команды не отправляются; хаб и его панели обрабатывают ввод сами.
    /// </summary>
    private void ProcessDockedHub(double delta)
    {
        // В одиночной игре пауза поверх докового хаба замораживает и смену, как обычная пауза полёта.
        // В сети симуляция обязана продолжаться (хост тикает, клиент принимает снимки).
        if (_hubPauseOpen && _netMode == NetSessionMode.Off)
        {
            return;
        }

        _accumulator += delta;
        double maxBacklog = FixedDelta * MaxSimStepsPerFrame;
        if (_accumulator > maxBacklog)
        {
            _accumulator = maxBacklog;
        }

        int steps = 0;
        while (_netMode != NetSessionMode.Client && _accumulator >= FixedDelta && steps < MaxSimStepsPerFrame)
        {
            StepSimulation(FixedDelta);
            _accumulator -= FixedDelta;
            steps++;
            CaptureLatestSnapshot();
            if (_currSnapshot is { } tickSnapshot && tickSnapshot.Run.Status != RunStatus.Active)
            {
                break;
            }
        }

        if (_accumulator >= FixedDelta)
        {
            _accumulator %= FixedDelta;
        }

        if (_currSnapshot is { } snapshot && snapshot.Run.Status != RunStatus.Active)
        {
            // Смена закончилась, пока игрок был на станции: закрываем хаб, сводка откроется на следующем кадре.
            CloseDockedHub();
            return;
        }

        _hubController?.Refresh();
        UpdateHubPresence(delta);
        AdvanceWanted(delta);
        UpdateWantedHud(delta);
        if (_currSnapshot is { } current)
        {
            UpdateFlightAudio(current, delta);
        }
    }

    /// <summary>
    /// Открывает свободный 3D-хаб станции оверлеем поверх пристыкованного полёта (клавиша E):
    /// прячет полётный HUD/3D, останавливает полётный ввод, поднимает хаб и UI-контроллер.
    /// </summary>
    private void OpenDockedHub(SimulationSnapshot latest)
    {
        if (_dockedHubOpen || _dockedHub != null || _leaving || !latest.DockedStation)
        {
            return;
        }

        string stationName = _model.Station?.Name ?? latest.StationName;
        PlanetType planetType = PlanetType.Desert;
        if (_model.Station is { } station && _model.BodyCount > 0)
        {
            int host = Math.Clamp(station.HostBodyIndex, 0, _model.BodyCount - 1);
            planetType = _model.Body(host).Planet.Type;
        }

        _dockedHubOpen = true;
        _flightInputSuppressed = false;
        _hudLayer.Visible = false;
        _warpEffects.Visible = false;
        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        ClearDockFade();
        SetFlightWorldVisible(false);
        if (_flightEnvironment != null && _flightEnvironment.GetParent() == this)
        {
            RemoveChild(_flightEnvironment);
        }

        ulong? hostPlanetSeed = null;
        if (_model.HasStation && _model.Station is { } dockStation && _model.BodyCount > 0)
        {
            int hostIndex = Math.Clamp(dockStation.HostBodyIndex, 0, _model.BodyCount - 1);
            hostPlanetSeed = _model.Body(hostIndex).Planet.Seed;
        }

        var scene = GD.Load<PackedScene>(HubScenePath);
        _dockedHub = scene.Instantiate<StationHubView>();
        _dockedHub.Name = "DockedStationHub";
        _dockedHub.AutoStartOnReady = false;
        AddChild(_dockedHub);
        _dockedHub.Begin(
            worldSeed: _worldSeed,
            stationName: stationName,
            planetType: planetType,
            crewCount: 1,
onBoardShip: CloseDockedHubAfterBoarding,
            onCancel: CloseDockedHub,
            systemIndex: _systemIndex,
            hostPlanetSeed: hostPlanetSeed,
            // В доке посадка сразу возвращает в кабину той же сцены: карточка «СМЕНА НАЧАЛАСЬ»
            // и подсказка «пропустить» здесь не нужны (бесшовный мир, AGENT.md §3.2).
            boardingCutscene: false);
        // Единая модель освещения: интерьер дока получает цвет светила/фазу/тёплый свет станции.
        ApplyDockedHubLighting(latest);
        _dockedHub.BoardingRequested += OnDockedBoardingRequested;
        _dockedHub.PauseRequested += OnDockedHubPauseRequested;
        _dockedHub.RanksRequested += OnDockedHubRanksRequested;
        OpenHubPresence();

        _hubController = new StationHubController(
            this,
            _dockedHub,
            _worldSeed,
            _dockedHub.StationName,
            planetType,
            _systemIndex,
            latest.Run.RunIndex,
            _model,
            dockedMode: true,
            dockedSnapshot: () => _currSnapshot,
            acceptOffer: offer =>
            {
                if (_dockedHubOpen)
                {
                    SendCommand(new AcceptMissionCommand(1, _commandSequence++, offer.OfferIndex));
                }
            },
            requestRefuel: () =>
            {
                if (_dockedHubOpen)
                {
                    SendCommand(new RefuelCommand(1, _commandSequence++));
                }
            },
            abandonMission: () =>
            {
                if (_dockedHubOpen)
                {
                    SendCommand(new AbandonMissionCommand(1, _commandSequence++));
                }
            },
            orderBar: request =>
            {
                if (_dockedHubOpen)
                {
                    SendCommand(new BarOrderCommand(1, _commandSequence++, request.ItemId, request.Takeaway));
                }
            },
            wantedLine: WantedHubLine,
            wantedLevel: () => _wantedModel?.Level ?? 0,
            saveBridge: CreateHubSaveBridge(),
            diary: _diaryJournal);

        UpdateFlightAudio(latest, 0.0);
        Log.Info(
            "SystemFlightView",
            $"Открыт хаб станции «{_dockedHub.StationName}» в доке (система {_systemIndex}, смена {latest.Run.RunIndex + 1}).");
    }

    /// <summary>
    /// В доке корабль уже пристыкован: при посадке в шлюзе пропускаем длинную сцену старта
    /// и сразу возвращаемся в полёт без смены сцены и повторного запуска.
    /// </summary>
    private void OnDockedBoardingRequested()
    {
        if (_dockedHub != null && _dockedHub.IsPlaying)
        {
            _dockedHub.Skip();
        }
    }

    /// <summary>
    /// Закрывает оверлей станции в доке и возвращает полёт: HUD, 3D-сцена, камера, ввод и звук.
    /// Вызывается из колбэков хаба (посадка/отмена) и при завершении смены.
    /// </summary>
    private void CloseDockedHub()
    {
        CloseDockedHubCore(fadeToFlight: true);
    }

    /// <summary>
    /// Посадка на корабль из хаба станции: явная детерминированная отстыковка
    /// <see cref="UndockStationCommand"/> и возврат в полёт в той же сцене, без шторки.
    /// </summary>
    /// <remarks>
    /// Отстыковку решает мир, а не представление: корабль остаётся в точке дока (без телепорта),
    /// получает нулевую относительную скорость и снова доступен для стыковки (G). Раньше
    /// <c>DockedStation</c> оставался <c>true</c> до микро-тяги, и «старт» из хаба выглядел как
    /// «Вы уже на станции» при попытке состыковаться.
    /// </remarks>
    private void CloseDockedHubAfterBoarding()
    {
        if (LatestSnapshot?.DockedStation == true)
        {
            SendCommand(new UndockStationCommand(1, _commandSequence++));
        }

        CloseDockedHubCore(fadeToFlight: false);
        if (_startPlan is { StartDocked: true })
        {
            Log.Info(
                "SystemFlightView",
                $"Бесшовный старт: фаза {RunStartPlan.ResolvePhase(stationHubOpen: false, dockedAtStation: false)} — "
                + "игрок в кабине, корабль у станции; стыковка снова доступна.");
        }
    }

    private void CloseDockedHubCore(bool fadeToFlight)
    {
        if (!_dockedHubOpen && _dockedHub is null)
        {
            return;
        }

        CloseDockedHubPause(playSound: false);
        CloseHubPresence();
        _dockedHubOpen = false;
        StationHubView? hub = _dockedHub;
        _dockedHub = null;
        if (hub != null)
        {
            hub.DismissPhotoSession();
            hub.BoardingRequested -= OnDockedBoardingRequested;
            hub.PauseRequested -= OnDockedHubPauseRequested;
            hub.RanksRequested -= OnDockedHubRanksRequested;
            _hubController?.Dispose();
            _hubController = null;
            if (hub.GetParent() == this)
            {
                RemoveChild(hub);
            }

            hub.QueueFree();
        }
        else
        {
            _hubController?.Dispose();
            _hubController = null;
        }

        _hudLayer.Visible = true;
        _systemsHud.Visible = true;
        _warpEffects.Visible = true;
        if (_flightEnvironment != null && _flightEnvironment.GetParent() == null)
        {
            AddChild(_flightEnvironment);
        }

        SetFlightWorldVisible(true);
        _camera.Current = true;
        Controls.Reset(InputContext.Flight);
        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        // В сети не сбрасываем аккумулятор/таймлайн/часы: иначе при возврате из хаба
        // презентация хоста/клиента делает скачок. Остаток тика сохраняем.
        _audioState = AudioState.None;
        if (fadeToFlight)
        {
            // Мягкое возвращение в полёт: короткий затемняющий кадр в стиле портала, без телепорта.
            StartDockFade();
        }
        else
        {
            ClearDockFade();
        }

        Log.Info("SystemFlightView", "Хаб станции закрыт: возврат в полёт.");
    }

    /// <summary>Показывает/скрывает 3D-объекты полёта на время оверлея станции.</summary>
    private void SetFlightWorldVisible(bool visible)
    {
        _starNode.Visible = visible;
        if (_starOrbitLight != null)
        {
            _starOrbitLight.Visible = visible;
        }

        _sunLight.Visible = visible;
        if (_secondarySunLight is not null)
        {
            _secondarySunLight.Visible = false;
        }

        for (int i = 0; i < _planetNodes.Count; i++)
        {
            _planetNodes[i].Visible = visible;
        }

        _stationNode.Visible = visible;
        _dustNode.Visible = visible;
        if (!visible)
        {
            SetCuriosityWorldVisible(false);
        }

        _camera.Current = visible;
    }

    /// <summary>
    /// Аудиосопровождение полёта: состояние (Menu/Flight/Docked/Planet), тяга/скорость двигателя
    /// и одноразовые UI/SFX-подсказки по новым уведомлениям ядра. Всё через null-safe фасад
    /// <see cref="AudioDirector"/> (в headless — no-op).
    /// </summary>
    private void UpdateFlightAudio(SimulationSnapshot? snapshot, double delta)
    {
        if (snapshot is null || _leaving)
        {
            return;
        }

        AudioState desired = _dockedHubOpen
            ? AudioState.Docked
            : snapshot.DockedStation
                ? AudioState.Docked
                : snapshot.Landing.Phase != LandingPhase.None
                    ? AudioState.Planet
                    : AudioState.Flight;
        if (desired != _audioState)
        {
            _audioState = desired;
            AudioDirector.SetState(desired, _worldSeed);
        }

        float thrust01 = (float)Math.Clamp(Math.Abs(snapshot.Thrust.X), 0.0, 1.0);
        double maxSpeed = snapshot.Supercruise && snapshot.SpeedMode != FlightSpeedMode.Cascade
            ? WorldSimulation.SupercruiseMaxSpeed
            : ShipPhysicsProfile.Default.MaxSpeed;
        float speed01 = (float)Math.Clamp(snapshot.Speed / Math.Max(1e-9, maxSpeed), 0.0, 1.0);
        bool boost = Math.Abs(snapshot.Thrust.X) > EngineBoostThreshold;
        AudioDirector.SetEngineState(thrust01, speed01, snapshot.Supercruise, boost);
        UpdateCockpitCues(snapshot);
        PlayNoticeAudioCues(snapshot.Notices);
    }

    /// <summary>
    /// Одноразовые сигналы кабины по переходам состояния: стыковка и новый контакт в радиусе
    /// сканера. Первый снимок сессии задаёт базу, чтобы не пищать при входе в игру.
    /// </summary>
    private void UpdateCockpitCues(SimulationSnapshot snapshot)
    {
        if (!_hasFlightAudioSample || !ReferenceEquals(_scannerModel, _model))
        {
            _hasFlightAudioSample = true;
            _scannerModel = _model;
            _prevDockedStation = snapshot.DockedStation;
            _scannerContactMask = ComputeScannerContactMask(snapshot);
            return;
        }

        if (snapshot.DockedStation && !_prevDockedStation)
        {
            AudioDirector.PlayUi(UiCue.DockingComplete);
        }
        else if (!snapshot.DockedStation && _prevDockedStation && _startPlan is not null)
        {
            // Бесшовный старт завершён: корабль отошёл от станции, полёт продолжается в той же сцене.
            Log.Info(
                "SystemFlightView",
                $"Бесшовный старт: фаза {RunStartPlan.ResolvePhase(stationHubOpen: false, dockedAtStation: false)} — корабль отошёл от станции.");
        }

        _prevDockedStation = snapshot.DockedStation;
        uint contacts = ComputeScannerContactMask(snapshot);
        if ((contacts & ~_scannerContactMask) != 0u)
        {
            AudioDirector.PlayUi(UiCue.ScannerContact);
        }

        _scannerContactMask = contacts;
    }

    private uint ComputeScannerContactMask(SimulationSnapshot snapshot)
    {
        double range = FlightScaleBands.ScannerRangeAu;
        uint mask = 0u;
        int bodyCount = Math.Min(_model.BodyCount, 31);
        for (int i = 0; i < bodyCount; i++)
        {
            Vector3D rel = _model.BodyPosition(i, snapshot.SimTime) - snapshot.Position;
            if (rel.Length <= range)
            {
                mask |= 1u << i;
            }
        }

        if (_model.HasStation && _model.DistanceToStation(snapshot.Position, snapshot.SimTime) <= range)
        {
            mask |= 1u << 31;
        }

        return mask;
    }

    private void PlayNoticeAudioCues(IReadOnlyList<SimulationNotice>? notices)
    {
        if (notices is null || notices.Count == 0)
        {
            return;
        }

        for (int i = 0; i < notices.Count; i++)
        {
            SimulationNotice notice = notices[i];
            if (notice.Id <= _lastAudioNoticeId)
            {
                continue;
            }

            _lastAudioNoticeId = notice.Id;
            switch (notice.Code)
            {
                case "autonav-denied":
                case "autonav-aborted":
                case "cascade-denied":
                case "cascade-cancelled":
                    AudioDirector.PlayUi(UiCue.Denied);
                    break;

                case "autonav-engaged":
                case "mission-accepted":
                case "refuel":
                    AudioDirector.PlayUi(UiCue.Confirm);
                    break;

                case "autonav-arrived":
                case "cascade-arrived":
                    AudioDirector.PlayUi(UiCue.Confirm);
                    AudioDirector.PlayUi(UiCue.MapPing, -4f);
                    break;

                case "cascade-charging":
                    AudioDirector.PlayUi(UiCue.MapPing, -2f);
                    break;

                case "fuel-low":
                    AudioDirector.PlayUi(UiCue.FuelWarning);
                    break;

                case "cascade-jump":
                    AudioDirector.PlayUi(UiCue.TargetLock);
                    AudioDirector.PlaySfx(SfxCue.PlasmaChorus, 0f, 0.9f);
                    break;

                default:
                    break;
            }
        }
    }

    /// <summary>Выход в главное меню через портал с заморозкой текущего кадра.</summary>
    private async void LeaveToMenu()
    {
        _leaving = true;
        RestoreFlightViewportQuality();
        await FlushExpeditionAsync();
        _pauseOpen = false;
        ResetSurfaceForEnding();
        _surfaceWorld?.Clear();
        ClosePhotoMode(playSound: false);
        CloseShipInterior(playSound: false, fadeToFlight: false);
        CloseDockedHubPause(playSound: false);
        if (_dockedHubOpen)
        {
            CloseDockedHubCore(fadeToFlight: false);
        }

        ClearDockFade();
        DismissPingWheel();
        _pingOverlay?.ClearMarkers();
        if (_pauseMenu is not null)
        {
            _pauseMenu.Close();
        }
        if (_netMode != NetSessionMode.Off)
        {
            // Хост закрывает комнату (host_closed клиентам, DELETE на мастере), клиент выходит из relay/direct.
            _crewOverlay?.CloseChat();
            if (_netSession is not null)
            {
                _netSession.SnapshotReceived -= OnNetSnapshot;
                _netSession.Disconnected -= OnNetDisconnected;
                _netSession.Leave();
            }
        }

        _help.Visible = false;
        _status.Visible = false;
        _targetInfo.Visible = false;
        _runHud.HudVisible = false;
        _runHud.Visible = false;
        _missionPanel.Visible = false;
        _summaryPanel.Visible = false;
        _marketPanel.Visible = false;
        _mapOverlay.Visible = false;
        _universeMapOpen = false;
        _universeMap?.Close();
        ReleaseUniverseMapModal();
        CleanupNavigationOnLeave();
        _systemsHud.Visible = false;
        _warpEffects.Visible = false;
        if (_curiosityOverlay is not null)
        {
            _curiosityOverlay.Visible = false;
        }

        SetCuriosityWorldVisible(false);
        AudioDirector.SetEngineState(0f, 0f, false, false);
        AudioDirector.SetState(AudioState.None, _worldSeed, 0.25f);
        _audioState = AudioState.None;
        Controls.Reset(InputContext.Menu);
        Controls.StopVibration();
        // Замороженный кадр (3D + HUD) втягивается в портал, под непрозрачным порталом
        // открывается меню, затем портал раскрывает уже кадр меню.
        _warp.ChangeSceneAbsorb(
            "res://src/UI/Menus/MainMenu.tscn",
            WarpOverlay.DefaultAbsorb,
            WarpOverlay.DefaultHold,
            WarpOverlay.DefaultRelease);
    }

    /// <summary>
    /// Открывает паузу с корня полёта (Esc/B/Start): отпускает управление, показывает PS1-панель
    /// и поднимает <see cref="InputContext.Pause"/> (мышь видна, полётные действия заблокированы).
    /// В одиночной игре мир замирает в <see cref="_Process"/>; в сети симуляция продолжается.
    /// </summary>
    private void OpenPauseMenu()
    {
        if (_pauseOpen || _photoOpen || _leaving || _warp.IsTransitioning || _dockedHubOpen || _summaryOpen || AnyModalOpen()
            || ShipInteriorOpen)
        {
            return;
        }

        DismissEmoteWheel();
        DismissPingWheel();

        _pauseOpen = true;
        _flightInputSuppressed = false;
        ReleaseFlightControls();
        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        bool runActive = LatestSnapshot?.Run.Status == RunStatus.Active;
        BindWantedToPause(_pauseMenu);
        _pauseMenu.WorldSeed = _worldSeed;
        _pauseMenu.Open(PauseMenuModeForNet, PauseSessionInfo(), runActive);
        // Пауза должна быть выше строки экипажа/чата CrewOverlay, добавленного позже остальных.
        _hudLayer.MoveChild(_pauseMenu, _hudLayer.GetChildCount() - 1);
        SyncHudOverlayPolicy();
        Controls.Push(InputContext.Pause);
        Log.Info("SystemFlightView", $"Пауза открыта (режим сети: {_netMode}).");
    }

    /// <summary>
    /// Закрывает паузу и возвращает полёт: снимает контекст (мышь снова захвачена), в одиночной
    /// игре сбрасывает аккумулятор, чтобы после паузы не было догоняющего рывка симуляции.
    /// </summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели (false — при уступке модалке).</param>
    private void ClosePauseMenu(bool playSound = true)
    {
        if (!_pauseOpen)
        {
            return;
        }

        _pauseOpen = false;
        _pauseMenu.Close(playSound);
        SyncHudOverlayPolicy();
        if (Controls.In(InputContext.Pause))
        {
            // Смена контекста взводит release-гейт: зажатый Esc не переоткроет паузу в том же кадре.
            Controls.Pop(InputContext.Pause);
        }

        if (_netMode == NetSessionMode.Off)
        {
            _accumulator = 0.0;
        }

        _flightInputSuppressed = false;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        if (!playSound)
        {
            Log.Info("SystemFlightView", "Пауза закрыта (модальное событие).");
            return;
        }

        Log.Info("SystemFlightView", "Пауза закрыта: возврат в полёт.");
    }

    /// <summary>
    /// Реакция на «Завершить смену сейчас» из паузы: только одиночная игра/хост. Закрывает паузу
    /// и отправляет существующую <see cref="AbandonRunCommand"/>; ядро закрывает смену статусом
    /// <c>Abandoned</c>, после чего <see cref="EnterSummary"/> открывает «Полётный лист».
    /// </summary>
    private void OnPauseFinishRunRequested()
    {
        if (_leaving || _netMode == NetSessionMode.Client)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot;
        if (latest is null || latest.Run.Status != RunStatus.Active)
        {
            ClosePauseMenu();
            return;
        }

        ClosePauseMenu();
        SendCommand(new AbandonRunCommand(1, _commandSequence++));
        Log.Info("SystemFlightView", "Смена завершается досрочно из паузы (AbandonRunCommand).");
    }

    /// <summary>
    /// Реакция на подтверждённый пункт выхода из паузы: все варианты, кроме выхода из игры,
    /// идут общим путём <see cref="LeaveToMenu"/> (там же корректная сетевая очистка роли).
    /// </summary>
    private void OnPauseLeaveRequested(PauseLeaveKind kind)
    {
        if (_leaving)
        {
            return;
        }

        if (kind == PauseLeaveKind.Quit)
        {
            RequestQuit();
            return;
        }

        ClosePauseMenu();
        LeaveToMenu();
    }

    /// <summary>
    /// Завершает игру: в сети сначала корректно закрывает комнату/клиента, затем сохраняет настройки
    /// и выходит через короткий таймер (тот же приём, что в главном меню).
    /// </summary>
    private async void RequestQuit()
    {
        if (_quitting || _leaving)
        {
            return;
        }

        _quitting = true;
        _leaving = true;
        await FlushExpeditionAsync();
        _pauseOpen = false;
        ResetSurfaceForEnding();
        ClosePhotoMode(playSound: false);
        CloseShipInterior(playSound: false, fadeToFlight: false);
        CloseDockedHubPause(playSound: false);
        if (_dockedHubOpen)
        {
            CloseDockedHubCore(fadeToFlight: false);
        }

        ClearDockFade();
        DismissPingWheel();
        _pauseMenu.Close();
        if (_netMode != NetSessionMode.Off)
        {
            _crewOverlay?.CloseChat();
            if (_netSession is not null)
            {
                _netSession.SnapshotReceived -= OnNetSnapshot;
                _netSession.Disconnected -= OnNetDisconnected;
                _netSession.Leave();
            }
        }

        AudioDirector.PlayUi(UiCue.Back);
        AudioDirector.StopAll(QuitFadeSeconds);
        Controls.Reset(InputContext.Menu);
        SettingsStore.SaveNowIfDirty();
        Log.Info("SystemFlightView", "Выход из игры из паузы.");
        SceneTreeTimer timer = GetTree().CreateTimer(QuitDelaySeconds);
        timer.Timeout += () => GetTree().Quit();
    }

    /// <summary>Режим панели паузы по текущей сетевой роли.</summary>
    private PauseMenuMode PauseMenuModeForNet => _netMode switch
    {
        NetSessionMode.HostingRelay or NetSessionMode.HostingDirect => PauseMenuMode.Host,
        NetSessionMode.Client => PauseMenuMode.Client,
        _ => PauseMenuMode.Single,
    };

    /// <summary>Строка сессии для шапки паузы: комната и пинг (в одиночной игре — пусто).</summary>
    private string PauseSessionInfo()
    {
        if (_netMode == NetSessionMode.Off || _netSession is null)
        {
            return string.Empty;
        }

        int players = _netSession.Lobby?.Players.Count ?? 0;
        string code = _netSession.RoomCode;
        string room = code.Length > 0 ? $"КОМНАТА {code}" : "ПРЯМОЕ ПОДКЛЮЧЕНИЕ";
        return _netMode switch
        {
            NetSessionMode.HostingRelay => players > 0 ? $"ХОСТ · {room} · ИГРОКОВ {players}" : $"ХОСТ · {room}",
            NetSessionMode.HostingDirect => players > 0 ? $"ХОСТ · ПРЯМОЕ ПОДКЛЮЧЕНИЕ · ИГРОКОВ {players}" : "ХОСТ · ПРЯМОЕ ПОДКЛЮЧЕНИЕ",
            _ => $"КЛИЕНТ · {room} · ПИНГ {_netSession.PingMs} мс",
        };
    }

    /// <summary>
    /// Показывает «Полётный лист», когда смена закрыта: закрывает панели, отпускает управление
    /// и делает курсор видимым. Повторные вызовы лишь обновляют снимок сводки.
    /// </summary>
    private void EnterSummary(SimulationSnapshot snapshot)
    {
        ResetSurfaceForEnding();
        DismissEmoteWheel();
        DismissPingWheel();
        ClosePhotoMode(playSound: false);
        CloseShipInterior(playSound: false, fadeToFlight: false);
        if (_pauseOpen)
        {
            // Смена закрылась под паузой (возможно в сети): сводка важнее, пауза уступает.
            ClosePauseMenu(playSound: false);
        }

        if (_dockedHubOpen)
        {
            CloseDockedHubCore(fadeToFlight: false);
        }

        if (!_summaryOpen)
        {
            _summaryOpen = true;
            _summaryRunIndex = snapshot.Run.RunIndex;
            _nextRunRequested = false;
            _marketOpen = false;
            _computerOpen = false;
            _guideOpen = false;
            _guideModal.Reset();
            _mapOpen = false;
            _missionOpen = false;
            _marketPanel.Visible = false;
            _computerPanel.Visible = false;
            _missionPanel.Visible = false;
            _mapOverlay.Visible = false;
            if (_guidePanel.IsOpen)
            {
                _guidePanel.Close();
            }

            ReleaseFlightControls();
            _flightInputSuppressed = false;
            _paletteOpen = false;
            _palettePanel.Visible = false;
            _abandonHold.Reset();
            _missionPanel.AbandonHoldProgress = 0f;
            _summaryPanel.HoldProgress = 0f;
            Controls.Reset(InputContext.Summary);
        }

        _summaryPanel.Snapshot = snapshot;
        _summaryPanel.Visible = true;
        _hudLayer.MoveChild(_summaryPanel, _hudLayer.GetChildCount() - 1);
        SyncHudOverlayPolicy();
    }

    /// <summary>
    /// Закрывает «Полётный лист» после применения <c>NextRunCommand</c> и сбрасывает локальное
    /// состояние UI (панели, лента, сообщения, цель, полоса рендера), не пересоздавая сцену.
    /// </summary>
    private void CloseSummaryForActiveRun(SimulationSnapshot snapshot)
    {
        if (!_summaryOpen)
        {
            return;
        }

        _summaryOpen = false;
        _nextRunRequested = false;
        _summaryRunIndex = snapshot.Run.RunIndex;
        ResetSurfaceForEnding();
        _summaryPanel.Visible = false;
        _missionOpen = false;
        _marketOpen = false;
        _computerOpen = false;
        _guideOpen = false;
        _guideModal.Reset();
        _mapOpen = false;
        _missionPanel.Visible = false;
        _marketPanel.Visible = false;
        _computerPanel.Visible = false;
        _mapOverlay.Visible = false;
        _message = string.Empty;
        _messageTimer = 0.0;
        _runHud.ResetForNewRun();
        // Новый рейс начинается с чистой репутации у закона: розыск не наследуется между сменами.
        ResetWantedForNewRun();
        _band = FlightRenderBand.Orbit;
        _bandPlanet = -1;
        _dustBand = FlightRenderBand.Orbit;
        _dockCameraBlend = 0f;
        _flightInputSuppressed = false;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _summaryPanel.HoldProgress = 0f;
        _exitHold.Reset();
        ReleaseFlightControls();
        Controls.Reset(InputContext.Flight);
        _pingOverlay?.ClearMarkers();

        // Свежий рейс начинается так же, как первый запуск: цель — тело 0 (станция у планеты-хозяина).
        // Клиент не шлёт команду: новый рейс сбрасывает хост, клиент получает снимки с тика 0.
        if (_model.BodyCount > 0 && _netMode != NetSessionMode.Client)
        {
            SendCommand(new SetTargetCommand(1, _commandSequence++, 0));
        }

        _warp.Play(0.5f);
        SyncHudOverlayPolicy();
        Log.Info("SystemFlightView", $"Запущена новая смена #{snapshot.Run.RunIndex + 1}.");
    }

    private void CaptureLatestSnapshot()
    {
        if (_netMode == NetSessionMode.Client)
        {
            return;
        }

        SimulationSnapshot? snapshot = LatestSnapshot;
        if (snapshot is null)
        {
            return;
        }

        if (_currSnapshot is null)
        {
            _prevSnapshot = snapshot;
            _currSnapshot = snapshot;
        }
        else if (snapshot.Tick != _currSnapshot.Tick)
        {
            _prevSnapshot = _currSnapshot;
            _currSnapshot = snapshot;
        }
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (HandleOnboardingRawEvent(@event))
        {
            return;
        }

        if (HandleComputerRawInput(@event))
        {
            return;
        }

        if (TryHandleRanksHotkey(@event))
        {
            return;
        }

        if (AnyModalOpen() || _summaryOpen || _dockedHubOpen || _netDisconnected || _pauseOpen || _photoOpen
            || _outsidePhotoOpen || Controls.Current != InputContext.Flight || !Controls.AppFocused)
        {
            return;
        }

        if (_surfaceWalking && @event is InputEventKey { Pressed: true, Echo: false } key
            && key.PhysicalKeycode is >= Key.Key1 and <= Key.Key4)
        {
            SendExpeditionAction(ExpeditionAction.QuickUse, (int)key.PhysicalKeycode - (int)Key.Key1);
            GetViewport().SetInputAsHandled();
            return;
        }
    }

    /// <summary>
    /// Обзор мышью в полёте и на поверхности. Обрабатывается в <c>_Input</c> (до GUI): иначе любой
    /// полноэкранный Control с <c>MouseFilter = Stop</c> в HUD молча съедал движение и камера
    /// переставала вращаться. В захваченном режиме курсор всё равно не нужен интерфейсу.
    /// </summary>
    /// <param name="event">Событие ввода.</param>
    /// <returns><see langword="true"/>, если движение мыши применено к обзору.</returns>
    private bool TryHandleFlightPointerLook(InputEvent @event)
    {
        if (@event is not InputEventMouseMotion motion || !FlightPointerLookAllowed())
        {
            return false;
        }

        Vector2 delta = MouseLookMotion.Delta(motion);
        if (_surfaceWalking)
        {
            AccumulateSurfaceLook(delta);
        }
        else
        {
            // Копим движение мыши до ближайшего фиксированного тика: без затухания и clamp на событие,
            // иначе импульс зависит от FPS и числа событий в кадре.
            _mouseDelta += delta;
        }

        GetViewport()?.SetInputAsHandled();
        return true;
    }

    /// <summary>Можно ли сейчас вращать камеру мышью (полёт/поверхность без модалок).</summary>
    private bool FlightPointerLookAllowed()
    {
        if (_leaving || _interiorOpen || _dockedHubOpen || _netDisconnected || _pauseOpen || _photoOpen
            || _outsidePhotoOpen || _summaryOpen || _onboardingExpanded || AnyModalOpen() || !Controls.AppFocused)
        {
            return false;
        }

        // SurfaceWalking — состояние внутри Flight; ShipInterior/PhotoMode — отдельные контексты.
        return Controls.Current == InputContext.Flight;
    }

    private void HandleCommands(double delta)
    {
        if (DiaryOpen || (_questJournal is not null && _questJournal.IsOpen))
        {
            return;
        }

        if (_inventoryPanel.IsOpen)
        {
            return;
        }

        if (_netDisconnected || (_crewOverlay is { } crewOverlay && (crewOverlay.ChatOpen || crewOverlay.DisconnectModalVisible)))
        {
            return;
        }

        if (_summaryOpen)
        {
            if (!_nextRunRequested && Controls.PressedOnce(InputAction.UiRetryNextRun))
            {
                if (_netMode == NetSessionMode.Client)
                {
                    // NextRun — host-only в сетевом слое: клиент ждёт, пока хост запустит новый рейс.
                    ShowMessage("ЖДЁМ ХОСТА: НОВЫЙ РЕЙС ЗАПУСКАЕТ ТОЛЬКО ХОСТ");
                }
                else
                {
                    _nextRunRequested = true;
                    SendCommand(new NextRunCommand(1, _commandSequence++));
                }
            }

            return;
        }

        if (_paletteOpen)
        {
            HandlePaletteCommands();
            return;
        }

        if (_missionOpen)
        {
            HandleMissionBoardCommands(delta);
            return;
        }

        if (_marketOpen)
        {
            HandleMarketCommands();
            return;
        }

        if (_universeMapOpen || _visitedPlacesOpen)
        {
            // Карта мироздания/посещённые места — верхний слой: они сами читают ввод и просят
            // закрыться сигналом. Проверка обязана стоять выше `_mapOpen`: иначе Esc/Tab уходили бы
            // в скрытую под ними карту системы, она снимала бы контекст FlightModal и после серии
            // открытий ввод «залипал» (Esc закрывал сразу два слоя).
            return;
        }

        if (_mapOpen)
        {
            HandleMapCommands();
            return;
        }

        if (_guideOpen)
        {
            HandleGuideCommands();
            return;
        }

        if (_computerOpen)
        {
            HandleComputerCommands();
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot;
        LandingPhase phase = latest?.Landing.Phase ?? LandingPhase.None;
        bool destroyed = latest?.Destroyed ?? false;
        bool landingActive = phase != LandingPhase.None;

        if (Controls.PressedOnce(InputAction.Inventory)
            || (_surfaceWalking && Controls.LastDevice != InputDeviceKind.KeyboardMouse
                && Controls.PressedOnce(InputAction.FlightSupercruise)))
        {
            OpenInventory();
            return;
        }

        if (Controls.PressedOnce(InputAction.Diary))
        {
            OpenDiaryPanel();
            return;
        }

        if (_crewOverlay is not null
            && !_surfaceWalking && !ShipInteriorOpen && !_dockedHubOpen
            && Controls.PressedOnce(InputAction.FlightChat))
        {
            // Чат: отпускаем залипшие оси, открываем поле ввода (контекст FlightModal блокирует полёт).
            ReleaseFlightControls();
            _crewOverlay.OpenChat();
            return;
        }

        if (Controls.PressedOnce(InputAction.PaletteOpen))
        {
            OpenPalette();
            return;
        }

        if (Controls.PressedOnce(InputAction.FlightComputer))
        {
            OpenComputerPanel(latest);
            return;
        }

        if (Controls.PressedOnce(InputAction.FlightGuide))
        {
            // Клавиша путеводителя — переключатель: открытие/закрытие решает ToggleGuidePanel,
            // чтобы «двойной тап» не открывал панель повторно со сбросом прокрутки и фокуса.
            ToggleGuidePanel();
            return;
        }

        if (destroyed)
        {
            // Разрушенный корабль не управляется; доступны только Esc/C/H/палитра.
            return;
        }

        if (_surfaceWalking)
        {
            HandleSurfaceCommands(latest);
            return;
        }

        // Вид корабля (Z/Share): кабина/снаружи. В посадке и доке внешняя камера недоступна.
        HandleFlightViewInput(latest, landingActive);

        if (!landingActive && Controls.PressedOnce(InputAction.MapToggle))
        {
            OpenMapPanel(latest);
            return;
        }

        if (Controls.PressedOnce(InputAction.FlightLand))
        {
            HandleLandingKey(latest, phase);
        }

        if (landingActive)
        {
            // В посадке/взлёте/на поверхности T/G/X не меняют состояние. На поверхности:
            // E / контекстная кнопка геймпада — выйти из корабля; на геймпаде X — взлёт
            // (на клавиатуре взлёт уже обработан выше по F). В ранней фазе захода контекстная
            // кнопка геймпада отменяет заход (как повторный F).
            if (phase == LandingPhase.Landed)
            {
                bool interact = Controls.PressedOnce(InputAction.UiInteract)
                    || Controls.PressedOnce(InputAction.FlightContext);
                if (interact)
                {
                    SendExpeditionAction(ExpeditionAction.ExitShip);
                    return;
                }

                if (Controls.LastDevice != InputDeviceKind.KeyboardMouse
                    && Controls.PressedOnce(InputAction.FlightSupercruise))
                {
                    HandleLandingKey(latest, phase);
                    return;
                }
            }
            else if (phase == LandingPhase.Descent && Controls.PressedOnce(InputAction.FlightContext))
            {
                HandleLandingKey(latest, phase);
            }

            // На поверхности рынок доступен, только если корабль состыкован со станцией (обычно нет).
            if (phase == LandingPhase.Landed && Controls.PressedOnce(InputAction.FlightMarket) && (latest?.DockedStation ?? false))
            {
                OpenMarketPanel();
            }

            return;
        }

        if (Controls.PressedOnce(InputAction.FlightTargetNext))
        {
            CycleTarget(1);
        }

        if (Controls.PressedOnce(InputAction.FlightTargetPrev))
        {
            CycleTarget(-1);
        }

        if (Controls.PressedOnce(InputAction.FlightDock))
        {
            HandleStationDockKey(latest);
        }

        if (Controls.PressedOnce(InputAction.FlightSupercruise))
        {
            HandleSupercruiseKey(latest);
        }

        if (Controls.PressedOnce(InputAction.FlightAutonav))
        {
            HandleAutoNavigateKey(latest);
        }

        if (Controls.PressedOnce(InputAction.FlightCascade))
        {
            HandleCascadeKey(latest);
        }

        if (Controls.PressedOnce(InputAction.FlightContext))
        {
            HandleFlightContextKey(latest, phase);
        }

        if (Controls.PressedOnce(InputAction.UiInteract) && (latest?.DockedStation ?? false))
        {
            // Клавиатура E и геймпад A (контекст) на пристыкованной станции открывают хаб.
            OpenDockedHub(latest!);
            return;
        }

        if (Controls.PressedOnce(InputAction.FlightBoard))
        {
            if (latest?.DockedStation ?? false)
            {
                OpenMissionPanel(latest);
                return;
            }

            ShowMessage("ДОСКА КОНТРАКТОВ: СОСТЫКУЙТЕСЬ СО СТАНЦИЕЙ (G)");
            _runHud.PushLocalToast(
                NoticeKind.Warning,
                "Доска контрактов доступна только на станции. Состыкуйтесь (G).");
        }

        // Заправка: команда уходит в ядро всегда, а ядро отвечает уведомлением (не на станции,
        // бак полон, не хватает кредитов) — молчаливых отказов нет.
        if (Controls.PressedOnce(InputAction.FlightRefuel))
        {
            SendCommand(new RefuelCommand(1, _commandSequence++));
        }

        if (Controls.PressedOnce(InputAction.FlightMarket) && (latest?.DockedStation ?? false))
        {
            OpenMarketPanel();
        }
    }

    private void OpenMissionPanel(SimulationSnapshot latest)
    {
        ReleaseFlightControls();
        _missionOpen = true;
        _missionPanel.Selected = 0;
        _missionPanel.Snapshot = latest;
        _missionPanel.Model = _model;
        _missionPanel.AbandonHoldProgress = 0f;
        _missionPanel.Visible = true;
        _hudLayer.MoveChild(_missionPanel, _hudLayer.GetChildCount() - 1);
        _abandonHold.Reset();
        Controls.Push(InputContext.FlightModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void CloseMissionPanel(bool playSound = true)
    {
        if (!_missionOpen)
        {
            return;
        }

        _missionOpen = false;
        _missionPanel.Visible = false;
        _missionPanel.AbandonHoldProgress = 0f;
        _abandonHold.Reset();
        Controls.Pop(InputContext.FlightModal);
        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }
    }

    private void HandleMissionBoardCommands(double delta)
    {
        if (Controls.PressedOnce(InputAction.FlightBoard) || Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseMissionPanel();
            return;
        }

        // C8: из доски контрактов сразу к рынку с предвыбранным товаром «Снабжения».
        // M / View — на всех устройствах; B — только на клавиатуре (на геймпаде A занята приёмом контракта).
        bool marketShortcut = Controls.PressedOnce(InputAction.FlightMarket)
            || (Controls.LastDevice == InputDeviceKind.KeyboardMouse && Controls.PressedOnce(InputAction.MarketBuy));
        if (marketShortcut)
        {
            OpenMarketFromBoard();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            int count = LatestSnapshot?.MissionOffers.Count ?? 0;
            _missionPanel.Selected = Math.Clamp(_missionPanel.Selected - 1, 0, Math.Max(0, count - 1));
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            int count = LatestSnapshot?.MissionOffers.Count ?? 0;
            _missionPanel.Selected = Math.Clamp(_missionPanel.Selected + 1, 0, Math.Max(0, count - 1));
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            SimulationSnapshot? board = LatestSnapshot;
            if (board is not null
                && _missionPanel.Selected >= 0
                && _missionPanel.Selected < board.MissionOffers.Count)
            {
                // В команду передаётся абсолютный OfferIndex с доски, а не индекс слота.
                int offerIndex = board.MissionOffers[_missionPanel.Selected].OfferIndex;
                SendCommand(new AcceptMissionCommand(1, _commandSequence++, offerIndex));
                AudioDirector.PlayUi(UiCue.Confirm);
            }

            return;
        }

        bool hasActive = LatestSnapshot?.Mission is not null;
        bool abandonPressed = hasActive && Controls.IsPressed(InputAction.MissionAbandon);
        if (Controls.Settings.HoldToConfirm)
        {
            if (_abandonHold.Advance(delta, abandonPressed, InputTuning.HoldSeconds))
            {
                SendCommand(new AbandonMissionCommand(1, _commandSequence++));
                _abandonHold.Reset();
                _missionPanel.AbandonHoldProgress = 0f;
                Controls.Vibrate(0.4f, 0.3f, 0.15f);
                AudioDirector.PlayUi(UiCue.Denied);
            }
            else
            {
                _missionPanel.AbandonHoldProgress = abandonPressed
                    ? (float)_abandonHold.Progress01(InputTuning.HoldSeconds)
                    : 0f;
            }
        }
        else
        {
            _abandonHold.Reset();
            _missionPanel.AbandonHoldProgress = 0f;
            if (hasActive && Controls.PressedOnce(InputAction.MissionAbandon))
            {
                SendCommand(new AbandonMissionCommand(1, _commandSequence++));
            }
        }
    }

    private void OpenMarketFromBoard()
    {
        SimulationSnapshot? board = LatestSnapshot;
        if (board is null || !board.DockedStation)
        {
            CloseMissionPanel();
            return;
        }

        int commodityId = _missionPanel.MarketShortcutCommodityId(board);
        CloseMissionPanel(playSound: false);
        OpenMarketPanel(commodityId);
    }

    private void OpenMarketPanel(int commodityId = -1)
    {
        ReleaseFlightControls();
        _marketOpen = true;
        _marketPanel.Snapshot = LatestSnapshot;
        _marketPanel.PrepareForOpen(commodityId);
        _marketPanel.Visible = true;
        _hudLayer.MoveChild(_marketPanel, _hudLayer.GetChildCount() - 1);
        Controls.Push(InputContext.FlightModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void CloseMarketPanel()
    {
        if (!_marketOpen)
        {
            return;
        }

        _marketOpen = false;
        _marketPanel.Selected = 0;
        _marketPanel.Visible = false;
        Controls.Pop(InputContext.FlightModal);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void HandleMarketCommands()
    {
        if (Controls.PressedOnce(InputAction.FlightMarket) || Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.UiPause))
        {
            CloseMarketPanel();
            return;
        }

        // Количество: ←/→, A/D (ui_left/ui_right) или Q/E; на геймпаде D-pad/стик влево-вправо.
        if (Controls.PressedOnce(InputAction.UiLeft) || Controls.PressedOnce(InputAction.FlightYawLeft))
        {
            _marketPanel.CycleQuantity(-1);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiRight) || Controls.PressedOnce(InputAction.FlightYawRight))
        {
            _marketPanel.CycleQuantity(1);
            return;
        }

        // Сортировка/фильтр: F (клавиатура) или Tab/Shift+Tab, на геймпаде RB/LB.
        if (Controls.PressedOnce(InputAction.FlightLand) || Controls.PressedOnce(InputAction.UiTabNext))
        {
            _marketPanel.CycleSort(1);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiTabPrev))
        {
            _marketPanel.CycleSort(-1);
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            _marketPanel.MoveSelection(-1);
        }
        else if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _marketPanel.MoveSelection(1);
        }
        else if (Controls.PressedOnce(InputAction.MarketBuy))
        {
            _marketPanel.Snapshot = LatestSnapshot;
            SendCommand(new BuyCommodityCommand(1, _commandSequence++, _marketPanel.Selected, _marketPanel.BuyQuantityForCommand()));
        }
        else if (Controls.PressedOnce(InputAction.MarketSell))
        {
            _marketPanel.Snapshot = LatestSnapshot;
            SendCommand(new SellCommodityCommand(1, _commandSequence++, _marketPanel.Selected, _marketPanel.SellQuantityForCommand()));
        }
    }

    private void OpenMapPanel(SimulationSnapshot? latest)
    {
        ReleaseFlightControls();
        _mapOpen = true;
        _mapOverlay.Snapshot = latest;
        _mapOverlay.Model = _model;
        _mapOverlay.SelectedBody = latest?.TargetBodyIndex ?? 0;
        _mapOverlay.ClearSpecialSelection();
        _mapOverlay.ClampSelection();
        SyncPlanemoMap();
        // Каждый вход в карту — «вся система целиком»: зум/панорама и наведение прошлого
        // открытия не должны переезжать в новый цикл.
        _mapOverlay.ResetView();
        ResetCuriosityMapKeyState();
        _mapOverlay.Visible = true;
        _hudLayer.MoveChild(_mapOverlay, _hudLayer.GetChildCount() - 1);
        Controls.Push(InputContext.FlightModal);
        // Tab/Enter/Esc, которыми карту открыли, не должны сработать в ней же на следующем кадре.
        Controls.RequireRelease(InputAction.MapToggle);
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.MapSetTarget);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    /// <summary>
    /// Закрывает карту: панель скрывается, контекст снимается, мышь возвращается полёту.
    /// Действия «выхода» ставятся в release-гейт, поэтому повторные циклы Tab/Esc не оставляют
    /// ни открытых панелей, ни залипшего захвата/нажатий.
    /// </summary>
    private void CloseMapPanel()
    {
        if (!_mapOpen)
        {
            return;
        }

        _mapOpen = false;
        _mapOverlay.Visible = false;
        _mapOverlay.ResetPointerState();
        Controls.Pop(InputContext.FlightModal);
        Controls.RequireRelease(InputAction.MapToggle);
        Controls.RequireRelease(InputAction.UiConfirm);
        Controls.RequireRelease(InputAction.MapSetTarget);
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void HandleMapCommands()
    {
        // Мышиные запросы снимаются один раз: иначе плашка/двойной клик сработают повторно.
        bool pointerClose = _mapOverlay.TryConsumeClose();
        bool pointerConfirm = _mapOverlay.TryConsumeConfirm();
        bool pointerLayer = _mapOverlay.TryConsumeUniverseLayer();

        SystemMapIntent intent = SystemMapInputModel.Resolve(new SystemMapInputState(
            KeyboardTab: Controls.PressedOnce(InputAction.MapToggle)
                && Controls.LastDevice == InputDeviceKind.KeyboardMouse,
            ShiftTab: Controls.PressedOnce(InputAction.UiTabPrev),
            Back: Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause),
            Confirm: Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.MapSetTarget),
            PointerClose: pointerClose,
            PointerConfirm: pointerConfirm));

        switch (intent)
        {
            case SystemMapIntent.CloseMap:
                CloseMapPanel();
                return;

            case SystemMapIntent.OpenUniverseLayer:
                // Tab — тумблер карты, Shift+Tab (или плашка «мироздание ›» мышью) — слой вселенной.
                if (OpenUniverseMap())
                {
                    return;
                }

                AudioDirector.PlayUi(UiCue.Denied);
                return;

            case SystemMapIntent.ConfirmTarget:
                ConfirmMapTarget();
                return;
        }

        if (pointerLayer && OpenUniverseMap())
        {
            return;
        }

        HandleCuriosityMapFilterKey();

        // Мышь и клавиатура двигают один и тот же выбор: стрелки/WASD — слот ±1.
        if (Controls.RepeatPressed(InputAction.UiUp) || Controls.RepeatPressed(InputAction.UiLeft))
        {
            _mapOverlay.SelectNext(-1);
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown) || Controls.RepeatPressed(InputAction.UiRight))
        {
            _mapOverlay.SelectNext(1);
        }
    }

    /// <summary>
    /// Назначает целью выбранное на карте тело/станцию. Для диковинки-аномалии целью становится
    /// планета-хозяин, для космического объекта цель не меняется (контракт TargetBodyIndex цел).
    /// </summary>
    private void ConfirmMapTarget()
    {
        CuriosityInstance? selectedCuriosity = _mapOverlay.SelectedCuriosity;
        if (selectedCuriosity is not null)
        {
            if (selectedCuriosity.Kind == CuriosityKind.PlanetAnomaly
                && selectedCuriosity.HostBodyIndex >= 0
                && selectedCuriosity.HostBodyIndex < _model.BodyCount)
            {
                SendCommand(new SetTargetCommand(1, _commandSequence++, selectedCuriosity.HostBodyIndex));
                AudioDirector.PlayUi(UiCue.Confirm);
            }
            else
            {
                AudioDirector.PlayUi(UiCue.Click, -6f);
            }

            return;
        }

        if (_mapOverlay.SelectedBody >= 0 || _mapOverlay.SelectedBody == WorldSimulation.StationTargetIndex)
        {
            SendCommand(new SetTargetCommand(1, _commandSequence++, _mapOverlay.SelectedBody));
            AudioDirector.PlayUi(UiCue.Confirm);
        }
    }

    /// <summary>
    /// Поднимает карту мироздания поверх карты системы (Shift+Tab или плашка «мироздание ›»).
    /// Возвращает <see langword="false"/>, если панель недоступна — тогда карта системы
    /// продолжает работать как раньше.
    /// </summary>
    /// <remarks>
    /// Карта мироздания — модалка: она поднимает <see cref="InputContext.FlightModal"/>, если верхний
    /// слой ниже (открытие из полёта). Когда карту системы уже держит этот контекст, второй слой не
    /// добавляется (<see cref="Controls.Push"/> возвращает <see langword="false"/>), и при закрытии
    /// снимается ровно один — стек управлений не растёт и не «залипает» после серий открытий.
    /// </remarks>
    private bool OpenUniverseMap()
    {
        if (_universeMap is null || _universeMapOpen)
        {
            return false;
        }

        _universeMapOpen = true;
        _mapOverlay.Visible = false;
        OpenUniverseMapWithContext();
        _universeMapPushedModal = Controls.Push(InputContext.FlightModal);
        _hudLayer.MoveChild(_universeMap, _hudLayer.GetChildCount() - 1);
        // Shift+Tab, которым подняли слой, не должен в том же кадре сработать как фильтр
        // уже внутри карты мироздания.
        Controls.RequireRelease(InputAction.UiTabPrev);
        Controls.RequireRelease(InputAction.UiTabNext);
        AudioDirector.PlayUi(UiCue.PanelOpen);
        return true;
    }

    /// <summary>Снимает модальный контекст карты мироздания, если именно она его подняла.</summary>
    private void ReleaseUniverseMapModal()
    {
        if (!_universeMapPushedModal)
        {
            return;
        }

        _universeMapPushedModal = false;
        Controls.Pop(InputContext.FlightModal);
    }

    /// <summary>Закрывает карту мироздания: возврат в карту системы, если она была открыта, иначе в полёт.</summary>
    private void OnUniverseMapCloseRequested()
    {
        if (!_universeMapOpen)
        {
            return;
        }

        _universeMapOpen = false;
        _universeMap?.Close();
        ReleaseUniverseMapModal();
        if (_mapOpen)
        {
            _mapOverlay.ResetPointerState();
            _mapOverlay.Visible = true;
        }

        // Тот же Esc/крестовина не должен в том же кадре закрыть и карту системы.
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void OpenGuidePanel()
    {
        if (_guideOpen)
        {
            // Панель уже открыта: повторный Open() сбросил бы раздел, фокус и прокрутку статьи.
            return;
        }

        ReleaseFlightControls();
        _guideOpen = true;
        if (_guideModal.Open(panelOpen: false) == ModalContextRequest.Push)
        {
            Controls.Push(InputContext.GuideModal);
        }

        _guidePanel.Open();
        // Путеводитель из полёта — модалка: поднимаем его над чатом/сетевой панелью и HUD-эффектами.
        _hudLayer.MoveChild(_guidePanel, _hudLayer.GetChildCount() - 1);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void CloseGuidePanel()
    {
        // Защитная пауза ставится и при закрытии «в обход» клавиши (Esc, палитра, правый клик):
        // следующее нажатие H/F1 в том же окне перехода не должно открыть панель заново.
        bool wasOpen = _guideOpen;
        _guideOpen = false;
        _guidePanel.Close();
        if (_guideModal.Close(_netClock, wasOpen) == ModalContextRequest.Pop)
        {
            Controls.Pop(InputContext.GuideModal);
        }

        if (wasOpen)
        {
            AudioDirector.PlayUi(UiCue.PanelClose);
        }
    }

    /// <summary>
    /// Переключает путеводитель по H/F1: открывает закрытую панель и закрывает открытую.
    /// </summary>
    /// <remarks>
    /// Пока идёт портальный переход закрытия, нажатие игнорируется: иначе хост снова вызвал бы
    /// <see cref="OpenGuidePanel"/>, и панель «переоткрылась» бы со сбросом навигации вместо закрытия.
    /// </remarks>
    private void ToggleGuidePanel()
    {
        switch (_guideModal.Toggle(_netClock, _guideOpen))
        {
            case ModalContextRequest.Pop:
                CloseGuidePanel();
                break;

            case ModalContextRequest.Push:
                OpenGuidePanel();
                break;
        }
    }

    private void HandleGuideCommands()
    {
        bool guideKey = Controls.PressedOnce(InputAction.FlightGuide)
            || (Controls.PressedOnce(InputAction.GuideToggle) && Controls.LastDevice != InputDeviceKind.KeyboardMouse);
        bool keyboardBack = Controls.PressedOnce(InputAction.UiBack)
            && Controls.LastDevice == InputDeviceKind.KeyboardMouse;
        if (guideKey)
        {
            // Та же клавиша, что открыла путеводитель, его и закрывает (без повторного открытия).
            ToggleGuidePanel();
            return;
        }

        if (Controls.PressedOnce(InputAction.PaletteOpen) || keyboardBack)
        {
            CloseGuidePanel();
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack))
        {
            if (!_guidePanel.HandleAction(InputAction.UiBack))
            {
                CloseGuidePanel();
            }

            return;
        }

        if (Controls.PressedOnce(InputAction.UiPause))
        {
            CloseGuidePanel();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            _guidePanel.HandleAction(InputAction.UiDown);
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiUp))
        {
            _guidePanel.HandleAction(InputAction.UiUp);
            return;
        }

        foreach (InputAction action in GuideActions)
        {
            if (Controls.PressedOnce(action))
            {
                _guidePanel.HandleAction(action);
                return;
            }
        }
    }

    private void OpenComputerPanel(SimulationSnapshot? latest)
    {
        ReleaseFlightControls();
        _computerOpen = true;
        _computerTyping = false;
        _computerPanel.SelectedProgram = 0;
        _computerPanel.Snapshot = latest;
        _computerPanel.Visible = true;
        _hudLayer.MoveChild(_computerPanel, _hudLayer.GetChildCount() - 1);
        Controls.Push(InputContext.FlightModal);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void CloseComputerPanel()
    {
        if (!_computerOpen)
        {
            return;
        }

        _computerOpen = false;
        _computerTyping = false;
        _computerPanel.Visible = false;
        Controls.Pop(InputContext.FlightModal);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void HandleComputerCommands()
    {
        if (Controls.PressedOnce(InputAction.Diary))
        {
            OpenDiaryPanel();
            return;
        }

        if (Controls.PressedOnce(InputAction.FlightComputer) || Controls.PressedOnce(InputAction.UiBack)
            || Controls.PressedOnce(InputAction.UiPause))
        {
            if (_computerTyping)
            {
                // Первый Esc выходит из строки ввода, второй — закрывает панель.
                _computerTyping = false;
                return;
            }

            CloseComputerPanel();
            return;
        }

        if (_computerTyping)
        {
            // Печатные клавиши уже ушли в терминал; горячие клавиши панели не перехватываем.
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiLeft) || Controls.PressedOnce(InputAction.UiTabPrev))
        {
            _computerPanel.SelectedProgram =
                (_computerPanel.SelectedProgram + Archi16Programs.Count - 1) % Archi16Programs.Count;
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiRight) || Controls.PressedOnce(InputAction.UiTabNext))
        {
            _computerPanel.SelectedProgram = (_computerPanel.SelectedProgram + 1) % Archi16Programs.Count;
            return;
        }

        if (Controls.PressedOnce(InputAction.ComputerLoad1))
        {
            LoadComputerProgram(0);
            return;
        }

        if (Controls.PressedOnce(InputAction.ComputerLoad2))
        {
            LoadComputerProgram(1);
            return;
        }

        if (Controls.PressedOnce(InputAction.ComputerLoad3))
        {
            LoadComputerProgram(2);
            return;
        }

        if (Controls.PressedOnce(InputAction.ComputerLoad4))
        {
            LoadComputerProgram(3);
            return;
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            LoadComputerProgram(_computerPanel.SelectedProgram);
            return;
        }

        if (Controls.PressedOnce(InputAction.ComputerRun))
        {
            SendCommand(new ComputerRunCommand(1, _commandSequence++));
        }
        else if (Controls.PressedOnce(InputAction.ComputerStop))
        {
            SendCommand(new ComputerStopCommand(1, _commandSequence++));
        }
    }

    private void LoadComputerProgram(int index)
    {
        _computerPanel.SelectedProgram = Math.Clamp(index, 0, Archi16Programs.Count - 1);
        SendCommand(new ComputerLoadCommand(1, _commandSequence++, _computerPanel.SelectedProgram));
    }

    private void OpenPalette()
    {
        SimulationSnapshot? latest = LatestSnapshot;
        var state = new PaletteState(
            DockedStation: latest?.DockedStation ?? false,
            LandingPhase: latest?.Landing.Phase ?? LandingPhase.None,
            Destroyed: latest?.Destroyed ?? false,
            HasStation: _model.HasStation,
            AutoNavActive: latest?.AutoNav.Active ?? false,
            CascadePhase: latest?.CascadeDrive.Phase ?? CascadeDrivePhase.Idle,
            HasTarget: latest is not null && (latest.TargetBodyIndex >= 0 || latest.TargetBodyIndex == WorldSimulation.StationTargetIndex),
            Mode: CurrentFlightMode);
        ReleaseFlightControls();
        _paletteOpen = true;
        _palettePanel.Entries = PaletteModel.Build(state);
        _palettePanel.Selected = 0;
        _palettePanel.Visible = true;
        _hudLayer.MoveChild(_palettePanel, _hudLayer.GetChildCount() - 1);
        Controls.Push(InputContext.Palette);
        AudioDirector.PlayUi(UiCue.PanelOpen);
    }

    private void ClosePalette()
    {
        if (!_paletteOpen)
        {
            return;
        }

        _paletteOpen = false;
        _palettePanel.Visible = false;
        Controls.Pop(InputContext.Palette);
        AudioDirector.PlayUi(UiCue.PanelClose);
    }

    private void HandlePaletteCommands()
    {
        if (Controls.PressedOnce(InputAction.UiBack) || Controls.PressedOnce(InputAction.UiPause))
        {
            ClosePalette();
            return;
        }

        int count = _palettePanel.Entries.Count;
        if (count > 0)
        {
            if (Controls.RepeatPressed(InputAction.UiUp))
            {
                _palettePanel.Selected = (_palettePanel.Selected - 1 + count) % count;
                return;
            }

            if (Controls.RepeatPressed(InputAction.UiDown))
            {
                _palettePanel.Selected = (_palettePanel.Selected + 1) % count;
                return;
            }
        }

        if (Controls.PressedOnce(InputAction.UiConfirm))
        {
            if (count == 0)
            {
                ClosePalette();
                return;
            }

            PaletteEntry entry = _palettePanel.Entries[Math.Clamp(_palettePanel.Selected, 0, count - 1)];
            if (!entry.Enabled)
            {
                AudioDirector.PlayUi(UiCue.Denied);
                Controls.Vibrate(0.2f, 0.0f, 0.08f);
                return;
            }

            ExecutePaletteCommand(entry.Command);
        }
    }

    private void ExecutePaletteCommand(PaletteCommand command)
    {
        ClosePalette();
        if (command == PaletteCommand.Close)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot;
        LandingPhase phase = latest?.Landing.Phase ?? LandingPhase.None;
        bool landingActive = phase != LandingPhase.None;
        switch (command)
        {
            case PaletteCommand.Market:
                if (latest?.DockedStation ?? false)
                {
                    OpenMarketPanel();
                }

                break;

            case PaletteCommand.Board:
                if (latest is not null && latest.DockedStation)
                {
                    OpenMissionPanel(latest);
                }

                break;

            case PaletteCommand.Refuel:
                SendCommand(new RefuelCommand(1, _commandSequence++));
                break;

            case PaletteCommand.Computer:
                OpenComputerPanel(latest);
                break;

            case PaletteCommand.Inventory:
                OpenInventory();
                break;

            case PaletteCommand.Guide:
                OpenGuidePanel();
                break;

            case PaletteCommand.Map:
                if (!landingActive)
                {
                    OpenMapPanel(latest);
                }

                break;

            case PaletteCommand.AutoNav:
                HandleAutoNavigateKey(latest);
                break;

            case PaletteCommand.Cascade:
                HandleCascadeKey(latest);
                break;

            case PaletteCommand.LandTakeoff:
                HandleLandingKey(latest, phase);
                break;

            case PaletteCommand.Dock:
                if (!landingActive)
                {
                    HandleStationDockKey(latest);
                }

                break;

            case PaletteCommand.LeaveStation:
                if (latest is not null && latest.DockedStation)
                {
                    OpenDockedHub(latest);
                }

                break;

            case PaletteCommand.Close:
            default:
                break;
        }
    }

    private void HandleFlightContextKey(SimulationSnapshot? latest, LandingPhase phase)
    {
        if (latest is null || latest.Destroyed)
        {
            return;
        }

        if (phase == LandingPhase.Landed)
        {
            SendExpeditionAction(ExpeditionAction.ExitShip);
            return;
        }

        if (phase == LandingPhase.Descent)
        {
            HandleLandingKey(latest, phase);
            return;
        }

        if (phase == LandingPhase.Takeoff)
        {
            return;
        }

        // Станция рядом приоритетнее посадки на планету-хозяина: в зоне захвата — стыковка,
        // в расширенном радиусе ClassicElite — авто-доводка (G), иначе обычная посадка/цель.
        if (_model.HasStation)
        {
            double stationDistance = _model.DistanceToStation(latest.Position, latest.SimTime);
            if (stationDistance <= _model.StationCaptureRadius)
            {
                HandleStationDockKey(latest);
                return;
            }

            if (CurrentFlightMode == FlightMode.EliteAligned && stationDistance <= StationDockAssistRadius)
            {
                HandleStationDockKey(latest);
                return;
            }
        }

        if (HasLandingCandidate(latest))
        {
            HandleLandingKey(latest, phase);
            return;
        }

        ShowMessage("НЕТ ЦЕЛИ В КОРИДОРЕ ПОСАДКИ · СТАНЦИЯ ВНЕ ЗОНЫ СТЫКОВКИ");
        Controls.Vibrate(0.2f, 0.0f, 0.08f);
    }

    private bool HasLandingCandidate(SimulationSnapshot latest)
    {
        if (latest.DockedStation || latest.Supercruise)
        {
            return false;
        }

        if (latest.TargetBodyIndex >= 0 && latest.TargetBodyIndex < _model.BodyCount)
        {
            SystemBody targetBody = _model.Body(latest.TargetBodyIndex);
            if (targetBody.Planet.Type != PlanetType.GasGiant)
            {
                double targetDistance = _model.DistanceToBody(latest.TargetBodyIndex, latest.Position, latest.SimTime);
                if (targetDistance <= _model.LandingApproachRadius(latest.TargetBodyIndex))
                {
                    return true;
                }
            }
        }

        for (int i = 0; i < _model.BodyCount; i++)
        {
            if (_model.Body(i).Planet.Type == PlanetType.GasGiant)
            {
                continue;
            }

            if (_model.DistanceToBody(i, latest.Position, latest.SimTime) <= _model.LandingApproachRadius(i))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Показывает короткое сообщение в строке цели (отказ команды, подсказка).</summary>
    private void ShowMessage(string text)
    {
        _message = text;
        _messageTimer = TransientMessageSeconds;
    }

    /// <summary>
    /// Клавиша F: на поверхности — взлёт (<see cref="TakeOffCommand"/>), в обычном полёте — заход
    /// на посадку (<see cref="DockCommand"/>) на цель (или ближайшую твёрдую планету в коридоре 40R).
    /// </summary>
    private void HandleLandingKey(SimulationSnapshot? latest, LandingPhase phase)
    {
        if (latest is null)
        {
            return;
        }

        if (phase == LandingPhase.Descent)
        {
            if (LandingPresentation.IsCancellable(phase, latest.Landing.Progress))
            {
                ReleaseFlightControls();
                SendCommand(new DockCommand(1, _commandSequence++));
            }
            else
            {
                ShowMessage("ТОЧКА НЕВОЗВРАТА: ПОСАДКА ПРОДОЛЖАЕТСЯ");
            }

            return;
        }

        if (phase == LandingPhase.Takeoff)
        {
            return;
        }

        if (phase == LandingPhase.Landed)
        {
            if (latest.Fuel + 1e-9 < LandingProfile.TakeoffFuelCost)
            {
                ShowMessage($"ВЗЛЁТ НЕВОЗМОЖЕН: НУЖНО ≥ {LandingProfile.TakeoffFuelCost.ToString("0.0", CultureInfo.InvariantCulture)} ТОПЛИВА");
                return;
            }

            ReleaseFlightControls();
            SendCommand(new TakeOffCommand(1, _commandSequence++));
            return;
        }

        if (latest.Destroyed)
        {
            return;
        }

        if (latest.DockedStation)
        {
            ShowMessage("СНАЧАЛА ОТОЙДИТЕ ОТ СТАНЦИИ (Shift)");
            return;
        }

        if (latest.Supercruise)
        {
            ShowMessage("СНИЗЬТЕСЬ ИЗ СУПЕРКРУИЗА (X)");
            return;
        }

        // Планета-сирота: находка заявляется там же в мире, без отдельной сцены и телепорта.
        if (TryClaimPlanemo(latest))
        {
            return;
        }

        int candidate = -1;
        bool targetIsLandable = false;
        double targetApproach = 0.0;
        if (latest.TargetBodyIndex >= 0 && latest.TargetBodyIndex < _model.BodyCount)
        {
            SystemBody targetBody = _model.Body(latest.TargetBodyIndex);
            targetApproach = _model.LandingApproachRadius(latest.TargetBodyIndex);
            if (targetBody.Planet.Type == PlanetType.GasGiant)
            {
                ShowMessage($"ПОСАДКА НЕВОЗМОЖНА: {targetBody.Planet.Name} — ГАЗОВЫЙ ГИГАНТ");
                return;
            }

            targetIsLandable = true;
            double targetDistance = _model.DistanceToBody(latest.TargetBodyIndex, latest.Position, latest.SimTime);
            if (targetDistance <= targetApproach)
            {
                candidate = latest.TargetBodyIndex;
            }
        }

        if (candidate < 0)
        {
            // Цель вне коридора 40R, но рядом может быть другая твёрдая планета — садимся на неё.
            double best = double.MaxValue;
            for (int i = 0; i < _model.BodyCount; i++)
            {
                if (_model.Body(i).Planet.Type == PlanetType.GasGiant)
                {
                    continue;
                }

                double distance = _model.DistanceToBody(i, latest.Position, latest.SimTime);
                if (distance <= _model.LandingApproachRadius(i) && distance < best)
                {
                    best = distance;
                    candidate = i;
                }
            }
        }

        if (candidate < 0)
        {
            if (targetIsLandable)
            {
                ShowMessage($"ПОДОЙДИТЕ БЛИЖЕ: КОРИДОР ПОСАДКИ {FlightScaleBands.FormatDistanceAu(targetApproach)}");
            }
            else
            {
                ShowMessage("ЦЕЛЬ НЕ ВЫБРАНА (T)");
            }

            return;
        }

        if (latest.Fuel + 1e-9 < LandingFuelReserve)
        {
            ShowMessage($"ПОСАДКА НЕВОЗМОЖНА: НУЖНО ≥ {LandingFuelReserve.ToString("0.0", CultureInfo.InvariantCulture)} ТОПЛИВА (ЗАПАС НА ВЗЛЁТ)");
            return;
        }

        ReleaseFlightControls();
        if (candidate != latest.TargetBodyIndex)
        {
            SendCommand(new SetTargetCommand(1, _commandSequence++, candidate));
        }

        SendCommand(new DockCommand(1, _commandSequence++));
    }

    /// <summary>Клавиша G: guided capture станции в зоне <see cref="StarSystemModel.StationCaptureRadius"/> (0.05 а.е.).</summary>
    private void HandleStationDockKey(SimulationSnapshot? latest)
    {
        if (latest is null || latest.Destroyed || !_model.HasStation)
        {
            return;
        }

        double distance = _model.DistanceToStation(latest.Position, latest.SimTime);
        if (distance > _model.StationCaptureRadius)
        {
            if (TryHandleStationDockAssistKey(latest))
            {
                return;
            }

            ShowMessage(
                $"СТАНЦИЯ ВНЕ ЗОНЫ СТЫКОВКИ: {FlightScaleBands.FormatDistanceAu(distance)} (≤ {FlightScaleBands.FormatDistanceAu(_model.StationCaptureRadius)} · авто-доводка до {FlightScaleBands.FormatDistanceAu(StationDockAssistRadius)})");
            return;
        }

        _stationDockAssistRequested = false;
        ReleaseFlightControls();
        if (!PassWantedDockGate(latest))
        {
            return;
        }

        SendCommand(new DockStationCommand(1, _commandSequence++));
    }

    /// <summary>
    /// Клавиша N: включает/выключает детерминированную автонавигацию к выбранной цели.
    /// Отказы и причины прерывания приходят уведомлениями ядра (<c>autonav-denied</c>/<c>autonav-aborted</c>).
    /// </summary>
    private void HandleAutoNavigateKey(SimulationSnapshot? latest)
    {
        if (latest is null || latest.Destroyed)
        {
            return;
        }

        bool engage = !latest.AutoNav.Active;
        SendCommand(new SetAutoNavigateCommand(1, _commandSequence++, engage));
    }

    /// <summary>
    /// Клавиша J: «Каскадёр». Во время зарядки отменяет её (<c>engage=false</c>), в транзите
    /// ничего не шлёт (отмена невозможна), иначе запускает зарядку (<c>engage=true</c>).
    /// </summary>
    private void HandleCascadeKey(SimulationSnapshot? latest)
    {
        if (latest is null || latest.Destroyed)
        {
            return;
        }

        CascadeDrivePhase phase = latest.CascadeDrive.Phase;
        if (phase == CascadeDrivePhase.Charging)
        {
            SendCommand(new SetCascadeDriveCommand(1, _commandSequence++, false));
            return;
        }

        if (phase is CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3)
        {
            ShowMessage("ТРАНЗИТ «КАСКАДЁРА»: ОТМЕНА НЕВОЗМОЖНА");
            return;
        }

        SendCommand(new SetCascadeDriveCommand(1, _commandSequence++, true));
    }

    /// <summary>Клавиша X: включает/выключает суперкруиз с проверкой условий ядра (без спама команд).</summary>
    private void HandleSupercruiseKey(SimulationSnapshot? latest)
    {
        if (latest is null || latest.Destroyed || latest.DockedStation || latest.DockedBodyIndex >= 0
            || latest.Landing.Phase != LandingPhase.None)
        {
            return;
        }

        if (latest.CascadeDrive.Phase is CascadeDrivePhase.Charging
            or CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3)
        {
            ShowMessage("«КАСКАДЁР» ЗАНЯТ: X НЕДОСТУПЕН");
            return;
        }

        bool engage = !latest.Supercruise;
        if (engage)
        {
            if (CurrentFlightMode != FlightMode.EliteAligned)
            {
                ShowMessage("СУПЕРКРУИЗ ДОСТУПЕН ТОЛЬКО В ClassicElite");
                return;
            }

            if (_model.SpeedLimitAt(latest.Position, latest.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
                < ShipPhysicsProfile.Default.MaxSpeed)
            {
                ShowMessage("СУПЕРКРУИЗ НЕДОСТУПЕН В ЗОНЕ ТЯГОТЕНИЯ");
                return;
            }

            if (latest.Fuel <= 0.0)
            {
                ShowMessage("НЕТ ТОПЛИВА");
                return;
            }
        }

        SendCommand(new SetSupercruiseCommand(1, _commandSequence++, engage));
    }

    /// <summary>Сбрасывает «залипшую» тягу/вращение при открытии модальной панели.</summary>
    private void ReleaseFlightControls()
    {
        SendCommand(new MoveCommand(1, _commandSequence++, 0.0, 0.0, 0.0));
        SendCommand(new RotateCommand(1, _commandSequence++, 0.0, 0.0, 0.0));
        _lastThrust = Vector3D.Zero;
        _lastRotation = Vector3D.Zero;
        _thrustLevel = 0.0;
        _strafeLevel = 0.0;
        _liftLevel = 0.0;
        _mouseRotation = Vector3D.Zero;
        _mouseDelta = Vector2.Zero;
    }

    /// <summary>
    /// Применяет накопленный за кадры ввод полёта на одном фиксированном тике: шлёт Rotate/Move
    /// ровно те значения, которые тик сейчас применит. Мышь затухает, тяга сглаживается по FixedDelta,
    /// поэтому импульс и рампа не зависят от FPS; при 0 тиков в кадре ввод не теряется.
    /// </summary>
    private void ApplyTickInput(double tickSeconds)
    {
        // Открыта панель помощи онбординга (F2): не крутим корабль и не шлём тягу, пока игрок читает.
        if (_onboardingExpanded)
        {
            return;
        }

        SimulationSnapshot? snapshot = LatestSnapshot;
        bool autoNavActive = snapshot?.AutoNav.Active ?? false;

        // Мышь работает как короткий импульс угловой скорости: после движения стик
        // возвращается в центр, поэтому корабль не «уезжает» сам по себе.
        double mouseScale = MouseSensitivity * Controls.Settings.MouseSensitivity;
        _mouseRotation = new Vector3D(
            Math.Clamp(_mouseRotation.X - (_mouseDelta.Y * mouseScale), -1.0, 1.0),
            Math.Clamp(_mouseRotation.Y + (_mouseDelta.X * mouseScale), -1.0, 1.0),
            0.0);
        _mouseDelta = Vector2.Zero;
        _mouseRotation *= Math.Exp(-10.0 * tickSeconds);
        if (_mouseRotation.Length < 0.002)
        {
            _mouseRotation = Vector3D.Zero;
        }

        Vector3D rotation = ReadRotation();
        bool hasManualRotation = rotation.X != 0.0 || rotation.Y != 0.0 || rotation.Z != 0.0;
        if (autoNavActive && !hasManualRotation)
        {
            // Затухающий хвост старого ввода не должен слать ненулевой RotateCommand и прерывать
            // автопилот «без причины»: пока игрок реально не вращает, UI молчит.
            _mouseRotation = Vector3D.Zero;
            _lastRotation = Vector3D.Zero;
        }
        else if (rotation.X != _lastRotation.X || rotation.Y != _lastRotation.Y || rotation.Z != _lastRotation.Z)
        {
            SendCommand(new RotateCommand(1, _commandSequence++, rotation.X, rotation.Y, rotation.Z));
            _lastRotation = rotation;
        }

        bool sixDof = CurrentFlightMode == FlightMode.Newtonian;
        double forwardRaw = Controls.Strength(InputAction.FlightThrustForward);
        double backRaw = Controls.Strength(InputAction.FlightThrustBack);
        double strafeRaw = sixDof ? ReadThrustAxis(InputAction.FlightStrafeLeft, InputAction.FlightStrafeRight) : 0.0;
        double liftRaw = sixDof ? ReadThrustAxis(InputAction.FlightLiftDown, InputAction.FlightLiftUp) : 0.0;
        bool hasManualThrust = Math.Abs(forwardRaw) > 1.0e-4 || Math.Abs(backRaw) > 1.0e-4
            || Math.Abs(strafeRaw) > 1.0e-4 || Math.Abs(liftRaw) > 1.0e-4;
        Vector3D thrust;
        if (autoNavActive && !hasManualThrust)
        {
            // Аналогично вращению: не шлём затухающую тягу, пока автопилот ведёт корабль.
            _thrustLevel = 0.0;
            _strafeLevel = 0.0;
            _liftLevel = 0.0;
            _lastThrust = Vector3D.Zero;
            return;
        }

        thrust = ComputeManualThrust(sixDof, snapshot, tickSeconds);
        if (thrust.X != _lastThrust.X || thrust.Y != _lastThrust.Y || thrust.Z != _lastThrust.Z)
        {
            SendCommand(new MoveCommand(1, _commandSequence++, thrust.X, thrust.Y, thrust.Z));
            _lastThrust = thrust;
        }
    }

    private static double ReadThrustAxis(InputAction negative, InputAction positive) =>
        FlightInputMath.MixAxis(Controls.FlightButton(negative), Controls.FlightButton(positive),
            Controls.FlightStick(negative, positive), Controls.Settings);

    private Vector3D ReadRotation()
    {
        FlightAxes axes = FlightInputMath.ComputeRotation(
            Controls.FlightButton(InputAction.FlightPitchUp),
            Controls.FlightButton(InputAction.FlightPitchDown),
            Controls.FlightButton(InputAction.FlightYawLeft),
            Controls.FlightButton(InputAction.FlightYawRight),
            Controls.FlightButton(InputAction.FlightRollLeft),
            Controls.FlightButton(InputAction.FlightRollRight),
            Controls.FlightStick(InputAction.FlightPitchDown, InputAction.FlightPitchUp),
            Controls.FlightStick(InputAction.FlightYawLeft, InputAction.FlightYawRight),
            Controls.FlightStick(InputAction.FlightRollLeft, InputAction.FlightRollRight),
            _mouseRotation.X,
            _mouseRotation.Y,
            Controls.Settings);
        return new Vector3D(axes.Pitch, axes.Yaw, axes.Roll);
    }

    private void CycleTarget(int direction)
    {
        int count = _model.BodyCount;
        bool hasStation = _model.HasStation;
        if (count == 0 && !hasStation)
        {
            return;
        }

        int selectable = count + (hasStation ? 1 : 0);
        int current = LatestSnapshot?.TargetBodyIndex ?? -1;
        int next;
        if (current == WorldSimulation.StationTargetIndex && hasStation)
        {
            // Станция — последнее звено цикла: после неё снова первая планета (или наоборот).
            int nextSlot = ((count + direction) % selectable + selectable) % selectable;
            next = nextSlot >= count ? WorldSimulation.StationTargetIndex : nextSlot;
        }
        else if (current < 0 || current >= count)
        {
            if (direction > 0)
            {
                next = count > 0 ? 0 : WorldSimulation.StationTargetIndex;
            }
            else
            {
                next = hasStation ? WorldSimulation.StationTargetIndex : Math.Max(0, count - 1);
            }
        }
        else
        {
            int nextSlot = ((current + direction) % selectable + selectable) % selectable;
            next = nextSlot >= count ? WorldSimulation.StationTargetIndex : nextSlot;
        }

        SendCommand(new SetTargetCommand(1, _commandSequence++, next));
        AudioDirector.PlayUi(UiCue.Click, -6f);
    }

    /// <summary>
    /// Выбирает полосу P с гистерезисом: внутри радиуса планеты (2.5·a_станции для хозяина станции,
    /// иначе 8·R) и остаётся в ней до выхода за 1.05 радиуса.
    /// </summary>
    private FlightRenderBand SelectBand(Vector3D shipAu, double time)
    {
        if (_band == FlightRenderBand.Planet && _bandPlanet >= 0 && _bandPlanet < _model.BodyCount)
        {
            double stayRadius = FlightScaleBands.PlanetBandRadiusAu(_model, _bandPlanet)
                * FlightScaleBands.BandHysteresis;
            if (_model.DistanceToBody(_bandPlanet, shipAu, time) <= stayRadius)
            {
                return FlightRenderBand.Planet;
            }
        }

        int best = -1;
        double bestDistance = double.MaxValue;
        for (int i = 0; i < _model.BodyCount; i++)
        {
            double distance = _model.DistanceToBody(i, shipAu, time);
            double radius = FlightScaleBands.PlanetBandRadiusAu(_model, i);
            if (distance <= radius && distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        if (best >= 0)
        {
            _band = FlightRenderBand.Planet;
            _bandPlanet = best;
        }
        else
        {
            _band = FlightRenderBand.Orbit;
            _bandPlanet = -1;
        }

        return _band;
    }

    /// <summary>
    /// Обновляет 3D-сцену в текущей полосе масштаба: O (1 ед. = 1 а.е.), P (1 ед. = 1 км),
    /// L (3D-сцена посадочного участка). Все относительные координаты считаются в double
    /// до умножения на масштаб полосы и только затем приводятся к float.
    /// </summary>
    private void UpdateScene(SimulationSnapshot s, double delta)
    {
        double time = s.SimTime;
        Vector3D shipAu = s.Position;
        // Шторки больше нет: дымка посадки никогда не бывает непрозрачной
        // (LandingTransitionPolicy.MaxHazeOpacity), поэтому 3D-мир рисуется в каждом кадре —
        // либо сцена посадочного участка, либо сцена полёта (та же планета).
        bool surfaceVisible = LandingOverlay.ShowsSurfaceWorld(s.Landing.Phase, s.Landing.Progress);
        FlightRenderBand band = surfaceVisible ? FlightRenderBand.Landing : SelectBand(shipAu, time);
        _currentBand = band;
        // Бесшовный адаптер: якоря/док, перебазирование floating origin полосы, LOD и план стриминга.
        StepSeamlessWorld(s, band);

        if (surfaceVisible)
        {
            // Кокпит на поверхности / ранний взлёт: звёзды, планеты и станция скрыты,
            // работает 3D-сцена посадочного участка с небом планеты.
            _starNode.Visible = false;
            if (_starOrbitLight is not null)
            {
                _starOrbitLight.Visible = false;
            }

            _sunLight.Visible = false;
            if (_secondarySunLight is not null)
            {
                _secondarySunLight.Visible = false;
            }

            for (int i = 0; i < _planetNodes.Count; i++)
            {
                _planetNodes[i].Visible = false;
            }

            _stationNode.Visible = false;
            _dustNode.Visible = false;
            UpdateCuriosityScene(s, FlightRenderBand.Landing, 1.0, true, false);
            ShowSurfaceScene(s, delta);
            UpdateSurfaceCosmicLighting(s);
            return;
        }

        HideSurfaceScene();

        double unitsPerAu = SeamlessUnitsPerAu(band);
        bool orbitBand = band == FlightRenderBand.Orbit;
        bool planetBand = band == FlightRenderBand.Planet;
        // Та же таблица near/far, что применит UpdateCameraClipping в этом кадре: по ней далёкие
        // планета и звезда в P сжимаются к камере, чтобы поместиться в far без потери углового размера.
        ComputeCameraClipping(s, out double planetNearKm, out double planetFarKm);

        // Звезда: единичная сфера, масштаб = R★ в единицах полосы. В O — реальный радиус в а.е.,
        // в P — сжатие к дальней плоскости позади планеты (угловой диск и направление сохраняются).
        Vector3D starRelativeAu = Vector3D.Zero - shipAu;
        if (orbitBand)
        {
            _starNode.Position = ToGodot(SeamlessRenderAu(Vector3D.Zero) * unitsPerAu);
            _starNode.Scale = Vector3.One * (float)(_model.StarRadius * unitsPerAu);
            _starNode.Visible = true;
            if (_starCorona is not null)
            {
                _starCorona.Visible = true;
            }
        }
        else if (planetBand)
        {
            double starDistanceKm = starRelativeAu.Length * FlightScaleBands.AuKm;
            double starRadiusKm = _model.StarRadius * FlightScaleBands.AuKm;
            BodyPlacement starPlacement = FlightScaleBands.StarPlacement(starDistanceKm, starRadiusKm, planetFarKm);
            _starNode.Position = ToGodot(SeamlessRenderAu(Vector3D.Zero) * unitsPerAu * starPlacement.CompressionFactor);
            _starNode.Scale = Vector3.One * (float)starPlacement.VisualRadiusKm;
            _starNode.Visible = true;
            if (_starCorona is not null)
            {
                // Аддитивная корона — квад 6·R: при сильном сжатии у far-плоскости её край срезался бы.
                _starCorona.Visible = !starPlacement.Compressed;
            }
        }
        else
        {
            _starNode.Visible = false;
        }

        if (_starOrbitLight is not null)
        {
            _starOrbitLight.Visible = orbitBand;
            _starOrbitLight.OmniRange = OrbitSunLightRangeAu;
        }

        // В P звезду заменяет направленный свет из направления на звезду (свет идёт от звезды к кораблю).
        _sunLight.Visible = planetBand;
        if (planetBand)
        {
            Vector3 toStar = ToGodot(starRelativeAu.Normalized());
            if (toStar.LengthSquared() > 1e-12f)
            {
                toStar = toStar.Normalized();
                Vector3 upRef = Mathf.Abs(toStar.Y) > 0.98f ? Vector3.Right : Vector3.Up;
                _sunLight.LookAtFromPosition(Vector3.Zero, -toStar, upRef);
            }
        }

        // Планеты: в O — все (реальные радиусы в а.е.), в P — только планета полосы (радиус в км).
        // Энергосбережение (PowerSaving) пропускает обновление направления на звезду через кадр:
        // величина плавная, на глаз не отличить, а юниформы не переписываются каждый кадр.
        bool skipBackground = SkipBackgroundUpdate();
        for (int i = 0; i < _planetNodes.Count; i++)
        {
            SystemBody body = _model.Body(i);
            Vector3D bodyAu = _model.BodyPosition(i, time);
            if (!skipBackground && i < _planetMaterials.Count)
            {
                Vector3 sunDir = ToGodot((Vector3D.Zero - bodyAu).Normalized());
                _planetMaterials[i].SetShaderParameter("sun_direction", sunDir);
            }

            // В O видимость планеты решает LOD-политика адаптера (дистанция/угловой размер/настройка
            // дальности объектов); при настройках по умолчанию все тела системы остаются видны, как раньше.
            bool visible = (orbitBand && SeamlessBodyVisible(i)) || (planetBand && i == _bandPlanet);
            MeshInstance3D node = _planetNodes[i];
            node.Visible = visible;
            if (visible)
            {
                if (planetBand)
                {
                    // В P тело рендерится в км; если орбита станции не помещается в far при малой near
                    // (стыковка/станция), дистанция и радиус сжимаются одним коэффициентом — угловой
                    // размер и направление на маркер HUD сохраняются, near/far остаются в пределах 2·10⁵.
                    double distanceKm = (bodyAu - shipAu).Length * FlightScaleBands.AuKm;
                    double radiusKm = body.Radius * FlightScaleBands.AuKm;
                    BodyPlacement placement = FlightScaleBands.PlanetPlacement(distanceKm, radiusKm, planetFarKm);
                    node.Position = ToGodot(SeamlessRenderAu(bodyAu) * unitsPerAu * placement.CompressionFactor);
                    node.Scale = Vector3.One * (float)placement.VisualRadiusKm;
                }
                else
                {
                    node.Position = ToGodot(SeamlessRenderAu(bodyAu) * unitsPerAu);
                    node.Scale = Vector3.One * (float)(body.Radius * unitsPerAu);
                }
            }
        }

        foreach ((int bodyIndex, MeshInstance3D atmosphereNode, ShaderMaterial atmosphere) in _atmosphereMaterials)
        {
            Vector3D bodyAu = _model.BodyPosition(bodyIndex, time);
            if (!skipBackground)
            {
                atmosphere.SetShaderParameter("sun_direction", ToGodot((Vector3D.Zero - bodyAu).Normalized()));
            }
            bool hostVisible = orbitBand || (planetBand && bodyIndex == _bandPlanet);
            if (hostVisible && planetBand)
            {
                // В P-полосе оболочка 1.05R даёт z-fighting на далёкой/сжатой планете — показываем её
                // только когда сфера не сжата, ближе 60R и шаг 24-битной глубины меньше 1 % радиуса.
                double distanceKm = (bodyAu - shipAu).Length * FlightScaleBands.AuKm;
                double radiusKm = _model.BodyRadius(bodyIndex) * FlightScaleBands.AuKm;
                BodyPlacement placement = FlightScaleBands.PlanetPlacement(distanceKm, radiusKm, planetFarKm);
                hostVisible = !placement.Compressed
                    && distanceKm < 60.0 * radiusKm
                    && CosmicScale.DepthResolutionKm(distanceKm, planetNearKm) < 0.01 * radiusKm;
            }

            atmosphereNode.Visible = hostVisible;
        }

        // Грозовые облака и молнии: те же правила видимости, что у атмосферной оболочки.
        UpdateOrbitalStormLayers(time, band, planetFarKm);

        // Станция: геометрия в км; видна только в полосе P (в O её заменяет маркер HUD).
        bool stationVisible = planetBand && _model.HasStation && SeamlessStationVisible;
        _stationNode.Visible = stationVisible;
        if (stationVisible)
        {
            _stationNode.Position = ToGodot(SeamlessRenderAu(_model.StationPosition(time)) * unitsPerAu);
            // Станция медленно вращается вокруг своей оси — визуальный признак жизни.
            // Угол абсолютный от SimTime: накопление RotateY каждый кадр давало квадратичный разгон.
            if (_stationRing is not null)
            {
                _stationRing.Basis = _stationRingBaseBasis.Rotated(Vector3.Up, (float)(0.35 * time));
            }
        }

        UpdateFlightDockedShip(s, stationVisible);
        UpdateCuriosityScene(s, band, unitsPerAu, false, orbitBand);
        UpdateCosmicLighting(s, delta, band, planetBand);
    }

    private void UpdateCamera(SimulationSnapshot s, double delta)
    {
        // Переход «кабина ↔ снаружи» живёт по кадровому времени и не трогает симуляцию.
        AdvanceFlightView(delta);
        Vector3 shipForward = ToGodot(s.Orientation.Rotate(ShipAxes.Forward));
        Vector3 up = ToGodot(s.Orientation.Rotate(ShipAxes.Up));
        bool landing = s.Landing.Phase != LandingPhase.None;

        // Кокпит на поверхности (и первые мгновения взлёта): камера у фонаря корабля,
        // смотрит вдоль носа на горизонт посадочной площадки.
        if (!_surfaceWalking && LandingOverlay.ShowsSurfaceWorld(s.Landing.Phase, s.Landing.Progress))
        {
            if (AtmosphericFlightVisible)
            {
                // Phase 1B: камера и крен из модели реального полёта в атмосфере.
                ApplyAtmosphericFlightCamera(_camera);
            }
            else
            {
                _surfaceWorld?.ApplyCockpitCamera(_camera);
            }

            // На поверхности рама кокпита полётного вида не рисуется: там своя камера/оверлей.
            _hud.CockpitFrameOpacity = 0f;
            HideFlightChaseShip();
            return;
        }

        // На стыковке камера смотрит на станцию (2.25 км от центра) и отходит назад на 12 км:
        // иначе после guided capture корабль мог остаться развёрнутым в сторону, а станция
        // радиусом 2 км упиралась бы в ближнюю плоскость. Направление взгляда и отход
        // сглаживаются общим _dockCameraBlend — отстыковка не даёт мгновенного разворота на 180°.
        bool dockedView = s.DockedStation && _model.HasStation;
        Vector3 stationDirection = Vector3.Zero;
        bool hasStationDirection = false;
        if (_model.HasStation)
        {
            Vector3D toStation = _model.StationPosition(s.SimTime) - s.Position;
            if (toStation.Length > 1e-12)
            {
                stationDirection = ToGodot(toStation.Normalized());
                hasStationDirection = true;
            }
        }

        _dockCameraBlend = Mathf.MoveToward(
            _dockCameraBlend,
            dockedView && hasStationDirection ? 1.0f : 0.0f,
            (float)(delta / DockCameraBlendSeconds));

        Vector3 forward = shipForward;
        if (_dockCameraBlend > 0.0001f && hasStationDirection)
        {
            float blend = _dockCameraBlend * _dockCameraBlend * (3.0f - (2.0f * _dockCameraBlend));
            forward = SlerpDirection(shipForward, stationDirection, blend);
        }

        UpdateCameraClipping(s);

        // Вид корабля: в кабине камера в носу, снаружи — за кормой (дистанция от near/полосы).
        double nearUnits = _camera.Near;
        FlightViewPose viewPose = ResolveFlightViewPose(s, nearUnits, dockedView);

        // Фоторежим: своя камера (свободный обзор из кабины или внешняя орбита вокруг корабля).
        if (TryApplyPhotoCamera(s, shipForward, up, forward))
        {
            HideFlightChaseShip();
            return;
        }

        // FOV-kick: на обычной скорости мир «расширяется»; в суперкруизе, «Каскадёре» и посадке FOV фиксирован.
        float speedFraction = s.Supercruise || s.SpeedMode == FlightSpeedMode.Cascade || landing
            ? 0.0f
            : (float)Math.Clamp(s.Speed / ShipPhysicsProfile.Default.MaxSpeed, 0.0, 1.0);
        float targetFov = BaseFov + (SpeedFovKick * speedFraction * speedFraction);
        // База FOV копится отдельно от добавки внешнего вида: иначе lerp считывал бы уже
        // увеличенное значение и FOV уползал бы вверх на +7° каждый кадр (регрессия headless).
        _flightViewBaseFov = Mathf.Lerp(_flightViewBaseFov, targetFov, (float)(1.0 - Math.Exp(-6.0 * delta)));
        _camera.Fov = Mathf.Clamp(_flightViewBaseFov + (float)viewPose.FovKickDegrees, 1f, 179f);

        // Камера в носу корабля (корабль в начале координат), смотрит вперёд — вид от первого лица.
        // Смещение глаза — в единицах полосы (O: 0, P: 0.02 км); никакого трансляционного jitter.
        Basis basis = CameraBasis(forward, up);
        float eyeOffset = _currentBand == FlightRenderBand.Planet ? FlightScaleBands.PlanetEyeOffsetKm : 0.0f;
        // basis.Z — направление «назад» камеры (−forward): отходим от станции, не меняя ракурс.
        Vector3 eye = (up * eyeOffset) + (basis.Z * (DockCameraBackoffKm * _dockCameraBlend));
        Vector3 look = forward;
        if (viewPose.Blend01 > 0.0001)
        {
            // Внешний вид: глаз уходит за корму/вверх, взгляд наклоняется к кораблю.
            look = (forward * (float)Math.Cos(viewPose.LookPitchRadians))
                + (up * (float)Math.Sin(viewPose.LookPitchRadians));
            basis = CameraBasis(look, up);
            eye += (-forward * (float)viewPose.BackOffsetUnits) + (up * (float)viewPose.UpOffsetUnits);
        }

        _camera.GlobalTransform = new Transform3D(basis, eye);
        // Рама кокпита гаснет ровно на столько, на сколько камера ушла наружу. В доке камера
        // смотрит на станцию с отходом — это не вид из кабины, поэтому рама тоже гаснет.
        _hud.CockpitFrameOpacity = (float)((1.0 - viewPose.Blend01) * (1.0 - _dockCameraBlend));
        UpdateFlightChaseShip(s, shipForward, up, viewPose, nearUnits, viewPose.Blend01 > 0.0001);
    }

    /// <summary>Выставляет Near/Far камеры по таблице полос масштаба (Compatibility/ANGLE, 24-bit depth).</summary>
    private void UpdateCameraClipping(SimulationSnapshot s)
    {
        ComputeCameraClipping(s, out double near, out double far);
        _camera.Near = (float)near;
        _camera.Far = (float)far;
    }

    /// <summary>
    /// Единая таблица near/far для текущей полосы O/P/L: используется и камерой, и размещением
    /// планет/звезды в P (сжатие к дальней плоскости), чтобы не расходиться на кадр.
    /// </summary>
    /// <param name="s">Снимок мира.</param>
    /// <param name="near">Ближняя плоскость в единицах полосы (O — а.е., P/L — км).</param>
    /// <param name="far">Дальняя плоскость в единицах полосы (O — а.е., P/L — км).</param>
    private void ComputeCameraClipping(SimulationSnapshot s, out double near, out double far)
    {
        double time = s.SimTime;
        if (_currentBand == FlightRenderBand.Landing)
        {
            near = FlightScaleBands.LandingNearKm;
            far = FlightScaleBands.LandingFarKm;
        }
        else if (_currentBand == FlightRenderBand.Planet)
        {
            double clearanceKm = double.MaxValue;
            if (_bandPlanet >= 0 && _bandPlanet < _model.BodyCount)
            {
                double distanceKm = _model.DistanceToBody(_bandPlanet, s.Position, time) * FlightScaleBands.AuKm;
                double radiusKm = _model.BodyRadius(_bandPlanet) * FlightScaleBands.AuKm;
                clearanceKm = Math.Min(clearanceKm, distanceKm - radiusKm);
            }

            if (_model.HasStation)
            {
                double stationKm = _model.DistanceToStation(s.Position, time) * FlightScaleBands.AuKm;
                clearanceKm = Math.Min(clearanceKm, stationKm - (_model.StationRadius * FlightScaleBands.AuKm));
            }

            if (!double.IsFinite(clearanceKm) || clearanceKm > FlightScaleBands.PlanetFarMaxKm)
            {
                clearanceKm = FlightScaleBands.PlanetNearMaxKm / FlightScaleBands.PlanetNearClearanceFactor;
            }

            near = FlightScaleBands.PlanetNear(clearanceKm);
            far = _bandPlanet >= 0 && _bandPlanet < _model.BodyCount
                ? FlightScaleBands.PlanetFar(_model.HillRadius(_bandPlanet))
                : FlightScaleBands.PlanetFarMinKm;
            // Вплотную к станции (стыковка, 2.25 км) near ~0.007 км: ограничиваем соотношение far/near,
            // иначе light culler в Compatibility/ANGLE сыпет ошибками create_frustum_points.
            // Планета/звезда, не влезающие в такой far, сжимаются к камере в UpdateScene (CosmicScale).
            far = FlightScaleBands.ClampPlanetFar(far, near);
        }
        else
        {
            double clearanceAu = Math.Max(0.0, s.Position.Length - _model.StarRadius);
            for (int i = 0; i < _model.BodyCount; i++)
            {
                double clearance = _model.DistanceToBody(i, s.Position, time) - _model.BodyRadius(i);
                if (clearance < clearanceAu)
                {
                    clearanceAu = clearance;
                }
            }

            if (_model.HasStation)
            {
                double clearance = _model.DistanceToStation(s.Position, time) - _model.StationRadius;
                if (clearance < clearanceAu)
                {
                    clearanceAu = clearance;
                }
            }

            near = FlightScaleBands.OrbitNear(clearanceAu);
            far = Math.Min(FlightScaleBands.OrbitFarAu, near * FlightScaleBands.OrbitFarNearRatioMax);
        }
    }

    /// <summary>
    /// Строит корректный (не зеркальный) базис камеры: x — вправо, y — вверх, z — назад (−z смотрит вперёд).
    /// </summary>
    private static Basis CameraBasis(Vector3 forward, Vector3 up)
    {
        Vector3 f = forward.Normalized();
        Vector3 u = up - (f * up.Dot(f)); // ортогонализация
        u = u.LengthSquared() > 1e-8f ? u.Normalized() : Vector3.Up;
        Vector3 r = f.Cross(u);
        r = r.LengthSquared() > 1e-8f ? r.Normalized() : Vector3.Right;
        return new Basis(r, u, -f);
    }

    private void UpdateStardust(SimulationSnapshot s, double delta)
    {
        // В суперкруизе, «Каскадёре» и в посадке/взлёте пыль скрыта: мир там движется слишком крупными шагами.
        if (_currentBand == FlightRenderBand.Landing || s.Landing.Phase != LandingPhase.None || s.Supercruise
            || s.SpeedMode == FlightSpeedMode.Cascade)
        {
            _dustNode.Visible = false;
            return;
        }

        if (_dustPositions.Length == 0)
        {
            // Плотность пыли 0 (пресет Potato PC): поле пустое, узел скрыт.
            _dustNode.Visible = false;
            return;
        }

        if (_dustBand != _band)
        {
            ResetDustField(_band);
        }

        bool orbitBand = _band == FlightRenderBand.Orbit;
        double unitsPerAu = FlightScaleBands.UnitsPerAu(_band);

        // Floating origin: корабль стоит в центре, поэтому пыль летит навстречу (минус скорость)
        // и заворачивается по границам бокса — бесконечное поле пыли, дающее ощущение скорости.
        Vector3 v = ToGodot(s.Velocity * unitsPerAu);
        Vector3 step = v * (float)delta;
        float stepLength = step.Length();

        if (!orbitBand && stepLength > DustPlanetBoxHalfKm * 0.5f)
        {
            // В P-полосе на больших скоростях шаг больше бокса пыли (2 км) — иначе искры мигали бы.
            _dustNode.Visible = false;
            return;
        }

        _dustNode.Visible = true;

        float half = orbitBand ? DustOrbitBoxHalfAu : DustPlanetBoxHalfKm;
        float near = orbitBand ? DustOrbitNearAu : DustPlanetNearKm;

        for (int i = 0; i < _dustPositions.Length; i++)
        {
            Vector3 p = _dustPositions[i] - step;
            p.X = Wrap(p.X, half);
            p.Y = Wrap(p.Y, half);
            p.Z = Wrap(p.Z, half);
            _dustPositions[i] = p;

            float distance = p.Length();
            if (distance < near)
            {
                // Частица пролетает вплотную к камере: не раздуваем её в полосатый экран.
                _dust.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(1e-8f, 1e-8f, 1e-8f)), p));
                continue;
            }

            // Круглая искра постоянного углового радиуса (с индивидуальным разбросом размера):
            // масштаб одинаков по всем осям, поэтому пыль не может стать «белой линией».
            float radius = distance * DustAngularRadius * _dustSizes[i];
            _dust.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * radius), p));
        }
    }

    private static float Wrap(float value, float half)
    {
        float span = half * 2f;
        float rel = value;
        rel -= Mathf.Floor((rel + half) / span) * span;
        return rel;
    }

    /// <summary>
    /// Проецирует планеты и станцию в экранные маркеры HUD: в реалистичном масштабе O они субпиксельны,
    /// поэтому цель и станция всегда видны символами, а цель за кормой прижимается к краю экрана.
    /// </summary>
    private void UpdateSkyMarkers(SimulationSnapshot s)
    {
        _hud.SkyMarkers.Clear();
        if (s.Landing.Phase != LandingPhase.None)
        {
            _hud.MarkersVisible = false;
            return;
        }

        _hud.MarkersVisible = true;
        // Маркеры рисует ShipHud в координатах кадра 640×480, а камера проецирует в пиксели
        // логического viewport (в широком окне он шире кадра). Переводим всё в кадр, чтобы
        // подписи цели не уезжали к краю и не дублировались «центр/справа».
        HudFrameTransform frame = UiDesignFrame.ResolveHudFrame(_hud);
        var clampRect = new Rect2(
            MarkerMargin,
            MarkerMargin,
            Mathf.Max(1.0f, HudLayoutZones.DesignWidth - (2.0f * MarkerMargin)),
            Mathf.Max(1.0f, HudLayoutZones.DesignHeight - (2.0f * MarkerMargin)));
        double unitsPerAu = SeamlessUnitsPerAu(_currentBand);

        for (int i = 0; i < _model.BodyCount; i++)
        {
            Vector3D bodyAu = _model.BodyPosition(i, s.SimTime);
            Vector3D relAu = bodyAu - s.Position;
            bool isTarget = i == s.TargetBodyIndex;
            AddSkyMarker(
                ToGodot(SeamlessRenderAu(bodyAu) * unitsPerAu),
                isTarget,
                false,
                (float)relAu.Length,
                clampRect,
                frame);
        }

        if (_model.HasStation)
        {
            Vector3D stationAu = _model.StationPosition(s.SimTime);
            Vector3D relAu = stationAu - s.Position;
            bool stationTarget = s.TargetBodyIndex == WorldSimulation.StationTargetIndex;
            AddSkyMarker(
                ToGodot(SeamlessRenderAu(stationAu) * unitsPerAu),
                stationTarget,
                true,
                (float)relAu.Length,
                clampRect,
                frame);
        }
    }

    private void AddSkyMarker(
        Vector3 world,
        bool isTarget,
        bool isStation,
        float distanceAu,
        Rect2 clampRect,
        HudFrameTransform frame)
    {
        Vector2 screen;
        bool onScreen;
        if (_camera.IsPositionBehind(world))
        {
            // Объект за кормой: показываем только цель и станцию — указателем у края экрана.
            if (!isTarget && !isStation)
            {
                return;
            }

            Vector3 local = _camera.GlobalTransform.AffineInverse() * world;
            var dir = new Vector2(local.X, -local.Y);
            if (dir.LengthSquared() < 1e-12f)
            {
                dir = Vector2.Down;
            }

            dir = dir.Normalized();
            Vector2 center = new Vector2(HudLayoutZones.DesignWidth * 0.5f, HudLayoutZones.DesignHeight * 0.5f);
            Vector2 half = new Vector2(
                Mathf.Max(1.0f, (HudLayoutZones.DesignWidth * 0.5f) - MarkerMargin),
                Mathf.Max(1.0f, (HudLayoutZones.DesignHeight * 0.5f) - MarkerMargin));
            float scaleX = Mathf.Abs(dir.X) > 1e-5f ? half.X / Mathf.Abs(dir.X) : float.MaxValue;
            float scaleY = Mathf.Abs(dir.Y) > 1e-5f ? half.Y / Mathf.Abs(dir.Y) : float.MaxValue;
            screen = center + (dir * Mathf.Min(scaleX, scaleY));
            onScreen = false;
        }
        else
        {
            Vector2 raw = _camera.UnprojectPosition(world);
            (float designX, float designY) = frame.ToDesign(raw.X, raw.Y);
            screen = new Vector2(designX, designY);
            onScreen = screen.X >= 0.0f && screen.X <= HudLayoutZones.DesignWidth
                && screen.Y >= 0.0f && screen.Y <= HudLayoutZones.DesignHeight;
            if (!onScreen)
            {
                if (!isTarget && !isStation)
                {
                    return;
                }

                screen = new Vector2(
                    Mathf.Clamp(screen.X, clampRect.Position.X, clampRect.End.X),
                    Mathf.Clamp(screen.Y, clampRect.Position.Y, clampRect.End.Y));
            }
        }

        string label = isTarget ? FlightScaleBands.FormatDistanceAu(distanceAu) : string.Empty;
        _hud.SkyMarkers.Add(new ShipHud.SkyMarker(screen, onScreen, isTarget, isStation, distanceAu, label));
    }

    private string BuildFlightTargetText(SimulationSnapshot s)
    {
        bool targetIsStation = s.TargetBodyIndex == WorldSimulation.StationTargetIndex && _model.HasStation;
        bool classic = CurrentFlightMode == FlightMode.EliteAligned;
        string dockHint = Controls.Format("{dock} — стыковка");
        string assistHint = Controls.Format("{dock} — авто-доводка");

        // Подсказка о стыковке со станцией: зона guided capture 0.05 а.е. и расширенная авто-доводка.
        if (_model.HasStation)
        {
            double stationDistance = _model.DistanceToStation(s.Position, s.SimTime);
            if (stationDistance <= _model.StationCaptureRadius)
            {
                return $"Станция «{s.StationName}» · {FlightScaleBands.FormatDistanceAu(stationDistance)} → {dockHint}";
            }

            if (classic && stationDistance <= StationDockAssistRadius)
            {
                return $"Станция «{s.StationName}» · {FlightScaleBands.FormatDistanceAu(stationDistance)} → {assistHint}";
            }

            if (stationDistance <= _model.StationCaptureRadius * 2.0 && !targetIsStation)
            {
                return $"Станция «{s.StationName}» · {FlightScaleBands.FormatDistanceAu(stationDistance)} → подойдите ближе (≤ 0.05 а.е.)";
            }

            if (targetIsStation)
            {
                return $"Цель: станция «{s.StationName}» · {FlightScaleBands.FormatDistanceAu(stationDistance)}";
            }
        }

        if (s.TargetBodyIndex >= 0 && s.TargetBodyIndex < _model.BodyCount)
        {
            SystemBody body = _model.Body(s.TargetBodyIndex);
            double distance = _model.DistanceToBody(s.TargetBodyIndex, s.Position, s.SimTime);
            double approachRadius = _model.LandingApproachRadius(s.TargetBodyIndex);
            string prompt;
            if (body.Planet.Type == PlanetType.GasGiant)
            {
                prompt = distance <= approachRadius ? " · посадка невозможна" : string.Empty;
            }
            else if (distance <= approachRadius)
            {
                prompt = Controls.Format(" → {land}: посадка");
            }
            else
            {
                prompt = string.Empty;
            }

            string targetLine = $"Цель: {body.Planet.Name} · {FlightScaleBands.FormatDistanceAu(distance)}";
            targetLine = AppendPlanetAnomalyBadge(s.TargetBodyIndex, targetLine);
            targetLine = AppendStormBadge(s.TargetBodyIndex, targetLine);
            return targetLine + prompt;
        }

        return Controls.Format("Цель не выбрана ({target_next})");
    }

    /// <summary>
    /// Короткий контекстный призыв для нижней зоны промпта: только когда действие реально
    /// доступно (станция в зоне стыковки/доводки, планета в зоне посадки). Пустой текст —
    /// подсказывать нечего, и HUD остаётся чистым.
    /// </summary>
    /// <param name="s">Интерполированный снимок текущего кадра.</param>
    /// <returns>Текст промпта и подпись ситуации для <see cref="HudHintSchedule"/>.</returns>
    private (string Text, string Context) BuildFlightContextPrompt(SimulationSnapshot s)
    {
        if (_model.HasStation)
        {
            double stationDistance = _model.DistanceToStation(s.Position, s.SimTime);
            if (stationDistance <= _model.StationCaptureRadius)
            {
                return (Controls.Format("{dock} — стыковка"), "dock");
            }

            if (CurrentFlightMode == FlightMode.EliteAligned && stationDistance <= StationDockAssistRadius)
            {
                return (Controls.Format("{dock} — авто-доводка"), "dock-assist");
            }
        }

        int targetIndex = s.TargetBodyIndex;
        if (targetIndex >= 0 && targetIndex < _model.BodyCount)
        {
            SystemBody body = _model.Body(targetIndex);
            double distance = _model.DistanceToBody(targetIndex, s.Position, s.SimTime);
            if (body.Planet.Type != PlanetType.GasGiant && distance <= _model.LandingApproachRadius(targetIndex))
            {
                return (Controls.Format("{land} — посадка"), "land");
            }
        }

        return (string.Empty, "idle");
    }

    /// <summary>
    /// Ставит строку статуса в компактную зону полёта или в высокую зону автопосадки.
    /// Смещения меняются только при смене режима, чтобы не дёргать раскладку каждый кадр.
    /// </summary>
    /// <param name="landing">Активен ли автопилот посадки/взлёта.</param>
    private void ApplyStatusZone(bool landing)
    {
        if (_statusZoneApplied && _statusZoneLanding == landing)
        {
            return;
        }

        _statusZoneApplied = true;
        _statusZoneLanding = landing;
        HudRect zone = landing ? HudLayoutZones.LeftLandingStatus : HudLayoutZones.LeftStatus;
        _status.OffsetLeft = zone.X;
        _status.OffsetTop = zone.Y;
        _status.OffsetRight = zone.Right;
        _status.OffsetBottom = zone.Bottom;
    }

    private void UpdateHud(SimulationSnapshot s, SimulationSnapshot latest, double delta)
    {
        // Часы кратких подсказок HUD: идут только пока HUD реально обновляется, поэтому пауза
        // и модалки «замораживают» окно показа, а не съедают его.
        _hudHintClock += Math.Max(0.0, delta);
        UpdateStationDockAssist(latest);
        LandingSnapshot landing = s.Landing;
        bool inLanding = landing.Phase != LandingPhase.None;

        // Вертикальная скорость на снижении/взлёте — сглаженная производная высоты по кадрам.
        if (inLanding)
        {
            if (_hasLandingAltitudeSample && delta > 1e-6)
            {
                double instant = (landing.AltitudeKm - _lastLandingAltitudeKm) / delta;
                _verticalSpeedKmPerSec += (instant - _verticalSpeedKmPerSec) * (1.0 - Math.Exp(-8.0 * delta));
            }

            _lastLandingAltitudeKm = landing.AltitudeKm;
            _hasLandingAltitudeSample = true;
        }
        else
        {
            _hasLandingAltitudeSample = false;
            _verticalSpeedKmPerSec = 0.0;
        }

        _hud.MaxSpeed = ShipPhysicsProfile.Default.MaxSpeed;
        _hud.SpeedLimit = CurrentFlightMode == FlightMode.EliteAligned && !s.Supercruise
            && s.SpeedMode == FlightSpeedMode.Impulse && !inLanding
            ? _model.SpeedLimitAt(s.Position, s.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
            : double.PositiveInfinity;
        _hud.ScannerRange = (float)FlightScaleBands.ScannerRangeAu;
        bool sixDof = CurrentFlightMode == FlightMode.Newtonian;
        _hud.ThrustLevel = (float)(sixDof ? s.Thrust.Length : Math.Abs(s.Thrust.X));
        _hud.Snapshot = s;

        (double forward, double strafe, double lift) velocityLocal =
            ShipAxes.WorldToLocal(s.Orientation, s.Velocity);
        double speed = s.Velocity.Length;
        _hud.HasVelocityMarker = !inLanding && speed > VelocityMarkerThreshold;
        _hud.VelocityMarker = _hud.HasVelocityMarker
            ? new Vector2((float)(velocityLocal.strafe / speed), (float)(velocityLocal.lift / speed))
            : Vector2.Zero;

        _hud.Blips.Clear();
        for (int i = 0; i < _model.BodyCount; i++)
        {
            Vector3D rel = _model.BodyPosition(i, s.SimTime) - s.Position;
            (double forward, double strafe, double lift) local = ShipAxes.WorldToLocal(s.Orientation, rel);
            _hud.Blips.Add(new ShipHud.ScannerBlip(
                (float)local.strafe, (float)local.forward, (float)local.lift, (float)rel.Length,
                local.forward > 0, i == s.TargetBodyIndex));
        }

        if (_model.HasStation)
        {
            Vector3D rel = _model.StationPosition(s.SimTime) - s.Position;
            (double forward, double strafe, double lift) local = ShipAxes.WorldToLocal(s.Orientation, rel);
            _hud.Blips.Add(new ShipHud.ScannerBlip(
                (float)local.strafe, (float)local.forward, (float)local.lift, (float)rel.Length,
                local.forward > 0, s.TargetBodyIndex == WorldSimulation.StationTargetIndex));
        }

        AddCuriosityBlips(s);
        AddPlanemoBlips(s);

        LandingHudState? landingState = UpdateLandingHud(s, latest);
        bool landingView = landingState is { Visible: true };
        _hud.Visible = !landingView && !_surfaceWalking;
        if (landingView)
        {
            // На время автопилота/поверхности панели полётных систем, лента смены и сканер
            // уступают место посадочному баннеру: экран не захламлён, подсказки читаемы.
            _systemsHud.Visible = false;
            _runHud.HudVisible = false;
            _warpEffects.Visible = false;
        }
        else if (!_surfaceWalking)
        {
            _warpEffects.Visible = true;
        }

        if (landingState is { Visible: true })
        {
            ApplyStatusZone(landing: true);
            _status.Text = landingState.StatusLine;
        }
        else
        {
            ApplyStatusZone(landing: false);
            string speedLine;
            if (s.SpeedMode == FlightSpeedMode.Cascade)
            {
                CascadeDriveSnapshot cascade = s.CascadeDrive;
                speedLine = cascade.Phase switch
                {
                    CascadeDrivePhase.Charging => "«КАСКАДЁР» ЗАРЯД "
                        + (cascade.ChargeProgress * 100.0).ToString("0", CultureInfo.InvariantCulture) + "%",
                    CascadeDrivePhase.Stage1 or CascadeDrivePhase.Stage2 or CascadeDrivePhase.Stage3 => "«КАСКАДЁР» "
                        + Math.Clamp(cascade.Stage, 1, WorldSimulation.CascadeStageCount).ToString(CultureInfo.InvariantCulture) + "/"
                        + WorldSimulation.CascadeStageCount.ToString(CultureInfo.InvariantCulture),
                    CascadeDrivePhase.Cooldown => "КУЛДАУН "
                        + cascade.CooldownRemainingSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " с",
                    _ => "«КАСКАДЁР» ГОТОВ",
                };
            }
            else if (s.Supercruise)
            {
                speedLine = $"СУПЕРКРУИЗ {FlightScaleBands.FormatSpeedAu(s.Speed, true)}";
            }
            else
            {
                speedLine = FlightScaleBands.FormatSpeedAu(s.Speed, false);
            }

            // Одна строка вместо трёх: режим полёта (в импульсе) и скорость. Тяга/топливо уже
            // есть на приборной панели и в панели систем, дублировать их в статусе незачем.
            string modeLine = sixDof ? "6DOF" : "ELITE";
            _status.Text = s.SpeedMode == FlightSpeedMode.Impulse
                ? modeLine + " · " + speedLine
                : speedLine;
        }

        // Рынок и доска контрактов: доступны только на состыкованном со станцией корабле.
        if (!latest.DockedStation)
        {
            _marketOpen = false;
            _missionOpen = false;
            _missionPanel.Visible = false;
        }

        _marketPanel.Visible = _marketOpen;
        _marketPanel.Snapshot = latest;
        _missionPanel.Snapshot = latest;
        _missionPanel.Model = _model;
        _missionPanel.Visible = _missionOpen;
        if (_missionOpen)
        {
            int offerCount = latest.MissionOffers.Count;
            _missionPanel.Selected = System.Math.Clamp(_missionPanel.Selected, 0, System.Math.Max(0, offerCount - 1));
        }

        string targetText;
        if (s.Destroyed)
        {
            targetText = Controls.Format("КОРАБЛЬ РАЗРУШЕН · {pause} — пауза");
        }
        else if (landingState is { Visible: true })
        {
            targetText = landingState.TargetLine;
        }
        else if (s.DockedStation)
        {
            // Рынок/доска/заправка уже в трекере контракта и в путеводителе (H) — в строке цели
            // остаётся только состояние стыковки без постоянной строки клавиш.
            targetText = $"СТЫКОВКА: «{s.StationName}»";
        }
        else
        {
            targetText = BuildFlightTargetText(s);
        }

        if (_messageTimer > 0.0 && _message.Length > 0)
        {
            targetText = _message;
        }

        _targetInfo.Text = targetText;

        // Нижняя зона промпта: только один короткий контекстный призыв, который сам исчезает
        // через 4–6 секунд и не возвращается в той же ситуации. Полный список клавиш — в
        // путеводителе (H/F1), поэтому постоянной строки помощи на HUD больше нет.
        string desiredHelp;
        bool hintsAllowed = HudVisibilityPolicy.ShowTransientHints(HudSettingsAccess.Current);
        if (landingState is { Visible: true })
        {
            desiredHelp = landingState.HelpLine;
        }
        else if (!s.Destroyed && hintsAllowed)
        {
            (string promptText, string promptContext) = BuildFlightContextPrompt(s);
            if (promptText.Length > 0)
            {
                desiredHelp = _hudHints.Present(FlightPromptHintId, promptContext, _hudHintClock)
                    ? promptText
                    : string.Empty;
            }
            else
            {
                // Один раз за рейс: куда унесли подробности. Через 5 секунд HUD снова чист.
                // Дневник добавляется отдельным фрагментом: на геймпаде отдельной кнопки нет.
                desiredHelp = _hudHints.Present(FlightGuideHintId, FlightGuideHintContext, _hudHintClock)
                    ? Controls.Format("{guide} — руководство · {onboarding} — помощь") + Controls.DiaryHint()
                    : string.Empty;
            }
        }
        else
        {
            desiredHelp = string.Empty;
        }

        if (!string.Equals(_help.Text, desiredHelp, StringComparison.Ordinal))
        {
            _help.Text = desiredHelp;
        }
    }

    private static Vector3 ToGodot(Vector3D v) => new((float)v.X, (float)v.Z, (float)v.Y);
}
