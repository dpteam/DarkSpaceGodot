using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Сериализуемая запись планеты-сироты (планемо).</summary>
public sealed class PlanemoSaveEntry
{
    /// <summary>Стабильный идентификатор.</summary>
    public ulong Id { get; set; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор архетипа из каталога.</summary>
    public string? TypeId { get; set; }

    /// <summary>Идентификатор записи награды из каталога.</summary>
    public string? RewardId { get; set; }

    /// <summary>Привязка к пространству.</summary>
    public string? Anchor { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Номер слота.</summary>
    public int SlotIndex { get; set; }

    /// <summary>Имя объекта.</summary>
    public string? Name { get; set; }

    /// <summary>Описание объекта.</summary>
    public string? Description { get; set; }

    /// <summary>Биом (тип планеты).</summary>
    public string? Biome { get; set; }

    /// <summary>Редкость.</summary>
    public string? Rarity { get; set; }

    /// <summary>Тип атмосферы.</summary>
    public string? Atmosphere { get; set; }

    /// <summary>Битовая маска опасностей (<see cref="PlanemoHazard"/>).</summary>
    public int Hazards { get; set; }

    /// <summary>Есть ли остаточное тепло.</summary>
    public bool HasResidualHeat { get; set; }

    /// <summary>Можно ли садиться.</summary>
    public bool IsLandable { get; set; }

    /// <summary>Радиус, км.</summary>
    public double RadiusKm { get; set; }

    /// <summary>Гравитация, g.</summary>
    public double SurfaceGravityG { get; set; }

    /// <summary>Температура поверхности, K.</summary>
    public double SurfaceTemperatureKelvin { get; set; }

    /// <summary>Радиация, мЗв/ч.</summary>
    public double RadiationMillisievertsPerHour { get; set; }

    /// <summary>Геотермальный поток, Вт/м².</summary>
    public double GeothermalFluxWattsPerSquareMeter { get; set; }

    /// <summary>Итог 50/50-броска.</summary>
    public string? Outcome { get; set; }

    /// <summary>Тип награды.</summary>
    public string? RewardKind { get; set; }

    /// <summary>Текст награды.</summary>
    public string? RewardText { get; set; }

    /// <summary>Количество единиц лута.</summary>
    public int RewardQuantity { get; set; }

    /// <summary>Идентификатор предмета лута.</summary>
    public int RewardItemId { get; set; }

    /// <summary>Позиция X, AU.</summary>
    public double PositionX { get; set; }

    /// <summary>Позиция Y, AU.</summary>
    public double PositionY { get; set; }

    /// <summary>Позиция Z, AU.</summary>
    public double PositionZ { get; set; }

    /// <summary>Скорость X, AU/с.</summary>
    public double VelocityX { get; set; }

    /// <summary>Скорость Y, AU/с.</summary>
    public double VelocityY { get; set; }

    /// <summary>Скорость Z, AU/с.</summary>
    public double VelocityZ { get; set; }

    /// <summary>Объект открыт.</summary>
    public bool Discovered { get; set; }

    /// <summary>Объект заявлен/посещён.</summary>
    public bool Claimed { get; set; }

    /// <summary>Игровая секунда первого обнаружения.</summary>
    public long FirstSeenGameSecond { get; set; }
}

/// <summary>Сериализуемая запись структуры/руины.</summary>
public sealed class StructureSaveEntry
{
    /// <summary>Стабильный идентификатор.</summary>
    public ulong Id { get; set; }

    /// <summary>Производный сид.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор типа из каталога.</summary>
    public string? TypeId { get; set; }

    /// <summary>Имя/обозначение.</summary>
    public string? Name { get; set; }

    /// <summary>Описание.</summary>
    public string? Description { get; set; }

    /// <summary>История места.</summary>
    public string? Story { get; set; }

    /// <summary>Тип структуры.</summary>
    public string? Kind { get; set; }

    /// <summary>Состояние.</summary>
    public string? Condition { get; set; }

    /// <summary>Битовая маска опасностей (<see cref="StructureHazard"/>).</summary>
    public int Hazards { get; set; }

    /// <summary>Вид лута.</summary>
    public string? LootKind { get; set; }

    /// <summary>Идентификатор предмета лута.</summary>
    public int LootItemId { get; set; }

    /// <summary>Количество лута.</summary>
    public int LootQuantity { get; set; }

    /// <summary>Текст лута.</summary>
    public string? LootText { get; set; }

    /// <summary>Исследовательская ценность (0..100).</summary>
    public int ResearchValue { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс тела.</summary>
    public int BodyIndex { get; set; }

    /// <summary>Биом.</summary>
    public string? Biome { get; set; }

    /// <summary>Номер слота на теле.</summary>
    public int SiteIndex { get; set; }

    /// <summary>Широта, градусы.</summary>
    public double LatitudeDeg { get; set; }

    /// <summary>Долгота, градусы.</summary>
    public double LongitudeDeg { get; set; }

    /// <summary>Направление X.</summary>
    public double DirectionX { get; set; }

    /// <summary>Направление Y.</summary>
    public double DirectionY { get; set; }

    /// <summary>Направление Z.</summary>
    public double DirectionZ { get; set; }

    /// <summary>Радиус пятна, м.</summary>
    public double RadiusMeters { get; set; }

    /// <summary>Высота, м.</summary>
    public double HeightMeters { get; set; }

    /// <summary>Структура обнаружена.</summary>
    public bool Discovered { get; set; }

    /// <summary>Лут изъят.</summary>
    public bool Looted { get; set; }
}

/// <summary>Сериализуемая реплика местного жителя.</summary>
public sealed class SettlementReactionLineSaveEntry
{
    /// <summary>Роль говорящего.</summary>
    public string? SpeakerRole { get; set; }

    /// <summary>Тон реплики.</summary>
    public string? Tone { get; set; }

    /// <summary>Текст реплики.</summary>
    public string? Text { get; set; }
}

/// <summary>Сериализуемая запись поселения.</summary>
public sealed class SettlementSaveEntry
{
    /// <summary>Стабильный идентификатор.</summary>
    public ulong Id { get; set; }

    /// <summary>Производный сид.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор типа из каталога.</summary>
    public string? TypeId { get; set; }

    /// <summary>Имя поселения.</summary>
    public string? Name { get; set; }

    /// <summary>Описание.</summary>
    public string? Description { get; set; }

    /// <summary>Тип поселения.</summary>
    public string? Kind { get; set; }

    /// <summary>Технологический уровень.</summary>
    public string? TechLevel { get; set; }

    /// <summary>Культура.</summary>
    public string? Culture { get; set; }

    /// <summary>Отображаемое имя культуры.</summary>
    public string? CultureName { get; set; }

    /// <summary>Экономика.</summary>
    public string? Economy { get; set; }

    /// <summary>Население.</summary>
    public long Population { get; set; }

    /// <summary>Название языка.</summary>
    public string? LanguageName { get; set; }

    /// <summary>Приветствие на местном языке.</summary>
    public string? LanguageGreeting { get; set; }

    /// <summary>Перевод приветствия.</summary>
    public string? LanguageGreetingTranslation { get; set; }

    /// <summary>Название соцсети.</summary>
    public string? SocialNetworkName { get; set; }

    /// <summary>Назначение соцсети.</summary>
    public string? SocialNetworkPurpose { get; set; }

    /// <summary>Тип реакции местных.</summary>
    public string? ReactionKind { get; set; }

    /// <summary>Отношение местных.</summary>
    public string? Disposition { get; set; }

    /// <summary>Подсказка репутации (−1000…+1000).</summary>
    public int ReputationDeltaHint { get; set; }

    /// <summary>Реплики местных.</summary>
    public List<SettlementReactionLineSaveEntry>? ReactionLines { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс тела.</summary>
    public int BodyIndex { get; set; }

    /// <summary>Биом.</summary>
    public string? Biome { get; set; }

    /// <summary>Номер слота на теле.</summary>
    public int SiteIndex { get; set; }

    /// <summary>Руины поселения.</summary>
    public bool IsRuin { get; set; }

    /// <summary>Поселение на орбите.</summary>
    public bool IsOrbital { get; set; }

    /// <summary>Широта, градусы.</summary>
    public double LatitudeDeg { get; set; }

    /// <summary>Долгота, градусы.</summary>
    public double LongitudeDeg { get; set; }

    /// <summary>Направление X.</summary>
    public double DirectionX { get; set; }

    /// <summary>Направление Y.</summary>
    public double DirectionY { get; set; }

    /// <summary>Направление Z.</summary>
    public double DirectionZ { get; set; }

    /// <summary>Радиус орбиты, км.</summary>
    public double OrbitRadiusKm { get; set; }

    /// <summary>Поселение обнаружено.</summary>
    public bool Discovered { get; set; }

    /// <summary>Поселение посещено.</summary>
    public bool Visited { get; set; }

    /// <summary>Репутация у поселения, промилле (−1000…+1000).</summary>
    public int ReputationPermille { get; set; }
}

/// <summary>
/// Сохраняемое состояние модуля «Планетные диковины» Phase 0 (планемо, структуры, поселения).
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase с инвариантной культурой. Схема модуля версионируется отдельно
/// от <c>SimulationSnapshot</c> и <c>SaveGame</c>. Массивы <see cref="Planemos"/>,
/// <see cref="Structures"/> и <see cref="Settlements"/> обязательны (могут быть пустыми).
/// </para>
/// <para>
/// При чтении выполняется валидация и нормализация: версия схемы и перечисления должны быть
/// корректными, идентификаторы типов — существовать в каталогах, числа — конечными; числовые
/// значения вне поддерживаемых пределов прижимаются (население, репутация, координаты,
/// исследовательская ценность, количество лута, радиусы). Структурные повреждения
/// (неизвестный тип, битый enum, нечисловое значение, <c>null</c> вместо массива) дают
/// <see cref="InvalidDataException"/>.
/// </para>
/// </remarks>
public sealed class PlanetsExtraSaveState
{
    /// <summary>Текущая версия схемы модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимально поддерживаемое население при чтении сейва.</summary>
    public const long MaxPopulationSupported = 2_000_000_000_000L;

    /// <summary>Максимальный радиус орбиты колонии при чтении сейва, км.</summary>
    public const double MaxOrbitRadiusKmSupported = 10_000_000.0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Снимки планет-сирот (обязателен в JSON).</summary>
    public List<PlanemoSaveEntry>? Planemos { get; set; }

    /// <summary>Структуры и руины (обязателен в JSON).</summary>
    public List<StructureSaveEntry>? Structures { get; set; }

    /// <summary>Поселения (обязателен в JSON).</summary>
    public List<SettlementSaveEntry>? Settlements { get; set; }

    /// <summary>Создаёт состояние из наборов снимков и экземпляров.</summary>
    /// <param name="planemos">Снимки планет-сирот или <see langword="null"/>.</param>
    /// <param name="structures">Структуры или <see langword="null"/>.</param>
    /// <param name="settlements">Поселения или <see langword="null"/>.</param>
    public static PlanetsExtraSaveState Capture(
        IEnumerable<PlanemoSnapshot>? planemos = null,
        IEnumerable<StructureInstance>? structures = null,
        IEnumerable<SettlementInstance>? settlements = null)
    {
        var state = new PlanetsExtraSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Planemos = [],
            Structures = [],
            Settlements = [],
        };

        if (planemos is not null)
        {
            foreach (PlanemoSnapshot snapshot in planemos)
            {
                ArgumentNullException.ThrowIfNull(snapshot);
                state.Planemos.Add(ToEntry(snapshot));
            }
        }

        if (structures is not null)
        {
            foreach (StructureInstance structure in structures)
            {
                ArgumentNullException.ThrowIfNull(structure);
                state.Structures.Add(ToEntry(structure));
            }
        }

        if (settlements is not null)
        {
            foreach (SettlementInstance settlement in settlements)
            {
                ArgumentNullException.ThrowIfNull(settlement);
                state.Settlements.Add(ToEntry(settlement));
            }
        }

        return state;
    }

    /// <summary>Восстанавливает снимки планет-сирот с валидацией и нормализацией.</summary>
    /// <exception cref="InvalidDataException">Если состояние повреждено.</exception>
    public IReadOnlyList<PlanemoSnapshot> ToPlanemos()
    {
        Validate();
        var result = new List<PlanemoSnapshot>(Planemos!.Count);
        for (int i = 0; i < Planemos.Count; i++)
        {
            result.Add(FromEntry(Planemos[i]));
        }

        return result;
    }

    /// <summary>Восстанавливает структуры с валидацией и нормализацией.</summary>
    /// <exception cref="InvalidDataException">Если состояние повреждено.</exception>
    public IReadOnlyList<StructureInstance> ToStructures()
    {
        Validate();
        var result = new List<StructureInstance>(Structures!.Count);
        for (int i = 0; i < Structures.Count; i++)
        {
            result.Add(FromEntry(Structures[i]));
        }

        return result;
    }

    /// <summary>Восстанавливает поселения с валидацией и нормализацией.</summary>
    /// <exception cref="InvalidDataException">Если состояние повреждено.</exception>
    public IReadOnlyList<SettlementInstance> ToSettlements()
    {
        Validate();
        var result = new List<SettlementInstance>(Settlements!.Count);
        for (int i = 0; i < Settlements.Count; i++)
        {
            result.Add(FromEntry(Settlements[i]));
        }

        return result;
    }

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние не проходит валидацию.</exception>
    public static string ToJson(PlanetsExtraSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Validate();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в JSON camelCase.</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(PlanetsExtraSaveState)"/>.</param>
    public static PlanetsExtraSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение планетных диковин.");
        }

        PlanetsExtraSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<PlanetsExtraSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение планетных диковин повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение планетных диковин имеет неподдерживаемый формат.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("Сохранение планетных диковин не содержит состояния.");
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и валиден.</returns>
    public static bool TryFromJson(string? json, out PlanetsExtraSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Валидирует состояние и бросает <see cref="InvalidDataException"/> при ошибке.</summary>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы сохранения планетных диковин: {SchemaVersion}.");
        }

        if (Planemos == null || Structures == null || Settlements == null)
        {
            throw new InvalidDataException(
                "Сохранение планетных диковин должно содержать массивы planemos, structures и settlements.");
        }

        var planemoIds = new HashSet<ulong>();
        for (int i = 0; i < Planemos.Count; i++)
        {
            PlanemoSaveEntry? entry = Planemos[i];
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись планеты-сироты в сохранении.");
            }

            ValidatePlanemoEntry(entry);
            if (!planemoIds.Add(entry.Id))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор планеты-сироты: {entry.Id}.");
            }
        }

        var structureKeys = new HashSet<(int, int, int, int)>();
        for (int i = 0; i < Structures.Count; i++)
        {
            StructureSaveEntry? entry = Structures[i];
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись структуры в сохранении.");
            }

            ValidateStructureEntry(entry);
            if (!structureKeys.Add((entry.GalaxyIndex, entry.SystemIndex, entry.BodyIndex, entry.SiteIndex)))
            {
                throw new InvalidDataException(
                    $"Дублирующийся слот структуры: {entry.GalaxyIndex}/{entry.SystemIndex}/{entry.BodyIndex}/{entry.SiteIndex}.");
            }
        }

        var settlementKeys = new HashSet<(int, int, int, int)>();
        for (int i = 0; i < Settlements.Count; i++)
        {
            SettlementSaveEntry? entry = Settlements[i];
            if (entry == null)
            {
                throw new InvalidDataException("Пустая запись поселения в сохранении.");
            }

            ValidateSettlementEntry(entry);
            if (!settlementKeys.Add((entry.GalaxyIndex, entry.SystemIndex, entry.BodyIndex, entry.SiteIndex)))
            {
                throw new InvalidDataException(
                    $"Дублирующийся слот поселения: {entry.GalaxyIndex}/{entry.SystemIndex}/{entry.BodyIndex}/{entry.SiteIndex}.");
            }
        }
    }

    private static PlanemoSaveEntry ToEntry(PlanemoSnapshot snapshot)
    {
        PlanemoInstance item = snapshot.Planemo;
        return new PlanemoSaveEntry
        {
            Id = item.Id,
            Seed = item.Seed,
            TypeId = item.TypeId,
            RewardId = item.RewardId,
            Anchor = item.Anchor.ToString(),
            GalaxyIndex = item.GalaxyIndex,
            SystemIndex = item.SystemIndex,
            SlotIndex = item.SlotIndex,
            Name = item.Name,
            Description = item.Description,
            Biome = item.Biome.ToString(),
            Rarity = item.Rarity.ToString(),
            Atmosphere = item.Atmosphere.ToString(),
            Hazards = (int)item.Hazards,
            HasResidualHeat = item.HasResidualHeat,
            IsLandable = item.IsLandable,
            RadiusKm = item.RadiusKm,
            SurfaceGravityG = item.SurfaceGravityG,
            SurfaceTemperatureKelvin = item.SurfaceTemperatureKelvin,
            RadiationMillisievertsPerHour = item.RadiationMillisievertsPerHour,
            GeothermalFluxWattsPerSquareMeter = item.GeothermalFluxWattsPerSquareMeter,
            Outcome = item.Outcome.ToString(),
            RewardKind = item.RewardKind.ToString(),
            RewardText = item.RewardText,
            RewardQuantity = item.RewardQuantity,
            RewardItemId = item.RewardItemId,
            PositionX = item.PositionAu.X,
            PositionY = item.PositionAu.Y,
            PositionZ = item.PositionAu.Z,
            VelocityX = item.VelocityAuPerSecond.X,
            VelocityY = item.VelocityAuPerSecond.Y,
            VelocityZ = item.VelocityAuPerSecond.Z,
            Discovered = snapshot.Discovered,
            Claimed = snapshot.Claimed,
            FirstSeenGameSecond = snapshot.FirstSeenGameSecond,
        };
    }

    private static PlanemoSnapshot FromEntry(PlanemoSaveEntry entry)
    {
        PlanemoDefinition definition = PlanemoCatalog.FindPlanemo(entry.TypeId)
            ?? throw new InvalidDataException($"Неизвестный архетип планеты-сироты: {entry.TypeId}.");
        PlanemoRewardDefinition reward = PlanemoCatalog.FindReward(entry.RewardId)
            ?? throw new InvalidDataException($"Неизвестная награда планеты-сироты: {entry.RewardId}.");
        PlanemoAnchor anchor = ParseEnum<PlanemoAnchor>(entry.Anchor, nameof(entry.Anchor));
        PlanetType biome = ParseEnum<PlanetType>(entry.Biome, nameof(entry.Biome));
        PlanemoRarity rarity = ParseEnum<PlanemoRarity>(entry.Rarity, nameof(entry.Rarity));
        PlanemoAtmosphereKind atmosphere = ParseEnum<PlanemoAtmosphereKind>(
            entry.Atmosphere,
            nameof(entry.Atmosphere));
        PlanemoOutcome outcome = ParseEnum<PlanemoOutcome>(entry.Outcome, nameof(entry.Outcome));
        PlanemoRewardKind rewardKind = ParseEnum<PlanemoRewardKind>(entry.RewardKind, nameof(entry.RewardKind));
        PlanemoHazard hazards = ParseFlags<PlanemoHazard>(entry.Hazards, nameof(entry.Hazards));

        var item = new PlanemoInstance
        {
            Id = entry.Id,
            Seed = entry.Seed,
            TypeId = definition.Id,
            RewardId = reward.Id,
            Anchor = anchor,
            GalaxyIndex = entry.GalaxyIndex,
            SystemIndex = entry.SystemIndex,
            SlotIndex = Math.Max(0, entry.SlotIndex),
            Name = entry.Name ?? string.Empty,
            Description = entry.Description ?? string.Empty,
            Biome = biome,
            Rarity = rarity,
            Atmosphere = atmosphere,
            Hazards = hazards,
            HasResidualHeat = entry.HasResidualHeat,
            IsLandable = entry.IsLandable,
            RadiusKm = ClampFinite(entry.RadiusKm, 1.0, 1_000_000.0, nameof(entry.RadiusKm)),
            SurfaceGravityG = ClampFinite(entry.SurfaceGravityG, 0.0, 1_000.0, nameof(entry.SurfaceGravityG)),
            SurfaceTemperatureKelvin = ClampFinite(
                entry.SurfaceTemperatureKelvin,
                0.0,
                1_000_000.0,
                nameof(entry.SurfaceTemperatureKelvin)),
            RadiationMillisievertsPerHour = ClampFinite(
                entry.RadiationMillisievertsPerHour,
                0.0,
                1_000_000.0,
                nameof(entry.RadiationMillisievertsPerHour)),
            GeothermalFluxWattsPerSquareMeter = ClampFinite(
                entry.GeothermalFluxWattsPerSquareMeter,
                0.0,
                1_000_000.0,
                nameof(entry.GeothermalFluxWattsPerSquareMeter)),
            Outcome = outcome,
            RewardKind = rewardKind,
            RewardText = entry.RewardText ?? string.Empty,
            RewardQuantity = Math.Clamp(entry.RewardQuantity, 0, 1_000_000),
            RewardItemId = NormalizeItemId(entry.RewardItemId),
            PositionAu = new Vector3D(
                RequireFinite(entry.PositionX, nameof(entry.PositionX)),
                RequireFinite(entry.PositionY, nameof(entry.PositionY)),
                RequireFinite(entry.PositionZ, nameof(entry.PositionZ))),
            VelocityAuPerSecond = new Vector3D(
                RequireFinite(entry.VelocityX, nameof(entry.VelocityX)),
                RequireFinite(entry.VelocityY, nameof(entry.VelocityY)),
                RequireFinite(entry.VelocityZ, nameof(entry.VelocityZ))),
        };

        return new PlanemoSnapshot
        {
            Planemo = item,
            Discovered = entry.Discovered,
            Claimed = entry.Claimed,
            FirstSeenGameSecond = Math.Max(0L, entry.FirstSeenGameSecond),
        };
    }

    private static StructureSaveEntry ToEntry(StructureInstance structure)
    {
        return new StructureSaveEntry
        {
            Id = structure.Id,
            Seed = structure.Seed,
            TypeId = structure.TypeId,
            Name = structure.Name,
            Description = structure.Description,
            Story = structure.Story,
            Kind = structure.Kind.ToString(),
            Condition = structure.Condition.ToString(),
            Hazards = (int)structure.Hazards,
            LootKind = structure.LootKind.ToString(),
            LootItemId = structure.LootItemId,
            LootQuantity = structure.LootQuantity,
            LootText = structure.LootText,
            ResearchValue = structure.ResearchValue,
            GalaxyIndex = structure.GalaxyIndex,
            SystemIndex = structure.SystemIndex,
            BodyIndex = structure.BodyIndex,
            Biome = structure.Biome.ToString(),
            SiteIndex = structure.SiteIndex,
            LatitudeDeg = structure.LatitudeDeg,
            LongitudeDeg = structure.LongitudeDeg,
            DirectionX = structure.Direction.X,
            DirectionY = structure.Direction.Y,
            DirectionZ = structure.Direction.Z,
            RadiusMeters = structure.RadiusMeters,
            HeightMeters = structure.HeightMeters,
            Discovered = structure.Discovered,
            Looted = structure.Looted,
        };
    }

    private static StructureInstance FromEntry(StructureSaveEntry entry)
    {
        StructureDefinition definition = StructureCatalog.Find(entry.TypeId)
            ?? throw new InvalidDataException($"Неизвестный тип структуры: {entry.TypeId}.");
        StructureKind kind = ParseEnum<StructureKind>(entry.Kind, nameof(entry.Kind));
        if (kind != definition.Kind)
        {
            throw new InvalidDataException(
                $"Тип структуры {definition.Id} не соответствует виду {kind}.");
        }

        StructureCondition condition = ParseEnum<StructureCondition>(entry.Condition, nameof(entry.Condition));
        StructureHazard hazards = ParseFlags<StructureHazard>(entry.Hazards, nameof(entry.Hazards));
        StructureLootKind lootKind = ParseEnum<StructureLootKind>(entry.LootKind, nameof(entry.LootKind));
        PlanetType biome = ParseEnum<PlanetType>(entry.Biome, nameof(entry.Biome));
        double directionX = RequireFinite(entry.DirectionX, nameof(entry.DirectionX));
        double directionY = RequireFinite(entry.DirectionY, nameof(entry.DirectionY));
        double directionZ = RequireFinite(entry.DirectionZ, nameof(entry.DirectionZ));
        var direction = NormalizeDirection(directionX, directionY, directionZ, nameof(entry.DirectionX));

        return new StructureInstance
        {
            Id = entry.Id,
            Seed = entry.Seed,
            TypeId = definition.Id,
            Name = entry.Name ?? string.Empty,
            Description = entry.Description ?? string.Empty,
            Story = entry.Story ?? string.Empty,
            Kind = kind,
            Condition = condition,
            Hazards = hazards,
            LootKind = lootKind,
            LootItemId = NormalizeItemId(entry.LootItemId),
            LootQuantity = Math.Clamp(entry.LootQuantity, 0, 1_000_000),
            LootText = entry.LootText ?? string.Empty,
            ResearchValue = Math.Clamp(entry.ResearchValue, 0, 100),
            GalaxyIndex = entry.GalaxyIndex,
            SystemIndex = entry.SystemIndex,
            BodyIndex = entry.BodyIndex,
            Biome = biome,
            SiteIndex = Math.Max(0, entry.SiteIndex),
            LatitudeDeg = ClampFinite(entry.LatitudeDeg, -90.0, 90.0, nameof(entry.LatitudeDeg)),
            LongitudeDeg = ClampFinite(entry.LongitudeDeg, -180.0, 180.0, nameof(entry.LongitudeDeg)),
            Direction = direction,
            RadiusMeters = ClampFinite(entry.RadiusMeters, 0.1, 1_000_000.0, nameof(entry.RadiusMeters)),
            HeightMeters = ClampFinite(entry.HeightMeters, 0.0, 1_000_000.0, nameof(entry.HeightMeters)),
            Discovered = entry.Discovered,
            Looted = entry.Looted,
        };
    }

    private static SettlementSaveEntry ToEntry(SettlementInstance settlement)
    {
        var lines = new List<SettlementReactionLineSaveEntry>(settlement.ReactionLines.Count);
        for (int i = 0; i < settlement.ReactionLines.Count; i++)
        {
            SettlementReactionLine line = settlement.ReactionLines[i];
            lines.Add(new SettlementReactionLineSaveEntry
            {
                SpeakerRole = line.SpeakerRole,
                Tone = line.Tone.ToString(),
                Text = line.Text,
            });
        }

        return new SettlementSaveEntry
        {
            Id = settlement.Id,
            Seed = settlement.Seed,
            TypeId = settlement.TypeId,
            Name = settlement.Name,
            Description = settlement.Description,
            Kind = settlement.Kind.ToString(),
            TechLevel = settlement.TechLevel.ToString(),
            Culture = settlement.Culture.ToString(),
            CultureName = settlement.CultureName,
            Economy = settlement.Economy.ToString(),
            Population = settlement.Population,
            LanguageName = settlement.LanguageName,
            LanguageGreeting = settlement.LanguageGreeting,
            LanguageGreetingTranslation = settlement.LanguageGreetingTranslation,
            SocialNetworkName = settlement.SocialNetworkName,
            SocialNetworkPurpose = settlement.SocialNetworkPurpose,
            ReactionKind = settlement.ReactionKind.ToString(),
            Disposition = settlement.Disposition.ToString(),
            ReputationDeltaHint = settlement.ReputationDeltaHint,
            ReactionLines = lines,
            GalaxyIndex = settlement.GalaxyIndex,
            SystemIndex = settlement.SystemIndex,
            BodyIndex = settlement.BodyIndex,
            Biome = settlement.Biome.ToString(),
            SiteIndex = settlement.SiteIndex,
            IsRuin = settlement.IsRuin,
            IsOrbital = settlement.IsOrbital,
            LatitudeDeg = settlement.LatitudeDeg,
            LongitudeDeg = settlement.LongitudeDeg,
            DirectionX = settlement.Direction.X,
            DirectionY = settlement.Direction.Y,
            DirectionZ = settlement.Direction.Z,
            OrbitRadiusKm = settlement.OrbitRadiusKm,
            Discovered = settlement.Discovered,
            Visited = settlement.Visited,
            ReputationPermille = settlement.ReputationPermille,
        };
    }

    private static SettlementInstance FromEntry(SettlementSaveEntry entry)
    {
        SettlementKindDefinition definition = SettlementCatalog.FindKind(entry.TypeId)
            ?? throw new InvalidDataException($"Неизвестный тип поселения: {entry.TypeId}.");
        SettlementKind kind = ParseEnum<SettlementKind>(entry.Kind, nameof(entry.Kind));
        if (kind != definition.Kind)
        {
            throw new InvalidDataException(
                $"Тип поселения {definition.Id} не соответствует виду {kind}.");
        }

        SettlementTechLevel techLevel = ParseEnum<SettlementTechLevel>(entry.TechLevel, nameof(entry.TechLevel));
        SettlementCulture culture = ParseEnum<SettlementCulture>(entry.Culture, nameof(entry.Culture));
        EconomyType economy = ParseEnum<EconomyType>(entry.Economy, nameof(entry.Economy));
        SettlementReactionKind reactionKind = ParseEnum<SettlementReactionKind>(
            entry.ReactionKind,
            nameof(entry.ReactionKind));
        SettlementDisposition disposition = ParseEnum<SettlementDisposition>(
            entry.Disposition,
            nameof(entry.Disposition));
        PlanetType biome = ParseEnum<PlanetType>(entry.Biome, nameof(entry.Biome));

        if (entry.ReactionLines == null)
        {
            throw new InvalidDataException("Запись поселения не содержит списка реплик.");
        }

        var lines = new List<SettlementReactionLine>(entry.ReactionLines.Count);
        for (int i = 0; i < entry.ReactionLines.Count; i++)
        {
            SettlementReactionLineSaveEntry? line = entry.ReactionLines[i];
            if (line == null)
            {
                throw new InvalidDataException("Пустая реплика в записи поселения.");
            }

            lines.Add(new SettlementReactionLine
            {
                SpeakerRole = line.SpeakerRole ?? string.Empty,
                Tone = ParseEnum<DialogueTone>(line.Tone, nameof(line.Tone)),
                Text = line.Text ?? string.Empty,
            });
        }

        double directionX = RequireFinite(entry.DirectionX, nameof(entry.DirectionX));
        double directionY = RequireFinite(entry.DirectionY, nameof(entry.DirectionY));
        double directionZ = RequireFinite(entry.DirectionZ, nameof(entry.DirectionZ));
        Vector3D direction;
        if (entry.IsOrbital)
        {
            direction = Vector3D.Zero;
        }
        else
        {
            direction = NormalizeDirection(directionX, directionY, directionZ, nameof(entry.DirectionX));
        }

        return new SettlementInstance
        {
            Id = entry.Id,
            Seed = entry.Seed,
            TypeId = definition.Id,
            Name = entry.Name ?? string.Empty,
            Description = entry.Description ?? string.Empty,
            Kind = kind,
            TechLevel = techLevel,
            Culture = culture,
            CultureName = entry.CultureName ?? SettlementCatalog.CultureDisplayName(culture),
            Economy = economy,
            Population = Math.Clamp(entry.Population, 0L, MaxPopulationSupported),
            LanguageName = entry.LanguageName ?? string.Empty,
            LanguageGreeting = entry.LanguageGreeting ?? string.Empty,
            LanguageGreetingTranslation = entry.LanguageGreetingTranslation ?? string.Empty,
            SocialNetworkName = entry.SocialNetworkName ?? string.Empty,
            SocialNetworkPurpose = entry.SocialNetworkPurpose ?? string.Empty,
            ReactionKind = reactionKind,
            Disposition = disposition,
            ReputationDeltaHint = Math.Clamp(entry.ReputationDeltaHint, -1000, 1000),
            ReactionLines = lines,
            GalaxyIndex = entry.GalaxyIndex,
            SystemIndex = entry.SystemIndex,
            BodyIndex = entry.BodyIndex,
            Biome = biome,
            SiteIndex = Math.Max(0, entry.SiteIndex),
            IsRuin = entry.IsRuin,
            IsOrbital = entry.IsOrbital,
            LatitudeDeg = ClampFinite(entry.LatitudeDeg, -90.0, 90.0, nameof(entry.LatitudeDeg)),
            LongitudeDeg = ClampFinite(entry.LongitudeDeg, -180.0, 180.0, nameof(entry.LongitudeDeg)),
            Direction = direction,
            OrbitRadiusKm = ClampFinite(entry.OrbitRadiusKm, 0.0, MaxOrbitRadiusKmSupported, nameof(entry.OrbitRadiusKm)),
            Discovered = entry.Discovered,
            Visited = entry.Visited,
            ReputationPermille = Math.Clamp(entry.ReputationPermille, -1000, 1000),
        };
    }

    private static void ValidatePlanemoEntry(PlanemoSaveEntry entry)
    {
        RequireKnown(PlanemoCatalog.FindPlanemo(entry.TypeId) != null, "архетип планеты-сироты", entry.TypeId);
        RequireKnown(PlanemoCatalog.FindReward(entry.RewardId) != null, "награда планеты-сироты", entry.RewardId);
        ParseEnum<PlanemoAnchor>(entry.Anchor, nameof(entry.Anchor));
        ParseEnum<PlanetType>(entry.Biome, nameof(entry.Biome));
        ParseEnum<PlanemoRarity>(entry.Rarity, nameof(entry.Rarity));
        ParseEnum<PlanemoAtmosphereKind>(entry.Atmosphere, nameof(entry.Atmosphere));
        ParseEnum<PlanemoOutcome>(entry.Outcome, nameof(entry.Outcome));
        ParseEnum<PlanemoRewardKind>(entry.RewardKind, nameof(entry.RewardKind));
        ParseFlags<PlanemoHazard>(entry.Hazards, nameof(entry.Hazards));
        RequireFinite(entry.RadiusKm, nameof(entry.RadiusKm));
        RequireFinite(entry.SurfaceGravityG, nameof(entry.SurfaceGravityG));
        RequireFinite(entry.SurfaceTemperatureKelvin, nameof(entry.SurfaceTemperatureKelvin));
        RequireFinite(entry.RadiationMillisievertsPerHour, nameof(entry.RadiationMillisievertsPerHour));
        RequireFinite(entry.GeothermalFluxWattsPerSquareMeter, nameof(entry.GeothermalFluxWattsPerSquareMeter));
        RequireFinite(entry.PositionX, nameof(entry.PositionX));
        RequireFinite(entry.PositionY, nameof(entry.PositionY));
        RequireFinite(entry.PositionZ, nameof(entry.PositionZ));
        RequireFinite(entry.VelocityX, nameof(entry.VelocityX));
        RequireFinite(entry.VelocityY, nameof(entry.VelocityY));
        RequireFinite(entry.VelocityZ, nameof(entry.VelocityZ));
    }

    private static void ValidateStructureEntry(StructureSaveEntry entry)
    {
        StructureDefinition definition = StructureCatalog.Find(entry.TypeId)
            ?? throw new InvalidDataException($"Неизвестный тип структуры: {entry.TypeId}.");
        StructureKind kind = ParseEnum<StructureKind>(entry.Kind, nameof(entry.Kind));
        if (kind != definition.Kind)
        {
            throw new InvalidDataException($"Тип структуры {definition.Id} не соответствует виду {kind}.");
        }

        ParseEnum<StructureCondition>(entry.Condition, nameof(entry.Condition));
        ParseFlags<StructureHazard>(entry.Hazards, nameof(entry.Hazards));
        ParseEnum<StructureLootKind>(entry.LootKind, nameof(entry.LootKind));
        ParseEnum<PlanetType>(entry.Biome, nameof(entry.Biome));
        RequireFinite(entry.LatitudeDeg, nameof(entry.LatitudeDeg));
        RequireFinite(entry.LongitudeDeg, nameof(entry.LongitudeDeg));
        RequireFinite(entry.RadiusMeters, nameof(entry.RadiusMeters));
        RequireFinite(entry.HeightMeters, nameof(entry.HeightMeters));
        double x = RequireFinite(entry.DirectionX, nameof(entry.DirectionX));
        double y = RequireFinite(entry.DirectionY, nameof(entry.DirectionY));
        double z = RequireFinite(entry.DirectionZ, nameof(entry.DirectionZ));
        NormalizeDirection(x, y, z, nameof(entry.DirectionX));
    }

    private static void ValidateSettlementEntry(SettlementSaveEntry entry)
    {
        SettlementKindDefinition definition = SettlementCatalog.FindKind(entry.TypeId)
            ?? throw new InvalidDataException($"Неизвестный тип поселения: {entry.TypeId}.");
        SettlementKind kind = ParseEnum<SettlementKind>(entry.Kind, nameof(entry.Kind));
        if (kind != definition.Kind)
        {
            throw new InvalidDataException($"Тип поселения {definition.Id} не соответствует виду {kind}.");
        }

        ParseEnum<SettlementTechLevel>(entry.TechLevel, nameof(entry.TechLevel));
        ParseEnum<SettlementCulture>(entry.Culture, nameof(entry.Culture));
        ParseEnum<EconomyType>(entry.Economy, nameof(entry.Economy));
        ParseEnum<SettlementReactionKind>(entry.ReactionKind, nameof(entry.ReactionKind));
        ParseEnum<SettlementDisposition>(entry.Disposition, nameof(entry.Disposition));
        ParseEnum<PlanetType>(entry.Biome, nameof(entry.Biome));
        RequireFinite(entry.LatitudeDeg, nameof(entry.LatitudeDeg));
        RequireFinite(entry.LongitudeDeg, nameof(entry.LongitudeDeg));
        RequireFinite(entry.OrbitRadiusKm, nameof(entry.OrbitRadiusKm));
        double x = RequireFinite(entry.DirectionX, nameof(entry.DirectionX));
        double y = RequireFinite(entry.DirectionY, nameof(entry.DirectionY));
        double z = RequireFinite(entry.DirectionZ, nameof(entry.DirectionZ));
        if (!entry.IsOrbital)
        {
            NormalizeDirection(x, y, z, nameof(entry.DirectionX));
        }

        if (entry.ReactionLines == null)
        {
            throw new InvalidDataException("Запись поселения не содержит списка реплик.");
        }

        if (entry.ReactionLines.Count > 16)
        {
            throw new InvalidDataException("Запись поселения содержит слишком много реплик.");
        }

        for (int i = 0; i < entry.ReactionLines.Count; i++)
        {
            SettlementReactionLineSaveEntry? line = entry.ReactionLines[i];
            if (line == null)
            {
                throw new InvalidDataException("Пустая реплика в записи поселения.");
            }

            ParseEnum<DialogueTone>(line.Tone, nameof(line.Tone));
        }
    }

    private static bool TryParseEnumName<T>(string? text, out T value)
        where T : struct, Enum
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string trimmed = text.Trim();
        // Числовые строки запрещены: enum в сейве хранится по имени, а не по порядковому номеру.
        if (!char.IsLetter(trimmed[0]))
        {
            return false;
        }

        if (!Enum.TryParse(trimmed, ignoreCase: false, out T parsed))
        {
            return false;
        }

        if (!Enum.IsDefined(parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }

    private static T ParseEnum<T>(string? text, string field)
        where T : struct, Enum
    {
        if (!TryParseEnumName(text, out T value))
        {
            throw new InvalidDataException($"Некорректное значение перечисления в поле {field}: «{text}».");
        }

        return value;
    }

    private static T ParseFlags<T>(int raw, string field)
        where T : struct, Enum
    {
        int all = 0;
        foreach (T flag in Enum.GetValues<T>())
        {
            all |= Convert.ToInt32(flag, System.Globalization.CultureInfo.InvariantCulture);
        }

        if (raw < 0 || (raw & ~all) != 0)
        {
            throw new InvalidDataException($"Некорректная битовая маска опасностей в поле {field}: {raw}.");
        }

        return (T)Enum.ToObject(typeof(T), raw);
    }

    private static void RequireKnown(bool found, string what, string? id)
    {
        if (!found)
        {
            throw new InvalidDataException($"Неизвестный идентификатор ({what}): «{id}».");
        }
    }

    private static double RequireFinite(double value, string field)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException($"Поле {field} содержит недопустимое число.");
        }

        return value;
    }

    private static double ClampFinite(double value, double min, double max, string field)
        => Math.Clamp(RequireFinite(value, field), min, max);

    private static Vector3D NormalizeDirection(double x, double y, double z, string field)
    {
        var vector = new Vector3D(x, y, z);
        double length = vector.Length;
        if (!double.IsFinite(length) || length < 1e-6)
        {
            throw new InvalidDataException($"Нулевой или недопустимый вектор направления в поле {field}.");
        }

        // Уже единичный вектор не трогаем, чтобы round-trip генераторов был побитово точным.
        if (Math.Abs(length - 1.0) <= 1e-9)
        {
            return vector;
        }

        return vector * (1.0 / length);
    }

    private static int NormalizeItemId(int itemId)
    {
        if (itemId <= 0)
        {
            return 0;
        }

        return ItemDefs.TryGet(itemId, out _) ? itemId : 0;
    }
}