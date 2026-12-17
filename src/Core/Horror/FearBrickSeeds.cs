using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Изолированные детерминированные сиды модуля «Страх и кирпичи».
/// </summary>
/// <remarks>
/// <para>
/// Все потоки выводятся из <c>(worldSeed, playerId, tick, seedSalt)</c> и отдельного строкового
/// тега <see cref="Tag"/> = <c>"fear-bricks"</c>, поэтому не пересекаются с сидами
/// <see cref="HorrorSeeds"/> и других подсистем. Системные часы, системный ГПСЧ и строковые
/// хеши .NET не используются.
/// </para>
/// <para>
/// Формула зафиксирована: изменение правил или каталога должно отражаться в
/// <see cref="ContentVersion"/>, который также подмешивается в поток всплеска.
/// </para>
/// </remarks>
public static class FearBrickSeeds
{
    /// <summary>Строковый тег изоляции модуля в дереве сидов.</summary>
    public const string Tag = "fear-bricks";

    /// <summary>Версия контента/правил «кирпичных» сидов.</summary>
    public const int ContentVersion = 1;

    /// <summary>Назначение: сид эпизода.</summary>
    public const ulong PurposeEpisode = 1;

    /// <summary>Назначение: сид всплеска спавна.</summary>
    public const ulong PurposeBurst = 2;

    /// <summary>Назначение: сид кирпича внутри всплеска.</summary>
    public const ulong PurposeBrick = 3;

    /// <summary>Назначение: сид реплик и шаблонов.</summary>
    public const ulong PurposeLines = 4;

    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;
    private const double UnitScale = 1.0 / 9007199254740992.0; // 1 / 2^53

    /// <summary>Корневой сид модуля от мирового сида (с изолированным тегом).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public static ulong Root(ulong worldSeed) => SeedHelper.Combine(worldSeed, Tag);

    /// <summary>
    /// Вычисляет базовый сид тика от мирового сида, игрока, тика и соли.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="playerId">Идентификатор игрока/пилота.</param>
    /// <param name="tick">Игровой тик/секунда (отрицательные значения приводятся к 0).</param>
    /// <param name="seedSalt">Дополнительная соль эпизода/вызова.</param>
    public static ulong For(ulong worldSeed, ulong playerId, long tick, ulong seedSalt)
    {
        ulong safeTick = tick < 0 ? 0UL : (ulong)tick;
        ulong hash = Mix(Root(worldSeed) ^ Mix(playerId + GoldenGamma));
        hash = Mix(hash ^ Mix(safeTick + GoldenGamma));
        hash = Mix(hash ^ Mix(seedSalt + GoldenGamma));
        return Mix(hash ^ Mix((ulong)ContentVersion + GoldenGamma));
    }

    /// <summary>Выводит сид назначения из базового сида тика.</summary>
    /// <param name="baseSeed">Базовый сид (например, результат <see cref="For"/>).</param>
    /// <param name="purpose">Числовой код назначения (<c>Purpose*</c>).</param>
    public static ulong ForPurpose(ulong baseSeed, ulong purpose)
        => Mix(baseSeed ^ Mix(purpose + GoldenGamma));

    /// <summary>Выводит сид кирпича по индексу внутри всплеска.</summary>
    /// <param name="burstSeed">Сид всплеска.</param>
    /// <param name="index">Индекс кирпича (отрицательные значения приводятся к 0).</param>
    public static ulong ForBrick(ulong burstSeed, int index)
    {
        ulong safeIndex = index < 0 ? 0UL : (ulong)index;
        return Mix(burstSeed ^ Mix(safeIndex + GoldenGamma));
    }

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>Возвращает промилле 0..999 из хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Возвращает равномерное число [0; 1) из 64-битного хеша.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static double Unit01(ulong hash) => (hash >> 11) * UnitScale;
}
