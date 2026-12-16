using System.Globalization;

namespace DarkSpace.Core.Factions;

/// <summary>
/// Результат разрешения политического события (выбором игрока или пассивным таймаутом).
/// </summary>
/// <remarks>
/// Это безопасные данные для журнала/новостей/UI: фактические дельты репутации и отношений
/// после клэмпа, выбранный вариант, новый лидер (для выборов) и созданный политический эффект.
/// </remarks>
public sealed class FactionEventOutcome
{
    /// <summary>Идентификатор разрешённого события.</summary>
    public ulong EventId { get; }

    /// <summary>Тип события.</summary>
    public FactionEventType EventType { get; }

    /// <summary>Фракция события.</summary>
    public FactionId Faction { get; }

    /// <summary>Вторая фракция для дельты отношений.</summary>
    public FactionId RivalFaction { get; }

    /// <summary>Система события.</summary>
    public FactionSystemKey System { get; }

    /// <summary>Индекс выбранного варианта.</summary>
    public int ChoiceIndex { get; }

    /// <summary>Идентификатор выбранного варианта.</summary>
    public string ChoiceId { get; }

    /// <summary>Текст выбранного варианта.</summary>
    public string ChoiceText { get; }

    /// <summary>Краткое описание исхода.</summary>
    public string SummaryText { get; }

    /// <summary>Был ли исход пассивным таймаутом.</summary>
    public bool TimedOut { get; }

    /// <summary>Игровая секунда разрешения.</summary>
    public long ResolvedSecond { get; }

    /// <summary>Фактическая дельта репутации выбранного актора.</summary>
    public int ReputationDelta { get; }

    /// <summary>Новая репутация выбранного актора у фракции.</summary>
    public int NewReputation { get; }

    /// <summary>Фактическая дельта отношений фракции события со второй фракцией.</summary>
    public int RelationDelta { get; }

    /// <summary>Новые отношения фракции события со второй фракцией.</summary>
    public int NewRelation { get; }

    /// <summary>Подсказка по кредитам (отрицательное — расход).</summary>
    public int CreditHint { get; }

    /// <summary>Актор, к которому применена дельта репутации.</summary>
    public string ActorId { get; }

    /// <summary>Новый лидер фракции или <see langword="null"/>, если выборы не проводились.</summary>
    public string? NewLeaderName { get; }

    /// <summary>Индекс нового лидера или −1, если лидер не менялся.</summary>
    public int NewLeaderIndex { get; }

    /// <summary>Идентификатор созданного политического эффекта или 0, если эффекта нет.</summary>
    public ulong PolicyEffectId { get; }

    /// <summary>Секунда окончания созданного эффекта или 0, если эффекта нет.</summary>
    public long PolicyEffectExpiresSecond { get; }

    internal FactionEventOutcome(
        ulong eventId,
        FactionEventType eventType,
        FactionId faction,
        FactionId rivalFaction,
        FactionSystemKey system,
        int choiceIndex,
        string choiceId,
        string choiceText,
        string summaryText,
        bool timedOut,
        long resolvedSecond,
        int reputationDelta,
        int newReputation,
        int relationDelta,
        int newRelation,
        int creditHint,
        string actorId,
        string? newLeaderName,
        int newLeaderIndex,
        ulong policyEffectId,
        long policyEffectExpiresSecond)
    {
        EventId = eventId;
        EventType = eventType;
        Faction = faction;
        RivalFaction = rivalFaction;
        System = system;
        ChoiceIndex = choiceIndex;
        ChoiceId = choiceId;
        ChoiceText = choiceText;
        SummaryText = summaryText;
        TimedOut = timedOut;
        ResolvedSecond = resolvedSecond;
        ReputationDelta = reputationDelta;
        NewReputation = newReputation;
        RelationDelta = relationDelta;
        NewRelation = newRelation;
        CreditHint = creditHint;
        ActorId = actorId;
        NewLeaderName = newLeaderName;
        NewLeaderIndex = newLeaderIndex;
        PolicyEffectId = policyEffectId;
        PolicyEffectExpiresSecond = policyEffectExpiresSecond;
    }

    /// <summary>Возвращает компактное инвариантное представление для журналов и тестов.</summary>
    public string ToInvariantString()
        => string.Create(
            global::System.Globalization.CultureInfo.InvariantCulture,
            $"{EventId}|{EventType}|{Faction}|{RivalFaction}|{System.GalaxyIndex}:{System.SystemIndex}|{ChoiceIndex}|{ChoiceId}|{TimedOut}|{ResolvedSecond}|{ReputationDelta}|{NewReputation}|{RelationDelta}|{NewRelation}|{CreditHint}|{ActorId}|{NewLeaderName ?? "-"}|{NewLeaderIndex}|{PolicyEffectId}|{PolicyEffectExpiresSecond}|{SummaryText}");
}
