using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Clans;

/// <summary>
/// Сохраняемое состояние кланового модуля Phase 0 (DTO для будущего сейва/сети).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой, схема версионируется отдельно от
/// <c>SimulationSnapshot</c> и <c>SaveGame</c>. При загрузке выполняется <see cref="Normalize"/>:
/// битые/отрицательные значения клампятся, дубликаты и невалидные сущности отбрасываются,
/// инварианты лидерства, лимитов участников и склада восстанавливаются.
/// </remarks>
public sealed class ClanSaveState
{
    /// <summary>Текущая версия схемы сохранения кланов.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид для производных кодов приглашений.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Следующий идентификатор клана.</summary>
    public long NextClanId { get; set; } = 1;

    /// <summary>Следующий идентификатор войны.</summary>
    public long NextWarId { get; set; } = 1;

    /// <summary>Последний обработанный игровой тик.</summary>
    public long LastTick { get; set; }

    /// <summary>Кланы в порядке возрастания идентификатора.</summary>
    public List<ClanState> Clans { get; set; } = new();

    /// <summary>Войны в порядке возрастания идентификатора.</summary>
    public List<ClanWar> Wars { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние кланового модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ClanSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON состояния кланов.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static ClanSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение кланов.");
        }

        try
        {
            ClanSaveState? state = JsonSerializer.Deserialize<ClanSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение кланов не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы кланов: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение кланов повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение кланов имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать и нормализовать JSON состояния кланов без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и версия схемы совместима.</returns>
    public static bool TryFromJson(string? json, out ClanSaveState? state)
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
    public ClanSaveState Clone()
    {
        var copy = new ClanSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = WorldSeed,
            NextClanId = NextClanId,
            NextWarId = NextWarId,
            LastTick = LastTick,
        };

        if (Clans is not null)
        {
            for (int i = 0; i < Clans.Count; i++)
            {
                ClanState? clan = Clans[i];
                if (clan is not null)
                {
                    copy.Clans.Add(clan.Clone());
                }
            }
        }

        if (Wars is not null)
        {
            for (int i = 0; i < Wars.Count; i++)
            {
                ClanWar? war = Wars[i];
                if (war is not null)
                {
                    copy.Wars.Add(war.Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>
    /// Нормализует корневое состояние: чинит null-коллекции, отбрасывает невалидные кланы,
    /// восстанавливает уникальность тегов/кодов/участников, чинит счётчики и войны.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        LastTick = Math.Max(0L, LastTick);
        Clans ??= new List<ClanState>();
        Wars ??= new List<ClanWar>();

        var candidateClans = new List<ClanState>();
        for (int i = 0; i < Clans.Count; i++)
        {
            ClanState? clan = Clans[i];
            if (clan is null)
            {
                continue;
            }

            clan.Normalize();
            if (clan.Id <= 0
                || !ClanTagRules.TryNormalize(clan.Tag, out string tag)
                || !ClanRules.TryNormalizeText(clan.Name, ClanRules.MinNameLength, ClanRules.MaxNameLength, out string name)
                || clan.Members.Count == 0)
            {
                continue;
            }

            clan.Tag = tag;
            clan.Name = name;
            if (clan.Seed == 0UL)
            {
                clan.Seed = SeedHelper.Combine(WorldSeed, "clan", unchecked((ulong)clan.Id));
            }

            candidateClans.Add(clan);
        }

        candidateClans.Sort(static (left, right) => left.Id.CompareTo(right.Id));

        var clanIds = new HashSet<long>();
        var tags = new HashSet<string>(StringComparer.Ordinal);
        var accepted = new List<ClanState>();
        for (int i = 0; i < candidateClans.Count; i++)
        {
            ClanState clan = candidateClans[i];
            if (!clanIds.Add(clan.Id) || !tags.Add(clan.Tag))
            {
                continue;
            }

            accepted.Add(clan);
        }

        // Один игрок может состоять только в одном клане: приоритет у клана с меньшим id.
        var players = new HashSet<int>();
        var surviving = new List<ClanState>();
        for (int i = 0; i < accepted.Count; i++)
        {
            ClanState clan = accepted[i];
            var filtered = new List<ClanMember>(clan.Members.Count);
            for (int m = 0; m < clan.Members.Count; m++)
            {
                ClanMember member = clan.Members[m];
                if (players.Add(member.PlayerId))
                {
                    filtered.Add(member);
                }
            }

            clan.Members = filtered;
            clan.RepairLeader();
            if (clan.Members.Count > 0)
            {
                surviving.Add(clan);
            }
        }

        // Убираем приглашения/заявки игрокам, уже состоящим в каком-либо клане.
        var finalClanIds = new HashSet<long>();
        for (int i = 0; i < surviving.Count; i++)
        {
            ClanState clan = surviving[i];
            finalClanIds.Add(clan.Id);
            for (int j = clan.Invites.Count - 1; j >= 0; j--)
            {
                if (players.Contains(clan.Invites[j].PlayerId))
                {
                    clan.Invites.RemoveAt(j);
                }
            }

            for (int j = clan.Applications.Count - 1; j >= 0; j--)
            {
                if (players.Contains(clan.Applications[j].PlayerId))
                {
                    clan.Applications.RemoveAt(j);
                }
            }
        }

        // Уникальные и валидные коды приглашений.
        var usedCodes = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < surviving.Count; i++)
        {
            ClanState clan = surviving[i];
            string code = clan.JoinCode ?? string.Empty;
            if (!ClanJoinCodes.IsValidCode(code) || !usedCodes.Add(code))
            {
                int attempt = 0;
                do
                {
                    code = ClanJoinCodes.Generate(WorldSeed, clan.Id, clan.JoinCodeRotation, attempt);
                    attempt++;
                }
                while (!usedCodes.Add(code));

                clan.JoinCode = code;
            }
        }

        var wars = new List<ClanWar>();
        if (Wars is not null)
        {
            Wars.Sort(static (left, right) => (left is null ? 0L : left.Id).CompareTo(right is null ? 0L : right.Id));
            var warIds = new HashSet<long>();
            for (int i = 0; i < Wars.Count; i++)
            {
                ClanWar? war = Wars[i];
                if (war is null || war.Id <= 0 || !warIds.Add(war.Id))
                {
                    continue;
                }

                if (war.AttackerClanId == war.DefenderClanId
                    || !finalClanIds.Contains(war.AttackerClanId)
                    || !finalClanIds.Contains(war.DefenderClanId))
                {
                    continue;
                }

                war.StartedAtTick = Math.Max(0L, war.StartedAtTick);
                war.EndsAtTick = war.EndsAtTick > war.StartedAtTick
                    ? war.EndsAtTick
                    : ClanRules.SafeAdd(war.StartedAtTick, 1L);
                if (!Enum.IsDefined(war.Status))
                {
                    war.Status = ClanWarStatus.Finished;
                }

                war.AttackerScore = ClampRange(war.AttackerScore, 0L, ClanRules.MaxScore);
                war.DefenderScore = ClampRange(war.DefenderScore, 0L, ClanRules.MaxScore);
                war.RewardCredits = ClampRange(war.RewardCredits, 0L, ClanRules.MaxTreasuryCredits);
                war.RewardPoints = ClampRange(war.RewardPoints, 0L, ClanRules.MaxClanPoints);
                war.FinishedAtTick = Math.Max(0L, war.FinishedAtTick);
                if (war.Status == ClanWarStatus.Active)
                {
                    war.WinnerClanId = 0L;
                    war.FinishedAtTick = 0L;
                }
                else if (war.Status == ClanWarStatus.Cancelled)
                {
                    war.WinnerClanId = 0L;
                }
                else if (war.WinnerClanId != war.AttackerClanId && war.WinnerClanId != war.DefenderClanId)
                {
                    war.WinnerClanId = 0L;
                }

                wars.Add(war);
            }
        }

        long maxClanId = 0L;
        for (int i = 0; i < surviving.Count; i++)
        {
            if (surviving[i].Id > maxClanId)
            {
                maxClanId = surviving[i].Id;
            }
        }

        long maxWarId = 0L;
        for (int i = 0; i < wars.Count; i++)
        {
            if (wars[i].Id > maxWarId)
            {
                maxWarId = wars[i].Id;
            }
        }

        NextClanId = ResolveNextId(NextClanId, maxClanId);
        NextWarId = ResolveNextId(NextWarId, maxWarId);
        Clans = surviving;
        Wars = wars;
    }

    private static long ResolveNextId(long current, long maxExisting)
    {
        long minimum = maxExisting >= long.MaxValue ? long.MaxValue : maxExisting + 1L;
        if (current < 1L)
        {
            current = 1L;
        }

        return Math.Max(current, minimum);
    }

    private static long ClampRange(long value, long min, long max)
        => value < min ? min : value > max ? max : value;
}
