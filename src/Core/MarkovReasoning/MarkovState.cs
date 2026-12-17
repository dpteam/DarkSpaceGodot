using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>
/// Сохраняемое состояние модуля мыслей и разговоров Phase 0 (схема 1).
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase с инвариантной культурой, перечисления — строками.
/// Схема версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </para>
/// <para>
/// <see cref="Normalize"/> чинит null-коллекции, дубликаты, отрицательные счётчики,
/// клампит лимиты и длины; битые фразы и пустые корпуса отбрасываются. Битые данные
/// не роняют загрузку: <see cref="TryFromJson"/> возвращает <see langword="false"/>.
/// </para>
/// </remarks>
public sealed class MarkovState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимум корпусов в сохранении.</summary>
    public const int MaxCorpora = 64;

    /// <summary>Максимум фраз в одном корпусе при загрузке.</summary>
    public const int MaxPhrasesPerCorpus = 96;

    /// <summary>Максимум записей памяти при загрузке.</summary>
    public const int MaxMemories = 64;

    /// <summary>Максимум записей в одной памяти.</summary>
    public const int MaxMemoryEntries = 32;

    /// <summary>Максимум кулдаунов разговоров.</summary>
    public const int MaxCooldowns = 4096;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента (лексика/шаблоны).</summary>
    public int ContentVersion { get; set; } = MarkovSeeds.ContentVersion;

    /// <summary>Версия правил (веса/лимиты/формулы).</summary>
    public int RulesetVersion { get; set; } = MarkovSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Всего сгенерированных мыслей/реплик.</summary>
    public long TotalThoughts { get; set; }

    /// <summary>Всего проведённых разговоров.</summary>
    public long TotalConversations { get; set; }

    /// <summary>Всего мутаций/обучений корпусов.</summary>
    public long TotalMutations { get; set; }

    /// <summary>Корпуса (по одному на тип мысли).</summary>
    public List<MarkovCorpus> Corpora { get; set; } = new();

    /// <summary>Память говорящих.</summary>
    public List<ThoughtMemory> Memories { get; set; } = new();

    /// <summary>Кулдауны разговоров NPC.</summary>
    public List<ConversationCooldown> Cooldowns { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(MarkovState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON состояния.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static MarkovState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение мыслей и разговоров.");
        }

        try
        {
            MarkovState? state = JsonSerializer.Deserialize<MarkovState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение мыслей и разговоров не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы мыслей и разговоров: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение мыслей и разговоров повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение мыслей и разговоров имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON разобран и версия схемы совместима.</returns>
    public static bool TryFromJson(string? json, out MarkovState? state)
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

    /// <summary>Создаёт глубокую нормализованную копию состояния.</summary>
    public MarkovState Clone()
    {
        var copy = new MarkovState
        {
            SchemaVersion = CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            CurrentSecond = CurrentSecond,
            TotalThoughts = TotalThoughts,
            TotalConversations = TotalConversations,
            TotalMutations = TotalMutations,
        };
        for (int i = 0; i < Corpora.Count; i++)
        {
            copy.Corpora.Add(Corpora[i].Clone());
        }

        for (int i = 0; i < Memories.Count; i++)
        {
            copy.Memories.Add(Memories[i].Clone());
        }

        for (int i = 0; i < Cooldowns.Count; i++)
        {
            copy.Cooldowns.Add(new ConversationCooldown
            {
                NpcId = Cooldowns[i].NpcId,
                LastTalkSecond = Cooldowns[i].LastTalkSecond,
            });
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует состояние: версии, счётчики, корпуса, память, кулдауны.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        ContentVersion = ContentVersion <= 0 ? MarkovSeeds.ContentVersion : ContentVersion;
        RulesetVersion = RulesetVersion <= 0 ? MarkovSeeds.RulesetVersion : RulesetVersion;
        CurrentSecond = Math.Max(0L, CurrentSecond);
        TotalThoughts = Math.Max(0L, TotalThoughts);
        TotalConversations = Math.Max(0L, TotalConversations);
        TotalMutations = Math.Max(0L, TotalMutations);

        Corpora ??= new List<MarkovCorpus>();
        var acceptedCorpora = new List<MarkovCorpus>(Corpora.Count);
        var seenKinds = new HashSet<MarkovThoughtKind>();
        for (int i = 0; i < Corpora.Count && acceptedCorpora.Count < MaxCorpora; i++)
        {
            MarkovCorpus? corpus = Corpora[i];
            if (corpus is null)
            {
                continue;
            }

            corpus.Normalize(MaxPhrasesPerCorpus);
            if (corpus.Count == 0 || !seenKinds.Add(corpus.Kind))
            {
                continue;
            }

            acceptedCorpora.Add(corpus);
        }

        Corpora = acceptedCorpora;

        Memories ??= new List<ThoughtMemory>();
        var acceptedMemories = new List<ThoughtMemory>(Memories.Count);
        var seenOwners = new HashSet<ulong>();
        for (int i = 0; i < Memories.Count && acceptedMemories.Count < MaxMemories; i++)
        {
            ThoughtMemory? memory = Memories[i];
            if (memory is null)
            {
                continue;
            }

            memory.Capacity = Math.Clamp(memory.Capacity, 1, MaxMemoryEntries);
            memory.Normalize();
            if (memory.Count == 0 || !seenOwners.Add(memory.OwnerId))
            {
                continue;
            }

            acceptedMemories.Add(memory);
        }

        Memories = acceptedMemories;

        Cooldowns ??= new List<ConversationCooldown>();
        var acceptedCooldowns = new List<ConversationCooldown>(Cooldowns.Count);
        var seenNpcs = new HashSet<ulong>();
        for (int i = 0; i < Cooldowns.Count && acceptedCooldowns.Count < MaxCooldowns; i++)
        {
            ConversationCooldown? cooldown = Cooldowns[i];
            if (cooldown is null || !seenNpcs.Add(cooldown.NpcId))
            {
                continue;
            }

            cooldown.Normalize();
            if (cooldown.LastTalkSecond > CurrentSecond && CurrentSecond > 0L)
            {
                cooldown.LastTalkSecond = CurrentSecond;
            }

            acceptedCooldowns.Add(cooldown);
        }

        Cooldowns = acceptedCooldowns;
    }

    /// <summary>Возвращает память говорящего, создавая её при отсутствии.</summary>
    /// <param name="ownerId">Идентификатор говорящего.</param>
    /// <param name="capacity">Ёмкость памяти.</param>
    public ThoughtMemory GetOrCreateMemory(ulong ownerId, int capacity = ThoughtMemory.DefaultCapacity)
    {
        for (int i = 0; i < Memories.Count; i++)
        {
            if (Memories[i].OwnerId == ownerId)
            {
                return Memories[i];
            }
        }

        var memory = new ThoughtMemory
        {
            OwnerId = ownerId,
            Capacity = Math.Clamp(capacity, 1, MaxMemoryEntries),
        };
        Memories.Add(memory);
        return memory;
    }

    /// <summary>Переносит кулдауны в состояние планировщика разговоров.</summary>
    public ConversationSchedulerState ToSchedulerState()
    {
        var state = new ConversationSchedulerState
        {
            LastPlanSecond = CurrentSecond,
            TotalScheduled = TotalConversations,
        };
        for (int i = 0; i < Cooldowns.Count; i++)
        {
            state.Cooldowns.Add(new ConversationCooldown
            {
                NpcId = Cooldowns[i].NpcId,
                LastTalkSecond = Cooldowns[i].LastTalkSecond,
            });
        }

        return state;
    }

    /// <summary>Применяет кулдауны планировщика к состоянию.</summary>
    /// <param name="schedulerState">Состояние планировщика.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="schedulerState"/> равен <see langword="null"/>.</exception>
    public void ApplySchedulerState(ConversationSchedulerState schedulerState)
    {
        ArgumentNullException.ThrowIfNull(schedulerState);
        schedulerState.Normalize();
        Cooldowns = new List<ConversationCooldown>(schedulerState.Cooldowns.Count);
        for (int i = 0; i < schedulerState.Cooldowns.Count; i++)
        {
            Cooldowns.Add(new ConversationCooldown
            {
                NpcId = schedulerState.Cooldowns[i].NpcId,
                LastTalkSecond = schedulerState.Cooldowns[i].LastTalkSecond,
            });
        }

        TotalConversations = Math.Max(TotalConversations, schedulerState.TotalScheduled);
    }
}