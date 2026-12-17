using System;

namespace DarkSpace.Core.Sectants;

/// <summary>Результат действия игрока по отношению к Империи Сектантов.</summary>
public readonly struct SectantActionResult
{
    /// <summary>Создаёт результат действия.</summary>
    public SectantActionResult(
        SectantActionKind action,
        bool accepted,
        int relationDelta,
        int relation,
        SectantPhase phase,
        int aggression,
        bool brokeAlliance,
        string advice,
        string reaction)
    {
        Action = action;
        Accepted = accepted;
        RelationDelta = relationDelta;
        Relation = relation;
        Phase = phase;
        Aggression = aggression;
        BrokeAlliance = brokeAlliance;
        Advice = advice ?? string.Empty;
        Reaction = reaction ?? string.Empty;
    }

    /// <summary>Действие игрока.</summary>
    public SectantActionKind Action { get; }

    /// <summary>Действие принято (империя ещё существует).</summary>
    public bool Accepted { get; }

    /// <summary>Фактическое изменение отношения после клэмпа.</summary>
    public int RelationDelta { get; }

    /// <summary>Отношение после действия.</summary>
    public int Relation { get; }

    /// <summary>Фаза эскалации после действия.</summary>
    public SectantPhase Phase { get; }

    /// <summary>Уровень агрессии после действия.</summary>
    public int Aggression { get; }

    /// <summary>Действие разорвало союз.</summary>
    public bool BrokeAlliance { get; }

    /// <summary>Совет игроку.</summary>
    public string Advice { get; }

    /// <summary>Реакция Сектантов.</summary>
    public string Reaction { get; }
}

/// <summary>Исход отношений с Империей Сектантов (уничтожение или союз).</summary>
public readonly struct SectantOutcome
{
    /// <summary>Создаёт исход.</summary>
    public SectantOutcome(
        SectantOutcomeKind kind,
        int galacticRelationDelta,
        bool galacticWar,
        string badgeId,
        string description)
    {
        Kind = kind;
        GalacticRelationDelta = galacticRelationDelta;
        GalacticWar = galacticWar;
        BadgeId = badgeId ?? string.Empty;
        Description = description ?? string.Empty;
    }

    /// <summary>Тип исхода.</summary>
    public SectantOutcomeKind Kind { get; }

    /// <summary>Изменение отношений со всеми фракциями.</summary>
    public int GalacticRelationDelta { get; }

    /// <summary>Исход развязывает галактическую войну.</summary>
    public bool GalacticWar { get; }

    /// <summary>Знак отличия за исход.</summary>
    public string BadgeId { get; }

    /// <summary>Лорное описание.</summary>
    public string Description { get; }
}

/// <summary>
/// Детерминированная система отношений с Империей Сектантов: эскалация, штрафы и исходы.
/// </summary>
/// <remarks>
/// Отношение стартует с −70; действия игрока меняют отношение и уровень агрессии.
/// Фазы: игнор → кружение → атака. Уничтожение империи даёт знак «Искоренение зла» и +200
/// со всеми, союз — знак «Игра с огнём» и −200 (галактическая война) как данные.
/// </remarks>
public sealed class SectantEmpireSystem
{
    private readonly SectantConfig _config;
    private readonly SectantState _state;

    private SectantEmpireSystem(SectantConfig config, SectantState state)
    {
        _config = config;
        _state = state;
        _state.Normalize();
        _state.Phase = _state.Eradicated
            ? SectantPhase.Ignore
            : SectantState.PhaseFrom(_state.Relation, _state.Aggression, _config);
    }

    /// <summary>Создаёт систему со стартовым отношением −70.</summary>
    /// <param name="worldSeed">Мировой сид (входит в корневой сид модуля).</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    public static SectantEmpireSystem Create(ulong worldSeed, SectantConfig? config = null)
    {
        _ = worldSeed;
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        var state = new SectantState
        {
            Relation = safe.StartRelation,
            Phase = SectantState.PhaseFrom(safe.StartRelation, 0, safe),
        };
        return new SectantEmpireSystem(safe, state);
    }

    /// <summary>Восстанавливает систему из состояния.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="state">Состояние отношений.</param>
    /// <param name="config">Настройки или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static SectantEmpireSystem FromState(ulong worldSeed, SectantState state, SectantConfig? config = null)
    {
        _ = worldSeed;
        ArgumentNullException.ThrowIfNull(state);
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        return new SectantEmpireSystem(safe, state.Clone());
    }

    /// <summary>Текущее отношение к игроку.</summary>
    public int Relation => _state.Relation;

    /// <summary>Текущий уровень агрессии.</summary>
    public int Aggression => _state.Aggression;

    /// <summary>Текущая фаза эскалации.</summary>
    public SectantPhase Phase => _state.Phase;

    /// <summary>Текущий исход отношений.</summary>
    public SectantOutcomeKind Outcome => _state.Outcome;

    /// <summary>Империя уничтожена.</summary>
    public bool Eradicated => _state.Eradicated;

    /// <summary>С империей заключён союз.</summary>
    public bool Allied => _state.Allied;

    /// <summary>Число действий игрока.</summary>
    public int ActionCount => _state.ActionCount;

    /// <summary>Возвращает нормализованную копию состояния.</summary>
    public SectantState CaptureState() => _state.Clone();

    /// <summary>
    /// Применяет действие игрока: меняет отношение и агрессию, обновляет фазу.
    /// Враждебное действие после союза разрывает союз.
    /// </summary>
    /// <param name="action">Действие.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если действие неизвестно.</exception>
    public SectantActionResult ApplyAction(SectantActionKind action, long second = 0)
    {
        if (!Enum.IsDefined(action))
        {
            throw new ArgumentOutOfRangeException(nameof(action), action, "Неизвестное действие.");
        }

        if (_state.Eradicated)
        {
            return new SectantActionResult(
                action,
                accepted: false,
                relationDelta: 0,
                _state.Relation,
                _state.Phase,
                _state.Aggression,
                brokeAlliance: false,
                SectantEmpireCatalog.AutoblasterAdvice,
                "Империи больше нет — отвечать некому.");
        }

        bool hostile = action is SectantActionKind.WeaponUse
            or SectantActionKind.ShipDestroyed
            or SectantActionKind.ArtifactTheft
            or SectantActionKind.Trespassing
            or SectantActionKind.Probe;

        bool brokeAlliance = false;
        if (hostile && _state.Allied)
        {
            _state.Allied = false;
            _state.Outcome = SectantOutcomeKind.None;
            _state.AwardedBadgeId = string.Empty;
            brokeAlliance = true;
        }

        int delta = action switch
        {
            SectantActionKind.WeaponUse => _config.WeaponUsePenalty,
            SectantActionKind.ShipDestroyed => _config.ShipDestroyedPenalty,
            SectantActionKind.ArtifactTheft => _config.ArtifactTheftPenalty,
            SectantActionKind.Trespassing => _config.TrespassPenalty,
            SectantActionKind.Probe => _config.ProbePenalty,
            SectantActionKind.Aid => _config.AidBonus,
            _ => _config.RespectBonus,
        };

        int aggressionDelta = action switch
        {
            SectantActionKind.ShipDestroyed => 2,
            SectantActionKind.ArtifactTheft => 2,
            SectantActionKind.WeaponUse => 1,
            SectantActionKind.Trespassing => 1,
            SectantActionKind.Probe => 1,
            SectantActionKind.Aid => -1,
            _ => 0,
        };

        int before = _state.Relation;
        _state.Relation = Math.Clamp(
            _state.Relation + delta,
            SectantConfig.MinRelation,
            SectantConfig.MaxRelation);
        _state.Aggression = Math.Clamp(
            _state.Aggression + aggressionDelta,
            0,
            SectantConfig.MaxAggression);
        _state.Phase = SectantState.PhaseFrom(_state.Relation, _state.Aggression, _config);
        _state.ActionCount = Math.Min(int.MaxValue, _state.ActionCount + 1);
        _state.LastActionSecond = Math.Max(0L, second);
        _state.LastRelationDelta = _state.Relation - before;

        return new SectantActionResult(
            action,
            accepted: true,
            _state.LastRelationDelta,
            _state.Relation,
            _state.Phase,
            _state.Aggression,
            brokeAlliance,
            SectantEmpireCatalog.AutoblasterAdvice,
            SectantEmpireCatalog.ReactionFor(action));
    }

    /// <summary>
    /// Пытается заключить союз: нужно отношение не ниже порога, нулевая агрессия и отсутствие
    /// уничтожения. Успех даёт знак «Игра с огнём» и −200 со всеми (галактическая война).
    /// </summary>
    /// <param name="outcome">Исход при успехе.</param>
    public bool TryDeclareAlliance(out SectantOutcome outcome)
    {
        if (_state.Eradicated
            || _state.Allied
            || _state.Aggression > 0
            || _state.Relation < _config.AllianceRelationThreshold)
        {
            outcome = default;
            return false;
        }

        _state.Allied = true;
        _state.Outcome = SectantOutcomeKind.Allied;
        _state.AwardedBadgeId = SectantEmpireCatalog.AllianceBadgeId;
        outcome = new SectantOutcome(
            SectantOutcomeKind.Allied,
            _config.AllianceGalacticPenalty,
            galacticWar: true,
            SectantEmpireCatalog.AllianceBadgeId,
            SectantEmpireCatalog.AllianceOutcome.Description);
        return true;
    }

    /// <summary>
    /// Пытается уничтожить империю. Нельзя уничтожить союзника: сначала разорвите союз.
    /// Успех даёт знак «Искоренение зла» и +200 со всеми.
    /// </summary>
    /// <param name="outcome">Исход при успехе.</param>
    public bool TryEradicate(out SectantOutcome outcome)
    {
        if (_state.Eradicated || _state.Allied)
        {
            outcome = default;
            return false;
        }

        _state.Eradicated = true;
        _state.Outcome = SectantOutcomeKind.Eradicated;
        _state.AwardedBadgeId = SectantEmpireCatalog.EradicationBadgeId;
        _state.Phase = SectantPhase.Ignore;
        outcome = new SectantOutcome(
            SectantOutcomeKind.Eradicated,
            _config.EradicationGalacticBonus,
            galacticWar: false,
            SectantEmpireCatalog.EradicationBadgeId,
            SectantEmpireCatalog.EradicationOutcome.Description);
        return true;
    }
}