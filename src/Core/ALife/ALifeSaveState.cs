using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using Newtonsoft.Json;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Сохраняемое состояние A-Life Phase 0 (простые DTO без производных котировок).
/// </summary>
/// <remarks>
/// Сериализуется в JSON инвариантной культуры только для round-trip тестов/будущего сейва v2;
/// в <c>SaveGame</c> v1 Phase 0 не подключается. Все поля целочисленные/строковые/bool.
/// </remarks>
public sealed class ALifeSaveState
{
    /// <summary>Текущая версия схемы состояния A-Life Phase 0.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы структуры сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; set; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Был ли слой включён при сохранении.</summary>
    public bool Enabled { get; set; }

    /// <summary>Игровые секунды часов.</summary>
    public long ClockSeconds { get; set; }

    /// <summary>Режим часов.</summary>
    public ALifeClockMode ClockMode { get; set; }

    /// <summary>UTC-тики якоря реального времени.</summary>
    public long ClockAnchorUtcTicks { get; set; }

    /// <summary>Установлен ли якорь реального времени.</summary>
    public bool ClockHasAnchor { get; set; }

    /// <summary>Секунда последнего шага фракций.</summary>
    public long LastFactionStepSecond { get; set; }

    /// <summary>Фракции в порядке enum.</summary>
    public List<FactionSaveData> Factions { get; set; } = new();

    /// <summary>Якорные клетки в порядке возрастания упакованного ключа.</summary>
    public List<CellSaveData> Cells { get; set; } = new();

    /// <summary>Кольцо новостей.</summary>
    public List<NewsSaveData> News { get; set; } = new();

    /// <summary>Опциональное состояние слоя войн Phase 3a; <see langword="null"/> при выключенном слое.</summary>
    public WarsSaveData? Wars { get; set; }

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    /// <param name="state">Состояние A-Life.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ALifeSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="System.IO.InvalidDataException">Если JSON пуст, повреждён или даёт null.</exception>
    public static ALifeSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new System.IO.InvalidDataException("Пустое сохранение A-Life.");
        }

        try
        {
            ALifeSaveState? state = JsonConvert.DeserializeObject<ALifeSaveState>(json, JsonSettings);
            if (state == null)
            {
                throw new System.IO.InvalidDataException("Сохранение A-Life не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new System.IO.InvalidDataException("Сохранение A-Life повреждено.", ex);
        }
    }

    /// <summary>DTO фракции.</summary>
    public sealed class FactionSaveData
    {
        /// <summary>Фракция.</summary>
        public FactionType Faction { get; set; }

        /// <summary>Казна.</summary>
        public int Treasury { get; set; }

        /// <summary>Военная сила.</summary>
        public int MilitaryStrength { get; set; }

        /// <summary>Стабильность permille.</summary>
        public int StabilityPermille { get; set; }

        /// <summary>Агрессия permille.</summary>
        public int AggressionPermille { get; set; }

        /// <summary>Усталость от войны permille.</summary>
        public int WarWearinessPermille { get; set; }

        /// <summary>Цель фракции.</summary>
        public FactionGoal Goal { get; set; }

        /// <summary>Симметричные отношения 4×4.</summary>
        public int[] Relations { get; set; } = Array.Empty<int>();

        /// <summary>Секунда последнего шага.</summary>
        public long LastStepSecond { get; set; }
    }

    /// <summary>DTO клетки системы.</summary>
    public sealed class CellSaveData
    {
        /// <summary>Индекс галактики.</summary>
        public int GalaxyIndex { get; set; }

        /// <summary>Индекс системы.</summary>
        public int SystemIndex { get; set; }

        /// <summary>Имя системы.</summary>
        public string SystemName { get; set; } = string.Empty;

        /// <summary>Есть ли станция.</summary>
        public bool HasStation { get; set; }

        /// <summary>Тип экономики.</summary>
        public EconomyType Economy { get; set; }

        /// <summary>Контролирующая фракция.</summary>
        public FactionType ControllingFaction { get; set; }

        /// <summary>Экономика станции или null.</summary>
        public StationSaveData? Station { get; set; }

        /// <summary>Безопасность permille.</summary>
        public int SecurityPermille { get; set; }

        /// <summary>Пиратская активность permille.</summary>
        public int PirateHeatPermille { get; set; }

        /// <summary>Настроение permille.</summary>
        public int HappinessPermille { get; set; }

        /// <summary>Процветание permille.</summary>
        public int ProsperityPermille { get; set; }

        /// <summary>Население.</summary>
        public int Population { get; set; }

        /// <summary>Флаги станции.</summary>
        public StationFlags Flags { get; set; }

        /// <summary>Базовая безопасность permille.</summary>
        public int BaseSecurityPermille { get; set; }

        /// <summary>Базовое настроение permille.</summary>
        public int BaseHappinessPermille { get; set; }

        /// <summary>Базовое процветание permille.</summary>
        public int BaseProsperityPermille { get; set; }

        /// <summary>Просчитанная секунда.</summary>
        public long LastEvaluatedSecond { get; set; }

        /// <summary>Секунда последнего визита.</summary>
        public long LastVisitedSecond { get; set; }

        /// <summary>Якорная ли клетка.</summary>
        public bool Anchored { get; set; }

        /// <summary>Активна ли клетка.</summary>
        public bool Active { get; set; }

        /// <summary>Счётчик шагов до соц. обновления.</summary>
        public int SocialStepCounter { get; set; }

        /// <summary>Номер локальных суток.</summary>
        public int LocalDay { get; set; }

        /// <summary>Счётчик новостей клетки.</summary>
        public int NewsCount { get; set; }
    }

    /// <summary>DTO экономики станции.</summary>
    public sealed class StationSaveData
    {
        /// <summary>Уровень экономики 0..7.</summary>
        public int EconomyLevel { get; set; }

        /// <summary>Базовый целевой запас.</summary>
        public int[] BaseTarget { get; set; } = Array.Empty<int>();

        /// <summary>Базовая флуктуация цены.</summary>
        public int[] BaseFluctuation { get; set; } = Array.Empty<int>();

        /// <summary>Текущий запас.</summary>
        public int[] Stock { get; set; } = Array.Empty<int>();

        /// <summary>Спрос permille.</summary>
        public int[] DemandPermille { get; set; } = Array.Empty<int>();

        /// <summary>Давление сделок permille.</summary>
        public int[] TradeBiasPermille { get; set; } = Array.Empty<int>();

        /// <summary>Событийный модификатор цены permille.</summary>
        public int[] EventBiasPermille { get; set; } = Array.Empty<int>();
    }

    /// <summary>DTO слоя войн Phase 3a.</summary>
    public sealed class WarsSaveData
    {
        /// <summary>Счётчик идентификаторов новостей войн.</summary>
        public int NewsSequence { get; set; }

        /// <summary>История войн (включая завершённые).</summary>
        public List<WarSaveData> Wars { get; set; } = new();

        /// <summary>Активные союзы.</summary>
        public List<AllianceSaveData> Alliances { get; set; } = new();

        /// <summary>Потоки беженцев (включая завершённые).</summary>
        public List<RefugeeFlowSaveData> RefugeeFlows { get; set; } = new();

        /// <summary>Смены контроля систем по итогам войн.</summary>
        public List<WarCaptureSaveData> Captures { get; set; } = new();
    }

    /// <summary>DTO войны.</summary>
    public sealed class WarSaveData
    {
        /// <summary>Идентификатор войны.</summary>
        public ulong WarId { get; set; }

        /// <summary>Атакующая фракция.</summary>
        public FactionType Attacker { get; set; }

        /// <summary>Обороняющаяся фракция.</summary>
        public FactionType Defender { get; set; }

        /// <summary>Секунда начала.</summary>
        public long StartSecond { get; set; }

        /// <summary>Секунда последнего шага.</summary>
        public long LastStepSecond { get; set; }

        /// <summary>Исход.</summary>
        public WarOutcome Outcome { get; set; }

        /// <summary>Секунда завершения.</summary>
        public long EndedSecond { get; set; }

        /// <summary>Очки атакующего.</summary>
        public int AttackerScore { get; set; }

        /// <summary>Очки защитника.</summary>
        public int DefenderScore { get; set; }

        /// <summary>Интенсивность permille.</summary>
        public int IntensityPermille { get; set; }

        /// <summary>Число сражений.</summary>
        public int Battles { get; set; }

        /// <summary>Есть ли фронтовая система.</summary>
        public bool HasFront { get; set; }

        /// <summary>Индекс галактики фронта.</summary>
        public int FrontGalaxyIndex { get; set; }

        /// <summary>Индекс системы фронта.</summary>
        public int FrontSystemIndex { get; set; }

        /// <summary>Захвачен ли текущий фронт.</summary>
        public bool FrontCaptured { get; set; }

        /// <summary>Активна ли блокада.</summary>
        public bool BlockadeActive { get; set; }

        /// <summary>Секунда начала блокады.</summary>
        public long BlockadeSinceSecond { get; set; }

        /// <summary>Захваты атакующего.</summary>
        public int CapturesAttacker { get; set; }

        /// <summary>Захваты защитника.</summary>
        public int CapturesDefender { get; set; }

        /// <summary>Перемещено беженцев.</summary>
        public int RefugeesMoved { get; set; }

        /// <summary>Счётчик новостей войны.</summary>
        public int NewsCount { get; set; }
    }

    /// <summary>DTO союза.</summary>
    public sealed class AllianceSaveData
    {
        /// <summary>Первая фракция.</summary>
        public FactionType First { get; set; }

        /// <summary>Вторая фракция.</summary>
        public FactionType Second { get; set; }

        /// <summary>Секунда заключения.</summary>
        public long SinceSecond { get; set; }

        /// <summary>Сплочённость permille.</summary>
        public int CohesionPermille { get; set; }
    }

    /// <summary>DTO потока беженцев.</summary>
    public sealed class RefugeeFlowSaveData
    {
        /// <summary>Идентификатор потока.</summary>
        public ulong FlowId { get; set; }

        /// <summary>Галактика-источник.</summary>
        public int FromGalaxyIndex { get; set; }

        /// <summary>Система-источник.</summary>
        public int FromSystemIndex { get; set; }

        /// <summary>Галактика-убежище.</summary>
        public int ToGalaxyIndex { get; set; }

        /// <summary>Система-убежище.</summary>
        public int ToSystemIndex { get; set; }

        /// <summary>Фракция-источник.</summary>
        public FactionType Origin { get; set; }

        /// <summary>Война-причина.</summary>
        public ulong WarId { get; set; }

        /// <summary>Секунда создания.</summary>
        public long StartSecond { get; set; }

        /// <summary>Секунда завершения (0 — поток ещё не завершён).</summary>
        public long EndSecond { get; set; }

        /// <summary>Перемещено беженцев.</summary>
        public int MovedPopulation { get; set; }

        /// <summary>Активен ли поток.</summary>
        public bool Active { get; set; }
    }

    /// <summary>DTO смены контроля системы.</summary>
    public sealed class WarCaptureSaveData
    {
        /// <summary>Галактика.</summary>
        public int GalaxyIndex { get; set; }

        /// <summary>Система.</summary>
        public int SystemIndex { get; set; }

        /// <summary>Новый контролёр.</summary>
        public FactionType Controller { get; set; }

        /// <summary>Война-причина.</summary>
        public ulong WarId { get; set; }

        /// <summary>Секунда захвата.</summary>
        public long Second { get; set; }
    }

    /// <summary>DTO новости.</summary>
    public sealed class NewsSaveData
    {
        /// <summary>Идентификатор новости.</summary>
        public ulong NewsId { get; set; }

        /// <summary>Секунда создания.</summary>
        public long CreatedSecond { get; set; }

        /// <summary>Категория.</summary>
        public NewsCategory Category { get; set; }

        /// <summary>Код шаблона.</summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>Галактика-источник.</summary>
        public int SourceGalaxyIndex { get; set; }

        /// <summary>Система-источник.</summary>
        public int SourceSystemIndex { get; set; }

        /// <summary>Текст новости.</summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>Важность 0..1000.</summary>
        public int Importance { get; set; }

        /// <summary>Секунда устаревания.</summary>
        public long ExpireSecond { get; set; }
    }
}
