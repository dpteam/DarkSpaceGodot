using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Quests;

/// <summary>Запрос детерминированной генерации предложений заданий по сидам и условиям мира.</summary>
public sealed class QuestGenerationRequest
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Сид сайта/локации (станции, города, поселения, планеты).</summary>
    public ulong SiteSeed { get; set; }

    /// <summary>Сид NPC-заказчика (0 — нет конкретного NPC).</summary>
    public ulong NpcSeed { get; set; }

    /// <summary>Id локации/якоря.</summary>
    public string LocationId { get; set; } = string.Empty;

    /// <summary>Имя локации/станции/поселения.</summary>
    public string LocationName { get; set; } = string.Empty;

    /// <summary>Тип локации.</summary>
    public QuestLocationKind SiteKind { get; set; }

    /// <summary>Имя NPC-заказчика.</summary>
    public string NpcName { get; set; } = string.Empty;

    /// <summary>Архетип NPC-заказчика.</summary>
    public NpcArchetype? Archetype { get; set; }

    /// <summary>Фракция локации/заказчика.</summary>
    public FactionId? Faction { get; set; }

    /// <summary>Культура.</summary>
    public QuestCulture Culture { get; set; }

    /// <summary>Вера.</summary>
    public QuestFaith Faith { get; set; }

    /// <summary>Индекс расы (0+).</summary>
    public int RaceIndex { get; set; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Уровень/ранг игрока.</summary>
    public int Level { get; set; }

    /// <summary>Репутация у фракции.</summary>
    public int Reputation { get; set; }

    /// <summary>Отношение NPC к игроку 0..1000.</summary>
    public int Relationship { get; set; }

    /// <summary>Настроение NPC.</summary>
    public NpcMood Mood { get; set; }

    /// <summary>Черты NPC (может быть null).</summary>
    public NpcTraits? Traits { get; set; }

    /// <summary>Игровое время, с.</summary>
    public double SimTime { get; set; }

    /// <summary>Сезон/фаза года.</summary>
    public QuestSeason Season { get; set; }

    /// <summary>Выполненные id определений (уникальные не повторяются).</summary>
    public List<string> CompletedIds { get; set; } = new();

    /// <summary>Флаги мира/игрока.</summary>
    public List<string> Flags { get; set; } = new();

    /// <summary>Преобразует запрос в контекст проверки требований.</summary>
    /// <param name="slot">Слот выдачи.</param>
    public QuestContext ToContext(int slot = 0)
    {
        var context = new QuestContext
        {
            WorldSeed = WorldSeed,
            SiteSeed = SiteSeed,
            NpcSeed = NpcSeed,
            LocationId = LocationId,
            LocationName = LocationName,
            SiteKind = SiteKind,
            NpcName = NpcName,
            Archetype = Archetype,
            Faction = Faction,
            Culture = Culture,
            Faith = Faith,
            RaceIndex = RaceIndex,
            RaceName = RaceName,
            Level = Level,
            Reputation = Reputation,
            Relationship = Relationship,
            Mood = Mood,
            Traits = Traits?.Clone(),
            SimTime = SimTime,
            Season = Season,
            QuestSlot = slot,
        };
        if (CompletedIds is not null)
        {
            context.CompletedIds.AddRange(CompletedIds);
        }

        if (Flags is not null)
        {
            context.Flags.AddRange(Flags);
        }

        context.Normalize();
        return context;
    }

    /// <summary>Нормализует запрос (строки, перечисления, счётчики).</summary>
    public void Normalize()
    {
        LocationId = QuestMath.Text(LocationId, QuestLimits.MaxShortLength);
        LocationName = QuestMath.Text(LocationName, QuestLimits.MaxTitleLength);
        if (!Enum.IsDefined(typeof(QuestLocationKind), SiteKind))
        {
            SiteKind = QuestLocationKind.Any;
        }

        NpcName = QuestMath.Text(NpcName, QuestLimits.MaxShortLength);
        if (Archetype is { } archetype && !Enum.IsDefined(typeof(NpcArchetype), archetype))
        {
            Archetype = null;
        }

        if (Faction is { } faction && !Enum.IsDefined(typeof(FactionId), faction))
        {
            Faction = null;
        }

        if (!Enum.IsDefined(typeof(QuestCulture), Culture))
        {
            Culture = QuestCulture.Any;
        }

        if (!Enum.IsDefined(typeof(QuestFaith), Faith))
        {
            Faith = QuestFaith.Any;
        }

        RaceIndex = Math.Max(0, RaceIndex);
        RaceName = QuestMath.Text(RaceName, QuestLimits.MaxShortLength);
        Level = QuestMath.Clamp(Level, 0, 1000);
        Reputation = QuestMath.Clamp(Reputation, -1000, 1000);
        Relationship = QuestMath.Clamp(Relationship, 0, 1000);
        if (!Enum.IsDefined(typeof(NpcMood), Mood))
        {
            Mood = NpcMood.Calm;
        }

        SimTime = QuestMath.TimeOrZero(SimTime);
        if (!Enum.IsDefined(typeof(QuestSeason), Season))
        {
            Season = QuestSeason.Spring;
        }

        CompletedIds ??= new List<string>();
        Flags ??= new List<string>();
    }
}

/// <summary>
/// Детерминированный генератор заданий/активностей по <c>(worldSeed, siteSeed/npcSeed, race/faction/culture/faith,
/// level, reputation, questSlot)</c>.
/// </summary>
/// <remarks>
/// Каждый слот использует изолированный сид <see cref="QuestSeeds.For"/>, поэтому генерация слота 1
/// не зависит от того, сколько слотов запрошено и какие предложения уже приняты. Нет обращений к
/// системным часам, недетерминированному ГПСЧ, глобальным идентификаторам или строковым хешам платформы.
/// </remarks>
public static class QuestGenerator
{
    /// <summary>Максимальное число предложений за один вызов.</summary>
    public const int MaxOffers = 8;

    /// <summary>Число случайных/редких предложений (permille).</summary>
    public const int RarePermille = 60;

    /// <summary>Генерирует до <paramref name="count"/> предложений заданий для локации/NPC.</summary>
    /// <param name="request">Запрос генерации.</param>
    /// <param name="count">Число предложений (1..<see cref="MaxOffers"/>).</param>
    public static List<QuestOffer> GenerateOffers(QuestGenerationRequest request, int count = 3)
    {
        ArgumentNullException.ThrowIfNull(request);
        int total = Math.Clamp(count, 1, MaxOffers);
        var offers = new List<QuestOffer>(total);
        for (int slot = 0; slot < total; slot++)
        {
            QuestOffer? offer = GenerateOffer(request, slot);
            if (offer is not null)
            {
                offers.Add(offer);
            }
        }

        return offers;
    }

    /// <summary>Генерирует одно предложение для слота <paramref name="slot"/> (детерминированно).</summary>
    /// <param name="request">Запрос генерации.</param>
    /// <param name="slot">Слот/индекс предложения (0+).</param>
    public static QuestOffer? GenerateOffer(QuestGenerationRequest request, int slot)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (slot < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Слот не может быть отрицательным.");
        }

        request.Normalize();
        QuestContext context = request.ToContext(slot);
        ulong root = QuestSeeds.Root(request.WorldSeed);
        ulong key = BuildKey(request);
        long epoch = BuildEpoch(request);
        var eligible = new List<QuestDefinition>();
        IReadOnlyList<QuestDefinition> all = QuestCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            QuestDefinition definition = all[i];
            if (IsGenericOfferCandidate(definition, request) && definition.Requirements.IsSatisfiedBy(context))
            {
                eligible.Add(definition);
            }
        }

        if (eligible.Count == 0)
        {
            return null;
        }

        // Изолированный выбор типа по сиду слота, затем определения внутри типа.
        var types = new List<QuestType>();
        for (int i = 0; i < eligible.Count; i++)
        {
            QuestType type = eligible[i].Type;
            if (!types.Contains(type))
            {
                types.Add(type);
            }
        }

        ulong typeHash = QuestSeeds.For(root, QuestSeedPurpose.TypePick, key, epoch, slot);
        QuestType pickedType = types[QuestSeeds.Range(typeHash, 0, types.Count)];
        var ofType = new List<QuestDefinition>();
        for (int i = 0; i < eligible.Count; i++)
        {
            if (eligible[i].Type == pickedType)
            {
                ofType.Add(eligible[i]);
            }
        }

        if (ofType.Count == 0)
        {
            ofType = eligible;
        }

        ulong definitionHash = QuestSeeds.For(root, QuestSeedPurpose.DefinitionPick, key, epoch, slot);
        QuestDefinition selected = ofType[QuestSeeds.Range(definitionHash, 0, ofType.Count)];
        return BuildOffer(selected, request, context, slot, root, key, epoch, QuestSeedPurpose.OfferId);
    }

    /// <summary>Генерирует предложение динамической/сезонной активности.</summary>
    /// <param name="request">Запрос генерации.</param>
    /// <param name="activitySlot">Слот активности (изолированный сид).</param>
    public static QuestOffer? GenerateActivity(QuestGenerationRequest request, int activitySlot = 0)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (activitySlot < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activitySlot), activitySlot, "Слот не может быть отрицательным.");
        }

        request.Normalize();
        QuestContext context = request.ToContext(activitySlot);
        ulong root = QuestSeeds.Root(request.WorldSeed);
        ulong key = BuildKey(request);
        long epoch = BuildEpoch(request);
        var candidates = new List<QuestDefinition>();
        IReadOnlyList<QuestDefinition> all = QuestCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            QuestDefinition definition = all[i];
            if (definition.Kind is QuestKind.Activity or QuestKind.Seasonal
                && definition.Type is not (QuestType.Story or QuestType.PersonalNpc)
                && MatchesSeason(definition, request.Season)
                && definition.Requirements.IsSatisfiedBy(context)
                && AllowsRepeat(definition, request))
            {
                candidates.Add(definition);
            }
        }

        if (candidates.Count == 0)
        {
            for (int i = 0; i < all.Count; i++)
            {
                QuestDefinition definition = all[i];
                if (definition.Repeat is QuestRepeatMode.Repeatable or QuestRepeatMode.Seasonal
                    && definition.Type is not (QuestType.Story or QuestType.PersonalNpc)
                    && definition.Requirements.IsSatisfiedBy(context))
                {
                    candidates.Add(definition);
                }
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        QuestSeedPurpose purpose = request.Season == QuestSeason.Winter ? QuestSeedPurpose.SeasonalPick : QuestSeedPurpose.ActivityPick;
        ulong pickHash = QuestSeeds.For(root, purpose, key, epoch, activitySlot);
        QuestDefinition selected = candidates[QuestSeeds.Range(pickHash, 0, candidates.Count)];
        return BuildOffer(selected, request, context, activitySlot, root, key, epoch, QuestSeedPurpose.OfferId);
    }

    /// <summary>Генерирует предложение текущей главы сюжетной/побочной цепочки.</summary>
    /// <param name="request">Запрос генерации.</param>
    /// <param name="chainState">Состояние цепочки в журнале (null — первая глава).</param>
    /// <param name="chainId">Id цепочки.</param>
    public static QuestOffer? GenerateStoryOffer(QuestGenerationRequest request, QuestChainState? chainState, string chainId = "ark-echo")
    {
        ArgumentNullException.ThrowIfNull(request);
        QuestChainDefinition? chain = QuestChainCatalog.Get(chainId);
        if (chain is null || chain.Chapters.Count == 0)
        {
            return null;
        }

        request.Normalize();
        QuestContext context = request.ToContext(0);
        ulong root = QuestSeeds.Root(request.WorldSeed);
        ulong key = BuildKey(request);
        long epoch = BuildEpoch(request);
        QuestChapterDefinition? chapter = null;
        if (chainState is null)
        {
            chapter = chain.Chapters[0];
        }
        else if (chainState.Completed || chainState.CurrentChapterIds is null || chainState.CurrentChapterIds.Count == 0)
        {
            return null;
        }
        else
        {
            for (int i = 0; i < chainState.CurrentChapterIds.Count; i++)
            {
                QuestChapterDefinition? found = chain.FindChapter(chainState.CurrentChapterIds[i]);
                if (found is not null)
                {
                    chapter = found;
                    break;
                }
            }
        }

        if (chapter is null)
        {
            return null;
        }

        for (int i = 0; i < chapter.QuestIds.Count; i++)
        {
            QuestDefinition? definition = QuestCatalog.Get(chapter.QuestIds[i]);
            if (definition is null)
            {
                continue;
            }

            if (!AllowsRepeat(definition, request))
            {
                continue;
            }

            if (!definition.Requirements.IsSatisfiedBy(context))
            {
                continue;
            }

            return BuildOffer(definition, request, context, chapter.Index, root, key, epoch, QuestSeedPurpose.StoryPick);
        }

        return null;
    }

    /// <summary>Строит предложение из готового определения (общий детерминированный путь для генераторов).</summary>
    internal static QuestOffer BuildOffer(
        QuestDefinition source,
        QuestGenerationRequest request,
        QuestContext context,
        int slot,
        ulong root,
        ulong key,
        long epoch,
        QuestSeedPurpose idPurpose)
    {
        QuestDefinition definition = source.Clone();
        definition.Normalize();
        definition.Title = QuestMath.Text(QuestText.Format(definition.Title, context), QuestLimits.MaxTitleLength, definition.Title);
        definition.Summary = QuestMath.Text(QuestText.Format(definition.Summary, context), QuestLimits.MaxTextLength);
        definition.Description = QuestMath.Text(QuestText.Format(definition.Description, context), QuestLimits.MaxTextLength);
        definition.Lore = QuestMath.Text(QuestText.Format(definition.Lore, context), QuestLimits.MaxTextLength);
        for (int i = 0; i < definition.Objectives.Count; i++)
        {
            QuestObjectiveDefinition objective = definition.Objectives[i];
            objective.Description = QuestMath.Text(QuestText.Format(objective.Description, context), QuestLimits.MaxTextLength, objective.Description);
            objective.TargetName = QuestMath.Text(QuestText.Format(objective.TargetName, context), QuestLimits.MaxTitleLength, objective.TargetName);
        }

        if (string.IsNullOrEmpty(definition.IssuerLocation))
        {
            definition.IssuerLocation = context.LocationName;
        }

        if (string.IsNullOrEmpty(definition.IssuerNpcName))
        {
            definition.IssuerNpcName = context.NpcName;
        }

        if (definition.IssuerNpcId == 0UL)
        {
            definition.IssuerNpcId = request.NpcSeed;
        }

        if (definition.Marker is not null)
        {
            if (string.IsNullOrEmpty(definition.Marker.LocationId))
            {
                definition.Marker.LocationId = context.LocationId;
            }

            if (string.IsNullOrEmpty(definition.Marker.LocationName))
            {
                definition.Marker.LocationName = context.LocationName;
            }

            if (definition.Marker.LocationKind == QuestLocationKind.Any)
            {
                definition.Marker.LocationKind = context.SiteKind;
            }

            // Каждое выданное задание получает детерминированный локальный якорь для метки/стриминга.
            definition.Marker.HasLocalPosition = true;
            ulong anchor = QuestSeeds.For(root, QuestSeedPurpose.Anchor, key, epoch, slot);
            definition.Marker.LocalX = QuestSeeds.Range(anchor, -900, 901);
            definition.Marker.LocalY = QuestSeeds.Range(QuestSeeds.Mix(anchor ^ 0x1111UL), -40, 61);
            definition.Marker.LocalZ = QuestSeeds.Range(QuestSeeds.Mix(anchor ^ 0x2222UL), -900, 901);
        }

        // Срок масштабируется типом, сложностью и числом целей в одном месте (QuestDeadline),
        // а не остаётся авторским «120–900 с» из каталога.
        definition.DeadlineSeconds = QuestDeadline.Scale(definition);

        ulong idHash = QuestSeeds.For(root, idPurpose, key, epoch, slot);
        ulong rareHash = QuestSeeds.For(root, QuestSeedPurpose.Jitter, key, epoch, slot * 97 + 13);
        var offer = new QuestOffer
        {
            OfferId = "q-" + QuestSeeds.Mix(idHash).ToString("x16", CultureInfo.InvariantCulture),
            Slot = slot,
            Definition = definition,
            IssuerNpcId = request.NpcSeed,
            IssuerNpcName = request.NpcName,
            IssuerArchetype = request.Archetype,
            IssuerRaceName = request.RaceName,
            LocationName = request.LocationName,
            GeneratedAtSimTime = request.SimTime,
            Theme = definition.Theme,
            RequestLine = definition.IntroLine,
            AcceptLine = definition.AcceptLine,
            DeclineLine = definition.DeclineLine,
            ReturnLine = definition.ReturnLine,
            ThankLine = definition.ThankLine,
            IsRare = definition.IsRare || QuestSeeds.Permille(rareHash) < RarePermille,
            Hooks = definition.Hooks.Clone(),
        };
        offer.Normalize();
        return offer;
    }

    private static ulong BuildKey(QuestGenerationRequest request)
    {
        ulong faction = request.Faction is { } f ? (ulong)(uint)(int)f : 0xFFUL;
        ulong key = SeedHelper.Combine(request.SiteSeed, request.NpcSeed);
        key = SeedHelper.Combine(key, (ulong)(uint)request.RaceIndex);
        key = SeedHelper.Combine(key, faction);
        key = SeedHelper.Combine(key, (ulong)(uint)(int)request.Culture);
        key = SeedHelper.Combine(key, (ulong)(uint)(int)request.Faith);
        return key;
    }

    private static long BuildEpoch(QuestGenerationRequest request)
    {
        // Уровень, репутация и сезон влияют на выбор, но не зависят от реального времени.
        long reputation = request.Reputation;
        return unchecked(((long)request.Level * 1_000_003L) ^ (reputation * 7_919L) ^ ((long)(int)request.Season * 104_729L));
    }

    private static bool IsGenericOfferCandidate(QuestDefinition definition, QuestGenerationRequest request)
    {
        if (definition.Type is QuestType.Story or QuestType.PersonalNpc)
        {
            return false;
        }

        if (!MatchesSeason(definition, request.Season))
        {
            return false;
        }

        return AllowsRepeat(definition, request);
    }

    private static bool MatchesSeason(QuestDefinition definition, QuestSeason season)
    {
        if (definition.Kind != QuestKind.Seasonal && definition.Type != QuestType.Seasonal)
        {
            return true;
        }

        if (definition.Tags is null || definition.Tags.Count == 0)
        {
            return true;
        }

        string seasonTag = season switch
        {
            QuestSeason.Spring => "spring",
            QuestSeason.Summer => "summer",
            QuestSeason.Autumn => "autumn",
            QuestSeason.Winter => "winter",
            _ => string.Empty,
        };
        bool hasSeasonTag = false;
        for (int i = 0; i < definition.Tags.Count; i++)
        {
            string tag = definition.Tags[i];
            if (tag is "spring" or "summer" or "autumn" or "winter")
            {
                hasSeasonTag = true;
                if (string.Equals(tag, seasonTag, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return !hasSeasonTag;
    }

    private static bool AllowsRepeat(QuestDefinition definition, QuestGenerationRequest request)
    {
        if (definition.Repeat == QuestRepeatMode.Unique)
        {
            return !request.ToContext(0).IsCompleted(definition.Id);
        }

        if (request.CompletedIds is null)
        {
            return true;
        }

        // Повторяемые активности остаются доступными (кулдаун проверяет сервис/журнал),
        // но если повторяемое уже помечено выполненным и имеет кулдаун > 0 — генератор всё равно
        // может предложить новый слот: решение о кулдауне принимает QuestService по записи журнала.
        return true;
    }
}
