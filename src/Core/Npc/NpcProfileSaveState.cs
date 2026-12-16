using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Npc;

/// <summary>
/// Сохраняемый набор профилей NPC Phase 0 (DTO для будущего сейва/сети).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой; перечисления — строками.
/// При загрузке <see cref="Normalize"/> чинит null-коллекции, нормализует каждый профиль,
/// отбрасывает дубликаты <see cref="NpcProfile.NpcId"/> и ограничивает размер набора.
/// </remarks>
public sealed class NpcProfileSaveState
{
    /// <summary>Текущая версия схемы сохранения профилей NPC.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число профилей в одном сохранении.</summary>
    public const int MaxProfiles = 512;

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

    /// <summary>Профили NPC.</summary>
    public List<NpcProfile> Profiles { get; set; } = new();

    /// <summary>Сериализует набор профилей в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние набора NPC.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(NpcProfileSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON набора профилей.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static NpcProfileSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение профилей NPC.");
        }

        try
        {
            NpcProfileSaveState? state = JsonSerializer.Deserialize<NpcProfileSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение профилей NPC не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы профилей NPC: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение профилей NPC повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение профилей NPC имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать и нормализовать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и версия схемы совместима.</returns>
    public static bool TryFromJson(string? json, out NpcProfileSaveState? state)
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

    /// <summary>Создаёт глубокую нормализованную копию набора.</summary>
    public NpcProfileSaveState Clone()
    {
        var copy = new NpcProfileSaveState { SchemaVersion = CurrentSchemaVersion };
        if (Profiles is not null)
        {
            for (int i = 0; i < Profiles.Count; i++)
            {
                NpcProfile? profile = Profiles[i];
                if (profile is not null)
                {
                    copy.Profiles.Add(profile.Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует набор: профили, уникальность идентификаторов, лимит размера.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Profiles ??= new List<NpcProfile>();
        var seen = new HashSet<ulong>();
        var accepted = new List<NpcProfile>(Profiles.Count);
        for (int i = 0; i < Profiles.Count; i++)
        {
            NpcProfile? profile = Profiles[i];
            if (profile is null)
            {
                continue;
            }

            profile.Normalize();
            if (seen.Add(profile.NpcId) && accepted.Count < MaxProfiles)
            {
                accepted.Add(profile);
            }
        }

        Profiles = accepted;
    }
}

/// <summary>JSON round-trip одного профиля NPC (версия та же, что у <see cref="NpcProfileSaveState"/>).</summary>
public static class NpcProfileCodec
{
    /// <summary>Сериализует один профиль в JSON.</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static string ToJson(NpcProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var state = new NpcProfileSaveState();
        state.Profiles.Add(profile.Clone());
        return NpcProfileSaveState.ToJson(state);
    }

    /// <summary>Разбирает JSON одного профиля.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён, пуст или не содержит ровно одного профиля.</exception>
    public static NpcProfile FromJson(string json)
    {
        NpcProfileSaveState state = NpcProfileSaveState.FromJson(json);
        if (state.Profiles.Count != 1)
        {
            throw new InvalidDataException("Ожидался ровно один профиль NPC.");
        }

        return state.Profiles[0];
    }

    /// <summary>Пытается разобрать JSON одного профиля без исключения.</summary>
    /// <param name="json">JSON профиля.</param>
    /// <param name="profile">Профиль или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out NpcProfile? profile)
    {
        profile = null;
        if (!NpcProfileSaveState.TryFromJson(json, out NpcProfileSaveState? state) || state is null || state.Profiles.Count != 1)
        {
            return false;
        }

        profile = state.Profiles[0];
        return true;
    }
}
