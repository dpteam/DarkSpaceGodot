using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Population;

/// <summary>Назначения детерминированных бросков модуля населения.</summary>
public enum PopulationSeedPurpose : ulong
{
    /// <summary>Сид места по строковому ключу/параметрам.</summary>
    SiteSeed = 1,

    /// <summary>Размер населённого места.</summary>
    SizeClass = 2,

    /// <summary>Выбор доминирующей расы.</summary>
    DominantRace = 3,

    /// <summary>Веса/доли рас.</summary>
    RaceShare = 4,

    /// <summary>Выбор меньшинств.</summary>
    MinorityRace = 5,

    /// <summary>Доля культуры.</summary>
    CultureShare = 6,

    /// <summary>Доля фракции.</summary>
    FactionShare = 7,

    /// <summary>Выбор квартала.</summary>
    District = 8,

    /// <summary>Тип анклава.</summary>
    Enclave = 9,

    /// <summary>Группа визитёров/редкая встреча.</summary>
    VisitorGroup = 10,

    /// <summary>Культурно-политическая тема напряжения.</summary>
    Tension = 11,

    /// <summary>Раса участника по слоту.</summary>
    MemberRace = 12,

    /// <summary>Квартал участника по слоту.</summary>
    MemberDistrict = 13,

    /// <summary>Архетип/роль участника.</summary>
    MemberArchetype = 14,

    /// <summary>Особая роль (посол/жрец/контрабандист и т.п.).</summary>
    MemberNotable = 15,

    /// <summary>Внешность участника.</summary>
    MemberAppearance = 16,

    /// <summary>Имя/позывной участника.</summary>
    MemberName = 17,

    /// <summary>Голос и темп речи участника.</summary>
    MemberVoice = 18,

    /// <summary>Расписание и якоря участника.</summary>
    MemberSchedule = 19,

    /// <summary>Отношения участника к игроку/расам/фракциям.</summary>
    MemberRelation = 20,

    /// <summary>Реплики/темы/слухи/торговля/услуги участника.</summary>
    MemberDialogue = 21,

    /// <summary>Якорь/позиция внутри ячейки.</summary>
    AnchorPlacement = 22,

    /// <summary>Стриминг/LOD-приоритет.</summary>
    LodPick = 23,

    /// <summary>Ключ ячейки/этажа.</summary>
    CellLayout = 24,

    /// <summary>Независимая соль для версии/совместимости.</summary>
    DomainSalt = 25,
}

/// <summary>
/// Иерархические stateless-сиды модуля населения (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion)</c> и кортежа <c>(purpose, key, epoch, index)</c>.
/// Модуль не использует системные часы, <see cref="System.Random"/>, <see cref="Guid"/>,
/// <c>GetHashCode</c> или строковые хеши платформы; одинаковый запрос всегда даёт одинаковый результат.
/// </remarks>
public static class PopulationSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталога населения (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Возвращает корневой сид модуля населения.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид модуля населения из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("population"), safeContent);
    }

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (место, слот, раса).</param>
    /// <param name="epoch">Номер эпохи/варианта.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, PopulationSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong hash = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        hash = Mix(hash ^ Mix(key + GoldenGamma));
        hash = Mix(hash ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        hash = Mix(hash ^ Mix((ulong)(uint)index + GoldenGamma));
        return hash;
    }

    /// <summary>Приводит хеш к вероятности 0…999 промилле.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

    /// <summary>Приводит хеш к вероятности 0…9999 базисных пунктов.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int BasisPoints(ulong hash) => (int)(hash % 10000UL);

    /// <summary>Приводит хеш к целому в диапазоне [<paramref name="minInclusive"/>; <paramref name="maxExclusive"/>).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="minInclusive">Нижняя граница включительно.</param>
    /// <param name="maxExclusive">Верхняя граница исключительно.</param>
    public static int Range(ulong hash, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        ulong range = (ulong)(maxExclusive - minInclusive);
        return minInclusive + (int)(hash % range);
    }

    /// <summary>Приводит хеш к вещественному числу в диапазоне [0; 1).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static float Unit(ulong hash) => (float)((hash >> 11) * (1.0 / 9007199254740992.0));

    /// <summary>Приводит хеш к вещественному числу в диапазоне [<paramref name="min"/>; <paramref name="max"/>).</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    /// <param name="min">Нижняя граница.</param>
    /// <param name="max">Верхняя граница.</param>
    public static float Range(ulong hash, float min, float max) => min + (Unit(hash) * (max - min));

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>Возвращает ненулевой сид (нулевое значение заменяется на 1).</summary>
    /// <param name="value">Исходное значение.</param>
    public static ulong NonZero(ulong value) => value == 0UL ? 1UL : value;
}
