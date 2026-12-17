using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Biosphere;

/// <summary>Каталог видов гипердеревьев (гиперземли): ярусы, платформы, пещеры, уникальные ресурсы и симбиоз.</summary>
public static class HyperTreeCatalog
{
    private static readonly IReadOnlyList<HyperTreeSpeciesDefinition> AllValue = Build();
    private static readonly IReadOnlyDictionary<string, HyperTreeSpeciesDefinition> ByIdValue = BuildIndex();

    /// <summary>Все виды гипердеревьев в стабильном порядке.</summary>
    public static IReadOnlyList<HyperTreeSpeciesDefinition> All => AllValue;

    /// <summary>Число видов гипердеревьев.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Находит вид по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static HyperTreeSpeciesDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out HyperTreeSpeciesDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает вид по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если вид не найден.</exception>
    public static HyperTreeSpeciesDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!ByIdValue.TryGetValue(id, out HyperTreeSpeciesDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Вид гипердерева '{id}' не найден в каталоге.");
        }

        return definition;
    }

    /// <summary>Виды, предпочитающие указанный биом (или все, если совпадений нет).</summary>
    /// <param name="biome">Тип планеты/биом.</param>
    public static IReadOnlyList<HyperTreeSpeciesDefinition> ForBiome(PlanetType biome)
    {
        var list = new List<HyperTreeSpeciesDefinition>();
        for (int i = 0; i < AllValue.Count; i++)
        {
            if (Contains(AllValue[i].PreferredBiomes, biome))
            {
                list.Add(AllValue[i]);
            }
        }

        if (list.Count == 0)
        {
            for (int i = 0; i < AllValue.Count; i++)
            {
                list.Add(AllValue[i]);
            }
        }

        return new ReadOnlyCollection<HyperTreeSpeciesDefinition>(list);
    }

    private static bool Contains(PlanetType[] biomes, PlanetType biome)
    {
        for (int i = 0; i < biomes.Length; i++)
        {
            if (biomes[i] == biome)
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyDictionary<string, HyperTreeSpeciesDefinition> BuildIndex()
    {
        var index = new Dictionary<string, HyperTreeSpeciesDefinition>(AllValue.Count, StringComparer.Ordinal);
        foreach (HyperTreeSpeciesDefinition definition in AllValue)
        {
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор гипердерева: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, HyperTreeSpeciesDefinition>(index);
    }

    private static IReadOnlyList<HyperTreeSpeciesDefinition> Build()
    {
        var list = new List<HyperTreeSpeciesDefinition>
        {
            new(
                "colossus_crown",
                "Колосс-кров",
                30,
                new[] { PlanetType.Jungle, PlanetType.Oceanic },
                70.0,
                140.0,
                5.0,
                10.0,
                20.0,
                36.0,
                4,
                5,
                0.55,
                new[] { "hyperwood", "sky-resin", "amber-heart" },
                new[] { "titan_grazer", "armored_browser", "canopy_creeper" },
                new[] { "fern_giant", "fern_umbra", "glow_mushroom" },
                "hyper-canopy",
                "resin-cloud",
                "Исполинское дерево с широкой многоярусной кроной и дуплами-цистернами."),
            new(
                "tiered_titan",
                "Ярусный исполин",
                24,
                new[] { PlanetType.Jungle, PlanetType.Oceanic, PlanetType.Exotic },
                85.0,
                160.0,
                6.0,
                12.0,
                18.0,
                32.0,
                4,
                6,
                0.5,
                new[] { "hyperwood", "titan-sap", "crystal-pollen" },
                new[] { "titan_grazer", "marsh_colossus", "canopy_creeper" },
                new[] { "fern_giant", "orchid_tree", "blossom_crown" },
                "hyper-canopy",
                "sweet-sap",
                "Дерево-небоскрёб с выраженными ходовыми платформами на каждом ярусе."),
            new(
                "resin_bastion",
                "Смолистый бастион",
                20,
                new[] { PlanetType.Desert, PlanetType.Rocky, PlanetType.Exotic },
                55.0,
                110.0,
                5.0,
                9.0,
                14.0,
                26.0,
                3,
                5,
                0.62,
                new[] { "hyperwood", "amber-resin", "deep-roots" },
                new[] { "dune_colossus", "ridge_stalker", "armored_browser" },
                new[] { "thorn_bush", "berry_shrub" },
                "hyper-dry",
                "hot-resin",
                "Толстоствольный великан сухих гиперземель: смола, глубокие корни, тень как утес."),
            new(
                "frost_spire",
                "Морозный шпиль",
                16,
                new[] { PlanetType.Ice, PlanetType.Rocky },
                60.0,
                120.0,
                4.0,
                8.0,
                12.0,
                22.0,
                3,
                5,
                0.58,
                new[] { "frost-heartwood", "clear-ice-sap", "hyper-resin" },
                new[] { "frost_strider", "ridge_stalker" },
                new[] { "fir_highland", "glow_mushroom" },
                "hyper-frost",
                "cold-bark",
                "Узкий высоченный ствол с ярусами-карнизами, покрытыми наледью."),
            new(
                "spore_umbrella",
                "Спороносный зонт",
                14,
                new[] { PlanetType.Toxic, PlanetType.Exotic, PlanetType.Volcanic },
                50.0,
                95.0,
                4.0,
                8.0,
                15.0,
                28.0,
                3,
                5,
                0.6,
                new[] { "glow-spores", "hyper-chitin", "fungal-resin" },
                new[] { "carrion_ripper", "armored_browser" },
                new[] { "mushroom_spire", "cap_lantern", "glow_mushroom" },
                "hyper-fungal",
                "bitter-spores",
                "Гигантский гриб-дерево с полостями-ульями и светящимися спорами."),
        };

        return new ReadOnlyCollection<HyperTreeSpeciesDefinition>(list);
    }
}
