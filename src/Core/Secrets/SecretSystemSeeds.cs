using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Иерархические stateless-сиды секретных систем (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Сиды выводятся из <c>(worldSeed, contentVersion, rulesetVersion, ключ секрета, назначение,
/// индекс)</c> и не зависят от порядка вызовов, глобального ГПСЧ, часов реального времени,
/// глобальных идентификаторов, строковых хешей .NET и текущей культуры.
/// </para>
/// <para>
/// Домен <c>"secrets"</c> отделён от доменов генерации, космических событий и планетных диковин,
/// поэтому модуль не сдвигает существующие миры и golden-снимки. Изменение формул или каталога
/// требует увеличить <see cref="ContentVersion"/> или <see cref="RulesetVersion"/>.
/// </para>
/// </remarks>
public static class SecretSystemSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталога секретов (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил доступа и наград (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Метка домена в корневом сиде.</summary>
    public const string DomainTag = "secrets";

    /// <summary>Назначение: выбор координат секретной системы.</summary>
    public const ulong PurposeLocation = 1;

    /// <summary>Назначение: выбор слуха-подсказки.</summary>
    public const ulong PurposeRumor = 2;

    /// <summary>Назначение: бросок «сколько находок выдаёт тело».</summary>
    public const ulong PurposeLootRoll = 3;

    /// <summary>Назначение: выбор конкретной находки в каталоге лута.</summary>
    public const ulong PurposeLootPick = 4;

    /// <summary>Назначение: выбор награды за событие.</summary>
    public const ulong PurposeReward = 5;

    /// <summary>Назначение: стабильный идентификатор экземпляра/визита.</summary>
    public const ulong PurposeIdentity = 6;

    /// <summary>Назначение: размытие дистанции и направления в слухах.</summary>
    public const ulong PurposeHintFuzz = 7;

    /// <summary>Назначение: magnitude последствий разрушения/терраформинга.</summary>
    public const ulong PurposeConsequence = 8;

    /// <summary>Возвращает корневой сид секретов из мирового сида и версий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(DomainTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>
    /// Вычисляет независимый сид решения по корню, ключу секрета, назначению и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="key">Ключ секрета/слота (<see cref="PackText"/>, номер слота или тела).</param>
    /// <param name="purpose">Числовой код назначения.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, ulong key, ulong purpose, int index)
    {
        ulong h = Mix(root ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Детерминированный 64-битный ключ из строки (FNV-1a через <see cref="SeedHelper"/>).</summary>
    /// <param name="text">Строка (идентификатор секрета, тела, предмета).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public static ulong PackText(string text) => SeedHelper.FromString(text);

    /// <summary>Возвращает значение 0..99 (проценты) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Percent(ulong hash) => (int)(hash % 100UL);

    /// <summary>Возвращает значение 0..999 (промилле) из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
