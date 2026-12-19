using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Population;

namespace DarkSpace.Tests.Unit;

internal static class PopulationTestKit
{
    public const ulong DefaultWorld = 0x51A7UL;

    public static PopulationSiteRequest Station(
        ulong worldSeed = DefaultWorld,
        string siteId = "station:test",
        PopulationStationType stationType = PopulationStationType.TradeHub,
        FactionId faction = FactionId.FreeTradersGuild,
        PlanetType biome = PlanetType.Rocky,
        PopulationAtmosphere atmosphere = PopulationAtmosphere.Breathable,
        int cultureId = 1,
        int religionId = 1,
        int wealth = 75,
        int trade = 75,
        int migration = 60,
        int techLevel = 8,
        bool isClosed = false,
        ulong siteSeed = 0UL,
        int residentMultiplier = PopulationDensity.LegacyMultiplier)
    {
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteSeed = siteSeed,
            SiteId = siteId,
            SiteName = "Тестовая станция",
            SiteKind = PopulationSiteKind.Station,
            StationType = stationType,
            FactionId = faction,
            CultureId = cultureId,
            ReligionId = religionId,
            TechLevel = techLevel,
            Biome = biome,
            Atmosphere = atmosphere,
            Wealth = wealth,
            Trade = trade,
            Migration = migration,
            IsClosed = isClosed,
            ResidentMultiplier = residentMultiplier,
        };
    }

    public static PopulationSiteRequest City(
        ulong worldSeed = DefaultWorld,
        string siteId = "city:test",
        PlanetType biome = PlanetType.Rocky,
        PopulationAtmosphere atmosphere = PopulationAtmosphere.Breathable,
        int wealth = 90,
        int trade = 80,
        int migration = 70,
        int techLevel = 9,
        int residentMultiplier = PopulationDensity.LegacyMultiplier)
    {
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteId = siteId,
            SiteName = "Тестовый город",
            SiteKind = PopulationSiteKind.City,
            StationType = PopulationStationType.None,
            FactionId = FactionId.EmpireOfDawn,
            CultureId = 3,
            ReligionId = 1,
            TechLevel = techLevel,
            Biome = biome,
            Atmosphere = atmosphere,
            Wealth = wealth,
            Trade = trade,
            Migration = migration,
            ResidentMultiplier = residentMultiplier,
        };
    }

    public static PopulationSiteRequest Settlement(
        ulong worldSeed = DefaultWorld,
        string siteId = "settlement:test",
        bool isClosed = true,
        int residentMultiplier = PopulationDensity.LegacyMultiplier)
    {
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteId = siteId,
            SiteName = "Тестовое поселение",
            SiteKind = PopulationSiteKind.Settlement,
            FactionId = FactionId.GreatArchitectCult,
            CultureId = 4,
            ReligionId = 1,
            TechLevel = 2,
            Biome = PlanetType.Desert,
            Atmosphere = PopulationAtmosphere.Thin,
            Wealth = 10,
            Trade = 10,
            Migration = 5,
            IsClosed = isClosed,
            ResidentMultiplier = residentMultiplier,
        };
    }

    public static PopulationSiteRequest Capital(
        ulong worldSeed = DefaultWorld,
        string siteId = "capital:test",
        FactionId faction = FactionId.EmpireOfDawn,
        int residentMultiplier = PopulationDensity.LegacyMultiplier)
    {
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteId = siteId,
            SiteName = "Столица",
            SiteKind = PopulationSiteKind.Capital,
            FactionId = faction,
            CultureId = 3,
            ReligionId = 1,
            TechLevel = 9,
            Biome = PlanetType.Rocky,
            Atmosphere = PopulationAtmosphere.Breathable,
            Wealth = 85,
            Trade = 80,
            Migration = 70,
            ResidentMultiplier = residentMultiplier,
        };
    }

    public static PopulationSiteRequest Outpost(
        ulong worldSeed = DefaultWorld,
        string siteId = "outpost:test",
        FactionId faction = FactionId.RustRaiders,
        int residentMultiplier = PopulationDensity.LegacyMultiplier)
    {
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteId = siteId,
            SiteName = "Аванпост",
            SiteKind = PopulationSiteKind.Outpost,
            StationType = PopulationStationType.Frontier,
            FactionId = faction,
            CultureId = 0,
            ReligionId = 0,
            TechLevel = 4,
            Biome = PlanetType.Ice,
            Atmosphere = PopulationAtmosphere.Thin,
            Wealth = 30,
            Trade = 35,
            Migration = 20,
            ResidentMultiplier = residentMultiplier,
        };
    }

    public static PopulationSiteRequest Caravan(
        ulong worldSeed = DefaultWorld,
        string siteId = "caravan:test",
        int residentMultiplier = PopulationDensity.LegacyMultiplier)
    {
        return new PopulationSiteRequest
        {
            WorldSeed = worldSeed,
            SiteId = siteId,
            SiteName = "Караван",
            SiteKind = PopulationSiteKind.Caravan,
            FactionId = FactionId.FreeTradersGuild,
            CultureId = 2,
            ReligionId = 0,
            TechLevel = 5,
            Biome = PlanetType.Desert,
            Atmosphere = PopulationAtmosphere.Breathable,
            Wealth = 55,
            Trade = 80,
            Migration = 60,
            ResidentMultiplier = residentMultiplier,
        };
    }

    public static string PlanFingerprint(PopulationPlan plan)
    {
        var builder = new StringBuilder();
        builder.Append(plan.Seed).Append('|').Append(plan.SiteKey).Append('|').Append(plan.SizeClass).Append('|')
            .Append(plan.SlotCount).Append('|').Append(plan.FloorCount).Append('|');
        foreach (PopulationRaceShare race in plan.Races)
        {
            builder.Append(race.Archetype).Append(':').Append(race.RaceName).Append(':').Append(race.SharePermille)
                .Append(':').Append(race.Presence).Append(':').Append(race.LanguageSeed).Append(';');
        }

        builder.Append('|');
        foreach (PopulationDistrict district in plan.Districts)
        {
            builder.Append(district.Key).Append(':').Append(district.Kind).Append(':').Append(district.SharePermille)
                .Append(':').Append(district.SlotStart).Append(':').Append(district.SlotCount).Append(':').Append(district.Floor).Append(';');
        }

        builder.Append('|');
        foreach (PopulationEnclave enclave in plan.Enclaves)
        {
            builder.Append(enclave.Key).Append(':').Append(enclave.Kind).Append(':').Append(enclave.Race).Append(':').Append(enclave.DistrictId).Append(';');
        }

        builder.Append('|');
        foreach (PopulationVisitorGroup group in plan.VisitorGroups)
        {
            builder.Append(group.Presence).Append(':').Append(group.Race).Append(':').Append(group.Count).Append(';');
        }

        builder.Append('|');
        foreach (PopulationTension tension in plan.Tensions)
        {
            builder.Append(tension.Topic).Append(':').Append(tension.Text).Append(':').Append(tension.Severity).Append(';');
        }

        return builder.ToString();
    }

    public static string MemberFingerprint(NpcPopulationMember member)
    {
        return string.Join(
            "|",
            member.MemberId.ToString(CultureInfo.InvariantCulture),
            member.Slot.ToString(CultureInfo.InvariantCulture),
            member.Name,
            member.NativeName,
            member.Callsign,
            member.RaceArchetype.ToString(),
            member.RoleTitle,
            member.DistrictId.ToString(CultureInfo.InvariantCulture),
            member.Appearance.SkinRgb.ToString(CultureInfo.InvariantCulture),
            member.Appearance.OutfitRgb.ToString(CultureInfo.InvariantCulture),
            member.Voice.TtsSeed.ToString(CultureInfo.InvariantCulture),
            member.Voice.PitchHz.ToString("F3", CultureInfo.InvariantCulture),
            member.MarkovCorpusKey.ToString(CultureInfo.InvariantCulture),
            member.PlayerStanding.ToString(CultureInfo.InvariantCulture),
            member.Greeting,
            string.Join(";", member.Lines));
    }

    public static string FrameFingerprint(PopulationFrame frame)
    {
        var builder = new StringBuilder();
        builder.Append(frame.Active.Count).Append('/').Append(frame.Visible.Count).Append('/').Append(frame.Background.Count)
            .Append('/').Append(frame.CulledSlots).Append('|');
        AppendPlaced(builder, frame.Active);
        AppendPlaced(builder, frame.Visible);
        AppendPlaced(builder, frame.Background);
        return builder.ToString();
    }

    private static void AppendPlaced(StringBuilder builder, IReadOnlyList<PopulationPlacedMember> members)
    {
        foreach (PopulationPlacedMember placed in members)
        {
            builder.Append(placed.Slot).Append(':').Append(placed.Lod).Append(':').Append(placed.X.ToString("F2", CultureInfo.InvariantCulture))
                .Append(':').Append(placed.Y.ToString("F2", CultureInfo.InvariantCulture)).Append(':').Append(placed.Z.ToString("F2", CultureInfo.InvariantCulture))
                .Append(':').Append(placed.Member.MemberId).Append(':').Append(placed.AnchorKey).Append(';');
        }
    }

    public static string RequireRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    public static string StripComments(string source)
    {
        var builder = new StringBuilder(source.Length);
        string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (string line in lines)
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            int comment = line.IndexOf("//", StringComparison.Ordinal);
            if (comment >= 0)
            {
                builder.Append(line, 0, comment);
            }
            else
            {
                builder.Append(line);
            }

            builder.Append('\n');
        }

        return builder.ToString();
    }

    public static string[] BannedStereotypeFragments { get; } =
    {
        "ненавист",
        "неполноцен",
        "низш",
        "генетическ",
        "раса хуже",
        "хуже расы",
        "ленив",
        "глуп",
        "животн",
        "уничтож",
        "сверхчеловек",
    };
}
