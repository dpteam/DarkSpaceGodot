using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Ranks;

/// <summary>Определение знака отличия из каталога Phase 1.</summary>
public sealed class RankBadgeDefinition
{
    /// <summary>Уникальный идентификатор знака.</summary>
    public required string Id { get; init; }

    /// <summary>Название знака для профиля, паузы и доски почёта.</summary>
    public required string Name { get; init; }

    /// <summary>Лорное описание знака.</summary>
    public required string Description { get; init; }

    /// <summary>Символьный глиф без ассетов.</summary>
    public required string Glyph { get; init; }

    /// <summary>Раздел каталога.</summary>
    public RankBadgeCategory Category { get; init; }

    /// <summary>Событие, продвигающее степень знака.</summary>
    public RankEventKind EventKind { get; init; }

    /// <summary>Пороги счётчика события для каждой степени (строго возрастают).</summary>
    public required long[] Thresholds { get; init; }

    /// <summary>Баллы отличия за каждую степень (индекс 0 — первая степень).</summary>
    public required int[] Points { get; init; }

    /// <summary>Идентификатор знака-пререквизита или <see langword="null"/>.</summary>
    public string? PrerequisiteBadgeId { get; init; }

    /// <summary>Минимальная степень пререквизита (0, если пререквизита нет).</summary>
    public int PrerequisiteMinDegree { get; init; }

    /// <summary>Связанное достижение из каталога наград как данные или <see langword="null"/>.</summary>
    public string? LinkedAchievementId { get; init; }

    /// <summary>Текст косметической награды/отметки для UI.</summary>
    public required string RewardText { get; init; }

    /// <summary>Максимальная степень: 5 для обычных знаков, 1 для особых.</summary>
    public int MaxDegree => Thresholds.Length;

    /// <summary>Особый знак с единственной степенью.</summary>
    public bool IsExceptional => MaxDegree == RankLimits.ExceptionalDegrees;

    /// <summary>Идентификатор титула, открываемого на максимальной степени.</summary>
    public string TitleId => RankRewardCatalog.BadgeTitleId(Id);

    /// <summary>Возвращает баллы за указанную степень (1-based).</summary>
    /// <param name="degree">Степень от 1 до <see cref="MaxDegree"/>; иначе 0.</param>
    public int PointsForDegree(int degree)
    {
        if (degree < 1 || degree > MaxDegree || Points.Length == 0)
        {
            return 0;
        }

        return Points[degree - 1];
    }

    /// <summary>Возвращает порог счётчика для указанной степени (1-based).</summary>
    /// <param name="degree">Степень от 1 до <see cref="MaxDegree"/>; иначе 0.</param>
    public long ThresholdForDegree(int degree)
    {
        if (degree < 1 || degree > MaxDegree || Thresholds.Length == 0)
        {
            return 0L;
        }

        return Thresholds[degree - 1];
    }

    /// <summary>Вычисляет максимальную степень, достижимую при данном счётчике события.</summary>
    /// <param name="counter">Накопленный счётчик события.</param>
    public int DegreeForCounter(long counter)
    {
        if (counter <= 0 || Thresholds.Length == 0)
        {
            return 0;
        }

        int degree = 0;
        for (int i = 0; i < Thresholds.Length; i++)
        {
            if (counter >= Thresholds[i])
            {
                degree = i + 1;
            }
            else
            {
                break;
            }
        }

        return degree;
    }
}

/// <summary>
/// Каталог знаков отличия Phase 1: 27 обычных знаков с пятью степенями и 4 особых
/// («Шулер», «Игра с огнём», «Искоренение зла», «Капитан») с единственной степенью.
/// </summary>
/// <remarks>
/// <para>
/// Знаки покрывают войны, союзы, открытия, торговлю, исследование, бой, религию, кооперацию,
/// Аттракторы и мегастанции. Каждый знак привязан к одному событию, имеет возрастающие пороги
/// степеней, баллы отличия и, при необходимости, пререквизит (другой знак с минимальной степенью).
/// </para>
/// <para>
/// Каталог — чистые данные: без движка, ассетов, случайности и системных часов. Порядок
/// определений детерминирован и используется как порядок обхода при выдаче степеней.
/// </para>
/// </remarks>
public static class RankBadgeCatalog
{
    /// <summary>Версия контента каталога.</summary>
    public const int ContentVersion = RankSeeds.ContentVersion;

    /// <summary>Число степеней обычного знака.</summary>
    public const int DegreesPerBadge = RankLimits.StandardDegrees;

    /// <summary>Минимальное число обычных знаков.</summary>
    public const int MinimumStandardBadges = RankLimits.MinimumStandardBadges;

    /// <summary>Идентификатор особого знака «Шулер».</summary>
    public const string SharperBadgeId = "rank_sharper";

    /// <summary>Идентификатор особого знака «Игра с огнём».</summary>
    public const string PlayingWithFireBadgeId = "rank_playing_with_fire";

    /// <summary>Идентификатор особого знака «Искоренение зла».</summary>
    public const string EradicationBadgeId = "rank_eradication";

    /// <summary>Идентификатор особого знака «Капитан».</summary>
    public const string CaptainBadgeId = "rank_captain";

    private static readonly int[] StandardPoints = { 10, 20, 35, 55, 80 };
    private static readonly int[] ExceptionalPoints = { 50 };

    private static readonly RankBadgeDefinition[] Definitions =
    {
        new()
        {
            Id = "rank_warlord",
            Name = "Разжигатель войны",
            Description = "За развязанные войны и разрушенные переговоры.",
            Glyph = "⚔",
            Category = RankBadgeCategory.Wars,
            EventKind = RankEventKind.WarDeclared,
            Thresholds = new long[] { 1, 3, 7, 15, 30 },
            Points = StandardPoints,
            RewardText = "Титул «Разжигатель войны» на 5-й степени.",
        },
        new()
        {
            Id = "rank_war_hero",
            Name = "Триумфатор",
            Description = "За победы в развязанных войнах.",
            Glyph = "♜",
            Category = RankBadgeCategory.Wars,
            EventKind = RankEventKind.WarWon,
            Thresholds = new long[] { 1, 2, 5, 10, 20 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_warlord",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Триумфатор» на 5-й степени.",
        },
        new()
        {
            Id = "rank_peacemaker",
            Name = "Миротворец",
            Description = "За заключённые союзы и погашенные конфликты.",
            Glyph = "✶",
            Category = RankBadgeCategory.Alliances,
            EventKind = RankEventKind.AllianceFormed,
            Thresholds = new long[] { 1, 2, 4, 8, 15 },
            Points = StandardPoints,
            RewardText = "Титул «Миротворец» на 5-й степени.",
        },
        new()
        {
            Id = "rank_envoy",
            Name = "Посол доброй воли",
            Description = "За соблюдённые договоры и союзные обязательства.",
            Glyph = "☮",
            Category = RankBadgeCategory.Alliances,
            EventKind = RankEventKind.TreatyHonored,
            Thresholds = new long[] { 1, 3, 6, 12, 25 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_peacemaker",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Посол доброй воли» на 5-й степени.",
        },
        new()
        {
            Id = "rank_pathfinder",
            Name = "Первооткрыватель",
            Description = "За сделанные открытия и неизведанные миры.",
            Glyph = "◇",
            Category = RankBadgeCategory.Discoveries,
            EventKind = RankEventKind.DiscoveryMade,
            Thresholds = new long[] { 1, 3, 8, 18, 40 },
            Points = StandardPoints,
            LinkedAchievementId = "explore_curiosities_5",
            RewardText = "Титул «Первооткрыватель» на 5-й степени.",
        },
        new()
        {
            Id = "rank_curio_hunter",
            Name = "Охотник за диковинками",
            Description = "За найденные диковинки космоса.",
            Glyph = "✧",
            Category = RankBadgeCategory.Discoveries,
            EventKind = RankEventKind.CurioDiscovered,
            Thresholds = new long[] { 1, 2, 5, 10, 25 },
            Points = StandardPoints,
            LinkedAchievementId = "explore_first_curiosity",
            RewardText = "Титул «Охотник за диковинками» на 5-й степени.",
        },
        new()
        {
            Id = "rank_relic_seeker",
            Name = "Кладоискатель",
            Description = "За найденные и спасённые артефакты.",
            Glyph = "⚱",
            Category = RankBadgeCategory.Discoveries,
            EventKind = RankEventKind.ArtifactRecovered,
            Thresholds = new long[] { 1, 2, 4, 8, 16 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_pathfinder",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Кладоискатель» на 5-й степени.",
        },
        new()
        {
            Id = "rank_merchant",
            Name = "Купец",
            Description = "За закрытые торговые сделки.",
            Glyph = "₡",
            Category = RankBadgeCategory.Trade,
            EventKind = RankEventKind.TradeDealClosed,
            Thresholds = new long[] { 1, 5, 15, 40, 100 },
            Points = StandardPoints,
            LinkedAchievementId = "trade_first_profit",
            RewardText = "Титул «Купец» на 5-й степени.",
        },
        new()
        {
            Id = "rank_tycoon",
            Name = "Магнат",
            Description = "За торговую прибыль в кредитах.",
            Glyph = "◈",
            Category = RankBadgeCategory.Trade,
            EventKind = RankEventKind.TradeProfitEarned,
            Thresholds = new long[] { 1_000, 10_000, 50_000, 200_000, 1_000_000 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_merchant",
            PrerequisiteMinDegree = 2,
            RewardText = "Титул «Магнат» на 5-й степени.",
        },
        new()
        {
            Id = "rank_smuggler",
            Name = "Контрабандист",
            Description = "За контрабандные рейсы и чёрные рынки.",
            Glyph = "☠",
            Category = RankBadgeCategory.Trade,
            EventKind = RankEventKind.ContrabandRun,
            Thresholds = new long[] { 1, 3, 8, 18, 40 },
            Points = StandardPoints,
            RewardText = "Титул «Контрабандист» на 5-й степени.",
        },
        new()
        {
            Id = "rank_cartographer",
            Name = "Картограф",
            Description = "За нанесённые на карту планеты.",
            Glyph = "⌖",
            Category = RankBadgeCategory.Exploration,
            EventKind = RankEventKind.PlanetCharted,
            Thresholds = new long[] { 1, 5, 15, 35, 80 },
            Points = StandardPoints,
            LinkedAchievementId = "explore_planets_10",
            RewardText = "Титул «Картограф» на 5-й степени.",
        },
        new()
        {
            Id = "rank_star_wanderer",
            Name = "Звёздный странник",
            Description = "За посещённые звёздные системы.",
            Glyph = "✦",
            Category = RankBadgeCategory.Exploration,
            EventKind = RankEventKind.SystemVisited,
            Thresholds = new long[] { 3, 10, 30, 75, 150 },
            Points = StandardPoints,
            RewardText = "Титул «Звёздный странник» на 5-й степени.",
        },
        new()
        {
            Id = "rank_surveyor",
            Name = "Геодезист",
            Description = "За посадки на планеты и полевые съёмки.",
            Glyph = "⚑",
            Category = RankBadgeCategory.Exploration,
            EventKind = RankEventKind.PlanetLanded,
            Thresholds = new long[] { 1, 5, 20, 50, 120 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_cartographer",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Геодезист» на 5-й степени.",
        },
        new()
        {
            Id = "rank_pirate_hunter",
            Name = "Гроза пиратов",
            Description = "За побеждённых пиратов и очищенные трассы.",
            Glyph = "✹",
            Category = RankBadgeCategory.Combat,
            EventKind = RankEventKind.PirateDefeated,
            Thresholds = new long[] { 1, 5, 15, 40, 100 },
            Points = StandardPoints,
            LinkedAchievementId = "combat_wins_10",
            RewardText = "Титул «Гроза пиратов» на 5-й степени.",
        },
        new()
        {
            Id = "rank_duelist",
            Name = "Дуэлянт",
            Description = "За личные победы в стычках и дуэлях.",
            Glyph = "✕",
            Category = RankBadgeCategory.Combat,
            EventKind = RankEventKind.DuelWon,
            Thresholds = new long[] { 1, 3, 10, 25, 60 },
            Points = StandardPoints,
            RewardText = "Титул «Дуэлянт» на 5-й степени.",
        },
        new()
        {
            Id = "rank_battle_veteran",
            Name = "Ветеран боя",
            Description = "За выигранные бои и долгую службу под огнём.",
            Glyph = "✖",
            Category = RankBadgeCategory.Combat,
            EventKind = RankEventKind.BattleWon,
            Thresholds = new long[] { 1, 5, 20, 60, 150 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_pirate_hunter",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Ветеран боя» на 5-й степени.",
        },
        new()
        {
            Id = "rank_pilgrim",
            Name = "Паломник",
            Description = "За совершённые паломничества к святыням.",
            Glyph = "⚜",
            Category = RankBadgeCategory.Religion,
            EventKind = RankEventKind.PilgrimageMade,
            Thresholds = new long[] { 1, 2, 5, 10, 20 },
            Points = StandardPoints,
            RewardText = "Титул «Паломник» на 5-й степени.",
        },
        new()
        {
            Id = "rank_ritual_keeper",
            Name = "Хранитель обрядов",
            Description = "За проведённые обряды и службы.",
            Glyph = "⛪",
            Category = RankBadgeCategory.Religion,
            EventKind = RankEventKind.RitualPerformed,
            Thresholds = new long[] { 1, 5, 15, 40, 90 },
            Points = StandardPoints,
            RewardText = "Титул «Хранитель обрядов» на 5-й степени.",
        },
        new()
        {
            Id = "rank_missionary",
            Name = "Миссионер",
            Description = "За обращённых верующих и новые общины.",
            Glyph = "♰",
            Category = RankBadgeCategory.Religion,
            EventKind = RankEventKind.ConvertMade,
            Thresholds = new long[] { 1, 3, 8, 20, 50 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_pilgrim",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Миссионер» на 5-й степени.",
        },
        new()
        {
            Id = "rank_brother_in_arms",
            Name = "Брат по оружию",
            Description = "За помощь напарникам в общем бою и рейсе.",
            Glyph = "⚒",
            Category = RankBadgeCategory.Coop,
            EventKind = RankEventKind.CoopAssistGiven,
            Thresholds = new long[] { 1, 4, 12, 30, 70 },
            Points = StandardPoints,
            RewardText = "Титул «Брат по оружию» на 5-й степени.",
        },
        new()
        {
            Id = "rank_squad_ace",
            Name = "Надёжный напарник",
            Description = "За завершённые совместные задания.",
            Glyph = "✪",
            Category = RankBadgeCategory.Coop,
            EventKind = RankEventKind.CoopMissionCompleted,
            Thresholds = new long[] { 1, 3, 10, 25, 60 },
            Points = StandardPoints,
            RewardText = "Титул «Надёжный напарник» на 5-й степени.",
        },
        new()
        {
            Id = "rank_guardian_angel",
            Name = "Ангел-хранитель",
            Description = "За спасённых напарников в опасных ситуациях.",
            Glyph = "✚",
            Category = RankBadgeCategory.Coop,
            EventKind = RankEventKind.CoopRescueMade,
            Thresholds = new long[] { 1, 2, 6, 15, 35 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_brother_in_arms",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Ангел-хранитель» на 5-й степени.",
        },
        new()
        {
            Id = "rank_attractor_walker",
            Name = "Ходок по Аттракторам",
            Description = "За посещённые Аттракторы — инвертированные галактики.",
            Glyph = "◉",
            Category = RankBadgeCategory.Attractors,
            EventKind = RankEventKind.AttractorGalaxyVisited,
            Thresholds = new long[] { 1, 3, 8, 16, 32 },
            Points = StandardPoints,
            RewardText = "Титул «Ходок по Аттракторам» на 5-й степени.",
        },
        new()
        {
            Id = "rank_anomaly_seeker",
            Name = "Искатель аномалий",
            Description = "За найденные аномалии Аттракторов.",
            Glyph = "❖",
            Category = RankBadgeCategory.Attractors,
            EventKind = RankEventKind.AttractorAnomalyFound,
            Thresholds = new long[] { 1, 3, 8, 16, 32 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_attractor_walker",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Искатель аномалий» на 5-й степени.",
        },
        new()
        {
            Id = "rank_abyss_diver",
            Name = "Ныряльщик бездны",
            Description = "За глубокие заходы в Аттракторы.",
            Glyph = "▼",
            Category = RankBadgeCategory.Attractors,
            EventKind = RankEventKind.AttractorDeepCleared,
            Thresholds = new long[] { 1, 2, 5, 10, 20 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_attractor_walker",
            PrerequisiteMinDegree = 2,
            RewardText = "Титул «Ныряльщик бездны» на 5-й степени.",
        },
        new()
        {
            Id = "rank_mega_docker",
            Name = "Гость мегастанций",
            Description = "За стыковки с мегастанциями и их палубами.",
            Glyph = "⛴",
            Category = RankBadgeCategory.MegaStations,
            EventKind = RankEventKind.MegaStationDocked,
            Thresholds = new long[] { 1, 3, 8, 18, 40 },
            Points = StandardPoints,
            RewardText = "Титул «Гость мегастанций» на 5-й степени.",
        },
        new()
        {
            Id = "rank_mega_pathfinder",
            Name = "Хранитель тайн мегастанций",
            Description = "За найденные тайные комнаты и секреты мегастанций.",
            Glyph = "⌂",
            Category = RankBadgeCategory.MegaStations,
            EventKind = RankEventKind.MegaStationSecretFound,
            Thresholds = new long[] { 1, 2, 5, 10, 20 },
            Points = StandardPoints,
            PrerequisiteBadgeId = "rank_mega_docker",
            PrerequisiteMinDegree = 1,
            RewardText = "Титул «Хранитель тайн мегастанций» на 5-й степени.",
        },
        new()
        {
            Id = SharperBadgeId,
            Name = "Шулер",
            Description = "Особый знак за подлог, запрещённую уловку или обман системы.",
            Glyph = "♠",
            Category = RankBadgeCategory.Special,
            EventKind = RankEventKind.SharperTrick,
            Thresholds = new long[] { 1 },
            Points = ExceptionalPoints,
            RewardText = "Особая отметка «Шулер».",
        },
        new()
        {
            Id = PlayingWithFireBadgeId,
            Name = "Игра с огнём",
            Description = "Особый знак за союз с Империей Сектантов.",
            Glyph = "♨",
            Category = RankBadgeCategory.Special,
            EventKind = RankEventKind.SectantAllied,
            Thresholds = new long[] { 1 },
            Points = ExceptionalPoints,
            RewardText = "Особая отметка «Игра с огнём».",
        },
        new()
        {
            Id = EradicationBadgeId,
            Name = "Искоренение зла",
            Description = "Особый знак за уничтожение Империи Сектантов.",
            Glyph = "†",
            Category = RankBadgeCategory.Special,
            EventKind = RankEventKind.SectantEradicated,
            Thresholds = new long[] { 1 },
            Points = ExceptionalPoints,
            RewardText = "Особая отметка «Искоренение зла».",
        },
        new()
        {
            Id = CaptainBadgeId,
            Name = "Капитан",
            Description = "Особый знак за признание капитаном дальнего рейса.",
            Glyph = "⚓",
            Category = RankBadgeCategory.Special,
            EventKind = RankEventKind.CaptainPromoted,
            Thresholds = new long[] { 1 },
            Points = ExceptionalPoints,
            RewardText = "Особая отметка «Капитан».",
        },
    };

    private static readonly Dictionary<string, RankBadgeDefinition> ById = BuildIndex();
    private static readonly Dictionary<RankEventKind, RankBadgeDefinition> ByEvent = BuildEventIndex();
    private static readonly RankEventKind[] EventOrderValue = BuildEventOrder();

    /// <summary>Все знаки каталога в детерминированном порядке.</summary>
    public static IReadOnlyList<RankBadgeDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Число знаков в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Число обычных знаков с пятью степенями.</summary>
    public static int StandardCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Definitions.Length; i++)
            {
                if (!Definitions[i].IsExceptional)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число особых знаков с единственной степенью.</summary>
    public static int ExceptionalCount => Count - StandardCount;

    /// <summary>Все события каталога в порядке возрастания значения перечисления.</summary>
    public static IReadOnlyList<RankEventKind> EventOrder { get; } = Array.AsReadOnly(EventOrderValue);

    /// <summary>Число отслеживаемых событий (по одному на знак).</summary>
    public static int EventCount => EventOrderValue.Length;

    /// <summary>Находит знак по идентификатору; возвращает <see langword="null"/> для неизвестного.</summary>
    /// <param name="id">Идентификатор знака.</param>
    public static RankBadgeDefinition? Find(string? id)
        => string.IsNullOrEmpty(id)
            ? null
            : ById.TryGetValue(id, out RankBadgeDefinition? definition) ? definition : null;

    /// <summary>Возвращает знак по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор знака.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если знак не найден.</exception>
    public static RankBadgeDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Find(id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "Неизвестный знак отличия.");
    }

    /// <summary>Возвращает знак, соответствующий событию, или <see langword="null"/>.</summary>
    /// <param name="kind">Событие.</param>
    public static RankBadgeDefinition? ForEvent(RankEventKind kind)
        => ByEvent.TryGetValue(kind, out RankBadgeDefinition? definition) ? definition : null;

    /// <summary>Проверяет каталог: дубликаты, степени, пороги, баллы, пререквизиты и циклы.</summary>
    /// <param name="error">Описание первой найденной проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var glyphs = new HashSet<string>(StringComparer.Ordinal);
        var events = new HashSet<RankEventKind>();
        int standard = 0;
        int exceptional = 0;

        for (int i = 0; i < Definitions.Length; i++)
        {
            RankBadgeDefinition def = Definitions[i];
            if (string.IsNullOrWhiteSpace(def.Id) || !ids.Add(def.Id))
            {
                error = "Пустой или повторный идентификатор знака.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Name) || !names.Add(def.Name))
            {
                error = "Пустое или повторное название знака: " + def.Id + ".";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Description) || string.IsNullOrWhiteSpace(def.RewardText))
            {
                error = "Пустое описание или награда знака: " + def.Id + ".";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Glyph) || !glyphs.Add(def.Glyph))
            {
                error = "Пустой или повторный глиф знака: " + def.Id + ".";
                return false;
            }

            if (!Enum.IsDefined(def.Category))
            {
                error = "Неизвестный раздел знака: " + def.Id + ".";
                return false;
            }

            if (!Enum.IsDefined(def.EventKind) || def.EventKind == 0 || !events.Add(def.EventKind))
            {
                error = "Неизвестное или повторное событие знака: " + def.Id + ".";
                return false;
            }

            if (!RankEventKindHasBadge(def.EventKind))
            {
                error = "Событие знака не совпадает с определением: " + def.Id + ".";
                return false;
            }

            int maxDegree = def.Thresholds is null ? 0 : def.Thresholds.Length;
            bool exceptionalBadge = maxDegree == RankLimits.ExceptionalDegrees;
            bool standardBadge = maxDegree == RankLimits.StandardDegrees;
            if (!exceptionalBadge && !standardBadge)
            {
                error = "Недопустимое число степеней знака: " + def.Id + ".";
                return false;
            }

            if (exceptionalBadge)
            {
                exceptional++;
                if (def.Category != RankBadgeCategory.Special)
                {
                    error = "Особый знак должен быть в разделе Special: " + def.Id + ".";
                    return false;
                }
            }
            else
            {
                standard++;
                if (def.Category == RankBadgeCategory.Special)
                {
                    error = "Обычный знак не может быть в разделе Special: " + def.Id + ".";
                    return false;
                }
            }

            if (def.Points is null || def.Points.Length != maxDegree)
            {
                error = "Неверное число баллов степеней знака: " + def.Id + ".";
                return false;
            }

            for (int d = 0; d < maxDegree; d++)
            {
                if (def.Thresholds![d] <= 0 || (d > 0 && def.Thresholds[d] <= def.Thresholds[d - 1]))
                {
                    error = "Пороги степеней должны быть положительными и строго возрастать: " + def.Id + ".";
                    return false;
                }

                if (def.Points[d] <= 0 || (d > 0 && def.Points[d] <= def.Points[d - 1]))
                {
                    error = "Баллы степеней должны быть положительными и строго возрастать: " + def.Id + ".";
                    return false;
                }
            }
        }

        if (standard < MinimumStandardBadges || exceptional <= 0)
        {
            error = "Каталог должен содержать не менее 20 обычных знаков и хотя бы один особый.";
            return false;
        }

        int definedEventCount = 0;
        foreach (RankEventKind kind in Enum.GetValues<RankEventKind>())
        {
            if (Enum.IsDefined(kind) && kind != (RankEventKind)0)
            {
                definedEventCount++;
            }
        }

        if (events.Count != definedEventCount)
        {
            error = "Не все события перечисления покрыты знаками.";
            return false;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            RankBadgeDefinition def = Definitions[i];
            if (string.IsNullOrEmpty(def.PrerequisiteBadgeId))
            {
                if (def.PrerequisiteMinDegree != 0)
                {
                    error = "Минимальная степень пререквизита задана без пререквизита: " + def.Id + ".";
                    return false;
                }

                continue;
            }

            RankBadgeDefinition? prerequisite = Find(def.PrerequisiteBadgeId);
            if (prerequisite is null || ReferenceEquals(prerequisite, def))
            {
                error = "Неизвестный или собственный пререквизит знака: " + def.Id + ".";
                return false;
            }

            if (def.PrerequisiteMinDegree < 1 || def.PrerequisiteMinDegree > prerequisite.MaxDegree)
            {
                error = "Минимальная степень пререквизита вне диапазона: " + def.Id + ".";
                return false;
            }
        }

        if (HasPrerequisiteCycle(out string? cycleError))
        {
            error = cycleError;
            return false;
        }

        error = null;
        return true;
    }

    private static bool HasPrerequisiteCycle(out string? error)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Visit(Definitions[i], state))
            {
                error = "Циклическая зависимость пререквизитов знаков обнаружена у " + Definitions[i].Id + ".";
                return true;
            }
        }

        error = null;
        return false;
    }

    private static bool Visit(RankBadgeDefinition def, Dictionary<string, int> state)
    {
        if (state.TryGetValue(def.Id, out int current))
        {
            return current == 1;
        }

        state[def.Id] = 1;
        if (!string.IsNullOrEmpty(def.PrerequisiteBadgeId))
        {
            RankBadgeDefinition? prerequisite = Find(def.PrerequisiteBadgeId);
            if (prerequisite is not null && Visit(prerequisite, state))
            {
                return true;
            }
        }

        state[def.Id] = 2;
        return false;
    }

    private static bool RankEventKindHasBadge(RankEventKind kind)
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].EventKind == kind)
            {
                return true;
            }
        }

        return false;
    }

    private static Dictionary<string, RankBadgeDefinition> BuildIndex()
    {
        var index = new Dictionary<string, RankBadgeDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Id] = Definitions[i];
        }

        return index;
    }

    private static Dictionary<RankEventKind, RankBadgeDefinition> BuildEventIndex()
    {
        var index = new Dictionary<RankEventKind, RankBadgeDefinition>(Definitions.Length);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].EventKind] = Definitions[i];
        }

        return index;
    }

    private static RankEventKind[] BuildEventOrder()
    {
        var order = new RankEventKind[Definitions.Length];
        for (int i = 0; i < Definitions.Length; i++)
        {
            order[i] = Definitions[i].EventKind;
        }

        Array.Sort(order);
        return order;
    }
}
