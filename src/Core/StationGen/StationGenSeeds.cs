using DarkSpace.Core.Utils;

namespace DarkSpace.Core.StationGen;

/// <summary>Домены независимых stateless-потоков генерации станций.</summary>
public enum StationGenDomain : ulong
{
    /// <summary>Планировка станции: тип, комнаты, этажи, связи, двери.</summary>
    Layout = 1,

    /// <summary>Наполнение комнат: слоты, подписи, вывески.</summary>
    Interior = 2,
}

/// <summary>
/// Иерархические stateless-сиды процедурных станций (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, galaxyIndex, systemIndex, stationIndex)</c> и не зависят от порядка
/// вызовов, глобального RNG, системных часов, строковых хешей .NET и культуры. Тег <c>"stationgen"</c>
/// не пересекается с legacy-генераторами («galaxy», «system», «planet», «orbit», «station-v2»),
/// поэтому генерация планировок не сдвигает существующие миры и golden-снимки.
/// </para>
/// <para>
/// Изменение формулы или каталогов требует увеличить <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: старые планировки перестанут совпадать.
/// </para>
/// </remarks>
public static class StationGenSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталогов станций и комнат (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Текущая версия правил генерации планировок (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: взвешенный выбор типа станции.</summary>
    public const ulong PurposeTypePick = 1;

    /// <summary>Назначение: корневой сид экземпляра станции (планировка, комнаты, геометрия).</summary>
    public const ulong PurposeLayoutSeed = 2;

    /// <summary>Назначение: имя станции и позывной.</summary>
    public const ulong PurposeName = 3;

    /// <summary>Назначение: стабильный идентификатор станции.</summary>
    public const ulong PurposeIdentity = 4;

    /// <summary>Назначение: наполнение комнат (слоты, вывески, подписи).</summary>
    public const ulong PurposeSlots = 5;

    /// <summary>Назначение: выбор имён комнат и вывесок.</summary>
    public const ulong PurposeRoomNames = 6;

    /// <summary>
    /// Возвращает корневой сид процедурных станций из мирового сида, версии контента и версии правил.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("stationgen"),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public static ulong PackLocation(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>
    /// Вычисляет независимый сид решения по корню, домену, ключу локации, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен генерации станций.</param>
    /// <param name="key">Упакованный ключ локации (<see cref="PackLocation"/>) или индекс комнаты.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер станции/слота/комнаты (отрицательный трактуется как беззнаковый).</param>
    public static ulong For(ulong root, StationGenDomain domain, ulong key, ulong purpose, int index)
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
