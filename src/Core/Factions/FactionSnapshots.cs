using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Factions;

/// <summary>Результат продвижения политических часов и генерации событий за вызов.</summary>
public sealed class FactionAdvanceResult
{
    /// <summary>Игровая секунда до вызова.</summary>
    public long FromSecond { get; }

    /// <summary>Запрошенная целевая секунда.</summary>
    public long TargetSecond { get; }

    /// <summary>Фактически достигнутая секунда (меньше целевой при исчерпании бюджета проверок).</summary>
    public long CurrentSecond { get; }

    /// <summary>Был ли исчерпан бюджет проверок за этот вызов.</summary>
    public bool BudgetExhausted { get; }

    /// <summary>Сколько плановых проверок событий выполнено за вызов.</summary>
    public int ChecksPerformed { get; }

    /// <summary>Сгенерированные за вызов события (копия).</summary>
    public IReadOnlyList<FactionEventInstance> GeneratedEvents { get; }

    /// <summary>Пассивно разрешённые по таймауту исходы за вызов (копия).</summary>
    public IReadOnlyList<FactionEventOutcome> ResolvedOutcomes { get; }

    internal FactionAdvanceResult(
        long fromSecond,
        long targetSecond,
        long currentSecond,
        bool budgetExhausted,
        int checksPerformed,
        List<FactionEventInstance> generatedEvents,
        List<FactionEventOutcome> resolvedOutcomes)
    {
        FromSecond = fromSecond;
        TargetSecond = targetSecond;
        CurrentSecond = currentSecond;
        BudgetExhausted = budgetExhausted;
        ChecksPerformed = checksPerformed;
        GeneratedEvents = new ReadOnlyCollection<FactionEventInstance>(new List<FactionEventInstance>(generatedEvents));
        ResolvedOutcomes = new ReadOnlyCollection<FactionEventOutcome>(new List<FactionEventOutcome>(resolvedOutcomes));
    }
}

/// <summary>Снимок межфракционного отношения для UI.</summary>
public sealed class FactionRelationView
{
    /// <summary>Первая фракция.</summary>
    public FactionId Faction { get; }

    /// <summary>Вторая фракция.</summary>
    public FactionId Other { get; }

    /// <summary>Значение отношения −1000…+1000.</summary>
    public int Value { get; }

    /// <summary>Политическая стойка отношения.</summary>
    public FactionRelationStance Stance { get; }

    internal FactionRelationView(FactionId faction, FactionId other, int value, FactionRelationStance stance)
    {
        Faction = faction;
        Other = other;
        Value = value;
        Stance = stance;
    }
}

/// <summary>Снимок фракции для UI (репутация выбранного актора, лидер, ниши, кампании).</summary>
public sealed class FactionView
{
    private readonly int[] _favoriteCommodities;
    private readonly int[] _forbiddenCommodities;
    private readonly FactionCampaignDef[] _campaigns;

    /// <summary>Идентификатор фракции.</summary>
    public FactionId Id { get; }

    /// <summary>Название фракции.</summary>
    public string Name { get; }

    /// <summary>Идеология.</summary>
    public string Ideology { get; }

    /// <summary>Основной цвет <c>#RRGGBB</c>.</summary>
    public string PrimaryColorHex { get; }

    /// <summary>Дополнительный цвет <c>#RRGGBB</c>.</summary>
    public string SecondaryColorHex { get; }

    /// <summary>Стиль поведения.</summary>
    public FactionBehaviorFlags Behavior { get; }

    /// <summary>Стартовая репутация.</summary>
    public int StartingReputation { get; }

    /// <summary>Базовая пошлина в permille.</summary>
    public int BaseTariffPermille { get; }

    /// <summary>Имя текущего лидера.</summary>
    public string LeaderName { get; }

    /// <summary>Индекс текущего лидера в списке кандидатов.</summary>
    public int LeaderIndex { get; }

    /// <summary>Репутация выбранного актора.</summary>
    public int Reputation { get; }

    /// <summary>Ступень репутации.</summary>
    public ReputationTier Tier { get; }

    /// <summary>Титул репутации.</summary>
    public string RankTitle { get; }

    /// <summary>Активна ли схизма у фракции на текущую секунду.</summary>
    public bool IsSchismActive { get; }

    /// <summary>Любимые товары (копия).</summary>
    public IReadOnlyList<int> FavoriteCommodities => new ReadOnlyCollection<int>(_favoriteCommodities);

    /// <summary>Запретные товары (копия).</summary>
    public IReadOnlyList<int> ForbiddenCommodities => new ReadOnlyCollection<int>(_forbiddenCommodities);

    /// <summary>Кампании/цели фракции (копия списка).</summary>
    public IReadOnlyList<FactionCampaignDef> Campaigns => new ReadOnlyCollection<FactionCampaignDef>(_campaigns);

    internal FactionView(
        FactionDefinition definition,
        string leaderName,
        int leaderIndex,
        int reputation,
        FactionRankInfo rank,
        bool isSchismActive)
    {
        Id = definition.Id;
        Name = definition.Name;
        Ideology = definition.Ideology;
        PrimaryColorHex = definition.PrimaryColorHex;
        SecondaryColorHex = definition.SecondaryColorHex;
        Behavior = definition.Behavior;
        StartingReputation = definition.StartingReputation;
        BaseTariffPermille = definition.BaseTariffPermille;
        LeaderName = leaderName;
        LeaderIndex = leaderIndex;
        Reputation = reputation;
        Tier = rank.Tier;
        RankTitle = rank.Title;
        IsSchismActive = isSchismActive;
        _favoriteCommodities = new int[definition.FavoriteCommodities.Count];
        for (int i = 0; i < _favoriteCommodities.Length; i++)
        {
            _favoriteCommodities[i] = definition.FavoriteCommodities[i];
        }

        _forbiddenCommodities = new int[definition.ForbiddenCommodities.Count];
        for (int i = 0; i < _forbiddenCommodities.Length; i++)
        {
            _forbiddenCommodities[i] = definition.ForbiddenCommodities[i];
        }

        _campaigns = new FactionCampaignDef[definition.Campaigns.Count];
        for (int i = 0; i < _campaigns.Length; i++)
        {
            _campaigns[i] = definition.Campaigns[i];
        }
    }
}

/// <summary>Снимок активного (ожидающего выбора) события для UI.</summary>
public sealed class FactionEventView
{
    private readonly FactionEventChoiceDef[] _choices;

    /// <summary>Идентификатор события.</summary>
    public ulong EventId { get; }

    /// <summary>Тип события.</summary>
    public FactionEventType Type { get; }

    /// <summary>Фракция события.</summary>
    public FactionId Faction { get; }

    /// <summary>Вторая фракция для дельты отношений.</summary>
    public FactionId RivalFaction { get; }

    /// <summary>Система события.</summary>
    public FactionSystemKey System { get; }

    /// <summary>Секунда создания.</summary>
    public long CreatedSecond { get; }

    /// <summary>Последняя секунда окна выбора.</summary>
    public long ChoiceExpiresSecond { get; }

    /// <summary>Сколько секунд осталось до истечения окна (не меньше 0).</summary>
    public long RemainingSeconds { get; }

    /// <summary>Заголовок.</summary>
    public string Title { get; }

    /// <summary>Телеграф/анонс.</summary>
    public string TelegraphText { get; }

    /// <summary>Индекс пассивного варианта.</summary>
    public int DefaultChoiceIndex { get; }

    /// <summary>Варианты выбора (копия).</summary>
    public IReadOnlyList<FactionEventChoiceDef> Choices => new ReadOnlyCollection<FactionEventChoiceDef>(_choices);

    internal FactionEventView(FactionEventInstance instance, long nowSecond)
    {
        EventId = instance.EventId;
        Type = instance.Type;
        Faction = instance.Faction;
        RivalFaction = instance.RivalFaction;
        System = instance.System;
        CreatedSecond = instance.CreatedSecond;
        ChoiceExpiresSecond = instance.ChoiceExpiresSecond;
        RemainingSeconds = Math.Max(0, instance.ChoiceExpiresSecond - nowSecond);
        Title = instance.Title;
        TelegraphText = instance.TelegraphText;
        DefaultChoiceIndex = instance.DefaultChoiceIndex;
        _choices = new FactionEventChoiceDef[instance.Choices.Count];
        for (int i = 0; i < _choices.Length; i++)
        {
            _choices[i] = instance.Choices[i];
        }
    }
}

/// <summary>Снимок активного политического эффекта для UI.</summary>
public sealed class FactionPolicyEffectView
{
    /// <summary>Идентификатор эффекта.</summary>
    public ulong EffectId { get; }

    /// <summary>Идентификатор события-источника.</summary>
    public ulong SourceEventId { get; }

    /// <summary>Тип события-источника.</summary>
    public FactionEventType EventType { get; }

    /// <summary>Фракция эффекта.</summary>
    public FactionId Faction { get; }

    /// <summary>Система действия.</summary>
    public FactionSystemKey System { get; }

    /// <summary>Товар эффекта (−1 — все товары).</summary>
    public int CommodityId { get; }

    /// <summary>Секунда начала.</summary>
    public long CreatedSecond { get; }

    /// <summary>Секунда окончания (не включительно).</summary>
    public long ExpiresSecond { get; }

    /// <summary>Сколько секунд осталось до окончания (не меньше 0).</summary>
    public long RemainingSeconds { get; }

    /// <summary>Надбавка к ценам, permille.</summary>
    public int PriceBiasPermille { get; }

    /// <summary>Надбавка к пошлине, permille.</summary>
    public int TariffPermille { get; }

    /// <summary>Надбавка к награде за миссии, permille.</summary>
    public int MissionRewardBiasPermille { get; }

    /// <summary>Блокирует ли эффект открытую торговлю.</summary>
    public bool BlocksTrade { get; }

    /// <summary>Открывает ли эффект запретные товары.</summary>
    public bool UnlocksForbidden { get; }

    /// <summary>Подпись эффекта.</summary>
    public string Label { get; }

    internal FactionPolicyEffectView(FactionPolicyEffect effect, long nowSecond)
    {
        EffectId = effect.EffectId;
        SourceEventId = effect.SourceEventId;
        EventType = effect.EventType;
        Faction = effect.Faction;
        System = effect.System;
        CommodityId = effect.CommodityId;
        CreatedSecond = effect.CreatedSecond;
        ExpiresSecond = effect.ExpiresSecond;
        RemainingSeconds = Math.Max(0, effect.ExpiresSecond - nowSecond);
        PriceBiasPermille = effect.PriceBiasPermille;
        TariffPermille = effect.TariffPermille;
        MissionRewardBiasPermille = effect.MissionRewardBiasPermille;
        BlocksTrade = effect.BlocksTrade;
        UnlocksForbidden = effect.UnlocksForbidden;
        Label = effect.Label;
    }
}

/// <summary>Полный снимок состояния фракций и политики для UI (независимая копия).</summary>
public sealed class FactionSystemSnapshot
{
    private readonly FactionView[] _factions;
    private readonly FactionRelationView[] _relations;
    private readonly FactionEventView[] _activeEvents;
    private readonly FactionPolicyEffectView[] _activeEffects;
    private readonly FactionEventOutcome[] _recentOutcomes;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond { get; }

    /// <summary>Актор, для которого рассчитана репутация во фракциях.</summary>
    public string ActorId { get; }

    /// <summary>Сгенерировано событий всего.</summary>
    public int EventSequence { get; }

    /// <summary>Событий в текущем бюджетном окне.</summary>
    public int EventsInWindow { get; }

    /// <summary>Начало текущего бюджетного окна.</summary>
    public long WindowStartSecond { get; }

    /// <summary>Секунда следующей плановой проверки.</summary>
    public long NextCheckSecond { get; }

    /// <summary>Число активных ожидающих событий.</summary>
    public int ActiveEventCount => _activeEvents.Length;

    /// <summary>Число активных политических эффектов.</summary>
    public int ActiveEffectCount => _activeEffects.Length;

    /// <summary>Фракции в порядке enum.</summary>
    public IReadOnlyList<FactionView> Factions => new ReadOnlyCollection<FactionView>(_factions);

    /// <summary>Пары межфракционных отношений (первая &lt; вторая по enum).</summary>
    public IReadOnlyList<FactionRelationView> Relations => new ReadOnlyCollection<FactionRelationView>(_relations);

    /// <summary>Активные ожидающие события.</summary>
    public IReadOnlyList<FactionEventView> ActiveEvents => new ReadOnlyCollection<FactionEventView>(_activeEvents);

    /// <summary>Активные политические эффекты.</summary>
    public IReadOnlyList<FactionPolicyEffectView> ActiveEffects => new ReadOnlyCollection<FactionPolicyEffectView>(_activeEffects);

    /// <summary>Последние исходы событий (копия).</summary>
    public IReadOnlyList<FactionEventOutcome> RecentOutcomes => new ReadOnlyCollection<FactionEventOutcome>(_recentOutcomes);

    internal FactionSystemSnapshot(
        ulong worldSeed,
        long currentSecond,
        string actorId,
        int eventSequence,
        int eventsInWindow,
        long windowStartSecond,
        long nextCheckSecond,
        FactionView[] factions,
        FactionRelationView[] relations,
        FactionEventView[] activeEvents,
        FactionPolicyEffectView[] activeEffects,
        FactionEventOutcome[] recentOutcomes)
    {
        WorldSeed = worldSeed;
        CurrentSecond = currentSecond;
        ActorId = actorId;
        EventSequence = eventSequence;
        EventsInWindow = eventsInWindow;
        WindowStartSecond = windowStartSecond;
        NextCheckSecond = nextCheckSecond;
        _factions = factions;
        _relations = relations;
        _activeEvents = activeEvents;
        _activeEffects = activeEffects;
        _recentOutcomes = recentOutcomes;
    }
}
