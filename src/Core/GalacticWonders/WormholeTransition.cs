using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Результат перелёта через червоточину.</summary>
/// <param name="EntryDistanceAu">Расстояние между устьями, AU.</param>
/// <param name="TravelSeconds">Длительность перелёта, игровые секунды.</param>
/// <param name="FuelCost">Расход топлива в условных единицах.</param>
/// <param name="HullDamage">Урон корпусу (у червоточины — 0).</param>
/// <param name="RequiresTool">Требуется ли специальный инструмент (для червоточины — нет).</param>
/// <param name="IsValid">Корректен ли переход.</param>
public sealed record WormholeTravel(
    double EntryDistanceAu,
    double TravelSeconds,
    double FuelCost,
    double HullDamage,
    bool RequiresTool,
    bool IsValid)
{
    /// <summary>Невалидный переход.</summary>
    public static WormholeTravel Invalid => new(0.0, 0.0, 0.0, 0.0, false, false);
}

/// <summary>Пара связанных устьев червоточины.</summary>
/// <param name="Entry">Входное устье.</param>
/// <param name="Exit">Выходное устье.</param>
public sealed record WormholePair(WonderInstance Entry, WonderInstance Exit)
{
    /// <summary>Создаёт детерминированную пару червоточин между двумя системами.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="entryGalaxy">Галактика входа.</param>
    /// <param name="entrySystem">Система входа.</param>
    /// <param name="exitGalaxy">Галактика выхода.</param>
    /// <param name="exitSystem">Система выхода.</param>
    public static WormholePair Create(
        ulong worldSeed,
        int entryGalaxy,
        int entrySystem,
        int exitGalaxy,
        int exitSystem)
    {
        ulong root = GalacticWonderSeeds.Root(worldSeed);
        ulong entryKey = GalacticWonderSeeds.PackSystem(entryGalaxy, entrySystem);
        ulong exitKey = GalacticWonderSeeds.PackSystem(exitGalaxy, exitSystem);
        ulong linkKey = GalacticWonderSeeds.For(root, GalacticWonderDomain.Wonder, entryKey ^ exitKey, GalacticWonderSeeds.PurposeWormholeLink, 0);
        ulong entryId = GalacticWonderSeeds.For(root, GalacticWonderDomain.Wonder, entryKey, GalacticWonderSeeds.PurposeWormholeLink, 1) | 1UL;
        ulong exitId = GalacticWonderSeeds.For(root, GalacticWonderDomain.Wonder, exitKey, GalacticWonderSeeds.PurposeWormholeLink, 2) | 1UL;
        if (entryId == exitId)
        {
            exitId ^= 0x9E3779B97F4A7C15UL;
            if (exitId == 0UL)
            {
                exitId = 1UL;
            }
        }

        WonderDefinition definition = WonderCatalog.Get(WonderCatalog.WormholeId);
        var entryRandom = new DeterministicRandom(GalacticWonderSeeds.For(
            root,
            GalacticWonderDomain.Wonder,
            entryKey,
            GalacticWonderSeeds.PurposeWonderInstanceSeed,
            0));
        var exitRandom = new DeterministicRandom(GalacticWonderSeeds.For(
            root,
            GalacticWonderDomain.Wonder,
            exitKey,
            GalacticWonderSeeds.PurposeWonderInstanceSeed,
            1));
        Vector3D entryPosition = WonderGeometry.PositionAtDistance(entryRandom, definition.MinDistanceAu, definition.MaxDistanceAu);
        Vector3D exitPosition = WonderGeometry.PositionAtDistance(exitRandom, definition.MinDistanceAu, definition.MaxDistanceAu);
        double entryRadius = WonderGeometry.Lerp(definition.RadiusMinAu, definition.RadiusMaxAu, entryRandom.NextDouble());
        double exitRadius = WonderGeometry.Lerp(definition.RadiusMinAu, definition.RadiusMaxAu, exitRandom.NextDouble());
        double entryRotation = entryRandom.NextDouble(0.5, 12.0);
        double exitRotation = exitRandom.NextDouble(0.5, 12.0);

        return new WormholePair(
            new WonderInstance
            {
                Id = entryId,
                Seed = linkKey,
                DefinitionId = definition.Id,
                GalaxyIndex = entryGalaxy,
                SystemIndex = entrySystem,
                LocalPositionAu = entryPosition,
                VisualRadiusAu = entryRadius,
                RotationPeriodSeconds = entryRotation,
                LinkedWonderId = exitId,
                Tint = WonderGeometry.Tint(new WonderColor(120, 210, 255), linkKey),
            },
            new WonderInstance
            {
                Id = exitId,
                Seed = GalacticWonderSeeds.Mix(linkKey ^ 0xA5A5A5A5A5A5A5A5UL),
                DefinitionId = definition.Id,
                GalaxyIndex = exitGalaxy,
                SystemIndex = exitSystem,
                LocalPositionAu = exitPosition,
                VisualRadiusAu = exitRadius,
                RotationPeriodSeconds = exitRotation,
                LinkedWonderId = entryId,
                Tint = WonderGeometry.Tint(new WonderColor(190, 140, 255), linkKey ^ 0x5A5A5A5A5A5A5A5AUL),
            });
    }
}

/// <summary>Правила перелёта через червоточину между двумя устьями.</summary>
public static class WormholeTransition
{
    /// <summary>Базовая длительность перелёта, игровые секунды.</summary>
    public const double BaseTravelSeconds = 45.0;

    /// <summary>Максимальная длительность перелёта, игровые секунды.</summary>
    public const double MaxTravelSeconds = 900.0;

    /// <summary>Базовый расход топлива за перелёт.</summary>
    public const double BaseFuelCost = 0.5;

    /// <summary>Проверяет, связаны ли два устья в корректную пару.</summary>
    /// <param name="entry">Входное устье.</param>
    /// <param name="exit">Выходное устье.</param>
    /// <exception cref="ArgumentNullException">Если одно из устьев равно <see langword="null"/>.</exception>
    public static bool IsLinkedPair(WonderInstance entry, WonderInstance exit)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(exit);
        return entry.Id != exit.Id
            && entry.Kind == WonderKind.Wormhole
            && exit.Kind == WonderKind.Wormhole
            && entry.LinkedWonderId == exit.Id
            && exit.LinkedWonderId == entry.Id;
    }

    /// <summary>Строит план перелёта; урон корпусу всегда 0, инструмент не требуется.</summary>
    /// <param name="entry">Входное устье.</param>
    /// <param name="exit">Выходное устье.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <exception cref="ArgumentNullException">Если одно из устьев равно <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public static WormholeTravel Between(WonderInstance entry, WonderInstance exit, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(exit);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        if (!IsLinkedPair(entry, exit))
        {
            return WormholeTravel.Invalid;
        }

        double distance = (entry.PositionAt(timeSeconds) - exit.PositionAt(timeSeconds)).Length;
        double travel = Math.Clamp(BaseTravelSeconds + (distance * 0.5), BaseTravelSeconds, MaxTravelSeconds);
        double fuel = Math.Round(BaseFuelCost + (distance * 0.002), 4, MidpointRounding.AwayFromZero);
        return new WormholeTravel(distance, travel, fuel, 0.0, false, true);
    }
}