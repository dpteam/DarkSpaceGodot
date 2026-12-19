using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Population;

/// <summary>
/// Детерминированный генератор участников населения по <c>(plan, slot)</c> без хранения всех NPC.
/// </summary>
/// <remarks>
/// Один и тот же слот плана всегда даёт идентичного участника: расу, квартал, роль, внешность,
/// имя, язык/голос, расписание, отношение и реплики. Генератор не использует системные часы,
/// <see cref="System.Random"/>, <see cref="Guid"/> или строковые хеши платформы.
/// </remarks>
public static class PopulationMemberGenerator
{
    private const int MaxSlot = PopulationSlotLimits.MaxSlot;
    private const int NotableInterval = 13;
    private const int NotableOffset = 7;
    private const int RareInterval = 29;
    private const int RareOffset = 11;

    /// <summary>Сколько особых ролей максимум на место (плотность не должна плодить послов).</summary>
    private const int MaxNotableSlots = 12;

    /// <summary>Сколько редких визитёров максимум на место.</summary>
    private const int MaxRareSlots = 6;

    private static readonly PopulationOutfitKind[] FallbackOutfits =
    {
        PopulationOutfitKind.UtilitySuit,
        PopulationOutfitKind.WorkVest,
        PopulationOutfitKind.Cloak,
    };

    /// <summary>Генерирует участника населения для слота плана.</summary>
    /// <param name="plan">Демографический план места.</param>
    /// <param name="slot">Номер слота (клампится в 0…SlotCount−1).</param>
    /// <returns>Новый участник с полным набором данных.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static NpcPopulationMember Generate(PopulationPlan plan, int slot)
    {
        ArgumentNullException.ThrowIfNull(plan);
        int safeSlot = Math.Clamp(slot, 0, Math.Min(MaxSlot, Math.Max(0, plan.SlotCount - 1)));
        ulong root = plan.RootSeed;
        ulong baseSeed = PopulationSeeds.NonZero(PopulationSeeds.For(
            root,
            PopulationSeedPurpose.MemberAppearance,
            plan.Seed,
            safeSlot,
            100));
        ulong memberId = PopulationSeeds.NonZero(SeedHelper.Combine(plan.Seed, "population-member", (ulong)(uint)safeSlot));
        PopulationDistrict district = ResolveDistrict(plan, safeSlot);
        PopulationRaceShare race = ResolveRace(plan, district, root, baseSeed, safeSlot);
        PopulationNotableKind notable = ResolveNotable(plan, safeSlot, root, baseSeed);
        NpcArchetype archetype = ResolveArchetype(plan, district, race, notable, root, baseSeed, safeSlot);
        PopulationRoleProfile role = PopulationCatalog.Role(archetype);
        SettlementKind settlement = MapSettlement(plan, district);

        NpcProfile profile = NpcProfileGenerator.Generate(new NpcGenerationRequest
        {
            WorldSeed = plan.Request.WorldSeed,
            Faction = plan.Request.FactionId,
            NpcSeed = memberId ^ (baseSeed & 0xFFFFUL),
            Archetype = archetype,
            Settlement = settlement,
            RaceIndex = race.RaceIndex,
            RaceName = race.RaceName,
        });

        string nativeName = PickPersonName(race, root, baseSeed, safeSlot);
        string displayName = race.Archetype is RaceArchetype.Human or RaceArchetype.Cyborg or RaceArchetype.Synthetic
            ? profile.Name
            : nativeName;
        string callsign = profile.Callsign;

        PopulationAppearance appearance = BuildAppearance(plan, district, race, role, archetype, notable, root, baseSeed, safeSlot);
        PopulationVoiceProfile voice = BuildVoice(plan, race, archetype, root, baseSeed, safeSlot);
        bool speaksCommon = ResolveSpeaksCommon(plan, race, archetype, root, baseSeed, safeSlot);
        bool translatorRequired = !speaksCommon && race.Archetype != RaceArchetype.Human;
        string grammarNote = BuildGrammarNote(plan, race, voice);

        int standing = ResolvePlayerStanding(plan, race, archetype, notable, profile, root, baseSeed, safeSlot);
        PopulationAttitude attitude = AttitudeFromScore(standing);
        IReadOnlyList<PopulationRaceOpinion> raceOpinions = BuildRaceOpinions(plan, race, profile, root, baseSeed, safeSlot);

        MarkovSpeakerContext speaker = new()
        {
            WorldSeed = plan.Request.WorldSeed,
            SpeakerSeed = profile.Seed,
            RaceIndex = race.RaceIndex,
            RaceName = race.RaceName,
            Faction = profile.Faction,
            CultureId = plan.Request.CultureId,
            ReligionId = plan.Request.ReligionId,
            Archetype = archetype,
            Traits = profile.Traits.Clone(),
            Mood = profile.Mood,
            MoodIntensity = profile.MoodIntensity,
            Settlement = settlement,
            LanguageId = race.LanguageId,
            LanguageTag = race.LanguageTag,
        };
        MarkovCorpusStyle markovStyle = speaker.Style;
        IReadOnlyList<MarkovThoughtKind> preferredThoughts = speaker.PreferredKinds();
        MarkovTone markovTone = speaker.ToneFor(preferredThoughts.Count > 0 ? preferredThoughts[0] : MarkovThoughtKind.Everyday, standing);
        ulong corpusKey = speaker.CorpusKey;

        PopulationShift shift = ResolveShift(plan, archetype, role, safeSlot);
        string workAnchor = AnchorKey(plan.SiteKey, district.Id, role.Anchor, safeSlot);
        PopulationDistrict homeDistrict = FindDistrict(plan, PopulationDistrictKind.Residential) ?? district;
        int homeIndex = district.Id * 97 + safeSlot + 3;
        string homeAnchor = AnchorKey(plan.SiteKey, homeDistrict.Id, PopulationAnchorKind.Quarters, homeIndex);
        int mealDistrictId = (FindDistrict(plan, PopulationDistrictKind.Market) ?? district).Id;
        string mealAnchor = AnchorKey(plan.SiteKey, mealDistrictId, PopulationAnchorKind.Counter, safeSlot + 17);
        IReadOnlyList<PopulationScheduleEntry> schedule = BuildSchedule(
            plan,
            district,
            homeDistrict,
            role,
            shift,
            workAnchor,
            homeAnchor,
            mealAnchor);

        string roleTitle = notable == PopulationNotableKind.None
            ? profile.Title
            : PopulationCatalog.NotableTitle(notable);
        string profession = notable == PopulationNotableKind.None
            ? role.Profession
            : PopulationCatalog.NotableTitle(notable);

        string greeting = PopulationCatalog.FormatGreeting(
            PopulationSeeds.Range(PopulationSeeds.For(root, PopulationSeedPurpose.MemberDialogue, baseSeed, safeSlot, 0), 0, 3),
            "пилот",
            plan.SiteName,
            district.Name);
        string farewell = BuildFarewell(archetype, race, plan.SiteName);
        IReadOnlyList<string> lines = BuildLines(profile, archetype, race, notable, root, baseSeed, safeSlot);
        IReadOnlyList<ConversationTopic> topics = BuildTopics(plan, district, archetype, notable, race);
        IReadOnlyList<string> rumors = BuildRumors(plan, district, archetype, root, baseSeed, safeSlot);
        IReadOnlyList<string> tradeGoods = BuildTradeGoods(plan, role, archetype, notable, root, baseSeed, safeSlot);
        IReadOnlyList<string> questHooks = BuildQuestHooks(role, archetype, notable, root, baseSeed, safeSlot);
        IReadOnlyList<PopulationServiceKind> services = BuildServices(role, archetype, notable);
        string serviceNote = BuildServiceNote(race, translatorRequired, archetype, notable);

        return new NpcPopulationMember(
            plan,
            safeSlot,
            memberId,
            baseSeed,
            profile,
            displayName,
            nativeName,
            callsign,
            district,
            race,
            roleTitle,
            profession,
            notable,
            appearance,
            voice,
            race.LanguageTag,
            race.LanguageName,
            race.LanguageSeed,
            race.LanguageId,
            speaksCommon,
            translatorRequired,
            voice.Pace,
            grammarNote,
            markovStyle,
            markovTone,
            corpusKey,
            preferredThoughts,
            attitude,
            standing,
            raceOpinions,
            shift,
            role.ShiftStartHour,
            role.ShiftEndHour,
            workAnchor,
            role.Anchor,
            homeAnchor,
            workAnchor,
            schedule,
            greeting,
            farewell,
            lines,
            topics,
            rumors,
            tradeGoods,
            questHooks,
            services,
            serviceNote);
    }

    /// <summary>Строит стабильный ключ якоря NPC внутри населённого места.</summary>
    /// <param name="siteKey">Ключ места.</param>
    /// <param name="districtId">Идентификатор квартала.</param>
    /// <param name="kind">Тип якоря.</param>
    /// <param name="index">Индекс якоря/слота.</param>
    public static string AnchorKey(string siteKey, int districtId, PopulationAnchorKind kind, int index)
    {
        string safeSite = string.IsNullOrWhiteSpace(siteKey) ? "site" : siteKey.Trim();
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{safeSite}:d{districtId}:{kind.ToString().ToLowerInvariant()}:{index}");
    }

    /// <summary>Переводит счёт отношения в ступень <see cref="PopulationAttitude"/>.</summary>
    /// <param name="score">Счёт −1000…+1000.</param>
    public static PopulationAttitude AttitudeFromScore(int score)
    {
        if (score >= 300)
        {
            return PopulationAttitude.Friendly;
        }

        if (score >= 120)
        {
            return PopulationAttitude.Warm;
        }

        if (score >= -100)
        {
            return PopulationAttitude.Neutral;
        }

        if (score >= -250)
        {
            return PopulationAttitude.Wary;
        }

        if (score >= -400)
        {
            return PopulationAttitude.Cold;
        }

        if (score >= -600)
        {
            return PopulationAttitude.Suspicious;
        }

        return PopulationAttitude.Hostile;
    }

    /// <summary>Возвращает квартал, которому принадлежит слот (по диапазону <see cref="PopulationDistrict.SlotStart"/>).</summary>
    /// <param name="plan">План места.</param>
    /// <param name="slot">Номер слота.</param>
    public static PopulationDistrict ResolveDistrict(PopulationPlan plan, int slot)
    {
        ArgumentNullException.ThrowIfNull(plan);
        int safeSlot = Math.Clamp(slot, 0, Math.Min(MaxSlot, Math.Max(0, plan.SlotCount - 1)));
        for (int i = 0; i < plan.Districts.Count; i++)
        {
            PopulationDistrict district = plan.Districts[i];
            if (safeSlot >= district.SlotStart && safeSlot < district.SlotStart + district.SlotCount)
            {
                return district;
            }
        }

        return plan.Districts[0];
    }

    private static PopulationRaceShare ResolveRace(
        PopulationPlan plan,
        PopulationDistrict district,
        ulong root,
        ulong seed,
        int slot)
    {
        int[] weights = RaceWeights(plan, district);
        ulong hash = PopulationSeeds.For(root, PopulationSeedPurpose.MemberRace, seed, slot, 0);
        int pick = PopulationRules.PickWeighted(weights, hash);
        return plan.Races[Math.Clamp(pick, 0, plan.Races.Count - 1)];
    }

    /// <summary>
    /// Веса рас для квартала: доля расы в месте, усиление доминирующей расы квартала и
    /// «квартала предпочтения» (те же правила, что при генерации участника).
    /// </summary>
    /// <param name="plan">План места.</param>
    /// <param name="district">Квартал.</param>
    public static int[] RaceWeights(PopulationPlan plan, PopulationDistrict district)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(district);
        var weights = new int[plan.Races.Count];
        for (int i = 0; i < plan.Races.Count; i++)
        {
            PopulationRaceShare race = plan.Races[i];
            int weight = Math.Max(1, race.SharePermille);
            if (race.Archetype == district.DominantRace)
            {
                weight *= 3;
            }

            if (race.PreferredDistrictId == district.Id)
            {
                weight += weight;
            }

            weights[i] = weight;
        }

        return weights;
    }

    private static PopulationNotableKind ResolveNotable(PopulationPlan plan, int slot, ulong root, ulong seed)
    {
        int notableInterval = Math.Max(NotableInterval, plan.ResidentCount / Math.Max(1, MaxNotableSlots));
        if (slot > 0 && slot % notableInterval == NotableOffset && plan.NotableKinds.Count > 0)
        {
            int index = PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.MemberNotable, seed, slot, 0),
                0,
                plan.NotableKinds.Count);
            return plan.NotableKinds[index];
        }

        bool hasRare = false;
        for (int i = 0; i < plan.VisitorGroups.Count; i++)
        {
            if (plan.VisitorGroups[i].Presence == PopulationPresence.Rare)
            {
                hasRare = true;
                break;
            }
        }

        int rareInterval = Math.Max(RareInterval, plan.ResidentCount / Math.Max(1, MaxRareSlots));
        if (hasRare && slot > 0 && slot % rareInterval == RareOffset)
        {
            return PopulationNotableKind.RareVisitor;
        }

        return PopulationNotableKind.None;
    }

    private static NpcArchetype ResolveArchetype(
        PopulationPlan plan,
        PopulationDistrict district,
        PopulationRaceShare race,
        PopulationNotableKind notable,
        ulong root,
        ulong seed,
        int slot)
    {
        if (notable != PopulationNotableKind.None)
        {
            switch (notable)
            {
                case PopulationNotableKind.Ambassador:
                    return race.Presence == PopulationPresence.Embassy ? NpcArchetype.Courier : NpcArchetype.Trader;
                case PopulationNotableKind.HighPriest:
                    return NpcArchetype.Priest;
                case PopulationNotableKind.RareVisitor:
                    return race.Archetype == RaceArchetype.EnergyBeing ? NpcArchetype.Pilgrim : NpcArchetype.Courier;
                case PopulationNotableKind.Smuggler:
                    return NpcArchetype.Smuggler;
                case PopulationNotableKind.Veteran:
                    return NpcArchetype.Mercenary;
                case PopulationNotableKind.Scholar:
                    return NpcArchetype.Scientist;
                case PopulationNotableKind.Performer:
                    return NpcArchetype.Barkeep;
            }
        }

        if (race.Presence == PopulationPresence.Hostile)
        {
            return (slot & 1) == 0 ? NpcArchetype.Smuggler : NpcArchetype.Pirate;
        }

        if (race.Presence == PopulationPresence.Pilgrim)
        {
            return (slot % 3) == 0 ? NpcArchetype.Priest : NpcArchetype.Pilgrim;
        }

        int[] weights = ArchetypeWeights(plan, district);
        int pick = PopulationRules.PickWeighted(
            weights,
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberArchetype, seed, slot, 0));
        return (NpcArchetype)Math.Clamp(pick, 0, weights.Length - 1);
    }

    /// <summary>
    /// Веса архетипов (ролей) для квартала — те же правила, что при генерации участника:
    /// тип места, квартал, фракция, специализация станции. Используются и LOD-агрегатами.
    /// </summary>
    /// <param name="plan">План места.</param>
    /// <param name="district">Квартал.</param>
    public static int[] ArchetypeWeights(PopulationPlan plan, PopulationDistrict district)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(district);
        return BuildArchetypeWeights(plan, district);
    }

    private static int[] BuildArchetypeWeights(PopulationPlan plan, PopulationDistrict district)
    {
        int[] weights = plan.SiteKind switch
        {
            PopulationSiteKind.Station => new[] { 95, 72, 25, 66, 12, 84, 56, 38, 10, 34, 36, 32, 42, 58 },
            PopulationSiteKind.City => new[] { 36, 102, 34, 76, 14, 56, 66, 52, 46, 40, 30, 24, 52, 62 },
            PopulationSiteKind.Capital => new[] { 50, 102, 40, 82, 8, 56, 72, 74, 30, 60, 32, 20, 56, 68 },
            PopulationSiteKind.Settlement => new[] { 30, 56, 56, 44, 10, 72, 26, 16, 122, 62, 20, 14, 50, 30 },
            PopulationSiteKind.Outpost => new[] { 78, 34, 20, 68, 20, 112, 26, 36, 42, 20, 52, 36, 34, 30 },
            _ => new[] { 46, 122, 52, 56, 15, 46, 16, 20, 26, 26, 62, 52, 34, 82 },
        };

        switch (district.Kind)
        {
            case PopulationDistrictKind.Temple:
                weights[(int)NpcArchetype.Priest] += 150;
                weights[(int)NpcArchetype.Pilgrim] += 80;
                weights[(int)NpcArchetype.Pirate] = 0;
                break;
            case PopulationDistrictKind.Market:
                weights[(int)NpcArchetype.Trader] += 80;
                weights[(int)NpcArchetype.Barkeep] += 30;
                weights[(int)NpcArchetype.Courier] += 20;
                break;
            case PopulationDistrictKind.Docking:
                weights[(int)NpcArchetype.Dockworker] += 100;
                weights[(int)NpcArchetype.Engineer] += 60;
                weights[(int)NpcArchetype.Courier] += 50;
                weights[(int)NpcArchetype.Guard] += 30;
                break;
            case PopulationDistrictKind.Industrial:
                weights[(int)NpcArchetype.Engineer] += 110;
                weights[(int)NpcArchetype.Dockworker] += 50;
                weights[(int)NpcArchetype.Scientist] += 20;
                break;
            case PopulationDistrictKind.Residential:
                weights[(int)NpcArchetype.Colonist] += 50;
                weights[(int)NpcArchetype.Medic] += 40;
                weights[(int)NpcArchetype.Barkeep] += 20;
                break;
            case PopulationDistrictKind.HarborQuarters:
                weights[(int)NpcArchetype.Trader] += 40;
                weights[(int)NpcArchetype.Colonist] += 40;
                weights[(int)NpcArchetype.Courier] += 30;
                weights[(int)NpcArchetype.Smuggler] += 20;
                break;
            case PopulationDistrictKind.TradeQuarter:
                weights[(int)NpcArchetype.Trader] += 100;
                weights[(int)NpcArchetype.Courier] += 40;
                weights[(int)NpcArchetype.Smuggler] += 20;
                break;
            case PopulationDistrictKind.Embassy:
                weights[(int)NpcArchetype.Courier] += 60;
                weights[(int)NpcArchetype.Guard] += 30;
                weights[(int)NpcArchetype.Trader] += 30;
                weights[(int)NpcArchetype.Scientist] += 20;
                break;
            case PopulationDistrictKind.Transit:
                weights[(int)NpcArchetype.Courier] += 50;
                weights[(int)NpcArchetype.Guard] += 40;
                weights[(int)NpcArchetype.Pilgrim] += 30;
                weights[(int)NpcArchetype.Smuggler] += 20;
                break;
        }

        switch (plan.FactionId)
        {
            case FactionId.EmpireOfDawn:
                weights[(int)NpcArchetype.Guard] += 40;
                weights[(int)NpcArchetype.Mercenary] += 25;
                weights[(int)NpcArchetype.Pirate] = Math.Max(0, weights[(int)NpcArchetype.Pirate] - 10);
                break;
            case FactionId.OrderOfKeepers:
                weights[(int)NpcArchetype.Scientist] += 25;
                weights[(int)NpcArchetype.Priest] += 15;
                break;
            case FactionId.VoidSyndicate:
                weights[(int)NpcArchetype.Smuggler] += 45;
                weights[(int)NpcArchetype.Trader] += 30;
                break;
            case FactionId.GreatArchitectCult:
                weights[(int)NpcArchetype.Priest] += 45;
                weights[(int)NpcArchetype.Pilgrim] += 45;
                break;
            case FactionId.FreeTradersGuild:
                weights[(int)NpcArchetype.Trader] += 40;
                weights[(int)NpcArchetype.Courier] += 25;
                break;
            case FactionId.RustRaiders:
                weights[(int)NpcArchetype.Pirate] += 45;
                weights[(int)NpcArchetype.Smuggler] += 35;
                weights[(int)NpcArchetype.Mercenary] += 25;
                break;
        }

        if (plan.Request.StationType == PopulationStationType.Military)
        {
            weights[(int)NpcArchetype.Guard] += 50;
            weights[(int)NpcArchetype.Mercenary] += 35;
        }
        else if (plan.Request.StationType == PopulationStationType.Research)
        {
            weights[(int)NpcArchetype.Scientist] += 60;
        }
        else if (plan.Request.StationType == PopulationStationType.Religious)
        {
            weights[(int)NpcArchetype.Priest] += 50;
            weights[(int)NpcArchetype.Pilgrim] += 50;
        }
        else if (plan.Request.StationType == PopulationStationType.Mining)
        {
            weights[(int)NpcArchetype.Dockworker] += 35;
            weights[(int)NpcArchetype.Engineer] += 35;
        }
        else if (plan.Request.StationType == PopulationStationType.Resort)
        {
            weights[(int)NpcArchetype.Barkeep] += 50;
            weights[(int)NpcArchetype.Trader] += 20;
        }
        else if (plan.Request.StationType == PopulationStationType.Industrial)
        {
            weights[(int)NpcArchetype.Engineer] += 40;
            weights[(int)NpcArchetype.Dockworker] += 25;
        }
        else if (plan.Request.StationType == PopulationStationType.TradeHub)
        {
            weights[(int)NpcArchetype.Trader] += 45;
            weights[(int)NpcArchetype.Courier] += 25;
        }

        return weights;
    }

    private static SettlementKind MapSettlement(PopulationPlan plan, PopulationDistrict district)
    {
        return plan.SiteKind switch
        {
            PopulationSiteKind.Station => SettlementKind.OrbitalStation,
            PopulationSiteKind.City => plan.SizeClass == PopulationSizeClass.Large ? SettlementKind.Megacity : SettlementKind.Town,
            PopulationSiteKind.Capital => SettlementKind.Megacity,
            PopulationSiteKind.Settlement => plan.Biome is PlanetType.Ice or PlanetType.Toxic or PlanetType.Radioactive or PlanetType.Volcanic
                ? SettlementKind.Dome
                : SettlementKind.Tribe,
            PopulationSiteKind.Outpost => plan.Biome == PlanetType.Ice ? SettlementKind.Dome : SettlementKind.AsteroidColony,
            _ => SettlementKind.Town,
        };
    }

    private static string PickPersonName(PopulationRaceShare race, ulong root, ulong seed, int slot)
    {
        if (race.PersonNames.Count == 0)
        {
            return "Безымянный";
        }

        int index = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberName, seed, slot, 0),
            0,
            race.PersonNames.Count);
        return race.PersonNames[index];
    }

    private static PopulationAppearance BuildAppearance(
        PopulationPlan plan,
        PopulationDistrict district,
        PopulationRaceShare race,
        PopulationRoleProfile role,
        NpcArchetype archetype,
        PopulationNotableKind notable,
        ulong root,
        ulong seed,
        int slot)
    {
        PopulationRaceProfile profile = PopulationCatalog.Race(race.Archetype);
        uint skin = PickColor(profile.SkinPalette, root, seed, slot, 1);
        uint eye = PickColor(profile.EyePalette, root, seed, slot, 2);
        uint outfit = PickColor(profile.OutfitPalette, root, seed, slot, 3);
        uint hair = PickColor(profile.SkinPalette, root, seed, slot, 4);
        uint accent = PickColor(profile.OutfitPalette, root, seed, slot, 5);
        int height = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 6),
            profile.MinHeightCm,
            profile.MaxHeightCm + 1);
        if (archetype is NpcArchetype.Guard or NpcArchetype.Mercenary)
        {
            height += 4;
        }
        else if (archetype == NpcArchetype.Courier)
        {
            height -= 2;
        }

        height = Math.Clamp(height, 135, 230);
        PopulationBodyBuild build = profile.Build;
        int buildRoll = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 7),
            0,
            10);
        if (race.Archetype == RaceArchetype.EnergyBeing)
        {
            build = PopulationBodyBuild.Floating;
        }
        else if (buildRoll == 0)
        {
            build = PopulationBodyBuild.Slender;
        }
        else if (buildRoll == 1)
        {
            build = PopulationBodyBuild.Broad;
        }

        int headShape = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 8),
            0,
            3);
        int eyes = ResolveEyes(race, root, seed, slot);
        PopulationSurfaceKind surface = profile.Surface;
        PopulationEarKind ears = profile.Ears;
        PopulationHeadOrnament ornament = profile.Ornament;
        if (notable is PopulationNotableKind.HighPriest or PopulationNotableKind.Ambassador)
        {
            ornament = PopulationHeadOrnament.Crown;
        }
        else if (race.Archetype is RaceArchetype.Human or RaceArchetype.Cyborg
            && PopulationSeeds.Permille(PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 9)) < 180)
        {
            ornament = PopulationHeadOrnament.Crown;
        }

        PopulationOutfitKind outfitKind = PickOutfit(role, notable, archetype, root, seed, slot);
        PopulationMaskKind mask = ResolveMask(plan, race, archetype, notable, root, seed, slot);
        var accessories = new List<string>(2);
        int firstAcc = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 10),
            0,
            PopulationCatalog.Accessories.Count);
        accessories.Add(PopulationCatalog.Accessories[firstAcc]);
        int secondAcc = (firstAcc + 1 + PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 11),
            0,
            PopulationCatalog.Accessories.Count - 1)) % PopulationCatalog.Accessories.Count;
        if (secondAcc != firstAcc)
        {
            accessories.Add(PopulationCatalog.Accessories[secondAcc]);
        }

        if (notable != PopulationNotableKind.None && accessories.Count < 3)
        {
            accessories.Add(PopulationCatalog.NotableTitle(notable) + " / опознавательный знак");
        }

        _ = district;
        return new PopulationAppearance(
            race.Archetype,
            build,
            height,
            headShape,
            eyes,
            skin,
            eye,
            hair,
            outfit,
            accent,
            surface,
            ears,
            ornament,
            mask,
            outfitKind,
            accessories.AsReadOnly());
    }

    private static int ResolveEyes(PopulationRaceShare race, ulong root, ulong seed, int slot)
    {
        int roll = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 12),
            0,
            4);
        return race.Archetype switch
        {
            RaceArchetype.Cyborg or RaceArchetype.Synthetic => roll == 0 ? 0 : 1,
            RaceArchetype.Insectoid => 2,
            RaceArchetype.Reptilian => roll < 2 ? 3 : 0,
            RaceArchetype.EnergyBeing => roll == 0 ? 1 : 0,
            _ => roll == 3 ? 3 : 0,
        };
    }

    private static PopulationOutfitKind PickOutfit(
        PopulationRoleProfile role,
        PopulationNotableKind notable,
        NpcArchetype archetype,
        ulong root,
        ulong seed,
        int slot)
    {
        if (notable == PopulationNotableKind.Ambassador)
        {
            return PopulationOutfitKind.DiplomaticDress;
        }

        if (notable == PopulationNotableKind.HighPriest)
        {
            return PopulationOutfitKind.Robe;
        }

        if (notable == PopulationNotableKind.Veteran)
        {
            return PopulationOutfitKind.Armor;
        }

        if (notable == PopulationNotableKind.Smuggler)
        {
            return PopulationOutfitKind.Cloak;
        }

        IReadOnlyList<PopulationOutfitKind> options = role.Outfits.Count > 0 ? role.Outfits : FallbackOutfits;
        int index = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 13),
            0,
            options.Count);
        PopulationOutfitKind result = options[index];
        if (archetype == NpcArchetype.Barkeep && (slot & 1) == 0)
        {
            result = PopulationOutfitKind.Apron;
        }

        return result;
    }

    private static PopulationMaskKind ResolveMask(
        PopulationPlan plan,
        PopulationRaceShare race,
        NpcArchetype archetype,
        PopulationNotableKind notable,
        ulong root,
        ulong seed,
        int slot)
    {
        if (race.Archetype is RaceArchetype.Synthetic or RaceArchetype.EnergyBeing)
        {
            return PopulationMaskKind.None;
        }

        int roll = PopulationSeeds.Permille(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 14));
        bool hostileAir = plan.Atmosphere is PopulationAtmosphere.Toxic or PopulationAtmosphere.Corrosive
            or PopulationAtmosphere.Vacuum or PopulationAtmosphere.Thin or PopulationAtmosphere.HighPressure;
        if (hostileAir)
        {
            return plan.Atmosphere == PopulationAtmosphere.Toxic ? PopulationMaskKind.Respirator
                : plan.Atmosphere == PopulationAtmosphere.Corrosive ? PopulationMaskKind.Rebreather
                : plan.Atmosphere == PopulationAtmosphere.Vacuum ? PopulationMaskKind.Rebreather
                : PopulationMaskKind.Visor;
        }

        if (plan.SiteKind == PopulationSiteKind.Station && roll < 160)
        {
            return PopulationMaskKind.Visor;
        }

        if (archetype is NpcArchetype.Engineer or NpcArchetype.Dockworker && roll < 180)
        {
            return PopulationMaskKind.WeldingMask;
        }

        if (notable == PopulationNotableKind.HighPriest && roll < 220)
        {
            return PopulationMaskKind.RitualMask;
        }

        if (notable == PopulationNotableKind.RareVisitor && roll < 200)
        {
            return PopulationMaskKind.Veil;
        }

        return PopulationMaskKind.None;
    }

    private static PopulationVoiceProfile BuildVoice(
        PopulationPlan plan,
        PopulationRaceShare race,
        NpcArchetype archetype,
        ulong root,
        ulong seed,
        int slot)
    {
        ulong ttsSeed = PopulationSeeds.NonZero(SeedHelper.Combine(seed, "population-tts", (ulong)(uint)slot));
        IReadOnlyList<PopulationVoiceCharacter> characters = PopulationCatalog.Race(race.Archetype).VoiceCharacters;
        PopulationVoiceCharacter character = characters[PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberVoice, seed, slot, 0),
            0,
            characters.Count)];
        float pitchMin = race.Archetype switch
        {
            RaceArchetype.Reptilian => 72f,
            RaceArchetype.Insectoid => 175f,
            RaceArchetype.EnergyBeing => 145f,
            RaceArchetype.Synthetic => 90f,
            RaceArchetype.Cyborg => 85f,
            RaceArchetype.Fungoid => 80f,
            RaceArchetype.Amphibious => 95f,
            _ => 100f,
        };
        float pitchMax = race.Archetype switch
        {
            RaceArchetype.Reptilian => 155f,
            RaceArchetype.Insectoid => 315f,
            RaceArchetype.EnergyBeing => 300f,
            RaceArchetype.Synthetic => 215f,
            RaceArchetype.Cyborg => 195f,
            RaceArchetype.Fungoid => 170f,
            RaceArchetype.Amphibious => 185f,
            _ => 225f,
        };
        float pitch = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberVoice, seed, slot, 1),
            pitchMin,
            pitchMax);
        float speed = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberVoice, seed, slot, 2),
            0.74f,
            1.36f);
        if (archetype == NpcArchetype.Courier)
        {
            speed += 0.08f;
        }
        else if (archetype == NpcArchetype.Priest)
        {
            speed -= 0.10f;
        }

        speed = Math.Clamp(speed, 0.72f, 1.4f);
        float growl = character == PopulationVoiceCharacter.Growl ? 0.65f : PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberVoice, seed, slot, 3),
            0f,
            0.25f);
        float whisper = character == PopulationVoiceCharacter.Whisper ? 0.75f : PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberVoice, seed, slot, 4),
            0f,
            0.18f);
        float breath = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberVoice, seed, slot, 5),
            0.05f,
            0.5f);
        if (character == PopulationVoiceCharacter.Whisper)
        {
            breath = MathF.Max(breath, 0.55f);
        }

        PopulationSpeechPace pace = speed < 0.9f ? PopulationSpeechPace.Slow
            : speed < 1.05f ? PopulationSpeechPace.Measured
            : speed < 1.18f ? PopulationSpeechPace.Normal
            : speed < 1.3f ? PopulationSpeechPace.Brisk
            : PopulationSpeechPace.Rapid;
        int pacePercent = (int)MathF.Round(speed * 100f, MidpointRounding.AwayFromZero);
        string description = $"{CharacterLabel(character)}, {PopulationCatalog.PaceLabel(pace)}; {CharacterTrait(character)}";
        _ = plan;
        return new PopulationVoiceProfile(
            ttsSeed,
            character,
            pitch,
            speed,
            growl,
            whisper,
            breath,
            pace,
            pacePercent,
            description);
    }

    private static string CharacterLabel(PopulationVoiceCharacter character) => character switch
    {
        PopulationVoiceCharacter.Growl => "рычащий голос",
        PopulationVoiceCharacter.Whisper => "шёпот",
        PopulationVoiceCharacter.Chant => "певучий голос",
        PopulationVoiceCharacter.Buzz => "жужжащий голос",
        PopulationVoiceCharacter.Warble => "вибрирующий голос",
        PopulationVoiceCharacter.Click => "щелкающий голос",
        PopulationVoiceCharacter.Resonant => "резонирующий голос",
        _ => "ровный голос",
    };

    private static string CharacterTrait(PopulationVoiceCharacter character) => character switch
    {
        PopulationVoiceCharacter.Buzz => "технический тембр",
        PopulationVoiceCharacter.Click => "короткие щелчки между словами",
        PopulationVoiceCharacter.Chant => "тянет гласные",
        PopulationVoiceCharacter.Growl => "низкий рокот",
        PopulationVoiceCharacter.Whisper => "говорит тихо",
        PopulationVoiceCharacter.Warble => "плавные переливы",
        PopulationVoiceCharacter.Resonant => "гулкий тембр",
        _ => "нейтральная интонация",
    };

    private static bool ResolveSpeaksCommon(
        PopulationPlan plan,
        PopulationRaceShare race,
        NpcArchetype archetype,
        ulong root,
        ulong seed,
        int slot)
    {
        if (race.Archetype is RaceArchetype.Human or RaceArchetype.Cyborg or RaceArchetype.Synthetic)
        {
            return true;
        }

        if (plan.Trade >= 55 || plan.Migration >= 50)
        {
            return true;
        }

        if (archetype is NpcArchetype.Trader or NpcArchetype.Courier or NpcArchetype.Medic
            or NpcArchetype.Priest or NpcArchetype.Pilgrim or NpcArchetype.Guard)
        {
            return true;
        }

        return PopulationSeeds.Permille(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberVoice, seed, slot, 20)) < 300;
    }

    private static string BuildGrammarNote(PopulationPlan plan, PopulationRaceShare race, PopulationVoiceProfile voice)
    {
        string articulationLabel = race.Archetype switch
        {
            RaceArchetype.Human => "человекоподобная артикуляция",
            RaceArchetype.Reptilian or RaceArchetype.Amphibious => "широкая артикуляция",
            RaceArchetype.Insectoid => "жвалы и щелчки",
            RaceArchetype.EnergyBeing => "мембранное звучание",
            RaceArchetype.Cyborg or RaceArchetype.Synthetic => "синтетический синтез",
            RaceArchetype.Fungoid => "двухканальный тембр",
            _ => "обычная артикуляция",
        };
        _ = plan;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{race.LanguageName}: {articulationLabel}; темп {PopulationCatalog.PaceLabel(voice.Pace)} ({voice.PacePercent}%).");
    }

    private static int ResolvePlayerStanding(
        PopulationPlan plan,
        PopulationRaceShare race,
        NpcArchetype archetype,
        PopulationNotableKind notable,
        NpcProfile profile,
        ulong root,
        ulong seed,
        int slot)
    {
        int standing = 0;
        standing += (profile.Traits.Get(NpcTrait.Humor) - 50) / 5;
        standing -= (profile.Traits.Get(NpcTrait.Xenophobia) - 50) / 4;
        standing += archetype switch
        {
            NpcArchetype.Trader => 35,
            NpcArchetype.Barkeep => 25,
            NpcArchetype.Courier => 20,
            NpcArchetype.Medic => 25,
            NpcArchetype.Priest => 20,
            NpcArchetype.Pilgrim => 20,
            NpcArchetype.Guard => -15,
            NpcArchetype.Mercenary => -20,
            NpcArchetype.Pirate => -80,
            NpcArchetype.Smuggler => -35,
            _ => 0,
        };
        standing += race.Presence switch
        {
            PopulationPresence.Trader => 45,
            PopulationPresence.Pilgrim => 35,
            PopulationPresence.Embassy => 30,
            PopulationPresence.Diaspora => 15,
            PopulationPresence.Rare => 10,
            PopulationPresence.Hostile => -220,
            _ => 0,
        };
        if (notable == PopulationNotableKind.Ambassador)
        {
            standing += 40;
        }
        else if (notable == PopulationNotableKind.RareVisitor)
        {
            standing += 10;
        }

        standing += PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberRelation, seed, slot, 0),
            -70,
            71);
        if (race.Presence == PopulationPresence.Hostile)
        {
            standing = Math.Min(standing, -420);
        }

        return Math.Clamp(standing, -600, 600);
    }

    private static IReadOnlyList<PopulationRaceOpinion> BuildRaceOpinions(
        PopulationPlan plan,
        PopulationRaceShare self,
        NpcProfile profile,
        ulong root,
        ulong seed,
        int slot)
    {
        var result = new List<PopulationRaceOpinion>(plan.Races.Count);
        for (int i = 0; i < plan.Races.Count; i++)
        {
            PopulationRaceShare other = plan.Races[i];
            int score = 80;
            if (other.Archetype == self.Archetype)
            {
                score += 260;
            }
            else if (other.IsDominant)
            {
                score += 50;
            }

            if (other.Presence is PopulationPresence.Trader or PopulationPresence.Pilgrim or PopulationPresence.Embassy)
            {
                score += 60;
            }

            score += (profile.Traits.Get(NpcTrait.Curiosity) - 50) / 2;
            score += PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.MemberRelation, seed, slot, 30 + i),
                -180,
                181);
            score = Math.Clamp(score, -350, 600);
            string reason = other.Archetype == self.Archetype
                ? "общая община и общие праздники"
                : ReasonForOpinion(plan, other, i);
            result.Add(new PopulationRaceOpinion(
                other.Archetype,
                other.RaceName,
                score,
                AttitudeFromScore(score),
                reason));
        }

        return result.AsReadOnly();
    }

    private static string ReasonForOpinion(PopulationPlan plan, PopulationRaceShare other, int index)
    {
        string[] reasons =
        {
            "общие торговые маршруты и честные весы",
            "разные календари, но общий рынок",
            "спор о пошлинах без личной неприязни",
            "общие ремёсла и цеха",
            "соседство храмов и тихие часы по расписанию",
            "нейтральные соседи и обмен новостями",
        };
        string selected = reasons[(index + plan.Request.CultureId) % reasons.Length];
        if (other.Presence == PopulationPresence.Diaspora)
        {
            selected = "квартал диаспоры и совместные праздники";
        }
        else if (other.Presence == PopulationPresence.Embassy)
        {
            selected = "посольство и переговоры о правилах";
        }
        else if (other.Presence == PopulationPresence.Pilgrim)
        {
            selected = "паломники и общий календарь обрядов";
        }

        return selected;
    }

    private static PopulationShift ResolveShift(PopulationPlan plan, NpcArchetype archetype, PopulationRoleProfile role, int slot)
    {
        _ = plan;
        if (slot % 11 == 9 && archetype is not (NpcArchetype.Guard or NpcArchetype.Mercenary or NpcArchetype.Priest))
        {
            return PopulationShift.Rest;
        }

        return ShiftForRole(role);
    }

    /// <summary>Смена по роли (без учёта отдыха): по часу начала смены профессии.</summary>
    /// <param name="role">Профиль роли.</param>
    public static PopulationShift ShiftForRole(PopulationRoleProfile role)
    {
        ArgumentNullException.ThrowIfNull(role);
        int start = role.ShiftStartHour;
        return start switch
        {
            < 7 => PopulationShift.Night,
            < 11 => PopulationShift.Dawn,
            < 17 => PopulationShift.Day,
            < 23 => PopulationShift.Evening,
            _ => PopulationShift.Night,
        };
    }

    /// <summary>
    /// Доля отдыхающих в квартале по правилу генератора: каждый 11-й слот с номером 9,
    /// кроме охраны, наёмников и жрецов.
    /// </summary>
    /// <param name="archetype">Архетип NPC.</param>
    /// <param name="count">Число жителей этого архетипа.</param>
    public static int RestShare(NpcArchetype archetype, int count)
    {
        if (count <= 0 || archetype is NpcArchetype.Guard or NpcArchetype.Mercenary or NpcArchetype.Priest)
        {
            return 0;
        }

        return count / 11;
    }

    private static IReadOnlyList<PopulationScheduleEntry> BuildSchedule(
        PopulationPlan plan,
        PopulationDistrict district,
        PopulationDistrict homeDistrict,
        PopulationRoleProfile role,
        PopulationShift shift,
        string workAnchor,
        string homeAnchor,
        string mealAnchor)
    {
        var result = new List<PopulationScheduleEntry>(3);
        int start = role.ShiftStartHour;
        int end = role.ShiftEndHour;
        if (shift == PopulationShift.Rest)
        {
            result.Add(new PopulationScheduleEntry(
                (start + 4) % 24,
                (start + 7) % 24,
                "прогулка по рынку",
                homeDistrict.Id,
                homeDistrict.Key,
                homeAnchor,
                PopulationAnchorKind.Bench,
                homeDistrict.Name));
        }
        else
        {
            result.Add(new PopulationScheduleEntry(
                start,
                end,
                role.Profession,
                district.Id,
                district.Key,
                workAnchor,
                role.Anchor,
                district.Name));
        }

        int mealStart = shift == PopulationShift.Rest ? 12 : (end % 24);
        int mealEnd = (mealStart + 2) % 24;
        result.Add(new PopulationScheduleEntry(
            mealStart,
            mealEnd,
            "обед и чай",
            district.Id,
            district.Key,
            mealAnchor,
            PopulationAnchorKind.Counter,
            "буфет/рынок"));
        result.Add(new PopulationScheduleEntry(
            21,
            7,
            "сон и отдых",
            homeDistrict.Id,
            homeDistrict.Key,
            homeAnchor,
            PopulationAnchorKind.Quarters,
            homeDistrict.Name));
        _ = plan;
        return result.AsReadOnly();
    }

    private static string BuildFarewell(NpcArchetype archetype, PopulationRaceShare race, string siteName)
    {
        _ = race;
        _ = siteName;
        return archetype switch
        {
            NpcArchetype.Guard => "Проходите. И не бегайте в шлюзе.",
            NpcArchetype.Trader => "Удачной сделки. Цены помните, совесть — по желанию.",
            NpcArchetype.Priest => "Пусть Архитектор починит то, что ещё не сломано.",
            NpcArchetype.Barkeep => "Заходите ещё. Чай не остынет.",
            NpcArchetype.Courier => "Письма дойдут, если не проверять их содержимое.",
            NpcArchetype.Medic => "Берегите скафандр и не спорьте с давлением.",
            _ => "Дорога ровная. По возможности.",
        };
    }

    private static IReadOnlyList<string> BuildLines(
        NpcProfile profile,
        NpcArchetype archetype,
        PopulationRaceShare race,
        PopulationNotableKind notable,
        ulong root,
        ulong seed,
        int slot)
    {
        var lines = new List<string>(4);
        IReadOnlyList<string> source = NpcCatalog.GetArchetype(archetype).Lines;
        int first = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberDialogue, seed, slot, 1),
            0,
            source.Count);
        int second = (first + 1 + PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberDialogue, seed, slot, 2),
            0,
            source.Count - 1)) % source.Count;
        lines.Add(NpcText.Format(source[first], profile));
        lines.Add(NpcText.Format(source[second], profile));
        if (notable != PopulationNotableKind.None)
        {
            string description = PopulationCatalog.NotableDescription(notable);
            if (description.Length > 0)
            {
                lines.Add(description);
            }
        }
        else
        {
            lines.Add(race.CultureNote);
        }

        return lines.AsReadOnly();
    }

    private static IReadOnlyList<ConversationTopic> BuildTopics(
        PopulationPlan plan,
        PopulationDistrict district,
        NpcArchetype archetype,
        PopulationNotableKind notable,
        PopulationRaceShare race)
    {
        var topics = new List<ConversationTopic>
        {
            ConversationTopic.SmallTalk,
            ConversationTopic.Work,
            ConversationTopic.Rumor,
        };
        AddTopic(topics, ConversationTopic.Trade, archetype is NpcArchetype.Trader or NpcArchetype.Smuggler or NpcArchetype.Barkeep or NpcArchetype.Pirate);
        AddTopic(topics, ConversationTopic.Faith, archetype is NpcArchetype.Priest or NpcArchetype.Pilgrim or NpcArchetype.Medic || plan.Request.ReligionId > 0);
        AddTopic(topics, ConversationTopic.News, archetype is NpcArchetype.Courier or NpcArchetype.Scientist or NpcArchetype.Barkeep);
        AddTopic(topics, ConversationTopic.Ship, archetype is NpcArchetype.Dockworker or NpcArchetype.Engineer or NpcArchetype.Courier);
        AddTopic(topics, ConversationTopic.Politics, archetype is NpcArchetype.Guard or NpcArchetype.Mercenary or NpcArchetype.Courier || notable == PopulationNotableKind.Ambassador);
        AddTopic(topics, ConversationTopic.Weather, plan.SiteKind is PopulationSiteKind.Settlement or PopulationSiteKind.City or PopulationSiteKind.Outpost);
        AddTopic(topics, ConversationTopic.Family, archetype is NpcArchetype.Colonist or NpcArchetype.Barkeep);
        AddTopic(topics, ConversationTopic.Gossip, archetype is NpcArchetype.Barkeep or NpcArchetype.Dockworker);
        AddTopic(topics, ConversationTopic.Recruitment, archetype is NpcArchetype.Mercenary or NpcArchetype.Guard);
        AddTopic(topics, ConversationTopic.Philosophy, archetype is NpcArchetype.Scientist or NpcArchetype.Priest || race.Archetype == RaceArchetype.EnergyBeing);
        _ = district;
        return topics.AsReadOnly();
    }

    private static void AddTopic(List<ConversationTopic> topics, ConversationTopic topic, bool condition)
    {
        if (condition && !topics.Contains(topic))
        {
            topics.Add(topic);
        }
    }

    private static IReadOnlyList<string> BuildRumors(
        PopulationPlan plan,
        PopulationDistrict district,
        NpcArchetype archetype,
        ulong root,
        ulong seed,
        int slot)
    {
        var rumors = new List<string>(2);
        if (plan.Tensions.Count > 0)
        {
            int index = PopulationSeeds.Range(
                PopulationSeeds.For(root, PopulationSeedPurpose.MemberDialogue, seed, slot, 3),
                0,
                plan.Tensions.Count);
            rumors.Add(plan.Tensions[index].Text);
        }
        else
        {
            rumors.Add(PopulationCatalog.FormatTension(
                PopulationSeeds.Range(
                    PopulationSeeds.For(root, PopulationSeedPurpose.MemberDialogue, seed, slot, 4),
                    0,
                    8),
                district.Name));
        }

        string roleRumor = archetype switch
        {
            NpcArchetype.Trader => $"На рынке «{district.Name}» говорят, что цены скоро изменятся. Как всегда — в обе стороны.",
            NpcArchetype.Dockworker => "В доке опять перепутали бирки на контейнерах. Никто не признаётся.",
            NpcArchetype.Guard => "Пост усилили после того, как кто-то снова забыл закрыть шлюз.",
            NpcArchetype.Priest => "В храме обновляют поминальный список. Записи ведут аккуратно.",
            NpcArchetype.Engineer => "Генератор работает ровно. Именно это и подозрительно.",
            NpcArchetype.Barkeep => "За стойкой все равны: и капитан, и грузчик, и налоговый инспектор.",
            _ => $"В «{plan.SiteName}» ценят тишину и исправные двери.",
        };
        if (!rumors.Contains(roleRumor))
        {
            rumors.Add(roleRumor);
        }

        return rumors.AsReadOnly();
    }

    private static IReadOnlyList<string> BuildTradeGoods(
        PopulationPlan plan,
        PopulationRoleProfile role,
        NpcArchetype archetype,
        PopulationNotableKind notable,
        ulong root,
        ulong seed,
        int slot)
    {
        bool sells = role.Service is PopulationServiceKind.Trade or PopulationServiceKind.Board
            || archetype is NpcArchetype.Trader or NpcArchetype.Smuggler or NpcArchetype.Barkeep or NpcArchetype.Pirate;
        if (!sells || role.TradeGoods.Count == 0)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>(3);
        int count = Math.Min(3, role.TradeGoods.Count);
        int offset = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberDialogue, seed, slot, 5),
            0,
            role.TradeGoods.Count);
        for (int i = 0; i < count; i++)
        {
            string item = role.TradeGoods[(offset + i) % role.TradeGoods.Count];
            if (!result.Contains(item))
            {
                result.Add(item);
            }
        }

        _ = plan;
        _ = notable;
        return result.AsReadOnly();
    }

    private static IReadOnlyList<string> BuildQuestHooks(
        PopulationRoleProfile role,
        NpcArchetype archetype,
        PopulationNotableKind notable,
        ulong root,
        ulong seed,
        int slot)
    {
        bool givesQuest = role.Service == PopulationServiceKind.Quest
            || notable != PopulationNotableKind.None
            || archetype is NpcArchetype.Trader or NpcArchetype.Priest or NpcArchetype.Scientist
                or NpcArchetype.Guard or NpcArchetype.Medic or NpcArchetype.Engineer or NpcArchetype.Courier;
        if (!givesQuest || role.QuestHooks.Count == 0)
        {
            return Array.Empty<string>();
        }

        int index = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberDialogue, seed, slot, 6),
            0,
            role.QuestHooks.Count);
        var result = new List<string>(2)
        {
            role.QuestHooks[index],
        };
        if (role.QuestHooks.Count > 1)
        {
            string second = role.QuestHooks[(index + 1) % role.QuestHooks.Count];
            if (!result.Contains(second))
            {
                result.Add(second);
            }
        }

        return result.AsReadOnly();
    }

    private static IReadOnlyList<PopulationServiceKind> BuildServices(
        PopulationRoleProfile role,
        NpcArchetype archetype,
        PopulationNotableKind notable)
    {
        var result = new List<PopulationServiceKind>(3);
        if (role.Service != PopulationServiceKind.None)
        {
            result.Add(role.Service);
        }

        switch (archetype)
        {
            case NpcArchetype.Trader:
                AddService(result, PopulationServiceKind.Rumors);
                AddService(result, PopulationServiceKind.Quest);
                break;
            case NpcArchetype.Barkeep:
                AddService(result, PopulationServiceKind.Rumors);
                break;
            case NpcArchetype.Guard:
                AddService(result, PopulationServiceKind.Quest);
                break;
            case NpcArchetype.Priest:
                AddService(result, PopulationServiceKind.Quest);
                break;
            case NpcArchetype.Medic:
                AddService(result, PopulationServiceKind.Information);
                break;
            case NpcArchetype.Engineer:
                AddService(result, PopulationServiceKind.Information);
                break;
            case NpcArchetype.Courier:
                AddService(result, PopulationServiceKind.Information);
                break;
            case NpcArchetype.Smuggler:
                AddService(result, PopulationServiceKind.Rumors);
                break;
        }

        if (notable == PopulationNotableKind.Ambassador)
        {
            AddService(result, PopulationServiceKind.Information);
            AddService(result, PopulationServiceKind.Passage);
        }
        else if (notable == PopulationNotableKind.RareVisitor)
        {
            AddService(result, PopulationServiceKind.Quest);
        }

        return result.AsReadOnly();
    }

    private static void AddService(List<PopulationServiceKind> services, PopulationServiceKind service)
    {
        if (!services.Contains(service))
        {
            services.Add(service);
        }
    }

    private static string BuildServiceNote(
        PopulationRaceShare race,
        bool translatorRequired,
        NpcArchetype archetype,
        PopulationNotableKind notable)
    {
        string language = translatorRequired
            ? $"Говорит на наречии «{race.LanguageName}»; нужен переводчик или жестовая подсказка."
            : race.Archetype == RaceArchetype.Human
                ? "Говорит на общем языке."
                : $"Говорит на общем языке; родное наречие — «{race.LanguageName}».";
        if (notable != PopulationNotableKind.None)
        {
            language += " " + PopulationCatalog.NotableTitle(notable) + " на приёме по расписанию.";
        }

        if (archetype is NpcArchetype.Pirate or NpcArchetype.Smuggler)
        {
            language += " Держится настороженно: криминальная схема, не расовая неприязнь.";
        }

        return language;
    }

    private static uint PickColor(IReadOnlyList<uint> palette, ulong root, ulong seed, int slot, int index)
    {
        if (palette.Count == 0)
        {
            return 0x808080u;
        }

        int pick = PopulationSeeds.Range(
            PopulationSeeds.For(root, PopulationSeedPurpose.MemberAppearance, seed, slot, 20 + index),
            0,
            palette.Count);
        return palette[pick];
    }

    private static PopulationDistrict? FindDistrict(PopulationPlan plan, PopulationDistrictKind kind)
    {
        for (int i = 0; i < plan.Districts.Count; i++)
        {
            if (plan.Districts[i].Kind == kind)
            {
                return plan.Districts[i];
            }
        }

        return null;
    }
}
