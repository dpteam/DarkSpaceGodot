using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.StationGen;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Параметры запроса генерации мега-станции.</summary>
public sealed class MegaStationRequest
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики (0..255).</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы (0..4095).</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс станции в системе (0..1023).</summary>
    public int StationIndex { get; init; }

    /// <summary>Необязательный строковый идентификатор станции (дополнительно смешивается с сидом).</summary>
    public string? StationId { get; init; }

    /// <summary>Явный тип станции из <see cref="StationCatalog"/>; <see langword="null"/> — выбор по сиду.</summary>
    public string? StationTypeId { get; init; }

    /// <summary>Явный тир масштаба; <see langword="null"/> — выбор по типу, теху и богатству.</summary>
    public MegaStationTier? Tier { get; init; }

    /// <summary>Явная фракция; <see langword="null"/> — выбор по типу и сиду.</summary>
    public FactionType? Faction { get; init; }

    /// <summary>Явный культурный уклад; <see langword="null"/> — выбор по типу, фракции и сиду.</summary>
    public SettlementCulture? Culture { get; init; }

    /// <summary>Явный уровень технологий 1..10; <see langword="null"/> — выбор по сиду.</summary>
    public int? TechLevel { get; init; }

    /// <summary>Явный уровень богатства 1..10; <see langword="null"/> — выбор по сиду.</summary>
    public int? Wealth { get; init; }

    /// <summary>Настройки генерации; <see langword="null"/> — <see cref="MegaStationConfig.Default"/>.</summary>
    public MegaStationConfig? Config { get; init; }
}

/// <summary>
/// Детерминированный генератор мега-станций: многоэтажные процедурные станции с обязательными
/// службами, петлевыми коридорами и тайнами.
/// </summary>
/// <remarks>
/// <para>
/// Масштаб задаётся тиром: от 4 палуб / 44 комнат до 20 палуб / 400 комнат. Крупные станции получают
/// дополнительные службы (инженерия, реактор, наука, сады, охрана, склады), атриумы/галереи/банкетные залы,
/// широкие улицы между рядами (авеню) и высокие потолки из каталога комнат.
/// </para>
/// <para>
/// Генерация полностью stateless и зависит только от <see cref="MegaStationRequest"/> (мировой сид,
/// индексы, необязательные переопределения типа/тира/фракции/культуры/теха/богатства/конфигурации).
/// Запрещённые API (системный ГПСЧ, часы реального времени, генерация идентификаторов, строковые хеши .NET)
/// не используются; строки форматируются через <see cref="CultureInfo.InvariantCulture"/>.
/// </para>
/// <para>
/// Порядок: выбор типа/тира/палуб → обязательные службы и профиль типа → добор комнат по темам палуб →
/// тайны и скрытые комнаты (включая редкий секретный этаж) → упаковка комнат по палубам (без пересечений) →
/// остовное дерево + кольцевые петли + вертикальные связи (лифты/лестницы/подъёмники) + тайные проходы →
/// имена, слоты, указатели, слухи, новости → план стриминга → самопроверка валидатором.
/// </para>
/// </remarks>
public static class MegaStationGenerator
{
    /// <summary>Эксклюзивная верхняя граница индекса станции в системе.</summary>
    public const int MaxStationIndexExclusive = 1024;

    /// <summary>Эксклюзивная верхняя граница индекса системы.</summary>
    public const int MaxSystemIndexExclusive = 4096;

    private const int KindCount = 64;
    private const int MaxDeckSlots = MegaStationConfig.MaxDecksSupported + 1;
    private const int Margin = 4;
    private const int MinStreet = MegaStationScale.MinCorridorWidthCells;
    private const int AvenueExtra = MegaStationScale.AvenueWidthCells - MegaStationScale.MinCorridorWidthCells;
    private const int AvenueEveryRows = 3;
    private const int MaxSignsPerDeck = 20;

    private static readonly MegaRoomKind[] AllKinds = BuildAllKinds();

    private static readonly (MegaRoomKind Kind, int Priority)[] HubZoneOrder =
    {
        (MegaRoomKind.Concourse, 0),
        (MegaRoomKind.Dock, 1),
        (MegaRoomKind.ContractOffice, 2),
        (MegaRoomKind.Bar, 3),
        (MegaRoomKind.Chapel, 4),
        (MegaRoomKind.CrewQuarters, 5),
    };

    /// <summary>
    /// Генерирует мега-станцию по мировому сиду и индексам (упрощённый вход).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0..255).</param>
    /// <param name="systemIndex">Индекс системы (0..4095).</param>
    /// <param name="stationIndex">Индекс станции в системе (0..1023).</param>
    /// <param name="config">Настройки; <see langword="null"/> — <see cref="MegaStationConfig.Default"/>.</param>
    /// <returns>Валидная детерминированная мега-станция.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Индексы вне диапазона или некорректные настройки.</exception>
    public static MegaStationPlan Generate(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int stationIndex = 0,
        MegaStationConfig? config = null)
        => Generate(new MegaStationRequest
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            StationIndex = stationIndex,
            Config = config,
        });

    /// <summary>
    /// Генерирует мега-станцию по полному запросу.
    /// </summary>
    /// <param name="request">Параметры генерации.</param>
    /// <returns>Валидная детерминированная мега-станция.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Индексы/переопределения/настройки вне допустимых пределов.</exception>
    /// <exception cref="ArgumentException">Неизвестный идентификатор типа станции.</exception>
    /// <exception cref="InvalidOperationException">Сгенерированный план не прошёл самопроверку.</exception>
    public static MegaStationPlan Generate(MegaStationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.GalaxyIndex < 0 || request.GalaxyIndex >= GalaxyGenerator.MaxGalaxyCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                request.GalaxyIndex,
                $"Индекс галактики должен быть в диапазоне 0–{GalaxyGenerator.MaxGalaxyCount - 1}.");
        }

        if (request.SystemIndex < 0 || request.SystemIndex >= MaxSystemIndexExclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                request.SystemIndex,
                $"Индекс системы должен быть в диапазоне 0–{MaxSystemIndexExclusive - 1}.");
        }

        if (request.StationIndex < 0 || request.StationIndex >= MaxStationIndexExclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                request.StationIndex,
                $"Индекс станции должен быть в диапазоне 0–{MaxStationIndexExclusive - 1}.");
        }

        MegaStationConfig cfg = request.Config ?? MegaStationConfig.Default;
        cfg.Validate();

        ulong root = MegaStationSeeds.Root(request.WorldSeed);
        ulong key = MegaStationSeeds.PackLocation(request.GalaxyIndex, request.SystemIndex);
        ulong stationSeed = MegaStationSeeds.For(
            root,
            MegaStationDomain.Layout,
            key,
            MegaStationSeeds.PurposeStationSeed,
            request.StationIndex);
        if (!string.IsNullOrEmpty(request.StationId))
        {
            stationSeed = SeedHelper.Combine(
                stationSeed,
                "megastation-station-id",
                SeedHelper.FromString(request.StationId));
        }

        StationTypeDefinition typeDef = ResolveStationType(request, root, key, stationSeed);

        var identityRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeIdentity, 0));
        FactionType faction = request.Faction ?? PickFaction(typeDef.Id, identityRandom);
        SettlementCulture culture = request.Culture ?? PickCulture(typeDef.Id, faction, identityRandom);
        int tech = Math.Clamp(request.TechLevel ?? identityRandom.NextInt(2, 10), 1, 10);
        int wealth = Math.Clamp(request.Wealth ?? identityRandom.NextInt(2, 10), 1, 10);
        (string religionId, string religionName) = PickReligion(typeDef.Id, faction, culture, identityRandom);

        var tierRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeTier, 0));
        MegaStationTier tier = request.Tier is { } explicitTier && Enum.IsDefined(typeof(MegaStationTier), explicitTier)
            ? explicitTier
            : PickTier(typeDef.SizeClass, tech, wealth, tierRandom);

        (int tierMinDecks, int tierMaxDecks, int tierMinRooms, int tierMaxRooms, int tierMinSecrets, int tierMaxSecrets) = TierBounds(tier);

        int minDecks = Math.Max(tierMinDecks, cfg.MinDecks);
        int maxDecks = Math.Min(tierMaxDecks, cfg.MaxDecks);
        if (minDecks > maxDecks)
        {
            minDecks = cfg.MinDecks;
            maxDecks = cfg.MaxDecks;
        }

        int deckCount = minDecks + tierRandom.NextInt(maxDecks - minDecks + 1);

        int secretMin = Math.Min(tierMinSecrets, cfg.MaxSecrets);
        int secretMax = Math.Min(tierMaxSecrets, cfg.MaxSecrets);
        if (secretMin > secretMax)
        {
            secretMin = secretMax = cfg.MaxSecrets;
        }

        int secretCount = secretMin + tierRandom.NextInt(secretMax - secretMin + 1);
        secretCount += typeDef.Id switch
        {
            "free_pirate" => 2,
            "order_monastery" => 1,
            "science_observatory" => 1,
            "resort_hotel" => 1,
            _ => 0,
        };
        secretCount = Math.Clamp(secretCount, 3, cfg.MaxSecrets);

        int rolledRooms = tierMinRooms + tierRandom.NextInt(tierMaxRooms - tierMinRooms + 1);
        int bonusPercent = ((int)typeDef.SizeClass * 4) + (wealth >= 7 ? 5 : 0) + (tech >= 7 ? 5 : 0);
        rolledRooms = rolledRooms * (100 + bonusPercent) / 100;
        int minNormal = Math.Max(1, cfg.MinRooms - secretCount);
        int maxNormal = Math.Max(minNormal, cfg.MaxRooms - secretCount);
        int normalTarget = Math.Clamp(rolledRooms, minNormal, maxNormal);

        var roomRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeRooms, 0));
        var connectionRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeConnections, 0));
        var layoutRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeLayout, 0));
        var namingRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Naming, stationSeed, MegaStationSeeds.PurposeName, 0));
        var slotsRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeSlots, 0));
        var secretRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Secrets, stationSeed, 1, 0));
        var feedRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Feed, stationSeed, 1, 0));

        // ---- Тексты станции ----
        string toponym = MegaStationText.Toponyms[namingRandom.NextInt(MegaStationText.Toponyms.Length)];
        string namePattern = typeDef.NamePatterns[namingRandom.NextInt(typeDef.NamePatterns.Count)];
        string stationName = string.Format(CultureInfo.InvariantCulture, namePattern, toponym);
        string registryCode = string.Format(
            CultureInfo.InvariantCulture,
            "{0}-{1}",
            MegaStationText.RegistryLetters[namingRandom.NextInt(MegaStationText.RegistryLetters.Length)],
            namingRandom.NextInt(100, 1000));
        string description = string.Format(
            CultureInfo.InvariantCulture,
            "{0} {1} Верования: {2}.",
            typeDef.Descriptions[namingRandom.NextInt(typeDef.Descriptions.Count)],
            TierDescription(tier),
            religionName);

        // ---- Темы палуб ----
        var deckThemes = new List<StationDeckTheme> { StationDeckTheme.Ground };
        var deckIsSecret = new List<bool> { false };
        if (deckCount >= 3)
        {
            var shuffledThemes = new List<StationDeckTheme>(MegaStationText.MiddleThemes);
            var themeRandom = new DeterministicRandom(MegaStationSeeds.For(
                root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeLayout, 1));
            for (int i = shuffledThemes.Count - 1; i > 0; i--)
            {
                int j = themeRandom.NextInt(i + 1);
                (shuffledThemes[i], shuffledThemes[j]) = (shuffledThemes[j], shuffledThemes[i]);
            }

            for (int d = 1; d < deckCount - 1; d++)
            {
                deckThemes.Add(shuffledThemes[(d - 1) % shuffledThemes.Count]);
                deckIsSecret.Add(false);
            }

            deckThemes.Add(TopThemeFor(typeDef.Id));
            deckIsSecret.Add(false);
        }
        else
        {
            while (deckThemes.Count < deckCount)
            {
                deckThemes.Add(StationDeckTheme.Commercial);
                deckIsSecret.Add(false);
            }
        }

        int normalDeckCount = deckThemes.Count;

        // ---- Черновики комнат ----
        var drafts = new List<RoomDraft>(256);
        var kindCounts = new int[KindCount];
        var deckCounts = new int[MaxDeckSlots];

        foreach (StationServiceKind service in MegaStationCatalog.MandatoryServices)
        {
            MegaRoomKind kind = MegaStationCatalog.MandatoryServiceRooms[service];
            int deck = MandatoryDeckFor(kind, normalDeckCount, roomRandom);
            AddDraft(drafts, kindCounts, deckCounts, kind, deck, false);
        }

        MegaStationProfile? profile = MegaStationCatalog.FindProfile(typeDef.Id);
        if (profile is not null)
        {
            for (int i = 0; i < profile.RequiredRooms.Count; i++)
            {
                MegaRequiredRoom required = profile.RequiredRooms[i];
                int guard = 0;
                while (kindCounts[(int)required.Kind] < required.Count && guard++ < 32)
                {
                    int deck = AssignDeckFor(required.Kind, normalDeckCount, deckThemes, roomRandom);
                    AddDraft(drafts, kindCounts, deckCounts, required.Kind, deck, false);
                }
            }
        }

        // Дополнительные службы и крупные залы по тиру: «больше служб, шире и вместительнее».
        AddGuaranteedRooms(
            drafts,
            kindCounts,
            deckCounts,
            MegaStationCatalog.ExtraServiceRooms(tier, typeDef.Id),
            normalDeckCount,
            deckThemes,
            roomRandom);
        AddGuaranteedRooms(
            drafts,
            kindCounts,
            deckCounts,
            MegaStationCatalog.HallRooms(tier, typeDef.Id),
            normalDeckCount,
            deckThemes,
            roomRandom);

        while (kindCounts[(int)MegaRoomKind.CrewQuarters] < 1)
        {
            int deck = AssignDeckFor(MegaRoomKind.CrewQuarters, normalDeckCount, deckThemes, roomRandom);
            AddDraft(drafts, kindCounts, deckCounts, MegaRoomKind.CrewQuarters, deck, false);
        }

        for (int d = 1; d < normalDeckCount; d++)
        {
            AddDraft(drafts, kindCounts, deckCounts, MegaRoomKind.TransitHub, d, false);
        }

        int fillGuard = 0;
        while (drafts.Count < normalTarget && fillGuard++ < 1000)
        {
            int deck = ChooseDeckToFill(deckCounts, normalDeckCount, roomRandom);
            if (deck < 0)
            {
                break;
            }

            int kindIndex = PickFillKind(typeDef.Id, deck, deckThemes[deck], kindCounts, roomRandom);
            if (kindIndex >= 0)
            {
                AddDraft(drafts, kindCounts, deckCounts, (MegaRoomKind)kindIndex, deck, false);
                continue;
            }

            bool added = false;
            for (int offset = 1; offset < normalDeckCount && !added; offset++)
            {
                int alternativeDeck = (deck + offset) % normalDeckCount;
                if (deckCounts[alternativeDeck] >= MegaStationConfig.MaxRoomsPerDeck)
                {
                    continue;
                }

                int alternativeKind = PickFillKind(typeDef.Id, alternativeDeck, deckThemes[alternativeDeck], kindCounts, roomRandom);
                if (alternativeKind >= 0)
                {
                    AddDraft(drafts, kindCounts, deckCounts, (MegaRoomKind)alternativeKind, alternativeDeck, false);
                    added = true;
                }
            }

            if (!added)
            {
                break;
            }
        }

        // ---- Тайны и скрытые комнаты ----
        var normalByDeck = BuildNormalByDeck(drafts, normalDeckCount);
        var secretDrafts = new List<SecretDraft>(secretCount);
        int hiddenRoomCount = 0;
        bool secretDeckCreated = false;

        for (int s = 0; s < secretCount; s++)
        {
            bool canSecretDeck = tier >= MegaStationTier.Grand
                && !secretDeckCreated
                && normalDeckCount < cfg.MaxDecks
                && normalDeckCount < MegaStationText.DeckCodes.Length;
            StationSecretKind secretKind = PickSecretKind(
                secretRandom, canSecretDeck, typeDef.Id, faction, culture);

            if (secretKind == StationSecretKind.SecretDeck)
            {
                int hostDeck = normalDeckCount - 1;
                RoomDraft? host = PickHostDraft(normalByDeck[hostDeck], secretRandom);
                if (host is not null)
                {
                    int roomCount = 1 + secretRandom.NextInt(2);
                    int affordable = 0;
                    for (int k = 0; k < roomCount; k++)
                    {
                        if (drafts.Count + 1 <= cfg.MaxRooms || drafts.Count < cfg.MinRooms)
                        {
                            affordable++;
                        }
                    }

                    if (affordable > 0)
                    {
                        int hiddenDeckIndex = normalDeckCount;
                        deckThemes.Add(StationDeckTheme.Technical);
                        deckIsSecret.Add(true);
                        deckCount = deckThemes.Count;
                        var secretDeckDrafts = new List<RoomDraft>();
                        for (int k = 0; k < affordable; k++)
                        {
                            MegaRoomKind hiddenKind = k == 0
                                ? MegaRoomKind.HiddenLounge
                                : PickSecretDeckRoomKind(secretRandom);
                            var draft = new RoomDraft
                            {
                                Kind = hiddenKind,
                                Deck = hiddenDeckIndex,
                                IsSecret = true,
                            };
                            drafts.Add(draft);
                            hiddenRoomCount++;
                            deckCounts[hiddenDeckIndex]++;
                            secretDeckDrafts.Add(draft);
                        }

                        secretDrafts.Add(new SecretDraft
                        {
                            Id = s,
                            Kind = StationSecretKind.SecretDeck,
                            Host = host,
                            IsSecretDeck = true,
                            SecretDeckRooms = secretDeckDrafts,
                        });
                        secretDeckCreated = true;
                        continue;
                    }
                }

                // Секретный этаж не помещается в бюджет — заменяем на тайный лифт на месте.
                secretKind = StationSecretKind.HiddenLift;
            }

            int deckForSecret = -1;
            for (int attempt = 0; attempt < normalDeckCount; attempt++)
            {
                int candidateDeck = secretRandom.NextInt(normalDeckCount);
                if (CountDraftsOnDeck(drafts, candidateDeck) < MegaStationConfig.MaxRoomsPerDeck - 1)
                {
                    deckForSecret = candidateDeck;
                    break;
                }
            }

            if (deckForSecret < 0)
            {
                deckForSecret = secretRandom.NextInt(normalDeckCount);
            }

            RoomDraft? hostDraft = PickHostDraft(normalByDeck[deckForSecret], secretRandom);
            if (hostDraft is null)
            {
                hostDraft = FirstNormalDraft(drafts);
            }

            if (hostDraft is null)
            {
                continue;
            }

            bool wantsHidden = SecretHasHiddenRoom(secretKind, secretRandom, out MegaRoomKind hiddenRoomKind);
            RoomDraft? hiddenDraft = null;
            if (wantsHidden)
            {
                bool affordable = (drafts.Count + 1 <= cfg.MaxRooms || drafts.Count < cfg.MinRooms)
                    && CountDraftsOnDeck(drafts, hostDraft.Deck) < MegaStationConfig.MaxRoomsPerDeck;
                if (affordable)
                {
                    hiddenDraft = new RoomDraft
                    {
                        Kind = hiddenRoomKind,
                        Deck = hostDraft.Deck,
                        IsSecret = true,
                        Host = hostDraft,
                    };
                    drafts.Add(hiddenDraft);
                    hiddenRoomCount++;
                    deckCounts[hostDraft.Deck]++;
                }
            }

            secretDrafts.Add(new SecretDraft
            {
                Id = s,
                Kind = secretKind,
                Host = hostDraft,
                HiddenRoom = hiddenDraft,
            });
        }

        // Добор обычных комнат, если после тайн не хватает до минимума комнат станции.
        int topUpGuard = 0;
        while (drafts.Count < cfg.MinRooms && topUpGuard++ < 1000)
        {
            int deck = ChooseDeckToFill(deckCounts, normalDeckCount, roomRandom);
            if (deck < 0)
            {
                break;
            }

            int kindIndex = PickFillKind(typeDef.Id, deck, deckThemes[deck], kindCounts, roomRandom);
            if (kindIndex >= 0)
            {
                AddDraft(drafts, kindCounts, deckCounts, (MegaRoomKind)kindIndex, deck, false);
                normalByDeck[deck].Add(drafts[^1]);
                continue;
            }

            bool added = false;
            for (int offset = 1; offset < normalDeckCount && !added; offset++)
            {
                int alternativeDeck = (deck + offset) % normalDeckCount;
                if (deckCounts[alternativeDeck] >= MegaStationConfig.MaxRoomsPerDeck)
                {
                    continue;
                }

                int alternativeKind = PickFillKind(typeDef.Id, alternativeDeck, deckThemes[alternativeDeck], kindCounts, roomRandom);
                if (alternativeKind >= 0)
                {
                    AddDraft(drafts, kindCounts, deckCounts, (MegaRoomKind)alternativeKind, alternativeDeck, false);
                    normalByDeck[alternativeDeck].Add(drafts[^1]);
                    added = true;
                }
            }

            if (!added)
            {
                break;
            }
        }

        deckCount = deckThemes.Count;

        // ---- Раскладка по палубам: нормальные комнаты, затем скрытые ----
        var perDeck = new List<RoomDraft>[deckCount];
        for (int d = 0; d < deckCount; d++)
        {
            perDeck[d] = new List<RoomDraft>();
        }

        for (int i = 0; i < drafts.Count; i++)
        {
            RoomDraft draft = drafts[i];
            if (!draft.IsSecret)
            {
                perDeck[draft.Deck].Add(draft);
            }
        }

        for (int i = 0; i < drafts.Count; i++)
        {
            RoomDraft draft = drafts[i];
            if (draft.IsSecret)
            {
                perDeck[draft.Deck].Add(draft);
            }
        }

        int nextRoomId = 0;
        var deckGridWidth = new int[deckCount];
        var deckGridDepth = new int[deckCount];
        for (int d = 0; d < deckCount; d++)
        {
            for (int i = 0; i < perDeck[d].Count; i++)
            {
                perDeck[d][i].RoomId = nextRoomId++;
            }

            LayoutDeck(perDeck[d], layoutRandom, out int gridWidth, out int gridDepth);
            deckGridWidth[d] = gridWidth;
            deckGridDepth[d] = gridDepth;
        }

        // ---- Комнаты, слоты, имена ----
        var rooms = new StationRoom[nextRoomId];
        var hubAssigned = new HashSet<MegaRoomKind>();
        var deckRoomIds = new List<int>[deckCount];
        for (int d = 0; d < deckCount; d++)
        {
            deckRoomIds[d] = new List<int>(perDeck[d].Count);
            string deckCode = MegaStationText.DeckCodes[d];
            for (int seq = 0; seq < perDeck[d].Count; seq++)
            {
                RoomDraft draft = perDeck[d][seq];
                MegaRoomDefinition def = MegaStationCatalog.GetRoom(draft.Kind);
                string callsign = MegaStationText.Callsigns[namingRandom.NextInt(MegaStationText.Callsigns.Length)];
                string pattern = def.SignPatterns[namingRandom.NextInt(def.SignPatterns.Count)];
                string roomName = string.Format(CultureInfo.InvariantCulture, pattern, callsign);
                string code = string.Format(CultureInfo.InvariantCulture, "{0}-{1:00}", deckCode, seq + 1);

                var slots = new List<StationSlot>(def.Slots.Count);
                for (int s = 0; s < def.Slots.Count; s++)
                {
                    MegaSlotSpec spec = def.Slots[s];
                    bool included = spec.ChanceBasisPoints >= 10000
                        || (spec.ChanceBasisPoints > 0 && slotsRandom.NextInt(10000) < spec.ChanceBasisPoints);
                    if (!included)
                    {
                        continue;
                    }

                    slots.Add(new StationSlot(
                        slots.Count,
                        spec.Kind,
                        spec.Label,
                        spec.IsInteractable,
                        spec.HubInteractableId));
                }

                string hubRoomId = string.Empty;
                bool isHubAnchor = false;
                if (!draft.IsSecret && HubZoneFor(draft.Kind, out string zone) && hubAssigned.Add(draft.Kind))
                {
                    hubRoomId = zone;
                    isHubAnchor = true;
                }

                IReadOnlyList<StationServiceKind> services = def.Service.HasValue
                    ? new[] { def.Service.Value }
                    : Array.Empty<StationServiceKind>();

                var room = new StationRoom
                {
                    Id = draft.RoomId,
                    Kind = draft.Kind,
                    TypeId = def.Id,
                    DeckIndex = d,
                    Name = roomName,
                    SignText = roomName,
                    Code = code,
                    Description = def.Description,
                    X = draft.X,
                    Y = draft.Y,
                    Width = draft.Width,
                    Depth = draft.Depth,
                    SizeWeight = def.SizeWeight,
                    Service = def.Service,
                    Services = services,
                    Slots = slots,
                    IsSecret = draft.IsSecret,
                    IsHubAnchor = isHubAnchor,
                    HubRoomId = hubRoomId,
                    IconKey = def.IconKey,
                    AmbientSoundId = def.AmbientSoundId,
                    LightColorHex = def.LightColorHex,
                    LightLevelPercent = def.LightLevelPercent,
                    CeilingMeters = MegaStationCatalog.CeilingMetersFor(def),
                };
                rooms[room.Id] = room;
                draft.Built = room;
                deckRoomIds[d].Add(room.Id);
            }
        }

        // ---- Палубы ----
        var decks = new List<StationDeck>(deckCount);
        for (int d = 0; d < deckCount; d++)
        {
            StationDeckTheme theme = deckThemes[d];
            bool secretDeck = deckIsSecret[d];
            string[] themeNames = MegaStationText.DeckNames[(int)theme];
            string deckName = secretDeck
                ? MegaStationText.SecretDeckNames[namingRandom.NextInt(MegaStationText.SecretDeckNames.Length)]
                : themeNames[namingRandom.NextInt(themeNames.Length)];
            string deckDescription = secretDeck
                ? "Яруса нет на официальных схемах; сюда ведёт только служебный лифт."
                : MegaStationText.DeckDescriptions[(int)theme];
            decks.Add(new StationDeck
            {
                Index = d,
                Code = MegaStationText.DeckCodes[d],
                Name = deckName,
                Theme = theme,
                Description = deckDescription,
                GridWidth = deckGridWidth[d],
                GridDepth = deckGridDepth[d],
                IsSecret = secretDeck,
                CeilingMeters = DeckCeiling(deckRoomIds[d], rooms),
                RoomIds = deckRoomIds[d],
            });
        }

        // ---- Связи ----
        var connections = new List<StationConnection>(rooms.Length * 2);
        var edgePairs = new HashSet<ulong>();
        var entryDraft = FindFirstDraftByKind(perDeck[0], MegaRoomKind.Dock) ?? FirstNormalDraft(drafts);
        int entryRoomId = entryDraft?.RoomId ?? 0;

        for (int d = 0; d < deckCount; d++)
        {
            if (deckIsSecret[d])
            {
                continue;
            }

            BuildDeckConnections(
                d,
                perDeck[d],
                rooms,
                connections,
                edgePairs,
                entryRoomId,
                connectionRandom);
        }

        // Вертикальные связи между обычными палубами.
        for (int d = 0; d < normalDeckCount - 1; d++)
        {
            RoomDraft? hubA = FindDeckHubDraft(perDeck[d], d, entryRoomId);
            RoomDraft? hubB = FindDeckHubDraft(perDeck[d + 1], d + 1, entryRoomId);
            if (hubA is null || hubB is null)
            {
                continue;
            }

            AddConnection(
                connections,
                edgePairs,
                rooms,
                hubA.RoomId,
                hubB.RoomId,
                StationConnectionKind.Elevator,
                false,
                false,
                "Лифт");

            if (connectionRandom.NextInt(100) < 55)
            {
                RoomDraft? extraA = PickRandomNormalDraft(perDeck[d], connectionRandom, hubA.RoomId);
                RoomDraft? extraB = PickRandomNormalDraft(perDeck[d + 1], connectionRandom, hubB.RoomId);
                if (extraA is not null && extraB is not null)
                {
                    bool cargo = extraA.Kind is MegaRoomKind.CargoHold or MegaRoomKind.StorageVault
                        || extraB.Kind is MegaRoomKind.CargoHold or MegaRoomKind.StorageVault;
                    StationConnectionKind verticalKind = cargo
                        ? StationConnectionKind.CargoLift
                        : StationConnectionKind.Stairwell;
                    AddConnection(
                        connections,
                        edgePairs,
                        rooms,
                        extraA.RoomId,
                        extraB.RoomId,
                        verticalKind,
                        true,
                        false,
                        cargo ? "Грузовой подъёмник" : "Лестница");
                }
            }
        }

        // Тайные связи.
        for (int i = 0; i < secretDrafts.Count; i++)
        {
            SecretDraft sd = secretDrafts[i];
            if (sd.IsSecretDeck)
            {
                int hostId = sd.Host.RoomId;
                int firstId = sd.SecretDeckRooms[0].RoomId;
                sd.ConnectionId = AddConnection(
                    connections,
                    edgePairs,
                    rooms,
                    hostId,
                    firstId,
                    StationConnectionKind.Elevator,
                    false,
                    true,
                    "Служебный лифт");
                for (int k = 1; k < sd.SecretDeckRooms.Count; k++)
                {
                    int previousId = sd.SecretDeckRooms[k - 1].RoomId;
                    int currentId = sd.SecretDeckRooms[k].RoomId;
                    StationConnectionKind kind = SecretHorizontalKind(rooms[previousId], rooms[currentId], connectionRandom);
                    AddConnection(connections, edgePairs, rooms, previousId, currentId, kind, false, true, SecretConnectionLabel(kind));
                }

                if (sd.SecretDeckRooms.Count >= 2)
                {
                    int first = sd.SecretDeckRooms[0].RoomId;
                    int last = sd.SecretDeckRooms[^1].RoomId;
                    if (connectionRandom.NextInt(100) < 40)
                    {
                        AddConnection(
                            connections,
                            edgePairs,
                            rooms,
                            first,
                            last,
                            StationConnectionKind.SecretPassage,
                            true,
                            true,
                            "Тайный проход");
                    }
                }

                continue;
            }

            if (sd.HiddenRoom is null)
            {
                sd.ConnectionId = -1;
                continue;
            }

            int hostRoomId = sd.Host.RoomId;
            int hiddenRoomId = sd.HiddenRoom.RoomId;
            StationConnectionKind secretKind = sd.Kind == StationSecretKind.VentMaze
                || sd.HiddenRoom.Kind == MegaRoomKind.VentChamber
                ? StationConnectionKind.VentShaft
                : StationConnectionKind.SecretPassage;
            sd.ConnectionId = AddConnection(
                connections,
                edgePairs,
                rooms,
                hostRoomId,
                hiddenRoomId,
                secretKind,
                false,
                true,
                SecretConnectionLabel(secretKind));

            if (connectionRandom.NextInt(100) < 38)
            {
                RoomDraft? second = PickRandomNormalDraft(perDeck[sd.Host.Deck], connectionRandom, hostRoomId, includeSecrets: false);
                if (second is not null)
                {
                    AddConnection(
                        connections,
                        edgePairs,
                        rooms,
                        hiddenRoomId,
                        second.RoomId,
                        StationConnectionKind.SecretPassage,
                        true,
                        true,
                        "Тайный проход");
                }
            }
        }

        // ---- Тайны ----
        var secrets = new List<StationSecret>(secretDrafts.Count);
        for (int i = 0; i < secretDrafts.Count; i++)
        {
            SecretDraft sd = secretDrafts[i];
            StationRoom host = rooms[sd.Host.RoomId];
            StationRoom secretRoom;
            int deckIndex;
            int roomId;
            int entranceRoomId = host.Id;
            int connectionId = sd.ConnectionId;
            if (sd.IsSecretDeck)
            {
                secretRoom = rooms[sd.SecretDeckRooms[0].RoomId];
                roomId = secretRoom.Id;
                deckIndex = secretRoom.DeckIndex;
            }
            else if (sd.HiddenRoom is not null)
            {
                secretRoom = rooms[sd.HiddenRoom.RoomId];
                roomId = secretRoom.Id;
                deckIndex = secretRoom.DeckIndex;
            }
            else
            {
                secretRoom = host;
                roomId = host.Id;
                deckIndex = host.DeckIndex;
            }

            secrets.Add(BuildSecret(
                i,
                sd.Kind,
                host,
                secretRoom,
                entranceRoomId,
                roomId,
                deckIndex,
                connectionId,
                sd.HiddenRoom is not null || sd.IsSecretDeck,
                secretRandom,
                tier,
                faction));
        }

        // ---- Указатели ----
        var signs = BuildSigns(decks, roomId => rooms[roomId], entryRoomId);

        // ---- Слухи ----
        var rumors = BuildRumors(secrets, rooms, entryRoomId, feedRandom);

        // ---- Новости ----
        var news = BuildNews(stationName, rooms, entryRoomId, feedRandom);

        // ---- Население ----
        var traitRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, stationSeed, MegaStationSeeds.PurposeIdentity, 1));
        int basePopulation = typeDef.PopulationMin + traitRandom.NextInt(typeDef.PopulationMax - typeDef.PopulationMin + 1);
        long scaledPopulation = (long)basePopulation * (100 + ((int)tier * 45) + (wealth * 4)) / 100;
        int population = (int)Math.Clamp(scaledPopulation, 1L, MegaStationConfig.MaxPopulationSupported);

        var streaming = MegaStationStreamingBuilder.Build(
            rooms,
            connections,
            decks,
            entryRoomId,
            cfg.Quality);

        var plan = new MegaStationPlan
        {
            WorldSeed = request.WorldSeed,
            GalaxyIndex = request.GalaxyIndex,
            SystemIndex = request.SystemIndex,
            StationIndex = request.StationIndex,
            StationSeed = stationSeed,
            StationTypeId = typeDef.Id,
            StationTypeName = typeDef.DisplayName,
            Tier = tier,
            SizeClass = typeDef.SizeClass,
            Faction = faction,
            Culture = culture,
            ReligionId = religionId,
            ReligionName = religionName,
            TechLevel = tech,
            Wealth = wealth,
            Name = stationName,
            RegistryCode = registryCode,
            Description = description,
            Population = population,
            CellSizeMeters = MegaStationScale.DefaultCellSizeMeters,
            DeckHeightMeters = MegaStationScale.DefaultDeckHeightMeters,
            Decks = decks,
            Rooms = rooms,
            Connections = connections,
            Secrets = secrets,
            Signs = signs,
            Rumors = rumors,
            News = news,
            EntryRoomId = entryRoomId,
            Streaming = streaming,
        };

        MegaStationValidationResult validation = MegaStationValidator.Validate(plan);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                "Сгенерированная мега-станция не прошла валидацию: " + string.Join("; ", validation.Errors));
        }

        return plan;
    }

    private sealed class RoomDraft
    {
        public MegaRoomKind Kind;
        public int Deck;
        public bool IsSecret;
        public int RoomId = -1;
        public int X;
        public int Y;
        public int Width;
        public int Depth;
        public RoomDraft? Host;
        public StationRoom? Built;
    }

    private sealed class SecretDraft
    {
        public int Id;
        public StationSecretKind Kind;
        public RoomDraft Host = null!;
        public RoomDraft? HiddenRoom;
        public bool IsSecretDeck;
        public List<RoomDraft> SecretDeckRooms = new();
        public int ConnectionId = -1;
    }

    private static MegaRoomKind[] BuildAllKinds()
    {
        Array values = Enum.GetValues(typeof(MegaRoomKind));
        var kinds = new MegaRoomKind[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            kinds[i] = (MegaRoomKind)values.GetValue(i)!;
        }

        return kinds;
    }

    private static StationTypeDefinition ResolveStationType(
        MegaStationRequest request,
        ulong root,
        ulong key,
        ulong stationSeed)
    {
        if (!string.IsNullOrEmpty(request.StationTypeId))
        {
            StationTypeDefinition? explicitType = StationCatalog.FindStationType(request.StationTypeId);
            if (explicitType is null)
            {
                throw new ArgumentException($"Неизвестный тип станции: {request.StationTypeId}.", nameof(request));
            }

            return explicitType;
        }

        var typeRandom = new DeterministicRandom(MegaStationSeeds.For(
            root, MegaStationDomain.Layout, key, MegaStationSeeds.PurposeTypePick, request.StationIndex));
        int totalWeight = 0;
        for (int i = 0; i < StationCatalog.StationTypes.Count; i++)
        {
            totalWeight += Math.Max(0, StationCatalog.StationTypes[i].SelectionWeight);
        }

        int roll = typeRandom.NextInt(totalWeight);
        for (int i = 0; i < StationCatalog.StationTypes.Count; i++)
        {
            StationTypeDefinition candidate = StationCatalog.StationTypes[i];
            int weight = Math.Max(0, candidate.SelectionWeight);
            if (roll < weight)
            {
                return candidate;
            }

            roll -= weight;
        }

        _ = stationSeed;
        return StationCatalog.StationTypes[0];
    }

    private static FactionType PickFaction(string stationTypeId, DeterministicRandom random)
    {
        (FactionType Faction, int Weight)[] weights = stationTypeId switch
        {
            "order_monastery" => new[] { (FactionType.OrderOfKeepers, 80), (FactionType.FreeClans, 10), (FactionType.EmpireOfDawn, 10) },
            "free_pirate" => new[] { (FactionType.FreeClans, 50), (FactionType.VoidSyndicate, 40), (FactionType.EmpireOfDawn, 10) },
            "naval_police" => new[] { (FactionType.EmpireOfDawn, 65), (FactionType.OrderOfKeepers, 20), (FactionType.FreeClans, 10), (FactionType.VoidSyndicate, 5) },
            "coriolis_trade" => new[] { (FactionType.FreeClans, 40), (FactionType.VoidSyndicate, 30), (FactionType.EmpireOfDawn, 20), (FactionType.OrderOfKeepers, 10) },
            "science_observatory" => new[] { (FactionType.OrderOfKeepers, 35), (FactionType.EmpireOfDawn, 30), (FactionType.FreeClans, 25), (FactionType.VoidSyndicate, 10) },
            "orbital_industrial" => new[] { (FactionType.FreeClans, 40), (FactionType.EmpireOfDawn, 35), (FactionType.OrderOfKeepers, 15), (FactionType.VoidSyndicate, 10) },
            "asteroid_mining" => new[] { (FactionType.FreeClans, 45), (FactionType.EmpireOfDawn, 30), (FactionType.VoidSyndicate, 15), (FactionType.OrderOfKeepers, 10) },
            "hydroponic_agri" => new[] { (FactionType.FreeClans, 55), (FactionType.EmpireOfDawn, 25), (FactionType.OrderOfKeepers, 20) },
            "resort_hotel" => new[] { (FactionType.FreeClans, 45), (FactionType.VoidSyndicate, 25), (FactionType.EmpireOfDawn, 30) },
            _ => new[] { (FactionType.FreeClans, 40), (FactionType.EmpireOfDawn, 30), (FactionType.VoidSyndicate, 15), (FactionType.OrderOfKeepers, 15) },
        };

        return PickWeighted(weights, random);
    }

    private static SettlementCulture PickCulture(string stationTypeId, FactionType faction, DeterministicRandom random)
    {
        SettlementCulture[] options = stationTypeId switch
        {
            "order_monastery" => new[] { SettlementCulture.Theocracy, SettlementCulture.Theocracy, SettlementCulture.Guild, SettlementCulture.Collective },
            "naval_police" => new[] { SettlementCulture.Caste, SettlementCulture.Corporate, SettlementCulture.Theocracy, SettlementCulture.Caste },
            "resort_hotel" => new[] { SettlementCulture.Corporate, SettlementCulture.Guild, SettlementCulture.Clan },
            "free_pirate" => new[] { SettlementCulture.Nomadic, SettlementCulture.Clan, SettlementCulture.Corporate },
            "science_observatory" => new[] { SettlementCulture.Guild, SettlementCulture.Collective, SettlementCulture.Theocracy },
            "hydroponic_agri" => new[] { SettlementCulture.Clan, SettlementCulture.Collective, SettlementCulture.Guild },
            "orbital_industrial" => new[] { SettlementCulture.Guild, SettlementCulture.Collective, SettlementCulture.Corporate },
            "asteroid_mining" => new[] { SettlementCulture.Guild, SettlementCulture.Clan, SettlementCulture.Caste },
            _ => new[] { SettlementCulture.Corporate, SettlementCulture.Guild, SettlementCulture.Clan, SettlementCulture.Collective },
        };

        SettlementCulture chosen = options[random.NextInt(options.Length)];
        if (faction == FactionType.OrderOfKeepers && random.NextInt(100) < 45)
        {
            chosen = SettlementCulture.Theocracy;
        }

        return chosen;
    }

    private static (string Id, string Name) PickReligion(
        string stationTypeId,
        FactionType faction,
        SettlementCulture culture,
        DeterministicRandom random)
    {
        int index;
        if (stationTypeId == "order_monastery" || faction == FactionType.OrderOfKeepers || culture == SettlementCulture.Theocracy)
        {
            index = random.NextInt(100) < 55 ? 0 : random.NextInt(100) < 50 ? 2 : 1;
        }
        else if (faction == FactionType.VoidSyndicate || stationTypeId == "free_pirate")
        {
            index = random.NextInt(100) < 50 ? 3 : 6;
        }
        else if (stationTypeId == "science_observatory")
        {
            index = random.NextInt(100) < 45 ? 7 : random.NextInt(100) < 50 ? 4 : 5;
        }
        else
        {
            index = random.NextInt(MegaStationText.Religions.Length);
        }

        return MegaStationText.Religions[Math.Clamp(index, 0, MegaStationText.Religions.Length - 1)];
    }

    private static MegaStationTier PickTier(
        StationSizeClass sizeClass,
        int tech,
        int wealth,
        DeterministicRandom random)
    {
        (MegaStationTier Tier, int Weight)[] table = sizeClass switch
        {
            StationSizeClass.Small => new[]
            {
                (MegaStationTier.Outpost, 40),
                (MegaStationTier.Standard, 40),
                (MegaStationTier.Grand, 20),
            },
            StationSizeClass.Medium => new[]
            {
                (MegaStationTier.Standard, 42),
                (MegaStationTier.Grand, 42),
                (MegaStationTier.Megastructure, 16),
            },
            _ => new[]
            {
                (MegaStationTier.Standard, 12),
                (MegaStationTier.Grand, 46),
                (MegaStationTier.Megastructure, 42),
            },
        };

        MegaStationTier picked = PickWeighted(table, random);
        if (tech >= 8 && wealth >= 8 && picked < MegaStationTier.Megastructure && random.NextInt(100) < 35)
        {
            picked = (MegaStationTier)((int)picked + 1);
        }

        return picked;
    }

    private static T PickWeighted<T>((T Value, int Weight)[] table, DeterministicRandom random)
    {
        int total = 0;
        for (int i = 0; i < table.Length; i++)
        {
            total += Math.Max(0, table[i].Weight);
        }

        int roll = random.NextInt(total);
        for (int i = 0; i < table.Length; i++)
        {
            int weight = Math.Max(0, table[i].Weight);
            if (roll < weight)
            {
                return table[i].Value;
            }

            roll -= weight;
        }

        return table[^1].Value;
    }

    private static (int MinDecks, int MaxDecks, int MinRooms, int MaxRooms, int MinSecrets, int MaxSecrets) TierBounds(
        MegaStationTier tier)
        => tier switch
        {
            MegaStationTier.Outpost => (4, 6, 44, 68, 3, 5),
            MegaStationTier.Standard => (7, 10, 76, 120, 4, 8),
            MegaStationTier.Grand => (11, 15, 140, 230, 6, 12),
            _ => (16, 20, 250, 400, 8, 16),
        };

    private static string TierDescription(MegaStationTier tier) => tier switch
    {
        MegaStationTier.Outpost => "Компактный, но уже многоярусный аванпост: широкие переходы, общий зал и пара тёмных углов.",
        MegaStationTier.Standard => "Полноценная станция с жилыми, торговыми и техническими ярусами, где легко заблудиться.",
        MegaStationTier.Grand => "Крупный многоярусный узел: атриумы, галереи, доки, мастерские и служебные тоннели, которых нет на схеме.",
        _ => "Мегаструктура на два десятка палуб: сотни отсеков, широкие авеню, купольные залы и целые этажи, о которых молчат схемы.",
    };

    private static StationDeckTheme TopThemeFor(string stationTypeId) => stationTypeId switch
    {
        "order_monastery" => StationDeckTheme.Sacred,
        "science_observatory" => StationDeckTheme.Science,
        "resort_hotel" => StationDeckTheme.Leisure,
        "free_pirate" => StationDeckTheme.Commercial,
        _ => StationDeckTheme.Command,
    };

    private static int MandatoryDeckFor(MegaRoomKind kind, int deckCount, DeterministicRandom random)
    {
        if (kind == MegaRoomKind.Medbay && deckCount > 1)
        {
            return 1;
        }

        _ = random;
        return 0;
    }

    private static int AssignDeckFor(
        MegaRoomKind kind,
        int deckCount,
        List<StationDeckTheme> themes,
        DeterministicRandom random)
    {
        MegaRoomDefinition def = MegaStationCatalog.GetRoom(kind);
        if (def.FloorRule == RoomFloorRule.GroundOnly || deckCount <= 1)
        {
            return 0;
        }

        if (def.FloorRule == RoomFloorRule.UpperOnly)
        {
            if (random.NextInt(100) < 70)
            {
                return deckCount - 1;
            }

            return 1 + random.NextInt(deckCount - 1);
        }

        bool groundFriendly = def.Category is StationRoomCategory.Commercial or StationRoomCategory.Administration
            or StationRoomCategory.Food or StationRoomCategory.Dock or StationRoomCategory.Cargo
            or StationRoomCategory.Security or StationRoomCategory.Concourse or StationRoomCategory.Transit
            or StationRoomCategory.Garage;
        if (groundFriendly && random.NextInt(100) < 55)
        {
            return 0;
        }

        if (kind == MegaRoomKind.CrewQuarters && random.NextInt(100) < 65)
        {
            for (int d = 1; d < deckCount - 1; d++)
            {
                if (themes[d] == StationDeckTheme.Residential)
                {
                    return d;
                }
            }
        }

        int fallback = 1 + random.NextInt(deckCount - 1);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            int d = 1 + random.NextInt(deckCount - 1);
            if (MegaStationCatalog.ThemeAffinityPercent(themes[d], def.Category) >= 160)
            {
                return d;
            }
        }

        return fallback;
    }

    private static void AddDraft(
        List<RoomDraft> drafts,
        int[] kindCounts,
        int[] deckCounts,
        MegaRoomKind kind,
        int deck,
        bool secret)
    {
        drafts.Add(new RoomDraft { Kind = kind, Deck = deck, IsSecret = secret });
        kindCounts[(int)kind]++;
        deckCounts[deck]++;
    }

    /// <summary>Добивает гарантированные тиром комнаты до минимального количества на палубах.</summary>
    private static void AddGuaranteedRooms(
        List<RoomDraft> drafts,
        int[] kindCounts,
        int[] deckCounts,
        IReadOnlyList<MegaRequiredRoom> required,
        int normalDeckCount,
        List<StationDeckTheme> deckThemes,
        DeterministicRandom random)
    {
        for (int i = 0; i < required.Count; i++)
        {
            MegaRequiredRoom room = required[i];
            int guard = 0;
            while (kindCounts[(int)room.Kind] < room.Count
                && guard++ < 24
                && drafts.Count < MegaStationConfig.MaxRoomsSupported)
            {
                int deck = AssignDeckFor(room.Kind, normalDeckCount, deckThemes, random);
                deck = EnsureDeckCapacity(room.Kind, deck, deckCounts, normalDeckCount);
                if (deck < 0)
                {
                    break;
                }

                AddDraft(drafts, kindCounts, deckCounts, room.Kind, deck, false);
            }
        }
    }

    /// <summary>
    /// Возвращает палубу с местом под комнату: предпочтение из <see cref="AssignDeckFor"/> сохраняется,
    /// если на палубе ещё есть место; иначе берётся ближайшая подходящая по правилу палубы.
    /// </summary>
    private static int EnsureDeckCapacity(
        MegaRoomKind kind,
        int preferredDeck,
        int[] deckCounts,
        int normalDeckCount)
    {
        if (deckCounts[preferredDeck] < MegaStationConfig.MaxRoomsPerDeck)
        {
            return preferredDeck;
        }

        MegaRoomDefinition def = MegaStationCatalog.GetRoom(kind);
        int best = -1;
        int bestCount = int.MaxValue;
        for (int offset = 1; offset < normalDeckCount; offset++)
        {
            int candidate = (preferredDeck + offset) % normalDeckCount;
            if (def.FloorRule == RoomFloorRule.GroundOnly && candidate != 0)
            {
                continue;
            }

            if (def.FloorRule == RoomFloorRule.UpperOnly && candidate == 0)
            {
                continue;
            }

            if (deckCounts[candidate] < bestCount)
            {
                bestCount = deckCounts[candidate];
                best = candidate;
            }
        }

        return bestCount < MegaStationConfig.MaxRoomsPerDeck ? best : -1;
    }

    private static int ChooseDeckToFill(int[] deckCounts, int normalDeckCount, DeterministicRandom random)
    {
        int best = -1;
        double bestScore = double.MaxValue;
        for (int d = 0; d < normalDeckCount; d++)
        {
            if (deckCounts[d] >= MegaStationConfig.MaxRoomsPerDeck)
            {
                continue;
            }

            double desired = d == 0 ? 1.05 : 1.0;
            double score = (deckCounts[d] + (random.NextDouble() * 0.35)) / desired;
            if (best < 0 || score < bestScore)
            {
                bestScore = score;
                best = d;
            }
        }

        return best;
    }

    private static int PickFillKind(
        string stationTypeId,
        int deck,
        StationDeckTheme theme,
        int[] kindCounts,
        DeterministicRandom random)
    {
        Span<int> weights = stackalloc int[AllKinds.Length];
        int total = 0;
        for (int i = 0; i < AllKinds.Length; i++)
        {
            MegaRoomKind kind = AllKinds[i];
            if (kind == MegaRoomKind.TransitHub)
            {
                continue;
            }

            MegaRoomDefinition def = MegaStationCatalog.GetRoom(kind);
            if (def.HiddenOnly || !MegaStationCatalog.IsRoomAllowedOnStation(def, stationTypeId))
            {
                continue;
            }

            if (def.FloorRule == RoomFloorRule.GroundOnly && deck != 0)
            {
                continue;
            }

            if (def.FloorRule == RoomFloorRule.UpperOnly && deck == 0)
            {
                continue;
            }

            if (def.MaxPerStation > 0 && kindCounts[(int)kind] >= def.MaxPerStation)
            {
                continue;
            }

            int weight = MegaStationCatalog.FillWeight(stationTypeId, def);
            if (weight <= 0)
            {
                continue;
            }

            weight = weight * MegaStationCatalog.ThemeAffinityPercent(theme, def.Category) / 100;
            if (weight <= 0)
            {
                continue;
            }

            weights[i] = weight;
            total += weight;
        }

        if (total <= 0)
        {
            return -1;
        }

        int roll = random.NextInt(total);
        for (int i = 0; i < AllKinds.Length; i++)
        {
            int weight = weights[i];
            if (weight <= 0)
            {
                continue;
            }

            if (roll < weight)
            {
                return (int)AllKinds[i];
            }

            roll -= weight;
        }

        return -1;
    }

    private static List<RoomDraft>[] BuildNormalByDeck(List<RoomDraft> drafts, int normalDeckCount)
    {
        var perDeck = new List<RoomDraft>[normalDeckCount];
        for (int d = 0; d < normalDeckCount; d++)
        {
            perDeck[d] = new List<RoomDraft>();
        }

        for (int i = 0; i < drafts.Count; i++)
        {
            RoomDraft draft = drafts[i];
            if (!draft.IsSecret && draft.Deck < normalDeckCount)
            {
                perDeck[draft.Deck].Add(draft);
            }
        }

        return perDeck;
    }

    private static StationSecretKind PickSecretKind(
        DeterministicRandom random,
        bool allowSecretDeck,
        string stationTypeId,
        FactionType faction,
        SettlementCulture culture)
    {
        (StationSecretKind Kind, int Weight)[] table =
        {
            (StationSecretKind.HiddenRoom, 10),
            (StationSecretKind.VentMaze, 8),
            (StationSecretKind.LockedVault, 10),
            (StationSecretKind.SmugglerCache, 9),
            (StationSecretKind.SecretMerchant, 6),
            (StationSecretKind.RiddleTerminal, 8),
            (StationSecretKind.LoreShrine, 8),
            (StationSecretKind.WrongDoor, 7),
            (StationSecretKind.SecretDeck, allowSecretDeck ? 4 : 0),
            (StationSecretKind.GraffitiClue, 7),
            (StationSecretKind.CultRoom, 7),
            (StationSecretKind.HiddenLift, 6),
        };

        bool religious = stationTypeId == "order_monastery" || faction == FactionType.OrderOfKeepers
            || culture == SettlementCulture.Theocracy;
        bool shady = stationTypeId == "free_pirate" || faction == FactionType.VoidSyndicate;
        bool science = stationTypeId == "science_observatory";

        var adjusted = new (StationSecretKind Kind, int Weight)[table.Length];
        for (int i = 0; i < table.Length; i++)
        {
            int weight = table[i].Weight;
            switch (table[i].Kind)
            {
                case StationSecretKind.CultRoom:
                case StationSecretKind.LoreShrine:
                    if (religious)
                    {
                        weight += 8;
                    }

                    break;
                case StationSecretKind.SmugglerCache:
                case StationSecretKind.SecretMerchant:
                    if (shady)
                    {
                        weight += 9;
                    }

                    break;
                case StationSecretKind.RiddleTerminal:
                    if (science)
                    {
                        weight += 8;
                    }

                    break;
                case StationSecretKind.LockedVault:
                    if (stationTypeId == "coriolis_trade")
                    {
                        weight += 5;
                    }

                    break;
            }

            adjusted[i] = (table[i].Kind, weight);
        }

        return PickWeighted(adjusted, random);
    }

    private static RoomDraft? PickHostDraft(List<RoomDraft> normalDrafts, DeterministicRandom random)
    {
        if (normalDrafts.Count == 0)
        {
            return null;
        }

        int total = 0;
        for (int i = 0; i < normalDrafts.Count; i++)
        {
            total += HostWeight(normalDrafts[i].Kind);
        }

        if (total <= 0)
        {
            return normalDrafts[random.NextInt(normalDrafts.Count)];
        }

        int roll = random.NextInt(total);
        for (int i = 0; i < normalDrafts.Count; i++)
        {
            int weight = HostWeight(normalDrafts[i].Kind);
            if (roll < weight)
            {
                return normalDrafts[i];
            }

            roll -= weight;
        }

        return normalDrafts[0];
    }

    private static int HostWeight(MegaRoomKind kind) => kind switch
    {
        MegaRoomKind.MaintenanceTunnel => 7,
        MegaRoomKind.CargoHold => 4,
        MegaRoomKind.StorageVault => 4,
        MegaRoomKind.EngineeringBay => 4,
        MegaRoomKind.CrewQuarters => 3,
        MegaRoomKind.Chapel => 3,
        MegaRoomKind.Archive => 3,
        MegaRoomKind.AdministrationOffice => 3,
        MegaRoomKind.ReactorCore => 3,
        MegaRoomKind.MarketHall => 2,
        MegaRoomKind.Bar => 2,
        MegaRoomKind.Arcade => 2,
        MegaRoomKind.SecurityPost => 2,
        MegaRoomKind.TransitHub => 1,
        _ => 1,
    };

    private static bool SecretHasHiddenRoom(StationSecretKind kind, DeterministicRandom random, out MegaRoomKind roomKind)
    {
        int roll = random.NextInt(100);
        switch (kind)
        {
            case StationSecretKind.VentMaze:
                roomKind = MegaRoomKind.VentChamber;
                return true;
            case StationSecretKind.LockedVault:
                roomKind = MegaRoomKind.HiddenVault;
                return roll < 80;
            case StationSecretKind.SmugglerCache:
                roomKind = MegaRoomKind.HiddenAlcove;
                return roll < 70;
            case StationSecretKind.SecretMerchant:
                roomKind = MegaRoomKind.SecretMerchantStall;
                return true;
            case StationSecretKind.LoreShrine:
                roomKind = MegaRoomKind.SecretShrine;
                return roll < 70;
            case StationSecretKind.CultRoom:
                roomKind = MegaRoomKind.SecretShrine;
                return true;
            case StationSecretKind.HiddenRoom:
                roomKind = roll < 45 ? MegaRoomKind.HiddenAlcove : roll < 75 ? MegaRoomKind.ForgottenLab : MegaRoomKind.HiddenLounge;
                return true;
            case StationSecretKind.RiddleTerminal:
                roomKind = MegaRoomKind.HiddenAlcove;
                return roll < 25;
            default:
                roomKind = MegaRoomKind.HiddenAlcove;
                return false;
        }
    }

    private static MegaRoomKind PickSecretDeckRoomKind(DeterministicRandom random)
    {
        MegaRoomKind[] kinds =
        {
            MegaRoomKind.HiddenVault, MegaRoomKind.VentChamber, MegaRoomKind.SecretShrine,
            MegaRoomKind.HiddenAlcove, MegaRoomKind.ForgottenLab, MegaRoomKind.HiddenLounge,
        };
        return kinds[random.NextInt(kinds.Length)];
    }

    private static int CountDraftsOnDeck(List<RoomDraft> drafts, int deck)
    {
        int count = 0;
        for (int i = 0; i < drafts.Count; i++)
        {
            if (drafts[i].Deck == deck)
            {
                count++;
            }
        }

        return count;
    }

    private static RoomDraft? FirstNormalDraft(List<RoomDraft> drafts)
    {
        for (int i = 0; i < drafts.Count; i++)
        {
            if (!drafts[i].IsSecret)
            {
                return drafts[i];
            }
        }

        return null;
    }

    private static RoomDraft? FindFirstDraftByKind(List<RoomDraft> drafts, MegaRoomKind kind)
    {
        for (int i = 0; i < drafts.Count; i++)
        {
            if (!drafts[i].IsSecret && drafts[i].Kind == kind)
            {
                return drafts[i];
            }
        }

        return null;
    }

    private static void LayoutDeck(List<RoomDraft> deckDrafts, DeterministicRandom random, out int gridWidth, out int gridDepth)
    {
        int totalArea = 0;
        for (int i = 0; i < deckDrafts.Count; i++)
        {
            RoomDraft draft = deckDrafts[i];
            MegaRoomDefinition def = MegaStationCatalog.GetRoom(draft.Kind);
            int weight = def.SizeWeight;
            int width;
            int depth;
            if (MegaStationCatalog.IsGrandHall(draft.Kind))
            {
                // Купольные залы и променады: крупная площадь под атриум/галерею.
                width = 26 + random.NextInt(10);
                depth = 18 + random.NextInt(9);
            }
            else if (weight <= 1)
            {
                width = 9 + random.NextInt(4);
                depth = 8 + random.NextInt(3);
            }
            else if (weight == 2)
            {
                width = 14 + random.NextInt(6);
                depth = 11 + random.NextInt(4);
            }
            else
            {
                width = 20 + random.NextInt(8);
                depth = 15 + random.NextInt(6);
            }

            draft.Width = width;
            draft.Depth = depth;
            totalArea += width * depth;
        }

        // Ширина ряда выросла вместе с комнатами: коридоры и атриумы должны реально помещаться.
        int rowMax = Math.Clamp((int)Math.Sqrt(totalArea * 1.45), 90, 280);
        int cursorX = Margin;
        int cursorY = Margin;
        int rowDepth = 0;
        int rowIndex = 0;
        int maxX = 0;
        for (int i = 0; i < deckDrafts.Count; i++)
        {
            RoomDraft draft = deckDrafts[i];
            if (cursorX > Margin && cursorX + draft.Width > rowMax + Margin)
            {
                cursorY += rowDepth + StreetForRow(rowIndex);
                cursorX = Margin;
                rowDepth = 0;
                rowIndex++;
            }

            draft.X = cursorX;
            draft.Y = cursorY;
            maxX = Math.Max(maxX, cursorX + draft.Width);
            rowDepth = Math.Max(rowDepth, draft.Depth);
            cursorX += draft.Width + MinStreet;
        }

        gridWidth = Math.Max(16, maxX + Margin);
        gridDepth = Math.Max(16, cursorY + rowDepth + Margin);
    }

    /// <summary>Ширина улицы между рядами: каждая третья — авеню с запасом под поток.</summary>
    private static int StreetForRow(int rowIndex)
        => MinStreet + (rowIndex % AvenueEveryRows == AvenueEveryRows - 1 ? AvenueExtra : 0);

    private static void BuildDeckConnections(
        int deckIndex,
        List<RoomDraft> deckDrafts,
        StationRoom[] rooms,
        List<StationConnection> connections,
        HashSet<ulong> edgePairs,
        int entryRoomId,
        DeterministicRandom random)
    {
        var normal = new List<int>(deckDrafts.Count);
        for (int i = 0; i < deckDrafts.Count; i++)
        {
            RoomDraft draft = deckDrafts[i];
            if (!draft.IsSecret)
            {
                normal.Add(draft.RoomId);
            }
        }

        int n = normal.Count;
        if (n == 0)
        {
            return;
        }

        normal.Sort();
        int startIndex = 0;
        if (deckIndex == 0)
        {
            for (int i = 0; i < n; i++)
            {
                if (normal[i] == entryRoomId)
                {
                    startIndex = i;
                    break;
                }
            }
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                if (rooms[normal[i]].Kind == MegaRoomKind.TransitHub)
                {
                    startIndex = i;
                    break;
                }
            }
        }

        // Остовное дерево (Prim по манхэттенскому расстоянию между центрами).
        var inTree = new bool[n];
        var best = new int[n];
        var from = new int[n];
        for (int i = 0; i < n; i++)
        {
            best[i] = int.MaxValue;
            from[i] = -1;
        }

        best[startIndex] = 0;
        var localDegree = new Dictionary<int, int>(n);
        for (int i = 0; i < n; i++)
        {
            localDegree[normal[i]] = 0;
        }

        for (int iter = 0; iter < n; iter++)
        {
            int pick = -1;
            for (int i = 0; i < n; i++)
            {
                if (inTree[i])
                {
                    continue;
                }

                if (pick == -1
                    || best[i] < best[pick]
                    || (best[i] == best[pick] && normal[i] < normal[pick]))
                {
                    pick = i;
                }
            }

            if (pick < 0)
            {
                break;
            }

            inTree[pick] = true;
            if (from[pick] >= 0)
            {
                int a = normal[from[pick]];
                int b = normal[pick];
                StationConnectionKind kind = PickHorizontalKind(rooms[a], rooms[b], random);
                int added = AddConnection(connections, edgePairs, rooms, a, b, kind, false, false, null);
                if (added >= 0)
                {
                    localDegree[a]++;
                    localDegree[b]++;
                }
            }

            for (int i = 0; i < n; i++)
            {
                if (inTree[i])
                {
                    continue;
                }

                int dist = Manhattan(rooms[normal[pick]], rooms[normal[i]]);
                if (dist < best[i] || (dist == best[i] && (from[i] < 0 || normal[pick] < normal[from[i]])))
                {
                    best[i] = dist;
                    from[i] = pick;
                }
            }
        }

        // Кольцевые коридоры: у каждой комнаты минимум две связи (где возможно) + случайные петли.
        bool deckHasLoop = false;
        for (int i = 0; i < n; i++)
        {
            int id = normal[i];
            int guard = 0;
            while (localDegree[id] < 2 && guard++ < n)
            {
                int nearest = -1;
                int nearestDist = int.MaxValue;
                for (int j = 0; j < n; j++)
                {
                    int other = normal[j];
                    if (other == id || edgePairs.Contains(PairKey(id, other)))
                    {
                        continue;
                    }

                    int dist = Manhattan(rooms[id], rooms[other]);
                    if (dist < nearestDist || (dist == nearestDist && (nearest < 0 || other < nearest)))
                    {
                        nearestDist = dist;
                        nearest = other;
                    }
                }

                if (nearest < 0)
                {
                    break;
                }

                StationConnectionKind kind = PickHorizontalKind(rooms[id], rooms[nearest], random);
                int added = AddConnection(connections, edgePairs, rooms, id, nearest, kind, true, false, null);
                if (added < 0)
                {
                    break;
                }

                localDegree[id]++;
                localDegree[nearest]++;
                deckHasLoop = true;
            }
        }

        for (int i = 0; i < n && n >= 3; i++)
        {
            if (random.NextInt(100) >= 30)
            {
                continue;
            }

            int id = normal[i];
            int nearest = -1;
            int nearestDist = int.MaxValue;
            for (int j = 0; j < n; j++)
            {
                int other = normal[j];
                if (other == id || edgePairs.Contains(PairKey(id, other)))
                {
                    continue;
                }

                int dist = Manhattan(rooms[id], rooms[other]);
                if (dist < nearestDist || (dist == nearestDist && (nearest < 0 || other < nearest)))
                {
                    nearestDist = dist;
                    nearest = other;
                }
            }

            if (nearest < 0)
            {
                continue;
            }

            StationConnectionKind kind = PickHorizontalKind(rooms[id], rooms[nearest], random);
            int added = AddConnection(connections, edgePairs, rooms, id, nearest, kind, true, false, null);
            if (added >= 0)
            {
                deckHasLoop = true;
            }
        }

        if (!deckHasLoop && n >= 3)
        {
            int a = normal[0];
            int b = normal[1];
            StationConnectionKind kind = PickHorizontalKind(rooms[a], rooms[b], random);
            AddConnection(connections, edgePairs, rooms, a, b, kind, true, false, null);
        }
    }

    private static StationConnectionKind PickHorizontalKind(StationRoom a, StationRoom b, DeterministicRandom random)
    {
        bool technical = a.Definition.Category == StationRoomCategory.Technical
            || b.Definition.Category == StationRoomCategory.Technical;
        if (technical)
        {
            return random.NextInt(100) < 70 ? StationConnectionKind.ServicePassage : StationConnectionKind.Doorway;
        }

        int roll = random.NextInt(100);
        return roll < 60 ? StationConnectionKind.Corridor : StationConnectionKind.Doorway;
    }

    private static StationConnectionKind SecretHorizontalKind(StationRoom a, StationRoom b, DeterministicRandom random)
    {
        bool vent = a.Kind == MegaRoomKind.VentChamber || b.Kind == MegaRoomKind.VentChamber;
        if (vent)
        {
            return StationConnectionKind.VentShaft;
        }

        return random.NextInt(100) < 70 ? StationConnectionKind.SecretPassage : StationConnectionKind.Doorway;
    }

    private static string SecretConnectionLabel(StationConnectionKind kind) => kind switch
    {
        StationConnectionKind.VentShaft => "Вентшахта",
        StationConnectionKind.SecretPassage => "Тайный проход",
        StationConnectionKind.Elevator => "Служебный лифт",
        _ => "Тайный лаз",
    };

    private static ulong PairKey(int a, int b)
    {
        int low = Math.Min(a, b);
        int high = Math.Max(a, b);
        return ((ulong)(uint)low << 32) | (uint)high;
    }

    private static int AddConnection(
        List<StationConnection> connections,
        HashSet<ulong> edgePairs,
        StationRoom[] rooms,
        int roomAId,
        int roomBId,
        StationConnectionKind kind,
        bool isLoop,
        bool isSecret,
        string? label)
    {
        if (roomAId == roomBId)
        {
            return -1;
        }

        ulong key = PairKey(roomAId, roomBId);
        if (!edgePairs.Add(key))
        {
            return -1;
        }

        StationRoom a = rooms[roomAId];
        StationRoom b = rooms[roomBId];
        bool vertical = a.DeckIndex != b.DeckIndex;
        string connectionLabel = label ?? (vertical ? string.Empty : string.Empty);
        if (vertical && string.IsNullOrEmpty(connectionLabel))
        {
            connectionLabel = kind switch
            {
                StationConnectionKind.CargoLift => "Грузовой подъёмник",
                StationConnectionKind.Stairwell => "Лестница",
                _ => "Лифт",
            };
        }

        if (vertical)
        {
            connectionLabel = string.Format(
                CultureInfo.InvariantCulture,
                "{0} {1}–{2}",
                connectionLabel,
                a.Code,
                b.Code);
        }

        var connection = new StationConnection
        {
            Id = connections.Count,
            RoomAId = roomAId,
            RoomBId = roomBId,
            Kind = kind,
            IsLoop = isLoop,
            IsVertical = vertical,
            DeckA = a.DeckIndex,
            DeckB = b.DeckIndex,
            IsSecret = isSecret,
            Label = connectionLabel,
        };
        connections.Add(connection);
        return connection.Id;
    }

    private static int Manhattan(StationRoom a, StationRoom b)
        => Math.Abs(a.CenterX - b.CenterX) + Math.Abs(a.CenterY - b.CenterY);

    /// <summary>Высота потолка палубы: максимум по её комнатам, но не выше высоты палубы.</summary>
    private static double DeckCeiling(List<int> roomIds, StationRoom[] rooms)
    {
        double max = 0.0;
        for (int i = 0; i < roomIds.Count; i++)
        {
            double ceiling = rooms[roomIds[i]].CeilingMeters;
            if (ceiling > max)
            {
                max = ceiling;
            }
        }

        return max > 0.0 ? Math.Min(max, MegaStationScale.DefaultDeckHeightMeters) : MegaStationScale.DefaultDeckHeightMeters;
    }

    private static RoomDraft? FindDeckHubDraft(List<RoomDraft> deckDrafts, int deckIndex, int entryRoomId)
    {
        RoomDraft? firstNormal = null;
        for (int i = 0; i < deckDrafts.Count; i++)
        {
            RoomDraft draft = deckDrafts[i];
            if (draft.IsSecret)
            {
                continue;
            }

            firstNormal ??= draft;
            if (draft.Kind == MegaRoomKind.TransitHub)
            {
                return draft;
            }
        }

        if (deckIndex == 0)
        {
            for (int i = 0; i < deckDrafts.Count; i++)
            {
                RoomDraft draft = deckDrafts[i];
                if (!draft.IsSecret && (draft.RoomId == entryRoomId || draft.Kind == MegaRoomKind.Concourse))
                {
                    return draft;
                }
            }
        }

        return firstNormal;
    }

    private static RoomDraft? PickRandomNormalDraft(
        List<RoomDraft> deckDrafts,
        DeterministicRandom random,
        int excludeRoomId,
        bool includeSecrets = false)
    {
        var candidates = new List<RoomDraft>(deckDrafts.Count);
        for (int i = 0; i < deckDrafts.Count; i++)
        {
            RoomDraft draft = deckDrafts[i];
            if (draft.RoomId == excludeRoomId)
            {
                continue;
            }

            if (!includeSecrets && draft.IsSecret)
            {
                continue;
            }

            candidates.Add(draft);
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates[random.NextInt(candidates.Count)];
    }

    private static bool HubZoneFor(MegaRoomKind kind, out string zone)
    {
        for (int i = 0; i < HubZoneOrder.Length; i++)
        {
            if (HubZoneOrder[i].Kind == kind)
            {
                zone = kind switch
                {
                    MegaRoomKind.Concourse => "concourse",
                    MegaRoomKind.Dock => "gate_hall",
                    MegaRoomKind.ContractOffice => "mission_office",
                    MegaRoomKind.Bar => "bar",
                    MegaRoomKind.Chapel => "chapel",
                    MegaRoomKind.CrewQuarters => "crew_quarters",
                    _ => string.Empty,
                };
                return zone.Length > 0;
            }
        }

        zone = string.Empty;
        return false;
    }

    private static StationSecret BuildSecret(
        int id,
        StationSecretKind kind,
        StationRoom host,
        StationRoom secretRoom,
        int entryRoomId,
        int roomId,
        int deckIndex,
        int connectionId,
        bool isHiddenRoom,
        DeterministicRandom random,
        MegaStationTier tier,
        FactionType faction)
    {
        StationSecretDetection detection = DetectionFor(kind, random);
        string professionId = string.Empty;
        string itemId = string.Empty;
        int randomChance = 0;
        if ((detection & StationSecretDetection.Profession) != 0)
        {
            professionId = ProfessionFor(kind, random);
        }

        if ((detection & StationSecretDetection.Item) != 0)
        {
            itemId = MegaStationText.ItemIds[random.NextInt(MegaStationText.ItemIds.Length)];
        }

        if ((detection & StationSecretDetection.RandomFind) != 0)
        {
            randomChance = MegaStationSecrets.RandomFindMinBasisPoints
                + random.NextInt(MegaStationSecrets.RandomFindMaxBasisPoints - MegaStationSecrets.RandomFindMinBasisPoints + 1);
        }

        int requiredSkill = kind switch
        {
            StationSecretKind.SecretDeck => 3 + random.NextInt(3),
            StationSecretKind.VentMaze or StationSecretKind.HiddenLift => 2 + random.NextInt(3),
            _ => 1 + random.NextInt(4),
        };
        requiredSkill = Math.Clamp(requiredSkill, 0, 6);

        int lockDifficulty = kind switch
        {
            StationSecretKind.GraffitiClue => 0,
            StationSecretKind.LoreShrine => random.NextInt(100) < 50 ? 0 : 1,
            StationSecretKind.LockedVault => 3 + random.NextInt(3),
            StationSecretKind.RiddleTerminal => 2 + random.NextInt(3),
            StationSecretKind.SecretDeck => 3 + random.NextInt(3),
            StationSecretKind.WrongDoor => 1 + random.NextInt(3),
            StationSecretKind.HiddenLift => 2 + random.NextInt(3),
            _ => 1 + random.NextInt(3),
        };
        lockDifficulty = Math.Clamp(lockDifficulty, 0, 5);

        string keyId = string.Empty;
        if ((kind is StationSecretKind.LockedVault or StationSecretKind.SecretDeck) && random.NextInt(100) < 40)
        {
            keyId = random.NextInt(2) == 0 ? "master_key" : "cipher_key";
        }

        StationSecretRewardKind rewardKind = PickRewardKind(kind, random);
        int tierIndex = (int)tier;
        int rewardCredits = 100 + (tierIndex * 250) + random.NextInt(200 + (tierIndex * 150));
        string rewardLabel = string.Format(
            CultureInfo.InvariantCulture,
            "{0} (+{1} кр.)",
            RewardLabelFor(rewardKind, host.Name),
            rewardCredits);

        string hintTemplate = MegaStationText.HintTemplates[random.NextInt(MegaStationText.HintTemplates.Length)];
        string hintObject = MegaStationText.HintObjects[random.NextInt(MegaStationText.HintObjects.Length)];
        string hint = string.Format(CultureInfo.InvariantCulture, hintTemplate, host.Name, hintObject);
        string opener = MegaStationText.RumorOpeners[random.NextInt(MegaStationText.RumorOpeners.Length)];
        string rumorText = opener + " " + hint;
        string prefix = kind switch
        {
            StationSecretKind.SecretDeck => "Секретный этаж",
            StationSecretKind.VentMaze => "Воздуховод",
            StationSecretKind.LockedVault => "Хранилище",
            StationSecretKind.SmugglerCache => "Тайник",
            StationSecretKind.SecretMerchant => "Тайный торговец",
            StationSecretKind.RiddleTerminal => "Терминал-загадка",
            StationSecretKind.LoreShrine => "Святыня",
            StationSecretKind.WrongDoor => "Неправильная дверь",
            StationSecretKind.GraffitiClue => "Граффити",
            StationSecretKind.CultRoom => "Культовый зал",
            StationSecretKind.HiddenLift => "Скрытый лифт",
            _ => "Тайная комната",
        };
        string name = string.Format(CultureInfo.InvariantCulture, "{0} · {1}", prefix, secretRoom.Name);

        int danger = 1 + random.NextInt(5);
        if (kind is StationSecretKind.SecretDeck or StationSecretKind.CultRoom)
        {
            danger = Math.Min(5, danger + 1);
        }

        _ = faction;
        return new StationSecret
        {
            Id = id,
            Kind = kind,
            RoomId = roomId,
            EntryRoomId = entryRoomId,
            DeckIndex = deckIndex,
            Name = name,
            Hint = hint,
            RumorText = rumorText,
            Detection = detection,
            RequiredSkill = requiredSkill,
            RequiredProfessionId = professionId,
            RequiredItemId = itemId,
            RandomFindChanceBasisPoints = randomChance,
            RewardKind = rewardKind,
            RewardLabel = rewardLabel,
            RewardCredits = rewardCredits,
            DangerLevel = danger,
            LockDifficulty = lockDifficulty,
            KeyId = keyId,
            IsHiddenRoom = isHiddenRoom,
            ConnectionId = connectionId,
        };
    }

    private static StationSecretDetection DetectionFor(StationSecretKind kind, DeterministicRandom random)
    {
        StationSecretDetection flags = kind switch
        {
            StationSecretKind.HiddenRoom => StationSecretDetection.HiddenPassage | StationSecretDetection.Perception,
            StationSecretKind.VentMaze => StationSecretDetection.HiddenPassage | StationSecretDetection.Profession | StationSecretDetection.Perception,
            StationSecretKind.LockedVault => StationSecretDetection.Puzzle | StationSecretDetection.Item | StationSecretDetection.Perception,
            StationSecretKind.SmugglerCache => StationSecretDetection.Perception | StationSecretDetection.Rumor | StationSecretDetection.Item,
            StationSecretKind.SecretMerchant => StationSecretDetection.Rumor | StationSecretDetection.Profession | StationSecretDetection.Perception,
            StationSecretKind.RiddleTerminal => StationSecretDetection.Puzzle | StationSecretDetection.Perception,
            StationSecretKind.LoreShrine => StationSecretDetection.Perception | StationSecretDetection.Rumor | StationSecretDetection.Profession,
            StationSecretKind.WrongDoor => StationSecretDetection.Perception | StationSecretDetection.Puzzle | StationSecretDetection.HiddenPassage,
            StationSecretKind.SecretDeck => StationSecretDetection.HiddenPassage | StationSecretDetection.Profession | StationSecretDetection.Puzzle | StationSecretDetection.Perception,
            StationSecretKind.GraffitiClue => StationSecretDetection.Perception | StationSecretDetection.Rumor,
            StationSecretKind.CultRoom => StationSecretDetection.Rumor | StationSecretDetection.Profession | StationSecretDetection.Perception,
            StationSecretKind.HiddenLift => StationSecretDetection.HiddenPassage | StationSecretDetection.Profession | StationSecretDetection.Perception,
            _ => StationSecretDetection.Perception | StationSecretDetection.HiddenPassage,
        };

        if (random.NextInt(100) < 35)
        {
            flags |= StationSecretDetection.RandomFind;
        }

        if (random.NextInt(100) < 30)
        {
            flags |= StationSecretDetection.Rumor;
        }

        return flags;
    }

    private static string ProfessionFor(StationSecretKind kind, DeterministicRandom random) => kind switch
    {
        StationSecretKind.VentMaze or StationSecretKind.HiddenLift or StationSecretKind.SecretDeck or StationSecretKind.WrongDoor => "engineer",
        StationSecretKind.SmugglerCache or StationSecretKind.SecretMerchant => "smuggler",
        StationSecretKind.LoreShrine or StationSecretKind.CultRoom => "priest",
        _ => MegaStationText.ProfessionIds[random.NextInt(MegaStationText.ProfessionIds.Length)],
    };

    private static StationSecretRewardKind PickRewardKind(StationSecretKind kind, DeterministicRandom random)
    {
        int roll = random.NextInt(100);
        return kind switch
        {
            StationSecretKind.LockedVault => roll < 60 ? StationSecretRewardKind.ItemCache : StationSecretRewardKind.Credits,
            StationSecretKind.SmugglerCache => roll < 60 ? StationSecretRewardKind.ItemCache : StationSecretRewardKind.Credits,
            StationSecretKind.SecretMerchant => roll < 50 ? StationSecretRewardKind.Credits : StationSecretRewardKind.ItemCache,
            StationSecretKind.RiddleTerminal => roll < 60 ? StationSecretRewardKind.Blueprint : StationSecretRewardKind.Coordinates,
            StationSecretKind.LoreShrine => roll < 60 ? StationSecretRewardKind.LoreEntry : StationSecretRewardKind.Reputation,
            StationSecretKind.CultRoom => roll < 60 ? StationSecretRewardKind.LoreEntry : StationSecretRewardKind.Reputation,
            StationSecretKind.WrongDoor => roll < 50 ? StationSecretRewardKind.Coordinates : StationSecretRewardKind.Key,
            StationSecretKind.SecretDeck => roll < 60 ? StationSecretRewardKind.Blueprint : StationSecretRewardKind.ItemCache,
            StationSecretKind.GraffitiClue => roll < 50 ? StationSecretRewardKind.LoreEntry : StationSecretRewardKind.Coordinates,
            StationSecretKind.HiddenLift => StationSecretRewardKind.Coordinates,
            _ => roll < 40 ? StationSecretRewardKind.Credits : roll < 75 ? StationSecretRewardKind.ItemCache : StationSecretRewardKind.LoreEntry,
        };
    }

    private static string RewardLabelFor(StationSecretRewardKind kind, string hostName) => kind switch
    {
        StationSecretRewardKind.Credits => "Кошелёк с кредитами",
        StationSecretRewardKind.ItemCache => "Тайник с припасами",
        StationSecretRewardKind.LoreEntry => "Запись в дневник",
        StationSecretRewardKind.Blueprint => "Чертёж из архива",
        StationSecretRewardKind.Coordinates => "Координаты другой тайны",
        StationSecretRewardKind.Reputation => "Благодарность фракции",
        StationSecretRewardKind.Key => "Ключ от скрытой двери",
        _ => "Находка",
    };

    private static bool IsMandatoryService(StationServiceKind service)
    {
        for (int i = 0; i < MegaStationCatalog.MandatoryServices.Count; i++)
        {
            if (MegaStationCatalog.MandatoryServices[i] == service)
            {
                return true;
            }
        }

        return false;
    }

    private static List<StationSign> BuildSigns(List<StationDeck> decks, Func<int, StationRoom> roomLookup, int entryRoomId)
    {
        var signs = new List<StationSign>(decks.Count * 8);
        int signId = 0;
        for (int d = 0; d < decks.Count; d++)
        {
            StationDeck deck = decks[d];
            var normal = new List<StationRoom>(deck.RoomIds.Count);
            for (int i = 0; i < deck.RoomIds.Count; i++)
            {
                StationRoom room = roomLookup(deck.RoomIds[i]);
                if (!room.IsSecret)
                {
                    normal.Add(room);
                }
            }

            if (normal.Count == 0)
            {
                continue;
            }

            int hubId = -1;
            int refX = 0;
            int refY = 0;
            for (int i = 0; i < normal.Count; i++)
            {
                if (normal[i].Kind == MegaRoomKind.TransitHub)
                {
                    hubId = normal[i].Id;
                    refX = normal[i].CenterX;
                    refY = normal[i].CenterY;
                    break;
                }
            }

            if (hubId < 0)
            {
                for (int i = 0; i < normal.Count; i++)
                {
                    if (normal[i].Id == entryRoomId || normal[i].Kind == MegaRoomKind.Concourse)
                    {
                        hubId = normal[i].Id;
                        refX = normal[i].CenterX;
                        refY = normal[i].CenterY;
                        break;
                    }
                }
            }

            if (hubId < 0)
            {
                hubId = normal[0].Id;
                refX = normal[0].CenterX;
                refY = normal[0].CenterY;
            }

            var targets = new List<StationRoom>();
            for (int i = 0; i < normal.Count; i++)
            {
                StationRoom room = normal[i];
                if (room.Service.HasValue && IsMandatoryService(room.Service.Value))
                {
                    targets.Add(room);
                }
            }

            for (int i = 0; i < normal.Count && targets.Count < MaxSignsPerDeck; i++)
            {
                StationRoom room = normal[i];
                if (!room.Service.HasValue || IsMandatoryService(room.Service.Value) || targets.Contains(room))
                {
                    continue;
                }

                targets.Add(room);
            }

            for (int i = 0; i < targets.Count; i++)
            {
                StationRoom room = targets[i];
                string arrow = ArrowFor(room.CenterX - refX, room.CenterY - refY);
                string text = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1} · {2}",
                    arrow,
                    room.Definition.DisplayName.ToUpperInvariant(),
                    room.Code);
                signs.Add(new StationSign(signId++, d, room.Id, text, arrow, room.IconKey));
            }

            StationRoom hubRoom = roomLookup(hubId);
            if (hubRoom.Kind == MegaRoomKind.TransitHub)
            {
                string codes = string.Join(
                    "–",
                    new[] { decks[0].Code, decks[decks.Count - 1].Code });
                signs.Add(new StationSign(
                    signId++,
                    d,
                    hubId,
                    string.Format(CultureInfo.InvariantCulture, "↕ ЛИФТ · ПАЛУБЫ {0}", codes),
                    "↕",
                    "transit"));
            }
        }

        return signs;
    }

    private static string ArrowFor(int dx, int dy)
    {
        if (Math.Abs(dx) < 5 && Math.Abs(dy) < 5)
        {
            return "•";
        }

        if (Math.Abs(dx) >= Math.Abs(dy))
        {
            return dx >= 0 ? "→" : "←";
        }

        return dy >= 0 ? "↓" : "↑";
    }

    private static List<StationRumor> BuildRumors(
        List<StationSecret> secrets,
        StationRoom[] rooms,
        int entryRoomId,
        DeterministicRandom feedRandom)
    {
        var rumors = new List<StationRumor>(secrets.Count + 4);
        int rumorId = 0;
        StationRoom? bar = null;
        StationRoom? concourse = null;
        StationRoom? crew = null;
        for (int i = 0; i < rooms.Length; i++)
        {
            StationRoom room = rooms[i];
            if (room.IsSecret)
            {
                continue;
            }

            if (bar is null && room.Kind == MegaRoomKind.Bar)
            {
                bar = room;
            }
            else if (concourse is null && room.Kind == MegaRoomKind.Concourse)
            {
                concourse = room;
            }
            else if (crew is null && room.Kind == MegaRoomKind.CrewQuarters)
            {
                crew = room;
            }
        }

        int hubRoomId = bar?.Id ?? concourse?.Id ?? crew?.Id ?? entryRoomId;
        string source = bar is not null ? "бар" : concourse is not null ? "конкорс" : "кубрик";
        for (int i = 0; i < secrets.Count; i++)
        {
            StationSecret secret = secrets[i];
            rumors.Add(new StationRumor(rumorId++, hubRoomId, secret.Id, secret.RumorText, source));
        }

        int genericCount = 2 + feedRandom.NextInt(2);
        for (int g = 0; g < genericCount; g++)
        {
            string template = MegaStationText.GenericRumorTemplates[feedRandom.NextInt(MegaStationText.GenericRumorTemplates.Length)];
            StationRoom room = rooms[feedRandom.NextInt(rooms.Length)];
            string text = string.Format(CultureInfo.InvariantCulture, template, room.Name);
            string rumorSource = MegaStationText.RumorSources[feedRandom.NextInt(MegaStationText.RumorSources.Length)];
            rumors.Add(new StationRumor(rumorId++, room.IsSecret ? hubRoomId : room.Id, -1, text, rumorSource));
        }

        return rumors;
    }

    private static List<StationNewsItem> BuildNews(
        string stationName,
        StationRoom[] rooms,
        int entryRoomId,
        DeterministicRandom feedRandom)
    {
        var news = new List<StationNewsItem>(4);
        int count = 2 + feedRandom.NextInt(2);
        for (int i = 0; i < count; i++)
        {
            string template = MegaStationText.NewsTemplates[feedRandom.NextInt(MegaStationText.NewsTemplates.Length)];
            StationRoom room = rooms[feedRandom.NextInt(rooms.Length)];
            string roomName = room.IsSecret ? "технических тоннелях" : room.Name;
            string text = string.Format(CultureInfo.InvariantCulture, template, stationName, roomName);
            string headline = MegaStationText.NewsHeadlines[(i + feedRandom.NextInt(MegaStationText.NewsHeadlines.Length)) % MegaStationText.NewsHeadlines.Length];
            string tone = i % 3 == 0 ? "warning" : i % 3 == 1 ? "rumor" : "neutral";
            news.Add(new StationNewsItem(i, headline, text, tone));
        }

        _ = entryRoomId;
        return news;
    }
}
