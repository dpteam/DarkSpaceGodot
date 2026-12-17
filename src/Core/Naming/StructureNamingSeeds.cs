using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Naming;

/// <summary>Назначения независимых сидов генератора названий построек.</summary>
public enum StructureNameSeedPurpose : ulong
{
    /// <summary>Выбор шаблона названия.</summary>
    Pattern = 1,

    /// <summary>Выбор головного существительного.</summary>
    Noun = 2,

    /// <summary>Выбор прилагательного.</summary>
    Adjective = 3,

    /// <summary>Выбор оборота в родительном падеже.</summary>
    Genitive = 4,

    /// <summary>Выбор прозвища в кавычках.</summary>
    Alias = 5,

    /// <summary>Выбор посвящения после «имени».</summary>
    Dedication = 6,

    /// <summary>Выбор номера объекта.</summary>
    Number = 7,
}

/// <summary>
/// Иерархические stateless-сиды модуля процедурных названий построек (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Корень выводится из <c>(worldSeed, contentVersion)</c> и строкового тега <c>structure-names</c>.
/// Бросок зависит только от <c>(root, kind, entityHash, purpose, attempt)</c>, поэтому имя
/// воспроизводится при стриминге и не зависит от порядка генерации других сущностей.
/// Модуль не использует системные часы, ГПСЧ платформы, глобальные идентификаторы и
/// culture-зависимые хеши.
/// </remarks>
public static class StructureNamingSeeds
{
    /// <summary>Текущая версия контента словарей и шаблонов (входит в корневой сид).</summary>
    public const int ContentVersion = StructureNameCatalog.ContentVersion;

    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Возвращает корневой сид модуля названий для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(worldSeed, SeedHelper.FromString("structure-names"), (ulong)ContentVersion);

    /// <summary>Вычисляет независимый сид броска для сущности.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="entityHash">Детерминированный хеш идентификатора сущности.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="attempt">Номер попытки (0 — основная; больше — обход коллизий реестра).</param>
    public static ulong For(
        ulong root,
        StructureKind kind,
        ulong entityHash,
        StructureNameSeedPurpose purpose,
        int attempt)
    {
        ulong h = Mix(root ^ Mix((ulong)(uint)(int)kind + GoldenGamma));
        h = Mix(h ^ Mix(entityHash + GoldenGamma));
        h = Mix(h ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)attempt + GoldenGamma));
        return h;
    }

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
