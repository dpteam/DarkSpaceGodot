using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Shipyard;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Детерминированный генератор витрины верфи: 4–6 кораблей на продажу из каталога
/// <see cref="ShipyardCatalog"/> по ключу <see cref="ShipMarketKey"/>.
/// </summary>
/// <remarks>
/// <para>
/// Каждое предложение генерируется собственным <see cref="DeterministicRandom"/> от
/// <see cref="ShipMarketKey.OfferSeed"/>, поэтому позиция витрины не зависит от порядка
/// генерации соседних предложений, а одинаковый ключ всегда даёт одинаковые корпуса, модули,
/// окраску, состояние и цену. Сборка собирается только из совместимых модулей; навеска
/// добавляется через <see cref="ShipyardSystem.InstallUtility"/>, который сам отсекает модули,
/// нарушающие бюджеты массы/стоимости, и всегда проходит <see cref="ShipyardSystem.Validate"/>.
/// </para>
/// <para>Исключений из бизнес-логики нет, кроме защиты от некорректного индекса позиции.</para>
/// </remarks>
public static class ShipMarketGenerator
{
    /// <summary>Минимальное число предложений в витрине.</summary>
    public const int MinOfferCount = 4;

    /// <summary>Максимальное число предложений в витрине.</summary>
    public const int MaxOfferCount = 6;

    private const double ScoutHullWeight = 0.34;
    private const double TraderHullWeight = 0.30;
    private const double FrigateHullWeight = 0.24;
    private const double CommonRarityWeight = 0.52;
    private const double UncommonRarityWeight = 0.28;
    private const double RareRarityWeight = 0.15;

    /// <summary>Генерирует витрину (4–6 предложений) для ключа.</summary>
    /// <param name="key">Ключ витрины (мир, система, станция, номер обновления).</param>
    public static ShipMarketCatalog Generate(ShipMarketKey key)
    {
        ulong countSeed = SeedHelper.Combine(key.RootSeed(), SeedHelper.FromString("ship-market-count"));
        int count = MinOfferCount + (int)(countSeed % (ulong)(MaxOfferCount - MinOfferCount + 1));
        var offers = new List<ShipOffer>(count);
        for (int i = 0; i < count; i++)
        {
            offers.Add(GenerateOffer(key, i));
        }

        return new ShipMarketCatalog(key, offers);
    }

    /// <summary>Генерирует одно предложение витрины по ключу и индексу позиции.</summary>
    /// <param name="key">Ключ витрины.</param>
    /// <param name="offerIndex">Индекс позиции (0..<see cref="MaxOfferCount"/>).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона 0..<see cref="MaxOfferCount"/>.</exception>
    public static ShipOffer GenerateOffer(ShipMarketKey key, int offerIndex)
    {
        if (offerIndex < 0 || offerIndex > MaxOfferCount)
        {
            throw new ArgumentOutOfRangeException(nameof(offerIndex), offerIndex, "Индекс предложения вне диапазона витрины.");
        }

        var random = new DeterministicRandom(key.OfferSeed(offerIndex));
        HullModule hull = PickHull(random);
        CabinModule cabin = PickCompatible(random, ShipyardCatalog.Cabins, hull);
        EngineModule engine = PickCompatible(random, ShipyardCatalog.Engines, hull);
        WingsModule wings = PickCompatible(random, ShipyardCatalog.Wings, hull);

        var build = new ShipBuild
        {
            Name = hull.Name,
            HullId = hull.Id,
            CabinId = cabin.Id,
            EngineId = engine.Id,
            WingsId = wings.Id,
            Paint = PickPaint(random),
            HullConditionPercent = 100.0,
        };
        if (!ShipyardSystem.Validate(build).IsValid)
        {
            // Случайная связка кабина/двигатель/крылья может не влезть в бюджет корпуса — берём
            // первую валидную комбинацию из совместимых модулей каталога.
            ApplyValidCoreCombination(build, hull);
        }

        InstallRandomUtilities(build, hull, random);

        ShipOfferRarity rarity = PickRarity(random);
        (double minCondition, double maxCondition) = ConditionRange(rarity);
        double condition = Math.Round(random.NextDouble(minCondition, maxCondition), 1);
        ShipyardSystem.SetCondition(build, condition);
        EnsureValid(build);

        string name = ShipMarketNames.GenerateName(hull.ShipClass, random);
        string registry = ShipMarketNames.GenerateRegistryCode(random);
        string pitch = ShipMarketNames.GeneratePitch(random);
        ShipyardSystem.Rename(build, name);

        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);
        double price = ShipMarketPricing.ComputeOfferPrice(
            stats,
            build.HullConditionPercent,
            rarity,
            ShipMarketPricing.MarketFactor(key, offerIndex));

        var utilityIds = new List<string>(build.UtilityCount);
        for (int i = 0; i < build.UtilityCount; i++)
        {
            utilityIds.Add(build.UtilityModuleIds[i]);
        }

        int dash = registry.IndexOf('-');
        string registryDigits = dash >= 0 && dash + 1 < registry.Length ? registry[(dash + 1)..] : registry;
        string shipId = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"ship-{key.SystemIndex}-{key.RefreshIndex}-{offerIndex:00}-{registryDigits}");

        return new ShipOffer
        {
            OfferIndex = offerIndex,
            ShipId = shipId,
            Name = name,
            RegistryCode = registry,
            ShipClass = hull.ShipClass,
            HullId = build.HullId,
            CabinId = build.CabinId,
            EngineId = build.EngineId,
            WingsId = build.WingsId,
            UtilityIds = utilityIds,
            Paint = build.Paint,
            ConditionPercent = build.HullConditionPercent,
            Rarity = rarity,
            PriceCredits = price,
            Stats = stats,
            Pitch = pitch,
        };
    }

    private static HullModule PickHull(DeterministicRandom random)
    {
        double roll = random.NextDouble();
        string hullId;
        if (roll < ScoutHullWeight)
        {
            hullId = ShipyardCatalog.ScoutHullId;
        }
        else if (roll < ScoutHullWeight + TraderHullWeight)
        {
            hullId = ShipyardCatalog.DefaultHullId;
        }
        else if (roll < ScoutHullWeight + TraderHullWeight + FrigateHullWeight)
        {
            hullId = ShipyardCatalog.FrigateHullId;
        }
        else
        {
            hullId = ShipyardCatalog.CruiserHullId;
        }

        return ShipyardCatalog.FindHull(hullId) ?? ShipyardCatalog.Hulls[0];
    }

    private static TModule PickCompatible<TModule>(
        DeterministicRandom random,
        IReadOnlyList<TModule> modules,
        HullModule hull)
        where TModule : ShipModule
    {
        List<TModule> compatible = Compatible(modules, hull);
        return compatible[random.NextInt(compatible.Count)];
    }

    private static List<TModule> Compatible<TModule>(IReadOnlyList<TModule> modules, HullModule hull)
        where TModule : ShipModule
    {
        var compatible = new List<TModule>();
        for (int i = 0; i < modules.Count; i++)
        {
            if (ShipyardCatalog.IsCompatibleWithHull(modules[i], hull))
            {
                compatible.Add(modules[i]);
            }
        }

        if (compatible.Count == 0)
        {
            compatible.Add(modules[0]);
        }

        return compatible;
    }

    private static void ApplyValidCoreCombination(ShipBuild build, HullModule hull)
    {
        List<CabinModule> cabins = Compatible(ShipyardCatalog.Cabins, hull);
        List<EngineModule> engines = Compatible(ShipyardCatalog.Engines, hull);
        List<WingsModule> wingsOptions = Compatible(ShipyardCatalog.Wings, hull);
        for (int c = 0; c < cabins.Count; c++)
        {
            for (int e = 0; e < engines.Count; e++)
            {
                for (int w = 0; w < wingsOptions.Count; w++)
                {
                    ShipBuild candidate = build.Clone();
                    candidate.CabinId = cabins[c].Id;
                    candidate.EngineId = engines[e].Id;
                    candidate.WingsId = wingsOptions[w].Id;
                    if (ShipyardSystem.Validate(candidate).IsValid)
                    {
                        build.CopyFrom(candidate);
                        return;
                    }
                }
            }
        }
    }

    private static PaintScheme PickPaint(DeterministicRandom random)
    {
        IReadOnlyList<PaintPalette> palettes = ShipyardCatalog.Palettes;
        PaintPalette palette = palettes[random.NextInt(palettes.Count)];
        int colorCount = Math.Max(1, palette.Colors.Count);
        IReadOnlyList<EmblemGlyph> emblems = ShipyardCatalog.Emblems;
        EmblemGlyph emblem = emblems[random.NextInt(emblems.Count)];
        return new PaintScheme
        {
            PaletteId = palette.Id,
            PrimaryColorIndex = random.NextInt(colorCount),
            SecondaryColorIndex = random.NextInt(colorCount),
            AccentColorIndex = random.NextInt(colorCount),
            EmblemId = emblem.Id,
        };
    }

    private static void InstallRandomUtilities(ShipBuild build, HullModule hull, DeterministicRandom random)
    {
        var candidates = new List<UtilityModule>();
        IReadOnlyList<UtilityModule> utilities = ShipyardCatalog.Utilities;
        for (int i = 0; i < utilities.Count; i++)
        {
            if (ShipyardCatalog.IsCompatibleWithHull(utilities[i], hull))
            {
                candidates.Add(utilities[i]);
            }
        }

        random.Shuffle(candidates);
        int maxInstall = Math.Min(hull.UtilitySlots, candidates.Count);
        int desired = maxInstall > 0 ? random.NextInt(0, maxInstall + 1) : 0;
        int installed = 0;
        for (int i = 0; i < candidates.Count && installed < desired; i++)
        {
            // InstallUtility сам проверяет слоты, маску корпуса и бюджеты массы/стоимости.
            ShipyardOperationResult result = ShipyardSystem.InstallUtility(build, candidates[i].Id);
            if (result.Accepted)
            {
                installed++;
            }
        }
    }

    private static ShipOfferRarity PickRarity(DeterministicRandom random)
    {
        double roll = random.NextDouble();
        if (roll < CommonRarityWeight)
        {
            return ShipOfferRarity.Common;
        }

        if (roll < CommonRarityWeight + UncommonRarityWeight)
        {
            return ShipOfferRarity.Uncommon;
        }

        if (roll < CommonRarityWeight + UncommonRarityWeight + RareRarityWeight)
        {
            return ShipOfferRarity.Rare;
        }

        return ShipOfferRarity.Exotic;
    }

    private static (double Min, double Max) ConditionRange(ShipOfferRarity rarity) => rarity switch
    {
        ShipOfferRarity.Uncommon => (55.0, 86.0),
        ShipOfferRarity.Rare => (70.0, 95.0),
        ShipOfferRarity.Exotic => (88.0, 100.0),
        _ => (38.0, 74.0),
    };

    private static void EnsureValid(ShipBuild build)
    {
        while (build.UtilityCount > 0 && !ShipyardSystem.Validate(build).IsValid)
        {
            ShipyardSystem.RemoveUtility(build, build.UtilityCount - 1);
        }

        ShipyardValidationResult validation = ShipyardSystem.Validate(build);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Генератор витрины собрал невалидный корабль: {validation.Errors[0].Message}");
        }
    }
}
