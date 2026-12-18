using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Bases;

/// <summary>
/// Детерминированный валидатор размещения модулей: сетка, поворот, коллизии, уклон грунта,
/// энергетические и кислородные связи, лимиты, очередь и стоимость.
/// </summary>
/// <remarks>
/// Валидатор ничего не меняет в базе и пригоден для «призрака» в редакторе: возвращает полный
/// <see cref="BasePlacementPreview"/> со списком блокирующих проблем и предупреждений.
/// </remarks>
public static class BasePlacementValidator
{
    private const double SlopeEpsilonDegrees = 1e-6;
    private const double PowerEpsilon = 1e-9;

    /// <summary>Оценивает размещение кандидата на сетке участка без изменения состояния.</summary>
    /// <param name="placement">Состояние редактора базы.</param>
    /// <param name="candidate">Заявка на размещение.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="placement"/> или <paramref name="candidate"/> равны <see langword="null"/>.</exception>
    public static BasePlacementPreview Evaluate(BasePlacementState placement, BasePlacementCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(placement);
        ArgumentNullException.ThrowIfNull(candidate);
        BaseState state = placement.Base;
        BaseSite site = state.Site;
        BasePlacementGrid grid = placement.Grid;
        var issues = new List<BasePlacementIssue>();
        var cells = new List<BaseGridCell>();
        double maxSlope = 0.0;
        double slopeLimit = 0.0;
        bool powerLinked = false;
        bool oxygenLinked = false;
        bool requiresOxygen = false;
        int powerSource = -1;
        int oxygenSource = -1;
        int missingItemId = -1;
        int missingCount = 0;
        long missingTotal = 0;
        IReadOnlyList<BaseResourceCost> cost = Array.Empty<BaseResourceCost>();
        BaseModuleDefinition? definition = null;
        BaseSlot? anchorSlot = null;

        bool structuralOk = true;
        if (!BasePlacementRules.IsValidRotation(candidate.Rotation))
        {
            structuralOk = false;
            AddBlocking(issues, BasePlacementErrorCode.InvalidRotation, "Неизвестный поворот модуля.");
        }

        if (!site.CanBuild)
        {
            structuralOk = false;
            AddBlocking(issues, BasePlacementErrorCode.SiteNotAllowed, BaseMessages.SiteNotAllowed(site.RestrictionReason));
        }

        if (!grid.TryGetSlot(candidate.AnchorSlot, out anchorSlot) || anchorSlot is null)
        {
            structuralOk = false;
            AddBlocking(
                issues,
                BasePlacementErrorCode.SlotOutOfRange,
                BaseMessages.SlotOutOfRange(candidate.AnchorSlot, site.SlotCount));
        }

        if (!Enum.IsDefined(typeof(BaseModuleType), candidate.Type)
            || !BaseCatalog.TryGet(candidate.Type, candidate.Tier, out definition)
            || definition is null)
        {
            structuralOk = false;
            AddBlocking(issues, BasePlacementErrorCode.UnknownModule, BaseMessages.UnknownModule(candidate.Type, candidate.Tier));
        }

        if (structuralOk && definition is not null && anchorSlot is not null)
        {
            if (state.GetModule(candidate.AnchorSlot) is not null)
            {
                structuralOk = false;
                AddBlocking(issues, BasePlacementErrorCode.SlotOccupied, BaseMessages.SlotOccupied(candidate.AnchorSlot));
            }
        }

        if (definition is not null && !BaseCatalog.IsCompatible(candidate.Type, site.Kind))
        {
            structuralOk = false;
            AddBlocking(issues, BasePlacementErrorCode.ModuleIncompatible, BaseMessages.ModuleIncompatible(definition, site.Kind));
        }

        if (definition is not null)
        {
            cost = definition.Cost;
            slopeLimit = BasePlacementCatalog.GetMaxSlopeDegrees(candidate.Type);
        }

        if (definition is not null && anchorSlot is not null && BasePlacementRules.IsValidRotation(candidate.Rotation))
        {
            BaseFootprint footprint = BasePlacementCatalog.GetFootprint(candidate.Type) with { Rotation = candidate.Rotation };
            BaseGridCell[] footprintCells = grid.GetCells(footprint, anchorSlot.GridX, anchorSlot.GridY);
            if (footprintCells.Length == 0)
            {
                structuralOk = false;
                AddBlocking(issues, BasePlacementErrorCode.OutOfBounds, BasePlacementMessages.OutOfBounds(definition));
            }
            else
            {
                cells.AddRange(footprintCells);
                for (int i = 0; i < footprintCells.Length; i++)
                {
                    if (placement.IsCellOccupied(footprintCells[i], out int owner) && owner != candidate.AnchorSlot)
                    {
                        structuralOk = false;
                        AddBlocking(
                            issues,
                            BasePlacementErrorCode.Collision,
                            BasePlacementMessages.Collision(footprintCells[i].X, footprintCells[i].Y));
                        break;
                    }
                }
            }
        }

        if (cells.Count > 0)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                double slope = placement.Terrain.SlopeDegrees(site, cells[i]);
                if (slope > maxSlope)
                {
                    maxSlope = slope;
                }
            }

            if (maxSlope > slopeLimit + SlopeEpsilonDegrees)
            {
                AddBlocking(
                    issues,
                    BasePlacementErrorCode.SlopeTooSteep,
                    BasePlacementMessages.SlopeTooSteep(maxSlope, slopeLimit));
            }
        }

        if (definition is not null && cells.Count > 0)
        {
            requiresOxygen = BasePlacementCatalog.RequiresOxygen(site.Kind, candidate.Type, candidate.Tier);
            NetworkEvaluation network = EvaluateNetwork(placement, candidate, definition, cells.ToArray());
            if (definition.PowerConsumption > 0.0)
            {
                powerSource = network.PowerSourceSlot;
                powerLinked = network.PowerSourceSlot >= 0;
                if (!powerLinked)
                {
                    AddBlocking(issues, BasePlacementErrorCode.NoPowerLink, BasePlacementMessages.NoPowerLink);
                }
            }
            else
            {
                powerLinked = true;
            }

            if (requiresOxygen)
            {
                oxygenSource = network.OxygenSourceSlot;
                oxygenLinked = oxygenSource >= 0;
                if (!oxygenLinked)
                {
                    AddBlocking(issues, BasePlacementErrorCode.NoOxygenLink, BasePlacementMessages.NoOxygenLink);
                }
            }
            else
            {
                oxygenLinked = true;
            }

            if (network.DeficitAfter > PowerEpsilon)
            {
                AddWarning(issues, BasePlacementErrorCode.InvalidParameter, BasePlacementMessages.PowerDeficit(network.DeficitAfter));
            }
        }
        else
        {
            oxygenLinked = !BasePlacementCatalog.RequiresOxygen(site.Kind, candidate.Type, candidate.Tier);
        }

        if (definition is not null)
        {
            if (state.CountModules(candidate.Type) >= definition.MaxPerBase)
            {
                AddBlocking(
                    issues,
                    BasePlacementErrorCode.ModuleLimitReached,
                    BaseMessages.ModuleLimitReached(candidate.Type, definition.MaxPerBase));
            }

            if (state.BuildQueue.Count >= BaseSystem.MaxQueueLength)
            {
                AddBlocking(issues, BasePlacementErrorCode.QueueFull, BaseMessages.QueueFull(BaseSystem.MaxQueueLength));
            }

            missingItemId = -1;
            missingCount = 0;
            for (int i = 0; i < definition.Cost.Count; i++)
            {
                BaseResourceCost line = definition.Cost[i];
                int have = state.Stockpile.CountOf(line.ItemId);
                int need = Math.Max(0, line.Count - have);
                if (need <= 0)
                {
                    continue;
                }

                missingTotal += need;
                if (missingItemId < 0)
                {
                    missingItemId = line.ItemId;
                    missingCount = need;
                }
            }

            if (missingTotal > 0)
            {
                AddBlocking(
                    issues,
                    BasePlacementErrorCode.InsufficientResources,
                    BaseMessages.InsufficientResources(definition, MissingDetail(definition, state)));
            }
        }

        BasePlacementErrorCode code = BasePlacementErrorCode.None;
        string message = string.Empty;
        for (int i = 0; i < issues.Count; i++)
        {
            if (issues[i].Blocking)
            {
                code = issues[i].Code;
                message = issues[i].Message;
                break;
            }
        }

        return new BasePlacementPreview(
            code == BasePlacementErrorCode.None,
            code,
            message,
            candidate.Type,
            candidate.Tier,
            candidate.AnchorSlot,
            candidate.Rotation,
            cells,
            maxSlope,
            slopeLimit,
            powerLinked,
            oxygenLinked,
            requiresOxygen,
            powerSource,
            oxygenSource,
            cost,
            missingItemId,
            missingCount,
            issues);
    }

    private static NetworkEvaluation EvaluateNetwork(
        BasePlacementState placement,
        BasePlacementCandidate candidate,
        BaseModuleDefinition candidateDefinition,
        BaseGridCell[] candidateCells)
    {
        var nodes = new List<NetworkNode>(placement.Base.Site.SlotCount + 1);
        double generatedRaw = 0.0;
        double demand = 0.0;

        BaseState state = placement.Base;
        for (int i = 0; i < state.Site.Slots.Count; i++)
        {
            int slotIndex = state.Site.Slots[i].Index;
            BaseModuleState? module = state.GetModule(slotIndex);
            if (module is null || module.Status != BaseModuleStatus.Operational || !module.Enabled)
            {
                continue;
            }

            BaseGridCell[] cells = placement.GetCells(slotIndex);
            if (cells.Length == 0)
            {
                continue;
            }

            BaseModuleDefinition definition = module.Definition;
            nodes.Add(new NetworkNode(
                slotIndex,
                module.Type,
                module.Tier,
                cells,
                definition.PowerOutput > 0.0,
                BasePlacementCatalog.ProvidesOxygen(module.Type, module.Tier)));
            generatedRaw += definition.PowerOutput;
            demand += definition.PowerConsumption;
        }

        int candidateIndex = nodes.Count;
        nodes.Add(new NetworkNode(
            candidate.AnchorSlot,
            candidate.Type,
            candidate.Tier,
            candidateCells,
            candidateDefinition.PowerOutput > 0.0,
            BasePlacementCatalog.ProvidesOxygen(candidate.Type, candidate.Tier)));
        generatedRaw += candidateDefinition.PowerOutput;
        demand += candidateDefinition.PowerConsumption;

        double efficiency = Math.Clamp(state.Site.Restrictions.PowerEfficiencyPercent, 25, 200) / 100.0;
        double deficit = Math.Max(0.0, demand - (generatedRaw * efficiency));

        int powerSource = -1;
        if (candidateDefinition.PowerConsumption > 0.0)
        {
            if (TryFindSource(nodes, candidateIndex, static node => node.PowerSource, out int found))
            {
                powerSource = found;
            }
        }

        int oxygenSource = -1;
        if (BasePlacementCatalog.RequiresOxygen(state.Site.Kind, candidate.Type, candidate.Tier))
        {
            if (TryFindSource(nodes, candidateIndex, static node => node.OxygenSource, out int found))
            {
                oxygenSource = found;
            }
        }

        return new NetworkEvaluation(powerSource, oxygenSource, deficit);
    }

    private static bool TryFindSource(List<NetworkNode> nodes, int startIndex, Func<NetworkNode, bool> isSource, out int sourceSlot)
    {
        sourceSlot = -1;
        if ((uint)startIndex >= (uint)nodes.Count)
        {
            return false;
        }

        var visited = new bool[nodes.Count];
        var queue = new int[nodes.Count];
        int head = 0;
        int tail = 0;
        visited[startIndex] = true;
        queue[tail++] = startIndex;
        while (head < tail)
        {
            int index = queue[head++];
            NetworkNode node = nodes[index];
            if (isSource(node))
            {
                sourceSlot = node.Slot;
                return true;
            }

            for (int next = 0; next < nodes.Count; next++)
            {
                if (visited[next] || !AreLinked(node.Cells, nodes[next].Cells))
                {
                    continue;
                }

                visited[next] = true;
                queue[tail++] = next;
            }
        }

        return false;
    }

    /// <summary>Связь есть, если клетки футпринтов соседствуют в радиусе <see cref="BasePlacementRules.LinkRangeCells"/>.</summary>
    /// <param name="left">Клетки первого модуля.</param>
    /// <param name="right">Клетки второго модуля.</param>
    public static bool AreLinked(IReadOnlyList<BaseGridCell> left, IReadOnlyList<BaseGridCell> right)
    {
        int range = BasePlacementRules.LinkRangeCells;
        for (int i = 0; i < left.Count; i++)
        {
            for (int j = 0; j < right.Count; j++)
            {
                int dx = Math.Abs(left[i].X - right[j].X);
                int dy = Math.Abs(left[i].Y - right[j].Y);
                if (dx <= range && dy <= range)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string MissingDetail(BaseModuleDefinition definition, BaseState state)
    {
        var parts = new List<string>();
        for (int i = 0; i < definition.Cost.Count; i++)
        {
            BaseResourceCost line = definition.Cost[i];
            int need = line.Count - state.Stockpile.CountOf(line.ItemId);
            if (need <= 0)
            {
                continue;
            }

            string name = ItemDefs.TryGet(line.ItemId, out ItemDef? item) && item is not null
                ? item.Name
                : line.ItemId.ToString(CultureInfo.InvariantCulture);
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{name} ×{need}"));
        }

        return string.Join(", ", parts);
    }

    private static void AddBlocking(List<BasePlacementIssue> issues, BasePlacementErrorCode code, string message)
    {
        for (int i = 0; i < issues.Count; i++)
        {
            if (issues[i].Blocking && issues[i].Code == code && issues[i].Message == message)
            {
                return;
            }
        }

        if (issues.Count < BasePlacementRules.MaxIssues)
        {
            issues.Add(new BasePlacementIssue(code, message, true));
        }
    }

    private static void AddWarning(List<BasePlacementIssue> issues, BasePlacementErrorCode code, string message)
    {
        if (issues.Count < BasePlacementRules.MaxIssues)
        {
            issues.Add(new BasePlacementIssue(code, message, false));
        }
    }

    private readonly record struct NetworkNode(
        int Slot,
        BaseModuleType Type,
        int Tier,
        BaseGridCell[] Cells,
        bool PowerSource,
        bool OxygenSource);

    private readonly record struct NetworkEvaluation(int PowerSourceSlot, int OxygenSourceSlot, double DeficitAfter);
}