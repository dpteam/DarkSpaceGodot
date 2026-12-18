using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Npc.Sleep;
using DarkSpace.Core.Utils;
using DarkSpace.Gameplay.Audio;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Standalone-компаньон сна/пробуждения NPC для 3D-хаба станции: подключается к
/// <see cref="StationHubView"/> снаружи (без правок <c>StationHubView.cs</c>), создаёт свой
/// <see cref="CanvasLayer"/> с <see cref="HubSleepPanel"/> и опциональный
/// <see cref="MicrophoneShoutInput"/>.
/// </summary>
/// <remarks>
/// <para>
/// Использование интегратором:
/// <code>
/// var sleep = new HubNpcSleepCompanion { Name = "HubNpcSleep" };
/// hub.AddChild(sleep);
/// sleep.Attach(hub, layer: 22);
/// sleep.WakeResolved += result => { /* TTS/дневник/СМИ/достижения — данные в result */ };
/// </code>
/// </para>
/// <para>
/// Управление в контексте <see cref="InputContext.StationRoam"/> (локальные горячие клавиши
/// компаньона, новые <see cref="InputAction"/> не добавляются): <c>F6</c> — выбрать NPC,
/// <c>F7</c> — разбудить (интерактивно), <c>F8</c> — «Крик» (fallback-кнопка; микрофон при
/// включении срабатывает сам), <c>F3</c> — извиниться, <c>F4</c> — угостить, <c>R</c> — дать
/// поспать. Настройки микрофона — в <c>user://npc_sleep.json</c> (см. <see cref="NpcSleepSettingsStore"/>).
/// </para>
/// <para>
/// Компаньон не меняет ввод хаба и не двигает существующих NPC: он показывает сон/недовольство
/// в оверлее и отдаёт события как данные. Для бесшовного мира якоря/LOD описаны в
/// <see cref="NpcSleepContent.AnchorPath"/> и <see cref="NpcSleepContent.EvaluateLod"/>.
/// </para>
/// </remarks>
public partial class HubNpcSleepCompanion : Node
{
    /// <summary>Локальная секунда суток по умолчанию (23:20 — ночная смена, есть спящие).</summary>
    public const long DefaultStartLocalSecond = (23 * 3600) + (20 * 60);

    private const double SettingsPollSeconds = 0.5;
    private const double FeedbackSeconds = 8.0;

    private readonly List<NpcSleepRegistration> _pendingRegistrations = new();
    private StationHubView? _hub;
    private CanvasLayer? _layer;
    private HubSleepPanel? _panel;
    private MicrophoneShoutInput? _mic;
    private NpcSleepSimulation? _sleep;
    private NpcSleepSettings _appliedSettings = new();
    private double _baseHubElapsed;
    private double _settingsPoll;
    private double _feedbackUntil;
    private int _targetIndex;
    private string _lastLine = string.Empty;
    private string _lastNeighborLine = string.Empty;
    private string _lastToast = string.Empty;
    private bool _micSubscribed;

    /// <summary>Локальная секунда суток старта симуляции (задаётся до <see cref="Attach"/>).</summary>
    public long StartLocalSecond { get; set; } = DefaultStartLocalSecond;

    /// <summary>Активная симуляция сна (или <see langword="null"/> до <see cref="Attach"/>).</summary>
    public NpcSleepSimulation? Simulation => _sleep;

    /// <summary>Оверлей панели сна (или <see langword="null"/> до <see cref="Attach"/>).</summary>
    public HubSleepPanel? Panel => _panel;

    /// <summary>Опциональный захват микрофона (или <see langword="null"/> до <see cref="Attach"/>).</summary>
    public MicrophoneShoutInput? Microphone => _mic;

    /// <summary>Последний результат пробуждения.</summary>
    public WakeResult? LastWakeResult { get; private set; }

    /// <summary>Последний результат социального действия.</summary>
    public SleepSocialResult? LastSocialResult { get; private set; }

    /// <summary>Идентификатор выбранного NPC (или пусто).</summary>
    public string SelectedNpcId
    {
        get
        {
            NpcSleepRecord? target = CurrentTarget();
            return target?.NpcId ?? string.Empty;
        }
    }

    /// <summary>Событие пробуждения (для TTS/дневника/СМИ/достижений/сети).</summary>
    public event Action<WakeResult>? WakeResolved;

    /// <summary>Событие социального действия (извинение/угощение/дать поспать).</summary>
    public event Action<SleepSocialResult>? SocialResolved;

    /// <summary>Событие записи дневника (данные для будущего адаптера).</summary>
    public event Action<SleepDiaryEntry>? DiaryEntryCreated;

    /// <summary>Событие достижения (данные для адаптера достижений).</summary>
    public event Action<SleepAchievementHook>? AchievementUnlocked;

    /// <summary>Подключает компаньон к хабу, создаёт слой, симуляцию и микрофон.</summary>
    /// <param name="hub">3D-хаб станции.</param>
    /// <param name="layer">Номер CanvasLayer (по умолчанию 22 — выше онбординга 21).</param>
    public void Attach(StationHubView hub, int layer = 22)
    {
        ArgumentNullException.ThrowIfNull(hub);
        if (ReferenceEquals(_hub, hub) && _panel is not null)
        {
            return;
        }

        Detach();
        _hub = hub;
        _layer = new CanvasLayer { Name = "HubNpcSleepLayer", Layer = layer };
        AddChild(_layer);
        _panel = new HubSleepPanel { Name = "HubNpcSleepPanel" };
        _layer.AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        ulong worldSeed = hub.WorldSeed;
        string stationName = string.IsNullOrWhiteSpace(hub.StationName) ? "station" : hub.StationName.Trim();
        ulong placeSeed = SeedHelper.Combine(worldSeed, SeedHelper.FromString("place:" + stationName));
        long start = ClampLocalSecond(StartLocalSecond);
        _sleep = new NpcSleepSimulation(worldSeed, placeSeed, stationName, start);
        RegisterDefaultRoster(_sleep);
        for (int i = 0; i < _pendingRegistrations.Count; i++)
        {
            _sleep.Register(_pendingRegistrations[i]);
        }

        _sleep.ForceSleep("sleeper", 3 * 3600);
        _sleep.AdvanceTo(start + 1);
        _targetIndex = FindDefaultTargetIndex(_sleep);
        _baseHubElapsed = hub.Elapsed;
        _feedbackUntil = 0.0;
        _lastLine = string.Empty;
        _lastNeighborLine = string.Empty;
        _lastToast = string.Empty;
        _settingsPoll = 0.0;

        _mic = new MicrophoneShoutInput { Name = "NpcSleepMicrophone" };
        AddChild(_mic);
        _mic.ShoutDetected += OnMicrophoneShoutDetected;
        _micSubscribed = true;

        NpcSleepSettingsStore.EnsureLoaded();
        _appliedSettings = NpcSleepSettingsStore.Current.Clone();
        _mic.Configure(_appliedSettings);
    }

    /// <summary>Отключает компаньон и удаляет созданные слой/микрофон.</summary>
    public void Detach()
    {
        if (_mic is not null && _micSubscribed)
        {
            _mic.ShoutDetected -= OnMicrophoneShoutDetected;
        }

        _micSubscribed = false;
        if (_mic is not null && IsInstanceValid(_mic))
        {
            _mic.ReleaseCapture();
            _mic.QueueFree();
        }

        _mic = null;
        if (_layer is not null && IsInstanceValid(_layer))
        {
            _layer.QueueFree();
        }

        _layer = null;
        _panel = null;
        _hub = null;
        _sleep = null;
    }

    /// <summary>Добавляет дополнительного NPC в симуляцию (до или после <see cref="Attach"/>).</summary>
    /// <param name="registration">Параметры NPC.</param>
    public void RegisterNpc(NpcSleepRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        _pendingRegistrations.Add(registration);
        _sleep?.Register(registration);
    }

    /// <summary>Включает/выключает микрофон, сохраняет настройки в <c>user://npc_sleep.json</c>.</summary>
    /// <param name="enabled">Включён ли захват.</param>
    /// <param name="calibrate">Запустить ли калибровку фона сразу после включения.</param>
    public void SetMicrophoneEnabled(bool enabled, bool calibrate = false)
    {
        NpcSleepSettingsStore.EnsureLoaded();
        NpcSleepSettings current = NpcSleepSettingsStore.Current;
        current.MicrophoneEnabled = enabled;
        NpcSleepSettingsStore.MarkDirty();
        NpcSleepSettingsStore.SaveNowIfDirty();
        _appliedSettings = current.Clone();
        _mic?.Configure(_appliedSettings);
        if (calibrate && enabled)
        {
            _mic?.BeginCalibration();
        }
    }

    /// <summary>Запускает калибровку фонового шума микрофона.</summary>
    public void CalibrateMicrophone()
    {
        _mic?.BeginCalibration();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_hub is null || _panel is null || _sleep is null)
        {
            return;
        }

        if (!_hub.IsPlaying || !_hub.IsInsideTree() || _hub.IsInputBlocked || _hub.IsLaunching
            || _hub.IsGuideOpen || _hub.EmoteWheelOpen)
        {
            _panel.Present(null);
            NpcSleepSettingsStore.SaveNowIfDirty();
            return;
        }

        double elapsed = Math.Max(0.0, _hub.Elapsed - _baseHubElapsed);
        long target = ClampLocalSecond(StartLocalSecond) + (long)Math.Floor(elapsed);
        if (target > _sleep.GameSecond)
        {
            _sleep.AdvanceTo(target);
        }

        _settingsPoll -= Math.Max(0.0, delta);
        if (_settingsPoll <= 0.0)
        {
            _settingsPoll = SettingsPollSeconds;
            NpcSleepSettingsStore.EnsureLoaded();
            NpcSleepSettings current = NpcSleepSettingsStore.Current;
            if (!SameSettings(current, _appliedSettings))
            {
                _appliedSettings = current.Clone();
                _mic?.Configure(_appliedSettings);
            }
            else if (_mic is not null && _appliedSettings.MicrophoneEnabled && !_mic.CaptureAvailable)
            {
                _mic.TryStartCapture();
            }

            NpcSleepSettingsStore.SaveNowIfDirty();
        }

        _panel.Present(BuildModel());
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (_hub is null || !_hub.IsPlaying || _hub.IsInsideTree() is false || _hub.IsInputBlocked || _hub.IsLaunching
            || !Controls.AppFocused || Controls.Current != InputContext.StationRoam
            || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        bool handled = true;
        switch (code)
        {
            case Key.F6:
                CycleTarget();
                break;
            case Key.F7:
                WakeSelected(WakeMethod.Interactive);
                break;
            case Key.F8:
                FallbackShout();
                break;
            case Key.F3:
                ApplySocial(SleepSocialAction.Apology);
                break;
            case Key.F4:
                ApplySocial(SleepSocialAction.Treat);
                break;
            case Key.R:
                ApplySocial(SleepSocialAction.LetSleep);
                break;
            default:
                handled = false;
                break;
        }

        if (handled)
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        Detach();
    }

    private void OnMicrophoneShoutDetected(MicrophoneShoutEvent shout)
    {
        if (_hub is null || _sleep is null || !_hub.IsPlaying || _hub.IsInputBlocked || _hub.IsLaunching)
        {
            return;
        }

        NpcSleepRecord? target = CurrentTarget();
        if (target is null || !target.IsAsleep)
        {
            target = FindFirstSleeper(_sleep);
        }

        if (target is null)
        {
            _lastToast = shout.FromMicrophone ? "Крик услышан, но все и так не спят." : "Никто не спит.";
            _lastLine = _lastToast;
            _feedbackUntil = _hub.Elapsed + FeedbackSeconds;
            return;
        }

        WakeRecord(target, new WakeRequest
        {
            NpcId = target.NpcId,
            Method = WakeMethod.MicrophoneShout,
            GameSecond = _sleep.GameSecond,
            Volume01 = shout.Peak01,
            DurationSeconds = shout.DurationSeconds,
            ActorId = "player",
        });
    }

    private void FallbackShout()
    {
        if (_sleep is null || _hub is null)
        {
            return;
        }

        NpcSleepSettingsStore.EnsureLoaded();
        NpcSleepSettings settings = NpcSleepSettingsStore.Current;
        if (!settings.FallbackShoutEnabled)
        {
            _lastLine = "Кнопка «Крик» выключена в настройках (npc_sleep.json).";
            _lastNeighborLine = string.Empty;
            _feedbackUntil = _hub.Elapsed + FeedbackSeconds;
            return;
        }

        (float peak, float duration) = MicrophoneShoutDetector.FallbackShout(settings.Shout);
        WakeSelected(WakeMethod.MicrophoneShout, peak, duration);
    }

    private void WakeSelected(WakeMethod method, float volume01 = 0.0f, float durationSeconds = 0.0f)
    {
        if (_sleep is null || _hub is null)
        {
            return;
        }

        NpcSleepRecord? target = CurrentTarget();
        if (target is null)
        {
            _lastLine = "На станции нет зарегистрированных NPC.";
            _feedbackUntil = _hub.Elapsed + FeedbackSeconds;
            return;
        }

        WakeRecord(target, new WakeRequest
        {
            NpcId = target.NpcId,
            Method = method,
            GameSecond = _sleep.GameSecond,
            Volume01 = volume01,
            DurationSeconds = durationSeconds,
            ActorId = "player",
        });
    }

    private void WakeRecord(NpcSleepRecord target, WakeRequest request)
    {
        if (_sleep is null || _hub is null)
        {
            return;
        }

        WakeResult result = _sleep.Wake(request, NpcSleepSettingsStore.Current.Shout);
        LastWakeResult = result;
        _lastLine = string.IsNullOrWhiteSpace(result.MainLine) ? result.ToastText : result.MainLine;
        _lastNeighborLine = result.NeighborLines.Count > 0 ? result.NeighborLines[0] : string.Empty;
        _lastToast = result.ToastText;
        _feedbackUntil = _hub.Elapsed + FeedbackSeconds;

        if (result.DiaryEntry is not null && result.Outcome is WakeOutcome.Woken or WakeOutcome.GrumpyWoken or WakeOutcome.Refused)
        {
            DiaryEntryCreated?.Invoke(result.DiaryEntry);
        }

        if (result.Achievement is not null && result.Outcome is WakeOutcome.Woken or WakeOutcome.GrumpyWoken)
        {
            AchievementUnlocked?.Invoke(result.Achievement);
        }

        WakeResolved?.Invoke(result);
    }

    private void ApplySocial(SleepSocialAction action)
    {
        if (_sleep is null || _hub is null)
        {
            return;
        }

        NpcSleepRecord? target = CurrentTarget();
        if (target is null)
        {
            return;
        }

        SleepSocialResult result = _sleep.Social(target.NpcId, action, _sleep.GameSecond);
        LastSocialResult = result;
        _lastLine = result.Line;
        _lastNeighborLine = string.Empty;
        _lastToast = result.ToastText;
        _feedbackUntil = _hub.Elapsed + FeedbackSeconds;
        if (result.Achievement is not null && result.Accepted)
        {
            AchievementUnlocked?.Invoke(result.Achievement);
        }

        SocialResolved?.Invoke(result);
    }

    private void CycleTarget()
    {
        if (_sleep is null || _sleep.Count == 0)
        {
            return;
        }

        _targetIndex = (_targetIndex + 1) % _sleep.Count;
        _lastLine = string.Empty;
        _lastNeighborLine = string.Empty;
        _feedbackUntil = _hub?.Elapsed ?? 0.0;
    }

    private NpcSleepRecord? CurrentTarget()
    {
        if (_sleep is null || _sleep.Count == 0)
        {
            return null;
        }

        int index = _targetIndex % _sleep.Count;
        if (index < 0)
        {
            index += _sleep.Count;
        }

        return _sleep.Records[index];
    }

    private HubSleepPanelModel BuildModel()
    {
        if (_sleep is null || _hub is null)
        {
            return new HubSleepPanelModel { Visible = false };
        }

        NpcSleepRecord? target = CurrentTarget();
        if (target is null)
        {
            return new HubSleepPanelModel { Visible = false };
        }

        IReadOnlyList<NpcSleepRecord> sleepers = _sleep.GetSleepers();
        SleepVisualState visual = NpcSleepContent.VisualFor(target, _sleep.Root, _sleep.PlaceSeed, _sleep.GameSecond);
        bool feedback = _hub.Elapsed < _feedbackUntil;
        string line = feedback && !string.IsNullOrEmpty(_lastLine)
            ? _lastLine
            : !string.IsNullOrEmpty(target.LastLine)
                ? target.LastLine
                : target.IsAsleep
                    ? "Тихо спит. Разбудите или дайте поспать."
                    : "Не спит.";
        string neighbor = feedback ? _lastNeighborLine : string.Empty;
        string zzz = visual.ZzzVisible ? $" · {visual.ZzzSymbol}" : string.Empty;
        string micText;
        float micLevel = 0.0f;
        NpcSleepSettings settings = NpcSleepSettingsStore.Current;
        if (settings.MicrophoneEnabled && _mic is not null)
        {
            if (_mic.CaptureAvailable)
            {
                micText = $"МИК: слушаю, порог {_mic.Detector.DynamicThreshold01:0.00} · {MicrophoneLabel(_mic.Detector.Status)}";
                micLevel = _mic.Detector.LastLevel01;
            }
            else
            {
                micText = $"МИК: fallback ({ShortenReason(_mic.DegradedReason)})";
            }
        }
        else
        {
            micText = "МИК: выкл · F8 — «Крик» (fallback)";
        }

        return new HubSleepPanelModel
        {
            Visible = true,
            Title = $"СПЯЩИЕ · {sleepers.Count}/{_sleep.Count}",
            TargetName = $"{(target.IsAsleep ? "Zzz " : string.Empty)}{target.DisplayName}",
            StateText = $"{StateLabel(target.State)} · {LocationLabel(target.Location)}{zzz}",
            Grumpiness01 = target.Grumpiness01,
            GrumpinessText = $"Настрой: {BandLabel(target.Band)} ({MathF.Round(target.Grumpiness01 * 100.0f):0}%)",
            Line = line,
            NeighborLine = neighbor,
            MicText = micText,
            MicLevel01 = micLevel,
            Hints = "F6 цель · F7 будить · F8 крик · F3/F4 · R спать",
        };
    }

    private static void RegisterDefaultRoster(NpcSleepSimulation simulation)
    {
        simulation.Register("sleeper", "Спящий пассажир", SleepRole.Passenger, slot: 0, energy01: 0.35f, location: SleepLocationKind.Bench);
        simulation.Register("passenger", "Пассажир с чемоданом", SleepRole.Passenger, slot: 1, energy01: 0.70f, location: SleepLocationKind.Bench);
        simulation.Register("clerk", "Клерк контрактов", SleepRole.Clerk, slot: 2, energy01: 0.65f, location: SleepLocationKind.Cabin);
        simulation.Register("monk", "Монах-бухгалтер", SleepRole.Monk, slot: 3, energy01: 0.60f, location: SleepLocationKind.Cabin);
        simulation.Register("bartender", "Бармен", SleepRole.Bartender, slot: 4, energy01: 0.75f, location: SleepLocationKind.Quarters);
        simulation.Register("engineer", "Инженер-снабженец", SleepRole.Engineer, slot: 5, energy01: 0.60f, location: SleepLocationKind.Post);
    }

    private static int FindDefaultTargetIndex(NpcSleepSimulation simulation)
    {
        for (int i = 0; i < simulation.Count; i++)
        {
            if (string.Equals(simulation.Records[i].NpcId, "sleeper", StringComparison.Ordinal) && simulation.Records[i].IsAsleep)
            {
                return i;
            }
        }

        for (int i = 0; i < simulation.Count; i++)
        {
            if (simulation.Records[i].IsAsleep)
            {
                return i;
            }
        }

        return 0;
    }

    private static NpcSleepRecord? FindFirstSleeper(NpcSleepSimulation simulation)
    {
        for (int i = 0; i < simulation.Count; i++)
        {
            if (simulation.Records[i].IsAsleep)
            {
                return simulation.Records[i];
            }
        }

        return null;
    }

    private static bool SameSettings(NpcSleepSettings left, NpcSleepSettings right)
    {
        if (left.MicrophoneEnabled != right.MicrophoneEnabled
            || left.FallbackShoutEnabled != right.FallbackShoutEnabled
            || !string.Equals(left.MicrophoneDevice, right.MicrophoneDevice, StringComparison.Ordinal))
        {
            return false;
        }

        ShoutThresholds a = left.Shout;
        ShoutThresholds b = right.Shout;
        return a.MinShoutLevel01 == b.MinShoutLevel01
            && a.MinShoutDurationSeconds == b.MinShoutDurationSeconds
            && a.LevelAboveNoise01 == b.LevelAboveNoise01
            && a.CalibrationSeconds == b.CalibrationSeconds
            && a.MaxNoiseFloor01 == b.MaxNoiseFloor01
            && a.Hysteresis01 == b.Hysteresis01
            && a.TooQuietFloor01 == b.TooQuietFloor01
            && a.CooldownSeconds == b.CooldownSeconds;
    }

    private static long ClampLocalSecond(long second)
    {
        long local = second % NpcSleepSchedule.DayLengthSeconds;
        if (local < 0)
        {
            local += NpcSleepSchedule.DayLengthSeconds;
        }

        return local;
    }

    private static string StateLabel(NpcSleepStateKind state) => state switch
    {
        NpcSleepStateKind.Awake => "бодрствует",
        NpcSleepStateKind.Sleeping => "спит",
        NpcSleepStateKind.Waking => "просыпается",
        NpcSleepStateKind.Woken => "разбужен",
        NpcSleepStateKind.Grumpy => "ворчит",
        NpcSleepStateKind.ReturningToSleep => "возвращается ко сну",
        _ => "неизвестно",
    };

    private static string LocationLabel(SleepLocationKind location) => location switch
    {
        SleepLocationKind.Bunk => "койка",
        SleepLocationKind.Cabin => "каюта",
        SleepLocationKind.Quarters => "жилой отсек",
        SleepLocationKind.Post => "пост",
        SleepLocationKind.Bench => "скамейка",
        SleepLocationKind.Cot => "раскладушка",
        _ => "место",
    };

    private static string BandLabel(GrumpinessBand band) => band switch
    {
        GrumpinessBand.Calm => "спокоен",
        GrumpinessBand.SlightlyGrumpy => "слегка недоволен",
        GrumpinessBand.Grumpy => "недоволен",
        GrumpinessBand.VeryGrumpy => "очень недоволен",
        _ => "спокоен",
    };

    private static string MicrophoneLabel(ShoutDetectorStatus status) => status switch
    {
        ShoutDetectorStatus.Idle => "тихо",
        ShoutDetectorStatus.TooQuiet => "слишком тихо",
        ShoutDetectorStatus.Shouting => "громко…",
        ShoutDetectorStatus.Detected => "крик!",
        _ => "тихо",
    };

    private static string ShortenReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return "микрофон недоступен";
        }

        string value = reason.Trim();
        return value.Length <= 28 ? value : value[..28] + "…";
    }
}
