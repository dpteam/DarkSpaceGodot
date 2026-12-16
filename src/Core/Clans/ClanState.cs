using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Clans;

/// <summary>
/// Модель одного клана: профиль, участники и роли, приглашения/заявки, казна, склад,
/// цели, улучшения, базы, сходки и история чата.
/// </summary>
/// <remarks>
/// Все временные поля — игровые тики, переданные снаружи; модель не обращается к системным
/// часам и генераторам случайности. Производные свойства (лимит участников, вместимость склада,
/// скидка, ранг) вычисляются из улучшений и очков и не сериализуются.
/// </remarks>
public sealed class ClanState
{
    /// <summary>Идентификатор клана (положительный, уникальный).</summary>
    public long Id { get; set; }

    /// <summary>Нормализованный тег клана (2–5 букв/цифр в верхнем регистре).</summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>Название клана.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Тип объединения (орден, братство, синдикат, «Приход»).</summary>
    public ClanKind Kind { get; set; }

    /// <summary>Эмблема, цвета и девиз клана.</summary>
    public ClanEmblem Emblem { get; set; } = new();

    /// <summary>Описание клана.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Детерминированный сид клана (для генерации кода приглашения и т. п.).</summary>
    public ulong Seed { get; set; }

    /// <summary>Тик создания клана.</summary>
    public long CreatedAtTick { get; set; }

    /// <summary>Политика вступления.</summary>
    public ClanJoinPolicy JoinPolicy { get; set; } = ClanJoinPolicy.Application;

    /// <summary>Текущий код приглашения (6 символов) для вступления по коду.</summary>
    public string JoinCode { get; set; } = string.Empty;

    /// <summary>Счётчик ротаций кода приглашения.</summary>
    public int JoinCodeRotation { get; set; }

    /// <summary>Тик истечения кода приглашения (0 — бессрочно).</summary>
    public long JoinCodeExpiresAtTick { get; set; }

    /// <summary>Очки клана (рейтинг, известность).</summary>
    public long Points { get; set; }

    /// <summary>Число побед в войнах.</summary>
    public int WarsWon { get; set; }

    /// <summary>Число завершённых общих целей.</summary>
    public int GoalsCompleted { get; set; }

    /// <summary>Число завершённых сходок.</summary>
    public int MeetingsCompleted { get; set; }

    /// <summary>Участники клана; ровно один из них имеет роль <see cref="ClanRole.Leader"/>.</summary>
    public List<ClanMember> Members { get; set; } = new();

    /// <summary>Ожидающие приглашения.</summary>
    public List<ClanInvite> Invites { get; set; } = new();

    /// <summary>Ожидающие заявки на вступление.</summary>
    public List<ClanApplication> Applications { get; set; } = new();

    /// <summary>Клановая казна.</summary>
    public ClanTreasury Treasury { get; set; } = new();

    /// <summary>Общий склад и резервы.</summary>
    public ClanStorage Storage { get; set; } = new();

    /// <summary>Общие цели и проекты.</summary>
    public List<ClanGoal> Goals { get; set; } = new();

    /// <summary>Купленные улучшения клана.</summary>
    public List<ClanUpgradeState> Upgrades { get; set; } = new();

    /// <summary>Ссылки на общие базы/контейнеры клана.</summary>
    public List<ClanBaseRef> Bases { get; set; } = new();

    /// <summary>Клановые сходки.</summary>
    public List<ClanMeeting> Meetings { get; set; } = new();

    /// <summary>История кланового чата от старых к новым.</summary>
    public List<ClanChatEntry> Chat { get; set; } = new();

    /// <summary>Следующий идентификатор приглашения.</summary>
    public long NextInviteId { get; set; } = 1;

    /// <summary>Следующий идентификатор заявки.</summary>
    public long NextApplicationId { get; set; } = 1;

    /// <summary>Следующий идентификатор цели.</summary>
    public long NextGoalId { get; set; } = 1;

    /// <summary>Следующий номер базы.</summary>
    public long NextBaseId { get; set; } = 1;

    /// <summary>Следующий идентификатор сходки.</summary>
    public long NextMeetingId { get; set; } = 1;

    /// <summary>Следующий идентификатор сообщения чата.</summary>
    public long NextChatId { get; set; } = 1;

    /// <summary>Лидер клана или <see langword="null"/> для повреждённого состояния.</summary>
    [JsonIgnore]
    public ClanMember? Leader => FindLeader();

    /// <summary>Число участников клана.</summary>
    [JsonIgnore]
    public int MemberCount => Members.Count;

    /// <summary>Действующий лимит участников с учётом улучшения «Зал Прихода».</summary>
    [JsonIgnore]
    public int MemberLimit
    {
        get
        {
            int bonus = (int)Math.Floor(GetUpgradeEffect(ClanUpgradeEffectKind.MemberSlots) + 1e-9);
            return Math.Clamp(ClanRules.BaseMemberLimit + bonus, 1, ClanRules.MaxMemberLimit);
        }
    }

    /// <summary>Действующее число слотов общего склада с учётом улучшений.</summary>
    [JsonIgnore]
    public int StorageCapacitySlots
    {
        get
        {
            int bonus = (int)Math.Floor(GetUpgradeEffect(ClanUpgradeEffectKind.StorageSlots) + 1e-9);
            return ClampStorageSlots(ClanRules.BaseStorageSlots + bonus);
        }
    }

    /// <summary>Действующий лимит веса общего склада, кг.</summary>
    [JsonIgnore]
    public double StorageMaxWeightKg
    {
        get
        {
            double bonus = GetUpgradeEffect(ClanUpgradeEffectKind.StorageWeightKg);
            double value = ClanRules.BaseStorageWeightKg + bonus;
            if (!double.IsFinite(value) || value < 1.0)
            {
                return ClanRules.BaseStorageWeightKg;
            }

            return Math.Min(value, 100000.0);
        }
    }

    /// <summary>Рыночная скидка участникам клана, процент.</summary>
    [JsonIgnore]
    public double MarketDiscountPercent => Math.Max(0.0, GetUpgradeEffect(ClanUpgradeEffectKind.MarketDiscountPercent));

    /// <summary>Бонус к начисляемым очкам клана, процент.</summary>
    [JsonIgnore]
    public double ClanPointsBonusPercent => Math.Max(0.0, GetUpgradeEffect(ClanUpgradeEffectKind.ClanPointsPercent));

    /// <summary>Ступень известности (ранг) клана по очкам.</summary>
    [JsonIgnore]
    public ClanRankTier Rank => ClanRanks.Resolve(Points);

    /// <summary>Занято слотов на общем складе.</summary>
    [JsonIgnore]
    public int StorageUsedSlots => Storage.Stacks.Count;

    /// <summary>Текущий вес общего склада, кг.</summary>
    [JsonIgnore]
    public double StorageUsedWeightKg
    {
        get
        {
            double total = 0.0;
            for (int i = 0; i < Storage.Stacks.Count; i++)
            {
                ClanStorageStack stack = Storage.Stacks[i];
                if (stack.UnitWeightKg > 0.0 && double.IsFinite(stack.UnitWeightKg))
                {
                    total += stack.Count * stack.UnitWeightKg;
                }
            }

            return total;
        }
    }

    /// <summary>Находит участника по идентификатору игрока или возвращает <see langword="null"/>.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public ClanMember? FindMember(int playerId)
    {
        for (int i = 0; i < Members.Count; i++)
        {
            if (Members[i].PlayerId == playerId)
            {
                return Members[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, есть ли у участника указанное право.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="permission">Проверяемое право.</param>
    public bool HasPermission(int playerId, ClanPermission permission)
    {
        ClanMember? member = FindMember(playerId);
        return member is not null && ClanRoleRules.HasPermission(member.Role, permission);
    }

    /// <summary>Возвращает уровень улучшения (0, если не куплено).</summary>
    /// <param name="upgradeId">Идентификатор улучшения из каталога.</param>
    public int GetUpgradeLevel(string? upgradeId)
    {
        if (string.IsNullOrWhiteSpace(upgradeId))
        {
            return 0;
        }

        for (int i = 0; i < Upgrades.Count; i++)
        {
            if (string.Equals(Upgrades[i].UpgradeId, upgradeId, StringComparison.Ordinal))
            {
                return Upgrades[i].Level;
            }
        }

        return 0;
    }

    /// <summary>Суммарный эффект всех купленных улучшений указанного вида.</summary>
    /// <param name="kind">Вид эффекта.</param>
    public double GetUpgradeEffect(ClanUpgradeEffectKind kind)
    {
        double total = 0.0;
        for (int i = 0; i < Upgrades.Count; i++)
        {
            ClanUpgradeState state = Upgrades[i];
            ClanUpgradeDef? def = ClanUpgradeCatalog.Find(state.UpgradeId);
            if (def is null || def.EffectKind != kind || state.Level <= 0)
            {
                continue;
            }

            total += def.EffectPerLevel * state.Level;
        }

        return total;
    }

    /// <summary>Находит цель по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="goalId">Идентификатор цели.</param>
    public ClanGoal? FindGoal(long goalId)
    {
        for (int i = 0; i < Goals.Count; i++)
        {
            if (Goals[i].Id == goalId)
            {
                return Goals[i];
            }
        }

        return null;
    }

    /// <summary>Находит базу по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="baseId">Идентификатор базы.</param>
    public ClanBaseRef? FindBase(string? baseId)
    {
        if (string.IsNullOrWhiteSpace(baseId))
        {
            return null;
        }

        for (int i = 0; i < Bases.Count; i++)
        {
            if (string.Equals(Bases[i].BaseId, baseId, StringComparison.Ordinal))
            {
                return Bases[i];
            }
        }

        return null;
    }

    /// <summary>Находит сходку по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="meetingId">Идентификатор сходки.</param>
    public ClanMeeting? FindMeeting(long meetingId)
    {
        for (int i = 0; i < Meetings.Count; i++)
        {
            if (Meetings[i].Id == meetingId)
            {
                return Meetings[i];
            }
        }

        return null;
    }

    /// <summary>Находит приглашение для игрока или возвращает <see langword="null"/>.</summary>
    /// <param name="playerId">Идентификатор приглашённого игрока.</param>
    public ClanInvite? FindInvite(int playerId)
    {
        for (int i = 0; i < Invites.Count; i++)
        {
            if (Invites[i].PlayerId == playerId)
            {
                return Invites[i];
            }
        }

        return null;
    }

    /// <summary>Находит заявку по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="applicationId">Идентификатор заявки.</param>
    public ClanApplication? FindApplication(long applicationId)
    {
        for (int i = 0; i < Applications.Count; i++)
        {
            if (Applications[i].ApplicationId == applicationId)
            {
                return Applications[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает глубокую копию модели клана.</summary>
    public ClanState Clone()
    {
        var copy = new ClanState
        {
            Id = Id,
            Tag = Tag,
            Name = Name,
            Kind = Kind,
            Emblem = Emblem?.Clone() ?? new ClanEmblem(),
            Description = Description,
            Seed = Seed,
            CreatedAtTick = CreatedAtTick,
            JoinPolicy = JoinPolicy,
            JoinCode = JoinCode,
            JoinCodeRotation = JoinCodeRotation,
            JoinCodeExpiresAtTick = JoinCodeExpiresAtTick,
            Points = Points,
            WarsWon = WarsWon,
            GoalsCompleted = GoalsCompleted,
            MeetingsCompleted = MeetingsCompleted,
            Treasury = Treasury?.Clone() ?? new ClanTreasury(),
            Storage = Storage?.Clone() ?? new ClanStorage(),
            NextInviteId = NextInviteId,
            NextApplicationId = NextApplicationId,
            NextGoalId = NextGoalId,
            NextBaseId = NextBaseId,
            NextMeetingId = NextMeetingId,
            NextChatId = NextChatId,
        };

        for (int i = 0; i < Members.Count; i++)
        {
            copy.Members.Add(Members[i].Clone());
        }

        for (int i = 0; i < Invites.Count; i++)
        {
            copy.Invites.Add(Invites[i].Clone());
        }

        for (int i = 0; i < Applications.Count; i++)
        {
            copy.Applications.Add(Applications[i].Clone());
        }

        for (int i = 0; i < Goals.Count; i++)
        {
            copy.Goals.Add(Goals[i].Clone());
        }

        for (int i = 0; i < Upgrades.Count; i++)
        {
            copy.Upgrades.Add(Upgrades[i].Clone());
        }

        for (int i = 0; i < Bases.Count; i++)
        {
            copy.Bases.Add(Bases[i].Clone());
        }

        for (int i = 0; i < Meetings.Count; i++)
        {
            copy.Meetings.Add(Meetings[i].Clone());
        }

        for (int i = 0; i < Chat.Count; i++)
        {
            copy.Chat.Add(Chat[i].Clone());
        }

        return copy;
    }

    /// <summary>
    /// Приводит поля клана к допустимым значениям: чинит null-списки, отрицательные числа,
    /// неизвестные роли/улучшения, дубли, лимиты и инварианты склада/участников.
    /// </summary>
    public void Normalize()
    {
        Tag = (Tag ?? string.Empty).Trim().ToUpperInvariant();
        Name = (Name ?? string.Empty).Trim();
        Description = ClanRules.Truncate((Description ?? string.Empty).Trim(), ClanRules.MaxDescriptionLength);
        Kind = Enum.IsDefined(Kind) ? Kind : ClanKind.Order;
        JoinPolicy = Enum.IsDefined(JoinPolicy) ? JoinPolicy : ClanJoinPolicy.Application;
        JoinCode = (JoinCode ?? string.Empty).Trim().ToUpperInvariant();
        JoinCodeRotation = Math.Max(0, JoinCodeRotation);
        JoinCodeExpiresAtTick = Math.Max(0L, JoinCodeExpiresAtTick);
        CreatedAtTick = Math.Max(0L, CreatedAtTick);
        Points = ClampRange(Points, 0L, ClanRules.MaxClanPoints);
        WarsWon = Math.Max(0, WarsWon);
        GoalsCompleted = Math.Max(0, GoalsCompleted);
        MeetingsCompleted = Math.Max(0, MeetingsCompleted);

        NormalizeEmblem();
        NormalizeMembers();
        NormalizeInvites();
        NormalizeApplications();
        NormalizeTreasury();
        NormalizeUpgrades();
        TrimMembersToLimit();
        NormalizeBases();
        NormalizeStorage();
        NormalizeGoals();
        NormalizeMeetings();
        NormalizeChat();

        NextInviteId = ResolveNextId(NextInviteId, MaxInviteId());
        NextApplicationId = ResolveNextId(NextApplicationId, MaxApplicationId());
        NextGoalId = ResolveNextId(NextGoalId, MaxGoalId());
        NextBaseId = ResolveNextBaseId();
        NextMeetingId = ResolveNextId(NextMeetingId, MaxMeetingId());
        NextChatId = ResolveNextId(NextChatId, MaxChatId());
        Treasury.NextEntryId = ResolveNextId(Treasury.NextEntryId, MaxTreasuryEntryId());
        Storage.NextReserveId = ResolveNextId(Storage.NextReserveId, MaxReserveId());
    }

    private ClanMember? FindLeader()
    {
        for (int i = 0; i < Members.Count; i++)
        {
            if (Members[i].Role == ClanRole.Leader)
            {
                return Members[i];
            }
        }

        return null;
    }

    private void NormalizeEmblem()
    {
        Emblem ??= new ClanEmblem();
        string glyph = (Emblem.Glyph ?? string.Empty).Trim();
        if (glyph.Length == 0 || glyph.Length > 4 || ContainsWhitespaceOrControl(glyph))
        {
            glyph = "★";
        }

        if (!ClanColorRules.TryNormalize(Emblem.PrimaryColor, out string primary))
        {
            primary = ClanColorRules.DefaultPrimaryColor;
        }

        if (!ClanColorRules.TryNormalize(Emblem.SecondaryColor, out string secondary))
        {
            secondary = ClanColorRules.DefaultSecondaryColor;
        }

        string motto = ClanRules.Truncate((Emblem.Motto ?? string.Empty).Trim(), ClanRules.MaxMottoLength);
        Emblem.Glyph = glyph;
        Emblem.PrimaryColor = primary;
        Emblem.SecondaryColor = secondary;
        Emblem.Motto = motto;
    }

    private void NormalizeMembers()
    {
        Members ??= new List<ClanMember>();
        var seen = new HashSet<int>();
        var cleaned = new List<ClanMember>();
        for (int i = 0; i < Members.Count; i++)
        {
            ClanMember? member = Members[i];
            if (member is null || member.PlayerId <= 0 || !seen.Add(member.PlayerId))
            {
                continue;
            }

            string name = ClanRules.Truncate((member.DisplayName ?? string.Empty).Trim(), ClanRules.MaxDisplayNameLength);
            if (name.Length == 0)
            {
                name = string.Create(CultureInfo.InvariantCulture, $"Игрок {member.PlayerId}");
            }

            member.DisplayName = name;
            if (!ClanRoleRules.IsValidRole(member.Role))
            {
                member.Role = ClanRole.Novice;
            }

            member.JoinedAtTick = Math.Max(0L, member.JoinedAtTick);
            member.LastSeenTick = Math.Max(member.JoinedAtTick, Math.Max(0L, member.LastSeenTick));
            member.ContributedCredits = Math.Max(0L, member.ContributedCredits);
            member.ContributedItems = Math.Max(0L, member.ContributedItems);
            member.ContributionPoints = ClampRange(member.ContributionPoints, 0L, ClanRules.MaxClanPoints);
            cleaned.Add(member);
        }

        Members = cleaned;
        EnsureLeader();
    }

    /// <summary>Восстанавливает инвариант единственного лидера после внешней чистки списка участников.</summary>
    internal void RepairLeader() => EnsureLeader();

    private void EnsureLeader()
    {
        if (Members.Count == 0)
        {
            return;
        }

        bool hasLeader = false;
        for (int i = 0; i < Members.Count; i++)
        {
            ClanMember member = Members[i];
            if (member.Role != ClanRole.Leader)
            {
                continue;
            }

            if (!hasLeader)
            {
                hasLeader = true;
            }
            else
            {
                member.Role = ClanRole.Officer;
            }
        }

        if (!hasLeader)
        {
            Members[0].Role = ClanRole.Leader;
        }
    }

    private void TrimMembersToLimit()
    {
        int limit = MemberLimit;
        if (Members.Count <= limit)
        {
            return;
        }

        for (int i = Members.Count - 1; i >= 0 && Members.Count > limit; i--)
        {
            if (Members[i].Role == ClanRole.Leader)
            {
                continue;
            }

            Members.RemoveAt(i);
        }
    }

    private void NormalizeInvites()
    {
        Invites ??= new List<ClanInvite>();
        var ids = new HashSet<long>();
        var players = new HashSet<int>();
        var cleaned = new List<ClanInvite>();
        for (int i = 0; i < Invites.Count; i++)
        {
            ClanInvite? invite = Invites[i];
            if (invite is null || invite.InviteId <= 0 || invite.PlayerId <= 0)
            {
                continue;
            }

            if (!ids.Add(invite.InviteId) || !players.Add(invite.PlayerId))
            {
                continue;
            }

            string name = ClanRules.Truncate(
                (invite.DisplayName ?? string.Empty).Trim(),
                ClanRules.MaxDisplayNameLength);
            if (name.Length == 0)
            {
                name = string.Create(CultureInfo.InvariantCulture, $"Игрок {invite.PlayerId}");
            }

            invite.DisplayName = name;
            invite.IssuedByPlayerId = Math.Max(0, invite.IssuedByPlayerId);
            invite.IssuedAtTick = Math.Max(0L, invite.IssuedAtTick);
            invite.ExpiresAtTick = invite.ExpiresAtTick <= invite.IssuedAtTick
                ? ClanRules.SafeAdd(invite.IssuedAtTick, ClanRules.DefaultInviteDurationTicks)
                : invite.ExpiresAtTick;
            cleaned.Add(invite);
            if (cleaned.Count >= ClanRules.MaxPendingInvites)
            {
                break;
            }
        }

        Invites = cleaned;
    }

    private void NormalizeApplications()
    {
        Applications ??= new List<ClanApplication>();
        var ids = new HashSet<long>();
        var players = new HashSet<int>();
        var cleaned = new List<ClanApplication>();
        for (int i = 0; i < Applications.Count; i++)
        {
            ClanApplication? application = Applications[i];
            if (application is null || application.ApplicationId <= 0 || application.PlayerId <= 0)
            {
                continue;
            }

            if (!ids.Add(application.ApplicationId) || !players.Add(application.PlayerId))
            {
                continue;
            }

            string name = ClanRules.Truncate(
                (application.DisplayName ?? string.Empty).Trim(),
                ClanRules.MaxDisplayNameLength);
            if (name.Length == 0)
            {
                name = string.Create(CultureInfo.InvariantCulture, $"Игрок {application.PlayerId}");
            }

            application.DisplayName = name;
            application.Message = ClanRules.Truncate(
                (application.Message ?? string.Empty).Trim(),
                ClanRules.MaxNoteLength);
            application.SubmittedAtTick = Math.Max(0L, application.SubmittedAtTick);
            application.ExpiresAtTick = application.ExpiresAtTick <= application.SubmittedAtTick
                ? ClanRules.SafeAdd(application.SubmittedAtTick, ClanRules.DefaultApplicationDurationTicks)
                : application.ExpiresAtTick;
            cleaned.Add(application);
            if (cleaned.Count >= ClanRules.MaxPendingApplications)
            {
                break;
            }
        }

        Applications = cleaned;
    }

    private void NormalizeTreasury()
    {
        Treasury ??= new ClanTreasury();
        Treasury.Credits = ClampRange(Treasury.Credits, 0L, ClanRules.MaxTreasuryCredits);

        Treasury.Resources ??= new List<ClanResourceStock>();
        var amounts = new SortedDictionary<int, long>();
        for (int i = 0; i < Treasury.Resources.Count; i++)
        {
            ClanResourceStock? stock = Treasury.Resources[i];
            if (stock is null || stock.ItemId < 0 || stock.Amount <= 0L)
            {
                continue;
            }

            long existing = amounts.TryGetValue(stock.ItemId, out long current) ? current : 0L;
            amounts[stock.ItemId] = ClampRange(
                ClanRules.SafeAdd(existing, stock.Amount),
                0L,
                ClanRules.MaxResourceAmount);
        }

        var resources = new List<ClanResourceStock>(amounts.Count);
        foreach (KeyValuePair<int, long> pair in amounts)
        {
            if (pair.Value > 0L)
            {
                resources.Add(new ClanResourceStock { ItemId = pair.Key, Amount = pair.Value });
            }
        }

        Treasury.Resources = resources;

        Treasury.Journal ??= new List<ClanTreasuryEntry>();
        var entryIds = new HashSet<long>();
        var journal = new List<ClanTreasuryEntry>();
        for (int i = 0; i < Treasury.Journal.Count; i++)
        {
            ClanTreasuryEntry? entry = Treasury.Journal[i];
            if (entry is null || entry.EntryId <= 0 || !entryIds.Add(entry.EntryId))
            {
                continue;
            }

            entry.Tick = Math.Max(0L, entry.Tick);
            entry.ActorPlayerId = Math.Max(0, entry.ActorPlayerId);
            if (!Enum.IsDefined(entry.Kind))
            {
                entry.Kind = ClanTransactionKind.Adjustment;
            }

            entry.CreditsDelta = ClampRange(
                entry.CreditsDelta,
                -ClanRules.MaxTreasuryCredits,
                ClanRules.MaxTreasuryCredits);
            if (entry.ItemId < -1)
            {
                entry.ItemId = -1;
            }

            entry.ResourceDelta = ClampRange(
                entry.ResourceDelta,
                -ClanRules.MaxResourceAmount,
                ClanRules.MaxResourceAmount);
            entry.Note = ClanRules.Truncate((entry.Note ?? string.Empty).Trim(), ClanRules.MaxNoteLength);
            journal.Add(entry);
        }

        if (journal.Count > ClanRules.MaxTreasuryJournalEntries)
        {
            journal.RemoveRange(0, journal.Count - ClanRules.MaxTreasuryJournalEntries);
        }

        Treasury.Journal = journal;
    }

    private void NormalizeUpgrades()
    {
        Upgrades ??= new List<ClanUpgradeState>();
        var levels = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Upgrades.Count; i++)
        {
            ClanUpgradeState? state = Upgrades[i];
            if (state is null || string.IsNullOrWhiteSpace(state.UpgradeId))
            {
                continue;
            }

            ClanUpgradeDef? def = ClanUpgradeCatalog.Find(state.UpgradeId.Trim());
            if (def is null)
            {
                continue;
            }

            int level = Math.Clamp(state.Level, 0, def.MaxLevel);
            if (level <= 0)
            {
                continue;
            }

            if (!levels.TryGetValue(def.Id, out int current) || level > current)
            {
                levels[def.Id] = level;
            }
        }

        var cleaned = new List<ClanUpgradeState>();
        for (int i = 0; i < ClanUpgradeCatalog.Count; i++)
        {
            ClanUpgradeDef def = ClanUpgradeCatalog.All[i];
            if (levels.TryGetValue(def.Id, out int level) && level > 0)
            {
                cleaned.Add(new ClanUpgradeState { UpgradeId = def.Id, Level = level });
            }
        }

        Upgrades = cleaned;
    }

    private void NormalizeBases()
    {
        Bases ??= new List<ClanBaseRef>();
        var baseIds = new HashSet<string>(StringComparer.Ordinal);
        var containerRefs = new HashSet<string>(StringComparer.Ordinal);
        var cleaned = new List<ClanBaseRef>();
        long nextNumber = NextBaseId > 0 ? NextBaseId : 1L;
        for (int i = 0; i < Bases.Count; i++)
        {
            ClanBaseRef? baseRef = Bases[i];
            if (baseRef is null)
            {
                continue;
            }

            string containerRef = ClanRules.Truncate((baseRef.ContainerRef ?? string.Empty).Trim(), 80);
            if (containerRef.Length == 0)
            {
                continue;
            }

            string name = ClanRules.Truncate((baseRef.Name ?? string.Empty).Trim(), 48);
            if (name.Length == 0)
            {
                name = "База клана";
            }

            string baseId = (baseRef.BaseId ?? string.Empty).Trim();
            if (baseId.Length == 0 || !baseIds.Add(baseId))
            {
                do
                {
                    baseId = string.Create(CultureInfo.InvariantCulture, $"base-{nextNumber}");
                    nextNumber++;
                }
                while (!baseIds.Add(baseId));
            }
            else
            {
                long parsed = ParseBaseNumber(baseId);
                if (parsed >= nextNumber)
                {
                    nextNumber = parsed + 1;
                }
            }

            if (!containerRefs.Add(containerRef))
            {
                baseIds.Remove(baseId);
                continue;
            }

            baseRef.BaseId = baseId;
            baseRef.Name = name;
            if (!Enum.IsDefined(baseRef.Kind))
            {
                baseRef.Kind = ClanBaseKind.Station;
            }

            baseRef.ContainerRef = containerRef;
            baseRef.SystemName = ClanRules.Truncate((baseRef.SystemName ?? string.Empty).Trim(), 48);
            baseRef.ReservedSlots = Math.Clamp(baseRef.ReservedSlots, 0, 10000);
            baseRef.ReservedWeightKg = double.IsFinite(baseRef.ReservedWeightKg) && baseRef.ReservedWeightKg > 0.0
                ? Math.Min(baseRef.ReservedWeightKg, 1_000_000.0)
                : 0.0;
            baseRef.ClaimedAtTick = Math.Max(0L, baseRef.ClaimedAtTick);
            cleaned.Add(baseRef);
            if (cleaned.Count >= ClanRules.MaxBases)
            {
                break;
            }
        }

        Bases = cleaned;
        NextBaseId = Math.Max(1L, nextNumber);
    }

    private void NormalizeStorage()
    {
        Storage ??= new ClanStorage();
        Storage.Stacks ??= new List<ClanStorageStack>();
        var cleanedStacks = new List<ClanStorageStack>();
        var byItem = new Dictionary<int, ClanStorageStack>();
        for (int i = 0; i < Storage.Stacks.Count; i++)
        {
            ClanStorageStack? stack = Storage.Stacks[i];
            if (stack is null || stack.ItemId < 0 || stack.Count <= 0)
            {
                continue;
            }

            double weight = double.IsFinite(stack.UnitWeightKg) && stack.UnitWeightKg > 0.0
                ? Math.Min(stack.UnitWeightKg, 1_000_000.0)
                : 0.0;
            if (byItem.TryGetValue(stack.ItemId, out ClanStorageStack? existing))
            {
                if (Math.Abs(existing.UnitWeightKg - weight) > ClanRules.WeightEpsilon)
                {
                    continue;
                }

                int merged = (int)Math.Min(int.MaxValue, (long)existing.Count + stack.Count);
                existing.Count = merged;
                continue;
            }

            stack.UnitWeightKg = weight;
            stack.Count = Math.Max(1, stack.Count);
            stack.ReservedCount = 0;
            byItem.Add(stack.ItemId, stack);
            cleanedStacks.Add(stack);
        }

        // Ограничение по слотам и весу с учётом улучшений.
        int capacitySlots = StorageCapacitySlots;
        if (cleanedStacks.Count > capacitySlots)
        {
            cleanedStacks.RemoveRange(capacitySlots, cleanedStacks.Count - capacitySlots);
        }

        double maxWeight = StorageMaxWeightKg;
        double weightTotal = 0.0;
        var kept = new List<ClanStorageStack>(cleanedStacks.Count);
        for (int i = 0; i < cleanedStacks.Count; i++)
        {
            ClanStorageStack stack = cleanedStacks[i];
            double stackWeight = stack.Count * stack.UnitWeightKg;
            if (weightTotal + stackWeight > maxWeight + ClanRules.WeightEpsilon)
            {
                continue;
            }

            weightTotal += stackWeight;
            kept.Add(stack);
        }

        Storage.Stacks = kept;

        Storage.Reserves ??= new List<ClanReserve>();
        var reserveIds = new HashSet<long>();
        var remainingByItem = new Dictionary<int, int>();
        for (int i = 0; i < Storage.Reserves.Count; i++)
        {
            ClanReserve? reserve = Storage.Reserves[i];
            if (reserve is null || reserve.ReserveId <= 0 || !reserveIds.Add(reserve.ReserveId))
            {
                continue;
            }

            if (reserve.ItemId < 0 || reserve.Count <= 0)
            {
                reserveIds.Remove(reserve.ReserveId);
                continue;
            }

            ClanStorageStack? stack = Storage.FindStack(reserve.ItemId);
            if (stack is null)
            {
                reserveIds.Remove(reserve.ReserveId);
                continue;
            }

            string baseId = (reserve.BaseId ?? string.Empty).Trim();
            if (baseId.Length == 0 || FindBase(baseId) is null)
            {
                reserveIds.Remove(reserve.ReserveId);
                continue;
            }

            if (!remainingByItem.TryGetValue(reserve.ItemId, out int remaining))
            {
                remaining = stack.Count;
            }

            if (remaining <= 0)
            {
                reserveIds.Remove(reserve.ReserveId);
                continue;
            }

            int accepted = Math.Min(reserve.Count, remaining);
            reserve.BaseId = baseId;
            reserve.Count = accepted;
            reserve.ReservedByPlayerId = Math.Max(0, reserve.ReservedByPlayerId);
            reserve.CreatedAtTick = Math.Max(0L, reserve.CreatedAtTick);
            reserve.Note = ClanRules.Truncate((reserve.Note ?? string.Empty).Trim(), ClanRules.MaxNoteLength);
            remainingByItem[reserve.ItemId] = remaining - accepted;
        }

        var reserves = new List<ClanReserve>();
        var emittedReserveIds = new HashSet<long>();
        for (int i = 0; i < Storage.Reserves.Count; i++)
        {
            ClanReserve? reserve = Storage.Reserves[i];
            if (reserve is null
                || reserve.ReserveId <= 0
                || !reserveIds.Contains(reserve.ReserveId)
                || !emittedReserveIds.Add(reserve.ReserveId))
            {
                continue;
            }

            reserves.Add(reserve);
            if (reserves.Count >= ClanRules.MaxReserves)
            {
                break;
            }
        }

        Storage.Reserves = reserves;

        // Пересчитываем ReservedCount из принятых резервов.
        for (int i = 0; i < Storage.Stacks.Count; i++)
        {
            Storage.Stacks[i].ReservedCount = 0;
        }

        for (int i = 0; i < Storage.Reserves.Count; i++)
        {
            ClanReserve reserve = Storage.Reserves[i];
            ClanStorageStack? stack = Storage.FindStack(reserve.ItemId);
            if (stack is not null)
            {
                stack.ReservedCount = Math.Min(stack.Count, stack.ReservedCount + reserve.Count);
            }
        }
    }

    private void NormalizeGoals()
    {
        Goals ??= new List<ClanGoal>();
        var ids = new HashSet<long>();
        var cleaned = new List<ClanGoal>();
        int activeCount = 0;
        for (int i = 0; i < Goals.Count; i++)
        {
            ClanGoal? goal = Goals[i];
            if (goal is null || goal.Id <= 0 || !ids.Add(goal.Id))
            {
                continue;
            }

            if (goal.TargetAmount <= 0L)
            {
                continue;
            }

            string title = ClanRules.Truncate((goal.Title ?? string.Empty).Trim(), 64);
            if (title.Length == 0)
            {
                title = "Цель клана";
            }

            if (!Enum.IsDefined(goal.Kind))
            {
                goal.Kind = ClanGoalKind.Credits;
            }

            if (goal.Kind == ClanGoalKind.Resource && goal.ItemId < 0)
            {
                continue;
            }

            if (goal.Kind != ClanGoalKind.Resource)
            {
                goal.ItemId = -1;
            }

            if (!goal.IsCompleted && activeCount >= ClanRules.MaxActiveGoals)
            {
                continue;
            }

            goal.Title = title;
            goal.Description = ClanRules.Truncate((goal.Description ?? string.Empty).Trim(), 240);
            goal.TargetAmount = ClampRange(goal.TargetAmount, 1L, ClanRules.MaxTreasuryCredits);
            goal.CurrentAmount = ClampRange(goal.CurrentAmount, 0L, goal.TargetAmount);
            if (goal.IsCompleted || goal.CurrentAmount >= goal.TargetAmount)
            {
                goal.IsCompleted = true;
                goal.CurrentAmount = goal.TargetAmount;
            }
            else
            {
                activeCount++;
            }

            goal.RewardCredits = ClampRange(goal.RewardCredits, 0L, ClanRules.MaxTreasuryCredits);
            goal.RewardPoints = ClampRange(goal.RewardPoints, 0L, ClanRules.MaxClanPoints);
            goal.CreatedByPlayerId = Math.Max(0, goal.CreatedByPlayerId);
            goal.CreatedAtTick = Math.Max(0L, goal.CreatedAtTick);
            goal.CompletedAtTick = Math.Max(0L, goal.CompletedAtTick);
            cleaned.Add(goal);
        }

        Goals = cleaned;
    }

    private void NormalizeMeetings()
    {
        Meetings ??= new List<ClanMeeting>();
        var ids = new HashSet<long>();
        var cleaned = new List<ClanMeeting>();
        for (int i = 0; i < Meetings.Count; i++)
        {
            ClanMeeting? meeting = Meetings[i];
            if (meeting is null || meeting.Id <= 0 || !ids.Add(meeting.Id))
            {
                continue;
            }

            meeting.Title = ClanRules.Truncate((meeting.Title ?? string.Empty).Trim(), 64);
            if (meeting.Title.Length == 0)
            {
                meeting.Title = "Сходка клана";
            }

            meeting.Description = ClanRules.Truncate((meeting.Description ?? string.Empty).Trim(), 240);
            meeting.Location = ClanRules.Truncate((meeting.Location ?? string.Empty).Trim(), 64);
            meeting.ScheduledAtTick = Math.Max(0L, meeting.ScheduledAtTick);
            meeting.EndsAtTick = Math.Max(ClanRules.SafeAdd(meeting.ScheduledAtTick, 1L), meeting.EndsAtTick);
            if (!Enum.IsDefined(meeting.Status))
            {
                meeting.Status = ClanMeetingStatus.Scheduled;
            }

            meeting.Score = ClampRange(meeting.Score, 0L, ClanRules.MaxScore);
            meeting.RewardCredits = ClampRange(meeting.RewardCredits, 0L, ClanRules.MaxTreasuryCredits);
            meeting.RewardPoints = ClampRange(meeting.RewardPoints, 0L, ClanRules.MaxClanPoints);
            meeting.CreatedByPlayerId = Math.Max(0, meeting.CreatedByPlayerId);
            meeting.CreatedAtTick = Math.Max(0L, meeting.CreatedAtTick);
            meeting.FinishedAtTick = Math.Max(0L, meeting.FinishedAtTick);
            if (meeting.Status == ClanMeetingStatus.Scheduled || meeting.Status == ClanMeetingStatus.Active)
            {
                meeting.FinishedAtTick = 0L;
            }

            cleaned.Add(meeting);
        }

        Meetings = cleaned;
    }

    private void NormalizeChat()
    {
        Chat ??= new List<ClanChatEntry>();
        var ids = new HashSet<long>();
        var cleaned = new List<ClanChatEntry>();
        for (int i = 0; i < Chat.Count; i++)
        {
            ClanChatEntry? entry = Chat[i];
            if (entry is null || entry.Id <= 0 || !ids.Add(entry.Id))
            {
                continue;
            }

            string text = ClanRules.Truncate((entry.Text ?? string.Empty).Trim(), ClanRules.MaxChatMessageLength);
            if (text.Length == 0)
            {
                ids.Remove(entry.Id);
                continue;
            }

            string authorName = ClanRules.Truncate(
                (entry.AuthorName ?? string.Empty).Trim(),
                ClanRules.MaxDisplayNameLength);
            if (authorName.Length == 0 && entry.AuthorPlayerId > 0)
            {
                authorName = string.Create(CultureInfo.InvariantCulture, $"Игрок {entry.AuthorPlayerId}");
            }

            entry.AuthorPlayerId = Math.Max(0, entry.AuthorPlayerId);
            entry.AuthorName = authorName;
            entry.Tick = Math.Max(0L, entry.Tick);
            entry.Text = text;
            cleaned.Add(entry);
        }

        if (cleaned.Count > ClanRules.MaxChatMessages)
        {
            cleaned.RemoveRange(0, cleaned.Count - ClanRules.MaxChatMessages);
        }

        Chat = cleaned;
    }

    private long MaxInviteId() => MaxId(Invites, static item => item.InviteId);

    private long MaxApplicationId() => MaxId(Applications, static item => item.ApplicationId);

    private long MaxGoalId() => MaxId(Goals, static item => item.Id);

    private long MaxMeetingId() => MaxId(Meetings, static item => item.Id);

    private long MaxChatId() => MaxId(Chat, static item => item.Id);

    private long MaxTreasuryEntryId() => MaxId(Treasury.Journal, static item => item.EntryId);

    private long MaxReserveId() => MaxId(Storage.Reserves, static item => item.ReserveId);

    private long ResolveNextBaseId()
    {
        long max = 0L;
        for (int i = 0; i < Bases.Count; i++)
        {
            long parsed = ParseBaseNumber(Bases[i].BaseId);
            if (parsed > max)
            {
                max = parsed;
            }
        }

        return ResolveNextId(NextBaseId, max);
    }

    private static long MaxId<T>(List<T> items, Func<T, long> selector)
    {
        long max = 0L;
        for (int i = 0; i < items.Count; i++)
        {
            T item = items[i];
            if (item is null)
            {
                continue;
            }

            long value = selector(item);
            if (value > max)
            {
                max = value;
            }
        }

        return max;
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

    private static long ParseBaseNumber(string? baseId)
    {
        if (string.IsNullOrWhiteSpace(baseId) || !baseId.StartsWith("base-", StringComparison.Ordinal))
        {
            return 0L;
        }

        string suffix = baseId.Substring(5);
        return long.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out long value) && value > 0L
            ? value
            : 0L;
    }

    private static long ClampRange(long value, long min, long max)
        => value < min ? min : value > max ? max : value;

    private static int ClampStorageSlots(int value) => Math.Clamp(value, 1, 120);

    private static bool ContainsWhitespaceOrControl(string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            if (char.IsWhiteSpace(value[i]) || char.IsControl(value[i]))
            {
                return true;
            }
        }

        return false;
    }
}
