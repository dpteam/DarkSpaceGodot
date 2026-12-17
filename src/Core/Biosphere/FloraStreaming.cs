using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Biosphere;

/// <summary>Каталог бюджетов стриминга/LOD флоры для LowSpec/Medium/High.</summary>
public static class FloraBudgetCatalog
{
    private static readonly FloraStreamingBudget LowSpecBudget = new(
        FloraQualityTier.LowSpec,
        MaxActiveTrees: 72,
        MaxActiveUnderstory: 40,
        MaxActivePatches: 4,
        LodHighDistanceMeters: 18.0,
        LodMediumDistanceMeters: 45.0,
        LodLowDistanceMeters: 85.0,
        CullDistanceMeters: 110.0,
        UnderstoryShare01: 0.25,
        ShadowsEnabled: false,
        CostPerTree: 1,
        CostPerUnderstory: 1,
        BudgetCostPerFrame: 180);

    private static readonly FloraStreamingBudget MediumBudget = new(
        FloraQualityTier.Medium,
        MaxActiveTrees: 160,
        MaxActiveUnderstory: 140,
        MaxActivePatches: 6,
        LodHighDistanceMeters: 28.0,
        LodMediumDistanceMeters: 70.0,
        LodLowDistanceMeters: 130.0,
        CullDistanceMeters: 170.0,
        UnderstoryShare01: 0.6,
        ShadowsEnabled: true,
        CostPerTree: 1,
        CostPerUnderstory: 1,
        BudgetCostPerFrame: 420);

    private static readonly FloraStreamingBudget HighBudget = new(
        FloraQualityTier.High,
        MaxActiveTrees: 320,
        MaxActiveUnderstory: 320,
        MaxActivePatches: 8,
        LodHighDistanceMeters: 36.0,
        LodMediumDistanceMeters: 95.0,
        LodLowDistanceMeters: 170.0,
        CullDistanceMeters: 220.0,
        UnderstoryShare01: 1.0,
        ShadowsEnabled: true,
        CostPerTree: 1,
        CostPerUnderstory: 1,
        BudgetCostPerFrame: 800);

    private static readonly IReadOnlyList<FloraStreamingBudget> AllValue = new[]
    {
        LowSpecBudget,
        MediumBudget,
        HighBudget,
    };

    /// <summary>Все бюджеты в порядке роста качества.</summary>
    public static IReadOnlyList<FloraStreamingBudget> All => AllValue;

    /// <summary>Возвращает бюджет для тира качества.</summary>
    /// <param name="tier">Тир качества.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тир не определён.</exception>
    public static FloraStreamingBudget Get(FloraQualityTier tier) => tier switch
    {
        FloraQualityTier.LowSpec => LowSpecBudget,
        FloraQualityTier.Medium => MediumBudget,
        FloraQualityTier.High => HighBudget,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Неизвестный тир качества флоры."),
    };

    /// <summary>Бюджет по флагу слабого устройства: LowSpec или High.</summary>
    /// <param name="lowSpec">true — слабое устройство.</param>
    public static FloraStreamingBudget GetForDevice(bool lowSpec)
        => lowSpec ? LowSpecBudget : HighBudget;
}

/// <summary>
/// Детерминированный планировщик стриминга/LOD флоры: выбирает активные патчи и экземпляры
/// в радиусе отсечения, назначает LOD по дистанции и строго соблюдает бюджет тира.
/// </summary>
public static class FloraStreamingPlanner
{
    /// <summary>
    /// Строит план стриминга для региона и позиции наблюдателя.
    /// </summary>
    /// <param name="region">Регион флоры.</param>
    /// <param name="viewerX">Координата наблюдателя X, м.</param>
    /// <param name="viewerZ">Координата наблюдателя Z, м.</param>
    /// <param name="tier">Тир качества/бюджет.</param>
    /// <returns>План стриминга, гарантированно укладывающийся в бюджет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="region"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если тир не определён.</exception>
    public static FloraStreamingFrame Plan(
        FloraRegion region,
        double viewerX,
        double viewerZ,
        FloraQualityTier tier)
    {
        ArgumentNullException.ThrowIfNull(region);
        FloraStreamingBudget budget = FloraBudgetCatalog.Get(tier);
        double vx = double.IsFinite(viewerX) ? viewerX : 0.0;
        double vz = double.IsFinite(viewerZ) ? viewerZ : 0.0;

        // 1. Активные патчи: только с деревьями/подлеском, по дистанции до AABB, в пределах отсечения.
        var patchDistances = new List<(int Index, double Distance)>();
        for (int i = 0; i < region.Patches.Count; i++)
        {
            FloraPatch patch = region.Patches[i];
            if (patch.TreeCount + patch.UnderstoryCount <= 0)
            {
                continue;
            }

            double distance = DistanceToPatch(patch, vx, vz);
            if (distance <= budget.CullDistanceMeters)
            {
                patchDistances.Add((i, distance));
            }
        }

        patchDistances.Sort((left, right) =>
        {
            int compare = left.Distance.CompareTo(right.Distance);
            return compare != 0 ? compare : left.Index.CompareTo(right.Index);
        });

        int activePatchLimit = Math.Min(budget.MaxActivePatches, patchDistances.Count);
        var activePatchIds = new List<string>(activePatchLimit);
        var activePatchSet = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < activePatchLimit; i++)
        {
            FloraPatch patch = region.Patches[patchDistances[i].Index];
            activePatchIds.Add(patch.Id);
            activePatchSet.Add(patch.Id);
        }

        // 2. Кандидаты-экземпляры из активных патчей в пределах отсечения.
        var candidates = new List<(int Index, double Distance)>();
        for (int i = 0; i < region.Trees.Count; i++)
        {
            TreeInstance tree = region.Trees[i];
            if (!activePatchSet.Contains(tree.PatchId))
            {
                continue;
            }

            double dx = tree.X - vx;
            double dz = tree.Z - vz;
            double distance = Math.Sqrt((dx * dx) + (dz * dz));
            if (distance <= budget.CullDistanceMeters)
            {
                candidates.Add((i, distance));
            }
        }

        candidates.Sort((left, right) =>
        {
            int compare = left.Distance.CompareTo(right.Distance);
            return compare != 0 ? compare : left.Index.CompareTo(right.Index);
        });

        // 3. Набор в пределах бюджета по типам и суммарной стоимости.
        int understoryLimit = (int)Math.Floor(budget.MaxActiveUnderstory * Math.Clamp(budget.UnderstoryShare01, 0.0, 1.0));
        int activeTrees = 0;
        int activeUnderstory = 0;
        int totalCost = 0;
        var entries = new List<FloraStreamEntry>(Math.Min(candidates.Count, budget.MaxActiveTrees + budget.MaxActiveUnderstory));
        for (int i = 0; i < candidates.Count; i++)
        {
            TreeInstance tree = region.Trees[candidates[i].Index];
            double distance = candidates[i].Distance;
            int cost = tree.IsUnderstory ? budget.CostPerUnderstory : budget.CostPerTree;
            if (tree.IsUnderstory)
            {
                if (activeUnderstory >= understoryLimit)
                {
                    continue;
                }
            }
            else if (activeTrees >= budget.MaxActiveTrees)
            {
                continue;
            }

            if (totalCost + cost > budget.BudgetCostPerFrame)
            {
                continue;
            }

            FloraLodLevel lod = LodFor(distance, budget);
            entries.Add(new FloraStreamEntry(
                tree.Id,
                tree.PatchId,
                tree.SpeciesId,
                tree.X,
                tree.Z,
                distance,
                lod,
                tree.IsUnderstory,
                budget.ShadowsEnabled && lod is FloraLodLevel.High or FloraLodLevel.Medium,
                cost));
            totalCost += cost;
            if (tree.IsUnderstory)
            {
                activeUnderstory++;
            }
            else
            {
                activeTrees++;
            }
        }

        int culled = region.Trees.Count - entries.Count;
        bool withinBudget = activeTrees <= budget.MaxActiveTrees
            && activeUnderstory <= budget.MaxActiveUnderstory
            && totalCost <= budget.BudgetCostPerFrame
            && activePatchIds.Count <= budget.MaxActivePatches;
        return new FloraStreamingFrame
        {
            Budget = budget,
            Entries = entries,
            ActivePatchIds = activePatchIds,
            ActiveTreeCount = activeTrees,
            ActiveUnderstoryCount = activeUnderstory,
            TotalCost = totalCost,
            CulledCount = Math.Max(0, culled),
            WithinBudget = withinBudget,
        };
    }

    /// <summary>Назначает LOD по расстоянию до наблюдателя.</summary>
    /// <param name="distanceMeters">Дистанция, м.</param>
    /// <param name="budget">Бюджет/пороги LOD.</param>
    public static FloraLodLevel LodFor(double distanceMeters, FloraStreamingBudget budget)
    {
        ArgumentNullException.ThrowIfNull(budget);
        if (distanceMeters <= budget.LodHighDistanceMeters)
        {
            return FloraLodLevel.High;
        }

        if (distanceMeters <= budget.LodMediumDistanceMeters)
        {
            return FloraLodLevel.Medium;
        }

        if (distanceMeters <= budget.LodLowDistanceMeters)
        {
            return FloraLodLevel.Low;
        }

        return FloraLodLevel.Billboard;
    }

    private static double DistanceToPatch(FloraPatch patch, double x, double z)
    {
        double dx = x < patch.BoundsMinX ? patch.BoundsMinX - x : (x > patch.BoundsMaxX ? x - patch.BoundsMaxX : 0.0);
        double dz = z < patch.BoundsMinZ ? patch.BoundsMinZ - z : (z > patch.BoundsMaxZ ? z - patch.BoundsMaxZ : 0.0);
        return Math.Sqrt((dx * dx) + (dz * dz));
    }
}
