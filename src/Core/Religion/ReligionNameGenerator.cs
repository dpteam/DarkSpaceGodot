using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Religion;

/// <summary>
/// Детерминированный генератор имён религий, божеств, организаций и символов.
/// </summary>
/// <remarks>
/// Все решения — stateless-хеши <see cref="ReligionSeeds"/> от <c>(root, purpose, key, epoch, index)</c>.
/// Никаких системных часов, глобального ГПСЧ и строковых хешей платформы.
/// </remarks>
public static class ReligionNameGenerator
{
    private static readonly string[] Glyphs =
    {
        "◯", "✚", "△", "✦", "☉", "⌬", "⚙", "∅", "∞", "◇", "☩", "⌘",
    };

    /// <summary>Генерирует название религии из пулов архетипа.</summary>
    /// <param name="root">Корневой сид <see cref="ReligionSeeds.Root(ulong)"/>.</param>
    /// <param name="seed">Сид религии.</param>
    /// <param name="definition">Определение архетипа.</param>
    /// <param name="raceIndex">Индекс расы (влияет на выбор частей имени).</param>
    /// <param name="citySeed">Сид города или станции.</param>
    public static string GenerateReligionName(
        ulong root,
        ulong seed,
        ReligionArchetypeDefinition definition,
        int raceIndex,
        ulong citySeed)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ulong key = ReligionSeeds.Mix(seed ^ ReligionSeeds.Mix(citySeed + (ulong)(uint)Math.Max(0, raceIndex)));
        int prefix = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.NamePick, key, 0L, 0),
            0,
            definition.NamePrefixes.Count);
        int suffix = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.NamePick, key, 0L, 1),
            0,
            definition.NameSuffixes.Count);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{definition.NamePrefixes[prefix]} {definition.NameSuffixes[suffix]}");
    }

    /// <summary>Генерирует эпитет религии из пула архетипа.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид религии.</param>
    /// <param name="definition">Определение архетипа.</param>
    public static string GenerateEpithet(ulong root, ulong seed, ReligionArchetypeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        int index = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.NamePick, seed, 0L, 2),
            0,
            definition.Epithets.Count);
        return definition.Epithets[index];
    }

    /// <summary>Генерирует имя божества, духа или святого.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид религии.</param>
    /// <param name="deityIndex">Индекс божества в пантеоне.</param>
    /// <param name="attempt">Номер попытки при совпадении имени.</param>
    public static string GenerateDeityName(ulong root, ulong seed, int deityIndex, int attempt = 0)
    {
        int prefix = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.DeityName, seed, deityIndex, attempt * 2),
            0,
            ReligionCatalog.DeityNamePrefixesList.Count);
        int suffix = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.DeityName, seed, deityIndex, attempt * 2 + 1),
            0,
            ReligionCatalog.DeityNameSuffixesList.Count);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ReligionCatalog.DeityNamePrefixesList[prefix]}{ReligionCatalog.DeityNameSuffixesList[suffix]}");
    }

    /// <summary>Генерирует эпитет божества по его сфере влияния.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид религии.</param>
    /// <param name="deityIndex">Индекс божества.</param>
    /// <param name="domain">Сфера влияния.</param>
    public static string GenerateDeityEpithet(ulong root, ulong seed, int deityIndex, DeityDomain domain)
    {
        IReadOnlyList<string> pool = DomainEpithets(domain);
        int index = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.DeityName, seed, deityIndex, 97),
            0,
            pool.Count);
        return pool[index];
    }

    /// <summary>Генерирует название организации по виду и религии.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид организации.</param>
    /// <param name="religion">Религия, к которой относится организация.</param>
    /// <param name="kind">Вид организации.</param>
    public static string GenerateOrganizationName(
        ulong root,
        ulong seed,
        ReligionDef religion,
        ReligionOrganizationKind kind)
    {
        ArgumentNullException.ThrowIfNull(religion);
        ReligionOrganizationKindDefinition definition = ReligionCatalog.GetOrganizationKind(kind);
        ReligionArchetypeDefinition archetype = ReligionCatalog.GetArchetype(religion.Archetype);
        int suffix = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.OrgName, seed, (long)kind, 0),
            0,
            archetype.NameSuffixes.Count);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{definition.Title} {archetype.NameSuffixes[suffix]}");
    }

    /// <summary>Генерирует обращение и имя служителя для ранга духовенства.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид организации.</param>
    /// <param name="rank">Ранг.</param>
    /// <param name="slot">Номер слота внутри ранга.</param>
    public static string GenerateClergyName(ulong root, ulong seed, ClergyRank rank, int slot)
    {
        int prefix = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.ClergyPick, seed, (long)rank, slot * 2),
            0,
            ReligionCatalog.ClergyNamePrefixesList.Count);
        string name = GenerateDeityName(root, seed ^ (ulong)(uint)rank, slot, 1);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ReligionCatalog.ClergyNamePrefixesList[prefix]} {name}");
    }

    /// <summary>Генерирует священный символ веры: глиф, палитру, мотив и толкование.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид религии.</param>
    /// <param name="definition">Определение архетипа.</param>
    public static SacredSymbolDef GenerateSymbol(ulong root, ulong seed, ReligionArchetypeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        int glyphIndex = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.SymbolPick, seed, 0L, 0),
            0,
            Glyphs.Length);
        int motifIndex = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.SymbolPick, seed, 0L, 1),
            0,
            definition.SymbolMotifs.Count);
        int primary = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.SymbolPick, seed, 0L, 2),
            0,
            ReligionCatalog.SymbolColors.Count);
        int secondary = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.SymbolPick, seed, 0L, 3),
            0,
            ReligionCatalog.SymbolColors.Count);
        if (secondary == primary)
        {
            secondary = (secondary + 1) % ReligionCatalog.SymbolColors.Count;
        }

        string motif = definition.SymbolMotifs[motifIndex];
        return new SacredSymbolDef
        {
            Glyph = Glyphs[glyphIndex],
            PrimaryColor = ReligionCatalog.SymbolColors[primary],
            SecondaryColor = ReligionCatalog.SymbolColors[secondary],
            Motif = motif,
            Meaning = string.Create(
                CultureInfo.InvariantCulture,
                $"«{motif}» — знак {definition.Title.ToLowerInvariant()} на корпусе, свече и печати."),
        };
    }

    private static IReadOnlyList<string> DomainEpithets(DeityDomain domain) => domain switch
    {
        DeityDomain.Creation => new[] { "Держащий Чертёж", "Первый Инженер" },
        DeityDomain.Void => new[] { "Слушающий Тишину", "За Кормой" },
        DeityDomain.Machines => new[] { "Вечный Двигатель", "Третий Протокол" },
        DeityDomain.Healing => new[] { "Тёплый Корпус", "Держащий Иглу" },
        DeityDomain.War => new[] { "Красный Контур", "Щит Экипажа" },
        DeityDomain.Trade => new[] { "Считающий Звёзды", "Честная Накладная" },
        DeityDomain.Death => new[] { "Тихий Счётчик", "Хранитель Чёрных Ящиков" },
        DeityDomain.Knowledge => new[] { "Открытая Страница", "Хранитель Мануала" },
        DeityDomain.Nature => new[] { "Солёный Ветер", "Каменный Корень" },
        DeityDomain.Light => new[] { "Утренний Маяк", "Навигационная Звезда" },
        DeityDomain.Fortune => new[] { "Бросок Монеты", "Седьмая Попытка" },
        DeityDomain.Time => new[] { "Ход Хронометра", "Долгая Вахта" },
        DeityDomain.Judgment => new[] { "Последний Приговор", "Печать Розыска" },
        _ => new[] { "Безымянный", "Тихий" },
    };
}

/// <summary>Запрос на процедурную генерацию религии.</summary>
public sealed class ReligionGenerationRequest
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Сид религии (уникален внутри мира и города).</summary>
    public ulong ReligionSeed { get; init; }

    /// <summary>Индекс расы (0+).</summary>
    public int RaceIndex { get; init; }

    /// <summary>Название расы; пусто — процедурное имя расы.</summary>
    public string RaceName { get; init; } = string.Empty;

    /// <summary>Фракция, к которой тяготеет вера.</summary>
    public FactionId Faction { get; init; } = FactionId.FreeTradersGuild;

    /// <summary>Сид города или станции.</summary>
    public ulong CitySeed { get; init; }

    /// <summary>Желаемый архетип; <see langword="null"/> — процедурный выбор.</summary>
    public ReligionArchetype? Archetype { get; init; }

    /// <summary>Желаемое число божеств; <see langword="null"/> — процедурный выбор.</summary>
    public int? DeityCount { get; init; }
}
