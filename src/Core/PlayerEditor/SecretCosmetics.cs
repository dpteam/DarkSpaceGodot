using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Слот секретного предмета внешности (найденного в мире, а не в каталоге редактора).</summary>
public enum SecretCosmeticSlot
{
    /// <summary>Шлем или корона на голове (закрывает обычную шляпу).</summary>
    Helmet = 0,

    /// <summary>Визор или очки поверх лица (закрывают обычные очки).</summary>
    Glasses = 1,

    /// <summary>Патч-нашёвка на груди скафандра.</summary>
    Patch = 2,

    /// <summary>Набор цветов: меняет цвета скафандра, акцента и обуви при просмотре.</summary>
    Palette = 3,
}

/// <summary>Редкость секретного предмета: влияет на ценность осколков и оформление подсказки.</summary>
public enum SecretCosmeticRarity
{
    /// <summary>Обычный: попадается в наградах за вылазки.</summary>
    Common = 0,

    /// <summary>Необычный.</summary>
    Uncommon = 1,

    /// <summary>Редкий.</summary>
    Rare = 2,

    /// <summary>Легендарный: самый дорогой на осколки и самый редкий по слухам.</summary>
    Legendary = 3,
}

/// <summary>Откуда секретный предмет берётся в мире (источник слуха).</summary>
public enum SecretCosmeticSource
{
    /// <summary>Руины на поверхности.</summary>
    Ruins = 0,

    /// <summary>Аномалия в космосе или на планете.</summary>
    Anomaly = 1,

    /// <summary>Пиратский тайник.</summary>
    PirateCache = 2,

    /// <summary>Планета-сирота (бесхозное тело в системе).</summary>
    OrphanPlanet = 3,

    /// <summary>Секрет события: особая находка, а не обычный лут.</summary>
    EventSecret = 4,

    /// <summary>Награда за дискавери, скан или вылазку.</summary>
    Reward = 5,
}

/// <summary>Один секретный предмет внешности из каталога находок.</summary>
/// <param name="Slot">Слот, в котором предмет носится.</param>
/// <param name="Key">Глобально уникальный стабильный ключ (латиница, префикс <c>secret_</c>).</param>
/// <param name="Title">Название для интерфейса.</param>
/// <param name="Rarity">Редкость.</param>
/// <param name="Source">Источник находки (для слухов и подсказок).</param>
/// <param name="Rumor">Слух-подсказка без прямых спойлеров координат.</param>
/// <param name="ShardValue">Сколько осколков даёт повторная находка (дубликат).</param>
/// <param name="SuitHex">Цвет скафандра для набора цветов (<c>#RRGGBB</c>), иначе пустая строка.</param>
/// <param name="AccentHex">Цвет акцента для набора цветов, иначе пустая строка.</param>
/// <param name="BootHex">Цвет обуви для набора цветов, иначе пустая строка.</param>
public sealed record SecretCosmeticItem(
    SecretCosmeticSlot Slot,
    string Key,
    string Title,
    SecretCosmeticRarity Rarity,
    SecretCosmeticSource Source,
    string Rumor,
    int ShardValue,
    string SuitHex = "",
    string AccentHex = "",
    string BootHex = "");

/// <summary>Детерминированное место находки секретного предмета в конкретном мире.</summary>
/// <param name="WorldSeed">Мировой сид, от которого посчитано место.</param>
/// <param name="SystemIndex">Индекс системы в галактике (0..<see cref="SecretCosmeticsCatalog.SystemSpan"/>−1).</param>
/// <param name="BodyIndex">Индекс тела в системе (0..<see cref="SecretCosmeticsCatalog.BodySpan"/>−1).</param>
/// <param name="SiteSeed">Сид места: производный от мирового сида и ключа предмета.</param>
public readonly record struct SecretCosmeticSite(ulong WorldSeed, int SystemIndex, int BodyIndex, ulong SiteSeed);

/// <summary>Пара «предмет + место» в раскладке секретов конкретного мира.</summary>
/// <param name="Item">Секретный предмет.</param>
/// <param name="Site">Детерминированное место находки.</param>
public sealed record SecretCosmeticPlacement(SecretCosmeticItem Item, SecretCosmeticSite Site);

/// <summary>Надетые секретные предметы (результат разрешения состояния профиля для отрисовки).</summary>
/// <param name="Helmet">Шлем или корона.</param>
/// <param name="Glasses">Визор или очки.</param>
/// <param name="Patch">Патч на груди.</param>
/// <param name="Palette">Набор цветов.</param>
public sealed record SecretCosmeticsLook(
    SecretCosmeticItem? Helmet,
    SecretCosmeticItem? Glasses,
    SecretCosmeticItem? Patch,
    SecretCosmeticItem? Palette)
{
    /// <summary>Пустой образ: ничего секретного не надето.</summary>
    public static SecretCosmeticsLook Empty { get; } = new(null, null, null, null);

    /// <summary>Надет ли хотя бы один секретный предмет.</summary>
    public bool IsEmpty => Helmet is null && Glasses is null && Patch is null && Palette is null;
}

/// <summary>
/// Каталог секретных предметов внешности и детерминированная раскладка находок по мирам.
/// </summary>
/// <remarks>
/// <para>
/// Предметы не продаются и не выдаются за деньги: их находят в мире (руины, аномалии, пиратские
/// тайники, планеты-сироты, секреты событий и награды за вылазки). Никакой платной косметики и
/// таймеров; повторная находка превращается в осколки, а не в «второй экземпляр».
/// </para>
/// <para>
/// Раскладка полностью детерминирована: для <c>(worldSeed)</c> строится перестановка мест
/// (система × тело) внутренним <see cref="DeterministicRandom"/> и каждому предмету достаётся
/// ровно одно уникальное место. Один и тот же мир всегда даёт ту же карту находок, разные миры —
/// разные. Методы не бросают исключений на мусорных ключах и не зависят от культуры/времени.
/// </para>
/// </remarks>
public static class SecretCosmeticsCatalog
{
    /// <summary>Сколько систем участвует в раскладке находок (0..<see cref="SystemSpan"/>−1).</summary>
    public const int SystemSpan = 24;

    /// <summary>Сколько тел в системе участвует в раскладке (0..<see cref="BodySpan"/>−1).</summary>
    public const int BodySpan = 6;

    /// <summary>Максимальный запас осколков в профиле (защита от переполнения).</summary>
    public const int MaxShards = 9_999_999;

    /// <summary>Соль раскладки: меняет карту находок, не затрагивая другие подсистемы.</summary>
    public const string LayoutSalt = "secret-cosmetics-sites-v1";

    /// <summary>Соль сида места находки.</summary>
    public const string SiteSalt = "secret-cosmetics-site-v1";

    private static readonly SecretCosmeticItem[] ItemsInternal =
    {
        // Шлемы и короны
        new(
            SecretCosmeticSlot.Helmet,
            "secret_helm_ash_crown",
            "Пепельная корона",
            SecretCosmeticRarity.Rare,
            SecretCosmeticSource.Ruins,
            "В руинах под пеплом всё ещё стоит трон. Корона ждёт того, кто не побоится пыли.",
            3),
        new(
            SecretCosmeticSlot.Helmet,
            "secret_helm_diver",
            "Шлем водолаза-архивариуса",
            SecretCosmeticRarity.Uncommon,
            SecretCosmeticSource.PirateCache,
            "Пираты не продают то, что не понимают. Шлем с иллюминатором оседает в тайниках.",
            2),
        new(
            SecretCosmeticSlot.Helmet,
            "secret_helm_void_horn",
            "Рогатый шлем Пустоты",
            SecretCosmeticRarity.Legendary,
            SecretCosmeticSource.Anomaly,
            "Аномалия отдаёт то, что в неё упало. Рогатый шлем слышно на сканере раньше, чем видно.",
            5),

        // Визоры и очки
        new(
            SecretCosmeticSlot.Glasses,
            "secret_visor_ghost",
            "Визор призрака",
            SecretCosmeticRarity.Uncommon,
            SecretCosmeticSource.OrphanPlanet,
            "На планетах-сиротах остаются вещи тех, кто ушёл и не вернулся. Визор всё ещё светится.",
            2),
        new(
            SecretCosmeticSlot.Glasses,
            "secret_visor_moth",
            "Визор мотылька",
            SecretCosmeticRarity.Rare,
            SecretCosmeticSource.EventSecret,
            "Линзы, которые собирают свет там, где его нет. Такое не выдают — такое случается.",
            3),

        // Патчи скафандра
        new(
            SecretCosmeticSlot.Patch,
            "secret_patch_cartographer",
            "Патч картографа",
            SecretCosmeticRarity.Common,
            SecretCosmeticSource.Reward,
            "Награда за аккуратные карты: компас, который врёт ровно на один градус.",
            1),
        new(
            SecretCosmeticSlot.Patch,
            "secret_patch_rat",
            "Патч космической крысы",
            SecretCosmeticRarity.Uncommon,
            SecretCosmeticSource.PirateCache,
            "В ином тайнике, кроме крыс, ничего и не было. Патч остался — значит, был главным.",
            2),
        new(
            SecretCosmeticSlot.Patch,
            "secret_patch_oracle",
            "Патч оракула",
            SecretCosmeticRarity.Rare,
            SecretCosmeticSource.Ruins,
            "Руины хранят ответы на вопросы, которые никто не задавал. Этот патч — один из них.",
            3),
        new(
            SecretCosmeticSlot.Patch,
            "secret_patch_null",
            "Патч «Ноль»",
            SecretCosmeticRarity.Common,
            SecretCosmeticSource.Reward,
            "Пустой патч за честную вылазку. Говорят, приносит удачу тем, кто ничего не ждёт.",
            1),

        // Наборы цветов
        new(
            SecretCosmeticSlot.Palette,
            "secret_palette_rust",
            "Набор цветов «Ржавый рассвет»",
            SecretCosmeticRarity.Uncommon,
            SecretCosmeticSource.OrphanPlanet,
            "Планета-сирота помнит рассветы цвета ржавчины — и отдаёт их тому, кто дошёл.",
            2,
            "#B4552B",
            "#FFD08A",
            "#4A2B1E"),
        new(
            SecretCosmeticSlot.Palette,
            "secret_palette_toxic",
            "Набор цветов «Токсичный лёд»",
            SecretCosmeticRarity.Rare,
            SecretCosmeticSource.Anomaly,
            "Аномалия светится зелёным даже в кромешной тьме. Цвет прилипает к скафандру.",
            3,
            "#2EE6A8",
            "#C8FF3D",
            "#10202A"),
        new(
            SecretCosmeticSlot.Palette,
            "secret_palette_void",
            "Набор цветов «Абсолютная тьма»",
            SecretCosmeticRarity.Legendary,
            SecretCosmeticSource.EventSecret,
            "Цвет, который поглощает свет прожекторов. Его не ищут — на него натыкаются.",
            5,
            "#1A1D2B",
            "#7C5CFF",
            "#05060A"),
    };

    private static readonly Dictionary<string, SecretCosmeticItem> ByKey = BuildByKey();
    private static readonly Dictionary<SecretCosmeticSlot, SecretCosmeticItem[]> BySlot = BuildBySlot();

    private static readonly string[] SectorLetters =
    {
        "А", "Б", "В", "Г", "Д", "Е", "Ж", "З", "И", "К", "Л", "М",
    };

    /// <summary>Все секретные предметы в порядке каталога.</summary>
    public static IReadOnlyList<SecretCosmeticItem> All => ItemsInternal;

    /// <summary>Все слоты секретных предметов в порядке интерфейса.</summary>
    public static IReadOnlyList<SecretCosmeticSlot> Slots { get; } = Enum.GetValues<SecretCosmeticSlot>();

    /// <summary>Все редкости по возрастанию (для подписей и подсказок).</summary>
    public static IReadOnlyList<SecretCosmeticRarity> Rarities { get; } = Enum.GetValues<SecretCosmeticRarity>();

    /// <summary>Сколько всего секретных предметов в каталоге.</summary>
    public static int Count => ItemsInternal.Length;

    /// <summary>Ищет предмет по ключу (без учёта регистра и пробелов по краям).</summary>
    /// <param name="key">Ключ предмета (может быть <see langword="null"/>).</param>
    /// <returns>Найденный предмет или <see langword="null"/>.</returns>
    public static SecretCosmeticItem? Find(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        string trimmed = key.Trim();
        if (ByKey.TryGetValue(trimmed, out SecretCosmeticItem? item))
        {
            return item;
        }

        foreach (SecretCosmeticItem candidate in ItemsInternal)
        {
            if (string.Equals(candidate.Key, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Проверяет, существует ли предмет с таким ключом.</summary>
    /// <param name="key">Ключ предмета.</param>
    /// <returns><see langword="true"/>, если предмет найден.</returns>
    public static bool IsValid(string? key) => Find(key) is not null;

    /// <summary>Возвращает канонический ключ либо пустую строку для мусора.</summary>
    /// <param name="key">Исходный ключ (может быть <see langword="null"/>).</param>
    /// <returns>Ключ из каталога либо <see cref="string.Empty"/>.</returns>
    public static string NormalizeKey(string? key) => Find(key)?.Key ?? string.Empty;

    /// <summary>Возвращает канонический ключ предмета, если он относится к указанному слоту, иначе пустую строку.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <param name="key">Исходный ключ.</param>
    /// <returns>Ключ из каталога либо <see cref="string.Empty"/>.</returns>
    public static string NormalizeKey(SecretCosmeticSlot slot, string? key)
    {
        SecretCosmeticItem? item = Find(key);
        return item is not null && item.Slot == slot ? item.Key : string.Empty;
    }

    /// <summary>Возвращает предметы указанного слота в порядке каталога.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns>Непустой список предметов слота.</returns>
    public static IReadOnlyList<SecretCosmeticItem> ItemsFor(SecretCosmeticSlot slot)
        => BySlot.TryGetValue(slot, out SecretCosmeticItem[]? items) ? items : Array.Empty<SecretCosmeticItem>();

    /// <summary>Название предмета по ключу (для мусора — «—»).</summary>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Русское название для интерфейса.</returns>
    public static string TitleOf(string? key) => Find(key)?.Title ?? EmptyTitle;

    /// <summary>Название пустого слота (ничего не надето и не найдено).</summary>
    public const string EmptyTitle = "—";

    /// <summary>Название редкости для интерфейса.</summary>
    /// <param name="rarity">Редкость.</param>
    /// <returns>Русское название.</returns>
    public static string RarityTitle(SecretCosmeticRarity rarity) => rarity switch
    {
        SecretCosmeticRarity.Common => "обычный",
        SecretCosmeticRarity.Uncommon => "необычный",
        SecretCosmeticRarity.Rare => "редкий",
        SecretCosmeticRarity.Legendary => "легендарный",
        _ => "обычный",
    };

    /// <summary>Название источника находки для интерфейса и слухов.</summary>
    /// <param name="source">Источник.</param>
    /// <returns>Русское название.</returns>
    public static string SourceTitle(SecretCosmeticSource source) => source switch
    {
        SecretCosmeticSource.Ruins => "руины",
        SecretCosmeticSource.Anomaly => "аномалии",
        SecretCosmeticSource.PirateCache => "пиратские тайники",
        SecretCosmeticSource.OrphanPlanet => "планеты-сироты",
        SecretCosmeticSource.EventSecret => "секреты событий",
        SecretCosmeticSource.Reward => "награды за вылазки",
        _ => "руины",
    };

    /// <summary>Название слота для интерфейса.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns>Русское название.</returns>
    public static string SlotTitle(SecretCosmeticSlot slot) => slot switch
    {
        SecretCosmeticSlot.Helmet => "шлем",
        SecretCosmeticSlot.Glasses => "визор",
        SecretCosmeticSlot.Patch => "патч",
        _ => "цвета",
    };

    /// <summary>Сколько осколков даёт повторная находка предмета.</summary>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Ценность в осколках (0 для неизвестного ключа).</returns>
    public static int ShardValueOf(string? key) => Find(key)?.ShardValue ?? 0;

    /// <summary>
    /// Строит детерминированную раскладку всех секретов мира: каждому предмету — уникальное место
    /// (система × тело). Порядок предметов совпадает с <see cref="All"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Список мест находок; один и тот же сид всегда даёт одинаковый результат.</returns>
    public static IReadOnlyList<SecretCosmeticPlacement> Layout(ulong worldSeed)
    {
        int capacity = SystemSpan * BodySpan;
        var sites = new int[capacity];
        for (int i = 0; i < capacity; i++)
        {
            sites[i] = i;
        }

        // Fisher–Yates на внутреннем PRNG: перестановка мест уникальна и воспроизводима по сиду.
        var rng = new DeterministicRandom(SeedHelper.Combine(worldSeed, LayoutSalt));
        for (int i = capacity - 1; i > 0; i--)
        {
            int j = rng.NextInt(i + 1);
            (sites[i], sites[j]) = (sites[j], sites[i]);
        }

        var placements = new SecretCosmeticPlacement[ItemsInternal.Length];
        for (int i = 0; i < ItemsInternal.Length; i++)
        {
            int siteIndex = sites[i];
            int systemIndex = siteIndex / BodySpan;
            int bodyIndex = siteIndex % BodySpan;
            ulong siteSeed = SeedHelper.Combine(worldSeed, SiteSalt, SeedHelper.FromString(ItemsInternal[i].Key));
            placements[i] = new SecretCosmeticPlacement(
                ItemsInternal[i],
                new SecretCosmeticSite(worldSeed, systemIndex, bodyIndex, siteSeed));
        }

        return placements;
    }

    /// <summary>Возвращает место находки предмета в мире либо <see langword="null"/> для мусорного ключа.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Место находки или <see langword="null"/>.</returns>
    public static SecretCosmeticPlacement? PlacementOf(ulong worldSeed, string? key)
    {
        string normalized = NormalizeKey(key);
        if (normalized.Length == 0)
        {
            return null;
        }

        foreach (SecretCosmeticPlacement placement in Layout(worldSeed))
        {
            if (string.Equals(placement.Item.Key, normalized, StringComparison.Ordinal))
            {
                return placement;
            }
        }

        return null;
    }

    /// <summary>Возвращает место находки предмета (для мусорного ключа — место первого предмета каталога).</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Место находки.</returns>
    public static SecretCosmeticSite SiteOf(ulong worldSeed, string? key)
        => PlacementOf(worldSeed, key)?.Site ?? Layout(worldSeed)[0].Site;

    /// <summary>
    /// Отвечает на вопрос «что можно найти здесь»: предмет, привязанный к системе и телу в этом мире.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела (для космической находки передаётся тело-хозяин).</param>
    /// <returns>Предмет или <see langword="null"/>, если в этом месте ничего нет.</returns>
    public static SecretCosmeticItem? ItemAt(ulong worldSeed, int systemIndex, int bodyIndex)
        => PlacementAt(worldSeed, systemIndex, bodyIndex)?.Item;

    /// <summary>Возвращает находку в указанном месте мира (или <see langword="null"/>).</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    /// <returns>Находка места или <see langword="null"/>.</returns>
    public static SecretCosmeticPlacement? PlacementAt(ulong worldSeed, int systemIndex, int bodyIndex)
    {
        if (systemIndex < 0 || systemIndex >= SystemSpan || bodyIndex < 0 || bodyIndex >= BodySpan)
        {
            return null;
        }

        foreach (SecretCosmeticPlacement placement in Layout(worldSeed))
        {
            SecretCosmeticSite site = placement.Site;
            if (site.SystemIndex == systemIndex && site.BodyIndex == bodyIndex)
            {
                return placement;
            }
        }

        return null;
    }

    /// <summary>
    /// Подсказка «где искать» без прямых спойлеров: сектор и тип места, без точных координат.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="key">Ключ предмета.</param>
    /// <returns>Короткая строка-слух (например, «СЕКТОР 07-Ж · руины»).</returns>
    public static string SectorHint(ulong worldSeed, string? key)
    {
        SecretCosmeticItem? item = Find(key);
        if (item is null)
        {
            return "слухов нет";
        }

        SecretCosmeticSite site = SiteOf(worldSeed, item.Key);
        string letter = SectorLetters[site.SystemIndex % SectorLetters.Length];
        string zone = ZoneTitle(site.SystemIndex);
        return $"СЕКТОР {site.SystemIndex + 1:00}-{letter} ({zone}) · {SourceTitle(item.Source)}";
    }

    /// <summary>
    /// Разрешает надетые секретные предметы из состояния профиля для отрисовки (только существующие
    /// и корректно надетые; мусор игнорируется).
    /// </summary>
    /// <param name="state">Состояние находок (может быть <see langword="null"/>).</param>
    /// <returns>Набор надетых предметов; для пустого состояния — <see cref="SecretCosmeticsLook.Empty"/>.</returns>
    public static SecretCosmeticsLook Resolve(SecretCosmeticsState? state)
    {
        if (state is null)
        {
            return SecretCosmeticsLook.Empty;
        }

        return new SecretCosmeticsLook(
            Find(state.Helmet),
            Find(state.Glasses),
            Find(state.Patch),
            Find(state.Palette));
    }

    /// <summary>
    /// Применяет набор цветов к копии внешности (только для отрисовки; профиль не меняется).
    /// </summary>
    /// <param name="appearance">Внешность, которую нужно перекрасить.</param>
    /// <param name="palette">Набор цветов (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если хотя бы один цвет применён.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public static bool ApplyPalette(PilotAppearance appearance, SecretCosmeticItem? palette)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        if (palette is null || palette.Slot != SecretCosmeticSlot.Palette)
        {
            return false;
        }

        bool applied = false;
        applied |= appearance.SetColorHex(PilotColorSlot.Suit, palette.SuitHex, isCustom: true);
        applied |= appearance.SetColorHex(PilotColorSlot.Accent, palette.AccentHex, isCustom: true);
        applied |= appearance.SetColorHex(PilotColorSlot.Boot, palette.BootHex, isCustom: true);
        return applied;
    }

    private static string ZoneTitle(int systemIndex)
    {
        float ratio = SystemSpan <= 1 ? 0f : systemIndex / (float)(SystemSpan - 1);
        if (ratio < 0.34f)
        {
            return "ядро";
        }

        return ratio < 0.67f ? "средние орбиты" : "окраина";
    }

    private static Dictionary<string, SecretCosmeticItem> BuildByKey()
    {
        var map = new Dictionary<string, SecretCosmeticItem>(StringComparer.OrdinalIgnoreCase);
        foreach (SecretCosmeticItem item in ItemsInternal)
        {
            map[item.Key] = item;
        }

        return map;
    }

    private static Dictionary<SecretCosmeticSlot, SecretCosmeticItem[]> BuildBySlot()
    {
        var map = new Dictionary<SecretCosmeticSlot, SecretCosmeticItem[]>();
        foreach (SecretCosmeticSlot slot in Enum.GetValues<SecretCosmeticSlot>())
        {
            var list = new List<SecretCosmeticItem>();
            foreach (SecretCosmeticItem item in ItemsInternal)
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
}