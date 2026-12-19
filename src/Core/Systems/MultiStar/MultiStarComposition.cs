using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Производный слой «какие системы вселенной кратные»: детерминированный отбор и генерация
/// <see cref="MultiStarSystem"/> поверх уже существующей golden-генерации.
/// </summary>
/// <remarks>
/// <para>
/// Golden-генерация (<see cref="DarkSpace.Core.Generation.StarSystemGenerator"/>) не меняется:
/// её <see cref="StarSystemData"/> и сид системы остаются прежними, поэтому digest v9 и
/// <c>darkspace-snapshot-v9</c> не затрагиваются. Кратность — отдельный слой со своей солью
/// <see cref="PresenceTag"/> и собственным тегом сидов <see cref="MultiStarSeeds.SystemTag"/>.
/// </para>
/// <para>
/// Правила отбора:
/// <list type="bullet">
/// <item>golden-класс <see cref="SpectralClass.Binary"/> — система кратная всегда (иначе метка
/// «двойная» в карте/полёте противоречила бы данным);</item>
/// <item>одиночные классы O..M — кратность с вероятностью <see cref="EnrichmentProbability"/>;</item>
/// <item>чёрная дыра и нейтронная звезда — кратность не навязывается, чтобы визуальный класс
/// остатка не подменялся ярким компаньоном.</item>
/// </list>
/// </para>
/// <para>
/// Главная звезда A получает спектральный тип, соответствующий golden-классу, поэтому небо,
/// свет и карта не расходятся с уже сгенерированной системой.
/// </para>
/// </remarks>
public static class MultiStarComposition
{
    /// <summary>Вероятность того, что одиночная по golden-данным система окажется кратной.</summary>
    public const double EnrichmentProbability = 0.17;

    /// <summary>Тег сида отбора кратности (отделён от сида самой системы).</summary>
    public const string PresenceTag = "multistar-presence";

    /// <summary>Соль выбора класса главной звезды для golden-метки «двойная» (без магических чисел в коде).</summary>
    private const ulong BinaryPrimarySalt = 0x5052494DUL;

    /// <summary>Поддерживает ли golden-класс достройку до кратной системы.</summary>
    /// <param name="starClass">Класс/тип звезды из <see cref="StarSystemData"/>.</param>
    public static bool SupportsEnrichment(SpectralClass starClass) => starClass is
        SpectralClass.O or SpectralClass.B or SpectralClass.A or SpectralClass.F
        or SpectralClass.G or SpectralClass.K or SpectralClass.M;

    /// <summary>
    /// Кратная ли система. Чистая функция от golden-сида, индекса и класса звезды.
    /// </summary>
    /// <param name="systemSeed">Сид системы из golden-генерации (<see cref="StarSystemData.Seed"/>).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики (≥ 0).</param>
    /// <param name="starClass">Golden-класс звезды системы.</param>
    /// <returns><see langword="true"/>, если у системы есть компаньоны.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс системы отрицателен.</exception>
    public static bool IsMultiStar(ulong systemSeed, int systemIndex, SpectralClass starClass)
    {
        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (starClass == SpectralClass.Binary)
        {
            return true;
        }

        if (!SupportsEnrichment(starClass))
        {
            return false;
        }

        var random = new DeterministicRandom(SeedHelper.Combine(systemSeed, PresenceTag, (ulong)(uint)systemIndex));
        return random.NextDouble() < EnrichmentProbability;
    }

    /// <summary>
    /// Строит производную кратную систему для системы вселенной или возвращает <see langword="null"/>
    /// для одиночной звезды. Результат детерминирован: (сид системы, индекс, класс) → одна и та же система.
    /// </summary>
    /// <param name="systemSeed">Сид системы из golden-генерации.</param>
    /// <param name="systemIndex">Индекс системы внутри галактики (≥ 0).</param>
    /// <param name="starClass">Golden-класс звезды системы.</param>
    /// <returns>Кратная система либо <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс системы отрицателен.</exception>
    public static MultiStarSystem? TryCreate(ulong systemSeed, int systemIndex, SpectralClass starClass)
    {
        if (!IsMultiStar(systemSeed, systemIndex, starClass))
        {
            return null;
        }

        var config = new MultiStarConfig
        {
            WorldSeed = systemSeed,
            SystemIndex = systemIndex,
            ForcedPrimarySpectralType = PrimarySpectralType(systemSeed, systemIndex, starClass),
        };
        return MultiStarGenerator.Generate(config);
    }

    /// <summary>Строит производную кратную систему по golden-данным системы.</summary>
    /// <param name="system">Сгенерированная система вселенной.</param>
    /// <returns>Кратная система либо <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static MultiStarSystem? TryCreate(StarSystemData system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return TryCreate(system.Seed, system.Index, system.Star);
    }

    /// <summary>
    /// Спектральный тип главной звезды A для golden-класса. Для метки «двойная» конкретного
    /// класса нет, поэтому тип выбирается детерминированно из типичного распределения G/K/M.
    /// </summary>
    /// <param name="systemSeed">Сид системы.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="starClass">Golden-класс звезды.</param>
    public static MultiStarSpectralType PrimarySpectralType(ulong systemSeed, int systemIndex, SpectralClass starClass)
    {
        if (starClass != SpectralClass.Binary)
        {
            return ToMultiStarSpectral(starClass);
        }

        var random = new DeterministicRandom(SeedHelper.Combine(
            systemSeed,
            SeedHelper.FromString(PresenceTag),
            (ulong)(uint)systemIndex,
            BinaryPrimarySalt));
        int roll = random.NextInt(100);
        return roll switch
        {
            < 2 => MultiStarSpectralType.A,
            < 10 => MultiStarSpectralType.F,
            < 55 => MultiStarSpectralType.G,
            < 85 => MultiStarSpectralType.K,
            _ => MultiStarSpectralType.M,
        };
    }

    /// <summary>Отображение golden-класса звезды в спектральный тип кратной подсистемы.</summary>
    /// <param name="starClass">Класс/тип звезды вселенной.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если класс не отображается (остатки/двойная).</exception>
    public static MultiStarSpectralType ToMultiStarSpectral(SpectralClass starClass) => starClass switch
    {
        SpectralClass.O => MultiStarSpectralType.O,
        SpectralClass.B => MultiStarSpectralType.B,
        SpectralClass.A => MultiStarSpectralType.A,
        SpectralClass.F => MultiStarSpectralType.F,
        SpectralClass.G => MultiStarSpectralType.G,
        SpectralClass.K => MultiStarSpectralType.K,
        SpectralClass.M => MultiStarSpectralType.M,
        SpectralClass.NeutronStar => MultiStarSpectralType.NeutronStar,
        SpectralClass.BlackHole => MultiStarSpectralType.BlackHole,
        _ => throw new ArgumentOutOfRangeException(nameof(starClass), starClass, "У класса «двойная» нет одного спектрального типа."),
    };
}