using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Clans;

public sealed partial class ClanSystem
{
    /// <summary>
    /// Создаёт клан; создатель становится лидером. Тег проверяется на формат и уникальность,
    /// код приглашения и сид генерируются детерминированно.
    /// </summary>
    /// <param name="leaderPlayerId">Идентификатор игрока-лидера (положительный).</param>
    /// <param name="leaderName">Имя лидера.</param>
    /// <param name="tag">Тег клана (2–5 букв/цифр).</param>
    /// <param name="name">Название клана (2–40 символов).</param>
    /// <param name="kind">Тип объединения.</param>
    /// <param name="emblem">Эмблема; <see langword="null"/> — эмблема по умолчанию.</param>
    /// <param name="description">Описание клана (до 400 символов).</param>
    /// <param name="gameTick">Игровой тик создания.</param>
    /// <param name="joinPolicy">Политика вступления.</param>
    public ClanResult<ClanState> CreateClan(
        int leaderPlayerId,
        string leaderName,
        string tag,
        string name,
        ClanKind kind,
        ClanEmblem? emblem,
        string? description,
        long gameTick,
        ClanJoinPolicy joinPolicy = ClanJoinPolicy.Application)
    {
        if (leaderPlayerId <= 0)
        {
            return ClanResult<ClanState>.Fail(
                ClanErrorCode.InvalidParameter,
                "Идентификатор лидера должен быть положительным.");
        }

        if (!TryNormalizePlayerName(leaderName, out string normalizedLeaderName))
        {
            return ClanResult<ClanState>.Fail(
                ClanErrorCode.PlayerNameInvalid,
                "Имя лидера пустое или слишком длинное (максимум 32 символа).");
        }

        if (_registry.FindByPlayer(leaderPlayerId) is not null)
        {
            return ClanResult<ClanState>.Fail(ClanErrorCode.AlreadyInClan, "Игрок уже состоит в клане.");
        }

        if (!ClanTagRules.TryNormalize(tag, out string normalizedTag))
        {
            return ClanResult<ClanState>.Fail(ClanErrorCode.TagInvalid, ClanMessages.For(ClanErrorCode.TagInvalid));
        }

        if (_registry.IsTagTaken(normalizedTag))
        {
            return ClanResult<ClanState>.Fail(ClanErrorCode.TagTaken, ClanMessages.For(ClanErrorCode.TagTaken));
        }

        if (!TryNormalizeClanName(name, out string normalizedName))
        {
            return ClanResult<ClanState>.Fail(ClanErrorCode.NameInvalid, ClanMessages.For(ClanErrorCode.NameInvalid));
        }

        if (!Enum.IsDefined(kind))
        {
            return ClanResult<ClanState>.Fail(ClanErrorCode.InvalidParameter, "Неизвестный тип клана.");
        }

        if (!Enum.IsDefined(joinPolicy))
        {
            return ClanResult<ClanState>.Fail(ClanErrorCode.InvalidParameter, "Неизвестная политика вступления.");
        }

        ClanEmblem normalizedEmblem = emblem?.Clone() ?? new ClanEmblem();
        if (!normalizedEmblem.TryNormalize(out ClanErrorCode emblemError))
        {
            return ClanResult<ClanState>.Fail(emblemError, ClanMessages.For(emblemError));
        }

        if (!TryNormalizeDescription(description, out string normalizedDescription))
        {
            return ClanResult<ClanState>.Fail(
                ClanErrorCode.DescriptionInvalid,
                ClanMessages.For(ClanErrorCode.DescriptionInvalid));
        }

        long now = ClanRules.ClampTick(gameTick);
        long clanId = Math.Max(1L, _registry.NextClanId);
        var clan = new ClanState
        {
            Id = clanId,
            Tag = normalizedTag,
            Name = normalizedName,
            Kind = kind,
            Emblem = normalizedEmblem,
            Description = normalizedDescription,
            Seed = SeedHelper.Combine(_registry.WorldSeed, "clan", unchecked((ulong)clanId)),
            CreatedAtTick = now,
            JoinPolicy = joinPolicy,
            JoinCodeRotation = 0,
            JoinCodeExpiresAtTick = 0L,
            Treasury = new ClanTreasury(),
            Storage = new ClanStorage(),
        };

        clan.Members.Add(new ClanMember
        {
            PlayerId = leaderPlayerId,
            DisplayName = normalizedLeaderName,
            Role = ClanRole.Leader,
            JoinedAtTick = now,
            LastSeenTick = now,
            IsOnline = true,
        });

        clan.JoinCode = GenerateUniqueJoinCode(clan);
        _registry.AddClan(clan);
        TouchTick(now);
        return ClanResult<ClanState>.Ok(clan);
    }

    /// <summary>Меняет название, тип и описание клана (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="name">Новое название.</param>
    /// <param name="kind">Новый тип объединения.</param>
    /// <param name="description">Новое описание.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult UpdateIdentity(
        int actorPlayerId,
        long clanId,
        string name,
        ClanKind kind,
        string? description,
        long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.EditProfile, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        if (!TryNormalizeClanName(name, out string normalizedName))
        {
            return ClanMessages.Fail(ClanErrorCode.NameInvalid);
        }

        if (!Enum.IsDefined(kind))
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Неизвестный тип клана.");
        }

        if (!TryNormalizeDescription(description, out string normalizedDescription))
        {
            return ClanMessages.Fail(ClanErrorCode.DescriptionInvalid);
        }

        clan.Name = normalizedName;
        clan.Kind = kind;
        clan.Description = normalizedDescription;
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Меняет эмблему, цвета и девиз клана (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="emblem">Новая эмблема.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult UpdateEmblem(int actorPlayerId, long clanId, ClanEmblem? emblem, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.EditProfile, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanEmblem normalized = emblem?.Clone() ?? new ClanEmblem();
        if (!normalized.TryNormalize(out ClanErrorCode emblemError))
        {
            return ClanMessages.Fail(emblemError);
        }

        clan.Emblem = normalized;
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Меняет политику вступления (только лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="policy">Новая политика.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult SetJoinPolicy(int actorPlayerId, long clanId, ClanJoinPolicy policy, long gameTick)
    {
        ClanResult? error = CheckPermission(
            clanId,
            actorPlayerId,
            ClanPermission.ManageJoinPolicy,
            out ClanState clan,
            out _);
        if (error is not null)
        {
            return error;
        }

        if (!Enum.IsDefined(policy))
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Неизвестная политика вступления.");
        }

        clan.JoinPolicy = policy;
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Перевыпускает код приглашения (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="expiresAtTick">Тик истечения кода (0 — бессрочно; иначе больше текущего тика).</param>
    public ClanResult<string> RotateJoinCode(
        int actorPlayerId,
        long clanId,
        long gameTick,
        long expiresAtTick = 0L)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.EditProfile, out ClanState clan, out _);
        if (error is not null)
        {
            return ClanResult<string>.Fail(error.Code, error.Message);
        }

        long now = ClanRules.ClampTick(gameTick);
        if (expiresAtTick < 0L || (expiresAtTick != 0L && expiresAtTick <= now))
        {
            return ClanResult<string>.Fail(
                ClanErrorCode.InvalidParameter,
                "Срок действия кода должен быть нулём (бессрочно) или будущим тиком.");
        }

        clan.JoinCodeRotation = clan.JoinCodeRotation == int.MaxValue ? 1 : clan.JoinCodeRotation + 1;
        clan.JoinCode = GenerateUniqueJoinCode(clan);
        clan.JoinCodeExpiresAtTick = expiresAtTick;
        TouchTick(now);
        return ClanResult<string>.Ok(clan.JoinCode);
    }

    /// <summary>Приглашает игрока в клан (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="targetPlayerId">Идентификатор приглашаемого игрока.</param>
    /// <param name="targetName">Имя приглашаемого (пустое — «Игрок N»).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="durationTicks">Срок действия приглашения в тиках (по умолчанию сутки при 60 тиках/с).</param>
    public ClanResult<ClanInvite> InvitePlayer(
        int actorPlayerId,
        long clanId,
        int targetPlayerId,
        string? targetName,
        long gameTick,
        long durationTicks = ClanRules.DefaultInviteDurationTicks)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.Invite, out ClanState clan, out _);
        if (error is not null)
        {
            return ClanResult<ClanInvite>.Fail(error.Code, error.Message);
        }

        if (targetPlayerId <= 0)
        {
            return ClanResult<ClanInvite>.Fail(
                ClanErrorCode.InvalidParameter,
                "Идентификатор приглашаемого игрока должен быть положительным.");
        }

        if (durationTicks <= 0L)
        {
            return ClanResult<ClanInvite>.Fail(
                ClanErrorCode.InvalidParameter,
                "Срок действия приглашения должен быть положительным.");
        }

        string normalizedName;
        if (string.IsNullOrWhiteSpace(targetName))
        {
            normalizedName = string.Create(CultureInfo.InvariantCulture, $"Игрок {targetPlayerId}");
        }
        else if (!TryNormalizePlayerName(targetName, out normalizedName))
        {
            return ClanResult<ClanInvite>.Fail(ClanErrorCode.PlayerNameInvalid, ClanMessages.For(ClanErrorCode.PlayerNameInvalid));
        }

        if (_registry.FindByPlayer(targetPlayerId) is not null)
        {
            return ClanResult<ClanInvite>.Fail(
                ClanErrorCode.AlreadyInClan,
                "Целевой игрок уже состоит в клане.");
        }

        if (clan.Members.Count >= clan.MemberLimit)
        {
            return ClanResult<ClanInvite>.Fail(ClanErrorCode.ClanFull, ClanMessages.For(ClanErrorCode.ClanFull));
        }

        long now = ClanRules.ClampTick(gameTick);
        ClanInvite? existing = clan.FindInvite(targetPlayerId);
        if (existing is not null)
        {
            if (now < existing.ExpiresAtTick)
            {
                return ClanResult<ClanInvite>.Fail(ClanErrorCode.InviteAlreadyExists, ClanMessages.For(ClanErrorCode.InviteAlreadyExists));
            }

            clan.Invites.Remove(existing);
        }

        if (clan.Invites.Count >= ClanRules.MaxPendingInvites)
        {
            return ClanResult<ClanInvite>.Fail(ClanErrorCode.InviteLimitReached, ClanMessages.For(ClanErrorCode.InviteLimitReached));
        }

        var invite = new ClanInvite
        {
            InviteId = clan.NextInviteId,
            PlayerId = targetPlayerId,
            DisplayName = normalizedName,
            IssuedByPlayerId = actorPlayerId,
            IssuedAtTick = now,
            ExpiresAtTick = ClanRules.SafeAdd(now, durationTicks),
        };

        clan.NextInviteId = ClanRules.SafeAdd(clan.NextInviteId, 1L);
        clan.Invites.Add(invite);
        TouchTick(now);
        return ClanResult<ClanInvite>.Ok(invite);
    }

    /// <summary>Принимает приглашение в клан; игрок становится послушником.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="displayName">Имя игрока (пустое — имя из приглашения).</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanMember> AcceptInvite(int playerId, string? displayName, long clanId, long gameTick)
    {
        ClanState? clan = _registry.FindById(clanId);
        if (clan is null)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.UnknownClan, ClanMessages.For(ClanErrorCode.UnknownClan));
        }

        ClanInvite? invite = clan.FindInvite(playerId);
        if (invite is null)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.InviteNotFound, ClanMessages.For(ClanErrorCode.InviteNotFound));
        }

        long now = ClanRules.ClampTick(gameTick);
        if (now >= invite.ExpiresAtTick)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.InviteExpired, ClanMessages.For(ClanErrorCode.InviteExpired));
        }

        if (clan.JoinPolicy == ClanJoinPolicy.Closed)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.JoinPolicyClosed, ClanMessages.For(ClanErrorCode.JoinPolicyClosed));
        }

        if (_registry.FindByPlayer(playerId) is not null)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.AlreadyInClan, ClanMessages.For(ClanErrorCode.AlreadyInClan));
        }

        if (clan.Members.Count >= clan.MemberLimit)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.ClanFull, ClanMessages.For(ClanErrorCode.ClanFull));
        }

        string name;
        if (string.IsNullOrWhiteSpace(displayName))
        {
            name = invite.DisplayName;
        }
        else if (!TryNormalizePlayerName(displayName, out name))
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.PlayerNameInvalid, ClanMessages.For(ClanErrorCode.PlayerNameInvalid));
        }

        ClanMember member = AddMember(clan, playerId, name, ClanRole.Novice, now);
        clan.Invites.Remove(invite);
        TouchTick(now);
        return ClanResult<ClanMember>.Ok(member);
    }

    /// <summary>Отклоняет приглашение игроком.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult DeclineInvite(int playerId, long clanId, long gameTick)
    {
        ClanState? clan = _registry.FindById(clanId);
        if (clan is null)
        {
            return ClanMessages.Fail(ClanErrorCode.UnknownClan);
        }

        ClanInvite? invite = clan.FindInvite(playerId);
        if (invite is null)
        {
            return ClanMessages.Fail(ClanErrorCode.InviteNotFound);
        }

        clan.Invites.Remove(invite);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Отзывает приглашение (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="targetPlayerId">Идентификатор приглашённого игрока.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult RevokeInvite(int actorPlayerId, long clanId, int targetPlayerId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.Invite, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        ClanInvite? invite = clan.FindInvite(targetPlayerId);
        if (invite is null)
        {
            return ClanMessages.Fail(ClanErrorCode.InviteNotFound);
        }

        clan.Invites.Remove(invite);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Подаёт заявку на вступление в клан с политикой <see cref="ClanJoinPolicy.Application"/>.</summary>
    /// <param name="playerId">Идентификатор заявителя.</param>
    /// <param name="displayName">Имя заявителя.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="message">Сопроводительное сообщение (до 160 символов).</param>
    /// <param name="gameTick">Игровой тик.</param>
    /// <param name="durationTicks">Срок действия заявки в тиках.</param>
    public ClanResult<ClanApplication> ApplyToClan(
        int playerId,
        string displayName,
        long clanId,
        string? message,
        long gameTick,
        long durationTicks = ClanRules.DefaultApplicationDurationTicks)
    {
        ClanState? clan = _registry.FindById(clanId);
        if (clan is null)
        {
            return ClanResult<ClanApplication>.Fail(ClanErrorCode.UnknownClan, ClanMessages.For(ClanErrorCode.UnknownClan));
        }

        if (clan.JoinPolicy == ClanJoinPolicy.Closed)
        {
            return ClanResult<ClanApplication>.Fail(ClanErrorCode.JoinPolicyClosed, ClanMessages.For(ClanErrorCode.JoinPolicyClosed));
        }

        if (clan.JoinPolicy != ClanJoinPolicy.Application)
        {
            return ClanResult<ClanApplication>.Fail(
                ClanErrorCode.JoinPolicyNotApplication,
                ClanMessages.For(ClanErrorCode.JoinPolicyNotApplication));
        }

        if (!TryNormalizePlayerName(displayName, out string normalizedName))
        {
            return ClanResult<ClanApplication>.Fail(ClanErrorCode.PlayerNameInvalid, ClanMessages.For(ClanErrorCode.PlayerNameInvalid));
        }

        if (durationTicks <= 0L)
        {
            return ClanResult<ClanApplication>.Fail(
                ClanErrorCode.InvalidParameter,
                "Срок действия заявки должен быть положительным.");
        }

        if (!TryNormalizeNote(message, ClanRules.MaxNoteLength, out string normalizedMessage))
        {
            return ClanResult<ClanApplication>.Fail(
                ClanErrorCode.ApplicationMessageTooLong,
                ClanMessages.For(ClanErrorCode.ApplicationMessageTooLong));
        }

        if (_registry.FindByPlayer(playerId) is not null)
        {
            return ClanResult<ClanApplication>.Fail(ClanErrorCode.AlreadyInClan, ClanMessages.For(ClanErrorCode.AlreadyInClan));
        }

        long now = ClanRules.ClampTick(gameTick);
        for (int i = clan.Applications.Count - 1; i >= 0; i--)
        {
            ClanApplication existing = clan.Applications[i];
            if (existing.PlayerId == playerId && now >= existing.ExpiresAtTick)
            {
                clan.Applications.RemoveAt(i);
            }
        }

        for (int i = 0; i < clan.Applications.Count; i++)
        {
            if (clan.Applications[i].PlayerId == playerId)
            {
                return ClanResult<ClanApplication>.Fail(
                    ClanErrorCode.ApplicationAlreadyExists,
                    ClanMessages.For(ClanErrorCode.ApplicationAlreadyExists));
            }
        }

        if (clan.Applications.Count >= ClanRules.MaxPendingApplications)
        {
            return ClanResult<ClanApplication>.Fail(
                ClanErrorCode.ApplicationLimitReached,
                ClanMessages.For(ClanErrorCode.ApplicationLimitReached));
        }

        var application = new ClanApplication
        {
            ApplicationId = clan.NextApplicationId,
            PlayerId = playerId,
            DisplayName = normalizedName,
            Message = normalizedMessage,
            SubmittedAtTick = now,
            ExpiresAtTick = ClanRules.SafeAdd(now, durationTicks),
        };

        clan.NextApplicationId = ClanRules.SafeAdd(clan.NextApplicationId, 1L);
        clan.Applications.Add(application);
        TouchTick(now);
        return ClanResult<ClanApplication>.Ok(application);
    }

    /// <summary>Одобряет или отклоняет заявку (офицер или лидер).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="applicationId">Идентификатор заявки.</param>
    /// <param name="approve"><see langword="true"/> — принять заявителя; <see langword="false"/> — отклонить.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult ReviewApplication(
        int actorPlayerId,
        long clanId,
        long applicationId,
        bool approve,
        long gameTick)
    {
        ClanResult? error = CheckPermission(
            clanId,
            actorPlayerId,
            ClanPermission.ManageApplications,
            out ClanState clan,
            out _);
        if (error is not null)
        {
            return error;
        }

        ClanApplication? application = clan.FindApplication(applicationId);
        if (application is null)
        {
            return ClanMessages.Fail(ClanErrorCode.ApplicationNotFound);
        }

        long now = ClanRules.ClampTick(gameTick);
        if (now >= application.ExpiresAtTick)
        {
            return ClanMessages.Fail(ClanErrorCode.ApplicationExpired);
        }

        if (!approve)
        {
            clan.Applications.Remove(application);
            TouchTick(now);
            return ClanResult.Ok();
        }

        if (clan.JoinPolicy == ClanJoinPolicy.Closed)
        {
            return ClanMessages.Fail(ClanErrorCode.JoinPolicyClosed);
        }

        if (_registry.FindByPlayer(application.PlayerId) is not null)
        {
            return ClanMessages.Fail(ClanErrorCode.AlreadyInClan, "Заявитель уже состоит в клане.");
        }

        if (clan.Members.Count >= clan.MemberLimit)
        {
            return ClanMessages.Fail(ClanErrorCode.ClanFull);
        }

        AddMember(clan, application.PlayerId, application.DisplayName, ClanRole.Novice, now);
        clan.Applications.Remove(application);
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Отзывает собственную заявку.</summary>
    /// <param name="playerId">Идентификатор заявителя.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="applicationId">Идентификатор заявки.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult CancelApplication(int playerId, long clanId, long applicationId, long gameTick)
    {
        ClanState? clan = _registry.FindById(clanId);
        if (clan is null)
        {
            return ClanMessages.Fail(ClanErrorCode.UnknownClan);
        }

        ClanApplication? application = clan.FindApplication(applicationId);
        if (application is null || application.PlayerId != playerId)
        {
            return ClanMessages.Fail(ClanErrorCode.ApplicationNotFound);
        }

        clan.Applications.Remove(application);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Свободное вступление в открытый клан; игрок становится послушником.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="displayName">Имя игрока.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanMember> JoinOpenClan(int playerId, string displayName, long clanId, long gameTick)
    {
        ClanState? clan = _registry.FindById(clanId);
        if (clan is null)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.UnknownClan, ClanMessages.For(ClanErrorCode.UnknownClan));
        }

        if (clan.JoinPolicy == ClanJoinPolicy.Closed)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.JoinPolicyClosed, ClanMessages.For(ClanErrorCode.JoinPolicyClosed));
        }

        if (clan.JoinPolicy != ClanJoinPolicy.Open)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.JoinPolicyNotOpen, ClanMessages.For(ClanErrorCode.JoinPolicyNotOpen));
        }

        if (!TryNormalizePlayerName(displayName, out string normalizedName))
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.PlayerNameInvalid, ClanMessages.For(ClanErrorCode.PlayerNameInvalid));
        }

        if (_registry.FindByPlayer(playerId) is not null)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.AlreadyInClan, ClanMessages.For(ClanErrorCode.AlreadyInClan));
        }

        if (clan.Members.Count >= clan.MemberLimit)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.ClanFull, ClanMessages.For(ClanErrorCode.ClanFull));
        }

        long now = ClanRules.ClampTick(gameTick);
        ClanMember member = AddMember(clan, playerId, normalizedName, ClanRole.Novice, now);
        TouchTick(now);
        return ClanResult<ClanMember>.Ok(member);
    }

    /// <summary>Вступление по коду приглашения (кроме закрытых кланов).</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="displayName">Имя игрока.</param>
    /// <param name="code">Код приглашения (6 символов, регистр не важен).</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult<ClanMember> JoinByCode(int playerId, string displayName, string? code, long gameTick)
    {
        if (!ClanJoinCodes.TryNormalizeInput(code, out string normalizedCode)
            || !ClanJoinCodes.IsValidCode(normalizedCode))
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.InvalidJoinCode, ClanMessages.For(ClanErrorCode.InvalidJoinCode));
        }

        ClanState? clan = _registry.FindByJoinCode(normalizedCode);
        if (clan is null)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.InvalidJoinCode, ClanMessages.For(ClanErrorCode.InvalidJoinCode));
        }

        if (clan.JoinPolicy == ClanJoinPolicy.Closed)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.JoinPolicyClosed, ClanMessages.For(ClanErrorCode.JoinPolicyClosed));
        }

        long now = ClanRules.ClampTick(gameTick);
        if (clan.JoinCodeExpiresAtTick > 0L && now >= clan.JoinCodeExpiresAtTick)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.JoinCodeExpired, ClanMessages.For(ClanErrorCode.JoinCodeExpired));
        }

        if (!TryNormalizePlayerName(displayName, out string normalizedName))
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.PlayerNameInvalid, ClanMessages.For(ClanErrorCode.PlayerNameInvalid));
        }

        if (_registry.FindByPlayer(playerId) is not null)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.AlreadyInClan, ClanMessages.For(ClanErrorCode.AlreadyInClan));
        }

        if (clan.Members.Count >= clan.MemberLimit)
        {
            return ClanResult<ClanMember>.Fail(ClanErrorCode.ClanFull, ClanMessages.For(ClanErrorCode.ClanFull));
        }

        ClanMember member = AddMember(clan, playerId, normalizedName, ClanRole.Novice, now);
        TouchTick(now);
        return ClanResult<ClanMember>.Ok(member);
    }

    /// <summary>Выход участника из клана; лидер должен сначала передать лидерство или распустить клан.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult LeaveClan(int playerId, long clanId, long gameTick)
    {
        ClanResult? error = CheckMember(clanId, playerId, out ClanState clan, out ClanMember member);
        if (error is not null)
        {
            return error;
        }

        if (member.Role == ClanRole.Leader)
        {
            return ClanMessages.Fail(ClanErrorCode.CannotLeaveAsLeader);
        }

        clan.Members.Remove(member);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Исключает участника младше своей роли (офицер или лидер); лидера исключить нельзя.</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="targetPlayerId">Исключаемый игрок.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult KickMember(int actorPlayerId, long clanId, int targetPlayerId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.KickLower, out ClanState clan, out ClanMember actor);
        if (error is not null)
        {
            return error;
        }

        ClanMember? target = clan.FindMember(targetPlayerId);
        if (target is null)
        {
            return ClanMessages.Fail(ClanErrorCode.TargetNotMember);
        }

        if (target.Role == ClanRole.Leader)
        {
            return ClanMessages.Fail(ClanErrorCode.CannotKickLeader);
        }

        if (target.PlayerId == actor.PlayerId)
        {
            return ClanMessages.Fail(ClanErrorCode.CannotKickSelf);
        }

        if (ClanRoleRules.GetRank(target.Role) <= ClanRoleRules.GetRank(actor.Role))
        {
            return ClanMessages.Fail(ClanErrorCode.InsufficientRank);
        }

        clan.Members.Remove(target);
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Назначает роль участнику (только лидер; роль лидера назначается передачей лидерства).</summary>
    /// <param name="actorPlayerId">Игрок, выполняющий операцию.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="targetPlayerId">Игрок, которому меняют роль.</param>
    /// <param name="role">Новая роль.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult SetMemberRole(int actorPlayerId, long clanId, int targetPlayerId, ClanRole role, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.SetRoles, out ClanState clan, out _);
        if (error is not null)
        {
            return error;
        }

        if (!ClanRoleRules.IsValidRole(role))
        {
            return ClanMessages.Fail(ClanErrorCode.RoleInvalid);
        }

        ClanMember? target = clan.FindMember(targetPlayerId);
        if (target is null)
        {
            return ClanMessages.Fail(ClanErrorCode.TargetNotMember);
        }

        if (target.Role == ClanRole.Leader)
        {
            return ClanMessages.Fail(ClanErrorCode.CannotChangeLeaderRole);
        }

        if (role == ClanRole.Leader)
        {
            return ClanMessages.Fail(ClanErrorCode.CannotAssignLeaderRole);
        }

        target.Role = role;
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Передаёт лидерство другому участнику; бывший лидер становится офицером.</summary>
    /// <param name="actorPlayerId">Действующий лидер.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="newLeaderPlayerId">Новый лидер из участников клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult TransferLeadership(int actorPlayerId, long clanId, int newLeaderPlayerId, long gameTick)
    {
        ClanResult? error = CheckPermission(
            clanId,
            actorPlayerId,
            ClanPermission.TransferLeadership,
            out ClanState clan,
            out ClanMember actor);
        if (error is not null)
        {
            return error;
        }

        if (newLeaderPlayerId == actorPlayerId)
        {
            return ClanMessages.Fail(ClanErrorCode.InvalidParameter, "Нельзя передать лидерство самому себе.");
        }

        ClanMember? target = clan.FindMember(newLeaderPlayerId);
        if (target is null)
        {
            return ClanMessages.Fail(ClanErrorCode.TargetNotMember);
        }

        actor.Role = ClanRole.Officer;
        target.Role = ClanRole.Leader;
        TouchTick(gameTick);
        return ClanResult.Ok();
    }

    /// <summary>Обновляет онлайн-статус и тик последней активности участника.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="isOnline">В сети ли участник.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult SetMemberOnline(int playerId, long clanId, bool isOnline, long gameTick)
    {
        ClanResult? error = CheckMember(clanId, playerId, out _, out ClanMember member);
        if (error is not null)
        {
            return error;
        }

        long now = ClanRules.ClampTick(gameTick);
        member.IsOnline = isOnline;
        member.LastSeenTick = Math.Max(member.LastSeenTick, Math.Max(now, member.JoinedAtTick));
        TouchTick(now);
        return ClanResult.Ok();
    }

    /// <summary>Распускает клан (только лидер); активные войны клана отменяются.</summary>
    /// <param name="actorPlayerId">Игрок-лидер.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="gameTick">Игровой тик.</param>
    public ClanResult DisbandClan(int actorPlayerId, long clanId, long gameTick)
    {
        ClanResult? error = CheckPermission(clanId, actorPlayerId, ClanPermission.Disband, out _, out _);
        if (error is not null)
        {
            return error;
        }

        long now = ClanRules.ClampTick(gameTick);
        for (int i = 0; i < _registry.Wars.Count; i++)
        {
            ClanWar war = _registry.Wars[i];
            if (war.Status != ClanWarStatus.Active)
            {
                continue;
            }

            if (war.AttackerClanId == clanId || war.DefenderClanId == clanId)
            {
                war.Status = ClanWarStatus.Cancelled;
                war.WinnerClanId = 0L;
                war.FinishedAtTick = now;
            }
        }

        _registry.RemoveClan(clanId);
        TouchTick(now);
        return ClanResult.Ok();
    }

    private static ClanMember AddMember(ClanState clan, int playerId, string displayName, ClanRole role, long now)
    {
        var member = new ClanMember
        {
            PlayerId = playerId,
            DisplayName = displayName,
            Role = role,
            JoinedAtTick = now,
            LastSeenTick = now,
            IsOnline = true,
        };
        clan.Members.Add(member);
        return member;
    }
}
