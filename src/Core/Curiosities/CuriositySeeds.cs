using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Curiosities;

/// <summary>Домены независимых stateless-потоков диковинок.</summary>
public enum CuriosityDomain : ulong
{
    /// <summary>Космические объекты (выбор, слоты, орбиты, идентификаторы).</summary>
    SpaceObject = 1,

    /// <summary>Аномальные планеты (выбор, слоты, идентификаторы).</summary>
    PlanetAnomaly = 2,
}

/// <summary>
/// Иерархические stateless-сиды диковинок космоса (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// <para>
/// Сиды полностью выводятся из <c>(worldSeed, galaxyIndex, systemIndex, bodyIndex, slot)</c>
/// и не зависят от порядка вызовов, глобального RNG, строковых хешей .NET или культуры.
/// Они не пересекаются с сидами legacy-генераторов («galaxy», «system», «planet», «orbit»),
/// поэтому генерация диковинок не сдвигает существующие миры и golden-снимки.
/// </para>
/// <para>
/// Изменение формулы или версий требует увеличить <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: старые сиды и находки перестанут совпадать.
/// </para>
/// </remarks>
public static class CuriositySeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталогов диковинок (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Текущая версия правил генерации (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: бросок появления космического объекта в слоте.</summary>
    public const ulong PurposeSpaceSpawn = 1;

    /// <summary>Назначение: взвешенный выбор типа космического объекта.</summary>
    public const ulong PurposeSpacePick = 2;

    /// <summary>Назначение: сид экземпляра космического объекта (имя, радиус, орбита).</summary>
    public const ulong PurposeSpaceInstanceSeed = 3;

    /// <summary>Назначение: стабильный идентификатор экземпляра космического объекта.</summary>
    public const ulong PurposeSpaceIdentity = 4;

    /// <summary>Назначение: бросок появления аномальной планеты в теле-слоте.</summary>
    public const ulong PurposePlanetSpawn = 10;

    /// <summary>Назначение: взвешенный выбор типа аномальной планеты.</summary>
    public const ulong PurposePlanetPick = 11;

    /// <summary>Назначение: сид экземпляра аномальной планеты (имя, описание).</summary>
    public const ulong PurposePlanetInstanceSeed = 12;

    /// <summary>Назначение: стабильный идентификатор экземпляра аномальной планеты.</summary>
    public const ulong PurposePlanetIdentity = 13;

    /// <summary>
    /// Возвращает корневой сид диковинок из мирового сида, версии контента и версии правил.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("curiosities"),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public static ulong PackSystem(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>
    /// Вычисляет независимый сид решения по корню, домену, ключу системы, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен диковинок.</param>
    /// <param name="key">Упакованный ключ системы (<see cref="PackSystem"/>) или индекс тела.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер слота/броска (неотрицательный; отрицательный трактуется как беззнаковый).</param>
    public static ulong For(ulong root, CuriosityDomain domain, ulong key, ulong purpose, int index)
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
