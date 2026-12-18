using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Rewards;

/// <summary>Порядок сортировки строк доски почёта для экрана достижений.</summary>
public enum AchievementSortMode
{
    /// <summary>Порядок каталога (стабильный, по умолчанию).</summary>
    Catalog = 0,

    /// <summary>Сначала разблокированные, затем остальные (внутри — порядок каталога).</summary>
    UnlockedFirst = 1,

    /// <summary>Сначала ближайшие к открытию (по убыванию прогресса).</summary>
    Progress = 2,

    /// <summary>Сначала более высокие тиры (легендарка → бронза).</summary>
    Tier = 3,
}

/// <summary>
/// Группа вкладки экрана достижений: объединяет одну или несколько категорий и показывает
/// суммарный счётчик открытых/всего.
/// </summary>
/// <param name="Id">Стабильный идентификатор группы (для сохранений/тестов).</param>
/// <param name="Name">Название вкладки.</param>
/// <param name="Categories">Категории, входящие в группу.</param>
public sealed record AchievementCategoryGroup(
    string Id,
    string Name,
    IReadOnlyList<AchievementCategory> Categories)
{
    /// <summary>Входит ли категория в группу.</summary>
    /// <param name="category">Проверяемая категория.</param>
    public bool Contains(AchievementCategory category)
    {
        for (int i = 0; i < Categories.Count; i++)
        {
            if (Categories[i] == category)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Чистое форматирование и сортировка достижений для UI и тостов (детерминированно, инвариантная культура).
/// </summary>
/// <remarks>
/// Секретные достижения до разблокировки показываются как «???»: название, описание, условие и награда
/// скрываются, пока достижение не открыто. После разблокировки тексты доступны полностью.
/// </remarks>
public static class AchievementText
{
    private const string HiddenText = "???";

    private const string SecretDescription = "Секретная запись: откроется, когда придёт время.";

    private static readonly AchievementCategory[] CategoryOrder =
    {
        AchievementCategory.Main,
        AchievementCategory.Jokes,
        AchievementCategory.Hardcore,
        AchievementCategory.Trade,
        AchievementCategory.Exploration,
        AchievementCategory.Combat,
    };

    private static readonly AchievementCategoryGroup[] GroupOrder =
    {
        new("main", "Основные", new[] { AchievementCategory.Main }),
        new("jokes", "Рофлы", new[] { AchievementCategory.Jokes }),
        new("hardcore", "314ZD3C", new[] { AchievementCategory.Hardcore }),
        new("side", "Прочее", new[] { AchievementCategory.Trade, AchievementCategory.Exploration, AchievementCategory.Combat }),
    };

    /// <summary>Все категории каталога в порядке отображения (вкладок).</summary>
    public static IReadOnlyList<AchievementCategory> Categories => CategoryOrder;

    /// <summary>Группы вкладок экрана достижений: основные, рофлы, хардкор и побочные ветки.</summary>
    public static IReadOnlyList<AchievementCategoryGroup> Groups => GroupOrder;

    /// <summary>Русское название категории для вкладок и заголовков.</summary>
    /// <param name="category">Категория достижения.</param>
    public static string CategoryName(AchievementCategory category) => category switch
    {
        AchievementCategory.Main => "Основные",
        AchievementCategory.Jokes => "Рофлы",
        AchievementCategory.Hardcore => "314ZD3C",
        AchievementCategory.Trade => "Торговля",
        AchievementCategory.Exploration => "Исследования",
        AchievementCategory.Combat => "Бой",
        _ => "Прочее",
    };

    /// <summary>Короткое название категории для узкой вкладки PS1-экрана.</summary>
    /// <param name="category">Категория достижения.</param>
    public static string CategoryShortName(AchievementCategory category) => category switch
    {
        AchievementCategory.Main => "Основные",
        AchievementCategory.Jokes => "Рофлы",
        AchievementCategory.Hardcore => "314ZD3C",
        AchievementCategory.Trade => "Торговля",
        AchievementCategory.Exploration => "Изучение",
        AchievementCategory.Combat => "Бой",
        _ => "Прочее",
    };

    /// <summary>Название тира достижения.</summary>
    /// <param name="tier">Тир достижения.</param>
    public static string TierName(AchievementTier tier) => RewardCatalog.TierName(tier);

    /// <summary>Символьная метка тира (без внешних ассетов).</summary>
    /// <param name="tier">Тир достижения.</param>
    public static string TierGlyph(AchievementTier tier) => tier switch
    {
        AchievementTier.Bronze => "●",
        AchievementTier.Silver => "◐",
        AchievementTier.Gold => "◆",
        AchievementTier.Legendary => "★",
        _ => "·",
    };

    /// <summary>Название вида награды.</summary>
    /// <param name="kind">Вид награды.</param>
    public static string RewardKindName(RewardKind kind) => kind switch
    {
        RewardKind.Title => "Титул",
        RewardKind.Frame => "Рамка",
        RewardKind.Record => "Запись",
        _ => "Награда",
    };

    /// <summary>Видимое название достижения (для секретного до разблокировки — «???»).</summary>
    /// <param name="definition">Описание достижения.</param>
    /// <param name="unlocked">Разблокировано ли достижение.</param>
    public static string DisplayTitle(AchievementDefinition definition, bool unlocked)
        => definition is null ? HiddenText : (!definition.IsSecret || unlocked ? definition.Title : HiddenText);

    /// <summary>Видимое описание достижения (секретное до разблокировки скрыто).</summary>
    /// <param name="definition">Описание достижения.</param>
    /// <param name="unlocked">Разблокировано ли достижение.</param>
    public static string DisplayDescription(AchievementDefinition definition, bool unlocked)
    {
        if (definition is null)
        {
            return string.Empty;
        }

        return !definition.IsSecret || unlocked ? definition.Description : SecretDescription;
    }

    /// <summary>Видимое условие достижения (секретное до разблокировки скрыто).</summary>
    /// <param name="definition">Описание достижения.</param>
    /// <param name="unlocked">Разблокировано ли достижение.</param>
    public static string DisplayCriterion(AchievementDefinition definition, bool unlocked)
        => definition is null ? HiddenText : (!definition.IsSecret || unlocked ? definition.Criterion : HiddenText);

    /// <summary>Видимая награда достижения (секретная до разблокировки скрыта).</summary>
    /// <param name="definition">Описание достижения.</param>
    /// <param name="unlocked">Разблокировано ли достижение.</param>
    public static string DisplayReward(AchievementDefinition definition, bool unlocked)
    {
        if (definition is null)
        {
            return HiddenText;
        }

        if (definition.IsSecret && !unlocked)
        {
            return HiddenText;
        }

        return $"{RewardKindName(definition.Reward.Kind)}: {definition.Reward.Title}";
    }

    /// <summary>Видимый глиф достижения (секретный до разблокировки показывается как «?»).</summary>
    /// <param name="definition">Описание достижения.</param>
    /// <param name="unlocked">Разблокировано ли достижение.</param>
    public static string DisplayGlyph(AchievementDefinition definition, bool unlocked)
        => definition is null || (definition.IsSecret && !unlocked) ? "?" : definition.Glyph;

    /// <summary>Заголовок тоста об открытии: «ДОСТИЖЕНИЕ: …».</summary>
    /// <param name="definition">Открытое достижение.</param>
    public static string FormatToastTitle(AchievementDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return $"ДОСТИЖЕНИЕ: {definition.Title}";
    }

    /// <summary>Подзаголовок тоста с наградой: «Титул: …» / «Рамка: …» / «Запись: …».</summary>
    /// <param name="definition">Открытое достижение.</param>
    public static string FormatToastReward(AchievementDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return $"{RewardKindName(definition.Reward.Kind)}: {definition.Reward.Title}";
    }

    /// <summary>Короткая строка прогресса достижения: «3 / 10» или «Открыто».</summary>
    /// <param name="entry">Строка доски почёта.</param>
    public static string FormatProgress(HonorBoardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsUnlocked)
        {
            return "Открыто";
        }

        if (entry.IsSecret)
        {
            return HiddenText;
        }

        long current = Math.Clamp(entry.Current, 0, entry.Target > 0 ? entry.Target : 0);
        return $"{current.ToString(CultureInfo.InvariantCulture)} / {Math.Max(1, entry.Target).ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>Процент открытых достижений (целое число, инвариантная культура).</summary>
    /// <param name="unlocked">Сколько открыто.</param>
    /// <param name="total">Сколько всего.</param>
    public static string FormatPercent(int unlocked, int total)
    {
        int safeTotal = Math.Max(0, total);
        int safeUnlocked = Math.Clamp(unlocked, 0, safeTotal);
        int percent = safeTotal == 0 ? 0 : (int)Math.Round(100.0 * safeUnlocked / safeTotal, MidpointRounding.AwayFromZero);
        return percent.ToString(CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>Строка счётчика категории: «3 / 9».</summary>
    /// <param name="unlocked">Открыто в категории.</param>
    /// <param name="total">Всего в категории.</param>
    public static string FormatCategoryCounter(int unlocked, int total)
        => $"{Math.Max(0, unlocked).ToString(CultureInfo.InvariantCulture)} / {Math.Max(0, total).ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Игровое время открытия в формате «чч:мм:сс» (при малом времени «мм:сс»).</summary>
    /// <param name="gameSecond">Игровая секунда разблокировки.</param>
    public static string FormatGameTime(long gameSecond)
    {
        long total = gameSecond < 0 ? 0 : gameSecond;
        long hours = total / 3600;
        long minutes = (total % 3600) / 60;
        long seconds = total % 60;
        return hours > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", hours, minutes, seconds)
            : string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", minutes, seconds);
    }

    /// <summary>Строка открытия для строки достижения: «Открыто · 02:15».</summary>
    /// <param name="entry">Строка доски почёта.</param>
    public static string FormatUnlockedStamp(HonorBoardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (IsHidden(entry))
        {
            return "Секрет";
        }

        return entry.IsUnlocked
            ? "Открыто · " + FormatGameTime(entry.UnlockedAtSecond)
            : "Закрыто";
    }

    /// <summary>Скрыто ли содержимое строки (секретное и ещё не открытое).</summary>
    /// <param name="entry">Строка доски почёта.</param>
    public static bool IsHidden(HonorBoardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsSecret && !entry.IsUnlocked;
    }

    /// <summary>Фильтрует строки доски по категории; <see langword="null"/> — все категории.</summary>
    /// <param name="entries">Строки доски в порядке каталога.</param>
    /// <param name="category">Категория или <see langword="null"/> для всех.</param>
    public static IReadOnlyList<HonorBoardEntry> FilterByCategory(
        IReadOnlyList<HonorBoardEntry> entries,
        AchievementCategory? category)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (category is null)
        {
            return new List<HonorBoardEntry>(entries);
        }

        var filtered = new List<HonorBoardEntry>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Category == category.Value)
            {
                filtered.Add(entries[i]);
            }
        }

        return filtered;
    }

    /// <summary>Фильтрует строки доски по группе вкладок; <see langword="null"/> — все категории.</summary>
    /// <param name="entries">Строки доски в порядке каталога.</param>
    /// <param name="group">Группа вкладок или <see langword="null"/> для всех.</param>
    public static IReadOnlyList<HonorBoardEntry> FilterByGroup(
        IReadOnlyList<HonorBoardEntry> entries,
        AchievementCategoryGroup? group)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (group is null)
        {
            return new List<HonorBoardEntry>(entries);
        }

        var filtered = new List<HonorBoardEntry>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            if (group.Contains(entries[i].Category))
            {
                filtered.Add(entries[i]);
            }
        }

        return filtered;
    }

    /// <summary>Сколько достижений открыто (всего или в выбранной категории).</summary>
    /// <param name="entries">Строки доски.</param>
    /// <param name="category">Категория или <see langword="null"/> для всех.</param>
    public static int CountUnlocked(IReadOnlyList<HonorBoardEntry> entries, AchievementCategory? category = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        int count = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            HonorBoardEntry entry = entries[i];
            if (entry.IsUnlocked && (category is null || entry.Category == category.Value))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Сколько всего достижений (всего или в выбранной категории).</summary>
    /// <param name="entries">Строки доски.</param>
    /// <param name="category">Категория или <see langword="null"/> для всех.</param>
    public static int CountTotal(IReadOnlyList<HonorBoardEntry> entries, AchievementCategory? category = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (category is null)
        {
            return entries.Count;
        }

        int count = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Category == category.Value)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Сколько достижений открыто в группе вкладок.</summary>
    /// <param name="entries">Строки доски.</param>
    /// <param name="group">Группа вкладок.</param>
    public static int CountUnlocked(IReadOnlyList<HonorBoardEntry> entries, AchievementCategoryGroup group)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(group);
        int count = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            HonorBoardEntry entry = entries[i];
            if (entry.IsUnlocked && group.Contains(entry.Category))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Сколько всего достижений в группе вкладок.</summary>
    /// <param name="entries">Строки доски.</param>
    /// <param name="group">Группа вкладок.</param>
    public static int CountTotal(IReadOnlyList<HonorBoardEntry> entries, AchievementCategoryGroup group)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(group);
        int count = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (group.Contains(entries[i].Category))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Сортирует строки доски выбранным способом; при равенстве сохраняется порядок каталога.
    /// </summary>
    /// <param name="entries">Строки доски в порядке каталога.</param>
    /// <param name="mode">Режим сортировки.</param>
    public static IReadOnlyList<HonorBoardEntry> Sort(IReadOnlyList<HonorBoardEntry> entries, AchievementSortMode mode)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var indexed = new List<(HonorBoardEntry Entry, int Index)>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            indexed.Add((entries[i], i));
        }

        if (mode != AchievementSortMode.Catalog)
        {
            indexed.Sort((a, b) => Compare(a, b, mode));
        }

        var sorted = new List<HonorBoardEntry>(indexed.Count);
        for (int i = 0; i < indexed.Count; i++)
        {
            sorted.Add(indexed[i].Entry);
        }

        return sorted;
    }

    private static int Compare((HonorBoardEntry Entry, int Index) a, (HonorBoardEntry Entry, int Index) b, AchievementSortMode mode)
    {
        int primary = mode switch
        {
            AchievementSortMode.UnlockedFirst => CompareBool(a.Entry.IsUnlocked, b.Entry.IsUnlocked),
            AchievementSortMode.Progress => CompareProgress(a.Entry, b.Entry),
            AchievementSortMode.Tier => b.Entry.Tier.CompareTo(a.Entry.Tier),
            _ => 0,
        };
        return primary != 0 ? primary : a.Index.CompareTo(b.Index);
    }

    private static int CompareBool(bool left, bool right) => left == right ? 0 : (left ? -1 : 1);

    private static int CompareProgress(HonorBoardEntry left, HonorBoardEntry right)
    {
        // Секретные закрытые записи не раскрывают прогресс: держим их в конце группы.
        int hiddenCompare = CompareBool(right.IsSecret && !right.IsUnlocked, left.IsSecret && !left.IsUnlocked);
        if (hiddenCompare != 0)
        {
            return hiddenCompare;
        }

        int unlockedCompare = CompareBool(left.IsUnlocked, right.IsUnlocked);
        if (unlockedCompare != 0)
        {
            return unlockedCompare;
        }

        return right.Ratio.CompareTo(left.Ratio);
    }
}
