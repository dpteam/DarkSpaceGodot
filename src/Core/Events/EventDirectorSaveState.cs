using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Events;

/// <summary>
/// Сохраняемое состояние директора событий Phase 0 (data-only DTO для будущего сейва v2).
/// </summary>
/// <remarks>
/// Сериализуется в JSON инвариантной культуры и не подключается к <c>SaveGame</c> v1.
/// Хранит только целочисленные/строковые/enum-поля; производные свойства не сохраняются.
/// </remarks>
public sealed class EventDirectorSaveState
{
    /// <summary>Текущая версия схемы состояния директора событий.</summary>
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

    /// <summary>Номер смены/забега.</summary>
    public int RunIndex { get; set; }

    /// <summary>Старковый тик смены в секундах.</summary>
    public long StartTickSeconds { get; set; }

    /// <summary>Текущая игровая секунда на момент сохранения.</summary>
    public long ClockSeconds { get; set; }

    /// <summary>Число перемешиваний колоды после первичного (0 — колода ещё не исчерпывалась).</summary>
    public long ReshuffleCount { get; set; }

    /// <summary>Число розыгрышей за смену.</summary>
    public int DrawCount { get; set; }

    /// <summary>Число разрешённых исходов за смену.</summary>
    public long OutcomeCount { get; set; }

    /// <summary>Идентификатор последней разыгранной карты (пусто, если розыгрышей не было).</summary>
    public string LastDrawnCardId { get; set; } = string.Empty;

    /// <summary>Секунда, с которой разрешён следующий розыгрыш.</summary>
    public long NextDrawAllowedSecond { get; set; }

    /// <summary>Оставшиеся в колоде карты в порядке очереди (сверху — первая).</summary>
    public List<string> Deck { get; set; } = new();

    /// <summary>Идентификаторы разыгранных карт в порядке розыгрыша.</summary>
    public List<string> PlayedCardIds { get; set; } = new();

    /// <summary>Кулдауны карт: последняя секунда розыгрыша.</summary>
    public List<CardCooldownData> Cooldowns { get; set; } = new();

    /// <summary>Активные (неразрешённые) экземпляры событий.</summary>
    public List<ActiveEventData> ActiveEvents { get; set; } = new();

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    /// <param name="state">Состояние директора.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(EventDirectorSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static EventDirectorSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение директора событий.");
        }

        try
        {
            EventDirectorSaveState? state = JsonConvert.DeserializeObject<EventDirectorSaveState>(json, JsonSettings);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение директора событий не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение директора событий повреждено.", ex);
        }
    }

    /// <summary>DTO кулдауна карты.</summary>
    public sealed class CardCooldownData
    {
        /// <summary>Идентификатор карты.</summary>
        public string CardId { get; set; } = string.Empty;

        /// <summary>Игровая секунда последнего розыгрыша карты.</summary>
        public long LastPlayedSecond { get; set; }
    }

    /// <summary>DTO активного экземпляра события.</summary>
    public sealed class ActiveEventData
    {
        /// <summary>Идентификатор экземпляра в смене.</summary>
        public long InstanceId { get; set; }

        /// <summary>Идентификатор карты.</summary>
        public string CardId { get; set; } = string.Empty;

        /// <summary>Локация контекста при розыгрыше.</summary>
        public EventLocation Location { get; set; }

        /// <summary>Секунда розыгрыша.</summary>
        public long DrawnAtSecond { get; set; }

        /// <summary>Секунда истечения окна выбора.</summary>
        public long ExpiresAtSecond { get; set; }
    }
}
