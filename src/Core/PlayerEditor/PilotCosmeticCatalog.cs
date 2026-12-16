using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Слот косметики пилота.</summary>
public enum PilotCosmeticSlot
{
    /// <summary>Головной убор.</summary>
    Hat = 0,

    /// <summary>Очки и визоры.</summary>
    Glasses = 1,

    /// <summary>Усы и борода.</summary>
    Mustache = 2,

    /// <summary>Антенна на голове.</summary>
    Antenna = 3,

    /// <summary>Рюкзак за спиной.</summary>
    Backpack = 4,

    /// <summary>Эмблема-глиф на груди.</summary>
    Emblem = 5,

    /// <summary>Плащ/накидка.</summary>
    Cloak = 6,
}

/// <summary>Один предмет косметики пилота из каталога.</summary>
/// <param name="Slot">Слот, к которому относится предмет.</param>
/// <param name="Id">Глобально уникальный идентификатор (например, <c>hat_cap</c>).</param>
/// <param name="Title">Название для интерфейса.</param>
public sealed record PilotCosmeticItem(PilotCosmeticSlot Slot, string Id, string Title);

/// <summary>
/// Каталог бесплатной косметики пилота: шляпы, очки, усы, антенны, рюкзаки, эмблемы и плащи.
/// </summary>
/// <remarks>
/// Все предметы доступны сразу, без покупок, рангов и таймеров (без платной косметики и FOMO).
/// Идентификаторы уникальны в пределах всего каталога и имеют префикс слота; модель хранит
/// строковые id, а <see cref="NormalizeId"/> заменяет неизвестное значение на «пустой» предмет слота.
/// </remarks>
public static class PilotCosmeticCatalog
{
    /// <summary>Идентификатор «без шляпы».</summary>
    public const string HatNone = "hat_none";

    /// <summary>Идентификатор «без очков».</summary>
    public const string GlassesNone = "glasses_none";

    /// <summary>Идентификатор «без усов».</summary>
    public const string MustacheNone = "mustache_none";

    /// <summary>Идентификатор «без антенны».</summary>
    public const string AntennaNone = "antenna_none";

    /// <summary>Идентификатор «без рюкзака».</summary>
    public const string BackpackNone = "backpack_none";

    /// <summary>Идентификатор «без эмблемы».</summary>
    public const string EmblemNone = "emblem_none";

    /// <summary>Идентификатор «без плаща».</summary>
    public const string CloakNone = "cloak_none";

    private static readonly PilotCosmeticItem[] ItemsInternal =
    {
        // Шляпы
        new(PilotCosmeticSlot.Hat, HatNone, "Без шляпы"),
        new(PilotCosmeticSlot.Hat, "hat_cap", "Пилотская фуражка"),
        new(PilotCosmeticSlot.Hat, "hat_hardhat", "Каска техника"),
        new(PilotCosmeticSlot.Hat, "hat_wide", "Шляпа пилигрима"),
        new(PilotCosmeticSlot.Hat, "hat_tophat", "Цилиндр торговца"),
        new(PilotCosmeticSlot.Hat, "hat_miter", "Митра Архитектора"),
        new(PilotCosmeticSlot.Hat, "hat_officer", "Фуражка Ордена"),

        // Очки
        new(PilotCosmeticSlot.Glasses, GlassesNone, "Без очков"),
        new(PilotCosmeticSlot.Glasses, "glasses_round", "Круглые очки"),
        new(PilotCosmeticSlot.Glasses, "glasses_monocle", "Монокль"),
        new(PilotCosmeticSlot.Glasses, "glasses_goggles", "Очки техника"),
        new(PilotCosmeticSlot.Glasses, "glasses_visor", "Визор"),

        // Усы
        new(PilotCosmeticSlot.Mustache, MustacheNone, "Без усов"),
        new(PilotCosmeticSlot.Mustache, "mustache_thin", "Тонкие усики"),
        new(PilotCosmeticSlot.Mustache, "mustache_handlebar", "Пышные усы"),
        new(PilotCosmeticSlot.Mustache, "mustache_beard", "Усы и борода"),

        // Антенны
        new(PilotCosmeticSlot.Antenna, AntennaNone, "Без антенны"),
        new(PilotCosmeticSlot.Antenna, "antenna_short", "Короткая антенна"),
        new(PilotCosmeticSlot.Antenna, "antenna_tall", "Длинная антенна"),
        new(PilotCosmeticSlot.Antenna, "antenna_twin", "Две антенны"),

        // Рюкзаки
        new(PilotCosmeticSlot.Backpack, BackpackNone, "Без рюкзака"),
        new(PilotCosmeticSlot.Backpack, "backpack_pack", "Рюкзак пилота"),
        new(PilotCosmeticSlot.Backpack, "backpack_crate", "Грузовой короб"),
        new(PilotCosmeticSlot.Backpack, "backpack_tool", "Ремонтный ранец"),
        new(PilotCosmeticSlot.Backpack, "backpack_tank", "Кислородный бак"),

        // Эмблемы
        new(PilotCosmeticSlot.Emblem, EmblemNone, "Без эмблемы"),
        new(PilotCosmeticSlot.Emblem, "emblem_arch", "Знак Архитектора"),
        new(PilotCosmeticSlot.Emblem, "emblem_cross", "Крест Ордена"),
        new(PilotCosmeticSlot.Emblem, "emblem_gear", "Шестерня техника"),
        new(PilotCosmeticSlot.Emblem, "emblem_coin", "Монета торговца"),
        new(PilotCosmeticSlot.Emblem, "emblem_star", "Звезда пилота"),

        // Плащи
        new(PilotCosmeticSlot.Cloak, CloakNone, "Без плаща"),
        new(PilotCosmeticSlot.Cloak, "cloak_short", "Короткий плащ"),
        new(PilotCosmeticSlot.Cloak, "cloak_long", "Длинный плащ"),
        new(PilotCosmeticSlot.Cloak, "cloak_tattered", "Потрёпанный плащ"),
    };

    private static readonly Dictionary<PilotCosmeticSlot, PilotCosmeticItem[]> BySlot = BuildBySlot();
    private static readonly Dictionary<string, PilotCosmeticItem> ById = BuildById();

    /// <summary>Все предметы косметики в порядке каталога.</summary>
    public static IReadOnlyList<PilotCosmeticItem> AllItems => ItemsInternal;

    /// <summary>Все слоты косметики в порядке интерфейса.</summary>
    public static IReadOnlyList<PilotCosmeticSlot> Slots { get; } = Enum.GetValues<PilotCosmeticSlot>();

    /// <summary>Возвращает предметы указанного слота (первый — «пустой»).</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <returns>Непустой список предметов слота.</returns>
    public static IReadOnlyList<PilotCosmeticItem> ItemsFor(PilotCosmeticSlot slot)
        => BySlot.TryGetValue(slot, out PilotCosmeticItem[]? items) ? items : Array.Empty<PilotCosmeticItem>();

    /// <summary>Ищет предмет косметики по слоту и id (без учёта регистра).</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <param name="id">Идентификатор предмета.</param>
    /// <returns>Найденный предмет или <see langword="null"/>.</returns>
    public static PilotCosmeticItem? Find(PilotCosmeticSlot slot, string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string trimmed = id.Trim();
        if (ById.TryGetValue(trimmed, out PilotCosmeticItem? item) && item.Slot == slot)
        {
            return item;
        }

        foreach (PilotCosmeticItem candidate in ItemsFor(slot))
        {
            if (string.Equals(candidate.Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Проверяет, существует ли предмет в указанном слоте.</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <param name="id">Идентификатор предмета.</param>
    /// <returns><see langword="true"/>, если предмет найден.</returns>
    public static bool IsValid(PilotCosmeticSlot slot, string? id) => Find(slot, id) is not null;

    /// <summary>Возвращает канонический id предмета либо «пустой» id слота для мусора.</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <param name="id">Исходный идентификатор (может быть <see langword="null"/>).</param>
    /// <returns>Корректный идентификатор из каталога.</returns>
    public static string NormalizeId(PilotCosmeticSlot slot, string? id)
        => Find(slot, id)?.Id ?? DefaultId(slot);

    /// <summary>Идентификатор «пустого» предмета для слота.</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <returns>Нормализованный идентификатор по умолчанию.</returns>
    public static string DefaultId(PilotCosmeticSlot slot) => slot switch
    {
        PilotCosmeticSlot.Hat => HatNone,
        PilotCosmeticSlot.Glasses => GlassesNone,
        PilotCosmeticSlot.Mustache => MustacheNone,
        PilotCosmeticSlot.Antenna => AntennaNone,
        PilotCosmeticSlot.Backpack => BackpackNone,
        PilotCosmeticSlot.Emblem => EmblemNone,
        PilotCosmeticSlot.Cloak => CloakNone,
        _ => HatNone,
    };

    /// <summary>Индекс предмета в слоте; для неизвестного id возвращает 0.</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <param name="id">Идентификатор предмета.</param>
    /// <returns>Индекс в <see cref="ItemsFor"/>.</returns>
    public static int IndexOf(PilotCosmeticSlot slot, string? id)
    {
        IReadOnlyList<PilotCosmeticItem> items = ItemsFor(slot);
        string normalized = NormalizeId(slot, id);
        for (int i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i].Id, normalized, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>Переключает предмет слота по кругу.</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <param name="currentId">Текущий идентификатор (мусор трактуется как «пустой»).</param>
    /// <param name="direction">Шаг: положительный — вперёд, отрицательный — назад.</param>
    /// <returns>Идентификатор следующего предмета.</returns>
    public static string CycleId(PilotCosmeticSlot slot, string? currentId, int direction)
    {
        IReadOnlyList<PilotCosmeticItem> items = ItemsFor(slot);
        if (items.Count == 0)
        {
            return DefaultId(slot);
        }

        int index = IndexOf(slot, currentId);
        int next = ((index + direction) % items.Count + items.Count) % items.Count;
        return items[next].Id;
    }

    /// <summary>Возвращает название предмета по слоту и id (для мусора — название «пустого»).</summary>
    /// <param name="slot">Слот косметики.</param>
    /// <param name="id">Идентификатор предмета.</param>
    /// <returns>Русское название для интерфейса.</returns>
    public static string TitleOf(PilotCosmeticSlot slot, string? id)
        => Find(slot, id)?.Title ?? Find(slot, DefaultId(slot))?.Title ?? DefaultId(slot);

    private static Dictionary<PilotCosmeticSlot, PilotCosmeticItem[]> BuildBySlot()
    {
        var map = new Dictionary<PilotCosmeticSlot, PilotCosmeticItem[]>();
        foreach (PilotCosmeticSlot slot in Enum.GetValues<PilotCosmeticSlot>())
        {
            var list = new List<PilotCosmeticItem>();
            foreach (PilotCosmeticItem item in ItemsInternal)
            {
                if (item.Slot == slot)
                {
                    list.Add(item);
                }
            }

            map[slot] = list.ToArray();
        }

        return map;
    }

    private static Dictionary<string, PilotCosmeticItem> BuildById()
    {
        var map = new Dictionary<string, PilotCosmeticItem>(StringComparer.OrdinalIgnoreCase);
        foreach (PilotCosmeticItem item in ItemsInternal)
        {
            map[item.Id] = item;
        }

        return map;
    }
}
