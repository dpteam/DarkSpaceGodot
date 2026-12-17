using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.GalacticWonders;

/// <summary>Сохранённые кеплеровы элементы орбиты редкого объекта.</summary>
public sealed class WonderOrbitSaveData
{
    /// <summary>Индекс тела (-1 — относительная/фоновая орбита).</summary>
    public int BodyIndex { get; set; }

    /// <summary>Большая полуось, AU.</summary>
    public double SemiMajorAxisAu { get; set; }

    /// <summary>Эксцентриситет.</summary>
    public double Eccentricity { get; set; }

    /// <summary>Наклон, радианы.</summary>
    public double InclinationRadians { get; set; }

    /// <summary>Долгота восходящего узла, радианы.</summary>
    public double LongitudeOfAscendingNodeRadians { get; set; }

    /// <summary>Аргумент перицентра, радианы.</summary>
    public double ArgumentOfPeriapsisRadians { get; set; }

    /// <summary>Средняя аномалия на эпоху, радианы.</summary>
    public double MeanAnomalyAtEpochRadians { get; set; }

    /// <summary>Период, игровые секунды.</summary>
    public double PeriodSeconds { get; set; }

    /// <summary>Сид орбиты.</summary>
    public ulong Seed { get; set; }
}

/// <summary>Сохранённые данные протопланетного диска.</summary>
public sealed class ProtoplanetaryDiskSaveData
{
    /// <summary>Стадия диска (строковое имя enum).</summary>
    public string? Stage { get; set; }

    /// <summary>Вращается ли диск вокруг чёрной дыры.</summary>
    public bool AroundBlackHole { get; set; }

    /// <summary>Центральная масса, M☉.</summary>
    public double CentralMassSolar { get; set; }

    /// <summary>Внутренний радиус, AU.</summary>
    public double InnerRadiusAu { get; set; }

    /// <summary>Внешний радиус, AU.</summary>
    public double OuterRadiusAu { get; set; }

    /// <summary>Масса газа, M☉.</summary>
    public double GasMassSolar { get; set; }

    /// <summary>Масса пыли, M☉.</summary>
    public double DustMassSolar { get; set; }

    /// <summary>Возраст, млн лет.</summary>
    public double AgeMillionYears { get; set; }

    /// <summary>Период внутреннего края, игровые секунды.</summary>
    public double RotationPeriodAtInnerSeconds { get; set; }

    /// <summary>Температура внутреннего края, K.</summary>
    public double TemperatureAtInnerKelvin { get; set; }

    /// <summary>Ожидаемое число планет.</summary>
    public int ResultingPlanetCount { get; set; }

    /// <summary>Красная компонента цвета 0..255.</summary>
    public byte ColorR { get; set; }

    /// <summary>Зелёная компонента цвета 0..255.</summary>
    public byte ColorG { get; set; }

    /// <summary>Синяя компонента цвета 0..255.</summary>
    public byte ColorB { get; set; }
}

/// <summary>Сохранённый экземпляр редкого объекта.</summary>
public sealed class WonderSaveEntry
{
    /// <summary>Идентификатор экземпляра.</summary>
    public ulong Id { get; set; }

    /// <summary>Сид экземпляра.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор определения.</summary>
    public string? DefinitionId { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Позиция X, AU.</summary>
    public double PositionX { get; set; }

    /// <summary>Позиция Y, AU.</summary>
    public double PositionY { get; set; }

    /// <summary>Позиция Z, AU.</summary>
    public double PositionZ { get; set; }

    /// <summary>Сдвиг времени, игровые секунды.</summary>
    public double TimeOffsetSeconds { get; set; }

    /// <summary>Визуальный радиус, AU.</summary>
    public double VisualRadiusAu { get; set; }

    /// <summary>Период вращения, игровые секунды.</summary>
    public double RotationPeriodSeconds { get; set; }

    /// <summary>Идентификатор связанной червоточины (0 — нет).</summary>
    public ulong LinkedWonderId { get; set; }

    /// <summary>Внутренний радиус пояса, AU.</summary>
    public double BeltInnerAu { get; set; }

    /// <summary>Внешний радиус пояса, AU.</summary>
    public double BeltOuterAu { get; set; }

    /// <summary>Длина хвоста кометы, AU.</summary>
    public double TailLengthAu { get; set; }

    /// <summary>Число тел в поясе.</summary>
    public int BodyCount { get; set; }

    /// <summary>Риск столкновения за пересечение, 0..1.</summary>
    public double CollisionRiskPerCrossing { get; set; }

    /// <summary>Красная компонента оттенка 0..255.</summary>
    public byte TintR { get; set; }

    /// <summary>Зелёная компонента оттенка 0..255.</summary>
    public byte TintG { get; set; }

    /// <summary>Синяя компонента оттенка 0..255.</summary>
    public byte TintB { get; set; }

    /// <summary>Обнаружен ли объект.</summary>
    public bool Discovered { get; set; }

    /// <summary>Получена ли награда.</summary>
    public bool Rewarded { get; set; }

    /// <summary>Является ли игрок первооткрывателем.</summary>
    public bool IsFirstDiscoverer { get; set; }

    /// <summary>Достижение-маркер (строковое имя enum).</summary>
    public string? Badge { get; set; }

    /// <summary>Игровая секунда первого обнаружения.</summary>
    public double FirstSeenGameSecond { get; set; }

    /// <summary>Орбита, если есть.</summary>
    public WonderOrbitSaveData? Orbit { get; set; }

    /// <summary>Протопланетный диск, если есть.</summary>
    public ProtoplanetaryDiskSaveData? Disk { get; set; }
}

/// <summary>Сохранённая категория планеты.</summary>
public sealed class PlanetClassSaveEntry
{
    /// <summary>Идентификатор экземпляра.</summary>
    public ulong Id { get; set; }

    /// <summary>Сид экземпляра.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор категории.</summary>
    public string? DefinitionId { get; set; }

    /// <summary>Категория (строковое имя enum).</summary>
    public string? Tier { get; set; }

    /// <summary>Подтип (строковое имя enum).</summary>
    public string? Subtype { get; set; }

    /// <summary>Температура, °C.</summary>
    public double TemperatureC { get; set; }

    /// <summary>Обитаемость 0..100.</summary>
    public int Habitability { get; set; }

    /// <summary>Обнаружена ли планета.</summary>
    public bool Discovered { get; set; }

    /// <summary>Терраформирована ли планета.</summary>
    public bool Terraformed { get; set; }

    /// <summary>Индекс планеты-хозяина (-1 — нет).</summary>
    public int HostBodyIndex { get; set; } = -1;

    /// <summary>Вид сказочной планеты (строковое имя enum) или null.</summary>
    public string? FairyKind { get; set; }

    /// <summary>Палитра газового гиганта (строковое имя enum) или null.</summary>
    public string? GiantPalette { get; set; }
}

/// <summary>Сохранённая двойная звезда (сид и тип; модель восстанавливается детерминированно).</summary>
public sealed class BinaryStarSaveEntry
{
    /// <summary>Сид модели.</summary>
    public ulong Seed { get; set; }

    /// <summary>Тип пары (строковое имя enum).</summary>
    public string? Type { get; set; }
}

/// <summary>Сохранённое состояние центра галактики.</summary>
public sealed class GalacticCenterSaveEntry
{
    /// <summary>Сид центра.</summary>
    public ulong Seed { get; set; }

    /// <summary>Был ли игрок в центре.</summary>
    public bool Visited { get; set; }

    /// <summary>Получена ли одноразовая награда.</summary>
    public bool RewardClaimed { get; set; }
}

/// <summary>
/// Сохраняемое состояние модуля редких галактических объектов (схема 1).
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase, инвариантная культура обеспечивается System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </para>
/// <para>
/// При чтении выполняется полная валидация: версия схемы, известные идентификаторы, уникальность
/// id, конечность чисел, корректные орбиты/диски, соответствие tier/subtype каталогу. Числовые
/// значения вне разумных диапазонов прижимаются (клампы), структурные ошибки дают
/// <see cref="InvalidDataException"/>.
/// </para>
/// </remarks>
public sealed class GalacticWonderState
{
    /// <summary>Текущая версия схемы модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальный визуальный радиус, AU.</summary>
    public const double MaxVisualRadiusAu = 1.0e12;

    /// <summary>Максимальное расстояние/позиция, AU.</summary>
    public const double MaxPositionAu = 1.0e15;

    /// <summary>Максимальное число тел в поясе.</summary>
    public const int MaxBodyCount = 1_000_000_000;

    /// <summary>Максимальный возраст диска, млн лет.</summary>
    public const double MaxDiskAgeMillionYears = 1.0e6;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Список редких объектов (обязателен в JSON).</summary>
    public List<WonderSaveEntry>? Wonders { get; set; }

    /// <summary>Список категорий планет (обязателен в JSON).</summary>
    public List<PlanetClassSaveEntry>? Planets { get; set; }

    /// <summary>Список двойных звёзд (обязателен в JSON).</summary>
    public List<BinaryStarSaveEntry>? Binaries { get; set; }

    /// <summary>Состояние центра галактики (может отсутствовать).</summary>
    public GalacticCenterSaveEntry? Center { get; set; }

    /// <summary>Создаёт состояние из рантайм-объектов.</summary>
    /// <param name="wonders">Редкие объекты.</param>
    /// <param name="planets">Категории планет.</param>
    /// <param name="binaries">Двойные звёзды.</param>
    /// <param name="center">Состояние центра галактики.</param>
    public static GalacticWonderState Capture(
        IEnumerable<WonderInstance>? wonders = null,
        IEnumerable<PlanetClass>? planets = null,
        IEnumerable<BinaryStarOrbit>? binaries = null,
        GalacticCenterSaveEntry? center = null)
    {
        var state = new GalacticWonderState
        {
            SchemaVersion = CurrentSchemaVersion,
            Wonders = new List<WonderSaveEntry>(),
            Planets = new List<PlanetClassSaveEntry>(),
            Binaries = new List<BinaryStarSaveEntry>(),
            Center = center,
        };

        if (wonders is not null)
        {
            var seen = new HashSet<ulong>();
            foreach (WonderInstance wonder in wonders)
            {
                ArgumentNullException.ThrowIfNull(wonder);
                if (!seen.Add(wonder.Id))
                {
                    throw new InvalidDataException($"Дублирующийся идентификатор редкого объекта: {wonder.Id}.");
                }

                WonderSaveEntry entry = ToEntry(wonder);
                ValidateWonderEntry(entry);
                state.Wonders.Add(entry);
            }
        }

        if (planets is not null)
        {
            var seen = new HashSet<ulong>();
            foreach (PlanetClass planet in planets)
            {
                ArgumentNullException.ThrowIfNull(planet);
                if (!seen.Add(planet.Id))
                {
                    throw new InvalidDataException($"Дублирующийся идентификатор категории планеты: {planet.Id}.");
                }

                PlanetClassSaveEntry entry = ToEntry(planet);
                ValidatePlanetEntry(entry);
                state.Planets.Add(entry);
            }
        }

        if (binaries is not null)
        {
            var seen = new HashSet<ulong>();
            foreach (BinaryStarOrbit binary in binaries)
            {
                ArgumentNullException.ThrowIfNull(binary);
                if (!seen.Add(binary.Seed))
                {
                    throw new InvalidDataException($"Дублирующийся сид двойной звезды: {binary.Seed}.");
                }

                state.Binaries.Add(new BinaryStarSaveEntry { Seed = binary.Seed, Type = binary.Type.ToString() });
            }
        }

        if (center is not null)
        {
            ValidateCenter(center);
        }

        return state;
    }

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(GalacticWonderState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в JSON camelCase.</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(GalacticWonderState)"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    public static GalacticWonderState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение редких галактических объектов.");
        }

        GalacticWonderState? state;
        try
        {
            state = JsonSerializer.Deserialize<GalacticWonderState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение редких галактических объектов повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение редких галактических объектов имеет неподдерживаемый формат.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("Сохранение редких галактических объектов не содержит состояния.");
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out GalacticWonderState? state)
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
            throw new InvalidDataException($"Несовместимая версия схемы редких объектов: {SchemaVersion}.");
        }

        if (Wonders == null || Planets == null || Binaries == null)
        {
            throw new InvalidDataException("Сохранение должно содержать массивы wonders, planets и binaries.");
        }

        var wonderIds = new HashSet<ulong>();
        foreach (WonderSaveEntry entry in Wonders)
        {
            if (entry is null)
            {
                throw new InvalidDataException("Список редких объектов содержит null-запись.");
            }

            if (!wonderIds.Add(entry.Id))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор редкого объекта: {entry.Id}.");
            }

            ValidateWonderEntry(entry);
        }

        var planetIds = new HashSet<ulong>();
        foreach (PlanetClassSaveEntry entry in Planets)
        {
            if (entry is null)
            {
                throw new InvalidDataException("Список категорий планет содержит null-запись.");
            }

            if (!planetIds.Add(entry.Id))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор категории планеты: {entry.Id}.");
            }

            ValidatePlanetEntry(entry);
        }

        var binarySeeds = new HashSet<ulong>();
        foreach (BinaryStarSaveEntry entry in Binaries)
        {
            if (entry is null)
            {
                throw new InvalidDataException("Список двойных звёзд содержит null-запись.");
            }

            if (!binarySeeds.Add(entry.Seed))
            {
                throw new InvalidDataException($"Дублирующийся сид двойной звезды: {entry.Seed}.");
            }

            ValidateBinaryEntry(entry);
        }

        if (Center is not null)
        {
            ValidateCenter(Center);
        }
    }

    /// <summary>Восстанавливает редкие объекты из состояния.</summary>
    /// <exception cref="InvalidDataException">Если состояние не прошло валидацию.</exception>
    public IReadOnlyList<WonderInstance> ToWonders()
    {
        Validate();
        var result = new List<WonderInstance>(Wonders!.Count);
        foreach (WonderSaveEntry entry in Wonders)
        {
            result.Add(FromEntry(entry));
        }

        return result;
    }

    /// <summary>Восстанавливает категории планет из состояния.</summary>
    /// <exception cref="InvalidDataException">Если состояние не прошло валидацию.</exception>
    public IReadOnlyList<PlanetClass> ToPlanetClasses()
    {
        Validate();
        var result = new List<PlanetClass>(Planets!.Count);
        foreach (PlanetClassSaveEntry entry in Planets)
        {
            result.Add(FromEntry(entry));
        }

        return result;
    }

    /// <summary>Восстанавливает двойные звёзды из состояния.</summary>
    /// <exception cref="InvalidDataException">Если состояние не прошло валидацию.</exception>
    public IReadOnlyList<BinaryStarOrbit> ToBinaries()
    {
        Validate();
        var result = new List<BinaryStarOrbit>(Binaries!.Count);
        foreach (BinaryStarSaveEntry entry in Binaries)
        {
            BinaryStarType type = ParseEnum<BinaryStarType>(entry.Type, "тип двойной звезды");
            result.Add(BinaryStarGenerator.Generate(type, entry.Seed));
        }

        return result;
    }

    private static WonderSaveEntry ToEntry(WonderInstance wonder)
        => new()
        {
            Id = wonder.Id,
            Seed = wonder.Seed,
            DefinitionId = wonder.DefinitionId,
            GalaxyIndex = wonder.GalaxyIndex,
            SystemIndex = wonder.SystemIndex,
            PositionX = wonder.LocalPositionAu.X,
            PositionY = wonder.LocalPositionAu.Y,
            PositionZ = wonder.LocalPositionAu.Z,
            TimeOffsetSeconds = wonder.TimeOffsetSeconds,
            VisualRadiusAu = wonder.VisualRadiusAu,
            RotationPeriodSeconds = wonder.RotationPeriodSeconds,
            LinkedWonderId = wonder.LinkedWonderId,
            BeltInnerAu = wonder.BeltInnerAu,
            BeltOuterAu = wonder.BeltOuterAu,
            TailLengthAu = wonder.TailLengthAu,
            BodyCount = wonder.BodyCount,
            CollisionRiskPerCrossing = wonder.CollisionRiskPerCrossing,
            TintR = wonder.Tint.R,
            TintG = wonder.Tint.G,
            TintB = wonder.Tint.B,
            Discovered = wonder.Discovered,
            Rewarded = wonder.Rewarded,
            IsFirstDiscoverer = wonder.IsFirstDiscoverer,
            Badge = wonder.Badge.ToString(),
            FirstSeenGameSecond = wonder.FirstSeenGameSecond,
            Orbit = wonder.Orbit is null ? null : new WonderOrbitSaveData
            {
                BodyIndex = wonder.Orbit.BodyIndex,
                SemiMajorAxisAu = wonder.Orbit.SemiMajorAxis,
                Eccentricity = wonder.Orbit.Eccentricity,
                InclinationRadians = wonder.Orbit.Inclination,
                LongitudeOfAscendingNodeRadians = wonder.Orbit.LongitudeOfAscendingNode,
                ArgumentOfPeriapsisRadians = wonder.Orbit.ArgumentOfPeriapsis,
                MeanAnomalyAtEpochRadians = wonder.Orbit.MeanAnomalyAtEpoch,
                PeriodSeconds = wonder.Orbit.PeriodSeconds,
                Seed = wonder.Orbit.Seed,
            },
            Disk = wonder.Disk is null ? null : new ProtoplanetaryDiskSaveData
            {
                Stage = wonder.Disk.Stage.ToString(),
                AroundBlackHole = wonder.Disk.AroundBlackHole,
                CentralMassSolar = wonder.Disk.CentralMassSolar,
                InnerRadiusAu = wonder.Disk.InnerRadiusAu,
                OuterRadiusAu = wonder.Disk.OuterRadiusAu,
                GasMassSolar = wonder.Disk.GasMassSolar,
                DustMassSolar = wonder.Disk.DustMassSolar,
                AgeMillionYears = wonder.Disk.AgeMillionYears,
                RotationPeriodAtInnerSeconds = wonder.Disk.RotationPeriodAtInnerSeconds,
                TemperatureAtInnerKelvin = wonder.Disk.TemperatureAtInnerKelvin,
                ResultingPlanetCount = wonder.Disk.ResultingPlanetCount,
                ColorR = wonder.Disk.Color.R,
                ColorG = wonder.Disk.Color.G,
                ColorB = wonder.Disk.Color.B,
            },
        };

    private static PlanetClassSaveEntry ToEntry(PlanetClass planet)
        => new()
        {
            Id = planet.Id,
            Seed = planet.Seed,
            DefinitionId = planet.DefinitionId,
            Tier = planet.Tier.ToString(),
            Subtype = planet.Subtype.ToString(),
            TemperatureC = planet.TemperatureC,
            Habitability = planet.Habitability,
            Discovered = planet.Discovered,
            Terraformed = planet.Terraformed,
            HostBodyIndex = planet.HostBodyIndex,
            FairyKind = planet.FairyKind?.ToString(),
            GiantPalette = planet.GiantPalette?.ToString(),
        };

    private static WonderInstance FromEntry(WonderSaveEntry entry)
    {
        OrbitData? orbit = null;
        if (entry.Orbit is { } savedOrbit)
        {
            orbit = new OrbitData(
                savedOrbit.BodyIndex,
                savedOrbit.SemiMajorAxisAu,
                savedOrbit.Eccentricity,
                savedOrbit.InclinationRadians,
                savedOrbit.LongitudeOfAscendingNodeRadians,
                savedOrbit.ArgumentOfPeriapsisRadians,
                savedOrbit.MeanAnomalyAtEpochRadians,
                savedOrbit.PeriodSeconds,
                savedOrbit.Seed);
        }

        ProtoplanetaryDisk? disk = null;
        if (entry.Disk is { } savedDisk)
        {
            disk = new ProtoplanetaryDisk
            {
                Seed = entry.Seed,
                Stage = ParseEnum<ProtoplanetaryDiskStage>(savedDisk.Stage, "стадия диска"),
                AroundBlackHole = savedDisk.AroundBlackHole,
                CentralMassSolar = savedDisk.CentralMassSolar,
                InnerRadiusAu = savedDisk.InnerRadiusAu,
                OuterRadiusAu = savedDisk.OuterRadiusAu,
                GasMassSolar = savedDisk.GasMassSolar,
                DustMassSolar = savedDisk.DustMassSolar,
                AgeMillionYears = savedDisk.AgeMillionYears,
                RotationPeriodAtInnerSeconds = savedDisk.RotationPeriodAtInnerSeconds,
                TemperatureAtInnerKelvin = savedDisk.TemperatureAtInnerKelvin,
                ResultingPlanetCount = savedDisk.ResultingPlanetCount,
                Color = new WonderColor(savedDisk.ColorR, savedDisk.ColorG, savedDisk.ColorB),
            };
        }

        return new WonderInstance
        {
            Id = entry.Id,
            Seed = entry.Seed,
            DefinitionId = entry.DefinitionId!,
            GalaxyIndex = entry.GalaxyIndex,
            SystemIndex = entry.SystemIndex,
            LocalPositionAu = new Vector3D(entry.PositionX, entry.PositionY, entry.PositionZ),
            Orbit = orbit,
            TimeOffsetSeconds = entry.TimeOffsetSeconds,
            VisualRadiusAu = entry.VisualRadiusAu,
            RotationPeriodSeconds = entry.RotationPeriodSeconds,
            LinkedWonderId = entry.LinkedWonderId,
            Disk = disk,
            BeltInnerAu = entry.BeltInnerAu,
            BeltOuterAu = entry.BeltOuterAu,
            TailLengthAu = entry.TailLengthAu,
            BodyCount = entry.BodyCount,
            CollisionRiskPerCrossing = entry.CollisionRiskPerCrossing,
            Tint = new WonderColor(entry.TintR, entry.TintG, entry.TintB),
            Discovered = entry.Discovered,
            Rewarded = entry.Rewarded,
            IsFirstDiscoverer = entry.IsFirstDiscoverer,
            Badge = string.IsNullOrWhiteSpace(entry.Badge) ? DiscoveryBadge.None : ParseEnum<DiscoveryBadge>(entry.Badge, "достижение-маркер"),
            FirstSeenGameSecond = entry.FirstSeenGameSecond,
        };
    }

    private static PlanetClass FromEntry(PlanetClassSaveEntry entry)
    {
        PlanetClassDefinition definition = PlanetClassCatalog.Get(entry.DefinitionId!);
        (AtmosphereComposition composition, double pressure) = PlanetClassGenerator.BuildAtmosphere(definition.AtmosphereKind, entry.Seed);
        return new PlanetClass
        {
            Id = entry.Id,
            Seed = entry.Seed,
            DefinitionId = definition.Id,
            Tier = definition.Tier,
            Subtype = definition.Subtype,
            Biome = definition.Biome,
            AtmosphereKind = definition.AtmosphereKind,
            Atmosphere = composition,
            PressureKPa = pressure,
            TemperatureC = entry.TemperatureC,
            Habitability = entry.Habitability,
            FairyKind = string.IsNullOrEmpty(entry.FairyKind) ? null : ParseEnum<FairyTaleKind>(entry.FairyKind, "вид сказочной планеты"),
            GiantPalette = string.IsNullOrEmpty(entry.GiantPalette) ? null : ParseEnum<GasGiantPalette>(entry.GiantPalette, "палитра газового гиганта"),
            HostBodyIndex = entry.HostBodyIndex,
            Discovered = entry.Discovered,
            Terraformed = entry.Terraformed,
        };
    }

    private static void ValidateWonderEntry(WonderSaveEntry entry)
    {
        if (entry.Id == 0UL)
        {
            throw new InvalidDataException("Идентификатор редкого объекта не может быть нулевым.");
        }

        if (string.IsNullOrWhiteSpace(entry.DefinitionId) || !WonderCatalog.TryGet(entry.DefinitionId, out _))
        {
            throw new InvalidDataException($"Неизвестный идентификатор редкого объекта: '{entry.DefinitionId}'.");
        }

        if (entry.GalaxyIndex < 0 || entry.SystemIndex < 0)
        {
            throw new InvalidDataException("Индексы галактики/системы не могут быть отрицательными.");
        }

        RequireFinite(entry.PositionX, "PositionX");
        RequireFinite(entry.PositionY, "PositionY");
        RequireFinite(entry.PositionZ, "PositionZ");
        RequireFinite(entry.TimeOffsetSeconds, "TimeOffsetSeconds");
        RequireFinite(entry.VisualRadiusAu, "VisualRadiusAu");
        RequireFinite(entry.RotationPeriodSeconds, "RotationPeriodSeconds");
        RequireFinite(entry.BeltInnerAu, "BeltInnerAu");
        RequireFinite(entry.BeltOuterAu, "BeltOuterAu");
        RequireFinite(entry.TailLengthAu, "TailLengthAu");
        RequireFinite(entry.CollisionRiskPerCrossing, "CollisionRiskPerCrossing");
        RequireFinite(entry.FirstSeenGameSecond, "FirstSeenGameSecond");
        if (!string.IsNullOrWhiteSpace(entry.Badge))
        {
            ParseEnum<DiscoveryBadge>(entry.Badge, "достижение-маркер");
        }

        entry.PositionX = Clamp(entry.PositionX, -MaxPositionAu, MaxPositionAu);
        entry.PositionY = Clamp(entry.PositionY, -MaxPositionAu, MaxPositionAu);
        entry.PositionZ = Clamp(entry.PositionZ, -MaxPositionAu, MaxPositionAu);
        entry.TimeOffsetSeconds = Clamp(entry.TimeOffsetSeconds, -MaxPositionAu, MaxPositionAu);
        entry.VisualRadiusAu = Clamp(entry.VisualRadiusAu, 0.0, MaxVisualRadiusAu);
        entry.RotationPeriodSeconds = Clamp(entry.RotationPeriodSeconds, 0.0, MaxVisualRadiusAu);
        entry.BeltInnerAu = Clamp(entry.BeltInnerAu, 0.0, MaxPositionAu);
        entry.BeltOuterAu = Clamp(entry.BeltOuterAu, entry.BeltInnerAu, MaxPositionAu);
        entry.TailLengthAu = Clamp(entry.TailLengthAu, 0.0, MaxPositionAu);
        entry.BodyCount = Math.Clamp(entry.BodyCount, 0, MaxBodyCount);
        entry.CollisionRiskPerCrossing = Clamp(entry.CollisionRiskPerCrossing, 0.0, 1.0);
        entry.FirstSeenGameSecond = Clamp(entry.FirstSeenGameSecond, 0.0, MaxPositionAu);

        if (entry.Rewarded && !entry.Discovered)
        {
            throw new InvalidDataException("Награда не может быть получена до обнаружения объекта.");
        }

        if (entry.Orbit is { } orbit)
        {
            RequireFinite(orbit.SemiMajorAxisAu, "Orbit.SemiMajorAxisAu");
            RequireFinite(orbit.Eccentricity, "Orbit.Eccentricity");
            RequireFinite(orbit.InclinationRadians, "Orbit.InclinationRadians");
            RequireFinite(orbit.LongitudeOfAscendingNodeRadians, "Orbit.LongitudeOfAscendingNodeRadians");
            RequireFinite(orbit.ArgumentOfPeriapsisRadians, "Orbit.ArgumentOfPeriapsisRadians");
            RequireFinite(orbit.MeanAnomalyAtEpochRadians, "Orbit.MeanAnomalyAtEpochRadians");
            RequireFinite(orbit.PeriodSeconds, "Orbit.PeriodSeconds");
            if (orbit.BodyIndex < -1 || orbit.SemiMajorAxisAu <= 0.0 || orbit.Eccentricity < 0.0 || orbit.Eccentricity >= 1.0 || orbit.PeriodSeconds <= 0.0)
            {
                throw new InvalidDataException("Некорректные элементы орбиты редкого объекта.");
            }

            orbit.BodyIndex = Math.Max(-1, orbit.BodyIndex);
        }

        if (entry.Disk is { } disk)
        {
            RequireFinite(disk.CentralMassSolar, "Disk.CentralMassSolar");
            RequireFinite(disk.InnerRadiusAu, "Disk.InnerRadiusAu");
            RequireFinite(disk.OuterRadiusAu, "Disk.OuterRadiusAu");
            RequireFinite(disk.GasMassSolar, "Disk.GasMassSolar");
            RequireFinite(disk.DustMassSolar, "Disk.DustMassSolar");
            RequireFinite(disk.AgeMillionYears, "Disk.AgeMillionYears");
            RequireFinite(disk.RotationPeriodAtInnerSeconds, "Disk.RotationPeriodAtInnerSeconds");
            RequireFinite(disk.TemperatureAtInnerKelvin, "Disk.TemperatureAtInnerKelvin");
            ParseEnum<ProtoplanetaryDiskStage>(disk.Stage, "стадия диска");
            if (disk.CentralMassSolar <= 0.0 || disk.InnerRadiusAu <= 0.0 || disk.OuterRadiusAu < disk.InnerRadiusAu
                || disk.GasMassSolar < 0.0 || disk.DustMassSolar < 0.0 || disk.RotationPeriodAtInnerSeconds <= 0.0
                || disk.TemperatureAtInnerKelvin <= 0.0)
            {
                throw new InvalidDataException("Некорректные параметры протопланетного диска.");
            }

            disk.AgeMillionYears = Clamp(disk.AgeMillionYears, 0.0, MaxDiskAgeMillionYears);
            disk.ResultingPlanetCount = Math.Clamp(disk.ResultingPlanetCount, 0, 1000);
        }
    }

    private static void ValidatePlanetEntry(PlanetClassSaveEntry entry)
    {
        if (entry.Id == 0UL)
        {
            throw new InvalidDataException("Идентификатор категории планеты не может быть нулевым.");
        }

        if (string.IsNullOrWhiteSpace(entry.DefinitionId) || !PlanetClassCatalog.TryGet(entry.DefinitionId, out PlanetClassDefinition? definition) || definition is null)
        {
            throw new InvalidDataException($"Неизвестный идентификатор категории планеты: '{entry.DefinitionId}'.");
        }

        PlanetTier tier = ParseEnum<PlanetTier>(entry.Tier, "категория планеты");
        PlanetClassSubtype subtype = ParseEnum<PlanetClassSubtype>(entry.Subtype, "подтип планеты");
        if (tier != definition.Tier || subtype != definition.Subtype)
        {
            throw new InvalidDataException($"Категория '{definition.Id}' не соответствует tier/subtype.");
        }

        RequireFinite(entry.TemperatureC, "TemperatureC");
        entry.TemperatureC = Clamp(entry.TemperatureC, -1_000.0, 1_000.0);
        entry.Habitability = Math.Clamp(entry.Habitability, 0, 100);
        entry.HostBodyIndex = Math.Clamp(entry.HostBodyIndex, -1, 1_000_000);
        if (entry.Terraformed && !definition.CanTerraform)
        {
            throw new InvalidDataException($"Категория '{definition.Id}' не подлежит терраформированию.");
        }

        if (definition.RequiresHost && entry.HostBodyIndex < 0)
        {
            throw new InvalidDataException($"Спутник '{definition.Id}' требует планету-хозяина.");
        }

        if (!string.IsNullOrEmpty(entry.FairyKind))
        {
            ParseEnum<FairyTaleKind>(entry.FairyKind, "вид сказочной планеты");
        }

        if (!string.IsNullOrEmpty(entry.GiantPalette))
        {
            ParseEnum<GasGiantPalette>(entry.GiantPalette, "палитра газового гиганта");
        }
    }

    private static void ValidateBinaryEntry(BinaryStarSaveEntry entry)
    {
        BinaryStarType type = ParseEnum<BinaryStarType>(entry.Type, "тип двойной звезды");
        if (!BinaryStarCatalog.ByType.ContainsKey(type))
        {
            throw new InvalidDataException($"Неизвестный тип двойной звезды: '{entry.Type}'.");
        }
    }

    private static void ValidateCenter(GalacticCenterSaveEntry center)
    {
        if (center.RewardClaimed && !center.Visited)
        {
            throw new InvalidDataException("Награда центра не может быть получена без визита.");
        }
    }

    private static T ParseEnum<T>(string? value, string fieldName)
        where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value) || !Enum.TryParse(value, ignoreCase: false, out T parsed) || !Enum.IsDefined(parsed))
        {
            throw new InvalidDataException($"Некорректное значение поля «{fieldName}»: '{value}'.");
        }

        return parsed;
    }

    private static void RequireFinite(double value, string fieldName)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException($"Поле «{fieldName}» должно быть конечным числом.");
        }
    }

    private static double Clamp(double value, double min, double max)
        => Math.Clamp(value, min, max);
}