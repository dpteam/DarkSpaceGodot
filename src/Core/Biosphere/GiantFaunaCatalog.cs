using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Biosphere;

/// <summary>Каталог гигантской фауны гиперземель (травоядные, хищники, падальщики; стада и миграции).</summary>
public static class GiantFaunaCatalog
{
    private static readonly IReadOnlyList<GiantFaunaDefinition> AllValue = Build();
    private static readonly IReadOnlyDictionary<string, GiantFaunaDefinition> ByIdValue = BuildIndex();

    /// <summary>Все виды в стабильном порядке.</summary>
    public static IReadOnlyList<GiantFaunaDefinition> All => AllValue;

    /// <summary>Число видов.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Находит вид по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static GiantFaunaDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out GiantFaunaDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает вид по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если вид не найден.</exception>
    public static GiantFaunaDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!ByIdValue.TryGetValue(id, out GiantFaunaDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Вид гигантской фауны '{id}' не найден в каталоге.");
        }

        return definition;
    }

    /// <summary>Виды указанной роли, совместимые с биомом (или все виды роли, если совпадений нет).</summary>
    /// <param name="role">Роль.</param>
    /// <param name="biome">Тип планеты/биом.</param>
    public static IReadOnlyList<GiantFaunaDefinition> ForRoleAndBiome(GiantFaunaRole role, PlanetType biome)
    {
        var list = new List<GiantFaunaDefinition>();
        for (int i = 0; i < AllValue.Count; i++)
        {
            if (AllValue[i].Role == role && Contains(AllValue[i].PreferredBiomes, biome))
            {
                list.Add(AllValue[i]);
            }
        }

        if (list.Count == 0)
        {
            for (int i = 0; i < AllValue.Count; i++)
            {
                if (AllValue[i].Role == role)
                {
                    list.Add(AllValue[i]);
                }
            }
        }

        return new ReadOnlyCollection<GiantFaunaDefinition>(list);
    }

    /// <summary>Все виды, совместимые с биомом (или все, если совпадений нет).</summary>
    /// <param name="biome">Тип планеты/биом.</param>
    public static IReadOnlyList<GiantFaunaDefinition> ForBiome(PlanetType biome)
    {
        var list = new List<GiantFaunaDefinition>();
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

        return new ReadOnlyCollection<GiantFaunaDefinition>(list);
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

    private static IReadOnlyDictionary<string, GiantFaunaDefinition> BuildIndex()
    {
        var index = new Dictionary<string, GiantFaunaDefinition>(AllValue.Count, StringComparer.Ordinal);
        foreach (GiantFaunaDefinition definition in AllValue)
        {
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор гигантской фауны: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, GiantFaunaDefinition>(index);
    }

    private static IReadOnlyList<GiantFaunaDefinition> Build()
    {
        var jungleOcean = new[] { PlanetType.Jungle, PlanetType.Oceanic, PlanetType.Exotic };
        var dry = new[] { PlanetType.Desert, PlanetType.Rocky, PlanetType.Exotic };
        var temperate = new[] { PlanetType.Jungle, PlanetType.Oceanic, PlanetType.Rocky, PlanetType.Exotic };
        var cold = new[] { PlanetType.Ice, PlanetType.Rocky };
        var predators = new[] { PlanetType.Jungle, PlanetType.Oceanic, PlanetType.Rocky, PlanetType.Desert, PlanetType.Ice, PlanetType.Exotic };
        var scavengers = new[] { PlanetType.Jungle, PlanetType.Desert, PlanetType.Rocky, PlanetType.Exotic, PlanetType.Ice };

        var list = new List<GiantFaunaDefinition>
        {
            new(
                "titan_grazer",
                "Титанотрав",
                GiantFaunaRole.Herbivore,
                "листья крон и молодые побеги гипердеревьев",
                24,
                temperate,
                14.0, 28.0, 6.0, 12.0, 9000.0, 32000.0,
                0.08, 0.30,
                8, 30, HerdBehavior.MigratoryHerd, MigrationPattern.Seasonal,
                260.0,
                Array.Empty<string>(),
                0.80, 0.75, 0.0, 0.90, 0.30,
                "titan-meat", 12, 30,
                "fauna-titan-call",
                "Огромный спокойный листояд; стада прореживают кроны и разносят семена."),
            new(
                "armored_browser",
                "Панцирный листоед",
                GiantFaunaRole.Herbivore,
                "кустарник, папоротники, опавшая листва",
                20,
                new[] { PlanetType.Jungle, PlanetType.Oceanic, PlanetType.Desert },
                9.0, 18.0, 4.0, 8.0, 3500.0, 12000.0,
                0.12, 0.25,
                4, 12, HerdBehavior.Herd, MigrationPattern.RoundTrip,
                180.0,
                Array.Empty<string>(),
                0.65, 0.45, 0.0, 0.60, 0.20,
                "armored-hide", 6, 14,
                "fauna-armor-grunt",
                "Бронированный травоядный; держится семейными группами у подножий гипердеревьев."),
            new(
                "marsh_colossus",
                "Болотный колосс",
                GiantFaunaRole.Herbivore,
                "водные растения и сочные стебли",
                15,
                new[] { PlanetType.Oceanic, PlanetType.Jungle },
                12.0, 22.0, 5.0, 10.0, 7000.0, 22000.0,
                0.15, 0.35,
                1, 4, HerdBehavior.Family, MigrationPattern.Nomadic,
                140.0,
                Array.Empty<string>(),
                0.55, 0.50, 0.0, 0.70, 0.25,
                "marsh-meat", 10, 24,
                "fauna-marsh-bellow",
                "Полуводный гигант; кочует вдоль ручьёв и болот, взбаламучивая грунт."),
            new(
                "dune_colossus",
                "Дюнный колосс",
                GiantFaunaRole.Herbivore,
                "сухие кустарники, корни, плоды пальм",
                15,
                dry,
                10.0, 19.0, 5.0, 9.0, 5000.0, 16000.0,
                0.18, 0.30,
                3, 8, HerdBehavior.Herd, MigrationPattern.Nomadic,
                220.0,
                Array.Empty<string>(),
                0.50, 0.60, 0.0, 0.75, 0.35,
                "dune-hide", 8, 18,
                "fauna-dune-thump",
                "Кочующий обитатель дюн; вытаптывает тропы и разносит семена пальм."),
            new(
                "frost_strider",
                "Морозный шагоход",
                GiantFaunaRole.Herbivore,
                "лишайники, кора, мёрзлые травы",
                14,
                cold,
                8.0, 16.0, 4.0, 7.0, 3000.0, 9000.0,
                0.10, 0.22,
                6, 20, HerdBehavior.MigratoryHerd, MigrationPattern.Seasonal,
                200.0,
                Array.Empty<string>(),
                0.45, 0.40, 0.0, 0.55, 0.20,
                "frost-marrow", 5, 12,
                "fauna-frost-howl",
                "Выносливое мигрирующее стадо холодных гиперземель."),
            new(
                "ridge_stalker",
                "Гребнеспинный охотник",
                GiantFaunaRole.Predator,
                "молодняк травоядных и падальщики",
                18,
                predators,
                8.0, 15.0, 3.5, 6.0, 2200.0, 6500.0,
                0.70, 0.75,
                2, 6, HerdBehavior.Pack, MigrationPattern.Nomadic,
                240.0,
                new[] { "armored_browser", "dune_colossus", "frost_strider" },
                0.0, 0.20, 0.80, 0.10, 0.60,
                "predator-fang", 2, 5,
                "fauna-stalker-hiss",
                "Стайный хищник с костяным гребнем; следует за стадами травоядных."),
            new(
                "apex_tyrant",
                "Коронованный тиран",
                GiantFaunaRole.Predator,
                "крупные травоядные и крупные падальщики",
                12,
                new[] { PlanetType.Jungle, PlanetType.Oceanic, PlanetType.Rocky, PlanetType.Exotic },
                11.0, 20.0, 5.0, 9.0, 6000.0, 15000.0,
                0.85, 0.95,
                1, 2, HerdBehavior.Solitary, MigrationPattern.RoundTrip,
                320.0,
                new[] { "titan_grazer", "marsh_colossus", "dune_colossus" },
                0.0, 0.30, 0.95, 0.05, 0.80,
                "tyrant-claw", 3, 6,
                "fauna-tyrant-roar",
                "Верховный одиночный хищник; держит огромную территорию и опасен для поселений."),
            new(
                "carrion_ripper",
                "Падальщик-разрушитель",
                GiantFaunaRole.Scavenger,
                "падаль, яйца, ослабленные животные",
                13,
                scavengers,
                6.0, 11.0, 2.5, 4.5, 1200.0, 3600.0,
                0.40, 0.45,
                2, 5, HerdBehavior.Pack, MigrationPattern.Nomadic,
                160.0,
                Array.Empty<string>(),
                0.10, 0.30, 0.15, 0.30, 0.40,
                "ripper-gland", 2, 4,
                "fauna-ripper-snarl",
                "Стайный падальщик с мощными челюстями; кружит у следов охоты и свалок."),
            new(
                "canopy_creeper",
                "Кроновый древолаз",
                GiantFaunaRole.Predator,
                "древесные виды, птицы, мелкая фауна крон",
                11,
                jungleOcean,
                5.0, 9.0, 2.0, 3.5, 700.0, 2200.0,
                0.55, 0.50,
                2, 4, HerdBehavior.Pack, MigrationPattern.Sedentary,
                90.0,
                new[] { "armored_browser", "titan_grazer" },
                0.0, 0.10, 0.55, 0.20, 0.35,
                "creeper-silk", 3, 7,
                "fauna-creeper-click",
                "Хищник крон, живущий на гипердеревьях и защищающий их от паразитов."),
        };

        return new ReadOnlyCollection<GiantFaunaDefinition>(list);
    }
}
