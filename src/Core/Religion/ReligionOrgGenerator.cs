using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Religion;

/// <summary>Запрос на процедурную генерацию религиозной организации.</summary>
public sealed class ReligionOrgGenerationRequest
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Религия, к которой относится организация.</summary>
    public ReligionDef Religion { get; init; } = new();

    /// <summary>Сид города или станции.</summary>
    public ulong CitySeed { get; init; }

    /// <summary>Сид организации; 0 — производный от города и религии.</summary>
    public ulong OrgSeed { get; init; }

    /// <summary>Фракция; <see langword="null"/> — фракция религии.</summary>
    public FactionId? Faction { get; init; }

    /// <summary>Желаемый вид организации; <see langword="null"/> — процедурный выбор.</summary>
    public ReligionOrganizationKind? Kind { get; init; }
}

/// <summary>
/// Детерминированный генератор религиозных организаций по <c>(worldSeed, religion, citySeed)</c>.
/// </summary>
/// <remarks>
/// Организация полностью воспроизводится по запросу: вид, имя, духовенство, экономика, политика,
/// святость, коррупция, отношение к расам и стартовый скандал. Системные часы, глобальный ГПСЧ
/// и строковые хеши платформы не используются.
/// </remarks>
public static class ReligionOrgGenerator
{
    private static readonly string[] ScandalTitles =
    {
        "Растрата десятины",
        "Тайная ересь жреца",
        "Пьяный епископ в доке",
        "Продажа реликвий",
        "Поддельная икона",
        "Сокрытие неучтённого груза",
    };

    private static readonly string[] ScandalTexts =
    {
        "Казна храма не сошлась с книгой десятин.",
        "В келье нашли тетрадь с переписанным догматом.",
        "Служитель читал проповедь на грузовой палубе не по уставу.",
        "Реликвия всплыла на рынке с чужой печатью.",
        "Икона оказалась копией, а деньги ушли в тень.",
        "Часть пожертвований ушла на закрытый рейс.",
    };

    /// <summary>Генерирует религиозную организацию.</summary>
    /// <param name="request">Запрос генерации.</param>
    /// <returns>Новая нормализованная организация.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> или <see cref="ReligionOrgGenerationRequest.Religion"/> равны <see langword="null"/>.</exception>
    public static ReligionOrg Generate(ReligionOrgGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Religion);
        ReligionDef religion = request.Religion;
        ulong root = ReligionSeeds.Root(request.WorldSeed, ReligionSeeds.ContentVersion);
        ulong seed = request.OrgSeed == 0UL
            ? NonZero(ReligionSeeds.Mix(request.CitySeed ^ religion.Id ^ 0x0A6UL))
            : request.OrgSeed;
        FactionId faction = request.Faction ?? religion.Faction;
        ReligionArchetypeDefinition archetype = ReligionCatalog.GetArchetype(religion.Archetype);

        ReligionOrganizationKind kind = request.Kind ?? PickKind(root, seed, religion, archetype);
        ReligionOrganizationKindDefinition kindDefinition = ReligionCatalog.GetOrganizationKind(kind);

        int followers = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.OrgEconomy, seed, (long)kind, 0),
            kindDefinition.MinFollowers,
            kindDefinition.MaxFollowers + 1);
        int totalClergy = Math.Clamp(
            (followers / 45) + ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.ClergyPick, seed, 0L, 0),
                1,
                6),
            1,
            4000);
        int influenceBase = Math.Clamp(
            250 + kindDefinition.InfluenceBias + (religion.Missionary / 5)
                + ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgPolitics, seed, 0L, 0), 0, 200),
            0,
            1000);
        int tithePermille = Math.Clamp(religion.TithePermille + kindDefinition.TitheBonusPermille, 0, 300);
        int lands = kind == ReligionOrganizationKind.Monastery
            ? ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgEconomy, seed, 0L, 3), 1, 60)
            : ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgEconomy, seed, 0L, 3), 0, 16);
        int donations = ReligionOrgRules.MonthlyDonations(followers, tithePermille)
            + ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgEconomy, seed, 0L, 4), 0, 120);
        int tradeIncome = (lands * 120) + (followers * 3 / 4)
            + ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgEconomy, seed, 0L, 5), 0, 200);
        int upkeep = (totalClergy * 35) + (followers / 10);
        int treasury = (donations * ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.OrgEconomy, seed, 0L, 6),
            1,
            7))
            + ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgEconomy, seed, 0L, 7), 0, 500);

        int purity = Math.Clamp(religion.Purity, 0, 1000);
        int corruption = Math.Clamp(
            ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.Sanctity, seed, 0L, 0), 0, 250)
                + ((1000 - purity) / 5),
            0,
            1000);
        int baseSanctity = Math.Clamp(
            500 + (purity / 4) + (kindDefinition.InfluenceBias / 2)
                - ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.Sanctity, seed, 0L, 1), 0, 200),
            0,
            1000);
        int sanctity = ReligionOrgRules.SanctityAfter(baseSanctity, corruption, 0);

        var organization = new ReligionOrg
        {
            OrgId = NonZero(ReligionSeeds.For(root, ReligionSeedPurpose.OrgId, seed, 0L, 0)),
            Seed = seed,
            ReligionId = religion.Id,
            ReligionName = religion.Name,
            Kind = kind,
            Name = ReligionNameGenerator.GenerateOrganizationName(root, seed, religion, kind),
            CitySeed = request.CitySeed,
            Faction = faction,
            Followers = followers,
            Novices = ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.ClergyPick, seed, 0L, 1),
                0,
                (totalClergy / 3) + 2),
            Clergy = ReligionOrgRules.DistributeClergy(totalClergy, influenceBase),
            Economy = new ReligionEconomy
            {
                TithePermille = tithePermille,
                TreasuryCredits = treasury,
                DonationsPerMonth = donations,
                LandHoldings = lands,
                TradeIncome = tradeIncome,
                Upkeep = upkeep,
            },
            Politics = new ReligionPolitics
            {
                Influence = Math.Clamp(influenceBase + (ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.OrgPolitics, seed, 0L, 1),
                    -60,
                    61)), 0, 1000),
                FactionAlignment = faction == religion.Faction
                    ? ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgPolitics, seed, 0L, 2), 300, 900)
                    : ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.OrgPolitics, seed, 0L, 2), -200, 401),
                CityInfluence = Math.Clamp((influenceBase * 3 / 4) + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.OrgPolitics, seed, 0L, 3),
                    -100,
                    151), 0, 1000),
                IsEstablished = influenceBase >= 450 && faction == religion.Faction,
            },
            Sanctity = sanctity,
            Corruption = corruption,
            MissionaryActivity = Math.Clamp(
                religion.Missionary + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.OrgPolitics, seed, 0L, 4),
                    -100,
                    151),
                0,
                1000),
            IsOpen = kind != ReligionOrganizationKind.Sect || ReligionSeeds.Permille(
                ReligionSeeds.For(root, ReligionSeedPurpose.OrgKindPick, seed, 0L, 5)) < 300,
            AttitudeToPlayer = Math.Clamp(
                100 - (purity / 5) + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.RaceAttitude, seed, 0L, 0),
                    -100,
                    101),
                -1000,
                1000),
        };
        organization.RaceViews = BuildRaceViews(root, seed, religion);

        int scandalRoll = ReligionSeeds.Permille(ReligionSeeds.For(root, ReligionSeedPurpose.ScandalPick, seed, 0L, 0));
        int scandalThreshold = kind is ReligionOrganizationKind.Sect or ReligionOrganizationKind.Cathedral ? 350 : 220;
        if (scandalRoll < scandalThreshold)
        {
            int severity = Math.Clamp(
                150 + ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.ScandalPick, seed, 0L, 1), 0, 500)
                    - (purity / 4),
                0,
                1000);
            bool coveredUp = religion.Purity >= 500 && ReligionSeeds.Permille(
                ReligionSeeds.For(root, ReligionSeedPurpose.ScandalPick, seed, 0L, 2)) < 450;
            int textIndex = ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.ScandalPick, seed, 0L, 3),
                0,
                ScandalTitles.Length);
            organization.AddScandal(new ReligionScandal
            {
                Id = "scandal-0",
                Title = ScandalTitles[textIndex],
                Text = ScandalTexts[textIndex],
                Day = ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.ScandalPick, seed, 0L, 4), 0, 360),
                Severity = severity,
                CoveredUp = coveredUp,
            });
        }

        organization.WantedPolicy = ReligionOrgRules.WantedPolicyFor(religion, organization.Sanctity);
        organization.Normalize();
        return organization;
    }

    /// <summary>Детерминированно выбирает вид организации из предпочтений религии.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид организации.</param>
    /// <param name="religion">Религия.</param>
    /// <param name="archetype">Определение архетипа.</param>
    public static ReligionOrganizationKind PickKind(
        ulong root,
        ulong seed,
        ReligionDef religion,
        ReligionArchetypeDefinition archetype)
    {
        ArgumentNullException.ThrowIfNull(religion);
        ArgumentNullException.ThrowIfNull(archetype);
        IReadOnlyList<ReligionOrganizationKind> pool =
            religion.PreferredOrganizations is { Count: > 0 } && religion.PreferredOrganizations.Count > 0
                ? religion.PreferredOrganizations
                : archetype.OrganizationKinds;
        int index = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.OrgKindPick, seed, 0L, 0),
            0,
            pool.Count);
        ReligionOrganizationKind picked = pool[index];
        return Enum.IsDefined(picked) ? picked : ReligionOrganizationKind.Shrine;
    }

    private static List<RaceFaithView> BuildRaceViews(ulong root, ulong seed, ReligionDef religion)
    {
        var views = new List<RaceFaithView>(4);
        var used = new HashSet<int>();
        for (int i = 0; i < 4; i++)
        {
            int raceIndex = i == 0
                ? religion.RaceIndex
                : (religion.RaceIndex + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.RaceAttitude, seed, i, 0),
                    1,
                    12)) % 97;
            int guard = 0;
            while (!used.Add(raceIndex) && guard < 97)
            {
                raceIndex = (raceIndex + 1) % 97;
                guard++;
            }

            int attitude = i == 0
                ? Math.Clamp(
                    420 + ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.RaceAttitude, seed, i, 1), -150, 300)
                        - (religion.Purity / 5),
                    -1000,
                    1000)
                : Math.Clamp(
                    ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.RaceAttitude, seed, i, 1), -300, 301)
                        - (religion.Purity / 8),
                    -1000,
                    1000);
            views.Add(new RaceFaithView
            {
                RaceIndex = raceIndex,
                RaceName = raceIndex == religion.RaceIndex
                    ? religion.RaceName
                    : string.Create(CultureInfo.InvariantCulture, $"раса #{raceIndex}"),
                Attitude = attitude,
                Note = attitude >= 200
                    ? "приняты общиной"
                    : attitude <= -200
                        ? "недоверие и закрытые двери"
                        : "нейтральное соседство",
            });
        }

        return views;
    }

    private static ulong NonZero(ulong value) => value == 0UL ? 1UL : value;
}
