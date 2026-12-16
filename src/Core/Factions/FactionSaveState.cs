using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Factions;

/// <summary>
/// Сохраняемое состояние модуля фракций и политики Phase 0 (data-only DTO для будущего сейва v2).
/// </summary>
/// <remarks>
/// <para>
/// Сериализуется в JSON инвариантной культуры и не подключается к <c>SaveGame</c> v1.
/// Хранит только целочисленные/строковые/enum-поля; производные тексты событий и эффектов
/// восстанавливаются детерминированно из каталога и сида.
/// </para>
/// <para>
/// <see cref="FactionSystem.Restore"/> валидирует структуру целиком до создания состояния:
/// битый JSON, неверные версии, размеры массивов, дубликаты и выход за диапазоны дают
/// <see cref="InvalidDataException"/> без частичного применения.
/// </para>
/// </remarks>
public sealed class FactionSaveState
{
    /// <summary>Текущая версия схемы состояния модуля фракций.</summary>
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

    /// <summary>Версия правил/формул политики.</summary>
    public int RulesetVersion { get; set; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Секунда следующей плановой проверки событий.</summary>
    public long NextCheckSecond { get; set; }

    /// <summary>Начало текущего бюджетного окна событий.</summary>
    public long WindowStartSecond { get; set; }

    /// <summary>Число событий в текущем бюджетном окне.</summary>
    public int EventsInWindow { get; set; }

    /// <summary>Счётчик сгенерированных событий.</summary>
    public int EventSequence { get; set; }

    /// <summary>Симметричная матрица отношений 6×6 (36 значений, построчно).</summary>
    public int[] Relations { get; set; } = Array.Empty<int>();

    /// <summary>Репутация акторов (игрок и кланы).</summary>
    public List<ActorSaveData> Actors { get; set; } = new();

    /// <summary>Политическое состояние фракций (лидеры).</summary>
    public List<FactionPoliticsSaveData> Politics { get; set; } = new();

    /// <summary>Кулдауны типов событий.</summary>
    public List<CooldownSaveData> Cooldowns { get; set; } = new();

    /// <summary>Активные (ожидающие выбора) события.</summary>
    public List<ActiveEventSaveData> ActiveEvents { get; set; } = new();

    /// <summary>Активные политические эффекты.</summary>
    public List<ActiveEffectSaveData> ActiveEffects { get; set; } = new();

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(FactionSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static FactionSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение фракций.");
        }

        try
        {
            FactionSaveState? state = JsonConvert.DeserializeObject<FactionSaveState>(json, JsonSettings);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение фракций не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение фракций повреждено.", ex);
        }
    }

    /// <summary>DTO репутации актора по всем фракциям.</summary>
    public sealed class ActorSaveData
    {
        /// <summary>Идентификатор актора (например, <c>player</c> или <c>clan:void</c>).</summary>
        public string ActorId { get; set; } = string.Empty;

        /// <summary>Репутация по фракциям в порядке enum (6 значений).</summary>
        public int[] Reputation { get; set; } = Array.Empty<int>();
    }

    /// <summary>DTO политического состояния фракции.</summary>
    public sealed class FactionPoliticsSaveData
    {
        /// <summary>Фракция.</summary>
        public FactionId Faction { get; set; }

        /// <summary>Индекс лидера в списке кандидатов каталога.</summary>
        public int LeaderIndex { get; set; }

        /// <summary>Имя лидера (должно совпадать с кандидатом).</summary>
        public string LeaderName { get; set; } = string.Empty;

        /// <summary>Секунда последней смены лидера (0 — начальный лидер).</summary>
        public long LastLeaderChangeSecond { get; set; }
    }

    /// <summary>DTO кулдауна типа события.</summary>
    public sealed class CooldownSaveData
    {
        /// <summary>Тип события.</summary>
        public FactionEventType EventType { get; set; }

        /// <summary>Секунда последнего срабатывания.</summary>
        public long LastTriggeredSecond { get; set; }
    }

    /// <summary>DTO активного (ожидающего выбора) события.</summary>
    public sealed class ActiveEventSaveData
    {
        /// <summary>Детерминированный идентификатор события.</summary>
        public ulong EventId { get; set; }

        /// <summary>Тип события.</summary>
        public FactionEventType Type { get; set; }

        /// <summary>Фракция события.</summary>
        public FactionId Faction { get; set; }

        /// <summary>Вторая фракция для дельты отношений.</summary>
        public FactionId RivalFaction { get; set; }

        /// <summary>Индекс галактики системы события.</summary>
        public int GalaxyIndex { get; set; }

        /// <summary>Индекс системы события.</summary>
        public int SystemIndex { get; set; }

        /// <summary>Секунда создания события.</summary>
        public long CreatedSecond { get; set; }

        /// <summary>Последняя секунда окна выбора.</summary>
        public long ChoiceExpiresSecond { get; set; }
    }

    /// <summary>DTO активного политического эффекта.</summary>
    public sealed class ActiveEffectSaveData
    {
        /// <summary>Идентификатор эффекта.</summary>
        public ulong EffectId { get; set; }

        /// <summary>Идентификатор события-источника.</summary>
        public ulong SourceEventId { get; set; }

        /// <summary>Тип события-источника.</summary>
        public FactionEventType EventType { get; set; }

        /// <summary>Фракция эффекта.</summary>
        public FactionId Faction { get; set; }

        /// <summary>Индекс галактики системы эффекта.</summary>
        public int GalaxyIndex { get; set; }

        /// <summary>Индекс системы эффекта.</summary>
        public int SystemIndex { get; set; }

        /// <summary>Товар эффекта (−1 — все товары).</summary>
        public int CommodityId { get; set; }

        /// <summary>Секунда начала действия.</summary>
        public long CreatedSecond { get; set; }

        /// <summary>Секунда окончания действия (не включительно).</summary>
        public long ExpiresSecond { get; set; }

        /// <summary>Надбавка к ценам, permille.</summary>
        public int PriceBiasPermille { get; set; }

        /// <summary>Надбавка к пошлине, permille.</summary>
        public int TariffPermille { get; set; }

        /// <summary>Надбавка к награде за миссии, permille.</summary>
        public int MissionRewardBiasPermille { get; set; }

        /// <summary>Блокирует ли эффект открытую торговлю.</summary>
        public bool BlocksTrade { get; set; }

        /// <summary>Открывает ли эффект запретные товары.</summary>
        public bool UnlocksForbidden { get; set; }

        /// <summary>Короткая подпись эффекта для UI/журнала.</summary>
        public string Label { get; set; } = string.Empty;
    }
}
