using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>
/// Иерархические stateless-сиды микро-взаимодействий (финализатор SplitMix64).
/// </summary>
/// <remarks>
/// <para>
/// Сид зависит от <c>(worldSeed, contentVersion, rulesetVersion, id взаимодействия, номер
/// использования)</c> и не зависит от порядка вызовов, глобального ГПСЧ, реального времени,
/// глобальных идентификаторов, строковых хешей .NET и текущей культуры.
/// </para>
/// <para>
/// Домен <c>"micro-interactions"</c> изолирован от доменов генерации, секретов, квестов и
/// космических событий, поэтому модуль не сдвигает существующие миры и golden-снимки.
/// Изменение каталога или формулы выбора флейвора требует увеличить
/// <see cref="ContentVersion"/> или <see cref="RulesetVersion"/>.
/// </para>
/// </remarks>
public static class MicroInteractionSeeds
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    /// <summary>Версия контента каталога (входит в корневой сид).</summary>
    public const int ContentVersion = 1;

    /// <summary>Версия правил кулдаунов/наград (входит в корневой сид).</summary>
    public const int RulesetVersion = 1;

    /// <summary>Метка домена в корневом сиде.</summary>
    public const string DomainTag = "micro-interactions";

    /// <summary>Назначение: выбор варианта атмосферной строки.</summary>
    public const ulong PurposeFlavor = 1;

    /// <summary>Возвращает корневой сид модуля из мирового сида и версий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public static ulong Root(ulong worldSeed)
        => SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(DomainTag),
            (ulong)(uint)ContentVersion,
            (ulong)(uint)RulesetVersion);

    /// <summary>Вычисляет независимый сид решения по корню, ключу и назначению.</summary>
    /// <param name="root">Корневой сид <see cref="Root"/>.</param>
    /// <param name="key">Ключ (хеш идентификатора взаимодействия).</param>
    /// <param name="purpose">Числовой код назначения.</param>
    /// <param name="index">Номер использования/броска.</param>
    public static ulong For(ulong root, ulong key, ulong purpose, int index)
    {
        ulong hash = Mix(root ^ Mix(key + GoldenGamma));
        hash = Mix(hash ^ Mix(purpose + GoldenGamma));
        hash = Mix(hash ^ Mix((ulong)(uint)index + GoldenGamma));
        return hash;
    }

    /// <summary>Детерминированный 64-битный ключ из строки (FNV-1a через <see cref="SeedHelper"/>).</summary>
    /// <param name="text">Строка-идентификатор.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="text"/> равен <see langword="null"/>.</exception>
    public static ulong PackText(string text) => SeedHelper.FromString(text);

    /// <summary>
    /// Выбирает индекс варианта атмосферной строки для взаимодействия и номера использования.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="interactionId">Стабильный id взаимодействия.</param>
    /// <param name="useIndex">Номер использования с нуля (0 — первое).</param>
    /// <param name="variantCount">Число вариантов в каталоге.</param>
    /// <returns>Индекс в диапазоне [0; variantCount); 0 при пустом списке.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="interactionId"/> равен <see langword="null"/>.</exception>
    public static int FlavorIndex(ulong worldSeed, string interactionId, int useIndex, int variantCount)
    {
        ArgumentNullException.ThrowIfNull(interactionId);
        if (variantCount <= 0)
        {
            return 0;
        }

        ulong root = Root(worldSeed);
        ulong hash = For(root, PackText(interactionId), PurposeFlavor, Math.Max(0, useIndex));
        return (int)(hash % (ulong)variantCount);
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