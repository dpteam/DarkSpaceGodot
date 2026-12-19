using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Population;

/// <summary>Сохранённая запись о посещённом населённом месте (JSON schema 1).</summary>
public sealed class PopulationVisitedSiteEntry
{
    /// <summary>Стабильный ключ места.</summary>
    public string SiteKey { get; set; } = string.Empty;

    /// <summary>Сид места.</summary>
    public ulong SiteSeed { get; set; }

    /// <summary>Тип места.</summary>
    public PopulationSiteKind SiteKind { get; set; }

    /// <summary>Число визитов.</summary>
    public int Visits { get; set; }

    /// <summary>Игровая секунда первого визита.</summary>
    public long FirstVisitSecond { get; set; }

    /// <summary>Игровая секунда последнего визита.</summary>
    public long LastVisitSecond { get; set; }

    /// <summary>Посещённые кварталы (id).</summary>
    public List<int> VisitedDistrictIds { get; set; } = new();

    /// <summary>Число жителей места на момент посещения (плотность).</summary>
    public int ResidentCount { get; set; }

    /// <summary>Посещённые этажи/палубы.</summary>
    public List<int> VisitedFloors { get; set; } = new();

    /// <summary>Открытые ключи анклавов.</summary>
    public List<string> KnownEnclaveKeys { get; set; } = new();
}

/// <summary>Память об участнике населения (встречи, разговоры, отношение).</summary>
public sealed class PopulationMemberMemoryEntry
{
    /// <summary>Ключ места.</summary>
    public string SiteKey { get; set; } = string.Empty;

    /// <summary>Номер слота.</summary>
    public int Slot { get; set; }

    /// <summary>Стабильный id участника.</summary>
    public ulong MemberId { get; set; }

    /// <summary>Раса участника.</summary>
    public RaceArchetype Race { get; set; }

    /// <summary>Имя участника на момент встречи.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Состоялась ли встреча.</summary>
    public bool Met { get; set; }

    /// <summary>Число разговоров.</summary>
    public int Talks { get; set; }

    /// <summary>Личное отношение к игроку −1000…+1000.</summary>
    public int Standing { get; set; }

    /// <summary>Игровая секунда последнего разговора.</summary>
    public long LastTalkSecond { get; set; }
}

/// <summary>Запись об открытом анклаве (диаспора/посольство/храм/рынок/торговая контора).</summary>
public sealed class PopulationEnclaveDiscoveryEntry
{
    /// <summary>Ключ места.</summary>
    public string SiteKey { get; set; } = string.Empty;

    /// <summary>Ключ анклава.</summary>
    public string EnclaveKey { get; set; } = string.Empty;

    /// <summary>Тип анклава.</summary>
    public PopulationEnclaveKind Kind { get; set; }

    /// <summary>Раса/община анклава.</summary>
    public RaceArchetype Race { get; set; }

    /// <summary>Название общины.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Идентификатор квартала.</summary>
    public int DistrictId { get; set; }

    /// <summary>Игровая секунда открытия.</summary>
    public long DiscoveredSecond { get; set; }
}

/// <summary>Запись о редкой встрече (уникальный NPC/визитёр).</summary>
public sealed class PopulationRareEncounterEntry
{
    /// <summary>Ключ места.</summary>
    public string SiteKey { get; set; } = string.Empty;

    /// <summary>Номер слота.</summary>
    public int Slot { get; set; }

    /// <summary>Стабильный id участника.</summary>
    public ulong MemberId { get; set; }

    /// <summary>Особая роль.</summary>
    public PopulationNotableKind NotableKind { get; set; }

    /// <summary>Раса участника.</summary>
    public RaceArchetype Race { get; set; }

    /// <summary>Имя участника.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Игровая секунда встречи.</summary>
    public long EncounterSecond { get; set; }

    /// <summary>Отмечена ли встреча как обнаруженная.</summary>
    public bool Discovered { get; set; }
}

/// <summary>Отношение места/фракции к игроку.</summary>
public sealed class PopulationSiteStandingEntry
{
    /// <summary>Ключ места.</summary>
    public string SiteKey { get; set; } = string.Empty;

    /// <summary>Фракция/сила места.</summary>
    public FactionId Faction { get; set; }

    /// <summary>Отношение −1000…+1000.</summary>
    public int Standing { get; set; }

    /// <summary>Игровая секунда последнего изменения.</summary>
    public long LastUpdatedSecond { get; set; }
}

/// <summary>
/// Сохраняемое состояние населения (JSON schema 1): посещённые места/кварталы/этажи,
/// встреченные NPC и их отношение, открытые анклавы, редкие встречи и отношения мест.
/// </summary>
/// <remarks>
/// <para>
/// Состояние не входит в <c>WorldSimulation</c>/<c>SimulationSnapshot</c>/golden и не меняет
/// детерминированную генерацию: оно лишь запоминает открытое игроком. JSON — camelCase,
/// перечисления строками, инвариантная культура. <see cref="Normalize"/> чинит null-коллекции,
/// клампит диапазоны и отрицательные времена, отбрасывает дубликаты и соблюдает лимиты.
/// </para>
/// <para>
/// <see cref="Clamped"/> становится <see langword="true"/>, если <see cref="Normalize"/> изменил
/// хотя бы одно значение (битые/выходящие за лимиты данные).
/// </para>
/// <para>
/// Плотность населения не входит в состояние: хранится только то, что игрок видел
/// (<see cref="PopulationVisitedSiteEntry.ResidentCount"/> — снимок числа жителей места).
/// Номер слота адресуется до <see cref="PopulationSlotLimits.MaxSlot"/>; <see cref="MaxMembers"/>
/// ограничивает память о встреченных NPC, а не население.
/// </para>
/// </remarks>
public sealed class PopulationState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимум посещённых мест.</summary>
    public const int MaxSites = 64;

    /// <summary>Максимум записей о NPC.</summary>
    public const int MaxMembers = 256;

    /// <summary>Максимум открытых анклавов.</summary>
    public const int MaxEnclaves = 128;

    /// <summary>Максимум редких встреч.</summary>
    public const int MaxRareEncounters = 64;

    /// <summary>Максимум записей отношений мест.</summary>
    public const int MaxRelations = 128;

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

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Посещённые места.</summary>
    public List<PopulationVisitedSiteEntry> Sites { get; set; } = new();

    /// <summary>Встреченные NPC и их отношение.</summary>
    public List<PopulationMemberMemoryEntry> Members { get; set; } = new();

    /// <summary>Открытые анклавы.</summary>
    public List<PopulationEnclaveDiscoveryEntry> Enclaves { get; set; } = new();

    /// <summary>Редкие встречи.</summary>
    public List<PopulationRareEncounterEntry> RareEncounters { get; set; } = new();

    /// <summary>Отношения мест/фракций к игроку.</summary>
    public List<PopulationSiteStandingEntry> Relations { get; set; } = new();

    /// <summary>Были ли данные изменены при последней нормализации.</summary>
    [JsonIgnore]
    public bool Clamped { get; private set; }

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние населения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(PopulationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в JSON.</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает и нормализует JSON состояния.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static PopulationState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение состояния населения.");
        }

        try
        {
            PopulationState? state = JsonSerializer.Deserialize<PopulationState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение состояния населения не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы состояния населения: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение состояния населения повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение состояния населения имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать и нормализовать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out PopulationState? state)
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

    /// <summary>Отмечает визит в населённое место.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="gameSecond">Игровая секунда (клампится в ≥ 0).</param>
    public void VisitSite(PopulationPlan plan, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(plan);
        long second = Math.Max(0L, gameSecond);
        PopulationVisitedSiteEntry? entry = FindSite(plan.SiteKey);
        if (entry is null)
        {
            if (Sites.Count >= MaxSites)
            {
                Clamped = true;
                return;
            }

            entry = new PopulationVisitedSiteEntry
            {
                SiteKey = plan.SiteKey,
                SiteSeed = plan.Seed,
                SiteKind = plan.SiteKind,
                Visits = 0,
                FirstVisitSecond = second,
                LastVisitSecond = second,
            };
            Sites.Add(entry);
        }

        entry.Visits = Math.Min(1_000_000, entry.Visits + 1);
        entry.LastVisitSecond = Math.Max(entry.LastVisitSecond, second);
        entry.FirstVisitSecond = entry.FirstVisitSecond <= 0L ? second : Math.Min(entry.FirstVisitSecond, second);
        entry.SiteSeed = plan.Seed;
        entry.SiteKind = plan.SiteKind;
        entry.ResidentCount = Math.Max(0, plan.ResidentCount);
    }

    /// <summary>Отмечает посещение квартала/этажа.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="districtId">Идентификатор квартала.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public void VisitDistrict(PopulationPlan plan, int districtId, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(plan);
        VisitSite(plan, gameSecond);
        PopulationVisitedSiteEntry? site = FindSite(plan.SiteKey);
        PopulationDistrict? district = plan.FindDistrict(districtId);
        if (site is null || district is null)
        {
            return;
        }

        if (!site.VisitedDistrictIds.Contains(district.Id))
        {
            site.VisitedDistrictIds.Add(district.Id);
            site.VisitedDistrictIds.Sort();
        }

        if (!site.VisitedFloors.Contains(district.Floor))
        {
            site.VisitedFloors.Add(district.Floor);
            site.VisitedFloors.Sort();
        }
    }

    /// <summary>Открывает анклав (диаспору/посольство/храм/рынок/торговую контору).</summary>
    /// <param name="plan">План места.</param>
    /// <param name="enclave">Анклав.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public void DiscoverEnclave(PopulationPlan plan, PopulationEnclave enclave, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(enclave);
        long second = Math.Max(0L, gameSecond);
        VisitSite(plan, second);
        PopulationVisitedSiteEntry? site = FindSite(plan.SiteKey);
        if (site is not null && !site.KnownEnclaveKeys.Contains(enclave.Key))
        {
            if (site.KnownEnclaveKeys.Count < MaxEnclaves)
            {
                site.KnownEnclaveKeys.Add(enclave.Key);
                site.KnownEnclaveKeys.Sort(StringComparer.Ordinal);
            }
        }

        bool exists = false;
        for (int i = 0; i < Enclaves.Count; i++)
        {
            if (string.Equals(Enclaves[i].SiteKey, plan.SiteKey, StringComparison.Ordinal)
                && string.Equals(Enclaves[i].EnclaveKey, enclave.Key, StringComparison.Ordinal))
            {
                exists = true;
                Enclaves[i].DiscoveredSecond = Math.Min(Enclaves[i].DiscoveredSecond, second);
                break;
            }
        }

        if (!exists && Enclaves.Count < MaxEnclaves)
        {
            Enclaves.Add(new PopulationEnclaveDiscoveryEntry
            {
                SiteKey = plan.SiteKey,
                EnclaveKey = enclave.Key,
                Kind = enclave.Kind,
                Race = enclave.Race,
                RaceName = enclave.RaceName,
                DistrictId = enclave.DistrictId,
                DiscoveredSecond = second,
            });
        }
    }

    /// <summary>Отмечает встречу/разговор с NPC и корректирует личное отношение.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="standingDelta">Изменение отношения −1000…+1000 (клампится итог).</param>
    public void MeetMember(PopulationPlan plan, NpcPopulationMember member, long gameSecond, int standingDelta = 0)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        long second = Math.Max(0L, gameSecond);
        VisitSite(plan, second);
        PopulationMemberMemoryEntry? entry = FindMember(plan.SiteKey, member.Slot);
        if (entry is null)
        {
            if (Members.Count >= MaxMembers)
            {
                Clamped = true;
                return;
            }

            entry = new PopulationMemberMemoryEntry
            {
                SiteKey = plan.SiteKey,
                Slot = member.Slot,
                MemberId = member.MemberId,
                Race = member.RaceArchetype,
                Name = member.Name,
                Met = false,
                Talks = 0,
                Standing = member.PlayerStanding,
                LastTalkSecond = 0,
            };
            Members.Add(entry);
        }

        entry.Met = true;
        entry.Talks = Math.Min(1_000_000, entry.Talks + 1);
        entry.LastTalkSecond = Math.Max(entry.LastTalkSecond, second);
        entry.Standing = Math.Clamp(entry.Standing + Math.Clamp(standingDelta, -1000, 1000), -1000, 1000);
        entry.Name = string.IsNullOrWhiteSpace(member.Name) ? entry.Name : member.Name;
        entry.Race = member.RaceArchetype;
    }

    /// <summary>Корректирует личное отношение к NPC без инкремента счётчика разговоров.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="delta">Изменение −1000…+1000 (клампится итог).</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <returns>Итоговое отношение −1000…+1000.</returns>
    /// <remarks>
    /// Если записи ещё нет, она создаётся с базовым отношением участника и без «встречи»
    /// (встречу отмечает <see cref="MeetMember"/> при открытии диалога). Используется
    /// диалоговыми выборами: благодарность/обмен/грубость меняют отношение, но не число бесед.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> или <paramref name="member"/> равны <see langword="null"/>.</exception>
    public int AdjustMemberStanding(
        PopulationPlan plan,
        NpcPopulationMember member,
        int delta,
        long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        long second = Math.Max(0L, gameSecond);
        VisitSite(plan, second);
        PopulationMemberMemoryEntry? entry = FindMember(plan.SiteKey, member.Slot);
        if (entry is null)
        {
            if (Members.Count >= MaxMembers)
            {
                Clamped = true;
                return member.PlayerStanding;
            }

            entry = new PopulationMemberMemoryEntry
            {
                SiteKey = plan.SiteKey,
                Slot = member.Slot,
                MemberId = member.MemberId,
                Race = member.RaceArchetype,
                Name = member.Name,
                Met = false,
                Talks = 0,
                Standing = Math.Clamp(member.PlayerStanding, -1000, 1000),
                LastTalkSecond = 0,
            };
            Members.Add(entry);
        }

        entry.Standing = Math.Clamp(entry.Standing + Math.Clamp(delta, -1000, 1000), -1000, 1000);
        entry.LastTalkSecond = Math.Max(entry.LastTalkSecond, second);
        return entry.Standing;
    }

    /// <summary>Записывает редкую встречу (особый NPC/редкий визитёр).</summary>
    /// <param name="plan">План места.</param>
    /// <param name="member">Участник населения.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public void RecordRareEncounter(PopulationPlan plan, NpcPopulationMember member, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(member);
        long second = Math.Max(0L, gameSecond);
        VisitSite(plan, second);
        for (int i = 0; i < RareEncounters.Count; i++)
        {
            PopulationRareEncounterEntry existing = RareEncounters[i];
            if (string.Equals(existing.SiteKey, plan.SiteKey, StringComparison.Ordinal) && existing.Slot == member.Slot)
            {
                existing.Discovered = true;
                existing.EncounterSecond = Math.Min(existing.EncounterSecond, second);
                existing.NotableKind = member.NotableKind;
                existing.Name = member.Name;
                return;
            }
        }

        if (RareEncounters.Count >= MaxRareEncounters)
        {
            Clamped = true;
            return;
        }

        RareEncounters.Add(new PopulationRareEncounterEntry
        {
            SiteKey = plan.SiteKey,
            Slot = member.Slot,
            MemberId = member.MemberId,
            NotableKind = member.NotableKind,
            Race = member.RaceArchetype,
            Name = member.Name,
            EncounterSecond = second,
            Discovered = true,
        });
    }

    /// <summary>Изменяет отношение места/фракции к игроку.</summary>
    /// <param name="plan">План места.</param>
    /// <param name="faction">Фракция.</param>
    /// <param name="delta">Изменение −1000…+1000.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public void AddSiteStanding(PopulationPlan plan, FactionId faction, int delta, long gameSecond)
    {
        ArgumentNullException.ThrowIfNull(plan);
        long second = Math.Max(0L, gameSecond);
        VisitSite(plan, second);
        PopulationSiteStandingEntry? entry = FindRelation(plan.SiteKey, faction);
        if (entry is null)
        {
            if (Relations.Count >= MaxRelations)
            {
                Clamped = true;
                return;
            }

            entry = new PopulationSiteStandingEntry
            {
                SiteKey = plan.SiteKey,
                Faction = faction,
                Standing = 0,
                LastUpdatedSecond = second,
            };
            Relations.Add(entry);
        }

        entry.Standing = Math.Clamp(entry.Standing + Math.Clamp(delta, -1000, 1000), -1000, 1000);
        entry.LastUpdatedSecond = Math.Max(entry.LastUpdatedSecond, second);
    }

    /// <summary>Возвращает запись о посещённом месте или <see langword="null"/>.</summary>
    /// <param name="siteKey">Ключ места.</param>
    public PopulationVisitedSiteEntry? FindSite(string? siteKey)
    {
        if (string.IsNullOrWhiteSpace(siteKey))
        {
            return null;
        }

        for (int i = 0; i < Sites.Count; i++)
        {
            if (string.Equals(Sites[i].SiteKey, siteKey, StringComparison.Ordinal))
            {
                return Sites[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает память о NPC или <see langword="null"/>.</summary>
    /// <param name="siteKey">Ключ места.</param>
    /// <param name="slot">Номер слота.</param>
    public PopulationMemberMemoryEntry? FindMember(string? siteKey, int slot)
    {
        if (string.IsNullOrWhiteSpace(siteKey))
        {
            return null;
        }

        for (int i = 0; i < Members.Count; i++)
        {
            if (string.Equals(Members[i].SiteKey, siteKey, StringComparison.Ordinal) && Members[i].Slot == slot)
            {
                return Members[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает запись отношения места/фракции или <see langword="null"/>.</summary>
    /// <param name="siteKey">Ключ места.</param>
    /// <param name="faction">Фракция.</param>
    public PopulationSiteStandingEntry? FindRelation(string? siteKey, FactionId faction)
    {
        if (string.IsNullOrWhiteSpace(siteKey))
        {
            return null;
        }

        for (int i = 0; i < Relations.Count; i++)
        {
            if (string.Equals(Relations[i].SiteKey, siteKey, StringComparison.Ordinal) && Relations[i].Faction == faction)
            {
                return Relations[i];
            }
        }

        return null;
    }

    /// <summary>Создаёт глубокую нормализованную копию состояния.</summary>
    public PopulationState Clone()
    {
        string json = ToJson(this);
        PopulationState copy = FromJson(json);
        copy.Clamped = Clamped;
        return copy;
    }

    /// <summary>Нормализует состояние: коллекции, диапазоны, дубликаты, сортировка и лимиты.</summary>
    public void Normalize()
    {
        bool changed = false;
        SchemaVersion = CurrentSchemaVersion;

        if (Sites is null)
        {
            Sites = new List<PopulationVisitedSiteEntry>();
            changed = true;
        }

        if (Members is null)
        {
            Members = new List<PopulationMemberMemoryEntry>();
            changed = true;
        }

        if (Enclaves is null)
        {
            Enclaves = new List<PopulationEnclaveDiscoveryEntry>();
            changed = true;
        }

        if (RareEncounters is null)
        {
            RareEncounters = new List<PopulationRareEncounterEntry>();
            changed = true;
        }

        if (Relations is null)
        {
            Relations = new List<PopulationSiteStandingEntry>();
            changed = true;
        }

        changed |= NormalizeSites();
        changed |= NormalizeMembers();
        changed |= NormalizeEnclaves();
        changed |= NormalizeRareEncounters();
        changed |= NormalizeRelations();
        if (changed)
        {
            Clamped = true;
        }
    }

    private bool NormalizeSites()
    {
        bool changed = false;
        var byKey = new Dictionary<string, PopulationVisitedSiteEntry>(StringComparer.Ordinal);
        var kept = new List<PopulationVisitedSiteEntry>();
        for (int i = 0; i < Sites.Count; i++)
        {
            PopulationVisitedSiteEntry? entry = Sites[i];
            if (entry is null)
            {
                changed = true;
                continue;
            }

            string key = Limit(entry.SiteKey, 64, string.Empty);
            if (key.Length == 0)
            {
                changed = true;
                continue;
            }

            if (!string.Equals(key, entry.SiteKey, StringComparison.Ordinal))
            {
                entry.SiteKey = key;
                changed = true;
            }

            if (!Enum.IsDefined(entry.SiteKind))
            {
                entry.SiteKind = PopulationSiteKind.Station;
                changed = true;
            }

            if (entry.Visits < 0)
            {
                entry.Visits = 0;
                changed = true;
            }
            else if (entry.Visits > 1_000_000)
            {
                entry.Visits = 1_000_000;
                changed = true;
            }

            if (entry.ResidentCount < 0 || entry.ResidentCount > PopulationSlotLimits.MaxSlots)
            {
                entry.ResidentCount = Math.Clamp(entry.ResidentCount, 0, PopulationSlotLimits.MaxSlots);
                changed = true;
            }

            if (entry.FirstVisitSecond < 0L)
            {
                entry.FirstVisitSecond = 0L;
                changed = true;
            }

            if (entry.LastVisitSecond < entry.FirstVisitSecond)
            {
                entry.LastVisitSecond = entry.FirstVisitSecond;
                changed = true;
            }

            if (entry.VisitedDistrictIds is null)
            {
                entry.VisitedDistrictIds = new List<int>();
                changed = true;
            }

            changed |= NormalizeDistinctSorted(entry.VisitedDistrictIds, 0, 4096, 64);
            if (entry.VisitedFloors is null)
            {
                entry.VisitedFloors = new List<int>();
                changed = true;
            }

            changed |= NormalizeDistinctSorted(entry.VisitedFloors, 0, 64, 32);
            if (entry.KnownEnclaveKeys is null)
            {
                entry.KnownEnclaveKeys = new List<string>();
                changed = true;
            }

            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var keys = new List<string>();
            for (int k = 0; k < entry.KnownEnclaveKeys.Count && keys.Count < MaxEnclaves; k++)
            {
                string value = Limit(entry.KnownEnclaveKeys[k], 96, string.Empty);
                if (value.Length > 0 && seenKeys.Add(value))
                {
                    keys.Add(value);
                }
                else
                {
                    changed = true;
                }
            }

            if (keys.Count != entry.KnownEnclaveKeys.Count)
            {
                changed = true;
            }

            keys.Sort(StringComparer.Ordinal);
            entry.KnownEnclaveKeys = keys;

            if (byKey.TryGetValue(entry.SiteKey, out PopulationVisitedSiteEntry? existing))
            {
                existing.Visits = Math.Min(1_000_000, existing.Visits + entry.Visits);
                existing.FirstVisitSecond = Math.Min(existing.FirstVisitSecond, entry.FirstVisitSecond);
                existing.LastVisitSecond = Math.Max(existing.LastVisitSecond, entry.LastVisitSecond);
                existing.ResidentCount = Math.Max(existing.ResidentCount, entry.ResidentCount);
                for (int d = 0; d < entry.VisitedDistrictIds.Count; d++)
                {
                    if (!existing.VisitedDistrictIds.Contains(entry.VisitedDistrictIds[d]))
                    {
                        existing.VisitedDistrictIds.Add(entry.VisitedDistrictIds[d]);
                    }
                }

                existing.VisitedDistrictIds.Sort();
                for (int f = 0; f < entry.VisitedFloors.Count; f++)
                {
                    if (!existing.VisitedFloors.Contains(entry.VisitedFloors[f]))
                    {
                        existing.VisitedFloors.Add(entry.VisitedFloors[f]);
                    }
                }

                existing.VisitedFloors.Sort();
                for (int k = 0; k < entry.KnownEnclaveKeys.Count; k++)
                {
                    if (!existing.KnownEnclaveKeys.Contains(entry.KnownEnclaveKeys[k]) && existing.KnownEnclaveKeys.Count < MaxEnclaves)
                    {
                        existing.KnownEnclaveKeys.Add(entry.KnownEnclaveKeys[k]);
                    }
                }

                existing.KnownEnclaveKeys.Sort(StringComparer.Ordinal);
                changed = true;
                continue;
            }

            if (kept.Count >= MaxSites)
            {
                changed = true;
                continue;
            }

            byKey[entry.SiteKey] = entry;
            kept.Add(entry);
        }

        kept.Sort((a, b) => string.CompareOrdinal(a.SiteKey, b.SiteKey));
        if (!SameOrder(Sites, kept))
        {
            Sites = kept;
            changed = true;
        }
        else if (kept.Count != Sites.Count)
        {
            Sites = kept;
            changed = true;
        }

        return changed;
    }

    private bool NormalizeMembers()
    {
        bool changed = false;
        var byKey = new Dictionary<string, PopulationMemberMemoryEntry>(StringComparer.Ordinal);
        var kept = new List<PopulationMemberMemoryEntry>();
        for (int i = 0; i < Members.Count; i++)
        {
            PopulationMemberMemoryEntry? entry = Members[i];
            if (entry is null)
            {
                changed = true;
                continue;
            }

            string siteKey = Limit(entry.SiteKey, 64, string.Empty);
            if (siteKey.Length == 0)
            {
                changed = true;
                continue;
            }

            if (!string.Equals(siteKey, entry.SiteKey, StringComparison.Ordinal))
            {
                entry.SiteKey = siteKey;
                changed = true;
            }

            if (entry.Slot < 0 || entry.Slot > PopulationSlotLimits.MaxSlot)
            {
                entry.Slot = Math.Clamp(entry.Slot, 0, PopulationSlotLimits.MaxSlot);
                changed = true;
            }

            if (!Enum.IsDefined(entry.Race))
            {
                entry.Race = RaceArchetype.Human;
                changed = true;
            }

            string name = Limit(entry.Name, 48, "Безымянный");
            if (!string.Equals(name, entry.Name, StringComparison.Ordinal))
            {
                entry.Name = name;
                changed = true;
            }

            if (entry.Talks < 0)
            {
                entry.Talks = 0;
                changed = true;
            }
            else if (entry.Talks > 1_000_000)
            {
                entry.Talks = 1_000_000;
                changed = true;
            }

            if (entry.Standing < -1000 || entry.Standing > 1000)
            {
                entry.Standing = Math.Clamp(entry.Standing, -1000, 1000);
                changed = true;
            }

            if (entry.LastTalkSecond < 0L)
            {
                entry.LastTalkSecond = 0L;
                changed = true;
            }

            string key = string.Create(CultureInfo.InvariantCulture, $"{entry.SiteKey}|{entry.Slot}");
            if (byKey.TryGetValue(key, out PopulationMemberMemoryEntry? existing))
            {
                existing.Met |= entry.Met;
                existing.Talks = Math.Min(1_000_000, existing.Talks + entry.Talks);
                existing.Standing = Math.Clamp(existing.Standing + entry.Standing, -1000, 1000);
                existing.LastTalkSecond = Math.Max(existing.LastTalkSecond, entry.LastTalkSecond);
                changed = true;
                continue;
            }

            if (kept.Count >= MaxMembers)
            {
                changed = true;
                continue;
            }

            byKey[key] = entry;
            kept.Add(entry);
        }

        kept.Sort(CompareMembers);
        if (!SameOrder(Members, kept) || kept.Count != Members.Count)
        {
            Members = kept;
            changed = true;
        }

        return changed;
    }

    private bool NormalizeEnclaves()
    {
        bool changed = false;
        var byKey = new Dictionary<string, PopulationEnclaveDiscoveryEntry>(StringComparer.Ordinal);
        var kept = new List<PopulationEnclaveDiscoveryEntry>();
        for (int i = 0; i < Enclaves.Count; i++)
        {
            PopulationEnclaveDiscoveryEntry? entry = Enclaves[i];
            if (entry is null)
            {
                changed = true;
                continue;
            }

            string siteKey = Limit(entry.SiteKey, 64, string.Empty);
            string enclaveKey = Limit(entry.EnclaveKey, 96, string.Empty);
            if (siteKey.Length == 0 || enclaveKey.Length == 0)
            {
                changed = true;
                continue;
            }

            if (!string.Equals(siteKey, entry.SiteKey, StringComparison.Ordinal))
            {
                entry.SiteKey = siteKey;
                changed = true;
            }

            if (!string.Equals(enclaveKey, entry.EnclaveKey, StringComparison.Ordinal))
            {
                entry.EnclaveKey = enclaveKey;
                changed = true;
            }

            if (!Enum.IsDefined(entry.Kind))
            {
                entry.Kind = PopulationEnclaveKind.DiasporaQuarter;
                changed = true;
            }

            if (!Enum.IsDefined(entry.Race))
            {
                entry.Race = RaceArchetype.Human;
                changed = true;
            }

            string raceName = Limit(entry.RaceName, 48, "община");
            if (!string.Equals(raceName, entry.RaceName, StringComparison.Ordinal))
            {
                entry.RaceName = raceName;
                changed = true;
            }

            if (entry.DistrictId < 0 || entry.DistrictId > 256)
            {
                entry.DistrictId = Math.Clamp(entry.DistrictId, 0, 256);
                changed = true;
            }

            if (entry.DiscoveredSecond < 0L)
            {
                entry.DiscoveredSecond = 0L;
                changed = true;
            }

            string key = entry.SiteKey + "|" + entry.EnclaveKey;
            if (byKey.TryGetValue(key, out PopulationEnclaveDiscoveryEntry? existing))
            {
                existing.DiscoveredSecond = Math.Min(existing.DiscoveredSecond, entry.DiscoveredSecond);
                changed = true;
                continue;
            }

            if (kept.Count >= MaxEnclaves)
            {
                changed = true;
                continue;
            }

            byKey[key] = entry;
            kept.Add(entry);
        }

        kept.Sort((a, b) =>
        {
            int site = string.CompareOrdinal(a.SiteKey, b.SiteKey);
            return site != 0 ? site : string.CompareOrdinal(a.EnclaveKey, b.EnclaveKey);
        });
        if (!SameOrder(Enclaves, kept) || kept.Count != Enclaves.Count)
        {
            Enclaves = kept;
            changed = true;
        }

        return changed;
    }

    private bool NormalizeRareEncounters()
    {
        bool changed = false;
        var byKey = new Dictionary<string, PopulationRareEncounterEntry>(StringComparer.Ordinal);
        var kept = new List<PopulationRareEncounterEntry>();
        for (int i = 0; i < RareEncounters.Count; i++)
        {
            PopulationRareEncounterEntry? entry = RareEncounters[i];
            if (entry is null)
            {
                changed = true;
                continue;
            }

            string siteKey = Limit(entry.SiteKey, 64, string.Empty);
            if (siteKey.Length == 0)
            {
                changed = true;
                continue;
            }

            if (!string.Equals(siteKey, entry.SiteKey, StringComparison.Ordinal))
            {
                entry.SiteKey = siteKey;
                changed = true;
            }

            if (entry.Slot < 0 || entry.Slot > PopulationSlotLimits.MaxSlot)
            {
                entry.Slot = Math.Clamp(entry.Slot, 0, PopulationSlotLimits.MaxSlot);
                changed = true;
            }

            if (!Enum.IsDefined(entry.NotableKind))
            {
                entry.NotableKind = PopulationNotableKind.None;
                changed = true;
            }

            if (!Enum.IsDefined(entry.Race))
            {
                entry.Race = RaceArchetype.Human;
                changed = true;
            }

            string name = Limit(entry.Name, 48, "Безымянный");
            if (!string.Equals(name, entry.Name, StringComparison.Ordinal))
            {
                entry.Name = name;
                changed = true;
            }

            if (entry.EncounterSecond < 0L)
            {
                entry.EncounterSecond = 0L;
                changed = true;
            }

            string key = string.Create(CultureInfo.InvariantCulture, $"{entry.SiteKey}|{entry.Slot}");
            if (byKey.TryGetValue(key, out PopulationRareEncounterEntry? existing))
            {
                existing.Discovered |= entry.Discovered;
                existing.EncounterSecond = Math.Min(existing.EncounterSecond, entry.EncounterSecond);
                changed = true;
                continue;
            }

            if (kept.Count >= MaxRareEncounters)
            {
                changed = true;
                continue;
            }

            byKey[key] = entry;
            kept.Add(entry);
        }

        kept.Sort(CompareRare);
        if (!SameOrder(RareEncounters, kept) || kept.Count != RareEncounters.Count)
        {
            RareEncounters = kept;
            changed = true;
        }

        return changed;
    }

    private bool NormalizeRelations()
    {
        bool changed = false;
        var byKey = new Dictionary<string, PopulationSiteStandingEntry>(StringComparer.Ordinal);
        var kept = new List<PopulationSiteStandingEntry>();
        for (int i = 0; i < Relations.Count; i++)
        {
            PopulationSiteStandingEntry? entry = Relations[i];
            if (entry is null)
            {
                changed = true;
                continue;
            }

            string siteKey = Limit(entry.SiteKey, 64, string.Empty);
            if (siteKey.Length == 0)
            {
                changed = true;
                continue;
            }

            if (!string.Equals(siteKey, entry.SiteKey, StringComparison.Ordinal))
            {
                entry.SiteKey = siteKey;
                changed = true;
            }

            if (!Enum.IsDefined(entry.Faction))
            {
                entry.Faction = FactionId.FreeTradersGuild;
                changed = true;
            }

            if (entry.Standing < -1000 || entry.Standing > 1000)
            {
                entry.Standing = Math.Clamp(entry.Standing, -1000, 1000);
                changed = true;
            }

            if (entry.LastUpdatedSecond < 0L)
            {
                entry.LastUpdatedSecond = 0L;
                changed = true;
            }

            string key = string.Create(CultureInfo.InvariantCulture, $"{entry.SiteKey}|{(int)entry.Faction}");
            if (byKey.TryGetValue(key, out PopulationSiteStandingEntry? existing))
            {
                existing.Standing = Math.Clamp(existing.Standing + entry.Standing, -1000, 1000);
                existing.LastUpdatedSecond = Math.Max(existing.LastUpdatedSecond, entry.LastUpdatedSecond);
                changed = true;
                continue;
            }

            if (kept.Count >= MaxRelations)
            {
                changed = true;
                continue;
            }

            byKey[key] = entry;
            kept.Add(entry);
        }

        kept.Sort((a, b) =>
        {
            int site = string.CompareOrdinal(a.SiteKey, b.SiteKey);
            return site != 0 ? site : a.Faction.CompareTo(b.Faction);
        });
        if (!SameOrder(Relations, kept) || kept.Count != Relations.Count)
        {
            Relations = kept;
            changed = true;
        }

        return changed;
    }

    private static bool NormalizeDistinctSorted(List<int> values, int min, int max, int maxCount)
    {
        bool changed = false;
        var seen = new HashSet<int>();
        var result = new List<int>(Math.Min(values.Count, maxCount));
        for (int i = 0; i < values.Count; i++)
        {
            int value = Math.Clamp(values[i], min, max);
            if (value != values[i])
            {
                changed = true;
            }

            if (seen.Add(value) && result.Count < maxCount)
            {
                result.Add(value);
            }
            else
            {
                changed = true;
            }
        }

        if (result.Count != values.Count)
        {
            changed = true;
        }

        result.Sort();
        for (int i = 0; i < result.Count; i++)
        {
            if (values.Count > i && values[i] == result[i] && values.Count == result.Count)
            {
                continue;
            }

            changed = true;
            break;
        }

        if (changed)
        {
            values.Clear();
            values.AddRange(result);
        }

        return changed;
    }

    private static int CompareMembers(PopulationMemberMemoryEntry a, PopulationMemberMemoryEntry b)
    {
        int site = string.CompareOrdinal(a.SiteKey, b.SiteKey);
        return site != 0 ? site : a.Slot.CompareTo(b.Slot);
    }

    private static int CompareRare(PopulationRareEncounterEntry a, PopulationRareEncounterEntry b)
    {
        int site = string.CompareOrdinal(a.SiteKey, b.SiteKey);
        return site != 0 ? site : a.Slot.CompareTo(b.Slot);
    }

    private static bool SameOrder<T>(List<T> a, List<T> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (!ReferenceEquals(a[i], b[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static string Limit(string? value, int maxLength, string fallback)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return fallback;
        }

        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
