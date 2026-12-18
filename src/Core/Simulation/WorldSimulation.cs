using System;
using System.Collections.Generic;
using DarkSpace.Core.Computers;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation.Buffet;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Systems.Factions;
using DarkSpace.Core.Systems.Items;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.Core.Systems.Travel;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Simulation;

/// <summary>
/// Детерминированная тик-симуляция мира V2: единый источник истины для геймплея и мультиплеера.
/// </summary>
/// <remarks>
/// <para>
/// Симуляция работает «команда → тик»: клиенты/UI отправляют <see cref="IGameCommand"/>,
/// а <see cref="Advance"/> применяет накопленные команды в порядке поступления, затем выполняет
/// шаг физики на фиксированный интервал времени.
/// </para>
/// <para>
/// Единицы V2: длина — AU, время — игровые секунды (κ = 52 596: земной год = 600 с), μ — AU³/с²,
/// g₀ перегрузки = 0.1816013122 AU/с² (≡ 9.82 м/с²). Полёт — 6-степенная модель: положение,
/// ориентация (кватернион), угловая скорость; тяга вдоль носа в локальных осях (<see cref="ShipAxes"/>).
/// </para>
/// <para>
/// Поступательная динамика:
/// <list type="bullet">
/// <item><description><see cref="FlightMode.Newtonian"/> — инерция, тяга F/m с расходом топлива по
/// Циолковскому, ньютоновская гравитация звезды и всех планет (<see cref="GravitySolver"/>),
/// интегратор velocity Verlet (kick-drift-kick).</description></item>
/// <item><description><see cref="FlightMode.EliteAligned"/> — скорость вдоль носа с ограничением
/// положения РУД; ускорение F/m(t), топливо тратится только на реальное изменение скорости
/// (нет расхода на упоре MaxSpeed); тормозной лимитер подлёта; локальный фрейм планеты с
/// непрерывным преобразованием скорости при входе/выходе.</description></item>
/// <item><description>Суперкруиз — игровая абстракция ядра (1.0 AU/с, 4.0 AU/с², 0.05 массы/с) с
/// автоторможением по кривой и автосбросом на границе c_norm = 0.04444 AU без скачка перегрузки.</description></item>
/// </list>
/// </para>
/// <para>
/// Столкновения — непрерывный свип-тест сферы по относительному отрезку тика (звезда, планеты,
/// станция); «пролететь сквозь планету» нельзя ни в одном режиме. Посадка/взлёт — детерминированные
/// последовательности ядра (<see cref="LandingPhase"/>) в <c>WorldSimulation.Landing.cs</c>.
/// </para>
/// </remarks>
public sealed partial class WorldSimulation
{
    /// <summary>Длина сглаживания гравитации, AU (1e-6 AU = 150 км ≪ R⊕).</summary>
    public const double GravitySoftening = SystemScale.GravitySoftening;

    /// <summary>Стартовый баланс кредитов.</summary>
    public const double StartingCredits = 1000.0;

    /// <summary>Длительность смены «Смена», игровые секунды (15:00).</summary>
    public const double RunTimeLimitSeconds = 900.0;

    /// <summary>Квота смены по заработку с контрактов, кредиты.</summary>
    public const double RunQuotaCredits = 2500.0;

    /// <summary>Лимит торгового трюма в единицах товара.</summary>
    public const int TradeCargoCapacity = 50;

    /// <summary>Цена заправки за единицу топлива (массы), кредиты (3 кр./ед.: полный бак 150 кр. ≈ 6 % квоты).</summary>
    public const double RefuelPricePerUnit = 3.0;

    /// <summary>Время удержания в зоне сканирования для контракта «Разведка», игровые секунды.</summary>
    public const double SurveyHoldSeconds = 3.0;

    /// <summary>Множитель радиуса коридора посадки (40R) для базовой зоны сканирования.</summary>
    public const double SurveyRadiusFactor = 4.0;

    /// <summary>Множитель орбитального дрейфа в зоне сканирования (компенсация движения планеты V2 за удержание).</summary>
    public const double SurveyDriftFactor = 3.0;

    /// <summary>Максимальное число уведомлений, хранимых в снимке (старые вытесняются).</summary>
    public const int MaxNotices = 30;

    /// <summary>Максимальное число одновременно активных контрактов.</summary>
    public const int MaxActiveMissions = 1;

    /// <summary>Предупреждение о конце смены за 60 с.</summary>
    public const double RunTimeWarning60Seconds = 60.0;

    /// <summary>Предупреждение о конце смены за 10 с.</summary>
    public const double RunTimeWarning10Seconds = 10.0;

    /// <summary>Доля топлива, при достижении которой выдаётся предупреждение о низком уровне.</summary>
    public const double LowFuelWarningFraction = 0.2;

    /// <summary>Штраф к репутации за контракт, проваленный по дедлайну или при закрытии смены.</summary>
    public const int MissionExpiredReputationPenalty = 5;

    /// <summary>Штраф к репутации за контракт, расторгнутый на станции или при смене системы.</summary>
    public const int MissionAbandonedReputationPenalty = 3;

    /// <summary>Погрешность таймера смены для детерминированного завершения на границе 900 с.</summary>
    private const double RunTimerEpsilon = 1e-9;

    /// <summary>Доля топлива, расходуемая на один межгалактический прыжок.</summary>
    public const double JumpFuelFraction = 0.25;

    /// <summary>Специальный индекс цели <see cref="SetTargetCommand"/>: космическая станция текущей системы.</summary>
    public const int StationTargetIndex = -2;

    /// <summary>Максимальная скорость суперкруиза, AU/с.</summary>
    public const double SupercruiseMaxSpeed = ScaleModelV2.SupercruiseMaxSpeed;

    /// <summary>Ускорение разгона/торможения суперкруиза, AU/с² (0→max за 0.25 с, путь 0.125 AU).</summary>
    public const double SupercruiseAcceleration = ScaleModelV2.SupercruiseAcceleration;

    /// <summary>Расход топлива в суперкруизе на полном газу (массы/с).</summary>
    public const double SupercruiseFuelRate = ScaleModelV2.SupercruiseFuelRate;

    /// <summary>Множитель радиуса станции для стартовой точки спавна (10·R_st = 20 км от центра).</summary>
    private const double SpawnStationDistanceFactor = 10.0;

    /// <summary>Максимальное число сообщений чата, хранимых в снапшоте.</summary>
    public const int MaxChatLog = 50;

    /// <summary>Прошивка бортового ПК по умолчанию: «ПРП-1 Заряд» (id 0).</summary>
    public const int DefaultComputerProgramId = 0;

    /// <summary>Точка появления корабля вне системы, если станции нет: за пределами всех орбит и конвертов.</summary>
    public static readonly Vector3D ShipSpawn = new(0.0, 0.0, ScaleModelV2.MaxOrbit * 1.3);

    private readonly Queue<IGameCommand> _pending = new();
    private readonly Dictionary<int, int> _cargo = new();
    private readonly Dictionary<int, int> _tradeCargo = new();
    private readonly List<string> _chatLog = new();
    private readonly List<SimulationNotice> _notices = new();
    private readonly Dictionary<FactionType, int> _reputation = new();
    private readonly ShipPhysicsProfile _profile;
    private readonly Archi16Machine _computer = new();
    private readonly BarLedger _bar = new();

    // Смена «Смена»: контракты, таймер, квота, уведомления и итоги «Полётного листа».
    private IReadOnlyList<MissionOffer> _offers = Array.Empty<MissionOffer>();
    private MissionState? _activeMission;
    private int _offerCursor;
    private long _noticeSeq;
    private int _runIndex;
    private ulong _runSeed;
    private RunStatus _runStatus = RunStatus.Active;
    private double _runTimeRemaining = RunTimeLimitSeconds;
    private double _runElapsed;
    private double _earnedCredits;
    private double _missionRewardCredits;
    private double _tradeBuySpentCredits;
    private double _tradeRevenueCredits;
    private double _refuelSpentCredits;
    private int _missionsCompleted;
    private int _missionsFailed;
    private int _missionsExpired;
    private int _missionsAbandoned;
    private int _runReputationDelta;
    private bool _time60Warned;
    private bool _time10Warned;
    private bool _lowFuelWarned;
    private bool _fuelEmptyNotified;
    private bool _missionDeadlineWarned;

    // Разовые уведомления редких контрактов-обёрток (не входят в снимок, сбрасываются на контракт/смену).
    private bool _rareFlightNoticed;
    private bool _rareShakeNoticed;
    private bool _rareHurryNoticed;

    private Vector3D _position = Vector3D.Zero;
    private Vector3D _velocity = Vector3D.Zero;
    private Quaternion _orientation = Quaternion.Identity;
    private Vector3D _angularVelocity = Vector3D.Zero;
    private Vector3D _gForce = Vector3D.Zero;
    private double _speed; // скалярная скорость в активной системе: обычная (≤ MaxSpeed) или суперкруиза
    private double _supercruiseSpeed;

    // Локальная система отсчёта планеты в EliteAligned: позиция/скорость относительно неё.
    // В локальном фрейме _speed — скорость относительно планеты, _velocity — относительная скорость вдоль носа;
    // инерциальная скорость корабля = _velocity + скорость планеты (см. UpdateLocalFrame).
    private int _frameBodyIndex = -1;
    private Vector3D _frameOffset = Vector3D.Zero;

    // Управление (сохраняется между тиками, как «положение РУД/стика»).
    private Vector3D _thrustCommand = Vector3D.Zero;   // (forward, strafe, lift)
    private Vector3D _rotationCommand = Vector3D.Zero; // (pitch, yaw, roll)

    // Смещение корабля относительно станции или планеты, пока он состыкован/на поверхности:
    // позиция каждый тик пересчитывается от движущегося родителя.
    private Vector3D _dockOffset = Vector3D.Zero;

    private double _flightAssistDrag;
    private double _angularAssistDamping;
    private FlightMode _flightMode = FlightMode.EliteAligned;

    private ShipData? _jumpShip;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Текущий номер тика.</summary>
    public long Tick { get; private set; }

    /// <summary>Модельное время симуляции в секундах.</summary>
    public double SimTime { get; private set; }

    /// <summary>Баланс кредитов.</summary>
    public double Credits { get; private set; } = StartingCredits;

    /// <summary>Остаток топлива (по массе).</summary>
    public double Fuel { get; private set; }

    /// <summary>Максимальный запас топлива (по массе).</summary>
    public double MaxFuel => _profile.FuelMass;

    /// <summary>Текущая полная масса корабля (сухая масса + топливо).</summary>
    public double ShipMass => _profile.DryMass + Fuel;

    /// <summary>Остаток характеристической скорости (бюджет Δv, по ракетному уравнению).</summary>
    public double RemainingDeltaV => _profile.RemainingDeltaV(Fuel);

    /// <summary>Текущая ориентация корабля.</summary>
    public Quaternion Orientation => _orientation;

    /// <summary>Текущая угловая скорость корабля.</summary>
    public Vector3D AngularVelocity => _angularVelocity;

    /// <summary>
    /// Перегрузка в локальных осях корабля (вправо, вверх, вперёд) в единицах g (1 g = 0.1816 AU/с²).
    /// Учитывает собственное ускорение и центростремительную составляющую ω×v в EliteAligned;
    /// в суперкруизе равна нулю (отдельный режим), в Newtonian — только тяга (свободное падение 0 g).
    /// </summary>
    public Vector3D GForce => _gForce;

    /// <summary>Модуль перегрузки в единицах g (для HUD и предупреждений).</summary>
    public double GForceMagnitude => _gForce.Length;

    /// <summary>
    /// Коэффициент линейного «ассистента полёта» (в секунду). По умолчанию 0 — чистый вакуум.
    /// </summary>
    public double FlightAssistDrag
    {
        get => _flightAssistDrag;
        set
        {
            if (!double.IsFinite(value) || value < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Демпфирование должно быть конечным и неотрицательным.");
            }

            _flightAssistDrag = value;
        }
    }

    /// <summary>
    /// Коэффициент углового демпфирования (стабилизаторы). По умолчанию — из профиля; 0 — чистый Ньютон
    /// (угловой момент сохраняется, корабль «кувыркается»).
    /// </summary>
    public double AngularAssistDamping
    {
        get => _angularAssistDamping;
        set
        {
            if (!double.IsFinite(value) || value < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Угловое демпфирование должно быть конечным и неотрицательным.");
            }

            _angularAssistDamping = value;
        }
    }

    /// <summary>
    /// Модель полёта. По умолчанию — <see cref="FlightMode.EliteAligned"/> (элитовская: скорость вдоль носа,
    /// макс. скорость, тангаж/крен). <see cref="FlightMode.Newtonian"/> включает полную инерцию и гравитацию.
    /// </summary>
    public FlightMode FlightMode
    {
        get => _flightMode;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Неизвестный режим полёта.");
            }

            if (value == FlightMode.Newtonian)
            {
                // Ньютоновский режим — чистая инерция без локального фрейма и суперкруиза.
                if (SupercruiseActive)
                {
                    SupercruiseActive = false;
                    _supercruiseSpeed = 0.0;
                    _speed = Math.Min(_speed, _profile.MaxSpeed);
                    _velocity = _orientation.Rotate(ShipAxes.Forward) * _speed;
                }

                ResetLocalFrame();
            }

            _flightMode = value;
        }
    }

    /// <summary>
    /// Ассист подхода к телам системы. В <see cref="FlightMode.EliteAligned"/> включает мягкий
    /// ограничитель скорости (<see cref="StarSystemModel.SpeedLimitAt"/>); во всех режимах включает
    /// коридор подхода к планетам — ограничение скорости сближения по кривой торможения до оболочки
    /// <see cref="PlanetApproachGuard.CorridorClearance"/> и геометрическую защиту от контакта
    /// (<see cref="ApproachGuard"/>). Не заменяет свип-коллизии и не мешает посадке/докингу.
    /// </summary>
    public bool ApproachAssistEnabled { get; set; } = true;

    /// <summary>
    /// Включает коридор подхода к планетам (<see cref="PlanetApproachGuard"/>): ограничение скорости
    /// сближения по кривой торможения до оболочки и остановку входа в оболочку. Действует вместе с
    /// <see cref="ApproachAssistEnabled"/> (оба выключателя должны быть включены) во всех режимах
    /// полёта, включая <see cref="FlightMode.Newtonian"/> и автонавигацию; по умолчанию включён.
    /// </summary>
    public bool ApproachCorridorEnabled { get; set; } = true;

    /// <summary>
    /// Текущая скалярная скорость корабля в активной системе отсчёта: в обычном полёте ≤
    /// <see cref="ShipPhysicsProfile.MaxSpeed"/>, в суперкруизе — до <see cref="SupercruiseMaxSpeed"/>.
    /// </summary>
    public double Speed => _speed;

    /// <summary>Активен ли детерминированный суперкруиз (только в <see cref="FlightMode.EliteAligned"/>).</summary>
    public bool SupercruiseActive { get; private set; }

    /// <summary>Индекс текущей галактики.</summary>
    public int GalaxyIndex { get; private set; }

    /// <summary>Индекс текущей звёздной системы.</summary>
    public int SystemIndex { get; private set; }

    /// <summary>Модель текущей системы (звезда, планеты с орбитами, станция).</summary>
    public StarSystemModel SystemModel { get; private set; } = null!;

    /// <summary>Название текущей системы.</summary>
    public string SystemName { get; private set; } = "—";

    /// <summary>Экономика текущей системы.</summary>
    public EconomyType Economy { get; private set; } = EconomyType.Industrial;

    /// <summary>Контролирующая фракция текущей системы.</summary>
    public FactionType Faction { get; private set; } = FactionType.EmpireOfDawn;

    /// <summary>Индекс выбранной планеты-цели, либо -1.</summary>
    public int TargetBodyIndex { get; private set; } = -1;

    /// <summary>Индекс планеты, с которой корабль состыкован/на которой сидит, либо -1.</summary>
    public int DockedBodyIndex { get; private set; } = -1;

    /// <summary>Состыкован ли корабль со станцией (открывает доступ к рынку).</summary>
    public bool DockedStation { get; private set; }

    /// <summary>Название станции текущей системы (или пустая строка).</summary>
    public string StationName => SystemModel.Station?.Name ?? string.Empty;

    /// <summary>Торговый трюм: id товара → количество (только для чтения, для UI).</summary>
    public IReadOnlyDictionary<int, int> TradeCargo => _tradeCargo;

    /// <summary>Уничтожен ли корабль (после неудачного прыжка или жёсткого столкновения).</summary>
    public bool Destroyed { get; private set; }

    /// <summary>
    /// Счётчик попыток тарана чёрной дыры на полной скорости в этой симуляции.
    /// </summary>
    /// <remarks>
    /// Считается детерминированно в момент контакта со звездой
    /// (<see cref="BlackHoleRamRule"/>) и не входит в снимок мира, поэтому digest и golden не меняются.
    /// Представление читает счётчик и передаёт прирост в сервис достижений.
    /// </remarks>
    public int BlackHoleRamAttempts { get; private set; }

    /// <summary>Сколько команд находится в очереди на обработку.</summary>
    public int PendingCommandCount => _pending.Count;

    /// <summary>Бортовой ПК «Архитектор-16» (детерминированная 16-битная ВМ).</summary>
    public Archi16Machine Computer => _computer;

    /// <summary>Номер текущей смены (0 для первой, увеличивается командой «Ещё рейс»).</summary>
    public int RunIndex => _runIndex;

    /// <summary>Детерминированный сид текущей смены, производный от <see cref="WorldSeed"/> и <see cref="RunIndex"/>.</summary>
    public ulong RunSeed => _runSeed;

    /// <summary>Статус текущей смены.</summary>
    public RunStatus RunStatus => _runStatus;

    /// <summary>Оставшееся время смены, игровые секунды.</summary>
    public double RunTimeRemaining => _runTimeRemaining;

    /// <summary>Заработано контрактами за смену (идёт в квоту), кредиты.</summary>
    public double EarnedCredits => _earnedCredits;

    /// <summary>Активный контракт или <see langword="null"/>.</summary>
    public MissionState? ActiveMission => _activeMission;

    /// <summary>Текущая доска предложений контрактов.</summary>
    public IReadOnlyList<MissionOffer> MissionOffers => _offers;

    /// <summary>Счётчики буфета «Усталый штурман» и личный запас «с собой» (копия для UI/снимка).</summary>
    public BuffetSnapshot Buffet => _bar.Capture();

    /// <summary>Занято единиц торгового трюма (сумма количеств в <see cref="TradeCargo"/>).</summary>
    public int TradeCargoUsed
    {
        get
        {
            int total = 0;
            foreach (int quantity in _tradeCargo.Values)
            {
                total += quantity;
            }

            return total;
        }
    }

    /// <summary>
    /// Создаёт новую симуляцию и активную смену с номером <paramref name="runIndex"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="profile">Физический профиль корабля игрока (по умолчанию — <see cref="ShipPhysicsProfile.Default"/>).</param>
    /// <param name="runIndex">Номер смены (0 — первая; должен быть неотрицательным).</param>
    /// <param name="initialMissionOfferIndex">
    /// Опциональный абсолютный индекс контракта с начальной доски (хаб станции до старта полёта):
    /// если индекс есть на доске системы 0, контракт сразу активен с тика 0 (<see cref="MissionStatus.Accepted"/>),
    /// цель установлена, курсор доски сдвинут, добавлено уведомление <c>mission-accepted</c>.
    /// <see langword="null"/> — обычное поведение без активного контракта; неизвестный индекс безопасно
    /// отклоняется уведомлением <c>mission-accept-denied</c>.
    /// </param>
    /// <param name="startingCredits">
    /// Необязательный стартовый баланс кредитов (предрейсовые покупки в хабе станции, например буфет):
    /// <see langword="null"/> — <see cref="StartingCredits"/> (1000). Должен быть конечным и неотрицательным.
    /// </param>
    /// <param name="initialBuffet">
    /// Необязательное стартовое состояние буфета (счётчики и личный запас «с собой» из предрейсового хаба):
    /// <see langword="null"/> — пусто; иначе переносится в снимок тика 0 (см. <see cref="BuffetSnapshot"/>).
    /// </param>
    /// <param name="initialExpedition">Снаряжение и уже собранные точки из одиночного сохранения.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="runIndex"/> отрицателен или <paramref name="startingCredits"/> недопустим.</exception>
    /// <exception cref="ArgumentException">Если <paramref name="initialBuffet"/> содержит некорректные данные.</exception>
    public WorldSimulation(
        ulong worldSeed,
        ShipPhysicsProfile? profile = null,
        int runIndex = 0,
        int? initialMissionOfferIndex = null,
        double? startingCredits = null,
        BuffetSnapshot? initialBuffet = null,
        ExpeditionSaveState? initialExpedition = null)
    {
        if (runIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(runIndex), runIndex, "Номер смены не может быть отрицательным.");
        }

        if (startingCredits is double creditsValue && (!double.IsFinite(creditsValue) || creditsValue < 0.0))
        {
            throw new ArgumentOutOfRangeException(nameof(startingCredits), creditsValue, "Стартовый баланс должен быть конечным и неотрицательным.");
        }

        WorldSeed = worldSeed;
        _expedition = new Expedition(initialExpedition);
        _runIndex = runIndex;
        _runSeed = DeriveRunSeed(worldSeed, runIndex);
        _profile = profile ?? ShipPhysicsProfile.Default;
        _profile.Validate();
        AngularAssistDamping = _profile.AngularDamping;
        Fuel = _profile.FuelMass;
        SetCurrentSystem(0, 0);
        _computer.TryLoadBuiltIn(DefaultComputerProgramId);
        ResetRunProgress();
        if (startingCredits is double credits)
        {
            Credits = credits;
        }

        if (initialBuffet is not null)
        {
            _bar.Restore(initialBuffet);
        }

        AddNotice(NoticeKind.Info, "run-started", RunBriefingText());
        if (initialMissionOfferIndex is int offerIndex)
        {
            ApplyInitialMissionOffer(offerIndex);
        }
    }

    /// <summary>
    /// Выводит детерминированный сид смены из мирового сида и номера смены (без учёта времени и культуры).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="runIndex">Номер смены (неотрицательный).</param>
    /// <returns>Сид смены.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="runIndex"/> отрицателен.</exception>
    public static ulong DeriveRunSeed(ulong worldSeed, int runIndex)
    {
        if (runIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(runIndex), runIndex, "Номер смены не может быть отрицательным.");
        }

        return SeedHelper.Combine(worldSeed, "run-seed", (ulong)(uint)runIndex);
    }

    /// <summary>
    /// Радиус зоны сканирования планеты (AU) для контракта «Разведка»:
    /// <c>max(4·LandingApproachRadius, 3·v_orb·SurveyHoldSeconds)</c>, где <c>v_orb = √(μ★/a)</c>.
    /// Вторая компонента компенсирует орбитальный дрейф планеты V2 за время удержания, чтобы
    /// сканирование оставалось выполнимым без точного сопровождения движущейся планеты.
    /// </summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <param name="bodyIndex">Индекс планеты-цели.</param>
    /// <returns>Радиус зоны сканирования в AU.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс планеты вне диапазона.</exception>
    public static double SurveyRadiusFor(StarSystemModel model, int bodyIndex)
    {
        ArgumentNullException.ThrowIfNull(model);
        SystemBody body = model.Body(bodyIndex);
        double landingZone = SurveyRadiusFactor * model.LandingApproachRadius(bodyIndex);
        double semiMajorAxis = Math.Max(body.Orbit.SemiMajorAxis, 1e-9);
        double orbitalSpeed = Math.Sqrt(model.Mu / semiMajorAxis);
        double driftZone = SurveyDriftFactor * orbitalSpeed * SurveyHoldSeconds;
        return Math.Max(landingZone, driftZone);
    }

    /// <summary>Радиус зоны сканирования указанной планеты текущей системы, AU.</summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <returns>Радиус зоны сканирования в AU.</returns>
    public double SurveyRadius(int bodyIndex) => SurveyRadiusFor(SystemModel, bodyIndex);

    /// <summary>
    /// Ставит команду в очередь. Команды применяются в порядке вызова при следующем <see cref="Advance"/>.
    /// </summary>
    /// <param name="command">Команда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="command"/> равен <see langword="null"/>.</exception>
    public void Enqueue(IGameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _pending.Enqueue(command);
    }

    /// <summary>
    /// Перемещает симуляцию в заданную систему вселенной, обновляя экономику, фракцию и модель системы.
    /// Сбрасывает посадку/док/суперкруиз и ставит корабль у станции (или в безопасной точке вне системы).
    /// </summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне допустимого диапазона.</exception>
    public void SetCurrentSystem(int galaxyIndex, int systemIndex)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(WorldSeed, galaxyIndex);
        StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);

        bool systemChanged = galaxyIndex != GalaxyIndex || systemIndex != SystemIndex;
        if (systemChanged)
        {
            if (_activeMission is { } mission)
            {
                FailActiveMission(
                    MissionStatus.Abandoned,
                    MissionAbandonedReputationPenalty,
                    "mission-abandoned-system",
                    "Контракт расторгнут: прыжок в другую систему. «" + mission.Offer.Title + "». Репутация −3.",
                    NoticeKind.Warning);
            }

            _offerCursor = 0;
        }

        GalaxyIndex = galaxyIndex;
        SystemIndex = systemIndex;
        SystemModel = model;
        SystemName = model.System.Name;
        Economy = model.System.Economy;
        Faction = model.System.ControllingFaction;
        TargetBodyIndex = -1;
        DockedBodyIndex = -1;
        DockedStation = false;
        _dockOffset = Vector3D.Zero;
        SupercruiseActive = false;
        _supercruiseSpeed = 0.0;
        ResetLocalFrame();
        ResetLanding();
        ResetAutoNavState();
        ResetApproachGuard();
        ResetCascadeDrive();
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;

        // Старт у станции, как в Elite: игрок выходит из станции у планеты-хозяина.
        // Позиция станции и планеты берётся на текущем времени SimTime.
        Vector3D lookAt = Vector3D.Zero;
        if (model.HasStation && model.Station is { } stationData)
        {
            Vector3D station = model.StationPosition(SimTime);
            Vector3D host = model.BodyPosition(stationData.HostBodyIndex, SimTime);
            Vector3D outward = station - host;
            outward = outward.Length > 1e-9 ? outward.Normalized() : ShipAxes.Up;

            Vector3D candidate = station + (outward * (ScaleModelV2.StationRadiusAu * SpawnStationDistanceFactor));
            _position = FindSafeSpawn(model, candidate, outward, SimTime);
            lookAt = station;
        }
        else
        {
            _position = FindSafeSpawn(model, ShipSpawn, ShipAxes.Up, SimTime);
        }

        _velocity = Vector3D.Zero;
        _speed = 0.0;
        _orientation = Quaternion.FromToRotation(ShipAxes.Forward, lookAt - _position);
        _angularVelocity = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        if (_flightMode == FlightMode.EliteAligned)
        {
            AttachLocalFrameAtCurrentPosition(SimTime);
        }

        RegenerateOffers();
    }

    /// <summary>Перегенерирует доску контрактов под текущую систему, смену и курсор предложений.</summary>
    private void RegenerateOffers()
    {
        _offers = MissionGenerator.GenerateOffers(WorldSeed, GalaxyIndex, SystemIndex, _runIndex, _offerCursor, SystemModel);
    }

    /// <summary>
    /// Привязывает корабль к локальному фрейму планеты в текущей позиции без преобразования скорости:
    /// используется для начальных состояний (спавн, InitializeShip, отстыковка, конец взлёта), когда
    /// заданная скорость уже является скоростью в активной системе отсчёта.
    /// </summary>
    private void AttachLocalFrameAtCurrentPosition(double timeSeconds)
    {
        int frameBody = SystemModel.LocalFrameBodyAt(_position, timeSeconds);
        if (frameBody >= 0)
        {
            _frameBodyIndex = frameBody;
            _frameOffset = _position - SystemModel.BodyPosition(frameBody, timeSeconds);
        }
        else
        {
            _frameBodyIndex = -1;
            _frameOffset = Vector3D.Zero;
        }
    }

    private static Vector3D FindSafeSpawn(StarSystemModel model, Vector3D candidate, Vector3D outward, double timeSeconds)
    {
        Vector3D position = candidate;
        for (int step = 0; step < 64 && !IsSpawnSafe(model, position, timeSeconds); step++)
        {
            position += outward * ScaleModelV2.StationRadiusAu;
        }

        return position;
    }

    private static bool IsSpawnSafe(StarSystemModel model, Vector3D position, double timeSeconds)
    {
        double clearance = Math.Max(ScaleModelV2.HullClearanceAu, ScaleModelV2.KmToAu(1.0));
        if (position.Length <= model.StarRadius + clearance)
        {
            return false;
        }

        for (int i = 0; i < model.BodyCount; i++)
        {
            if (model.DistanceToBody(i, position, timeSeconds) <= model.BodyRadius(i) + clearance)
            {
                return false;
            }
        }

        if (model.HasStation && model.DistanceToStation(position, timeSeconds) <= model.StationRadius + clearance)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Выполняет один тик: применяет накопленные команды, затем шаг физики на <paramref name="deltaSeconds"/>.
    /// </summary>
    /// <param name="deltaSeconds">Конечная положительная длительность тика в секундах, одинаковая у всех участников.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шаг не положителен или не является конечным числом.</exception>
    public void Advance(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "Длительность тика должна быть конечной и положительной.");
        }

        while (_pending.Count > 0)
        {
            Apply(_pending.Dequeue());
        }

        UpdateCascadeDrivePrePhysics(deltaSeconds);
        UpdateAutoNavigationPrePhysics(deltaSeconds);

        if (!Destroyed)
        {
            if (IsCascadeInTransit)
            {
                AdvanceCascadeTransit(deltaSeconds);
            }
            else if (LandingPhase is LandingPhase.Descent or LandingPhase.Takeoff)
            {
                AdvanceLanding(deltaSeconds);
            }
            else if (_expedition.Outside)
            {
                AdvanceExpedition(deltaSeconds);
            }
            else if (DockedBodyIndex < 0 && !DockedStation
                && _cascadePhase != CascadeDrivePhase.Stage1
                && _cascadePhase != CascadeDrivePhase.Stage2
                && _cascadePhase != CascadeDrivePhase.Stage3)
            {
                IntegratePhysics(deltaSeconds);
            }
        }

        // Бортовой ПК исполняет фиксированный бюджет тактов за тик и видит состояние
        // корабля на момент конца шага физики (до инкремента Tick/SimTime).
        StepComputer();

        SimTime += deltaSeconds;
        Tick++;

        if (!Destroyed && (DockedBodyIndex >= 0 || DockedStation))
        {
            UpdateDockedPosition();
        }

        PostStepAutoNavigation(deltaSeconds);
        UpdateRunAndMission(deltaSeconds);
    }

    private void UpdateDockedPosition()
    {
        // Состыкованный/севший корабль движется вместе с родителем (станцией или планетой):
        // позиция = позиция родителя на конце тика + смещение; скорость в активной системе = 0.
        if (DockedBodyIndex >= 0)
        {
            _position = SystemModel.BodyPosition(DockedBodyIndex, SimTime) + _dockOffset;
        }
        else if (DockedStation)
        {
            _position = SystemModel.StationPosition(SimTime) + _dockOffset;
        }

        _velocity = Vector3D.Zero;
        _speed = 0.0;
        _gForce = Vector3D.Zero;
    }

    private void StepComputer()
    {
        // SPEED-порт ВМ: доля от MaxSpeed в промилле (0…1000; в суперкруизе насыщение 1000).
        double ratio = _profile.MaxSpeed > 0.0 ? Math.Clamp(_speed / _profile.MaxSpeed, 0.0, 1.0) : 0.0;
        int speed = (int)Math.Round(ratio * 1000.0, MidpointRounding.AwayFromZero);
        int fuelPermille = MaxFuel > 0.0
            ? (int)Math.Round((Fuel / MaxFuel) * Archi16Machine.MaxJumpCharge, MidpointRounding.AwayFromZero)
            : 0;

        var inputs = new Archi16Inputs(
            (ushort)(Tick & 0xFFFF),
            (ushort)Math.Clamp(speed, 0, ushort.MaxValue),
            (ushort)Math.Clamp(fuelPermille, 0, Archi16Machine.MaxJumpCharge),
            DockedStation ? (ushort)1 : (ushort)0);
        _computer.Step(inputs);
    }

    private void IntegratePhysics(double deltaSeconds)
    {
        IntegrateRotation(deltaSeconds);
        Vector3D shipStart = _position;
        double t0 = SimTime;
        double t1 = SimTime + deltaSeconds;
        Vector3D inertialVelocity;

        if (FlightMode == FlightMode.Newtonian)
        {
            Vector3D thrustAcceleration = IntegrateTranslationNewtonian(deltaSeconds);

            // В свободном падении пилот не чувствует гравитацию: перегрузка создаётся только
            // собственной тягой (proper acceleration). В Newtonian скорость не следует за носом,
            // поэтому член ω×v в перегрузку не входит.
            _gForce = Systems.Physics.GForce.Local(_orientation, _velocity, thrustAcceleration, Vector3D.Zero);
            inertialVelocity = _velocity;
        }
        else if (SupercruiseActive)
        {
            IntegrateTranslationSupercruise(deltaSeconds);

            // Суперкруиз — отдельный режим без инерционной перегрузки (и без спайка при автосбросе).
            _gForce = Vector3D.Zero;
            inertialVelocity = _velocity;
        }
        else
        {
            Vector3D tangential = IntegrateTranslationElite(deltaSeconds);

            // В EliteAligned направление скорости в активной системе следует за носом; центростремительное
            // ω×v GForce.Local добавляет ровно один раз. Тангенциальное ускорение берётся только от
            // тяги и лимитера (преобразование фрейма и ограничение MaxSpeed не считаются перегрузкой).
            _gForce = Systems.Physics.GForce.Local(_orientation, _velocity, tangential, _angularVelocity);
            inertialVelocity = _frameBodyIndex >= 0
                ? _velocity + SystemModel.BodyVelocity(_frameBodyIndex, t1)
                : _velocity;
        }

        inertialVelocity = EnforcePlanetApproachCorridor(shipStart, t0, t1, inertialVelocity);
        ResolveContacts(shipStart, _position, inertialVelocity, t0, t1);
    }

    private void IntegrateRotation(double deltaSeconds)
    {
        // Локальные оси управления: pitch вокруг «вправо», yaw вокруг «вверх», roll вокруг носа.
        // Оси имеют разную эффективность, как в Elite: тангаж и крен сильные, рыскание слабое.
        // Знаки выбраны по контракту RotateCommand: +pitch — нос вверх, +roll — крен вправо.
        // В базисе (Right, Up, Forward) = (+X, +Z, −Y) это требует отрицательных осей X и Forward.
        Vector3D localCommand =
            (ShipAxes.Right * (-_rotationCommand.X * _profile.PitchAuthority)) +
            (ShipAxes.Up * (_rotationCommand.Y * _profile.YawAuthority)) +
            (ShipAxes.Forward * (-_rotationCommand.Z * _profile.RollAuthority));

        if (localCommand.Length > 1.0)
        {
            localCommand = localCommand.Normalized();
        }

        if (AngularAssistDamping <= 0.0)
        {
            // Чистый Ньютон: управление задаёт угловое ускорение, момент сохраняется.
            Vector3D worldAngularAcceleration = _orientation.Rotate(localCommand) * _profile.AngularAcceleration;
            _angularVelocity += worldAngularAcceleration * deltaSeconds;
        }
        else
        {
            // Стабилизаторы: угловая скорость экспоненциально выходит на заданную (или на ноль
            // при отпущенном управлении). Это даёт предсказуемый «прицельный» разворот вместо
            // вялого разгона с последующим выбегом.
            Vector3D targetRate = _orientation.Rotate(localCommand * _profile.MaxAngularRate);
            double response = 1.0 - Math.Exp(-_profile.TurnResponsiveness * deltaSeconds);
            _angularVelocity += (targetRate - _angularVelocity) * response;
        }

        // Ограничение скорости вращения.
        if (_angularVelocity.Length > _profile.MaxAngularRate)
        {
            _angularVelocity = _angularVelocity.Normalized() * _profile.MaxAngularRate;
        }

        _orientation = _orientation.Integrate(_angularVelocity, deltaSeconds);
    }

    /// <summary>
    /// Элитовская модель: скорость направлена вдоль носа, скаляр скорости меняется тягой F/m(t)
    /// (и тормозным лимитером подлёта). Топливо тратится только на фактическое изменение скорости
    /// (на упоре MaxSpeed или нуле топливо не жжётся). Вблизи планеты позиция и скорость считаются
    /// в локальной системе отсчёта планеты.
    /// </summary>
    /// <returns>Собственное тангенциальное ускорение вдоль носа (тяга + лимитер) для GForce.</returns>
    private Vector3D IntegrateTranslationElite(double deltaSeconds)
    {
        UpdateLocalFrame(SimTime);
        if (_speed > _profile.MaxSpeed)
        {
            // Ограничение MaxSpeed после преобразования фрейма — не перегрузка.
            _speed = _profile.MaxSpeed;
        }

        double startSpeed = _speed;
        double throttle = Math.Clamp(_thrustCommand.X, -1.0, 1.0);
        if (throttle != 0.0 && Fuel > 0.0)
        {
            double magnitude = Math.Abs(throttle) * _profile.Thrust;
            double requestedBurn = _profile.MassFlowRate(magnitude) * deltaSeconds;
            double acceleration = _profile.Acceleration(magnitude, Fuel);
            double desiredDeltaV = Math.Sign(throttle) * acceleration * deltaSeconds;
            if (requestedBurn > 0.0 && desiredDeltaV != 0.0)
            {
                double availableBurn = Math.Min(requestedBurn, Fuel);
                double fuelFraction = availableBurn / requestedBurn;
                double fuelLimitedDeltaV = desiredDeltaV * fuelFraction;
                double newSpeed = Math.Clamp(_speed + fuelLimitedDeltaV, 0.0, _profile.MaxSpeed);
                double appliedDeltaV = newSpeed - _speed;
                double burn = Math.Min(
                    Fuel,
                    requestedBurn * (Math.Abs(appliedDeltaV) / Math.Abs(desiredDeltaV)));
                Fuel = Math.Max(0.0, Fuel - burn);
                _speed = newSpeed;
            }
        }

        // Мягкий ограничитель вблизи тел не даёт проскочить цель на полной тяге:
        // он тормозит с SpeedAcceleration (= ApproachDecel), а не обнуляет скорость.
        double speedLimit = ApproachAssistEnabled && !_autoNavLimiterBypass
            ? SystemModel.SpeedLimitAt(_position, SimTime, _profile.MaxSpeed)
            : _profile.MaxSpeed;
        if (_speed > speedLimit)
        {
            _speed = Math.Max(speedLimit, _speed - (_profile.SpeedAcceleration * deltaSeconds));
        }

        double controlledDelta = _speed - startSpeed;
        Vector3D nose = _orientation.Rotate(ShipAxes.Forward);
        if (ApproachAssistEnabled && ApproachCorridorEnabled)
        {
            // Коридор подхода: авторитетное ограничение скорости сближения с планетой.
            // В отличие от мягкого лимитера выше, его сброс нельзя компенсировать тягой.
            PlanetApproachGuardResult guard = EvaluatePlanetApproach(nose * _speed, SimTime);
            PublishPlanetApproach(guard);
            _speed = CapApproachSpeed(startSpeed, _speed, deltaSeconds, _profile.SpeedAcceleration, guard);
            controlledDelta = _speed - startSpeed;
        }

        _velocity = nose * _speed;
        if (_frameBodyIndex >= 0)
        {
            // В локальном фрейме смещение интегрируется относительно планеты; позиция в снимке
            // соответствует концу тика (SimTime + dt), чтобы DistanceToBody был точен.
            _frameOffset += _velocity * deltaSeconds;
            _position = SystemModel.BodyPosition(_frameBodyIndex, SimTime + deltaSeconds) + _frameOffset;
        }
        else
        {
            _position += _velocity * deltaSeconds;
        }

        return nose * (controlledDelta / deltaSeconds);
    }

    /// <summary>
    /// Обновляет локальную систему отсчёта планеты (только <see cref="FlightMode.EliteAligned"/>):
    /// входит в зону ближайшей планеты, выходит из неё или меняет планету, сохраняя непрерывность
    /// позиции и преобразуя скорость вычитанием/сложением скорости тела-фрейма.
    /// </summary>
    private void UpdateLocalFrame(double timeSeconds)
    {
        if (_frameBodyIndex >= 0)
        {
            // Держим корабль вместе с планетой на текущем времени тика.
            _position = SystemModel.BodyPosition(_frameBodyIndex, timeSeconds) + _frameOffset;
        }

        int frameBody = SystemModel.LocalFrameBodyAt(_position, timeSeconds);
        if (frameBody == _frameBodyIndex)
        {
            return;
        }

        Vector3D nose = _orientation.Rotate(ShipAxes.Forward);
        Vector3D inertialVelocity = _frameBodyIndex >= 0
            ? (nose * _speed) + SystemModel.BodyVelocity(_frameBodyIndex, timeSeconds)
            : nose * _speed;

        if (frameBody >= 0)
        {
            // Вход в фрейм (или смена тела): v_rel = v_inertial − v_тела; скорость в новом фрейме
            // не наследует скачок скорости планеты/станции.
            Vector3D relativeVelocity = inertialVelocity - SystemModel.BodyVelocity(frameBody, timeSeconds);
            _frameBodyIndex = frameBody;
            _frameOffset = _position - SystemModel.BodyPosition(frameBody, timeSeconds);
            _speed = Math.Max(0.0, relativeVelocity.Length);
        }
        else
        {
            // Выход из фрейма: v_inertial = v_body + v_rel; позиция непрерывна.
            _frameBodyIndex = -1;
            _frameOffset = Vector3D.Zero;
            _speed = Math.Max(0.0, inertialVelocity.Length);
        }
    }

    private void ResetLocalFrame()
    {
        _frameBodyIndex = -1;
        _frameOffset = Vector3D.Zero;
    }

    /// <summary>
    /// Детерминированный суперкруиз V2: разгон/торможение по throttle (1.0 AU/с, 4.0 AU/с²),
    /// расход топлива <see cref="SupercruiseFuelRate"/>, скорость вдоль носа; без гравитации и governor.
    /// Автоторможение по кривой <see cref="StarSystemModel.SupercruiseSpeedLimitAt"/>; автосброс на
    /// границе c_norm = 0.04444 AU и при нуле топлива без скачка перегрузки; позиция интегрируется
    /// трапецией скорости (аналитически точно для постоянного ускорения) и затем проверяется свип-тестом.
    /// </summary>
    private void IntegrateTranslationSupercruise(double deltaSeconds)
    {
        double startSpeed = _supercruiseSpeed;
        double speed = _supercruiseSpeed;
        double throttle = Math.Clamp(_thrustCommand.X, -1.0, 1.0);
        if (throttle != 0.0 && Fuel > 0.0)
        {
            double requestedBurn = SupercruiseFuelRate * Math.Abs(throttle) * deltaSeconds;
            double burned = Math.Min(requestedBurn, Fuel);
            double availability = requestedBurn > 0.0 ? burned / requestedBurn : 0.0;
            speed = Math.Clamp(
                speed + (throttle * SupercruiseAcceleration * deltaSeconds * availability),
                0.0,
                SupercruiseMaxSpeed);
            Fuel = Math.Max(0.0, Fuel - burned);
        }

        Vector3D nose = _orientation.Rotate(ShipAxes.Forward);
        double t1 = SimTime + deltaSeconds;
        Vector3D predicted = _position + (nose * (((startSpeed + speed) * 0.5) * deltaSeconds));
        for (int iteration = 0; iteration < 3; iteration++)
        {
            double allowed = SystemModel.SupercruiseSpeedLimitAt(predicted, t1);
            if (speed <= allowed)
            {
                break;
            }

            speed = allowed;
            predicted = _position + (nose * (((startSpeed + speed) * 0.5) * deltaSeconds));
        }

        bool fuelEmpty = Fuel <= 0.0;
        bool enterBrakingEnvelope = SystemModel.SpeedLimitAt(predicted, t1, _profile.MaxSpeed) < _profile.MaxSpeed;
        if (fuelEmpty || enterBrakingEnvelope)
        {
            // Автосброс без проскока: скорость становится не выше нормального лимита,
            // тик доигрывается обычным шагом; GForce в тике суперкруиза — ноль (без спайка).
            SupercruiseActive = false;
            double normalLimit = SystemModel.SpeedLimitAt(predicted, t1, _profile.MaxSpeed);
            _speed = Math.Min(speed, normalLimit);
            _supercruiseSpeed = 0.0;
            _velocity = nose * _speed;
            _position += _velocity * deltaSeconds;
            ResetLocalFrame();
            return;
        }

        _position = predicted;
        _supercruiseSpeed = speed;
        _speed = speed;
        _velocity = nose * speed;
    }

    /// <summary>
    /// Ньютоновская модель: скорость интегрируется независимо от ориентации, действует гравитация
    /// звезды и всех планет. Интегратор — velocity Verlet (kick-drift-kick) с тягой F/m(t).
    /// </summary>
    /// <returns>Собственное ускорение от тяги в мировых осях (для перегрузки; без гравитации).</returns>
    private Vector3D IntegrateTranslationNewtonian(double deltaSeconds)
    {
        double forward = _thrustCommand.X;
        double strafe = _thrustCommand.Y * _profile.LateralThrustFactor;
        double lift = _thrustCommand.Z * _profile.LateralThrustFactor;
        if (forward < 0)
        {
            forward *= _profile.ReverseThrustFactor;
        }

        Vector3D localThrust = (ShipAxes.Forward * forward) + (ShipAxes.Right * strafe) + (ShipAxes.Up * lift);
        if (localThrust.Length > 1.0)
        {
            localThrust = localThrust.Normalized();
        }

        double thrustMagnitude = localThrust.Length * _profile.Thrust;
        double fuelBefore = Fuel;
        double fuelAfter = Fuel;
        double availability = 0.0;
        Vector3D thrustDirection = Vector3D.Zero;
        if (thrustMagnitude > 1e-6 && Fuel > 0.0)
        {
            // Тяга ограничена фактическим расходом топлива: при нуле топлива двигатель молчит.
            // Расход считается один раз до шага; на второй половине шага масса уже меньше.
            double requestedBurn = _profile.MassFlowRate(thrustMagnitude) * deltaSeconds;
            double burned = Math.Min(requestedBurn, Fuel);
            availability = requestedBurn > 0.0 ? burned / requestedBurn : 0.0;
            fuelAfter = Math.Max(0.0, Fuel - burned);
            Fuel = fuelAfter;
            thrustDirection = _orientation.Rotate(localThrust);
        }

        Vector3D thrustAcceleration0 = thrustDirection * (_profile.Acceleration(thrustMagnitude, fuelBefore) * availability);
        Vector3D thrustAcceleration1 = thrustDirection * (_profile.Acceleration(thrustMagnitude, fuelAfter) * availability);

        // Velocity Verlet: v½ = v + a(t)·dt/2; x' = x + v½·dt; a' = a(x', t+dt); v' = v½ + a'·dt/2.
        Vector3D gravity0 = GravitySolver.Acceleration(SystemModel, _position, SimTime);
        Vector3D acceleration0 = gravity0 + thrustAcceleration0;
        Vector3D halfVelocity = _velocity + (acceleration0 * (deltaSeconds * 0.5));
        Vector3D newPosition = _position + (halfVelocity * deltaSeconds);
        Vector3D gravity1 = GravitySolver.Acceleration(SystemModel, newPosition, SimTime + deltaSeconds);
        Vector3D acceleration1 = gravity1 + thrustAcceleration1;
        Vector3D newVelocity = halfVelocity + (acceleration1 * (deltaSeconds * 0.5));

        // Ассист-демпфирование — отдельная диссипативная поправка после симплектического шага.
        if (_flightAssistDrag > 0.0)
        {
            newVelocity *= Math.Max(0.0, 1.0 - (_flightAssistDrag * deltaSeconds));
        }

        _position = newPosition;
        if (ApproachAssistEnabled && ApproachCorridorEnabled)
        {
            // Коридор подхода в Newtonian: из скорости сближения с планетой снимается избыток,
            // касательная составляющая сохраняется (никакого «магнитного» торможения по всем осям).
            PlanetApproachGuardResult guard = PlanetApproachGuard.Evaluate(
                SystemModel,
                newPosition,
                newVelocity,
                SimTime + deltaSeconds,
                _profile.SpeedAcceleration,
                PlanetApproachGuard.ImpactSpeedLimit);
            PublishPlanetApproach(guard);
            newVelocity = CapApproachVelocity(
                newPosition,
                newVelocity,
                SimTime + deltaSeconds,
                deltaSeconds,
                _profile.SpeedAcceleration,
                guard);
        }

        _velocity = newVelocity;
        _speed = newVelocity.Length;
        return thrustAcceleration1;
    }

    /// <summary>Небольшое смещение наружу после контакта, чтобы корабль не оставался на границе сферы, AU.</summary>
    private const double ContactSurfaceEpsilon = 1e-12;

    /// <summary>
    /// Разрешает столкновения за тик: непрерывный свип по отрезку [shipStart, shipEnd] относительно
    /// движущихся по Кеплеру тел. Контакт с планетой без захода на посадку заканчивается отскоком
    /// (умеренная скорость) или разрушением; газовый гигант и звезда — разрушение.
    /// </summary>
    private void ResolveContacts(Vector3D shipStart, Vector3D shipEnd, Vector3D shipInertialVelocity, double t0, double t1)
    {
        Contact contact = CollisionSystem.FindEarliest(SystemModel, shipStart, shipEnd, shipInertialVelocity, t0, t1);
        if (contact.Kind == ContactKind.None)
        {
            return;
        }

        // Точка контакта — на сфере тела в конце тика (нормаль из относительного свипа):
        // так исключается ошибка кривизны орбиты тела при больших dt (линейная интерполяция отрезка).
        Vector3D bodyPositionAtEnd = contact.Kind switch
        {
            ContactKind.Planet => SystemModel.BodyPosition(contact.BodyIndex, t1),
            ContactKind.Station => SystemModel.StationPosition(t1),
            _ => Vector3D.Zero,
        };
        Vector3D hitPoint = bodyPositionAtEnd + (contact.Normal * contact.Radius);
        Vector3D position = hitPoint + (contact.Normal * ContactSurfaceEpsilon);
        switch (contact.Kind)
        {
            case ContactKind.Star:
                RegisterBlackHoleRamAttempt(contact);
                DestroyShip(position);
                break;
            case ContactKind.Planet:
                ResolvePlanetContact(contact, position, t1);
                break;
            case ContactKind.Station:
                ResolveStationContact(contact, position, t1);
                break;
        }
    }

    /// <summary>
    /// Фиксирует попытку тарана чёрной дыры на полной скорости перед разрушением корабля.
    /// </summary>
    /// <param name="contact">Контакт со звездой (всегда завершается разрушением корабля).</param>
    private void RegisterBlackHoleRamAttempt(Contact contact)
    {
        if (!BlackHoleRamRule.IsFullSpeedBlackHoleRam(
                SystemModel.System.Star,
                contact.Kind,
                contact.ClosingSpeed,
                _profile.MaxSpeed,
                shipDestroyed: true))
        {
            return;
        }

        if (BlackHoleRamAttempts < int.MaxValue)
        {
            BlackHoleRamAttempts++;
        }
    }

    private void ResolvePlanetContact(Contact contact, Vector3D position, double t1)
    {
        SystemBody body = SystemModel.Body(contact.BodyIndex);
        if (body.Planet.Type == PlanetType.GasGiant)
        {
            // Газовый гигант не имеет твёрдой поверхности: вход в плотные слои = разрушение.
            DestroyShip(position);
            return;
        }

        // Авто-касание без команды F отключено: полёт в планету без захода на посадку — это
        // контакт (отскок), а не посадка. Посадка выполняется только явной командой DockCommand
        // в коридоре 40R с 8-секундным таймлайном входа в атмосферу и снижения.
        if (contact.RelativeSpeed <= LandingProfile.CrashSpeed)
        {
            if (_flightMode == FlightMode.Newtonian)
            {
                Vector3D relative = contact.RelativeVelocity;
                double normalComponent = Vector3D.Dot(relative, contact.Normal);
                Vector3D tangent = relative - (contact.Normal * normalComponent);
                Vector3D reflected = (tangent * 0.5)
                    + (contact.Normal * (Math.Max(0.0, -normalComponent) * 0.25));
                _velocity = SystemModel.BodyVelocity(contact.BodyIndex, t1) + reflected;
                _speed = _velocity.Length;
                _position = position;
            }
            else
            {
                // В EliteAligned скорость снова вдоль носа: отскок с четвертью скорости сближения.
                _speed = Math.Min(_profile.MaxSpeed, 0.25 * contact.ClosingSpeed);
                _velocity = _orientation.Rotate(ShipAxes.Forward) * _speed;
                _position = position;
            }

            SyncFrameOffsetAfterContact(t1);
            return;
        }

        DestroyShip(position);
    }

    private void ResolveStationContact(Contact contact, Vector3D position, double t1)
    {
        if (contact.RelativeSpeed > ScaleModelV2.StationCrashSpeed)
        {
            DestroyShip(position);
            return;
        }

        if (_flightMode == FlightMode.Newtonian)
        {
            Vector3D relative = contact.RelativeVelocity;
            double normalComponent = Vector3D.Dot(relative, contact.Normal);
            Vector3D tangent = relative - (contact.Normal * normalComponent);
            Vector3D reflected = (tangent * 0.5)
                + (contact.Normal * (Math.Max(0.0, -normalComponent) * 0.25));
            _velocity = SystemModel.StationVelocity(t1) + reflected;
            _speed = _velocity.Length;
            _position = position;
        }
        else
        {
            _speed = 0.0;
            _velocity = Vector3D.Zero;
            _position = position;
        }

        SyncFrameOffsetAfterContact(t1);
    }

    private void SyncFrameOffsetAfterContact(double t1)
    {
        if (_frameBodyIndex >= 0)
        {
            _frameOffset = _position - SystemModel.BodyPosition(_frameBodyIndex, t1);
        }
    }

    private void DestroyShip(Vector3D position)
    {
        AbortAutoNav("destroyed", NoticeKind.Warning, addNotice: true);
        ResetCascadeDrive("destroyed");
        bool wasActive = _runStatus == RunStatus.Active;
        if (wasActive && _activeMission is { } mission)
        {
            FailActiveMission(
                MissionStatus.Failed,
                MissionExpiredReputationPenalty,
                "mission-failed",
                "Контракт провален: «" + mission.Offer.Title + "». Репутация −" + InvariantText.Int(MissionExpiredReputationPenalty) + ".",
                NoticeKind.Danger);
        }

        Destroyed = true;
        DockedBodyIndex = -1;
        DockedStation = false;
        ResetKinematics();
        ResetLanding();
        _position = position;
        if (wasActive)
        {
            EndRun(RunStatus.ShipDestroyed);
        }
    }

    /// <summary>Возвращает неизменяемый снимок текущего состояния.</summary>
    public SimulationSnapshot CaptureSnapshot()
    {
        return new SimulationSnapshot(
            WorldSeed,
            Tick,
            SimTime,
            _position,
            _velocity,
            _speed,
            _orientation,
            _angularVelocity,
            _gForce,
            _thrustCommand,
            _rotationCommand,
            TargetBodyIndex,
            DockedBodyIndex,
            DockedStation,
            StationName,
            new Dictionary<int, int>(_tradeCargo),
            CaptureMarket(),
            Credits,
            Fuel,
            ShipMass,
            RemainingDeltaV,
            GalaxyIndex,
            SystemIndex,
            SystemName,
            Economy,
            Faction,
            Destroyed,
            new Dictionary<int, int>(_cargo),
            new List<string>(_chatLog),
            _computer.CaptureSnapshot(),
            SupercruiseActive,
            CaptureLandingSnapshot(),
            CaptureRunSnapshot(),
            _activeMission,
            new List<MissionOffer>(_offers),
            new List<SimulationNotice>(_notices),
            CaptureReputation(),
            TradeCargoCapacity,
            SpeedMode,
            CaptureCascadeDriveSnapshot(),
            CaptureAutoNavSnapshot(),
            _bar.Capture())
        {
            Expedition = _expedition.Capture(),
        };
    }

    /// <summary>Формирует наблюдаемое состояние смены и итогов для снимка.</summary>
    private RunSnapshot CaptureRunSnapshot() => new(
        _runIndex,
        _runSeed,
        _runStatus,
        RunTimeLimitSeconds,
        _runTimeRemaining,
        _runElapsed,
        RunQuotaCredits,
        _earnedCredits,
        _missionRewardCredits,
        _tradeRevenueCredits - _tradeBuySpentCredits,
        _refuelSpentCredits,
        _missionsCompleted,
        _missionsFailed,
        _missionsExpired,
        _missionsAbandoned,
        _runReputationDelta,
        Faction,
        FactionName(Faction),
        RunRank.TitleFor(_missionsCompleted));

    /// <summary>Формирует словарь репутации по всем фракциям в порядке enum (детерминированный).</summary>
    private Dictionary<FactionType, int> CaptureReputation()
    {
        var copy = new Dictionary<FactionType, int>();
        foreach (FactionType faction in Enum.GetValues<FactionType>())
        {
            copy[faction] = _reputation.GetValueOrDefault(faction);
        }

        return copy;
    }

    /// <summary>Возвращает репутацию игрока у фракции (0, если не задана).</summary>
    public int ReputationFor(FactionType faction) => _reputation.GetValueOrDefault(faction);

    /// <summary>Строит котировки рынка станции для снимка состояния.</summary>
    private IReadOnlyList<CommodityQuote> CaptureMarket()
    {
        var quotes = new List<CommodityQuote>(CommodityCatalog.Count);
        StationMarket market = SystemModel.Market;
        for (int id = 0; id < CommodityCatalog.Count; id++)
        {
            Commodity c = CommodityCatalog.GetById(id);
            quotes.Add(new CommodityQuote(id, c.Name, c.Unit, market.BuyPrice(id), market.SellPrice(id), market.Stock(id)));
        }

        return quotes;
    }

    /// <summary>Устанавливает репутацию игрока у фракции (с ограничением диапазона).</summary>
    public void SetReputation(FactionType faction, int value) => _reputation[faction] = ReputationSystem.Clamp(value);

    /// <summary>
    /// Устанавливает состояние корабля (положение и скорость). Используется загрузкой сохранений,
    /// точками спавна и тестами физических законов. Ориентация — единичная, вращение/тяга сброшены.
    /// Сбрасывает док, посадку, суперкруиз и локальный фрейм.
    /// </summary>
    /// <param name="position">Позиция корабля в системе.</param>
    /// <param name="velocity">Скорость корабля (инерциальная, AU/с).</param>
    public void InitializeShip(Vector3D position, Vector3D velocity)
        => InitializeShip(position, velocity, Quaternion.Identity, Vector3D.Zero);

    /// <summary>
    /// Устанавливает полное состояние корабля (положение, скорость, ориентацию, угловую скорость).
    /// Сбрасывает док, посадку, суперкруиз и локальный фрейм.
    /// </summary>
    /// <param name="position">Позиция корабля в системе.</param>
    /// <param name="velocity">Скорость корабля (инерциальная, AU/с).</param>
    /// <param name="orientation">Ориентация корабля.</param>
    /// <param name="angularVelocity">Угловая скорость корабля.</param>
    public void InitializeShip(Vector3D position, Vector3D velocity, Quaternion orientation, Vector3D angularVelocity)
    {
        if (!IsFinite(position) || !IsFinite(velocity) || !IsFinite(angularVelocity)
            || !double.IsFinite(orientation.X) || !double.IsFinite(orientation.Y)
            || !double.IsFinite(orientation.Z) || !double.IsFinite(orientation.W))
        {
            throw new ArgumentOutOfRangeException(nameof(position), "Начальное состояние корабля должно быть конечным.");
        }

        if (orientation.Length < 1e-9)
        {
            throw new ArgumentOutOfRangeException(nameof(orientation), "Кватернион ориентации не может быть нулевым.");
        }

        _position = position;
        _velocity = velocity;
        _speed = velocity.Length;
        _orientation = orientation.Normalized();
        _angularVelocity = angularVelocity;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        DockedBodyIndex = -1;
        DockedStation = false;
        _dockOffset = Vector3D.Zero;
        SupercruiseActive = false;
        _supercruiseSpeed = 0.0;
        ResetLocalFrame();
        ResetLanding();
        ResetApproachGuard();
        AbortAutoNav("initialized", NoticeKind.Warning, addNotice: false);
        ResetAutoNavState();
        ResetCascadeDrive();
        if (_flightMode == FlightMode.EliteAligned)
        {
            // Скорость InitializeShip в EliteAligned — скорость в активной системе отсчёта;
            // если точка уже внутри зоны планеты, сразу привязываемся к её фрейму.
            AttachLocalFrameAtCurrentPosition(SimTime);
        }
    }

    private static bool IsFinite(Vector3D value)
        => double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);

    private void ResetKinematics()
    {
        _velocity = Vector3D.Zero;
        _speed = 0.0;
        _supercruiseSpeed = 0.0;
        SupercruiseActive = false;
        _thrustCommand = Vector3D.Zero;
        _rotationCommand = Vector3D.Zero;
        _angularVelocity = Vector3D.Zero;
        _gForce = Vector3D.Zero;
        _dockOffset = Vector3D.Zero;
        ResetLocalFrame();
        ResetApproachGuard();
    }

    private void Apply(IGameCommand command)
    {
        switch (command)
        {
            case ExpeditionCommand expedition:
                ApplyExpedition(expedition);
                break;

            case SurfaceMoveCommand moveOnFoot:
                _expedition.SetMovement(moveOnFoot.Input);
                break;

            case MoveCommand move:
                ApplyMove(move);
                break;

            case RotateCommand rotate:
                if (CascadeBusy)
                {
                    break;
                }

                if (LandingPhase == LandingPhase.None
                    && double.IsFinite(rotate.Pitch) && double.IsFinite(rotate.Yaw) && double.IsFinite(rotate.Roll))
                {
                    bool nonzero = Math.Abs(rotate.Pitch) > 1.0e-6
                        || Math.Abs(rotate.Yaw) > 1.0e-6
                        || Math.Abs(rotate.Roll) > 1.0e-6;
                    if (_autoNavActive)
                    {
                        if (!nonzero)
                        {
                            break;
                        }

                        AbortAutoNav("manual-rotation", NoticeKind.Warning, addNotice: true);
                    }

                    _rotationCommand = new Vector3D(rotate.Pitch, rotate.Yaw, rotate.Roll);
                }

                break;

            case SetTargetCommand target:
                ApplySetTarget(target);
                break;

            case DockCommand dock:
                ApplyDock(dock);
                break;

            case DockStationCommand:
                ApplyDockStation();
                break;

            case UndockStationCommand:
                ApplyUndockStation();
                break;

            case TakeOffCommand:
                ApplyTakeOff();
                break;

            case BuyCommodityCommand buyCommodity:
                ApplyBuyCommodity(buyCommodity);
                break;

            case SellCommodityCommand sellCommodity:
                ApplySellCommodity(sellCommodity);
                break;

            case JumpCommand jump:
                ApplyJump(jump);
                break;

            case BuyItemCommand buy:
                ApplyBuy(buy);
                break;

            case SellItemCommand sell:
                ApplySell(sell);
                break;

            case ChatCommand chat:
                _chatLog.Add($"[{chat.PlayerId}] {chat.Text}");
                if (_chatLog.Count > MaxChatLog)
                {
                    _chatLog.RemoveAt(0);
                }

                break;

            case ComputerLoadCommand computerLoad:
                _computer.TryLoadBuiltIn(computerLoad.ProgramId);
                break;

            case ComputerRunCommand:
                _computer.Run();
                break;

            case ComputerStopCommand:
                _computer.Stop();
                break;

            case ComputerKeyCommand computerKey:
                _computer.HandleTerminalKey(computerKey.Key);
                break;

            case SetSupercruiseCommand supercruise:
                ApplySupercruise(supercruise);
                break;

            case AcceptMissionCommand acceptMission:
                ApplyAcceptMission(acceptMission);
                break;

            case AbandonMissionCommand:
                ApplyAbandonMission();
                break;

            case RefuelCommand:
                ApplyRefuel();
                break;

            case NextRunCommand:
                ApplyNextRun();
                break;

            case AbandonRunCommand:
                ApplyAbandonRun();
                break;

            case SetAutoNavigateCommand autoNavigate:
                ApplyAutoNavigate(autoNavigate);
                break;

            case SetCascadeDriveCommand cascadeDrive:
                if (_autoNavActive)
                {
                    AbortAutoNav("manual-cascade", NoticeKind.Warning, addNotice: true);
                }

                ApplyCascadeDrive(cascadeDrive);
                break;

            case BarOrderCommand barOrder:
                ApplyBarOrder(barOrder);
                break;
        }
    }

    /// <summary>Внутреннее включение суперкруиза автопилотом (без проверки командных условий).</summary>
    private void EngageSupercruiseInternal()
    {
        SupercruiseActive = true;
        if (_frameBodyIndex >= 0)
        {
            // Выход из локального фрейма в суперкруиз: сохраняем инерциальную скорость
            // (v_inertial = v_rel + v_тела), чтобы не потерять скорость планеты при сбросе фрейма.
            Vector3D inertialVelocity = (_orientation.Rotate(ShipAxes.Forward) * _speed)
                + SystemModel.BodyVelocity(_frameBodyIndex, SimTime);
            _supercruiseSpeed = inertialVelocity.Length;
            _speed = _supercruiseSpeed;
        }
        else
        {
            _supercruiseSpeed = _speed;
        }

        ResetLocalFrame();
    }

    /// <summary>Внутреннее выключение суперкруиза (команда, автопилот или «Каскадёр»).</summary>
    private void DisengageSupercruiseInternal()
    {
        if (!SupercruiseActive)
        {
            return;
        }

        SupercruiseActive = false;
        _supercruiseSpeed = 0.0;
        _speed = Math.Min(_speed, _profile.MaxSpeed);
        _velocity = _orientation.Rotate(ShipAxes.Forward) * _speed;
        ResetLocalFrame();
        _gForce = Systems.Physics.GForce.Local(_orientation, _velocity, Vector3D.Zero, _angularVelocity);
    }

    private void ApplySupercruise(SetSupercruiseCommand command)
    {
        if (_autoNavActive)
        {
            AbortAutoNav("manual-supercruise", NoticeKind.Warning, addNotice: true);
        }

        if (CascadeBusy)
        {
            return;
        }

        if (!command.Engage)
        {
            // Выключение всегда разрешено, если суперкруиз активен, и не тратит топливо.
            DisengageSupercruiseInternal();
            return;
        }

        if (Destroyed || DockedBodyIndex >= 0 || DockedStation || LandingPhase != LandingPhase.None
            || Fuel <= 0.0 || SupercruiseActive || _flightMode != FlightMode.EliteAligned)
        {
            return;
        }

        // Включать суперкруиз можно только вне тормозного конверта любого тела (c_norm = 0.04444 AU).
        double speedLimit = SystemModel.SpeedLimitAt(_position, SimTime, _profile.MaxSpeed);
        if (speedLimit < _profile.MaxSpeed)
        {
            return;
        }

        EngageSupercruiseInternal();
    }

    private void ApplyMove(MoveCommand move)
    {
        if (!double.IsFinite(move.Forward) || !double.IsFinite(move.Strafe) || !double.IsFinite(move.Lift))
        {
            return;
        }

        if (CascadeBusy)
        {
            // На зарядке и каскадном транзите штурвал заблокирован; отмена зарядки — J (Engage=false).
            if (!_autoNavActive)
            {
                _thrustCommand = Vector3D.Zero;
            }

            return;
        }

        if (LandingPhase != LandingPhase.None)
        {
            // В посадке/на поверхности/на взлёте ручное управление тягой игнорируется.
            _thrustCommand = Vector3D.Zero;
            return;
        }

        var thrust = new Vector3D(move.Forward, move.Strafe, move.Lift);
        if (_autoNavActive)
        {
            if (thrust.Length <= 1.0e-6)
            {
                // Нулевая команда не должна затирать тягу автопилота и не считается ручным вводом.
                return;
            }

            AbortAutoNav("manual-thrust", NoticeKind.Warning, addNotice: true);
        }
        if (thrust.Length > 1e-6 && DockedBodyIndex >= 0)
        {
            // Любая тяга снимает корабль со стыковки (легаси-путь; посадка V2 использует TakeOffCommand).
            DockedBodyIndex = -1;
            _dockOffset = Vector3D.Zero;
            ResetLocalFrame();
        }

        if (thrust.Length > 1e-6 && Math.Abs(move.Forward) > 1e-6 && DockedStation)
        {
            // Отход от станции по тяге вперёд: корабль стартует с нулевой относительной
            // скоростью в локальном фрейме планеты-хозяина.
            DockedStation = false;
            _dockOffset = Vector3D.Zero;
            ResetLocalFrame();
            if (_flightMode == FlightMode.EliteAligned)
            {
                AttachLocalFrameAtCurrentPosition(SimTime);
            }
        }

        _thrustCommand = thrust.Length > 1.0 ? thrust.Normalized() : thrust;
    }

    private void ApplySetTarget(SetTargetCommand target)
    {
        if (LandingPhase != LandingPhase.None || IsCascadeInTransit)
        {
            return;
        }

        int newTarget;
        if (target.BodyIndex == StationTargetIndex)
        {
            newTarget = SystemModel.HasStation ? StationTargetIndex : -1;
        }
        else
        {
            newTarget = target.BodyIndex >= 0 && target.BodyIndex < SystemModel.BodyCount
                ? target.BodyIndex
                : -1;
        }

        if (_autoNavActive && newTarget != TargetBodyIndex)
        {
            AbortAutoNav("target-changed", NoticeKind.Warning, addNotice: true);
        }

        if (_cascadePhase == CascadeDrivePhase.Charging && newTarget != _cascadeSourceTargetIndex)
        {
            CancelCascade("target-changed", NoticeKind.Info);
        }

        TargetBodyIndex = newTarget;
    }

    /// <summary>
    /// Старт из дока станции: явный детерминированный переход Undock/Launch.
    /// Корабль остаётся в точке дока (без телепорта и смены сцены), ориентация — носом по нормали
    /// дока от станции, скорость в локальном фрейме планеты-хозяина нулевая. После этого тика
    /// работает обычная физика полёта и повторная стыковка (G) доступна сразу.
    /// </summary>
    private void ApplyUndockStation()
    {
        if (Destroyed || !DockedStation || IsCascadeInTransit || LandingPhase != LandingPhase.None)
        {
            return;
        }

        if (_expedition.Outside)
        {
            AddNotice(NoticeKind.Warning, "undock-denied", "Сначала вернитесь в корабль.");
            return;
        }

        if (_autoNavActive)
        {
            // Автопилот не ведёт корабль из дока: снимаем его без отдельного уведомления,
            // отстыковка и так сообщает игроку о смене состояния.
            AbortAutoNav("undock", NoticeKind.Info, addNotice: false);
        }

        // Позиция на момент конца прошлого тика: док-точка = центр станции + смещение по нормали дока.
        Vector3D stationPosition = SystemModel.StationPosition(SimTime);
        Vector3D outward = _position - stationPosition;
        if (outward.Length <= 1e-12)
        {
            // Смещение потеряно (старый сейв/тест): берём нормаль от планеты-хозяина, затем «вверх».
            int hostBody = SystemModel.Station?.HostBodyIndex ?? -1;
            outward = hostBody >= 0 ? stationPosition - SystemModel.BodyPosition(hostBody, SimTime) : Vector3D.Zero;
            if (outward.Length <= 1e-12)
            {
                outward = ShipAxes.Up;
            }
        }

        outward = outward.Normalized();
        DockedStation = false;
        DockedBodyIndex = -1;
        ResetKinematics();
        _position = stationPosition + (outward * SystemModel.StationDockRadius);
        _orientation = Quaternion.FromToRotation(ShipAxes.Forward, outward);
        if (_flightMode == FlightMode.EliteAligned)
        {
            // Нулевая скорость в локальном фрейме хозяина: без привязки первый тик дал бы
            // скачок скорости планеты (см. CancelLanding/CompleteTakeOff).
            AttachLocalFrameAtCurrentPosition(SimTime);
        }

        AddNotice(
            NoticeKind.Info,
            "station-undocked",
            "Отстыковка: «" + StationName + "». Свободный полёт · G — стыковка.");
    }

    private void ApplyDockStation()
    {
        if (Destroyed || IsCascadeInTransit)
        {
            return;
        }

        if (_cascadePhase == CascadeDrivePhase.Charging)
        {
            CancelCascade("dock-command", NoticeKind.Info);
        }

        if (_autoNavActive)
        {
            AbortAutoNav("dock-command", NoticeKind.Warning, addNotice: true);
        }

        if (!SystemModel.HasStation)
        {
            AddNotice(NoticeKind.Warning, "station-dock-denied", "В системе нет станции.");
            return;
        }

        if (DockedStation)
        {
            AddNotice(
                NoticeKind.Info,
                "station-dock-denied",
                "Вы уже на станции. E — хаб · тяга вперёд — отстыковка.");
            return;
        }

        if (DockedBodyIndex >= 0 || LandingPhase != LandingPhase.None)
        {
            AddNotice(NoticeKind.Warning, "station-dock-denied", "Сначала завершите посадку или взлёт.");
            return;
        }

        // Guided capture: команда G принимается в зоне 0.05 AU (7.5 млн км) от станции.
        // Ручной подлёт к 2-км станции в AU-единицах при 60 Гц невозможен (тик тяги = 187 км),
        // поэтому ядро детерминированно ставит корабль в док-точку станции.
        double distance = SystemModel.DistanceToStation(_position, SimTime);
        if (distance > SystemModel.StationCaptureRadius)
        {
            AddNotice(
                NoticeKind.Warning,
                "station-dock-far",
                "Стыковка невозможна: до станции " + InvariantText.Distance(distance)
                + " а.е., нужно не больше " + InvariantText.Distance(SystemModel.StationCaptureRadius)
                + " а.е. Подлетите ближе.");
            return;
        }

        PlaceAtStationDock(
            "station-docked",
            "Стыковка выполнена: «" + StationName + "». M — рынок · L — контракты · R — заправиться.");

        if (_runStatus == RunStatus.Active && _activeMission is { Status: MissionStatus.ReadyToReport })
        {
            CompleteMissionAtStation();
        }
    }

    /// <summary>
    /// Ставит корабль в док текущей станции детерминированно, без проверки дистанции:
    /// используется только как административное размещение на старте смены (бесшовный старт —
    /// игрок начинает в 3D-хабе станции, а не в открытом космосе у станции).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Позиция — док-точка станции на текущем <see cref="SimTime"/>, скорость и вращение обнулены,
    /// нос смотрит от станции (по нормали дока): тяга вперёд сразу снимает корабль с дока.
    /// В отличие от <see cref="DockStationCommand"/>, дистанция до станции не проверяется: это
    /// не действие игрока, а стартовое состояние (аналог <see cref="InitializeShip(Vector3D, Vector3D)"/>).
    /// </para>
    /// <para>
    /// Активная посадка/взлёт и вылазка на поверхность при этом сбрасываются (как при смене системы):
    /// в снимке не остаётся <see cref="LandingPhase.Landed"/> от старой площадки, поэтому следующая
    /// команда взлёта уже не запускает таймлайн от чужой планеты. Топливо за отменённую посадку
    /// не возвращается.
    /// </para>
    /// <para>
    /// Детерминирован: результат зависит только от мирового сида, текущей системы и <see cref="SimTime"/>.
    /// </para>
    /// </remarks>
    /// <returns>
    /// <see langword="true"/>, если в системе есть станция и корабль стоит в доке;
    /// <see langword="false"/>, если станции нет или корабль уничтожен.
    /// </returns>
    public bool StartDockedAtStation()
    {
        if (Destroyed || !SystemModel.HasStation)
        {
            return false;
        }

        if (DockedStation)
        {
            return true;
        }

        PlaceAtStationDock(
            "station-start-docked",
            "Смена начинается в доке станции «" + StationName + "». E — станция · тяга вперёд — отойти.");
        return true;
    }

    /// <summary>
    /// Общая посадка корабля в док-точку станции: обнуляет кинематику, ставит нос от станции
    /// и добавляет уведомление. Дистанцию и допустимость проверяет вызывающая сторона.
    /// </summary>
    private void PlaceAtStationDock(string noticeCode, string noticeText)
    {
        // Административная постановка в док завершает любую посадку/взлёт и вылазку: иначе в снимке
        // остался бы Landing = Landed с планетой (DockedStation = true), а TakeOffCommand запустил бы
        // таймлайн взлёта от старой площадки и телепортировал корабль к планете.
        ResetLanding();
        Vector3D stationPosition = SystemModel.StationPosition(SimTime);
        Vector3D outward = _position - stationPosition;
        outward = outward.Length > 1e-9 ? outward.Normalized() : ShipAxes.Up;
        DockedBodyIndex = -1;
        DockedStation = true;
        ResetKinematics();
        _dockOffset = outward * SystemModel.StationDockRadius;
        _position = stationPosition + _dockOffset;
        // Guided capture разворачивает корабль носом от станции (по нормали дока): отход тягой
        // вперёд не приводит к мгновенному столкновению с 2-км станцией при V2-масштабе.
        _orientation = Quaternion.FromToRotation(ShipAxes.Forward, outward);
        AddNotice(NoticeKind.Success, noticeCode, noticeText);
    }

    private void ApplyBuyCommodity(BuyCommodityCommand buy)
    {
        if (Destroyed)
        {
            return;
        }

        if (!DockedStation)
        {
            AddNotice(NoticeKind.Warning, "trade-denied", "Торговля доступна только на станции. Состыкуйтесь (G).");
            return;
        }

        if (buy.Quantity <= 0 || buy.CommodityId < 0 || buy.CommodityId >= CommodityCatalog.Count)
        {
            AddNotice(NoticeKind.Warning, "trade-denied", "Некорректный товар или количество.");
            return;
        }

        Commodity commodity = CommodityCatalog.GetById(buy.CommodityId);
        StationMarket market = SystemModel.Market;
        int used = TradeCargoUsed;
        int freeCapacity = Math.Max(0, TradeCargoCapacity - used);
        if (freeCapacity <= 0)
        {
            AddNotice(
                NoticeKind.Warning,
                "trade-cargo-full",
                "Трюм заполнен: " + InvariantText.Int(used) + " / " + InvariantText.Int(TradeCargoCapacity)
                + " ед. Продайте что-нибудь на рынке (M).");
            return;
        }

        int stock = market.Stock(buy.CommodityId);
        if (stock <= 0)
        {
            AddNotice(
                NoticeKind.Warning,
                "trade-out-of-stock",
                "На станции нет «" + commodity.Name + "» в нужном объёме: осталось 0 ед.");
            return;
        }

        int unitPrice = market.BuyPrice(buy.CommodityId);
        int desired = Math.Min(buy.Quantity, Math.Min(stock, freeCapacity));
        int affordable = unitPrice > 0
            ? (int)Math.Min(int.MaxValue, Math.Floor((Credits + 1e-9) / unitPrice))
            : int.MaxValue;
        int quantity = Math.Min(desired, Math.Max(0, affordable));
        if (quantity <= 0)
        {
            long need = (long)unitPrice * desired;
            AddNotice(
                NoticeKind.Warning,
                "trade-no-credits",
                "Не хватает кредитов: нужно " + InvariantText.Int(need) + " кр, есть "
                + InvariantText.Number(Credits) + ". Великий Архитектор в долг не даёт.");
            return;
        }

        long total = (long)unitPrice * quantity;
        Credits -= total;
        _tradeBuySpentCredits += total;
        _tradeCargo[buy.CommodityId] = _tradeCargo.GetValueOrDefault(buy.CommodityId) + quantity;
        market.RemoveStock(buy.CommodityId, quantity);

        if (quantity == buy.Quantity)
        {
            AddNotice(
                NoticeKind.Success,
                "trade-buy",
                "Куплено: «" + commodity.Name + "» ×" + InvariantText.Int(quantity) + " за "
                + InvariantText.Int(total) + " кр.");
            return;
        }

        string suffix = string.Empty;
        if (quantity == freeCapacity && freeCapacity < buy.Quantity)
        {
            suffix = " Трюм заполнен: " + InvariantText.Int(used + quantity) + " / "
                + InvariantText.Int(TradeCargoCapacity) + " ед.";
        }
        else if (quantity == affordable && affordable < Math.Min(stock, freeCapacity))
        {
            suffix = " Не хватает кредитов.";
        }
        else if (quantity == stock && stock < Math.Min(buy.Quantity, freeCapacity))
        {
            suffix = " На станции осталось " + InvariantText.Int(stock) + " ед.";
        }

        AddNotice(
            NoticeKind.Warning,
            "trade-buy-partial",
            "Куплено частично: «" + commodity.Name + "» ×" + InvariantText.Int(quantity) + " из "
            + InvariantText.Int(buy.Quantity) + " за " + InvariantText.Int(total) + " кр." + suffix);
    }

    private void ApplySellCommodity(SellCommodityCommand sell)
    {
        if (Destroyed)
        {
            return;
        }

        if (!DockedStation)
        {
            AddNotice(NoticeKind.Warning, "trade-denied", "Торговля доступна только на станции. Состыкуйтесь (G).");
            return;
        }

        if (sell.Quantity <= 0 || sell.CommodityId < 0 || sell.CommodityId >= CommodityCatalog.Count)
        {
            AddNotice(NoticeKind.Warning, "trade-denied", "Некорректный товар или количество.");
            return;
        }

        Commodity commodity = CommodityCatalog.GetById(sell.CommodityId);
        int owned = _tradeCargo.GetValueOrDefault(sell.CommodityId);
        if (owned <= 0)
        {
            AddNotice(NoticeKind.Warning, "trade-sell-none", "В трюме нет «" + commodity.Name + "».");
            return;
        }

        int quantity = Math.Min(sell.Quantity, owned);
        StationMarket market = SystemModel.Market;
        int unitPrice = market.SellPrice(sell.CommodityId);
        long total = (long)unitPrice * quantity;
        Credits += total;
        _tradeRevenueCredits += total;

        _tradeCargo[sell.CommodityId] = owned - quantity;
        if (_tradeCargo[sell.CommodityId] <= 0)
        {
            _tradeCargo.Remove(sell.CommodityId);
        }

        market.AddStock(sell.CommodityId, quantity);
        if (quantity == sell.Quantity)
        {
            AddNotice(
                NoticeKind.Success,
                "trade-sell",
                "Продано: «" + commodity.Name + "» ×" + InvariantText.Int(quantity) + " за "
                + InvariantText.Int(total) + " кр.");
        }
        else
        {
            AddNotice(
                NoticeKind.Warning,
                "trade-sell-partial",
                "Продано частично: «" + commodity.Name + "» ×" + InvariantText.Int(quantity) + " из "
                + InvariantText.Int(sell.Quantity) + " за " + InvariantText.Int(total) + " кр.");
        }
    }

    private void ApplyJump(JumpCommand jump)
    {
        if (IsCascadeInTransit)
        {
            return;
        }

        if (_cascadePhase == CascadeDrivePhase.Charging)
        {
            CancelCascade("jump", NoticeKind.Info);
        }

        if (_autoNavActive)
        {
            AbortAutoNav("jump", NoticeKind.Warning, addNotice: true);
        }

        double cost = MaxFuel * JumpFuelFraction;
        if (Destroyed || DockedBodyIndex >= 0 || DockedStation || LandingPhase != LandingPhase.None
            || !double.IsFinite(Fuel) || Fuel + 1e-12 < cost)
        {
            return;
        }

        if (jump.TargetGalaxyIndex < 0 || jump.TargetGalaxyIndex >= GalaxyGenerator.MaxGalaxyCount)
        {
            return;
        }

        _jumpShip ??= ShipGenerator.GenerateShip(WorldSeed, ShipType.Cruiser);
        ulong seed = SeedHelper.Combine(WorldSeed, "jump", (ulong)Tick ^ (ulong)jump.Sequence);
        JumpResult result = BlackHoleTravel.ComputeJump(seed, _jumpShip, jump.TargetGalaxyIndex);

        Fuel = Math.Max(0.0, Fuel - cost);

        if (result.Outcome == JumpOutcome.Destroyed)
        {
            DestroyShip(_position);
            return;
        }

        SetCurrentSystem(jump.TargetGalaxyIndex, 0);
    }

    private void ApplyBuy(BuyItemCommand buy)
    {
        if (Destroyed)
        {
            return;
        }

        if (buy.Quantity <= 0 || buy.ItemId < 0 || buy.ItemId >= ItemCatalog.Count)
        {
            AddNotice(NoticeKind.Warning, "item-denied", "Некорректный предмет или количество.");
            return;
        }

        Item item = ItemCatalog.GetById(buy.ItemId);
        long unitPrice = MarketSystem.GetBuyPrice(item, Economy, 1.0, ReputationFor(Faction));
        double total = (double)unitPrice * buy.Quantity;

        if (Credits + 1e-9 < total)
        {
            AddNotice(
                NoticeKind.Warning,
                "item-no-credits",
                "Не хватает кредитов: нужно " + InvariantText.Int((long)Math.Ceiling(total)) + " кр, есть "
                + InvariantText.Number(Credits) + ". Великий Архитектор в долг не даёт.");
            return;
        }

        Credits -= total;
        if (Math.Abs(Credits) < 1e-9)
        {
            Credits = 0.0;
        }

        _cargo[buy.ItemId] = _cargo.GetValueOrDefault(buy.ItemId) + buy.Quantity;
        AddNotice(
            NoticeKind.Success,
            "item-buy",
            "Куплено: «" + item.Name + "» ×" + InvariantText.Int(buy.Quantity) + " за "
            + InvariantText.Int((long)Math.Ceiling(total)) + " кр.");
    }

    private void ApplySell(SellItemCommand sell)
    {
        if (Destroyed)
        {
            return;
        }

        if (sell.Quantity <= 0 || sell.ItemId < 0 || sell.ItemId >= ItemCatalog.Count)
        {
            AddNotice(NoticeKind.Warning, "item-denied", "Некорректный предмет или количество.");
            return;
        }

        int owned = _cargo.GetValueOrDefault(sell.ItemId);
        if (owned < sell.Quantity)
        {
            AddNotice(NoticeKind.Warning, "item-not-owned", "В трюме нет нужного количества этого предмета.");
            return;
        }

        Item item = ItemCatalog.GetById(sell.ItemId);
        long unitPrice = MarketSystem.GetSellPrice(item, Economy, 1.0, ReputationFor(Faction));

        _cargo[sell.ItemId] = owned - sell.Quantity;
        if (_cargo[sell.ItemId] <= 0)
        {
            _cargo.Remove(sell.ItemId);
        }

        double total = (double)unitPrice * sell.Quantity;
        Credits += total;
        AddNotice(
            NoticeKind.Success,
            "item-sell",
            "Продано: «" + item.Name + "» ×" + InvariantText.Int(sell.Quantity) + " за "
            + InvariantText.Int((long)Math.Ceiling(total)) + " кр.");
    }

    // ---------- Смена «Смена»: контракты, таймер, квота, уведомления ----------

    /// <summary>Сбрасывает прогресс смены (метрики, таймер, флаги предупреждений), не трогая мир и корабль.</summary>
    private void ResetRunProgress()
    {
        _runStatus = RunStatus.Active;
        _runElapsed = 0.0;
        _runTimeRemaining = RunTimeLimitSeconds;
        _earnedCredits = 0.0;
        _missionRewardCredits = 0.0;
        _tradeBuySpentCredits = 0.0;
        _tradeRevenueCredits = 0.0;
        _refuelSpentCredits = 0.0;
        _missionsCompleted = 0;
        _missionsFailed = 0;
        _missionsExpired = 0;
        _missionsAbandoned = 0;
        _runReputationDelta = 0;
        _time60Warned = false;
        _time10Warned = false;
        _lowFuelWarned = false;
        _fuelEmptyNotified = false;
        _missionDeadlineWarned = false;
        ResetRareNoticeFlags();
        _bar.ResetRunCounters();
    }

    /// <summary>Сбрасывает разовые флаги уведомлений редких контрактов-обёрток.</summary>
    private void ResetRareNoticeFlags()
    {
        _rareFlightNoticed = false;
        _rareShakeNoticed = false;
        _rareHurryNoticed = false;
    }

    /// <summary>
    /// Добавляет уведомление с монотонным Id и ограничивает длину ленты.
    /// Повторный вызов с тем же кодом и тем же текстом не дублирует строку: прошлая запись
    /// заменяется новой (свежий Id, чтобы HUD перерисовал её, а не показал вторую копию).
    /// Разные причины с одним кодом (например, <c>station-dock-denied</c>) остаются разными строками.
    /// </summary>
    private void AddNotice(NoticeKind kind, string code, string text)
    {
        for (int i = _notices.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_notices[i].Code, code, StringComparison.Ordinal)
                && string.Equals(_notices[i].Text, text, StringComparison.Ordinal))
            {
                _notices.RemoveAt(i);
                break;
            }
        }

        _noticeSeq++;
        _notices.Add(new SimulationNotice(_noticeSeq, kind, code, text));
        while (_notices.Count > MaxNotices)
        {
            _notices.RemoveAt(0);
        }
    }

    private string RunBriefingText() => string.Concat(
        "СМЕНА ", InvariantText.Int(_runIndex + 1), " ОТКРЫТА. Квота: ",
        InvariantText.Number(RunQuotaCredits), " кр за ", InvariantText.Time(RunTimeLimitSeconds),
        ". Контракты — на доске станции (L). Не заставляйте Великого Архитектора ждать: он всё равно не смотрит.");

    private static string FactionName(FactionType faction) => faction switch
    {
        FactionType.EmpireOfDawn => "Империя Зари",
        FactionType.VoidSyndicate => "Синдикат Пустоты",
        FactionType.OrderOfKeepers => "Орден Хранителей",
        FactionType.FreeClans => "Свободные Кланы",
        _ => faction.ToString(),
    };

    private static string CommodityName(int commodityId)
        => commodityId >= 0 && commodityId < CommodityCatalog.Count
            ? CommodityCatalog.GetById(commodityId).Name
            : "—";

    private void ApplyReputation(FactionType faction, int delta)
    {
        int before = _reputation.GetValueOrDefault(faction);
        int after = ReputationSystem.Add(before, delta);
        _reputation[faction] = after;
        _runReputationDelta += after - before;
    }

    /// <summary>Проваливает/расторгает активный контракт, начисляет штраф и уведомление.</summary>
    private void FailActiveMission(
        MissionStatus terminalStatus,
        int reputationPenalty,
        string code,
        string text,
        NoticeKind kind)
    {
        if (_activeMission is not { } mission)
        {
            return;
        }

        _activeMission = null;
        ResetRareNoticeFlags();
        _missionsFailed++;
        if (terminalStatus == MissionStatus.Expired)
        {
            _missionsExpired++;
        }
        else if (terminalStatus == MissionStatus.Abandoned)
        {
            _missionsAbandoned++;
        }

        if (reputationPenalty > 0)
        {
            ApplyReputation(mission.Offer.Faction, -reputationPenalty);
        }

        AddNotice(kind, code, text);
    }

    /// <summary>Переводит активный контракт в ReadyToReport и добавляет уведомление.</summary>
    private void MakeMissionReady(string text)
    {
        if (_activeMission is not { } mission)
        {
            return;
        }

        _activeMission = mission with { Status = MissionStatus.ReadyToReport };
        AddNotice(NoticeKind.Success, "mission-ready", text);
    }

    /// <summary>
    /// Вызывается ядром посадки при касании поверхности (CompleteLanding/BeginTouchdown):
    /// доставка/снабжение/разведка на целевой планете переводят контракт в ReadyToReport.
    /// </summary>
    private void OnLandedOnBody(int bodyIndex)
    {
        if (_runStatus != RunStatus.Active || _activeMission is not { } mission)
        {
            return;
        }

        if (mission.Status is not (MissionStatus.Accepted or MissionStatus.InTransit))
        {
            return;
        }

        if (mission.Offer.TargetBodyIndex != bodyIndex)
        {
            return;
        }

        MissionOffer offer = mission.Offer;
        switch (offer.Type)
        {
            case MissionType.Delivery:
                MakeMissionReady("Груз доставлен. Вернитесь на станцию за расчётом: G — стыковка.");
                AddRareLandedNotice(offer);
                break;

            case MissionType.Survey:
                _activeMission = mission with
                {
                    Status = MissionStatus.ReadyToReport,
                    ProgressSeconds = offer.HoldSeconds,
                };
                AddNotice(
                    NoticeKind.Success,
                    "mission-ready",
                    "Данные сняты. Вернитесь на станцию за расчётом: G — стыковка.");
                AddRareLandedNotice(offer);
                break;

            case MissionType.Supply:
                int have = _tradeCargo.GetValueOrDefault(offer.CommodityId);
                if (have < offer.Quantity)
                {
                    AddNotice(
                        NoticeKind.Warning,
                        "mission-supply-short",
                        "Недостаточно товара для контракта: «" + CommodityName(offer.CommodityId) + "» "
                        + InvariantText.Int(have) + " / " + InvariantText.Int(offer.Quantity)
                        + " ед. Купите на рынке станции (M).");
                    return;
                }

                RemoveTradeCargo(offer.CommodityId, offer.Quantity);
                MakeMissionReady("Груз сдан. Вернитесь на станцию за расчётом: G — стыковка.");
                AddRareLandedNotice(offer);
                break;
        }
    }

    private void RemoveTradeCargo(int commodityId, int quantity)
    {
        int remaining = _tradeCargo.GetValueOrDefault(commodityId) - quantity;
        if (remaining > 0)
        {
            _tradeCargo[commodityId] = remaining;
        }
        else
        {
            _tradeCargo.Remove(commodityId);
        }
    }

    /// <summary>Завершает контракт в фазе ReadyToReport при нахождении на станции: выплата один раз.</summary>
    private void CompleteMissionAtStation()
    {
        if (_runStatus != RunStatus.Active || _activeMission is not { Status: MissionStatus.ReadyToReport } mission)
        {
            return;
        }

        MissionOffer offer = mission.Offer;
        RareContractKind rareKind = RareContractWrappers.Classify(offer);
        double elapsed = Math.Max(0.0, SimTime - mission.AcceptedAtSimTime);
        int adjustment = RareContractWrappers.CompletionAdjustment(
            rareKind,
            WorldSeed,
            offer.OfferIndex,
            elapsed,
            offer.DeadlineSeconds);
        int payout = Math.Max(0, offer.RewardCredits + adjustment);
        _activeMission = null;
        ResetRareNoticeFlags();
        Credits += payout;
        _earnedCredits += payout;
        _missionRewardCredits += payout;
        _missionsCompleted++;
        ApplyReputation(offer.Faction, offer.RewardReputation);
        AddNotice(
            NoticeKind.Success,
            "mission-completed",
            "Контракт выполнен: +" + InvariantText.Int(payout) + " кр, репутация +"
            + InvariantText.Int(offer.RewardReputation) + ". Возвращайтесь на доску за новым заданием.");
        if (rareKind != RareContractKind.None)
        {
            AddRareCompletedNotice(rareKind, adjustment);
        }

        if (_earnedCredits >= RunQuotaCredits)
        {
            EndRun(RunStatus.QuotaMet);
        }
    }

    /// <summary>Закрывает смену (идемпотентно) и добавляет финальное уведомление.</summary>
    private void EndRun(RunStatus status)
    {
        _expedition.EndWalk();
        if (_runStatus != RunStatus.Active)
        {
            return;
        }

        _runStatus = status;
        switch (status)
        {
            case RunStatus.QuotaMet:
                AddNotice(
                    NoticeKind.Success,
                    "run-quota-met",
                    "Квота выполнена! Смена закрыта — ваш «Полётный лист» готов.");
                break;

            case RunStatus.TimeExpired:
                _runTimeRemaining = 0.0;
                AddNotice(
                    NoticeKind.Danger,
                    "run-time-expired",
                    "Смена провалена: время вышло, квота " + InvariantText.Number(_earnedCredits)
                    + " / " + InvariantText.Number(RunQuotaCredits) + " кр.");
                break;

            case RunStatus.ShipDestroyed:
                AddNotice(
                    NoticeKind.Danger,
                    "run-ship-destroyed",
                    "Корабль уничтожен. Смена закрыта — ваш «Полётный лист» готов.");
                break;

            case RunStatus.Abandoned:
                AddNotice(NoticeKind.Warning, "run-abandoned", "Смена прервана. Полётный лист готов.");
                break;
        }
    }

    private void UpdateFuelNotices()
    {
        double lowThreshold = MaxFuel * LowFuelWarningFraction;
        if (Fuel <= lowThreshold)
        {
            if (!_lowFuelWarned)
            {
                _lowFuelWarned = true;
                AddNotice(
                    NoticeKind.Warning,
                    "fuel-low",
                    "Топливо на исходе: " + InvariantText.Number(Math.Max(0.0, Fuel)) + " / "
                    + InvariantText.Number(MaxFuel) + ".");
            }

            if (Fuel <= 0.0 && !_fuelEmptyNotified)
            {
                _fuelEmptyNotified = true;
                AddNotice(
                    NoticeKind.Danger,
                    "fuel-empty",
                    "Топливо на нуле. Двигатель ещё работает на упрямстве, но заправка и прыжок недоступны.");
            }
        }
        else
        {
            _lowFuelWarned = false;
            _fuelEmptyNotified = false;
        }
    }

    /// <summary>
    /// Обновляет состояние смены после тика: переходы контракта, дедлайн, удержание разведки,
    /// таймер смены с предупреждениями 60/10 с, завершение смены и топливные уведомления.
    /// </summary>
    private void UpdateRunAndMission(double deltaSeconds)
    {
        if (_runStatus != RunStatus.Active)
        {
            return;
        }

        if (Destroyed)
        {
            if (_activeMission is { } failed)
            {
                FailActiveMission(
                    MissionStatus.Failed,
                    MissionExpiredReputationPenalty,
                    "mission-failed",
                    "Контракт провален: «" + failed.Offer.Title + "». Репутация −"
                    + InvariantText.Int(MissionExpiredReputationPenalty) + ".",
                    NoticeKind.Danger);
            }

            EndRun(RunStatus.ShipDestroyed);
            return;
        }

        // Accepted → InTransit, как только корабль покинул станцию.
        if (_activeMission is { Status: MissionStatus.Accepted } accepted
            && !DockedStation && DockedBodyIndex < 0)
        {
            _activeMission = accepted with { Status = MissionStatus.InTransit };
            AddRareFlightNotice(accepted.Offer);
        }

        // Дедлайн контракта: строгое SimTime > DeadlineSimTime.
        if (_activeMission is { } expiring && SimTime > expiring.DeadlineSimTime)
        {
            FailActiveMission(
                MissionStatus.Expired,
                MissionExpiredReputationPenalty,
                "mission-expired",
                "Срок контракта истёк: «" + expiring.Offer.Title
                + "» (срок " + MissionDeadline.Format(expiring.Offer.DeadlineSeconds)
                + "). Заказчик уже написал жалобу. В трёх экземплярах. Репутация −"
                + InvariantText.Int(MissionExpiredReputationPenalty) + ".",
                NoticeKind.Danger);
        }

        // Предупреждение о скором истечении: один раз за контракт, по доле срока (25 % / 10 %).
        if (_activeMission is { } ticking && !_missionDeadlineWarned)
        {
            double remaining = Math.Max(0.0, ticking.DeadlineSimTime - SimTime);
            MissionDeadline.Level level = MissionDeadline.LevelFor(remaining, ticking.Offer.DeadlineSeconds);
            if (level is MissionDeadline.Level.Warning or MissionDeadline.Level.Urgent)
            {
                _missionDeadlineWarned = true;
                AddNotice(
                    NoticeKind.Warning,
                    "mission-deadline-soon",
                    "Срок контракта «" + ticking.Offer.Title + "»: "
                    + MissionDeadline.DescribeRemaining(remaining)
                    + ". Вернитесь на станцию (G) — иначе репутация −"
                    + InvariantText.Int(MissionExpiredReputationPenalty) + ".");
            }
        }

        // Редкие контракты-обёртки: шутливые уведомления о тряске и спешке (разово за контракт).
        if (_activeMission is { } rareActive
            && rareActive.Status is MissionStatus.Accepted or MissionStatus.InTransit or MissionStatus.ReadyToReport)
        {
            UpdateRareMissionNotices(rareActive);
        }

        // Прогресс разведки: удержание в зоне сканирования (или посадка на цель обрабатывается OnLandedOnBody).
        // Сканирование — полётное действие: из дока станции прогресс не идёт, даже если станция
        // находится внутри зоны цели. Иначе контракт «Разведка» на планету-хозяина закрывался бы
        // за 3 с стоя в доке, а выплата приходила бы сразу на станции (обход квоты смены).
        if (_activeMission is { } survey
            && survey.Status is MissionStatus.Accepted or MissionStatus.InTransit
            && survey.Offer.Type == MissionType.Survey
            && survey.Offer.HoldSeconds > 0.0)
        {
            bool inZone = !DockedStation
                && (DockedBodyIndex == survey.Offer.TargetBodyIndex
                    || SystemModel.DistanceToBody(survey.Offer.TargetBodyIndex, _position, SimTime)
                        <= SurveyRadiusFor(SystemModel, survey.Offer.TargetBodyIndex));
            if (inZone)
            {
                double progress = Math.Min(survey.Offer.HoldSeconds, survey.ProgressSeconds + deltaSeconds);
                _activeMission = survey with { ProgressSeconds = progress };
                if (progress >= survey.Offer.HoldSeconds - RunTimerEpsilon)
                {
                    MakeMissionReady("Данные сняты. Вернитесь на станцию за расчётом: G — стыковка.");
                }
            }
        }

        // Контракт готов к сдаче, а корабль уже на станции (например, разведка планеты-хозяина).
        if (_activeMission is { Status: MissionStatus.ReadyToReport } && DockedStation)
        {
            CompleteMissionAtStation();
            if (_runStatus != RunStatus.Active)
            {
                return;
            }
        }

        // Таймер смены.
        _runElapsed += deltaSeconds;
        _runTimeRemaining = Math.Max(0.0, RunTimeLimitSeconds - _runElapsed);
        if (!_time60Warned && _runTimeRemaining <= RunTimeWarning60Seconds && _runTimeRemaining > 0.0)
        {
            _time60Warned = true;
            AddNotice(
                NoticeKind.Warning,
                "run-time-60",
                "До конца смены осталось 60 с. Квота: " + InvariantText.Number(_earnedCredits)
                + " / " + InvariantText.Number(RunQuotaCredits) + " кр.");
        }

        if (!_time10Warned && _runTimeRemaining <= RunTimeWarning10Seconds && _runTimeRemaining > 0.0)
        {
            _time10Warned = true;
            AddNotice(NoticeKind.Danger, "run-time-10", "До конца смены осталось 10 с!");
        }

        if (_runElapsed >= RunTimeLimitSeconds - RunTimerEpsilon)
        {
            _runElapsed = RunTimeLimitSeconds;
            _runTimeRemaining = 0.0;
            if (_activeMission is { } unfinished)
            {
                FailActiveMission(
                    MissionStatus.Expired,
                    MissionExpiredReputationPenalty,
                    "mission-expired",
                    "Смена закрыта: срок контракта «" + unfinished.Offer.Title + "» истёк. Репутация −"
                    + InvariantText.Int(MissionExpiredReputationPenalty) + ".",
                    NoticeKind.Danger);
            }

            EndRun(RunStatus.TimeExpired);
            return;
        }

        UpdateFuelNotices();
    }

    private void ApplyAcceptMission(AcceptMissionCommand command)
    {
        if (_runStatus != RunStatus.Active)
        {
            AddNotice(NoticeKind.Warning, "mission-accept-denied", "Смена закрыта: новые контракты не принимаются.");
            return;
        }

        if (Destroyed)
        {
            return;
        }

        if (!DockedStation)
        {
            AddNotice(
                NoticeKind.Warning,
                "mission-accept-denied",
                "Контракты доступны только на станции. Состыкуйтесь (G).");
            return;
        }

        if (_activeMission is { } current)
        {
            AddNotice(
                NoticeKind.Warning,
                "mission-accept-denied",
                "Контракт уже активен: «" + current.Offer.Title
                + "». Сначала закройте его на станции — Архитектор не любит параллельные процессы.");
            return;
        }

        MissionOffer? selected = null;
        foreach (MissionOffer offer in _offers)
        {
            if (offer.OfferIndex == command.OfferIndex)
            {
                selected = offer;
                break;
            }
        }

        if (selected is null || selected.TargetBodyIndex < 0 || selected.TargetBodyIndex >= SystemModel.BodyCount)
        {
            AddNotice(NoticeKind.Warning, "mission-accept-denied", "Такого контракта нет на доске.");
            return;
        }

        AcceptMissionOffer(selected);
    }

    /// <summary>Активирует выбранное предложение (общая логика команды и старта из хаба).</summary>
    private void AcceptMissionOffer(MissionOffer selected)
    {
        _activeMission = new MissionState(
            selected,
            MissionStatus.Accepted,
            SimTime,
            SimTime + selected.DeadlineSeconds,
            0.0);
        _missionDeadlineWarned = false;
        ResetRareNoticeFlags();
        TargetBodyIndex = selected.TargetBodyIndex;
        _offerCursor = selected.OfferIndex + 1;
        RegenerateOffers();
        if (_autoNavActive)
        {
            AbortAutoNav("target-changed", NoticeKind.Warning, addNotice: true);
        }

        AddNotice(NoticeKind.Success, "mission-accepted", MissionAcceptedText(selected));
        AddRareAcceptedNotice(selected);
    }

    /// <summary>Добавляет шутливое уведомление редкой обёртки при принятии контракта.</summary>
    private void AddRareAcceptedNotice(MissionOffer offer)
    {
        switch (RareContractWrappers.Classify(offer))
        {
            case RareContractKind.CursedToaster:
                AddNotice(
                    NoticeKind.Warning,
                    "rare-toaster-accepted",
                    "Тостер принят на борт. Он уже не одобряет этот курс и просит не кантовать. Управление он не трогает — пока.");
                break;

            case RareContractKind.SpecialCake:
                AddNotice(
                    NoticeKind.Info,
                    "rare-cake-accepted",
                    "Торт особой важности на борту. НЕ КАНТОВАТЬ, ЭТО ЮБИЛЕЙ. Срок сокращён, плавнее на манёврах.");
                break;

            case RareContractKind.CargoCompanion:
                AddNotice(
                    NoticeKind.Info,
                    "rare-companion-accepted",
                    "Товарищ по грузу на борту: «Плавнее, я же икона. И вообще, я тут не просто ящик».");
                break;
        }
    }

    /// <summary>Добавляет реплику редкой обёртки при выходе в рейс (один раз за контракт).</summary>
    private void AddRareFlightNotice(MissionOffer offer)
    {
        if (_rareFlightNoticed)
        {
            return;
        }

        _rareFlightNoticed = true;
        switch (RareContractWrappers.Classify(offer))
        {
            case RareContractKind.CursedToaster:
                AddNotice(NoticeKind.Warning, "rare-toaster-flight", "ТОСТЕР НЕ ОДОБРЯЕТ ЭТОТ КУРС. Бортовой ПК с ним солидарен.");
                break;

            case RareContractKind.SpecialCake:
                AddNotice(NoticeKind.Info, "rare-cake-flight", "Торт особой важности: крем держится, но манёвры лучше плавнее. Плавнее, торт!");
                break;

            case RareContractKind.CargoCompanion:
                AddNotice(
                    NoticeKind.Info,
                    "rare-companion-flight",
                    "Товарищ по грузу: «Ты летишь как Орден молится. Ещё один такой манёвр — и я подам в канцелярию».");
                break;
        }
    }

    /// <summary>Разовые уведомления торта о перегрузке и истекающем сроке.</summary>
    private void UpdateRareMissionNotices(MissionState mission)
    {
        if (RareContractWrappers.Classify(mission.Offer) != RareContractKind.SpecialCake)
        {
            return;
        }

        if (!_rareShakeNoticed
            && mission.Status is MissionStatus.Accepted or MissionStatus.InTransit
            && GForceMagnitude >= RareContractWrappers.CakeShakeGForce)
        {
            _rareShakeNoticed = true;
            AddNotice(
                NoticeKind.Warning,
                "rare-cake-shake",
                "Торт особой важности: перегрузка! Крем поехал, надпись «С юбилеем» сползла. Плавнее, торт!");
        }

        double remaining = mission.DeadlineSimTime - SimTime;
        if (!_rareHurryNoticed
            && remaining > 0.0
            && remaining <= mission.Offer.DeadlineSeconds * RareContractWrappers.CakeHurryThreshold)
        {
            _rareHurryNoticed = true;
            AddNotice(
                NoticeKind.Warning,
                "rare-cake-hurry",
                "Торт особой важности: срок на исходе, глазурь начинает подтаивать. Плавнее, торт!");
        }
    }

    /// <summary>Реплика редкой обёртки при доставке груза на целевую планету.</summary>
    private void AddRareLandedNotice(MissionOffer offer)
    {
        switch (RareContractWrappers.Classify(offer))
        {
            case RareContractKind.CursedToaster:
                AddNotice(
                    NoticeKind.Warning,
                    "rare-toaster-landed",
                    "Тостер прибыл. Он всё ещё не одобряет вашу посадку, но уже молчит.");
                break;

            case RareContractKind.SpecialCake:
                AddNotice(
                    NoticeKind.Info,
                    "rare-cake-landed",
                    "Торт особой важности на месте. Глазурь подаёт признаки жизни.");
                break;

            case RareContractKind.CargoCompanion:
                AddNotice(
                    NoticeKind.Info,
                    "rare-companion-landed",
                    "Товарищ по грузу высажен: «Сносно. Для не-Ордена».");
                break;
        }
    }

    /// <summary>Итоговое уведомление редкой обёртки с деталями бонуса или штрафа.</summary>
    private void AddRareCompletedNotice(RareContractKind kind, int adjustment)
    {
        switch (kind)
        {
            case RareContractKind.CursedToaster:
                AddNotice(
                    adjustment >= 0 ? NoticeKind.Success : NoticeKind.Warning,
                    "rare-toaster-completed",
                    adjustment > 0
                        ? "Тостер успокоен экзорцизмом: +" + InvariantText.Int(adjustment)
                            + " кр к выплате. Рекомендуем не включать."
                        : "Тостер всё-таки подгорел: −" + InvariantText.Int(-adjustment)
                            + " кр из выплаты. Он предупреждал.");
                break;

            case RareContractKind.SpecialCake:
                string text = adjustment switch
                {
                    RareContractWrappers.CakeFastBonusCredits =>
                        "Торт особой важности доставлен целым: +" + InvariantText.Int(adjustment)
                        + " кр за скорость. Юбилей спасён.",
                    RareContractWrappers.CakeSteadyBonusCredits =>
                        "Торт особой важности доставлен почти целым: +" + InvariantText.Int(adjustment)
                        + " кр. Надпись «С юбилеем» слегка съехала.",
                    -RareContractWrappers.CakeMeltedPenaltyCredits =>
                        "Торт особой важности доставлен подтаявшим: −" + InvariantText.Int(-adjustment)
                        + " кр. Это уже почти не торт.",
                    _ => "Торт особой важности доставлен. Крем на месте, претензий нет.",
                };
                AddNotice(
                    adjustment >= 0 ? NoticeKind.Success : NoticeKind.Warning,
                    "rare-cake-completed",
                    text);
                break;

            case RareContractKind.CargoCompanion:
                AddNotice(
                    adjustment >= 0 ? NoticeKind.Success : NoticeKind.Warning,
                    "rare-companion-completed",
                    adjustment > 0
                        ? "Товарищ по грузу доставлен: «Неплохо, для не-Ордена». Чаевые +"
                            + InvariantText.Int(adjustment) + " кр."
                        : "Товарищ по грузу доставлен: «Ещё один такой манёвр — и я подам в канцелярию». Вычет −"
                            + InvariantText.Int(-adjustment) + " кр.");
                break;
        }
    }

    private static string MissionAcceptedText(MissionOffer selected)
    {
        string body = selected.Type switch
        {
            MissionType.Delivery =>
                "Контракт принят: доставка «" + CommodityName(selected.CommodityId) + "» → "
                + selected.TargetPlanetName + ". Стыкуйтесь с планетой: F.",
            MissionType.Survey =>
                "Контракт принят: разведка " + selected.TargetPlanetName
                + ". Держитесь в зоне сканирования " + InvariantText.Number(selected.HoldSeconds) + " с.",
            _ =>
                "Контракт принят: снабжение " + selected.TargetPlanetName + ". Купите "
                + InvariantText.Int(selected.Quantity) + " ед. «" + CommodityName(selected.CommodityId)
                + "» на рынке (M).",
        };

        // Срок всегда называем числом при принятии: игрок должен видеть запас времени, а не узнавать о нём на HUD.
        return body + " " + MissionDeadline.Describe(selected.DeadlineSeconds) + ".";
    }

    /// <summary>
    /// Активирует контракт с начальной доски (хаб станции до старта полёта). Неизвестный индекс
    /// безопасно отклоняется уведомлением mission-accept-denied, состояние не меняется.
    /// </summary>
    private void ApplyInitialMissionOffer(int offerIndex)
    {
        if (_runStatus != RunStatus.Active || Destroyed)
        {
            AddNotice(NoticeKind.Warning, "mission-accept-denied", "Контракт недоступен: смена закрыта или корабль уничтожен.");
            return;
        }

        MissionOffer? selected = null;
        foreach (MissionOffer offer in _offers)
        {
            if (offer.OfferIndex == offerIndex)
            {
                selected = offer;
                break;
            }
        }

        if (selected is null || selected.TargetBodyIndex < 0 || selected.TargetBodyIndex >= SystemModel.BodyCount)
        {
            AddNotice(NoticeKind.Warning, "mission-accept-denied", "Такого контракта нет на доске.");
            return;
        }

        AcceptMissionOffer(selected);
    }

    private void ApplyAbandonMission()
    {
        if (_runStatus != RunStatus.Active)
        {
            AddNotice(NoticeKind.Warning, "mission-abandon-denied", "Смена закрыта.");
            return;
        }

        if (!DockedStation)
        {
            AddNotice(
                NoticeKind.Warning,
                "mission-abandon-denied",
                "Расторгнуть контракт можно только на станции. Состыкуйтесь (G).");
            return;
        }

        if (_activeMission is not { } mission)
        {
            AddNotice(NoticeKind.Warning, "mission-abandon-denied", "Нет активного контракта.");
            return;
        }

        FailActiveMission(
            MissionStatus.Abandoned,
            MissionAbandonedReputationPenalty,
            "mission-abandoned",
            "Контракт расторгнут: «" + mission.Offer.Title + "». Репутация −"
            + InvariantText.Int(MissionAbandonedReputationPenalty) + ".",
            NoticeKind.Warning);
    }

    private void ApplyRefuel()
    {
        if (Destroyed)
        {
            return;
        }

        if (_runStatus != RunStatus.Active)
        {
            AddNotice(NoticeKind.Warning, "refuel-denied", "Смена закрыта: заправка недоступна.");
            return;
        }

        if (!DockedStation)
        {
            AddNotice(NoticeKind.Warning, "refuel-denied", "Заправка доступна только на станции. Состыкуйтесь (G).");
            return;
        }

        double missing = MaxFuel - Fuel;
        if (missing <= 1e-9)
        {
            AddNotice(NoticeKind.Info, "refuel-full", "Бак полон.");
            return;
        }

        int cost = Math.Max(0, (int)Math.Ceiling((missing * RefuelPricePerUnit) - 1e-9));
        if (Credits + 1e-9 < cost)
        {
            AddNotice(
                NoticeKind.Warning,
                "refuel-credits",
                "Не хватает кредитов на заправку: нужно " + InvariantText.Int(cost) + " кр, есть "
                + InvariantText.Number(Credits) + ". Великий Архитектор в долг не даёт.");
            return;
        }

        Credits -= cost;
        if (Math.Abs(Credits) < 1e-9)
        {
            Credits = 0.0;
        }

        Fuel = MaxFuel;
        _refuelSpentCredits += cost;
        _lowFuelWarned = false;
        _fuelEmptyNotified = false;
        AddNotice(
            NoticeKind.Success,
            "refuel",
            "Заправка: +" + InvariantText.Number(missing) + " ед. за " + InvariantText.Int(cost) + " кр.");
    }

    private void ApplyBarOrder(BarOrderCommand command)
    {
        if (Destroyed)
        {
            AddNotice(NoticeKind.Warning, BarOrderRules.DeniedCode, "Буфет закрыт: корабль уничтожен.");
            return;
        }

        if (_runStatus != RunStatus.Active)
        {
            AddNotice(NoticeKind.Warning, BarOrderRules.DeniedCode, "Смена закрыта: буфет больше не обслуживает.");
            return;
        }

        if (!DockedStation)
        {
            AddNotice(NoticeKind.Warning, BarOrderRules.DeniedCode, "Буфет только на станции. Состыкуйтесь (G).");
            return;
        }

        BarOrderOutcome outcome = BarOrderRules.Evaluate(command.ItemId, command.Takeaway, Credits);
        if (!outcome.Success || outcome.Item is null)
        {
            AddNotice(NoticeKind.Warning, outcome.Code, outcome.Text);
            return;
        }

        Credits -= outcome.PriceCredits;
        if (Math.Abs(Credits) < 1e-9)
        {
            Credits = 0.0;
        }

        _bar.Record(outcome.Item, command.Takeaway);
        AddNotice(NoticeKind.Success, outcome.Code, outcome.Text);
        if (!command.Takeaway && _bar.OrdersHere == 5)
        {
            AddNotice(NoticeKind.Info, BarOrderRules.FifthOrderCode, BarOrderRules.FifthOrderLine);
        }
    }

    private void ApplyAbandonRun()
    {
        if (_runStatus != RunStatus.Active)
        {
            AddNotice(NoticeKind.Warning, "run-abandon-denied", "Смена уже закрыта.");
            return;
        }

        if (_autoNavActive)
        {
            AbortAutoNav("run-abandoned", NoticeKind.Warning, addNotice: true);
        }

        if (_cascadePhase == CascadeDrivePhase.Charging)
        {
            CancelCascade("run-abandoned", NoticeKind.Warning);
        }

        if (_activeMission is { } mission)
        {
            FailActiveMission(
                MissionStatus.Abandoned,
                MissionAbandonedReputationPenalty,
                "mission-abandoned",
                "Контракт расторгнут: «" + mission.Offer.Title + "». Репутация −"
                + InvariantText.Int(MissionAbandonedReputationPenalty) + ".",
                NoticeKind.Warning);
        }

        EndRun(RunStatus.Abandoned);
    }

    private void ApplyNextRun()
    {
        if (_runStatus == RunStatus.Active)
        {
            AddNotice(NoticeKind.Warning, "next-run-denied", "Сначала завершите смену.");
            return;
        }

        _runIndex++;
        _expedition.BeginNextRun();
        _runSeed = DeriveRunSeed(WorldSeed, _runIndex);
        Credits = StartingCredits;
        Fuel = _profile.FuelMass;
        _tradeCargo.Clear();
        _cargo.Clear();
        Destroyed = false;
        _activeMission = null;
        _offerCursor = 0;
        _notices.Clear();
        ResetRunProgress();

        // Тот же мир и та же система: корабль снова у станции, рынок и посадка сброшены, доска — новая.
        SetCurrentSystem(GalaxyIndex, SystemIndex);
        AddNotice(NoticeKind.Info, "run-started", RunBriefingText());
    }
}
