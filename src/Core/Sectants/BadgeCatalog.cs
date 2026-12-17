using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Определение знака отличия из каталога.</summary>
public sealed class BadgeDefinition
{
    /// <summary>Уникальный идентификатор знака.</summary>
    public required string Id { get; init; }

    /// <summary>Название знака для профиля и доски почёта.</summary>
    public required string Name { get; init; }

    /// <summary>Лорное описание условия и награды.</summary>
    public required string Description { get; init; }

    /// <summary>Символьный глиф без ассетов.</summary>
    public required string Glyph { get; init; }

    /// <summary>Раздел каталога.</summary>
    public BadgeCategory Category { get; init; }

    /// <summary>Максимальная степень: 5 для обычных, 1 для особых.</summary>
    public int MaxDegree { get; init; } = 5;

    /// <summary>Особый знак с единственной степенью.</summary>
    public bool IsExceptional => MaxDegree == 1;

    /// <summary>Баллы отличия за каждую степень (индекс 0 — первая степень).</summary>
    public required int[] DegreePoints { get; init; }

    /// <summary>Связанное достижение из <c>DarkSpace.Core.Rewards</c> как данные или <see langword="null"/>.</summary>
    public string? LinkedAchievementId { get; init; }

    /// <summary>Текст награды/отметки для UI.</summary>
    public required string RewardText { get; init; }

    /// <summary>Возвращает баллы за указанную степень (1-based).</summary>
    /// <param name="degree">Степень от 1 до <see cref="MaxDegree"/>.</param>
    public int PointsForDegree(int degree)
    {
        if (degree < 1 || degree > MaxDegree || DegreePoints.Length == 0)
        {
            return 0;
        }

        int index = degree - 1;
        return index < DegreePoints.Length ? DegreePoints[index] : DegreePoints[^1];
    }
}

/// <summary>
/// Каталог знаков отличия: 5 степеней у обычных и одна у особых
/// («Шулер», «Игра с огнём», «Искоренение зла», «Капитан»).
/// </summary>
public static class BadgeCatalog
{
    /// <summary>Идентификатор знака «Шулер».</summary>
    public const string SharperBadgeId = "badge_sharper";

    /// <summary>Идентификатор знака «Игра с огнём».</summary>
    public const string PlayingWithFireBadgeId = "badge_playing_with_fire";

    /// <summary>Идентификатор знака «Искоренение зла».</summary>
    public const string EradicationBadgeId = "badge_eradication";

    /// <summary>Идентификатор знака «Капитан».</summary>
    public const string CaptainBadgeId = "badge_captain";

    /// <summary>Обычное число степеней знака.</summary>
    public const int DegreesPerBadge = 5;

    private static readonly int[] StandardPoints = { 10, 20, 35, 55, 80 };
    private static readonly int[] ExceptionalPoints = { 50 };

    private static readonly BadgeDefinition[] Definitions =
    {
        new()
        {
            Id = "badge_warlord",
            Name = "Разжигатель войны",
            Description = "За объявленные войны и разрушенные переговоры.",
            Glyph = "⚔",
            Category = BadgeCategory.Wars,
            DegreePoints = StandardPoints,
            RewardText = "Отметка в профиле: «Разжигатель войны».",
        },
        new()
        {
            Id = "badge_peacemaker",
            Name = "Миротворец",
            Description = "За заключённые союзы и погашенные конфликты.",
            Glyph = "✶",
            Category = BadgeCategory.Alliances,
            DegreePoints = StandardPoints,
            RewardText = "Отметка в профиле: «Миротворец».",
        },
        new()
        {
            Id = "badge_pathfinder",
            Name = "Первооткрыватель",
            Description = "За открытие диковинок и неизведанных миров.",
            Glyph = "◇",
            Category = BadgeCategory.Discoveries,
            DegreePoints = StandardPoints,
            LinkedAchievementId = "explore_curiosities_5",
            RewardText = "Отметка в профиле: «Первооткрыватель».",
        },
        new()
        {
            Id = "badge_merchant",
            Name = "Купец",
            Description = "За закрытые торговые сделки и прибыль.",
            Glyph = "₡",
            Category = BadgeCategory.Trade,
            DegreePoints = StandardPoints,
            LinkedAchievementId = "trade_first_profit",
            RewardText = "Отметка в профиле: «Купец».",
        },
        new()
        {
            Id = "badge_collector",
            Name = "Коллекционер",
            Description = "За найденные и сохранённые артефакты.",
            Glyph = "⚱",
            Category = BadgeCategory.Artifacts,
            DegreePoints = StandardPoints,
            LinkedAchievementId = "explore_first_curiosity",
            RewardText = "Отметка в профиле: «Коллекционер».",
        },
        new()
        {
            Id = "badge_pirate_hunter",
            Name = "Гроза пиратов",
            Description = "За победы над пиратскими флотами.",
            Glyph = "☄",
            Category = BadgeCategory.Combat,
            DegreePoints = StandardPoints,
            LinkedAchievementId = "combat_wins_10",
            RewardText = "Отметка в профиле: «Гроза пиратов».",
        },
        new()
        {
            Id = "badge_cartographer",
            Name = "Картограф",
            Description = "За исследование планет и систем.",
            Glyph = "⌖",
            Category = BadgeCategory.Exploration,
            DegreePoints = StandardPoints,
            LinkedAchievementId = "explore_planets_10",
            RewardText = "Отметка в профиле: «Картограф».",
        },
        new()
        {
            Id = "badge_legend",
            Name = "Легенда сектора",
            Description = "За выдающуюся репутацию и долгую службу.",
            Glyph = "★",
            Category = BadgeCategory.Reputation,
            DegreePoints = StandardPoints,
            LinkedAchievementId = "contract_hundred",
            RewardText = "Отметка в профиле: «Легенда сектора».",
        },
        new()
        {
            Id = "badge_smuggler",
            Name = "Контрабандист",
            Description = "За контрабандные рейсы и чёрные рынки.",
            Glyph = "◈",
            Category = BadgeCategory.Trade,
            DegreePoints = StandardPoints,
            RewardText = "Отметка в профиле: «Контрабандист».",
        },
        new()
        {
            Id = "badge_archaeologist",
            Name = "Археолог",
            Description = "За раскопки, кражи и спасение древностей.",
            Glyph = "⛏",
            Category = BadgeCategory.Artifacts,
            DegreePoints = StandardPoints,
            RewardText = "Отметка в профиле: «Археолог».",
        },
        new()
        {
            Id = "badge_duelist",
            Name = "Дуэлянт",
            Description = "За личные победы в стычках и дуэлях.",
            Glyph = "✕",
            Category = BadgeCategory.Combat,
            DegreePoints = StandardPoints,
            RewardText = "Отметка в профиле: «Дуэлянт».",
        },
        new()
        {
            Id = SharperBadgeId,
            Name = "Шулер",
            Description = "Особый знак за подлог, запрещённую уловку или обман системы.",
            Glyph = "♠",
            Category = BadgeCategory.Special,
            MaxDegree = 1,
            DegreePoints = ExceptionalPoints,
            RewardText = "Особая отметка: «Шулер».",
        },
        new()
        {
            Id = PlayingWithFireBadgeId,
            Name = "Игра с огнём",
            Description = "Особый знак за союз с Империей Сектантов.",
            Glyph = "♨",
            Category = BadgeCategory.Special,
            MaxDegree = 1,
            DegreePoints = ExceptionalPoints,
            RewardText = "Особая отметка: «Игра с огнём».",
        },
        new()
        {
            Id = EradicationBadgeId,
            Name = "Искоренение зла",
            Description = "Особый знак за уничтожение Империи Сектантов.",
            Glyph = "†",
            Category = BadgeCategory.Special,
            MaxDegree = 1,
            DegreePoints = ExceptionalPoints,
            RewardText = "Особая отметка: «Искоренение зла».",
        },
        new()
        {
            Id = CaptainBadgeId,
            Name = "Капитан",
            Description = "Особый знак за признание капитаном дальнего рейса.",
            Glyph = "⚓",
            Category = BadgeCategory.Special,
            MaxDegree = 1,
            DegreePoints = ExceptionalPoints,
            RewardText = "Особая отметка: «Капитан».",
        },
    };

    private static readonly Dictionary<string, BadgeDefinition> ById = BuildIndex();

    /// <summary>Все знаки каталога в детерминированном порядке.</summary>
    public static IReadOnlyList<BadgeDefinition> All { get; } = Array.AsReadOnly(Definitions);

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

    /// <summary>Число особых знаков с одной степенью.</summary>
    public static int ExceptionalCount => Count - StandardCount;

    /// <summary>Находит знак по идентификатору; возвращает <see langword="null"/> для неизвестного.</summary>
    public static BadgeDefinition? Find(string? id)
        => string.IsNullOrEmpty(id) ? null : ById.TryGetValue(id, out BadgeDefinition? def) ? def : null;

    /// <summary>Возвращает знак по идентификатору или бросает исключение.</summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если знак не найден.</exception>
    public static BadgeDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Find(id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "Неизвестный знак отличия.");
    }

    /// <summary>Возвращает знак, соответствующий событию, или <see langword="null"/>.</summary>
    public static BadgeDefinition? ForEvent(BadgeEventKind kind)
    {
        string? id = kind switch
        {
            BadgeEventKind.WarDeclared => "badge_warlord",
            BadgeEventKind.AllianceFormed => "badge_peacemaker",
            BadgeEventKind.DiscoveryMade => "badge_pathfinder",
            BadgeEventKind.TradeDeal => "badge_merchant",
            BadgeEventKind.ArtifactFound => "badge_collector",
            BadgeEventKind.CombatWon => "badge_pirate_hunter",
            BadgeEventKind.PlanetExplored => "badge_cartographer",
            BadgeEventKind.ReputationMilestone => "badge_legend",
            BadgeEventKind.SectantEradicated => EradicationBadgeId,
            BadgeEventKind.SectantAllied => PlayingWithFireBadgeId,
            BadgeEventKind.PirateDefeated => "badge_pirate_hunter",
            BadgeEventKind.CheatUsed => SharperBadgeId,
            BadgeEventKind.CaptainPromotion => CaptainBadgeId,
            _ => null,
        };

        return Find(id);
    }

    /// <summary>Проверяет каталог на дубликаты, пустые поля и корректные степени.</summary>
    /// <param name="error">Описание первой найденной проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var glyphs = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            BadgeDefinition def = Definitions[i];
            if (string.IsNullOrWhiteSpace(def.Id))
            {
                error = "Пустой идентификатор знака.";
                return false;
            }

            if (!ids.Add(def.Id))
            {
                error = $"Дубликат идентификатора знака: {def.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Name) || string.IsNullOrWhiteSpace(def.Description))
            {
                error = $"Пустое название/описание знака: {def.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Glyph) || !glyphs.Add(def.Glyph))
            {
                error = $"Пустой или повторный глиф знака: {def.Id}.";
                return false;
            }

            if (!Enum.IsDefined(def.Category))
            {
                error = $"Неизвестный раздел знака: {def.Id}.";
                return false;
            }

            if (def.MaxDegree != 1 && def.MaxDegree != DegreesPerBadge)
            {
                error = $"Недопустимое число степеней знака: {def.Id}.";
                return false;
            }

            if (def.DegreePoints.Length == 0 || def.DegreePoints.Length != def.MaxDegree)
            {
                error = $"Неверное число цен степеней знака: {def.Id}.";
                return false;
            }

            for (int d = 0; d < def.DegreePoints.Length; d++)
            {
                if (def.DegreePoints[d] <= 0)
                {
                    error = $"Неположительные баллы степени знака: {def.Id}.";
                    return false;
                }
            }
        }

        error = null;
        return true;
    }

    private static Dictionary<string, BadgeDefinition> BuildIndex()
    {
        var index = new Dictionary<string, BadgeDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Id] = Definitions[i];
        }

        return index;
    }
}