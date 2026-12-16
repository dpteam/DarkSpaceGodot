using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Encounters;

/// <summary>
/// Сохраняемое состояние директора встреч Phase 0 (data-only DTO для будущего сейва).
/// </summary>
/// <remarks>
/// <para>
/// Сериализуется в JSON инвариантной культуры и не подключается к <c>SaveGame</c> v1.
/// Хранит часы, номер обработанного слота, счётчики, кулдауны типов и активные экземпляры
/// вместе с параметрами привязки (орбита/точка/смещение от планеты).
/// </para>
/// <para>
/// <see cref="FromJson"/> проверяет только структуру JSON; полная семантическая валидация
/// выполняется в <see cref="EncounterDirector.Restore"/>.
/// </para>
/// </remarks>
public sealed class EncounterSaveState
{
    /// <summary>Текущая версия схемы состояния директора встреч.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога.</summary>
    public int ContentVersion { get; set; }

    /// <summary>Версия правил/формул директора.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Текущая игровая секунда на момент сохранения.</summary>
    public long ClockSeconds { get; set; }

    /// <summary>Последний обработанный слот расписания; −1, если слоты ещё не обрабатывались.</summary>
    public long LastProcessedSlot { get; set; } = -1;

    /// <summary>Секунда, с которой разрешено следующее появление.</summary>
    public long NextSpawnAllowedSecond { get; set; }

    /// <summary>Сколько встреч было порождено за всё время.</summary>
    public int SpawnCount { get; set; }

    /// <summary>Сколько исходов было разрешено за всё время.</summary>
    public long OutcomeCount { get; set; }

    /// <summary>Кулдауны типов: секунда последнего разрешения.</summary>
    public List<CooldownData> Cooldowns { get; set; } = new();

    /// <summary>Активные (неразрешённые) экземпляры встреч в порядке появления.</summary>
    public List<ActiveEncounterData> ActiveEncounters { get; set; } = new();

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    /// <param name="state">Состояние директора.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(EncounterSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static EncounterSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение директора встреч.");
        }

        try
        {
            EncounterSaveState? state = JsonConvert.DeserializeObject<EncounterSaveState>(json, JsonSettings);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение директора встреч не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение директора встреч повреждено.", ex);
        }
    }

    /// <summary>DTO кулдауна типа встречи.</summary>
    public sealed class CooldownData
    {
        /// <summary>Идентификатор типа встречи.</summary>
        public string TypeId { get; set; } = string.Empty;

        /// <summary>Игровая секунда последнего разрешения встречи этого типа.</summary>
        public long LastResolvedSecond { get; set; }
    }

    /// <summary>DTO кеплеровой орбиты активного экземпляра.</summary>
    public sealed class OrbitFields
    {
        /// <summary>Индекс тела орбиты (−1 для встречи).</summary>
        public int BodyIndex { get; set; } = -1;

        /// <summary>Большая полуось, AU.</summary>
        public double SemiMajorAxis { get; set; }

        /// <summary>Эксцентриситет [0; 1).</summary>
        public double Eccentricity { get; set; }

        /// <summary>Наклон орбиты, радианы.</summary>
        public double Inclination { get; set; }

        /// <summary>Долгота восходящего узла, радианы.</summary>
        public double LongitudeOfAscendingNode { get; set; }

        /// <summary>Аргумент перицентра, радианы.</summary>
        public double ArgumentOfPeriapsis { get; set; }

        /// <summary>Средняя аномалия на эпоху, радианы.</summary>
        public double MeanAnomalyAtEpoch { get; set; }

        /// <summary>Период обращения, секунды.</summary>
        public double PeriodSeconds { get; set; }

        /// <summary>Сид орбиты.</summary>
        public ulong Seed { get; set; }
    }

    /// <summary>DTO активного экземпляра встречи.</summary>
    public sealed class ActiveEncounterData
    {
        /// <summary>Идентификатор экземпляра.</summary>
        public ulong Id { get; set; }

        /// <summary>Производный сид экземпляра.</summary>
        public ulong Seed { get; set; }

        /// <summary>Идентификатор типа из каталога.</summary>
        public string TypeId { get; set; } = string.Empty;

        /// <summary>Привязка экземпляра.</summary>
        public EncounterAnchor Anchor { get; set; }

        /// <summary>Индекс планеты-хозяина для привязки к телу; иначе −1.</summary>
        public int HostBodyIndex { get; set; } = -1;

        /// <summary>Кеплерова орбита для привязки к звезде; иначе <see langword="null"/>.</summary>
        public OrbitFields? Orbit { get; set; }

        /// <summary>X статичной позиции, AU.</summary>
        public double FixedPositionX { get; set; }

        /// <summary>Y статичной позиции, AU.</summary>
        public double FixedPositionY { get; set; }

        /// <summary>Z статичной позиции, AU.</summary>
        public double FixedPositionZ { get; set; }

        /// <summary>X локального смещения от планеты, AU.</summary>
        public double LocalOffsetX { get; set; }

        /// <summary>Y локального смещения от планеты, AU.</summary>
        public double LocalOffsetY { get; set; }

        /// <summary>Z локального смещения от планеты, AU.</summary>
        public double LocalOffsetZ { get; set; }

        /// <summary>X фиксированного курса.</summary>
        public double FixedHeadingX { get; set; }

        /// <summary>Y фиксированного курса.</summary>
        public double FixedHeadingY { get; set; }

        /// <summary>Z фиксированного курса.</summary>
        public double FixedHeadingZ { get; set; }

        /// <summary>Характерный радиус, AU.</summary>
        public double RadiusAu { get; set; }

        /// <summary>Радиус сигнала, AU.</summary>
        public double SignalRadiusAu { get; set; }

        /// <summary>Радиус взаимодействия, AU.</summary>
        public double InteractionRadiusAu { get; set; }

        /// <summary>Сила сигнатуры 0..100.</summary>
        public int Signature { get; set; }

        /// <summary>Игровая секунда появления.</summary>
        public long SpawnedAtSecond { get; set; }

        /// <summary>Игровая секунда истечения времени жизни.</summary>
        public long ExpiresAtSecond { get; set; }
    }
}
