using System;
using System.Collections.Generic;
using DarkSpace.Core.Computers;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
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

    /// <summary>Доля топлива, расходуемая на один межгалактический прыжок.</summary>
    public const double JumpFuelFraction = 0.25;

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
    private readonly Dictionary<FactionType, int> _reputation = new();
    private readonly ShipPhysicsProfile _profile;
    private readonly Archi16Machine _computer = new();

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
    /// Мягкий ограничитель скорости вблизи станций и планет в <see cref="FlightMode.EliteAligned"/>.
    /// Не влияет на <see cref="FlightMode.Newtonian"/> и не заменяет столкновения.
    /// </summary>
    public bool ApproachAssistEnabled { get; set; } = true;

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

    /// <summary>Сколько команд находится в очереди на обработку.</summary>
    public int PendingCommandCount => _pending.Count;

    /// <summary>Бортовой ПК «Архитектор-16» (детерминированная 16-битная ВМ).</summary>
    public Archi16Machine Computer => _computer;

    /// <summary>
    /// Создаёт новую симуляцию.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="profile">Физический профиль корабля игрока (по умолчанию — <see cref="ShipPhysicsProfile.Default"/>).</param>
    public WorldSimulation(ulong worldSeed, ShipPhysicsProfile? profile = null)
    {
        WorldSeed = worldSeed;
        _profile = profile ?? ShipPhysicsProfile.Default;
        _profile.Validate();
        AngularAssistDamping = _profile.AngularDamping;
        Fuel = _profile.FuelMass;
        SetCurrentSystem(0, 0);
        _computer.TryLoadBuiltIn(DefaultComputerProgramId);
    }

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

        if (!Destroyed)
        {
            if (LandingPhase is LandingPhase.Descent or LandingPhase.Takeoff)
            {
                AdvanceLanding(deltaSeconds);
            }
            else if (DockedBodyIndex < 0 && !DockedStation)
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
        double speedLimit = ApproachAssistEnabled
            ? SystemModel.SpeedLimitAt(_position, SimTime, _profile.MaxSpeed)
            : _profile.MaxSpeed;
        if (_speed > speedLimit)
        {
            _speed = Math.Max(speedLimit, _speed - (_profile.SpeedAcceleration * deltaSeconds));
        }

        double controlledDelta = _speed - startSpeed;
        Vector3D nose = _orientation.Rotate(ShipAxes.Forward);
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
        _velocity = newVelocity;
        _speed = newVelocity.Length;
        return thrustAcceleration1;
    }

    /// <summary>Небольшое смещение наружу после контакта, чтобы корабль не оставался на границе сферы, AU.</summary>
    private const double ContactSurfaceEpsilon = 1e-12;

    /// <summary>
    /// Разрешает столкновения за тик: непрерывный свип по отрезку [shipStart, shipEnd] относительно
    /// движущихся по Кеплеру тел. Контакт с планетой может закончиться посадкой (мягкое касание),
    /// отскоком (средняя скорость) или разрушением; газовый гигант и звезда — разрушение.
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

    private void ResolvePlanetContact(Contact contact, Vector3D position, double t1)
    {
        SystemBody body = SystemModel.Body(contact.BodyIndex);
        if (body.Planet.Type == PlanetType.GasGiant)
        {
            // Газовый гигант не имеет твёрдой поверхности: вход в плотные слои = разрушение.
            DestroyShip(position);
            return;
        }

        if (contact.RelativeSpeed <= LandingProfile.MaxTouchdownSpeed
            && contact.ClosingSpeed <= LandingProfile.MaxTouchdownRadialSpeed)
        {
            BeginTouchdown(contact.BodyIndex, contact.Normal, t1);
            return;
        }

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
        Destroyed = true;
        DockedBodyIndex = -1;
        DockedStation = false;
        ResetKinematics();
        ResetLanding();
        _position = position;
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
            CaptureLandingSnapshot());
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
    }

    private void Apply(IGameCommand command)
    {
        switch (command)
        {
            case MoveCommand move:
                ApplyMove(move);
                break;

            case RotateCommand rotate:
                if (LandingPhase == LandingPhase.None
                    && double.IsFinite(rotate.Pitch) && double.IsFinite(rotate.Yaw) && double.IsFinite(rotate.Roll))
                {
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

            case SetSupercruiseCommand supercruise:
                ApplySupercruise(supercruise);
                break;
        }
    }

    private void ApplySupercruise(SetSupercruiseCommand command)
    {
        if (!command.Engage)
        {
            // Выключение всегда разрешено, если суперкруиз активен, и не тратит топливо.
            if (SupercruiseActive)
            {
                SupercruiseActive = false;
                _supercruiseSpeed = 0.0;
                _speed = Math.Min(_speed, _profile.MaxSpeed);
                _velocity = _orientation.Rotate(ShipAxes.Forward) * _speed;
                ResetLocalFrame();
                _gForce = Systems.Physics.GForce.Local(_orientation, _velocity, Vector3D.Zero, _angularVelocity);
            }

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

    private void ApplyMove(MoveCommand move)
    {
        if (!double.IsFinite(move.Forward) || !double.IsFinite(move.Strafe) || !double.IsFinite(move.Lift))
        {
            return;
        }

        if (LandingPhase != LandingPhase.None)
        {
            // В посадке/на поверхности/на взлёте ручное управление тягой игнорируется.
            _thrustCommand = Vector3D.Zero;
            return;
        }

        var thrust = new Vector3D(move.Forward, move.Strafe, move.Lift);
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
        if (LandingPhase != LandingPhase.None)
        {
            return;
        }

        TargetBodyIndex = target.BodyIndex >= 0 && target.BodyIndex < SystemModel.BodyCount
            ? target.BodyIndex
            : -1;
    }

    private void ApplyDockStation()
    {
        if (Destroyed || DockedStation || DockedBodyIndex >= 0 || LandingPhase != LandingPhase.None || !SystemModel.HasStation)
        {
            return;
        }

        // Guided capture: команда G принимается в зоне 0.05 AU (7.5 млн км) от станции.
        // Ручной подлёт к 2-км станции в AU-единицах при 60 Гц невозможен (тик тяги = 187 км),
        // поэтому ядро детерминированно ставит корабль в док-точку станции.
        double distance = SystemModel.DistanceToStation(_position, SimTime);
        if (distance <= SystemModel.StationCaptureRadius)
        {
            Vector3D stationPosition = SystemModel.StationPosition(SimTime);
            Vector3D outward = _position - stationPosition;
            outward = outward.Length > 1e-9 ? outward.Normalized() : ShipAxes.Up;
            DockedBodyIndex = -1;
            DockedStation = true;
            ResetKinematics();
            _dockOffset = outward * SystemModel.StationDockRadius;
            _position = stationPosition + _dockOffset;
        }
    }

    private void ApplyBuyCommodity(BuyCommodityCommand buy)
    {
        if (Destroyed || !DockedStation || buy.Quantity <= 0 || buy.CommodityId < 0 || buy.CommodityId >= CommodityCatalog.Count)
        {
            return;
        }

        StationMarket market = SystemModel.Market;
        int available = market.Stock(buy.CommodityId);
        int quantity = Math.Min(buy.Quantity, available);
        if (quantity <= 0)
        {
            return;
        }

        int unitPrice = market.BuyPrice(buy.CommodityId);
        long total = (long)unitPrice * quantity;
        if (Credits < total)
        {
            quantity = (int)Math.Min(quantity, Credits / unitPrice);
            if (quantity <= 0)
            {
                return;
            }

            total = (long)unitPrice * quantity;
        }

        Credits -= total;
        _tradeCargo[buy.CommodityId] = _tradeCargo.GetValueOrDefault(buy.CommodityId) + quantity;
        market.RemoveStock(buy.CommodityId, quantity);
    }

    private void ApplySellCommodity(SellCommodityCommand sell)
    {
        if (Destroyed || !DockedStation || sell.Quantity <= 0 || sell.CommodityId < 0 || sell.CommodityId >= CommodityCatalog.Count)
        {
            return;
        }

        int owned = _tradeCargo.GetValueOrDefault(sell.CommodityId);
        int quantity = Math.Min(sell.Quantity, owned);
        if (quantity <= 0)
        {
            return;
        }

        StationMarket market = SystemModel.Market;
        int unitPrice = market.SellPrice(sell.CommodityId);
        Credits += (double)unitPrice * quantity;

        _tradeCargo[sell.CommodityId] = owned - quantity;
        if (_tradeCargo[sell.CommodityId] <= 0)
        {
            _tradeCargo.Remove(sell.CommodityId);
        }

        market.AddStock(sell.CommodityId, quantity);
    }

    private void ApplyJump(JumpCommand jump)
    {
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
            Destroyed = true;
            DockedBodyIndex = -1;
            DockedStation = false;
            ResetKinematics();
            ResetLanding();
            return;
        }

        SetCurrentSystem(jump.TargetGalaxyIndex, 0);
    }

    private void ApplyBuy(BuyItemCommand buy)
    {
        if (Destroyed || buy.Quantity <= 0 || buy.ItemId < 0 || buy.ItemId >= ItemCatalog.Count)
        {
            return;
        }

        Item item = ItemCatalog.GetById(buy.ItemId);
        long unitPrice = MarketSystem.GetBuyPrice(item, Economy, 1.0, ReputationFor(Faction));
        double total = (double)unitPrice * buy.Quantity;

        if (Credits < total)
        {
            return;
        }

        Credits -= total;
        _cargo[buy.ItemId] = _cargo.GetValueOrDefault(buy.ItemId) + buy.Quantity;
    }

    private void ApplySell(SellItemCommand sell)
    {
        if (Destroyed || sell.Quantity <= 0 || sell.ItemId < 0 || sell.ItemId >= ItemCatalog.Count)
        {
            return;
        }

        int owned = _cargo.GetValueOrDefault(sell.ItemId);
        if (owned < sell.Quantity)
        {
            return;
        }

        Item item = ItemCatalog.GetById(sell.ItemId);
        long unitPrice = MarketSystem.GetSellPrice(item, Economy, 1.0, ReputationFor(Faction));

        _cargo[sell.ItemId] = owned - sell.Quantity;
        if (_cargo[sell.ItemId] <= 0)
        {
            _cargo.Remove(sell.ItemId);
        }

        Credits += (double)unitPrice * sell.Quantity;
    }
}
