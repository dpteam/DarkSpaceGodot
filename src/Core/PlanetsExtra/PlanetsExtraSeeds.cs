using DarkSpace.Core.Utils;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Домены независимых stateless-потоков планетных диковин.</summary>
public enum PlanetsExtraDomain : ulong
{
    /// <summary>Планемо (планеты-сироты): появление, тип, орбита, награда.</summary>
    Planemo = 1,

    /// <summary>Структуры и руины на поверхности.</summary>
    Structure = 2,

    /// <summary>Поселения, культуры, соцсети и реакции местных.</summary>
    Settlement = 3,

    /// <summary>
    /// Производные данные планеты-сироты для интеграции: исследования, контракты, стоянки и
    /// посадочная площадка. Отдельный домен не сдвигает уже сгенерированные планеты-сироты.
    /// </summary>
    Survey = 4,
}

/// <summary>
/// Иерархические stateless-сиды планетных диковин (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, galaxyIndex, systemIndex, bodyIndex, slot)</c> и не зависят от порядка
/// вызовов, глобального RNG, системных часов, строковых хешей .NET и культуры. Тег <c>"planets-extra"</c>
/// не пересекается с legacy-генераторами («galaxy», «system», «planet», «orbit», «curiosities»,
/// «stationgen»), поэтому модуль не сдвигает существующие миры и golden-снимки.
/// </para>
/// <para>
/// Изменение формулы или каталогов требует увеличить <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: старые находки перестанут совпадать.
/// </para>
/// </remarks>
public static class PlanetsExtraSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталогов модуля (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил генерации модуля (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: бросок появления планеты-сироты в слоте.</summary>
    public const ulong PurposePlanemoSpawn = 1;

    /// <summary>Назначение: взвешенный выбор архетипа планеты-сироты.</summary>
    public const ulong PurposePlanemoPick = 2;

    /// <summary>Назначение: сид экземпляра планеты-сироты (имя, радиус, температура, дрейф).</summary>
    public const ulong PurposePlanemoInstanceSeed = 3;

    /// <summary>Назначение: стабильный идентификатор планеты-сироты.</summary>
    public const ulong PurposePlanemoIdentity = 4;

    /// <summary>Назначение: 50/50-бросок «находка или пустышка».</summary>
    public const ulong PurposePlanemoLootRoll = 5;

    /// <summary>Назначение: взвешенный выбор награды/пустышки.</summary>
    public const ulong PurposePlanemoLootPick = 6;

    /// <summary>Назначение: бросок появления структуры/руины в слоте.</summary>
    public const ulong PurposeStructureSpawn = 10;

    /// <summary>Назначение: взвешенный выбор типа структуры под биом.</summary>
    public const ulong PurposeStructurePick = 11;

    /// <summary>Назначение: сид экземпляра структуры (размер, координаты, состояние).</summary>
    public const ulong PurposeStructureInstanceSeed = 12;

    /// <summary>Назначение: стабильный идентификатор структуры.</summary>
    public const ulong PurposeStructureIdentity = 13;

    /// <summary>Назначение: бросок появления поселения в слоте.</summary>
    public const ulong PurposeSettlementSpawn = 20;

    /// <summary>Назначение: взвешенный выбор типа поселения.</summary>
    public const ulong PurposeSettlementKindPick = 21;

    /// <summary>Назначение: сид экземпляра поселения.</summary>
    public const ulong PurposeSettlementInstanceSeed = 22;

    /// <summary>Назначение: стабильный идентификатор поселения.</summary>
    public const ulong PurposeSettlementIdentity = 23;

    /// <summary>Назначение: выбор реакции, тона и реплик местных.</summary>
    public const ulong PurposeSettlementReaction = 24;

    /// <summary>Назначение: оценочная ценность исследования планеты-сироты.</summary>
    public const ulong PurposeSurveyResearchValue = 1;

    /// <summary>Назначение: направление исследования и строки отчёта.</summary>
    public const ulong PurposeSurveyResearchLines = 2;

    /// <summary>Назначение: контракт на находку планеты-сироты.</summary>
    public const ulong PurposeSurveyContract = 3;

    /// <summary>Назначение: стоянка/база на заявленной планете-сироте.</summary>
    public const ulong PurposeSurveyBaseSite = 4;

    /// <summary>Назначение: посадочная площадка на поверхности планеты-сироты.</summary>
    public const ulong PurposeSurveyLandingSite = 5;

    /// <summary>Назначение: стабильный идентификатор производных данных.</summary>
    public const ulong PurposeSurveyIdentity = 6;

    /// <summary>
    /// Возвращает корневой сид модуля из мирового сида, версии контента и версии правил.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("planets-extra"),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public static ulong PackSystem(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>Упаковывает систему и индекс тела (планеты) в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="bodyIndex">Индекс тела в системе.</param>
    public static ulong PackBody(int galaxyIndex, int systemIndex, int bodyIndex)
        => ((ulong)(uint)galaxyIndex << 40) | ((ulong)(uint)(systemIndex & 0xFFFF) << 24) | (uint)bodyIndex;

    /// <summary>
    /// Вычисляет независимый сид решения по корню, домену, ключу, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен модуля.</param>
    /// <param name="key">Упакованный ключ системы/тела (<see cref="PackSystem"/>, <see cref="PackBody"/>) или индекс.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер слота/броска (отрицательный трактуется как беззнаковый).</param>
    public static ulong For(ulong root, PlanetsExtraDomain domain, ulong key, ulong purpose, int index)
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