using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Religion;

/// <summary>Назначения stateless-сидов религиозного модуля.</summary>
public enum ReligionSeedPurpose : ulong
{
    /// <summary>Идентификатор религии.</summary>
    ReligionId = 1,

    /// <summary>Выбор архетипа религии.</summary>
    ArchetypePick = 2,

    /// <summary>Имя религии и эпитет.</summary>
    NamePick = 3,

    /// <summary>Число и состав божеств.</summary>
    DeityPick = 4,

    /// <summary>Имена божеств и духов.</summary>
    DeityName = 5,

    /// <summary>Отношения внутри пантеона.</summary>
    DeityRelation = 6,

    /// <summary>Догматы.</summary>
    DogmaPick = 7,

    /// <summary>Ценности.</summary>
    ValuePick = 8,

    /// <summary>Табу.</summary>
    TabooPick = 9,

    /// <summary>Праздники и календарь.</summary>
    HolidayPick = 10,

    /// <summary>Набор обрядов.</summary>
    RitualPick = 11,

    /// <summary>Символ веры и палитра.</summary>
    SymbolPick = 12,

    /// <summary>Описание и миф основания.</summary>
    LorePick = 13,

    /// <summary>Оси религии (строгость, воинственность, мистика, миссионерство).</summary>
    AxisPick = 14,

    /// <summary>Идентификатор организации.</summary>
    OrgId = 15,

    /// <summary>Выбор вида организации.</summary>
    OrgKindPick = 16,

    /// <summary>Имя организации.</summary>
    OrgName = 17,

    /// <summary>Структура духовенства.</summary>
    ClergyPick = 18,

    /// <summary>Экономика организации.</summary>
    OrgEconomy = 19,

    /// <summary>Политика и влияние организации.</summary>
    OrgPolitics = 20,

    /// <summary>Святость и коррупция.</summary>
    Sanctity = 21,

    /// <summary>Отношение организации к расам.</summary>
    RaceAttitude = 22,

    /// <summary>Скандалы и расследования.</summary>
    ScandalPick = 23,

    /// <summary>Идентификатор профиля веры.</summary>
    FaithId = 24,

    /// <summary>Набожность верующего.</summary>
    Devotion = 25,

    /// <summary>Сомнения верующего.</summary>
    Doubt = 26,

    /// <summary>Тайная ересь верующего.</summary>
    HeresyPick = 27,

    /// <summary>Базовая стойка между религиями.</summary>
    RelationBase = 28,

    /// <summary>Реакция верующего на событие.</summary>
    ReactionPick = 29,

    /// <summary>Реплика верующего.</summary>
    LinePick = 30,

    /// <summary>Событие религиозной жизни.</summary>
    EventPick = 31,

    /// <summary>Текст проповеди или слуха.</summary>
    SermonPick = 32,
}

/// <summary>
/// Иерархические stateless-сиды религиозного модуля (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion)</c> и кортежа
/// <c>(purpose, key, epoch, index)</c>. Религия, организация и профиль веры полностью
/// воспроизводятся по своим ключам: нет зависимости от порядка генерации, глобального ГПСЧ,
/// системных часов и строковых хешей платформы.
/// </remarks>
public static class ReligionSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента религиозного каталога (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Возвращает корневой сид религиозного модуля.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид религиозного модуля из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("religion"), safeContent);
    }

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (религия, город, профиль).</param>
    /// <param name="epoch">Номер эпохи/дня.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, ReligionSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong h = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        h = Mix(h ^ Mix(key + GoldenGamma));
        h = Mix(h ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        h = Mix(h ^ Mix((ulong)(uint)index + GoldenGamma));
        return h;
    }

    /// <summary>Приводит хеш к вероятности 0..999 permille.</summary>
    /// <param name="hash">Детерминированный хеш.</param>
    public static int Permille(ulong hash) => (int)(hash % 1000UL);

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

    /// <summary>Складывает пару ключей в симметричный ключ (меньший — в старшие 32 бита).</summary>
    /// <param name="first">Первый ключ.</param>
    /// <param name="second">Второй ключ.</param>
    public static ulong PackPair(ulong first, ulong second)
    {
        ulong low = first < second ? first : second;
        ulong high = first < second ? second : first;
        return Mix(low) ^ Mix(high + GoldenGamma);
    }

    /// <summary>
    /// Детерминированно выбирает <paramref name="count"/> различных индексов из <paramref name="total"/>.
    /// </summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности.</param>
    /// <param name="total">Общее число вариантов (0 — пустой результат).</param>
    /// <param name="count">Сколько индексов нужно (клампится в 0…<paramref name="total"/>).</param>
    public static int[] Select(ulong root, ReligionSeedPurpose purpose, ulong key, int total, int count)
    {
        if (total <= 0 || count <= 0)
        {
            return Array.Empty<int>();
        }

        int pick = Math.Min(count, total);
        var used = new bool[total];
        var result = new int[pick];
        for (int slot = 0; slot < pick; slot++)
        {
            int index = Range(For(root, purpose, key, 0L, slot), 0, total);
            while (used[index])
            {
                index = (index + 1) % total;
            }

            used[index] = true;
            result[slot] = index;
        }

        return result;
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
