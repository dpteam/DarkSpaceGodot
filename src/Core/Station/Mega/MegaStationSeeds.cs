using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Домены независимых stateless-потоков мега-станций.</summary>
public enum MegaStationDomain : ulong
{
    /// <summary>Планировка: тип, тир, палубы, комнаты, связи.</summary>
    Layout = 1,

    /// <summary>Тайны, скрытые комнаты и подсказки.</summary>
    Secrets = 2,

    /// <summary>Имена станции, комнат, палуб и вывески.</summary>
    Naming = 3,

    /// <summary>Слухи, новости и СМИ станции.</summary>
    Feed = 4,

    /// <summary>Стриминг-план и оценка стоимости чанков.</summary>
    Streaming = 5,
}

/// <summary>
/// Иерархические stateless-сиды мега-станций. Изолированный тег <c>"megastation-v1"</c>
/// не пересекается с <c>"stationgen"</c> и legacy-тегами (<c>"galaxy"</c>, <c>"system"</c>,
/// <c>"planet"</c>, <c>"orbit"</c>, <c>"station-v2"</c>), поэтому golden-снимки не сдвигаются.
/// </summary>
public static class MegaStationSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Тег изолированного пространства сидов мега-станций.</summary>
    public const string SeedTag = "megastation-v1";

    /// <summary>Версия контента каталогов мега-станций (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил генерации мега-станций (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: корневой сид экземпляра станции.</summary>
    public const ulong PurposeStationSeed = 1;

    /// <summary>Назначение: взвешенный выбор типа станции.</summary>
    public const ulong PurposeTypePick = 2;

    /// <summary>Назначение: выбор тира/размера.</summary>
    public const ulong PurposeTier = 3;

    /// <summary>Назначение: фракция, культура, религия, тех/богатство.</summary>
    public const ulong PurposeIdentity = 4;

    /// <summary>Назначение: подбор комнат.</summary>
    public const ulong PurposeRooms = 5;

    /// <summary>Назначение: геометрия комнат на палубах.</summary>
    public const ulong PurposeLayout = 6;

    /// <summary>Назначение: связи и коридоры.</summary>
    public const ulong PurposeConnections = 7;

    /// <summary>Назначение: наполнение комнат и слоты.</summary>
    public const ulong PurposeSlots = 8;

    /// <summary>Назначение: имя станции, позывные и регистрационный код.</summary>
    public const ulong PurposeName = 9;

    /// <summary>Возвращает корневой сид мега-станций из мирового сида, версии контента и правил.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(SeedTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики (0–4095).</param>
    public static ulong PackLocation(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>Вычисляет независимый сид решения по корню, домену, ключу, назначению и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен генерации.</param>
    /// <param name="key">Упакованный ключ локации или индекс комнаты/тайны.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Индекс станции/комнаты/тайны.</param>
    public static ulong For(ulong root, MegaStationDomain domain, ulong key, ulong purpose, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)domain + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Возвращает вероятность 0..9999 (базисные пункты) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10000UL);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
