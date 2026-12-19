using DarkSpace.Core.Utils;

namespace DarkSpace.Core.SkyEvents;

/// <summary>
/// Иерархические stateless-сиды событий неба (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, galaxyIndex, systemIndex, planetSeed, slotIndex, purpose)</c>
/// и не зависят от порядка вызовов, глобального ГПСЧ, часов реального времени, <c>Guid</c>,
/// строковых хешей .NET и культуры. Домен «skyevents» отдельный, поэтому генерация событий
/// неба не сдвигает существующие миры и golden-снимки.
/// </para>
/// <para>
/// Изменение формул или каталога типов требует увеличения <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: расписания неба перестанут совпадать.
/// </para>
/// </remarks>
public static class SkyEventSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталога событий неба (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил/формул планировщика (входит в корневой сид).</summary>
    /// <remarks>
    /// 2 — добавлены кулдауны категорий и редких событий (<see cref="SkyEventPlanConfig"/>),
    /// поэтому прежние расписания небо перестают совпадать: версия обязана расти.
    /// </remarks>
    public const int RulesetVersion = 2;

    /// <summary>Назначение: бросок «в этом слоте что-то есть».</summary>
    public const ulong PurposeSpawn = 1;

    /// <summary>Назначение: взвешенный выбор типа события.</summary>
    public const ulong PurposePick = 2;

    /// <summary>Назначение: сид экземпляра (окно, направление, высота, яркость, скорость).</summary>
    public const ulong PurposeInstanceSeed = 3;

    /// <summary>Назначение: стабильный идентификатор экземпляра.</summary>
    public const ulong PurposeIdentity = 4;

    /// <summary>Метка домена в корневом сиде.</summary>
    public const string DomainTag = "skyevents";

    /// <summary>
    /// Возвращает корневой сид событий неба из мирового сида и версий.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(DomainTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает индексы галактики и системы в 64-битный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    public static ulong PackSystem(int galaxyIndex, int systemIndex)
        => ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex;

    /// <summary>
    /// Вычисляет независимый сид решения по корню, ключу системы, сиду планеты, назначению и слоту.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="systemKey">Упакованный ключ системы (<see cref="PackSystem"/>).</param>
    /// <param name="planetSeed">Сид планеты из ядра.</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    /// <param name="slotIndex">Номер слота времени (может быть отрицательным — трактуется как беззнаковый).</param>
    public static ulong For(ulong root, ulong systemKey, ulong planetSeed, ulong purpose, long slotIndex)
    {
        ulong h = Mix(root ^ Mix(systemKey + GoldenGamma));
        h = Mix(h ^ Mix(planetSeed + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        h = Mix(h ^ Mix((ulong)slotIndex + GoldenGamma));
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