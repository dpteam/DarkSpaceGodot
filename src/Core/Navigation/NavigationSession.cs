using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Состояние навигационного сеанса.</summary>
public enum NavigationSessionState
{
    /// <summary>Сеанс не начат.</summary>
    Idle = 0,

    /// <summary>План построен, но сеанс ещё не активен.</summary>
    Planned = 1,

    /// <summary>Полёт к цели активен.</summary>
    Active = 2,

    /// <summary>Цель достигнута.</summary>
    Completed = 3,

    /// <summary>Сеанс отменён пилотом.</summary>
    Cancelled = 4,

    /// <summary>Полёт отклонён (нет топлива/технологии/допуска и т. п.).</summary>
    Denied = 5,
}

/// <summary>Вид маркера цели для HUD/оверлея полёта.</summary>
public enum NavigationMarkerKind
{
    /// <summary>Нет маркера.</summary>
    None = 0,

    /// <summary>Планета/тело в текущей системе.</summary>
    Body = 1,

    /// <summary>Станция в текущей системе.</summary>
    Station = 2,

    /// <summary>Система/узел карты (межсистемный маркер).</summary>
    System = 3,

    /// <summary>Аттрактор (инвертированная галактика).</summary>
    Attractor = 4,

    /// <summary>Свободные координаты.</summary>
    Coordinates = 5,
}

/// <summary>Заказ навигации, принятый полётом: цель, план, автопилот и источник.</summary>
public sealed record NavigationIntent
{
    /// <summary>Цель полёта.</summary>
    public required NavigationTarget Target { get; init; }

    /// <summary>Готовый план полёта.</summary>
    public required TravelPlan Plan { get; init; }

    /// <summary>Начальный узел/система корабля.</summary>
    public string FromNodeId { get; init; } = string.Empty;

    /// <summary>Включать автопилот к локальной цели (N).</summary>
    public bool AutoPilot { get; init; } = true;

    /// <summary>Игровое время выдачи заказа.</summary>
    public double IssuedAtGameTime { get; init; }

    /// <summary>Источник заказа (<c>map</c>, <c>visited</c>, <c>nav</c>).</summary>
    public string Source { get; init; } = "map";

    /// <summary>Детерминированный id заказа.</summary>
    public string IntentId { get; init; } = string.Empty;

    /// <summary>Креативный ли заказ.</summary>
    public bool Creative => Plan.IsCreative;

    /// <summary>Строит интент из заказа и плана (детерминированный id).</summary>
    /// <param name="order">Заказ на полёт.</param>
    /// <param name="plan">План полёта.</param>
    /// <param name="source">Источник заказа.</param>
    /// <returns>Новый интент.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="order"/> или <paramref name="plan"/> равны <see langword="null"/>.</exception>
    public static NavigationIntent FromOrder(MapTravelOrder order, TravelPlan plan, string? source = null)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(plan);
        string resolvedSource = string.IsNullOrWhiteSpace(source) ? order.Source : source!;
        string id = "nav:" + plan.AnchorKey + ":" + (plan.IsCreative ? "creative" : "normal")
            + ":" + plan.FromNodeId + ":" + order.GameTime.ToString("0.###", CultureInfo.InvariantCulture);
        return new NavigationIntent
        {
            Target = plan.Target,
            Plan = plan,
            FromNodeId = plan.FromNodeId,
            AutoPilot = order.AutoPilot,
            IssuedAtGameTime = order.GameTime,
            Source = string.IsNullOrWhiteSpace(resolvedSource) ? "map" : resolvedSource,
            IntentId = id,
        };
    }
}

/// <summary>
/// Снимок данных полёта для расчёта навигационного сеанса (только чтение; мир не мутируется).
/// </summary>
public sealed record NavigationReading
{
    /// <summary>Индекс текущей галактики.</summary>
    public int GalaxyIndex { get; init; } = -1;

    /// <summary>Индекс текущей системы.</summary>
    public int SystemIndex { get; init; } = -1;

    /// <summary>Имя текущей системы.</summary>
    public string SystemName { get; init; } = string.Empty;

    /// <summary>Текущий узел карты корабля (если известен).</summary>
    public string NodeId { get; init; } = string.Empty;

    /// <summary>Игровое время, с.</summary>
    public double SimTime { get; init; }

    /// <summary>Топливо в баке.</summary>
    public double Fuel { get; init; }

    /// <summary>Корабль в доке станции.</summary>
    public bool DockedStation { get; init; }

    /// <summary>Активен суперкруиз.</summary>
    public bool Supercruise { get; init; }

    /// <summary>Активна автонавигация симуляции (N).</summary>
    public bool AutoNavActive { get; init; }

    /// <summary>Корабль уничтожен.</summary>
    public bool Destroyed { get; init; }

    /// <summary>Идёт посадка/взлёт.</summary>
    public bool Landing { get; init; }

    /// <summary>Вектор направления «вперёд» корабля (в той же системе отсчёта, что и цель).</summary>
    public Vector3D Forward { get; init; } = Vector3D.Zero;

    /// <summary>Направление на локальную цель (ноль, если цель вне текущей системы/неизвестна).</summary>
    public Vector3D TargetDirection { get; init; } = Vector3D.Zero;

    /// <summary>Локальная дистанция до цели в а.е. (отрицательная — неизвестна).</summary>
    public double DistanceAu { get; init; } = -1.0;
}

/// <summary>
/// Телеметрия навигационного сеанса для HUD/оверлея: шаг, ETA, расстояние, угол, маркер,
/// доступность прыжка/суперкруиза/автопилота и подсказка «жми J/X/N».
/// </summary>
public sealed record NavigationTelemetry
{
    /// <summary>Сеанс активен и цель ещё не достигнута.</summary>
    public bool Active { get; init; }

    /// <summary>Состояние сеанса.</summary>
    public NavigationSessionState State { get; init; } = NavigationSessionState.Idle;

    /// <summary>Имя цели.</summary>
    public string TargetName { get; init; } = string.Empty;

    /// <summary>Вид цели.</summary>
    public NavigationTargetKind TargetKind { get; init; } = NavigationTargetKind.None;

    /// <summary>Индекс текущего шага (−1, если шагов нет).</summary>
    public int CurrentStepIndex { get; init; } = -1;

    /// <summary>Всего шагов в плане.</summary>
    public int StepCount { get; init; }

    /// <summary>Заголовок текущего шага.</summary>
    public string CurrentStepTitle { get; init; } = string.Empty;

    /// <summary>Подсказка действия («жми J/X/N», разворот и т. п.).</summary>
    public string Hint { get; init; } = string.Empty;

    /// <summary>Оставшаяся дистанция плана, св. лет.</summary>
    public double DistanceLy { get; init; }

    /// <summary>Оставшееся время плана, игровые секунды.</summary>
    public double EtaSeconds { get; init; }

    /// <summary>Оставшийся риск [0; 1).</summary>
    public double Risk { get; init; }

    /// <summary>Угол до цели в градусах (NaN, если направление неизвестно).</summary>
    public double AngleDegrees { get; init; } = double.NaN;

    /// <summary>Нужно ли развернуться к цели (угол больше порога).</summary>
    public bool NeedsTurn { get; init; }

    /// <summary>Можно ли прыгнуть (J/гипердвигатель).</summary>
    public bool CanJump { get; init; }

    /// <summary>Можно ли включить суперкруиз (X).</summary>
    public bool CanSupercruise { get; init; }

    /// <summary>Можно ли включить автопилот к цели (N).</summary>
    public bool CanAutoPilot { get; init; }

    /// <summary>Заказ просит автопилот.</summary>
    public bool AutoPilotRequested { get; init; }

    /// <summary>Автопилот симуляции сейчас активен.</summary>
    public bool AutoPilotActive { get; init; }

    /// <summary>Креативный заказ.</summary>
    public bool IsCreative { get; init; }

    /// <summary>Мгновенный креативный переход.</summary>
    public bool IsInstant { get; init; }

    /// <summary>Вид маркера цели.</summary>
    public NavigationMarkerKind MarkerKind { get; init; }

    /// <summary>Прогресс плана [0; 1].</summary>
    public double Progress01 { get; init; }

    /// <summary>Текст sandbox-контракта для креативного мгновенного перехода.</summary>
    public string SandboxContract { get; init; } = string.Empty;
}

/// <summary>
/// Навигационный сеанс полёта: принимает <see cref="NavigationIntent"/>, читает снимок полёта
/// (<see cref="NavigationReading"/>) и выдаёт <see cref="Telemetry"/> без мутации мира.
/// </summary>
public sealed partial class NavigationSession
{
    /// <summary>Порог угла (градусы), после которого нужен разворот к цели.</summary>
    public const double TurnThresholdDegrees = 12.0;

    private readonly List<TravelStep> _steps;
    private NavigationSessionState _state;
    private int _stepIndex;
    private NavigationReading? _lastReading;
    private NavigationTelemetry _telemetry;

    /// <summary>Создаёт сеанс по интенту.</summary>
    /// <param name="intent">Заказ навигации.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="intent"/> равен <see langword="null"/>.</exception>
    public NavigationSession(NavigationIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        Intent = intent;
        _steps = new List<TravelStep>(intent.Plan.Steps ?? Array.Empty<TravelStep>());
        _state = intent.Plan.IsFeasible
            ? _steps.Count > 0 ? NavigationSessionState.Active : NavigationSessionState.Completed
            : NavigationSessionState.Denied;
        _stepIndex = _state == NavigationSessionState.Active ? 0 : -1;
        _telemetry = BuildTelemetry(null);
    }

    /// <summary>Интент сеанса.</summary>
    public NavigationIntent Intent { get; }

    /// <summary>План сеанса.</summary>
    public TravelPlan Plan => Intent.Plan;

    /// <summary>Текущее состояние сеанса.</summary>
    public NavigationSessionState State => _state;

    /// <summary>Индекс текущего шага (−1, если шагов нет).</summary>
    public int CurrentStepIndex => _stepIndex;

    /// <summary>Текущий шаг плана или <see langword="null"/>.</summary>
    public TravelStep? CurrentStep
        => _stepIndex >= 0 && _stepIndex < _steps.Count ? _steps[_stepIndex] : null;

    /// <summary>Последняя рассчитанная телеметрия.</summary>
    public NavigationTelemetry Telemetry => _telemetry;

    /// <summary>Обновляет сеанс по снимку полёта (чистая функция от снимка; мир не мутируется).</summary>
    /// <param name="reading">Снимок полёта.</param>
    /// <param name="capability">Характеристики корабля (необязательно; для проверок топлива).</param>
    /// <returns>Новая телеметрия.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="reading"/> равен <see langword="null"/>.</exception>
    public NavigationTelemetry Update(NavigationReading reading, TravelCapability? capability = null)
    {
        ArgumentNullException.ThrowIfNull(reading);
        _lastReading = reading;
        _telemetry = BuildTelemetry(reading);
        return _telemetry;
    }

    /// <summary>Переводит сеанс на следующий шаг; при выходе за последний шаг завершает его.</summary>
    /// <returns><see langword="true"/>, если сеанс завершён.</returns>
    public bool AdvanceStep()
    {
        if (_state != NavigationSessionState.Active)
        {
            return _state == NavigationSessionState.Completed;
        }

        if (_stepIndex + 1 >= _steps.Count)
        {
            _stepIndex = _steps.Count > 0 ? _steps.Count - 1 : -1;
            _state = NavigationSessionState.Completed;
        }
        else
        {
            _stepIndex++;
        }

        _telemetry = BuildTelemetry(_lastReading);
        return _state == NavigationSessionState.Completed;
    }

    /// <summary>Отмечает цель достигнутой.</summary>
    public void Complete()
    {
        _state = NavigationSessionState.Completed;
        _stepIndex = _steps.Count > 0 ? _steps.Count - 1 : -1;
        _telemetry = BuildTelemetry(_lastReading);
    }

    /// <summary>Отменяет сеанс.</summary>
    public void Cancel()
    {
        _state = NavigationSessionState.Cancelled;
        _telemetry = BuildTelemetry(_lastReading);
    }

    /// <summary>Отклоняет сеанс (план невыполним).</summary>
    public void Deny()
    {
        _state = NavigationSessionState.Denied;
        _telemetry = BuildTelemetry(_lastReading);
    }

    private NavigationTelemetry BuildTelemetry(NavigationReading? reading)
    {
        NavigationTarget target = Intent.Target;
        bool active = _state == NavigationSessionState.Active;
        int stepCount = _steps.Count;
        TravelStep? step = CurrentStep;
        bool destroyed = reading?.Destroyed ?? false;
        bool local = IsLocalTarget(target, reading);
        double remainingDistance = 0.0;
        double remainingEta = 0.0;
        double remainingRisk = 0.0;
        double progressSum = 0.0;
        if (_state == NavigationSessionState.Completed)
        {
            progressSum = 1.0;
        }
        else if (active)
        {
            double totalEta = 0.0;
            double totalDist = 0.0;
            for (int i = 0; i < _steps.Count; i++)
            {
                totalEta += _steps[i].EtaSeconds;
                totalDist += _steps[i].DistanceLy;
                if (i >= _stepIndex)
                {
                    remainingEta += _steps[i].EtaSeconds;
                    remainingDistance += _steps[i].DistanceLy;
                    remainingRisk = 1.0 - ((1.0 - remainingRisk) * (1.0 - Math.Clamp(_steps[i].Risk, 0.0, 1.0)));
                }
            }

            if (_stepIndex >= 0 && stepCount > 0)
            {
                progressSum = Math.Clamp(_stepIndex / (double)stepCount, 0.0, 1.0);
            }

            if (Intent.AutoPilot && reading is { AutoNavActive: true } && totalEta >= 0.0)
            {
                // Прогресс по времени плана (детерминированно, без системных часов).
                double elapsed = Math.Max(0.0, reading.SimTime - Intent.IssuedAtGameTime);
                if (totalEta > 1e-9 && elapsed > 0.0)
                {
                    progressSum = Math.Max(progressSum, Math.Clamp(elapsed / totalEta, 0.0, 0.99));
                }
            }

            if (totalDist > 0.0 && reading is { AutoNavActive: true } && remainingDistance > 0.0)
            {
                double fraction = Math.Clamp(1.0 - progressSum, 0.0, 1.0);
                remainingDistance = totalDist * fraction;
                remainingEta = totalEta * fraction;
            }
        }

        double angle = double.NaN;
        bool needsTurn = false;
        if (reading is not null && reading.TargetDirection.Length > 1e-9 && reading.Forward.Length > 1e-9)
        {
            double dot = Vector3D.Dot(reading.TargetDirection.Normalized(), reading.Forward.Normalized());
            angle = Math.Acos(Math.Clamp(dot, -1.0, 1.0)) * (180.0 / Math.PI);
            needsTurn = angle > TurnThresholdDegrees;
        }

        bool isJumpStep = step?.Kind is TravelStepKind.Jump or TravelStepKind.CreativeJump;
        bool canJump = active && !destroyed && !Intent.Plan.IsInstant && (isJumpStep || (Intent.Plan.IsCreative && !local));
        bool canSupercruise = active && !destroyed && local && !(reading?.DockedStation ?? false);
        bool canAutoPilot = active && !destroyed && local && !(reading?.DockedStation ?? false);
        bool creative = Intent.Plan.IsCreative;
        bool instant = Intent.Plan.IsInstant;
        string hint = BuildHint(
            active,
            destroyed,
            local,
            needsTurn,
            reading,
            creative,
            instant,
            Intent.Plan.IsReposition,
            step);
        string contract = creative
            ? (Intent.Plan.SandboxCommand.Length > 0 ? CreativeTravel.SandboxCommandName + ": " + Intent.Plan.SandboxCommand : CreativeTravel.SandboxCommandName)
            : string.Empty;
        return new NavigationTelemetry
        {
            Active = active,
            State = _state,
            TargetName = target.Name,
            TargetKind = target.Kind,
            CurrentStepIndex = _stepIndex,
            StepCount = stepCount,
            CurrentStepTitle = step?.Title ?? string.Empty,
            Hint = hint,
            DistanceLy = Math.Max(0.0, remainingDistance),
            EtaSeconds = Math.Max(0.0, remainingEta),
            Risk = Math.Clamp(remainingRisk, 0.0, 1.0),
            AngleDegrees = angle,
            NeedsTurn = needsTurn,
            CanJump = canJump,
            CanSupercruise = canSupercruise,
            CanAutoPilot = canAutoPilot,
            AutoPilotRequested = Intent.AutoPilot,
            AutoPilotActive = reading?.AutoNavActive ?? false,
            IsCreative = creative,
            IsInstant = instant,
            MarkerKind = MarkerFor(target),
            Progress01 = Math.Clamp(progressSum, 0.0, 1.0),
            SandboxContract = contract,
        };
    }

    private static string BuildHint(
        bool active,
        bool destroyed,
        bool local,
        bool needsTurn,
        NavigationReading? reading,
        bool creative,
        bool instant,
        bool reposition,
        TravelStep? step)
    {
        if (destroyed)
        {
            return "КОРАБЛЬ УНИЧТОЖЕН";
        }

        if (!active)
        {
            return string.Empty;
        }

        if (creative && reposition)
        {
            return "КРЕАТИВ: ПЕРЕСТАНОВКА В СИСТЕМЕ · ТОЧКА ПРИБЫТИЯ";
        }

        if (creative && instant && local)
        {
            return "КРЕАТИВ: ЖМИ N — АВТОПИЛОТ · переход по sandbox-контракту";
        }

        if (creative && instant)
        {
            return "КРЕАТИВ: ЖМИ J — ПРЫЖОК · мгновенный переход по sandbox-контракту";
        }

        if (local)
        {
            if (reading?.AutoNavActive == true)
            {
                return "АВТОПИЛОТ ВЕДЁТ К ЦЕЛИ · ЖМИ N — ОТКЛЮЧИТЬ";
            }

            if (needsTurn)
            {
                return "РАЗВЕРНИСЬ К ЦЕЛИ · затем X/N";
            }

            bool stationTarget = step?.Kind == TravelStepKind.Dock;
            bool landTarget = step?.Kind == TravelStepKind.Land;
            if (reading?.Supercruise == true)
            {
                if (stationTarget)
                {
                    return "ЖМИ N — АВТОПИЛОТ · ЖМИ G — СТЫКОВКА";
                }

                if (landTarget)
                {
                    return "ЖМИ N — АВТОПИЛОТ · ЖМИ F — ПОСАДКА";
                }

                return "ЖМИ N — АВТОПИЛОТ (или F/G по прибытии)";
            }

            return "ЖМИ X — СУПЕРКРУИЗ · ЖМИ N — АВТОПИЛОТ";
        }

        if (needsTurn)
        {
            return "РАЗВЕРНИСЬ К ЦЕЛИ · ЖМИ J — ПРЫЖОК";
        }

        if (step?.Kind is TravelStepKind.Jump or TravelStepKind.CreativeJump)
        {
            return "ЖМИ J — ПРЫЖОК («Каскадёр»/гипердвигатель) · N — автонавигация";
        }

        return "ЖМИ J — ПРЫЖОК · ЖМИ X — СУПЕРКРУИЗ";
    }

    private static bool IsLocalTarget(NavigationTarget target, NavigationReading? reading)
    {
        if (reading is null)
        {
            return false;
        }

        if (target.Kind is NavigationTargetKind.Planet or NavigationTargetKind.Body or NavigationTargetKind.Station)
        {
            return target.GalaxyIndex == reading.GalaxyIndex && target.SystemIndex == reading.SystemIndex;
        }

        if (target.Kind == NavigationTargetKind.MapNode)
        {
            // Узел карты (в т. ч. сгенерированный сосед с индексами системы-хоста) локален только при
            // совпадении именно id узла с текущим узлом корабля.
            return !string.IsNullOrWhiteSpace(reading.NodeId)
                && !string.IsNullOrWhiteSpace(target.NodeId)
                && string.Equals(reading.NodeId, target.NodeId, StringComparison.Ordinal);
        }

        if (target.Kind == NavigationTargetKind.System)
        {
            if (!string.IsNullOrWhiteSpace(reading.NodeId) && !string.IsNullOrWhiteSpace(target.NodeId))
            {
                return string.Equals(reading.NodeId, target.NodeId, StringComparison.Ordinal);
            }

            return target.GalaxyIndex >= 0 && target.SystemIndex >= 0
                && target.GalaxyIndex == reading.GalaxyIndex && target.SystemIndex == reading.SystemIndex;
        }

        return false;
    }

    private static NavigationMarkerKind MarkerFor(NavigationTarget target) => target.Kind switch
    {
        NavigationTargetKind.Planet => NavigationMarkerKind.Body,
        NavigationTargetKind.Body => NavigationMarkerKind.Body,
        NavigationTargetKind.Station => NavigationMarkerKind.Station,
        NavigationTargetKind.System => NavigationMarkerKind.System,
        NavigationTargetKind.MapNode => NavigationMarkerKind.System,
        NavigationTargetKind.Attractor => NavigationMarkerKind.Attractor,
        NavigationTargetKind.NegativeIndex => NavigationMarkerKind.Attractor,
        NavigationTargetKind.Coordinates => NavigationMarkerKind.Coordinates,
        _ => NavigationMarkerKind.None,
    };
}
