using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Сохраняемое состояние хоррорного модуля Phase 0 (data-only DTO, схема 1).
/// </summary>
/// <remarks>
/// <para>
/// Сериализуется в JSON инвариантной культуры и пока не подключается к <c>SaveGame</c> v1.
/// Хранит часы, счётчики, кулдауны места/расы, активные встречи и плен.
/// </para>
/// <para>
/// <see cref="FromJson"/> проверяет только структуру JSON; полная семантическая валидация
/// выполняется в <see cref="HorrorDirector.Restore"/>.
/// </para>
/// </remarks>
public sealed class HorrorState
{
    /// <summary>Текущая версия схемы состояния хоррора.</summary>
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

    /// <summary>Версия правил/формул.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущая игровая секунда на момент сохранения.</summary>
    public long ClockSeconds { get; set; }

    /// <summary>Последний обработанный слот расписания; −1, если слоты не обрабатывались.</summary>
    public long LastProcessedSlot { get; set; } = -1;

    /// <summary>Секунда, с которой разрешено следующее появление.</summary>
    public long NextSpawnAllowedSecond { get; set; }

    /// <summary>Сколько встреч порождено за всё время.</summary>
    public int SpawnCount { get; set; }

    /// <summary>Сколько встреч разрешено за всё время.</summary>
    public int ResolvedCount { get; set; }

    /// <summary>Накопленный стресс 0..100.</summary>
    public int Stress { get; set; }

    /// <summary>Кулдауны мест.</summary>
    public List<SiteCooldownData> SiteCooldowns { get; set; } = new();

    /// <summary>Кулдауны рас.</summary>
    public List<RaceCooldownData> RaceCooldowns { get; set; } = new();

    /// <summary>Активные встречи.</summary>
    public List<ActiveHorrorData> ActiveEncounters { get; set; } = new();

    /// <summary>Активные плены.</summary>
    public List<CaptivityData> Captivities { get; set; } = new();

    /// <summary>Открытые записи кодекса (слаги наград и рас).</summary>
    public List<string> KnownLore { get; set; } = new();

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(HorrorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static HorrorState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение хоррора.");
        }

        try
        {
            HorrorState? state = JsonConvert.DeserializeObject<HorrorState>(json, JsonSettings);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение хоррора не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение хоррора повреждено.", ex);
        }
    }

    /// <summary>DTO кулдауна места.</summary>
    public sealed class SiteCooldownData
    {
        /// <summary>Ключ места.</summary>
        public ulong SiteKey { get; set; }

        /// <summary>Игровая секунда последнего появления.</summary>
        public long LastSpawnSecond { get; set; }
    }

    /// <summary>DTO кулдауна расы.</summary>
    public sealed class RaceCooldownData
    {
        /// <summary>Слаг расы.</summary>
        public string RaceId { get; set; } = string.Empty;

        /// <summary>Игровая секунда последнего появления.</summary>
        public long LastSpawnSecond { get; set; }
    }

    /// <summary>DTO активной хоррорной встречи.</summary>
    public sealed class ActiveHorrorData
    {
        /// <summary>Идентификатор встречи.</summary>
        public ulong Id { get; set; }

        /// <summary>Производный сид.</summary>
        public ulong Seed { get; set; }

        /// <summary>Слаг расы.</summary>
        public string RaceId { get; set; } = string.Empty;

        /// <summary>Ключ места.</summary>
        public ulong SiteKey { get; set; }

        /// <summary>Тип места.</summary>
        public HorrorSiteKind SiteKind { get; set; }

        /// <summary>Биом.</summary>
        public HorrorBiome Biome { get; set; }

        /// <summary>Игровая секунда появления.</summary>
        public long SpawnedAtSecond { get; set; }

        /// <summary>Игровая секунда исчезновения.</summary>
        public long ExpiresAtSecond { get; set; }

        /// <summary>Текущая стадия.</summary>
        public HorrorEncounterStage Stage { get; set; }

        /// <summary>Игровая секунда входа в текущую стадию.</summary>
        public long StageEnteredAtSecond { get; set; }

        /// <summary>Сколько предупреждений показано.</summary>
        public int WarningsShown { get; set; }
    }

    /// <summary>DTO активного плена.</summary>
    public sealed class CaptivityData
    {
        /// <summary>Идентификатор плена.</summary>
        public ulong Id { get; set; }

        /// <summary>Производный сид.</summary>
        public ulong Seed { get; set; }

        /// <summary>Идентификатор встречи.</summary>
        public ulong EncounterId { get; set; }

        /// <summary>Слаг расы.</summary>
        public string RaceId { get; set; } = string.Empty;

        /// <summary>Ключ места.</summary>
        public ulong SiteKey { get; set; }

        /// <summary>Игровая секунда захвата.</summary>
        public long CapturedAtSecond { get; set; }

        /// <summary>Число «игр» пленителей.</summary>
        public int TormentCount { get; set; }

        /// <summary>Число провалов.</summary>
        public int FailedAttempts { get; set; }

        /// <summary>Флаги травм.</summary>
        public HorrorInjuries Injuries { get; set; }

        /// <summary>Потерянное снаряжение.</summary>
        public int LostGearUnits { get; set; }

        /// <summary>Потерянные кредиты.</summary>
        public int LostCredits { get; set; }
    }
}