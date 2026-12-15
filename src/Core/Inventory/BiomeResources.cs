using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Inventory;

/// <summary>Запись таблицы добычи ресурса для биома/типа планеты.</summary>
/// <param name="ItemId">Идентификатор ресурса из <see cref="ItemDefs"/>.</param>
/// <param name="Weight">Относительный вес при выборе узла (больше 0).</param>
/// <param name="MinYield">Минимальный выход за цикл добычи.</param>
/// <param name="MaxYield">Максимальный выход за цикл добычи.</param>
/// <param name="IsRare">Редкий ресурс.</param>
/// <param name="MinTier">Минимальный тир мультитула.</param>
/// <param name="Mode">Требуемый режим мультитула.</param>
/// <param name="NodeKind">Тип узла на поверхности.</param>
public sealed record BiomeHarvestEntry(
    int ItemId,
    int Weight,
    int MinYield,
    int MaxYield,
    bool IsRare,
    ToolTier MinTier,
    ToolMode Mode,
    ResourceNodeKind NodeKind);

/// <summary>Детерминированный результат броска узла ресурсов.</summary>
/// <param name="ItemId">Идентификатор ресурса.</param>
/// <param name="Amount">Количество единиц за цикл добычи.</param>
/// <param name="IsRare">Редкий ли ресурс.</param>
/// <param name="RequiredTier">Минимальный тир инструмента.</param>
/// <param name="Mode">Требуемый режим.</param>
/// <param name="NodeKind">Тип узла.</param>
/// <param name="TierSufficient">Достаточен ли тир переданного инструмента.</param>
public sealed record BiomeResourceRoll(
    int ItemId,
    int Amount,
    bool IsRare,
    ToolTier RequiredTier,
    ToolMode Mode,
    ResourceNodeKind NodeKind,
    bool TierSufficient);

/// <summary>
/// Таблицы ресурсов по биомам и детерминированный бросок узла.
/// </summary>
/// <remarks>
/// Газовые гиганты не сажаются: таблица пуста, <see cref="RollNode"/> возвращает <see langword="null"/>.
/// Бросок зависит только от типа планеты, сида площадки и номера узла; <c>System.Random</c> не используется.
/// </remarks>
public static class BiomeResourceTable
{
    private static readonly BiomeHarvestEntry[] RockyEntries =
    {
        new(ItemDefs.StoneId, 30, 1, 3, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.IronOreId, 22, 1, 3, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.NickelId, 14, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.CopperId, 14, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.QuartzId, 12, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.RareEarthMetalsId, 5, 1, 2, true, ToolTier.MkIII, ToolMode.Mining, ResourceNodeKind.Vein),
    };

    private static readonly BiomeHarvestEntry[] DesertEntries =
    {
        new(ItemDefs.SandId, 35, 1, 3, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.IronOreId, 12, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.QuartzId, 10, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.SaltId, 10, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.PlantsId, 4, 1, 2, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.CrudeOilId, 7, 1, 2, true, ToolTier.MkII, ToolMode.Drill, ResourceNodeKind.Liquid),
    };

    private static readonly BiomeHarvestEntry[] OceanicEntries =
    {
        new(ItemDefs.WoodId, 22, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.FiberId, 20, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.PlantsId, 18, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.PlantFoodId, 16, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.WaterId, 14, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Liquid),
        new(ItemDefs.StoneId, 10, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
    };

    private static readonly BiomeHarvestEntry[] JungleEntries =
    {
        new(ItemDefs.WoodId, 20, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.FiberId, 18, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.PlantsId, 20, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.PlantFoodId, 18, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.WaterId, 10, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Liquid),
        new(ItemDefs.StoneId, 8, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
    };

    private static readonly BiomeHarvestEntry[] IceEntries =
    {
        new(ItemDefs.IceId, 38, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Rock),
        new(ItemDefs.CryoSaltsId, 18, 1, 2, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Rock),
        new(ItemDefs.IronOreId, 12, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.MethaneId, 10, 1, 2, true, ToolTier.MkII, ToolMode.Drill, ResourceNodeKind.Plume),
    };

    private static readonly BiomeHarvestEntry[] VolcanicEntries =
    {
        new(ItemDefs.BasaltId, 26, 1, 3, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.SulfurId, 22, 1, 3, false, ToolTier.MkII, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.IronOreId, 18, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.ObsidianId, 12, 1, 2, true, ToolTier.MkIII, ToolMode.Mining, ResourceNodeKind.Rock),
        new(ItemDefs.RareEarthMetalsId, 6, 1, 2, true, ToolTier.MkIII, ToolMode.Mining, ResourceNodeKind.Vein),
    };

    private static readonly BiomeHarvestEntry[] ToxicEntries =
    {
        new(ItemDefs.AcidReagentsId, 28, 1, 3, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Liquid),
        new(ItemDefs.BiotoxinsId, 20, 1, 2, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.PlantsId, 12, 1, 2, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.RareGasesId, 15, 1, 2, true, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Plume),
        new(ItemDefs.IronOreId, 12, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
    };

    private static readonly BiomeHarvestEntry[] RadioactiveEntries =
    {
        new(ItemDefs.UraniumId, 26, 1, 2, false, ToolTier.MkII, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.IsotopesId, 16, 1, 2, false, ToolTier.MkII, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.IronOreId, 18, 1, 2, false, ToolTier.MkI, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.RareEarthMetalsId, 8, 1, 2, true, ToolTier.MkIII, ToolMode.Mining, ResourceNodeKind.Vein),
    };

    private static readonly BiomeHarvestEntry[] ExoticEntries =
    {
        new(ItemDefs.CrystalsId, 24, 1, 2, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Crystal),
        new(ItemDefs.ExoticElementsId, 16, 1, 2, true, ToolTier.MkII, ToolMode.Harvest, ResourceNodeKind.Crystal),
        new(ItemDefs.RareEarthMetalsId, 10, 1, 2, true, ToolTier.MkIII, ToolMode.Mining, ResourceNodeKind.Vein),
        new(ItemDefs.PlantsId, 10, 1, 2, false, ToolTier.MkI, ToolMode.Harvest, ResourceNodeKind.Forest),
        new(ItemDefs.IsotopesId, 6, 1, 2, true, ToolTier.MkII, ToolMode.Harvest, ResourceNodeKind.Crystal),
    };

    private static readonly BiomeHarvestEntry[] NoEntries = Array.Empty<BiomeHarvestEntry>();

    /// <summary>Возвращает таблицу добычи для типа планеты (для газового гиганта — пустой список).</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static IReadOnlyList<BiomeHarvestEntry> GetEntries(PlanetType planetType) => planetType switch
    {
        PlanetType.Rocky => RockyEntries,
        PlanetType.Desert => DesertEntries,
        PlanetType.Oceanic => OceanicEntries,
        PlanetType.Jungle => JungleEntries,
        PlanetType.Ice => IceEntries,
        PlanetType.Volcanic => VolcanicEntries,
        PlanetType.Toxic => ToxicEntries,
        PlanetType.Radioactive => RadioactiveEntries,
        PlanetType.Exotic => ExoticEntries,
        PlanetType.GasGiant => NoEntries,
        _ => NoEntries,
    };

    /// <summary>Возвращает список доступных ресурсов биома (уникальные id в порядке таблицы).</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static IReadOnlyList<int> GetResourceIds(PlanetType planetType)
    {
        IReadOnlyList<BiomeHarvestEntry> entries = GetEntries(planetType);
        var ids = new List<int>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            int id = entries[i].ItemId;
            if (!ids.Contains(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    /// <summary>Можно ли добывать ресурсы на планете данного типа.</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static bool CanHarvest(PlanetType planetType)
        => planetType != PlanetType.GasGiant && GetEntries(planetType).Count > 0;

    /// <summary>
    /// Детерминированно бросает ресурс узла по (тип, сид, номер узла, тир инструмента).
    /// </summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="siteSeed">Сид площадки/планеты.</param>
    /// <param name="nodeIndex">Номер узла.</param>
    /// <param name="toolTier">Тир мультитула (влияет только на <see cref="BiomeResourceRoll.TierSufficient"/>).</param>
    /// <returns>Результат броска или <see langword="null"/> для газового гиганта/пустой таблицы.</returns>
    public static BiomeResourceRoll? RollNode(
        PlanetType planetType,
        ulong siteSeed,
        int nodeIndex,
        ToolTier toolTier = ToolTier.MkI)
    {
        IReadOnlyList<BiomeHarvestEntry> entries = GetEntries(planetType);
        if (!EnvironmentTable.IsLandable(planetType) || entries.Count == 0)
        {
            return null;
        }

        var random = new DeterministicRandom(SeedHelper.Combine(
            siteSeed,
            SeedHelper.FromString("resource-nodes"),
            (ulong)(uint)(int)planetType,
            (ulong)(uint)nodeIndex));

        int totalWeight = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            totalWeight += entries[i].Weight;
        }

        int pick = random.NextInt(0, totalWeight);
        int accumulated = 0;
        BiomeHarvestEntry chosen = entries[0];
        for (int i = 0; i < entries.Count; i++)
        {
            accumulated += entries[i].Weight;
            if (pick < accumulated)
            {
                chosen = entries[i];
                break;
            }
        }

        int amount = chosen.MaxYield > chosen.MinYield
            ? random.NextInt(chosen.MinYield, chosen.MaxYield + 1)
            : chosen.MinYield;
        bool tierSufficient = (int)toolTier >= (int)chosen.MinTier;
        return new BiomeResourceRoll(
            chosen.ItemId,
            amount,
            chosen.IsRare,
            chosen.MinTier,
            chosen.Mode,
            chosen.NodeKind,
            tierSufficient);
    }
}
