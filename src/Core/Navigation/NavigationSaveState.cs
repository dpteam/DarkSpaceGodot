using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;
using Newtonsoft.Json;

namespace DarkSpace.Core.Navigation;

/// <summary>Отчёт нормализации сохранённого навигационного сеанса.</summary>
/// <param name="SchemaClamped">Версия схемы была прижата.</param>
/// <param name="StepIndexClamped">Индекс шага прижат к диапазону.</param>
/// <param name="DroppedSteps">Сколько некорректных шагов отброшено.</param>
/// <param name="FieldsSanitized">Были ли очищены строки/числа.</param>
/// <param name="StateNormalized">Состояние сеанса было исправлено.</param>
public readonly record struct NavigationSaveReport(
    bool SchemaClamped,
    bool StepIndexClamped,
    int DroppedSteps,
    bool FieldsSanitized,
    bool StateNormalized);

/// <summary>Сериализуемая цель навигации (DTO JSON schema 1).</summary>
public sealed class NavigationSaveTarget
{
    /// <summary>Вид цели.</summary>
    public NavigationTargetKind Kind { get; set; }

    /// <summary>Идентификатор цели.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Имя цели.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Узел карты.</summary>
    public string? NodeId { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; } = -1;

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; } = -1;

    /// <summary>Индекс тела.</summary>
    public int BodyIndex { get; set; } = -1;

    /// <summary>Знаковый индекс Аттрактора.</summary>
    public int AttractorIndex { get; set; }

    /// <summary>Координата X.</summary>
    public double X { get; set; }

    /// <summary>Координата Y.</summary>
    public double Y { get; set; }

    /// <summary>Координата Z.</summary>
    public double Z { get; set; }

    /// <summary>Заданы ли координаты.</summary>
    public bool HasCoordinates { get; set; }

    /// <summary>Ключ якоря.</summary>
    public string AnchorKey { get; set; } = string.Empty;

    /// <summary>Известна ли цель.</summary>
    public bool IsKnown { get; set; } = true;

    /// <summary>Заблокирована ли цель.</summary>
    public bool IsLocked { get; set; }

    /// <summary>Причина блокировки.</summary>
    public string LockReason { get; set; } = string.Empty;

    /// <summary>Преобразует цель в <see cref="NavigationTarget"/>.</summary>
    /// <returns>Цель навигации.</returns>
    public NavigationTarget ToTarget() => new()
    {
        Kind = Enum.IsDefined(typeof(NavigationTargetKind), Kind) ? Kind : NavigationTargetKind.None,
        Id = Id ?? string.Empty,
        Name = Name ?? string.Empty,
        NodeId = NodeId,
        GalaxyIndex = GalaxyIndex,
        SystemIndex = SystemIndex,
        BodyIndex = BodyIndex,
        AttractorIndex = AttractorIndex,
        CoordinatesLy = new Vector3D(X, Y, Z),
        HasCoordinates = HasCoordinates,
        AnchorKey = AnchorKey ?? string.Empty,
        IsKnown = IsKnown,
        IsLocked = IsLocked,
        LockReason = LockReason ?? string.Empty,
    };

    /// <summary>Создаёт DTO из цели.</summary>
    /// <param name="target">Цель навигации.</param>
    /// <returns>DTO цели.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static NavigationSaveTarget FromTarget(NavigationTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new NavigationSaveTarget
        {
            Kind = target.Kind,
            Id = target.Id,
            Name = target.Name,
            NodeId = target.NodeId,
            GalaxyIndex = target.GalaxyIndex,
            SystemIndex = target.SystemIndex,
            BodyIndex = target.BodyIndex,
            AttractorIndex = target.AttractorIndex,
            X = target.CoordinatesLy.X,
            Y = target.CoordinatesLy.Y,
            Z = target.CoordinatesLy.Z,
            HasCoordinates = target.HasCoordinates,
            AnchorKey = target.AnchorKey,
            IsKnown = target.IsKnown,
            IsLocked = target.IsLocked,
            LockReason = target.LockReason,
        };
    }
}

/// <summary>Сериализуемый план полёта (DTO JSON schema 1).</summary>
public sealed class NavigationSavePlan
{
    /// <summary>План выполним.</summary>
    public bool IsFeasible { get; set; }

    /// <summary>Начальный узел.</summary>
    public string FromNodeId { get; set; } = string.Empty;

    /// <summary>Причина отказа.</summary>
    public NavigationDenialReason DenialReason { get; set; }

    /// <summary>Сообщение.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Подсказка к отказу.</summary>
    public string DenialHint { get; set; } = string.Empty;

    /// <summary>Дистанция, св. лет.</summary>
    public double DistanceLy { get; set; }

    /// <summary>Топливо.</summary>
    public double FuelCost { get; set; }

    /// <summary>ETA, игровые секунды.</summary>
    public double EtaSeconds { get; set; }

    /// <summary>Риск.</summary>
    public double Risk { get; set; }

    /// <summary>Число прыжков.</summary>
    public int JumpCount { get; set; }

    /// <summary>Требуемая технология.</summary>
    public JumpTech RequiredTech { get; set; }

    /// <summary>Креативный план.</summary>
    public bool IsCreative { get; set; }

    /// <summary>Мгновенный переход.</summary>
    public bool IsInstant { get; set; }

    /// <summary>Креативная перестановка внутри текущей системы.</summary>
    public bool IsReposition { get; set; }

    /// <summary>Якорь цели.</summary>
    public string AnchorKey { get; set; } = string.Empty;

    /// <summary>Sandbox-контракт.</summary>
    public string SandboxCommand { get; set; } = string.Empty;

    /// <summary>Вид креативного прибытия.</summary>
    public CreativeTransitionKind TransitionKind { get; set; }

    /// <summary>Индекс галактики прибытия или −1.</summary>
    public int ArrivalGalaxyIndex { get; set; } = -1;

    /// <summary>Индекс системы прибытия или −1.</summary>
    public int ArrivalSystemIndex { get; set; } = -1;

    /// <summary>Имя системы прибытия.</summary>
    public string ArrivalSystemName { get; set; } = string.Empty;

    /// <summary>Точки маршрута.</summary>
    public List<string> WaypointIds { get; set; } = new();
}

/// <summary>Сериализуемый шаг плана (DTO JSON schema 1).</summary>
public sealed class NavigationSaveStep
{
    /// <summary>Индекс шага.</summary>
    public int Index { get; set; }

    /// <summary>Тип шага.</summary>
    public TravelStepKind Kind { get; set; }

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Подробность.</summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>Откуда.</summary>
    public string FromId { get; set; } = string.Empty;

    /// <summary>Куда.</summary>
    public string ToId { get; set; } = string.Empty;

    /// <summary>Дистанция.</summary>
    public double DistanceLy { get; set; }

    /// <summary>Топливо.</summary>
    public double FuelCost { get; set; }

    /// <summary>ETA.</summary>
    public double EtaSeconds { get; set; }

    /// <summary>Риск.</summary>
    public double Risk { get; set; }

    /// <summary>Подсказка.</summary>
    public string Hint { get; set; } = string.Empty;

    /// <summary>Креативный шаг.</summary>
    public bool IsCreative { get; set; }

    /// <summary>Число прыжков.</summary>
    public int Jumps { get; set; }
}

/// <summary>
/// Сохраняемое состояние навигационного сеанса: schema 1, camelCase JSON, инвариантная культура.
/// Битые/будущие данные отвергаются; нормализация прижимает значения и отчёт о правках.
/// </summary>
public sealed class NavigationSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число шагов при нормализации.</summary>
    public const int MaxSteps = 64;

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Состояние сеанса.</summary>
    public NavigationSessionState State { get; set; }

    /// <summary>Индекс текущего шага.</summary>
    public int CurrentStepIndex { get; set; } = -1;

    /// <summary>Детерминированный id интента.</summary>
    public string IntentId { get; set; } = string.Empty;

    /// <summary>Источник заказа.</summary>
    public string Source { get; set; } = "map";

    /// <summary>Время выдачи заказа.</summary>
    public double IssuedAtGameTime { get; set; }

    /// <summary>Автопилот запрошен.</summary>
    public bool AutoPilot { get; set; } = true;

    /// <summary>Цель.</summary>
    public NavigationSaveTarget Target { get; set; } = new();

    /// <summary>План.</summary>
    public NavigationSavePlan Plan { get; set; } = new();

    /// <summary>Шаги плана.</summary>
    public List<NavigationSaveStep> Steps { get; set; } = new();

    /// <summary>Сериализует нормализованную копию в детерминированный JSON.</summary>
    /// <returns>JSON camelCase.</returns>
    public string ToJson()
    {
        NavigationSaveState normalized = Clamped();
        return JsonConvert.SerializeObject(normalized, NavigationJson.Settings);
    }

    /// <summary>Десериализует состояние из JSON (без нормализации).</summary>
    /// <param name="json">JSON.</param>
    /// <returns>Состояние как записано.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, пуст или версия схемы новее.</exception>
    public static NavigationSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустые данные навигационного сеанса.");
        }

        NavigationSaveState? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<NavigationSaveState>(json, NavigationJson.Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Данные навигационного сеанса повреждены.", ex);
        }

        if (parsed is null)
        {
            throw new InvalidDataException("Данные навигационного сеанса не содержат объекта.");
        }

        if (parsed.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                "Версия схемы навигационного сеанса " + parsed.SchemaVersion.ToString(CultureInfo.InvariantCulture)
                + " новее поддерживаемой " + CurrentSchemaVersion.ToString(CultureInfo.InvariantCulture) + ".");
        }

        return parsed;
    }

    /// <summary>Пытается разобрать JSON без исключений.</summary>
    /// <param name="json">JSON.</param>
    /// <param name="state">Разобранное состояние или <see langword="null"/>.</param>
    /// <param name="error">Текст ошибки или пустая строка.</param>
    /// <returns><see langword="true"/> при успехе.</returns>
    public static bool TryFromJson(string? json, out NavigationSaveState? state, out string error)
    {
        state = null;
        error = string.Empty;
        try
        {
            state = FromJson(json ?? string.Empty);
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or FormatException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Возвращает нормализованную безопасную копию.</summary>
    /// <returns>Копия состояния.</returns>
    public NavigationSaveState Clamped() => Normalize(out _);

    /// <summary>Нормализует состояние: версия схемы, enum-ы, шаги, индексы, строки и числа.</summary>
    /// <param name="report">Отчёт о правках.</param>
    /// <returns>Безопасная копия.</returns>
    public NavigationSaveState Normalize(out NavigationSaveReport report)
    {
        bool schemaClamped = SchemaVersion != CurrentSchemaVersion;
        int schema = SchemaVersion < 1 ? 1 : SchemaVersion > CurrentSchemaVersion ? CurrentSchemaVersion : SchemaVersion;
        bool fields = false;

        NavigationSessionState state = Enum.IsDefined(typeof(NavigationSessionState), State)
            ? State
            : NavigationSessionState.Denied;
        bool stateNormalized = state != State;

        NavigationSaveTarget target = Target ?? new NavigationSaveTarget();
        bool targetOk = target.Kind != NavigationTargetKind.None
            && Enum.IsDefined(typeof(NavigationTargetKind), target.Kind)
            && !string.IsNullOrWhiteSpace(target.Id ?? target.Name);
        if (target.Kind != NavigationTargetKind.None && !Enum.IsDefined(typeof(NavigationTargetKind), target.Kind))
        {
            target.Kind = NavigationTargetKind.None;
            fields = true;
        }

        NavigationSavePlan plan = Plan ?? new NavigationSavePlan();
        if (!Enum.IsDefined(typeof(NavigationDenialReason), plan.DenialReason))
        {
            plan.DenialReason = NavigationDenialReason.InvalidTarget;
            fields = true;
        }

        if (!Enum.IsDefined(typeof(JumpTech), plan.RequiredTech))
        {
            plan.RequiredTech = JumpTech.Standard;
            fields = true;
        }

        plan.DistanceLy = SafeNonNegative(plan.DistanceLy, ref fields);
        plan.FuelCost = SafeNonNegative(plan.FuelCost, ref fields);
        plan.EtaSeconds = SafeNonNegative(plan.EtaSeconds, ref fields);
        plan.Risk = SafeRisk(plan.Risk, ref fields);
        plan.JumpCount = plan.JumpCount < 0 ? 0 : plan.JumpCount;
        plan.Message ??= string.Empty;
        plan.DenialHint ??= string.Empty;
        plan.AnchorKey ??= string.Empty;
        plan.SandboxCommand ??= string.Empty;
        plan.FromNodeId ??= string.Empty;
        plan.WaypointIds ??= new List<string>();
        if (!Enum.IsDefined(typeof(CreativeTransitionKind), plan.TransitionKind))
        {
            plan.TransitionKind = CreativeTransitionKind.None;
            fields = true;
        }

        if (plan.ArrivalGalaxyIndex < 0 || plan.ArrivalGalaxyIndex >= UniverseMapConfig.GalaxyCount)
        {
            if (plan.ArrivalGalaxyIndex != -1)
            {
                fields = true;
            }

            plan.ArrivalGalaxyIndex = -1;
        }

        if (plan.ArrivalSystemIndex < -1)
        {
            plan.ArrivalSystemIndex = -1;
            fields = true;
        }

        plan.ArrivalSystemName ??= string.Empty;
        if (plan.ArrivalGalaxyIndex < 0 || plan.ArrivalSystemIndex < 0)
        {
            if (plan.ArrivalSystemIndex != -1 || plan.ArrivalSystemName.Length > 0)
            {
                fields = true;
            }

            plan.ArrivalSystemIndex = -1;
            plan.ArrivalSystemName = string.Empty;
        }

        var steps = new List<NavigationSaveStep>();
        int droppedSteps = 0;
        if (Steps is not null)
        {
            for (int i = 0; i < Steps.Count; i++)
            {
                NavigationSaveStep? raw = Steps[i];
                if (raw is null || !Enum.IsDefined(typeof(TravelStepKind), raw.Kind))
                {
                    droppedSteps++;
                    continue;
                }

                if (steps.Count >= MaxSteps)
                {
                    droppedSteps++;
                    continue;
                }

                steps.Add(new NavigationSaveStep
                {
                    Index = Math.Max(0, raw.Index),
                    Kind = raw.Kind,
                    Title = raw.Title ?? string.Empty,
                    Detail = raw.Detail ?? string.Empty,
                    FromId = raw.FromId ?? string.Empty,
                    ToId = raw.ToId ?? string.Empty,
                    DistanceLy = SafeNonNegative(raw.DistanceLy, ref fields),
                    FuelCost = SafeNonNegative(raw.FuelCost, ref fields),
                    EtaSeconds = SafeNonNegative(raw.EtaSeconds, ref fields),
                    Risk = SafeRisk(raw.Risk, ref fields),
                    Hint = raw.Hint ?? string.Empty,
                    IsCreative = raw.IsCreative,
                    Jumps = Math.Max(0, raw.Jumps),
                });
            }
        }

        int stepIndex = CurrentStepIndex;
        bool indexClamped = false;
        if (steps.Count == 0)
        {
            if (stepIndex != -1)
            {
                stepIndex = -1;
                indexClamped = true;
            }
        }
        else if (stepIndex < 0 || stepIndex >= steps.Count)
        {
            stepIndex = state == NavigationSessionState.Completed ? steps.Count - 1 : Math.Clamp(stepIndex, 0, steps.Count - 1);
            indexClamped = true;
        }

        if (state == NavigationSessionState.Active && !plan.IsFeasible)
        {
            state = NavigationSessionState.Denied;
            stateNormalized = true;
        }

        if (state == NavigationSessionState.Denied && plan.IsFeasible)
        {
            state = plan.IsFeasible ? NavigationSessionState.Planned : NavigationSessionState.Denied;
            stateNormalized = true;
        }

        if (!targetOk && state is NavigationSessionState.Active or NavigationSessionState.Planned)
        {
            state = NavigationSessionState.Denied;
            stateNormalized = true;
        }

        double issued = double.IsNaN(IssuedAtGameTime) || double.IsInfinity(IssuedAtGameTime)
            ? 0.0 : Math.Max(0.0, IssuedAtGameTime);
        if (!issued.Equals(IssuedAtGameTime))
        {
            fields = true;
        }

        report = new NavigationSaveReport(schemaClamped, indexClamped, droppedSteps, fields, stateNormalized);
        return new NavigationSaveState
        {
            SchemaVersion = schema,
            State = state,
            CurrentStepIndex = stepIndex,
            IntentId = IntentId ?? string.Empty,
            Source = string.IsNullOrWhiteSpace(Source) ? "map" : Source.Trim(),
            IssuedAtGameTime = issued,
            AutoPilot = AutoPilot,
            Target = target,
            Plan = plan,
            Steps = steps,
        };
    }

    private static double SafeNonNegative(double value, ref bool changed)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
        {
            changed = true;
            return 0.0;
        }

        return value;
    }

    private static double SafeRisk(double value, ref bool changed)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            changed = true;
            return 0.0;
        }

        if (value < 0.0)
        {
            changed = true;
            return 0.0;
        }

        if (value > 1.0)
        {
            changed = true;
            return 1.0;
        }

        return value;
    }
}

/// <summary>Сериализация и восстановление навигационного сеанса (schema 1).</summary>
public sealed partial class NavigationSession
{
    /// <summary>Снимает сохраняемое состояние сеанса.</summary>
    /// <returns>DTO состояния.</returns>
    public NavigationSaveState ToSaveState()
    {
        NavigationTarget target = Intent.Target;
        TravelPlan plan = Intent.Plan;
        var steps = new List<NavigationSaveStep>(_steps.Count);
        for (int i = 0; i < _steps.Count; i++)
        {
            TravelStep step = _steps[i];
            steps.Add(new NavigationSaveStep
            {
                Index = step.Index,
                Kind = step.Kind,
                Title = step.Title,
                Detail = step.Detail,
                FromId = step.FromId,
                ToId = step.ToId,
                DistanceLy = step.DistanceLy,
                FuelCost = step.FuelCost,
                EtaSeconds = step.EtaSeconds,
                Risk = step.Risk,
                Hint = step.Hint,
                IsCreative = step.IsCreative,
                Jumps = step.Jumps,
            });
        }

        return new NavigationSaveState
        {
            State = _state,
            CurrentStepIndex = _stepIndex,
            IntentId = Intent.IntentId,
            Source = Intent.Source,
            IssuedAtGameTime = Intent.IssuedAtGameTime,
            AutoPilot = Intent.AutoPilot,
            Target = NavigationSaveTarget.FromTarget(target),
            Plan = new NavigationSavePlan
            {
                IsFeasible = plan.IsFeasible,
                FromNodeId = plan.FromNodeId,
                DenialReason = plan.DenialReason,
                Message = plan.Message,
                DenialHint = plan.DenialHint,
                DistanceLy = plan.DistanceLy,
                FuelCost = plan.FuelCost,
                EtaSeconds = plan.EtaSeconds,
                Risk = plan.Risk,
                JumpCount = plan.JumpCount,
                RequiredTech = plan.RequiredTech,
                IsCreative = plan.IsCreative,
                IsInstant = plan.IsInstant,
                IsReposition = plan.IsReposition,
                AnchorKey = plan.AnchorKey,
                SandboxCommand = plan.SandboxCommand,
                TransitionKind = plan.TransitionKind,
                ArrivalGalaxyIndex = plan.ArrivalGalaxyIndex,
                ArrivalSystemIndex = plan.ArrivalSystemIndex,
                ArrivalSystemName = plan.ArrivalSystemName,
                WaypointIds = new List<string>(plan.WaypointIds ?? Array.Empty<string>()),
            },
            Steps = steps,
        };
    }

    /// <summary>Восстанавливает сеанс из сохраняемого состояния (нормализует его).</summary>
    /// <param name="save">Состояние сеанса.</param>
    /// <returns>Восстановленный сеанс.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    public static NavigationSession Restore(NavigationSaveState save)
    {
        ArgumentNullException.ThrowIfNull(save);
        NavigationSaveState normalized = save.Clamped();
        NavigationTarget target = normalized.Target.ToTarget();
        NavigationSavePlan p = normalized.Plan;
        var steps = new List<TravelStep>(normalized.Steps.Count);
        for (int i = 0; i < normalized.Steps.Count; i++)
        {
            NavigationSaveStep s = normalized.Steps[i];
            steps.Add(new TravelStep(
                s.Index,
                s.Kind,
                s.Title,
                s.Detail,
                s.FromId,
                s.ToId,
                s.DistanceLy,
                s.FuelCost,
                s.EtaSeconds,
                s.Risk,
                s.Hint,
                s.IsCreative,
                s.Jumps));
        }

        var plan = new TravelPlan
        {
            Target = target,
            FromNodeId = p.FromNodeId,
            IsFeasible = p.IsFeasible,
            DenialReason = p.DenialReason,
            Message = p.Message,
            DenialHint = p.DenialHint,
            Steps = steps,
            WaypointIds = (p.WaypointIds ?? new List<string>()).ToArray(),
            DistanceLy = p.DistanceLy,
            FuelCost = p.FuelCost,
            EtaSeconds = p.EtaSeconds,
            Risk = p.Risk,
            JumpCount = p.JumpCount,
            RequiredTech = p.RequiredTech,
            IsCreative = p.IsCreative,
            IsInstant = p.IsInstant,
            IsReposition = p.IsReposition,
            AnchorKey = p.AnchorKey,
            SandboxCommand = p.SandboxCommand,
            TransitionKind = p.TransitionKind,
            ArrivalGalaxyIndex = p.ArrivalGalaxyIndex,
            ArrivalSystemIndex = p.ArrivalSystemIndex,
            ArrivalSystemName = p.ArrivalSystemName,
        };
        var intent = new NavigationIntent
        {
            Target = target,
            Plan = plan,
            FromNodeId = p.FromNodeId,
            AutoPilot = normalized.AutoPilot,
            IssuedAtGameTime = normalized.IssuedAtGameTime,
            Source = normalized.Source,
            IntentId = normalized.IntentId,
        };
        var session = new NavigationSession(intent);
        session._state = normalized.State;
        session._stepIndex = normalized.CurrentStepIndex;
        session._telemetry = session.BuildTelemetry(null);
        return session;
    }

    /// <summary>Пытается восстановить сеанс из JSON.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="session">Восстановленный сеанс или <see langword="null"/>.</param>
    /// <param name="error">Ошибка или пустая строка.</param>
    /// <returns><see langword="true"/> при успехе.</returns>
    public static bool TryRestore(string? json, out NavigationSession? session, out string error)
    {
        session = null;
        if (!NavigationSaveState.TryFromJson(json, out NavigationSaveState? state, out error) || state is null)
        {
            return false;
        }

        session = Restore(state);
        return true;
    }
}
