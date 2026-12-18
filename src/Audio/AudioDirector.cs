using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Karaoke;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Overlays;
using Godot;

namespace DarkSpace.Audio;

/// <summary>
/// Постоянный аудиодиректор (autoload <c>/root/AudioDirector</c>): программные шины,
/// пул проигрывателей, процедурный банк <see cref="AudioStreamWav"/>, эмбиент меню/космоса,
/// портальные стемы, настройки громкости. Все методы статического фасада безопасны при
/// отсутствии autoload'а и в headless-режиме (no-op).
/// </summary>
/// <remarks>
/// <para>
/// Звук полностью процедурный: PCM считается в <c>DarkSpace.Core.Audio</c> и кодируется
/// в 16-bit little-endian; внешние аудиофайлы не используются. UI-банк бейкается синхронно
/// на старте (десятки миллисекунд), портал и длинные лупы — в фоне через <see cref="Task.Run(Action)"/>,
/// результат забирается в <see cref="_Process"/>. Если портал понадобился раньше фонового
/// бейка — недостающие стемы досчитываются синхронно.
/// </para>
/// <para>
/// Шины: Master (HardLimiter −1 dB) ← Menu, UI, Portal, Flight, Space, Biome, Fauna, Combat.
/// UI никогда не дакается; портал дакает Menu/Space/Biome/Fauna на −12 дБ и Flight на −10 дБ.
/// </para>
/// </remarks>
public partial class AudioDirector : Node
{
    private const string WarpOverlayPath = "/root/WarpOverlay";
    private const int UiPoolSize = 6;
    private const int SfxPoolSize = 6;
    private const string MenuLoopKey = "menu_ambience";
    private const string MenuPreviewKey = "menu_preview";
    private const float MenuPreviewCrossfadeSeconds = 1.5f;
    private const string SpaceLoopKey = "space_loop";
    private const string CockpitKey = "cockpit_hum";
    private const string EngineKey = "engine_thrust";
    private const string MusicKeyPrefix = "music_";
    private const int MusicChannelCount = 2;
    private const string PortalAbsorbKey = "portal_absorb";
    private const string PortalHoldKey = "portal_hold";
    private const string PortalImpactKey = "portal_impact";
    private const string PortalReleaseKey = "portal_release";

    private const float PortalDuckDb = -12f;
    private const float PortalFlightDuckDb = -10f;
    private const float DuckAttackSeconds = 0.07f;
    private const float DuckReleaseSeconds = 0.8f;
    private const float HoldFadeSeconds = 0.04f;
    private const float CancellationFadeSeconds = 0.04f;
    private const int SpaceEventVariantCount = 5;
    private const float SpaceEventVolumeDb = 4f;
    private const float UiGainJitterDb = 1.5f;
    private const float HoverThrottleSeconds = 0.030f;
    private const float TypeThrottleSeconds = 0.035f;
    private const float SliderThrottleSeconds = 0.030f;
    private const float VoiceThrottleSeconds = 0.045f;
    private const int SpatialPoolSize = 6;
    private const int SpatialCacheLimit = 96;
    private const float SpatialAzimuthStep = 0.2f;
    private const float SpatialElevationStep = 0.2f;
    private const float SpatialDistanceStep = 0.25f;
    private const int SpatialAzimuthMaxIndex = 16;
    private const int SpatialElevationMaxIndex = 8;
    private const int SpatialDistanceMaxIndex = 64;
    private const float VoiceSpatialAzimuthRange = 0.5f;
    private const int HubVariantSlots = 4;
    private const float HubStepThrottleSeconds = 0.055f;
    private const float HubDoorThrottleSeconds = 0.15f;
    private const float HubKaraokeHitThrottleSeconds = 0.025f;
    private const float HubKaraokeMissThrottleSeconds = 0.12f;

    private static readonly UiCue[] StartupUiCues =
    {
        UiCue.Hover,
        UiCue.Click,
        UiCue.Confirm,
        UiCue.Back,
        UiCue.Denied,
        UiCue.Error,
        UiCue.PanelOpen,
        UiCue.PanelClose,
        UiCue.ToggleOn,
        UiCue.ToggleOff,
        UiCue.Slider,
        UiCue.FuelWarning,
        UiCue.ScannerContact,
        UiCue.DockingComplete,
    };

    private readonly record struct SpatialCacheKey(
        string ClipId,
        int AzimuthIndex,
        int ElevationIndex,
        int DistanceIndex,
        AcousticSpace Space,
        SoundRoute Route);

    private sealed class BakedClip
    {
        public BakedClip(
            string key,
            bool loop,
            int sampleRate,
            int channels,
            int frames,
            byte[] pcm,
            string? error,
            int profileGeneration = 0,
            bool profileScoped = false)
        {
            Key = key;
            Loop = loop;
            SampleRate = sampleRate;
            Channels = channels;
            Frames = frames;
            Pcm = pcm;
            Error = error;
            ProfileGeneration = profileGeneration;
            ProfileScoped = profileScoped;
        }

        public string Key { get; }

        public bool Loop { get; }

        public int SampleRate { get; }

        public int Channels { get; }

        public int Frames { get; }

        public byte[] Pcm { get; }

        public string? Error { get; }

        /// <summary>Поколение профиля на момент запуска бейка (для отсева устаревших клипов).</summary>
        public int ProfileGeneration { get; }

        /// <summary>true — клип зависит от профиля звука и устаревает при его смене.</summary>
        public bool ProfileScoped { get; }
    }

    private sealed class FadeChannel
    {
        public FadeChannel(AudioStreamPlayer player)
        {
            Player = player;
        }

        public AudioStreamPlayer Player { get; }

        public float Fade { get; set; }

        public float Target { get; set; }

        public float FadeSeconds { get; set; } = 1f;

        public float BaseGain { get; set; } = 1f;

        public float GainMultiplier { get; set; } = 1f;
    }

    private readonly ConcurrentQueue<BakedClip> _bakedQueue = new();
    private readonly HashSet<string> _pending = new();
    private readonly Dictionary<string, AudioStreamWav> _streams = new();
    private readonly Dictionary<string, string> _warnedClips = new();
    private readonly int[] _busIndex = new int[9];
    private readonly float[] _duckCurrent = new float[9];
    private readonly float[] _duckTarget = new float[9];
    private readonly float[] _uiLastTime = new float[Enum.GetValues<UiCue>().Length];
    private readonly AudioStreamWav?[] _uiStreams = new AudioStreamWav?[Enum.GetValues<UiCue>().Length];
    private readonly AudioStreamWav[] _typeStreams = new AudioStreamWav[UiSynth.TypeVariantCount];
    private readonly AudioStreamWav?[,] _voiceStreams = new AudioStreamWav?[Enum.GetValues<VoiceBlipKind>().Length, UiSynth.VoiceVariantCount];
    private readonly float[] _voiceLastTime = new float[Enum.GetValues<VoiceBlipKind>().Length];
    private readonly AudioStreamWav?[,] _spaceEvents = new AudioStreamWav?[3, SpaceEventVariantCount];
    private readonly AudioStreamPlayer[] _uiPlayers = new AudioStreamPlayer[UiPoolSize];
    private readonly AudioStreamPlayer[] _sfxPlayers = new AudioStreamPlayer[SfxPoolSize];
    private readonly AudioStreamPlayer[] _spatialPlayers = new AudioStreamPlayer[SpatialPoolSize];
    private readonly Dictionary<SpatialCacheKey, AudioStreamWav> _spatialCache = new();
    private readonly AudioStreamWav?[,] _hullSpaceEvents = new AudioStreamWav?[3, SpaceEventVariantCount];
    private readonly float[] _hubLastTime = new float[Enum.GetValues<HubCue>().Length];
    private readonly AudioStreamWav?[,] _hubStreams = new AudioStreamWav?[Enum.GetValues<HubCue>().Length, HubVariantSlots];
    private readonly AudioStreamWav?[] _karaokeLoops = new AudioStreamWav?[KaraokeCatalog.SongCount];
    private readonly HrtfSpatializer _hrtf = new(PlatformProfile.LowSpec ? HrtfSettings.LowSpec : HrtfSettings.Headphones);
    private readonly List<AudioStreamPlayer> _allPlayers = new();
    private readonly FadeChannel[] _musicChannels = new FadeChannel[MusicChannelCount];

    private GameSettings _settings = new();
    private SoundProfile _profile = SoundProfileCatalog.Default;
    private WarpOverlay? _warp;

    private AudioStreamPlayer _portalAbsorbPlayer = null!;
    private AudioStreamPlayer _portalImpactPlayer = null!;
    private AudioStreamPlayer _portalReleasePlayer = null!;
    private AudioStreamPlayer _karaokePlayer = null!;
    private FadeChannel _portalHold = null!;
    private FadeChannel _menuChannel = null!;
    private FadeChannel _menuPreviewChannel = null!;
    private FadeChannel _spaceChannel = null!;
    private FadeChannel _cockpitChannel = null!;
    private FadeChannel _engineChannel = null!;
    private FadeChannel[] _fadeChannels = Array.Empty<FadeChannel>();

    private AudioStreamWav? _portalAbsorbStream;
    private AudioStreamWav? _portalHoldStream;
    private AudioStreamWav? _portalImpactStream;
    private AudioStreamWav? _portalReleaseStream;
    private AudioStreamWav? _menuPreviewStream;
    private AudioStreamWav? _cockpitStream;
    private AudioStreamWav? _engineStream;

    private DeterministicRandom _uiRng = new(AudioSeeds.UiRoot ^ 0xA0D10UL);
    private DeterministicRandom _sfxRng = new(AudioSeeds.SpaceRoot ^ 0x5F0F0UL);
    private DeterministicRandom _spaceSchedulerRng = new(AudioSeeds.SpaceRoot);
    private DeterministicRandom _voiceRng = new(AudioSeeds.UiRoot ^ 0x564F_4943UL);
    private DeterministicRandom _hubRng = new(AudioSeeds.UiRoot ^ 0x4855_4241UL);

    private bool _menuWanted;
    private bool _spaceWanted;
    private ulong _menuSeed;
    private ulong _spaceSeed;
    private float _menuFadeSeconds = 1f;
    private float _spaceFadeSeconds = 1.5f;
    private float _time;
    private float _nextSpaceEventTime = float.PositiveInfinity;
    private int _spaceEventCounter;
    private bool _flightActive;
    private float _flightFadeSeconds = 1f;
    private float _engineThrust01;
    private float _engineSpeed01;
    private bool _engineSupercruise;
    private bool _engineBoost;
    private int _uiPoolIndex;
    private int _sfxPoolIndex;
    private int _spatialPoolIndex;
    private int _bakeGeneration;
    private bool _portalActive;
    private bool _cancelFadeActive;
    private float _cancelFadeRemaining;
    private float _cancelFadeDuration = CancellationFadeSeconds;
    private bool _isHeadless;
    private bool _isMovie;
    private MusicTrackId? _musicActiveTrack;
    private MusicTrackId? _musicRequestedTrack;
    private int _musicActiveChannel = -1;

    private string _driverName = string.Empty;
    private float _mixRate;
    private float _outputLatencyMs;
    private string _outputDevice = string.Empty;
    private string[] _outputDevices = Array.Empty<string>();
    private string _disabledReason = string.Empty;
    private double _startupBakeUiMs;
    private int _cueCount;

    /// <summary>Единственный экземпляр autoload'а (null до входа в дерево или после выхода).</summary>
    public static AudioDirector? Instance { get; private set; }

    /// <summary>false, если звук отключён (headless или dummy-драйвер вне movie-режима).</summary>
    public bool IsAvailable { get; private set; }

    /// <summary>Текущее логическое состояние звуковой картины.</summary>
    public AudioState State { get; private set; } = AudioState.None;

    /// <summary>Текущие пользовательские настройки (живой объект <c>SettingsStore.Current</c>).</summary>
    public GameSettings Settings => _settings;

    /// <summary>Текущие настройки из любого места (null, если autoload ещё не проснулся).</summary>
    public static GameSettings? CurrentSettings => Instance?._settings;

    /// <summary>Включён ли режим «Без звука».</summary>
    public static bool IsMuted => Instance?._settings.Muted ?? SettingsStore.Current.Muted;

    /// <summary>Текущее состояние звуковой картины (null, если autoload отсутствует).</summary>
    public static AudioState CurrentState => Instance?.State ?? AudioState.None;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Log.AddSink(new GodotLogSink());
        SettingsStore.EnsureLoaded();
        _settings = SettingsStore.Current;
        _profile = SoundProfileCatalog.FromKey(_settings.SoundProfile);

        ProbeEnvironment();
        IsAvailable = ComputeAudioEnabled(out string reason);
        _disabledReason = reason;

        if (IsAvailable)
        {
            Log.Info(
                "Audio",
                $"driver={_driverName} mix={_mixRate:0} Hz latency={_outputLatencyMs:0.0} ms device=\"{_outputDevice}\" " +
                $"devices=[{string.Join(", ", _outputDevices)}] movie={_isMovie} headless={_isHeadless} enabled=true");

            InitBuses();
            CreatePlayers();
            ApplyAllBuses();
            BakeStartupUi();
            EnqueueBake(PortalAbsorbKey, false, () => AudioBank.RenderPortalAbsorb());
            EnqueueBake(PortalHoldKey, true, () => AudioBank.RenderPortalHold());
            EnqueueBake(PortalImpactKey, false, () => AudioBank.RenderPortalImpact());
            EnqueueBake(PortalReleaseKey, false, () => AudioBank.RenderPortalRelease());
            Log.Info("Audio", $"UI-банк готов: {StartupUiCues.Length + UiSynth.TypeVariantCount} клипов за {_startupBakeUiMs:0.0} мс (профиль {_profile.Key}); портал — в фоновом бейке.");
            SubscribeWarpEvents();
            SyncMusicFromSettings();
        }
        else
        {
            Log.Info("Audio", $"звук отключён ({reason}): driver={_driverName} mix={_mixRate:0} Hz movie={_isMovie} headless={_isHeadless}; синтез и плееры не создаются.");
        }

        Log.Info(
            "Audio",
            $"настройки: master={_settings.MasterVolume:0.00} music={_settings.MusicVolume:0.00} " +
            $"ambience={_settings.AmbienceVolume:0.00} effects={_settings.EffectsVolume:0.00} " +
            $"ui={_settings.UiVolume:0.00} muted={_settings.Muted} spacePlasma={_settings.SpacePlasma} " +
            $"soundProfile={_profile.Key} path={SettingsStore.DefaultPath}");

        SetProcess(true);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        UnsubscribeWarpEvents();
        if (IsAvailable)
        {
            StopAllPlayersImmediate();
        }

        FlushSettings();
        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        // Дебаунс сохранения настроек работает и в headless (файл маленький, без синтеза).
        SettingsStore.Tick(delta);
        if (!IsAvailable)
        {
            return;
        }

        DrainBakedQueue();
        UpdateFades(dt);
        UpdateDucking(dt);
        UpdateCancellationFade(dt);
        UpdateSpaceScheduler();
        UpdateEngineGain();
    }

    // ------------------------------------------------------------------ Публичный API (статический фасад)

    /// <summary>Проигрывает короткий UI-звук (шина UI; джиттер высоты/громкости, анти-спам).</summary>
    /// <param name="cue">UI-кью.</param>
    /// <param name="volumeOffsetDb">Дополнительная громкость в dB.</param>
    public static void PlayUi(UiCue cue, float volumeOffsetDb = 0f)
    {
        Instance?.HandlePlayUi(cue, volumeOffsetDb);
    }

    /// <summary>
    /// Проигрывает UI-кью пространственно (HRTF-бинаурально, шина UI): бортовой сигнал не
    /// глушится вакуумом, кэшируется по квантованным азимуту/элевации/дистанции.
    /// </summary>
    /// <param name="cue">UI-кью.</param>
    /// <param name="azimuthRad">Азимут, рад (0 — спереди, +π/2 — справа).</param>
    /// <param name="elevationRad">Элевация, рад (0 — горизонт, + — сверху).</param>
    /// <param name="distance">Дистанция, м.</param>
    /// <param name="volumeOffsetDb">Дополнительная громкость в dB.</param>
    public static void PlayUiSpatial(UiCue cue, float azimuthRad, float elevationRad, float distance, float volumeOffsetDb = 0f)
    {
        Instance?.HandlePlayUiSpatial(cue, azimuthRad, elevationRad, distance, volumeOffsetDb);
    }

    /// <summary>Проигрывает короткий процедурный «голосовой» блип NPC (шина UI, анти-спам 45 мс на тембр).</summary>
    /// <param name="kind">Тембр (вид NPC).</param>
    /// <param name="variant">Вариант 0..3.</param>
    /// <param name="volumeDb">Громкость в dB (по умолчанию тихо, −8 dB).</param>
    public static void PlayVoiceBlip(VoiceBlipKind kind, int variant = 0, float volumeDb = -8f)
    {
        Instance?.HandlePlayVoiceBlip(kind, variant, volumeDb);
    }

    /// <summary>
    /// Проигрывает «голосовой» блип NPC пространственно (HRTF, шина UI, анти-спам 45 мс на тембр).
    /// </summary>
    /// <param name="kind">Тембр (вид NPC).</param>
    /// <param name="variant">Вариант 0..3.</param>
    /// <param name="azimuthRad">Азимут, рад (0 — спереди, +π/2 — справа).</param>
    /// <param name="elevationRad">Элевация, рад.</param>
    /// <param name="distance">Дистанция, м.</param>
    /// <param name="volumeDb">Громкость в dB.</param>
    public static void PlayVoiceSpatial(
        VoiceBlipKind kind,
        int variant,
        float azimuthRad,
        float elevationRad,
        float distance,
        float volumeDb = -8f)
    {
        Instance?.HandlePlayVoiceSpatial(kind, variant, azimuthRad, elevationRad, distance, volumeDb);
    }

    /// <summary>Проигрывает одноразовый SFX из банка (шина зависит от кью).</summary>
    /// <param name="cue">SFX-кью.</param>
    /// <param name="volumeDb">Дополнительная громкость в dB.</param>
    /// <param name="pitchScale">Множитель высоты/скорости (1 — норма).</param>
    public static void PlaySfx(SfxCue cue, float volumeDb = 0f, float pitchScale = 1f)
    {
        Instance?.HandlePlaySfx(cue, volumeDb, pitchScale);
    }

    /// <summary>
    /// Проигрывает космический SFX пространственно (HRTF): в вакууме — через структурный
    /// hull-фильтр (<see cref="SoundRoute.HullStructural"/>), в атмосфере/станции — полным спектром.
    /// </summary>
    /// <param name="cue">SFX-кью.</param>
    /// <param name="azimuthRad">Азимут, рад (0 — спереди, +π/2 — справа).</param>
    /// <param name="elevationRad">Элевация, рад.</param>
    /// <param name="distance">Дистанция, м.</param>
    /// <param name="volumeDb">Дополнительная громкость в dB.</param>
    /// <param name="pitchScale">Множитель высоты/скорости (1 — норма).</param>
    public static void PlaySfxSpatial(
        SfxCue cue,
        float azimuthRad,
        float elevationRad,
        float distance,
        float volumeDb = 0f,
        float pitchScale = 1f)
    {
        Instance?.HandlePlaySfxSpatial(cue, azimuthRad, elevationRad, distance, volumeDb, pitchScale);
    }

    /// <summary>Проигрывает одноразовый клип банка по строковому id.</summary>
    /// <param name="clipId">
    /// Идентификатор: <c>ui_*</c> (например, <c>ui_click</c>), <c>plasma_whistler</c>,
    /// <c>plasma_chorus</c>, <c>plasma_crackle</c>, <c>portal_absorb</c>, <c>portal_impact</c>,
    /// <c>portal_release</c>.
    /// </param>
    /// <param name="volumeDb">Дополнительная громкость в dB.</param>
    /// <param name="pitchScale">Множитель высоты/скорости.</param>
    public static void PlayOneShot(string clipId, float volumeDb = 0f, float pitchScale = 1f)
    {
        Instance?.HandlePlayOneShot(clipId, volumeDb, pitchScale);
    }

    /// <summary>
    /// Проигрывает короткий процедурный звук хаба/караоке (шаги, двери, створки шлюза, метроном,
    /// отклики ритм-игры, аплодисменты). Шаги и двери идут на шину <c>Combat</c> (группа «Эффекты»),
    /// отклики караоке — на шину <c>UI</c> (группа «Интерфейс»). В headless — no-op.
    /// </summary>
    /// <param name="cue">Звук <see cref="HubCue"/>.</param>
    /// <param name="volumeDb">Дополнительная громкость в dB.</param>
    /// <param name="pitchScale">Множитель высоты/скорости (1 — норма).</param>
    /// <param name="variant">Вариант тембра (−1 — выбрать детерминированно; для <see cref="HubCue.StepTile"/> 0..3).</param>
    public static void PlayHubCue(HubCue cue, float volumeDb = 0f, float pitchScale = 1f, int variant = -1)
    {
        Instance?.HandlePlayHubCue(cue, volumeDb, pitchScale, variant);
    }

    /// <summary>
    /// Запускает (или переключает) бесшовный луп аккомпанемента песни караоке на шине <c>Menu</c>
    /// (группа «Музыка / меню»). Луп бейкается лениво при первом запуске песни; в headless — no-op.
    /// </summary>
    /// <param name="songIndex">Индекс песни (нормализуется по каталогу).</param>
    /// <param name="volumeDb">Дополнительная громкость в dB.</param>
    public static void PlayKaraokeLoop(int songIndex, float volumeDb = 0f)
    {
        Instance?.HandlePlayKaraokeLoop(songIndex, volumeDb);
    }

    /// <summary>Останавливает луп аккомпанемента караоке (если играл). В headless — no-op.</summary>
    public static void StopKaraokeLoop()
    {
        Instance?.HandleStopKaraokeLoop();
    }

    /// <summary>Запускает absorb-стем портала и дакинг эмбиента (вызывается на старте перехода).</summary>
    /// <param name="absorbSeconds">Длительность поглощения, с.</param>
    public static void PlayPortalAbsorb(float absorbSeconds = PortalSynth.DefaultAbsorbSeconds)
    {
        Instance?.HandlePortalAbsorb(absorbSeconds);
    }

    /// <summary>Пик перехода: impact + бесшовный hold-луп.</summary>
    public static void PlayPortalReachPeak()
    {
        Instance?.HandlePortalReachPeak();
    }

    /// <summary>Начало раскрытия: release-стем с хвостом (или мягкое гашение без бума при отмене).</summary>
    /// <param name="releaseSeconds">Длительность раскрытия, с.</param>
    /// <param name="aborted">true — абортивный release (Continue не загрузился): без бум-стема.</param>
    public static void PlayPortalBeginRelease(float releaseSeconds = PortalSynth.DefaultReleaseSeconds, bool aborted = false)
    {
        Instance?.HandlePortalBeginRelease(releaseSeconds, aborted);
    }

    /// <summary>Раскрытие завершено (хвост release продолжает звучать, дакинг уже снят).</summary>
    public static void PlayPortalEnd()
    {
        Instance?.HandlePortalEnd();
    }

    /// <summary>Переход отменён (<c>Stop()</c>): жёсткое затухание стемов за 40 мс и снятие дакинга.</summary>
    public static void PlayPortalCancel()
    {
        Instance?.HandlePortalCancel();
    }

    /// <summary>Запускает/останавливает луп эмбиента меню (шина Menu).</summary>
    /// <param name="enabled">true — играть, false — плавно погасить.</param>
    /// <param name="seed">Сид мира/планеты для вариации (используется при первом бейке).</param>
    /// <param name="fadeSeconds">Длительность фейда, с.</param>
    public static void SetMenuAmbience(bool enabled, ulong seed = 0UL, float fadeSeconds = 1f)
    {
        Instance?.HandleSetMenuAmbience(enabled, seed, fadeSeconds);
    }

    /// <summary>Запускает/останавливает луп тихого космического эмбиента и планировщик плазменных событий.</summary>
    /// <param name="enabled">true — играть, false — плавно погасить.</param>
    /// <param name="seed">Сид мира для вариаций.</param>
    /// <param name="fadeSeconds">Длительность фейда, с.</param>
    public static void SetSpaceAmbience(bool enabled, ulong seed = 0UL, float fadeSeconds = 1.5f)
    {
        Instance?.HandleSetSpaceAmbience(enabled, seed, fadeSeconds);
    }

    /// <summary>Обновляет параметры двигателя/кабины (вызывается сценой полёта раз в кадр или по изменению).</summary>
    /// <param name="thrust01">Тяга 0..1.</param>
    /// <param name="speed01">Доля максимальной скорости 0..1.</param>
    /// <param name="supercruise">Активен ли суперкруиз.</param>
    /// <param name="boost">Активен ли форсаж (задел на следующий этап).</param>
    public static void SetEngineState(float thrust01, float speed01, bool supercruise, bool boost = false)
    {
        Instance?.HandleSetEngineState(thrust01, speed01, supercruise, boost);
    }

    /// <summary>Переключает логическое состояние звуковой картины (меню/полёт/планета/док).</summary>
    /// <param name="state">Целевое состояние.</param>
    /// <param name="seed">Сид мира/планеты.</param>
    /// <param name="fadeSeconds">Длительность кроссфейда; отрицательное значение — дефолт состояния.</param>
    public static void SetState(AudioState state, ulong seed = 0UL, float fadeSeconds = -1f)
    {
        Instance?.HandleSetState(state, seed, fadeSeconds);
    }

    /// <summary>
    /// Включает/выключает встроенный музыкальный проигрыватель. Когда он выключен, в меню
    /// снова звучит штатный процедурный эмбиент.
    /// </summary>
    /// <param name="enabled">true — проигрыватель владеет музыкой, false — штатный эмбиент.</param>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void SetMusicEnabled(bool enabled, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        var model = new MusicPlayerModel(SettingsStore.Current.Music);
        if (model.SetEnabled(enabled) && save)
        {
            SettingsStore.MarkDirty();
        }

        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Выбирает трек вручную (авто-режим по контексту выключается).</summary>
    /// <param name="track">Трек каталога.</param>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void SetMusicTrack(MusicTrackId track, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        var model = new MusicPlayerModel(SettingsStore.Current.Music);
        model.Select(track);
        if (save)
        {
            SettingsStore.MarkDirty();
        }

        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Включает/выключает авто-выбор трека по контексту (меню/хаб/полёт).</summary>
    /// <param name="autoByContext">true — трек следует за состоянием мира.</param>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void SetMusicAutoByContext(bool autoByContext, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        var model = new MusicPlayerModel(SettingsStore.Current.Music);
        if (model.SetAutoByContext(autoByContext) && save)
        {
            SettingsStore.MarkDirty();
        }

        if (Instance is { } instance)
        {
            if (autoByContext)
            {
                instance.ApplyMusicContext(instance.State);
            }

            instance.HandleRefreshFromSettings();
        }
    }

    /// <summary>Переключает play/pause проигрывателя (состояние сохраняется).</summary>
    /// <param name="playing">true — играть, false — пауза.</param>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void SetMusicPlaying(bool playing, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        var model = new MusicPlayerModel(SettingsStore.Current.Music);
        if (model.SetPlaying(playing) && save)
        {
            SettingsStore.MarkDirty();
        }

        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Переключает play/pause проигрывателя. Возвращает новое состояние.</summary>
    public static bool ToggleMusicPlayback()
    {
        SettingsStore.EnsureLoaded();
        var model = new MusicPlayerModel(SettingsStore.Current.Music);
        bool playing = model.TogglePlayback();
        SettingsStore.MarkDirty();
        Instance?.HandleRefreshFromSettings();
        return playing;
    }

    /// <summary>Следующий трек каталога (ручной выбор).</summary>
    public static void NextMusicTrack()
    {
        SettingsStore.EnsureLoaded();
        var model = new MusicPlayerModel(SettingsStore.Current.Music);
        model.Next();
        SettingsStore.MarkDirty();
        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Предыдущий трек каталога (ручной выбор).</summary>
    public static void PreviousMusicTrack()
    {
        SettingsStore.EnsureLoaded();
        var model = new MusicPlayerModel(SettingsStore.Current.Music);
        model.Previous();
        SettingsStore.MarkDirty();
        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Заново применяет настройки проигрывателя (трек, громкость, кроссфейд).</summary>
    public static void RefreshMusic()
    {
        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Меняет пользовательскую громкость группы (обновляет настройки, шины и сохраняет их).</summary>
    /// <param name="group">Группа громкости.</param>
    /// <param name="linear01">Громкость 0..1.</param>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void SetBusGroupVolume(AudioGroup group, float linear01, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        SettingsStore.Current.SetVolume(group, linear01);
        if (save)
        {
            SettingsStore.MarkDirty();
        }

        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Синоним <see cref="SetBusGroupVolume"/> для кода из документации.</summary>
    /// <param name="group">Группа громкости.</param>
    /// <param name="linear01">Громкость 0..1.</param>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void SetGroupVolume(AudioGroup group, float linear01, bool save = true)
        => SetBusGroupVolume(group, linear01, save);

    /// <summary>Текущая пользовательская громкость группы (0..1).</summary>
    /// <param name="group">Группа громкости.</param>
    public static float GetGroupVolume(AudioGroup group)
    {
        SettingsStore.EnsureLoaded();
        return SettingsStore.Current.GetVolume(group);
    }

    /// <summary>Меняет общую громкость (Master).</summary>
    /// <param name="linear01">Громкость 0..1.</param>
    /// <param name="save">Пометить настройки изменёнными.</param>
    public static void SetMasterVolume(float linear01, bool save = true)
        => SetBusGroupVolume(AudioGroup.Master, linear01, save);

    /// <summary>Включает/выключает глобальный Mute.</summary>
    /// <param name="muted">true — без звука.</param>
    /// <param name="save">Пометить настройки изменёнными.</param>
    public static void SetMuted(bool muted, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        SettingsStore.Current.Muted = muted;
        if (save)
        {
            SettingsStore.MarkDirty();
        }

        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Включает/выключает редкие космические плазменные события.</summary>
    /// <param name="enabled">true — события разрешены.</param>
    /// <param name="save">Пометить настройки изменёнными.</param>
    public static void SetSpacePlasma(bool enabled, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        SettingsStore.Current.SpacePlasma = enabled;
        if (save)
        {
            SettingsStore.MarkDirty();
        }

        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Читает <c>SettingsStore.Current</c> и заново применяет громкости/Mute к шинам.</summary>
    public static void RefreshFromSettings()
    {
        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>Текущий звуковой профиль (по настройкам, если autoload ещё не проснулся).</summary>
    public static SoundProfile CurrentSoundProfile
        => Instance?._profile ?? SoundProfileCatalog.FromKey(SettingsStore.Current.SoundProfile);

    /// <summary>
    /// Переключает звуковой профиль (<see cref="SoundProfileCatalog"/>), сохраняет выбор в настройках
    /// и пересчитывает короткие кью под новый тембр. Профиль выключен в headless — настройка всё
    /// равно запоминается.
    /// </summary>
    /// <param name="id">Идентификатор профиля.</param>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void SetSoundProfile(SoundProfileId id, bool save = true)
    {
        SettingsStore.EnsureLoaded();
        SettingsStore.Current.SoundProfile = SoundProfileCatalog.KeyOf(id);
        if (save)
        {
            SettingsStore.MarkDirty();
        }

        Instance?.HandleRefreshFromSettings();
    }

    /// <summary>
    /// Следующий несекретный профиль по кругу; из секретного профиля всегда выходит на «Классику».
    /// </summary>
    /// <param name="save">Пометить настройки изменёнными для сохранения.</param>
    public static void CycleSoundProfile(bool save = true)
    {
        SettingsStore.EnsureLoaded();
        SoundProfileId current = SoundProfileCatalog.ParseId(SettingsStore.Current.SoundProfile);
        SetSoundProfile(SoundProfileCatalog.Next(current), save);
    }

    /// <summary>Немедленно сохраняет настройки, если есть несохранённые изменения.</summary>
    public static void FlushSettings()
    {
        SettingsStore.SaveNowIfDirty();
    }

    /// <summary>Останавливает все звуки (с опциональным коротким фейдом лупов и портала).</summary>
    /// <param name="fadeSeconds">Длительность затухания; 0 — мгновенно (портал/лупы — 20–40 мс).</param>
    public static void StopAll(float fadeSeconds = 0f)
    {
        Instance?.HandleStopAll(fadeSeconds);
    }

    /// <summary>Снимок диагностики текущего экземпляра (null, если autoload отсутствует).</summary>
    public static AudioDiagnostics? GetCurrentDiagnostics() => Instance?.GetDiagnostics();

    /// <summary>Возвращает снимок диагностики аудиоподсистемы.</summary>
    public AudioDiagnostics GetDiagnostics()
    {
        int active = 0;
        foreach (AudioStreamPlayer player in _allPlayers)
        {
            if (IsInstanceValid(player) && player.Playing)
            {
                active++;
            }
        }

        var groups = new float[Enum.GetValues<AudioGroup>().Length];
        foreach (AudioGroup group in Enum.GetValues<AudioGroup>())
        {
            groups[(int)group] = _settings.GetVolume(group);
        }

        return new AudioDiagnostics
        {
            Enabled = IsAvailable,
            DisabledReason = _disabledReason,
            DriverName = _driverName,
            MixRate = _mixRate,
            OutputLatencyMs = _outputLatencyMs,
            OutputDevice = _outputDevice,
            OutputDevices = (string[])_outputDevices.Clone(),
            IsHeadless = _isHeadless,
            IsMovie = _isMovie,
            State = State,
            ActivePlayers = active,
            BankStreams = _bankStreams,
            BankBytes = _bankBytes,
            StartupBakeUiMs = _startupBakeUiMs,
            SettingsSavedCount = SettingsStore.SavedCount,
            SettingsPath = SettingsStore.DefaultPath,
            GroupVolumes = groups,
            Muted = _settings.Muted,
            SpacePlasma = _settings.SpacePlasma,
            CueCount = _cueCount,
        };
    }

    private int _bankStreams;
    private long _bankBytes;

    // ------------------------------------------------------------------ Инициализация

    private void ProbeEnvironment()
    {
        _isHeadless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless");
        _isMovie = OS.HasFeature("movie");
        try
        {
            _driverName = AudioServer.GetDriverName();
        }
        catch (Exception)
        {
            _driverName = "Unknown";
        }

        try
        {
            _mixRate = AudioServer.GetMixRate();
        }
        catch (Exception)
        {
            _mixRate = 0f;
        }

        try
        {
            _outputLatencyMs = (float)(AudioServer.GetOutputLatency() * 1000.0);
        }
        catch (Exception)
        {
            _outputLatencyMs = 0f;
        }

        try
        {
            _outputDevice = AudioServer.GetOutputDevice() ?? string.Empty;
        }
        catch (Exception)
        {
            _outputDevice = string.Empty;
        }

        try
        {
            string[]? devices = AudioServer.GetOutputDeviceList();
            _outputDevices = devices ?? Array.Empty<string>();
        }
        catch (Exception)
        {
            _outputDevices = Array.Empty<string>();
        }
    }

    private bool ComputeAudioEnabled(out string reason)
    {
        // Movie Maker пишет звук в AVI/PNG+WAV — в этом режиме звук обязателен даже при Dummy-драйвере.
        if (_isMovie)
        {
            reason = "movie";
            return true;
        }

        if (_isHeadless)
        {
            reason = "headless";
            return false;
        }

        if (string.Equals(_driverName, "Dummy", StringComparison.OrdinalIgnoreCase))
        {
            reason = "dummy-driver";
            return false;
        }

        reason = _driverName;
        return true;
    }

    private void InitBuses()
    {
        int master = AudioServer.GetBusIndex("Master");
        if (master < 0)
        {
            master = 0;
        }

        if (AudioServer.GetBusEffectCount(master) == 0)
        {
            AudioServer.AddBusEffect(
                master,
                new AudioEffectHardLimiter { CeilingDb = -1.0f, PreGainDb = 0.0f, Release = 0.1f },
                0);
        }

        _busIndex[(int)AudioBusId.Master] = master;
        foreach (AudioBusId bus in AudioMixMath.GetBuses())
        {
            if (bus == AudioBusId.Master)
            {
                continue;
            }

            string name = AudioMixMath.BusName(bus);
            int index = AudioServer.GetBusIndex(name);
            if (index < 0)
            {
                index = AudioServer.BusCount;
                AudioServer.AddBus(index);
                AudioServer.SetBusName(index, name);
                AudioServer.SetBusSend(index, "Master");
            }

            _busIndex[(int)bus] = index;
        }

        Log.Info("Audio", $"шины: {string.Join(", ", AudioMixMath.GetBuses())}; Master + HardLimiter (−1 dB).");
    }

    private void CreatePlayers()
    {
        for (int i = 0; i < UiPoolSize; i++)
        {
            _uiPlayers[i] = CreatePlayer($"UiVoice{i}");
        }

        for (int i = 0; i < SfxPoolSize; i++)
        {
            _sfxPlayers[i] = CreatePlayer($"SfxVoice{i}");
        }

        for (int i = 0; i < SpatialPoolSize; i++)
        {
            _spatialPlayers[i] = CreatePlayer($"SpatialVoice{i}", "UI");
        }

        _portalAbsorbPlayer = CreatePlayer("PortalAbsorb", "Portal");
        _portalImpactPlayer = CreatePlayer("PortalImpact", "Portal");
        _portalReleasePlayer = CreatePlayer("PortalRelease", "Portal");
        _karaokePlayer = CreatePlayer("KaraokeLoop", "Menu");
        _portalHold = new FadeChannel(CreatePlayer("PortalHold", "Portal"));
        _menuChannel = new FadeChannel(CreatePlayer("MenuLoop", "Menu"));
        _menuPreviewChannel = new FadeChannel(CreatePlayer("MenuPreviewLoop", "Menu"));
        _spaceChannel = new FadeChannel(CreatePlayer("SpaceLoop", "Space"));
        _cockpitChannel = new FadeChannel(CreatePlayer("CockpitLoop", "Flight"));
        _engineChannel = new FadeChannel(CreatePlayer("EngineLoop", "Flight"));
        for (int i = 0; i < MusicChannelCount; i++)
        {
            _musicChannels[i] = new FadeChannel(CreatePlayer($"MusicLoop{i}", "Menu"));
        }

        _fadeChannels = new[]
        {
            _portalHold, _menuChannel, _menuPreviewChannel, _spaceChannel, _cockpitChannel, _engineChannel,
            _musicChannels[0], _musicChannels[1],
        };
    }

    private AudioStreamPlayer CreatePlayer(string name, string bus = "Master")
    {
        var player = new AudioStreamPlayer
        {
            Name = name,
            ProcessMode = ProcessModeEnum.Always,
            MaxPolyphony = 1,
            Bus = bus,
            VolumeDb = 0f,
        };
        AddChild(player);
        _allPlayers.Add(player);
        return player;
    }

    private void SubscribeWarpEvents()
    {
        _warp = GetNodeOrNull<WarpOverlay>(WarpOverlayPath);
        if (_warp == null)
        {
            return;
        }

        _warp.TransitionStarted += HandleWarpTransitionStarted;
        _warp.PeakReached += HandleWarpPeakReached;
        _warp.ReleaseStarted += HandleWarpReleaseStarted;
        _warp.TransitionCompleted += HandleWarpTransitionCompleted;
        _warp.TransitionStopped += HandleWarpTransitionStopped;
    }

    private void UnsubscribeWarpEvents()
    {
        if (_warp == null)
        {
            return;
        }

        _warp.TransitionStarted -= HandleWarpTransitionStarted;
        _warp.PeakReached -= HandleWarpPeakReached;
        _warp.ReleaseStarted -= HandleWarpReleaseStarted;
        _warp.TransitionCompleted -= HandleWarpTransitionCompleted;
        _warp.TransitionStopped -= HandleWarpTransitionStopped;
        _warp = null;
    }

    private void HandleWarpTransitionStarted(float absorbSeconds, float releaseSeconds)
    {
        _ = releaseSeconds;
        HandlePortalAbsorb(absorbSeconds);
    }

    private void HandleWarpPeakReached()
    {
        HandlePortalReachPeak();
    }

    private void HandleWarpReleaseStarted(float releaseSeconds, bool aborted)
    {
        HandlePortalBeginRelease(releaseSeconds, aborted);
    }

    private void HandleWarpTransitionCompleted()
    {
        HandlePortalEnd();
    }

    private void HandleWarpTransitionStopped()
    {
        HandlePortalCancel();
    }

    // ------------------------------------------------------------------ Бейк и кэш потоков

    private void BakeStartupUi()
    {
        var sw = Stopwatch.StartNew();
        SoundProfile profile = _profile;
        foreach (UiCue cue in StartupUiCues)
        {
            UiCue captured = cue;
            string key = "ui_" + captured.ToString().ToLowerInvariant();
            _uiStreams[(int)captured] = BakeSyncStream(key, false, () => SoundProfileSynth.RenderUi(profile, captured));
        }

        for (int variant = 0; variant < UiSynth.TypeVariantCount; variant++)
        {
            int captured = variant;
            _typeStreams[variant] = BakeSyncStream(
                $"ui_type_{variant}",
                false,
                () => SoundProfileSynth.RenderUi(profile, UiCue.Type, captured));
        }

        sw.Stop();
        _startupBakeUiMs = sw.Elapsed.TotalMilliseconds;
    }

    private static AudioStreamWav CreateStream(byte[] pcm, int sampleRate, int channels, int frames, bool loop)
    {
        var wav = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = sampleRate,
            Stereo = channels == 2,
            Data = pcm,
        };
        if (loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = frames;
        }

        return wav;
    }

    private AudioStreamWav BakeSyncStream(string key, bool loop, Func<PcmBuffer> factory)
    {
        PcmBuffer buffer = factory();
        byte[] pcm = PcmEncoder.Encode16Le(buffer);
        AudioStreamWav stream = CreateStream(pcm, buffer.SampleRate, buffer.Channels, buffer.Frames, loop);
        _streams[key] = stream;
        _bankStreams++;
        _bankBytes += pcm.Length;
        return stream;
    }

    private void EnqueueBake(string key, bool loop, Func<PcmBuffer> factory, bool profileScoped = false)
    {
        if (!IsAvailable || _streams.ContainsKey(key) || _pending.Contains(key))
        {
            return;
        }

        int generation = _bakeGeneration;
        _pending.Add(key);
        Task.Run(() =>
        {
            try
            {
                PcmBuffer buffer = factory();
                byte[] pcm = PcmEncoder.Encode16Le(buffer);
                _bakedQueue.Enqueue(new BakedClip(
                    key,
                    loop,
                    buffer.SampleRate,
                    buffer.Channels,
                    buffer.Frames,
                    pcm,
                    null,
                    generation,
                    profileScoped));
            }
            catch (Exception ex)
            {
                _bakedQueue.Enqueue(new BakedClip(
                    key,
                    loop,
                    0,
                    0,
                    0,
                    Array.Empty<byte>(),
                    ex.Message,
                    generation,
                    profileScoped));
            }
        });
    }

    private void DrainBakedQueue()
    {
        while (_bakedQueue.TryDequeue(out BakedClip? job))
        {
            _pending.Remove(job.Key);
            if (job.ProfileScoped && job.ProfileGeneration != _bakeGeneration)
            {
                // Профиль сменился, пока клип считался: результат устарел, досчитаем по требованию.
                continue;
            }

            if (job.Error != null)
            {
                Log.Warning("Audio", $"Фоновый бейк «{job.Key}» не удался: {job.Error}");
                continue;
            }

            if (_streams.ContainsKey(job.Key))
            {
                continue; // Уже досчитан синхронно по требованию.
            }

            AudioStreamWav stream = CreateStream(job.Pcm, job.SampleRate, job.Channels, job.Frames, job.Loop);
            _streams[job.Key] = stream;
            _bankStreams++;
            _bankBytes += job.Pcm.Length;
            OnStreamReady(job.Key, stream);
        }
    }

    private void OnStreamReady(string key, AudioStreamWav stream)
    {
        if (TryParseMusicKey(key, out MusicTrackId musicTrack))
        {
            if (_musicRequestedTrack == musicTrack
                && _settings.Music is { Enabled: true, Playing: true })
            {
                StartMusicStream(musicTrack, stream, _settings.Music.CrossfadeSeconds);
            }

            return;
        }

        switch (key)
        {
            case PortalAbsorbKey:
                _portalAbsorbStream = stream;
                break;
            case PortalHoldKey:
                _portalHoldStream = stream;
                break;
            case PortalImpactKey:
                _portalImpactStream = stream;
                break;
            case PortalReleaseKey:
                _portalReleaseStream = stream;
                break;
            case MenuPreviewKey:
                _menuPreviewStream = stream;
                if (_menuWanted && !_menuChannel.Player.Playing
                    && (!_menuPreviewChannel.Player.Playing || _menuPreviewChannel.Target <= 0f))
                {
                    FadeInLoop(_menuPreviewChannel, stream, _menuFadeSeconds);
                    Log.Info("Audio", "меню: превью-луп запущен, полный эмбиент досчитывается в фоне.");
                }

                break;
            case MenuLoopKey:
                if (_menuWanted)
                {
                    if (_menuChannel.Player.Playing && _menuChannel.Target > 0f)
                    {
                        // Полный луп уже играет (например, превью не успело или повторный вход).
                        _ = stream;
                    }
                    else
                    {
                        FadeInLoop(_menuChannel, stream, MathF.Max(_menuFadeSeconds, MenuPreviewCrossfadeSeconds));
                    }

                    StopLoop(_menuPreviewChannel, MenuPreviewCrossfadeSeconds);
                    Log.Info("Audio", $"эмбиент меню готов и запущен (фоновый бейк, {_streams.Count} потоков в банке).");
                }

                break;
            case SpaceLoopKey:
                if (_spaceWanted && !_spaceChannel.Player.Playing)
                {
                    FadeInLoop(_spaceChannel, stream, _spaceFadeSeconds);
                }

                break;
            case CockpitKey:
                _cockpitStream = stream;
                if (_flightActive)
                {
                    FadeInLoop(_cockpitChannel, stream, _flightFadeSeconds);
                }

                break;
            case EngineKey:
                _engineStream = stream;
                if (_flightActive)
                {
                    FadeInLoop(_engineChannel, stream, _flightFadeSeconds);
                }

                break;
        }
    }

    private void EnsurePortalClipsSync()
    {
        _portalAbsorbStream ??= BakeSyncStream(PortalAbsorbKey, false, () => AudioBank.RenderPortalAbsorb());
        _portalHoldStream ??= BakeSyncStream(PortalHoldKey, true, () => AudioBank.RenderPortalHold());
        _portalImpactStream ??= BakeSyncStream(PortalImpactKey, false, () => AudioBank.RenderPortalImpact());
        _portalReleaseStream ??= BakeSyncStream(PortalReleaseKey, false, () => AudioBank.RenderPortalRelease());
    }

    private void EnsureFlightBakes()
    {
        if (_cockpitStream == null)
        {
            EnqueueBake(CockpitKey, true, () => AudioBank.RenderCockpitHum());
        }

        if (_engineStream == null)
        {
            EnqueueBake(EngineKey, true, () => AudioBank.RenderEngineThrust(1.0f));
        }
    }

    private void EnsureSpaceEventsBaked()
    {
        for (int cue = 0; cue < 3; cue++)
        {
            for (int variant = 0; variant < SpaceEventVariantCount; variant++)
            {
                if (_spaceEvents[cue, variant] != null)
                {
                    continue;
                }

                int capturedCue = cue;
                int capturedVariant = variant;
                string key = SpaceEventKey((SfxCue)cue, capturedVariant);
                SoundProfile profile = _profile;
                EnqueueBake(
                    key,
                    false,
                    () => SoundProfileSynth.RenderSpaceEvent(profile, (SfxCue)capturedCue, capturedVariant),
                    profileScoped: true);
            }
        }
    }

    private static string SpaceEventKey(SfxCue cue, int variant) => cue switch
    {
        SfxCue.PlasmaWhistler => variant == 0 ? "plasma_whistler" : $"plasma_whistler_{variant}",
        SfxCue.PlasmaChorus => variant == 0 ? "plasma_chorus" : $"plasma_chorus_{variant}",
        SfxCue.PlasmaCrackle => variant == 0 ? "plasma_crackle" : $"plasma_crackle_{variant}",
        _ => "plasma_whistler",
    };

    private AudioStreamWav? GetSpaceEventStream(SfxCue cue, int variant)
    {
        int cueIndex = (int)cue;
        if (cueIndex < 0 || cueIndex >= 3)
        {
            return null;
        }

        int v = ((variant % SpaceEventVariantCount) + SpaceEventVariantCount) % SpaceEventVariantCount;
        AudioStreamWav? stream = _spaceEvents[cueIndex, v];
        if (stream != null)
        {
            return stream;
        }

        string key = SpaceEventKey(cue, v);
        if (_streams.TryGetValue(key, out AudioStreamWav? cached))
        {
            _spaceEvents[cueIndex, v] = cached;
            return cached;
        }

        // Короткие события (< 10 мс) досчитываем синхронно, если фоновый бейк ещё не успел.
        SoundProfile profile = _profile;
        stream = BakeSyncStream(key, false, () => SoundProfileSynth.RenderSpaceEvent(profile, cue, v));
        _spaceEvents[cueIndex, v] = stream;
        return stream;
    }

    private AudioStreamWav? GetSpaceEventStreamForMix(SfxCue cue, int variant)
    {
        return AcousticEnvironment.ForState(State).IsVacuum
            ? GetHullSpaceEventStream(cue, variant)
            : GetSpaceEventStream(cue, variant);
    }

    private AudioStreamWav? GetHullSpaceEventStream(SfxCue cue, int variant)
    {
        int cueIndex = (int)cue;
        if (cueIndex < 0 || cueIndex >= 3)
        {
            return null;
        }

        int v = ((variant % SpaceEventVariantCount) + SpaceEventVariantCount) % SpaceEventVariantCount;
        if (_hullSpaceEvents[cueIndex, v] is AudioStreamWav cached)
        {
            return cached;
        }

        AudioStreamWav? raw = GetSpaceEventStream(cue, v);
        if (raw == null)
        {
            return null;
        }

        PcmBuffer? buffer = DecodeStream(raw);
        if (buffer == null)
        {
            return null;
        }

        AcousticTransmission hull = AcousticEnvironment.Vacuum.Resolve(SoundRoute.HullStructural);
        PcmBuffer processed = AcousticEnvironment.Apply(buffer, hull);
        if (processed.Peak() <= 1e-5f)
        {
            return null;
        }

        byte[] pcm = PcmEncoder.Encode16Le(processed);
        AudioStreamWav stream = CreateStream(pcm, processed.SampleRate, processed.Channels, processed.Frames, false);
        _hullSpaceEvents[cueIndex, v] = stream;
        _bankStreams++;
        _bankBytes += pcm.Length;
        return stream;
    }

    private static PcmBuffer? DecodeStream(AudioStreamWav? stream)
    {
        if (stream == null)
        {
            return null;
        }

        byte[] data = stream.Data;
        if (data == null || data.Length < 2)
        {
            return null;
        }

        int channels = stream.Stereo ? 2 : 1;
        float[] decoded = PcmEncoder.Decode16Le(data, channels, out int frames);
        if (frames <= 0)
        {
            return null;
        }

        if (channels == 1)
        {
            var mono = new float[frames];
            Array.Copy(decoded, mono, frames);
            return new PcmBuffer(stream.MixRate, 1, mono);
        }

        var left = new float[frames];
        var right = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            left[i] = decoded[i * 2];
            right[i] = decoded[(i * 2) + 1];
        }

        return new PcmBuffer(stream.MixRate, 2, left, right);
    }

    private AudioStreamWav? GetSpatialStream(
        string clipId,
        float azimuthRad,
        float elevationRad,
        float distance,
        AudioStreamWav? rawStream,
        SoundRoute route)
    {
        if (rawStream == null)
        {
            return null;
        }

        float safeAzimuth = float.IsFinite(azimuthRad) ? azimuthRad : 0f;
        float safeElevation = float.IsFinite(elevationRad) ? elevationRad : 0f;
        float safeDistance = float.IsFinite(distance) && distance > 0f ? distance : 0f;
        int azIndex = Math.Clamp(
            (int)MathF.Round(safeAzimuth / SpatialAzimuthStep), -SpatialAzimuthMaxIndex, SpatialAzimuthMaxIndex);
        int elIndex = Math.Clamp(
            (int)MathF.Round(safeElevation / SpatialElevationStep), -SpatialElevationMaxIndex, SpatialElevationMaxIndex);
        int distIndex = Math.Clamp(
            (int)MathF.Round(safeDistance / SpatialDistanceStep), 0, SpatialDistanceMaxIndex);

        AcousticEnvironment env = AcousticEnvironment.ForState(State);
        var key = new SpatialCacheKey(clipId, azIndex, elIndex, distIndex, env.Space, route);
        if (_spatialCache.TryGetValue(key, out AudioStreamWav? cached))
        {
            return cached;
        }

        PcmBuffer? buffer = DecodeStream(rawStream);
        if (buffer == null)
        {
            return null;
        }

        float qAz = azIndex * SpatialAzimuthStep;
        float qEl = elIndex * SpatialElevationStep;
        float qDist = distIndex * SpatialDistanceStep;

        // Бортовые/радио-маршруты идут напрямую (без вакуумного приглушения); внешние — через среду.
        if (route != SoundRoute.Radio && route != SoundRoute.Onboard)
        {
            AcousticTransmission transmission = env.Resolve(route, qDist);
            if (!transmission.IsAudible)
            {
                return null;
            }

            buffer = AcousticEnvironment.Apply(buffer, transmission);
            if (buffer.Peak() <= 1e-5f)
            {
                return null;
            }
        }

        PcmBuffer spatial = _hrtf.Spatialize(buffer, qAz, qEl, qDist, 1f);
        if (spatial.Peak() <= 1e-5f)
        {
            return null;
        }

        byte[] pcm = PcmEncoder.Encode16Le(spatial);
        AudioStreamWav stream = CreateStream(pcm, spatial.SampleRate, 2, spatial.Frames, false);
        if (_spatialCache.Count >= SpatialCacheLimit)
        {
            _spatialCache.Clear();
        }

        _spatialCache[key] = stream;
        _bankStreams++;
        _bankBytes += pcm.Length;
        return stream;
    }

    private bool PlaySpatialStream(AudioStreamWav? stream, string bus, float volumeDb, float pitchScale)
    {
        if (stream == null)
        {
            return false;
        }

        int slot = _spatialPoolIndex++ % _spatialPlayers.Length;
        AudioStreamPlayer player = _spatialPlayers[slot];
        player.Stop();
        player.Stream = stream;
        player.Bus = bus;
        player.VolumeDb = float.IsFinite(volumeDb) ? volumeDb : 0f;
        player.PitchScale = Mathf.Clamp(float.IsFinite(pitchScale) ? pitchScale : 1f, 0.25f, 4f);
        player.Play();
        return true;
    }

    private AudioStreamWav? GetUiStream(UiCue cue, int variant)
    {
        if (cue == UiCue.Type)
        {
            int v = ((variant % UiSynth.TypeVariantCount) + UiSynth.TypeVariantCount) % UiSynth.TypeVariantCount;
            if (_typeStreams[v] == null)
            {
                int captured = v;
                SoundProfile profile = _profile;
                _typeStreams[v] = BakeSyncStream(
                    $"ui_type_{v}",
                    false,
                    () => SoundProfileSynth.RenderUi(profile, UiCue.Type, captured));
            }

            return _typeStreams[v];
        }

        AudioStreamWav? stream = _uiStreams[(int)cue];
        if (stream != null)
        {
            return stream;
        }

        string key = "ui_" + cue.ToString().ToLowerInvariant();
        SoundProfile cueProfile = _profile;
        stream = BakeSyncStream(key, false, () => SoundProfileSynth.RenderUi(cueProfile, cue));
        _uiStreams[(int)cue] = stream;
        return stream;
    }

    // ------------------------------------------------------------------ UI / SFX / One-shot

    private static float UiThrottleSeconds(UiCue cue) => cue switch
    {
        UiCue.Hover => HoverThrottleSeconds,
        UiCue.Type => TypeThrottleSeconds,
        UiCue.Slider => SliderThrottleSeconds,
        _ => 0f,
    };

    private bool PassUiThrottle(UiCue cue)
    {
        float throttle = UiThrottleSeconds(cue);
        int cueIndex = (int)cue;
        if (throttle > 0f && _time - _uiLastTime[cueIndex] < throttle)
        {
            return false;
        }

        _uiLastTime[cueIndex] = _time;
        return true;
    }

    private static string UiClipKey(UiCue cue, int variant) => variant == 0
        ? $"ui:{cue}"
        : $"ui:{cue}:{variant}";

    private void HandlePlayUi(UiCue cue, float volumeOffsetDb)
    {
        _cueCount++;
        if (!IsAvailable || !PassUiThrottle(cue))
        {
            return;
        }

        int variant = cue == UiCue.Type ? _uiRng.NextInt(UiSynth.TypeVariantCount) : 0;
        AudioStreamWav? stream = GetUiStream(cue, variant);
        if (stream == null)
        {
            return;
        }

        float cents = cue switch
        {
            UiCue.Hover => _uiRng.NextFloat(-40f, 40f),
            UiCue.Click => _uiRng.NextFloat(-25f, 25f),
            UiCue.Back => _uiRng.NextFloat(-20f, 20f),
            UiCue.ToggleOn or UiCue.ToggleOff => _uiRng.NextFloat(-15f, 15f),
            UiCue.Slider => _uiRng.NextFloat(-20f, 20f),
            UiCue.PanelOpen or UiCue.PanelClose => _uiRng.NextFloat(-10f, 10f),
            _ => 0f,
        };
        float jitterDb = _uiRng.NextFloat(-UiGainJitterDb, UiGainJitterDb);
        float pitch = MathF.Pow(2f, cents / 1200f);
        float volumeDb = volumeOffsetDb + jitterDb;

        // Важные бортовые сигналы (карта/захват/тревоги) позиционируются HRTF; вакуум их не глушит.
        if (TryGetUiSpatialPreset(cue, out float azimuth, out float elevation, out float distance))
        {
            AudioStreamWav? spatial = GetSpatialStream(
                UiClipKey(cue, variant), azimuth, elevation, distance, stream, SoundRoute.Onboard);
            if (PlaySpatialStream(spatial, "UI", volumeDb, pitch))
            {
                return;
            }
        }

        int slot = _uiPoolIndex++ % _uiPlayers.Length;
        AudioStreamPlayer player = _uiPlayers[slot];
        player.Stop();
        player.Stream = stream;
        player.Bus = "UI";
        player.VolumeDb = volumeDb;
        player.PitchScale = pitch;
        player.Play();
    }

    private void HandlePlayUiSpatial(UiCue cue, float azimuthRad, float elevationRad, float distance, float volumeOffsetDb)
    {
        _cueCount++;
        if (!IsAvailable || !PassUiThrottle(cue))
        {
            return;
        }

        int variant = cue == UiCue.Type ? _uiRng.NextInt(UiSynth.TypeVariantCount) : 0;
        AudioStreamWav? stream = GetUiStream(cue, variant);
        if (stream == null)
        {
            return;
        }

        float jitterDb = _uiRng.NextFloat(-UiGainJitterDb, UiGainJitterDb);
        AudioStreamWav? spatial = GetSpatialStream(
            UiClipKey(cue, variant), azimuthRad, elevationRad, distance, stream, SoundRoute.Onboard);
        PlaySpatialStream(spatial, "UI", volumeOffsetDb + jitterDb, 1f);
    }

    private bool TryGetUiSpatialPreset(UiCue cue, out float azimuth, out float elevation, out float distance)
    {
        switch (cue)
        {
            case UiCue.MapPing:
                azimuth = -0.45f;
                elevation = -0.10f;
                distance = 1.0f;
                return true;
            case UiCue.TargetLock:
                azimuth = 0.30f;
                elevation = 0.05f;
                distance = 1.0f;
                return true;
            case UiCue.FuelWarning:
                azimuth = 0f;
                elevation = 0.15f;
                distance = 1.0f;
                return true;
            case UiCue.ScannerContact:
                azimuth = _uiRng.NextFloat(-0.5f, 0.5f);
                elevation = 0f;
                distance = 1.0f;
                return true;
            case UiCue.DockingComplete:
                azimuth = -0.2f;
                elevation = -0.15f;
                distance = 1.25f;
                return true;
            default:
                azimuth = 0f;
                elevation = 0f;
                distance = 1f;
                return false;
        }
    }

    private AudioStreamWav? GetVoiceStream(VoiceBlipKind kind, int variant)
    {
        int ki = (int)kind;
        int v = ((variant % UiSynth.VoiceVariantCount) + UiSynth.VoiceVariantCount) % UiSynth.VoiceVariantCount;
        if (_voiceStreams[ki, v] is AudioStreamWav cached)
        {
            return cached;
        }

        AudioStreamWav stream = BakeSyncStream(
            $"ui_voice_{kind.ToString().ToLowerInvariant()}_{v}",
            false,
            () => SoundProfileSynth.RenderVoiceBlip(_profile, kind, v));
        _voiceStreams[ki, v] = stream;
        return stream;
    }

    private bool TryBeginVoiceBlip(VoiceBlipKind kind)
    {
        _cueCount++;
        if (!IsAvailable || !Enum.IsDefined(kind))
        {
            return false;
        }

        int ki = (int)kind;
        if (_time - _voiceLastTime[ki] < VoiceThrottleSeconds)
        {
            return false;
        }

        _voiceLastTime[ki] = _time;
        return true;
    }

    private void HandlePlayVoiceBlip(VoiceBlipKind kind, int variant, float volumeDb)
    {
        if (!TryBeginVoiceBlip(kind))
        {
            return;
        }

        // NPC-реплика в хабе: лёгкий детерминированный HRTF-разброс по стерео (слева/справа/центр).
        float azimuth = _voiceRng.NextFloat(-VoiceSpatialAzimuthRange, VoiceSpatialAzimuthRange);
        PlayVoiceSpatialInternal(kind, variant, azimuth, 0f, 1f, volumeDb);
    }

    private void HandlePlayVoiceSpatial(
        VoiceBlipKind kind,
        int variant,
        float azimuthRad,
        float elevationRad,
        float distance,
        float volumeDb)
    {
        if (!TryBeginVoiceBlip(kind))
        {
            return;
        }

        PlayVoiceSpatialInternal(kind, variant, azimuthRad, elevationRad, distance, volumeDb);
    }

    private void PlayVoiceSpatialInternal(
        VoiceBlipKind kind,
        int variant,
        float azimuthRad,
        float elevationRad,
        float distance,
        float volumeDb)
    {
        AudioStreamWav? raw = GetVoiceStream(kind, variant);
        if (raw == null)
        {
            return;
        }

        int v = ((variant % UiSynth.VoiceVariantCount) + UiSynth.VoiceVariantCount) % UiSynth.VoiceVariantCount;
        string clipKey = $"voice:{kind}:{v}";
        AudioStreamWav? spatial = GetSpatialStream(clipKey, azimuthRad, elevationRad, distance, raw, SoundRoute.Onboard);
        PlaySpatialStream(spatial, "UI", volumeDb, 1f);
    }

    private void HandlePlaySfx(SfxCue cue, float volumeDb, float pitchScale)
    {
        _cueCount++;
        if (!IsAvailable)
        {
            return;
        }

        int variant = _sfxRng.NextInt(SpaceEventVariantCount);
        AudioStreamWav? stream = GetSpaceEventStreamForMix(cue, variant);
        if (stream == null)
        {
            return;
        }

        PlayOnPool(stream, "Space", volumeDb + SpaceEventVolumeDb, pitchScale);
    }

    private void HandlePlaySfxSpatial(
        SfxCue cue,
        float azimuthRad,
        float elevationRad,
        float distance,
        float volumeDb,
        float pitchScale)
    {
        _cueCount++;
        if (!IsAvailable)
        {
            return;
        }

        int variant = _sfxRng.NextInt(SpaceEventVariantCount);
        AudioStreamWav? raw = GetSpaceEventStream(cue, variant);
        if (raw == null)
        {
            return;
        }

        AcousticEnvironment env = AcousticEnvironment.ForState(State);
        SoundRoute route = env.IsVacuum ? SoundRoute.HullStructural : SoundRoute.Airborne;
        string clipKey = $"sfx:{cue}:{variant}";
        AudioStreamWav? spatial = GetSpatialStream(clipKey, azimuthRad, elevationRad, distance, raw, route);
        PlaySpatialStream(spatial, "Space", volumeDb + SpaceEventVolumeDb, pitchScale);
    }

    private void HandlePlayOneShot(string clipId, float volumeDb, float pitchScale)
    {
        _cueCount++;
        if (!IsAvailable || string.IsNullOrWhiteSpace(clipId))
        {
            return;
        }

        string key = clipId.Trim().ToLowerInvariant();
        switch (key)
        {
            case "plasma_whistler":
                PlayOnPool(GetSpaceEventStreamForMix(SfxCue.PlasmaWhistler, 0), "Space", volumeDb + SpaceEventVolumeDb, pitchScale);
                return;
            case "plasma_chorus":
                PlayOnPool(GetSpaceEventStreamForMix(SfxCue.PlasmaChorus, 0), "Space", volumeDb + SpaceEventVolumeDb, pitchScale);
                return;
            case "plasma_crackle":
                PlayOnPool(GetSpaceEventStreamForMix(SfxCue.PlasmaCrackle, 0), "Space", volumeDb + SpaceEventVolumeDb, pitchScale);
                return;
            case "portal_absorb":
                EnsurePortalClipsSync();
                PlayOnPool(_portalAbsorbStream, "Portal", volumeDb, pitchScale);
                return;
            case "portal_impact":
                EnsurePortalClipsSync();
                PlayOnPool(_portalImpactStream, "Portal", volumeDb, pitchScale);
                return;
            case "portal_release":
                EnsurePortalClipsSync();
                PlayOnPool(_portalReleaseStream, "Portal", volumeDb, pitchScale);
                return;
        }

        if (key.StartsWith("ui_", StringComparison.Ordinal))
        {
            foreach (UiCue cue in Enum.GetValues<UiCue>())
            {
                if (string.Equals(key, "ui_" + cue.ToString().ToLowerInvariant(), StringComparison.Ordinal))
                {
                    AudioStreamWav? stream = GetUiStream(cue, 0);
                    if (stream != null)
                    {
                        int slot = _uiPoolIndex++ % _uiPlayers.Length;
                        AudioStreamPlayer player = _uiPlayers[slot];
                        player.Stop();
                        player.Stream = stream;
                        player.Bus = "UI";
                        player.VolumeDb = volumeDb;
                        player.PitchScale = pitchScale;
                        player.Play();
                    }

                    return;
                }
            }
        }

        if (!_warnedClips.ContainsKey(key))
        {
            _warnedClips[key] = key;
            Log.Warning("Audio", $"PlayOneShot: неизвестный клип «{clipId}».");
        }
    }

    private static float HubCueThrottleSeconds(HubCue cue) => cue switch
    {
        HubCue.StepTile => HubStepThrottleSeconds,
        HubCue.StepLand => 0.12f,
        HubCue.DoorOpen or HubCue.DoorClose => HubDoorThrottleSeconds,
        HubCue.GateOpen or HubCue.GateClose => 0.25f,
        HubCue.KaraokeHitPerfect or HubCue.KaraokeHitGreat or HubCue.KaraokeHitGood => HubKaraokeHitThrottleSeconds,
        HubCue.KaraokeMiss => HubKaraokeMissThrottleSeconds,
        HubCue.KaraokeStart or HubCue.KaraokeCombo => 0.08f,
        _ => 0f,
    };

    private static string HubCueBus(HubCue cue) => cue switch
    {
        HubCue.StepTile or HubCue.StepLand or HubCue.DoorOpen or HubCue.DoorClose
            or HubCue.GateOpen or HubCue.GateClose => "Combat",
        _ => "UI",
    };

    private void HandlePlayHubCue(HubCue cue, float volumeDb, float pitchScale, int variant)
    {
        _cueCount++;
        if (!IsAvailable || !Enum.IsDefined(cue))
        {
            return;
        }

        int cueIndex = (int)cue;
        float throttle = HubCueThrottleSeconds(cue);
        if (throttle > 0f && _time - _hubLastTime[cueIndex] < throttle)
        {
            return;
        }

        _hubLastTime[cueIndex] = _time;
        int variantCount = HubSynth.VariantCount(cue);
        int v;
        if (variant >= 0)
        {
            v = variant % variantCount;
        }
        else
        {
            v = cue == HubCue.StepTile ? _hubRng.NextInt(variantCount) : 0;
        }

        if (v < 0 || v >= HubVariantSlots)
        {
            v = 0;
        }

        AudioStreamWav? stream = _hubStreams[cueIndex, v];
        if (stream == null)
        {
            int capturedCue = cueIndex;
            int capturedVariant = v;
            SoundProfile profile = _profile;
            stream = BakeSyncStream(
                $"hub_{cue.ToString().ToLowerInvariant()}_{v}",
                false,
                () => SoundProfileSynth.RenderHub(profile, (HubCue)capturedCue, capturedVariant));
            _hubStreams[cueIndex, v] = stream;
        }

        PlayOnPool(stream, HubCueBus(cue), volumeDb, pitchScale);
    }

    private void HandlePlayKaraokeLoop(int songIndex, float volumeDb)
    {
        _cueCount++;
        if (!IsAvailable)
        {
            return;
        }

        int index = KaraokeCatalog.NormalizeIndex(songIndex);
        AudioStreamWav? stream = _karaokeLoops[index];
        if (stream == null)
        {
            int captured = index;
            stream = BakeSyncStream($"karaoke_loop_{captured}", true, () => AudioBank.RenderKaraokeLoop(captured));
            _karaokeLoops[index] = stream;
        }

        _karaokePlayer.Stop();
        _karaokePlayer.Stream = stream;
        _karaokePlayer.Bus = "Menu";
        _karaokePlayer.VolumeDb = float.IsFinite(volumeDb) ? volumeDb : 0f;
        _karaokePlayer.PitchScale = 1f;
        _karaokePlayer.Play();
    }

    private void HandleStopKaraokeLoop()
    {
        if (!IsAvailable)
        {
            return;
        }

        _karaokePlayer.Stop();
        _karaokePlayer.Stream = null;
    }

    private void PlayOnPool(AudioStreamWav? stream, string bus, float volumeDb, float pitchScale)
    {
        if (stream == null)
        {
            return;
        }

        int slot = _sfxPoolIndex++ % _sfxPlayers.Length;
        AudioStreamPlayer player = _sfxPlayers[slot];
        player.Stop();
        player.Stream = stream;
        player.Bus = bus;
        player.VolumeDb = volumeDb;
        player.PitchScale = Mathf.Clamp(pitchScale, 0.25f, 4f);
        player.Play();
    }

    // ------------------------------------------------------------------ Портал

    private void HandlePortalAbsorb(float absorbSeconds)
    {
        _cueCount++;
        if (!IsAvailable)
        {
            return;
        }

        EnsurePortalClipsSync();
        StopCancelFade();
        float absorb = float.IsFinite(absorbSeconds) && absorbSeconds > 0f ? absorbSeconds : PortalSynth.DefaultAbsorbSeconds;
        _portalActive = true;
        SetPortalDuck(true);

        _portalAbsorbPlayer.Stop();
        _portalHold.Player.Stop();
        _portalHold.Fade = 0f;
        _portalHold.Target = 0f;
        _portalImpactPlayer.Stop();
        _portalReleasePlayer.Stop();

        _portalAbsorbPlayer.Stream = _portalAbsorbStream;
        _portalAbsorbPlayer.Bus = "Portal";
        _portalAbsorbPlayer.VolumeDb = 0f;
        _portalAbsorbPlayer.PitchScale = Mathf.Clamp(PortalSynth.DefaultAbsorbSeconds / absorb, 0.25f, 4f);
        _portalAbsorbPlayer.Play();
    }

    private void HandlePortalReachPeak()
    {
        _cueCount++;
        if (!IsAvailable)
        {
            return;
        }

        EnsurePortalClipsSync();
        StopCancelFade();

        if (_portalHoldStream != null)
        {
            StartLoopImmediate(_portalHold, _portalHoldStream, "Portal");
        }

        _portalImpactPlayer.Stop();
        _portalImpactPlayer.Stream = _portalImpactStream;
        _portalImpactPlayer.Bus = "Portal";
        _portalImpactPlayer.VolumeDb = 0f;
        _portalImpactPlayer.PitchScale = 1f;
        _portalImpactPlayer.Play();
    }

    private void HandlePortalBeginRelease(float releaseSeconds, bool aborted)
    {
        _cueCount++;
        if (!IsAvailable)
        {
            return;
        }

        EnsurePortalClipsSync();
        float release = float.IsFinite(releaseSeconds) && releaseSeconds > 0f ? releaseSeconds : PortalSynth.DefaultReleaseSeconds;
        StopLoop(_portalHold, HoldFadeSeconds);

        if (aborted)
        {
            // Абортивный release (например, Continue не загрузился): без бум-стема, мягкое гашение за 40 мс.
            BeginCancelFade(CancellationFadeSeconds);
        }
        else if (_portalReleaseStream != null)
        {
            _portalReleasePlayer.Stop();
            _portalReleasePlayer.Stream = _portalReleaseStream;
            _portalReleasePlayer.Bus = "Portal";
            _portalReleasePlayer.VolumeDb = 0f;
            _portalReleasePlayer.PitchScale = Mathf.Clamp(PortalSynth.DefaultReleaseSeconds / release, 0.25f, 4f);
            _portalReleasePlayer.Play();
        }

        SetPortalDuck(false);
    }

    private void HandlePortalEnd()
    {
        _portalActive = false;
        if (!IsAvailable)
        {
            return;
        }

        SetPortalDuck(false);
    }

    private void HandlePortalCancel()
    {
        _cueCount++;
        _portalActive = false;
        if (!IsAvailable)
        {
            return;
        }

        SnapDuckingToZero();
        BeginCancelFade(CancellationFadeSeconds);
    }

    private void BeginCancelFade(float seconds)
    {
        _cancelFadeActive = true;
        _cancelFadeDuration = MathF.Max(0.01f, seconds);
        _cancelFadeRemaining = _cancelFadeDuration;
        StopLoop(_portalHold, _cancelFadeDuration);
    }

    private void StopCancelFade()
    {
        _cancelFadeActive = false;
        _cancelFadeRemaining = 0f;
    }

    private void UpdateCancellationFade(float dt)
    {
        if (!_cancelFadeActive)
        {
            return;
        }

        _cancelFadeRemaining -= dt;
        if (_cancelFadeRemaining <= 0f)
        {
            _cancelFadeActive = false;
            _portalAbsorbPlayer.Stop();
            _portalImpactPlayer.Stop();
            _portalReleasePlayer.Stop();
            _portalAbsorbPlayer.VolumeDb = 0f;
            _portalImpactPlayer.VolumeDb = 0f;
            _portalReleasePlayer.VolumeDb = 0f;
            return;
        }

        float t = Math.Clamp(_cancelFadeRemaining / _cancelFadeDuration, 0f, 1f);
        float db = AudioMixMath.LinearToDb(MathF.Max(AudioMixMath.SilenceThreshold, t));
        if (_portalAbsorbPlayer.Playing)
        {
            _portalAbsorbPlayer.VolumeDb = db;
        }

        if (_portalImpactPlayer.Playing)
        {
            _portalImpactPlayer.VolumeDb = db;
        }

        if (_portalReleasePlayer.Playing)
        {
            _portalReleasePlayer.VolumeDb = db;
        }
    }

    // ------------------------------------------------------------------ Эмбиент меню / космос / полёт

    private void HandleSetMenuAmbience(bool enabled, ulong seed, float fadeSeconds)
    {
        _menuWanted = enabled;
        _menuSeed = seed;
        _menuFadeSeconds = MathF.Max(0.05f, fadeSeconds);
        if (!IsAvailable)
        {
            return;
        }

        if (!enabled)
        {
            StopLoop(_menuChannel, _menuFadeSeconds);
            StopLoop(_menuPreviewChannel, _menuFadeSeconds);
            return;
        }

        // Встроенный проигрыватель владеет меню-музыкой: штатный эмбиент уступает ему,
        // чтобы два пэда не наслаивались. Когда игрок выключен, ниже запускается прежний луп.
        if (_settings.Music.Enabled)
        {
            StopLoop(_menuChannel, _menuFadeSeconds);
            StopLoop(_menuPreviewChannel, _menuFadeSeconds);
            ApplyMusicContext(AudioState.Menu);
            SyncMusicFromSettings();
            return;
        }

        if (_streams.TryGetValue(MenuLoopKey, out AudioStreamWav? stream))
        {
            if (!_menuChannel.Player.Playing || _menuChannel.Target <= 0f)
            {
                FadeInLoop(_menuChannel, stream, _menuFadeSeconds);
                Log.Info("Audio", $"эмбиент меню запущен (fade {_menuFadeSeconds:0.0} с).");
            }
            else
            {
                _menuChannel.Target = 1f;
                _menuChannel.FadeSeconds = _menuFadeSeconds;
            }

            StopLoop(_menuPreviewChannel, MenuPreviewCrossfadeSeconds);
            return;
        }

        // Полный 48-секундный луп ещё считается в фоне: сначала запускаем короткий превью-луп
        // (тот же тембр, 8 с), затем кроссфейдим на полный.
        if (_menuPreviewStream != null)
        {
            if (!_menuPreviewChannel.Player.Playing || _menuPreviewChannel.Target <= 0f)
            {
                FadeInLoop(_menuPreviewChannel, _menuPreviewStream, _menuFadeSeconds);
            }
            else
            {
                _menuPreviewChannel.Target = 1f;
                _menuPreviewChannel.FadeSeconds = _menuFadeSeconds;
            }
        }
        else
        {
            EnqueueBake(MenuPreviewKey, true, () => AudioBank.RenderMenuPreview(_menuSeed));
        }

        EnqueueBake(MenuLoopKey, true, () => AudioBank.RenderMenuAmbience(_menuSeed));
    }

    // ------------------------------------------------------------------ Музыкальный проигрыватель

    private static string MusicKey(MusicTrackId track) => MusicKeyPrefix + track.ToString().ToLowerInvariant();

    private static bool TryParseMusicKey(string key, out MusicTrackId track)
    {
        track = MusicTrackId.Menu;
        return key.StartsWith(MusicKeyPrefix, StringComparison.Ordinal)
            && Enum.TryParse(key[MusicKeyPrefix.Length..], ignoreCase: true, out track)
            && MusicCatalog.IsDefined(track);
    }

    /// <summary>
    /// Синхронизирует каналы музыки с настройками: включает/выключает, ставит на паузу,
    /// запускает выбранный трек (бейк — в фоне) и кроссфейдит между треками.
    /// </summary>
    private void SyncMusicFromSettings()
    {
        if (!IsAvailable)
        {
            return;
        }

        MusicSettings music = _settings.Music;
        float fade = music.CrossfadeSeconds;
        if (!music.Enabled)
        {
            StopMusic(fade);
            if (_menuWanted)
            {
                // Возвращаем штатный эмбиент меню: проигрыватель только что уступил ему.
                HandleSetMenuAmbience(true, _menuSeed, _menuFadeSeconds);
            }

            return;
        }

        if (!music.Playing)
        {
            PauseMusic();
            return;
        }

        ResumeMusic();
        if (_musicActiveTrack == music.Track
            && _musicActiveChannel >= 0
            && _musicActiveChannel < MusicChannelCount
            && _musicChannels[_musicActiveChannel].Player.Playing)
        {
            return;
        }

        _musicRequestedTrack = music.Track;
        string key = MusicKey(music.Track);
        if (_streams.TryGetValue(key, out AudioStreamWav? stream))
        {
            StartMusicStream(music.Track, stream, fade);
            return;
        }

        MusicTrackId captured = music.Track;
        EnqueueBake(key, true, () => AudioBank.RenderMusic(captured));
    }

    private void StartMusicStream(MusicTrackId track, AudioStreamWav stream, float fadeSeconds)
    {
        int next = _musicActiveChannel < 0 ? 0 : 1 - _musicActiveChannel;
        FadeChannel incoming = _musicChannels[next];
        FadeChannel? outgoing = _musicActiveChannel >= 0 && _musicActiveChannel < MusicChannelCount
            ? _musicChannels[_musicActiveChannel]
            : null;

        // Новый трек всегда стартует с чистого канала: секунды старого лупа не протекают.
        incoming.Player.Stop();
        incoming.Player.StreamPaused = false;
        incoming.Fade = 0f;
        incoming.Target = 1f;
        FadeInLoop(incoming, stream, fadeSeconds);
        if (outgoing != null && !ReferenceEquals(outgoing, incoming))
        {
            StopLoop(outgoing, fadeSeconds);
        }

        _musicActiveChannel = next;
        _musicActiveTrack = track;
        _musicRequestedTrack = null;
        Log.Info("Audio", $"музыка: трек «{MusicCatalog.Get(track).Title}» запущен (fade {fadeSeconds:0.0} с).");
    }

    private void PauseMusic()
    {
        if (_musicActiveChannel < 0 || _musicActiveChannel >= MusicChannelCount)
        {
            return;
        }

        AudioStreamPlayer player = _musicChannels[_musicActiveChannel].Player;
        if (player.Playing)
        {
            player.StreamPaused = true;
        }
    }

    private void ResumeMusic()
    {
        if (_musicActiveChannel < 0 || _musicActiveChannel >= MusicChannelCount)
        {
            return;
        }

        AudioStreamPlayer player = _musicChannels[_musicActiveChannel].Player;
        if (player.Playing)
        {
            player.StreamPaused = false;
        }
    }

    private void StopMusic(float fadeSeconds)
    {
        foreach (FadeChannel channel in _musicChannels)
        {
            channel.Player.StreamPaused = false;
            StopLoop(channel, fadeSeconds);
        }

        _musicActiveChannel = -1;
        _musicActiveTrack = null;
        _musicRequestedTrack = null;
    }

    /// <summary>Применяет контекстный трек в авто-режиме (меню/хаб/полёт).</summary>
    private void ApplyMusicContext(AudioState state)
    {
        MusicSettings music = _settings.Music;
        if (!music.Enabled || !music.AutoByContext)
        {
            return;
        }

        MusicTrackId target = MusicCatalog.ForState(state);
        if (music.Track == target)
        {
            return;
        }

        music.Track = target;
        SettingsStore.MarkDirty();
        SyncMusicFromSettings();
    }

    private void HandleSetSpaceAmbience(bool enabled, ulong seed, float fadeSeconds)
    {
        bool wasWanted = _spaceWanted;
        _spaceWanted = enabled;
        _spaceSeed = seed;
        _spaceFadeSeconds = MathF.Max(0.05f, fadeSeconds);
        if (!IsAvailable)
        {
            return;
        }

        if (!enabled)
        {
            StopLoop(_spaceChannel, _spaceFadeSeconds);
            _nextSpaceEventTime = float.PositiveInfinity;
            return;
        }

        EnsureSpaceEventsBaked();
        if (!wasWanted)
        {
            _spaceSchedulerRng = new DeterministicRandom(SeedHelper.Combine(seed == 0UL ? AudioSeeds.SpaceRoot : seed, "audio.space.scheduler", 0UL));
            _nextSpaceEventTime = _time + (float)_spaceSchedulerRng.NextDouble(4.0, 9.0);
        }

        if (_streams.TryGetValue(SpaceLoopKey, out AudioStreamWav? stream))
        {
            if (!_spaceChannel.Player.Playing || _spaceChannel.Target <= 0f)
            {
                FadeInLoop(_spaceChannel, stream, _spaceFadeSeconds);
            }
            else
            {
                _spaceChannel.Target = 1f;
                _spaceChannel.FadeSeconds = _spaceFadeSeconds;
            }
        }
        else
        {
            EnqueueBake(SpaceLoopKey, true, () => AudioBank.RenderSpaceLoop(_spaceSeed));
        }
    }

    private void UpdateSpaceScheduler()
    {
        if (!_spaceWanted || !_settings.SpacePlasma)
        {
            return;
        }

        if (_spaceChannel.Player.Playing == false || _spaceChannel.Fade < 0.5f)
        {
            return;
        }

        if (_time < _nextSpaceEventTime)
        {
            return;
        }

        double roll = _spaceSchedulerRng.NextDouble();
        SfxCue cue = roll < 0.40 ? SfxCue.PlasmaWhistler : roll < 0.65 ? SfxCue.PlasmaChorus : SfxCue.PlasmaCrackle;
        int variant = _spaceSchedulerRng.NextInt(SpaceEventVariantCount);
        AudioStreamWav? stream = GetSpaceEventStreamForMix(cue, variant);
        if (stream != null)
        {
            PlayOnPool(stream, "Space", SpaceEventVolumeDb, 1f);
            _spaceEventCounter++;
            Log.Debug("Audio", $"плазменное событие: {cue} вариант {variant} (t={_time:0.0} с).");
        }

        _nextSpaceEventTime = _time + (float)_spaceSchedulerRng.NextDouble(8.0, 22.0);
    }

    private void HandleSetEngineState(float thrust01, float speed01, bool supercruise, bool boost)
    {
        _engineThrust01 = float.IsFinite(thrust01) ? Math.Clamp(thrust01, 0f, 1f) : 0f;
        _engineSpeed01 = float.IsFinite(speed01) ? Math.Clamp(speed01, 0f, 1f) : 0f;
        _engineSupercruise = supercruise;
        _engineBoost = boost;
    }

    private void UpdateEngineGain()
    {
        _ = _engineSpeed01;
        _ = _engineSupercruise;
        _ = _engineBoost;
        if (!_flightActive)
        {
            return;
        }

        float gain = Math.Clamp(_engineThrust01, 0.001f, 1f);
        _engineChannel.GainMultiplier = gain;
        _engineChannel.Player.PitchScale = 0.85f + (0.35f * _engineThrust01);
    }

    private void HandleSetState(AudioState state, ulong seed, float fadeSeconds)
    {
        State = state;
        if (!IsAvailable)
        {
            return;
        }

        float fade = fadeSeconds < 0f ? DefaultFadeSeconds(state) : MathF.Max(0.05f, fadeSeconds);
        switch (state)
        {
            case AudioState.Menu:
                SetFlightActive(false, fade);
                HandleSetSpaceAmbience(false, 0UL, fade);
                HandleSetMenuAmbience(true, seed, fade);
                break;
            case AudioState.Flight:
            case AudioState.Docked:
                HandleSetMenuAmbience(false, 0UL, fade);
                SetFlightActive(true, fade);
                HandleSetSpaceAmbience(true, seed, fade);
                break;
            case AudioState.Planet:
            case AudioState.Underwater:
                HandleSetMenuAmbience(false, 0UL, fade);
                SetFlightActive(true, fade);
                HandleSetSpaceAmbience(false, seed, fade);
                break;
            default:
                SetFlightActive(false, fade);
                HandleSetMenuAmbience(false, 0UL, fade);
                HandleSetSpaceAmbience(false, 0UL, fade);
                break;
        }

        if (state != AudioState.None)
        {
            ApplyMusicContext(state);
        }
    }

    private static float DefaultFadeSeconds(AudioState state) => state switch
    {
        AudioState.Menu => 0.8f,
        AudioState.Flight => 1.2f,
        AudioState.Docked => 0.8f,
        AudioState.Planet => 1.0f,
        _ => 0.8f,
    };

    private void SetFlightActive(bool active, float fadeSeconds)
    {
        _flightActive = active;
        _flightFadeSeconds = fadeSeconds;
        if (!active)
        {
            StopLoop(_cockpitChannel, fadeSeconds);
            StopLoop(_engineChannel, fadeSeconds);
            return;
        }

        EnsureFlightBakes();
        // Если фоновый бейк ещё идёт, помечаем каналы целями: OnStreamReady запустит их с этим фейдом.
        _cockpitChannel.Target = 1f;
        _cockpitChannel.FadeSeconds = fadeSeconds;
        _engineChannel.Target = 1f;
        _engineChannel.FadeSeconds = fadeSeconds;
        if (_cockpitStream != null)
        {
            if (!_cockpitChannel.Player.Playing || _cockpitChannel.Target <= 0f)
            {
                FadeInLoop(_cockpitChannel, _cockpitStream, fadeSeconds);
            }
            else
            {
                _cockpitChannel.Target = 1f;
                _cockpitChannel.FadeSeconds = fadeSeconds;
            }
        }

        if (_engineStream != null)
        {
            if (!_engineChannel.Player.Playing || _engineChannel.Target <= 0f)
            {
                FadeInLoop(_engineChannel, _engineStream, fadeSeconds);
            }
            else
            {
                _engineChannel.Target = 1f;
                _engineChannel.FadeSeconds = fadeSeconds;
            }
        }
    }

    private void HandleStopAll(float fadeSeconds)
    {
        if (!IsAvailable)
        {
            return;
        }

        foreach (AudioStreamPlayer player in _uiPlayers)
        {
            player.Stop();
        }

        foreach (AudioStreamPlayer player in _sfxPlayers)
        {
            player.Stop();
        }

        foreach (AudioStreamPlayer player in _spatialPlayers)
        {
            player.Stop();
        }

        _karaokePlayer.Stop();
        float fade = fadeSeconds <= 0f ? 0.02f : fadeSeconds;
        StopLoop(_menuChannel, fade);
        StopLoop(_menuPreviewChannel, fade);
        StopLoop(_spaceChannel, fade);
        StopLoop(_cockpitChannel, fade);
        StopLoop(_engineChannel, fade);
        StopLoop(_portalHold, fade);
        StopMusic(fade);

        if (fadeSeconds <= 0f)
        {
            StopAllPlayersImmediate();
        }
        else
        {
            _portalAbsorbPlayer.Stop();
            _portalImpactPlayer.Stop();
            _portalReleasePlayer.Stop();
            _portalAbsorbPlayer.VolumeDb = 0f;
            _portalImpactPlayer.VolumeDb = 0f;
            _portalReleasePlayer.VolumeDb = 0f;
        }

        _portalActive = false;
        _menuWanted = false;
        _spaceWanted = false;
        _flightActive = false;
        _nextSpaceEventTime = float.PositiveInfinity;
        State = AudioState.None;
        SnapDuckingToZero();
    }

    private void StopAllPlayersImmediate()
    {
        foreach (AudioStreamPlayer player in _allPlayers)
        {
            if (IsInstanceValid(player))
            {
                player.Stop();
            }
        }

        foreach (FadeChannel channel in _fadeChannels)
        {
            channel.Fade = 0f;
            channel.Target = 0f;
        }

        _cancelFadeActive = false;
    }

    // ------------------------------------------------------------------ Циклы фейдов

    private static float ChannelDb(FadeChannel channel)
    {
        float linear = Math.Clamp(channel.Fade * channel.BaseGain * channel.GainMultiplier, AudioMixMath.SilenceThreshold, 4f);
        return AudioMixMath.LinearToDb(linear);
    }

    private void FadeInLoop(FadeChannel channel, AudioStreamWav stream, float fadeSeconds)
    {
        channel.Player.Stream = stream;
        channel.FadeSeconds = MathF.Max(0.02f, fadeSeconds);
        if (channel.Fade <= 0.0001f)
        {
            channel.Fade = 0f;
        }

        channel.Target = 1f;
        channel.Player.VolumeDb = ChannelDb(channel);
        if (!channel.Player.Playing)
        {
            channel.Player.Play();
        }
    }

    private void StartLoopImmediate(FadeChannel channel, AudioStreamWav stream, string bus)
    {
        channel.Player.Stop();
        channel.Player.Stream = stream;
        channel.Player.Bus = bus;
        channel.Player.PitchScale = 1f;
        channel.Fade = 1f;
        channel.Target = 1f;
        channel.BaseGain = 1f;
        channel.GainMultiplier = 1f;
        channel.Player.VolumeDb = ChannelDb(channel);
        channel.Player.Play();
    }

    private static void StopLoop(FadeChannel channel, float fadeSeconds)
    {
        if (!channel.Player.Playing && channel.Fade <= 0f)
        {
            channel.Target = 0f;
            return;
        }

        channel.FadeSeconds = MathF.Max(0.02f, fadeSeconds);
        channel.Target = 0f;
    }

    private void UpdateFades(float dt)
    {
        foreach (FadeChannel channel in _fadeChannels)
        {
            if (!channel.Player.Playing)
            {
                // Канал ещё не запущен (ждёт фоновый поток) или уже остановлен — фейд не двигаем.
                if (channel.Target <= 0f)
                {
                    channel.Fade = 0f;
                }

                continue;
            }

            if (channel.Fade != channel.Target)
            {
                float step = dt / MathF.Max(0.02f, channel.FadeSeconds);
                channel.Fade = Mathf.MoveToward(channel.Fade, channel.Target, step);
                channel.Player.VolumeDb = ChannelDb(channel);
                if (channel.Fade == 0f && channel.Target == 0f && channel.Player.Playing)
                {
                    channel.Player.Stop();
                }
            }
            else if (channel.Target > 0f && channel.Player.Playing)
            {
                channel.Player.VolumeDb = ChannelDb(channel);
            }
        }
    }

    // ------------------------------------------------------------------ Шины, громкость, дакинг

    private void HandleRefreshFromSettings()
    {
        _settings = SettingsStore.Current;
        SyncSoundProfile();
        if (!IsAvailable)
        {
            return;
        }

        ApplyAllBuses();
        SyncMusicFromSettings();
    }

    /// <summary>
    /// Сверяет профиль из настроек с текущим и при смене пересчитывает короткие кью
    /// (UI, голос NPC, хаб, космические SFX) под новый тембр.
    /// </summary>
    private void SyncSoundProfile()
    {
        SoundProfile profile = SoundProfileCatalog.FromKey(_settings.SoundProfile);
        if (profile.Id == _profile.Id)
        {
            return;
        }

        _profile = profile;
        Log.Info(
            "Audio",
            $"профиль звука: {profile.Title} ({profile.Key}), буквенный={profile.LetterVoice}");
        if (!IsAvailable)
        {
            return;
        }

        InvalidateProfileBakedClips();
        BakeStartupUi();
    }

    /// <summary>
    /// Сбрасывает клипы, зависящие от профиля: клавиши <c>ui_*</c>/<c>hub_*</c>/<c>plasma_*</c>
    /// и кэш HRTF. Лупы меню/космоса/кабины/портала не трогаются — они от профиля не зависят.
    /// </summary>
    private void InvalidateProfileBakedClips()
    {
        List<string>? stale = null;
        foreach (string key in _streams.Keys)
        {
            if (key.StartsWith("ui_", StringComparison.Ordinal)
                || key.StartsWith("hub_", StringComparison.Ordinal)
                || key.StartsWith("plasma_", StringComparison.Ordinal))
            {
                (stale ??= new List<string>()).Add(key);
            }
        }

        if (stale != null)
        {
            foreach (string key in stale)
            {
                _streams.Remove(key);
            }
        }

        Array.Clear(_uiStreams, 0, _uiStreams.Length);
        Array.Clear(_typeStreams, 0, _typeStreams.Length);
        Array.Clear(_voiceStreams, 0, _voiceStreams.Length);
        Array.Clear(_hubStreams, 0, _hubStreams.Length);
        Array.Clear(_spaceEvents, 0, _spaceEvents.Length);
        Array.Clear(_hullSpaceEvents, 0, _hullSpaceEvents.Length);
        _spatialCache.Clear();

        // Устаревшие фоновые бейки, зависящие от профиля, будут отброшены при разборе очереди.
        _bakeGeneration++;
    }

    private void ApplyAllBuses()
    {
        if (!IsAvailable)
        {
            return;
        }

        foreach (AudioBusId bus in AudioMixMath.GetBuses())
        {
            ApplyBus(bus);
        }
    }

    private void ApplyBus(AudioBusId bus)
    {
        int index = _busIndex[(int)bus];
        if (index < 0)
        {
            return;
        }

        float user = bus == AudioBusId.Master
            ? _settings.MasterVolume
            : _settings.GetVolume(AudioMixMath.GroupOf(bus));
        float duck = _duckCurrent[(int)bus];
        bool muted = bus == AudioBusId.Master
            ? _settings.Muted || user <= AudioMixMath.SilenceThreshold
            : AudioMixMath.IsBusSilent(bus, user, duck);
        AudioServer.SetBusMute(index, muted);
        AudioServer.SetBusVolumeDb(index, AudioMixMath.EffectiveDb(bus, user, duck));
    }

    private void SetPortalDuck(bool active)
    {
        foreach (AudioBusId bus in AudioMixMath.GetBuses())
        {
            float target = 0f;
            if (active)
            {
                target = bus switch
                {
                    AudioBusId.Menu => PortalDuckDb,
                    AudioBusId.Space => PortalDuckDb,
                    AudioBusId.Biome => PortalDuckDb,
                    AudioBusId.Fauna => PortalDuckDb,
                    AudioBusId.Flight => PortalFlightDuckDb,
                    _ => 0f,
                };
            }

            _duckTarget[(int)bus] = target;
        }
    }

    private void SnapDuckingToZero()
    {
        for (int i = 0; i < _duckCurrent.Length; i++)
        {
            _duckCurrent[i] = 0f;
            _duckTarget[i] = 0f;
        }

        ApplyAllBuses();
    }

    private void UpdateDucking(float dt)
    {
        foreach (AudioBusId bus in AudioMixMath.GetBuses())
        {
            int i = (int)bus;
            float current = _duckCurrent[i];
            float target = _duckTarget[i];
            if (MathF.Abs(current - target) < 0.001f)
            {
                continue;
            }

            float rate = target < current
                ? MathF.Abs(PortalDuckDb) / DuckAttackSeconds
                : MathF.Abs(PortalDuckDb) / DuckReleaseSeconds;
            _duckCurrent[i] = Mathf.MoveToward(current, target, rate * dt);
            ApplyBus(bus);
        }
    }
}
