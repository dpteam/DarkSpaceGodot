using System;
using System.Collections.Generic;
using DarkSpace.Core.Rewards;

namespace DarkSpace.Core.Attractors;

/// <summary>Правило необязательной ачивки Аттракторов (условие и порог).</summary>
/// <param name="Id">Идентификатор достижения.</param>
/// <param name="Condition">Условие.</param>
/// <param name="Threshold">Порог.</param>
public readonly record struct AttractorAchievementRule(string Id, AttractorAchievementCondition Condition, long Threshold);

/// <summary>Состояние необязательной ачивки Аттракторов на текущем сохранении.</summary>
/// <param name="Id">Идентификатор.</param>
/// <param name="Unlocked">Открыта ли.</param>
/// <param name="Current">Текущее значение.</param>
/// <param name="Threshold">Порог.</param>
public readonly record struct AttractorAchievementState(string Id, bool Unlocked, long Current, long Threshold);

/// <summary>
/// Дополнительные ачивки Аттракторов. Все они помечены <see cref="AchievementDefinition.IsOptional"/>
/// и <b>не входят</b> в платиновую ачивку «Архитектор — получить все основные ачивки».
/// Каталог отдельный от основного <c>AchievementCatalog</c>: основные, рофловые и хардкорные
/// записи живут там, а Аттракторы остаются необязательной побочной веткой.
/// </summary>
public static class AttractorAchievementCatalog
{
    private static readonly AchievementDefinition[] Definitions = Build();

    private static readonly AttractorAchievementRule[] RulesList = BuildRules();

    /// <summary>Все необязательные ачивки Аттракторов.</summary>
    public static IReadOnlyList<AchievementDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Правила условий (параллельно <see cref="All"/>).</summary>
    public static IReadOnlyList<AttractorAchievementRule> Rules { get; } = Array.AsReadOnly(RulesList);

    /// <summary>Количество необязательных ачивок.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Возвращает определение по id или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор.</param>
    public static AchievementDefinition? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (string.Equals(Definitions[i].Id, id, StringComparison.Ordinal))
            {
                return Definitions[i];
            }
        }

        return null;
    }

    /// <summary>Оценивает все необязательные ачивки Аттракторов по состоянию сохранения.</summary>
    /// <param name="state">Состояние Аттракторов.</param>
    /// <returns>Состояния ачивок в порядке каталога.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<AttractorAchievementState> Evaluate(AttractorSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var results = new List<AttractorAchievementState>(RulesList.Length);
        long visited = CountVisited(state);
        long deepest = DeepestOrdinal(state);
        long noDeath = AnyRecord(state, r => r.BestNoDeathSeconds > 0.0) ? 1 : 0;
        long anomalies = CountAnomalies(state);
        for (int i = 0; i < RulesList.Length; i++)
        {
            AttractorAchievementRule rule = RulesList[i];
            long current = rule.Condition switch
            {
                AttractorAchievementCondition.VisitedCount => visited,
                AttractorAchievementCondition.DeepestDepth => deepest,
                AttractorAchievementCondition.NoDeathClear => noDeath,
                AttractorAchievementCondition.SpeedrunSeconds => FastestRecordSeconds(state, rule.Threshold),
                AttractorAchievementCondition.AnomaliesDiscovered => anomalies,
                AttractorAchievementCondition.TotalLootCredits => Math.Max(0L, state.TotalLootCredits),
                _ => 0L,
            };
            bool unlocked = rule.Condition switch
            {
                AttractorAchievementCondition.NoDeathClear => current >= rule.Threshold,
                AttractorAchievementCondition.SpeedrunSeconds => current > 0 && current <= rule.Threshold,
                _ => current >= rule.Threshold,
            };
            long displayCurrent = rule.Condition == AttractorAchievementCondition.SpeedrunSeconds
                ? (unlocked ? rule.Threshold : current)
                : Math.Clamp(current, 0L, rule.Threshold);
            results.Add(new AttractorAchievementState(rule.Id, unlocked, displayCurrent, rule.Threshold));
        }

        return results;
    }

    /// <summary>Возвращает список id новых открытых ачивок (без учёта уже сохранённых).</summary>
    /// <param name="state">Состояние.</param>
    public static IReadOnlyList<string> UnlockedIds(AttractorSaveState state)
    {
        IReadOnlyList<AttractorAchievementState> states = Evaluate(state);
        var ids = new List<string>();
        for (int i = 0; i < states.Count; i++)
        {
            if (states[i].Unlocked)
            {
                ids.Add(states[i].Id);
            }
        }

        return ids;
    }

    /// <summary>Проверяет корректность каталога необязательных ачивок.</summary>
    /// <returns>Список ошибок (пустой — валиден).</returns>
    public static IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var rewardIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            AchievementDefinition definition = Definitions[i];
            definition.Validate(errors);
            if (!definition.IsOptional)
            {
                errors.Add($"Ачивка Аттракторов {definition.Id} должна быть необязательной (IsOptional=true).");
            }

            if (!ids.Add(definition.Id))
            {
                errors.Add($"Дубликат id ачивки Аттракторов: {definition.Id}.");
            }

            if (!rewardIds.Add(definition.Reward.Id))
            {
                errors.Add($"Дубликат награды ачивки Аттракторов: {definition.Reward.Id}.");
            }
        }

        return errors;
    }

    private static long CountVisited(AttractorSaveState state)
    {
        if (state.VisitedIndices is null)
        {
            return 0;
        }

        var seen = new HashSet<int>();
        for (int i = 0; i < state.VisitedIndices.Count; i++)
        {
            int raw = state.VisitedIndices[i];
            int signed = raw > 0 ? -raw : raw;
            if (AttractorIndex.TryFromSigned(signed, out _))
            {
                seen.Add(signed);
            }
        }

        return seen.Count;
    }

    private static long DeepestOrdinal(AttractorSaveState state)
    {
        int deepest = 0;
        if (state.DeepestDepth < 0)
        {
            deepest = Math.Min(deepest, state.DeepestDepth);
        }

        if (state.VisitedIndices is not null)
        {
            for (int i = 0; i < state.VisitedIndices.Count; i++)
            {
                int raw = state.VisitedIndices[i];
                int signed = raw > 0 ? -raw : raw;
                if (AttractorIndex.TryFromSigned(signed, out _) && signed < deepest)
                {
                    deepest = signed;
                }
            }
        }

        if (state.Records is not null)
        {
            for (int i = 0; i < state.Records.Count; i++)
            {
                AttractorRecordData? record = state.Records[i];
                if (record is not null && record.BestDepth < 0)
                {
                    deepest = Math.Min(deepest, record.BestDepth);
                }
            }
        }

        return deepest < 0 ? -deepest : 0;
    }

    private static long FastestRecordSeconds(AttractorSaveState state, long threshold)
    {
        double best = double.PositiveInfinity;
        if (state.Records is not null)
        {
            for (int i = 0; i < state.Records.Count; i++)
            {
                AttractorRecordData? record = state.Records[i];
                if (record is not null && record.BestTimeSeconds > 0.0 && record.BestTimeSeconds < best)
                {
                    best = record.BestTimeSeconds;
                }
            }
        }

        if (double.IsPositiveInfinity(best) || best > threshold)
        {
            return 0;
        }

        return (long)Math.Ceiling(best);
    }

    private static long CountAnomalies(AttractorSaveState state)
    {
        if (state.DiscoveredAnomalyIds is null)
        {
            return 0;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < state.DiscoveredAnomalyIds.Count; i++)
        {
            AttractorAnomalyDefinition? definition = AttractorAnomalyCatalog.Find(state.DiscoveredAnomalyIds[i]);
            if (definition is not null)
            {
                seen.Add(definition.Id);
            }
        }

        return seen.Count;
    }

    private static bool AnyRecord(AttractorSaveState state, Func<AttractorRecordData, bool> predicate)
    {
        if (state.Records is null)
        {
            return false;
        }

        for (int i = 0; i < state.Records.Count; i++)
        {
            AttractorRecordData? record = state.Records[i];
            if (record is not null && predicate(record))
            {
                return true;
            }
        }

        return false;
    }

    private static AchievementDefinition[] Build()
    {
        return new[]
        {
            Def("attr_first_negative", "Первый шаг в минус",
                "Вы вошли в Аттрактор −1. Архитектор сделал вид, что так и было задумано, а датчики — что они это предвидели.",
                AchievementTier.Bronze, "−", RecordReward("record_attr_first", "Первый минус", "Запись в журнале: первое посещение Аттрактора."),
                "Посетить 1 Аттрактор"),
            Def("attr_depth_100", "Глубина −100",
                "Сотня инвертированных галактик за спиной. В креативе это выглядит как сломанный телевизор, в хардкоре — как образ жизни.",
                AchievementTier.Gold, "▼", FrameReward("frame_attr_depth", "Рамка минус-глубины", "Тёмная рамка с инвертированной спиралью."),
                "Достичь глубины −100"),
            Def("attr_depth_256", "−256: Наизнанку",
                "Последний Аттрактор. Дальше минус заканчивается, и остаётся только то, что вы принесли с собой.",
                AchievementTier.Legendary, "✦", TitleReward("title_attr_minus", "Хозяин минус-пространства", "Титул для дошедшего до −256."),
                "Достичь глубины −256"),
            Def("attr_no_death", "Без единой смерти",
                "Хардкорный заход в Аттрактор закрыт без смертей. Спидраннеры называют это «повезло», Архитектор — «проверено».",
                AchievementTier.Silver, "◇", RecordReward("record_attr_nodeath", "Чистый минус", "Запись в журнале: заход в Аттрактор без смертей."),
                "Закрыть Аттрактор без смертей"),
            Def("attr_speedrun", "Спидран в минус",
                "Заход в Аттрактор быстрее двух минут. Никто не спрашивает, как именно вы прошли сквозь воронку.",
                AchievementTier.Gold, "»", FrameReward("frame_attr_speed", "Рамка спидраннера", "Рамка с глитч-полосами для тех, кто не тормозит."),
                "Закрыть Аттрактор быстрее 120 с"),
            Def("attr_anomalies_10", "Коллекционер жести",
                "Открыто десять типов гравитационных аномалий. Ещё немного — и вы начнёте здороваться с воронками по имени.",
                AchievementTier.Silver, "✶", RecordReward("record_attr_anomalies", "Десять жестей", "Запись в журнале: десять открытых типов аномалий."),
                "Открыть 10 типов аномалий"),
            Def("attr_expedition_16", "Экспедиция в минус",
                "Шестнадцать Аттракторов. Это уже не любопытство, а маршрут, который стоит нанести на карту.",
                AchievementTier.Silver, "➤", TitleReward("title_attr_expedition", "Минус-экспедитор", "Титул для посетившего шестнадцать Аттракторов."),
                "Посетить 16 Аттракторов"),
            Def("attr_loot_5000", "Лут из-под горизонта",
                "Пять тысяч кредитов, вынесенных из Аттракторов. Гравитация не в восторге, бухгалтерия — тоже.",
                AchievementTier.Bronze, "¤", RecordReward("record_attr_loot", "Добыча из минуса", "Запись в журнале: 5000 кредитов лута из Аттракторов."),
                "Собрать 5000 кр. лута в Аттракторах"),
        };
    }

    private static AttractorAchievementRule[] BuildRules()
    {
        return new[]
        {
            new AttractorAchievementRule("attr_first_negative", AttractorAchievementCondition.VisitedCount, 1),
            new AttractorAchievementRule("attr_depth_100", AttractorAchievementCondition.DeepestDepth, 100),
            new AttractorAchievementRule("attr_depth_256", AttractorAchievementCondition.DeepestDepth, 256),
            new AttractorAchievementRule("attr_no_death", AttractorAchievementCondition.NoDeathClear, 1),
            new AttractorAchievementRule("attr_speedrun", AttractorAchievementCondition.SpeedrunSeconds, 120),
            new AttractorAchievementRule("attr_anomalies_10", AttractorAchievementCondition.AnomaliesDiscovered, 10),
            new AttractorAchievementRule("attr_expedition_16", AttractorAchievementCondition.VisitedCount, 16),
            new AttractorAchievementRule("attr_loot_5000", AttractorAchievementCondition.TotalLootCredits, 5000),
        };
    }

    private static AchievementDefinition Def(
        string id,
        string title,
        string description,
        AchievementTier tier,
        string glyph,
        AchievementReward reward,
        string criterion)
        => new(
            id,
            title,
            description,
            tier,
            glyph,
            AchievementCategory.Exploration,
            false,
            new[] { new AchievementClause(AchievementScope.Lifetime, AchievementMetric.CuriositiesDiscovered, AchievementComparison.AtLeast, 1) },
            reward,
            criterion,
            IsOptional: true);

    private static AchievementReward TitleReward(string id, string title, string description)
        => new(RewardKind.Title, id, title, description);

    private static AchievementReward FrameReward(string id, string title, string description)
        => new(RewardKind.Frame, id, title, description);

    private static AchievementReward RecordReward(string id, string title, string description)
        => new(RewardKind.Record, id, title, description);
}
