using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Quests;

/// <summary>Назначения stateless-сидов модуля заданий.</summary>
public enum QuestSeedPurpose : ulong
{
    /// <summary>Выбор типа задания для слота.</summary>
    TypePick = 1,

    /// <summary>Выбор определения из каталога.</summary>
    DefinitionPick = 2,

    /// <summary>Генерация идентификатора предложения.</summary>
    OfferId = 3,

    /// <summary>Джиттер награды/срока.</summary>
    Jitter = 4,

    /// <summary>Выбор темы личного поручения.</summary>
    PersonalTheme = 5,

    /// <summary>Текст личного поручения.</summary>
    PersonalText = 6,

    /// <summary>Выбор динамической/сезонной активности.</summary>
    ActivityPick = 7,

    /// <summary>Выбор сюжетной главы.</summary>
    StoryPick = 8,

    /// <summary>Предмет-награда или подарок.</summary>
    RewardItem = 9,

    /// <summary>Идентификатор состояния/записи журнала.</summary>
    StateIdentity = 10,

    /// <summary>Локальные координаты якоря/метки в бесшовном мире.</summary>
    Anchor = 11,

    /// <summary>Выбор реплики/тона NPC.</summary>
    DialoguePick = 12,

    /// <summary>Выбор сезонного события.</summary>
    SeasonalPick = 13,
}

/// <summary>
/// Иерархические stateless-сиды модуля заданий (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Корень выводится из <c>(worldSeed, contentVersion)</c>, все броски — из кортежа
/// <c>(purpose, key, epoch, index)</c>. Модуль не использует системные часы, ГПСЧ платформы,
/// глобальные идентификаторы и строковые хеши платформы.
/// Изолированные сиды слотов означают, что выдача/скрытие одного предложения не сдвигает
/// остальные предложения и не меняет детерминизм мира.
/// </remarks>
public static class QuestSeeds
{
    /// <summary>Текущая версия контента каталога заданий (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Возвращает корневой сид модуля заданий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид модуля из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("quests"), safeContent);
    }

    /// <summary>Вычисляет независимый сид решения.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (сайт, NPC, фракция).</param>
    /// <param name="epoch">Эпоха/игровая секунда/сезон.</param>
    /// <param name="index">Номер броска или слота.</param>
    public static ulong For(ulong root, QuestSeedPurpose purpose, ulong key, long epoch, int index)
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

    /// <summary>Складывает два 32-битных ключа в один 64-битный (порядок фиксирован).</summary>
    /// <param name="high">Старшая часть.</param>
    /// <param name="low">Младшая часть.</param>
    public static ulong Pack(int high, int low)
        => ((ulong)(uint)high << 32) | (uint)low;

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
