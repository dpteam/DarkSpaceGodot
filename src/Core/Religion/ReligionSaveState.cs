using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Religion;

/// <summary>
/// Сохраняемое состояние религий мира Phase 0 (DTO для будущего сейва и сети).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой; перечисления — строками.
/// При загрузке проверяются версия схемы (1) и версия контента каталога, затем
/// <see cref="Normalize"/> чинит null-коллекции, нормализует элементы, отбрасывает дубликаты
/// идентификаторов и ограничивает размеры коллекций.
/// </remarks>
public sealed class ReligionSaveState
{
    /// <summary>Текущая версия схемы сохранения религий.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число религий в одном сохранении.</summary>
    public const int MaxReligions = 64;

    /// <summary>Максимальное число организаций в одном сохранении.</summary>
    public const int MaxOrganizations = 512;

    /// <summary>Максимальное число профилей веры в одном сохранении.</summary>
    public const int MaxFaithProfiles = 2048;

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

    /// <summary>Версия контента каталога религий.</summary>
    public int ContentVersion { get; set; } = ReligionSeeds.ContentVersion;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Абсолютный день мира.</summary>
    public long EpochDay { get; set; }

    /// <summary>Религии мира.</summary>
    public List<ReligionDef> Religions { get; set; } = new();

    /// <summary>Религиозные организации.</summary>
    public List<ReligionOrg> Organizations { get; set; } = new();

    /// <summary>Записи матрицы отношений между религиями.</summary>
    public List<ReligionRelationEntry> Relations { get; set; } = new();

    /// <summary>Профили веры.</summary>
    public List<FaithProfile> FaithProfiles { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние религий.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ReligionSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON состояния религий.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, версия схемы или контента несовместима.</exception>
    public static ReligionSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение религий.");
        }

        try
        {
            ReligionSaveState? state = JsonSerializer.Deserialize<ReligionSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение религий не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы религий: {state.SchemaVersion}."));
            }

            if (state.ContentVersion != ReligionSeeds.ContentVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия контента религий: {state.ContentVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение религий повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение религий имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать и нормализовать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON разобран и версии совместимы.</returns>
    public static bool TryFromJson(string? json, out ReligionSaveState? state)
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

    /// <summary>Создаёт сохраняемое состояние из состояния мира (глубокая копия).</summary>
    /// <param name="state">Состояние религий.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static ReligionSaveState FromState(ReligionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var save = new ReligionSaveState
        {
            WorldSeed = state.WorldSeed,
            EpochDay = state.EpochDay,
        };
        if (state.Religions is not null)
        {
            for (int i = 0; i < state.Religions.Count; i++)
            {
                if (state.Religions[i] is not null)
                {
                    save.Religions.Add(state.Religions[i].Clone());
                }
            }
        }

        if (state.Organizations is not null)
        {
            for (int i = 0; i < state.Organizations.Count; i++)
            {
                if (state.Organizations[i] is not null)
                {
                    save.Organizations.Add(state.Organizations[i].Clone());
                }
            }
        }

        if (state.Relations?.Entries is not null)
        {
            for (int i = 0; i < state.Relations.Entries.Count; i++)
            {
                ReligionRelationEntry? entry = state.Relations.Entries[i];
                if (entry is not null)
                {
                    save.Relations.Add(entry.Clone());
                }
            }
        }

        if (state.FaithProfiles is not null)
        {
            for (int i = 0; i < state.FaithProfiles.Count; i++)
            {
                if (state.FaithProfiles[i] is not null)
                {
                    save.FaithProfiles.Add(state.FaithProfiles[i].Clone());
                }
            }
        }

        save.Normalize();
        return save;
    }

    /// <summary>Восстанавливает состояние мира из сохраняемого представления.</summary>
    /// <returns>Новое нормализованное состояние религий.</returns>
    public ReligionState ToState()
    {
        Normalize();
        var state = new ReligionState
        {
            WorldSeed = WorldSeed,
            ContentVersion = ReligionSeeds.ContentVersion,
            EpochDay = EpochDay,
        };
        for (int i = 0; i < Religions.Count; i++)
        {
            state.Religions.Add(Religions[i].Clone());
        }

        for (int i = 0; i < Organizations.Count; i++)
        {
            state.Organizations.Add(Organizations[i].Clone());
        }

        for (int i = 0; i < FaithProfiles.Count; i++)
        {
            state.FaithProfiles.Add(FaithProfiles[i].Clone());
        }

        var matrix = new ReligionRelations();
        for (int i = 0; i < Relations.Count; i++)
        {
            matrix.Set(Relations[i].FirstId, Relations[i].SecondId, Relations[i].Score, Relations[i].Reason, Relations[i].SinceDay);
            ReligionRelationEntry? restored = matrix.Get(Relations[i].FirstId, Relations[i].SecondId);
            if (restored is not null)
            {
                restored.IsSchism = Relations[i].IsSchism;
            }
        }

        state.Relations = matrix;
        state.Normalize();
        return state;
    }

    /// <summary>Создаёт глубокую нормализованную копию сохраняемого состояния.</summary>
    public ReligionSaveState Clone()
    {
        var copy = new ReligionSaveState { WorldSeed = WorldSeed, EpochDay = EpochDay };
        if (Religions is not null)
        {
            for (int i = 0; i < Religions.Count; i++)
            {
                if (Religions[i] is not null)
                {
                    copy.Religions.Add(Religions[i].Clone());
                }
            }
        }

        if (Organizations is not null)
        {
            for (int i = 0; i < Organizations.Count; i++)
            {
                if (Organizations[i] is not null)
                {
                    copy.Organizations.Add(Organizations[i].Clone());
                }
            }
        }

        if (Relations is not null)
        {
            for (int i = 0; i < Relations.Count; i++)
            {
                if (Relations[i] is not null)
                {
                    copy.Relations.Add(Relations[i].Clone());
                }
            }
        }

        if (FaithProfiles is not null)
        {
            for (int i = 0; i < FaithProfiles.Count; i++)
            {
                if (FaithProfiles[i] is not null)
                {
                    copy.FaithProfiles.Add(FaithProfiles[i].Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует сохраняемое состояние: версии, коллекции, дубликаты и лимиты.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        ContentVersion = ReligionSeeds.ContentVersion;
        EpochDay = Math.Max(0L, EpochDay);

        var religions = new List<ReligionDef>();
        var seenReligions = new HashSet<ulong>();
        if (Religions is not null)
        {
            for (int i = 0; i < Religions.Count; i++)
            {
                ReligionDef? religion = Religions[i];
                if (religion is null)
                {
                    continue;
                }

                religion.Normalize();
                if (seenReligions.Add(religion.Id) && religions.Count < MaxReligions)
                {
                    religions.Add(religion);
                }
            }
        }

        Religions = religions;

        var organizations = new List<ReligionOrg>();
        var seenOrgs = new HashSet<ulong>();
        if (Organizations is not null)
        {
            for (int i = 0; i < Organizations.Count; i++)
            {
                ReligionOrg? organization = Organizations[i];
                if (organization is null)
                {
                    continue;
                }

                organization.Normalize();
                if (seenOrgs.Add(organization.OrgId) && organizations.Count < MaxOrganizations)
                {
                    organizations.Add(organization);
                }
            }
        }

        Organizations = organizations;

        var relations = new List<ReligionRelationEntry>();
        var seenPairs = new HashSet<(ulong, ulong)>();
        if (Relations is not null)
        {
            for (int i = 0; i < Relations.Count; i++)
            {
                ReligionRelationEntry? entry = Relations[i];
                if (entry is null)
                {
                    continue;
                }

                entry.Normalize();
                if (entry.FirstId == 0UL || entry.SecondId == 0UL || entry.FirstId == entry.SecondId)
                {
                    continue;
                }

                if (seenPairs.Add((entry.FirstId, entry.SecondId)) && relations.Count < ReligionRelations.MaxEntries)
                {
                    relations.Add(entry);
                }
            }
        }

        relations.Sort(static (left, right) => left.FirstId != right.FirstId
            ? left.FirstId.CompareTo(right.FirstId)
            : left.SecondId.CompareTo(right.SecondId));
        Relations = relations;

        var profiles = new List<FaithProfile>();
        var seenProfiles = new HashSet<ulong>();
        if (FaithProfiles is not null)
        {
            for (int i = 0; i < FaithProfiles.Count; i++)
            {
                FaithProfile? profile = FaithProfiles[i];
                if (profile is null)
                {
                    continue;
                }

                profile.Normalize();
                if (seenProfiles.Add(profile.ProfileId) && profiles.Count < MaxFaithProfiles)
                {
                    profiles.Add(profile);
                }
            }
        }

        FaithProfiles = profiles;
    }
}

/// <summary>JSON round-trip одной религии (та же схема, что у <see cref="ReligionSaveState"/>).</summary>
public static class ReligionCodec
{
    /// <summary>Сериализует одну религию в JSON.</summary>
    /// <param name="religion">Религия.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ReligionDef religion)
    {
        ArgumentNullException.ThrowIfNull(religion);
        var state = new ReligionSaveState();
        state.Religions.Add(religion.Clone());
        return ReligionSaveState.ToJson(state);
    }

    /// <summary>Разбирает JSON одной религии.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён, пуст или не содержит ровно одной религии.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    public static ReligionDef FromJson(string json)
    {
        ReligionSaveState state = ReligionSaveState.FromJson(json);
        if (state.Religions.Count != 1)
        {
            throw new InvalidDataException("Ожидалась ровно одна религия.");
        }

        return state.Religions[0];
    }

    /// <summary>Пытается разобрать JSON одной религии без исключения.</summary>
    /// <param name="json">JSON религии.</param>
    /// <param name="religion">Религия или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out ReligionDef? religion)
    {
        religion = null;
        if (!ReligionSaveState.TryFromJson(json, out ReligionSaveState? state) || state is null || state.Religions.Count != 1)
        {
            return false;
        }

        religion = state.Religions[0];
        return true;
    }
}

/// <summary>JSON round-trip одной религиозной организации (та же схема, что у <see cref="ReligionSaveState"/>).</summary>
public static class ReligionOrgCodec
{
    /// <summary>Сериализует одну организацию в JSON.</summary>
    /// <param name="organization">Организация.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="organization"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ReligionOrg organization)
    {
        ArgumentNullException.ThrowIfNull(organization);
        var state = new ReligionSaveState();
        state.Organizations.Add(organization.Clone());
        return ReligionSaveState.ToJson(state);
    }

    /// <summary>Разбирает JSON одной организации.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён, пуст или не содержит ровно одной организации.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    public static ReligionOrg FromJson(string json)
    {
        ReligionSaveState state = ReligionSaveState.FromJson(json);
        if (state.Organizations.Count != 1)
        {
            throw new InvalidDataException("Ожидалась ровно одна религиозная организация.");
        }

        return state.Organizations[0];
    }
}
