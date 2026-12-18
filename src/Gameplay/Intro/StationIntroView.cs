using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.Intro;

/// <summary>
/// Полноэкранное 3D-интро старта игры в духе PS1: маленький экипаж «колобков» в зале ожидания
/// орбитальной станции, проход к шлюзу и старт корабля от станции в космос.
/// </summary>
/// <remarks>
/// <para>
/// <b>Legacy (техдолг, AGENT.md §3.2):</b> сцена больше не участвует в основном потоке — «Новая игра»
/// и «Продолжить» открывают сразу полётную сцену, где смена начинается в доке станции с 3D-хабом
/// (<see cref="DarkSpace.Core.Simulation.Start.RunStartPlan"/>). Это интро остаётся автономной
/// демонстрацией/«Прологом» (F6 / <c>--path . res://src/Gameplay/Intro/StationIntroView.tscn</c>)
/// и не должно вклиниваться в старт смены или показывать «пропустить» в основном пути.
/// TODO: [TECH] План вытеснения — перенести сцену зала/шлюза/старта в бесшовный мир как
/// необязательный «пролог-эпизод» в доковом хабе (те же узлы, без отдельной сцены и без
/// перехвата ввода), затем удалить <c>StationIntroView.tscn</c> и <c>MainMenu</c>-совместимый API.
/// </para>
/// <para>
/// Сцена полностью процедурная: зал станции, окно с планетой и силуэтами станции, CRT-табло,
/// шлюз, персонажи, колесо станции и корабль собираются кодом из примитивов и нескольких
/// <see cref="ArrayMesh"/>; фон неба — шейдер <c>assets/shaders/station_intro_sky.gdshader</c>.
/// Внешних текстур и ассетов нет (только встроенный шрифт Godot для табло и подписей).
/// Логическое разрешение — 640×480; поверх работает <c>Ps1Overlay</c> (пикселизация, дизеринг,
/// скан-линии). 3D выбран вместо плоской 2D-раскадровки, чтобы интро сразу жило в том же
/// пространстве, что и полёт, и будущее кооп-лобби с 2–4 «колобками».
/// </para>
/// <para>
/// Таймлайн: зал (до 3.3 с, можно сократить вводом) → проход к шлюзу и посадка (2.70 + 0.75 с) →
/// старт корабля (4.2 с) → финальная вспышка и затемнение (0.9 с). Итого ≈ 11.9 с.
/// Ввод: <c>Enter/Space/D/ЛКМ</c> в зале сразу запускает посадку; позже — пропускает интро до
/// конца; <c>Esc</c> отменяет (если задан <c>onCancel</c>) или пропускает.
/// </para>
/// </remarks>
public partial class StationIntroView : Node3D
{
    /// <summary>Сигнал: интро завершено (естественно или через <see cref="Skip"/>).</summary>
    [Signal]
    public delegate void FinishedEventHandler();

    /// <summary>Сигнал: интро отменено (Esc/выход в меню); завершения не будет.</summary>
    [Signal]
    public delegate void CancelledEventHandler();

    /// <summary>Станция по умолчанию для автономного запуска и пустого имени.</summary>
    public const string FallbackStationName = "ТИХАЯ ПРИСТАНЬ";

    /// <summary>Название корабля, на котором улетает экипаж (канон «Утренняя Звезда»).</summary>
    public const string ShipName = "Утренняя Звезда";

    /// <summary>Максимальный размер экипажа (задел под кооператив 2–4).</summary>
    public const int MaxCrewCount = 4;

    /// <summary>Сколько секунд длится созерцание зала, если игрок не нажимает ввод.</summary>
    public const float ConcourseAutoWalkSeconds = 3.3f;

    /// <summary>Длительность сцены старта корабля, секунды.</summary>
    public const float LaunchSeconds = 4.2f;

    /// <summary>Длительность финальной вспышки и затемнения, секунды.</summary>
    public const float FinaleSeconds = 0.9f;

    /// <summary>Длительность прохода от старта до шлюза, секунды.</summary>
    internal const float WalkDuration = 2.70f;

    /// <summary>За сколько секунд до прихода створки шлюза начинают открываться.</summary>
    internal const float DoorLeadSeconds = 0.72f;

    /// <summary>Длительность входа в шлюз и вспышки после прихода к двери, секунды.</summary>
    internal const float AirlockSettleSeconds = 0.75f;

    /// <summary>Пауза в начале, в течение которой ввод не может пропустить интро (защита от эха меню).</summary>
    internal const float InputGuardSeconds = 0.35f;

    /// <summary>Длительность открытия зала из черноты в начале, секунды.</summary>
    internal const float FadeInSeconds = 0.45f;

    private const float MaxFrameDelta = 0.1f;
    private const int BoardJokeCount = 4;
    private const ulong SeedSalt = 0x53544154494F4E49UL; // "STATIONI"
    private const string ShipDisplayUpper = "УТРЕННЯЯ ЗВЕЗДА";

    private enum IntroStage
    {
        Idle,
        Concourse,
        Airlock,
        Launch,
        Finale,
        Done,
    }

    /// <summary>Автозапуск при открытии сцены напрямую (F6 / отдельный запуск).</summary>
    /// <remarks>Если родитель вызывает <see cref="Begin"/> до или сразу после <c>AddChild</c>, автостарт не срабатывает.</remarks>
    [Export]
    public bool AutoStartOnReady { get; set; } = true;

    /// <summary>Мировой сид для автономного запуска.</summary>
    [Export]
    public ulong DefaultWorldSeed { get; set; } = 0x4F4459414C555441UL; // "ODYALUTA"

    /// <summary>Станция для автономного запуска.</summary>
    [Export]
    public string DefaultStationName { get; set; } = FallbackStationName;

    /// <summary>Тип планеты для автономного запуска (определяет палитру и вид планеты).</summary>
    [Export]
    public PlanetType DefaultPlanetType { get; set; } = PlanetType.Desert;

    /// <summary>Размер экипажа для автономного запуска (1–4).</summary>
    [Export(PropertyHint.Range, "1,4,1")]
    public int DefaultCrewCount { get; set; } = 1;

    private IntroStage _stage = IntroStage.Idle;
    private bool _startedOnce;
    private bool _readyHooked;
    private float _stageTime;
    private float _elapsed;
    private Action? _onComplete;
    private Action? _onCancel;

    private ulong _worldSeed;
    private string _stationName = FallbackStationName;
    private PlanetType _planetType = PlanetType.Desert;
    private int _crewCount = 1;

    // Процедурные данные, детерминированно построенные из мирового сида.
    private PlanetLook _look;
    private PlanetSpot[] _planetSpots = Array.Empty<PlanetSpot>();
    private readonly string[] _boardJokes = new string[BoardJokeCount];
    private string _planetDesignation = "X-47";
    private string _registryCode = "7K2";

    // HUD-слой (создаётся в EnsureStageBuilt).
    private CanvasLayer _hudLayer = null!;
    private IntroHudOverlay _hud = null!;

    /// <summary>Идёт ли интро прямо сейчас (включая финальную вспышку).</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Полное время интро с начала, секунды (останавливается по завершении).</summary>
    public float ElapsedSeconds => _elapsed;

    /// <summary>Время в текущей стадии, секунды.</summary>
    public float StageSeconds => _stageTime;

    /// <summary>Оценка полной длительности при пассивном просмотре, секунды.</summary>
    public float TotalDuration => ConcourseAutoWalkSeconds + WalkDuration + AirlockSettleSeconds + LaunchSeconds + FinaleSeconds;

    /// <summary>Имя текущей стадии: Idle, Concourse, Airlock, Launch, Finale или Done.</summary>
    public string CurrentStageName => _stage.ToString();

    /// <summary>Мировой сид текущего запуска.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Название станции, отображаемое в интро.</summary>
    public string StationName => _stationName;

    /// <summary>Тип планеты, определяющий палитру и вид планеты.</summary>
    public PlanetType PlanetType => _planetType;

    /// <summary>Текущий размер экипажа (1–4).</summary>
    public int CrewCount => _crewCount;

    /// <summary>Код борта, детерминированно выведенный из сида (например, «7K2»).</summary>
    public string RegistryCode => _registryCode;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        EnsureStageBuilt();

        if (!_startedOnce)
        {
            BuildProceduralData();
            ApplyProceduralVisuals();
            HideAllStageNodes();
        }

        if (AutoStartOnReady)
        {
            // Отложенный старт: если родитель вызывает Begin() сразу после AddChild, автостарт не сработает.
            CallDeferred(nameof(StartStandaloneIfIdle));
        }
    }

    /// <inheritdoc />
    public override void _EnterTree()
    {
        if (!_readyHooked)
        {
            _readyHooked = true;
            GetViewport().SizeChanged += OnViewportResized;
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_readyHooked)
        {
            _readyHooked = false;
            Viewport? viewport = GetViewport();
            if (viewport != null)
            {
                viewport.SizeChanged -= OnViewportResized;
            }
        }
    }

    /// <summary>
    /// Запускает интро с указанными параметрами (повторный вызов перезапускает его с нуля).
    /// </summary>
    /// <param name="worldSeed">Мировой сид: детерминированно задаёт звёзды/небо, облик планеты, код борта и шутки на табло.</param>
    /// <param name="stationName">Название станции для заголовка; пустая строка заменяется на <see cref="FallbackStationName"/>.</param>
    /// <param name="planetType">Тип планеты, чья палитра используется для 3D-планеты за окном и в сцене старта.</param>
    /// <param name="onComplete">Необязательный callback по завершении (естественном или через <see cref="Skip"/>).</param>
    /// <param name="onCancel">Необязательный callback отмены; если задан, <c>Esc</c> отменяет интро, иначе пропускает его.</param>
    /// <param name="crewCount">Размер экипажа 1–4 (2–4 — задел под кооператив); значения вне диапазона обрезаются.</param>
    public void Begin(
        ulong worldSeed,
        string stationName,
        PlanetType planetType,
        Action? onComplete = null,
        Action? onCancel = null,
        int crewCount = 1)
    {
        _worldSeed = worldSeed;
        _stationName = NormalizeStationName(stationName);
        _planetType = planetType;
        _crewCount = Mathf.Clamp(crewCount, 1, MaxCrewCount);
        _onComplete = onComplete;
        _onCancel = onCancel;
        _stage = IntroStage.Concourse;
        _stageTime = 0.0f;
        _elapsed = 0.0f;
        _startedOnce = true;
        IsPlaying = true;

        EnsureStageBuilt();
        BuildProceduralData();
        ApplyProceduralVisuals();

        ProcessMode = ProcessModeEnum.Always;
        _hudLayer.Visible = true;
        _cameraInitialized = false;
        _cameraA.Current = true;
        SetProcess(true);

        _hud.Mode = IntroHudOverlay.HudMode.Hall;
        _hud.StationCaption = $"СТАНЦИЯ «{_stationName}»";
        _hud.LocationAlpha = 0.0f;
        _hud.HintText = Controls.IntroHint(false);
        _hud.HintAlpha = 0.0f;
        _hud.LaunchCaptionAlpha = 0.0f;
        Controls.Reset(InputContext.Intro);
        UpdateStage(0.0f);
        Log.Info("StationIntro", $"Интро запущено: станция «{_stationName}», планета {_planetType}, экипаж {_crewCount}.");
    }

    /// <summary>
    /// Немедленно завершает интро (как если бы оно доиграло): поднимает <see cref="Finished"/> и вызывает <c>onComplete</c>.
    /// Работает в любой момент, даже в течение защитной паузы ввода; вне интро ничего не делает.
    /// </summary>
    public void Skip()
    {
        if (!IsPlaying)
        {
            return;
        }

        Complete();
    }

    /// <summary>
    /// Немедленно отменяет интро: скрывает сцену, поднимает <see cref="Cancelled"/> и вызывает <c>onCancel</c>.
    /// <see cref="Finished"/> и <c>onComplete</c> при этом не вызываются.
    /// </summary>
    public void Cancel()
    {
        if (!IsPlaying)
        {
            return;
        }

        IsPlaying = false;
        _stage = IntroStage.Idle;
        _stageTime = 0.0f;
        _elapsed = 0.0f;
        _startedOnce = false;
        Visible = false;
        if (Controls.In(InputContext.Intro))
        {
            Controls.Reset(InputContext.Menu);
        }

        SetProcess(false);
        HideAllStageNodes();

        Action? callback = _onCancel;
        _onComplete = null;
        _onCancel = null;

        EmitSignal(SignalName.Cancelled);
        callback?.Invoke();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!IsPlaying)
        {
            return;
        }

        // Пока идёт интро, весь пользовательский ввод принадлежит ему: клики и клавиши не должны
        // проваливаться в кнопки/сцену под оверлеем. Клавиатура/геймпад обрабатываются действиями в _Process.
        if (@event is InputEventKey or InputEventMouseButton or InputEventMouseMotion or InputEventJoypadButton or InputEventJoypadMotion)
        {
            GetViewport()?.SetInputAsHandled();
        }

        if (@event is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left)
        {
            HandleAdvanceInput();
        }
    }

    private void HandleIntroActions()
    {
        if (!Controls.In(InputContext.Intro))
        {
            return;
        }

        // B/Esc — пропуск/отмена (легаси семантика); A/Enter/Space/Start/D/→/клик — вперёд/пропуск.
        if (Controls.PressedOnce(InputAction.UiBack))
        {
            HandleSkipInput();
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiRight)
            || Controls.PressedOnce(InputAction.UiPause))
        {
            HandleAdvanceInput();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!IsPlaying)
        {
            return;
        }

        HandleIntroActions();

        // Ограничиваем шаг: после подвисания или возврата из паузы сцены не перепрыгивают.
        float dt = Mathf.Clamp((float)delta, 0.0f, MaxFrameDelta);
        _elapsed += dt;
        _stageTime += dt;

        switch (_stage)
        {
            case IntroStage.Concourse:
                if (_stageTime >= ConcourseAutoWalkSeconds)
                {
                    StartAirlock();
                }

                break;

            case IntroStage.Airlock:
                if (_stageTime >= WalkDuration + AirlockSettleSeconds)
                {
                    _stage = IntroStage.Launch;
                    _stageTime = 0.0f;
                }

                break;

            case IntroStage.Launch:
                if (_stageTime >= LaunchSeconds)
                {
                    _stage = IntroStage.Finale;
                    _stageTime = 0.0f;
                }

                break;

            case IntroStage.Finale:
                if (_stageTime >= FinaleSeconds)
                {
                    Complete();
                    return;
                }

                break;
        }

        UpdateStage(dt);
    }

    private void StartStandaloneIfIdle()
    {
        if (_startedOnce || IsPlaying)
        {
            return;
        }

        Begin(DefaultWorldSeed, DefaultStationName, DefaultPlanetType, null, null, DefaultCrewCount);
    }

    private void OnViewportResized()
    {
        // Разрешение 640×480 поддерживается stretch-режимом проекта; при необходимости перерисовываем HUD.
        _hud?.QueueRedraw();
    }

    private void StartAirlock()
    {
        _stage = IntroStage.Airlock;
        _stageTime = 0.0f;
    }

    private void HandleKey(Key keycode)
    {
        switch (keycode)
        {
            case Key.Escape:
                HandleSkipInput();
                break;

            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.D:
            case Key.Right:
                HandleAdvanceInput();
                break;
        }
    }

    private void HandleAdvanceInput()
    {
        if (_elapsed < InputGuardSeconds)
        {
            return;
        }

        if (_stage == IntroStage.Concourse)
        {
            StartAirlock();
            return;
        }

        // В проходе, старте и финале подтверждение означает «пропустить до конца».
        if (IsPlaying)
        {
            Skip();
        }
    }

    private void HandleSkipInput()
    {
        if (_elapsed < InputGuardSeconds)
        {
            return;
        }

        if (_onCancel != null)
        {
            Cancel();
        }
        else
        {
            Skip();
        }
    }

    private void Complete()
    {
        if (!IsPlaying)
        {
            return;
        }

        IsPlaying = false;
        _stage = IntroStage.Done;
        _stageTime = 0.0f;
        SetProcess(false);
        UpdateStage(0.0f);

        Action? callback = _onComplete;
        _onComplete = null;
        _onCancel = null;
        Log.Info("StationIntro", $"Интро завершено на {_elapsed:F2} с.");

        EmitSignal(SignalName.Finished);
        callback?.Invoke();
    }

    private static string NormalizeStationName(string? raw)
    {
        string value = (raw ?? string.Empty).Trim().Trim('«', '»', '"', '\'');
        if (value.Length == 0)
        {
            value = FallbackStationName;
        }

        value = value.ToUpperInvariant();
        return value.Length > 22 ? value[..22] : value;
    }

    private void BuildProceduralData()
    {
        var rng = new DeterministicRandom(_worldSeed ^ SeedSalt);
        var palette = PlanetVisuals.For(_planetType);

        bool hasRing = _planetType == PlanetType.GasGiant || rng.NextBool(0.28);
        _look = new PlanetLook(
            palette.Deep,
            palette.Land,
            palette.High,
            palette.Atmosphere,
            palette.GasBands,
            hasRing,
            palette.Emissive,
            palette.EmissiveColor,
            rng.NextFloat(6.5f, 10.0f),
            rng.NextFloat(0f, Mathf.Tau));

        // Пятна на 3D-планете: направления на единичной сфере + угловой радиус.
        int spotCount = _look.GasBands ? 5 : 18;
        var spots = new PlanetSpot[spotCount];
        for (int i = 0; i < spotCount; i++)
        {
            float z = rng.NextFloat(-0.85f, 0.95f);
            float angle = rng.NextFloat(0f, Mathf.Tau);
            float r = Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - (z * z)));
            Vector3 dir = new Vector3(Mathf.Cos(angle) * r, z, Mathf.Sin(angle) * r).Normalized();
            float angular = _look.GasBands ? rng.NextFloat(0.14f, 0.26f) : rng.NextFloat(0.16f, 0.42f);
            int kind = rng.NextInt(0, 3);
            if (kind == 2 && _look.Emissive <= 0f)
            {
                kind = 1;
            }

            if (_look.GasBands && kind == 1)
            {
                kind = 0;
            }

            spots[i] = new PlanetSpot(dir, Mathf.Cos(angular), kind);
        }

        _planetSpots = spots;

        const string registryLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string planetLetters = "XKVRTNM";
        _registryCode = $"{registryLetters[rng.NextInt(0, registryLetters.Length)]}{rng.NextInt(1, 10)}{registryLetters[rng.NextInt(0, registryLetters.Length)]}";
        _planetDesignation = $"{planetLetters[rng.NextInt(0, planetLetters.Length)]}-{rng.NextInt(10, 100)}";

        // Набор шуток на табло: выбираем без повторов, чтобы не зависеть от частоты кадров.
        int[] order = new int[BoardJokes.Length];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        for (int i = 0; i < BoardJokeCount; i++)
        {
            _boardJokes[i] = BoardJokes[order[i % order.Length]];
        }
    }

    private static string BoardPlanetName(PlanetType type) => type switch
    {
        PlanetType.Rocky => "КАМЕНИСТАЯ",
        PlanetType.GasGiant => "ГАЗ. ГИГАНТ",
        PlanetType.Ice => "ЛЕДЯНАЯ",
        PlanetType.Oceanic => "ОКЕАНИЧЕСКАЯ",
        PlanetType.Volcanic => "ВУЛКАНИЧЕСКАЯ",
        PlanetType.Toxic => "ТОКСИЧНАЯ",
        PlanetType.Radioactive => "РАДИОАКТИВНАЯ",
        PlanetType.Desert => "ПУСТЫННАЯ",
        PlanetType.Jungle => "ДЖУНГЛИ",
        PlanetType.Exotic => "ЭКЗОТИЧЕСКАЯ",
        _ => "НЕИЗВЕСТНАЯ",
    };

    private static readonly string[] BoardJokes =
    {
        "КАЛИБРОВКА ДУШИ: 10:00",
        "БЭКАП ДУШИ ПО ЗАПРОСУ",
        "ИСПОВЕДЬ: УДАЛИ ЛОГ САМ",
        "МАНУАЛЫ ЧИТАТЬ НЕ ОБЯЗАТЕЛЬНО",
        "ДЕСЯТИНА — ДЕЛО ДОБРОВОЛЬНОЕ",
        "ПРИЧАСТИЕ ДАННЫМИ: КРУГЛОСУТОЧНО",
        "ТИКЕТ В ОТПУСК НЕ РАССМОТРЕН",
        "ГАРАНТИЯ НА ДУШУ: 2000 ЛЕТ",
        "НЕ ЗАБУДЬТЕ ЗАКРЫТЬ ЛЮК",
    };

    private readonly record struct PlanetSpot(Vector3 Direction, float Cosine, int Kind);

    private readonly record struct PlanetLook(
        Color Deep,
        Color Land,
        Color High,
        Color Atmosphere,
        bool GasBands,
        bool HasRing,
        float Emissive,
        Color EmissiveColor,
        float BandFreq,
        float BandPhase);
}
