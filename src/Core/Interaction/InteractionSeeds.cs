using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Interaction;

/// <summary>Назначения stateless-сидов модуля взаимодействия с NPC.</summary>
public enum InteractionSeedPurpose : ulong
{
    /// <summary>Выбор реплик ответа.</summary>
    ChatResponse = 1,

    /// <summary>Реакция толпы и свидетелей.</summary>
    CrowdReaction = 2,

    /// <summary>Интерпретация и ответ на жест.</summary>
    GestureResponse = 3,

    /// <summary>Голосовая реакция.</summary>
    VoiceReaction = 4,

    /// <summary>Идентификатор записи аудита команды.</summary>
    AuditEntry = 5,

    /// <summary>Идентификатор состояния взаимодействия.</summary>
    StateIdentity = 6,
}

/// <summary>
/// Иерархические stateless-сиды модуля взаимодействия (SplitMix64-финализатор).
/// </summary>
/// <remarks>
/// Корень выводится из <c>(worldSeed, contentVersion)</c>, все броски — из кортежа
/// <c>(purpose, key, epoch, index)</c>. Модуль не использует системные часы, ГПСЧ платформы,
/// <c>Guid</c> и строковые хеши.
/// </remarks>
public static class InteractionSeeds
{
    /// <summary>Версия контента модуля (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Возвращает корневой сид модуля взаимодействия.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed) => Root(worldSeed, ContentVersion);

    /// <summary>Возвращает корневой сид модуля из мирового сида и версии контента.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="contentVersion">Версия контента (меньше 1 приводится к 1).</param>
    public static ulong Root(ulong worldSeed, int contentVersion)
    {
        ulong safeContent = contentVersion <= 0 ? 1UL : (ulong)(uint)contentVersion;
        return SeedHelper.Combine(worldSeed, SeedHelper.FromString("interaction"), safeContent);
    }

    /// <summary>Вычисляет независимый сид решения.</summary>
    /// <param name="root">Корневой сид <see cref="Root(ulong)"/>.</param>
    /// <param name="purpose">Назначение броска.</param>
    /// <param name="key">Ключ сущности (NPC, игрок, команда).</param>
    /// <param name="epoch">Номер эпохи/секунды.</param>
    /// <param name="index">Номер броска/слота.</param>
    public static ulong For(ulong root, InteractionSeedPurpose purpose, ulong key, long epoch, int index)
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

    /// <summary>Финальное перемешивание SplitMix64.</summary>
    /// <param name="value">Входное значение.</param>
    public static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}