using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Factions;

/// <summary>Описание ранга/титула репутации фракции для конкретной ступени.</summary>
public sealed class FactionRankInfo
{
    /// <summary>Фракция.</summary>
    public FactionId Faction { get; }

    /// <summary>Ступень репутации.</summary>
    public ReputationTier Tier { get; }

    /// <summary>Титул игрока/клана у этой фракции.</summary>
    public string Title { get; }

    /// <summary>Минимальная репутация ступени (включительно).</summary>
    public int MinReputation { get; }

    /// <summary>Максимальная репутация ступени (включительно).</summary>
    public int MaxReputation { get; }

    /// <summary>Порядковый номер ступени (0 — <see cref="ReputationTier.Hated"/>).</summary>
    public int Order { get; }

    internal FactionRankInfo(
        FactionId faction,
        ReputationTier tier,
        string title,
        int minReputation,
        int maxReputation,
        int order)
    {
        Faction = faction;
        Tier = tier;
        Title = title;
        MinReputation = minReputation;
        MaxReputation = maxReputation;
        Order = order;
    }
}

/// <summary>Описание кампании/цели фракции из каталога.</summary>
public sealed class FactionCampaignDef
{
    private readonly int[] _targetCommodities;

    /// <summary>Стабильный ASCII-идентификатор кампании.</summary>
    public string Id { get; }

    /// <summary>Тип кампании.</summary>
    public FactionCampaignKind Kind { get; }

    /// <summary>Название кампании.</summary>
    public string Name { get; }

    /// <summary>Цель кампании в лоре и правилах.</summary>
    public string Goal { get; }

    /// <summary>Расчётная длительность кампании в игровых секундах.</summary>
    public int DurationSeconds { get; }

    /// <summary>Награда репутацией при завершении (целые единицы).</summary>
    public int RewardReputation { get; }

    /// <summary>Целевые товары кампании (идентификаторы QQ23, только чтение).</summary>
    public IReadOnlyList<int> TargetCommodities { get; }

    internal FactionCampaignDef(
        string id,
        FactionCampaignKind kind,
        string name,
        string goal,
        int durationSeconds,
        int rewardReputation,
        int[] targetCommodities)
    {
        Id = id;
        Kind = kind;
        Name = name;
        Goal = goal;
        DurationSeconds = durationSeconds;
        RewardReputation = rewardReputation;
        _targetCommodities = (int[])targetCommodities.Clone();
        TargetCommodities = new ReadOnlyCollection<int>(_targetCommodities);
    }
}

/// <summary>Полное описание фракции: лор, цвета, товарные ниши, ранги, лидеры и кампании.</summary>
public sealed class FactionDefinition
{
    private readonly int[] _favoriteCommodities;
    private readonly int[] _forbiddenCommodities;
    private readonly string[] _leaderCandidates;
    private readonly string[] _rankTitles;
    private readonly FactionCampaignDef[] _campaigns;

    /// <summary>Идентификатор фракции.</summary>
    public FactionId Id { get; }

    /// <summary>Название фракции.</summary>
    public string Name { get; }

    /// <summary>Идеология/краткое описание фракции.</summary>
    public string Ideology { get; }

    /// <summary>Основной цвет в формате <c>#RRGGBB</c>.</summary>
    public string PrimaryColorHex { get; }

    /// <summary>Дополнительный цвет в формате <c>#RRGGBB</c>.</summary>
    public string SecondaryColorHex { get; }

    /// <summary>Стиль поведения фракции.</summary>
    public FactionBehaviorFlags Behavior { get; }

    /// <summary>Стартовая репутация нового игрока/клана у фракции.</summary>
    public int StartingReputation { get; }

    /// <summary>Базовая пошлина фракции в permille (0..1000).</summary>
    public int BaseTariffPermille { get; }

    /// <summary>Склонна ли фракция к схизме/расколу.</summary>
    public bool SchismProne { get; }

    /// <summary>Любимые товары (идентификаторы QQ23, только чтение).</summary>
    public IReadOnlyList<int> FavoriteCommodities { get; }

    /// <summary>Запретные/недоступные для открытой торговли товары (идентификаторы QQ23).</summary>
    public IReadOnlyList<int> ForbiddenCommodities { get; }

    /// <summary>Кандидаты в лидеры фракции (для выборов и начального лидера).</summary>
    public IReadOnlyList<string> LeaderCandidates { get; }

    /// <summary>Титулы репутации по ступеням <see cref="ReputationTier"/> (6 элементов).</summary>
    public IReadOnlyList<string> RankTitles { get; }

    /// <summary>Типы кампаний и целей фракции.</summary>
    public IReadOnlyList<FactionCampaignDef> Campaigns { get; }

    internal FactionDefinition(
        FactionId id,
        string name,
        string ideology,
        string primaryColorHex,
        string secondaryColorHex,
        FactionBehaviorFlags behavior,
        int startingReputation,
        int baseTariffPermille,
        bool schismProne,
        int[] favoriteCommodities,
        int[] forbiddenCommodities,
        string[] leaderCandidates,
        string[] rankTitles,
        FactionCampaignDef[] campaigns)
    {
        Id = id;
        Name = name;
        Ideology = ideology;
        PrimaryColorHex = primaryColorHex;
        SecondaryColorHex = secondaryColorHex;
        Behavior = behavior;
        StartingReputation = startingReputation;
        BaseTariffPermille = baseTariffPermille;
        SchismProne = schismProne;
        _favoriteCommodities = (int[])favoriteCommodities.Clone();
        _forbiddenCommodities = (int[])forbiddenCommodities.Clone();
        _leaderCandidates = (string[])leaderCandidates.Clone();
        _rankTitles = (string[])rankTitles.Clone();
        _campaigns = (FactionCampaignDef[])campaigns.Clone();
        FavoriteCommodities = new ReadOnlyCollection<int>(_favoriteCommodities);
        ForbiddenCommodities = new ReadOnlyCollection<int>(_forbiddenCommodities);
        LeaderCandidates = new ReadOnlyCollection<string>(_leaderCandidates);
        RankTitles = new ReadOnlyCollection<string>(_rankTitles);
        Campaigns = new ReadOnlyCollection<FactionCampaignDef>(_campaigns);
    }

    /// <summary>Проверяет, является ли товар любимым для фракции.</summary>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    public bool IsFavorite(int commodityId) => Array.IndexOf(_favoriteCommodities, commodityId) >= 0;

    /// <summary>Проверяет, является ли товар запретным для открытой торговли у фракции.</summary>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    public bool IsForbidden(int commodityId) => Array.IndexOf(_forbiddenCommodities, commodityId) >= 0;
}

/// <summary>
/// Вариант выбора в политическом событии с безопасными последствиями-данными.
/// </summary>
/// <remarks>
/// Ни один вариант не мутирует мир напрямую: поля описывают дельту репутации/отношений,
/// подсказку по кредитам и параметры временного политического эффекта.
/// </remarks>
public sealed class FactionEventChoiceDef
{
    /// <summary>Стабильный ASCII-идентификатор варианта.</summary>
    public string Id { get; }

    /// <summary>Текст варианта для UI.</summary>
    public string Text { get; }

    /// <summary>Краткое описание исхода для журнала/новостей.</summary>
    public string SummaryText { get; }

    /// <summary>Дельта репутации выбранного актора у фракции события.</summary>
    public int ReputationDelta { get; }

    /// <summary>Дельта отношений между фракцией события и второй фракцией.</summary>
    public int RelationDelta { get; }

    /// <summary>Подсказка по кредитам для будущего UI (отрицательное — расход).</summary>
    public int CreditHint { get; }

    /// <summary>Надбавка к ценам от временного политического эффекта, permille.</summary>
    public int PriceBiasPermille { get; }

    /// <summary>Надбавка к пошлине от временного эффекта, permille.</summary>
    public int TariffPermille { get; }

    /// <summary>Надбавка к награде за миссии от временного эффекта, permille.</summary>
    public int MissionRewardBiasPermille { get; }

    /// <summary>Блокирует ли эффект открытую торговлю в системе.</summary>
    public bool BlocksTrade { get; }

    /// <summary>Открывает ли эффект запретные товары (например, во время схизмы).</summary>
    public bool UnlocksForbidden { get; }

    /// <summary>Длительность временного политического эффекта в секундах (0 — без эффекта).</summary>
    public int EffectDurationSeconds { get; }

    /// <summary>Товар, к которому относится эффект (−1 — ко всем товарам).</summary>
    public int EffectCommodityId { get; }

    /// <summary>Индекс кандидата в лидеры для выборов (−1 — не выборы).</summary>
    public int LeaderCandidateIndex { get; }

    internal FactionEventChoiceDef(
        string id,
        string text,
        string summaryText,
        int reputationDelta,
        int relationDelta,
        int creditHint,
        int priceBiasPermille,
        int tariffPermille,
        int missionRewardBiasPermille,
        bool blocksTrade,
        bool unlocksForbidden,
        int effectDurationSeconds,
        int effectCommodityId,
        int leaderCandidateIndex)
    {
        Id = id;
        Text = text;
        SummaryText = summaryText;
        ReputationDelta = reputationDelta;
        RelationDelta = relationDelta;
        CreditHint = creditHint;
        PriceBiasPermille = priceBiasPermille;
        TariffPermille = tariffPermille;
        MissionRewardBiasPermille = missionRewardBiasPermille;
        BlocksTrade = blocksTrade;
        UnlocksForbidden = unlocksForbidden;
        EffectDurationSeconds = effectDurationSeconds;
        EffectCommodityId = effectCommodityId;
        LeaderCandidateIndex = leaderCandidateIndex;
    }

    internal FactionEventChoiceDef WithContext(string? text, string? summary, int effectCommodityId, int leaderCandidateIndex)
        => new(
            Id,
            text ?? Text,
            summary ?? SummaryText,
            ReputationDelta,
            RelationDelta,
            CreditHint,
            PriceBiasPermille,
            TariffPermille,
            MissionRewardBiasPermille,
            BlocksTrade,
            UnlocksForbidden,
            EffectDurationSeconds,
            effectCommodityId,
            leaderCandidateIndex);
}

/// <summary>Шаблон типа политического события из каталога.</summary>
public sealed class FactionEventDefinition
{
    private readonly FactionEventChoiceDef[] _choices;

    /// <summary>Тип события.</summary>
    public FactionEventType Type { get; }

    /// <summary>Вес при взвешенном выборе типа события.</summary>
    public int Weight { get; }

    /// <summary>Кулдаун типа события в секундах.</summary>
    public int CooldownSeconds { get; }

    /// <summary>Окно выбора игрока в секундах.</summary>
    public int ChoiceWindowSeconds { get; }

    /// <summary>Индекс пассивного варианта при таймауте.</summary>
    public int DefaultChoiceIndex { get; }

    /// <summary>Шаблон заголовка с подстановкой <c>{0}</c> — названия фракции.</summary>
    public string TitleTemplate { get; }

    /// <summary>Шаблон телеграфа (анонса) события.</summary>
    public string TelegraphTemplate { get; }

    /// <summary>Варианты выбора (для выборов формируются динамически из кандидатов).</summary>
    public IReadOnlyList<FactionEventChoiceDef> Choices { get; }

    internal FactionEventDefinition(
        FactionEventType type,
        int weight,
        int cooldownSeconds,
        int choiceWindowSeconds,
        int defaultChoiceIndex,
        string titleTemplate,
        string telegraphTemplate,
        FactionEventChoiceDef[] choices)
    {
        Type = type;
        Weight = weight;
        CooldownSeconds = cooldownSeconds;
        ChoiceWindowSeconds = choiceWindowSeconds;
        DefaultChoiceIndex = defaultChoiceIndex;
        TitleTemplate = titleTemplate;
        TelegraphTemplate = telegraphTemplate;
        _choices = (FactionEventChoiceDef[])choices.Clone();
        Choices = new ReadOnlyCollection<FactionEventChoiceDef>(_choices);
    }
}

/// <summary>Итоговые данные-модификаторы торговли и миссий для пары «фракция + товар».</summary>
public sealed class FactionTradeModifiers
{
    /// <summary>Фракция.</summary>
    public FactionId Faction { get; }

    /// <summary>Идентификатор товара QQ23.</summary>
    public int CommodityId { get; }

    /// <summary>Название товара.</summary>
    public string CommodityName { get; }

    /// <summary>Доступен ли товар в открытой продаже (с учётом запретов, блокад и схизмы).</summary>
    public bool Available { get; }

    /// <summary>Является ли товар любимым для фракции.</summary>
    public bool IsFavorite { get; }

    /// <summary>Является ли товар запретным для фракции.</summary>
    public bool IsForbidden { get; }

    /// <summary>Был ли запретный товар открыт политическим эффектом (схизма).</summary>
    public bool ForbiddenUnlocked { get; }

    /// <summary>Множитель цены покупки в permille (1000 — нейтрально).</summary>
    public int BuyPricePermille { get; }

    /// <summary>Множитель цены продажи в permille (1000 — нейтрально).</summary>
    public int SellPricePermille { get; }

    /// <summary>Итоговая пошлина в permille (базовая фракции + активные эффекты).</summary>
    public int TariffPermille { get; }

    /// <summary>Множитель награды за миссии в permille (1000 — нейтрально).</summary>
    public int MissionRewardPermille { get; }

    /// <summary>Суммарная надбавка к ценам от активных политических эффектов, permille.</summary>
    public int ActivePriceBiasPermille { get; }

    /// <summary>Суммарная надбавка к награде за миссии от активных эффектов, permille.</summary>
    public int ActiveMissionBiasPermille { get; }

    /// <summary>Итоговая репутация актора у фракции.</summary>
    public int EffectiveReputation { get; }

    /// <summary>Ступень репутации.</summary>
    public ReputationTier Tier { get; }

    /// <summary>Титул репутации.</summary>
    public string RankTitle { get; }

    internal FactionTradeModifiers(
        FactionId faction,
        int commodityId,
        string commodityName,
        bool available,
        bool isFavorite,
        bool isForbidden,
        bool forbiddenUnlocked,
        int buyPricePermille,
        int sellPricePermille,
        int tariffPermille,
        int missionRewardPermille,
        int activePriceBiasPermille,
        int activeMissionBiasPermille,
        int effectiveReputation,
        ReputationTier tier,
        string rankTitle)
    {
        Faction = faction;
        CommodityId = commodityId;
        CommodityName = commodityName;
        Available = available;
        IsFavorite = isFavorite;
        IsForbidden = isForbidden;
        ForbiddenUnlocked = forbiddenUnlocked;
        BuyPricePermille = buyPricePermille;
        SellPricePermille = sellPricePermille;
        TariffPermille = tariffPermille;
        MissionRewardPermille = missionRewardPermille;
        ActivePriceBiasPermille = activePriceBiasPermille;
        ActiveMissionBiasPermille = activeMissionBiasPermille;
        EffectiveReputation = effectiveReputation;
        Tier = tier;
        RankTitle = rankTitle;
    }
}
