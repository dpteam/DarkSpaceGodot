using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Независимые stateless-домены редких галактических объектов.</summary>
public enum GalacticWonderDomain : ulong
{
    /// <summary>Двойные звёзды и их орбиты.</summary>
    BinaryStar = 1,

    /// <summary>Редкие объекты: чёрные дыры, червоточины, диски, кометы, пояса, фон.</summary>
    Wonder = 2,

    /// <summary>Центр галактики, его существо и градиент фона.</summary>
    GalacticCenter = 3,

    /// <summary>Категории планет в духе Spore.</summary>
    PlanetClass = 4,
}

/// <summary>
/// Иерархические stateless-сиды редких галактических объектов.
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, galaxyIndex, systemIndex, bodyIndex, слот)</c> и не зависят от
/// порядка вызовов, системных часов, системного ГПСЧ, строковых хешей .NET и текущей культуры.
/// Тег <c>"galactic-wonders"</c> не пересекается с генераторами
/// <c>galaxy</c>, <c>system</c>, <c>planet</c>, <c>orbit</c>, <c>planets-extra</c> и <c>exotic</c>,
/// поэтому модуль не сдвигает существующие миры и golden-снимки.
/// </para>
/// <para>
/// Изменение формул или каталогов требует увеличить <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: прежние открытия перестанут совпадать.
/// </para>
/// </remarks>
public static class GalacticWonderSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталогов модуля (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил генерации модуля (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: выбор типа двойной звезды по весам.</summary>
    public const ulong PurposeBinaryType = 1;

    /// <summary>Назначение: параметры орбиты двойной звезды (разделение, эксцентриситет, наклон).</summary>
    public const ulong PurposeBinaryOrbit = 2;

    /// <summary>Назначение: стабильный идентификатор двойной звезды.</summary>
    public const ulong PurposeBinaryIdentity = 3;

    /// <summary>Назначение: бросок появления редкого объекта в слоте системы.</summary>
    public const ulong PurposeWonderSpawn = 10;

    /// <summary>Назначение: взвешенный выбор вида редкого объекта.</summary>
    public const ulong PurposeWonderPick = 11;

    /// <summary>Назначение: сид экземпляра редкого объекта (позиция, радиус, вращение).</summary>
    public const ulong PurposeWonderInstanceSeed = 12;

    /// <summary>Назначение: стабильный идентификатор экземпляра редкого объекта.</summary>
    public const ulong PurposeWonderIdentity = 13;

    /// <summary>Назначение: параметры протопланетного диска.</summary>
    public const ulong PurposeDisk = 14;

    /// <summary>Назначение: коллапс протопланетного диска в систему.</summary>
    public const ulong PurposeDiskCollapse = 15;

    /// <summary>Назначение: связывание двух червоточин в пару.</summary>
    public const ulong PurposeWormholeLink = 16;

    /// <summary>Назначение: имя и реплики существа в центре галактики.</summary>
    public const ulong PurposeCenterEntity = 20;

    /// <summary>Назначение: награда и исход встречи в центре галактики.</summary>
    public const ulong PurposeCenterReward = 21;

    /// <summary>Назначение: бросок категории планеты (T0–T3/особая).</summary>
    public const ulong PurposePlanetTier = 30;

    /// <summary>Назначение: взвешенный выбор подтипа планеты.</summary>
    public const ulong PurposePlanetSubtype = 31;

    /// <summary>Назначение: сид экземпляра категории планеты (температура, состав, палитра).</summary>
    public const ulong PurposePlanetInstanceSeed = 32;

    /// <summary>Назначение: стабильный идентификатор категории планеты.</summary>
    public const ulong PurposePlanetIdentity = 33;

    /// <summary>Возвращает корневой сид модуля из мирового сида, версии контента и версии правил.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("galactic-wonders"),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public static ulong PackSystem(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>Упаковывает систему и индекс тела (планеты) в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="bodyIndex">Индекс тела в системе.</param>
    public static ulong PackBody(int galaxyIndex, int systemIndex, int bodyIndex)
        => ((ulong)(uint)galaxyIndex << 40) | ((ulong)(uint)(systemIndex & 0xFFFF) << 24) | (uint)bodyIndex;

    /// <summary>Вычисляет независимый сид решения по корню, домену, ключу, назначению и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен модуля.</param>
    /// <param name="key">Упакованный ключ системы/тела или индекс.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер слота/броска (отрицательный трактуется как беззнаковый).</param>
    public static ulong For(ulong root, GalacticWonderDomain domain, ulong key, ulong purpose, int index)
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