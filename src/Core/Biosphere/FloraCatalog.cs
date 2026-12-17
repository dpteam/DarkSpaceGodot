using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Biosphere;

/// <summary>
/// Каталог видов флоры: хвойные, широколиственные, пальмы, гигантские папоротники, грибные,
/// цветущие, кустарники и травы. Все данные — константные и детерминированные.
/// </summary>
public static class FloraCatalog
{
    private static readonly IReadOnlyList<FloraSpeciesDefinition> AllValue = Build();
    private static readonly IReadOnlyDictionary<string, FloraSpeciesDefinition> ByIdValue = BuildIndex();

    /// <summary>Все виды в стабильном порядке.</summary>
    public static IReadOnlyList<FloraSpeciesDefinition> All => AllValue;

    /// <summary>Число видов в каталоге.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Находит вид по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static FloraSpeciesDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out FloraSpeciesDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает вид по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если вид не найден.</exception>
    public static FloraSpeciesDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!ByIdValue.TryGetValue(id, out FloraSpeciesDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Вид флоры '{id}' не найден в каталоге.");
        }

        return definition;
    }

    /// <summary>Возвращает виды указанного архетипа (без гипердеревьев, если не запрошены).</summary>
    /// <param name="kind">Архетип флоры.</param>
    public static IReadOnlyList<FloraSpeciesDefinition> ForKind(FloraKind kind)
    {
        var list = new List<FloraSpeciesDefinition>();
        for (int i = 0; i < AllValue.Count; i++)
        {
            if (AllValue[i].Kind == kind)
            {
                list.Add(AllValue[i]);
            }
        }

        return new ReadOnlyCollection<FloraSpeciesDefinition>(list);
    }

    /// <summary>
    /// Виды, подходящие климату по температуре и влажности (строгий фильтр).
    /// </summary>
    /// <param name="climate">Климат планеты.</param>
    /// <param name="understory">true — только подлесок; false — только деревья.</param>
    /// <param name="edge">true — опушечные/полянные виды.</param>
    /// <param name="includeHyper">Включать ли гипердеревья (по умолчанию нет).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="climate"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<FloraSpeciesDefinition> Candidates(
        FloraClimate climate,
        bool understory = false,
        bool edge = false,
        bool includeHyper = false)
    {
        ArgumentNullException.ThrowIfNull(climate);
        var list = new List<FloraSpeciesDefinition>();
        for (int i = 0; i < AllValue.Count; i++)
        {
            FloraSpeciesDefinition species = AllValue[i];
            if (species.Kind == FloraKind.HyperTree && !includeHyper)
            {
                continue;
            }

            if (species.IsUnderstory != understory)
            {
                continue;
            }

            if (edge && !IsEdgeKind(species.Kind))
            {
                continue;
            }

            if (!climate.IsAirless && climate.HasSolidSurface
                && climate.TemperatureC >= species.MinTemperatureC
                && climate.TemperatureC <= species.MaxTemperatureC
                && climate.Humidity01 >= species.MinHumidity01)
            {
                list.Add(species);
            }
        }

        return new ReadOnlyCollection<FloraSpeciesDefinition>(list);
    }

    /// <summary>
    /// Взвешенно выбирает вид по климату (с детерминированным ГПСЧ).
    /// Если строгих кандидатов нет, используется мягкий балл пригодности (вид не возвращает null).
    /// </summary>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <param name="climate">Климат планеты.</param>
    /// <param name="understory">Подлесок ли нужен.</param>
    /// <param name="edge">Опушечный ли вид.</param>
    /// <param name="includeHyper">Включать ли гипердеревья.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> или <paramref name="climate"/> равны <see langword="null"/>.</exception>
    public static FloraSpeciesDefinition PickSpecies(
        DeterministicRandom random,
        FloraClimate climate,
        bool understory = false,
        bool edge = false,
        bool includeHyper = false)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(climate);

        IReadOnlyList<FloraSpeciesDefinition> strict = Candidates(climate, understory, edge, includeHyper);
        if (strict.Count == 0 && edge)
        {
            strict = Candidates(climate, understory, edge: false, includeHyper);
        }

        if (strict.Count > 0)
        {
            return PickWeighted(random, strict, climate, edge);
        }

        // Мягкий резерв: выбираем по баллу пригодности среди нужной формы.
        var relaxed = new List<FloraSpeciesDefinition>();
        for (int i = 0; i < AllValue.Count; i++)
        {
            FloraSpeciesDefinition species = AllValue[i];
            if (species.Kind == FloraKind.HyperTree && !includeHyper)
            {
                continue;
            }

            if (species.IsUnderstory == understory)
            {
                relaxed.Add(species);
            }
        }

        return PickWeighted(random, relaxed, climate, edge);
    }

    private static FloraSpeciesDefinition PickWeighted(
        DeterministicRandom random,
        IReadOnlyList<FloraSpeciesDefinition> candidates,
        FloraClimate climate,
        bool edge)
    {
        double total = 0.0;
        var weights = new double[candidates.Count];
        for (int i = 0; i < candidates.Count; i++)
        {
            double weight = Math.Max(1, candidates[i].Weight) * Suitability(candidates[i], climate, edge);
            weights[i] = Math.Max(0.001, weight);
            total += weights[i];
        }

        double roll = random.NextDouble() * total;
        double cumulative = 0.0;
        for (int i = 0; i < candidates.Count; i++)
        {
            cumulative += weights[i];
            if (roll <= cumulative)
            {
                return candidates[i];
            }
        }

        return candidates[candidates.Count - 1];
    }

    /// <summary>Балл пригодности вида климату (0..~2): температура, влажность, биомные предпочтения.</summary>
    /// <param name="species">Вид флоры.</param>
    /// <param name="climate">Климат.</param>
    /// <param name="edge">Опушечный контекст.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="species"/> или <paramref name="climate"/> равны <see langword="null"/>.</exception>
    public static double Suitability(FloraSpeciesDefinition species, FloraClimate climate, bool edge = false)
    {
        ArgumentNullException.ThrowIfNull(species);
        ArgumentNullException.ThrowIfNull(climate);

        double temp = climate.TemperatureC;
        double tempFit;
        if (temp >= species.MinTemperatureC && temp <= species.MaxTemperatureC)
        {
            tempFit = 1.0;
        }
        else
        {
            double distance = temp < species.MinTemperatureC
                ? species.MinTemperatureC - temp
                : temp - species.MaxTemperatureC;
            tempFit = Math.Clamp(1.0 - (distance / 25.0), 0.02, 1.0);
        }

        double humidityFit = 1.0 + (0.5 * (1.0 - Math.Abs(climate.Humidity01 - species.PrefersHumidity01)));
        if (climate.Humidity01 < species.MinHumidity01)
        {
            double deficit = species.MinHumidity01 - climate.Humidity01;
            humidityFit *= Math.Clamp(1.0 - (deficit * 2.5), 0.05, 1.0);
        }

        double biomeBonus = 1.0;
        PlanetType biome = climate.PlanetType;
        if (biome is PlanetType.Jungle or PlanetType.Oceanic)
        {
            if (species.Kind is FloraKind.Palm or FloraKind.GiantFern or FloraKind.Fungal)
            {
                biomeBonus = 1.35;
            }
            else if (species.Kind is FloraKind.Broadleaf or FloraKind.Flowering)
            {
                biomeBonus = 1.15;
            }
        }
        else if (biome is PlanetType.Desert)
        {
            if (species.Kind is FloraKind.Palm or FloraKind.Shrub or FloraKind.Grass)
            {
                biomeBonus = 1.4;
            }
        }
        else if (biome is PlanetType.Ice)
        {
            if (species.Kind is FloraKind.Conifer or FloraKind.Shrub or FloraKind.Grass)
            {
                biomeBonus = 1.5;
            }
        }
        else if (biome is PlanetType.Volcanic or PlanetType.Toxic or PlanetType.Radioactive)
        {
            if (species.Kind is FloraKind.Fungal or FloraKind.Grass or FloraKind.Shrub)
            {
                biomeBonus = 1.25;
            }
        }

        if (edge)
        {
            biomeBonus *= species.Kind switch
            {
                FloraKind.Flowering => 1.5,
                FloraKind.Shrub or FloraKind.Grass => 1.3,
                FloraKind.Broadleaf => 1.1,
                _ => 0.8,
            };
        }

        return Math.Max(0.02, tempFit * humidityFit * biomeBonus);
    }

    private static bool IsEdgeKind(FloraKind kind)
        => kind is FloraKind.Flowering or FloraKind.Shrub or FloraKind.Grass or FloraKind.Broadleaf or FloraKind.GiantFern;

    private static IReadOnlyDictionary<string, FloraSpeciesDefinition> BuildIndex()
    {
        var index = new Dictionary<string, FloraSpeciesDefinition>(AllValue.Count, StringComparer.Ordinal);
        foreach (FloraSpeciesDefinition definition in AllValue)
        {
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор вида флоры: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, FloraSpeciesDefinition>(index);
    }

    private static IReadOnlyList<FloraSpeciesDefinition> Build()
    {
        // Базовые цвета: хвоя, листва, тропическая зелень, грибная биолюминесценция, цветы.
        RgbColor pine = new(0.12f, 0.30f, 0.18f);
        RgbColor fir = new(0.16f, 0.34f, 0.22f);
        RgbColor oak = new(0.24f, 0.46f, 0.18f);
        RgbColor birch = new(0.42f, 0.58f, 0.26f);
        RgbColor palm = new(0.22f, 0.52f, 0.20f);
        RgbColor fern = new(0.16f, 0.48f, 0.26f);
        RgbColor fungusA = new(0.52f, 0.38f, 0.62f);
        RgbColor fungusB = new(0.36f, 0.48f, 0.58f);
        RgbColor blossom = new(0.36f, 0.54f, 0.30f);
        RgbColor orchid = new(0.30f, 0.50f, 0.34f);
        RgbColor shrub = new(0.28f, 0.48f, 0.22f);
        RgbColor thorn = new(0.42f, 0.44f, 0.24f);
        RgbColor grass = new(0.40f, 0.56f, 0.24f);
        RgbColor sedge = new(0.32f, 0.50f, 0.28f);
        RgbColor mushroom = new(0.66f, 0.56f, 0.72f);
        RgbColor autumnRed = new(0.78f, 0.30f, 0.12f);
        RgbColor autumnGold = new(0.84f, 0.62f, 0.18f);
        RgbColor autumnAmber = new(0.76f, 0.46f, 0.16f);
        RgbColor blossomPink = new(0.92f, 0.56f, 0.72f);
        RgbColor blossomGold = new(0.95f, 0.82f, 0.34f);
        RgbColor orchidViolet = new(0.76f, 0.52f, 0.88f);
        RgbColor glowCyan = new(0.42f, 0.86f, 0.82f);

        var list = new List<FloraSpeciesDefinition>
        {
            new("pine_ferrous", "Сосна железная", FloraKind.Conifer, FloraForm.Tree, 22,
                -28.0, 24.0, 0.20, 0.45, 9.0, 26.0, 3.8, 8.5, 0.35, 0.85, 0.70, 0.45,
                "wood", 2, 5, "forest-pines", "resin", pine, autumnAmber, new RgbColor(0.82f, 0.74f, 0.36f)),
            new("fir_highland", "Пихта нагорная", FloraKind.Conifer, FloraForm.Tree, 18,
                -32.0, 18.0, 0.25, 0.55, 12.0, 32.0, 3.5, 7.5, 0.35, 0.95, 0.76, 0.5,
                "wood", 2, 6, "forest-pines", "resin", fir, autumnAmber, new RgbColor(0.70f, 0.68f, 0.32f)),
            new("oak_broadleaf", "Дуб широколистный", FloraKind.Broadleaf, FloraForm.Tree, 24,
                -8.0, 34.0, 0.34, 0.58, 10.0, 24.0, 5.0, 11.5, 0.45, 1.05, 0.78, 0.55,
                "wood", 3, 6, "forest-leaves", "wet-leaves", oak, autumnGold, new RgbColor(0.88f, 0.78f, 0.36f)),
            new("birch_pale", "Берёза бледная", FloraKind.Broadleaf, FloraForm.Tree, 16,
                -18.0, 26.0, 0.30, 0.5, 8.0, 20.0, 3.2, 7.0, 0.25, 0.65, 0.55, 0.35,
                "wood", 1, 4, "forest-leaves", "wet-leaves", birch, autumnGold, new RgbColor(0.80f, 0.84f, 0.42f)),
            new("palm_dune", "Пальма дюнная", FloraKind.Palm, FloraForm.Tree, 20,
                12.0, 48.0, 0.35, 0.62, 7.0, 18.0, 3.5, 8.0, 0.28, 0.6, 0.62, 0.38,
                "fruit", 2, 5, "forest-palms", "warm-sand", palm, autumnGold, new RgbColor(0.94f, 0.72f, 0.28f)),
            new("palm_royal", "Пальма королевская", FloraKind.Palm, FloraForm.Tree, 16,
                16.0, 44.0, 0.5, 0.78, 9.0, 22.0, 4.0, 9.0, 0.3, 0.7, 0.68, 0.42,
                "fruit", 2, 6, "forest-palms", "warm-sand", new RgbColor(0.16f, 0.48f, 0.18f), autumnGold, new RgbColor(0.96f, 0.66f, 0.24f)),
            new("fern_giant", "Папоротник-гигант", FloraKind.GiantFern, FloraForm.Tree, 18,
                10.0, 38.0, 0.55, 0.8, 6.0, 16.0, 3.5, 8.5, 0.32, 0.75, 0.66, 0.6,
                "fiber", 2, 5, "forest-jungle", "moss", fern, autumnAmber, new RgbColor(0.52f, 0.72f, 0.30f)),
            new("fern_umbra", "Папоротник теневой", FloraKind.GiantFern, FloraForm.Tree, 14,
                4.0, 30.0, 0.62, 0.85, 4.5, 12.0, 3.0, 7.0, 0.26, 0.6, 0.72, 0.68,
                "fiber", 1, 4, "forest-jungle", "moss", new RgbColor(0.12f, 0.40f, 0.22f), autumnAmber, new RgbColor(0.42f, 0.68f, 0.36f)),
            new("mushroom_spire", "Грибок-шпиль", FloraKind.Fungal, FloraForm.Tree, 12,
                -2.0, 30.0, 0.5, 0.75, 5.0, 14.0, 2.8, 6.5, 0.35, 0.8, 0.5, 0.58,
                "spores", 1, 4, "forest-fungal", "spores", fungusA, autumnAmber, glowCyan),
            new("cap_lantern", "Гриб-фонарь", FloraKind.Fungal, FloraForm.Tree, 9,
                0.0, 32.0, 0.58, 0.8, 3.5, 9.0, 2.2, 5.0, 0.28, 0.65, 0.42, 0.5,
                "spores", 1, 3, "forest-fungal", "spores", fungusB, autumnAmber, glowCyan),
            new("blossom_crown", "Цветущая крона", FloraKind.Flowering, FloraForm.Tree, 17,
                2.0, 36.0, 0.3, 0.55, 6.0, 16.0, 3.5, 8.0, 0.3, 0.7, 0.56, 0.4,
                "nectar", 1, 4, "forest-bloom", "bloom", blossom, autumnRed, blossomPink),
            new("orchid_tree", "Орхидея древесная", FloraKind.Flowering, FloraForm.Tree, 13,
                14.0, 42.0, 0.5, 0.78, 5.0, 13.0, 3.0, 6.5, 0.25, 0.55, 0.52, 0.42,
                "nectar", 1, 3, "forest-bloom", "bloom", orchid, autumnAmber, orchidViolet),
            new("berry_shrub", "Куст ягодный", FloraKind.Shrub, FloraForm.Shrub, 22,
                -14.0, 38.0, 0.25, 0.5, 0.8, 2.4, 0.8, 2.2, 0.08, 0.2, 0.18, 0.5,
                "berries", 1, 4, "forest-understory", "berries", shrub, autumnRed, new RgbColor(0.72f, 0.18f, 0.28f)),
            new("thorn_bush", "Терновник", FloraKind.Shrub, FloraForm.Shrub, 15,
                -10.0, 44.0, 0.12, 0.3, 0.7, 2.0, 0.7, 1.9, 0.07, 0.18, 0.14, 0.42,
                "fiber", 1, 3, "forest-understory", "dry-herbs", thorn, autumnAmber, new RgbColor(0.62f, 0.42f, 0.20f)),
            new("meadow_grass", "Луговые травы", FloraKind.Grass, FloraForm.Grass, 28,
                -18.0, 46.0, 0.15, 0.45, 0.3, 0.9, 0.25, 0.6, 0.02, 0.06, 0.04, 0.18,
                "fiber", 1, 2, "forest-meadow", "cut-grass", grass, autumnGold, new RgbColor(0.86f, 0.80f, 0.42f)),
            new("forest_sedge", "Лесная осока", FloraKind.Grass, FloraForm.Grass, 22,
                -6.0, 34.0, 0.38, 0.68, 0.35, 1.1, 0.25, 0.65, 0.02, 0.06, 0.06, 0.24,
                "fiber", 1, 2, "forest-meadow", "cut-grass", sedge, autumnAmber, new RgbColor(0.72f, 0.72f, 0.42f)),
            new("glow_mushroom", "Светящийся гриб", FloraKind.Fungal, FloraForm.Fungus, 14,
                0.0, 30.0, 0.55, 0.8, 0.2, 0.6, 0.2, 0.5, 0.05, 0.12, 0.03, 0.14,
                "spores", 1, 2, "forest-fungal", "spores", mushroom, autumnAmber, glowCyan),
        };

        return new ReadOnlyCollection<FloraSpeciesDefinition>(list);
    }
}
