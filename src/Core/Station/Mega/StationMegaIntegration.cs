using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.StationGen;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Сводка мега-станции для хаба, карты и тестов: идентичность, тир, население, размеры,
/// службы, тайны, привязка к текущему 3D-хабу и параметры стриминга.
/// </summary>
/// <remarks>
/// Строится детерминированно из готового <see cref="MegaStationPlan"/> и
/// <see cref="MegaStationHubPlan"/>; не содержит форматирования под конкретный UI-шрифт.
/// </remarks>
public sealed class StationMegaSummary
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс станции в системе.</summary>
    public int StationIndex { get; init; }

    /// <summary>Сид экземпляра станции (входит в стабильные ключи якорей).</summary>
    public ulong StationSeed { get; init; }

    /// <summary>Процедурное название станции.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Регистрационный код станции.</summary>
    public string RegistryCode { get; init; } = string.Empty;

    /// <summary>Стабильный ASCII-идентификатор типа станции.</summary>
    public string StationTypeId { get; init; } = string.Empty;

    /// <summary>Отображаемое название типа станции.</summary>
    public string StationTypeName { get; init; } = string.Empty;

    /// <summary>Тир станции (для стартовой станции — не ниже <see cref="MegaStationTier.Grand"/>).</summary>
    public MegaStationTier Tier { get; init; }

    /// <summary>Короткий русский титул тира для HUD/карты.</summary>
    public string TierTitle { get; init; } = string.Empty;

    /// <summary>Фракция станции.</summary>
    public FactionType Faction { get; init; }

    /// <summary>Культурный уклад станции.</summary>
    public SettlementCulture Culture { get; init; }

    /// <summary>Название религии станции.</summary>
    public string ReligionName { get; init; } = string.Empty;

    /// <summary>Уровень технологий 1..10.</summary>
    public int TechLevel { get; init; }

    /// <summary>Уровень богатства 1..10.</summary>
    public int Wealth { get; init; }

    /// <summary>Население станции.</summary>
    public int Population { get; init; }

    /// <summary>Число палуб (включая скрытую, если она есть).</summary>
    public int DeckCount { get; init; }

    /// <summary>Число комнат (включая скрытые).</summary>
    public int RoomCount { get; init; }

    /// <summary>Число обычных (не скрытых) комнат.</summary>
    public int PublicRoomCount { get; init; }

    /// <summary>Число скрытых/тайных комнат.</summary>
    public int HiddenRoomCount { get; init; }

    /// <summary>Число тайн станции.</summary>
    public int SecretCount { get; init; }

    /// <summary>Число различных служб в обычных комнатах.</summary>
    public int ServiceCount { get; init; }

    /// <summary>Число обязательных служб, найденных в плане.</summary>
    public int MandatoryServiceCount { get; init; }

    /// <summary>Идентификатор комнаты входа/дока.</summary>
    public int EntryRoomId { get; init; }

    /// <summary>Код комнаты входа/дока (например, <c>A-01</c>).</summary>
    public string EntryRoomCode { get; init; } = string.Empty;

    /// <summary>Название комнаты входа/дока.</summary>
    public string EntryRoomName { get; init; } = string.Empty;

    /// <summary>Число комнат, отображённых на зоны текущего 3D-хаба.</summary>
    public int MappedRoomCount { get; init; }

    /// <summary>Число комнат-якорей без визуальной оболочки в текущем 3D-хабе.</summary>
    public int AnchorRoomCount { get; init; }

    /// <summary>Число слотов-якорей интерактивов (с <c>HubInteractableId</c>).</summary>
    public int AnchorSlotCount { get; init; }

    /// <summary>Число слотов-якорей, уже существующих в текущем 3D-хабе.</summary>
    public int KnownAnchorSlotCount { get; init; }

    /// <summary>Истина, если обязательные зоны текущего 3D-хаба найдены в плане.</summary>
    public bool CanOpenCurrentHub { get; init; }

    /// <summary>Число чанков стриминга.</summary>
    public int ChunkCount { get; init; }

    /// <summary>Профиль качества стриминга плана.</summary>
    public StationQualityProfile Quality { get; init; }

    /// <summary>Бюджет активных комнат (LowSpec-бюджет обязателен для представления).</summary>
    public int ActiveRoomBudget { get; init; }

    /// <summary>Бюджет активных палуб.</summary>
    public int ActiveDeckBudget { get; init; }

    /// <summary>Максимум одновременно загруженных чанков.</summary>
    public int MaxLoadedChunks { get; init; }

    /// <summary>Размер чанка в комнатах.</summary>
    public int ChunkSize { get; init; }

    /// <summary>Лимит комнат LOD 0.</summary>
    public int Lod0RoomLimit { get; init; }
}

/// <summary>
/// Детерминированный резолвер мега-плана стартовой/текущей станции и сводки для хаба.
/// </summary>
/// <remarks>
/// <para>
/// Стартовая станция (первая система галактики 0 со станцией) и любой текущий хаб получают
/// мега-план тира <see cref="MegaStationTier.Grand"/> или <see cref="MegaStationTier.Megastructure"/>:
/// тир выбирается детерминированно из <c>(worldSeed, galaxyIndex, systemIndex, stationIndex)</c>
/// отдельным потоком <see cref="StartingTierPurpose"/> в изолированном пространстве сидов
/// <see cref="MegaStationSeeds"/>, поэтому результат воспроизводим между запусками и не сдвигает
/// golden-снимки симуляции.
/// </para>
/// <para>
/// Планы кэшируются через <see cref="MegaStationPlanCache"/>; кэш — только оптимизация,
/// повторная генерация даёт идентичный план.
/// </para>
/// </remarks>
public static class StationMegaIntegration
{
    /// <summary>Галактика стартовой станции (новая игра всегда начинается в галактике 0).</summary>
    public const int StartingGalaxyIndex = 0;

    /// <summary>Индекс стартовой станции в системе.</summary>
    public const int StartingStationIndex = 0;

    /// <summary>Назначение сида выбора тира стартовой/текущей станции (изолировано от прочих потоков).</summary>
    public const ulong StartingTierPurpose = 10;

    /// <summary>Вероятность тира <see cref="MegaStationTier.Megastructure"/> в процентах (остальное — <see cref="MegaStationTier.Grand"/>).</summary>
    public const int MegastructureChancePercent = 45;

    private static readonly MegaStationConfig LowSpecConfig = new() { Quality = StationQualityProfile.LowSpec };

    /// <summary>
    /// Возвращает настройки генерации для хаба: на LowSpec-профиле — урезанные бюджеты стриминга
    /// (<see cref="StationQualityProfile.LowSpec"/>), иначе <see cref="MegaStationConfig.Default"/>.
    /// Размеры станции (палубы/комнаты) от профиля качества не зависят.
    /// </summary>
    /// <param name="lowSpec">Истина на слабом устройстве/профиле LowSpec.</param>
    /// <returns>Настройки генерации для <see cref="CreateRequest"/>.</returns>
    public static MegaStationConfig ConfigFor(bool lowSpec) => lowSpec ? LowSpecConfig : MegaStationConfig.Default;

    /// <summary>
    /// Детерминированно выбирает крупный тир станции (Grand или Megastructure) по сиду и индексам.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0..255).</param>
    /// <param name="systemIndex">Индекс системы (0..4095).</param>
    /// <param name="stationIndex">Индекс станции в системе (0..1023).</param>
    /// <returns><see cref="MegaStationTier.Megastructure"/> или <see cref="MegaStationTier.Grand"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Индексы вне допустимых диапазонов.</exception>
    public static MegaStationTier SelectTier(ulong worldSeed, int galaxyIndex, int systemIndex, int stationIndex = 0)
    {
        ValidateIndices(galaxyIndex, systemIndex, stationIndex);
        ulong root = MegaStationSeeds.Root(worldSeed);
        ulong key = MegaStationSeeds.PackLocation(galaxyIndex, systemIndex);
        ulong hash = MegaStationSeeds.For(root, MegaStationDomain.Layout, key, StartingTierPurpose, stationIndex);
        var random = new DeterministicRandom(hash);
        return random.NextInt(100) < MegastructureChancePercent
            ? MegaStationTier.Megastructure
            : MegaStationTier.Grand;
    }

    /// <summary>
    /// Создаёт запрос мега-плана для текущей станции с гарантированно крупным тиром.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0..255).</param>
    /// <param name="systemIndex">Индекс системы (0..4095).</param>
    /// <param name="stationIndex">Индекс станции в системе (0..1023).</param>
    /// <param name="config">Настройки генерации; <see langword="null"/> — <see cref="MegaStationConfig.Default"/>.</param>
    /// <returns>Запрос с детерминированным тиром Grand/Megastructure.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Индексы вне допустимых диапазонов.</exception>
    public static MegaStationRequest CreateRequest(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int stationIndex = 0,
        MegaStationConfig? config = null)
    {
        ValidateIndices(galaxyIndex, systemIndex, stationIndex);
        return new MegaStationRequest
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            StationIndex = stationIndex,
            Tier = SelectTier(worldSeed, galaxyIndex, systemIndex, stationIndex),
            Config = config,
        };
    }

    /// <summary>
    /// Создаёт запрос мега-плана для стартовой станции (галактика 0, станция 0) с крупным тиром.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс стартовой системы (0..4095).</param>
    /// <param name="stationIndex">Индекс станции в системе (0..1023).</param>
    /// <param name="config">Настройки генерации; <see langword="null"/> — <see cref="MegaStationConfig.Default"/>.</param>
    /// <returns>Запрос стартовой станции.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Индексы вне допустимых диапазонов.</exception>
    public static MegaStationRequest CreateStartingRequest(
        ulong worldSeed,
        int systemIndex,
        int stationIndex = StartingStationIndex,
        MegaStationConfig? config = null)
        => CreateRequest(worldSeed, StartingGalaxyIndex, systemIndex, stationIndex, config);

    /// <summary>
    /// Возвращает (из кэша или генерирует) мега-план текущей станции; тир — Grand или Megastructure.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0..255).</param>
    /// <param name="systemIndex">Индекс системы (0..4095).</param>
    /// <param name="stationIndex">Индекс станции в системе (0..1023).</param>
    /// <param name="config">Настройки генерации; <see langword="null"/> — <see cref="MegaStationConfig.Default"/>.</param>
    /// <returns>Валидный детерминированный мега-план.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Индексы или настройки вне допустимых диапазонов.</exception>
    /// <exception cref="InvalidOperationException">Сгенерированный план не прошёл самопроверку.</exception>
    public static MegaStationPlan ResolveCurrentPlan(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int stationIndex = 0,
        MegaStationConfig? config = null)
        => MegaStationPlanCache.GetOrGenerate(CreateRequest(worldSeed, galaxyIndex, systemIndex, stationIndex, config));

    /// <summary>
    /// Возвращает (из кэша или генерирует) мега-план стартовой станции (галактика 0, станция 0);
    /// тир гарантированно Grand или Megastructure.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="systemIndex">Индекс стартовой системы (0..4095).</param>
    /// <param name="stationIndex">Индекс станции в системе (0..1023).</param>
    /// <param name="config">Настройки генерации; <see langword="null"/> — <see cref="MegaStationConfig.Default"/>.</param>
    /// <returns>Валидный детерминированный мега-план стартовой станции.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Индексы или настройки вне допустимых диапазонов.</exception>
    /// <exception cref="InvalidOperationException">Сгенерированный план не прошёл самопроверку.</exception>
    public static MegaStationPlan ResolveStartingPlan(
        ulong worldSeed,
        int systemIndex,
        int stationIndex = StartingStationIndex,
        MegaStationConfig? config = null)
        => ResolveCurrentPlan(worldSeed, StartingGalaxyIndex, systemIndex, stationIndex, config);

    /// <summary>
    /// Строит сводку станции для UI хаба по готовому плану (адаптер хаба вычисляется внутри).
    /// </summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <returns>Сводка с идентичностью, размерами, службами, тайнами и стримингом.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static StationMegaSummary BuildSummary(MegaStationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return BuildSummary(plan, MegaStationHubAdapter.Build(plan));
    }

    /// <summary>
    /// Строит сводку станции по плану и уже вычисленному плану адаптера хаба.
    /// </summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="hubPlan">Результат <see cref="MegaStationHubAdapter.Build"/> для этого плана.</param>
    /// <returns>Сводка с идентичностью, размерами, службами, тайнами и стримингом.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> или <paramref name="hubPlan"/> равен <see langword="null"/>.</exception>
    public static StationMegaSummary BuildSummary(MegaStationPlan plan, MegaStationHubPlan hubPlan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(hubPlan);

        var services = new HashSet<StationServiceKind>();
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (room.IsSecret)
            {
                continue;
            }

            if (room.Service.HasValue)
            {
                services.Add(room.Service.Value);
            }

            for (int s = 0; s < room.Services.Count; s++)
            {
                services.Add(room.Services[s]);
            }
        }

        int mandatoryFound = 0;
        for (int i = 0; i < MegaStationCatalog.MandatoryServices.Count; i++)
        {
            if (services.Contains(MegaStationCatalog.MandatoryServices[i]))
            {
                mandatoryFound++;
            }
        }

        StationRoom? entry = plan.FindRoom(plan.EntryRoomId);
        return new StationMegaSummary
        {
            WorldSeed = plan.WorldSeed,
            GalaxyIndex = plan.GalaxyIndex,
            SystemIndex = plan.SystemIndex,
            StationIndex = plan.StationIndex,
            StationSeed = plan.StationSeed,
            Name = plan.Name,
            RegistryCode = plan.RegistryCode,
            StationTypeId = plan.StationTypeId,
            StationTypeName = plan.StationTypeName,
            Tier = plan.Tier,
            TierTitle = TierTitle(plan.Tier),
            Faction = plan.Faction,
            Culture = plan.Culture,
            ReligionName = plan.ReligionName,
            TechLevel = plan.TechLevel,
            Wealth = plan.Wealth,
            Population = plan.Population,
            DeckCount = plan.Decks.Count,
            RoomCount = plan.Rooms.Count,
            PublicRoomCount = plan.PublicRoomCount,
            HiddenRoomCount = plan.SecretRoomCount,
            SecretCount = plan.Secrets.Count,
            ServiceCount = services.Count,
            MandatoryServiceCount = mandatoryFound,
            EntryRoomId = plan.EntryRoomId,
            EntryRoomCode = entry?.Code ?? string.Empty,
            EntryRoomName = entry?.Name ?? string.Empty,
            MappedRoomCount = hubPlan.MappedRoomCount,
            AnchorRoomCount = hubPlan.AnchorRoomCount,
            AnchorSlotCount = hubPlan.Anchors.Count,
            KnownAnchorSlotCount = hubPlan.KnownHubSlotCount,
            CanOpenCurrentHub = hubPlan.CanOpenCurrentHub,
            ChunkCount = plan.Streaming.Chunks.Count,
            Quality = plan.Streaming.Quality,
            ActiveRoomBudget = plan.Streaming.ActiveRoomBudget,
            ActiveDeckBudget = plan.Streaming.ActiveDeckBudget,
            MaxLoadedChunks = plan.Streaming.MaxLoadedChunks,
            ChunkSize = plan.Streaming.ChunkSize,
            Lod0RoomLimit = plan.Streaming.Lod0RoomLimit,
        };
    }

    /// <summary>Короткий русский титул тира станции для HUD/карты.</summary>
    /// <param name="tier">Тир станции.</param>
    /// <returns>Титул в нижнем регистре («крупная», «мегаструктура», …).</returns>
    public static string TierTitle(MegaStationTier tier) => tier switch
    {
        MegaStationTier.Outpost => "аванпост",
        MegaStationTier.Standard => "стандартная",
        MegaStationTier.Grand => "крупная",
        _ => "мегаструктура",
    };

    private static void ValidateIndices(int galaxyIndex, int systemIndex, int stationIndex)
    {
        if (galaxyIndex < 0 || galaxyIndex >= GalaxyGenerator.MaxGalaxyCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(galaxyIndex),
                galaxyIndex,
                $"Индекс галактики должен быть в диапазоне 0–{GalaxyGenerator.MaxGalaxyCount - 1}.");
        }

        if (systemIndex < 0 || systemIndex >= MegaStationGenerator.MaxSystemIndexExclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(systemIndex),
                systemIndex,
                $"Индекс системы должен быть в диапазоне 0–{MegaStationGenerator.MaxSystemIndexExclusive - 1}.");
        }

        if (stationIndex < 0 || stationIndex >= MegaStationGenerator.MaxStationIndexExclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stationIndex),
                stationIndex,
                $"Индекс станции должен быть в диапазоне 0–{MegaStationGenerator.MaxStationIndexExclusive - 1}.");
        }
    }
}
