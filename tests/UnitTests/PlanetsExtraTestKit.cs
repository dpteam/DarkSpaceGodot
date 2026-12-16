using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие хелперы тестов модуля планетных диковин.</summary>
internal static class PlanetsExtraTestKit
{
    public const ulong DefaultWorldSeed = 0x51A7UL;

    public static string FormatPlanemo(PlanemoInstance item)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{item.Id}|{item.Seed}|{item.TypeId}|{item.RewardId}|{item.Anchor}|{item.GalaxyIndex}|{item.SystemIndex}|{item.SlotIndex}|{item.Name}|{item.Description}|{item.Biome}|{item.Rarity}|{item.Atmosphere}|{item.Hazards}|{item.HasResidualHeat}|{item.IsLandable}|{item.RadiusKm:R}|{item.SurfaceGravityG:R}|{item.SurfaceTemperatureKelvin:R}|{item.RadiationMillisievertsPerHour:R}|{item.GeothermalFluxWattsPerSquareMeter:R}|{item.Outcome}|{item.RewardKind}|{item.RewardText}|{item.RewardQuantity}|{item.RewardItemId}|{item.PositionAu.X:R},{item.PositionAu.Y:R},{item.PositionAu.Z:R}|{item.VelocityAuPerSecond.X:R},{item.VelocityAuPerSecond.Y:R},{item.VelocityAuPerSecond.Z:R}");
    }

    public static List<string> FormatPlanemos(IReadOnlyList<PlanemoInstance> items)
    {
        var result = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            result.Add(FormatPlanemo(items[i]));
        }

        return result;
    }

    public static string FormatStructure(StructureInstance item)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{item.Id}|{item.Seed}|{item.TypeId}|{item.Name}|{item.Description}|{item.Story}|{item.Kind}|{item.Condition}|{item.Hazards}|{item.LootKind}|{item.LootItemId}|{item.LootQuantity}|{item.LootText}|{item.ResearchValue}|{item.GalaxyIndex}|{item.SystemIndex}|{item.BodyIndex}|{item.Biome}|{item.SiteIndex}|{item.LatitudeDeg:R}|{item.LongitudeDeg:R}|{item.Direction.X:R},{item.Direction.Y:R},{item.Direction.Z:R}|{item.RadiusMeters:R}|{item.HeightMeters:R}|{item.Discovered}|{item.Looted}");
    }

    public static List<string> FormatStructures(IReadOnlyList<StructureInstance> items)
    {
        var result = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            result.Add(FormatStructure(items[i]));
        }

        return result;
    }

    public static string FormatSettlement(SettlementInstance item)
    {
        var lines = new List<string>(item.ReactionLines.Count);
        for (int i = 0; i < item.ReactionLines.Count; i++)
        {
            SettlementReactionLine line = item.ReactionLines[i];
            lines.Add($"{line.SpeakerRole}:{line.Tone}:{line.Text}");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{item.Id}|{item.Seed}|{item.TypeId}|{item.Name}|{item.Description}|{item.Kind}|{item.TechLevel}|{item.Culture}|{item.CultureName}|{item.Economy}|{item.Population}|{item.LanguageName}|{item.LanguageGreeting}|{item.LanguageGreetingTranslation}|{item.SocialNetworkName}|{item.SocialNetworkPurpose}|{item.ReactionKind}|{item.Disposition}|{item.ReputationDeltaHint}|{string.Join(";", lines)}|{item.GalaxyIndex}|{item.SystemIndex}|{item.BodyIndex}|{item.Biome}|{item.SiteIndex}|{item.IsRuin}|{item.IsOrbital}|{item.LatitudeDeg:R}|{item.LongitudeDeg:R}|{item.Direction.X:R},{item.Direction.Y:R},{item.Direction.Z:R}|{item.OrbitRadiusKm:R}|{item.Discovered}|{item.Visited}|{item.ReputationPermille}");
    }

    public static List<string> FormatSettlements(IReadOnlyList<SettlementInstance> items)
    {
        var result = new List<string>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            result.Add(FormatSettlement(items[i]));
        }

        return result;
    }

    public static PlanetsExtraConfig ForcedConfig(int maxPlanemoSlots = 3)
    {
        return new PlanetsExtraConfig
        {
            PlanemoOutskirtsChanceBasisPoints = 10000,
            PlanemoInterstellarChanceBasisPoints = 10000,
            MaxPlanemosOnOutskirts = Math.Min(2, maxPlanemoSlots),
            MaxPlanemosInterstellar = Math.Min(1, maxPlanemoSlots),
            MaxPlanemosTotalPerSystem = maxPlanemoSlots,
            StructureChanceBasisPoints = 10000,
            MaxStructuresPerBody = 4,
            SettlementChanceBasisPoints = 10000,
            MaxSettlementsPerBody = 2,
        };
    }
}