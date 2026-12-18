using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>Сохраняемая запись об одном микро-взаимодействии.</summary>
public sealed class MicroInteractionEntryData
{
    /// <summary>Стабильный id взаимодействия.</summary>
    public string InteractionId { get; set; } = string.Empty;

    /// <summary>Сколько раз действие выполнялось.</summary>
    public int Uses { get; set; }

    /// <summary>Игровая секунда первого выполнения или −1.</summary>
    public long FirstUsedSecond { get; set; } = -1L;

    /// <summary>Игровая секунда последнего выполнения или −1.</summary>
    public long LastUsedSecond { get; set; } = -1L;

    /// <summary>Израсходовано ли одноразовое действие.</summary>
    public bool OneShotUsed { get; set; }

    /// <summary>Индекс визита, в котором действие выполнялось, или −1.</summary>
    public int UsedVisitIndex { get; set; } = -1;
}

/// <summary>
/// JSON-состояние микро-взаимодействий: версии, мировой сид, игровые часы, номер визита,
/// счётчики использования, косметика, социальные флаги и очки настроения.
/// </summary>
/// <remarks>
/// <para>
/// Состояние не входит в снимок симуляции и не меняет digest/golden: это отдельный
/// аддитивный слой локальной сессии/сейва. Каталог в сейв не пишется — он правило мира.
/// </para>
/// <para>
/// Повреждённые записи отбрасываются, числа клампятся, дубликаты схлопываются. Поэтому битый
/// сейв не роняет загрузку, а даёт <see cref="MicroInteractionStateLoadStatus.Repaired"/>.
/// Сериализация культуронезависима и детерминирована: одинаковое состояние даёт одинаковый JSON.
/// </para>
/// </remarks>
public sealed class MicroInteractionState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога на момент сохранения.</summary>
    public int ContentVersion { get; set; } = MicroInteractionSeeds.ContentVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Игровые часы состояния, секунды.</summary>
    public long ClockSecond { get; set; }

    /// <summary>Номер текущего визита (станция/планета), с нуля.</summary>
    public int VisitIndex { get; set; }

    /// <summary>Накопленные очки настроения/уюта.</summary>
    public int MoodPoints { get; set; }

    /// <summary>Записи об использовании взаимодействий.</summary>
    public List<MicroInteractionEntryData> Entries { get; set; } = new();

    /// <summary>Собранная косметика (стабильные id).</summary>
    public List<string> Collectibles { get; set; } = new();

    /// <summary>Социальные флаги (стабильные id).</summary>
    public List<string> SocialFlags { get; set; } = new();

    /// <summary>Находит запись по id взаимодействия или <see langword="null"/>.</summary>
    /// <param name="interactionId">Идентификатор.</param>
    public MicroInteractionEntryData? FindEntry(string? interactionId)
    {
        if (string.IsNullOrEmpty(interactionId) || Entries is null)
        {
            return null;
        }

        for (int i = 0; i < Entries.Count; i++)
        {
            MicroInteractionEntryData? entry = Entries[i];
            if (entry is not null && string.Equals(entry.InteractionId, interactionId, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Возвращает запись по id, создавая новую при отсутствии.</summary>
    /// <param name="interactionId">Идентификатор взаимодействия.</param>
    /// <exception cref="ArgumentException">Если id пуст или слишком длинный.</exception>
    /// <exception cref="InvalidOperationException">Если журнал заполнен, а записи нет.</exception>
    public MicroInteractionEntryData GetOrCreateEntry(string interactionId)
    {
        if (string.IsNullOrWhiteSpace(interactionId) || interactionId.Length > MicroInteractionLimits.MaxIdLength)
        {
            throw new ArgumentException("Некорректный id взаимодействия.", nameof(interactionId));
        }

        MicroInteractionEntryData? existing = FindEntry(interactionId);
        if (existing is not null)
        {
            return existing;
        }

        Entries ??= new List<MicroInteractionEntryData>();
        if (Entries.Count >= MicroInteractionLimits.MaxEntries)
        {
            throw new InvalidOperationException(
                "Журнал микро-взаимодействий заполнен: " + MicroInteractionLimits.MaxEntries.ToString(CultureInfo.InvariantCulture) + " записей.");
        }

        var created = new MicroInteractionEntryData { InteractionId = interactionId };
        Entries.Add(created);
        return created;
    }

    /// <summary>Добавляет косметику, если её ещё нет.</summary>
    /// <param name="collectibleId">Стабильный id косметики.</param>
    /// <returns><see langword="true"/>, если элемент добавлен.</returns>
    /// <exception cref="ArgumentException">Если id пуст.</exception>
    public bool AddCollectible(string collectibleId)
    {
        string id = NormalizeId(collectibleId, nameof(collectibleId));
        Collectibles ??= new List<string>();
        if (Collectibles.Count >= MicroInteractionLimits.MaxCollectibles || Collectibles.Contains(id, StringComparer.Ordinal))
        {
            return false;
        }

        Collectibles.Add(id);
        return true;
    }

    /// <summary>Добавляет социальный флаг, если его ещё нет.</summary>
    /// <param name="flagId">Стабильный id флага.</param>
    /// <returns><see langword="true"/>, если флаг добавлен.</returns>
    /// <exception cref="ArgumentException">Если id пуст.</exception>
    public bool AddSocialFlag(string flagId)
    {
        string id = NormalizeId(flagId, nameof(flagId));
        SocialFlags ??= new List<string>();
        if (SocialFlags.Count >= MicroInteractionLimits.MaxSocialFlags || SocialFlags.Contains(id, StringComparer.Ordinal))
        {
            return false;
        }

        SocialFlags.Add(id);
        return true;
    }

    /// <summary>Добавляет очки настроения с клампом в [0; <see cref="MicroInteractionLimits.MaxMoodPoints"/>].</summary>
    /// <param name="amount">Сколько добавить (может быть отрицательным).</param>
    public void AddMood(int amount)
    {
        long next = (long)MoodPoints + amount;
        if (next < 0L)
        {
            next = 0L;
        }
        else if (next > MicroInteractionLimits.MaxMoodPoints)
        {
            next = MicroInteractionLimits.MaxMoodPoints;
        }

        MoodPoints = (int)next;
    }

    /// <summary>Возвращает исправленную копию состояния (клампы, отброшенные записи, дедупликация).</summary>
    public MicroInteractionState Clamped()
    {
        var result = new MicroInteractionState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            ContentVersion = Math.Max(0, ContentVersion),
            WorldSeed = WorldSeed,
            ClockSecond = Math.Max(0L, ClockSecond),
            VisitIndex = Math.Max(0, VisitIndex),
            MoodPoints = Math.Clamp(MoodPoints, 0, MicroInteractionLimits.MaxMoodPoints),
        };

        var seenEntries = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<MicroInteractionEntryData> entries = Entries is null
            ? (IReadOnlyList<MicroInteractionEntryData>)Array.Empty<MicroInteractionEntryData>()
            : Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            MicroInteractionEntryData? data = entries[i];
            if (data is null)
            {
                continue;
            }

            string id = TrimId(data.InteractionId);
            if (id.Length == 0 || !seenEntries.Add(id))
            {
                continue;
            }

            int uses = Math.Max(0, data.Uses);
            long first = data.FirstUsedSecond < -1L ? -1L : data.FirstUsedSecond;
            long last = data.LastUsedSecond < -1L ? -1L : data.LastUsedSecond;
            if (data.OneShotUsed && uses == 0)
            {
                uses = 1;
            }

            if (uses == 0)
            {
                first = -1L;
                last = -1L;
            }
            else
            {
                if (first < 0L)
                {
                    first = 0L;
                }

                if (last < first)
                {
                    last = first;
                }
            }

            int usedVisit = data.UsedVisitIndex;
            if (usedVisit < -1)
            {
                usedVisit = -1;
            }
            else if (usedVisit > result.VisitIndex)
            {
                // Запись «из будущего» трактуется как использованная в текущем визите:
                // так повреждённый сейв не выдаёт лишнюю халяву.
                usedVisit = result.VisitIndex;
            }

            result.Entries.Add(new MicroInteractionEntryData
            {
                InteractionId = id,
                Uses = uses,
                FirstUsedSecond = first,
                LastUsedSecond = last,
                OneShotUsed = data.OneShotUsed,
                UsedVisitIndex = usedVisit,
            });

            if (result.Entries.Count >= MicroInteractionLimits.MaxEntries)
            {
                break;
            }
        }

        AddUnique(result.Collectibles, Collectibles, MicroInteractionLimits.MaxCollectibles);
        AddUnique(result.SocialFlags, SocialFlags, MicroInteractionLimits.MaxSocialFlags);
        return result;
    }

    /// <summary>Сериализует состояние в детерминированную компактную JSON-строку.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(MicroInteractionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return SerializeRaw(state.Clamped());
    }

    private static string SerializeRaw(MicroInteractionState state)
        => JsonSerializer.Serialize(state, JsonOptions);

    /// <summary>Десериализует состояние из JSON-строки без исправлений.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static MicroInteractionState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние микро-взаимодействий.");
        }

        try
        {
            MicroInteractionState? state = JsonSerializer.Deserialize<MicroInteractionState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Состояние микро-взаимодействий не содержит данных.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние микро-взаимодействий повреждено.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и типизированный
    /// статус, частично испорченные поля — <see cref="MicroInteractionStateLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Загруженное (возможно, исправленное) состояние; никогда не <see langword="null"/>.</param>
    public static MicroInteractionStateLoadStatus TryLoad(string? json, out MicroInteractionState state)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            state = new MicroInteractionState();
            return MicroInteractionStateLoadStatus.Empty;
        }

        MicroInteractionState loaded;
        try
        {
            loaded = FromJson(json);
        }
        catch (InvalidDataException)
        {
            state = new MicroInteractionState();
            return MicroInteractionStateLoadStatus.Corrupt;
        }
        catch (NotSupportedException)
        {
            state = new MicroInteractionState();
            return MicroInteractionStateLoadStatus.Corrupt;
        }

        MicroInteractionState clamped = loaded.Clamped();
        state = clamped;
        return string.Equals(SerializeRaw(loaded), ToJson(clamped), StringComparison.Ordinal)
            ? MicroInteractionStateLoadStatus.Ok
            : MicroInteractionStateLoadStatus.Repaired;
    }

    private static void AddUnique(List<string> target, List<string>? source, int limit)
    {
        if (source is null)
        {
            return;
        }

        for (int i = 0; i < source.Count && target.Count < limit; i++)
        {
            string id = TrimId(source[i]);
            if (id.Length > 0 && !target.Contains(id, StringComparer.Ordinal))
            {
                target.Add(id);
            }
        }
    }

    private static string TrimId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= MicroInteractionLimits.MaxIdLength ? trimmed : string.Empty;
    }

    private static string NormalizeId(string? value, string parameterName)
    {
        string id = TrimId(value);
        if (id.Length == 0)
        {
            throw new ArgumentException(
                "Идентификатор не должен быть пустым или длиннее " + MicroInteractionLimits.MaxIdLength.ToString(CultureInfo.InvariantCulture) + " символов.",
                parameterName);
        }

        return id;
    }
}