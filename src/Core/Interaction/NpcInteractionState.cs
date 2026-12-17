using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Interaction;

/// <summary>Короткая запись истории взаимодействия с NPC.</summary>
public sealed class NpcInteractionHistoryEntry
{
    /// <summary>Игровое время, с.</summary>
    public long Second { get; set; }

    /// <summary>Намерение или жест.</summary>
    public NpcChatIntent Intent { get; set; }

    /// <summary>Источник.</summary>
    public NpcInteractionSource Source { get; set; }

    /// <summary>Эмоция NPC.</summary>
    public NpcMood Emotion { get; set; }

    /// <summary>Сдвиг доверия.</summary>
    public int TrustDelta { get; set; }

    /// <summary>Сдвиг страха.</summary>
    public int FearDelta { get; set; }

    /// <summary>Сдвиг уважения.</summary>
    public int RespectDelta { get; set; }

    /// <summary>Сдвиг тревоги.</summary>
    public int AlertDelta { get; set; }

    /// <summary>Сдвиг розыска.</summary>
    public int WantedDelta { get; set; }

    /// <summary>Первая реплика или машинное описание.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Детерминированный хеш решения.</summary>
    public ulong DecisionHash { get; set; }

    /// <summary>Копия записи.</summary>
    public NpcInteractionHistoryEntry Clone() => new()
    {
        Second = Second,
        Intent = Intent,
        Source = Source,
        Emotion = Emotion,
        TrustDelta = TrustDelta,
        FearDelta = FearDelta,
        RespectDelta = RespectDelta,
        AlertDelta = AlertDelta,
        WantedDelta = WantedDelta,
        Text = Text,
        DecisionHash = DecisionHash,
    };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        Second = Math.Max(0L, Second);
        if (!Enum.IsDefined(Intent))
        {
            Intent = NpcChatIntent.Unknown;
        }

        if (!Enum.IsDefined(Source))
        {
            Source = NpcInteractionSource.Chat;
        }

        if (!Enum.IsDefined(Emotion))
        {
            Emotion = NpcMood.Calm;
        }

        TrustDelta = InteractionJson.Clamp(TrustDelta, -1000, 1000);
        FearDelta = InteractionJson.Clamp(FearDelta, -1000, 1000);
        RespectDelta = InteractionJson.Clamp(RespectDelta, -1000, 1000);
        AlertDelta = InteractionJson.Clamp(AlertDelta, -1000, 1000);
        WantedDelta = InteractionJson.Clamp(WantedDelta, -6, 6);
        Text = InteractionJson.NormalizeText(Text, InteractionJson.MaxTextLength);
    }
}

/// <summary>Долговременное состояние взаимодействия с одним NPC.</summary>
/// <remarks>
/// Доверие, страх, уважение, тревога, розыск и скидка накапливаются из
/// <see cref="NpcInteractionEffect"/> с клампами. История ограничена, состояние
/// сериализуется через <see cref="NpcInteractionSaveState"/> (schema 1).
/// </remarks>
public sealed class NpcInteractionState
{
    /// <summary>Максимум записей истории.</summary>
    public const int MaxHistoryEntries = 32;

    /// <summary>Идентификатор NPC.</summary>
    public ulong NpcId { get; set; }

    /// <summary>Доверие −1000…+1000.</summary>
    public int Trust { get; set; }

    /// <summary>Страх −1000…+1000.</summary>
    public int Fear { get; set; }

    /// <summary>Уважение/репутация −1000…+1000.</summary>
    public int Respect { get; set; }

    /// <summary>Тревога/готовность охраны 0…1000.</summary>
    public int Alert { get; set; }

    /// <summary>Уровень розыска 0…6.</summary>
    public int WantedLevel { get; set; }

    /// <summary>Текущая скидка на торговлю 0…500 permille.</summary>
    public int TradeDiscountPermille { get; set; }

    /// <summary>Число ходов разговора.</summary>
    public int Turns { get; set; }

    /// <summary>Последнее намерение.</summary>
    public NpcChatIntent LastIntent { get; set; }

    /// <summary>Последняя эмоция.</summary>
    public NpcMood LastEmotion { get; set; } = NpcMood.Calm;

    /// <summary>Последний источник.</summary>
    public NpcInteractionSource LastSource { get; set; }

    /// <summary>Хеш последнего решения.</summary>
    public ulong LastDecisionHash { get; set; }

    /// <summary>История последних взаимодействий.</summary>
    public List<NpcInteractionHistoryEntry> History { get; set; } = new();

    /// <summary>Создаёт нейтральное состояние для NPC.</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    public static NpcInteractionState Create(ulong npcId) => new() { NpcId = npcId };

    /// <summary>Применяет результат взаимодействия к состоянию.</summary>
    /// <param name="result">Результат разговора/голоса/жеста.</param>
    /// <param name="second">Игровое время, с.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="result"/> равен <see langword="null"/>.</exception>
    public void Apply(NpcInteractionResult result, long second)
    {
        ArgumentNullException.ThrowIfNull(result);
        History ??= new List<NpcInteractionHistoryEntry>();
        NpcInteractionEffect effect = result.Effect;
        Trust = InteractionJson.Clamp(Trust + effect.TrustDelta, -1000, 1000);
        Fear = InteractionJson.Clamp(Fear + effect.FearDelta, -1000, 1000);
        Respect = InteractionJson.Clamp(Respect + effect.RespectDelta, -1000, 1000);
        Alert = InteractionJson.Clamp(Alert + effect.AlertDelta, 0, 1000);
        WantedLevel = InteractionJson.Clamp(WantedLevel + effect.WantedDelta, 0, 6);
        if (effect.TradeDiscountPermille > 0)
        {
            TradeDiscountPermille = InteractionJson.Clamp(effect.TradeDiscountPermille, 0, 500);
        }

        if (effect.CallsGuards)
        {
            Alert = Math.Max(Alert, 500);
        }

        Turns++;
        LastIntent = result.Intent;
        LastEmotion = result.Emotion;
        LastSource = result.Source;
        LastDecisionHash = result.DecisionHash;
        History.Add(new NpcInteractionHistoryEntry
        {
            Second = Math.Max(0L, second),
            Intent = result.Intent,
            Source = result.Source,
            Emotion = result.Emotion,
            TrustDelta = effect.TrustDelta,
            FearDelta = effect.FearDelta,
            RespectDelta = effect.RespectDelta,
            AlertDelta = effect.AlertDelta,
            WantedDelta = effect.WantedDelta,
            Text = result.Lines.Count > 0 ? result.Lines[0].Text : result.Summary,
            DecisionHash = result.DecisionHash,
        });
        while (History.Count > MaxHistoryEntries)
        {
            History.RemoveAt(0);
        }

        Normalize();
    }

    /// <summary>Копия состояния.</summary>
    public NpcInteractionState Clone()
    {
        var copy = new NpcInteractionState
        {
            NpcId = NpcId,
            Trust = Trust,
            Fear = Fear,
            Respect = Respect,
            Alert = Alert,
            WantedLevel = WantedLevel,
            TradeDiscountPermille = TradeDiscountPermille,
            Turns = Turns,
            LastIntent = LastIntent,
            LastEmotion = LastEmotion,
            LastSource = LastSource,
            LastDecisionHash = LastDecisionHash,
        };
        if (History is not null)
        {
            for (int i = 0; i < History.Count; i++)
            {
                copy.History.Add(History[i].Clone());
            }
        }

        return copy;
    }

    /// <summary>Нормализует состояние и историю.</summary>
    public void Normalize()
    {
        Trust = InteractionJson.Clamp(Trust, -1000, 1000);
        Fear = InteractionJson.Clamp(Fear, -1000, 1000);
        Respect = InteractionJson.Clamp(Respect, -1000, 1000);
        Alert = InteractionJson.Clamp(Alert, 0, 1000);
        WantedLevel = InteractionJson.Clamp(WantedLevel, 0, 6);
        TradeDiscountPermille = InteractionJson.Clamp(TradeDiscountPermille, 0, 500);
        Turns = InteractionJson.Clamp(Turns, 0, 1_000_000);
        if (!Enum.IsDefined(LastIntent))
        {
            LastIntent = NpcChatIntent.Unknown;
        }

        if (!Enum.IsDefined(LastEmotion))
        {
            LastEmotion = NpcMood.Calm;
        }

        if (!Enum.IsDefined(LastSource))
        {
            LastSource = NpcInteractionSource.Chat;
        }

        History ??= new List<NpcInteractionHistoryEntry>();
        var normalized = new List<NpcInteractionHistoryEntry>(History.Count);
        for (int i = 0; i < History.Count; i++)
        {
            NpcInteractionHistoryEntry? entry = History[i];
            if (entry is null)
            {
                continue;
            }

            entry.Normalize();
            normalized.Add(entry);
        }

        while (normalized.Count > MaxHistoryEntries)
        {
            normalized.RemoveAt(0);
        }

        History = normalized;
    }
}

/// <summary>
/// Сохраняемый набор состояний взаимодействия (JSON schema 1).
/// </summary>
/// <remarks>
/// При загрузке <see cref="Normalize"/> чинит null-коллекции, отбрасывает состояния без
/// <see cref="NpcInteractionState.NpcId"/> и дубликаты, сортирует по id и ограничивает размер.
/// </remarks>
public sealed class NpcInteractionSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимум состояний в одном сохранении.</summary>
    public const int MaxStates = 256;

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Состояния NPC.</summary>
    public List<NpcInteractionState> States { get; set; } = new();

    /// <summary>Сериализует набор состояний в JSON camelCase.</summary>
    /// <param name="state">Набор состояний.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(NpcInteractionSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, InteractionJson.Options);
    }

    /// <summary>Разбирает и нормализует JSON состояний.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static NpcInteractionSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение взаимодействия с NPC.");
        }

        try
        {
            NpcInteractionSaveState? state = JsonSerializer.Deserialize<NpcInteractionSaveState>(
                json,
                InteractionJson.Options);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение взаимодействия не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы взаимодействия: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение взаимодействия повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение взаимодействия имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованный результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out NpcInteractionSaveState? state)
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
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    /// <summary>Нормализует набор состояний.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        States ??= new List<NpcInteractionState>();
        var candidates = new List<NpcInteractionState>(States.Count);
        var seen = new HashSet<ulong>();
        for (int i = 0; i < States.Count; i++)
        {
            NpcInteractionState? state = States[i];
            if (state is null || state.NpcId == 0UL || !seen.Add(state.NpcId))
            {
                continue;
            }

            state.Normalize();
            candidates.Add(state);
        }

        candidates.Sort(static (left, right) => left.NpcId.CompareTo(right.NpcId));
        if (candidates.Count > MaxStates)
        {
            candidates.RemoveRange(0, candidates.Count - MaxStates);
        }

        States = candidates;
    }
}