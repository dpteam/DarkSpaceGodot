using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Alchemy;

/// <summary>Независимые домены сидов алхимии.</summary>
public enum AlchemyDomain : ulong
{
    /// <summary>Процедурные ресурсы: стихии, редкость, свойства.</summary>
    Resource = 1,

    /// <summary>Имена ресурсов.</summary>
    Naming = 2,

    /// <summary>Алхимические опыты и броски.</summary>
    Experiment = 3,

    /// <summary>Происхождение и контекст находки.</summary>
    Origin = 4,
}

/// <summary>
/// Иерархические stateless-сиды алхимии.
/// </summary>
/// <remarks>
/// <para>
/// Корневой сид выводится из <c>worldSeed</c>, тега <c>"alchemy"</c>, <see cref="ContentVersion"/>
/// и <see cref="RulesetVersion"/>. Тег не пересекается с legacy-генераторами («galaxy», «system»,
/// «planet», «orbit», «curiosities», «stationgen», «planets-extra»), поэтому модуль не сдвигает
/// существующие миры, golden-снимки и сейвы.
/// </para>
/// <para>
/// Сиды не зависят от порядка вызовов, системного ГПСЧ, часов, строковых хешей .NET
/// и культуры. Изменение каталогов или формул требует увеличить <see cref="ContentVersion"/>
/// или <see cref="RulesetVersion"/>: старые ресурсы перестанут совпадать.
/// </para>
/// </remarks>
public static class AlchemySeeds
{
    /// <summary>Версия контента каталогов (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил генерации и опытов (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: производный сид экземпляра ресурса.</summary>
    public const ulong PurposeResourceInstance = 1;

    /// <summary>Назначение: стабильный идентификатор ресурса.</summary>
    public const ulong PurposeResourceIdentity = 2;

    /// <summary>Назначение: имя ресурса.</summary>
    public const ulong PurposeResourceName = 3;

    /// <summary>Назначение: набор эффектов ресурса.</summary>
    public const ulong PurposeResourceEffects = 4;

    /// <summary>Назначение: бросок алхимического опыта.</summary>
    public const ulong PurposeExperimentRoll = 1;

    /// <summary>
    /// Возвращает корневой сид модуля из мирового сида, версии контента и версии правил.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("alchemy"),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>
    /// Вычисляет независимый сид по корню, домену, входному сиду, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="domain">Домен модуля.</param>
    /// <param name="seed">Входной сид (обычно мировой, ресурсный или экспериментальный).</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="index">Номер броска/слота; отрицательный трактуется как беззнаковый.</param>
    public static ulong For(ulong root, AlchemyDomain domain, ulong seed, ulong purpose, int index)
        => SeedHelper.Combine(
            root,
            (ulong)domain,
            seed,
            purpose,
            (ulong)(uint)index);

    /// <summary>Возвращает вероятность 0..9999 (базисные пункты) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10_000UL);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}