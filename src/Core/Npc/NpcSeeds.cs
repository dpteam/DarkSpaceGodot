using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Npc;

/// <summary>Назначения stateless-сидов модуля NPC и отношений рас.</summary>
public enum NpcSeedPurpose : ulong
{
    /// <summary>Идентификатор профиля NPC.</summary>
    ProfileId = 1,

    /// <summary>Выбор архетипа.</summary>
    ArchetypePick = 2,

    /// <summary>Генерация имён.</summary>
    NamePick = 3,

    /// <summary>Позывной/прозвище.</summary>
    CallsignPick = 4,

    /// <summary>Разброс черт характера.</summary>
    TraitVariance = 5,

    /// <summary>Выбор идеологии.</summary>
    IdeologyPick = 6,

    /// <summary>Выбор настроения.</summary>
    MoodPick = 7,

    /// <summary>Биография.</summary>
    BioPick = 8,

    /// <summary>Убеждения.</summary>
    BeliefPick = 9,

    /// <summary>Предпочтения.</summary>
    PreferencePick = 10,

    /// <summary>Непредпочтения.</summary>
    DislikePick = 11,

    /// <summary>Политические взгляды.</summary>
    OpinionPick = 12,

    /// <summary>Выбор реплики.</summary>
    DialoguePick = 13,

    /// <summary>Реакция на игрока/событие.</summary>
    ReactionPick = 14,

    /// <summary>Возраст и прочие детали профиля.</summary>
    DetailPick = 15,

    /// <summary>Базовое отношение двух рас.</summary>
    RaceRelation = 16,

    /// <summary>Имя процедурной расы.</summary>
    RaceName = 17,

    /// <summary>Базовое отношение расы к игроку.</summary>
    RaceStanding = 18,

    /// <summary>Выбор поселения.</summary>
    SettlementPick = 19,
}

/// <summary>
/// Иерархические stateless-сиды модуля NPC (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion)</c> и кортежа <c>(purpose, key, epoch, index)</c>.
/// Профиль NPC полностью воспроизводится по <c>(worldSeed, faction/race, npcSeed)</c>: нет
/// зависимости от порядка генерации, глобального ГПСЧ, системных часов и строковых хешей платформы.
/// </remarks>
public static class NpcSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента каталога NPC (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Возвращает корневой сид модуля NPC.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид модуля NPC из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("npc"), safeContent);
    }

    /// <summary>Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (NPC, фракция, пара рас).</param>
    /// <param name="epoch">Номер эпохи/секунды.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, NpcSeedPurpose purpose, ulong key, long epoch, int index)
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
    /// <remarks>Пустой диапазон (<paramref name="maxExclusive"/> ≤ <paramref name="minInclusive"/>) возвращает нижнюю границу.</remarks>
    public static int Range(ulong hash, int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        ulong range = (ulong)(maxExclusive - minInclusive);
        return minInclusive + (int)(hash % range);
    }

    /// <summary>Складывает пару индексов рас в симметричный ключ.</summary>
    /// <param name="first">Первый индекс расы.</param>
    /// <param name="second">Второй индекс расы.</param>
    public static ulong PackRacePair(int first, int second)
    {
        int low = first < second ? first : second;
        int high = first < second ? second : first;
        return ((ulong)(uint)low << 32) | (uint)high;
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
