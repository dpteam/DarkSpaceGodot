using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Pets;

/// <summary>
/// Чистая детерминированная модель поведения питомца Phase 0.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Step"/> обрабатывает таймеры, команду, движение/обход препятствий, выбор цели,
/// базовую атаку и особую способность, затем обновляет потребности (голод, усталость, настроение,
/// привязанность). Никаких системных часов, платформенных генераторов и типов движка: одинаковые
/// состояние и контекст всегда дают одинаковый результат.
/// </para>
/// <para>
/// Эффекты способностей не применяются к миру напрямую: они возвращаются данными в
/// <see cref="PetStepResult.Effects"/> для будущей интеграции в бой. Позиции — в метрах (условные
/// единицы Phase 0), препятствия — вертикальные цилиндры для упрощённого обхода.
/// </para>
/// </remarks>
public static class PetAiModel
{
    private const double DistanceEpsilon = 1e-9;
    private const double TimerEpsilon = 1e-9;

    /// <summary>Создаёт начальное состояние питомца вида на заданном уровне.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="level">Уровень (клампится в 1…<see cref="PetProgression.MaxLevel"/>).</param>
    /// <param name="instanceSeed">Сид экземпляра (0 — служебный питомец).</param>
    /// <param name="name">Имя питомца; пусто — берётся русское название вида.</param>
    /// <param name="position">Начальная позиция; неконечные значения заменяются нулём.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static PetState CreateState(
        PetDefinition definition,
        int level = 1,
        ulong instanceSeed = 0,
        string? name = null,
        Vector3D position = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        int safeLevel = Math.Clamp(level, 1, PetProgression.MaxLevel);
        string petId = instanceSeed == 0
            ? "pet"
            : "pet-" + instanceSeed.ToString("x16", CultureInfo.InvariantCulture);
        string displayName = string.IsNullOrWhiteSpace(name) ? definition.Title : name.Trim();
        if (displayName.Length > 48)
        {
            displayName = displayName[..48];
        }

        var state = new PetState
        {
            PetId = petId,
            Name = displayName,
            DefinitionKey = definition.Key,
            InstanceSeed = instanceSeed,
            Level = safeLevel,
            Position = PetState.IsFinite(position) ? position : Vector3D.Zero,
            Velocity = Vector3D.Zero,
            Health = PetProgression.MaxHealth(definition, safeLevel),
            Mode = PetAiMode.Follow,
            TargetId = 0,
            BasicCooldownRemaining = 0.0,
            SpecialCooldownRemaining = 0.0,
            Hunger = PetRules.DefaultHunger,
            Fatigue = PetRules.DefaultFatigue,
            Mood = PetRules.DefaultMood,
            Affection = PetRules.DefaultAffection,
            DecoySecondsRemaining = 0.0,
            FleeCooldownRemaining = 0.0,
        };
        state.Clamp(definition);
        return state;
    }

    /// <summary>
    /// Применяет входящий урон к питомцу с учётом брони вида. При здоровье ≤ 0 питомец
    /// переходит в <see cref="PetAiMode.Downed"/>, сбрасывает цель, скорость и приманку.
    /// </summary>
    /// <param name="state">Состояние питомца.</param>
    /// <param name="amount">Входящий урон до брони (неконечный или ≤ 0 игнорируется).</param>
    /// <returns>Фактический урон после снижения бронёй (0, если питомец уже без сознания).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если ключ вида неизвестен каталогу.</exception>
    public static double ApplyDamage(PetState state, double amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        PetDefinition definition = ResolveDefinition(state);
        state.Clamp(definition);
        if (state.Mode == PetAiMode.Downed || state.Health <= 0.0)
        {
            return 0.0;
        }

        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return 0.0;
        }

        double mitigated = amount * (1.0 - definition.Stats.Armor);
        state.Health = Math.Max(0.0, state.Health - mitigated);
        if (state.Health <= 0.0)
        {
            state.Health = 0.0;
            state.Mode = PetAiMode.Downed;
            state.TargetId = 0;
            state.Velocity = Vector3D.Zero;
            state.DecoySecondsRemaining = 0.0;
        }

        return mitigated;
    }

    /// <summary>Лечит питомца (в том числе выводит из состояния без сознания, если здоровье стало положительным).</summary>
    /// <param name="state">Состояние питомца.</param>
    /// <param name="amount">Объём лечения (неконечный или ≤ 0 игнорируется).</param>
    /// <returns>Фактически восстановленное здоровье.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если ключ вида неизвестен каталогу.</exception>
    public static double Heal(PetState state, double amount)
    {
        ArgumentNullException.ThrowIfNull(state);
        PetDefinition definition = ResolveDefinition(state);
        state.Clamp(definition);
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return 0.0;
        }

        double maxHealth = PetProgression.MaxHealth(definition, state.Level);
        double before = state.Health;
        state.Health = Math.Min(maxHealth, state.Health + amount);
        double healed = state.Health - before;
        if (state.Health > 0.0 && state.Mode == PetAiMode.Downed)
        {
            state.Mode = PetAiMode.Follow;
            state.Velocity = Vector3D.Zero;
        }

        return healed;
    }

    /// <summary>
    /// Выполняет один детерминированный шаг питомца.
    /// </summary>
    /// <param name="state">Состояние питомца (изменяется на месте).</param>
    /// <param name="context">Окружение: хозяин, команда, угрозы, препятствия, среда.</param>
    /// <param name="dt">Шаг времени в секундах; клампится в 0…<see cref="PetRules.MaxStepDt"/> (неконечный — 0).</param>
    /// <returns>Результат шага: команда, события, эффекты, цель, режим и состояние приманки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если ключ вида в состоянии неизвестен каталогу.</exception>
    public static PetStepResult Step(PetState state, PetContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        PetDefinition definition = ResolveDefinition(state);
        state.Clamp(definition);
        double safeDt = double.IsFinite(dt) ? Math.Clamp(dt, 0.0, PetRules.MaxStepDt) : 0.0;
        long tick = state.Tick;
        var events = new List<PetEvent>();
        var effects = new List<PetEffect>();
        PetCommandResult? commandResult = null;
        string label = Label(state, definition);

        if (state.Mode == PetAiMode.Downed)
        {
            state.Velocity = Vector3D.Zero;
            if (context.Command is { } downedCommand)
            {
                commandResult = PetCommandResult.Rejected(
                    PetRejectReason.Downed,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{label}: команда «{CommandTitle(downedCommand)}» недоступна — питомец без сознания."));
                events.Add(new PetEvent(tick, PetEventType.CommandRejected, commandResult.Message));
            }

            return Finish(state, definition, tick, commandResult, effects, events);
        }

        AdvanceTimers(state, safeDt, tick, events);

        if (context.Command is { } command)
        {
            commandResult = ApplyCommand(state, context, definition, command, tick, events, effects);
            events.Add(new PetEvent(
                tick,
                commandResult.Accepted ? PetEventType.CommandAccepted : PetEventType.CommandRejected,
                commandResult.Message));
        }

        bool moved = false;
        switch (state.Mode)
        {
            case PetAiMode.Follow:
                moved = UpdateFollow(state, definition, context, safeDt, tick, events);
                break;
            case PetAiMode.Stay:
                state.Velocity = Vector3D.Zero;
                break;
            case PetAiMode.Return:
                moved = UpdateReturnOrFlee(state, definition, context, safeDt, tick, events, fleeing: false);
                break;
            case PetAiMode.Flee:
                moved = UpdateReturnOrFlee(state, definition, context, safeDt, tick, events, fleeing: true);
                break;
            case PetAiMode.Attack:
            case PetAiMode.Defend:
                moved = UpdateCombat(state, definition, context, safeDt, tick, events, effects);
                break;
        }

        UpdateNeeds(state, definition, context, safeDt, moved);
        return Finish(state, definition, tick, commandResult, effects, events);
    }

    private static PetStepResult Finish(
        PetState state,
        PetDefinition definition,
        long tick,
        PetCommandResult? commandResult,
        List<PetEffect> effects,
        List<PetEvent> events)
    {
        state.Clamp(definition);
        state.Tick = tick + 1;
        return new PetStepResult
        {
            Tick = tick,
            CommandResult = commandResult,
            Effects = effects.Count == 0 ? Array.Empty<PetEffect>() : effects.ToArray(),
            Events = events.Count == 0 ? Array.Empty<PetEvent>() : events.ToArray(),
            DecoyActive = state.DecoySecondsRemaining > 0.0,
            DecoyPosition = state.Position,
            DecoyRemaining = state.DecoySecondsRemaining,
            TargetId = state.TargetId,
            Mode = state.Mode,
        };
    }

    private static void AdvanceTimers(PetState state, double dt, long tick, List<PetEvent> events)
    {
        state.BasicCooldownRemaining = TickDown(state.BasicCooldownRemaining, dt);
        state.SpecialCooldownRemaining = TickDown(state.SpecialCooldownRemaining, dt);
        state.FleeCooldownRemaining = TickDown(state.FleeCooldownRemaining, dt);
        if (state.DecoySecondsRemaining > 0.0)
        {
            state.DecoySecondsRemaining = TickDown(state.DecoySecondsRemaining, dt);
            if (state.DecoySecondsRemaining <= 0.0)
            {
                events.Add(new PetEvent(tick, PetEventType.DecoyEnded, $"{state.Name}: приманка рассеялась."));
            }
        }
    }

    private static double TickDown(double value, double dt)
    {
        if (value <= 0.0)
        {
            return 0.0;
        }

        double next = value - dt;
        return next <= TimerEpsilon ? 0.0 : next;
    }

    private static PetCommandResult ApplyCommand(
        PetState state,
        PetContext context,
        PetDefinition definition,
        PetCommand command,
        long tick,
        List<PetEvent> events,
        List<PetEffect> effects)
    {
        string label = Label(state, definition);
        switch (command)
        {
            case PetCommand.Follow:
                SetMode(state, PetAiMode.Follow, label, tick, events);
                state.TargetId = 0;
                return PetCommandResult.Ok($"{label}: следует за хозяином.");

            case PetCommand.Stay:
                SetMode(state, PetAiMode.Stay, label, tick, events);
                state.TargetId = 0;
                state.Velocity = Vector3D.Zero;
                return PetCommandResult.Ok($"{label}: остаётся на месте.");

            case PetCommand.Return:
                SetMode(state, PetAiMode.Return, label, tick, events);
                state.TargetId = 0;
                return PetCommandResult.Ok($"{label}: возвращается к хозяину.");

            case PetCommand.Attack:
                if (state.Affection < PetRules.LowAffectionThreshold)
                {
                    return PetCommandResult.Rejected(
                        PetRejectReason.LowAffection,
                        $"{label}: слишком низкая привязанность для атаки.");
                }

                PetThreat? attackTarget = ResolveAttackTarget(state, definition, context, out PetRejectReason attackReason);
                if (attackTarget is null)
                {
                    return RejectTarget(label, "атаковать", attackReason);
                }

                state.TargetId = attackTarget.Id;
                SetMode(state, PetAiMode.Attack, label, tick, events);
                return PetCommandResult.Ok(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{label}: атакует цель {attackTarget.Id}."));

            case PetCommand.Defend:
                state.TargetId = 0;
                SetMode(state, PetAiMode.Defend, label, tick, events);
                return PetCommandResult.Ok($"{label}: защищает хозяина.");

            case PetCommand.Special:
                if (definition.SpecialAbility is null)
                {
                    return PetCommandResult.Rejected(
                        PetRejectReason.NoSpecial,
                        $"{label}: у этого питомца нет особой способности.");
                }

                if (state.Affection < PetRules.LowAffectionThreshold)
                {
                    return PetCommandResult.Rejected(
                        PetRejectReason.LowAffection,
                        $"{label}: слишком низкая привязанность для способности.");
                }

                if (state.SpecialCooldownRemaining > 0.0)
                {
                    return PetCommandResult.Rejected(
                        PetRejectReason.Cooldown,
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"{label}: способность перезаряжается ({PetDefinition.FormatNumber(state.SpecialCooldownRemaining)} с)."));
                }

                if (state.Fatigue >= PetRules.ExhaustedThreshold)
                {
                    return PetCommandResult.Rejected(
                        PetRejectReason.Exhausted,
                        $"{label}: слишком устал для особой способности.");
                }

                if (!TryActivateSpecial(state, context, definition, tick, events, effects, out PetRejectReason specialReason))
                {
                    return RejectTarget(label, "применить способность", specialReason);
                }

                return PetCommandResult.Ok(
                    $"{label}: применяет «{definition.SpecialAbility.Title}».");

            case PetCommand.Play:
                if (state.Fatigue >= PetRules.PlayFatigueThreshold
                    || (definition.HasTrait(PetTrait.Lazy) && state.Fatigue >= PetRules.LazyPlayFatigueThreshold))
                {
                    return PetCommandResult.Rejected(
                        PetRejectReason.TooTired,
                        $"{label}: слишком устал играть.");
                }

                double playMoodMultiplier = definition.HasTrait(PetTrait.Playful)
                    ? PetRules.PlayfulMoodMultiplier
                    : definition.HasTrait(PetTrait.Grumpy) ? PetRules.GrumpyMoodMultiplier : 1.0;
                double playAffectionMultiplier = definition.HasTrait(PetTrait.Grumpy)
                    ? PetRules.GrumpyAffectionMultiplier
                    : 1.0;
                double playMoodGain = PetRules.PlayMoodBonus * playMoodMultiplier;
                double playAffectionGain = PetRules.PlayAffectionBonus * playAffectionMultiplier;
                state.Mood = ClampNeed(state.Mood + playMoodGain);
                state.Affection = ClampNeed(state.Affection + playAffectionGain);
                state.Fatigue = ClampNeed(state.Fatigue + PetRules.PlayFatigueCost);
                events.Add(new PetEvent(
                    tick,
                    PetEventType.Played,
                    $"{label} играет.",
                    Amount: playMoodGain));
                return PetCommandResult.Ok($"{label}: играет с хозяином.");

            case PetCommand.Feed:
                if (!context.FoodAvailable)
                {
                    return PetCommandResult.Rejected(PetRejectReason.NoFood, $"{label}: нет еды для кормления.");
                }

                double feedMoodMultiplier = definition.HasTrait(PetTrait.Gluttonous)
                    ? PetRules.GluttonousFeedMoodMultiplier
                    : definition.HasTrait(PetTrait.Grumpy) ? PetRules.GrumpyMoodMultiplier : 1.0;
                double feedAffectionMultiplier = definition.HasTrait(PetTrait.Grumpy)
                    ? PetRules.GrumpyAffectionMultiplier
                    : 1.0;
                double feedMoodGain = PetRules.FeedMoodBonus * feedMoodMultiplier;
                double feedAffectionGain = PetRules.FeedAffectionBonus * feedAffectionMultiplier;
                state.Hunger = ClampNeed(state.Hunger - PetRules.FeedHungerRelief);
                state.Mood = ClampNeed(state.Mood + feedMoodGain);
                state.Affection = ClampNeed(state.Affection + feedAffectionGain);
                events.Add(new PetEvent(
                    tick,
                    PetEventType.Fed,
                    $"{label} ест.",
                    Amount: PetRules.FeedHungerRelief));
                return PetCommandResult.Ok($"{label}: покормлен.");

            default:
                return PetCommandResult.Rejected(
                    PetRejectReason.InvalidCommand,
                    $"{label}: неизвестная команда.");
        }
    }

    private static PetCommandResult RejectTarget(string label, string action, PetRejectReason reason)
    {
        string message = reason switch
        {
            PetRejectReason.NoTarget => $"{label}: не может {action} — нет цели.",
            PetRejectReason.OutOfRange => $"{label}: не может {action} — цель вне дальности.",
            _ => $"{label}: не может {action} — цель не найдена.",
        };
        return PetCommandResult.Rejected(reason, message);
    }

    private static void SetMode(PetState state, PetAiMode mode, string label, long tick, List<PetEvent> events)
    {
        if (state.Mode == mode)
        {
            return;
        }

        state.Mode = mode;
        events.Add(new PetEvent(tick, PetEventType.ModeChanged, $"{label}: режим — {ModeTitle(mode)}."));
    }

    private static string ModeTitle(PetAiMode mode) => mode switch
    {
        PetAiMode.Follow => "следование",
        PetAiMode.Stay => "ожидание",
        PetAiMode.Attack => "атака",
        PetAiMode.Defend => "защита",
        PetAiMode.Return => "возврат",
        PetAiMode.Flee => "бегство",
        _ => "без сознания",
    };

    private static string CommandTitle(PetCommand command) => command switch
    {
        PetCommand.Follow => "следовать",
        PetCommand.Stay => "стоять",
        PetCommand.Attack => "атаковать",
        PetCommand.Defend => "защищать",
        PetCommand.Return => "вернуться",
        PetCommand.Play => "играть",
        PetCommand.Feed => "кормить",
        PetCommand.Special => "способность",
        _ => "неизвестная",
    };

    private static bool UpdateFollow(
        PetState state,
        PetDefinition definition,
        PetContext context,
        double dt,
        long tick,
        List<PetEvent> events)
    {
        double followDistance = PetRules.FollowDistance(definition);
        double distance = (context.OwnerPosition - state.Position).Length;
        if (distance > PetRules.TeleportDistance)
        {
            TeleportToOwner(state, context.OwnerPosition, followDistance, tick, events);
            return false;
        }

        if (distance <= followDistance)
        {
            state.Velocity = Vector3D.Zero;
            return false;
        }

        double speed = SpeedFor(state, definition, fleeing: false);
        if (distance > PetRules.CatchUpDistance)
        {
            speed *= PetRules.CatchUpSpeedMultiplier;
        }

        return MoveToward(state, context.OwnerPosition, followDistance, speed, dt, context.Obstacles);
    }

    private static bool UpdateReturnOrFlee(
        PetState state,
        PetDefinition definition,
        PetContext context,
        double dt,
        long tick,
        List<PetEvent> events,
        bool fleeing)
    {
        double followDistance = PetRules.FollowDistance(definition);
        double distance = (context.OwnerPosition - state.Position).Length;
        if (distance > PetRules.TeleportDistance)
        {
            TeleportToOwner(state, context.OwnerPosition, followDistance, tick, events);
            CompleteReturn(state, fleeing, tick, events);
            return false;
        }

        if (distance <= followDistance)
        {
            state.Velocity = Vector3D.Zero;
            CompleteReturn(state, fleeing, tick, events);
            return false;
        }

        double speed = SpeedFor(state, definition, fleeing);
        bool moved = MoveToward(state, context.OwnerPosition, followDistance, speed, dt, context.Obstacles);
        if ((context.OwnerPosition - state.Position).Length <= followDistance)
        {
            CompleteReturn(state, fleeing, tick, events);
        }

        return moved;
    }

    private static void CompleteReturn(PetState state, bool fleeing, long tick, List<PetEvent> events)
    {
        state.Mode = PetAiMode.Follow;
        state.TargetId = 0;
        events.Add(new PetEvent(
            tick,
            fleeing ? PetEventType.FleeEnded : PetEventType.Returned,
            fleeing ? $"{state.Name}: отдышался рядом с хозяином." : $"{state.Name}: вернулся к хозяину."));
    }

    private static void TeleportToOwner(PetState state, Vector3D ownerPosition, double followDistance, long tick, List<PetEvent> events)
    {
        Vector3D away = state.Position - ownerPosition;
        if (away.Length <= 1e-6)
        {
            away = new Vector3D(1.0, 0.0, 0.0);
        }

        state.Position = ownerPosition + (away.Normalized() * followDistance);
        state.Velocity = Vector3D.Zero;
        state.TargetId = 0;
        events.Add(new PetEvent(tick, PetEventType.Teleported, $"{state.Name}: рывком догоняет хозяина."));
    }

    private static bool UpdateCombat(
        PetState state,
        PetDefinition definition,
        PetContext context,
        double dt,
        long tick,
        List<PetEvent> events,
        List<PetEffect> effects)
    {
        string label = Label(state, definition);
        double fleeThreshold = PetRules.FleeThreshold(definition);
        if (state.FleeCooldownRemaining <= 0.0 && state.HealthFraction(definition) <= fleeThreshold)
        {
            state.FleeCooldownRemaining = PetRules.FleeCooldownSeconds;
            state.TargetId = 0;
            SetMode(state, PetAiMode.Flee, label, tick, events);
            events.Add(new PetEvent(tick, PetEventType.FleeTriggered, $"{label} убегает к хозяину!"));
            return UpdateReturnOrFlee(state, definition, context, dt, tick, events, fleeing: true);
        }

        PetThreat? target;
        if (state.Mode == PetAiMode.Attack)
        {
            target = FindAliveHostile(context.Hostiles, state.TargetId);
            if (target is null)
            {
                state.TargetId = 0;
                SetMode(state, PetAiMode.Follow, label, tick, events);
                return UpdateFollow(state, definition, context, dt, tick, events);
            }
        }
        else
        {
            double defendRadius = PetRules.DefendRadius(definition);
            target = FindNearestHostileToPoint(context.Hostiles, context.OwnerPosition, defendRadius, out _);
            if (target is null)
            {
                state.TargetId = 0;
                return UpdateFollow(state, definition, context, dt, tick, events);
            }

            state.TargetId = target.Id;
        }

        bool moved = false;
        double distanceToTarget = (target.Position - state.Position).Length;
        if (distanceToTarget > definition.Stats.AttackRange)
        {
            double stopDistance = definition.Stats.AttackRange * 0.85;
            double speed = SpeedFor(state, definition, fleeing: false);
            moved = MoveToward(state, target.Position, stopDistance, speed, dt, context.Obstacles);
            distanceToTarget = (target.Position - state.Position).Length;
        }
        else
        {
            state.Velocity = Vector3D.Zero;
        }

        if (distanceToTarget <= definition.Stats.AttackRange)
        {
            TryBasicAttack(state, definition, target.Id, tick, effects, events);
        }

        TryAutoSpecial(state, context, definition, tick, events, effects);
        return moved;
    }

    private static PetThreat? ResolveAttackTarget(
        PetState state,
        PetDefinition definition,
        PetContext context,
        out PetRejectReason reason)
    {
        reason = PetRejectReason.None;
        if (context.CommandTargetId > 0)
        {
            PetThreat? explicitTarget = FindAliveHostile(context.Hostiles, context.CommandTargetId);
            if (explicitTarget is null)
            {
                reason = PetRejectReason.InvalidTarget;
                return null;
            }

            return explicitTarget;
        }

        PetThreat? nearest = FindNearestHostileToPoint(
            context.Hostiles,
            state.Position,
            PetRules.AggroRange(definition),
            out _);
        if (nearest is null)
        {
            reason = PetRejectReason.NoTarget;
        }

        return nearest;
    }

    private static PetThreat? FindAliveHostile(IReadOnlyList<PetThreat>? hostiles, int targetId)
    {
        if (hostiles is null || targetId <= 0)
        {
            return null;
        }

        foreach (PetThreat threat in hostiles)
        {
            if (threat is not null
                && threat.Id == targetId
                && threat.IsAlive
                && PetState.IsFinite(threat.Position))
            {
                return threat;
            }
        }

        return null;
    }

    private static PetThreat? FindNearestHostileToPoint(
        IReadOnlyList<PetThreat>? hostiles,
        Vector3D point,
        double maxDistance,
        out double bestDistance)
    {
        PetThreat? nearest = null;
        bestDistance = double.MaxValue;
        if (hostiles is null || maxDistance < 0)
        {
            return null;
        }

        foreach (PetThreat threat in hostiles)
        {
            if (threat is null || !threat.IsAlive || !PetState.IsFinite(threat.Position))
            {
                continue;
            }

            double distance = (threat.Position - point).Length;
            if (distance > maxDistance)
            {
                continue;
            }

            if (nearest is null
                || distance < bestDistance - DistanceEpsilon
                || (Math.Abs(distance - bestDistance) <= DistanceEpsilon && threat.Id < nearest.Id))
            {
                nearest = threat;
                bestDistance = distance;
            }
        }

        return nearest;
    }

    private static int CountAliveHostiles(IReadOnlyList<PetThreat>? hostiles)
    {
        if (hostiles is null)
        {
            return 0;
        }

        int count = 0;
        foreach (PetThreat threat in hostiles)
        {
            if (threat is not null && threat.IsAlive && PetState.IsFinite(threat.Position))
            {
                count++;
            }
        }

        return count;
    }

    private static List<PetThreat> CollectHostilesInRadius(
        IReadOnlyList<PetThreat>? hostiles,
        Vector3D center,
        double radius)
    {
        var result = new List<PetThreat>();
        if (hostiles is null || radius <= 0)
        {
            return result;
        }

        foreach (PetThreat threat in hostiles)
        {
            if (threat is null || !threat.IsAlive || !PetState.IsFinite(threat.Position))
            {
                continue;
            }

            if ((threat.Position - center).Length <= radius)
            {
                result.Add(threat);
            }
        }

        result.Sort((left, right) => left.Id.CompareTo(right.Id));
        return result;
    }

    private static bool TryBasicAttack(
        PetState state,
        PetDefinition definition,
        int targetId,
        long tick,
        List<PetEffect> effects,
        List<PetEvent> events)
    {
        if (state.BasicCooldownRemaining > 0.0)
        {
            return false;
        }

        double damage = definition.Stats.Damage * CombatDamageMultiplier(state, definition);
        effects.Add(new PetEffect(
            PetEffectKind.Damage,
            PetEffectTarget.Hostile,
            targetId,
            damage,
            0.0,
            definition.BasicAbility.Id,
            state.PetId));
        double cooldown = definition.Stats.AttackCooldownSeconds;
        if (definition.HasTrait(PetTrait.Aggressive))
        {
            cooldown *= PetRules.AggressiveCooldownMultiplier;
        }

        if (state.Fatigue >= PetRules.ExhaustedThreshold)
        {
            cooldown *= PetRules.FatigueCooldownMultiplier;
        }

        state.BasicCooldownRemaining = Math.Max(PetRules.MinAttackCooldownSeconds, cooldown);
        state.Fatigue = ClampNeed(state.Fatigue + PetRules.BasicAttackFatigueCost);
        events.Add(new PetEvent(
            tick,
            PetEventType.BasicAttack,
            $"{Label(state, definition)} бьёт цель {targetId}.",
            targetId,
            damage,
            0.0,
            definition.BasicAbility.Id));
        return true;
    }

    private static void TryAutoSpecial(
        PetState state,
        PetContext context,
        PetDefinition definition,
        long tick,
        List<PetEvent> events,
        List<PetEffect> effects)
    {
        PetAbilityDefinition? ability = definition.SpecialAbility;
        if (ability is null
            || state.SpecialCooldownRemaining > 0.0
            || state.Fatigue >= PetRules.ExhaustedThreshold
            || state.Affection < PetRules.LowAffectionThreshold)
        {
            return;
        }

        if (CountAliveHostiles(context.Hostiles) == 0)
        {
            return;
        }

        if (state.Mode == PetAiMode.Defend)
        {
            double defendRadius = PetRules.DefendRadius(definition);
            bool threatNearOwner = false;
            if (context.Hostiles is not null)
            {
                foreach (PetThreat threat in context.Hostiles)
                {
                    if (threat is not null
                        && threat.IsAlive
                        && PetState.IsFinite(threat.Position)
                        && (threat.Position - context.OwnerPosition).Length <= defendRadius)
                    {
                        threatNearOwner = true;
                        break;
                    }
                }
            }

            if (!threatNearOwner)
            {
                return;
            }

            if (HasOwnerHeal(ability) && context.OwnerHealthFraction >= 0.99)
            {
                return;
            }

            TryActivateSpecial(state, context, definition, tick, events, effects, out _);
            return;
        }

        if (state.Mode == PetAiMode.Attack)
        {
            bool offensive = ability.HasEffectOn(PetEffectTarget.Hostile)
                || ability.HasEffectOn(PetEffectTarget.AllHostiles);
            if (!offensive)
            {
                return;
            }

            TryActivateSpecial(state, context, definition, tick, events, effects, out _);
        }
    }

    private static bool HasOwnerHeal(PetAbilityDefinition ability)
    {
        foreach (PetAbilityEffectDefinition effect in ability.Effects)
        {
            if (effect.Kind == PetEffectKind.Heal && effect.Target == PetEffectTarget.Owner)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryActivateSpecial(
        PetState state,
        PetContext context,
        PetDefinition definition,
        long tick,
        List<PetEvent> events,
        List<PetEffect> effects,
        out PetRejectReason reason)
    {
        PetAbilityDefinition? ability = definition.SpecialAbility;
        if (ability is null)
        {
            reason = PetRejectReason.NoSpecial;
            return false;
        }

        if (state.SpecialCooldownRemaining > 0.0)
        {
            reason = PetRejectReason.Cooldown;
            return false;
        }

        if (!TryAppendAbilityEffects(state, context, definition, ability, effects, out reason))
        {
            return false;
        }

        state.SpecialCooldownRemaining = definition.Stats.SpecialCooldownSeconds;
        state.Fatigue = ClampNeed(state.Fatigue + PetRules.SpecialFatigueCost);
        events.Add(new PetEvent(
            tick,
            PetEventType.SpecialUsed,
            $"{Label(state, definition)} применяет «{ability.Title}».",
            AbilityId: ability.Id));

        double tauntDuration = 0.0;
        foreach (PetAbilityEffectDefinition effect in ability.Effects)
        {
            if (effect.Kind == PetEffectKind.Taunt && effect.Duration > tauntDuration)
            {
                tauntDuration = effect.Duration;
            }
        }

        if (tauntDuration > 0.0)
        {
            state.DecoySecondsRemaining = Math.Max(state.DecoySecondsRemaining, tauntDuration);
            events.Add(new PetEvent(
                tick,
                PetEventType.DecoyStarted,
                $"{Label(state, definition)} создаёт ложную цель.",
                Duration: tauntDuration,
                AbilityId: ability.Id));
        }

        return true;
    }

    private static bool TryAppendAbilityEffects(
        PetState state,
        PetContext context,
        PetDefinition definition,
        PetAbilityDefinition ability,
        List<PetEffect> effects,
        out PetRejectReason reason)
    {
        reason = PetRejectReason.None;
        IReadOnlyList<PetThreat>? hostiles = context.Hostiles;
        int aliveCount = CountAliveHostiles(hostiles);
        PetThreat? primary = null;
        if (ability.HasEffectOn(PetEffectTarget.Hostile))
        {
            primary = FindSpecialPrimary(state, ability, hostiles);
            if (primary is null)
            {
                reason = aliveCount == 0 ? PetRejectReason.NoTarget : PetRejectReason.OutOfRange;
                return false;
            }
        }

        List<PetThreat>? area = null;
        if (ability.HasEffectOn(PetEffectTarget.AllHostiles))
        {
            area = CollectHostilesInRadius(hostiles, state.Position, ability.Radius);
            if (area.Count == 0 && primary is null)
            {
                reason = aliveCount == 0 ? PetRejectReason.NoTarget : PetRejectReason.OutOfRange;
                return false;
            }
        }

        double power = PetProgression.PowerScale(state.Level);
        double combatMultiplier = CombatDamageMultiplier(state, definition);
        foreach (PetAbilityEffectDefinition effect in ability.Effects)
        {
            double amount = ScaleAbilityAmount(effect.Kind, effect.Amount, power, combatMultiplier);
            switch (effect.Target)
            {
                case PetEffectTarget.Self:
                    effects.Add(new PetEffect(
                        effect.Kind,
                        PetEffectTarget.Self,
                        0,
                        amount,
                        effect.Duration,
                        ability.Id,
                        state.PetId));
                    break;
                case PetEffectTarget.Owner:
                    effects.Add(new PetEffect(
                        effect.Kind,
                        PetEffectTarget.Owner,
                        context.OwnerId,
                        amount,
                        effect.Duration,
                        ability.Id,
                        state.PetId));
                    break;
                case PetEffectTarget.Hostile:
                    if (primary is not null)
                    {
                        effects.Add(new PetEffect(
                            effect.Kind,
                            PetEffectTarget.Hostile,
                            primary.Id,
                            amount,
                            effect.Duration,
                            ability.Id,
                            state.PetId));
                    }

                    break;
                case PetEffectTarget.AllHostiles:
                    if (area is not null)
                    {
                        foreach (PetThreat threat in area)
                        {
                            effects.Add(new PetEffect(
                                effect.Kind,
                                PetEffectTarget.Hostile,
                                threat.Id,
                                amount,
                                effect.Duration,
                                ability.Id,
                                state.PetId));
                        }
                    }

                    break;
            }
        }

        return true;
    }

    private static PetThreat? FindSpecialPrimary(
        PetState state,
        PetAbilityDefinition ability,
        IReadOnlyList<PetThreat>? hostiles)
    {
        if (state.TargetId > 0)
        {
            PetThreat? current = FindAliveHostile(hostiles, state.TargetId);
            if (current is not null && (current.Position - state.Position).Length <= ability.Range)
            {
                return current;
            }
        }

        return FindNearestHostileToPoint(hostiles, state.Position, ability.Range, out _);
    }

    private static double ScaleAbilityAmount(
        PetEffectKind kind,
        double baseAmount,
        double power,
        double combatMultiplier) => kind switch
    {
        PetEffectKind.Damage => baseAmount * power * combatMultiplier,
        PetEffectKind.Heal => baseAmount * power,
        PetEffectKind.Shield => baseAmount * power,
        _ => baseAmount,
    };

    private static double CombatDamageMultiplier(PetState state, PetDefinition definition)
    {
        double multiplier = PetProgression.PowerScale(state.Level);
        multiplier *= 1.0 + (PetRules.AffectionDamageMaxBonus * (state.Affection / PetRules.MaxNeed));
        multiplier *= PetRules.MoodDamageMin
            + ((PetRules.MoodDamageMax - PetRules.MoodDamageMin) * (state.Mood / PetRules.MaxNeed));
        if (state.Hunger >= PetRules.HungryThreshold)
        {
            multiplier *= PetRules.HungryDamageMultiplier;
        }

        if (state.Fatigue >= PetRules.ExhaustedThreshold)
        {
            multiplier *= PetRules.FatigueDamageMultiplier;
        }

        if (definition.HasTrait(PetTrait.Aggressive))
        {
            multiplier *= PetRules.AggressiveDamageMultiplier;
        }

        return multiplier;
    }

    private static double SpeedFor(PetState state, PetDefinition definition, bool fleeing)
    {
        double speed = definition.Stats.MoveSpeed;
        if (definition.HasTrait(PetTrait.Lazy))
        {
            speed *= PetRules.LazySpeedMultiplier;
        }

        if (definition.HasTrait(PetTrait.Playful))
        {
            speed *= PetRules.PlayfulSpeedMultiplier;
        }

        if (state.Fatigue >= PetRules.ExhaustedThreshold)
        {
            speed *= PetRules.FatigueSpeedMultiplier;
        }

        if (state.Hunger >= PetRules.HungryThreshold)
        {
            speed *= PetRules.HungrySpeedMultiplier;
        }

        if (fleeing)
        {
            speed *= PetRules.FleeSpeedMultiplier;
        }

        return speed;
    }

    private static bool MoveToward(
        PetState state,
        Vector3D goal,
        double stopDistance,
        double speed,
        double dt,
        IReadOnlyList<PetObstacle>? obstacles)
    {
        Vector3D delta = goal - state.Position;
        double distance = delta.Length;
        if (distance <= stopDistance || dt <= 0.0 || !PetState.IsFinite(goal))
        {
            state.Velocity = Vector3D.Zero;
            return false;
        }

        Vector3D direction = delta.Normalized();
        direction = AvoidObstacles(state.Position, direction, obstacles);
        Vector3D velocity = direction * speed;
        Vector3D next = state.Position + (velocity * dt);
        next = SeparateFromObstacles(next, obstacles);
        bool moved = (next - state.Position).Length > DistanceEpsilon;
        state.Position = next;
        state.Velocity = moved ? velocity : Vector3D.Zero;
        return moved;
    }

    private static Vector3D AvoidObstacles(
        Vector3D position,
        Vector3D direction,
        IReadOnlyList<PetObstacle>? obstacles)
    {
        if (obstacles is null || obstacles.Count == 0)
        {
            return direction;
        }

        double steerX = direction.X;
        double steerZ = direction.Z;
        foreach (PetObstacle obstacle in obstacles)
        {
            if (obstacle is null
                || !PetState.IsFinite(obstacle.Center)
                || !double.IsFinite(obstacle.Radius)
                || obstacle.Radius <= 0.0)
            {
                continue;
            }

            double dx = position.X - obstacle.Center.X;
            double dz = position.Z - obstacle.Center.Z;
            double distance = Math.Sqrt((dx * dx) + (dz * dz));
            double minDistance = obstacle.Radius + PetRules.BodyRadius;
            double avoidRange = minDistance + PetRules.ObstacleClearance + PetRules.ObstacleLookahead;
            if (distance >= avoidRange)
            {
                continue;
            }

            double nx;
            double nz;
            if (distance < 1e-6)
            {
                nx = 1.0;
                nz = 0.0;
            }
            else
            {
                nx = dx / distance;
                nz = dz / distance;
            }

            double toward = -((direction.X * nx) + (direction.Z * nz));
            if (toward <= 0.0 && distance >= minDistance)
            {
                continue;
            }

            double weight = Math.Clamp(1.0 - (distance / avoidRange), 0.0, 1.0);
            double tx = -nz;
            double tz = nx;
            if ((tx * direction.X) + (tz * direction.Z) < 0.0)
            {
                tx = -tx;
                tz = -tz;
            }

            double push = 1.8 * weight;
            steerX += (tx * 1.6 + nx * 2.0) * push;
            steerZ += (tz * 1.6 + nz * 2.0) * push;
        }

        var steered = new Vector3D(steerX, direction.Y, steerZ);
        return steered.Length > 1e-9 ? steered.Normalized() : direction;
    }

    private static Vector3D SeparateFromObstacles(Vector3D position, IReadOnlyList<PetObstacle>? obstacles)
    {
        if (obstacles is null || obstacles.Count == 0)
        {
            return position;
        }

        double x = position.X;
        double z = position.Z;
        foreach (PetObstacle obstacle in obstacles)
        {
            if (obstacle is null
                || !PetState.IsFinite(obstacle.Center)
                || !double.IsFinite(obstacle.Radius)
                || obstacle.Radius <= 0.0)
            {
                continue;
            }

            double dx = x - obstacle.Center.X;
            double dz = z - obstacle.Center.Z;
            double distance = Math.Sqrt((dx * dx) + (dz * dz));
            double minDistance = obstacle.Radius + PetRules.BodyRadius;
            if (distance >= minDistance)
            {
                continue;
            }

            if (distance < 1e-6)
            {
                x = obstacle.Center.X + minDistance;
                z = obstacle.Center.Z;
                continue;
            }

            double scale = minDistance / distance;
            x = obstacle.Center.X + (dx * scale);
            z = obstacle.Center.Z + (dz * scale);
        }

        return new Vector3D(x, position.Y, z);
    }

    private static void UpdateNeeds(
        PetState state,
        PetDefinition definition,
        PetContext context,
        double dt,
        bool moved)
    {
        if (dt <= 0.0)
        {
            return;
        }

        double hungerRate = PetRules.HungerRatePerSecond;
        if (definition.HasTrait(PetTrait.Gluttonous))
        {
            hungerRate *= PetRules.GluttonousHungerMultiplier;
        }

        if (state.Mode == PetAiMode.Stay)
        {
            hungerRate *= PetRules.StayHungerMultiplier;
        }

        state.Hunger = ClampNeed(state.Hunger + (hungerRate * dt));

        if (moved)
        {
            double movementFatigue = PetRules.MovingFatiguePerSecond;
            if (state.Mode == PetAiMode.Flee)
            {
                movementFatigue *= PetRules.FleeFatigueMultiplier;
            }

            state.Fatigue = ClampNeed(state.Fatigue + (movementFatigue * dt));
        }
        else
        {
            double recovery = state.Mode == PetAiMode.Stay
                ? PetRules.StayFatigueRecoveryPerSecond
                : PetRules.IdleFatigueRecoveryPerSecond;
            state.Fatigue = ClampNeed(state.Fatigue - (recovery * dt));
        }

        double ownerDistance = (context.OwnerPosition - state.Position).Length;
        if (ownerDistance <= PetRules.AffectionNearOwnerRange)
        {
            double affectionGrowth = PetRules.AffectionGrowthPerSecond;
            if (definition.HasTrait(PetTrait.Grumpy))
            {
                affectionGrowth *= PetRules.GrumpyAffectionMultiplier;
            }

            state.Affection = ClampNeed(state.Affection + (affectionGrowth * dt));
        }

        double desired = PetRules.MoodBaseDesired
            + ((state.Affection - (PetRules.MaxNeed / 2.0)) * PetRules.MoodAffectionWeight)
            - ((state.Hunger - (PetRules.MaxNeed / 2.0)) * PetRules.MoodHungerWeight)
            - ((state.Fatigue - (PetRules.MaxNeed / 2.0)) * PetRules.MoodFatigueWeight);
        if (definition.HasTrait(PetTrait.Grumpy))
        {
            desired += PetRules.MoodGrumpyBias;
        }

        if (definition.HasTrait(PetTrait.Playful))
        {
            desired += PetRules.MoodPlayfulBias;
        }

        if (definition.HasTrait(PetTrait.Jealous) && context.OtherPetsNearOwner)
        {
            desired -= PetRules.JealousMoodPenalty;
        }

        desired = Math.Clamp(desired, 0.0, PetRules.MaxNeed);
        double maxDelta = PetRules.MoodChangePerSecond * dt;
        double delta = Math.Clamp(desired - state.Mood, -maxDelta, maxDelta);
        state.Mood = ClampNeed(state.Mood + delta);
    }

    private static PetDefinition ResolveDefinition(PetState state)
        => PetCatalog.Find(state.DefinitionKey)
            ?? throw new InvalidOperationException($"Неизвестный вид питомца в состоянии: «{state.DefinitionKey}».");

    private static string Label(PetState state, PetDefinition definition)
        => string.IsNullOrWhiteSpace(state.Name) ? definition.Title : state.Name;

    private static double ClampNeed(double value) => Math.Clamp(value, 0.0, PetRules.MaxNeed);
}
