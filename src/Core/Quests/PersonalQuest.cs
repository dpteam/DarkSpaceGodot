using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Quests;

/// <summary>Запрос генерации личного поручения жителя/NPC.</summary>
public sealed class PersonalQuestRequest
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Сид NPC.</summary>
    public ulong NpcSeed { get; set; }

    /// <summary>Идентификатор профиля NPC.</summary>
    public ulong NpcId { get; set; }

    /// <summary>Имя NPC.</summary>
    public string NpcName { get; set; } = string.Empty;

    /// <summary>Архетип/профессия NPC.</summary>
    public NpcArchetype Archetype { get; set; } = NpcArchetype.Dockworker;

    /// <summary>Тип поселения.</summary>
    public SettlementKind Settlement { get; set; } = SettlementKind.OrbitalStation;

    /// <summary>Фракция NPC.</summary>
    public FactionId? Faction { get; set; }

    /// <summary>Культура NPC.</summary>
    public QuestCulture Culture { get; set; }

    /// <summary>Вера NPC.</summary>
    public QuestFaith Faith { get; set; }

    /// <summary>Индекс расы.</summary>
    public int RaceIndex { get; set; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Имя локации/станции/города/поселения.</summary>
    public string LocationName { get; set; } = string.Empty;

    /// <summary>Id локации/якоря.</summary>
    public string LocationId { get; set; } = string.Empty;

    /// <summary>Тип локации.</summary>
    public QuestLocationKind SiteKind { get; set; } = QuestLocationKind.Station;

    /// <summary>Настроение NPC.</summary>
    public NpcMood Mood { get; set; } = NpcMood.Calm;

    /// <summary>Интенсивность настроения 0..100.</summary>
    public int MoodIntensity { get; set; }

    /// <summary>Черты NPC.</summary>
    public NpcTraits Traits { get; set; } = new();

    /// <summary>Уровень/ранг игрока.</summary>
    public int Level { get; set; }

    /// <summary>Репутация у фракции NPC.</summary>
    public int Reputation { get; set; }

    /// <summary>Отношение NPC к игроку 0..1000.</summary>
    public int Relationship { get; set; }

    /// <summary>Слот выдачи (изолированный сид).</summary>
    public int Slot { get; set; }

    /// <summary>Игровое время, с.</summary>
    public double SimTime { get; set; }

    /// <summary>Явно заданная тема (для тестов/сюжетных поручений); null — выбор по чертам/профессии/сиду.</summary>
    public PersonalQuestTheme? ThemeOverride { get; set; }

    /// <summary>Уже выполненные id.</summary>
    public List<string> CompletedIds { get; set; } = new();

    /// <summary>Флаги мира/игрока.</summary>
    public List<string> Flags { get; set; } = new();

    /// <summary>Создаёт запрос из профиля NPC (детерминированно выводит культуру и веру).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="level">Уровень игрока.</param>
    /// <param name="reputation">Репутация у фракции NPC.</param>
    /// <param name="relationship">Отношение NPC 0..1000.</param>
    /// <param name="slot">Слот выдачи.</param>
    /// <param name="simTime">Игровое время.</param>
    /// <param name="locationName">Имя станции/города/поселения.</param>
    public static PersonalQuestRequest FromProfile(
        ulong worldSeed,
        NpcProfile profile,
        int level = 1,
        int reputation = 0,
        int relationship = 300,
        int slot = 0,
        double simTime = 0.0,
        string? locationName = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Normalize();
        return new PersonalQuestRequest
        {
            WorldSeed = worldSeed,
            NpcSeed = profile.Seed,
            NpcId = profile.NpcId,
            NpcName = profile.Name,
            Archetype = profile.Archetype,
            Settlement = profile.Settlement,
            Faction = profile.Faction,
            Culture = PersonalQuestGenerator.CultureFor(profile),
            Faith = PersonalQuestGenerator.FaithFor(profile),
            RaceIndex = profile.RaceIndex,
            RaceName = profile.RaceName,
            LocationName = locationName ?? NpcText.SettlementName(profile.Settlement),
            LocationId = "npc-" + profile.NpcId.ToString("x16", CultureInfo.InvariantCulture),
            SiteKind = PersonalQuestGenerator.SiteKindFor(profile.Settlement),
            Mood = profile.Mood,
            MoodIntensity = profile.MoodIntensity,
            Traits = profile.Traits.Clone(),
            Level = level,
            Reputation = reputation,
            Relationship = relationship,
            Slot = slot,
            SimTime = simTime,
        };
    }

    /// <summary>Нормализует запрос.</summary>
    public void Normalize()
    {
        NpcName = QuestMath.Text(NpcName, QuestLimits.MaxShortLength, "житель");
        if (NpcId == 0UL)
        {
            NpcId = NpcSeed == 0UL ? 1UL : NpcSeed;
        }

        if (NpcSeed == 0UL)
        {
            NpcSeed = NpcId;
        }

        if (!Enum.IsDefined(typeof(NpcArchetype), Archetype))
        {
            Archetype = NpcArchetype.Dockworker;
        }

        if (!Enum.IsDefined(typeof(SettlementKind), Settlement))
        {
            Settlement = SettlementKind.OrbitalStation;
        }

        if (Faction is { } faction && !Enum.IsDefined(typeof(FactionId), faction))
        {
            Faction = null;
        }

        if (!Enum.IsDefined(typeof(QuestCulture), Culture))
        {
            Culture = QuestCulture.Frontier;
        }

        if (!Enum.IsDefined(typeof(QuestFaith), Faith))
        {
            Faith = QuestFaith.Any;
        }

        RaceIndex = Math.Max(0, RaceIndex);
        RaceName = QuestMath.Text(RaceName, QuestLimits.MaxShortLength, "неизвестная раса");
        LocationId = QuestMath.Text(LocationId, QuestLimits.MaxShortLength);
        LocationName = QuestMath.Text(LocationName, QuestLimits.MaxTitleLength, NpcText.SettlementName(Settlement));
        if (!Enum.IsDefined(typeof(QuestLocationKind), SiteKind))
        {
            SiteKind = QuestLocationKind.Station;
        }

        if (!Enum.IsDefined(typeof(NpcMood), Mood))
        {
            Mood = NpcMood.Calm;
        }

        MoodIntensity = QuestMath.Clamp(MoodIntensity, 0, 100);
        Traits ??= new NpcTraits();
        Traits.Normalize();
        Level = QuestMath.Clamp(Level, 0, 1000);
        Reputation = QuestMath.Clamp(Reputation, -1000, 1000);
        Relationship = QuestMath.Clamp(Relationship, 0, 1000);
        Slot = Math.Max(0, Slot);
        SimTime = QuestMath.TimeOrZero(SimTime);
        if (ThemeOverride is { } theme && !Enum.IsDefined(typeof(PersonalQuestTheme), theme))
        {
            ThemeOverride = null;
        }

        CompletedIds ??= new List<string>();
        Flags ??= new List<string>();
    }
}

/// <summary>
/// Генератор личных поручений NPC/жителей: темы, реплики, награды, отношение, подарки,
/// романтические/религиозные/расовые/культурные хуки и возврат к NPC с отчётом.
/// </summary>
public static class PersonalQuestGenerator
{
    private sealed class Flavor
    {
        public string Title { get; init; } = string.Empty;
        public string Summary { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string Lore { get; init; } = string.Empty;
        public QuestObjectiveKind PrimaryKind { get; init; } = QuestObjectiveKind.Visit;
        public string PrimaryTarget { get; init; } = "personal-goal";
        public string PrimaryName { get; init; } = "цель";
        public string PrimaryDescription { get; init; } = "Выполнить поручение.";
        public int PrimaryCount { get; init; } = 1;
        public QuestObjectiveKind? SecondaryKind { get; init; }
        public string SecondaryTarget { get; init; } = string.Empty;
        public string SecondaryName { get; init; } = string.Empty;
        public string SecondaryDescription { get; init; } = string.Empty;
        public int SecondaryCount { get; init; } = 1;
        public int BaseCredits { get; init; } = 200;
        public int RelationDelta { get; init; } = 25;
        public string GiftId { get; init; } = string.Empty;
        public string RewardItemId { get; init; } = string.Empty;
        public string MediaHeadline { get; init; } = string.Empty;
        public string DiaryEntry { get; init; } = string.Empty;
        public string MarkovEmotion { get; init; } = "warm";
        public string IntroLine { get; init; } = string.Empty;
        public string AcceptLine { get; init; } = string.Empty;
        public string DeclineLine { get; init; } = string.Empty;
        public string ReturnLine { get; init; } = string.Empty;
        public string ThankLine { get; init; } = string.Empty;
    }

    /// <summary>Генерирует личное поручение NPC (детерминированно по сидам и чертам/профессии/культуре/вере).</summary>
    /// <param name="request">Запрос.</param>
    /// <param name="slot">Слот (если не задан в запросе).</param>
    public static QuestOffer Generate(PersonalQuestRequest request, int? slot = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Normalize();
        int useSlot = slot ?? request.Slot;
        if (useSlot < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), useSlot, "Слот не может быть отрицательным.");
        }

        ulong root = QuestSeeds.Root(request.WorldSeed);
        ulong key = BuildKey(request);
        long epoch = BuildEpoch(request, 0);
        PersonalQuestTheme theme = request.ThemeOverride ?? ChooseTheme(request, root, key, epoch, useSlot, out _);
        bool rare = IsRare(request, root, key, epoch, useSlot, theme);
        QuestGenerationRequest generation = ToGenerationRequest(request, useSlot);
        QuestContext context = generation.ToContext(useSlot);
        QuestDefinition definition = BuildDefinition(request, theme, rare, root, key, epoch, useSlot, context);
        QuestOffer offer = QuestGenerator.BuildOffer(
            definition,
            generation,
            context,
            useSlot,
            root,
            key,
            epoch,
            QuestSeedPurpose.PersonalTheme);
        offer.RequestLine = QuestText.Format(definition.IntroLine, context);
        offer.AcceptLine = QuestText.Format(definition.AcceptLine, context);
        offer.DeclineLine = QuestText.Format(definition.DeclineLine, context);
        offer.ReturnLine = QuestText.Format(definition.ReturnLine, context);
        offer.ThankLine = QuestText.Format(definition.ThankLine, context);
        offer.IssuerNpcId = request.NpcId;
        offer.IssuerNpcName = request.NpcName;
        offer.IssuerArchetype = request.Archetype;
        offer.IssuerRaceName = request.RaceName;
        offer.LocationName = context.LocationName;
        offer.Theme = theme;
        offer.Hooks.TtsText = QuestText.Format(definition.IntroLine, context);
        offer.Normalize();
        return offer;
    }

    /// <summary>
    /// Генерирует продолжение личной цепочки после завершения темы <paramref name="previousTheme"/>
    /// (второй шаг требует большего доверия и даёт больше награду).
    /// </summary>
    /// <param name="request">Запрос NPC.</param>
    /// <param name="previousTheme">Предыдущая тема.</param>
    /// <param name="stage">Номер шага (1+).</param>
    public static QuestOffer GenerateFollowUp(PersonalQuestRequest request, PersonalQuestTheme previousTheme, int stage = 1)
    {
        ArgumentNullException.ThrowIfNull(request);
        int safeStage = Math.Clamp(stage, 1, 4);
        request.Normalize();
        PersonalQuestRequest copy = CloneRequest(request);
        copy.Slot = request.Slot + (32 * safeStage);
        copy.Relationship = Math.Min(1000, request.Relationship + (safeStage * 60));
        copy.Level = Math.Min(1000, request.Level + safeStage);
        copy.ThemeOverride ??= NextTheme(previousTheme);
        QuestOffer offer = Generate(copy, copy.Slot);
        offer.IsRare = true;
        offer.Definition.IsRare = true;
        offer.Definition.Tags.Add("personal-chain");
        offer.Definition.Tags.Add("stage-" + safeStage.ToString(CultureInfo.InvariantCulture));
        offer.Definition.Rewards.Credits += 120 * safeStage;
        offer.Definition.Rewards.RelationDelta += 10 * safeStage;
        offer.Definition.Title = QuestMath.Text(offer.Definition.Title + " II", QuestLimits.MaxTitleLength, offer.Definition.Title);
        offer.Normalize();
        return offer;
    }

    /// <summary>Культура NPC по профилю (детерминированно, без ГПСЧ).</summary>
    /// <param name="profile">Профиль NPC.</param>
    public static QuestCulture CultureFor(NpcProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        switch (profile.Archetype)
        {
            case NpcArchetype.Trader:
            case NpcArchetype.Smuggler:
            case NpcArchetype.Barkeep:
                return QuestCulture.Mercantile;
            case NpcArchetype.Pilgrim:
            case NpcArchetype.Priest:
                return QuestCulture.Devout;
            case NpcArchetype.Guard:
            case NpcArchetype.Mercenary:
            case NpcArchetype.Pirate:
                return QuestCulture.Martial;
            case NpcArchetype.Scientist:
            case NpcArchetype.Engineer:
            case NpcArchetype.Medic:
                return QuestCulture.Scientific;
            case NpcArchetype.Courier:
                return QuestCulture.Nomadic;
        }

        if (profile.Settlement == SettlementKind.Tribe)
        {
            return QuestCulture.Nomadic;
        }

        if (profile.Traits.Get(NpcTrait.Piety) >= 65)
        {
            return QuestCulture.Devout;
        }

        if (profile.Traits.Get(NpcTrait.Curiosity) >= 65)
        {
            return QuestCulture.Scientific;
        }

        if (profile.Traits.Get(NpcTrait.Greed) >= 65)
        {
            return QuestCulture.Mercantile;
        }

        return profile.Traits.Get(NpcTrait.Xenophobia) >= 65 ? QuestCulture.Martial : QuestCulture.Frontier;
    }

    /// <summary>Вера NPC по профилю и идеологии.</summary>
    /// <param name="profile">Профиль NPC.</param>
    public static QuestFaith FaithFor(NpcProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        switch (profile.Ideology)
        {
            case NpcIdeology.ArchitectOrthodox:
            case NpcIdeology.ArchitectReformist:
                return QuestFaith.Architect;
            case NpcIdeology.KeeperOrthodox:
            case NpcIdeology.KeeperSchism:
                return QuestFaith.Keepers;
            case NpcIdeology.SyndicatePragmatist:
            case NpcIdeology.SyndicateMilitant:
                return QuestFaith.Void;
            case NpcIdeology.FreeClanTraditionalist:
                return QuestFaith.Ancestors;
            case NpcIdeology.FreeClanAnarchist:
            case NpcIdeology.SecularPragmatist:
            case NpcIdeology.GuildPragmatist:
            case NpcIdeology.ImperialOrder:
            case NpcIdeology.ImperialExpansionist:
                return QuestFaith.Reason;
        }

        int piety = profile.Traits.Get(NpcTrait.Piety);
        return piety >= 60 ? QuestFaith.Pilgrim : QuestFaith.Any;
    }

    /// <summary>Тип локации по типу поселения NPC.</summary>
    /// <param name="settlement">Тип поселения.</param>
    public static QuestLocationKind SiteKindFor(SettlementKind settlement) => settlement switch
    {
        SettlementKind.OrbitalStation or SettlementKind.AsteroidColony => QuestLocationKind.Station,
        SettlementKind.Town or SettlementKind.Megacity => QuestLocationKind.City,
        SettlementKind.Tribe or SettlementKind.Dome or SettlementKind.FloatingCity => QuestLocationKind.Settlement,
        SettlementKind.Ruin => QuestLocationKind.Ruin,
        _ => QuestLocationKind.Station,
    };

    private static PersonalQuestTheme ChooseTheme(
        PersonalQuestRequest request,
        ulong root,
        ulong key,
        long epoch,
        int slot,
        out int totalWeight)
    {
        int[] weights = ThemeWeights(request);
        totalWeight = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            totalWeight += weights[i];
        }

        ulong hash = QuestSeeds.For(root, QuestSeedPurpose.PersonalTheme, key, epoch, slot);
        int roll = QuestSeeds.Range(hash, 0, Math.Max(1, totalWeight));
        int accumulated = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            accumulated += weights[i];
            if (roll < accumulated)
            {
                return (PersonalQuestTheme)i;
            }
        }

        return PersonalQuestTheme.MissingPerson;
    }

    private static int[] ThemeWeights(PersonalQuestRequest request)
    {
        int count = Enum.GetValues(typeof(PersonalQuestTheme)).Length;
        var weights = new int[count];
        for (int i = 0; i < count; i++)
        {
            weights[i] = 10;
        }

        // Романтика открывается только при достаточном доверии.
        weights[(int)PersonalQuestTheme.Romance] = request.Relationship >= 300 ? 10 : 0;

        void Add(PersonalQuestTheme theme, int amount)
        {
            int index = (int)theme;
            if (index >= 0 && index < weights.Length)
            {
                weights[index] += Math.Max(0, amount);
            }
        }

        // Профессия/архетип.
        switch (request.Archetype)
        {
            case NpcArchetype.Trader:
                Add(PersonalQuestTheme.Debt, 30);
                Add(PersonalQuestTheme.Gift, 20);
                break;
            case NpcArchetype.Smuggler:
                Add(PersonalQuestTheme.Debt, 25);
                Add(PersonalQuestTheme.Rumor, 18);
                break;
            case NpcArchetype.Pilgrim:
                Add(PersonalQuestTheme.Faith, 50);
                break;
            case NpcArchetype.Priest:
                Add(PersonalQuestTheme.Faith, 60);
                Add(PersonalQuestTheme.Rumor, 10);
                break;
            case NpcArchetype.Medic:
                Add(PersonalQuestTheme.Rescue, 40);
                Add(PersonalQuestTheme.MissingPerson, 20);
                break;
            case NpcArchetype.Engineer:
                Add(PersonalQuestTheme.Repair, 50);
                Add(PersonalQuestTheme.Rumor, 12);
                break;
            case NpcArchetype.Scientist:
                Add(PersonalQuestTheme.Rumor, 40);
                break;
            case NpcArchetype.Guard:
                Add(PersonalQuestTheme.Grudge, 30);
                Add(PersonalQuestTheme.Rescue, 18);
                break;
            case NpcArchetype.Mercenary:
                Add(PersonalQuestTheme.Grudge, 35);
                Add(PersonalQuestTheme.Rivalry, 22);
                break;
            case NpcArchetype.Pirate:
                Add(PersonalQuestTheme.Grudge, 30);
                Add(PersonalQuestTheme.Debt, 15);
                break;
            case NpcArchetype.Barkeep:
                Add(PersonalQuestTheme.Recipe, 55);
                Add(PersonalQuestTheme.Gift, 10);
                break;
            case NpcArchetype.Courier:
                Add(PersonalQuestTheme.Homesick, 35);
                Add(PersonalQuestTheme.Rumor, 10);
                break;
            case NpcArchetype.Colonist:
                Add(PersonalQuestTheme.Homesick, 25);
                Add(PersonalQuestTheme.Family, 25);
                break;
            case NpcArchetype.Dockworker:
                Add(PersonalQuestTheme.Repair, 25);
                Add(PersonalQuestTheme.Debt, 18);
                break;
        }

        // Черты характера.
        NpcTraits traits = request.Traits ?? new NpcTraits();
        if (traits.Get(NpcTrait.Loyalty) >= 65) Add(PersonalQuestTheme.Family, 25);
        if (traits.Get(NpcTrait.Greed) >= 65)
        {
            Add(PersonalQuestTheme.Debt, 20);
            Add(PersonalQuestTheme.Gift, 10);
        }

        if (traits.Get(NpcTrait.Piety) >= 65) Add(PersonalQuestTheme.Faith, 25);
        if (traits.Get(NpcTrait.Curiosity) >= 65) Add(PersonalQuestTheme.Rumor, 20);
        if (traits.Get(NpcTrait.Aggression) >= 65)
        {
            Add(PersonalQuestTheme.Grudge, 20);
            Add(PersonalQuestTheme.Rivalry, 20);
        }

        if (traits.Get(NpcTrait.Ambition) >= 65)
        {
            Add(PersonalQuestTheme.Dream, 20);
            Add(PersonalQuestTheme.Rivalry, 15);
        }

        if (traits.Get(NpcTrait.Humor) >= 65) Add(PersonalQuestTheme.Recipe, 15);
        if (traits.Get(NpcTrait.Caution) >= 65) Add(PersonalQuestTheme.Repair, 10);
        if (traits.Get(NpcTrait.Xenophobia) >= 65) Add(PersonalQuestTheme.Family, 12);

        // Культура и вера.
        switch (request.Culture)
        {
            case QuestCulture.Devout:
                Add(PersonalQuestTheme.Faith, 25);
                break;
            case QuestCulture.Nomadic:
                Add(PersonalQuestTheme.Homesick, 25);
                break;
            case QuestCulture.Mercantile:
                Add(PersonalQuestTheme.Debt, 20);
                Add(PersonalQuestTheme.Gift, 15);
                break;
            case QuestCulture.Martial:
                Add(PersonalQuestTheme.Grudge, 20);
                Add(PersonalQuestTheme.Rivalry, 20);
                break;
            case QuestCulture.Scientific:
                Add(PersonalQuestTheme.Rumor, 15);
                Add(PersonalQuestTheme.Repair, 10);
                break;
            case QuestCulture.Frontier:
                Add(PersonalQuestTheme.Family, 10);
                Add(PersonalQuestTheme.Homesick, 10);
                break;
        }

        switch (request.Faith)
        {
            case QuestFaith.Architect:
            case QuestFaith.Pilgrim:
                Add(PersonalQuestTheme.Faith, 25);
                break;
            case QuestFaith.Ancestors:
                Add(PersonalQuestTheme.Family, 15);
                Add(PersonalQuestTheme.Faith, 10);
                break;
            case QuestFaith.Keepers:
                Add(PersonalQuestTheme.Rumor, 15);
                break;
            case QuestFaith.Void:
                Add(PersonalQuestTheme.Debt, 15);
                break;
            case QuestFaith.Reason:
                Add(PersonalQuestTheme.Repair, 10);
                break;
        }

        // Настроение.
        switch (request.Mood)
        {
            case NpcMood.Grieving:
                Add(PersonalQuestTheme.MissingPerson, 25);
                Add(PersonalQuestTheme.Family, 15);
                break;
            case NpcMood.Afraid:
                Add(PersonalQuestTheme.Rescue, 25);
                break;
            case NpcMood.Angry:
                Add(PersonalQuestTheme.Grudge, 25);
                break;
            case NpcMood.Hopeful:
                Add(PersonalQuestTheme.Dream, 25);
                break;
            case NpcMood.Awed:
                Add(PersonalQuestTheme.Faith, 25);
                break;
            case NpcMood.Cheerful:
                Add(PersonalQuestTheme.Gift, 20);
                Add(PersonalQuestTheme.Recipe, 15);
                break;
            case NpcMood.Tired:
                Add(PersonalQuestTheme.Repair, 10);
                break;
            case NpcMood.Wary:
            case NpcMood.Suspicious:
                Add(PersonalQuestTheme.Rumor, 10);
                break;
        }

        if (request.MoodIntensity >= 60)
        {
            Add(request.Mood switch
            {
                NpcMood.Grieving => PersonalQuestTheme.MissingPerson,
                NpcMood.Afraid => PersonalQuestTheme.Rescue,
                NpcMood.Angry => PersonalQuestTheme.Grudge,
                NpcMood.Hopeful => PersonalQuestTheme.Dream,
                NpcMood.Awed => PersonalQuestTheme.Faith,
                NpcMood.Cheerful => PersonalQuestTheme.Gift,
                _ => PersonalQuestTheme.Rumor,
            }, 10);
        }

        // Отношение и репутация.
        if (request.Relationship >= 350)
        {
            Add(PersonalQuestTheme.Romance, 30);
            Add(PersonalQuestTheme.Gift, 20);
        }

        if (request.Relationship >= 600)
        {
            Add(PersonalQuestTheme.Romance, 30);
            Add(PersonalQuestTheme.Family, 15);
        }

        if (request.Relationship < 100)
        {
            Add(PersonalQuestTheme.Debt, 15);
            Add(PersonalQuestTheme.Grudge, 15);
        }

        if (request.Reputation >= 200) Add(PersonalQuestTheme.Dream, 10);
        if (request.Reputation < -100)
        {
            Add(PersonalQuestTheme.Grudge, 20);
            Add(PersonalQuestTheme.Debt, 15);
        }

        return weights;
    }

    private static bool IsRare(PersonalQuestRequest request, ulong root, ulong key, long epoch, int slot, PersonalQuestTheme theme)
    {
        ulong hash = QuestSeeds.For(root, QuestSeedPurpose.DialoguePick, key, epoch, slot * 31 + 7);
        int permille = QuestSeeds.Permille(hash);
        if (request.Relationship >= 500 && permille < 150)
        {
            return true;
        }

        return theme is PersonalQuestTheme.Romance or PersonalQuestTheme.Dream or PersonalQuestTheme.Family && permille < 80;
    }

    private static QuestDefinition BuildDefinition(
        PersonalQuestRequest request,
        PersonalQuestTheme theme,
        bool rare,
        ulong root,
        ulong key,
        long epoch,
        int slot,
        QuestContext context)
    {
        Flavor flavor = GetFlavor(theme);
        string npc = context.NpcName;
        string site = context.LocationName;
        int difficulty = 20 + (request.Level * 2) + (theme switch
        {
            PersonalQuestTheme.MissingPerson or PersonalQuestTheme.Rescue => 15,
            PersonalQuestTheme.Faith or PersonalQuestTheme.Rumor => 10,
            PersonalQuestTheme.Romance or PersonalQuestTheme.Family => 8,
            _ => 0,
        }) + (rare ? 15 : 0);
        difficulty = QuestMath.Clamp(difficulty, 10, 95);
        int relation = QuestMath.Clamp(flavor.RelationDelta + (request.Relationship / 40) + (rare ? 10 : 0), -100, 120);
        int credits = QuestMath.Clamp(flavor.BaseCredits + (request.Level * 12) + (request.Relationship / 25) + (rare ? 150 : 0), 50, 10000);
        string gift = flavor.GiftId.Length > 0 ? flavor.GiftId : "personal-token";
        if (theme == PersonalQuestTheme.Romance)
        {
            gift = "romance-keepsake";
        }

        var definition = new QuestDefinition
        {
            Id = "personal-" + theme.ToString().ToLowerInvariant() + "-" + request.NpcId.ToString("x8", CultureInfo.InvariantCulture),
            Title = flavor.Title,
            Summary = flavor.Summary,
            Description = flavor.Description,
            Lore = flavor.Lore,
            Type = QuestType.PersonalNpc,
            Kind = QuestKind.Personal,
            Difficulty = difficulty,
            RecommendedLevel = Math.Max(0, request.Level),
            Theme = theme,
            IsRare = rare,
            ReturnToNpc = true,
            Culture = request.Culture,
            Faith = request.Faith,
            RaceIndex = request.RaceIndex,
            IssuerNpcId = request.NpcId,
            IssuerNpcName = npc,
            IssuerLocation = site,
            Requirements = new QuestRequirement
            {
                Faction = request.Faction,
                Culture = request.Culture,
                Faith = request.Faith,
                RaceIndex = request.RaceIndex,
                MinLevel = 0,
            },
            DeadlineSeconds = theme is PersonalQuestTheme.Rescue or PersonalQuestTheme.MissingPerson
                ? QuestDeadline.PersonalUrgentSeconds
                : QuestDeadline.PersonalBaseSeconds,
            Risk = theme is PersonalQuestTheme.Rescue or PersonalQuestTheme.MissingPerson or PersonalQuestTheme.Grudge
                ? QuestRiskLevel.Medium
                : QuestRiskLevel.Low,
            Marker = new QuestMarker
            {
                LocationId = string.IsNullOrEmpty(request.LocationId) ? "personal-site" : request.LocationId,
                LocationName = site,
                LocationKind = request.SiteKind,
                AnchorKey = "npc:" + request.NpcId.ToString("x16", CultureInfo.InvariantCulture),
                TargetId = flavor.PrimaryTarget,
                Label = flavor.PrimaryName,
                HasLocalPosition = true,
                StreamRadiusMeters = 1200.0,
            },
            Rewards = new QuestReward
            {
                Credits = credits,
                RelationDelta = relation,
                GiftId = gift,
                Items = { new QuestItemStack { ItemId = flavor.RewardItemId.Length > 0 ? flavor.RewardItemId : "personal-keepsake", Quantity = 1 } },
                Reputation = request.Faction is { } faction
                    ? new List<QuestReputationDelta> { new() { Faction = faction, Amount = 4 + (rare ? 3 : 0) } }
                    : new List<QuestReputationDelta>(),
                AchievementId = rare ? "quest-personal-rare" : string.Empty,
                Title = rare ? "Друг " + npc : string.Empty,
            },
            Penalty = new QuestPenalty
            {
                RelationDelta = -QuestMath.Clamp(flavor.RelationDelta / 2, 5, 30),
                Description = "Поручение осталось невыполненным, и " + npc + " это запомнит.",
            },
            Hooks = new QuestHooks
            {
                MarkovTag = "quest.personal." + theme.ToString().ToLowerInvariant(),
                MarkovEmotion = flavor.MarkovEmotion,
                DiaryEntry = QuestText.Format(flavor.DiaryEntry, context),
                MediaHeadline = QuestText.Format(flavor.MediaHeadline, context),
                AchievementId = rare ? "quest-personal-rare" : string.Empty,
            },
            IntroLine = QuestText.Format(flavor.IntroLine, context),
            AcceptLine = QuestText.Format(flavor.AcceptLine, context),
            DeclineLine = QuestText.Format(flavor.DeclineLine, context),
            ReturnLine = QuestText.Format(flavor.ReturnLine, context),
            ThankLine = QuestText.Format(flavor.ThankLine, context),
            Tags = { "personal", "npc", theme.ToString().ToLowerInvariant() },
        };

        definition.Objectives.Add(new QuestObjectiveDefinition
        {
            Id = "primary",
            Kind = flavor.PrimaryKind,
            Description = QuestText.Format(flavor.PrimaryDescription, context),
            TargetId = flavor.PrimaryTarget,
            TargetName = QuestText.Format(flavor.PrimaryName, context),
            RequiredCount = Math.Max(1, flavor.PrimaryCount),
            LocationHint = site,
        });
        if (flavor.SecondaryKind is { } secondaryKind)
        {
            definition.Objectives.Add(new QuestObjectiveDefinition
            {
                Id = "secondary",
                Kind = secondaryKind,
                Description = QuestText.Format(flavor.SecondaryDescription, context),
                TargetId = flavor.SecondaryTarget.Length > 0 ? flavor.SecondaryTarget : "personal-extra",
                TargetName = QuestText.Format(flavor.SecondaryName, context),
                RequiredCount = Math.Max(1, flavor.SecondaryCount),
                Optional = true,
                LocationHint = site,
            });
        }

        definition.Objectives.Add(new QuestObjectiveDefinition
        {
            Id = "return-npc",
            Kind = QuestObjectiveKind.Return,
            Description = "Вернуться к " + npc + " с отчётом",
            TargetId = "issuer",
            TargetName = npc,
            RequiredCount = 1,
            LocationHint = site,
        });

        definition.Lore = QuestText.Format(definition.Lore, context);
        definition.Description = QuestText.Format(definition.Description, context);
        definition.Summary = QuestText.Format(definition.Summary, context);
        definition.Title = QuestText.Format(definition.Title, context);
        definition.Requirements.Normalize();
        definition.Normalize();
        return definition;
    }

    private static Flavor GetFlavor(PersonalQuestTheme theme) => theme switch
    {
        PersonalQuestTheme.MissingPerson => new Flavor
        {
            Title = "Пропавший близкий",
            Summary = "{npc} просит найти пропавшего близкого.",
            Description = "Близкий человек {npc} не вернулся с задания. Времени мало, а на станции уже шепчутся.",
            Lore = "На станции все знают всех. Когда кто-то пропадает, это замечают не сразу.",
            PrimaryKind = QuestObjectiveKind.Investigate,
            PrimaryTarget = "missing-trail",
            PrimaryName = "След пропавшего",
            PrimaryDescription = "Найти след пропавшего",
            PrimaryCount = 2,
            SecondaryKind = QuestObjectiveKind.Rescue,
            SecondaryName = "Пропавший",
            SecondaryDescription = "Вывести пропавшего в безопасное место",
            BaseCredits = 240,
            RelationDelta = 35,
            GiftId = "family-locket",
            RewardItemId = "family-locket",
            MediaHeadline = "Пропавший житель найден благодаря пилоту",
            DiaryEntry = "Я нашёл того, кого искал {npc}. Иногда этого достаточно.",
            MarkovEmotion = "grieving",
            IntroLine = "{npc}: {player}, у меня беда. Мой близкий пропал. Помоги найти — я не знаю, к кому ещё идти.",
            AcceptLine = "Спасибо. Начни со старых доков — он всегда там задерживается.",
            DeclineLine = "Понимаю. Прости, что отнял время.",
            ReturnLine = "Ты нашёл его? Скажи, что он жив.",
            ThankLine = "Жив! Держи, это не много, но от сердца.",
        },
        PersonalQuestTheme.Debt => new Flavor
        {
            Title = "Старый долг {npc}",
            Summary = "Помочь {npc} вернуть долг или договориться с кредитором.",
            Description = "Кредиторы {npc} теряют терпение. Нужно найти деньги или того, кто согласится подождать.",
            Lore = "Долг — это единственная валюта, которую нельзя подделать.",
            PrimaryKind = QuestObjectiveKind.Talk,
            PrimaryTarget = "creditor",
            PrimaryName = "Кредитор",
            PrimaryDescription = "Поговорить с кредитором",
            SecondaryKind = QuestObjectiveKind.Collect,
            SecondaryName = "Залог",
            SecondaryDescription = "Найти залог для сделки",
            BaseCredits = 180,
            RelationDelta = 30,
            GiftId = "debt-receipt",
            RewardItemId = "debt-receipt",
            MediaHeadline = "Долг жителя улажен",
            DiaryEntry = "Я помог {npc} с долгом. Кажется, теперь он мне доверяет.",
            MarkovEmotion = "dry",
            IntroLine = "{npc}: {player}, нужна помощь. Долг висит на мне, как якорь. Помоги закрыть вопрос.",
            AcceptLine = "Кредитор ждёт в конце коридора. Он любит цифры и не любит excuses.",
            DeclineLine = "Ладно. Сам разберусь, как-нибудь.",
            ReturnLine = "Ну что, удалось договориться?",
            ThankLine = "Ты снял камень с плеч. С меня причитается.",
        },
        PersonalQuestTheme.Dream => new Flavor
        {
            Title = "Мечта {npc}",
            Summary = "Помочь {npc} осуществить давнюю мечту.",
            Description = "{npc} всю жизнь мечтал об одном поступке. Для этого нужны редкая вещь и немного смелости.",
            Lore = "Мечты редко бывают разумными. В этом их смысл.",
            PrimaryKind = QuestObjectiveKind.Collect,
            PrimaryTarget = "dream-item",
            PrimaryName = "Редкая вещь",
            PrimaryDescription = "Найти редкую вещь для мечты",
            SecondaryKind = QuestObjectiveKind.Visit,
            SecondaryName = "Место мечты",
            SecondaryDescription = "Побывать в месте из мечты",
            BaseCredits = 260,
            RelationDelta = 38,
            GiftId = "dream-token",
            RewardItemId = "dream-token",
            MediaHeadline = "Мечта жителя исполнилась",
            DiaryEntry = "{npc} улыбался, как ребёнок. Ради этого стоило стараться.",
            MarkovEmotion = "hopeful",
            IntroLine = "{npc}: Знаешь, у меня есть мечта. Глупая, наверное. Но если ты поможешь — я запомню это навсегда.",
            AcceptLine = "Правда? Тогда начни с рынка — там иногда попадаются нужные вещи.",
            DeclineLine = "Ничего. Мечты подождут.",
            ReturnLine = "Ты достал это? Неужели!",
            ThankLine = "Я этого не забуду. Никогда.",
        },
        PersonalQuestTheme.Grudge => new Flavor
        {
            Title = "Старая обида",
            Summary = "Разобраться со старым обидчиком {npc}.",
            Description = "{npc} не может забыть старую обиду. Нужно выяснить, кто прав, и не дать делу дойти до крови.",
            Lore = "Обида хранится дольше, чем припасы.",
            PrimaryKind = QuestObjectiveKind.Talk,
            PrimaryTarget = "rival",
            PrimaryName = "Старый обидчик",
            PrimaryDescription = "Поговорить со старым обидчиком",
            SecondaryKind = QuestObjectiveKind.Investigate,
            SecondaryName = "Правда о споре",
            SecondaryDescription = "Выяснить, кто прав",
            BaseCredits = 220,
            RelationDelta = 28,
            GiftId = "peace-knot",
            RewardItemId = "peace-knot",
            MediaHeadline = "Старый спор на станции улажен",
            DiaryEntry = "Старая обида {npc} оказалась не такой простой, как он рассказывал.",
            MarkovEmotion = "aggressive",
            IntroLine = "{npc}: {player}, хватит терпеть. Поговори с тем, кто меня обманул. Но без крови, ладно?",
            AcceptLine = "Найди его у старого дока. Он всегда там треплется.",
            DeclineLine = "Тогда я сам. Как всегда.",
            ReturnLine = "Ну что там? Он признал?",
            ThankLine = "Спасибо, что выслушал. Мне стало легче.",
        },
        PersonalQuestTheme.Gift => new Flavor
        {
            Title = "Подарок для близкого",
            Summary = "Найти подарок, который понравится близкому {npc}.",
            Description = "{npc} хочет сделать подарок дорогому человеку, но не знает, где взять что-то особенное.",
            Lore = "Лучший подарок — тот, что говорит «я помнил».",
            PrimaryKind = QuestObjectiveKind.Collect,
            PrimaryTarget = "gift-item",
            PrimaryName = "Особый подарок",
            PrimaryDescription = "Найти особый подарок",
            SecondaryKind = QuestObjectiveKind.Deliver,
            SecondaryName = "Получатель подарка",
            SecondaryDescription = "Передать подарок получателю",
            BaseCredits = 200,
            RelationDelta = 32,
            GiftId = "warm-scarf",
            RewardItemId = "warm-scarf",
            MediaHeadline = "Житель сделал подарок близкому",
            DiaryEntry = "Подарок для близкого {npc} нашёлся. Надеюсь, он понравится.",
            MarkovEmotion = "warm",
            IntroLine = "{npc}: Хочу подарить кое-что особенное, а не знаю, где искать. Поможешь выбрать?",
            AcceptLine = "Ты точно знаешь, где искать. Начни с рынка или мастерских.",
            DeclineLine = "Жаль. Придумаю что-нибудь сам.",
            ReturnLine = "Ты нашёл? Покажи скорее!",
            ThankLine = "Идеально! Он будет в восторге.",
        },
        PersonalQuestTheme.Romance => new Flavor
        {
            Title = "Тихое признание",
            Summary = "Помочь {npc} подготовить романтический жест.",
            Description = "{npc} хочет признаться в чувствах, но боится всё испортить. Нужна помощь с местом и подарком.",
            Lore = "Самые важные слова обычно говорят тихо.",
            PrimaryKind = QuestObjectiveKind.Visit,
            PrimaryTarget = "romantic-spot",
            PrimaryName = "Тихое место",
            PrimaryDescription = "Найти тихое место для встречи",
            SecondaryKind = QuestObjectiveKind.Collect,
            SecondaryName = "Знак внимания",
            SecondaryDescription = "Принести знак внимания",
            BaseCredits = 220,
            RelationDelta = 45,
            GiftId = "romance-keepsake",
            RewardItemId = "romance-keepsake",
            MediaHeadline = "На станции заметили тёплую пару",
            DiaryEntry = "{npc} решился на признание. Надеюсь, у них всё получится.",
            MarkovEmotion = "warm",
            IntroLine = "{npc}: {player}, только между нами... Я хочу кое-кому признаться. Поможешь всё устроить?",
            AcceptLine = "Спасибо! Только не говори никому, ладно?",
            DeclineLine = "Нет-нет, всё в порядке. Забудь.",
            ReturnLine = "Всё готово? Как думаешь, понравится?",
            ThankLine = "Кажется, получилось... Спасибо тебе. Ты настоящий друг.",
        },
        PersonalQuestTheme.Faith => new Flavor
        {
            Title = "Обряд для {npc}",
            Summary = "Помочь {npc} совершить обряд или паломничество.",
            Description = "{npc} готовится к обряду, но не может дойти до святыни один. Нужен надёжный спутник.",
            Lore = "Вера не требует ответа. Она требует пути.",
            PrimaryKind = QuestObjectiveKind.Visit,
            PrimaryTarget = "shrine",
            PrimaryName = "Святыня",
            PrimaryDescription = "Дойти до святыни",
            SecondaryKind = QuestObjectiveKind.Build,
            SecondaryName = "Лампада",
            SecondaryDescription = "Зажечь лампаду",
            BaseCredits = 230,
            RelationDelta = 30,
            GiftId = "prayer-beads",
            RewardItemId = "prayer-beads",
            MediaHeadline = "Паломник совершил обряд",
            DiaryEntry = "{npc} молился тихо. Я не знаю, кому, но он выглядел спокойнее.",
            MarkovEmotion = "reverent",
            IntroLine = "{npc}: {player}, мне нужно дойти до святыни. Одному страшно, а с тобой — спокойнее.",
            AcceptLine = "Спасибо. Дорога неблизкая, но духом я готов.",
            DeclineLine = "Что ж, значит, не время.",
            ReturnLine = "Мы дошли? Светится?",
            ThankLine = "Обряд совершён. Пусть путь твой будет ровным.",
        },
        PersonalQuestTheme.Family => new Flavor
        {
            Title = "Семейная реликвия",
            Summary = "Вернуть {npc} семейную реликвию.",
            Description = "Семейная реликвия {npc} пропала много лет назад. След неожиданно нашёлся.",
            Lore = "Семья — это те, кто помнит твоё имя без записки.",
            PrimaryKind = QuestObjectiveKind.Investigate,
            PrimaryTarget = "family-relic",
            PrimaryName = "Семейная реликвия",
            PrimaryDescription = "Найти след семейной реликвии",
            SecondaryKind = QuestObjectiveKind.Collect,
            SecondaryName = "Реликвия",
            SecondaryDescription = "Забрать реликвию",
            BaseCredits = 260,
            RelationDelta = 40,
            GiftId = "family-locket",
            RewardItemId = "family-locket",
            MediaHeadline = "Семейная реликвия вернулась владельцу",
            DiaryEntry = "Реликвия {npc} нашлась. Старые вещи умеют помнить.",
            MarkovEmotion = "grieving",
            IntroLine = "{npc}: Это странно, но я нашёл след нашей семейной реликвии. Помоги вернуть её.",
            AcceptLine = "Начни со старых складов. Там всё когда-то терялось.",
            DeclineLine = "Понимаю. Наверное, не судьба.",
            ReturnLine = "Ты вернул её? Покажи!",
            ThankLine = "Это... спасибо. Теперь я знаю, что дом рядом.",
        },
        PersonalQuestTheme.Repair => new Flavor
        {
            Title = "Починить {npc}",
            Summary = "Помочь {npc} починить сломанную вещь.",
            Description = "У {npc} сломалась важная вещь, а рук и деталей не хватает. Нужна помощь.",
            Lore = "Хорошая вещь живёт дольше своего хозяина, если её чинить.",
            PrimaryKind = QuestObjectiveKind.Collect,
            PrimaryTarget = "repair-part",
            PrimaryName = "Нужная деталь",
            PrimaryDescription = "Найти нужную деталь",
            SecondaryKind = QuestObjectiveKind.Build,
            SecondaryName = "Починка",
            SecondaryDescription = "Починить вещь",
            BaseCredits = 180,
            RelationDelta = 26,
            GiftId = "repair-toolkit",
            RewardItemId = "repair-toolkit",
            MediaHeadline = "Житель снова пользуется любимой вещью",
            DiaryEntry = "Починил вещь {npc}. Она снова работает, и он улыбается.",
            MarkovEmotion = "dry",
            IntroLine = "{npc}: {player}, эта штука мне дорога, а мастеров нет. Помоги починить?",
            AcceptLine = "Спасибо! Детали обычно валяются у старого дока.",
            DeclineLine = "Ладно, попробую сам. Руки вроде ещё помнят.",
            ReturnLine = "Ну что, работает?",
            ThankLine = "Работает! Ты золотые руки.",
        },
        PersonalQuestTheme.Recipe => new Flavor
        {
            Title = "Семейный рецепт",
            Summary = "Помочь {npc} приготовить блюдо по старому рецепту.",
            Description = "{npc} хочет приготовить блюдо из детства, но не хватает ингредиентов и смелости экспериментировать.",
            Lore = "Рецепт — это письмо из дома, которое можно попробовать на вкус.",
            PrimaryKind = QuestObjectiveKind.Collect,
            PrimaryTarget = "recipe-ingredient",
            PrimaryName = "Ингредиенты",
            PrimaryDescription = "Собрать ингредиенты",
            PrimaryCount = 2,
            SecondaryKind = QuestObjectiveKind.Cook,
            SecondaryName = "Блюдо",
            SecondaryDescription = "Приготовить блюдо по рецепту",
            BaseCredits = 170,
            RelationDelta = 27,
            GiftId = "family-recipe",
            RewardItemId = "family-recipe",
            MediaHeadline = "На станции запахло домашней едой",
            DiaryEntry = "Мы приготовили блюдо по рецепту {npc}. Пахло детством.",
            MarkovEmotion = "cheerful",
            IntroLine = "{npc}: У меня есть старый рецепт, но одной рукой не управиться. Поможешь?",
            AcceptLine = "Отлично! Ингредиенты поищи на рынке, а готовить будем вместе.",
            DeclineLine = "Жаль. Ну, в другой раз.",
            ReturnLine = "Готово? Дай понюхать!",
            ThankLine = "Точно как у бабушки. Спасибо!",
        },
        PersonalQuestTheme.Rumor => new Flavor
        {
            Title = "Слух на станции",
            Summary = "Проверить слух, который не даёт {npc} покоя.",
            Description = "{npc} услышал странный слух и хочет знать, правда ли это. Обычно такие слухи не врут просто так.",
            Lore = "Слух — это правда, которая ещё не решила, одеваться ли.",
            PrimaryKind = QuestObjectiveKind.Investigate,
            PrimaryTarget = "rumor-source",
            PrimaryName = "Источник слуха",
            PrimaryDescription = "Найти источник слуха",
            SecondaryKind = QuestObjectiveKind.Scan,
            SecondaryName = "Странный сигнал",
            SecondaryDescription = "Проверить странный сигнал",
            BaseCredits = 210,
            RelationDelta = 24,
            GiftId = "rumor-notes",
            RewardItemId = "rumor-notes",
            MediaHeadline = "Слух на станции подтвердился",
            DiaryEntry = "Слух {npc} оказался правдой. Как обычно.",
            MarkovEmotion = "wry",
            IntroLine = "{npc}: {player}, я слышал такое, что уши вянут. Проверь, а? А то спать не могу.",
            AcceptLine = "Начни с рынка — там все слухи сначала появляются.",
            DeclineLine = "Ладно, буду дальше гадать.",
            ReturnLine = "Ну, что рассказали?",
            ThankLine = "Так я и знал! Спасибо, теперь буду спать спокойно... наверное.",
        },
        PersonalQuestTheme.Rescue => new Flavor
        {
            Title = "Спасти {npc}",
            Summary = "Выручить {npc} из беды.",
            Description = "{npc} попал в беду и не может выбраться самостоятельно. Нужно действовать быстро.",
            Lore = "Герой — это тот, кто оказался рядом, когда было нужно.",
            PrimaryKind = QuestObjectiveKind.Rescue,
            PrimaryTarget = "trapped-npc",
            PrimaryName = "{npc}",
            PrimaryDescription = "Вытащить из беды",
            SecondaryKind = QuestObjectiveKind.Defend,
            SecondaryName = "Опасность рядом",
            SecondaryDescription = "Отогнать угрозу",
            BaseCredits = 280,
            RelationDelta = 42,
            GiftId = "rescue-charm",
            RewardItemId = "rescue-charm",
            MediaHeadline = "Пилот спас жителя станции",
            DiaryEntry = "Я успел. {npc} жив. Сегодня хороший день.",
            MarkovEmotion = "fearful",
            IntroLine = "{npc}: {player}, помоги! Я влип, и сам не выберусь. Скорее!",
            AcceptLine = "Быстрее! Я не знаю, сколько ещё продержусь.",
            DeclineLine = "Нет... подожди, не уходи!",
            ReturnLine = "Ты успел... Спасибо.",
            ThankLine = "Я твой должник. Честно.",
        },
        PersonalQuestTheme.Homesick => new Flavor
        {
            Title = "Письмо домой",
            Summary = "Помочь {npc} отправить весточку на родину.",
            Description = "{npc} скучает по дому. Нужно найти способ передать письмо и небольшой гостинец.",
            Lore = "Дом — это не место, а запах, который помнит память.",
            PrimaryKind = QuestObjectiveKind.Collect,
            PrimaryTarget = "home-parcel",
            PrimaryName = "Гостинец",
            PrimaryDescription = "Собрать гостинец для родных",
            SecondaryKind = QuestObjectiveKind.Deliver,
            SecondaryName = "Письмо",
            SecondaryDescription = "Отправить письмо домой",
            BaseCredits = 200,
            RelationDelta = 30,
            GiftId = "home-keepsake",
            RewardItemId = "home-keepsake",
            MediaHeadline = "Весточка с родины дошла до адресата",
            DiaryEntry = "{npc} скучает по дому. Я передал письмо.",
            MarkovEmotion = "grieving",
            IntroLine = "{npc}: {player}, я давно не был дома. Помоги отправить родным весточку?",
            AcceptLine = "Спасибо. В посылку положи что-нибудь тёплое, ладно?",
            DeclineLine = "Ничего, подождут ещё немного.",
            ReturnLine = "Ты отправил? Дошло?",
            ThankLine = "Спасибо. Теперь я знаю, что они меня ждут.",
        },
        PersonalQuestTheme.Rivalry => new Flavor
        {
            Title = "Вызов {npc}",
            Summary = "Помочь {npc} выиграть старое соперничество.",
            Description = "{npc} и его старый соперник снова спорят. На этот раз всё решит испытание.",
            Lore = "Соперник — это зеркало, которое не льстит.",
            PrimaryKind = QuestObjectiveKind.Race,
            PrimaryTarget = "rivalry-trial",
            PrimaryName = "Испытание",
            PrimaryDescription = "Пройти испытание",
            SecondaryKind = QuestObjectiveKind.Defend,
            SecondaryName = "Финальный спор",
            SecondaryDescription = "Выстоять в финальном споре",
            BaseCredits = 240,
            RelationDelta = 30,
            GiftId = "winner-token",
            RewardItemId = "winner-token",
            MediaHeadline = "Старое соперничество завершилось победой",
            DiaryEntry = "{npc} наконец-то выиграл спор. Кажется, он ждал этого годами.",
            MarkovEmotion = "cheerful",
            IntroLine = "{npc}: {player}, я не могу проиграть ему снова. Помоги пройти испытание!",
            AcceptLine = "Отлично! Трасса/спор — не важно, главное не сдаваться.",
            DeclineLine = "Эх. Ну, значит, не судьба.",
            ReturnLine = "Ну что, выиграл?",
            ThankLine = "Да! Наконец-то! Спасибо, напарник.",
        },
        _ => new Flavor
        {
            Title = "Личное поручение {npc}",
            Summary = "{npc} просит о личной услуге.",
            Description = "{npc} нуждается в помощи. Дело кажется простым, но всё не так однозначно.",
            Lore = "У каждого жителя есть история, которую не рассказывают на доске контрактов.",
            PrimaryKind = QuestObjectiveKind.Visit,
            PrimaryTarget = "personal-goal",
            PrimaryName = "Личное дело",
            PrimaryDescription = "Помочь {npc} с личным делом",
            BaseCredits = 200,
            RelationDelta = 25,
            GiftId = "personal-token",
            RewardItemId = "personal-token",
            MediaHeadline = "Житель благодарит пилота за помощь",
            DiaryEntry = "Я помог {npc} с личным делом.",
            MarkovEmotion = "warm",
            IntroLine = "{npc}: {player}, можно тебя на минутку? Есть личное дело.",
            AcceptLine = "Спасибо, что согласился. Начни с местных.",
            DeclineLine = "Ладно, не бери в голову.",
            ReturnLine = "Ну как, получилось?",
            ThankLine = "Спасибо! Ты настоящий друг.",
        },
    };

    private static PersonalQuestTheme NextTheme(PersonalQuestTheme previous)
    {
        return previous switch
        {
            PersonalQuestTheme.MissingPerson => PersonalQuestTheme.Rescue,
            PersonalQuestTheme.Debt => PersonalQuestTheme.Repair,
            PersonalQuestTheme.Dream => PersonalQuestTheme.Rumor,
            PersonalQuestTheme.Grudge => PersonalQuestTheme.Rivalry,
            PersonalQuestTheme.Gift => PersonalQuestTheme.Romance,
            PersonalQuestTheme.Romance => PersonalQuestTheme.Family,
            PersonalQuestTheme.Faith => PersonalQuestTheme.Homesick,
            PersonalQuestTheme.Family => PersonalQuestTheme.Gift,
            PersonalQuestTheme.Repair => PersonalQuestTheme.Recipe,
            PersonalQuestTheme.Recipe => PersonalQuestTheme.Gift,
            PersonalQuestTheme.Rumor => PersonalQuestTheme.Dream,
            PersonalQuestTheme.Rescue => PersonalQuestTheme.Family,
            PersonalQuestTheme.Homesick => PersonalQuestTheme.Family,
            PersonalQuestTheme.Rivalry => PersonalQuestTheme.Dream,
            _ => PersonalQuestTheme.Gift,
        };
    }

    private static QuestGenerationRequest ToGenerationRequest(PersonalQuestRequest request, int slot)
    {
        var generation = new QuestGenerationRequest
        {
            WorldSeed = request.WorldSeed,
            SiteSeed = request.NpcSeed,
            NpcSeed = request.NpcSeed,
            LocationId = request.LocationId,
            LocationName = request.LocationName,
            SiteKind = request.SiteKind,
            NpcName = request.NpcName,
            Archetype = request.Archetype,
            Faction = request.Faction,
            Culture = request.Culture,
            Faith = request.Faith,
            RaceIndex = request.RaceIndex,
            RaceName = request.RaceName,
            Level = request.Level,
            Reputation = request.Reputation,
            Relationship = request.Relationship,
            Mood = request.Mood,
            Traits = request.Traits?.Clone(),
            SimTime = request.SimTime,
            Season = QuestSeason.Spring,
        };
        if (request.CompletedIds is not null)
        {
            generation.CompletedIds.AddRange(request.CompletedIds);
        }

        if (request.Flags is not null)
        {
            generation.Flags.AddRange(request.Flags);
        }

        _ = slot;
        return generation;
    }

    private static PersonalQuestRequest CloneRequest(PersonalQuestRequest request)
    {
        var copy = new PersonalQuestRequest
        {
            WorldSeed = request.WorldSeed,
            NpcSeed = request.NpcSeed,
            NpcId = request.NpcId,
            NpcName = request.NpcName,
            Archetype = request.Archetype,
            Settlement = request.Settlement,
            Faction = request.Faction,
            Culture = request.Culture,
            Faith = request.Faith,
            RaceIndex = request.RaceIndex,
            RaceName = request.RaceName,
            LocationName = request.LocationName,
            LocationId = request.LocationId,
            SiteKind = request.SiteKind,
            Mood = request.Mood,
            MoodIntensity = request.MoodIntensity,
            Traits = request.Traits?.Clone() ?? new NpcTraits(),
            Level = request.Level,
            Reputation = request.Reputation,
            Relationship = request.Relationship,
            Slot = request.Slot,
            SimTime = request.SimTime,
            ThemeOverride = request.ThemeOverride,
        };
        if (request.CompletedIds is not null)
        {
            copy.CompletedIds.AddRange(request.CompletedIds);
        }

        if (request.Flags is not null)
        {
            copy.Flags.AddRange(request.Flags);
        }

        return copy;
    }

    private static ulong BuildKey(PersonalQuestRequest request)
    {
        ulong faction = request.Faction is { } f ? (ulong)(uint)(int)f : 0xFFUL;
        ulong key = SeedHelper.Combine(request.NpcSeed, request.NpcId);
        key = SeedHelper.Combine(key, (ulong)(uint)request.RaceIndex);
        key = SeedHelper.Combine(key, (ulong)(uint)(int)request.Archetype);
        key = SeedHelper.Combine(key, faction);
        key = SeedHelper.Combine(key, (ulong)(uint)(int)request.Culture);
        key = SeedHelper.Combine(key, (ulong)(uint)(int)request.Faith);
        return key;
    }

    private static long BuildEpoch(PersonalQuestRequest request, int stage)
    {
        long mood = ((long)(int)request.Mood * 131L) ^ (request.MoodIntensity * 17L);
        long trust = request.Relationship * 31L;
        return unchecked(((long)request.Level * 1_000_003L) ^ ((long)request.Reputation * 7_919L) ^ mood ^ trust ^ stage);
    }
}
