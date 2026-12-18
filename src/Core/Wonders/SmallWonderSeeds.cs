using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Статeless-домен сидов маленьких чудес: отдельная ветка мира, не пересекающаяся с диковинками,
/// событиями и генерацией систем.
/// </summary>
/// <remarks>
/// <para>
/// Сид зависит только от <c>(worldSeed, galaxyIndex, systemIndex, realm, siteIndex)</c> и версий
/// контента/правил. Никаких часов, системного ГПСЧ или строковых хешей платформы:
/// используется SplitMix64-смешивание <see cref="SeedHelper"/> и локальная функция <see cref="Mix"/>.
/// </para>
/// <para>
/// При изменении набора чудес или правил выбора увеличивайте <see cref="ContentVersion"/> или
/// <see cref="RulesetVersion"/>: старые сейвы останутся читаемыми, а новые площадки не будут
/// выдавать прежние комбинации.
/// </para>
/// </remarks>
public static class SmallWonderSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталога чудес.</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил выбора и срабатывания.</summary>
    public const int RulesetVersion = 1;

    /// <summary>Назначение: взвешенный выбор чуда для слота площадки.</summary>
    public const ulong PurposePick = 1;

    /// <summary>Назначение: производный сид экземпляра (позиция, варианты текста).</summary>
    public const ulong PurposeInstanceSeed = 2;

    /// <summary>Назначение: стабильный идентификатор экземпляра на площадке.</summary>
    public const ulong PurposeIdentity = 3;

    /// <summary>Назначение: сид самой площадки.</summary>
    public const ulong PurposeSiteSeed = 4;

    /// <summary>Тег домена, отделяющий чудеса от остальных подсистем.</summary>
    public const string DomainTag = "small-wonders";

    /// <summary>Возвращает корневой сид домена для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(DomainTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Упаковывает адрес площадки в стабильный ключ.</summary>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="realm">Пространство чуда.</param>
    /// <param name="siteIndex">Индекс площадки внутри пространства (станция, тело, зона).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы или пространство вне допустимых границ.</exception>
    public static ulong PackSite(int galaxyIndex, int systemIndex, SmallWonderRealm realm, int siteIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(galaxyIndex), galaxyIndex, "Индекс галактики должен быть 0–255.");
        }

        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (!Enum.IsDefined(typeof(SmallWonderRealm), realm))
        {
            throw new ArgumentOutOfRangeException(nameof(realm), realm, "Неизвестное пространство маленького чуда.");
        }

        if (siteIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(siteIndex), siteIndex, "Индекс площадки не может быть отрицательным.");
        }

        return SeedHelper.Combine(
            (ulong)(uint)galaxyIndex,
            (ulong)(uint)systemIndex,
            (ulong)(byte)realm,
            (ulong)(uint)siteIndex);
    }

    /// <summary>Выводит сид конкретного назначения из корня, площадки, пространства и слота.</summary>
    /// <param name="root">Корневой сид домена.</param>
    /// <param name="realm">Пространство чуда.</param>
    /// <param name="siteKey">Ключ площадки из <see cref="PackSite"/>.</param>
    /// <param name="purpose">Назначение (<c>Purpose*</c>).</param>
    /// <param name="index">Индекс слота; отрицательные значения приводятся к нулю.</param>
    public static ulong For(ulong root, SmallWonderRealm realm, ulong siteKey, ulong purpose, int index)
    {
        ulong safeIndex = index < 0 ? 0UL : (ulong)(uint)index;
        ulong h = Mix(root ^ Mix((ulong)(byte)realm + GoldenGamma));
        h = Mix(h ^ Mix(siteKey + GoldenGamma));
        h = Mix(h ^ Mix(purpose + GoldenGamma));
        return Mix(h ^ Mix(safeIndex + GoldenGamma));
    }

    /// <summary>Возвращает значение 0–9999 из хеша (базисные пункты).</summary>
    /// <param name="hash">Хеш из <see cref="For"/>.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10000UL);

    /// <summary>Смешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
