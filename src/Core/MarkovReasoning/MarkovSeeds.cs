using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Назначения stateless-сидов модуля мыслей и разговоров.</summary>
public enum MarkovSeedPurpose : ulong
{
    /// <summary>Корпус конкретного типа мысли.</summary>
    Corpus = 1,

    /// <summary>Выбор слова из банка лексики.</summary>
    WordPick = 2,

    /// <summary>Выбор шаблона фразы.</summary>
    TemplatePick = 3,

    /// <summary>Выбор стиля корпуса.</summary>
    StylePick = 4,

    /// <summary>Выбор типа мысли при генерации.</summary>
    KindPick = 5,

    /// <summary>Генерация мысли/реплики.</summary>
    Thought = 6,

    /// <summary>Выбор темы разговора.</summary>
    TopicPick = 7,

    /// <summary>Начало разговора и подбор пары.</summary>
    Conversation = 8,

    /// <summary>Выбор говорящего в очереди реплик.</summary>
    SpeakerPick = 9,

    /// <summary>Мутация/обучение корпуса.</summary>
    Mutation = 10,

    /// <summary>Планирование разговоров (кто с кем и когда).</summary>
    Scheduler = 11,

    /// <summary>Приоритеты и LOD облачков.</summary>
    Bubble = 12,
}

/// <summary>
/// Иерархические stateless-сиды модуля мыслей и разговоров (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Сиды выводятся из <c>(worldSeed, contentVersion, rulesetVersion)</c> и кортежа
/// <c>(purpose, key, epoch, index)</c>. Нет зависимости от порядка обхода, глобального ГПСЧ,
/// системных часов или платформенных строковых хешей: любая мысль, реплика и пара
/// воспроизводятся по сиду и переданной игровой секунде.
/// </remarks>
public static class MarkovSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Текущая версия контента (лексика, шаблоны, типы корпусов).</summary>
    public const int ContentVersion = 1;

    /// <summary>Текущая версия правил (веса, лимиты, формулы совместимости).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Возвращает корневой сид модуля с текущими версиями контента и правил.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion, RulesetVersion);

    /// <summary>Возвращает корневой сид модуля из мирового сида и версий контента/правил.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    /// <param name="rulesetVersion">Версия правил (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion, int rulesetVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        ulong safeRules = rulesetVersion <= 0 ? 1UL : (ulong)(uint)rulesetVersion;
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("markov-reasoning"),
            safeContent,
            safeRules);
    }

    /// <summary>
    /// Вычисляет независимый сид решения по корню, назначению, ключу, эпохе и индексу.
    /// </summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (говорящий, культура, пара NPC).</param>
    /// <param name="epoch">Номер эпохи/игровой секунды.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, MarkovSeedPurpose purpose, ulong key, long epoch, int index)
    {
        ulong hash = Mix(root ^ Mix((ulong)purpose + GoldenGamma));
        hash = Mix(hash ^ Mix(key + GoldenGamma));
        hash = Mix(hash ^ Mix(unchecked((ulong)epoch) + GoldenGamma));
        hash = Mix(hash ^ Mix((ulong)(uint)index + GoldenGamma));
        return hash;
    }

    /// <summary>Смешивает два сида в один (например, для пары говорящих).</summary>
    /// <param name="seedA">Первый сид.</param>
    /// <param name="seedB">Второй сид.</param>
    public static ulong Pair(ulong seedA, ulong seedB) => SeedHelper.Combine(seedA, seedB);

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

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}