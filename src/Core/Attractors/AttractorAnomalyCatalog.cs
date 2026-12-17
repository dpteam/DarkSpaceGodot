using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Attractors;

/// <summary>Запись лута аномалии/Аттрактора.</summary>
/// <param name="ItemId">Стабильный идентификатор добычи.</param>
/// <param name="Title">Русское название для карточки.</param>
/// <param name="Rarity">Редкость.</param>
/// <param name="Chance">Вероятность выпадения 0…1.</param>
/// <param name="MinQuantity">Минимальное количество.</param>
/// <param name="MaxQuantity">Максимальное количество.</param>
public readonly record struct AttractorLootEntry(
    string ItemId,
    string Title,
    AttractorLootRarity Rarity,
    double Chance,
    int MinQuantity,
    int MaxQuantity);

/// <summary>
/// Описание типа гравитационной аномалии как данных: эффекты, риск, награды и креативное
/// предупреждение. Не влияет на симуляцию, снимок и golden — это контент слоя карты.
/// </summary>
/// <param name="Kind">Тип аномалии.</param>
/// <param name="Id">Строковый идентификатор.</param>
/// <param name="Title">Название.</param>
/// <param name="Description">Описание в лоре.</param>
/// <param name="GravityShear">Сила гравитационного сдвига 0…1.</param>
/// <param name="TimeDilation">Искажение времени 0…1.</param>
/// <param name="HullStressPerSecond">Нагрузка на корпус в секунду (условные единицы).</param>
/// <param name="FuelDrainPerSecond">Расход топлива в секунду (условные единицы).</param>
/// <param name="SensorNoise">Шум датчиков 0…1.</param>
/// <param name="Risk">Базовый риск 0…1.</param>
/// <param name="RewardCreditsMin">Минимальная награда, кр.</param>
/// <param name="RewardCreditsMax">Максимальная награда, кр.</param>
/// <param name="Rarity">Редкость аномалии.</param>
/// <param name="CreativeWarning">Предупреждение в креативе.</param>
/// <param name="SpeedrunTwist">Правило-твист для спидраннера.</param>
/// <param name="Loot">Таблица лута.</param>
public sealed record AttractorAnomalyDefinition(
    AttractorAnomalyKind Kind,
    string Id,
    string Title,
    string Description,
    double GravityShear,
    double TimeDilation,
    double HullStressPerSecond,
    double FuelDrainPerSecond,
    double SensorNoise,
    double Risk,
    int RewardCreditsMin,
    int RewardCreditsMax,
    AttractorLootRarity Rarity,
    string CreativeWarning,
    string SpeedrunTwist,
    IReadOnlyList<AttractorLootEntry> Loot)
{
    /// <summary>Средняя награда в кредитах.</summary>
    public int AverageRewardCredits => (RewardCreditsMin + RewardCreditsMax) / 2;
}

/// <summary>Каталог типов гравитационных аномалий Аттракторов (14 типов, данные).</summary>
public static class AttractorAnomalyCatalog
{
    private static readonly AttractorAnomalyDefinition[] Definitions = Build();

    private static readonly Dictionary<AttractorAnomalyKind, AttractorAnomalyDefinition> ByKind = BuildIndex();

    /// <summary>Все типы аномалий в фиксированном порядке.</summary>
    public static IReadOnlyList<AttractorAnomalyDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Количество типов аномалий.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Возвращает описание аномалии по типу.</summary>
    /// <param name="kind">Тип аномалии.</param>
    /// <returns>Описание.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип неизвестен.</exception>
    public static AttractorAnomalyDefinition Get(AttractorAnomalyKind kind)
    {
        if (ByKind.TryGetValue(kind, out AttractorAnomalyDefinition? definition))
        {
            return definition;
        }

        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип аномалии Аттракторов.");
    }

    /// <summary>Возвращает описание аномалии по строковому id или <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор.</param>
    public static AttractorAnomalyDefinition? Find(string? id)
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

    /// <summary>Русское название полосы опасности.</summary>
    /// <param name="band">Полоса.</param>
    public static string BandTitle(AttractorDangerBand band) => band switch
    {
        AttractorDangerBand.Unstable => "нестабильно",
        AttractorDangerBand.Perilous => "опасно",
        AttractorDangerBand.Lethal => "смертельно",
        AttractorDangerBand.Abyssal => "бездна",
        AttractorDangerBand.Singular => "сингулярно",
        _ => "неизвестно",
    };

    /// <summary>Русское название редкости.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityTitle(AttractorLootRarity rarity) => rarity switch
    {
        AttractorLootRarity.Common => "обычное",
        AttractorLootRarity.Uncommon => "необычное",
        AttractorLootRarity.Rare => "редкое",
        AttractorLootRarity.Legendary => "легендарное",
        AttractorLootRarity.Anomalous => "аномальное",
        _ => "неизвестное",
    };

    /// <summary>Детерминированный бросок награды аномалии от сида.</summary>
    /// <param name="seed">Сид броска.</param>
    /// <param name="definition">Аномалия.</param>
    /// <returns>Кредиты в диапазоне аномалии.</returns>
    public static int RollReward(ulong seed, AttractorAnomalyDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        int min = Math.Max(0, definition.RewardCreditsMin);
        int max = Math.Max(min, definition.RewardCreditsMax);
        if (max == min)
        {
            return min;
        }

        var random = new Utils.DeterministicRandom(seed);
        return random.NextInt(min, max + 1);
    }

    /// <summary>Форматирует диапазон награды для карточки/подсказки.</summary>
    /// <param name="definition">Аномалия.</param>
    /// <returns>Строка вида «120–480 кр.».</returns>
    public static string FormatRewardRange(AttractorAnomalyDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.RewardCreditsMin.ToString(CultureInfo.InvariantCulture) + "–"
            + definition.RewardCreditsMax.ToString(CultureInfo.InvariantCulture) + " кр.";
    }

    private static Dictionary<AttractorAnomalyKind, AttractorAnomalyDefinition> BuildIndex()
    {
        var map = new Dictionary<AttractorAnomalyKind, AttractorAnomalyDefinition>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            map[Definitions[i].Kind] = Definitions[i];
        }

        return map;
    }

    private static AttractorAnomalyDefinition[] Build()
    {
        return new[]
        {
            Make(AttractorAnomalyKind.GravityWell, "gravity_well", "Гравитационный колодец",
                "Яма, из которой небо выглядит ближе, чем дно. Спасает только вектор тяги и здоровая паранойя.",
                0.95, 0.20, 4.0, 1.2, 0.15, 0.35, 120, 260, AttractorLootRarity.Common,
                "колодец тянет во все стороны сразу и обиженно гудит",
                "выход из колодца — только по обратному курсу",
                Loot("ore_gravity_core", "Гравитационное ядро", AttractorLootRarity.Common, 0.55, 1, 3),
                Loot("scrap_dense", "Плотный лом", AttractorLootRarity.Common, 0.4, 1, 4)),
            Make(AttractorAnomalyKind.InvertedOrbits, "inverted_orbits", "Инвертированные орбиты",
                "Планеты летят по вывернутым эллипсам: перицентр снаружи, апоцентр внутри. Кеплер бы уволился.",
                0.65, 0.40, 2.5, 0.8, 0.10, 0.40, 180, 360, AttractorLootRarity.Common,
                "орбиты поменяли направление, а одна планета летит боком",
                "столкновения на орбитах считаются моментальной смертью",
                Loot("orbit_plate", "Плита вывернутой орбиты", AttractorLootRarity.Common, 0.5, 1, 2),
                Loot("nav_tape", "Лента навигации", AttractorLootRarity.Uncommon, 0.25, 1, 1)),
            Make(AttractorAnomalyKind.StringStorm, "string_storm", "Струнная буря",
                "Космические струны рвутся и хлещут пространство, как рассерженный кабель.",
                0.50, 0.55, 5.5, 1.6, 0.45, 0.55, 320, 620, AttractorLootRarity.Uncommon,
                "струны звенят на частоте вашего терпения",
                "нельзя останавливаться дольше трёх секунд",
                Loot("string_filament", "Филамент струны", AttractorLootRarity.Uncommon, 0.45, 1, 2),
                Loot("tension_weave", "Плетение натяжения", AttractorLootRarity.Rare, 0.12, 1, 1)),
            Make(AttractorAnomalyKind.MirrorPhysics, "mirror_physics", "Зеркальная физика",
                "Слева — право, импульс — ускоряет назад, а трение помогает разгоняться. Не думайте, просто стреляйте.",
                0.35, 0.30, 3.0, 0.6, 0.55, 0.50, 260, 540, AttractorLootRarity.Uncommon,
                "физика отражена: что было тормозом, стало разгоном",
                "управление инвертировано по курсу",
                Loot("mirror_shard", "Зеркальный осколок", AttractorLootRarity.Uncommon, 0.5, 1, 3),
                Loot("parity_core", "Ядро чётности", AttractorLootRarity.Rare, 0.15, 1, 1)),
            Make(AttractorAnomalyKind.SpacetimeKnot, "spacetime_knot", "Узел пространства-времени",
                "Петля, где прибытие случается раньше отправления, а журнал корабля спорит сам с собой.",
                0.75, 0.90, 2.0, 0.9, 0.35, 0.60, 420, 780, AttractorLootRarity.Rare,
                "время идёт по кругу, часы показывают вчера и завтра",
                "таймер забега идёт с ускорением",
                Loot("knot_thread", "Нить узла", AttractorLootRarity.Rare, 0.35, 1, 2),
                Loot("chrono_gear", "Хроно-шестерня", AttractorLootRarity.Legendary, 0.08, 1, 1)),
            Make(AttractorAnomalyKind.DarkTide, "dark_tide", "Тёмное течение",
                "Поток без источника тянет корабли в стороне от всех карт. Датчики видят пустоту и немного стыдятся.",
                0.30, 0.25, 1.5, 2.2, 0.65, 0.45, 220, 500, AttractorLootRarity.Uncommon,
                "течение несёт неизвестно куда, но очень уверенно",
                "курс сносит на один сектор в сторону",
                Loot("dark_sample", "Проба тёмного течения", AttractorLootRarity.Uncommon, 0.5, 1, 2),
                Loot("void_silt", "Ил пустоты", AttractorLootRarity.Rare, 0.1, 1, 1)),
            Make(AttractorAnomalyKind.TideMill, "tide_mill", "Приливные жернова",
                "Два массивных тела перемалывают всё между собой. Проходить нужно в такт, но такт никто не сообщил.",
                0.85, 0.15, 6.0, 1.0, 0.20, 0.65, 380, 700, AttractorLootRarity.Rare,
                "жернова мелют пространство и ваши планы",
                "каждые пять секунд корпус получает удар",
                Loot("mill_tooth", "Зуб жерновов", AttractorLootRarity.Rare, 0.3, 1, 2),
                Loot("tidal_alloy", "Приливный сплав", AttractorLootRarity.Rare, 0.4, 1, 3)),
            Make(AttractorAnomalyKind.EchoRift, "echo_rift", "Эхо-разлом",
                "Разлом повторяет корабль и его ошибки. Эхо-копия не отстаёт и иногда обгоняет.",
                0.60, 0.50, 4.5, 1.1, 0.50, 0.58, 340, 660, AttractorLootRarity.Rare,
                "разлом повторяет вас с задержкой и добавляет лишние кнопки",
                "эхо повторяет прошлый манёвр",
                Loot("echo_crystal", "Кристалл эха", AttractorLootRarity.Rare, 0.4, 1, 2),
                Loot("rift_dust", "Пыль разлома", AttractorLootRarity.Uncommon, 0.5, 1, 3)),
            Make(AttractorAnomalyKind.SingularCluster, "singular_cluster", "Сингулярное гроздье",
                "Несколько микроскопических чёрных дыр, которые ведут себя как стая голодных мошек.",
                1.00, 0.35, 7.0, 1.4, 0.25, 0.78, 600, 1100, AttractorLootRarity.Legendary,
                "крошечные сингулярности летают стаей и хихикают",
                "одно касание горизонта — забег окончен",
                Loot("singular_pearl", "Сингулярная жемчужина", AttractorLootRarity.Legendary, 0.22, 1, 1),
                Loot("event_dust", "Горизонтная пыль", AttractorLootRarity.Anomalous, 0.05, 1, 1)),
            Make(AttractorAnomalyKind.PhantomLens, "phantom_lens", "Гравитационная линза-обманка",
                "Линза показывает звёзды там, где их нет, и прячет опасность за красивой картинкой.",
                0.40, 0.20, 2.0, 0.7, 0.80, 0.42, 240, 520, AttractorLootRarity.Uncommon,
                "линза рисует несуществующие созвездия и улыбается",
                "ложные маркеры на карте",
                Loot("lens_fragment", "Осколок линзы", AttractorLootRarity.Uncommon, 0.45, 1, 2),
                Loot("mirage_glass", "Стекло миража", AttractorLootRarity.Rare, 0.12, 1, 1)),
            Make(AttractorAnomalyKind.ReverseHorizon, "reverse_horizon", "Обратный горизонт",
                "Событийный горизонт вывернут наружу: внутрь можно войти, но нельзя выйти… или наоборот.",
                0.90, 0.60, 5.0, 1.3, 0.30, 0.72, 520, 980, AttractorLootRarity.Legendary,
                "горизонт снаружи, внутри — космос, снаружи — тоже космос",
                "выход только через расчётную точку",
                Loot("horizon_rim", "Обод горизонта", AttractorLootRarity.Legendary, 0.2, 1, 1),
                Loot("mirror_ash", "Зеркальный пепел", AttractorLootRarity.Rare, 0.3, 1, 2)),
            Make(AttractorAnomalyKind.SensorWhisper, "sensor_whisper", "Пылевой шёпот",
                "Межзвёздная пыль складывается в шёпот прямо в телеметрии. Вред шёпоту от этого не уменьшается.",
                0.20, 0.40, 1.0, 0.5, 1.00, 0.30, 160, 380, AttractorLootRarity.Common,
                "датчики шепчут координатами, которых нет",
                "карта мерцает и врёт",
                Loot("dust_whisper", "Шёпот пыли", AttractorLootRarity.Common, 0.55, 1, 3),
                Loot("sensor_shard", "Осколок датчика", AttractorLootRarity.Common, 0.4, 1, 2)),
            Make(AttractorAnomalyKind.MassShear, "mass_shear", "Периодический сдвиг массы",
                "Масса корабля каждые несколько секунд меняется скачком. Инерция остаётся, а вот привычки — нет.",
                0.70, 0.30, 3.5, 1.5, 0.30, 0.52, 300, 600, AttractorLootRarity.Rare,
                "масса скачет, корабль дёргается, инвентарь гремит",
                "тяга и торможение работают рывками",
                Loot("shear_plate", "Плита сдвига", AttractorLootRarity.Rare, 0.35, 1, 2),
                Loot("mass_counterweight", "Противовес массы", AttractorLootRarity.Uncommon, 0.4, 1, 2)),
            Make(AttractorAnomalyKind.CompassHeresy, "compass_heresy", "Компасная ересь",
                "Все компасы указывают на разные «домы», и каждый из них звучит убедительно.",
                0.25, 0.20, 1.5, 0.8, 0.70, 0.38, 200, 460, AttractorLootRarity.Uncommon,
                "компас спорит с картой и побеждает",
                "стрелка компаса случайна в пределах сектора",
                Loot("heretic_needle", "Стрелка-еретик", AttractorLootRarity.Uncommon, 0.45, 1, 2),
                Loot("compass_ring", "Кольцо компаса", AttractorLootRarity.Rare, 0.1, 1, 1)),
        };
    }

    private static AttractorLootEntry Loot(
        string itemId,
        string title,
        AttractorLootRarity rarity,
        double chance,
        int minQuantity,
        int maxQuantity)
        => new(itemId, title, rarity, chance, minQuantity, maxQuantity);

    private static AttractorAnomalyDefinition Make(
        AttractorAnomalyKind kind,
        string id,
        string title,
        string description,
        double gravityShear,
        double timeDilation,
        double hullStress,
        double fuelDrain,
        double sensorNoise,
        double risk,
        int rewardMin,
        int rewardMax,
        AttractorLootRarity rarity,
        string creativeWarning,
        string speedrunTwist,
        params AttractorLootEntry[] loot)
        => new(
            kind,
            id,
            title,
            description,
            gravityShear,
            timeDilation,
            hullStress,
            fuelDrain,
            sensorNoise,
            risk,
            rewardMin,
            rewardMax,
            rarity,
            creativeWarning,
            speedrunTwist,
            Array.AsReadOnly(loot));
}
