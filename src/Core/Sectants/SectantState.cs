using System;

namespace DarkSpace.Core.Sectants;

/// <summary>
/// Состояние отношений с Империей Сектантов (data-only DTO для сейва и снимков).
/// </summary>
/// <remarks>
/// Нормализация зажимает отношение и уровень агрессии, чинит согласованность флагов
/// «уничтожена / союз» и сбрасывает неизвестный идентификатор знака отличия.
/// </remarks>
public sealed class SectantState
{
    /// <summary>Текущее отношение к игроку (−1000…+1000).</summary>
    public int Relation { get; set; } = -70;

    /// <summary>Накопленный уровень агрессии (0…10).</summary>
    public int Aggression { get; set; }

    /// <summary>Текущая фаза эскалации.</summary>
    public SectantPhase Phase { get; set; } = SectantPhase.Ignore;

    /// <summary>Империя уничтожена.</summary>
    public bool Eradicated { get; set; }

    /// <summary>С Империей заключён союз.</summary>
    public bool Allied { get; set; }

    /// <summary>Текущий исход отношений.</summary>
    public SectantOutcomeKind Outcome { get; set; } = SectantOutcomeKind.None;

    /// <summary>Знак отличия, выданный за исход, или пустая строка.</summary>
    public string AwardedBadgeId { get; set; } = string.Empty;

    /// <summary>Число действий игрока по отношению к Империи.</summary>
    public int ActionCount { get; set; }

    /// <summary>Игровая секунда последнего действия.</summary>
    public long LastActionSecond { get; set; }

    /// <summary>Отношение после последнего действия (для журнала/UI).</summary>
    public int LastRelationDelta { get; set; }

    /// <summary>Возвращает нормализованную глубокую копию состояния.</summary>
    public SectantState Clone()
    {
        var copy = new SectantState
        {
            Relation = Relation,
            Aggression = Aggression,
            Phase = Phase,
            Eradicated = Eradicated,
            Allied = Allied,
            Outcome = Outcome,
            AwardedBadgeId = AwardedBadgeId ?? string.Empty,
            ActionCount = ActionCount,
            LastActionSecond = LastActionSecond,
            LastRelationDelta = LastRelationDelta,
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Приводит состояние к допустимому виду.</summary>
    public void Normalize()
    {
        Relation = Math.Clamp(Relation, SectantConfig.MinRelation, SectantConfig.MaxRelation);
        Aggression = Math.Clamp(Aggression, 0, SectantConfig.MaxAggression);
        LastRelationDelta = Math.Clamp(
            LastRelationDelta,
            -SectantConfig.MaxActionDelta,
            SectantConfig.MaxActionDelta);
        ActionCount = Math.Max(0, ActionCount);
        LastActionSecond = Math.Max(0L, LastActionSecond);

        if (Eradicated && Allied)
        {
            // Империю нельзя уничтожить и одновременно сохранить союз: приоритет — уничтожение.
            Allied = false;
        }

        if (Eradicated)
        {
            Outcome = SectantOutcomeKind.Eradicated;
            AwardedBadgeId = SectantEmpireCatalog.EradicationBadgeId;
        }
        else if (Allied)
        {
            Outcome = SectantOutcomeKind.Allied;
            AwardedBadgeId = SectantEmpireCatalog.AllianceBadgeId;
        }
        else
        {
            Outcome = SectantOutcomeKind.None;
            AwardedBadgeId = string.Empty;
        }

        if (!Enum.IsDefined(Phase))
        {
            Phase = SectantPhase.Ignore;
        }

        Phase = Eradicated
            ? SectantPhase.Ignore
            : PhaseFrom(Relation, Aggression);
    }

    /// <summary>Вычисляет фазу эскалации по отношению и агрессии.</summary>
    /// <param name="relation">Текущее отношение.</param>
    /// <param name="aggression">Накопленная агрессия.</param>
    /// <param name="config">Настройки порогов или <see langword="null"/> для значений по умолчанию.</param>
    public static SectantPhase PhaseFrom(int relation, int aggression, SectantConfig? config = null)
    {
        SectantConfig safe = (config ?? new SectantConfig()).Normalize();
        if (aggression >= 3 || relation <= safe.AttackRelationThreshold)
        {
            return SectantPhase.Attack;
        }

        if (aggression >= 1 || relation <= safe.CircleRelationThreshold)
        {
            return SectantPhase.Circle;
        }

        return SectantPhase.Ignore;
    }
}